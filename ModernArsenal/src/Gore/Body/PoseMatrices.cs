using System;
using System.Collections.Generic;
using Vintagestory.API.Common;
using Vintagestory.API.MathTools;

namespace ModernArsenal.Gore.Body
{
    /// <summary>
    /// v06p-gorefix. The element matrices of ONE entity, as its mesh is drawn this frame.
    ///
    /// <para><b>Why not <c>ElementPose.AnimModelMatrix</c>:</b> vanilla <c>Entity.OnTesselation</c> loads the animator with
    /// <c>AnimationCache.LoadAnimatorCached</c> whenever the shape was not cloned, and every animator of the same entity code + shape
    /// then shares ONE <c>ElementPose</c> tree (<c>AnimCacheEntry.RootPoses</c>). Each <c>calculateMatrices</c> writes its pose into
    /// that shared tree, so after <c>SystemRenderEntities</c> has animated every entity in turn, <c>AnimModelMatrix</c> holds the pose of
    /// whichever entity of that type was animated LAST (a living bear standing somewhere in view), not the one being looked at. Wounds
    /// placed with it floated where the standing bear's body would be, above a lying corpse.</para>
    ///
    /// <para><b>What is per entity:</b> the animator's joint array (<c>IAnimator.Matrices</c>: <c>TransformationMatrices</c>, or the
    /// default pose while no animation runs), the very array the GPU skins this entity's mesh with:
    /// <c>Joint[j] = AnimModelMatrix(joint element) * inverseModelTransform</c>, captured inside this entity's own
    /// <c>calculateMatrices</c>. Every element is skinned with the joint of its nearest animated ancestor (<c>ShapeElement.JointId</c>,
    /// inherited through <c>SetJointId</c>; 0 = no joint = identity), so its drawn model matrix is
    /// <c>Joint[JointId] * Bind</c>, with <c>Bind = inverse(inverseModelTransform)</c> the rest model matrix the mesh was tesselated in.
    /// (Server animators never allocate the joint array: there <see cref="Joints"/> is null and the callers keep their own paths.)</para>
    /// </summary>
    internal static class PoseMatrices
    {
        /// <summary>The per-entity joint array of a live animator, or null when it has none (server animators, no animator).</summary>
        public static float[] Joints(IAnimator anim)
        {
            if (anim == null) return null;
            try { return anim.Matrices; }
            catch (Exception) { return null; }
        }

        /// <summary>
        /// Pure: <c>out[outOff..] = joints[16 * jointId ..] * bind[bindOff..]</c> (column-major 4x4, like Mat4f). False when the joint
        /// slot is outside the array or was never computed (an all-zero slot: the array is allocated zeroed and only filled by the
        /// first <c>calculateMatrices</c>). <paramref name="outMat"/> must not overlap <paramref name="bind"/>.
        /// </summary>
        public static bool Compose(float[] joints, int jointId, float[] bind, int bindOff, float[] outMat, int outOff)
        {
            if (joints == null || bind == null || outMat == null || jointId < 0) return false;
            int j = jointId * 16;
            if (j + 16 > joints.Length || bindOff < 0 || bindOff + 16 > bind.Length || outOff < 0 || outOff + 16 > outMat.Length) return false;
            if (joints[j + 15] == 0f) return false;   // never computed (an affine matrix has 1 there)
            for (int c = 0; c < 4; c++)
            {
                float b0 = bind[bindOff + c * 4], b1 = bind[bindOff + c * 4 + 1], b2 = bind[bindOff + c * 4 + 2], b3 = bind[bindOff + c * 4 + 3];
                for (int r = 0; r < 4; r++)
                    outMat[outOff + c * 4 + r] = joints[j + r] * b0 + joints[j + 4 + r] * b1 + joints[j + 8 + r] * b2 + joints[j + 12 + r] * b3;
            }
            return true;
        }

        /// <summary><see cref="Compose(float[], int, float[], int, float[], int)"/> for whole 16-float arrays.</summary>
        public static bool Compose(float[] joints, int jointId, float[] bind, float[] outMat) => Compose(joints, jointId, bind, 0, outMat, 0);

        /// <summary>The bind (rest) model matrix of an element: the inverse of its cached <c>inverseModelTransform</c>. No allocation.</summary>
        public static bool TryBind(ShapeElement el, float[] outBind)
        {
            float[] inv = el?.inverseModelTransform;
            if (inv == null || inv.Length < 16 || outBind == null || outBind.Length < 16) return false;
            return Mat4f.Invert(outBind, inv) != null;
        }

        /// <summary>
        /// The drawn model matrix of <paramref name="el"/> for this animator (<paramref name="scratchBind"/>: 16 floats of scratch).
        /// False when the animator has no per-entity joints or they are not computed yet.
        /// </summary>
        public static bool TryElement(IAnimator anim, ShapeElement el, float[] scratchBind, float[] outMat)
        {
            float[] joints = Joints(anim);
            if (joints == null || el == null || !TryBind(el, scratchBind)) return false;
            return Compose(joints, el.JointId, scratchBind, outMat);
        }

        /// <summary>
        /// Fills <paramref name="mats"/> (16 floats per element, depth-first pose order = <see cref="BodyShapeInfo"/> order) with the drawn
        /// element matrices of this animator. False (mats partly written) when the animator has no per-entity joints, the tree does
        /// not match <paramref name="info"/>, or an element has no bind matrix; the caller then falls back.
        /// </summary>
        public static bool FillAll(IAnimator anim, BodyShapeInfo info, float[] mats, List<ElementPose> scratchFlat, float[] scratchBind)
        {
            if (!(anim is AnimatorBase ab) || ab.RootPoses == null || info == null || mats == null || mats.Length < info.Count * 16) return false;
            float[] joints = Joints(anim);
            if (joints == null) return false;
            scratchFlat.Clear();
            Flatten(ab.RootPoses, scratchFlat);
            if (scratchFlat.Count != info.Count) return false;
            for (int i = 0; i < scratchFlat.Count; i++)
            {
                // only the element (static shape data) is read from the shared pose tree, never its matrices
                ShapeElement el = scratchFlat[i].ForElement;
                if (!ReferenceEquals(el, info.Elements[i]) || !TryBind(el, scratchBind)) return false;
                if (!Compose(joints, el.JointId, scratchBind, 0, mats, i * 16)) return false;
            }
            return true;
        }

        private static void Flatten(List<ElementPose> poses, List<ElementPose> into)
        {
            if (poses == null) return;
            for (int i = 0; i < poses.Count; i++)
            {
                into.Add(poses[i]);
                Flatten(poses[i].ChildElementPoses, into);
            }
        }

        /// <summary>
        /// True when <paramref name="roots"/> is the pose tree of an <c>AnimationCache</c> entry, i.e. shared by every entity of that
        /// code + shape (its matrices belong to the entity animated last). Allocation-free; the cache holds one entry per type.
        /// </summary>
        public static bool IsSharedTree(ICoreAPI api, List<ElementPose> roots)
        {
            if (api?.ObjectCache == null || roots == null) return false;
            try
            {
                if (!api.ObjectCache.TryGetValue("animCache", out object o) || !(o is Dictionary<string, AnimCacheEntry> d)) return false;
                foreach (AnimCacheEntry v in d.Values) if (v != null && ReferenceEquals(v.RootPoses, roots)) return true;
                return false;
            }
            catch (InvalidOperationException) { return true; }   // modified while read: assume shared (the caller's safe path)
        }
    }
}
