using System;
using Vintagestory.API.Client;
using Vintagestory.API.Common;
using Vintagestory.API.Common.Entities;
using Vintagestory.API.MathTools;
using ModernArsenal.Config;
using ModernArsenal.Gore.Decals;
using ModernArsenal.Gore.Shared;
using ModernArsenal.Shared;

namespace ModernArsenal.Feedback
{
    /// <summary>
    /// v06-feedback: diegetic hit / miss cues, no HUD. (1) <see cref="FarImpact"/>: a soft dust / chip / splash puff where a bullet
    /// really lands, scaled up and kept longer with distance so a miss at 200 m still shows in a scope (the block impact debris of
    /// <see cref="ImpactFx"/> is far too small to see beyond ~40 blocks and is skipped beyond 160). (2) <see cref="BodyHit"/>: the
    /// shooter's quiet thud when the bullet strikes a creature, only when the gore system plays no hit sound itself (it already
    /// plays one, at the bullet's arrival, with the puff / spray, whenever the server's gore system is on).
    /// A bullet that crosses a creature's oversized hitbox but misses its posed model produces NO body cue at all (the flight
    /// reports an entity hit only for a model hit, see ClientBallistics.OnEntity), so the puff behind it is the only reaction.
    /// The particle budget is bounded: a short window cap and a de-duplication ring keep shotgun patterns and full-auto at a few puffs.
    /// Client only, main thread only.
    /// </summary>
    public sealed class ShotFeedback
    {
        /// <summary>Closer than this the normal impact particles (ImpactFx) already read well.</summary>
        public const double NearM = 18;
        /// <summary>Beyond this the puff would be too small a part of the view to matter and the chunk is probably not even drawn.</summary>
        public const double FarM = 700;
        private const int MaxPerWindow = 8;
        private const double WindowS = 0.15;
        private const int Ring = 12;

        /// <summary>Dev only: MA_FEEDBACK_TRACE=1 logs every far impact puff and the soft smoke pool.</summary>
        public static readonly int TraceLevel = int.TryParse(Environment.GetEnvironmentVariable("MA_FEEDBACK_TRACE"), out int tl) ? tl : 0;
        public static bool Trace => TraceLevel >= 1;

        private readonly ICoreClientAPI capi;
        private readonly Random rand = new Random();
        private double winStart;
        private int winUsed;
        private readonly double[] rx = new double[Ring], ry = new double[Ring], rz = new double[Ring], rt = new double[Ring];
        private int ri;

        public ShotFeedback(ICoreClientAPI capi)
        {
            this.capi = capi;
            for (int i = 0; i < Ring; i++) rt[i] = -100;
        }

        // ------------------------------------------------------------------ pure rules (unit tested)

        /// <summary>Diameter of the puff at birth (blocks): the caliber's base size, or the size that keeps about 7 mrad on screen.</summary>
        public static float PuffSize(double dist, float baseSize) => (float)Math.Max(baseSize, dist * 0.007);

        /// <summary>Seconds the puff stays: 1 s up close, up to 3 s at 200 m and beyond.</summary>
        public static float PuffLife(double dist) => 1f + (float)Math.Min(2.0, dist / 100.0);

        /// <summary>Peak opacity: thin dust nearby, a bit denser far away (the same puff is a smaller part of the picture).</summary>
        public static float PuffAlpha(double dist) => (float)Math.Min(0.85, 0.7 + dist / 500.0);   // v06-visual: was 0.5 + d/600 (a puff the colour of the wall it hits was invisible in a scope)

        /// <summary>Radius within which a second puff of the same burst is merged into the first (shotgun pellets, bursts).</summary>
        public static double MergeRadius(double dist) => 1.0 + dist * 0.02;

        // ------------------------------------------------------------------ block impacts

        private struct Style { public int Tint; public float TintMix; public float Alpha, Size, Life, Rise, Up, Lift; }

