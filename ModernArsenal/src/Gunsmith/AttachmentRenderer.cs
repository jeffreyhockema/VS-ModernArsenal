using System.Collections.Generic;
using System.Runtime.CompilerServices;
using ModernArsenal.Shared;
using Vintagestory.API.Client;
using Vintagestory.API.Common;
using Vintagestory.API.Datastructures;
using Vintagestory.API.MathTools;

namespace ModernArsenal.Gunsmith
{
    /// <summary>
    /// Composite gun + attachment mesh. Called first thing by MAItemFirearm.OnBeforeRender (core), every frame.
    /// Fast path (no attachments, or attachments unchanged since last frame) is allocation-free.
    /// Mesh coordinates are shape units / 16; item meshes are NOT centred (origin = shape origin), so a mount point
    /// (shape units) translates by unit/16 and attachments are authored with their mount origin at (0,0,0).
    /// </summary>
    public static class AttachmentRenderer
    {
        #pragma warning disable CS0649
        private sealed class MountFile
        {
            public float[] optic, muzzleAttach, underbarrel, magazine;
        }
#pragma warning restore CS0649

        private sealed class Entry
        {
            public int Generation = -1;
            public ItemStack A0, A1, A2, A3, A4;   // A4: v06-bayonet
            public string Camo;
            public bool Met;   // v053-meteoric
            public MultiTextureMeshRef Ref;
            public string Key;   // v052-heavy: the cache key of this look (bipod stages append to it)
            public readonly MultiTextureMeshRef[] Bipod = new MultiTextureMeshRef[BipodStages + 1];
            public readonly bool[] BipodTried = new bool[BipodStages + 1];
        }

        private static readonly ConditionalWeakTable<ItemStack, Entry> entries = new ConditionalWeakTable<ItemStack, Entry>();
        private static readonly ConditionalWeakTable<ItemStack, Entry>.CreateValueCallback newEntry = _ => new Entry();
        private static readonly Dictionary<string, MultiTextureMeshRef> cache = new Dictionary<string, MultiTextureMeshRef>();
        private static readonly Dictionary<string, MountFile> mounts = new Dictionary<string, MountFile>();
        private static readonly HashSet<string> warned = new HashSet<string>();
        private static readonly Dictionary<string, MeshData> rackCache = new Dictionary<string, MeshData>();
        private static int generation;

        /// <summary>Bumped on Dispose (texture reload, leaving the world): atlas positions held anywhere else are stale when it changes.</summary>
        public static int Generation => generation;

        /// <summary>v052-heavy: third-person bipod meshes per gun look: the legs at 1/4, 2/4, 3/4 and fully deployed.</summary>
        public const int BipodStages = 4;

