# Modern Arsenal: premium-quality audit and plan (v0.2.0)

> **Screenshots:** the images this report refers to were removed from the repository in the 0.500 cleanup (they remain in the git history).

Author: product/UX lead audit (read-only). Date: 2026-11-21. Scope: the whole mod as a new player, a server admin and a ModDB visitor would meet it, plus the code/tooling health that keeps it "premium" across updates.

**Ground rules for the implementing agents**
- **Do not touch** `src/Gore/**`, `docs/GORE_ARCHITECTURE.md`, the files the gore plan assigns to its workstreams (§4 of GORE_ARCHITECTURE: `ShotResolver.cs`, `Explosion.cs`, `MAEntityRocket.cs`, `FirearmClient.cs`, `ViewModelMeshes.cs`, `ArsenalConfig.cs`, `ClientConfig.cs`, `ClientConfigUi.cs`, `config/configlib-patches.json`, `AutoShot*.cs`, `make-shotlist.js`, `MAEntityTargetDummy.cs`, `TestCatalog.cs`, `TestKit.cs`). The gore plan also says: "Nobody else edits Firearms, Explosives, Config or Debug files".
- **Do not touch** the art pass: `tools/modelgen/**`, `tools/modelgen-misc.js`, `tools/modelgen-rack.js`, `tools/texgen/**`, `tools/texgen-misc.js`, `assets/modernarsenal/shapes/**`, `assets/modernarsenal/textures/**`.
- Anything that needs those files is in **Phase 2** (§4.4) and starts only after the gore integration and art pass land.
- New C# features go into **new folders with their own `ModSystem`** (VS discovers every `ModSystem` in the DLL), so `ModernArsenalSystem.cs` (currently modified by gore) needs no edit.
- Lang: put new strings in `docs/lang-keys-polish.json`. Do not run the full `tools/datagen/gen.js` while the art pass is running. Use the lang-only merge tool from item A0.

---

## 1. What "premium" means for a Vintage Story mod

Sources: ModDB pages and comment threads of Carry On, Firearms (Maltiez), Gearlock, Overhaul lib / Combat Overhaul, ConfigLib, BetterRuins and Sound Physics Adapted; the VS wiki (Modinfo, Controls, Remapper, EnumSoundType API docs); and the earlier `docs/reports/feature-ideas.md` research (Rusty Shell, Century Arms, More Smoke and Powder). Key URLs: https://mods.vintagestory.at/carryon, https://mods.vintagestory.at/firearms, https://mods.vintagestory.at/show/mod/60282 (Gearlock), https://mods.vintagestory.at/overhaullib, https://mods.vintagestory.at/configlib, https://mods.vintagestory.at/betterruins, https://wiki.vintagestory.at/Modinfo, https://wiki.vintagestory.at/Modding:The_Remapper.