        private static Style StyleFor(string parts)
        {
            switch (parts)
            {
                case "chips": return new Style { Lift = 0.45f, Tint = 0xB4B0A8, TintMix = 0.55f, Alpha = 1.0f, Size = 1.0f, Life = 1f, Rise = 0.10f, Up = 0.6f };
                case "splinters": return new Style { Lift = 0.4f, Tint = 0xC8B89A, TintMix = 0.5f, Alpha = 0.8f, Size = 0.7f, Life = 0.9f, Rise = 0.10f, Up = 0.5f };
                case "dirt": return new Style { Lift = 0.5f, Tint = 0x9A8A70, TintMix = 0.2f, Alpha = 1.0f, Size = 1.1f, Life = 1.1f, Rise = 0.12f, Up = 0.9f };
                case "sparks": return new Style { Lift = 0.3f, Tint = 0x8E8E8E, TintMix = 0.7f, Alpha = 0.7f, Size = 0.7f, Life = 0.8f, Rise = 0.08f, Up = 0.4f };
                case "glass": return new Style { Lift = 0.2f, Tint = 0xDDE6EA, TintMix = 0.8f, Alpha = 0.6f, Size = 0.6f, Life = 0.8f, Rise = 0.05f, Up = 0.4f };
                case "snow": return new Style { Lift = 0f, Tint = 0xF4F7FA, TintMix = 0.9f, Alpha = 0.9f, Size = 1.2f, Life = 1.1f, Rise = 0.10f, Up = 0.7f };
                case "leaves": return new Style { Lift = 0.45f, Tint = 0x58703A, TintMix = 0.5f, Alpha = 0.55f, Size = 0.7f, Life = 0.7f, Rise = 0.05f, Up = 0.3f };
                case "splash": return new Style { Lift = 0f, Tint = 0xE8F2FA, TintMix = 1.0f, Alpha = 0.75f, Size = 0.7f, Life = 0.7f, Rise = -2.5f, Up = 2.8f };
                default: return new Style { Lift = 0.45f, Tint = 0xBEBAB2, TintMix = 0.4f, Alpha = 0.8f, Size = 1.0f, Life = 1f, Rise = 0.10f, Up = 0.5f };
            }
        }

        /// <summary>
        /// A bullet or pellet struck a block at <paramref name="hit"/> (entry impact; <paramref name="dir"/> = flight direction). Draws the
        /// distance-scaled soft puff when the viewer is far enough that the normal debris is invisible.
        /// </summary>
        public void FarImpact(Vec3d hit, Vec3d dir, BlockPos pos, BlockFacing face, CaliberClass cal, int pelletsInShot)
        {
            if (hit == null || pos == null || face == null) return;
            if (!ArsenalClientConfig.Current.ImpactPuffs) return;
            SoftSmoke soft = SoftSmoke.Current;
            if (soft == null || !soft.Ready) return;
            Vec3d cam = capi.World.Player?.Entity?.CameraPos;
            if (cam == null) return;
            double dist = cam.DistanceTo(hit);
            if (dist < NearM || dist > FarM) return;

            double now = capi.ElapsedMilliseconds / 1000.0;
            if (now - winStart > WindowS) { winStart = now; winUsed = 0; }
            if (winUsed >= MaxPerWindow) return;
            double mr = MergeRadius(dist), mr2 = mr * mr;
            for (int i = 0; i < Ring; i++)
            {
                if (now - rt[i] > 0.5) continue;
                double dx = rx[i] - hit.X, dy = ry[i] - hit.Y, dz = rz[i] - hit.Z;
                if (dx * dx + dy * dy + dz * dz < mr2) return;
            }
            winUsed++;
            rx[ri] = hit.X; ry[ri] = hit.Y; rz[ri] = hit.Z; rt[ri] = now; ri = (ri + 1) % Ring;

            Block block = capi.World.BlockAccessor.GetBlock(pos);
            if (block == null) return;
            string parts = block.Id == 0 ? "dust" : ImpactFx.StyleOf(block.BlockMaterial);
            Style st = StyleFor(parts);
            int col = Tint(block, pos, face, st);

            float baseSize = (0.2f + 0.08f * ImpactFx.CaliberParticleMult(cal)) * st.Size;
            float s0 = PuffSize(dist, baseSize);
            float s1 = s0 * 2.4f + 0.25f;   // v06-visual: grows a bit more (was 2.0 x + 0.2)
            float life = PuffLife(dist) * st.Life;
            float alpha = PuffAlpha(dist) * st.Alpha;
            int n = pelletsInShot > 4 ? 1 : dist > 100 ? 3 : 2;
            if (Trace) capi.Logger.Notification("[ModernArsenal] feedback: far impact {0:0} m style {1} size {2:0.00} life {3:0.0} alpha {4:0.00} x{5} rgb {6:X6}", dist, parts, s0, life, alpha, n, col);
            double nx = face.Normali.X, ny = face.Normali.Y, nz = face.Normali.Z;
            for (int i = 0; i < n; i++)
            {
                float j = (float)(rand.NextDouble() - 0.5);
                float k = i == 0 ? 1f : 0.7f;
                soft.Spawn(hit.X + nx * s0 * 0.3 + j * s0 * 0.3, hit.Y + ny * s0 * 0.3 + st.Up * 0.02 + s0 * 0.15, hit.Z + nz * s0 * 0.3 + (float)(rand.NextDouble() - 0.5) * s0 * 0.3,
                    (float)(nx * 0.7) + j * 0.6f, (float)(ny * 0.4) + st.Up * (0.6f + 0.4f * (float)rand.NextDouble()), (float)(nz * 0.7) + (float)(rand.NextDouble() - 0.5) * 0.6f,
                    s0 * k, s1 * k, life * (1f - 0.12f * i), col, alpha * (1f - 0.18f * i), st.Rise, st.Rise < 0 ? 1.0f : 1.6f, 0.8f, 1.0f);   // v06-visual: full light (no 0.72 darkening): dust is lighter than the ground it sits on
            }
        }

