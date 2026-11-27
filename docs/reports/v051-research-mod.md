# Modern Arsenal research: M1911A1 / .45 ACP early-game facts (branch main, version 0.500.0-pre.2)

Root = `c:\Users\icebu\Documents\~Projects\VS Arsenal`. `A/` = `ModernArsenal/assets/modernarsenal/`, `S/` = `ModernArsenal/src/`.
Generated JSON is authoritative over older reports (docs/reports/v04-handloading.md table is outdated: it says 18 rounds / 19 lead etc.).

## 1. M1911A1 and .45 ACP combat numbers

### Gun (A/itemtypes/gun/m1911.json)
| field | value | line |
|---|---|---|
| base damage ("damage") | 6 (VS HP) | :25 |
| headshotMult | 1.6 | :27 |
| rpm / fire mode | 400, semi only | :29-30 |
| magSize | 7 (extmag attachment x1.5 = 10, `itemtypes/attachment/extmag.json` magMult 1.5, recipe: 3 iron ingots + 1 mechanism part, `recipes/grid/attachment-extmag.json`) | :36 |
| reloadTime / type | 1.6 s, "mag" (magazine swap; moves min(7-loaded, available) rounds from inventory; no +1 chamber, DESIGN.md:~190) | :37-38 |
| hipSpread / adsSpread | 2.5 / 0.6 deg | :39-40 |
| recoil pitch/yaw | 1.6 / 0.5 | |
| durability | 800 shots | :9 |
| reliability | 1 | :54 |
| noiseRadius | 32 blocks (pistol class default also 32, `S/Shared/FirearmProps.cs:283`) | :53 |
| barrelMm | 127 (= reference barrel of the .45 loads, so no velocity change) | :55 |
| attachment slots | muzzle, magazine, underbarrel | |
| falloffStart/range/minDamageMult | 20/50/0.5 but NOT used in realistic ballistics (default) | |

### Damage model (realistic ballistics = default, ArsenalConfig.cs:71 `BallisticsMode = realistic`)
- Damage per bullet = `stats.Damage / ammo.damageMult x DamageScale x (E_impact/E_muzzle)^0.6` (`S/Firearms/Ballistics/ShotBallistics.cs:59-64`; exponent `S/Shared/Ballistics.cs:26`, cap 1.25 at :28). DamageScale = energy factor `(E_load/E_std)^0.6` (Ballistics.cs:108-124) x construction mult (Ballistics.cs:126: hp 1.25, fmj 1.0). 1 block = 1 m.
- Headshot: `dmg x HeadshotMult(1.6 x cfg.HeadshotMult)`; players get extra `PlayerHeadshotMult` (never below 1) (`S/Firearms/Server/ServerBallistics.cs:288-290`, `ShotResolver.cs:65-67`, `FirearmStats.cs:96`).
- Loads (A/config/ballistics/loads.json): all 230 gr, 11.5 mm, BC 0.19 G1, ref barrel 127 mm.

| load (item) | loads.json | v0 (m/s) | muzzle E | construction | penetration | powder | DamageTier (ammo.json `tier`) | body dmg at muzzle / <25 m | headshot (x1.6) |
|---|---|---|---|---|---|---|---|---|---|
| ammo-45acp "230 gr FMJ" | :98-119 | 271.3 | 548 J | fmj 1.0 | 1 | 4.2 gr | 2 (ammo.json:1193-1203) | 6.0 | 9.6 |
| ammo-45acp-hp "230 gr JHP" | :120-141 | 271.3 | 548 J | hp 1.25 | 0.6 (no over-penetration), armouredMult 0.75 | 4.2 gr | 1 (ammo.json:1243-1253) | 7.5 | 12.0 |
| ammo-45acp-plusp "230 gr FMJ +P" | :142-163 | 289.6 | 625 J | fmj 1.0 | 1.05 | 7.2 gr | 2 (ammo.json:1296-1306) | 6.49 (=6 x (625/548)^0.6) | 10.4 |
- Only 3 .45 loads exist (no AP, no incendiary, no subsonic). Caliber entry: `loads.json:1097-1113` (caseReloadable, maxReloads 10, brass, primer `primer-largepistol`).
- Range loss (my calc from the published point: 890 fps -> 824 fps at 100 yd = energy x0.857 -> damage x0.911): FMJ about 5.5 at 90 m; about 5.8-5.9 at 25 m (estimate, not simulated). No hard range cutoff in realistic mode beyond drop/drag.
- Further multipliers applied at the point of damage (defaults all 1 except bosses): PlayerDamageMult 1 (vs players), BossDamageMult 0.5 (`ArsenalConfig.cs:52`; vs boss creatures), GlobalDamageMult 1 (`ArsenalConfig.cs:21`, applied `FirearmStats.cs:89`). Players have 15 HP (ConfigPresets.cs comment) so 6 dmg = 3 body hits, 2 headshots (FMJ).
- Suppressor attachment: damageMult 0.92, rangeMult 0.85, noiseMult 0.3 (`itemtypes/attachment/suppressor.json`).

