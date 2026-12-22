using System;
using Vintagestory.API.Common;
using Vintagestory.API.Server;

namespace ModernArsenal.Gore.Body
{
    /// <summary>
    /// review-2026-12: runs the magore behaviour injection (<see cref="GoreBehaviorInjector"/>) in <c>ModSystem.AssetsFinalize</c>
    /// on the server, late (ExecuteOrder 1.0), instead of the obsolete <c>Event.AssetsFinalizers</c>, which fires before every
    /// mod system's AssetsFinalize: a mod that rebuilds an entity type's server behaviour list there would silently drop magore.
    /// Still before the server assets packet is built, so clients receive the injected client list. Armed by
    /// <see cref="GoreBodyModule.Start"/> only (the behaviour class must be registered, and only when the gore body part runs).
    /// </summary>
    public sealed class GoreInjectSystem : ModSystem
    {
        /// <summary>Set by GoreBodyModule.Start on the server once the behaviour and gib classes are registered.</summary>
        internal static bool Armed;

        public override bool ShouldLoad(EnumAppSide forSide) => forSide == EnumAppSide.Server;

        public override double ExecuteOrder() => 1.0;

        public override void AssetsFinalize(ICoreAPI api)
        {
            if (!Armed || !(api is ICoreServerAPI sapi)) return;
            try { GoreBehaviorInjector.Inject(sapi); }
            catch (Exception e) { sapi.Logger.Warning("[ModernArsenal] Gore: behaviour injection failed (no wounds / dismemberment this session): {0}", e); }
        }

        public override void Dispose()
        {
            Armed = false;
            base.Dispose();
        }
    }
}
