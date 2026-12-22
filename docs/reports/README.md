# Development reports

These are the working reports of the workstreams that built Modern Arsenal, kept as the record of why things are the way they are. They describe the code **at the time they were written**: where a report and the code disagree, the code wins, and later reports override earlier ones. Current documentation: [DEVELOPMENT.md](../DEVELOPMENT.md) (build, pipeline, tools), [DESIGN.md](../DESIGN.md) (spec and current design notes), [GORE_ARCHITECTURE.md](../GORE_ARCHITECTURE.md), [API_NOTES.md](../API_NOTES.md).

Many screenshots the reports mention were removed from the repository in the 0.500 cleanup (they remain in the git history); the small JPG evidence sheets of later reports are kept in `img/`. Mentions of `docs/reference/` point at a local, git-ignored folder of decompiled game sources that is never published.

**Superseded** marks a report whose subject was later replaced; it is kept for history.

## 0.1: first build (multi-agent)

| Report | Covers |
|---|---|
| [scaffold.md](scaffold.md) | Project scaffold, API research (API_NOTES.md), module wiring and shared contracts. |
| [core.md](core.md) | Firearms core: items, fire / reload / jam logic, packets, hitscan shot resolution, HUD. The hitscan shot model is **superseded** as the default by [v05-ballistics.md](v05-ballistics.md). |
| [data.md](data.md) | First data generator (`gen.js`): items, recipes, lang, validation. |
| [explosives.md](explosives.md) | Grenades, flashbang, RPG rocket entity and explosions. |
| [gunsmith.md](gunsmith.md) | Gunsmith Bench, attachments, gun kit, attachment rendering. |
| [models-a.md](models-a.md), [models-b.md](models-b.md) | First gun models (pistols, SMGs, rifles; shotguns, snipers, LMG, RPG). Geometry **superseded** by the proportion pass and later art passes. |
| [models-c.md](models-c.md) | Misc shapes and their transforms. **Superseded**: the transform script it cites was retired for `derive-transforms.js` ([transforms-fix.md](transforms-fix.md)). |
| [textures.md](textures.md) | First procedural textures (`texgen/gen.js`). |
| [sounds.md](sounds.md) | First synthesized sounds. **Superseded** by [sounds-sourced.md](sounds-sourced.md) (real recordings). |
| [integration.md](integration.md) | First integration: build, boot test, cross-module fixes. |

## 0.1 to 0.2: reviews, fixes and features

| Report | Covers |
|---|---|
| [review.md](review.md) | First code review of `src/` (findings by severity). |
| [review2-firearms.md](review2-firearms.md), [review2-data.md](review2-data.md), [review2-other.md](review2-other.md) | Second review: firearms code; data, balance, text and release readiness; explosives, gunsmith, debug and entry point. |
| [data-fixes.md](data-fixes.md) | Implementation of review2-data (0.2.0): balance and data changes, storage transform checklist. |
| [review3-2026-12.md](review3-2026-12.md) | Third review (2026-12-21, on 0.600.0-pre.2): whole repository in ten areas; land-claim bypass and harvest dupe fixed, what was fixed and what stays open. |
| [transforms-fix.md](transforms-fix.md) | Item transforms derived from the VS render math (`vsemu.js`, `derive-transforms.js`) after the first in-game test. |
| [viewmodel.md](viewmodel.md) | The custom first-person view model (CoD-style): renderer, config, clips, `.mavm`. |
| [testmenu.md](testmenu.md) | Test menu (F8), target dummy, creature spawner and modes. |
| [feature-ideas.md](feature-ideas.md) | Research of player wishes and competing mods; feature opportunities (brainstorm, not a plan of record). |
| [community-research.md](community-research.md) | 2026-11-22 community research (17 forum threads, 16 gun/explosive mod pages): requests vs what we have, ranked gaps. |
| [feature-ammo.md](feature-ammo.md) | Special ammo types and armour penetration. The damage model is **superseded** by the energy model of [v05-ballistics.md](v05-ballistics.md) and the real loads of [v05-ammo.md](v05-ammo.md). |
| [feature-feedback.md](feature-feedback.md) | Client settings (`.maconfig`, ConfigLib) and hit feedback. |
| [feature-rusted.md](feature-rusted.md) | Rusted guns in ruins and restoration at the bench. |
| [feature-showcase.md](feature-showcase.md) | Camo finishes and the gun rack. |
| [sounds-sourced.md](sounds-sourced.md) | Real CC0 / CC BY recordings replace the synthesized sounds. |

