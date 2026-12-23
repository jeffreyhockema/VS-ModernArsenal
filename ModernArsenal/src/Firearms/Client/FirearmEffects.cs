using System;
using Vintagestory.API.Client;
using Vintagestory.API.Common;
using Vintagestory.API.MathTools;
using ModernArsenal.Firearms.Ballistics;
using ModernArsenal.Shared;

namespace ModernArsenal.Firearms.Client
{
    /// <summary>
    /// Client-side shot visuals: muzzle flash, tracer, block impact debris (block-coloured), blood, casings, backblast.
    /// Spawned locally (client SpawnParticles), never through the server: the shooter's client predicts its own shots and other
    /// clients spawn from ShotFxPacket. Particle objects are reused (SpawnParticles copies what it needs at spawn time).
    /// </summary>
    public class FirearmEffects
    {
        private readonly ICoreClientAPI capi;
        private readonly Random rand = new Random();
        private readonly SimpleParticleProperties flash, smoke, blood, casing, dust;
        private int brassOffered, brassPlayed;   // dev harness log only
        private readonly BrassVoiceGate brassGate = new BrassVoiceGate();   // v052-underfire: caps and thins the landing voices of fast-firing guns
        /// <summary>True while the local gun is hidden behind the scope overlay: its flash, smoke and casings would be magnified into the scope view.</summary>
        public Func<bool> OwnGunHidden;

        // v06r-client CLI-3: "own shot" is an explicit flag from the caller (the local predicted shot), not a guess from the distance to the camera.
        private bool NearOwnHidden(bool own) => own && OwnGunHidden != null && OwnGunHidden();

        // Line colours are MESH vertex colours (bytes r,g,b,a) -> ColorFromRgba. Particle colours use ToRgba (a,r,g,b).
        public static readonly int TracerColor = ColorUtil.ColorFromRgba(255, 214, 120, 255);
        public static readonly int LaserColor = ColorUtil.ColorFromRgba(255, 30, 30, 255);

        /// <summary>v06-feedback: soft round smoke renderer and the far-impact / body-hit cues (also reachable through SoftSmoke.Current).</summary>
        public Feedback.SoftSmoke Soft { get; }
        public Feedback.ShotFeedback Shots { get; }

        public LineFxRenderer Lines { get; }
        /// <summary>v060-fix-items: ejected cases as textured meshes of the gun's caliber.</summary>
        public CasingFx Cases { get; }
        /// <summary>Short-lived dynamic point lights at the muzzle (config/viewmodel.json "muzzleLight").</summary>
        public MuzzleLights Lights { get; }
        public bool MuzzleLightEnabled { get => Lights.Enabled; set => Lights.Enabled = value; }

