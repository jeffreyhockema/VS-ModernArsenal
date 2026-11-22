using System;
using Vintagestory.API.Common;
using Vintagestory.API.Common.Entities;
using Vintagestory.API.MathTools;
using Vintagestory.API.Server;
using ModernArsenal.Config;
using ModernArsenal.Gore.Body;

namespace ModernArsenal.Firearms.Ballistics
{
    /// <summary>
    /// v0.5 <c>/arsenal hittest [grid=12] [look|self]</c> (controlserver): the box-vs-model comparison on the looked-at creature (or
    /// the caller) in its live server pose: per direction box hits, model hits, box hits rejected, model hits outside the box and
    /// headshots by box rule vs by part, plus the narrow-phase cost. Also logged. Nothing is changed.
    /// </summary>
    internal static class HitTestCommand
    {
        public static TextCommandResult Run(ICoreServerAPI sapi, TextCommandCallingArgs args)
        {
            try
            {
                IServerPlayer plr = args.Caller.Player as IServerPlayer;
                if (plr?.Entity == null) return TextCommandResult.Error("no player");
                int n = GameMath.Clamp(args.Parsers[0].IsMissing ? 12 : (int)args[0], 4, 40);
                bool self = !args.Parsers[1].IsMissing && (args[1] as string) == "self";
                Entity e = self ? plr.Entity : LookedAt(sapi, plr);
                if (e == null) return TextCommandResult.Error("look at a creature (within 24 blocks)");
                return TextCommandResult.Success(Report(e, n));
            }
            catch (Exception ex)
            {
                return TextCommandResult.Error("hittest failed: " + ex.Message);
            }
        }

        internal static string Report(Entity e, int n)
        {
            ArsenalConfig cfg = ArsenalConfig.Current;
            Cuboidf sb = e.SelectionBox;
            if (sb == null) return e.Code + ": no selection box";
            if (!EntityHitTest.TryPrepared(e, out BodyShapeInfo info, out ElementRaycast ray, out bool[] skip, out string pose, out string why))
                return e.Code + ": no usable shape (" + why + "), bullets use the selection box";
            float yaw = e is EntityPlayer ep ? ep.BodyYaw : e.Pos.Yaw;
            double eye = e.LocalEyePos?.Y ?? (e.Properties?.EyeHeight ?? 0);
            var grid = new HitGridDiagnostic();
            var st = grid.Run(info, ray, skip, sb.X1, sb.Y1, sb.Z1, sb.X2, sb.Y2, sb.Z2, eye, yaw, n, cfg.HitForgiveness);
            EntityHitTest.ShapeData sd = EntityHitTest.DataFor(info);
            string label = string.Format("hittest {0} #{1}: {2} elements ({3} solid), pose {4}, headshot zone: {5}, box {6:0.00}x{7:0.00}x{8:0.00}, forgiveness {9:0.00}, precise hits {10}, grid {11}",
                e.Code, e.EntityId, info.Count, sd.SolidCount, pose, sd.HeadSource, sb.XSize, sb.YSize, sb.ZSize, cfg.HitForgiveness, cfg.PreciseHits ? "on" : "OFF", n);
            string res = HitGridDiagnostic.Format(label, st, true, grid.MicrosPerTest) + "\n  live: " + EntityHitTest.Stats();
            e.Api?.Logger?.Notification("[ModernArsenal] " + res);
            return res;
        }

        private static Entity LookedAt(ICoreServerAPI sapi, IServerPlayer plr)
        {
            Entity sel = plr.CurrentEntitySelection?.Entity;
            if (sel != null) return sel;
            EntityPlayer pe = plr.Entity;
            Vec3d eye = new Vec3d(pe.Pos.X, pe.Pos.InternalY, pe.Pos.Z).Add(pe.LocalEyePos);
            Vec3d dir = Vec3d.Zero.AheadCopy(1.0, pe.Pos.Pitch, pe.Pos.Yaw);
            Entity best = null;
            double bestD = 2.0;
            foreach (Entity x in sapi.World.GetEntitiesAround(eye, 24, 24, x => x.EntityId != pe.EntityId && ShotTracer.IsShootable(x, pe.EntityId) || (x.EntityId != pe.EntityId && x is EntityAgent && !x.Alive)))
            {
                Cuboidf b = x.SelectionBox;
                double cx = x.Pos.X - eye.X, cy = x.Pos.InternalY + (b != null ? (b.Y1 + b.Y2) * 0.5 : 0.5) - eye.Y, cz = x.Pos.Z - eye.Z;
                double t = cx * dir.X + cy * dir.Y + cz * dir.Z;
                if (t < 0 || t > 24) continue;
                double px = cx - dir.X * t, py = cy - dir.Y * t, pz = cz - dir.Z * t;
                double d = Math.Sqrt(px * px + py * py + pz * pz);
                if (d < bestD) { bestD = d; best = x; }
            }
            return best;
        }
    }
}
