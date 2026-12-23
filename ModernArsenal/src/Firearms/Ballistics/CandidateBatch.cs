using System;
using Vintagestory.API.MathTools;

namespace ModernArsenal.Firearms.Ballistics
{
    /// <summary>A straight stretch from (X0, Y0, Z0) to (X1, Y1, Z1) that a pellet prepares its entity candidates for (see <see cref="IFlightWorld.PrepareBatch"/>).</summary>
    public struct FlightSegment
    {
        public double X0, Y0, Z0, X1, Y1, Z1;
    }

    /// <summary>The volume of one <c>GetEntitiesAround</c>: a vertical cylinder around (X, Y, Z), horizontal radius H, vertical half height V.</summary>
    public struct CandidateCylinder
    {
        public double X, Y, Z, H, V;
    }

    /// <summary>
    /// review-2026-12 (perf): one entity lookup per shot and tick instead of one per pellet. In realistic mode every live pellet prepared its own
    /// candidates about once per 20 ms server tick, so a birdshot shell (24 pellets) or #4 buck (27) cost about 25 <c>GetEntitiesAround</c> a tick
    /// for its whole flight. The pellets of a shot fly close together, so one cylinder around all of their stretches is barely bigger than one
    /// pellet's. Pure geometry here; <see cref="CandidateBatcher{T}"/> uses it.
    /// <para>The rule that keeps the results identical: every pellet still gets exactly its own candidates. The shared set is only used for a
    /// pellet whose own cylinder lies inside the shared one (so the shared set is a superset of its own lookup), and it is narrowed with the very
    /// test the lookup makes. Pellets far from the others (ricochets) are left out of the shared cylinder and look up on their own.</para>
    /// </summary>
    public static class CandidateBatch
    {
        /// <summary>Slack (m) on the shared cylinder, so float rounding of the lookup ranges can never cut off part of a member's own cylinder.</summary>
        public const double Pad = 0.01;
        /// <summary>The fixed cost of one lookup (its list, its result array, the call) in chunk walks, for <see cref="Choose"/>.</summary>
        public const long CallCost = 1;

        /// <summary>
        /// The cylinder that <see cref="VsFlightWorld"/> looks up for one pellet's stretch, bit for bit as <see cref="ShotTracer.Candidates"/> with
        /// <see cref="ShotTracer.CandidateVolume"/> computes it (length + 2 m, radius half that + 4 m). False when the stretch is too short to need any.
        /// </summary>
        public static bool PelletVolume(double x0, double y0, double z0, double x1, double y1, double z1, out CandidateCylinder c)
        {
            c = default;
            double ex = x0 - x1, ey = y0 - y1, ez = z0 - z1;
            double len = (float)Math.Sqrt(ex * ex + ey * ey + ez * ez);   // as Vec3d.DistanceTo, which returns a float
            if (len < 0.05) return false;
            double dx = (x1 - x0) / len, dy = (y1 - y0) / len, dz = (z1 - z0) / len;
            double maxDist = len + 2.0;
            c.X = x0 + dx * maxDist * 0.5;
            c.Y = y0 + dy * maxDist * 0.5;
            c.Z = z0 + dz * maxDist * 0.5;
            c.H = c.V = maxDist * 0.5 + 4.0;
            return true;
        }

        public static bool PelletVolume(in FlightSegment s, out CandidateCylinder c) => PelletVolume(s.X0, s.Y0, s.Z0, s.X1, s.Y1, s.Z1, out c);

        /// <summary>
        /// What one lookup of <paramref name="c"/> costs: the chunks <c>GetEntitiesAround</c> walks (its box of 32-block chunks, by the same float
        /// ranges and truncation), each with every entity in it run through the filter. The shared lookup is only made when it walks no more
        /// chunks than its members' own lookups would together, plus <see cref="CallCost"/> for each lookup saved, so it never does more world
        /// work than the lookups it replaces.
        /// </summary>
        public static long ChunkCost(in CandidateCylinder c)
        {
            float hr = (float)c.H, vr = (float)c.V;
            long nx = (int)((c.X + hr) / 32.0) - (int)((c.X - hr) / 32.0) + 1;
            long ny = (int)((c.Y + vr) / 32.0) - (int)((c.Y - vr) / 32.0) + 1;
            long nz = (int)((c.Z + hr) / 32.0) - (int)((c.Z - hr) / 32.0) + 1;
            return nx * ny * nz;
        }

