using Vintagestory.API.Client;
using Vintagestory.API.Common;
using Vintagestory.API.Server;

namespace ModernArsenal.Gore.Body
{
    /// <summary>
    /// W3 OWNED. Body damage: behaviour injection (magore), server wound placement, dismemberment, gibbing, gib entities + renderer, harvest adjustment (IGoreBodyServer, IGoreBodyClient, IDecalAnchor).
    /// Contract: docs/GORE_ARCHITECTURE.md. Register classes / channel handlers / renderers here and set your service slots
    /// (GoreServerServices / GoreClientServices); clear them again in Dispose. Never throw out of these methods (GoreModule
    /// guards them, but a throw disables your whole workstream for the session).
    /// </summary>
    public sealed class GoreBodyModule : IArsenalModule
    {
        public void Start(ICoreAPI api) { }

        public void StartServerSide(ICoreServerAPI sapi) { }

        public void StartClientSide(ICoreClientAPI capi) { }

        public void Dispose() { }
    }
}
