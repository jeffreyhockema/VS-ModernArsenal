# 0.510 asset audit: every model, texture and sound, ranked, with the fix batches

Date: 2026-11-27, branch `v051-integration` (2d3b01b). Read-only audit; the fixes run in the batches of section 3.

## Method

- **In-game evidence**: one AutoShot round on the real client (VS 1.22.7, 1600x900, FOV 70, noon): 506 captures. Every gun was shot at the hip and in ADS, with its attachment sets, in third person (side and front), on the ground and in the hotbar, plus cave and night lighting. All ammo, cases, primers, handloading tools, attachments, parts, gear, grenades and blocks were shot in the hotbar, in hand (first and third person) and on the ground, and the placed blocks and the dummy were shot as well. The M79 was missing from the shot list; it was judged in the emulators only.
- **Static scan**: texel density per face, UV stretch, texture statistics (flat, noisy, unused, duplicate), z-fights, connectivity, GUI icon fill, and rust and camo coverage, using the existing validators plus new measuring scripts.
- **Sound measurement**: all 209 `.ogg` were measured with ffmpeg: EBU R128, peaks, clipping, cut-offs, spectra, and correlation between variants. There was no listening, so items marked *(ear)* need an ear check.
- **Area reviews**: six reviewers (sonnet) covered six areas, and the lead spot-checked the highest-ranked claims against the captures. One claim was downgraded. The items review rated "non-gun items invisible in first person" at 7, but that is a known harness limitation (see `v05-gunparts.md`); the emulator shows them bottom right like vanilla items. It is now rated 3, verify in a real session.

The full per-area reports, with evidence and every row, are:
- [v051-audit-guns-a.md](v051-audit-guns-a.md): the 14 original guns.
- [v051-audit-guns-b.md](v051-audit-guns-b.md): the 1915+ pack and the M79.
- [v051-audit-items.md](v051-audit-items.md): attachments, ammo, cases, handloading, parts, grenades and gear.
- [v051-audit-world.md](v051-audit-world.md): blocks, entities, GUI, arms, camo, rust and gore.
- [v051-audit-static.md](v051-audit-static.md): measurements.
- [v051-audit-sounds.md](v051-audit-sounds.md): sounds.

The images are in [img/v051-audit/](img/v051-audit/).

## 1. Verdict

- **Clean.** Nothing is technically broken. No z-fights, no missing textures, no UVs outside their texture, no clipped audio, and the loudness ladder of the gunshots is right.
- **Original guns are solid.** The 14 original guns grade B- to A-, and most items from [art-triage.md](art-triage.md) were fixed.
- **The starter gun is the weakest gun.** The 1915+ pack, the **Marlin 39A starter** above all, is now the weakest part of the mod. Its proportions are right, but:
  - its ADS sight picture is a navy lump under a wooden wedge, with a black glove slab beside it;
  - the glove is a dark mass at the hip;
  - the walnut has black blotches;
  - the blued steel reads as toy navy.

  Every new survival player sees this gun first.
- **Other recurring weaknesses:**
  - ADS sight pictures of the original guns (oversized rear sights and carry handles);
  - optic lenses;
  - item families that cannot be told apart: primers, case dies, case sizes, some ammo trays;
  - inconsistent finishes;
  - unlevelled gore, grenade and bayonet sounds.

Grades:

| Group | Grades |
|---|---|
| Original 14 | M1911 A-, AK-47 A-; M9 B+, RPG-7 B+; Deagle, MP5, SPAS-12, M40A3, Barrett, M249 B; UMP45, M4A1, SCAR-H, R870 B- |
| 1915+ pack | Win 21 B+; Garand, BAR, Thompson, M79 (emulator) B-; Model 70 C; **Marlin 39A C-**, Marlin 336 C-; S&W 27 D+ |

## 2. Ranked list (merged and de-duplicated)

Severity 10 means broken; 7-8 obvious to any player; 5-6 noticed by an attentive player; 3-4 polish. Priority: **P1** fix now (severity 6 and up, or the starter gun), **P2** fix in this round (severity 4-5), **P3** backlog (a batch takes these only when they are cheap). The batch letters refer to section 3.

