using System;
using System.Collections.Generic;
using ModernArsenal.Restoration;
using ModernArsenal.Shared;
using Vintagestory.API.Client;
using Vintagestory.API.Common;
using Vintagestory.API.Config;
using Vintagestory.API.Datastructures;
using Vintagestory.API.MathTools;

namespace ModernArsenal.Gunsmith
{
    /// <summary>
    /// Bench inventory: 0 = gun (or a rusted gun), 1..4 = optic/muzzle/magazine/underbarrel and 9 = bayonet (live view of the gun's ma:attach tree), 5 = repair kit,
    /// 6..8 = restoration inputs (mechanism, barrel, fat).
    /// The same logic runs on both sides (client prediction); the server is authoritative and its slot updates overwrite the client.
    /// </summary>
    public class InventoryGunsmith : InventoryBase, ISlotProvider
    {
        public const int GunSlotId = 0;
        public const int FirstAttachSlotId = 1;
        public const int KitSlotId = 5;
        /// <summary>Restoration inputs (rusted gun in slot 0): firing mechanism, barrel, fat. Slot 5 (the kit) is shared.</summary>
        public const int PartMechSlotId = 6;
        public const int PartBarrelSlotId = 7;
        public const int PartFatSlotId = 8;
        /// <summary>v06-bayonet: the bayonet slot (an extra attachment slot kept after the restoration slots so no existing slot id moves).</summary>
        public const int BayonetSlotId = 9;
        public const int SlotCount = 10;

        /// <summary>Bench slot id of attachment slot index <paramref name="i"/> (index in ArsenalAttr.Slots).</summary>
        public static int SlotIdOf(int i) => i < 4 ? FirstAttachSlotId + i : BayonetSlotId + (i - 4);
        /// <summary>Attachment slot name of a bench slot id (optic..underbarrel, bayonet), or null when the id is no attachment slot.</summary>
        public static string SlotNameOf(int slotId)
        {
            if (slotId >= FirstAttachSlotId && slotId < KitSlotId) return ArsenalAttr.Slots[slotId - FirstAttachSlotId];
            if (slotId == BayonetSlotId) return ArsenalAttr.SlotBayonet;
            return null;
        }
        public static bool IsAttachSlotId(int slotId) => SlotNameOf(slotId) != null;

        private ItemSlot[] slots;
        private bool busy;

        /// <summary>Bench position (set by the block entity; used for sounds / dropping rounds).</summary>
        public BlockPos BenchPos;
        /// <summary>Server: the player whose packet is being processed right now (receives surplus rounds).</summary>
        public IPlayer Actor;

        public ItemSlot[] Slots => slots;
        public override int Count => SlotCount;

        public InventoryGunsmith(string inventoryID, ICoreAPI api) : base(inventoryID, api)
        {
            slots = GenEmptySlots(SlotCount);
        }

        public InventoryGunsmith(string className, string instanceID, ICoreAPI api) : base(className, instanceID, api)
        {
            slots = GenEmptySlots(SlotCount);
        }

        public override ItemSlot this[int slotId]
        {
            get => slotId < 0 || slotId >= SlotCount ? null : slots[slotId];
            set
            {
                if (slotId < 0 || slotId >= SlotCount) throw new ArgumentOutOfRangeException(nameof(slotId));
                slots[slotId] = value ?? throw new ArgumentNullException(nameof(value));
            }
        }

        public override void FromTreeAttributes(ITreeAttribute tree)
        {
            slots = SlotsFromTreeAttributes(tree, slots);
        }

        public override void ToTreeAttributes(ITreeAttribute tree)
        {
            SlotsToTreeAttributes(slots, tree);
        }

        protected override ItemSlot NewSlot(int i)
        {
            if (i == GunSlotId) return new ItemSlotGun(this);
            if (i == KitSlotId) return new ItemSlotKit(this);
            if (i == PartMechSlotId) return new ItemSlotRestorePart(this, PartKind.Mechanism);
            if (i == PartBarrelSlotId) return new ItemSlotRestorePart(this, PartKind.Barrel);
            if (i == PartFatSlotId) return new ItemSlotRestorePart(this, PartKind.Fat);
            return new ItemSlotAttachment(this, SlotNameOf(i) ?? ArsenalAttr.Slots[0]);
        }

