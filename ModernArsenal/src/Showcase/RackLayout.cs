using Vintagestory.API.Client;
using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using ModernArsenal.Firearms;
using ModernArsenal.Restoration;
using ModernArsenal.Shared;
using Vintagestory.API.Common;
using Vintagestory.API.MathTools;
using Vintagestory.API.Util;

namespace ModernArsenal.Showcase
{
    /// <summary>
    /// Geometry of the gun rack (units of 1/16 block, "south" frame: wall plate at +z, guns hang in front of it at -z; the block's
    /// rotateY turns it). Numbers repeat tools/modelgen-rack.js (PEG_TOP, PEG_X, PEG_Z): keep them in sync.
    /// Every gun is posed from its REAL mesh bounds (composite mesh incl. attachments and camo), at ONE shared world scale
    /// (<see cref="WorldScale"/>, the same as leaned and floor-stored guns) so a carbine is shorter than a Barrett and a pistol is
    /// pistol sized; long guns overhang the board like spears on the vanilla tool rack (only the very longest are capped at <see cref="MaxLenLong"/>).
    /// Long guns rest on two pegs at the lowest mesh point above them; a pistol hangs centred on one middle hook.
    /// v060-fix2-rack: at true size a gun (2.6 to 5.6 u) is taller than a fixed row (3.6 u), so the pegs are no longer fixed. The placed
    /// board (gunrack-board.json) has no pegs; the block entity draws each gun's own pegs (or pistol hook) under it, and
    /// <see cref="Arrange"/> moves each gun up or down from its nominal row (<see cref="PegTop"/>) just far enough that its outline
    /// (a per-column profile of the real mesh, so a magazine can sit over the stock of the gun below) clears its neighbours and stays in
    /// the block. Only when the guns together are taller than the block do they overlap, evenly, and the rows alternate front / back on
    /// the pegs (<see cref="IsBackRow"/>). An empty row shows its nominal pegs where no gun covers them.
    /// </summary>
    public static class RackLayout
    {
        public const int Slots = 4;
        /// <summary>Most long guns on one rack (pistols: all 4 slots).</summary>
        public const int MaxLong = 3;
        /// <summary>Nominal peg tops of the 4 rows (an empty rack, and where a gun goes when it fits there).</summary>
        public static readonly float[] PegTop = { 12.2f, 8.6f, 5.0f, 1.4f };
        public const float RowHeight = 4f;        // nominal selection box band per slot
        /// <summary>v060-fix-back: item mesh scale of every racked, leaned and floor-stored gun (0.5 = true size; 0.55 = 1.1x, a little
        /// over true size like vanilla's held tools). tools/datagen/gen.js storage() uses the same factor: keep them in sync.</summary>
        public const float WorldScale = 0.55f;
        public const float ZFront = 12.75f, ZBack = 13.75f;   // gun side plane: alternate rows (pegs span z 11.6..15.2; lip to 12.2, wall plate from 14.5)
        public const float ZMin = 12.25f, ZMax = 14.45f;      // a thick gun (Barrett, M249) is pulled in so it stays between the lip and the wall plate
        /// <summary>v060-fix2-rack: front face of a pistol on its longer hook (gunrack-pistolhook.json lip 10.4..11.0), in front of every long gun.</summary>
        public const float ZPistolFront = 11.05f;
        public const float MaxHeight = 8f;        // only a sanity cap: the tallest guns (Barrett with bipod and scope) are ~6 u at WorldScale
        public const float MaxLenLong = 26f, MaxLenPistol = 8.2f;   // u; a Barrett is 25.5 u at WorldScale, a Lewis 22.6, an M4 14.9
        public const float PadHeight = 0.1f;      // felt pad on top of each peg (tools/modelgen-rack.js PAD_H)
        public const float PegCentreDx = 4.1f;    // the two pegs sit this far left / right of the block centre (PEG_X)
        public const float PegHalfSpan = 0.7f;    // gun mesh within this distance of a peg centre (along the gun) counts as resting on it
        public const float MaxSink = 1.2f;        // a low part (magazine, grip) under a peg may poke through it by at most this much
        // v060-fix2-rack: layout
        public const float PegHalfW = 0.3f;       // half width of a peg bar along the gun (modelgen-rack.js: PEG_X span less 2 x 0.4)
        public const float PegBelow = 0.7f, PegAbove = 0.6f;   // peg body below the rest line (pad + bar), upturned lip above it
        public const float Gap = 0.35f;           // clearance between two guns (and their pegs)
        public const float Bottom = 0.1f, Top = 15.9f;   // guns stay inside the block (a rack above or below is not entered)
        public const float ColW = 0.25f;          // profile column width (u along the gun)
        public const float ColSpan = 15f;         // the profile covers -ColSpan..+ColSpan around the block centre
        public static readonly int Cols = (int)(2f * ColSpan / ColW);

