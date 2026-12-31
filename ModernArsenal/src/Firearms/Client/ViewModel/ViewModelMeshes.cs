using System;
using System.Collections.Generic;
using Vintagestory.API.Client;
using Vintagestory.API.Common;
using Vintagestory.API.Datastructures;
using Vintagestory.API.MathTools;
using ModernArsenal.Shared;

namespace ModernArsenal.Firearms.Client.ViewModel
{
    /// <summary>
    /// GPU meshes of one gun + attachment combination for the first-person view model: the body (all elements that are not a
    /// moving part, plus the optic / muzzle / underbarrel attachments) and one mesh per moving part ("mag", "action", "lid"...,
    /// element lists in config/viewmodel.json). An extended magazine is added to the "mag" part so it drops with the magazine.
    /// Mesh units = shape units / 16 (not centred), the same as the vanilla item mesh.
    /// </summary>
    public sealed class VmMeshSet
    {
        public MultiTextureMeshRef Body;
        public string[] PartNames = Array.Empty<string>();
        /// <summary>Per part; null when the gun has no elements for it.</summary>
        public MultiTextureMeshRef[] PartRefs = Array.Empty<MultiTextureMeshRef>();
        /// <summary>Index of the parent part (its transform is applied first), or -1.</summary>
        public int[] PartParent = Array.Empty<int>();
        /// <summary>Rotation pivot of each part, mesh units.</summary>
        public float[][] PartPivot = Array.Empty<float[]>();
        /// <summary>Grip point and sight point, mesh units.</summary>
        public float[] Grip = new float[3], Sight = new float[3];
        /// <summary>Overlay texture of the mounted optic at full ADS (viewmodel.json opticOverlay), or null.</summary>
        public string OpticOverlay;
        /// <summary>Reticle dot of the mounted optic (viewmodel.json opticDot: r, g, b, dotPx, glowPx), or null.</summary>
        public float[] OpticDot;
        /// <summary>A foregrip attachment is mounted: the first-person left hand rests on it (anchor gripLfg).</summary>
        public bool Foregrip;
        /// <summary>v06-launchers: an under-barrel grenade launcher (M203) is mounted: the left hand rests on it (anchor gripLgl).</summary>
        public bool GripGl;
        /// <summary>v0.600 fix2: sum of the fitted attachments' hip-pose offsets (<see cref="VmGunConfig.AttachHip"/>), or null.</summary>
        public VmPose HipOffset;
        /// <summary>CPU copy of the body mesh (positions xyz and triangle indices, mesh units) for placing blood flecks (gore system); null when unavailable.</summary>
        public float[] BodyXyz;
        public int[] BodyIdx;

        /// <summary>Keeps the body triangles (additive; only stores what the build already produced).</summary>
        public void CaptureBody(MeshData m)
        {
            try
            {
                int vc = m.VerticesCount, ic = m.IndicesCount;
                if (vc <= 0 || ic < 3 || m.xyz == null || m.Indices == null) return;
                BodyXyz = new float[vc * 3];
                Array.Copy(m.xyz, BodyXyz, vc * 3);
                BodyIdx = new int[ic];
                Array.Copy(m.Indices, BodyIdx, ic);
            }
            catch (Exception) { BodyXyz = null; BodyIdx = null; }
        }

        public int IndexOf(string part)
        {
            for (int i = 0; i < PartNames.Length; i++) if (PartNames[i] == part) return i;
            return -1;
        }

        public void Dispose()
        {
            Body?.Dispose();
            foreach (MultiTextureMeshRef r in PartRefs) r?.Dispose();
            Body = null;
        }
    }

    /// <summary>
    /// Builds and caches <see cref="VmMeshSet"/>s per gun item + attachment key (client render thread only). The fast path (same
    /// stack object, same attachment stacks) allocates nothing. Disposed on LeaveWorld / ReloadShapes / ReloadTextures and on
    /// client module dispose, never from the server side (review finding #1).
    /// </summary>
    public static class ViewModelMeshes
    {
        private static readonly string[] GripElems = { "pistol_grip", "grip_frame", "stock_wrist", "grip_rear" };
        private static readonly Dictionary<string, VmMeshSet> cache = new Dictionary<string, VmMeshSet>();
        private static readonly HashSet<string> failed = new HashSet<string>();

