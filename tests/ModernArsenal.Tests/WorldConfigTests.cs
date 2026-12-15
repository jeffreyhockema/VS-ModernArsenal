using System;
using System.IO;
using Newtonsoft.Json;
using Vintagestory.API.Common;
using Xunit;

namespace ModernArsenal.Tests
{
    /// <summary>
    /// v053 crash fix (docs/reports/v053-crash-singleplayer.md): VS 1.22.7 loops over every mod's
    /// <c>worldconfig.json</c> <c>playStyles</c> array without a null check, in two places:
    /// <c>Vintagestory.Server.WorldAPI.CurrentPlayStyle</c> (server, building the join packet; reached for a
    /// playstyle defined by a mod loaded after Modern Arsenal, such as Real World's "realworld") and
    /// <c>GuiScreenSingleplayer.getHoverText</c> (client, the Singleplayer screen, for every save and every
    /// world setting a mod adds). A worldconfig.json without "playStyles" deserializes to a null array and
    /// both loops throw a NullReferenceException. MA's file must therefore carry an explicit, empty array.
    /// </summary>
    public class WorldConfigTests
    {
        private static ModWorldConfiguration Load()
        {
            for (var d = new DirectoryInfo(AppContext.BaseDirectory); d != null; d = d.Parent)
            {
                string p = Path.Combine(d.FullName, "ModernArsenal", "worldconfig.json");
                if (File.Exists(p)) return JsonConvert.DeserializeObject<ModWorldConfiguration>(File.ReadAllText(p));   // as ModContainer does
            }
            throw new FileNotFoundException("ModernArsenal/worldconfig.json");
        }

        [Fact]
        public void PlayStylesAndAttributesAreNeverNull()
        {
            ModWorldConfiguration wc = Load();
            Assert.NotNull(wc.PlayStyles);
            Assert.Empty(wc.PlayStyles);   // MA adds world settings only, no playstyle of its own
            Assert.NotNull(wc.WorldConfigAttributes);
            Assert.NotEmpty(wc.WorldConfigAttributes);
        }

        [Theory]
        [InlineData("realworld")]
        [InlineData("surviveandbuild")]
        public void TheVanillaPlayStyleLookupsDoNotThrowOnOurFile(string saveGamePlayStyle)
        {
            ModWorldConfiguration wc = Load();

            // WorldAPI.CurrentPlayStyle (decompiled 1.22.7): no null check on PlayStyles.
            PlayStyle found = null;
            foreach (PlayStyle ps in wc.PlayStyles) if (ps.Code == saveGamePlayStyle) { found = ps; break; }
            Assert.Null(found);

            // GuiScreenSingleplayer.getHoverText: the same loop once per world setting.
            foreach (WorldConfigurationAttribute attr in wc.WorldConfigAttributes)
            {
                PlayStyle style = null;
                foreach (PlayStyle ps in wc.PlayStyles) if (ps.Code == saveGamePlayStyle) { style = ps; break; }
                Assert.Null(style);
                Assert.NotNull(attr.Default);   // getHoverText calls Default.ToLowerInvariant()
            }
        }
    }
}
