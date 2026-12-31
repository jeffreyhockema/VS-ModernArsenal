using System;
using System.Collections.Generic;
using Vintagestory.API.Common;
using Vintagestory.API.Server;
using ModernArsenal.Config;
using ModernArsenal.Firearms;
using ModernArsenal.Shared;

namespace ModernArsenal.Holster
{
    /// <summary>
    /// v06-holster SERVER: executes the holster key ("smart swap", <see cref="HolsterRules"/>) on the real inventory. Validates every
    /// request (playing, alive, not a spectator, the hotbar slot the client saw, rate limit), never throws out of a handler, plays the
    /// leather / metal sounds for everyone near, starts the draw lockout (<see cref="HolsterHooks"/>) and makes other players see the
    /// new sling / holster contents (a throttled player data broadcast: vanilla only sends bag contents to others that way).
    /// </summary>
    public sealed class HolsterServer
    {
        public static HolsterServer Instance { get; private set; }

        private const string SoundLeather = "game:sounds/wearable/leather";
        private const string SoundClick = "modernarsenal:sounds/weapon/firemode";

        private readonly ICoreServerAPI sapi;
        private readonly IServerNetworkChannel channel;
        private readonly Dictionary<string, long> lastPress = new Dictionary<string, long>();
        private readonly HashSet<string> pendingBroadcast = new HashSet<string>();
        private readonly List<string> flushList = new List<string>();
        private long tickId;

        public HolsterServer(ICoreServerAPI sapi)
        {
            Instance = this;
            this.sapi = sapi;
            channel = sapi.Network.GetChannel(HolsterSystem.Channel);
            channel.SetMessageHandler<HolsterRequestPacket>(OnRequest);
            sapi.Event.PlayerDisconnect += OnLeave;
            sapi.Event.PlayerDeath += OnDeath;
            tickId = sapi.Event.RegisterGameTickListener(FlushBroadcasts, SafeRun.ErrorHandler(sapi.Logger, "server.holster-tick"), 250);
        }

        public void Dispose()
        {
            if (tickId != 0) sapi.Event.UnregisterGameTickListener(tickId);
            tickId = 0;
            sapi.Event.PlayerDisconnect -= OnLeave;
            sapi.Event.PlayerDeath -= OnDeath;
            if (Instance == this) Instance = null;
        }

        private void OnLeave(IServerPlayer p)
        {
            if (p == null) return;
            lastPress.Remove(p.PlayerUID);
            pendingBroadcast.Remove(p.PlayerUID);
            HolsterHooks.ClearServer(p.PlayerUID);
        }

        private void OnDeath(IServerPlayer p, DamageSource src)
        {
            if (p != null) HolsterHooks.ClearServer(p.PlayerUID);
        }

        /// <summary>Other players see a changed sling / holster after the next flush (at most 4 broadcasts per second per player).</summary>
        public void QueueBroadcast(IServerPlayer p)
        {
            if (p?.PlayerUID != null) pendingBroadcast.Add(p.PlayerUID);
        }

        private void FlushBroadcasts(float dt)
        {
            if (pendingBroadcast.Count == 0) return;
            flushList.Clear();
            flushList.AddRange(pendingBroadcast);
            pendingBroadcast.Clear();
            foreach (string uid in flushList)
            {
                if (sapi.World.PlayerByUid(uid) is not IServerPlayer p || p.ConnectionState != EnumClientState.Playing) continue;
                try { p.BroadcastPlayerData(false); }
                catch (Exception e) { SafeRun.Warn(sapi.Logger, "server.holster-broadcast", "Holster contents broadcast failed", e); }
            }
        }

        // ================================================================== request

        private void OnRequest(IServerPlayer player, HolsterRequestPacket p)
        {
            try { Handle(player, p); }
            catch (Exception e) { SafeRun.Warn(sapi.Logger, "server.holster", "Holster request from " + player?.PlayerName + " failed", e); }
        }

        /// <summary>Dev harness (/maholster press): the holster key for this player, without the rate limit.</summary>
        internal void DevPress(IServerPlayer player)
        {
            if (player?.PlayerUID == null) return;
            lastPress.Remove(player.PlayerUID);
            OnRequest(player, new HolsterRequestPacket { HotbarSlot = player.InventoryManager.ActiveHotbarSlotNumber });
        }

