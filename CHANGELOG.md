# Changelog

All notable changes to Modern Arsenal. Format: [Keep a Changelog](https://keepachangelog.com/); versions follow semver. Every release states the game version, whether saves stay compatible and whether server and clients must update together. Back up your world before updating.

## [Unreleased] (0.3.0, in development)

Game version: Vintage Story 1.22.7. Save compatible: yes (no item or block codes were removed or renamed; old stacks load). Server and clients must update together: **yes** (new network packets for gore and the third-person poses; `networkVersion` must be set to `0.3.0` at release).

### Added
- **Graphic gore** (optional per player and per server): blood sprays and decals, bullet holes and scorch marks, persistent wounds that follow creatures, severed heads and limbs from heavy calibers, gibbed bodies from rockets, harvestable gibs, blood trails and blood on your gun. Players are never dismembered. Client option `GoreLevel` (0 off, 1 reduced, 2 full) and more; server `Gore` block (master switch, level cap, wounds, dismemberment, gibbing, caps). Steel plate, ballistic gel and melon targets. See the README.
- **First-person gloved arms** that hold, load, charge, inspect and unjam every gun and throw grenades; sleeves take the colour of the worn clothes. `KeepFpHands` switches back to the vanilla hands.
- **Third-person two-handed poses**: long guns shouldered, two-handed pistol grip, RPG on the shoulder; hold, aim, sprint and reload variants (other players see them).
- **Handbook manual**: eleven short numbered guide pages (getting started, controls and HUD, ammunition and armour, bench and attachments, wear and jams, explosives, gore, rusted guns, finishes and racks, targets, server settings) with live key bindings and item links; extra sections on item pages (ammunition and attachment links, "also found", "sold by", "fired by", where to find rusted items).
- **Translations (machine-drafted, corrections welcome)**: German, French, Spanish (`es-es`, `es-419`), Russian, Brazilian Portuguese, Polish, Simplified Chinese. Coverage checker `tools/lang/lang-coverage.js`, guide `docs/TRANSLATING.md`.
- **Client comfort options**: aiming zoom strength (`AdsZoomStrength`, `ScopeZoomAlways`), muzzle flash intensity, weapon volume.
- **Test menu mode** (`TestMenuMode`: Off, Creative, Always; default Creative, so survival players no longer get a cheat menu on F8).
- **First-time tips, hotkey-clash notice, admin commands** (`/arsenal status`, `/arsenal config`, startup summary line), a Settings button on the Gunsmith Bench and `.arsenal settings`.
- Licences: code under GPL-3.0, content under CC BY-SA 4.0; sound licences listed per file.
- Documentation: ModDB description (`MODDB.md`), FAQ and known issues, this changelog, README rewritten as player documentation.

### Changed
- Hotkey names are now grouped under "Modern Arsenal: ..." in Settings > Controls.
- Art pass on guns, parts, attachments and the gun rack (in progress).
- Sound credits moved out of `assets/sounds` (the game tried to decode `CREDITS.md` as an Ogg file and stopped loading sounds); licences and credits are shipped at the zip root.
- Rusted loot is added as a block behaviour instead of replacing the loot vessel class, so it coexists with other loot mods (in progress).
- The mod no longer claims to be made of placeholders: docs corrected.

### Fixed
- Stale documentation (placeholder claims, "15 guns", missing options).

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
