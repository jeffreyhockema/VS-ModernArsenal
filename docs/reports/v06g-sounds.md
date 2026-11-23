# v06g sounds: gun pack "1915+" (SOUNDS agent)

Branch `v06g-sounds`. 45 new mono 44.1 kHz Ogg Vorbis q5 files in `ModernArsenal/assets/modernarsenal/sounds/weapon/`, all built through
the existing pipeline (`tools/soundsrc/process.js`, new sources at the end of `sources.js`, new recipes at the end of `recipes.js`, both
under a `v06g gun pack` comment). All masters are at the pipeline's normal peak (shots -1 dBFS, mechanics -6, hulls -9). Nothing in
`loudness.js` or any other forbidden file was edited; README.md was rewritten by `--docs` and reverted (see Splice).
No sound was judged by ear: choices rest on onsets (`onsets.js`), 5-30 ms envelopes and ebur128 numbers. The mechanical clips in
particular (which event is which inside a longer recording) are inferred from the envelope and the recording titles, not heard.

## Files, sources, clips, licences

Library = The Free Firearm Sound Library (OGA, CC0), "Prepared SFX Library/<gun>/<file>.wav". Offsets are the detected onset; the
processor starts 20 ms before it and trims to about 2 ms. `r` = playback rate (pitch), `hp` = high-pass Hz, `g` = layer gain.

| Output | Sources and onset (s) | Processing |
|---|---|---|
| `marlin39a-fire1..3` | Ruger Single Six S_14P 0.663 / S_11P 4.909, Ruger Mark III R_35P 0.479 | hp 220-250, r 1.05-1.12, max 0.45 s, fade 0.18 |
| `win21-fire1..3` | Mossberg 190 N_30P 1.696 / 4.959, N_26P 0.783 + Model 12 K_22P 0.838 / 7.443, K_17P 0.903 (g 0.6, r 0.88-0.9) | hp 40, bass +4 dB @90, max 1.8 s, fade 0.8 |
| `sw27-fire1..3` | S&W 642 (.38 Spl) V_27P 0.803 / 6.216, V_22P 0.668 (r 0.93-0.97) + 1911 A_34P 1.541 / A_42P 0.938 / A_34P 6.655 (g 0.45, hp 120, r 1.1) | hp 45, bass +3 @120, max 1.0 s, fade 0.45 |
| `model70-fire1..3` | Springfield 1917 (.30-06) B_24P 1.307 / 6.730, B_16P 0.604 | hp 40, max 1.5, fade 0.7 |
| `marlin336-fire1..3` | Marlin 336 (.30-30) I_22P 0.738 / 6.999, I_17P 0.599 | hp 50, max 1.2, fade 0.5 |
| `garand-fire1..3` | Arisaka (labelled .30-06 in the library) E_25P 0.524 / 4.026, E_18P 4.485 | hp 50, max 1.3, fade 0.55 |
| `bar-fire1..3` | Tikka T3 (.30-06) W_29P 0.574 / 5.662, W_24P 5.373 + Arisaka E_25P 0.524 / 4.026, E_18P 4.485 (g 0.5) | hp 70, 1.0 s read, max 0.65, fade 0.22 (tight for full auto) |
| `thompson-fire1..3` | 1911 A_34P 6.655 / A_42P 4.999 / A_34P 1.541 (r 0.93-0.96) + PPSh P_30P 11.419 / 15.086, P_32P 4.440 (g 0.4, hp 90) | hp 60, bass +2 @100, max 0.6, fade 0.22 |
| `lever-open` | Freesound 698492 smill.and.welson "Marlin 1894 Lever Open Empty (2)" (CC BY 4.0) 0-0.26 + 523402 C-V "Lever action cocking 2" (CC0) 0.30-0.52 g 0.5 | peak -6 |
| `lever-close` | 698487 smill.and.welson "Marlin 1894 Lever Close (2)" (CC BY 4.0) 0-0.28 + 523402 0.70-0.92 g 0.5 | peak -6 |
| `lever-cycle` | the open layers, then the close layers delayed 0.26 s | peak -6, 0.6 s |
| `round-insert1..3` | 706980 JesterWhoo ".30-30 reload" (CC0) 1.86 and 3.16 (r 1.03; a round through the loading gate); 431830 moosegravy "Loading bullets into Sauer 404 mag" (CC0) 2.78 | peak -6, 0.3 s |
| `break-open` | 52202 sentryx86 "Single Barreled Shotgun Loading" (CC0) 0.30-0.80 + 858556 smill.and.welson "Stoeger Coach Gun Break (2) Release" (CC BY 4.0) g 0.6 | peak -6, 0.5 s |
| `break-close` | 858557 smill.and.welson "Stoeger Coach Gun Break (3) Close" (CC BY 4.0) + 52202 3.58-3.93 g 0.6 | peak -6, 0.4 s |
| `hull-eject1/2` (new, optional) | 436070 rammbostein "12 Gauge Shell drop" 1.56 (CC0); 773860 MrGungus "12 guage shotgun shell drop" 0.22 r 0.95 (CC0) | hp 300, peak -9 |
| `revolver-open` / `-close` | 177863 Dredile "Clean Revolver Reload" (CC0) 0.27-0.62 / 2.80-3.25 | peak -6 |
| `revolver-eject` | 693125 serøutōnin--deprivəd "22lr Revolver ejecting bullets from cylinder" (CC0) 0-1.3 | peak -6 |
| `revolver-cock` | 240698 ajoyce86 "Revolver Cocking" (CC0) 0.28-0.63 | peak -6 |
| `enbloc-insert` | 725399 "An M1 Garand being reloaded while empty; full sequence" (CC0) 3.15-3.60 (clip pushed in) + 5.55-6.15 at +0.5 s (bolt slams) | peak -6, 1.1 s |
| `enbloc-ping` | 725398 "An M1 Garand clip being ejected w/ ping" (CC0) 0-1.1, a real recording | peak -6 |
| `thompson-magout` / `-magin` (new) | 880305 "M1928 Mag Out (2)" 0.07-0.57 / 880302 "M1928 Mag In (3)" 0.40-1.0, smill.and.welson (CC BY 4.0), a real M1928 | peak -6 |

