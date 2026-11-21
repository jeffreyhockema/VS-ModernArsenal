using System;
using ModernArsenal.Shared;
using Vintagestory.API.Common;
using Vintagestory.API.Server;

namespace ModernArsenal.Admin
{
    /// <summary>
    /// Server admin tooling in its own ModSystem (the main system stays untouched): <c>/arsenal status</c>, <c>/arsenal config</c>,
    /// <c>/arsenal loottest</c> and the one-line startup summary in the server log. Runs after the main system, so the
    /// <c>/arsenal</c> root command exists already (and <c>GetOrCreate</c> makes the order irrelevant anyway).
    /// </summary>
    public class AdminSystem : ModSystem
    {
        private ICoreServerAPI sapi;

        public override bool ShouldLoad(EnumAppSide forSide) => forSide == EnumAppSide.Server;

        public override double ExecuteOrder() => 0.5;

        public override void StartServerSide(ICoreServerAPI api)
        {
            sapi = api;
            SafeRun.Guard(api.Logger, "server.admin.register", () => AdminCommands.Register(api));
            // items exist once the game is loaded
            api.Event.ServerRunPhase(EnumServerRunPhase.GameReady, () =>
                SafeRun.Guard(api.Logger, "server.admin.summary", () => api.Logger.Notification("[ModernArsenal] {0}", AdminCommands.SummaryLine(api))));
        }
    }
}
