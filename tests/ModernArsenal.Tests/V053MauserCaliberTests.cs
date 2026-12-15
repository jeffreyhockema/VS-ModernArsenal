using System.IO;
using ModernArsenal.Shared;
using Newtonsoft.Json.Linq;
using Xunit;

namespace ModernArsenal.Tests
{
    /// <summary>
    /// v053-mauser: the 7.92x57mm Mauser caliber (tools/datagen/ballistics-data-v053-mauser.js): s.S. ball, S.m.K. AP, 170 gr soft point and the
    /// black powder handload; a rimless large-rifle case with its case die, appended at the end of the corroded-round (bridge) caliber list.
    /// </summary>
    public class V053MauserCaliberTests
    {
        [Fact]
        public void The792x57IsARealRimlessCaliberWithItsLoads()
        {
            foreach (string code in new[] { "ammo-792x57", "ammo-792x57-ap", "ammo-792x57-hp", "ammo-792x57-bp" }) Assert.NotNull(BTest.Table.Get(code));
            JObject loads = JObject.Parse(File.ReadAllText(Path.Combine(BTest.AssetDir(), "config", "ballistics", "loads.json")));
            JObject c = (JObject)loads["calibers"]["792x57"];
            Assert.NotNull(c);
            Assert.Equal("primer-largerifle", (string)c["primer"]);
            Assert.Equal(6, (int)c["maxReloads"]);   // military 8x57 brass lasts like .30-06 brass
            Assert.Null(c["rimmed"]);
            // the case die text calls it rimless (the .303 die says rimmed)
            JObject lang = JObject.Parse(File.ReadAllText(Path.Combine(BTest.AssetDir(), "lang", "en.json")));
            Assert.Contains("rimless", (string)lang["itemdesc-casedie-792x57"]);
            Assert.DoesNotContain("rimmed", (string)lang["itemdesc-casedie-792x57"]);
            // corroded round: appended at the END of the bridge contract list (the earlier calibers keep their index)
            Assert.Equal("792x57", CorrodedRounds.Calibers[CorrodedRounds.Calibers.Length - 1]);
            Assert.Equal("303", CorrodedRounds.Calibers[12]);
            Assert.True(File.Exists(Path.Combine(BTest.AssetDir(), "recipes", "smithing", "casedie-792x57.json")));
            Assert.True(File.Exists(Path.Combine(BTest.AssetDir(), "recipes", "grid", "pulldown", "792x57.json")));
        }

        [Fact]
        public void The792x57LoadsCarryTheirRealNumbers()
        {
            var ss = BTest.Table.Get("ammo-792x57");
            Assert.Equal(198, ss.BulletGr);                         // s.S. 12.8 g
            Assert.InRange(ss.RefVelocity, 755, 765);                // 760 m/s from the 600 mm Kar98k barrel
            Assert.Equal(600, ss.RefBarrelMm);
            Assert.Equal(8.2, ss.DiameterMm, 3);                     // .323 in
            Assert.Equal(183, BTest.Table.Get("ammo-792x57-ap").BulletGr);   // S.m.K. 11.85 g
            Assert.InRange(BTest.Table.Get("ammo-792x57-ap").RefVelocity, 780, 790);   // 785 m/s
            Assert.Equal(170, BTest.Table.Get("ammo-792x57-hp").BulletGr);   // Federal 8A
            Assert.Equal(0.354, BTest.Table.Get("ammo-792x57-hp").Bc, 3);    // published G1
        }
    }
}
