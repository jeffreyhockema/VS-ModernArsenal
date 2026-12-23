using System;
using Vintagestory.API.MathTools;

namespace ModernArsenal.Firearms.Ballistics
{
    /// <summary>
    /// review-2026-12: server-decided spread. One pure description of the hip / ADS cone that the shooter's client and the server both
    /// use, and the seeded spread offset both sides derive from the server-owned shot seed (<see cref="Shared.ShotSeq"/>), like the
    /// shotgun pellets of <see cref="ShotPattern.Seeded"/>.
    ///
    /// The client sends its UN-SPREAD aim line (FirePacket.Aim) and the cone it used (FirePacket.Cone: the spread of a bullet, the
    /// pointing error of a patterned shell). The server never takes directions after spread any more: it clamps the claimed cone to
    /// what the shooter can honestly have (<see cref="ClampCone"/>: at least <see cref="Floor"/>, computed from the server's own ADS,
    /// controls, bipod, tripod and bloom state with a little latency grace) and places the shot around the aim line from the seed
    /// (<see cref="ShotDirs"/>). An honest claim is kept unchanged, so the client's predicted tracers and impacts match bit for bit; a
    /// claim below the floor (a client that removed its spread) is raised to it, and the server's directions win.
    /// </summary>
    public static class ShotSpread
    {
        // ---- the cone (FirearmClient.CurrentSpread / LobSpread and the server floor share this formula)

        /// <summary>Smoothstep of the ADS blend (zoom, spread and the shotgun pattern mix all ease with it).</summary>
        public static float AdsWeight(float adsT)
        {
            float t = adsT < 0f ? 0f : adsT > 1f ? 1f : adsT;
            return t * t * (3f - 2f * t);
        }

        /// <summary>
        /// The cone half angle (degrees): the hip cone (x the move multiplier while moving) blended to the ADS cone by
        /// <paramref name="adsT"/>, times the steadier of crouch (<paramref name="steady"/>, <see cref="Shared.CrouchAim"/>) and bipod
        /// (<paramref name="bipod"/>, <see cref="Shared.BipodRules.Blend"/>), plus the bloom (which keeps only the bipod factor), all
        /// times the tripod's multiplier. Launchers' own cone (the M203) passes steady, bipod and tripod as 1.
        /// </summary>
        public static float Cone(float hip, float ads, float moveMult, bool moving, float adsT, float steady, float bipod, float bloom, float tripod)
        {
            float h = hip * (moving ? moveMult : 1f);
            return (GameMath.Lerp(h, ads, AdsWeight(adsT)) * Shared.BipodRules.Steady(steady, bipod) + bloom * bipod) * tripod;
        }

        // ---- bloom (the climb of rapid fire): +0.25 degrees per hip shot, +0.05 aimed, capped at 2 x hip, decays 4 degrees a second

        public const float BloomHipStep = 0.25f, BloomAdsStep = 0.05f, BloomDecayPerSec = 4f, BloomCapHipMult = 2f;

        /// <summary>The bloom after a shot (aimed = the ADS blend is past half).</summary>
        public static float BloomAfterShot(float bloom, bool aimed, float hip)
            => Math.Min(bloom + (aimed ? BloomAdsStep : BloomHipStep), hip * BloomCapHipMult);

        /// <summary>The bloom after <paramref name="seconds"/> without a shot.</summary>
        public static float BloomDecay(float bloom, float seconds) => Math.Max(0f, bloom - BloomDecayPerSec * seconds);

        // ---- the seeded offset

        /// <summary>RNG event / channels of the spread draws (the flight uses events counted from 0 and channels 0..7, the pattern -7 / 8, 9).</summary>
        public const int SeedEvent = -8, SeedChannelR = 10, SeedChannelT = 11;

        /// <summary>Direction <paramref name="index"/> of a shot: an even disc over the cone around <paramref name="aim"/> (the old client
        /// SampleCone distribution), drawn from the shot seed.</summary>
        public static Vec3d Dir(Vec3d aim, double coneDeg, int seed, int index)
        {
            if (coneDeg <= 1e-4) return aim.Clone();
            return AimMath.ConeDir(aim, coneDeg, BallisticRng.Next(seed, index, SeedEvent, SeedChannelR), BallisticRng.Next(seed, index, SeedEvent, SeedChannelT), 0.5);
        }

