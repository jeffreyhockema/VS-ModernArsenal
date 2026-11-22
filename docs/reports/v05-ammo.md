# 0.5 ammo: real loads, real handloading, case wear

Branch `v05-ammo` (worktree MA-wt/ammo). Data contract: `brief-0.5-ballistics-contract.md` (loads.json).

## What changed
- **`tools/datagen/ballistics-data.js`**: the single source of truth for every load (33 loads, 8 calibers). It GENERATES
  `config/ballistics/loads.json` exactly per the contract schema (plus `powderUnitGr`, `metalBitGr`, per-caliber `primer`,
  `splitByTier`, `reloadableLoads`). gen.js runs it first (and `tools/release.ps1` has its own step before gen.js), so items, recipes,
  lang, tooltips and the guide all read the same data. The rocket is excluded (rocket-handled elsewhere, not a bullet).
- **`tools/datagen/ballistics-solver.js`**: small point-mass G1/G7 solver with the published drag tables, same retardation law as the spec
  (a = pi/8 rho v^2 Cd / BC_SI, rho 1.225, c 343, RK2). Used for the handbook drop tables. **Cross-check for the lead** after the merge:
  `node tools/datagen/ballistics-solver.js` prints v / drop / time of flight at 100..1000 m for five reference loads.
  `tools/datagen/test-ballistics.js` (release.ps1 step) pins it to published trajectory data: Federal GM308M2 175 gr MatchKing
  (2600 fps, G1 .505: 2427 / 2262 / 2102 / 1949 / 1803 fps at 100..500 yd) within 0.7 %, SIG 2024 data, Fiocchi, Winchester M855
  (2529 / 2285 fps at 200 / 300 yd) within 1 %, plus vacuum-limit and BC-scaling checks, pellet mass vs a soft-lead sphere, and spot
  checks of the energies.
