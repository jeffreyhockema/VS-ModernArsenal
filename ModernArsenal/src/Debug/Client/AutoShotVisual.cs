using ModernArsenal.Launchers;
using ModernArsenal.Shared;
using Vintagestory.API.Common;
using Vintagestory.API.Server;

namespace ModernArsenal.Debug.Client
{
    /// <summary>
    /// DEV ONLY (AutoShot harness, v06-visual): <c>/mashot gl on|off [load] [type]</c> puts the held gun (an M4A1 with an M203) into the GL fire mode
    /// and optionally loads the launcher with a round (type fmj = M406 HE, buck4 = M576 buckshot), as if B and R had been pressed.
    /// </summary>
    internal static class AutoShotVisual
    {
        public static TextCommandResult Handle(ICoreServerAPI sapi, IServerPlayer plr, string[] w)
        {
            ItemSlot slot = plr.InventoryManager.ActiveHotbarSlot;
            ItemStack st = slot?.Itemstack;
            FirearmProps props = st == null ? null : FirearmProps.FromStack(st);
            if (props == null || !props.Valid) return TextCommandResult.Error("no gun in hand");
            bool on = w.Length < 2 || w[1] != "off";
            GunStackUtil.SetModeIndex(st, on ? props.FireModes.Length : 0);
            if (on && w.Length > 2 && w[2] == "load") { st.Attributes.RemoveAttribute(LauncherIds.GlLoaded); GlRounds.Load(st.Attributes, w.Length > 3 ? w[3] : "fmj"); }
            slot.MarkDirty();
            return TextCommandResult.Success("gl " + (on ? "on" : "off"));
        }
    }
}
