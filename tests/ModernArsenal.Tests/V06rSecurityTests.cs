using System;
using System.Collections.Generic;
using Vintagestory.API.Common;
using Vintagestory.API.MathTools;
using ModernArsenal.Explosives;
using ModernArsenal.Firearms.Ballistics;
using ModernArsenal.Firearms.Client;
using ModernArsenal.Firearms.Server;
using ModernArsenal.Holster;
using ModernArsenal.Launchers;
using ModernArsenal.Shared;
using Xunit;

namespace ModernArsenal.Tests
{
    /// <summary>v06r-security: the review fixes of the security stream (docs/reports/v06r-security.md).</summary>
    public class V06rSecurityTests
    {
        // ------------------------------------------------------------------ SYS-1: crater drops

        [Fact]
        public void BlockEntityBlocksDropOnceNotTwice()
        {
            // 10 signs (block entities whose GetDrops ignores the multiplier: BreakBlock always drops one) at the default 30 % chance
            var rand = new Random(1);
            float chance = BlastRules.DropChance(0.3f);
            int drops = 0;
            for (int i = 0; i < 10; i++)
            {
                bool hasEntity = true;
                BlastRules.EntityBreakMult(rand.NextDouble(), chance);   // BreakBlock: a sign drops itself whatever the multiplier
                drops++;
                if (BlastRules.RollsMergedDrop(hasEntity) && rand.NextDouble() <= chance) drops++;   // before the fix every position rolled again here
            }
            Assert.Equal(10, drops);
            Assert.False(BlastRules.RollsMergedDrop(true));
            Assert.True(BlastRules.RollsMergedDrop(false));
        }

        [Fact]
        public void BlockEntityBreakTakesTheDropChance()
        {
            Assert.Equal(1f, BlastRules.EntityBreakMult(0.1, 0.3f));
            Assert.Equal(0f, BlastRules.EntityBreakMult(0.5, 0.3f));
            Assert.Equal(0f, BlastRules.EntityBreakMult(0.0, 0f));   // ExplosionBlockDropChance 0: blocks that honour the multiplier drop nothing
            Assert.Equal(1f, BlastRules.EntityBreakMult(0.999, 1f));
        }

        // ------------------------------------------------------------------ SYS-2: stale pin

        [Fact]
        public void APinPulledOnAnotherStackIsRePinned()
        {
            Assert.Equal(GrenadePins.Outcome.Nothing, GrenadePins.Resolve(false, true, 0f));
            Assert.Equal(GrenadePins.Outcome.RePin, GrenadePins.Resolve(true, false, -100f));   // fuse long over, but the cooking grenade left the hand
            Assert.Equal(GrenadePins.Outcome.RePin, GrenadePins.Resolve(true, false, 2f));
            Assert.Equal(GrenadePins.Outcome.Explode, GrenadePins.Resolve(true, true, 0f));     // still the same grenade in the hand: as before
            Assert.Equal(GrenadePins.Outcome.DropLive, GrenadePins.Resolve(true, true, 1.5f));
        }

        [Fact]
        public void PinTrackingFollowsTheStackObject()
        {
            Item frag = Make.ItemOf("grenade-frag", "{}");
            var e = new EntityAgent { EntityId = 990001 };
            var cooking = new ItemStack(frag, 3);
            var next = new ItemStack(frag, 2);   // the next grenade stack: equal type, another object
            var slot = new DummySlot(cooking);
            GrenadePins.Track(e, cooking);
            Assert.True(GrenadePins.IsPulledStack(e, slot));
            slot.Itemstack = next;               // the cooking stack was dragged away, another grenade put in the hand
            Assert.False(GrenadePins.IsPulledStack(e, slot));
            slot.Itemstack = cooking;
            Assert.True(GrenadePins.IsPulledStack(e, slot));
            GrenadePins.Untrack(e);
            Assert.False(GrenadePins.IsPulledStack(e, slot));
        }

        // ------------------------------------------------------------------ SYS-3: flashbang rules

        [Fact]
        public void FlashbangsFollowPvpPrivilegesAndGameMode()
        {
            // the thrower's own flash: always (like frag self-damage), but never in Creative / Spectator
            Assert.True(FlashRules.AffectsPlayer(true, EnumGameMode.Survival, true, false, false));
            Assert.False(FlashRules.AffectsPlayer(true, EnumGameMode.Creative, true, true, true));
            // other players
            Assert.False(FlashRules.AffectsPlayer(false, EnumGameMode.Survival, true, false, true));    // PvP off
            Assert.False(FlashRules.AffectsPlayer(false, EnumGameMode.Survival, true, true, false));    // thrower lacks attackplayers
            Assert.False(FlashRules.AffectsPlayer(false, EnumGameMode.Spectator, true, true, true));
            Assert.False(FlashRules.AffectsPlayer(false, EnumGameMode.Creative, true, true, true));
            Assert.True(FlashRules.AffectsPlayer(false, EnumGameMode.Survival, true, true, true));
            Assert.True(FlashRules.AffectsPlayer(false, EnumGameMode.Guest, true, true, true));
            Assert.True(FlashRules.AffectsPlayer(false, EnumGameMode.Survival, false, false, false));   // not thrown by a player: PvP rules do not apply
            // mobs: attackcreatures
            Assert.False(FlashRules.AffectsMobs(true, false));
            Assert.True(FlashRules.AffectsMobs(true, true));
            Assert.True(FlashRules.AffectsMobs(false, false));
        }