        // fast path: last resolved stack
        private static ItemStack lastStack, lastA0, lastA1, lastA2, lastA3, lastA4;   // lastA4: v06-bayonet
        private static VmMeshSet lastSet;

        public static VmMeshSet Get(ICoreClientAPI capi, ItemStack stack, FirearmProps props, VmGunConfig gcfg, ViewModelConfig cfg, GunMounts mounts)
        {
            if (stack?.Item == null) return null;
            ITreeAttribute tree = stack.Attributes?.GetTreeAttribute(ArsenalAttr.Attach);
            ItemStack a0 = null, a1 = null, a2 = null, a3 = null, a4 = null;
            if (tree != null && tree.Count > 0)
            {
                a0 = tree.GetItemstack(ArsenalAttr.SlotOptic);
                a1 = tree.GetItemstack(ArsenalAttr.SlotMuzzle);
                a2 = tree.GetItemstack(ArsenalAttr.SlotMagazine);
                a3 = tree.GetItemstack(ArsenalAttr.SlotUnderbarrel);
                a4 = tree.GetItemstack(ArsenalAttr.SlotBayonet);   // v06-bayonet
            }
            if (lastSet != null && stack == lastStack && a0 == lastA0 && a1 == lastA1 && a2 == lastA2 && a3 == lastA3 && a4 == lastA4) return lastSet;

            string key = stack.Item.Code + "|" + AttachmentUtil.CacheKey(stack) + CamoUtil.CacheKeySuffix(stack);   // CAMO (showcase): finish is part of the mesh key
            if (!cache.TryGetValue(key, out VmMeshSet set))
            {
                if (failed.Contains(key)) return null;
                try { set = Build(capi, stack, props, gcfg, cfg, mounts); }
                catch (Exception e)
                {
                    capi.Logger.Warning("[ModernArsenal] View-model mesh build failed for {0}, using the vanilla held item: {1}", key, e.Message);
                    set = null;
                }
                if (set == null) { failed.Add(key); return null; }
                cache[key] = set;
            }
            lastStack = stack; lastA0 = a0; lastA1 = a1; lastA2 = a2; lastA3 = a3; lastA4 = a4; lastSet = set;
            return set;
        }

        /// <summary>Frees every cached mesh (client thread). Safe to call repeatedly.</summary>
        public static void Dispose()
        {
            foreach (VmMeshSet s in cache.Values) s?.Dispose();
            cache.Clear();
            failed.Clear();
            lastStack = lastA0 = lastA1 = lastA2 = lastA3 = lastA4 = null;
            lastSet = null;
            ArmsMeshes.Dispose();   // first-person arms meshes share the same lifetime
            NativeArmsMeshes.Dispose();   // v052-nativearms
        }