        /// <summary>
        /// Every direction of one shot, the same on both sides: a patterned shell (<paramref name="patternDeg"/> &gt; 0, 2 or more pellets)
        /// places its centre line by the pointing cone and its pellets by the seeded pattern; anything else (a bullet, a slug, a rocket, a
        /// grenade, a pellet load without a pattern) spreads each projectile over the cone on its own.
        /// </summary>
        public static Vec3d[] ShotDirs(Vec3d aim, double coneDeg, double patternDeg, int seed, int pellets)
        {
            pellets = Math.Max(1, pellets);
            if (patternDeg > 0 && pellets >= 2) return ShotPattern.SeededPellets(Dir(aim, coneDeg, seed, 0), patternDeg, seed, pellets);
            var dirs = new Vec3d[pellets];
            for (int i = 0; i < pellets; i++) dirs[i] = Dir(aim, coneDeg, seed, i);
            return dirs;
        }

        /// <summary>The float triplets of a shot's directions (what a ballistic flight simulates on every side: ShotBallistics.WireDir).</summary>
        public static float[] Wire(Vec3d[] dirs)
        {
            var raw = new float[dirs.Length * 3];
            for (int i = 0; i < dirs.Length; i++) { raw[i * 3] = (float)dirs[i].X; raw[i * 3 + 1] = (float)dirs[i].Y; raw[i * 3 + 2] = (float)dirs[i].Z; }
            return raw;
        }

        /// <summary>The float triplet the aim line travels as (FirePacket.Aim); both sides then use <see cref="ParseAim"/> of it.</summary>
        public static float[] AimWire(Vec3d aim) => new[] { (float)aim.X, (float)aim.Y, (float)aim.Z };

        /// <summary>The aim line of a wire triplet (null when missing or not a usable direction).</summary>
        public static Vec3d ParseAim(float[] w)
        {
            if (w == null || w.Length < 3) return null;
            double x = w[0], y = w[1], z = w[2];
            if (!AimMath.IsFinite(x) || !AimMath.IsFinite(y) || !AimMath.IsFinite(z) || x * x + y * y + z * z < 1e-6) return null;
            return AimMath.Normalized(new Vec3d(x, y, z));
        }

        // ---- SERVER: the honest range of a claim

        /// <summary>
        /// SERVER: the cone to use for a claim: at least <paramref name="floorDeg"/>, at most <paramref name="capDeg"/>. An honest claim
        /// (within float rounding of the floor or above it) is returned unchanged, so the client's own directions match bit for bit.
        /// </summary>
        public static double ClampCone(float claim, double floorDeg, double capDeg)
        {
            if (capDeg < floorDeg) capDeg = floorDeg;
            if (float.IsNaN(claim) || float.IsInfinity(claim)) return capDeg;
            if (claim < floorDeg * (1 - 1e-4) - 1e-6) return floorDeg;
            if (claim > capDeg * (1 + 1e-4) + 1e-6) return capDeg;
            return claim;
        }

        /// <summary>
        /// SERVER: the smallest cone the client can honestly have used, for a client ADS blend anywhere in [0, <paramref name="adsTMax"/>]
        /// (the cone is linear in the eased blend, the shotgun pointing a concave product of two linear terms, so the smallest value is at
        /// one of the two ends). The other inputs are the server's own, each at its most favourable honest value (see FirearmServer.SpreadFloor).
        /// <paramref name="patternBaseDeg"/> &gt; 0: the pointing error of a patterned shell (<see cref="ShotPattern.Mix"/>).
        /// </summary>
        public static double Floor(float hip, float ads, float moveMult, bool moving, float adsTMax, float steady, float bipod, float bloom, float tripod, double patternBaseDeg)
        {
            double a = FloorAt(hip, ads, moveMult, moving, 0f, steady, bipod, bloom, tripod, patternBaseDeg);
            double b = FloorAt(hip, ads, moveMult, moving, adsTMax, steady, bipod, bloom, tripod, patternBaseDeg);
            return Math.Max(0, Math.Min(a, b));
        }

