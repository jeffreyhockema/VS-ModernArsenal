# Modern Arsenal

*Steel, powder and patience.*

Fourteen modern firearms, grenades and a gunsmith's workshop for Vintage Story, crafted from the iron, steel, brass and blasting powder you already know. Server-authoritative, so it is safe for multiplayer, with recoil, jams, wear, attachments, camo finishes and optional graphic gore.

**Required on the server and on every client** (the same version for everyone). Vintage Story 1.22.7. No other mods required.

![Gloved first-person arms](docs/screens/arms/m4a1_hip.jpg)

## Features

- **14 guns, 9 calibers**: M1911, M9, Desert Eagle; MP5, UMP45; M4A1, AK-47, SCAR-H; Remington 870, SPAS-12; M40A3, Barrett M82; M249; RPG-7.
- **Real ballistics**: damage falloff, headshots, shotgun pellets, penetration, recoil, spread, aim down sights with scope overlays.
- **Ammo types and armour**: FMJ, armour-piercing, hollow point, incendiary and slugs against vanilla armour tiers.
- **Wear and jams**: guns wear out and jam more as they age; a broken gun is never destroyed.
- **Gunsmith Bench**: attachments (red dot, ACOG, scope, suppressor, extended magazine, foregrip, laser), before/after stats, repairs, restoration of rusted ruin finds and eight camo finishes. Show them off on the wall-mounted **Gun Rack**.
- **Explosives**: frag grenades, flashbangs (cook the fuse) and the RPG.
- **First-person gloved arms** that load, charge and inspect each gun, with sleeves that match your clothes. **Third-person two-handed poses** that other players see.
- **Optional graphic gore**, per player and per server (see below).
- **A full manual in the handbook**, live key bindings, translations (German, French, Spanish, Russian, Brazilian Portuguese, Polish, Simplified Chinese; machine-drafted, corrections welcome).

![Gunsmith Bench](docs/screens/triage/bench_front.jpg)

## Controls

| Action | Default |
|---|---|
| Fire / aim | Left / right mouse button |
| Reload, clear a jam | `R` |
| Fire mode | `B` |
| Ammo type (next reload) | `N` |
| Inspect | `I` |
| Use a block while holding a gun | Sneak + right mouse |
| Put the gun on the floor | Sneak + Ctrl + right mouse |
| Grenade | Hold right mouse to pull the pin, release to throw |

All keys are rebindable (Settings > Controls, search "Modern Arsenal") and only act while you hold a firearm.

## Getting started

1. **Get a gun**: buy an M1911 from the survival goods trader, restore a rusted gun found in a ruin's loot vessel at a Gunsmith Bench, or craft one.
2. **Ammunition**: a casing ingot, a lead ingot and blasting powder per batch.
3. **Load and fire**: hold the gun, `R` to load, right mouse to aim, left mouse to fire. Open the handbook (`H`) and read the "Modern Arsenal" guide pages.

## Crafting and progression

Forge metal parts (barrels, receivers, firing mechanism) from iron or steel ingots, craft stocks, grips and lenses, then lay the parts out like the gun in the crafting grid. Iron tier: M1911, M9, MP5, UMP45, Remington 870, AK-47. Steel tier: everything else. Special ammunition costs an extra ingredient; attachments and finishes are applied at the bench.

![Gun racks](docs/screens/triage/rack_overview.jpg)

## Gore (optional)

Bullet holes, blood, persistent wounds, severed heads and limbs from heavy calibers and harvestable gibs, for creatures only: players are never dismembered. Every player picks `GoreLevel` 0 (off), 1 or 2 in the client settings; servers can cap or disable the whole system. Gore-free play is a first-class option.

![A wounded bear and wolf](docs/screens/gore/w3_wounds_bear_wolf.png)

## Configuration

Server: `ModConfig/modernarsenal.json` (damage, headshots, jamming, noise, explosions, ammo types, disabled guns, per-gun overrides, ruin loot, gore, test menu). `/arsenal reloadconfig`, `/arsenal config` and `/arsenal status` for admins. Client: `.maconfig` in chat or the ConfigLib screen (aiming, zoom strength, view model, flash intensity, volume, HUD, gore). The README has the full tables.

## Compatibility

No required dependencies; ConfigLib is optional. Guns respect the server's PvP rules and land claims. Patches are additive, but a mod that replaces the player shape removes the third-person poses. Armour and damage overhauls (Combat Overhaul and similar) are not tested in depth: tell us what you find. Back up your world before updating; removing the mod deletes its items and turns its blocks into unknown blocks.

## FAQ

See [docs/FAQ.md](docs/FAQ.md): how to craft ammo, key clashes, the FOV while aiming, PvP settings, disabling guns, the test menu and reporting bugs.

## Known issues

- Procedural, stylised models and textures.
- Game audio is not muffled by flashbangs.
- `DisabledGuns` filters traders and rusted loot at run time; vessels destroyed by an explosion are not filtered.
- Shader and renderer replacement mods may affect the view model and decals.
- Translations are drafts.

## Changelog

See [CHANGELOG.md](CHANGELOG.md).

## Credits and licence

Mod by **eXception386**. Sounds are edited CC0 and CC BY recordings credited per file in `CREDITS-SOUNDS.md`. Code: GPL-3.0. Content: CC BY-SA 4.0. Vintage Story assets remain the property of Anego Systems. Real firearm names are trademarks of their owners and are used descriptively only; no manufacturer is affiliated with this mod.

---

### Upload checklist for the ModDB page (maintainer only)

Interim screenshots from `docs/screens/` are referenced above; replace them with release captures (survival world, real ammo counts) when available. Exactly one gore image is used on purpose.

| Slot | File |
|---|---|
| Header / first image | `docs/screens/arms/m4a1_hip.jpg` |
| Bench | `docs/screens/triage/bench_front.jpg` |
| Racks | `docs/screens/triage/rack_overview.jpg` |
| Third-person poses | `docs/screens/tppose/front-all.jpg` |
| Night muzzle light | `docs/screens/13-night-fire-muzzle-light.png` |
| Hotbar icons | `docs/screens/19-hotbar-icons.png` |
| Gore (the only one) | `docs/screens/gore/w3_wounds_bear_wolf.png` |