        /// <param name="bipodStage">v052-heavy: 0 = legs as modelled (folded), 1..<see cref="BipodStages"/> = unfolding / deployed.</param>
        public static void ApplyToRender(ICoreClientAPI capi, ItemStack gun, EnumItemRenderTarget target, ref ItemRenderInfo renderinfo, int bipodStage = 0)
        {
            if (capi == null || gun?.Attributes == null) return;
            if (bipodStage < 0 || bipodStage > BipodStages) bipodStage = 0;
            string camo = CamoUtil.GetCamo(gun);   // finish (camo): a camo'd gun needs its own mesh even without attachments
            bool met = CamoUtil.IsMeteoric(gun);   // v053-meteoric: so does a gun built from meteoric iron parts (its metal is tinted)
            ITreeAttribute tree = gun.Attributes.GetTreeAttribute(ArsenalAttr.Attach);
            if ((tree == null || tree.Count == 0) && camo == null && !met && bipodStage == 0) return;   // v052-heavy: a plain gun with its legs out needs the posed mesh too

            ItemStack a0 = null, a1 = null, a2 = null, a3 = null, a4 = null;
            if (tree != null && tree.Count > 0)
            {
                a0 = tree.GetItemstack(ArsenalAttr.SlotOptic);
                a1 = tree.GetItemstack(ArsenalAttr.SlotMuzzle);
                a2 = tree.GetItemstack(ArsenalAttr.SlotMagazine);
                a3 = tree.GetItemstack(ArsenalAttr.SlotUnderbarrel);
                a4 = tree.GetItemstack(ArsenalAttr.SlotBayonet);   // v06-bayonet
            }
            if (a0 == null && a1 == null && a2 == null && a3 == null && a4 == null && camo == null && !met && bipodStage == 0) return;

            Entry e = entries.GetValue(gun, newEntry);
            if (e.Generation != generation || e.A0 != a0 || e.A1 != a1 || e.A2 != a2 || e.A3 != a3 || e.A4 != a4 || e.Camo != camo || e.Met != met)
            {
                // slow path: attachments / finish changed (or first frame for this stack object)
                e.Generation = generation;
                e.A0 = a0; e.A1 = a1; e.A2 = a2; e.A3 = a3; e.A4 = a4; e.Camo = camo; e.Met = met;

                string key = gun.Collectible?.Code + "|" + AttachmentUtil.CacheKey(gun) + CamoUtil.CacheKeySuffix(gun);
                e.Key = key;
                System.Array.Clear(e.Bipod, 0, e.Bipod.Length);
                System.Array.Clear(e.BipodTried, 0, e.BipodTried.Length);
                if (!cache.TryGetValue(key, out MultiTextureMeshRef mr))
                {
                    mr = Build(capi, gun);
                    cache[key] = mr; // null is cached too, so a failing build is not retried every frame
                }
                e.Ref = mr;
            }

            if (bipodStage > 0)   // v052-heavy: bipod legs out (third person)
            {
                if (!e.BipodTried[bipodStage])
                {
                    e.BipodTried[bipodStage] = true;
                    string bkey = e.Key + "|bipod" + bipodStage;
                    if (!cache.TryGetValue(bkey, out MultiTextureMeshRef br))
                    {
                        br = Build(capi, gun, (float)bipodStage / BipodStages);
                        cache[bkey] = br;
                    }
                    e.Bipod[bipodStage] = br;
                }
                if (e.Bipod[bipodStage] != null) { renderinfo.ModelRef = e.Bipod[bipodStage]; return; }
            }

            if (e.Ref != null) renderinfo.ModelRef = e.Ref;
        }

        private static MultiTextureMeshRef Build(ICoreClientAPI capi, ItemStack gun, float bipodW = 0f)
        {
            try
            {
                MeshData mesh = BuildMeshData(capi, gun, false, bipodW > 0f, bipodW);
                return mesh == null ? null : capi.Render.UploadMultiTextureMesh(mesh);
            }
            catch (System.Exception ex)
            {
                WarnOnce(capi, "build:" + gun.Collectible?.Code, "Gunsmith: composite mesh failed for " + gun.Collectible?.Code + ": " + ex.Message);
                return null;
            }
        }