### P1

| # | Asset | Problem | Sev | Batch |
|---|---|---|---|---|
| 1 | Marlin 39A (starter), Marlin 336, Model 70: ADS | Rear sight is a solid navy lump (notch 0.08 u). The bead sits on top of it, not in the notch. The stock comb wedge fills the lower 55 % of the frame. A black glove slab covers 35-70 %. The Model 70 has grey squares in the sight line. | 7 | A |
| 2 | M4A1: ADS (and hip) | BUIS rear housing is a 170x270 px black slab with a tiny peep. | 7 | B |
| 3 | Marlin 39A, 336: hip | Right glove seen from behind is a spiky dark mass, about 25 % of the lower right. | 6 | A |
| 4 | Marlins, Model 70: wood | 2 px/u walnut knots render as black 8x8 screen-pixel holes; the grain restarts on every slab. | 6 | D |
| 5 | S&W 27 | Near-black gunmetal; the barrel points straight up at the hip, so frame, cylinder and hand merge into one mass. | 6 | A (pose), D (material) |
| 6 | Pack guns at the gunsmith bench | The bench offers and charges a finish that never shows. The pack guns have no camo by design (ModDB: finishes are for modern guns), so the bench must refuse it. | 6 | D (code) |
| 7 | Camo on AK-47, M4A1, M9, UMP45, M79 | Desert, arctic and cerakote repaint only wood and polymer; the receiver, slide and barrel stay factory. The Deagle has no atlas in 6 of 8 finishes. The big guns repaint fully. | 6 | D |
| 8 | SCAR-H: ADS | Rail ribs stack into a stepped pyramid over the lower half; there is no rear aperture. | 6 | B |
| 9 | M249: ADS | Carry-handle posts are two dark pillars framing a third of the screen. | 6 | B |
| 10 | R870: ADS | You aim over the black receiver rear on a brown wedge; the front bead is a few px, there is no rear reference, and the receiver side is flat. | 6 | B |
| 11 | Optic lenses (red dot, ACOG, scope, lens part) and the Barrett / M40A3 integral scopes | Lens is a black square with one diagonal highlight (the triage "sticker" in another form). The ocular reads as a black box with a saturated blue bar. | 6 | C (lens texture, attachments), B (integral scope geometry) |
| 12 | Primers (6 types) | One icon and one model for all six. | 6 | C |
| 13 | Cases | Icons are auto-fitted, so a .22 case looks as big as a 9 mm and a .50 BMG as small as a 5.56. Once-fired vs worn tint barely differs. | 6 | C, then G (icon scale) |
| 14 | Red dot, attachments in general | The red dot is as tall as the AK receiver and blocks ADS. The scope is wider than its mount. Red dot, laser and extended mag look alike (near-black) as icons. | 6 | C |
| 15 | Fire sounds built from the 1911 `A_34P` clip (`m1911-fire3`, `deagle-fire3`, `thompson-fire1/3`, `ump45-fire3`, `sw27-fire1/3`) | Crack, then about 50 ms of silence, then a "whoomp": a double bang on full auto. | 6 | F |
| 16 | Gore, grenade-handling and bayonet sounds | Never levelled: gib-splat, headshot-burst and steel-ding play at about Barrett level; pin, bounce and throw are 5-8 LU above other handling; the bayonet swish is louder than an M4A1 shot. Verify against call-site volumes. | 6 | F |

### P2

