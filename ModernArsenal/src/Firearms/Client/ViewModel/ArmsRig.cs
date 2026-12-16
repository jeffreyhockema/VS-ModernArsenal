using System;
using System.Collections.Generic;
using System.Numerics;
using Newtonsoft.Json.Linq;
using Vintagestory.API.Client;
using Vintagestory.API.Common;
using Vintagestory.API.MathTools;
using ModernArsenal.Shared;

namespace ModernArsenal.Firearms.Client.ViewModel
{
    /// <summary>
    /// Rig data of the first-person arms (config/fparms.json, written by tools/modelgen/gen-arms.js together with
    /// shapes/entity/fparms.json): the bones the solver poses and the renderer draws (alias bones are folded into their twin),
    /// segment lengths and finger joints. Shape units (32 u = 1 m); bone frame X distal, Y dorsal, Z = X x Y (thumb on -Z).
    /// </summary>
    public sealed class ArmsRig
    {
        public sealed class Elem { public string Name; public int Bone; public float[] Layout; public string Tint, Variant; }

        public AssetLocation ShapeLoc;
        public float UpperLen = 9.6f, ForeLen = 8.6f;
        public string[] Bones = Array.Empty<string>();
        public int[] Parent = Array.Empty<int>();
        /// <summary>Bone origin in the parent bone frame, MESH units (shape / 16); zero for the IK chain.</summary>
        public float[][] Joint = Array.Empty<float[]>();
        public Elem[] Elements = Array.Empty<Elem>();
        public int Upper = -1, Fore = -1, Hand = -1, Thumb1 = -1, Thumb2 = -1;
        public readonly int[] F1 = new int[4], F2 = new int[4], F3 = new int[4];
        public static readonly string[] FingerNames = { "index", "middle", "ring", "pinky" };
        /// <summary>v052-nativearms: the Native style's cut and scales (config/fparms.json "native").</summary>
        public NativeArmsConfig Native;

        public int BoneCount => Bones.Length;

        public static ArmsRig Load(ICoreClientAPI capi)
        {
            IAsset asset = capi.Assets.TryGet(new AssetLocation(ArsenalIds.ModId, "config/fparms.json"));
            if (asset == null) return null;
            JObject o = JObject.Parse(asset.ToText());
            var rig = new ArmsRig
            {
                ShapeLoc = new AssetLocation(Json.S(o["shape"]) ?? "modernarsenal:shapes/entity/fparms.json"),
                UpperLen = Json.F(o["upperLen"], 9.6f),
                ForeLen = Json.F(o["foreLen"], 8.6f),
            };
            var names = new List<string>();
            var alias = new Dictionary<string, string>();
            var layout = new Dictionary<string, float[]>();
            var raw = new List<JObject>();
            foreach (JToken t in o["bones"] as JArray ?? new JArray())
            {
                if (t is not JObject b) continue;
                string n = Json.S(b["name"]);
                if (n == null) continue;
                layout[n] = Json.Vec(b["layout"]) ?? new float[3];
                string al = Json.S(b["alias"]);
                if (al != null) { alias[n] = al; continue; }
                names.Add(n);
                raw.Add(b);
            }
            rig.Bones = names.ToArray();
            rig.Parent = new int[names.Count];
            rig.Joint = new float[names.Count][];
            for (int i = 0; i < names.Count; i++)
            {
                string par = Json.S(raw[i]["parent"]);
                rig.Parent[i] = par == null ? -1 : names.IndexOf(par);
                float[] j = Json.Vec(raw[i]["joint"]) ?? new float[3];
                rig.Joint[i] = new[] { j[0] / 16f, j[1] / 16f, j[2] / 16f };
            }
            var elems = new List<Elem>();
            foreach (JToken t in o["elements"] as JArray ?? new JArray())
            {
                if (t is not JObject e) continue;
                string bn = Json.S(e["bone"]);
                if (bn == null || !layout.ContainsKey(bn)) continue;
                string drawBone = alias.TryGetValue(bn, out string a) ? a : bn;
                int idx = names.IndexOf(drawBone);
                if (idx < 0) continue;
                elems.Add(new Elem { Name = Json.S(e["name"]), Bone = idx, Layout = layout[bn], Tint = Json.S(e["tint"]) ?? "none", Variant = Json.S(e["variant"]) ?? "all" });
            }
            rig.Elements = elems.ToArray();
            rig.Native = NativeArmsConfig.Parse(o["native"] as JObject);   // v052-nativearms
            rig.Upper = names.IndexOf("upper"); rig.Fore = names.IndexOf("fore"); rig.Hand = names.IndexOf("hand");
            rig.Thumb1 = names.IndexOf("thumb1"); rig.Thumb2 = names.IndexOf("thumb2");
            for (int f = 0; f < 4; f++)
            {
                rig.F1[f] = names.IndexOf(FingerNames[f] + "1");
                rig.F2[f] = names.IndexOf(FingerNames[f] + "2");
                rig.F3[f] = names.IndexOf(FingerNames[f] + "3");
            }
            if (rig.Upper < 0 || rig.Fore < 0 || rig.Hand < 0 || rig.Thumb1 < 0 || rig.Thumb2 < 0 || Array.IndexOf(rig.F1, -1) >= 0 || Array.IndexOf(rig.F2, -1) >= 0 || Array.IndexOf(rig.F3, -1) >= 0)
                throw new Exception("config/fparms.json is missing bones (re-run tools/modelgen/gen-arms.js)");
            return rig;
        }
    }