## 0.2 to 0.3: premium pass, art, gore, poses

| Report | Covers |
|---|---|
| [premium-audit.md](premium-audit.md) | Product-quality audit and plan (workstreams A to D). |
| [ws-a.md](ws-a.md), [ws-b.md](ws-b.md), [ws-c.md](ws-c.md), [ws-d.md](ws-d.md) | The four workstreams of that plan: docs, handbook and lang merge; player and admin UX; quality infrastructure (release pipeline, tests, loudness, compatibility); client comfort options. |
| [proportions-a.md](proportions-a.md), [proportions-b.md](proportions-b.md) | Proportion audit of the gun models against real dimensions (staged then merged; the staging tools were removed in the 0.500 cleanup). |
| [visual-loop.md](visual-loop.md) | Visual polish loop with in-game screenshots (AutoShot harness introduced). |
| [art-triage.md](art-triage.md) | Every visual asset ranked, with fix lists (input to the art batches). |
| [fp-arms.md](fp-arms.md) | First-person gloved arms, IK rig, hand anchors, choreography. |
| [tp-pose.md](tp-pose.md) | Third-person two-handed gun poses. |
| [gore-w1.md](gore-w1.md), [gore-w2.md](gore-w2.md), [gore-w3.md](gore-w3.md), [gore-w4.md](gore-w4.md) | Gore workstreams: FX pipeline and AutoShot extensions; decal system; body damage, severing and gibs; targets and shared assets. Design: [GORE_ARCHITECTURE.md](../GORE_ARCHITECTURE.md). |
| [qa-final.md](qa-final.md) | Final in-game QA round before 0.3.0. |
| [leftovers.md](leftovers.md) | Remaining fixes before 0.3.0. |

## 0.4

| Report | Covers |
|---|---|
| [v04-destruction.md](v04-destruction.md) | Material-based block destruction by explosions. |
| [v04-gore.md](v04-gore.md) | Reliable wound marks; head bursts instead of flying heads. Hit placement partly **superseded** by [v05-hitbox.md](v05-hitbox.md). |
| [v04-grenade-hands.md](v04-grenade-hands.md) | Grenade hands (pin pull) and the pistol support grip. |
| [v04-handloading.md](v04-handloading.md) | Handloading: spent cases, primers, press, mould. Recipes and charges **superseded** by [v05-ammo.md](v05-ammo.md). |
| [v04-hud-text.md](v04-hud-text.md) | Minimal on-screen text (`HudTextFull`). |
| [v04-rpg.md](v04-rpg.md) | PG-7V round, RPG-7 reload, rocket trail. |
| [v04-testmenu.md](v04-testmenu.md) | Test menu icon sizes and give placement. |

## 0.5 and 0.500.0-pre.1

| Report | Covers |
|---|---|
| [v05-ballistics.md](v05-ballistics.md) | Simulated bullets: flight model, terminal ballistics, zeroing, wind, packets, benchmark. |
| [v05-ammo.md](v05-ammo.md) | Real sourced loads, real handloading charges, case wear. |
| [v05-fixup.md](v05-fixup.md) | Bodies behind walls, tracer loads, realistic shotgun patterns. |
| [v05-hitbox.md](v05-hitbox.md) | Precise, model-based entity hits (`PreciseHits`). |
| [v05-bolt.md](v05-bolt.md) | M40A3 bolt-cycle choreography. |
| [v05-gunparts.md](v05-gunparts.md) | Gun parts in the test menu, UV fix for part models, grip redesign. |
| [v0500-shots.md](v0500-shots.md) | ModDB screenshots and cover art (`tools/moddb`). |
| [v0500-reshoot.md](v0500-reshoot.md) | Re-take of three gallery images. |
| [v0500-cleanup.md](v0500-cleanup.md) | Repository cleanup and documentation pass before the public repository. |

