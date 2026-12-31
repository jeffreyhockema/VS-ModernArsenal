using System;
using System.Collections.Generic;
using Newtonsoft.Json.Linq;
using Vintagestory.API.Client;
using Vintagestory.API.Common;
using ModernArsenal.Shared;

namespace ModernArsenal.Firearms.Client.ViewModel
{
    /// <summary>A view-model pose: eye-space position of the gun's sight point [right, up, forward] (blocks) and the gun
    /// rotation [roll, yaw, pitch] in degrees about the gun-local axes (X muzzle, Y up, Z right side).</summary>
    public class VmPose
    {
        public float[] Pos = new float[3];
        public float[] Rot = new float[3];

        public VmPose Clone() => new VmPose { Pos = (float[])Pos.Clone(), Rot = (float[])Rot.Clone() };
    }

    /// <summary>v052-heavy: one "bipodParts" entry: the deployed pose of a bipod leg about its pivot (fold about the gun's z axis first,
    /// then splay about its x axis; degrees, scaled by the deploy weight). See Shared/BipodRules.cs and tools/datagen/gen-v052-heavy.js.</summary>
    public sealed class VmBipodPart
    {
        public float Fold, Splay;
    }

    /// <summary>v051-hands3: one "adsParts" entry (see <see cref="VmGunConfig.AdsParts"/>).</summary>
    public sealed class VmAdsPart
    {
        public float[] Pos = new float[3], Rot = new float[3];
        public float From;

        /// <summary>Weight of the offset at the smoothed ADS weight adsE (0 below From, 1 at full ADS, smoothstep between).</summary>
        public float Weight(float adsE)
        {
            if (adsE <= From) return 0f;
            float x = Math.Min(1f, (adsE - From) / (1f - From));
            return x * x * (3f - 2f * x);
        }
    }

    public static class VmEase
    {
        public const int Linear = 0, In = 1, Out = 2, InOut = 3, Snap = 4, Back = 5;

        public static int Parse(string s)
        {
            switch (s)
            {
                case "linear": return Linear;
                case "in": return In;
                case "out": return Out;
                case "snap": return Snap;
                case "back": return Back;
                default: return InOut;
            }
        }

        public static float Apply(int ease, float x)
        {
            switch (ease)
            {
                case Linear: return x;
                case In: return x * x;
                case Out: return 1f - (1f - x) * (1f - x);
                case Snap: return x < 1f ? 0f : 1f;
                case Back: { const float c = 1.70158f; float y = x - 1f; return 1f + (c + 1f) * y * y * y + c * y * y; }
                default: return x * x * (3f - 2f * x);
            }
        }
    }

    /// <summary>One keyframe; Pos/Rot are always filled (carried over from the previous key at load time).</summary>
    public struct VmKey
    {
        public float T;
        public float Px, Py, Pz, Rx, Ry, Rz;
        public int Ease;
        /// <summary>-1 = not set, 0 = show, 1 = hide (step value, holds until the next key that sets it).</summary>
        public sbyte Hide;
    }

    public class VmTrack
    {
        public VmKey[] Keys = Array.Empty<VmKey>();

        /// <summary>Allocation-free sample at normalized time t. Out values: pos (3) and rot (3).</summary>
        public void Sample(float t, out float px, out float py, out float pz, out float rx, out float ry, out float rz, out bool hidden)
        {
            hidden = false;
            px = py = pz = rx = ry = rz = 0f;
            VmKey[] k = Keys;
            if (k.Length == 0) return;
            for (int i = 0; i < k.Length; i++) { if (k[i].T <= t && k[i].Hide >= 0) hidden = k[i].Hide == 1; }
            if (t <= k[0].T) { Set(ref k[0], out px, out py, out pz, out rx, out ry, out rz); return; }
            for (int i = 0; i + 1 < k.Length; i++)
            {
                if (t > k[i + 1].T) continue;
                float span = k[i + 1].T - k[i].T;
                float x = span <= 1e-6f ? 1f : (t - k[i].T) / span;
                float e = VmEase.Apply(k[i + 1].Ease, x);
                px = k[i].Px + (k[i + 1].Px - k[i].Px) * e;
                py = k[i].Py + (k[i + 1].Py - k[i].Py) * e;
                pz = k[i].Pz + (k[i + 1].Pz - k[i].Pz) * e;
                rx = k[i].Rx + (k[i + 1].Rx - k[i].Rx) * e;
                ry = k[i].Ry + (k[i + 1].Ry - k[i].Ry) * e;
                rz = k[i].Rz + (k[i + 1].Rz - k[i].Rz) * e;
                return;
            }
            Set(ref k[k.Length - 1], out px, out py, out pz, out rx, out ry, out rz);
        }

