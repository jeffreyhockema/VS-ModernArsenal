using System;
using Vintagestory.API.Client;
using Vintagestory.API.Common;
using Vintagestory.API.MathTools;
using ModernArsenal.Gore.Shared;
using ModernArsenal.Shared;

namespace ModernArsenal.Gore.Decals
{
    /// <summary>
    /// W2's <see cref="IGoreDecals"/> (GoreClientServices.Decals): validates and times block decals, hands them to the clipper and
    /// the store, registers attached decals, and runs bullet impacts / explosion scorch through <see cref="ImpactFx"/>.
    /// Every public method is guarded: nothing ever throws into the caller (render / packet code of other workstreams).
    /// </summary>
    public sealed class GoreDecals : IGoreDecals
    {
        private readonly ICoreClientAPI capi;
        private readonly DecalRenderer renderer;
        private readonly BlockDecalStore blocks;
        private readonly AttachedDecalStore attached;
        private readonly DecalAtlas atlas;
        private readonly DecalClipper clipper;
        private readonly System.Func<Block, DecalKind, bool> accepts;
        public ImpactFx Impacts { get; }

        public GoreDecals(ICoreClientAPI capi, DecalRenderer renderer, BlockDecalStore blocks, AttachedDecalStore attached, DecalAtlas atlas)
        {
            this.capi = capi;
            this.renderer = renderer;
            this.blocks = blocks;
            this.attached = attached;
            this.atlas = atlas;
            clipper = new DecalClipper(capi);
            accepts = Accepts;
            Impacts = new ImpactFx(capi, this);
        }

        /// <summary>The client's view distance setting in blocks (the loaded terrain radius); 128 when unknown.</summary>
        public static float ViewDistance(ICoreClientAPI capi)
        {
            try { int v = capi.Settings.Int["viewDistance"]; return v > 0 ? v : 128f; }
            catch (Exception) { return 128f; }
        }

        public int BlockDecalCount => blocks.Count;
        public int AttachedCount => attached.Count;

        public static bool IsFluid(DecalKind k) => k == DecalKind.Splat || k == DecalKind.Drip || k == DecalKind.Smear || k == DecalKind.Pool;

        /// <summary>ColorUtil.ToRgba(a, r, g, b) -> 0..1 floats; 0 means "untinted" (white, opaque).</summary>
        public static void UnpackTint(int c, out float r, out float g, out float b, out float a)
        {
            if (c == 0) { r = g = b = a = 1f; return; }
            a = ((c >> 24) & 255) / 255f;
            r = ((c >> 16) & 255) / 255f;
            g = ((c >> 8) & 255) / 255f;
            b = (c & 255) / 255f;
        }

        /// <summary>Can a decal of this kind stick to this block (materials.json "blocks" + hard rules).</summary>
        private bool Accepts(Block b, DecalKind kind)
        {
            if (b == null || b.Id == 0 || b.IsLiquid()) return false;
            EnumBlockMaterial m = b.BlockMaterial;
            if (m == EnumBlockMaterial.Water || m == EnumBlockMaterial.Leaves || m == EnumBlockMaterial.Plant || m == EnumBlockMaterial.Lava || m == EnumBlockMaterial.Fire || m == EnumBlockMaterial.Meta || m == EnumBlockMaterial.Air) return false;
            GoreBlockSurface s = GoreMaterialTable.Current.Surface(m);
            if (IsFluid(kind) && s != null && !s.AcceptsSplats) return false;
            return true;
        }

        public bool AddBlockDecal(in BlockDecalSpec spec)
        {
            try { return Add(spec); }
            catch (Exception e)
            {
                SafeRun.Warn(capi.Logger, GoreIds.CtxClientDecals, "Decal add failed", e);
                return false;
            }
        }

        /// <summary>Dev trace (only with MA_AUTOSHOT set): logs the first refusals / adds so harness runs show why a decal is missing.</summary>
        internal static readonly bool Trace = !string.IsNullOrEmpty(Environment.GetEnvironmentVariable("MA_AUTOSHOT"));
        private int traced;

        private bool Refuse(in BlockDecalSpec spec, string why)
        {
            if (Trace && traced++ < 60) capi.Logger.Notification("[ModernArsenal] decal refused ({0}): {1} {2} at {3} {4}", why, spec.Kind, spec.Set, spec.Pos, spec.Face?.Code);
            return false;
        }

