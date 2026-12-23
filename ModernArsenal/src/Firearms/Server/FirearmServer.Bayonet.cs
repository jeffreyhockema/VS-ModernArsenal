using System;
using System.Collections.Generic;
using Vintagestory.API.Common;
using Vintagestory.API.Common.Entities;
using Vintagestory.API.Config;
using Vintagestory.API.MathTools;
using Vintagestory.API.Server;
using ModernArsenal.Config;
using ModernArsenal.Firearms.Ballistics;
using ModernArsenal.Firearms.Net;
using ModernArsenal.Shared;

namespace ModernArsenal.Firearms.Server
{
    // v06-bayonet: the bayonet thrust (key V, GunAction.Bayonet). A server-side melee hit: the server uses the player's own eye position
    // and look direction (the packet carries no aim, so there is nothing to forge), traces blocks then entities with the precise hit
    // test, and damages through ReceiveDamage with CauseEntity = the player, exactly like a bullet (PvP rules, claims-by-privilege).
    public partial class FirearmServer
    {
        private const string SoundStab = "modernarsenal:sounds/weapon/bayonet-stab";
        private const string SoundSwish = "modernarsenal:sounds/weapon/bayonet-swish";
        private const string SoundBreak = "modernarsenal:sounds/weapon/bayonet-break";

        private void HandleBayonet(IServerPlayer player, ItemSlot slot, FirearmProps props, ShooterState st, long now)
        {
            ArsenalConfig cfg = ArsenalConfig.Current;
            EntityPlayer shooter = player.Entity;
            if (!cfg.EnableBayonet || shooter == null || !shooter.Alive) return;
            if (player.WorldData?.CurrentGameMode == EnumGameMode.Spectator) return;
            if (st.Busy || GlReloading(player)) return;   // not while reloading / clearing a jam, nor (v06-integration) while the left hand loads the M203
            if (shooter.MountedOn != null) return;
            if (Holster.HolsterHooks.ServerDrawing(player.PlayerUID, now, slot.Itemstack)) return;   // v06-integration: no thrust while a drawn gun is still coming up (v06-holster lockout)

            ItemStack gun = slot.Itemstack;
            ItemStack bay = AttachmentUtil.GetAttachment(gun, ArsenalAttr.SlotBayonet, sapi.World);
            BayonetProps bp = AttachmentProps.FromStack(bay).Bayonet;
            if (bay?.Collectible == null || bp == null) return;
            if (bay.Collectible.GetMaxDurability(bay) > 0 && bay.Collectible.GetRemainingDurability(bay) <= 0) return;

            if (!BayonetRules.CooldownReady(now, st.BayonetNextMs)) return;
            st.BayonetNextMs = now + BayonetRules.CooldownMs(bp.CooldownSec, cfg.BayonetCooldownMult);

            // a thrust drops the sights: ADS ends, and every player sees the third-person stab (v052-gaps: ma-stab-<group>, TpPose.StabMs;
            // a gun without a stab animation raises the gun like a shot, as before). A new thrust while the last stab still runs restarts it.
            if (st.Ads) { st.SetAds(false, now); ApplyMoveStats(player, st, props); }
            st.StabUntilMs = now + TpPose.StabMs;
            if (props.StabAnimation != null && st.HoldAnim == TpPose.Resolve(shooter, props.StabAnimation, sapi.Logger))
            {
                try { shooter.AnimManager?.StopAnimation(st.HoldAnim); } catch (Exception) { /* cosmetic, re-asserted next tick */ }
                st.HoldAnim = null;
            }
            SetHoldAnimation(player, st, PoseFor(player, st, props, now));

            Vec3d origin = shooter.Pos.XYZ.Add(shooter.LocalEyePos);
            Vec3d dir = AimMath.Forward(shooter.Pos.Pitch, shooter.Pos.Yaw);
            double maxLen = Math.Max(0.5f, bp.Reach) + BayonetRules.ReachSlack;

            BlockTraceResult bt = ShotTracer.TraceBlocks(sapi.World, origin, dir, maxLen, null);
            double entLen = ShotTracer.EntityReach(bt, maxLen);
            Entity[] cands = ShotTracer.Candidates(sapi.World, origin, dir, entLen, shooter.EntityId);
            EntitySelection esel = ShotTracer.TraceEntity(sapi.World, origin, dir, entLen, shooter.EntityId, null, cands);

            Entity target = esel?.Entity;
            Vec3d hit = target != null ? ShotTracer.HitPoint(esel) : null;
            if (target == null || !BayonetRules.InReach(origin.DistanceTo(hit), bp.Reach))
            {
                PlayRemote(SoundSwish, origin.X, origin.Y, origin.Z, player, 24f, 0.7f);
                // v052-gaps: the blade met a block before any creature (the entity trace already stops at the block): it stops there with a
                // material sound and chips, never breaks the block, and wears the bayonet like a landed stab (BayonetBlockWear)
                if (target == null && bt.BlockSel != null && BayonetRules.InReach(bt.Distance, bp.Reach)) BayonetBlockHit(player, slot, gun, bay, bp, bt);
                return;
            }

            float meleeStat = 1f;
            try { meleeStat = shooter.Stats.GetBlended("meleeWeaponsDamage"); } catch (Exception) { /* stat missing: plain damage */ }
            float dmg = BayonetRules.Damage(bp.Damage, cfg.BayonetDamageMult, meleeStat, target is EntityPlayer, cfg.PlayerDamageMult,
                cfg.GlobalDamageMult, BossRules.Mult(target));   // v06r-security (BAL-8): GlobalDamageMult and BossDamageMult, as every other damage path
            bool wasAlive = target.Alive, accepted = false;
            if (dmg > 0f)
            {
                try
                {
                    var src = new DamageSource
                    {
                        Source = EnumDamageSource.Player,
                        SourceEntity = shooter,
                        CauseEntity = shooter,
                        Type = EnumDamageType.PiercingAttack,
                        HitPosition = esel.HitPosition.Clone(),
                        DamageTier = Math.Max(0, bp.DamageTier),
                        KnockbackStrength = 0.35f,
                    };
                    accepted = target.ReceiveDamage(src, dmg);
                }
                catch (Exception e) { SafeRun.Warn(sapi.Logger, "damage:" + target.Code, "Bayonet damage to " + target.Code + " failed", e); }
            }

            // gore: a stab is a small wound (caliber profile "bayonet": no exit, never severs) through the same hand-off as a bullet
            try
            {
                var stats = new FirearmStats { Base = new FirearmProps { Valid = true, GunId = props.GunId, Category = props.Category, Caliber = BayonetRules.GoreProfile }, Damage = dmg, Pellets = 1 };
                Gore.Shared.GoreShotContext gore = Gore.Fx.ShotGoreContext.Begin(sapi, player, stats, origin);
                if (gore != null)
                {
                    gore.ShooterPredicts = false;
                    Gore.Fx.ShotGoreContext.Pellet(gore, target, esel, hit, dir, false, 0, origin.DistanceTo(hit), 0, dmg);
                    Gore.Fx.ShotGoreContext.Result(gore, target, dmg, accepted, wasAlive);
                    Gore.Shared.GoreServerHooks.Shot(gore);
                }
            }
            catch (Exception e) { SafeRun.Warn(sapi.Logger, "server.bayonet-gore", "Bayonet gore failed (stab unaffected)", e); }

            PlayRemote(SoundStab, hit.X, hit.Y, hit.Z, null, 28f, 0.9f);
            if (!accepted) return;
            channel.SendPacket(new HitConfirmPacket { Headshot = false, Kill = wasAlive && !target.Alive }, player);
            if (!IsCreative(player)) WearBayonet(player, slot, gun, bay, BayonetRules.Wear(bp.WearPerHit, cfg.BayonetWearMult));
        }