        private static VmMeshSet Build(ICoreClientAPI capi, ItemStack stack, FirearmProps props, VmGunConfig gcfg, ViewModelConfig cfg, GunMounts mounts)
        {
            Item item = stack.Item;
            if (item.Shape?.Base == null) return null;
            Shape shape = capi.TesselatorManager.GetCachedShape(item.Shape.Base)
                          ?? Shape.TryGet(capi, item.Shape.Base.CopyWithPathPrefixAndAppendixOnce("shapes/", ".json"));
            if (shape?.Elements == null) return null;

            var all = new List<ShapeElement>();
            Collect(shape.Elements, all);

            // ---- split element names into parts
            var partNames = new List<string>();
            var partElems = new List<List<ShapeElement>>();
            var taken = new HashSet<string>();
            foreach (var kv in gcfg.Parts)
            {
                var list = new List<ShapeElement>();
                foreach (ShapeElement e in all)
                {
                    if (e.Name == null || taken.Contains(e.Name) || !Matches(e.Name, kv.Value)) continue;
                    list.Add(e);
                    taken.Add(e.Name);
                }
                partNames.Add(kv.Key);
                partElems.Add(list);
            }

            var set = new VmMeshSet
            {
                PartNames = partNames.ToArray(),
                PartRefs = new MultiTextureMeshRef[partNames.Count],
                PartParent = new int[partNames.Count],
                PartPivot = new float[partNames.Count][],
            };

            // ---- flip-up iron sights fold down under a mounted optic (guns.<id>.foldWithOptic), so they never block the eyepiece
            var hidden = new HashSet<string>(taken);
            if (gcfg.FoldWithOptic.Length > 0 && !props.IntegralScope && AttachmentUtil.GetAttachment(stack, ArsenalAttr.SlotOptic, capi.World) != null)
                foreach (ShapeElement e in all)
                    if (e.Name != null && Matches(e.Name, gcfg.FoldWithOptic)) hidden.Add(e.Name);

            // ---- v052-heavy: gun elements a fitted attachment replaces (the Thompson drum hides the stick magazine): in no mesh at all
            HashSet<string> attHide = null;
            foreach (string slot in ArsenalAttr.Slots)
            {
                ItemStack att = AttachmentUtil.GetAttachment(stack, slot, capi.World);
                string[] he = att == null ? null : AttachmentProps.FromStack(att).HideFor(props.GunId);   // v0.700: per gun
                if (he == null || he.Length == 0) continue;
                attHide ??= new HashSet<string>();
                foreach (string n in he) { attHide.Add(n); hidden.Add(n); }
            }

            // ---- body
            MeshData body;
            if (hidden.Count > 0)
            {
                CompositeShape cs = item.Shape.Clone();
                var ignore = new string[hidden.Count];
                hidden.CopyTo(ignore);
                cs.IgnoreElements = ignore;
                CamoUtil.TesselateItem(capi, stack, item, cs, out body);   // CAMO: gun finish applied (plain vanilla tesselation for factory guns)
            }
            else CamoUtil.TesselateItem(capi, stack, item, item.Shape, out body);   // CAMO
            if (body == null) return null;
            body = body.Clone();

            // ---- parts
            var partMeshes = new MeshData[partNames.Count];
            for (int i = 0; i < partNames.Count; i++)
            {
                if (partElems[i].Count == 0) continue;
                CompositeShape cs = item.Shape.Clone();
                var selList = new List<string>(partElems[i].Count);
                foreach (ShapeElement pe in partElems[i]) if (attHide == null || !attHide.Contains(pe.Name)) selList.Add(pe.Name);   // v052-heavy
                if (selList.Count == 0) continue;
                string[] sel = selList.ToArray();
                cs.SelectiveElements = sel;
                cs.IgnoreElements = null;
                CamoUtil.TesselateItem(capi, stack, item, cs, out MeshData pm);   // CAMO
                partMeshes[i] = pm?.Clone();
            }

            // ---- attachments (same placement as Gunsmith/AttachmentRenderer: attachment mount origin at the gun's mount point)
            int magIdx = partNames.IndexOf("mag");
            bool opticMounted = false;
            float opticSight = 0f;
            foreach (string slot in ArsenalAttr.Slots)
            {
                ItemStack att = AttachmentUtil.GetAttachment(stack, slot, capi.World);
                Item attItem = att?.Item;
                if (attItem == null) continue;
                float[] p = slot switch
                {
                    ArsenalAttr.SlotOptic => mounts?.Optic,
                    ArsenalAttr.SlotMuzzle => mounts?.MuzzleAttach,
                    ArsenalAttr.SlotMagazine => mounts?.Magazine,
                    ArsenalAttr.SlotBayonet => mounts?.MuzzleAttach,   // v06-bayonet: shape origin at the muzzle tip
                    _ => mounts?.Underbarrel,
                };
                if (p == null) continue;
                if (slot == ArsenalAttr.SlotUnderbarrel && attItem.Code.Path.Contains("foregrip")) set.Foregrip = true;
                if (slot == ArsenalAttr.SlotUnderbarrel && Launchers.GlAttachmentProps.From(attItem).GrenadeLauncher) set.GripGl = true;   // v06-launchers
                set.HipOffset = gcfg.AddAttachHip(set.HipOffset, attItem.Code.Path);   // v0.600 fix2
                // v0.600 fix2: an attachment's "ignoreElements" are its mounted-only parts (the M203's leaf sight sits on the rifle's top
                // rail): hidden on the loose item (inventory, ground, hand), drawn when it is on a gun
                MeshData am;
                AttachmentProps attProps = AttachmentProps.FromStack(att);
                AttachmentGunModel own = attProps.ModelFor(props.GunId);   // v0.700: the extended magazine is the gun's own, longer
                if (own != null && (am = CamoUtil.TesselateGunModel(capi, stack, own)) != null) p = null;
                else if (attItem.Shape?.IgnoreElements is { Length: > 0 })
                {
                    CompositeShape acs = attItem.Shape.Clone();
                    acs.IgnoreElements = null;
                    capi.Tesselator.TesselateItem(attItem, acs, out am);
                }
                else capi.Tesselator.TesselateItem(attItem, out am);
                if (am == null) continue;
                am = am.Clone();
                float attScale = attProps.ScaleFor(props.Category);
                if (p != null && attScale != 1f) am.Scale(new Vec3f(), attScale, attScale, attScale);   // v0.700: about the mount point
                if (p != null) am.Translate(p[0] / 16f, p[1] / 16f, p[2] / 16f);
                if (slot == ArsenalAttr.SlotMagazine && magIdx >= 0 && partMeshes[magIdx] == null && attHide != null) partMeshes[magIdx] = am;   // v052-heavy: the drum IS the magazine part
                else if (slot == ArsenalAttr.SlotMagazine && magIdx >= 0 && partMeshes[magIdx] != null) partMeshes[magIdx].AddMeshData(am);
                else body.AddMeshData(am);
                if (slot == ArsenalAttr.SlotOptic && !props.IntegralScope && cfg.OpticSightHeight.TryGetValue(attItem.Code.Path, out float h))
                {
                    opticMounted = true;
                    if (cfg.OpticOverlay.TryGetValue(attItem.Code.Path, out string ov)) set.OpticOverlay = ov;
                    if (cfg.OpticDot.TryGetValue(attItem.Code.Path, out float[] dot)) set.OpticDot = dot;
                    opticSight = h;
                }
            }

            set.CaptureBody(body);
            set.Body = capi.Render.UploadMultiTextureMesh(body);
            for (int i = 0; i < partNames.Count; i++)
            {
                if (partMeshes[i] != null) set.PartRefs[i] = capi.Render.UploadMultiTextureMesh(partMeshes[i]);
                set.PartParent[i] = gcfg.Parents.TryGetValue(partNames[i], out string par) ? partNames.IndexOf(par) : -1;
                if (gcfg.Pivots.TryGetValue(partNames[i], out float[] pv)) set.PartPivot[i] = new[] { pv[0] / 16f, pv[1] / 16f, pv[2] / 16f };
                else set.PartPivot[i] = Centre(partElems[i]);
            }

            // ---- grip (bounds centre at 65 % height of the first grip element; same rule as derive-transforms.js / viewmodel-emu.js)
            float[] grip = null;
            foreach (string gn in GripElems)
            {
                var sel = all.FindAll(e => e.Name == gn);
                if (sel.Count == 0) continue;
                Bounds(sel, out float[] lo, out float[] hi);
                grip = new[] { (lo[0] + hi[0]) / 2f, lo[1] + (hi[1] - lo[1]) * 0.65f, (lo[2] + hi[2]) / 2f };
                break;
            }
            if (grip == null)
            {
                Bounds(all, out float[] lo, out float[] hi);
                grip = new[] { lo[0] + (hi[0] - lo[0]) * 0.35f, (lo[1] + hi[1]) / 2f, (lo[2] + hi[2]) / 2f };
            }
            set.Grip = grip;

            // ---- sight point: optic attachment > per-gun absolute sight > optic mount + sight height
            float[] opt = mounts?.Optic ?? new[] { grip[0] * 16f + 4f, grip[1] * 16f + 5f, 8f };
            if (opticMounted) set.Sight = new[] { opt[0] / 16f, (opt[1] + opticSight) / 16f, opt[2] / 16f };
            else if (gcfg.Sight != null) set.Sight = new[] { gcfg.Sight[0] / 16f, gcfg.Sight[1] / 16f, gcfg.Sight[2] / 16f };
            else set.Sight = new[] { opt[0] / 16f, (opt[1] + gcfg.SightHeight) / 16f, opt[2] / 16f };
            return set;
        }

