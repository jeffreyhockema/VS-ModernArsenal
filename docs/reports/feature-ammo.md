# Feature: ammo types and armour penetration

Grounded survival: special ammo is situational and costs more. Everything is server-authoritative (the loaded type lives on the gun stack).

## Verified VS 1.22.7 facts (decompiled)
- Player armour (`ModSystemWearableStats.handleDamaged`, server, blunt / piercing / slashing damage, not Internal / Suicide): per tier `1..DamageTier` the armour loses `perTierFlatDamageReductionLoss[0|1]` and `perTierRelativeProtectionLoss[0|1]` (index 1 once the tier exceeds `protectionTier`), and wears by `0.5 + damage * max(0.5, (tier - protTier) * 3)`. Vanilla armour has `protectionTier` 0 to 4 and loses 1.5 to 7.5 % relative protection per tier above its own, so the tier gap alone is modest; that is why the types also carry an explicit `armouredMult`.
- Creatures: no vanilla creature has armour tiers or damage resistances (only knockback resistance). The hook `attributes.armoured: true` in an entity JSON makes `armouredMult` apply to it (for other mods).
- `Entity.Ignite()` and `IsOnFire` exist (server `Ignite()` sets the synced `onFire` flag, burns 12 s at 0.5 dmg/s, fire damage is `EnumDamageType.Fire`, so armour ignores it). Incendiary rounds call it on a hit (config `IncendiaryIgnites`). No block ignition was added.
- Grid recipes do not match mirrored layouts (checked in `GridRecipe`), so the generator only asserts that no two ammo layouts are identical.

## Design table
Item codes: standard `ammo-<caliber>` (FMJ), special `ammo-<caliber>-<type>`. Table source: `tools/datagen/ammo-types.js` (written into `attributes.ammo` of each item).

