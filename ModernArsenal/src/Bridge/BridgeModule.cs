using System;
using System.Linq;
using Vintagestory.API.Client;
using Vintagestory.API.Common;
using Vintagestory.API.Datastructures;
using Vintagestory.API.Server;
using ModernArsenal.Config;
using ModernArsenal.Shared;

namespace ModernArsenal.Bridge
{
    /// <summary>
    /// v07-bridge: server side of the cross-mod bridge with the Backrooms mod (contract in docs/API_NOTES.md). No assembly references in either
    /// direction, only the vanilla event bus. The listener of <c>modernarsenal:bridge</c> fills the sender's TreeAttribute (cheap: it is asked
    /// before every loot roll, so the arrays are cached) and returns PassThrough. At GameReady the module pushes the event once itself and
    /// logs the answer (the headless boot test checks that line).
    /// </summary>
    public class BridgeModule : IArsenalModule
    {
        private ICoreServerAPI sapi;
        private readonly BridgeRules.Snapshot snap = new BridgeRules.Snapshot();
        private readonly BridgeRules.DisabledCache disabled = new BridgeRules.DisabledCache();
        private bool calibersKnown;

        /// <summary>Log line the boot test looks for.</summary>
        public const string SelfTestOk = "bridge self-test OK", NoiseSelfTestOk = "noise self-test OK";

        public void Start(ICoreAPI api) { }

        public void StartClientSide(ICoreClientAPI capi) { }

        public void StartServerSide(ICoreServerAPI api)
        {
            sapi = api;
            api.Event.RegisterEventBusListener(OnBridgeQuery, 0.5, BridgeRules.EventBridge);
            api.Event.ServerRunPhase(EnumServerRunPhase.GameReady, SelfTest);
        }

        public void Dispose() { sapi = null; calibersKnown = false; BridgeTestCommand.Reset(); }

        private void OnBridgeQuery(string eventName, ref EnumHandling handling, IAttribute data)
        {
            handling = EnumHandling.PassThrough;
            try
            {
                if (data is ITreeAttribute tree && Refresh()) BridgeRules.Fill(tree, snap);
            }
            catch (Exception e) { SafeRun.Warn(sapi?.Logger, "server.bridge.query", "Answering modernarsenal:bridge failed", e); }
        }

        /// <summary>Brings the snapshot up to date (config values every time, the registry-derived caliber list once). False before the game is up.</summary>
        private bool Refresh()
        {
            if (sapi == null) return false;
            ArsenalConfig c = ArsenalConfig.Current;
            if (snap.Version.Length == 0) snap.Version = sapi.ModLoader.GetMod(ArsenalIds.ModId)?.Info?.Version ?? "";
            snap.RustedLoot = c.RustedGunLoot;
            snap.LootMult = c.RustedGunLootMult;
            snap.AmmoLootMult = c.RuinAmmoLootMult;   // 0.510 additions
            snap.AmmoTypesOn = c.EnableAmmoTypes;
            snap.DisabledGuns = disabled.Get(c.DisabledGuns);
            if (!calibersKnown && sapi.World.Items.Count > 0)
            {
                string[] cals = BridgeRules.CalibersFrom(sapi.World.Items.Where(i => i?.Code != null && i.Code.Domain == ArsenalIds.ModId).Select(i => i.Code.Path));
                snap.Calibers = new StringArrayAttribute(cals);
                snap.CorrodedAmmo = BridgeRules.AllCorroded(cals);
                SimpleAmmoRules sa = SimpleAmmoRules.Current;   // v053-simpleammo: fixed for the server's life, like the item list
                snap.SimpleAmmo = sa?.Enabled == true;
                snap.AmmoCalibers = new StringArrayAttribute(BridgeRules.AmmoCalibers(cals, sa, sapi.World.Items.Where(i => i?.Code != null && i.Code.Domain == ArsenalIds.ModId).Select(i => i.Code.Path)));
                if (snap.SimpleAmmo) snap.CorrodedAmmo = false;   // readers from before Simple Ammo would give per-caliber rounds the guns do not take
                calibersKnown = true;
            }
            return true;
        }

        /// <summary>Pushes the query once, as another mod would, and logs the filled tree: proves the listener is registered and answers.</summary>
        private void SelfTest()
        {
            try
            {
                var tree = new TreeAttribute();
                sapi.Event.PushEvent(BridgeRules.EventBridge, tree);
                sapi.Logger.Notification("[ModernArsenal] {0}: {1}", tree.GetInt("bridge", 0) == BridgeRules.ContractVersion ? SelfTestOk : "bridge self-test FAILED", Describe(tree));
                // the noise event through the same functions the real shot / explosion code calls (what /arsenal noisetest does): a gun and a grenade.
                // review-2026-12: both payloads carry selftest = true, so other mods' listeners can tell them from real noise (docs/API_NOTES.md section 2)
                int seen = 0;
                sapi.Event.RegisterEventBusListener((string n, ref EnumHandling h, IAttribute d) => { h = EnumHandling.PassThrough; if (d is ITreeAttribute t && t.GetBool("selftest")) seen++; }, 0.99, BridgeRules.EventNoise);
                string e1 = BridgeTestCommand.Fire(sapi.World, new Vintagestory.API.MathTools.Vec3d(0, 100, 0), "gun", true, 0, selfTest: true), e2 = BridgeTestCommand.Fire(sapi.World, new Vintagestory.API.MathTools.Vec3d(0, 100, 0), "frag", false, 0, selfTest: true);
                sapi.Logger.Notification("[ModernArsenal] {0}: {1} noise events (gun {2}, frag {3})", seen == 2 && e1 == null && e2 == null ? NoiseSelfTestOk : "noise self-test FAILED", seen, e1 ?? "ok", e2 ?? "ok");
            }
            catch (Exception e) { sapi.Logger.Warning("[ModernArsenal] bridge self-test failed: {0}", e.Message); }
        }

        /// <summary>One-line text of a filled bridge tree (log and /arsenal bridgetest).</summary>
        public static string Describe(ITreeAttribute t)
        {
            string[] dis = (t["disabledGuns"] as StringArrayAttribute)?.value ?? Array.Empty<string>();
            string[] cal = (t["calibers"] as StringArrayAttribute)?.value ?? Array.Empty<string>();
            return $"bridge={t.GetInt("bridge", 0)} version={t.GetString("version", "?")} rustedLoot={t.GetBool("rustedLoot")} lootMult={t.GetFloat("lootMult")} "
                + $"disabledGuns=[{string.Join(",", dis)}] guns={t.GetInt("guns", 0)} calibers=[{string.Join(",", cal)}] corrodedAmmo={t.GetBool("corrodedAmmo")} ammoLootMult={t.GetFloat("ammoLootMult")} ammoTypes={t.GetBool("ammoTypes")} simpleAmmo={t.GetBool("simpleAmmo")} ammoCalibers=[{string.Join(",", (t["ammoCalibers"] as StringArrayAttribute)?.value ?? Array.Empty<string>())}]";
        }
    }
}