        /// <summary>
        /// The gun (with its camo) plus attachments as one mesh. <paramref name="blockAtlas"/>: textures resolved into the block atlas
        /// (terrain meshes: gun racks). Returns null when there is nothing to draw beyond the vanilla item mesh, unless
        /// <paramref name="always"/> (racks always need a mesh). Not uploaded: the caller owns the MeshData.
        /// </summary>
        /// <param name="bipodW">v052-heavy: bipod deploy weight (0 = the legs as modelled); the legs are posed like the view model's.</param>
        internal static MeshData BuildMeshData(ICoreClientAPI capi, ItemStack gun, bool blockAtlas, bool always, float bipodW = 0f)
        {
            Item gunItem = gun?.Item;
            if (gunItem == null) return null;

            // v052-heavy: gun elements an attachment replaces (the Thompson drum hides the stick magazine) and bipod legs posed apart
            List<string> hide = null;
            FirearmProps gunProps = FirearmProps.FromStack(gun);
            foreach (string slot in ArsenalAttr.Slots)
            {
                ItemStack att = AttachmentUtil.GetAttachment(gun, slot, capi.World);
                string[] he = att == null ? null : AttachmentProps.FromStack(att).HideFor(gunProps.GunId);   // v0.700: per gun
                if (he == null || he.Length == 0) continue;
                hide ??= new List<string>();
                hide.AddRange(he);
            }
            BipodLeg[] legs = bipodW > 0f ? FirearmProps.FromStack(gun).Bipod?.Legs : null;
            if (legs != null && legs.Length > 0)
            {
                hide ??= new List<string>();
                foreach (BipodLeg l in legs) hide.AddRange(l.Elems);
            }
            else legs = null;

            MeshData gunMesh;
            ITexPositionSource baseSrc = blockAtlas ? new BlockAtlasItemSource(capi, gunItem) : capi.Tesselator.GetTextureSource(gunItem);
            ITexPositionSource src = CamoUtil.WrapTextureSource(capi, gun, baseSrc, blockAtlas);
            bool camo = !ReferenceEquals(src, baseSrc);
            if (hide != null) gunMesh = TesselateShapePart(capi, gunItem, src, hide.ToArray(), null);
            else if (blockAtlas || camo) capi.Tesselator.TesselateItem(gunItem, out gunMesh, src);
            else capi.Tesselator.TesselateItem(gunItem, out gunMesh);
            if (gunMesh == null) return null;
            MeshData mesh = gunMesh.Clone();

            MountFile mount = null;
            int added = hide != null ? 1 : 0;
            if (legs != null)
            {
                float ew = BipodRules.Ease(bipodW);
                float[] mat = new float[16];
                foreach (BipodLeg l in legs)
                {
                    MeshData lm = TesselateShapePart(capi, gunItem, src, null, l.Elems);
                    if (lm == null) continue;
                    lm = lm.Clone();
                    float px = l.Pivot[0] / 16f, py = l.Pivot[1] / 16f, pz = l.Pivot[2] / 16f;
                    Mat4f.Identity(mat);
                    Mat4f.Translate(mat, mat, px, py, pz);
                    Mat4f.RotateX(mat, mat, l.Splay * ew * GameMath.DEG2RAD);
                    Mat4f.RotateZ(mat, mat, l.Fold * ew * GameMath.DEG2RAD);
                    Mat4f.Translate(mat, mat, -px, -py, -pz);
                    lm.MatrixTransform(mat);
                    mesh.AddMeshData(lm);
                }
            }
            foreach (string slot in ArsenalAttr.Slots)
            {
                ItemStack att = AttachmentUtil.GetAttachment(gun, slot, capi.World);
                Item attItem = att?.Item;
                if (attItem == null) continue;
                AttachmentProps attProps = AttachmentProps.FromStack(att);
                if (attProps.ModelFor(gunProps.GunId) is AttachmentGunModel own && CamoUtil.TesselateGunModel(capi, gun, own, src) is MeshData ownMesh)   // v0.700: the extended magazine
                {
                    mesh.AddMeshData(ownMesh);
                    added++;
                    continue;
                }

                if (mount == null) mount = LoadMounts(capi, gunItem);
                float[] p = MountFor(mount, slot);
                if (p == null || p.Length < 3)
                {
                    WarnOnce(capi, gunItem.Code + "/" + slot, "Gunsmith: no mount point for slot " + slot + " on " + gunItem.Code + ", attachment not drawn.");
                    continue;
                }

                MeshData attMesh;
                // v0.600 fix2: an attachment's shape "ignoreElements" are its mounted-only parts (the M203's leaf sight sits on the rifle's
                // top rail): hidden on the loose item, drawn here on the gun (the whole shape)
                if (attItem.Shape?.IgnoreElements is { Length: > 0 })
                    attMesh = TesselateShapePart(capi, attItem, blockAtlas ? new BlockAtlasItemSource(capi, attItem) : capi.Tesselator.GetTextureSource(attItem), null, null);
                else if (blockAtlas) capi.Tesselator.TesselateItem(attItem, out attMesh, new BlockAtlasItemSource(capi, attItem));
                else capi.Tesselator.TesselateItem(attItem, out attMesh);
                if (attMesh == null)
                {
                    WarnOnce(capi, attItem.Code.ToString(), "Gunsmith: could not tesselate " + attItem.Code + ".");
                    continue;
                }
                MeshData am = attMesh.Clone();
                float attScale = attProps.ScaleFor(gunProps.Category);
                if (attScale != 1f) am.Scale(new Vec3f(), attScale, attScale, attScale);   // v0.700: about the mount point
                am.Translate(p[0] / 16f, p[1] / 16f, p[2] / 16f);
                mesh.AddMeshData(am);
                added++;
            }

            if (added == 0 && !camo && !always) return null; // nothing to draw: keep the vanilla gun mesh
            return mesh;
        }

