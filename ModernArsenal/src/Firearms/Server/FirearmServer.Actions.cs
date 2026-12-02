using System;
using System.Collections.Generic;
using Vintagestory.API.Common;
using Vintagestory.API.Server;
using ModernArsenal.Firearms.Net;
using ModernArsenal.Shared;

namespace ModernArsenal.Firearms.Server
{
    /// <summary>
    /// v06g-mech: server side of the 1915+ gun pack actions (rules in Shared/GunActions.cs).
    /// <list type="bullet">
    /// <item>Staged reloads (Winchester 21 break-open, S&amp;W revolver, Model 70 top-loaded bolt): Open, [Eject], Insert one round per
    /// reloadTime, Close. The fired hulls / cases come out at the end of the open (break: ejectors, spent only; revolver: everything, the
    /// unfired rounds go back to the inventory as their own load and case tier) and are recovered then, not at the shot. A fire press or a
    /// cancel during the reload stops inserting and closes the action (the shot itself is refused).</item>
    /// <item>En-bloc (M1 Garand): a clip only goes into an empty rifle; a held reload key ejects the partial clip (its rounds go back) and
    /// loads a full one. The empty clip pings out with the last round.</item>
    /// <item>Lever: cycles like the pump (FirearmProps.NeedsCycle) and racks after loading an empty tube (GunActions.RacksAfterEmptyLoad).</item>
    /// </list>
    /// Every entry point is reached through HandleFire / HandleAction (Playing check, ShooterState.AllowAction flood guard, try/catch);
    /// the methods here are guarded again so a slip only logs one throttled Warning.
    /// </summary>
    public partial class FirearmServer
    {
        private const string CtxMech = "server.mech";

        // ================================================================== staged reload

        /// <summary>Starts a staged reload when the gun has one (the caller already chose the load type and checked there is something to do).</summary>
        private bool StartMechReload(IServerPlayer player, ItemSlot slot, FirearmProps props, ShooterState st, FirearmStats stats, long now, int loaded, string target, bool swap)
        {
            ReloadStages sp = GunActions.StagesOf(props);
            if (sp == null) return false;
            st.Reloading = true;
            st.ReloadSingle = true;
            st.ShellSeconds = stats.ReloadTime;
            st.ReloadSlot = GunSlotNumber(player);
            st.ReloadStack = slot.Itemstack;
            st.ReloadFromEmpty = loaded <= 0 || swap;
            st.ReloadType = target;
            st.ReloadSwap = swap;
            st.MechStage = ReloadStage.Open;
            st.MechFinish = false;
            st.ReloadEndMs = now + Ms(sp.Open);
            SendEvent(player, GunEvent.ReloadStart, stats.ReloadTime);   // the client times the stages itself (GunActions.StagesOf + reloadTime)
            PlayStageSound(player, sp.OpenSound);
            return true;
        }

        /// <summary>
        /// v06r-dataqol: R on a break-open / revolver holding fired cases when the player carries no ammunition of the caliber: the action
        /// opens, the fired cases are thrown out and recovered as usual, and it closes again. True = handled.
        /// </summary>
        private bool TryOpenToClear(IServerPlayer player, ItemSlot slot, FirearmProps props, ShooterState st, FirearmStats stats, long now)
        {
            if (!GunActions.OpensToClear(props, GunActions.SpentCount(slot.Itemstack, stats.MagSize), AmmoUtil.CountAmmo(player.Entity, props.Caliber), IsCreative(player))) return false;   // v06r-integration: the effective mag size (security SRV-4)
            ReloadStages sp = GunActions.StagesOf(props);
            if (sp == null) return false;
            int loaded = GunStackUtil.GetAmmo(slot.Itemstack);
            if (!StartMechReload(player, slot, props, st, stats, now, loaded, GunStackUtil.GetLoadedType(slot.Itemstack), false)) return false;
            st.MechOpenOnly = true;
            st.MechFinish = true;   // BeginInsert goes straight to the close
            st.ReloadFromEmpty = false;
            return true;
        }

