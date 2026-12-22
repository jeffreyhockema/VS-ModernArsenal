using System;
using System.Collections.Generic;
using Newtonsoft.Json.Linq;

namespace ModernArsenal.Firearms.Client.ViewModel
{
    /// <summary>
    /// Finger pose of one hand (config/viewmodel.json arms.poses): 20 degrees, in this order:
    /// thumb [yaw (spread), pitch (towards the palm), roll, curl2], then index, middle, ring, pinky [curl1, curl2, curl3, spread].
    /// </summary>
    public sealed class VmHandPose
    {
        public const int Count = 20;
        public readonly float[] V = new float[Count];
        public string Name;
        /// <summary>v06p-pistols: "off" = the pose used instead while the trigger finger is off (a clip plays, sprinting): null = "triggerOff".
        /// Not inherited through "base".</summary>
        public string Off;

        public static readonly string[] Keys = { "thumb", "index", "middle", "ring", "pinky" };
    }

    /// <summary>
    /// A hand anchor of one gun (guns.&lt;id&gt;.anchors, derived by tools/shapepreview/derive-anchors.js): the WRIST target and the hand
    /// orientation (X = towards the knuckles, Y = back of the hand) in gun shape units, or in the frame of a moving part.
    /// </summary>
    public sealed class VmAnchor
    {
        // review-2026-12: Right ("hand") and P ("p") are tools-only data (derive-anchors / the emulator); the game never reads them.
        public bool Right;
        public float[] Pos = new float[3], X = { 1, 0, 0 }, Y = { 0, 1, 0 }, P;
        public string Part, Pose;

        /// <summary>v051-hands3: per-pose variant of an anchor (anchor keys "ads" / "sprint": { pos, x, y }, same frame as the anchor).</summary>
        public sealed class Variant { public float[] Pos, X, Y; }

        /// <summary>v051-hands3: optional variants the hand takes at full ADS / full sprint (null = the anchor itself in that pose). They are
        /// blended like the gun pose (<see cref="ViewModelAnimator"/>): hip -> ADS by the smoothed ADS weight, then -> sprint by the
        /// smoothed sprint weight, so the hand follows the same continuous curve as the gun (no pop on enter / exit). An anchor without
        /// variants behaves exactly as before.</summary>
        public Variant Ads, Sprint;
        public bool HasVariants => Ads != null || Sprint != null;
        /// <summary>v060-fix-aim: wrist position used instead of <see cref="Pos"/> with the Native arm style (anchor key "native": { pos }), for
        /// grips the block hand must enclose (gripLfg: the fist round the vertical foregrip; at the gloved wrist the grip ran along the side
        /// of the block). Null = the anchor's own position for both styles.</summary>
        public float[] NativePos;

        /// <summary>v051-hands3: wrist position and (unnormalized) hand axes for the given smoothed ADS / sprint weights, in the anchor's
        /// frame (gun or part shape units). Allocation free: writes into the caller's 3-float arrays.</summary>
        public void Resolve(float ads, float sprint, float[] pos, float[] x, float[] y, float[] basePos = null)
        {
            basePos ??= Pos;
            for (int i = 0; i < 3; i++)
            {
                float p = basePos[i], vx = X[i], vy = Y[i];
                if (Ads != null && ads > 0f) { p += (Ads.Pos[i] - p) * ads; vx += (Ads.X[i] - vx) * ads; vy += (Ads.Y[i] - vy) * ads; }
                if (Sprint != null && sprint > 0f) { p += (Sprint.Pos[i] - p) * sprint; vx += (Sprint.X[i] - vx) * sprint; vy += (Sprint.Y[i] - vy) * sprint; }
                pos[i] = p; x[i] = vx; y[i] = vy;
            }
        }

        public static VmAnchor Parse(JObject o)
        {
            if (o == null) return null;
            float[] pos = Json.Vec(o["pos"]);
            if (pos == null) return null;   // point-only entries (trigger, selector) are not hand targets
            var a = new VmAnchor
            {
                Right = Json.S(o["hand"]) != "L",
                Pos = pos,
                X = Json.Vec(o["x"]) ?? new float[] { 1, 0, 0 },
                Y = Json.Vec(o["y"]) ?? new float[] { 0, 1, 0 },
                P = Json.Vec(o["p"]),
                Part = Json.S(o["part"]),
                Pose = Json.S(o["pose"]),
            };
            a.Ads = ParseVariant(o["ads"], a);
            a.Sprint = ParseVariant(o["sprint"], a);
            a.NativePos = Json.Vec((o["native"] as JObject)?["pos"]);   // v060-fix-aim
            return a;
        }

