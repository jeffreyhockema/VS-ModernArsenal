using System.Collections.Generic;
using Vintagestory.API.Common;
using ModernArsenal.Firearms.Server;
using ModernArsenal.Shared;
using Xunit;

namespace ModernArsenal.Tests
{
    /// <summary>v06g-mech: the 1915+ gun pack actions (Shared/GunActions.cs): lever gating, break-open chambers, revolver eject, en-bloc rules.</summary>
    public class GunActionsTests
    {
        private static ItemStack Marlin336() => Make.Gun("marlin336", "{\"category\":\"hunting\",\"caliber\":\"3030\",\"rpm\":90,\"action\":\"lever\",\"cycleTime\":0.6,\"magSize\":6,\"reloadTime\":0.6,\"reloadType\":\"single\"}");
        private static ItemStack Win21() => Make.Gun("win21", "{\"category\":\"shotgun\",\"caliber\":\"12ga\",\"rpm\":180,\"action\":\"break\",\"magSize\":2,\"reloadTime\":0.6,\"reloadType\":\"break\"}");
        private static ItemStack Sw27() => Make.Gun("sw27", "{\"category\":\"pistol\",\"caliber\":\"357\",\"rpm\":160,\"action\":\"revolver\",\"magSize\":6,\"reloadTime\":0.5,\"reloadType\":\"revolver\"}");
        private static ItemStack Garand() => Make.Gun("garand", "{\"category\":\"battle\",\"caliber\":\"3006\",\"rpm\":300,\"action\":\"semi\",\"magSize\":8,\"reloadTime\":1.7,\"reloadType\":\"enbloc\"}");
        private static ItemStack Model70() => Make.Gun("model70", "{\"category\":\"hunting\",\"caliber\":\"3006\",\"rpm\":45,\"action\":\"bolt\",\"cycleTime\":1.1,\"magSize\":5,\"reloadTime\":0.75,\"reloadType\":\"single\"}");

        // ------------------------------------------------------------------ keys

        [Fact]
        public void ActionsAreRecognisedFromTheData()
        {
            FirearmProps lever = FirearmProps.FromStack(Marlin336()), brk = FirearmProps.FromStack(Win21()), rev = FirearmProps.FromStack(Sw27()), clip = FirearmProps.FromStack(Garand());
            Assert.True(GunActions.IsLever(lever));
            Assert.True(GunActions.IsBreak(brk));
            Assert.True(GunActions.IsRevolver(rev));
            Assert.Equal("pistol", rev.Category);   // the holster keys off the category; revolver behaviour keys off the action
            Assert.True(GunActions.IsEnbloc(clip));
            Assert.False(GunActions.IsEnbloc(lever));
            Assert.True(brk.ReloadsSingly && rev.ReloadsSingly && lever.ReloadsSingly);
            Assert.False(clip.ReloadsSingly);
            Assert.True(GunActions.KeepsSpent(brk) && GunActions.KeepsSpent(rev));
            Assert.False(GunActions.KeepsSpent(lever) || GunActions.KeepsSpent(clip));
        }

        [Fact]
        public void StagedReloadProfiles()
        {
            Assert.Same(ReloadStages.BreakOpen, GunActions.StagesOf(FirearmProps.FromStack(Win21())));
            Assert.Same(ReloadStages.SwingOut, GunActions.StagesOf(FirearmProps.FromStack(Sw27())));
            Assert.Same(ReloadStages.BoltTop, GunActions.StagesOf(FirearmProps.FromStack(Model70())));
            Assert.Null(GunActions.StagesOf(FirearmProps.FromStack(Marlin336())));   // the tube loads through the existing shell path
            Assert.Null(GunActions.StagesOf(FirearmProps.FromStack(Garand())));
            // totals the data was tuned for (gen-v06g.js): open + per round + close
            Assert.Equal(2.1f, ReloadStages.BreakOpen.Total(2, 0.6f), 3);
            Assert.Equal(4.45f, ReloadStages.SwingOut.Total(6, 0.5f), 3);
            Assert.Equal(4.5f, ReloadStages.BoltTop.Total(5, 0.75f), 3);
            Assert.Equal(ReloadStage.Eject, ReloadStageUtil.After(ReloadStage.Open, ReloadStages.SwingOut));
            Assert.Equal(ReloadStage.Insert, ReloadStageUtil.After(ReloadStage.Open, ReloadStages.BreakOpen));
            Assert.Equal(ReloadStage.Close, ReloadStageUtil.After(ReloadStage.Insert, ReloadStages.BoltTop));
        }