        private static void Set(ref VmKey k, out float px, out float py, out float pz, out float rx, out float ry, out float rz)
        {
            px = k.Px; py = k.Py; pz = k.Pz; rx = k.Rx; ry = k.Ry; rz = k.Rz;
        }

        public static VmTrack Parse(JToken tok)
        {
            var list = new List<VmKey>();
            if (tok is JArray arr)
            {
                float px = 0, py = 0, pz = 0, rx = 0, ry = 0, rz = 0;
                foreach (JToken jt in arr)
                {
                    if (jt is not JObject o) continue;
                    float t = Json.F(o["t"], 0f);
                    if (list.Count == 0 && t > 0f) list.Add(new VmKey { T = 0f, Ease = VmEase.InOut, Hide = -1 });
                    float[] p = Json.Vec(o["pos"]);
                    if (p != null) { px = p[0]; py = p[1]; pz = p[2]; }
                    float[] r = Json.Vec(o["rot"]);
                    if (r != null) { rx = r[0]; ry = r[1]; rz = r[2]; }
                    JToken h = o["hide"];
                    list.Add(new VmKey
                    {
                        T = t, Px = px, Py = py, Pz = pz, Rx = rx, Ry = ry, Rz = rz,
                        Ease = VmEase.Parse(Json.S(o["ease"]) ?? "inout"),
                        Hide = h == null || h.Type != JTokenType.Boolean ? (sbyte)-1 : ((bool)h ? (sbyte)1 : (sbyte)0),
                    });
                }
            }
            return new VmTrack { Keys = list.ToArray() };
        }
    }

    /// <summary>Tolerant JSON readers: a wrong type returns the default (or null) instead of throwing.</summary>
    internal static class Json
    {
        public static bool IsNum(JToken t) => t != null && (t.Type == JTokenType.Float || t.Type == JTokenType.Integer);
        public static float F(JToken t, float def) => IsNum(t) ? (float)t : def;
        public static string S(JToken t) => t != null && t.Type == JTokenType.String ? (string)t : null;

        public static float[] Vec(JToken t)
        {
            if (t is not JArray a || a.Count < 3 || !IsNum(a[0]) || !IsNum(a[1]) || !IsNum(a[2])) return null;
            return new[] { (float)a[0], (float)a[1], (float)a[2] };
        }

        public static string[] Strings(JToken t)
        {
            if (t is not JArray a) return Array.Empty<string>();
            var list = new List<string>(a.Count);
            foreach (JToken x in a) if (x.Type == JTokenType.String) list.Add((string)x);
            return list.ToArray();
        }
    }

    public struct VmEvent
    {
        public float T;
        public string Sound;
    }

    /// <summary>A keyframed animation (data: config/viewmodel.json "clips"). Time is normalized 0..1.</summary>
    public class VmClip
    {
        public string Name;
        public VmTrack Gun = new VmTrack();
        public string[] PartNames = Array.Empty<string>();
        public VmTrack[] PartTracks = Array.Empty<VmTrack>();
        /// <summary>The "action" part track is in units of the gun's slideTravel (pistol slides) instead of shape units.</summary>
        public bool ActionInSlideTravel;
        public VmEvent[] Events = Array.Empty<VmEvent>();
        /// <summary>Optional own duration in seconds (clips not driven by a gameplay timer, e.g. inspect); 0 = caller decides.</summary>
        public float Duration;
        /// <summary>First-person arms: hand target tracks (clip "hands": { "L": [...], "R": [...] }); null = the hand stays at its rest grip.</summary>
        public VmHandKey[] HandsL, HandsR;
        /// <summary>"hold": true = the clip stays on its last frame until stopped (grenade cook).</summary>
        public bool Hold;
        /// <summary>v06g-mech: "chain": true = the clip starts where the previous one of a sequence held its last frame (staged reloads): no cross-fade.</summary>
        public bool Chain;
        /// <summary>v06p-pistols: "grip": true = the hands stay on their rest grip with their rest finger poses (trigger finger ON) and no hand
        /// cross-fade: a clip that only moves gun parts while the gun is fired (the revolver's hammer / cylinder "shot" clip). Hand tracks are ignored.</summary>
        public bool Grip;
    }

