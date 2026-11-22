using System;
using System.IO;
using ModernArsenal.Holster;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using Vintagestory.API.MathTools;
using Xunit;

namespace ModernArsenal.Tests
{
    /// <summary>v06-holster: the smart-swap rules of the holster key, the gun bag slot rules and the body placement math.</summary>
    public class HolsterRulesTests
    {
        private static HolsterState S(HeldKind held, bool sling = true, bool holster = true, bool slingGun = false, bool holsterGun = false, bool free = true, bool busy = false)
            => new HolsterState { Held = held, HasSling = sling, HasHolster = holster, SlingHasGun = slingGun, HolsterHasGun = holsterGun, FreeSlotForHeld = free, HeldBusy = busy };

        private static void Expect(HolsterPlan p, HolsterPlace stow, HolsterPlace draw, bool swap = false)
        {
            Assert.Equal(HolsterOutcome.Done, p.Outcome);
            Assert.Equal(stow, p.StowTo);
            Assert.Equal(draw, p.DrawFrom);
            Assert.Equal(swap, p.Swap);
        }

        [Fact]
        public void NoGear_PassesTheKeyThrough()
        {
            foreach (HeldKind h in Enum.GetValues(typeof(HeldKind)))
                Assert.Equal(HolsterOutcome.PassThrough, HolsterRules.Plan(S(h, sling: false, holster: false, free: true)).Outcome);
        }

        [Fact]
        public void LongGun_GoesOnSling_AndThePistolComesOut()
        {
            Expect(HolsterRules.Plan(S(HeldKind.LongGun, holsterGun: true)), HolsterPlace.Sling, HolsterPlace.Holster);
            Expect(HolsterRules.Plan(S(HeldKind.LongGun, holsterGun: false)), HolsterPlace.Sling, HolsterPlace.None);   // just sling it
            Expect(HolsterRules.Plan(S(HeldKind.LongGun, holster: false)), HolsterPlace.Sling, HolsterPlace.None);
        }

        [Fact]
        public void Pistol_GoesIntoHolster_AndTheLongGunComesOut()
        {
            Expect(HolsterRules.Plan(S(HeldKind.Pistol, slingGun: true)), HolsterPlace.Holster, HolsterPlace.Sling);
            Expect(HolsterRules.Plan(S(HeldKind.Pistol)), HolsterPlace.Holster, HolsterPlace.None);
        }

        [Fact]
        public void PressingAgain_SwapsBetweenLongGunAndPistol()
        {
            // long gun in hand, pistol holstered -> long gun slung, pistol in hand
            HolsterPlan a = HolsterRules.Plan(S(HeldKind.LongGun, holsterGun: true));
            Expect(a, HolsterPlace.Sling, HolsterPlace.Holster);
            // next press: pistol in hand, long gun slung, holster now empty -> pistol holstered, long gun drawn
            Expect(HolsterRules.Plan(S(HeldKind.Pistol, slingGun: true, holsterGun: false)), HolsterPlace.Holster, HolsterPlace.Sling);
        }

        [Fact]
        public void FullSlingOrHolster_SwapsTheGuns()
        {
            Expect(HolsterRules.Plan(S(HeldKind.LongGun, slingGun: true, holsterGun: true)), HolsterPlace.Sling, HolsterPlace.Sling, swap: true);
            Expect(HolsterRules.Plan(S(HeldKind.Pistol, slingGun: true, holsterGun: true)), HolsterPlace.Holster, HolsterPlace.Holster, swap: true);
        }

        [Fact]
        public void EmptyHand_DrawsTheLongGunFirst_ElseThePistol()
        {
            Expect(HolsterRules.Plan(S(HeldKind.Empty, slingGun: true, holsterGun: true)), HolsterPlace.None, HolsterPlace.Sling);
            Expect(HolsterRules.Plan(S(HeldKind.Empty, slingGun: false, holsterGun: true)), HolsterPlace.None, HolsterPlace.Holster);
            Expect(HolsterRules.Plan(S(HeldKind.Empty, free: false, slingGun: true)), HolsterPlace.None, HolsterPlace.Sling);   // nothing to move away
        }

