# Modern Arsenal

*Steel, powder and patience.*

> **Early pre-release 0.500.0-pre.1, for testers.** Back up your world, expect bugs and balance changes, multiplayer has had little testing, and the translations are machine-drafted.

The ModDB page is generated from [tools/moddb/gen-description.js](tools/moddb/gen-description.js) into [docs/moddb-description.html](docs/moddb-description.html). This file is a short summary for GitHub readers; the full player guide is the [README](README.md).

Fourteen modern firearms, grenades and a rocket launcher for Vintage Story 1.22.7, forged from the iron, steel, brass and blasting powder you already know. Every round is a real round: real bullet weights, muzzle velocities, drop and drag at 1 block = 1 m, and spent brass you can reload by hand. A late-game tool you build, feed and maintain.

**Required on the server and on every client** (the same version for everyone). No other mods required.

![M4A1 in first person, gloved arms](docs/screens/release/01-m4a1-hip.jpg)

## What is in it

- **14 guns, 9 calibers**: M1911, M9, Desert Eagle; MP5, UMP45; M4A1, AK-47, SCAR-H; Remington 870, SPAS-12; M40A3, Barrett M82; M249; RPG-7. Plus frag grenades, flashbangs and seven attachments.
- **Simulated ballistics**: every bullet and buckshot pellet flies with its real velocity, gravity and drag, arrives after its flight time, and does damage from the energy it still carries. Iron sights zeroed at 100 m, red dots at 50 m, ACOG and scopes dialled with PageUp / PageDown, gentle wind. Servers can switch back to instant hitscan shots.
- **Penetration and ricochets**: rounds pass through planks, glass, leaves and bodies by their energy and glance off stone and metal.
- **Precise hits**: bullets must strike the creature's posed model, not its oversized hitbox; headshots are hits on the head. Works for creatures from other mods.
- **33 real, sourced loads**: M855, M193, 77 gr OTM, M80, M118LR, M33, M2 AP, 00 and #4 buck, Foster slug, subsonic 9mm, .45 ACP +P, brass-cased 7.62x39 and more, with incendiary rounds that double as tracers (red, green in 7.62x39).
- **Handloading**: recover spent cases, reload them with a press, a mould, six primer sizes, real powder charges (1 blasting powder = 100 grains) and lead by bullet weight. Cases wear (once-fired, worn, tired, scrap); steel-cased 7.62x39 cannot be reloaded.
- **Wear, jams and noise**: guns wear and jam, shots draw creatures, suppressors and subsonic rounds keep you quiet.
- **Gunsmith Bench and Gun Rack**: attachments, repairs, rusted ruin finds, eight camo finishes.
- **Gloved first-person arms** and shouldered third-person poses; grenade pin pulled with the left hand.
- **Minimal on-screen text**: jams, empty guns and fire modes show on the ammo counter and through sound; `HudTextFull` brings the messages back.
- **Explosions break soft blocks** (soil, sand, wood, leaves, glass) by default, never stone, ore or metal; containers and claims are safe.
- **Optional gore**: wounds, blood, bullet holes, heads that burst under heavy calibers, rarer limbs, harvestable gibs; creatures only. Per-player and per-server levels.
- **Test menu (F8)** for testers, on by default in this pre-release.

![Gunsmith Bench](docs/screens/release/11-gunsmith-bench.jpg)

## Getting started

1. Get a gun: buy an M1911 from the survival goods trader, restore a rusted ruin find at a Gunsmith Bench, or forge the parts and craft one.
2. Ammunition: a casing ingot, a lead ingot and blasting powder per batch; later, reload your own brass.
3. Hold the gun, `R` to load, right mouse to aim, left mouse to fire. Press `H` and read the "Modern Arsenal" guide pages.

## Pre-release notes

- Back up your world; saves and settings are meant to carry over, but there is no promise before 1.0.
- Multiplayer is server-authoritative but barely tested.
- Translations (German, French, Spanish, Russian, Brazilian Portuguese, Polish, Simplified Chinese) are machine-drafted.
- Known issues are listed in the [FAQ](docs/FAQ.md#known-issues).

## More

[README (player guide)](README.md) | [FAQ and known issues](docs/FAQ.md) | [Changelog](CHANGELOG.md)

Mod by **eXception386**. Sounds are edited CC0 and CC BY recordings credited per file in `CREDITS-SOUNDS.md`. Code: GPL-3.0. Content: CC BY-SA 4.0. Vintage Story assets remain the property of Anego Systems. Real firearm names are trademarks of their owners and are used descriptively only; no manufacturer is affiliated with this mod.
