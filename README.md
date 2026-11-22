# Modern Arsenal

*Steel, powder and patience.* Modern firearms for Vintage Story 1.22: 14 guns from pistols to an anti-materiel rifle and a rocket launcher, grenades, weapon attachments, a gunsmith bench and optional graphic gore, all crafted from the metals, wood and powder you already know. Everything that matters (damage, ammo, jams, reloads) is resolved on the server, so it is safe for multiplayer.

**The mod must be installed on the server and on every client.** It has no required dependencies besides the game itself.

Pages: [ModDB description](MODDB.md) | [FAQ and known issues](docs/FAQ.md) | [Changelog](CHANGELOG.md) | [Translating](docs/TRANSLATING.md) | [Developer notes](docs/DEVELOPMENT.md)

## Features

- **14 firearms in 9 calibers**: pistols (M1911, M9, Desert Eagle), SMGs (MP5, UMP45), rifles (M4A1, AK-47, SCAR-H), shotguns (Remington 870, SPAS-12), snipers (M40A3, Barrett M82), a light machine gun (M249) and a rocket launcher (RPG-7).
- **Real ballistics**: every bullet and buckshot pellet is simulated with its real muzzle velocity (from the gun's barrel length), gravity and G1/G7 drag, so it drops, slows and takes time to arrive: lead your targets at range, zero your ACOG or scope (PageUp / PageDown). Damage follows the energy the bullet still carries. Rifles punch through plank walls and glass, a .50 BMG through several wooden blocks, nothing through stone; shallow hits on stone and metal ricochet with sparks and a whine. Supersonic near misses crack past your ear. Headshots, recoil, hip-fire bloom, ADS zoom and scope overlays. Bullets pass through grass and water and can break glass. Servers can switch back to instant hitscan shots (`BallisticsMode`).
- **Fire modes and reloading**: auto, burst and semi per gun; magazine reloads (tactical reloads keep the rounds) and shell-by-shell shotgun reloads; pump and bolt actions.
- **Ammo types and armour**: FMJ, armour-piercing, hollow point, incendiary and shotgun slugs that interact with vanilla armour tiers.
- **Wear and jams**: guns lose durability with every shot and jam more as they wear (the AK-47 is the worst offender). A broken gun is never destroyed: repair it at the bench.
- **Noise**: shots attract hostile creatures; suppressors cut the noise.
- **Attachments**: red dot, ACOG sight, long-range scope, suppressor, extended magazine, foregrip, laser. Fitted and removed at the **Gunsmith Bench**, which also shows before/after stats and repairs guns with a **Gun Repair Kit**.
- **Rusted guns**: ruin loot vessels now and then hold a rusted gun, old rounds and rusted parts; restore them at the bench.
- **Finishes and gun racks**: eight camos and paints (Woodland, Desert Tan, Arctic, Urban Digital, Forest Moss, Temporal Rust, Cerakote Black, Gilded) applied at the bench; they show in your hands, the inventory and on the **Gun Rack**, a wall rack for three long guns or four pistols.
- **Explosives**: frag grenades, flashbangs (hold right mouse to pull the pin and cook the fuse, release to throw) and the RPG rocket with a direct hit plus a blast. Block damage is off by default.
- **Graphic gore (optional, per player and per server)**: blood sprays, decals and bullet holes, persistent wounds on creatures, severed heads and limbs from big calibers, bodies blown apart by rockets, and harvestable gibs. Players are never dismembered. Steel plates, ballistic gel and melons make good targets.
- **First-person view model** with gloved arms that load, charge and inspect the gun, plus sway, bob and recoil. The sleeves take the colour of what you wear.
- **Third-person two-handed poses**: other players see long guns shouldered and pistols held in a two-handed grip, with hold, aim, sprint and reload variants.
- **Fits the world**: guns, ammo, parts, grenades and attachments can be stored on the ground, on tool racks, shelves and display cases; traders sell ammo, repair kits, lenses and a few sidearms.
- **A manual in the handbook**: eleven guide pages with live key bindings and links, plus ammunition, attachment and source sections on the item pages.
- **Translations (machine-drafted, corrections welcome)**: German, French, Spanish, Russian, Brazilian Portuguese, Polish and Simplified Chinese.

## Installation

Put `modernarsenal_<version>.zip` into the `Mods` folder of the game (singleplayer) **and** of the server; every player on a server needs the same version. Requires Vintage Story 1.22.7. The optional **ConfigLib** mod adds the client settings to its settings screen. See [Updating](#updating) and [Removing the mod](#removing-the-mod).

## Getting started

Three ways to your first gun:

1. **Buy one**: the survival goods trader sells an M1911 and 9mm, .45 and 12 gauge ammunition, the treasure hunter an M9 and flashbangs, the commodities trader Gun Repair Kits and lenses.
2. **Dig one up**: ruin loot vessels hold rusted guns, old rounds and rusted parts. Restore them at a Gunsmith Bench (see the "Rusted guns" handbook page).
3. **Build one**: forge the metal parts on an anvil from iron or steel ingots, craft stocks, grips and lenses, and lay the parts out in the crafting grid like the gun (the recipe is in the handbook entry of each gun). Craft ammunition from a casing ingot, a lead ingot and blasting powder.

Then hold the gun, press **R** to load it, aim with the right mouse button and fire with the left one. The in-game handbook (H) has the whole manual: look for the "Modern Arsenal" guide pages.

To try everything quickly on a test world: `/arsenal kit` (needs the `gamemode` privilege) or the test menu on **F8** (see `TestMenuMode` below).

## Controls

| Action | Input |
|---|---|
| Fire | Left mouse button (hold for auto) |
| Aim down sights | Right mouse button (hold, or toggle in the settings) |
| Reload (clears a jam when jammed) | `R` |
| Cycle fire mode | `B` |
| Cycle ammo type (next reload) | `N` |
| Inspect the weapon | `I` |
| Zero an ACOG or scope up / down (shown next to the ammo counter while aiming) | `PageUp` / `PageDown` |
| Test menu (creative mode only by default) | `F8` |
| Use a block or entity while holding a gun | Sneak + right mouse button |
| Lean a gun against a wall / put it on the floor | Sneak + Ctrl + right mouse button |
| Grenade: pull pin / throw | Hold right mouse button / release |

All seven keys are rebindable under Settings > Controls; search for "Modern Arsenal" to find them together. The gun keys only act while a firearm is held and pass through to other mods otherwise. While a gun is held, the left mouse button never breaks blocks or melees.

## Client settings

Per-player, cosmetic and ergonomic options live in `ModConfig/modernarsenal-client.json` (created on first start, never synced; camera recoil is deliberately not an option because it is server-controlled). Edit them in game with the chat command **`.maconfig`** (opens a settings dialog), `.maconfig list`, `.maconfig reload` and `.maconfig set KEY VALUE`. Changes to the file on disk are picked up within a second. If the optional **ConfigLib** mod is installed, the same settings also appear on its settings screen.

| Option | Meaning |
|---|---|
| `AdsToggle` | Press the right mouse button once to aim instead of holding it |
| `AdsZoomStrength`, `ScopeZoomAlways` | Strength of the aiming FOV zoom (0 = no zoom, 1 = full); whether real scopes keep their full zoom anyway |
| `AdsSensitivityMult`, `AdsSensitivityExponent` | Mouse sensitivity while aiming (multiplier; how strongly zoom slows the mouse, 0 to 1.5) |
| `ViewModelBob`, `ViewModelSway` | Walk bob and mouse sway/breathing of the first-person gun, 0 to 1 |
| `ViewModelFov` | Field of view used to draw the first-person gun (30 to 90, 0 = default) |
| `KeepFpHands` | Keep the vanilla hands / off-hand items visible while a gun is held (switches the gloved arms off) |
| `MuzzleFlashIntensity` | Muzzle flash sprite and light strength, 0 to 1 (0 = off, for photosensitivity) |
| `WeaponVolume` | Volume of all Modern Arsenal gun sounds, 0 to 1 |
| `HitmarkerEnabled`, `HitmarkerVolume`, `HitmarkerScale` | Hitmarker (white X = hit, orange = headshot, large red X = kill) |
| `KillSoundEnabled/Volume`, `HeadshotSoundEnabled/Volume` | Kill confirm and headshot ding sounds |
| `HudCorner` (0 bottom right, 1 bottom left, 2 top right, 3 top left), `HudOffsetX/Y`, `HudScale`, `HudBackground` | Ammo display placement, size and optional dark box |
| `FlashMaxOpacity`, `ReducedFlash` | Flashbang accessibility |
| `GoreLevel` | 0 = off (no blood, wounds or severed parts), 1 = reduced, 2 = full. Never exceeds what the server allows |
| `BloodOnGun`, `BulletHoles`, `ShowWoundsOnPlayers` | Blood flecks on your gun and scope after a point-blank kill; bullet holes and scorch marks on blocks (also at gore level 0); wounds on other players |
| `MaxDecalsClient`, `DecalLifetimeClient`, `GoreLodDistance` | Your own cap of decals, how long they stay (seconds) and the distance beyond which gore effects are skipped |
| `DevTools` | Developer commands (also `MA_DEV=1`); players never need it |

Tips: first-time hints appear once as a small discovery toast (first held gun, first jam and so on) with your real key names; `.arsenal tips status|reset|on|off` controls them (status shows which were seen, reset shows them all again, off silences them) and `.arsenal settings` opens the settings dialog. `.maconfig list` always shows the full, current list. The ammo display shows what to do: `RELOAD [R]`, `! JAMMED [R] to clear` (with your actual bound key), `! NO 9mm AMMO ([N]: ammo type)`, `! BROKEN: repair at a gunsmith bench`, a reload progress bar, and a hint when you try to fire while sprinting. The interaction help under the crosshair lists the bound keys.

## Crafting at a glance

1. **Metal parts** (smithing, iron or steel ingots): short, long and heavy barrels (heavy: steel only), small and large receivers, firing mechanism, launch tube (steel only).
2. **Wood parts** (grid): stock (2 planks + saw), grip (2 planks + leather + flax twine), lens (2 clear quartz + glass).
3. **Guns** (grid, parts laid out like the gun). Iron tier (iron parts; steel parts also work): M1911, M9, MP5, UMP45, Remington 870, AK-47. Steel tier: Desert Eagle, SPAS-12, M4A1, SCAR-H, M40A3, Barrett M82, M249, RPG-7.
4. **Ammunition**: casing ingot + lead ingot + blasting powder. Copper or brass casings for 9mm, .45, .50 AE, 7.62x39 and 12 gauge; brass only for 5.56, 7.62x51 and .50 BMG. The RPG rocket needs iron, steel and 4 blasting powder.
   **Special ammo** (see below) adds one ingredient and yields fewer rounds: AP needs a steel ingot (and brass casings), HP an extra lead ingot, incendiary sulfur, the 12 gauge slug an extra lead ingot.
5. **Attachments, grenades, Gunsmith Bench and Gun Repair Kit** from planks, iron, steel and copper ingots, lenses, glass, flax twine and fat.
6. **Handloading** (reloading spent cases, see below).

### The guns

| Gun | Type | Caliber | Tier | Damage | RPM | Mag | Falloff / range | Headshot | Noise |
|---|---|---|---|---|---|---|---|---|---|
| M1911 | Pistol | .45 ACP | iron | 6 | 400 | 7 | 20 / 50 | x1.6 | 32 |
| M9 Beretta | Pistol | 9mm | iron | 5 | 450 | 15 | 20 / 50 | x1.6 | 32 |
| Desert Eagle | Pistol | .50 AE | steel | 14 | 170 | 7 | 30 / 70 | x1.7 | 44 |
| MP5 | SMG | 9mm | iron | 4.5 | 800 | 30 | 25 / 55 | x1.5 | 40 |
| UMP45 | SMG | .45 ACP | iron | 5.8 | 600 | 25 | 25 / 55 | x1.5 | 40 |
| M4A1 | Rifle | 5.56x45 | steel | 6.5 | 800 | 30 | 50 / 110 | x1.6 | 40 |
| AK-47 | Rifle | 7.62x39 | iron | 8.5 | 600 | 30 | 45 / 100 | x1.6 | 40 |
| SCAR-H | Battle rifle | 7.62x51 | steel | 9.5 | 550 | 20 | 60 / 130 | x1.6 | 40 |
| Remington 870 | Shotgun | 12 gauge | iron | 3.5 x 8 pellets | 70 | 6 | 8 / 25 | x1.3 | 48 |
| SPAS-12 | Shotgun | 12 gauge | steel | 3.2 x 8 pellets | 140 | 8 | 8 / 25 | x1.3 | 52 |
| M40A3 | Sniper | 7.62x51 | steel | 28 | 40 | 5 | 150 / 220 | x2.5 | 60 |
| Barrett M82 | Sniper | .50 BMG | steel | 45 | 60 | 5 | 200 / 280 | x2 | 90 |
| M249 SAW | LMG | 5.56x45 | steel | 6 | 700 | 100 | 55 / 120 | x1.4 | 64 |
| RPG-7 | Launcher | PG-7V rocket | steel | 40 + 30 blast | 30 | 1 | - | - | 64 |

Damage is in hit points (a player has 15, a drifter 12). Falloff / range is in blocks: damage starts to fall off at the first number and nothing is hit beyond the second. Snipers have integral scopes. The AK-47 (reliability 0.5) jams the most; the Barrett, SPAS-12 and Desert Eagle are a little unreliable too.

## Ammo types and armour

Each caliber has the standard round (**FMJ**; buckshot for the 12 gauge) and, where it makes sense, special rounds: **AP** (armour-piercing), **HP** (hollow point), **INC** (incendiary; "dragon's breath" for the 12 gauge) and the 12 gauge **SLUG**. Special rounds cost an extra ingredient and yield fewer rounds, so they are for the fights that need them.

- **AP**: higher armour tier, 0.85x damage to flesh, 1.15x extra against armoured targets. Steel ingot + brass.
- **HP**: 1.25x damage to flesh, a lower tier and 0.75x against armoured targets, never passes through a second target.
- **INC**: 1.1x damage and sets the target on fire. Sulfur.
- **SLUG**: a single projectile, high damage, 2.2x range, tight spread.

Vanilla armour reduces a hit by comparing the **tier of the round** with the armour's protection tier (0 to 4 in vanilla): every tier above its own makes the armour protect less and wear faster. The tier of each round:

| Caliber (guns) | Standard (FMJ) tier | AP | HP | Incendiary | Other |
|---|---|---|---|---|---|
| 9mm (M9, MP5) | 2 | 3 | 1 | - | |
| .45 ACP (M1911, UMP45) | 2 | - | 1 | - | |
| .50 AE (Desert Eagle) | 3 | 4 | 2 | - | |
| 5.56 (M4A1, M249) | 3 | 4 | 2 | 3 | |
| 7.62x39 (AK-47) | 3 | 4 | 2 | 3 | |
| 7.62x51 (SCAR-H, M40A3) | 4 | 6 | 3 | 4 | |
| .50 BMG (Barrett) | 5 | 6 | - | 5 | |
| 12 gauge (R870, SPAS-12) | 1 (buckshot) | - | - | 1 (dragon's breath) | Slug: tier 3 |
| Rocket (RPG-7) | - | - | - | - | single HEAT type |

The gun remembers the selected type. **N** selects the next type you carry for that caliber and takes effect on the next reload (the rounds in the gun keep their type; reloading with another type returns them to your inventory, which is also a full reload time). If the selected type runs out, an empty gun falls back to the next type you carry (with a short message). The ammo panel shows the loaded type (`FMJ`, `AP`, `HP`, `INC`, `SLUG`, `BUCK`) and `FMJ > AP` when another type is queued; tooltips list what a type changes. Older stacks of `ammo-<caliber>` are the standard round and stay valid.

## Handloading (reloading spent cases)

Every shot (except the RPG-7) leaves a spent case. The server recovers it with an 80% chance and puts it in your bags (then the hotbar; dropped at your feet when both are full). Special rounds give the case of their caliber's standard round. Ruin loot vessels sometimes hold old brass, and traders buy spent 9mm, 5.56 and 12 gauge cases for a little.

- **Reloading Press** (3 iron or steel ingots + a firing mechanism + 3 planks) and **Bullet Mould** (2 copper, brass or iron ingots + 2 sticks): tools, worn by one point per reload.
- **Priming Compound**: cinnabar ore + saltpeter + sulfur powder = 4 (without cinnabar: 2 saltpeter + 2 sulfur powder + charcoal = 2).
- **Primers**: a copper or brass metal bit (chisel + ingot = 20 bits) + priming compound = 16. One per round.
- **Reloads** (grid, press and mould as tools), 90% of the cases come back as rounds:

| Round | Cases | Primers | Blasting powder | Lead ingots | Other | Rounds |
|---|---|---|---|---|---|---|
| 9mm | 30 | 27 | 1 | 1 | | 27 |
| .45 ACP | 20 | 18 | 1 | 1 | | 18 |
| .50 AE | 20 | 18 | 3 | 2 | | 18 |
| 5.56 / 7.62x39 | 20 | 18 | 2 | 1 | | 18 |
| 7.62x51 | 20 | 18 | 4 | 1 | | 18 |
| .50 BMG | 10 | 9 | 5 | 2 | | 9 |
| 12 gauge buckshot | 10 hulls | 9 | 2 | 1 | 1 flax fibers | 9 |
| 12 gauge slug | 10 hulls | 9 | 2 | 2 | 1 flax fibers | 9 |

Powder and lead per round are about what a fresh batch costs: reloading saves the brass, not the powder. AP, hollow point and incendiary rounds are not reloadable.

## Storage and trading

- Guns hang on **tool racks** (sneak + right click on the rack) and lean against walls or lie on the floor with Sneak + Ctrl + right click. Pistols also fit shelves and display cases. Ammo, parts, grenades and attachments can be put on the ground (sneak + right click), on shelves and in display cases.
- Vanilla traders stock the basics: the survival goods trader sells 9mm, .45 and 12 gauge ammo and an M1911, the commodities trader sells Gun Repair Kits, lenses and 9mm ammo, and the treasure hunter sells flashbangs and an M9. Several buy ammunition back. Rifles, snipers and launchers are craft-only.


## Gore

Damage looks like damage: bullets leave holes in blocks and bodies, creatures bleed (and leave blood trails when wounded), wounds stay on corpses, big calibers (.50 AE, 7.62x51, .50 BMG, slugs and buckshot at close range) can sever heads and limbs from creatures, and rockets and grenades can gib a body. Severed pieces and chunks can be harvested with right click for what the animal would have given. **Players are never dismembered.**

It is optional at two levels: each player chooses `GoreLevel` (0 off, 1 reduced, 2 full) in the client settings, and the server can switch the whole system off or cap the level every client may use. The client can only ever show less than the server allows. Players who want bullet holes but no blood can set `GoreLevel` to 0 and leave `BulletHoles` on.

## Configuration (server)

The server creates `ModConfig/modernarsenal.json` on first start (Windows: `%APPDATA%\VintagestoryData\ModConfig\`, Linux: `~/.config/VintagestoryData/ModConfig/`) and syncs it to clients on join. Missing options are added to existing files automatically when the server starts, keeping your values. Admins with the `controlserver` privilege can apply edits without a restart with **`/arsenal reloadconfig`**. Other admin commands: **`/arsenal status`** (any player: version, enabled and disabled guns, key settings), **`/arsenal config [key] [value]`** (`controlserver`: without arguments lists the options, with a key shows it, with a value changes it, saves the file and re-syncs clients; nested options use a dot, e.g. `Gore.MaxGibs 10`, lists are comma separated, e.g. `DisabledGuns barrett,rpg7`), **`/arsenal loottest [count] [type]`** (`controlserver`: breaks real loot vessels above you and reports the rusted loot they dropped, to check `RustedGunLoot`, `RustedGunLootMult` and `DisabledGuns`) and **`/arsenal kit`** / **`/arsenal menu`** (`gamemode`: test kit and test menu). The server log prints a one-line summary of the effective settings at start.

| Option | Default | Meaning |
|---|---|---|
| `GlobalDamageMult` | 1.0 | Multiplier on all gun damage, including grenade and rocket damage |
| `PlayerDamageMult` | 1.0 | Extra multiplier when the target is a player (needs PvP on the server) |
| `EnableHeadshots` / `HeadshotMult` | true / 1.0 | Headshot bonus on/off and a global scale |
| `PlayerHeadshotMult` | 1.0 | Extra scale on the headshot bonus against players (never drops a headshot below a body shot) |
| `PreciseHits` | true | Bullets must strike the creature's animated model, not just its hitbox (a box that is often much bigger than the body: shots over a bear's back or past a boar's legs now fly on). Headshots count on the model's head. `false` = the hitbox rules of 0.4 |
| `HitForgiveness` | 0.08 | With `PreciseHits`: how far (blocks, 0 to 0.5) a round may pass beside the model and still hit (covers small differences between the server's and your client's animation) |
| `EnableJamming` | true | Jams on/off |
| `EnableDurability` / `DurabilityMult` | true / 1.0 | Wear on/off; higher mult = more shots before wear-out |
| `NoiseAttractsMobs` / `NoiseRadiusMult` | true / 1.0 | Gunshots alert creatures / scale of the radius |
| `RecoilMult`, `SpreadMult`, `ReloadTimeMult` | 1.0 | Global handling multipliers |
| `ExplosionBlockDamage` | "material" | `off`: explosions never break blocks. `material`: soft blocks (soil, gravel, sand, snow, wood, leaves, glass...) break by distance and power, brick only at the core of an RPG blast, stone/ore/metal never; chunks and dust fly. `all`: vanilla rock blast. Never inside land claims the shooter cannot build in, never reinforced blocks. Old 0.3 files: `ExplosionsDestroyBlocks` true becomes `all`, false becomes the new default `material` (set `off` to keep blocks intact) |
| `ExplosionProtectContainers` | true | Material mode never destroys chests and other containers |
| `ExplosionBlockDropChance` | 0.3 | Chance a destroyed block drops its normal drops (merged into a few stacks) |
| `ExplosionMaxBlocks` | 220 | Hard cap on blocks one explosion may destroy |
| `ExplosionDamageMult` | 1.0 | Scale of explosion damage (stacks with `GlobalDamageMult`) |
| `BulletsBreakGlass` | true | Bullets shatter glass (not inside foreign land claims) |
| `BallisticsMode` | "realistic" | `realistic`: simulated bullets (real muzzle velocity, drop, drag, time of flight, energy-based damage, penetration, ricochets). `hitscan`: the pre-0.5 instant shots with linear damage falloff |
| `BallisticWind` | true | Realistic mode: the world wind drifts bullets (noticeable only at long range) |
| `FlashbangAffectsMobs` | true | Flashbangs stun nearby mobs |
| `EnableAmmoTypes` | true | Special ammo (AP, HP, incendiary, slugs). When false only the standard rounds exist: the special recipes are disabled, special rounds in inventories are inert and the cycle key does nothing |
| `IncendiaryIgnites` | true | Incendiary rounds set the target on fire (their damage bonus stays either way) |
| `CasingRecovery` | "inventory" | Spent cases (handloading): `inventory` = into the shooter's bags, then the hotbar, else dropped at the feet; `ground` = dropped next to the shooter (merged into nearby stacks); `off` = no cases |
| `CasingRecoveryChance` | 0.8 | Chance per shot (0 to 1) that the case is recovered |
| `DisabledGuns` | [] | Gun ids that cannot be fired, e.g. `["barrett", "rpg7"]`. Their grid recipes are disabled on the server too, and at run time they are taken out of trader stock (a trader loaded later shows them again once the gun is re-enabled) and out of the rusted-gun loot roll (the roll is made among the other guns). Applies with `/arsenal reloadconfig` or `/arsenal config`; blocks destroyed by an explosion are not covered (see the [FAQ](docs/FAQ.md)) |
| `RustedGunLoot` | true | Rusted guns, a few old rounds and rusted parts turn up in vanilla ruin loot vessels |
| `RustedGunLootMult` | 1.0 | Scales how often that loot appears (0 = never, 2 = twice as often) |
| `TestMenuMode` | "Creative" | Who may use the test / cheat menu (F8, `/arsenal menu`): `"Off"` nobody, `"Creative"` only players currently in creative mode, `"Always"` everyone with the `gamemode` privilege. Old files with `EnableTestMenu` true/false still load (true = Creative, false = Off) |
| `GunOverrides` | {} | Per-gun stats, e.g. `"m4a1": { "damage": 7, "rpm": 750 }`. Keys: `damage`, `rpm`, `hipSpread`, `adsSpread`, `recoilPitch`, `recoilYaw`, `range`, `falloffStart`, `adsZoom`, `adsTime`, `noiseRadius`, `magSize`, `reloadTime`, `headshotMult`, `minDamageMult`. A `damage` override is the gun's base damage and is still scaled by `GlobalDamageMult` |
| `Gore` | (block) | The gore options below |

The `Gore` block (all optional; a client can only show less than these allow):

| Option | Default | Meaning |
|---|---|---|
| `GoreEnabled` | true | Master switch. false: no gore packets, wounds, dismemberment or gibs; clients show the old small blood particles |
| `MaxGoreLevel` | 2 | Highest level any client may use (0 off, 1 reduced, 2 full) |
| `WoundsEnabled` / `PlayerWounds` / `MaxWoundsPerEntity` | true / true / 16 | Persistent wounds on bodies; wounds on players; cap per entity |
| `DismembermentEnabled` / `CorpseDismemberment` / `MaxSeversPerCorpse` | true / true / 4 | Big calibers sever heads and limbs (creatures only); shooting corpses can sever more; limit per corpse |
| `SeverChanceMult` | 1.0 | Scale of the sever chances (0 = never) |
| `GibbingEnabled` | true | Rockets and grenades can gib a creature |
| `GibHarvestMult` / `MaxGibs` / `GibLifetimeSeconds` | 1.0 / 30 / 120 | Harvest yield of severed pieces; server-wide cap of gib entities; seconds a gib lies around |
| `MaxDecals` / `DecalLifetime` | 200 / 60 | Server cap of client decals and of their lifetime in seconds |
| `BloodTrails` | true | Wounded creatures drip and leave a blood trail |
| `PointBlankDistance` | 2.5 | Kills closer than this (blocks) splatter the shooter's gun |
| `FxBroadcastRange` | 96 | Gore effects are sent to players within this distance (blocks) |

PvP servers: players have 15 HP (20 with the `playerHealthPoints` world setting), so the snipers, shotguns at close range, the RPG and frag grenades kill in one hit by default. Try `PlayerDamageMult` 0.5 and `PlayerHeadshotMult` below 1, or disable the guns you do not want in `DisabledGuns`.

Ammunition yields are fixed by the recipes (there is no yield multiplier).

## Compatibility

- **Vintage Story 1.22.7**, singleplayer and multiplayer. No required dependencies; ConfigLib is optional.
- Guns are server-authoritative and go through the normal damage and PvP rules (`ReceiveDamage`), so land claims, PvP settings and other mods that react to damage apply.
- Patches are additive (trader lists, creative tab, loot vessels, handbook sections, the seraph shape for the third-person poses). Another mod that **replaces the player shape** removes the third-person poses (guns then fall back to the vanilla one-handed pose, with one warning in the log).
- The gun keys only act while a firearm is held, so other mods' keys on R, B, N or I keep working with empty hands. If a key clashes while you hold a gun, rebind it in Settings > Controls.
- Combat Overhaul, XSkills and other armour or damage overhauls have not been tested in depth; the ammo tiers map onto vanilla armour tiers. Reports are welcome.
- The first-person view model and the gore system draw their own meshes: shader or renderer replacement mods may need a look. See the [FAQ](docs/FAQ.md) for known issues.

## Updating

**Back up your world and the `ModConfig` folder before updating.** Replace the zip on the server and on every client. Item and block codes are stable (older stacks of `ammo-<caliber>` stay valid); new config options are added to your existing config file automatically, keeping your values. Every release in the [changelog](CHANGELOG.md) states whether saves stay compatible and whether the server and clients must update together.

## Removing the mod

Removing the zip deletes every Modern Arsenal item from inventories, and the Gunsmith Bench and Gun Rack blocks become unknown blocks (a rack's contents are lost). Loot vessels go back to vanilla behaviour. If the game crashed while you were aiming and you remove the mod before the next start, your field of view or mouse sensitivity setting can be left changed: reset it in the game settings. Back up your world first.

## Known limitations

- Models and textures are procedurally generated and stylised (cuboids), not hand-modelled; the sounds are edited real recordings, the gore sounds are synthesized.
- Tool rack, ground, shelf and display placement of the guns was computed, not tuned by eye; small visual offsets are possible.
- Game audio is not muffled during a flashbang (only tinnitus plays).
- Third-person poses are per weapon category and approximate the left hand per gun; another mod replacing the player shape removes them.
- While aiming, the zoom changes the saved field-of-view setting; the original value is restored on every exit and after a crash on the next start. Set `AdsZoomStrength` to 0 to avoid any FOV change.
- `DisabledGuns` is applied to traders and ruin loot at run time; the patched trade list itself stays static, and loot vessels destroyed by an explosion drop their loot unfiltered.

More in the [FAQ and known issues](docs/FAQ.md).

## Translating

The mod ships machine-drafted translations (German, French, Spanish, Russian, Brazilian Portuguese, Polish, Simplified Chinese). They are drafts: corrections from native speakers are very welcome. See [docs/TRANSLATING.md](docs/TRANSLATING.md); `node tools/lang/lang-coverage.js` reports missing keys and broken placeholders.

## Credits

- Mod by **eXception386**.
- Sounds are edited recordings by the authors listed in the sound credits below (CC0 and CC BY); the tinnitus and gore sounds are synthesized.
- Gun, brand and designation names are used descriptively only. No weapon manufacturer is affiliated with or endorses this mod.

## License

- **Code**: [GNU GPL v3.0](LICENSE).
- **Content** (models, textures, generated assets, handbook and lang text, documentation and screenshots): [Creative Commons Attribution-ShareAlike 4.0](LICENSE-CONTENT).
- **Third-party sounds** (CC0 and CC BY recordings) keep their original licences, listed per file in [ModernArsenal/CREDITS-SOUNDS.md](ModernArsenal/CREDITS-SOUNDS.md) (also shipped inside the mod).
- **Vintage Story** assets and the game itself remain the property of Anego Systems; this mod is unofficial.
- **Real firearm names** and designations (Colt, Beretta, Heckler & Koch, Kalashnikov, Barrett, Remington and others) are trademarks of their owners; they are used descriptively only and imply no affiliation or endorsement.

## For developers

Build, tooling, asset generators, transforms and the test menu are documented in [docs/DEVELOPMENT.md](docs/DEVELOPMENT.md); the design spec is [docs/DESIGN.md](docs/DESIGN.md).

<!-- SOUND-CREDITS-START -->
## Sound credits

All sounds are edited real recordings (CC0 / CC BY) except `explosive/tinnitus.ogg` (synthesized sine tone). Per-file source, author, license and the edits made are in [CREDITS.md](ModernArsenal/CREDITS-SOUNDS.md) (also shipped inside the mod). Rebuild with `node tools/soundsrc/process.js` (downloads via `tools/soundsrc/fetch.sh`).

| Ref | Source | Author | License | Used for |
|---|---|---|---|---|
| P1 | [The Free Firearm Sound Library](https://opengameart.org/content/the-free-firearm-sound-library) | Ben Jaszczak, Brian Nelson, Kevin Heras, Matthew Nanney (uploaded to OGA by bart) | [CC0 1.0](https://creativecommons.org/publicdomain/zero/1.0/) | weapon/m1911-fire1, weapon/m1911-fire2, weapon/m1911-fire3, weapon/m9-fire1, weapon/m9-fire2, weapon/m9-fire3, ... (40 files) |
| P2 | [249 single shot.wav](https://freesound.org/people/Baelphazoar/sounds/568007/) | Baelphazoar | [CC BY 4.0](https://creativecommons.org/licenses/by/4.0/) | weapon/m249-fire1, weapon/m249-fire2, weapon/m249-fire3 |
| P3 | [25 CC0 bang / firework SFX](https://opengameart.org/node/92774) | rubberduck | [CC0 1.0](https://creativecommons.org/publicdomain/zero/1.0/) | weapon/rpg7-fire1, weapon/rpg7-fire2, weapon/rpg7-fire3, explosive/flashbang |
| P4 | [Muffled Distant Explosion](https://opengameart.org/content/muffled-distant-explosion) | NenadSimic | [CC0 1.0](https://creativecommons.org/publicdomain/zero/1.0/) | weapon/rpg7-fire1, weapon/rpg7-fire2, weapon/rpg7-fire3, explosive/explosion2 |
| P5 | [Swishes Sound Pack](https://opengameart.org/content/swishes-sound-pack) | artisticdude | [CC0 1.0](https://creativecommons.org/publicdomain/zero/1.0/) | weapon/rpg7-fire1, weapon/rpg7-fire2, weapon/rpg7-fire3, explosive/grenade-throw |
| P6 | [1911 Reload](https://freesound.org/people/nioczkus/sounds/396331/) | nioczkus | [CC0 1.0](https://creativecommons.org/publicdomain/zero/1.0/) | weapon/magout-pistol, weapon/reload-pistol |
| P7 | [Pistol Hand Gun Mag Insert & Cock Back Load (Mono)](https://freesound.org/people/natures.secret/sounds/685445/) | natures.secret | [CC BY 4.0](https://creativecommons.org/licenses/by/4.0/) | weapon/magin-pistol, weapon/reload-pistol |
| P8 | [Pistol slide release.mp3](https://freesound.org/people/ngphil22/sounds/233320/) | ngphil22 | [CC0 1.0](https://creativecommons.org/publicdomain/zero/1.0/) | weapon/slide-release, weapon/reload-pistol |
| P9 | [Gun reload sounds](https://opengameart.org/content/gun-reload-sounds) | SpringySpringo | [CC0 1.0](https://creativecommons.org/publicdomain/zero/1.0/) | weapon/magout-smg, weapon/magin-smg, weapon/magin-sniper, weapon/reload-smg, weapon/reload-sniper |
| P10 | [Gun Reload](https://freesound.org/people/SecureSubset/sounds/787669/) | SecureSubset | [CC0 1.0](https://creativecommons.org/publicdomain/zero/1.0/) | weapon/charge-smg, weapon/reload-smg |
| P11 | [Assault Rifle Reload](https://freesound.org/people/Kodack/sounds/256912/) | Kodack | [CC0 1.0](https://creativecommons.org/publicdomain/zero/1.0/) | weapon/magout-rifle, weapon/magin-rifle, weapon/magout-lmg, weapon/magin-lmg, weapon/reload-rifle |
| P12 | [Gun Cocking Sound.wav](https://freesound.org/people/ricexzeeb/sounds/262598/) | ricexzeeb | [CC0 1.0](https://creativecommons.org/publicdomain/zero/1.0/) | weapon/charge-rifle, weapon/reload-rifle, weapon/reload-lmg |
| P13 | [100 CC0 metal and wood SFX](https://opengameart.org/content/100-cc0-metal-and-wood-sfx) | rubberduck | [CC0 1.0](https://creativecommons.org/publicdomain/zero/1.0/) | weapon/magout-lmg, weapon/magin-lmg, weapon/lmg-lid-open, weapon/lmg-lid-close, weapon/rpg-load, weapon/reload-lmg, ... (13 files) |
| P14 | [Rifle-or-shotgun-reload.wav](https://freesound.org/people/MaximBomba/sounds/432141/) | MaximBomba | [CC0 1.0](https://creativecommons.org/publicdomain/zero/1.0/) | weapon/magout-sniper, weapon/reload-sniper |
| P15 | [Mosin Nagant Bolt.wav](https://freesound.org/people/rammbostein/sounds/263459/) | rammbostein | [CC0 1.0](https://creativecommons.org/publicdomain/zero/1.0/) | weapon/bolt-open, weapon/bolt-close, weapon/reload-sniper, weapon/bolt-cycle, weapon/unjam |
| P16 | [Pump Action Shotgun Cycle](https://freesound.org/people/Zott820/sounds/370344/) | Zott820 | [CC0 1.0](https://creativecommons.org/publicdomain/zero/1.0/) | weapon/pump-back, weapon/pump-forward |
| P17 | [chain](https://freesound.org/people/nettimato/sounds/387240/) | nettimato | [CC0 1.0](https://creativecommons.org/publicdomain/zero/1.0/) | weapon/lmg-belt, weapon/reload-lmg |
| P18 | [empty-gun-failure-to-fire-trigger-pull.wav](https://freesound.org/people/CosmicEmbers/sounds/387482/) | CosmicEmbers | [CC BY 3.0](https://creativecommons.org/licenses/by/3.0/) | weapon/reload-rpg, weapon/dryfire, weapon/jam |
| P19 | [Shotgun Rack Sample.wav](https://freesound.org/people/Krovi/sounds/613801/) | Krovi | [CC0 1.0](https://creativecommons.org/publicdomain/zero/1.0/) | weapon/pump |
| P20 | [Gun Reload Sound Effects](https://opengameart.org/content/gun-reload-sound-effects) | BMacZero | [CC0 1.0](https://creativecommons.org/publicdomain/zero/1.0/) | weapon/shell-insert1, weapon/shell-insert2 |
| P21 | [87 Clickety Clips](https://opengameart.org/node/86927) | OwlishMedia | [CC0 1.0](https://creativecommons.org/publicdomain/zero/1.0/) | weapon/firemode, weapon/hitmarker, block/bench-attach |
| P22 | [Foley_Ammo_Bullet_Shell_Concrete_Drop_Sequence_Mono.wav](https://freesound.org/people/Nox_Sound/sounds/490309/) | Nox_Sound | [CC0 1.0](https://creativecommons.org/publicdomain/zero/1.0/) | weapon/casing1, weapon/casing2, weapon/casing3 |
| P23 | [Face Punch, Body Impact, 4x](https://freesound.org/people/Kinoton/sounds/503277/) | Kinoton | [CC0 1.0](https://creativecommons.org/publicdomain/zero/1.0/) | weapon/impact-flesh1, weapon/impact-flesh2 |
| P24 | [Grenade Explosion SFX (medium-sized, meaty, realistic)](https://freesound.org/people/unfa/sounds/609587/) | unfa | [CC0 1.0](https://creativecommons.org/publicdomain/zero/1.0/) | explosive/explosion1, explosive/explosion3 |
| P25 | [Chunky Explosion](https://opengameart.org/content/chunky-explosion) | Joth | [CC0 1.0](https://creativecommons.org/publicdomain/zero/1.0/) | explosive/explosion1, explosive/explosion3 |
| P26 | [Explosion](https://freesound.org/people/FlashTrauma/sounds/398283/) | FlashTrauma | [CC0 1.0](https://creativecommons.org/publicdomain/zero/1.0/) | explosive/explosion2 |
| P27 | [Boom Pack 1](https://opengameart.org/content/boom-pack-1) | dklon | [CC BY 3.0](https://creativecommons.org/licenses/by/3.0/) | explosive/explosion3 |
| P28 | [Grenade pin pull.flac](https://freesound.org/people/CGEffex/sounds/93837/) | CGEffex | [CC BY 4.0](https://creativecommons.org/licenses/by/4.0/) | explosive/pin |
| P29 | [Rocket Flight Loop](https://freesound.org/people/qubodup/sounds/171106/) | qubodup | [CC0 1.0](https://creativecommons.org/publicdomain/zero/1.0/) | explosive/rocket-loop |

CC BY items (attribution): 249 single shot.wav by Baelphazoar (CC BY 4.0); Pistol Hand Gun Mag Insert & Cock Back Load (Mono) by natures.secret (CC BY 4.0); empty-gun-failure-to-fire-trigger-pull.wav by CosmicEmbers (CC BY 3.0); Boom Pack 1 by dklon (CC BY 3.0); Grenade pin pull.flac by CGEffex (CC BY 4.0).

Modifications for every file (trim, mono 44.1 kHz, pitch, filters, layers, normalize, Ogg Vorbis) are listed in CREDITS.md.
<!-- SOUND-CREDITS-END -->

