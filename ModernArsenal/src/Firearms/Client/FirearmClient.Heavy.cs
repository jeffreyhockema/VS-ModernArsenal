using System;
using Vintagestory.API.Client;
using Vintagestory.API.Common;
using ModernArsenal.Config;
using ModernArsenal.Shared;

namespace ModernArsenal.Firearms.Client
{
    /// <summary>
    /// v052-heavy: the shooter's side of bipods (and, in FirearmClient.Smoke.cs, barrel heat).
    /// The legs are a prediction: the same Shared/BipodRules.cs on the client's own view, checked at most 10 times a second, so they
    /// unfold the moment the player crouches behind cover. The gameplay multipliers (recoil, sway, spread) follow only the server's
    /// decision (player watched attribute <c>ma:bipod</c>, FirearmServer.Heavy.cs); when the two disagree for longer than
    /// <see cref="BipodTrustMs"/> the legs follow the server. A tripod gunner never uses the bipod (the tripod wins).
    /// </summary>
    public partial class FirearmClient
    {
        private const long BipodCheckMs = 100, BipodTrustMs = 400;
        private readonly BipodProbe bipodClientProbe = new BipodProbe();
        private BipodRest bipodPredicted;
        private long bipodCheckAt = -100000, bipodDisagreeSince = -1;
        private bool bipodShown;
        private float bipodLegW, bipodGameW;
        private long clipVariantAt = -100000;

        /// <summary>The server's bipod decision for this client's player (gameplay).</summary>
        private static BipodRest BipodOfServer(EntityPlayer e)
        {
            int v = e?.WatchedAttributes?.GetInt(BipodRules.AttrKey, 0) ?? 0;
            return v == 1 ? BipodRest.Ledge : v == 2 ? BipodRest.Ground : BipodRest.None;
        }

        /// <summary>Per frame while a gun is held: prediction, leg weight, gameplay weight, the click.</summary>
        private void UpdateBipod(EntityPlayer ent, float dt, long now, bool sprinting)
        {
            // the reload clips of a fitted magazine attachment (the Thompson drum slides out sideways); refreshed 4 times a second
            if (now - clipVariantAt > 250)
            {
                clipVariantAt = now;
                VmAnim.ClipVariant = AttachmentUtil.GetAttachment(stack, ArsenalAttr.SlotMagazine, capi.World)?.Collectible?.Code?.Path;
            }
            bool can = props?.Bipod != null && ArsenalConfig.Current.EnableBipods && ent.Alive
                       && Tripod.TripodHooks.MannedGunSlot(ent) == null && ent.MountedOn == null;
            BipodRest server = can ? BipodOfServer(ent) : BipodRest.None;
            if (!can) bipodPredicted = BipodRest.None;
            else if (now - bipodCheckAt >= BipodCheckMs)
            {
                bipodCheckAt = now;
                EntityControls c = ent.Controls;
                bool keep = bipodShown;
                bool still = ent.OnGround && !c.TriesToMove && !sprinting && !c.Jump && !ent.Swimming && !ent.FeetInLiquid;
                bool aimed = Ads.Target || (keep && (reloading || unjamming));
                bipodPredicted = still && aimed
                    ? BipodRules.Evaluate(props.Bipod, bipodClientProbe.Bind(capi.World, ent.Pos.Dimension),
                        ent.Pos.X + ent.LocalEyePos.X, ent.Pos.Y + ent.LocalEyePos.Y, ent.Pos.Z + ent.LocalEyePos.Z, ent.Pos.Y,
                        ent.Pos.Yaw, ent.Pos.Pitch, c.Sneak, keep)
                    : BipodRest.None;
            }

            bool want = bipodPredicted != BipodRest.None, srv = server != BipodRest.None;
            if (want != srv)
            {
                if (bipodDisagreeSince < 0) bipodDisagreeSince = now;
                if (now - bipodDisagreeSince > BipodTrustMs) want = srv;
            }
            else bipodDisagreeSince = -1;

            if (want != bipodShown)
            {
                bipodShown = want;
                // the shooter's own click (the server sends it to everyone else)
                SoundUtil.PlayAt(capi.World, want ? Server.FirearmServer.BipodDeploySound : Server.FirearmServer.BipodFoldSound,
                    ent.Pos.X, ent.Pos.InternalY + ent.LocalEyePos.Y - 0.3, ent.Pos.Z, null, 8f, 0.8f);
                if (ViewModel.VmDebug.Enabled)   // dev screenshot harness only (sound is muted there): the click shows in the log
                    capi.Logger.Notification("[ModernArsenal] bipod {0} ({1}, server {2}), sound {3}", want ? "deploy" : "fold", bipodPredicted, server,
                        want ? Server.FirearmServer.BipodDeploySound : Server.FirearmServer.BipodFoldSound);
            }
            bipodLegW = BipodRules.StepWeight(bipodLegW, bipodShown, dt);
            bipodGameW = BipodRules.StepWeight(bipodGameW, srv, dt);
            VmAnim.BipodW = bipodLegW;
            VmAnim.BipodSteady = BipodRules.Blend(ArsenalConfig.Current.BipodSwayMult, bipodGameW);
            BipodVisuals.LocalWeight = bipodLegW;
        }

        private void ResetBipod()
        {
            bipodPredicted = BipodRest.None;
            bipodShown = false;
            bipodLegW = bipodGameW = 0f;
            bipodDisagreeSince = -1;
            clipVariantAt = -100000;
            VmAnim.ClipVariant = null;
            VmAnim.BipodW = 0f;
            VmAnim.BipodSteady = 1f;
            BipodVisuals.LocalWeight = 0f;
        }

        /// <summary>Recoil multiplier of the bipod (server decision, server option BipodRecoilMult).</summary>
        private float BipodRecoil() => BipodRules.Blend(ArsenalConfig.Current.BipodRecoilMult, bipodGameW);

        /// <summary>Spread multiplier of the bipod (server decision, server option BipodSpreadMult).</summary>
        private float BipodSpread() => BipodRules.Blend(ArsenalConfig.Current.BipodSpreadMult, bipodGameW);
    }
}