        /// <summary>Called from TickReload when the current stage's deadline passed.</summary>
        private void TickMechReload(IServerPlayer player, ItemSlot slot, FirearmProps props, ShooterState st, long now)
        {
            ReloadStages sp = GunActions.StagesOf(props);
            if (sp == null) { st.CancelReload(); SendEvent(player, GunEvent.ReloadCancel); return; }
            try
            {
                switch (st.MechStage)
                {
                    case ReloadStage.Open:
                        Extract(player, slot, props, st, sp);
                        if (sp.Eject > 0f)
                        {
                            st.MechStage = ReloadStage.Eject;
                            Advance(st, now, sp.Eject);
                            PlayStageSound(player, sp.EjectSound);
                        }
                        else BeginInsert(player, slot, props, st, sp, now);
                        break;
                    case ReloadStage.Eject:
                        BeginInsert(player, slot, props, st, sp, now);
                        break;
                    case ReloadStage.Insert:
                        InsertRound(player, slot, props, st, sp, now);
                        break;
                    default:   // Close done
                        FinishMech(player, slot, st);
                        break;
                }
            }
            catch (Exception e)
            {
                SafeRun.Warn(sapi.Logger, CtxMech, "Staged reload failed for " + player?.PlayerName, e);
                st.CancelReload();
                SendEvent(player, GunEvent.ReloadCancel);
            }
        }

        /// <summary>End of the open: the spent cases come out (recovered), and the unfired rounds too where the action throws them out.</summary>
        private void Extract(IServerPlayer player, ItemSlot slot, FirearmProps props, ShooterState st, ReloadStages sp)
        {
            ItemStack stack = slot.Itemstack;
            int loaded = GunStackUtil.GetAmmo(stack);
            List<(string type, int tier)> spent = GunActions.TakeSpent(stack, FirearmStats.Compute(stack, sapi.World).MagSize);   // v06r-security (SRV-4): the effective mag size, as AddSpent
            ChamberPlan plan = GunActions.PlanOpen(sp, loaded, spent.Count, st.ReloadSwap, st.MechOpenOnly);   // v06r-dataqol: open only
            bool creative = IsCreative(player);
            double yaw = player.Entity.Pos.Yaw;
            int recovered = 0;
            foreach (var (type, tier) in spent)
            {
                try { Casings.OnShot(player, props.Caliber, yaw, type, tier); recovered++; }
                catch (Exception e) { SafeRun.Warn(sapi.Logger, "server.casing", "Casing recovery failed", e); }
            }
            if (plan.UnfiredOut > 0)
            {
                if (!creative) AmmoUtil.GiveRounds(player.Entity, props.Caliber, GunStackUtil.GetLoadedType(stack), GunStackUtil.GetLoadedRounds(stack));
                GunStackUtil.SetAmmo(stack, 0);
                GunStackUtil.SetLoadedRounds(stack, null);
                st.ReloadSwap = false;   // the old load is already out
            }
            slot.MarkDirty();
            if (spent.Count > 0 || plan.UnfiredOut > 0)
                sapi.Logger.Debug("[ModernArsenal] mech: {0} {1} opened: {2} spent case(s) out ({3} to recovery), {4} unfired round(s) back, {5} kept",
                    player.PlayerName, props.GunId, spent.Count, recovered, plan.UnfiredOut, plan.Kept);
        }

        private void BeginInsert(IServerPlayer player, ItemSlot slot, FirearmProps props, ShooterState st, ReloadStages sp, long now)
        {
            ItemStack stack = slot.Itemstack;
            int kept = st.ReloadSwap ? 0 : GunStackUtil.GetAmmo(stack);
            int reserve = AmmoUtil.CountAmmo(player.Entity, props.Caliber, st.ReloadType);
            if (st.MechFinish || GunActions.RoundsToInsert(FirearmStats.Compute(stack, sapi.World).MagSize, kept, reserve, IsCreative(player)) <= 0)
            {
                BeginClose(player, slot, st, sp, now);
                return;
            }
            st.MechStage = ReloadStage.Insert;
            Advance(st, now, st.ShellSeconds);
        }

