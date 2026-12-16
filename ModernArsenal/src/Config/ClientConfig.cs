using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Reflection;
using Vintagestory.API.Client;
using Vintagestory.API.Config;
using Vintagestory.API.MathTools;
using ModernArsenal.Shared;

namespace ModernArsenal.Config
{
    /// <summary>
    /// The ONE per-player client config: <c>ModConfig/modernarsenal-client.json</c> (never synced, never authoritative).
    /// Everything here is cosmetic / ergonomic. Camera recoil is deliberately NOT an option: aim is client-authoritative, so a
    /// client-side recoil reduction would be a PvP advantage (recoil stays server-side, <c>RecoilMult</c>).
    /// Loaded when the client starts, re-saved after every successful load (new keys appear in old files; a file that fails to
    /// parse is never overwritten), hot-reloaded when the file changes on disk (ConfigLib's settings screen writes it) and
    /// editable in game with <c>.maconfig</c>. Field names are the JSON keys (the flash keys keep their original names).
    /// </summary>
    public class ArsenalClientConfig
    {
        public const string FileName = "modernarsenal-client.json";

        // ---- aiming
        /// <summary>Multiplier on the mouse sensitivity while aiming (0.2..3).</summary>
        public float AdsSensitivityMult = 1f;
        /// <summary>1 = sensitivity falls in proportion to the zoom (true magnification); 0 = the same turn speed at any zoom (0..1.5).</summary>
        public float AdsSensitivityExponent = 1f;
        /// <summary>false: hold the right mouse button to aim; true: press once to aim, again to stop.</summary>
        public bool AdsToggle = false;

        /// <summary>Strength of the aim-down-sights FOV zoom (0..1): 0 = no zoom at all, 1 = the full magnification. Applies to iron sights, red dots and optics.</summary>
        public float AdsZoomStrength = 1f;
        /// <summary>true (default): guns with a real scope (scope overlay: snipers, scoped rifles) keep their full zoom whatever AdsZoomStrength says. false: scopes follow AdsZoomStrength too (with a mild 1.25x floor so the overlay still makes sense).</summary>
        public bool ScopeZoomAlways = true;
        /// <summary>true (default): after a shot with a full-screen scope the view comes off the scope while the bolt (lever, pump) is worked, so the first-person cycle is visible, then settles back into the scope. false: the scope stays up.</summary>
        public bool ScopeBoltCycleOffScope = true;

        // ---- first-person view model
        /// <summary>Walk bob intensity of the first-person gun (0 = off, 1 = default).</summary>
        public float ViewModelBob = 1f;
        /// <summary>Mouse-look sway and breathing intensity of the first-person gun (0 = off, 1 = default).</summary>
        public float ViewModelSway = 1f;
        /// <summary>View-model field of view in degrees (30..90); 0 = the default from viewmodel.json. Larger = the gun looks smaller and further.</summary>
        public float ViewModelFov = 0f;
        /// <summary>Keep the vanilla first-person hands / off-hand items visible while a gun is held (they do not follow the gun).</summary>
        public bool KeepFpHands = false;
        /// <summary>v052-nativearms: look of the first-person arms that hold the gun. "native": Vintage Story's own blocky arms
        /// wearing your character's skin and clothes; "gloved": the tactical gloved arms with fingers. v053-worldopts: "world" (default) follows the
        /// world setting "First-person arms" (sent by the server, native unless the world says gloved). KeepFpHands overrides all of them.</summary>
        public string FpArmsStyle = StyleWorld;
        public const string StyleWorld = "world", StyleNative = "native", StyleGloved = "gloved";
        /// <summary>The allowed <see cref="FpArmsStyle"/> values (the settings dropdown, ConfigLib and <c>.maconfig set</c>).</summary>
        public static readonly string[] FpArmsStyles = { StyleWorld, StyleNative, StyleGloved };
        /// <summary>True unless the effective style (<see cref="ResolveArmsStyle"/>) is "gloved".</summary>
        [Newtonsoft.Json.JsonIgnore]
        public bool NativeArms => ResolveArmsStyle(FpArmsStyle, WorldArmsStyle) != StyleGloved;

