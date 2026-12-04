# Changelog

All notable changes to Modern Arsenal. Format: [Keep a Changelog](https://keepachangelog.com/); versions follow semver. Every release states the game version, whether saves stay compatible and whether server and clients must update together. Back up your world before updating.

## [0.520.0-pre.3] - in progress

Game version 1.22.7. Saves stay compatible (a Lewis gun loaded with .30-06 gives its rounds back, see Changed). Server and clients must update together.

### Added
- **.303 British** caliber: the rimmed cartridge of the Lee-Enfield and the Lewis gun. Three sourced loads (174 gr Mk VII ball, 174 gr W Mk I armor-piercing, 180 gr soft point) and the black powder handload; once-fired, worn and tired cases (about 4 reloads: Lee-Enfield brass stretches), a .303 British case die, reload recipes for the iron and the crude press, corroded rounds and an ammo tray, ruin loot, the commodities trader buys the cases, handbook and guide pages.
- **Lee-Enfield SMLE Mk III*** (.303 British, 1916): the British service rifle of both world wars. Bolt action that cocks on closing, a 10-round magazine filled from the top through the open bolt with two 5-round chargers (a reload step loads a whole charger: 1.2 s), 15 damage, iron sights only (a front blade between two protecting ears and a U notch), no attachments and no bayonet yet. Steel tier, gunsmith grid recipe, rusted version in the ruins, its own shot sounds and charger sound, handbook entries and a paragraph on the hunting page.
- **Quivers and Sheaths Fork compatibility** (soft, only active when that mod is installed): every Modern Arsenal cartridge and shotgun shell (not the 40 mm grenades or the rocket) fits the firearms pouch and the bandolier, pistols fit the pistol sheaths and holsters, and all other guns fit the shoulder firearms sling, drawn with stand-in models. Nothing changes without that mod. ArdynLeveling: see docs/reports/v052-compat.md (needs a change on its side).

- **The world reacts** (three client settings, all on by default): **terrain echoes** (shots you hear echo from cliffs, hillsides and big structures within 300 m, delayed by the distance: several echoes in a valley, none on an open plain, a short diffuse tail in a forest; suppressed shots barely echo; none in caves), **birds flush from the trees** (an unsuppressed shot near a canopy can startle a flock of dark birds with wing and alarm sounds; day and dry weather only, a canopy stays empty for a few minutes) and **muzzle blast on the ground** (dust, snow puffs, grass and leaf bits or a ring of spray when the muzzle is within about 1.2 m of the ground, scaled by the gun; the RPG-7 throws a backblast cloud from the ground behind you).

### Changed
- **Lewis gun** is now the British **Lewis Mk I in .303 British** (it was the U.S. Model 1917 in .30-06; same item code, same model, which was already traced from a Mk I). 9.5 damage per shot (was 10). A Lewis gun that still holds .30-06 rounds from an older save unloads them the moment you hold it: the rounds come back to your inventory with their type and case wear (what does not fit drops at your feet) and a chat line says so.
- **40 mm duds are easy to see and hear.** A round that hits inside its fuze arming distance (14 to 27 m, by design) used to break with a quiet thunk and a few dark specks, which was easy to miss and read as "the grenade did not explode". It now rings with a sharp metallic clink (new sound, audible to 32 m) and a grey dust puff, and the first dud of a session tells the shooter why in chat ("the 40 mm fuze arms only after 14 to 27 m of flight"). Applies to the M79 and the M203; the RPG-7 has no arming distance.

### Fixed
- **Bolt cycle under the scope.** After a shot with a full-screen scope (the M40A3, or a Model 70 or lever rifle wearing a scope) your view now comes off the scope while the bolt is worked: the overlay fades out in about 0.1 s, the zoom eases out, the first-person bolt animation plays in view, and the scope fades back in as the bolt closes if you are still aiming. The gun could not fire during the cycle before and cannot now; the next shot is possible at the same moment. Client option `ScopeBoltCycleOffScope` (default on).
- **Laser on the tripod gun.** The laser of a gun on the M192 tripod is drawn for the gunner (third person) and for other players, starting at the mounted gun and following its barrel.
- **M203 seen by other players.** The muzzle flash, smoke and (with realistic ballistics and 40 mm buckshot) the tracer of an M203 shot now start at the launcher under the barrel instead of at the rifle's muzzle.
- **M203 `GunOverrides` key.** The M203 can be tuned on its own with `"m203"` in `GunOverrides`. An existing `"m79"` entry still applies to the M203 for every key that `"m203"` does not set, so old configs behave as before; `"m203"` never changes the M79 or the M4A1.
- **Bullet holes at long range.** Hits more than 64 m away (the gore draw distance) left debris but no hole; holes now appear up to your view distance (the terrain your client has loaded, at most 640 m).
- **M4A1 iron sights no longer block the view.** The rear peep at ADS was a screen-filling box with a tiny hole that hid the horizon and distant targets. It is now a thin ghost ring with a larger aperture (about 30 % smaller on screen), and the eye sits a little further back.

## [0.520.0-pre.2] - 2026-11-30

Game version 1.22.7. Saves stay compatible. Server and clients must update together.

### Added
- **Sound test** (dev / tester tool, needs the `gamemode` privilege like the test menu): a panel (K, or the Sound test button of the F8 menu) with 38 tests that equip the right gun, ammo and targets and list every sound of the mod; per sound a live volume slider (0 to 300 %, in dB), a preview at 0 / 10 / 30 / 100 / 200 m (gunshots through the same path as in play, near or distant sound by distance), ten vanilla sounds for comparison, per test loudness felt, quality and notes, all autosaved to `ModConfig/modernarsenal-soundtest.json`; a HUD strip with [ ] ;  and quote hotkeys while you play. Players who never open it hear the unchanged shipped volumes. `tools/soundsrc/soundtest-report.js` turns the saved file into a report with proposed default changes.
- Sound test sliders above 100 % are audible (played as 2 or 3 identical voices, "layered preview"). The experimental louder gunshot set B that was compared there for a while was rejected on listening and removed (`sounds/weapon/loud/`, the A / B switch and its comma key).

### Changed
- **Gunshots are louder and carry much further.** Every gun's shot (all 24 guns, the M79 / M203 and the RPG-7 launch, suppressed shots and the distant echoes) is now as loud as the sound test's 300 %, the level chosen by ear: the crack stays at full scale, the body and echo of the shot are 9.5 dB louder. And the sound fades over more than three times the distance: a shot 100 m away sounds as one 30 m away did, one 33 m away as one 10 m away did. Rifles, shotguns and machine guns are loud to about 30 m and heard to 640 m, pistols to 533 m, the .22 to 400 m; the switch to the distant echo moved out with it (rifles at 363 m, pistols at 181 m) and stays smooth. Suppressed shots fade out by about 50 m. Creature hearing, ear ringing and every other gameplay range are unchanged. The Gunshot volume option still turns them down.
- Sound test: volumes saved before this change for gunshot sounds are ignored (they would count on top of the new level; the panel shows 100 %), and kept in the file for the report.

### Fixed
- First-person arms: a flickering patch at the wrist (the glove's wrist block shared a face with the gauntlet, which z-fought at every wrist angle; the bare-arm outfit had the same at the forearm). Every part that overlaps the gauntlet now sits inside it.
- First-person grenades: the arms reach the hands again. The 0.510 icon pass shrank the grenade view model (scale 0.5 -> 0.32) and the arms shrank with it, so they could no longer reach the grip (a floating left hand and a cut-off forearm while pulling the pin). Scale is back at 0.5 and the hold sits further out (hip at 0.45 instead of 0.36), so the grenade still looks smaller than before 0.510. The throw no longer pulls the right hand off the arm at the release and follow-through.

## [0.520.0-pre.1] - 2026-11-28

Game version 1.22.7. Saves stay compatible. Server and clients must update together (a new item).

### Added
- **Lewis gun** (`modernarsenal:gun-lewis`, light machine gun, steel tier): the Lewis automatic machine gun of the First World War in its U.S. Model 1917 form (Savage Arms, .30-06, so it shares cartridges, cases and dies with the Garand, the BAR and the Model 70). Automatic only, about 550 rounds a minute, a 47 round pan magazine on top that turns as the gun fires, the wide radiator casing around the barrel, a ladder rear sight with an aperture and the field bipod folded back under the casing. It hits like the BAR (10 per shot) and holds more than twice as much, but it is heavy: the slowest gun to carry (held speed 0.80), wide at the hip and a 4.2 second pan change. Reloading lifts the pan off its post and seats a new one; from empty the cocking handle on the left is pulled as well. Grid recipe from two heavy barrels, two large receivers, a mechanism, a stock and a grip (all steel). Own model made against a museum photo at true scale, own shot and pan sounds, a rusted ruin find (rarer than the BAR), handbook entry and a line on the "Hunting and the 1915+ guns" page. No attachments and no camo finishes, like the other 1915+ guns.

### Changed
- The bridge reply for other mods reports 24 guns (`guns`).

## [0.510.0-pre.1] - in progress

**Game balance and early gameplay.** Theme of this pre-release; more entries follow as the feature set is settled.

### Added
- **Starting kit**: every player gets a kit once, the first time they join a world in survival mode (tracked per player UID in the save game, so rejoining or dying never gives another; a creative player gets nothing and is not marked). Default: a Marlin 39A (.22 LR) at 50 % durability with a full tube of 19 standard .22 LR rounds, plus one full stack of 100 loose .22 LR (119 rounds). Server options `StartingKit` (default true) and `StartingKitItems` (a list of { Code, Quantity, Loaded, Durability }; unknown codes are skipped with one warning, guns in `DisabledGuns` are skipped); admin commands `/arsenal startkit give <player>` and `/arsenal startkit reset <player>`. Note: players of an existing world have no marker yet, so each gets the kit the next time they join in survival mode.
- **Case dies** (iron age): one per caliber (9mm, .45 ACP, .50 AE, 5.56, 7.62x39, 7.62x51, .50 BMG, 12 gauge hulls, .22 LR rimfire, .30-30, .30-06, .357 Magnum, which also draws .38 Special), smithed on the anvil from an iron or steel ingot, 300 batches. A die and brass ingots draw new once-fired cases, by the real brass weight of the case: 40 9mm, 26 .45, 25 5.56, 21 7.62x39, 14 7.62x51, 12 .30-06 cases per ingot, 11 .50 BMG cases from 4 ingots; 12 gauge hulls from 2 brass bits and a parchment (8). The 7.62x39 die also makes the steel-cased military rounds in one craft from an iron or steel ingot (21).
- **.22 LR rimfire die**: 5 brass bits, 3 priming compound, 1 powder and 16 lead bits with the bullet mould make 60 new .22 LR rounds (the hollow point takes a copper bit, the subsonic a little fat). The .22 LR is still never reloadable.
- **Crude Reloading Press** (copper age): 3 copper or bronze ingots, a stick and 3 planks, no anvil part. Loads 5 rounds per craft (10 for the pistol calibers 9mm, .45 ACP, .50 AE, .357 and .38 Special), crushes about one case in ten (the recipe simply takes more cases) and lasts about 25 crafts. The iron Reloading Press stays the full-size upgrade.
- **Black powder**: 3 saltpeter, sulfur powder and charcoal make 4. It replaces blasting powder one for one in every reload recipe and in the rimfire die, and makes a new **black powder (BP)** round for each reloadable caliber and the .22 LR: 15 % less muzzle velocity in pistol calibers and the .22 LR (about 0.82x the damage), 30 % less in rifle calibers (5.56, 7.62x39, 7.62x51, .30-30, .30-06, .50 BMG: about 0.65x), 10 % in 12 gauge, and a thick cloud of muzzle smoke. The hitscan ballistics mode uses the same per-caliber factors (damage 0.82x / 0.65x / 0.81x, range 0.85x / 0.70x / 0.90x). Blasting powder stays the full-power powder.
- **Spent .22 LR cases** are now recovered like other cases (`modernarsenal:casing-22lr`, one wear tier, same `CasingRecoveryChance`), and they and every tired case **melt down to brass** in a crucible (920 °C). Melting never gives back more brass than drawing the cases cost (90 % of the case's brass comes back, a die puts 80 % of an ingot into its cases).
- **Ruin loot: rare but meaningful** (see `docs/reports/v051-loot.md`): early finds now favour the starting caliber. Loot vessels (tool and ore variants) weight corroded .22 LR up to about a third of their ammo finds (5 to 15 rounds, was 8 to 20 at 11%) and gain spent .22 cases (`casing-22lr`, melt down to brass; entries for items that do not exist yet are skipped with one log warning) and primers. Chests and crates filled by the vanilla `resource`, `gear`, `materials-mining`, `copperweapon`, `ruinedweapon` and `coppertool` randomizers (underground ruins, translocator sites, ruined houses) can now hold a handful of .22 rounds or cases, primers, rounds of the common calibers and, rarely, a rusted mechanism or barrel; no whole guns. A rusted gun from a vessel usually (80%) brings about half to one magazine of its caliber, sometimes (25%) spent cases or hulls; a rusted part brings a plausible mix (45%). Estimated rates: a small .22 find about every 2 h of exploring, primers about every 3 h, a rusted gun still about every 16 h. New server option `RuinAmmoLootMult` (default 1, 0 to 20; ammunition, cases and primers only, on top of `RustedGunLootMult`; `RustedGunLoot=false` still switches all of it off). Chest loot is added when the server starts and only to newly generated chunks.

- **Corroded rounds** (handbook "Modern Arsenal 22: Corroded rounds"; merged from the Backrooms bridge branch): `ammocorroded-<caliber>` for 9mm, .45 ACP, .22 LR, 12 gauge, .357, .30-30, .30-06, 5.56, 7.62x39, 7.62x51, .50 AE and .50 BMG, with aged and corroded models and icons. They fit the matching guns as their own ammo type (the ammo type key selects them, tag OLD), hit about 10 percent softer and misfire about 15 percent of the time: the round is lost and the gun jams until you clear it with R. The server rolls the misfire from the gun's server-owned shot seed (salt and shot index), so the client predicts the same result. New server option `CorrodedMisfireChance` (0.15; 0 = never). With `EnableAmmoTypes` off they are inert and the ruins drop plain rounds. The test menu (F8) lists them.
- **Every loose round in ruin loot is corroded**: the vessels' corroded ammo roll, the rounds that come with a rusted gun or part, and the rounds in chests and crates. Spent cases and primers are unchanged, and so are the find rates.
- **Pull-down**: a corroded round and a knife in the crafting grid give its components back, never a cartridge: lead bits by bullet weight and a worn case (a worn hull for the 12 gauge) to reload. Four .22 LR rounds give one lead bit and their four spent .22 cases (not reloadable, they melt down to brass); the steel-cased 7.62x39mm gives lead plus an iron scrap bit and no case. The powder and primer are spoiled and do not come back.
- **Bridge for other mods** (`docs/API_NOTES.md`, README "For other mods"): the event `modernarsenal:bridge` is answered with the mod version, the rusted-loot settings, the disabled guns, the gun count, the corroded-ammo calibers, `RuinAmmoLootMult` (`ammoLootMult`) and `EnableAmmoTypes` (`ammoTypes`); the event `modernarsenal:noise` is pushed for every shot sweep, launch and explosion with position, radius, kind, shooter and item, whatever `NoiseAttractsMobs` says. Server side only, no assembly references. Dev commands (`controlserver`, also from the server console): `/arsenal bridgetest [noise]` and `/arsenal noisetest <x> <y> <z> [gun id|frag|flash|rocket|40mm] [suppressed]`.
- **Blast guard**: a block whose rock-blast resistance (`GetBlastResistance`) is 1000 or more is never destroyed by Modern Arsenal explosions in the `material` and `all` modes (`all` skips the whole blast, like it does for reinforced blocks). Lets other mods protect their blocks. Bullets respect it too: blast-proof glass (Backrooms protected glass) is never shot out, the round stops on it.
### Changed
- **No more factory ammunition**: the grid recipes for finished cartridges of every caliber (9mm, .45 ACP, .50 AE, 5.56, 7.62x39, 7.62x51, .50 BMG, 12 gauge, .22 LR, .30-30, .30-06, .357 and all their special loads) are gone. Every round is now a case, a primer, powder and a bullet put together in a press (or, for the .22 LR and the steel-cased 7.62x39, in their die). Rockets, 40 mm rounds and grenades keep their recipes. Item codes are unchanged, traders are unchanged, existing ammunition in saves stays usable. Handbook (Getting started, Ammunition, Handloading), README and FAQ updated.
- **First-person left hand on the Marlin 39A and Marlin 336**: the support hand now lies along the forearm under the forend, palm cupping it from below and to the left and fingers round the far side, instead of hanging from the left side of the forend with the knuckles pointing down (the wrist was bent about 63 degrees at the hip and 76 when aiming; now about 14 and 25).
- **First-person left hand on every other long gun** (MP5, UMP45, M4A1 and its M203, AK-47, SCAR-H, 870, SPAS-12, M40A3, Barrett, M249, M79, Winchester 21 and 70, Garand, BAR, Thompson, and the foregrip attachment): the support hand now holds the handguard, forend or pump from below with the knuckles along the forearm, instead of hanging from its left side with the wrist kinked (about 60 degrees at the hip and 75 to 120 when aiming; now 11 to 32 at the hip and 12 to 42 when aiming). The big dark glove block left of the rear sight when aiming is gone on most guns. Sprint is the compromise: the wrist bends more there than before.
- **Aiming down the sights**: the Marlin 39A / 336 receivers and the Model 70 bridge now slope down to the tang behind the rear sight instead of showing a flat dark block under the notch, and the M4A1 charging handle, the AK-47 receiver and the BAR firing hand are no longer cut open by the camera at ADS.
- **1915+ guns in first person**: the Marlin 39A, Marlin 336 and Model 70 have a real open-sight picture (semi-buckhorn rear sight with a U notch and a diamond, brass bead on a post, no hood bar in the notch, no grey parts under the sight line); the firing hand of the Marlins sits lower on the grip, so it no longer stands over the stock at the hip or fills the side of the sight picture; darker bolts, pins and screws instead of light-grey squares; the S&W Model 27 is held in profile at the hip; floating BAR and Thompson parts are attached, and the Garand sight knobs no longer show as two crosses beside the aperture.
- Sight pictures of the original guns: readable A2 peep on the M4A1, a flip-up rear aperture and low rail on the SCAR-H, thin M249 leaves and handle posts, a rear notch on the R870, a recessed dark eyepiece on the Barrett and M40A3 scopes, cleaner UMP45, MP5, M9 and Deagle sights.
- **Item art**: the six primer sizes, the twelve case dies and the ammo tray labels each have their own colour; once-fired, worn and tired cases read apart (brass, bronze, green-grey); optic lenses look like coated glass; the red dot is lower and no longer fills the sight; laser, extended magazine and foregrip are redrawn in their own colours.
- **Finishes and materials**: every finish now repaints the whole modern gun (receiver, slide and barrel as well as furniture; the Deagle gets all eight), the 1915+ guns show a note at the bench instead of offering a finish that cannot show (the server refuses it too), blued steel is a deep blue-black with brushed streaks, walnut loses its black knot holes, rust is evenly spread and no longer turns pack wood ghost-grey, Temporal Rust reads as corroded oxide, desert, arctic and Cerakote get breakup and wear, scope / ACOG / PGO-7 reticles are 2-3 px with a clear lens that clears the hotbar, and the muzzle and optic slot icons are redrawn.
- World art: readable cloth on the first-person sleeves with a smoother wrist, a sturdier M192 tripod, a framed gun rack, woven target-dummy burlap, softer steel-target rust and scorch marks.
- Icons and drops: case piles are sized by caliber (a .22 pile is smaller than a .50 BMG pile) and sit clear of the stack count, the rocket icon lies on the diagonal, dropped pistols, SMGs and small items are large enough to see on the ground, the held grenade is smaller.
- **Sound pass (asset audit batch F)**: gore, bayonet, grenade-handling and tinnitus sounds now sit clearly under the gunshot that causes them (they were louder than rifle shots); the double bang on the Thompson, UMP45, Deagle, SW27 and M1911 variants is gone; the M249 has a proper crack, the M79 a top end, the grenade throw a real whoosh; shotguns eject hulls with the hull sound, revolvers cock the hammer after each shot; dry-fire, fire-mode and jam clicks have variants and vary in pitch; the BAR and Barrett have their own reload sounds for other players.
- **Louder gunshots** (see `docs/reports/v051-loudness.md`): every unsuppressed shot now plays at (or just under) full scale, level with the loudest vanilla impact sounds and well above an anvil strike: the Marlin 39A .22 is about 10 dB louder than before (it was quieter than smithing), pistols 5 dB, rifles 2.5 dB, shotguns 1.5 dB; the RPG and explosions 3.5 dB (a grenade now sits with the vanilla bombs and thunder). Suppressed and distant shots rise with them. Shots carry further and stay loud at a distance: sound range pistol 48 -> 64 blocks, SMG and the S&W 64 -> 80, rifles, shotguns, LMGs, the Garand / SCAR-H and the hunting rifles 96 -> 128, sniper rifles and the RPG -> 160, the .22 40 -> 48, the M79 / M203 64 -> 80. New client option **Gunshot volume** (`GunshotVolume`, 0..1, default 1) turns just the shots and explosions down, on top of Weapon volume.
- **Cheek-weld ADS on the hunting rifles, sprint hands, the .22 tube load** (see `docs/reports/v051-hands3.md`): aiming the Marlin 39A, Marlin 336 and Model 70 now puts the eye forward on the comb with a slightly narrower view-model lens, so the rear sight and bead read about twice as large and the stock comb and the firing glove are out of the picture (the 39A butt stock dips under the cheek and its lever cycle no longer lifts the gun into the eye while aiming); the shoulders stay with the butt, so the support wrist bends no more than before (9 deg at ADS on the Marlins, was 25). First-person hand anchors can now have their own ADS and sprint variants, blended with the pose: every long gun gets a sprint hold under the forend (support wrist 23-33 deg while sprinting, was 40-72; no fingertips over the BAR forearm, lower on the Garand and Model 70), and the firing hands of the three rifles sit lower on the grip while aiming. The 39A loading hand now pinches the round with the fingers towards you, so the .22 is visible on its way into the tube.
- The noise sweep of a shot now always runs its 0.5 s throttle (it used to run only when a noise option was on), so the bridge can push it; creatures react exactly as before.
- The headless boot test (`tools/merge/boot-test.ps1`) fails when the server does not log the bridge and noise self-tests.

Game version: Vintage Story 1.22.7. Save compatible: yes (no item codes removed or renamed; the new server options are added to your `ModConfig/modernarsenal.json` with their defaults). Server and clients must update together: yes (`networkVersion` is now `0.510.0-pre.1`).

### Fixed
- **Integral scopes (M40A3, Barrett)**: the scope overlay now fades in between ADS 0.45 and 0.6 and the gun is hidden from 0.58 (was 0.85 to 1.0, hidden at 0.9), so the M40A3 cheek riser no longer shows cut open by the near plane while aiming in. Attachment optics and the RPG-7 PGO-7 keep the old timing.
- **Tests**: the config warning-capture test no longer picks up warnings from other test classes running in parallel (it was flaky about one run in ten).

## [0.500.0-pre.2] - 2026-11-23

**Second pre-release, for testers.** Adds the 1915+ gun pack (eight guns, four calibers, real lever, break-open, revolver and en-bloc actions), slings and holsters, grenade launchers, bayonets, a machine-gun tripod, hearing, shot feedback and a set of small gameplay options. Same warnings as before: back up your world, expect bugs and balance changes.

Game version: Vintage Story 1.22.7. Save compatible: yes (no item codes removed; old saves and settings carry over, and the new server options are added to your `ModConfig/modernarsenal.json` with their defaults, keeping your values). Server and clients must update together: **yes** (`networkVersion` is now `0.500.0-pre.2`: a new holster channel, the bayonet action, new sound packet fields and new synced config).

### Added
- **The 1915+ gun pack** (handbook "Modern Arsenal 21: Hunting and the 1915+ guns"): eight guns from 1918 to 1948 with models, sounds, rusted variants and handbook entries: Marlin 39A (.22 LR lever), Winchester Model 21 (side-by-side 12 gauge), S&W .357 Magnum (swing-out revolver), Winchester Model 70 (.30-06 bolt), Marlin 336 (.30-30 lever), Thompson M1928A1, M1 Garand and the BAR. 23 guns in all.
- Calibers **.22 LR** (rimfire, no recoverable case), **.30-30 Winchester**, **.30-06 Springfield** and **.357 Magnum** with **.38 Special** (its own case); 12 gauge **birdshot** (24 representative pellets and a wound factor: it kills small game but not deer); the .30-30 polymer tip and the .30-06 180 gr soft point; handloading for the new cases. 45 loads in 12 calibers.
- **Real actions** for the pack: the Marlins' lever cycles after every shot and their tubes load round by round (racking after a load from empty); the Winchester 21 breaks open, its ejectors throw out only the fired hulls, then shell by shell and close; the S&W's cylinder swings out, the ejector throws out all six (unfired rounds go back to the inventory), then round by round; the Model 70 tops up through the open bolt. Firing during one of these reloads closes the action with what is loaded. The **M1 Garand** takes a full en-bloc clip only when empty and pings it out after the last shot; hold the reload key to eject a partly fired clip (its rounds go back) and load a full one. First-person clips for all of them (lever, hinge, cylinder and crane, ejector rod, hammer, clip, op rod) and new third-person poses.
- New gun category "hunting"; the scope, red dot and suppressor accept it. Traders: the survival goods trader may sell the Marlin 39A, the Winchester 21 and the hunting rounds, the commodities trader buys spent .30-06 and .357 cases.
- **Slings and holsters** (handbook "Modern Arsenal 14"): a Leather Rifle Sling (one long gun on the back, 4 pouch slots for ammunition and grenades) and a Leather Holster (one pistol on the hip, 2 ammunition slots), worn in bag slots. Draw / stow key **Z**: a long gun goes onto the sling and the pistol comes out, a pistol goes into the holster and the slung gun comes out, anything else in hand is put away and the slung gun is drawn. Draw time 0.4 s (pistol) / 0.8 s (long gun) before the gun can fire; a reload in progress is cancelled; loaded rounds, jams, zero, fire mode, ammo type, attachments and finish stay with the gun. Reloads and the ammo counter use the pouches. Other players see the slung rifle and the holstered pistol with attachments and finish. Server options `EnableHolster`, `HolsterDrawTimeMult`.
- **M79 grenade launcher and M203** (handbook 15): the 15th gun, a break-action 40x46mm single shot with a folding leaf sight (50 to 350 m, PageUp / PageDown), and an under-barrel M203 for the M4A1 (fire-mode key adds GL; R loads it, N picks its round; the rifle's magazine is untouched). **M406 HE** grenades fly a real 76 m/s arc with drag and arm after 14 to 27 m (closer they hit and break); **M576 buckshot** is a 20-pellet short-range load. Craftable, steel tier, not reloadable; rusted M79s can be found in ruins (very rare). Server block `Launchers` (`Enabled`, `DamageMult`, `BlockDamageRadiusMult`, `ArmingMinM`, `ArmingMaxM`); `DisabledGuns` accepts `m79` and `m203`.
- **M192 tripod for the M249** (handbook 16): a steel block that takes the M249 on its pintle and can be manned (a fighting position on a wall one block high, or seated on the ground). 25.3 degrees of traverse each way, 17.4 up and 11.25 down, 35 % of the spread and 30 % of the recoil, reloads from your ammunition, one gunner at a time, sneak or move to let go; breaking it drops the gun once. Server block `Tripod` (`Enabled`, `SpreadMult`, `RecoilMult`, `TraverseDeg`, `ElevationDeg`, `DepressionDeg`).
- **Bayonets** (handbook 17): the 6Kh2 for the AK-47 and the M9 bayonet for the M4A1 in a new Bayonet bench slot. Key **V** thrusts (2.8 blocks of reach, roughly steel-spear damage, 0.9 s cooldown, server-side precise hit test, wears the bayonet, no thrust while reloading). Excludes a muzzle device; makes the rifle slightly slower to aim. Server options `EnableBayonet`, `BayonetDamageMult`, `BayonetCooldownMult`, `BayonetWearMult`. Attachment tooltips list the guns an attachment fits.
- **Reading your shots** (handbook 18): soft impact puffs where bullets land (18 to 700 m, scaled with distance), a quiet thud for the shooter when a bullet hits a body and the gore system plays none, and soft round smoke with wind drift for muzzle, backblast, rocket trail and blasts. Client options `ImpactPuffs`, `SoftSmoke`, `BodyHitSoundVolume`.
- **Hearing and sound** (handbook 19): ear ringing for loud unsuppressed shots in enclosed spaces with adaptation (the first couple of shots, then nothing for about 50 s), a brief muffle of the other game sounds, enclosed spaces carry noise further (`EnclosedNoiseMult`), distant gunshot variants (pop, rolling crack, deep boom) with a speed-of-sound delay and 2.5 times the audible range. Server options `EnclosedNoiseMult`, `DistantGunshots`, `DistantRangeMult`, `SpeedOfSoundDelay`; client options `EarRinging`, `EarRingingVolume`, `MuffleAudio`, `DistantGunshotSounds`.
- **Prey flees from gunfire** (`NoiseScaresAnimals`) and a bullet that passes close to a creature startles it, even from a suppressed gun (`NearMissStartles`).
- **Crouching steadies the aim** (`CrouchSpreadMult`, 0.7): hip and aimed spread and gun sway while sneaking on the ground, half of it while crouch-walking.
- **Boss damage scale** (`BossDamageMult`, default 0.5) for guns, grenades, rockets and 40 mm rounds against the Eidolon, Erel and the rare-storm bosses, and a generated handbook page **Shots to kill** (20) with hits needed per gun at 10, 50 and 100 m.
- **Camera shake slider** `CameraShakeIntensity` (rocket backblast, nearby blasts, flashbang).
- Reliability tooling: a handbook and tooltip crash sweep and a two-player test (`tools/reliability/sweep.ps1`, `tools/mp/run-mp.ps1`), see DEVELOPMENT.md.
- **Server presets and a readable config** (`controlserver`): `/arsenal config` with no argument lists every option by section with its value, default and allowed range (`*` marks a changed one), `/arsenal config <section>` lists one section, and `/arsenal config <key> <value>` reports the value really in force ("clamped from ..." when the server corrected it). `/arsenal preset pvp|hardcore|casual` shows exactly what it would change and `/arsenal preset <name> confirm` applies it: PvP sets `PlayerDamageMult` 0.5 and `PlayerHeadshotMult` 0.7; hardcore `BossDamageMult` 0.35 with jamming and wear on; casual switches jamming off and sets `BossDamageMult` 1. `/arsenal status` lists the disabled features.
- **Settings dialog**: a "Reset this tab to defaults" button, the gore level labelled off / reduced / full, and a hotkey "Modern Arsenal: settings dialog" (unbound; set it under Settings > Controls) that opens and closes it. Sliders apply at once and the file is written when you let go.
- **Visual cues for sound-only events** (client option `VisualSoundCues`, Accessibility tab, off by default): a small click mark beside the ammo counter for 0.6 s when the game answers with only a sound (a jam, an empty click, a broken gun, an unavailable ammo type, an empty M203). A worn gun (under 25 % durability) shows an orange diamond on the ammo panel, so the warning is a shape and not only a colour.
- **Open to clear**: the Winchester 21 and the S&W open, throw out their fired cases (recovered as usual) and close again when you press R with no ammunition of their caliber in your bag; unfired rounds stay in the gun.
- The Gunsmith Bench says what a repair did ("Repaired: +50%, 3 uses left.") and what a restoration gave (durability and kit uses left).

### Changed
- **Tier rule**: the iron tier is now the M1911A1, Remington 870, Winchester Model 21 and Marlin 39A. The AK-47, M9, MP5 and UMP45 need steel parts (and steel parts to restore a rusted one). The M1911 is now called **M1911A1** (item code unchanged).
- Pistols in first person (M1911A1, M9, Desert Eagle): the hip pose sits lower, further back and to the right with less arm on screen, and the two-handed grip is narrower; the aimed sight picture is unchanged.
- The Winchester 21 and the S&W reload per round (0.6 s / 0.5 s); their fired hulls and cases are recovered when the action opens, not at the shot.
- The handbook has 21 guide pages; the Controls and Server settings pages list the new keys and options.
- Gun action packets from one player are limited to 40 per second (shots have their own limit), and a joining player's packets are ignored until the player is fully connected.
- An attachment can be restricted to particular guns with the attribute `compatibleGuns` (6Kh2: AK-47, M9 bayonet and M203: M4A1).
- Every pistol (M1911A1, M9, Desert Eagle, S&W Model 27) puts the firing hand on the same spot at the hip and while sprinting, whatever the gun's size; the aimed sight picture is unchanged.
- The 1915+ guns were re-fitted to real side-view photos (Marlin 39A and 336, Model 70, S&W Model 27, Thompson, Garand, BAR; the Winchester 21 from published dimensions) with richer wood and steel finishes; the Garand and BAR rear apertures are a little larger so the sight picture reads.
- Hands and reloads of the 1915+ guns follow the real manuals of arms: the Marlins' lever and loading (tube port on the 39A, side gate on the 336), the Model 70 bolt and top loading, the Winchester 21 top lever and break-open, the Garand clip thumb-and-op-rod load and partial-clip eject, the BAR's left-hand charging handle and magazine release, the Thompson's actuator knob, and the S&W's cylinder latch, swing-out and ejector rod. Their hands stay on the gun in third person too.
- Restoring a rusted gun takes 2 of the Gun Repair Kit's 4 uses (it needs at least 2 left) instead of the whole kit.
- The important first-time tips now show once in the default minimal HUD too (7 s apart): the first gun (fire, aim, the reload, fire mode, ammo type and holster keys, where ammo comes from), a jam, no ammo (naming the caliber the gun needs), the Gunsmith Bench, a rusted gun and the settings. Only the grenade hint still needs `HudTextFull`. `.arsenal tips off` silences them.
- M79 and M203 buckshot (M576) is always aimed for 25 m; the leaf sight is for the HE round only (the tooltips and the launcher page say so). At the leaf's 300 m the buckshot used to fly more than a metre over a target at 15 m.
- **Glass**: a round that cannot get through a pane now stops at it and leaves it intact. 12 gauge birdshot never breaks a window, M576 buckshot only close to the muzzle; rifles and pistols break panes and fly on as before.
- **Birdshot**: a hit that does under 0.05 HP after every multiplier counts as no hit (no hit marker, hit sound, kill, flinch or wound), simulated pellets stop below 8 J (at about 80 m instead of 115 m; damage inside that range is unchanged), and the birdshot tooltip says it is a small-game load.
- Taking the M203 off resets the rifle to its first fire mode (it silently became full auto); the fire-mode pips show it.
- `GlobalDamageMult` and `BossDamageMult` apply to bayonet thrusts too, like every other Modern Arsenal damage.
- Server config values are checked on load: NaN, infinite and negative values fall back to the default, out-of-range values are clamped, and the log names each corrected key; a `GunOverrides` value that is not a number is dropped. An unknown `TestMenuMode` means `Off`. `RustedGunLootMult` NaN or negative now means the default 1 (it was 0). The M203's reload time never drops below 0.05 s.
- `ViewModelFov` below 30 now means the default field of view (it was raised to 30); 30 to 90 are used as set.
- Winchester Model 21 data matches its model: 30 inch barrels (762 mm, a little faster) and a single trigger. The M249 no longer shows a magazine slot it cannot use. The frag grenade tooltip shows the damage after the server's multipliers.
- Key-conflict warnings also cover the zero keys, the settings key and two Modern Arsenal keys on the same key, with their own messages for the holster key and for the keys that work at any time (F8, settings); the ammo-type key passes through to other mods when it does nothing.

### Fixed
- Game audio is now muffled for a moment after a flashbang (it only played the tinnitus before), and smoke puffs are round instead of square (`SoftSmoke` off restores the old quads).
- Failures in other mods' damage code can no longer escape the grenade, rocket and 40 mm grenade ticks or the in-hand explosion; a failing round is removed instead of throwing every tick. A failing bench handler or steel-target callback is contained.
- Players that are still joining no longer create gun state or touch the animation manager, and the config is sent to them once they are playing.
- Wound marks on corpses could float in the air above the body when another living creature of the same kind was nearby (all creatures of one kind share one pose set in the game); wounds, stump blood and severed parts now follow each creature's own pose.
- Firing the S&W Model 27 no longer makes the right thumb and index finger stick out, and the pistols' thumbs stay along the frame during reload, inspect and sprint.
- Explosions no longer duplicate signs, torches, beds and chests (block-entity blocks dropped once from the break and again from the crater roll).
- A grenade moved out of the hand while cooking (inventory open) is safely re-pinned; it no longer made the next grenade explode in the hand.
- Flashbangs follow the server's PvP setting and the attack privileges and no longer affect players in Creative or Spectator mode (your own flashbang still affects you).
- A modified client could permanently disable any gun with one packet carrying a huge sequence number; guns affected before this fix work again.
- The penetration, ricochet and shotgun-pattern rolls come from a per-gun server value, and the server places every shotgun and M576 pellet itself, so a modified client can no longer pick favourable rolls or stack pellets. Your own prediction is unchanged, also in full-auto bursts and at high ping.
- The holster draw lockout holds only the drawn gun (switching to another gun right after a draw no longer shows ghost shots), and quick double presses of the holster key are no longer silently dropped.
- Spent cases of a break-open or revolver with a changed magazine size are tracked correctly; a refused reload no longer delays the next reload; the fallback ammo type shows at once.
- The red-dot reticle no longer stays on screen after switching away from an aimed gun; when another mod changes the field of view while you aim, your sensitivity (or FOV) is still restored.
- A teammate firing next to you no longer flashes your own gun; their muzzle flash and smoke show.
- Reload, dry-fire and fire-mode sounds, ear ringing, and target and scorch effects work in other dimensions; the ear-ring muffle uses the game's underwater strength and no longer leaves sounds muffled or unmuffled after a dive.
- Gore: the nearest wounds survive a full decal store, no stump fountains on a gibbed body, blood trails respect the wounds-on-players settings, and a never-animated creature no longer borrows another's pose; renderer null guards; the gun rack no longer drops a gun's mesh while its chunk is being drawn; static ammo caches are cleared between sessions.
- No hitch when equipping a gun (the hands setting is saved off the main thread); the third-person aim scan is throttled; shaders and static references are released when you leave a world.
- Handbook and text corrections: "Shots to kill" uses the polar bear's real width (its shotgun numbers were about 4 times too pessimistic); the ballistics page lists the .22 LR and the M576; the mod description says 23 guns and 45 loads; brass-only calibers, the .38 Special cases, the sling recipe (one flax twine) and the hunting rifle descriptions are corrected.

## [0.500.0-pre.1] - 2026-11-21

**First public pre-release, for testers.** Expect bugs and balance changes, and back up your world. Versions below 0.500 were internal development builds and were never published; their entries are kept below for the record.

Game version: Vintage Story 1.22.7. Save compatible: yes (no item codes removed). Server and clients must update together: **yes** (`networkVersion` is `0.500.0-pre.1`).

### Added
- **Simulated ballistics** (`BallisticsMode` "realistic", default; "hitscan" restores instant shots): every bullet and pellet flies with its real muzzle velocity, gravity and G1/G7 drag at true 1:1 scale (validated within about 1 % against published tables), arrives after its real time of flight, and does damage from the energy it still carries (short-range damage unchanged). Muzzle velocity follows each gun's real barrel length.
- **Penetration and ricochets**: rounds pass through wood, glass, leaves and other soft blocks and through bodies by energy (hollow points never over-penetrate); shallow hits on stone and metal ricochet with sparks and a whine.
- **Sight zeroing and wind**: iron sights 100 m (pistols 25 m), red dot 50 m; ACOG and scope adjustable with PageUp / PageDown (Barrett to 1000 m), shown next to the ammo counter while aiming. Gentle world wind drifts bullets at range (`BallisticWind`).
- **Supersonic crack and subsonic whiz** for near misses; subsonic rounds are quiet when suppressed.
- **Real loads** (33, sourced): M855, M193, 77 gr OTM, M995 AP; M80, M118LR, M993; M33, M2 AP, M20 APIT; 00 and #4 buck, Foster slug; 9 mm 124 gr and 147 gr subsonic; .45 ACP 230 gr and +P; brass-cased 7.62x39 and more. Incendiary rounds double as tracers: they glow red, or green in 7.62x39.
- **Real shotgun patterns** (SPAS-12 cylinder, R870 modified choke, #4 wider than 00), separate from the aiming cone; 9 / 27 pellet shells. Aimed shots keep the real, tight pattern; hip fire spreads the pattern wider (x3.5) and points it more steadily, so a hip shot up close reliably lands pellets.
- **Handloading with real charges**: powder by real grain charges (1 blasting powder = 100 gr), lead by bullet weight, jackets and AP cores from metal bits, six primer sizes. Case wear tiers (once-fired, worn, tired) with real case life; split chance rises with wear. A gun remembers the wear of every round it holds, so mixing reloaded and factory rounds recovers the right cases, and a type swap or a smaller magazine at the bench returns each tier as its own stack. Steel-cased military 7.62x39 is Berdan-primed and not reloadable; the brass-cased load is.
- **Handbook "Ballistics and loads"** page: per-load weight, velocity, energy, BC and drop tables.
- **Precise hits** (`PreciseHits`, `HitForgiveness` 0.08): a bullet must strike the creature's posed model, not its oversized hitbox; misses fly on to whatever is behind; headshots are hits on the head part. Works for other mods' creatures. `/arsenal hittest` diagnostic. The server bends a gun-holding player's upper body with the look pitch exactly as everyone sees it, so head hits on players aiming up or down land.
- Test menu: Gun parts and Misc tabs (every part, casings, primers, tools, rusted guns, rack).

### Changed
- **Test menu (F8) on by default** for this pre-release (`TestMenuMode` "Always": anyone with the gamemode privilege, so you in singleplayer and admins on servers). Config files that still hold the old default "Creative" switch to it; "Off" is kept.
- M40A3 bolt cycle: the right hand works the bolt from the right side; the rifle no longer rolls left and no arm crosses the scope. Empty case ejects when the bolt is back.
- Redesigned gun grip part; long barrels and the launch tube lie diagonally in their icons.
- Fresh rifle ammo costs real powder amounts (5.56 6 powder per batch, .50 BMG 12).
- Shotgun pointing cone tightened now that pellets follow a real pattern (hip fire widens the pattern instead, see Added).
- The target dummy faces the player it was spawned for with its target board (it used to show its flank, so bullet holes landed out of sight).
- Recovered cases top up stacks of cases in your bags or hotbar and then fill empty bag slots, never an empty hotbar slot; with no room they land on the ground in one stack.
- The zero keys (PageUp / PageDown) do nothing in hitscan mode, and a key press shows the zero for a moment even at the hip. Ammo tooltips leave out the damage and range multipliers in realistic mode (energy and the real flight decide those).

### Fixed
- Blue, pink and wrong-material faces on 40 item models (gun parts, kit, bench, grenades, attachments, several ammo types, rocket): a signed shift sent UVs outside their texture. A new validator checks every face of every item, block and entity.
- Creatures behind a wall could be hit through it.
- Shots over, under or beside a creature counted as hits, and quadrupeds took headshots on the air above their backs.
- The gore client settings (gore level, blood on the gun, decal limits, gore draw distance, wounds on players, bullet holes) were missing from the optional ConfigLib settings screen.

## [0.4.0] - 2026-11-21

Game version: Vintage Story 1.22.7. Save compatible: yes (codes only added). Server and clients must update together: **yes** (new packets for blast debris, gun events and casing recovery; `networkVersion` is `0.4.0`). **Server owners:** explosions now break soft blocks by default (see Changed).

### Added
- **Handloading**: fired rounds leave spent cases (all calibers except the rocket) that are recovered into your inventory (`CasingRecovery`: inventory, ground or off; `CasingRecoveryChance` 0.8). Craft priming compound (cinnabar, saltpeter, sulfur; a no-cinnabar fallback exists), primers, a reloading press and a bullet mould, then reload cases with primers, blasting powder and lead (about 1 in 10 cases splits). New handbook page "Handloading"; traders buy brass; ruins hold some.
- **Material-based block destruction**: `ExplosionBlockDamage` off / material / all (default material). Soil, sand, gravel, wood, leaves and glass blow out with flying block-coloured chunks and dust; brick only at the core of an RPG blast; stone, ore and metal never. Containers, land claims and reinforced blocks are protected. `ExplosionProtectContainers`, `ExplosionBlockDropChance` (0.3), `ExplosionMaxBlocks` (220).
- Head bursts: a heavy direct head hit (.50 BMG, point-blank slug or .50 AE, some 7.62x51 and close buckshot, explosions) bursts the head into a spray and small bits instead of dropping it whole.
- Client option `HudTextFull` (default off) to bring back the 0.3 on-screen messages.

### Changed
- **Minimal on-screen text**: jams, empty guns, broken guns and fire modes are shown with sounds, a gun twitch, a coloured ammo counter, a warning glyph and fire-mode pips instead of messages. One short first-use hint instead of seven tips. Bench success chat lines removed.
- **Grenades**: only the throwing hand is visible; the left hand comes in to pull the pin when you start the throw.
- **Pistol grip**: two-handed thumbs-forward grip; the support hand now holds the gun at hip and when aiming.
- **RPG-7**: accurate PG-7V round (warhead, motor, fins, booster). Reload shows the full rocket going in from the muzzle; the flying rocket is true size and its smoke trail and flame come from its tail.
- **Test menu**: icons fit their boxes; guns go to the hotbar, ammo and other items to the backpack (also for `/arsenal kit`).
- Fewer heads and limbs come off: handgun and intermediate rifle rounds never remove a head; limb sever chances lowered.

### Fixed
- Wound marks on creatures and the target dummy appeared on only about half of the hits (hits outside the model, unseen sides, undrawn faces, client culling); every hit now leaves a visible mark.
- The rocket's trail lagged 2 to 4 blocks behind it and the flying rocket was drawn off its real position and pointed wrongly except along one axis.
- The release pipeline reverted the 0.3.0 dropped-attachment size fix.

## [0.3.0] - 2026-11-21

Game version: Vintage Story 1.22.7. Save compatible: yes (no item or block codes were removed or renamed; old stacks load). Server and clients must update together: **yes** (new network packets for gore, gun sounds and the third-person poses; `networkVersion` is `0.3.0`).

### Added
- **Graphic gore** (optional per player and per server): blood sprays and decals, bullet holes and scorch marks, persistent wounds that follow creatures, severed heads and limbs from heavy calibers, gibbed bodies from rockets, harvestable gibs, blood trails and blood on your gun. Players are never dismembered. Client option `GoreLevel` (0 off, 1 reduced, 2 full) and more; server `Gore` block (master switch, level cap, wounds, dismemberment, gibbing, caps). Steel plate, ballistic gel and melon targets. See the README.
- **First-person gloved arms** that hold, load, charge, inspect and unjam every gun and throw grenades; sleeves take the colour of the worn clothes. `KeepFpHands` switches back to the vanilla hands.
- **Third-person two-handed poses**: long guns shouldered, two-handed pistol grip, RPG on the shoulder; hold, aim, sprint and reload variants (other players see them).
- **Handbook manual**: eleven short numbered guide pages (getting started, controls and HUD, ammunition and armour, bench and attachments, wear and jams, explosives, gore, rusted guns, finishes and racks, targets, server settings) with live key bindings and item links; extra sections on item pages (ammunition and attachment links, "also found", "sold by", "fired by", where to find rusted items).
- **Translations (machine-drafted, corrections welcome)**: German, French, Spanish (`es-es`, `es-419`), Russian, Brazilian Portuguese, Polish, Simplified Chinese. Coverage checker `tools/lang/lang-coverage.js`, guide `docs/TRANSLATING.md`.
- **Client comfort options**: aiming zoom strength (`AdsZoomStrength`, `ScopeZoomAlways`), muzzle flash intensity, weapon volume.
- **Test menu mode** (`TestMenuMode`: Off, Creative, Always; default Creative, so survival players no longer get a cheat menu on F8).
- **First-time tips, hotkey-clash notice, admin commands** (`/arsenal status`, `/arsenal config`, startup summary line), a Settings button on the Gunsmith Bench and `.arsenal settings`.
- **Admin and runtime tools**: `/arsenal status`, `/arsenal config [key] [value]`, `/arsenal loottest [count] [type]`; `DisabledGuns` now also removes the guns from trader stock and the rusted-gun loot roll at run time.
- Licences: code under GPL-3.0, content under CC BY-SA 4.0; sound licences listed per file.
- Documentation: ModDB description (`MODDB.md`), FAQ and known issues, this changelog, README rewritten as player documentation.

### Changed
- Hotkey names are now grouped under "Modern Arsenal: ..." in Settings > Controls.
- Art passes (batches A, B and C from the art triage) on guns, parts, attachments, ammunition, the gun rack and the gore, target and arm models and textures; proportion fixes and new hand, hold and view-model transforms for every gun.
- Premium pass (workstreams A to D): handbook pages and their translations, onboarding tips, admin commands, test menu gating, rusted loot behaviour, client comfort options, `tools/release.ps1` (one-command release pipeline with 21 checks), unit tests, loudness check and a compatibility matrix.
- Gore particle budget: a rifle hit now spawns at most about 60 particles at gore level Full (fewer, bigger droplets plus mist; headshots, gibs and large calibres keep their bursts).
- `WeaponVolume` now also scales grenade, rocket and flashbang sounds and the gib impacts (the server sends those to each client to play locally).
- Sound credits moved out of `assets/sounds` (the game tried to decode `CREDITS.md` as an Ogg file and stopped loading sounds); licences and credits are shipped at the zip root.
- Rusted loot is added as a block behaviour instead of replacing the loot vessel class, so it coexists with other loot mods.
- The mod no longer claims to be made of placeholders: docs corrected.

### Fixed
- Sound loader: `CREDITS.md` inside `assets/sounds` made the game stop loading sounds (see Changed); the build now fails when a non-Ogg file sits under `sounds/`.
- `tools/datagen/gen.js` lost its tail (lang, guide and transform merge steps) in an earlier edit and silently dropped item data; restored, and `validate-completeness` now fails when a gun item lacks `textures`, `tpHandTransform` or `holdAnimation`.
- The `.maconfig` command printed a VTML parse error ("Found closing tag char >"): bare `>` and `<key> <value>` in lang texts are escaped or reworded.
- Stale documentation (placeholder claims, "15 guns", missing options, traders and loot ignoring `DisabledGuns`).

### Tools
- `tools/texgen/gen-killmarker.py` is now the Node script `gen-killmarker.js` (no Python needed).

## [0.2.0] - 2026-11-18

Game version: Vintage Story 1.22.7. Save compatible: yes. Server and clients must update together: yes.

### Added
- **Ammo types**: AP, hollow point, incendiary and shotgun slugs with vanilla armour-tier interaction; `N` cycles the type; `EnableAmmoTypes`, `IncendiaryIgnites`.
- **Rusted guns**: ruin loot vessels hold rusted guns, old rounds and rusted parts; restore them at the Gunsmith Bench (`RustedGunLoot`, `RustedGunLootMult`).
- **Finishes and the Gun Rack**: eight camos and paints applied at the bench; a wall rack for three long guns or four pistols.
- **Client settings** (`.maconfig`, optional ConfigLib): aiming, view model, hitmarker and kill sounds, HUD placement, flash accessibility. Hit feedback (hitmarkers, kill and headshot sounds).
- **Custom first-person view model** with sway, bob, recoil, keyframed reloads, iron sights, optic overlays, muzzle flash sprite and light, inspect (`I`); an automated screenshot harness for visual tuning.
- Real sound recordings (CC0 and CC BY, credited) replace the synthesized placeholders.
- Storage on the ground, tool racks, shelves and display cases; traders sell ammo, repair kits, lenses and sidearms; a handbook guide page.
- Server options: `ExplosionDamageMult`, `PlayerHeadshotMult`, `DisabledGuns`, `GunOverrides` and more; `/arsenal reloadconfig`.

### Changed
- Balance retune; the ammo HUD is outlined text without the dark box by default (`HudBackground`).
- Review fixes for firearms, explosives, gunsmith and the test menu.

## [0.1.0] - 2026-11-17

Initial version. Game version: Vintage Story 1.22.7.

- 14 firearms in 9 calibers (pistols, SMGs, rifles, shotguns, snipers, an LMG, an RPG-7), server-authoritative hitscan ballistics with falloff, headshots, recoil, spread and aim down sights.
- Fire modes, magazine and shell-by-shell reloads, wear and jams, noise that attracts hostile creatures.
- Attachments (red dot, ACOG, scope, suppressor, extended magazine, foregrip, laser) and the Gunsmith Bench with the Gun Repair Kit.
- Frag grenades, flashbangs and rockets; block damage off by default.
- Server config (`ModConfig/modernarsenal.json`), `/arsenal kit` and the test menu.