    public class VmMotion
    {
        public float SwayYaw = 0.022f, SwayPitch = 0.022f, SwayRoll = 0.014f, SwayPos = 0.00012f, SwayMaxDeg = 5f, SwayStiffness = 90f, SwayDamping = 15f;
        public float BobFreq = 1.65f, BobX = 0.012f, BobY = 0.009f, BobRoll = 1.2f, BobSprintMult = 1.7f, BobAds = 0.12f;
        public float BreathFreq = 0.45f, BreathY = 0.0025f, BreathPitch = 0.35f, BreathAds = 0.35f;
        public float LandDip = 0.05f, LandMaxSpeed = 0.6f, LandStiffness = 120f, LandDamping = 13f;
        public float CrouchDrop = 0.012f, SprintRate = 5.5f, RaiseSeconds = 0.32f, SwayAds = 0.25f;
        public float RecoilStiffness = 260f, RecoilDamping = 20f;
    }

    /// <summary>Merged (category + per-gun override) view-model settings of one gun. Mutable: .mavm edits it live.</summary>
    public class VmGunConfig
    {
        public string GunId, Category;
        public float Scale = 0.5f, SightHeight = 1f, AdsDist = 0.2f, SlideTravel = 1.5f;
        /// <summary>v051-hands3: view-model FOV at full ADS for this gun / category ("adsFov"); NaN = the global <see cref="ViewModelConfig.AdsFov"/>.
        /// The hunting rifles use a narrower one with their cheek-weld eye: the sights read larger and the wrist under the eye leaves the frame.</summary>
        public float AdsFov = float.NaN;
        /// <summary>v051-hands3: eye-space shift of both shoulders [right, up, forward] (blocks) at full ADS, weighted by the ADS weight
        /// ("adsShoulder"). A gun whose ADS eye sits forward on the comb (small adsDist) brings the head forward, not the shoulders: they stay
        /// with the butt, so in eye space they move back by the same amount and the arms hold the gun as they did with the eye further back.</summary>
        public float[] AdsShoulder;
        /// <summary>v051-hands3: share of a clip's gun track removed at full ADS ("adsClipDamp", 0..1, weighted by the ADS weight). The lever
        /// cycle lifts and rolls the gun; with the cheek-weld eye that put the comb into the near clip plane, so the gun stays at the cheek and
        /// only the lever and the hands move.</summary>
        public float AdsClipDamp;
        /// <summary>Animation pivot, gun-local blocks relative to the grip.</summary>
        public float[] Pivot = { 0.1f, 0.02f, 0f };
        /// <summary>Optional absolute sight point (shape units) for iron sights / integral scopes; null = optic mount + SightHeight.</summary>
        public float[] Sight;
        /// <summary>Optional optic overlay shown at full ADS instead of the gun (asset path, e.g. modernarsenal:textures/gui/pgo7-overlay.png).</summary>
        public string AdsOverlay;
        /// <summary>Element names ("prefix*" allowed) left out of the view-model body when an optic attachment is mounted (flip-up sights).</summary>
        public string[] FoldWithOptic = Array.Empty<string>();
        public VmPose Hip = new VmPose(), Sprint = new VmPose(), ShellPose;
        public float KickBack = 0.03f, KickPitch = 2.5f, KickRoll = 1.8f;
        public Dictionary<string, string> Clips = new Dictionary<string, string>();
        /// <summary>v052-heavy: clips per fitted magazine attachment ("attachClips": { "attachment-drum50": { role: clip } }), over <see cref="Clips"/>.</summary>
        public Dictionary<string, Dictionary<string, string>> AttachClips = new Dictionary<string, Dictionary<string, string>>();
        /// <summary>v0.600 fix2: hip-pose offsets per fitted attachment ("attachHip": { "attachment-m203": { pos, rot } }), added to <see cref="Hip"/>
        /// (pos eye space, blocks; rot degrees, same axes as the hip pose) while that attachment is fitted. They act with the hip pose's own weight,
        /// so they fade out towards ADS and sprint. The M4A1 shows its under-barrel M203 at the hip (it sat behind the receiver, below the handguard).</summary>
        public Dictionary<string, VmPose> AttachHip = new Dictionary<string, VmPose>();
        public Dictionary<string, string> Sounds = new Dictionary<string, string>();
        public Dictionary<string, string[]> Parts = new Dictionary<string, string[]>();
        public Dictionary<string, string> Parents = new Dictionary<string, string>();
        public Dictionary<string, float[]> Pivots = new Dictionary<string, float[]>();
        /// <summary>v06g-mech: part offsets (shape units) while the gun is empty and no clip moves the part ("emptyLock": the Garand op rod held back).</summary>
        public Dictionary<string, float[]> EmptyLock = new Dictionary<string, float[]>();
        /// <summary>v06g-mech: parts hidden while the gun is empty and no clip moves them ("emptyHide": the en-bloc clip after it pinged out).</summary>
        public string[] EmptyHide = Array.Empty<string>();
        /// <summary>v0.700: magazine attachments that do not hold the bolt open ("noHoldOpen": the Thompson's drum): no empty-gun state with them fitted.</summary>
        public string[] NoHoldOpen = Array.Empty<string>();
        /// <summary>True when the empty-gun state (<see cref="EmptyLock"/>, <see cref="EmptyHide"/>) applies with this magazine attachment (item code path, or null).</summary>
        public bool HoldsOpen(string variant) => (EmptyLock.Count > 0 || EmptyHide.Length > 0) && (variant == null || Array.IndexOf(NoHoldOpen, variant) < 0);
        /// <summary>v051-hands3: part offsets taken towards full ADS ("adsParts": { part: { pos [shape u], rot [deg], from } }): weight
        /// smoothstep((adsE - from) / (1 - from)), added to the part's clip / empty-state offset. The hunting rifles tilt the butt stock down about
        /// the comb nose as the cheek comes onto it, so the comb under the eye stays out of the near clip plane at the forward ADS eye.</summary>
        public Dictionary<string, VmAdsPart> AdsParts = new Dictionary<string, VmAdsPart>();
        /// <summary>v052-heavy: the bipod legs' deployed pose ("bipodParts": { part: { fold, splay } }), weighted by the deploy weight.</summary>
        public Dictionary<string, VmBipodPart> BipodParts = new Dictionary<string, VmBipodPart>();
        /// <summary>First-person arms: hand anchors (derived by tools/shapepreview/derive-anchors.js), by name (gripR, gripL, gripLfg, mag, charge...).</summary>
        public Dictionary<string, VmAnchor> Anchors = new Dictionary<string, VmAnchor>();
        /// <summary>Anchor the left hand rests on (null = gripL, or gripLfg with a foregrip mounted).</summary>
        public string LeftRest;
        public VmHandKey[] LeftIdle;   // left-hand track while no clip plays (grenade: parked out of frame); null = rest anchor
        /// <summary>Resolved arm settings of this gun's category (arms.categories.&lt;cat&gt; over arms).</summary>
        public VmArmsCat Arms = new VmArmsCat();
        /// <summary>v06p-pistols: "hipAlign" = reference gun id (null = off): the hip / sprint poses place the gun so that its firing hand
        /// (gripR palm centre) lands where the reference gun's does (<see cref="HipGripAlign"/>). HipPoint = the resolved placement point, shape units (null = the sight).</summary>
        public string HipAlign;
        public float[] HipPoint;