        /// <summary>The gun stack when slot 0 holds a valid firearm, else null.</summary>
        public ItemStack GunStack
        {
            get
            {
                ItemStack s = slots[GunSlotId].Itemstack;
                return s != null && FirearmProps.FromStack(s).Valid ? s : null;
            }
        }

        /// <summary>The rusted gun when slot 0 holds one, else null.</summary>
        public ItemStack RustedStack
        {
            get
            {
                ItemStack s = slots[GunSlotId].Itemstack;
                return RestoreRules.IsRustedGun(s) ? s : null;
            }
        }

        public override float GetSuitability(ItemSlot sourceSlot, ItemSlot targetSlot, bool isMerge)
        {
            if (!targetSlot.CanHold(sourceSlot)) return 0f;
            if (targetSlot is ItemSlotGun) return 4f;
            if (targetSlot is ItemSlotAttachment) return 3.5f;
            if (targetSlot is ItemSlotKit) return 3f;
            if (targetSlot is ItemSlotRestorePart) return 3f;
            return base.GetSuitability(sourceSlot, targetSlot, isMerge);
        }

        public override ItemSlot GetAutoPushIntoSlot(BlockFacing atBlockFace, ItemSlot fromSlot)
        {
            return null;
        }

        /// <summary>Attachment slots only mirror the gun's tree: never drop them separately (they would be duplicated).</summary>
        public override void DropAll(Vec3d pos, int maxStackSize = 0)
        {
            for (int i = FirstAttachSlotId; i < KitSlotId; i++) slots[i].Itemstack = null;
            slots[BayonetSlotId].Itemstack = null;   // v06-bayonet
            base.DropAll(pos, maxStackSize);
        }

        // ------------------------------------------------------------------ change handling

        public override void OnItemSlotModified(ItemSlot slot)
        {
            base.OnItemSlotModified(slot);
            if (busy || Api == null) return;

            int id = GetSlotId(slot);
            if (id == GunSlotId) SyncAttachmentSlotsFromGun();
            else if (IsAttachSlotId(id)) OnAttachmentSlotChanged(id);
        }

        /// <summary>Gun inserted/replaced/removed: populate or clear the attachment slots (the gun keeps its attachments).</summary>
        private void SyncAttachmentSlotsFromGun()
        {
            ItemStack gun = GunStack;
            // 0.520: the server takes an attachment that no longer fits this gun (the laser on a 1920s-30s gun) off and gives it back
            if (gun != null && Api.Side == EnumAppSide.Server) TakeOffRetired(gun);
            busy = true;
            try
            {
                for (int i = 0; i < ArsenalAttr.Slots.Length; i++)
                {
                    ItemSlot slot = slots[SlotIdOf(i)];
                    ItemStack want = gun == null ? null : AttachmentUtil.GetAttachment(gun, ArsenalAttr.Slots[i], Api.World);
                    ItemStack have = slot.Itemstack;

                    bool same = (want == null && have == null)
                        || (want != null && have != null && want.Collectible == have.Collectible && have.Collectible != null);
                    if (same) continue;

                    if (want == null)
                    {
                        slot.Itemstack = null;
                    }
                    else
                    {
                        ItemStack copy = want.Clone();
                        copy.StackSize = 1;
                        slot.Itemstack = copy;
                    }
                    MarkSlotDirty(SlotIdOf(i));
                }
            }
            finally
            {
                busy = false;
            }
        }

        /// <summary>
        /// 0.520, server: takes the attachments that no longer fit the gun off it (rules: <see cref="AttachmentMigration"/>) and gives them
        /// to the player using the bench, or drops them on the bench. True when anything was taken off (the gun slot is marked dirty).
        /// </summary>
        private bool TakeOffRetired(ItemStack gun)
        {
            List<ItemStack> back = AttachmentMigration.TakeOffRetired(gun, Api.World);
            if (back == null) return false;
            MarkSlotDirty(GunSlotId);
            foreach (ItemStack att in back) ReturnStack(att);
            Api.Logger.Notification("[ModernArsenal] Gunsmith Bench at {0}: {1} attachment(s) that no longer fit a {2} taken off and given back", BenchPos, back.Count, gun.Collectible?.Code);
            return true;
        }

        /// <summary>0.520, server, bench loaded from the save: a gun left on the bench gives back an attachment that no longer fits it.</summary>
        public bool ReturnRetiredAttachments()
        {
            if (Api == null || Api.Side != EnumAppSide.Server) return false;
            ItemStack gun = GunStack;
            if (gun == null || !AttachmentUtil.HasAnyAttachment(gun)) return false;
            if (!TakeOffRetired(gun)) return false;
            SyncAttachmentSlotsFromGun();
            return true;
        }

