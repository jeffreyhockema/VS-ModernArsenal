using System;
using System.Runtime.CompilerServices;
using Vintagestory.API.Common;
using Vintagestory.API.Datastructures;

namespace ModernArsenal.Shared
{
    /// <summary>Sound asset locations of a gun ("domain:sounds/..." without .ogg; trailing * = random variant). Null = none.</summary>
    public class FirearmSounds
    {
        public string Fire;
        public string FireSuppressed;
        public string Reload;
        public string Cycle;
        public string Dry;
        public string Jam = "modernarsenal:sounds/weapon/jam";
        public string Unjam = "modernarsenal:sounds/weapon/unjam";
        public string Firemode = "modernarsenal:sounds/weapon/firemode";
    }

    /// <summary>
    /// Procedural first-person view-model offsets (optional <c>attributes.firearm.viewModel</c>).
    /// ADS values are added to tpHandTransform (translation in the transform's own units, i.e. the hand attachment frame
    /// before the item scale; rotation in degrees). They are DERIVED per gun by tools/shapepreview/derive-transforms.js so
    /// the sight lands on the crosshair (written to config/mountpoints/&lt;gun&gt;.json, merged into the item JSON).
    /// Kick and dip are applied in the gun's own frame by ViewModelAnimator (blocks / degrees).
    /// Fine-tune in game with <c>.mavm</c> and copy the printed JSON.
    /// </summary>
    public class FirearmViewModel
    {
        /// <summary>Added to the hand transform at full ADS (sight pose). Defaults = the derived M4A1 values.</summary>
        public float AdsX = 0.464f, AdsY = 0.499f, AdsZ = 0.747f;
        public float AdsRotX = 8.99f, AdsRotY = -0.51f, AdsRotZ = 6.06f;
        /// <summary>Recoil kick per shot: distance back along the barrel (blocks) and muzzle climb about the grip (degrees).</summary>
        public float KickBack = 0.06f, KickRot = 4f;
        /// <summary>Reload / unjam dip: distance down (blocks, negative) and roll about the barrel (degrees) at mid animation.</summary>
        public float DipY = -0.18f, DipRoll = 25f;
    }

    /// <summary>
    /// Static (JSON) properties of a gun: every field of <c>attributes.firearm</c> (see DESIGN.md section 3).
    /// Parsed once per collectible and cached. Missing values fall back to category defaults.
    /// These are BASE numbers; use <see cref="FirearmStats.Compute"/> for effective values.
    /// </summary>
    public class FirearmProps
    {
        /// <summary>False when the collectible has no attributes.firearm (defaults were used).</summary>
        public bool Valid;
        /// <summary>"m4a1" for item code "gun-m4a1".</summary>
        public string GunId = "unknown";

        public string Category = "rifle";
        public string Caliber = "";

        public float Damage = 5f;
        public int Pellets = 1;
        /// <summary>Shotgun pattern: inches of pattern diameter per yard (cylinder 1.0, modified 0.75). 0 = none (pellets use the hip / ADS cone only).</summary>
        public float PatternInPerYd = 0f;
        public float HeadshotMult = 1.5f;
        public int Penetration = 0;

        public float Rpm = 600f;
        public string[] FireModes = { "semi" };
        public int BurstCount = 3;
        /// <summary>"semi" | "auto" | "pump" | "bolt" | "lever" | "break" | "revolver" (v06g-mech, see GunActions)</summary>
        public string Action = "semi";
        public float CycleTime = 0f;

        public int MagSize = 10;
        public float ReloadTime = 2f;
        /// <summary>"mag" (whole magazine) | "single" (shell by shell) | "break" | "revolver" (round by round, staged) | "enbloc" (clip, only when empty) (v06g-mech)</summary>
        public string ReloadType = "mag";

        public float HipSpread = 3f;
        public float AdsSpread = 0.5f;
        public float MoveSpreadMult = 1.8f;

        public float RecoilPitch = 1f;
        public float RecoilYaw = 0.4f;

        public float FalloffStart = 50f;
        public float Range = 100f;
        public float MinDamageMult = 0.5f;

        public float AdsZoom = 1.3f;
        public float AdsTime = 0.25f;
        public float AdsMoveSpeedMult = 0.65f;
        public float HeldMoveSpeedMult = 1f;
        public bool IntegralScope;
        public bool ScopeOverlay;