        public FirearmEffects(ICoreClientAPI capi)
        {
            this.capi = capi;
            Lines = new LineFxRenderer(capi);
            Cases = new CasingFx(capi);   // v060-fix-items
            Lights = new MuzzleLights(capi);
            Soft = new Feedback.SoftSmoke(capi);          // v06-feedback
            Shots = new Feedback.ShotFeedback(capi);      // v06-feedback

            flash = new SimpleParticleProperties(FlashQuantity, FlashMaxQuantity, ColorUtil.ToRgba(255, 255, 220, 120), new Vec3d(), new Vec3d(),
                new Vec3f(-0.4f, -0.4f, -0.4f), new Vec3f(0.4f, 0.4f, 0.4f), 0.06f, 0f, 0.25f, 0.55f, EnumParticleModel.Quad)
            {
                VertexFlags = 255,
                LightEmission = FlashLight,
                SizeEvolve = new EvolvingNatFloat(EnumTransformFunction.LINEAR, -0.6f),
                WithTerrainCollision = false,
            };

            smoke = new SimpleParticleProperties(3, 5, ColorUtil.ToRgba(55, 185, 185, 185), new Vec3d(), new Vec3d(),
                new Vec3f(-0.15f, 0.05f, -0.15f), new Vec3f(0.15f, 0.35f, 0.15f), 0.8f, -0.02f, 0.12f, 0.26f, EnumParticleModel.Quad)
            {
                // Many small faint puffs that grow and fade quickly read as a soft haze; the quad particle has no round texture,
                // so big opaque quads (the old look) showed as flat squares against bright backgrounds.
                OpacityEvolve = new EvolvingNatFloat(EnumTransformFunction.LINEAR, -55f),
                SizeEvolve = new EvolvingNatFloat(EnumTransformFunction.LINEAR, 0.9f),
                WindAffected = true,
                WindAffectednes = 0.4f,
            };

            blood = new SimpleParticleProperties(6, 10, ColorUtil.ToRgba(255, 140, 12, 12), new Vec3d(), new Vec3d(),
                new Vec3f(-1.5f, -0.5f, -1.5f), new Vec3f(1.5f, 2.5f, 1.5f), 0.7f, 1f, 0.15f, 0.35f, EnumParticleModel.Cube)
            {
                ShouldDieInLiquid = true,
            };

            casing = new SimpleParticleProperties(1, 1, ColorUtil.ToRgba(255, 200, 160, 60), new Vec3d(), new Vec3d(),
                new Vec3f(), new Vec3f(), 1.6f, 1f, 0.18f, 0.22f, EnumParticleModel.Cube)
            {
                Bounciness = 0.4f,
                WithTerrainCollision = true,
            };

            dust = new SimpleParticleProperties(3, 5, ColorUtil.ToRgba(120, 150, 140, 120), new Vec3d(), new Vec3d(),
                new Vec3f(-0.6f, -0.2f, -0.6f), new Vec3f(0.6f, 1.2f, 0.6f), 0.5f, 0.2f, 0.2f, 0.45f, EnumParticleModel.Quad)
            {
                OpacityEvolve = new EvolvingNatFloat(EnumTransformFunction.LINEAR, -120f),
            };
        }

        public void MuzzleFlash(Vec3d pos, Vec3d dir, bool suppressed, bool big, bool own, bool blackPowder = false)
        {
            if (NearOwnHidden(own)) return;   // scoped: no flash sprite / glow / light / smoke from the (hidden) own gun
            float inten = Config.ArsenalClientConfig.Current.MuzzleFlashIntensity;   // client option: 0 = no flash, no light
            if (!suppressed && inten > 0.001f)
            {
                flash.MinPos = pos.AddCopy(-0.04, -0.04, -0.04);
                flash.AddPos.Set(0.08, 0.08, 0.08);
                // A bright cone pushed forward along the barrel.
                flash.MinVelocity.Set((float)dir.X * 1.5f - 0.4f, (float)dir.Y * 1.5f - 0.4f, (float)dir.Z * 1.5f - 0.4f);
                flash.AddVelocity.Set(0.8f, 0.8f, 0.8f);
                float sk = 0.35f + 0.65f * inten;
                flash.MinSize = (big ? 0.45f : 0.25f) * sk;
                flash.MaxSize = (big ? 0.8f : 0.5f) * sk;
                flash.Color = ColorUtil.ToRgba((int)(255 * (0.25f + 0.75f * inten)), 255, 220, 120);
                Vec3d cam = capi.World.Player?.Entity?.CameraPos;
                // Own first-person shot: the view-model sprite flash (star + side flames) replaces the square flash particles.
                if (own && ViewModel.MuzzleFlashFx.Handles) ViewModel.MuzzleFlashFx.Trigger(big, inten);
                else capi.World.SpawnParticles(flash);
                Lights.Flash(pos, big, inten);
                if (Lights.Enabled && own) ViewModel.ViewModelRenderer.FlashPulse = inten;
            }
            if (Soft.Ready) { SoftMuzzleSmoke(pos, dir, suppressed, own); if (blackPowder) BlackPowderCloud(pos, dir, own); return; }   // v06-feedback; 0.510 black powder
            smoke.MinPos = pos.AddCopy(-0.05, -0.05, -0.05);
            smoke.AddPos.Set(0.1, 0.1, 0.1);
            // Own first-person shot: thin wisps only, so smoke never clouds the sights (and is not lit into orange boxes at night).
            Vec3d eye = capi.World.Player?.Entity?.CameraPos;
            bool near = own && eye != null && eye.SquareDistanceTo(pos) < 9;
            smoke.MinQuantity = near ? 2 : suppressed ? 2 : 3;
            smoke.AddQuantity = near ? 2 : suppressed ? 2 : 3;
            if (blackPowder) { smoke.MinQuantity *= 4; smoke.AddQuantity *= 4; }   // 0.510: black powder, a thick white cloud
            smoke.Color = ColorUtil.ToRgba(near ? 40 : 55, 185, 185, 185);
            smoke.MinSize = near ? 0.08f : 0.12f;
            smoke.MaxSize = near ? 0.16f : 0.26f;
            capi.World.SpawnParticles(smoke);
            smoke.Color = ColorUtil.ToRgba(55, 185, 185, 185);
            smoke.MinSize = 0.12f;
            smoke.MaxSize = 0.26f;
        }