    /// <summary>
    /// Poses the two arms every frame (called at the end of <see cref="ViewModelAnimator.ComputePose"/>; a 1:1 port of
    /// tools/shapepreview/arms-emu.js solve): hand targets from the gun anchors or the running clip's hand track (both evaluated
    /// with this frame's gun / part matrices, so a hand on the magazine or the pump rides with it), a 0.15 s cross-fade when a
    /// clip starts or stops, two-bone IK from the eye-space shoulder (which moves with sway and bob) with an elbow pole, and
    /// the finger poses. Outputs one eye-space matrix per bone and arm (mesh units of the bone-local mesh). Allocation free.
    /// </summary>
    public sealed class ArmsSolver
    {
        private const float D2R = GameMath.DEG2RAD;
        public readonly ArmsRig Rig;
        /// <summary>Bone matrices, eye space ([0] = right arm, [1] = left arm). Valid while <see cref="Active"/>.</summary>
        public readonly float[][][] Mats = new float[2][][];
        public bool Active { get; private set; }

        // last result per hand (cross-fade source) + blend state
        private readonly Vector3[] lastW = new Vector3[2], lastX = new Vector3[2], lastY = new Vector3[2];
        private readonly Vector3[] fromW = new Vector3[2], fromX = new Vector3[2], fromY = new Vector3[2];
        private readonly float[][] lastPose = { new float[VmHandPose.Count], new float[VmHandPose.Count] };
        private readonly float[][] fromPose = { new float[VmHandPose.Count], new float[VmHandPose.Count] };
        private readonly bool[] haveLast = new bool[2];
        private float blend;
        private bool handClip;   // v06p-pistols: a clip that drives the hands plays this frame (not a "grip" clip)
        private readonly float[] poseA = new float[VmHandPose.Count], poseB = new float[VmHandPose.Count], pose = new float[VmHandPose.Count];
        private readonly float[] tmp = Mat4f.Create();
        private readonly float[] vPos = new float[3], vX = new float[3], vY = new float[3];   // v051-hands3: blended anchor (per-pose variants)

        public ArmsSolver(ArmsRig rig)
        {
            Rig = rig;
            for (int h = 0; h < 2; h++)
            {
                Mats[h] = new float[rig.BoneCount][];
                for (int b = 0; b < rig.BoneCount; b++) Mats[h][b] = Mat4f.Create();
            }
        }

