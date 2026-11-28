# Modern Arsenal

*Steel, powder and patience.*

> **Early pre-release 0.510.0-pre.1, for testers.** Back up your world, expect bugs and balance changes, multiplayer has had little testing, and the translations are machine-drafted.

The ModDB page itself is [docs/moddb-description.html](docs/moddb-description.html). This file is a short summary for GitHub readers; the full player guide is the [README](README.md).

Twenty-three firearms, from a .22 lever rifle and the classics of 1918 to 1948 to an anti-materiel rifle, a rocket launcher and a grenade launcher, plus grenades, for Vintage Story 1.22.7, forged from the iron, steel, brass and blasting powder you already know. Every round is a real round: real bullet weights, muzzle velocities, drop and drag at 1 block = 1 m, and spent brass you can reload by hand. A late-game tool you build, feed and maintain.

**Required on the server and on every client** (the same version for everyone). No other mods required.

![M4A1 in first person, gloved arms](docs/moddb/img/01-first-person.jpg)

## What is in it

- **23 guns, 14 calibers**: M1911A1, M9, Desert Eagle, S&W .357 Magnum; MP5, UMP45, Thompson M1928A1; M4A1, AK-47, SCAR-H, M1 Garand; Marlin 39A, Marlin 336, Winchester Model 70; Remington 870, SPAS-12, Winchester Model 21; M40A3, Barrett M82; M249, BAR; RPG-7; M79. The 1915+ guns work like the real ones: lever actions, a break-open side-by-side, a swing-out revolver and the Garand's en-bloc clip that pings out with the last shot. Plus frag grenades, flashbangs and ten attachments (including two bayonets and the M203).
- **Simulated ballistics**: every bullet and buckshot pellet flies with its real velocity, gravity and drag, arrives after its flight time, and does damage from the energy it still carries. Iron sights zeroed at 100 m, red dots at 50 m, ACOG and scopes dialled with PageUp / PageDown, gentle wind. Servers can switch back to instant hitscan shots.
- **Penetration and ricochets**: rounds pass through planks, glass, leaves and bodies by their energy and glance off stone and metal.
- **Precise hits**: bullets must strike the creature's posed model, not its oversized hitbox; headshots are hits on the head. Works for creatures from other mods.
- **45 real, sourced loads in 12 calibers**: M855, M193, 77 gr OTM, M80, M118LR, M33, M2 AP, .30-06 M2 ball, .30-30 soft point and polymer tip, .357 Magnum and .38 Special, .22 LR, 00 and #4 buck, birdshot, Foster slug, subsonic 9mm, .45 ACP +P, brass-cased 7.62x39 and more, with incendiary rounds that double as tracers (red, green in 7.62x39).
- **Handloading**: every round is made by hand. Recover spent cases, reload them with a crude copper press or the iron press, a mould, six primer sizes, real powder charges (1 blasting powder = 100 grains; black powder is weaker and smoky) and lead by bullet weight; draw new cases from brass with a case die. Cases wear (once-fired, worn, tired, scrap) and melt back down to brass; steel-cased 7.62x39 cannot be reloaded.
- **Wear, jams and noise**: guns wear and jam, shots draw hostile creatures and send prey running, suppressors and subsonic rounds keep you quiet.
- **Slings and holsters**: a rifle on your back and a pistol on your hip (bag-slot gear with ammunition pouches), one key (`Z`) to draw and stow, visible to other players.
- **Grenade launchers**: the M79 and an M203 for the M4A1, with a leaf sight (50 to 350 m), HE grenades that arm after 14 to 27 m and a buckshot round.
- **Bayonets** for the AK-47 and the M4A1 (`V` to thrust) and an **M192 tripod** for the M249 with the real mount's traverse and elevation limits.
- **Reading your shots and hearing**: soft impact puffs and round smoke, ear ringing in caves that you adapt to, distant gunshots that arrive after the speed of sound. Crouching steadies the aim, and a handbook page lists the hits each gun needs to kill.
- **Gunsmith Bench and Gun Rack**: attachments, repairs, rusted ruin finds, eight camo finishes for the modern guns (not the 1915+ pack).
- **Gloved first-person arms** and shouldered third-person poses; grenade pin pulled with the left hand.
- **Minimal on-screen text**: jams, empty guns and fire modes show on the ammo counter and through sound; `HudTextFull` brings the messages back.
- **Explosions break soft blocks** (soil, sand, wood, leaves, glass) by default, never stone, ore or metal; containers and claims are safe.
- **Optional gore**: wounds, blood, bullet holes, heads that burst under heavy calibers, rarer limbs, harvestable gibs; creatures only. Per-player and per-server levels.
- **Test menu (F8)** for testers, on by default in this pre-release.

![Gunsmith Bench](docs/moddb/img/08-gunsmith-bench.jpg)

## Getting started

1. Get a gun: buy an M1911A1, a Marlin 39A or a Winchester Model 21 from the survival goods trader, restore a rusted ruin find at a Gunsmith Bench, or forge the parts and craft one.
2. Ammunition: there is no recipe for a finished round. Reload your spent brass five at a time (ten for pistols) in a copper-age crude press with black powder; in the iron age draw new cases from brass in a case die and load full batches in the iron press.
3. Hold the gun, `R` to load, right mouse to aim, left mouse to fire. Press `H` and read the "Modern Arsenal" guide pages.

## Pre-release notes

- Back up your world; saves and settings are meant to carry over, but there is no promise before 1.0.
- Multiplayer is server-authoritative but barely tested.
- Translations (German, French, Spanish, Russian, Brazilian Portuguese, Polish, Simplified Chinese) are machine-drafted.
- Known issues are listed in the [FAQ](docs/FAQ.md#known-issues).

## More

[README (player guide)](README.md) | [FAQ and known issues](docs/FAQ.md) | [Changelog](CHANGELOG.md)

Mod by **eXception386**. Sounds are edited CC0 and CC BY recordings credited per file in `CREDITS-SOUNDS.md`. Code: GPL-3.0. Content: CC BY-SA 4.0. Vintage Story assets remain the property of Anego Systems. Real firearm names are trademarks of their owners and are used descriptively only; no manufacturer is affiliated with this mod.
