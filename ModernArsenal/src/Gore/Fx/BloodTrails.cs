using System;
using System.Collections.Generic;
using Vintagestory.API.Client;
using Vintagestory.API.Common;
using Vintagestory.API.Common.Entities;
using Vintagestory.API.Datastructures;
using Vintagestory.API.MathTools;
using ModernArsenal.Gore.Shared;
using ModernArsenal.Shared;

namespace ModernArsenal.Gore.Fx
{
    /// <summary>
    /// W1 OWNED. Drips, blood trails and corpse pools (cosmetic, local, clients may differ). A 100 ms tick over the wounded entities
    /// near the camera: bodies with HP below 60 % (or hit within the last seconds) drip from a wound point every 0.15-0.4 s and leave
    /// a drip decal about every 0.8 blocks they walk. Wound points come from the body service when it exists
    /// (<see cref="IGoreBodyClient"/>); otherwise from where we saw the entity get hit (remembered body-relative height).
    /// Fresh corpses get one pool decal that grows.
    /// </summary>
    internal sealed class BloodTrails
    {
        private sealed class Tracked
        {
            public long Id;
            public GoreMaterial Mat;
            public double RelY;
            public long FreshUntilMs;
            public long UntilMs;
            public long NextDripMs;
            public readonly Vec3d LastDecal = new Vec3d();
            public bool HasLast;
        }

        private readonly ICoreClientAPI capi;
        private readonly GoreSprayer sprayer;
        private readonly Dictionary<long, Tracked> map = new Dictionary<long, Tracked>();
        private readonly List<long> remove = new List<long>();
        private readonly List<Entity> wounded = new List<Entity>();
        private readonly Vec3d[] pts = new Vec3d[16];
        private readonly Vec3d at = new Vec3d();
        private readonly BlockPos bp = new BlockPos(0, 0, 0, 0);
        private long tickId;
        private int counter;

        public int TrackedCount => map.Count;

        public BloodTrails(ICoreClientAPI capi, GoreSprayer sprayer)
        {
            this.capi = capi;
            this.sprayer = sprayer;
            for (int i = 0; i < pts.Length; i++) pts[i] = new Vec3d();
            tickId = capi.Event.RegisterGameTickListener(dt => SafeRun.Guard(capi.Logger, GoreIds.CtxClientFx + ".trails", () => Tick()), SafeRun.ErrorHandler(capi.Logger, GoreIds.CtxClientFx + ".trails"), 100);
        }

        public void Dispose()
        {
            if (tickId != 0) capi.Event.UnregisterGameTickListener(tickId);
            tickId = 0;
            map.Clear();
        }

        public void Clear() => map.Clear();

        /// <summary>An entity was just hit and survived: remember it (body-relative wound height) and drip for a few seconds regardless of HP.</summary>
        public void Hit(Entity e, GoreMaterial m, double relY)
        {
            if (e == null || m == null || !m.Trail || m.Fluid == null || map.Count >= 48 && !map.ContainsKey(e.EntityId) || e is EntityPlayer && !GoreSettings.ShowWoundsOn(true)) return;   // v06r-gorebal GORE-9
            long now = capi.ElapsedMilliseconds;
            if (!map.TryGetValue(e.EntityId, out Tracked t))
            {
                t = new Tracked { Id = e.EntityId };
                map[e.EntityId] = t;
            }
            t.Mat = m;
            t.RelY = relY;
            t.FreshUntilMs = now + 3500;
            t.UntilMs = now + 90000;
        }

        // ------------------------------------------------------------------ tick

        private void Tick()
        {
            if (!GoreSettings.BloodTrails) { if (map.Count > 0) map.Clear(); return; }
            EntityPlayer me = capi.World.Player?.Entity;
            if (me == null) return;
            long now = capi.ElapsedMilliseconds;
            Vec3d cam = me.CameraPos;
            float range = Math.Min(48f, GoreSettings.LodDistance);
            double r2 = (double)range * range;
            GoreLevel level = GoreSettings.EffectiveLevel;

            // entities the body service knows carry wounds (also ones we never saw being hit, e.g. after joining)
            IGoreBodyClient body = GoreClientServices.Body;
            if (body != null && (counter++ & 3) == 0)
            {
                wounded.Clear();
                body.CollectWounded(cam, range, wounded);
                for (int i = 0; i < wounded.Count && map.Count < 32; i++)
                {
                    Entity e = wounded[i];
                    if (e == null || !e.Alive || map.ContainsKey(e.EntityId)) continue;
                    if (e is EntityPlayer && !GoreSettings.ShowWoundsOn(true)) continue;   // v06r-gorebal GORE-9
                    GoreMaterial m = GoreMaterialTable.Current.Resolve(e);
                    if (m == null || !m.Trail || m.Fluid == null) continue;
                    map[e.EntityId] = new Tracked { Id = e.EntityId, Mat = m, RelY = (e.SelectionBox?.Y2 ?? 1f) * 0.5, UntilMs = now + 20000 };
                }
            }

            remove.Clear();
            foreach (KeyValuePair<long, Tracked> kv in map)
            {
                Tracked t = kv.Value;
                Entity e = capi.World.GetEntityById(kv.Key);
                if (e == null || !e.Alive || now > t.UntilMs) { remove.Add(kv.Key); continue; }
                double dx = e.Pos.X - cam.X, dy = e.Pos.InternalY - cam.Y, dz = e.Pos.Z - cam.Z;
                if (dx * dx + dy * dy + dz * dz > r2) continue;

                float hp = HealthFraction(e);
                bool bleeding = now < t.FreshUntilMs || hp < 0.6f;
                if (!bleeding) continue;

                if (now >= t.NextDripMs)
                {
                    var rng = new GoreRng(unchecked((int)now) ^ (int)kv.Key);
                    float urgency = now < t.FreshUntilMs ? 1f : 1f - hp / 0.6f;      // 0..1: lower HP drips faster
                    t.NextDripMs = now + (long)(rng.Range(150f, 400f) * (1.4f - 0.8f * urgency));
                    if (PickWound(body, e, t, ref rng, now)) sprayer.Drip(at, t.Mat, ref rng, level);
                    else sprayer.Drip(at.Set(e.Pos.X, e.Pos.InternalY + t.RelY, e.Pos.Z), t.Mat, ref rng, level);
                }

                // a drip decal where the creature has walked
                double mx = e.Pos.X - t.LastDecal.X, mz = e.Pos.Z - t.LastDecal.Z;
                if (!t.HasLast) { t.LastDecal.Set(e.Pos.X, e.Pos.InternalY, e.Pos.Z); t.HasLast = true; }
                else if (mx * mx + mz * mz >= 0.64 && e.OnGround)
                {
                    t.LastDecal.Set(e.Pos.X, e.Pos.InternalY, e.Pos.Z);
                    var rng = new GoreRng(unchecked((int)now * 31) ^ (int)kv.Key);
                    DripDecal(e.Pos.X, e.Pos.InternalY, e.Pos.Z, t.Mat, ref rng);
                }
            }
            foreach (long id in remove) map.Remove(id);
        }

