using System;
using Vintagestory.API.Common;
using Vintagestory.API.MathTools;
using Vintagestory.API.Server;
using ModernArsenal.Firearms.Net;
using ModernArsenal.Shared;

namespace ModernArsenal.Debug.Client
{
    /// <summary>
    /// DEV ONLY (AutoShot harness, v052-underfire): stages another player's bullet striking a block close to the local player, which singleplayer
    /// cannot produce. It goes through the real client path from the packet on (a ShotFxPacket, exactly what the server sends the observers of a real shot).
    /// <c>/mashot underfire hit [dist=2.5] [gun=m4a1] [load=ammo-556]</c>: a scripted shooter 28 m behind the player fires past the head (about 1.3 m away) at
    /// the front face of the wall dist metres ahead (place the wall first, 1.2 m to the side of the look line): a close impact.
    /// (v052-trim, 2026-12-03: the suppression stagings "pass" and "blast" went with the suppression effect.)
    /// </summary>
    internal static class AutoShotUnderFire
    {
        private const long FakeShooterId = 7770001L;
        private static int shotSeq = 9000;

        private static float F(string[] w, int i, float def) => i < w.Length && float.TryParse(w[i], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float v) ? v : def;

        public static TextCommandResult Handle(ICoreServerAPI sapi, IServerPlayer plr, string[] w)
        {
            if (w.Length < 2) return TextCommandResult.Error("usage: /mashot underfire hit ...");
            var ent = plr.Entity;
            double yaw = ent.Pos.Yaw, fx = Math.Sin(yaw), fz = Math.Cos(yaw);   // forward (as /mashot place), lateral = (-fz, fx)
            var eye = new Vec3d(ent.Pos.X, ent.Pos.InternalY + ent.LocalEyePos.Y, ent.Pos.Z);
            switch (w[1])
            {
                case "hit":
                    {
                        double d = F(w, 2, 2.5f);
                        var target = new Vec3d(eye.X + fx * d - fz * 1.2, eye.Y, eye.Z + fz * d + fx * 1.2);   // 1.2 m beside the head line, on the wall
                        var origin = new Vec3d(target.X - fx * 28 - fz * 1.0, target.Y, target.Z - fz * 28 + fx * 1.0);   // 28 m behind, so the bullet goes by the player and strikes the near face
                        return Fire(sapi, plr, w.Length > 3 ? w[3] : "m4a1", w.Length > 4 ? w[4] : "ammo-556", origin, target, "hit at " + d + " m");
                    }
            }
            return TextCommandResult.Error("usage: /mashot underfire hit ...");
        }

        private static TextCommandResult Fire(ICoreServerAPI sapi, IServerPlayer plr, string gun, string load, Vec3d origin, Vec3d target, string what)
        {
            Item item = sapi.World.GetItem(new AssetLocation(ArsenalIds.ModId, ArsenalIds.GunCodePrefix + gun));
            if (item == null) return TextCommandResult.Error("unknown gun " + gun);
            double dx = target.X - origin.X, dy = target.Y - origin.Y, dz = target.Z - origin.Z, l = Math.Sqrt(dx * dx + dy * dy + dz * dz);
            var pkt = new ShotFxPacket
            {
                ShooterId = FakeShooterId,
                ItemId = item.Id,
                OriginX = origin.X, OriginY = origin.Y, OriginZ = origin.Z,
                Ends = Array.Empty<float>(),
                HitTypes = Array.Empty<byte>(),
                Ballistic = true,
                ShotId = ++shotSeq,
                Dirs = new[] { (float)(dx / l), (float)(dy / l), (float)(dz / l) },
                V0 = 940f,
                Load = load,
                Seed = 12345 + shotSeq,
            };
            sapi.Network.GetChannel(ArsenalIds.ChannelFire).SendPacket(pkt, plr);
            return TextCommandResult.Success("scripted shooter " + gun + " " + load + " fired: " + what);
        }
    }
}
