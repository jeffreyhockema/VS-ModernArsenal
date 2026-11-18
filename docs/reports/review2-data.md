# Review 2: data, balance, progression, text, config, release readiness

Scope: `ModernArsenal/assets/modernarsenal/**` (no shapes/textures/sounds), `modinfo.json`, `README.md`, `ArsenalConfig.cs`, plus the damage code paths (`ShotResolver.cs`, `Explosion.cs`, `MAEntityRocket.cs`, `FirearmStats.cs`, `GunStackUtil.cs`) so the numbers are read the way the game applies them. Compared against `G:\Games\Vintagestory\assets\{game,survival}`. Read-only review.

Facts used from the code:
- Hitscan damage per shot = `damage x falloff x (headshot ? headshotMult : 1)`, pellets summed per entity into ONE `ReceiveDamage` call. `Range` is a hard trace length (`TraceBlocks(..., stats.Range)`); `falloffStart..range` lerps to `minDamageMult`.
- Jam chance per shot = `0.002 / reliability + 0.06 x wear^2` (AK at full health: 0.4 %/shot, at 50 % wear about 1.9 %/shot; reliability 1 guns 0.2 % -> 1.7 %).
- Durability cost is 1 per shot, so `durability` = shots before broken (m1911 800, AK 2400, RPG 200).
- Rocket: direct damage 40 (hard-coded `directDamage`, `GlobalDamageMult` applies) + blast 30, radius 5, linear falloff, line of sight required, `ExplosionDamageMult` applies to blast only. Frag grenade: 30 / radius 5 / destruction radius 2 (blocks only if `ExplosionsDestroyBlocks`).
- Config is read once at server start; there is no reload/edit command (the doc comment on `BroadcastToAll` mentions "an admin command" that does not exist).

---

## 1. Balance

### 1.1 Vanilla HP reference (from entity JSON)
Player 15 HP (20 with the `playerHealthPoints` world setting). Drifter 12 / deep 16 / tainted 22 / corrupt 30 / nightmare 40 / double-headed 54. Locust bronze 6 / corrupt 12 / sawblade 40 (hacked variants 18 / 36 / 140). Bowtorn surface 10 / deep 13 / tainted 18 / corrupt 25 / nightmare 32 / gearfoot 50. Shiver surface 14 / deep 19 / tainted 25 / corrupt 34 / nightmare 45 / bellhead 66. Wolf 14 (male 15), boar 15 (elder 45), hyena 12, deer 21 (elk 30), moose 21, black bear 44, sun bear 34, brown bear 64, polar bear 66. Bell 100, mech helper 50, Erel 200, immobilized Eidolon 500. Vanilla damage scale: bow 3-4, thrown spear 3-7, drifter melee 2.5-24, wolf bite 8. So the mod's 4.5-9.5 damage bullets sit on the vanilla scale; fine.

### 1.2 Per-gun numbers
Body shots to kill / headshots to kill (headshot = damage x headshotMult, no falloff). `DPS` = damage x pellets x rpm/60 (theoretical); `Sust` = sustained incl. reloads.

| gun (tier) | dmg x pel | rpm | DPS / Sust | mag | falloff / range | HS mult | drifter 12 | deep 16 | corrupt 30 | nightm 40 | wolf 15 | brown bear 64 | player 15-20 | ammo cost per kill (corrupt drifter) |
|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|
| m1911 (iron) | 6 | 400 | 40 / 16 | 7 | 20 / 50 | 1.6 | 2/2 | 3/2 | 5/4 | 7/5 | 3/2 | 11/7 | 3/2 | 5 rd = 0.16 powder |
| m9 (iron) | 4.5 | 450 | 34 / 19 | 15 | 20 / 50 | 1.6 | 3/2 | 4/3 | 7/5 | 9/6 | 4/3 | 15/9 | 4/3 | 7 rd = 0.18 powder |
| deagle (steel) | 11 | 200 | 37 / 19 | 7 | 25 / 60 | 1.7 | 2/1 | 2/1 | 3/2 | 4/3 | 2/1 | 6/4 | 2/1 | 3 rd = 0.4 powder |
| mp5 (iron) | 4.5 | 800 | 60 / 30 | 30 | 25 / 55 | 1.5 | 3/2 | 4/3 | 7/5 | 9/6 | 4/3 | 15/10 | 4/3 | 7 rd = 0.18 powder |
| ump45 (iron) | 5.8 | 600 | 58 / 30 | 25 | 25 / 55 | 1.5 | 3/2 | 3/2 | 6/4 | 7/5 | 3/2 | 12/8 | 3/2 | 6 rd = 0.19 powder |
| m4a1 (steel) | 6.5 | 800 | 87 / 42 | 30 | 50 / 110 | 1.6 | 2/2 | 3/2 | 5/3 | 7/4 | 3/2 | 10/7 | 3/2 | 5 rd = 0.5 powder |
| ak47 (steel) | 8 | 600 | 80 / 43 | 30 | 45 / 100 | 1.6 | 2/1 | 2/2 | 4/3 | 5/4 | 2/2 | 8/5 | 2/2 | 4 rd = 0.5 powder |
| scarh (steel) | 9.5 | 550 | 87 / 40 | 20 | 60 / 130 | 1.6 | 2/1 | 2/2 | 4/2 | 5/3 | 2/1 | 7/5 | 2/1 | 4 rd = 0.8 powder |
| r870 (iron) | 3.5 x 8 = 28 | 70 | 33 / 19 | 6 | 8 / 25 | 1.3 | 1/1 | 1/1 | 2/1 | 2/2 | 1/1 | 3/2 | 1/1 | 2 shells = 0.38 powder |
| spas12 (iron) | 3.2 x 8 = 25.6 | 180 | 77 / 29 | 8 | 8 / 25 | 1.3 | 1/1 | 1/1 | 2/1 | 2/2 | 1/1 | 3/2 | 1/1 | 2 shells = 0.38 powder |
| m40a3 (steel) | 24 | 45 | 18 / 12 | 5 | 150 / 220 | 2.0 | 1/1 | 1/1 | 2/1 | 2/1 | 1/1 | 3/2 | 1/1 | 2 rd = 0.4 powder |
| barrett (steel) | 55 | 90 | 83 / 53 | 10 | 200 / 280 | 2.0 | 1/1 | 1/1 | 1/1 | 1/1 | 1/1 | 2/1 | 1/1 | 1 rd = 0.5 powder |
| m249 (steel) | 6.5 | 800 | 87 / 48 | 100 | 50 / 110 | 1.4 | 2/2 | 3/2 | 5/4 | 7/5 | 3/2 | 10/8 | 3/2 | 5 rd = 0.5 powder |
| rpg7 (steel) | 40 + 30 blast | 30 | 20 / 7 | 1 | - / 200 | 1.0 | 1/1 | 1/1 | 1/1 | 1/1 | 1/1 | 2/2 | 1/1 | 1 rocket = 4 powder + iron + steel |

