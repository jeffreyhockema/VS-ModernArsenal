using System;
using Vintagestory.API.Client;
using Vintagestory.API.Common;
using Vintagestory.API.Config;
using Vintagestory.API.MathTools;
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

        // v053-mauser: AutoShot presses the thrust key through this, so a client window without the mouse grab (not focused) still thrusts
        private bool debugThrust;
        public bool DebugBayonet(KeyCombination comb)
        {
            debugThrust = true;
            try { return GuardKey(OnBayonetKey, comb); }
            finally { debugThrust = false; }
        }

        private bool OnBayonetKey(KeyCombination comb)
        {
            if (props == null || stack == null || (!debugThrust && !CanUseGunKeys())) return false;   // no gun: the key passes through (review-2026-12: nor for a spectator)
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

        // ---------------------------------------------------------------- v052-gaps: the blade strikes a block

        /// <summary>Particles per block hit: chips of the block, and sparks on stone / metal (the thrust cooldown caps the rate).</summary>
        private const int ImpactChips = 7, ImpactSparks = 5;
        private SimpleParticleProperties bayonetSparks;
        private long lastBayonetImpactMs = -100000;
        /// <summary>Dev harness (AutoShot MP check): block-hit packets this client received.</summary>
        internal static int DebugBayonetImpacts;

        /// <summary>The server says a thrust struck a block: material sound, chips of the block, sparks on stone and metal (client setting BayonetImpactFx).</summary>
        private void OnBayonetImpact(BayonetImpactPacket pkt)
        {
            if (pkt == null) return;
            DebugBayonetImpacts++;
            if (!ArsenalClientConfig.Current.BayonetImpactFx) return;
            var kind = (BayonetImpact)pkt.Kind;
            string sound = BayonetRules.ImpactSound(kind);
            if (sound == null) return;
            long now = capi.ElapsedMilliseconds;
            if (now - lastBayonetImpactMs < 60) return;   // several thrusters at one wall: at most ~16 impacts a second
            lastBayonetImpactMs = now;

            SoundUtil.PlayAt(capi.World, sound, pkt.X, pkt.Y, pkt.Z, null, kind == BayonetImpact.Metal ? 20f : 16f, kind == BayonetImpact.Soft ? 0.7f : 0.85f);
            capi.Logger.Debug("[ModernArsenal] bayonet block hit: {0} at {1:0.0} {2:0.0} {3:0.0}, sound {4}", kind, pkt.X, pkt.Y, pkt.Z, sound);   // AutoShot mutes sound: the log is the proof

            BlockFacing face = pkt.Face >= 0 && pkt.Face < BlockFacing.ALLFACES.Length ? BlockFacing.ALLFACES[pkt.Face] : BlockFacing.UP;
            Vec3i n = face.Normali;
            var at = new Vec3d(pkt.X + n.X * 0.04, pkt.Y + n.Y * 0.04, pkt.Z + n.Z * 0.04);
            var bpos = new BlockPos(pkt.BlockX, pkt.BlockY, pkt.BlockZ);
            Block b = capi.World.BlockAccessor.GetBlock(bpos);
            if (b != null && b.Id != 0)
                capi.World.SpawnCubeParticles(bpos, at, 0.12f, ImpactChips, kind == BayonetImpact.Soft ? 0.5f : 0.35f, null, new Vec3f(n.X * 1.4f, 0.6f + n.Y * 1.0f, n.Z * 1.4f));
            if (!BayonetRules.Sparks(kind)) return;

            bayonetSparks ??= new SimpleParticleProperties(ImpactSparks, 0, ColorUtil.ToRgba(255, 255, 215, 130), new Vec3d(), new Vec3d(),
                new Vec3f(), new Vec3f(), 0.18f, 1.3f, 0.04f, 0.08f, EnumParticleModel.Cube)
            {
                VertexFlags = 255,
                WithTerrainCollision = true,
                Bounciness = 0.35f,
                SizeEvolve = new EvolvingNatFloat(EnumTransformFunction.LINEAR, -0.04f),
            };
            bool dim = ArsenalClientConfig.Current.ReducedFlash;   // accessibility: fewer, dimmer sparks
            bayonetSparks.MinQuantity = dim ? 2 : ImpactSparks - (kind == BayonetImpact.Stone ? 2 : 0);
            bayonetSparks.LightEmission = dim ? 0 : ColorUtil.ToRgba(255, 255, 200, 100);
            bayonetSparks.MinPos.Set(at.X - 0.02, at.Y - 0.02, at.Z - 0.02);
            bayonetSparks.AddPos.Set(0.04, 0.04, 0.04);
            bayonetSparks.MinVelocity.Set(n.X * 2.2f - 1.2f, n.Y * 2.2f - 0.2f, n.Z * 2.2f - 1.2f);
            bayonetSparks.AddVelocity.Set(2.4f, 2.2f, 2.4f);
            capi.World.SpawnParticles(bayonetSparks);
        }
    }
}
