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
        /// <summary>"m4a1": { "damage": 7, "rpm": 750 }. Keys: see FirearmStats.Compute.</summary>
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

        /// <summary>Replaces null/invalid parts after deserialisation so consumers never need null checks.</summary>
        public ArsenalConfig Sanitize()
        {
            if (GunOverrides == null) GunOverrides = new Dictionary<string, Dictionary<string, float>>();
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
            try
            {
                cfg = sapi.LoadModConfig<ArsenalConfig>(FileName);
            }
            catch (Exception e)
            {
                sapi.Logger.Error("[ModernArsenal] Could not parse ModConfig/{0}, using defaults: {1}", FileName, e.Message);
            }

            if (cfg == null)
            {
                cfg = new ArsenalConfig();
                try { sapi.StoreModConfig(cfg, FileName); }
                catch (Exception e) { sapi.Logger.Warning("[ModernArsenal] Could not write default config: {0}", e.Message); }
            }
            Current = cfg.Sanitize();

            IServerNetworkChannel channel = sapi.Network.GetChannel(ArsenalIds.ChannelConfig);
            sapi.Event.PlayerNowPlaying += player => SendTo(channel, player);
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

        /// <summary>Re-sends the current config to all online players (e.g. after an admin command edits it).</summary>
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