### Config defaults touching these numbers (S/Config/ArsenalConfig.cs)
GlobalDamageMult 1 (:21), PlayerDamageMult 1 (:23), HeadshotMult 1 (:24), PlayerHeadshotMult 1 (:26), EnableHeadshots true (:27), EnableJamming true (:34), EnableDurability true (:35), DurabilityMult 1 (:37), NoiseAttractsMobs true (:38), NoiseRadiusMult 1 (:39), RecoilMult/SpreadMult/ReloadTimeMult 1 (:40-42), NoiseScaresAnimals true (:46), NearMissStartles true (:48), BossDamageMult 0.5 (:52), EnableAmmoTypes true (:77), CasingRecovery "inventory" (:82), CasingRecoveryChance 0.8 (:84, `Shared/Handloading.cs:14`), RustedGunLoot true (:106), RustedGunLootMult 1 (:108), EnclosedNoiseMult 1.4 (:112), TestMenuMode "Always" (:99). Per-gun override via `GunOverrides["m1911"]={damage,...}` (:91, FirearmStats.cs:98-119). Presets (`Config/ConfigPresets.cs`): pvp (PlayerDamageMult 0.5, PlayerHeadshotMult 0.7), hardcore (BossDamageMult 0.35, jamming+durability on), casual (jamming off, BossDamageMult 1).

### Jam / durability / reliability
- Durability: 1 per shot x (1/DurabilityMult) (`S/Firearms/Server/FirearmServer.cs:367-378`). 800 shots, then "broken" (never destroyed; repaired at Gunsmith Bench). Creative/test-menu hook can skip.
- Jam chance per shot = `0.002/reliability + 0.06 x (1-dur/max)^2 + 0.02 if ma:worn` (`S/Shared/GunStackUtil.cs:134-141`, WornJamBonus :134). M1911 (reliability 1): 0.2 % at full durability; 0.35 % at 75 %; 1.7 % at 50 %; 6.2 % at 0 %. Rolled after each shot (FirearmServer.cs:381-387). Unjam = press reload, 1000 ms (`Shared/GunTiming.cs:11`).
- Restored-from-rust gun: durability 40-60 %, `ma:worn` => about 3.2-4.4 % jam per shot until a full bench repair (`feature-rusted.md`, RestoreRules; item json `rustedgun/m1911.json` attributes.rusted durMin 0.4 durMax 0.6).

### Noise
- Radius 32 blocks (pistol), x NoiseRadiusMult (1); x1.4 (EnclosedNoiseMult) in caves/tunnels/small rooms when unsuppressed (`FirearmServer.Hearing.cs:67-78`, `Audio/EnclosureScore.cs:37`); subsonic+suppressed capped at 6 blocks (`NoiseAggro.cs:13-26`), suppressor x0.3.
- What "noise attracts mobs" does (`S/Firearms/Server/FirearmServer.cs:340-346`, `NoiseAggro.cs`, `NoiseScare.cs`): at most one sweep per shooter per 500 ms; all living non-player EntityAgents within radius horizontally (and radius/2 vertically), max 64 per sweep; each creature that has an AiTaskSeekEntity which accepts the shooter as a target (`IsTargetableEntity(shooter, radius)`, honours creature target codes, world creatureHostility, gamemode) gets vanilla `entity.Notify("seekEntity", shooter)` and starts seeking the shooter (only NoiseAttractsMobs gates this). With NoiseScaresAnimals (default true), non-hostile creatures with a flee task call `InstaFleeFrom(shooter)` (2.5 s cooldown; traders/villagers/fish exempt). Near-miss bullets within 1.5 blocks also startle (`NearMissStartles`). Throttle/ordering is server side; no effect on player entities.
- Gunshot sound itself: pistol SoundRange 48 (FirearmProps.cs:283), distant variant x2.5 (DistantRangeMult).

