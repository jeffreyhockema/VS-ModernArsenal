# v06-launchers: M79 and M203 grenade launchers (40x46mm)

Branch `v06-launchers`. Handbook page 21 ("Modern Arsenal 21: Grenade launchers"). Spec summary: DESIGN.md §11.

## What was built

| Piece | What it does |
|---|---|
| **M79** (`gun-m79`, the 15th gun) | Break-action single shot, category `launcher`, caliber `40mm`, steel tier. Folding leaf sight 50-350 m in 25 m steps on PageUp / PageDown (HUD "Leaf 150 m" while aiming). Reload 3.0 s with a break-open view-model clip (latch, barrel tips down 40 degrees, spent case out, round in, snap shut). Ammo key N picks HE or buckshot. Wooden stock, cuboid model through gen-b's material system, camo and a rusted ruin variant (`rustedgun-m79`, loot weight 0.6 = very rare). Third-person poses (new `gl` pose group), rack / ground / shelf transforms. |
| **M203** (`attachment-m203`) | Under-barrel launcher, slot `underbarrel`, fits only the M4A1 (`attributes.attachment.guns`), so it excludes the foregrip and the laser. With it fitted, B cycles auto, burst, semi and **GL**. In GL mode: LMB fires the launcher, R loads one round into it (2.6 s, own view-model clip `gl-load`: the left hand slides the barrel forward, loads, closes), N picks its next round type, PageUp / PageDown its leaf range, and the HUD counter shows the launcher (`1 / 6  HE`, mode "GL"). The rifle's magazine, loaded type and seq are untouched; the launcher's round stays loaded across mode switches, slot changes and saves. Weight: ADS time x1.3, ADS spread x1.1, recoil x0.9, view-model sway x1.35. Removing it at the bench returns its round. |
| **M406 HE** (`ammo-40mm`) | The caliber's standard round (type `fmj`, tag HE). Fired as the projectile entity `grenade40`. |
| **M576 buckshot** (`ammo-40mm-buck4`) | 20 pellets at 269 m/s through the existing pellet system (realistic ballistics flight, pattern, energy damage); the load is `config/ballistics/loads-40mm.json`. In hitscan mode it falls back to the hitscan pellets like the shotguns. |
| **Projectile** (`MAEntityGrenade40`) | Own server flight model (gravity, quadratic drag), ray sweep per 1/60 s step against blocks and creatures. **Arming distance** 14-27 m (random per round, deterministic from the shot seed): inside it the round is a dud (blunt hit 9, it breaks with a clank, no blast), which also stops self-kills. Armed: contact damage 6 plus the shared `Explosion.Do` (blast 26 at the centre, injure radius 5, crater 1.5), so PvP rules, land claims, protected containers and `ExplosionBlockDamage` all apply. |
| **Crafting** | M79: steel launch tube, steel small receiver, stock, steel mechanism, plank (`TrS,_MP`). M203: launch tube, steel mechanism, steel ingot (`T,M,I`). HE: 2 blasting powder, iron ingot, brass ingot -> 2 (`PIP,_B_`). Buckshot: 2 powder, lead ingot, brass ingot -> 3 (`PLP,_B_`). No new gun part was needed. 40 mm cases are **not handloadable** (the tooltip and the handbook say so; no case item is recovered). |
| **Sounds** (CC0) | `weapon/m79-fire1..3` (the "thoomp": pitched-down, low-passed cannon thump + muffled explosion body), `m79-open`, `m79-insert`, `m79-close`, `reload-m79` (what other players hear), `m203-open`, `m203-close`, `explosive/grenade40-dud`. All edited from sources already registered (rubberduck "25 CC0 bang / firework SFX", NenadSimic "Muffled Distant Explosion", rubberduck "100 CC0 metal and wood SFX"); recipes in `tools/soundsrc/recipes.js`, loudness classes in `loudness.js` (M79 fire -27 LUFS max momentary, a bit below the rifle class; handling -30; dud -32). |
| **Test menu / kit** | Automatic: the menu lists every `gun-*`, `ammo-*` and `attachment-*` item (the M79, both rounds and the M203 appear; they sort after the existing entries). |

## Real-world data and sources