        private void Reply(IServerPlayer player, bool ok, HolsterFail why, int drawMs = 0, HolsterPlace stow = HolsterPlace.None)
        {
            channel.SendPacket(new HolsterResultPacket { Ok = ok, Reason = (int)why, DrawMs = drawMs, Stow = (int)stow }, player);
        }

        private void Handle(IServerPlayer player, HolsterRequestPacket p)
        {
            if (player?.Entity == null || p == null || player.ConnectionState != EnumClientState.Playing) return;
            if (!player.Entity.Alive || player.WorldData?.CurrentGameMode == EnumGameMode.Spectator) return;
            long now = sapi.World.ElapsedMilliseconds;
            if (lastPress.TryGetValue(player.PlayerUID, out long last) && now - last < HolsterRules.MinIntervalMs) return;   // key spam
            lastPress[player.PlayerUID] = now;

            if (!ArsenalConfig.Current.EnableHolster) { Reply(player, false, HolsterFail.Disabled); return; }
            if (Tripod.TripodHooks.MannedTripod(player.Entity) != null) { Reply(player, false, HolsterFail.None); return; }   // v06-integration: nothing moves while manning a v06-tripod gun (its gun is on the mount, not in the hand)
            IPlayerInventoryManager im = player.InventoryManager;
            if (im == null || p.HotbarSlot != im.ActiveHotbarSlotNumber) { Reply(player, false, HolsterFail.None); return; }   // stale: the slot changed meanwhile
            ItemSlot hand = im.ActiveHotbarSlot;
            if (hand == null) return;

            FindGear(player, out ItemSlotGunBag sling, out ItemSlotGunBag holster);
            ItemStack held = hand.Itemstack;
            HeldKind heldKind = GunBagRules.HeldKindOf(held);
            bool isFirearm = held?.Collectible?.Attributes?["firearm"].Exists == true;
            var st = new HolsterState
            {
                HasSling = sling != null,
                HasHolster = holster != null,
                SlingHasGun = sling != null && !sling.Empty,
                HolsterHasGun = holster != null && !holster.Empty,
                Held = heldKind,
                // eating, cooking a grenade, a tool or bench action: never yank the item out of the hand mid-use (guns are fine: their
                // "use" is the held trigger / ADS, and a reload is cancelled by the firearm tick when the gun leaves the slot)
                HeldBusy = held != null && !isFirearm && player.Entity.Controls.HandUse != EnumHandInteract.None,
            };
            ItemSlot free = null;
            if (held != null)
            {
                free = FindFreeSlot(player, hand);
                st.FreeSlotForHeld = free != null;
            }

            HolsterPlan plan = HolsterRules.Plan(st);
            if (plan.Outcome == HolsterOutcome.PassThrough) return;
            if (plan.Outcome == HolsterOutcome.Fail) { Reply(player, false, plan.Fail); return; }
            if (!Execute(plan, hand, sling, holster, free)) { Reply(player, false, HolsterFail.NoRoom); return; }

            float drawSec = HolsterRules.DrawSeconds(plan, ArsenalConfig.Current.HolsterDrawTimeMult);
            int drawMs = (int)Math.Round(drawSec * 1000f);
            if (drawMs > 0) HolsterHooks.SetServerDraw(player.PlayerUID, now + drawMs, hand.Itemstack, now);   // v06r-security (SRV-3): the drawn stack; v052-gaps: + start (draw pose)
            else HolsterHooks.ClearServer(player.PlayerUID);
            PlaySounds(player, plan);
            if (drawMs > 0) DrawPose(player, hand.Itemstack, drawSec);
            StowPose(player, plan);
            BroadcastNow(player);
            Reply(player, true, HolsterFail.None, drawMs, TpPose.StowFor(plan.DrawFrom, plan.StowTo) != null ? plan.StowTo : HolsterPlace.None);   // v052-gaps: the own client starts the stow motion itself
        }