## 2. Crafting chain (ammo, reloading, the gun)

Vanilla codes are `game:` prefixed. All recipes are grid recipes unless stated; no anvil/bench needed except for the gun parts (anvil) and nothing needs the Gunsmith Bench for ammo.

### Factory ammo (A/recipes/grid/ammo-45acp*.json; shaped single-row/2-row patterns)
| output | ingredients | yield |
|---|---|---|
| ammo-45acp (FMJ) `ammo-45acp.json` | 1x `game:ingot-copper` OR `game:ingot-brass` + 1x `game:ingot-lead` + 1x `game:blastingpowder` ("PLM") | 24 |
| ammo-45acp-hp `ammo-45acp-hp.json` ("PLM,_L_") | 1 copper/brass ingot + 2 lead ingots + 1 blasting powder | 18 |
| ammo-45acp-plusp `ammo-45acp-plusp.json` ("PLM,P__") | 1 copper/brass ingot + 1 lead ingot + 2 blasting powder | 20 |
No case, primer, press or mould needed for fresh ammo. Stack size 64 (ammo.json:92-94). So the 64-round starting stack = 2.67 fresh batches = 2.67 copper + 2.67 lead ingots + 2.67 powder.

### Case recovery (S/Firearms/Server/CasingRecovery.cs, S/Shared/Handloading.cs)
- Each fired round rolls `CasingRecoveryChance` = 0.8 (default). Case item from ammo.json `attributes.ammo.casing` = `modernarsenal:casing-45acp` (all three loads share it; CasingRecovery.cs:56-70). Cases are batched per player every 0.5 s.
- Mode "inventory" (default): into existing stacks of the same case in bags, then hotbar; then EMPTY BAG slots only (never empty hotbar slots); overflow dropped at the feet merged into nearby stack (CasingRecovery.cs:121-160). "ground": drops about 2 blocks right of the shooter. "off": none. Disconnect/death before flush loses pending cases.
- Case wear: tiers 1 once-fired `casing-45acp`, 2 `casing-45acp-worn`, 3 `casing-45acp-tired` (casing.json:23-25, stack 64 at :76). A factory round (tier 0) always leaves tier 1; a reloaded tier-t round advances the case with probability 1/len(t), tier-3 advancing = scrap. .45 maxReloads 10 => tier lengths 3/4/3 (`CaseWear.TierLengths`, Handloading.cs:63-69). Expected 10 reloads per case. Overall: factory round fired -> 0.8 once-fired case (the other 0.2 lost). Test-menu infinite ammo gives none.
- There is NO recipe to make a new case (no casing recipe in recipes/): new cases only come from firing factory ammo, loot, or the one trader that sells none for .45 (traders only BUY 9mm/5.56/.30-06/.357 cases, none for .45).

### Reloading recipes (A/recipes/grid/handloading/reload-45acp-{t1,t2,t3}.json, -hp-, -plusp- variants; 3x3 shaped "CRX,PLM,J__")
Per batch (consumed; the press and mould are `isTool` ingredients, 1 durability each, not consumed):
| tier of cases | cases | primers `primer-largepistol` | blasting powder | lead bits `game:metalbit-lead` | jacket bits `game:metalbit-copper/brass` | output (ammo-45acp, attribute casetier) |
|---|---|---|---|---|---|---|
| t1 once-fired `casing-45acp` | 20 | 19 | 1 | 25 | 5 | 19 |
| t2 worn `casing-45acp-worn` | 20 | 18 | 1 | 24 | 5 | 18 |
| t3 tired `casing-45acp-tired` | 20 | 16 | 1 | 21 | 4 | 16 |
- HP version t1: same inputs, output 19 `ammo-45acp-hp` (jacket slot moved: "CRX,PLM,_J_"); +P t1: same inputs and ONLY 1 blasting powder listed, output 19 `ammo-45acp-plusp` ("CRX,PLM,__J") (t2/t3 files analogous; not individually dumped).
- Reloaded rounds are the same load (same damage); they carry `casetier` attribute; per batch 1 case lost (cull) so yield = 95 % of cases.
- Per round (t1): about 0.053 powder, 1.3 lead bits, 0.26 jacket bits, 1.0 primer, 1.05 cases.

