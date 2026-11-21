# Final QA round before 0.3.0 (in-game, AutoShot)

Real client, VS 1.22.7, 1600x900, FOV 70, scratch data path (`scratchpad\vsclient-qa`, login copy deleted afterwards with
`run.ps1 -Cleanup`, `multipleInstances` on, nothing under `%APPDATA%\VintagestoryData` touched, no other process touched).
Builds: `run.ps1 -BuildTag qa` from the current tree (it includes the leftovers fixes: version 0.3.0, the VTML escapes,
the explosive sounds through `GunSoundPacket`, the ~52-particle gore budget). Seven client sessions, about 870 captures:

| Session | Shots | What |
|---|---|---|
| UX | 47 | first-hold tips, all 11 guide pages + an item page (top and scrolled), `.maconfig`, bench + Settings, F8 creative / survival, `/arsenal status`, `/arsenal menu`, tips status, `.maconfig list`, `.arsenal settings` |
| FP | 298 | 14 guns x hip / ADS / sprint / reload strip (or shell + pump) / inspect, foregrip x 6 guns, 12 optic combos at hip + ADS (sky and wall), 10 camo finishes, 14 rusted guns in hand, attachments, fire frames |
| TP | 94 | M4A1, M1911, RPG-7, Barrett (+ SCAR-H, UMP45): hold / aim / sprint / reload, front / side / back, aim up and down, fire |
| Gore | 256 | the repo `gore` preset (drifter / wolf / bear / dummy x M1911 / M4A1 / Barrett, headshots, point blank, lens, wall splats, RPG, night, cave, steel / gel / melon) + ADS Barrett headshots, an RPG into a group, decal walls (wood / granite / glass), dummy holes, grenades |
| Art | 28 + 29 | gun racks (14 guns, 13 rusted, 4 camo), bench, every ammo type and attachments on the ground, hotbar icons |
| Release | 45 | survival HUD with real ammo, the release picks |

Tooling: a scratch-only helper mod (`scratchpad\qa\qatest`, not in the repo) adds `/qa place|fill|rack|dropat|anchor|tpa|tpr`
and `/qa ui handbook|cmd|chat|f8|bench|benchsettings|scrollhb|closeall`, driven from the shot lists' `cmds` (same process, so the
server command can queue client UI actions). Worth porting into `AutoShot.cs` (racks, anchors, UI) for the next rounds.

Curated captures: `docs/screens/qa/` (`d*` = defect evidence, `ux-*`, `fp-*`, `tp-*`, `gore-*`, `art-*`). Release picks:
`docs/screens/release/` (MODDB.md updated).

## Defects, ranked

Severity: **High** = a feature visibly does not work; **Medium** = obvious to players, should be fixed for 0.3.0 if cheap;
**Low** = polish.

### High

**H1. The red dot sight has no dot and an opaque window at ADS** (every gun: M4A1, AK-47, MP5, R870, M249, Desert Eagle).
`d01-reddot-ads-opaque-no-dot.jpg`, `d01b-reddot-vs-acog-ads.jpg`, `d01c-optics-ads-all.jpg`.
At full ADS the shooter looks into a dark brown square with only the vanilla crosshair in it; nothing behind the sight is visible.
- Root cause: Batch C put `lensclear.png` (alpha 120/170) on the rear window face. The view-model renderer draws it opaque.
  It also removed the painted dot from `reddotlens.png` ("the dot comes from the ADS overlay"). No such overlay exists:
  `config/viewmodel.json` `opticOverlay` only has `attachment-acog`. (Before Batch C there was never a dot either, only the blue "sticker".)
- Fix:
  1. Rear window: drop the texture from the `lens_rear` face of `shapes/item/attachment/reddot.json` (generator `tools/modelgen-misc.js`), or make `lensclear.png` alpha 0 so the alpha test discards it. The window must be see-through.
  2. The dot: add a dot-only overlay that does NOT hide the gun. For example `viewmodel.json` `opticDot: { "attachment-reddot": { color, sizePx } }`, drawn by `OverlayRenderer` at the screen centre when `Ads.T > 0.9`, without touching `HideHeldGun`. Alternatively, add a 1x1 u emissive red element (glow 255) on the sight axis at the front lens.

### Medium