        public float NoiseRadius = 56f;
        /// <summary>Real barrel length (mm, JSON <c>barrelMm</c>): sets the muzzle velocity of every load (Shared.Ballistics.MuzzleVelocity). 0 = the load's reference velocity.</summary>
        public float BarrelMm = 0f;
        public float Reliability = 1f;

        public string[] AttachmentSlots = Array.Empty<string>();
        /// <summary>Projectile entity code for launchers ("modernarsenal:rocket"), null for hitscan guns.</summary>
        public string Projectile;

        public FirearmSounds Sounds = new FirearmSounds();

        /// <summary>
        /// Launchers only: projectile launch speed in BLOCKS PER SECOND (passed to ExplosivesApi.LaunchRocket).
        /// JSON <c>launchSpeed</c>; values below 5 are treated as the old "blocks per tick" placeholder and replaced by 32 b/s.
        /// </summary>
        public float LaunchSpeed = 32f;

        /// <summary>Fire-sound audible range in blocks (by category; suppressed guns use <see cref="SuppressedSoundRange"/>).</summary>
        public float SoundRange = 128f;   // v051-loud: was 96; also the range of the "battle" category (Garand, SCAR-H), which has no case below
        public const float SuppressedSoundRange = 16f;

        public FirearmViewModel ViewModel = new FirearmViewModel();

        /// <summary>v052-heavy: bipod geometry (JSON <c>bipod</c>; null = the gun has no bipod). See BipodRules.</summary>
        public BipodSpec Bipod;
        /// <summary>v0.700: item code of the gun a saw makes of this one at the Gunsmith Bench (null = it cannot be cut down).</summary>
        public string SawOff;
        /// <summary>v0.700: a gun that is no pistol but goes in the holster (the sawn-off shotgun). Pistols always do.</summary>
        public bool FitsHolster;
        /// <summary>v052-heavy: barrel heat for the barrel smoke (JSON <c>heat</c>; null = no heat model, e.g. launchers). See BarrelHeat. Client visuals only.</summary>
        public HeatSpec Heat;

        /// <summary>
        /// Player animation that holds the gun (JSON <c>holdAnimation</c>; default by category). Started/kept running by code on
        /// both sides (FirearmServer tick, FirearmClient frame) instead of the vanilla held-ready/idle keys, because vanilla stops
        /// those whenever LMB/RMB is down, which would drop the gun (and its tpHandTransform pose) while firing or aiming.
        /// tpHandTransform is derived for exactly this animation (tools/shapepreview/derive-transforms.js). It must be a persistent
        /// (Repeat/Hold) animation: e.g. "axeready" eases out after one cycle and the gun would pulse.
        /// </summary>
        public string HoldAnimation = "holdinglanternrighthand";

        /// <summary>
        /// Third-person pose animations besides <see cref="HoldAnimation"/> (JSON <c>aimAnimation</c>, <c>sprintAnimation</c>,
        /// <c>reloadAnimation</c>; generated per category by tools/tppose/gen-tppose.js, null = keep the hold pose). Selected by
        /// <see cref="ModernArsenal.Firearms.TpPose"/> on both sides: aim while aiming or shortly after a shot, sprint while sprinting,
        /// reload while reloading / clearing a jam. They all share the gun's tpHandTransform (the gun is rigid in the right hand).
        /// </summary>
        public string AimAnimation, SprintAnimation, ReloadAnimation;

        /// <summary>
        /// v052-gaps: one-shot third-person actions (JSON <c>stabAnimation</c>, <c>drawAnimation</c>; tools/tppose/actions.js, null = none):
        /// the bayonet thrust (only guns whose pose group has a bayonet gun) and the draw from the sling / holster. TpPose selects them
        /// for the length of the action, ahead of aim / sprint / hold.
        /// </summary>
        public string StabAnimation, DrawAnimation;

        /// <summary>
        /// Tactical (not empty) magazine reloads take ReloadTime x this (JSON <c>tacticalReloadMult</c>, default 0.8): the view model
        /// skips the charge, so the server shortens the reload to match. Empty reloads, shell reloads and single-round launchers use 1.
        /// </summary>
        public float TacticalReloadMult = 0.8f;

        /// <summary>Reload duration of a magazine reload with <paramref name="loaded"/> rounds still in the gun (both sides use this).</summary>
        public float MagReloadSeconds(float reloadTime, int loaded)
            => !ReloadsSingly && loaded > 0 && MagSize > 1 ? reloadTime * TacticalReloadMult : reloadTime;