### What the best-loved mods do
- **Their page is a manual.** Overview, install ("required on server and every client"), a controls table, config docs, compatibility, known issues/FAQ, a changelog per release with an exact game version, screenshots plus a video, and links to the issue tracker, Discord and source. Carry On is the reference page.
- **They teach in game.** A handbook guide page is the norm. Gearlock added one because "reloading not explained anywhere in game" was its top complaint, and Firearms got the same complaint.
- **Configuration is optional and documented.** ConfigLib is a soft dependency, every option has a comment, the server config path is stated and hot reload is supported.
- **They have no or few hard dependencies.** Players praise standalone mods, call Overhaul lib "dependency hell", and ask for gun mods that do not require Combat Overhaul.
- **They ship stable releases.** Semver, each release tagged to a game version, "back up your world" and "what happens if you remove it" notes, and no retracted releases.
- **They are polite with input.** All keys are rebindable, keys are documented, there are escape hatches (Carry On's Alt+K), and they avoid colliding with popular mods.

### What players complain about in weapon mods (evidence: Firearms, Gearlock, Rusty Shell and Overhaul lib comment threads)
1. Reloading and ammo flow are not explained, controls are undiscoverable, and it is unclear where to get the schematic or ammo.
2. Update lag: worlds fail to load on the new game version.
3. Dependency and server boot problems: missing libraries, "DLL has no ModSystem", and NREs on world load.
4. Keybind clashes: Radial Menu uses hold-R, and Carry On, XSkills and GPU overlays use Alt+F keys.
5. Aim discomfort: FOV change on aim ("let me disable it"), clipping, and the cursor reset while reloading.
6. Missing feedback: no bullet holes or smoke, and no reload sounds.
7. Not working with storage and inventory: display cases, tool straps, ammo kept in the backpack.
8. Crashes in edge cases, such as bayonet melee.
9. Loss of trust: hidden code, retracted releases.

### The checklist (used in §2)
Grouped as A First run, B Controls, C Completeness, D Feedback, E Settings, F Server admin, G Localization, H Accessibility, I Audio, J Robustness, K Compatibility, L Performance, M Release, N Code health.

---

## 2. Audit: Modern Arsenal against the checklist

Legend: ✅ meets the bar, ⚠️ partly or needs verification, ❌ missing. Evidence is a file:line, a measurement or a report.

### A. First run and onboarding
| # | Item | Status | Evidence / note |
|---|---|---|---|
| A1 | Handbook guide page(s) | ✅ | 3 pages: `config/handbook/00-modernarsenal.json`, `01-…-rusted.json`, `02-…-showcase.json`. They are dense single walls of text (`lang/en.json:182` is about 4,000 characters). |
| A2 | Guide shows the player's real keys | ⚠️ | The mouse uses `<hk>leftmouse</hk>`, but the text says "Press R … B … N" (`en.json:182`), so it is wrong after a rebind. The inspect key (I) is never mentioned. |
| A3 | Guide links to items (clickable) | ❌ | No `<a href="handbook://…">` anywhere in the guide text. |
| A4 | Progression path for a survival newcomer | ⚠️ | The guide explains crafting but not "what to do when you cannot smelt iron yet". Early access already exists and is not surfaced: the survival-goods trader sells an M1911 and .45 ammo (`patches/traders.json`), and ruins drop rusted guns. |
| A5 | Every item has a source shown in the handbook | ⚠️ | Grid and smithing recipes show "Created by" automatically. Rusted guns and rusted parts (loot only), trader stock and the target dummy show no source. There are no `handbook.extraSections` (vanilla pattern: `survival/itemtypes/food/bread.json`). |
| A6 | Gun entry says what it fires and what fits on it | ⚠️ | The tooltip names the caliber and lists installed attachments (`MAItemFirearm.cs:202,258`). There is no link to the ammo item and no list of which attachment slots it accepts. |
| A7 | First-time hints in the world | ❌ | No welcome or tip system (grep for welcome/tutorial/onboard finds nothing). The HUD and interaction help are good once a gun is held. |
| A8 | Discoverable client settings | ❌ | Only the chat command `.maconfig` (`ClientConfigUi.cs:34`) or ConfigLib. No hotkey, no handbook mention, no bench button. |
| A9 | Gunsmith bench usage is discoverable | ✅ | Bench interaction help and RMB pass-through (`MAItemFirearm.cs:103`, review2-other U3 fixed). |
| A10 | Lore fit and framing | ✅ | Tagline, rusted relics, "Before the Rust storms" (`en.json:503`). |

### B. Controls
| # | Item | Status | Evidence / note |
|---|---|---|---|
| B1 | All keys rebindable | ✅ | `FirearmClient.cs:134-141`, `TestMenuClient.cs:25`. |
| B2 | No vanilla conflicts | ✅ | R, B, N and I are free as plain keys; vanilla only binds Ctrl+B and Ctrl+N; F8 is free (vanilla Alt+F8 only). Verified against `HotkeyManager` (`docs/API_NOTES.md:316`). |
| B3 | Popular-mod conflicts | ⚠️ | Radial Menu uses **hold R** (https://mods.vintagestory.at/radialmenu). Combat Overhaul, XSkills and others are unverified. Mitigation already exists: the handlers pass the key through when no gun is held (`OnFireModeKey`/`OnInspectKey` return false, `FirearmClient.cs:775-786`). There is no conflict detection or notice. |
| B4 | Keys grouped and named consistently in Controls | ❌ | "Firearm: reload / clear jam", "Cycle ammo type", "Firearm: inspect weapon", "Modern Arsenal: test menu" (`en.json:183,205,394,395,581`). Players searching for "Modern Arsenal" do not find all four. |
| B5 | Controls documented everywhere | ⚠️ | The README controls table lacks Inspect (I) and the F8 test menu. The handbook lacks Inspect. |
| B6 | Gun suppresses unwanted LMB/RMB actions | ✅ | No block breaking with a gun; Sneak+RMB uses blocks; Sneak+Ctrl+RMB places on ground (README Controls). |

### C. Completeness (no dead ends, no placeholders)
| # | Item | Status | Evidence / note |
|---|---|---|---|
| C1 | Name and description for every item | ✅ | `validate-refs.js` checks lang keys; there are 82 `itemdesc-*` keys. |
| C2 | Icon for every item | ✅ | `docs/screens/19-hotbar-icons.png`. |
| C3 | Recipe or source for every item | ⚠️ | All craftables have recipes. The target dummy is only available through the test menu (fine, it is a dev item). There is no automated "every item has a source and a use" check. |
| C4 | No dead ends caused by config | ❌ | `DisabledGuns` only blocks firing, the grid recipe and the tooltip (`ArsenalConfig.cs:219`, `FirearmServer.cs:143`, `MAItemFirearm.cs:204`). Rusted versions of a disabled gun still drop from ruins (`MABlockLootVessel`) and can be restored at the bench into a gun that cannot fire. Traders still sell a disabled M1911/M9. |
| C5 | Every DESIGN feature implemented | ✅ | Roster, ammo, ADS, modes, wear/jams, attachments, explosives, bench, config, plus extras: ammo types, rusted guns, camo, racks, hit feedback, inspect. DESIGN.md:18 still says "15 guns" (there are 14). |
| C6 | No visible placeholder or TODO behaviour | ✅ | No TODO/FIXME in `src` outside gore; the sounds are real recordings. The README "Known limitations" still calls models, textures and sounds "placeholders" (stale, see M8). |
| C7 | Third-person look for other players | ❌ | Every gun is held one-handed with the arm out like a lantern (`holdinglanternrighthand`, `docs/reports/visual-loop.md:106`). There is no third-person aim pose. This is the most visible multiplayer polish gap. |
| C8 | First-person arms | ⚠️ (taste) | There are no FP arms: magazines move on their own (`visual-loop.md:105`). This was declined earlier and is the user's call. |

### D. Feedback
| # | Item | Status | Evidence / note |
|---|---|---|---|
| D1 | Visual, audio and text for every action | ✅ | Fire (flash sprite, muzzle light, tracer, casing), reload/unjam progress bar, per-keyframe sounds, jam/broken/no-ammo HUD states with the bound key (`en.json:377-404`), hitmarkers and kill/headshot sounds, grenade cook HUD (`GrenadeCookHud.cs`), bench sounds. |
| D2 | Actionable error messages | ⚠️ | Mostly good (`err-broken`, `bench-err-*`). Three are weak: `ammo-none-left` says "Press the ammo type key" instead of the bound key (`en.json:185`); `err-noammo` says what is missing but not how to get it (`en.json:404`); `tooltip-disabled` does not say that crafting is also off (`en.json:175`). |
| D3 | Explosion and claim feedback | ⚠️ | review2-other U9 (no message when a claim protects blocks) is not done. |
| D4 | Bench stats panel fits | ✅ | Panel enlarged to 270 px (`GuiDialogGunsmith.cs:68`). |

### E. Settings
| # | Item | Status | Evidence / note |
|---|---|---|---|
| E1 | Client settings UI and hot reload | ✅ | `.maconfig` dialog, file watcher, ConfigLib patch with 21 options (`config/configlib-patches.json`). |
| E2 | Server config documented, self-healing, hot reload | ✅ | README table, re-save adds new keys, `/arsenal reloadconfig`, unknown-key warnings (`ArsenalConfig.cs:118-130`). |
| E3 | Every server option documented | ❌ | `EnableTestMenu` (`ArsenalConfig.cs:53`) is missing from the README config table. Gore will add a `Gore` block. |
| E4 | Sane defaults | ⚠️ | `EnableTestMenu = true`. In singleplayer survival the owner has every privilege, so **F8 opens a cheat menu (god mode, infinite ammo, spawner) in a survival world**, one stray key from the F-row. Other defaults are reasonable (review2-data C3). |
| E5 | Server options editable in game | ❌ | Only by editing the file plus reloadconfig. ConfigLib covers only the client file (`feature-feedback.md`). |
| E6 | The most requested comfort toggles | ❌ | No option to disable or scale the ADS FOV zoom (the #1 Firearms request), no muzzle-flash brightness option, no weapon-sound volume, and no tips on/off. |

### F. Server admin
| # | Item | Status | Evidence / note |
|---|---|---|---|
| F1 | Permissions | ✅ | `kit`/`menu` need `gamemode`, `reloadconfig` needs `controlserver`; the test menu time/weather actions check `time`/`controlserver` (`TestMenuServer.cs:89-95`). |
| F2 | Status or diagnostics command | ❌ | There is no `/arsenal status` (version, effective config, disabled guns, gore state) and no in-game `/arsenal config <key> [value]`. |
| F3 | Startup log summary | ❌ | No Notification line such as "Modern Arsenal 0.2.0: 14 guns (1 disabled), ammo types on, loot on". Admins cannot confirm the config from the log. |
| F4 | Anti-cheat basics | ✅ | Rate limiter, sprint rejection and aim-lag clamp (`FirearmServer.cs:172,208`); the rest of review2-firearms #11 (tier 2/3) is deferred. |
| F5 | Exceptions never kick players or crash clients | ✅ | `SafeRun` guards, circuit breaker (`Shared/SafeRun.cs`). |
| F6 | Version-skew friction | ⚠️ | `networkVersion` equals `version` (`modinfo.json`), so every patch release forces every client to update even when no packet changed. |
| F7 | Dev commands hidden from players | ⚠️ | `.mavm` (view-model tuning, English-only description) is registered for every player (`FirearmClient.DevCommand.cs:30`). |

### G. Localization
| # | Item | Status | Evidence / note |
|---|---|---|---|
| G1 | All UI strings in lang | ⚠️ | About 580 keys. Four hard-coded English strings remain: `ClientConfig.cs:169,178` and `ClientConfigUi.cs:64,74`. `.mavm` is English (dev only). |
| G2 | Format placeholders and invariant numbers | ✅ | `{0}` placeholders and `CultureInfo.InvariantCulture` in tooltips (`MAItemFirearm.cs:221+`). |
| G3 | Shipped translations | ❌ | `en.json` only (review2-data). Top VS languages: ru, de, pt-br, es, fr, zh-cn, pl, uk. |
| G4 | Translator-friendly source | ⚠️ | Lang is generated from `docs/lang-keys-*.json` and `gen.js`. A translator has no guide and no "missing keys" check per language. |

### H. Accessibility
| # | Item | Status | Evidence / note |
|---|---|---|---|
| H1 | Flash accessibility | ✅ | `FlashMaxOpacity`, `ReducedFlash`. |
| H2 | Bob, sway and view-model FOV | ✅ | `ViewModelBob`, `ViewModelSway`, `ViewModelFov`. |
| H3 | Recoil | ✅ (by design) | Server-side `RecoilMult` only; a client option would be a PvP advantage (review2-firearms:299). |
| H4 | Gore levels | ⚠️ (gore in progress) | `GoreLevel` 0/1/2 plus server cap planned (`GORE_ARCHITECTURE.md` §7). |
| H5 | Colour-independent HUD | ✅ | States have glyphs and words (`! JAMMED`, `! BROKEN`). Hitmarkers differ by size as well as colour. |
| H6 | Text size | ✅ | `HudScale`, `HitmarkerScale`. |
| H7 | Camera shake | ✅ (verify) | `AddCameraShake` (`FirearmClient.cs:605`). Vanilla has a `cameraShakeStrength` setting (`docs/reference/ClientSettings.cs:1336`); check in game that it scales ours. |
| H8 | Photosensitivity from muzzle flash light at night | ❌ | Full-auto muzzle light (`MuzzleLights.cs`) has no intensity option. |
| H9 | ADS zoom off | ❌ | See E6. It also removes the only reason the mod writes the persisted `fieldOfView` (`AdsController.cs:14-21`). |

### I. Audio mix
Measured with ffmpeg (`volumedetect`/`ebur128`) on the shipped `.ogg` files.

| # | Item | Status | Evidence / note |
|---|---|---|---|
| I1 | Correct sound category so the game's volume sliders apply | ✅ | Every gun sound uses `world.PlaySoundAt` (default `EnumSoundType.Sound`) or explicit `EnumSoundType.Sound` (`FlashEffect.cs:79`, `MAEntityRocket.cs:234`). Nothing uses the Ambient or Music types. |
| I2 | Distance falloff by class | ✅ | Pistol 48, SMG 64, rifle/shotgun 96 blocks (`FirearmProps.cs:266-269`), suppressed 16 (`:109`). |
| I3 | Suppressed is clearly quieter at the source | ❌ | Suppressed pistol −24.2 LUFS vs M9 −20.9 LUFS: only 3.3 LU quieter. `suppressed-rifle1` has a mean of −21.4 dB vs M4A1 −26.8 dB, which is *louder* on average. The shooter hears almost no difference. Target: at least 10 LU quieter. |
| I4 | Loudness hierarchy (pistol < rifle < Barrett/RPG) | ⚠️ | Every gun is peak-normalised to about −1 dBFS (M4A1 mean −26.8, Barrett −27.3), so the Barrett is no louder than the M4 at the source. |
| I5 | Level against vanilla | ✅ | Comparable to vanilla `bow-release` (mean −23.2 dB) and below vanilla explosions (`largeexplosion` mean −14.4 dB). |
| I6 | Per-mod weapon volume | ❌ | No `WeaponVolume`. Other players' shots are server-sent world sounds (`FirearmServer.cs:252-254`), so a client scale needs the remote sound played from the FX packet handler. |
| I7 | UI sounds non-positional | ⚠️ | Hitmarker, kill and headshot sounds are world sounds at the player's eye with a 4-block range (`FirearmClient.cs:905-908`). They work, but they pan when you turn. |
| I8 | Distant-shot tails | ❌ (nice to have) | One sample set for every distance. AAA shooters swap to a "far" layer beyond about 40 blocks. |

### J. Robustness, updates and uninstall
| # | Item | Status | Evidence / note |
|---|---|---|---|
| J1 | No item or block codes renamed without a remap | ✅ | No item or block type deleted since the baseline (`git log --diff-filter=D` is empty). Old `ammo-<caliber>` stacks stay valid (README). |
| J2 | Stack-attribute migration policy | ⚠️ | All readers use defaults (`GetInt(...,default)`), so older stacks load. There is no `ma:schema` version and no written rule for future changes. |
| J3 | Uninstall notes | ❌ | Not documented. Removing the mod deletes all mod items from inventories, turns benches and racks into unknown blocks (rack contents lost), and loot vessels revert to vanilla (safe). There is also a narrow risk: a crash while aiming, followed by uninstalling before the next start, leaves the persisted FOV, sensitivity or `hideFpHands` changed (`AdsController.cs:196`, `FpHandsHider.cs:31`). |
| J4 | Backups advised and save compatibility per release | ❌ | No changelog, so no compatibility statement. |
| J5 | Config forward-compatibility | ✅ | Missing keys are added and broken files are never overwritten. |

### K. Compatibility
| # | Item | Status | Evidence / note |
|---|---|---|---|
| K1 | Standalone (no hard dependencies) | ✅ | `modinfo.json` depends only on game and survival. ConfigLib is optional by data only. |
| K2 | Patching style that coexists with other mods | ❌ | `patches/lootvessel.json` **replaces the `class` of vanilla `lootvessel`** with `MABlockLootVessel`. Any other mod that does the same (loot mods, ruin mods) silently breaks one of the two. A `BlockBehavior` added with `add /behaviors/-` coexists. `BlockBehavior.GetDrops(world,pos,byPlayer,ref float,ref EnumHandling)` exists in the API. |
| K3 | Tested with popular mods | ❌ | No record of Combat Overhaul, XSkills, Carry On, Primitive Survival, Butchering, Radial Menu or BetterRuins tests. Known risks: CO replaces armour and damage (our `DamageTier` model may be bypassed), Radial Menu uses hold-R, and Butchering may need corpses from our damage source. |
| K4 | Compatibility statement on the page | ❌ | None. |
| K5 | Storage integrations | ✅ | Ground storage, tool rack, shelves, display cases, own gun rack (`data-fixes.md`). |

### L. Performance
| # | Item | Status | Evidence / note |
|---|---|---|---|
| L1 | Bounded caches | ✅ | Mesh caches keyed by gun, attachment and camo (`AttachmentRenderer.cs:35`, `ViewModelMeshes.cs:54`). The finite combinations are fine. |
| L2 | Tick cost | ✅ | Server 50 ms tick, noise sweeps throttled to 500 ms per shooter (`FirearmServer.cs:61,277`); client HUD at 50 ms. |
| L3 | Measured FPS, tick and packet budget | ❌ | No measurement on record. Gore defines budgets (`GORE_ARCHITECTURE.md` §8), but the gun core has none. |

### M. Release quality
| # | Item | Status | Evidence / note |
|---|---|---|---|
| M1 | ModDB description | ❌ | No `MODDB.md` (review2-data R6). The README is half developer documentation. |
| M2 | Changelog | ❌ | No `CHANGELOG.md`. |
| M3 | Licence | ❌ | "Licence: to be announced" (README). There is no LICENSE file. |
| M4 | Mod icon | ⚠️ | 128×128 flat white silhouette (`ModernArsenal/modicon.png`). It is readable but generic, and the art matches nothing in game. |
| M5 | Screenshots and GIFs | ⚠️ | 21 good shots in `docs/screens/`, but they were taken in creative (∞ ammo), on a superflat world, with the old HUD box, and before the art pass. There are no GIFs, video or banner. |
| M6 | modinfo completeness | ⚠️ | Missing `website`, `contributors`. `dependencies.game: "1.22.7"` excludes 1.22.0-1.22.6 (decide). |
| M7 | Clean zip | ✅ | 586 files: modinfo, icon, DLL, assets and sound CREDITS only (`build.ps1`). |
| M8 | Docs accurate | ❌ | Stale lines: README "Known limitations" says models, textures and sounds are placeholders. DEVELOPMENT.md says "Muzzle flash is particle based (no dynamic light)" and "No live fuse HUD" (both now exist: `MuzzleLights.cs`, `GrenadeCookHud.cs`). DESIGN.md:18 says "15 guns". |
| M9 | Known issues and FAQ | ❌ | Not separated from the developer notes. |
| M10 | Credits | ✅ | Per-file sound credits (CC BY attributions) in the README and the shipped `CREDITS.md`. |

### N. Code health
| # | Item | Status | Evidence / note |
|---|---|---|---|
| N1 | Unit tests for pure logic | ❌ | No test project. Candidates: the jam formula, falloff, `ArsenalConfig.Sanitize`/`IsGunDisabled`/overrides, `AttachmentUtil.CanAttach`, `RestoreRules.Validate`, ammo types and tiers, `ClientConfig` set/clamp. |
| N2 | Data validators | ✅ | `validate-json.js`, `validate-refs.js`, `zfight.js`, `boot-test.ps1`. |
| N3 | One-command release pipeline | ❌ | About 10 generators must run in a documented-but-manual order (`gen.js` → `gen-rusted.js` → `gen-showcase.js` → `gen-feedback.js` → `merge-transforms.js` → validators → `build.ps1` → `boot-test.ps1`). Easy to get wrong. |
| N4 | Dead code and tools | ⚠️ | `tools/transforms-misc.js` (marked obsolete), `tools/modelgen/*.old.js`, `tools/proportion/*.staged.js` and `staged/`, and `tools/texgen/gen-killmarker.py` (Python, which is not installed). `tools/report-misc.js` may be obsolete; check before deleting. Do not delete inside `tools/modelgen`/`texgen` while the art pass runs; list them only. |
| N5 | Error isolation | ✅ | `SafeRun` everywhere (review2 B1/B3 fixed). |

---

## 3. Top gaps, ranked by player impact

1. **No onboarding in the world.** No first-hold tips, no settings discoverability, and the guide hard-codes keys and has no links (A2, A3, A7, A8).
2. **The test/cheat menu is on by default.** F8 in singleplayer survival opens god mode and infinite ammo, and the option is undocumented (E3, E4).
3. **No ModDB-ready package.** No MODDB.md, CHANGELOG, LICENSE, FAQ/known issues or compatibility statement, and the docs are stale (M1-M3, M8, M9, K4).
4. **Third-person pose.** Other players see rifles held like lanterns, with no aim pose (C7).
5. **The loot-vessel class replacement** breaks silently with any other mod that does the same (K2).
6. **DisabledGuns leaks.** Rusted loot, restoration and traders still hand out disabled guns (C4).
7. **Missing comfort toggles.** ADS zoom off/scale, muzzle-light intensity and weapon volume (E6, H8, H9, I6).
8. **Suppressor mix.** Suppressed shots are barely quieter at the source, and there is no loudness hierarchy (I3, I4).
9. **No admin diagnostics.** No `/arsenal status`/`config` and no startup summary line (F2, F3).
10. **Handbook sources and uses.** Rusted items, trader goods and ammo-to-gun links are missing (A5, A6).
11. **No release pipeline or tests.** A regression or wrong generator order will ship eventually (N1, N3).
12. **No translations and no translator path, and the hotkey names are inconsistent** (G3, G4, B4).

---

## 4. Implementation plan

Three parallel workstreams start now (Phase 1) on files nobody else owns. Phase 2 starts after gore and the art pass merge. Phase 3 is the release capture.

Priority: **P1** is needed before the next public release. **P2** is strongly expected of a top-tier mod. **P3** is a differentiator or nice to have.

### 4.1 Workstream A: "Docs, handbook and release package" (model: **sonnet**; the writing quality matters. A2 and A9 are mechanical and can use **haiku**.)

**Owns:**
- `README.md`, `docs/DEVELOPMENT.md` (only the stale lines), `docs/DESIGN.md:18`
- new `MODDB.md`, `CHANGELOG.md`, `LICENSE`, `docs/FAQ.md`, `docs/TRANSLATING.md`
- `ModernArsenal/modinfo.json`
- `tools/datagen/gen.js` (handbook page and `extraSections` generation only), `tools/datagen/gen-rusted.js` (its handbook bits only), `tools/datagen/gen-showcase.js` (its handbook bits only)
- new `tools/datagen/merge-lang.js`
- `docs/lang-keys-guide.json` (new)
- `ModernArsenal/assets/modernarsenal/config/handbook/**`
- the hotkey name keys in `docs/lang-keys-*.json`

| ID | P | What to build | Acceptance test |
|---|---|---|---|
| A0 | P1 | `tools/datagen/merge-lang.js`: merge every `docs/lang-keys-*.json` into `lang/en.json` and nothing else (no item JSON). Key order is stable; it fails on duplicate keys with different values. Document it in DEVELOPMENT.md. | Running it twice gives no diff. `validate-refs.js` reports 0 lang errors. |
| A1 | P1 | **Split the guide into 7 short handbook pages**: *Getting started* (the three ways in: traders sell an M1911 and .45 early, rusted guns in ruins, crafting at iron/steel tier, with the materials checklist: blasting powder, brass, lead), *Controls and HUD*, *Ammunition and armour*, *Gunsmith Bench and attachments* (attachment × category table), *Wear, jams and repair*, *Explosives*, *Server settings*. Keep *Rusted guns* and *Finishes and racks*. Use `<hk>modernarsenal-reload</hk>`, `<hk>modernarsenal-firemode</hk>`, `<hk>modernarsenal-ammotype</hk>`, `<hk>modernarsenal-inspect</hk>` (check the hotkey codes in `FirearmClient.cs:134-141`) and `<a href="handbook://item-…">` links to the bench, kit, every attachment and every ammo family. Mention `.maconfig` and ConfigLib on the Controls page. Generate everything from `gen.js` into `config/handbook/0N-*.json` plus `docs/lang-keys-guide.json`. | In game, the handbook "Guides" list shows all pages. Rebind reload to T: the page shows T. Every link opens the right entry. No page needs more than about 2 screens of scrolling at GUI scale 1. |
| A2 | P1 | **Hotkey display names under one prefix**: "Modern Arsenal: reload / clear jam", "…: switch fire mode", "…: cycle ammo type", "…: inspect weapon", "…: test menu (creative)". Lang only. | Settings > Controls, search "Modern Arsenal": all 5 appear. |
| A3 | P2 | **Handbook `extraSections`** (vanilla pattern `survival/itemtypes/food/bread.json`), generated in `gen.js`/`gen-rusted.js`: guns get "Ammunition" (link to the caliber's ammo), "Attachment slots" (from `attachmentCategories`), "Also found" (rusted variant link) and "Sold by" (if traded). Ammo gets "Fired by" (gun links) and "Sold by". Rusted guns and parts get "Found in ruin loot vessels; restore at the Gunsmith Bench" with links. The kit and lens get "Sold by". Read trade data from `patches/traders.json` so the text never drifts. | Each of the 14 gun pages shows a clickable ammo link. Every rusted item page shows its source. `validate-refs.js` passes. Write a short list of the extraSections added to the report. |
| A4 | P1 | **README rewrite into player docs**: fix Controls (add Inspect I and F8 test menu), add `EnableTestMenu` to the config table (and the gore block once it merges), replace the stale "Known limitations", add sections "Removing the mod" (J3), "Updating" (backup advice, config auto-merge) and "Compatibility" (K4). Move developer content to DEVELOPMENT.md and keep one link. Fix DEVELOPMENT.md stale lines (M8) and DESIGN.md:18. | `grep -n "placeholder" README.md` finds no stale claims. Every option in `ArsenalConfig.cs` appears in the README table (A4 adds a one-off checker run or a manual diff, noted in the report). |
| A5 | P1 | **`MODDB.md`**: ModDB-ready description. Sections: hook (2 lines), feature bullets, "Required on server and every client", Getting started (3 steps), controls table, config summary with a link to the full table, compatibility (tested/known), known issues, FAQ link, changelog link, credits/licence. A placeholder list of the image filenames to upload (Phase 3 fills it). | Under about 1,200 words. Renders in a markdown previewer without dev jargon (no "gen.js", ".mavm", "AutoShot"). |
| A6 | P1 | **`CHANGELOG.md`** (Keep a Changelog format): 0.1.0, 0.2.0 (from the git log and feature reports) and an `[Unreleased]` section that the other workstreams append to. Each release states the game version, "save compatible: yes/no" and "server and clients must update together: yes/no". | The top entry lists every Phase 1 item as it lands. |
| A7 | P1 | **`docs/FAQ.md` plus known issues**: how to craft ammo, where the R key went (rebinding, Radial Menu note), why the FOV changes when aiming (and the option after Phase 2), the PvP one-shot defaults (recommended values), "I removed the mod and my FOV is odd" (J3), disabling guns, the test menu, "do I need ConfigLib" (no), reporting bugs (log locations). | Covers every top complaint in §1 that applies to us. |
| A8 | P1 | **Licence and modinfo**: add `LICENSE` (per the user's answer, Q1), `website` (the repo/ModDB URL once known; leave out if unknown), `contributors` (sound authors are credited in CREDITS.md, so list "Sound recordings: see CREDITS.md" only if the user wants it). Set `networkVersion` to "0.2.0" and document the rule: bump it only when a packet or protocol changes (F6). Decide the `game` minimum (Q5). | `build.ps1` packages; `boot-test.ps1` shows no modinfo warnings. |
| A9 | P2 | **`docs/TRANSLATING.md` plus a missing-keys report**: `tools/merge/lang-coverage.js` lists, per `lang/*.json`, the missing keys, the extra keys and the placeholder (`{0}`) mismatches against en.json. | Run on a copy of en.json with a removed key: it reports that key and exits 1. |
| A10 | P3 | **Translations** (if the user agrees, Q3): machine-drafted `ru, de, pt-br, es, fr, zh-cn, pl` via A9's tool, marked "community corrections welcome" in MODDB.md. | `lang-coverage.js` reports 0 missing for each shipped language. |

### 4.2 Workstream B: "Player and admin UX code (non-gore files)" (model: **sonnet**)

**Owns:** new `ModernArsenal/src/Onboarding/**`, new `ModernArsenal/src/Admin/**`, `ModernArsenal/src/Restoration/**`, `ModernArsenal/assets/modernarsenal/patches/lootvessel.json`, `src/Gunsmith/GuiDialogGunsmith*.cs` and `MABEGunsmithBench.cs` (only for B5 and B3), and new `docs/lang-keys-polish.json`. Each new folder registers its own `ModSystem`. **Do not edit** `ModernArsenalSystem.cs`, Firearms, Explosives, Config or Debug.

| ID | P | What to build | Acceptance test |
|---|---|---|---|
| B1 | P1 | **First-time tips** (`src/Onboarding/TipsSystem.cs`, client only): show a vanilla discovery toast (`capi.TriggerIngameDiscovery(sender, code, text)`, verified in VintagestoryAPI.xml) once per tip, with the bound key names from `capi.Input.GetHotKeyByCode(code).CurrentMapping.ToString()`. Tips: first held firearm ("LMB fire, RMB aim, [R] reload, [B] mode, [I] inspect. Handbook: Modern Arsenal"), first held grenade, first jam, first empty gun with no matching ammo, first time looking at a Gunsmith Bench, first rusted gun picked up. Store seen tips in `ModConfig/modernarsenal-tips.json` (its own file, so `ClientConfig.cs` stays untouched until Phase 2). Add the client command `.arsenal tips reset|off|on`. Poll the held item on a 250 ms tick (no Firearms edits). | Fresh client: each tip appears once and never again after relog. `.arsenal tips reset` replays them. With `off`, none show. Rebinding R shows the new key. |
| B2 | P1 | **Keybind conflict notice** (`src/Onboarding/KeyConflicts.cs`): on the first `LevelFinalize` after join, compare each of our 5 hotkeys' `CurrentMapping` (key and modifiers) with every other entry in `capi.Input.HotKeys`. For each clash, print one chat line: "Modern Arsenal: [R] is also bound to "<other name>". Our key only acts while you hold a firearm; rebind in Settings > Controls if they interfere." Show it once per distinct clash set (store a hash in the tips file). | With a dummy hotkey on R (test with a scratch ModSystem or Radial Menu installed), one notice appears. With no clashes, nothing appears. A relog with the same clash shows no repeat. |
| B3 | P1 | **Settings discoverability**: add a small "Settings" button to the Gunsmith Bench dialog that runs `.maconfig` (`capi.TriggerChatMessage(".maconfig")`, or opens the dialog if exposed), and add the client command alias `.arsenal settings`. | The button opens the settings dialog. `.arsenal settings` works. |
| B4 | P1 | **DisabledGuns closes the loop** (C4): `MABlockLootVessel` skips rusted entries whose gun is disabled (re-roll the group without them). `RestoreRules.Validate` returns `bench-err-restore-disabled` ("This gun is disabled on this server and cannot be restored."). For traders (static assets), document the limitation in README and FAQ. Optional server-side filter: in `AssetsFinalize`, remove disabled `gun-*` rows from the vanilla trader entity attributes if feasible; otherwise document it. | With `DisabledGuns: ["m1911"]`, breaking 500 vessels (test hook or `RustedGunLootMult 20`) gives no `rustedgun-m1911`. Putting a rusted M1911 on the bench shows the new error. |
| B5 | P1 | **Loot vessel as a behaviour, not a class swap** (K2): new `MABlockBehaviorRustedLoot : BlockBehavior` overriding `GetDrops(world,pos,byPlayer,ref float dropChanceMult,ref EnumHandling handling)`; it appends our rolls and leaves handling `PassThrough`. Change `patches/lootvessel.json` to `op: add, path: /behaviors/-` (or `addmerge` if `behaviors` may be absent; check the vanilla file). Delete the class override and keep the loot table code. | Boot test: 0 patch errors. In game, vanilla loot still drops and rusted loot appears at the same rate (compare 200 breaks before and after with a fixed seed or test hook). `grep '"/class"' patches/` is empty. |
| B6 | P1 | **Admin commands** (`src/Admin/AdminCommands.cs`, its own server `ModSystem` with `ExecuteOrder` after the main one): add subcommands to `/arsenal` via `sapi.ChatCommands.GetOrCreate("arsenal")` (verify the name by decompiling; fallback `sapi.ChatCommands.Get("arsenal")`). `/arsenal status` (any player) shows the mod version, the guns enabled/disabled, ammo types, loot on/off and multiplier, explosions breaking blocks, and the gore state if present. `/arsenal config <key>` (`controlserver`) prints a value. `/arsenal config <key> <value>` edits `ModConfig/modernarsenal.json` as a JObject (bool, float, string-list for `DisabledGuns` with comma separation, rejecting unknown keys), saves and calls `ArsenalConfig.Reload(sapi, out _)`, so `ArsenalConfig.cs` needs no edit. Add a startup Notification log line with the same summary as `status` (F3). | `/arsenal config GlobalDamageMult 0.5` updates the file, re-syncs and the tooltip damage halves. An unknown key gives a clear error listing valid keys. A non-admin gets a privilege error. The server log has one summary line per start. |
| B7 | P2 | **Actionable messages** (lang only, in `lang-keys-polish.json` overriding the old keys after merge; coordinate with A0): `err-noammo` → "No {0} ammunition. Craft it (Handbook: Modern Arsenal) or buy it from traders." `tooltip-disabled` → "Disabled by the server (cannot be fired or crafted)." Also `ammo-none-left` with the real key; that string's call site is in FirearmClient, so move it to Phase 2 (P2-4). | The texts show in game. `validate-refs.js` passes. |
| B8 | P3 | **Lore journal entry** "A gunsmith's notebook" (vanilla journal lore pattern, a found item in ruin vessels via the B5 behaviour) that teaches progression in-world. Check `game:config/lore.json` patching in API_NOTES first; skip if it needs a class swap. | The entry is found in ruins, adds to the journal and links to the guide. |

### 4.3 Workstream C: "Quality infrastructure, audio and compatibility" (model: **sonnet**; C4 cleanup is **haiku**)

**Owns:** new `tools/release.ps1`, new `tests/**` (separate csproj, not compiled into the mod), new `tools/merge/validate-completeness.js`, `tools/merge/boot-test.ps1` (C3 extension), `tools/soundsrc/**` and `ModernArsenal/assets/modernarsenal/sounds/**` (C5 loudness pass), new `docs/reports/perf-baseline.md`, new `docs/reports/compat-matrix.md`, and dead-tool removal outside the art-pass folders.

| ID | P | What to build | Acceptance test |
|---|---|---|---|
| C1 | P1 | **`tools/release.ps1`**: one command with switches `-SkipGen`, `-SkipBoot`, `-Install`. Order: `gen.js` → `gen-rusted.js` → `gen-showcase.js` → `gen-feedback.js` → `merge-lang.js` (A0) → `merge-transforms.js` → `validate-json.js` → `validate-refs.js` (includes zfight) → `validate-completeness.js` (C2) → `lang-coverage.js` (A9, if present) → `dotnet test tests/` (C6) → `build.ps1` → `boot-test.ps1` (fails on any `[ModernArsenal]` Error/Warning or exception) → copy `CHANGELOG.md` excerpt → print the zip path and size. It stops at the first failure with the step name. **Do not run it while the art pass or gore are mid-flight**, because the generators rewrite item JSON. Build and test it with `-SkipGen` first. | `powershell -File tools/release.ps1 -SkipGen` passes end to end on the current tree. A deliberately broken lang key makes it stop at validate-refs with exit 1. |
| C2 | P1 | **`validate-completeness.js`** ("no dead ends"): every item and block variant has (a) a name and description, (b) a source: grid, smithing, loot (`config/rustedloot.json`), trader (`patches/traders.json`), or an allow-list (creative-only: target dummy), and (c) a use: gun ammo is fired by some gun's caliber, gun parts are used by a recipe or restoration, attachments fit at least one category, rusted items restore to an existing gun. It also checks that every gun has fire, dry, reload and jam sounds and a handbook page. JSON output with `--json`. | Exit 0 now. Removing `recipes/grid/gun-m9.json` in a scratch copy reports `gun-m9: no source`. |
| C3 | P2 | **Compatibility boot matrix**: extend `boot-test.ps1` with `-ExtraMods <folder>` (copies the extra zips into the scratch mods dir). Document a manual matrix in `docs/reports/compat-matrix.md`: Combat Overhaul (+ Overhaul lib), XSkills (+ XLib), ConfigLib, Carry On, Primitive Survival, Butchering, BetterRuins, Radial Menu. For each: server boot (automated), then a manual 5-minute client checklist (fire, reload with R, armour hit on a drifter, loot vessel break, ConfigLib screen, Butchering a shot animal, Carry On with a gun in hand). The user downloads the zips (no automated downloading). | The matrix file lists a result and date per mod. Boot passes with each mod. Every issue found becomes a CHANGELOG known issue or a ticket. |
| C4 | P2 | **Dead tools cleanup** (haiku): delete `tools/transforms-misc.js` and `tools/texgen/gen-killmarker.py` (port it to Node only if the killmarker needs regenerating; otherwise note it in DEVELOPMENT.md), the `.gitignore`d `tools/proportion/staged` and `backup-pre-merge`, and `tools/proportion/*.staged.js` (confirm nothing `require`s them: grep). **List but do not delete** `tools/modelgen/*.old.js` (art-pass territory). Check `tools/report-misc.js` usage before removing. | `grep -r "transforms-misc\|staged.js\|killmarker.py" tools docs` finds nothing stale. The full regen (C1) still passes. |
| C5 | P2 | **Audio loudness pass** in `tools/soundsrc/process.js` (it already does trim, normalise and Ogg): replace peak normalisation with integrated-loudness targets (ffmpeg `loudnorm` two-pass) per class. Pistol −20 LUFS, SMG −19, rifle −18, shotgun −17, sniper −16, Barrett and RPG −15, **suppressed −30 (pistol) / −29 (rifle)**, reload and handling −26, UI (hitmarker/kill/headshot) −24, explosions −14. Keep a true peak ≤ −1 dBTP. Re-run, update CREDITS.md ("loudness normalised") and SOUNDS.md. | `ffmpeg ebur128` on each file is within ±1 LU of its class target. Suppressed counterparts are ≥ 10 LU below unsuppressed. In game (by ear), a suppressed M9 next to an unsuppressed M9 is clearly quieter, and the Barrett is clearly the loudest gun. |
| C6 | P2 | **Unit tests** (`tests/ModernArsenal.Tests/ModernArsenal.Tests.csproj`, xUnit, references `../../ModernArsenal/ModernArsenal.csproj` and the VS DLLs with `Private=true` so they copy for the test host). Tests: `ArsenalConfig.Sanitize` (case-insensitivity, gun- prefix, NaN clamps), `IsGunDisabled`, `TryGetOverride`; the jam-chance formula and falloff and damage-tier math (expose `internal static` helpers via `InternalsVisibleTo("ModernArsenal.Tests")`; only add that attribute in a new file `src/AssemblyInfo.Tests.cs`); `AttachmentUtil.CanAttach` on built `Item`/`ItemStack` objects with JSON attributes; `RestoreRules.Validate`; `AmmoTypes` tag and tier lookup; `ArsenalClientConfig` set/clamp parsing (read-only use; no edits to Config). For world-dependent calls, use a small `DispatchProxy` fake for `IWorldAccessor.GetItem`. Target 25 to 40 focused tests. If a helper needs extracting from a gore-owned file, list it for Phase 2 instead of editing. | `"C:\Program Files\dotnet\dotnet.exe" test tests/ModernArsenal.Tests` is green, and `release.ps1` runs it. |
| C7 | P3 | **Performance baseline** (`docs/reports/perf-baseline.md`): use the AutoShot harness or a manual run (only after gore lands, since the harness files are gore-owned) to measure client FPS on an M249 full-auto 10 s burst at 20 blocks from a wall, idle vs firing, with gore Off vs Full. Measure the server with the vanilla tick profiler (`Ctrl+F10`, or `/debug` on a dedicated server) with 1 shooter. Measure packet bytes per shot from `HitConfirmPacket`/FX packet sizes (protobuf size of a sample, computed in a test). Define budgets: ≤ 10% FPS drop while firing an LMG, ≤ 0.5 ms server tick per shooter, ≤ 300 B per shot (gun core). | The report has numbers, the budget, and pass/fail per budget. |

### 4.4 Phase 2 (after the gore integration and the art pass merge): one agent, **sonnet**, with **opus** for P2-6

These items touch Config, Firearms, Debug or the derived transforms, so they wait. Run them sequentially by one agent to avoid conflicts with gore's W1 edits.

| ID | P | What | Acceptance test |
|---|---|---|---|
| P2-1 | P1 | **Test menu default** (E4): change `EnableTestMenu` from bool to a mode, keeping bool compatibility (`true` → "Creative", `false` → "Off"): `TestMenu: "Off" \| "Creative" \| "Always"`, default **"Creative"**. The menu (F8 and `/arsenal menu`) only opens for players currently in creative mode, or always for "Always". Rename the hotkey "Modern Arsenal: test menu (creative)". Update the README and FAQ. | In singleplayer survival, F8 shows "Test menu: creative mode only (server setting TestMenu)". In creative it opens. An old config with `true` still loads. |
| P2-2 | P1 | **Comfort client options** in `ClientConfig.cs`, the `.maconfig` dialog and `configlib-patches.json`: `AdsZoom` (0 to 1, default 1; 0 = no FOV change, scopes keep at least their overlay and use 0.35 of their zoom so they stay usable), `MuzzleFlashIntensity` (0 to 1; scales the muzzle light and the flash sprite alpha), `WeaponVolume` (0 to 1.5; own and others' gunshots, reloads and explosions; others' shots need P2-3), `ShowTips` (moves B1's on/off into the main config and keeps the tips file for seen state). | Each option has a visible effect in game. With `AdsZoom` 0 the persisted `fieldOfView` is never written (check clientsettings.json while aiming). ConfigLib shows the 4 new rows. |
| P2-3 | P2 | **Client-side remote gunshot sound**: stop the server-side `PlaySoundAt` for the shot (`FirearmServer.cs:252-254`) and play it in the client's `OnShotFx` handler with the class range and `WeaponVolume`. The packet is already broadcast within `range + 32`. Keep the server sound only for clients without the FX packet (none, because the mod is required on clients). | Two clients: B hears A's shots at the same distance falloff. B's `WeaponVolume` 0.2 makes A's shots quiet for B only. |
| P2-4 | P2 | **Leftover strings and dev gating**: move the 4 hard-coded strings (`ClientConfig.cs:169,178`, `ClientConfigUi.cs:64,74`) to lang. `ammo-none-left` uses the bound key name. Register `.mavm` only when the env var `MA_DEV` is set or `ClientConfig.DeveloperMode` is true. | `validate-refs.js` passes, and `grep` for those literals is empty. `.mavm` is unknown without `MA_DEV`. |
| P2-5 | P2 | **Non-positional UI sounds**: play hitmarker, kill and headshot sounds non-positionally (`capi.World.PlaySoundAt` with `RelativePosition`, or `LoadSound(new SoundParams{ RelativePosition = true, ... })` then `Start()`). | No left/right panning when turning while the sound plays. |
| P2-6 | P2 | **Third-person two-handed hold and aim pose** (C7, model: **opus**). Option 1 is vanilla `bowaim`-style long-gun hold per category, per `visual-loop.md:106`: emulator support for the last animation frame, re-derived `tpHandTransform`s and a merge into the item JSON. Option 2 is a mod animation added to the seraph via a `game:entities/humanoid/player` shape patch (more risk). Start with option 1 for rifle, battle, smg, shotgun, sniper, lmg and launcher; pistols keep the current pose. | AutoShot `tp` and `tpside` shots for all 14 guns: long guns are shouldered with both hands, the muzzle forward and no clipping through the head. Another player sees the same pose in multiplayer. |
| P2-7 | P3 | **In-game server settings tab** in `.maconfig` for players with `controlserver`: it edits the server config through a packet to the server, reusing B6's JObject writer, then reloads. | An admin changes `NoiseRadiusMult` in the dialog, it is saved on the server, and all clients re-sync. |
| P2-8 | P3 | **Distant gunshot layer**: a "far" sample per class (a low-passed tail from `tools/soundsrc`). Beyond 40 blocks the client plays the far variant instead of the near one. Needs P2-3. | At 80 blocks a rifle sounds like a distant thump, not a muffled close shot. |

### 4.5 Phase 3: release capture (after Phase 2 and the art pass; model: **sonnet**)

| ID | P | What | Acceptance test |
|---|---|---|---|
| R1 | P1 | **New screenshots and GIFs** with the AutoShot harness: a survival world (not superflat), real ammo counts (not ∞), the new HUD, a dusk/cave/night mix, a firefight with drifters, the bench GUI with before/after stats, the rusted-gun restoration, camo variety on the rack, grenade cooking, RPG impact, and gore at the default level (if the user is OK showing it, Q4). GIFs: ADS-in, reload, bolt cycle, inspect, rack. Each GIF ≤ 8 MB and 1280 px wide. Save to `docs/screens/release/`. | 12 or more stills plus 5 GIFs, each listed in MODDB.md with captions. |
| R2 | P1 | **Mod icon and banner**: render a hero gun (M4A1 with ACOG, or AK-47 in desert camo) from the actual model via `tools/shapepreview/emu-render.js` or AutoShot. Icon: 256×256 PNG, readable at 64 px, dark warm background matching VS UI. Banner: 1920×400 (ModDB header) with the logotype "Modern Arsenal" and the tagline. | The icon is readable at 32/64/128 px (contact sheet). `build.ps1` ships it. |
| R3 | P1 | **Release run**: `tools/release.ps1` green, CHANGELOG `[Unreleased]` → `0.3.0`, `version` 0.3.0, `networkVersion` per A8's rule, and a zip smoke test on a fresh survival world: craft one gun from scratch with `/giveitem` materials, fire, reload, jam, repair, attach, restore, and rack it. | The checklist ticked in `docs/reports/release-0.3.0.md`. |

### 4.6 Ownership summary (no overlaps)

| Area / files | Owner now |
|---|---|
| `src/Gore/**`, gore-listed edits (see header) | Gore workstreams (do not touch) |
| `tools/modelgen/**`, `modelgen-*.js`, `tools/texgen/**`, `texgen-misc.js`, `shapes/**`, `textures/**` | Art pass (do not touch) |
| README, MODDB, CHANGELOG, FAQ, LICENSE, TRANSLATING, DEVELOPMENT (stale lines), DESIGN:18, modinfo, `gen*.js` handbook parts, `config/handbook/**`, `merge-lang.js`, `lang-coverage.js`, `lang-keys-guide.json`, hotkey lang keys | **WS-A** |
| `src/Onboarding/**`, `src/Admin/**`, `src/Restoration/**`, `patches/lootvessel.json`, `src/Gunsmith/GuiDialogGunsmith*.cs` and `MABEGunsmithBench.cs` (B3/B4 only), `lang-keys-polish.json` | **WS-B** |
| `tools/release.ps1`, `tests/**`, `src/AssemblyInfo.Tests.cs`, `validate-completeness.js`, `boot-test.ps1`, `tools/soundsrc/**`, `sounds/**`, dead tools outside the art folders, perf and compat reports | **WS-C** |
| `src/Config/**`, `src/Firearms/**`, `src/Debug/**`, derived transforms and the gun item JSON for the TP pose | **Phase 2** (after gore and art merge) |

`lang/en.json` is generated. Only `merge-lang.js` (A0) writes it in Phase 1. WS-B and WS-C add keys only through their own `docs/lang-keys-*.json` and then run A0's tool. If A0 is not done yet, they wait for it or run `merge-lang-rusted.js`-style merging limited to their file.

### 4.7 Sequencing
- **Day 0:** start A0 first (≤ 1 h), then A, B and C in parallel. C1 can start immediately with `-SkipGen`.
- **Phase 1 done** means all P1 items of A, B and C. P2 items of A, B and C continue in parallel.
- After the gore and art merge: one integrator runs `tools/release.ps1`, then Phase 2 (P2-1 to P2-5 first, P2-6 separately with opus), then Phase 3.

---

## 5. Open questions for the user (with recommended defaults)

1. **Licence?** Recommended: **All Rights Reserved for the code and art, with permission to include it in modpacks and servers**, or MIT for the code plus ARR for the assets if you want contributions. The sound files keep their CC0/CC BY licences either way. *Default if no answer: ARR with the modpack/server permission.*
2. **Test menu default?** Recommended: **"Creative" only** (P2-1). It stays handy for testing and is invisible in survival.
3. **Ship machine-drafted translations** (ru, de, pt-br, es, fr, zh-cn, pl) marked "community corrections welcome"? Recommended: **yes**, after A9's coverage tool exists.
4. **Gore in marketing screenshots and GIFs?** Recommended: **one tasteful shot at the default level, with the rest gore-free**, and mention the gore toggle on the page.
5. **Minimum game version:** keep `1.22.7`, or allow `1.22.0`+ after a boot test on an older 1.22? Recommended: **keep 1.22.7** unless you get requests.
6. **First-person arms and the third-person pose:** FP arms stay out (declined earlier). Do the third-person two-handed hold (P2-6)? Recommended: **yes**, because it is the most visible multiplayer gap.