        /// <summary>
        /// v052-gaps: other players see the new sling / holster contents at once (the drawn gun leaves the back while the draw animation
        /// starts). Key presses are already limited to one per <see cref="HolsterRules.MinIntervalMs"/>; a failure falls back to the queue.
        /// </summary>
        private void BroadcastNow(IServerPlayer player)
        {
            pendingBroadcast.Remove(player.PlayerUID);
            try { player.BroadcastPlayerData(false); }
            catch (Exception e) { SafeRun.Warn(sapi.Logger, "server.holster-broadcast", "Holster contents broadcast failed", e); QueueBroadcast(player); }
        }

        /// <summary>
        /// v052-gaps: starts the drawn gun's draw pose in the same tick the gun reaches the hand. FirearmServer.PoseFor picks the same
        /// animation from its next tick on and keeps it running; without this start other players saw the drawn gun in the hold pose
        /// for a tick before the draw (MP check, docs/reports/v052-gaps.md).
        /// </summary>
        private void DrawPose(IServerPlayer player, ItemStack drawn, float drawSec)
        {
            var am = player.Entity?.AnimManager;
            if (am == null || drawn?.Collectible == null) return;
            try
            {
                FirearmProps props = FirearmProps.FromCollectible(drawn.Collectible);
                string code = props.DrawAnimation;
                if (code == null || TpPose.Resolve(player.Entity, code, sapi.Logger) != code) return;
                float speed = TpPose.DrawSpeed(HolsterRules.BaseDrawSeconds(props.Category, props.FitsHolster), drawSec);
                if (HolsterHooks.DrawPoseStart != null) HolsterHooks.DrawPoseStart(player, code, speed);   // v052-fixes: recorded in ShooterState.HoldAnim
                else TpPose.Start(am, player.Entity, code, speed);
            }
            catch (Exception e) { SafeRun.Warn(sapi.Logger, "server.holster-draw", "Draw pose failed (cosmetic)", e); }
        }

        /// <summary>
        /// v052-gaps: a gun put away with nothing drawn: the empty right hand reaches over the shoulder (sling) or down to the hip (holster),
        /// synced to every player (ma-stow-long / -pistol, an EaseOut one-shot; the server unlists it after its motion). A draw uses the
        /// drawn gun's own draw pose instead (FirearmServer.PoseFor), so any running stow is stopped then.
        /// </summary>
        private void StowPose(IServerPlayer player, HolsterPlan plan)
        {
            var am = player.Entity?.AnimManager;
            if (am == null) return;
            try
            {
                if (plan.DrawFrom != HolsterPlace.None) { am.StopAnimation(TpPose.StowLong); am.StopAnimation(TpPose.StowPistol); return; }
                string code = TpPose.StowFor(plan.DrawFrom, plan.StowTo);
                if (code == null) return;
                if (TpPose.Resolve(player.Entity, code, sapi.Logger) != code) return;   // another mod's player shape: no stow motion
                am.StopAnimation(code);
                am.StartAnimation(code);
                string uid = player.PlayerUID;
                sapi.Event.RegisterCallback(_ => SafeRun.Guard(sapi.Logger, "server.holster-stow", () =>
                {
                    if (sapi.World.PlayerByUid(uid) is IServerPlayer p && p.ConnectionState == EnumClientState.Playing) p.Entity?.AnimManager?.StopAnimation(code);
                }), (int)TpPose.StowMs);
            }
            catch (Exception e) { SafeRun.Warn(sapi.Logger, "server.holster-stow", "Stow pose failed (cosmetic)", e); }
        }

        /// <summary>The gun slots of the first sling and the first holster in the player's bag slots (null when not worn).</summary>
        internal static void FindGear(IPlayer player, out ItemSlotGunBag sling, out ItemSlotGunBag holster)
        {
            sling = holster = null;
            IInventory inv = player?.InventoryManager?.GetOwnInventory(BackpackInv);
            if (inv == null) return;
            foreach (ItemSlot s in inv)
            {
                if (s is not ItemSlotGunBag g || !g.IsGunSlot) continue;
                if (g.Bag.Kind == GunBagKind.Sling) { if (sling == null) sling = g; }
                else if (holster == null) holster = g;
            }
        }

