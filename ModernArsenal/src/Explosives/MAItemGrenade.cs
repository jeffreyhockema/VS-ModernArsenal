using System;
using System.Text;
using Vintagestory.API.Client;
using Vintagestory.API.Common;
using Vintagestory.API.Common.Entities;
using Vintagestory.API.Config;
using Vintagestory.API.MathTools;

namespace ModernArsenal.Explosives
{
    /// <summary>
    /// Frag / flash grenade. Hold RMB: pin pulled, fuse burning (cooking). Release: throw with power scaling over the first
    /// <c>maxThrowCharge</c> seconds of the hold. Holding past the fuse detonates it in the hand.
    /// OnHeld* runs on BOTH sides; every gameplay decision (stack, spawn, explosion) happens on the server only.
    /// </summary>
    public class MAItemGrenade : Item
    {
        /// <summary>Server-side flag on the thrower: "a pin is pulled and nothing was thrown yet". Guards against double throws
        /// (e.g. in-hand explosion followed by the client's late Stop packet).</summary>
        private const string AttrPulled = "ma:grenadePulled";

        private GrenadeProps Props => GrenadeProps.FromCollectible(this);

        public override void OnHeldInteractStart(ItemSlot slot, EntityAgent byEntity, BlockSelection blockSel, EntitySelection entitySel, bool firstEvent, ref EnumHandHandling handling)
        {
            // sneak + looking at a block: let normal block interaction happen
            if (byEntity.Controls.ShiftKey && blockSel != null)
            {
                base.OnHeldInteractStart(slot, byEntity, blockSel, entitySel, firstEvent, ref handling);
                return;
            }
            if (!firstEvent || slot.Itemstack == null || slot.StackSize < 1) return;

            handling = EnumHandHandling.PreventDefault;

            if (byEntity.World.Side == EnumAppSide.Server)
            {
                byEntity.Attributes.SetBool(AttrPulled, true);
                PlaySound(byEntity, Props.SoundPin ?? "modernarsenal:sounds/explosive/pin", 24f);
            }
        }

        public override bool OnHeldInteractStep(float secondsUsed, ItemSlot slot, EntityAgent byEntity, BlockSelection blockSel, EntitySelection entitySel)
        {
            if (byEntity.World.Side == EnumAppSide.Server)
            {
                if (!byEntity.Attributes.GetBool(AttrPulled)) return false;
                if (secondsUsed >= Props.Fuse)
                {
                    // cooked too long
                    byEntity.Attributes.RemoveAttribute(AttrPulled);
                    ExplodeInHand(slot, byEntity);
                    return false;
                }
            }
            return true;
        }

        public override bool OnHeldInteractCancel(float secondsUsed, ItemSlot slot, EntityAgent byEntity, BlockSelection blockSel, EntitySelection entitySel, EnumItemUseCancelReason cancelReason)
        {
            if (cancelReason == EnumItemUseCancelReason.ReleasedMouse) return true;   // -> Stop() is called right after and throws

            // Slot change / drop / death / GUI with the pin pulled: the grenade can't be un-pinned, it falls at the player's feet.
            if (byEntity.World.Side == EnumAppSide.Server && byEntity.Attributes.GetBool(AttrPulled))
            {
                byEntity.Attributes.RemoveAttribute(AttrPulled);
                float remaining = Props.Fuse - secondsUsed;
                if (remaining <= 0.05f) ExplodeInHand(slot, byEntity);
                else Throw(slot, byEntity, 0f, remaining);
            }
            return true;
        }

        public override void OnHeldInteractStop(float secondsUsed, ItemSlot slot, EntityAgent byEntity, BlockSelection blockSel, EntitySelection entitySel)
        {
            if (byEntity.World.Side == EnumAppSide.Client)
            {
                PlayThrowAnimation(byEntity);
                return;
            }
            if (!byEntity.Attributes.GetBool(AttrPulled)) return;
            byEntity.Attributes.RemoveAttribute(AttrPulled);

            GrenadeProps p = Props;
            float remaining = p.Fuse - secondsUsed;
            if (remaining <= 0.05f)
            {
                ExplodeInHand(slot, byEntity);
                return;
            }
            float charge = p.MaxThrowCharge <= 0f ? 1f : GameMath.Clamp(secondsUsed / p.MaxThrowCharge, 0f, 1f);
            PlayThrowAnimation(byEntity);
            Throw(slot, byEntity, charge, remaining);
        }

        // ------------------------------------------------------------------ server actions

