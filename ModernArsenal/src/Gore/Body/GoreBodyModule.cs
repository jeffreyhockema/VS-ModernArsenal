using System;
using Newtonsoft.Json.Linq;
using Vintagestory.API.Client;
using Vintagestory.API.Common;
using Vintagestory.API.Common.Entities;
using Vintagestory.API.Datastructures;
using Vintagestory.API.Server;
using ModernArsenal.Gore.Shared;
using ModernArsenal.Shared;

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
        private ICoreServerAPI sapi;
        private ICoreClientAPI capi;
        private BodyServer server;
        private BodyClient client;

        public void Start(ICoreAPI api)
        {
            api.RegisterEntityBehaviorClass(GoreIds.BehaviorCode, typeof(EntityBehaviorGore));
            api.RegisterEntity(GoreIds.GibEntityClass, typeof(MAEntityGib));
            // review-2026-12: the injection runs in GoreInjectSystem.AssetsFinalize (server, after Start, before StartServerSide;
            // doc: GORE_ARCHITECTURE Q3), no longer on the obsolete Event.AssetsFinalizers
            if (api.Side == EnumAppSide.Server) GoreInjectSystem.Armed = true;
        }

        public void StartServerSide(ICoreServerAPI sapi)
        {
            this.sapi = sapi;
            ShapeFaceMasks.Init(sapi);   // the server's shapes have no faces: the raycast re-reads them from the assets
            server = new BodyServer(sapi);
            GoreServerServices.Body = server;
            BodyServerHolder.ForgetHandler = id => server?.Forget(id);
            sapi.Event.ServerRunPhase(EnumServerRunPhase.GameReady, () =>
            {
                try
                {
                    GoreBodyCommands.Register(sapi, () => server);
                    if (Debug.Client.AutoShotSystem.Active) RegisterDevBridge(sapi);
                }
                catch (Exception e) { sapi.Logger.Warning("[ModernArsenal] Gore: /arsenal gore could not be registered: {0}", e.Message); }
            });
        }

        public void StartClientSide(ICoreClientAPI capi)
        {
            this.capi = capi;
            capi.RegisterEntityRendererClass(GoreIds.GibRendererClass, typeof(MAGibRenderer));
            client = new BodyClient(capi);
            GoreClientServices.Body = client;
            capi.Event.OnEntitySpawn += EnsureBehavior;
            capi.Event.OnEntityLoaded += EnsureBehavior;
            capi.Event.LeaveWorld += ClearGibCaches;
            // review-2026-12: the gib mesh caches bake atlas positions into their UVs
            capi.Event.ReloadTextures += ClearGibCaches;
            capi.Event.ReloadShapes += ClearGibCaches;
            devClient = capi;
            if (Config.ArsenalClientConfig.DevCommandsEnabled)   // .mawounds is a developer tool (DevTools or MA_DEV=1)
            try
            {
                capi.ChatCommands.Create("mawounds")
                    .WithDescription("Gore debug: are the wound marks of nearby creatures drawn on a visible side (client pose)?")
                    .WithArgs(capi.ChatCommands.Parsers.OptionalInt("range", 16))
                    .HandleWith(a => TextCommandResult.Success(client?.CheckWounds((int)a[0]) ?? "gore body client not running"));
            }
            catch (Exception e) { capi.Logger.Warning("[ModernArsenal] Gore: .mawounds could not be registered: {0}", e.Message); }
        }

        private static ICoreClientAPI devClient;

        /// <summary>
        /// DEV ONLY (MA_AUTOSHOT set): the harness can only queue server commands, so /mawoundsdev [range] runs the client check of
        /// the same singleplayer process on the client main thread (result in the client log).
        /// </summary>
        private static void RegisterDevBridge(ICoreServerAPI sapi)
        {
            sapi.ChatCommands.Create("mawoundsdev")
                .WithDescription("dev: run .mawounds on the local client (AutoShot)")
                .RequiresPrivilege(Privilege.controlserver)
                .WithArgs(sapi.ChatCommands.Parsers.OptionalInt("range", 16))
                .HandleWith(args =>
                {
                    ICoreClientAPI capi = devClient;
                    if (capi == null) return TextCommandResult.Error("no local client");
                    int range = (int)args[0];
                    capi.Event.EnqueueMainThreadTask(() =>
                    {
                        try { BodyClient.Instance?.CheckWounds(range); }
                        catch (Exception e) { capi.Logger.Warning("[ModernArsenal] mawoundsdev failed: {0}", e.Message); }
                    }, "mawoundsdev");
                    return TextCommandResult.Success("queued");
                });
        }

        /// <summary>Risk #3: another mod replaced the injected client behaviour list; add magore at runtime.</summary>
        private void EnsureBehavior(Entity e)
        {
            try
            {
                if (!(e is EntityAgent) || e.GetBehavior<EntityBehaviorGore>() != null) return;
                if (e.Properties?.Client?.Behaviors == null) return;
                GoreEntityRule rule = GoreMaterialTable.Current.RuleFor(e.Code);
                if (rule != null && rule.Ignore) return;
                if (GoreMaterialTable.Current.Resolve(e) == null) return;
                var b = new EntityBehaviorGore(e);
                b.Initialize(e.Properties, new JsonObject(new JObject { ["code"] = GoreIds.BehaviorCode }));
                e.AddBehavior(b);
                if (GoreAttr.GetSevered(e).Length > 0 || GoreAttr.IsGibbed(e)) e.MarkShapeModified();
            }
            catch (Exception ex) { SafeRun.Warn(capi?.Logger, GoreIds.CtxClientBody, "Gore: adding the magore behaviour at runtime failed", ex); }
        }

        private void ClearGibCaches()
        {
            try
            {
                GibMeshBuilder.ClearCaches();
            }
            catch (Exception) { }
        }

        public void Dispose()
        {
            // review-2026-12: every step in its own try, and a failure is logged (it used to be swallowed and skip the rest)
            if (capi != null)
            {
                Step(capi, () =>
                {
                    capi.Event.OnEntitySpawn -= EnsureBehavior;
                    capi.Event.OnEntityLoaded -= EnsureBehavior;
                    capi.Event.LeaveWorld -= ClearGibCaches;
                    capi.Event.ReloadTextures -= ClearGibCaches;
                    capi.Event.ReloadShapes -= ClearGibCaches;
                });
                Step(capi, () =>
                {
                    if (GoreClientServices.Body == client) GoreClientServices.Body = null;
                    client?.Dispose();
                });
                client = null;
                if (devClient == capi) devClient = null;
                Step(capi, GibMeshBuilder.ClearCaches);
            }
            if (sapi != null)
            {
                Step(sapi, () =>
                {
                    if (GoreServerServices.Body == server) GoreServerServices.Body = null;
                    BodyServerHolder.ForgetHandler = null;
                });
                Step(sapi, () => server?.Gibs.Dispose());
                Step(sapi, () => server?.Dispose());
                server = null;
                Step(sapi, ShapeFaceMasks.Dispose);
                Step(sapi, MAEntityGib.ClearCaches);
            }
        }

        private static void Step(ICoreAPI api, Action step)
        {
            try { step(); }
            catch (Exception e) { api?.Logger?.Warning("[ModernArsenal] Gore body: a disposal step failed: {0}", e); }
        }
    }
}
