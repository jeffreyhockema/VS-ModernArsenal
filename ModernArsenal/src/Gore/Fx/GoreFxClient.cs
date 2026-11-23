using System;
using Vintagestory.API.Client;
using Vintagestory.API.Common;
using Vintagestory.API.Common.Entities;
using Vintagestory.API.MathTools;
using ModernArsenal.Firearms.Client;
using ModernArsenal.Gore.Shared;
using ModernArsenal.Shared;

namespace ModernArsenal.Gore.Fx
{
    /// <summary>
    /// W1 OWNED. Client side of the gore FX pipeline: draws the <see cref="GoreFxPacket"/> (entry / exit sprays, headshot bursts, kill
    /// clouds, stump fountains, gib bursts, pools, sounds, blood on the gun) and the shooter's own predicted entry spray
    /// (<see cref="PredictEntityHit"/>). Registered in <see cref="GoreClientServices.Fx"/>. Every choice that is not decided by
    /// the server comes from <see cref="GoreFxPacket.Seed"/>, so all clients draw the same thing. The effective level is
    /// min(server cap, client choice): Off = a grey puff only, Reduced = small dark sprays without exits / bursts / severing.
    /// </summary>
    internal sealed class GoreFxClient : IGoreFxClient
    {
        private readonly ICoreClientAPI capi;
        public readonly GoreSprayer Sprayer;
        public readonly BloodTrails Trails;
        public readonly GunFleckRenderer Gun;
        public readonly LensFleckRenderer Lens;
        private readonly float[] classScale = new float[10];
        private readonly Vec3d p = new Vec3d(), d = new Vec3d(), e0 = new Vec3d();
        private int packets, sprays;
        /// <summary>Dev harness only (MA_AUTOSHOT + MA_GORE_OBSERVER=1): behave like a second client watching somebody else's shot (no prediction, no "own shot" skips).</summary>
        private static readonly bool ForceObserver = Debug.Client.AutoShotSystem.Active && Environment.GetEnvironmentVariable("MA_GORE_OBSERVER") == "1";

        public int PacketsHandled => packets;
        public int SpraysDrawn => sprays;

        public GoreFxClient(ICoreClientAPI capi)
        {
            this.capi = capi;
            Sprayer = new GoreSprayer(capi);
            Trails = new BloodTrails(capi, Sprayer);
            Gun = new GunFleckRenderer(capi);
            Lens = new LensFleckRenderer(capi);
            BuildClassScales();
        }

        public void Dispose()
        {
            Trails.Dispose();
            Gun.Dispose();
            Lens.Dispose();
        }

        /// <summary>The spray scale of each caliber class (from the profile table; the packet only carries the class).</summary>
        private void BuildClassScales()
        {
            for (int i = 0; i < classScale.Length; i++) classScale[i] = 1f;
            foreach (var kv in CaliberProfileTable.Current.Profiles)
            {
                if (kv.Key.IndexOf('-') >= 0) continue;   // the plain calibre defines the class scale, ammo variants are server side
                int c = (int)kv.Value.Class;
                if (c > 0 && c < classScale.Length) classScale[c] = kv.Value.SprayScale;
            }
        }

        public float ScaleOf(CaliberClass c) => classScale[Math.Min((int)c, classScale.Length - 1)];

        private static bool Big(CaliberClass c) => c == CaliberClass.FullPower || c == CaliberClass.AntiMateriel || c == CaliberClass.Slug || c == CaliberClass.Explosive;

        // ================================================================== own prediction

