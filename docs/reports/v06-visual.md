# v0.6 in-game visual verification pass

Branch `v06-visual` (from v06-integration 4bcf908). Real client through AutoShot (scratch data path `%TEMP%\ma-visual`, lock `%TEMP%\ma-autoshot.lock` taken per run), screenshots read by eye. Evidence (small JPG sheets): `docs/reports/img/v06-visual/`. Raw captures stay in `%TEMP%\ma-visual\shots\*` (not committed).

## Harness additions (dev only, inert for players)
- `tools/shapepreview/autoshot/v06-visual-shots.js <out.json> <shotsDir> <set> [regex]`: sets `fb`, `fb2`, `launch`, `holster`, `bayonet`, `ui`, `bench`. Walls for impact tests are built with `fill` (relative), NOT `groundfill` (it stacks on earlier walls because the terrain height includes them: this ruined the first runs); the player steps sideways in front of each wall with `/tp` (a yaw offset is scaled by the ADS camera and is not reliable).
- `AutoShotRunner.cs`: line `cfg <Key> <value>` in `cmds` sets a client option (gore level etc.); shot key `"bayonet": true` presses the thrust key. `AutoShotVisual.cs`: `/mashot gl on|off [load [type]]` puts an M4A1+M203 in GL mode and loads the launcher.
- Notes for future runs: shots with `hud:false` hide dialogs (use `hud:true` with `ui`); the AutoShot world must be recreated when walls stacked up (delete `<DataPath>\Saves`); `time: "19:15"` gives a real dusk (the `dusk` scene name does not).

## Findings and fixes (all marked `// v06-visual`)

1. **Impact puffs were invisible in a scope.** Debug modes (`MA_FEEDBACK_TRACE=3/5`) proved the puffs spawn and draw with sane alpha; the real colour was the wall's own colour, then darkened by the x0.72 smoke light factor, so a puff the same tone as the wall it hit vanished. Fix: puffs are lifted toward pale dust (`Style.Lift`, 0.2-0.5, none for splash and snow), drawn with full light (`SoftSmoke.Spawn(... lightMul)`, 1.0 for impacts, 0.72 stays for smoke against sky), alpha `0.7 + d/500` (max 0.85), growth `2.4 s0 + 0.25`. Result at 50 and 200 m on soil, stone and water in the M40A3 scope and at 100 m through the ACOG: a soft pale blob, readable, not overt (`feedback-impact-puffs.jpg`). Wood and leaves are fainter (same code path) and were seen at 100 m only in the first pass.
2. **Muzzle smoke was invisible in third person / to observers**, single shot and sustained M249. Cause: the "near" threshold (3 m) classed the third-person camera as "at the sights" (alpha 0.12), and the far values were too faint. Fix: near threshold 1.5 m, far alpha 0.24 -> 0.6, start size 0.13 -> 0.2, lighter grey. A single shot is now a visible soft puff, sustained M249 fire builds a cloud (`feedback-muzzle-smoke.jpg`). It is a little heavy after 2 s of full auto; if it reads too strong lower the 0.6 in `FirearmEffects.SoftMuzzleSmoke`. First person is unchanged (near values).
3. **Settings UI**: at 1600x900 all six tabs fit, no overlap (Feedback 13 rows, Gore 9). At 1280x720 the Feedback tab was taller than the window (title cut off at the top). Fix: row pitch 44 -> 36 when a tab has more than 10 rows (`ClientConfigUi.Compose`); the title is now visible, the dialog still fills nearly the whole height (`settings-1280x720.jpg`).
4. **Sling placement**: with the full M4A1 (ACOG, ext mag, bayonet, M203), the Barrett and M40A3 muzzle ends and the RPG-7 warhead stood at head height beside the head. Fix: `categoryPos` sniper y -1.2 -> -1.6, launcher y -1.4 -> -2.0 (`tools/datagen/gen-v06-holster.js`, regenerated `config/holster.json`). Re-checked from behind and looking up: tips now at shoulder height, nothing in the head (`holster-sling-head-clearance.jpg`). Every other long gun (AK-47+6Kh2, M4A1+M9, M4A1+M203, M79, MP5, UMP45, SCAR-H, M249, R870, SPAS-12) was inspected from back, side, front and looking up: lies across the back, no poke-through seen. The M4A1 with bayonet still shows its bayonet tip near the right ear from behind (not touching); left as is. Pistol on the hip while walking (M1911, Deagle, and with a slung AK-47): holster stays on the right hip.
5. **GL HUD** after the harness fix: counter `1 / ∞ GL`, `HE` ammo label, `Leaf 100 m` in ADS, red `0` when empty.

## Checked and fine
- RPG backblast: soft grey cloud behind the shooter, readable against the sky (`feedback-rpg-backblast.jpg`); rocket trail is a faint haze only (fast rocket); grenade blast (`/mashot blast`): soft dust plus debris, reads well (`feedback-grenade-blast.jpg`).
- M79 HE at 40 m: arms and explodes with a smoke column at the wall; at 10 m: no explosion (dud); both with the auto reload animation after the shot. M4A1+M203+ACOG+ext mag+M9 bayonet: first person hip and ADS, third person back/side/front fine; slung on the back fine.
- Bayonet: thrust key works, FP lunge animates (gun swings forward and tilts), TP shows the blade on the muzzle (AK-47 and M4A1).
- Gunsmith bench with all five M4A1 slots (ACOG, suppressor, ext mag, M203, M9 bayonet): readable, stats panel OK (`bench-m4a1-all-slots.jpg`).
- Tripod (existing `tripod-shots.js`): emplaced and ground stance, side/front, FP, auto fire with muzzle flash: fine.
- Tests 431 pass, validators 0 errors.

## Open issues (not fixed)
- **M79 ADS**: the leaf-sight frame and breech fill the centre of the screen, the target is mostly hidden (`%TEMP%\ma-visual\shots\launch\l_m79_ads.png`, `launch2\l_m79_ads.png`). Needs a view-model pose tweak (`.mavm`).
- Body hit at gore level 0 vs 2: only captured at 10 m hip fire (`shots\fb2\fb_body_g*`): the wolf is small in frame; no close-up of the spray / fur puff, so that comparison is **not verified**. The scoped body hit at 40 m hit a wall of the old range, not the wolf.
- M4A1 slung with a bayonet: tip near the ear (see above).
- Not captured: gun rack with the M4A1 (rack staging put it behind the bench / off screen), bench with the M4A1 + M203 on the bench top in world view, third-person aiming M79 in flight (grenade too small/fast for the side camera), tripod muzzle smoke at dusk, GL buckshot visuals, impact puffs for wood and leaves at 200 m with the final tuning, sustained-fire smoke in the cave and at dusk after the final tuning.
- The 1280x720 Feedback dialog still touches the top and bottom of the window.
