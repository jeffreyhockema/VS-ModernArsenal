using System;
using Vintagestory.API.Common;
using Vintagestory.API.MathTools;
using Vintagestory.API.Server;
using ModernArsenal.Explosives;
using ModernArsenal.Firearms.Net;
using ModernArsenal.Shared;

namespace ModernArsenal.Debug.Client
{
    /// <summary>
    /// DEV ONLY (AutoShot harness, v052-underfire): stages what a second player or an NPC would do to the local player, which singleplayer cannot
    /// produce (the shooter's own shots never suppress). All three go through the real client path from the packet on.
    /// <c>/mashot suppress pass [missM=0.8] [gun=m4a1] [load=ammo-556] [dist=40]</c>: a scripted shooter dist metres ahead fires a bullet that passes
    /// missM metres to the side of the head (a ShotFxPacket, exactly what the server sends the observers of a real shot).
    /// <c>/mashot suppress hit [dist=2.5] [gun=m4a1] [load=ammo-556]</c>: a scripted shooter 28 m behind the player fires past the head (about 1.3 m away) at
    /// the front face of the wall dist metres ahead (place the wall first, 1.2 m to the side of the look line): a close impact.
    /// <c>/mashot suppress blast [injureRadius=3] [dx=0] [dy=0] [dz=0]</c>: an explosion with no shooter (like an NPC's) at an offset from the player.
    /// </summary>
    internal static class AutoShotUnderFire
    {
        private const long FakeShooterId = 7770001L;
        private static int shotSeq = 9000;

        private static float F(string[] w, int i, float def) => i < w.Length && float.TryParse(w[i], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float v) ? v : def;

        public static TextCommandResult Handle(ICoreServerAPI sapi, IServerPlayer plr, string[] w)
        {
            if (w.Length < 2) return TextCommandResult.Error("usage: /mashot suppress pass|hit|blast ...");
            var ent = plr.Entity;
            double yaw = ent.Pos.Yaw, fx = Math.Sin(yaw), fz = Math.Cos(yaw);   // forward (as /mashot place), lateral = (-fz, fx)
            var eye = new Vec3d(ent.Pos.X, ent.Pos.InternalY + ent.LocalEyePos.Y, ent.Pos.Z);
            switch (w[1])
            {
                case "blast":
                    {
                        float inj = F(w, 2, 3f);
                        var at = new Vec3d(ent.Pos.X + F(w, 3, 0f), ent.Pos.Y + F(w, 4, 0f), ent.Pos.Z + F(w, 5, 0f));
                        Explosion.Do(sapi.World, at, inj, 0f, 0f, null);
                        return TextCommandResult.Success("blast (no shooter) at " + at + " injure " + inj);
                    }
                case "pass":
                    {
                        float miss = F(w, 2, 0.8f);
                        double dist = F(w, 5, 40f);
                        var origin = new Vec3d(eye.X + fx * dist, eye.Y, eye.Z + fz * dist);
                        var target = new Vec3d(eye.X - fz * miss, eye.Y, eye.Z + fx * miss);
                        return Fire(sapi, plr, w.Length > 3 ? w[3] : "m4a1", w.Length > 4 ? w[4] : "ammo-556", origin, target, "pass " + miss + " m");
                    }
                case "hit":
                    {
                        double d = F(w, 2, 2.5f);
                        var target = new Vec3d(eye.X + fx * d - fz * 1.2, eye.Y, eye.Z + fz * d + fx * 1.2);   // 1.2 m beside the head line, on the wall
                        var origin = new Vec3d(target.X - fx * 28 - fz * 1.0, target.Y, target.Z - fz * 28 + fx * 1.0);   // 28 m behind, so the bullet goes by the player and strikes the near face
                        return Fire(sapi, plr, w.Length > 3 ? w[3] : "m4a1", w.Length > 4 ? w[4] : "ammo-556", origin, target, "hit at " + d + " m");
                    }
            }
            return TextCommandResult.Error("usage: /mashot suppress pass|hit|blast ...");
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
