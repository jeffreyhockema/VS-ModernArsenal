using System;
using System.Collections.Generic;
using Vintagestory.API.Common;
using Vintagestory.API.Common.Entities;
using Vintagestory.API.MathTools;
using ModernArsenal.Firearms.Client;
using ModernArsenal.Gore.Body;

namespace ModernArsenal.Firearms.Ballistics
{
    /// <summary>
    /// v0.500 (PvP): the server's pose of a player holding a gun gets the same upper-torso bend with the look pitch that every client
    /// draws (<see cref="TpAimFollow"/>, up to 38 degrees). Without it a player aiming up or down had the head 0.25-0.3 m away from where
    /// the shooter saw it, far outside the 0.08 m HitForgiveness, so precise hits on the head missed. The bend is applied to the posed
    /// element matrices exactly as the animator would with <c>degOffZ</c> on the UpperTorso: its local transform is evaluated with and
    /// without the offset, and the difference moves the torso and everything on it (arms, gun, neck, head).
    /// </summary>
    internal static class AimBend
    {
        public const string Torso = "UpperTorso";

        /// <summary>Server only: bends <paramref name="mats"/> (BodyShapeInfo order) of a player pose when that player's torso follows the aim.</summary>
        public static bool ApplyServer(Entity e, BodyShapeInfo info, float[] mats)
        {
            if (e?.World?.Side != EnumAppSide.Server || e is not EntityPlayer ep) return false;
            IAnimationManager am = ep.AnimManager;
            if (!TpAimFollow.Bends(ep, am)) return false;
            if (!info.IndexByName.TryGetValue(Torso, out int idx)) return false;
            double deg = TpAimFollow.BendDeg(ep.Pos.Pitch);
            if (Math.Abs(deg) < 0.01) return false;
            ElementPose pose = am.Animator?.GetPosebyName(Torso);
            return Apply(info, mats, idx, pose, deg);
        }

        /// <summary>
        /// Sets the Z offset of element <paramref name="idx"/> to <paramref name="deg"/> in already posed matrices (the element's current
        /// pose <paramref name="pose"/>, null = rest) and carries the change to its whole subtree.
        /// </summary>
        public static bool Apply(BodyShapeInfo info, float[] mats, int idx, ElementPose pose, double deg)
        {
            if (info == null || mats == null || idx < 0 || idx >= info.Count || mats.Length < info.Count * 16) return false;
            ShapeElement el = info.Elements[idx];
            ElementPose tf = pose ?? new ElementPose { ForElement = el };
            float keep = tf.degOffZ;
            var l0 = new float[16];
            var l1 = new float[16];
            try
            {
                Mat4f.Identity(l0);
                el.GetLocalTransformMatrix(info.AnimVersion, l0, pose);
                tf.degOffZ = (float)deg;
                Mat4f.Identity(l1);
                el.GetLocalTransformMatrix(info.AnimVersion, l1, tf);
            }
            finally { tf.degOffZ = keep; }

            // G = M * inv(L0) * L1 * inv(M): M = parent * L0 becomes parent * L1, and every descendant (M * X) becomes G * M * X
            var m = new float[16];
            Array.Copy(mats, idx * 16, m, 0, 16);
            var inv = new float[16];
            if (Mat4f.Invert(inv, l0) == null) return false;
            var mInv = new float[16];
            if (Mat4f.Invert(mInv, m) == null) return false;
            var g = new float[16];
            var t = new float[16];
            Mat4f.Mul(t, m, inv);
            Mat4f.Mul(g, t, l1);
            Mat4f.Mul(t, g, mInv);
            Array.Copy(t, g, 16);

            var sub = new List<int>(info.Count);
            info.CollectSubtree(idx, sub);
            var cur = new float[16];
            foreach (int i in sub)
            {
                Array.Copy(mats, i * 16, cur, 0, 16);
                Mat4f.Mul(t, g, cur);
                Array.Copy(t, 0, mats, i * 16, 16);
            }
            return true;
        }
    }
}
