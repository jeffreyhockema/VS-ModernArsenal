using System;
using Vintagestory.API.MathTools;

namespace ModernArsenal.Gore.Shared
{
    /// <summary>
    /// FROZEN CONTRACT. Server side gore options. W1 nests it into ArsenalConfig as <c>public GoreServerConfig Gore = new GoreServerConfig();</c>
    /// (ModConfig/modernarsenal.json, key "Gore"), so it is saved, re-saved with new keys and synced to clients with the rest of the
    /// config (ArsenalConfig is sent as JSON). Server flags gate what the server DOES (wounds, severing, gibs); the client may only
    /// show less, never more (<see cref="GoreSettings"/>).
    /// </summary>
    public class GoreServerConfig
    {
        /// <summary>Master switch. false: no gore packets, no wounds, no dismemberment, no gibs; clients fall back to the old small blood particles.</summary>
        public bool GoreEnabled = true;
        /// <summary>Highest visual level any client may use (0 Off, 1 Reduced, 2 Full).</summary>
        public int MaxGoreLevel = (int)GoreLevel.Full;
        /// <summary>Persistent wounds on bodies and corpses.</summary>
        public bool WoundsEnabled = true;
        /// <summary>Wounds on players (blood sprays on players are always allowed while GoreEnabled). Players are NEVER dismembered.</summary>
        public bool PlayerWounds = true;
        /// <summary>Wound marks kept per body (ring, oldest dropped first). v0.4: 16 -> 24 (a rifle hit with an exit uses two).</summary>
        public int MaxWoundsPerEntity = 24;
        /// <summary>Large calibres / explosions can sever heads and limbs (creatures only; never players).</summary>
        public bool DismembermentEnabled = true;
        /// <summary>Rocket / grenade kills can gib the body into pieces (creatures only).</summary>
        public bool GibbingEnabled = true;
        /// <summary>Severed pieces and chunks are harvestable. Multiplies the harvest a piece yields relative to its share (1 = no loss, 0 = gibs yield nothing). The corpse always loses the full share.</summary>
        public float GibHarvestMult = 1f;
        /// <summary>Server-wide cap of gib entities (oldest despawned first).</summary>
        public int MaxGibs = 30;
        /// <summary>Seconds a gib lies around before it despawns (it rots away: no drops).</summary>
        public float GibLifetimeSeconds = 120f;
        /// <summary>Server cap of client decals (a client may use fewer).</summary>
        public int MaxDecals = 200;
        /// <summary>Server cap of the decal lifetime in seconds (fade starts at 75 %).</summary>
        public float DecalLifetime = 60f;
        /// <summary>Wounded creatures drip and leave a blood trail.</summary>
        public bool BloodTrails = true;
        /// <summary>Shooting a corpse can still sever parts (big calibres); limited per corpse.</summary>
        public bool CorpseDismemberment = true;
        public int MaxSeversPerCorpse = 4;
        /// <summary>Distance (blocks) under which a kill counts as point-blank (blood on the shooter's gun).</summary>
        public float PointBlankDistance = 2.5f;
        /// <summary>Gore packets go to players within this distance of the event.</summary>
        public float FxBroadcastRange = 96f;
        /// <summary>Global multiplier on sever chances from calibers.json (0 = never, 1 = as configured).</summary>
        public float SeverChanceMult = 1f;

        public GoreServerConfig Sanitize()
        {
            // v06r-config: the ranges live in ModernArsenal.Config.ConfigSchema (Gore.*); NaN / Infinity / negative become the default, one warning per key
            ModernArsenal.Config.ConfigSchema.Apply(this, "Gore.");
            return this;
        }
    }

