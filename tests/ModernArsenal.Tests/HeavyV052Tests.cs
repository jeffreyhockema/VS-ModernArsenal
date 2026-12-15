using System;
using System.Collections.Generic;
using System.IO;
using ModernArsenal.Config;
using ModernArsenal.Shared;
using Newtonsoft.Json.Linq;
using Vintagestory.API.Common;
using Xunit;

namespace ModernArsenal.Tests
{
    /// <summary>
    /// v052-heavy: bipod geometry (Shared/BipodRules.cs) on a small block world, the bipod / heat data of the generated guns,
    /// barrel heat math (Shared/BarrelHeat.cs) and the server options.
    /// </summary>
    public class HeavyV052Tests
    {
        // ------------------------------------------------------------------ a tiny world: a flat floor (top y = 0) and block columns

        private sealed class Columns : IBipodProbe
        {
            /// <summary>(block x, block z) -> top of a solid column standing on the floor (solid from y = 0 up to the top).</summary>
            public readonly Dictionary<(int, int), double> Tops = new Dictionary<(int, int), double>();

            private double TopAt(int bx, int bz) => Tops.TryGetValue((bx, bz), out double t) ? t : 0.0;

            public double HighestTop(double x, double z, double yTop, double depth, double half, out bool blocked)
            {
                blocked = false;
                double best = double.NaN;
                for (int bx = (int)Math.Floor(x - half); bx <= (int)Math.Floor(x + half); bx++)
                    for (int bz = (int)Math.Floor(z - half); bz <= (int)Math.Floor(z + half); bz++)
                    {
                        double top = TopAt(bx, bz);
                        if (top > yTop + 0.01) { blocked = true; return double.NaN; }   // the column spans the hinge height
                        if (top >= yTop - depth && (double.IsNaN(best) || top > best)) best = top;
                    }
                return best;
            }

            public bool Clear(double ax, double ay, double az, double bx, double by, double bz)
            {
                for (int i = 0; i <= 40; i++)
                {
                    double t = i / 40.0, x = ax + (bx - ax) * t, y = ay + (by - ay) * t, z = az + (bz - az) * t;
                    if (y < TopAt((int)Math.Floor(x), (int)Math.Floor(z)) || y < 0) return false;
                }
                return true;
            }
        }

        private const double StandEye = 1.7, SneakEye = 1.7 * 0.8, Deg = Math.PI / 180;

        /// <summary>
        /// The player stands at the centre of block (0, 0), feet on the floor, and looks north (-z: VS yaw PI). <paramref name="pitchDeg"/> is
        /// the elevation (positive = up), passed in the VS convention (Pos.Pitch = PI - elevation).
        /// </summary>
        private static BipodRest Eval(BipodSpec s, Columns w, bool sneak, double pitchDeg = 0, bool keep = false, double feetY = 0)
            => BipodRules.Evaluate(s, w, 0.5, feetY + (sneak ? SneakEye : StandEye), 0.5, feetY, North, Math.PI - pitchDeg * Deg, sneak, keep);

        private const double North = Math.PI, Level = Math.PI;

        private static Columns WallAhead(double top) { var w = new Columns(); for (int x = -1; x <= 1; x++) w.Tops[(x, -1)] = top; return w; }

        public static IEnumerable<object[]> BipodGuns() { yield return new object[] { "m249" }; yield return new object[] { "bar" }; yield return new object[] { "lewis" }; }

        // ------------------------------------------------------------------ data

        [Theory]
        [MemberData(nameof(BipodGuns))]
        public void BipodGunsCarryTheirGeometry(string id)
        {
            FirearmProps p = BTest.Gun(id);
            Assert.NotNull(p.Bipod);
            Assert.True(p.Bipod.Valid);
            Assert.InRange(p.Bipod.Fwd, 0.4f, 0.9f);    // eye to hinge along the bore: under the forward half of the gun
            Assert.InRange(p.Bipod.Drop, 0.03f, 0.15f);  // the hinge hangs a few cm under the sight line
            Assert.InRange(p.Bipod.Leg, 0.18f, 0.35f);   // M249 and BAR legs are about 20-33 cm, the Lewis legs a little longer
            Assert.Equal(2, p.Bipod.Legs.Length);
            Assert.All(p.Bipod.Legs, l => { Assert.NotEmpty(l.Elems); Assert.Equal(3, l.Pivot.Length); Assert.InRange(Math.Abs(l.Fold), 80f, 100f); });
            Assert.True(p.Bipod.Legs[0].Splay * p.Bipod.Legs[1].Splay < 0, "the legs splay to opposite sides");
        }