        public static bool IsRackable(ItemStack st) => st?.Collectible is MAItemFirearm || st?.Collectible is MAItemRustedGun;

        public static bool IsPistol(IWorldAccessor world, ItemStack st)
        {
            if (st?.Collectible is MAItemFirearm) return FirearmProps.FromStack(st).IsPistol;
            RustedProps rp = RustedProps.FromStack(st);
            if (rp == null || string.IsNullOrEmpty(rp.GunCode)) return false;
            Item gun = world.GetItem(new AssetLocation(rp.GunCode));
            return gun != null && FirearmProps.FromCollectible(gun).IsPistol;
        }

        /// <summary>How one gun hangs: scale, rest point (item-mesh space) and its outline relative to the rest line, in rack units.</summary>
        public sealed class Fit
        {
            public bool Pistol;
            public float S, Cx, RestY, MidZ, HalfZ;
            /// <summary>Per column (x = -ColSpan + (c + 0.5) * ColW from the block centre): lowest / highest gun or peg point relative to
            /// the rest line (u); +inf / -inf where the column is empty.</summary>
            public float[] Lo, Hi;
            public float LoMin, HiMax;
            /// <summary>v060-fix2-rack: the pegs (a pistol: the one hook): offset along the gun from the block centre and the felt pad top
            /// relative to the rest line (u, 0 for the higher peg).</summary>
            public float[] PegDx, PegRel;
        }

        private static readonly ConditionalWeakTable<MeshData, Fit>[] fitCache = { new ConditionalWeakTable<MeshData, Fit>(), new ConditionalWeakTable<MeshData, Fit>() };

        /// <summary>Measures a gun mesh, cached per mesh instance (the rack meshes come from a cache and are never modified).</summary>
        public static Fit MeasureCached(MeshData src, bool pistol)
        {
            ConditionalWeakTable<MeshData, Fit> t = fitCache[pistol ? 1 : 0];
            lock (t)
            {
                if (t.TryGetValue(src, out Fit f)) return f;
                f = Measure(src, pistol);
                t.Add(src, f);
                return f;
            }
        }