        private int Tint(Block block, BlockPos pos, BlockFacing face, Style st)
        {
            int c;
            try { c = block.GetRandomColor(capi, pos, face) & 0xFFFFFF; } catch (Exception) { c = 0x808078; }
            int r = (int)(((c >> 16) & 255) * (1 - st.TintMix) + ((st.Tint >> 16) & 255) * st.TintMix);
            int g = (int)(((c >> 8) & 255) * (1 - st.TintMix) + ((st.Tint >> 8) & 255) * st.TintMix);
            int b = (int)((c & 255) * (1 - st.TintMix) + (st.Tint & 255) * st.TintMix);
            // v06-visual: lift toward pale dust (0xE2DCD0) so the puff is lighter than the block it hits (fine dust scatters light); water splash and snow are already pale
            float lift = st.Rise < 0 ? 0f : st.Lift;
            r = (int)(r + (0xE2 - r) * lift); g = (int)(g + (0xDC - g) * lift); b = (int)(b + (0xD0 - b) * lift);
            return (r << 16) | (g << 8) | b;
        }

        // ------------------------------------------------------------------ v052-underfire: close impacts

        private readonly RateCap closeCap = new RateCap(ModernArsenal.Shared.CloseImpactRules.MaxPerSecond, 1.0);
        private readonly RateCap snapCap = new RateCap(ModernArsenal.Shared.CloseImpactRules.MaxSnapsPerSecond, 1.0, 0.08);
        private SimpleParticleProperties frag, closeSpark;
        private static readonly int SparkLight = ColorUtil.ToRgba(255, 255, 190, 90);

        private void EnsureCloseParticles()
        {
            if (frag != null) return;
            frag = new SimpleParticleProperties(3, 0, -1, new Vec3d(), new Vec3d(), new Vec3f(), new Vec3f(), 0.5f, 0.9f, 0.05f, 0.1f, EnumParticleModel.Cube)
            { WithTerrainCollision = true, Bounciness = 0.25f, ShouldDieInLiquid = false, LifeLength = 0.7f, MinSize = 0.05f, MaxSize = 0.1f, SelfPropelled = false };
            closeSpark = new SimpleParticleProperties(2, 0, ColorUtil.ToRgba(255, 255, 214, 120), new Vec3d(), new Vec3d(), new Vec3f(), new Vec3f(), 0.3f, 0.8f, 0.04f, 0.07f, EnumParticleModel.Quad)
            {
                VertexFlags = 255,
                LightEmission = SparkLight,
                SizeEvolve = new EvolvingNatFloat(EnumTransformFunction.LINEAR, -0.1f),
                WithTerrainCollision = true,
                Bounciness = 0.4f,
            };
        }