        private bool PickWound(IGoreBodyClient body, Entity e, Tracked t, ref GoreRng rng, long now)
        {
            if (body == null) return false;
            int n = body.GetWoundPoints(e, pts);
            if (n <= 0) return false;
            Vec3d p = pts[rng.Next(Math.Min(n, pts.Length))];
            at.Set(p.X, p.Y, p.Z);
            return true;
        }

        private static float HealthFraction(Entity e)
        {
            ITreeAttribute h = e.WatchedAttributes?.GetTreeAttribute("health");
            if (h == null) return 1f;
            float max = h.GetFloat("maxhealth", 0f);
            if (max <= 0f) max = h.GetFloat("basemaxhealth", 0f);
            if (max <= 0f) return 1f;
            return GameMath.Clamp(h.GetFloat("currenthealth", max) / max, 0f, 1f);
        }

        // ------------------------------------------------------------------ decals

        /// <summary>The floor below (x, y, z): the first block with a collision box within 3 blocks. False when none.</summary>
        private bool Ground(double x, double y, double z, out BlockPos pos, out double top)
        {
            IBlockAccessor ba = capi.World.BlockAccessor;
            int bx = (int)Math.Floor(x), bz = (int)Math.Floor(z), by = (int)Math.Floor(y + 0.2);
            for (int d = 0; d <= 3; d++)
            {
                bp.Set(bx, by - d, bz);
                Block b = ba.GetBlock(bp);
                if (b == null || b.Id == 0) continue;
                Cuboidf[] boxes = b.CollisionBoxes;
                if (boxes == null || boxes.Length == 0) continue;
                float y2 = 0f;
                foreach (Cuboidf c in boxes) y2 = Math.Max(y2, c.Y2);
                pos = new BlockPos(bx, by - d, bz, 0);
                top = by - d + y2;
                return true;
            }
            pos = null; top = 0;
            return false;
        }

        private void DripDecal(double x, double y, double z, GoreMaterial m, ref GoreRng rng)
        {
            IGoreDecals decals = GoreClientServices.Decals;
            if (decals == null || m == null || !m.Splats || !Ground(x, y, z, out BlockPos pos, out double top)) return;
            var spec = new BlockDecalSpec
            {
                Pos = pos,
                Face = BlockFacing.UP,
                Point = new Vec3d(x + rng.Range(-0.08f, 0.08f), top, z + rng.Range(-0.08f, 0.08f)),
                Size = rng.Range(0.08f, 0.15f),
                RotDeg = rng.Range(0f, 360f),
                Kind = DecalKind.Drip,
                Set = "drip-" + GoreSprayer.SuffixOf(m),
                Variant = -1,
                Seed = (int)rng.NextUInt(),
                Color = ColorUtil.ToRgba(235, 255, 255, 255),
                Stretch = 1f,
            };
            decals.AddBlockDecal(in spec);
        }

        /// <summary>One pool under a fresh corpse (grows over 6 s). <paramref name="delay"/> lets the body settle first.</summary>
        public void Pool(double x, double y, double z, GoreMaterial m, float size, float delay, int seed)
        {
            IGoreDecals decals = GoreClientServices.Decals;
            if (decals == null || m == null || !m.Trail || !m.Splats || m.Fluid == null || !Ground(x, y, z, out BlockPos pos, out double top)) return;
            var rng = new GoreRng(seed);
            var spec = new BlockDecalSpec
            {
                Pos = pos,
                Face = BlockFacing.UP,
                Point = new Vec3d(x, top, z),
                Size = size,
                RotDeg = rng.Range(0f, 360f),
                Kind = DecalKind.Pool,
                Set = "pool-" + GoreSprayer.SuffixOf(m),
                Variant = -1,
                Seed = seed,
                Color = ColorUtil.ToRgba(245, 255, 255, 255),
                Delay = delay,
                Stretch = 1f,
                GrowSeconds = 6f,
            };
            decals.AddBlockDecal(in spec);
        }
    }
}