        private static void Collect(ShapeElement[] elems, List<ShapeElement> into)
        {
            foreach (ShapeElement e in elems)
            {
                if (e == null) continue;
                into.Add(e);
                if (e.Children != null) Collect(e.Children, into);
            }
        }

        private static bool Matches(string name, string[] patterns)
        {
            foreach (string p in patterns)
            {
                if (string.IsNullOrEmpty(p)) continue;
                if (p == name) return true;
                if (p[p.Length - 1] == '*' && name.StartsWith(p.Substring(0, p.Length - 1), StringComparison.Ordinal)) return true;
            }
            return false;
        }

        private static float[] Centre(List<ShapeElement> elems)
        {
            if (elems.Count == 0) return new float[3];
            Bounds(elems, out float[] lo, out float[] hi);
            return new[] { (lo[0] + hi[0]) / 2f, (lo[1] + hi[1]) / 2f, (lo[2] + hi[2]) / 2f };
        }

        /// <summary>Mesh-unit bounds of top-level elements including their own rotation (ShapeTesselator order X, Y, Z about rotationOrigin).</summary>
        private static void Bounds(List<ShapeElement> elems, out float[] lo, out float[] hi)
        {
            lo = new[] { float.MaxValue, float.MaxValue, float.MaxValue };
            hi = new[] { float.MinValue, float.MinValue, float.MinValue };
            float[] m = Mat4f.Create(), v = new float[4], o = new float[4];
            foreach (ShapeElement e in elems)
            {
                if (e.From == null || e.To == null) continue;
                double[] ro = e.RotationOrigin ?? new double[3];
                Mat4f.Identity(m);
                Mat4f.Translate(m, m, (float)ro[0] / 16f, (float)ro[1] / 16f, (float)ro[2] / 16f);
                Mat4f.RotateX(m, m, (float)(e.RotationX * GameMath.DEG2RAD));
                Mat4f.RotateY(m, m, (float)(e.RotationY * GameMath.DEG2RAD));
                Mat4f.RotateZ(m, m, (float)(e.RotationZ * GameMath.DEG2RAD));
                Mat4f.Translate(m, m, -(float)ro[0] / 16f, -(float)ro[1] / 16f, -(float)ro[2] / 16f);
                for (int c = 0; c < 8; c++)
                {
                    v[0] = (float)((c & 1) == 0 ? e.From[0] : e.To[0]) / 16f;
                    v[1] = (float)((c & 2) == 0 ? e.From[1] : e.To[1]) / 16f;
                    v[2] = (float)((c & 4) == 0 ? e.From[2] : e.To[2]) / 16f;
                    v[3] = 1f;
                    Mat4f.MulWithVec4(m, v, o);
                    for (int k = 0; k < 3; k++) { lo[k] = Math.Min(lo[k], o[k]); hi[k] = Math.Max(hi[k], o[k]); }
                }
            }
            if (lo[0] > hi[0]) { lo = new float[3]; hi = new float[3]; }
        }
    }
}
