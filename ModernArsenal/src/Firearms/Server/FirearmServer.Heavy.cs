using System;
using Vintagestory.API.Common;
using Vintagestory.API.Server;
using ModernArsenal.Config;
using ModernArsenal.Shared;

namespace ModernArsenal.Firearms.Server
{
    /// <summary>
    /// v052-heavy: the server side of bipods and barrel heat.
    /// <list type="bullet">
    /// <item><b>Bipods</b>: the server decides (Shared/BipodRules.cs on the server's own view of the player: eye, look, controls, ADS)
    /// at most every <see cref="BipodCheckMs"/> and publishes the result in the player's watched attribute <c>ma:bipod</c> (0 folded,
    /// 1 on a ledge, 2 on the ground), only when it changes. Every client reads it: the shooter's client for the recoil / sway / spread
    /// multipliers (its own geometry check only predicts the legs), the others for the third-person legs. Others hear the click-thunk
    /// from here; the shooter's client plays its own copy.</item>
    /// <item><b>Barrel heat</b>: every shot adds heat to the stack (value + stamp, Shared/BarrelHeat.cs). LMGs (heat.lmg) fire slower
    /// and jam more above the threshold while <c>EnableBarrelHeat</c> is on.</item>
    /// </list>
    /// </summary>
    public partial class FirearmServer
    {
        public const string BipodDeploySound = "modernarsenal:sounds/weapon/bipod-deploy";
        public const string BipodFoldSound = "modernarsenal:sounds/weapon/bipod-fold";
        private const long BipodCheckMs = 100;
        private readonly BipodProbe bipodProbe = new BipodProbe();

        /// <summary>Tick: re-evaluates the bipod of a player (called for every playing player that has a shooter state).</summary>
        private void TickBipod(IServerPlayer player, ShooterState st, bool holding, FirearmProps props, long now)
        {
            EntityPlayer e = player.Entity;
            BipodRest want = BipodRest.None;
            bool can = holding && props?.Bipod != null && ArsenalConfig.Current.EnableBipods && e.Alive
                       && Tripod.TripodHooks.MannedGunSlot(e) == null && e.MountedOn == null;
            if (can)
            {
                if (now - st.BipodCheckMs < BipodCheckMs) return;   // keep the last decision between checks
                st.BipodCheckMs = now;
                EntityControls c = e.Controls;
                bool keep = st.Bipod != BipodRest.None;
                bool still = e.OnGround && !c.TriesToMove && !(c.Sprint && c.TriesToMove) && !c.Jump && !e.Swimming && !e.FeetInLiquid;
                bool aimed = st.Ads || (keep && st.Busy);   // a reload / unjam does not fold a standing bipod (the sights drop meanwhile)
                if (still && aimed)
                    want = BipodRules.Evaluate(props.Bipod, bipodProbe.Bind(sapi.World, e.Pos.Dimension),
                        e.Pos.X + e.LocalEyePos.X, e.Pos.Y + e.LocalEyePos.Y, e.Pos.Z + e.LocalEyePos.Z, e.Pos.Y,
                        e.Pos.Yaw, e.Pos.Pitch, c.Sneak, keep);
            }
            SetBipod(player, st, want);
        }

        private void SetBipod(IServerPlayer player, ShooterState st, BipodRest want)
        {
            EntityPlayer e = player.Entity;
            if (e == null) return;
            // the attribute is saved with the player: a stale value from the last session is corrected here too
            if (st.Bipod == want && e.WatchedAttributes.GetInt(BipodRules.AttrKey, 0) == (int)want) return;
            BipodRest was = st.Bipod;
            st.Bipod = want;
            try { e.WatchedAttributes.SetInt(BipodRules.AttrKey, (int)want); }
            catch (Exception ex) { SafeRun.Warn(sapi.Logger, "server.bipod", "Bipod state sync failed", ex); }
            // a ledge <-> ground switch (stance change in place) is silent; deploy and fold click
            if ((was == BipodRest.None) != (want == BipodRest.None))
                PlayRemote(want != BipodRest.None ? BipodDeploySound : BipodFoldSound, e.Pos.X, e.Pos.InternalY + e.LocalEyePos.Y - 0.3, e.Pos.Z, player, 12f, 0.8f);
        }

        /// <summary>Death / disconnect / slot change: the bipod folds at once.</summary>
        private void FoldBipod(IServerPlayer player, ShooterState st)
        {
            if (st == null || st.Bipod == BipodRest.None) return;
            st.Bipod = BipodRest.None;
            try { player?.Entity?.WatchedAttributes.SetInt(BipodRules.AttrKey, 0); } catch (Exception) { /* entity torn down */ }
        }

        // ================================================================== barrel heat

        private static double HeatClock() => BarrelHeat.Clock();

        /// <summary>The time between rounds of this gun right now (the LMG heat penalty included).</summary>
        private static double HeatInterval(double interval, ItemStack stack, FirearmProps props)
        {
            ArsenalConfig cfg = ArsenalConfig.Current;
            if (!cfg.EnableBarrelHeat || props?.Heat == null || !props.Heat.Lmg) return interval;
            float h = BarrelHeat.Get(stack, props.Heat, HeatClock(), cfg.BarrelHeatCoolingMult);
            return interval * BarrelHeat.IntervalMult(h, cfg.BarrelHeatMaxRateLoss);
        }

        /// <summary>A round was fired: the barrel heats (every gun; the caller marks the slot dirty).</summary>
        private static void HeatOnShot(ItemStack stack, FirearmProps props)
        {
            if (props?.Heat == null) return;
            ArsenalConfig cfg = ArsenalConfig.Current;
            BarrelHeat.OnShot(stack, props.Heat, HeatClock(), cfg.BarrelHeatGainMult, cfg.BarrelHeatCoolingMult);
        }

        /// <summary>Jam chance multiplier of a hot LMG barrel (1 otherwise).</summary>
        private static float HeatJamMult(ItemStack stack, FirearmProps props)
        {
            ArsenalConfig cfg = ArsenalConfig.Current;
            if (!cfg.EnableBarrelHeat || props?.Heat == null || !props.Heat.Lmg) return 1f;
            return BarrelHeat.JamMult(BarrelHeat.Get(stack, props.Heat, HeatClock(), cfg.BarrelHeatCoolingMult), cfg.BarrelHeatMaxJamMult);
        }
    }
}
