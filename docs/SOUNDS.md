# Modern Arsenal Sounds

The weapon, handling and explosion sounds are edited real recordings (CC0 / CC BY) produced by `tools/soundsrc/process.js` from the sources in `tools/soundsrc/sources.js` (download with `tools/soundsrc/fetch.sh`). Format: 44.1 kHz mono Ogg Vorbis (q5); gunshots/explosions peak -1 dBFS, mechanical sounds -6 dBFS, casings -9, hitmarker -8, rocket-loop -3, tinnitus as built by soundgen/gen.js; then `tools/soundsrc/loudness.js --apply` sets each class to its loudness target (gain plus limiter; see the Loudness section). Full attribution and per-file edits: `ModernArsenal/CREDITS-SOUNDS.md`.

The synthesized sounds are listed in the sections after the source packs (gore, bullet flight) and in `CREDITS-SOUNDS.md`; `tools/soundgen/gen-feedback.js` makes the headshot and kill-confirm tones, and `tools/soundgen/gen.js` (the old synthesizer) now only regenerates tinnitus; it refuses to overwrite sourced files unless `--overwrite-sourced` is passed.

## Loudness
Per-class targets (max momentary LUFS of one shot, mono) live in `tools/soundsrc/loudness.js`: pistol < SMG < rifle < shotgun < sniper < Barrett < RPG < explosion, suppressed shots at least 10 LU below their unsuppressed class, handling -30, UI -31; gore, bayonet, grenade handling, tinnitus and the rocket loop have their own classes (v051: effective call-site level = file LUFS + 20 log10(volume); impacts sit under the gunshot that causes them). **Gunfire is baked** (v052-gunfire, below): every fire, suppressed and distant file is its pre-bake class level (`pre`, the v051-loud ladder: .22 -24.5, pistol -23, rifle -22.5, shotgun -21.5, Barrett -20.5, RPG -15.5) plus the sound test's 300 %. Run `node tools/soundsrc/loudness.js --apply` after process.js (delete `tools/soundsrc/loudness-orig/` first if process.js rebuilt the files), `--check` to verify (release.ps1 does), `--restore` to undo, `--apply --stage1` to write the gunfire files at their pre-bake level only (they then equal the v051-loud files byte for byte). ffmpeg: miniconda's 4.3.1 build by full path when present (`MA_FFMPEG` overrides); the committed oggs are its encodes. Before/after table: docs/reports/ws-c.md, v051-loudness.md, v052-gunfire.md.

## Gunfire bake (v052-gunfire)
The user listened in the sound test and set all gunfire to 300 % (three identical voices at volume 1, +9.54 dB, summed in OpenAL). That is now the shipped level, baked into the files by `loudness.js` stage 2 from the pristine masters: stage 1 renders the old class level as float, stage 2 multiplies by 3 and runs a sample-accurate model of OpenAL Soft 1.23's output limiter (`tools/soundsrc/openal-limiter.js`: 1 ms look-ahead, 2 ms peak hold, infinite ratio, attack / release 20 / 200 ms scaled by the crest factor, automatic declipping; from `core/mastering.cpp` / `alc/alc.cpp` of 1.23.0), threshold lowered per file from -0.8 dBFS until the encode is <= -1 dBTP; one Vorbis encode. The limiter takes 6-11 dB off each crack, the body and tail keep the full +9.54 dB, so M rises 1-4 LU (the .22 and the M79, which kept more of the 300 %, have their `pre` lowered by 8 dB so the ladder holds: the .22 1.5 LU under the quietest pistol, the M79 level with the pistols). Suppressed and distant files ('follow' rows) rise exactly as much as their close class, so the suppressed gap (>= 10 LU) and the near-to-distant hand-over are kept. The set B experiment (`sounds/weapon/loud/`, `design-loud.js`, v052-loudset) was rejected on listening and removed.

| Class (CLASSES row) | pre-bake M | shipped M (avg) | | Class | pre-bake M | shipped M (avg) |
|---|---|---|---|---|---|---|
| .22 Marlin 39A | -32.5 (v051: -24.5) | **-23.0** | | M249 | -22.5 | **-18.9** |
| M1911, M9 | -23 | **-21.0** | | BAR, Lewis | -21.5 | **-17.3** |
| Desert Eagle | -22.5 | **-20.6** | | SCAR-H | -21.5 | **-19.8** |
| S&W Model 27 | -22.5 | **-21.5** | | Garand | -21.5 | **-19.1** |
| MP5, UMP45 | -23 | **-20.2** | | Model 70 | -21.5 | **-18.6** |
| Thompson | -23 | **-21.2** | | M40A3 | -21 | **-18.2** |
| M4A1, AK-47 | -22.5 | **-19.7** | | R870, SPAS-12 | -21.5 | **-18.6** |
| Marlin 336 | -22.5 | **-19.9** | | Winchester 21 | -21 | **-18.1** |
| M79 / M203 | -31 (v051: -23) | **-21.1** | | Barrett M82 | -20.5 | **-17.7** |
| RPG-7 launch | -15.5 | **-13.5** | | suppressed pistol / rifle | -34 / -33 | **-31.9 / -30.1** |
| distant pistol / rifle / heavy | -29.5 / -28 / -26 | **-27.5 / -25.1 / -23.4** | | SMLE (v052-303) | -21.5 | **-19.7** |
| Mosin-Nagant M91/30 (v053-54r) | -21.5 | **-19.6** | | SVD Dragunov (v053-54r) | -21 | **-18.5** |
| Mauser Kar98k (v053-mauser) | -28.5 | **-19.6** | | MG 42 (v0.700) | -21.5 | **-18.6** |
| Sawn-off Winchester 21 (v0.700) | -23 | **-18.0** | | TT-33 (v0.700) | -23 | **-20.3** |

A baked file keeps the spread the 300 % gave its variants (the third variants with long tails sit up to 4 LU over the first two), so `--check` tests each baked file between its pre level and pre + 9.54 dB and the row average within +-1 LU of its target. Per-file numbers, the 300 % path rendered offline and the hard-clip bracket: `node tools/soundsrc/gunfire-report.js`.

