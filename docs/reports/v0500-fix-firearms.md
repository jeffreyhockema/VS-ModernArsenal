# v0.500 fix-firearms: review findings (firearms, ballistics, ammo)

Branch `v0500-fix-firearms`. Source: the read-only review of the firearms code (12 findings). Every finding was checked against the
code before it was fixed.

## Findings

| # | Finding | Result |
|---|---|---|
| 1 | Realistic mode: creatures beyond 20-45 m in open air never hit | **Fixed** (critical) |
| 2 | One worn round marks the whole magazine with its case tier | **Fixed** |
| 3 | PvP: precise head hits miss players who aim up or down | **Fixed** |
| 4 | Shotgun hip fire is all or nothing | **Fixed** |
| 5 | Fallback headshot eye band too wide on small quadrupeds | **Fixed** |
| 6 | Casings fill empty hotbar slots; overflow piles up unmerged | **Fixed** |
| 7 | Server trusts the FirePacket (unbounded `Dirs`, client-chosen seed) | **Fixed** (bound + monotonic Seq; see limits) |
| 8 | Zero keys work in hitscan mode and at the hip with no feedback | **Fixed** |
| 9 | Laser does a precise entity trace every frame | **Fixed** (20 Hz) |
| 10 | Per-frame allocations | **Fixed** (the three named spots) |
| 11 | Ammo tooltip shows hitscan-only multipliers in realistic mode | **Fixed** |
| 12 | Docs | **Fixed** in CHANGELOG, README, code comments, handbook strings, DESIGN notes |

### 1. Open-air range (Flight.cs, VsFlightWorld.cs, ShotTracer.cs)
- Cause (confirmed): `Flight.Chord` gathered entity candidates only while `NeedPrepare` was set: on the first chord, and after a block
  or body contact. The first span is `HeadStart + ChordTime` = 46 ms (client 16 ms + frame), so the candidates covered v x span + 6 m:
  about 22 m for 9 mm, 45 m for M855. In open air no contact ever re-armed it, so every body further away was flown through.
- `VsFlightWorld.candidates` was one field for the whole shot, so each pellet's Prepare overwrote the others'.
- Fix: each pellet records `PreparedUntil` (flight time its candidates cover) and prepares again whenever a chord ends past it; each
  span is capped at `Flight.MaxPrepareSpan` (0.25 s) plus one chord, so a server stall or the `MaxActive` flush
  (`Step(oldest, MaxTime + 1)`) prepares every 0.25 s instead of querying a radius of kilometres. Candidates live per pellet
  (`FlightPellet.Candidates`). The candidate volume is now one pure function (`ShotTracer.CandidateVolume`), shared with the test.
- Cost: one entity lookup per pellet per server tick (radius about v x 0.036 s / 2 + 5 m, ~20 m for a rifle), the same pattern as
  the documented "one entity lookup per pellet per tick" of the v0.5 design.
- Test `OpenAirRangeTests`: a fake world whose Prepare really filters bodies by the prepared span (the same volume as VsFlightWorld)
  and whose Trace only sees the pellet's own candidates. 9 mm (M9, MP5), 5.56 (M4) and 7.62x51 (M40A3) at 60, 100, 200 and 300 m,
  each on the server schedule (HeadStart, then 20 ms ticks) and the client schedule (one chord, then 60 fps frames): 32 cases, all hit
  exactly once. A two-pellet shell with a body on each pellet's own path (per-pellet candidates), and a .50 BMG flown in ONE
  `Advance(MaxTime + 1)` that must hit at 450 m with every lookup bounded. With the old Flight.cs all 34 cases fail.

### 2. Case wear per round (LoadedRounds.cs, GunStackUtil, AmmoUtil, FirearmServer, InventoryGunsmith)
- The gun now stores `ma:ltiers`: (tier, count) runs in firing order (first loaded, first fired). Absent = all factory rounds, so guns
  without reloaded ammo carry no attribute. The pre-0.500 `ma:ltier` is read once as "every round has this tier" and then removed.
- The ammo count stays the truth: rounds counted but not in the list (creative reloads, test kits) are factory rounds at the end;
  extra list rounds are dropped from the front.
- `AmmoUtil.TakeAmmo` returns the runs it took (slot by slot); each shot (`GunStackUtil.ConsumeRound`) recovers the case of its own
  round; a type swap returns one stack per tier (`AmmoUtil.GiveRounds`), so factory rounds stack with factory ammo again.
- Gunsmith bench: fitting a smaller magazine returns the surplus (the last rounds loaded) per tier. This was the "unloading loses the
  tier" bug. Test `LoadedRoundsTests`.

### 3. PvP torso bend (AimBend.cs, EntityHitTest.cs, TpAimFollow.cs)
- Every client bends a gun-holding player's UpperTorso by up to 38 degrees with the look pitch (`TpAimFollow`), but the server pose did
  not. In the vanilla seraph shape the head moves 0.31 m at the full bend (`AimBendTests`), far outside `HitForgiveness` 0.08.
- `AimBend.ApplyServer` runs after the server pose (`EntityHitTest.GetRig`): it evaluates the torso's local transform with and
  without the same `degOffZ` (`ShapeElement.GetLocalTransformMatrix`) and carries the difference to the torso's whole subtree (arms,
  gun, neck, head). The rule for when a player bends (gun in hand, alive, not mounted, not in the sprint carry) is now
  `TpAimFollow.Bends`, used by both sides. The rig cache already keys on the pitch.
- Not done: vanilla's own head pitch on the client (the neck / head share the torso did not take) is not mirrored. The head position,
  which decides the hit, comes from the torso bend.

