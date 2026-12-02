using System.IO;
using System.Linq;
using Vintagestory.API.Common;
using ModernArsenal.Shared;
using Newtonsoft.Json.Linq;
using Xunit;

namespace ModernArsenal.Tests
{
    /// <summary>
    /// v052-303: the .303 British caliber, the Lewis gun moved from .30-06 to .303 (CaliberMigration: old rounds come out of the gun) and the
    /// charger-loaded bolt action of the Lee-Enfield SMLE (ReloadStages.BoltCharger: one 5-round charger per insert step).
    /// </summary>
    public class V052CaliberTests
    {
        private static ItemStack Lewis() => Make.Gun("lewis", "{\"category\":\"lmg\",\"caliber\":\"303\",\"rpm\":550,\"action\":\"auto\",\"magSize\":47,\"reloadTime\":4.2,\"reloadType\":\"mag\"}");
        private static ItemStack Bar() => Make.Gun("bar", "{\"category\":\"lmg\",\"caliber\":\"3006\",\"rpm\":550,\"action\":\"auto\",\"magSize\":20,\"reloadTime\":3.0,\"reloadType\":\"mag\"}");
        private static ItemStack Smle() => Make.Gun("smle", "{\"category\":\"battle\",\"caliber\":\"303\",\"rpm\":60,\"action\":\"bolt\",\"cycleTime\":0.8,\"magSize\":10,\"reloadTime\":1.2,\"reloadType\":\"charger\"}");

        // ------------------------------------------------------------------ caliber migration (Lewis .30-06 -> .303)

        [Fact]
        public void StaleRuleOnlyFlagsTrackedGunsWithRoundsOfAnotherCaliber()
        {
            Assert.Equal("3006", CaliberMigration.StaleCaliber("lewis", "303", 47, null));    // loaded before the change: no attribute
            Assert.Equal("3006", CaliberMigration.StaleCaliber("lewis", "303", 1, ""));
            Assert.Null(CaliberMigration.StaleCaliber("lewis", "303", 47, "303"));             // loaded since the change
            Assert.Null(CaliberMigration.StaleCaliber("lewis", "303", 0, null));               // empty gun: nothing to give back
            Assert.Null(CaliberMigration.StaleCaliber("bar", "3006", 20, null));               // untracked guns are never touched
            Assert.Equal("9mm", CaliberMigration.StaleCaliber("lewis", "303", 5, "9mm"));      // whatever the attribute names comes back
        }

        [Fact]
        public void LoadingATrackedGunRecordsItsCaliberAndEmptyingClearsIt()
        {
            ItemStack s = Lewis();
            GunStackUtil.SetAmmo(s, 47);
            Assert.Equal("303", s.Attributes.GetString(CaliberMigration.AttrLoadedCaliber));
            Assert.False(CaliberMigration.HasStaleRounds(s));
            GunStackUtil.SetAmmo(s, 0);
            Assert.Null(s.Attributes.GetString(CaliberMigration.AttrLoadedCaliber));
            ItemStack b = Bar();
            GunStackUtil.SetAmmo(b, 20);
            Assert.Null(b.Attributes.GetString(CaliberMigration.AttrLoadedCaliber));   // no extra attribute on other guns
            Assert.False(CaliberMigration.HasStaleRounds(b));
        }

        [Fact]
        public void AnOldSaveLewisGivesItsRoundsBackAndIsEmptied()
        {
            ItemStack s = Lewis();
            // a pre.2 save: 30 rounds of .30-06 AP, no ma:lcal (written straight into the attributes, as the old version did)
            s.Attributes.SetInt(ArsenalAttr.Ammo, 30);
            GunStackUtil.SetLoadedType(s, "ap");
            GunStackUtil.SetJammed(s, true);
            Assert.True(CaliberMigration.HasStaleRounds(s));
            var r = CaliberMigration.Unload(null, s, creative: true);
            Assert.Equal(("3006", 30), r.Value);
            Assert.Equal(0, GunStackUtil.GetAmmo(s));
            Assert.False(GunStackUtil.IsJammed(s));
            Assert.False(CaliberMigration.HasStaleRounds(s));
            Assert.Null(CaliberMigration.Unload(null, s, creative: true));   // once only
        }

        // ------------------------------------------------------------------ SMLE charger loading

        [Fact]
        public void ChargerLoadingUsesTheBoltChargerStages()
        {
            FirearmProps p = FirearmProps.FromStack(Smle());
            Assert.True(p.IsBolt && p.NeedsCycle);
            Assert.True(p.ReloadsSingly);   // loads in steps, like the Model 70 (one charger per step)
            Assert.Same(ReloadStages.BoltCharger, GunActions.StagesOf(p));
            Assert.Equal("tooltip-action-charger", GunActions.TooltipKey(p));
            Assert.Equal(5, ReloadStages.BoltCharger.PerInsert);
            Assert.Equal(2, ReloadStages.BoltCharger.Inserts(10));
            Assert.Equal(1, ReloadStages.BoltCharger.Inserts(3));   // a part charger is one step
            Assert.Equal(0, ReloadStages.BoltCharger.Inserts(0));
            Assert.Equal(0.3f + 2 * 1.2f + 0.35f, ReloadStages.BoltCharger.Total(10, 1.2f), 3);
            Assert.Equal(5, ReloadStages.BoltTop.Inserts(5));        // the Model 70 still loads round by round
        }

        // ------------------------------------------------------------------ data

        [Fact]
        public void The303IsARealRimmedCaliberWithItsLoads()
        {
            foreach (string code in new[] { "ammo-303", "ammo-303-ap", "ammo-303-hp", "ammo-303-bp" }) Assert.NotNull(BTest.Table.Get(code));
            JObject loads = JObject.Parse(File.ReadAllText(Path.Combine(BTest.AssetDir(), "config", "ballistics", "loads.json")));
            JObject c = (JObject)loads["calibers"]["303"];
            Assert.NotNull(c);
            Assert.Equal("primer-largerifle", (string)c["primer"]);
            Assert.Contains("303", CorrodedRounds.Calibers);
            Assert.True(File.Exists(Path.Combine(BTest.AssetDir(), "recipes", "smithing", "casedie-303.json")));
        }
    }
}
