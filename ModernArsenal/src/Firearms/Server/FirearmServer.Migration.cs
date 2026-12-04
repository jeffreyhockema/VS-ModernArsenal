using System;
using Vintagestory.API.Common;
using Vintagestory.API.Config;
using Vintagestory.API.Server;
using ModernArsenal.Shared;

namespace ModernArsenal.Firearms.Server
{
    /// <summary>
    /// 0.520 (v052-303): stale rounds of a gun whose caliber changed (the Lewis gun, .30-06 -> .303 British) come out of the gun as rounds
    /// of their own caliber the moment the player holds it (tick) and before any shot or action (rules: <see cref="CaliberMigration"/>).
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
        /// v052-nolaser: a gun that still carries an attachment removed from the mod (the laser sight) loses that entry the moment the
        /// player holds it and before any shot or action (rules: <see cref="AttachmentMigration"/>). Nothing is given back. True when
        /// something was removed (the slot is then marked dirty).
        /// </summary>
        private bool MigrateAttachments(IServerPlayer player, ItemSlot slot)
        {
            try
            {
                ItemStack stack = slot?.Itemstack;
                if (stack == null || !AttachmentUtil.HasAnyAttachment(stack)) return false;
                var removed = AttachmentMigration.Strip(stack, sapi.World);
                if (removed == null) return false;
                slot.MarkDirty();
                string lang = player.LanguageCode ?? Lang.CurrentLocale;
                string gun = Lang.GetL(lang, stack.Collectible.Code.Domain + ":item-" + stack.Collectible.Code.Path);
                foreach (string r in removed)
                {
                    try { player.SendMessage(GlobalConstants.GeneralChatGroup, Lang.GetL(lang, ArsenalIds.ModId + ":attachment-removed-stale", gun, AttachmentMigration.ShortName(r)), EnumChatType.Notification); }
                    catch (Exception) { }
                }
                sapi.Logger.Notification("[ModernArsenal] {0}: removed attachment(s) {1} taken off a {2} (no longer in the mod)",
                    player.PlayerName, string.Join(", ", removed), stack.Collectible.Code);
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
