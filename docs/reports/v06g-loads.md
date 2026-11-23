# v0.6 gun pack, LOADS area (branch `v06g-loads`)

Phase 1 deliverable: every new file is data, tests, proposals and diffs. **No forbidden file was edited.** Everything below the line "Splice for phase 2" was
applied to a scratch copy of this branch (a detached worktree outside the repo) to prove it works: `node tools/datagen/gen.js` ran clean with all its
invariants, `node tools/datagen/test-ballistics.js` and `test-ballistics-v06g.js` pass, and the whole xUnit suite passes (288 tests: the 280 existing plus 8 new).

New files (all committed):

| file | what |
|---|---|
| `tools/datagen/ballistics-data-v06g.js` | the new case data, barrel data and 12 loads, in the shape `ballistics-data.js` uses internally; `node` prints a summary |
| `tools/datagen/test-ballistics-v06g.js` | `node tools/datagen/test-ballistics-v06g.js`: 270 checks, passes |
| `tools/datagen/v06g-ammo-proposal.json` | fresh and reload recipes, names, descriptions, texture and trader suggestions, new ammo types |
| `tools/datagen/v06g-guns-proposal.json` | the 8 GUNS rows, real specs with sources, category defaults for `hunting`, descriptions |
| `tools/datagen/v06g-splice-js.patch`, `v06g-splice-cs.patch` | the exact splices (verified: `git apply --ignore-whitespace`), also printed below |

## 1. Loads

12 new loads: 11 in 4 calibers plus 12 gauge birdshot. `verified` follows the 0.5 rule: **web** = weight, velocity and BC of the headline load were read from a
fetched manufacturer / reference page (or the BC is a documented fit to the published velocity table); **est** = numbers from search snippets or class data.
Powder charges are NOT part of that flag (see below).

| code | load | gr | v0 at the reference barrel | energy | BC | powder (mid-range) | ref barrel | verified |
|---|---|---|---|---|---|---|---|---|
| ammo-22lr | 40 gr plated RN (Mini-Mag) | 40 | 1235 fps / 376.4 m/s | 184 J (135 ft-lbf) | 0.13 G1 | 1.2 gr factory flake / ball powder | 610 mm | web |
| ammo-22lr-hp | 36 gr plated HP (Mini-Mag HP) | 36 | 1260 fps / 384 m/s | 172 J (127 ft-lbf) | 0.125 G1 | 1.3 gr factory flake / ball powder | 610 mm | web |
| ammo-22lr-sub | 40 gr lead HP subsonic | 40 | 1050 fps / 320 m/s | 133 J (98 ft-lbf) | 0.12 G1 | 0.9 gr factory flake / ball powder | 610 mm | web |
| ammo-3030 | 150 gr RN InterLock (soft point) | 150 | 2390 fps / 728.5 m/s | 2579 J (1902 ft-lbf) | 0.19 G1 | 31 gr Hodgdon Varget | 610 mm | web |
| ammo-3030-tip | 160 gr FTX LEVERevolution | 160 | 2400 fps / 731.5 m/s | 2774 J (2046 ft-lbf) | 0.337 G1 | 30 gr Hodgdon Varget | 610 mm | web |
| ammo-3006 | 150 gr M2 ball | 150 | 2740 fps / 835.2 m/s | 3390 J (2500 ft-lbf) | 0.42 G1 | 45 gr Hodgdon H4895 | 610 mm | web |
| ammo-3006-ap | 165.7 gr M2 AP | 165.7 | 2715 fps / 827.5 m/s | 3676 J (2711 ft-lbf) | 0.4 G1 | 47 gr factory ball powder | 610 mm | est |
| ammo-3006-hp | 180 gr Power-Shok soft point | 180 | 2700 fps / 823 m/s | 3950 J (2913 ft-lbf) | 0.385 G1 | 55 gr IMR / Hodgdon 4350 | 610 mm | web |
| ammo-357 | 158 gr JSP | 158 | 1240 fps / 378 m/s | 731 J (539 ft-lbf) | 0.2 G1 | 15.8 gr Hodgdon H110 / Winchester 296 | 102 mm | web |
| ammo-357-hp | 125 gr JHP | 125 | 1440 fps / 438.9 m/s | 780 J (575 ft-lbf) | 0.13 G1 | 20.5 gr Hodgdon H110 / Winchester 296 | 102 mm | est |
| ammo-357-38spl | 158 gr LRN .38 Special | 158 | 770 fps / 234.7 m/s | 282 J (208 ft-lbf) | 0.196 G1 | 3.8 gr Alliant Unique | 102 mm | web |
| ammo-12ga-bird | #7.5 birdshot, 1 1/8 oz (394 pellets) | 492.2 | 1200 fps / 365.8 m/s | 2134 J (1574 ft-lbf) | pellet 0.011 G1 (real pellet) | 19 gr Alliant Unique | 762 mm | web |