Licences: the Free Firearm library is CC0; Freesound items are CC0 except the 6 smill.and.welson clips, which are CC BY 4.0 (attribution is in
the regenerated CREDITS-SOUNDS.md). Every Freesound licence was read from the sound page at download time. The Freesound sources live outside
the repo in `%TEMP%\ma-v06g-sounddl\freesound\<id>.mp3` (override with `SOUNDDL_V06G`); `fetch.sh` has a new v06g block to re-download them.
The existing library is still read through `SOUNDDL`. `CREDITS-SOUNDS.md`, `docs/SOUNDS.md` and `docs/reports/sounds-sourced.md` are regenerated
and now list P29-P45. Previously existing sounds were not changed (git shows only new .ogg files).

## What I could not find, and the fallback
- Break-open: no real "barrels hinge open" recording. The Stoeger Coach Gun clips are tiny (the "Release" preview is 0.07 s), so
  open = a single-barrel break-action loading recording (CC0) plus that latch snap; close = the Coach Gun close plus the loading recording's close.
- Revolver: no S&W swing-out recording with an ejector rod. The CC0 "Clean Revolver Reload" (open and close) and a .22 revolver
  ejection are used. The ejection is a single-action revolver's rod, so it is lighter than a .357 would be.
- Marlin 39A (.22): no .22 lever rifle recording; the .22 revolver and pistol cracks are high-passed so they read as a small rifle crack.
- Model 70 / Garand / BAR have no dedicated .30-06 recording: Model 70 = Springfield 1917, Garand = Arisaka, BAR = Tikka + Arisaka, so the three differ
  from each other and from m40a3 / barrett.
- Not heard, uncertain: enbloc-insert's second clip (5.55 s) is assumed to be the bolt closing; the round-insert clips and the open/close
  positions inside the revolver recording are identified by envelope shape and title only.

## Levels measured (`loudness.js --measure`, max momentary LUFS of the untouched masters)
Shots: marlin39a -22.5/-22.1/-18.4, win21 -20.0/-20.1/-18.6, sw27 -20.2/-22.7/-16.5, model70 -20.6/-19.5/-19.7, marlin336 -21.2/-21.6/-19.6,
garand -20.4/-20.8/-19.8, bar -20.4/-19.9/-17.0, thompson -15.6/-22.0/-14.6. Mechanics -26..-32 except revolver-eject / -close / -cock (-20..-21)
and enbloc-ping / -insert (-13.9 / -19.0). Every master is at or above its proposed target (the pass only reduces; the max boost is 4 LU), so no
target is out of reach. thompson-fire1/3 and sw27-fire3 are short and dense; they will simply be cut more.