        /// <summary>
        /// 0.510: the extra cloud of a black powder shot (on top of the normal soft smoke): a few big, dense, slow white puffs that drift with the
        /// wind and hang about for three to four seconds. The own first-person shot gets thinner puffs further out, so the sights stay clear.
        /// </summary>
        private void BlackPowderCloud(Vec3d pos, Vec3d dir, bool own)
        {
            Vec3d eye = capi.World.Player?.Entity?.CameraPos;
            bool near = own && eye != null && eye.SquareDistanceTo(pos) < 2.25;
            int n = near ? 3 : 6;
            for (int i = 0; i < n; i++)
            {
                float sp = 0.9f + (float)rand.NextDouble() * 1.3f;
                double ahead = near ? 0.6 + rand.NextDouble() * 0.8 : rand.NextDouble() * 0.5;
                float s0 = (near ? 0.15f : 0.3f) + (float)rand.NextDouble() * 0.15f;
                Soft.Spawn(pos.X + dir.X * ahead + (rand.NextDouble() - 0.5) * 0.2, pos.Y + dir.Y * ahead + (rand.NextDouble() - 0.5) * 0.2, pos.Z + dir.Z * ahead + (rand.NextDouble() - 0.5) * 0.2,
                    (float)dir.X * sp + (float)(rand.NextDouble() - 0.5) * 0.5f, (float)dir.Y * sp + 0.15f, (float)dir.Z * sp + (float)(rand.NextDouble() - 0.5) * 0.5f,
                    s0, s0 * 5.5f + 0.5f, 3.0f + (float)rand.NextDouble() * 1.2f, 0xE2E2DE, near ? 0.22f : 0.7f, 0.12f, 1.0f, 0.8f);
            }
        }

        /// <summary>v06-feedback: round soft muzzle smoke that drifts with the wind and lingers about two seconds, so sustained fire builds a thin haze.</summary>
        private void SoftMuzzleSmoke(Vec3d pos, Vec3d dir, bool suppressed, bool own)
        {
            Vec3d eye = capi.World.Player?.Entity?.CameraPos;
            bool near = own && eye != null && eye.SquareDistanceTo(pos) < 2.25;   // v06-visual: 3 m -> 1.5 m (third person got the faint near-smoke)
            int n = near || suppressed ? 1 : 3;   // v06-visual: 2 -> 3 for the observer / third person view (a single shot was invisible in daylight)
            for (int i = 0; i < n; i++)
            {
                float sp = 0.5f + (float)rand.NextDouble() * 0.7f;
                float s0 = (near ? 0.08f : 0.2f) + (float)rand.NextDouble() * 0.07f;   // v06-visual: 0.13 -> 0.2 (observer / third person)
                Soft.Spawn(pos.X + (rand.NextDouble() - 0.5) * 0.06, pos.Y + (rand.NextDouble() - 0.5) * 0.06, pos.Z + (rand.NextDouble() - 0.5) * 0.06,
                    (float)dir.X * sp + (float)(rand.NextDouble() - 0.5) * 0.3f, (float)dir.Y * sp + 0.1f, (float)dir.Z * sp + (float)(rand.NextDouble() - 0.5) * 0.3f,
                    s0, s0 * (near ? 3.2f : 4.6f) + 0.2f, 1.6f + (float)rand.NextDouble() * 0.9f, 0xC4C4C4, near ? 0.16f : suppressed ? 0.3f : 0.6f, 0.1f, 1.3f, 0.8f);   // v06-visual: alpha 0.24 -> 0.42 (far), 0.12 -> 0.16 (near), lighter grey
            }
        }