        /// <summary>
        /// v053-worldopts: version of this file's format. 0 = written before 0.600.0-pre.1 (FpArmsStyle "native" there was the default, so it is moved to "world" once,
        /// see <see cref="Migrate"/>); 1 = current. A property, not a field, so it is no setting (.maconfig, the settings window and ConfigLib skip it).
        /// </summary>
        [Newtonsoft.Json.JsonProperty]
        public int ConfigVersion { get; set; }
        public const int CurrentConfigVersion = 1;

        // ---- v053-worldopts: the world's default arm style
        /// <summary>The world setting code (worldconfig.json).</summary>
        public const string WorldArmsKey = "maFpArms";
        public const string DefaultWorldArmsStyle = StyleNative;
        /// <summary>The world's arm style from the server's config packet ("native" / "gloved"); native until a packet arrives.</summary>
        public static string WorldArmsStyle { get; set; } = DefaultWorldArmsStyle;

        /// <summary>A world value as an arm style: "gloved" (any case) is gloved, everything else (null from an older server, a typo) is native.</summary>
        public static string WorldStyleOf(string v) => string.Equals(v?.Trim(), StyleGloved, StringComparison.OrdinalIgnoreCase) ? StyleGloved : StyleNative;

        /// <summary>The style drawn: the player's own choice (native / gloved) wins; "world" (or anything unknown) follows the world's style.</summary>
        public static string ResolveArmsStyle(string setting, string world)
        {
            string s = setting?.Trim().ToLowerInvariant();
            if (s == StyleNative || s == StyleGloved) return s;
            return WorldStyleOf(world);
        }

        /// <summary>
        /// v053-worldopts: brings a file of an older version up to date. Before 0.600.0-pre.1 "native" was the default of FpArmsStyle and the file is re-saved on every
        /// load, so a stored "native" cannot be told from a choice: it becomes "world" (which still draws native arms unless the world says gloved).
        /// "gloved" was never the default and is kept. Returns true when something changed. Only run on the startup load (a file another tool rewrote
        /// without the ConfigVersion key is not migrated again).
        /// </summary>
        public bool Migrate()
        {
            if (ConfigVersion >= CurrentConfigVersion) return false;
            if (string.Equals(FpArmsStyle?.Trim(), StyleNative, StringComparison.OrdinalIgnoreCase)) FpArmsStyle = StyleWorld;
            ConfigVersion = CurrentConfigVersion;
            return true;
        }

        // ---- effects / audio
        /// <summary>Muzzle flash strength (0..1): sprite size and brightness plus the dynamic light. 0 disables the flash and its light (photosensitivity).</summary>
        public float MuzzleFlashIntensity = 1f;
        /// <summary>Volume of every Modern Arsenal gun sound (0..1): shots (yours and other players'), reloads, hit ticks.</summary>
        public float WeaponVolume = 1f;
        /// <summary>v051-loud: extra volume (0..1) of gunshots and explosions only (fire, suppressed and distant shots, grenades, rockets, flashbangs), on top of
        /// <see cref="WeaponVolume"/>; reloads and handling keep their level. Lets a player turn the (now full-scale) shots down without touching the game volume.</summary>
        public float GunshotVolume = 1f;
        /// <summary>Developer commands (.mavm view-model tuning). Also enabled by the environment variable MA_DEV=1.</summary>
        public bool DevTools = false;

        // --- v06-audio ---
        /// <summary>Ear ringing after loud unsuppressed shots in enclosed spaces (first shots only; you get used to it). Yours and shots fired close to you.</summary>
        public bool EarRinging = true;
        /// <summary>Volume of the ear-ringing tone (0..1).</summary>
        public float EarRingingVolume = 0.5f;
        /// <summary>Briefly muffle the other game sounds while the ears ring (and after a flashbang). Per-sound filter, nothing persistent.</summary>
        public bool MuffleAudio = true;
        /// <summary>Play the distant gunshot variants (and their speed-of-sound delay) for far shots; off = the close sound only, as before 0.6.</summary>
        public bool DistantGunshotSounds = true;

        /// <summary>Developer client commands (.mavm, .madecals, .magore, .mawounds) are only registered when this is true (DevTools or MA_DEV=1).</summary>
        public static bool DevCommandsEnabled => (Current != null && Current.DevTools) || Environment.GetEnvironmentVariable("MA_DEV") == "1";