        public string ClipName(string role) => Clips.TryGetValue(role, out string n) ? n : null;

        /// <summary>v0.600 fix2: adds the "attachHip" offset of the attachment <paramref name="attCode"/> (item code path) into <paramref name="sum"/>
        /// (created on first use); returns the sum, or null while no fitted attachment has an offset.</summary>
        public VmPose AddAttachHip(VmPose sum, string attCode)
        {
            if (attCode == null || AttachHip.Count == 0 || !AttachHip.TryGetValue(attCode, out VmPose o)) return sum;
            sum ??= new VmPose();
            for (int i = 0; i < 3; i++) { sum.Pos[i] += o.Pos[i]; sum.Rot[i] += o.Rot[i]; }
            return sum;
        }

        /// <summary>v052-heavy: the clip of a role with this magazine attachment fitted (<paramref name="variant"/> = its item code path, or null).</summary>
        public string ClipName(string role, string variant)
            => variant != null && AttachClips.Count > 0 && AttachClips.TryGetValue(variant, out Dictionary<string, string> m) && m.TryGetValue(role, out string v) ? v : ClipName(role);

        /// <summary>Sound event key -> asset path. Unknown keys are used as the file name itself (e.g. "bolt-open").</summary>
        public string SoundPath(string key)
        {
            if (string.IsNullOrEmpty(key)) return null;
            string file = Sounds.TryGetValue(key, out string f) ? f : key;
            if (string.IsNullOrEmpty(file)) return null;
            return file.Contains(':') ? file : ArsenalIds.ModId + ":sounds/weapon/" + file;
        }
    }

