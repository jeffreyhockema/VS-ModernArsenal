using System;
using Vintagestory.API.Client;
using Vintagestory.API.Common;
using Vintagestory.API.Server;
using ModernArsenal.Gore.Body;
using ModernArsenal.Gore.Decals;
using ModernArsenal.Gore.Fx;
using ModernArsenal.Gore.Shared;
using ModernArsenal.Gore.Targets;

namespace ModernArsenal.Gore
{
    /// <summary>
    /// FROZEN (architect-owned, docs/GORE_ARCHITECTURE.md). Wires the damage-visuals system: registers the gore channel and its
    /// packet types (both sides), loads the shared data tables, and runs the four workstream sub-modules, each guarded so one
    /// broken workstream never stops the others (or the rest of the mod). Workstreams put ALL their wiring in their own
    /// sub-module class; nobody edits this file.
    /// </summary>
    public sealed class GoreModule : IArsenalModule
    {
        private readonly IArsenalModule[] parts =
        {
            new GoreFxModule(),       // W1: Fx/       server hook, packets, sprays, trails, blood on the gun
            new GoreDecalModule(),    // W2: Decals/   block + attached decals, bullet holes, scorch
            new GoreBodyModule(),     // W3: Body/     wounds, dismemberment, gibs, harvest
            new GoreTargetsModule(),  // W4: Targets/  steel plate, gel, melon, dummy splinters
        };

        public void Start(ICoreAPI api)
        {
            this.api = api;
            api.Network.RegisterChannel(GoreIds.Channel)
                .RegisterMessageType<GoreFxPacket>()
                .RegisterMessageType<TargetFxPacket>();
            foreach (IArsenalModule m in parts) Run(api, m, "Start", () => m.Start(api));
        }

        public void StartServerSide(ICoreServerAPI sapi)
        {
            LoadTables(sapi);
            foreach (IArsenalModule m in parts) Run(sapi, m, "StartServerSide", () => m.StartServerSide(sapi));
        }

        public void StartClientSide(ICoreClientAPI capi)
        {
            LoadTables(capi);
            foreach (IArsenalModule m in parts) Run(capi, m, "StartClientSide", () => m.StartClientSide(capi));
        }

        private ICoreAPI api;

        public void Dispose()
        {
            foreach (IArsenalModule m in parts)
            {
                try { m.Dispose(); }
                catch (Exception e) { api?.Logger?.Warning("[ModernArsenal] Gore {0}.Dispose failed (disposal continues): {1}", m.GetType().Name, e); }   // review-2026-12: was swallowed
            }
        }

        /// <summary>materials.json, calibers.json and the part maps (both sides load the same assets; singleplayer shares them).</summary>
        private static void LoadTables(ICoreAPI api)
        {
            GoreMaterialTable.Load(api);
            CaliberProfileTable.Load(api);
            GorePartMapTable.Load(api);
        }

        private static void Run(ICoreAPI api, IArsenalModule m, string phase, Action action)
        {
            try { action(); }
            catch (Exception e) { api.Logger.Warning("[ModernArsenal] Gore {0}.{1} failed (gore part disabled): {2}", m.GetType().Name, phase, e); }
        }
    }
}
