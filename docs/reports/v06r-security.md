# v0.6 review fixes: security stream (`v06r-security`)

Branch `v06r-security` from main @ c8245da. Findings from `review/SYS.md`, `SRV.md` and `BAL.md`, as corrected by the verifiers in `verify-V1.md` and `verify-V3.md`. Every code hook carries `// v06r-security`.

Tests: `tests/ModernArsenal.Tests/V06rSecurityTests.cs` (17 new facts; the suite is 490/490 green).

## SYS-1: crater drop duplication

**Change:** `Explosives/BlockDestruction.cs`, `BlastRules.cs`.
- A destroyed block that has a block entity still goes through the vanilla `BreakBlock`. That keeps the entity clean-up and lets containers spill.
- That break now takes the drop roll itself: multiplier 1 when `ExplosionBlockDropChance` succeeds, else 0 (`BlastRules.EntityBreakMult`).
- `SpawnDrops` skips these positions (`BlastRules.RollsMergedDrop`), so every destroyed block has exactly one drop path.
- Signs, torches, beds and chests ignore the multiplier, so they still drop once. They no longer drop twice.
- Blocks that honour the multiplier drop with the configured chance, as before.

**Test:**
- `BlockEntityBlocksDropOnceNotTwice`: 10 signs give exactly 10 drops. Before the fix they gave 10 plus a 30 % roll each.
- `BlockEntityBreakTakesTheDropChance`.

**Remaining:** signs and torches still drop at `ExplosionBlockDropChance: 0`. This is the vanilla `GetDrops` behaviour for those blocks. It is no longer a duplication. Skipping the vanilla break would be the only way around it, and the verifier advised against that.

## SYS-2: stale grenade pin (lead decision: re-pin safely)

**Change:** new `Explosives/GrenadePins.cs`; hooks in `MAItemGrenade.cs` and `ExplosivesModule.cs`.
- When the pin is pulled, the server remembers which `ItemStack` object it was pulled on. Server stacks keep their identity through use steps, and whole-stack moves move the same object (see `API_NOTES.md`).
- A step, stop, cancel, stale resolve or disconnect acts only while that same stack is still in the active slot. In every other case the pin is put back silently: nothing explodes, nothing drops, and the flag is cleared.
- A 250 ms server tick re-pins at once a grenade that left the hand. The tick only looks at players with a pulled pin, so it usually iterates nothing.
  - Typical case: the grenade is dragged into the backpack with the inventory open, which cancels on the client only.
  - Without the tick, a grenade moved out and back into the same slot would still count as cooking.
- Unchanged:
  - A grenade that stays in the hand still explodes at the end of the fuse.
  - It still drops live on a slot change, a drop (Q) or death. Vanilla sends those cancels before the slot changes.

**Test:** `APinPulledOnAnotherStackIsRePinned` (the outcome rules) and `PinTrackingFollowsTheStackObject` (stack identity, not type).

## SYS-3: flashbangs follow PvP, privileges and game mode

**Change:** `Explosives/Flashbang.cs` (`FlashRules`); `GrenadeProps.Detonate` passes the thrower's uid.
- **Other players** are flashed only when all of these hold:
  - `AllowPvP` is on;
  - the thrower has `attackplayers` (an offline thrower is resolved through `PlayerByUid`);
  - the target is not in Creative or Spectator mode.
- **The thrower** is still flashed by their own flashbang, like frag self-damage, except in Creative or Spectator mode.
- **Mobs** are stunned only when the thrower has `attackcreatures`. Flashbangs that no player threw are unchanged.

**Test:** `FlashbangsFollowPvpPrivilegesAndGameMode` (the full matrix).

## SRV-1 + BAL-7 + SRV-2: one design for the shot protocol

The three findings share one root cause: the client chose a number the server trusted. Fixing them separately did not work:
- A Seq window alone still lets a client grind its seed over the window.
- A salt the client must know, to predict, does not stop grinding while the client picks the Seq.
- Seeded pellets need a seed the client cannot pick.

So the three are fixed together: **the Seq is only an ordering and acknowledgement number, and the server owns every random input.**

### 1. Seq window (SRV-1)
Code: `Shared/ShotSeq.cs`, `FirearmServer.HandleFire`, `FirearmClient.Seq.cs`.

