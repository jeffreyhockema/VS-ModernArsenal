# Modern Arsenal - Compatibility Matrix

Target: Vintage Story 1.22.7. Modern Arsenal (MA) is standalone (no dependencies).

Research date: 2026-11-21. Sources: mods.vintagestory.at listings and search snippets
(some pages were cached/stale), the VS wiki. Anything not confirmed is marked
"unverified". Version numbers below must be re-checked on the mod page before testing.

MA inputs that can collide: R reload, B fire mode, N ammo type, I inspect, F8 test menu,
client chat command .maconfig. MA handlers pass keys through when no gun is held.

MA touches: first-person view-model renderer, third-person seraph animations (JSON patch of
game:shapes/entity/humanoid/seraph-faceless.json and game:entities/humanoid/player.json),
own server-side hit resolution (damage), loot-vessel loot, trader patches, gore on
creatures, ConfigLib patch file config/configlib-patches.json.

## How to test

Boot test (headless server, our zip plus every zip in the folder you pass; fails on
[Error]/[Fatal] log lines):

    powershell -File tools\merge\boot-test.ps1 -ExtraMods <folder with the extra mod zips>

The folder is yours to fill; the tool never downloads anything. Use one folder per
combination (e.g. extras\co, extras\xskills, extras\carryon) so a failure is attributable.
Check each mod's dependency list: add Overhaul lib for Combat Overhaul, XLib (and
whatever the XSkills listing names) for XSkills.

Client test: install our zip plus the mod(s) in the Mods folder, create a fresh creative
and a fresh survival world, and run the per-mod checklist below. Record results in the log.

Local state checked (read-only) on this machine:
- Mods folder (AppData\Roaming\VintagestoryData\Mods): backroomsss_0.700.0-pre.14,
  bedspawnv2_1.6.4, BetterProspecting_1.7.0, BetterRuinsv0.5.7, biomes_2.0.0-rc.1,
  CommonLib_VS1.21.1_net8_v2.8.0, modernarsenal_0.2.0, PlayerCorpse_VS1.21.1_net8_v1.12.0,
  retrocarnage_0.1.0-pre.1, th3dungeon_0.4.5, Th3DungonTopEntrance_0.4.2.
- None of Combat Overhaul, Overhaul lib, XSkills, XLib, ConfigLib, Carry On, Primitive
  Survival, Butchering, Radial Menu, Maltiez/Gearlock Firearms are installed locally.
  BetterRuins 0.5.7 is installed (newer than the 0.4.1 seen on the cached listing).