**M1. Scoped shots fill the scope with big pale/white squares for 150-300 ms.** Seen on Barrett ADS headshots and on the
steel plate.
`d02-scope-pale-squares-headshot.jpg`, `d02b-scope-pale-squares-steel.jpg`.
- Root cause (guess): the own muzzle smoke and brake-blast puffs (and possibly glints/sparks) spawn about 1 m from the eye. The scope FOV (~6x) magnifies them into 100 px flat quads. Leftovers made the mist quads slightly larger.
- Fix: while the scope overlay is up (`FirearmClient.HideHeldGun`), skip the own-muzzle smoke/blast particles or spawn them 2+ m ahead. Give smoke and mist a soft round texture instead of flat squares.

**M2. The scoped shot frame shows a huge muzzle glow and a giant brass casing inside the scope.**
`d03-scope-shot-frame-flash-casing.jpg`.
- The gun is hidden at full ADS, but the flash sprite/light and the ejected casing are still spawned at the (hidden) gun.
- Fix: suppress casing ejection and the flash sprite while `HideHeldGun` is true.

**M3. The `.maconfig` dialog is taller than a 900 px window.** Its title bar and close button are off-screen.
`d04-maconfig-overflow.jpg`. This happens with the copied user settings (GUI scale), from both `.maconfig` and the bench Settings button.
- Fix in `src/Config/ClientConfigUi.cs` `Compose()` (2 columns x 16 rows x 34 px), pick one:
  - 3 columns;
  - rowH 26-28;
  - put the rows in a clipped, scrollable inset (`AddInset` + `BeginClip` + `AddVerticalScrollbar`).
- Sliders also show no value. A value label next to each slider would help.

**M4. The target dummy never shows bullet holes from real shots.** Only the damage numbers and a few splinters appear.
`d05-dummy-no-holes.jpg`, `d05b-dummy-hits-numbers-only.jpg`.
The handbook targets page promises "Hits leave bullet holes in the wooden dummy". W2 only showed dummy holes through the `.madecals attach` dev command, and W4 already noted "not visible yet".
- Root cause (guess): the W3 wound path never runs for `modernarsenal:targetdummy`. Either the `magore` behaviour is not added to it, or the dummy's damage hook returns before `BodyServer` records the wound.
- Fix: give the dummy entity the `magore` behaviour (material `wood`, woundSet `hole-wood` already map it in `config/gore/materials.json`) and check that `GoreAttr` wounds attach.

**M5. Long-gun hotbar and inventory icons are 3-4 px slivers.** Triage D2 was not done.
`d07-hotbar-long-gun-slivers.jpg`. Pistols fill the slot; the M40A3, Barrett, M249, RPG-7, 870 and SPAS are thin lines.
- Fix: in the `tools/shapepreview/derive-transforms.js` GUI pose, rotate long guns about -35 deg onto the slot diagonal and scale them to about 90 % of the diagonal.

**M6. Blue / teal / green slivers on the ACOG and scope oculars at hip.**
`d06-optic-ocular-blue-teal-slivers.jpg`. The Batch C lens rule did not reach the ocular/eyepiece ring side faces.
- Fix in `tools/modelgen-misc.js`: apply the lens rule (housing material on non-outward faces) to the `ocular*` / `eyepiece*` / lens-ring elements of `acog` and `scope`.

**M7. Third-person guns still read at about half size.** Triage D1 was not done.
`tp-m4-m1911-rpg-barrett.jpg`, `tp-hold-sprint-reload.jpg`. The Barrett and M4 look like toys next to the seraph.
- Fix: raise the TP size per category in `derive-transforms.js` `CAT`, re-derive, then re-run `gen-tppose.js` (hand IK) and check `.tfedit`.

### Low

1. **Bench "Gun Repair Kit" label wraps inside a 60 px box.** "Kit" overlaps the slot and "Repair" is lost. `d08-bench-gun-kit-label.jpg`.
   - Fix: `src/Gunsmith/GuiDialogGunsmith.cs` line 63, `kitLabel` width 60 -> about 140 (check the restore view too).
2. **Handbook "Attachment slots" and caliber lines lose the space after the bold label** ("Optic:ACOG Sight"). `ux-handbook-pages-b.jpg`.
   - VTML drops the whitespace-only text between `</strong>` and `<a>`.
   - Fix: `tools/datagen/gen-guide.js` lines 220 and 243, put the space inside the bold (`<strong>Optic: </strong>`), then regenerate.