        // ---- hit feedback
        public bool HitmarkerEnabled = true;
        public float HitmarkerVolume = 0.6f;
        public float HitmarkerScale = 1f;
        public bool KillSoundEnabled = true;
        public float KillSoundVolume = 0.9f;
        public bool HeadshotSoundEnabled = true;
        public float HeadshotSoundVolume = 0.8f;

        // ---- ammo HUD
        /// <summary>0 = bottom right, 1 = bottom left, 2 = top right, 3 = top left.</summary>
        public int HudCorner = 0;
        /// <summary>Extra offset in GUI pixels, moving the panel away from its corner (positive = further inwards).</summary>
        public int HudOffsetX = 0;
        public int HudOffsetY = 0;
        /// <summary>Panel scale (0.6..2).</summary>
        public float HudScale = 1f;
        /// <summary>Dark box behind the ammo display. Off by default: at hip the box covered the gun's receiver, so the text is outlined instead.</summary>
        public bool HudBackground = false;
        /// <summary>false (default): the HUD and in-game notices use icons, tints and sounds instead of sentences (jam, empty, fire mode, broken) and only one short first-use hint is shown. true: the full wording (status line, mode name, toasts, all tips).</summary>
        public bool HudTextFull = false;

        // ---- flashbang accessibility (original keys, kept compatible)
        /// <summary>Highest overlay opacity (0.05..1). Lower it to keep flashbangs from whiting the screen out completely.</summary>
        public float FlashMaxOpacity = 0.95f;
        /// <summary>Grey overlay (60 %) with a longer, gentler fade instead of pure white.</summary>
        public bool ReducedFlash = false;

        // ---- v06-smallwins
        /// <summary>Scales every camera shake Modern Arsenal causes (rocket backblast, nearby explosions, flashbang), 0..1; 0 = off. Not gun recoil (server-controlled).</summary>
        public float CameraShakeIntensity = 1f;

        // ---- gore (damage visuals; the server config can only cap these, never raise them, see docs/GORE_ARCHITECTURE.md section 7)
        /// <summary>0 = off (no blood, no wounds, no severed parts), 1 = reduced, 2 = full.</summary>
        public int GoreLevel = 2;
        /// <summary>Blood flecks on the first-person gun and the scope lens after a point-blank kill (needs GoreLevel 2).</summary>
        public bool BloodOnGun = true;
        /// <summary>Your own cap of decals (splats, wounds, bullet holes) shown at once.</summary>
        public int MaxDecalsClient = 200;
        /// <summary>Seconds a decal stays before it fades (the server value is the ceiling).</summary>
        public float DecalLifetimeClient = 60f;
        /// <summary>Gore effects and wounds are skipped beyond this distance (blocks).</summary>
        public float GoreLodDistance = 64f;
        public bool ShowWoundsOnPlayers = true;
        /// <summary>Bullet holes and scorch marks on blocks (not gore: also shown at GoreLevel 0).</summary>
        public bool BulletHoles = true;

        // --- v06r-config ---
        /// <summary>Accessibility: a small, brief HUD cue (a click mark beside the ammo counter) whenever the game answers with a sound only: a jam, an empty-magazine click, an unavailable choice. Off by default.</summary>
        public bool VisualSoundCues = false;

        // --- v06-feedback ---
        /// <summary>Soft round smoke and dust (muzzle, rocket trail, impacts) from our own billboard renderer. false: the old vanilla quad particles.</summary>
        public bool SoftSmoke = true;
        /// <summary>Dust / chips / splash puffs at bullet impacts that grow and linger with distance, so a miss at 200 m shows in a scope.</summary>
        public bool ImpactPuffs = true;
        /// <summary>Volume (0..1) of the quiet thud of your bullet striking a creature when the gore system plays no hit sound itself. 0 = off.</summary>
        public float BodyHitSoundVolume = 0.5f;