        /// <summary>Pump/bolt guns must cycle between shots.</summary>
        public bool NeedsCycle => (IsPump || IsBolt || GunActions.IsLever(this)) && CycleTime > 0f;   // v06g-mech: the lever cycles like a pump
        /// <summary>Two-handed long guns (aim pose) vs pistols.</summary>
        public bool IsPistol => Category == "pistol";
        public bool EjectsCasings => !HasProjectile && !Launchers.LauncherIds.IsLauncherCaliber(Caliber);   // v06-launchers: break-action 40 mm, no ejected case
        public bool HasProjectile => !string.IsNullOrEmpty(Projectile);
        public bool IsPump => Action == "pump";
        public bool IsBolt => Action == "bolt";
        public bool ReloadsSingly => ReloadType == "single" || GunActions.LoadsSinglyType(ReloadType);   // v06g-mech: break-open and revolver load round by round

        public bool HasAttachmentSlot(string slot) => Array.IndexOf(AttachmentSlots, slot) >= 0;

        /// <summary>Wraps an index into FireModes (index may come from a stack attribute and be stale).</summary>
        public string ModeAt(int index)
        {
            if (FireModes == null || FireModes.Length == 0) return "semi";
            index = ((index % FireModes.Length) + FireModes.Length) % FireModes.Length;
            return FireModes[index];
        }

        // ---------------------------------------------------------------- cache

        private static readonly ConditionalWeakTable<CollectibleObject, FirearmProps> cache = new ConditionalWeakTable<CollectibleObject, FirearmProps>();

        /// <summary>Never returns null (returns defaults with Valid=false when the collectible is not a configured gun).</summary>
        public static FirearmProps FromCollectible(CollectibleObject collectible)
        {
            if (collectible == null) return new FirearmProps();
            return cache.GetValue(collectible, Parse);
        }

        public static FirearmProps FromStack(ItemStack stack) => FromCollectible(stack?.Collectible);