        public static Fit Measure(MeshData src, bool pistol)
        {
            var f = new Fit { Pistol = pistol, Lo = new float[Cols], Hi = new float[Cols] };
            for (int c = 0; c < Cols; c++) { f.Lo[c] = float.PositiveInfinity; f.Hi[c] = float.NegativeInfinity; }
            int n = src.VerticesCount;
            float[] xyz = src.xyz;
            if (n == 0) { f.S = WorldScale; f.LoMin = 0f; f.HiMax = 0f; f.PegDx = new float[0]; f.PegRel = new float[0]; return f; }
            float minX = float.MaxValue, minY = float.MaxValue, minZ = float.MaxValue, maxX = float.MinValue, maxY = float.MinValue, maxZ = float.MinValue;
            for (int i = 0; i < n; i++)
            {
                float x = xyz[i * 3], y = xyz[i * 3 + 1], z = xyz[i * 3 + 2];
                if (x < minX) minX = x;
                if (x > maxX) maxX = x;
                if (y < minY) minY = y;
                if (y > maxY) maxY = y;
                if (z < minZ) minZ = z;
                if (z > maxZ) maxZ = z;
            }
            float len = Math.Max(0.01f, (maxX - minX) * 16f), hgt = Math.Max(0.01f, (maxY - minY) * 16f);
            float s = Math.Min(WorldScale, Math.Min((pistol ? MaxLenPistol : MaxLenLong) / len, MaxHeight / hgt));
            // A pistol (~4 u long) cannot span two pegs: it hangs centred on one middle hook, resting on the lowest part over the hook
            // (frame, trigger guard), a low part sinking at most 2 x MaxSink.
            float cx = (minX + maxX) / 2f, restY = minY;
            if (pistol)
            {
                float low = float.MaxValue;
                for (int i = 0; i < n; i++)
                {
                    float dx = (xyz[i * 3] - cx) * s * 16f, y = xyz[i * 3 + 1];
                    if (Math.Abs(dx) <= PegHalfSpan * 1.6f && y < low) low = y;
                }
                if (low != float.MaxValue) restY = Math.Min(low, minY + MaxSink * 2f / s / 16f);
            }
            f.S = s; f.Cx = cx; f.MidZ = (minZ + maxZ) / 2f; f.HalfZ = (maxZ - minZ) * 16f * s / 2f;

            // outline: every triangle covers the columns of its x range with its y range (exact for the axis-aligned boxes of a
            // VS shape, conservative for rotated ones); a mesh without indices falls back to its vertices
            float k = s * 16f;
            int[] idx = src.Indices;
            int ni = idx == null ? 0 : src.IndicesCount;
            if (ni >= 3)
            {
                for (int t = 0; t + 2 < ni; t += 3)
                {
                    int a = idx[t] * 3, b = idx[t + 1] * 3, c = idx[t + 2] * 3;
                    float x0 = Math.Min(xyz[a], Math.Min(xyz[b], xyz[c])), x1 = Math.Max(xyz[a], Math.Max(xyz[b], xyz[c]));
                    float y0 = Math.Min(xyz[a + 1], Math.Min(xyz[b + 1], xyz[c + 1])), y1 = Math.Max(xyz[a + 1], Math.Max(xyz[b + 1], xyz[c + 1]));
                    Mark(f, (x0 - cx) * k, (x1 - cx) * k, (y0 - restY) * k, (y1 - restY) * k);
                }
            }
            else
            {
                for (int i = 0; i < n; i++)
                {
                    float x = (xyz[i * 3] - cx) * k, y = (xyz[i * 3 + 1] - restY) * k;
                    Mark(f, x, x, y, y);
                }
            }
            if (pistol)
            {
                f.PegDx = new[] { 0f };
                f.PegRel = new[] { 0f };
            }
            else
            {
                // v060-fix2-rack: the two pegs go where the gun's underside is (each peg's felt pad touches the lowest part over it), near
                // their nominal places but not under a magazine, grip or bipod that hangs below the body: the barrel / handguard and the
                // stock rest on them, like a real wall rack. The higher peg is the rest line.
                ChoosePegs(f, out float dxL, out float uL, out float dxR, out float uR);
                float rel = Math.Max(uL, uR);
                restY += rel / k;
                for (int c = 0; c < Cols; c++) { f.Lo[c] -= rel; f.Hi[c] -= rel; }
                f.PegDx = new[] { dxL, dxR };
                f.PegRel = new[] { uL - rel, uR - rel };
            }
            f.RestY = restY;
            // the gun's own pegs / hook belong to its outline (the gun below must clear them too)
            for (int p = 0; p < f.PegDx.Length; p++) Mark(f, f.PegDx[p] - PegHalfW, f.PegDx[p] + PegHalfW, f.PegRel[p] - PegBelow, f.PegRel[p] + PegAbove);
            f.LoMin = float.PositiveInfinity; f.HiMax = float.NegativeInfinity;
            for (int c = 0; c < Cols; c++)
            {
                if (f.Lo[c] < f.LoMin) f.LoMin = f.Lo[c];
                if (f.Hi[c] > f.HiMax) f.HiMax = f.Hi[c];
            }
            return f;
        }

