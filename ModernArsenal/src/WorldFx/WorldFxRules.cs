using System;

namespace ModernArsenal.WorldFx
{
    /// <summary>One echo ray result: where the first solid block along a horizontal-ish ray from the listener is, how "wall like" the surface is.</summary>
    public struct EchoSurface
    {
        /// <summary>Azimuth of the ray in degrees (0 = +X axis, counter clockwise), for the log only.</summary>
        public float Azimuth;
        /// <summary>Distance from the listener to the hit (blocks); 0 = the ray hit nothing within the scan range.</summary>
        public float Range;
        /// <summary>0..1: how much of a patch (+-6 blocks across, +-6 up and down along the surface) is solid at the hit: a cliff or a hall wall scores 1, a tree trunk or a rock 0.</summary>
        public float Wall;
        /// <summary>The hit block is leaves or wood (a forest rather than rock).</summary>
        public bool Foliage;
        public double X, Y, Z;
    }

    /// <summary>One echo to play: the surface it comes from, the delay after the shot, the gain and pitch.</summary>
    public struct EchoPlan
    {
        public int Surface;   // index into the surface array; -1 = the diffuse forest tail
        public int DelayMs;
        public float Gain;
        public float Pitch;
        public float PathM;
    }

    /// <summary>
    /// v052-world: the pure rules of the "world reacts" pack (no game objects, unit-tested): bird flush gating and seeding, the muzzle blast
    /// scale and reach, and the terrain echo model (how the surfaces found around the listener turn into delayed, quieter copies of the shot).
    /// </summary>
    public static class WorldFxRules
    {
        // ------------------------------------------------------------------ bird flush

        /// <summary>Leaf blocks are looked for this far from the shooter (blocks).</summary>
        public const float BirdRadius = 24f;
        /// <summary>A canopy that was flushed stays empty this long (ms): a few minutes, so a firefight does not loop the effect.</summary>
        public const long BirdCooldownMs = 4 * 60 * 1000;
        /// <summary>The canopy cooldown is kept per cell of this size (blocks) around the flush point.</summary>
        public const double BirdCellSize = 16.0;
        /// <summary>Below this daylight strength (0..1) it is night for the birds (they roost).</summary>
        public const float MinDaylight = 0.4f;
        /// <summary>At or above this rainfall (0..1) the birds stay in.</summary>
        public const float MaxRainfall = 0.1f;

        /// <summary>Chance that a shot flushes a canopy: a quiet .22 rarely does, a rifle often, the Barrett nearly always (never 1).</summary>
        public static float BirdChance(float loudness) => 0.25f + 0.55f * Math.Max(0f, Math.Min(1f, loudness));

        /// <summary>Seed of the flush, derived from where the shot was fired (3 block cells) and an 8 second time bucket, so every client near the shot rolls the same dice.</summary>
        public static int FlushSeed(double x, double y, double z, double totalHours)
        {
            unchecked
            {
                int cx = (int)Math.Floor(x / 3.0), cy = (int)Math.Floor(y / 3.0), cz = (int)Math.Floor(z / 3.0);
                int bucket = (int)Math.Floor(totalHours * 3600.0 / 8.0);
                int h = 17;
                h = h * 31 + cx; h = h * 31 + cy; h = h * 31 + cz; h = h * 31 + bucket;
                h ^= h >> 15; h *= (int)0x2C1B3C6D; h ^= h >> 12; h *= (int)0x297A2D39; h ^= h >> 15;
                return h;
            }
        }

        /// <summary>Key of the cooldown cell of a canopy point.</summary>
        public static long CanopyCell(double x, double z)
        {
            long cx = (long)Math.Floor(x / BirdCellSize), cz = (long)Math.Floor(z / BirdCellSize);
            return (cx << 32) ^ (cz & 0xFFFFFFFFL);
        }

        /// <summary>The nine cooldown cells around a canopy point: a flock that left from one side of a crown must also block a flush from its other side.</summary>
        public static long CanopyNeighbour(double x, double z, int dx, int dz) => CanopyCell(x + dx * BirdCellSize, z + dz * BirdCellSize);

        public static bool CooldownOver(long nextAllowedMs, long nowMs) => nowMs >= nextAllowedMs;

        /// <summary>The birds may fly: day, dry.</summary>
        public static bool BirdWeatherOk(float daylight, float rainfall) => daylight >= MinDaylight && rainfall < MaxRainfall;

        /// <summary>Birds in the flock for this many probed leaf blocks (of <see cref="BirdProbes"/>): a thin canopy flushes a few, a thick one up to a dozen.</summary>
        public static int FlockSize(int leafHits, int probes, double rand01)
        {
            if (leafHits <= 0 || probes <= 0) return 0;
            double density = Math.Min(1.0, leafHits / (probes * 0.15));
            int n = (int)Math.Round(3 + 7 * density + rand01 * 3);
            return Math.Max(3, Math.Min(MaxFlock, n));
        }

        public const int BirdProbes = 144;
        public const int MaxFlock = 12;