        /// <summary>True when <paramref name="inner"/> lies inside <paramref name="outer"/> with half the <see cref="Pad"/> to spare.</summary>
        public static bool Contains(in CandidateCylinder outer, in CandidateCylinder inner)
        {
            double dx = inner.X - outer.X, dz = inner.Z - outer.Z;
            return Math.Sqrt(dx * dx + dz * dz) + inner.H + Pad * 0.5 <= outer.H
                && Math.Abs(inner.Y - outer.Y) + inner.V + Pad * 0.5 <= outer.V;
        }

        /// <summary>
        /// A cylinder that contains every member cylinder (<paramref name="member"/>[i]) with <see cref="Pad"/> to spare: centred on their bounding
        /// box, radius to the farthest reach. Not the smallest possible one, but within a few percent of it for a pattern of pellets.
        /// </summary>
        public static CandidateCylinder Union(CandidateCylinder[] cyls, int n, bool[] member)
        {
            double minX = double.MaxValue, maxX = double.MinValue, minY = double.MaxValue, maxY = double.MinValue, minZ = double.MaxValue, maxZ = double.MinValue;
            for (int i = 0; i < n; i++)
            {
                if (!member[i]) continue;
                CandidateCylinder c = cyls[i];
                minX = Math.Min(minX, c.X - c.H); maxX = Math.Max(maxX, c.X + c.H);
                minY = Math.Min(minY, c.Y - c.V); maxY = Math.Max(maxY, c.Y + c.V);
                minZ = Math.Min(minZ, c.Z - c.H); maxZ = Math.Max(maxZ, c.Z + c.H);
            }
            var u = new CandidateCylinder { X = (minX + maxX) * 0.5, Y = (minY + maxY) * 0.5, Z = (minZ + maxZ) * 0.5 };
            double h = 0, v = 0;
            for (int i = 0; i < n; i++)
            {
                if (!member[i]) continue;
                CandidateCylinder c = cyls[i];
                double dx = c.X - u.X, dz = c.Z - u.Z;
                h = Math.Max(h, Math.Sqrt(dx * dx + dz * dz) + c.H);
                v = Math.Max(v, Math.Abs(c.Y - u.Y) + c.V);
            }
            u.H = h + Pad;
            u.V = v + Pad;
            return u;
        }

        /// <summary>
        /// The shared lookup for <paramref name="n"/> pellet cylinders: the union of all of them when that is worth it (its <see cref="ChunkCost"/>
        /// at most the sum of the members' own), else the pellet farthest from the others is left out (it looks up on its own) and the rest is
        /// tried again. Returns the member count (0 = no shared lookup; one member alone is never shared) and marks the members in
        /// <paramref name="member"/> (length at least <paramref name="n"/>).
        /// </summary>
        public static int Choose(CandidateCylinder[] cyls, int n, bool[] member, out CandidateCylinder shared)
        {
            shared = default;
            for (int i = 0; i < n; i++) member[i] = true;
            int m = n;
            while (m >= 2)
            {
                CandidateCylinder u = Union(cyls, n, member);
                long sum = 0;
                for (int i = 0; i < n; i++) if (member[i]) sum += ChunkCost(cyls[i]) + CallCost;
                if (ChunkCost(u) + CallCost <= sum) { shared = u; return m; }
                // the outlier: largest summed distance to the other members (robust: a far ricochet pulls the union's centre, not the core)
                int worst = -1;
                double far = double.MinValue;
                for (int i = 0; i < n; i++)
                {
                    if (!member[i]) continue;
                    double d = 0;
                    for (int j = 0; j < n; j++)
                    {
                        if (j == i || !member[j]) continue;
                        double dx = cyls[i].X - cyls[j].X, dy = cyls[i].Y - cyls[j].Y, dz = cyls[i].Z - cyls[j].Z;
                        d += Math.Sqrt(dx * dx + dy * dy + dz * dz);
                    }
                    if (d > far) { far = d; worst = i; }
                }
                member[worst] = false;
                m--;
            }
            for (int i = 0; i < n; i++) member[i] = false;
            return 0;
        }
    }