        public const float PegMinDx = 1.6f, PegMaxDx = 6.2f;   // a peg stays between the posts (1.2 u) and off the middle hook

        /// <summary>Picks the two peg places under a long gun: per side the place that keeps the underside high (barrel, handguard, stock;
        /// not a magazine, grip or bipod hanging below) and near the nominal peg, both pegs at a similar height.</summary>
        private static void ChoosePegs(Fit f, out float dxL, out float uL, out float dxR, out float uR)
        {
            var cand = new List<float[]>[] { new List<float[]>(), new List<float[]>() };
            for (int side = 0; side < 2; side++)
            {
                float sg = side == 0 ? -1f : 1f;
                for (float a = PegMinDx; a <= PegMaxDx + 1e-3f; a += ColW)
                {
                    float dx = sg * a, u = Underside(f, dx);
                    if (!float.IsNaN(u)) cand[side].Add(new[] { dx, u, u - 0.35f * Math.Abs(a - PegCentreDx) });
                }
            }
            dxL = -PegCentreDx; dxR = PegCentreDx; uL = float.PositiveInfinity;
            for (int c = 0; c < Cols; c++) uL = Math.Min(uL, f.Lo[c]);
            if (float.IsInfinity(uL)) uL = 0f;
            uR = uL;
            if (cand[0].Count == 0 || cand[1].Count == 0) return;   // nothing over a peg place (not a real gun): nominal pegs under the lowest point
            float best = float.NegativeInfinity;
            foreach (float[] l in cand[0])
                foreach (float[] r in cand[1])
                {
                    float sc = l[2] + r[2] - 0.5f * Math.Abs(l[1] - r[1]);
                    if (sc > best) { best = sc; dxL = l[0]; uL = l[1]; dxR = r[0]; uR = r[1]; }
                }
        }

        /// <summary>Lowest gun point over a peg at <paramref name="dx"/> (NaN where the gun does not cover the whole peg width).</summary>
        private static float Underside(Fit f, float dx)
        {
            int c0 = (int)Math.Floor((dx - PegHalfW + ColSpan) / ColW), c1 = (int)Math.Floor((dx + PegHalfW + ColSpan) / ColW);
            if (c0 < 0 || c1 >= Cols) return float.NaN;
            float u = float.PositiveInfinity;
            for (int c = c0; c <= c1; c++)
            {
                if (float.IsInfinity(f.Lo[c])) return float.NaN;
                u = Math.Min(u, f.Lo[c]);
            }
            return u;
        }

        private static void Mark(Fit f, float x0, float x1, float y0, float y1)
        {
            int c0 = Math.Max(0, (int)Math.Floor((x0 + ColSpan) / ColW)), c1 = Math.Min(Cols - 1, (int)Math.Floor((x1 + ColSpan) / ColW));
            for (int c = c0; c <= c1; c++)
            {
                if (y0 < f.Lo[c]) f.Lo[c] = y0;
                if (y1 > f.Hi[c]) f.Hi[c] = y1;
            }
        }

        /// <summary>Smallest rest-line distance (u) between gun <paramref name="above"/> and gun <paramref name="below"/> at which their
        /// outlines (with pegs) do not touch, plus <see cref="Gap"/>. Very negative when they share no column.</summary>
        public static float Separation(Fit above, Fit below)
        {
            float d = -1000f;
            for (int c = 0; c < Cols; c++)
            {
                if (float.IsInfinity(above.Lo[c]) || float.IsInfinity(below.Hi[c])) continue;
                float need = below.Hi[c] - above.Lo[c];
                if (need > d) d = need;
            }
            return d + Gap;
        }