        /// <summary>
        /// Hook for decals on the gloves (gore flecks): the eye-space matrix of a hand bone, or null when the arms are not drawn this
        /// frame. Bone-local MESH units (shape / 16, multiply by the matrix like GunMat): the wrist is the origin, +X runs to the
        /// knuckles (<see cref="GloveBackX"/>), +Y is the back of the hand (surface at <see cref="GloveBackY"/>), the glove spans
        /// <see cref="GloveBackZ"/> across. The left matrix is mirrored (negative determinant). Same projection / FOV as GunMat.
        /// </summary>
        /// <remarks>v052-nativearms: with the Native style the same matrix carries the block hand; the patch then is the back of the block
        /// (<see cref="NativeArmsMeshes.BackX"/> ...), so the hook works unchanged for both styles.</remarks>
        public float[] HandMatrix(bool right) => Active && ViewModelRenderer.ArmsVisible ? Mats[right ? 0 : 1][Rig.Hand] : null;
        private static readonly float[] GlovedBackX = { 0.5f / 16f, 3.2f / 16f }, GlovedBackZ = { -1.1f / 16f, 1.05f / 16f };
        public static float[] GloveBackX => ViewModelRenderer.NativeArmsDrawn ? NativeArmsMeshes.BackX : GlovedBackX;
        public static float[] GloveBackZ => ViewModelRenderer.NativeArmsDrawn ? NativeArmsMeshes.BackZ : GlovedBackZ;
        public static float GloveBackY => ViewModelRenderer.NativeArmsDrawn ? NativeArmsMeshes.BackY : 0.53f / 16f;

        /// <summary>A clip started / stopped: fade the hands from where they are now (0.15 s, like the gun's clip cross-fade).</summary>
        public void ClipChanged()
        {
            for (int h = 0; h < 2; h++)
            {
                if (!haveLast[h]) continue;
                fromW[h] = lastW[h]; fromX[h] = lastX[h]; fromY[h] = lastY[h];
                Array.Copy(lastPose[h], fromPose[h], VmHandPose.Count);
            }
            blend = haveLast[0] && haveLast[1] ? 1f : 0f;
        }

        public void Reset()
        {
            Active = false;
            haveLast[0] = haveLast[1] = false;
            blend = 0f;
        }

        // ------------------------------------------------------------------ per frame
        public struct Frame
        {
            public VmGunConfig Gun;
            public VmArmsConfig Cfg;
            public VmMeshSet Set;
            public float[] GunMat, MotionMat;
            public float[][] PartMats;
            public int PartCount;
            public VmClip Clip;
            public float ClipT, Sprint, Dt;
            /// <summary>v051-hands3: smoothed ADS weight (the gun pose's adsE), for the anchors' per-pose variants.</summary>
            public float Ads;
            public bool Foregrip;
            /// <summary>v060-fix-aim: the Native arm style is drawn (anchors with a "native" position use it).</summary>
            public bool Native;
            public bool GripGl;   // v06-launchers: M203 mounted (left hand on gripLgl)
        }

        public void Solve(ref Frame f)
        {
            Active = false;
            if (f.Gun == null || f.Cfg == null || !f.Cfg.Enabled || f.Gun.Anchors.Count == 0) return;
            blend = Math.Max(0f, blend - f.Dt / 0.15f);
            handClip = f.Clip != null && !f.Clip.Grip;   // v06p-pistols: a "grip" clip (revolver shot) leaves the hands as if no clip played
            for (int h = 0; h < 2; h++)
            {
                bool right = h == 0;
                VmHandKey[] keys = !handClip ? (right ? null : f.Gun.LeftIdle) : (right ? f.Clip.HandsR : f.Clip.HandsL);
                if (!SampleHand(ref f, right, keys, f.ClipT, out Vector3 W, out Vector3 X, out Vector3 Y)) return;
                if (right && keys == null && !handClip && f.Sprint > 0f) LerpPose(pose, pose, f.Cfg.Pose(f.Cfg.OffPose(Anchor(ref f, true, null)?.Pose)).V, f.Sprint);   // v06p-pistols: the grip's own off pose
                if (blend > 0f && haveLast[h])
                {
                    float k = 1f - Smooth(blend);
                    W = Vector3.Lerp(fromW[h], W, k);
                    X = Vector3.Normalize(Vector3.Lerp(fromX[h], X, k));
                    Y = Ortho(Vector3.Lerp(fromY[h], Y, k), X);
                    LerpPose(pose, fromPose[h], pose, k);
                }
                lastW[h] = W; lastX[h] = X; lastY[h] = Y; haveLast[h] = true;
                Array.Copy(pose, lastPose[h], VmHandPose.Count);

                VmArmsCat ac = f.Gun.Arms;
                float[] sh = right ? ac.ShoulderR : ac.ShoulderL, po = right ? ac.PoleR : ac.PoleL;
                float[] ads = f.Gun.AdsShoulder;   // v051-hands3: the shoulders stay with the butt when the ADS eye comes forward onto the comb
                float sx = sh[0], sy = sh[1], sz = sh[2];
                if (ads != null && f.Ads > 0f) { sx += ads[0] * f.Ads; sy += ads[1] * f.Ads; sz += ads[2] * f.Ads; }
                Vector3 S = Point(f.MotionMat, sx, sy, -sz);
                Vector3 P = Vector3.Normalize(Dir(f.MotionMat, po[0], po[1], -po[2]));
                SolveArm(Mats[h], right, W, X, Y, pose, S, P, f.Gun.Scale, ac.StretchMax, ac.HandScale, ac.ArmGirth);
            }
            Active = true;
        }