3. **Muzzle smoke draws as large flat translucent squares against light backgrounds** (the wall). `d09-smoke-flat-square.jpg`.
   - Fix: a soft round smoke texture or alpha falloff (same fix as M1).
4. **Mid-inspect (t ~ 0.4) several guns float with no hands**: MP5, UMP45, M4A1, SCAR-H, Barrett, M249, and the Desert Eagle in the cave run. `d10-inspect-t40-no-hands.jpg`. It was already like this in the fp-arms round (M4).
   - Fix: keep the left-hand IK target on the handguard during the inspect roll (`config/viewmodel.json` `clips.inspect`).
5. **Rusted guns in first person use the vanilla lantern pose**: a small gun in the lower right, a bare vanilla arm, half hidden under the hotbar. `d11-rusted-gun-fp-small.jpg`.
   - Fix: triage D4, a dedicated `-fp` hold / `tpHandTransform` for `rustedgun-*`.
6. **Camo finishes**: `d12-camo-gilded-rustred-moss.jpg`.
   - Gilded still reads as flat sand tan, with no metallic value ramp at hip.
   - Temporal Rust on the AK-47 is hard to tell from factory (the wood was already orange).
   - Forest Moss gives the 870 forend a saturated lime colour.
   - Fix: `tools/texgen/camo.js`, camo-defs (gilded highlight ramp, moss palette).
7. **Pistols on the rack float between the pegs.** The pegs sit at the rack edges, the pistols are centred and touch neither. `d14-racks-all-guns-rusted-camo.jpg`.
   - Long guns rest correctly and no magazine pokes through.
   - Fix: `src/Showcase/RackLayout.cs`, use inner peg positions (or a peg pair) for pistol rows.
8. **`.maconfig` FOV label wrapped into the next row**: "Gun field of view (0 = default)" overlapped "Keep vanilla hands". **Fixed** (lang only): `docs/lang-keys-polish.json` now overrides `ViewModelFov` to "Gun FOV (0 = default)", and `merge-lang.js` updated `en.json`. Translations are unchanged.
9. **`.maconfig` and `.arsenal settings` print an empty chat line** (`TextCommandResult.Success()` without a message).
   - Fix: return a short lang message, or open the dialog without a result line.
10. **TP aim down folds the whole upper body forward** (full `TpAimFollow`). At -35 deg it reads as a bow. `d13-tp-aim-side-down-front-rpg.jpg`.
    - Taste: clamp the downward follow (for example `Follow` 0.6 or `MaxDeg` 25 when pitching down).
11. **Attachments on the ground are tiny specks** at 2 blocks (`groundTransform` scale). `art-bench-ammo-attachments-ground.jpg`.
12. **The default new character's shirt tints the FP sleeve almost white**: it looks washed out (`ux-tip-firearm.jpg`). The field-jacket look only appears with no upper-body garment.
    - Consider a minimum darkness for the sleeve tint.
13. **UMP45 ADS**: the rebuilt rear sight ears are each about 1/8 of the screen wide and frame the front post heavily (`fp-smg-m4-hip-ads-sprint.jpg`). The alignment is correct.
14. **Harness only**: every AutoShot quit (7/7) ends in the vanilla `GuiScreenRunningGame.RenderToPrimary` NullReferenceException, after the mods are unloaded ("Loaded Mods:" empty).
    - Not seen in a manual quit (not tested).
    - One manual "Save and quit" in a normal install would rule it out.

## Checklist results (the task's six points)

1. **FP with gloved arms (14 guns)**: hip, ADS, sprint, reload strips (shell + pump for the shotguns) and inspect were captured and looked at.
   - The hands sit on the guns after the art batches.
   - UMP45 (moved 1.7 u): the left hand is on the front of the handguard at hip, the ADS sight picture is centred, and the reload is hand-driven (`fp-ump45-hip.jpg`, `fp-ump45-reload.jpg`).
   - SCAR-H (`fp-scarh-hip-ads-reload-inspect.jpg`): fine.
   - R870, M40A3, SPAS, M249 and M4 (stock changes): reload strips look right (`fp-reload-strips-long-guns.jpg`).
   - Foregrip and attachments are fine.
   - Only inspect mid-frames (Low 4) have no hands. At hip the right hand is below the screen edge for long guns, as in the fp-arms round.