        /// <summary>v052-heavy: the gun shape with some elements left out (<paramref name="ignore"/>) or only some (<paramref name="selective"/>).</summary>
        private static MeshData TesselateShapePart(ICoreClientAPI capi, Item item, ITexPositionSource src, string[] ignore, string[] selective)
        {
            if (item.Shape?.Base == null) return null;
            Shape shape = capi.TesselatorManager.GetCachedShape(item.Shape.Base)
                          ?? Shape.TryGet(capi, item.Shape.Base.CopyWithPathPrefixAndAppendixOnce("shapes/", ".json"));
            if (shape == null) return null;
            if (ignore != null && ignore.Length > 0)
            {
                shape = shape.Clone();
                shape.RemoveElements(ignore);
            }
            capi.Tesselator.TesselateShape("ma-gun " + item.Code, shape, out MeshData m, src, null, 0, 0, 0, null, selective);
            return m;
        }

        /// <summary>Cache key of one gun look (gun, attachments, finish): the key <see cref="GetRackMesh"/> caches under.</summary>
        internal static string RackKey(ItemStack gun)
            => gun?.Collectible?.Code == null ? null : gun.Collectible.Code + "|" + AttachmentUtil.CacheKey(gun) + CamoUtil.CacheKeySuffix(gun);

        /// <summary>Cached, NOT-to-be-modified gun mesh (block atlas, camo + attachments) for gun racks, leaned and stored guns. Clone
        /// before posing it. Main thread only (a finish inserts its textures into the block atlas); other threads use <see cref="TryGetRackMesh"/>.</summary>
        internal static MeshData GetRackMesh(ICoreClientAPI capi, ItemStack gun)
        {
            string key = RackKey(gun);
            if (key == null) return null;
            lock (rackCache) { if (rackCache.TryGetValue(key, out MeshData c)) return c; }
            MeshData m;
            try { m = BuildMeshData(capi, gun, true, true); }
            catch (System.Exception ex)
            {
                WarnOnce(capi, "rack:" + key, "Gunsmith: rack mesh failed for " + gun.Collectible.Code + ": " + ex.Message);
                m = null;
            }
            lock (rackCache) rackCache[key] = m;
            return m;
        }

        /// <summary>v060-fix-back: any thread. True when the mesh of this look (<see cref="RackKey"/>) has been built; the mesh is null
        /// when the build failed. Do not modify it.</summary>
        internal static bool TryGetRackMesh(string key, out MeshData mesh)
        {
            mesh = null;
            if (key == null) return false;
            lock (rackCache) return rackCache.TryGetValue(key, out mesh);
        }

        private static float[] MountFor(MountFile m, string slot)
        {
            if (m == null) return null;
            switch (slot)
            {
                case ArsenalAttr.SlotOptic: return m.optic;
                case ArsenalAttr.SlotMuzzle: return m.muzzleAttach;
                case ArsenalAttr.SlotBayonet: return m.muzzleAttach;   // v06-bayonet: the bayonet shape has its origin at the muzzle tip
                case ArsenalAttr.SlotMagazine: return m.magazine;
                case ArsenalAttr.SlotUnderbarrel: return m.underbarrel;
            }
            return null;
        }

        private static MountFile LoadMounts(ICoreClientAPI capi, Item gunItem)
        {
            string path = gunItem.Code.Path;
            if (path.StartsWith(ArsenalIds.GunCodePrefix)) path = path.Substring(ArsenalIds.GunCodePrefix.Length);
            if (mounts.TryGetValue(path, out MountFile cached)) return cached;

            MountFile mf = null;
            try
            {
                IAsset asset = capi.Assets.TryGet(new AssetLocation(ArsenalIds.ModId, "config/mountpoints/" + path + ".json"));
                mf = asset?.ToObject<MountFile>();
            }
            catch (System.Exception ex)
            {
                WarnOnce(capi, "mp:" + path, "Gunsmith: bad mount point file for " + path + ": " + ex.Message);
            }
            if (mf == null) WarnOnce(capi, "mp:" + path, "Gunsmith: no mount point file for " + path + ".");
            mounts[path] = mf;
            return mf;
        }

        private static void WarnOnce(ICoreClientAPI capi, string key, string msg)
        {
            if (warned.Add(key)) capi.Logger.Debug(msg);
        }

        /// <summary>Dispose cached mesh refs (module Dispose, LeaveWorld, texture/shape reload).</summary>
        public static void Dispose()
        {
            foreach (MultiTextureMeshRef r in cache.Values) r?.Dispose();
            cache.Clear();
            lock (rackCache) rackCache.Clear();
            CamoUtil.Dispose();
            mounts.Clear();
            warned.Clear();
            generation++; // invalidates every per-stack Entry
        }
    }
}
