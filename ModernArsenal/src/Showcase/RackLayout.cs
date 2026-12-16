using Vintagestory.API.Client;
using System;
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
    /// rotateY turns it). Numbers repeat tools/modelgen-rack.js (PEG_TOP, PEG_Z): keep them in sync.
    /// Every gun is posed from its REAL mesh bounds (composite mesh incl. attachments and camo), at ONE shared world scale
    /// (<see cref="WorldScale"/>, the same as leaned and floor-stored guns) so a carbine is shorter than a Barrett and a pistol is
    /// pistol sized; long guns overhang the board like spears on the vanilla tool rack (only the very longest are capped at <see cref="MaxLenLong"/>).
    /// Long guns are centred on the two pegs and rest on them at the lowest mesh point above them; a pistol hangs centred on a third,
    /// middle hook (tools/modelgen-rack.js gunrack-pistolhook.json, drawn only in a row that holds a pistol).
    /// At true scale the guns are taller than a row (3.6 u), so the rows alternate front / back on the pegs (and so do neighbouring
    /// racks) and a magazine passes in front of or behind the gun below instead of through it.
    /// </summary>
    public static class RackLayout
    {
        public const int Slots = 4;
        /// <summary>Most long guns on one rack (pistols: all 4 slots).</summary>
        public const int MaxLong = 3;
        public static readonly float[] PegTop = { 12.2f, 8.6f, 5.0f, 1.4f };
        public const float RowHeight = 4f;        // selection box band per slot
        /// <summary>v060-fix-back: item mesh scale of every racked, leaned and floor-stored gun (0.5 = true size; 0.55 = 1.1x, a little
        /// over true size like vanilla's held tools). tools/datagen/gen.js storage() uses the same factor: keep them in sync.</summary>
        public const float WorldScale = 0.55f;
        public const float ZFront = 12.75f, ZBack = 13.75f;   // gun side plane: alternate rows (pegs span z 11.6..15.2; lip to 12.2, wall plate from 14.5)
        public const float ZMin = 12.25f, ZMax = 14.45f;      // a thick gun (Barrett, M249) is pulled in so it stays between the lip and the wall plate
        public const float MaxHeight = 8f;        // only a sanity cap: the tallest guns (Barrett with bipod and scope) are ~6 u at WorldScale
        public const float MaxLenLong = 26f, MaxLenPistol = 8.2f;   // u; a Barrett is 25.5 u at WorldScale, a Lewis 22.6, an M4 14.9
        public const float PadHeight = 0.1f;      // felt pad on top of each peg (tools/modelgen-rack.js PAD_H)
        public const float PegCentreDx = 4.1f;    // the two pegs sit this far left / right of the block centre (PEG_X)
        public const float PegHalfSpan = 0.7f;    // gun mesh within this distance of a peg centre (along the gun) counts as resting on it
        public const float MaxSink = 1.2f;        // a low part (magazine, grip) under a peg may poke through it by at most this much

        public static bool IsRackable(ItemStack st) => st?.Collectible is MAItemFirearm || st?.Collectible is MAItemRustedGun;

        public static bool IsPistol(IWorldAccessor world, ItemStack st)
        {
            if (st?.Collectible is MAItemFirearm) return FirearmProps.FromStack(st).IsPistol;
            RustedProps rp = RustedProps.FromStack(st);
            if (rp == null || string.IsNullOrEmpty(rp.GunCode)) return false;
            Item gun = world.GetItem(new AssetLocation(rp.GunCode));
            return gun != null && FirearmProps.FromCollectible(gun).IsPistol;
        }

        /// <summary>Selection boxes of the 4 slots (block units 0..1) for a block turned by <paramref name="rotateYDeg"/>.</summary>
        public static Cuboidf[] SelectionBoxes(float rotateYDeg)
        {
            var boxes = new Cuboidf[Slots];
            for (int i = 0; i < Slots; i++)
            {
                float top = RowHeight * (Slots - i);   // slot 0: 12..16, slot 3: 0..4
                var b = new Cuboidf(0f, (top - RowHeight) / 16f, 11f / 16f, 1f, top / 16f, 1f);
                boxes[i] = rotateYDeg == 0f ? b : b.RotatedCopy(0f, rotateYDeg, 0f, new Vec3d(0.5, 0.5, 0.5));
            }
            return boxes;
        }

        /// <summary>Front or back on the pegs for a slot: alternates by row and by the rack's block position (so the same row of two
        /// neighbouring racks differs too and overhanging long guns pass each other).</summary>
        public static bool IsBackRow(int slot, BlockPos pos) => ((slot + (pos == null ? 0 : pos.X + pos.Z)) & 1) == 1;

        /// <summary>Poses a copy of <paramref name="src"/> (item-mesh space) into the given slot of a rack turned by rotateYDeg.</summary>
        public static MeshData Pose(MeshData src, int slot, bool pistol, float rotateYDeg, bool backRow = false)
        {
            MeshData m = src.Clone();
            if (m.VerticesCount == 0) return m;
            float[] xyz = m.xyz;
            float minX = float.MaxValue, minY = float.MaxValue, minZ = float.MaxValue, maxX = float.MinValue, maxY = float.MinValue, maxZ = float.MinValue;
            for (int i = 0; i < m.VerticesCount; i++)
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
            // Resting line: the lowest mesh point above each peg (not the bounding-box bottom, which is the magazine tip / grip
            // bottom and left rifles hovering 1-3 u over their pegs). Rest on the higher of the two, but let a low part sink at most MaxSink.
            // A pistol (~4 u long) cannot span the two pegs (8.2 u apart): it hangs centred on the middle pistol hook instead, with
            // the frame / trigger guard on the felt pad and the grip hanging below.
            float cx = (minX + maxX) / 2f, restY = minY;
            if (pistol)
            {
                float low = float.MaxValue;
                for (int i = 0; i < m.VerticesCount; i++)
                {
                    float dx = (xyz[i * 3] - cx) * s * 16f, y = xyz[i * 3 + 1];
                    if (Math.Abs(dx) <= PegHalfSpan * 1.6f && y < low) low = y;   // lowest part over the hook (frame, trigger guard)
                }
                if (low != float.MaxValue) restY = Math.Min(low, minY + MaxSink * 2f / s / 16f);
            }
            else
            {
                float lowL = float.MaxValue, lowR = float.MaxValue;
                for (int i = 0; i < m.VerticesCount; i++)
                {
                    float dx = (xyz[i * 3] - cx) * s * 16f, y = xyz[i * 3 + 1];
                    if (Math.Abs(dx + PegCentreDx) <= PegHalfSpan && y < lowL) lowL = y;
                    if (Math.Abs(dx - PegCentreDx) <= PegHalfSpan && y < lowR) lowR = y;
                }
                if (lowL != float.MaxValue && lowR != float.MaxValue)
                {
                    float hi = Math.Max(lowL, lowR), lo = Math.Min(lowL, lowR);
                    restY = Math.Min(hi, lo + MaxSink / s / 16f);
                }
                else if (lowL != float.MaxValue || lowR != float.MaxValue) restY = Math.Min(lowL, lowR);
            }
            // never let the hanging part (magazine) poke out of the bottom of the block
            restY = Math.Min(restY, minY + Math.Max(0f, PegTop[slot] + PadHeight - 0.3f) / s / 16f);
            float half = (maxZ - minZ) * 16f * s / 2f;
            float zc = backRow ? ZBack : ZFront;
            zc = ZMax - ZMin <= 2f * half ? (ZMin + ZMax) / 2f : Math.Max(ZMin + half, Math.Min(ZMax - half, zc));
            m.Translate(-cx, -restY, -(minZ + maxZ) / 2f);
            m.Scale(new Vec3f(0f, 0f, 0f), s, s, s);
            m.Translate(0.5f, (PegTop[slot] + PadHeight) / 16f, zc / 16f);
            if (rotateYDeg != 0f) m.Rotate(new Vec3f(0.5f, 0f, 0.5f), 0f, rotateYDeg * GameMath.DEG2RAD, 0f);
            m.RenderPassesAndExtraBits?.Fill((short)2);   // same render pass flags vanilla BlockEntityDisplay gives its item meshes
            return m;
        }
    }
}