        [Fact]
        public void OtherItem_MovesToAFreeSlot_AndTheGunComesOut()
        {
            Expect(HolsterRules.Plan(S(HeldKind.Other, slingGun: true)), HolsterPlace.FreeSlot, HolsterPlace.Sling);
            Expect(HolsterRules.Plan(S(HeldKind.Other, holsterGun: true)), HolsterPlace.FreeSlot, HolsterPlace.Holster);
        }

        [Fact]
        public void GunWithoutItsGear_IsTreatedLikeAnyOtherItem()
        {
            // a long gun but only a holster: the long gun moves to a free slot and the pistol comes out
            Expect(HolsterRules.Plan(S(HeldKind.LongGun, sling: false, holsterGun: true)), HolsterPlace.FreeSlot, HolsterPlace.Holster);
            // a pistol but only a sling
            Expect(HolsterRules.Plan(S(HeldKind.Pistol, holster: false, slingGun: true)), HolsterPlace.FreeSlot, HolsterPlace.Sling);
        }

        [Fact]
        public void NothingFits_FailsSoftly()
        {
            HolsterPlan p = HolsterRules.Plan(S(HeldKind.Other, slingGun: true, free: false));
            Assert.Equal(HolsterOutcome.Fail, p.Outcome);
            Assert.Equal(HolsterFail.NoRoom, p.Fail);
            p = HolsterRules.Plan(S(HeldKind.Other));
            Assert.Equal(HolsterFail.NothingToDraw, p.Fail);
            p = HolsterRules.Plan(S(HeldKind.Empty));
            Assert.Equal(HolsterFail.NothingToDraw, p.Fail);
            p = HolsterRules.Plan(S(HeldKind.LongGun, sling: false, holsterGun: false));
            Assert.Equal(HolsterFail.NothingToDraw, p.Fail);
        }

        [Fact]
        public void ItemInUse_IsNeverYanked()
        {
            HolsterPlan p = HolsterRules.Plan(S(HeldKind.Other, slingGun: true, busy: true));
            Assert.Equal(HolsterOutcome.Fail, p.Outcome);
            Assert.Equal(HolsterFail.Busy, p.Fail);
            // without gear the key is still not ours
            Assert.Equal(HolsterOutcome.PassThrough, HolsterRules.Plan(S(HeldKind.Other, sling: false, holster: false, busy: true)).Outcome);
        }

        [Fact]
        public void DrawTimes()
        {
            Assert.Equal(0.4f, HolsterRules.DrawSeconds(HolsterRules.Plan(S(HeldKind.LongGun, holsterGun: true)), 1f), 3);
            Assert.Equal(0.8f, HolsterRules.DrawSeconds(HolsterRules.Plan(S(HeldKind.Pistol, slingGun: true)), 1f), 3);
            Assert.Equal(0.8f, HolsterRules.DrawSeconds(HolsterRules.Plan(S(HeldKind.LongGun, slingGun: true)), 1f), 3);   // long gun swap
            Assert.Equal(0f, HolsterRules.DrawSeconds(HolsterRules.Plan(S(HeldKind.LongGun)), 1f), 3);                      // stow only
            Assert.Equal(1.6f, HolsterRules.DrawSeconds(HolsterRules.Plan(S(HeldKind.Empty, slingGun: true)), 2f), 3);
            Assert.Equal(4.0f, HolsterRules.DrawSeconds(HolsterRules.Plan(S(HeldKind.Empty, slingGun: true)), 99f), 3);   // clamped to x5
            Assert.Equal(0f, HolsterRules.DrawSeconds(HolsterRules.Plan(S(HeldKind.Empty, slingGun: true)), -1f), 3);
            Assert.Equal(0.8f, HolsterRules.DrawSeconds(HolsterRules.Plan(S(HeldKind.Empty, slingGun: true)), float.NaN), 3);
        }