        // --- v052-world ---
        /// <summary>The muzzle blast kicks up dust, snow, grass bits or spray when the muzzle is within about 1.2 m of the ground, and the RPG-7 throws a cloud from the ground behind the shooter.</summary>
        public bool MuzzleBlastDust = true;
        /// <summary>Shots you hear echo off cliffs, hillsides and big structures within 300 m, delayed by the distance (none in caves, which have their own reverb).</summary>
        public bool TerrainEchoes = true;
        // ---- v052-underfire
        /// <summary>Bullets striking a block within 3 m of you throw a few fragments toward you and add a close snap.</summary>
        public bool CloseImpactEffects = true;
        /// <summary>Ejected cases and hulls ring, tick, thud or plop by the block they land on (off: the single old tinkle).</summary>
        public bool BrassSurfaceSounds = true;
        // --- v052-heavy ---
        /// <summary>Thin smoke wisps rising from a hot barrel for a few seconds after sustained fire (every gun, own and other players').</summary>
        public bool BarrelSmoke = true;
        // --- v052-gaps ---
        /// <summary>A bayonet thrust that meets a block: a thud (wood, soil) or a scrape with a few sparks (stone, metal), plus chips of the block. Off: silent, no particles.</summary>
        public bool BayonetImpactFx = true;

        // ------------------------------------------------------------------ runtime

        /// <summary>The active settings; never null (defaults until <see cref="Load"/> ran or when the file is unreadable).</summary>
        public static ArsenalClientConfig Current { get; private set; } = new ArsenalClientConfig();
        /// <summary>Bumped on every (re)load / change so consumers (HUD) can cheaply detect a change.</summary>
        public static int Version { get; private set; }

        private static long lastWrite;

        private static readonly ArsenalClientConfig Fresh = new ArsenalClientConfig();
        private static float S(string name, float v, float lo, float hi, float def) => ConfigSanity.Float(name, v, lo, hi, def, false);
        private static float FovBelowMin(float v) { if (v > 0f) ConfigSanity.Report(nameof(ViewModelFov), ConfigSanity.Show(v), "0 or 30..90", "0"); return 0f; }

        /// <summary>v06r-config: floats go through <see cref="ConfigSanity"/> (NaN / Infinity -> default, clamp, one warning per corrected key).</summary>
        public void Clamp()
        {
            AdsSensitivityMult = S(nameof(AdsSensitivityMult), AdsSensitivityMult, 0.2f, 3f, Fresh.AdsSensitivityMult);
            AdsSensitivityExponent = S(nameof(AdsSensitivityExponent), AdsSensitivityExponent, 0f, 1.5f, Fresh.AdsSensitivityExponent);
            AdsZoomStrength = S(nameof(AdsZoomStrength), AdsZoomStrength, 0f, 1f, Fresh.AdsZoomStrength);
            MuzzleFlashIntensity = S(nameof(MuzzleFlashIntensity), MuzzleFlashIntensity, 0f, 1f, Fresh.MuzzleFlashIntensity);
            WeaponVolume = S(nameof(WeaponVolume), WeaponVolume, 0f, 1f, Fresh.WeaponVolume);
            GunshotVolume = S(nameof(GunshotVolume), GunshotVolume, 0f, 1f, Fresh.GunshotVolume);   // v051-loud
            EarRingingVolume = S(nameof(EarRingingVolume), EarRingingVolume, 0f, 1f, Fresh.EarRingingVolume);   // v06-audio
            ViewModelBob = S(nameof(ViewModelBob), ViewModelBob, 0f, 1f, Fresh.ViewModelBob);
            ViewModelSway = S(nameof(ViewModelSway), ViewModelSway, 0f, 1f, Fresh.ViewModelSway);
            ViewModelFov = !ConfigSanity.IsFinite(ViewModelFov) || ViewModelFov >= 30f ? S(nameof(ViewModelFov), ViewModelFov, 30f, 90f, 0f) : FovBelowMin(ViewModelFov);   // 0 = default; 1..29 also means default (the controls run 0..90, ConfigLib included)
            HitmarkerVolume = S(nameof(HitmarkerVolume), HitmarkerVolume, 0f, 1f, Fresh.HitmarkerVolume);
            HitmarkerScale = S(nameof(HitmarkerScale), HitmarkerScale, 0.5f, 3f, Fresh.HitmarkerScale);
            KillSoundVolume = S(nameof(KillSoundVolume), KillSoundVolume, 0f, 1f, Fresh.KillSoundVolume);
            HeadshotSoundVolume = S(nameof(HeadshotSoundVolume), HeadshotSoundVolume, 0f, 1f, Fresh.HeadshotSoundVolume);
            BodyHitSoundVolume = S(nameof(BodyHitSoundVolume), BodyHitSoundVolume, 0f, 1f, Fresh.BodyHitSoundVolume);   // v06-feedback
            HudCorner = GameMath.Clamp(HudCorner, 0, 3);
            HudOffsetX = GameMath.Clamp(HudOffsetX, -2000, 2000);
            HudOffsetY = GameMath.Clamp(HudOffsetY, -2000, 2000);
            HudScale = S(nameof(HudScale), HudScale, 0.6f, 2f, Fresh.HudScale);
            FlashMaxOpacity = S(nameof(FlashMaxOpacity), FlashMaxOpacity, 0.05f, 1f, Fresh.FlashMaxOpacity);
            CameraShakeIntensity = S(nameof(CameraShakeIntensity), CameraShakeIntensity, 0f, 1f, Fresh.CameraShakeIntensity);   // v06-smallwins
            GoreLevel = GameMath.Clamp(GoreLevel, 0, 2);
            MaxDecalsClient = GameMath.Clamp(MaxDecalsClient, 0, 2000);
            DecalLifetimeClient = S(nameof(DecalLifetimeClient), DecalLifetimeClient, 1f, 3600f, Fresh.DecalLifetimeClient);
            GoreLodDistance = S(nameof(GoreLodDistance), GoreLodDistance, 8f, 256f, Fresh.GoreLodDistance);
            FpArmsStyle = StyleOf(FpArmsStyle);   // v052-nativearms
        }

