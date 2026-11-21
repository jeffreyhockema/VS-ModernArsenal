using Vintagestory.API.Client;
using Vintagestory.API.Common;
using Vintagestory.API.Server;

namespace ModernArsenal.Gore.Decals
{
    /// <summary>
    /// W2 OWNED. Decal system: DecalRenderer (madecal shader, block + attached decals, caps, fades, LOD), bullet holes / scorch / block-material impact particles (IGoreDecals).
    /// Contract: docs/GORE_ARCHITECTURE.md. Register classes / channel handlers / renderers here and set your service slots
    /// (GoreServerServices / GoreClientServices); clear them again in Dispose. Never throw out of these methods (GoreModule
    /// guards them, but a throw disables your whole workstream for the session).
    /// </summary>
    public sealed class GoreDecalModule : IArsenalModule
    {
        public void Start(ICoreAPI api) { }

        public void StartServerSide(ICoreServerAPI sapi) { }

        public void StartClientSide(ICoreClientAPI capi) { }

        public void Dispose() { }
    }
}