        private const string BackpackInv = "backpack";

        /// <summary>A free bag slot that can take the hand's item (gun slots of our bags excluded), else a free other hotbar slot.</summary>
        private static ItemSlot FindFreeSlot(IServerPlayer player, ItemSlot hand)
        {
            IInventory bags = player.InventoryManager.GetOwnInventory(BackpackInv);
            if (bags != null)
            {
                foreach (ItemSlot s in bags)
                {
                    if (s is not ItemSlotBagContent || !s.Empty) continue;
                    if (s is ItemSlotGunBag g && g.IsGunSlot) continue;
                    if (s.CanHold(hand)) return s;
                }
            }
            IInventory hotbar = player.InventoryManager.GetOwnInventory("hotbar");
            if (hotbar == null) return null;
            int active = player.InventoryManager.ActiveHotbarSlotNumber;
            int n = Math.Min(10, hotbar.Count);   // 0..9; 10 = skill slot, 11 = off hand
            for (int i = 0; i < n; i++)
            {
                if (i == active) continue;
                ItemSlot s = hotbar[i];
                if (s != null && s.Empty && s.CanHold(hand)) return s;
            }
            return null;
        }

        private static ItemSlot PlaceSlot(HolsterPlace place, ItemSlotGunBag sling, ItemSlotGunBag holster, ItemSlot free)
            => place switch { HolsterPlace.Sling => sling, HolsterPlace.Holster => holster, HolsterPlace.FreeSlot => free, _ => null };

        /// <summary>Moves the stacks (the stack objects themselves: rounds, jams, zero, fire mode, ammo type, attachments, finish stay on the gun).</summary>
        private static bool Execute(HolsterPlan plan, ItemSlot hand, ItemSlotGunBag sling, ItemSlotGunBag holster, ItemSlot free)
        {
            ItemSlot drawSlot = PlaceSlot(plan.DrawFrom, sling, holster, free);
            ItemSlot stowSlot = PlaceSlot(plan.StowTo, sling, holster, free);
            ItemStack held = hand.Itemstack;

            if (plan.Swap)
            {
                if (drawSlot is not ItemSlotGunBag g || g.Empty || held == null || !g.Bag.Accepts(held, true)) return false;
                ItemStack drawn = g.Itemstack;
                g.Itemstack = held;
                hand.Itemstack = drawn;
                g.MarkDirty();
                hand.MarkDirty();
                return true;
            }

            if (plan.DrawFrom != HolsterPlace.None && (drawSlot == null || drawSlot.Empty)) return false;
            if (plan.StowTo == HolsterPlace.None ? held != null : (stowSlot == null || !stowSlot.Empty || held == null)) return false;
            if (stowSlot is ItemSlotGunBag sg && !sg.Bag.Accepts(held, sg.IsGunSlot)) return false;

            ItemStack draw = drawSlot?.Itemstack;
            hand.Itemstack = draw;
            if (drawSlot != null) drawSlot.Itemstack = null;
            if (stowSlot != null) stowSlot.Itemstack = held;
            hand.MarkDirty();
            drawSlot?.MarkDirty();
            stowSlot?.MarkDirty();
            return true;
        }

        private void PlaySounds(IServerPlayer player, HolsterPlan plan)
        {
            var e = player.Entity;
            double y = e.Pos.Y + 1.0;
            AssetLocation leather = SoundUtil.Resolve(sapi, SoundLeather);
            if (leather != null) ModernArsenal.Shared.SoundUtil.PlayTunedAt(sapi.World, leather, e.Pos.X, y, e.Pos.Z, null, true, 12f, 0.7f);
            // a holster snap / sling swivel when a gun comes out (or goes in)
            bool gunMoved = plan.DrawFrom != HolsterPlace.None || plan.StowTo == HolsterPlace.Sling || plan.StowTo == HolsterPlace.Holster;
            AssetLocation click = gunMoved ? SoundUtil.Resolve(sapi, SoundClick) : null;
            if (click != null) ModernArsenal.Shared.SoundUtil.PlayTunedAt(sapi.World, click, e.Pos.X, y, e.Pos.Z, null, true, 10f, 0.35f);
        }
    }
}