        /// <summary>RPG backblast: a burst of smoke behind the shooter, and a flash.</summary>
        public void Backblast(Vec3d pos, Vec3d dir)
        {
            if (Soft.Ready)   // v06-feedback
            {
                for (int i = 0; i < 9; i++)
                {
                    float sp = 1.5f + (float)rand.NextDouble() * 2.5f;
                    float s0 = 0.25f + (float)rand.NextDouble() * 0.2f;
                    Soft.Spawn(pos.X + (rand.NextDouble() - 0.5) * 0.3, pos.Y + (rand.NextDouble() - 0.5) * 0.3, pos.Z + (rand.NextDouble() - 0.5) * 0.3,
                        (float)-dir.X * sp + (float)(rand.NextDouble() - 0.5) * 1.2f, (float)-dir.Y * sp + (float)(rand.NextDouble() - 0.2) * 0.8f, (float)-dir.Z * sp + (float)(rand.NextDouble() - 0.5) * 1.2f,
                        s0, s0 * 3.5f + 0.4f, 1.8f + (float)rand.NextDouble() * 1.0f, 0xB9B9B9, 0.3f, 0.1f, 1.6f, 0.8f);
                }
            }
            else
            {
                smoke.MinPos = pos.AddCopy(-0.2, -0.2, -0.2);
                smoke.AddPos.Set(0.4, 0.4, 0.4);
                smoke.MinQuantity = 12;
                smoke.AddQuantity = 8;
                smoke.MinSize = 0.25f; smoke.MaxSize = 0.5f;
                smoke.Color = ColorUtil.ToRgba(80, 185, 185, 185);
                capi.World.SpawnParticles(smoke);
                smoke.MinSize = 0.12f; smoke.MaxSize = 0.26f;
                smoke.Color = ColorUtil.ToRgba(55, 185, 185, 185);
            }
            // review-2026-12: the flash honours the accessibility options like MuzzleFlash (intensity 0 = no flash) and, like the bayonet's
            // sparks, ReducedFlash (fewer quads, no light of their own)
            float inten = Config.ArsenalClientConfig.Current.MuzzleFlashIntensity;
            if (inten <= 0.001f) return;
            bool dim = Config.ArsenalClientConfig.Current.ReducedFlash;
            float sk = 0.35f + 0.65f * inten;
            flash.MinPos = pos.AddCopy(-0.1, -0.1, -0.1);
            flash.AddPos.Set(0.2, 0.2, 0.2);
            flash.MinVelocity.Set((float)-dir.X * 2f - 0.5f, (float)-dir.Y * 2f - 0.5f, (float)-dir.Z * 2f - 0.5f);
            flash.AddVelocity.Set(1f, 1f, 1f);
            flash.MinSize = 0.5f * sk; flash.MaxSize = 0.9f * sk;
            flash.Color = ColorUtil.ToRgba((int)(255 * (0.25f + 0.75f * inten)), 255, 220, 120);
            if (dim) { flash.MinQuantity = 2; flash.AddQuantity = 1; flash.LightEmission = 0; }
            capi.World.SpawnParticles(flash);
            if (dim) { flash.MinQuantity = FlashQuantity; flash.AddQuantity = FlashMaxQuantity - FlashQuantity; flash.LightEmission = FlashLight; }
        }

        private const float FlashQuantity = 5, FlashMaxQuantity = 8;
        private static readonly int FlashLight = ColorUtil.ToRgba(255, 255, 200, 100);

        public void Tracer(Vec3d from, Vec3d to) => Lines.AddTracer(from, to, TracerColor);