        /// <summary>An attachment slot was changed by a player: write it into / remove it from the gun's ma:attach tree.</summary>
        private void OnAttachmentSlotChanged(int slotId)
        {
            ItemStack gun = GunStack;
            if (gun == null) return;

            string name = SlotNameOf(slotId);
            ItemStack now = slots[slotId].Itemstack;
            ItemStack old = AttachmentUtil.GetAttachment(gun, name, Api.World);

            // already in sync (e.g. echo of a server update): nothing to do
            if (old == null && now == null) return;
            if (old != null && now != null && old.Collectible == now.Collectible) return;

            // the slot must be a legal install target (server guards against hacked clients)
            if (now != null && !InstallAllowed(gun, now, old != null))
            {
                busy = true;
                try
                {
                    slots[slotId].Itemstack = old?.Clone();
                    MarkSlotDirty(slotId);
                }
                finally { busy = false; }
                return;
            }

            bool hadGl = Launchers.LauncherUtil.HasGl(gun, Api.World);   // v06r-security (SYS-4)
            int magBefore = FirearmStats.Compute(gun, Api.World).MagSize;
            AttachmentUtil.SetAttachment(gun, name, now);
            int magAfter = FirearmStats.Compute(gun, Api.World).MagSize;
            // v06-launchers: an M203 taken off leaves its loaded round (returned below like the magazine surplus)
            string glRound = Launchers.LauncherUtil.HasGl(gun, Api.World) ? null : Launchers.GlRounds.Take(gun.Attributes);
            // v06r-security (SYS-4): an M203 taken off resets the fire mode to the gun's first one (the GL index used to wrap to it silently)
            int modeIdx = GunStackUtil.GetModeIndex(gun);
            int modeNew = Launchers.GlModes.ModeAfterGlChange(modeIdx, hadGl, Launchers.LauncherUtil.HasGl(gun, Api.World));
            if (modeNew != modeIdx) GunStackUtil.SetModeIndex(gun, modeNew);

            List<(int tier, int count)> excess = null;
            int ammo = gun.Attributes.GetInt(ArsenalAttr.Ammo, 0);
            if (magAfter < magBefore && ammo > magAfter)
            {
                // the surplus is the last rounds loaded, each with its own case wear (v0.500: the tier used to be lost here)
                List<(int tier, int count)> runs = GunStackUtil.GetLoadedRounds(gun);
                excess = LoadedRounds.TakeBack(runs, ammo - magAfter);
                gun.Attributes.SetInt(ArsenalAttr.Ammo, magAfter);
                GunStackUtil.SetLoadedRounds(gun, runs);
            }

            busy = true;
            try
            {
                slots[GunSlotId].MarkDirty();
            }
            finally { busy = false; }

            if (Api.Side == EnumAppSide.Server)
            {
                if (excess != null)
                {
                    int[] per = LoadedRounds.PerTier(excess);
                    for (int t = 0; t < per.Length; t++) if (per[t] > 0) ReturnRounds(gun, per[t], t);
                }
                if (glRound != null) ReturnItem(AmmoUtil.AmmoItem(Api.World, Launchers.LauncherIds.Caliber, glRound), 1, 0);   // v06-launchers
                PlayBenchSound("modernarsenal:sounds/block/bench-attach");
            }
        }

        private bool InstallAllowed(ItemStack gun, ItemStack att, bool replacing)
        {
            if (AttachmentUtil.CanAttach(gun, att, out string reason, Api?.World)) return true;
            return replacing && reason == ArsenalIds.LangAttachErrOccupied;
        }

        private void ReturnRounds(ItemStack gun, int count, int caseTier)
        {
            FirearmProps props = FirearmProps.FromStack(gun);
            Item ammo = AmmoUtil.AmmoItem(Api.World, props.Caliber, GunStackUtil.GetLoadedType(gun));   // the surplus keeps the type it was loaded as
            ReturnItem(ammo, count, caseTier);
        }