        [Fact]
        public void OnlyTheMachineGunsHaveABipod()
        {
            foreach (string id in new[] { "m4a1", "ak47", "garand", "thompson", "barrett", "m1911", "r870", "smle", "mp40" })
                Assert.Null(BTest.Gun(id).Bipod);
        }

        [Fact]
        public void ViewModelHasTheBipodPartsOfTheShapes()
        {
            JObject vm = JObject.Parse(File.ReadAllText(Path.Combine(BTest.AssetDir(), "config", "viewmodel.json")));
            foreach (string id in new[] { "m249", "bar", "lewis" })
            {
                JObject g = (JObject)vm["guns"][id];
                JObject shape = JObject.Parse(File.ReadAllText(Path.Combine(BTest.AssetDir(), "shapes", "item", "gun", id + ".json")));
                string all = shape.ToString();
                foreach (string part in new[] { "bipodR", "bipodL" })
                {
                    Assert.NotNull(g["bipodParts"]?[part]);
                    Assert.NotNull(g["pivots"]?[part]);
                    foreach (JToken el in (JArray)g["parts"][part]) Assert.Contains("\"" + (string)el + "\"", all);
                }
            }
        }

        [Fact]
        public void TheBarHasABipodNow()
        {
            string shape = File.ReadAllText(Path.Combine(BTest.AssetDir(), "shapes", "item", "gun", "bar.json"));
            Assert.Contains("\"bipod_leg_l\"", shape);
            Assert.Contains("\"bipod_foot_r\"", shape);
        }

        // ------------------------------------------------------------------ the two rules

        [Theory]
        [MemberData(nameof(BipodGuns))]
        public void CrouchedBehindAOneBlockWallIsTheGroundRule(string id)
        {
            BipodSpec s = BTest.Gun(id).Bipod;
            Assert.Equal(BipodRest.Ground, Eval(s, WallAhead(1.0), sneak: true));
            Assert.Equal(BipodRest.Ground, Eval(s, WallAhead(1.0), sneak: true, pitchDeg: -10));   // aiming a little down over the wall
        }

        [Theory]
        [MemberData(nameof(BipodGuns))]
        public void StandingNeedsAChestHighLedge(string id)
        {
            BipodSpec s = BTest.Gun(id).Bipod;
            Assert.Equal(BipodRest.None, Eval(s, WallAhead(1.0), sneak: false));    // a plain wall is too low standing: crouch
            Assert.Equal(BipodRest.Ledge, Eval(s, WallAhead(1.5), sneak: false));   // a block and a slab
            Assert.Equal(BipodRest.Ledge, Eval(s, WallAhead(1.0), sneak: false, feetY: -0.5));   // a wall with the floor half a block lower
        }

        [Theory]
        [MemberData(nameof(BipodGuns))]
        public void NothingToRestOnFolds(string id)
        {
            BipodSpec s = BTest.Gun(id).Bipod;
            Assert.Equal(BipodRest.None, Eval(s, new Columns(), sneak: true));     // the floor you stand on never counts
            Assert.Equal(BipodRest.None, Eval(s, new Columns(), sneak: false));
            Assert.Equal(BipodRest.None, Eval(s, WallAhead(0.5), sneak: true));     // a slab is too low even crouched
        }

        [Theory]
        [MemberData(nameof(BipodGuns))]
        public void AWallAboveTheGunBlocksIt(string id)
        {
            BipodSpec s = BTest.Gun(id).Bipod;
            Assert.Equal(BipodRest.None, Eval(s, WallAhead(2.0), sneak: true));    // the hinge would be inside the wall
            Assert.Equal(BipodRest.None, Eval(s, WallAhead(2.0), sneak: false));
        }

        [Fact]
        public void PitchWindowAndHysteresis()
        {
            BipodSpec s = BTest.Gun("m249").Bipod;
            Assert.Equal(BipodRest.None, Eval(s, WallAhead(1.0), sneak: true, pitchDeg: 40));   // aiming at the sky
            Assert.Equal(BipodRest.None, Eval(s, WallAhead(1.0), sneak: true, pitchDeg: -60));  // straight down
            // a top just under the reach of the legs: only a bipod that already stands keeps it
            BipodRules.Hinge(s, 0.5, SneakEye, 0.5, North, Level, out _, out double hy, out _);
            double justLow = hy - (s.Leg + BipodRules.GroundLegPlay) - 0.03;
            Assert.Equal(BipodRest.None, Eval(s, WallAhead(justLow), sneak: true));
            Assert.Equal(BipodRest.Ground, Eval(s, WallAhead(justLow), sneak: true, keep: true));
        }