        /// <summary>Block impact: debris tinted by the struck block (SpawnCubeParticles samples the block's colours) plus a dust puff.</summary>
        public void BlockImpact(Vec3d hit, Vec3d dir)
        {
            // Step a hair into the block so we pick the struck block, not the air in front of it.
            var inside = new Vec3d(hit.X + dir.X * 0.02, hit.Y + dir.Y * 0.02, hit.Z + dir.Z * 0.02);
            var bpos = new BlockPos((int)Math.Floor(inside.X), (int)Math.Floor(inside.Y), (int)Math.Floor(inside.Z));
            Block b = capi.World.BlockAccessor.GetBlock(bpos);
            if (b == null || b.Id == 0) return;
            var back = new Vec3d(hit.X - dir.X * 0.05, hit.Y - dir.Y * 0.05, hit.Z - dir.Z * 0.05);
            capi.World.SpawnCubeParticles(bpos, back, 0.15f, 6, 0.45f, null, new Vec3f((float)-dir.X * 1.2f, 0.8f, (float)-dir.Z * 1.2f));
            dust.MinPos = back.AddCopy(-0.05, -0.05, -0.05);
            dust.AddPos.Set(0.1, 0.1, 0.1);
            capi.World.SpawnParticles(dust);
        }

        public void Blood(Vec3d hit, Vec3d dir, bool heavy)
        {
            blood.MinPos = hit.AddCopy(-0.1, -0.1, -0.1);
            blood.AddPos.Set(0.2, 0.2, 0.2);
            blood.MinVelocity.Set((float)dir.X * 1.2f - 1.2f, -0.3f, (float)dir.Z * 1.2f - 1.2f);
            blood.AddVelocity.Set(2.4f, 2.4f, 2.4f);
            blood.MinQuantity = heavy ? 10 : 6;
            blood.AddQuantity = heavy ? 8 : 4;
            capi.World.SpawnParticles(blood);
        }

        /// <summary>Ejects one casing to the right of the gun; shotgun hulls are red. A tinkle plays where it lands (throttled).</summary>
        public void Casing(Vec3d ejectPos, double yaw, FirearmProps props, bool own)
        {
            if (!props.EjectsCasings || NearOwnHidden(own)) return;
            Vec3d r = AimMath.Right(yaw);
            // v060-fix-items: a textured case mesh of the gun's caliber (CasingFx); the old cube particle only when that cannot draw
            float cvx = (float)(r.X * 2.2 + (rand.NextDouble() - 0.5) * 0.8);
            float cvy = (float)(2.2 + rand.NextDouble() * 0.8);
            float cvz = (float)(r.Z * 2.2 + (rand.NextDouble() - 0.5) * 0.8);
            if (!Cases.Spawn(ejectPos, cvx, cvy, cvz, yaw, CasingFxRules.ShapeIndexFor(props.Caliber, props.Category))) CasingParticle(ejectPos, r, props);
            BrassLanding(ejectPos, r, props);
        }

        /// <summary>The pre-0.600 case: one brass (shotgun: red) cube particle.</summary>
        private void CasingParticle(Vec3d ejectPos, Vec3d r, FirearmProps props)
        {
            casing.Color = props.Category == "shotgun" ? ColorUtil.ToRgba(255, 170, 30, 25) : ColorUtil.ToRgba(255, 205, 165, 60);
            float big = props.Category == "sniper" || props.Category == "shotgun" ? 0.28f : 0.18f;
            casing.MinSize = big;
            casing.MaxSize = big + 0.04f;
            casing.MinPos = ejectPos.Clone();
            casing.AddPos.Set(0, 0, 0);
            casing.MinVelocity.Set((float)r.X * 2.2f, 2.2f, (float)r.Z * 2.2f);
            casing.AddVelocity.Set((float)(rand.NextDouble() - 0.5) * 0.8f, 0.8f, (float)(rand.NextDouble() - 0.5) * 0.8f);
            capi.World.SpawnParticles(casing);
        }