        /// <summary>0.520: gives one stack to the player using the bench, or drops it on the bench.</summary>
        private void ReturnStack(ItemStack stack)
        {
            if (stack == null) return;
            Vec3d at = BenchPos != null ? new Vec3d(BenchPos.X + 0.5, BenchPos.Y + 1.0, BenchPos.Z + 0.5) : Actor?.Entity?.Pos?.XYZ;
            bool given = Actor?.InventoryManager != null && Actor.InventoryManager.TryGiveItemstack(stack, true);
            if ((!given || stack.StackSize > 0) && at != null) Api.World.SpawnItemEntity(stack, at);
        }

        private void ReturnItem(Item ammo, int count, int caseTier)
        {
            if (ammo == null) return;

            Vec3d at = BenchPos != null ? new Vec3d(BenchPos.X + 0.5, BenchPos.Y + 1.0, BenchPos.Z + 0.5) : Actor?.Entity?.Pos?.XYZ;
            while (count > 0)
            {
                int n = Math.Min(count, Math.Max(1, ammo.MaxStackSize));
                count -= n;
                var stack = new ItemStack(ammo, n);
                if (caseTier > 0) stack.Attributes.SetInt(ArsenalAttr.CaseTier, Math.Min(CaseWear.MaxTier, caseTier));
                bool given = Actor?.InventoryManager != null && Actor.InventoryManager.TryGiveItemstack(stack, true);
                if ((!given || stack.StackSize > 0) && at != null) Api.World.SpawnItemEntity(stack, at);
            }
        }

        public void PlayBenchSound(string location)
        {
            if (Api == null || BenchPos == null) return;
            ModernArsenal.Shared.SoundUtil.PlayTunedAt(Api.World, new AssetLocation(location), BenchPos.X + 0.5, BenchPos.Y + 0.5, BenchPos.Z + 0.5, null, true, 16f, 1f);
        }
    }

    /// <summary>Accepts only firearms and rusted guns.</summary>
    public class ItemSlotGun : ItemSlot
    {
        public ItemSlotGun(InventoryBase inventory) : base(inventory)
        {
            MaxSlotStackSize = 1;
            BackgroundIcon = GunsmithModule.IconPrefix + "gun";
        }

        public override bool CanHold(ItemSlot sourceSlot)
        {
            if (inventory != null && inventory.PutLocked) return false;
            ItemStack s = sourceSlot?.Itemstack;
            return s != null && (FirearmProps.FromStack(s).Valid || RestoreRules.IsRustedGun(s));
        }

        public override bool CanTakeFrom(ItemSlot sourceSlot, EnumMergePriority priority = EnumMergePriority.AutoMerge)
        {
            return Empty && CanHold(sourceSlot);
        }

        public override void ActivateSlot(ItemSlot sourceSlot, ref ItemStackMoveOperation op)
        {
            if (sourceSlot?.Itemstack != null && !CanHold(sourceSlot)) BenchErrors.Show(inventory, "bench-err-gun-only");
            base.ActivateSlot(sourceSlot, ref op);
        }
    }

    /// <summary>Accepts only repair kits.</summary>
    public class ItemSlotKit : ItemSlot
    {
        public ItemSlotKit(InventoryBase inventory) : base(inventory)
        {
            MaxSlotStackSize = 1;
            BackgroundIcon = GunsmithModule.IconPrefix + "kit";
        }

        public override bool CanHold(ItemSlot sourceSlot)
        {
            if (inventory != null && inventory.PutLocked) return false;
            return sourceSlot?.Itemstack?.Collectible is MAItemGunKit;
        }

        public override bool CanTakeFrom(ItemSlot sourceSlot, EnumMergePriority priority = EnumMergePriority.AutoMerge)
        {
            return Empty && CanHold(sourceSlot);
        }

        public override void ActivateSlot(ItemSlot sourceSlot, ref ItemStackMoveOperation op)
        {
            if (sourceSlot?.Itemstack != null && !CanHold(sourceSlot)) BenchErrors.Show(inventory, "bench-err-kit-only");
            base.ActivateSlot(sourceSlot, ref op);
        }
    }

    /// <summary>Restoration input: a firing mechanism, a barrel or fat (loose filter; the exact requirement is checked when the restoration starts).</summary>
    public class ItemSlotRestorePart : ItemSlot
    {
        public readonly PartKind Kind;

        public ItemSlotRestorePart(InventoryBase inventory, PartKind kind) : base(inventory)
        {
            Kind = kind;
            MaxSlotStackSize = kind == PartKind.Fat ? 16 : 1;
        }

