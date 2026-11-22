using System;
using Vintagestory.API.Common;
using Vintagestory.API.Server;
using ModernArsenal.Debug;
using ModernArsenal.Shared;

namespace ModernArsenal.Holster
{
    /// <summary>
    /// DEV ONLY (registered only when MA_AUTOSHOT is set, like the AutoShot harness): staging for the holster screenshots.
    /// <c>/maholster equip</c> puts a sling into bag slot 0 and a holster into bag slot 1; <c>/maholster sling|holster &lt;gun&gt; [att,att] [camo]</c>
    /// puts a loaded gun on it; <c>/maholster press</c> runs the holster key for the caller (as if the key had been pressed).
    /// </summary>
    internal static class HolsterDevCommand
    {
        public static void Register(ICoreServerAPI sapi)
        {
            if (string.IsNullOrEmpty(Environment.GetEnvironmentVariable("MA_AUTOSHOT"))) return;
            sapi.ChatCommands.Create("maholster")
                .WithDescription("Modern Arsenal holster staging (dev harness only)")
                .RequiresPrivilege(Privilege.gamemode)
                .RequiresPlayer()
                .WithArgs(sapi.ChatCommands.Parsers.OptionalAll("args"))
                .HandleWith(args =>
                {
                    try { return Handle(sapi, args.Caller.Player as IServerPlayer, (args[0] as string ?? "").Trim()); }
                    catch (Exception e) { return TextCommandResult.Error(e.Message); }
                });
        }

        private static TextCommandResult Handle(ICoreServerAPI sapi, IServerPlayer plr, string line)
        {
            string[] w = line.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
            if (plr == null || w.Length == 0) return TextCommandResult.Error("usage: /maholster equip|sling|holster|press|clear");
            IInventory bags = plr.InventoryManager.GetOwnInventory("backpack");
            switch (w[0])
            {
                case "equip":
                    Put(sapi, bags, 0, "gunsling");
                    Put(sapi, bags, 1, "gunholster");
                    return TextCommandResult.Success("equipped");
                case "clear":
                    for (int i = 0; i < 4 && i < bags.Count; i++) { bags[i].Itemstack = null; bags[i].MarkDirty(); }
                    return TextCommandResult.Success("cleared");
                case "sling":
                case "holster":
                {
                    HolsterServer.FindGear(plr, out ItemSlotGunBag sling, out ItemSlotGunBag holster);
                    ItemSlotGunBag slot = w[0] == "sling" ? sling : holster;
                    if (slot == null) return TextCommandResult.Error("no " + w[0] + " worn");
                    ItemStack gun = w.Length > 1 && w[1] != "-" ? MakeGun(sapi, w[1], w.Length > 2 ? w[2] : "-", w.Length > 3 ? w[3] : "-") : null;
                    if (gun != null && !slot.Bag.Accepts(gun, true)) return TextCommandResult.Error(w[1] + " does not fit the " + w[0]);
                    slot.Itemstack = gun;
                    slot.MarkDirty();
                    HolsterServer.Instance?.QueueBroadcast(plr);
                    return TextCommandResult.Success(w[0] + ": " + (gun?.Collectible.Code.ToShortString() ?? "empty"));
                }
                case "press":
                    HolsterServer.Instance?.DevPress(plr);
                    return TextCommandResult.Success("pressed");
            }
            return TextCommandResult.Error("unknown: " + w[0]);
        }

        private static void Put(ICoreServerAPI sapi, IInventory bags, int i, string code)
        {
            Item it = sapi.World.GetItem(new AssetLocation(ArsenalIds.ModId, code));
            if (it == null || bags == null || i >= bags.Count) return;
            bags[i].Itemstack = new ItemStack(it);
            bags[i].MarkDirty();   // InventoryPlayerBackpacks reloads the bag contents and broadcasts the player data
        }

        private static ItemStack MakeGun(ICoreServerAPI sapi, string id, string atts, string camo)
        {
            Item gun = sapi.World.GetItem(new AssetLocation(ArsenalIds.ModId, ArsenalIds.GunCodePrefix + id));
            if (gun == null) return null;
            ItemStack st = TestKit.LoadedGun(gun);
            if (atts != "-")
                foreach (string a in atts.Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries))
                {
                    Item att = sapi.World.GetItem(new AssetLocation(ArsenalIds.ModId, ArsenalIds.AttachmentCodePrefix + a));
                    AttachmentProps ap = AttachmentProps.FromCollectible(att);
                    if (att != null && ap.Valid) AttachmentUtil.SetAttachment(st, ap.Slot, new ItemStack(att));
                }
            if (camo != "-") st.Attributes.SetString(ArsenalAttr.Camo, camo);
            return st;
        }
    }
}