        [Fact]
        public void Categories_EverythingButPistolsIsLong()
        {
            Assert.Equal(HeldKind.Pistol, HolsterRules.KindOfCategory("pistol"));
            Assert.Equal(HeldKind.Pistol, HolsterRules.KindOfCategory(" Pistol "));
            foreach (string c in new[] { "rifle", "smg", "shotgun", "sniper", "lmg", "launcher", "battle", "grenadelauncher", "future-thing" })
                Assert.Equal(HeldKind.LongGun, HolsterRules.KindOfCategory(c));
            Assert.Equal(HeldKind.Other, HolsterRules.KindOfCategory(null));
        }

        [Fact]
        public void GunBagSlots_AcceptOnlyTheirRole()
        {
            // sling: slot 0 long guns only; pouch ammo + grenades
            Assert.True(GunBagRules.Accepts(GunBagKind.Sling, true, true, GearItemClass.LongGun));
            Assert.False(GunBagRules.Accepts(GunBagKind.Sling, true, true, GearItemClass.Pistol));
            Assert.False(GunBagRules.Accepts(GunBagKind.Sling, true, true, GearItemClass.Ammo));
            Assert.True(GunBagRules.Accepts(GunBagKind.Sling, true, false, GearItemClass.Ammo));
            Assert.True(GunBagRules.Accepts(GunBagKind.Sling, true, false, GearItemClass.Grenade));
            Assert.False(GunBagRules.Accepts(GunBagKind.Sling, true, false, GearItemClass.LongGun));
            Assert.False(GunBagRules.Accepts(GunBagKind.Sling, true, false, GearItemClass.Other));
            // holster: slot 0 pistols only; pouch ammo only
            Assert.True(GunBagRules.Accepts(GunBagKind.Holster, false, true, GearItemClass.Pistol));
            Assert.False(GunBagRules.Accepts(GunBagKind.Holster, false, true, GearItemClass.LongGun));
            Assert.True(GunBagRules.Accepts(GunBagKind.Holster, false, false, GearItemClass.Ammo));
            Assert.False(GunBagRules.Accepts(GunBagKind.Holster, false, false, GearItemClass.Grenade));
            Assert.False(GunBagRules.Accepts(GunBagKind.Holster, false, false, GearItemClass.Pistol));
        }

        // ---------------------------------------------------------------- placement math

        [Fact]
        public void LocalMatrix_IsARotationScaleAndPutsTheRefPointAtPos()
        {
            float[] m = HolsterPlacement.LocalMatrix(new[] { 1.5f, -0.4f, 2f }, new[] { 0f, 0.766f, -0.643f }, new[] { 0f, 0.643f, 0.766f }, 0.64f, new double[] { 0.8, 0.25, 0.5 });
            Vec3d at = HolsterPlacement.Transform(m, 0.8, 0.25, 0.5);
            Assert.Equal(1.5 / 16, at.X, 5);
            Assert.Equal(-0.4 / 16, at.Y, 5);
            Assert.Equal(2.0 / 16, at.Z, 5);
            // columns: orthogonal, length = scale, right handed (det > 0)
            double[] c0 = { m[0], m[1], m[2] }, c1 = { m[4], m[5], m[6] }, c2 = { m[8], m[9], m[10] };
            Assert.Equal(0.64, Len(c0), 4); Assert.Equal(0.64, Len(c1), 4); Assert.Equal(0.64, Len(c2), 4);
            Assert.Equal(0, Dot(c0, c1), 4); Assert.Equal(0, Dot(c0, c2), 4); Assert.Equal(0, Dot(c1, c2), 4);
            Assert.True(Dot(Cross(c0, c1), c2) > 0);
            // the muzzle (+X) points along the barrel direction
            Assert.True(c0[1] > 0 && c0[2] < 0);
        }

