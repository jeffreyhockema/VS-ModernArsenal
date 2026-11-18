using System;
using System.Collections.Generic;
using Newtonsoft.Json;
using ProtoBuf;
using Vintagestory.API.Client;
using Vintagestory.API.Common;
using Vintagestory.API.Server;
using ModernArsenal.Shared;

namespace ModernArsenal.Config
{
    /// <summary>
    /// Server-authoritative config (ModConfig/modernarsenal.json), synced to every client on join.
    /// Public fields so Newtonsoft (used by LoadModConfig/StoreModConfig) round-trips them.
    /// </summary>
    public class ArsenalConfig
    {
        public const string FileName = "modernarsenal.json";

        public float GlobalDamageMult = 1f;
        /// <summary>Extra multiplier when the target is a player (applied by the firing code).</summary>
        public float PlayerDamageMult = 1f;
        public float HeadshotMult = 1f;
        /// <summary>Extra multiplier on the headshot bonus when the target is a player (final headshot mult = gun mult x HeadshotMult x this, never below 1).</summary>
        public float PlayerHeadshotMult = 1f;
        public bool EnableHeadshots = true;
        public bool EnableJamming = true;
        public bool EnableDurability = true;
        /// <summary>Multiplies max shots before wear-out (applied to the durability cost per shot: cost = 1 / DurabilityMult).</summary>
        public float DurabilityMult = 1f;
        public bool NoiseAttractsMobs = true;
        public float NoiseRadiusMult = 1f;
        public float RecoilMult = 1f;
        public float SpreadMult = 1f;
        public float ReloadTimeMult = 1f;
        public bool ExplosionsDestroyBlocks = false;
        public float ExplosionDamageMult = 1f;
        public bool BulletsBreakGlass = true;
        public bool FlashbangAffectsMobs = true;
        /// <summary>
        /// Gun ids ("barrett", "rpg7"; "gun-barrett" also works) that cannot be fired on this server. Their crafting recipes are disabled on the
        /// server too; players still see the item (tooltip says "Disabled by the server"). Applied at start and by /arsenal reloadconfig.
        /// </summary>
        public List<string> DisabledGuns = new List<string>();
        /// <summary>"m4a1": { "damage": 7, "rpm": 750 }. Keys: see FirearmStats.Compute. A "damage" override is the gun's base damage and is still scaled by GlobalDamageMult.</summary>
        public Dictionary<string, Dictionary<string, float>> GunOverrides = new Dictionary<string, Dictionary<string, float>>();

        /// <summary>Never null. Defaults until the server config is loaded / received.</summary>
        public static ArsenalConfig Current = new ArsenalConfig();

        /// <summary>Per-gun override lookup (gunId = "m4a1", key = "damage").</summary>
        public bool TryGetOverride(string gunId, string key, out float value)
        {
            value = 0f;
            if (GunOverrides == null || gunId == null) return false;
            if (!GunOverrides.TryGetValue(gunId, out var perGun) || perGun == null) return false;
            return perGun.TryGetValue(key, out value);
        }

        /// <summary>True when the server disabled this gun (gunId = "barrett"; case-insensitive, an optional "gun-" prefix is ignored).</summary>
        public bool IsGunDisabled(string gunId)
        {
            if (DisabledGuns == null || DisabledGuns.Count == 0 || gunId == null) return false;
            foreach (string d in DisabledGuns)
            {
                if (string.IsNullOrWhiteSpace(d)) continue;
                string id = d.Trim();
                if (id.StartsWith(ArsenalIds.GunCodePrefix, StringComparison.OrdinalIgnoreCase)) id = id.Substring(ArsenalIds.GunCodePrefix.Length);
                if (string.Equals(id, gunId, StringComparison.OrdinalIgnoreCase)) return true;
            }
            return false;
        }

        /// <summary>Replaces null/invalid parts after deserialisation so consumers never need null checks.</summary>
        public ArsenalConfig Sanitize()
        {
            if (GunOverrides == null) GunOverrides = new Dictionary<string, Dictionary<string, float>>();
            if (DisabledGuns == null) DisabledGuns = new List<string>();
            return this;
        }

        // ---------------------------------------------------------------- loading / sync

        /// <summary>Called from ModernArsenalSystem.Start (both sides): channel + message type must exist on both sides.</summary>
        internal static void RegisterChannel(ICoreAPI api)
        {
            api.Network.RegisterChannel(ArsenalIds.ChannelConfig).RegisterMessageType<ConfigSyncPacket>();
        }

