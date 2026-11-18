using System;
using Vintagestory.API.Client;
using Vintagestory.API.MathTools;

namespace ModernArsenal.Firearms.Client
{
    /// <summary>
    /// Camera recoil: each shot queues a pitch-up / random-yaw kick that is applied over a few frames; after the player stops
    /// firing, 60 % of the accumulated climb returns over 0.3 s (DESIGN section 3 recoilRecovery).
    /// VS quirk: the client camera is driven by Entity.Pos.Pitch/Yaw AND the input mirrors (IInputAPI.MousePitch/MouseYaw, which
    /// ClientMain re-applies every frame). Both must be changed together or the next mouse update snaps the kick away.
    /// Pitch: level = PI, smaller = up, clamped to [1.5857964, 4.697389] like the engine does.
    /// </summary>
    public class RecoilController
    {
        private const float PitchMin = 1.5857964f, PitchMax = 4.697389f;
        private const float ApplyRate = 28f;          // 1/s: kick reaches ~95 % within ~0.1 s
        private const float RecoverFraction = 0.6f;
        private const float RecoverSeconds = 0.3f;
        private const long RecoverDelayMs = 110;

        private readonly ICoreClientAPI capi;
        private readonly Random rand = new Random();

        private float pendingPitch, pendingYaw;   // radians still to apply (pitch positive = up)
        private float climbed;                    // radians climbed since the last recovery
        private float recoverLeft, recoverRate;
        private long lastShotMs;

        public RecoilController(ICoreClientAPI capi) { this.capi = capi; }

        public void Kick(float pitchDeg, float yawDeg)
        {
            pendingPitch += pitchDeg * GameMath.DEG2RAD;
            pendingYaw += (float)(rand.NextDouble() * 2 - 1) * yawDeg * GameMath.DEG2RAD;
            lastShotMs = capi.ElapsedMilliseconds;
            recoverLeft = 0f; // a new shot interrupts the recovery; the climb keeps accumulating
        }

        public void Update(float dt)
        {
            var ent = capi.World?.Player?.Entity;
            if (ent == null) return;

            if (Math.Abs(pendingPitch) > 1e-5f || Math.Abs(pendingYaw) > 1e-5f)
            {
                float k = Math.Min(1f, dt * ApplyRate);
                float p = pendingPitch * k, y = pendingYaw * k;
                pendingPitch -= p;
                pendingYaw -= y;
                if (Math.Abs(pendingPitch) < 1e-5f) pendingPitch = 0f;
                if (Math.Abs(pendingYaw) < 1e-5f) pendingYaw = 0f;
                climbed += p;
                Rotate(-p, y);
            }
            else if (climbed > 0f && recoverLeft <= 0f && capi.ElapsedMilliseconds - lastShotMs > RecoverDelayMs)
            {
                recoverLeft = climbed * RecoverFraction;
                recoverRate = recoverLeft / RecoverSeconds;
                climbed = 0f;
            }

            if (recoverLeft > 0f)
            {
                float step = Math.Min(recoverLeft, recoverRate * dt);
                recoverLeft -= step;
                Rotate(step, 0f);
            }
        }

        public void Reset()
        {
            pendingPitch = pendingYaw = climbed = recoverLeft = 0f;
        }

        /// <param name="dPitch">radians, positive = down</param>
        /// <param name="dYaw">radians</param>
        private void Rotate(float dPitch, float dYaw)
        {
            var ent = capi.World.Player.Entity;
            if (!capi.Input.MouseGrabbed) return; // camera is not under mouse control (GUI open): don't fight it
            ent.Pos.Pitch = GameMath.Clamp(ent.Pos.Pitch + dPitch, PitchMin, PitchMax);
            capi.Input.MousePitch = ent.Pos.Pitch;
            if (dYaw != 0f)
            {
                capi.Input.MouseYaw += dYaw;
                ent.Pos.Yaw = capi.Input.MouseYaw;
            }
        }
    }
}
