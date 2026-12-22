using System;
using System.Collections.Generic;
using Vintagestory.API.Client;
using Vintagestory.API.Common;
using Vintagestory.API.Common.Entities;
using Vintagestory.API.MathTools;
using Vintagestory.API.Server;
using ModernArsenal.Debug;
using ModernArsenal.Shared;

namespace ModernArsenal.Tripod
{
    /// <summary>
    /// v06-tripod: registers the M192 tripod (block, block entity, the "matripod" mountable instancer), the server watchdog and the
    /// events that end manning (death, disconnect), the client camera controller, and the tester command /matripod. Its own mod
    /// system (auto-discovered), so the shared module list in ModernArsenalSystem stays untouched.
    /// </summary>
    public class TripodModSystem : ModSystem
    {
        private ICoreServerAPI sapi;
        private ICoreClientAPI capi;
        private TripodClient client;
        private long watchId;
        private readonly List<MABETripod> scratch = new List<MABETripod>();

        public override void Start(ICoreAPI api)
        {
            api.RegisterBlockClass("MABlockTripod", typeof(MABlockTripod));
            api.RegisterBlockEntityClass("MABETripod", typeof(MABETripod));
            api.RegisterMountable(MABETripod.MountableClass, MABETripod.GetMountable);
        }

        public override void StartServerSide(ICoreServerAPI api)
        {
            sapi = api;
            api.Event.PlayerDeath += (p, src) => Release(p, "death");
            api.Event.PlayerDisconnect += p => Release(p, "disconnect");   // fires before the player is saved: the save holds no mount
            watchId = api.Event.RegisterGameTickListener(Watch, SafeRun.ErrorHandler(api.Logger, "server.tripod.watch"), 1000);
            try { RegisterCommand(api); }
            catch (Exception e) { api.Logger.Error("[ModernArsenal] Registering /matripod failed: {0}", e); }
        }

        public override void StartClientSide(ICoreClientAPI api)
        {
            capi = api;
            client = new TripodClient(api);
            api.Event.LeaveWorld += OnLeaveWorld;
        }

        public override void Dispose()
        {
            if (sapi != null && watchId != 0) sapi.Event.UnregisterGameTickListener(watchId);
            watchId = 0;
            client?.Dispose();
            client = null;
            if (capi != null) capi.Event.LeaveWorld -= OnLeaveWorld;
            // review-2026-12: each side clears only its own set (singleplayer runs both in one process, on two threads)
            if (sapi != null) MABETripod.ServerLive.Clear();
            if (capi != null) MABETripod.ClientLive.Clear();
            base.Dispose();
        }

        private static void OnLeaveWorld()
        {
            // review-2026-12: leaving the world does not unload the block entities, so free each renderer's GPU meshes here
            foreach (MABETripod t in MABETripod.ClientLive) t.DisposeRenderer();
            MABETripod.ClientLive.Clear();
        }

        private void Release(IServerPlayer p, string why)
        {
            try { TripodHooks.MannedTripod(p?.Entity)?.ReleaseOperator(); }
            catch (Exception e) { SafeRun.Warn(sapi.Logger, "server.tripod." + why, "Tripod release on " + why + " failed", e); }
        }

        private void Watch(float dt)
        {
            if (MABETripod.ServerLive.Count == 0) return;
            scratch.Clear();
            scratch.AddRange(MABETripod.ServerLive);   // Watch can remove from the set (release -> unmount)
            foreach (MABETripod be in scratch)
            {
                try { be.Watch(); }
                catch (Exception e) { SafeRun.Warn(sapi.Logger, "server.tripod.watch." + be.Pos, "Tripod watchdog failed at " + be.Pos, e); }
            }
        }

        // ================================================================== tester command