## 0.6 (0.600.0-pre.1)

The research that chose the features, then one report per stream and the integration report. Where a stream report and the integration report differ, the integration report is the later word (final handbook numbers, `BossDamageMult` default 0.5, holster key Z, `compatibleGuns`, `networkVersion`).

| Report | Covers |
|---|---|
| [community-research.md](community-research.md) | Community research (forums, gun mod pages) that the 0.6 features come from: requests versus what we have, ranked gaps. |
| [v06-smallwins.md](v06-smallwins.md) | Prey flees from gunfire, near-miss startle, crouch steadies the aim, `BossDamageMult`, the "Shots to kill" page, camera shake slider. |
| [v06-audio.md](v06-audio.md) | Ear ringing with adaptation, enclosure probe, audio muffle, enclosed noise, distant gunshots with speed-of-sound delay (sounds derived from our own masters). |
| [v06-bayonet.md](v06-bayonet.md) | 6Kh2 and M9 bayonets, the Bayonet bench slot, the V thrust; previews [v06-bayonet-ak47.png](v06-bayonet-ak47.png) and [v06-bayonet-m4a1.png](v06-bayonet-m4a1.png). |
| [v06-feedback.md](v06-feedback.md) | Far impact puffs, body-hit thud, soft round smoke shader, "Reading your shots" page. |
| [v06-holster.md](v06-holster.md) | Leather Rifle Sling and Holster, bag slots with per-slot rules, the draw / stow key, slung-gun rendering. |
| [v06-launchers.md](v06-launchers.md) | M79 and M203, 40x46mm M406 HE and M576 buckshot, leaf sight, arming distance, the `grenade40` entity. |
| [v06-tripod.md](v06-tripod.md) | M192 tripod for the M249: real limits, manning through the vanilla mount seat, stances, server-side arc check. |
| [v06-reliability.md](v06-reliability.md) | Handbook and tooltip crash sweep, two-player test, hardening of the server handlers, the doubled-animation finding. |
| [v06-integration.md](v06-integration.md) | Merging the streams: conflicts and their resolution, final handbook numbering, config and network changes, cross-stream fixes, results. |
| [v06p-pistols.md](v06p-pistols.md) | 0.6 polish: every pistol's firing hand on the M1911A1's spot at the hip (`hipAlign`), the S&W Model 27 fire pose and the pistol trigger-off pose. |
| [v06p-models-a.md](v06p-models-a.md), [v06p-models-b.md](v06p-models-b.md), [v06p-models-c.md](v06p-models-c.md) | 0.6 polish: photo-overlay proportion and finish passes on the 1915+ guns (Marlin 39A / 336, Model 70; Winchester 21, S&W Model 27; Thompson, Garand, BAR). |
| [v06p-photo2.md](v06p-photo2.md) | 0.6 polish: the Marlin 336 re-fitted to a photo overlay (the Winchester 21 photo was unavailable). |
| [v06p-win21.md](v06p-win21.md) | 0.6 polish: the Winchester Model 21 re-fitted to a side photo (30 in barrels, pistol grip, splinter forend, single trigger, hinge pin), hunt-group solver re-checked. |
| [v06p-hands-a.md](v06p-hands-a.md), [v06p-hands-b.md](v06p-hands-b.md) | 0.6 polish, wave 2: hand placement and manual-of-arms clips of the 1915+ guns (Marlins, Model 70, Win 21; Thompson, Garand, BAR, S&W Model 27). |
| [v06p-integration.md](v06p-integration.md) | Merging polish waves 1 and 2: conflicts, the overlay tool consolidation, the generator order fix (full run is a fixed point), regenerated files, checks. |
| [v06p-gorefix.md](v06p-gorefix.md) | Wound marks floating above corpses: the shared element-pose tree of a creature type, per-entity pose matrices. |
| [v06r-security.md](v06r-security.md) | 0.6 review fixes: server-owned shot randomness (Seq window, per-gun salt, server-placed pellets), grenade re-pin, flashbang PvP rules, crater drops, per-stack draw lockout. |
| [v06r-client.md](v06r-client.md) | 0.6 review fixes: own-shot effects flag, dimension-aware sounds and target effects, ADS restore, key conflicts, tips once in the minimal HUD. |
| [v06r-gorebal.md](v06r-gorebal.md) | 0.6 review fixes: gore guards and decal eviction, the M576 25 m zero, glass behaviour, birdshot clarity, cache clearing, gun rack race. |
| [v06r-config.md](v06r-config.md) | 0.6 review fixes: `ConfigSanity` / `ConfigSchema`, `/arsenal config` listing and presets, settings dialog features, `VisualSoundCues`, the worn glyph. |
| [v06r-dataqol.md](v06r-dataqol.md) | 0.6 review fixes: data and text corrections, open to clear on the Winchester 21 and S&W, bench repair feedback, restoration takes 2 kit uses. |
| [v06r-integration.md](v06r-integration.md) | Merging the five review-fix branches: conflicts, cross-branch call reconciliation, the shots-to-kill lang lag, checks, untranslated keys. |
| [v051-ammo.md](v051-ammo.md) | 0.510 ammunition chain: no factory ammo recipes, case dies by real brass mass, the crude copper-age press, black powder rounds, recovered .22 LR cases and brass melting, refill timeline by tech age. |
| [v051-hands.md](v051-hands.md) | 0.510 first-person left wrist of the Marlin 39A and 336: the support-hand orientation (wrist bend 63 -> 14 deg at the hip), the `rAxis` palm offset, why the Win 21 and Model 70 kept theirs. |
| [v051-asset-audit.md](v051-asset-audit.md) | 0.510 asset audit: every model, texture and sound ranked P1-P3 from 506 in-game captures, a static scan and sound measurements; the fix batches A-G. Area reports: [guns-a](v051-audit-guns-a.md), [guns-b](v051-audit-guns-b.md), [items](v051-audit-items.md), [world](v051-audit-world.md), [static](v051-audit-static.md), [sounds](v051-audit-sounds.md). |
| [v051-art-integration.md](v051-art-integration.md) | 0.510 art integration: the seven art batches merged (conflicts, two lead fixes: foregrip anchor names, iron gun-part shapes), checks, in-game before/after sheets, the status of every audit row and the open follow-ups (Marlin ADS framing needs an ADS support-hand anchor). |
| [v051-art-transforms.md](v051-art-transforms.md) | 0.510 art batch G: case icon scale by caliber, rocket icon, grenade first-person size, ground drop floors, centred icons |
| [v051-hands2.md](v051-hands2.md) | 0.510 first-person left wrist of every other long gun (and the foregrip / Thompson grip): per-geometry hand frames, wrist bend 59-87 -> 11-32 deg at the hip, the wrist-audit / wrist-search tools, AutoShot before / after sheets. |
| [v051-hands3.md](v051-hands3.md) | 0.510 per-pose hand anchors (ADS / sprint variants blended with the pose), the cheek-weld ADS of the Marlins and Model 70 (eye on the comb, adsFov / adsShoulder / stock tilt / clip damping, near-plane check), sprint wrist 40-72 -> 23-33 deg on every long gun, the visible 39A tube-load round; before/after AutoShot sheets. |
| [v051-art-orig.md](v051-art-orig.md) | 0.510 art batch B: ADS sight pictures and crude parts of the 14 original guns (M4A1, SCAR-H, M249, R870, scope ocular, UMP45, small sights). |
| [v051-art-items.md](v051-art-items.md) | 0.510 art batch C (items): primers, case dies, cases, trays, optics, laser, extmag, foregrip: before/after strips and hand-offs. |
| [v051-art-finish.md](v051-art-finish.md) | 0.510 art batch D (materials and finishes): bench refuses finishes on the pack, steel repainted by every finish, blued steel / walnut / rust / Temporal Rust / desert / arctic / Cerakote, scope overlays, slot icons; before/after sheets. |
| [v051-art-world.md](v051-art-world.md) | 0.510 art batch E: first-person sleeve texture and wrist taper, M192 tripod, gun rack frame, dummy burlap, steel target rust, scorch decals. |
| [v051-art-sound.md](v051-art-sound.md) | 0.510 art batch F (sound): rows #15, #16, #26, #32 and the cheap P3s of the asset audit, with before/after measurement tables. |
| [v051-loudness.md](v051-loudness.md) | 0.510 loudness pass: vanilla reference levels (with their call volumes from the decompile), the VS 1.22.7 playback model (volume clamp, distance curve, sliders), old/new gunshot ladder, sound ranges, the GunshotVolume option. |
| [v051-art-pack.md](v051-art-pack.md) | 0.510 art batch A: the 1915+ guns in first person. Semi-buckhorn rear sights and bead fronts for the Marlins and Model 70, the Marlins' firing hand lower (anchor boxes), exact receiver tops, dark small parts, S&W 27 hip in profile, floating BAR / Thompson parts joined, Garand side knobs; the "frozen" 39A / S&W 27 reloads were a harness artefact. Before/after emulator and in-game sheets. |
| [v051-art-pack2.md](v051-art-pack2.md) | 0.510 art batch A, round 2 (after hands3): sloped receiver backs on the Marlins and the Model 70 bridge (the cheek-weld ADS showed a dark block under the notch), rounded M70 shroud; near-plane cuts at ADS removed (M4A1 / AK-47 adsDist 0.24, BAR firing hand lower at ADS; M40A3 left, hidden by its scope overlay); wrist-audit and near-clip before/after tables. |
| [v07-bridge.md](v07-bridge.md) | Built as 0.500.0-pre.3 (never released; merged into 0.510.0-pre.1, see the next row): corroded rounds (misfire, pull-down, loot), the `modernarsenal:bridge` / `modernarsenal:noise` events for other mods, the blast guard, `/arsenal bridgetest` and `noisetest`. |
| [v051-bridge-merge.md](v051-bridge-merge.md) | 0.510 merge of the Backrooms bridge: conflicts, `bp` before `old` in the type order, every ruin-loot round corroded (vessels, chests, bundles), the .22 pull-down returns its `casing-22lr`, new contract fields `ammoLootMult` / `ammoTypes`, boots with Backrooms (query answered in a Backrooms world). |
| [v052-lewis.md](v052-lewis.md) | 0.520 the Lewis gun: variant and balance decisions, the model from a photo overlay (true octagons, the 16-sided pan), pan clips and the per-shot drum step, hands, checks. |
| [v052-lewis-sounds.md](v052-lewis-sounds.md) | 0.520 Lewis sounds: shot, pan off / on, combined reload; sources, licences, loudness numbers. |
| [v052-soundtest.md](v052-soundtest.md) | 0.520 in-game sound test (dev tool): 38 tests that equip and set up, live per-sound gains, ratings and notes, HUD hotkeys, autosave, the report tool; design, verification, limits. |
| [v052-loudset.md](v052-loudset.md) | 0.520 louder gunshots as an A/B set "B" (sound test only; **rejected on listening and removed in v052-gunfire**): the designed body / tail / compression per class, A vs B loudness table and sheets, the A/B switch, audible sound-test gains above 100 % by layered voices (kept). |
| [v052-dud.md](v052-dud.md) | 0.520 40 mm dud feedback: new clink sound, grey puff, once-per-session shooter hint |
| [v052-gunfire.md](v052-gunfire.md) | 0.520 gunfire at the sound test's 300 % (x3 through an OpenAL Soft 1.23 limiter model, baked from the masters) and a 10/3 distance stretch (level at 100 m = the old 30 m) with explicit SoundParams; set B removed, sound-test gain baseline, curve math, old vs new levels per gun and distance, AutoShot proof of the client SoundParams. |
| [v052-m4sight.md](v052-m4sight.md) | 0.520 M4A1 iron sights: the 0.510 rear peep still read as a box at ADS; now a thin ghost ring, adsDist 0.24 -> 0.30; before/after AutoShot sheets. |
| [v052-compat.md](v052-compat.md) | 0.520 other-mod compatibility: Quivers and Sheaths Fork soft patch (how its slots accept items, generated patch), ArdynLeveling findings (why nothing can be shipped), decisions. |
| [v052-world.md](v052-world.md) | 0.520.0-pre.3 the world reacts: bird flush (**removed in v052-trim**), muzzle blast on the ground and the RPG backblast, far bullet holes (why they stopped at 64 m), terrain echoes; AutoShot shots and log evidence. |
| [v052-303.md](v052-303.md) | 0.520.0-pre.3 .303 British: the caliber (sourced loads, rimmed short-life cases), the Lewis gun moved to the British Mk I in .303 with the save migration of loaded .30-06 rounds, and the Lee-Enfield SMLE Mk III* (photo-overlay model, charger loading in 5-round steps, clips, sounds, checks, open issues). |
| [v052-gapfix.md](v052-gapfix.md) | 0.520.0-pre.3 three known issues fixed: the view comes off a full-screen scope for the bolt cycle, M203 observer flash at the launcher plus its own `GunOverrides` key (falls back to m79), tripod laser drawn; AutoShot sheets. |
| [v052-wallgun.md](v052-wallgun.md) | 0.520.0-pre.4 guns lean against walls (ModDB ask): the `MALeanable` behavior and the `leanedgun` block over vanilla ground storage (WallHalves), `groundLeanTransform` generated from the shape bounds, rusted guns included; AutoShot check. |
| [v052-underfire.md](v052-underfire.md) | 0.520.0-pre.3 Under fire: suppression (vignette and flinch from other players' bullets and blasts; **removed in v052-trim**), close impact fragments and snap, brass landing sounds by surface; numbers, what was seen in the logs, the unverified vignette. |
| [v052-heavy.md](v052-heavy.md) | 0.520.0-pre.3 machine guns: bipods for the BAR, the Lewis gun and the M249 (server-decided ledge / ground rules, legs in first and third person), the Thompson 50-round Type L drum, barrel heat (LMG rate and jam penalties; **smoke-only since v052-trim**) and barrel smoke; in-game AutoShot evidence. |
| [v052-gaps.md](v052-gaps.md) | 0.520 third-person gaps: bayonet stab animation, bayonet block hits (sounds, chips, sparks, wear), draw / stow animation for other players, sling clearance (head-clip check, new sling angle and position); emulator and in-game frames, MP check. |
| [v052-fixes.md](v052-fixes.md) | 0.520.0-pre.3 post-review fixes: draw pose recorded as the hold animation, stab window reset, bipod sprint mismatch, bipod replaces the crouch bonus, BipodProbe dimension, BipodVisuals.Clear, draw-pose tolerance |
| [v052-trim.md](v052-trim.md) | 0.520.0-pre.3 post-review trim (2026-12-03, user decisions): suppression and the bird flush removed, barrel heat smoke-only (client clock, no rate / jam effect, no server options), review fixes (echo delay and gain cap, strongest-three echoes, voice reservation, leaves-only foliage, ReducedFlash sparks, brass earshot, no M203 observer ground blast); BAR rate at heat 0.64, smoke, echo log evidence. |
| [v052-win21hand.md](v052-win21hand.md) | 0.520.0-pre.4 support hand through the barrels (ModDB report on the Winchester Model 21): new forend holds for the Win 21, Model 70 and SMLE (fingers wrap the forend under the barrel, less wrist bend); hand-clip.js glove-vs-steel check of eight long guns at every pose and clip phase; emulator and in-game before / after. |
| [v052-era.md](v052-era.md) | 0.520.0-pre.4 Gun era limit: world setting (Create World screen) and server option EraLimit cap guns by introduction year; recipes, loot, rusted finds, traders, bench restore and the starting kit follow it; years with sources, tests, boot checks at each tier. |
| [v052-nativearms.md](v052-nativearms.md) | 0.520.0-pre.4 Native first-person arms (`FpArmsStyle`, new default): the vanilla blocky arm in the character's own skin and worn clothes, cut from the dressed player shape and posed by the existing IK rig; gloved arms kept as the other choice; the skin-texture bug found in game, the support-hand tuning, before / after AutoShot sheets of every gun category and three outfits. |

## Further reports (0.5 to 0.6, not in the tables above)

| Report | Covers |
|---|---|
| [v0500-fix-firearms.md](v0500-fix-firearms.md) | 0.500 fixes from the firearms review: ballistics, ammo and firearm findings (12), each checked against the code first. |
| [v051-research-mod.md](v051-research-mod.md) | Research: M1911A1 / .45 ACP early-game facts from the mod's own data (0.500.0-pre.2). |
| [v051-research-vanilla.md](v051-research-vanilla.md) | Research: vanilla VS 1.22.7 creature HP, damage and hits-to-kill, for gun balance. |
| [v051-early-balance.md](v051-early-balance.md) | 0.510 early-game balance research and the starting-kit decision (Marlin 39A, .22 LR). |
| [v051-startkit.md](v051-startkit.md) | 0.510 starting kit implementation (Marlin 39A with .22 LR, version bump). |
| [v051-loot.md](v051-loot.md) | 0.510 ruin loot, "rare but meaningful": rates for .22 finds and rusted guns. |
| [v053-54r.md](v053-54r.md) | 7.62x54mmR caliber, Mosin-Nagant M91/30 with spike bayonet, SVD Dragunov. |
| [v053-mauser.md](v053-mauser.md) | 7.92x57mm Mauser caliber, Kar98k, S84/98 and Pattern 1907 bayonets. |
| [v053-ppsh.md](v053-ppsh.md) | 7.62x25mm Tokarev caliber and the PPSh-41 with its 71-round drum. |
| [v053-mp40.md](v053-mp40.md) | The MP40 in the existing 9mm. |
| [v053-balance.md](v053-balance.md) | 0.520.0-pre.4 balance changes from the balance audit. |
| [v053-meteoric.md](v053-meteoric.md) | Meteoric iron gun parts and their look. |
| [v053-simpleammo.md](v053-simpleammo.md) | Simple Ammo world option: calibers grouped into ammunition classes. |
| [v053-worldopts.md](v053-worldopts.md) | Starter weapon, first-person arms options and the Modern Arsenal world-creation tab. |
| [v053-crash-singleplayer.md](v053-crash-singleplayer.md) | Singleplayer crash with Real World (0.520.0-pre.4): cause and fix. |
| [v053-integration.md](v053-integration.md) | Merge of the nine v053 branches into 0.520.0-pre.4 (merge order, follow-ups, checks). |
| [v06-visual.md](v06-visual.md) | v0.6 in-game visual verification pass (AutoShot sheets). |
| [v06g-loads.md](v06g-loads.md) | 1915+ gun pack, loads area (phase 1): load data, tests and the splice for phase 2. |
| [v06g-models.md](v06g-models.md) | 1915+ gun pack, models (phase 1): eight new cuboid gun shapes. |
| [v06g-sounds.md](v06g-sounds.md) | 1915+ gun pack, sounds: 45 new weapon sounds through the sound pipeline. |
| [v06g-gunpack.md](v06g-gunpack.md) | 1915+ gun pack phase 2a, data: the 8 guns, 12 loads, 4 calibers and the tier rule wired into the generators. |
| [v06g-mech.md](v06g-mech.md) | 1915+ gun pack phase 2b, mechanics: lever, break-open, revolver and en-bloc clip actions. |
| [v06g-poses.md](v06g-poses.md) | 1915+ gun pack phase 2b, poses: held, rest, first and third person for the 8 pack guns. |
| [v06g-polish.md](v06g-polish.md) | 1915+ gun pack first-person polish of the new mechanic clips. |
| [v06g-pistolfp.md](v06g-pistolfp.md) | v0.6 first-person pass for the three pistols (hip pose, two-handed grip). |
| [v06p-ads.md](v06p-ads.md) | ADS clutter audit of the 15 older guns (hand coverage of the sight picture). |