        [Fact]
        public void LocalMatrix_SurvivesDegenerateInput()
        {
            float[] m = HolsterPlacement.LocalMatrix(null, new[] { 0f, 1f, 0f }, new[] { 0f, 1f, 0f }, 1f, null);   // up parallel to the barrel
            foreach (float v in m) Assert.False(float.IsNaN(v));
            m = HolsterPlacement.LocalMatrix(new[] { 0f, 0f, 0f }, new[] { 0f, 0f, 0f }, null, 1f, new double[] { 0, 0, 0 });
            foreach (float v in m) Assert.False(float.IsNaN(v));
        }

        [Fact]
        public void RefPoint_LongGunCentre_PistolRearTop()
        {
            double[] b = { 0, -0.1, 0.4, 1.7, 0.6, 0.6 };
            double[] l = HolsterPlacement.RefPoint(b, false), p = HolsterPlacement.RefPoint(b, true);
            Assert.Equal(0.85, l[0], 6); Assert.Equal(0.25, l[1], 6); Assert.Equal(0.5, l[2], 6);
            Assert.Equal(0, p[0], 6); Assert.Equal(0.6, p[1], 6); Assert.Equal(0.5, p[2], 6);
            double[] bounds = HolsterPlacement.Bounds(new float[] { 1, 2, 3, -1, 5, 0 }, 2);
            Assert.Equal(new double[] { -1, 2, 0, 1, 5, 3 }, bounds);
            Assert.Null(HolsterPlacement.Bounds(null, 0));
        }

        // ---------------------------------------------------------------- data guards (generated assets vs. the vanilla seraph)

        private static readonly string VsAssets = Environment.GetEnvironmentVariable("VS_ASSETS") ?? @"G:\Games\Vintagestory\assets";

        private static string ModAssets([System.Runtime.CompilerServices.CallerFilePath] string here = "")
            => Path.GetFullPath(Path.Combine(Path.GetDirectoryName(here), "..", "..", "ModernArsenal", "assets", "modernarsenal"));

        [Fact]
        public void HipAttachmentPointPatch_TargetsTheLowerTorso_AndBackExists()
        {
            JObject seraph = JObject.Parse(File.ReadAllText(Path.Combine(VsAssets, "game", "shapes", "entity", "humanoid", "seraph-faceless.json")));
            JArray patch = JArray.Parse(File.ReadAllText(Path.Combine(ModAssets(), "patches", "holster-attachpoint.json")));
            string ptr = (string)patch[0]["path"];
            Assert.Equal("/elements/0/children/0/attachmentpoints", ptr);
            JToken lower = seraph["elements"][0]["children"][0];
            Assert.Equal("LowerTorso", (string)lower["name"]);
            Assert.Null(lower["attachmentpoints"]);   // "add" creates it: vanilla has none there (otherwise the patch would replace them)
            JToken upper = lower["children"][0];
            Assert.Equal("UpperTorso", (string)upper["name"]);
            Assert.Contains(upper["attachmentpoints"], ap => (string)ap["code"] == "Back");
        }

        [Fact]
        public void PlacementConfig_Parses()
        {
            var p = JsonConvert.DeserializeObject<HolsterPlacement>(File.ReadAllText(Path.Combine(ModAssets(), "config", "holster.json")));
            Assert.Equal("Back", p.Sling.AttachPoint);
            Assert.Equal("MaHolster", p.Holster.AttachPoint);
            Assert.Equal(3, p.Sling.Barrel.Length);
            Assert.Equal(3, p.Holster.HolsterRef.Length);
            Assert.True(p.Holster.HolsterScale > 0.3f && p.Holster.HolsterScale < 2f);
        }

        private static double Len(double[] a) => Math.Sqrt(Dot(a, a));
        private static double Dot(double[] a, double[] b) => a[0] * b[0] + a[1] * b[1] + a[2] * b[2];
        private static double[] Cross(double[] a, double[] b) => new[] { a[1] * b[2] - a[2] * b[1], a[2] * b[0] - a[0] * b[2], a[0] * b[1] - a[1] * b[0] };
    }
}