        /// <summary>
        /// /matripod emplaced|ground [man] : builds a test position 2 blocks ahead (emplaced: a stone parapet with the tripod on top,
        /// ground: the tripod on the floor), puts a loaded M249 on it and (with "man") mans it. /matripod leave. Privilege
        /// "gamemode" like /arsenal kit; used by the AutoShot shot list of this feature.
        /// </summary>
        private void RegisterCommand(ICoreServerAPI api)
        {
            api.ChatCommands.Create("matripod")
                .WithDescription("Modern Arsenal tripod test: /matripod emplaced|ground [man [attachment]] | leave")
                .RequiresPrivilege(Privilege.gamemode)
                .RequiresPlayer()
                .WithArgs(api.ChatCommands.Parsers.OptionalWord("mode"), api.ChatCommands.Parsers.OptionalWord("man"), api.ChatCommands.Parsers.OptionalWord("att"))
                .HandleWith(args =>
                {
                    try { return Command(args.Caller.Player as IServerPlayer, args[0] as string, args[1] as string, args[2] as string); }
                    catch (Exception e) { api.Logger.Warning("[ModernArsenal] /matripod failed: {0}", e); return TextCommandResult.Error(e.Message); }
                });
        }

        private TextCommandResult Command(IServerPlayer plr, string mode, string man, string att = null)
        {
            if (plr?.Entity == null) return TextCommandResult.Error("no player");
            mode = (mode ?? "emplaced").ToLowerInvariant();
            if (mode == "leave")
            {
                TripodHooks.MannedTripod(plr.Entity)?.ReleaseOperator();
                return TextCommandResult.Success("left the tripod");
            }
            if (mode != "emplaced" && mode != "ground") return TextCommandResult.Error("usage: /matripod emplaced|ground [man] | leave");

            IBlockAccessor ba = sapi.World.BlockAccessor;
            EntityPlayer e = plr.Entity;
            string side = TripodArc.FacingOfYaw(e.Pos.Yaw);
            BlockFacing f = BlockFacing.FromCode(side);
            BlockPos feet = e.Pos.AsBlockPos;
            Block stone = sapi.World.GetBlock(new AssetLocation("game", "rock-granite"));
            Block tripod = sapi.World.GetBlock(new AssetLocation(ArsenalIds.ModId, "tripod-m192-" + side));
            if (tripod == null || stone == null) return TextCommandResult.Error("missing blocks");

            // gunner column = feet + f, tripod column = feet + 2f
            BlockPos gunner = feet.AddCopy(f), tpos = feet.AddCopy(f, 2);
            for (int dy = 0; dy <= 2; dy++) { ba.SetBlock(0, gunner.UpCopy(dy)); ba.SetBlock(0, tpos.UpCopy(dy)); }
            ba.SetBlock(stone.BlockId, gunner.DownCopy());
            ba.SetBlock(stone.BlockId, tpos.DownCopy());
            if (mode == "emplaced")
            {
                ba.SetBlock(stone.BlockId, tpos);    // the parapet
                tpos = tpos.UpCopy();
            }
            ba.SetBlock(tripod.BlockId, tpos);
            if (ba.GetBlockEntity(tpos) == null) ba.SpawnBlockEntity(tripod.EntityClass, tpos);
            if (ba.GetBlockEntity(tpos) is not MABETripod be) return TextCommandResult.Error("no block entity");

            Item m249 = sapi.World.GetItem(new AssetLocation(ArsenalIds.ModId, ArsenalIds.GunCodePrefix + "m249"));
            if (m249 != null)
            {
                be.GunSlot.Itemstack = TestKit.LoadedGun(m249);
                // v052-gapfix: tester only: a fitted attachment (e.g. a laser) to check how the tripod gun draws it (the bench does not offer a laser for the M249)
                Item attItem = string.IsNullOrEmpty(att) || att == "-" ? null : sapi.World.GetItem(new AssetLocation(ArsenalIds.ModId, "attachment-" + att.ToLowerInvariant()));
                if (attItem != null) { AttachmentProps ap = AttachmentProps.FromStack(new ItemStack(attItem)); if (ap.Valid) AttachmentUtil.SetAttachment(be.GunSlot.Itemstack, ap.Slot, new ItemStack(attItem)); }
                be.GunSlot.MarkDirty();
                be.MarkDirty(true);
            }
            e.TeleportTo(gunner.ToVec3d().Add(0.5, 0.0, 0.5));
            if (man == "man")
            {
                // after the teleport has settled on the client
                sapi.Event.RegisterCallback(_ =>
                {
                    try { be.OnInteract(plr); }
                    catch (Exception ex) { SafeRun.Warn(sapi.Logger, "server.tripod.cmd", "/matripod man failed", ex); }
                }, 600);
            }
            return TextCommandResult.Success("tripod " + mode + " at " + tpos + " facing " + side);
        }
    }
}
