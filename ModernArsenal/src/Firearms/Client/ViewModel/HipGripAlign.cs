using System;
using Newtonsoft.Json.Linq;

namespace ModernArsenal.Firearms.Client.ViewModel
{
    /// <summary>
    /// v06p-pistols: hand-normalized hip pose. The view-model poses place the gun by its SIGHT point (ViewModelAnimator: ... S(scale) ·
    /// T(-sight)), so at the hip a pistol whose grip sits further from its sight than the reference gun's (a long Desert Eagle, a short
    /// M9) moved the shooter's hands: the M9's hands were 6 cm further out (higher and more to the left on screen), the Deagle's 4 cm
    /// closer, lower and more to the right.
    ///
    /// With <c>"hipAlign": "&lt;reference gun id&gt;"</c> (viewmodel.json categories.&lt;cat&gt; or guns.&lt;id&gt;; null on a gun opts out) the
    /// hip and sprint poses place the gun by the point that has the same offset from its firing hand as the reference gun's sight has
    /// from the reference gun's firing hand:
    ///   hipPoint = hand − (refHand − refSight)        (shape units, gun-local)
    /// hand = the palm centre of the right-hand grip anchor: wrist (anchors.gripR.pos) + X (towards the knuckles) · 1.65 · handScale, half
    /// way to the knuckles (derive-anchors.js puts them 3.3 · handScale from the wrist). So every gun's firing hand lands exactly where the
    /// reference gun's does, whatever its size; the palm centre (not the wrist) also absorbs a different grip rake (the revolver's). The point blends to the real sight as ADS
    /// comes in (<see cref="Blend"/>), so the ADS sight alignment (sight / adsDist / sightHeight, optics) is unchanged: at full ADS the
    /// gun is placed by its sight, as before. For the reference gun itself hipPoint == its sight (no change).
    /// Pure logic (unit tested); the emulator (tools/shapepreview/viewmodel-emu.js) mirrors it.
    /// </summary>
    public static class HipGripAlign
    {
        /// <summary>Half the wrist-to-knuckle distance of the hand model (derive-anchors.js: 3.3 shape units at hand scale 1).</summary>
        public const float PalmCentre = 1.65f;

        /// <summary>Palm centre of a hand anchor: wrist + normalize(x) · 1.65 · handScale (shape units). Null when the wrist is missing.</summary>
        public static float[] Hand(float[] wrist, float[] x, float handScale)
        {
            if (wrist == null || wrist.Length < 3) return null;
            var p = new[] { wrist[0], wrist[1], wrist[2] };
            if (x == null || x.Length < 3) return p;
            float l = (float)Math.Sqrt(x[0] * x[0] + x[1] * x[1] + x[2] * x[2]);
            if (l < 1e-6f) return p;
            float k = PalmCentre * handScale / l;
            for (int i = 0; i < 3; i++) p[i] += x[i] * k;
            return p;
        }

        /// <summary>hipPoint = hand − (refHand − refSight), shape units. Null when any input is missing.</summary>
        public static float[] HipPoint(float[] hand, float[] refHand, float[] refSight)
        {
            if (hand == null || refHand == null || refSight == null || hand.Length < 3 || refHand.Length < 3 || refSight.Length < 3) return null;
            var p = new float[3];
            for (int i = 0; i < 3; i++) p[i] = hand[i] - (refHand[i] - refSight[i]);
            return p;
        }

        /// <summary>
        /// The point (mesh units = shape / 16) the pose translation places this frame: the hip point at the hip / sprint (adsE 0), the
        /// sight at full ADS (adsE 1), linear in between (the same weight the pose position itself is blended with). No hip point = the sight.
        /// </summary>
        public static void Blend(float[] hipPointShape, float[] sightMesh, float adsE, out float x, out float y, out float z)
        {
            if (hipPointShape == null) { x = sightMesh[0]; y = sightMesh[1]; z = sightMesh[2]; return; }
            float k = 1f - Math.Clamp(adsE, 0f, 1f);
            x = sightMesh[0] + (hipPointShape[0] / 16f - sightMesh[0]) * k;
            y = sightMesh[1] + (hipPointShape[1] / 16f - sightMesh[1]) * k;
            z = sightMesh[2] + (hipPointShape[2] / 16f - sightMesh[2]) * k;
        }

        /// <summary>
        /// Resolves the hip point of one gun from the raw config: <paramref name="refId"/> = the merged "hipAlign" value (null = off).
        /// The reference gun's hand comes from its guns.&lt;ref&gt;.anchors.gripR (pos, x) and its sight is its guns.&lt;ref&gt;.sight (or its
        /// category's "sight"); the gun's own hand from <paramref name="wrist"/> / <paramref name="x"/> (its merged gripR anchor). Both use
        /// <paramref name="handScale"/> (same category). Returns null (and a reason) when the reference is unknown or lacks a gripR anchor /
        /// sight point: the gun then keeps the plain sight placement.
        /// </summary>
        public static float[] Resolve(string refId, float[] wrist, float[] x, float handScale, JObject guns, JObject categories, string refCategory, out string error)
        {
            error = null;
            if (string.IsNullOrEmpty(refId) || wrist == null) return null;
            if (guns?[refId] is not JObject rg) { error = "unknown reference gun " + refId; return null; }
            JToken ra = (rg["anchors"] as JObject)?["gripR"];
            float[] refWrist = Json.Vec(ra?["pos"]);
            float[] refSight = Json.Vec(rg["sight"]) ?? (refCategory != null ? Json.Vec((categories?[refCategory] as JObject)?["sight"]) : null);
            if (refWrist == null || refSight == null) { error = "reference gun " + refId + " has no anchors.gripR.pos or sight"; return null; }
            return HipPoint(Hand(wrist, x, handScale), Hand(refWrist, Json.Vec(ra?["x"]), handScale), refSight);
        }
    }
}
