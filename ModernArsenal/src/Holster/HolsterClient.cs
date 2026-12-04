using System;
using Vintagestory.API.Client;
using Vintagestory.API.Common;
using Vintagestory.API.Config;
using ModernArsenal.Config;
using ModernArsenal.Shared;

namespace ModernArsenal.Holster
{
    /// <summary>
    /// v06-holster CLIENT: the holster key. It is the one Modern Arsenal key that also acts without a gun in hand, but only while the
    /// player wears a sling or a holster in a bag slot (otherwise the key passes through to whatever else is bound to it). The server
    /// decides everything (<see cref="HolsterServer"/>); the client sends the request, plays the soft fail sound / message, and hands
    /// the draw time of the gun that comes into the hand to FirearmClient (<see cref="HolsterHooks"/>).
    /// </summary>
    public sealed class HolsterClient
    {
        public const string Hotkey = "modernarsenal-holster";
        private const string CtxInput = "client.holster-input", CtxNet = "client.holster-net";
        private const string SoundFail = "game:sounds/wearable/leather";

        private readonly ICoreClientAPI capi;
        private readonly IClientNetworkChannel channel;
        private long lastSendMs = -100000;

        public HolsterClient(ICoreClientAPI capi)
        {
            this.capi = capi;
            SafeRun.Reset(CtxInput);
            SafeRun.Reset(CtxNet);
            HolsterHooks.ResetClient();
            channel = capi.Network.GetChannel(HolsterSystem.Channel);
            channel.SetMessageHandler<HolsterResultPacket>(p => SafeRun.Guard(capi.Logger, CtxNet, () => OnResult(p)));
            // Default Z: vanilla 1.22.7 binds G (sit down, read as a raw key so it cannot be suppressed) and X (flip hand slots);
            // plain Z is unbound by vanilla and by the other Modern Arsenal keys. Rebindable in Settings > Controls.
            capi.Input.RegisterHotKey(Hotkey, Lang.Get("modernarsenal:hotkey-holster"), GlKeys.Z, HotkeyType.CharacterControls);
            capi.Input.SetHotKeyHandler(Hotkey, OnKey);
        }

        public void Dispose() => HolsterHooks.ResetClient();

        /// <summary>The bound key as shown to the player (tooltips, handbook), "Z" by default.</summary>
        public static string KeyName(ICoreAPI api)
        {
            try { return (api as ICoreClientAPI)?.Input.GetHotKeyByCode(Hotkey)?.CurrentMapping?.ToString() ?? "Z"; }
            catch (Exception) { return "Z"; }
        }

        private bool OnKey(KeyCombination comb)
        {
            bool consumed = false;
            SafeRun.Guard(capi.Logger, CtxInput, () => consumed = HandleKey());
            return consumed;
        }

        private bool HandleKey()
        {
            IClientPlayer plr = capi.World?.Player;
            if (plr?.Entity == null || !plr.Entity.Alive) return false;
            if (!WearsGear(plr)) return false;   // not ours: pass the key through
            if (Tripod.TripodHooks.MannedTripod(plr.Entity) != null) return true;   // v06-integration: manning a v06-tripod gun: the key does nothing (sneak or a move key lets go)
            if (!ArsenalConfig.Current.EnableHolster)
            {
                capi.TriggerIngameError(this, "modernarsenal-holster", Lang.Get("modernarsenal:holster-err-disabled"));
                return true;
            }
            long now = capi.ElapsedMilliseconds;
            if (now - lastSendMs < HolsterRules.MinIntervalMs) return true;   // v06r-security (SYS-5): the server interval (was 150 ms; the server drops presses within 250 ms)
            lastSendMs = now;
            channel.SendPacket(new HolsterRequestPacket { HotbarSlot = plr.InventoryManager.ActiveHotbarSlotNumber });
            return true;
        }

        /// <summary>True when one of the 4 bag slots holds a sling or a holster.</summary>
        public static bool WearsGear(IPlayer plr)
        {
            IInventory inv = plr?.InventoryManager?.GetOwnInventory("backpack");
            if (inv == null) return false;
            int n = Math.Min(4, inv.Count);
            for (int i = 0; i < n; i++) if (MABehaviorGunBag.Of(inv[i]?.Itemstack) != null) return true;
            return false;
        }

        private void OnResult(HolsterResultPacket p)
        {
            if (p == null) return;
            IClientPlayer plr = capi.World?.Player;
            if (plr?.Entity == null) return;
            if (!p.Ok)
            {
                AssetLocation loc = SoundUtil.Resolve(capi, SoundFail);
                var e = plr.Entity;
                if (loc != null) ModernArsenal.Shared.SoundUtil.PlayTunedAt(capi.World, loc, e.Pos.X, e.Pos.InternalY + 1.0, e.Pos.Z, null, 0.7f, 6f, 0.3f);   // a dull, quiet rustle
                string key = (HolsterFail)p.Reason switch
                {
                    HolsterFail.NothingToDraw => "holster-err-nothing",
                    HolsterFail.NoRoom => "holster-err-noroom",
                    HolsterFail.Busy => "holster-err-busy",
                    HolsterFail.Disabled => "holster-err-disabled",
                    _ => null,
                };
                if (key != null) capi.TriggerIngameError(this, "modernarsenal-holster", Lang.Get("modernarsenal:" + key));
                return;
            }
            if (p.DrawMs > 0)
                HolsterHooks.SetClientDraw(Math.Min(5f, p.DrawMs / 1000f), plr.InventoryManager?.ActiveHotbarSlot?.Itemstack, capi.ElapsedMilliseconds,
                    plr.InventoryManager?.ActiveHotbarSlotNumber ?? -1);   // v06r-security (SRV-3)
            else if (p.Stow != 0) LocalStow(plr.Entity, (HolsterPlace)p.Stow);
        }

        /// <summary>
        /// v052-gaps: the stow motion on the own player (third person). The server starts the same animation for everyone else; its
        /// sync does not reliably reach the own player, whose gun poses are run locally anyway (FirearmClient.UpdateHoldAnimation).
        /// </summary>
        private void LocalStow(Vintagestory.API.Common.Entities.Entity ent, HolsterPlace to)
        {
            string code = Firearms.TpPose.StowFor(HolsterPlace.None, to);
            IAnimationManager am = ent?.AnimManager;
            if (code == null || am == null || Firearms.TpPose.Resolve(ent, code, capi.Logger) != code) return;
            am.StopAnimation(code);
            am.StartAnimation(code);
            capi.Logger.Debug("[ModernArsenal] stow motion {0} (own player)", code);
            capi.Event.RegisterCallback(_ => SafeRun.Guard(capi.Logger, CtxNet, () => capi.World?.Player?.Entity?.AnimManager?.StopAnimation(code)), (int)Firearms.TpPose.StowMs);
        }
    }
}