        /// <summary>
        /// Rest-line heights (u, = peg top + pad) of the guns in the 4 slots (NaN for an empty slot). Each gun stays as close to its nominal
        /// row as the outlines allow (top-down, slot order kept) and inside the block; if the guns cannot all fit without touching, every
        /// pair gives up the same overlap (the smallest that fits).
        /// </summary>
        public static float[] Arrange(Fit[] fits)
        {
            var rest = new float[Slots];
            var occ = new List<int>();
            for (int i = 0; i < Slots; i++) { rest[i] = float.NaN; if (i < fits.Length && fits[i] != null) occ.Add(i); }
            int n = occ.Count;
            if (n == 0) return rest;
            var L = new float[n]; var U = new float[n]; var d = new float[n, n];
            for (int a = 0; a < n; a++)
            {
                Fit f = fits[occ[a]];
                L[a] = Bottom - f.LoMin; U[a] = Top - f.HiMax;
                if (L[a] > U[a]) L[a] = U[a] = (L[a] + U[a]) / 2f;   // taller than the block: centred (only the sanity cap allows this)
                for (int b = a + 1; b < n; b++) d[a, b] = Separation(f, fits[occ[b]]);
            }
            float over = 0f;
            if (!Feasible(n, L, U, d, 0f, out _, out _))
            {
                float lo = 0f, hi = 32f;
                for (int it = 0; it < 30; it++) { float mid = (lo + hi) / 2f; if (Feasible(n, L, U, d, mid, out _, out _)) hi = mid; else lo = mid; }
                over = hi;
            }
            Feasible(n, L, U, d, over, out float[] loF, out float[] hiF);
            // targets: the nominal rows, with neighbours that are too close for each other pushed apart evenly (least squares under the
            // neighbour distances: pool adjacent violators on z = y + cumulative distance, which must not increase down the rack)
            var target = new float[n];
            var D = new float[n];
            for (int a = 1; a < n; a++) D[a] = D[a - 1] + d[a - 1, a] - over;
            var blockSum = new List<float>(); var blockLen = new List<int>();
            for (int a = 0; a < n; a++)
            {
                blockSum.Add(PegTop[occ[a]] + PadHeight + D[a]); blockLen.Add(1);
                while (blockSum.Count > 1)
                {
                    int k = blockSum.Count - 1;
                    if (blockSum[k] / blockLen[k] <= blockSum[k - 1] / blockLen[k - 1]) break;
                    blockSum[k - 1] += blockSum[k]; blockLen[k - 1] += blockLen[k];
                    blockSum.RemoveAt(k); blockLen.RemoveAt(k);
                }
            }
            for (int b = 0, a = 0; b < blockSum.Count; b++)
                for (int i = 0; i < blockLen[b]; i++, a++) target[a] = blockSum[b] / blockLen[b] - D[a];
            // then top-down inside the feasible band of each gun (always feasible: loF / hiF already hold the block and every pair)
            var y = new float[n];
            for (int a = 0; a < n; a++)
            {
                float up = hiF[a];
                for (int j = 0; j < a; j++) up = Math.Min(up, y[j] - d[j, a] + over);
                y[a] = Math.Max(loF[a], Math.Min(up, target[a]));
                rest[occ[a]] = y[a];
            }
            return rest;
        }

        private static bool Feasible(int n, float[] L, float[] U, float[,] d, float over, out float[] loF, out float[] hiF)
        {
            loF = new float[n]; hiF = new float[n];
            for (int a = 0; a < n; a++)
            {
                hiF[a] = U[a];
                for (int j = 0; j < a; j++) hiF[a] = Math.Min(hiF[a], hiF[j] - d[j, a] + over);
            }
            for (int a = n - 1; a >= 0; a--)
            {
                loF[a] = L[a];
                for (int j = a + 1; j < n; j++) loF[a] = Math.Max(loF[a], loF[j] + d[a, j] - over);
            }
            for (int a = 0; a < n; a++) if (loF[a] > hiF[a] + 1e-4f) return false;
            return true;
        }