        // ------------------------------------------------------------------ muzzle blast on the ground

        /// <summary>The muzzle blows material up when it is this close to a surface (blocks).</summary>
        public const float BlastReach = 1.2f;

        /// <summary>
        /// 0..1 strength of the blast a gun kicks up: .22 0.12, pistol 0.28, SMG 0.32, rifle 0.55, shotgun 0.65, sniper 0.7, the M249 0.9, the Barrett 1.0,
        /// the RPG-7 1.0, a 40 mm launcher 0.35. A suppressor takes it down to a third (the gas is trapped and slowed).
        /// </summary>
        public static float BlastPower(string category, string caliber, bool hasProjectile, bool suppressed)
        {
            float p;
            if (hasProjectile) p = string.Equals(caliber, "40mm", StringComparison.OrdinalIgnoreCase) ? 0.35f : 1f;
            else if (string.Equals(caliber, "50bmg", StringComparison.OrdinalIgnoreCase)) p = 1f;
            else if (string.Equals(caliber, "22lr", StringComparison.OrdinalIgnoreCase)) p = 0.12f;
            else switch (category)
                {
                    case "pistol": p = 0.28f; break;
                    case "smg": p = 0.32f; break;
                    case "shotgun": p = 0.65f; break;
                    case "sniper": p = 0.7f; break;
                    case "lmg": p = 0.9f; break;
                    default: p = 0.55f; break;
                }
            return suppressed ? p * 0.33f : p;
        }

        /// <summary>1 with the muzzle on the surface, falling to 0.35 at <see cref="BlastReach"/>; 0 beyond it.</summary>
        public static float Proximity(float distance)
        {
            if (distance < 0f) distance = 0f;
            if (distance > BlastReach) return 0f;
            return 1f - 0.65f * distance / BlastReach;
        }

        /// <summary>Particles of one blast (dust / spray puffs plus bits): 2 for a .22 barely stirring the dirt up to about 22 for the heavy guns on the ground.</summary>
        public static int BlastCount(float power, float proximity)
        {
            if (power <= 0.01f || proximity <= 0f) return 0;
            return Math.Max(1, (int)Math.Round((2 + 20 * power) * proximity));
        }

        /// <summary>The RPG backblast kicks up material from the ground behind the shooter within this height of the launch point (blocks).</summary>
        public const float BackblastGround = 2.6f;

        // ------------------------------------------------------------------ terrain echoes

        public const float SpeedOfSound = 343f;
        public const int EchoRays = 12;
        /// <summary>Surfaces further than this are not scanned (blocks).</summary>
        public const float EchoScanRange = 300f;
        public const int MaxEchoesPerShot = 3;
        public const int MaxEchoDelayMs = 2500;
        /// <summary>Two echoes of one shot must differ by this many ms to count as distinct (closer ones merge into the stronger).</summary>
        public const int MinEchoSeparationMs = 120;
        /// <summary>An echo arriving less than this many metres of path after the direct sound is part of it, not an echo.</summary>
        public const float MinExtraPathM = 20f;
        public const float MinEchoGain = 0.035f;
        /// <summary>Echoes of a suppressed shot: one at most, at this fraction of the gain.</summary>
        public const float SuppressedEchoScale = 0.2f;
        /// <summary>A wall must score this to echo (foliage walls need it too, at half the gain).</summary>
        public const float MinWall = 0.5f;
        /// <summary>The listener has to move this far (blocks) before the rays are cast again, or this long (ms) has to pass.</summary>
        public const float RescanMoveM = 6f;
        public const long RescanMaxAgeMs = 20000;
        /// <summary>Raycast budget: at most this many rays per second over everything.</summary>
        public const int MaxRaysPerSecond = 24;
        /// <summary>Concurrent echo voices (scheduled or playing).</summary>
        public const int MaxEchoVoices = 8;
        /// <summary>Minimum time between two echo sets (ms): full-auto fire echoes in a rolling pattern instead of stacking every shot.</summary>
        public const long EchoSetCooldownMs = 280;
        /// <summary>Foliage hits (of the rays) from which the forest gives a diffuse tail.</summary>
        public const int ForestMinHits = 3;
        public const float ForestRange = 80f;

        public static double Dist(double ax, double ay, double az, double bx, double by, double bz)
        {
            double dx = ax - bx, dy = ay - by, dz = az - bz;
            return Math.Sqrt(dx * dx + dy * dy + dz * dz);
        }

        /// <summary>Spreading loss of the reflected path: 0.7 (the surface reflects most of the low end) at 0 m, 0.35 at 60 m of path, 0.12 at 300 m.</summary>
        public static float PathGain(float pathM, float wall, bool foliage)
        {
            float g = 0.7f / (1f + pathM / 60f) * (float)Math.Pow(Math.Max(0f, Math.Min(1f, wall)), 1.5);
            return foliage ? g * 0.5f : g;
        }