Shotgun numbers assume all 8 pellets hit (point blank). With `adsSpread` 4.5-5 deg and falloff 8 -> 25 m (min 0.2), real STK is much worse past ~8 m; that is intended, but verify in game with the test dummy at 5/10/20 m.
Boss reference: Erel (200 HP) = 25 AK shots or 5 rockets; immobilized Eidolon (500 HP) = 62 AK shots or 8 rockets (direct+blast near 70). Heavier gear: sawblade locust 40 / gearfoot bowtorn 50 / bellhead shiver 66 all die in 5-9 rifle hits. OK.

Ammo yield vs cost (blasting powder recipe: 4 saltpeter + 2 sulfur + 1 bituminous coal = 6 powder, so 1 powder is about 1.2 raw items):
- 9mm 40 rd / 1 powder (0.025 powder per round), .45 32 rd / 1 powder, 5.56 30 rd / 3 powder, 7.62x39 24 / 3, 7.62x51 20 / 4, 12ga 16 / 3, .50 AE 16 / 2, .50 BMG 6 / 3, rocket 1 / 4. Every caliber also eats 1-3 brass-or-copper ingots and 1 lead ingot per craft.
- A 100-round M249 box = 10 powder (about 7 saltpeter) + about 3.3 ingots each of copper and lead. Cheap compared to its output, but acceptable (saltpeter is the throttle).

### 1.3 Findings