### Components
- **Primer large pistol** (the .45 primer; loads.json:1097-1103 -> `primer-largepistol`) `recipes/grid/handloading/primer-largepistol.json`: "BCC" = 1x `game:metalbit-copper|brass` + 2x `modernarsenal:primingcompound` -> 12 primers. (Also a generic `primer` BC -> 16, not used by .45.) Primer item stack 64.
- **Priming compound** `primingcompound.json`: "XSZ" = `game:ore-cinnabar` + `game:saltpeter` + `game:powder-sulfur` -> 4. Fallback `primingcompound-nocinnabar.json`: "SZ,SC" = 2x `game:saltpeter` + 1x `game:powder-sulfur` + 1x `game:charcoal` -> 2. So 19 primers need 2 primer batches = 2 bits + 4 compound = 1 cinnabar recipe or 2 no-cinnabar recipes (4 saltpeter, 2 sulfur powder, 2 charcoal).
- **Blasting powder = VANILLA** `game:blastingpowder`: `survival/recipes/grid/blastingpowder.json` shapeless 4x `game:saltpeter` + 2x `game:powder-sulfur` + 1x `game:ore-bituminouscoal` -> 6. Also sold by commodities trader (survival `config/tradelists/trader-commodities.json:~127`: 2 per stack, price avg 2 gears, stock avg 8, var 2); `saltpeter` 8/stack at 2 gears and `ore-sulfur` 8/stack at 4 gears also sold there; vanilla mine/vessel stackrandomizer includes blastingpowder (`itemtypes/meta/stackrandomizer.json:748`, avg 6, chance 8.8). `powder-sulfur` = `ore-sulfur` ground in the quern (`itemtypes/resource/ore-ungraded.json:84-85`, stacksize 2). Real powder cost in loads: powderUnitGr 100 gr (loads.json:6); .45 FMJ 4.2 gr/round, +P 7.2 gr.
- **Lead**: bits `game:metalbit-lead` come from vanilla chisel + `game:ingot-lead` -> 20 bits (`survival/recipes/grid/metalbit.json`, recipe with `tool-chisel`, 1 ingot -> 20). `ingot-lead` = smelted `nugget-galena` (vanilla nugget.json:153-157), tier 0 metal, no workable-temp requirement (`ingot.json` workableTemperature 0). metalBitGr 150 gr (loads.json:7).
- **Jacket bits**: `game:metalbit-copper` or `metalbit-brass` (chisel + ingot, 20 bits). Brass = vanilla alloy (copper+zinc, `survival/recipes/alloy/brass.json`).
- **Reloading press** `reloadingpress.json` ("III,_M_,PPP"): 3x `game:ingot-iron|meteoriciron|steel` + 1x `modernarsenal:gunpart-mechanism-iron|steel` + 3x `game:plank-*`. Durability 400 (A/itemtypes/handloading/reloadingpress.json:66). No bench; needs an iron-tier mechanism part (anvil-smithed, see below). Iron-tier minimum, not copper.
- **Bullet mould** `bulletmould.json` ("IS,IS"): 2x `game:ingot-copper|brass|iron` + 2x `game:stick`. Durability 300 (bulletmould.json:66). Copper suffices (no anvil, no smithing).
- Press+mould each cost 1 durability per reload batch => press about 400 batches (about 7,600 rounds), mould about 300 batches.
- Bench: none for ammo. (Gunsmith Bench `gunsmithbench.json`: "PPP,IHI,P_P" planks x5, 2 `game:ingot-iron`, hammer tool - used for repairs, attachments and restoring rusted guns.)