        /// <summary>v052-nativearms: an allowed <see cref="FpArmsStyles"/> value (case-insensitive); anything else becomes the default "world" (one warning).</summary>
        private static string StyleOf(string v)
        {
            foreach (string s in FpArmsStyles) if (string.Equals(s, v?.Trim(), StringComparison.OrdinalIgnoreCase)) return s;
            ConfigSanity.Report(nameof(FpArmsStyle), v ?? "null", string.Join(" / ", FpArmsStyles), Fresh.FpArmsStyle);
            return Fresh.FpArmsStyle;
        }

        private static string PathOf(ICoreClientAPI capi) => Path.Combine(GamePaths.ModConfig, FileName);

        /// <summary>Loads the file (creating it with defaults when missing) and re-saves it so new keys appear. Never throws.</summary>
        public static void Load(ICoreClientAPI capi)
        {
            bool ok = true;
            ArsenalClientConfig c = null;
            try { c = capi.LoadModConfig<ArsenalClientConfig>(FileName); }
            catch (Exception e)
            {
                ok = false;
                capi.Logger.Warning("[ModernArsenal] {0} could not be read ({1}); using defaults and leaving the file untouched.", FileName, e.Message);
            }
            if (c == null) c = new ArsenalClientConfig();
            ConfigSanity.Warn = m => capi.Logger.Warning("{0}", m);   // v06r-config
            string before = c.FpArmsStyle;
            if (c.Migrate() && !string.Equals(before, c.FpArmsStyle, StringComparison.Ordinal))   // v053-worldopts
                capi.Logger.Notification("[ModernArsenal] {0}: FpArmsStyle \"{1}\" was the old default and now follows the world setting (\"world\"); set it to native or gloved to choose your own.", FileName, before);
            c.Clamp();
            Current = c;
            Version++;
            if (ok) Save(capi);
            Touch(capi);
        }

        public static void Save(ICoreClientAPI capi)
        {
            try { capi.StoreModConfig(Current, FileName); }
            catch (Exception e) { capi.Logger.Warning("[ModernArsenal] Could not save {0}: {1}", FileName, e.Message); }
            Touch(capi);
        }

        private static void Touch(ICoreClientAPI capi)
        {
            try { string p = PathOf(capi); lastWrite = File.Exists(p) ? File.GetLastWriteTimeUtc(p).Ticks : 0; } catch (Exception) { }
        }

        /// <summary>Called from a slow tick: reloads when something else (ConfigLib, a text editor) changed the file.</summary>
        public static void ReloadIfChanged(ICoreClientAPI capi)
        {
            long t;
            try { string p = PathOf(capi); t = File.Exists(p) ? File.GetLastWriteTimeUtc(p).Ticks : 0; } catch (Exception) { return; }
            if (t == 0 || t == lastWrite) return;
            lastWrite = t;
            ArsenalClientConfig c;
            try { c = capi.LoadModConfig<ArsenalClientConfig>(FileName); } catch (Exception) { return; }   // half-written file: try again next tick
            if (c == null) return;
            if (c.ConfigVersion < Current.ConfigVersion) c.ConfigVersion = Current.ConfigVersion;   // v053-worldopts: a rewrite that dropped the key is not migrated again
            c.Clamp();
            Current = c;
            Version++;
        }