        public void PredictEntityHit(Entity target, Vec3d hitWorld, Vec3d dir, CaliberClass caliber, bool head)
        {
            if (ForceObserver) return;
            GoreLevel level = GoreSettings.EffectiveLevel;
            GoreMaterial m = GoreMaterialTable.Current.Resolve(target);
            if (m == null) return;
            var rng = new GoreRng(unchecked((int)capi.ElapsedMilliseconds) ^ (int)target.EntityId);
            sprays++;
            if (level == GoreLevel.Off) { Sprayer.DustPuff(hitWorld, dir, 150, 110, 0.18f); }
            else
            {
                float sc = ScaleOf(caliber);
                Sprayer.Entry(hitWorld, dir, sc, head, ref rng, m, level);
                if (head && level == GoreLevel.Full && (int)caliber >= (int)CaliberClass.Intermediate)
                    Sprayer.HeadBurst(hitWorld, dir, sc, ref rng, m, level);
            }
            HitSound(m, hitWorld, caliber, false, head && level == GoreLevel.Full && (int)caliber >= (int)CaliberClass.Intermediate);
        }

        public void Spray(in SprayRequest r)
        {
            GoreLevel level = GoreSettings.EffectiveLevel;
            if (level == GoreLevel.Off || r.Origin == null || r.Dir == null) return;
            GoreMaterial m = GoreMaterialTable.Current.Get(r.Material);
            if (m == null)
            {
                m = new GoreMaterial { Fluid = new[] { (r.Color >> 16) & 255, (r.Color >> 8) & 255, r.Color & 255 }, Splats = r.Splats };
            }
            var rng = new GoreRng(r.Seed);
            Sprayer.Generic(r.Origin, r.Dir, r.ConeDeg, r.Count, r.Speed, r.Size, r.Splats, ref rng, m, level);
        }

        public void WipeGun()
        {
            Gun.Wipe();
            Lens.Wipe();
        }

        // ================================================================== packets

        public void OnPacket(GoreFxPacket pkt)
        {
            if (pkt == null || pkt.Hits == null || GoreSettings.LegacyBlood) return;
            packets++;
            GoreLevel level = GoreSettings.EffectiveLevel;
            long myId = capi.World.Player?.Entity?.EntityId ?? -1;
            bool mine = !ForceObserver && pkt.ShooterId == myId;
            var cause = (GoreCause)pkt.Cause;
            var cls = (CaliberClass)pkt.Caliber;
            for (int h = 0; h < pkt.Hits.Length; h++)
            {
                GoreHitFx hit = pkt.Hits[h];
                if (hit == null) continue;
                var rng = new GoreRng(GoreRng.Mix(pkt.Seed, h + 1));
                if (cause == GoreCause.Explosion) HandleBlastHit(pkt, hit, cls, level, ref rng);
                else HandleBulletHit(pkt, hit, cls, level, mine, ref rng);
            }
        }