| Caliber | FMJ tier | AP | HP | INC | other |
|---|---|---|---|---|---|
| 9mm | 2 | 3 | 1 | | |
| .45 ACP | 2 | | 1 | | |
| .50 AE | 3 | 4 | 2 | | |
| 5.56 | 3 | 4 | 2 | 3 | |
| 7.62x39 | 3 | 4 | 2 | 3 | |
| 7.62x51 | 4 | 6 | 3 | 4 | |
| .50 BMG | 5 | 6 | | 5 | |
| 12 ga | 1 (buckshot, tag BUCK) | | | 1 (dragon's breath) | slug tier 3 |
| rocket | - | | | | |

Multipliers: AP x0.85 damage, x1.15 vs armoured; HP x1.25 damage, x0.75 vs armoured, no penetration; INC x1.1 damage + ignite; slug 1 projectile, x7 damage per pellet value, x2.2 range, x0.4 spread, min damage 0.5.

Recipes (extra ingredient in an extra row, fewer rounds than the standard recipe):

| Type | Extra | Yield (standard in brackets) |
|---|---|---|
| 9mm AP / HP | steel ingot, brass / lead ingot | 12 / 22 (30) |
| .45 HP | lead | 18 (24) |
| .50 AE AP / HP | steel + brass / lead | 5 / 9 (12) |
| 5.56 AP / HP / INC | steel / lead / sulfur | 10 / 18 / 12 (24) |
| 7.62x39 AP (brass) / HP / INC | steel / lead / sulfur | 8 / 15 / 10 (20) |
| 7.62x51 AP / HP / INC | steel / lead / sulfur | 6 / 12 / 8 (16) |
| .50 BMG AP / INC | steel / sulfur | 2 / 3 (5) |
| 12 ga slug / dragon's breath | lead / sulfur instead of the lead shot | 8 / 8 (12) |

Trader: `patches/traders.json` adds 9mm HP (price 9) and 9mm AP (price 14) to the survival goods trader.

## Behaviour
- Gun stack attributes (server-written): `ma:ltype` loaded type, `ma:stype` selected type (absent = fmj).
- `FirearmStats.Compute` applies the effective type last (loaded rounds; the selected type while empty): damage, range, falloff, spread, min damage, `Pellets`, `Penetration` (0 for HP), `DamageTier`, `Ammo`. Client and server compute the same numbers; the client refreshes its stats at fire time if the loaded type changed.
- `ShotResolver`: `DamageTier = stats.DamageTier` (was a flat 3), `armouredMult` when `IsArmoured(target)` (worn head/body/leg armour with durability, or `attributes.armoured`), `Ignite()` on a hit for incendiary rounds, hits per ray from `stats.Penetration`. `FirearmServer.HandleFire` parses `stats.Pellets` directions (slug = 1).
- Reload: selected type; an empty gun falls back to the next type you carry (message `ammo-fallback`); with rounds loaded and the selected type gone it refuses (`ammo-none-left`). Another type than the loaded one is a swap: full reload time (allowed with a full magazine), and the old rounds return to the inventory as their type when the first new round is loaded (no return in creative). Works for magazines and shell-by-shell guns.
- Cycle key `N` (`modernarsenal-ammotype`, rebindable) sends `GunAction.CycleAmmo`; the server picks the next type with rounds in the inventory (any existing type in creative), or shows `ammo-no-other`. Ignored while reloading and when `EnableAmmoTypes` is false.
- HUD: a type line under the ammo count: the loaded tag (selected tag while empty) and `FMJ  >  AP` when another type is queued; hidden for calibers with a single type. Tooltips: the ammo item shows type, armour tier and the changes; the gun shows loaded type, tier and the next-reload type.
- Gunsmith: surplus rounds of a removed extended magazine come back as the loaded type.
- `EnableAmmoTypes=false`: the special recipes are disabled (`ArsenalConfig.ApplyDisabledRecipes`), special rounds are not counted or loadable, the loaded type is ignored (fmj numbers), the cycle key does nothing. `IncendiaryIgnites=false` keeps the damage bonus but no fire.

## Files changed
New: `src/Shared/AmmoTypes.cs`, `tools/datagen/ammo-types.js`, `tools/texgen/ammo-types.js`, `docs/lang-keys-ammo.json`, 5 textures `textures/item/ammo/{tip-ap,tip-hp,tip-inc,shell-slug,shell-inc}.png`, this report.
Code: `Shared/AmmoUtil.cs` (type-aware count / take / give / available types), `Shared/ArsenalAttr.cs`, `Shared/GunStackUtil.cs`, `Shared/FirearmStats.cs`, `Config/ArsenalConfig.cs`, `Firearms/Server/{FirearmServer,ShooterState,ShotResolver}.cs`, `Firearms/Net/FirearmPackets.cs` (`GunAction.CycleAmmo`), `Firearms/Client/{FirearmClient,HudAmmo}.cs`, `Firearms/{MAItemAmmo,MAItemFirearm}.cs`, `Gunsmith/InventoryGunsmith.cs` (one line), `Debug/TestCatalog.cs` (ammo ordering).
Data: `tools/datagen/gen.js` (ammo block, recipes with a layout-uniqueness assertion, lang, handbook guide section and controls text), `tools/merge/merge-transforms.js` (ammo ByType transforms for every code, tip / hull texture overrides), `patches/traders.json`, regenerated `itemtypes/ammo.json`, `recipes/grid/ammo-*.json`, `lang/en.json`. Docs: README (controls, crafting, config, "Ammo types and armour"), DESIGN (ammo section, attributes, config, hotkeys).

Textures: AP black tip, HP copper, INC red tip, slug olive hull, dragon's breath orange hull. 9mm, 7.62x51 and .50 AE bullets use a single jacket texture, so their whole bullet is recoloured; 5.56, 7.62x39, .50 BMG and .45 recolour only the tip.

## Verification
Debug build into separate dirs (0 errors, dirs removed), `validate-json` OK, `validate-refs` 0 errors, Release build via `build.ps1`, `boot-test.ps1` `errors=0`. Not tested in game.

## In-game test checklist
1. `/arsenal kit` (or the test menu): ammo of all types appear; names, icons (coloured tips), tooltips list type, armour tier and effects.
2. Craft each special recipe in survival (handbook shows them); yields as above; no recipe collides with the standard ones.
3. Hold an M4A1 with FMJ loaded: HUD shows `FMJ`. Carry AP and HP too, press N: the line becomes `FMJ  >  AP`, then `>  HP`, then back; with only one type, a "No other ammo type" message.
4. Press R with another type queued: full reload time, the loaded rounds return to the inventory as FMJ, the gun now shows AP; the gun tooltip says armour tier 4.
5. Empty the selected type while the gun is empty: R loads the next carried type and shows the fallback message. With rounds still loaded and the selected type gone: "No X rounds left" and nothing happens.
6. Shotgun: slug loads shell by shell, one projectile, tight spread, long range, headshots work; buckshot unchanged. Swap buckshot to slug with shells loaded: they return as buckshot.
7. HP: noticeably higher damage on a drifter than FMJ. (HP never penetrates, but only the Barrett has penetration and .50 BMG has no HP, so this is only visible through `GunOverrides`-free code paths: nothing to test; Barrett with AP / INC still penetrates 2 targets.)
8. Armour (PvP or an armoured test player): HP deals clearly less than FMJ, AP more; check armour wear.
9. Incendiary on a drifter: it burns (flames, light) for about 12 s; `IncendiaryIgnites: false` stops the fire.
10. `EnableAmmoTypes: false` + `/arsenal reloadconfig`: special recipes vanish, special rounds are ignored by reload, N does nothing, the gun uses FMJ numbers.
11. Creative mode: N cycles through every existing type of the caliber and reloads never consume items; swapping gives nothing back.
12. Rebind N under Settings > Controls ("Cycle ammo type"); check no conflict with other mods; the handbook guide shows the "Ammunition types" section.
13. Old stacks: an existing `ammo-556` stack and a gun saved before this version still work as FMJ.
14. Remove an extended magazine from a gun loaded with AP at the bench: the surplus returns as AP.
15. Multiplayer: another player sees the loaded type change in the gun tooltip; a modified client sending 8 directions with a slug loaded only gets one projectile.

## Known limits
- The tier gap against vanilla armour is a small effect by VS design; the explicit `armouredMult` carries most of the AP / HP difference. Creatures are never "armoured" unless their JSON says so.
- Tier values above 4 matter only for modded armour (e.g. Combat Overhaul style tiers).
- The cycle key reads availability on the server; the HUD updates when the stack sync arrives (a tenth of a second).
- No incendiary block fire (grass, wood) was added.