        /// <summary>The landing sound of an ejected case (unchanged by the case meshes).</summary>
        private void BrassLanding(Vec3d ejectPos, Vec3d r, FirearmProps props)
        {
            // Roughly where it lands: ~1 block to the right, at the feet.
            var land = new Vec3d(ejectPos.X + r.X * 1.0, ejectPos.Y - 1.4, ejectPos.Z + r.Z * 1.0);
            // v052-trim: only a case the listener can hear (within the landing sound's 14 m of the camera) reaches the voice gate and the surface
            // lookup; before, every shooter's cases on the map shared one gate, so far-away fire could take the voices of the player's own gun
            Vec3d cam = capi.World.Player?.Entity?.CameraPos;
            if (cam == null || !BrassRules.InEarshot(land.X - cam.X, land.Y - cam.Y, land.Z - cam.Z)) return;
            // v052-underfire: every case is offered to the gate (at most 3 voices alive, thinned by the rate of fire; the old fixed 140 ms spacing is its floor)
            brassOffered++;
            if (!brassGate.Offer(capi.ElapsedMilliseconds / 1000.0)) return;
            brassPlayed++;
            bool hull = props.Category == "shotgun";
            double fromY = ejectPos.Y;
            // v06r-client CLI-12: the only unguarded client callback; a throw would escape into the game tick.
            capi.Event.RegisterCallback(_ => SafeRun.Guard(capi.Logger, "client.casing", () => PlayLanding(land, fromY, hull)), 450);
        }

        /// <summary>
        /// The landing tinkle of a case. v052-underfire: by the block it lands on (ring on stone / metal / ceramic / glass, tick on wood, thud on soil / sand /
        /// grass / snow, plop in water; hulls have their own hollow sounds), found by looking down from the ejection height at the landing spot. With
        /// BrassSurfaceSounds off, the single old sound (v051 sound: a shotgun hull thuds, brass tinkles; the files sit at -34 LUFS).
        /// </summary>
        private void PlayLanding(Vec3d land, double fromY, bool hull)
        {
            if (!Config.ArsenalClientConfig.Current.BrassSurfaceSounds)
            {
                SoundUtil.PlayAt(capi.World, hull ? "modernarsenal:sounds/weapon/hull-eject" : "modernarsenal:sounds/weapon/casing", land.X, land.Y, land.Z, null, 14f, 0.7f);
                return;
            }
            BrassSurface surf = BrassSurface.Soft;
            double y = land.Y;
            bool trace = Debug.Client.AutoShotSystem.Active;   // review-2026-12: the probe text is built only for the dev harness log
            string probe = "none";
            var ba = capi.World.BlockAccessor;
            var bp = new BlockPos((int)Math.Floor(land.X), 0, (int)Math.Floor(land.Z));
            for (int dy = 0; dy < 7; dy++)
            {
                bp.Y = (int)Math.Floor(fromY) - dy;
                Block fluid = ba.GetBlock(bp, BlockLayersAccess.Fluid);
                if (fluid != null && fluid.Id != 0 && fluid.IsLiquid()) { surf = BrassSurface.Water; y = bp.Y + 0.9; if (trace) probe = "fluid " + fluid.Code + " at dy -" + dy; break; }
                Block b = ba.GetBlock(bp);
                if (b != null && b.Id != 0 && b.CollisionBoxes != null && b.CollisionBoxes.Length > 0) { surf = BrassRules.Classify(b.BlockMaterial); y = bp.Y + 1.0; if (trace) probe = b.Code + " (" + b.BlockMaterial + ") at dy -" + dy; break; }
            }
            string path = BrassRules.SoundFor(surf, hull);
            if (trace) capi.Logger.Notification("[ModernArsenal] brass landing: {0} -> {1} ({2}) on {5} near ({6:0.0}, {7:0.0}, {8:0.0}); {3} voices for {4} cases so far", surf, path, hull ? "hull" : "case", brassPlayed, brassOffered, probe, land.X, fromY, land.Z);
            SoundUtil.PlayAt(capi.World, path, land.X, y, land.Z, null, 14f, BrassRules.VolumeFor(surf));
        }

        public void Dispose()
        {
            Lines.Dispose();
            Cases.Dispose();   // v060-fix-items
            Lights.Dispose();
            Soft.Dispose();   // v06-feedback
        }
    }
}