        // ------------------------------------------------------------------ SRV-1: Seq window

        [Fact]
        public void APoisonedSeqIsNeitherAcceptedNorStored()
        {
            Assert.False(ShotSeq.Accept(0, int.MaxValue));
            Assert.False(ShotSeq.Accept(0, -5));
            Assert.False(ShotSeq.Accept(0, ShotSeq.Window + 1));
            Assert.True(ShotSeq.Accept(0, ShotSeq.Window));
            Assert.False(ShotSeq.Accept(500, 500));   // replay
            Assert.False(ShotSeq.Accept(500, 499));   // behind
            Assert.True(ShotSeq.Accept(500, 501));
            // a gun poisoned before the fix (ma:seq = int.MaxValue) reads as 0: an honest client's next shot is accepted again
            Assert.True(ShotSeq.Accept(int.MaxValue, 1));
            Assert.Equal(0, ShotSeq.ClientBase(int.MaxValue, int.MaxValue));
            // the end of the range wraps instead of overflowing
            Assert.Equal(0, ShotSeq.Next(ShotSeq.Modulus - 1));
            Assert.True(ShotSeq.Accept(ShotSeq.Modulus - 1, 0));
        }

        [Fact]
        public void ForgedPacketsCannotBrickAGun()
        {
            // server state of one gun; an attacker floods it with the largest Seq it can still get stored, then hands the gun on
            int stored = 0;
            for (int i = 0; i < 5000; i++)
            {
                int forged = ShotSeq.Next(stored) + ShotSeq.Window - 1;
                if (ShotSeq.Accept(stored, int.MaxValue)) stored = int.MaxValue;   // the old one-packet poison: refused
                if (ShotSeq.Accept(stored, forged % ShotSeq.Modulus)) stored = forged % ShotSeq.Modulus;
            }
            Assert.InRange(stored, 0, ShotSeq.Modulus - 1);
            // an honest client that used other guns this session (counter far away) picks the gun up and fires a full-auto burst at high ping
            int counter = 123456;
            counter = ShotSeq.ClientBase(counter, stored);   // Equip
            int lastAccepted = stored;
            var inFlight = new List<int>();
            for (int shot = 0; shot < 40; shot++) inFlight.Add(counter = ShotSeq.Next(ShotSeq.ClientBase(counter, stored)));   // the stack sync lags: stored is stale
            foreach (int s in inFlight)
            {
                Assert.True(ShotSeq.Accept(lastAccepted, s));
                lastAccepted = s;
            }
        }

        [Fact]
        public void ClientCounterKeepsInFlightShotsAndRestartsWhenFarAway()
        {
            Assert.Equal(110, ShotSeq.ClientBase(110, 100));                       // 10 shots in flight: never re-use one
            Assert.Equal(100, ShotSeq.ClientBase(90, 100));                        // behind the gun (another client fired it): jump up
            Assert.Equal(100, ShotSeq.ClientBase(100 + ShotSeq.Window, 100));      // out of the window: restart from the gun
            Assert.Equal(100 + ShotSeq.Window - 1, ShotSeq.ClientBase(100 + ShotSeq.Window - 1, 100));
        }

        // ------------------------------------------------------------------ BAL-7: server-owned seed

        [Fact]
        public void TheSeedIgnoresTheClientSeq()
        {
            ItemStack gun = Make.Gun("sec-seed", "{\"category\":\"rifle\"}");
            int s0 = ShotSeq.PeekSeed(gun, 77);
            // a modified client trying Seq after Seq gets the same seed: the Seq is no input any more
            Assert.Equal(s0, ShotSeq.PeekSeed(gun, 77));
            ShotSeq.CommitShot(gun, new Random(5));
            Assert.NotEqual(0, ShotSeq.GetSalt(gun));   // the first shot gives the gun its salt
            Assert.Equal(1, ShotSeq.GetIndex(gun));
            int s1 = ShotSeq.PeekSeed(gun, 77);
            Assert.NotEqual(s0, s1);
            Assert.NotEqual(BallisticRng.ShotSeed(77, 7, 1), BallisticRng.ShotSeed(77, 8, 1));   // the salt matters
            Assert.NotEqual(BallisticRng.ShotSeed(77, 7, 1), BallisticRng.ShotSeed(77, 7, 2));   // the index matters
        }

