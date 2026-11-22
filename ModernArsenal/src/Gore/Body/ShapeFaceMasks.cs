using System;
using System.Collections.Generic;
using Vintagestory.API.Common;
using Vintagestory.API.Common.Entities;

namespace ModernArsenal.Gore.Body
{
    /// <summary>
    /// v0.4 (server). Which box sides of each shape element are rendered, re-read from the shape ASSET: the server's live
    /// shapes have no faces any more (<c>ShapeElement.FreeRAMServer</c> nulls them), but the element raycast must not stop on a
    /// side the client never draws (see <see cref="BodyShapeInfo.FaceMask"/>). Base shape, alternates and overlays are merged by
    /// element name (first one wins). Cached per shape location; thread-safe; never throws.
    /// </summary>
    internal static class ShapeFaceMasks
    {
        private static ICoreAPI api;
        private static readonly Dictionary<string, Dictionary<string, byte>> cache = new Dictionary<string, Dictionary<string, byte>>(StringComparer.OrdinalIgnoreCase);
        private static readonly object sync = new object();

        public static void Init(ICoreAPI a)
        {
            lock (sync) { api = a; cache.Clear(); }
        }

        public static void Dispose()
        {
            lock (sync) { api = null; cache.Clear(); }
        }

        /// <summary>Element name -> rendered-sides mask for the entity's shape, or null when unknown.</summary>
        public static IReadOnlyDictionary<string, byte> For(Entity e)
        {
            CompositeShape cs = e?.Properties?.Client?.Shape;
            if (cs?.Base == null) return null;
            lock (sync)
            {
                if (api == null) return null;
                string key = cs.Base.ToString();
                if (cache.TryGetValue(key, out Dictionary<string, byte> hit)) return hit;
                var map = new Dictionary<string, byte>(StringComparer.OrdinalIgnoreCase);
                try
                {
                    AddShape(cs.Base, map);
                    if (cs.Alternates != null) foreach (CompositeShape alt in cs.Alternates) if (alt?.Base != null) AddShape(alt.Base, map);
                    if (cs.Overlays != null) foreach (CompositeShape ov in cs.Overlays) if (ov?.Base != null) AddShape(ov.Base, map);
                }
                catch (Exception ex)
                {
                    api.Logger.Warning("[ModernArsenal] Gore: could not read the faces of shape {0} (wounds may land on hidden sides): {1}", key, ex.Message);
                }
                Dictionary<string, byte> res = map.Count > 0 ? map : null;
                cache[key] = res;
                return res;
            }
        }

        private static void AddShape(AssetLocation loc, Dictionary<string, byte> into)
        {
            AssetLocation path = loc.Clone().WithPathPrefixOnce("shapes/").WithPathAppendixOnce(".json");
            Shape s = api.Assets.TryGet(path)?.ToObject<Shape>();
            if (s?.Elements == null) return;
            Walk(s.Elements, into);
        }

        internal static void Walk(ShapeElement[] els, Dictionary<string, byte> into)
        {
            if (els == null) return;
            foreach (ShapeElement el in els)
            {
                if (el == null) continue;
                if (!string.IsNullOrEmpty(el.Name) && !into.ContainsKey(el.Name) && BodyShapeInfo.TryMaskOf(el, out byte m)) into[el.Name] = m;
                Walk(el.Children, into);
            }
        }
    }
}