        /// <summary>One round (or one charger, <see cref="ReloadStages.PerInsert"/>) goes in (same bookkeeping as the shell reload: case tiers, type swap of a bolt gun, creative).</summary>
        private void InsertRound(IServerPlayer player, ItemSlot slot, FirearmProps props, ShooterState st, ReloadStages sp, long now)
        {
            ItemStack stack = slot.Itemstack;
            FirearmStats stats = FirearmStats.Compute(stack, sapi.World);
            bool creative = IsCreative(player);
            string rtype = st.ReloadType;
            int loaded = st.ReloadSwap ? 0 : GunStackUtil.GetAmmo(stack);
            int want = Math.Max(0, stats.MagSize - loaded);
            List<(int tier, int count)> gotTiers = null;
            int step = Math.Min(want, Math.Max(1, sp.PerInsert));   // 0.520: a charger loads up to 5 at once
            int got = want <= 0 ? 0 : (creative ? step : AmmoUtil.TakeAmmo(player.Entity, props.Caliber, step, rtype, out gotTiers));
            if (got > 0)
            {
                SwapOut(player, stack, props, st, creative);
                LoadRounds(stack, rtype, got, gotTiers);
                slot.MarkDirty();
                SendEvent(player, GunEvent.ShellLoaded, ammo: loaded + got);
                EntityPlayer e = player.Entity;
                PlayRemote(props.Sounds.Reload, e.Pos.X, e.Pos.InternalY + 1.2, e.Pos.Z, player, 16f, 0.8f);
            }
            bool full = loaded + got >= stats.MagSize;
            bool empty = !creative && AmmoUtil.CountAmmo(player.Entity, props.Caliber, rtype) <= 0;
            if (got <= 0 || full || empty || st.MechFinish) BeginClose(player, slot, st, sp, now);
            else Advance(st, now, st.ShellSeconds);
        }

        private void BeginClose(IServerPlayer player, ItemSlot slot, ShooterState st, ReloadStages sp, long now)
        {
            if (sp.Close <= 0f) { FinishMech(player, slot, st); return; }
            st.MechStage = ReloadStage.Close;
            st.ReloadEndMs = now + Ms(sp.Close);
            SendEvent(player, GunEvent.ReloadClosing, sp.Close, GunStackUtil.GetAmmo(slot.Itemstack));
            PlayStageSound(player, sp.CloseSound);
        }

        private void FinishMech(IServerPlayer player, ItemSlot slot, ShooterState st)
        {
            st.CancelReload();
            SendEvent(player, GunEvent.ReloadDone, ammo: GunStackUtil.GetAmmo(slot.Itemstack));
        }

        /// <summary>A fire press or a cancel during a staged reload: no more rounds; the open (and its extraction) completes, then the action closes.</summary>
        private void MechFinishEarly(IServerPlayer player, ShooterState st, long now)
        {
            try
            {
                if (st.MechFinish || st.MechStage == ReloadStage.Close) return;
                st.MechFinish = true;
                if (st.MechStage != ReloadStage.Insert) return;   // Open / Eject: BeginInsert closes at once when that stage ends
                if (!TryGetHeldGun(player, out ItemSlot slot, out FirearmProps props) || !ReferenceEquals(slot.Itemstack, st.ReloadStack)) return;   // the tick cancels it
                ReloadStages sp = GunActions.StagesOf(props);
                if (sp != null) BeginClose(player, slot, st, sp, now);
            }
            catch (Exception e) { SafeRun.Warn(sapi.Logger, CtxMech, "Closing a staged reload failed", e); }
        }

        private static void Advance(ShooterState st, long now, float seconds)
        {
            // From the previous deadline (a 50 ms tick would add up), resynced after a stall.
            st.ReloadEndMs += Ms(seconds);
            if (now - st.ReloadEndMs > 500) st.ReloadEndMs = now + Ms(seconds);
        }