        private bool Add(in BlockDecalSpec spec)
        {
            bool ok = AddInner(spec, out string why);
            if (!ok) return Refuse(spec, why);
            if (Trace && traced++ < 60) capi.Logger.Notification("[ModernArsenal] decal added: {0} {1} at {2} {3}, size {4:0.00}, {5} decals / {6} pieces", spec.Kind, spec.Set, spec.Pos, spec.Face?.Code, spec.Size, blocks.Count, blocks.Pieces);
            return true;
        }

        private bool AddInner(in BlockDecalSpec spec, out string why)
        {
            why = "args";
            if (spec.Pos == null || spec.Face == null || spec.Point == null || spec.Set == null) return false;
            why = "shader"; if (!renderer.ShaderOk || capi.World?.Player?.Entity == null) return false;
            bool fluid = IsFluid(spec.Kind);
            GoreLevel level = GoreSettings.EffectiveLevel;
            why = "settings"; if (fluid && level == GoreLevel.Off) return false;
            if (!fluid && !GoreSettings.BulletHoles) return false;
            if (GoreSettings.MaxDecals <= 0) return false;

            // distance gate: nobody sees it, do not spend a cap slot on it
            Vec3d cam = capi.World.Player.Entity.CameraPos;
            float lod = GoreSettings.LodDistance;
            if (!fluid) lod = GoreSettings.HoleDistance(ViewDistance(capi));   // v052-world: bullet holes reach the loaded terrain, not just the gore LOD distance
            why = "distance"; if (cam.SquareDistanceTo(spec.Point) > lod * lod) return false;

            int vc = atlas.VariantCount(spec.Set);
            why = "unknown set"; if (vc <= 0) return false;
            int variant = spec.Variant >= 0 ? spec.Variant : new GoreRng(spec.Seed).Next(vc);
            if (!atlas.TryGet(spec.Set, variant, out DecalCell cell)) return false;

            BlockDecal d = blocks.Rent();
            why = "no exposed face"; if (!clipper.Build(spec, d, cell, accepts) && !BuildSnapped(spec, d, cell)) { blocks.Return(d); return false; }

            float now = renderer.Clock();
            float life = spec.Lifetime > 0 ? spec.Lifetime : DefaultLife(spec.Kind);
            if (fluid && level == GoreLevel.Reduced) life *= 0.5f;
            d.Kind = spec.Kind;
            d.Fluid = fluid;
            d.Birth = now + Math.Max(0f, spec.Delay);
            d.Life = life;
            UnpackTint(spec.Color, out d.Tr, out d.Tg, out d.Tb, out d.Ta);
            if (fluid && level == GoreLevel.Reduced) { d.Tr *= 0.7f; d.Tg *= 0.7f; d.Tb *= 0.7f; }
            if (spec.GrowSeconds > 0) { d.Grow = spec.GrowSeconds; d.StartScale = 0.3f; }
            else if (spec.Kind == DecalKind.Splat || spec.Kind == DecalKind.Drip) { d.Grow = 0.06f; d.StartScale = 0.6f; }   // landing spread
            else { d.Grow = 0f; d.StartScale = 1f; }
            d.Dry = fluid ? GameMath.Clamp(life * (spec.Kind == DecalKind.Pool ? 0.7f : 0.45f), 6f, 60f) : 0f;
            why = "cap"; return blocks.Commit(d);
        }

        private readonly BlockPos snapPos = new BlockPos(0);