        [Fact]
        public void TheClientPredictsTheSeedThroughABurst()
        {
            // server and client views of one gun; the client fires 12 shots before the first stack sync arrives
            ItemStack server = Make.Gun("sec-burst", "{\"category\":\"rifle\"}");
            ShotSeq.CommitShot(server, new Random(9));   // an older shot: the gun has its salt and index 1
            ItemStack synced = server.Clone();           // what the client last received
            var predicted = new List<int>();
            for (int k = 0; k < 12; k++)
                predicted.Add(BallisticRng.ShotSeed(5, ShotSeq.GetSalt(synced), ShotSeq.PredictIndex(ShotSeq.GetIndex(synced), k)));   // k shots unacknowledged
            for (int k = 0; k < 12; k++)
            {
                Assert.Equal(predicted[k], ShotSeq.PeekSeed(server, 5));
                ShotSeq.CommitShot(server, new Random(k));
            }
        }

        // ------------------------------------------------------------------ SRV-2: server-derived pellets

        private static double HalfAngleR870(int pellets) => ShotPattern.HalfAngleDeg(0.75, 1, pellets);

        [Fact]
        public void TheClientPelletsMatchTheServerBitForBit()
        {
            var rand = new Random(3);
            for (int trial = 0; trial < 50; trial++)
            {
                int pellets = trial % 2 == 0 ? 9 : 27;
                double baseDeg = HalfAngleR870(pellets);
                double adsW = rand.NextDouble();
                ShotPattern.Mix(adsW, 1.2, baseDeg, out double pointing, out double patternDeg);
                Vec3d aim = AimMath.Forward((float)(rand.NextDouble() - 0.5), (float)(rand.NextDouble() * 6));
                int seed = BallisticRng.ShotSeed(42, rand.Next(), trial);

                // client (FirearmClient.PredictDirs, review-2026-12): what it simulates and what it sends
                float cone = (float)pointing, claim = (float)patternDeg;
                float[] raw = ShotSpread.Wire(FirearmClient.PredictDirs(aim, cone, claim, seed, pellets, out float[] sent));
                Assert.Equal(3, sent.Length);   // only the un-spread aim line travels

                // server: ParseAim (normalised float triplet), ClampCone, ClampClaim, the same seeded shot
                Vec3d c = ShotSpread.ParseAim(sent);
                double usedCone = ShotSpread.ClampCone(cone, 0.1, 50);   // an honest cone above the floor is kept
                double used = ShotPattern.ClampClaim(claim, baseDeg, true);   // the server saw ADS (or it just ended): any honest blend is kept
                Assert.Equal((double)claim, used);
                Assert.Equal((double)cone, usedCone);
                float[] wire = ShotSpread.Wire(ShotSpread.ShotDirs(c, usedCone, used, seed, pellets));
                Assert.Equal(raw, wire);
            }
        }

        [Fact]
        public void StackedPelletsCannotBeSent()
        {
            // whatever pellet directions a modified client sends, the server places the pellets from the seed around the centre line
            double baseDeg = HalfAngleR870(9);
            Vec3d centre = new Vec3d(0, 0, 1);
            Vec3d[] a = ShotPattern.SeededPellets(centre, ShotPattern.ClampClaim(0.0001f, baseDeg, true), 1234, 9);
            Vec3d[] b = ShotPattern.SeededPellets(centre, baseDeg, 1234, 9);
            for (int i = 0; i < 9; i++) Assert.Equal(b[i].X, a[i].X, 12);   // a too-small claim is raised to the real pattern
            // at the hip the claim must be the hip pattern
            Assert.Equal(baseDeg * ShotPattern.HipPatternMult, ShotPattern.ClampClaim((float)baseDeg, baseDeg, false), 9);
            Assert.Equal(baseDeg * ShotPattern.HipPatternMult, ShotPattern.ClampClaim(float.NaN, baseDeg, true), 9);
            Assert.Equal(baseDeg * ShotPattern.HipPatternMult, ShotPattern.ClampClaim(1000f, baseDeg, true), 9);
            // the seeded pattern really spreads: RMS angle like an honest shell (centre-heavy, radial exponent 0.65)
            double ss = 0; int n = 0;
            for (int seed = 0; seed < 200; seed++)
                foreach (Vec3d d in ShotPattern.SeededPellets(centre, baseDeg, seed, 9)) { double ang = AimMath.AngleDeg(d, centre); ss += ang * ang; n++; }
            double rms = Math.Sqrt(ss / n);
            Assert.InRange(rms / baseDeg, 0.5, 0.75);
        }

        // ------------------------------------------------------------------ SRV-3: holster lockout per stack

