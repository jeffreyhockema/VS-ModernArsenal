using System;
using System.Collections.Generic;
using Vintagestory.API.Client;
using Vintagestory.API.Common;
using Vintagestory.API.Common.Entities;
using Vintagestory.API.MathTools;
using Vintagestory.GameContent;
using ModernArsenal.Gore.Shared;

namespace ModernArsenal.Gore.Body
{
    /// <summary>
    /// W3 (client). IGoreBodyClient for W1 (drips from wounds, fountains from stumps, the wounded-entity list) plus the
    /// registry of live <see cref="EntityBehaviorGore"/> instances and the wound -> decal-atlas set mapping.
    /// </summary>
    internal sealed class BodyClient : IGoreBodyClient
    {
        public static BodyClient Instance { get; private set; }

        private readonly ICoreClientAPI capi;
        private readonly HashSet<EntityBehaviorGore> live = new HashSet<EntityBehaviorGore>();
        private readonly List<EntityBehaviorGore> iter = new List<EntityBehaviorGore>();
        private DecalAtlasIndex atlas;
        private readonly float[] m1 = new float[16], m2 = new float[16];

        public BodyClient(ICoreClientAPI capi)
        {
            this.capi = capi;
            Instance = this;
        }

        public void Dispose()
        {
            iter.Clear();
            iter.AddRange(live);
            foreach (EntityBehaviorGore b in iter) b.ShutdownClient();
            live.Clear();
            iter.Clear();
            if (Instance == this) Instance = null;
        }

        public void Register(EntityBehaviorGore b) { if (b != null) live.Add(b); }
        public void Unregister(EntityBehaviorGore b) { if (b != null) live.Remove(b); }
        public int LiveCount => live.Count;

        public int AnchorCount
        {
            get { int n = 0; foreach (EntityBehaviorGore b in live) n += b.Anchors.Count; return n; }
        }

        /// <summary>Re-registers every wound decal (W2 store was cleared, or the level changed).</summary>
        public void RefreshAll()
        {
            iter.Clear();
            iter.AddRange(live);
            foreach (EntityBehaviorGore b in iter) b.RefreshClient();
            iter.Clear();
        }

        private DecalAtlasIndex Atlas => atlas ??= DecalAtlasIndex.Load(capi);

        /// <summary>The decal for a wound record: atlas set, variant, tint, age (W4 sets: wound-*, graze-*, stump-*, hole-*, scorch).</summary>
        public AttachedDecalSpec SpecFor(WoundRecord r, GoreMaterial mat, WoundAnchor a)
        {
            string ws = mat?.WoundSet ?? "flesh";
            bool hole = ws.StartsWith("hole-", StringComparison.OrdinalIgnoreCase);
            string baseSet = hole ? ws : "wound-" + ws;
            string set;
            int variant = r.Variant;
            switch (r.Kind)
            {
                case WoundKind.Graze: set = Pick("graze-" + ws, baseSet); break;
                case WoundKind.Stump: set = Pick("stump-" + ws, baseSet); break;
                case WoundKind.Burn: set = Pick("scorch", baseSet); break;
                case WoundKind.Hole: set = baseSet; break;
                default: set = baseSet; break;
            }
            if (Atlas.VariantCount(set) == 0) set = Pick("wound-flesh", null);
            int count = Math.Max(1, Atlas.VariantCount(set));
            if (string.Equals(set, "wound-flesh", StringComparison.OrdinalIgnoreCase) && count >= 6)
                variant = r.Kind == WoundKind.Exit ? 3 + variant % 3 : variant % 3;   // W4: 0-2 entry, 3-5 exit
            else variant %= count;
            int color = ColorUtil.WhiteArgb;
            if (GoreSettings.EffectiveLevel == GoreLevel.Reduced) color = ColorUtil.ToRgba(255, 150, 150, 150);
            if (r.Kind == WoundKind.Burn) color = ColorUtil.ToRgba(220, 255, 255, 255);
            double hours = capi.World.Calendar?.TotalHours ?? r.TotalHours;
            float age = (float)GameMath.Clamp((hours - r.TotalHours) / 6.0, 0, 1);
            return new AttachedDecalSpec { Set = set, Variant = variant, Color = color, Lifetime = 0, Age = age };
        }

