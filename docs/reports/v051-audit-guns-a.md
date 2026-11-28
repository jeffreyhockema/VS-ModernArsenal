# Visual audit: 14 original guns (branch v051-integration)

> Part of the 0.510 asset audit ([v051-asset-audit.md](v051-asset-audit.md)). Captures and crops named below are under [img/v051-audit/guns-a/](img/v051-audit/guns-a/) as JPG; raw captures were not kept. Sound spectrograms were not kept.

Evidence = shots/ (1600x900, FOV 70). Sheets in `sheets/` (JPG): ads_a / ads_b (ADS per gun), hip_long_a / hip_long_b (hip, full frame), hip_pistols_smgs_crop, tpside_all, ground_all, hotbar, light_cave_night, ads_m4a1, ads_r870, ads_m249, ads_scarh.
Limits: I read the shot sheets plus shape JSON element names/coords; no emulator run. Rusted/camo variants are NOT in the shot set, so they are not judged visually (static audit rust-camo.csv; deagle missing 6 camo atlases stands). Ground shots are taken from ~6 m so each gun is a 20-60 px smudge: ground / TP-front judged for silhouette/scale only.

## 1. Ranked problem table

| # | Asset | View | Problem | Evidence | Sev | Fix (generator) |
|---|---|---|---|---|---|---|
| 1 | M4A1 | ADS (+hip) | BUIS rear housing is a ~170x270 px black slab with a ~25 px peep window filling the screen centre; sight_rear_L/R (x10..10.5, y8.6..9.35) + sight_rear_low/top + sight_rear_base (1.1 u wide) read as one solid block even after the triage thinning. At hip it is an oversized black cube at the rear. | m4a1_ads, img/v051-audit/guns-a/ads_m4a1.jpg, hip_long_a | 7 | Fold at ADS via `foldWithOptic` (config/viewmodel.json guns.m4a1) leaving a ghost ring, or thin: base 0.9 wide, ears z7.7..7.8 / 8.2..8.3, low/top 0.15 thick. gen-a.js M4A1 |
| 2 | SCAR-H | ADS / hip | Rail ribs now 0.25 u @ 0.5 pitch (fix applied) but from behind at ADS they stack into a tan/black stepped pyramid filling the lower half of the view; no real rear aperture, only a thin post at the top. Hip: tan upper is one flat plank with a regular tooth edge. | scarh_ads, img/v051-audit/guns-a/ads_scarh.jpg, scarh_hip | 6 | Lower ribs (y 7.75..8.0 to 7.75..7.9), drop alternate ribs at the rear 6 u; give rail_rear_sight (8.75..9.75, y7.75..8.5) a notched flip leaf. gen-b.js SCAR |
| 3 | M249 | ADS | Two giant dark pillars (carry_handle_post_rear 0.25x1.5 u, post_front) frame ~1/3 of the screen; handle bridges now (fixed) but at ADS it dominates. | m249_ads, img/v051-audit/guns-a/ads_m249.jpg | 6 | Fold/thin handle at ADS, posts 0.18 u. gen-b.js `carry_handle_*` |
| 4 | R870 | ADS / hip | ADS sight picture is the rear of the receiver (black/grey two-tone block ~130 px) over a brown stock wedge; front bead (x31.97..32.25) a few px; no rear sight, like aiming over a brick. Hip: receiver is a big flat black side, wood plain. | r870_ads, img/v051-audit/guns-a/ads_r870.jpg, r870_hip | 6 | Lower receiver top ~0.2 u at the rear, add notch element; receiver side decals (ejection port, trigger-plate pins still missing). gen-b.js R870 |
| 5 | M40A3 / Barrett | hip | Scope ocular from behind: black box (scope_ocular ~1.5 u) with a saturated blue lens rectangle split by a black vertical bar (overlap of scope_ocular_b/cap_b with scope_ocular_lens). Blue "sticker" look remains (lens issue improved, not gone). | barrett_hip, m40a3_hip, img/v051-audit/guns-a/hip_long_b.jpg | 6 | Lens texture to deep blue-green + 1 px rim; remove the bar overlap. gen-b.js scope_ocular_*; tools/texgen-misc.js lens |
| 6 | UMP45 | hip / ADS | Sight rebuilt (base 1.0 u, drum, 0.5 u ears: fixed) but ADS still a black upright block; receiver a flat dark slab with faint receiver_rib_L/R; top rail ribs read battlement-like at hip. | ump45_ads, ump45_hip, hip_long_a | 5 | Fold drum at ADS; side panel decal; rail 0.25/0.5 like SCAR. gen-a.js UMP45 |
| 7 | All long guns | hip | Stock and rear half are cut off at bottom-right; only ~60 % of the gun is visible, so stocks (M4/MP5/UMP/R870/M249) cannot be judged or recognised in FP. Pose, not modelling. | hip_long_a/b | 5 | config/viewmodel.json hip transforms |
| 8 | MP5/UMP/M4/AK/M249 | hip | Mixed texel density: decal atlas 6 px/u vs palette 2 px/u: receiver panel noise differs from handguard/body. | hip_long_a | 4 | gen-a.js `Gun.b()` pal density x2, plate() n=2 (triage A-global P2/P3 not applied) |
| 9 | Deagle / M9 | hip | Deagle flat bright slab with two cube-like rear-sight blocks (~2x1 u); M9 slide-rear light blocks slightly oversized. | hip_pistols_smgs_crop | 4 | Deagle sights 0.5 u thick + notch. gen-a.js deagle |
| 10 | MP5 | hip / ADS | Rear drum still a flat box; wide dark rectangle at ADS. | mp5_ads | 4 | Narrow drum 0.8 to 0.6 u. gen-a.js MP5 |
| 11 | SPAS-12 | hip | stock_hinge (x8.25..9, y6.75..8) still tallest rear object; shield top rib very bright. | spas12_hip | 4 | gunmetal on shield top. gen-b.js SPAS |
| 12 | M40A3 | hip | Olive stock flat with few flecks; light-grey cheek stripe too bright. | m40a3_hip | 4 | Darken stock_cheek, double flecks. gen-b.js |
| 13 | RPG-7 | hip | PGO-7 box dead-centre is slightly big; otherwise distinctive. | rpg7_hip | 3 | optic_body_b -10 %. gen-b.js |
| 14 | Icons | hotbar | Fixed vs triage: long guns fill the slot. MP5/UMP/M4 touch/crop the slot top by ~3 px. | img/v051-audit/guns-a/hotbar.jpg | 3 | GUI transform scale -5 % (derive-transforms) |
| 15 | All | ground | Tiny, pistols 8-12 px dots; no flicker. | img/v051-audit/guns-a/ground_all.jpg | 3 | groundTransform scale x1.3-1.5 for pistols |
| 16 | M249 / M4A1 | TP | Butt sinks into shoulder/torso in side view; otherwise scale right. | img/v051-audit/guns-a/tpside_all.jpg | 3 | tp pose offsets |
| 17 | All | cave/night | Lighting response correct; no self-lit parts, no z-fight seen. | img/v051-audit/guns-a/light_cave_night.jpg | 2 | none |
| 18 | AK-47 | all | Best of the set. | ak47_hip/ads | 2 | none |