        /// <summary>Range (blocks) within which players get the block-hit packet (sound and chips).</summary>
        private const float BayonetImpactRange = 20f;

        /// <summary>v052-gaps: a thrust that strikes a block. Server-authoritative: the server's own trace picks the block; clients only show it.</summary>
        private void BayonetBlockHit(IServerPlayer player, ItemSlot slot, ItemStack gun, ItemStack bay, BayonetProps bp, BlockTraceResult bt)
        {
            BlockPos pos = bt.BlockSel.Position;
            Block block = sapi.World.BlockAccessor.GetBlock(pos);
            if (block == null || block.Id == 0) return;
            BayonetImpact kind = BayonetRules.ImpactOf(block.BlockMaterial.ToString());
            if (kind == BayonetImpact.None) return;
            Vec3d at = bt.End;
            try
            {
                var pkt = new BayonetImpactPacket
                {
                    X = at.X, Y = at.Y, Z = at.Z, BlockX = pos.X, BlockY = pos.InternalY, BlockZ = pos.Z,   // InternalY: the client reads the block back with the same accessor
                    Face = bt.BlockSel.Face?.Index ?? BlockFacing.UP.Index, Kind = (int)kind,
                };
                float r2 = BayonetImpactRange * BayonetImpactRange;
                var targets = new List<IServerPlayer>();
                foreach (IPlayer pl in sapi.World.AllOnlinePlayers)
                {
                    if (pl is not IServerPlayer sp || sp.Entity == null || sp.ConnectionState != EnumClientState.Playing) continue;
                    if (sp.Entity.Pos.SquareDistanceTo(at) <= r2) targets.Add(sp);
                }
                if (targets.Count > 0) channel.SendPacket(pkt, targets.ToArray());
            }
            catch (Exception e) { SafeRun.Warn(sapi.Logger, "server.bayonet-block", "Bayonet block hit broadcast failed", e); }

            ArsenalConfig cfg = ArsenalConfig.Current;
            if (!IsCreative(player)) WearBayonet(player, slot, gun, bay, BayonetRules.BlockWear(bp.WearPerHit, cfg.BayonetWearMult, cfg.BayonetBlockWear));
        }

        /// <summary>Costs the bayonet durability; at zero it breaks and leaves the gun.</summary>
        private void WearBayonet(IServerPlayer player, ItemSlot slot, ItemStack gun, ItemStack bay, int wear)
        {
            if (wear <= 0) return;
            int max = bay.Collectible.GetMaxDurability(bay);
            if (max <= 0) return;
            int left = BayonetRules.Remaining(max, bay.Collectible.GetRemainingDurability(bay), wear);
            if (left <= 0)
            {
                AttachmentUtil.SetAttachment(gun, ArsenalAttr.SlotBayonet, null);
                Vec3d p = player.Entity.Pos.XYZ;
                PlayRemote(SoundBreak, p.X, player.Entity.Pos.InternalY + 1, p.Z, null, 16f, 0.8f);   // v06r-integration: InternalY (CLI-4)
                sapi.SendMessage(player, GlobalConstants.GeneralChatGroup, Lang.GetL(player.LanguageCode ?? Lang.CurrentLocale, "modernarsenal:bayonet-broke", bay.GetName()), EnumChatType.Notification);
            }
            else
            {
                ItemStack copy = bay.Clone();
                copy.Attributes.SetInt("durability", left);
                AttachmentUtil.SetAttachment(gun, ArsenalAttr.SlotBayonet, copy);
            }
            slot.MarkDirty();
        }
    }
}