        /// <summary>
        /// Turns the surfaces around the listener into echoes of a shot at (sx,sy,sz) heard at (lx,ly,lz): each surface delays the shot by its reflected
        /// path (shooter to surface to listener) over the speed of sound, minus nothing (the echo is scheduled from the moment of the shot); the
        /// strongest <see cref="MaxEchoesPerShot"/> distinct ones are kept, a forest (several foliage hits close by) adds one diffuse short tail.
        /// Returns the number of plans written to <paramref name="plans"/> (at least <see cref="MaxEchoesPerShot"/> + 1 long).
        /// </summary>
        public static int PlanEchoes(EchoSurface[] surfaces, int count, double sx, double sy, double sz, double lx, double ly, double lz,
            float loudness, bool suppressed, EchoPlan[] plans)
        {
            if (surfaces == null || plans == null || count <= 0) return 0;
            double direct = Dist(sx, sy, sz, lx, ly, lz);
            float vol = 0.5f + 0.5f * Math.Max(0f, Math.Min(1f, loudness));
            float scale = suppressed ? SuppressedEchoScale : 1f;
            int max = suppressed ? 1 : MaxEchoesPerShot;

            int n = 0;
            // candidates, strongest first (insertion into a tiny sorted list)
            for (int i = 0; i < count; i++)
            {
                EchoSurface s = surfaces[i];
                if (s.Range <= 0f || s.Wall < MinWall) continue;
                float path = (float)(Dist(sx, sy, sz, s.X, s.Y, s.Z) + Dist(s.X, s.Y, s.Z, lx, ly, lz));
                if (path - direct < MinExtraPathM) continue;
                int delay = (int)(path / SpeedOfSound * 1000f);
                if (delay > MaxEchoDelayMs) continue;
                float gain = PathGain(path, s.Wall, s.Foliage) * vol * scale;
                if (gain < MinEchoGain) continue;
                // distinct: merge with an existing echo that is too close in time (keep the stronger)
                int merged = -1;
                for (int k = 0; k < n; k++) if (Math.Abs(plans[k].DelayMs - delay) < MinEchoSeparationMs) { merged = k; break; }
                if (merged >= 0)
                {
                    if (gain > plans[merged].Gain) plans[merged] = new EchoPlan { Surface = i, DelayMs = delay, Gain = gain, Pitch = EchoPitch(path), PathM = path };
                    continue;
                }
                if (n < plans.Length - 1) plans[n++] = new EchoPlan { Surface = i, DelayMs = delay, Gain = gain, Pitch = EchoPitch(path), PathM = path };
            }
            // keep the strongest `max`
            for (int a = 0; a < n; a++)
                for (int b = a + 1; b < n; b++)
                    if (plans[b].Gain > plans[a].Gain) { EchoPlan t = plans[a]; plans[a] = plans[b]; plans[b] = t; }
            if (n > max) n = max;

            // the forest: several foliage hits within ForestRange give one diffuse short tail (no direction), not for suppressed shots
            if (!suppressed && n < plans.Length)
            {
                int hits = 0; float sum = 0;
                for (int i = 0; i < count; i++)
                    if (surfaces[i].Range > 0f && surfaces[i].Foliage && surfaces[i].Range <= ForestRange) { hits++; sum += surfaces[i].Range; }
                if (hits >= ForestMinHits)
                {
                    float mean = sum / hits;
                    float path = (float)direct + 2f * mean;   // a short tail: the average round trip to the trees around
                    int delay = (int)(path / SpeedOfSound * 1000f);
                    float gain = 0.22f * Math.Min(1f, hits / (float)EchoRays * 2f) * vol / (1f + mean / 80f);
                    if (gain >= MinEchoGain && delay <= MaxEchoDelayMs && path - direct >= 8f)
                        plans[n++] = new EchoPlan { Surface = -1, DelayMs = delay, Gain = gain, Pitch = 0.8f, PathM = path };
                }
            }
            return n;
        }

        /// <summary>A further echo is lower and duller: 0.94 at 40 m of path down to 0.80 at 600 m.</summary>
        public static float EchoPitch(float pathM) => 0.94f - 0.14f * Math.Min(1f, Math.Max(0f, pathM / 600f));

        /// <summary>Which echo file (0 pistol, 1 rifle, 2 heavy) a shot gets: from its distant file when it has one, else from the ear-ring loudness; suppressed shots by name.</summary>
        public static int EchoClass(string distantPath, float ring, string closePath, bool suppressed)
        {
            if (!string.IsNullOrEmpty(distantPath))
            {
                if (distantPath.EndsWith("distant-pistol", StringComparison.Ordinal)) return 0;
                if (distantPath.EndsWith("distant-heavy", StringComparison.Ordinal)) return 2;
                return 1;
            }
            if (suppressed) return closePath != null && closePath.IndexOf("pistol", StringComparison.Ordinal) >= 0 ? 0 : 1;
            return ring <= 0.5f ? 0 : ring >= 0.95f ? 2 : 1;
        }

        public static readonly string[] EchoFiles = { "modernarsenal:sounds/world/echo-pistol", "modernarsenal:sounds/world/echo-rifle", "modernarsenal:sounds/world/echo-heavy" };
    }
}
