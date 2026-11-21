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
