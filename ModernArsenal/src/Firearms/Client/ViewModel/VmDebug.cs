namespace ModernArsenal.Firearms.Client.ViewModel
{
    /// <summary>
    /// Deterministic overrides for the dev screenshot harness (src/Debug/Client/AutoShot.cs, only active when the MA_AUTOSHOT
    /// environment variable is set). Everything here is inert by default: <see cref="Enabled"/> is false for players, and every
    /// override is null / negative.
    /// </summary>
    public static class VmDebug
    {
        /// <summary>Master switch. Only the AutoShot harness sets it.</summary>
        public static bool Enabled;

        // ---- input (FirearmClient)
        /// <summary>Treat the game as "in world" even if the window has no focus / the mouse is not grabbed.</summary>
        public static bool ForceInWorld;
        public static bool? Rmb, Lmb, Sprint, Crouch;

        // ---- animator (ViewModelAnimator)
        /// <summary>No mouse-look sway, constant breathing phase.</summary>
        public static bool FreezeMotion;
        /// <summary>Walk bob: phase in radians and amplitude (1 = walking speed); negative = not overridden.</summary>
        public static float BobPhase = -1f, BobAmp = -1f;
        /// <summary>Freeze the running clip at this normalized time (no sound events); negative = play normally.</summary>
        public static float ClipT = -1f;
        /// <summary>Recoil spring displacement override (1 = one shot's peak); NaN = not overridden.</summary>
        public static float Kick = float.NaN;

        // ---- renderer
        /// <summary>Keep drawing the view model while the HUD is hidden (F4-style), for HUD-less screenshots.</summary>
        public static bool DrawWithHiddenGui;
        /// <summary>Lighting overrides for A/B shots (NaN = use config/viewmodel.json "lighting").</summary>
        public static float LightShadow = float.NaN, LightExposure = float.NaN, LightMin = float.NaN;

        // ---- grenade view model (GrenadeViewModel): the clip the harness asked for ("grenade-cook", "grenade-throw"), null = none
        public static string ClipRequest;
        public static float ClipRequestSeconds = 1f;

        public static void ResetAll()
        {
            ForceInWorld = false;
            Rmb = Lmb = Sprint = Crouch = null;
            FreezeMotion = false;
            BobPhase = BobAmp = -1f;
            ClipT = -1f;
            Kick = float.NaN;
            DrawWithHiddenGui = false;
            LightShadow = LightExposure = LightMin = float.NaN;
            ClipRequest = null;
        }
    }
}