        private void Throw(ItemSlot slot, EntityAgent byEntity, float charge, float fuseRemaining)
        {
            IWorldAccessor world = byEntity.World;
            GrenadeProps p = Props;
            if (slot?.Itemstack == null || slot.Itemstack.Collectible != this) return;

            EntityProperties type = p.Entity == null ? null : world.GetEntityType(new AssetLocation(p.Entity));
            if (type == null)
            {
                world.Logger.Warning("[ModernArsenal] Grenade entity '{0}' not found.", p.Entity);
                return;
            }
            Entity e = world.ClassRegistry.CreateEntity(type);
            if (e == null) return;
            if (e is MAEntityGrenade g)
            {
                g.FiredBy = byEntity;
                g.Fuse = fuseRemaining;
            }

            Vec3d eye = byEntity.Pos.XYZ.Add(byEntity.LocalEyePos);
            Vec3d look = Vec3d.Zero.AheadCopy(1.0, byEntity.Pos.Pitch, byEntity.Pos.Yaw);
            Vec3d dir = new Vec3d(look.X, look.Y + 0.12, look.Z);   // lob slightly upwards
            double l = dir.Length();
            dir.X /= l; dir.Y /= l; dir.Z /= l;

            // charge 0 (dropped) lands at the feet; full charge flies at MotionSpeed (blocks per 1/60 s)
            double speed = p.MotionSpeed * (0.35 + 0.65 * charge);
            if (charge <= 0f) { dir.Set(0, 0.0, 0); speed = 0; }

            Vec3d spawn = charge <= 0f
                ? byEntity.Pos.XYZ.AddCopy(0, 0.6, 0)
                : eye.AddCopy(look.X * 0.4, look.Y * 0.4 - 0.2, look.Z * 0.4);
            e.Pos.SetPosWithDimension(spawn);
            e.Pos.Motion.Set(dir.X * speed, dir.Y * speed, dir.Z * speed);
            e.Pos.Yaw = byEntity.Pos.Yaw;
            e.World = world;
            world.SpawnPriorityEntity(e);

            PlaySound(byEntity, p.SoundThrow ?? "modernarsenal:sounds/explosive/grenade-throw", 32f);
            Consume(slot, byEntity);
        }

        private void ExplodeInHand(ItemSlot slot, EntityAgent byEntity)
        {
            if (slot?.Itemstack == null || slot.Itemstack.Collectible != this) return;
            Vec3d at = byEntity.Pos.XYZ.Add(byEntity.LocalEyePos).AddCopy(0, -0.3, 0);
            Consume(slot, byEntity);
            Props.Detonate(byEntity.World, at, byEntity, null);
        }

        private static void Consume(ItemSlot slot, EntityAgent byEntity)
        {
            if (byEntity is EntityPlayer ep && ep.Player?.WorldData?.CurrentGameMode == EnumGameMode.Creative) return;
            slot.TakeOut(1);
            slot.MarkDirty();
        }

        private static void PlaySound(EntityAgent byEntity, string path, float range)
        {
            Vec3d p = byEntity.Pos.XYZ.Add(byEntity.LocalEyePos);
            ExplosiveSounds.PlayAt(byEntity.World, path, p.X, p.Y, p.Z, range, 0.8f);
        }

        private static void PlayThrowAnimation(EntityAgent byEntity)
        {
            try
            {
                byEntity.AnimManager?.StartAnimation("throw");
                byEntity.World.RegisterCallback(dt => byEntity.AnimManager?.StopAnimation("throw"), 450);
            }
            catch (Exception) { /* animation is cosmetic */ }
        }

        // ------------------------------------------------------------------ tooltip

        public override void GetHeldItemInfo(ItemSlot inSlot, StringBuilder dsc, IWorldAccessor world, bool withDebugInfo)
        {
            base.GetHeldItemInfo(inSlot, dsc, world, withDebugInfo);
            GrenadeProps p = Props;
            dsc.AppendLine(Lang.Get("modernarsenal:grenade-info-fuse", p.Fuse.ToString("0.0")));
            if (p.IsFlash)
            {
                dsc.AppendLine(Lang.Get("modernarsenal:grenade-info-flash", p.FlashRadius.ToString("0")));
            }
            else
            {
                dsc.AppendLine(Lang.Get("modernarsenal:grenade-info-frag", p.Damage.ToString("0"), p.InjureRadius.ToString("0")));
            }
            dsc.AppendLine(Lang.Get("modernarsenal:grenade-info-hint"));
        }

        public override WorldInteraction[] GetHeldInteractionHelp(ItemSlot inSlot)
        {
            return new[]
            {
                new WorldInteraction
                {
                    ActionLangCode = "modernarsenal:grenade-help-throw",
                    MouseButton = EnumMouseButton.Right
                }
            };
        }
    }
}