        // ------------------------------------------------------------------ lever

        [Fact]
        public void LeverCyclesBetweenShots()
        {
            FirearmProps p = FirearmProps.FromStack(Marlin336());
            Assert.True(p.NeedsCycle);
            Assert.True(GunActions.RacksAfterEmptyLoad(p));
            double interval = GunActions.ShotInterval(p, 60.0 / 90.0 * 0.5, p.CycleTime);   // a faster trigger is still held back by the lever
            Assert.Equal(0.6, interval, 3);

            var st = new ShooterState { CreditMs = 0, Credit = 0 };
            Assert.True(st.TryConsumeShot(1000, interval));    // first shot
            Assert.False(st.TryConsumeShot(1200, interval));   // 0.2 s later: the lever is still down
            Assert.True(st.TryConsumeShot(1700, interval));    // after the cycle
        }

        [Fact]
        public void LeverWithoutCycleTimeDoesNotGate()
        {
            FirearmProps p = FirearmProps.FromStack(Make.Gun("lever0", "{\"action\":\"lever\",\"cycleTime\":0}"));
            Assert.False(p.NeedsCycle);
            Assert.Equal(0.25, GunActions.ShotInterval(p, 0.25, 0), 3);
        }

        // ------------------------------------------------------------------ break-open

        [Fact]
        public void BreakOpenEjectsOnlyTheFiredHulls()
        {
            ChamberPlan one = GunActions.PlanOpen(ReloadStages.BreakOpen, loaded: 1, spent: 1, swap: false);
            Assert.Equal(1, one.SpentOut);
            Assert.Equal(0, one.UnfiredOut);   // the ejector only kicks the fired hull
            Assert.Equal(1, one.Kept);
            Assert.Equal(1, GunActions.RoundsToInsert(2, one.Kept, reserve: 10, creative: false));

            ChamberPlan both = GunActions.PlanOpen(ReloadStages.BreakOpen, 0, 2, false);
            Assert.Equal(2, both.SpentOut);
            Assert.Equal(2, GunActions.RoundsToInsert(2, both.Kept, 10, false));
            Assert.Equal(1, GunActions.RoundsToInsert(2, both.Kept, 1, false));   // one shell left in the bag
            Assert.Equal(2, GunActions.RoundsToInsert(2, both.Kept, 0, true));    // creative

            ChamberPlan swap = GunActions.PlanOpen(ReloadStages.BreakOpen, 1, 1, swap: true);   // another load: the unfired shell is pulled by hand
            Assert.Equal(1, swap.UnfiredOut);
            Assert.Equal(0, swap.Kept);
        }

        [Fact]
        public void BreakOpenSpentCasesStayInTheGunUntilTheReload()
        {
            ItemStack gun = Win21();
            GunStackUtil.SetAmmo(gun, 2);
            GunStackUtil.ConsumeRound(gun);
            GunActions.AddSpent(gun, "bird", 0, 2);
            Assert.Equal(1, GunActions.SpentCount(gun, 2));
            GunStackUtil.ConsumeRound(gun);
            GunActions.AddSpent(gun, "fmj", 2, 2);
            Assert.Equal(2, GunActions.SpentCount(gun, 2));

            List<(string type, int tier)> out1 = GunActions.TakeSpent(gun, 2);
            Assert.Equal(new[] { ("bird", 0), ("fmj", 2) }, out1.ToArray());   // each hull keeps its load and case tier
            Assert.Equal(0, GunActions.SpentCount(gun, 2));
            Assert.Null(gun.Attributes.GetString(GunActions.AttrSpent, null));   // cleared, not left as an empty string
        }

        [Fact]
        public void SpentNeverExceedsTheEmptyChambers()
        {
            ItemStack gun = Win21();
            GunStackUtil.SetAmmo(gun, 0);
            for (int i = 0; i < 5; i++) GunActions.AddSpent(gun, "fmj", 0, 2);   // a refill that bypassed the reload (test kit) cannot grow the list
            Assert.Equal(2, GunActions.SpentCount(gun, 2));
            GunStackUtil.SetAmmo(gun, 2);
            Assert.Equal(0, GunActions.SpentCount(gun, 2));   // a full gun has no room for spent hulls
        }