**Range:**
- `Seq` and `ma:seq` live in [0, 2^30) and compare modulo that range, so no counter can overflow.

**Server:**
- It processes (and stores) a packet only when its Seq is 1 to `Window` (1024) ahead of the gun's `ma:seq`. Everything else is dropped unstored, exactly like a replay before the fix.
- A rejected but in-window packet still stores its Seq, so the client's ammo resync is unchanged.
- One forged packet can no longer push `ma:seq` to int.MaxValue. Flooding in-window packets moves `ma:seq` by at most 1024 per packet and wraps harmlessly. Nothing can push it out of the range.
- An `ma:seq` outside the range (a gun poisoned before this fix) reads as 0 on both sides and is reset to 0 at its next shot. Already-bricked guns work again.

**Client:**
- It counts on from its own counter while that counter is less than one window ahead of the gun (shots in flight are never re-used). Otherwise it counts on from the gun's `ma:seq`: when it is behind, when it is far ahead, or after the shared counter came from another gun.
- This replaces `Math.Max(seqCounter, ma:seq)`, which was what carried the poison into every later session.
- A per-gun memory of the last Seq sent (keyed by the gun's salt, at most 64 entries) covers a gun drawn again before its stack sync arrived.

**Honest gaps:** shots in flight (at 900 rpm and 1 s ping, about 15) plus the few packets dropped before the check by slot races. The window of 1024 leaves a wide margin.

### 2. Server-owned seed (BAL-7)
Code: `BallisticRng.ShotSeed(shooterId, salt, index)`, `ShotSeq.PeekSeed` / `CommitShot`.

**Inputs:**
- `ma:salt`: a per-gun salt drawn by the server's RNG (from the gun's first shot).
- `ma:shotn`: the gun's shot index, counted by the server (+1 per accepted shot, rifle and M203 alike).

**What uses the seed:** the penetration, ricochet and deflection rolls, the shotgun pattern (below) and the 40 mm arming distance. None of them depends on the client's Seq any more, so grinding Seq values does nothing.

**Client prediction:**
- The client computes the same seed: the salt as synced, and the index as `index last synced + my unacknowledged shots` (`ShotSeq.PredictIndex` with the pending list).
- The pending list already holds exactly the shots the server has not counted yet, so the prediction is exact through full-auto bursts and any ping up to the client's 2 s pending timeout.
- Rejected shots leave pending through the reject event and do not advance the index, so the prediction is exact again once that event has arrived.

**Remaining:**
- The client can predict its next shot's rolls; prediction requires that. It cannot choose them: skipping a bad roll costs a real round, fired with its sound and noise.
- An M203 round in flight (the GL keeps no pending entry) and a reject in flight can each shift the predicted index by one for the next few shots, until the stack sync arrives. The flight is then mispredicted, and the existing `ShotResultPacket` corrects the drawing.
- A brand-new gun has no salt until its first shot. Shots fired before that first sync arrives are mispredicted the same way, once per gun.

### 3. Server-derived pellets (SRV-2)
Code: `ShotPattern.Seeded`, `ClampClaim`, `AimMath.ConeDir`; `FirePacket.Pattern`; the server in `HandleFire` and `HandleGlFire`; the client in `FireOne` and `FireGl` through `FirearmClient.SeedPattern`.

**What the client sends:** for a patterned shell (2 or more pellets and a real `patternInPerYd`: R870, SPAS-12, Win 21, M79 and M203 M576), only the shell's centre line and the pattern half angle it used.

**Pellet placement:** both sides place every pellet from the shot seed. The distribution is the same centre-heavy one as before (radial exponent 0.65). It uses RNG event −7 and channels 8 and 9, which the flight never uses.

**Server validation:**
- The centre is checked like a single bullet: the aim-lag limit and the tripod arc.
- The claimed pattern must be at least the gun's ADS pattern while the server saw ADS, or within 500 ms after ADS ended (`AdsPatternGraceMs`, the ADS-out blend). Otherwise it must be the hip pattern (3.5x).
- The claim is capped at the hip pattern. An honest claim is kept exactly as sent.

