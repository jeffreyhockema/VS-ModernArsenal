# Changelog

All notable changes to Modern Arsenal. Format: [Keep a Changelog](https://keepachangelog.com/); versions follow semver. Every release states the game version, whether saves stay compatible and whether server and clients must update together. Back up your world before updating.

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