        private void HandleBulletHit(GoreFxPacket pkt, GoreHitFx hit, CaliberClass cls, GoreLevel level, bool mine, ref GoreRng rng)
        {
            GoreMaterial m = GoreMaterialTable.Current.Get(hit.Material);
            if (m == null) return;
            var flags = (GoreHitFlags)hit.Flags;
            bool killed = (flags & GoreHitFlags.Killed) != 0;
            bool corpse = (flags & GoreHitFlags.Corpse) != 0;
            bool gibbed = (flags & GoreHitFlags.Gibbed) != 0;
            float sc = ScaleOf(cls);
            int n = hit.PelletFlags?.Length ?? 0;
            if (n == 0 || hit.Pellets == null || hit.Pellets.Length < n * 6) return;
            // Many pellets (buckshot) are drawn through a stride so the spray stays inside the particle budget.
            int stride = n > 6 ? (n + 5) / 6 : 1;
            float pelletK = stride > 1 ? Math.Min(2f, stride * 0.8f) : 1f;
            bool anyPointBlank = false, anyHeadBurst = false, wasHead = false;
            Vec3d mainPoint = null;
            int exitIdx = 0;
            int drawn = 0;
            for (int i = 0; i < n; i++)
            {
                var pf = (GorePelletFlags)hit.PelletFlags[i];
                bool hasExit = (pf & GorePelletFlags.Exit) != 0;
                int myExit = exitIdx;
                if (hasExit) exitIdx++;
                if (stride > 1 && (i % stride) != 0) continue;
                int o = i * 6;
                p.Set(hit.PosX + hit.Pellets[o], hit.PosY + hit.Pellets[o + 1], hit.PosZ + hit.Pellets[o + 2]);
                d.Set(hit.Pellets[o + 3], hit.Pellets[o + 4], hit.Pellets[o + 5]);
                if (mainPoint == null) mainPoint = p.Clone();
                bool head = (pf & GorePelletFlags.Head) != 0;
                wasHead |= head;
                if ((pf & GorePelletFlags.PointBlank) != 0) anyPointBlank = true;
                bool predicted = mine && (pf & GorePelletFlags.Predicted) != 0;
                drawn++;
                sprays++;
                if (level == GoreLevel.Off)
                {
                    if (!predicted) Sprayer.DustPuff(p, d, 150, 110, 0.18f);
                    continue;
                }
                if (corpse)
                {
                    Sprayer.CorpseHit(p, d, sc * pelletK, ref rng, m, level);
                }
                else if (!predicted)
                {
                    Sprayer.Entry(p, d, sc * pelletK, head, ref rng, m, level);
                    if (head && !anyHeadBurst && level == GoreLevel.Full && (killed || (int)cls >= (int)CaliberClass.Intermediate))
                    {
                        Sprayer.HeadBurst(p, d, sc, ref rng, m, level);
                        anyHeadBurst = true;
                    }
                }
                else if (head && !anyHeadBurst) anyHeadBurst = true;   // the prediction already did the burst
                if (hasExit && hit.Exits != null && myExit * 3 + 2 < hit.Exits.Length)
                {
                    e0.Set(hit.PosX + hit.Exits[myExit * 3], hit.PosY + hit.Exits[myExit * 3 + 1], hit.PosZ + hit.Exits[myExit * 3 + 2]);
                    Sprayer.Exit(e0, d, sc * pelletK, ref rng, m, level);
                }
            }
            if (mainPoint == null) return;
            bool burst = anyHeadBurst && level == GoreLevel.Full;
            if (!(mine && (hit.PelletFlags[0] & (byte)GorePelletFlags.Predicted) != 0)) HitSound(m, mainPoint, cls, drawn > 0 && hit.Exits != null, burst);

            if (killed && level >= GoreLevel.Reduced)
            {
                p.Set(hit.PosX, hit.PosY + 0.7, hit.PosZ);
                if (Big(cls) && level == GoreLevel.Full) Sprayer.KillCloud(p, sc, ref rng, m, level);
                if (m.Fluid != null && m.Trail && !gibbed) Trails.Pool(hit.PosX, hit.PosY, hit.PosZ, m, rng.Range(0.8f, 1.2f) * (0.8f + 0.3f * sc), 1.1f, rng.Next(1 << 30));
            }
            else if (!killed && !corpse && level >= GoreLevel.Reduced)
            {
                Entity ent = capi.World.GetEntityById(hit.EntityId);
                if (ent != null) Trails.Hit(ent, m, hit.Pellets[1]);
            }

            if ((flags & GoreHitFlags.Gibbed) != 0 && level == GoreLevel.Full)
            {
                p.Set(hit.PosX, hit.PosY + 0.7, hit.PosZ);
                Sprayer.GibBurst(p, (float)d.X, (float)d.Y, (float)d.Z, sc, ref rng, m, level);
            }
            if ((flags & GoreHitFlags.HeadBurst) != 0 && level == GoreLevel.Full) HeadBurstFx(hit, m, mainPoint, d, sc, ref rng);
            if (hit.Severed != null && level == GoreLevel.Full && (flags & GoreHitFlags.Gibbed) == 0) Fountains(hit, m, mainPoint, d, ref rng);

            // blood on the shooter's gun and scope lens after a point-blank kill
            if (mine && killed && anyPointBlank && m.Fluid != null && GoreSettings.BloodOnGun)
            {
                var gr = new GoreRng(GoreRng.Mix(pkt.Seed, 977));
                Gun.Splash(m, ref gr, Math.Max(0.8f, sc));
                Lens.Splash(m, ref gr, Math.Max(0.8f, sc));
            }
        }

