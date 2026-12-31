# Modern Arsenal: FAQ and known issues

> **Early pre-release 0.700.0-pre.1, for testers.** Back up your world, expect bugs and balance changes, and note that multiplayer has had little testing.

For the full feature list and settings see the [README](../README.md); release notes are in the [changelog](../CHANGELOG.md).

## Getting started

**How do I get my first gun?**
Three ways: try the traders (the survival goods trader may sell an M1911A1, a Marlin 39A or a Winchester Model 21, and the treasure hunter an M9; a trader's stock is a random pick), find a rusted gun in a ruin's clay loot vessel and restore it at a Gunsmith Bench, or craft one. The handbook (H) has a "Modern Arsenal 01: Getting started" page and every gun's entry shows its recipe.

**How do I craft ammunition?**
There is no recipe for a finished cartridge (since 0.510): every round is put together by hand from a case, a primer, powder and a bullet in a reloading press, so keep the spent cases your gun throws out. In the copper age a Crude Reloading Press (5 rounds per craft, 10 for pistol calibers, about 1 case in 10 crushed, about 25 crafts), a bullet mould, primers, lead bits and black powder (3 saltpeter, sulfur powder and charcoal) reload them; black powder rounds are slower: pistol calibers about 15 % (about 0.82x the damage), rifle calibers 30 % (about 0.65x), 12 gauge 10 %. In the iron age a smithed case die draws new cases from brass ingots by the real weight of the case (40 9mm cases per ingot, 11 .50 BMG cases from 4 ingots), the iron Reloading Press loads a full batch, and blasting powder gives full power. The .22 LR is rimfire: it is never reloaded, new rounds come from the .22 LR rimfire die (60 per batch), and the spent cases melt down to brass in a crucible (so do tired cases). The steel-cased military 7.62x39 is made whole in the 7.62x39 die from an iron or steel ingot. Rockets still take iron, steel and four blasting powder. Every recipe is in the handbook entry of its round and on the handbook page "Handloading".

**Do I need a different round for every gun?**
Not in a new world. Simple Ammo is on by default: every pistol and submachine gun takes pistol rounds, nearly every rifle and machine gun takes rifle rounds, and .22, 12 gauge and .50 BMG stay separate. If you want a round for every caliber, turn Simple Ammo off on the Create World screen (Modern Arsenal tab). It is fixed once the world is made. A world played with an older version keeps its rounds; the server option `SimpleAmmo` can switch it, but nothing is converted, so rounds you already have would not load. For even fewer, turn off **Special ammunition** on the same screen: every gun then uses its standard round only, and an admin can turn it on again later (`/worldconfig maSpecialAmmo true`, then restart).

**I cannot smelt iron yet. Can I still get a gun?**
Yes: the survival goods trader may sell an M1911A1, a Marlin 39A (.22 LR) or a Winchester Model 21 (12 gauge) with their ammunition (traders stock a random pick of their list), and ruins hide rusted guns. Those four are also the iron-tier guns you can craft from iron parts; the M9, MP5, UMP45 and AK-47 need steel since 0.6.

**My Garand will not reload.**
A partly fired en-bloc clip cannot be topped up, like on the real rifle. Fire it empty (the clip pings out), or hold the reload key for half a second to eject the clip; its rounds go back into your inventory.

**Why does the Marlin (or the S&W, the Model 70, the Winchester 21) load one round at a time?**
They load like the real guns: through the tube, the open cylinder, the open bolt or the open barrels, round by round. Fire to close the action with what is loaded. The Marlins also need the lever worked after every shot, which the gun does for you between shots. The S&W throws out all six when you open it (unfired rounds go back to your bag), and the Winchester 21 only ejects the fired hulls.

**Is birdshot useless against deer?**
Mostly, yes: it is for small game. A hare at 20 m dies, a deer at 20 m takes about a fifth of its health, and past about 25 m the pattern thins out. Use buckshot, a slug or a rifle for deer.

**Do I need ConfigLib?**
No. ConfigLib is optional: if it is installed, the client settings also appear on its screen. Everything is also available through `.maconfig`.

## Controls

**Where did the R key go? / R does nothing or something else.**
Modern Arsenal uses R (reload), B (fire mode, and GL with an M203), N (ammo type), I (inspect), PageUp / PageDown (zero or leaf sight), V (bayonet thrust), Z (draw / stow) and F8 (test menu). The gun keys only act while a firearm is held; Z also acts with an empty hand while you wear a sling or holster, V only with a bayonet fitted, and both pass through otherwise. If another mod uses the same key while you hold a gun (Radial Menu uses hold-R and Catch Ledge uses R, for example; the symptom is that R neither reloads nor clears a jam), rebind either in Settings > Controls: search for "Modern Arsenal". On first join the mod can tell you which of your keys clash with other bindings.

**Why is the holster key Z and not G?**
G is the vanilla "sit down" key (the game reads it directly, so it would sit you down whatever we did) and X flips the hand slots. Z is unbound in vanilla. You can rebind it in Settings > Controls ("Modern Arsenal: draw / stow"). Z does nothing while you man the tripod; sneak or move to get off the gun first.

**Can I toggle aiming instead of holding the right mouse button?**
Yes: `AdsToggle` in the client settings (`.maconfig`).

**Why does the field of view change when I aim?**
Aiming zooms by changing the game's field-of-view setting. The original value is restored when you stop aiming, and after a crash on the next start. If you do not want any zoom, set `AdsZoomStrength` to 0 in the client settings (real scopes keep their zoom unless you also turn off `ScopeZoomAlways`).

**I removed the mod and my FOV / mouse sensitivity is odd.**
This can only happen if the game crashed while you were aiming and you removed the mod before the next start. Reset the field of view and mouse sensitivity in the game settings.

**The gun is in my hand but R does nothing.**
Check that the gun is not full, that you carry ammunition of the selected type (the ammo counter flashes red with a dry click when there is none for the selected type), and that no other mod grabbed the key. A jammed gun is cleared with R too.

## Gameplay

**Why is there almost no text on screen? How do I get the messages back?**
Since 0.4 the HUD is minimal. Jams, empty and broken guns and fire modes are shown by sound, a short twitch of the gun, a colored ammo counter (red: jammed, empty or broken; orange: nearly worn out), a warning triangle, a progress bar while you clear a jam, and fire-mode pips (1 semi, 3 burst, 5 auto). Only one short hint appears the first time you hold a gun. Set `HudTextFull` to true in the client settings (`.maconfig`) to get the old messages (`RELOAD [R]`, `! JAMMED [R] to clear` and the rest) and all first-use tips.

**Why does my gun jam?**
Guns wear with every shot and jam more as they wear; the AK-47 jams the most. Press R to clear a jam, repair at a Gunsmith Bench with a Gun Repair Kit. Servers can switch jamming off (`EnableJamming`).

**Can I limit the guns by age, for a steampunk or period game?**
Yes: the world setting **Gun era** (Create World screen, Modern Arsenal tab) caps the guns by the year they came out: no limit, up to 1918 (Lewis gun, SMLE, BAR), 1945, 1970 or 1990. A gun past the limit cannot be crafted and does not appear as a rusted find, in chests, in loot vessels or in trader stock; neither do the ammunition, primers, parts, attachments and grenades that only serve such guns, and their recipes are hidden. Guns you already own keep working, rusted guns you already found can still be restored, and nothing in the save is deleted. The setting is read when the server starts, so a change applies after a restart. The server option `EraLimit` overrides it (a year, 0 = follow the world, -1 = no limit). Creative mode and the test menu still give everything. Under the 1918 limit the starting kit gives a Lee-Enfield SMLE with 10 + 24 .303 rounds instead of a starter weapon that is too new (the Marlin 39A is from 1938). The years are listed in the handbook page "Gun era limit".

**Can I disable guns, or make PvP less deadly?**
Yes. Put gun ids in `DisabledGuns` (for example `["barrett", "rpg7"]`) in `ModConfig/modernarsenal.json`; they cannot be fired and their recipes are disabled. The guns are also taken out of trader stock and the rusted-gun loot roll at run time (`/arsenal reloadconfig` or `/arsenal config` applies a change; a trader already loaded shows a re-enabled gun again after a relog). Loot vessels destroyed by an explosion are not filtered, and such a gun cannot be fired anyway. For PvP, players have 15 HP, so snipers, close-range shotguns, the RPG and grenades kill in one hit by default. Recommended starting point: `PlayerDamageMult` 0.5 and `PlayerHeadshotMult` 0.7, or disable the heaviest guns.

**Do new players start with a gun?**
Yes, once. The first time a player joins a world in survival mode they get the world's **Starter weapon** (Create World screen, Modern Arsenal tab): by default a Marlin 39A (.22 LR) at half durability with 19 rounds in its tube and 100 loose .22 LR; the other choices are the M1911A1, S&W Model 27, Marlin 336, Lee-Enfield, Mosin-Nagant, Kar98k, Winchester Model 21, Remington 870 or none, each loaded and with loose rounds worth the same damage as the 100 .22 rounds. Dying or rejoining never gives another, and a creative player gets none. Server owners switch it off with `StartingKit` or replace it with a `StartingKitItems` list in `ModConfig/modernarsenal.json` (see the README), and `/arsenal startkit give|reset <player>` re-gives it or clears the marker.

**My shot went straight through a creature / did not count as a headshot. Why?**
Since 0.5 a bullet has to strike the creature's model (`PreciseHits`, on by default), not just its hitbox, which in vanilla is an upright, unrotated box that can be much bigger than the body (the polar bear's is 2.9 blocks tall). A round over a bear's back, between legs or beside a thin target flies on and can hit what is behind. Headshots count where the model's head is, not in the top of the box. Rounds that pass within `HitForgiveness` (0.08 blocks) of the model still hit. Server admins can switch back to the old hitbox rules with `/arsenal config PreciseHits false`, and `/arsenal hittest` compares both on the creature you look at. Creatures of other mods work too; ones whose model cannot be used keep their hitbox.

