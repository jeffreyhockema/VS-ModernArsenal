using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using Newtonsoft.Json.Linq;
using Vintagestory.API.Common;
using Vintagestory.API.Datastructures;
using ModernArsenal.Shared;
using Xunit;

namespace ModernArsenal.Tests
{
    /// <summary>
    /// v052-nolaser: the laser attachment was removed from the mod. Old saves keep guns with a laser in their ma:attach tree; VS 1.22.7 resolves
    /// the removed item id to a "missing" placeholder item (IsMissing, no attributes). Every reader ignores such an entry and the server strips
    /// it (AttachmentMigration).
    /// </summary>
    public class NoLaserTests
    {
        private static readonly IWorldAccessor NoWorld = NullProxy.Create<IWorldAccessor>();

        private static ItemStack Rifle() => Make.Gun("nl-rifle", "{\"category\":\"rifle\",\"damage\":10,\"hipSpread\":4,\"magSize\":30,\"attachmentSlots\":[\"optic\",\"muzzle\",\"magazine\",\"underbarrel\"]}");
        private static ItemStack Foregrip() => Make.Attachment("foregrip", "{\"slot\":\"underbarrel\",\"compatible\":[\"rifle\"],\"recoilMult\":0.75,\"hipSpreadMult\":0.9}");
        private static ItemStack Acog() => Make.Attachment("acog", "{\"slot\":\"optic\",\"compatible\":[\"rifle\"],\"adsZoom\":4}");

        /// <summary>What VS puts in place of a removed item: ServerSystemItemIdRemapper.RemapItems -> FillMissingItem (IsMissing, the old code, no attributes).</summary>
        private static Item MissingLaser(int id = 4242) => new Item { ItemId = id, Code = new AssetLocation("modernarsenal", "attachment-laser"), IsMissing = true };

        /// <summary>The laser item as it was (attributes.attachment, laser: true) for building an old-save gun.</summary>
        private static ItemStack OldLaser() => Make.Attachment("laser", "{\"slot\":\"underbarrel\",\"compatible\":[\"pistol\",\"smg\",\"rifle\",\"battle\",\"shotgun\"],\"hipSpreadMult\":0.6,\"laser\":true}");

        private static ItemStack WithStaleLaser(ItemStack gun, Item placeholder = null)
        {
            gun.Attributes.GetOrAddTreeAttribute(ArsenalAttr.Attach).SetItemstack(ArsenalAttr.SlotUnderbarrel, new ItemStack(placeholder ?? MissingLaser()));
            return gun;
        }

        [Fact]
        public void AMissingPlaceholderIsStaleAndReadsAsAnEmptySlot()
        {
            ItemStack gun = WithStaleLaser(Rifle());
            Assert.True(AttachmentMigration.IsStale(new ItemStack(MissingLaser()), NoWorld));
            Assert.Null(AttachmentUtil.GetAttachment(gun, ArsenalAttr.SlotUnderbarrel, NoWorld));
            // the stats ignore it: no laser spread bonus, nothing thrown
            FirearmStats bare = FirearmStats.Compute(Rifle(), NoWorld), withStale = FirearmStats.Compute(gun, NoWorld);
            Assert.Equal(bare.HipSpread, withStale.HipSpread, 4);
            Assert.Equal(bare.MagSize, withStale.MagSize);
        }

        [Fact]
        public void StripRemovesOnlyTheStaleEntryAndKeepsTheRest()
        {
            ItemStack gun = Rifle();
            AttachmentUtil.SetAttachment(gun, ArsenalAttr.SlotOptic, Acog());
            WithStaleLaser(gun);
            List<string> removed = AttachmentMigration.Strip(gun, NoWorld);
            Assert.Equal(new[] { "underbarrel=attachment-laser" }, removed);
            Assert.Equal("laser", AttachmentMigration.ShortName(removed[0]));
            ITreeAttribute tree = gun.Attributes.GetTreeAttribute(ArsenalAttr.Attach);
            Assert.False(tree.HasAttribute(ArsenalAttr.SlotUnderbarrel));
            Assert.NotNull(AttachmentUtil.GetAttachment(gun, ArsenalAttr.SlotOptic, NoWorld));
            Assert.Null(AttachmentMigration.Strip(gun, NoWorld));   // once only
        }

