using System;
using Vintagestory.API.Client;
using Vintagestory.API.Common;
using ModernArsenal.Shared;

namespace ModernArsenal.Firearms.Client
{
    /// <summary>
    /// LEGACY / FALLBACK view model, used only when the custom first-person renderer (ViewModel/ViewModelRenderer) is not active:
    /// immersive first-person mode, or a gun whose view-model mesh could not be built. It moves the vanilla held item.
    /// Procedural first-person gun motion (no skeletal animation): sight pose while aiming, recoil kick, reload/unjam dip and
    /// tilt, a short pump/bolt cycle tilt. Applied in MAItemFirearm.OnBeforeRender to a CLONED renderinfo.Transform, because
    /// renderinfo.Transform is the item's shared tpHandTransform (mutating it would move every copy of the gun forever).
    /// In 1.22 the first-person gun uses the same HandTp render path as third person, so this only runs for the local player's
    /// active slot while the camera is first person.
    /// </summary>
    public class LegacyViewModel
    {
        private float kick;                 // 0..1, decays quickly
        private double reloadStart, reloadEnd; // seconds (client clock), shared by reload and unjam
        private double cycleStart, cycleEnd;
        private double now;

        public void Update(float dt)
        {
            now += dt;
            kick = Math.Max(0f, kick - dt * 9f);
        }

        public void Kick(float strength = 1f) => kick = Math.Min(1.5f, kick + strength);

        /// <summary>Plays the dip for <paramref name="seconds"/> (reload, per-shell reload or unjam).</summary>
        public void StartDip(float seconds)
        {
            reloadStart = now;
            reloadEnd = now + Math.Max(0.1, seconds);
        }

        public void StopDip() => reloadEnd = 0;

        public void StartCycle(float seconds)
        {
            cycleStart = now;
            cycleEnd = now + Math.Max(0.1, seconds);
        }

        public void Reset()
        {
            kick = 0f;
            reloadEnd = cycleEnd = 0;
        }

        /// <summary>0..1..0 bump over an interval (sin curve), 0 outside it.</summary>
        private float Bump(double start, double end)
        {
            if (now >= end || end <= start) return 0f;
            double t = (now - start) / (end - start);
            // Fast in, hold, fast out
            return (float)Math.Min(1.0, Math.Sin(Math.PI * t) * 1.6);
        }

        /// <summary>
        /// Rotation of the seraph's RightHand attachment point (EntityShapeRenderer.RenderItem adds it to tpHandTransform.Rotation).
        /// Read from the player's animator when available; the vanilla seraph value is (0, -180, 0).
        /// </summary>
        public static float HandApRotX = 0f, HandApRotY = -180f, HandApRotZ = 0f;

        /// <summary>
        /// The held-item chain is ModelMat * Anchor * T(o) S T(ap + t) R(ap.rot + r) T(-o) (EntityShapeRenderer.RenderItem), so:
        ///  - the ADS offsets are plain additions to t / r (precomputed per gun by tools/shapepreview/derive-transforms.js);
        ///  - kick and dip must happen in the GUN's frame: a model-space shift d is t += R*d (R = rotation of the chain, in
        ///    item mesh units = blocks / scale), a model-space rotation is R' = R * Rx(roll) * Rz(climb), turned back into
        ///    XYZ Euler angles (Mat4f.RotateByXYZ order). Rotations pivot about the transform origin, which is the grip.
        /// </summary>
        public void Apply(ref ItemRenderInfo renderinfo, FirearmProps props, float adsT)
        {
            if (renderinfo?.Transform == null) return;
            FirearmViewModel vm = props.ViewModel;

            // Clone: never touch the shared original (a tiny per-frame allocation, only for the local first-person gun).
            ModelTransform t = renderinfo.Transform.Clone();
            t.EnsureDefaultValues();

            float ease = adsT * adsT * (3f - 2f * adsT);
            float dip = Bump(reloadStart, reloadEnd);
            float cyc = Bump(cycleStart, cycleEnd) * 0.5f;
            float k = kick * (1f - 0.5f * ease);

            // 1. sight pose (transform space)
            t.Translation.X += vm.AdsX * ease;
            t.Translation.Y += vm.AdsY * ease;
            t.Translation.Z += vm.AdsZ * ease;
            t.Rotation.X += vm.AdsRotX * ease;
            t.Rotation.Y += vm.AdsRotY * ease;
            t.Rotation.Z += vm.AdsRotZ * ease;

            float climb = vm.KickRot * k;
            float roll = vm.DipRoll * (dip + cyc);
            float back = vm.KickBack * k;
            float down = vm.DipY * dip;
            if (climb != 0f || roll != 0f || back != 0f || down != 0f)
            {
                // 2. kick / dip in the gun's frame
                float scale = Math.Max(0.01f, t.ScaleXYZ.X);
                double[] r = EulerXyz(HandApRotX + t.Rotation.X, HandApRotY + t.Rotation.Y, HandApRotZ + t.Rotation.Z);
                // model-space translation (muzzle = +X, up = +Y), blocks -> mesh units
                double dx = -back / scale, dy = down / scale;
                t.Translation.X += (float)(r[0] * dx + r[1] * dy);
                t.Translation.Y += (float)(r[3] * dx + r[4] * dy);
                t.Translation.Z += (float)(r[6] * dx + r[7] * dy);
                // model-space rotation: roll about the barrel, then climb about the gun's lateral axis
                double[] m = Mul(r, Mul(EulerXyz(roll, 0, 0), EulerXyz(0, 0, climb)));
                ToEulerXyz(m, out float ex, out float ey, out float ez);
                t.Rotation.X = ex - HandApRotX;
                t.Rotation.Y = ey - HandApRotY;
                t.Rotation.Z = ez - HandApRotZ;
            }

            renderinfo.Transform = t;
        }

        // ---- 3x3 rotation helpers, row-major, R = Rx * Ry * Rz (= Mat4f.RotateByXYZ)
        private const double D2R = Math.PI / 180.0;

        private static double[] EulerXyz(double xDeg, double yDeg, double zDeg)
        {
            double cx = Math.Cos(xDeg * D2R), sx = Math.Sin(xDeg * D2R), cy = Math.Cos(yDeg * D2R), sy = Math.Sin(yDeg * D2R), cz = Math.Cos(zDeg * D2R), sz = Math.Sin(zDeg * D2R);
            return new[]
            {
                cy * cz,                 -cy * sz,                 sy,
                sx * sy * cz + cx * sz,  -sx * sy * sz + cx * cz,  -sx * cy,
                -cx * sy * cz + sx * sz, cx * sy * sz + sx * cz,   cx * cy,
            };
        }

        private static double[] Mul(double[] a, double[] b)
        {
            var o = new double[9];
            for (int i = 0; i < 3; i++)
                for (int j = 0; j < 3; j++)
                    o[i * 3 + j] = a[i * 3] * b[j] + a[i * 3 + 1] * b[3 + j] + a[i * 3 + 2] * b[6 + j];
            return o;
        }

        private static void ToEulerXyz(double[] m, out float x, out float y, out float z)
        {
            double sy = Math.Max(-1.0, Math.Min(1.0, m[2]));
            y = (float)(Math.Asin(sy) / D2R);
            if (Math.Abs(sy) < 0.99999)
            {
                x = (float)(Math.Atan2(-m[5], m[8]) / D2R);
                z = (float)(Math.Atan2(-m[1], m[0]) / D2R);
            }
            else
            {
                x = (float)(Math.Atan2(m[7], m[4]) / D2R);
                z = 0f;
            }
        }
    }
}