**B1 (HIGH) Barrett strictly dominates M40A3.** Same tier, same recipe family. Barrett: 55 dmg (2.3x), 90 rpm (2x), mag 10 (2x), range 280 (+27 %), penetration 2, costs one extra heavy barrel. M40A3 has no stat where it wins (reliability 1 vs 0.9 is irrelevant). 55 body damage also one-shots everything in the game except the bears and shiver bellhead; it is also a guaranteed one-shot on every player (15-20 HP) at any range up to 280.
Fix (`itemtypes/gun/barrett.json` / `m40a3.json`):
- barrett: `damage` 45, `rpm` 60, `magSize` 5, `reloadTime` 4.2, `hipSpread` 12, `noiseRadius` 90, `reliability` 0.8 (still one-shots <= 45 HP bodies and everything but bears; 2 for bears).
- m40a3: `damage` 28, `headshotMult` 2.5 (70 headshot, kills any non-bear mob), `rpm` 40, `reloadTime` 2.6, `adsSpread` 0.0, `reliability` 1, dur 1200.
- Barrett recipe cost: change `gun-barrett.json` pattern to `HHS,NRG,RM_` with a second `receiverlarge-steel` (6 steel ingots vs M40A3's 3). Also 50 BMG craft yield 6 for 3 powder + 2 casings is fine.

**B2 (HIGH) SPAS-12 strictly dominates the Remington 870 at the same (iron) tier.** SPAS: 2.57x DPS (180 vs 70 rpm), +2 mag, same range/falloff, recipe is the 870 plus one grip. Only difference: reliability 0.9 vs 1 and 3.2 vs 3.5 per pellet. At iron tier it also one-shots every player at point blank (25.6-28 dmg vs 15-20 HP).
Fix: make the SPAS-12 a steel-tier gun (`gun-spas12.json`: use `gunpart-barrellong-steel`, `gunpart-receiversmall-steel`, `gunpart-mechanism-steel`), and also `rpm` 140, `reliability` 0.8, `noiseRadius` 52. r870 stays the early shotgun (28 per shell is already one-shot on drifters/wolves).

**B3 (MEDIUM) AK-47 is marginally dominated and mis-tiered.** 80 DPS vs M4A1 87 at the same steel tier, shorter range, worse spread, plus the jam rate (reliability 0.5) and 7.62x39 has no other gun (dead-end ammo). Its identity ("rugged, hits hard") is not realised. Two options:
- (preferred) Make it the iron-tier rifle: `gun-ak47.json` recipe parts -> `barrellong-iron`, `receiverlarge-iron`, `mechanism-iron` (keep the plank); keep stats but `damage` 8.5. Gives iron tier a rifle (currently iron has only pistols/SMG/shotgun), jam rate is the price.
- or keep steel and set `damage` 9, `rpm` 600, `reliability` 0.6, `noiseRadius` 60.

**B4 (MEDIUM) Deagle vs M1911: same DPS (37 vs 40), only one tier up.** Deagle's advantage is burst per hit (11 vs 6) and 2 headshot kills at 1.7x. Make it feel like a hand cannon: `damage` 14, `rpm` 170, `falloffStart` 30, `range` 70, `noiseRadius` 44 (a .50 AE currently has the same 32 radius as 9mm), `recoilPitch` up ~25 %. That is 2 body shots for wolf/boar/hyena/deer-ish creatures, 3 for deep/tainted drifters.

**B5 (MEDIUM) M249 duplicates the M4A1 DPS (87) with 3x the magazine and the same damage/caliber.** The trade-off is the 6 s reload and 5 steel parts, which is thin. Fix: `damage` 6.0, `rpm` 700 (70 DPS, rewards suppressive fire), `adsMoveSpeedMult` 0.45, `heldMoveSpeedMult` 0.85, `hipSpread` 6.0, `falloffStart` 55 / `range` 120. M249 should also be blocked from `extmag` (it already is: slots optic/magazine/underbarrel; but extmag is compatible with `lmg` in `attachment-extmag.json`, so a 150-round box is possible; remove `lmg` from extmag `compatible` or leave it, designer's call).

**B6 (MEDIUM) PvP lethality.** With vanilla player HP 15-20, the M40A3, Barrett, both shotguns at <8 m, RPG, frag grenade (30 at centre, still 15 at 2.5 m) and Deagle headshots (18.7) are one-hit kills; SCAR-H/AK kill in 2. `PlayerDamageMult` default 1 means a PvP server needs to retune. Recommendation: keep default 1.0 (single-player experience), but document in README and also add a second default-profile hint (`PlayerDamageMult` 0.5 gives 2-4 hits for snipers). See config section for a `PvpProfile` idea.

**B7 (LOW) Pistol ladder.** M9 (34 DPS, 15 rd) is weaker than M1911 (40 DPS, 7 rd) at the same tier with no cost difference; MP5 (800 rpm) ties 9mm. M9 niche = capacity and price. Suggested: M9 `damage` 5.0, `rpm` 450 (37.5 DPS), keep 15 mag, reload 1.5. Tiny change.

**B8 (LOW) Rocket / grenade block damage and tuning knobs.**
- Defaults are safe: `ExplosionsDestroyBlocks=false`. With it on, rocket destruction radius 3 and frag 2 are reasonable vs vanilla bomb (check `bomb` block: 4 powder per bomb in the vanilla recipe, so the mod's 4-powder rocket and 1-powder-for-2-grenades are on the cheap side for grenades: 3 iron + twine + 1 powder -> 2 grenades).
- `gun-rpg7.json` `damage: 40` is only display text; the real direct damage is hard-coded `directDamage = 40f` in `MAEntityRocket` and `rocket.json` has no `attributes` block to override it. Add to `entities/rocket.json` `"attributes": { "isProjectile": true, "directDamage": 40, "blastDamage": 30, "blastInjureRadius": 5, "blastDestructionRadius": 3 }` so it is data driven, and ideally read `stats.Damage` from the launcher.
- Frag price: raise to a more deliberate cost, e.g. `x1 grenade` per craft, or `x2` but 2 powder: `_C_,IPI,_I_` with `"P"` quantity 2 (shape stays valid because VS allows `quantity` on ingredients). Flash x2 for 2 sulfur powder + 1 powder + copper is fine.
- Grenade info says "Hold too long and it goes off in your hand": fuse 3.5 s total vs `maxThrowCharge` 0.5 is OK.

**B9 (LOW) Noise radii.** 9mm/.45/.50AE all 32, rifles 56, snipers 72, shotguns 48, RPG 64 (explosion). `noiseRadius` unit is blocks; wolves/drifters aggro range in vanilla is about 15-20 blocks, so 56 will wake everything in sight and underground drifters. Acceptable as a gameplay cost, but suppressor `noiseMult` 0.3 -> 17 blocks is the only counter. Consider rifles 40, snipers 60, so the default does not make every shot a mob magnet; admins have `NoiseRadiusMult`.

---

## 2. Progression and crafting

### 2.1 Tier map
- Iron tier (bloomery iron, ~after copper/bronze, needs anvil): M1911, M9, MP5, UMP45, R870, SPAS-12 (+ all iron parts), grenades, ammo (copper casings!), bench, gun kit, red dot/ACOG/extmag/foregrip/laser.
- Steel tier (steelmaking guide: cementation furnace/blister steel, mid-late game): Deagle, M4A1, AK-47, SCAR-H, M40A3, Barrett, M249, RPG-7, scope, suppressor, rockets.
- 8 of 14 guns at steel tier is top heavy; after B2/B3 the split becomes 6+1 iron (AK) vs 7 steel, with SPAS moved, 5 iron + 9 steel. Suggested final: iron M1911, M9, MP5, UMP45, R870, AK-47; steel Deagle, SPAS-12, M4A1, SCAR-H, M40A3, Barrett, M249, RPG-7. That is a 6/8 split, fine.
- Metal cost per gun (1 ingot per part; each pattern uses 27-34 voxels, vanilla ingot gives 42): m1911 3 ingots, m9 3, mp5 3, ump45 3, r870 4, spas12 4, deagle 3 steel, m4a1 3 steel, ak47 3, scarh 3 steel, m40a3 3 steel, barrett 4 steel, m249 5 steel, rpg7 3 steel + the rocket stage. Compared with vanilla steel tools (1-2 ingots) the guns are very cheap for what they do; the real cost sits in the 5-8 sub-crafts (saw/leather/planks/lens) and ammo. This is OK but notes: the economy is dominated by powder (saltpeter), not metal.

### 2.2 Recipe findings

**P1 (HIGH) No recipe for several things players need, and no way to get the metal gun parts for the "other" tier.** Steel parts exist for barrelshort/receiversmall/mechanism but iron guns only accept iron parts and steel guns only steel parts. A steel-age player cannot use steel parts in an M1911. Fix: let grid recipes of iron guns also take steel parts via wildcard ingredient: in each iron-gun recipe use `"code": "modernarsenal:gunpart-barrelshort-*"` with `allowedVariants: ["iron","steel"]` (for single-variant-group items the wildcard matches `-iron`/`-steel` because the code is `gunpart-barrelshort-iron`). Applies to m1911, m9, mp5, ump45, r870, spas12.

**P2 (MEDIUM) Smithing recipes lack tool-tier/temperature requirements and are all 1-ingot crafts.** Vanilla smithing recipes accept any ingot in the tier. Heavy barrel/launch tube are steel-only (allowedVariants steel). That is fine, but the parts do not differentiate by `requiresAnvilTier`: add `"requiresAnvilTier": 2` (iron anvil) to steel recipes if you want the vanilla tier gate (steel normally works on any anvil, so this is optional). Leave as is; note only.

**P3 (MEDIUM) Missing recipes:** every craftable item has one, EXCEPT:
- Rocket is craftable, RPG craftable. Gun kit (4 uses) has a recipe, but no way to recharge/refill; fine.
- Attachment `extmag` takes an iron mechanism and 3 iron; fine.
- There is no recipe to craft the `bench`'s output other than the 3x3; fine.
- There is NO recipe for "grenade-flash" requires sulfur powder: `powder-sulfur` exists in vanilla (`game:powder-sulfur`), ok.
So nothing is missing; all gun/attachment/part items are reachable (confirmed by the `validate-json` output).

**P4 (MEDIUM) Ammo accepts copper OR brass identically.** `allowedVariants: ["brass","copper"]` on every ammo recipe means brass adds nothing and the zinc requirement never matters; the early ammo gate is copper + lead + powder. Not a bug, but README should say so. If you want a progression hook: pistol/SMG/12ga casings copper-or-brass, rifle/sniper/.50 calibres brass only (`allowedVariants: ["brass"]`); that gates real ammo behind brass (copper + zinc, needs sphalerite) without gating guns.

**P5 (MEDIUM) Ammo yields:** 40 9mm rounds from 1 ingot + 1 lead + 1 powder is very generous relative to a 15-round magazine (2.7 mags per craft) while 50BMG is 6 per craft. Suggest 9mm 30, .45 24, 556 24, 762x39 20, 762x51 16, 12ga 12, .50AE 12, .50BMG 5 if the ammo economy should matter at all; or leave and tune with `ammoYieldMult` (README already admits there is none). Quick win: add `AmmoYieldMult` to config + custom recipe output handling is non-trivial (static grid recipe), so do it with data (recipe outputs) instead.

**P6 (LOW) Collision check.** All grid patterns are unique within the mod (validated). Against vanilla: `PL,P_` grip (2 planks + leather) and `P,L,P` foregrip use wildcard planks and leather; I found no vanilla grid recipe that matches (vanilla leather recipes use `plank`/`leather` with other shapes such as the toolrack/crate/chest forms). `PP,_S` stock uses the saw tag as vanilla does. `PPP,IHI,P_P` bench with iron ingots and hammer: not used by vanilla (vanilla anvil is `IIII`-type with `ingot-*`, forge etc.). Risk with popular mods: generic wildcard `plank-*` + `leather-*` 2x2 patterns like `PL,P_` could collide with mods that add "wooden handle" recipes; consider adding the `modernarsenal:gunpart-grip` recipe `name`/`recipeGroup`, or an additional unusual item (`flaxtwine` or `game:rope`) for uniqueness: `PL,PT` with `T` = `game:flaxtwine`.

**P7 (LOW) Sensible but unlisted: recipe `shapeless` flag.** Grid recipes lack `"recipeGroup"`; vanilla uses `recipeGroup` for some handbook grouping only. No action.

### 2.3 Discoverability (handbook)
- No `handbook` attribute on any item, no guide page. Vanilla handbook auto-lists each recipe under the output item (`Created by: Grid recipe`), but it lists every variant separately: 9 ammo entries, 15 gun parts, 2 grenades, 14 guns.
- Add to `ammo.json`, `gunpart.json`, `grenade.json` `attributes`: `"handbook": { "groupBy": ["ammo-*"] }`, `{ "groupBy": ["gunpart-*"] }` (grenade: `["grenade-*"]`). This is the same convention as `spear.json` (`handbook: { groupBy: ["spear-*"] }`) and collapses the list into 3 entries.
- Add the guide page (section 3.4).

---

## 3. Player-facing text

### 3.1 en.json audit
- Keys referenced from code vs `en.json`: no missing keys found (the checker's "missing" hits were dynamic key prefixes and error codes). Unused: `firemode-*`, `attach-slot-*` appear only through dynamic composition (they are used), `gun-category-battle` unused.
- **T1 (MEDIUM) SCAR-H labelled "Assault Rifle"** (`category: rifle`) while its desc says "Battle rifle". Either add `battle` category (the lang key exists: `gun-category-battle`) and set `"category": "battle"` in `scarh.json` (then `attachment-*.compatible` lists must contain `"battle"`: acog/reddot/scope; mountpoints; check `FirearmProps` accepts any string), or change desc to "Assault rifle chambered in 7.62x51mm NATO...". Cheapest: change the desc.
- **T2 (MEDIUM) Missing `itemdesc-` for most items:** only `itemdesc-gunpart-stock` exists for parts; `itemdesc-gunpart-*` are missing (barrels, receivers, mechanisms, launch tube, grip, lens). Because `item-gunpart-*` use a single class `Item`, add one description per part, e.g. `"itemdesc-gunpart-barrelshort-iron": "A forged iron barrel for pistols and submachine guns."`. Vanilla shows `itemdesc-<code>` in the tooltip.
- **T3 (LOW) `itemdesc-gunpart-stock` wording** "A component for assembling firearms." applies only to the stock; fix per T2.
- **T4 (LOW) Bench desc only for `-north`**: `blockdesc-gunsmithbench-north` exists; vanilla uses `blockdesc-<code>-*` patterns; east/south/west have no description (only the north one is in creative, but placed rotated blocks show name but no desc). Add the other 3 keys or use `"blockdesc-gunsmithbench-*"`. Same for `block-gunsmithbench-*` (4 duplicates already).
- **T5 (LOW) Terminology:** README/lang say "Gunsmith Kit" (README) vs "Gun Repair Kit" (lang item name) and `bench-kit-slot`: "Repair kit". Pick one ("Gun Repair Kit") and fix the README (`/arsenal kit` text says "gunsmith kits").
- **T6 (LOW) Typos / wording:** "ACOG Scope" (ACOG already means scope; use "ACOG Sight"), "Long-Range Scope" says "Rifles only" but M40A3/Barrett have integral scopes (clarify "Assault rifles only"), "tooltip-spread": "deg" abbreviation (use the degree sign or "°"), `heldhelp-ads` combines two actions in one label ("Aim down sights (sneak + right click to use blocks)") is long for the held-help line; split into `heldhelp-ads` and a second line. `attach-tt-*` percent display exists? `attach-tt-hipspread` takes raw `{0}`; check the formatting in `MAItemAttachment.cs` (multipliers like 0.6 should render as "-40 %").
- **T7 (LOW) Tone**: terse and consistent ("Hold right mouse to pull the pin, release to throw."). `testmenu-*` strings are fine for a dev menu. `grenade-info-hint` says "goes off in your hand" good.
- **T8 (LOW)** `cmd-kit-desc` / `cmd-menu-desc` mention privileges; fine. `testmenu-noperm` OK.
- Missing language files: only `en.json`. Consider shipping `lang/de.json`, `fr.json`, `ru.json` later; at minimum the mod works with fallback to en.

### 3.2 Real-brand / trademark names (information only)
M1911 (Colt), "M9 Beretta" (Beretta; also the model name `Beretta`), "Desert Eagle" (Magnum Research / IWI), MP5 and UMP45 (Heckler & Koch), M4A1 (Colt), AK-47 (Kalashnikov Concern), SCAR-H (FN Herstal), "Remington 870" (Remington), SPAS-12 (Franchi), M40A3, "Barrett M82" (Barrett Firearms), M249 SAW (FN), RPG-7 / PG-7V (generic military designations), ACOG (Trijicon), M67 / M84 (military designations), "Parabellum", "NATO". Counted so the owner can choose generic names for ModDB if a takedown is a concern (e.g. "Combat Pistol", "Anti-Materiel Rifle"). Item codes can stay.

### 3.3 Tooltips
`MAItemFirearm.GetHeldItemInfo` builds the stat block with `tooltip-*` keys: category, caliber, loaded, damage, range, penetration, headshot, rpm, modes, reload, spread, recoil, zoom, suppressed, jam/broken, attachments, used-by. Good coverage; **missing**: tooltip lines for reliability ("Jams more often" for AK) and noise radius. Add `tooltip-reliability` and `tooltip-noise` keys (stat-noise exists only in bench view).

### 3.4 Proposed handbook guide page (JSON + lang)
Vanilla registers guides from `config/handbook/*.json` using `{ pageCode, title, text }` lang keys (see `survival/config/handbook/16-steelmaking.json`); pages are text with `<strong>`, `<br>` and `handbook://` links. Add:

`ModernArsenal/assets/modernarsenal/config/handbook/00-modernarsenal.json`
```json
{
	"pageCode": "modernarsenal-guide",
	"title": "modernarsenal:handbook-guide-title",
	"text": "modernarsenal:handbook-guide-text"
}
```
Add to `lang/en.json`:
```json
"handbook-guide-title": "Modern Arsenal: Firearms Guide",
"handbook-guide-text": "<strong>Modern Arsenal</strong><br><i>Steel, powder and patience.</i><br><br><strong>Controls</strong><br>Left mouse: fire (hold for full-auto). Right mouse: aim down sights. <hotkey>R</hotkey>: reload, or clear a jam. <hotkey>B</hotkey>: switch fire mode. Sneak + right mouse: use a block while holding a gun. Grenades: hold right mouse to pull the pin, release to throw.<br><br><strong>Crafting overview</strong><br>1. Forge the metal parts (barrels, receivers, firing mechanisms, launch tubes) from iron or steel ingots on an anvil. Heavy barrels and launch tubes need steel.<br>2. Craft stocks (planks and a saw), grips (planks and leather) and lenses (clear quartz and glass).<br>3. Lay the parts out like the gun in the crafting grid. Pistols, SMGs, the Remington 870 and the AK-47 need iron parts; most rifles, snipers, the LMG and the rocket launcher need steel.<br><br><strong>Ammunition</strong><br>Each caliber is made from a copper or brass ingot (casing), a lead ingot (bullet) and blasting powder, shaped differently per caliber. Match the ammo to the gun's caliber shown in its tooltip. Rockets need steel and four blasting powder.<br><br><strong>Gunsmith Bench and attachments</strong><br>Place a firearm on the Gunsmith Bench to see its stats, install or remove attachments (optic, muzzle, magazine, underbarrel) and repair it with a Gun Repair Kit. Each firearm only accepts the slots and categories that make sense for it.<br><br><strong>Wear and jams</strong><br>Guns lose durability with every shot and jam more often as they wear. Press the reload key to clear a jam. A broken gun will not fire but is never destroyed: repair it at the bench.<br><br><strong>Noise</strong><br>Gunshots attract hostile creatures. Suppressors greatly reduce the noise."
```
(Lang values only need to avoid `<hotkey>` if the handbook parser does not support it; use plain text "R" as in the example if unsure. Verify in game that `config/handbook/*.json` of a mod domain is picked up; vanilla loads them through `GetMany("config/handbook/")`, which includes all mod domains.)

---

## 4. Config

Current `ArsenalConfig` fields (all documented in the README table, so every option is documented; the README table matches the class one for one).

**C1 (MEDIUM) No way to reload or edit at runtime.** Add `/arsenal config <key> <value>` (`gamemode` privilege), calling `BroadcastToAll` (already there, unused), plus `/arsenal config reload`.

**C2 (MEDIUM) Missing options a server admin would want:**
1. `DisabledGuns: ["barrett","rpg7"]` and `DisabledItems` (gun id list): server refuses to fire, hides from creative, and (for craft) the recipe check can use a `"recipe/disabled"` flag. Easiest: server-only check in `FirearmServer` + the tooltip "Disabled by server".
2. `PvpEnabledOnly` / `FriendlyFire` (separate from the world PvP setting).
3. `PlayerHeadshotMult` (separate from `HeadshotMult`; headshots on players are the biggest PvP outlier).
4. `AmmoYieldMult` (needs custom recipe handling; README already lists the static-yield limitation).
5. `LootEnabled` / `TraderSellsAmmo` (see integration section).
6. `RocketDirectDamage`, `RocketBlastDamage`, `RocketBlastRadius`, `GrenadeDamage`, `GrenadeRadius`, `GrenadeFuseSeconds` (hard-coded in `MAEntityRocket` / `grenade.json`).
7. `ExplosionBlockDamageLimit` / tags (e.g. only soil/wood) so a PvE server can allow rocket destruction of weak blocks but not stone.
8. `NoiseRadiusMult` exists; add `NoiseWakesSleepingMobs`, `MaxAggroTargets`.
9. `GlobalDamageMult` does not apply to `GunOverrides.damage` (override replaces final) and does not apply to grenade/rocket blast; state it in the README or apply the same mult to explosions: `ExplosionDamageMult` should default to follow `GlobalDamageMult`.
10. `JamChanceMult` / `JamBase` (currently `0.002 / reliability` hard-coded) and `WearJamMult`.
11. `HitmarkerEnabled`, `ShowDamageNumbersToShooter` (client-side only; skip).

**C3 (LOW) Defaults.** `NoiseAttractsMobs=true` with radius 56 for rifles, `EnableJamming=true`, `ExplosionsDestroyBlocks=false`, `BulletsBreakGlass=true`: reasonable. `BulletsBreakGlass` on a claimed server is protected by claims (README says so). Because the config is server-authoritative and applied via `StoreModConfig` on first run, `ModConfig/modernarsenal.json` contains all fields; admins who upgrade will see new fields because `LoadModConfig` uses defaults, but `StoreModConfig` is not re-written, so later new options will be invisible. Fix: after loading, call `sapi.StoreModConfig(cfg, FileName)` once to persist missing fields (safe: round-trips existing values).

**C4 (LOW) README gaps.** README does not say where `ModConfig/modernarsenal.json` lives (`%APPDATA%\VintagestoryData\ModConfig\` / `~/.config/VintagestoryData/ModConfig/`), which `GunOverrides` keys are valid (damage, rpm, hipSpread, adsSpread, recoilPitch, recoilYaw, range, falloffStart, adsZoom, adsTime, noiseRadius, magSize, reloadTime, headshotMult, minDamageMult) and that overrides ignore `GlobalDamageMult`, nor that the config is read only at start.

---

## 5. Release readiness

`modinfo.json` today:
```json
{ "type": "code", "modid": "modernarsenal", "name": "Modern Arsenal", "version": "0.1.0",
  "authors": ["VS Arsenal"], "description": "...", "side": "Universal",
  "requiredOnClient": true, "requiredOnServer": true, "dependencies": { "game": "1.22.7" } }
```
- **R1 (HIGH) `authors` is a placeholder ("VS Arsenal" is the project name).** Put the real handle. Add `"website"` (ModDB/GitHub), `"contributors"` (sound authors are credited elsewhere), `"description"` improved (below).
- **R2 (MEDIUM) `game: "1.22.7"` is treated as minimum, so 1.22.8+ will load.** OK; but add `"networkVersion": "0.1.0"` to refuse client/server mismatches cleanly (VS shows a friendly mismatch message). Also `"requiredOnClient": true` and `"requiredOnServer": true` are the defaults for code mods; fine.
- **R3 (MEDIUM) Version `0.1.0` with a mixed placeholders-state** (procedural placeholder textures/sounds per README). Use `0.1.0-pre.1` / `0.1.0-rc.1` until art is replaced; VS accepts semver suffixes.
- **R4 (MEDIUM) Zip contents** (`dist/modernarsenal_0.1.0.zip`, 316 files, 3.7 MB): `ModernArsenal.dll`, `ModernArsenal.pdb`, `modicon.png`, `modinfo.json`, `assets/**`. Strip the `.pdb` for the release (it exposes source paths; build.ps1 copies it if present) unless you want line numbers in user crash reports. `sounds/CREDITS.md` is shipped; keep (CC BY needs attribution). The icon is 5 KB `modicon.png`, fine; size should be 256x256 or smaller, check.
- **R5 (MEDIUM) Licence/credits clarity.** There is no `LICENSE` file for the mod itself (code, JSON, procedural art). Add `LICENSE` (e.g. MIT for code, CC BY 4.0 for generated assets) and state it in README. Sound credits are complete (CC0/CC BY with per-file edits). Add a README line "No real weapon manufacturers are affiliated; names are used descriptively".
- **R6 (MEDIUM) README as a ModDB description.** It is a developer doc (asset regeneration scripts, node tooling, view-model tuning). For ModDB, create a short `MODDB.md`: summary, feature bullets, controls, install (server + all clients), config table, known limitations (placeholder art), credits. Move "Asset regeneration scripts" and "Item transforms" into `docs/`. README says "14 firearms" (correct; the brief said 15, the mod has 14 gun item files: the extra "15" is not present).
- **R7 (LOW) `description` text** (suggested): "Modern firearms (pistols, SMGs, rifles, shotguns, snipers, LMG and rocket launcher), grenades, weapon attachments and a gunsmith bench. Server-authoritative ballistics with recoil, jams and durability. Requires iron/steel progression and blasting powder." Keep under 200 chars if the in-game mod list truncates.
- **R8 (LOW) Remove dev features from the release build or gate:** `/arsenal kit` and the F8 test menu require the `gamemode` privilege (good); `.mavm` / `.tfedit` are client commands. Consider disabling the F8 hotkey default in release (set to unbound) to avoid accidental dialogs; it only works with privilege anyway.

---

## 6. Gaps vs vanilla integration

**I1 (HIGH) Guns, ammo, grenades, parts are not ground-storable and have no tool-rack transform.** `grep` for `GroundStorable|storageFlags|toolrackTransform|handbook` in the whole mod: no hits. Vanilla tools (spear/bow) declare a `GroundStorable` behavior and `toolrackTransform`. Add to every gun item (the same JSON in all 14 guns; place in the file root):
```json
"behaviors": [
  { "name": "GroundStorable", "properties": { "layout": "WallHalves", "wallOffY": 3, "ctrlKey": true,
      "selectionBox": { "x1": 0, "y1": 0, "z1": 0, "x2": 1, "y2": 0.1, "z2": 1 },
      "collisionBox": { "x1": 0, "y1": 0, "z1": 0, "x2": 0, "y2": 0, "z2": 0 } } }
],
```
(or `"layout": "SingleCenter"` for pistols). Add `attributes.toolrackTransform` (e.g. `{ "translation": {"x":0.2,"y":0.9,"z":0}, "rotation": {"x":0,"y":0,"z":-90}, "scale": 1.3 }`; tune with `.tfedit`) plus `groundStorageTransform` as vanilla. For ammo and gun parts (stackable): `{ "name": "GroundStorable", "properties": { "layout": "Stacking", "placeRemoveSound": "game:sounds/player/build", "stackingModel": "game:block/..."} }` follows vanilla ingots, but easiest is `"layout": "Messy12"` (like blasting powder) with `collisionBox` 0.125 high.
Shelf/display case: add `"attributes": { "displaycaseable": true, "shelvable": true }` to pistols/attachments/parts (vanilla `blastingpowder.json` does the same plus `displayable.shelf.size`).

**I2 (MEDIUM) Storage flags.** None declared; default is General (1), so items go into chests/backpacks, but crates and the vanilla "weapon" slots in racks are not special. Pistols could be hot-bar only. Optional: `"storageFlags": 257` (General + the 256 flag used by 14 vanilla tool items) to allow tool-rack/crate behaviours in the same way as tools. Do for guns/attachments.

**I3 (HIGH) No trader integration.** Vanilla tradelists are JSON-patchable. Add `patches/trader-commodities.json`:
```json
[
  {
    "op": "add", "path": "/selling/list/-", "file": "survival:config/tradelists/trader-treasurehunter.json", "side": "Server",
    "value": { "code": "modernarsenal:ammo-9mm", "type": "item", "stacksize": 16,
      "stock": { "avg": 3, "var": 1 }, "price": { "avg": 6, "var": 1.5 } }
  },
  {
    "op": "add", "path": "/selling/list/-", "file": "survival:config/tradelists/trader-treasurehunter.json", "side": "Server",
    "value": { "code": "modernarsenal:gunpart-lens", "type": "item", "stacksize": 2,
      "stock": { "avg": 4, "var": 1 }, "price": { "avg": 4, "var": 1 } }
  },
  {
    "op": "add", "path": "/buying/list/-", "file": "survival:config/tradelists/trader-treasurehunter.json", "side": "Server",
    "value": { "code": "modernarsenal:ammo-9mm", "type": "item", "stacksize": 16,
      "stock": { "avg": 4, "var": 1 }, "price": { "avg": 3, "var": 0.5 } }
  }
]
```
Suggested catalogue (treasure-hunter / commodities trader): 9mm and .45 ammo, `gunkit`, `gunpart-lens`, flash grenades (price ~10 gears), the M1911 (`gun-m1911`, price ~40-60, stock 1); NOT rifles/snipers/launcher. Prices in gears; vanilla steel ingot costs 3, blasting powder 2.
Guard with `"condition": { "when": "..." }` if you add a config; the patch system's `side` field is needed.

**I4 (MEDIUM) No loot.** Ruins/translocator structures use fixed `stackrandomizer`/loot-vessel blocks in schematics; there is no patchable generic loot table. Options: (a) `patches` on `survival:itemtypes/meta/stackrandomizer*.json` are not safe; (b) add a small server-side `ModSystem` hook that fills the skeleton/`lootvessel-*` chests on first open (gated by `LootEnabled`); (c) simplest: add ammo only to trader lists (I3) and optionally a `lootvessel`-style block drop for bell/drifter `drops`: `patches/drifter-drops.json` adding `{"type":"item","code":"modernarsenal:ammo-9mm","quantity":{"avg":0.3,"var":0.5}}` to `survival:entities/lore/drifter.json` `server.behaviors[...].drops` (path index varies; verify the `harvestable` behavior index in the vanilla file, e.g. `/server/behaviors/N/drops/-`). Keep guns un-droppable so crafting stays the route.

**I5 (LOW) Creative tab:** exists (`patches/creativetabs.json`, listOrder 0.65, lang `game:tabname-modernarsenal`); every item lists `general` and `modernarsenal`; bench also `construction`. Good. Parts / target dummy are in tab modernarsenal. `item-creature-targetdummy` is a spawner item name; `entity-targetdummy` also exists. Fine.

**I6 (LOW) Handbook entries:** see 2.3 and 3.4. Also set `"handbook": { "exclude": true }` is unnecessary except for `targetdummy` (dev entity) so it does not show in survival handbooks.

**I7 (LOW) Other vanilla hooks missing:** no `attributes.rackable`, no `"displaycaseable"`, no `"inContainerTexture"`, no `"toolrackTransform"` (covered in I1); no `tags` besides `weapon`/`weapon-ranged` (good: they allow armor-stand/hotbar-sorting mods); `heldItemPitchFollow` present (good). Grenades need `heldTpIdleAnimation: holdbothhands` is not set for explosives (only `heldTpUseAnimation`). The bench has `attributes.reinforcable: true` which is vanilla-compatible.

---

## Top 10 findings

1. (HIGH, B1) Barrett strictly dominates M40A3 (2.3x damage, 2x rpm/mag, longer range, penetration) and one-shots every player; retune Barrett to 45 dmg / 60 rpm / 5 mag and add a second large receiver to its recipe, buff M40A3 headshots to 2.5x.
2. (HIGH, B2) SPAS-12 strictly dominates the R870 at the same iron tier (77 vs 33 DPS, same recipe + grip); move SPAS-12 to steel and cut its rpm/reliability.
3. (HIGH, I1) No GroundStorable behavior, toolrack transform or shelf/display flags on any item; guns, ammo and parts cannot be stored on the ground, racks or shelves (JSON provided).
4. (HIGH, I3) No trader integration at all; add JSON patches to `survival:config/tradelists/trader-treasurehunter.json` for 9mm/.45 ammo, lenses, kits, flashbangs and the M1911 (patch provided).
5. (HIGH, R1) `modinfo.json` `authors` is the project name placeholder and there is no website/networkVersion; fix before any ModDB upload, and strip the `.pdb`.
6. (MEDIUM, 3.4) No handbook guide page and no `handbook.groupBy` (9 ammo + 15 part entries); full guide JSON + lang text provided.
7. (MEDIUM, B3/P1) AK-47 is a worse M4A1 at steel tier; make it the iron-tier jam-prone rifle (iron parts) and allow steel parts in iron-gun recipes via wildcards so steel-age players can still craft the iron guns.
8. (MEDIUM, B6/C2) PvP lethality is very high (Barrett/M40A3/shotguns/RPG/frags one-shot 15-20 HP players); document it and add `PlayerHeadshotMult`, `DisabledGuns`, and rocket/grenade tunables (rocket 40/30/5 is hard-coded, not data driven; `rocket.json` has no `attributes`).
9. (MEDIUM, C1/C3) Config cannot be reloaded or edited in game and newly added options will not appear in existing `ModConfig/modernarsenal.json`; re-store the config after load and add `/arsenal config`; `GunOverrides` ignores `GlobalDamageMult` (document).
10. (MEDIUM, T1/T2/R6) Text/metadata polish: SCAR-H shown as "Assault Rifle" but described as battle rifle (and an unused `gun-category-battle`), most `itemdesc-gunpart-*` missing, "Gunsmith Kit" vs "Gun Repair Kit" naming, and the README reads like a dev doc rather than a ModDB description.