    /// <summary>
    /// Loads <c>config/viewmodel.json</c> (client only). Everything about the CoD-style first-person view model that is meant to be
    /// tuned lives there: view-model FOV, motion (sway/bob/breath/landing/recoil springs), per-category poses, per-gun part element
    /// lists and the keyframed clips. tools/shapepreview/viewmodel-emu.js reads the same file.
    /// </summary>
    public class ViewModelConfig
    {
        public float Fov = 54f, AdsFov = 42f;
        public bool HideFpHands = true;
        /// <summary>Dynamic muzzle-flash light (a short-lived point light at the muzzle; see FirearmEffects.MuzzleLight).</summary>
        public bool MuzzleLight = true;
        /// <summary>First-person sprite muzzle flash (MuzzleFlashFx) instead of the square flash particles.</summary>
        public bool FlashSprite = true;
        /// <summary>View-model lighting (CoD-style view models are lit a little apart from the world): scale of the world drop
        /// shadow on the gun (the player's own head shadows it at noon otherwise), exposure multiplier, and a minimum light so the
        /// gun never goes pitch black.</summary>
        public float LightShadow = 1f, LightExposure = 1f, LightMin = 0f;
        public VmMotion Motion = new VmMotion();
        public Dictionary<string, float> OpticSightHeight = new Dictionary<string, float>();
        /// <summary>Optic attachment code -> overlay texture shown at full ADS (magnified optics whose eyepiece is a solid lens).</summary>
        public Dictionary<string, string> OpticOverlay = new Dictionary<string, string>();
        /// <summary>Optic attachment code -> emissive reticle dot drawn at the screen centre at full ADS (does not hide the gun): [r, g, b, dotPx, glowPx].</summary>
        public Dictionary<string, float[]> OpticDot = new Dictionary<string, float[]>();
        public Dictionary<string, VmClip> Clips = new Dictionary<string, VmClip>();
        /// <summary>First-person arms (viewmodel.json "arms").</summary>
        public VmArmsConfig Arms = new VmArmsConfig();

        private JObject categories = new JObject(), guns = new JObject();
        private ILogger log;
        private readonly Dictionary<string, VmGunConfig> gunCache = new Dictionary<string, VmGunConfig>();

        public static ViewModelConfig Load(ICoreClientAPI capi)
        {
            var c = new ViewModelConfig();
            try
            {
                IAsset asset = capi.Assets.TryGet(new AssetLocation(ArsenalIds.ModId, "config/viewmodel.json"));
                if (asset == null)
                {
                    capi.Logger.Warning("[ModernArsenal] config/viewmodel.json missing, using built-in view-model defaults.");
                    return c;
                }
                c.log = capi.Logger;
                c.Parse(JObject.Parse(asset.ToText()));
            }
            catch (Exception e)
            {
                capi.Logger.Warning("[ModernArsenal] Bad config/viewmodel.json, using defaults: {0}", e.Message);
            }
            return c;
        }

        /// <summary>v06p-pistols: a config parsed from JSON without a game (unit tests; no logger).</summary>
        public static ViewModelConfig FromJson(JObject o)
        {
            var c = new ViewModelConfig();
            c.Parse(o);
            return c;
        }

