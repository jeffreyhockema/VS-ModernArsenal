# Modern Arsenal

*Steel, powder and patience.*

> **Early pre-release 0.520.0-pre.4, for testers.** Back up your world, expect bugs and balance changes, multiplayer has had little testing, and the translations are machine-drafted.

The ModDB page itself is [docs/moddb-description.html](docs/moddb-description.html). This file is a short summary for GitHub readers; the full player guide is the [README](README.md).

You start with a worn .22 lever rifle and 119 rounds. Everything after that you make yourself: black powder, cast bullets, spent brass reloaded in a copper press and, in time, barrels and receivers forged on your own anvil. Twenty-five firearms from 1915 onward for Vintage Story 1.22.7, up to a .50 BMG rifle, a rocket launcher and a grenade launcher, plus grenades. Every bullet is simulated in flight with its real weight, velocity, drop and drag at 1 block = 1 m.

**Required on the server and on every client** (the same version for everyone). No other mods required.

![First person](docs/moddb/img/01-first-person.jpg)

## From a worn .22 to a .50 BMG

1. **Day one**: every new survival player gets a Marlin 39A (.22 LR) at half durability with 19 rounds loaded and 100 loose. The .22 cannot be reloaded. Ruins hold corroded rounds, cases, primers and, rarely, a rusted gun; a survival goods trader may sell an M1911A1, a Marlin 39A or a Winchester Model 21.
2. **Copper age**: a Crude Reloading Press, a bullet mould, primers and black powder (saltpeter, sulfur, charcoal) reload the cases you recover, five at a time (ten for pistol calibers).
3. **Iron age**: forge the M1911A1, Marlin 39A, Remington 870 and Winchester Model 21; build a Gunsmith Bench; draw new cases from brass with a case die and load full batches in the iron Reloading Press.
4. **Steel age**: the other twenty-one guns, optics, suppressors and the rest.

## What is in it