## 2. art-triage.md items on these guns

| Item | Status |
|---|---|
| UMP45 rear sight slab | mostly fixed; black upright at ADS remains (#6). Mag shortened, single stock strut: fixed |
| UMP45 flat receiver | partly fixed (ribs), still flat |
| SCAR-H rail battlements | fixed in model; pyramid at ADS (#2). Charging handle small: fixed. Stock: upper_front split added, still flat tan |
| M4A1 3-box stock | fixed (stock_body + belly rz18) |
| M4A1 BUIS block | still present (#1) |
| R870 stair stock | fixed. Ejection port/pins: still missing |
| M40A3 rubber grip / slab | grip fixed (palm swell); stock still flat |
| SPAS-12 hinge/hook | hinge fixed; hook partly |
| M249 open handle | fixed (bridge); stock partly |
| MP5 drum | partly fixed |
| Barrett cyan sliver | mostly fixed; blue lens/bar remain (#5) |
| RPG-7, M9, Deagle, M1911 | unchanged, fine |
| AK-47 rib plank | fixed |
| Lens texture | better, still saturated |
| Long-gun icons | fixed |
| A-gun texel density | still present (#8), not worse |
| Rust/camo | unverified (no shots) |

## 3. Grades

M1911 A-, M9 B+, Deagle B, MP5 B, UMP45 B-, M4A1 B-, AK-47 A-, SCAR-H B-, R870 B-, SPAS-12 B, M40A3 B, Barrett B, M249 B, RPG-7 B+.