### Obtaining the M1911A1 by crafting (iron tier, DESIGN.md:23, 365)
- Grid `recipes/grid/gun-m1911.json` ("Br,MG", 2x2): 1x `gunpart-barrelshort-{iron|steel}` + 1x `gunpart-receiversmall-{iron|steel}` + 1x `gunpart-mechanism-{iron|steel}` + 1x `gunpart-grip`.
- Parts are ANVIL smithing recipes (`recipes/smithing/`): barrelshort 32 voxels, receiversmall 32 voxels, mechanism 30 voxels, ingredient `game:ingot-iron` or `game:ingot-steel` (pattern lists show 2-layer patterns; each <= 42 voxels, so very likely 1 ingot each - the voxels-per-ingot rule is in the game DLL, NOT verified). Vanilla metal tiers: iron 3, steel 4 (`survival/worldproperties/block/metal.json:92,174`); the vanilla anvil-tier gate for working iron is in game code, not read here (commonly: iron needs a bronze-or-better anvil, steel an iron anvil - unverified). So minimum: iron ingots + hammer + anvil + forge, bloomery iron.
- `gunpart-grip` `recipes/grid/gunpart-grip.json` ("PL,PT"): `game:plank-*` x2, `game:leather-*`, `game:flaxtwine`.
- Total: 3 iron ingots (est.) + 2 planks + 1 leather + 1 flax twine. No Gunsmith Bench needed to assemble.
- Also: M1911 sold by survivalgoods trader (below), or a rusted M1911 restored (below).

## 3. Acquisition without crafting

### Config
`RustedGunLoot` true, `RustedGunLootMult` 1 (ArsenalConfig.cs:106-108; chance = min(1, chance x mult); 0 = none; schema range 0..20 `ConfigSchema.cs:78`). No other loot multipliers found. `DisabledGuns` removes those rusted guns from the weighted pick (RustedLootBehavior.cs:115-137).

### Loot vessels (only mod loot path)
- `A/patches/lootvessel.json`: adds block behavior `MARustedLoot` to vanilla `game:blocktypes/clay/lootvessel.json` (ruin/dungeon/house vessels; vanilla variants `seed food forage ore tool farming arcticsupplies`, lootvessel.json:84). Code `S/Restoration/RustedLootBehavior.cs:71-113`: on break by a non-creative player (skipped with probability of the `wholeVesselLootChance` stat), for each roll group: with prob `chance x mult` ONE weighted entry spawns as item entity. Only `tool` and `ore` variants have mod rolls; the other variants get nothing. Explosion-destroyed vessels get nothing. Data `A/config/rustedloot.json` (generated by tools/datagen/gen-rusted.js):

| vessel | roll (rustedloot.json line) | chance per vessel | entry for .45 / M1911 | weight / total | per-vessel chance | qty |
|---|---|---|---|---|---|---|
| tool | rusted gun (:5, total weight 128.2) | 4.5 % | `rustedgun-m1911` (:39) | 18 (14.0 %) | 0.632 % | 1 |
| tool | corroded ammo (:149, total 131) | 7 % | `ammo-45acp` plain FMJ (:183) | 20 (15.3 %) | 1.069 % | 3-7 (avg 5) |
| tool | spent brass (:227, total 117) | 6 % | `casing-45acp` once-fired (:261) | 20 (17.1 %) | 1.026 % | 4-12 (avg 8) |
| tool | rusted parts (:299) | 5 % | `rustedpart-mechanism` 1 / `rustedpart-barrel` 1 (50/50) | | 2.5 % each | 1 |
| ore | corroded ammo (:319) | 2 % | `ammo-45acp` (:353) | 15.3 % | 0.305 % | 3-7 |
| ore | spent brass (:397) | 3 % | `casing-45acp` (:431) | 17.1 % | 0.513 % | 4-12 |
| ore | rusted parts (:469) | 4 % | same | | 2 % each | 1 |
Expected per 100 tool vessels: 0.63 rusted M1911, 1.07 ammo piles (5.3 rounds), 1.03 case piles (8.2 cases), 2.5 rusted mechanisms, 2.5 rusted barrels, plus 4.5 rusted guns of any type total. Per 100 ore vessels: 0.3 ammo piles (1.5 rounds), 0.51 case piles (4.1 cases). "Corroded ammo" on main is plain FMJ (not corroded; corroded type exists only on branch v07-bridge). Other rusted guns (full weight list in rustedloot.json:5-148) are 9mm/.357/etc., M9 18, M1911 18 are the two most common.
- Rusted M1911 -> real gun: Gunsmith Bench restore (`S/Restoration/RestoreRules.cs`; item attributes `rustedgun/m1911.json`: mechTiers iron|steel, barrel barrelshort, fat 1, seconds 6, durability 40-60 %). Needs 1x `modernarsenal:gunkit` (durability 4 uses, restore costs 2; recipe `recipes/grid/gunkit.json` "FAF,_I_": 2 `game:flaxtwine` + 1 `game:fat` + 1 `game:ingot-iron`; also sold), one mechanism part (iron/steel gunpart or `rustedpart-mechanism`), one `gunpart-barrelshort` (iron/steel or `rustedpart-barrel`), 1 `game:fat`; Bench = `gunsmithbench` block recipe above. Result flagged worn (+2 % jam) until fully repaired.

