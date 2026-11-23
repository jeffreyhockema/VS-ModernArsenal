using System.Collections.Generic;
using ModernArsenal.Onboarding;
using Xunit;

namespace ModernArsenal.Tests
{
    /// <summary>v06r-integration: cross-branch checks (v06r-client key conflicts x v06r-config settings hotkey).</summary>
    public class V06rIntegrationTests
    {
        private static KeyConflicts.Binding B(string code, int key) => new KeyConflicts.Binding { Code = code, KeyCode = key };

        [Fact]
        public void TheSettingsKeyIsCheckedForConflictsAndActsAlways()
        {
            Assert.Contains(Config.GuiDialogClientConfig.Hotkey, KeyConflicts.OurCodes);
            Assert.True(KeyConflicts.ActsAlways(Config.GuiDialogClientConfig.Hotkey));
            Assert.True(KeyConflicts.ActsAlways(Debug.TestMenuIds.Hotkey));
            Assert.False(KeyConflicts.ActsAlways(Firearms.Client.FirearmClient.HotkeyReload));
        }

        [Fact]
        public void AnUnboundKeyNeverClashesWithAnotherUnboundKey()
        {
            // GlKeys.Unknown is 0: the settings key is registered with it, and so may other mods' unbound keys be
            var ours = new List<KeyConflicts.Binding> { B(Config.GuiDialogClientConfig.Hotkey, 0), B("reload", 0) };
            var others = new List<KeyConflicts.Binding> { B("othermod-unbound", 0), B("vanilla", 5) };
            Assert.Empty(KeyConflicts.FindPure(ours, others));
            Assert.Equal(0, (int)Vintagestory.API.Client.GlKeys.Unknown);
        }
    }
}