2. **Third person**: rifle, pistol, RPG and Barrett front / side / back, aim up and down, fire: two-handed and shouldered.
   - The guns are still small (M7) and aim-down bends a lot (Low 10).
   - `tpDist` is still not honoured by the harness, so the TP release images are 2x crops.
3. **Gore**: works end to end.
   - Drifter / wolf / bear hits with all three calibres (the drifter's ichor is purple).
   - Severs: wolf head at point blank and scoped (`gore-pointblank-sever-gun-blood.jpg`, `gore-ads-headshot-sequences.jpg`).
   - RPG gibs into a group (`gore-headshots-rpg.jpg`).
   - Holes on wood and granite. Glass breaks, because "bullets break glass" is on (`gore-decal-walls-dummy-grenades.jpg`).
   - Steel plate swing and topple, gel holes and burst, melon burst, gun blood flecks and the scope lens smear (`gore-targets-gun-blood-lens.jpg`).
   - The sprays at the new budget (about 52 particles) look the same as the W1 sheets: sparse at 4-6 blocks, but clearly read. Compare `docs/screens/gore/w1-m4a1-creatures.jpg`.
   - The vanilla red hurt flash tints creatures for about 200 ms in the 150 ms frames (not ours).
   - Defects: dummy holes (M4), scope squares (M1/M2).
4. **Art**:
   - Racks with all 14 guns, 13 rusted guns and 4 camo guns: nothing floats except the pistols (Low 7) and no magazine pokes through.
   - Optics at ADS: the ACOG reticle overlay **is** present and aligned. The triage note was a capture-timing artefact. The red dot is broken (H1).
   - Bench, ammo trays (the per-calibre card tints read), camo (Low 6), rusted guns in hand (Low 5).
5. **UX**:
   - Tips, all verified in game: firearm, settings (45 s later), bench (looking at it), noammo, rusted, grenade; `.arsenal tips status` = "6 already shown".
   - `.maconfig` opens with **no** "closing tag" VTML error. Zero in all 7 sessions, including the handbook load that triggered it for WS-B.
   - The handbook renders "Settings > Controls" correctly, and the `<hk>` tags draw as key caps (`ux-handbook-controls-settings-gt.jpg`).
   - The bench Settings button opens `.maconfig`.
   - F8: opens in creative; in survival it is refused with the red toast, and `/arsenal menu` is refused in chat.
   - `/arsenal status` prints 0.3.0 and every switch.
   - All 11 guide pages and an item page (extraSections: ammo, slots, also found) render with working link styling. Low 2 is the only text issue.
6. **Logs**: **zero** Error or Warning lines from the mod in all 7 client and server logs (`[ModernArsenal]`, patches, lang, VTML). The old `LoadSounds` Fatal is gone. The only Fatal is the harness quit (Low 14).

Leftovers confirmations (lead's request):
1. `.maconfig` opens with no VTML error in the log: confirmed.
2. The handbook still shows "Settings > Controls" correctly: confirmed.
3. Gore sprays still look good at the lower count: confirmed (same read as before, no regression).
4. Grenade/rocket explosion sounds: **not verifiable by ear** (harness volumes are 0).
   - The RPG detonations ran through the new `GunSoundPacket` path with no client or server error or warning.
   - The frag / flash throw could not be driven by the harness: releasing the right mouse button after a cook is not seen by the grenade code, so the grenade stayed in hand.
   - Needs one manual check with sound on: throw a frag and a flashbang, fire an RPG, and move `WeaponVolume` to confirm the scaling.

## Release screenshots (`docs/screens/release/`, MODDB.md table updated)

01 M4A1 hip (survival HUD 30 / 64), 02 M4A1 ACOG ADS on a wolf, 03 AK-47 muzzle flash, 04 M1911 at night, 05 870 shell
feeding, 06 M249 reload (cover open), 07 M40A3 bolt, 08 Desert Eagle inspect in torchlight, 09 SCAR-H Temporal Rust,
10 gun racks, 11 Gunsmith Bench (2x crop), 12 third-person M4A1 (2x crop), 13 third-person RPG-7 (2x crop), 14 every ammo type
(crop), 15 handbook guide page, 16 **the one gore shot**: a wolf hit by a 5.56 round (standing, blood on the ground, no
dismemberment). No red-dot ADS image on purpose (H1).
