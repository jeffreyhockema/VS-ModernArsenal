# v053: Singleplayer crash with Real World (0.520.0-pre.4)

2026-12-15. The user ran MA 0.520.0-pre.4 (from v051-integration) with Real World 0.1.0 and Real World Asset Pack 0.1.0 (also dirtbike). The game crashed when they opened Singleplayer and when they created a new world. After they removed MA, everything worked again.

## Summary

- **Cause: MA.** Since pre.4, MA ships a `worldconfig.json` at the mod root. It has `worldConfigAttributes` (the world settings) but no `playStyles` key. In VS 1.22.7, two game loops iterate every mod's `WorldConfig.PlayStyles` without a null check, so a mod file without that key makes them throw a `NullReferenceException`.
- **Fix:** add `"playStyles": []` to `ModernArsenal/worldconfig.json`. That is the only change. The game reads world settings as before. There is no merge problem: playstyles from other mods are never lost, and with the fix the mod load order no longer matters.
- **Real World needs no change.** Its `worldconfig.json` has both keys.
- The released pre.3 (`main`) is not affected because it has no `worldconfig.json`. Every build from 65fee281 (the era limit, first in pre.4) onward is affected, including v051-integration and v053-integration before this fix.

## The user's logs

`%APPDATA%\VintagestoryData\Logs\Archive\`. The same mods were loaded in every session: game, creative, survival, dirtbike 0.301.0-pre.1, modernarsenal 0.520.0-pre.4, realworld 0.1.0, realworldassets 0.1.0.

| session | where it crashed |
|---|---|
| 2026-12-15_12_26_35 | client, Singleplayer screen: `GuiScreenSingleplayer.getHoverText` (line 339) ← `LoadSaveGameCells` ← `OnScreenLoaded` |
| 2026-12-15_12_35_16 | the same |
| 2026-12-15_12_36_01 | new world "foggy cave tales", playstyle realworld. The server got through GameReady and WorldReady (MA's self-tests OK), then crashed in the thread pool: `WorldAPI.get_CurrentPlayStyle` (line 31) ← `CreatePacketIdentification` ← `BuildServerAssetsPacket` |
| 2026-12-15_12_40_30 | the Singleplayer screen again (getHoverText) |

So "clicked Singleplayer and it crashed" covers two crash sites with the same cause.

## Root cause (decompiled VS 1.22.7)

`ModContainer` loads a mod's `worldconfig.json` with `JsonConvert.DeserializeObject<ModWorldConfiguration>(...)`. `ModWorldConfiguration` has two plain fields, `PlayStyle[] PlayStyles` and `WorldConfigurationAttribute[] WorldConfigAttributes`, with no defaults. A file without `"playStyles"` therefore gives `PlayStyles == null`. Nothing merges or replaces arrays: each mod keeps its own `ModWorldConfiguration`, and the game walks the list of mods.

Some readers in the game check for null and some do not:

| code | null check on `PlayStyles` |
|---|---|
| `Vintagestory.Common.WorldConfig` (Create World screen, the playstyle list) | yes (`mod.WorldConfig?.PlayStyles == null` → skip) |
| `ScreenManager` (line 614) | yes |
| **`Vintagestory.Server.WorldAPI.CurrentPlayStyle`** | **no** |
| **`GuiScreenSingleplayer.getHoverText`** | **no** |

That explains why creating the world worked and only later steps crashed.

```csharp
// WorldAPI.CurrentPlayStyle (server)
foreach (Mod mod in server.api.ModLoader.Mods) {
    if (mod.WorldConfig == null) continue;
    foreach (PlayStyle ps in mod.WorldConfig.PlayStyles)       // NRE when PlayStyles is null
        if (ps.Code == server.SaveGameData.PlayStyle) return ps;
}
```

- **Server: `CurrentPlayStyle`.** The loop returns at the first mod that defines the save's playstyle. Mods are ordered game, creative, survival, dirtbike, modernarsenal, realworld, …
  - For vanilla playstyles (surviveandbuild, creativebuilding, …), survival or creative answers before the loop reaches MA, so nothing happens.
  - For `realworld`, the loop has to pass MA first, and MA's null array throws.
  - In singleplayer, `BuildServerAssetsPacket` calls this on a thread-pool thread right after WorldReady (`CreatePacketIdentification` for the local client). An unhandled exception there kills the process.
  - On a dedicated server, the same call happens when a player joins (`SendServerIdentification`).
- **Client: `getHoverText`.** For every save in the list, the Singleplayer screen loops over every mod's `WorldConfigAttributes`, and for each one it loops over that mod's `PlayStyles`. MA has attributes and a null `PlayStyles`, so the screen crashes as soon as there is any save, whatever its playstyle. Before the 12:36 session the Saves folder was empty (the four current saves were created from 12:36 on), which is why the new-world path could be reached at all.

MA's code does not touch `CurrentPlayStyle` or the playstyle:
- `EraSystem`, `SimpleAmmoSystem` and `StarterWeapons` read `WorldConfig` attributes by key.
- `StartKitSystem` and `SimpleAmmoSystem` use `SaveGame.GetData` / `StoreData`.

The headless boot test never joins a player and never opens the Singleplayer screen, so it could not catch this.

## Fix

`ModernArsenal/worldconfig.json` now starts with `"playStyles": [],`. With an empty array, both loops simply find nothing in MA's entry and continue. The world settings (era limit, starter weapon, arms, Simple Ammo) are untouched. MA defines no playstyle, so the empty list is exactly what is meant. Vanilla's own worldconfig files always carry both keys.

Regression test: `tests/ModernArsenal.Tests/WorldConfigTests.cs`.
- It deserializes the shipped `worldconfig.json` into the game's own `ModWorldConfiguration` type, the same way `ModContainer` does.
- It asserts that `PlayStyles` and `WorldConfigAttributes` are not null.
- It runs both decompiled loops (CurrentPlayStyle and getHoverText) for `realworld` and `surviveandbuild`.
- Result: 107 passed in the filtered run with Era, StarterWeapon and SimpleAmmo.

**Note for the lead:** pre.4 is built from v051-integration, which has the same bug (its file has only `maEraLimit`). The same one-line change is needed there, or pre.4 has to ship from a branch that has this commit. I did not touch v051-integration (per the brief).

## Reproduction and verification in the real client

I used the user's Real World client rig (`VS Real World/tools/clientrig/rig.py`, at the lead's request instead of AutoShot):
- It starts a dedicated server with a fresh world in the playstyle from `REALWORLD_RIG_PLAYSTYLE`.
- The client joins from off-screen, and the window is never activated.
- The join runs `SendServerIdentification` → `CreatePacketIdentification` → `CurrentPlayStyle`. That is the same lookup that crashed the user's singleplayer start, but on the join path instead of the thread pool.

How the runs were set up:
- **Scratch copy of the rig**, with no change to the Real World repo. The rig's own shotbot source was newer than its build, and an unchanged rig would have rebuilt it inside their repo. I added one patch to the copy: `take_vs_lock` honours `VS_CLIENT_LOCK_HELD=1`, as Backrooms' rig does, so the run can hold vs-client.lock throughout.
- Root `%LOCALAPPDATA%\ma-clientrig`, port 42937. Port 42897 was in use by the Backrooms rig.
- **Mods:** a copy of `realworld_0.1.0.zip` (unpacked into the scratch mods dir, which the rig requires) and `realworldassets_0.1.0.zip`, plus the MA zip under test. Seed 424242.
- **Scenario:** no startup issues, `ready`, one shot, then `expect_no_log` for "Exception" and "NullReference".
- **Locks:** taken in the order realworld-rig-lane1.lock → vs-client.lock → ma-autoshot.lock, with the owner format from rig-locked.sh. All three were held for the 11-minute session, touched every minute, and released at 16:38. The scratch rig root was removed afterwards; its junction to the user's realworld data was unlinked first.

| run | MA | playstyle | result |
|---|---|---|---|
| A | pre.4 (the zip from v051-integration, the one the user had) | realworld | **reproduced**. The server logged `NullReferenceException at WorldAPI.get_CurrentPlayStyle() line 31 ← CreatePacketIdentification ← SendServerIdentification ← FinalizePlayerIdentification` and the client never got into the world. This is the user's stack, on the dedicated-server join path. |
| B | none | realworld | joins, with no exception |
| C | pre.4 with **only** `"playStyles": []` added to its worldconfig.json | realworld | joins, with no exception |
| D | pre.4 | surviveandbuild | joins, with no exception (vanilla playstyles are found in survival before the loop reaches MA) |
| E | v053-integration with the fix (`dist/`, 30 guns) | realworld | joins, with no exception. MA self-tests OK; era, Simple Ammo and starter kit all apply. |
| F | v053-integration with the fix | surviveandbuild | joins, with no playstyle exception. See the note below. |

In B, C and E, "expect_no_startup_issues" failed only on the vanilla warning "Call to RebuildLandClaimPartitions, but RegionSize is 0". That warning also appears without MA (B), and it is not related to this crash.

![v053 build, realworld world](img/v053-crash-singleplayer/E-v053-realworld.jpg)

**Not verified in the game: the Singleplayer screen (getHoverText).** The rig never shows the main menu, and opening that screen would need mouse and focus control, which the user doesn't want. The evidence for this path is:
- three crashes in the user's logs with the identical stack;
- the decompiled loop, which with the fix iterates over an empty array;
- the unit test that runs that loop on the shipped file.

**Unrelated observation, run F (open):**
- The client logged a non-fatal `Exception thrown during OnTesselation() of block entity BlockEntityWildFruitingBush` (vanilla `BEBehaviorFruitingBushMesh` → `TextureAtlasManager.AllocateTextureSpace`: index out of range). The bush is not rendered; the game goes on.
- It came from vanilla code during texture-atlas growth. It happened once, and not in D (same seed, pre.4) or E.
- I cannot attribute it to MA from one occurrence. The v053 build does add atlas textures, so atlas paging is a possible factor. Worth watching in later rig or boot runs.

## Recommendation for Real World

None needed. Its `worldconfig.json` has both `playStyles` (realworld) and `worldConfigAttributes`. The bug was MA's file together with VS's unchecked loops. Any other mod that ships a worldconfig.json without `playStyles` would break Real World worlds and the Singleplayer list in the same way, so Real World may want to know about it, but there is nothing for it to change.
