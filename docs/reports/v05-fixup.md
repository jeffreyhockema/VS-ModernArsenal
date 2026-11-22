# 0.5 fixup: bodies behind walls, tracer loads, realistic shotgun patterns

> **Screenshots:** the images this report refers to were removed from the repository in the 0.500 cleanup (they remain in the git history).

Branch `v05-fixup` (from v05-integration).

## 1. Entities hit through walls

Audit of every caller of `ShotTracer.TraceEntity`:

| Caller | maxDist passed | Verdict |
|---|---|---|
| `ShotResolver.Resolve` (hitscan, incl. pellets and the body-penetration loop) | block trace distance of that pellet | correct; body penetration reuses the same limit, so a body is never counted behind the first block |
| `VsFlightWorld.Trace` (realistic server flight, client prediction, remote flights) | block distance of the chord, else the chord length | correct, but carried an ad-hoc post-filter (the workaround) |
| `FirearmClient` hitscan prediction | `min(block distance, 160)` | correct |
| `FirearmClient.Lasers` (`LaserEnd`) | block distance | correct |
| `ShotGoreContext` (corpse hits) | distance to the already resolved end point | correct |
| `/arsenal hittest` (`HitTestCommand`) | does not call `TraceEntity` (own element test on one entity) | n/a |

Root cause: the precise path already honours `maxDist`, but the box path (`PreciseHits` off, and the no-shape fallback) used
`Entity.IntersectsRay`, which tests the infinite line, so a box hit ignored the ray length.

The rule now lives in ONE place, `ShotTracer`:
- `ShotTracer.Reaches(hitDist, maxDist)`: an entity hit counts only when it is not behind the first blocking block.
- `ShotTracer.EntityReach(blockTrace, openLen)`: the `maxDist` for a ray or segment (first block hit, else the open length).
- `TraceEntity` enforces it for both the box path and the precise path (precise result checked again as belt and braces).
- The workaround in `VsFlightWorld` is removed. Penetration in realistic mode is unchanged: the block is passed first with energy
  loss, then the next chord traces from the exit with its own `maxDist`.

Tests (`tests/ModernArsenal.Tests/FixupTests.cs`): a flight world with a plank wall and a body behind it that uses the same rule:
9 mm never hits the body behind the wall (0 of 20 flights), a 5.56 round passes the wall and hits it, no wall always hits; the
hitscan rule (`Reaches` / `EntityReach`) for body in front of a wall, behind it, and open air.

## 2. Tracer loads

`tools/datagen/ballistics-data.js` (source of loads.json):
- `tracer: true` plus a new per-load `tracerColor` (`red`, `green`, `fire`) on:
  - 5.56 incendiary stand-in (M856 tracer): red
  - 7.62x51 incendiary stand-in (M62 tracer): red
  - 7.62x39 incendiary, renamed "122 gr API-T (BZT)": green (Russian tracers are green)
  - .50 BMG incendiary, switched from M8 API to **M20 APIT**: 619 gr, about 2,930 fps (Lake City M20 retail data; Nammo API-T 40 g,
    903 m/s). BC derived from the M33 G7 0.350 by sectional density (619/661 -> 0.328). Source text updated, powder data unchanged. Red.
  - 12 ga dragon's breath: `fire` (orange). Cheap: it reuses the tracer streak and glow, so each of its 12 pellets draws an orange
    streak and glow. A visual flag only, since dragon's breath is not a tracer in reality.
- C#: `BallisticLoad.TracerColor`, `ShotBallistics.TracerColor`; `ClientBallistics` picks line and glow colour per load
  (`TracerLineColor`); the glow quad grows with the distance to the viewer (about 12 mrad) so a far tracer is still a visible dot.
  The default glow changed from orange to red (US tracers). Ordinary rounds keep the faint streak.
- Contract addition: `"tracerColor": "red|green|fire"` (empty = red).
- The 7.62x39 BZT figures are the Arsenal Bulgaria API figures (no separate BZT datasheet was found); the source text says so.

## 3. Realistic shotgun patterns

Pattern (pellets around the shell's own centre line) and pointing error (the hip / ADS cone) are now separate:
- Client: the aim cone picks the shell's centre line ONCE, then each pellet scatters around it by the gun's pattern
  (`ShotPattern.Sample`, centre-weighted: radius = R * u^0.65). Server: the "pellets must spread" anti-cheat check uses the pattern
  angle instead of the ADS cone.
- Pattern size is stated the way shooters do: inches of pattern diameter per yard of range. `patternInPerYd` on the gun
  (`PATTERN_IN_PER_YD` in gen.js): **SPAS-12 cylinder bore 1.0**, **Remington 870 modified choke 0.75**. Ammo `patternMult`
  (ammo-types.js): **#4 buck 1.15** (replaces its old `spreadMult 1.15`, which had widened the aim cone), 00 buck 1.0, slug: one
  pellet, no pattern.
- Resulting pattern diameter (circle holding every pellet): SPAS-12 / 00 buck 0.28 m at 10 m and 0.69 m at 25 m; R870 0.21 m and
  0.52 m; #4 buck 15 % wider. The unit tests pin these (`PatternDiameterAtRange`). Total damage per shell is unchanged.
- Sources: the 1 inch per yard rule of thumb (Shooting Illustrated, "The Beginner's Guide to Shotgun Chokes": rule of thumb, cylinder
  00 buck usually a little tighter, about 8 in at 10 yd and 15 in at 20 yd); American Rifleman, "Choke, Shot Strings and Leads"
  (improved cylinder and modified, 25 in at 25 yd for birdshot). These are rules of thumb, not lab data. The 1.0 for cylinder follows
  the brief; the R870 value 0.75 is an estimate.
- Pointing error: still the gameplay hip / ADS cone, but with the pattern no longer carried by it I lowered the shotgun values (R870
  hip 6.0 to 3.0, ADS 4.5 to 1.0; SPAS-12 hip 6.5 to 3.0, ADS 5.0 to 1.2). **Taste decision to revisit.**
- The handbook ammo page now describes the pattern.

## Verification
- Build: 0 warnings, 0 errors. Unit tests: 216 passed (new `FixupTests.cs`). validate-json, validate-refs, validate-completeness,
  check-guide-links and test-ballistics OK; boot test `errors=0`. lang-coverage not run (other languages are being translated).
- AutoShot (lock taken and released; `tools/ballistics/make-shots.js` gained `f_*` shots). Screenshots in `docs/screens/v05-fixup-*.jpg`:
  - `pen_9mm_planks`: 9 mm into the plank wall, no hit on the dummy behind.
  - `pen_m4_planks`: the 5.56 penetrates and hits the dummy for 5.3 (reduced from 6.5; the hit number is visible).
  - `hitscan_planks`: BallisticsMode hitscan, rifle at the plank wall with the dummy behind: the wall is hit only, no damage number.
  - `r870_10_wall`, `r870_25_wall`, `spas_25_wall`, `r870_buck4_25_wall`: 00 and #4 buck patterns on the chalk wall (aimed above the marker block).
  - `tracer_556_red`, `tracer_762x39_green`: the red / green glow dot some tens of metres out (small in a still frame).

## Known limits
- The dragon's breath visual is only the orange streak and glow, no flames.
- The tracer glow is one quad, so in a still screenshot at range it is a small dot (the line streak is thin). Seen in the shots as a
  red dot (5.56) and a green-cyan dot (7.62x39).
- The pattern width in the screenshots is judged against a marker block; the angular maths is covered by the unit test.
- Hand-loaded rounds use the `patternMult` of their ammo type.