        private void Parse(JObject o)
        {
            Fov = Num(o, "fov", Fov);
            AdsFov = Num(o, "adsFov", AdsFov);
            HideFpHands = o["hideFpHands"]?.Type == JTokenType.Boolean ? (bool)o["hideFpHands"] : HideFpHands;
            MuzzleLight = o["muzzleLight"]?.Type == JTokenType.Boolean ? (bool)o["muzzleLight"] : MuzzleLight;
            FlashSprite = o["flashSprite"]?.Type == JTokenType.Boolean ? (bool)o["flashSprite"] : FlashSprite;
            if (o["lighting"] is JObject lo)
            {
                LightShadow = Num(lo, "shadow", LightShadow);
                LightExposure = Num(lo, "exposure", LightExposure);
                LightMin = Num(lo, "min", LightMin);
            }
            if (o["motion"] is JObject m)
            {
                // Field names in the JSON are the camelCase of the VmMotion fields.
                foreach (var f in typeof(VmMotion).GetFields())
                {
                    string key = char.ToLowerInvariant(f.Name[0]) + f.Name.Substring(1);
                    if (m[key] != null) f.SetValue(Motion, Num(m, key, (float)f.GetValue(Motion)));
                }
            }
            if (o["opticSightHeight"] is JObject os)
                foreach (var p in os.Properties()) OpticSightHeight[p.Name] = Num(os, p.Name, 1f);
            if (o["opticOverlay"] is JObject oo)
                foreach (var p in oo.Properties()) { string v = Json.S(p.Value); if (v != null) OpticOverlay[p.Name] = v; }
            if (o["opticDot"] is JObject od)
                foreach (var p in od.Properties())
                    if (p.Value is JObject dj)
                    {
                        float[] d = { 1f, 0.12f, 0.08f, 5f, 28f };
                        if (dj["color"] is JArray ca && ca.Count >= 3) for (int i = 0; i < 3; i++)
                        {
                            if (Json.IsNum(ca[i])) d[i] = (float)ca[i];
                            else Bad("opticDot." + p.Name, "color must be numbers");   // review-2026-12: was a throw that dropped the whole file
                        }
                        d[3] = Num(dj, "sizePx", d[3]); d[4] = Num(dj, "glowPx", d[4]);
                        OpticDot[p.Name] = d;
                    }
            if (o["arms"] is JObject ao) { try { Arms.Parse(ao, Bad); } catch (Exception e) { Bad("arms", e.Message); } }
            categories = o["categories"] as JObject ?? new JObject();
            guns = o["guns"] as JObject ?? new JObject();
            if (o["clips"] is JObject clips)
                foreach (var p in clips.Properties())
                {
                    if (p.Value is not JObject co) { Bad("clips." + p.Name, "not an object"); continue; }
                    try { Clips[p.Name] = ParseClip(p.Name, co); }
                    catch (Exception e) { Bad("clips." + p.Name, e.Message); }
                }
            // Validate every category and gun at startup, so a typo is reported once with its key path instead of on first draw.
            foreach (var p in categories.Properties()) { try { Apply(new VmGunConfig(), p.Value as JObject ?? new JObject()); } catch (Exception e) { Bad("categories." + p.Name, e.Message); } }
            foreach (var p in guns.Properties()) { try { Apply(new VmGunConfig(), p.Value as JObject ?? new JObject()); } catch (Exception e) { Bad("guns." + p.Name, e.Message); } }
        }

        /// <summary>A number at o[key]; anything else (string, object...) logs one warning and keeps the default.</summary>
        private float Num(JObject o, string key, float def)
        {
            JToken t = o?[key];
            if (t == null || t.Type == JTokenType.Null) return def;
            if (Json.IsNum(t)) return (float)t;
            Bad(key, "expected a number, got " + t.Type);
            return def;
        }

        private readonly HashSet<string> warned = new HashSet<string>();

        private void Bad(string path, string why)
        {
            if (!warned.Add(path)) return;
            log?.Warning("[ModernArsenal] config/viewmodel.json: {0}: {1} (ignored, using the default).", path, why);
        }