| # | Asset | Problem | Sev | Batch |
|---|---|---|---|---|
| 17 | Blued steel (Marlins, Model 70, Win 21) | Flat saturated navy `#343a46` (sd 2.1): toy-like next to the older guns. `polymer-black`, `shell-red` and `gunmetal` are also near-flat. | 5 | D |
| 18 | Marlin 39A and S&W 27 reload | Frames look identical: no round enters the tube, no cylinder swing-out (verify the clip actually plays in the harness). | 5 | A |
| 19 | Rust | Pack guns: wood turns ghost grey-beige and the receiver panels stay factory navy. Original guns: Barrett, M4A1, MP5 and M1911 are heavy orange while SPAS-12, RPG-7 and SCAR-H look factory. | 5 | D |
| 20 | First-person forearm | Sleeve is a flat tan slab; the wrist steps abruptly (fore_wrist 1.32 / gauntlet 1.56 / hand_wrist 1.06 u). | 5 | E |
| 21 | UMP45 | Black upright block at ADS, flat receiver, rail ribs read as battlements at the hip. | 5 | B |
| 22 | Case dies (12) | All look the same, the early .22 die included. | 5 | C |
| 23 | Ammo trays | .357 and .38 share a tray, 9 mm and 9 mm HP share one, rifle trays are near-identical olives, and the label strip is an empty white bar. | 5 | C |
| 24 | Laser icon | Reads as a black vented box. | 5 | C |
| 25 | Rocket icon; frag grenade in first person | Rocket is a 44x6 px sliver; the frag fills a third of the screen height. | 5 | G |
| 26 | M249 fire; grenade throw | M249: one dull source (energy under 3.1 kHz), quieter than the M4A1 on the same round *(ear)*. Grenade throw is a sub-bass rumble, not a whoosh. | 5 | F |
| 27 | Marlins: receiver | Ejection port is a white/black checkerboard; light-grey rectangles look like unpainted placeholders. | 4 | A |
| 28 | Pack: floating or odd parts | BAR `mag_release` and `swivel_front`; Thompson `charging_handle`; Model 70 `front_sight_hood` and grey cubes; Garand "+" knobs (0.10-0.15 u gaps). | 4 | A |
| 29 | Temporal Rust; desert, arctic and cerakote on big guns | Rustred reads as dye, with cyan flecks on wood. Flat single colours; SCAR-H desert equals its factory tan. | 4 | D |
| 30 | Scope overlays | 1 px hairline and mil-dots at 1600x900, washed grey interior; the hotbar and range label are drawn over the black mask. | 4 | D |
| 31 | M192 tripod | Spindly 0.4 u legs, flat charcoal; cradle `te_adapter` is an inverted box. | 4 | E |
| 32 | Sound variety and wiring | Near-duplicate fire1/fire2 takes on 6 guns. R870 and SPAS-12 eject brass `casing` instead of `hull-eject`. `revolver-cock` is unused (hammer silent). `dryfire`, `firemode` and `jam` have one variant and no pitch jitter. M79 is low-passed at 1.2 kHz. `tinnitus` is louder than explosions. Handling crest factors are inconsistent. | 4 | F |
| 33 | Ground drops | Pistols and pack guns are 1-12 px dots on the ground. | 4 | G |
| 34 | Gun parts | Iron and steel variants are identical. Foregrip rings and the extended mag are still blocky. | 4 | C |
| 35 | Older guns: texel density | Detail atlas is 6-12 px/u against 2 px/u on palette faces (the triage "A-global" fix was never applied). | 4 | B (only if cheap; else P3) |
| 36 | Cover and banner (`docs/cover`) | Huge cropped black SMG with an unlit arm. | 4 | Release (ModDB pipeline), not this round |

### P3 (backlog)

Each batch takes the rows in its own files when they are cheap.

- **Batch C:** bench front band and `peg_bar` 37x UV stretch; gunkit mat 33x stretch; ammo `label_strip` stretch; red dot `battery_cap` gap; flash grenade white eyelets; unused `case-hardened.png`, `lensclear.png`, `reddotlens.png` (C may use them for the lens).
- **Batch E:** steel-target rust in square blotches; dummy burlap still a 2-tone checker; the gun rack is a plain board with an unused `felt.png` (rack evidence is not fresh: the capture scene broke); `grenade40` entity is tiny; scorch decals are fuzzy.
- **Batch D:** slot-muzzle and slot-optic icons are indistinct.
- **Batch B:**
  - Deagle and M9 rear sights are cubes.
  - The MP5 drum is a box.
  - The SPAS-12 hinge is bright.
  - The M40A3 cheek stripe.
  - M249 and M4A1 butts sink into the torso in third person.
