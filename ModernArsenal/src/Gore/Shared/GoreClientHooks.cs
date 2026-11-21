using System;
using System.Collections.Generic;
using Vintagestory.API.Client;
using Vintagestory.API.Common;
using Vintagestory.API.Common.Entities;
using Vintagestory.API.MathTools;
using ModernArsenal.Shared;

namespace ModernArsenal.Gore.Shared
{
    // FROZEN CONTRACT: client-side service interfaces between the workstreams (docs/GORE_ARCHITECTURE.md §6.2). All calls happen
    // on the client main thread. Implementations must be allocation-free on the per-frame paths and must never throw out of the
    // interface (guard internally with SafeRun; the callers are render / packet code of other workstreams).

    /// <summary>A decal on a block face (splat, hole, scorch). Built by W1 (splats from sprays) and W2 (holes, scorch).</summary>
    public struct BlockDecalSpec
    {
        /// <summary>The block the decal sticks to and the face it lies on.</summary>
        public BlockPos Pos;
        public BlockFacing Face;
        /// <summary>Centre on the face plane, world coordinates (InternalY).</summary>
        public Vec3d Point;
        /// <summary>Diameter in blocks (clipped to the face and spread onto coplanar neighbours by W2).</summary>
        public float Size;
        public float RotDeg;
        public DecalKind Kind;
        /// <summary>Decal-atlas set ("splat-blood", "hole-stone", "scorch"); see DecalAtlasIndex.</summary>
        public string Set;
        /// <summary>Variant within the set; -1 = pick from Seed.</summary>
        public int Variant;
        public int Seed;
        /// <summary>Tint, ColorUtil.ToRgba(a, r, g, b) (white = texture colour). Alpha scales opacity.</summary>
        public int Color;
        /// <summary>Seconds; 0 = GoreSettings.DecalLifetime.</summary>
        public float Lifetime;
        /// <summary>Seconds before the decal appears (droplet time of flight).</summary>
        public float Delay;
        /// <summary>Smears: length / width ratio (1 = round) along <see cref="StretchDir"/> projected on the face.</summary>
        public float Stretch;
        public Vec3f StretchDir;
        /// <summary>Pools: the decal grows from 30 % to full size over this many seconds (0 = appears at full size).</summary>
        public float GrowSeconds;
    }

    /// <summary>A decal that moves with something (a wound on an animated limb). Placement comes from the anchor every frame.</summary>
    public struct AttachedDecalSpec
    {
        public string Set;
        public int Variant;
        public int Color;
        /// <summary>Seconds; 0 = lives until removed / the anchor dies.</summary>
        public float Lifetime;
        /// <summary>0..1: older wounds are darker / drier (W2 shades by it).</summary>
        public float Age;
    }

    /// <summary>W3 implements (one per wound). Supplies the per-frame placement of an attached decal.</summary>
    public interface IDecalAnchor
    {
        /// <summary>
        /// Writes the camera-relative model matrix (column-major, Mat4f layout) that maps the unit decal quad (XY in [-0.5, 0.5],
        /// facing +Z, size and rotation already applied) onto the body. Returns false to skip this frame (entity not rendered,
        /// pose missing, part severed, too far).
        /// </summary>
        bool TryGetMatrix(float[] outMat16);
        /// <summary>World position (InternalY) for distance culling and light sampling.</summary>
        Vec3d Position { get; }
        /// <summary>True once the anchor will never draw again (entity gone); W2 drops it.</summary>
        bool Dead { get; }
    }

    /// <summary>W2 implements: all decal rendering (blocks + attached), caps, fades, the decal shader.</summary>
    public interface IGoreDecals
    {
        /// <summary>Adds a block decal (oldest removed when over GoreSettings.MaxDecals). False when refused (no solid face, disabled).</summary>
        bool AddBlockDecal(in BlockDecalSpec spec);
        /// <summary>Adds an attached decal; returns a handle &gt; 0 (0 = refused).</summary>
        int AddAttached(IDecalAnchor anchor, in AttachedDecalSpec spec);
        void RemoveAttached(int handle);
        /// <summary>A bullet stopped on a block: hole decal + block-material particles (chips, splinters, dirt puffs, sparks).</summary>
        void OnBulletImpact(Vec3d hitWorld, Vec3d dir, BlockPos pos, BlockFacing face, CaliberClass caliber);
        /// <summary>Explosion scorch decals on the blocks around the centre.</summary>
        void OnExplosion(Vec3d center, float radius, int seed);
        /// <summary>Removes every decal touching this block (also called by W2 itself on BlockChanged).</summary>
        void RemoveAt(BlockPos pos);
        void ClearAll();
        int BlockDecalCount { get; }
        int AttachedCount { get; }
    }