        /// <summary>
        /// A bullet or pellet struck the block at <paramref name="pos"/> within 3 m of the local player: a few fragments thrown toward the player
        /// (clods on soil, splinters on wood, chips and sparks on stone and metal, snow, splash on water: the style of the existing impact
        /// classes) and a short snap layered on top of the normal impact sound. At most 6 impacts and 4 snaps a second. Client setting CloseImpactEffects.
        /// </summary>
        public void CloseImpact(Vec3d hit, Vec3d dir, BlockPos pos, BlockFacing face, CaliberClass cal, int pelletsInShot)
        {
            if (hit == null || pos == null || face == null || !ArsenalClientConfig.Current.CloseImpactEffects) return;
            Vec3d cam = capi.World.Player?.Entity?.CameraPos;
            if (cam == null) return;
            double dist = cam.DistanceTo(hit);
            if (!ModernArsenal.Shared.CloseImpactRules.Applies(dist)) return;
            double now = capi.ElapsedMilliseconds / 1000.0;
            if (!closeCap.TryTake(now)) return;

            IBlockAccessor ba = capi.World.BlockAccessor;
            Block block = ba.GetBlock(pos);
            if (block == null || block.Id == 0) { Block fl = ba.GetBlock(pos, BlockLayersAccess.Fluid); if (fl != null && fl.Id != 0) block = fl; }
            if (block == null || block.Id == 0) return;
            string style = ImpactFx.StyleOf(block.BlockMaterial);
            double nx = face.Normali.X, ny = face.Normali.Y, nz = face.Normali.Z;
            double tx = cam.X - hit.X, ty = cam.Y - hit.Y, tz = cam.Z - hit.Z, tl = Math.Sqrt(tx * tx + ty * ty + tz * tz);
            if (tl > 1e-4 && (tx * nx + ty * ny + tz * nz) / tl > 0.05)   // the player is on the open side of the face (nothing flies through the block)
            {
                int n = ModernArsenal.Shared.CloseImpactRules.Fragments(style, pelletsInShot, dist), sp = ModernArsenal.Shared.CloseImpactRules.Sparks(style);
                if (n > 0) SpawnFragments(hit, nx, ny, nz, tx / tl, ty / tl, tz / tl, n, style, block, pos, face);
                if (sp > 0) SpawnSparks(hit, nx, ny, nz, tx / tl, ty / tl, tz / tl, pelletsInShot > 4 ? Math.Max(1, sp / 2) : sp);
                if (Trace)
                {
                    bool dim = ArsenalClientConfig.Current.ReducedFlash;
                    int shown = sp > 0 ? ModernArsenal.Shared.CloseImpactRules.ShownSparks(pelletsInShot > 4 ? Math.Max(1, sp / 2) : sp, dim) : 0;
                    capi.Logger.Notification("[ModernArsenal] feedback: close impact {0:0.0} m style {1} fragments {2} sparks {3}{4}", dist, style, n, shown, dim ? " (ReducedFlash: unlit)" : "");
                }
            }
            if (snapCap.TryTake(now))
            {
                if (Debug.Client.AutoShotSystem.Active) capi.Logger.Notification("[ModernArsenal] close impact snap at {0:0.0} m ({1})", dist, style);
                SoundUtil.PlayAt(capi.World, "modernarsenal:sounds/weapon/impact-snap", hit.X, hit.Y, hit.Z, null, 12f, 0.5f * ModernArsenal.Shared.CloseImpactRules.SnapVolume(cal, pelletsInShot));
            }
        }

