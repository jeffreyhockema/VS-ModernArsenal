# v06r-dataqol: data and doc fixes, open-to-clear, bench repair feedback

Branch `v06r-dataqol` from main @c8245da. Generators re-run in `tools/release.ps1` order; a second and third full run left every file byte-identical.

## Findings
| Id | Change | Test / evidence |
|---|---|---|
| DATA-1 | `modinfo.json` description: 23 firearms, 45 real loads (+ bayonets, sling and holster, tripod); `docs/DEVELOPMENT.md:23` says 45 | grep |
| DATA-2 | Sling text and generator comment say one flax twine (`gen-v06-holster.js`) | handbook page 20 regenerated |
| DATA-3 | Win 21 `barrelMm` 762 (`v06g-guns-proposal.json`, the BARREL_MM splice and the test default), description "30 inch barrels, single trigger"; `win21.json` regenerated | `test-ballistics.js` and `test-ballistics-v06g.js` pass; hunting page 28 and shots-to-kill page 27 regenerated |
| DATA-4 | Softened (not generated): Model 70 "a couple of hits at long range, one to the head", Marlin 336 "out to about a hundred meters", Marlin 39A "a deer takes many hits", "at short range" | descriptions in `v06g-guns-proposal.json` |
| DATA-5 | Ammo page, guide materials checklist and the "sold by" ammo line: brass only for 5.56, 7.62x51, .50 BMG, .30-30, .30-06 and the brass-cased / HP 7.62x39 | `gen-guide.js` |
| DATA-6 | Handloading page: .38 Special cases in the case list and a wear row (`caseKeys` from `r.ck \|\| r.cal`) | handbook-handloading-text now links the .38 cases |
| DATA-7 | M249 slots optic + underbarrel (no magazine), bench text "Machine gun: optic and underbarrel" | `m249.json` regenerated |
| DATA-8 | `tier` column removed from the `GUNS` rows of `gen.js` and from `gen-v06g.js` (the JSON keeps its `tier` text field) | generators run, no diff beyond the above |
| DATA-9 | Holster page names hunting rifles | `gen-v06-holster.js` |
| SYS-6 | Frag tooltip shows damage x ExplosionDamageMult x GlobalDamageMult (the number `Explosion.Do` applies), fuse, flash radius and frag numbers use InvariantCulture; `LauncherConfig.DamageMult` comment says contact and dud damage do not take ExplosionDamageMult | code read against `Explosion.cs:33` |
| SRV-9 | `docs/reports/v06-integration.md` handler table: M203 fire is not on the shot token bucket | doc |

## (a) Open to clear cases
- Rule (`GunActions.OpensToClear`, shared): a break-open or revolver with fired cases in it, no ammunition of its caliber in the bag (any type), not creative. Otherwise R behaves as before.
- Server (`FirearmServer.TryOpenToClear`, hook at the top of `StartReload`, marked `v06r-dataqol`): starts the existing staged reload with `MechOpenOnly` and `MechFinish`, so open (and eject for the revolver), extraction and recovery run as usual (wear, recovery chance, give-to-bag), then `BeginInsert` goes straight to the close. `PlanOpen(..., openOnly)` keeps the unfired rounds in the gun (revolver included).
- Client (`MechStartOpenToClear`, hook in `TryStartReload`): plays the open (and eject) clip and the close, no insert; the revolver's eject only throws the spent cases.
- Tests: `DataQolTests.OpensToClearOnlyWithSpentCasesAndNoAmmunition`, `OpenOnlyThrowsOutTheCasesAndKeepsTheUnfiredRounds`.
- Not checked in a live client (see below).

## (b) Bench repair feedback and restore cost
- Repair sends a chat notification: "Repaired: +50%, 3 uses left." (jam cleared / worn flag cleared parts; separate texts for 1 use left and the last use).
- Restoring takes 2 of the kit's 4 uses (`RestoreRules.RestoreKitUses`), needs at least 2 left (new error `bench-err-restore-kit-uses`; the GUI checklist ticks the kit only then) and reports "Restored to N% durability (still worn), K uses left."
- Texts updated consistently: rusted handbook page (gen-rusted.js), `rusted-need-kit`, repair paragraph of the wear page, `itemdesc-gunkit`, `kit-tt-effect`, `docs/reports/feature-rusted.md`.
- Tests: `RestoreTakesTwoKitUsesNotTheWholeKit`, `RepairGainIsAWholePercentOfTheMaximum`.

## New lang keys (`docs/lang-keys-v06r-dataqol.json`, English only)
bench-repair-part-gain, bench-repair-part-jam, bench-repair-part-worn, bench-repair-result(-one,-last), bench-restore-result(-one,-last), bench-err-restore-kit-uses.

## Existing English texts whose meaning changed (translations need a pass)
`rusted-need-kit`, `handbook-rusted-text`, `kit-tt-effect`, `itemdesc-gunkit`, `itemdesc-gun-win21`, `itemdesc-gun-model70`, `itemdesc-gun-marlin336`, `itemdesc-gun-marlin39a`, `handbook-ammo-text`, `handbook-guide-text`, `handbook-wear-text`, `handbook-handloading-text` (adds the .38 Special link: lang-coverage reports a link mismatch until translated), `handbook-bench-text`, `handbook-holster-text`, the hunting and shots-to-kill pages (regenerated numbers), `handbook-extra-soldby-ammo`.

## Proposed CHANGELOG lines
- Winchester Model 21 data matches the model: 30 in barrels (a little faster), single trigger.
- Break-open guns and revolvers: press R to open the action and drop the fired cases even with no ammunition; unfired rounds stay.
- Gunsmith Bench: repairing tells you what it did ("+50%, 3 uses left"); restoring a rusted gun takes 2 of the Gun Repair Kit's 4 uses instead of the whole kit.
- Frag grenade tooltip shows the damage after server multipliers. M249 no longer shows an unusable magazine slot.
- Handbook and mod description corrections (23 guns / 45 loads, brass-only calibers, .38 Special cases, sling recipe, hunting rifle descriptions).

## README proposal
Gunsmith Bench paragraph: "A repair takes one use of the Gun Repair Kit (4 uses) and the bench tells you what it did. Restoring a rusted gun takes two uses."

## Checks
`tools/release.ps1 -Check`: all steps pass except lang-coverage, which reports only the 10 new English keys and the .38 link in `handbook-handloading-text` (expected). Run by hand afterwards: check-guide-links (0 broken), loudness check, build.ps1, boot-test -FailOnError (errors=0), 477 xUnit tests, `pistol-hands.js`, handbook sweep (tooltips 189 checked, handbook 198 checked, 0 failed).