        /// <summary>A variant needs "pos"; a missing "x" / "y" keeps the anchor's own axis.</summary>
        private static Variant ParseVariant(JToken t, VmAnchor a)
        {
            if (t is not JObject o) return null;
            float[] pos = Json.Vec(o["pos"]);
            if (pos == null) return null;
            return new Variant { Pos = pos, X = Json.Vec(o["x"]) ?? a.X, Y = Json.Vec(o["y"]) ?? a.Y };
        }
    }

    /// <summary>One key of a clip hand track. Target = an anchor ("at", "rest" = the hand's grip) + offset (shape units, in the anchor's
    /// frame) + extra rotation (degrees about the hand axes), or an eye-space pose ("space": "eye"). Pose and ease apply to the
    /// segment that ends at this key.</summary>
    public sealed class VmHandKey
    {
        public float T;
        public string At;
        public float Ox, Oy, Oz, Rx, Ry, Rz;
        public bool HasRot, Eye;
        public float[] EyePos, EyeX, EyeY;
        public string Pose;
        public int Ease = VmEase.InOut;

        public static VmHandKey[] ParseTrack(JToken tok)
        {
            if (tok is not JArray arr) return null;
            var list = new List<VmHandKey>();
            foreach (JToken jt in arr)
            {
                if (jt is not JObject o) continue;
                var k = new VmHandKey { T = Json.F(o["t"], 0f), At = Json.S(o["at"]), Pose = Json.S(o["pose"]), Ease = VmEase.Parse(Json.S(o["ease"]) ?? "inout") };
                float[] off = Json.Vec(o["off"]);
                if (off != null) { k.Ox = off[0]; k.Oy = off[1]; k.Oz = off[2]; }
                float[] rot = Json.Vec(o["rot"]);
                if (rot != null) { k.Rx = rot[0]; k.Ry = rot[1]; k.Rz = rot[2]; k.HasRot = rot[0] != 0 || rot[1] != 0 || rot[2] != 0; }
                if (Json.S(o["space"]) == "eye")
                {
                    k.EyePos = Json.Vec(o["pos"]); k.EyeX = Json.Vec(o["x"]); k.EyeY = Json.Vec(o["y"]);
                    k.Eye = k.EyePos != null && k.EyeX != null && k.EyeY != null;
                }
                list.Add(k);
            }
            list.Sort((a, b) => a.T.CompareTo(b.T));
            return list.Count > 0 ? list.ToArray() : null;
        }
    }

    /// <summary>Arm settings resolved for one gun category.</summary>
    public sealed class VmArmsCat
    {
        /// <summary>Eye-space shoulder [right, up, forward] (blocks) and elbow direction hint, per arm.</summary>
        public float[] ShoulderR = { 0.21f, -0.3f, -0.02f }, ShoulderL = { -0.16f, -0.3f, 0.04f }, PoleR = { 0.9f, -0.8f, 0.1f }, PoleL = { -0.9f, -0.9f, 0.1f };
        public float StretchMax = 1.2f;
        /// <summary>Size of the hands (1 = as modelled), about the wrist; the gun's anchors are derived for it (derive-anchors.js). Pistols use a smaller hand so the gun is not swamped.</summary>
        public float HandScale = 1f;
        /// <summary>Girth of the upper arm and forearm (lengths unchanged); NaN = same as <see cref="HandScale"/>.</summary>
        public float ArmScale = float.NaN;
        public float ArmGirth => float.IsNaN(ArmScale) ? HandScale : ArmScale;
    }

    /// <summary>config/viewmodel.json "arms": first-person gloved arms (ViewModelArms / ArmsSolver).</summary>
    public sealed class VmArmsConfig
    {
        public bool Enabled = true;
        /// <summary>Brightness of the arms relative to the gun's view-model exposure (the gun exposure lifts dark gun metal; skin and cloth need less).</summary>
        public float Exposure = 0.88f;
        public VmArmsCat Default = new VmArmsCat();
        public readonly Dictionary<string, VmArmsCat> Categories = new Dictionary<string, VmArmsCat>();
        public readonly Dictionary<string, VmHandPose> Poses = new Dictionary<string, VmHandPose>();
        /// <summary>Fallback outfit tint (no upper-body clothing worn) and skin tint (skin not readable), linear 0..1 RGB.</summary>
        public float[] OutfitSleeve = { 0.5f, 0.52f, 0.42f }, OutfitSkin = { 0.9f, 0.72f, 0.6f };
        private static readonly VmHandPose Zero = new VmHandPose { Name = "zero" };

