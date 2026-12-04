using System.Collections.Generic;
using ModernArsenal.Config;
using ModernArsenal.Launchers;
using Vintagestory.API.MathTools;
using Xunit;

namespace ModernArsenal.Tests
{
    /// <summary>v052-gapfix: the M203's GunOverrides lookup ("m203", then "m79" per key) and its observer muzzle mount.</summary>
    public class GapfixTests
    {
        private static ArsenalConfig Cfg(params (string gun, string key, float v)[] rows)
        {
            var c = new ArsenalConfig { GunOverrides = new Dictionary<string, Dictionary<string, float>>() };
            foreach (var (g, k, v) in rows)
            {
                if (!c.GunOverrides.TryGetValue(g, out var d)) c.GunOverrides[g] = d = new Dictionary<string, float>();
                d[k] = v;
            }
            return c.Sanitize();
        }

        [Fact]
        public void M203PrefersItsOwnKey()
        {
            var c = Cfg(("m79", "damage", 10f), ("m203", "damage", 4f));
            Assert.True(c.TryGetOverride("m203", "m79", "damage", out float v)); Assert.Equal(4f, v);
            Assert.True(c.TryGetOverride("m79", "damage", out v)); Assert.Equal(10f, v);   // the M79 itself is untouched by the m203 entry
        }

        [Fact]
        public void OldM79EntryStillAppliesToTheM203ForKeysNotSetUnderM203()
        {
            var c = Cfg(("m79", "damage", 10f), ("m79", "hipSpread", 3f), ("m203", "hipSpread", 1f));
            Assert.True(c.TryGetOverride("m203", "m79", "damage", out float v)); Assert.Equal(10f, v);   // back-compatible fallback
            Assert.True(c.TryGetOverride("m203", "m79", "hipSpread", out v)); Assert.Equal(1f, v);        // split off
            Assert.False(c.TryGetOverride("m203", "m79", "rpm", out _));
        }

        [Fact]
        public void M203EntryAloneDoesNotTouchTheM79()
        {
            var c = Cfg(("m203", "damage", 4f));
            Assert.False(c.TryGetOverride("m79", "damage", out _));
            Assert.False(c.TryGetOverride("m4a1", "damage", out _));
            Assert.False(Cfg().TryGetOverride("m203", "m79", "damage", out _));
        }

        [Fact]
        public void LauncherMuzzleMountIsUnderbarrelPlusAttachmentOffset()
        {
            var gl = new GlAttachmentProps { Muzzle = new Vec3f(3.4f, -1.3f, 0f) };
            Vec3f m = LauncherUtil.GlMuzzleMount(new[] { 10f, 2f, 0.5f }, gl);
            Assert.Equal(13.4f, m.X, 3); Assert.Equal(0.7f, m.Y, 3); Assert.Equal(0.5f, m.Z, 3);
            Assert.Null(LauncherUtil.GlMuzzleMount(null, gl));
            Assert.Null(LauncherUtil.GlMuzzleMount(new[] { 1f, 2f }, gl));
            Assert.Null(LauncherUtil.GlMuzzleMount(new[] { 1f, 2f, 3f }, null));
        }
    }
}