        /// <summary>Hand target + finger pose for one hand at clip time t (or the rest grip without a track).</summary>
        private bool SampleHand(ref Frame f, bool right, VmHandKey[] keys, float t, out Vector3 W, out Vector3 X, out Vector3 Y)
        {
            W = X = Y = default;
            if (keys == null || keys.Length == 0)
            {
                if (!Target(ref f, right, null, out W, out X, out Y)) return false;
                Array.Copy(f.Cfg.Pose(DefaultPose(ref f, right, null)).V, pose, VmHandPose.Count);
                return true;
            }
            int i = 0;
            if (t <= keys[0].T) { i = -1; }
            else { while (i + 1 < keys.Length && t > keys[i + 1].T) i++; }
            if (i < 0 || i + 1 >= keys.Length)
            {
                VmHandKey k = i < 0 ? keys[0] : keys[keys.Length - 1];
                if (!Target(ref f, right, k, out W, out X, out Y)) return false;
                Array.Copy(f.Cfg.Pose(k.Pose ?? DefaultPose(ref f, right, k.At)).V, pose, VmHandPose.Count);
                return true;
            }
            VmHandKey a = keys[i], b = keys[i + 1];
            if (!Target(ref f, right, a, out Vector3 Wa, out Vector3 Xa, out Vector3 Ya)) return false;
            if (!Target(ref f, right, b, out Vector3 Wb, out Vector3 Xb, out Vector3 Yb)) return false;
            float span = b.T - a.T, x = span <= 1e-6f ? 1f : (t - a.T) / span, e = VmEase.Apply(b.Ease, x);
            W = Vector3.Lerp(Wa, Wb, e);
            X = Vector3.Normalize(Vector3.Lerp(Xa, Xb, e));
            Y = Ortho(Vector3.Lerp(Ya, Yb, e), X);
            Array.Copy(f.Cfg.Pose(a.Pose ?? DefaultPose(ref f, right, a.At)).V, poseA, VmHandPose.Count);
            Array.Copy(f.Cfg.Pose(b.Pose ?? DefaultPose(ref f, right, b.At)).V, poseB, VmHandPose.Count);
            LerpPose(pose, poseA, poseB, e);
            return true;
        }

        private static bool IsRest(string at) => at == null || at == "rest";

        private string DefaultPose(ref Frame f, bool right, string at)
        {
            VmAnchor an = Anchor(ref f, right, at);
            if (right && (IsRest(at) || at == "gripR")) return handClip ? f.Cfg.OffPose(an?.Pose) : an?.Pose ?? "grip";   // v06p-pistols: per-grip off pose (pistolTriggerOff)
            return an?.Pose ?? "grip";
        }

        private static VmAnchor Anchor(ref Frame f, bool right, string at)
        {
            string rest = right ? "gripR" : f.Gun.LeftRest ?? (f.GripGl && f.Gun.Anchors.ContainsKey("gripLgl") ? "gripLgl"   // v06-launchers
                : f.Foregrip && f.Gun.Anchors.ContainsKey("gripLfg") ? "gripLfg" : "gripL");
            if (!IsRest(at) && f.Gun.Anchors.TryGetValue(at, out VmAnchor a)) return a;
            return f.Gun.Anchors.TryGetValue(rest, out a) ? a : null;
        }