        private static VmClip ParseClip(string name, JObject o)
        {
            var c = new VmClip { Name = name, Gun = VmTrack.Parse(o["gun"]), ActionInSlideTravel = Json.S(o["actionUnit"]) == "slideTravel", Duration = Json.F(o["duration"], 0f), Hold = o["hold"]?.Type == JTokenType.Boolean && (bool)o["hold"], Chain = o["chain"]?.Type == JTokenType.Boolean && (bool)o["chain"], Grip = o["grip"]?.Type == JTokenType.Boolean && (bool)o["grip"] };   // v06g-mech: chain; v06p-pistols: grip
            if (o["parts"] is JObject parts)
            {
                var names = new List<string>();
                var tracks = new List<VmTrack>();
                foreach (var p in parts.Properties()) { names.Add(p.Name); tracks.Add(VmTrack.Parse(p.Value)); }
                c.PartNames = names.ToArray();
                c.PartTracks = tracks.ToArray();
            }
            if (o["hands"] is JObject hands)
            {
                c.HandsL = VmHandKey.ParseTrack(hands["L"]);
                c.HandsR = VmHandKey.ParseTrack(hands["R"]);
            }
            if (o["events"] is JArray ev)
            {
                var list = new List<VmEvent>();
                foreach (JToken t in ev)
                    if (t is JObject eo && Json.S(eo["sound"]) is string s) list.Add(new VmEvent { T = Json.F(eo["t"], 0f), Sound = s });
                c.Events = list.ToArray();
            }
            return c;
        }

        public VmClip Clip(string name) => name != null && Clips.TryGetValue(name, out VmClip c) ? c : null;

        /// <summary>Merged settings for a gun (category defaults, then guns.&lt;id&gt; overrides). Cached; .mavm edits the cached object.</summary>
        /// <summary>Merged settings for a non-gun view-model item (grenades): guns.&lt;id&gt; over categories.&lt;category&gt;.</summary>
        public VmGunConfig ForId(string id, string category)
        {
            if (gunCache.TryGetValue(id, out VmGunConfig g)) return g;
            g = new VmGunConfig { GunId = id, Category = category };
            try { Apply(g, categories[category] as JObject ?? new JObject()); } catch (Exception e) { Bad("categories." + category, e.Message); }
            try { Apply(g, guns[id] as JObject ?? new JObject()); } catch (Exception e) { Bad("guns." + id, e.Message); }
            g.Arms = Arms.ForCategory(category);
            ResolveHipPoint(g);   // v06p-pistols
            gunCache[id] = g;
            return g;
        }

        public VmGunConfig For(FirearmProps props)
        {
            string id = props?.GunId ?? "unknown";
            if (gunCache.TryGetValue(id, out VmGunConfig g)) return g;
            g = new VmGunConfig { GunId = id, Category = props?.Category ?? "rifle" };
            JObject cat = categories[g.Category] as JObject ?? categories["rifle"] as JObject ?? new JObject();
            JObject gun = guns[id] as JObject ?? new JObject();
            try { Apply(g, cat); } catch (Exception e) { Bad("categories." + g.Category, e.Message); }
            try { Apply(g, gun); } catch (Exception e) { Bad("guns." + id, e.Message); }
            g.Arms = Arms.ForCategory(g.Category);
            ResolveHipPoint(g);   // v06p-pistols
            gunCache[id] = g;
            return g;
        }

        /// <summary>v06p-pistols: hand-normalized hip pose (HipGripAlign); the reference gun is looked up in the same category.</summary>
        private void ResolveHipPoint(VmGunConfig g)
        {
            g.HipPoint = null;
            if (string.IsNullOrEmpty(g.HipAlign) || !g.Anchors.TryGetValue("gripR", out VmAnchor a)) return;
            g.HipPoint = HipGripAlign.Resolve(g.HipAlign, a.Pos, a.X, g.Arms.HandScale, guns, categories, g.Category, out string err);
            if (err != null) Bad("guns." + g.GunId + ".hipAlign", err);
        }

