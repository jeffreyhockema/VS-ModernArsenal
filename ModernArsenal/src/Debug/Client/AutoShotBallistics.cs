using System;
using Vintagestory.API.Common;
using Vintagestory.API.MathTools;
using Vintagestory.API.Server;
using ModernArsenal.Firearms.Ballistics;
using ModernArsenal.Firearms.Client;

namespace ModernArsenal.Debug.Client
{
    /// <summary>
    /// DEV ONLY (AutoShot harness): ballistics test scenes.
    /// <list type="bullet">
    /// <item><c>/mashot range &lt;dist&gt; [lift=40]</c>: a floating firing point <c>lift</c> blocks above the spawn (clear of terrain and
    /// trees) and a 9 x 9 chalk target wall <c>dist</c> blocks north with a granite aim marker at eye height; teleports the player
    /// onto the firing point (facing north).</item>
    /// <item><c>/mashot rangeview &lt;dist&gt; [lift=40] [back=4]</c>: stand <c>back</c> blocks in front of that wall to look at the hits.</item>
    /// <item><c>/mashot zero &lt;m&gt;</c>: sets the zero of the held gun (any value, harness only).</item>
    /// <item><c>/mashot trail on|off</c>: clients draw the whole simulated path of every bullet (persisting 2.5 s).</item>
    /// </list>
    /// </summary>
    internal static class AutoShotBallistics
    {
        public const int RangeOffsetX = 120;
        private static int baseY = -1;

        public static TextCommandResult Handle(ICoreServerAPI sapi, IServerPlayer plr, string[] w)
        {
            switch (w[0])
            {
                case "range": return Range(sapi, plr, Num(w, 1, 300), Num(w, 2, 40), false, 0);
                case "rangeview": return Range(sapi, plr, Num(w, 1, 300), Num(w, 2, 40), true, Num(w, 3, 4));
                case "zero":
                {
                    ItemSlot s = plr.InventoryManager.ActiveHotbarSlot;
                    if (s?.Itemstack == null) return TextCommandResult.Error("no gun in hand");
                    s.Itemstack.Attributes.SetInt(Zeroing.StackAttr, Num(w, 1, 100));
                    s.MarkDirty();
                    return TextCommandResult.Success("zero " + Num(w, 1, 100));
                }
                case "trail":
                    ClientBallistics.DebugTrail = w.Length < 2 || w[1] != "off";
                    return TextCommandResult.Success("trail " + (ClientBallistics.DebugTrail ? "on" : "off"));
            }
            return TextCommandResult.Error("unknown ballistics harness command");
        }

        private static int Num(string[] w, int i, int def) => w.Length > i && int.TryParse(w[i], out int v) ? v : def;

        private static TextCommandResult Range(ICoreServerAPI sapi, IServerPlayer plr, int dist, int lift, bool view, int back)
        {
            BlockPos sp = sapi.World.DefaultSpawnPosition.AsBlockPos;
            int x = sp.X + RangeOffsetX, z = sp.Z;
            if (baseY < 0) baseY = sapi.World.BlockAccessor.GetRainMapHeightAt(x, z) + 1;   // once: later calls would see our own platforms
            int y = baseY + lift;
            IBlockAccessor ba = sapi.World.BlockAccessor;
            Block chalk = sapi.World.GetBlock(new AssetLocation("game:rock-chalk")) ?? sapi.World.GetBlock(new AssetLocation("game:rock-granite"));
            Block granite = sapi.World.GetBlock(new AssetLocation("game:rock-granite"));
            var pos = new BlockPos(0, 0, 0, 0);
            void Set(Block b, int bx, int by, int bz) { if (b == null) return; pos.Set(bx, by, bz); ba.SetBlock(b.Id, pos); }
            int wz = z - dist;
            // firing platform
            for (int dx = -2; dx <= 2; dx++) for (int dz = -2; dz <= 2; dz++) Set(granite, x + dx, y - 1, z + dz);
            // viewing platform in front of the wall
            for (int dx = -2; dx <= 2; dx++) for (int dz = 1; dz <= 6; dz++) Set(granite, x + dx, y - 1, wz + dz);
            // the wall: 9 x 9, centred on the eye height (y + 1.6), 1 block thick; the aim marker at its centre
            int cy = y + 1;
            for (int dx = -4; dx <= 4; dx++) for (int dy = -4; dy <= 4; dy++) Set(chalk, x + dx, cy + dy, wz);
            Set(granite, x, cy, wz);
            ba.Commit();
            plr.Entity.Pos.Yaw = (float)Math.PI;   // north
            if (view) plr.Entity.TeleportToDouble(x + 0.5, y, wz + 0.5 + back);
            else plr.Entity.TeleportToDouble(x + 0.5, y, z + 0.5);
            bool loaded = ba.GetChunkAtBlockPos(new BlockPos(x, cy, wz, 0)) != null;
            return TextCommandResult.Success("range " + dist + " m at " + x + "," + y + "," + z + " (wall z " + wz + (loaded ? "" : ", chunk NOT loaded") + ")");
        }
    }
}