## Splice for phase 2

### loudness.js CLASSES
Insert before the generic `^weapon/(reload|magin|...` handling line (none of the regexes overlap an existing one).
Ladder reason: pistol (-28) < .357 magnum (-26.5, just under the deagle -26) < smg (-26) < rifle (-25) < BAR (-24) < Garand (-23.5) < Model 70 (-23)
< Win 21 double shotgun (-22.5, two barrels; the single-barrel shotguns are -23) < sniper (-22). A .22 rimfire is far below everything.
```js
  ['^weapon/marlin39a-fire', 'rimfire rifle', -34],      // .22 LR: much quieter than everything else
  ['^weapon/sw27-fire', 'magnum revolver', -26.5],       // .357 Mag: just below the deagle
  ['^weapon/thompson-fire', 'smg', -26],                 // .45 ACP SMG, same step as mp5/ump45
  ['^weapon/marlin336-fire', 'rifle', -25],              // .30-30: a rifle report slightly under the .30-06
  ['^weapon/bar-fire', 'automatic rifle', -24],          // .30-06 but tight for full auto
  ['^weapon/garand-fire', 'battle rifle .30-06', -23.5],
  ['^weapon/model70-fire', 'hunting rifle .30-06', -23],
  ['^weapon/win21-fire', 'double shotgun', -22.5],       // still under the m40a3 sniper (-22)
  ['^weapon/(lever|round-insert|break|revolver-(open|close|cock|eject)|enbloc|thompson-mag)', 'handling', -30],
  ['^weapon/hull-eject', 'casing', -34],
```
`enbloc` covers the insert and the ping (the ping is a bright metallic ring, so it must not be louder than other handling; -30 is the existing
handling target, -34 the existing casing target).

### Distant-gunshot class mapping (`tools/soundgen/gen-hearing.js` on v06-audio)
The script has three classes, not "boom": `distant-pistol` (pistol, SMG), `distant-rifle` (rifle, shotgun, LMG), `distant-heavy` (Barrett, RPG).
| Gun | Class |
|---|---|
| marlin39a, sw27, thompson | `distant-pistol` (a .22 is barely audible far away; if the audio stream has a range or a threshold, give the 39A a short one) |
| marlin336, model70, garand, bar, win21 | `distant-rifle` (shotguns join rifles, as r870/spas12 do) |
| none | `distant-heavy` |

### gen.js per-gun sound names
They match the contract: `weapon/<id>-fire` (resolves to fire1..3), `weapon/lever-open|close|cycle`, `weapon/round-insert`,
`weapon/break-open|close`, `weapon/revolver-open|close|eject|cock`, `weapon/enbloc-insert|ping`. Additions beyond the contract:
`weapon/hull-eject` (resolves to hull-eject1/2) and `weapon/thompson-magout` / `weapon/thompson-magin` (see below).

### README
`process.js --docs` rewrote the README sound-credits block and I reverted it (README is forbidden). The block needs regenerating in phase 2:
run `node tools/soundsrc/process.js marlin39a --docs` after the merge (any filter works, the docs cover all recipes) and keep the README diff.

## Which existing component sounds the three guns should use
- Thompson: reload with the new `thompson-magout` / `thompson-magin` (real M1928, clearly better); charge = existing `charge-smg` (the top
  cocking knob); dryfire and firemode as for the other SMGs. If nothing new is wanted: `magout-smg`, `magin-smg`, `charge-smg`.
- BAR: `magout-lmg`, `magin-lmg` (heavy box magazine), `charge-rifle` for the charging handle. No belt or lid sounds (it is not belt-fed).
- Model 70: `bolt-open`, `bolt-close`, `bolt-cycle` (the Mosin bolt recordings), plus the new `round-insert1..3` for loading the internal
  magazine; `dryfire` when empty.
- Other new guns, for reference: Marlin 39A / 336 `lever-open|close|cycle` + `round-insert`; Win 21 `break-open|close`, `hull-eject` (or `casing1..3`),
  `shell-insert1/2`; S&W .357 `revolver-open|close|eject|cock` + `round-insert`; Garand `enbloc-insert|ping` + `charge-rifle` for the op-rod.
