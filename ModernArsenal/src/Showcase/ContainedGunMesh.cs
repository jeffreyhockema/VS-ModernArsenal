using System;
using System.Collections.Generic;
using ModernArsenal.Gunsmith;
using ModernArsenal.Shared;
using Vintagestory.API.Client;
using Vintagestory.API.Common;
using Vintagestory.API.Config;
using Vintagestory.API.MathTools;
using Vintagestory.API.Util;
using Vintagestory.GameContent;

namespace ModernArsenal.Showcase
{
    /// <summary>
    /// v060-fix-back: the mesh vanilla display blocks draw for a gun (<see cref="IContainedMeshSource"/>, implemented by MAItemFirearm):
    /// leaned guns, guns lying in ground storage, on a shelf, in a display case or on a tool rack show their finish (camo, meteoric
    /// iron) and attachments, the same block-atlas mesh the gun rack uses (<see cref="AttachmentRenderer.GetRackMesh"/>).
    ///
    /// Vanilla builds these meshes on the chunk tesselation thread, but a finish has to insert its textures into the block atlas on the
    /// main thread. So off the main thread a look that is not built yet is drawn plain for a moment: the build is queued on the main
    /// thread, which then puts the finished mesh into the display's mesh cache under the same key and redraws the block.
    /// </summary>
    public static class ContainedGunMesh
    {
        private static readonly HashSet<string> queued = new HashSet<string>();

        /// <summary>Mesh cache key (stable for a look, so a display never misses its cached mesh between two tesselations).</summary>
        public static string CacheKey(ItemStack gun)
        {
            string key = AttachmentRenderer.RackKey(gun);
            return key == null ? gun?.Collectible?.Code?.ToString() ?? "ma-gun" : "ma-gun|" + key;
        }

        public static MeshData GenMesh(ICoreClientAPI capi, ItemStack gun, BlockPos pos)
        {
            Item item = gun?.Item;
            if (capi == null || item == null) return null;
            MeshData built = null;
            bool have;
            if (Environment.CurrentManagedThreadId == RuntimeEnv.MainThreadId)
            {
                built = AttachmentRenderer.GetRackMesh(capi, gun);
                have = true;
            }
            else
            {
                string key = AttachmentRenderer.RackKey(gun);
                have = AttachmentRenderer.TryGetRackMesh(key, out built);
                if (!have) Queue(capi, gun.Clone(), key, pos);
            }
            MeshData m = built?.Clone();
            if (m == null)
            {
                // not built yet (or the build failed): the plain gun, in the block atlas like vanilla's own display meshes
                capi.Tesselator.TesselateItem(item, out m, new BlockAtlasItemSource(capi, item));
                if (m == null) return null;
            }
            m.RenderPassesAndExtraBits?.Fill((short)2);   // the flags vanilla BlockEntityDisplay gives its item meshes
            return m;
        }

        /// <summary>Main thread: builds the look, then swaps it into the display at <paramref name="pos"/> and redraws it.</summary>
        private static void Queue(ICoreClientAPI capi, ItemStack gun, string key, BlockPos pos)
        {
            if (key == null) return;
            lock (queued) { if (!queued.Add(key)) return; }
            BlockPos at = pos?.Copy();
            capi.Event.EnqueueMainThreadTask(() =>
            {
                lock (queued) queued.Remove(key);
                try
                {
                    MeshData built = AttachmentRenderer.GetRackMesh(capi, gun);
                    if (built == null || at == null) return;
                    if (capi.World.BlockAccessor.GetBlockEntity(at) is BlockEntityDisplay be) Swap(capi, be);
                    capi.World.BlockAccessor.MarkBlockDirty(at);
                }
                catch (Exception e) { SafeRun.Warn(capi.Logger, "client.gunmesh", "Display gun mesh failed at " + at, e); }
            }, "ma-gunmesh");
        }

        /// <summary>Replaces the plain mesh the display cached for every slot holding a gun of this look (same transform vanilla applies).</summary>
        private static void Swap(ICoreClientAPI capi, BlockEntityDisplay be)
        {
            if (!(ObjectCacheUtil.TryGet<Dictionary<string, MeshData>>(capi, "meshesDisplay-" + be.ClassCode) is Dictionary<string, MeshData> cache)) return;
            string tfCode = be.AttributeTransformCode;
            foreach (ItemSlot slot in be.Inventory)
            {
                ItemStack st = slot?.Itemstack;
                if (st?.Collectible is not Firearms.MAItemFirearm) continue;
                if (!AttachmentRenderer.TryGetRackMesh(AttachmentRenderer.RackKey(st), out MeshData m) || m == null) continue;
                MeshData mesh = m.Clone();
                mesh.RenderPassesAndExtraBits?.Fill((short)2);
                ModelTransform tf = st.Collectible.Attributes?[tfCode]?.AsObject<ModelTransform>(null);
                if (tf != null) { tf.EnsureDefaultValues(); mesh.ModelTransform(tf); }
                string ck = CacheKey(st);
                // ground storage prefixes its keys (model count, "messy12-"); replace every cached entry that ends with ours
                var hits = new List<string>();
                foreach (string k in new List<string>(cache.Keys)) if (k.EndsWith(ck, StringComparison.Ordinal)) hits.Add(k);
                foreach (string k in hits) cache[k] = mesh;
            }
            be.MarkMeshesDirty();
        }
    }
}
