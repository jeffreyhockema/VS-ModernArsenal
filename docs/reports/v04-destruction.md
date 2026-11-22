# v0.4 destruction: material-based block destruction

## What changed
- `ModernArsenal/src/Explosives/BlastRules.cs` (new, pure, unit tested): the ONE strength table. Tiers by material name:
  Never (air, liquids, lava, fire, mantle), Immune (stone, ore, metal), Hard (brick, ceramic: only RPG-class power >= 2.5, reach 0.3 of the crater, peak chance 0.35),
  Medium (wood, ice: reach 0.8, peak 0.9), Soft (soil, gravel, sand, snow, plants, leaves, glass, cloth, wool, other: reach 1.0).
  Chance is full inside 55 % of the reach and falls linearly to 0. Block resistance shortens the reach slightly. Crater radius = destructionRadius x 1.45 (frag 2 -> 2.9, rocket 3 -> 4.35).
- `ModernArsenal/src/Explosives/BlockDestruction.cs` (new, server): per-block crater. Blocks are visited nearest first and only touched when EXPOSED (a nearer 6-neighbour is open air or already destroyed), so walls shield what is behind them.
  Hard cap `ExplosionMaxBlocks` (220), one `IBulkBlockAccessor` commit, neighbour updates afterwards (loose sand/gravel/plants fall). Never destroyed: land claims the cause cannot build in (checked PER BLOCK; non-player or offline cause = any claim blocks), reinforced blocks (`ModSystemBlockReinforcement`), containers (`ExplosionProtectContainers`, default true), block entities of other mods' blocks, bottom 2 layers / mantle.
  Drops: each destroyed block rolls `ExplosionBlockDropChance` (0.3), then drops are merged into a few stacks (max 24 item entities) and flung out.
- `Explosion.cs`: `material` runs `BlockDestruction.Apply` (vanilla call stays cosmetic, EntityBlast radius 1); `all` keeps the old vanilla RockBlast path with the whole-blast claim check; `off` neither.
- `BlastFxPacket` (in BlockDestruction.cs, channel `modernarsenal-explosives`): up to 56 destroyed-block samples + up to 12 cosmetic chips (stone surfaces that survived), block id + offset, sent to players within 128 blocks.
- `BlastDebrisFx.cs` (client): handles the packet. Debris choice: client particle cubes tinted from the block's real texture colour (`Block.GetRandomColor`), 2-4 chunks per sample launched outward and upward with gravity, terrain collision and bounce, 2-4 s life, plus lightened dust puffs. Chosen over `EntityBlockFalling` or a custom entity: no entity ticks or network entity spawns, cannot re-place blocks, trivially capped (260 particles per blast). Cost: chunks are particle cubes, not exact block-textured cubes.
- Config (`ArsenalConfig.cs`): `ExplosionBlockDamage` ("off"|"material"|"all", default "material"), `ExplosionProtectContainers`, `ExplosionBlockDropChance`, `ExplosionMaxBlocks`, `ConfigVersion`.
  Migration: the legacy `ExplosionsDestroyBlocks` bool is read once, never written back. A pre-0.4 file (ConfigVersion 0): `true` -> "all" (admin opted in, behaviour kept); `false` -> "material". An explicit old `false` cannot be told from the 0.3 default (the file always contained it), so it becomes the new default as the user asked. Admins who want blocks intact set `"ExplosionBlockDamage": "off"` (ConfigVersion is then 1 and the choice sticks across saves).
- Admin `/arsenal status` shows `Explosion block damage: <mode>`. Docs: gen-guide.js (handbook + server text), README table, FAQ, `docs/lang-keys-admin.json`; `lang/en.json` regenerated. Other languages keep their old handbook text (lead: translate).
- Bullets unchanged: `BulletsBreakGlass` already breaks glass by material (including panes, with the same claim rule); bullets never dig soil. Not extended (kept modest).
- Test harness: `/mashot fill`, `/mashot blast <power> dx dy dz`, shot key `fireCmd` (AutoShot.cs, AutoShotRunner.cs).
- Tests: `tests/ModernArsenal.Tests/BlastRulesTests.cs` (material table, falloff, modes, config migration). 97 tests pass.

## Verification
See the screenshots section below.

## Known limits / taste decisions
- Old explicit `false` is migrated to "material" (documented above).
- Crater multiplier 1.45, wood reach 0.8, brick 0.35 at the core are taste values; all live in `BlastRules`.
- Container protection treats `IBlockEntityContainer` only; other game block entities (signs, torches) can break.
- Debris are particles, so chunks vanish after 2-4 s and do not interact with entities.

## Screenshots (autoshot/out is gitignored; paths in the worktree)
`tools/shapepreview/autoshot/out/destr2/` (first debris tuning) and `.../destr3/` (final debris size): `<target>_0before`, `<target>_frag|rpg_a0080..a3500` (frames 80 ms to 3.5 s after detonation), `_final`.
- Dirt hill: frag grenade (power 2) leaves a ragged crater with block-coloured chunks and dust; RPG (power 3) a larger one (`destr3/dirt_rpg_a0200.png`). Real RPG shot: `destr2/dirt_realrpg_a0600.png`.
- Plank wall (oak): holes blown near the blast, chunks in flight (`destr3/plank_rpg_a0400.png`, `destr2/plank_rpg_final.png`).
- Granite wall: untouched except scorch decals (`destr2/stone_rpg_final.png`).
- Unit tests 97/97 pass, release build 0 warnings 0 errors, boot test errors=0 (log shows `explosion block damage material`).
- Debris was too small in destr2; chunk size 0.5-0.95, 3-5 chunks per sample and faster launch in destr3 read clearly.