- **30 guns, 18 calibers**: M1911A1, M9, Desert Eagle, S&W .357 Magnum; MP5, UMP45, Thompson M1928A1, MP40, PPSh-41; Marlin 39A, Marlin 336, Winchester Model 70, M1 Garand, Lee-Enfield SMLE, Mosin-Nagant M91/30, Mauser Kar98k, M4A1, AK-47, SCAR-H; Winchester Model 21, Remington 870, SPAS-12; M40A3, SVD Dragunov, Barrett M82; BAR, Lewis gun, M249; M79; RPG-7. Each works like the real one: lever actions, a break-open side-by-side, a swing-out revolver and the Garand's en-bloc clip that pings out with the last shot, the Lewis gun's pan that turns as it fires. Plus frag grenades, flashbangs and fourteen attachments (including five bayonets, the Thompson's 50-round drum and the M203).
- **Gun era limit**: a world setting (Create World screen) caps the guns by the year they came out: up to 1918, 1945, 1970 or 1990. Later guns and the ammunition, parts and attachments that only serve them cannot be crafted and are not found or sold; guns you already own keep working.
- **Simulated ballistics**: every bullet and buckshot pellet flies with its real velocity, gravity and drag, arrives after its flight time, and does damage from the energy it still carries. Rifle sights zeroed at 100 m, pistols and shotguns at 25 m, red dots at 50 m, ACOG and scopes dialled with PageUp / PageDown, gentle wind. Servers can switch back to instant hitscan shots.
- **Penetration and ricochets**: rounds pass through planks, glass, leaves and bodies by their energy and glance off stone and metal.
- **Precise hits**: bullets must strike the creature's posed model, not its oversized hitbox; headshots are hits on the head. Works for creatures from other mods when their models allow it.
- **65 loads in 14 calibers**: 51 smokeless loads modelled on real cartridges (M855, M193, 77 gr OTM, M80, M118LR, M33, M2 AP, .30-06 M2 ball, .303 Mk VII, 7.92x57 s.S. ball, .30-30, .357 Magnum and .38 Special, .22 LR, 00 and #4 buck, birdshot, Foster slug, subsonic 9mm, .45 ACP +P, brass-cased 7.62x39 and more) and a black-powder load for each caliber. Sources and estimated figures are noted per load in the data. Incendiary rounds double as tracers (red, green in 7.62x39).
- **Handloading**: there is no recipe for a finished cartridge. Recover spent cases and reload them with a crude copper press or the iron press, a mould, six primer sizes, real powder charges (1 blasting powder = 100 grains; black powder is weaker and smoky) and lead by bullet weight; draw new cases from brass with a case die. Cases wear (once-fired, worn, tired, scrap) and melt back down to brass. The rimfire .22 LR and the steel-cased 7.62x39 cannot be reloaded and are made whole in their die.
- **Corroded rounds**: every round found in a ruin is old. It hits a little softer and about 15 % misfire and jam the gun; a knife pulls one down for its lead and its case.
- **Wear, jams and noise**: guns wear and jam, shots are loud, draw hostile creatures and send prey running, suppressors and subsonic rounds keep you quiet.
- **Slings and holsters**: a rifle on your back and a pistol on your hip (bag-slot gear with ammunition pouches), one key (`Z`) to draw and stow, visible to other players.
- **Grenade launchers**: the M79 and an M203 for the M4A1, with a leaf sight (50 to 350 m), HE grenades that arm after 14 to 27 m and a buckshot round.
- **Bayonets** for the AK-47, the M4A1, the Mosin-Nagant, the Lee-Enfield and the Kar98k (`V` to thrust) and an **M192 tripod** for the M249 with the real mount's traverse and elevation limits; the BAR, the Lewis gun and the M249 unfold their **bipods** on a ledge or behind a wall.
- **Reading your shots and hearing**: soft impact puffs and round smoke, ear ringing in caves that you adapt to, distant gunshots that arrive after the speed of sound. Crouching steadies the aim, and a handbook page lists the hits each gun needs to kill.
- **Gunsmith Bench and Gun Rack**: attachments, repairs, rusted ruin finds, eight camo finishes for fifteen of the guns.
- **First-person arms in your own skin and clothes** (or gloved, a setting) and shouldered third-person poses; grenade pin pulled with the left hand.
- **Minimal on-screen text**: jams, empty guns and fire modes show on the ammo counter and through sound; `HudTextFull` brings the messages back.
- **Explosions break soft blocks** (soil, sand, wood, leaves, glass) by default, never stone, ore or metal; containers and claims are safe.
- **Optional gore**: wounds, blood, bullet holes, heads that burst under heavy calibers, rarer limbs, harvestable gibs. Players show wounds and blood but are never dismembered. Per-player and per-server levels.
- **Test menu (F8)** for testers, on by default in this pre-release.

![Gunsmith Bench](docs/moddb/img/08-gunsmith-bench.jpg)

## Pre-release notes

- Back up your world; saves and settings are meant to carry over, but there is no promise before 1.0.
- Multiplayer is server-authoritative but barely tested.
- Translations (German, French, Spanish, Russian, Brazilian Portuguese, Polish, Simplified Chinese) are machine-drafted.
- Works alongside Backrooms: Survival Story through a small event bridge, and with Quivers and Sheaths Fork (ammunition in the pouch and bandolier, guns in the holsters and the sling).
- Known issues are listed in the [FAQ](docs/FAQ.md#known-issues).

## More

[README (player guide)](README.md) | [FAQ and known issues](docs/FAQ.md) | [Changelog](CHANGELOG.md)

Mod by **eXception386**. Sounds are edited CC0 and CC BY recordings credited per file in `CREDITS-SOUNDS.md`. Code: GPL-3.0. Content: CC BY-SA 4.0. Vintage Story assets remain the property of Anego Systems. Real firearm names are trademarks of their owners and are used descriptively only; no manufacturer is affiliated with this mod.