### 4. Shotgun hip fire (ShotPattern.cs, FirearmClient.cs)
- `ShotPattern.Mix`, blended by the ADS weight: aimed, the real pattern (R870 0.6 degrees half angle, SPAS-12 0.8) placed by the
  ADS cone, unchanged. At the hip, the pattern is x3.5 (R870 2.1 degrees) and the pointing error x0.6 of the hip cone (3.0 -> 1.8
  degrees). Moving and bloom still scale the cone. The server checks need no change: the hip cone is far inside `maxCone`, and the
  "pellets on one point" check uses the (smaller) aimed pattern.
- Test `ShotgunHipTests`: 99 % of hip shells put 3+ of 9 pellets on a deer's body (0.9 x 0.5 m) at 5 and 8 m, for both shotguns.

### 5-11 (lows)
- 5: `ShotTracer.BoxHeadshot`: the eye band is +-0.15 and only when the eyes are in the top fifth of the box. Test `BoxHeadshotTests`.
- 6: `CasingRecovery.GiveToInventory`: pass 1 merges into existing case stacks (bags, then hotbar), pass 2 fills empty BAG slots only.
  A full inventory sends the rest through `DropMerged` (tops up the brass already on the ground).
- 7: `WireFloats` reads at most the pellet count of triplets (as `ParseDirs`; it looped over the whole client array). A FirePacket
  whose `Seq` is not above the gun's last processed one is dropped, so a client cannot replay a seed. Test `FirePacketTests`.
- 8: zero keys do nothing in hitscan mode; a press shows the zero next to the ammo counter for 1.5 s, also at the hip. Hotkeys renamed
  "Modern Arsenal: zero up / zero down (adjustable optic)" in all 9 languages.
- 9: laser: the block and precise entity trace run at most every 50 ms per beam; between traces the dot stays at the traced distance
  along the current aim line, so it never trails the crosshair.
- 10: `StopPoses` without an array; one reused `Vec4f` tint in `OverlayRenderer`; streak points in `ClientBallistics` from a pool
  that is reset each frame (the line renderer keeps the references only until it draws that frame).
- 11: the ammo tooltip leaves out the damage and range multiplier lines in realistic mode; README and the `ArsenalConfig` comment say
  that the GunOverrides `range`, `falloffStart` and `minDamageMult` apply only in hitscan mode (README already listed `cycleTime`).

### 12. Docs
- CHANGELOG pre.1: "Save compatible: yes (no item codes removed)", the target dummy orientation, hip-fire patterns, per-round case
  wear, the PvP bend, casing recovery, zero keys and ammo tooltips.
- Stale test-menu texts (the default is "Always"): the `ArsenalConfig` comment, the handbook controls and server pages, the
  `hotkey-testmenu` name (all 9 languages).
- The handbook's casing text and the README / DESIGN / `ArsenalConfig` CasingRecovery descriptions follow the new rule (translated
  sentence updated in all 8 languages as drafts).
- DESIGN (after the cleanup merge): the shotgun pattern note (§2b), the case-wear note, the `ma:ltiers` / `ma:seq` attribute row,
  the CasingRecovery line and the fallback headshot rule.

## Verification
- `tools/release.ps1`: every step passes (generators, validators, lang coverage, 280 unit tests, Release build with 0 warnings,
  boot test errors=0).
- In game: one AutoShot run (lock taken and released, `-Cleanup`), a fresh flat creative world in a scratch data path
  (`%TEMP%\ma-fix-firearms\vsclient`, world `ffrange`, entity tracking range 10 chunks, view distance 384). Truly open air:
  `/mashot range 300 50` puts the shooter on a granite pad 50 blocks above the ground; the targets stand on small granite pads
  60 m and 200 m north, with nothing else in between. Shot list generator: `%TEMP%\ma-fix-firearms\mk.js`; screenshots in
  `%TEMP%\ma-fix-firearms\out\r1\`; the server log has one "ballistic shot" line per pellet.
  - **60 m, target dummy**: M4 (ACOG, zero 60) 3/3 hits, M40A3 1/1, Barrett 1/1, all "1 body hit" in the server log (the rounds
    over-penetrated and flew on). `d60_view2.png`: five holes on the board; `m4_60_3_a0250.png`: the hit marker and the
    dummy's damage readout through the sight.
  - **200 m**: M40A3 on an elk 1/1, Barrett on the dummy 1/1 and on the elk 1/1 (the elk dies: `d200_view_e.png`, wound on its
    flank), M4 on the dummy 1/3 (the two misses are the M4's 0.3 degree aimed spread: +-1 m at 200 m, the dummy is 0.5 m wide).
    `m40_200_elk_a1200.png` (scope, "200 m" zero), `d200_view_d.png` (hole in the dummy's board).
  - **Shotgun hip fire** (R870, not aiming, standing on the pad): five shells at wild boars 5, 6, 7, 8 and 6 m away: 45 of 45
    pellets struck the boar (`hip_boar_*`). Two hip shells at a dummy 6 m away: 18 / 18 on the board, spread over about 0.35 m
    (`hip_dummy_view.png`). One aimed shell at 8 m: 9 / 9 in a tight cluster of about 0.1 m (`ads_dummy_view.png`).

## Known limits / taste decisions
- Seed (finding 7): a client can still pick a LARGER Seq to search for a favourable seed (penetration and ricochet rolls only). A
  server nonce would break the bit-identical client prediction; the monotonic check stops replays, which was the cheap part.
- Hip-fire shotgun numbers (x3.5 pattern, x0.6 pointing) are a taste call, in `ShotPattern.HipPatternMult` / `HipPointingShare`.
- Rounds fire first-in first-out (the review's wording), not last-in first-out as in a real box magazine. It only decides which
  case comes back first.
- The old translated handbook texts still say "creative test menu" in the controls / server pages of the other 8 languages (the
  English source and the hotkey name were fixed).