**Effect:**
- A modified client can no longer place pellets at all. Stacking pellets and one outlier, or any other placement, is impossible.
- The client simulates exactly what the server derives: same floats, same normalisation, same seed. The test proves it bit for bit, through `WireFloats` (50 random shells).
- Shotgun FirePackets also shrink: 12 bytes instead of 9 × 12 (00 buck) or 27 × 12 (#4 buck).

**Multi-pellet loads without a pattern:** none exist in the data today. They keep the old spread check and now must send every pellet. A short packet is re-placed by the server.

**Tests:**
- `APoisonedSeqIsNeitherAcceptedNorStored`.
- `ForgedPacketsCannotBrickAGun`: a 5000-packet flood, then an honest 40-shot burst with a stale stack, all accepted.
- `ClientCounterKeepsInFlightShotsAndRestartsWhenFarAway`.
- `TheSeedIgnoresTheClientSeq`.
- `TheClientPredictsTheSeedThroughABurst`: 12 shots before the first sync.
- `TheClientPelletsMatchTheServerBitForBit`.
- `StackedPelletsCannotBeSent`: clamps, plus the RMS of the seeded pattern at 0.5 to 0.75 of the half angle.

**Compatibility:**
- The packet has a new field, and the seed and Seq rules changed on both sides. Client and server must run this version, which VS already enforces for mods with code.
- Old saves keep working: missing `ma:salt` and `ma:shotn` read as 0, and a poisoned `ma:seq` reads as 0.

## SRV-3: the holster draw lockout holds only the drawn stack

**Change:** `Holster/HolsterHooks.cs`, `HolsterServer.cs`, `HolsterClient.cs`, and the 3 server call sites (fire, M203, bayonet).
- **Server:** it remembers the drawn `ItemStack` with the end time. `ServerDrawing` holds only that object, so a pistol scrolled to right after a rifle draw fires at once.
- **Client:**
  - The draw is tied to the hotbar slot it lands in. Another slot never takes it.
  - The drawn gun is remembered by slot and item id, because client stacks are replaced by syncs.
  - Scrolling away and back to the drawn gun before its draw is over gives it the rest of the lockout, as the server still holds that stack.

**Test:** `TheServerDrawLockoutHoldsOnlyTheDrawnStack`, `TheClientDrawLockoutIsBoundToTheDrawnSlot`.

## SRV-4: effective mag size for spent cases

**Change:** `FirearmServer.cs` (`AddSpent` uses `stats.MagSize`), `FirearmServer.Actions.cs` (`Extract` uses `FirearmStats.Compute(...).MagSize`), and the client mirror in `FirearmClient.Actions.cs`.

**Test:** `SpentCasesUseTheEffectiveMagSize`. An S&W with an 8-round override and 7 loaded loses the case with the JSON size and keeps it with the effective size.

## SRV-8: MechExtraSec and MarkDirty

**Change:** `FirearmServer.StartReload`.
- Both refusal returns reset `st.MechExtraSec`, so a refused reload no longer adds the 0.5 s en-bloc ejection to the next reload.
- The ammo-type fallback now marks the slot dirty.

**Test:** none. This is server state-machine code that needs a running server; the change is two lines.

## SYS-4: the M203 coming off resets the fire mode (lead decision)

**Change:** `Gunsmith/InventoryGunsmith.OnAttachmentSlotChanged` and `GlModes.ModeAfterGlChange`.
- When the launcher goes from fitted to not fitted, `ma:mode` is set to 0, the gun's first (default) mode.
- The HUD pips read `ma:mode`, so they show it after the bench sync.

**Test:** `TakingTheLauncherOffResetsTheFireMode`.

## SYS-5: the client holster interval matches the server

**Change:** `HolsterClient` waits `HolsterRules.MinIntervalMs` (250 ms) between presses. It used to wait 150 ms, while the server silently dropped presses within 250 ms.

**Test:** none. The constant is private input handling; the code now reads the shared constant.

## BAL-8: bayonet multipliers and wording (lead decision)

**Change:**
- `BayonetRules.Damage` takes `GlobalDamageMult` and the target's `BossRules.Mult`, both sanitised like the other multipliers.
- The config doc comments now read "all Modern Arsenal damage (guns, explosives, launchers and the bayonet)". `GlobalDamageMult` had no comment.
- The handbook server page already said "all Modern Arsenal damage" and is now true.

**Test:** `TheBayonetTakesGlobalAndBossMultipliers`; the old `BayonetRules` tests are unchanged and pass.

**Not changed:** page 27 (`handbook-shotstokill-text`) says "(guns, grenades, rockets)". It is still true but leaves out the bayonet. I did not change it, to avoid a translation round for a parenthetical. If wanted, add "and the bayonet" in `gen-v06-smallwins.js`; that changes the meaning of that key in the 8 translations.

## Strings and translations
- No new strings and no changed English text, so there is no `docs/lang-keys-v06r-security.json`.
- `merge-lang` was run; it reports no changes.

## Docs
- `docs/DESIGN.md`: new §18 (shot authority) and the `ma:seq` row.
- `docs/API_NOTES.md`: held-item use on the server, as verified in the decompile.

## Checks
- `tools/release.ps1 -Check`:
  - PASS for every step up to the build: merge-lang check, part maps, seed and clip checks, validate-json/refs/completeness, lang-coverage, guide links, test-ballistics, loudness, 490 unit tests, and the Release build and zip.
  - The boot step failed only inside the sandboxed shell, which may not open sockets (SocketException 10013).
  - Re-run outside the sandbox, `tools/merge/boot-test.ps1 -FailOnError` gives `ready=True errors=0`.
- `node tools/shapepreview/pistol-hands.js`: ran clean, no changes. This stream changes no models.
- In game: the two-player MP test `tools/mp/run-mp.ps1`, with real clients and a dedicated server, inside the AutoShot lock and in a scratch work folder. **RESULT: PASS**.
  - client A 15/0, B1 10/0, B2 4/0, B3 7/0; 0 error or warning lines in every log.
  - It covers server-side fire (30 -> 23 rounds), PvP hits both ways, grenades, disconnects during a cook and during a reload, the relog, and the fuzz block.
  - New check in `AutoShotRunner.Mp.cs`: "fuzz: the forged Seq values were not stored (ma:seq 8)". The 900000+, int.MaxValue and negative Seq packets were refused, and the same session's normal shot still works.
- `tools/reliability/sweep.ps1` was not run: no handbook content changed.
- **Not verified in game:**
  - shotgun pellet prediction (covered bit for bit by the unit test);
  - the grenade re-pin through the GUI;
  - the flashbang PvP rules;
  - the holster per-stack lockout;
  - the HUD after the M203 comes off.

  These are good candidates for the integration pass's in-game checklist:
  1. Cook a frag grenade, open the inventory, drag it into the backpack, wait past the fuse: nothing happens. The next grenade throws normally.
  2. On a PvP-off server, a flashbang thrown at another player does not flash them.
  3. Draw the rifle from the sling, scroll to a pistol at once and fire: it fires, with no ghost shot.
  4. Remove the M203 at the bench while in GL mode: the pips show the first mode.
  5. Fire the R870 at a wall at the hip and in ADS: the pellet impacts match the server's (no redraws).

## Proposed CHANGELOG lines
- Fixed: explosions no longer duplicate signs, torches, beds and chests (block-entity blocks dropped once from the break and again from the crater roll).
- Fixed: a grenade moved out of the hand while cooking (inventory open) is now safely re-pinned; it no longer made the next grenade explode in the hand.
- Fixed: flashbangs now follow the server's PvP setting and the attack privileges, and no longer affect players in Creative or Spectator mode.
- Fixed: a modified client could permanently disable any gun by sending one packet with a huge sequence number; guns affected before this fix work again.
- Fixed: the penetration, ricochet and shotgun pattern rolls now come from a per-gun server value, so a modified client can no longer pick favourable rolls or stack shotgun pellets; honest prediction is unchanged, also in full-auto bursts and at high ping.
- Fixed: the holster draw lockout now holds only the drawn gun (switching to another gun right after a draw no longer shows ghost shots), and quick double presses of the holster key are no longer silently dropped.
- Fixed: spent cases of a break-open or revolver with a changed magazine size are tracked correctly; a refused reload no longer delays the next reload; the fallback ammo type shows at once.
- Changed: removing the M203 resets the rifle to its first fire mode (it silently became full auto).
- Changed: GlobalDamageMult and BossDamageMult now apply to bayonet thrusts too, like every other Modern Arsenal damage.
