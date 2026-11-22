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

        // ---- first-person view model
        /// <summary>Walk bob intensity of the first-person gun (0 = off, 1 = default).</summary>
        public float ViewModelBob = 1f;
        /// <summary>Mouse-look sway and breathing intensity of the first-person gun (0 = off, 1 = default).</summary>
        public float ViewModelSway = 1f;
        /// <summary>View-model field of view in degrees (30..90); 0 = the default from viewmodel.json. Larger = the gun looks smaller and further.</summary>
        public float ViewModelFov = 0f;
        /// <summary>Keep the vanilla first-person hands / off-hand items visible while a gun is held (they do not follow the gun).</summary>
        public bool KeepFpHands = false;

        // ---- effects / audio
        /// <summary>Muzzle flash strength (0..1): sprite size and brightness plus the dynamic light. 0 disables the flash and its light (photosensitivity).</summary>
        public float MuzzleFlashIntensity = 1f;
        /// <summary>Volume of every Modern Arsenal gun sound (0..1): shots (yours and other players'), reloads, hit ticks.</summary>
        public float WeaponVolume = 1f;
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

        // --- v06-feedback ---
        /// <summary>Soft round smoke and dust (muzzle, rocket trail, impacts) from our own billboard renderer. false: the old vanilla quad particles.</summary>
        public bool SoftSmoke = true;
        /// <summary>Dust / chips / splash puffs at bullet impacts that grow and linger with distance, so a miss at 200 m shows in a scope.</summary>
        public bool ImpactPuffs = true;
        /// <summary>Volume (0..1) of the quiet thud of your bullet striking a creature when the gore system plays no hit sound itself. 0 = off.</summary>
        public float BodyHitSoundVolume = 0.5f;

        // ------------------------------------------------------------------ runtime

        /// <summary>The active settings; never null (defaults until <see cref="Load"/> ran or when the file is unreadable).</summary>
        public static ArsenalClientConfig Current { get; private set; } = new ArsenalClientConfig();
        /// <summary>Bumped on every (re)load / change so consumers (HUD) can cheaply detect a change.</summary>
        public static int Version { get; private set; }

        private static long lastWrite;

        public void Clamp()
        {
            AdsSensitivityMult = GameMath.Clamp(AdsSensitivityMult, 0.2f, 3f);
            AdsSensitivityExponent = GameMath.Clamp(AdsSensitivityExponent, 0f, 1.5f);
            AdsZoomStrength = GameMath.Clamp(AdsZoomStrength, 0f, 1f);
            MuzzleFlashIntensity = GameMath.Clamp(MuzzleFlashIntensity, 0f, 1f);
            WeaponVolume = GameMath.Clamp(WeaponVolume, 0f, 1f);
            EarRingingVolume = GameMath.Clamp(EarRingingVolume, 0f, 1f);   // v06-audio
            ViewModelBob = GameMath.Clamp(ViewModelBob, 0f, 1f);
            ViewModelSway = GameMath.Clamp(ViewModelSway, 0f, 1f);
            ViewModelFov = ViewModelFov <= 0f ? 0f : GameMath.Clamp(ViewModelFov, 30f, 90f);
            HitmarkerVolume = GameMath.Clamp(HitmarkerVolume, 0f, 1f);
            HitmarkerScale = GameMath.Clamp(HitmarkerScale, 0.5f, 3f);
            KillSoundVolume = GameMath.Clamp(KillSoundVolume, 0f, 1f);
            HeadshotSoundVolume = GameMath.Clamp(HeadshotSoundVolume, 0f, 1f);
            BodyHitSoundVolume = GameMath.Clamp(BodyHitSoundVolume, 0f, 1f);   // v06-feedback
            HudCorner = GameMath.Clamp(HudCorner, 0, 3);
            HudOffsetX = GameMath.Clamp(HudOffsetX, -2000, 2000);
            HudOffsetY = GameMath.Clamp(HudOffsetY, -2000, 2000);
            HudScale = GameMath.Clamp(HudScale, 0.6f, 2f);
            FlashMaxOpacity = GameMath.Clamp(FlashMaxOpacity, 0.05f, 1f);
            CameraShakeIntensity = GameMath.Clamp(CameraShakeIntensity, 0f, 1f);   // v06-smallwins
            GoreLevel = GameMath.Clamp(GoreLevel, 0, 2);
            MaxDecalsClient = GameMath.Clamp(MaxDecalsClient, 0, 2000);
            DecalLifetimeClient = GameMath.Clamp(DecalLifetimeClient, 1f, 3600f);
            GoreLodDistance = GameMath.Clamp(GoreLodDistance, 8f, 256f);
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

        /// <summary>Sets one key from text (bool: true/false/on/off/1/0; HudCorner also accepts bottomright, ...). Returns an error text or null.</summary>
        public static string Set(ICoreClientAPI capi, string key, string text)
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
                else if (f.FieldType == typeof(int))
                {
                    int idx = Array.IndexOf(CornerNames, text.ToLowerInvariant().Replace("-", "").Replace("_", ""));
                    if (f.Name == nameof(HudCorner) && idx >= 0) boxed = idx;
                    else boxed = int.Parse(text, CultureInfo.InvariantCulture);
                }
                else boxed = float.Parse(text, CultureInfo.InvariantCulture);
            }
            catch (Exception) { return Lang.Get("modernarsenal:cfg-err-value", text, f.Name); }
            f.SetValue(Current, boxed);
            Current.Clamp();
            Version++;
            Save(capi);
            return null;
        }
    }
}