        private void HandleBlastHit(GoreFxPacket pkt, GoreHitFx hit, CaliberClass cls, GoreLevel level, ref GoreRng rng)
        {
            GoreMaterial m = GoreMaterialTable.Current.Get(hit.Material);
            if (m == null) return;
            var flags = (GoreHitFlags)hit.Flags;
            bool killed = (flags & GoreHitFlags.Killed) != 0;
            p.Set(hit.PosX + hit.Pellets[0], hit.PosY + hit.Pellets[1], hit.PosZ + hit.Pellets[2]);
            d.Set(hit.Pellets[3], hit.Pellets[4], hit.Pellets[5]);
            if (level == GoreLevel.Off) { Sprayer.DustPuff(p, d, 150, 110, 0.3f); return; }
            float strength = (float)Math.Sqrt(hit.ImpulseX * hit.ImpulseX + hit.ImpulseY * hit.ImpulseY + hit.ImpulseZ * hit.ImpulseZ);
            sprays++;
            if ((flags & GoreHitFlags.Gibbed) != 0)
            {
                if (level == GoreLevel.Full)
                {
                    Sprayer.GibBurst(p, (float)d.X, (float)d.Y, (float)d.Z, 1.2f, ref rng, m, level);
                    PlaySnd(m.GibSound ?? GoreIds.SndGib, p, 0.9f, 32f);
                }
                return;
            }
            // a body caught by the blast: an exit-like spray away from the centre, scaled by how close it was
            Sprayer.Exit(p, d, Math.Max(0.6f, strength * 1.4f), ref rng, m, level);
            if (level == GoreLevel.Reduced) Sprayer.Entry(p, d, 0.8f, false, ref rng, m, level);
            if ((flags & GoreHitFlags.HeadBurst) != 0 && level == GoreLevel.Full) HeadBurstFx(hit, m, p.Clone(), d.Clone(), 1.4f, ref rng);
            if (hit.Severed != null && level == GoreLevel.Full) Fountains(hit, m, p, d, ref rng);
            if (killed && m.Fluid != null && m.Trail) Trails.Pool(hit.PosX, hit.PosY, hit.PosZ, m, rng.Range(0.8f, 1.3f), 1.2f, rng.Next(1 << 30));
        }

        // ================================================================== head burst (v0.4)

        /// <summary>
        /// The head burst: at the struck head (the pellet point closest to the neck stump, else the first pellet), a big radial
        /// burst + a gib burst + a mist cloud in the creature's own fluid, and the burst sounds. The stump fountain comes from
        /// Severed; the skull / meat bits are gib entities (server).
        /// </summary>
        private void HeadBurstFx(GoreHitFx hit, GoreMaterial m, Vec3d fallback, Vec3d dir, float sc, ref GoreRng rng)
        {
            Vec3d at = fallback;
            Entity e = capi.World.GetEntityById(hit.EntityId);
            IGoreBodyClient body = GoreClientServices.Body;
            if (e != null && body != null && body.TryGetStump(e, "head", out Vec3d sp, out Vec3d sd))
            {
                // the head sat just beyond the stump; prefer the closest pellet point (the actual impact) when it is near
                at = new Vec3d(sp.X + sd.X * 0.15, sp.Y + sd.Y * 0.15, sp.Z + sd.Z * 0.15);
                int n = hit.PelletFlags?.Length ?? 0;
                double best = 0.6 * 0.6;
                for (int i = 0; i < n && hit.Pellets != null && i * 6 + 2 < hit.Pellets.Length; i++)
                {
                    double px = hit.PosX + hit.Pellets[i * 6], py = hit.PosY + hit.Pellets[i * 6 + 1], pz = hit.PosZ + hit.Pellets[i * 6 + 2];
                    double dd = (px - sp.X) * (px - sp.X) + (py - sp.Y) * (py - sp.Y) + (pz - sp.Z) * (pz - sp.Z);
                    if (dd < best) { best = dd; at = new Vec3d(px, py, pz); }
                }
            }
            float k = Math.Max(1.2f, sc * 1.4f);
            Sprayer.HeadBurst(at, dir, k, ref rng, m, GoreLevel.Full);
            Sprayer.GibBurst(at, (float)dir.X * 0.7f, (float)dir.Y * 0.7f + 0.2f, (float)dir.Z * 0.7f, Math.Max(0.8f, sc * 0.8f), ref rng, m, GoreLevel.Full);
            Sprayer.KillCloud(at, Math.Max(1f, sc), ref rng, m, GoreLevel.Full);
            PlaySnd(GoreIds.SndHeadshot, at, 0.95f, 32f);
            PlaySnd(m.GibSound ?? GoreIds.SndGib, at, 0.8f, 28f);
        }