        private static double FloorAt(float hip, float ads, float moveMult, bool moving, float adsT, float steady, float bipod, float bloom, float tripod, double patternBaseDeg)
        {
            float cone = Cone(hip, ads, moveMult, moving, adsT, steady, bipod, bloom, tripod);
            if (patternBaseDeg <= 0) return cone;
            ShotPattern.Mix(AdsWeight(adsT), cone, patternBaseDeg, out double pointing, out _);
            return pointing;
        }

        /// <summary>SERVER: the widest cone a client can produce (moving hip or ADS, the bloom cap, slack); bigger claims are cut to it.</summary>
        public static double Cap(float hip, float ads, float moveMult, float tripod)
            => ((Math.Max(hip * Math.Max(1f, moveMult), ads) + BloomCapHipMult * hip) * 1.25 + 0.5) * Math.Max(1f, tripod);

        // ---- SERVER: what the server knows of the client's ADS blend

        /// <summary>How long a client's ADS edge (or a shot) may lead the server's view of it: a frame of the client's own blend step
        /// plus jitter between two packets on the same ordered stream.</summary>
        public const long AdsGraceMs = 150;

        /// <summary>The client's blend falls 1.4 x faster than it rises (AdsController).</summary>
        public const float AdsOutRate = 1.4f;

        /// <summary>
        /// SERVER: an upper bound of the shooter's ADS blend (AdsController.T), from the ADS edges the server received. The blend rises at
        /// 1 / adsTime a second while aimed and falls at 1.4 / adsTime after; each edge may have happened <see cref="AdsGraceMs"/>
        /// earlier on the client. A client claiming ADS spread before it can have aimed gets (nearly) hip spread.
        /// </summary>
        public sealed class AdsBound
        {
            private bool on;
            private long edgeMs;
            private float tAtEdge;

            public bool On => on;

            /// <summary>ADS started or ended (server ms; <paramref name="adsTimeSec"/> of the gun aimed until now).</summary>
            public void Edge(bool aiming, long nowMs, float adsTimeSec)
            {
                if (aiming == on) return;
                tAtEdge = Max(nowMs, adsTimeSec);
                edgeMs = nowMs;
                on = aiming;
            }

            /// <summary>The highest blend the client can have now.</summary>
            public float Max(long nowMs, float adsTimeSec)
            {
                float a = Math.Max(0.01f, float.IsNaN(adsTimeSec) ? 0.01f : adsTimeSec);
                if (on) return Math.Min(1f, tAtEdge + Math.Max(0, nowMs - edgeMs + AdsGraceMs) / 1000f / a);
                return Math.Max(0f, tAtEdge - AdsOutRate * Math.Max(0, nowMs - edgeMs - AdsGraceMs) / 1000f / a);
            }

            public void Reset() { on = false; tAtEdge = 0f; edgeMs = 0; }
        }

        // ---- SERVER: the bloom from the server's own accepted shots

        /// <summary>The server's bloom is kept this much below its own count: arrival jitter of the shots (about 75 ms of decay).</summary>
        public const float BloomSlackDeg = 0.3f;

        /// <summary>SERVER: the bloom of a shooter, counted from the shots the server accepted (the client's constants).</summary>
        public sealed class BloomTracker
        {
            private float bloom;
            private long atMs;

            public float At(long nowMs) => BloomDecay(bloom, Math.Max(0, nowMs - atMs) / 1000f);

            /// <summary>The lowest bloom the client can honestly have now.</summary>
            public float FloorAt(long nowMs) => Math.Max(0f, At(nowMs) - BloomSlackDeg);

            public void Shot(long nowMs, bool aimed, float hip)
            {
                bloom = BloomAfterShot(At(nowMs), aimed, hip);
                atMs = nowMs;
            }

            public void Reset() { bloom = 0f; atMs = 0; }
        }
    }
}