        private static FirearmProps Parse(CollectibleObject c)
        {
            var p = new FirearmProps();
            string path = c.Code?.Path;
            if (path != null) p.GunId = path.StartsWith(ArsenalIds.GunCodePrefix) ? path.Substring(ArsenalIds.GunCodePrefix.Length) : path;

            JsonObject j = c.Attributes?["firearm"];
            if (j == null || !j.Exists) return p;
            p.Valid = true;

            p.Category = j["category"].AsString(p.Category).ToLowerInvariant();
            ApplyCategoryDefaults(p);

            p.Caliber = j["caliber"].AsString(p.Caliber);
            p.Damage = j["damage"].AsFloat(p.Damage);
            p.Pellets = Math.Max(1, j["pellets"].AsInt(p.Pellets));
            p.PatternInPerYd = Math.Max(0f, j["patternInPerYd"].AsFloat(p.PatternInPerYd));
            p.HeadshotMult = j["headshotMult"].AsFloat(p.HeadshotMult);
            p.Penetration = Math.Max(0, j["penetration"].AsInt(p.Penetration));

            p.Rpm = Math.Max(1f, j["rpm"].AsFloat(p.Rpm));
            string[] modes = j["fireModes"].AsArray<string>(null);
            if (modes != null && modes.Length > 0) p.FireModes = modes;
            p.BurstCount = Math.Max(1, j["burstCount"].AsInt(p.BurstCount));
            p.Action = j["action"].AsString(p.Action).ToLowerInvariant();
            p.CycleTime = Math.Max(0f, j["cycleTime"].AsFloat(p.CycleTime));

            p.MagSize = Math.Max(1, j["magSize"].AsInt(p.MagSize));
            p.ReloadTime = Math.Max(0.05f, j["reloadTime"].AsFloat(p.ReloadTime));
            p.ReloadType = j["reloadType"].AsString(p.ReloadType).ToLowerInvariant();

            p.HipSpread = Math.Max(0f, j["hipSpread"].AsFloat(p.HipSpread));
            p.AdsSpread = Math.Max(0f, j["adsSpread"].AsFloat(p.AdsSpread));
            p.MoveSpreadMult = j["moveSpreadMult"].AsFloat(p.MoveSpreadMult);

            p.RecoilPitch = j["recoilPitch"].AsFloat(p.RecoilPitch);
            p.RecoilYaw = j["recoilYaw"].AsFloat(p.RecoilYaw);

            p.Range = Math.Max(1f, j["range"].AsFloat(p.Range));
            p.FalloffStart = Math.Min(p.Range, Math.Max(0f, j["falloffStart"].AsFloat(p.Range * 0.5f)));
            p.MinDamageMult = j["minDamageMult"].AsFloat(p.MinDamageMult);

            p.AdsZoom = Math.Max(1f, j["adsZoom"].AsFloat(p.AdsZoom));
            p.AdsTime = Math.Max(0.01f, j["adsTime"].AsFloat(p.AdsTime));
            p.AdsMoveSpeedMult = j["adsMoveSpeedMult"].AsFloat(p.AdsMoveSpeedMult);
            p.HeldMoveSpeedMult = j["heldMoveSpeedMult"].AsFloat(p.HeldMoveSpeedMult);
            p.IntegralScope = j["integralScope"].AsBool(false);
            p.ScopeOverlay = j["scopeOverlay"].AsBool(false);

            p.NoiseRadius = Math.Max(0f, j["noiseRadius"].AsFloat(p.NoiseRadius));
            p.BarrelMm = Math.Max(0f, j["barrelMm"].AsFloat(p.BarrelMm));
            p.Reliability = Math.Max(0.05f, j["reliability"].AsFloat(p.Reliability));

            string[] slots = j["attachmentSlots"].AsArray<string>(null);
            if (slots != null) p.AttachmentSlots = slots;

            JsonObject proj = j["projectile"];
            if (proj != null && proj.Exists) p.Projectile = proj.AsString(null);

            JsonObject s = j["sounds"];
            if (s != null && s.Exists)
            {
                p.Sounds.Fire = s["fire"].AsString(null);
                p.Sounds.FireSuppressed = s["fireSuppressed"].AsString(null);
                p.Sounds.Reload = s["reload"].AsString(null);
                p.Sounds.Cycle = s["cycle"].AsString(null);
                p.Sounds.Dry = s["dry"].AsString(null);
                p.Sounds.Jam = s["jam"].AsString(p.Sounds.Jam);
                p.Sounds.Unjam = s["unjam"].AsString(p.Sounds.Unjam);
                p.Sounds.Firemode = s["firemode"].AsString(p.Sounds.Firemode);
            }

            float launch = j["launchSpeed"].AsFloat(p.LaunchSpeed);
            p.LaunchSpeed = launch >= 5f ? launch : 32f;
            p.SoundRange = Math.Max(4f, j["soundRange"].AsFloat(p.SoundRange));
            p.HoldAnimation = j["holdAnimation"].AsString(p.HoldAnimation);
            p.TacticalReloadMult = GameMathClamp(j["tacticalReloadMult"].AsFloat(p.TacticalReloadMult), 0.3f, 1f);
            if (string.IsNullOrWhiteSpace(p.HoldAnimation)) p.HoldAnimation = null;
            p.AimAnimation = NullIfBlank(j["aimAnimation"].AsString(null));
            p.SprintAnimation = NullIfBlank(j["sprintAnimation"].AsString(null));
            p.ReloadAnimation = NullIfBlank(j["reloadAnimation"].AsString(null));
            p.StabAnimation = NullIfBlank(j["stabAnimation"].AsString(null));   // v052-gaps
            p.DrawAnimation = NullIfBlank(j["drawAnimation"].AsString(null));
            p.SawOff = NullIfBlank(j["sawOff"].AsString(null));   // v0.700
            p.FitsHolster = j["fitsHolster"].AsBool(false);

            JsonObject bp = j["bipod"];   // v052-heavy
            if (bp != null && bp.Exists)
            {
                var b = new BipodSpec { Fwd = bp["fwd"].AsFloat(0f), Drop = bp["drop"].AsFloat(0f), Leg = bp["leg"].AsFloat(0f) };
                if (bp["legs"].Exists && bp["legs"].AsArray() is JsonObject[] legs)
                {
                    var list = new System.Collections.Generic.List<BipodLeg>();
                    foreach (JsonObject lo in legs)
                    {
                        string[] el = lo["elems"].AsArray<string>(null);
                        float[] pv = lo["pivot"].AsArray<float>(null);
                        if (el == null || el.Length == 0 || pv == null || pv.Length < 3) continue;
                        list.Add(new BipodLeg { Elems = el, Pivot = pv, Fold = lo["fold"].AsFloat(0f), Splay = lo["splay"].AsFloat(0f) });
                    }
                    b.Legs = list.ToArray();
                }
                if (b.Valid) p.Bipod = b;
            }
            JsonObject ht = j["heat"];   // v052-heavy
            if (ht != null && ht.Exists)
            {
                var h = new HeatSpec { PerShot = ht["perShot"].AsFloat(0f), CoolSec = ht["coolSec"].AsFloat(60f) };
                if (h.Valid) p.Heat = h;
            }

            JsonObject vm = j["viewModel"];
            if (vm != null && vm.Exists)
            {
                FirearmViewModel v = p.ViewModel;
                v.AdsX = vm["adsX"].AsFloat(v.AdsX); v.AdsY = vm["adsY"].AsFloat(v.AdsY); v.AdsZ = vm["adsZ"].AsFloat(v.AdsZ);
                v.AdsRotX = vm["adsRotX"].AsFloat(v.AdsRotX); v.AdsRotY = vm["adsRotY"].AsFloat(v.AdsRotY); v.AdsRotZ = vm["adsRotZ"].AsFloat(v.AdsRotZ);
                v.KickBack = vm["kickBack"].AsFloat(v.KickBack); v.KickRot = vm["kickRot"].AsFloat(v.KickRot);
                v.DipY = vm["dipY"].AsFloat(v.DipY); v.DipRoll = vm["dipRoll"].AsFloat(v.DipRoll);
            }

            return p;
        }

