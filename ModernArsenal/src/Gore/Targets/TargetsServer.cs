using System;
using Vintagestory.API.Common;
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
        public bool OnBlockHit(GoreShotContext shot, GoreBlockHit hit, CaliberProfile profile)
        {
            try
            {
                if (shot?.Sapi == null || hit?.Pos == null) return false;
                if (!(shot.Sapi.World.BlockAccessor.GetBlockEntity(hit.Pos) is IShotReactive be)) return false;
                be.OnShotHit(shot, hit, profile ?? CaliberProfileTable.Neutral);
                return true;
            }
            catch (Exception e) { ModernArsenal.Shared.SafeRun.Warn(shot?.Sapi?.Logger, "gore.targets.hit", "Target hit failed", e); return false; }
        }

        public void OnExplosion(GoreExplosionContext blast)
        {
            try
            {
                if (blast?.Sapi == null || blast.Center == null) return;
                float radius = Math.Min(Math.Max(blast.InjureRadius, 2f), 12f);
                int r = (int)Math.Ceiling(radius);
                var ba = blast.Sapi.World.BlockAccessor;
                var pos = new BlockPos(blast.Dimension);
                int cx = (int)Math.Floor(blast.Center.X), cy = (int)Math.Floor(blast.Center.Y), cz = (int)Math.Floor(blast.Center.Z);
                for (int x = -r; x <= r; x++)
                    for (int y = -r; y <= r; y++)
                        for (int z = -r; z <= r; z++)
                        {
                            pos.Set(cx + x, cy + y, cz + z);
                            if (!(ba.GetBlockEntity(pos) is IExplosionReactive be)) continue;
                            double dx = pos.X + 0.5 - blast.Center.X, dy = pos.Y + 0.5 - blast.Center.Y, dz = pos.Z + 0.5 - blast.Center.Z;
                            float strength = 1f - (float)(Math.Sqrt(dx * dx + dy * dy + dz * dz) / radius);
                            if (strength > 0f) be.OnExplosionNear(blast, strength);
                        }
            }
            catch (Exception e) { ModernArsenal.Shared.SafeRun.Warn(blast?.Sapi?.Logger, "gore.targets.explosion", "Target explosion failed", e); }
        }
    }
}
