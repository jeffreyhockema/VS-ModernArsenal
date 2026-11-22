# Community research: guns in Vintage Story

Research date: 2026-11-22. Sources were 17 threads on the official forums and the mod database pages of 16 firearm, explosive and ranged mods: comments, versions and download counts. Three web agents did the reading. The earlier [feature-ideas.md](feature-ideas.md) only had mod database pages to go on.

**Coverage gaps.** Reddit (reddit.com and old.reddit.com) is blocked for both fetching and search, so no Reddit threads are included. YouTube, Discord and Fandom were not reachable. No GitHub issue trackers were found for the other gun mods. The long comment pages were read only in part: Firearms has 814 comments (about 60 % read), and Firearms Fork and Combat Overhaul only the first 100k characters. Counts below are rough tallies from what was read.

## The big picture

1. **The base game will never add guns.** A moderator (Stroam) and VS team member redram say so, and forum regulars repeat it in at least 6 threads (for example Streetwind: "the devs have stated that the base game will never implement firearms"). Guns are left to mods.
2. **Most requests are for black powder, not modern guns.** The most common asks, in 8+ threads, are the hand cannon, arquebus, matchlock, wheellock, flintlock and blunderbuss. Modern guns are seen as "a whole different animal", "very far past the existing theme of VS" (StCatharines, [15442](https://www.vintagestory.at/forums/topic/15442-extra-firearms-an-addon-for-maltiezs-firearms-mod)). A modern-gun mod is expected to be an opt-in experience, and no one asked for a modern arsenal by name. The closest asks are WWI/WWII guns (Century Arms comments), a Mauser C96, and "M134 Minigun is a must have".
3. **Players accept guns under clear conditions.** The conditions come up again and again: **expensive, late game, hard to make and maintain, slow, loud, and no worse for bows and melee**. Bosses and tainted drifters should not be one-shot. A minority says upkeep is "annoying and unfun", and DUCATISLO calls the "expensive, slow to reload" stance a "meme". So these should be config options, not forced.
4. **Most complaints are about reliability, not content.** Gun mods get abandoned when the game updates: Firearms (533k downloads) is stuck on 1.21, Rusty Shell on 1.19, More Smoke and Powder on 1.20. Dependency stacks (Overhaul lib, CartridgeLib, FSMlib) break loading. Other complaints: crashes on reload or handbook pages, multiplayer desync (aiming at the sky, Gatling spin, client-dictated sounds), "bullets pass through entities doing no damage", and nobody understanding how to load the gun.
5. **Players love polish.** They praise animations, sounds ("Resound", a sound-only mod, gets glowing comments), interactive reloading (Gearlock), a damage multiplier for tuning, and an active author.

## The other gun mods

| Mod | Downloads | VS | Era / content | Dependencies | Loved | Complaints |
|---|---|---|---|---|---|---|
| [Firearms](https://mods.vintagestory.at/firearms) (Maltiez) | 533k | 1.21 (outdated) | Wheellock to Bossi carbine, blunderbuss | Overhaul lib | Animations, balance, damage multiplier, active author | 1.22 load failures, server join crashes, bayonet crash, "randomly inaccurate", bullets passing through, can't reload with offhand item, nobody knows how to fill the flask, class-locked parts |
| [Firearms Fork](https://mods.vintagestory.at/firearmsfork) | 134k | 1.22 | 1.22 port, recoil, auto fire | Overhaul lib | Reload sounds | Reload crash, handbook recipe crash took a server down, Toolsmith crash, "?" items; no 1.23 planned |
| [Gearlock Firearms](https://mods.vintagestory.at/show/mod/60282) | 21k | 1.22 | Petronel to musket, minigame reload, holsters, misfires | none | Interactive reload, "belongs in vanilla" | No config (damage/durability/range/misfire asked by several), cartridges hotbar-only, pass-through bug, no smoke |
| [Century Arms](https://mods.vintagestory.at/show/mod/46369) | 4.5k | 1.22 | WWI: Mannlicher, C96, Maxim, Chauchat | CartridgeLib + Firearms | "Sounds and animations 10/10" | Looping reload, armor blocks iron sights, creative-only, no ammo; asks for Mosin, Lee-Enfield, MG42, slings, mounted M2 (refused) |
| [Rusty Shell](https://mods.vintagestory.at/rustyshell) | 21k | 1.19 (outdated) | Artillery, MGs, landmines, gas, grenades | Combat Overhaul | Landmines, 120 mm cannon, "well balanced" | Cannon/grenade crashes, "firing the cannon kills servers", minutes of screen shake, Gatling desync, unkillable animals |
| [More Smoke and Powder](https://mods.vintagestory.at/show/mod/25011) | 6k | 1.20 (abandoned) | Breech loaders | none | Standalone, Kemono-compatible | No damage config, bear "more than I could bear", fires like a bow (no pre-arm) |
| [Grenades!](https://mods.vintagestory.at/lkgrenades) | n/a | 1.22 | 4 grenades | none | "Needed more ranged options" | Asks for block-damage toggle, mining grenades, grenade launcher, cook-before-throw; stereo blast sounds play at the player |
| [Crossbows](https://mods.vintagestory.at/crossbows) | 417k | 1.21 | Crossbows | Combat Overhaul | Models | Asks for standalone, keep loaded when switching slots |
| [Firearms Resound](https://mods.vintagestory.at/show/mod/60547) | 1.8k | 1.22 | Sound pack | Firearms | Per-gun sounds | Asks for volume falloff with distance |

## Requests against what we have

**Met** (we already do it, often better than the mod it was asked of):

| Request (where) | Our answer |
|---|---|
| Up to date with 1.22, standalone, no dependency stack (every mod page) | 1.22.7-native, no dependencies, ConfigLib optional |
| Damage / durability / reload / jam config, editable on hosted servers (Gearlock, Firearms, MSaP, Grenades!) | `GlobalDamageMult`, `PlayerDamageMult`, `DurabilityMult`, `ReloadTimeMult`, `GunOverrides` per gun, `/arsenal config` in game, `/arsenal reloadconfig` |
| Expensive, late game, maintained (9 forum threads) | Iron and steel tiers, smithed parts, real powder charges, wear and jams, bench repair |
| Misfires and unreliability (5 threads) | Jams that grow with wear (AK-47 worst), cleared with R |
| Noise draws monsters (3 threads: "summon all the horrors of the dark") | `NoiseAttractsMobs`, suppressors, subsonic ammo |
| Ammo variety and tiers (foxshot / lead ball / buckshot; gold and silver bullets) | 33 loads, 00 and #4 buck, slugs, AP/HP tiers against vanilla armor |
| Shotguns and slugs (9123, 2706, Firearms) | R870, SPAS-12, choke patterns |
| Long-range hunting rifle for big game (5 threads) | M40A3 / Barrett, real drop, harvestable gibs |
| Grenades, bombs (4 threads, Grenades!) | Frag and flash with cook-the-fuse, RPG |
| Block-damage toggle for explosives (Grenades!) | `ExplosionBlockDamage` off / material, claims and containers safe |
| Find, don't craft: a rare modern rifle found in ruins (RobinHood, 9123) | Rusted ruin guns restored at the bench, also the best lore bridge we have |
| R to reload, guns stay loaded, no bow-style fire (Firearms Fork, MSaP, Crossbows) | R reload, rounds stored in the gun, tactical reload |
| Ammo drawn from bags, not only the hotbar (Gearlock, Firearms) | Ammo is counted from hotbar and backpack |
| Gun repair, bullet molds, handloading (Firearms) | Repair kit, press, mould, primers, case wear |
| Bullet-material tooltip (Firearms) | Load, velocity, energy and type in the tooltip |
| Guides for loading and recipes (Firearms, Rusty Shell, Century Arms, Fork) | 13 handbook guide pages, first-hold hint |
| Wall mount / display (8838, 17606) | Gun Rack, tool racks, shelves, display cases |
| Aim FOV toggle, screen comfort (Firearms) | `AdsZoomStrength` 0, `MuzzleFlashIntensity`, `ReducedFlash` |
| No class-locked parts (AcidNight on Firearms) | Anyone can smith the parts |
| XSkills-style reload perks | Not met (see below) |

**Partial:**

| Request | What we have / what is missing |
|---|---|
| Multiplayer aim sync (Firearms "aiming at the sky") | Server bends the torso and we have shouldered poses, but MP is barely tested |
| "Bullets pass through entities" (Firearms, Gearlock, Crossbows) | Our `PreciseHits` lets shots over a bear's back fly on **on purpose**. Players coming from those mods may read it as the same bug. Wording and feedback matter (see risks) |
| Smoke clouds (Firearms, Gearlock, 8838) | Square puffs (known limitation) |
| Distance falloff / distant gunshot sound (Resound) | Range-limited sounds exist; no distant "crack/boom" variant |
| Screen-shake comfort (Rusty Shell) | Small camera shake, no toggle |
| Cleaning / fouling (4464, 9377, 8838) | Wear and repair cover it as one stat; no field cleaning |
| Don't trivialize bosses (LadyWYT, Streetwind) | Global multipliers only; no boss-specific scale |

**Gaps** are covered in the next section. **Out of scope**: black-powder guns (Firearms, Gearlock and the forks own that space), crossbows, dual-wield, class traits, Jonas-tech weapons.

## Gaps worth addressing

Ranked by community signal times fit with our "grounded survival" direction and effort. Effort is a rough guess; nothing here is designed yet.

### Quick wins (about a day or less each)

1. **Prey animals flee from gunfire.** Requested on Firearms ("fear reaction in animals") and in the hunting threads. Today `NoiseAggro` only makes hostile creatures seek the shooter. Passive animals inside the noise radius should run (vanilla `AiTaskFleeEntity`), so a herd scatters after a loud rifle shot. Suppressors and subsonic loads then matter for hunting, and the second deer is harder to get. Config: `NoiseScaresAnimals`.
2. **Crouch steadies the aim.** The Firearms author planned this and the forums asked for it. Sneaking cuts hip spread and scope sway (for example x0.7). The view model already lowers the gun on crouch, but spread ignores it. A bipod-style bonus for the M249, M40A3 and Barrett when crouched against a block edge could come later.
3. **Ammo pouch / bandolier bag.** Asked on Firearms, Gearlock and Extra Firearms. A belt bag that only holds ammo, casings and grenades, with more slots than a basket. This is vanilla bag JSON with a storage filter; reload already searches bags.
4. **Boss and elite damage scale.** For the "don't one-shot bosses" objection: `BossDamageMult` for creatures tagged as bosses (Eidolon and others), and publish a shots-to-kill table (wolf, bear, drifter tiers, boss) in the handbook so the balance is visible. It also answers the "bears take too many / too few shots" argument on More Smoke and Powder.
5. **Screen-shake slider.** A client `CameraShakeIntensity` option, because Rusty Shell's shake was a top complaint. Shake from our recoil stays server-controlled.

### Medium (2 to 5 days)

6. **Slings and back carry.** Asked on Century Arms (the author has it on their to-do list), Gearlock, Firearms (rifle scabbard) and Revolver Arquebus Fork (Quivers and Sheaths). A long gun in the hotbar but not in hand is drawn slung across the back in third person, and a pistol in a hip holster. Add an optional Quivers and Sheaths compatibility patch if its attachment points can be reached from JSON. This is the most-asked feature that no 1.22 modern mod offers.
7. **Enclosed-space muzzle blast.** "Firing in caves causes deafness" (AngryRob). Unsuppressed shots in a small enclosed space (a ceiling raycast plus a few wall samples) give a short tinnitus ring (we already ship the sound), and the noise radius goes up underground. Suppressors earn their place without a stat change. One audio-muffle hook could also fix the known "audio not muffled during a flashbang" limitation; first check that VS exposes a usable global filter.
8. **Distant gunshot sounds.** Beyond about 60 m, play a low "distant boom/crack" variant instead of the near shot. On servers this tells players where fights are. It needs sourced CC0 sounds (credited in CREDITS-SOUNDS.md) and a branch in `PlayRemote`.
9. **Field cleaning and fouling (opt-in).** A fouling counter that fills per shot (faster with steel-cased and incendiary loads, and when the gun gets wet). It raises jam chance and is cleared with a cheap cleaning kit (linen, fat, stick) in a short hold action; durability stays for real wear. This meets the misfire and fouling asks without the bench trips some players hate. Config: `FoulingEnabled`, default to be decided.
10. **Bayonet attachment** (AK-47, M4A1, SCAR-H, R870). Asked in 2706, 17606, 19104 and Century Arms (Mosin with bayonet). It adds melee to a gun, which answers "guns obsolete melee" by keeping melee alive. It needs a melee input while holding a gun, because the left mouse button currently never melees; candidates are sneak + left mouse or a dedicated key.
11. **Smoke particles.** Proper soft muzzle smoke and a lingering haze for sustained fire. This removes a known limitation and was praised or asked for on three mods.

### Big (a week or more), only if the direction fits

12. **Grenade launcher** (M203 under-barrel at the bench, or an M79). Asked on Grenades!, and it fits a modern arsenal. Reuses the rocket and grenade code with a 40 mm round.
13. **Hostile firearm threats in ruins.** Forum ideas include temporal-storm firearm enemies, a mechanical sentry in bunkers, and turrets (17606). A rusted, still-working sentry guarding rare ruin loot would make modern guns part of the world's past, not only a craft. It is high risk (AI, balance) but carries the lore message.
14. **Mounted / tripod machine gun.** Asked of Century Arms (refused there) and Rusty Shell (fortification guns). An M2 or M249 on a tripod block as a base defence. VS has mountable and seat support. This is the last big gap in what people ask modern-era mods for.
15. **XSkills integration.** Reload-speed, jam and recoil perks (Firearms comments). It depends on the 1.22 xSkills fork.

## Risks the research points to

- **Lore framing.** The most common objection to our genre is "out of setting". The ModDB page should lead with the ruins story (pre-collapse arms, rusted finds, late-game steel) and say plainly that it is an opt-in, separate experience. The rusted-gun loot already supports this.
- **PreciseHits may be read as the "bullets pass through" bug.** It is the most cited ballistic complaint across three other mods. Keep the hitmarker on by default, consider a small impact puff where a near miss lands, and name it in the FAQ ("why did my shot go past the bear?").
- **Crashes and multiplayer are what kill gun mods.** The handbook recipe pages crashed servers in two other mods; reload crashes and MP desync are everywhere. Before the next release, a handbook-page sweep (every gun, ammo and part page opened) and a two-player test are worth more than new content.
- **Upkeep fatigue.** Every new maintenance system (fouling, cleaning) should be a server toggle with a lenient default.

## Suggested next steps

1. Do the quick wins 1, 2, 4 and 5 together in one small batch (sonnet agents, about a day).
2. Do slings / back carry (6) as the headline feature of the next pre-release.
3. Make design decisions on fouling (9), bayonet input (10) and whether 13 or 14 fits the mod.
4. Before any of that: handbook crash sweep and a two-player MP session.
