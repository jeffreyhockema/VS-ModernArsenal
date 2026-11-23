# v06r-gorebal: gore and ballistics review fixes

Branch `v06r-gorebal` (from main @ c8245da). Hooks are marked `// v06r-gorebal`. New English strings: `docs/lang-keys-v06r-gorebal.json`. Tests: `tests/ModernArsenal.Tests/V06rGorebalTests.cs` (493 tests pass).

## Gore

| Id | Change | Test / evidence |
|---|---|---|
| GORE-1 | `Gore/Body/ServerPose.cs`: on the client, when `PoseMatrices.FillAll` fails and the live tree is an AnimationCache-shared one (`IsSharedTree`), the rest pose is used instead of `CopyPoses`. | Logic is two guards on the existing `SharedPoseTreeTests` helpers; needs a never-animated creature, not reproducible without a client. Not unit-tested. |
| GORE-3 | `Gore/Decals/AttachedDecalStore.cs`: when the 512 slots are full, `Add` evicts the mark whose anchor is FARTHEST from the player (a dead or unplaced anchor counts as infinitely far). Without a local player it falls back to the oldest, as before. | Needs a client (`capi`); not unit-tested. |
| GORE-4 | `Gore/Fx/GoreFxClient.cs`: no stump `Fountains` when the hit carries the `Gibbed` flag (the bullet path now matches the blast path). | One-line condition. |
| GORE-9 | `Gore/Fx/BloodTrails.cs`: `Hit()` and the wounded auto-add skip a player when `GoreSettings.ShowWoundsOn(true)` is false (server `PlayerWounds` or client `ShowWoundsOnPlayers`). | One-line conditions. |
| GORE-13 | `Gore/Decals/GoreDecalModule.cs`: the `BlockTexturesLoaded` handler is kept in a field and unsubscribed in `Dispose`. | - |
| GORE-7 | `SteelPlateRenderer`, `MABEFruitTarget` (jiggle renderer) and `PlateAnchor`: `Player?.Entity?.CameraPos`, early return when null. | - |

## Ballistics

**BAL-1 (M576 zero).** `Zeroing.PelletLauncherZeroM = 25` and `Zeroing.ShotZero(launcher, pelletLoad, selected)`. `BallisticAim` (`FirearmClient.Ballistics.cs`) and `FireGl` (`FirearmClient.Launchers.cs`) use it, so a pellet load from the M79 or the M203 ignores the leaf; HE keeps the leaf (the lob path is untouched). Text: new gun tooltip line `tooltip-leaf-he` (M79) and the same line on the M576 round tooltip; the launcher handbook page (generator `gen-v06-launchers.js`) says "buckshot ignores the leaf and is always aimed for 25 m". Tests: `PelletLauncherLoadIgnoresTheLeafAndUsesA25mZero`, `M576AtLeaf300WouldFlyOverACloseTargetButNowDoesNot` (leaf 300 gives more than +1 m at 15 m; the 25 m zero is within 10 cm).