    /// <summary>A fluid spray request (W1 implements the spray system; W3 / W4 call it for stumps, gibs, melon juice...).</summary>
    public struct SprayRequest
    {
        public Vec3d Origin;
        /// <summary>Main direction (normalized); the spray is a cone around it.</summary>
        public Vec3d Dir;
        public float ConeDeg;
        /// <summary>Material code (colours, mist, glint); null = use Color.</summary>
        public string Material;
        public int Color;
        /// <summary>Droplet count before the level / LOD scaling.</summary>
        public int Count;
        /// <summary>Blocks per second.</summary>
        public float Speed;
        public float Size;
        /// <summary>Predict landing points and stick splat decals there.</summary>
        public bool Splats;
        public int Seed;
    }

    /// <summary>W1 implements: sprays, mist, drips, trails, blood on the gun.</summary>
    public interface IGoreFxClient
    {
        /// <summary>The shooter's own prediction of an entity hit (FirearmClient, before the server confirms).</summary>
        void PredictEntityHit(Entity target, Vec3d hitWorld, Vec3d dir, CaliberClass caliber, bool head);
        void Spray(in SprayRequest request);
        /// <summary>Wipes the blood flecks on the first-person gun (reload, inspect, holster).</summary>
        void WipeGun();
    }

    /// <summary>W3 implements: body queries used by W1 (drips from wounds, fountains from stumps).</summary>
    public interface IGoreBodyClient
    {
        /// <summary>Writes the current world positions (InternalY) of the entity's visible wounds; returns how many were written.</summary>
        int GetWoundPoints(Entity e, Vec3d[] buffer);
        /// <summary>World position + outward direction of a severed part's stump this frame.</summary>
        bool TryGetStump(Entity e, string partCode, out Vec3d worldPos, out Vec3d dir);
        /// <summary>Adds the loaded entities that carry wounds within <paramref name="range"/> of <paramref name="near"/> (no allocation besides list growth).</summary>
        void CollectWounded(Vec3d near, float range, List<Entity> into);
    }

    /// <summary>CLIENT service slots (set in the workstream modules' StartClientSide, cleared in Dispose). Null = feature absent.</summary>
    public static class GoreClientServices
    {
        public static IGoreFxClient Fx;
        public static IGoreDecals Decals;
        public static IGoreBodyClient Body;
    }

    /// <summary>
    /// CLIENT entry points for the existing Firearms code (FirearmClient / FirearmEffects call these; W1 makes those edits).
    /// Each returns true when the gore system handled the event, false when the caller should run its legacy effect.
    /// </summary>
    public static class GoreClientHooks
    {
        public static bool PredictEntityHit(ICoreClientAPI capi, Entity target, Vec3d hitWorld, Vec3d dir, CaliberClass caliber, bool head)
        {
            IGoreFxClient fx = GoreClientServices.Fx;
            if (fx == null || GoreSettings.LegacyBlood) return false;
            try { fx.PredictEntityHit(target, hitWorld, dir, caliber, head); }
            catch (Exception e) { SafeRun.Warn(capi?.Logger, GoreIds.CtxClientFx, "Gore hit prediction failed", e); }
            return true;
        }

        public static bool BlockImpact(ICoreClientAPI capi, Vec3d hitWorld, Vec3d dir, BlockPos pos, BlockFacing face, CaliberClass caliber)
        {
            IGoreDecals d = GoreClientServices.Decals;
            if (d == null || pos == null || face == null) return false;
            try { d.OnBulletImpact(hitWorld, dir, pos, face, caliber); }
            catch (Exception e) { SafeRun.Warn(capi?.Logger, GoreIds.CtxClientDecals, "Gore block impact failed", e); }
            return true;
        }

        /// <summary>Observers: ShotFxPacket entity hits are drawn from GoreFxPacket instead (true = skip the legacy blood).</summary>
        public static bool HandlesObservedEntityHits => GoreClientServices.Fx != null && !GoreSettings.LegacyBlood;

        public static void WipeGun() { try { GoreClientServices.Fx?.WipeGun(); } catch (Exception) { } }
    }
}
