using System;
using System.Collections.Generic;
using System.Text;
using Vintagestory.API.Common;
using Vintagestory.API.Config;
using Vintagestory.API.Datastructures;
using Vintagestory.GameContent;

namespace ModernArsenal.Holster
{
    /// <summary>
    /// v06-holster. Collectible behavior "MAGunBag" of the Leather Rifle Sling and the Leather Holster: a vanilla held bag (it goes into
    /// one of the 4 bag slots, vanilla stores the contents in the bag stack, saves them with the player and drops the bag with its
    /// contents on death) whose slots have rules: slot 0 holds exactly one gun of the bag's kind (sling: every firearm that is not a
    /// pistol, holster: pistols), the other slots are a pouch for ammunition (and grenades, sling only).
    ///
    /// Why a subclass that re-implements <see cref="IHeldBag"/>: vanilla <c>BagInventory</c> asks the bag for its slots through
    /// <c>GetCollectibleInterface&lt;IHeldBag&gt;().GetOrCreateSlots</c>, which is not virtual in CollectibleBehaviorHeldBag. Re-declaring the
    /// interface makes the interface call land in <see cref="GetOrCreateSlots"/> below, so every backpack slot of this bag is a
    /// <see cref="ItemSlotGunBag"/> (on both sides: the client predicts with the same rules, the server enforces them).
    /// </summary>
    public class MABehaviorGunBag : CollectibleBehaviorHeldBag, IHeldBag
    {
        public const string Code = "MAGunBag";
        public const string GunSlotColor = "#3a2a1a";

        private bool read;
        private GunBagKind kind = GunBagKind.Sling;
        private bool pouchGrenades;

        public MABehaviorGunBag(CollectibleObject collObj) : base(collObj) { }

        /// <summary>attributes.maGunBag.kind: "sling" (long guns) or "holster" (pistols).</summary>
        public GunBagKind Kind { get { Read(); return kind; } }
        /// <summary>attributes.maGunBag.pouch contains "grenade": the pouch slots also take grenades.</summary>
        public bool PouchTakesGrenades { get { Read(); return pouchGrenades; } }

        // read lazily: the item attributes are complete by the first use, whatever the loading order of behaviors
        private void Read()
        {
            if (read) return;
            JsonObject a = collObj?.Attributes?["maGunBag"];
            if (a == null || !a.Exists) return;
            kind = a["kind"].AsString("sling") == "holster" ? GunBagKind.Holster : GunBagKind.Sling;
            string[] pouch = a["pouch"].AsArray<string>(null);
            pouchGrenades = pouch != null && Array.IndexOf(pouch, "grenade") >= 0;
            read = true;
        }

        /// <summary>The gun bag behavior of a stack, or null.</summary>
        public static MABehaviorGunBag Of(ItemStack stack) => stack?.Collectible?.GetCollectibleBehavior<MABehaviorGunBag>(true);

        public new List<ItemSlotBagContent> GetOrCreateSlots(ItemStack bagstack, InventoryBase parentinv, int bagIndex, IWorldAccessor world)
        {
            var list = new List<ItemSlotBagContent>();
            string bg = GetSlotBgColor(bagstack);
            int quantity = GetQuantitySlots(bagstack);
            ITreeAttribute bp = bagstack.Attributes.GetTreeAttribute("backpack");
            if (bp == null)
            {
                bp = new TreeAttribute();
                var slotsTree = new TreeAttribute();
                for (int i = 0; i < quantity; i++)
                {
                    list.Add(NewSlot(parentinv, bagIndex, i, bg));
                    slotsTree["slot-" + i] = new ItemstackAttribute(null);
                }
                bp["slots"] = slotsTree;
                bagstack.Attributes["backpack"] = bp;
                return list;
            }
            ITreeAttribute slots = bp.GetTreeAttribute("slots");
            if (slots == null) { slots = new TreeAttribute(); bp["slots"] = slots; }
            foreach (KeyValuePair<string, IAttribute> kv in slots)
            {
                int idx = SlotIndexOf(kv.Key);
                if (idx < 0 || idx >= 64) continue;   // a broken key never takes the bag down
                ItemSlotGunBag slot = NewSlot(parentinv, bagIndex, idx, bg);
                if (kv.Value?.GetValue() is ItemStack st)
                {
                    slot.Itemstack = st;
                    st.ResolveBlockOrItem(world);
                }
                while (list.Count <= idx) list.Add(null);
                list[idx] = slot;
            }
            // vanilla tolerates holes (null entries are skipped by nobody, so never leave one): fill them with empty slots
            for (int i = 0; i < list.Count; i++)
            {
                if (list[i] != null) continue;
                list[i] = NewSlot(parentinv, bagIndex, i, bg);
                slots["slot-" + i] = new ItemstackAttribute(null);
            }
            return list;
        }

        private static int SlotIndexOf(string key)
        {
            int dash = key?.IndexOf('-') ?? -1;
            return dash >= 0 && int.TryParse(key.Substring(dash + 1), out int i) ? i : -1;
        }

        private ItemSlotGunBag NewSlot(InventoryBase inv, int bagIndex, int index, string bg)
        {
            bool gun = index == 0;
            return new ItemSlotGunBag(inv, bagIndex, index, this, gun)
            {
                HexBackgroundColor = gun ? GunSlotColor : bg,
            };
        }

        /// <summary>True when <paramref name="stack"/> may go into a slot of this bag (<paramref name="gunSlot"/>: slot 0).</summary>
        public bool Accepts(ItemStack stack, bool gunSlot) => GunBagRules.Accepts(Kind, PouchTakesGrenades, gunSlot, GunBagRules.Classify(stack));

