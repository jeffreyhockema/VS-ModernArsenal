using System;
using Vintagestory.API.Client;
using Vintagestory.API.Common;
using Vintagestory.API.Server;
using ModernArsenal.Gore.Shared;
using ModernArsenal.Shared;

namespace ModernArsenal.Gore.Targets
{
    /// <summary>
    /// W4 OWNED. Targets: steel plate, gel and melon blocks, dummy reset (IGoreTargetsServer, TargetFxPacket).
    /// Contract: docs/GORE_ARCHITECTURE.md. Registers the block / block entity classes (both sides), the server service slot and the
    /// client packet handler.
    /// </summary>
    public sealed class GoreTargetsModule : IArsenalModule
    {
        private ICoreClientAPI capi;
        private TargetsServer server;

        public void Start(ICoreAPI api)
        {
            api.RegisterBlockClass("MABlockSteelTarget", typeof(MABlockSteelTarget));
            api.RegisterBlockClass("MABlockFruitTarget", typeof(MABlockFruitTarget));
            api.RegisterBlockEntityClass("MABESteelTarget", typeof(MABESteelTarget));
            api.RegisterBlockEntityClass("MABEFruitTarget", typeof(MABEFruitTarget));
        }

        public void StartServerSide(ICoreServerAPI sapi)
        {
            server = new TargetsServer();
            GoreServerServices.Targets = server;
        }

        public void StartClientSide(ICoreClientAPI api)
        {
            capi = api;
            api.Network.GetChannel(GoreIds.Channel).SetMessageHandler<TargetFxPacket>(OnFx);
        }

        private void OnFx(TargetFxPacket p)
        {
            if (capi == null || p == null) return;
            SafeRun.Guard(capi.Logger, GoreIds.CtxClientTargets, () =>
            {
                if (p.Kind == TargetKind.GelBurst || p.Kind == TargetKind.MelonBurst) { TargetFx.Burst(capi, p); return; }
                if (capi.World.BlockAccessor.GetBlockEntity(new Vintagestory.API.MathTools.BlockPos(p.X, p.Y, p.Z, p.Dim)) is ITargetFxReceiver rx) rx.OnTargetFx(p);
            });
        }

        public void Dispose()
        {
            if (GoreServerServices.Targets == server) GoreServerServices.Targets = null;
            server = null;
            capi = null;
        }
    }
}