        // ================================================================== stump fountains

        private sealed class Fountain
        {
            public GoreFxClient Owner;
            public long EntityId;
            public string Part;
            public GoreMaterial Mat;
            public Vec3d Fallback;
            public GoreRng Rng;
            public int Left;
        }

        /// <summary>1.2 s fountain per severed part: 8 bursts 150 ms apart from the stump (body service) or the hit point.</summary>
        private void Fountains(GoreHitFx hit, GoreMaterial m, Vec3d fallback, Vec3d dir, ref GoreRng rng)
        {
            if (m.Fluid == null) return;
            foreach (string part in hit.Severed)
            {
                var f = new Fountain { Owner = this, EntityId = hit.EntityId, Part = part, Mat = m, Fallback = fallback.Clone(), Rng = new GoreRng(rng.Next(1 << 30)), Left = 8 };
                PlaySnd(GoreIds.SndSever, fallback, 0.9f, 32f);
                Burst(f);
            }
        }

        private void Burst(Fountain f)
        {
            SafeRun.Guard(capi.Logger, GoreIds.CtxClientFx + ".fountain", () =>
            {
                if (f.Left-- <= 0) return;
                GoreLevel level = GoreSettings.EffectiveLevel;
                Entity e = capi.World.GetEntityById(f.EntityId);
                Vec3d at = f.Fallback;
                var outDir = new Vec3d(0, 1, 0);
                IGoreBodyClient body = GoreClientServices.Body;
                if (e != null && body != null && body.TryGetStump(e, f.Part, out Vec3d sp, out Vec3d sd)) { at = sp; outDir = sd; }
                else if (e != null) at = new Vec3d(e.Pos.X, e.Pos.InternalY + 0.9, e.Pos.Z);
                float strength = 0.5f + 0.5f * (f.Left / 8f);
                Sprayer.FountainBurst(at, outDir, strength, ref f.Rng, f.Mat, level);
                if (f.Left > 0) capi.Event.RegisterCallback(_ => Burst(f), 150);
            });
        }

        // ================================================================== sounds

        private void HitSound(GoreMaterial m, Vec3d at, CaliberClass cls, bool exit, bool headBurst)
        {
            string path = (Big(cls) || exit) && m.HeavySound == null && m.Fluid != null ? GoreIds.SndFleshHeavy : (m.Fluid != null ? (m.HitSound ?? GoreIds.SndFleshHit) : m.HitSound);
            if (m.HeavySound != null && (Big(cls) || exit)) path = m.HeavySound;
            float vol = cls == CaliberClass.Pistol ? 0.55f : 0.75f;
            PlaySnd(path, at, vol, 24f);
            if (headBurst) PlaySnd(GoreIds.SndHeadshot, at, 0.7f, 24f);
        }

        private void PlaySnd(string path, Vec3d at, float vol, float range)
        {
            if (string.IsNullOrEmpty(path)) return;
            SoundUtil.PlayAt(capi.World, path, at.X, at.Y, at.Z, null, range, vol);
        }
    }
}