        public VmArmsCat ForCategory(string cat) => cat != null && Categories.TryGetValue(cat, out VmArmsCat c) ? c : Default;

        /// <summary>v06p-pistols: name of the trigger-off variant of a grip pose (its "off" key; default "triggerOff", the rifle grip with the
        /// index along the receiver). Pistols use "pistolTriggerOff": the rifle grip's thumb poked out left of a slim pistol frame.</summary>
        public string OffPose(string name) => name != null && Poses.TryGetValue(name, out VmHandPose p) && p.Off != null ? p.Off : "triggerOff";

        /// <summary>Pose by name; unknown names fall back to "grip" (or a flat hand).</summary>
        public VmHandPose Pose(string name)
        {
            if (name != null && Poses.TryGetValue(name, out VmHandPose p)) return p;
            return Poses.TryGetValue("grip", out p) ? p : Zero;
        }

        public void Parse(JObject o, Action<string, string> bad)
        {
            if (o["enabled"]?.Type == JTokenType.Boolean) Enabled = (bool)o["enabled"];
            Exposure = Json.F(o["exposure"], Exposure);
            ReadCat(Default, o);
            if (o["categories"] is JObject cats)
                foreach (var p in cats.Properties())
                {
                    var c = new VmArmsCat();
                    ReadCat(c, o);                       // defaults first, then the category's own keys
                    if (p.Value is JObject co) ReadCat(c, co); else bad("arms.categories." + p.Name, "not an object");
                    Categories[p.Name] = c;
                }
            if (o["outfit"] is JObject of)
            {
                OutfitSleeve = Json.Vec(of["sleeve"]) ?? OutfitSleeve;
                OutfitSkin = Json.Vec(of["skin"]) ?? OutfitSkin;
            }
            if (o["poses"] is JObject poses)
            {
                // two passes so "base" can reference any pose regardless of order (one level of inheritance per pass)
                var raw = new Dictionary<string, JObject>();
                foreach (var p in poses.Properties()) if (p.Value is JObject po) raw[p.Name] = po; else bad("arms.poses." + p.Name, "not an object");
                foreach (var kv in raw) Poses[kv.Key] = Resolve(kv.Key, raw, 0, bad);
            }
        }

        private static void ReadCat(VmArmsCat c, JObject o)
        {
            c.ShoulderR = Json.Vec(o["shoulderR"]) ?? c.ShoulderR;
            c.ShoulderL = Json.Vec(o["shoulderL"]) ?? c.ShoulderL;
            c.PoleR = Json.Vec(o["poleR"]) ?? c.PoleR;
            c.PoleL = Json.Vec(o["poleL"]) ?? c.PoleL;
            c.StretchMax = Json.F(o["stretchMax"], c.StretchMax);
            c.HandScale = Json.F(o["handScale"], c.HandScale);
            c.ArmScale = Json.F(o["armScale"], c.ArmScale);
        }

        private static VmHandPose Resolve(string name, Dictionary<string, JObject> raw, int depth, Action<string, string> bad)
        {
            var pose = new VmHandPose { Name = name };
            JObject o = raw[name];
            pose.Off = Json.S(o["off"]);   // v06p-pistols
            string bn = Json.S(o["base"]);
            if (bn != null && depth < 8)
            {
                if (raw.ContainsKey(bn)) Array.Copy(Resolve(bn, raw, depth + 1, bad).V, pose.V, VmHandPose.Count);
                else bad("arms.poses." + name + ".base", "unknown pose " + bn);
            }
            for (int i = 0; i < VmHandPose.Keys.Length; i++)
            {
                if (o[VmHandPose.Keys[i]] is not JArray a) continue;
                for (int k = 0; k < 4 && k < a.Count; k++) if (Json.IsNum(a[k])) pose.V[i * 4 + k] = (float)a[k];
            }
            return pose;
        }
    }
}
