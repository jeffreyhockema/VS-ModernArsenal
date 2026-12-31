# Modern Arsenal

> **Early pre-release 0.700.0-pre.1, for testers.** This is still an early test version and few people have played it so far.
>
> - **Back up your worlds** (and the `ModConfig` folder) before adding it.
> - Expect bugs, rough edges and **balance changes** between pre-releases.
> - **Multiplayer has had little testing.** Everything is server-authoritative and built for it, but please report anything odd on servers.
> - The translations (German, French, Spanish, Russian, Brazilian Portuguese, Polish, Simplified Chinese) are **machine-drafted**.
>
> Bug reports and balance opinions shape the next versions: see [Reporting bugs](docs/FAQ.md#reporting-bugs).

*Steel, powder and patience.* Modern firearms for Vintage Story 1.22: 33 guns, from a .22 lever rifle and the classics of 1915 to 1948 to an anti-materiel rifle, a rocket launcher and a grenade launcher, grenades, weapon attachments, a gunsmith bench, slings and holsters, a tripod for the machine gun and optional graphic gore, all crafted from the metals, wood and powder you already know. Everything that matters (damage, ammo, jams, reloads) is resolved on the server, so it is safe for multiplayer.

**The mod must be installed on the server and on every client.** It has no required dependencies besides the game itself.


Pages: [ModDB description](MODDB.md) | [FAQ and known issues](docs/FAQ.md) | [Changelog](CHANGELOG.md) | [Translating](docs/TRANSLATING.md) | [Developer notes](docs/DEVELOPMENT.md)

## Features

- **33 firearms in 18 calibers**: pistols (M1911A1, TT-33, M9, Desert Eagle) and a revolver (S&W .357 Magnum), SMGs (MP5, UMP45, Thompson M1928A1, MP40, PPSh-41), rifles (M4A1, AK-47, SCAR-H, M1 Garand, Lee-Enfield SMLE, Mosin-Nagant M91/30, Mauser Kar98k), hunting rifles (Marlin 39A, Marlin 336, Winchester Model 70), shotguns (Remington 870, SPAS-12, Winchester Model 21 and its sawn-off version), snipers (M40A3, SVD Dragunov, Barrett M82), light machine guns (M249, MG 42, BAR, Lewis gun), a rocket launcher (RPG-7) and a 40 mm grenade launcher (M79; the M4A1 also takes an M203).
- **Hunting rifles, a revolver and service arms**: the Marlin 39A (.22 LR lever), the Winchester Model 21 (side-by-side 12 gauge), the S&W .357 Magnum (swing-out revolver), the Winchester Model 70 (.30-06 bolt), the Marlin 336 (.30-30 lever), the Thompson M1928A1, the M1 Garand and the BAR, with the .22 LR, .30-30, .30-06 and .357 Magnum (and .38 Special) calibers, 12 gauge birdshot (a hare at 20 m dies, a deer only takes about a fifth), rusted versions, handloading for the new cases and a hunting page in the handbook.
- **Real ballistics**: every bullet and buckshot pellet is simulated with its real muzzle velocity (from the gun's barrel length), gravity and G1/G7 drag at 1 block = 1 m, so it drops, slows and takes time to arrive: lead your targets at range, zero your ACOG or scope (PageUp / PageDown) and mind the gentle wind. Damage follows the energy the bullet still carries. Rifles punch through plank walls and glass, a .50 BMG through several wooden blocks, nothing through stone; shallow hits on stone and metal ricochet with sparks and a whine. Supersonic near misses crack past your ear, subsonic ones whiz. Headshots, recoil, hip-fire bloom, ADS zoom and scope overlays. Bullets pass through grass and water and can break glass (a round too weak to get through a pane stops at it and leaves it intact, so birdshot never breaks a window). Crouching steadies the aim (see below). Servers can switch back to instant hitscan shots (`BallisticsMode`). See [How shots work](#how-shots-work).
- **Precise hits**: a bullet must strike the creature's actual posed model, not its much bigger hitbox: a round over a bear's back flies on and hits what is behind, and a headshot is a hit on the head part. It works for other mods' creatures too.
- **Reading your shots**: a miss shows as a dust, chip, splinter or splash puff where the bullet lands (bigger and longer lasting with distance, so you can see it through a scope); a hit on a body gives a thud and a puff on the body. Muzzle, rocket and blast smoke is soft and round, drifts with the wind and builds a thin haze in sustained fire.
- **Fire modes and reloading**: auto, burst and semi per gun; magazine reloads (tactical reloads keep the rounds) and shell-by-shell shotgun reloads; pump and bolt actions. The lever guns, the break-open shotgun, the revolver and the Garand have their real actions: work the lever of the Marlins after every shot and load their tubes round by round; break the Winchester 21 open (only the fired hulls fly out) and drop in one or two shells; swing out the S&W's cylinder, punch out all six (unfired rounds go back to your bag) and load round by round; the M1 Garand takes a full en-bloc clip only when empty and pings it out with the last shot (hold R to eject a partly fired clip). Firing during one of these reloads closes the action with what is loaded. Out of ammunition, R still opens the Winchester 21 or the S&W to throw out the fired cases.
- **Ammo types and armor**: 58 real, sourced loads in 16 calibers, plus a black powder handload for each caliber (M855, M193, 77 gr OTM, M80, M118LR, M33, M2 ball and M2 AP .30-06, .303 Mk VII ball, W Mk I AP and soft point, 7.92x57mm Mauser s.S. ball, S.m.K. AP and soft point, 00 and #4 buckshot, birdshot, the Foster slug, subsonic 9mm and .22 LR, .45 ACP +P, brass-cased 7.62x39, .30-30 soft point and polymer tip, .357 Magnum and .38 Special and more): FMJ, armor-piercing, hollow point and soft point, incendiary, match, subsonic, +P, polymer-tip, birdshot and slug types that interact with vanilla armor tiers. Incendiary rounds are tracers (red, or green for the Russian 7.62x39). The handbook has the numbers.
- **Ammunition is earned, not crafted**: there is no recipe for a finished cartridge. Fired rounds leave spent cases that you reload with a press, a mould, primers in six sizes, real powder charges and lead by bullet weight: five at a time (ten for pistol calibers) in a copper-age crude press with black powder, a full batch in the iron press with blasting powder. An iron-age case die draws new cases from brass (by the real weight of the case), a rimfire die makes new .22 LR, and worn-out and .22 cases melt back down to brass. Cases wear out (once-fired, worn, tired, scrap); steel-cased military 7.62x39 cannot be reloaded.
- **Wear and jams**: guns lose durability with every shot and jam more as they wear (the AK-47 is the worst offender). A broken gun is never destroyed: repair it at the bench.
- **Noise and prey**: shots attract hostile creatures and send prey animals running (`NoiseScaresAnimals`); a bullet that whizzes past a creature startles it even from a suppressed gun (`NearMissStartles`). Suppressors cut the noise.
- **Hearing and sound**: a loud, unsuppressed shot in a cave, tunnel or small room rings your ears (only the first couple of shots; then you adapt, and the game sound is muffled for a moment) and carries further for creatures (`EnclosedNoiseMult`). Far gunfire sounds dull and rolling (a pop, a crack or a boom depending on the gun), arrives after the speed of sound (a shot 300 m away is heard almost a second late) and loud guns can be heard about 2.5 times as far. Suppressed shots do none of this.
- **Steadier when crouched**: sneaking on the ground cuts hip and aimed spread to 70 % (half of that bonus while crouch-walking) and calms the gun's sway (`CrouchSpreadMult`). Bloom from recoil is not affected.
- **Attachments**: red dot, ACOG sight, long-range scope, suppressor, extended magazine (with its own size for every gun: 20 for the M9, 40 for the M4A1, 10 for the Barrett), the Thompson's 50-round Type L drum, foregrip, laser, five bayonets and the M203. Fitted and removed at the **Gunsmith Bench**, which also shows before/after stats and repairs guns with a **Gun Repair Kit** (4 uses; the bench tells you what each repair did). Attachment tooltips list the guns they fit.
- **Grenade launchers**: the **M79** (break action, folding leaf sight from 50 to 350 m on PageUp / PageDown) and the **M203** under the M4A1's handguard (the fire-mode key adds a GL mode; R loads it, N picks its round, and the rifle's magazine is untouched). 40x46mm M406 HE grenades fly a real 76 m/s arc and only arm after 14 to 27 m (closer, they hit and break); M576 buckshot is a short-range shotgun load, always aimed for 25 m (the leaf is for HE only). Steel tier; 40 mm cases cannot be reloaded.
- **Slings and holsters**: a Leather Rifle Sling (one long gun on your back and four pouch slots for ammunition and grenades) and a Leather Holster (one pistol or the sawn-off shotgun on your hip and two ammunition slots) go into your bag slots. Press **Z** to draw and stow: a long gun in hand goes onto the sling and the pistol comes out, and the other way round; anything else in hand is put away and your slung gun comes out. A drawn pistol is ready after 0.4 s, a long gun after 0.8 s. Reloading takes rounds from the pouches, and other players see your slung rifle and holstered pistol with attachments and finish, and watch you draw: a long gun comes off your back over the right shoulder, a pistol out of the hip holster, timed to the real draw time; putting a gun away shows the hand going back to the shoulder or hip.
- **Bayonets**: the AK-47 (6Kh2), the M4A1 (M9 bayonet), the Mosin-Nagant (its spike bayonet), the Lee-Enfield SMLE (Pattern 1907 sword bayonet) and the Kar98k (S84/98) take a bayonet in their own bench slot. Press **V** to thrust: about 2.8 to 3.2 blocks of reach (the Mosin's spike and the long Pattern 1907 reach furthest but recover a little slower), roughly steel-spear damage and a 0.9 to 1 s cooldown, resolved on the server; each landed thrust wears the bayonet. Other players see a real stab: a short wind-up, a lunge of both arms and the rifle, and the recovery. A thrust that meets a block stops there with a thud (wood, soil) or a scrape and a few sparks (stone, metal); it never breaks the block and wears the bayonet like a landed stab. It excludes a suppressor (they share the muzzle) and makes the rifle a little slower to aim.
- **Machine guns that feel like machine guns** (BAR, Lewis gun, MG 42, M249): their **bipods** unfold by themselves when you aim while standing still at a chest-high ledge (a block and a slab) or crouched behind a one-block wall; deployed, recoil drops to 40 %, sway to 30 % and spread to 70 %, decided by the server (`EnableBipods`). Every gun smokes from the muzzle for a few seconds after sustained fire, longer the hotter the barrel (`BarrelSmoke`; only something to see, a hot barrel fires and jams exactly like a cold one).
- **M192 tripod for the M249**: set the steel tripod on the ground or on a wall, put the M249 on its pintle and man it: 25.3 degrees of traverse each way, 17.4 up and 11.25 down like the real mount, 35 % of the spread and 30 % of the recoil, reloads from your own ammunition. One gunner at a time; sneak or move to let go.
- **Rusted guns**: ruin loot vessels now and then hold a rusted gun, old rounds and rusted parts; restore them at the bench (2 of a Gun Repair Kit's 4 uses).
- **Finishes and gun racks**: eight camos and paints (Woodland, Desert Tan, Arctic, Urban Digital, Forest Moss, Temporal Rust, Cerakote Black, Gilded) applied at the bench to fifteen of the guns (the guns of walnut and blued steel take none: the bench says so); they show in your hands, the inventory and on the **Gun Rack**, a wall rack for three long guns or four pistols.
- **Explosives**: frag grenades, flashbangs (hold right mouse to pull the pin and cook the fuse, release to throw; they follow the server's PvP setting and never affect players in Creative or Spectator mode), the RPG rocket and the 40 mm grenades, each with a direct hit plus a blast. Explosions break soft blocks (soil, sand, wood, leaves, glass) by default and never stone, ore or metal (`ExplosionBlockDamage`).
- **Graphic gore (optional, per player and per server)**: blood sprays, decals and bullet holes, persistent wounds on creatures, heads that burst under heavy calibers, limbs taken by the heaviest rounds, bodies blown apart by rockets, and harvestable gibs. Players are never dismembered. Steel plates, ballistic gel and melons make good targets.
- **First-person view model** with arms that load, charge and inspect the gun, plus sway, bob and recoil. By default they are blocky arms in your character's own skin and the clothes you wear; the other style is shaped gloved arms with fingers, whose sleeves take the color of what you wear. The world picks the default (world setting First-person arms), `FpArmsStyle` lets each player pick their own.
- **Third-person two-handed poses**: other players see long guns shouldered and pistols held in a two-handed grip, with hold, aim, sprint and reload variants.
- **Fits the world**: guns, ammo, parts, grenades and attachments can be stored on the ground, on tool racks, shelves and display cases; traders may stock ammo, repair kits, lenses and a few sidearms.
- **Shots to kill**: [a generated table](docs/HANDBOOK_TABLES.md#shots-to-kill) lists how many hits each gun needs for wolves, bears, drifters, players and the bosses at 10, 50 and 100 m. Bosses (the Eidolon, Erel and the rare-storm bosses) take about a sixth of the damage of Modern Arsenal weapons by default (`BossDamageMult`).
- **A manual in the handbook**: fourteen guide pages with live key bindings and links (getting started, controls, ammunition and armor, Simple Ammo, handloading, the Gunsmith Bench with attachments and repair, rusted guns, grenades and launchers, machine guns and the tripod, slings, holsters and bayonets, reading your shots, hunting, finishes, racks and targets, world and server settings), plus ammunition, attachment and source sections on the item pages. The long tables (hits to kill, drop and energy for every load, reloading data) are in [docs/HANDBOOK_TABLES.md](docs/HANDBOOK_TABLES.md).
- **Gun era limit (world setting)**: keep a steampunk or period tech level by capping the guns by the year they came out (up to 1918, 1945, 1970 or 1990; see [Gun era](#gun-era)).
- **Starter weapon and arms (world settings)**: pick the gun every player starts with (Marlin 39A .22, M1911A1, S&W Model 27, Marlin 336, Lee-Enfield, Mosin-Nagant, Kar98k, Winchester Model 21, Remington 870 or none) and the default look of the first-person arms (see [World settings](#world-settings)).
- **Simple Ammo (world setting, on by default)**: fewer kinds of rounds to make and carry: all pistols share one pistol round, all rifles one rifle round (see [Simple Ammo](#simple-ammo)).
- **Test menu (F8)** for testers: weapons, ammo, attachments, gun parts, misc items, targets and creatures, utilities. On by default in this pre-release for anyone with the `gamemode` privilege (singleplayer: you).
- **Translations (machine-drafted, corrections welcome)**: German, French, Spanish, Russian, Brazilian Portuguese, Polish and Simplified Chinese.

## Installation

Put `modernarsenal_<version>.zip` into the `Mods` folder of the game (singleplayer) **and** of the server; every player on a server needs the same version. Requires Vintage Story 1.22.7. The optional **ConfigLib** mod adds the client settings to its settings screen. See [Updating](#updating) and [Removing the mod](#removing-the-mod).

## Getting started

Three ways to your first gun:

1. **Buy one**: the survival goods trader may sell an M1911A1, a Marlin 39A or a Winchester Model 21 and 9mm, .45, 12 gauge and hunting ammunition (.22 LR, .30-30, .30-06, .357), the treasure hunter an M9 and flashbangs, the commodities trader Gun Repair Kits and lenses. Vanilla traders offer a random pick of their list, so a given trader may not have the gun; check a few.
2. **Dig one up**: ruin loot vessels hold rusted guns (usually with a few matching rounds), old rounds and rusted parts. Restore them at a Gunsmith Bench (see the "Rusted guns" handbook page).
3. **Build one**: forge the metal parts on an anvil from iron or steel ingots, craft stocks, grips and lenses, and lay the parts out in the crafting grid like the gun (the recipe is in the handbook entry of each gun). Ammunition is loaded by hand from cases, primers, powder and lead: see [Handloading](#handloading-reloading-spent-cases).

Then hold the gun, press **R** to load it, aim with the right mouse button and fire with the left one. The in-game handbook (H) has the whole manual: look for the "Modern Arsenal" guide pages. Once you have a gun, craft a Leather Rifle Sling and a Leather Holster, put them into your bag slots and press **Z** to carry a long gun on your back and a pistol on your hip.

To try everything quickly on a test world: `/arsenal kit` or the test menu on **F8** (both need the `gamemode` privilege and follow `TestMenuMode`, see below). The test menu has seven tabs:

| Tab | Contents |
|---|---|
| Weapons | Click a gun and it comes loaded with 2 stacks of its ammo; buttons: give all guns, refill the held gun, max ammo for it |
| Ammo & explosives | Every caliber (the 40 mm rounds too), frag and flash grenades (click = one stack, shift-click = 4) |
| Attachments & gear | Attachments (bayonets and the M203 included), gun kit, Gunsmith Bench, bags, sling, holster and the M192 tripod; button: give full kit (same as `/arsenal kit`) |
| Gun parts | Every gun part (barrels, receivers, mechanism, launch tube, stock, grip, lens; iron and steel) and rusted parts |
| Misc | Handloading items (spent cases, hulls, primers, priming compound, black powder, crude and iron reloading press, bullet mould, case dies), the 32 rusted guns and the Gun Rack |
| Targets & creatures | Target dummy (shows damage numbers, headshots in red) and a creature spawner with count, distance and behaviour (inert, passive, normal, aggressive); "Clear spawned" |
| Utilities | Infinite ammo, no durability loss, god mode, day / night, clear weather |

Guns go to the hotbar, everything else to the backpack.

## Controls

| Action | Input |
|---|---|
| Fire | Left mouse button (hold for auto) |
| Aim down sights | Right mouse button (hold, or toggle in the settings) |
| Reload (clears a jam when jammed); lever guns, the revolver, the Model 70 and the Winchester 21 load round by round (fire to close the action early); hold on an M1 Garand to eject a partly fired clip; with no ammunition of its caliber, the Winchester 21 or the S&W opens, throws out the fired cases and closes (unfired rounds stay) | `R` |
| Cycle fire mode (adds GL with an M203 fitted) | `B` |
| Cycle ammo type (next reload; in GL mode the launcher's next round) | `N` |
| Inspect the weapon | `I` |
| Zero an ACOG or scope up / down, or set the M79 / M203 leaf sight (50 to 350 m); shown next to the ammo counter while aiming | `PageUp` / `PageDown` |
| Draw / stow: swap long gun and pistol between hand, sling and holster (needs a sling or holster; also works with an empty hand) | `Z` |
| Bayonet thrust (needs a bayonet on the held gun) | `V` |
| Test menu (testers; needs the `gamemode` privilege) | `F8` |
| Sound test panel (testers, same privilege; five more keys act only while it runs) | `K` |
| Use a block or entity while holding a gun | Sneak + right mouse button |
| Lean a long gun against a wall (click the side of the wall) / put any gun on the floor (click the top of a block) | Sneak + Ctrl + right mouse button |
| Grenade: pull the pin and cook the fuse / throw | Hold right mouse button / release |
| Bipod (BAR, Lewis gun, M249): set it up | Aim (right mouse button) while standing still at a chest-high ledge, or crouched behind a wall one block high; it folds when you move, sprint, jump or stop aiming |
| Tripod: mount the M249 / man the tripod | Right mouse button on the tripod with the M249 in hand / right mouse button on the tripod |
| Tripod: let go of the gun | Sneak or any movement key |
| Tripod: take the gun back / fold the empty tripod | Sneak + right mouse button on the tripod with an empty hand / on the empty tripod |

Grenades: only your throwing hand is visible; when you start the pull, your left hand comes in, pulls the pin and drops out of frame while the right arm winds back and holds the fuse. All nine keys (R, B, N, I, PageUp, PageDown, Z, V and F8) are rebindable under Settings > Controls; search for "Modern Arsenal" to find them together. The tester-only sound test adds K and five keys that act only while its session runs (see [docs/DEVELOPMENT.md](docs/DEVELOPMENT.md#sound-test)). The gun keys only act while a firearm is held and pass through to other mods otherwise; **Z** also works with an empty hand while you wear a sling or holster (and passes through when you wear neither), **V** only with a bayonet fitted, and Z does nothing while you man the tripod. While a gun is held, the left mouse button never breaks blocks or melees. A tenth key, "Modern Arsenal: settings dialog", is unbound by default: give it a key under Settings > Controls to open and close the settings dialog. When one of our keys shares its key with another binding (or two of ours share one), a chat warning names both once.

## Client settings

Per-player, cosmetic and ergonomic options live in `ModConfig/modernarsenal-client.json` (created on first start, never synced; camera recoil is deliberately not an option because it is server-controlled). Edit them in game with the chat command **`.maconfig`** (opens a settings dialog; it also has a hotkey, unbound by default), `.maconfig list`, `.maconfig reload` and `.maconfig set KEY VALUE`. Each tab of the dialog has a "Reset this tab to defaults" button; sliders apply at once and the file is written when you let go. Changes to the file on disk are picked up within a second. If the optional **ConfigLib** mod is installed, the same settings also appear on its settings screen.

| Option | Meaning |
|---|---|
| `AdsToggle` | Press the right mouse button once to aim instead of holding it |
| `AdsZoomStrength`, `ScopeZoomAlways` | Strength of the aiming FOV zoom (0 = no zoom, 1 = full); whether real scopes keep their full zoom anyway |
| `ScopeBoltCycleOffScope` | On (default): after a shot with a full-screen scope (M40A3, a scoped Model 70 or lever rifle) the view comes off the scope while the bolt or lever is worked, then settles back into the scope while you keep aiming. Off: the scope stays up |
| `AdsSensitivityMult`, `AdsSensitivityExponent` | Mouse sensitivity while aiming (multiplier; how strongly zoom slows the mouse, 0 to 1.5) |
| `ViewModelBob`, `ViewModelSway` | Walk bob and mouse sway/breathing of the first-person gun, 0 to 1 |
| `ViewModelFov` | Field of view used to draw the first-person gun (30 to 90; 0 or anything below 30 = default) |
| `FpArmsStyle` | Look of the first-person arms that hold the gun: `world` (default: what the world setting First-person arms says, native unless the world was made with gloved arms), `native` (blocky arms in your own skin and clothes) or `gloved` (shaped arms with fingers in field gloves). A settings file from before 0.600.0-pre.1 that held the old default `native` follows the world from now on |
| `KeepFpHands` | Keep the vanilla hands / off-hand items visible while a gun is held (switches the mod's arms off, either style) |
| `MuzzleFlashIntensity` | Muzzle flash sprite and light strength, 0 to 1 (0 = off, for photosensitivity) |
| `CameraShakeIntensity` | Camera shake of the rocket backblast, nearby blasts and the flashbang bang, 0 to 1 (0 = off). Gun recoil is not a shake and stays server-controlled |
| `WeaponVolume` | Volume of all Modern Arsenal gun sounds, 0 to 1 |
| `GunshotVolume` | Extra volume (0 to 1) of gunshots and explosions only (fire, suppressed and distant shots, grenades, rockets, flashbangs), on top of `WeaponVolume`; reloads and handling keep their level |
| `HitmarkerEnabled`, `HitmarkerVolume`, `HitmarkerScale` | Hitmarker (white X = hit, orange = headshot, large red X = kill) |
| `KillSoundEnabled/Volume`, `HeadshotSoundEnabled/Volume` | Kill confirm and headshot ding sounds |
| `HudTextFull` | Default off: the screen stays quiet (see the minimal on-screen text paragraph below). On brings back the 0.3 on-screen wording |
| `HudCorner` (0 bottom right, 1 bottom left, 2 top right, 3 top left), `HudOffsetX/Y`, `HudScale`, `HudBackground` | Ammo display placement, size and optional dark box |
| `FlashMaxOpacity`, `ReducedFlash` | Flashbang accessibility |
| `VisualSoundCues` | Off by default. On: a small click mark beside the ammo counter for 0.6 s whenever the game answers with only a sound (a jam, an empty click, a broken gun, an unavailable ammo type, an empty M203) |
| `EarRinging`, `EarRingingVolume` | Ear ringing after loud unsuppressed shots in enclosed spaces (on; volume 0 to 1, default 0.5) |
| `MuffleAudio` | Muffle the other game sounds for a moment after a strong ring or a flashbang (on) |
| `DistantGunshotSounds` | Play the distant variant of far gunshots, delayed by the speed of sound (on; the server decides whether they are sent) |
| `ImpactPuffs` | Soft puffs where bullets land, from 18 m to 700 m (on) |
| `CloseImpactEffects` | On: a bullet that strikes a block within 3 m of you throws a few fragments toward you (clods, splinters, chips and sparks, snow, splash) and adds a sharp snap to the impact sound (at most 6 impacts and 4 snaps a second) |
| `BrassSurfaceSounds` | On: ejected cases ring on stone, metal, ceramic and glass, tick on wood, thud on soil, sand and snow and plop in water; shotgun hulls clack, tock or thump by surface. At most 3 case sounds at once, thinned at high rates of fire. Off: the single old tinkle |
| `SoftSmoke` | Soft round smoke instead of the old square puffs (on; off falls back to the old quads) |
| `BarrelSmoke` | Thin smoke rising from the muzzle of a hot gun for a few seconds after sustained fire, yours and other players' (on; drawn by the soft smoke, so nothing with `SoftSmoke` off) |
| `BodyHitSoundVolume` | The quiet thud you hear when your bullet hits a body and the gore system plays no hit sound, 0 to 1 (default 0.5, 0 = off) |
| `BayonetImpactFx` | A bayonet thrust that meets a block: its thud or scrape, chips of the block and a few sparks on stone and metal (on; off: silent and without particles) |
| `GoreLevel` | 0 = off (no blood, wounds or severed parts), 1 = reduced, 2 = full (the dialog shows the name). Never exceeds what the server allows |
| `BloodOnGun`, `BulletHoles`, `ShowWoundsOnPlayers` | Blood flecks on your gun and scope after a point-blank kill; bullet holes and scorch marks on blocks (also at gore level 0); wounds on other players |
| `MaxDecalsClient`, `DecalLifetimeClient`, `GoreLodDistance` | Your own cap of decals, how long they stay (seconds) and the distance beyond which gore effects are skipped |
| `TerrainEchoes`, `MuzzleBlastDust` | Both on (since 0.520.0-pre.3): shots you hear echo from cliffs, hillsides and big structures within 300 m; the muzzle blast kicks up dust, snow, grass bits or spray near the ground and the RPG-7 throws a cloud from the ground behind you |
| `DevTools` | Developer commands (also `MA_DEV=1`); players never need it |

Minimal on-screen text: with `HudTextFull` off (the default) the game does not print messages for jams, empty or broken guns, fire modes or sprint-firing. You get sounds, a short twitch of the gun, a colored ammo counter (red: jammed, empty or broken; orange: nearly worn out, with an orange diamond under 25 % durability), a warning triangle (red when jammed or broken, yellow with a progress bar while you clear a jam), and fire-mode pips (1 semi, 3 burst, 5 auto; hidden on single-mode guns). The loaded ammo type tag (`FMJ`, `AP`, `HP`, `INC`, `SUB`, `M193`, `MATCH`, `+P`, `#4`, `BRASS`, `BUCK`, `SLUG`, `HE`, `LRN`, `SP`, `JSP`, `TIP`, `.38`, `BIRD`, `BP`) and `FMJ > AP` when another type is queued stay, and a reload shows a progress bar. The important hints still appear once each, at least 7 s apart: the first time you hold a gun (left click fires, right click aims, your reload, fire-mode, ammo-type and holster keys, and that ammo is loaded by hand or bought), your first jam, running out of ammo (it names the caliber the gun needs), the Gunsmith Bench, a rusted gun and the settings. `.arsenal tips status|reset|on|off` controls them (`.arsenal settings` opens the settings dialog). With `HudTextFull` on you get the 0.3 wording back: `RELOAD [R]`, `! JAMMED [R] to clear` (with your actual bound key), `! NO 9mm AMMO ([N]: type)`, `! BROKEN: repair at a gunsmith bench`, the fire-mode name, the ammo fallback notices and the full first-use tips (the grenade hint only shows here). `.maconfig list` always shows the full, current list of settings. The interaction help under the crosshair lists the bound keys.

## Crafting at a glance

1. **Metal parts** (smithing, iron or steel ingots): short, long and heavy barrels (heavy: steel only), small and large receivers, firing mechanism, launch tube (steel only).
2. **Wood parts** (grid): stock (2 planks + saw), grip (2 planks + leather + flax twine), lens (2 clear quartz + glass).
3. **Guns** (grid, parts laid out like the gun). Iron tier (iron parts; steel parts also work): M1911A1, TT-33, Remington 870, Winchester Model 21, Marlin 39A and S&W .357 Magnum. Steel tier: M9, MP5, UMP45, AK-47, Desert Eagle, Thompson M1928A1, MP40, PPSh-41, Lee-Enfield SMLE, Mosin-Nagant, Mauser Kar98k, SVD, SPAS-12, M4A1, SCAR-H, M1 Garand, Marlin 336, Winchester Model 70, M40A3, Barrett M82, M249, BAR, Lewis gun, RPG-7, M79 (steel launch tube, small receiver, stock, firing mechanism and a plank).
4. **Ammunition** (0.510): there is **no recipe for a finished cartridge**. Every round is a case + primer + powder + bullet put together in a press (see [Handloading](#handloading-reloading-spent-cases)), with the powder following the load's real charge. New cases come from a smithed **case die** and brass ingots; the rimfire .22 LR is made whole in the **.22 LR rimfire die** (brass bits, priming compound, powder, lead), and the steel-cased military 7.62x39 (and its AP and API-T) in the 7.62x39 die from an iron or steel ingot. Special rounds use the same cases with another bullet row: AP a steel core (steel bits), HP and match their own bullet, incendiary sulfur, the 12 gauge slug, #4 buck and birdshot their own shot. The RPG rocket still needs iron, steel and 4 blasting powder. **40 mm rounds**: 2 M406 HE grenades from 2 blasting powder, an iron ingot and a brass ingot; 3 M576 buckshot rounds from 2 blasting powder, a lead ingot and a brass ingot. They cannot be reloaded. Every recipe is in the handbook entry of its round.
5. **Attachments, grenades, Gunsmith Bench and Gun Repair Kit** from planks, iron, steel and copper ingots, lenses, glass, flax twine and fat. The **6Kh2 bayonet** is 2 steel ingots and a plank, the **M9 bayonet** 2 steel ingots and a gun grip, the **S84/98 bayonet** 2 steel ingots, a plank and an iron ingot, the **Pattern 1907 bayonet** 3 steel ingots and a plank, the **Mosin spike bayonet** 2 steel ingots and an iron ingot, the **M203** a steel launch tube, a steel firing mechanism and a steel ingot, and the Thompson's **50-round drum** 4 steel ingots around a steel firing mechanism.
6. **Slings, holsters and the tripod**: Leather Rifle Sling (3 leather, flax twine, nails and strips), Leather Holster (2 leather, flax twine, nails and strips) and the **M192 Tripod** (a steel firing mechanism, a steel plate and 3 steel ingots).
7. **Handloading** (see below): crude or iron press, mould, case dies, priming compound, primers, black or blasting powder, lead and jacket metal.

### The guns

| Gun | Type | Caliber | Tier | Damage (standard load, muzzle) | RPM | Mag | Hitscan falloff / range | Headshot | Noise |
|---|---|---|---|---|---|---|---|---|---|
| M1911A1 | Pistol | .45 ACP | iron | 6 | 400 | 7 | 20 / 50 | x1.6 | 32 |
| TT-33 | Pistol | 7.62x25 Tokarev | iron | 5 | 400 | 8 | 26 / 58 | x1.6 | 36 |
| M9 Beretta | Pistol | 9mm | steel | 5 | 450 | 15 | 20 / 50 | x1.6 | 32 |
| Desert Eagle | Pistol | .50 AE | steel | 14 | 170 | 7 | 30 / 70 | x1.7 | 44 |
| S&W .357 Magnum | Revolver | .357 Magnum | iron | 7.8 | 160 | 6 | 28 / 65 | x1.7 | 40 |
| MP5 | SMG | 9mm | steel | 5 | 800 | 30 | 25 / 55 | x1.5 | 40 |
| UMP45 | SMG | .45 ACP | steel | 5.8 | 600 | 25 | 25 / 55 | x1.5 | 40 |
| Thompson M1928A1 | SMG | .45 ACP | steel | 6 | 650 | 20 | 25 / 55 | x1.5 | 40 |
| MP40 | SMG (auto only) | 9mm | steel | 5.1 | 500 | 32 | 25 / 55 | x1.5 | 40 |
| PPSh-41 | SMG | 7.62x25 Tokarev | steel | 5.9 | 1000 | 71 (drum) | 30 / 65 | x1.5 | 44 |
| M4A1 | Rifle | 5.56x45 | steel | 6.5 | 800 | 30 | 50 / 110 | x1.6 | 40 |
| AK-47 | Rifle | 7.62x39 | steel | 8.5 | 600 | 30 | 45 / 100 | x1.6 | 40 |
| SCAR-H | Battle rifle | 7.62x51 | steel | 9.5 | 550 | 20 | 60 / 130 | x1.6 | 40 |
| M1 Garand | Battle rifle | .30-06 | steel | 10.5 | 300 | 8 (en-bloc clip) | 60 / 135 | x1.6 | 46 |
| Lee-Enfield SMLE Mk III* | Battle rifle (bolt) | .303 British | steel | 15 | 60 | 10 (two 5-round chargers) | 80 / 180 | x2.2 | 52 |
| Mosin-Nagant M91/30 | Battle rifle (bolt) | 7.62x54R | steel | 16.3 | 50 | 5 (one stripper clip) | 85 / 190 | x2.2 | 54 |
| Mauser Kar98k | Battle rifle (bolt) | 7.92x57 Mauser | steel | 16.5 | 50 | 5 (5-round stripper clip) | 85 / 185 | x2.2 | 54 |
| Marlin 39A | Hunting rifle (lever) | .22 LR | iron | 3.6 | 130 | 19 | 25 / 60 | x2 | 24 |
| Marlin 336 | Hunting rifle (lever) | .30-30 | steel | 9 | 90 | 6 | 50 / 110 | x1.8 | 44 |
| Winchester Model 70 | Hunting rifle (bolt) | .30-06 | steel | 17 | 45 | 5 | 90 / 190 | x2.4 | 52 |
| Remington 870 | Shotgun | 12 gauge | iron | 28 per shell (9 x 3.1) | 70 | 6 | 8 / 25 | x1.3 | 48 |
| SPAS-12 | Shotgun | 12 gauge | steel | 25.6 per shell (9 x 2.8) | 140 | 8 | 8 / 25 | x1.3 | 52 |
| Winchester Model 21 | Shotgun (side-by-side) | 12 gauge | iron | 28 per shell (9 x 3.1) | 180 | 2 | 8 / 25 | x1.3 | 48 |
| Sawn-Off Winchester 21 | Shotgun (cut down at the bench) | 12 gauge | - | 28 per shell (9 x 3.1), very wide | 180 | 2 | 4 / 14 | x1.3 | 56 |
| M40A3 | Sniper | 7.62x51 | steel | 17 | 40 | 5 | 150 / 220 | x2.5 | 60 |
| SVD Dragunov | Sniper (semi-auto, fixed PSO-1) | 7.62x54R | steel | 10.4 | 120 | 10 | 130 / 200 | x2.2 | 58 |
| Barrett M82 | Sniper | .50 BMG | steel | 45 | 60 | 5 | 200 / 280 | x2 | 90 |
| M249 SAW | LMG | 5.56x45 | steel | 6 | 700 | 100 | 55 / 120 | x1.4 | 64 |
| Browning Automatic Rifle | LMG | .30-06 | steel | 10 | 550 | 20 | 55 / 125 | x1.4 | 64 |
| Lewis Gun | LMG (pan magazine) | .303 British | steel | 9.5 | 550 | 47 | 55 / 130 | x1.4 | 64 |
| MG 42 | LMG (belt, auto only) | 7.92x57 Mauser | steel | 9.5 | 1200 | 50 | 55 / 130 | x1.4 | 68 |
| RPG-7 | Launcher | PG-7V rocket | steel | 40 + 30 blast | 30 | 1 | - | - | 64 |
| M79 | Grenade launcher | 40x46mm | steel | 6 + 26 blast (M406 HE) | 60 | 1 | - | - | 36 |

Damage is in hit points (a player has 15, a drifter 12), for the gun's standard load at the muzzle. The 40 mm HE grenade (M79, or the M203 on the M4A1) does 6 on contact plus a 26 point blast at the centre, 5 blocks of injury radius and a 1.5 block crater; it only arms after 14 to 27 m (`Launchers.ArmingMinM` / `ArmingMaxM`), and a round that lands closer breaks harmlessly. M576 buckshot is 20 pellets of about 1.1 damage each, always aimed for 25 m whatever the leaf says. In the default realistic mode it follows the energy the bullet still carries, so it falls with distance (see [How shots work](#how-shots-work)), and other loads differ by their own energy and bullet type.

**Shotguns**: a shell carries the same total damage as the old 8-pellet shot, divided over the real pellets of the load. 00 buck is 9 pellets (R870 and Winchester 21 3.1 each, SPAS-12 2.8 each), #4 buck 27 smaller pellets (about 1.2 and 1.1 each, roughly 32 and 30 per shell), and a slug is one projectile (about 26 and 24). Pellets scatter in a real choke pattern (SPAS-12 cylinder bore, R870 modified choke; #4 about 15 % wider), separate from your aiming error. In hitscan mode shells fire 8 pellets of the damage listed in the table.

**Falloff / range** is meaningful in hitscan mode only: damage starts to fall off at the first number and nothing is hit beyond the second (blocks). In realistic mode there is no range setting: the bullet's real flight is the range, and it ends when it hits something, loses its energy or leaves the loaded terrain. Snipers have integral scopes. The M79 and M203 are lobbed: the leaf sight (PageUp / PageDown, 50 to 350 m in 25 m steps) sets the elevation of the HE round, and the crosshair marks where the grenade lands at that range on level ground. The AK-47 (reliability 0.5) jams the most; the Barrett, SPAS-12, Desert Eagle and M249 are a little unreliable too, the Thompson and the BAR slightly.

## How shots work

In realistic mode (`BallisticsMode`, the default) every shot is flown by the server and predicted by your client:

- **Flight**: real muzzle velocity (from the gun's barrel length; a suppressor lowers it a little), gravity and air drag, 1 block = 1 m. Bullets arrive after their real flight time (about 0.4 s to 300 m with the M40A3), so lead moving targets. A bullet ends when it hits something, drops below about 45 m/s, flies 1500 m or 8 s, or reaches unloaded chunks (about 380 m in singleplayer, a server's view distance otherwise).
- **Zeroing**: iron sights are zeroed at 100 m (pistols and shotguns 25 m), red dots at 50 m. ACOGs and scopes are dialled with **PageUp** / **PageDown** from 100 to 600 m (the Barrett's scope to 1000 m); the zero is shown next to the ammo counter while you aim and is stored per gun. Closer than the zero the bullet is a little low (the sights sit above the barrel), farther it drops.
- **Wind**: the world wind at the shooter drifts bullets sideways by up to 6 m/s of wind, constant for one shot and noticeable only at long range (`BallisticWind`).
- **Damage**: the energy the bullet still carries sets the damage; at short range it is the table value. Rifle rounds keep about 99 % at 10 m, 94 % at 50 m and 77 % at 200 m; 9mm 97 / 88 / 70 %; 00 buck 92 / 72 / 44 %. Bullet construction adjusts it (hollow point x1.25, match and incendiary x1.1, armor-piercing x0.85, slug x0.7). Headshots, armor tiers and the multipliers in the config apply as before.
- **Penetration**: a bullet loses energy in everything it passes. Leaves, cloth, snow, glass, planks and other wood let rounds through; soil, gravel and sand stop most within a block; brick, stone, ore and metal stop everything, even AP. Every rifle passes a plank block or a glass pane; a round that cannot get through a pane stops at it and leaves it intact (12 gauge birdshot never breaks a window, M576 buckshot only close to the muzzle); a 9mm passes glass but rarely a plank block (never from the M9); a .45 ACP does not pass planks; a .50 BMG passes about 8 plank blocks or 5 logs; buckshot stops in planks. Rifles and the .50 BMG can pass through a body into the next target; pistols, buckshot and hollow points never do. Rounds never hit creatures behind a wall.
- **Ricochet**: a shallow hit on stone, ore (about 12 degrees), brick (10), metal (18) or ice (8) can glance off with sparks and a whine; the shallower the angle, the likelier. The bullet keeps 45 to 85 % of its speed, and ricochets come off blocks only (at most 2 per bullet).
- **Precise hits** (`PreciseHits`, `HitForgiveness` 0.08): vanilla hitboxes are upright boxes, often far bigger than the creature (the polar bear's is 2.9 blocks tall). A hit must strike the creature's model in its current pose, within `HitForgiveness` blocks; misses fly on to whatever is behind. Headshots are hits on the head part. Creatures whose model cannot be used keep their hitbox. Admins can compare the two with `/arsenal hittest [grid] [look|self]` (`controlserver`): it reports, for the creature you look at, how many box hits the model accepts or rejects and how headshots differ.
- **Sound**: supersonic rounds crack past your ear, subsonic ones whiz; ricochets whine. Subsonic ammunition from a suppressed gun is very quiet. See [Hearing and sound](#hearing-and-sound) for ear ringing and distant gunfire.
- **Bipods** (BAR, Lewis gun, M249; `EnableBipods`): the legs stand when you aim while standing still and a solid top lies under the hinge within the reach of the legs: standing, a ledge about chest high (1.25 to 1.55 m: a block and a slab, a wall with the floor half a block lower); crouched, a wall one block high, a hill crest or a rise in front of you, also while aiming a little down. Looking more than 25 degrees up (35 down crouched), something above the hinge, a jump, a step, sprinting or letting go of the aim folds them (a reload keeps them up). Deployed: `BipodRecoilMult` 0.4, `BipodSwayMult` 0.3 and `BipodSpreadMult` 0.7 (the bipod replaces the crouch bonus while deployed: the better of the two counts, they do not multiply). The server decides and other players see the legs; your own legs unfold the moment you crouch and follow the server if it disagrees. The tripod wins: a manned M249 never uses its bipod.
- **Barrel smoke** (client setting `BarrelSmoke`): every round warms the barrel by its powder charge over the barrel's weight, and the warmth falls off exponentially (about a minute for an LMG; the Lewis gun's cooling jacket takes 40 % less). After sustained fire the muzzle smokes for 2 to 9 seconds, longer the hotter: a 30-round magazine from a rifle gives a thin wisp, a long M249 belt a lasting trail. It is client-side scenery only: the rate of fire and the jam chance never change with heat, and there is no server option.
- **Crouching** (`CrouchSpreadMult`, default 0.7): while you sneak on the ground your hip and aimed spread and the gun's sway are multiplied by it; crouch-walking keeps half of that bonus (about 0.85). Standing, in the air and the recoil bloom are unchanged, and the shotgun pattern (the choke) is not narrowed. On the tripod the mount replaces the stance.
- **Near misses**: a bullet that passes within about 1.5 blocks of a creature without hitting it startles it (`NearMissStartles`): prey flees, a hostile creature turns towards you, even when your gun is suppressed.
- **Reading your shots**: a miss shows as a puff where the bullet lands, a hit on a body gives a thud and a puff on the body. The hit tick, kill and headshot sounds come from the server, so a bullet that passed over an animal's back (a puff behind it) has missed.

### Hearing and sound

- **Ear ringing**: a loud unsuppressed shot (yours, or another player's within 6 blocks) in an enclosed space rings your ears and briefly muffles the other game sounds. Only the first couple of shots do: the first rings fully, the second about half, the third not at all, and about 50 s without loud shots (25 s for half) makes the next one ring fresh. Pistols ring least, the Barrett and the RPG most. Suppressed shots never ring. Client options `EarRinging`, `EarRingingVolume`, `MuffleAudio`.
- **Enclosed noise**: sound carries further in caves, tunnels and small rooms: the noise radius of an unsuppressed shot is multiplied by up to `EnclosedNoiseMult` (default 1.4) there.
- **Distant gunfire**: listeners beyond about 85 % of a gun's sound range hear a distant variant (pistols and SMGs a dull pop, rifles, shotguns and the LMG a rolling crack, the Barrett and the launchers a deep boom) and the audible range grows by `DistantRangeMult` (default 2.5, at most 320 blocks). The sound arrives after the speed of sound (343 m/s) when `SpeedOfSoundDelay` is on. Suppressed shots have no distant variant.
- **The world reacts** (client settings `TerrainEchoes`, `MuzzleBlastDust`, both on by default): shots you hear echo back from cliffs, hillsides, big structures and plank or log walls within 300 m, each echo following the shot you hear by its longer path at the speed of sound and always quieter than it (a valley gives several, an open plain none, a forest a short diffuse tail; suppressed shots barely echo, caves have their own reverb and no terrain echo). With the muzzle close to the ground (crouched, from a ledge, over snow or water) the blast kicks up dust, snow, grass bits or spray, more for a Barrett or the M249 than a .22, less with a suppressor; the RPG-7 also throws a cloud from the ground behind you.
- **Prey and noise**: with `NoiseScaresAnimals` the same noise sweep that draws hostile creatures makes prey animals flee. Fish, traders and villagers never flee.


## Ammo types and armor

Every load is modelled on a real cartridge, with its real bullet weight, velocity and ballistic coefficient. Each caliber has a standard round (**FMJ**; buckshot for the 12 gauge) and, where it makes sense, other types. [docs/HANDBOOK_TABLES.md](docs/HANDBOOK_TABLES.md) has drop and energy tables for every load.

| Type (tag) | What it is |
|---|---|
| FMJ | The standard round: 9mm and .45 ACP ball, .50 AE FMJ, 5.56 **M855**, 7.62x39 **M43** (steel-cased), 7.62x51 **M80**, .30-06 **M2 ball**, .50 BMG **M33**; 00 buckshot for the 12 gauge. The hunting calibers have their own standard: .22 LR 40 gr round nose (**LRN**), .30-30 150 gr soft point (**SP**), .357 Magnum 158 gr jacketed soft point (**JSP**) |
| AP | Armor-piercing: higher armor tier, 0.85x damage to flesh, 1.15x against armored targets. 9mm 7N21, 5.56 **M995**, 7.62x39 BP, 7.62x51 **M993**, .50 BMG **M2 AP**, .50 AE (a stand-in). Steel ingot, plus brass for 9mm and .50 AE |
| HP | Hollow point: 1.25x damage to flesh, a lower tier and 0.75x against armored targets, never passes through a second target. Extra lead. For the .30-06 it is the 180 gr soft point hunting load |
| INC | Incendiary: 1.1x damage and sets the target on fire. Sulfur. The incendiary rounds double as **tracers**: they glow red, or green for the Russian 7.62x39 API-T (BZT), orange for the 12 gauge dragon's breath, and follow the true arc. M20 APIT is the real .50 BMG one; the 5.56 and 7.62x51 versions are stand-ins |
| SUB | 9mm 147 gr **subsonic**: below the speed of sound, so quiet when suppressed, with less reach |
| M193 | 5.56 55 gr **M193**: faster and flatter than M855, but lighter |
| MATCH | 5.56 77 gr **OTM (Mk 262)** and 7.62x51 175 gr **M118LR**: high ballistic coefficient, tighter spread, built for range |
| +P | .45 ACP 230 gr **+P**: an overpressure load with more velocity |
| BRASS | 7.62x39 124 gr brass-cased: the commercial load that, unlike the steel-cased military round, can be reloaded |
| #4 | 12 gauge **#4 buck**: 27 smaller pellets instead of 9, in a pattern about 15 % wider |
| SLUG | 12 gauge **Foster slug**: one projectile, high damage, 2.2x range, tight spread |
| BIRD | 12 gauge **#7.5 birdshot** (394 real pellets, simulated as 24 representative ones): small game to about 25 m; a hare at 20 m dies, a deer takes about a fifth of its health. A pellet hit that does under 0.05 HP gives no hit marker, sound or reaction, and the simulated pellets stop at about 80 m |
| TIP | .30-30 160 gr **polymer tip** (FTX): flatter and harder hitting than the round-nose soft point, still safe in a tube magazine |
| .38 | **.38 Special** 158 gr lead round nose in the .357 revolver: milder, cheaper, its own case |
| BP | **Black powder** (0.510): the caliber's standard round (the brass-cased one for 7.62x39) loaded with black powder instead of blasting powder, for every reloadable caliber and the .22 LR. 15 % less muzzle velocity in pistol calibers and the .22 LR (about **0.82x** the damage), 30 % less in rifle calibers (about **0.65x**), 10 % in 12 gauge (about 0.81x), more drop, and a thick cloud of muzzle smoke |
| (rocket) | The RPG-7's PG-7V, a single HEAT type |
| HE / BUCK (40 mm) | The M79 and M203 take the **M406 HE** grenade (the standard round: contact hit plus blast, arms after 14 to 27 m) and **M576 buckshot** (20 pellets, effective to about 30 m, always aimed for 25 m). Both are craft-only and cannot be reloaded; **N** picks the next one |

In realistic mode a load's damage comes from its own energy plus the bullet construction (see [How shots work](#how-shots-work)); the multipliers above still describe AP and HP against armor. A few loads have no real-world equivalent (5.56 and 7.62x51 incendiary, .50 AE armor-piercing, dragon's breath) and are marked as estimates in the data files.

Vanilla armor reduces a hit by comparing the **tier of the round** with the armor's protection tier (0 to 4 in vanilla): every tier above its own makes the armor protect less and wear faster. The tier of each round (subsonic, M193, match, +P, brass-cased and #4 loads have their caliber's standard tier):

| Caliber (guns) | Standard (FMJ) tier | AP | HP | Incendiary | Other |
|---|---|---|---|---|---|
| 9mm (M9, MP5) | 2 | 3 | 1 | - | |
| .45 ACP (M1911A1, UMP45, Thompson) | 2 | - | 1 | - | |
| .50 AE (Desert Eagle) | 3 | 4 | 2 | - | |
| 5.56 (M4A1, M249) | 3 | 4 | 2 | 3 | |
| 7.62x39 (AK-47) | 3 | 4 | 2 | 3 | |
| 7.62x51 (SCAR-H, M40A3) | 4 | 6 | 3 | 4 | |
| .22 LR (Marlin 39A) | 1 | - | 0 | - | Subsonic: tier 1 |
| .30-30 (Marlin 336) | 3 (soft point) | - | - | - | Polymer tip: tier 3 |
| .30-06 (Model 70, M1 Garand, BAR) | 4 | 5 | 3 (180 gr soft point) | - | |
| .303 British (SMLE, Lewis gun) | 4 | 5 | 3 (180 gr soft point) | - | |
| 7.92x57mm Mauser (Kar98k) | 4 | 5 | 3 (170 gr soft point) | - | |
| .357 Magnum (S&W) | 3 (JSP) | - | 2 | - | .38 Special: tier 2 |
| .50 BMG (Barrett) | 5 | 6 | - | 5 | |
| 12 gauge (R870, SPAS-12, Winchester 21) | 1 (buckshot) | - | - | 1 (dragon's breath) | Slug: tier 3; birdshot: tier 0 |
| Rocket (RPG-7) | - | - | - | - | single HEAT type |
| 40 mm (M79, M203) | - | - | - | - | HE grenade (blast) and M576 buckshot |

The gun remembers the selected type. **N** selects the next type you carry for that caliber and takes effect on the next reload (the rounds in the gun keep their type; reloading with another type returns them to your inventory, which is also a full reload time). If the selected type runs out, an empty gun falls back to the next type you carry (the type tag on the ammo display shows the result; with `HudTextFull` a notice appears too). The ammo panel shows the loaded type and `FMJ > AP` when another type is queued; tooltips list the load, its velocity and energy, and what a type changes. Older stacks of `ammo-<caliber>` are the standard round and stay valid.

## Corroded rounds

Every loose round in the ruins is a **corroded round** (`ammocorroded-<caliber>`, one item for each of 16 calibers): the loot vessels, the rounds that come with a rusted gun or part, and the chests and crates. They fit the same guns, are their own ammo type (the ammo type key selects them, tag **OLD**), hit about 10 percent softer and misfire about 15 percent of the time (`CorrodedMisfireChance`): the round is lost and the gun jams, so press the reload key to clear it. With `EnableAmmoTypes` off they are inert and the ruins drop plain rounds instead. **Pull-down:** a corroded round and a knife in the crafting grid give its components back, never a new cartridge: lead bits (by bullet weight) and a worn case (a worn hull for the 12 gauge) to reload; four .22 LR give one lead bit and their four spent rimfire cases (not reloadable, they melt down to brass); the steel-cased 7.62x39mm gives lead plus an iron scrap bit. The powder and primer are spoiled and do not come back. Handbook page "Corroded rounds".

## Handloading (reloading spent cases)

There is no grid recipe for a finished cartridge (0.510): every round is loaded by hand, so ammunition is scarce at first and gets easier with each tech age. Every shot (except the RPG-7 and the 40 mm launchers) leaves a spent case. The server recovers it with an 80% chance and puts it in your bags (then the hotbar; dropped at your feet when both are full). Special rounds give the case of their caliber; the .22 LR leaves a rimfire case that cannot be reloaded but melts down to brass. Ruin loot vessels sometimes hold old brass, and traders buy spent 9mm, 5.56 and 12 gauge cases for a little. Reloading saves the brass, not the powder.

- **Copper age**: the **Crude Reloading Press** (3 copper or bronze ingots + a stick + 3 planks, no anvil part) loads **5 rounds** per craft (**10 rounds** for 9mm, .45 ACP, .50 AE, .357 and .38 Special), crushes about one case in ten (the recipe takes more cases than rounds, see the table) and lasts about 25 crafts. **Black Powder**: 3 saltpeter + sulfur powder + charcoal = 4; it replaces blasting powder one for one and makes the black powder (BP) round.
- **Iron age**: the **Reloading Press** (3 iron or steel ingots + a firing mechanism + 3 planks; a full batch, 400 crafts) and the **case dies**: one per caliber, smithed on the anvil from an iron or steel ingot (300 batches; the .357 die also draws .38 Special). A die and **brass ingots** draw new once-fired cases, by the real brass weight of the case (about 80 % of the metal ends up in the cases: 40 9mm or 12 .30-06 cases per ingot, 11 .50 BMG cases from 4 ingots; table below). The 12 gauge hull die takes 2 brass bits and a parchment for 8 hulls. The **.22 LR rimfire die** makes 60 new .22 LR rounds from 5 brass bits, 3 priming compound, 1 powder and 16 lead bits with the mould.
- **Bullet Mould** (2 copper, brass or iron ingots + 2 sticks). The presses, the mould and the dies are tools, worn by one point per craft.
- **Melting brass**: tired cases and spent .22 LR cases melt down to brass in a crucible (920 °C, a charcoal fire). You never get more brass back than drawing them cost (90 % of the case's brass comes back; per ingot: 56 tired 9mm cases, 4 tired .50 BMG cases, 334 .22 LR cases).
- **Priming Compound**: cinnabar ore + saltpeter + sulfur powder = 4 (without cinnabar: 2 saltpeter + sulfur powder + charcoal = 2).
- **Primers**: a metal bit (chisel + ingot = 20 bits) + priming compound; **six sizes**, each for its own cases, one per reloaded round:

<!-- PRIMER-TABLE-START -->
| Primer | Used for | Yield | Metal bits per recipe |
|---|---|---|---|
| Small Pistol Primers | 9mm, .357 Magnum, 7.62x25mm Tokarev | 16 | 1 copper or brass |
| Small Rifle Primers | 5.56x45mm | 16 | 2 copper or brass |
| Large Pistol Primers | .45 ACP, .50 AE | 12 | 1 copper or brass |
| Large Rifle Primers | 7.62x39mm, 7.62x51mm, .30-30, .30-06, .303 British, 7.62x54mmR, 7.92x57mm Mauser | 12 | 2 copper or brass |
| Shotshell Primers | 12 gauge | 8 | 1 brass |
| .50 BMG Primers | .50 BMG | 6 | 2 brass |
<!-- PRIMER-TABLE-END -->

- **Real charges**: every load uses its real powder charge from reloading manuals. **1 blasting powder = 100 grains**; a batch needs its total charge, rounded to whole units (a 9mm round is about 4 grains, a .50 BMG round 236). Bullets are made from metal bits, **1 bit = 150 grains**: **lead** follows the bullet weight, a **jacket** needs copper or brass bits, and the armor-piercing loads, which have a steel core, need **core** bits. Incendiary loads take sulfur, shotshells flax fibers as wads. The charges are typical mid-range figures from the cited manuals: a measure of cost, not load advice.
- **Case wear**: a recovered case is **once-fired**; each reload and shot moves it on average towards **worn**, then **tired**, and a tired case is eventually **scrap**. Each tier is its own item (cases of one tier stack together), and rounds you reload remember the tier. The worse the case, the more of a batch splits at the press and is lost.

<!-- WEAR-TABLE-START -->
| Caliber | Case life | Reloads per tier (once-fired / worn / tired) | Split at the press | Rounds per batch (once-fired / worn / tired) | Crude press: cases per batch (5 rounds, 10 for pistols) | New cases per die batch | Primer |
|---|---|---|---|---|---|---|---|
| 9mm | about 10 | 3 / 4 / 3 | 3% / 8% / 20% | 29 / 27 / 24 of 30 | 11 / 12 / 14 | 40 from 1 brass ingot | small pistol |
| .45 ACP | about 10 | 3 / 4 / 3 | 3% / 8% / 20% | 19 / 18 / 16 of 20 | 11 / 12 / 14 | 26 from 1 brass ingot | large pistol |
| .50 AE | about 8 | 2 / 3 / 3 | 4% / 10% / 22% | 19 / 18 / 15 of 20 | 12 / 12 / 14 | 14 from 1 brass ingot | large pistol |
| 5.56x45mm | about 5 | 2 / 2 / 1 | 5% / 12% / 28% | 19 / 17 / 14 of 20 | 6 / 6 / 8 | 25 from 1 brass ingot | small rifle |
| 7.62x39mm | about 5 | 2 / 2 / 1 | 5% / 12% / 28% | 19 / 17 / 14 of 20 | 6 / 6 / 8 | 21 from 1 brass ingot | large rifle |
| 7.62x51mm | about 6 | 2 / 2 / 2 | 4% / 10% / 25% | 19 / 18 / 15 of 20 | 6 / 6 / 7 | 14 from 1 brass ingot | large rifle |
| 12 gauge | about 4 | 1 / 2 / 1 | 6% / 15% / 35% | 9 / 8 / 6 of 10 | 6 / 7 / 9 | 8 from 2 brass bits + 1 parchment | shotshell |
| .50 BMG | about 10 | 3 / 4 / 3 | 3% / 8% / 18% | 9 / 9 / 8 of 10 | 6 / 6 / 7 | 11 from 4 brass ingots | .50 BMG |
| .30-30 | about 6 | 2 / 2 / 2 | 4% / 10% / 25% | 19 / 18 / 15 of 20 | 6 / 6 / 7 | 20 from 1 brass ingot | large rifle |
| .30-06 | about 6 | 2 / 2 / 2 | 4% / 10% / 25% | 19 / 18 / 15 of 20 | 6 / 6 / 7 | 12 from 1 brass ingot | large rifle |
| .357 Magnum | about 10 | 3 / 4 / 3 | 3% / 8% / 20% | 29 / 27 / 24 of 30 | 11 / 12 / 14 | 30 from 1 brass ingot | small pistol |
| .303 British | about 4 | 1 / 2 / 1 | 5% / 12% / 28% | 19 / 17 / 14 of 20 | 6 / 6 / 8 | 12 from 1 brass ingot | large rifle |
| 7.62x25mm Tokarev | about 6 | 2 / 2 / 2 | 4% / 10% / 24% | 28 / 27 / 22 of 30 | 12 / 12 / 15 | 33 from 1 brass ingot | small pistol |
| 7.62x54mmR | about 5 | 2 / 2 / 1 | 5% / 12% / 28% | 19 / 17 / 14 of 20 | 6 / 6 / 8 | 12 from 1 brass ingot | large rifle |
| 7.92x57mm Mauser | about 6 | 2 / 2 / 2 | 4% / 10% / 25% | 19 / 18 / 15 of 20 | 6 / 6 / 7 | 12 from 1 brass ingot | large rifle |
<!-- WEAR-TABLE-END -->

- **Steel-cased 7.62x39 cannot be reloaded**: the military round (M43), its AP (BP) and its API-T tracer are Berdan-primed in steel cases and leave scrap. New ones are drawn and loaded in one craft in the 7.62x39 die from an iron or steel ingot (21 rounds). The brass-cased 7.62x39 and its hollow point can be reloaded.
- **Recipe layout** (grid, press and mould as tools): cases, primers and the press in the top row; powder (blasting or black), lead bits and the mould in the middle row; the bullet row at the bottom (jacket, core, sulfur or wad, different for every load so each recipe is unique). The table gives the iron press batch for once-fired cases; worn and tired cases give fewer rounds, the crude press always 5 (see above).

All 74 loads (58 real loads and 16 black powder handloads), with the batch that reloads them in the iron press:

<!-- LOADS-TABLE-START -->
| Caliber | Load (tag) | Bullet | Velocity | Energy | Tracer | Reload batch from once-fired cases |
|---|---|---|---|---|---|---|
| 9mm | 124 gr FMJ (FMJ) | 124 gr | 351 m/s | 494 J |  | 30 cases, 29 primers, 1 powder (3.7 gr/round), 21 lead, 4 jacket = 29 rounds |
| 9mm | 124 gr JHP (HP) | 124 gr | 351 m/s | 494 J |  | 30 cases, 29 primers, 1 powder (3.7 gr/round), 21 lead, 4 jacket = 29 rounds |
| 9mm | 5.2 g steel-core AP (7N21) (AP) | 80.2 gr | 460 m/s | 550 J |  | 30 cases, 29 primers, 1 powder (4 gr/round), 4 lead, 5 jacket, 8 core = 29 rounds |
| 9mm | 147 gr FMJ subsonic (SUB) | 147 gr | 305 m/s | 443 J |  | 30 cases, 29 primers, 1 powder (3.8 gr/round), 25 lead, 5 jacket = 29 rounds |
| 9mm | 124 gr FMJ, black powder (BP) | 124 gr | 298 m/s | 357 J |  | 30 cases, 29 primers, 1 powder (3.7 gr/round), 21 lead, 4 jacket = 29 rounds (black powder) |
| .45 ACP | 230 gr FMJ (FMJ) | 230 gr | 271 m/s | 548 J |  | 20 cases, 19 primers, 1 powder (4.2 gr/round), 25 lead, 5 jacket = 19 rounds |
| .45 ACP | 230 gr JHP (HP) | 230 gr | 271 m/s | 548 J |  | 20 cases, 19 primers, 1 powder (4.2 gr/round), 25 lead, 5 jacket = 19 rounds |
| .45 ACP | 230 gr FMJ +P (+P) | 230 gr | 290 m/s | 625 J |  | 20 cases, 19 primers, 1 powder (7.2 gr/round), 25 lead, 5 jacket = 19 rounds |
| .45 ACP | 230 gr FMJ, black powder (BP) | 230 gr | 231 m/s | 396 J |  | 20 cases, 19 primers, 1 powder (4.2 gr/round), 25 lead, 5 jacket = 19 rounds (black powder) |
| .50 AE | 300 gr FMJ (FMJ) | 300 gr | 482 m/s | 2254 J |  | 20 cases, 19 primers, 6 powder (34 gr/round), 33 lead, 6 jacket = 19 rounds |
| .50 AE | 300 gr JHP (HP) | 300 gr | 450 m/s | 1965 J |  | 20 cases, 19 primers, 6 powder (34 gr/round), 33 lead, 6 jacket = 19 rounds |
| .50 AE | 300 gr steel-core AP (stand-in) (AP) | 300 gr | 412 m/s | 1646 J |  | 20 cases, 19 primers, 6 powder (33 gr/round), 13 lead, 7 jacket, 19 core = 19 rounds |
| .50 AE | 300 gr FMJ, black powder (BP) | 300 gr | 409 m/s | 1629 J |  | 20 cases, 19 primers, 6 powder (34 gr/round), 33 lead, 6 jacket = 19 rounds (black powder) |
| 5.56x45mm | 62 gr M855 FMJ-SS (FMJ) | 62 gr | 921 m/s | 1702 J |  | 20 cases, 19 primers, 5 powder (24 gr/round), 4 lead, 3 jacket = 19 rounds |
| 5.56x45mm | 55 gr M193 FMJ (M193) | 55 gr | 965 m/s | 1658 J |  | 20 cases, 19 primers, 5 powder (24 gr/round), 6 lead, 2 jacket = 19 rounds |
| 5.56x45mm | 77 gr OTM (Mk 262) (MATCH) | 77 gr | 799 m/s | 1591 J |  | 20 cases, 19 primers, 4 powder (23 gr/round), 9 lead, 2 jacket = 19 rounds |
| 5.56x45mm | 55 gr BTHP (HP) | 55 gr | 951 m/s | 1611 J |  | 20 cases, 19 primers, 5 powder (24 gr/round), 6 lead, 2 jacket = 19 rounds |
| 5.56x45mm | 52 gr M995 AP (AP) | 52 gr | 1030 m/s | 1787 J |  | 20 cases, 19 primers, 5 powder (26 gr/round), 1 lead, 2 jacket, 5 core = 19 rounds |
| 5.56x45mm | 55 gr incendiary (stand-in) (INC) | 55 gr | 965 m/s | 1658 J | red | 20 cases, 19 primers, 5 powder (24 gr/round), 4 lead, 2 jacket, 4 sulfur = 19 rounds |
| 5.56x45mm | 62 gr M855 FMJ-SS, black powder (BP) | 62 gr | 644 m/s | 834 J |  | 20 cases, 19 primers, 5 powder (24 gr/round), 4 lead, 3 jacket = 19 rounds (black powder) |
| 7.62x39mm | 123 gr FMJ steel-cased (M43) (FMJ) | 123 gr | 710 m/s | 2009 J |  | steel case, not reloadable: 21 per iron or steel ingot in the 7.62x39 die |
| 7.62x39mm | 124 gr FMJ brass-cased (BRASS) | 124 gr | 714 m/s | 2047 J |  | 20 cases, 19 primers, 5 powder (24.5 gr/round), 13 lead, 4 jacket = 19 rounds |
| 7.62x39mm | 123 gr JHP/SP brass-cased (HP) | 123 gr | 692 m/s | 1909 J |  | 20 cases, 19 primers, 5 powder (24.5 gr/round), 13 lead, 3 jacket = 19 rounds |
| 7.62x39mm | 123 gr steel-core AP (BP) (AP) | 123 gr | 710 m/s | 2009 J |  | steel case, not reloadable: 21 per iron or steel ingot in the 7.62x39 die |
| 7.62x39mm | 122 gr API-T (BZT) (INC) | 122 gr | 710 m/s | 1993 J | green | steel case, not reloadable: 21 per iron or steel ingot in the 7.62x39 die |
| 7.62x39mm | 124 gr FMJ brass-cased, black powder (BP) | 124 gr | 500 m/s | 1003 J |  | 20 cases, 19 primers, 5 powder (24.5 gr/round), 13 lead, 4 jacket = 19 rounds (black powder) |
| 7.62x51mm | 147 gr M80 FMJ (FMJ) | 147 gr | 838 m/s | 3346 J |  | 20 cases, 19 primers, 8 powder (44.5 gr/round), 14 lead, 6 jacket = 19 rounds |
| 7.62x51mm | 175 gr M118LR OTM (MATCH) | 175 gr | 793 m/s | 3561 J |  | 20 cases, 19 primers, 8 powder (41.5 gr/round), 18 lead, 5 jacket = 19 rounds |
| 7.62x51mm | 168 gr BTHP (HP) | 168 gr | 808 m/s | 3551 J |  | 20 cases, 19 primers, 8 powder (44 gr/round), 18 lead, 5 jacket = 19 rounds |
| 7.62x51mm | 128 gr M993 AP (AP) | 128 gr | 930 m/s | 3587 J |  | 20 cases, 19 primers, 9 powder (45 gr/round), 1 lead, 4 jacket, 12 core = 19 rounds |
| 7.62x51mm | 147 gr incendiary (stand-in) (INC) | 147 gr | 838 m/s | 3346 J | red | 20 cases, 19 primers, 8 powder (44.5 gr/round), 11 lead, 6 jacket, 4 sulfur = 19 rounds |
| 7.62x51mm | 147 gr M80 FMJ, black powder (BP) | 147 gr | 587 m/s | 1639 J |  | 20 cases, 19 primers, 8 powder (44.5 gr/round), 14 lead, 6 jacket = 19 rounds (black powder) |
| 12 gauge | 00 buckshot, 9 x .33 in (BUCK) | 9 x 54 gr | 404 m/s | 2569 J |  | 10 cases, 9 primers, 3 powder (36 gr/round), 30 lead, 9 flax fibers = 9 rounds |
| 12 gauge | #4 buckshot, 27 x .24 in (#4) | 27 x 20.3 gr | 404 m/s | 2891 J |  | 10 cases, 9 primers, 3 powder (29.5 gr/round), 33 lead, 9 flax fibers = 9 rounds |
| 12 gauge | 1 oz Foster slug (SLUG) | 437.5 gr | 491 m/s | 3413 J |  | 10 cases, 9 primers, 3 powder (36 gr/round), 27 lead, 9 flax fibers = 9 rounds |
| 12 gauge | Dragon's breath (stand-in) (INC) | 12 x 20.8 gr | 381 m/s | 1176 J | orange | 10 cases, 9 primers, 2 powder (20 gr/round), 15 lead, 9 flax fibers, 2 sulfur = 9 rounds |
| 12 gauge | #7.5 birdshot, 1 1/8 oz (394 pellets) (BIRD) | 24 x 20.5 gr | 366 m/s | 2134 J |  | 10 cases, 9 primers, 2 powder (19 gr/round), 30 lead, 9 flax fibers = 9 rounds |
| 12 gauge | 00 buckshot, 9 x .33 in, black powder (BP) | 9 x 54 gr | 364 m/s | 2081 J |  | 10 cases, 9 primers, 3 powder (36 gr/round), 30 lead, 9 flax fibers = 9 rounds (black powder) |
| .50 BMG | 661 gr M33 ball (FMJ) | 661 gr | 887 m/s | 16849 J |  | 10 cases, 9 primers, 21 powder (236 gr/round), 6 lead, 14 jacket = 9 rounds |
| .50 BMG | 707 gr M2 AP (AP) | 707 gr | 857 m/s | 16804 J |  | 10 cases, 9 primers, 21 powder (236 gr/round), 2 lead, 12 jacket, 30 core = 9 rounds |
| .50 BMG | 619 gr M20 APIT (INC) | 619 gr | 893 m/s | 15997 J | red | 10 cases, 9 primers, 21 powder (236 gr/round), 5 lead, 11 jacket, 2 sulfur = 9 rounds |
| .50 BMG | 661 gr M33 ball, black powder (BP) | 661 gr | 621 m/s | 8256 J |  | 10 cases, 9 primers, 21 powder (236 gr/round), 6 lead, 14 jacket = 9 rounds (black powder) |
| .22 LR | 40 gr plated RN (Mini-Mag) (LRN) | 40 gr | 376 m/s | 184 J |  | rimfire, not reloadable: 60 per batch from the rimfire die |
| .22 LR | 36 gr plated HP (Mini-Mag HP) (HP) | 36 gr | 384 m/s | 172 J |  | rimfire, not reloadable: 60 per batch from the rimfire die |
| .22 LR | 40 gr lead HP subsonic (SUB) | 40 gr | 320 m/s | 133 J |  | rimfire, not reloadable: 60 per batch from the rimfire die |
| .22 LR | 40 gr lead round nose, black powder (BP) | 40 gr | 320 m/s | 133 J |  | rimfire, not reloadable: 60 per batch from the rimfire die |
| .30-30 | 150 gr RN InterLock (soft point) (SP) | 150 gr | 729 m/s | 2579 J |  | 20 cases, 19 primers, 6 powder (31 gr/round), 15 lead, 5 jacket = 19 rounds |
| .30-30 | 160 gr FTX LEVERevolution (TIP) | 160 gr | 732 m/s | 2774 J |  | 20 cases, 19 primers, 6 powder (30 gr/round), 16 lead, 5 jacket = 19 rounds |
| .30-30 | 150 gr RN InterLock (soft point), black powder (BP) | 150 gr | 510 m/s | 1264 J |  | 20 cases, 19 primers, 6 powder (31 gr/round), 15 lead, 5 jacket = 19 rounds (black powder) |
| .30-06 | 150 gr M2 ball (FMJ) | 150 gr | 835 m/s | 3390 J |  | 20 cases, 19 primers, 9 powder (45 gr/round), 14 lead, 6 jacket = 19 rounds |
| .30-06 | 165.7 gr M2 AP (AP) | 165.7 gr | 828 m/s | 3676 J |  | 20 cases, 19 primers, 9 powder (47 gr/round), 3 lead, 7 jacket, 13 core = 19 rounds |
| .30-06 | 180 gr Power-Shok soft point (HP) | 180 gr | 823 m/s | 3950 J |  | 20 cases, 19 primers, 10 powder (55 gr/round), 19 lead, 4 jacket = 19 rounds |
| .30-06 | 150 gr M2 ball, black powder (BP) | 150 gr | 585 m/s | 1661 J |  | 20 cases, 19 primers, 9 powder (45 gr/round), 14 lead, 6 jacket = 19 rounds (black powder) |
| .357 Magnum | 158 gr JSP (JSP) | 158 gr | 378 m/s | 731 J |  | 30 cases, 29 primers, 5 powder (15.8 gr/round), 26 lead, 6 jacket = 29 rounds |
| .357 Magnum | 125 gr JHP (HP) | 125 gr | 439 m/s | 780 J |  | 30 cases, 29 primers, 6 powder (20.5 gr/round), 20 lead, 5 jacket = 29 rounds |
| .357 Magnum | 158 gr LRN .38 Special (.38) | 158 gr | 235 m/s | 282 J |  | 30 cases, 29 primers, 1 powder (3.8 gr/round), 31 lead = 29 rounds |
| .357 Magnum | 158 gr JSP, black powder (BP) | 158 gr | 321 m/s | 528 J |  | 30 cases, 29 primers, 5 powder (15.8 gr/round), 26 lead, 6 jacket = 29 rounds (black powder) |
| .303 British | 174 gr Mk VII ball (FMJ) | 174 gr | 744 m/s | 3118 J |  | 20 cases, 19 primers, 7 powder (38.5 gr/round), 17 lead, 6 jacket = 19 rounds |
| .303 British | 174 gr W Mk I armour-piercing (AP) | 174 gr | 762 m/s | 3273 J |  | 20 cases, 19 primers, 7 powder (37 gr/round), 6 lead, 5 jacket, 12 core = 19 rounds |
| .303 British | 180 gr Power-Shok soft point (HP) | 180 gr | 750 m/s | 3279 J |  | 20 cases, 19 primers, 7 powder (39 gr/round), 19 lead, 4 jacket = 19 rounds |
| .303 British | 174 gr Mk VII ball, black powder (BP) | 174 gr | 521 m/s | 1528 J |  | 20 cases, 19 primers, 7 powder (38.5 gr/round), 17 lead, 6 jacket = 19 rounds (black powder) |
| 7.62x25mm Tokarev | 85 gr Type P ball (FMJ) | 85.5 gr | 490 m/s | 665 J |  | 30 cases, 28 primers, 2 powder (7.4 gr/round), 12 lead, 5 jacket = 28 rounds |
| 7.62x25mm Tokarev | 85 gr Pst steel core (AP) | 85.5 gr | 485 m/s | 651 J |  | 30 cases, 28 primers, 2 powder (8 gr/round), 5 lead, 5 jacket, 8 core = 28 rounds |
| 7.62x25mm Tokarev | 85 gr Type P ball, black powder (BP) | 85.5 gr | 417 m/s | 481 J |  | 30 cases, 28 primers, 2 powder (7.4 gr/round), 12 lead, 5 jacket = 28 rounds (black powder) |
| 7.62x54mmR | 148 gr L light ball (FMJ) | 148 gr | 865 m/s | 3588 J |  | 20 cases, 19 primers, 10 powder (50.5 gr/round), 14 lead, 5 jacket = 19 rounds |
| 7.62x54mmR | 145 gr 7N13 steel-core AP (AP) | 145 gr | 828 m/s | 3221 J |  | 20 cases, 19 primers, 9 powder (50 gr/round), 6 lead, 5 jacket, 9 core = 19 rounds |
| 7.62x54mmR | 160 gr B-32 API (INC) | 160 gr | 809 m/s | 3393 J | green | 20 cases, 19 primers, 9 powder (50 gr/round), 4 lead, 6 jacket, 4 sulfur = 19 rounds |
| 7.62x54mmR | 152 gr 7N1 sniper (MATCH) | 152 gr | 854 m/s | 3590 J |  | 20 cases, 19 primers, 8 powder (43.9 gr/round), 10 lead, 6 jacket = 19 rounds |
| 7.62x54mmR | 180 gr S&B soft point (HP) | 180 gr | 800 m/s | 3733 J |  | 20 cases, 19 primers, 9 powder (45.5 gr/round), 19 lead, 4 jacket = 19 rounds |
| 7.62x54mmR | 148 gr L light ball, black powder (BP) | 148 gr | 606 m/s | 1758 J |  | 20 cases, 19 primers, 10 powder (50.5 gr/round), 14 lead, 5 jacket = 19 rounds (black powder) |
| 7.92x57mm Mauser | 198 gr s.S. ball (FMJ) | 198 gr | 760 m/s | 3704 J |  | 20 cases, 19 primers, 9 powder (46 gr/round), 19 lead, 7 jacket = 19 rounds |
| 7.92x57mm Mauser | 183 gr S.m.K. armour-piercing (AP) | 183 gr | 785 m/s | 3653 J |  | 20 cases, 19 primers, 9 powder (46 gr/round), 7 lead, 6 jacket, 12 core = 19 rounds |
| 7.92x57mm Mauser | 170 gr Power-Shok soft point (HP) | 170 gr | 686 m/s | 2590 J |  | 20 cases, 19 primers, 9 powder (45 gr/round), 18 lead, 4 jacket = 19 rounds |
| 7.92x57mm Mauser | 198 gr s.S. ball, black powder (BP) | 198 gr | 532 m/s | 1815 J |  | 20 cases, 19 primers, 9 powder (46 gr/round), 19 lead, 7 jacket = 19 rounds (black powder) |
<!-- LOADS-TABLE-END -->

Velocity and energy are at the load's reference barrel (see [the tables](docs/HANDBOOK_TABLES.md)); a shorter gun barrel is slower. The tables above are generated from `config/ballistics/loads.json` and the handloading data by `node tools/docs/gen-readme-tables.js`.

## Storage and trading

- Guns hang on **tool racks** (sneak + right click on the rack) and, with Sneak + Ctrl + right click, long guns lean upright against a wall (click the side of the wall block, two guns fit per block) and every gun lies on the floor (click the top of a block). Pistols also fit shelves and display cases. The **Leather Rifle Sling** and **Leather Holster** are worn in your bag slots and carry a gun and ammunition (see [Features](#features)); a gun in them is drawn on your back or hip for other players. The **M192 tripod** is a block: set it on a solid top face, it faces the way you look, and it drops as an item when the ground under it goes. Breaking it drops the tripod and the gun on it. Ammo, parts, grenades and attachments can be put on the ground (sneak + right click), on shelves and in display cases.
- Vanilla traders may stock the basics (each trader offers a random pick of its list): the survival goods trader sells 9mm (also AP, HP and subsonic), .45 (also +P) and 12 gauge (also #4 buck and birdshot) ammo, the hunting rounds (.22 LR, .30-30, .30-06, .357 and .38 Special) and an M1911A1, a Marlin 39A or a Winchester Model 21, the commodities trader sells Gun Repair Kits, lenses and 9mm ammo, and the treasure hunter sells flashbangs and an M9. Several buy ammunition back, and the commodities trader also buys spent .30-06 and .357 cases. The other rifles, the snipers and the launchers are craft-only.


## Gun era

The world setting **Gun era** (Create World screen, Modern Arsenal tab; the default is No limit) limits the mod to guns that came out by a year: **up to 1918** (Lewis gun 1915, SMLE 1916, BAR 1918), **up to 1945** (adds the M1911A1 1924, Thompson 1928, Mosin-Nagant M91/30 1930, TT-33 1933, Winchester Model 21 and its sawn-off version 1931, S&W .357 Magnum and Kar98k 1935, M1 Garand and Model 70 1936, Marlin 39A 1938, MP40 1940, PPSh-41 1941, MG 42 1942), **up to 1970** (adds the Marlin 336 1948, AK-47 1949, Remington 870 1950, M79 and RPG-7 1961, SVD 1963, MP5 1966) or **up to 1990** (adds the SPAS-12 1979, Barrett M82 1982, Desert Eagle 1983, M249 1984, M9 1985). Without a limit the M4A1 (1994), UMP45 (1999), M40A3 (2001) and SCAR-H (2007) come too. A gun past the limit cannot be crafted and does not appear as a rusted gun, in ruin chests and loot vessels or in trader stock; neither do the ammunition, spent cases, primers, gun parts and tools that only serve such guns, the attachments (Pattern 1907 bayonet 1907, scope 1908, suppressor 1909, Thompson drum 1921, Mosin bayonet 1930, S84/98 bayonet 1934, AK bayonet 1953, M203 1969, red dot 1975, laser and foregrip 1985, M9 bayonet 1986, ACOG 1995; an attachment never comes before the guns it fits) or the grenades (M67 1968, M84 1990), and their recipes are hidden from the crafting grid, the anvil and the handbook. Guns, rounds and attachments you already own keep working and nothing in the save is deleted; a rusted gun you already found can still be restored at the bench (its mechanism and barrel parts stay craftable), but no new ones are found. The creative inventory and the test menu are not limited. The starting kit never gives a gun past the limit (under the 1918 limit every starter weapon becomes a Lee-Enfield SMLE with 10 + 24 .303 rounds; see [World settings](#world-settings)). The setting is read when the server starts, so a change (also of an existing world) applies after a restart; the server option `EraLimit` overrides it (a year, 0 = follow the world setting, -1 = no limit). The years and what each model is are in `config/eras.json` and the handbook page "World and server settings".

## World settings

The Create World screen (Customize) has a **Modern Arsenal** tab with five settings; an admin can change them later with `/worldconfig` (`maEraLimit`, `maStarterWeapon`, `maFpArms`, `maSpecialAmmo`, then restart; `maSimpleAmmo` is fixed once the world is created).

- **Gun era**: see [Gun era](#gun-era).
- **Simple Ammo**: see [Simple Ammo](#simple-ammo).
- **Special ammunition** (on by default): the special loads (armor-piercing, hollow point, incendiary, slugs, subsonic, match, black powder and the rest). Turned off, every gun uses its standard round only: the special rounds have no recipe, are not sold, found or shown in the handbook, and any already in the world do not load until it is on again; ruins hold plain rounds instead of corroded ones. Without black powder loads, reloading starts with blasting powder. The server option `EnableAmmoTypes` turns special ammunition off for every world.
- **Starter weapon**: the gun of the starting kit every player gets once, on their first survival join. Each comes at 50 % durability with a full magazine of standard rounds, plus loose standard rounds worth the same damage as the default kit's 100 .22 LR (100 x 3.6 = 360 damage; loose = round(360 / damage of one round), a shotgun shell counting all its pellets; the full magazine comes on top, as the Marlin's tube always did): **Marlin 39A** (default) 19 + 100 .22 LR, **M1911A1** 7 + 60 .45 ACP, **Smith & Wesson Model 27** 6 + 46 .357 Magnum, **Marlin 336** 6 + 40 .30-30, **Lee-Enfield SMLE** 10 + 24 .303, **Mosin-Nagant M91/30** 5 + 22 7.62x54R, **Mauser Kar98k** 5 + 22 7.92x57, **Winchester Model 21** 2 + 13 and **Remington 870** 6 + 13 12 gauge shells, or **None**. A starter weapon past the world's gun era limit becomes the first allowed of the Lee-Enfield, M1911A1, BAR and Lewis gun, with rounds by the same rule (up to 1918: the Lee-Enfield with 10 + 24). The server options `StartingKit` (false = no kit) and `StartingKitItems` (a list replaces the world's kit; null, the default, follows it) override it. The choices are in `config/starterweapons.json`.
- **First-person arms**: the default arm style (Native or Gloved) of every player whose own `FpArmsStyle` is `world`, the default. A player who picks `native` or `gloved` keeps it; `KeepFpHands` still shows the vanilla hands.

## Simple Ammo

The world setting **Simple Ammo** (Create World screen, Modern Arsenal tab; **on by default**) groups the calibers into ammunition classes, so you make and carry fewer kinds of rounds. Turn it off when you create the world if you want a separate round for every caliber. A world played with an older version of the mod keeps the rounds it had. The handbook only shows the rounds your world uses.

| Class | Guns of these calibers | Round |
|---|---|---|
| .22 | .22 LR | .22 LR (unchanged) |
| Pistol | 9mm, .45 ACP, .357 Magnum (also .38 Special), .50 AE, 7.62x25 | Pistol rounds (FMJ, HP, AP, subsonic, black powder) |
| Rifle | 5.56, 7.62x39, 7.62x51, .30-06, .30-30, .303, 7.62x54R, 7.92x57 | Rifle rounds (FMJ, HP, AP, incendiary, match, black powder) |
| Shotgun | 12 gauge | 12 gauge shells (unchanged) |
| Unchanged | .50 BMG, 40 mm, rockets, grenades | as before |

A gun still hits like itself: a rifle round in the M4A1 flies and hits like a 5.56, the same round in the Model 70 like a .30-06. The round only says which guns can use it; the bullet, speed, energy and damage come from the gun and its own caliber (an HP or AP round uses the gun's own HP or AP load; a .30-30 takes rifle HP as its own flat-nose tip load; where the gun's caliber has no load of that type, such as AP in a .357, the gun fires its standard load with the class type's damage multipliers and armour step). Handloading follows the classes: one pistol case and one rifle case, one case die and one primer for each class (the pistol primer is made like the small pistol primer, the rifle primer like the large rifle primer), the same press, mould and powders (black powder too); 12 gauge hulls and the .50 BMG keep their own, and .22 LR stays rimfire (never reloadable). In a Simple Ammo world guns take only the class rounds: ruin loot, rusted-gun finds, traders and the starting kit hand out class rounds, cases and primers, and the per-caliber rounds, cases, dies and primers they replace are not made (their recipes are removed; any you bring from elsewhere say "Not used in this Simple Ammo world" and do not load). Outside a Simple Ammo world the class items are not made and nothing changes. The starting kit stays the Marlin 39A with 100 .22 LR. With a gun era limit, a class is available as soon as any allowed gun uses it. The setting is fixed when the world is created (no conversion of an existing world); the server option `SimpleAmmo` overrides it (1 = on, -1 = off, 0 = follow the world setting). The handbook page "Simple Ammo" lists the classes, and `/arsenal status` shows whether it is on.

## Gore

Damage looks like damage: bullets leave holes in blocks and bodies, creatures bleed (and leave blood trails when wounded), wounds stay on corpses, and rockets and grenades can gib a body. Severed pieces and chunks can be harvested with right click for what the animal would have given. **Players are never dismembered.**

- **Heads burst, they do not fly off whole.** A killing hit on a creature's head from a heavy round bursts it into a spray of small bits. **9mm and .45 ACP never remove a head; neither do the intermediate rifle rounds (5.56 and 7.62x39), whatever the ammo type.** The 7.62x51 can burst a head within 8 blocks (25 % of the time, 35 % with hollow points), buckshot at close range (at least 3 pellets in the head: certain inside 1.5 blocks, 30 % inside 3), a slug (certain inside 2.5 blocks, 30 % inside 6), the .50 AE at point blank (2.5 blocks), and the .50 BMG always. A blast within about a block of a creature's head bursts it too.
- **Limbs are rarer.** Limbs come off as intact pieces only from the heavy rounds on a kill (7.62x51, buckshot at close range, slugs, the .50 BMG most often; the .50 AE only on corpses), and the 7.62x51 needs a hit of at least 16 damage (a SCAR-H body hit never severs; the M40A3 can). Shooting a corpse can sever more, with lower chances.
- Wounds go where the bullet really struck the model, on every hit.

It is optional at two levels: each player chooses `GoreLevel` (0 off, 1 reduced, 2 full) in the client settings, and the server can switch the whole system off or cap the level every client may use. The client can only ever show less than the server allows. Bursting bits and severed parts are drawn at the full level only. Players who want bullet holes but no blood can set `GoreLevel` to 0 and leave `BulletHoles` on.

## Configuration (server)

The server creates `ModConfig/modernarsenal.json` on first start (Windows: `%APPDATA%\VintagestoryData\ModConfig\`, Linux: `~/.config/VintagestoryData/ModConfig/`) and syncs it to clients on join. Missing options are added to existing files automatically when the server starts, keeping your values. Admins with the `controlserver` privilege can apply edits without a restart with **`/arsenal reloadconfig`**. Other admin commands: **`/arsenal hittest [grid] [look|self]`** (`controlserver`: compares the hitbox with the model hit zones of the creature you look at, see [How shots work](#how-shots-work)), **`/arsenal status`** (any player: version, enabled and disabled guns, key settings, disabled features), **`/arsenal config [key|section] [value]`** (`controlserver`: without arguments lists every option by section with its value, default and allowed range, `*` marking a changed one; with a section name, e.g. `gore` or `explosions`, that section; with a key shows it, with a value changes it, saves the file, re-syncs clients and reports the value in force, "clamped from ..." when the server corrected it; nested options use a dot, e.g. `Gore.MaxGibs 10`, lists are comma separated, e.g. `DisabledGuns barrett,rpg7`), **`/arsenal preset pvp|hardcore|casual [confirm]`** (`controlserver`: see below), **`/arsenal loottest [count] [type]`** (`controlserver`: breaks real loot vessels above you and reports the rusted loot they dropped, to check `RustedGunLoot`, `RustedGunLootMult` and `DisabledGuns`) **`/arsenal bridgetest [noise]`** and **`/arsenal noisetest <x> <y> <z> [gun id|gun|frag|flash|rocket|40mm] [suppressed]`** (`controlserver`, both also work from the server console: developer harnesses for the mod bridge, see [For other mods](#for-other-mods)) and **`/arsenal kit`** / **`/arsenal menu`** (`gamemode`: test kit and test menu). The server log prints a one-line summary of the effective settings at start. Values are checked on every load: NaN, infinite and negative values fall back to the default, values out of range are clamped, and the log names each key it corrected.

**Presets**: `/arsenal preset pvp`, `hardcore` or `casual` shows exactly which options it would change and changes nothing; add `confirm` to apply it. PvP: `PlayerDamageMult` 0.5 and `PlayerHeadshotMult` 0.7 (players take half damage and softer headshots); hardcore: `BossDamageMult` 0.12 with `EnableJamming` and `EnableDurability` on; casual: `EnableJamming` off and `BossDamageMult` 1 (bosses at vanilla strength). A preset only touches those options.

| Option | Default | Meaning |
|---|---|---|
| `GlobalDamageMult` | 1.0 | Multiplier on all Modern Arsenal damage (guns, explosives, launchers and the bayonet) |
| `PlayerDamageMult` | 1.0 | Extra multiplier when the target is a player (needs PvP on the server) |
| `EnableHeadshots` / `HeadshotMult` | true / 1.0 | Headshot bonus on/off and a global scale |
| `PlayerHeadshotMult` | 1.0 | Extra scale on the headshot bonus against players (never drops a headshot below a body shot) |
| `PreciseHits` | true | Bullets must strike the creature's animated model, not just its hitbox (a box that is often much bigger than the body: shots over a bear's back or past a boar's legs now fly on). Headshots count on the model's head. `false` = the hitbox rules of 0.4 |
| `HitForgiveness` | 0.08 | With `PreciseHits`: how far (blocks, 0 to 0.5) a round may pass beside the model and still hit (covers small differences between the server's and your client's animation) |
| `EnableJamming` | true | Jams on/off |
| `EnableDurability` / `DurabilityMult` | true / 1.0 | Wear on/off; higher mult = more shots before wear-out |
| `NoiseAttractsMobs` / `NoiseRadiusMult` | true / 1.0 | Gunshots alert creatures / scale of the radius |
| `NoiseScaresAnimals` | true | Prey animals (anything with a vanilla flee behaviour that is not hostile to the shooter) within the noise radius flee from gunfire. Suppressed subsonic shots stay quiet |
| `NearMissStartles` | true | A bullet passing within about 1.5 blocks of a creature startles it: prey flees, hostile creatures turn towards the shooter. Works with suppressed guns |
| `CrouchSpreadMult` | 0.7 | Multiplier on hip spread, aimed spread and sway while sneaking on the ground (0.2 to 1; 1 = no crouch bonus); crouch-walking keeps half of the bonus |
| `BossDamageMult` | 0.17 | Multiplier on all Modern Arsenal damage (guns, grenades, rockets, 40 mm, the bayonet) to boss creatures (the Eidolon, Erel and the rare-storm bosses; 0 to 10). At 0.17 (0.5 up to 0.520.0-pre.3) the Erel takes a fast gun about 15 to 20 s and no storm boss dies to one sniper headshot; 1 gives full-strength guns (about a sixth of the hits), 0.12 suits hardcore servers. The numbers are on the [Shots to kill table](docs/HANDBOOK_TABLES.md#shots-to-kill) |
| `EnclosedNoiseMult` | 1.4 | Noise radius multiplier of an unsuppressed shot fired in an enclosed space (1 = off, at most 4) |
| `DistantGunshots` | true | Far gunshots play a distant variant and are audible further (see [Hearing and sound](#hearing-and-sound)) |
| `DistantRangeMult` | 2.5 | Audible range of the distant variant relative to the close range (1 to 4; hard cap 320 blocks) |
| `SpeedOfSoundDelay` | true | The distant sound arrives after the speed of sound (300 m is about 0.9 s) |
| `EnableBayonet` | true | Bayonet thrust on V. false: the key does nothing (bayonets can still be fitted) |
| `BayonetDamageMult` | 1.0 | Scale of bayonet damage (base 4.0, about a steel spear; `GlobalDamageMult` and `BossDamageMult` apply too, and players also take `PlayerDamageMult`) |
| `BayonetCooldownMult` | 1.0 | Scale of the 0.9 s cooldown between thrusts (0.25 to 4) |
| `BayonetWearMult` | 1.0 | Scale of the durability a landed thrust costs the bayonet (0 = bayonets never wear) |
| `BayonetBlockWear` | true | A thrust that strikes a block (it never breaks it) costs the same durability as a landed stab. false: block hits are free |
| `EnableHolster` | true | The draw / stow key (Z) works. false: the gear still holds its gun and pouch contents and is still drawn on the body |
| `HolsterDrawTimeMult` | 1.0 | Scale of the time until a drawn gun can fire (pistol 0.4 s, long gun 0.8 s; 0 to 5) |
| `RecoilMult`, `SpreadMult`, `ReloadTimeMult` | 1.0 | Global handling multipliers |
| `ExplosionBlockDamage` | "material" | `off`: explosions never break blocks. `material`: soft blocks (soil, gravel, sand, snow, wood, leaves, glass...) break by distance and power, brick only at the core of an RPG blast, stone/ore/metal never; chunks and dust fly. `all`: vanilla rock blast, but a blast that reaches a reinforced block or a protected container destroys no blocks at all (the vanilla blast cannot spare single blocks). Never inside land claims the shooter cannot build in, never reinforced blocks. Old 0.3 files: `ExplosionsDestroyBlocks` true becomes `all`, false becomes the new default `material` (set `off` to keep blocks intact) |
| `ExplosionProtectContainers` | true | Material mode never destroys chests and other containers |
| `ExplosionBlockDropChance` | 0.3 | Chance a destroyed block drops its normal drops (merged into a few stacks) |
| `ExplosionMaxBlocks` | 220 | Hard cap on blocks one explosion may destroy |
| `ExplosionDamageMult` | 1.0 | Scale of explosion damage (stacks with `GlobalDamageMult`) |
| `BulletsBreakGlass` | true | Bullets shatter glass (not inside foreign land claims); a round too weak to get through a pane stops at it and leaves it intact |
| `BallisticsMode` | "realistic" | `realistic`: simulated bullets (real muzzle velocity, drop, drag, time of flight, energy-based damage, penetration, ricochets). `hitscan`: the pre-0.5 instant shots with linear damage falloff |
| `BallisticWind` | true | Realistic mode: the world wind drifts bullets (noticeable only at long range) |
| `FlashbangAffectsMobs` | true | Flashbangs stun nearby mobs (a player's flashbang only when the thrower has the `attackcreatures` privilege). Other players are flashed only with PvP on and the thrower's `attackplayers` privilege, never in Creative or Spectator mode; your own flashbang affects you |
| `EnableAmmoTypes` | true | Special ammo (AP, HP, incendiary, slugs). When false (or when the world setting [Special ammunition](#world-settings) is off) only the standard rounds exist: the special recipes are disabled, special rounds in inventories are inert and the cycle key does nothing |
| `IncendiaryIgnites` | true | Incendiary rounds set the target on fire (their damage bonus stays either way) |
| `CasingRecovery` | "inventory" | Spent cases (handloading): `inventory` = into existing case stacks (bags, then hotbar), then empty bag slots (never an empty hotbar slot), else dropped beside the shooter; `ground` = dropped next to the shooter (merged into nearby stacks); `off` = no cases |
| `CasingRecoveryChance` | 0.8 | Chance per shot (0 to 1) that the case is recovered |
| `DisabledGuns` | [] | Gun ids that cannot be fired, e.g. `["barrett", "rpg7"]`. Their grid recipes are disabled on the server too, and at run time they are taken out of trader stock (a trader loaded later shows them again once the gun is re-enabled) and out of the rusted-gun loot roll (the roll is made among the other guns). Applies with `/arsenal reloadconfig` or `/arsenal config`; blocks destroyed by an explosion are not covered (see the [FAQ](docs/FAQ.md)) |
| `EraLimit` | 0 | The gun era cap as a year (see [Gun era](#gun-era)): 0 = follow the world setting made at world creation, a year such as 1945 = that cap whatever the world says, -1 = no limit whatever the world says. Read at server start: a change applies after a restart |
| `SimpleAmmo` | 0 | Ammunition classes (see [Simple Ammo](#simple-ammo)): 0 = follow the world setting made at world creation (fixed from then on), 1 = on, -1 = off whatever the world says. Read at server start: a change applies after a restart; rounds of the other mode already in a save stay but do not load |
| `CorrodedMisfireChance` | 0.15 | Chance (0 to 1) that a corroded round (ruin loot, ammo type OLD) misfires: the round is spent, nothing leaves the barrel and the gun jams until you clear it (R). Rolled by the server from the gun's own shot seed, so the client predicts it. 0 = never. Synced |
| `RustedGunLoot` | true | Master switch of the ruin loot: rusted guns, old rounds, spent cases, primers and rusted parts in vanilla ruin loot vessels, plus small chances of rounds, cases, primers and parts in the chests and crates of underground ruins, translocator sites and ruined houses (chest loot is read at server start and only affects newly generated ruins) |
| `RustedGunLootMult` | 1.0 | Scales how often that loot appears (0 = never, 2 = twice as often) |
| `RuinAmmoLootMult` | 1.0 | Extra multiplier for the ammunition part only (loose rounds, spent cases, primers and the rounds that come with a rusted gun or part), applied on top of `RustedGunLootMult`; 0 = no loose ammunition in ruins |
| `StartingKit` | true | Every player gets a starting kit once, the first time they join the world in survival mode (tracked per player in the save game: rejoining or dying never gives another; creative players get none and are not marked). `/arsenal startkit give <player>` re-gives it, `/arsenal startkit reset <player>` clears the marker (`controlserver`) |
| `StartingKitItems` | null | null = follow the world setting **Starter weapon** (see [World settings](#world-settings); default a Marlin 39A + 100 .22 LR). A list replaces it whatever the world says (`[]` = nothing): a list of `{ "Code": "modernarsenal:gun-marlin39a", "Quantity": 1, "Loaded": 19, "Durability": 0.5 }` (`Loaded` = rounds already in a gun, standard ammo, capped to the magazine; `Durability` = fraction left, 0 to 1; both optional). A file from before 0.600.0-pre.1 that still holds the old default list (the Marlin 39A at 50 % with 19 rounds in its tube plus 100 loose .22 LR) is moved to null once, so it follows the world. Unknown codes are skipped with one log warning, guns in `DisabledGuns` are skipped. Edit the file and use `/arsenal reloadconfig` (a list of objects cannot be set with `/arsenal config`) |
| `TestMenuMode` | "Always" | Who may use the test / cheat menu (F8, `/arsenal menu`): `"Off"` nobody, `"Creative"` only players currently in creative mode, `"Always"` everyone with the `gamemode` privilege. Old files with `EnableTestMenu` true/false still load (true = Always, false = Off); any other value means Off, with a warning |
| `GunOverrides` | {} | Per-gun stats, e.g. `"m4a1": { "damage": 7, "rpm": 750 }`. Keys: `damage`, `rpm`, `hipSpread`, `adsSpread`, `recoilPitch`, `recoilYaw`, `range`, `falloffStart`, `adsZoom`, `adsTime`, `noiseRadius`, `magSize`, `reloadTime`, `headshotMult`, `minDamageMult`, `cycleTime`. A `damage` override is the gun's base damage and is still scaled by `GlobalDamageMult`. `range`, `falloffStart` and `minDamageMult` apply only in `hitscan` mode (realistic bullets fly their real path and lose energy instead). The M203 grenade launcher has its own key, `"m203"` (`damage`, `hipSpread`, `adsSpread`, `noiseRadius`, `reloadTime` ... as for a gun; it uses the M79's 40 mm round). For every key not set under `"m203"`, an `"m79"` entry still applies to the M203 as before (so old files keep working); set the key under `"m203"` to split the two. The `"m203"` entry never affects the M79 or the M4A1 |
| `Launchers` | (block) | The 40 mm launcher options below |
| `Tripod` | (block) | The M192 tripod options below |
| `EnableBipods` | true | Bipods of the BAR, the Lewis gun and the M249 set up on a ledge or behind a wall (the server decides; the client only shows the legs early) |
| `BipodRecoilMult` / `BipodSwayMult` / `BipodSpreadMult` | 0.4 / 0.3 / 0.7 | Multipliers on camera recoil, view sway and spread (hip, aimed and bloom) while the bipod stands |
| `Gore` | (block) | The gore options below |

The `Launchers` block (M79 and M203; `DisabledGuns` also accepts `m79` and `m203`, the latter blocks only the M203's GL mode):

| Option | Default | Meaning |
|---|---|---|
| `Enabled` | true | false: neither launcher can fire |
| `DamageMult` | 1.0 | Scale of the contact and blast damage of 40 mm rounds |
| `BlockDamageRadiusMult` | 1.0 | Scale of the crater radius of a 40 mm blast (block damage still follows `ExplosionBlockDamage`) |
| `ArmingMinM` / `ArmingMaxM` | 14 / 27 | The fuze arms after a random distance in this range (blocks); a round that hits closer is a dud. 0 / 0 makes point-blank shots explode |

The `Tripod` block:

| Option | Default | Meaning |
|---|---|---|
| `Enabled` | true | false: tripods can still be placed, emptied and folded, but nobody can mount a gun or man one, and current gunners are released |
| `SpreadMult` / `RecoilMult` | 0.35 / 0.3 | Multipliers on the gun's spread (hip, aimed and bloom) and camera recoil while manned |
| `TraverseDeg` | 25.3 | Traverse each way from the tripod's facing (900 mils in total, like the M192) |
| `ElevationDeg` / `DepressionDeg` | 17.4 / 11.25 | Elevation above and depression below the horizon |

The `Gore` block (all optional; a client can only show less than these allow):

| Option | Default | Meaning |
|---|---|---|
| `GoreEnabled` | true | Master switch. false: no gore packets, wounds, dismemberment or gibs; clients show the old small blood particles |
| `MaxGoreLevel` | 2 | Highest level any client may use (0 off, 1 reduced, 2 full) |
| `WoundsEnabled` / `PlayerWounds` / `MaxWoundsPerEntity` | true / true / 24 | Persistent wounds on bodies; wounds on players; cap per entity |
| `DismembermentEnabled` / `CorpseDismemberment` / `MaxSeversPerCorpse` | true / true / 4 | Heavy calibers burst heads and sever limbs (creatures only); shooting corpses can sever more; limit per corpse |
| `SeverChanceMult` | 1.0 | Scale of the sever and head-burst chances (0 = never) |
| `GibbingEnabled` | true | Rockets and grenades can gib a creature |
| `GibHarvestMult` / `MaxGibs` / `GibLifetimeSeconds` | 1.0 / 30 / 120 | Harvest yield of severed pieces; server-wide cap of gib entities; seconds a gib lies around |
| `MaxDecals` / `DecalLifetime` | 200 / 60 | Server cap of client decals (0 to 600) and of their lifetime in seconds |
| `BloodTrails` | true | Wounded creatures drip and leave a blood trail |
| `PointBlankDistance` | 2.5 | Kills closer than this (blocks) splatter the shooter's gun |
| `FxBroadcastRange` | 96 | Gore effects are sent to players within this distance (blocks) |

Server and clients must run exactly the same version of the mod: Vintage Story refuses the connection when they differ, also between pre-releases such as 0.600.0-pre.2 and 0.600.0-pre.3.

PvP servers: players have 15 HP (20 with the `playerHealthPoints` world setting), so the snipers, shotguns at close range, the RPG and frag grenades kill in one hit by default. Try `PlayerDamageMult` 0.5 and `PlayerHeadshotMult` below 1 (`/arsenal preset pvp` sets both), or disable the guns you do not want in `DisabledGuns`.

Ammunition yields are fixed by the recipes (there is no yield multiplier).

## For other mods

Modern Arsenal talks to other server-side mods only through the vanilla event bus (`api.Event.PushEvent` / `RegisterEventBusListener`), with no assembly references in either direction. The contract is public and versioned (`bridge` = 1); the full field list is in [docs/API_NOTES.md](docs/API_NOTES.md#modern-arsenal-bridge-for-other-mods-v07).

- **`modernarsenal:bridge`** (query): push it with a fresh `TreeAttribute` and Modern Arsenal fills it in place: `bridge` (int, 1), `version`, `rustedLoot`, `lootMult`, `disabledGuns` (string array of gun ids such as `m1911`), `guns` (33), `calibers` (the corroded-ammo calibers that exist), `corrodedAmmo`, and since 0.510.0-pre.1 `ammoLootMult` (`RuinAmmoLootMult`) and `ammoTypes` (`EnableAmmoTypes`; false = give plain rounds, corroded ones are inert). If `bridge` is absent after the push, Modern Arsenal is not there.
- **`modernarsenal:noise`** (broadcast): pushed on every shot sweep (at most once per 0.5 s per shooter), launch and explosion, whatever `NoiseAttractsMobs` says: `x`, `y`, `z`, `radius` (AI noise radius in blocks), `suppressed`, `kind` (`shot`, `launch`, `explosion`, `flash`), `entityId` and `item`.
- **Blast protection**: a block whose `GetBlastResistance(..., RockBlast)` is 1000 or more is never destroyed by our explosions (modes `material` and `all`).
- **Ruin loot for Real World**: `config/realworld-ruinloot.json` lists our loot for the ruined buildings of the Real World mod, which reads and places it; our server options reach it through world config keys ([docs/API_NOTES.md](docs/API_NOTES.md#ruin-loot-for-real-world)).
- **Stable item codes**: `rustedgun-<id>`, `rustedpart-mechanism`, `rustedpart-barrel`, `casing-<cal>` (including `casing-22lr` since 0.510), `hull-12ga`, `grenade-frag`, `grenade-flash`, `gunkit`, `gunpart-lens`, `ammocorroded-<caliber>` and the 0.510 handloading items (`ammo-<caliber>-bp`, the primers, `blackpowder`, `casedie-<caliber>`, `crudepress`) will not be renamed.

## Compatibility

- **Vintage Story 1.22.7**, singleplayer and multiplayer. No required dependencies; ConfigLib is optional. Update the server and every client together, for every release: the game refuses a client whose version of the mod differs from the server's.
- Guns are server-authoritative and go through the normal damage and PvP rules (`ReceiveDamage`), so land claims, PvP settings and other mods that react to damage apply.
- Patches are additive (trader lists, creative tab, loot vessels, handbook sections, the seraph shape for the third-person poses). Another mod that **replaces the player shape** removes the third-person poses (guns then fall back to the vanilla one-handed pose, with one warning in the log).
- The gun keys only act while a firearm is held, so other mods' keys on R, B, N or I keep working with empty hands. Z (draw / stow) acts only while you wear a sling or holster and V (bayonet) only with a bayonet fitted; otherwise they pass through. If a key clashes while you hold a gun, rebind it in Settings > Controls. Z was chosen because G (sit) and X (flip hands) are vanilla keys.
- The sling and holster use bag slots and the player shape's attachment points (`Back`, plus a `MaHolster` point the mod adds), so another mod that replaces the player shape also hides slung guns. Mods that draw things on the back (visible backpacks, quivers) may overlap a slung rifle; no patch for them exists.
- The ear-ring muffle reads the engine's list of playing sounds by reflection (as the vanilla underwater muffle does); if a game update renames it, the muffle turns itself off with one log line and the rest of the mod is unaffected.
- Combat Overhaul, XSkills and other armor or damage overhauls have not been tested in depth; the ammo tiers map onto vanilla armor tiers. Reports are welcome.
- The first-person view model and the gore system draw their own meshes: shader or renderer replacement mods may need a look. See the [FAQ](docs/FAQ.md) for known issues.

## Updating

**Back up your world and the `ModConfig` folder before updating.** Replace the zip on the server and on every client. Item and block codes are stable (older stacks of `ammo-<caliber>` stay valid); new config options are added to your existing config file automatically, keeping your values. Every release in the [changelog](CHANGELOG.md) states whether saves stay compatible and whether the server and clients must update together.

## Removing the mod

Removing the zip deletes every Modern Arsenal item from inventories, and the Gunsmith Bench and Gun Rack blocks become unknown blocks (a rack's contents are lost). Loot vessels go back to vanilla behaviour. If the game crashed while you were aiming and you remove the mod before the next start, your field of view or mouse sensitivity setting can be left changed: reset it in the game settings. Back up your world first.

## Known limitations

- Models and textures are procedurally generated and stylised (cuboids), not hand-modelled; the sounds are edited real recordings, the gore sounds are synthesized.
- Tool rack, ground, shelf and display placement of the guns was computed, not tuned by eye; small visual offsets are possible.
- The audio muffle after a flashbang or a strong ear ring is on or off: the engine shares one filter whose strength cannot be set, so it cannot be made stronger or weaker.
- The distant gunshot sounds are derived from our own recordings (low-passed, pitched down, with an echo train), not recorded at a distance, and have not been tuned by ear; drop CC0 files over the same names to replace them. A shot farther than the muzzle-flash radius (range + 32 blocks) is heard but not seen.
- Slung guns and holsters: observers see the gun simply appear in the hand when you draw (the raise is first person only), and the right arm can swing through the front edge of the hip holster for a moment. A slung rifle with a bayonet fitted may clip the head or shoulder; its placement was not checked.
- Bayonet: five guns take one (AK-47, M4A1, Mosin-Nagant, Lee-Enfield SMLE, Kar98k). A thrust that meets a block stops there (it never breaks it).
- Grenade launchers: the view model does not tilt up to the leaf angle and the M203's barrel does not slide visibly. The M203 model is shorter than the real one so that it fits the M4A1.
- The Thompson has a 50 round drum but no 100 round drum; the Lewis gun only has the 47 round pan; the MG 42 does not fit the M192 tripod; bipods cannot be set up while lying down (Vintage Story has no prone pose) and hot barrels do not glow; the Lee-Enfield SMLE and the Kar98k take their bayonets but no other attachments; the Winchester 21 fires both barrels with one pattern; the guns of walnut and blued steel have no camo finishes (they get rusted versions); the M9 still sells at the treasure hunter although it is now steel tier.
- Tripod: there is no prone pose in Vintage Story, so you stand behind the tripod on a wall one block high or sit on the ground behind it; only the M249 fits; shots start at the gunner's eye.
- Bodies hit by a bullet that the server then rejects (the client's pose differs from the server's by more than `HitForgiveness`) can show a thud and spray without a hitmarker.
- Third-person poses are per weapon category and approximate the left hand per gun; another mod replacing the player shape removes them.
- While aiming, the zoom changes the saved field-of-view setting; the original value is restored on every exit and after a crash on the next start. Set `AdsZoomStrength` to 0 to avoid any FOV change.
- Multiplayer has had little testing (a scripted two-player session, a packet fuzz and a handbook sweep pass, but not every 0.700.0-pre.1 feature has been played with two people). Remote players see your shots (flight, tracers) late by their latency.
- Bullets end at unloaded chunks: about 380 m in singleplayer, a server's view distance otherwise.
- Bullet holes appear up to your view distance (the loaded terrain, at most 640 m); a hit beyond it shows nothing because that block is not loaded on your client. A hole hundreds of metres away is about one pixel wide: walk up to it.
- The soft smoke uses a custom shader; if it fails to compile or `SoftSmoke` is off, the old square smoke puffs are used instead.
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

The weapon, handling and explosion sounds are edited real recordings (CC0 / CC BY); the tinnitus, headshot and kill-confirm tones, the gore sounds and the bullet flight sounds are synthesized by the mod's own scripts. Per-file source, author, license and the edits made are in [CREDITS-SOUNDS.md](ModernArsenal/CREDITS-SOUNDS.md) (also shipped inside the mod). Rebuild with `node tools/soundsrc/process.js` (downloads via `tools/soundsrc/fetch.sh`).

| Ref | Source | Author | License | Used for |
|---|---|---|---|---|
| P1 | [The Free Firearm Sound Library](https://opengameart.org/content/the-free-firearm-sound-library) | Ben Jaszczak, Brian Nelson, Kevin Heras, Matthew Nanney (uploaded to OGA by bart) | [CC0 1.0](https://creativecommons.org/publicdomain/zero/1.0/) | weapon/m1911-fire1, weapon/m1911-fire2, weapon/m1911-fire3, weapon/m9-fire1, weapon/m9-fire2, weapon/m9-fire3, ... (97 files) |
| P2 | [249 single shot.wav](https://freesound.org/people/Baelphazoar/sounds/568007/) | Baelphazoar | [CC BY 4.0](https://creativecommons.org/licenses/by/4.0/) | weapon/m249-fire1, weapon/m249-fire2, weapon/m249-fire3 |
| P3 | [25 CC0 bang / firework SFX](https://opengameart.org/node/92774) | rubberduck | [CC0 1.0](https://creativecommons.org/publicdomain/zero/1.0/) | weapon/rpg7-fire1, weapon/rpg7-fire2, weapon/rpg7-fire3, explosive/flashbang1, explosive/flashbang2, weapon/m79-fire1, ... (8 files) |
| P4 | [Muffled Distant Explosion](https://opengameart.org/content/muffled-distant-explosion) | NenadSimic | [CC0 1.0](https://creativecommons.org/publicdomain/zero/1.0/) | weapon/rpg7-fire1, weapon/rpg7-fire2, weapon/rpg7-fire3, explosive/explosion2, weapon/m79-fire1, weapon/m79-fire2, ... (7 files) |
| P5 | [Swishes Sound Pack](https://opengameart.org/content/swishes-sound-pack) | artisticdude | [CC0 1.0](https://creativecommons.org/publicdomain/zero/1.0/) | weapon/rpg7-fire1, weapon/rpg7-fire2, weapon/rpg7-fire3 |
| P6 | [1911 Reload](https://freesound.org/people/nioczkus/sounds/396331/) | nioczkus | [CC0 1.0](https://creativecommons.org/publicdomain/zero/1.0/) | weapon/magout-pistol, weapon/reload-pistol |
| P7 | [Pistol Hand Gun Mag Insert & Cock Back Load (Mono)](https://freesound.org/people/natures.secret/sounds/685445/) | natures.secret | [CC BY 4.0](https://creativecommons.org/licenses/by/4.0/) | weapon/magin-pistol, weapon/reload-pistol |
| P8 | [Pistol slide release.mp3](https://freesound.org/people/ngphil22/sounds/233320/) | ngphil22 | [CC0 1.0](https://creativecommons.org/publicdomain/zero/1.0/) | weapon/slide-release, weapon/reload-pistol |
| P9 | [Gun reload sounds](https://opengameart.org/content/gun-reload-sounds) | SpringySpringo | [CC0 1.0](https://creativecommons.org/publicdomain/zero/1.0/) | weapon/magout-smg, weapon/magin-smg, weapon/magin-sniper, weapon/reload-smg, weapon/reload-sniper |
| P10 | [Gun Reload](https://freesound.org/people/SecureSubset/sounds/787669/) | SecureSubset | [CC0 1.0](https://creativecommons.org/publicdomain/zero/1.0/) | weapon/charge-smg, weapon/reload-smg |
| P11 | [Assault Rifle Reload](https://freesound.org/people/Kodack/sounds/256912/) | Kodack | [CC0 1.0](https://creativecommons.org/publicdomain/zero/1.0/) | weapon/magout-rifle, weapon/magin-rifle, weapon/magout-lmg, weapon/magin-lmg, weapon/reload-rifle, weapon/reload-bar, ... (9 files) |
| P12 | [Gun Cocking Sound.wav](https://freesound.org/people/ricexzeeb/sounds/262598/) | ricexzeeb | [CC0 1.0](https://creativecommons.org/publicdomain/zero/1.0/) | weapon/charge-rifle, weapon/reload-rifle, weapon/reload-lmg, weapon/reload-bar, weapon/reload-barrett, weapon/reload-lewis |
| P13 | [100 CC0 metal and wood SFX](https://opengameart.org/content/100-cc0-metal-and-wood-sfx) | rubberduck | [CC0 1.0](https://creativecommons.org/publicdomain/zero/1.0/) | weapon/magout-lmg, weapon/magin-lmg, weapon/lmg-lid-open, weapon/lmg-lid-close, weapon/rpg-load, weapon/reload-lmg, ... (32 files) |
| P14 | [Rifle-or-shotgun-reload.wav](https://freesound.org/people/MaximBomba/sounds/432141/) | MaximBomba | [CC0 1.0](https://creativecommons.org/publicdomain/zero/1.0/) | weapon/magout-sniper, weapon/reload-sniper, weapon/reload-barrett |
| P15 | [Mosin Nagant Bolt.wav](https://freesound.org/people/rammbostein/sounds/263459/) | rammbostein | [CC0 1.0](https://creativecommons.org/publicdomain/zero/1.0/) | weapon/bolt-open, weapon/bolt-close, weapon/reload-sniper, weapon/bolt-cycle, weapon/unjam1, weapon/unjam2 |
| P16 | [Pump Action Shotgun Cycle](https://freesound.org/people/Zott820/sounds/370344/) | Zott820 | [CC0 1.0](https://creativecommons.org/publicdomain/zero/1.0/) | weapon/pump-back, weapon/pump-forward |
| P17 | [chain](https://freesound.org/people/nettimato/sounds/387240/) | nettimato | [CC0 1.0](https://creativecommons.org/publicdomain/zero/1.0/) | weapon/lmg-belt, weapon/reload-lmg |
| P18 | [empty-gun-failure-to-fire-trigger-pull.wav](https://freesound.org/people/CosmicEmbers/sounds/387482/) | CosmicEmbers | [CC BY 3.0](https://creativecommons.org/licenses/by/3.0/) | weapon/reload-rpg, weapon/dryfire1, weapon/dryfire2, weapon/dryfire3, weapon/jam1, weapon/jam2 |
| P19 | [Shotgun Rack Sample.wav](https://freesound.org/people/Krovi/sounds/613801/) | Krovi | [CC0 1.0](https://creativecommons.org/publicdomain/zero/1.0/) | weapon/pump |
| P20 | [Gun Reload Sound Effects](https://opengameart.org/content/gun-reload-sound-effects) | BMacZero | [CC0 1.0](https://creativecommons.org/publicdomain/zero/1.0/) | weapon/shell-insert1, weapon/shell-insert2 |
| P21 | [87 Clickety Clips](https://opengameart.org/node/86927) | OwlishMedia | [CC0 1.0](https://creativecommons.org/publicdomain/zero/1.0/) | weapon/firemode1, weapon/firemode2, weapon/firemode3, weapon/hitmarker, block/bench-attach |
| P22 | [Foley_Ammo_Bullet_Shell_Concrete_Drop_Sequence_Mono.wav](https://freesound.org/people/Nox_Sound/sounds/490309/) | Nox_Sound | [CC0 1.0](https://creativecommons.org/publicdomain/zero/1.0/) | weapon/casing1, weapon/casing2, weapon/casing3 |
| P23 | [Grenade Explosion SFX (medium-sized, meaty, realistic)](https://freesound.org/people/unfa/sounds/609587/) | unfa | [CC0 1.0](https://creativecommons.org/publicdomain/zero/1.0/) | explosive/explosion1, explosive/explosion3 |
| P24 | [Chunky Explosion](https://opengameart.org/content/chunky-explosion) | Joth | [CC0 1.0](https://creativecommons.org/publicdomain/zero/1.0/) | explosive/explosion1, explosive/explosion3 |
| P25 | [Explosion](https://freesound.org/people/FlashTrauma/sounds/398283/) | FlashTrauma | [CC0 1.0](https://creativecommons.org/publicdomain/zero/1.0/) | explosive/explosion2 |
| P26 | [Boom Pack 1](https://opengameart.org/content/boom-pack-1) | dklon | [CC BY 3.0](https://creativecommons.org/licenses/by/3.0/) | explosive/explosion3 |
| P27 | [Grenade pin pull.flac](https://freesound.org/people/CGEffex/sounds/93837/) | CGEffex | [CC BY 4.0](https://creativecommons.org/licenses/by/4.0/) | explosive/pin1, explosive/pin2 |
| P28 | [Rocket Flight Loop](https://freesound.org/people/qubodup/sounds/171106/) | qubodup | [CC0 1.0](https://creativecommons.org/publicdomain/zero/1.0/) | explosive/rocket-loop |
| P29 | [Marlin 1894 Lever Open Empty (2).ogg](https://freesound.org/people/smill.and.welson/sounds/698492/) | smill.and.welson | [CC BY 4.0](https://creativecommons.org/licenses/by/4.0/) | weapon/lever-open, weapon/lever-cycle |
| P30 | [Lever action cocking 2.wav](https://freesound.org/people/C-V/sounds/523402/) | C-V | [CC0 1.0](https://creativecommons.org/publicdomain/zero/1.0/) | weapon/lever-open, weapon/lever-close, weapon/lever-cycle |
| P31 | [Marlin 1894 Lever Close (2).ogg](https://freesound.org/people/smill.and.welson/sounds/698487/) | smill.and.welson | [CC BY 4.0](https://creativecommons.org/licenses/by/4.0/) | weapon/lever-close, weapon/lever-cycle |
| P32 | [Realoding a 30-30 Rifle. OWI.wav](https://freesound.org/people/JesterWhoo/sounds/706980/) | JesterWhoo | [CC0 1.0](https://creativecommons.org/publicdomain/zero/1.0/) | weapon/round-insert1, weapon/round-insert2 |
| P33 | [Loading bullets into Sauer 404 mag.wav](https://freesound.org/people/moosegravy/sounds/431830/) | moosegravy | [CC0 1.0](https://creativecommons.org/publicdomain/zero/1.0/) | weapon/round-insert3, weapon/smle-charger |
| P34 | [Single Barreled Shotgun Loading.wav](https://freesound.org/people/sentryx86/sounds/52202/) | sentryx86 | [CC0 1.0](https://creativecommons.org/publicdomain/zero/1.0/) | weapon/break-open, weapon/break-close |
| P35 | [Stoeger Coach Gun Break (2) Release](https://freesound.org/people/smill.and.welson/sounds/858556/) | smill.and.welson | [CC BY 4.0](https://creativecommons.org/licenses/by/4.0/) | weapon/break-open |
| P36 | [Stoeger Coach Gun Break (3) Close](https://freesound.org/people/smill.and.welson/sounds/858557/) | smill.and.welson | [CC BY 4.0](https://creativecommons.org/licenses/by/4.0/) | weapon/break-close |
| P37 | [12 Gauge Shell drop](https://freesound.org/people/rammbostein/sounds/436070/) | rammbostein | [CC0 1.0](https://creativecommons.org/publicdomain/zero/1.0/) | weapon/hull-eject1 |
| P38 | [12 guage shotgun shell drop](https://freesound.org/people/MrGungus/sounds/773860/) | MrGungus | [CC0 1.0](https://creativecommons.org/publicdomain/zero/1.0/) | weapon/hull-eject2 |
| P39 | [Clean Revolver Reload](https://freesound.org/people/Dredile/sounds/177863/) | Dredile | [CC0 1.0](https://creativecommons.org/publicdomain/zero/1.0/) | weapon/revolver-open, weapon/revolver-close |
| P40 | [22lr Revolver ejecting bullets from cylinder](https://freesound.org/people/ser%C3%B8ut%C5%8Dnin--depriv%C9%99d/sounds/693125/) | serøutōnin--deprivəd | [CC0 1.0](https://creativecommons.org/publicdomain/zero/1.0/) | weapon/revolver-eject |
| P41 | [Revolver Cocking.wav](https://freesound.org/people/ajoyce86/sounds/240698/) | ajoyce86 | [CC0 1.0](https://creativecommons.org/publicdomain/zero/1.0/) | weapon/revolver-cock |
| P42 | [An M1 Garand being reloaded while empty; full sequence](https://freesound.org/people/ser%C3%B8ut%C5%8Dnin--depriv%C9%99d/sounds/725399/) | serøutōnin--deprivəd | [CC0 1.0](https://creativecommons.org/publicdomain/zero/1.0/) | weapon/enbloc-insert |
| P43 | [An M1 Garand clip being ejected w/ ping](https://freesound.org/people/ser%C3%B8ut%C5%8Dnin--depriv%C9%99d/sounds/725398/) | serøutōnin--deprivəd | [CC0 1.0](https://creativecommons.org/publicdomain/zero/1.0/) | weapon/enbloc-ping |
| P44 | [M1928 Mag Out (2)](https://freesound.org/people/smill.and.welson/sounds/880305/) | smill.and.welson | [CC BY 4.0](https://creativecommons.org/licenses/by/4.0/) | weapon/thompson-magout |
| P45 | [M1928 Mag In (3)](https://freesound.org/people/smill.and.welson/sounds/880302/) | smill.and.welson | [CC BY 4.0](https://creativecommons.org/licenses/by/4.0/) | weapon/thompson-magin |

CC BY items (attribution): 249 single shot.wav by Baelphazoar (CC BY 4.0); Pistol Hand Gun Mag Insert & Cock Back Load (Mono) by natures.secret (CC BY 4.0); empty-gun-failure-to-fire-trigger-pull.wav by CosmicEmbers (CC BY 3.0); Boom Pack 1 by dklon (CC BY 3.0); Grenade pin pull.flac by CGEffex (CC BY 4.0); Marlin 1894 Lever Open Empty (2).ogg by smill.and.welson (CC BY 4.0); Marlin 1894 Lever Close (2).ogg by smill.and.welson (CC BY 4.0); Stoeger Coach Gun Break (2) Release by smill.and.welson (CC BY 4.0); Stoeger Coach Gun Break (3) Close by smill.and.welson (CC BY 4.0); M1928 Mag Out (2) by smill.and.welson (CC BY 4.0); M1928 Mag In (3) by smill.and.welson (CC BY 4.0).

Modifications for every file (trim, mono 44.1 kHz, pitch, filters, layers, normalize, Ogg Vorbis) are listed in CREDITS.md.
<!-- SOUND-CREDITS-END -->