        private static void Apply(VmGunConfig g, JObject o)
        {
            g.Scale = Json.F(o["scale"], g.Scale);
            g.SightHeight = Json.F(o["sightHeight"], g.SightHeight);
            g.AdsDist = Json.F(o["adsDist"], g.AdsDist);
            g.AdsFov = Json.F(o["adsFov"], g.AdsFov);   // v051-hands3
            g.AdsShoulder = Vec(o["adsShoulder"]) ?? g.AdsShoulder;   // v051-hands3
            g.AdsClipDamp = Math.Max(0f, Math.Min(1f, Json.F(o["adsClipDamp"], g.AdsClipDamp)));   // v051-hands3
            g.SlideTravel = Json.F(o["slideTravel"], g.SlideTravel);
            g.Pivot = Vec(o["pivot"]) ?? g.Pivot;
            g.Sight = Vec(o["sight"]) ?? g.Sight;
            g.AdsOverlay = Json.S(o["adsOverlay"]) ?? g.AdsOverlay;
            if (o["foldWithOptic"] is JArray fw) g.FoldWithOptic = Json.Strings(fw);
            g.Hip = Pose(o["hip"]) ?? g.Hip;
            g.Sprint = Pose(o["sprint"]) ?? g.Sprint;
            g.ShellPose = Pose(o["shellPose"]) ?? g.ShellPose;
            if (o["kick"] is JObject k)
            {
                g.KickBack = Json.F(k["back"], g.KickBack);
                g.KickPitch = Json.F(k["pitch"], g.KickPitch);
                g.KickRoll = Json.F(k["roll"], g.KickRoll);
            }
            if (o["clips"] is JObject c)
                foreach (var p in c.Properties())
                {
                    if (p.Value.Type == JTokenType.Null) g.Clips[p.Name] = null;
                    else if (Json.S(p.Value) is string cn) g.Clips[p.Name] = cn;
                }
            if (o["attachClips"] is JObject ac)   // v052-heavy
                foreach (var p in ac.Properties())
                    if (p.Value is JObject roles)
                    {
                        var m = new Dictionary<string, string>();
                        foreach (var r in roles.Properties()) { string cn = Json.S(r.Value); if (cn != null) m[r.Name] = cn; }
                        g.AttachClips[p.Name] = m;
                    }
            if (o["attachHip"] is JObject ah)   // v0.600 fix2
                foreach (var p in ah.Properties()) { VmPose hp = Pose(p.Value); if (hp != null) g.AttachHip[p.Name] = hp; }
            if (o["sounds"] is JObject s)
                foreach (var p in s.Properties()) { string v = Json.S(p.Value); if (v != null) g.Sounds[p.Name] = v; }
            if (o["parts"] is JObject parts)
                foreach (var p in parts.Properties()) g.Parts[p.Name] = Json.Strings(p.Value);
            if (o["parents"] is JObject par)
                foreach (var p in par.Properties()) { string v = Json.S(p.Value); if (v != null) g.Parents[p.Name] = v; }
            if (o["emptyLock"] is JObject el)   // v06g-mech
                foreach (var p in el.Properties()) { float[] v = Vec(p.Value); if (v != null) g.EmptyLock[p.Name] = v; }
            if (o["emptyHide"] is JArray eh) g.EmptyHide = Json.Strings(eh);
            if (o["noHoldOpen"] is JArray nh) g.NoHoldOpen = Json.Strings(nh);   // v0.700
            if (o["adsParts"] is JObject ap)   // v051-hands3
                foreach (var p in ap.Properties())
                    if (p.Value is JObject po) g.AdsParts[p.Name] = new VmAdsPart { Pos = Vec(po["pos"]) ?? new float[3], Rot = Vec(po["rot"]) ?? new float[3], From = Math.Max(0f, Math.Min(0.95f, Json.F(po["from"], 0f))) };
            if (o["bipodParts"] is JObject bp)   // v052-heavy
                foreach (var p in bp.Properties())
                    if (p.Value is JObject po) g.BipodParts[p.Name] = new VmBipodPart { Fold = Json.F(po["fold"], 0f), Splay = Json.F(po["splay"], 0f) };
            if (o["pivots"] is JObject piv)
                foreach (var p in piv.Properties()) { float[] v = Vec(p.Value); if (v != null) g.Pivots[p.Name] = v; }
            if (o["anchors"] is JObject an)
                foreach (var p in an.Properties()) { VmAnchor a = VmAnchor.Parse(p.Value as JObject); if (a != null) g.Anchors[p.Name] = a; }
            g.LeftRest = Json.S(o["leftRest"]) ?? g.LeftRest;
            if (o["hipAlign"] != null) g.HipAlign = Json.S(o["hipAlign"]);   // v06p-pistols: a gun's "hipAlign": null opts out of its category's
            if (o["leftIdle"] != null) g.LeftIdle = VmHandKey.ParseTrack(o["leftIdle"]) ?? g.LeftIdle;
        }

        private static float[] Vec(JToken t) => Json.Vec(t);

        private static VmPose Pose(JToken t)
        {
            if (t is not JObject o) return null;
            return new VmPose { Pos = Vec(o["pos"]) ?? new float[3], Rot = Vec(o["rot"]) ?? new float[3] };
        }
    }
}
