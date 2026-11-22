# 0.5 ballistics: simulated bullets

> **Screenshots:** the images this report refers to were removed from the repository in the 0.500 cleanup (they remain in the git history).

Branch `v05-ballistics` (worktree MA-wt/ballistics). Data contract: `brief-0.5-ballistics-contract.md` (loads.json, barrelMm, damage).

## What it does
- **Every shot and every pellet is a point-mass projectile** (real muzzle velocity, gravity 9.81, G1/G7 drag scaled by the load's BC,
  1 block = 1 m), integrated in fixed 2 ms steps (explicit midpoint) and collided per 16 ms chord. Flights live on a server tick list
  (no entities). A shot is simulated at once for 30 ms (close targets react as before), then by real time: a 300 m M40A3 shot lands
  0.41 s after the trigger, a 360 m Barrett shot 0.48 s.
- **Collision per chord**: blocks through `ShotTracer.TraceBlocks` (collision-box filter, glass breaking, claims), bodies through
  `ShotTracer.TraceEntity` with ONE candidate lookup per pellet and tick. TraceEntity is called unchanged (stable signature).
- **Terminal ballistics** (`Firearms/Ballistics/Terminal.cs`, pure): energy-based block penetration with ONE resistance table, entry and exit
  holes, deflection; energy-based over-penetration of bodies (hollow points never: the ammo's `penetrates:false`); ricochets off stone,
  ore, brick, ceramic, metal (steel targets) and ice below a critical grazing angle, with energy loss and scatter, up to two per bullet.
  A ricochet can still hit something.
- **Damage from energy** (see the model below): today's short-range damage holds for every gun's standard load; it falls with the energy
  the bullet still carries instead of the old linear falloff.
- **Client**: the shooter predicts with the same deterministic engine (same wire directions, seed, v0), remote players simulate from a
  compact launch packet. The streak follows the real curved path from the muzzle, impacts / entry and exit holes / ricochet sparks and
  whine play when the bullet gets there, remote supersonic bullets passing within 4 m crack, subsonic ones within 2.5 m whiz. The
  server's end points (`ShotResultPacket`) win: a pellet that ended elsewhere on the server is redrawn there, matching impacts are never
  drawn twice.
- **Muzzle velocity per gun**: `barrelMm` (real barrel length) on every gun; `v0 = refVelocity + velPerMm * (barrelMm - refBarrelMm)`,
  clamped to 0.6..1.4 x refVelocity, +1.5 % with a suppressor. Suppressed subsonic loads (.45 ACP, 9 mm 147 gr subsonic) are quiet:
  noise radius 6 blocks (x NoiseRadiusMult), fire-sound range 10 blocks.
- **Zeroing**: every sight has a zero; the bore sits below the sight line (sight height per sight) and is tilted so the trajectory crosses
  the crosshair at the zero (flat-ground zero: shooting steeply up or down hits high, as in reality). Irons 100 m (pistols and shotguns
  25 m), red dot 50 m, ACOG and scopes 100-600 m (Barrett scope 100-1000 m) with the new keys PageUp / PageDown. The zero shows small
  next to the ammo counter, only while aiming with an adjustable optic. Stored per gun stack (`ma:zero`), validated by the server.
- **Wind**: the VS wind at the shooter (`IBlockAccessor.GetWindSpeedAt`) mapped to 0..6 m/s, constant per shot; drag acts on the
  air-relative velocity, which is exactly the lag-time drift (unit test against Didion's rule). Config `BallisticWind` (default true).
- **Config**: `BallisticsMode` "realistic" (default) / "hitscan" (the old code path, untouched), `BallisticWind`. `/arsenal status` shows
  the mode, wind and bullets in flight; `/arsenal config BallisticsMode hitscan` validates the value; the startup summary line names it.
- **Tooltips**: the gun tooltip shows "Load: 62 gr M855 FMJ-SS · 879 m/s" (the loaded load from this gun's barrel) and the real
  per-pellet damage and pellet count, instead of the falloff range line, in realistic mode. The ammo tooltip is the ammo workstream's.
- **Sounds** (CC0, synthesized by `tools/ballistics/gen-sounds.js`, on the loudness ladder): `weapon/bullet-crack1..3` (N-wave snap +
  ground slap-back), `weapon/bullet-whiz1..2` (Doppler hiss), `weapon/ricochet1..3` (tick + tumbling whine).

## Damage model
Per hit: `baseDamage x DamageScale x (E_impact / E_muzzle)^k`, k = 0.6, where `baseDamage` is the stats' damage (gun, attachments,
config, overrides) WITHOUT the ammo type's `damageMult` (energy supersedes it, as the lead asked), and `DamageScale` is fixed per gun and
load at the muzzle:
- bullets: `(E_muzzle / E_ref)^k` capped at 1.25, `E_ref` = the gun's standard load at the muzzle. Together this is exactly the contract's
  `gunDamage * (E_impact / E_ref)^k`; the standard load gives 1.0 at the muzzle.
- shotguns (the caliber's standard load is shot): `gun damage x gun JSON pellets` is today's damage of one full standard shell, and every
  projectile of any load gets its ENERGY SHARE of it: `pellets_gun x E_projectile / (E_pellet_std x pellets_std)`. A full 00 pattern
  (9 pellets from loads.json) = 28.0 at the muzzle for the 870, like today's 8 x 3.5; #4 buck (27 pellets) = 32.4 spread over light
  pellets (1.2 each); a slug carries a shell's energy in one piece.
- times the construction multiplier (the old per-type multipliers moved here): hp 1.25, match 1.1, inc 1.1, ap 0.85, apinc 0.95,
  slug 0.7 (keeps today's slug balance: 26.0 vs 24.5), else 1.
- headshots, armour tier, AP/HP `armouredMult`, PlayerDamageMult and incendiary ignition are unchanged (same `ShotResolver.ApplyDamage`).

Energy kept (damage factor) of the standard loads, from `EnergyDamageTests`: rifles 0.99 / 0.94 / 0.77 at 10 / 50 / 200 m, .50 BMG
0.99 / 0.96 / 0.86, 9 mm 0.97 / 0.88 / 0.70, .45 ACP 0.99 / 0.95 / 0.83, 00 buck 0.92 / 0.72 / 0.44.

## Penetration table (`Terminal.Resistance`, J per metre of material for a 7.62 mm bullet, scaled by (d / 7.62 mm)^2 / hardness)
| material | J/m | | material | J/m |
|---|---|---|---|---|
| leaves | 30 | | wood (logs) | 900 |
| plant | 20 | | ice | 2200 |
| cloth | 120 | | other (gel, melon...) | 3000 |
| snow | 400 | | soil | 6000 |
| glass | 300 | | gravel, sand | 9000 |
| planks (and other wooden blocks) | 450 | | ceramic 15000, brick 20000 | |
| flesh (bodies, 0.6 x box width) | 2200 | | stone, ore 60000, metal 120000, mantle never | |

The path is measured through the block's collision boxes (a pane is ~0.1 m, a full block 1 m); the cost is jittered +-20 % (seeded,
the same on every side); 85 % of the remaining energy survives the exit; small random deflection. Results with the real loads.json
(`PenetrationTests`): every rifle passes a plank block and a glass pane 100 %; 9 mm passes a pane 100 %, a plank block 0 % from the M9
and 15 % from the MP5; .45 ACP 0 %; .50 BMG passes 8 plank blocks or 5 logs in a row; nothing passes stone, brick or metal (not even
.50 BMG AP); buckshot stops in planks. Bodies: rifles and the .50 over-penetrate a player-sized target, pistols and buckshot do not.

Ricochet critical angles (`Terminal.CriticalAngleDeg`): stone / ore 12 deg, brick / ceramic 10, metal 18, ice 8; buckshot x1.3,
slug x1.1, AP x0.75, HP x0.85. Chance `1 - (sin a / sin a_crit)^2`; the bullet leaves flatter (0.3-0.9 of the normal component),
keeps 45-85 % of its speed, +-2.5 deg sideways.

## Validation (unit tests, `tests/ModernArsenal.Tests/BallisticsTests.cs`)
Drag tables: the BRL standard G1 / G7 tables as distributed with JBM and py-ballisticcalc (`drag_tables.py`), copied verbatim into
`Firearms/Ballistics/DragTables.cs` (source cited there). The JBM online calculators are retired, so the references are Federal's published
table and the py-ballisticcalc reference trajectories (checked against JBM). Tolerance 3 % (0.6 in floor near a zero crossing).

| case | range | published v (fps) | ours | published path / drop (in) | ours |
|---|---|---|---|---|---|
| Federal GM308M .308 168 gr SMK, G1 .462, 2650 fps, 1.5 in sight, 200 yd zero | 100 yd | 2460 | 2456.7 (-0.13 %) | +2.1 | +2.14 |
| | 200 yd | 2277 | 2271.6 (-0.24 %) | 0 | 0.00 |
| | 300 yd | 2103 | 2094.4 (-0.41 %) | -8.9 | -8.89 (+0.1 %) |
| | 400 yd | 1936 | 1925.5 (-0.54 %) | -25.5 | -25.73 (-0.9 %) |
| | 500 yd | 1778 | 1765.5 (-0.70 %) | -51.5 | -51.97 (-0.9 %) |
| G1 0.223, 168 gr, 2750 fps (py-ballisticcalc / JBM) | 100 yd | 2351.2 | 2350.0 (-0.05 %) | 0 | -0.13 |
| | 500 yd | 1169.1 | 1163.5 (-0.48 %) | -87.9 | -89.0 (-1.3 %) |
| | 1000 yd | 776.4 | 769.8 (-0.84 %) | -823.9 | -834.4 (-1.3 %) |
| G7 0.223, 168 gr, 2750 fps (py-ballisticcalc / JBM) | 100 yd | 2545 | 2544.5 (-0.02 %) | 0 | 0.00 |
| | 500 yd | 1814 | 1810.7 (-0.18 %) | -56.2 | -56.3 (-0.2 %) |
| | 1000 yd | 1086 | 1080.2 (-0.53 %) | -399.9 | -401.8 (-0.5 %) |

Time of flight within 0.5 % (G1 0.118 / 0.859 / 2.508 s vs 0.118 / 0.857 / 2.495; G7 0.113 / 0.673 / 1.752 vs 0.113 / 0.672 / 1.748).
Wind: drift with 4 m/s crosswind 0.231 / 1.092 m at 300 / 600 m vs the lag-time rule 0.235 / 1.095 m. The 2 ms step against a
0.05 ms reference: identical to the mm after 2 s (.50 BMG, M855, 9 mm). The ammo workstream's own JS solver (`ballistics-solver.js`)
uses the same law and is pinned to Federal / Winchester / SIG data too.

Other tests: determinism (server 50 ms ticks vs client 16.7 ms jittered frames give bit-identical chords and events, rifle and 9-pellet
buckshot), seeds, deterministic sine, load parsing (contract schema, unknown keys ignored, bad rows skipped, the real 33-load file),
barrel formula, subsonic 9 mm from M9 / MP5 also suppressed, penetration table cases, block rows, bodies, ricochet angle cases (and a
flight skipping off a stone floor into a wall), zeroing (every gun x every sight x every zero: the path crosses the sight line within
2 mm; a 3D tilted shot at any yaw crosses the crosshair), energy damage per gun (whole shot = today's damage at the muzzle, within 5 % at
3 m), shotgun energy shares, packet budget (rifle launch + result 144 B, 00 buck 393 B), benchmark.

**Benchmark** (`BallisticsBenchmark`): 400 rifle bullets + 300 nine-pellet volleys (2800 projectiles, ~89 000 chords) flown to the end
tick by tick through walls and a floor: 1.3 ms per 50 ms tick on average, 2.3 us per chord including the test grid's voxel walk. In
game the VS block ray trace per chord dominates (one per pellet per 16 ms of flight) plus one entity lookup per pellet per tick.

## In-game verification (AutoShot, lock taken and released, 3 runs, fresh worlds)
Shot list `tools/ballistics/make-shots.js`; harness commands `/mashot range <dist> [lift]`, `rangeview`, `zero <m>`, `trail on|off`
(`Debug/Client/AutoShotBallistics.cs`; the trail draws each bullet's whole simulated path for 8 s). The server logs every pellet's end
while the harness runs. Screens in `docs/screens/v05-ballistics-*.jpg`.
- **M40A3 at 300 m** (M80 from 635 mm, 845 m/s): zero 100 -> impact 0.446 m below the aim point (the table says -45 cm); zero 300 ->
  +2 mm. `m40a3_300_z100_wall`, `m40a3_300_z300_wall` (the trail ends below the granite marker / at its centre), `m40a3_300_z100_a0360` (scope,
  "100 m" next to the counter).
- **Barrett at 360 m** (400 m lies outside the singleplayer chunk radius; the bullet then ends "unloaded" at ~480 m): zero 100 -> 0.68 m low;
  zero 400 -> 6 cm low and 19-25 cm downwind (live wind). `barrett_360_z100_wall`, `barrett_360_z400_wall`.
- **Penetration**: M4 through a plank wall into a dummy behind it (5.3 damage instead of 6.5: energy lost in the wood) and on into the
  chalk wall (`pen_planks_side`, `pen_planks_a0080`); M9 through a glass pane into the dummy (4.7), and the M9 stops in planks
  (`pen_glass_side`); a Barrett through four plank blocks.
- **Ricochet**: M4 grazing a granite strip at ~4.6 deg skips and climbs away (`ricochet_side`); one of four shots clipped a block edge
  instead (thin path) and stopped further on.
- **Shotgun**: 9 pellets of 00 buck on a wall at 10 and 25 m (`r870_10_wall`, `r870_25_wall`, `r870_10_a0100`), bullet holes at the
  trail ends; at 25 m one low pellet ricocheted off the stone platform.
- Bug found and fixed in the run: `TraceEntity` reported a dummy BEHIND a plank wall (its box test does not stop at the ray length), so
  bullets hit bodies through walls. `VsFlightWorld` now keeps only bodies in front of the block hit. **Hitbox agent / lead**: the old
  hitscan `ShotResolver.Resolve` passes the same bounded distance and may have the same problem; worth checking with the model-precise
  TraceEntity.

## Public API (for the ammo workstream: tooltips, handbook tables)
Namespace `ModernArsenal.Shared` (inside `ModernArsenal.Firearms.*` write `Shared.Ballistics`, the namespace `...Firearms.Ballistics` wins
the name lookup otherwise). Both sides; the table loads at start.
```csharp
LoadTable Ballistics.Load(ICoreAPI api)                 // done by FirearmsModule on both sides; warnings, never throws
LoadTable Ballistics.Table                              // .Loads, .Calibers, .Atmosphere, .Problems
BallisticLoad Ballistics.GetLoad(string code)           // "ammo-9mm" or "modernarsenal:ammo-9mm-sub"; null if unknown
BallisticLoad Ballistics.GetLoad(string caliber, string type)   // "556", "m193" -> ammo-556-m193 (fmj -> ammo-556)
BallisticLoad Ballistics.StandardLoad(string caliber)   // calibers[cal].standardLoad, else ammo-<cal>
string Ballistics.AmmoCode(string caliber, string type)
double Ballistics.MuzzleVelocity(FirearmProps gun, BallisticLoad load, bool suppressed)   // m/s, barrel formula + suppressor
double Ballistics.MuzzleVelocity(double barrelMm, BallisticLoad load, bool suppressed)
TrajectoryPoint[] Ballistics.Simulate(BallisticLoad load, double v0, double[] rangesM, double zeroM = 100, double sightHeightM = 0.05, double crossWindMs = 0)
    // rows: Range (m), Height (m vs the sight line, negative = low), Velocity (m/s), Energy (J per projectile), Time (s), Drift (m)
    // e.g. Simulate(l, v0, new[] {100.0, 200, 300}, 100, 0.065) = drop table with a 100 m zero; zeroM 0 = bore line, no zero
double Ballistics.ReferenceEnergy(FirearmProps gun, BallisticLoad load)   // E_ref (J)
double Ballistics.MuzzleDamageScale(FirearmProps gun, BallisticLoad load, double v0), ConstructionMult(string), EnergyFactor(e, eRef), Retained(e, eMuzzle)
string Ballistics.LoadLine(BallisticLoad load, double v0)    // "124 gr FMJ · 354 m/s"
bool Ballistics.IsSubsonic(double v0)                   // below 330 m/s
// BallisticLoad: Code, Caliber, Name, BulletGr, DiameterMm, Bc, Drag (G1/G7), RefVelocity, RefBarrelMm, VelPerMm, Construction,
//   Penetration, Pellets, PelletGr, PelletDiameterMm, PelletBc, PelletDrag, Tracer, PowderGr, Source; IsShot, ProjectileMassKg,
//   ProjectileDiameterM, ProjectileBc, Energy(v)
// ModernArsenal.Firearms.Ballistics.Zeroing.For(FirearmProps, string optic) / SightOf(ItemStack, IWorldAccessor) -> SightInfo
//   (Kind, DefaultZero, Zeros[], HeightM, Adjustable)
// ModernArsenal.Firearms.Ballistics.ShotBallistics.ForLoad(FirearmProps, BallisticLoad, bool suppressed) -> V0, Pellets,
//   MuzzleEnergy, DamageScale, Damage(FirearmStats, impactJ)
```
loads.json: unknown top-level, per-load and per-caliber keys are ignored; rows without mass / diameter / BC / velocity are skipped with a
warning; `construction` values outside the table use multiplier 1 and no special ricochet rule. My branch carries a byte-identical copy
of the ammo workstream's generated file (33 loads), so the merge is clean.

## Files
New: `Firearms/Ballistics/{DragTables, BallisticLoad, BallisticSim, Terminal, Flight, VsFlightWorld, Zeroing, ShotBallistics}.cs`,
`Firearms/Server/{ServerBallistics, FirearmServer.Ballistics}.cs`, `Firearms/Client/{ClientBallistics, FirearmClient.Ballistics}.cs`,
`Shared/Ballistics.cs`, `Debug/Client/AutoShotBallistics.cs`, `config/ballistics/loads.json` (copy of the ammo file), 8 sounds,
`tools/ballistics/{gen-sounds, make-shots}.js`, `docs/lang-keys-ballistics.json`, tests `BallisticsTests.cs`.

Shared files touched (all small, localized):
- `tools/datagen/gen.js`: gun table only: the `BARREL_MM` map and `barrelMm` in the firearm block (regenerated gun JSON: +1 line each).
- `FirearmProps.cs`: `BarrelMm` field + parse.
- `FirearmServer.cs`: `partial`; ServerBallistics create / dispose; `ShotBallistics` computed before ParseDirs (pellets from the load);
  the realistic branch next to the rocket / hitscan branches; sound range helper; BroadcastFx only for hitscan; noise radius helper;
  `GunAction.Zero` case. Logic in the new partial `FirearmServer.Ballistics.cs`.
- `FirearmClient.cs`: ~25 lines in the ctor, FireOne (aim + pellets + origin + the realistic branch), OnShotFx (remote flight), OnHudTick
  (zero text), Dispose. Logic in the new partial `FirearmClient.Ballistics.cs`.
- `ShotResolver.cs`: the damage loop and glass breaking moved into `ApplyDamage` / `BreakGlass` (same code, reused); `Accum` and
  `HeadshotFactor` internal. Hitscan behaviour unchanged.
- `ShotTracer.cs`: NOT touched.
- `ArsenalConfig.cs`: `BallisticsMode`, `BallisticWind`, `RealisticBallistics` (JsonIgnore), normalised in Sanitize.
- `FirearmPackets.cs`: ShotFxPacket fields 10-18, `GunAction.Zero = 7`, new `ShotResultPacket` (registered last in FirearmsModule).
- `LineFxRenderer.cs` (AddSegment), `HudAmmo.cs` (small zero text), `MAItemFirearm.cs` (tooltip lines), `NoiseAggro.cs` (RadiusOf),
  `AdminCommands.cs` (status line, config validation, summary), `AutoShot.cs` (1 dispatch line),
  `tools/soundsrc/loudness.js` (3 classes), `tools/shapepreview/autoshot/prep-settings.js` (`MA_VIEWDIST` env override, default 128),
  `tools/datagen/gen-guide.js` (controls: zero keys; server page: BallisticsMode / BallisticWind), README, docs/FAQ.md, docs/SOUNDS.md,
  lang en.json (generated) + docs/lang-keys-guide.json (generated).
- Merge with v05-ammo: they also touched FirearmServer.cs (OnShot args, TickReload, SwapOut: different hunks), AutoShot.cs (2 commands, next
  to my one line), AmmoTypes.Order (their new types; my GetLoad already looks the raw type up first). I did not touch MAItemAmmo.cs.

## Verification run
Build 0 warnings 0 errors; 173 unit tests pass; validate-json OK, validate-refs 0 errors, validate-completeness 0 errors, check-guide-links
0 broken, loudness --check OK, merge-lang --check current; boot test `errors=0` (summary line: "ballistics realistic (wind on)").
lang-coverage: the 6 new keys and the 2 changed handbook texts are missing in the 8 other languages (left to the lead).

## Known limits
- The shooter predicts with its own copy of the wind; the server's may differ slightly (the observers get the server's value in the
  packet). Differences at range are corrected by the result packet (redrawn impact), not avoided.
- Remote observers start the flight when the packet arrives (their visual is late by the latency; the packet has no time offset).
- Bullets end at unloaded chunks (singleplayer ~380 m; servers per their chunk radius), at 1500 m path, 8 s, or below 45 m/s / 3 J.
- Gore bullet-hole decals are not created for impacts far from the camera (gore's own limit): at 300 m only debris shows.
- No tracer loads in the current loads.json (all `tracer: false`); the glow code is in (orange streak + light particle along the real
  arc). Suggest the ammo workstream flags the M20 API-T / BZT style loads.
- Ricochets come off blocks only (not off bodies); max 2 ricochets and 12 block penetrations per bullet; a bullet can clip through the
  corner of a stone block when its path inside is only millimetres (realistic, but it looks lucky).
- Corpse gore (dead bodies on the path) uses straight origin-end lines; at long range the real path is curved.
- Not tested with two real clients (single-player harness): the correction and observer paths are covered by code review and the
  determinism tests only. Sounds were generated and levelled but not listened to (the harness is muted).
- Hitscan mode keeps the old `penetration: 2` Barrett rule and linear falloff; the realistic mode ignores both.

## Taste decisions the user may want to revisit
- Damage exponent k = 0.6, cap 1.25; shotgun loads share a full shell's damage by energy; construction multipliers (hp 1.25, match 1.1,
  inc 1.1, ap 0.85, apinc 0.95, slug 0.7).
- The resistance table (planks 450 J/m: 9 mm through a plank block 0 % from the M9, ~15 % from the MP5).
- Shotgun spread stays the gameplay cone (ADS 4.5 deg: ~1.5 m wide at 10 m); real 00 buck patterns are ~0.3 m at 10 m.
- Shotgun iron sights zeroed at 25 m (the brief named pistols only); the Barrett scope goes to 1000 m, others to 600 m.
- The suppressor keeps its existing damageMult 0.92 on top of the +1.5 % velocity.
- Wind 0..6 m/s from the VS wind (x6), so gusty weather drifts a 360 m Barrett shot by ~0.2 m.
- Non-tracer bullets still draw the faint streak (as before), now along the real arc; crack within 4 m, whiz within 2.5 m.
- Hotkeys PageUp / PageDown for the zero (rebindable).
