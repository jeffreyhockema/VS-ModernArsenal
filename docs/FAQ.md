# Modern Arsenal: FAQ and known issues

For the full feature list and settings see the [README](../README.md); release notes are in the [changelog](../CHANGELOG.md).

## Getting started

**How do I get my first gun?**
Three ways: buy an M1911 from the survival goods trader (or an M9 from the treasure hunter), find a rusted gun in a ruin's clay loot vessel and restore it at a Gunsmith Bench, or craft one. The handbook (H) has a "Modern Arsenal 01: Getting started" page and every gun's entry shows its recipe.

**How do I craft ammunition?**
A casing ingot (copper or brass; brass only for 5.56, 7.62x51 and .50 BMG), a lead ingot and blasting powder, laid out in the crafting grid. The recipe of each round is in its handbook entry. Special rounds (AP, HP, incendiary, slugs) cost one extra ingredient and yield fewer rounds. Rockets take iron, steel and four blasting powder.

**I cannot smelt iron yet. Can I still get a gun?**
Yes: the survival goods trader sells an M1911 with .45 and 9mm ammunition, and ruins hide rusted guns.

**Do I need ConfigLib?**
No. ConfigLib is optional: if it is installed, the client settings also appear on its screen. Everything is also available through `.maconfig`.

## Controls

**Where did the R key go? / The reload key does something else.**
Modern Arsenal uses R (reload), B (fire mode), N (ammo type), I (inspect) and F8 (test menu). They only act while a firearm is held. If another mod uses the same key while you hold a gun (Radial Menu uses hold-R, for example), rebind either in Settings > Controls: search for "Modern Arsenal". On first join the mod can tell you which of your keys clash with other bindings.

**Can I toggle aiming instead of holding the right mouse button?**
Yes: `AdsToggle` in the client settings (`.maconfig`).

**Why does the field of view change when I aim?**
Aiming zooms by changing the game's field-of-view setting. The original value is restored when you stop aiming, and after a crash on the next start. If you do not want any zoom, set `AdsZoomStrength` to 0 in the client settings (real scopes keep their zoom unless you also turn off `ScopeZoomAlways`).

**I removed the mod and my FOV / mouse sensitivity is odd.**
This can only happen if the game crashed while you were aiming and you removed the mod before the next start. Reset the field of view and mouse sensitivity in the game settings.

**The gun is in my hand but R does nothing.**
Check that the gun is not full, that you carry ammunition of the selected type (the ammo display says what is missing), and that no other mod grabbed the key. A jammed gun is cleared with R too.

## Gameplay

**Why does my gun jam?**
Guns wear with every shot and jam more as they wear; the AK-47 jams the most. Press R to clear a jam, repair at a Gunsmith Bench with a Gun Repair Kit. Servers can switch jamming off (`EnableJamming`).

**Can I disable guns, or make PvP less deadly?**
Yes. Put gun ids in `DisabledGuns` (for example `["barrett", "rpg7"]`) in `ModConfig/modernarsenal.json`; they cannot be fired and their recipes are disabled. The guns are also taken out of trader stock and the rusted-gun loot roll at run time (`/arsenal reloadconfig` or `/arsenal config` applies a change; a trader already loaded shows a re-enabled gun again after a relog). Loot vessels destroyed by an explosion are not filtered, and such a gun cannot be fired anyway. For PvP, players have 15 HP, so snipers, close-range shotguns, the RPG and grenades kill in one hit by default. Recommended starting point: `PlayerDamageMult` 0.5 and `PlayerHeadshotMult` 0.7, or disable the heaviest guns.

**My shot went straight through a creature / did not count as a headshot. Why?**
Since 0.5 a bullet has to strike the creature's model (`PreciseHits`, on by default), not just its hitbox, which in vanilla is an upright, unrotated box that can be much bigger than the body (the polar bear's is 2.9 blocks tall). A round over a bear's back, between legs or beside a thin target flies on and can hit what is behind. Headshots count where the model's head is, not in the top of the box. Rounds that pass within `HitForgiveness` (0.08 blocks) of the model still hit. Server admins can switch back to the old hitbox rules with `/arsenal config PreciseHits false`, and `/arsenal hittest` compares both on the creature you look at. Creatures of other mods work too; ones whose model cannot be used keep their hitbox.

