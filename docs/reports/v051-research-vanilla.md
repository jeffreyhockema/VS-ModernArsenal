# Vanilla VS 1.22.7 research for gun-mod balancing

Root for asset paths: G:\Games\Vintagestory\assets\survival\ (abbrev `S\`). "CE" = community estimate. Hits-to-kill = ceil(HP/6) body, ceil(HP/9.6) head.
No creature damage-reduction / armor / knockback-resist-vs-bullets attribute exists in any creature entity JSON (only bears have knockbackResistance 0.5-1.0; armor attributes exist only on wearables). No regeneration keys for creatures in entity JSON (grep "regen" empty). Engine-side (DLL) behavior not verifiable from assets: "not found".

## 1. Creature health (S\entities\...)

Hostile (lore\drifter.json, shiver.json, bowtorn.json, bell.json, bellmini.json, locust.json, locust-hacked.json, boss\*.json)
| Creature | HP | body | head | melee dmg (tier) |
|---|---|---|---|---|
| drifter normal | 12 | 2 | 2 | 2.5 (0) |
| drifter deep | 16 | 3 | 2 | 4 (1) |
| drifter tainted | 22 | 4 | 3 | 8 (2) |
| drifter corrupt | 30 | 5 | 4 | 12 (3) slashing |
| drifter nightmare | 40 | 7 | 5 | 20 (4) |
| drifter double-headed (storm-only boss) | 54 | 9 | 6 | 24 (4) |
| shiver surface | 14 | 3 | 2 | 2.5 (0) |
| shiver deep | 19 | 4 | 2 | 4 (1) |
| shiver tainted | 25 | 5 | 3 | 8 (2) |
| shiver corrupt | 34 | 6 | 4 | 12 (3) |
| shiver nightmare / stilt | 45 | 8 | 5 | 20 / 24 (4) |
| shiver bellhead | 66 | 11 | 7 | 24 (4), knockback 4 |
| shiver deepsplit (storm boss) | 60 | 10 | 7 | 24 (4) |
| bowtorn surface/deep/tainted/corrupt/nightmare/gearfoot | 10/13/18/25/32/50 | 2/3/3/5/6/9 | 2/2/2/3/4/6 | melee 1.5/2.5/5/7/12/14 (tier 0-4); also ranged (not parsed) |
| bell (bell-normal) | 100 | 17 | 11 | none (bellalarm AI) |
| bellmini | 10 | 2 | 2 | none |
| locust bronze / corrupt / corrupt-sawblade | 6 / 12 / 40 | 1/2/7 | 1/2/5 | 1.5 (t2) / 4 (t3) / 16 (t3 slash) |
| locust hacked (player-owned) bronze/corrupt/sawblade | 18 / 36 / 140 | 3/6/24 | 2/4/15 | same as above |
| eidolon-immobilized (boss) | 500 | 84 | 53 | 12 (t3 slash), throws projectiles |
| erel (boss) pristine/corrupted | 200 | 34 | 21 | dive 20, swoop 15 blunt; feather volleys 4.5-9 piercing |
Drifters flee: chance on damage 0.15 normal ... 0.01 nightmare (emotionstates). Normal drifter flees from players in daylight (minDayLight 0.925; deep 0.97; others never).

Animals (animal\...)
| Creature | HP | body | head | melee dmg (tier) / behaviour |
|---|---|---|---|---|
| wolf adult male / female (only type: eurasian) | 15 / 14 | 3 | 2 | 8 slash (t2); flees <30% HP 75% |
| wolf baby | 5 | 1 | 1 | none |
| hyena spotted adult | 12 | 2 | 2 | 6 slash; baby 5 |
| bear sun | 34 | 6 | 4 | 4 (t2) |
| bear panda | 38 | 7 | 4 | 8 |
| bear black | 44 | 8 | 5 | 10 |
| bear brown | 64 | 11 | 7 | 12 |
| bear polar | 66 | 11 | 7 | 16; knockback resist black/sun/panda 0.5, brown 0.9, polar 1 |
| pig eurasian/redriver/warthog adult | 15 | 3 | 2 | 5 male /4 female (t1) |
| pig eurasian elder | 45 | 8 | 5 | 10 male /8 female (t2) |
| pig baby | 7 | 2 | 1 | none |
| deer: pudu 6; redbrocket 10; pampas 10; water 11; whitetail/marsh/caribou/chital/guemal/taruca/fallow 21; elk 30 | | 1/2/2/2/4/5 | 1/2/2/2/3/4 | male 12 (elk) 8 (whitetail) 1 (pudu) default 6, female 4-9 (t2), only fight when aggroed |
| deer baby | 2-9 (default 6) | | | none |
| moose adult | 21 | 4 | 3 | 12 male / 9 female (t2); baby 6 |
| goat adult male 19 (markhor/turdag 20; muskox/takingold 25), female 17 | | 3-5 | 2-3 | 6-9.5 (t2); baby 10 |
| sheep (bighorn, mouflon) male 19 / female 17 | | 4/3 | 2/2 | 7.5 / 6 (t2); baby 10 |
| gazelle thomson adult | 19 | 4 | 2 | none; baby 5 |
| fox adult (red, arctic) | 5 | 1 | 1 | 4 slash; baby 3 |
| raccoon adult | 5 | 1 | 1 | 3 (when aggroed); baby 5 |
| hare (all types) | 3 | 1 | 1 | none |
| chicken adult | 2.5 | 1 | 1 | rooster 0.05/0.25; baby 1.5 |
| fish: reef 2; saltwater amberjack/mahi/wreckfish 6, coelacanth 12, sturgeon 24; freshwater sheatfish 12, arapaima 24 (bite 1-3) | | | | |
| grub/earthworm 1; elk-tamed/semitamed adult 30 | | | | |
| villager 1000 (hits 5); trader 25 (hits 5) | | | | |
Elk (deer-elk) is the "elk"; moose is separate. No bighorn/bear other species beyond those listed.

### Spawning (entity spawnconditions; "runtime" = ongoing, "worldgen" = initial chunk gen)
- Drifter (drifter.json): runtime group hostile, lightLevelType **OnlyBlockLight**, maxLightLevel 7 (sunlight is ignored, so lack of torches counts as dark even in day), chance 0.1 (per try). maxQuantity normal 10, deep 4, tainted 3, corrupt 3, nightmare 3, double-headed 0 (storm only). Group size: normal invexp avg 1; others 1-2. Height bands (fraction of world height): normal minY 0.85 (maxY 2) i.e. only very high terrain naturally; deep 0.22-0.89; tainted 0.1-0.55; corrupt 0-0.35; nightmare 0-0.23. So natural surface-level drifters are rare; the common surface source is temporal storms/rifts. Shiver max 1-2 per player, bowtorn 1 (same bands). Bell: maxLight 5, chance 0.0018, maxY 0.7 (underground), max 3. Sawblade locust: chance 0.0015, maxY 0.7.
- Storm spawns (config\mobextraspawns.json): patterns default(5)/drifterstorm/shiverstorm/bowtornstorm/... ; groups drifter 0.5, shiver 0.25, bowtorn 0.25 by default; tiers normal..nightmare by storm strength; bosses (double-headed drifter, deepsplit shiver) 1 per storm (chancePerStorm 1). Devastation area: tainted/corrupt.
- Rift weather (config\riftweather.json): calm 40% (mobSpawnMul 0), low 15% (0.2), medium 30% (0.5), high 15% (1), veryhigh 5% (1.5, needs day 20+), apocalyptic 2% (4, needs day 30+); durations ~9-20 h.
- Temporal storm frequency default: not in assets (worldconfig embedded in DLL). Wiki (CE/official): standard ~every 10-20 days, strength grows 10%/storm up to 100%; storms last up to ~2.4-4.8 h; announced ~8.4 h and 0.5 h ahead. Lang options list 3-6 / 5-10 / 10-20 / 20-30 / 30-40 day settings (game\lang\en.json "worldconfig-temporalStorms-*").
- Wolf (male spawner with female + 2 babies companions): worldgen 0.07 tries/chunk, group avg 2 (var 3); runtime chance 0.0002, max 5, group avg 3; needs temp -15..15, rain>=0.25, forest>=0.5; min dist to player 24.
- Hyena: 0.3/chunk, group 2, temp 25-40, rain 0.1-0.39; max 4 runtime.
- Bear: worldgen 0.007/chunk, group 1; runtime chance 0.000015, max 1 (4 per bear group); biome-bound per species (temp/rain/forest).
- Pig: eurasian adult male 0.04/chunk group 2.5 + 2 females + 2 babies; elder 0.004; redriver/warthog 0.02; runtime max 5 eurasian.
- Deer: 0.003-0.006/chunk group avg 2 +female+babies, max 12 per deer group; sheep bighorn 0.07/chunk group 3 + 2 females + 4 lambs, max 8; goat 0.002-0.05/chunk by species, max 8; moose 0.0015/chunk; gazelle 0.02/chunk group avg 6; fox 0.075-0.15; hare 0.075-0.14; raccoon 0.06; chicken (rooster) 0.1/chunk group avg 4 + hens + chicks.
- Ruinous caveat: trees/forest/temp conditions mean local density varies hugely.

## 2. World structures and loot

Semantics of "chance" in structures.json are NOT documented in assets/wiki (wiki only gives blockpatch semantics: chance = expected instances per chunk; unverified for structures). File has global `chanceMultiplier: 0.46` (S\worldgen\structures.json). If per-chunk (1 chunk = 32x32 = 1024 blocks^2, 976 chunks/km^2), surface chance*0.46*976:
- surfaceruins (housetiny + housesmall) chance 0.03 -> ~13/km^2; raresurfaceruins (standalone, ancient) 0.005 -> ~2.2/km^2; specialsurfaceruins 0.02 but minSpawnDistance/minGroupDistance 10000.
- arcticsupplies 0.02 x3 layers (maxTemp -14).
- buriedtreasurechest common 0.1 / uncommon 0.05 / rare 0.01, depth invexp avg 3-3.5.
- Underground chances (undergroundruin small 130 / medium 50 / large 10; gates [translocator] 70; lakes 1.3) are far above 1 so cannot be per-chunk attempts; unit is unknown ("not found"). Do not trust the per-km^2 numbers for these. CE: underground ruins are found regularly while caving, translocator sites are not rare.
- Trader camps (code trader-*): minGroupDistance 600; chances forest 1.5, shallow 1.5, hotdry 2, repurposed 0.8, cold 1, plains 1, outpost 0.1, treehouse 0.3 (biome conditions per entry). Traders are static camps (no caravans in assets).
- Story: treasurehunter within +-1000 blocks of spawn, resonance archive 4000-6000 blocks Z from spawn, lazaret 7000-8000 X, village ~6-8k from lazaret, tobiascave, devastation area (storystructures.json). Single instance each.

### Loot containers in schematics (S\worldgen\schematics, counted by script)
Surface ruins mostly use `randomizer-normal` blocks, each choosing one slot by weight (e.g. tiny1: 6 lootvessel types weights 3,3,3,4,3,4 vs "nothing" 80 -> 20% chance of one vessel per randomizer). Expected lootvessels per ruin (decoded from randomizer slot weights) plus fixed chests/crates:
| Group (n schematics) | exp. lootvessels/ruin | fixed containers (chest/crate/shelf/vessel) per ruin |
|---|---|---|
| housetiny (40) | 0.20 | 0 |
| housesmall (26) | 0.62 | ~0.2 |
| housemedium (23) | 1.28 | ~0.5 |
| civic (17) | 2.6 | 0.5 (+bookshelves) |
| military (12) | 2.1 | 0.4 |
| religious (14) | 1.5 | 0.5 |
| religiouslarge (6) | 5.4 | 2.3 + bookshelves |
| agricultural (11) / agriculturallarge (2) | 1.5 / 6.7 | 0.1 / 1 |
| aqueduct (6) | 0.85 | 0 |
| standalone (5) / ancient (7) | 1.1 / 0 | 0.4 / 0.3 |
| special (2) | 11.7 | 12.5 |
| underground (57) | ~0.6 (direct ore vessels + randomizers) | 2.5 avg (median 1, max 12; ~1.1 chests, 0.9 crates, bookshelves) |
| translocator (4) | 0 | 8.25 (chests 3.25 + crates 5) |
| buriedtreasure (23) | 0 | 1.0 chest (fixed contents e.g. metalplate-lead, hammer-iron, blade-falx-iron) |
| arcticsupplies (37) | 1.9 (arcticsupplies type) | chest 0.3 |
| trader camps (260) | 0 | 3.6 (chests 1.3, crates 1.6, barrels 0.4) |
Vessels per surface ruin overall: ~0.2 (tiny) to ~2.6 (civic); a typical mix ~0.7. Meaning an average ruin gives well under 1 vessel; chests/crates in randomizer-filled stackrandomizers matter more.

### lootvessel (S\blocktypes\clay\lootvessel.json): variants seed, food, forage, ore, tool, farming, arcticsupplies
lootTries: seed 1, food 1, forage 2.5, ore 1.35, tool 2.2, farming 2.5, arcticsupplies 2.5 (chance = weight in the list; tries semantics assumed weighted rolls - unverified).
- ore: coal (lignite/bituminous) 2-12 w1; nugget-nativecopper | ore-quartz | nugget-galena 2-8 w1; nugget-galena/cassiterite/sphalerite/bismuthinite 4-12 w0.2; limonite/gold/chromite/ilmenite/silver/magnetite nuggets 4-12 w0.1. **No saltpeter, sulfur, blasting powder, brass, ammo in vessels.**
- tool: flint axe/shovel/knife (w1 each), copper/tinbronze tools w0.1, gear-rusty 2-4 w0.1.
- farming: flaxtwine 2-10 w0.35, flaxfibers, feather, seeds, basket; food: grain 8-15 + rare tuningcylinder; forage: flint, sticks, stone, clay, honeycomb; seed: seeds.
### Chest/crate contents (stackrandomizer items, S\itemtypes\meta\stackrandomizer.json; chest slots roll these) - the ammo-relevant ones
- "*-resource" (weights total 100): **saltpeter avg 13 (var 7) w9.2 (9.2%)**, flaxtwine avg 4 w5.5, metal-scraps 13 w8, rope, flint, lime, leather-normal-plain 2 w0.8.
- "*-materials-mining" (total 100): **blastingpowder avg 6 (var 5) w8.8**, **ore-sulfur avg 5 w0.9**, ore-cinnabar 5 w2.8, metal-scraps 10, quartz 17.5, borax, olivine. (stackrandomizer-mines.json also lists blastingpowder w1.)
- "*-ingot" (total ~192): lead 1.5 w55, tin w46, zinc w38, copper 2.5 w32, molybdochalkos w8, **brass 1.5 w7**, bismuth 2, bronzes w1 each.
- "*-ore": quartz/lignite/malachite poor/native copper medium (6 each) w80; galena medium w50; sphalerite medium w40; iron ores w50-60.
- "*-fuel": charcoal 6 w14 (of ~800). "*-coppertool", "*-copperweapon" etc.
Which schematics reference these randomizers (count of schematics): underground ~7 ore, 7 ingot, 20 resource, 8 mining; surface civic/housemedium/religious etc. 1-5 each; story/village/archive many. Rough value: a chest with a "resource" roll is ~9% saltpeter (13 items) so ~1.2 saltpeter per resource roll.

## 3. Progression milestones (ore deposits S\worldgen\deposits; mining tiers S\blocktypes\stone\ore-*.json; tool tiers S\itemtypes\tool\pickaxe.json)
Pick tiers: flint/stone 1(?), copper pick 2, tinbronze/bismuthbronze/blackbronze 3, iron 4, steel 5.
Block requiredMiningTier: nativecopper/malachite/galena/cassiterite/sphalerite/bismuthinite/lignite/sulfur/alum 2 (copper pick); bituminous coal, anthracite, cinnabar, quartz, borax, limonite/hematite/magnetite 3 (bronze pick; iron ore needs bronze pick); silver/gold quartz 3, pentlandite 4, chromite/ilmenite 5.
Ore drop 1.25 ore (nugget) per block; graded ore (poor/medium/rich/bountiful) yields nuggets of differing count.
| Material | Source (vanilla) | Earliest tech | Notes |
|---|---|---|---|
| copper | native copper: surface deposit triesPerChunk 0.2 (poor/medium, tiny radius, surface block "looseores-nativecopper" 33%), deep deposit 25 tries/chunk, yPosRel 0.3; malachite 10/chunk only in limestone/marbles; nuggets also vessels, traders (nugget-nativecopper 2 gears each) | stone age: knap/loose nuggets; mining needs copper-tier... first pickaxe-less: pick up loose ore; then smelt in clay crucible+firepit (copper melt ~1084C needs bellows/charcoal pit) | pickaxe-copper needs tier-2 block, so loose nuggets bootstrap |
| zinc -> brass | sphalerite 12.5 tries/chunk, medium/rich in sedimentary; brass alloy S\recipes\alloy\brass.json 60-70% copper : 30-40% zinc (ingot ratio). Zinc melts ~420C but needs cast/ingot first | copper age; bronze pick unnecessary (tier 2) | brass also appears as ingot (w7 in ruin ingot stacks); zinc ingot w38 |
| lead | galena 40 tries/chunk (sed. rocks) tier 2; lead ingot w55 in ruin chests; omokpiece-lead sold | copper pick | silver child deposit in galena |
| tin / bronze | cassiterite 7 tries/chunk (+0.1 massive), only in igneous/metamorphic rocks; tinbronze 88-92% Cu / 8-12% Sn; bismuthbronze, blackbronze also | copper tier | traders sell nugget-cassiterite/bismuthinite/sphalerite/nativecopper |
| iron | limonite 0.8, hematite 0.5, magnetite 0.3 tries/chunk, radius 26 (huge but rare), tier 3 (bronze pick); smelt in bloomery -> bloom -> anvil (tier-2 bronze anvil per wiki) | bronze age | meteoric iron alternative |
| steel | cementation furnace (S\blocktypes\stone\cementationfurnace) from iron ingots + charcoal/coal, ~days; steel anvil work needs iron anvil (wiki: tier 3) | iron age | anvil wiki tiers: copper anvil tier 1 (copper/bronze-ish), tin bronze anvil tier 2 (iron), iron anvil tier 3 (steel) |
| saltpeter | worldgen deposit "saltpeter" (S\worldgen\deposits\mineralore\saltpeter.json): disc-followsealevel, in air (cave walls), triesPerChunk 7, radius ~10, coating block "saltpeter-*" drops avg 0.5 saltpeter per block (block S\blocktypes\stone\saltpeter.json); also ruin chests (above) and trader-commodities (2 gears per 8) | any pickaxe/knife; no tech | cannot be crafted in assets (no recipe producing saltpeter found) |
| sulfur | ore-sulfur deposit 15 tries/chunk, sedimentary rocks, thickness 1, yPosRel 0.6 +-0.3, tier 2; quern/ground into powder-sulfur x2 (S\itemtypes\resource\ore-ungraded.json grindingProps) | copper pick + quern | trader sells 4 gears/unit |
| charcoal | charcoal pit | stone age | trader sells 2 gears |
| cinnabar | 1 try/chunk, igneous/metamorphic, tier 3 | bronze pick | no recipe for ammo |
| blasting powder | recipe S\recipes\grid\blastingpowder.json: shapeless 4 saltpeter + 2 powder-sulfur + 1 ore-bituminouscoal (needs tier-3 pick; NOT charcoal) -> 6 blastingpowder. Used for bombs (recipes\grid\bomb.json: 4 blastingpowder + flaxtwine + linen -> 8 bombs; bomb-stone/scrap add iron-oxide powder/scraps) | bronze pick (coal) | sold by commodities trader (2 gears per 2? stock 8) and found in mining chests |
| flax twine | recipes\grid\twine.json (from flaxfibers via crafting), vessels (farming), trader | no tech | |
| leather | hide + barrel tanning recipes\barrel\leather.json (tannin/lime) | stone/barrel | trader sells nothing; villager Gerhardt sells leather 16 gears/4 |
Time to milestones (community estimate, not in assets): copper tools within first 2-5 in-game days of focused play (~2-4 real hours); tin bronze ~ day 10-20 (cassiterite is rare and only in specific rocks); iron + bloomery ~ day 20-40; steel ~ day 40-60 solo (one hosting FAQ: 40-60 days to steel solo; forum: steel cementation about a week). VS day = 24 in-game hours = ~48 real minutes at default 1.0 speed? (default 24h day lasts about 1 real hour in the default config) - CE.
Anvil: wiki: copper anvil = tier 1 (works copper; tier-3 bronze per another wiki snippet: "copper anvils can smith bronze, not iron"), tin/bismuth/black bronze anvil tier 2 (iron), iron anvil tier 3 (steel). Anvil block variants in S\blocktypes\metal\anvil.json: copper, tinbronze, bismuthbronze, blackbronze, iron, meteoriciron, steel. Tool tier needed for these anvils: made by smithing/casting; exact recipe not parsed.

## 4. Traders (S\entities\humanoid\trader-male.json/trader-female.json; S\config\tradelists\trader-*.json)
Trader types: agriculture, artisan, buildmaterials, clothing, commodities, furniture, luxuries, survivalgoods, treasurehunter (x climate cold/temperate/desert). Currency = gears (rusty gear). Trader money avg 20-50 (commodities 30, luxuries 50). Each trader samples `maxItems` entries from its list (commodities: 8 of 26 selling, 8 of 17 buying). Stock = lots, stacksize = items per lot (interpretation, unverified: price is per lot).
Only **trader-commodities** sells ammo inputs (probability each item appears ~8/26 = 31%):
| item | lot size | stock avg (lots) | price gears/lot |
|---|---|---|---|
| saltpeter | 8 | 8 | 2 |
| blastingpowder | 2 | 8 | 2 |
| ore-sulfur | 8 | 4 | 4 |
| charcoal | 8 | 8 | 2 |
| flaxtwine | 4 | 4 | 3 |
| nugget-nativecopper | 16 | 4 | 2 |
| nugget-cassiterite / bismuthinite / sphalerite | 5 | 6 | 2 |
| metalnailsandstrips-copper | 2 | 2 | 2 |
Other traders: survivalgoods sells arrow-tinbronze (8 lots of 8? price 2), tinbronze tools 10-11 gears; buys ingot-copper (1), ingot-tin (2), ingot-steel (3), leather, flaxtwine, charcoal. clothing buys flaxtwine, leather-normal-plain, ingot-copper (1 each). treasurehunter buys bomb-ore (2 gears, stack 6). luxuries sells omokpiece-lead. artisan buys charcoal. No trader sells lead/zinc/brass/gunpowder ingots, no steel, no ammo.
Villagers (Nadiya village story): agnieszka buys ingot-iron 4 gears, coal; gerhardt sells leather (16 gears/4); wall sells sulfur poultice only. Villager money 10-14.
Trader frequency: camps listed in section 2 (chance sums ~8.1 relative units vs surface ruins 0.03, i.e. orders of magnitude rarer than ruins in the structure's own units are NOT comparable; minGroupDistance 600 blocks between camps). Treasure hunter story trader near spawn (+-1000 blocks) always exists in the world.

## Not found
- Headshot multipliers, creature damage-reduction internals (engine code).
- Meaning/units of structure `chance` for underground structures; precise ruins per km^2 for underground.
- Default temporal-storm setting in assets (DLL-embedded); wiki says 10-20 days.
- Exact trader sale semantics of `stock` and `stacksize`.
