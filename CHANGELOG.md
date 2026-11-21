# Changelog

All notable changes to Modern Arsenal. Format: [Keep a Changelog](https://keepachangelog.com/); versions follow semver. Every release states the game version, whether saves stay compatible and whether server and clients must update together. Back up your world before updating.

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