        /// <summary>Eye-space wrist position and hand axes for one key (null = rest grip).</summary>
        private bool Target(ref Frame f, bool right, VmHandKey k, out Vector3 W, out Vector3 X, out Vector3 Y)
        {
            W = X = Y = default;
            if (k != null && k.Eye)
            {
                W = new Vector3(k.EyePos[0], k.EyePos[1], -k.EyePos[2]);
                X = Vector3.Normalize(new Vector3(k.EyeX[0], k.EyeX[1], -k.EyeX[2]));
                Y = Ortho(new Vector3(k.EyeY[0], k.EyeY[1], -k.EyeY[2]), X);
            }
            else
            {
                VmAnchor an = Anchor(ref f, right, k?.At);
                if (an == null) return false;
                float[] m = f.GunMat;
                if (an.Part != null && f.Set != null)
                {
                    int pi = f.Set.IndexOf(an.Part);
                    if (pi >= 0 && pi < f.PartCount) m = f.PartMats[pi];
                }
                float ox = k?.Ox ?? 0f, oy = k?.Oy ?? 0f, oz = k?.Oz ?? 0f;
                float[] ap = f.Native && an.NativePos != null ? an.NativePos : an.Pos, ax = an.X, ay = an.Y;   // v060-fix-aim: Native wrist
                if (an.HasVariants) { an.Resolve(f.Ads, f.Sprint, vPos, vX, vY, ap); ap = vPos; ax = vX; ay = vY; }   // v051-hands3: ADS / sprint variants
                W = Point(m, (ap[0] + ox) / 16f, (ap[1] + oy) / 16f, (ap[2] + oz) / 16f);
                X = Vector3.Normalize(Dir(m, ax[0], ax[1], ax[2]));
                Y = Ortho(Dir(m, ay[0], ay[1], ay[2]), X);
            }
            if (k != null && k.HasRot)
            {
                // extra rotation about the hand axes: v' = basis * Rx * Ry * Rz * v
                Vector3 Z = right ? Vector3.Cross(X, Y) : -Vector3.Cross(X, Y);
                Vector3 lx = RotLocal(new Vector3(1, 0, 0), k.Rx, k.Ry, k.Rz), ly = RotLocal(new Vector3(0, 1, 0), k.Rx, k.Ry, k.Rz);
                Vector3 nx = X * lx.X + Y * lx.Y + Z * lx.Z, ny = X * ly.X + Y * ly.Y + Z * ly.Z;
                X = Vector3.Normalize(nx);
                Y = Ortho(ny, X);
            }
            return true;
        }

        private static Vector3 RotLocal(Vector3 v, float rx, float ry, float rz)
        {
            float c, s, x = v.X, y = v.Y, z = v.Z, t;
            c = MathF.Cos(rz * D2R); s = MathF.Sin(rz * D2R); t = x * c - y * s; y = x * s + y * c; x = t;
            c = MathF.Cos(ry * D2R); s = MathF.Sin(ry * D2R); t = x * c + z * s; z = -x * s + z * c; x = t;
            c = MathF.Cos(rx * D2R); s = MathF.Sin(rx * D2R); t = y * c - z * s; z = y * s + z * c; y = t;
            return new Vector3(x, y, z);
        }