        private string Pick(string want, string fallback)
        {
            if (want != null && Atlas.VariantCount(want) > 0) return want;
            return fallback ?? want;
        }

        // ================================================================== .mawounds (v0.4 diagnostic)

        private readonly ElementRaycast checkRay = new ElementRaycast();
        private float[] checkMats = new float[16 * 64];
        private bool[] checkSkip = new bool[64];
        private readonly List<ElementPose> checkFlat = new List<ElementPose>(128);
        private readonly float[] checkOut = new float[16];

        /// <summary>
        /// Client half of the wound check: for every wound anchor of the creatures within <paramref name="range"/> blocks, is it
        /// drawn this frame (TryGetMatrix), does it sit on a DRAWN side of its element in the CLIENT's pose, and is its centre
        /// free (not inside another element)? Uses the renderer's own ModelMat and the client animator's poses, so a server /
        /// client pose mismatch or a mark on a hidden side shows up here.
        /// </summary>
        public string CheckWounds(float range)
        {
            Vec3d me = capi.World.Player?.Entity?.Pos?.XYZ;
            if (me == null) return "no player";
            var sb = new System.Text.StringBuilder();
            int ents = 0, total = 0, drawn = 0, culled = 0, hidden = 0, buried = 0;
            iter.Clear();
            iter.AddRange(live);
            foreach (EntityBehaviorGore b in iter)
            {
                Entity e = b.entity;
                if (e == null || b.Anchors.Count == 0 || e.Pos.DistanceTo(me) > range) continue;
                ents++;
                int eTotal = 0, eDrawn = 0, eCulled = 0, eHidden = 0, eBuried = 0;
                bool posed = PrepareCheck(e, out BodyShapeInfo info);
                foreach (WoundAnchor a in b.Anchors)
                {
                    eTotal++;
                    bool ok;
                    try { ok = a.TryGetMatrix(checkOut); } catch (Exception) { ok = false; }
                    if (!ok) { eCulled++; continue; }
                    if (!posed || !info.IndexByName.TryGetValue(a.Record.Element ?? "", out int el)) { eDrawn++; continue; }
                    int face = Math.Min(5, (int)a.Record.Face);
                    if ((info.FaceMask[el] & (1 << face)) == 0) { eHidden++; continue; }
                    double nx = checkOut[8], ny = checkOut[9], nz = checkOut[10];
                    BodyMath.Normalize(ref nx, ref ny, ref nz);
                    double lift = 0.012 * Math.Max(0.5f, e.Properties?.Client?.Size ?? 1f);
                    if (checkRay.Buried(info, el, checkOut[12] + nx * lift, checkOut[13] + ny * lift, checkOut[14] + nz * lift, checkSkip)) { eBuried++; continue; }
                    eDrawn++;
                }
                total += eTotal; drawn += eDrawn; culled += eCulled; hidden += eHidden; buried += eBuried;
                sb.AppendFormat("  {0} #{1}: wounds {2}, drawn on a free visible side {3}, not drawn now {4}, hidden side {5}, buried {6}{7}",
                    e.Code?.Path, e.EntityId, eTotal, eDrawn, eCulled, eHidden, eBuried, posed ? "" : " (no client pose)");
                sb.AppendLine();
            }
            iter.Clear();
            string head = string.Format("mawounds: {0} wounded creature(s) within {1:0} blocks, {2} marks: {3} drawn and visible ({4:0.0}%), {5} not drawn this frame (culled / off screen / settings), {6} on a hidden side, {7} buried",
                ents, range, total, drawn, total == 0 ? 100.0 : 100.0 * drawn / total, culled, hidden, buried);
            string all = head + Environment.NewLine + sb;
            capi.Logger.Notification("[ModernArsenal] Gore " + all);
            return all;
        }

