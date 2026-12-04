using System;
using System.Collections.Generic;
using Vintagestory.API.Common;
using Vintagestory.API.Config;
using Vintagestory.API.Server;
using ModernArsenal.Shared;

namespace ModernArsenal.Firearms.Server
{
    /// <summary>
    /// 0.520 (v052-303): stale rounds of a gun whose caliber changed (the Lewis gun, .30-06 -> .303 British) come out of the gun as rounds
    /// of their own caliber the moment the player holds it (tick) and before any shot or action (rules: <see cref="CaliberMigration"/>).
    /// 0.520: an attachment that no longer fits the gun comes off the same way (<see cref="MigrateAttachments"/>).
    /// </summary>
    public partial class FirearmServer
    {
        /// <summary>True when stale rounds were taken out (the stack is then empty and marked dirty).</summary>
        private bool MigrateCaliber(IServerPlayer player, ItemSlot slot)
        {
            try
            {
                ItemStack stack = slot?.Itemstack;
                if (stack == null || !CaliberMigration.HasStaleRounds(stack)) return false;
                FirearmProps props = FirearmProps.FromStack(stack);
                var r = CaliberMigration.Unload(player.Entity, stack, IsCreative(player));
                if (r == null) return false;
                slot.MarkDirty();
                string lang = player.LanguageCode ?? Lang.CurrentLocale;
                string gun = Lang.GetL(lang, stack.Collectible.Code.Domain + ":item-" + stack.Collectible.Code.Path);
                string now = Lang.GetL(lang, ArsenalIds.ModId + ":item-ammo-" + props.Caliber);
                string old = Lang.GetL(lang, ArsenalIds.ModId + ":item-ammo-" + r.Value.caliber);
                try { player.SendMessage(GlobalConstants.GeneralChatGroup, Lang.GetL(lang, ArsenalIds.ModId + ":caliber-migrated", gun, now, r.Value.count, old), EnumChatType.Notification); }
                catch (Exception) { }
                sapi.Logger.Notification("[ModernArsenal] {0}: {1} now fires {2}; {3} round(s) of {4} taken out and given back{5}",
                    player.PlayerName, props.GunId, props.Caliber, r.Value.count, r.Value.caliber, IsCreative(player) ? " (creative: not given)" : "");
                return true;
            }
            catch (Exception e)
            {
                SafeRun.Warn(sapi.Logger, "server.migrate", "Caliber migration failed for " + player?.PlayerName, e);
                return false;
            }
        }

        /// <summary>
        /// 0.520: an attachment that no longer fits the held gun (the laser on the Thompson, Winchester Model 21 or S&amp;W Model 27; rules:
        /// <see cref="AttachmentMigration"/>) comes off the moment the player holds the gun and before any shot or action, and goes back
        /// into the player's inventory (dropped at their feet when it is full). True when something was taken off (the slot is marked dirty).
        /// </summary>
        private bool MigrateAttachments(IServerPlayer player, ItemSlot slot)
        {
            try
            {
                ItemStack stack = slot?.Itemstack;
                if (stack == null || !AttachmentUtil.HasAnyAttachment(stack)) return false;
                List<ItemStack> back = AttachmentMigration.TakeOffRetired(stack, sapi.World);
                if (back == null) return false;
                slot.MarkDirty();
                string lang = player.LanguageCode ?? Lang.CurrentLocale;
                string gun = Lang.GetL(lang, stack.Collectible.Code.Domain + ":item-" + stack.Collectible.Code.Path);
                foreach (ItemStack att in back)
                {
                    string attName = Lang.GetL(lang, att.Collectible.Code.Domain + ":item-" + att.Collectible.Code.Path);
                    EntityAgent agent = player.Entity;
                    if (!agent.TryGiveItemStack(att) || att.StackSize > 0)
                    {
                        if (att.StackSize > 0) sapi.World.SpawnItemEntity(att, agent.Pos.XYZ.Add(0, 0.5, 0));
                    }
                    try { player.SendMessage(GlobalConstants.GeneralChatGroup, Lang.GetL(lang, ArsenalIds.ModId + ":attachment-retired", gun, attName), EnumChatType.Notification); }
                    catch (Exception) { }
                    sapi.Logger.Notification("[ModernArsenal] {0}: {1} no longer fits a {2}; taken off and given back", player.PlayerName, att.Collectible.Code, stack.Collectible.Code);
                }
                return true;
            }
            catch (Exception e)
            {
                SafeRun.Warn(sapi.Logger, "server.migrate-att", "Attachment migration failed for " + player?.PlayerName, e);
                return false;
            }
        }
    }
}