### Traders (A/patches/traders.json; patches into vanilla `game:config/tradelists/*.json`; prices in gears; "stacksize" = items per stack; stock semantic as vanilla, not verified)
| trader list | direction | item | stacksize | stock avg/var | price avg/var | traders.json line |
|---|---|---|---|---|---|---|
| trader-survivalgoods | sell | ammo-45acp | 12 | 36/8 | 4/1 | :54 |
| trader-survivalgoods | sell | ammo-45acp-plusp | 6 | 12/3 | 6/1.5 | :78 |
| trader-survivalgoods | sell | gun-m1911 | 1 | 2/1 | 30/6 | :150 |
| trader-survivalgoods | buy | ammo-45acp | 12 | 12/3 | 2/0.5 | :198 |
| trader-commodities | sell | gunkit | 1 | 2/0.5 | 5/1.25 | :222 |
| trader-commodities | sell | gunpart-lens | 1 | 4/1 | 3/0.75 | |
| trader-commodities (vanilla) | sell | blastingpowder (2/stack) | 2 | 8/2 | 2/0.5 | survival trader-commodities.json:~127 |
| trader-commodities (vanilla) | sell | saltpeter / ore-sulfur | 8 / 8 | 8/2 / 4/1 | 2 / 4 | survival trader-commodities.json:~114,~140 |
- Mod does NOT sell .45 HP, .45 primers, priming compound, .45 casings, press or mould; does not buy .45 casings (buys casing-9mm, -556, -3006, -357, hull-12ga at 1 gear per 32/16). Other sold guns: M9 (treasurehunter, 34 gears), Marlin 39A (22), Win21 (38) etc. `TraderFilter.cs` strips disabled guns at runtime. Which trader types exist in vanilla (survivalgoods = "Survival goods" trader, commodities, treasure hunter) is vanilla knowledge; the m1911 is only in survivalgoods.

### Creature drops / other
- Creature drops: NOT FOUND (no "drops" in A/entities or bosses.json; no death-drop code). Entities dir only has gib, grenades, rocket, targetdummy.
- Backrooms bridge: NOT on main. It exists only on branch `v07-bridge` (commit 5155a6c "v07-bridge: corroded rounds, modernarsenal:bridge and modernarsenal:noise events", version 0.500.0-pre.3). There `docs/API_NOTES.md:643-700` define query event `modernarsenal:bridge` (returns bridge=1, version, rustedLoot, lootMult, disabledGuns, guns=23, calibers (incl. 45acp), corrodedAmmo) used by the Backrooms mod to give MA loot (`ammocorroded-<caliber>`, `rustedgun-<id>`, `casing-<cal>`, `gunkit`...) honoring RustedGunLoot/RustedGunLootMult; and broadcast `modernarsenal:noise`. On main `docs/API_NOTES.md` has no bridge section and `S/Bridge/` does not exist. (The 23 guns figure also true on main: 23 files in itemtypes/gun.)
- Test menu / kit (dev tools, not survival): `/arsenal kit [all|guns|ammo|attachments|bags]` and F8 menu give items (`S/Debug/TestKit.cs`, `ArsenalCommands.cs:11-32`), gated by `TestMenuMode` (default "Always", needs gamemode privilege).
- Handbook `patches/handbook-extra.json` is only handbook text. Vanilla stackrandomizer/trader paths only for the vanilla components above.