        [Fact]
        public void HingeFollowsTheBore()
        {
            var s = new BipodSpec { Fwd = 0.6f, Drop = 0.1f, Leg = 0.25f };
            BipodRules.Hinge(s, 0, 1.7, 0, North, Level, out double hx, out double hy, out double hz);
            Assert.Equal(0, hx, 6);
            Assert.Equal(-0.6, hz, 5);   // VS yaw PI looks to -z (AimMath.Forward)
            Assert.Equal(1.6, hy, 5);
            BipodRules.Hinge(s, 0, 1.7, 0, 1.5 * Math.PI, Level + 30 * Deg, out hx, out hy, out _);
            Assert.True(hx < -0.4);     // VS yaw 270 degrees looks to -x
            Assert.True(hy < 1.7 - 0.3 - 0.08);   // looking down (a larger VS pitch) drops the hinge by fwd * sin 30
        }

        /// <summary>The hinge lies along the game's own view vector (the 0.520 in-game check caught a wrong yaw / pitch convention).</summary>
        [Theory]
        [InlineData(Math.PI, Math.PI)]
        [InlineData(0.0, Math.PI)]
        [InlineData(1.0, Math.PI - 0.3)]
        [InlineData(4.0, Math.PI + 0.5)]
        public void HingeUsesTheGamesViewVector(double yaw, double pitch)
        {
            var s = new BipodSpec { Fwd = 0.6f, Drop = 0f, Leg = 0.25f };
            BipodRules.Hinge(s, 0, 0, 0, yaw, pitch, out double hx, out double hy, out double hz);
            Vintagestory.API.MathTools.Vec3d f = ModernArsenal.Firearms.Ballistics.AimMath.Forward(pitch, yaw);
            Assert.Equal(0.6 * f.X, hx, 5);
            Assert.Equal(0.6 * f.Y, hy, 5);
            Assert.Equal(0.6 * f.Z, hz, 5);
        }

        [Fact]
        public void WeightsAndBlend()
        {
            Assert.Equal(1f, BipodRules.Blend(0.4f, 0f));
            Assert.Equal(0.4f, BipodRules.Blend(0.4f, 1f), 4);
            Assert.Equal(0.7f, BipodRules.Blend(0.4f, 0.5f), 4);
            float w = 0f;
            for (int i = 0; i < 14; i++) w = BipodRules.StepWeight(w, true, 0.02f);
            Assert.Equal(1f, w, 2);   // unfolds in 0.28 s
            for (int i = 0; i < 10; i++) w = BipodRules.StepWeight(w, false, 0.02f);
            Assert.Equal(0f, w, 2);   // folds in 0.2 s
            Assert.Equal(0f, BipodRules.Ease(0f));
            Assert.Equal(1f, BipodRules.Ease(1f));
            Assert.Equal(0.5f, BipodRules.Ease(0.5f), 4);
        }

        // ------------------------------------------------------------------ barrel heat

        [Fact]
        public void EveryFirearmHeats()
        {
            foreach (string id in new[] { "m4a1", "ak47", "scarh", "garand", "m1911", "m9", "deagle", "mp5", "ump45", "thompson", "r870", "barrett", "m40a3", "smle", "marlin39a", "bar", "lewis", "m249", "mp40" })
            {
                FirearmProps p = BTest.Gun(id);
                Assert.True(p.Heat != null && p.Heat.Valid, id);
            }
            Assert.True(BTest.Gun("lewis").Heat.CoolSec < BTest.Gun("bar").Heat.CoolSec, "the Lewis gun's radiator cools faster than the BAR");
            Assert.True(BTest.Gun("m1911").Heat.CoolSec < BTest.Gun("m249").Heat.CoolSec, "a light barrel cools faster");
            Assert.True(BTest.Gun("barrett").Heat.PerShot > BTest.Gun("m4a1").Heat.PerShot * 0.5f, ".50 BMG heats its heavy barrel too");
        }

