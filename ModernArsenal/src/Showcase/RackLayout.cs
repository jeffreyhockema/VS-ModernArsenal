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
    /// Every gun is posed from its REAL mesh bounds (composite mesh incl. attachments and camo): scaled to fit the row (long guns and
    /// pistols have different length caps), horizontally centred on the pegs, bottom resting on the pegs, side plane centred on them.
    /// </summary>
    public static class RackLayout
    {
        public const int Slots = 4;
        /// <summary>Most long guns on one rack (pistols: all 4 slots).</summary>
        public const int MaxLong = 3;
        public static readonly float[] PegTop = { 12.2f, 8.6f, 5.0f, 1.4f };
        public const float RowHeight = 4f;        // selection box band per slot
        public const float ZCentre = 12.9f;       // centre of the gun's side plane (pegs span z 11.6..15.2)
        public const float MaxHeight = 3.2f;      // rows are 3.6 u apart
        public const float MaxLenLong = 14.2f, MaxLenPistol = 8.2f;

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

        /// <summary>Poses a copy of <paramref name="src"/> (item-mesh space) into the given slot of a rack turned by rotateYDeg.</summary>
        public static MeshData Pose(MeshData src, int slot, bool pistol, float rotateYDeg)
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
            float s = Math.Min((pistol ? MaxLenPistol : MaxLenLong) / len, MaxHeight / hgt);
            m.Translate(-(minX + maxX) / 2f, -minY, -(minZ + maxZ) / 2f);
            m.Scale(new Vec3f(0f, 0f, 0f), s, s, s);
            m.Translate(0.5f, PegTop[slot] / 16f, ZCentre / 16f);
            if (rotateYDeg != 0f) m.Rotate(new Vec3f(0.5f, 0f, 0.5f), 0f, rotateYDeg * GameMath.DEG2RAD, 0f);
            m.RenderPassesAndExtraBits?.Fill((short)2);   // same render pass flags vanilla BlockEntityDisplay gives its item meshes
            return m;
        }
    }
}