## 4. First-join / starting-kit code
- NOTHING gives items on join. Server `PlayerNowPlaying` handlers: `ArsenalConfig.cs:303` (sends synced config), `Explosives/MAItemGrenade.cs:160` (OnPlayerJoined: clears stale pulled-pin flag, via ExplosivesModule.cs:30), `Debug/TestMenuServer.cs:50,395` (re-applies cheat flags). Also `PlayerRespawn` in TestMenuServer.cs:52 and `PlayerDeath` handlers in FirearmServer/HolsterServer/TripodModSystem (state reset only).
- Onboarding (`S/Onboarding/`: TipsSystem.cs, TipPolicy.cs, KeyConflicts.cs) is CLIENT only (`ShouldLoad` client, TipsSystem.cs:53): one-time vanilla discovery toasts (first gun held, bench seen, rusted gun, jam, empty gun, settings pointer), triggered on `LevelFinalize`, no handbook is given to the player and no item is given. State: client file `ModConfig/modernarsenal-tips.json`, class `TipsFile`/`PlayerTips` keyed by player UID (`Seen` list, `ConflictHash`) (TipsSystem.cs:17-30, load/save :68-86, `Mine()` :88). Hotkey-conflict check once per join.
- Other per-player persistence: NONE server-side found (no `GetModdata/SetModdata`, no SaveGame data, no per-player WatchedAttributes flag). Items carry state in stack attributes (`ma:*`, casetier, jammed, worn, zero). Client-only files: `ModData/modernarsenal/ads-restore.json`, `fphands-restore.json`. So a "first-join kit given" flag has no existing store: it would be new (options: `IServerPlayer.WorldData`/`entity.WatchedAttributes` bool, `sapi.WorldManager.SaveGame.StoreData`, or a stack/attribute). Reusable giving helper: `S/Debug/TestKit.cs:82-110` `TestKit.Give(world, receiver, stacks)` (guns to hotbar via `GivePlacement`, else backpack, else `TryGiveItemStack`, overflow dropped). Casing/ammo ItemStack building: `AmmoUtil.AmmoItem` (`S/Shared/AmmoUtil.cs`).
- Pistol ammo counting: HUD/reload read loaded rounds as stack attribute and draw from inventory ammo items (any `ammo-45acp*`).

## 5. Version string "0.500.0-pre.2" (a bump to 0.510.0-pre.1 touches these; paths relative to repo root)
Code/metadata:
- `ModernArsenal/modinfo.json:5` `"version"` and `:6` `"networkVersion"`.
- build.ps1 reads version from modinfo.json (build.ps1:30-32, zip name `dist/modernarsenal_<version>.zip`, :63); no hard-coded version there. No version string in tests/, in `ModernArsenal/src/` or the .csproj (grep for 0.500 found only comments "v0.500").
Docs and generators:
- `CHANGELOG.md:5` heading `## [0.500.0-pre.2] - 2026-11-23` (and line 9 mentions a game-version/save line with the version context).
- `README.md:3` banner, `:449` (settings added in / `networkVersion 0.500.0-pre.2`), `:457` (network protocol sentence), `:488` (multiplayer caveat).
- `MODDB.md:5` banner.
- `docs/FAQ.md:3` banner, `:130`, `:148`, `:161`.
- `docs/moddb-description.html:24` banner, `:374`.
- `tools/moddb/out/preview.html:24`, `:374` (generated copy of the above).
- Handbook "New in" notes (single source `tools/datagen/gen-guide.js:189` `H('New in 0.500.0-pre.2')`, and `:110` text "New in 0.500.0-pre.2:" inside the controls page; merged into lang via docs/lang-keys-guide.json): `docs/lang-keys-guide.json:5` (key `handbook-controls-text`) and `:17` (key `handbook-server-text`).
- Per language in `ModernArsenal/assets/modernarsenal/lang/`: `en.json:1025` (handbook-controls-text) and `:1037` (handbook-server-text); `de.json`, `es-419.json`, `es-es.json`, `fr.json`, `pl.json`, `pt-br.json`, `ru.json`, `zh-cn.json` each at `:996` (handbook-controls-text) and `:1008` (handbook-server-text). Each non-English file writes the heading in its own language ("Neu in", "Новое в", ...) around the same version string, so replace by the version token. Machine-drafted lang: see docs/TRANSLATING.md.
- Not hits (info only): `dist/` has zips `modernarsenal_0.500.0-pre.1/2/3.zip` (build output); docs/DESIGN.md says "Current values (0.500.0-pre.1 ...)" at :144 (different string); `docs/reports/*` mention 0.500 in prose.
- Note branch `v07-bridge` already carries version 0.500.0-pre.3 (modinfo) and `dist/modernarsenal_0.500.0-pre.3.zip` exists, unrelated to main's strings.
