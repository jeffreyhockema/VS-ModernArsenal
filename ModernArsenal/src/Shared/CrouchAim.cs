using System;

namespace ModernArsenal.Shared
{
    /// <summary>
    /// v06-smallwins: crouching steadies the aim. One pure factor used by the client (spread prediction, view-model sway) and the
    /// server (its spread floor, FirearmServer.SpreadLimits), so both agree. Server option <c>CrouchSpreadMult</c> (default 0.7).
    /// Standing still crouched gets the full bonus; crouch-WALKING gets half of it (a steady stance, but you are moving); in the air
    /// (jumping, falling) there is none. Sprinting cannot fire anyway. Not applied to bloom (the recoil climb) or to the shotgun
    /// pattern (the choke is the gun's, not the shooter's).
    /// </summary>
    public static class CrouchAim
    {
        public const float MinMult = 0.2f, MaxMult = 1f, DefaultMult = 0.7f;
        /// <summary>Share of the bonus kept while crouch-walking.</summary>
        public const float MovingShare = 0.5f;

        public static float Normalize(float mult)
            => float.IsNaN(mult) || float.IsInfinity(mult) ? DefaultMult : Math.Max(MinMult, Math.Min(MaxMult, mult));

        /// <summary>Multiplier (1 = no effect) on hip spread, ADS spread and sway.</summary>
        public static float Factor(bool sneaking, bool moving, bool onGround, float mult)
        {
            if (!sneaking || !onGround) return 1f;
            mult = Normalize(mult);
            return moving ? 1f - (1f - mult) * MovingShare : mult;
        }
    }
}