**Why did my shot go past the bear?**
Bullets hit the animal's actual body, not the invisible box the game selects it with. The box is taller and wider than the animal, so a shot over its back or between its legs flies on. Read the cues: a **puff** of dust, chips or splash where the bullet lands (behind or above the animal) means you missed it; the hit tick, a **thud** and a puff on the body mean a hit. Far puffs are larger and last longer so you can see them through a scope. The hit tick and the kill and headshot sounds come from the server, so if you hear none the server did not count the hit. Server admins can switch this off with `PreciseHits` false and tune `HitForgiveness`.

**Why do deer and other animals run when I shoot?**
Gunfire scares prey animals within its noise radius, and a bullet that passes close to a creature startles it even from a suppressed gun (hostile creatures turn towards you instead). Admins can turn this off with `NoiseScaresAnimals` and `NearMissStartles`. Fish, traders and villagers never flee, and an unhurt bear hunts you instead of running.

**Does crouching help?**
Yes: sneaking on the ground cuts hip and aimed spread to 70 % and calms the gun's sway; crouch-walking keeps half of that bonus. Servers change it with `CrouchSpreadMult` (1 turns it off). Recoil bloom and the shotgun pattern are not affected.

**The bosses die too fast / too slowly. What is `BossDamageMult`?**
It scales all Modern Arsenal damage (guns, grenades, rockets, 40 mm) against the Eidolon, Erel and the two rare-storm bosses. The default is 0.17 (it was 0.5 before 0.600.0-pre.1: guns killed the Erel in 5 to 10 seconds), so a fast gun needs about 15 to 20 seconds for the Erel and no storm boss dies to a single sniper headshot. Raise it to 1 for full-strength guns (about a sixth of the hits), or lower it to 0.12 for a hardcore server. A server that already has a `modernarsenal.json` is updated automatically: a saved 0.5 (the old default) becomes 0.17 and a saved 0.35 (the old hardcore value) becomes 0.12, once, with a log line. Any other value you set yourself is kept, and a 0.5 you set again afterwards stays. The [shots to kill table](HANDBOOK_TABLES.md#shots-to-kill) lists the hits per gun at 10, 50 and 100 m.

**Why do my shots land low at long range?**
Bullets are simulated with real muzzle velocity, drag and gravity (1 block = 1 m). Iron sights are zeroed at 100 m (pistols and shotguns 25 m), red dots at 50 m: beyond that the bullet drops. ACOGs and scopes can be zeroed from 100 to 600 m (the Barrett to 1000 m) with PageUp / PageDown while you hold the gun; the zero shows next to the ammo counter while you aim. Far shots also take time to arrive (about 0.4 s to 300 m with the M40A3), so lead moving targets. Servers that prefer instant shots set `BallisticsMode` to `"hitscan"`.

**Do bullets go through walls?**
Through soft ones, depending on the energy left: rifles go through a plank wall or a glass pane, a 9 mm through glass but rarely through a whole plank block, a .50 BMG through several wooden blocks; nothing goes through stone, brick or metal. Bodies too: rifles can pass through one target into the next, hollow points never do. Shallow hits on stone and metal ricochet.

**Why do the shotguns show 9 pellets, and what is #4 buck?**
A 00 buck shell carries 9 pellets (27 for #4 buck, 1 for a slug), as in real life, with the same total damage as before spread over the pellets. They scatter in a real choke pattern (SPAS-12 cylinder, Remington 870 modified; #4 is about 15 % wider), apart from your aiming error. In hitscan mode shells still fire 8 pellets. The "Falloff / range" numbers of the guns only matter in hitscan mode; in realistic mode damage follows the energy the bullet still has and the range is its real flight.

**Can I reload my spent brass?**
Yes, see the handbook page "Handloading" and the README: a reloading press, a bullet mould, priming compound, primers (six sizes), blasting powder (1 = 100 grains), lead by bullet weight and, for jacketed or armor-piercing loads, copper, brass or steel bits. Cases wear from once-fired to worn to tired to scrap, and the worse the case, the more of a batch splits. The standard 7.62x39 (and its AP and tracer) is steel-cased and Berdan-primed and cannot be reloaded; the brass-cased 7.62x39 and its hollow point can. Two presses: the copper-age crude press (5 rounds per craft, 10 for pistol calibers) and the iron Reloading Press (a full batch). New brass comes from the case dies.

**Do heads still come off?**
Heads burst into a spray of small bits; they no longer fly off whole. 9mm, .45 ACP, 5.56 and 7.62x39 never remove a head; the 7.62x51, slugs, close buckshot, the .50 AE at point blank and the .50 BMG can (the .50 BMG always). Limbs are rarer than in 0.3. Players are never dismembered.

**Do explosions break blocks?**
Yes, by material (default `ExplosionBlockDamage: "material"`): soil, gravel, sand, snow, wood, leaves and glass break and fly apart, brick only at the core of an RPG blast, stone, ore and metal never. Containers, reinforced blocks and land claims the shooter cannot build in are always safe. Set `ExplosionBlockDamage` to `off` to disable, or `all` for the vanilla rock blast (which skips the whole blast when it reaches a container or reinforced block).

**What is the test menu (F8)?**
A testing tool with seven tabs: Weapons, Ammo & explosives, Attachments & gear (also the sling, holster and tripod), Gun parts, Misc (handloading items, rusted guns, gun rack), Targets & creatures (target dummy and a creature spawner) and Utilities (infinite ammo, no durability loss, god mode, day / night, weather). Guns go to the hotbar, other items to the backpack. In this pre-release it is on by default for anyone with the `gamemode` privilege, which in singleplayer is you and on a server admins, moderators and creative-mode players (any role that has `gamemode`) (`TestMenuMode`: `"Off"`, `"Creative"` or `"Always"`, the default; set `"Creative"` or `"Off"` on a survival server if you prefer). `/arsenal kit` needs the `gamemode` privilege.

**Why is my M203 / M79 grenade a dud up close?**
The 40 mm HE fuze arms only after 14 to 27 m of flight (random per round), like the real M406, which also keeps you from blowing yourself up. A grenade that hits something sooner just breaks with a clank, and the round is lost. Servers can change the distance with `Launchers.ArmingMinM` and `ArmingMaxM` (0 and 0 makes point-blank shots explode). Buckshot (M576) has no fuze and works at close range.

**How do I use the M203?**
Fit it at a Gunsmith Bench on an M4A1 (the underbarrel slot, so no foregrip or laser). Press B until the mode reads GL; R then loads one round into the launcher (the rifle's magazine is untouched), N picks HE or buckshot for the next load, PageUp / PageDown set the leaf sight (50 to 350 m), and the left mouse button fires it. The M79 works the same way without the mode switch. 40 mm rounds cannot be reloaded.

**How do I man the tripod?**
Craft the M192 Tripod, set it on solid ground or on a wall (it faces the way you look), and right-click it with an M249 in hand to mount the gun. Then right-click the tripod to man it: the left mouse button fires, the right one aims, R reloads from your inventory and the view is limited to the real mount's arc (about 25 degrees each way, 17 up and 11 down). Sneak or any movement key lets go. Sneak + right-click with an empty hand takes the gun back, and the same on the empty tripod folds it. There is no prone pose in Vintage Story, so put the tripod on a wall or sandbag line one block high and stand behind it, or sit behind it on the ground. Only one gunner at a time, and only the M249 fits.

**Can I stab with my gun?**
Only the AK-47 and the M4A1 take a bayonet. Craft one (2 steel ingots and a plank for the 6Kh2, 2 steel ingots and a gun grip for the M9 bayonet), fit it at a Gunsmith Bench (remove the suppressor first: they share the muzzle), then press V. Rebind it in Settings > Controls if it clashes with another mod.

**I do not see other players' slung guns.**
They must wear the sling or holster in a bag slot (not just carry it in the inventory). Another mod that replaces the player shape can hide them.

**Why do my ears ring in a cave, and why only for the first shots?**
A loud unsuppressed shot in an enclosed space (a cave, a tunnel, a small room) rings your ears and briefly muffles the other game sounds. Only the first couple of shots do: the second rings about half as much and the third not at all, because you adapt while the shooting goes on. About 50 seconds without loud shots (25 s for half) and the next one rings fresh. Suppressed shots never ring. Turn it off with `EarRinging` (or lower `EarRingingVolume`, or switch off `MuffleAudio`) in the client settings.

**Why do I hear the shot after seeing the flash?**
Far gunshots arrive at the speed of sound (343 m/s: a shot 300 m away is heard almost a second late) and sound dull and rolling. Servers can switch it off with `SpeedOfSoundDelay` and `DistantGunshots`; you can switch the distant sounds off with `DistantGunshotSounds`.

**Can I turn the camera shake off?**
Yes: `CameraShakeIntensity` 0 in the client settings. It covers the rocket backblast, nearby blasts and the flashbang; gun recoil is server-controlled and not a shake.

**How do grenades work?**
Hold the right mouse button: your left hand pulls the pin and the fuse starts (3.5 s for the frag grenade, 1.8 s for the flashbang). Release to throw. Do not hold it too long.

**How do I set up the bipod of the BAR, the Lewis gun or the M249?**
Stand still and aim at a chest-high ledge (a block with a slab on top), or crouch behind a wall one block high and aim: the legs unfold by themselves with a click and recoil, sway and spread drop. Moving, sprinting, jumping or letting go of the aim folds them. There is no prone pose in Vintage Story, so the ground itself never counts. Servers: `EnableBipods` and the `Bipod...Mult` options.

**Why does smoke rise from my barrel after a long burst?**
That is barrel smoke: every gun smokes from the muzzle for a few seconds after sustained fire, more the hotter the barrel got (a machine gun after a belt or two). It is only a visual: the barrel heat never changes the rate of fire or the jam chance. Client setting `BarrelSmoke` turns it off.

**Can I turn the gore off?**
Yes. Each player: `GoreLevel` 0 in `.maconfig`. Servers: `Gore.GoreEnabled` false, or `Gore.MaxGoreLevel` to cap what clients can use. Players are never dismembered.

## Servers and updates

**Does every player need the mod?**
Yes: it is required on the server and on every client, and everyone needs the same version. The game refuses a client whose version differs from the server's, so a 0.600.0-pre.3 client cannot join a 0.700.0-pre.1 server or the other way round. Saves and settings carry over.

**How do I update safely?**
Back up the world and `ModConfig` first, replace the zip on the server and on all clients. New config options are added to your existing config automatically. The changelog states, per release, whether saves stay compatible and whether the server and clients must update together.

**What happens if I remove the mod?**
All Modern Arsenal items vanish from inventories, the Gunsmith Bench and Gun Rack become unknown blocks (a rack's contents are lost) and loot vessels return to vanilla behaviour. Back up first.

**Where is the server config, and how do I apply changes?**
`ModConfig/modernarsenal.json` in the VintagestoryData folder. Apply edits without a restart with `/arsenal reloadconfig` (needs `controlserver`), or change a single option with `/arsenal config <key> <value>`. `/arsenal status` shows what is active.

## Compatibility

**Which mods work with it?**
Modern Arsenal has no required dependencies and uses additive patches. Mods that replace the player shape remove the third-person gun poses; guns then use the vanilla one-handed pose. Armor and damage overhauls such as Combat Overhaul have not been tested in depth; ammo tiers map onto vanilla armor tiers. Tell us what you find.

## Known issues

Early pre-release 0.700.0-pre.1:

- Bullets end at unloaded chunks: about 380 m in singleplayer, a server's view distance otherwise. Longer shots need loaded terrain.
- Other players see your shots (flight, tracers) late by their own latency.
- Bullet holes appear up to your view distance (the terrain your client has loaded, at most 640 m): a hit beyond it cannot leave a hole because the block is not there on your client. Before 0.520.0-pre.3 holes stopped at the gore draw distance (64 m by default) and the debris at 160 m. A hole 300 m away is a speck of about 1 pixel, so you find it when you walk up to it.
- The soft smoke uses a custom shader: if it cannot be compiled, or `SoftSmoke` is off, the old square puffs are used.
- The tripod has no prone pose (Vintage Story has none): stand behind it on a wall one block high or sit on the ground.
- No 100 round Thompson drum (the 50 round Type L drum exists), no tripod for the MG 42 (the M192 takes the M249 only), no prone bipod (there is no prone pose) and no glow on hot barrels, one pattern for both barrels of the Winchester 21 and no camo finishes for the guns of walnut and blued steel (they get rusted versions).
- With a mod that replaces the player model, the third-person stab, draw and stow animations and the slung guns may not fit it (they are made for the vanilla seraph).
- While sprinting, the swinging right arm can brush the stock of a slung long gun for a moment (the head and shoulders stay clear).
- The distant gunshot sounds are derived from our own recordings and have not been tuned by ear. The muffle after a flashbang or a strong ear ring is on or off, its strength cannot be set.
- Multiplayer is barely tested (a scripted two-player session passes, but not every feature has been played with two people): please report desync, lag with many shooters, and other players' poses, slung guns and tripod gunners.
- Balance (damage, ranges, reload costs, drop rates) will change between pre-releases.

Older, still open:

- Models and textures are procedurally generated and stylised; some guns look blocky up close. Item placement on racks and shelves can be a little off.
- Other players hear a single reload sound for your reloads; only you hear the per-step sounds.
- Third-person poses are per weapon category: the left hand is a close fit per gun, not exact.
- `DisabledGuns` is applied to traders and ruin loot at run time; loot vessels destroyed by an explosion are not filtered (the gun still cannot be fired).
- A shader or renderer replacement mod may not draw the first-person view model, its arms or the decals correctly. Switch `KeepFpHands` on to use the vanilla hands.
- The translations are machine-drafted. Corrections are welcome (see [TRANSLATING.md](TRANSLATING.md)).

## Reporting bugs

Please include: the mod version, the game version, whether it happened in singleplayer or on a server, the mods you run, and the relevant log lines. Logs are in the VintagestoryData folder: `Logs/client-main.log` (client) and `Logs/server-main.log` (server or singleplayer host); lines from this mod start with `[ModernArsenal]`. For crashes also attach `client-crash.log` / `server-crash.log` if present.
