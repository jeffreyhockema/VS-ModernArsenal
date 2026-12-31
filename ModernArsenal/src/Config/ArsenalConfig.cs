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

        /// <summary>Multiplier on all Modern Arsenal damage (guns, explosives, launchers and the bayonet).</summary>
        public float GlobalDamageMult = 1f;
        /// <summary>Extra multiplier when the target is a player (applied by the firing code).</summary>
        public float PlayerDamageMult = 1f;
        public float HeadshotMult = 1f;
        /// <summary>Extra multiplier on the headshot bonus when the target is a player (final headshot mult = gun mult x HeadshotMult x this, never below 1).</summary>
        public float PlayerHeadshotMult = 1f;
        public bool EnableHeadshots = true;
        /// <summary>v0.5: bullets must strike the creature's posed model, not just its (much larger, axis-aligned) selection box; headshots by the model's head. false = the box rules of 0.4.</summary>
        public bool PreciseHits = true;
        /// <summary>v0.5: with PreciseHits, how far (blocks, 0..0.5) a round may pass beside a model element and still hit it (covers the gap between the server's pose and the client's animation).</summary>
        public float HitForgiveness = DefaultHitForgiveness;
        public const float DefaultHitForgiveness = 0.08f;
        public const float MaxHitForgiveness = 0.5f;
        public bool EnableJamming = true;
        public bool EnableDurability = true;
        /// <summary>Multiplies max shots before wear-out (applied to the durability cost per shot: cost = 1 / DurabilityMult).</summary>
        public float DurabilityMult = 1f;
        public bool NoiseAttractsMobs = true;
        public float NoiseRadiusMult = 1f;
        public float RecoilMult = 1f;
        public float SpreadMult = 1f;
        public float ReloadTimeMult = 1f;

        // --- v06-smallwins ---
        /// <summary>Prey animals (any creature with a vanilla flee behaviour that is not hostile to the shooter) within the noise radius flee from gunfire. Suppressed subsonic shots stay quiet (tiny radius).</summary>
        public bool NoiseScaresAnimals = true;
        /// <summary>A bullet passing within about 1.5 blocks of a creature without hitting it startles it: prey flees, hostile creatures turn towards the shooter (even when suppressed).</summary>
        public bool NearMissStartles = true;
        /// <summary>Crouching steadies the aim: multiplier on hip spread, ADS spread and view-model sway while sneaking on the ground (0.2..1, 1 = off). Crouch-walking keeps half the bonus.</summary>
        public float CrouchSpreadMult = Shared.CrouchAim.DefaultMult;
        /// <summary>Multiplier on all Modern Arsenal damage (guns, explosives, launchers and the bayonet) to boss creatures (Eidolon, Erel, the rare-storm bosses). Default 0.17 since 0.600.0-pre.1 (was 0.5 from the v0.6 integration; see the ConfigVersion 3 migration in <see cref="Sanitize"/>). 1 = as normal; lower = tougher bosses (hardcore: 0.12).</summary>
        public float BossDamageMult = 0.17f;
        // --- end v06-smallwins ---

        // --- v051-startkit ---
        /// <summary>Every player gets a starting kit once, the first time they join the world as a survival player (tracked per player UID in the save game). Rejoining or dying never gives another.</summary>
        public bool StartingKit = true;
        /// <summary>
        /// The kit: { Code, Quantity, Loaded (rounds pre-loaded, guns only), Durability (fraction 0..1) }. v053-worldopts: null (the default) = follow the world
        /// setting "Starter weapon" (Create World screen; default the Marlin 39A (.22 LR) at 50 % durability with 19 rounds in its tube and 100 loose .22 LR).
        /// A list = exactly this kit, whatever the world setting says ([] = nothing). Unknown codes are skipped with one warning, guns in DisabledGuns are
        /// skipped. Files written before 0.600.0-pre.1 that still hold the old default list are moved to null by <see cref="Sanitize"/> (ConfigVersion 3).
        /// </summary>
        [JsonProperty(ObjectCreationHandling = ObjectCreationHandling.Replace)]   // the file's list must replace the default list, not extend it
        public List<StartKitEntry> StartingKitItems = null;
        // --- end v051-startkit ---

        /// <summary>Config schema version. 0 = file written before 0.4 (migrated in <see cref="Sanitize"/>), 2 = 0.500 (test menu default), 3 = 0.600.0-pre.1 (BossDamageMult default 0.17; StartingKitItems null = the world setting) (current).</summary>
        public int ConfigVersion = 0;
        /// <summary>The newest <see cref="ConfigVersion"/>: <see cref="Sanitize"/> leaves every loaded config at this version.</summary>
        public const int CurrentConfigVersion = 3;
        /// <summary>"off" = explosions never break blocks, "material" (default) = soft materials break, stone/ore/metal never (see BlastRules), "all" = vanilla rock blast of the explosive's radius.</summary>
        public string ExplosionBlockDamage = "material";
        /// <summary>Material mode: chests and other containers are never destroyed (default true).</summary>
        public bool ExplosionProtectContainers = true;
        /// <summary>Material mode: chance (0..1) that a destroyed block drops its normal drops; drops are merged into a few stacks.</summary>
        public float ExplosionBlockDropChance = 0.3f;
        /// <summary>Material mode: hard cap on blocks destroyed by one explosion.</summary>
        public int ExplosionMaxBlocks = 220;
        /// <summary>Legacy (before 0.4): true/false switch. Read once from old files, converted by <see cref="Sanitize"/> (true -> "all", false -> the new default "material": an old default file cannot be told from a deliberate false, set "off" to keep blocks intact), never written back.</summary>
        [JsonProperty(NullValueHandling = NullValueHandling.Ignore)]
        public bool? ExplosionsDestroyBlocks;
        public float ExplosionDamageMult = 1f;
        public bool BulletsBreakGlass = true;
        /// <summary>"realistic" (default) = simulated bullets: real muzzle velocity, drop, drag, time of flight, penetration and ricochets; "hitscan" = the pre-0.5 instant shots (safety valve).</summary>
        public string BallisticsMode = BallisticsModes.Realistic;
        /// <summary>Realistic mode: the world wind drifts bullets (only noticeable at long range).</summary>
        public bool BallisticWind = true;
        /// <summary>True when bullets are simulated (BallisticsMode "realistic").</summary>
        [JsonIgnore] public bool RealisticBallistics => BallisticsMode == BallisticsModes.Realistic;
        /// <summary>Ammo types (AP, hollow point, incendiary, slugs). When false only the standard ammo exists: the special recipes are disabled, special rounds are inert and the cycle key does nothing.</summary>
        public bool EnableAmmoTypes = true;
        /// <summary>v0.700: the world setting "Special ammunition" (Create World screen), read by the server and sent with the config packet; not in the file.</summary>
        [JsonIgnore] public bool WorldSpecialAmmo = true;
        /// <summary>v0.700: special ammunition is on in this world: the server option and the world setting both allow it. Use this, not <see cref="EnableAmmoTypes"/>.</summary>
        [JsonIgnore] public bool AmmoTypesOn => EnableAmmoTypes && WorldSpecialAmmo;
        /// <summary>Incendiary rounds set the target on fire (the vanilla burning state). The damage bonus of the round stays either way.</summary>
        public bool IncendiaryIgnites = true;
        public bool FlashbangAffectsMobs = true;
        /// <summary>Handloading: what happens to the spent case of a shot. "inventory" (default) = into existing case stacks (bags, then hotbar), then empty bag slots, else dropped beside the shooter; "ground" = dropped next to the shooter; "off" = no cases.</summary>
        public string CasingRecovery = Shared.CasingRules.ModeInventory;
        /// <summary>Chance per shot (0..1) that the spent case is recovered; the rest are lost or split.</summary>
        public float CasingRecoveryChance = Shared.CasingRules.DefaultChance;
        /// <summary>
        /// Gun ids ("barrett", "rpg7"; "gun-barrett" also works) that cannot be fired on this server. Their crafting recipes are disabled on the
        /// server and, from the synced config, on every client (no output in the grid, not in the handbook's "Created by"); players still see the
        /// item (tooltip says "Disabled by the server"). Applied at start and by /arsenal reloadconfig.
        /// </summary>
        public List<string> DisabledGuns = new List<string>();
        /// <summary>
        /// v052-era: the gun era limit as a year. 0 (default) = follow the world setting "Gun era" chosen at world creation; a year (for example 1945) = guns,
        /// attachments and ammunition that came out later cannot be crafted and are not found or sold, whatever the world setting says; -1 = no limit
        /// whatever the world setting says. Guns that already exist keep working. Read at server start (a change applies on restart).
        /// </summary>
        public int EraLimit = 0;
        /// <summary>
        /// v053-simpleammo: Simple Ammo (class rounds: pistol, rifle, .22, shotgun). 0 (default) = follow the world setting "Simple Ammo" as it was when the world was
        /// created; 1 = on, -1 = off whatever the world says. Rounds already in a world are never converted. Read at server start (a change applies on restart).
        /// </summary>
        public int SimpleAmmo = 0;
        /// <summary>"m4a1": { "damage": 7, "rpm": 750 }. Keys: see FirearmStats.Compute (range, falloffStart and minDamageMult only matter in hitscan mode). A "damage" override is the gun's base damage and is still scaled by GlobalDamageMult.</summary>
        public Dictionary<string, Dictionary<string, float>> GunOverrides = new Dictionary<string, Dictionary<string, float>>();

        /// <summary>
        /// Who may use the test / cheat menu (F8, <c>/arsenal menu</c> and every menu action; all also need the gamemode privilege):
        /// "Off" = nobody, "Creative" = only players currently in creative mode (an admin in survival must switch with
        /// /gamemode first), "Always" = every player with the gamemode privilege, whatever their game mode.
        /// <c>/arsenal kit</c> uses the same gate (<see cref="Debug.TestMenuGate.Check"/>).
        /// </summary>
        public string TestMenuMode = "Always";   // pre-release default: testers get F8 everywhere (still needs the gamemode privilege)

        /// <summary>Legacy (before 0.3): true meant "Creative", false "Off". Read once from old files, converted by <see cref="Sanitize"/>, never written back.</summary>
        [JsonProperty(NullValueHandling = NullValueHandling.Ignore)]
        public bool? EnableTestMenu;

        /// <summary>Rusted guns, corroded ammo and rusted parts appear in vanilla ruin loot vessels (extra rolls, server side).</summary>
        public bool RustedGunLoot = true;
        /// <summary>Scales every rusted-loot chance (0 = none, 1 = default, 2 = twice as likely).</summary>
        public float RustedGunLootMult = 1f;
        /// <summary>v051: extra multiplier for the ammunition part of the ruin loot only (rounds, spent cases, primers in vessels, chests and crates; applied on top of RustedGunLootMult). 0 = no ammo loot, 1 = default.</summary>
        public float RuinAmmoLootMult = 1f;

        // --- v07-bridge ---
        /// <summary>Chance (0..1) that a corroded round (ammocorroded-*, ammo type OLD) misfires: the round is spent, no shot, the gun jams until R clears it. 0 = never, default 0.15. Synced: the client predicts the same roll.</summary>
        public float CorrodedMisfireChance = 0.15f;

        // --- v06-audio ---
        /// <summary>Noise radius (NoiseAggro) multiplier of an unsuppressed shot fired in an enclosed space (cave, tunnel, small room): sound carries further there. 1 = off, 1.4 default, max 4.</summary>
        public float EnclosedNoiseMult = 1.4f;
        /// <summary>Distant gunshot sounds: listeners beyond the near range (about 85 % of the gun sound range) hear a distant variant (dull pop, rolling crack, deep boom) and the audible range grows by DistantRangeMult. Suppressed shots have none.</summary>
        public bool DistantGunshots = true;
        /// <summary>Audible range of the distant variant relative to the close range (1..4, default 2.5; hard cap 320 blocks).</summary>
        public float DistantRangeMult = 2.5f;
        /// <summary>The distant sound arrives after the speed of sound delay (343 m/s: 300 m is 0.9 s).</summary>
        public bool SpeedOfSoundDelay = true;

        // --- v06-bayonet ---
        /// <summary>Bayonet thrust (key V) with a bayonet fitted to a gun. false = the key does nothing; bayonets can still be fitted.</summary>
        public bool EnableBayonet = true;
        /// <summary>Multiplies the damage of a bayonet thrust (item base 4.0 = about a steel spear; players also take PlayerDamageMult).</summary>
        public float BayonetDamageMult = 1f;
        /// <summary>Multiplies the cooldown between thrusts (item base 0.9 s; clamped to 0.25..4).</summary>
        public float BayonetCooldownMult = 1f;
        /// <summary>Multiplies the durability a landed thrust costs the bayonet (0 = bayonets never wear).</summary>
        public float BayonetWearMult = 1f;

        /// <summary>Damage visuals (blood, wounds, dismemberment, gibs). Server flags gate what the server does; each client can only show less. See docs/GORE_ARCHITECTURE.md section 7.</summary>
        public ModernArsenal.Gore.Shared.GoreServerConfig Gore = new ModernArsenal.Gore.Shared.GoreServerConfig();

        // --- v06-holster ---
        /// <summary>Slings and holsters: the draw / stow key works (the gear still stores its gun and pouch contents when off).</summary>
        public bool EnableHolster = true;
        /// <summary>Scales the time until a drawn gun can fire (pistol 0.4 s, long gun 0.8 s; clamped 0..5 where it is used).</summary>
        public float HolsterDrawTimeMult = 1f;

        // --- v06-launchers ---
        /// <summary>40 mm grenade launchers (M79, M203): switch, damage, crater and fuze arming distance. See Launchers/LauncherConfig.cs.</summary>
        public ModernArsenal.Launchers.LauncherConfig Launchers = new ModernArsenal.Launchers.LauncherConfig();

        // --- v06-tripod ---
        /// <summary>M192 tripod for the M249 (Tripod/): on/off, spread and recoil multipliers on the tripod, traverse / elevation limits. Getters clamp (Tripod/TripodConfig.cs).</summary>
        public ModernArsenal.Tripod.TripodConfig Tripod = new ModernArsenal.Tripod.TripodConfig();

        // --- v052-heavy ---
        /// <summary>Bipods of the BAR, the Lewis gun and the M249 set up on a ledge or on the ground (server-decided, Shared/BipodRules.cs).</summary>
        public bool EnableBipods = true;
        /// <summary>Camera recoil while the bipod stands (0..1).</summary>
        public float BipodRecoilMult = Shared.BipodRules.DefaultRecoilMult;
        /// <summary>Gun sway and breathing while the bipod stands (0..1).</summary>
        public float BipodSwayMult = Shared.BipodRules.DefaultSwayMult;
        /// <summary>Hip / aimed spread and bloom while the bipod stands (0.05..1).</summary>
        public float BipodSpreadMult = Shared.BipodRules.DefaultSpreadMult;
        // --- v052-gaps ---
        /// <summary>A bayonet thrust that strikes a block (it never breaks it) costs the bayonet the same durability as a landed stab (times BayonetWearMult). false = block hits are free.</summary>
        public bool BayonetBlockWear = true;

        // Per-side storage: in singleplayer the client config packet must not overwrite the server's own copy.
        private static ArsenalConfig serverCfg = new ArsenalConfig(), clientCfg = new ArsenalConfig();
        private static volatile int clientThreadId = -1;
        private static volatile bool serverInProcess;
        private static ICoreServerAPI serverApi;   // v053-worldopts: the world settings sent with the config packet

        /// <summary>
        /// Never null. The client main thread reads the synced copy, server threads read the loaded one. Dedicated server: no client
        /// thread exists, so the server copy; multiplayer client: no server in process, so the synced copy on every thread.
        /// </summary>
        public static ArsenalConfig Current =>
            Environment.CurrentManagedThreadId == clientThreadId || !serverInProcess ? clientCfg : serverCfg;

        /// <summary>v0.700: the world setting "Special ammunition" (worldconfig.json, on by default) and the mode in effect, server option included, which the clients' handbook reads.</summary>
        public const string SpecialAmmoWorldKey = "maSpecialAmmo", SpecialAmmoActiveKey = "maSpecialAmmoActive";

        private static void SetServer(ArsenalConfig cfg)
        {
            Vintagestory.API.Datastructures.ITreeAttribute world = serverApi?.World?.Config;
            cfg.WorldSpecialAmmo = world?.GetBool(SpecialAmmoWorldKey, true) ?? true;
            world?.SetBool(SpecialAmmoActiveKey, cfg.AmmoTypesOn);
            serverCfg = cfg;
        }
        // review-2026-12: also drop the logger the warnings went to (a stopped server's logger must not be kept) and the recipe tables
        internal static void ServerStopped() { serverInProcess = false; serverCfg = new ArsenalConfig(); serverApi = null; serverDisabledRecipes.Clear(); ConfigSanity.Warn = _ => { }; }
        internal static void ClientStopped() { clientThreadId = -1; clientCfg = new ArsenalConfig(); clientDisabledRecipes.Clear(); EraLimits.ClientView = null; ConfigSanity.Warn = _ => { }; }

        private static readonly HashSet<string> KnownOverrideKeys = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "damage", "rpm", "hipSpread", "adsSpread", "recoilPitch", "recoilYaw", "range", "falloffStart", "adsZoom", "adsTime",
            "noiseRadius", "magSize", "reloadTime", "headshotMult", "minDamageMult", "cycleTime"
        };

        /// <summary>Per-gun override lookup (gunId = "m4a1", key = "damage"); ids and keys are case-insensitive after <see cref="Sanitize"/>.</summary>
        public bool TryGetOverride(string gunId, string key, out float value)
        {
            value = 0f;
            if (GunOverrides == null || gunId == null) return false;
            if (!GunOverrides.TryGetValue(gunId, out var perGun) || perGun == null) return false;
            return perGun.TryGetValue(key, out value);
        }

        /// <summary>Id of the M203 grenade launcher in <see cref="GunOverrides"/> (an attachment, so no gun-m203 item exists).</summary>
        public const string M203OverrideId = "m203";

        /// <summary>
        /// v052-gapfix: override lookup with a fallback id. The M203 fires the M79's round, so it asks for "m203" first and falls back to "m79" per key:
        /// an old "m79" entry keeps applying to the M203 for every key the server did not set under "m203" (set the key under "m203" to split them).
        /// </summary>
        public bool TryGetOverride(string gunId, string fallbackId, string key, out float value)
            => TryGetOverride(gunId, key, out value) || (fallbackId != null && TryGetOverride(fallbackId, key, out value));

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
            // review-2026-12: no ConfigVersion and neither legacy key = a hand-written (or trimmed) file in today's format, not a 0.3 file
            // (every file before 0.4 held ExplosionsDestroyBlocks, which was a plain bool and always written). Its values are the admin's:
            // no migration step may change them.
            if (ConfigVersion < 1 && !ExplosionsDestroyBlocks.HasValue && !EnableTestMenu.HasValue) ConfigVersion = CurrentConfigVersion;
            if (ConfigVersion < 1)
            {
                string was = ExplosionBlockDamage;
                if (ExplosionsDestroyBlocks == true) ExplosionBlockDamage = "all";   // an admin who turned it on keeps the old behaviour
                else ExplosionBlockDamage = "material";                              // false was the 0.3 default: the new default applies
                Migrated("ExplosionsDestroyBlocks " + (ExplosionsDestroyBlocks == true ? "true" : "false") + " (before 0.4)", "ExplosionBlockDamage", was, ExplosionBlockDamage);
                ConfigVersion = 1;
            }
            if (EnableTestMenu.HasValue)   // old files
            {
                string was = TestMenuMode;
                TestMenuMode = EnableTestMenu.Value ? "Creative" : "Off";
                Migrated("EnableTestMenu " + (EnableTestMenu.Value ? "true" : "false") + " (before 0.3)", "TestMenuMode", was, TestMenuMode);
                EnableTestMenu = null;
            }
            if (ConfigVersion < 2)
            {
                // 0.500 pre-release: the test menu is on by default; a file still holding the old default "Creative" follows it
                if (string.Equals(Debug.TestMenuGate.Normalize(TestMenuMode), "Creative", StringComparison.Ordinal))
                {
                    TestMenuMode = "Always";
                    Migrated("TestMenuMode \"Creative\" was the default before 0.500", "TestMenuMode", "Creative", TestMenuMode);
                }
                ConfigVersion = 2;
            }
            if (ConfigVersion < 3)
            {
                // 0.600.0-pre.1: BossDamageMult default 0.5 -> 0.17 (hardcore preset 0.35 -> 0.12). A file still holding exactly an old value follows it;
                // any other (custom) value is kept. Files at version 3 or later are never touched, so 0.5 can be chosen again on purpose.
                if (BossDamageMult == 0.5f || BossDamageMult == 0.35f)
                {
                    float to = BossDamageMult == 0.5f ? 0.17f : 0.12f;
                    ConfigSanity.Warn("[ModernArsenal] Config: BossDamageMult " + ConfigSanity.Show(BossDamageMult) + " was the old default or hardcore value, now " + ConfigSanity.Show(to) + " (guns hit bosses a third as hard). Set it back in ModConfig/modernarsenal.json if you want the old value.");
                    BossDamageMult = to;
                }
                // v053-worldopts: the old default kit list (the Marlin 39A, 19 loaded, 100 loose) becomes null = follow the world setting "Starter weapon",
                // whose default is the same kit. A changed list is the admin's choice and stays (it wins over the world setting).
                if (StartKit.IsOldDefault(StartingKitItems))
                {
                    StartingKitItems = null;
                    ConfigSanity.Warn("[ModernArsenal] Config: StartingKitItems held the old default kit; now null (follows the world setting \"Starter weapon\", whose default is the same kit).");   // review-2026-12
                }
                ConfigVersion = 3;
            }
            ExplosionsDestroyBlocks = null;
            // v06r-config: NaN / Infinity / negative -> default, then clamp (one table, one warning per corrected key). review-2026-12: the second
            // clamps that followed for ExplosionMaxBlocks, RustedGunLootMult, HitForgiveness, Enclosed/DistantRangeMult, CasingRecoveryChance,
            // CrouchSpreadMult and BossDamageMult were removed: their schema rows have the same ranges (ConfigV06rTests checks the rows).
            ConfigSchema.Apply(this, "");
            ExplosionBlockDamage = Explosives.BlastRules.NormalizeMode(ExplosionBlockDamage);
            ExplosionBlockDropChance = Explosives.BlastRules.DropChance(ExplosionBlockDropChance);
            if (DisabledGuns == null) DisabledGuns = new List<string>();
            if (StartingKitItems != null) StartingKitItems = StartKit.Sanitize(StartingKitItems, ConfigSanity.Warn);   // v051-startkit; v053-worldopts: null = the world setting
            // v06r-config (UI-1): an unknown value means Off (fail closed) with a warning; a missing/null value is the default
            if (TestMenuMode == null) TestMenuMode = new ArsenalConfig().TestMenuMode;
            else if (!Debug.TestMenuGate.IsKnown(TestMenuMode)) ConfigSanity.Warn("[ModernArsenal] Config: TestMenuMode \"" + TestMenuMode + "\" is not Off, Creative or Always; using Off.");
            TestMenuMode = Debug.TestMenuGate.Normalize(TestMenuMode);
            Gore =(Gore ?? new ModernArsenal.Gore.Shared.GoreServerConfig()).Sanitize();
            Launchers = (Launchers ?? new ModernArsenal.Launchers.LauncherConfig()).Sanitize();   // v06-launchers
            CasingRecovery = CasingRules.NormalizeMode(CasingRecovery);
            BallisticsMode = BallisticsModes.Normalize(BallisticsMode);
            var fixedOv = new Dictionary<string, Dictionary<string, float>>(StringComparer.OrdinalIgnoreCase);
            if (GunOverrides != null)
            {
                foreach (var gun in GunOverrides)
                {
                    if (gun.Key == null || gun.Value == null) continue;
                    string id = gun.Key.Trim();
                    if (id.StartsWith(ArsenalIds.GunCodePrefix, StringComparison.OrdinalIgnoreCase)) id = id.Substring(ArsenalIds.GunCodePrefix.Length);
                    var keys = new Dictionary<string, float>(StringComparer.OrdinalIgnoreCase);
                    foreach (var kv in gun.Value)
                    {
                        if (kv.Key == null) continue;
                        string ok = kv.Key.Trim();
                        string name = "GunOverrides." + id + "." + ok;
                        if (!KnownOverrideKeys.Contains(ok)) ConfigSanity.Warn("[ModernArsenal] " + name + ": unknown key (ignored). Valid keys: " + string.Join(", ", KnownOverrideKeys));   // v06r-config
                        if (!ConfigSanity.IsFinite(kv.Value)) { ConfigSanity.Report(name, ConfigSanity.Show(kv.Value), ">= 0", "(override removed)"); continue; }   // no default exists: drop it
                        float min = string.Equals(ok, "rpm", StringComparison.OrdinalIgnoreCase) ? 1f : 0f;
                        keys[ok] = kv.Value < min ? Floored(name, kv.Value, min) : kv.Value;
                    }
                    fixedOv[id] = keys;
                }
            }
            GunOverrides = fixedOv;
            return this;
        }

        /// <summary>review-2026-12: every value a migration step changes is logged (once: the migrated file is saved at the new version).</summary>
        private static void Migrated(string why, string key, string was, string now)
        {
            if (string.Equals(was, now, StringComparison.Ordinal)) return;
            ConfigSanity.Warn("[ModernArsenal] Config: " + why + ": " + key + " \"" + was + "\" is now \"" + now + "\". Set it back in ModConfig/" + FileName + " if you want the old value.");
        }

        private static float Floored(string name, float was, float now) { ConfigSanity.Report(name, ConfigSanity.Show(was), ">= " + ConfigSanity.Show(now), ConfigSanity.Show(now)); return now; }

        /// <summary>Logs (once per load) unknown gun ids; unknown keys and bad values are reported by <see cref="Sanitize"/>. Server side; needs the loaded items.</summary>
        internal void ValidateOverrides(ICoreServerAPI sapi)
        {
            if (GunOverrides == null || GunOverrides.Count == 0) return;
            foreach (var gun in GunOverrides)
            {
                if (!string.Equals(gun.Key, M203OverrideId, StringComparison.OrdinalIgnoreCase) && sapi.World.GetItem(new AssetLocation(ArsenalIds.ModId, ArsenalIds.GunCodePrefix + gun.Key.ToLowerInvariant())) == null)
                    sapi.Logger.Warning("[ModernArsenal] GunOverrides: unknown gun \"{0}\" (ignored)", gun.Key);
            }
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
            serverInProcess = true;
            serverApi = sapi;
            ConfigSanity.Warn = m => sapi.Logger.Warning("{0}", m);   // v06r-config
            SetServer(cfg.Sanitize());

            // Always re-save after a successful load: options added by newer versions appear in existing files, user values are kept.
            // A file that failed to parse is never overwritten.
            if (!parseFailed) SaveCurrent(sapi);

            IServerNetworkChannel channel = sapi.Network.GetChannel(ArsenalIds.ChannelConfig);
            sapi.Event.PlayerNowPlaying += player => SendTo(channel, player);
            // recipes exist once the game is loaded and are synced to players when they join
            sapi.Event.ServerRunPhase(EnumServerRunPhase.GameReady, () => { ApplyDisabledRecipes(sapi); serverCfg.ValidateOverrides(sapi); });
        }

        private static void SaveCurrent(ICoreServerAPI sapi)
        {
            try { sapi.StoreModConfig(serverCfg, FileName); }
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

            ConfigSanity.Warn = m => sapi.Logger.Warning("{0}", m);   // v06r-config
            SetServer(cfg.Sanitize());
            SaveCurrent(sapi);
            serverCfg.ValidateOverrides(sapi);
            ApplyDisabledRecipes(sapi);
            Restoration.RealWorldLoot.Apply(sapi);   // the world config keys of the loot for Real World's ruins
            foreach (IPlayer p in sapi.World.AllOnlinePlayers) if (p is IServerPlayer) playersNotified++;
            BroadcastToAll(sapi);
            return null;
        }

        // review-2026-12: the grid recipes this code disabled, per side, with their ShowInCreatedBy before (reference keys). Only these are ever
        // re-enabled, so an "enabled": false from another mod or a patch on one of our recipes stays. Each table is touched on its side's main thread.
        private static readonly Dictionary<GridRecipe, bool> serverDisabledRecipes = new Dictionary<GridRecipe, bool>(ReferenceEqualityComparer.Instance);
        private static readonly Dictionary<GridRecipe, bool> clientDisabledRecipes = new Dictionary<GridRecipe, bool>(ReferenceEqualityComparer.Instance);

        /// <summary>Disables (or re-enables) the grid recipe of every gun listed in DisabledGuns, and of every special ammo type when ammo types are off. Server side; only our own recipes are touched.</summary>
        internal static void ApplyDisabledRecipes(ICoreServerAPI sapi)
        {
            try { ApplyDisabledRecipes(sapi.World.GridRecipes, serverCfg, serverDisabledRecipes, hideInHandbook: false); }
            catch (Exception e) { sapi.Logger.Warning("[ModernArsenal] Could not update disabled gun recipes: {0}", e.Message); }
        }

        /// <summary>
        /// review-2026-12: <see cref="GridRecipe.Enabled"/> is not part of the recipe packet (RecipeBase.ToBytes), and the crafting grid matches
        /// recipes on the client too (InventoryCraftingGrid.FindMatchingRecipe skips only disabled ones). So the client applies the same pass
        /// with the synced config, or a disabled gun shows in the output slot and in the handbook's "Created by". Only the client hides the recipe
        /// in the handbook (ShowInCreatedBy is in the packet: hidden on the server, a later re-enable could not tell the client the original).
        /// </summary>
        internal static void ApplyDisabledRecipes(IEnumerable<GridRecipe> recipes, ArsenalConfig cfg, Dictionary<GridRecipe, bool> disabledByUs, bool hideInHandbook)
        {
            if (recipes == null || cfg == null) return;
            foreach (GridRecipe r in recipes)
            {
                if (r == null) continue;
                bool want = DisablesRecipeFor(cfg, r.Output?.Code);
                bool ours = disabledByUs.TryGetValue(r, out bool showWas);
                if (want && !ours)
                {
                    if (!r.Enabled) continue;   // already off by someone else's choice: never ours to turn back on
                    disabledByUs[r] = r.ShowInCreatedBy;
                    r.Enabled = false;
                    if (hideInHandbook) r.ShowInCreatedBy = false;
                }
                else if (!want && ours)
                {
                    r.Enabled = true;
                    r.ShowInCreatedBy = showWas;
                    disabledByUs.Remove(r);
                }
            }
        }

        /// <summary>True when <paramref name="cfg"/> disables the recipe making <paramref name="output"/>: one of our guns in DisabledGuns, or a special round while ammo types are off.</summary>
        internal static bool DisablesRecipeFor(ArsenalConfig cfg, AssetLocation output)
        {
            if (output == null || output.Domain != ArsenalIds.ModId || output.Path == null) return false;
            if (output.Path.StartsWith(ArsenalIds.GunCodePrefix, StringComparison.Ordinal)) return cfg.IsGunDisabled(output.Path.Substring(ArsenalIds.GunCodePrefix.Length));
            return !cfg.AmmoTypesOn && IsSpecialAmmoCode(output.Path);
        }

        /// <summary>"ammo-556-ap" is special ammo, "ammo-556" is the standard round (the caliber part never contains a dash).</summary>
        internal static bool IsSpecialAmmoCode(string path) => path.StartsWith("ammo-", StringComparison.Ordinal) && path.IndexOf('-', "ammo-".Length) > 0;

        internal static void StartClientSide(ICoreClientAPI capi)
        {
            clientThreadId = Environment.CurrentManagedThreadId;
            clientCfg = new ArsenalConfig();   // no stale config from the previous server
            ArsenalClientConfig.WorldArmsStyle = ArsenalClientConfig.DefaultWorldArmsStyle;   // v053-worldopts: until this server's packet says otherwise
            SimpleAmmoRules.ClientView = null;   // v053-simpleammo: nor its ammo mode
            EraLimits.ClientView = null;   // review-2026-12: nor its gun era (EraSystem, which clears it on dispose, is server-only)
            clientDisabledRecipes.Clear();   // review-2026-12: this world's recipes are new objects
            capi.Network.GetChannel(ArsenalIds.ChannelConfig).SetMessageHandler<ConfigSyncPacket>(packet =>
            {
                try
                {
                    ArsenalConfig received = JsonConvert.DeserializeObject<ArsenalConfig>(packet.Json ?? "{}");
                    if (received != null)
                    {
                        received.WorldSpecialAmmo = !packet.NoSpecialAmmo;   // v0.700
                        clientCfg = received.Sanitize();
                        ApplyDisabledRecipes(capi.World.GridRecipes, clientCfg, clientDisabledRecipes, hideInHandbook: true);   // review-2026-12
                    }
                    EraSystem.SetClientCap(capi, packet.EraCap);   // v052-era
                    ArsenalClientConfig.WorldArmsStyle = ArsenalClientConfig.WorldStyleOf(packet.FpArmsDefault);   // v053-worldopts
                    SimpleAmmoSystem.SetClientMode(capi, packet.SimpleAmmo);   // v053-simpleammo
                }
                catch (Exception e)
                {
                    capi.Logger.Error("[ModernArsenal] Bad config packet: {0}", e.Message);
                }
            });
        }

        private static void SendTo(IServerNetworkChannel channel, IServerPlayer player)
        {
            channel.SendPacket(new ConfigSyncPacket { Json = JsonConvert.SerializeObject(serverCfg), EraCap = EraLimits.Current?.Cap ?? 0, FpArmsDefault = WorldArmsDefault(), SimpleAmmo = SimpleAmmoRules.Current?.Enabled == true, NoSpecialAmmo = !serverCfg.WorldSpecialAmmo }, player);
        }

        /// <summary>v053-worldopts: the world setting "First-person arms" (maFpArms: native / gloved), the default of every player whose FpArmsStyle is "world".</summary>
        internal static string WorldArmsDefault()
        {
            try { return ArsenalClientConfig.WorldStyleOf(serverApi?.World?.Config?.GetString(ArsenalClientConfig.WorldArmsKey, ArsenalClientConfig.DefaultWorldArmsStyle)); }
            catch (Exception) { return ArsenalClientConfig.DefaultWorldArmsStyle; }
        }

        /// <summary>Re-sends the current config to all online players (used by /arsenal reloadconfig).</summary>
        public static void BroadcastToAll(ICoreServerAPI sapi)
        {
            IServerNetworkChannel channel = sapi.Network.GetChannel(ArsenalIds.ChannelConfig);
            foreach (IPlayer p in sapi.World.AllOnlinePlayers)
            {
                if (p is IServerPlayer sp && sp.ConnectionState == EnumClientState.Playing) SendTo(channel, sp);   // v06-reliability: joining players get it on PlayerNowPlaying
            }
        }
    }

    [ProtoContract]
    public class ConfigSyncPacket
    {
        [ProtoMember(1)]
        public string Json;
        /// <summary>v052-era: the effective gun era cap of the server (0 = no limit), for tooltips and the bench.</summary>
        [ProtoMember(2)]
        public int EraCap;
        /// <summary>v053-worldopts: the world setting "First-person arms" ("native" / "gloved"), followed by clients whose FpArmsStyle is "world". Null from an older server = native.</summary>
        [ProtoMember(3)]
        public string FpArmsDefault;
        /// <summary>v053-simpleammo: the server plays a Simple Ammo world (class rounds), for the guns' accepted ammo, the HUD and the tooltips.</summary>
        [ProtoMember(4)]
        public bool SimpleAmmo;
        /// <summary>v0.700: the world setting "Special ammunition" is off.</summary>
        [ProtoMember(5)]
        public bool NoSpecialAmmo;
    }
}