        private bool PrepareCheck(Entity e, out BodyShapeInfo info)
        {
            info = null;
            if (!(e.Properties?.Client?.Renderer is EntityShapeRenderer esr) || esr.ModelMat == null) return false;
            if (!(e.AnimManager?.Animator is AnimatorBase anim) || anim.RootPoses == null) return false;
            info = BodyShapeInfo.For(e, anim.RootElements, null, capi.Logger);
            if (info == null) return false;
            checkFlat.Clear();
            FlattenPoses(anim.RootPoses);
            if (checkFlat.Count != info.Count) return false;
            if (checkMats.Length < info.Count * 16) checkMats = new float[info.Count * 16];
            if (checkSkip.Length < info.Count) checkSkip = new bool[info.Count];
            for (int i = 0; i < checkFlat.Count; i++)
            {
                float[] m = checkFlat[i].AnimModelMatrix;
                if (m == null) return false;
                Array.Copy(m, 0, checkMats, i * 16, 16);
            }
            CompositeShape cs = e.Properties.Client.Shape;
            checkRay.Prepare(info, checkMats, esr.ModelMat, cs?.offsetX ?? 0, cs?.offsetY ?? 0, cs?.offsetZ ?? 0);
            info.SeveredMask(GoreAttr.GetSevered(e), checkSkip);
            return true;
        }

        private void FlattenPoses(List<ElementPose> poses)
        {
            if (poses == null) return;
            foreach (ElementPose p in poses) { checkFlat.Add(p); FlattenPoses(p.ChildElementPoses); }
        }

        // ================================================================== IGoreBodyClient

        public int GetWoundPoints(Entity e, Vec3d[] buffer)
        {
            if (e == null || buffer == null) return 0;
            EntityBehaviorGore b = e.GetBehavior<EntityBehaviorGore>();
            if (b == null) return 0;
            int n = 0;
            IReadOnlyList<WoundAnchor> list = b.Anchors;
            for (int i = 0; i < list.Count && n < buffer.Length; i++)
            {
                WoundAnchor a = list[i];
                if (a.Record.Kind == WoundKind.Burn || a.Record.Kind == WoundKind.Hole) continue;
                if (!a.TryGetWorldPoint(out Vec3d p)) continue;
                if (buffer[n] == null) buffer[n] = new Vec3d();
                buffer[n].Set(p.X, p.Y, p.Z);
                n++;
            }
            return n;
        }

        public bool TryGetStump(Entity e, string partCode, out Vec3d worldPos, out Vec3d dir)
        {
            worldPos = null; dir = null;
            if (e == null || partCode == null) return false;
            Shape shape = e.Properties?.Client?.LoadedShapeForEntity;
            if (!(e.Properties?.Client?.Renderer is EntityShapeRenderer esr) || shape == null) return false;
            BodyShapeInfo info = BodyShapeInfo.For(e, shape.Elements, shape.Animations, capi.Logger);
            BodyPart part = info?.Part(partCode);
            if (part == null) return false;
            int parent = info.Parent[part.Root];
            if (parent < 0) return false;
            ElementPose pp = e.AnimManager?.Animator?.GetPosebyName(info.Elements[parent].Name);
            if (pp?.AnimModelMatrix == null) return false;
            Vec3d cam = capi.World.Player?.Entity?.CameraPos;
            if (cam == null) return false;
            info.PivotInParent(part.Root, out float px, out float py, out float pz);
            Mat4f.Mul(m1, esr.ModelMat, pp.AnimModelMatrix);
            BodyMath.TransformPoint(m1, px, py, pz, out double wx, out double wy, out double wz);
            // outward: from the parent's centre through the pivot
            double cx = info.SizeX[parent] * 0.5, cy = info.SizeY[parent] * 0.5, cz = info.SizeZ[parent] * 0.5;
            BodyMath.TransformVector(m1, px - cx, py - cy, pz - cz, out double dx, out double dy, out double dz);
            BodyMath.Normalize(ref dx, ref dy, ref dz);
            worldPos = new Vec3d(wx + cam.X, wy + cam.Y, wz + cam.Z);
            dir = new Vec3d(dx, dy, dz);
            return true;
        }

        public void CollectWounded(Vec3d near, float range, List<Entity> into)
        {
            if (near == null || into == null) return;
            double r2 = (double)range * range;
            foreach (EntityBehaviorGore b in live)
            {
                Entity e = b.entity;
                if (e == null || b.WoundCount == 0 || e.State == EnumEntityState.Despawned) continue;
                double dx = e.Pos.X - near.X, dy = e.Pos.InternalY - near.Y, dz = e.Pos.Z - near.Z;
                if (dx * dx + dy * dy + dz * dz <= r2) into.Add(e);
            }
        }
    }
}