        /// <summary>True when the nominal pegs of the empty <paramref name="slot"/> are clear of every hung gun (and its pegs).</summary>
        public static bool EmptyPegsClear(Fit[] fits, float[] rest, int slot)
        {
            float r = PegTop[slot] + PadHeight, y0 = r - PegBelow - Gap, y1 = r + PegAbove + Gap;
            for (int i = 0; i < Slots && i < fits.Length; i++)
            {
                Fit f = fits[i];
                if (f == null || float.IsNaN(rest[i])) continue;
                foreach (float px in new[] { -PegCentreDx, PegCentreDx })
                {
                    int c0 = Math.Max(0, (int)Math.Floor((px - PegHalfW + ColSpan) / ColW)), c1 = Math.Min(Cols - 1, (int)Math.Floor((px + PegHalfW + ColSpan) / ColW));
                    for (int c = c0; c <= c1; c++)
                    {
                        if (float.IsInfinity(f.Lo[c])) continue;
                        if (rest[i] + f.Lo[c] < y1 && rest[i] + f.Hi[c] > y0) return false;
                    }
                }
            }
            return true;
        }

        /// <summary>Nominal selection boxes of the 4 slots (block units 0..1) for a block turned by <paramref name="rotateYDeg"/>.</summary>
        public static Cuboidf[] SelectionBoxes(float rotateYDeg) => SelectionBoxes(rotateYDeg, null);

        /// <summary>Selection boxes from per-slot vertical bands (u; [i,0] bottom, [i,1] top; null = the nominal rows). A slot without a
        /// band (an empty row hidden behind guns) gets a tiny box tucked behind the board, so the box index stays the slot index.</summary>
        public static Cuboidf[] SelectionBoxes(float rotateYDeg, float[,] bands)
        {
            var boxes = new Cuboidf[Slots];
            for (int i = 0; i < Slots; i++)
            {
                float top = RowHeight * (Slots - i), bot = top - RowHeight;   // slot 0: 12..16, slot 3: 0..4
                if (bands != null) { bot = bands[i, 0]; top = bands[i, 1]; }
                Cuboidf b = top - bot > 0.05f
                    ? new Cuboidf(0f, bot / 16f, 11f / 16f, 1f, top / 16f, 1f)
                    : new Cuboidf(0.49f, 0.49f, 15.9f / 16f, 0.51f, 0.51f, 1f);
                boxes[i] = rotateYDeg == 0f ? b : b.RotatedCopy(0f, rotateYDeg, 0f, new Vec3d(0.5, 0.5, 0.5));
            }
            return boxes;
        }

        /// <summary>Vertical selection bands of an arranged rack: each hung gun and each visible empty row gets the band around its centre,
        /// split half way to its neighbours (the outermost reach the block edges); a hidden empty row gets none.</summary>
        public static float[,] Bands(Fit[] fits, float[] rest, bool[] emptyShown)
        {
            var centre = new float[Slots];
            var live = new List<int>();
            for (int i = 0; i < Slots; i++)
            {
                bool occ = i < fits.Length && fits[i] != null && !float.IsNaN(rest[i]);
                if (occ) centre[i] = rest[i] + (fits[i].LoMin + fits[i].HiMax) / 2f;
                else if (emptyShown != null && emptyShown[i]) centre[i] = PegTop[i] + 1.8f;
                else continue;
                if (live.Count > 0) centre[i] = Math.Min(centre[i], centre[live[live.Count - 1]] - 0.2f);
                live.Add(i);
            }
            var bands = new float[Slots, 2];
            for (int k = 0; k < live.Count; k++)
            {
                int i = live[k];
                bands[i, 1] = k == 0 ? 16f : (centre[live[k - 1]] + centre[i]) / 2f;
                bands[i, 0] = k == live.Count - 1 ? 0f : (centre[i] + centre[live[k + 1]]) / 2f;
            }
            return bands;
        }

