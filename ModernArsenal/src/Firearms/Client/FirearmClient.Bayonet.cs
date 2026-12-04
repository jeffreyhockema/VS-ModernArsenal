using System;
using Vintagestory.API.Client;
using Vintagestory.API.Common;
using Vintagestory.API.Config;
using ModernArsenal.Config;
using ModernArsenal.Firearms.Net;
using ModernArsenal.Shared;

namespace ModernArsenal.Firearms.Client
{
    // v06-bayonet: key V thrusts with the bayonet fitted to the held gun. The client only predicts (view-model lunge, swish, local
    // third-person pose, ADS drop); the server decides the hit (FirearmServer.Bayonet.cs).
    public partial class FirearmClient
    {
        public const string HotkeyBayonet = "modernarsenal-bayonet";
        /// <summary>Length of the first-person lunge animation (seconds).</summary>
        private const float ThrustSeconds = 0.5f;

        private long bayonetNextMs, noAdsUntilMs;

        private void RegisterBayonetKey()
        {
            // V is free in vanilla 1.22 (only Ctrl+V is taken); rebindable in Settings > Controls. (Z, the old fallback, is now the v06-holster draw / stow key.)
            capi.Input.RegisterHotKey(HotkeyBayonet, Lang.Get("modernarsenal:hotkey-bayonet"), GlKeys.V, HotkeyType.CharacterControls);
            capi.Input.SetHotKeyHandler(HotkeyBayonet, k => GuardKey(OnBayonetKey, k));
        }

        /// <summary>True while a thrust keeps the sights down (ADS is not re-entered until the lunge is over).</summary>
        private bool BayonetBlocksAds(long now) => now < noAdsUntilMs;

        private bool OnBayonetKey(KeyCombination comb)
        {
            if (props == null || stack == null || !capi.Input.MouseGrabbed) return false;   // no gun: the key passes through
            ArsenalConfig cfg = ArsenalConfig.Current;
            ItemStack bay = AttachmentUtil.GetAttachment(stack, ArsenalAttr.SlotBayonet, capi.World);
            BayonetProps bp = AttachmentProps.FromStack(bay).Bayonet;
            if (bp == null) return false;                                                   // no bayonet fitted: passes through
            if (!cfg.EnableBayonet) return true;

            long now = capi.ElapsedMilliseconds;
            var plr = capi.World?.Player;
            if (plr?.Entity == null || !plr.Entity.Alive) return true;
            if (reloading || unjamming || glReloading) return true;   // not while reloading / clearing a jam, nor (v06-integration) while loading the M203
            if (now < bayonetNextMs) return true;
            if (now < nextShotMs) return true;                                              // v06-integration: not while the gun is still coming up (equip delay, v06-holster draw time) or cycling a shot
            bayonetNextMs = now + BayonetRules.CooldownMs(bp.CooldownSec, cfg.BayonetCooldownMult);

            // the thrust drops the sights
            adsToggled = false;
            noAdsUntilMs = now + (long)(ThrustSeconds * 1000f);
            burstLeft = 0;
            // third person (v052-gaps): the stab animation for TpPose.StabMs (the server shows it to everybody else); a thrust while the
            // last stab still runs starts it again
            stabUntilMs = now + TpPose.StabMs;
            if (holdAnim != null && props.StabAnimation != null && holdAnim == props.StabAnimation)
            {
                try { plr.Entity.AnimManager?.StopAnimation(holdAnim); } catch (Exception) { /* cosmetic */ }
                holdAnim = null;
            }
            VmAnim.StartThrust(ThrustSeconds);

            var e = plr.Entity;
            SoundUtil.PlayAt(capi.World, "modernarsenal:sounds/weapon/bayonet-swish", e.Pos.X, e.Pos.InternalY + e.LocalEyePos.Y, e.Pos.Z, null, 16f, 0.6f);
            channel.SendPacket(new GunActionPacket { Action = (int)GunAction.Bayonet, HotbarSlot = slotNum });
            return true;
        }
    }
}