**Why do my shots land low at long range?**
Bullets are simulated with real muzzle velocity, drag and gravity (1 block = 1 m). Iron sights are zeroed at 100 m (pistols and shotguns 25 m), red dots at 50 m: beyond that the bullet drops. ACOGs and scopes can be zeroed from 100 to 600 m (the Barrett to 1000 m) with PageUp / PageDown while you hold the gun; the zero shows next to the ammo counter while you aim. Far shots also take time to arrive (about 0.4 s to 300 m with the M40A3), so lead moving targets. Servers that prefer instant shots set `BallisticsMode` to `"hitscan"`.

**Do bullets go through walls?**
Through soft ones, depending on the energy left: rifles go through a plank wall or a glass pane, a 9 mm through glass but rarely through a whole plank block, a .50 BMG through several wooden blocks; nothing goes through stone, brick or metal. Bodies too: rifles can pass through one target into the next, hollow points never do. Shallow hits on stone and metal ricochet.

**Do explosions break blocks?**
Yes, by material (default `ExplosionBlockDamage: "material"`): soil, gravel, sand, snow, wood, leaves and glass break and fly apart, brick only at the core of an RPG blast, stone, ore and metal never. Containers, reinforced blocks and land claims the shooter cannot build in are always safe. Set `ExplosionBlockDamage` to `off` to disable, or `all` for the vanilla rock blast.

**What is the test menu (F8)?**
A creative testing tool (spawner, god mode, infinite ammo, items). By default only players in creative mode can open it (`TestMenuMode`: `"Off"`, `"Creative"` or `"Always"`; on a survival server set `"Off"` if you prefer). `/arsenal kit` needs the `gamemode` privilege.

**Can I turn the gore off?**
Yes. Each player: `GoreLevel` 0 in `.maconfig`. Servers: `Gore.GoreEnabled` false, or `Gore.MaxGoreLevel` to cap what clients can use. Players are never dismembered.

## Servers and updates

**Does every player need the mod?**
Yes: it is required on the server and on every client, and everyone needs the same version.

**How do I update safely?**
Back up the world and `ModConfig` first, replace the zip on the server and on all clients. New config options are added to your existing config automatically. The changelog states, per release, whether saves stay compatible and whether the server and clients must update together.

**What happens if I remove the mod?**
All Modern Arsenal items vanish from inventories, the Gunsmith Bench and Gun Rack become unknown blocks (a rack's contents are lost) and loot vessels return to vanilla behaviour. Back up first.

**Where is the server config, and how do I apply changes?**
`ModConfig/modernarsenal.json` in the VintagestoryData folder. Apply edits without a restart with `/arsenal reloadconfig` (needs `controlserver`), or change a single option with `/arsenal config <key> <value>`. `/arsenal status` shows what is active.

## Compatibility

**Which mods work with it?**
Modern Arsenal has no required dependencies and uses additive patches. Mods that replace the player shape remove the third-person gun poses; guns then use the vanilla one-handed pose. Armour and damage overhauls such as Combat Overhaul have not been tested in depth; ammo tiers map onto vanilla armour tiers. Tell us what you find.

## Known issues

- Models and textures are procedurally generated and stylised; some guns look blocky up close. Item placement on racks and shelves can be a little off.
- Game audio is not muffled during a flashbang (only the tinnitus plays).
- Other players hear a single reload sound for your reloads; only you hear the per-step sounds.
- Third-person poses are per weapon category: the left hand is a close fit per gun, not exact.
- `DisabledGuns` is applied to traders and ruin loot at run time; loot vessels destroyed by an explosion are not filtered (the gun still cannot be fired).
- A shader or renderer replacement mod may not draw the first-person view model, the gloved arms or the decals correctly. Switch `KeepFpHands` on to use the vanilla hands.
- The translations are machine-drafted. Corrections are welcome (see [TRANSLATING.md](TRANSLATING.md)).

## Reporting bugs

Please include: the mod version, the game version, whether it happened in singleplayer or on a server, the mods you run, and the relevant log lines. Logs are in the VintagestoryData folder: `Logs/client-main.log` (client) and `Logs/server-main.log` (server or singleplayer host); lines from this mod start with `[ModernArsenal]`. For crashes also attach `client-crash.log` / `server-crash.log` if present.