        internal static void StartServerSide(ICoreServerAPI sapi)
        {
            ArsenalConfig cfg = null;
            bool parseFailed = false;
            try
            {
                cfg = sapi.LoadModConfig<ArsenalConfig>(FileName);
            }
            catch (Exception e)
            {
                parseFailed = true;
                sapi.Logger.Error("[ModernArsenal] Could not parse ModConfig/{0}, using defaults (the file is left untouched): {1}", FileName, e.Message);
            }

            if (cfg == null) cfg = new ArsenalConfig();
            Current = cfg.Sanitize();

            // Always re-save after a successful load: options added by newer versions appear in existing files, user values are kept.
            // A file that failed to parse is never overwritten.
            if (!parseFailed) SaveCurrent(sapi);

            IServerNetworkChannel channel = sapi.Network.GetChannel(ArsenalIds.ChannelConfig);
            sapi.Event.PlayerNowPlaying += player => SendTo(channel, player);
            // recipes exist once the game is loaded and are synced to players when they join
            sapi.Event.ServerRunPhase(EnumServerRunPhase.GameReady, () => ApplyDisabledRecipes(sapi));
        }

        private static void SaveCurrent(ICoreServerAPI sapi)
        {
            try { sapi.StoreModConfig(Current, FileName); }
            catch (Exception e) { sapi.Logger.Warning("[ModernArsenal] Could not write ModConfig/{0}: {1}", FileName, e.Message); }
        }

        /// <summary>
        /// Re-reads ModConfig/modernarsenal.json, applies it (including the disabled-gun recipes) and sends it to every online player.
        /// On a parse error the previous settings stay active. Returns null on success, otherwise the error message.
        /// </summary>
        public static string Reload(ICoreServerAPI sapi, out int playersNotified)
        {
            playersNotified = 0;
            ArsenalConfig cfg;
            try { cfg = sapi.LoadModConfig<ArsenalConfig>(FileName); }
            catch (Exception e)
            {
                sapi.Logger.Error("[ModernArsenal] Config reload failed: {0}", e.Message);
                return e.Message;
            }
            if (cfg == null) return "file not found";

            Current = cfg.Sanitize();
            SaveCurrent(sapi);
            ApplyDisabledRecipes(sapi);
            foreach (IPlayer p in sapi.World.AllOnlinePlayers) if (p is IServerPlayer) playersNotified++;
            BroadcastToAll(sapi);
            return null;
        }

        /// <summary>Disables (or re-enables) the grid recipe of every gun listed in DisabledGuns. Server side; only our own gun recipes are touched.</summary>
        internal static void ApplyDisabledRecipes(ICoreServerAPI sapi)
        {
            try
            {
                foreach (GridRecipe r in sapi.World.GridRecipes)
                {
                    AssetLocation code = r?.Output?.Code;
                    if (code == null || code.Domain != ArsenalIds.ModId || !code.Path.StartsWith(ArsenalIds.GunCodePrefix, StringComparison.Ordinal)) continue;
                    r.Enabled = !Current.IsGunDisabled(code.Path.Substring(ArsenalIds.GunCodePrefix.Length));
                }
            }
            catch (Exception e) { sapi.Logger.Warning("[ModernArsenal] Could not update disabled gun recipes: {0}", e.Message); }
        }

        internal static void StartClientSide(ICoreClientAPI capi)
        {
            capi.Network.GetChannel(ArsenalIds.ChannelConfig).SetMessageHandler<ConfigSyncPacket>(packet =>
            {
                try
                {
                    ArsenalConfig received = JsonConvert.DeserializeObject<ArsenalConfig>(packet.Json ?? "{}");
                    if (received != null) Current = received.Sanitize();
                }
                catch (Exception e)
                {
                    capi.Logger.Error("[ModernArsenal] Bad config packet: {0}", e.Message);
                }
            });
        }

        private static void SendTo(IServerNetworkChannel channel, IServerPlayer player)
        {
            channel.SendPacket(new ConfigSyncPacket { Json = JsonConvert.SerializeObject(Current) }, player);
        }

        /// <summary>Re-sends the current config to all online players (used by /arsenal reloadconfig).</summary>
        public static void BroadcastToAll(ICoreServerAPI sapi)
        {
            IServerNetworkChannel channel = sapi.Network.GetChannel(ArsenalIds.ChannelConfig);
            foreach (IPlayer p in sapi.World.AllOnlinePlayers)
            {
                if (p is IServerPlayer sp) SendTo(channel, sp);
            }
        }
    }

    [ProtoContract]
    public class ConfigSyncPacket
    {
        [ProtoMember(1)]
        public string Json;
    }
}
