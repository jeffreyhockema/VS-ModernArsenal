using System;
using Vintagestory.API.Client;
using Vintagestory.API.Common;
using Vintagestory.API.MathTools;
using Vintagestory.API.Server;
using ModernArsenal.Gore.Shared;
using ModernArsenal.Shared;

namespace ModernArsenal.Gore.Decals
{
    /// <summary>
    /// W2 OWNED. Decal system (client only): DecalRenderer (madecal shader, block + attached decals, caps, fades, LOD), bullet
    /// holes / scorch / block-material impact particles. Sets GoreClientServices.Decals (IGoreDecals) and clears it in Dispose.
    /// Contract: docs/GORE_ARCHITECTURE.md §3.2. Never throws out of these methods.
    /// </summary>
    public sealed class GoreDecalModule : IArsenalModule
    {
        private ICoreClientAPI capi;
        private DecalAtlas atlas;
        private BlockDecalStore blocks;
        private AttachedDecalStore attached;
        private DecalRenderer renderer;
        private GoreDecals service;
        private ActionBoolReturn reloadHandler;
        private Action texturesLoadedHandler;   // v06r-gorebal
        private BlockChangedDelegate blockChanged;
        private Action leaveWorld;
        private GuardedRenderer guarded;   // review-2026-12: kept so Dispose can unregister it
        private long settingsTick;
        private GoreLevel lastLevel = GoreLevel.Full;
        private bool lastHoles = true;

        private bool serverStarted;
        private DecalCommands devCommands;
        // singleplayer dev bridge (AutoShot only): the server command /madecalsdev runs .madecals on the client main thread
        private static volatile DecalCommands devBridge;
        private static ICoreClientAPI devClient;

        public void Start(ICoreAPI api)
        {
            DecalNet.Register(api);
        }

        public void StartServerSide(ICoreServerAPI sapi)
        {
            DecalNet.StartServer(sapi);
            serverStarted = true;
            if (GoreDecals.Trace) RegisterDevBridge(sapi);
        }

        public void StartClientSide(ICoreClientAPI capi)
        {
            this.capi = capi;
            atlas = new DecalAtlas(capi);
            blocks = new BlockDecalStore(capi);
            attached = new AttachedDecalStore(capi);
            renderer = new DecalRenderer(capi, blocks, attached, atlas);
            service = new GoreDecals(capi, renderer, blocks, attached, atlas);

            renderer.LoadShader();
            reloadHandler = () => SafeRun.Guard(capi.Logger, GoreIds.CtxClientDecals + ".reload", () => renderer.LoadShader()) || true;
            capi.Event.ReloadShader += reloadHandler;

            // the atlas needs the GL context and loaded assets: load it when the world's textures are there
            texturesLoadedHandler = () => SafeRun.Guard(capi.Logger, GoreIds.CtxClientDecals + ".atlas", () => { if (!atlas.Loaded) atlas.Load(); });   // v06r-gorebal: kept so Dispose can unsubscribe
            capi.Event.BlockTexturesLoaded += texturesLoadedHandler;

            guarded = new GuardedRenderer(capi, renderer, this);
            capi.Event.RegisterRenderer(guarded, EnumRenderStage.AfterOIT, "modernarsenal-decals");

            blockChanged = (pos, oldBlock) =>
            {
                try
                {
                    if (pos == null || blocks.Count == 0) return;
                    Block now = capi.World.BlockAccessor.GetBlock(pos);
                    if (oldBlock != null && now != null && oldBlock.Id == now.Id) return;
                    blocks.RemoveAt(pos.X, pos.InternalY, pos.Z);
                }
                catch (Exception e) { SafeRun.Warn(capi.Logger, GoreIds.CtxClientDecals, "Decal block-change cleanup failed", e); }
            };
            capi.Event.BlockChanged += blockChanged;
            leaveWorld = () => service?.ClearStores();
            capi.Event.LeaveWorld += leaveWorld;

            devCommands = new DecalCommands(capi, service, renderer, blocks, attached, atlas);
            if (Config.ArsenalClientConfig.DevCommandsEnabled) devCommands.Register();   // .madecals is a developer tool (DevTools or MA_DEV=1)
            devClient = capi;
            devBridge = devCommands;
            DecalNet.StartClient(capi);
            GoreClientServices.Decals = service;
        }