## Gunfire distance (v052-gunfire)
Every gunfire voice (own shot, other players' close shot, suppressed shot, distant layer, sound-test preview) is played by `SoundUtil.PlayGunfireAt` with explicit SoundParams instead of `PlaySoundAt(range)`: `Range` = the gun's sound range (so the engine's rolloff ln 100 / ln Range is unchanged), `ReferenceDistance` = the engine's old reference max(3, sqrt(Range) - 2) x 10/3, and the mod skips the voice beyond range x 10/3 (at most 640 blocks), as the engine skips a `PlaySoundAt` beyond its range. With the exponent-distance-clamped model that gives exactly gain_new(d) = gain_old(0.3 d): the level at 100 m is the old level at 30 m, at 33 m the old 10 m (`GunAcoustics.Curve`, unit-tested). The near-to-distant hand-over moves to 0.85 x range x 10/3, other players' close range is capped at 160 (was 128, so their sniper / Barrett / RPG shots now use the shooter's own curve), and the distant layer is trimmed per gun through its reference distance (`GunAcoustics.DistantTrims`: .22 -4.5 dB, M79 / M203 -4 dB, M9 -2 dB, RPG-7 +4.5 dB) so the hand-over step stays within 2 dB (`node tools/soundsrc/gunfire-curve.js --check`). Gameplay ranges are unchanged: `soundRange` stays the gun's number (packet values, the ballistic observer radius range + 32), `NoiseRadius` (creatures, the Backrooms noise event), ear ringing (6 m, by category) do not use the curve.

| Class (sound range) | full volume to | hand-over to distant | audible to |
|---|---|---|---|
| suppressed (16; subsonic 10) | 10 m | - (no distant layer) | 53 m (33 m) |
| .22 Marlin 39A (48) | 16 m | 136 m | 400 m |
| pistol (64) | 20 m | 181 m | 533 m |
| SMG, S&W 27, M79 / M203 (80) | 23 m | 227 m | 640 m |
| rifle, shotgun, LMG, battle, hunting (128) | 31 m | 363 m | 640 m |
| sniper, Barrett, RPG-7 (160) | 36 m | 453 m | 640 m |

## Replacing a sound
Edit its recipe in `tools/soundsrc/recipes.js` (source file, start time, pitch, filters) and rerun `node tools/soundsrc/process.js <name-filter> --docs`; or drop a mono Ogg Vorbis file with the same name over it and add the credit by hand. Keep numbered variants (`-fire1..3`). `rocket-loop` must loop seamlessly.

| Asset location | Purpose | Duration (s) | Source |
|---|---|---|---|
| `modernarsenal:sounds/weapon/m1911-fire1` | Gunshot | 0.90 | P1 1911/A_42P.wav (Ben Jaszczak et al., CC0 1.0) |
| `modernarsenal:sounds/weapon/m1911-fire2` | Gunshot | 0.90 | P1 1911/A_42P.wav (Ben Jaszczak et al., CC0 1.0) |
| `modernarsenal:sounds/weapon/m1911-fire3` | Gunshot | 0.90 | P1 1911/A_34P.wav (Ben Jaszczak et al., CC0 1.0) + P1 1911/A_42P.wav (Ben Jaszczak et al., CC0 1.0) |
| `modernarsenal:sounds/weapon/m9-fire1` | Gunshot | 0.75 | P1 Walther PPQ/X_39P.wav (Ben Jaszczak et al., CC0 1.0) |
| `modernarsenal:sounds/weapon/m9-fire2` | Gunshot | 0.75 | P1 Walther PPQ/X_39P.wav (Ben Jaszczak et al., CC0 1.0) |
| `modernarsenal:sounds/weapon/m9-fire3` | Gunshot | 0.75 | P1 Walther PPQ/X_31P.wav (Ben Jaszczak et al., CC0 1.0) |
| `modernarsenal:sounds/weapon/deagle-fire1` | Gunshot | 1.50 | P1 1911/A_42P.wav (Ben Jaszczak et al., CC0 1.0) + P1 Smith & Wesson 642/V_27P.wav (Ben Jaszczak et al., CC0 1.0) |
| `modernarsenal:sounds/weapon/deagle-fire2` | Gunshot | 1.50 | P1 1911/A_42P.wav (Ben Jaszczak et al., CC0 1.0) + P1 Smith & Wesson 642/V_27P.wav (Ben Jaszczak et al., CC0 1.0) |
| `modernarsenal:sounds/weapon/deagle-fire3` | Gunshot | 1.50 | P1 1911/A_34P.wav (Ben Jaszczak et al., CC0 1.0) + P1 1911/A_42P.wav (Ben Jaszczak et al., CC0 1.0) + P1 Smith & Wesson 642/V_22P.wav (Ben Jaszczak et al., CC0 1.0) + P1 Smith & Wesson 642/V_27P.wav (Ben Jaszczak et al., CC0 1.0) |
| `modernarsenal:sounds/weapon/mp5-fire1` | Gunshot | 0.55 | P1 Carl Gustav M45/G_31P.wav (Ben Jaszczak et al., CC0 1.0) |
| `modernarsenal:sounds/weapon/mp5-fire2` | Gunshot | 0.55 | P1 Carl Gustav M45/G_31P.wav (Ben Jaszczak et al., CC0 1.0) |
| `modernarsenal:sounds/weapon/mp5-fire3` | Gunshot | 0.55 | P1 Carl Gustav M45/G_31P.wav (Ben Jaszczak et al., CC0 1.0) |
| `modernarsenal:sounds/weapon/ump45-fire1` | Gunshot | 0.70 | P1 PPSh/P_30P.wav (Ben Jaszczak et al., CC0 1.0) + P1 1911/A_42P.wav (Ben Jaszczak et al., CC0 1.0) |
| `modernarsenal:sounds/weapon/ump45-fire2` | Gunshot | 0.70 | P1 PPSh/P_30P.wav (Ben Jaszczak et al., CC0 1.0) + P1 1911/A_42P.wav (Ben Jaszczak et al., CC0 1.0) |
| `modernarsenal:sounds/weapon/ump45-fire3` | Gunshot | 0.70 | P1 PPSh/P_30P.wav (Ben Jaszczak et al., CC0 1.0) + P1 1911/A_34P.wav (Ben Jaszczak et al., CC0 1.0) + P1 1911/A_42P.wav (Ben Jaszczak et al., CC0 1.0) |
| `modernarsenal:sounds/weapon/m4a1-fire1` | Gunshot | 1.10 | P1 AR-15/D_32P.wav (Ben Jaszczak et al., CC0 1.0) |
| `modernarsenal:sounds/weapon/m4a1-fire2` | Gunshot | 1.10 | P1 AR-15/D_32P.wav (Ben Jaszczak et al., CC0 1.0) |
| `modernarsenal:sounds/weapon/m4a1-fire3` | Gunshot | 1.10 | P1 AR-15/D_24P.wav (Ben Jaszczak et al., CC0 1.0) |
| `modernarsenal:sounds/weapon/ak47-fire1` | Gunshot | 1.20 | P1 AK-47/C_28P.wav (Ben Jaszczak et al., CC0 1.0) |
| `modernarsenal:sounds/weapon/ak47-fire2` | Gunshot | 1.20 | P1 AK-47/C_28P.wav (Ben Jaszczak et al., CC0 1.0) |
| `modernarsenal:sounds/weapon/ak47-fire3` | Gunshot | 1.20 | P1 AK-47/C_28P.wav (Ben Jaszczak et al., CC0 1.0) |
| `modernarsenal:sounds/weapon/scarh-fire1` | Gunshot | 1.40 | P1 SKS/U_14P.wav (Ben Jaszczak et al., CC0 1.0) + P1 Savage 10 .300 Blackout/T_27P.wav (Ben Jaszczak et al., CC0 1.0) |
| `modernarsenal:sounds/weapon/scarh-fire2` | Gunshot | 1.40 | P1 SKS/U_14P.wav (Ben Jaszczak et al., CC0 1.0) + P1 Savage 10 .300 Blackout/T_27P.wav (Ben Jaszczak et al., CC0 1.0) |
| `modernarsenal:sounds/weapon/scarh-fire3` | Gunshot | 1.40 | P1 SKS/U_14P.wav (Ben Jaszczak et al., CC0 1.0) + P1 Savage 10 .300 Blackout/T_27P.wav (Ben Jaszczak et al., CC0 1.0) |
| `modernarsenal:sounds/weapon/r870-fire1` | Gunshot | 1.60 | P1 Model 12/K_22P.wav (Ben Jaszczak et al., CC0 1.0) |
| `modernarsenal:sounds/weapon/r870-fire2` | Gunshot | 1.60 | P1 Model 12/K_22P.wav (Ben Jaszczak et al., CC0 1.0) |
| `modernarsenal:sounds/weapon/r870-fire3` | Gunshot | 1.60 | P1 Model 12/K_17P.wav (Ben Jaszczak et al., CC0 1.0) |
| `modernarsenal:sounds/weapon/spas12-fire1` | Gunshot | 1.50 | P1 Nova/O_21P.wav (Ben Jaszczak et al., CC0 1.0) |
| `modernarsenal:sounds/weapon/spas12-fire2` | Gunshot | 1.50 | P1 Nova/O_21P.wav (Ben Jaszczak et al., CC0 1.0) |
| `modernarsenal:sounds/weapon/spas12-fire3` | Gunshot | 1.50 | P1 Nova/O_17P.wav (Ben Jaszczak et al., CC0 1.0) |
| `modernarsenal:sounds/weapon/m40a3-fire1` | Gunshot | 2.00 | P1 Tikka/W_29P.wav (Ben Jaszczak et al., CC0 1.0) |
| `modernarsenal:sounds/weapon/m40a3-fire2` | Gunshot | 2.00 | P1 Tikka/W_29P.wav (Ben Jaszczak et al., CC0 1.0) |
| `modernarsenal:sounds/weapon/m40a3-fire3` | Gunshot | 2.00 | P1 Tikka/W_24P.wav (Ben Jaszczak et al., CC0 1.0) |
| `modernarsenal:sounds/weapon/barrett-fire1` | Gunshot | 2.40 | P1 Mosin Nagant/M_21P.wav (Ben Jaszczak et al., CC0 1.0) + P1 1917/B_24P.wav (Ben Jaszczak et al., CC0 1.0) |
| `modernarsenal:sounds/weapon/barrett-fire2` | Gunshot | 2.40 | P1 Mosin Nagant/M_21P.wav (Ben Jaszczak et al., CC0 1.0) + P1 1917/B_24P.wav (Ben Jaszczak et al., CC0 1.0) |
| `modernarsenal:sounds/weapon/barrett-fire3` | Gunshot | 2.40 | P1 Mosin Nagant/M_26P.wav (Ben Jaszczak et al., CC0 1.0) + P1 1917/B_16P.wav (Ben Jaszczak et al., CC0 1.0) |
| `modernarsenal:sounds/weapon/m249-fire1` | Gunshot | 0.80 | P2 249 single shot.wav (Baelphazoar, CC BY 4.0) + P1 AR-15/D_32P.wav (Ben Jaszczak et al., CC0 1.0) |
| `modernarsenal:sounds/weapon/m249-fire2` | Gunshot | 0.80 | P2 249 single shot.wav (Baelphazoar, CC BY 4.0) + P1 AR-15/D_32P.wav (Ben Jaszczak et al., CC0 1.0) |
| `modernarsenal:sounds/weapon/m249-fire3` | Gunshot | 0.77 | P2 249 single shot.wav (Baelphazoar, CC BY 4.0) + P1 AR-15/D_32P.wav (Ben Jaszczak et al., CC0 1.0) |
| `modernarsenal:sounds/weapon/rpg7-fire1` | Gunshot | 2.19 | P3 cannon_01.ogg (rubberduck, CC0 1.0) + P4 Muffled Distant Explosion (NenadSimic, CC0 1.0) + P5 swish-7.wav (artisticdude, CC0 1.0) |
| `modernarsenal:sounds/weapon/rpg7-fire2` | Gunshot | 2.20 | P3 cannon_02.ogg (rubberduck, CC0 1.0) + P4 Muffled Distant Explosion (NenadSimic, CC0 1.0) + P5 swish-9.wav (artisticdude, CC0 1.0) |
| `modernarsenal:sounds/weapon/rpg7-fire3` | Gunshot | 1.99 | P3 cannon_03.ogg (rubberduck, CC0 1.0) + P4 Muffled Distant Explosion (NenadSimic, CC0 1.0) + P5 swish-3.wav (artisticdude, CC0 1.0) |
| `modernarsenal:sounds/weapon/suppressed-pistol1` | Suppressed shot | 0.40 | P1 Ruger Mark III/R_30P.wav (Ben Jaszczak et al., CC0 1.0) |
| `modernarsenal:sounds/weapon/suppressed-pistol2` | Suppressed shot | 0.40 | P1 Ruger Mark III/R_35P.wav (Ben Jaszczak et al., CC0 1.0) |
| `modernarsenal:sounds/weapon/suppressed-rifle1` | Suppressed shot | 0.50 | P1 AR-15/D_24P.wav (Ben Jaszczak et al., CC0 1.0) |
| `modernarsenal:sounds/weapon/suppressed-rifle2` | Suppressed shot | 0.50 | P1 AK-47/C_31P.wav (Ben Jaszczak et al., CC0 1.0) |
| `modernarsenal:sounds/weapon/magout-pistol` | Magazine removed (reload keyframe) | 0.26 | P6 1911 Reload (nioczkus, CC0 1.0) |
| `modernarsenal:sounds/weapon/magin-pistol` | Magazine inserted (reload keyframe) | 0.38 | P7 Pistol Hand Gun Mag Insert & Cock Back Load (Mono) (natures.secret, CC BY 4.0) |
| `modernarsenal:sounds/weapon/slide-release` | Slide release | 0.25 | P8 Pistol slide release.mp3 (ngphil22, CC0 1.0) |
| `modernarsenal:sounds/weapon/magout-smg` | Magazine removed (reload keyframe) | 0.30 | P9 gunreload1.wav (SpringySpringo, CC0 1.0) |
| `modernarsenal:sounds/weapon/magin-smg` | Magazine inserted (reload keyframe) | 0.28 | P9 gunreload1.wav (SpringySpringo, CC0 1.0) |
| `modernarsenal:sounds/weapon/charge-smg` | Charging handle | 0.37 | P10 Gun Reload (SecureSubset, CC0 1.0) |
| `modernarsenal:sounds/weapon/magout-rifle` | Magazine removed (reload keyframe) | 0.32 | P11 Assault Rifle Reload (Kodack, CC0 1.0) |
| `modernarsenal:sounds/weapon/magin-rifle` | Magazine inserted (reload keyframe) | 0.30 | P11 Assault Rifle Reload (Kodack, CC0 1.0) |
| `modernarsenal:sounds/weapon/charge-rifle` | Charging handle | 0.52 | P12 Gun Cocking Sound.wav (ricexzeeb, CC0 1.0) |
| `modernarsenal:sounds/weapon/magout-lmg` | Magazine removed (reload keyframe) | 0.42 | P11 Assault Rifle Reload (Kodack, CC0 1.0) + P13 metal_hit_03.ogg (rubberduck, CC0 1.0) |
| `modernarsenal:sounds/weapon/magin-lmg` | Magazine inserted (reload keyframe) | 0.43 | P11 Assault Rifle Reload (Kodack, CC0 1.0) + P13 metal_hit_01.ogg (rubberduck, CC0 1.0) |
| `modernarsenal:sounds/weapon/magout-sniper` | Magazine removed (reload keyframe) | 0.33 | P14 Rifle-or-shotgun-reload.wav (MaximBomba, CC0 1.0) |
| `modernarsenal:sounds/weapon/magin-sniper` | Magazine inserted (reload keyframe) | 0.33 | P9 assaultriflereload1.wav (SpringySpringo, CC0 1.0) |
| `modernarsenal:sounds/weapon/bolt-open` | Bolt open | 0.47 | P15 Mosin Nagant Bolt.wav (rammbostein, CC0 1.0) |
| `modernarsenal:sounds/weapon/bolt-close` | Bolt close | 0.48 | P15 Mosin Nagant Bolt.wav (rammbostein, CC0 1.0) |
| `modernarsenal:sounds/weapon/pump-back` | Pump back | 0.23 | P16 Pump Action Shotgun Cycle (Zott820, CC0 1.0) |
| `modernarsenal:sounds/weapon/pump-forward` | Pump forward | 0.29 | P16 Pump Action Shotgun Cycle (Zott820, CC0 1.0) |
| `modernarsenal:sounds/weapon/lmg-lid-open` | LMG feed cover open | 0.54 | P13 metal_open_01.ogg (rubberduck, CC0 1.0) |
| `modernarsenal:sounds/weapon/lmg-lid-close` | LMG feed cover close | 0.45 | P13 metal_close_01.ogg (rubberduck, CC0 1.0) |
| `modernarsenal:sounds/weapon/lmg-belt` | LMG belt placement | 0.43 | P17 chain (nettimato, CC0 1.0) |
| `modernarsenal:sounds/weapon/rpg-load` | RPG rocket load | 0.60 | P13 metal_slam_01.ogg (rubberduck, CC0 1.0) + P13 metal_close_01.ogg (rubberduck, CC0 1.0) |
| `modernarsenal:sounds/weapon/reload-pistol` | Combined reload (sequence of the component sounds) | 1.34 | P6 1911 Reload (nioczkus, CC0 1.0) + P7 Pistol Hand Gun Mag Insert & Cock Back Load (Mono) (natures.secret, CC BY 4.0) + P8 Pistol slide release.mp3 (ngphil22, CC0 1.0) |
| `modernarsenal:sounds/weapon/reload-smg` | Combined reload (sequence of the component sounds) | 1.58 | P9 gunreload1.wav (SpringySpringo, CC0 1.0) + P10 Gun Reload (SecureSubset, CC0 1.0) |
| `modernarsenal:sounds/weapon/reload-rifle` | Combined reload (sequence of the component sounds) | 2.00 | P11 Assault Rifle Reload (Kodack, CC0 1.0) + P12 Gun Cocking Sound.wav (ricexzeeb, CC0 1.0) |
| `modernarsenal:sounds/weapon/reload-lmg` | Combined reload (sequence of the component sounds) | 2.71 | P13 metal_open_01.ogg (rubberduck, CC0 1.0) + P17 chain (nettimato, CC0 1.0) + P13 metal_close_01.ogg (rubberduck, CC0 1.0) + P12 Gun Cocking Sound.wav (ricexzeeb, CC0 1.0) |
| `modernarsenal:sounds/weapon/reload-sniper` | Combined reload (sequence of the component sounds) | 2.55 | P14 Rifle-or-shotgun-reload.wav (MaximBomba, CC0 1.0) + P9 assaultriflereload1.wav (SpringySpringo, CC0 1.0) + P15 Mosin Nagant Bolt.wav (rammbostein, CC0 1.0) |
| `modernarsenal:sounds/weapon/reload-bar` | Combined BAR reload (what other players hear) | 2.01 | P11 Assault Rifle Reload (Kodack, CC0 1.0) + P13 metal_hit_03.ogg (rubberduck, CC0 1.0) + P13 metal_hit_01.ogg (rubberduck, CC0 1.0) + P12 Gun Cocking Sound.wav (ricexzeeb, CC0 1.0) |
| `modernarsenal:sounds/weapon/reload-barrett` | Combined BAR reload (what other players hear) | 2.24 | P14 Rifle-or-shotgun-reload.wav (MaximBomba, CC0 1.0) + P11 Assault Rifle Reload (Kodack, CC0 1.0) + P13 metal_hit_01.ogg (rubberduck, CC0 1.0) + P12 Gun Cocking Sound.wav (ricexzeeb, CC0 1.0) |
| `modernarsenal:sounds/weapon/reload-rpg` | Combined reload (sequence of the component sounds) | 1.65 | P13 metal_slam_01.ogg (rubberduck, CC0 1.0) + P13 metal_close_01.ogg (rubberduck, CC0 1.0) + P18 empty-gun-failure-to-fire-trigger-pull.wav (CosmicEmbers, CC BY 3.0) |
| `modernarsenal:sounds/weapon/pump` | Pump rack (back+forward) | 0.78 | P19 Shotgun Rack Sample.wav (Krovi, CC0 1.0) |
| `modernarsenal:sounds/weapon/bolt-cycle` | Bolt cycle (open+close) | 1.07 | P15 Mosin Nagant Bolt.wav (rammbostein, CC0 1.0) |
| `modernarsenal:sounds/weapon/shell-insert1` | Shotgun shell insert | 0.26 | P20 clipload1.wav (BMacZero, CC0 1.0) |
| `modernarsenal:sounds/weapon/shell-insert2` | Shotgun shell insert | 0.20 | P20 clipload2.wav (BMacZero, CC0 1.0) |
| `modernarsenal:sounds/weapon/dryfire1` | Empty-chamber click (3 variants) | 0.21 | P18 empty-gun-failure-to-fire-trigger-pull.wav (CosmicEmbers, CC BY 3.0) |
| `modernarsenal:sounds/weapon/dryfire2` | Empty-chamber click (3 variants) | 0.24 | P18 empty-gun-failure-to-fire-trigger-pull.wav (CosmicEmbers, CC BY 3.0) |
| `modernarsenal:sounds/weapon/dryfire3` | Empty-chamber click (3 variants) | 0.20 | P18 empty-gun-failure-to-fire-trigger-pull.wav (CosmicEmbers, CC BY 3.0) |
| `modernarsenal:sounds/weapon/firemode1` | Fire-mode switch (3 variants) | 0.12 | P21 click12.wav (OwlishMedia, CC0 1.0) |
| `modernarsenal:sounds/weapon/firemode2` | Fire-mode switch (3 variants) | 0.14 | P21 click12.wav (OwlishMedia, CC0 1.0) |
| `modernarsenal:sounds/weapon/firemode3` | Fire-mode switch (3 variants) | 0.10 | P21 click12.wav (OwlishMedia, CC0 1.0) |
| `modernarsenal:sounds/weapon/jam1` | Jam (2 variants) | 0.44 | P18 empty-gun-failure-to-fire-trigger-pull.wav (CosmicEmbers, CC BY 3.0) + P13 metal_hit_02.ogg (rubberduck, CC0 1.0) |
| `modernarsenal:sounds/weapon/jam2` | Jam (2 variants) | 0.45 | P18 empty-gun-failure-to-fire-trigger-pull.wav (CosmicEmbers, CC BY 3.0) + P13 metal_hit_04.ogg (rubberduck, CC0 1.0) |
| `modernarsenal:sounds/weapon/unjam1` | Clear jam (2 variants) | 0.77 | P15 Mosin Nagant Bolt.wav (rammbostein, CC0 1.0) + P13 metal_hit_04.ogg (rubberduck, CC0 1.0) |
| `modernarsenal:sounds/weapon/unjam2` | Clear jam (2 variants) | 0.73 | P15 Mosin Nagant Bolt.wav (rammbostein, CC0 1.0) + P13 metal_hit_02.ogg (rubberduck, CC0 1.0) |
| `modernarsenal:sounds/weapon/casing1` | Brass casing | 0.39 | P22 Foley_Ammo_Bullet_Shell_Concrete_Drop_Sequence_Mono.wav (Nox_Sound, CC0 1.0) |
| `modernarsenal:sounds/weapon/casing2` | Brass casing | 0.36 | P22 Foley_Ammo_Bullet_Shell_Concrete_Drop_Sequence_Mono.wav (Nox_Sound, CC0 1.0) |
| `modernarsenal:sounds/weapon/casing3` | Brass casing | 0.45 | P22 Foley_Ammo_Bullet_Shell_Concrete_Drop_Sequence_Mono.wav (Nox_Sound, CC0 1.0) |
| `modernarsenal:sounds/weapon/hitmarker` | Hit tick (quiet) | 0.05 | P21 click1.wav (OwlishMedia, CC0 1.0) |
| `modernarsenal:sounds/weapon/headshot` | Headshot ding (client option) | 0.32 | synthesized, `tools/soundgen/gen-feedback.js` |
| `modernarsenal:sounds/weapon/killconfirm` | Kill confirm (client option) | 0.22 | synthesized, `tools/soundgen/gen-feedback.js` |
| `modernarsenal:sounds/explosive/explosion1` | Explosion | 3.30 | P23 Grenade Explosion SFX (medium-sized, meaty, realistic) (unfa, CC0 1.0) + P24 Chunky Explosion (Joth, CC0 1.0) |
| `modernarsenal:sounds/explosive/explosion2` | Explosion | 3.30 | P25 Explosion (FlashTrauma, CC0 1.0) + P4 Muffled Distant Explosion (NenadSimic, CC0 1.0) |
| `modernarsenal:sounds/explosive/explosion3` | Explosion | 3.30 | P24 Chunky Explosion (Joth, CC0 1.0) + P26 boom8.wav (dklon, CC BY 3.0) + P23 Grenade Explosion SFX (medium-sized, meaty, realistic) (unfa, CC0 1.0) |
| `modernarsenal:sounds/explosive/flashbang1` | Flashbang bang | 0.70 | P3 bang_05.ogg (rubberduck, CC0 1.0) + P3 bang_10.ogg (rubberduck, CC0 1.0) |
| `modernarsenal:sounds/explosive/flashbang2` | Flashbang bang | 0.70 | P3 bang_05.ogg (rubberduck, CC0 1.0) + P3 bang_09.ogg (rubberduck, CC0 1.0) |
| `modernarsenal:sounds/explosive/pin1` | Grenade pin pull (2 variants) | 0.26 | P27 Grenade pin pull.flac (CGEffex, CC BY 4.0) |
| `modernarsenal:sounds/explosive/pin2` | Grenade pin pull (2 variants) | 0.30 | P27 Grenade pin pull.flac (CGEffex, CC BY 4.0) |
| `modernarsenal:sounds/explosive/bounce1` | Grenade bounce | 0.30 | P13 metal_hit_03.ogg (rubberduck, CC0 1.0) |
| `modernarsenal:sounds/explosive/bounce2` | Grenade bounce | 0.30 | P13 metal_hit_04.ogg (rubberduck, CC0 1.0) |
| `modernarsenal:sounds/explosive/rocket-loop` | Seamless looping rocket hiss | 2.70 | P28 Rocket Flight Loop (qubodup, CC0 1.0) |
| `modernarsenal:sounds/block/bench-attach` | Gunsmith: attach part | 0.24 | P13 metal_hit_02.ogg (rubberduck, CC0 1.0) + P21 click12.wav (OwlishMedia, CC0 1.0) |
| `modernarsenal:sounds/block/bench-repair` | Gunsmith: repair | 0.93 | P13 hammer_01.ogg (rubberduck, CC0 1.0) + P13 hammer_03.ogg (rubberduck, CC0 1.0) + P13 metal_spring_01.ogg (rubberduck, CC0 1.0) |
| `modernarsenal:sounds/weapon/m79-fire1` | Gunshot | 0.60 | P3 cannon_04.ogg (rubberduck, CC0 1.0) + P4 Muffled Distant Explosion (NenadSimic, CC0 1.0) + P3 shot_02.ogg (rubberduck, CC0 1.0) + P3 shot_03.ogg (rubberduck, CC0 1.0) |
| `modernarsenal:sounds/weapon/m79-fire2` | Gunshot | 0.60 | P3 cannon_05.ogg (rubberduck, CC0 1.0) + P4 Muffled Distant Explosion (NenadSimic, CC0 1.0) + P3 shot_02.ogg (rubberduck, CC0 1.0) + P3 shot_03.ogg (rubberduck, CC0 1.0) |
| `modernarsenal:sounds/weapon/m79-fire3` | Gunshot | 0.60 | P3 cannon_04.ogg (rubberduck, CC0 1.0) + P4 Muffled Distant Explosion (NenadSimic, CC0 1.0) + P3 shot_02.ogg (rubberduck, CC0 1.0) + P3 shot_03.ogg (rubberduck, CC0 1.0) |
| `modernarsenal:sounds/weapon/m79-open` | M79 barrel open | 0.69 | P13 lock_open_01.ogg (rubberduck, CC0 1.0) + P13 metal_open_01.ogg (rubberduck, CC0 1.0) |
| `modernarsenal:sounds/weapon/m79-insert` | M79 round inserted | 0.53 | P13 metal_slam_01.ogg (rubberduck, CC0 1.0) + P13 metal_hit_05.ogg (rubberduck, CC0 1.0) |
| `modernarsenal:sounds/weapon/m79-close` | M79 barrel close | 0.43 | P13 metal_close_01.ogg (rubberduck, CC0 1.0) + P13 metal_hit_01.ogg (rubberduck, CC0 1.0) |
| `modernarsenal:sounds/weapon/m203-open` | M203 launcher slide forward (open) | 0.78 | P13 lock_open_01.ogg (rubberduck, CC0 1.0) + P13 metal_open_01.ogg (rubberduck, CC0 1.0) |
| `modernarsenal:sounds/weapon/m203-close` | M203 launcher slide back (locked) | 0.61 | P13 metal_open_01.ogg (rubberduck, CC0 1.0) + P13 metal_close_01.ogg (rubberduck, CC0 1.0) + P13 metal_hit_01.ogg (rubberduck, CC0 1.0) |
| `modernarsenal:sounds/weapon/reload-m79` | Combined reload (sequence of the component sounds) | 2.27 | P13 lock_open_01.ogg (rubberduck, CC0 1.0) + P13 metal_open_01.ogg (rubberduck, CC0 1.0) + P13 metal_slam_01.ogg (rubberduck, CC0 1.0) + P13 metal_hit_05.ogg (rubberduck, CC0 1.0) + P13 metal_close_01.ogg (rubberduck, CC0 1.0) + P13 metal_hit_01.ogg (rubberduck, CC0 1.0) |
| `modernarsenal:sounds/weapon/marlin39a-fire1` | Gunshot | 0.45 | P1 Ruger Single Six/S_14P.wav (Ben Jaszczak et al., CC0 1.0) |
| `modernarsenal:sounds/weapon/marlin39a-fire2` | Gunshot | 0.45 | P1 Ruger Single Six/S_11P.wav (Ben Jaszczak et al., CC0 1.0) |
| `modernarsenal:sounds/weapon/marlin39a-fire3` | Gunshot | 0.45 | P1 Ruger Mark III/R_35P.wav (Ben Jaszczak et al., CC0 1.0) |
| `modernarsenal:sounds/weapon/win21-fire1` | Gunshot | 1.80 | P1 Mossberg/N_30P.wav (Ben Jaszczak et al., CC0 1.0) + P1 Model 12/K_22P.wav (Ben Jaszczak et al., CC0 1.0) |
| `modernarsenal:sounds/weapon/win21-fire2` | Gunshot | 1.80 | P1 Mossberg/N_30P.wav (Ben Jaszczak et al., CC0 1.0) + P1 Model 12/K_22P.wav (Ben Jaszczak et al., CC0 1.0) |
| `modernarsenal:sounds/weapon/win21-fire3` | Gunshot | 1.80 | P1 Mossberg/N_26P.wav (Ben Jaszczak et al., CC0 1.0) + P1 Model 12/K_17P.wav (Ben Jaszczak et al., CC0 1.0) |
| `modernarsenal:sounds/weapon/sw27-fire1` | Gunshot | 1.00 | P1 Smith & Wesson 642/V_27P.wav (Ben Jaszczak et al., CC0 1.0) + P1 1911/A_34P.wav (Ben Jaszczak et al., CC0 1.0) + P1 1911/A_42P.wav (Ben Jaszczak et al., CC0 1.0) |
| `modernarsenal:sounds/weapon/sw27-fire2` | Gunshot | 1.00 | P1 Smith & Wesson 642/V_27P.wav (Ben Jaszczak et al., CC0 1.0) + P1 1911/A_42P.wav (Ben Jaszczak et al., CC0 1.0) |
| `modernarsenal:sounds/weapon/sw27-fire3` | Gunshot | 1.00 | P1 Smith & Wesson 642/V_22P.wav (Ben Jaszczak et al., CC0 1.0) + P1 Smith & Wesson 642/V_27P.wav (Ben Jaszczak et al., CC0 1.0) + P1 1911/A_34P.wav (Ben Jaszczak et al., CC0 1.0) + P1 1911/A_42P.wav (Ben Jaszczak et al., CC0 1.0) |
| `modernarsenal:sounds/weapon/model70-fire1` | Gunshot | 1.50 | P1 1917/B_24P.wav (Ben Jaszczak et al., CC0 1.0) |
| `modernarsenal:sounds/weapon/model70-fire2` | Gunshot | 1.50 | P1 1917/B_24P.wav (Ben Jaszczak et al., CC0 1.0) |
| `modernarsenal:sounds/weapon/model70-fire3` | Gunshot | 1.50 | P1 1917/B_16P.wav (Ben Jaszczak et al., CC0 1.0) |
| `modernarsenal:sounds/weapon/marlin336-fire1` | Gunshot | 1.20 | P1 Marlin 336/I_22P.wav (Ben Jaszczak et al., CC0 1.0) |
| `modernarsenal:sounds/weapon/marlin336-fire2` | Gunshot | 1.20 | P1 Marlin 336/I_22P.wav (Ben Jaszczak et al., CC0 1.0) |
| `modernarsenal:sounds/weapon/marlin336-fire3` | Gunshot | 1.20 | P1 Marlin 336/I_17P.wav (Ben Jaszczak et al., CC0 1.0) |
| `modernarsenal:sounds/weapon/garand-fire1` | Gunshot | 1.30 | P1 Arisaka/E_25P.wav (Ben Jaszczak et al., CC0 1.0) |
| `modernarsenal:sounds/weapon/garand-fire2` | Gunshot | 1.30 | P1 Arisaka/E_25P.wav (Ben Jaszczak et al., CC0 1.0) |
| `modernarsenal:sounds/weapon/garand-fire3` | Gunshot | 1.30 | P1 Arisaka/E_18P.wav (Ben Jaszczak et al., CC0 1.0) |
| `modernarsenal:sounds/weapon/bar-fire1` | Gunshot | 0.65 | P1 Tikka/W_29P.wav (Ben Jaszczak et al., CC0 1.0) + P1 Arisaka/E_25P.wav (Ben Jaszczak et al., CC0 1.0) |
| `modernarsenal:sounds/weapon/bar-fire2` | Gunshot | 0.65 | P1 Tikka/W_29P.wav (Ben Jaszczak et al., CC0 1.0) + P1 Arisaka/E_25P.wav (Ben Jaszczak et al., CC0 1.0) |
| `modernarsenal:sounds/weapon/bar-fire3` | Gunshot | 0.65 | P1 Tikka/W_24P.wav (Ben Jaszczak et al., CC0 1.0) + P1 Arisaka/E_18P.wav (Ben Jaszczak et al., CC0 1.0) |
| `modernarsenal:sounds/weapon/thompson-fire1` | Gunshot | 0.60 | P1 1911/A_34P.wav (Ben Jaszczak et al., CC0 1.0) + P1 1911/A_42P.wav (Ben Jaszczak et al., CC0 1.0) + P1 PPSh/P_30P.wav (Ben Jaszczak et al., CC0 1.0) |
| `modernarsenal:sounds/weapon/thompson-fire2` | Gunshot | 0.60 | P1 1911/A_42P.wav (Ben Jaszczak et al., CC0 1.0) + P1 PPSh/P_30P.wav (Ben Jaszczak et al., CC0 1.0) |
| `modernarsenal:sounds/weapon/thompson-fire3` | Gunshot | 0.60 | P1 1911/A_34P.wav (Ben Jaszczak et al., CC0 1.0) + P1 1911/A_42P.wav (Ben Jaszczak et al., CC0 1.0) + P1 PPSh/P_30P.wav (Ben Jaszczak et al., CC0 1.0) |
| `modernarsenal:sounds/weapon/lever-open` | Lever down (open) | 0.24 | P29 Marlin 1894 Lever Open Empty (2).ogg (smill.and.welson, CC BY 4.0) + P30 Lever action cocking 2.wav (C-V, CC0 1.0) |
| `modernarsenal:sounds/weapon/lever-close` | Lever up (close) | 0.27 | P31 Marlin 1894 Lever Close (2).ogg (smill.and.welson, CC BY 4.0) + P30 Lever action cocking 2.wav (C-V, CC0 1.0) |
| `modernarsenal:sounds/weapon/lever-cycle` | Lever cycle (open+close) | 0.52 | P29 Marlin 1894 Lever Open Empty (2).ogg (smill.and.welson, CC BY 4.0) + P30 Lever action cocking 2.wav (C-V, CC0 1.0) + P31 Marlin 1894 Lever Close (2).ogg (smill.and.welson, CC BY 4.0) |
| `modernarsenal:sounds/weapon/round-insert1` | Round pushed into a tube / gate / cylinder | 0.23 | P32 Realoding a 30-30 Rifle. OWI.wav (JesterWhoo, CC0 1.0) |
| `modernarsenal:sounds/weapon/round-insert2` | Round pushed into a tube / gate / cylinder | 0.24 | P32 Realoding a 30-30 Rifle. OWI.wav (JesterWhoo, CC0 1.0) |
| `modernarsenal:sounds/weapon/round-insert3` | Round pushed into a tube / gate / cylinder | 0.30 | P33 Loading bullets into Sauer 404 mag.wav (moosegravy, CC0 1.0) |
| `modernarsenal:sounds/weapon/break-open` | Break-open action opened | 0.49 | P34 Single Barreled Shotgun Loading.wav (sentryx86, CC0 1.0) + P35 Stoeger Coach Gun Break (2) Release (smill.and.welson, CC BY 4.0) |
| `modernarsenal:sounds/weapon/break-close` | Break-open action closed | 0.34 | P36 Stoeger Coach Gun Break (3) Close (smill.and.welson, CC BY 4.0) + P34 Single Barreled Shotgun Loading.wav (sentryx86, CC0 1.0) |
| `modernarsenal:sounds/weapon/hull-eject1` | Shotgun hull ejected (played for shotguns instead of the brass casing) | 0.65 | P37 12 Gauge Shell drop (rammbostein, CC0 1.0) |
| `modernarsenal:sounds/weapon/hull-eject2` | Shotgun hull ejected (played for shotguns instead of the brass casing) | 0.80 | P38 12 guage shotgun shell drop (MrGungus, CC0 1.0) |
| `modernarsenal:sounds/weapon/revolver-open` | Revolver cylinder swung out | 0.32 | P39 Clean Revolver Reload (Dredile, CC0 1.0) |
| `modernarsenal:sounds/weapon/revolver-close` | Revolver cylinder closed | 0.36 | P39 Clean Revolver Reload (Dredile, CC0 1.0) |
| `modernarsenal:sounds/weapon/revolver-eject` | Revolver ejector rod / cases out | 1.29 | P40 22lr Revolver ejecting bullets from cylinder (serøutōnin--deprivəd, CC0 1.0) |
| `modernarsenal:sounds/weapon/revolver-cock` | Revolver hammer thumbed back (after each shot) | 0.28 | P41 Revolver Cocking.wav (ajoyce86, CC0 1.0) |
| `modernarsenal:sounds/weapon/enbloc-insert` | Garand en-bloc clip pushed in | 0.92 | P42 An M1 Garand being reloaded while empty; full sequence (serøutōnin--deprivəd, CC0 1.0) |
| `modernarsenal:sounds/weapon/enbloc-ping` | M1 Garand en-bloc clip ping (the signature cue after the last round) | 1.10 | P43 An M1 Garand clip being ejected w/ ping (serøutōnin--deprivəd, CC0 1.0) |
| `modernarsenal:sounds/weapon/thompson-magout` | Thompson M1928 magazine | 0.46 | P44 M1928 Mag Out (2) (smill.and.welson, CC BY 4.0) |
| `modernarsenal:sounds/weapon/thompson-magin` | Thompson M1928 magazine | 0.53 | P45 M1928 Mag In (3) (smill.and.welson, CC BY 4.0) |
| `modernarsenal:sounds/weapon/lewis-fire1` | Gunshot | 0.68 | P1 Mosin Nagant/M_21P.wav (Ben Jaszczak et al., CC0 1.0) + P1 1917/B_16P.wav (Ben Jaszczak et al., CC0 1.0) + P13 metal_hit_01.ogg (rubberduck, CC0 1.0) |
| `modernarsenal:sounds/weapon/lewis-fire2` | Gunshot | 0.68 | P1 Mosin Nagant/M_26P.wav (Ben Jaszczak et al., CC0 1.0) + P1 Tikka/W_24P.wav (Ben Jaszczak et al., CC0 1.0) + P13 metal_hit_02.ogg (rubberduck, CC0 1.0) |
| `modernarsenal:sounds/weapon/lewis-fire3` | Gunshot | 0.68 | P1 Mosin Nagant/M_21P.wav (Ben Jaszczak et al., CC0 1.0) + P1 1917/B_24P.wav (Ben Jaszczak et al., CC0 1.0) + P13 metal_hit_03.ogg (rubberduck, CC0 1.0) |
| `modernarsenal:sounds/weapon/lewis-panoff` | Lewis gun pan magazine lifted off its post | 0.55 | P13 lock_open_01.ogg (rubberduck, CC0 1.0) + P11 Assault Rifle Reload (Kodack, CC0 1.0) + P13 metal_falling_02.ogg (rubberduck, CC0 1.0) |
| `modernarsenal:sounds/weapon/lewis-panon` | Lewis gun pan magazine dropped on and latched | 0.57 | P13 metal_slam_01.ogg (rubberduck, CC0 1.0) + P13 metal_hit_05.ogg (rubberduck, CC0 1.0) + P13 metal_close_01.ogg (rubberduck, CC0 1.0) |
| `modernarsenal:sounds/weapon/reload-lewis` | Combined Lewis gun reload (what other players hear) | 3.01 | P13 lock_open_01.ogg (rubberduck, CC0 1.0) + P11 Assault Rifle Reload (Kodack, CC0 1.0) + P13 metal_falling_02.ogg (rubberduck, CC0 1.0) + P13 metal_slam_01.ogg (rubberduck, CC0 1.0) + P13 metal_hit_05.ogg (rubberduck, CC0 1.0) + P13 metal_close_01.ogg (rubberduck, CC0 1.0) + P12 Gun Cocking Sound.wav (ricexzeeb, CC0 1.0) |
| `modernarsenal:sounds/weapon/smle-fire1` | Gunshot | 1.50 | P1 Mosin Nagant/M_21P.wav (Ben Jaszczak et al., CC0 1.0) |
| `modernarsenal:sounds/weapon/smle-fire2` | Gunshot | 1.50 | P1 Mosin Nagant/M_21P.wav (Ben Jaszczak et al., CC0 1.0) |
| `modernarsenal:sounds/weapon/smle-fire3` | Gunshot | 1.50 | P1 Mosin Nagant/M_26P.wav (Ben Jaszczak et al., CC0 1.0) |
| `modernarsenal:sounds/weapon/smle-charger` | Lee-Enfield charger seated and the five rounds thumbed down into the magazine | 0.87 | P13 lock_open_01.ogg (rubberduck, CC0 1.0) + P33 Loading bullets into Sauer 404 mag.wav (moosegravy, CC0 1.0) |
| `modernarsenal:sounds/weapon/ppsh-fire1` | Gunshot | 0.50 | P1 PPSh/P_32P.wav (Ben Jaszczak et al., CC0 1.0) |
| `modernarsenal:sounds/weapon/ppsh-fire2` | Gunshot | 0.50 | P1 PPSh/P_30P.wav (Ben Jaszczak et al., CC0 1.0) |
| `modernarsenal:sounds/weapon/ppsh-fire3` | Gunshot | 0.50 | P1 PPSh/P_30P.wav (Ben Jaszczak et al., CC0 1.0) |
| `modernarsenal:sounds/weapon/ppsh-drumout` | PPSh-41 drum magazine unlatched and pulled down off the housing | 0.44 | P13 lock_open_01.ogg (rubberduck, CC0 1.0) + P13 metal_open_01.ogg (rubberduck, CC0 1.0) + P13 metal_spring_01.ogg (rubberduck, CC0 1.0) |
| `modernarsenal:sounds/weapon/ppsh-drumin` | PPSh-41 drum magazine pushed up into the housing until the catch clicks | 0.43 | P13 metal_hit_03.ogg (rubberduck, CC0 1.0) + P13 metal_slam_01.ogg (rubberduck, CC0 1.0) + P13 lock_open_01.ogg (rubberduck, CC0 1.0) |
| `modernarsenal:sounds/weapon/mp40-fire1` | Gunshot | 0.60 | P1 Carl Gustav M45/G_33P.wav (Ben Jaszczak et al., CC0 1.0) |
| `modernarsenal:sounds/weapon/mp40-fire2` | Gunshot | 0.60 | P1 Carl Gustav M45/G_33P.wav (Ben Jaszczak et al., CC0 1.0) |
| `modernarsenal:sounds/weapon/mp40-fire3` | Gunshot | 0.60 | P1 Carl Gustav M45/G_35P.wav (Ben Jaszczak et al., CC0 1.0) |
| `modernarsenal:sounds/weapon/mosin-fire1` | Gunshot | 1.70 | P1 Mosin Nagant/M_26P.wav (Ben Jaszczak et al., CC0 1.0) |
| `modernarsenal:sounds/weapon/mosin-fire2` | Gunshot | 1.70 | P1 Mosin Nagant/M_21P.wav (Ben Jaszczak et al., CC0 1.0) |
| `modernarsenal:sounds/weapon/mosin-fire3` | Gunshot | 1.70 | P1 Mosin Nagant/M_21P.wav (Ben Jaszczak et al., CC0 1.0) |
| `modernarsenal:sounds/weapon/svd-fire1` | Gunshot | 1.20 | P1 Mosin Nagant/M_26P.wav (Ben Jaszczak et al., CC0 1.0) + P1 SKS/U_19P.wav (Ben Jaszczak et al., CC0 1.0) |
| `modernarsenal:sounds/weapon/svd-fire2` | Gunshot | 1.20 | P1 Mosin Nagant/M_21P.wav (Ben Jaszczak et al., CC0 1.0) + P1 SKS/U_14P.wav (Ben Jaszczak et al., CC0 1.0) |
| `modernarsenal:sounds/weapon/svd-fire3` | Gunshot | 1.20 | P1 Mosin Nagant/M_26P.wav (Ben Jaszczak et al., CC0 1.0) + P1 SKS/U_19P.wav (Ben Jaszczak et al., CC0 1.0) |
| `modernarsenal:sounds/weapon/kar98k-fire1` | Gunshot | 1.40 | P1 Arisaka/E_18P.wav (Ben Jaszczak et al., CC0 1.0) |
| `modernarsenal:sounds/weapon/kar98k-fire2` | Gunshot | 1.40 | P1 Arisaka/E_18P.wav (Ben Jaszczak et al., CC0 1.0) + P1 1917/B_16P.wav (Ben Jaszczak et al., CC0 1.0) |
| `modernarsenal:sounds/weapon/kar98k-fire3` | Gunshot | 1.40 | P1 1917/B_24P.wav (Ben Jaszczak et al., CC0 1.0) |
| `modernarsenal:sounds/weapon/sawnoff-fire1` | Gunshot | 1.25 | P1 Model 12/K_17P.wav (Ben Jaszczak et al., CC0 1.0) + P1 Nova/O_21P.wav (Ben Jaszczak et al., CC0 1.0) |
| `modernarsenal:sounds/weapon/sawnoff-fire2` | Gunshot | 1.25 | P1 Nova/O_21P.wav (Ben Jaszczak et al., CC0 1.0) + P1 Model 12/K_17P.wav (Ben Jaszczak et al., CC0 1.0) |
| `modernarsenal:sounds/weapon/sawnoff-fire3` | Gunshot | 1.25 | P1 Model 12/K_17P.wav (Ben Jaszczak et al., CC0 1.0) + P1 Mossberg/N_30P.wav (Ben Jaszczak et al., CC0 1.0) |
| `modernarsenal:sounds/weapon/tt33-fire1` | Gunshot | 0.75 | P1 PPSh/P_30P.wav (Ben Jaszczak et al., CC0 1.0) |
| `modernarsenal:sounds/weapon/tt33-fire2` | Gunshot | 0.75 | P1 PPSh/P_30P.wav (Ben Jaszczak et al., CC0 1.0) |
| `modernarsenal:sounds/weapon/tt33-fire3` | Gunshot | 0.75 | P1 PPSh/P_30P.wav (Ben Jaszczak et al., CC0 1.0) |
| `modernarsenal:sounds/weapon/mg42-fire1` | Gunshot | 0.42 | P1 Mosin Nagant/M_26P.wav (Ben Jaszczak et al., CC0 1.0) + P1 SKS/U_19P.wav (Ben Jaszczak et al., CC0 1.0) |
| `modernarsenal:sounds/weapon/mg42-fire2` | Gunshot | 0.42 | P1 Mosin Nagant/M_26P.wav (Ben Jaszczak et al., CC0 1.0) + P1 SKS/U_19P.wav (Ben Jaszczak et al., CC0 1.0) |
| `modernarsenal:sounds/weapon/mg42-fire3` | Gunshot | 0.42 | P1 Mosin Nagant/M_26P.wav (Ben Jaszczak et al., CC0 1.0) + P1 SKS/U_19P.wav (Ben Jaszczak et al., CC0 1.0) |
| `modernarsenal:sounds/explosive/tinnitus` | Ringing after flashbang/blast (quiet, class -22 LUFS-M) | 3.20 | synthesized (tools/soundgen/gen.js) |
| `modernarsenal:sounds/explosive/grenade-throw1..2` | Grenade throw whoosh (synthesized, 2 variants) | 0.48 | synthesized (tools/ballistics/gen-bayonet-sounds.js) |
| `modernarsenal:sounds/explosive/grenade40-dud1..2` | 40 mm dud impact (synthesized clink, 2 variants; v052-dud) | 0.62 | synthesized (tools/ballistics/gen-bayonet-sounds.js) |

## Source packs

| Ref | Title | Author | License | URL |
|---|---|---|---|---|
| P1 | The Free Firearm Sound Library | Ben Jaszczak, Brian Nelson, Kevin Heras, Matthew Nanney (uploaded to OGA by bart) | [CC0 1.0](https://creativecommons.org/publicdomain/zero/1.0/) | https://opengameart.org/content/the-free-firearm-sound-library |
| P2 | 249 single shot.wav | Baelphazoar | [CC BY 4.0](https://creativecommons.org/licenses/by/4.0/) | https://freesound.org/people/Baelphazoar/sounds/568007/ |
| P3 | 25 CC0 bang / firework SFX | rubberduck | [CC0 1.0](https://creativecommons.org/publicdomain/zero/1.0/) | https://opengameart.org/node/92774 |
| P4 | Muffled Distant Explosion | NenadSimic | [CC0 1.0](https://creativecommons.org/publicdomain/zero/1.0/) | https://opengameart.org/content/muffled-distant-explosion |
| P5 | Swishes Sound Pack | artisticdude | [CC0 1.0](https://creativecommons.org/publicdomain/zero/1.0/) | https://opengameart.org/content/swishes-sound-pack |
| P6 | 1911 Reload | nioczkus | [CC0 1.0](https://creativecommons.org/publicdomain/zero/1.0/) | https://freesound.org/people/nioczkus/sounds/396331/ |
| P7 | Pistol Hand Gun Mag Insert & Cock Back Load (Mono) | natures.secret | [CC BY 4.0](https://creativecommons.org/licenses/by/4.0/) | https://freesound.org/people/natures.secret/sounds/685445/ |
| P8 | Pistol slide release.mp3 | ngphil22 | [CC0 1.0](https://creativecommons.org/publicdomain/zero/1.0/) | https://freesound.org/people/ngphil22/sounds/233320/ |
| P9 | Gun reload sounds | SpringySpringo | [CC0 1.0](https://creativecommons.org/publicdomain/zero/1.0/) | https://opengameart.org/content/gun-reload-sounds |
| P10 | Gun Reload | SecureSubset | [CC0 1.0](https://creativecommons.org/publicdomain/zero/1.0/) | https://freesound.org/people/SecureSubset/sounds/787669/ |
| P11 | Assault Rifle Reload | Kodack | [CC0 1.0](https://creativecommons.org/publicdomain/zero/1.0/) | https://freesound.org/people/Kodack/sounds/256912/ |
| P12 | Gun Cocking Sound.wav | ricexzeeb | [CC0 1.0](https://creativecommons.org/publicdomain/zero/1.0/) | https://freesound.org/people/ricexzeeb/sounds/262598/ |
| P13 | 100 CC0 metal and wood SFX | rubberduck | [CC0 1.0](https://creativecommons.org/publicdomain/zero/1.0/) | https://opengameart.org/content/100-cc0-metal-and-wood-sfx |
| P14 | Rifle-or-shotgun-reload.wav | MaximBomba | [CC0 1.0](https://creativecommons.org/publicdomain/zero/1.0/) | https://freesound.org/people/MaximBomba/sounds/432141/ |
| P15 | Mosin Nagant Bolt.wav | rammbostein | [CC0 1.0](https://creativecommons.org/publicdomain/zero/1.0/) | https://freesound.org/people/rammbostein/sounds/263459/ |
| P16 | Pump Action Shotgun Cycle | Zott820 | [CC0 1.0](https://creativecommons.org/publicdomain/zero/1.0/) | https://freesound.org/people/Zott820/sounds/370344/ |
| P17 | chain | nettimato | [CC0 1.0](https://creativecommons.org/publicdomain/zero/1.0/) | https://freesound.org/people/nettimato/sounds/387240/ |
| P18 | empty-gun-failure-to-fire-trigger-pull.wav | CosmicEmbers | [CC BY 3.0](https://creativecommons.org/licenses/by/3.0/) | https://freesound.org/people/CosmicEmbers/sounds/387482/ |
| P19 | Shotgun Rack Sample.wav | Krovi | [CC0 1.0](https://creativecommons.org/publicdomain/zero/1.0/) | https://freesound.org/people/Krovi/sounds/613801/ |
| P20 | Gun Reload Sound Effects | BMacZero | [CC0 1.0](https://creativecommons.org/publicdomain/zero/1.0/) | https://opengameart.org/content/gun-reload-sound-effects |
| P21 | 87 Clickety Clips | OwlishMedia | [CC0 1.0](https://creativecommons.org/publicdomain/zero/1.0/) | https://opengameart.org/node/86927 |
| P22 | Foley_Ammo_Bullet_Shell_Concrete_Drop_Sequence_Mono.wav | Nox_Sound | [CC0 1.0](https://creativecommons.org/publicdomain/zero/1.0/) | https://freesound.org/people/Nox_Sound/sounds/490309/ |
| P23 | Grenade Explosion SFX (medium-sized, meaty, realistic) | unfa | [CC0 1.0](https://creativecommons.org/publicdomain/zero/1.0/) | https://freesound.org/people/unfa/sounds/609587/ |
| P24 | Chunky Explosion | Joth | [CC0 1.0](https://creativecommons.org/publicdomain/zero/1.0/) | https://opengameart.org/content/chunky-explosion |
| P25 | Explosion | FlashTrauma | [CC0 1.0](https://creativecommons.org/publicdomain/zero/1.0/) | https://freesound.org/people/FlashTrauma/sounds/398283/ |
| P26 | Boom Pack 1 | dklon | [CC BY 3.0](https://creativecommons.org/licenses/by/3.0/) | https://opengameart.org/content/boom-pack-1 |
| P27 | Grenade pin pull.flac | CGEffex | [CC BY 4.0](https://creativecommons.org/licenses/by/4.0/) | https://freesound.org/people/CGEffex/sounds/93837/ |
| P28 | Rocket Flight Loop | qubodup | [CC0 1.0](https://creativecommons.org/publicdomain/zero/1.0/) | https://freesound.org/people/qubodup/sounds/171106/ |
| P29 | Marlin 1894 Lever Open Empty (2).ogg | smill.and.welson | [CC BY 4.0](https://creativecommons.org/licenses/by/4.0/) | https://freesound.org/people/smill.and.welson/sounds/698492/ |
| P30 | Lever action cocking 2.wav | C-V | [CC0 1.0](https://creativecommons.org/publicdomain/zero/1.0/) | https://freesound.org/people/C-V/sounds/523402/ |
| P31 | Marlin 1894 Lever Close (2).ogg | smill.and.welson | [CC BY 4.0](https://creativecommons.org/licenses/by/4.0/) | https://freesound.org/people/smill.and.welson/sounds/698487/ |
| P32 | Realoding a 30-30 Rifle. OWI.wav | JesterWhoo | [CC0 1.0](https://creativecommons.org/publicdomain/zero/1.0/) | https://freesound.org/people/JesterWhoo/sounds/706980/ |
| P33 | Loading bullets into Sauer 404 mag.wav | moosegravy | [CC0 1.0](https://creativecommons.org/publicdomain/zero/1.0/) | https://freesound.org/people/moosegravy/sounds/431830/ |
| P34 | Single Barreled Shotgun Loading.wav | sentryx86 | [CC0 1.0](https://creativecommons.org/publicdomain/zero/1.0/) | https://freesound.org/people/sentryx86/sounds/52202/ |
| P35 | Stoeger Coach Gun Break (2) Release | smill.and.welson | [CC BY 4.0](https://creativecommons.org/licenses/by/4.0/) | https://freesound.org/people/smill.and.welson/sounds/858556/ |
| P36 | Stoeger Coach Gun Break (3) Close | smill.and.welson | [CC BY 4.0](https://creativecommons.org/licenses/by/4.0/) | https://freesound.org/people/smill.and.welson/sounds/858557/ |
| P37 | 12 Gauge Shell drop | rammbostein | [CC0 1.0](https://creativecommons.org/publicdomain/zero/1.0/) | https://freesound.org/people/rammbostein/sounds/436070/ |
| P38 | 12 guage shotgun shell drop | MrGungus | [CC0 1.0](https://creativecommons.org/publicdomain/zero/1.0/) | https://freesound.org/people/MrGungus/sounds/773860/ |
| P39 | Clean Revolver Reload | Dredile | [CC0 1.0](https://creativecommons.org/publicdomain/zero/1.0/) | https://freesound.org/people/Dredile/sounds/177863/ |
| P40 | 22lr Revolver ejecting bullets from cylinder | serøutōnin--deprivəd | [CC0 1.0](https://creativecommons.org/publicdomain/zero/1.0/) | https://freesound.org/people/ser%C3%B8ut%C5%8Dnin--depriv%C9%99d/sounds/693125/ |
| P41 | Revolver Cocking.wav | ajoyce86 | [CC0 1.0](https://creativecommons.org/publicdomain/zero/1.0/) | https://freesound.org/people/ajoyce86/sounds/240698/ |
| P42 | An M1 Garand being reloaded while empty; full sequence | serøutōnin--deprivəd | [CC0 1.0](https://creativecommons.org/publicdomain/zero/1.0/) | https://freesound.org/people/ser%C3%B8ut%C5%8Dnin--depriv%C9%99d/sounds/725399/ |
| P43 | An M1 Garand clip being ejected w/ ping | serøutōnin--deprivəd | [CC0 1.0](https://creativecommons.org/publicdomain/zero/1.0/) | https://freesound.org/people/ser%C3%B8ut%C5%8Dnin--depriv%C9%99d/sounds/725398/ |
| P44 | M1928 Mag Out (2) | smill.and.welson | [CC BY 4.0](https://creativecommons.org/licenses/by/4.0/) | https://freesound.org/people/smill.and.welson/sounds/880305/ |
| P45 | M1928 Mag In (3) | smill.and.welson | [CC BY 4.0](https://creativecommons.org/licenses/by/4.0/) | https://freesound.org/people/smill.and.welson/sounds/880302/ |

## Gore sounds (`sounds/gore/`)

Synthesized by `tools/gore/gen-sounds.js` (no third-party material; they replaced the earlier sourced flesh-impact sounds, now removed). Numbered variants, referenced without the number (`SoundUtil`): `flesh-hit` (4), `flesh-heavy` (3), `headshot-burst` (2), `sever` (2), `gib-splat` (3), `gib-land` (3), `ichor-hit` (3), `metal-hit` (3), `wood-hit` (3), `steel-ding` (3, inharmonic plate modes), `steel-topple` (2), `gel-burst` (2), `melon-burst` (2), `drip` (3). Replace any file in place with a real recording if wanted.

## Bullet flight sounds (`sounds/weapon/`)

Synthesized by `tools/ballistics/gen-sounds.js` (no third-party material, CC0 like the rest of our generated audio), then levelled by `tools/soundsrc/loudness.js` (classes `bullet crack`, `bullet whiz`, `ricochet`). `bullet-crack` (3): the N-wave snap of a supersonic bullet passing within about 4 m, with a short ground slap-back. `bullet-whiz` (2): a subsonic bullet passing within 2.5 m. `ricochet` (3): impact tick and the falling, wobbling whine of a tumbling bullet. Played on the client from its own flight simulation (realistic ballistics only).