        private static string NullIfBlank(string v) => string.IsNullOrWhiteSpace(v) ? null : v;

        private static float GameMathClamp(float v, float lo, float hi) => v < lo ? lo : v > hi ? hi : v;

        /// <summary>DESIGN.md section 3 per-category defaults, used when the JSON omits the value.</summary>
        private static void ApplyCategoryDefaults(FirearmProps p)
        {
            switch (p.Category)
            {
                case "pistol":   p.AdsMoveSpeedMult = 0.8f;  p.AdsTime = 0.15f; p.NoiseRadius = 32f; p.SoundRange = 64f; break;   // v051-loud: sound ranges (was 48 / 64 / 96 / 96 / 128 / 96 / 96 / 96), docs/reports/v051-loudness.md
                case "smg":      p.AdsMoveSpeedMult = 0.75f; p.AdsTime = 0.18f; p.NoiseRadius = 40f; p.SoundRange = 80f; break;
                case "rifle":    p.AdsMoveSpeedMult = 0.65f; p.AdsTime = 0.25f; p.NoiseRadius = 56f; p.SoundRange = 128f; break;
                case "shotgun":  p.AdsMoveSpeedMult = 0.7f;  p.AdsTime = 0.22f; p.NoiseRadius = 48f; p.SoundRange = 128f; p.MinDamageMult = 0.2f; p.ReloadType = "single"; break;
                case "sniper":   p.AdsMoveSpeedMult = 0.5f;  p.AdsTime = 0.4f;  p.NoiseRadius = 72f; p.SoundRange = 160f; p.HeldMoveSpeedMult = 0.92f; break;
                case "lmg":      p.AdsMoveSpeedMult = 0.45f; p.AdsTime = 0.45f; p.NoiseRadius = 64f; p.SoundRange = 128f; p.HeldMoveSpeedMult = 0.85f; break;
                case "launcher": p.AdsMoveSpeedMult = 0.55f; p.AdsTime = 0.4f;  p.NoiseRadius = 64f; p.SoundRange = 160f; p.HeldMoveSpeedMult = 0.85f; break;
                case "hunting":  p.AdsMoveSpeedMult = 0.65f; p.AdsTime = 0.27f; p.NoiseRadius = 40f; p.SoundRange = 128f; break;   // v06g-gunpack: lever and bolt hunting rifles (the Marlins, the Model 70)
            }
            // Pistols are held closer to the body; nudge the default sight pose less.
            if (p.Category == "pistol")
            {
                FirearmViewModel v = p.ViewModel; // derived M9 values
                v.AdsX = -0.262f; v.AdsY = 0.598f; v.AdsZ = 1.136f; v.AdsRotX = 5.05f; v.AdsRotY = -0.15f; v.AdsRotZ = -1.31f;
                v.KickRot = 7f; v.KickBack = 0.04f;
            }
        }
    }
}