        private static long Ms(float seconds) => (long)(Math.Max(0f, seconds) * 1000f);

        /// <summary>Other players hear the stage (the shooter's own client plays the clip's component sounds).</summary>
        private void PlayStageSound(IServerPlayer player, string name)
        {
            EntityPlayer e = player?.Entity;
            if (e == null || string.IsNullOrEmpty(name)) return;
            PlayRemote(ArsenalIds.ModId + ":sounds/weapon/" + name, e.Pos.X, e.Pos.InternalY + 1.2, e.Pos.Z, player, 16f, 0.85f);
        }

        // ================================================================== en-bloc

        /// <summary>
        /// Reload request for an en-bloc rifle. True = go on with the ordinary reload. With rounds left only a deliberate ejection
        /// (<paramref name="eject"/>: the client held the key) is accepted: the clip and its rounds come out (back to the inventory as
        /// their own load and case tiers), then a full clip goes in (the reload is <see cref="GunActions.EnblocEjectSeconds"/> longer).
        /// A tap with rounds left is refused (a partly fired clip cannot be topped up).
        /// </summary>
        private bool EnblocReloadGate(IServerPlayer player, ItemSlot slot, FirearmProps props, ShooterState st, long now, bool eject)
        {
            try
            {
                ItemStack stack = slot.Itemstack;
                if (st.Busy || GunStackUtil.IsBroken(stack)) return true;   // StartReload answers these
                int loaded = GunStackUtil.GetAmmo(stack);
                st.MechExtraSec = 0f;
                if (loaded <= 0) return true;
                if (!GunActions.EnblocMayReload(loaded, eject)) { SendEvent(player, GunEvent.ReloadCancel); return false; }
                if (!IsCreative(player)) AmmoUtil.GiveRounds(player.Entity, props.Caliber, GunStackUtil.GetLoadedType(stack), GunStackUtil.GetLoadedRounds(stack));
                GunStackUtil.SetAmmo(stack, 0);
                GunStackUtil.SetLoadedRounds(stack, null);
                slot.MarkDirty();
                st.MechExtraSec = GunActions.EnblocEjectSeconds;
                PlayStageSound(player, "enbloc-ping");
                sapi.Logger.Debug("[ModernArsenal] mech: {0} {1} ejected a partial clip, {2} round(s) back", player.PlayerName, props.GunId, loaded);
                return true;
            }
            catch (Exception e)
            {
                SafeRun.Warn(sapi.Logger, CtxMech, "En-bloc reload failed for " + player?.PlayerName, e);
                SendEvent(player, GunEvent.ReloadCancel);
                return false;
            }
        }

        /// <summary>After a shot: the empty en-bloc clip flies out with the last round (others hear the ping; the shooter's client plays its own).</summary>
        private void MechAfterShot(IServerPlayer player, ItemStack stack, FirearmProps props, Vintagestory.API.MathTools.Vec3d origin)
        {
            if (GunActions.IsRevolver(props))   // v051 sound: other players hear the hammer cock just after the shot
            {
                string cock = ArsenalIds.ModId + ":sounds/weapon/revolver-cock";
                sapi.Event.RegisterCallback(_ =>
                {
                    try { if (player.Entity != null) PlayRemote(cock, player.Entity.Pos.X, player.Entity.Pos.InternalY + 1.4, player.Entity.Pos.Z, player, 14f, 0.6f); }
                    catch (Exception e) { SafeRun.Warn(sapi.Logger, CtxMech, "Revolver cock failed", e); }
                }, 110);
                return;
            }
            if (!GunActions.IsEnbloc(props) || !GunActions.EnblocPings(GunStackUtil.GetAmmo(stack))) return;
            try { PlayRemote(ArsenalIds.ModId + ":sounds/weapon/enbloc-ping", origin.X, origin.Y, origin.Z, player, 24f, 0.9f); }
            catch (Exception e) { SafeRun.Warn(sapi.Logger, CtxMech, "En-bloc ping failed", e); }
        }
    }
}