- %APPDATA%\VintagestoryData\ModsByServer: does not exist.
- Note: the Mods folder also holds a Backrooms mod (user's other project); leave it alone,
  and do not run boot tests against the live Mods folder.

## Summary matrix

| Mod | Tested version | Keybind overlap | Overlap risk | Boot test | Client test | Date |
|---|---|---|---|---|---|---|
| Combat Overhaul (+ Overhaul lib) | none yet (fork 0.18.3 is the 1.22 build; Maltiez original 0.14.1 lists 1.21 only) | unverified (CO binds not found) | HIGH (player shape/anims, damage/armour, first-person, ranged) | not run | not run | - |
| XSkills (+ XLib) | none yet (xSkills Fork 1.0.2 lists 1.22.0 pre/rc only) | unverified | MEDIUM (skill hooks on damage/loot) | not run | not run | - |
| ConfigLib | none yet (listing: 1.13.2 for 1.22.0-pre.1..1.22.7) | none known | LOW (we ship a patch file) | not run | not run | - |
| Carry On | none yet (page shows 1.8.0-pre.1; 1.22 build unverified) | unverified (default key not found) | MEDIUM (hands/anim slots) | not run | not run | - |
| Primitive Survival | none yet (5.1.4 per third-party wiki; 5.0.5 on cached page) | none known | LOW-MEDIUM (entity behaviours, loot, traps) | not run | not run | - |
| Butchering | none yet (1.13.3 for 1.22.2; 1.14.0 referenced elsewhere) | none known | LOW-MEDIUM (animal death/gore) | not run | not run | - |
| BetterRuins | 0.5.7 installed locally (0.4.1 on cached listing) | none known | MEDIUM (loot vessel contents) | not run | not run | - |
| Radial Menu | none yet (1.0.3, listed for 1.21.0, flagged outdated) | R (hold) - CONFLICTS with MA reload | HIGH for keys | not run | not run | - |
| Maltiez Firearms / Gearlock Firearms | none yet | unverified | HIGH (competing gun mod, shared CO/Overhaul lib) | not run | not run | - |

## Combat Overhaul (+ Overhaul lib)

Version: Maltiez original page shows 0.14.1 for 1.21.0-pre.1..1.21.6 (not 1.22). The 1.22
option found is "Combat Overhaul Fork" (Alodh), recommended download 0.18.3 for
1.22.0..1.22.3. Overhaul lib listing: 1.22.0-pre.1..1.22.2 (may be outdated; 2.0.8 seen in
one snippet). Original requires Overhaul lib; Rubberbandaid recommended. 1.22.7 support
is unverified for all of these.

Keybinds: unverified. No default list found on the mod pages; read the in-game Controls
screen after install and record it here.

Overlap risks:
- Replaces/extends the player entity behaviours (stats, armour layers, damage types) and
  likely the player shape/animations (CO melee/ranged animations; "CO Reanimated" variants
  exist). Our seraph shape and player.json patches may collide or be overridden depending
  on load order. Unverified which files CO patches.
- Damage/armour: CO has its own damage-tier and armour model. Our server-side hit
  resolution may bypass or double-apply it. A Combat Rebalance comment reports the 1.22 CO
  fork prevents armour stats from fully applying (single user report, unverified).
- First-person: Overhaul lib notes Immersive First Person interaction with aiming.
  Our custom view-model renderer may fight CO's weapon-model aiming.
- Ranged weapons: CO ranged use its own aim/fire input handling; with CO's own gun mod
  (Maltiez Firearms) it competes with MA directly.

Risks: armour not reducing MA damage (or reducing it wrongly); both animation sets
active at once; mouse-button handling when a gun is held.

Client checklist (5 min):
1. Fresh survival world; give self an MA gun; confirm first-person view-model draws.
2. Fire, reload with R, switch fire mode B, ammo type N, inspect I.
3. Shoot a drifter while wearing armour; confirm damage is reduced as expected, no errors.
4. Swing a CO melee weapon, then draw a CO bow; confirm MA gun anims do not bleed over.
5. Third person: confirm two-handed gun pose and CO poses both look right.
6. Break a loot vessel; confirm loot spawns.
7. Check client-main.log for [Error].

## XSkills (+ XLib)

Version: original XSkills/XLib: newest file found is old (XLib 0.7.1 snippet, 2023);
1.22 working status is unconfirmed (forum reports of failures on 1.22 pre-releases; null
reference crashes in asset loading reported Oct 2025). Community "xSkills Fork" 1.0.2 lists
1.22.0-pre.1..1.22.0-rc.10 and needs imGui, xLib, xSkills Gilded. Any 1.22.7 support:
unverified.

Keybinds: unverified (XSkills has a skill/ability GUI hotkey; exact key not confirmed).

Overlap risks: XSkills hooks damage and loot events (hunting/combat XP, extra drops);
shoots from our server-side hit resolution may not trigger its XP/damage hooks because
we do not use the vanilla projectile path. Extra drops on animals may interact with gore.

Risks: startup crash independent of MA; no XP for gun kills (cosmetic, not a bug in MA).

Client checklist:
1. Boot with XLib/XSkills; confirm no load error before testing MA.
2. Fire, reload R, kill a hare; confirm drops and no exceptions.
3. Open the XSkills GUI; confirm its hotkey does not equal B/N/I/R.
4. Hit a drifter; confirm damage numbers sane.

## ConfigLib

Version: listing "Config lib 1.13.2" for 1.22.0-pre.1..1.22.7 (another page snippet shows
an older 1.4.3; treat the 1.13.2 listing as current but verify). A third-party page claims
a "malicious code incident" and retractions; unverified, verify versions from the official
mod page only. ConfigKit is a different mod that says not to install alongside ConfigLib.

Keybinds: none known as a default. (ConfigLib opens via the mod menu / chat; unverified.)

Overlap risks: MA ships config/configlib-patches.json. Wrong schema or a duplicated setting
name would break the ConfigLib screen or log errors at load. Settings also reachable via
the client chat command .maconfig; both paths should show the same values.

Client checklist:
1. Open the ConfigLib screen; confirm an MA section appears with all settings.
2. Change a value (e.g. HUD option), apply, confirm effect; restart and confirm it persisted.
3. Run .maconfig; confirm it reports the same value.
4. Without ConfigLib installed, confirm MA still loads and .maconfig works.

## Carry On

Version: mod page shows 1.8.0-pre.1 (Oct 2024, for 1.20); CarryOnLib lists a build for
1.22.0..1.22.3 with version bumped to match CarryOn, so a newer Carry On exists but its
number is unverified. 1.22.7 support unverified.

Keybinds: unverified (default carry key not found; configured in the in-game Controls).
A comment notes carry did not work with some right-mouse remaps.

Overlap risks: Carry On adds carried-block behaviour to the player (entity behaviours, hand
slots, its own animation set, and right-click/sneak interaction). It overrides use of
hands; our first-person view-model and two-handed third-person pose may clash with the
carry pose. Right-click interactions could fight gun aim/fire.

Client checklist:
1. Carry a chest/barrel; confirm that an MA gun cannot be fired or the gun is stowed cleanly.
2. Hold a gun, try to pick up a block; confirm no stuck animation or lost item.
3. Put the block down; confirm the gun view-model returns and fires.
4. Third person: confirm carry pose and gun pose do not stack.

## Primitive Survival

Version: 5.1.4 per a third-party wiki checked 2026-10-14 (listed for all 1.22.x through
1.22.7); the cached mod page shows 5.0.5 for 1.22.0-pre.1..1.22.1. Author warns 5.0.x is
only partially compatible with earlier worlds. Use fresh worlds.

Keybinds: none known.

Overlap risks: adds entity types and behaviours (snares, traps, new creatures), plus loot
and drops. Our gore and hit resolution apply to creatures; modded entities may lack the
expected hitbox/attributes and trip gore code. Loot-table patches could collide with our
loot-vessel patches (unverified which tables it edits).

Client checklist:
1. Shoot a Primitive Survival creature (if present) and a vanilla one; check gore and hit.
2. Shoot a creature caught in a snare/trap; confirm no exception.
3. Break a loot vessel; confirm normal loot.

## Butchering

Version: Butchering 1.13.3 listed for 1.22.2 (a compat patch references 1.14.0+, so
newer exists; unverified). A separate ButcheringXSkillsXP mod exists.

Keybinds: none known (butchering uses a held tool on a dead animal).

Overlap risks: butchering operates on dead-entity corpses; our gore may alter the corpse
(dismember, remove parts, change drops) and break butchering. Entity shape changes from
gore could leave no butchering interaction.

Client checklist:
1. Shoot a pig/hare; confirm corpse remains interactable.
2. Butcher it with a knife; confirm drops are correct (with and without gore effects).
3. Repeat with a headshot kill and a limb hit.

## BetterRuins

Version: 0.5.7 installed locally; cached listing showed 0.4.1. Game-version tag
unverified. Its settings appear through ConfigLib. BR Extension Pack (durability) targets
1.22.0..1.22.4.

Keybinds: none.

Overlap risks: replaces/extends ruins and loot randomizers; we patch loot vessels. If both
alter the same vessel loot tables, either our guns/ammo never show up or the other mod's
loot is overwritten. Patch ordering unverified.

Client checklist:
1. In a BetterRuins ruin (creative teleport), break loot vessels (10+); confirm items spawn
   and some MA ammo/loot appears at an expected rate.
2. Confirm no [Error] about missing loot codes in server-main.log.

## Radial Menu

Version: 1.0.3 (Aug 2025), listed for 1.21.0, flagged outdated. 1.22.7 unverified.

Keybinds: R, held. Menu stays open while R is held; releasing closes it. Buttons are
unassigned by default ("hold shift to configure"), one comment says to hold R then Shift.

Overlap risks: direct conflict with MA reload (R). Both would react to the same key.

Client checklist:
1. With no gun held, hold R; confirm the radial menu opens.
2. Hold an MA gun, press R; confirm reload runs, and note whether the radial menu opens too.
3. Rebind Radial Menu or MA reload in Controls; confirm each works independently.
4. Check that using the radial menu does not leave the gun in a stuck state.

## Maltiez Firearms / Gearlock Firearms (competing gun mods)

Version: Maltiez Firearms page snippet shows 0.5.2 for 1.19.4 (stale; other mods cite
0.14.0+ requiring Overhaul lib). Gearlock Firearms is a separate listing (show/mod/60282,
version unverified). 1.22.7 support unverified for both.

Keybinds: unverified.

Overlap risks: same shared surfaces as MA (gun items in hand, ammo handling, player
animations, damage). Maltiez Firearms builds on Overhaul lib/CO. Not an intended
combination; test only to confirm MA does not break the other mod's guns (and vice versa).

Client checklist:
1. Hold each mod's gun alternately; confirm correct view-model and fire for each.
2. Reload key behaviour with the other mod's gun in hand (we should pass R through).
3. Confirm no duplicated item codes or lang errors in the logs.

## Known conflicts and mitigations

| Conflict | Mitigation |
|---|---|
| Radial Menu hold-R vs MA reload (R) | MA handlers pass keys through when no gun is held. With a gun held both react; rebind one in Controls. Document in release notes. |
| CO / CO Reanimated player shape and animation patches vs our seraph-faceless.json / player.json patch | Test load order; consider moving our patches to the later "after" dependency or adding weight to the patch. Check which of the two animation sets wins. |
| CO armour model vs our server-side hit resolution | Verify armour is consulted in our damage path; confirm CO damage-type mapping. |
| XSkills hooks on vanilla damage/loot not firing for gun kills | Cosmetic; note in docs. Optionally raise a vanilla-style damage source. |
| Carry On hand/animation slot | Do not fire while carrying; verify carry state check in the gun handler. |
| Loot-vessel patches vs BetterRuins | Verify patch order and that both mods' entries survive. |
| Butchering vs gore on corpses | Verify corpses remain interactable; make gore cosmetic or conditional if broken. |
| ConfigLib schema or duplicate names | Boot test with ConfigLib; validate config/configlib-patches.json. |
| Stale mod listings (1.21 only) | Prefer boot test on 1.22.7 before client test; "not run" until done. |

## Results log template

Copy a block per test run.

    Date:
    MA version / zip:
    VS version: 1.22.7
    Mods under test (name + exact version):
    Test type: boot | client
    Command / world type:
    Result: pass | fail | partial
    [Error]/[Fatal] lines (paste first 5):
    Checklist items failed:
    Keybinds observed (mod: key):
    Notes / follow-ups:
