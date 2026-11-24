using ModernArsenal.Config;
using ModernArsenal.Shared;

namespace ModernArsenal.Firearms.Client
{
    /// <summary>v07-bridge: the client's prediction of a corroded-round misfire (the server decides; both use the same seeded roll).</summary>
    public partial class FirearmClient
    {
        /// <summary>
        /// Called right after the fire packet went out. When the server will misfire this round (the same roll from the shot seed) the shot
        /// is cancelled locally: no muzzle flash, tracer, sound or recoil, only the jam cue. Returns true when the shot is over.
        /// </summary>
        private bool PredictMisfire(int shotSeed, long now)
        {
            if (!CorrodedRounds.IsCorroded(GunStackUtil.GetLoadedType(stack)) || !CorrodedRounds.Misfires(shotSeed, ArsenalConfig.Current.CorrodedMisfireChance)) return false;
            localJamUntil = now + 1500;   // until the stack sync carrying ma:jammed arrives (the server's Jammed event does the same)
            burstLeft = 0;
            DryClick(now);
            VmAnim.Kick(0.35f);
            RefreshHud();
            return true;
        }
    }
}
