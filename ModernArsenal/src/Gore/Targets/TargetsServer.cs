using System;
using System.Collections.Generic;
using Vintagestory.API.Common;
using Vintagestory.API.Config;
using Vintagestory.API.MathTools;
using ModernArsenal.Gore.Shared;

namespace ModernArsenal.Gore.Targets
{
    /// <summary>
    /// W4: routes block hits and explosions to the reactive target block entities (steel plate, gel, melon). Called by W1's
    /// GoreServer (already guarded), but still never throws: a target must never break a shot.
    /// </summary>
    public sealed class TargetsServer : IGoreTargetsServer
    {
        /// <summary>
        /// review-2026-12: the pellets of this shot are grouped per block (<see cref="TargetUtil.GroupByBlock"/>) and each reactive block
        /// entity gets its group in one call: a 9-pellet buckshot load on a plate is one swing, one spark burst, one ding (it was nine
        /// packets). The grouping lives only for this call, so separate shots are never merged.
        /// </summary>
        public void OnShot(GoreShotContext shot, CaliberProfile profile)
        {
            if (shot?.Sapi == null || shot.Blocks.Count == 0) return;
            List<List<GoreBlockHit>> groups;
            try { groups = TargetUtil.GroupByBlock(shot.Blocks); }
            catch (Exception e) { ModernArsenal.Shared.SafeRun.Warn(shot.Sapi.Logger, "gore.targets.hit", "Target hit failed", e); return; }
            foreach (List<GoreBlockHit> group in groups)
            {
                try
                {
                    // (a target that burst on an earlier group of this shot is gone: GetBlockEntity returns null)
                    if (!(shot.Sapi.World.BlockAccessor.GetBlockEntity(group[0].Pos) is IShotReactive be)) continue;
                    be.OnShotHits(shot, group, profile ?? CaliberProfileTable.Neutral);
                }
                catch (Exception e) { ModernArsenal.Shared.SafeRun.Warn(shot.Sapi.Logger, "gore.targets.hit", "Target hit failed", e); }
            }
        }

        /// <summary>
        /// review-2026-12: walks the block entities of the (at most 2x2x2) chunks the blast sphere overlaps instead of probing
        /// every block of a (2r+1)^3 cube (up to 15,625 lookups per rocket). Centre.Y is InternalY (dimension included), so the
        /// chunk Y and the distance use InternalY too. The targets react after the walk: a bursting target removes its block
        /// entity from the chunk's dictionary.
        /// </summary>
        public void OnExplosion(GoreExplosionContext blast)
        {
            try
            {
                if (blast?.Sapi == null || blast.Center == null) return;
                float radius = Math.Min(Math.Max(blast.InjureRadius, 2f), 12f);
                var ba = blast.Sapi.World.BlockAccessor;
                double bx = blast.Center.X, by = blast.Center.Y, bz = blast.Center.Z;
                const int cs = GlobalConstants.ChunkSize;
                int x0 = (int)Math.Floor((bx - radius) / cs), x1 = (int)Math.Floor((bx + radius) / cs);
                int y0 = (int)Math.Floor((by - radius) / cs), y1 = (int)Math.Floor((by + radius) / cs);
                int z0 = (int)Math.Floor((bz - radius) / cs), z1 = (int)Math.Floor((bz + radius) / cs);
                List<(IExplosionReactive be, float strength)> reactive = null;   // (rare: allocated only when a target is in range)
                for (int cx = Math.Max(0, x0); cx <= x1; cx++)
                    for (int cy = Math.Max(0, y0); cy <= y1; cy++)
                        for (int cz = Math.Max(0, z0); cz <= z1; cz++)
                        {
                            Dictionary<BlockPos, BlockEntity> bes = ba.GetChunk(cx, cy, cz)?.BlockEntities;
                            if (bes == null || bes.Count == 0) continue;
                            foreach (BlockEntity be in bes.Values)
                            {
                                if (!(be is IExplosionReactive er) || be.Pos == null) continue;
                                double dx = be.Pos.X + 0.5 - bx, dy = be.Pos.InternalY + 0.5 - by, dz = be.Pos.Z + 0.5 - bz;
                                float strength = 1f - (float)(Math.Sqrt(dx * dx + dy * dy + dz * dz) / radius);
                                if (strength > 0f) (reactive ??= new List<(IExplosionReactive, float)>()).Add((er, strength));
                            }
                        }
                if (reactive == null) return;
                foreach (var (be, strength) in reactive)
                {
                    try { be.OnExplosionNear(blast, strength); }
                    catch (Exception e) { ModernArsenal.Shared.SafeRun.Warn(blast.Sapi.Logger, "gore.targets.explosion", "Target explosion failed", e); }
                }
            }
            catch (Exception e) { ModernArsenal.Shared.SafeRun.Warn(blast?.Sapi?.Logger, "gore.targets.explosion", "Target explosion failed", e); }
        }
    }
}