        // ------------------------------------------------------------------ IK + skeleton
        private void SolveArm(float[][] M, bool right, Vector3 W, Vector3 Xh, Vector3 Yh, float[] ps, Vector3 S, Vector3 pole, float s, float stretchMax, float hs = 1f, float ag = 1f)
        {
            ArmsRig R = Rig;
            float mirror = right ? 1f : -1f;
            float L1 = R.UpperLen / 16f * s, L2 = R.ForeLen / 16f * s;
            Vector3 sw = W - S;
            float d = sw.Length();
            Vector3 u = d > 1e-6f ? sw / d : new Vector3(0, 0, -1);
            float k = 1f;
            if (d > (L1 + L2) * 0.999f) k = Math.Min(stretchMax, d / ((L1 + L2) * 0.999f));
            float l1 = L1 * k, l2 = L2 * k;
            d = Math.Min(d, (l1 + l2) * 0.999f);
            float a = (l1 * l1 - l2 * l2 + d * d) / (2f * d), hh = MathF.Sqrt(Math.Max(0f, l1 * l1 - a * a));
            Vector3 p = pole - u * Vector3.Dot(pole, u);
            p = p.LengthSquared() < 1e-12f ? Vector3.Normalize(Vector3.Cross(u, new Vector3(0, 0, 1))) : Vector3.Normalize(p);
            Vector3 E = S + u * a + p * hh;
            Vector3 Wr = S + u * d;
            Vector3 Xf = Vector3.Normalize(Wr - E);
            Vector3 Yf = Yh - Xf * Vector3.Dot(Yh, Xf);
            Yf = Yf.LengthSquared() < 1e-8f ? Vector3.Normalize(Vector3.Cross(p, Xf)) : Vector3.Normalize(Yf);
            Vector3 Xu = Vector3.Normalize(E - S);
            Vector3 Yu = Yf - Xu * Vector3.Dot(Yf, Xu);
            Yu = Yu.LengthSquared() < 1e-8f ? Vector3.Normalize(Vector3.Cross(p, Xu)) : Vector3.Normalize(Yu);

            float g = s * hs;
            Basis(M[R.Upper], Xu, Yu, Vector3.Cross(Xu, Yu) * mirror, S, s * k, s * ag);
            Basis(M[R.Fore], Xf, Yf, Vector3.Cross(Xf, Yf) * mirror, E, s * k, s * ag);
            Basis(M[R.Hand], Xh, Yh, Vector3.Cross(Xh, Yh) * mirror, W, g, g);

            Child(M, R.Thumb1, ps[0], -ps[1], ps[2], 1);   // yaw (Y), pitch (Z, towards the palm), roll (X)
            Child(M, R.Thumb2, 0f, -ps[3], 0f, 2);
            for (int fi = 0; fi < 4; fi++)
            {
                int o = 4 + fi * 4;
                Child(M, R.F1[fi], -ps[o + 3], -ps[o], 0f, 3);
                Child(M, R.F2[fi], 0f, -ps[o + 1], 0f, 2);
                Child(M, R.F3[fi], 0f, -ps[o + 2], 0f, 2);
            }
        }

        /// <param name="mode">1 = Y, Z, X (thumb base); 2 = Z only (finger joints); 3 = Y then Z (finger base: spread, curl)</param>
        private void Child(float[][] M, int bone, float ry, float rz, float rx, int mode)
        {
            float[] dst = M[bone], par = M[Rig.Parent[bone]];
            float[] j = Rig.Joint[bone];
            Mat4f.Translate(dst, par, j[0], j[1], j[2]);
            if (mode != 2 && ry != 0f) Mat4f.RotateY(dst, dst, ry * D2R);
            if (rz != 0f) Mat4f.RotateZ(dst, dst, rz * D2R);
            if (mode == 1 && rx != 0f) Mat4f.RotateX(dst, dst, rx * D2R);
        }

        private static void Basis(float[] m, Vector3 X, Vector3 Y, Vector3 Z, Vector3 T, float sx, float s)
        {
            m[0] = X.X * sx; m[1] = X.Y * sx; m[2] = X.Z * sx; m[3] = 0;
            m[4] = Y.X * s; m[5] = Y.Y * s; m[6] = Y.Z * s; m[7] = 0;
            m[8] = Z.X * s; m[9] = Z.Y * s; m[10] = Z.Z * s; m[11] = 0;
            m[12] = T.X; m[13] = T.Y; m[14] = T.Z; m[15] = 1;
        }

        // ------------------------------------------------------------------ helpers
        private static Vector3 Point(float[] m, float x, float y, float z) =>
            new Vector3(m[0] * x + m[4] * y + m[8] * z + m[12], m[1] * x + m[5] * y + m[9] * z + m[13], m[2] * x + m[6] * y + m[10] * z + m[14]);
        private static Vector3 Dir(float[] m, float x, float y, float z) =>
            new Vector3(m[0] * x + m[4] * y + m[8] * z, m[1] * x + m[5] * y + m[9] * z, m[2] * x + m[6] * y + m[10] * z);
        private static Vector3 Ortho(Vector3 y, Vector3 x)
        {
            Vector3 r = y - x * Vector3.Dot(x, y);
            return r.LengthSquared() < 1e-10f ? Vector3.Normalize(Vector3.Cross(x, new Vector3(0, 0, 1))) : Vector3.Normalize(r);
        }
        private static void LerpPose(float[] dst, float[] a, float[] b, float t)
        {
            for (int i = 0; i < VmHandPose.Count; i++) dst[i] = a[i] + (b[i] - a[i]) * t;
        }
        private static float Smooth(float x) { x = GameMath.Clamp(x, 0f, 1f); return x * x * (3f - 2f * x); }
    }
}