        public override void GetHeldItemInfo(ItemSlot inSlot, StringBuilder dsc, IWorldAccessor world, bool withDebugInfo)
        {
            base.GetHeldItemInfo(inSlot, dsc, world, withDebugInfo);
            ItemStack bag = inSlot?.Itemstack;
            if (bag == null) return;
            int pouch = Math.Max(0, GetQuantitySlots(bag) - 1);
            dsc.AppendLine(Lang.Get(Kind == GunBagKind.Holster ? "modernarsenal:holster-tt-holster" : "modernarsenal:holster-tt-sling", pouch));
            ItemStack gun = GunBagRules.GunIn(bag, world);
            dsc.AppendLine(gun != null ? Lang.Get("modernarsenal:holster-tt-carrying", gun.GetName()) : Lang.Get("modernarsenal:holster-tt-empty"));
            if (world?.Side == EnumAppSide.Client) dsc.AppendLine(Lang.Get("modernarsenal:holster-tt-key", HolsterClient.KeyName(world.Api)));
        }
    }

    public enum GunBagKind { Sling, Holster }

    /// <summary>What an item is for the gun bag rules.</summary>
    public enum GearItemClass { Other, LongGun, Pistol, Ammo, Grenade }

    /// <summary>Pure slot rules (unit tested) and stack helpers of the gun bags.</summary>
    public static class GunBagRules
    {
        /// <summary>The gun slot takes the bag's gun kind only; the pouch takes ammo (and grenades when allowed).</summary>
        public static bool Accepts(GunBagKind kind, bool pouchGrenades, bool gunSlot, GearItemClass c)
        {
            if (gunSlot) return kind == GunBagKind.Sling ? c == GearItemClass.LongGun : c == GearItemClass.Pistol;
            return c == GearItemClass.Ammo || (pouchGrenades && c == GearItemClass.Grenade);
        }

        /// <summary>
        /// Classifies by the item's attributes, not its class, so future launchers / ammo of other streams are covered: <c>firearm</c>
        /// (category "pistol" or <c>fitsHolster</c> = pistol, anything else = long gun), <c>ammo</c>, <c>grenade</c>.
        /// </summary>
        public static GearItemClass Classify(ItemStack stack)
        {
            JsonObject a = stack?.Collectible?.Attributes;
            if (a == null) return GearItemClass.Other;
            JsonObject fa = a["firearm"];
            if (fa.Exists) return HolsterRules.KindOf(fa["category"].AsString("rifle"), fa["fitsHolster"].AsBool(false)) == HeldKind.Pistol ? GearItemClass.Pistol : GearItemClass.LongGun;
            if (a["ammo"].Exists) return GearItemClass.Ammo;
            if (a["grenade"].Exists) return GearItemClass.Grenade;
            return GearItemClass.Other;
        }

        public static HeldKind HeldKindOf(ItemStack stack)
        {
            if (stack == null) return HeldKind.Empty;
            switch (Classify(stack))
            {
                case GearItemClass.LongGun: return HeldKind.LongGun;
                case GearItemClass.Pistol: return HeldKind.Pistol;
                default: return HeldKind.Other;
            }
        }

        /// <summary>The gun stored in slot 0 of a gun bag stack (read straight from the bag's attributes, so it also works for other players' bags on a client), or null.</summary>
        public static ItemStack GunIn(ItemStack bag, IWorldAccessor world)
        {
            ITreeAttribute slots = bag?.Attributes?.GetTreeAttribute("backpack")?.GetTreeAttribute("slots");
            if (slots?["slot-0"] is not ItemstackAttribute ia || ia.value == null) return null;
            ItemStack gun = ia.value;
            if (gun.Collectible == null && world != null) gun.ResolveBlockOrItem(world);
            return gun.Collectible == null ? null : gun;
        }
    }

    /// <summary>A slot of a gun bag (see <see cref="MABehaviorGunBag"/>): role-checked on both sides; the gun slot holds one item.</summary>
    public class ItemSlotGunBag : ItemSlotBagContent
    {
        public readonly MABehaviorGunBag Bag;
        public readonly bool IsGunSlot;

        public ItemSlotGunBag(InventoryBase inventory, int bagIndex, int slotIndex, MABehaviorGunBag bag, bool gunSlot)
            : base(inventory, bagIndex, slotIndex, (EnumItemStorageFlags)0x7FFFFFFF)   // the role check below decides, not the storage flags
        {
            Bag = bag;
            IsGunSlot = gunSlot;
        }

        public override int MaxSlotStackSize => IsGunSlot ? 1 : base.MaxSlotStackSize;

        public override bool CanHold(ItemSlot sourceSlot)
        {
            if (sourceSlot?.Itemstack == null || !Bag.Accepts(sourceSlot.Itemstack, IsGunSlot)) return false;
            return base.CanHold(sourceSlot);
        }

        public override bool CanTakeFrom(ItemSlot sourceSlot, EnumMergePriority priority = EnumMergePriority.AutoMerge)
        {
            if (sourceSlot?.Itemstack == null || !Bag.Accepts(sourceSlot.Itemstack, IsGunSlot)) return false;
            return base.CanTakeFrom(sourceSlot, priority);
        }

        public override void OnItemSlotModified(ItemStack sinkStack)
        {
            base.OnItemSlotModified(sinkStack);
            // other players only learn about bag contents from a player data broadcast: a gun put on / taken off the sling by hand must
            // show up on the body for everyone (throttled by the server)
            if (IsGunSlot && inventory?.Api?.Side == EnumAppSide.Server && inventory is InventoryBasePlayer ip)
                HolsterServer.Instance?.QueueBroadcast(ip.Player as Vintagestory.API.Server.IServerPlayer);
        }
    }
}