- **Batch A:** Win 21 wood is more orange than the other walnut; the lever-gun icons look near-identical.
- **Batch G:** MP5, UMP45 and M4A1 icons crop about 3 px at the top; blackpowder, casedie and reloadingpress icons sit about 4 px low.
- **Batch F:** single-variant flashbang and bench sounds; same-source reuse across guns; remote reload sound for the BAR (belt) and Barrett (bolt); `marlin39a` `soundRange` 56 > M1911 48; the 1915+ pack fire sounds were never auditioned *(ear)*.
- **Not a defect, by design:** long guns at the hip show only the front 60 % (FPS convention); stocks are judged in third person and on the icon.

## 3. Batches (parallel, each in its own worktree, no shared source files)

Worktrees are at `~Projects\VS Arsenal-v051\art-<x>`, on branch `v051-art-<x>` from `v051-integration`.

| Batch | Model | Owns (edit only these) | Rows |
|---|---|---|---|
| **A pack** | opus (3D, view model, hands) | `tools/modelgen/gen-v06g.js`, `tools/modelgen/v06g-parts.json`, `tools/shapepreview/v06g-viewmodel-seed.js`, `tools/shapepreview/v06g-mech-clips.js`, `config/viewmodel.json` keys `guns.{marlin39a,marlin336,model70,garand,bar,thompson,win21,sw27}` | 1, 3, 5 pose, 18, 27, 28, P3-A |
| **B original guns** | sonnet | `tools/modelgen/gen-a.js`, `gen-b.js` (+ additive `lib.js`), `config/viewmodel.json` keys of the 14 original guns | 2, 8, 9, 10, 11 integral scopes, 21, 35, P3-B |
| **C items** | sonnet | `tools/modelgen-misc.js`, `tools/texgen-misc.js`, `tools/texgen/ammo-types.js`, the shape/texture parts of `tools/datagen/gen-handloading.js`, `tools/modelgen-bayonet.js` | 11 lens, 12, 13 models/tints, 14, 22, 23, 24, 34, P3-C |
| **D materials and finishes** | sonnet | `tools/texgen/gen.js` (palette tiles, `genScope`, `genSlot`), `tools/texgen/gen-v06g.js`, `tools/texgen/camo*.js`, `config/camo.json`, `tools/texgen/rust.js`, `src/Gunsmith/**` (finish gating only), scope-overlay HUD code | 4, 5 material, 6, 7, 17, 19, 29, 30, P3-D |
| **E world** | sonnet | `tools/modelgen/gen-arms.js`, `tools/texgen/arms.js`, `tools/datagen/gen-v06-tripod.js`, `tools/modelgen-rack.js`, `tools/testmenu/gen-dummy.js`, `tools/gore/gen-targets.js`, `tools/gore/gen-decals.js` (scorch only), the `grenade40` entity shape | 20, 31, P3-E |
| **F sounds** | sonnet | `tools/soundsrc/**`, `tools/soundgen/**`, `tools/gore/gen-sounds.js`, `tools/ballistics/gen-*sounds.js`, `sounds/**`, sound wiring in `src/Firearms/**/FirearmEffects.cs` and sound fields in the generators | 15, 16, 26, 32, P3-F |
| **G transforms** (phase 2, after the merge) | sonnet | `tools/shapepreview/derive-transforms.js` MISC, ground and GUI rows | 13 icon scale, 25, 33, P3-G |

Rules for every batch:
- `config/viewmodel.json` is shared by A and B. Edit only your own guns' keys with targeted edits.
- Generated files (item JSON, anchors, transforms, `en.json`) may conflict at merge. The lead resolves them by re-running the full chain (it is a fixed point, `v06p-integration.md`).
- Each batch must pass `zfight.js` (0) and `conn.js` (one component per gun), keep the view-model moving-part element names (art-triage.md section 3), and pass the validators, build and tests.
- In-game checks use AutoShot with the lock `%TEMP%\ma-autoshot.lock`, at most two rounds per batch; the emulators come first.
- Each batch writes `docs/reports/v051-art-<x>.md` with before/after sheets in `docs/reports/img/v051-art-<x>/`.