        public override bool CanHold(ItemSlot sourceSlot)
        {
            if (inventory != null && inventory.PutLocked) return false;
            return RestoreRules.FitsKind(sourceSlot?.Itemstack, Kind);
        }

        public override void ActivateSlot(ItemSlot sourceSlot, ref ItemStackMoveOperation op)
        {
            if (sourceSlot?.Itemstack != null && !CanHold(sourceSlot)) BenchErrors.Show(inventory, "bench-err-part-" + Kind.ToString().ToLowerInvariant());
            base.ActivateSlot(sourceSlot, ref op);
        }
    }

    /// <summary>One attachment slot; mirrors the gun's tree and only accepts compatible attachments.</summary>
    public class ItemSlotAttachment : ItemSlot
    {
        public readonly string SlotName;

        public ItemSlotAttachment(InventoryBase inventory, string slotName) : base(inventory)
        {
            SlotName = slotName;
            MaxSlotStackSize = 1;
            BackgroundIcon = GunsmithModule.IconPrefix + slotName;
        }

        private InventoryGunsmith Bench => inventory as InventoryGunsmith;

        /// <summary>True when a gun is present and it has this slot.</summary>
        public bool Supported
        {
            get
            {
                ItemStack gun = Bench?.GunStack;
                if (gun == null) return false;
                FirearmProps gp = FirearmProps.FromStack(gun);
                return gp.HasAttachmentSlot(SlotName) && !(SlotName == ArsenalAttr.SlotOptic && gp.IntegralScope);
            }
        }

        /// <summary>Greyed out/crossed when a gun is present that has no such slot.</summary>
        public override bool DrawUnavailable
        {
            get => Bench?.GunStack != null && !Supported;
            set { }
        }

        /// <summary>v060: the grid did not draw the vanilla cross for this slot, so the background icon carries it (silhouette + red cross) and the tile is darkened.
        /// Called by the dialog before each compose (it recomposes whenever the gun changes).</summary>
        public void RefreshLook()
        {
            bool off = DrawUnavailable;
            BackgroundIcon = GunsmithModule.IconPrefix + SlotName + (off ? GunsmithModule.OffSuffix : "");
            HexBackgroundColor = off ? "#8a7a68" : null;
        }

        /// <summary>Null when the stack may go into this slot, else the lang key of the reason.</summary>
        public string RejectReason(ItemStack att)
        {
            ItemStack gun = Bench?.GunStack;
            if (gun == null) return "modernarsenal:bench-err-no-gun";
            if (att == null) return "modernarsenal:attach-err-incompatible";
            if (!Supported) return ArsenalIds.LangAttachErrSlot;

            AttachmentProps ap = AttachmentProps.FromStack(att);
            if (!ap.Valid) return ArsenalIds.LangAttachErrIncompatible;
            if (ap.Slot != SlotName) return ArsenalIds.LangAttachErrSlot;

            if (AttachmentUtil.CanAttach(gun, att, out string reason, inventory?.Api?.World)) return null;
            // swapping an installed attachment for another compatible one is fine
            if (reason == ArsenalIds.LangAttachErrOccupied && !Empty) return null;
            return reason;
        }

        public override bool CanHold(ItemSlot sourceSlot)
        {
            if (inventory != null && inventory.PutLocked) return false;
            ItemStack s = sourceSlot?.Itemstack;
            return s != null && RejectReason(s) == null;
        }

        public override bool CanTakeFrom(ItemSlot sourceSlot, EnumMergePriority priority = EnumMergePriority.AutoMerge)
        {
            return Empty && CanHold(sourceSlot);
        }

        public override void ActivateSlot(ItemSlot sourceSlot, ref ItemStackMoveOperation op)
        {
            ItemStack s = sourceSlot?.Itemstack;
            if (s != null)
            {
                string reason = RejectReason(s);
                if (reason != null) BenchErrors.Show(inventory, reason);
            }
            base.ActivateSlot(sourceSlot, ref op);
        }
    }

    internal static class BenchErrors
    {
        /// <summary>Client only: shows the standard in-game error text. The server just rejects.</summary>
        public static void Show(InventoryBase inv, string langKey)
        {
            if (inv?.Api is ICoreClientAPI capi)
            {
                string key = langKey.StartsWith("modernarsenal:") ? langKey : "modernarsenal:" + langKey;
                capi.TriggerIngameError(inv, "bench-reject", Lang.Get(key));
            }
        }
    }
}