        private void SpawnFragments(Vec3d hit, double nx, double ny, double nz, double ux, double uy, double uz, int n, string style, Block block, BlockPos pos, BlockFacing face)
        {
            EnsureCloseParticles();
            Style st = StyleFor(style);
            int c = Tint(block, pos, face, st);
            frag.Color = ColorUtil.ToRgba(255, (c >> 16) & 255, (c >> 8) & 255, c & 255);
            double dx = ux * 0.65 + nx * 0.35, dy = uy * 0.65 + ny * 0.35 + 0.15, dz = uz * 0.65 + nz * 0.35, dl = Math.Sqrt(dx * dx + dy * dy + dz * dz);
            if (dl < 1e-6) { dx = nx; dy = ny; dz = nz; dl = 1; }
            float speed = style == "splash" ? 2.2f : 3.4f;
            frag.MinPos.Set(hit.X + nx * 0.05 - 0.03, hit.Y + ny * 0.05 - 0.03, hit.Z + nz * 0.05 - 0.03);
            frag.AddPos.Set(0.06, 0.06, 0.06);
            frag.MinVelocity.Set((float)(dx / dl) * speed - 0.9f, (float)(dy / dl) * speed - 0.5f, (float)(dz / dl) * speed - 0.9f);
            frag.AddVelocity.Set(1.8f, 1.2f, 1.8f);
            frag.MinQuantity = n;
            frag.AddQuantity = 0;
            // clods and snow are the biggest, splinters and splash the smallest
            frag.MinSize = style == "dirt" ? 0.07f : style == "snow" ? 0.06f : style == "splinters" ? 0.04f : style == "splash" ? 0.04f : 0.05f;
            frag.MaxSize = frag.MinSize * 1.8f;
            frag.GravityEffect = style == "splash" ? 0.8f : 1f;
            capi.World.SpawnParticles(frag);
        }

        private void SpawnSparks(Vec3d hit, double nx, double ny, double nz, double ux, double uy, double uz, int n)
        {
            EnsureCloseParticles();
            closeSpark.MinPos.Set(hit.X + nx * 0.04 - 0.02, hit.Y + ny * 0.04 - 0.02, hit.Z + nz * 0.04 - 0.02);
            closeSpark.AddPos.Set(0.04, 0.04, 0.04);
            closeSpark.MinVelocity.Set((float)(ux * 2.5 + nx) - 1f, (float)(uy * 2.5 + ny) - 0.4f, (float)(uz * 2.5 + nz) - 1f);
            closeSpark.AddVelocity.Set(2f, 1.6f, 2f);
            // v052-trim: accessibility, as the bayonet's block sparks: with ReducedFlash fewer sparks and no light of their own
            bool dim = ArsenalClientConfig.Current.ReducedFlash;
            closeSpark.LightEmission = dim ? 0 : SparkLight;
            closeSpark.MinQuantity = ModernArsenal.Shared.CloseImpactRules.ShownSparks(n, dim);
            closeSpark.AddQuantity = 0;
            capi.World.SpawnParticles(closeSpark);
        }

        // ------------------------------------------------------------------ body hits

        /// <summary>
        /// True when the gore system draws its own hit sound for a prediction of this target (server gore on, a material with a
        /// fluid or an explicit hit sound): then this class stays silent so nothing doubles up.
        /// </summary>
        public static bool GoreMakesHitSound(Entity target)
        {
            if (GoreClientServices.Fx == null || GoreSettings.LegacyBlood) return false;
            GoreMaterial m = GoreMaterialTable.Current.Resolve(target);
            return m != null && (m.Fluid != null || !string.IsNullOrEmpty(m.HitSound));
        }

        /// <summary>
        /// The shooter's bullet struck <paramref name="target"/>'s model at <paramref name="at"/> (called at the bullet's arrival).
        /// Plays the quiet thud when the gore system does not. Respects HitmarkerEnabled (turning the hit markers off turns this off
        /// too) and BodyHitSoundVolume (0 = off); WeaponVolume applies through SoundUtil.
        /// </summary>
        public void BodyHit(Entity target, Vec3d at, bool localShooter)
        {
            if (!localShooter || target == null || at == null) return;
            ArsenalClientConfig cfg = ArsenalClientConfig.Current;
            if (!cfg.HitmarkerEnabled || cfg.BodyHitSoundVolume <= 0.001f) return;
            if (GoreMakesHitSound(target)) return;
            SoundUtil.PlayAt(capi.World, GoreIds.SndFleshHit, at.X, at.Y, at.Z, null, 24f, 0.9f * cfg.BodyHitSoundVolume);
        }
    }
}