        [Fact]
        public void AGunWithOnlyTheLaserEndsAttributeIdenticalToAPlainGun()
        {
            ItemStack gun = WithStaleLaser(Rifle());
            Assert.True(AttachmentUtil.HasAnyAttachment(gun));
            Assert.NotNull(AttachmentMigration.Strip(gun, NoWorld));
            Assert.False(AttachmentUtil.HasAnyAttachment(gun));
            Assert.False(gun.Attributes.HasAttribute(ArsenalAttr.Attach));   // stacks still merge / compare equal with a plain gun
            Assert.Equal("", AttachmentUtil.CacheKey(gun));
        }

        [Fact]
        public void AFreshGunAndValidAttachmentsAreNeverTouched()
        {
            ItemStack plain = Rifle();
            Assert.Null(AttachmentMigration.Strip(plain, NoWorld));
            Assert.Null(AttachmentMigration.Strip(null, NoWorld));
            ItemStack gun = Rifle();
            AttachmentUtil.SetAttachment(gun, ArsenalAttr.SlotUnderbarrel, Foregrip());
            AttachmentUtil.SetAttachment(gun, ArsenalAttr.SlotOptic, Acog());
            Assert.Null(AttachmentMigration.Strip(gun, NoWorld));
            Assert.Equal("acog|||foregrip", AttachmentUtil.CacheKey(gun));
        }

        [Fact]
        public void AFreeSlotBehindAStaleEntryTakesAForegrip()
        {
            ItemStack gun = WithStaleLaser(Rifle());
            Assert.True(AttachmentUtil.CanAttach(gun, Foregrip(), out string reason, NoWorld), reason);
            AttachmentUtil.SetAttachment(gun, ArsenalAttr.SlotUnderbarrel, Foregrip());
            Assert.Equal("foregrip", AttachmentUtil.GetAttachment(gun, ArsenalAttr.SlotUnderbarrel, NoWorld).Collectible.Code.Path.Substring("attachment-".Length));
            // a real attachment still occupies its slot
            Assert.False(AttachmentUtil.CanAttach(gun, Foregrip(), out reason, NoWorld));
            Assert.Equal(ArsenalIds.LangAttachErrOccupied, reason);
        }

        [Fact]
        public void UnresolvableIdsAreStaleOnlyWithAWorld()
        {
            // an id no item resolves to: judged stale with a world (the server), kept without one (no data is dropped on a guess)
            var unresolved = new ItemStack(9999, EnumItemClass.Item, 1, new TreeAttribute(), NoWorld);   // NoWorld resolves nothing
            Assert.Null(unresolved.Collectible);
            Assert.False(AttachmentMigration.IsStale(unresolved, null));
            Assert.True(AttachmentMigration.IsStale(unresolved.Clone(), NoWorld));

            ItemStack gun = Rifle();
            gun.Attributes.GetOrAddTreeAttribute(ArsenalAttr.Attach).SetItemstack(ArsenalAttr.SlotUnderbarrel, unresolved);
            Assert.Null(AttachmentMigration.Strip(gun, null));
            Assert.Equal(new[] { "underbarrel=#9999" }, AttachmentMigration.Strip(gun, NoWorld));
            Assert.False(AttachmentUtil.HasAnyAttachment(gun));
        }

        [Fact]
        public void NonAttachmentsAndDamagedEntriesAreStale()
        {
            ItemStack gun = Rifle();
            ITreeAttribute tree = gun.Attributes.GetOrAddTreeAttribute(ArsenalAttr.Attach);
            tree.SetItemstack(ArsenalAttr.SlotMuzzle, new ItemStack(Make.ItemOf("gunpart-lens", "{}")));   // an item that is not an attachment
            tree.SetString(ArsenalAttr.SlotMagazine, "garbage");                                          // not an item stack at all
            Assert.Null(AttachmentUtil.GetAttachment(gun, ArsenalAttr.SlotMuzzle, NoWorld));
            Assert.Null(AttachmentUtil.GetAttachment(gun, ArsenalAttr.SlotMagazine, NoWorld));   // no InvalidCastException
            List<string> removed = AttachmentMigration.Strip(gun, NoWorld);
            Assert.Equal(2, removed.Count);
            Assert.Contains("muzzle=gunpart-lens", removed);
            Assert.Contains("magazine=?", removed);
            Assert.False(AttachmentUtil.HasAnyAttachment(gun));
        }