- **New loads** (types added to `AmmoTypes.Order`, so saves and old item codes stay valid): 9mm 147 gr subsonic (`sub`), 5.56 55 gr
  M193 (`m193`) and 77 gr OTM (`match`), 7.62x51 175 gr M118LR (`match`), .45 ACP 230 gr +P (`plusp`), 12 ga #4 buck 27 x .24 in
  (`buck4`), 7.62x39 124 gr brass-cased (`brass`). Each has an item, tip texture (tools/texgen/ammo-types.js), lang name and
  one-line description, a unique fresh recipe, and traders sell 9mm subsonic, .45 +P and #4 buck (survival goods trader).
  Existing codes are untouched. Existing types were mapped to real loads (table below): standard 5.56 = M855 (G1 .344, tuned to
  Winchester's published retention), AP = M995, 7.62x51 = M80 / M993, .50 BMG = M33 / M2 AP / M8 API, hollow points = JHP or OTM.
- **7.62x39 steel case**: the standard (and AP, incendiary) 7.62x39 are steel-cased Berdan loads: no case is recovered
  (`attributes.ammo.casing` absent, `steelCase: true`), no reload recipe, and fresh crafting takes an iron or steel ingot as the case. The
  brass-cased FMJ and HP leave a normal brass case. The explanation is in the item description and the Handloading page.
- **Real handloading** (gen-handloading.js): per load a reload recipe per wear tier (100 recipes). Powder: the real charge in grains, **1
  blasting powder = 100 grains**, rounded to whole units (stated on the page); .50 BMG 225 gr vs 9mm 4.2 gr = 54x. Fresh crafting powder
  now follows the same rule (this makes fresh rifle ammo about 2 to 3x more powder than 0.4; see taste decisions). Lead is cast from
  `metalbit-lead` (1 bit = 150 gr = 1/20 of a 3000 gr ingot) following the bullet's lead mass; jackets take copper / brass bits, AP cores
  steel bits, incendiary rounds sulfur; shotshells take one flax wad per shell. Layout `CRX,PLM,<bullet row>` (row 3 differs per load,
  all layouts unique, checked by gen.js and the unit tests). **Primers**: six sizes (small pistol = the v0.4 `primer` code,
  small rifle, large pistol, large rifle, shotshell, .50 BMG), each with its own recipe (thicker cups = more bits, bigger charge = more
  compound, shotshell and .50 BMG brass only).
- **Case wear**: 3 tiers as item variants (`casing-<cal>` = once-fired, the v0.4 code, `-worn`, `-tired`; hulls likewise), with tarnished
  textures. A reload recipe takes one tier and outputs rounds with the stack attribute `casetier` (fresh ammo has none, so it still
  merges). `maxReloads`: pistol 10 / 10 / 8 (9mm, .45, .50 AE), rifle 5 / 5 / 6 (5.56, 7.62x39, 7.62x51), .50 BMG 10, 12 ga hulls 4.
  Tier lengths come from maxReloads (`CaseWear.TierLengths`, 30 / 40 / 30 %), each firing advances the case with probability 1/length,
  a tired case becomes scrap the same way, so on average a case lasts maxReloads reloads (unit test: 20,000 simulated cases within 7 %).
  The split chance on reload rises with tier (the yield falls: 9mm 29 / 27 / 24 of 30, 12 ga 9 / 8 / 6 of 10, 5.56 19 / 17 / 14 of 20).
  Mechanics: the gun stores the max tier of the rounds loaded (`ma:ltier`, set in TickReload, returned on a swap-out); CasingRecovery.OnShot
  takes the type and tier, so the v0.4 `CasingRecoveryChance` roll is unchanged and the wear roll comes after it.
- **Handbook**: new page "Modern Arsenal 13: Ballistics and loads" (per caliber, per load: weight, v0, energy, BC + model, drop at
  100 / 200 / 300 m from the JS solver), the Handloading page rewritten (wear tiers per caliber, primers, the conversion, recipes per load
  incl. the steel 7.62x39 explanation), the Ammunition page extended. Guide-link checker: 0 broken.
- **Tooltip**: one line on the ammo item, "<load name> · <v0> m/s · <energy> J", from the item attributes written by the generator (same data
  as loads.json), plus "Reloaded: <tier> case" only on reloaded stacks. The ballistics agent's own line, if any, loses on merge as asked.

## Load table (all values in tools/datagen/ballistics-data.js and loads.json)
`verified`: **web** = read from a manufacturer / reference page during this work; **memory** = published figure recalled from the cited
source, NOT re-fetched; **est** = estimate or stand-in.

| code | load | gr | v0 m/s | E J | BC | powder | verified | source |
|---|---|---|---|---|---|---|---|---|
| ammo-9mm | 124 gr FMJ | 124 | 351 | 494 | 0.15 G1 | 4.2 gr Hodgdon Titegroup | memory | Federal American Eagle AE9AP 124 gr FMJ, 1150 fps (4 in test barrel); G1 typical for a 124 gr round nose (Sierra / Hornady); NATO M882 is the same 124 gr class |
| ammo-9mm-hp | 124 gr JHP | 124 | 351 | 494 | 0.13 G1 | 4.4 gr Hodgdon Titegroup | est | Speer Gold Dot 124 gr JHP class (about 1150 fps from 4 in); BC estimated |
| ammo-9mm-ap | 5.3 g steel-core AP (7N21 class) | 82 | 410 | 447 | 0.14 G1 | 4 gr factory ball powder | memory | Russian 7N21 9x19mm AP, 5.3 g steel core, about 410 m/s (public reference data); BC estimated. Factory-only load, no handloading data |
| ammo-9mm-sub | 147 gr FMJ subsonic | 147 | 305 | 443 | 0.157 G1 | 3.6 gr Hodgdon Titegroup | web | Federal American Eagle 9mm 147 gr FMJ subsonic, 1000 fps from a 4 in barrel (retail listings of the Federal spec); G1 0.157 for a 147 gr FMJ (retail listing) |
| ammo-45acp | 230 gr FMJ | 230 | 253 | 477 | 0.195 G1 | 5 gr Hodgdon Titegroup | memory | US M1911 ball / SAAMI .45 ACP 230 gr, about 830 fps from a 5 in barrel; BC typical for a 230 gr round nose |
| ammo-45acp-hp | 230 gr JHP | 230 | 268 | 536 | 0.15 G1 | 5.2 gr Hodgdon Titegroup | memory | Federal HST 230 gr JHP, 880 fps (5 in); BC estimated |
| ammo-45acp-plusp | 230 gr FMJ +P | 230 | 290 | 625 | 0.195 G1 | 6.8 gr Alliant Unique | memory | Buffalo Bore .45 ACP +P 230 gr FMJ-FN class, about 950 fps (5 in); SAAMI +P maximum pressure 23,000 psi vs 21,000 psi standard |
| ammo-50ae | 300 gr FMJ | 300 | 427 | 1770 | 0.2 G1 | 20 gr Hodgdon H110 / Winchester 296 | est | Magnum Research .50 AE factory ratings (300 gr class, about 1400 fps from 6 in); BC estimated |
| ammo-50ae-hp | 300 gr JHP | 300 | 450 | 1965 | 0.18 G1 | 20.5 gr Hodgdon H110 / Winchester 296 | memory | Hornady .50 AE 300 gr XTP, about 1475 fps (6 in); BC estimated |
| ammo-50ae-ap | 300 gr steel-core AP (stand-in) | 300 | 412 | 1646 | 0.2 G1 | 19.5 gr Hodgdon H110 / Winchester 296 | est | No real .50 AE armour-piercing load is sold; stand-in modelled as the 300 gr FMJ with a hardened steel core |
| ammo-556 | 62 gr M855 FMJ-SS | 62 | 921 | 1702 | 0.344 G1 | 25 gr Hodgdon H335 | web | M855 / SS109: 62 gr, 3,020 fps at 78 ft from a 20 in barrel (public reference data; TM 43-0001-27 lists M855 ball). G1 0.344 reproduces the published Winchester M855 velocities (2,529 fps at 200 yd, 2,285 at 300 yd) within 1 %; the G7 0.151 quoted elsewhere under-predicts retention with the G7 table |
| ammo-556-m193 | 55 gr M193 FMJ | 55 | 965 | 1658 | 0.243 G1 | 26 gr Hodgdon H335 | web | M193: 55 gr, about 3,165 fps at 78 ft from a 20 in barrel, G1 0.243 (AR15.com ammo oracle / military spec; TM 43-0001-27) |
| ammo-556-match | 77 gr OTM (Mk 262) | 77 | 838 | 1753 | 0.19 G7 | 23.5 gr Hodgdon Varget | memory | Mk 262 Mod 1 / Sierra 77 gr MatchKing OTM, 2,750 fps (Black Hills spec), G7 about 0.19 (G1 0.372) |
| ammo-556-hp | 55 gr BTHP | 55 | 988 | 1738 | 0.25 G1 | 26 gr Hodgdon H335 | memory | Federal Premium .223 Rem 55 gr Sierra GameKing BTHP, 3,240 fps; BC estimated |
| ammo-556-ap | 52 gr M995 AP | 52 | 991 | 1653 | 0.2 G1 | 26 gr factory ball powder | est | M995 5.56 mm AP, tungsten-carbide core, black tip (Nammo: 12 mm RHA at 100 m); weight and velocity from public reference data, BC estimated. Factory-only load |
| ammo-556-inc | 55 gr incendiary (stand-in) | 55 | 965 | 1658 | 0.243 G1 | 26 gr Hodgdon H335 | est | No standard-issue 5.56 NATO incendiary exists; stand-in with M193 ballistics and a red-tip incendiary core |
| ammo-762x39 | 123 gr FMJ steel-cased (M43) | 123 | 710 | 2009 | 0.28 G1 | 26 gr factory (Berdan primed) | memory | Soviet M43 57-N-231 ball: 7.9 g steel-core bimetal bullet, about 710 m/s from the 415 mm AK barrel; steel case, Berdan primer |
| ammo-762x39-brass | 124 gr FMJ brass-cased | 124 | 716 | 2061 | 0.28 G1 | 26 gr Hodgdon H335 | memory | Sellier & Bellot 7.62x39 124 gr FMJ, brass case, Boxer primer, about 2,350 fps |
| ammo-762x39-hp | 123 gr JHP/SP brass-cased | 123 | 716 | 2045 | 0.27 G1 | 26 gr Hodgdon H335 | est | Brass-cased 7.62x39 soft / hollow point loads (Prvi Partizan, S&B, Hornady 123 gr class), about 2,350 fps; BC estimated |
| ammo-762x39-ap | 123 gr steel-core AP (BP) | 123 | 710 | 2009 | 0.28 G1 | 26 gr factory (Berdan primed) | est | 7.62x39 BP armour-piercing (hardened steel core) class, about 710 m/s; steel case. Component weights are class estimates |
| ammo-762x39-inc | 123 gr API (BZ) | 123 | 710 | 2009 | 0.27 G1 | 26 gr factory (Berdan primed) | est | 7.62x39 BZ armour-piercing incendiary class; steel case. Component weights are class estimates |
| ammo-762x51 | 147 gr M80 FMJ | 147 | 838 | 3346 | 0.393 G1 | 44 gr Hodgdon H4895 | memory | M80 ball: 147 gr, 2,750 fps from a 24 in barrel at 78 ft (TM 43-0001-27); G1 about 0.39 |
| ammo-762x51-match | 175 gr M118LR OTM | 175 | 793 | 3561 | 0.25 G7 | 42.5 gr Hodgdon Varget | web | M118LR = Sierra 175 gr MatchKing HPBT; Sierra trajectory chart at 2600 fps lists G1 0.485-0.505, G7 0.250 (retail listing) |
| ammo-762x51-hp | 168 gr BTHP | 168 | 808 | 3551 | 0.218 G7 | 43 gr Hodgdon Varget | memory | Federal Gold Medal Match 168 gr Sierra MatchKing BTHP, 2,650 fps (24 in); G7 about 0.218 (G1 0.462) |
| ammo-762x51-ap | 130 gr M993 AP | 130 | 914 | 3522 | 0.2 G1 | 45 gr factory ball powder | est | M993 7.62 mm AP, tungsten-carbide core, about 130 gr at about 3,000 fps (public reference data); BC estimated. Factory-only load |
| ammo-762x51-inc | 147 gr incendiary (stand-in) | 147 | 838 | 3346 | 0.38 G1 | 44 gr Hodgdon H4895 | est | No current NATO 7.62x51 incendiary is standard issue; stand-in with M80 ballistics and an incendiary core |
| ammo-12ga | 00 buckshot, 9 x .33 in | 486 | 404 | 2569 | pellet 0.057 G1 | 21 gr Hodgdon Longshot / Universal | memory | Federal Power-Shok 2 3/4 in 00 Buck, 9 pellets of .33 in, 1325 fps; pellet BC derived (sphere, G1 form factor 1.25) |
| ammo-12ga-buck4 | #4 buckshot, 27 x .24 in | 562 | 404 | 2970 | pellet 0.041 G1 | 21 gr Hodgdon Longshot / Universal | memory | Federal Power-Shok 2 3/4 in #4 Buck, 27 pellets of .24 in, 1325 fps; pellet BC derived |
| ammo-12ga-slug | 1 oz Foster slug | 437.5 | 488 | 3371 | 0.06 G1 | 22 gr Hodgdon Universal | memory | Federal Power-Shok rifled slug, 2 3/4 in, 1 oz (437.5 gr), about 1600 fps; Foster slug BC estimated |
| ammo-12ga-inc | Dragon's breath (stand-in) | 250 | 381 | 1176 | pellet 0.041 G1 | 20 gr Hodgdon Universal | est | Dragon's breath is zirconium-magnesium shot in a 12 gauge shell (novelty / test round); modelled as 12 light #4-size pellets at about 1250 fps |
| ammo-50bmg | 661 gr M33 ball | 661 | 887 | 16849 | 0.62 G1 | 225 gr Hodgdon H50BMG | web | Lake City M33 ball, 660-661 gr, 2,910 fps nominal from the 45 in M2HB barrel; Barrett lists 661 gr at 2,750 fps from 29 in (consistent with 0.12 m/s per mm); G1 about 0.62 |
| ammo-50bmg-ap | 707 gr M2 AP | 707 | 857 | 16804 | 0.66 G1 | 230 gr Hodgdon H50BMG | web | M2 AP: 706.7 gr (45.8 g), 2,810 fps (856 m/s) from a 45 in barrel (US military reference data); BC estimated |
| ammo-50bmg-inc | 625 gr M8 API (approx.) | 625 | 899 | 16373 | 0.6 G1 | 225 gr Hodgdon H50BMG | est | M8 armour-piercing incendiary (M2 AP plus incendiary tip), roughly 600-630 gr at about 2,900-3,000 fps; exact figures not verified |

Velocities are from the stated test barrel (`refBarrelMm`) with `velPerMm` per caliber (9mm .14, .45 .10, .50 AE .12, 5.56 .30, 7.62x39 .26,
7.62x51 .28, 12 ga .04, .50 BMG .12 m/s per mm; the .50 BMG number reproduces Barrett's 2750 fps from 29 in vs 2910 fps from 45 in).

## Verification
- Generators (gen.js chain, gen-rusted, gen-showcase, gen-guide, merge-lang), validate-json OK, validate-refs 0 errors, validate-completeness
  0 errors (worn / tired cases are allow-listed as fire-only), check-guide-links 0 broken, test-ballistics all pass.
- lang-coverage: English complete; the 8 other languages are missing the new keys (56) and 14 handbook keys whose English text changed
  (left to the lead, as agreed).
- dotnet test: 158 pass (new: CaseWearTests, recipes per tier carry `casetier`, yields fall with wear, powder within 30 % of the real charge,
  steel 7.62x39 non-reloadable, maxReloads by caliber, unique layouts).
- Build 0 warnings 0 errors; boot test `errors=0`.
- AutoShot (lock taken and released, `tools/shapepreview/autoshot/make-ammo-shotlist.js`; 8 shots): docs/screens/v05-ammo-*.jpg: new icons,
  cases and primers per tier, the Ballistics page, Handloading page, the 5.56 match handbook entry with the tooltip line, and the hotbar after
  firing 20 rounds loaded as tier 2: the recovered cases come back as 9 worn + 8 tired (log: `count` of casing-556-worn / -tired). A shotgun
  with once-fired rounds returned worn hulls (a 4-reload hull always leaves the once-fired tier after one firing).
  New harness commands: `/mashot stack <code> <count> [slot] [casetier]`, `/mashot tier <n>`.

## Shared files touched
gen.js (ammo + recipe parts, ballistics-data call, FRESH hand-off), ammo-types.js, gen-handloading.js (rewritten), gen-guide.js (ammo and
handloading pages, new page 18, extraSections), merge-transforms.js (casing tiers, primers), validate-completeness.js (allow-list),
release.ps1 (two steps), texgen/ammo-types.js, patches/traders.json (3 entries), C#: Handloading.cs (CaseWear), CasingRecovery.cs,
AmmoTypes.cs, AmmoUtil.cs, GunStackUtil.cs, ArsenalAttr.cs, MAItemAmmo.cs, FirearmServer.cs (4 small hunks: OnShot arguments, loaded tier in
TickReload x2, SwapOut), AutoShot.cs (2 test commands), tests/HandloadingTests.cs. Lang: docs/lang-keys-handloading.json, docs/lang-keys-guide.json
(generated). Not touched: flight code, ShotTracer, ShotResolver, barrel lengths.

## Known limits and notes for the lead
- 12 ga: loads.json has 9 pellets (contract); the guns still carry `pellets: 8` and the shot code does not read `pellets` from loads.json yet. #4 buck
  is currently "00 buck with damage x0.75 and spread x1.15"; the ballistics agent should read `pellets`, `pelletGr`, `pelletBc` from loads.json.
- Gameplay multipliers (`damageMult` etc.) of the new types are modest guesses and are superseded by energy scaling once the ballistics code lands.
- Unloading a reloaded magazine by hand through the Gunsmith bench returns the rounds without their tier (one-shot, minor).
- Wear tiers use item variants, so a tooltip of a recipe output shows no tier on the ammo in the handbook grid.
- The ammo tooltip itself could not be hovered in the harness; the handbook entry shows the same lines.
- Many powder charges / BCs are not independently verified (see the table): only rows marked web were read online during this work.

## Taste decisions the user may revisit
- Fresh crafting powder rose to the real-charge rule (5.56 24 rounds: 2 to 6 powder, 7.62x51: 3 to 6, 7.62x39: 2 to 6, .50 BMG: 3 to 12, 12 ga: 2 to 4, 9mm unchanged at 1).
  Revert by deleting the realPowder() call in gen.js.
- The conversion constants: 100 gr per blasting powder, 150 gr per metal bit.
- Standard 7.62x39 now needs an iron / steel ingot as case, not copper / brass.
- Primer sizes (6 items) instead of one, using the old `primer` code for the small pistol size.