    /// <summary>
    /// FROZEN CONTRACT. The client's gore preferences. W1 adds the same names as FLAT fields to ArsenalClientConfig
    /// (ModConfig/modernarsenal-client.json, .maconfig, ConfigLib, settings dialog: GoreLevel, BloodOnGun, MaxDecalsClient,
    /// DecalLifetimeClient, GoreLodDistance, ShowWoundsOnPlayers, BulletHoles) and copies them into this object whenever
    /// ArsenalClientConfig.Version changes.
    /// </summary>
    public class GoreClientPrefs
    {
        public int GoreLevel = (int)Shared.GoreLevel.Full;
        public bool BloodOnGun = true;
        public int MaxDecalsClient = 200;
        public float DecalLifetimeClient = 60f;
        /// <summary>Beyond this distance (blocks) gore FX are skipped / decals and wounds are not drawn.</summary>
        public float GoreLodDistance = 64f;
        public bool ShowWoundsOnPlayers = true;
        /// <summary>Bullet holes / scorch on blocks (not gore; also shown at GoreLevel Off).</summary>
        public bool BulletHoles = true;
    }

    /// <summary>
    /// FROZEN CONTRACT. Effective settings = the stricter of server and client. The sources are delegates so this compiles before W1
    /// wires them (GoreFxModule sets them in StartServerSide / StartClientSide). Defaults are used until then.
    /// In singleplayer both sides share this static: <see cref="Server"/> must read ArsenalConfig.Current (already per-side).
    /// </summary>
    public static class GoreSettings
    {
        private static readonly GoreServerConfig DefaultServer = new GoreServerConfig();
        private static readonly GoreClientPrefs DefaultClient = new GoreClientPrefs();

        /// <summary>Set by W1: () =&gt; ArsenalConfig.Current.Gore (never null).</summary>
        public static Func<GoreServerConfig> ServerSource = () => DefaultServer;
        /// <summary>Set by W1 on the client: the prefs mirrored from ArsenalClientConfig.</summary>
        public static Func<GoreClientPrefs> ClientSource = () => DefaultClient;

        public static GoreServerConfig Server => ServerSource?.Invoke() ?? DefaultServer;
        public static GoreClientPrefs Client => ClientSource?.Invoke() ?? DefaultClient;

        /// <summary>CLIENT: the level to render. Off when the server disabled gore.</summary>
        public static GoreLevel EffectiveLevel
        {
            get
            {
                GoreServerConfig s = Server;
                if (!s.GoreEnabled) return GoreLevel.Off;
                return (GoreLevel)Math.Min(GameMath.Clamp(s.MaxGoreLevel, 0, 2), GameMath.Clamp(Client.GoreLevel, 0, 2));
            }
        }

        /// <summary>CLIENT: the server disabled the gore system entirely (use the legacy blood particles).</summary>
        public static bool LegacyBlood => !Server.GoreEnabled;

        public static int MaxDecals => Math.Max(0, Math.Min(Server.MaxDecals, Client.MaxDecalsClient));
        public static float DecalLifetime => Math.Max(1f, Math.Min(Server.DecalLifetime, Client.DecalLifetimeClient));
        public static bool BloodOnGun => EffectiveLevel == GoreLevel.Full && Client.BloodOnGun;
        public static bool ShowDismemberment => EffectiveLevel == GoreLevel.Full;
        public static bool ShowWounds => Server.WoundsEnabled && EffectiveLevel >= GoreLevel.Reduced;
        public static bool ShowWoundsOn(bool isPlayer) => ShowWounds && (!isPlayer || (Server.PlayerWounds && Client.ShowWoundsOnPlayers));
        public static bool BloodTrails => Server.BloodTrails && EffectiveLevel >= GoreLevel.Reduced;
        public static bool BulletHoles => Client.BulletHoles;
        public static float LodDistance => GameMath.Clamp(Client.GoreLodDistance, 8f, 256f);

        /// <summary>v052-world: furthest a bullet hole is placed or drawn (blocks): what the client has loaded, capped here. Holes are not gore.</summary>
        public const float MaxHoleRange = 640f;

        /// <summary>
        /// v052-world: the distance up to which bullet holes (and chips, scorch: the non-fluid decals) are added and drawn. Before it was the gore LOD
        /// distance (default 64 m), so a hit 100 m or more away left debris but no hole. Now it is the client's view distance (the terrain it has loaded:
        /// a block that is not loaded cannot be hit or decorated) capped at <see cref="MaxHoleRange"/>, and never below the gore LOD distance.
        /// Blood and other fluid decals keep the gore LOD distance.
        /// </summary>
        public static float HoleDistance(float viewDistance) => Math.Max(LodDistance, Math.Min(MaxHoleRange, viewDistance));
    }
}