        [Fact]
        public void SpentListParsesDefensively()
        {
            var l = GunActions.ParseSpent("fmj:1;;hp:9;bird");
            Assert.Equal(3, l.Count);
            Assert.Equal(CaseWear.MaxTier, l[1].tier);   // clamped
            Assert.Equal(("bird", 0), l[2]);
            Assert.Null(GunActions.FormatSpent(new List<(string, int)>()));
            Assert.Equal("fmj:1;hp:3", GunActions.FormatSpent(new List<(string, int)> { ("fmj", 1), ("hp", 3) }));
        }

        // ------------------------------------------------------------------ revolver

        [Fact]
        public void RevolverEjectsEverything()
        {
            ChamberPlan p = GunActions.PlanOpen(ReloadStages.SwingOut, loaded: 2, spent: 4, swap: false);
            Assert.Equal(4, p.SpentOut);     // fired cases: recovered
            Assert.Equal(2, p.UnfiredOut);   // unfired rounds: back to the inventory as their own load
            Assert.Equal(0, p.Kept);
            Assert.Equal(6, GunActions.RoundsToInsert(6, p.Kept, 20, false));
            Assert.Equal(3, GunActions.RoundsToInsert(6, p.Kept, 3, false));
        }

        [Fact]
        public void RevolverSpentAndLoadedFillSixChambers()
        {
            ItemStack gun = Sw27();
            GunStackUtil.SetAmmo(gun, 6);
            for (int i = 0; i < 4; i++) { int tier = GunStackUtil.ConsumeRound(gun); GunActions.AddSpent(gun, "fmj", tier, 6); }
            Assert.Equal(2, GunStackUtil.GetAmmo(gun));
            Assert.Equal(4, GunActions.SpentCount(gun, 6));
            ChamberPlan p = GunActions.PlanOpen(ReloadStages.SwingOut, GunStackUtil.GetAmmo(gun), GunActions.SpentCount(gun, 6), false);
            Assert.Equal(6, p.SpentOut + p.UnfiredOut);
        }

        [Fact]
        public void BoltTopLoadingKeepsTheMagazine()
        {
            ChamberPlan p = GunActions.PlanOpen(ReloadStages.BoltTop, 3, 0, false);
            Assert.Equal(0, p.SpentOut + p.UnfiredOut);
            Assert.Equal(3, p.Kept);
            Assert.Equal(2, GunActions.RoundsToInsert(5, p.Kept, 10, false));
        }

        // ------------------------------------------------------------------ en-bloc

        [Fact]
        public void EnblocLoadsOnlyWhenEmptyOrEjected()
        {
            Assert.True(GunActions.EnblocMayReload(0, false));
            Assert.False(GunActions.EnblocMayReload(3, false));   // no top-off
            Assert.True(GunActions.EnblocMayReload(3, true));     // the held key ejects the partial clip first
            Assert.True(GunActions.EnblocPings(0));
            Assert.False(GunActions.EnblocPings(1));
            FirearmProps g = FirearmProps.FromStack(Garand());
            Assert.Equal(1.7f, g.MagReloadSeconds(1.7f, 0), 3);   // a full clip; the ejection adds EnblocEjectSeconds on the server
            Assert.Equal("tooltip-action-enbloc", GunActions.TooltipKey(g));
        }

        [Fact]
        public void EnblocPingOnlyOnTheLastRound()
        {
            ItemStack gun = Garand();
            GunStackUtil.SetAmmo(gun, 8);
            int pings = 0;
            for (int i = 0; i < 8; i++) { GunStackUtil.ConsumeRound(gun); if (GunActions.EnblocPings(GunStackUtil.GetAmmo(gun))) pings++; }
            Assert.Equal(1, pings);
            Assert.Equal(0, GunStackUtil.GetAmmo(gun));
        }

        [Fact]
        public void PartialClipReturnsItsRoundsWithTheirTiers()
        {
            ItemStack gun = Garand();
            GunStackUtil.SetAmmo(gun, 8);
            GunStackUtil.SetLoadedRounds(gun, new List<(int tier, int count)> { (0, 5), (2, 3) });
            for (int i = 0; i < 3; i++) GunStackUtil.ConsumeRound(gun);
            var left = GunStackUtil.GetLoadedRounds(gun);
            int[] per = LoadedRounds.PerTier(left);   // what EnblocReloadGate gives back (AmmoUtil.GiveRounds: one stack per tier)
            Assert.Equal(2, per[0]);
            Assert.Equal(3, per[2]);
        }
    }
}
