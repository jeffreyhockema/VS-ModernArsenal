using System;
using Vintagestory.API.Client;
using Vintagestory.API.Common;
using Vintagestory.API.Common.Entities;
using Vintagestory.API.Config;
using Vintagestory.API.MathTools;
using Vintagestory.API.Server;
using ModernArsenal.Config;
using ModernArsenal.Firearms.Ballistics;

namespace ModernArsenal.Debug
{
    /// <summary>
    /// Wooden training dummy for the test menu (<c>modernarsenal:targetdummy</c>). It has no AI, cannot be knocked back and never dies:
    /// every damage call that reaches <see cref="ReceiveDamage"/> (guns, explosions, melee, anything) is accepted and reported, but
    /// no health is ever lost, so there is nothing to reset. The server tells nearby clients about each hit
    /// (<see cref="DummyHitPacket"/>); the client overlay shows floating numbers and the running stats (see DummyOverlayRenderer).
    ///
    /// It derives from EntityAgent on purpose: the gun, rocket and explosion code only considers EntityAgent (or entities with a health
    /// behaviour) as targets, so a plain Entity would be shot through.
    ///
    /// Headshots use the same rule as the firearm code (<see cref="ShotTracer.IsHeadshot"/>: top 20 % of the selection box, or
    /// within 0.3 blocks of the eye height) on <see cref="DamageSource.HitPosition"/>, which the gun code fills with the hit point
    /// relative to the entity. Damage without a hit position (explosions) counts as a body hit.
    /// Sneak + right-click with an empty hand removes it (needs the gamemode privilege, like the menu).
    /// </summary>
    public class MAEntityTargetDummy : EntityAgent
    {
        private const double NotifyRange = 96.0;

        public override bool ShouldReceiveDamage(DamageSource damageSource, float damage)
        {
            if (damageSource != null && damageSource.Type == EnumDamageType.Heal) return false;
            if (World != null && World.Side == EnumAppSide.Server && damageSource?.CauseEntity is EntityPlayer ep
                && ep.Player != null && !ep.Player.HasPrivilege(Privilege.attackcreatures))
            {
                return false;
            }
            return true;
        }

        public override bool ReceiveDamage(DamageSource damageSource, float damage)
        {
            if (World == null || World.Side != EnumAppSide.Server || damageSource == null) return false;
            if (damage <= 0f || !ShouldReceiveDamage(damageSource, damage)) return false;

            bool head = false;
            float hitY = 1.0f;
            if (damageSource.HitPosition != null)
            {
                hitY = (float)damageSource.HitPosition.Y;
                head = ArsenalConfig.Current.EnableHeadshots
                    && ShotTracer.IsHeadshot(new EntitySelection { Entity = this, HitPosition = damageSource.HitPosition });
            }

            Broadcast(damage, head, hitY);
            return true; // nothing is subtracted anywhere: the dummy is unkillable
        }

        private void Broadcast(float damage, bool head, float hitY)
        {
            ICoreServerAPI sapi = Api as ICoreServerAPI;
            IServerNetworkChannel channel = sapi?.Network.GetChannel(TestMenuIds.Channel);
            if (channel == null) return;

            var packet = new DummyHitPacket { EntityId = EntityId, Damage = damage, Headshot = head, HitY = hitY };
            foreach (IPlayer p in World.AllOnlinePlayers)
            {
                if (!(p is IServerPlayer sp) || sp.ConnectionState != EnumClientState.Playing || sp.Entity == null) continue;
                if (sp.Entity.Pos.Dimension != Pos.Dimension || sp.Entity.Pos.SquareDistanceTo(Pos) > NotifyRange * NotifyRange) continue;
                channel.SendPacket(packet, sp);
            }
        }

        public override void OnInteract(EntityAgent byEntity, ItemSlot itemslot, Vec3d hitPosition, EnumInteractMode mode)
        {
            if (World != null && World.Side == EnumAppSide.Server && mode == EnumInteractMode.Interact
                && byEntity is EntityPlayer ep && ep.Player != null && byEntity.Controls.ShiftKey
                && (itemslot == null || itemslot.Empty) && ep.Player.HasPrivilege(Privilege.gamemode))
            {
                (World as IServerWorldAccessor)?.DespawnEntity(this, new EntityDespawnData { Reason = EnumDespawnReason.Removed });
                return;
            }
            // W4 (gore): right-click with an empty hand (no sneak) patches the bullet holes (the wounds the gore system stored on it).
            if (World != null && World.Side == EnumAppSide.Server && mode == EnumInteractMode.Interact
                && byEntity is EntityPlayer pp && pp.Player != null && !byEntity.Controls.ShiftKey && (itemslot == null || itemslot.Empty))
            {
                ModernArsenal.Gore.Shared.GoreAttr.ClearWounds(this);
                World.PlaySoundAt(new AssetLocation("game:sounds/block/planks"), this, null, true, 16f, 0.6f * ModernArsenal.Shared.SoundTuning.Factor("game:sounds/block/planks"));
                return;
            }
            base.OnInteract(byEntity, itemslot, hitPosition, mode);
        }

        public override WorldInteraction[] GetInteractionHelp(IClientWorldAccessor world, EntitySelection es, IClientPlayer player)
        {
            var patch = new WorldInteraction { ActionLangCode = "modernarsenal:target-help-patch", MouseButton = EnumMouseButton.Right };
            if (player == null || !player.HasPrivilege(Privilege.gamemode)) return new[] { patch };   // removal needs gamemode
            return new[]
            {
                patch,
                new WorldInteraction
                {
                    ActionLangCode = ArsenalIdsLang.DummyRemove,
                    MouseButton = EnumMouseButton.Right,
                    HotKeyCode = "shift",
                },
            };
        }
    }

    internal static class ArsenalIdsLang
    {
        public const string DummyRemove = "modernarsenal:testmenu-dummy-remove";
    }
}