        [Fact]
        public void HeatDecaysExponentially()
        {
            Assert.Equal(0.5f, BarrelHeat.Decay(1f, 100, 100 + 60 * Math.Log(2), 60f), 3);
            Assert.Equal(0.8f, BarrelHeat.Decay(0.8f, 100, 50, 60f), 4);   // a stamp in the future: no cooling, no growth
            Assert.Equal(0f, BarrelHeat.Decay(1f, 0, 60 * 20, 60f));         // cold after 20 time constants
            Assert.Equal(0f, BarrelHeat.Decay(float.NaN, 0, 1, 60f));
            Assert.Equal(1f, BarrelHeat.AddShot(0.99f, 0.05f));
            Assert.Equal(0.05f, BarrelHeat.AddShot(float.NaN, 0.05f), 4);
        }

        [Fact]
        public void SmokeStrengthAndDuration()
        {
            Assert.Equal(0f, BarrelHeat.SmokeStrength(0.05f));
            Assert.Equal(1f, BarrelHeat.SmokeStrength(0.9f));
            Assert.InRange(BarrelHeat.SmokeSeconds(1f), 8f, 10f);
            Assert.Equal(0f, BarrelHeat.SmokeSeconds(0.05f));
        }

        /// <summary>Continuous fire at the cyclic rate: one magazine warms, a belt makes it hot.</summary>
        private static float Burst(HeatSpec h, int rounds, float rpm)
        {
            float heat = 0f;
            double dt = 60.0 / rpm;
            for (int i = 0; i < rounds; i++) heat = BarrelHeat.AddShot(BarrelHeat.Decay(heat, 0, dt, h.CoolSec), h.PerShot);
            return heat;
        }

        [Fact]
        public void SustainedFireSmokesMoreThanOneMagazine()
        {
            HeatSpec m249 = BTest.Gun("m249").Heat;
            Assert.True(Burst(m249, 30, 850) > BarrelHeat.SmokeStart, "a 30-round burst of the M249 smokes");
            Assert.True(Burst(m249, 200, 850) > 0.6f, "a 200-round belt makes it hot");
            Assert.True(BarrelHeat.SmokeSeconds(Burst(m249, 200, 850)) > BarrelHeat.SmokeSeconds(Burst(m249, 30, 850)), "a long belt smokes longer");
            HeatSpec bar = BTest.Gun("bar").Heat;
            Assert.True(Burst(bar, 100, 550) > Burst(bar, 20, 550), "five BAR magazines back to back are hotter than one");
        }

        [Fact]
        public void HeatTrackRunsOnTheClientClockOnly()
        {
            // v052-trim: client-only bookkeeping (own shots, other players' shot packets), seconds of one client's clock
            var spec = new HeatSpec { PerShot = 0.1f, CoolSec = 60f };
            var t = default(HeatTrack);
            Assert.Equal(0f, t.At(1000, spec));
            Assert.Equal(double.MaxValue, t.SinceShot(1000));
            t.Shot(1000, spec);
            t.Shot(1000, spec);
            Assert.Equal(0.2f, t.At(1000, spec), 3);
            Assert.Equal(0.1f, t.At(1000 + 60 * Math.Log(2), spec), 3);
            Assert.Equal(5.0, t.SinceShot(1005), 6);
            t.Shot(1000 + 60 * Math.Log(2), spec);   // the next round adds to what is left
            Assert.Equal(0.2f, t.At(1000 + 60 * Math.Log(2), spec), 3);
            t.Shot(2000, null);                       // no heat spec (a launcher): nothing changes
            Assert.Equal(0.2f, t.H, 3);
        }

        [Fact]
        public void BarrelHeatHasNoGameplayHooks()
        {
            // v052-trim: heat is smoke only. No server option, no stack attribute, no rate or jam multiplier.
            foreach (string name in new[] { "EnableBarrelHeat", "BarrelHeatMaxRateLoss", "BarrelHeatMaxJamMult", "BarrelHeatGainMult", "BarrelHeatCoolingMult" })
            {
                Assert.Null(ConfigSchema.Find(name));
                Assert.Null(typeof(ArsenalConfig).GetField(name));
            }
            foreach (string member in new[] { "IntervalMult", "JamMult", "Get", "OnShot", "Clock", "AttrHeat", "AttrTime" })
                Assert.Empty(typeof(BarrelHeat).GetMember(member));
            Assert.Null(typeof(HeatSpec).GetField("Lmg"));
            // an old world file with the removed options still loads (unknown fields are ignored)
            var old = Newtonsoft.Json.JsonConvert.DeserializeObject<ArsenalConfig>("{\"EnableBarrelHeat\": true, \"BarrelHeatMaxJamMult\": 3, \"EnableBipods\": false}");
            Assert.False(old.EnableBipods);
            // and so does an old gun stack: the pre-trim heat attributes are not read by anything
            string src = File.ReadAllText(Path.Combine(BTest.AssetDir(), "..", "..", "src", "Firearms", "Client", "FirearmClient.Smoke.cs"));
            Assert.DoesNotContain("ma:heat", src);
            Assert.DoesNotContain("Attributes", src);
        }