        /// <summary>
        /// DEV ONLY (MA_AUTOSHOT set): the harness can only queue server commands, so /madecalsdev &lt;.madecals args&gt; forwards to
        /// the client command of the same singleplayer process, on the client main thread.
        /// </summary>
        private static void RegisterDevBridge(ICoreServerAPI sapi)
        {
            sapi.ChatCommands.Create("madecalsdev")
                .WithDescription("dev: run .madecals on the local client (AutoShot)")
                .RequiresPrivilege(Privilege.controlserver)
                .WithArgs(sapi.ChatCommands.Parsers.OptionalWord("sub"), sapi.ChatCommands.Parsers.OptionalAll("args"))
                .HandleWith(args =>
                {
                    DecalCommands c = devBridge;
                    ICoreClientAPI capi = devClient;
                    if (c == null || capi == null) return TextCommandResult.Error("no local client");
                    string sub = (args[0] as string) ?? "count", rest = (args[1] as string) ?? "";
                    capi.Event.EnqueueMainThreadTask(() =>
                    {
                        try { TextCommandResult r = c.Run(sub, rest); capi.Logger.Notification("[ModernArsenal] madecalsdev {0} {1}: {2}", sub, rest, r.StatusMessage); }
                        catch (Exception e) { capi.Logger.Warning("[ModernArsenal] madecalsdev failed: {0}", e.Message); }
                    }, "madecalsdev");
                    return TextCommandResult.Success("queued");
                });
        }

        /// <summary>Settings watch (4x per second): gore level Off drops fluid decals, BulletHoles off drops holes and scorch.</summary>
        internal void WatchSettings()
        {
            long now = capi.ElapsedMilliseconds;
            if (now - settingsTick < 250) return;
            settingsTick = now;
            GoreLevel lvl = GoreSettings.EffectiveLevel;
            bool holes = GoreSettings.BulletHoles;
            if (lvl == GoreLevel.Off && lastLevel != GoreLevel.Off) blocks.RemoveWhere(0);
            if (!holes && lastHoles) blocks.RemoveWhere(1);
            // (wound anchors check ShowWounds per frame themselves, W3)
            lastLevel = lvl;
            lastHoles = holes;
        }

        public void Dispose()
        {
            if (serverStarted) { DecalNet.StopServer(); serverStarted = false; }
            if (GoreClientServices.Decals == service) GoreClientServices.Decals = null;
            if (devBridge == devCommands) { devBridge = null; devClient = null; }
            if (capi == null) return;
            // review-2026-12: unregister the renderer first (a frame after Dispose would re-create the deleted meshes)
            try { if (guarded != null) capi.Event.UnregisterRenderer(guarded, EnumRenderStage.AfterOIT); guarded = null; }
            catch (Exception e) { SafeRun.Warn(capi.Logger, GoreIds.CtxClientDecals, "Decal renderer unregister failed", e); }
            try
            {
                if (reloadHandler != null) capi.Event.ReloadShader -= reloadHandler;
                if (texturesLoadedHandler != null) capi.Event.BlockTexturesLoaded -= texturesLoadedHandler;   // v06r-gorebal
                if (blockChanged != null) capi.Event.BlockChanged -= blockChanged;
                if (leaveWorld != null) capi.Event.LeaveWorld -= leaveWorld;
            }
            catch (Exception) { }
            try { blocks?.Dispose(); } catch (Exception) { }
            try { attached?.Dispose(); } catch (Exception) { }
            try { atlas?.Dispose(); } catch (Exception) { }
        }

        /// <summary>Wraps the renderer in SafeRun (a throwing renderer is fatal on the client).</summary>
        private sealed class GuardedRenderer : IRenderer
        {
            private readonly ICoreClientAPI capi;
            private readonly DecalRenderer inner;
            private readonly GoreDecalModule module;
            private readonly Action run;
            private float dt;

            public GuardedRenderer(ICoreClientAPI capi, DecalRenderer inner, GoreDecalModule module)
            {
                this.capi = capi;
                this.inner = inner;
                this.module = module;
                run = () => Frame(dt);   // one cached delegate: no per-frame allocation
            }

            public double RenderOrder => inner.RenderOrder;
            public int RenderRange => inner.RenderRange;

            private void Frame(float d)
            {
                if (!module.atlas.Loaded) module.atlas.Load();
                module.WatchSettings();
                inner.OnRenderFrame(d, EnumRenderStage.AfterOIT);
            }

            public void OnRenderFrame(float deltaTime, EnumRenderStage stage)
            {
                dt = deltaTime;
                SafeRun.Guard(capi.Logger, GoreIds.CtxClientDecals, run);
            }

            public void Dispose() => inner.Dispose();
        }
    }
}
