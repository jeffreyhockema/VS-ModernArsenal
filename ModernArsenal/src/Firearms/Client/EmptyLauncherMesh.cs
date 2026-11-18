using System;
using System.Collections.Generic;
using Vintagestory.API.Client;
using Vintagestory.API.Common;

namespace ModernArsenal.Firearms.Client
{
    /// <summary>
    /// Alternate mesh of a launcher without its loaded projectile: every shape element whose name starts with "warhead" is
    /// removed (RPG-7: the visible PG-7 rocket). Built lazily once per item and cached; disposed on unload.
    /// Guns without such elements get no alternate mesh (null) and render normally.
    /// </summary>
    public static class EmptyLauncherMesh
    {
        public const string HiddenPrefix = "warhead";

        private static readonly Dictionary<int, MultiTextureMeshRef> cache = new Dictionary<int, MultiTextureMeshRef>();
        private static readonly HashSet<int> none = new HashSet<int>();

        public static MultiTextureMeshRef Get(ICoreClientAPI capi, Item item)
        {
            if (item?.Shape?.Base == null) return null;
            if (cache.TryGetValue(item.Id, out MultiTextureMeshRef mr)) return mr;
            if (none.Contains(item.Id)) return null;

            try
            {
                Shape shape = capi.TesselatorManager.GetCachedShape(item.Shape.Base)
                              ?? Shape.TryGet(capi, item.Shape.Base.CopyWithPathPrefixAndAppendixOnce("shapes/", ".json"));
                var hidden = new List<string>();
                if (shape?.Elements != null) CollectHidden(shape.Elements, hidden);
                if (hidden.Count == 0) { none.Add(item.Id); return null; }

                // Same tesselation path as the normal item mesh (item texture source, rotation, offsets), minus the warhead.
                CompositeShape cs = item.Shape.Clone();
                cs.IgnoreElements = hidden.ToArray();
                capi.Tesselator.TesselateItem(item, cs, out MeshData mesh);
                mr = capi.Render.UploadMultiTextureMesh(mesh);
                cache[item.Id] = mr;
                return mr;
            }
            catch (Exception e)
            {
                capi.Logger.Warning("[ModernArsenal] Could not build the empty-launcher mesh for {0}: {1}", item.Code, e.Message);
                none.Add(item.Id);
                return null;
            }
        }

        private static void CollectHidden(ShapeElement[] elems, List<string> into)
        {
            foreach (ShapeElement e in elems)
            {
                if (e == null) continue;
                if (e.Name != null && e.Name.StartsWith(HiddenPrefix, StringComparison.OrdinalIgnoreCase)) into.Add(e.Name);
                if (e.Children != null) CollectHidden(e.Children, into);
            }
        }

        public static void Dispose()
        {
            foreach (MultiTextureMeshRef mr in cache.Values) mr?.Dispose();
            cache.Clear();
            none.Clear();
        }
    }
}