        [Fact]
        public void TheServerDrawLockoutHoldsOnlyTheDrawnStack()
        {
            ItemStack rifle = Make.Gun("sec-rifle", "{\"category\":\"rifle\"}");
            ItemStack pistol = Make.Gun("sec-pistol", "{\"category\":\"pistol\"}");
            HolsterHooks.SetServerDraw("sec-uid", 1800, rifle);
            Assert.True(HolsterHooks.ServerDrawing("sec-uid", 1200, rifle));
            Assert.False(HolsterHooks.ServerDrawing("sec-uid", 1200, pistol));   // scrolled to another gun: it fires at once (the client lets it)
            Assert.False(HolsterHooks.ServerDrawing("sec-uid", 1750, rifle));    // tolerance
            HolsterHooks.ClearServer("sec-uid");
            Assert.False(HolsterHooks.ServerDrawing("sec-uid", 1200, rifle));
        }

        [Fact]
        public void TheClientDrawLockoutIsBoundToTheDrawnSlot()
        {
            lock (typeof(HolsterHooks))
            {
                HolsterHooks.ResetClient();
                ItemStack before = Make.Gun("sec-a", "{\"category\":\"rifle\"}");
                ItemStack drawn = Make.Gun("sec-b", "{\"category\":\"rifle\"}");
                ItemStack other = Make.Gun("sec-c", "{\"category\":\"pistol\"}");
                HolsterHooks.SetClientDraw(0.8f, before, 1000, 3);
                Assert.Equal(0f, HolsterHooks.TakeClientDraw(other, 1050, 5));   // another slot: not the drawn gun
                Assert.Equal(0.8f, HolsterHooks.TakeClientDraw(drawn, 1100, 3), 3);
                Assert.Equal(0f, HolsterHooks.TakeClientDraw(other, 1200, 5));
                // scrolled back to the drawn gun before its draw is over: the rest of it, as the server still holds that stack
                Assert.Equal(0.5f, HolsterHooks.TakeClientDraw(drawn.Clone(), 1400, 3), 3);
                Assert.Equal(0f, HolsterHooks.TakeClientDraw(drawn, 2000, 3));
                HolsterHooks.ResetClient();
            }
        }

        // ------------------------------------------------------------------ SRV-4: effective mag size for the spent cases

        [Fact]
        public void SpentCasesUseTheEffectiveMagSize()
        {
            // sw27 with GunOverrides magSize 8: 8 loaded, one fired -> 7 loaded, one empty chamber
            ItemStack gun = Make.Gun("sec-sw27", "{\"category\":\"pistol\",\"caliber\":\"357\",\"action\":\"revolver\",\"magSize\":6,\"reloadType\":\"revolver\"}");
            GunStackUtil.SetAmmo(gun, 7);
            GunActions.AddSpent(gun, "fmj", 0, 6);   // the JSON size (the bug): no room, the case is lost
            Assert.Equal(0, GunActions.SpentCount(gun, 6));
            GunActions.AddSpent(gun, "fmj", 0, 8);   // the effective size: the case stays in its chamber
            Assert.Equal(1, GunActions.SpentCount(gun, 8));
            Assert.Single(GunActions.TakeSpent(gun, 8));
        }

        // ------------------------------------------------------------------ SYS-4: M203 off

        [Fact]
        public void TakingTheLauncherOffResetsTheFireMode()
        {
            string[] m4 = { "auto", "burst", "semi" };
            Assert.Equal("gl", GlModes.ModeAt(m4, 3, true));
            Assert.Equal(0, GlModes.ModeAfterGlChange(3, true, false));
            Assert.Equal(0, GlModes.ModeAfterGlChange(2, true, false));   // the lead's decision: the first (default) mode, whatever was selected
            Assert.Equal(2, GlModes.ModeAfterGlChange(2, false, true));   // fitting it keeps the mode
            Assert.Equal(2, GlModes.ModeAfterGlChange(2, false, false));
        }

        // ------------------------------------------------------------------ BAL-8: bayonet multipliers

        [Fact]
        public void TheBayonetTakesGlobalAndBossMultipliers()
        {
            Assert.Equal(2f, BayonetRules.Damage(4f, 1f, 1f, false, 1f, 1f, 0.5f), 3);    // BossDamageMult 0.5 on a boss
            Assert.Equal(8f, BayonetRules.Damage(4f, 1f, 1f, false, 1f, 2f, 1f), 3);      // GlobalDamageMult 2
            Assert.Equal(6f, BayonetRules.Damage(4f, 1f, 1f, true, 1.5f, 2f, 0.5f), 3);   // all together
            Assert.Equal(4f, BayonetRules.Damage(4f, 1f, 1f, false, 1f, float.NaN, -1f), 3);
        }
    }
}
