using System;
using System.Collections.Generic;
using System.IO;
using Vintagestory.API.Common.Entities;
using Vintagestory.API.Datastructures;

namespace ModernArsenal.Gore.Shared
{
    /// <summary>
    /// FROZEN CONTRACT. One persistent mark on a body, in the space of one shape element so it follows the animated limb:
    /// world = rendererModelMat * pose(Element).AnimModelMatrix * T(X, Y, Z) * faceBasis(Face) * R(Rot) * S(Size)
    /// (+ the skinned shape-offset term for shapes with compositeShape.offsetX/Y/Z, see GORE_ARCHITECTURE.md Q2).
    /// X/Y/Z are element-local block units: origin = the element's From corner (the frame ShapeElement.GetLocalTransformMatrix
    /// ends in), i.e. a point on the element's box is within [0, (To - From) / 16]. Written ONLY by the server (W3), read by W2
    /// (renders the decal), W1 (drips) and W3 (stumps).
    /// </summary>
    public struct WoundRecord
    {
        public string Element;
        public float X, Y, Z;
        /// <summary>Box face the mark lies on: BlockFacing index (0 N -Z, 1 E +X, 2 S +Z, 3 W -X, 4 U +Y, 5 D -Y) in element space.</summary>
        public byte Face;
        /// <summary>Diameter in blocks = Size / 256 (max ~1 block).</summary>
        public byte Size;
        /// <summary>Rotation around the face normal = Rot / 256 * 360 degrees (grazes point along the shot).</summary>
        public byte Rot;
        /// <summary>Decal-atlas variant (cell index within the set).</summary>
        public byte Variant;
        public WoundKind Kind;
        /// <summary>World calendar total hours when it was made (blood darkens / dries with age).</summary>
        public double TotalHours;

        public float SizeBlocks { get => Size / 256f; set => Size = (byte)Math.Clamp((int)Math.Round(value * 256f), 1, 255); }
        public float RotDeg { get => Rot * (360f / 256f); set => Rot = (byte)((int)Math.Round(value / 360f * 256f) & 0xFF); }

        private const byte Version = 1;

        public static byte[] Pack(IList<WoundRecord> list)
        {
            using var ms = new MemoryStream();
            using var w = new BinaryWriter(ms);
            w.Write(Version);
            int n = Math.Min(list?.Count ?? 0, 255);
            w.Write((byte)n);
            for (int i = 0; i < n; i++)
            {
                WoundRecord r = list[i];
                w.Write(r.Element ?? "");
                w.Write(r.X); w.Write(r.Y); w.Write(r.Z);
                w.Write(r.Face); w.Write(r.Size); w.Write(r.Rot); w.Write(r.Variant); w.Write((byte)r.Kind);
                w.Write(r.TotalHours);
            }
            w.Flush();
            return ms.ToArray();
        }

        /// <summary>Never throws: a corrupt / unknown blob yields an empty list.</summary>
        public static void Unpack(byte[] data, List<WoundRecord> into)
        {
            into.Clear();
            if (data == null || data.Length < 2) return;
            try
            {
                using var ms = new MemoryStream(data);
                using var r = new BinaryReader(ms);
                if (r.ReadByte() != Version) return;
                int n = r.ReadByte();
                for (int i = 0; i < n; i++)
                {
                    var w = new WoundRecord
                    {
                        Element = r.ReadString(),
                        X = r.ReadSingle(), Y = r.ReadSingle(), Z = r.ReadSingle(),
                        Face = r.ReadByte(), Size = r.ReadByte(), Rot = r.ReadByte(), Variant = r.ReadByte(), Kind = (WoundKind)r.ReadByte(),
                        TotalHours = r.ReadDouble(),
                    };
                    into.Add(w);
                }
            }
            catch (Exception) { into.Clear(); }
        }
    }

    /// <summary>FROZEN CONTRACT. Typed access to the shared entity attributes (GoreIds). Writers: server only (W3).</summary>
    public static class GoreAttr
    {
        public static void GetWounds(Entity e, List<WoundRecord> into) => WoundRecord.Unpack(e?.WatchedAttributes?.GetBytes(GoreIds.AttrWounds), into);

        /// <summary>SERVER: replaces the wound list (caller caps it) and marks it dirty (synced to clients).</summary>
        public static void SetWounds(Entity e, IList<WoundRecord> list)
        {
            if (e?.WatchedAttributes == null) return;
            e.WatchedAttributes.SetBytes(GoreIds.AttrWounds, WoundRecord.Pack(list));
            e.WatchedAttributes.MarkPathDirty(GoreIds.AttrWounds);
        }

        public static void ClearWounds(Entity e)
        {
            if (e?.WatchedAttributes == null || !e.WatchedAttributes.HasAttribute(GoreIds.AttrWounds)) return;
            e.WatchedAttributes.RemoveAttribute(GoreIds.AttrWounds);
            e.WatchedAttributes.MarkPathDirty(GoreIds.AttrWounds);
        }

        public static string[] GetSevered(Entity e) => (e?.WatchedAttributes?[GoreIds.AttrSevered] as StringArrayAttribute)?.value ?? Array.Empty<string>();

        public static bool IsSevered(Entity e, string part)
        {
            foreach (string s in GetSevered(e)) if (string.Equals(s, part, StringComparison.OrdinalIgnoreCase)) return true;
            return false;
        }

        /// <summary>SERVER: adds a part code (idempotent) and marks it dirty.</summary>
        public static void AddSevered(Entity e, string part)
        {
            if (e?.WatchedAttributes == null || string.IsNullOrEmpty(part) || IsSevered(e, part)) return;
            string[] cur = GetSevered(e);
            var next = new string[cur.Length + 1];
            Array.Copy(cur, next, cur.Length);
            next[cur.Length] = part;
            e.WatchedAttributes[GoreIds.AttrSevered] = new StringArrayAttribute(next);
            e.WatchedAttributes.MarkPathDirty(GoreIds.AttrSevered);
        }

        public static bool IsGibbed(Entity e) => e?.WatchedAttributes?.GetBool(GoreIds.AttrGibbed) ?? false;

        public static void SetGibbed(Entity e)
        {
            if (e?.WatchedAttributes == null) return;
            e.WatchedAttributes.SetBool(GoreIds.AttrGibbed, true);
            e.WatchedAttributes.MarkPathDirty(GoreIds.AttrGibbed);
        }

        /// <summary>SERVER: remaining harvest share of the corpse (1 = untouched).</summary>
        public static float GetHarvestMult(Entity e) => e?.Attributes?.GetFloat(GoreIds.AttrHarvestMult, 1f) ?? 1f;

        public static void SetHarvestMult(Entity e, float v) => e?.Attributes?.SetFloat(GoreIds.AttrHarvestMult, Math.Clamp(v, 0f, 1f));
    }
}