**BAL-2 (glass behaviour).** `FlightHit.GlassDist` (set by `VsFlightWorld.Trace` to the farthest pane's ray distance). In `Flight.Chord` the energy test now happens AT the pane (state interpolated there), a round that cannot get through stops there (`Spent`, end position at the pane, not up to a chord beyond it) and `OnGlass` is NOT reported, so the server breaks no pane. A round that gets through reports the pane, loses the pane's energy as before and flies on. Tests: `BirdshotThatCannotCrossAPaneLeavesItIntactAndStopsAtIt` (0 panes reported, ends at x 4.9..5.3), `ARifleBulletBreaksThePaneAndFliesOn`.
Consequence to know: 12 ga birdshot (pane costs 98.8 J, pellet muzzle energy 88.9 J) now never breaks a window; the M576 breaks it only near the muzzle. The speed loss of a passing round is still applied to the chord end (unchanged).

**BAL-3.** `gen-v06-smallwins.js` `boxX` reads `selectionBoxSizeByType`/`selectionBoxSize` first (what the C# hit test uses), then the hitbox keys, all case-insensitively. Regenerated `creature-hp.json`: only `bear` changed, 0.6 -> 2.1. Page 27 regenerated. Test: `ShotsToKillBoxOfThePolarBearIsItsSelectionBox`.

**BAL-4.** `gen-guide.js`: the ballistics page lists every caliber of `BD.LOADS` (the reload calibers first, so the order is kept, then `22lr`) and an extra 40x46mm block from `loads-40mm.json` (M576: 370 gr total, 269 m/s, drops at 100/200/300 m). Verified in `en.json` (`handbook-ballistics-text`).

**BAL-5.** `AmmoTypes.ClearCache()` (new, clears `typesByCaliber`), and `FirearmsModule.ClearStaticCaches()` (AmmoProps, AmmoTypes, LauncherUtil) called on server start, client start and `Dispose`. Test: `StaticCachesCanBeClearedBetweenSessions` (smoke only: the mechanism needs two sessions in one process).

**UI-3.** `MABEGunRack.RebuildMeshes` builds into a local array and swaps once; `slotMeshes` is `volatile`; `OnTesselation` takes one reference and one element at a time.

## Birdshot clarity

1. **No feedback for negligible damage.** `ShotResolver.ApplyDamage`: a per-entity summed damage below `NegligibleDamage = 0.05` HP (after every multiplier) is dropped before `ReceiveDamage`: no hit marker (`AnyHit` stays false), no kill, no hurt reaction or hit sound, and the gore context gets a rejected hit (no wound, no blood). Test: `NegligibleDamageIsBelowFiveHundredthsOfAnHp`.
2. **Tooltip.** `tooltip-ammo-smallgame` on every birdshot item (`type == "bird"`).
3. **Pellets stop sooner.** `Flight.MinEnergyJ` (default `MinEnergy` = 3 J); `ShotBallistics.CreateFlight` raises it to `Flight.RepresentativePelletMinEnergy` = 8 J for representative-pellet loads (birdshot only; buckshot, slugs and every bullet keep 3 J). The generator's mirror constant `MIN_ENERGY_PELLET` is in `gen-v06-smallwins.js`. Client prediction and server both use `CreateFlight`, so they agree.

### Proof that gameplay numbers do not change in realistic range

Per-pellet damage = base x DamageScale x (E / E_muzzle)^0.6 x wound factor (C# values, all three 12 ga guns, #7.5 birdshot, hare 0.45 m body depth, "small" a 0.3 m wide creature):

| gun | 10 m E (J) | 20 m E | 40 m E | 60 m E | 80 m E | 100 m E | 120 m E |
|---|---|---|---|---|---|---|---|
| R870 | 52.9 | 39.4 | 23.5 | 14.1 | 8.3 | 4.8 | 2.7 |
| SPAS-12 | 53.4 | 39.6 | 23.6 | 14.2 | 8.4 | 4.8 | 2.7 |
| Win 21 | 54.4 | 40.2 | 24.0 | 14.4 | 8.5 | 4.9 | 2.8 |

Damage with ALL 24 pellets on a hare (R870): 10 m 8.9 HP, 20 m 5.6, 40 m 2.4, 60 m 1.1, 80 m 0.46 (a hare has 3 HP; deer at 20 m: 4.6 of 21 HP, the hunting page's "a fifth of a deer"). A lone pellet at 80 m does 0.019 (hare) to 0.048 (small game); at 100 m 0.008 to 0.020.

- The old limit (3 J) ended pellets at about 115 m; the new one (8 J) at **about 81 m** (R870 81, SPAS-12 82, Win 21 83; test range 70..95). That is about 30 % less simulated flight per pellet.
- Nothing before the cutoff changes: the energy at impact is computed by the same flight, so the damage at 10, 20, 40 and 60 m is identical. Proven by the 12 test cases `BirdshotEnergyAtSmallGameIsIdenticalWithTheOldAndTheNewLimit` (3 guns x 10/20/40/60 m, the impact energy with `MinEnergyJ` 8 equals the energy with 3 exactly, and is above 8 J).
- Beyond the cutoff a pellet does at most about 0.05 HP even to the smallest game (0.02 HP at the hare), which the new negligible rule already filters out. Even 24 pellets on one small target at 80+ m would sum to under about 1 HP in theory, in practice a pattern is a metre wide at that range and a small target takes a few pellets.
- The hunting page numbers ("at 20 m a full pattern kills a hare, about a fifth of a deer's health, effective range ends around 25 m") and the shots-to-kill page use impact energies of 39 J and above, so they are unchanged (page 28 regenerated identically). The only side effect is the end point of a pellet that dies in mid-air (used for the near-miss scare check): at 81 m instead of 115 m.

BAL-10 (per-pellet entity lookup) left as is (V3: measure before changing).

## Generated files and checks

Generators were re-run in the `release.ps1` order from `gen-feedback.js` to `merge-lang.js`; the only differences are the intended ones (`en.json`, `lang-keys-guide.json`, `lang-keys-v06-launchers.json`, `lang-keys-v06-smallwins.json`, page 27, `creature-hp.json`) and a second run is idempotent.

- `dotnet test`: 493 passed. `build.ps1`: ok. Headless boot test `-FailOnError`: errors=0. `validate-json`, `validate-refs`, `validate-completeness`, `check-guide-links` (676 links, 0 broken), `test-ballistics`, `pistol-hands.js`: pass.
- `lang-coverage` fails ONLY on: the 2 new keys (`tooltip-leaf-he`, `tooltip-ammo-smallgame`, missing in every translation) and `handbook-ballistics-text` (link/tag count mismatch in every translation, because the English page gained .22 LR and M576 rows with item links). `sweep.ps1`: see the final message.
- AutoShot: not run (rack mesh, wounds and decals need a client; the changes are small guards and one eviction rule).

## Translation notes (existing English text whose meaning changed)

- `handbook-ballistics-text`: new .22 LR (3 loads) and 40x46mm M576 rows, the caliber list extended.
- `handbook-launchers-text`: one added sentence (buckshot ignores the leaf, 25 m zero).
- `handbook-shotstokill-text`: numbers for the polar bear (shotgun rows) changed.
- `hud-leaf` and `tooltip-leaf` unchanged.

## Proposed CHANGELOG lines

- Fixed: M79 / M203 buckshot is aimed at a fixed 25 m zero; the leaf sight only applies to the HE round (tooltips and the launcher page say so).
- Fixed: a round that cannot get through a window pane no longer breaks it and stops at the pane (birdshot leaves windows intact).
- Changed: birdshot that does negligible damage (under 0.05 HP) gives no hit marker, hit sound, kill or reaction; birdshot tooltip says it is a small-game load; simulated birdshot pellets stop at about 80 m (damage inside that range is unchanged).
- Fixed: "Shots to kill" polar bear width (shotgun numbers were about 4x too pessimistic); the ballistics page lists the .22 LR and the M576.
- Fixed: gore: nearest wounds survive a full decal store, no stump fountains on a gibbed body, blood trails respect the "wounds on players" settings, a never-animated creature no longer borrows another's pose for the predicted spray, renderer null guards, unsubscribed texture handler; gun rack no longer drops a gun mesh while a chunk is being tessellated; static ammo caches cleared per session.