        /// <summary>
        /// Tolerance for predicted landing points (droplet raycasts step coarsely): when the requested face is covered, try the
        /// exposed full-block faces whose plane lies within 0.3 blocks of the point (nearest first).
        /// </summary>
        private bool BuildSnapped(in BlockDecalSpec spec, BlockDecal d, DecalCell cell)
        {
            Vec3d p = spec.Point;
            for (int pass = 0; pass < 2; pass++)
                for (int k = 0; k < 3; k++)
                {
                    double c = k == 0 ? p.X : k == 1 ? p.Y : p.Z;
                    double plane = Math.Round(c), dist = Math.Abs(c - plane);
                    if (dist > 0.3 || (pass == 0) != (dist < 0.06)) continue;
                    for (int side = 0; side < 2; side++)
                    {
                        // side 0: the block below the plane with its +k face, side 1: the block above with its -k face
                        int bx = (int)Math.Floor(p.X), by = (int)Math.Floor(p.Y), bz = (int)Math.Floor(p.Z);
                        int b = (int)plane - (side == 0 ? 1 : 0);
                        if (k == 0) bx = b; else if (k == 1) by = b; else bz = b;
                        BlockFacing f = k == 0 ? (side == 0 ? BlockFacing.EAST : BlockFacing.WEST) : k == 1 ? (side == 0 ? BlockFacing.UP : BlockFacing.DOWN) : (side == 0 ? BlockFacing.SOUTH : BlockFacing.NORTH);
                        snapPos.dimension = spec.Pos.dimension;
                        snapPos.Set(bx, by - snapPos.dimension * BlockPos.DimensionBoundary, bz);
                        if (snapPos.Equals(spec.Pos) && f == spec.Face) continue;
                        BlockDecalSpec s2 = spec;
                        s2.Pos = snapPos;
                        s2.Face = f;
                        if (clipper.Build(s2, d, cell, accepts)) return true;
                    }
                }
            return false;
        }

        public static float DefaultLife(DecalKind kind)
        {
            float l = GoreSettings.DecalLifetime;
            if (kind == DecalKind.BulletHole || kind == DecalKind.Chip) return l * 2f;
            if (kind == DecalKind.Scorch) return l * 3f;
            return l;
        }

        public int AddAttached(IDecalAnchor anchor, in AttachedDecalSpec spec)
        {
            try
            {
                if (anchor == null || spec.Set == null || !renderer.ShaderOk) return 0;
                int vc = atlas.VariantCount(spec.Set);
                if (vc <= 0) return 0;
                if (!atlas.TryGet(spec.Set, Math.Max(0, spec.Variant), out DecalCell cell)) return 0;
                bool fluid = !(spec.Set.StartsWith("hole-", StringComparison.Ordinal) || spec.Set.StartsWith("lead-", StringComparison.Ordinal) || spec.Set == "scorch");
                float now = renderer.Clock();
                const float dryRef = 40f;
                float dry = fluid ? dryRef : 0f;
                float birth = fluid ? now - GameMath.Clamp(spec.Age, 0f, 1f) * dryRef : now;
                float life = spec.Lifetime > 0 ? spec.Lifetime : 0f;
                if (life > 0 && fluid) life += now - birth;   // the shader measures life from birth
                return attached.Add(anchor, cell, spec.Color, birth, life, dry);
            }
            catch (Exception e)
            {
                SafeRun.Warn(capi.Logger, GoreIds.CtxClientDecals, "Attached decal add failed", e);
                return 0;
            }
        }

        public void RemoveAttached(int handle)
        {
            try { attached.Remove(handle); } catch (Exception) { }
        }

        public void OnBulletImpact(Vec3d hitWorld, Vec3d dir, BlockPos pos, BlockFacing face, CaliberClass caliber)
        {
            try { Impacts.BulletImpact(hitWorld, dir, pos, face, caliber); }
            catch (Exception e) { SafeRun.Warn(capi.Logger, GoreIds.CtxClientDecals, "Bullet impact FX failed", e); }
        }

        public void OnExplosion(Vec3d center, float radius, int seed)
        {
            try { Impacts.Explosion(center, radius, seed); }
            catch (Exception e) { SafeRun.Warn(capi.Logger, GoreIds.CtxClientDecals, "Explosion scorch failed", e); }
        }

        public void RemoveAt(BlockPos pos)
        {
            try { if (pos != null) blocks.RemoveAt(pos.X, pos.InternalY, pos.Z); } catch (Exception) { }
        }

        /// <summary>Dev clear (.madecals clear, .magore clear): drops every decal, then W3 re-adds the wound marks of the live bodies.</summary>
        public void ClearAll()
        {
            ClearStores();
            // review-2026-12: wound anchors used to stay gone until the entity's wound blob changed
            try { Body.BodyClient.Instance?.RefreshAll(); }
            catch (Exception e) { SafeRun.Warn(capi.Logger, GoreIds.CtxClientDecals, "Re-adding wound decals failed", e); }
        }

        /// <summary>Drops every block and attached decal (world leave: nothing is re-added).</summary>
        internal void ClearStores()
        {
            try { blocks.Clear(); attached.Clear(); } catch (Exception) { }
        }
    }
}