| Fact | Value used | Source |
|---|---|---|
| M79 | 2.7 kg empty, 731 mm, 356 mm (14 in) barrel, 76 m/s, max 400 m, effective 350 m, leaf sight 75-375 m in 25 m steps, break action | Wikipedia, "M79 grenade launcher" (https://en.wikipedia.org/wiki/M79_grenade_launcher) |
| M203 | 1.36 kg empty / 1.6 kg loaded, 305 mm (12 in) barrel, 380 mm long, 76 m/s, max 400 m, 150 m point / 350 m area target | Wikipedia, "M203 grenade launcher" (https://en.wikipedia.org/wiki/M203_grenade_launcher) |
| M406 HE | 0.23 kg, 76 m/s (250 fps), 32 g Composition B, M551 point-detonating fuze, arms at 14-27 m (45-90 ft), kill radius 5 m | inetres.com 40mm ammunition table (https://www.inetres.com/gp/military/infantry/grenade/40mm_ammo.html); fas.org M406 (https://man.fas.org/dod-101/sys/land/m406.htm); bulletpicker.com M406 |
| M576 | 20 metal pellets, 24 g in all, 269 m/s (885 fps), effective to about 30 m, 13 of 20 pellets in a 1.5 m circle at 40 m | Wikipedia, "M576 40 mm grenade" (https://en.wikipedia.org/wiki/M576_40_mm_grenade); inetres.com |
| 40x46mm case | aluminium, high-low pressure system | inetres.com, bulletpicker.com |

Derived / chosen numbers (and why):
- **Drag**: no public drag or time-of-flight data (firing tables are restricted). k = 0.5 rho Cd A / m with Cd 0.32 (40 mm, 0.23 kg) gives k = 0.00107 /m and the published 400 m maximum range at about 42 degrees, 9.5 s of flight. Unit tested (380-430 m).
- **Pellets**: 1.2 g = 18.5 gr each, close to #4 buckshot by weight, so the round uses the existing `buck4` ammo type key (tag BUCK). Pellet diameter 5.9 mm is an estimate (a lead-alloy sphere of that mass); BC from the mod's sphere form factor 1.85. Damage 1.1 per pellet at the muzzle (about 22 for a full pattern; the R870 00 buck is 28): M576 carries about a third of a 12 gauge 00 shell's energy, but a 40 mm launcher that cannot hurt anything at 10 m is no fun. **Fun over pedantry, said openly.**
- **Blast**: "in line with the frag grenade" (M67: 30 / 5 m / crater 2). The M406 carries 32 g of Comp B against the M67's 180 g, but both list a 5 m kill radius (the fragments do the work), so the radius stays 5 m and the centre damage (26) and crater (1.5) are smaller.
- **Leaf range**: the user's 50-350 m (the real M79 leaf reads 75-375 m), in the real 25 m steps.
- **M203 length**: the model is 198 mm, not 380 mm: the M16-length launcher does not fit between the magazine well and the front sight base of the mod's M4A1 (the carbine version, M203A1, has a 230 mm barrel). Gameplay numbers use the M203 data above.
- **Velocity vs barrel**: the high-low pressure system makes the velocity nearly independent of barrel length, so the M203 shares the M79's 76 m/s (`velPerMm` 0).

## Design decisions

- **Routing, not a parallel weapon system.** The M79 is an ordinary `MAItemFirearm`: magazine of 1, reload, ammo types, durability, jams, seq acknowledgement, DisabledGuns, test menu all come for free. Only the shot is routed: a round whose ammo item names a `projectile` is launched as the entity, everything else stays a ballistic shot.
- **The M203 lives on the host stack.** Its round is four stack attributes (`ma:gl`, `ma:gltype`, `ma:glstype`, `ma:glzero`) written only by the server; the GL mode is one extra index of `ma:mode`, so no new packets: GL fire reuses `FirePacket` (the server routes by the stored mode; ordered TCP makes the preceding mode switch arrive first), GL reload / ammo / zero reuse `GunActionPacket`, and the launcher's reload events are ordinary `GunEventPacket`s tagged `Type = "gl"`. **networkVersion does not need a bump** for this stream (no packet layout changed; the config gained a block, which is JSON-synced).
- **Two hands.** The rifle reload / unjam and the launcher reload exclude each other; firing the rifle waits for a launcher reload. A jammed or broken rifle does not stop the launcher (separate mechanism).
- **Leaf sight = the zero system.** `Zeroing.For` returns a "leaf" sight for the 40 mm caliber, so PageUp / PageDown, the HUD and the server's validated `ma:zero` work unchanged for the M79. The lob elevation for the selected range is solved with the same flight model the entity flies (`Grenade40Flight.LeafAngle`, cached), so the crosshair marks the impact at that range on level ground. As with the rifle zero, the server accepts the client's direction within the existing aim-lag tolerance.
- **Arming distance** is drawn per round from the shot seed (deterministic, so a replay gives the same result), configurable, and counts path length (the fuze arms on rotations, i.e. distance flown).
- **No item from a dud**: a round that hit inside its arming distance breaks (picking a live round back up would be an exploit and is not how a broken fuze works).

## Files

New (own): `ModernArsenal/src/Launchers/{LauncherRules,LauncherConfig,LauncherUtil,LauncherTooltip,LaunchersModule,MAEntityGrenade40}.cs`, `src/Firearms/Server/FirearmServer.Launchers.cs`, `src/Firearms/Client/FirearmClient.Launchers.cs`, `tests/ModernArsenal.Tests/LauncherTests.cs`, `tools/datagen/gen-v06-launchers.js`, `tools/modelgen/gen-v06-launchers.js`, `tools/modelgen/gen-v06-launchers-misc.js`, `docs/lang-keys-v06-launchers.json` (generated), all generated assets (`itemtypes/gun/m79.json`, `itemtypes/attachment/m203.json`, `itemtypes/launcher/*`, `itemtypes/rustedgun/m79.json`, `entities/grenade40.json`, the four recipes, `config/ballistics/loads-40mm.json`, `config/handbook/21-modernarsenal-launchers.json`, `config/mountpoints/m79.json`, shapes, textures incl. camo / rust, sounds).

Shared files touched (every hook marked `v06-launchers`):

| File | Hook |
|---|---|
| `src/ModernArsenalSystem.cs` | `new Launchers.LaunchersModule()` in the module list (after Explosives) |
| `src/Config/ArsenalConfig.cs` | `Launchers` block (+ one Sanitize line) |
| `src/Shared/AttachmentUtil.cs` | `CanAttach`: attachment `guns` list |
| `src/Shared/FirearmProps.cs` | `EjectsCasings` false for 40 mm |
| `src/Firearms/Ballistics/Zeroing.cs` | leaf sight for 40 mm |
| `src/Firearms/Server/FirearmServer.cs` | ctor/Dispose (GL timer), `HandleFire` (GL route, launcher switch, rifle waits for a GL reload, M406 launch, FX flag), `HandleAction` (GL actions) |
| `src/Firearms/Client/FirearmClient.cs` | frame update, ADS blocked while loading the M203, `CurrentMode`, `HandleTrigger`, `FireOne` (M406), ammo / reload / fire-mode keys, GL events, observers' FX (no backblast for 40 mm), HUD, Equip / Unequip / Teardown |
| `src/Firearms/Client/FirearmClient.Ballistics.cs` | zero keys + zero HUD (GL range, leaf also in hitscan mode) |
| `src/Firearms/Client/ViewModel/{ViewModelAnimator,ViewModelMeshes,ArmsRig}.cs` | `SwayMult`; `GripGl` flag -> left hand on the new `gripLgl` anchor with the M203 |
| `src/Firearms/MAItemFirearm.cs`, `MAItemAmmo.cs` | tooltip lines (leaf, HE blast, M203 state, not reloadable; no "slug" line for HE) |
| `src/Gunsmith/InventoryGunsmith.cs` | removing the M203 returns its round (`ReturnItem` split out of `ReturnRounds`) |
| `tools/datagen/gen.js` | one line: runs `gen-v06-launchers.js` |
| `tools/datagen/gen-guide.js` | 40 mm caliber name and rounds, attachment `guns` filter, "no attachments" for slot-less guns |
| `tools/datagen/gen-rusted.js` | `m79: 0.6` loot weight (the others' share shrinks marginally) |
| `tools/merge/validate-json.js` | m79 sounds, m203 shape, grenade40 entity in the allowed lists |
| `tools/modelgen/gen-b.js`, `tools/modelgen-misc.js` | one `require` line each |
| `tools/shapepreview/derive-transforms.js`, `derive-anchors.js`, `viewmodel-emu.js`, `emu-render.js`, `tools/tppose/gen-tppose.js` | m79 entries, `gripLgl`, `gl` pose group |
| `tools/soundsrc/{recipes,loudness,docs}.js`, `fetch.sh` | appended recipes / classes / labels (no new downloads) |
| `config/viewmodel.json` (hand-maintained) | `guns.m79`, `clips.m79-reload`, `clips.gl-load`, `guns.m4a1.clips.glReload` |
| `docs/DESIGN.md` (§11), `docs/API_NOTES.md` (own section) | appended |

Regenerated by the pipeline (expected diffs): `lang/en.json`, `docs/lang-keys-{guide,rusted}.json`, `patches/handbook-extra.json`, `patches/player-tppose.json`, `tools/tppose/tppose.json`, `config/rustedloot.json`, `config/camo.json` (unchanged content for other guns), `CREDITS-SOUNDS.md`, `docs/SOUNDS.md`, `docs/reports/sounds-sourced.md`. **`README.md` was regenerated by `process.js --docs` (sound credit rows) and reverted**: the integration pass should re-run `node tools/soundsrc/process.js --docs` or apply the README rows below.

## Config and keys

`ModConfig/modernarsenal.json` gains:
```json
"Launchers": { "Enabled": true, "DamageMult": 1.0, "BlockDamageRadiusMult": 1.0, "ArmingMinM": 14.0, "ArmingMaxM": 27.0 }
```
`DisabledGuns` accepts `m79` and `m203`. No new hotkeys: B (fire mode, now also GL), R (reload / load the M203 in GL mode), N (ammo type / the M203's next round), PageUp / PageDown (leaf range). No new client options. No `ConfigVersion` change (new fields default in).

## Tests

`tests/ModernArsenal.Tests/LauncherTests.cs` (25 tests): arming window, determinism and duds at point blank; flight (400 m maximum range, the leaf angle lands at 50/100/200/350 m, monotone angles, saturation beyond range); leaf steps; fire-mode cycling without / with the M203 (auto, burst, semi, gl, wrap; stale GL index after removal; single-mode guns); the M203 round bookkeeping (separate from the magazine, one round, type kept across mode switches, swap, defaults not stored, clamping); config sanitising; no casings for 40 mm. Full suite: 305 passed.

## Real-client check (one AutoShot run)

One short AutoShot run (10 shots, shared lock taken and released) in the real 1.22.7 client: M79 hip, ADS (sight picture through the raised leaf aperture), the break-open reload at clip times 0.15 / 0.32 / 0.6 / 0.8 (barrel tipped down, round extracted and inserted), third person; the M4A1 with the M203 at the hip, ADS, the `gl-load` clip and third person; an M406 fired from the M79. All captures rendered and no mod error was logged; the shot was accepted by the server (the counter went to 0, the HUD shows the HE tag). The only exception is the known vanilla `GuiScreenRunningGame.RenderToPrimary` NRE when the harness quits (see gore-w2.md). Not confirmed by the screenshots: the grenade in flight and its explosion (the round is 4 cm long and the third-person camera was behind the player's head), and the M203 itself in the first-person hip view (it sits under the handguard and is hidden by it from the eye; the emulator close-ups show it and the left hand on it). The `gl-load` clip moves the gun only a little at the captured times.

## Known gaps and risks (honest list)

- **Real client: one screenshot run only (above).** Otherwise boot test, validators, unit tests and the emulator previews (`tools/shapepreview/out/v06/*.png`, `out/vm/m79.png`, `arms-m79.png`, `m4a1-m203.png`, `arms-m4a1-m203.png`, `out/emu/mod-gun-m79.png`, `tools/tppose/out/m79.png`). The grenade entity is flown by the server without a physics behaviour; its drawing through `interpolateposition` is expected to work like the rocket's but is unverified. Firing, the GL mode switch, the HUD and the reload clips need the in-game checklist below.
- The view model does not tilt the gun up to the leaf angle in ADS: the shot goes up, the sight picture stays level (the crosshair is the aiming point at the set range). A visual leaf-sight tilt would be a polish item.
- The M203 barrel does not visibly slide in the view model (it is part of the attachment mesh); the `gl-load` clip moves the hand and tilts the gun. A slide needs the attachment split into a moving part in `ViewModelMeshes`.
- Observers see the M203 muzzle flash at the rifle's muzzle (the `ShotFxPacket` has no launcher flag) and hear the M79 fire sound; the shooter sees it at the launcher's muzzle.
- `GunOverrides["m79"]` also changes the M203's shots (the M203 borrows the M79's profile: velocity, pattern, buckshot damage). Documented, cheap; a separate `m203` override key would need FirearmStats work.
- The M576 pattern is the shotgun-style pattern (1.6 in/yd); the real round puts only 13 of 20 pellets in 1.5 m at 40 m, which the centre-heavy sampler approximates.
- lang-coverage reports the new keys as missing in the 8 translations (expected) and `handbook-extra-slots-m4a1` / `handbook-bench-text` / `handbook-extra-firedby-ammo` with a link-count mismatch (the English gained the M203 link).
- `fetch.sh` fails on Windows at its first line (Git Bash tar cannot read the 7z): a pre-existing problem, not touched.
- `gen-showcase.js --merge-lang` overwrites the numbered showcase title until `merge-lang.js` runs again (pre-existing; the release order already handles it).

## In-game checklist for the integration pass

1. `/arsenal kit` or F8: M79, both 40 mm rounds and the M203 appear; tooltips show the leaf range, the HE line and "cannot be reloaded".
2. M79 + HE: aim at flat ground ~100 m away with the leaf at 100 m: the grenade lands near the crosshair; set 50 / 200 / 350 m and watch the arc. HUD shows "Leaf 100 m" while aiming.
3. Fire HE at a wall 8 m away: no explosion, a clank, the round breaks, you take no damage. At 30 m: explosion, soft blocks break, stone does not; a claimed area stays intact.
4. N switches to buckshot (reload swaps the HE round back into the inventory). Buckshot at a drifter at 10 m: pellet hits, gore, the target dummy shows ~1 per pellet.
5. Reload clip: barrel tips down, case out, round in, closes; sounds open / insert / close. Third person: two-handed shouldered pose, the reload pose.
6. M4A1 at the bench: the M203 fits only the M4A1 (AK-47 refuses), the foregrip slot is taken. The left hand rests on the launcher in first person.
7. B cycles AUTO, BURST, SEMI, GL (HUD "GL", counter "0 / n HE"). R in GL mode loads the launcher (clip + m203-open / -close), LMB fires; the rifle's magazine count is unchanged when switching back. Reload the rifle in rifle mode, switch to GL: the round is still there. Slot away and back, relog: still loaded.
8. GL with buckshot (N in GL mode), GL leaf range with PageUp / PageDown in GL mode (separate from the rifle's ACOG zero).
9. Remove the loaded M203 at the bench: the round comes back.
10. Server config: `Launchers.Enabled false` blocks both; `DisabledGuns m203` blocks only GL; `ArmingMinM 0` makes point-blank shots explode.
11. Multiplayer: another player sees the grenade fly, the explosion, hears the thoomp and the remote reload sounds.

AutoShot shot-list ideas: `m79_hip`, `m79_ads` (leaf sight picture), `m79_reload` clipT 0.2 / 0.4 / 0.7, `m4a1_m203_hip`, `m4a1_m203_glload` clipT 0.3 / 0.5, `tp m79` aim and reload poses, the grenade in flight (`fire` + a sequence of 10 frames), the bench with the M203 on the M4A1.

## Proposed text for the shared docs (integration pass applies it)

**README (features list):**
> - **Grenade launchers.** The M79 (break-action, leaf sight 50-350 m on PageUp / PageDown) and the M203 under the M4A1's handguard (the fire-mode key adds GL; R loads it, its round is kept separately from the magazine). 40x46mm M406 HE grenades fly a real 76 m/s arc and only arm after 14-27 m (closer, they hit and break); M576 buckshot is a short-range shotgun load. Steel tier; 40 mm cases cannot be reloaded.

**README (server configuration):**
> - `Launchers` (`Enabled`, `DamageMult`, `BlockDamageRadiusMult`, `ArmingMinM`, `ArmingMaxM`): the 40 mm launchers; `DisabledGuns` also accepts `m79` and `m203`.

**README sound credits** (rows regenerated by `process.js --docs`): P3 and P4 gain `weapon/m79-fire1..3`; P13 (metal and wood SFX) gains `weapon/m79-open`, `m79-insert`, `m79-close`, `reload-m79`, `m203-open`, `m203-close`, `explosive/grenade40-dud`.

**CHANGELOG:**
> - Added the M79 grenade launcher and the M203 under-barrel launcher for the M4A1 (GL fire mode, its own round), with M406 HE (arming distance 14-27 m, lobbed 76 m/s flight, leaf sight) and M576 buckshot rounds. New handbook page 21. Server options in the `Launchers` block.

**FAQ:**
> **My grenade did not explode.** The M406 fuze arms only after 14-27 m of flight, like the real one. Closer than that it hits like a stone and breaks. Use buckshot up close (or set `Launchers.ArmingMinM` / `ArmingMaxM` on your server).
> **How do I aim the grenade launcher?** Set the leaf sight to the target's range with PageUp / PageDown (50-350 m), then put the crosshair on the target. On the M4A1, press the fire-mode key until the HUD shows GL.