        // ------------------------------------------------------------------ .maconfig helpers

        private static readonly string[] CornerNames = { "bottomright", "bottomleft", "topright", "topleft" };

        public static IEnumerable<FieldInfo> Keys()
        {
            foreach (FieldInfo f in typeof(ArsenalClientConfig).GetFields(BindingFlags.Public | BindingFlags.Instance)) yield return f;
        }

        public static FieldInfo FindKey(string key)
        {
            foreach (FieldInfo f in Keys()) if (string.Equals(f.Name, key, StringComparison.OrdinalIgnoreCase)) return f;
            return null;
        }

        public static string ValueText(FieldInfo f)
        {
            object v = f.GetValue(Current);
            return v is float fl ? fl.ToString("0.###", CultureInfo.InvariantCulture) : v is bool b ? (b ? "true" : "false") : Convert.ToString(v, CultureInfo.InvariantCulture);
        }

        /// <summary>v06r-config: true while a change was applied with <c>Set(..., save: false)</c> and not yet written to the file.</summary>
        public static bool Unsaved { get; private set; }

        /// <summary>v06r-config: sets the given keys back to their defaults, applies and saves (the settings dialog's "reset this tab").</summary>
        public static void ResetKeys(ICoreClientAPI capi, IEnumerable<string> keys)
        {
            var fresh = new ArsenalClientConfig();
            foreach (string k in keys)
            {
                FieldInfo f = FindKey(k);
                if (f != null) f.SetValue(Current, f.GetValue(fresh));
            }
            Current.Clamp();
            Version++;
            Unsaved = false;
            Save(capi);
        }

        /// <summary>v06r-config: writes the file when a deferred change is pending (dialog close, slider released).</summary>
        public static void SaveIfPending(ICoreClientAPI capi)
        {
            if (!Unsaved) return;
            Unsaved = false;
            Save(capi);
        }

        /// <summary>Sets one key from text (bool: true/false/on/off/1/0; HudCorner also accepts bottomright, ...). Returns an error text or null.</summary>
        public static string Set(ICoreClientAPI capi, string key, string text, bool save = true)
        {
            FieldInfo f = FindKey(key);
            if (f == null) return Lang.Get("modernarsenal:cfg-err-unknownkey", key);
            object boxed;
            try
            {
                if (f.FieldType == typeof(bool))
                {
                    string t = text.ToLowerInvariant();
                    if (t is "true" or "on" or "1" or "yes") boxed = true;
                    else if (t is "false" or "off" or "0" or "no") boxed = false;
                    else return Lang.Get("modernarsenal:cfg-err-bool");
                }
                else if (f.FieldType == typeof(string))
                {
                    // v052-nativearms: FpArmsStyle (the only string key): one of its allowed values
                    string t = text.Trim().ToLowerInvariant();
                    if (f.Name == nameof(FpArmsStyle) && Array.IndexOf(FpArmsStyles, t) < 0) return Lang.Get("modernarsenal:cfg-err-value", text, f.Name);
                    boxed = t;
                }
                else if (f.FieldType == typeof(int))
                {
                    int idx = Array.IndexOf(CornerNames, text.ToLowerInvariant().Replace("-", "").Replace("_", ""));
                    if (f.Name == nameof(HudCorner) && idx >= 0) boxed = idx;
                    else boxed = int.Parse(text, CultureInfo.InvariantCulture);
                }
                else
                {
                    float fv = float.Parse(text, CultureInfo.InvariantCulture);
                    if (!ConfigSanity.IsFinite(fv)) return Lang.Get("modernarsenal:cfg-err-value", text, f.Name);   // v06r-config: NaN / Infinity never get in
                    boxed = fv;
                }
            }
            catch (Exception) { return Lang.Get("modernarsenal:cfg-err-value", text, f.Name); }
            f.SetValue(Current, boxed);
            Current.Clamp();
            Version++;
            if (save) { Unsaved = false; Save(capi); } else Unsaved = true;   // v06r-config (UI-5): the settings dialog saves once on drag end / close, not per slider step
            return null;
        }
    }
}
