using Vintagestory.API.Client;
using Vintagestory.API.Common;
using Vintagestory.API.Server;

namespace ModernArsenal.Gore.Targets
{
    /// <summary>
    /// W4 OWNED. Targets: steel plate, gel and melon blocks, dummy splinters + hole reset (IGoreTargetsServer, TargetFxPacket).
    /// Contract: docs/GORE_ARCHITECTURE.md. Register classes / channel handlers / renderers here and set your service slots
    /// (GoreServerServices / GoreClientServices); clear them again in Dispose. Never throw out of these methods (GoreModule
    /// guards them, but a throw disables your whole workstream for the session).
    /// </summary>
    public sealed class GoreTargetsModule : IArsenalModule
    {
        public void Start(ICoreAPI api) { }

        public void StartServerSide(ICoreServerAPI sapi) { }

        public void StartClientSide(ICoreClientAPI capi) { }

        public void Dispose() { }
    }
}