Every load carries its full `source` string in the data file. Pages actually fetched: CCI product pages 30, 31, 32, 56 and 962 (cci-ammunition.com), Federal LE
pages id 77 (AE357A) and id 80 (AE38B), the Federal Power-Shok 3006B page, Federal High Over All table, Hornady pages 80801 (150 gr RN) and 82730 (160 gr FTX), the
Winchester M1 Garand page, and Wikipedia / vendor pages for the guns. **Not obtainable**: the Hodgdon / Speer / Nosler / Sierra manuals (PDFs with compressed
text the fetch tool could not read; Hodgdon's data centre forbids scraping), so powder charges are the mid-range of ranges quoted in search snippets of those manuals, or
typical values recalled from them. Each load says which in `powderBasis`. They are not load recommendations.

**How the BCs tie to the published data.** Every load that has a published velocity table (9 of them) reproduces it within 0.3 % with the repo's solver
(`ballistics-solver.js`, G1): the test pins every table point at the 3 % tolerance of `test-ballistics.js`. The two .30-30 BCs are fits (Hornady lists none; for the 160 gr FTX Hornady's
own 0.207 under-predicts its table, so the fit 0.337 is a "what the simulator needs" number, like the M855 0.344 in 0.5).

### Case data (shape of CALIBERS)

| caliber | maxReloads | case | primer item | split by tier | reload batch |
|---|---|---|---|---|---|
| 22lr | 0 | rimfire (not reloadable, no casing item) | none | - | - |
| 3030 | 6 | brass | primer-largerifle | 4 / 10 / 25 % | 20 |
| 3006 | 6 | brass | primer-largerifle | 4 / 10 / 25 % | 20 |
| 357 | 10 | brass | primer (small pistol) | 3 / 8 / 20 % | 30 |
| 38spl (case family, load `ammo-357-38spl`) | 12 | brass | primer (small pistol) | 2 / 6 / 18 % | 30 |

- **.22 LR (rimfire).** A steel-cased 7.62x39 load is marked `steelCase: true` on the LOAD, which keeps it out of `reloadableLoads`, out of the reload recipes and gives it
  no `casing` attribute (the caliber has brass loads too, so the caliber stays reloadable). The .22 LR has no case of any kind, so the equivalent is: no entry in ammo-types
  `CASING` (nothing is recovered, `CasingRecovery.CasingFor` returns null), `rimfire: true` on the caliber and every load, `caseReloadable: false`, `reloadableLoads: []`.
  I used a new flag instead of reusing `steelCase` so the handbook can say "rimfire" and not "steel-cased". Nothing in C# reads either flag.
- **.38 Special: its own case item, no own caliber.** The cartridge is shorter (1.155 in against 1.290 in), a fired .38 case can never be reloaded into a magnum, and
  magnum cases are not left behind by .38 fire. A shared `casing-357` would let a player fire cheap .38s and harvest magnum brass. So the spent case is its own family:
  items `casing-38spl`, `casing-38spl-worn`, `casing-38spl-tired` (variant group `caliber`, states `38spl`, `38spl-worn`, `38spl-tired`; attribute
  `casing: { caliber: '38spl', tier, ammo: 'modernarsenal:ammo-357-38spl' }`), referenced by `attributes.ammo.casing = 'modernarsenal:casing-38spl'` of `ammo-357-38spl`.
  No C# change is needed: `CasingRecovery` reads the casing from the ammo item and `CaseWear.CaseCode` only appends the tier suffix. The data side
  (`caseKey: '38spl'` on the load, `CASES` table) is in the splice. Reloading a magnum case with a .38 load is not offered (simplicity). The caliber stays `357`, the standard load `ammo-357`.
- Other cases: `casing-3030`, `casing-3006`, `casing-357` each in three wear tiers like `casing-9mm`.

## 2. Birdshot: representative pellets

**Real shell** (Federal Top Gun / High Over All, 2 3/4 in, 1 1/8 oz = 492.2 gr #7.5 at 1200 fps): about 394 pellets of 2.41 mm (0.095 in), 1.25 gr each, 3.97 ft-lbf each (1573 ft-lbf = 2134 J in total).

**Code reading (read-only).** `FirePacket.Dirs` is a float array of `pellets` triplets; both `FirearmServer.ParseDirs` and `WireFloats` cap it at `ballistic.Pellets` (the load's pellet count), so
there is no fixed bound to raise: 24 is simply below #4 buck's 27. `ServerBallistics.Fire` makes one `FlightPellet` per direction; damage is applied per pellet in `OnEntity`:
`dmg = Sb.Damage(stats, impactEnergy) * headshot` with `Damage = (stats.Damage / ammoMult) * DamageScale * (E_impact / E_muzzle)^0.6` and, for a shot load, `DamageScale = gun.Pellets * E_pellet / (E_pellet_std * pellets_std)`
(`Shared.Ballistics.MuzzleDamageScale`): every pellet gets its energy share of a standard shell, the pellets of one shell sum into one `ReceiveDamage`. Damage does not depend on
penetration or on the target's size, only on the energy at impact.

**Model.** The flight code simulates `pellets = 24` representative pellets; each stands for `k = 394 / 24 = 16.4` real ones.
- Mass k x real (20.5 gr) and diameter sqrt(k) x real (9.78 mm): the sectional density, hence BC (0.0107, form factor 1.85 like the buckshot), drag and speed, are exactly the real pellet's.
  The penetration cost of `Terminal.Cost` scales with area (diameter^2 = k x), the energy with k, so the penetration depth per pellet is also the real one's.
- `BallisticLoad` gains `RepK`, `RealPellets`, `RealPelletDiameterMm` (loads.json `repK`, `realPellets`, `realPelletDiameterMm`); the existing `MuzzleDamageScale` already gives each representative pellet 16.4 x the energy share of a real pellet,
  so a full birdshot pattern is 24 x 0.97 = 23.3 damage at the muzzle from a 3.5 damage / 8 pellet shotgun (a 00 shell is 28).
- **Wound factor (new).** Pure energy share would let a full pattern do 14.6 of a deer's 21 HP (70 %) at 20 m through its sheer pellet count, and exactly as much per pellet to a hare as to a deer, but a real #7.5 pellet does not reach the vitals of a deer. So the
  server multiplies the pellet's damage by `WoundFactor = min(1, E_impact / (Terminal.Cost(flesh, body thickness) * ShotFleshScale))`, the energy needed to cross the body (`hit.Thickness`, already computed for
  over-penetration: `Terminal.BodyDepth`, 0.12 m minimum) with `ShotFleshScale = 0.06`. A pellet at 20 m has 2.45 J and the table gives it a 9 cm wound path: a hare (0.12 m body) gets a factor of 0.77,
  a deer (assumed 0.30 m: 0.6 x a 0.5 m selection box) 0.31. It applies only to loads with `IsRepresentative`; buckshot and slugs are untouched.

**Numbers** (`test-ballistics-v06g.js` replays the C# formulas 1:1, deterministic Monte Carlo of the pattern: modified/full 0.65 in/yd, ADS 0.8 degrees, pellets at radius R u^0.65 like `ShotPattern.Sample`; hare = 0.45 x 0.25 m body with 3 HP, deer = 0.9 x 0.7 m with 21 HP):

| range | pellet speed | energy per real pellet | hare, shell centred | hare, with ADS pointing error | deer (all 24 pellets, centred) |
|---|---|---|---|---|---|
| 10 m | 287 m/s | 3.3 J | 100 % dead | - | 35 % of its health |
| 20 m | 246 m/s | 2.45 J | **100 % dead** (20 of 24 pellets hit on average) | 65 % (9.7 hits) | **21 %** (minor) |
| 30 m | 216 m/s | 1.9 J | 95 % | 16 % | - |
| 40 m | 190 m/s | 1.5 J | 1 % | - | - |

So #7.5 at 20 m is a certain hare kill when the pattern is on it, deer-sized game takes about a fifth of its health at 20 m (and at most 68 % in the worst case, a point-blank shot at 1 m with every pellet in; never a kill from one shell), and the effective range ends at about 30 m.
Shell damage at the muzzle (no wound factor): 23.3 against the 28 of a full 00 shell; real total energy 2134 J against 2570 J.

**Alternatives considered.** (a) Plain energy share (no wound factor): the full pattern does 70 % of a deer at 20 m and the per-pellet damage cannot tell a hare from a deer, so the wound factor is the part that makes "birdshot is for small game" true.
(b) A separate `damage tier` field on the load: needs plumbing in three files for what `hit.Thickness` already gives. (c) Simulating 394 pellets: far over the packet and server budget (`MaxActive` 2048 flights).

## 3. Guns (proposal; phase 2 writes the GUNS rows)

Columns are the GUNS fields of gen.js (rpm, modes, action, mag, reload with type, hip, ads, recoil pitch/yaw, falloffStart/range, zoom, durability, headshot, reliability), then barrel mm / pattern in per yd, tier.

| id | gun | cat | cal | dmg | pel | rpm | modes | action | mag | reload | hip | ads | recoil | fall/range | zoom | dur | hs | rel | barrel / pat | tier |
|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|
| marlin39a | Marlin 39A (1938) | hunting | 22lr | 3.6 | 1 | 130 | semi | lever (cycle 0.45) | 19 | 0.4 single | 3.2 | 0.5 | 0.5/0.2 | 25/60 | 1.3 | 3000 | 2 | 1 | 610 | iron |
| win21 | Winchester Model 21 (1931) | shotgun | 12ga | 3.5 | 8 | 180 | semi | break | 2 | 0.6 break | 3 | 0.8 | 3.6/0.9 | 8/25 | 1.15 | 2000 | 1.3 | 1 | 711 / 0.65 | iron |
| sw27 | S&W .357 Magnum (1935) | pistol | 357 | 7.8 | 1 | 160 | semi | revolver | 6 | 0.5 revolver | 2.8 | 0.55 | 3.2/0.8 | 28/65 | 1.25 | 1500 | 1.7 | 1 | 127 | steel |
| model70 | Winchester Model 70 (1936) | hunting | 3006 | 17 | 1 | 45 | semi | bolt (cycle 1.1) | 5 | 0.75 single | 5 | 0.2 | 4.2/0.7 | 90/190 | 1.35 | 1800 | 2.4 | 1 | 610 | steel |
| marlin336 | Marlin 336 (1948) | hunting | 3030 | 9 | 1 | 90 | semi | lever (cycle 0.6) | 6 | 0.6 single | 4 | 0.45 | 2.6/0.7 | 50/110 | 1.35 | 2200 | 1.8 | 1 | 508 | steel |
| thompson | Thompson M1928A1 (1928) | smg | 45acp | 6 | 1 | 650 | auto,semi | auto | 20 | 2.6 mag | 3.4 | 0.95 | 1.3/0.5 | 25/55 | 1.35 | 1800 | 1.5 | 0.95 | 267 | steel |
| garand | M1 Garand (1936) | battle | 3006 | 10.5 | 1 | 300 | semi | semi | 8 | 1.7 enbloc | 3.8 | 0.35 | 2.3/0.7 | 60/135 | 1.5 | 2400 | 1.6 | 1 | 610 | steel |
| bar | Browning Automatic Rifle (1918) | lmg | 3006 | 10 | 1 | 550 | auto,semi | auto | 20 | 3 mag | 5.5 | 0.7 | 2.6/0.9 | 55/125 | 1.4 | 2600 | 1.4 | 0.95 | 610 | steel |

New `action` strings: `lever`, `break`, `revolver`; new `rtype` strings: `break`, `revolver`, `enbloc` (`single` is reused for the tube and the internal magazines). Per-gun noise: marlin39a 24 (soundRange 56), sw27 40 (64), marlin336 44, model70 52, garand 46, bar 64; other defaults.
Attachment slots: marlin39a [optic, muzzle], win21 [optic, underbarrel], sw27 [underbarrel], model70 [optic, muzzle], marlin336 [optic], thompson [optic, magazine, underbarrel], garand [optic], bar [].

### `hunting` category defaults

```js
// gen.js CAT
hunting:  { slots: ['optic'], adsMove: 0.65, adsTime: 0.27, noise: 40, held: 1.0, fire: 'suppressed-rifle', reload: 'reload-rifle', anim: 'holdbothhandslarge' },
// FirearmProps.cs ApplyCategoryDefaults
case "hunting": p.AdsMoveSpeedMult = 0.65f; p.AdsTime = 0.27f; p.NoiseRadius = 40f; p.SoundRange = 96f; break;
// gen.js ATT: scope, reddot and suppressor: compatible gains 'hunting'
```
Reasons: rifle-class movement (0.65), a bolt or lever rifle comes up a little slower than an assault rifle (0.27 s, between rifle 0.25 and sniper 0.4), loud like a rifle (40 / 96); held speed 1.0. The generic hunting slot list is
`['optic']` (tube and internal magazines have no magazine slot, no rails for an underbarrel); the Marlin 39A and Model 70 override it with `muzzle` (suppressed .22 and hunting rifles are real; the .22 subsonic round is made for it). The C# `ApplyCategoryDefaults` has no `battle` case today (the JSON carries every value), so the `hunting` case is optional.

### Descriptions, real specs, balance

**Marlin 39A (1938, `marlin39a`)**

Marlin Model 39A (1938): the lever-action .22 rifle that every farm kid learned on. A 24 inch barrel, 19 rounds of .22 Long Rifle in a tube under the barrel, loaded through the muzzle end of the magazine. It drops hares and birds cleanly out to about 60 meters and is quiet next to a centerfire, but it is a pest gun: a deer takes six hits. Pairs with subsonic rounds and a suppressor. Iron tier.

*Real specs:* barrel: 24 in (610 mm); capacity: 19 .22 LR in a full-length tube under the barrel, loaded through the front; weight: 6.5 lb (2.9 kg); action: lever; year: Model 1891 was the first lever .22 LR; the Model 39 appeared in 1921/22, the 39A in 1938/39 (sources disagree). *Sources:* https://en.wikipedia.org/wiki/Marlin_39A, https://www.guns.com/news/reviews/marlins-39a-a-true-american-rimfire-classic, https://gunvalues.gundigest.com/marlin-firearms-co/7955/model-39a. *Balance:* 3.6 damage: one clean body shot on a hare (3 HP) or a chicken (2.5 HP) out to about 50 m (3.1 at 50 yd, 2.8 at 100 yd), 6 shots for a deer (21 HP), 4 for a wolf. Headshot 2.0. The standard load is the 1235 fps high-velocity RN; the subsonic HP does about 80 % of the damage at the muzzle (energy 133 J against 184 J, hollow-point bonus included) and is silent when suppressed. rpm 130 = the 0.45 s lever stroke. Iron tier, the cheapest gun of the pack.

**Winchester Model 21 (1931, `win21`)**

Winchester Model 21 (1931): the best American side-by-side, built by Winchester to rival Parker and Fox. Two 28 inch barrels choked modified and full, double triggers and ejectors, about 30,000 made until 1959. It fires one barrel, then the other, and then you break it open and thumb in two more shells. With birdshot it is the classic hare and bird gun; with buckshot it clears a room twice. Iron tier.

*Real specs:* barrel: 26 to 32 in, 28 in (711 mm) used (a Chuck Hawks sample of custom-shop orders: 26 in 44 %, 28 in 35 %, 30 in 16 %); capacity: 2 (side-by-side); weight: about 7.5 to 8 lb (not verified); action: break-open, boxlock, double triggers or single selective, top lever, selective ejectors; year: made 1931 to 1959 (about 30,000), custom shop to 1991. *Sources:* https://en.wikipedia.org/wiki/Winchester_Model_21, https://chuckhawks.com/win21.htm, https://gunvalues.gundigest.com/winchester-repeating-arms/16098/model-21-1931-to-1959/. *Balance:* Same damage and pellet numbers as the R870 (shared shell formula, so a 00 shell is 8 x 3.5 at the muzzle). Two shells then a break-open reload (open, 2 x 0.6 s, close) against the pump's 6 shells: a fast but short burst, tighter ADS cone (0.8 against 1.0) because a side-by-side points like a shotgun. Full-choke barrel makes birdshot a bit denser at 25 m. Iron tier. *Choke:* right barrel modified (0.75 in/yd, as the R870), left barrel full (about 0.55): the two-barrel average 0.65 is used; a later per-barrel pattern could fire modified first, full second. Standard-grade guns were choked modified / full with ejectors.

**S&W .357 Magnum (1935, `sw27`)**

Smith & Wesson .357 Magnum (1935): the first magnum handgun, made when Elmer Keith and Phil Sharpe pushed S&W to lengthen the .38 Special case. A six-shot double-action revolver on the big N-frame with a swing-out cylinder; every gun was sold with a registration certificate, later the Model 27. It hits harder than any service automatic of its day and also fires the milder .38 Special. Steel tier.

*Real specs:* barrel: 3.5, 5, 6, 6.5 and 8-3/8 in were offered; 5 in (127 mm) used; capacity: 6, swing-out cylinder, double action; weight: 37.6 oz (1.07 kg) per the infobox of the Model 27 article, heavier with the long barrels; action: double-action revolver, N-frame; year: 1935 "Registered Magnum" (renamed .357 Magnum 1939, Model 27 in 1957). *Sources:* https://en.wikipedia.org/wiki/Smith_%26_Wesson_Model_27, https://gundigest.com/article/Smith-Wessons-Classic-Model-27-Part-II/. *Balance:* 7.8: 158 gr at 1240 fps carries 731 J from the 5 in barrel, 1.5 times the M1911 and 0.4 times the Desert Eagle, so (731 / 477)^0.6 x 6 = 7.8 against 14 for the Deagle (1770 J). Two body shots for a wolf (14 HP) or hyena (12), three for a deer (21). Slow DA trigger (160 rpm), six rounds, a long reload. Steel tier. The 38spl load is the cheap and soft option (about half the damage). *Reload:* revolver: open (0.8 s), eject (0.5 s), then 0.5 s per round, close (0.4 s); `reload` is the per-round time like the shotgun's. Cases fall with the ejector rod (revolver-eject), so recovery happens at the reload, not at the shot (phase 2 may ignore this and recover per shot).

**Winchester Model 70 (1936, `model70`)**

Winchester Model 70 (1936): "the rifleman's rifle". A Mauser-style bolt action in .30-06 with a controlled-round-feed claw extractor, a five-round magazine loaded from the top, and a 24 inch barrel. Out of the box it takes a scope, and with a soft-point round it drops deer-sized game with one hit out to 150 meters. Accurate, reliable and slow. Steel tier.

*Real specs:* barrel: 24 in (610 mm), the .30-06 pre-64 standard; capacity: 5 rounds in the internal box magazine for standard calibers, loaded from the top with the bolt open; weight: 6 to 8 lb depending on profile; action: bolt, Mauser-type controlled-round feed (pre-64: two forward locking lugs, claw extractor, wing safety); year: introduced 1936; "pre-64" guns were made to 1963. *Sources:* https://en.wikipedia.org/wiki/Winchester_Model_70, https://www.americanrifleman.org/content/the-model-70-story-the-early-years. *Balance:* 17.0 sits between the SCAR-H (9.5) and the M40A3 (28): a 24 in barrel, a bolt and 1.8 times the semi-auto damage of the same ball load. With the hunting soft point (180 gr, 3.95 kJ, soft-point construction x1.15) a body hit does 21.4 at the muzzle and 19.3 at 100 m: a deer or wolf dies to one hit up close and to a hit and a half beyond; a headshot (x2.4) always kills; two ball hits for a deer. No integral scope: the optic slot takes the existing scope and red dot (compat list gains `hunting`), irons zoom 1.35. Slow (45 rpm, 0.75 s per round loaded from the top). Steel tier.

**Marlin 336 (1948, `marlin336`)**

Marlin Model 336 (1948): the .30-30 lever gun that took more deer in America than any other rifle. A forged solid-top receiver with side ejection, a six-round tube magazine under a 20 inch barrel and a side loading gate. The round-nose soft point is safe in the tube and good for about 150 meters. Handy, rugged and quick to the shoulder. Steel tier.

*Real specs:* barrel: 20 to 24 in; 20 in (508 mm) used; capacity: 6 in the tube (6+1 with one in the chamber), side loading gate; weight: 7 to 8 lb (3.2 to 3.6 kg); action: lever, solid-top forged receiver with side ejection (so a scope can be mounted over the receiver); year: 1948, replacing the Model 36. *Sources:* https://en.wikipedia.org/wiki/Marlin_Model_336, https://www.hornady.com/ammunition/rifle/30-30-win-150-gr-rn-interlock-american-whitetail. *Balance:* 9.0: the 150 gr .30-30 (2.58 kJ from 24 in, 2.38 kJ from this 20 in barrel) scales from the AK-47 (2.0 kJ, 8.5) to 9.4 by energy; 9.0 is chosen to keep the lever under the Garand. Deer take 3 body hits. Lever cycle 0.6 s and a 6 round tube make it half the fire rate of an AK; side loading gate with one round per 0.6 s. Short range (50 / 110) because the round nose sheds speed (1276 fps at 300 yd). Steel tier.

**Thompson M1928A1 (1928, `thompson`)**

Thompson M1928A1 (1928): the "Tommy gun". A .45 ACP open-bolt submachine gun with a finned barrel, a Cutts compensator, a vertical foregrip and a cocking knob on top, fed from a 20 or 30 round stick magazine. Heavy at 4.9 kilograms and slow at about 650 rounds a minute, it soaks up recoil and stays on target in short bursts. Steel tier.

*Real specs:* barrel: 10.5 in (267 mm), finned, with a Cutts compensator; capacity: 20 or 30 round box (the 50 and 100 round drums were less reliable); the base 20 grows to 30 with the extended magazine; weight: 10.8 lb (4.9 kg) empty; action: blowback, open bolt, selective fire, cocking knob on top, vertical foregrip on the M1928; year: M1928 designation 1928 (US Navy 1928, Army 1938), the M1928A1 was the war model; 600 to 725 rpm cyclic. *Sources:* https://en.wikipedia.org/wiki/Thompson_submachine_gun. *Balance:* 6.0 against the UMP45's 5.8 (same cartridge, a 267 mm against 200 mm barrel: .45 ACP gains only 0.10 m/s per mm, +7 m/s). 650 rpm is a little faster than the UMP45 (600) and slower than the MP5 (800); the gun is twice as heavy (4.9 kg against 2.5) and the compensator tames the kick: recoil 1.3 / 0.5 against the UMP45 1.1 / 0.4. Base magazine 20 (extended: 30, matching the real 30-round stick), hip 3.4 / ADS 0.95 are slightly worse than the MP5 / UMP. Reliability 0.95 (open bolt, a tight machining). Steel tier.

**M1 Garand (1936, `garand`)**

M1 Garand (1936): "the greatest battle implement ever devised" said Patton. The first standard-issue semi-automatic infantry rifle, a gas-operated .30-06 fed from an eight-round en-bloc clip that is thumbed in from the top and pings out of the rifle after the last shot. Heavy, accurate and very hard hitting; it cannot be topped up, so count your rounds. Steel tier.

*Real specs:* barrel: 24 in (610 mm); capacity: 8 .30-06 in an en-bloc clip, internal box magazine; weight: 9.5 to 11.6 lb (4.3 to 5.3 kg); action: gas-operated, rotating bolt, semi-automatic, op-rod charging handle on the right; year: adopted 9 January 1936, service until 1957; 40 to 50 rpm in the manual, effective range 500 yd, 2,800 fps. *Sources:* https://en.wikipedia.org/wiki/M1_Garand. *Balance:* 10.5: M2 ball 3.39 kJ from the 24 in barrel is 6 % over the SCAR-H's 7.62x51 (from 406 mm) -> (3390 / 3200)^0.6 x 9.5 = 9.8, rounded up to 10.5 for the battle-rifle slot and the rarer ammo. 300 rpm semi means about the speed of the user's finger, the hard limit is the 8 round clip. Same accuracy as the SCAR-H (hip 3.8 / ADS 0.35), more kick. Steel tier. *Reload:* enbloc: loads only when empty (a full 8-round clip in one 1.7 s action; the bolt slams home), the clip is ejected with a ping after the last shot, and a partial clip cannot be topped up (the unload button drops it). Phase 2 decides how a partly loaded gun is reloaded.

**Browning Automatic Rifle (1918, `bar`)**

Browning Automatic Rifle M1918 (1918): the American "walking fire" rifle of the First World War, designed by John Browning and first issued in September 1918. A gas-operated .30-06 that fires semi or full auto at about 550 rounds a minute from a 20 round box magazine, with a charging handle on the left. At sixteen pounds it is a rifle-squad machine gun you can carry and fire from the shoulder. Steel tier.

*Real specs:* barrel: 24 in (610 mm); capacity: 20 round detachable box (the 40 round AA magazine was withdrawn in 1927); weight: 15.98 lb (7.25 kg); action: gas-operated, open bolt on the M1918, selector on the left (S, F = semi, A = auto); year: first issued to the AEF in September 1918; 500 to 650 rpm; muzzle velocity 860 m/s. *Sources:* https://en.wikipedia.org/wiki/M1918_Browning_Automatic_Rifle. *Balance:* 10.0 per shot: the same ball as the Garand, a hair less because the auto is the LMG slot (M249 6.0 vs the M4A1 6.5). 550 rpm gives 92 damage per second at the muzzle against the SCAR-H's 87 and the M249 at 70, but only 20 rounds per magazine and a 3.0 s reload, hip 5.5 / ADS 0.7. Held speed 0.88 (7.25 kg against the SAW 7.5 kg at 0.85). No attachments: the real gun had none. Steel tier.


## 4. Ammo proposal (fresh crafting, reloading, textures, traders)

Powder follows the 0.5 rule: total = round(yield x charge / 100) with 1 blasting powder = 100 gr (`realPowder()`), whole units over the pattern's powder cells; lead is the existing 1-ingot (3000 gr) scheme (an extra lead row adds a second ingot).
.22 LR is cheap and bulk: **75 rounds from 1 lead ingot, 1 case metal and 1 blasting powder** (75 x 40 gr = 3000 gr of lead exactly; 1.2 gr per round is 0.9 powder).
Reload rows follow `gen-handloading.js` (row 3 unique per caliber: `J__` fmj, `_J_` hp / tip, `JS_` ap, `___` the unjacketed .38, `FF_` bird). Every layout is checked unique against `gen.js` by the test.

| code | name | fresh recipe | yield | powder | reload recipe | texture | trader (survival goods, selling) |
|---|---|---|---|---|---|---|---|
| ammo-22lr | .22 LR Rounds | `LMP` L=LEAD M=CASING P=PW | 75 | 1 | none (rimfire) | plain  | 50 @ 3 gears, stock 100 |
| ammo-22lr-hp | .22 LR HP Rounds | `LMP,_C_` L=LEAD M=CASING P=PW C=COPPER | 60 | 1 | none (rimfire) | tip-hp #c4743f | 25 @ 4 gears, stock 50 |
| ammo-22lr-sub | .22 LR Subsonic Rounds | `LMP,L__` L=LEAD M=CASING P=PW | 60 | 1 | none (rimfire) | tip-sub #4a6fa5 | 25 @ 5 gears, stock 40 |
| ammo-3030 | .30-30 Winchester Rounds | `MLP,PPP` L=LEAD M=BRASS P=PW | 16 | 5 | `J__` casing-3030 + primer-largerifle (batch 20) | plain  | 10 @ 6 gears, stock 20 |
| ammo-3030-tip | .30-30 Winchester Polymer-Tip Rounds | `MLP,PPP,_C_` L=LEAD M=BRASS P=PW C=COPPER | 12 | 4 | `_J_` casing-3030 + primer-largerifle (batch 20) | tip-ftx #9d3a2c | 5 @ 8 gears, stock 10 |
| ammo-3006 | .30-06 Springfield Rounds | `MLP,_PP` L=LEAD M=BRASS P=PW | 14 | 6 | `J__` casing-3006 + primer-largerifle (batch 20) | plain  | 10 @ 7 gears, stock 16 |
| ammo-3006-ap | .30-06 AP Rounds | `MLP,__P,_S_` L=LEAD M=BRASS P=PW S=STEELI | 8 | 4 | `JS_` casing-3006 + primer-largerifle (batch 20) | tip-ap #2a2a30 | not sold |
| ammo-3006-hp | .30-06 Soft Point Rounds | `MLP,PP_,__L` L=LEAD M=BRASS P=PW | 12 | 7 | `_J_` casing-3006 + primer-largerifle (batch 20) | tip-hp #c4743f | 10 @ 8 gears, stock 12 |
| ammo-357 | .357 Magnum Rounds | `PLM,_P_` L=LEAD M=CASING P=PW | 20 | 3 | `J__` casing-357 + primer (batch 30) | plain  | 12 @ 6 gears, stock 24 |
| ammo-357-hp | .357 Magnum HP Rounds | `PLM,L_P` L=LEAD M=CASING P=PW | 18 | 4 | `_J_` casing-357 + primer (batch 30) | tip-hp #c4743f | 8 @ 8 gears, stock 12 |
| ammo-357-38spl | .38 Special Rounds | `PLM,L__` L=LEAD M=CASING P=PW | 30 | 1 | `___` casing-38spl + primer (batch 30) | tip-lead #8a8d93 | 16 @ 4 gears, stock 32 |
| ammo-12ga-bird | 12 Gauge Birdshot Shells | `PLP,FMF,__L` L=LEAD M=CASING P=PW F=TW | 12 | 2 | `FF_` hull-12ga + primer-shotshell (batch 10) | shell-bird #d8c35a | 8 @ 3 gears, stock 24 |

New ammo types (reason each): `38spl` (a mild load fired in a magnum, own spent case), `bird` (no existing type is a light shot; hitscan fallback 12 pellets, x0.35), `tip` (the premium lever load, neither HP nor match). All other loads use existing types:
.22 hp / sub, .30-06 ap / hp, .357 hp. A tracer or M1 incendiary .30-06 can be added later as `tracer: 'red'` on a load (no mechanics needed); not included.
New textures: `tip-ftx` (#9d3a2c brick red), `tip-lead` (#8a8d93 lead grey), `shell-bird` (#d8c35a pale yellow hull); existing: black AP, copper HP, blue sub.
Models needed from the art side (not touched here): `item/ammo/{22lr,3030,3006,357}`, `item/casing/{3030,3006,357,38spl}`, trays `tray-<cal>.png`.
Trader: hunting ammo at `trader-survivalgoods` /selling (prices in gears per stack like the existing rows), casing-3006 / casing-357 bought at 1 per 32 by `trader-commodities`; guns: gun-marlin39a 22 gears and gun-win21 38 gears at survivalgoods next to gun-m1911 (30).

## 5. Tests

- `node tools/datagen/test-ballistics-v06g.js`: passes (270 checks). It pins the velocity tables of 8 loads (+ the CCI Standard Velocity reference) at 3 %, the #7.5 pellet at 45 yd (606 fps against the published 614, 0.169 s against 0.163) and 60 yd,
  eleven published energies, the data shape, case data, subsonic limit, reload-recipe invariants per wear tier (yield below the cases put in, falling with wear, whole-unit powder within 30 % of the real charge), the birdshot numbers of section 2, and both proposal files (every GUNS field, recipe layouts unique against gen.js).
- `test-ballistics.js` still passes untouched. After the splice it needs one line (in the patch): the sphere check of a representative pellet divides by `repK`.
- In a scratch copy with both patches applied: `gen.js` ran clean (201 grid recipes, was 162: +12 fresh +27 reload), the xUnit suite passes (288), including 8 new `BirdshotV06gTests` and 2 updated handloading tests.

## 6. Splice for phase 2

Apply with `git apply --ignore-whitespace tools/datagen/v06g-splice-js.patch` and `...-cs.patch` (working tree files are CRLF). The gun rows, hunting category, models, textures, sounds and lang are phase-2 work and NOT in the patches.

### 6a. ballistics-data.js: require and merge, derive, build (and ammo-types.js, gen-handloading.js, gen.js recipes, test-ballistics.js)

```diff
diff --git a/tools/datagen/ammo-types.js b/tools/datagen/ammo-types.js
--- a/tools/datagen/ammo-types.js
+++ b/tools/datagen/ammo-types.js
@@ -8,10 +8,13 @@ const CAL = {
   '9mm': ['9mm Parabellum Rounds', 64], '45acp': ['.45 ACP Rounds', 64], '50ae': ['.50 AE Rounds', 64],
   '556': ['5.56x45mm NATO Rounds', 64], '762x39': ['7.62x39mm Rounds', 64], '762x51': ['7.62x51mm NATO Rounds', 64],
   '12ga': ['12 Gauge Shells', 32], '50bmg': ['.50 BMG Rounds', 32], 'rocket': ['PG-7V Rocket', 4],
+  // v0.6 gun pack
+  '22lr': ['.22 LR Rounds', 100], '3030': ['.30-30 Winchester Rounds', 64], '3006': ['.30-06 Springfield Rounds', 64], '357': ['.357 Magnum Rounds', 64],
 };
 
 // DamageSource.DamageTier of the standard round (VS armour loses protection per tier above its own protectionTier; vanilla armour is 0..4)
-const BASE_TIER = { '9mm': 2, '45acp': 2, '50ae': 3, '556': 3, '762x39': 3, '762x51': 4, '12ga': 1, '50bmg': 5, 'rocket': 0 };
+const BASE_TIER = { '9mm': 2, '45acp': 2, '50ae': 3, '556': 3, '762x39': 3, '762x51': 4, '12ga': 1, '50bmg': 5, 'rocket': 0,
+  '22lr': 1, '3030': 3, '3006': 4, '357': 3 };   // v0.6
 
 // type -> stats. tierDelta is added to the caliber's base tier (tier: absolute overrides it). damageMult scales flesh damage,
 // armouredMult is the extra factor against armoured targets, penetrates:false = never goes through a second target.
@@ -28,6 +31,10 @@ const TYPES = {
   plusp: { tag: '+P', name: '+P', tierDelta: 0, damageMult: 1.15, rangeMult: 1.1 },
   buck4: { tag: '#4', name: '#4 Buck', tierDelta: 0, damageMult: 0.75, patternMult: 1.15 },
   brass: { tag: 'BRASS', name: 'Brass-cased', tierDelta: 0 },
+  // v0.6 gun pack
+  '38spl': { tag: '.38', name: '.38 Special', tierDelta: -1, damageMult: 0.8, rangeMult: 0.9 },
+  bird: { tag: 'BIRD', name: 'Birdshot', tierDelta: -1, damageMult: 0.35, patternMult: 1.0, rangeMult: 0.5, pellets: 12 },   // hitscan fallback; realistic mode: the load's 24 representative pellets
+  tip:  { tag: 'TIP', name: 'Polymer tip', tierDelta: 0, damageMult: 1.15, rangeMult: 1.2 },
   slug: { tag: 'SLUG', name: 'Slug', tier: 3, damageMult: 7, rangeMult: 2.2, spreadMult: 0.4, minDamageMult: 0.5, pellets: 1 },
 };
 // per caliber overrides of the AP tier bonus (heavy AP rounds are worth two tiers)
@@ -35,21 +42,26 @@ const AP_DELTA = { '762x51': 2 };
 const CAL_TYPES = {
   '9mm': ['ap', 'hp', 'sub'], '45acp': ['hp', 'plusp'], '50ae': ['ap', 'hp'],
   '556': ['ap', 'hp', 'inc', 'm193', 'match'], '762x39': ['ap', 'hp', 'inc', 'brass'], '762x51': ['ap', 'hp', 'inc', 'match'],
-  '12ga': ['slug', 'inc', 'buck4'], '50bmg': ['ap', 'inc'], 'rocket': [],
+  '12ga': ['slug', 'inc', 'buck4', 'bird'], '50bmg': ['ap', 'inc'], 'rocket': [],
+  '22lr': ['hp', 'sub'], '3030': ['tip'], '3006': ['ap', 'hp'], '357': ['hp', '38spl'],   // v0.6
 };
 // spent case each caliber leaves behind (handloading, tools/datagen/gen-handloading.js; read by the server's casing recovery from
 // attributes.ammo.casing). Every type of a caliber shares the case of its standard round; the rocket leaves none.
 const CASING = { '9mm': 'casing-9mm', '45acp': 'casing-45acp', '50ae': 'casing-50ae', '556': 'casing-556', '762x39': 'casing-762x39',
-  '762x51': 'casing-762x51', '50bmg': 'casing-50bmg', '12ga': 'hull-12ga' };
+  '762x51': 'casing-762x51', '50bmg': 'casing-50bmg', '12ga': 'hull-12ga',
+  '3030': 'casing-3030', '3006': 'casing-3006', '357': 'casing-357' };   // v0.6; the .22 LR (rimfire) has none
+const CASING_BY_KEY = { '38spl': 'casing-38spl' };   // v0.6: loads with a caseKey (the .38 Special fired in the .357)
 // the 12 gauge standard round is buckshot
-const FMJ_TAG = { '12ga': 'BUCK' };
+const FMJ_TAG = { '12ga': 'BUCK', '22lr': 'LRN', '3030': 'SP', '357': 'JSP' };
 
 // texture key of the bullet tip / hull that the special types recolour (the other keys are left alone)
 // 9mm, 7.62x51 and .50 AE use the "jacket" texture for the whole bullet, the others have a dedicated tip texture
-const TIP_KEY = { '9mm': 'jacket', '762x51': 'jacket', '50ae': 'jacket', '556': 'orange-tip', '762x39': 'steel-worn', '50bmg': 'orange-tip', '45acp': 'leadj' };
+const TIP_KEY = { '9mm': 'jacket', '762x51': 'jacket', '50ae': 'jacket', '556': 'orange-tip', '762x39': 'steel-worn', '50bmg': 'orange-tip', '45acp': 'leadj',
+  '22lr': 'lead', '3030': 'jacket', '3006': 'jacket', '357': 'jacket' };   // v0.6
 const TEX = {   // type -> { key kind -> generated texture (tools/texgen/ammo-types.js) }
   sub: { tip: 'tip-sub' }, m193: { tip: 'tip-m193' }, match: { tip: 'tip-match' }, plusp: { tip: 'tip-plusp' }, brass: { tip: 'tip-brass' }, buck4: { hull: 'shell-buck4' },
   ap: { tip: 'tip-ap' }, hp: { tip: 'tip-hp' }, inc: { tip: 'tip-inc', hull: 'shell-inc' }, slug: { hull: 'shell-slug' },
+  tip: { tip: 'tip-ftx' }, '38spl': { tip: 'tip-lead' }, bird: { hull: 'shell-bird' },   // v0.6 (textures: tools/texgen/ammo-types.js JOBS)
 };
 
 const codeOf = (cal, type) => (type === 'fmj' ? `ammo-${cal}` : `ammo-${cal}-${type}`);
@@ -67,9 +79,11 @@ function allItems() {
         const ld = BD.loadOf(codeOf(cal, type));
         if (!ld) throw new Error('no ballistics data for ' + codeOf(cal, type));
         // steel-cased, Berdan-primed military loads leave scrap: no spent case to recover or reload
-        if (CASING[cal] && !ld.steelCase) props.casing = 'modernarsenal:' + CASING[cal];
+        const caseCode = ld.caseKey ? CASING_BY_KEY[ld.caseKey] : CASING[cal];
+        if (caseCode && !ld.steelCase && !ld.rimfire) props.casing = 'modernarsenal:' + caseCode;
         else if (ld.steelCase) props.steelCase = true;
-        props.reloads = BD.CALIBERS[cal].maxReloads;
+        else if (ld.rimfire) props.rimfire = true;   // v0.6: .22 LR leaves nothing to recover
+        props.reloads = (ld.caseKey ? BD.CASES[ld.caseKey] : BD.CALIBERS[cal]).maxReloads;
         props.load = ld.name; props.v0 = Math.round(ld.v); props.energyJ = Math.round(BD.energyJ(ld));
         for (const k of ['damageMult', 'armouredMult', 'rangeMult', 'spreadMult', 'patternMult', 'minDamageMult', 'pellets', 'penetrates', 'incendiary']) if (t[k] !== undefined) props[k] = t[k];
       }
@@ -89,4 +103,4 @@ function texOverrides(cal, type) {
   return o;
 }
 
-module.exports = { CASING, CAL, BASE_TIER, TYPES, CAL_TYPES, FMJ_TAG, TEX, codeOf, stateOf, allItems, texOverrides };
+module.exports = { CASING, CASING_BY_KEY, CAL, BASE_TIER, TYPES, CAL_TYPES, FMJ_TAG, TEX, codeOf, stateOf, allItems, texOverrides };
diff --git a/tools/datagen/ballistics-data.js b/tools/datagen/ballistics-data.js
--- a/tools/datagen/ballistics-data.js
+++ b/tools/datagen/ballistics-data.js
@@ -42,6 +42,10 @@ const VEL_PER_MM = { '9mm': 0.14, '45acp': 0.10, '50ae': 0.12, '556': 0.30, '762
 const REF_BARREL = { '9mm': 102, '45acp': 127, '50ae': 152, '556': 508, '762x39': 415, '762x51': 610, '12ga': 762, '50bmg': 1143 };
 const DIAM = { '9mm': 9.02, '45acp': 11.5, '50ae': 12.7, '556': 5.69, '762x39': 7.92, '762x51': 7.82, '12ga': 18.4, '50bmg': 12.98 };
 const fps = (f) => Math.round(f * 0.3048 * 10) / 10;
+// v0.6 gun pack (22lr, 3030, 3006, 357, 12ga bird): calibers, case families, barrel data and loads live in ballistics-data-v06g.js
+const V06G = require('./ballistics-data-v06g.js');
+Object.assign(CALIBERS, V06G.CALIBERS); Object.assign(VEL_PER_MM, V06G.VEL_PER_MM); Object.assign(REF_BARREL, V06G.REF_BARREL); Object.assign(DIAM, V06G.DIAM);
+const CASES = V06G.CASES;   // case families of a load (caseKey), e.g. '38spl'
 
 // type: ammo-types.js type key. comp = [lead, jacket, core] grains (estimated bullet composition, used for the reload recipe bits).
 // For shotshells comp = [shot lead, 0, 0] (the hull and wad are separate).
@@ -188,6 +192,7 @@ const LOADS = [
     source: 'M20 armour-piercing incendiary tracer (APIT), a real tracer (red): Lake City M20, 619 gr, about 2,930 fps (retail listing of the Lake City data, kirammo.com); Nammo 12.7x99 API-T datasheet: 40 g (617 gr), 903 m/s. No BC is published; DERIVED from the M33 G7 0.350 by sectional density (619 / 661 -> G7 0.328). Powder: Hodgdon 655 gr FMJ data, H50BMG 236 gr',
     bcBasis: 'derived (M33 G7 scaled by sectional density)', powderBasis: 'Hodgdon 655 gr ADI FMJ data via xxlreloading.com', verified: 'web' }),
 ];
+LOADS.push(...V06G.LOADS);
 // ---------------------------------------------------------------- derived values
 const kg = (gr) => gr * 0.00006479891;
 function derive(l) {
@@ -199,14 +204,20 @@ function derive(l) {
     tracer: !!l.tracer, tracerColor: l.tracer || '', powderGr: l.powder, source: l.source,
   };
   if (l.pellets > 1) {
+    // v0.6: a load with realPellets (birdshot) simulates `pellets` representative pellets, each standing for k real ones: k x the mass and
+    // sqrt(k) x the diameter keep the real pellet's sectional density (BC, drag) and its penetration per energy. pelletDiameterMm is the REAL pellet's.
+    const k = l.realPellets ? l.realPellets / l.pellets : 1;
     const d = l.pelletDiameterMm, volCm3 = (4 / 3) * Math.PI * Math.pow(d / 20, 3);
-    o.pelletDiameterMm = d;
+    o.pelletDiameterMm = k > 1 ? Math.round(d * Math.sqrt(k) * 100) / 100 : d;
     o.pelletGr = Math.round(l.bulletGr / l.pellets * 10) / 10;
-    const sd = (o.pelletGr / 7000) / Math.pow(d / 25.4, 2);   // sectional density, lb/in^2; BC = SD / form factor
+    const sd = ((o.pelletGr / k) / 7000) / Math.pow(d / 25.4, 2);   // sectional density, lb/in^2 (of the REAL pellet); BC = SD / form factor
+    if (k > 1) { o.repK = Math.round(k * 1000) / 1000; o.realPellets = l.realPellets; o.realPelletDiameterMm = d; }
     o.pelletBc = Math.round(sd / PELLET_FORM * 1000) / 1000;
     o.bc = o.pelletBc;
-    o.pelletCheckGr = Math.round(volCm3 * LEAD_DENSITY / 0.06479891 * 10) / 10;   // soft-lead sphere of that diameter (sanity check of pelletGr)
+    o.pelletCheckGr = Math.round(volCm3 * LEAD_DENSITY / 0.06479891 * 10) / 10;   // soft-lead sphere of that diameter (sanity check of pelletGr / k)
   }
+  if (l.rimfire) o.rimfire = true;     // v0.6: .22 LR (no case to recover or reload)
+  if (l.caseKey) o.caseKey = l.caseKey; // v0.6: the spent case is another family (.38 Special fired in the .357)
   return o;
 }
 const energyJ = (l) => 0.5 * kg(l.bulletGr) * l.v * l.v;   // all pellets together for shot
@@ -228,8 +239,8 @@ function build() {
   for (const [c, v] of Object.entries(CALIBERS)) {
     const std = LOADS.find((l) => l.cal === c && l.type === 'fmj');
     calibers[c] = {
-      caseReloadable: true, maxReloads: v.maxReloads, caseMaterial: v.caseMaterial, standardLoad: std.code, primer: v.primer, splitByTier: v.split,
-      reloadableLoads: LOADS.filter((l) => l.cal === c && !l.steelCase).map((l) => l.code),
+      caseReloadable: !v.rimfire, maxReloads: v.maxReloads, caseMaterial: v.caseMaterial, standardLoad: std.code, primer: v.primer, splitByTier: v.split,
+      reloadableLoads: v.rimfire ? [] : LOADS.filter((l) => l.cal === c && !l.steelCase).map((l) => l.code),
     };
     if (std.steelCase) calibers[c].caseReloadable = true;   // the caliber is reloadable (brass loads exist); the steel-cased loads are listed out of reloadableLoads
   }
@@ -241,5 +252,5 @@ function write() {
   fs.writeFileSync(OUT, JSON.stringify(build(), null, '\t') + '\n');
 }
 
-module.exports = { LOADS, CALIBERS, GR_PER_POWDER, BIT_GR, INGOT_GR, VERIFY_TEXT, loadOf, energyJ, derive, build, write, kg, OUT };
+module.exports = { LOADS, CALIBERS, CASES, BATCH: V06G.BATCH, GR_PER_POWDER, BIT_GR, INGOT_GR, VERIFY_TEXT, loadOf, energyJ, derive, build, write, kg, OUT };
 if (require.main === module) { write(); console.log(`ballistics-data: ${LOADS.length} loads -> ${path.relative(ROOT, OUT)}`); }
diff --git a/tools/datagen/gen-handloading.js b/tools/datagen/gen-handloading.js
--- a/tools/datagen/gen-handloading.js
+++ b/tools/datagen/gen-handloading.js
@@ -29,14 +29,15 @@ function tierLengths(m) {
   return [l1, l2, Math.max(1, m - l1 - l2)];
 }
 // cases per batch (a batch of reloads) by caliber: 30 small pistol, 20 rifle / large pistol, 10 for the shotgun and .50 BMG
-const BATCH = { '9mm': 30, '45acp': 20, '50ae': 20, '556': 20, '762x39': 20, '762x51': 20, '12ga': 10, '50bmg': 10 };
+const BATCH = Object.assign({ '9mm': 30, '45acp': 20, '50ae': 20, '556': 20, '762x39': 20, '762x51': 20, '12ga': 10, '50bmg': 10 }, BD.BATCH);   // v0.6: 3030 20, 3006 20, 357 30, 38spl 30
 // reload row 3 (the bullet row) per load type; 'J' jacket bits, 'S' steel core bits, 'Z' sulfur, 'F' wad. Unique among the loads of a caliber.
-const ROW3 = { fmj: 'J__', hp: '_J_', sub: '__J', plusp: '__J', brass: 'J__', m193: '__J', match: 'JJ_', ap: 'JS_', inc: 'JZ_' };
-const ROW3_SHELL = { fmj: 'F__', buck4: '_F_', slug: '__F', inc: 'FZ_' };
-const casingOf = (cal) => AT.CASING[cal];
+const ROW3 = { fmj: 'J__', hp: '_J_', sub: '__J', plusp: '__J', brass: 'J__', m193: '__J', match: 'JJ_', ap: 'JS_', inc: 'JZ_', tip: '_J_', '38spl': '___' };   // v0.6: tip, 38spl (plain lead: no jacket cell)
+const ROW3_SHELL = { fmj: 'F__', buck4: '_F_', slug: '__F', inc: 'FZ_', bird: 'FF_' };   // v0.6: bird (two wad cells)
+const casingOf = (key) => AT.CASING[key] || AT.CASING_BY_KEY[key];   // key = caliber, or a load's caseKey (v0.6)
 const caseCode = (cal, tier) => casingOf(cal) + TIERS[tier - 1].suffix;
-const CAL_NAME = { '9mm': '9mm', '45acp': '.45 ACP', '50ae': '.50 AE', '556': '5.56x45mm', '762x39': '7.62x39mm', '762x51': '7.62x51mm', '50bmg': '.50 BMG', '12ga': '12 gauge' };
-const CASING_CALS = Object.keys(AT.CASING).filter((c) => AT.CASING[c].startsWith('casing-'));
+const CAL_NAME = { '9mm': '9mm', '45acp': '.45 ACP', '50ae': '.50 AE', '556': '5.56x45mm', '762x39': '7.62x39mm', '762x51': '7.62x51mm', '50bmg': '.50 BMG', '12ga': '12 gauge', '3030': '.30-30', '3006': '.30-06', '357': '.357 Magnum', '38spl': '.38 Special' };
+const CASE_AMMO = { '38spl': 'ammo-357-38spl' };   // v0.6: the ammo item a case family reloads into (default ammo-<key>)
+const CASING_CALS = Object.keys(AT.CASING).filter((c) => AT.CASING[c].startsWith('casing-')).concat(Object.keys(AT.CASING_BY_KEY));   // v0.6: + case families
 
 const PRIMERS = {   // item code -> display name, recipe pattern (metal bit B, priming compound C), yield
   primer: { name: 'Small Pistol Primers', short: 'small pistol', yield: 16, pattern: 'BC', bit: ['copper', 'brass'] },
@@ -67,15 +68,16 @@ const bits = (outRounds, gr) => (gr > 0 ? Math.max(1, Math.ceil(outRounds * gr /
 function reloads() {
   const res = [];
   for (const l of BD.LOADS) {
-    if (l.steelCase || !AT.CASING[l.cal]) continue;
-    const cal = l.cal, c = BD.CALIBERS[cal], batch = BATCH[cal];
+    const ck = l.caseKey || l.cal;   // v0.6: case family
+    if (l.steelCase || l.rimfire || !casingOf(ck)) continue;
+    const cal = l.cal, c = BD.CASES[ck] || BD.CALIBERS[cal], batch = BATCH[ck];
     for (const T of TIERS) {
       const out = Math.max(1, Math.floor(batch * (1 - c.split[T.tier - 1]) + 1e-9));
       const [lead, jacket, core] = l.comp;
       const shell = cal === '12ga';
       const r = {
-        key: `${l.code.replace(/^ammo-/, '')}-t${T.tier}`, load: l, cal, type: l.type, ammo: l.code, tier: T.tier,
-        casing: caseCode(cal, T.tier), cases: batch, out, split: c.split[T.tier - 1],
+        key: `${l.code.replace(/^ammo-/, '')}-t${T.tier}`, load: l, cal, ck, type: l.type, ammo: l.code, tier: T.tier,
+        casing: caseCode(ck, T.tier), cases: batch, out, split: c.split[T.tier - 1],
         primer: c.primer, powder: powderUnits(out, l.powder), powderGr: l.powder,
         leadBits: bits(out, lead), jacketBits: shell ? 0 : bits(out, jacket), coreBits: shell || !(ROW3[l.type] || '').includes('S') ? 0 : bits(out, core),   // only the AP layout has a steel cell: other loads' core bits would mislead
         sulfur: l.type === 'inc' ? Math.max(1, Math.ceil(out / 6)) : 0,
@@ -99,7 +101,7 @@ function run(ctx) {
 
   // ---------------------------------------------------------------- items
   // spent cases: one variant per caliber and wear tier (the 12 gauge hull is its own item, the rocket leaves nothing)
-  const caseStack = (cal) => (AT.CAL[cal][1] >= 64 ? 64 : 32);
+  const caseStack = (key) => ((AT.CAL[key] || AT.CAL[BD.CASES[key].parent])[1] >= 64 ? 64 : 32);   // v0.6: a case family sizes its stack like its parent caliber
   const casingAttr = {}, casingStack = {}, casingShape = {}, casingStates = [];
   for (const cal of CASING_CALS) for (const T of TIERS) {
     const st = cal + T.suffix, code = `casing-${st}`;
@@ -108,6 +110,7 @@ function run(ctx) {
     casingShape[code] = { base: `${D}:item/casing/${cal}` };
     casingAttr[code] = Object.assign({ casing: { caliber: cal, tier: T.tier, ammo: `${D}:ammo-${cal}` } },
       storage(`item/casing/${cal}`, 'Messy12', { shelf: true, groupBy: ['casing-*'] }).attributes);
+    casingAttr[code].casing.ammo = `${D}:${CASE_AMMO[cal] || 'ammo-' + cal}`;   // v0.6: .38 Special cases reload into ammo-357-38spl
   }
   w('itemtypes/handloading/casing.json', {
     code: 'casing', class: 'Item',
@@ -170,7 +173,7 @@ function run(ctx) {
     if (jackets) ings.J = q(ing('metalbit-*', { allowedVariants: ['copper', 'brass'] }), Math.max(1, Math.ceil(r.jacketBits / jackets)));
     if (r.row3.includes('S')) ings.S = q(ing('metalbit-steel'), r.coreBits);
     if (r.row3.includes('Z')) ings.Z = q(ing('powder-sulfur'), r.sulfur);
-    if (r.row3.includes('F')) ings.F = q(ing('flaxfibers'), r.wad);
+    if (r.row3.includes('F')) ings.F = q(ing('flaxfibers'), Math.max(1, Math.ceil(r.wad / r.row3.split('').filter((c) => c === 'F').length)));   // v0.6: bird has two wad cells
     if (r.row3.includes('S') && !r.coreBits) throw new Error('core row without core bits: ' + r.key);
     const output = out(r.ammo, r.out);
     output.attributes = { casetier: r.tier };
@@ -185,16 +188,16 @@ function run(ctx) {
     if (gr < 0.7 * r.powderGr || gr > 1.5 * r.powderGr) throw new Error(`reload ${r.key}: ${gr.toFixed(1)} gr per round vs the real ${r.powderGr} gr`);
   }
   for (const cal of CASING_CALS.concat(['12ga'])) {
-    const first = RELOAD.find((r) => r.cal === cal).ammo, std = RELOAD.filter((r) => r.ammo === first);
+    const first = RELOAD.find((r) => (r.ck || r.cal) === cal).ammo, std = RELOAD.filter((r) => r.ammo === first);
     const ys = std.map((r) => r.out);
     if (ys.length !== 3 || !(ys[0] >= ys[1] && ys[1] >= ys[2] && ys[0] > ys[2])) throw new Error('yield must fall with wear: ' + cal + ' ' + ys);
   }
 
   // ---------------------------------------------------------------- lang (names + descriptions)
   for (const cal of CASING_CALS) for (const T of TIERS) {
-    const m = BD.CALIBERS[cal].maxReloads;
+    const m = (BD.CASES[cal] || BD.CALIBERS[cal]).maxReloads;
     lang[`item-casing-${cal}${T.suffix}`] = `${T.word} ${CAL_NAME[cal]} Cases`;
-    lang[`itemdesc-casing-${cal}${T.suffix}`] = `${T.tier === 1 ? 'Brass from a fired round, still in good shape.' : T.tier === 2 ? 'Reloaded a few times: some of these split at the press.' : 'Nearly worn out: many split at the press and they will soon be scrap.'} A ${CAL_NAME[cal]} case lasts about ${m} reloads. Reload ${RELOAD.find((r) => r.cal === cal && r.tier === T.tier).cases} of them with primers, powder, lead and jacket metal in a reloading press.`;
+    lang[`itemdesc-casing-${cal}${T.suffix}`] = `${T.tier === 1 ? 'Brass from a fired round, still in good shape.' : T.tier === 2 ? 'Reloaded a few times: some of these split at the press.' : 'Nearly worn out: many split at the press and they will soon be scrap.'} A ${CAL_NAME[cal]} case lasts about ${m} reloads. Reload ${RELOAD.find((r) => (r.ck || r.cal) === cal && r.tier === T.tier).cases} of them with primers, powder, lead and jacket metal in a reloading press.`;
   }
   for (const T of TIERS) {
     lang[`item-hull-12ga${T.suffix}`] = `${T.word} 12 Gauge Hulls`;
diff --git a/tools/datagen/gen.js b/tools/datagen/gen.js
--- a/tools/datagen/gen.js
+++ b/tools/datagen/gen.js
@@ -403,6 +403,11 @@ const AMMO = {
   '762x51': ['MLP,PP_',       { M: BRASS, L: LEAD, P: PW }, 16],
   '12ga':   ['PLP,FMF',       { M: CASING, L: LEAD, P: PW, F: TW }, 12],
   '50bmg':  ['MML,PPP',       { M: BRASS, L: LEAD, P: PW }, 5],
+  // v0.6 gun pack
+  '22lr': ['LMP', { L: LEAD, M: CASING, P: PW }, 75],
+  '3030': ['MLP,PPP', { L: LEAD, M: BRASS, P: PW }, 16],
+  '3006': ['MLP,_PP', { L: LEAD, M: BRASS, P: PW }, 14],
+  '357': ['PLM,_P_', { L: LEAD, M: CASING, P: PW }, 20],
   'rocket': ['PIP,_S_,P_P',   { P: PW, I: INGOT('iron'), S: INGOT('steel') }, 1],
 };
 // 0.5: the powder of every fresh recipe follows the real charge of the load (ballistics-data.js): total = yield x charge / GR_PER_POWDER,
@@ -430,7 +435,11 @@ const SPECIAL = {   // cal -> type -> [pattern, ingredient overrides, yield]
   '556':    { ap: ['MLP,_P_,_S_',   { S: STEELI }, 10], hp: ['MLP,LP_',       {}, 18], inc: ['MLP,_P_,_X_', { X: SULFUR }, 12], m193: ['MLP,P_P', {}, 28], match: ['MLP,_PL', { M: BRASS }, 12] },
   '762x39': { ap: ['MLP,__P,_S_',   { M: STEELCASE, S: STEELI }, 8], hp: ['MLP,L_P',       { M: BRASS }, 15], inc: ['MLP,__P,_X_', { M: STEELCASE, X: SULFUR }, 10], brass: ['MLP,P__', { M: BRASS }, 20] },
   '762x51': { ap: ['MLP,PP_,_S_',   { S: STEELI }, 6], hp: ['MLP,PL_',       {}, 12], inc: ['MLP,PP_,X__', { X: SULFUR }, 8], match: ['MLP,PP_,L__', {}, 10] },
-  '12ga':   { slug: ['PLP,FMF,_L_', {}, 8], inc: ['PXP,FMF',      { X: SULFUR }, 8], buck4: ['PLP,FMF,L__', {}, 12] },
+  '12ga':   { slug: ['PLP,FMF,_L_', {}, 8], inc: ['PXP,FMF',      { X: SULFUR }, 8], buck4: ['PLP,FMF,L__', {}, 12], bird: ['PLP,FMF,__L', {}, 12] },
+  '22lr': { 'hp': ['LMP,_C_', { C: INGOT('copper') }, 60], 'sub': ['LMP,L__', {  }, 60] },
+  '3030': { 'tip': ['MLP,PPP,_C_', { C: INGOT('copper') }, 12] },
+  '3006': { 'ap': ['MLP,__P,_S_', { S: STEELI }, 8], 'hp': ['MLP,PP_,__L', {  }, 12] },
+  '357': { 'hp': ['PLM,L_P', {  }, 18], '38spl': ['PLM,L__', {  }, 30] },
   '50bmg':  { ap: ['MML,PPP,_S_',   { S: STEELI }, 2], inc: ['MML,PPP,_X_', { X: SULFUR }, 3] },
 };
 for (const [cal, types] of Object.entries(SPECIAL)) {
diff --git a/tools/datagen/test-ballistics.js b/tools/datagen/test-ballistics.js
--- a/tools/datagen/test-ballistics.js
+++ b/tools/datagen/test-ballistics.js
@@ -35,7 +35,7 @@ check('G7 Cd(Mach 1) 0.3803', Math.abs(S.cd('G7', 1.0) - 0.3803) < 1e-9);
 for (const l of BD.LOADS) {
   const d = BD.derive(l);
   check(`${l.code} fields`, d.bulletGr > 0 && d.refVelocity > 0 && d.bc > 0 && (d.dragModel === 'G1' || d.dragModel === 'G7') && d.source.length > 10 && d.powderGr > 0);
-  if (l.pellets > 1) check(`${l.code} pellet mass vs soft-lead sphere`, near(d.pelletGr, d.pelletCheckGr, 0.05), `${d.pelletGr} vs ${d.pelletCheckGr}`);
+  if (l.pellets > 1) check(`${l.code} pellet mass vs soft-lead sphere`, near(d.pelletGr / (d.repK || 1), d.pelletCheckGr, 0.05), `${d.pelletGr / (d.repK || 1)} vs ${d.pelletCheckGr}`);   // v0.6: representative pellets (repK real pellets each)
 }
 {
   const sub = BD.loadOf('ammo-9mm-sub'), d = BD.derive(sub);
```

Notes: the fresh recipes in the gen.js hunk are the proposal's (`AMMO`, `SPECIAL`); `FRESH`/`realPowder` handle them unchanged. The `caseKey` / `CASES` mechanism is what makes the .38 Special case family work; `BD.BATCH` and `BD.CASES` are re-exports of the new module.
gen-handloading also needs the case models (`item/casing/<key>`) to exist, and the lang strings of the new cases come out of its existing code ("Once-fired .30-06 Cases"). The handbook generator (gen-guide.js) reads `BD.CALIBERS[cal].split`, `.maxReloads`
and `HL.PRIMERS[r.primer]` per RELOAD row, which the patch keeps valid (the rimfire rows never reach it); I did not run gen-guide on the patched copy beyond what gen.js calls (it ran in gen.js: "guide: 10 pages").

### 6b. AmmoTypes.Order (the two requested types, plus `tip`)

```diff
-        public static readonly string[] Order = { "fmj", "ap", "hp", "inc", "slug", "sub", "m193", "match", "plusp", "buck4", "brass" };
+        public static readonly string[] Order = { "fmj", "ap", "hp", "inc", "slug", "sub", "m193", "match", "plusp", "buck4", "brass", "38spl", "bird", "tip" };
```
`tip` is the one extra type (the polymer-tip .30-30): without it `AmmoTypes.Normalize("tip")` returns fmj and the item would be unreachable. If the lead rejects it, replace the .30-30 second load by a heavier `hp` (170 gr).

### 6c. The birdshot C#, soft point, ammo order (src only; the test file is in the patch)

```diff
diff --git a/ModernArsenal/src/Firearms/Ballistics/BallisticLoad.cs b/ModernArsenal/src/Firearms/Ballistics/BallisticLoad.cs
--- a/ModernArsenal/src/Firearms/Ballistics/BallisticLoad.cs
+++ b/ModernArsenal/src/Firearms/Ballistics/BallisticLoad.cs
@@ -26,12 +26,19 @@ namespace ModernArsenal.Firearms.Ballistics
         public double RefBarrelMm;
         /// <summary>m/s gained (or lost) per mm of barrel against the reference.</summary>
         public double VelPerMm;
-        /// <summary>fmj | hp | ap | apinc | inc | match | buck | slug | rocket</summary>
+        /// <summary>fmj | sp | hp | ap | apinc | inc | match | buck | slug | rocket</summary>
         public string Construction = "fmj";
         /// <summary>Relative hardness for block and armour penetration (AP above 1, HP below 1).</summary>
         public double Penetration = 1.0;
         public int Pellets = 1;
         public double PelletGr, PelletDiameterMm, PelletBc;
+        // v06g-loads: representative pellets (#7.5 birdshot: 24 simulated pellets stand for 394 real ones). PelletGr / PelletDiameterMm above are the
+        // REPRESENTATIVE pellet's (k x the mass, sqrt(k) x the diameter of a real one: the same sectional density, so the same BC and drag).
+        /// <summary>Real pellets each simulated pellet stands for (1 = none, buckshot).</summary>
+        public double RepK = 1;
+        public int RealPellets;
+        public double RealPelletDiameterMm;
+        public bool IsRepresentative => IsShot && RepK > 1.0001;
         public DragModel PelletDrag = DragModel.G1;
         public bool Tracer;
         /// <summary>Tracer glow colour name: red (US tracers), green (Russian tracers), fire (dragon's breath). Empty = red.</summary>
@@ -171,6 +178,9 @@ namespace ModernArsenal.Firearms.Ballistics
                 PelletDiameterMm = Num(o, "pelletDiameterMm", 0),
                 PelletBc = Num(o, "pelletBc", 0),
                 PelletDrag = DragTables.Parse((string)o["pelletDragModel"]),
+                RepK = Math.Max(1, Num(o, "repK", 1)),                       // v06g-loads
+                RealPellets = Math.Max(0, (int)Num(o, "realPellets", 0)),
+                RealPelletDiameterMm = Num(o, "realPelletDiameterMm", 0),
                 Tracer = (bool?)o["tracer"] ?? false,
                 TracerColor = ((string)o["tracerColor"] ?? "").Trim().ToLowerInvariant(),
                 PowderGr = Num(o, "powderGr", 0),
diff --git a/ModernArsenal/src/Firearms/Ballistics/ShotBallistics.cs b/ModernArsenal/src/Firearms/Ballistics/ShotBallistics.cs
--- a/ModernArsenal/src/Firearms/Ballistics/ShotBallistics.cs
+++ b/ModernArsenal/src/Firearms/Ballistics/ShotBallistics.cs
@@ -63,6 +63,20 @@ namespace ModernArsenal.Firearms.Ballistics
             return (float)(baseDmg * DamageScale * Shared.Ballistics.Retained(impactJ, MuzzleEnergy));
         }
 
+        /// <summary>
+        /// v06g-loads: wound factor 0..1 of ONE representative pellet (birdshot) that hit a body <paramref name="thicknessM"/> thick with <paramref name="impactJ"/>:
+        /// the energy it brings over the energy needed to cross the body (<see cref="Terminal.Cost"/> x <see cref="Terminal.ShotFleshScale"/>), so a pellet that
+        /// cannot get through a deer does a fraction of the damage of the same energy in a hare. Other loads: 1 (their energy share is already the damage).
+        /// </summary>
+        public double WoundFactor(double impactJ, double thicknessM)
+        {
+            if (Load == null || !Load.IsRepresentative) return 1;
+            double cost = Terminal.Cost(BallisticMaterial.Flesh, thicknessM, Load.ProjectileDiameterM, Load.Penetration) * Terminal.ShotFleshScale;
+            if (!(cost > 0)) return 1;
+            double f = impactJ / cost;
+            return f >= 1 ? 1 : f;
+        }
+
         /// <summary>A direction as it travels in the packets (float xyz), normalised: the value every side simulates.</summary>
         public static Vec3d WireDir(float x, float y, float z) => AimMath.Normalized(new Vec3d(x, y, z));
 
diff --git a/ModernArsenal/src/Firearms/Ballistics/Terminal.cs b/ModernArsenal/src/Firearms/Ballistics/Terminal.cs
--- a/ModernArsenal/src/Firearms/Ballistics/Terminal.cs
+++ b/ModernArsenal/src/Firearms/Ballistics/Terminal.cs
@@ -26,6 +26,8 @@ namespace ModernArsenal.Firearms.Ballistics
         public const double CostJitter = 0.2;
         /// <summary>Flesh: J per metre of body (7.62 mm reference) and the share of the selection box width a bullet crosses.</summary>
         public const double FleshResistance = 2200;
+        /// <summary>v06g-loads: wound depth of representative shot (birdshot): its pellets are too small to reach the vitals of a big animal, so the flesh cost of the whole body is only this share of the bullet table (see ShotBallistics.WoundFactor).</summary>
+        public const double ShotFleshScale = 0.06;
         public const double BodyDepthShare = 0.6;
         public const int MaxRicochets = 2;
         public const int MaxBlockPenetrations = 12;
@@ -155,6 +157,7 @@ namespace ModernArsenal.Firearms.Ballistics
             {
                 case "buck": return b * 1.3;
                 case "slug": return b * 1.1;
+                case "sp": return b * 0.9;   // v06g-loads: soft points
                 case "ap": case "apinc": return b * 0.75;
                 case "hp": return b * 0.85;
                 default: return b;
diff --git a/ModernArsenal/src/Firearms/Server/ServerBallistics.cs b/ModernArsenal/src/Firearms/Server/ServerBallistics.cs
--- a/ModernArsenal/src/Firearms/Server/ServerBallistics.cs
+++ b/ModernArsenal/src/Firearms/Server/ServerBallistics.cs
@@ -271,6 +271,7 @@ namespace ModernArsenal.Firearms.Server
             ArsenalConfig cfg = ArsenalConfig.Current;
             bool head = cfg.EnableHeadshots && ShotTracer.IsHeadshot(esel);
             float dmg = r.Sb.Damage(r.Stats, energy)   // energy and construction (Shared.Ballistics), no distance falloff
+                        * (float)r.Sb.WoundFactor(energy, hit.Thickness)   // v06g-loads: representative birdshot pellets (1 for every other load)
                         * (head ? ShotResolver.HeadshotFactor(r.Stats.HeadshotMult, target, cfg) : 1f);
             r.Acc ??= new Dictionary<long, ShotResolver.Accum>();
             if (!r.Acc.TryGetValue(target.EntityId, out ShotResolver.Accum a))
diff --git a/ModernArsenal/src/Shared/AmmoTypes.cs b/ModernArsenal/src/Shared/AmmoTypes.cs
--- a/ModernArsenal/src/Shared/AmmoTypes.cs
+++ b/ModernArsenal/src/Shared/AmmoTypes.cs
@@ -88,7 +88,7 @@ namespace ModernArsenal.Shared
     {
         public const string Fmj = "fmj";
         /// <summary>Canonical order used by the cycle key and the HUD.</summary>
-        public static readonly string[] Order = { "fmj", "ap", "hp", "inc", "slug", "sub", "m193", "match", "plusp", "buck4", "brass" };
+        public static readonly string[] Order = { "fmj", "ap", "hp", "inc", "slug", "sub", "m193", "match", "plusp", "buck4", "brass", "38spl", "bird", "tip" };   // v06g-loads: .38 Special in the .357, 12 ga birdshot, polymer-tip .30-30
 
         public static bool Enabled => ArsenalConfig.Current.EnableAmmoTypes;
 
diff --git a/ModernArsenal/src/Shared/Ballistics.cs b/ModernArsenal/src/Shared/Ballistics.cs
--- a/ModernArsenal/src/Shared/Ballistics.cs
+++ b/ModernArsenal/src/Shared/Ballistics.cs
@@ -128,6 +128,7 @@ namespace ModernArsenal.Shared
             switch (construction)
             {
                 case "hp": return 1.25;
+                case "sp": return 1.15;   // v06g-loads: soft points (the .30-06 hunting round; the standard .30-30 and .357 loads stay fmj)
                 case "match": return 1.1;
                 case "inc": return 1.1;
                 case "ap": return 0.85;
```

New tests (`tests/ModernArsenal.Tests/BirdshotV06gTests.cs`, in the patch) and the two updated handloading expectations:

```diff
diff --git a/tests/ModernArsenal.Tests/HandloadingTests.cs b/tests/ModernArsenal.Tests/HandloadingTests.cs
--- a/tests/ModernArsenal.Tests/HandloadingTests.cs
+++ b/tests/ModernArsenal.Tests/HandloadingTests.cs
@@ -236,7 +236,7 @@ namespace ModernArsenal.Tests
         public void EveryCasedLoadHasAReloadRecipePerWearTierThatCarriesTheTier()
         {
             var cased = CasedAmmo();
-            Assert.Equal(8, cased.Values.Select(v => v.cal).Distinct().Count());   // 9mm, .45, .50 AE, 5.56, 7.62x39, 7.62x51, .50 BMG, 12 ga (no rocket)
+            Assert.Equal(11, cased.Values.Select(v => v.cal).Distinct().Count());   // 9mm, .45, .50 AE, 5.56, 7.62x39, 7.62x51, .50 BMG, 12 ga, + v0.6: .30-30, .30-06, .357 (no rocket, no rimfire .22 LR)
             Assert.DoesNotContain("rocket", cased.Values.Select(v => v.cal));
             List<(string file, JObject r)> reloads = Reloads();
             foreach (var kv in cased)
@@ -317,13 +317,16 @@ namespace ModernArsenal.Tests
             foreach (string c in new[] { "556", "762x39", "762x51" }) Assert.InRange(Max(c), 4, 6);   // rifle brass
             Assert.True(Max("50bmg") >= Max("762x51"));   // hardy
             Assert.True(Max("12ga") < Max("9mm"));         // shotgun hulls wear faster
+            foreach (string c in new[] { "3030", "3006" }) Assert.InRange(Max(c), 4, 8);   // v0.6 rifle brass
+            Assert.InRange(Max("357"), 8, 12);                                             // revolver brass
+            Assert.False((bool)cal["22lr"]["caseReloadable"]);                             // rimfire
             // the ammo items carry the same number (read by the server's case wear)
             JObject ammo = Read(Path.Combine(Assets(), "itemtypes", "ammo.json"));
             foreach (JProperty p in ((JObject)ammo["attributesByType"]).Properties())
             {
                 JToken a = p.Value["ammo"];
                 if (a?["casing"] == null) continue;
-                Assert.Equal(Max(a["caliber"].ToString()), (int)a["reloads"]);
+                Assert.Equal(a["type"]?.ToString() == "38spl" ? 12 : Max(a["caliber"].ToString()), (int)a["reloads"]);   // v0.6: the .38 Special case family wears on its own
             }
         }
 
```

### 6d. Case and primer hookups (summary of what the patch above does)

- `ammo-types.js`: `CASING` gains `3030: casing-3030`, `3006: casing-3006`, `357: casing-357`; new `CASING_BY_KEY = { '38spl': 'casing-38spl' }`; `allItems()` picks the casing of an item from its load's `caseKey`; `rimfire` loads get `attributes.ammo.rimfire = true` and no casing; `reloads` come from the case family.
- `gen-handloading.js`: `BATCH` merges the module's; `CASING_CALS` gains the case families; reload recipes use the load's case key (case item, split, batch, maxReloads); primer per case from the case data: **.30-30 and .30-06 `primer-largerifle`, .357 and .38 Special `primer` (small pistol), 12 ga birdshot `primer-shotshell`**;
  `ROW3` gets `tip` and `38spl`, `ROW3_SHELL` gets `bird` (two wad cells, the wad quantity is divided over them); the case item attribute `casing.ammo` of the .38 family is `ammo-357-38spl`; lang names come out as "<Tier> .38 Special Cases" etc.
- `ballistics-data.js` `build()`: rimfire calibers have `caseReloadable: false` and an empty `reloadableLoads`.
- No C# change for cases: `CasingRecovery` already reads `attributes.ammo.casing`.

## 7. Uncertain items (read these)

1. **Powder charges** are not from fetched manual pages (see section 1). The rifle and .357 charges are mid-ranges of numbers quoted in search snippets (Hodgdon / Speer / Hornady / Barnes / Sierra); .30-30 160 gr FTX, .30-06 180 gr (IMR 4350 55.0), .30-06 AP, .38 Special (Unique 3.8) and the .22 LR (1.2 gr) are estimates; the 12 ga 19.0 gr is the top of a recalled 17 to 19 gr range, chosen because the whole-unit rounding of the reload recipe fails below 18.9 gr at wear tier 2.
2. **Test barrels.** CCI states none (a retailer Q&A says 16 in for the 1235 fps Mini-Mag; 24 in is assumed: a 4 % difference, and it keeps the .22 subsonic round subsonic at 320 m/s in the 24 in Marlin). Federal's page says "4-V" (4 in vented) for the .357 and .38. Federal 3006B lists no barrel (24 in assumed). The 12 ga barrel is the same 30 in assumption as the other shells.
3. **`velPerMm`** (.22 0.07, .30-30 and .30-06 0.28, .357 0.15) is an estimate in line with the existing calibers (7.62x51 0.28, 9mm 0.14); no published per-inch data was fetched.
4. **.357 125 gr JHP** is `est`: 1440 fps / 575 ft-lbf are from a Federal table seen only as a search snippet, the BC 0.13 from a retailer. **M2 AP**: 165.7 gr / 2715 fps from a collector reference table (other sources 163 to 168 gr), BC 0.40 is an estimate.
5. **Birdshot**: the 394 pellets are from retailer listings (the standard 350 per ounce agrees); the energy "1350 ft-lbf" some retailers print for the shell does not fit 394 pellets of 3.97 ft-lbf (1570) and was rejected. The wound-factor scale (0.06) and the body thickness of a deer (0.30 m) are gameplay calibrations; the hare floor (0.12 m) is the existing `BodyDepth` minimum. **Verify the deer's and hare's real selection boxes in game** (`/mahit` or a shot at each from 10 / 20 / 30 m): if a deer's body depth is 0.4 m the wound factor at 20 m falls from 0.31 to 0.23 (damage 21 % to 16 %).
6. **Winchester Model 21**: the weight and the exact standard chokes were not obtainable (Wikipedia / Chuck Hawks do not list them; an auction listing says modified / full for a standard grade); `patternInPerYd` 0.65 is the average of modified 0.75 and a full estimate 0.55. **Marlin 39A date**: sources say 1938 or 1939; the 19-round tube is from Wikipedia, the Gun Digest page was not readable. **S&W**: the barrel (5 in) is a choice among the 3.5 to 8 3/8 in offered.
7. The **Thompson cyclic rate** is 600 to 725 rpm in the sources; 650 is mid-range. The article text on the "vertical foregrip" conflicted (the M1928 had it, the M1 / M1A1 did not); the contract says vertical foregrip for the M1928A1, kept.
8. **Gun damage numbers** are derived from the energy formula against the existing roster plus a role factor; the in-game shots-to-kill (hare, deer, wolf) should be checked with the v0.6 small-wins page. The standard .30-30 and .357 loads are soft points but kept `fmj` construction so the gun's damage number is what the player gets; only the 180 gr .30-06 uses `sp` (x1.15).
9. The proposal gives **`reload` for the revolver per round** (0.5 s) plus open / eject / close times in a note, and for the break action 0.6 s per shell; how phase 2 animates and times these is its call. The Garand's partial-clip rule is also a phase-2 decision (noted in the proposal).
10. **gen-guide.js and the handbook** were exercised only through `gen.js`'s own call (it ran); I did not read or run the page 18 ballistics tables for the new loads. **validate-refs** needs the textures `tip-ftx`, `tip-lead`, `shell-bird` (texgen JOBS lines) and the new shapes; **merge-transforms** needs transforms for the new item shapes: both belong to the art phase.