        [Fact]
        public void AnOldSaveGunReadBackFromBytesResolvesToThePlaceholderAndIsStripped()
        {
            // a pre.3 gun: the laser item (id 4242) installed, written to bytes the way the save stores it
            ItemStack old = Rifle();
            ItemStack laser = OldLaser();
            laser.Item.ItemId = 4242;
            laser = new ItemStack(laser.Item);   // the stack takes the item's id
            AttachmentUtil.SetAttachment(old, ArsenalAttr.SlotUnderbarrel, laser);
            AttachmentUtil.SetAttachment(old, ArsenalAttr.SlotOptic, Acog());
            byte[] bytes = old.ToBytes();

            // the save loads into a world without the laser: the id resolves to VS's missing placeholder; the acog id to the acog
            Item acogItem = AttachmentUtil.GetAttachment(old, ArsenalAttr.SlotOptic, NoWorld).Item;
            IWorldAccessor world = ItemWorld.Create(new Dictionary<int, Item> { [4242] = MissingLaser(4242), [acogItem.ItemId] = acogItem });
            var loaded = new ItemStack(bytes);
            ITreeAttribute tree = loaded.Attributes.GetTreeAttribute(ArsenalAttr.Attach);
            Assert.Null(tree.GetItemstack(ArsenalAttr.SlotUnderbarrel).Collectible);   // nested stacks load unresolved

            Assert.Null(AttachmentUtil.GetAttachment(loaded, ArsenalAttr.SlotUnderbarrel, world));
            Assert.NotNull(AttachmentUtil.GetAttachment(loaded, ArsenalAttr.SlotOptic, world));
            Assert.Equal(new[] { "underbarrel=attachment-laser" }, AttachmentMigration.Strip(loaded, world));
            Assert.Equal("acog|||", AttachmentUtil.CacheKey(loaded));   // four-slot key, the underbarrel segment empty
        }

        // ------------------------------------------------------------------ data: the laser is gone

        [Fact]
        public void NoLaserItemRecipeOrFieldIsLeftInTheAssets()
        {
            string a = BTest.AssetDir();
            Assert.False(File.Exists(Path.Combine(a, "itemtypes", "attachment", "laser.json")));
            Assert.False(File.Exists(Path.Combine(a, "recipes", "grid", "attachment-laser.json")));
            Assert.False(File.Exists(Path.Combine(a, "shapes", "item", "attachment", "laser.json")));
            foreach (string f in Directory.GetFiles(Path.Combine(a, "itemtypes", "attachment"), "*.json"))
            {
                JObject att = (JObject)JObject.Parse(File.ReadAllText(f))["attributes"]?["attachment"];
                Assert.NotNull(att);
                Assert.Null(att["laser"]);
            }
            JObject en = JObject.Parse(File.ReadAllText(Path.Combine(a, "lang", "en.json")));
            Assert.Null(en["item-attachment-laser"]);
            Assert.NotNull(en["attachment-removed-stale"]);
            foreach (var p in en.Properties()) Assert.DoesNotContain("attachment-laser", (string)p.Value);
        }

        [Fact]
        public void PistolsHaveNoUnderbarrelSlotAndTheOtherGunsKeepIt()
        {
            string dir = Path.Combine(BTest.AssetDir(), "itemtypes", "gun");
            foreach (string id in new[] { "m1911", "m9", "deagle", "sw27" })
            {
                var slots = ((JArray)JObject.Parse(File.ReadAllText(Path.Combine(dir, id + ".json")))["attributes"]["firearm"]["attachmentSlots"]).Select(t => (string)t);
                Assert.DoesNotContain("underbarrel", slots);
            }
            foreach (string id in new[] { "m4a1", "ak47", "mp5", "r870", "m249" })   // the foregrip and the M203 still use it
            {
                var slots = ((JArray)JObject.Parse(File.ReadAllText(Path.Combine(dir, id + ".json")))["attributes"]["firearm"]["attachmentSlots"]).Select(t => (string)t);
                Assert.Contains("underbarrel", slots);
            }
        }
    }

    /// <summary>IWorldAccessor stand-in whose GetItem(int) answers from a table (everything else: default values).</summary>
    public class ItemWorld : DispatchProxy
    {
        private Dictionary<int, Item> items;

        protected override object Invoke(MethodInfo targetMethod, object[] args)
        {
            if (targetMethod.Name == "GetItem" && args.Length == 1 && args[0] is int id) return items.TryGetValue(id, out Item it) ? it : null;
            Type r = targetMethod.ReturnType;
            return r.IsValueType && r != typeof(void) ? Activator.CreateInstance(r) : null;
        }

        public static IWorldAccessor Create(Dictionary<int, Item> items)
        {
            IWorldAccessor w = DispatchProxy.Create<IWorldAccessor, ItemWorld>();
            ((ItemWorld)(object)w).items = items;
            return w;
        }
    }
}
