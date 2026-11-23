using ModernArsenal.Restoration;
using ModernArsenal.Shared;
using Vintagestory.API.Common;
using Xunit;

namespace ModernArsenal.Tests
{
    /// <summary>v06r-dataqol: open-to-clear on break-open guns and revolvers, and the bench's kit-use bookkeeping.</summary>
    public class DataQolTests
    {
        private static FirearmProps Win21() => FirearmProps.FromStack(Make.Gun("win21", "{\"category\":\"shotgun\",\"caliber\":\"12ga\",\"rpm\":180,\"action\":\"break\",\"magSize\":2,\"reloadTime\":0.6,\"reloadType\":\"break\"}"));
        private static FirearmProps Sw27() => FirearmProps.FromStack(Make.Gun("sw27", "{\"category\":\"pistol\",\"caliber\":\"357\",\"rpm\":160,\"action\":\"revolver\",\"magSize\":6,\"reloadTime\":0.5,\"reloadType\":\"revolver\"}"));
        private static FirearmProps R870() => FirearmProps.FromStack(Make.Gun("r870", "{\"category\":\"shotgun\",\"caliber\":\"12ga\",\"rpm\":70,\"action\":\"pump\",\"magSize\":6,\"reloadTime\":0.55,\"reloadType\":\"single\"}"));

        [Fact]
        public void OpensToClearOnlyWithSpentCasesAndNoAmmunition()
        {
            Assert.True(GunActions.OpensToClear(Win21(), 2, 0, false));
            Assert.True(GunActions.OpensToClear(Sw27(), 1, 0, false));
            Assert.False(GunActions.OpensToClear(Win21(), 0, 0, false));   // nothing to throw out
            Assert.False(GunActions.OpensToClear(Win21(), 2, 5, false));   // the normal reload handles it
            Assert.False(GunActions.OpensToClear(Win21(), 2, 0, true));    // creative: normal reload
            Assert.False(GunActions.OpensToClear(R870(), 2, 0, false));    // a pump keeps no cases in the chamber
        }

        [Fact]
        public void OpenOnlyThrowsOutTheCasesAndKeepsTheUnfiredRounds()
        {
            ChamberPlan rev = GunActions.PlanOpen(ReloadStages.SwingOut, 2, 4, false, true);
            Assert.Equal(4, rev.SpentOut);
            Assert.Equal(0, rev.UnfiredOut);
            Assert.Equal(2, rev.Kept);
            ChamberPlan full = GunActions.PlanOpen(ReloadStages.SwingOut, 2, 4, false);   // the normal reload still ejects everything
            Assert.Equal(2, full.UnfiredOut);
            ChamberPlan brk = GunActions.PlanOpen(ReloadStages.BreakOpen, 1, 1, false, true);
            Assert.Equal(1, brk.SpentOut);
            Assert.Equal(1, brk.Kept);
        }

        [Fact]
        public void RestoreTakesTwoKitUsesNotTheWholeKit()
        {
            Assert.Equal(2, RestoreRules.RestoreKitUses);
            Assert.Equal(2, RestoreRules.KitUsesAfter(4, RestoreRules.RestoreKitUses));
            Assert.Equal(0, RestoreRules.KitUsesAfter(2, RestoreRules.RestoreKitUses));
            Assert.Equal(0, RestoreRules.KitUsesAfter(1, RestoreRules.RestoreKitUses));
        }

        [Fact]
        public void RepairGainIsAWholePercentOfTheMaximum()
        {
            Assert.Equal(50, RestoreRules.GainPercent(100, 600, 1000));
            Assert.Equal(0, RestoreRules.GainPercent(1000, 1000, 1000));
            Assert.Equal(0, RestoreRules.GainPercent(10, 5, 1000));
            Assert.Equal(0, RestoreRules.GainPercent(0, 5, 0));
        }
    }
}
