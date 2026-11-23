using System;
using Vintagestory.API.Client;
using Vintagestory.API.Common;
using Vintagestory.API.MathTools;
using ModernArsenal.Shared;

namespace ModernArsenal.Firearms.Client
{
    /// <summary>
    /// Third person: a player holding a gun bends the upper torso (and with it the shouldered gun, the arms and the head) with
    /// the look pitch, so the barrel follows the aim line; vanilla only tilts the head. The local player's body also turns with
    /// the camera at once while a gun is held (vanilla lets it lag up to 69 degrees when standing still), so the shouldered gun
    /// points where the player looks. Other players' body yaw is synced from their own client, so they look the same.
    ///
    /// Done by wrapping the entity's head controller (AnimationManager.HeadController, called every frame right before the
    /// animator): the wrapped vanilla controller runs first, then the torso pitch offset (ElementPose.degOffZ, reset by the
    /// vanilla controller each frame) is added. Vanilla re-creates the controller when the player re-tesselates (clothes, skin),
    /// so <see cref="Ensure"/> re-wraps it whenever needed. Only the third-person animation manager is wrapped: first person is
    /// unaffected.
    /// </summary>
    public sealed class TpAimFollow : IHeadController
    {
        /// <summary>Fraction of the look pitch the torso follows (1 = the barrel stays on the aim line).</summary>
        public const float Follow = 0.9f;
        /// <summary>Clamp of the torso bend, degrees (a full 65 degree fold read as a bow; the head and neck take the rest).</summary>
        public const float MaxDeg = 38f;
        /// <summary>UpperTorso pivot relative to the eye (blocks: up, forward); MountPoints rotates third-person FX about it.</summary>
        public const double PivotUp = -0.45, PivotFwd = 0.016;

        private readonly IHeadController inner;
        private readonly EntityPlayer entity;
        private readonly IAnimationManager am;
        private readonly ICoreClientAPI capi;

        private TpAimFollow(IHeadController inner, EntityPlayer entity, IAnimationManager am, ICoreClientAPI capi)
        {
            this.inner = inner; this.entity = entity; this.am = am; this.capi = capi;
        }

        public float YawOffset { get => inner.YawOffset; set => inner.YawOffset = value; }
        public float PitchOffset { get => inner.PitchOffset; set => inner.PitchOffset = value; }

        /// <summary>Torso bend (degrees, + = down) for a pose at look pitch <paramref name="pitch"/> (radians, PI = level).</summary>
        public static double BendDeg(double pitch) => GameMath.Clamp((pitch - Math.PI) * GameMath.RAD2DEG * Follow, -MaxDeg, MaxDeg);

        public void OnFrame(float dt)
        {
            inner.OnFrame(dt);
            try { Apply(); }
            catch (Exception e) { SafeRun.Warn(capi.Logger, "client.tpaim", "Third-person aim follow failed", e); }
        }

        /// <summary>
        /// True when a player's torso follows the aim (holding a gun, alive, not mounted, not in the sprint carry). Both sides use it:
        /// the server bends its pose the same way for precise hits (<see cref="Ballistics.AimBend"/>).
        /// </summary>
        public static bool Bends(EntityPlayer e, IAnimationManager am)
        {
            if (e == null || am == null || !HoldsGun(e) || !e.Alive || e.MountedOn != null) return false;
            // sprint carry: the gun is lowered across the chest, no aim follow
            return am.ActiveAnimationsByAnimCode == null || !am.ActiveAnimationsByAnimCode.ContainsKey(SprintCodeOf(e));
        }

        private void Apply()
        {
            if (am.Animator == null || !Bends(entity, am)) return;
            bool self = entity.EntityId == capi.World.Player?.Entity?.EntityId;
            if (self && capi.Input.MouseGrabbed) entity.BodyYaw = entity.Pos.Yaw;
            double bend = BendDeg(entity.Pos.Pitch);
            ElementPose torso = am.Animator.GetPosebyName("UpperTorso");
            if (torso == null) return;
            torso.degOffZ = (float)bend;   // vanilla resets it every frame (and only sets it in immersive first person)
            // the head rides on the torso: it keeps only the share of vanilla's own pitch the torso did not take, so the eyes stay
            // near the aim line while the body bends less
            double total = (entity.Pos.Pitch - Math.PI) * GameMath.RAD2DEG;
            float rest = Math.Abs(total) < 0.5 ? 0f : (float)GameMath.Clamp(1.0 - bend / total, 0.0, 1.0);
            ElementPose neck = am.Animator.GetPosebyName("Neck"), head = am.Animator.GetPosebyName("Head");
            if (neck != null) neck.degOffZ *= rest;
            if (head != null) head.degOffZ *= rest;
        }

        private static bool HoldsGun(EntityPlayer e) => e.RightHandItemSlot?.Itemstack?.Collectible is MAItemFirearm;

        private static string SprintCodeOf(EntityPlayer e)
            => (e.RightHandItemSlot?.Itemstack?.Collectible as MAItemFirearm)?.Props?.SprintAnimation ?? "";

        /// <summary>Wraps the third-person head controller of every player holding a gun (cheap when already wrapped).</summary>
        private static long nextEnsureMs;

        public static void Ensure(ICoreClientAPI capi)
        {
            // v06r-client CLI-7: AllOnlinePlayers builds an array per call; scan about 4 times a second, not every frame.
            long now = capi.ElapsedMilliseconds;
            if (now < nextEnsureMs && nextEnsureMs - now < 1000) return;
            nextEnsureMs = now + 250;
            foreach (IPlayer p in capi.World.AllOnlinePlayers)
            {
                if (p?.Entity is not EntityPlayer e || !HoldsGun(e)) continue;
                AnimationManager am = e.TpAnimManager;
                IHeadController hc = am?.HeadController;
                if (hc == null || hc is TpAimFollow) continue;
                am.HeadController = new TpAimFollow(hc, e, am, capi);
            }
        }
    }
}