        /// <summary>v060-fix2: the slot a gun is put into (server). <paramref name="box"/> is the selection box index the client sent
        /// (= slot index on every side: the arranged boxes keep slot order); an empty aimed row takes it, an occupied one gives the nearest
        /// empty row (the upper one on a tie), an index outside the rack the first empty row. -1 = the rack is full.</summary>
        public static int PutSlot(bool[] occupied, int box)
        {
            if (box < 0 || box >= Slots)
            {
                for (int i = 0; i < Slots; i++) if (!occupied[i]) return i;
                return -1;
            }
            if (!occupied[box]) return box;
            for (int d = 1; d < Slots; d++)
            {
                if (box - d >= 0 && !occupied[box - d]) return box - d;
                if (box + d < Slots && !occupied[box + d]) return box + d;
            }
            return -1;
        }

        /// <summary>v060-fix2: the slot a gun is taken from (server). An aimed row gives its own gun or nothing (an empty row is never
        /// a reason to take another gun); only an index outside the rack falls back to the topmost gun. -1 = nothing to take.</summary>
        public static int TakeSlot(bool[] occupied, int box)
        {
            if (box >= 0 && box < Slots) return occupied[box] ? box : -1;
            for (int i = 0; i < Slots; i++) if (occupied[i]) return i;
            return -1;
        }

        /// <summary>Front or back on the pegs for a slot: alternates by row and by the rack's block position (so the same row of two
        /// neighbouring racks differs too and overhanging long guns pass each other).</summary>
        public static bool IsBackRow(int slot, BlockPos pos) => ((slot + (pos == null ? 0 : pos.X + pos.Z)) & 1) == 1;

        /// <summary>Poses a copy of <paramref name="src"/> (item-mesh space) alone in the given slot of a rack turned by rotateYDeg.</summary>
        public static MeshData Pose(MeshData src, int slot, bool pistol, float rotateYDeg, bool backRow = false)
        {
            Fit f = Measure(src, pistol);
            var fits = new Fit[Slots];
            fits[slot] = f;
            return Pose(src, f, Arrange(fits)[slot], rotateYDeg, backRow);
        }

        /// <summary>Poses a copy of <paramref name="src"/> with its rest line at height <paramref name="rest"/> (u).</summary>
        public static MeshData Pose(MeshData src, Fit f, float rest, float rotateYDeg, bool backRow)
        {
            MeshData m = src.Clone();
            if (m.VerticesCount == 0) return m;
            float s = f.S, half = f.HalfZ;
            // a pistol hangs on its longer hook in front of the long guns (on a crowded rack it is never hidden behind a rifle)
            float zc;
            if (f.Pistol) zc = Math.Min(ZPistolFront + half, (ZPistolFront + ZMax) / 2f);
            else
            {
                zc = backRow ? ZBack : ZFront;
                zc = ZMax - ZMin <= 2f * half ? (ZMin + ZMax) / 2f : Math.Max(ZMin + half, Math.Min(ZMax - half, zc));
            }
            m.Translate(-f.Cx, -f.RestY, -f.MidZ);
            m.Scale(new Vec3f(0f, 0f, 0f), s, s, s);
            m.Translate(0.5f, rest / 16f, zc / 16f);
            if (rotateYDeg != 0f) m.Rotate(new Vec3f(0.5f, 0f, 0.5f), 0f, rotateYDeg * GameMath.DEG2RAD, 0f);
            m.RenderPassesAndExtraBits?.Fill((short)2);   // same render pass flags vanilla BlockEntityDisplay gives its item meshes
            return m;
        }
    }
}