        // ------------------------------------------------------------------ the Thompson drum

        private static JObject Asset(params string[] parts) => JObject.Parse(File.ReadAllText(Path.Combine(BTest.AssetDir(), Path.Combine(parts))));

        [Fact]
        public void DrumFitsOnlyTheThompsonAndHoldsFifty()
        {
            JObject att = (JObject)Asset("itemtypes", "attachment", "drum50.json")["attributes"]["attachment"];
            Assert.Equal("magazine", (string)att["slot"]);
            Assert.Equal(new[] { "thompson" }, att["compatibleGuns"].ToObject<string[]>());
            Assert.Equal(50, (int)Math.Floor(BTest.Gun("thompson").MagSize * (float)att["magMult"] + 1e-4f));
            Assert.Equal(1.5f, (float)att["reloadMult"], 3);
            Assert.True(AttachmentProps.FitsGun(att["compatibleGuns"].ToObject<string[]>(), "thompson"));
            Assert.False(AttachmentProps.FitsGun(att["compatibleGuns"].ToObject<string[]>(), "mp5"));
            Assert.Contains("magazine", BTest.Gun("thompson").AttachmentSlots);
        }

        [Fact]
        public void DrumHidesTheStickMagazineOfTheModel()
        {
            string[] hide = Asset("itemtypes", "attachment", "drum50.json")["attributes"]["attachment"]["hideGunElements"].ToObject<string[]>();
            string gun = File.ReadAllText(Path.Combine(BTest.AssetDir(), "shapes", "item", "gun", "thompson.json"));
            Assert.NotEmpty(hide);
            foreach (string n in hide) Assert.Contains("\"name\": \"" + n + "\"", gun.Replace("\"name\":\"", "\"name\": \""));
            // the drum shape is real size: 6.75 in (171 mm) across at 32 u = 1 m
            JArray els = (JArray)Asset("shapes", "item", "attachment", "drum50.json")["elements"];
            double y0 = double.MaxValue, y1 = double.MinValue;
            foreach (JToken e in els) if (((string)e["name"]).StartsWith("drum_body")) { y0 = Math.Min(y0, (double)e["from"][1]); y1 = Math.Max(y1, (double)e["to"][1]); }
            Assert.InRange((y1 - y0) / 32.0 * 1000, 165, 175);
        }

        [Fact]
        public void DrumHasItsRecipeAndReloadClips()
        {
            JObject r = Asset("recipes", "grid", "attachment-drum50.json");
            Assert.Contains("ingot-steel", r.ToString());
            Assert.Contains("gunpart-mechanism-steel", r.ToString());
            JObject vm = Asset("config", "viewmodel.json");
            JObject ac = (JObject)vm["guns"]["thompson"]["attachClips"]["attachment-drum50"];
            foreach (string role in new[] { "reloadEmpty", "reloadTactical" }) Assert.NotNull(vm["clips"][(string)ac[role]]);
        }


        [Fact]
        public void ServerOptionsAreInTheSchemaAndClamped()
        {
            foreach (string name in new[] { "EnableBipods", "BipodRecoilMult", "BipodSwayMult", "BipodSpreadMult" })
            {
                ConfigOption o = ConfigSchema.Find(name);
                Assert.NotNull(o);
                Assert.Equal("heavy", o.Section);
            }
            var cfg = new ArsenalConfig { BipodRecoilMult = 5f };
            ConfigSchema.Apply(cfg, "");
            Assert.Equal(1f, cfg.BipodRecoilMult);
            Assert.True(Array.IndexOf(ConfigSchema.Sections, "heavy") < Array.IndexOf(ConfigSchema.Sections, "admin"), "admin stays the last section");
            var d = new ArsenalConfig();
            Assert.Equal(BipodRules.DefaultRecoilMult, d.BipodRecoilMult);
            Assert.Equal(BipodRules.DefaultSwayMult, d.BipodSwayMult);
            Assert.Equal(BipodRules.DefaultSpreadMult, d.BipodSpreadMult);
        }
    }
}