    /// <summary>
    /// review-2026-12 (perf): the entity candidates of a flight's pellets with one lookup per <see cref="Begin"/> .. <see cref="End"/> (one
    /// <see cref="Flight.Advance"/>) for all pellets that fit the shared cylinder (<see cref="CandidateBatch"/>), and a lookup of their own for the
    /// rest and outside a batch (exactly as before). Generic so the tests can count lookups on a fake world; <see cref="VsFlightWorld"/> uses it
    /// with entities. No allocation per pellet in the shared path except when a pellet's narrowed count changes.
    /// </summary>
    internal sealed class CandidateBatcher<T> where T : class
    {
        /// <summary>The world lookup: everything the lookup's filter accepts in the cylinder (VsFlightWorld: GetEntitiesAround(centre, (float)H, (float)V, filter)).</summary>
        private readonly Func<CandidateCylinder, T[]> lookup;
        /// <summary>
        /// The same test the lookup makes on one item, at narrowing time: filter and range, with the lookup's float ranges (centre, horizontal
        /// range squared as float, vertical range). Re-run on the shared set, so something that stopped qualifying since the shared lookup
        /// (a body that died) drops out like it would from a lookup of its own.
        /// </summary>
        private readonly Func<T, Vec3d, float, float, bool> keep;

        private CandidateCylinder[] cyls = new CandidateCylinder[0];
        private bool[] member = new bool[0];
        private bool active;
        private CandidateCylinder shared;
        private T[] sharedSet;
        private T[] tmp = Array.Empty<T>();
        private readonly Vec3d mid = new Vec3d();

        /// <summary>World lookups made so far (shared and own; for the tests and diagnostics).</summary>
        public int Lookups;
        /// <summary>Pellet candidate sets answered from the shared lookup.</summary>
        public int Shared;

        public CandidateBatcher(Func<CandidateCylinder, T[]> lookup, Func<T, Vec3d, float, float, bool> keep)
        {
            this.lookup = lookup;
            this.keep = keep;
        }

        /// <summary>The stretches the pellets will prepare first in this advance: makes the shared lookup when two or more fit one.</summary>
        public void Begin(FlightSegment[] segs, int n)
        {
            End();
            if (n < 2) return;
            if (cyls.Length < n) { cyls = new CandidateCylinder[n]; member = new bool[n]; }
            int k = 0;
            for (int i = 0; i < n; i++) if (CandidateBatch.PelletVolume(segs[i], out CandidateCylinder c)) cyls[k++] = c;
            if (k < 2 || CandidateBatch.Choose(cyls, k, member, out shared) < 2) return;
            sharedSet = lookup(shared) ?? Array.Empty<T>();
            Lookups++;
            active = true;
        }

        /// <summary>Drops the shared set (the world moves on before the next advance).</summary>
        public void End()
        {
            active = false;
            sharedSet = null;
        }

        /// <summary>
        /// The candidates for one pellet's stretch: from the shared set when its cylinder fits inside the shared one, else its own lookup.
        /// <paramref name="scratch"/> is the pellet's own reusable array slot (<see cref="FlightPellet.CandidateScratch"/>).
        /// </summary>
        public T[] Candidates(ref object scratch, double x0, double y0, double z0, double x1, double y1, double z1)
        {
            if (!CandidateBatch.PelletVolume(x0, y0, z0, x1, y1, z1, out CandidateCylinder own)) return Array.Empty<T>();
            if (!active || !CandidateBatch.Contains(shared, own))
            {
                Lookups++;
                return lookup(own) ?? Array.Empty<T>();
            }
            Shared++;
            T[] all = sharedSet;
            if (all.Length == 0) return all;
            if (tmp.Length < all.Length) tmp = new T[all.Length];
            // the lookup's own ranges: GetEntitiesAround gets (float)r for both and squares the horizontal one as a float
            float hr = (float)own.H, vr = (float)own.V;
            float hrSq = hr * hr;
            mid.Set(own.X, own.Y, own.Z);
            int k = 0;
            foreach (T e in all) if (keep(e, mid, hrSq, vr)) tmp[k++] = e;
            if (k == all.Length) { Array.Clear(tmp, 0, k); return all; }   // the common case: the pellet sees everything the shot sees (shared, read-only)
            if (k == 0) return Array.Empty<T>();
            T[] buf = scratch as T[];
            if (buf == null || buf.Length != k) { buf = new T[k]; scratch = buf; }
            Array.Copy(tmp, buf, k);
            Array.Clear(tmp, 0, k);
            return buf;
        }
    }
}
