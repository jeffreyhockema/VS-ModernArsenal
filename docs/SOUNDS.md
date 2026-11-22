# Modern Arsenal Sounds

The weapon, handling and explosion sounds are edited real recordings (CC0 / CC BY) produced by `tools/soundsrc/process.js` from the sources in `tools/soundsrc/sources.js` (download with `tools/soundsrc/fetch.sh`). Format: 44.1 kHz mono Ogg Vorbis (q5); gunshots/explosions peak -1 dBFS, mechanical sounds -6 dBFS, casings -9, hitmarker -8, rocket-loop -3, tinnitus -12 as built by process.js; then `tools/soundsrc/loudness.js --apply` sets each class to its loudness target (gain plus limiter; see the Loudness section). Full attribution and per-file edits: `ModernArsenal/CREDITS-SOUNDS.md`.

The synthesized sounds are listed in the sections after the source packs (gore, bullet flight) and in `CREDITS-SOUNDS.md`; `tools/soundgen/gen-feedback.js` makes the headshot and kill-confirm tones, and `tools/soundgen/gen.js` (the old synthesizer) now only regenerates tinnitus; it refuses to overwrite sourced files unless `--overwrite-sourced` is passed.

## Loudness
Per-class targets (max momentary LUFS of one shot, mono) live in `tools/soundsrc/loudness.js`: pistol < SMG < rifle < shotgun < sniper < Barrett < RPG < explosion, suppressed shots 12 LU below their unsuppressed class, handling -30, UI -31. Run `node tools/soundsrc/loudness.js --apply` after process.js (delete `tools/soundsrc/loudness-orig/` first if process.js rebuilt the files), `--check` to verify (release.ps1 does), `--restore` to undo. Before/after table: docs/reports/ws-c.md.

## Replacing a sound
Edit its recipe in `tools/soundsrc/recipes.js` (source file, start time, pitch, filters) and rerun `node tools/soundsrc/process.js <name-filter> --docs`; or drop a mono Ogg Vorbis file with the same name over it and add the credit by hand. Keep numbered variants (`-fire1..3`). `rocket-loop` must loop seamlessly.

| Asset location | Purpose | Duration (s) | Source |
|---|---|---|---|
| `modernarsenal:sounds/weapon/m1911-fire1` | Gunshot | 0.90 | P1 1911/A_42P.wav (Ben Jaszczak et al., CC0 1.0) |
| `modernarsenal:sounds/weapon/m1911-fire2` | Gunshot | 0.90 | P1 1911/A_42P.wav (Ben Jaszczak et al., CC0 1.0) |
| `modernarsenal:sounds/weapon/m1911-fire3` | Gunshot | 0.90 | P1 1911/A_34P.wav (Ben Jaszczak et al., CC0 1.0) |
| `modernarsenal:sounds/weapon/m9-fire1` | Gunshot | 0.75 | P1 Walther PPQ/X_39P.wav (Ben Jaszczak et al., CC0 1.0) |
| `modernarsenal:sounds/weapon/m9-fire2` | Gunshot | 0.75 | P1 Walther PPQ/X_39P.wav (Ben Jaszczak et al., CC0 1.0) |
| `modernarsenal:sounds/weapon/m9-fire3` | Gunshot | 0.75 | P1 Walther PPQ/X_31P.wav (Ben Jaszczak et al., CC0 1.0) |
| `modernarsenal:sounds/weapon/deagle-fire1` | Gunshot | 1.50 | P1 1911/A_42P.wav (Ben Jaszczak et al., CC0 1.0) + P1 Smith & Wesson 642/V_27P.wav (Ben Jaszczak et al., CC0 1.0) |
| `modernarsenal:sounds/weapon/deagle-fire2` | Gunshot | 1.50 | P1 1911/A_42P.wav (Ben Jaszczak et al., CC0 1.0) + P1 Smith & Wesson 642/V_27P.wav (Ben Jaszczak et al., CC0 1.0) |
| `modernarsenal:sounds/weapon/deagle-fire3` | Gunshot | 1.50 | P1 1911/A_34P.wav (Ben Jaszczak et al., CC0 1.0) + P1 Smith & Wesson 642/V_22P.wav (Ben Jaszczak et al., CC0 1.0) |
| `modernarsenal:sounds/weapon/mp5-fire1` | Gunshot | 0.55 | P1 Carl Gustav M45/G_31P.wav (Ben Jaszczak et al., CC0 1.0) |
| `modernarsenal:sounds/weapon/mp5-fire2` | Gunshot | 0.55 | P1 Carl Gustav M45/G_31P.wav (Ben Jaszczak et al., CC0 1.0) |
| `modernarsenal:sounds/weapon/mp5-fire3` | Gunshot | 0.55 | P1 Carl Gustav M45/G_31P.wav (Ben Jaszczak et al., CC0 1.0) |
| `modernarsenal:sounds/weapon/ump45-fire1` | Gunshot | 0.70 | P1 PPSh/P_30P.wav (Ben Jaszczak et al., CC0 1.0) + P1 1911/A_42P.wav (Ben Jaszczak et al., CC0 1.0) |
| `modernarsenal:sounds/weapon/ump45-fire2` | Gunshot | 0.70 | P1 PPSh/P_30P.wav (Ben Jaszczak et al., CC0 1.0) + P1 1911/A_42P.wav (Ben Jaszczak et al., CC0 1.0) |
| `modernarsenal:sounds/weapon/ump45-fire3` | Gunshot | 0.70 | P1 PPSh/P_30P.wav (Ben Jaszczak et al., CC0 1.0) + P1 1911/A_34P.wav (Ben Jaszczak et al., CC0 1.0) |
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
| `modernarsenal:sounds/weapon/m249-fire1` | Gunshot | 1.00 | P2 249 single shot.wav (Baelphazoar, CC BY 4.0) |
| `modernarsenal:sounds/weapon/m249-fire2` | Gunshot | 1.00 | P2 249 single shot.wav (Baelphazoar, CC BY 4.0) |
| `modernarsenal:sounds/weapon/m249-fire3` | Gunshot | 1.00 | P2 249 single shot.wav (Baelphazoar, CC BY 4.0) |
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
| `modernarsenal:sounds/weapon/reload-rpg` | Combined reload (sequence of the component sounds) | 1.65 | P13 metal_slam_01.ogg (rubberduck, CC0 1.0) + P13 metal_close_01.ogg (rubberduck, CC0 1.0) + P18 empty-gun-failure-to-fire-trigger-pull.wav (CosmicEmbers, CC BY 3.0) |
| `modernarsenal:sounds/weapon/pump` | Pump rack (back+forward) | 0.78 | P19 Shotgun Rack Sample.wav (Krovi, CC0 1.0) |
| `modernarsenal:sounds/weapon/bolt-cycle` | Bolt cycle (open+close) | 1.07 | P15 Mosin Nagant Bolt.wav (rammbostein, CC0 1.0) |
| `modernarsenal:sounds/weapon/shell-insert1` | Shotgun shell insert | 0.26 | P20 clipload1.wav (BMacZero, CC0 1.0) |
| `modernarsenal:sounds/weapon/shell-insert2` | Shotgun shell insert | 0.20 | P20 clipload2.wav (BMacZero, CC0 1.0) |
| `modernarsenal:sounds/weapon/dryfire` | Empty-chamber click | 0.21 | P18 empty-gun-failure-to-fire-trigger-pull.wav (CosmicEmbers, CC BY 3.0) |
| `modernarsenal:sounds/weapon/firemode` | Fire-mode switch | 0.12 | P21 click12.wav (OwlishMedia, CC0 1.0) |
| `modernarsenal:sounds/weapon/jam` | Jam | 0.44 | P18 empty-gun-failure-to-fire-trigger-pull.wav (CosmicEmbers, CC BY 3.0) + P13 metal_hit_02.ogg (rubberduck, CC0 1.0) |
| `modernarsenal:sounds/weapon/unjam` | Clear jam | 0.77 | P15 Mosin Nagant Bolt.wav (rammbostein, CC0 1.0) + P13 metal_hit_04.ogg (rubberduck, CC0 1.0) |
| `modernarsenal:sounds/weapon/casing1` | Brass casing | 0.39 | P22 Foley_Ammo_Bullet_Shell_Concrete_Drop_Sequence_Mono.wav (Nox_Sound, CC0 1.0) |
| `modernarsenal:sounds/weapon/casing2` | Brass casing | 0.36 | P22 Foley_Ammo_Bullet_Shell_Concrete_Drop_Sequence_Mono.wav (Nox_Sound, CC0 1.0) |
| `modernarsenal:sounds/weapon/casing3` | Brass casing | 0.45 | P22 Foley_Ammo_Bullet_Shell_Concrete_Drop_Sequence_Mono.wav (Nox_Sound, CC0 1.0) |
| `modernarsenal:sounds/weapon/hitmarker` | Hit tick (quiet) | 0.05 | P21 click1.wav (OwlishMedia, CC0 1.0) |
| `modernarsenal:sounds/weapon/headshot` | Headshot ding (client option) | 0.32 | synthesized, `tools/soundgen/gen-feedback.js` |
| `modernarsenal:sounds/weapon/killconfirm` | Kill confirm (client option) | 0.22 | synthesized, `tools/soundgen/gen-feedback.js` |
| `modernarsenal:sounds/explosive/explosion1` | Explosion | 3.30 | P23 Grenade Explosion SFX (medium-sized, meaty, realistic) (unfa, CC0 1.0) + P24 Chunky Explosion (Joth, CC0 1.0) |
| `modernarsenal:sounds/explosive/explosion2` | Explosion | 3.30 | P25 Explosion (FlashTrauma, CC0 1.0) + P4 Muffled Distant Explosion (NenadSimic, CC0 1.0) |
| `modernarsenal:sounds/explosive/explosion3` | Explosion | 3.30 | P24 Chunky Explosion (Joth, CC0 1.0) + P26 boom8.wav (dklon, CC BY 3.0) + P23 Grenade Explosion SFX (medium-sized, meaty, realistic) (unfa, CC0 1.0) |
| `modernarsenal:sounds/explosive/flashbang` | Flashbang bang | 0.70 | P3 bang_05.ogg (rubberduck, CC0 1.0) + P3 bang_10.ogg (rubberduck, CC0 1.0) |
| `modernarsenal:sounds/explosive/pin` | Grenade pin pull | 0.26 | P27 Grenade pin pull.flac (CGEffex, CC BY 4.0) |
| `modernarsenal:sounds/explosive/bounce1` | Grenade bounce | 0.30 | P13 metal_hit_03.ogg (rubberduck, CC0 1.0) |
| `modernarsenal:sounds/explosive/bounce2` | Grenade bounce | 0.30 | P13 metal_hit_04.ogg (rubberduck, CC0 1.0) |
| `modernarsenal:sounds/explosive/grenade-throw` | Grenade throw whoosh | 0.29 | P5 swish-9.wav (artisticdude, CC0 1.0) + P5 swish-7.wav (artisticdude, CC0 1.0) |
| `modernarsenal:sounds/explosive/rocket-loop` | Seamless looping rocket hiss | 2.70 | P28 Rocket Flight Loop (qubodup, CC0 1.0) |
| `modernarsenal:sounds/block/bench-attach` | Gunsmith: attach part | 0.24 | P13 metal_hit_02.ogg (rubberduck, CC0 1.0) + P21 click12.wav (OwlishMedia, CC0 1.0) |
| `modernarsenal:sounds/block/bench-repair` | Gunsmith: repair | 0.93 | P13 hammer_01.ogg (rubberduck, CC0 1.0) + P13 hammer_03.ogg (rubberduck, CC0 1.0) + P13 metal_spring_01.ogg (rubberduck, CC0 1.0) |
| `modernarsenal:sounds/weapon/m79-fire1` | Gunshot | 0.70 | P3 cannon_04.ogg (rubberduck, CC0 1.0) + P4 Muffled Distant Explosion (NenadSimic, CC0 1.0) + P3 shot_02.ogg (rubberduck, CC0 1.0) |
| `modernarsenal:sounds/weapon/m79-fire2` | Gunshot | 0.70 | P3 cannon_05.ogg (rubberduck, CC0 1.0) + P4 Muffled Distant Explosion (NenadSimic, CC0 1.0) + P3 shot_02.ogg (rubberduck, CC0 1.0) |
| `modernarsenal:sounds/weapon/m79-fire3` | Gunshot | 0.70 | P3 cannon_04.ogg (rubberduck, CC0 1.0) + P4 Muffled Distant Explosion (NenadSimic, CC0 1.0) + P3 shot_02.ogg (rubberduck, CC0 1.0) |
| `modernarsenal:sounds/weapon/m79-open` | M79 barrel open | 0.69 | P13 lock_open_01.ogg (rubberduck, CC0 1.0) + P13 metal_open_01.ogg (rubberduck, CC0 1.0) |
| `modernarsenal:sounds/weapon/m79-insert` | M79 round inserted | 0.53 | P13 metal_slam_01.ogg (rubberduck, CC0 1.0) + P13 metal_hit_05.ogg (rubberduck, CC0 1.0) |
| `modernarsenal:sounds/weapon/m79-close` | M79 barrel close | 0.43 | P13 metal_close_01.ogg (rubberduck, CC0 1.0) + P13 metal_hit_01.ogg (rubberduck, CC0 1.0) |
| `modernarsenal:sounds/weapon/m203-open` | M203 launcher slide forward (open) | 0.78 | P13 lock_open_01.ogg (rubberduck, CC0 1.0) + P13 metal_open_01.ogg (rubberduck, CC0 1.0) |
| `modernarsenal:sounds/weapon/m203-close` | M203 launcher slide back (locked) | 0.61 | P13 metal_open_01.ogg (rubberduck, CC0 1.0) + P13 metal_close_01.ogg (rubberduck, CC0 1.0) + P13 metal_hit_01.ogg (rubberduck, CC0 1.0) |
| `modernarsenal:sounds/weapon/reload-m79` | Combined reload (sequence of the component sounds) | 2.27 | P13 lock_open_01.ogg (rubberduck, CC0 1.0) + P13 metal_open_01.ogg (rubberduck, CC0 1.0) + P13 metal_slam_01.ogg (rubberduck, CC0 1.0) + P13 metal_hit_05.ogg (rubberduck, CC0 1.0) + P13 metal_close_01.ogg (rubberduck, CC0 1.0) + P13 metal_hit_01.ogg (rubberduck, CC0 1.0) |
| `modernarsenal:sounds/explosive/grenade40-dud` | 40 mm dud impact | 0.90 | P13 metal_hit_03.ogg (rubberduck, CC0 1.0) + P13 metal_falling_02.ogg (rubberduck, CC0 1.0) |
| `modernarsenal:sounds/explosive/tinnitus` | Ringing after flashbang/blast (quiet, -12 dB) | 3.20 | synthesized (tools/soundgen/gen.js) |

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

## Gore sounds (`sounds/gore/`)

Synthesized by `tools/gore/gen-sounds.js` (no third-party material; they replaced the earlier sourced flesh-impact sounds, now removed). Numbered variants, referenced without the number (`SoundUtil`): `flesh-hit` (4), `flesh-heavy` (3), `headshot-burst` (2), `sever` (2), `gib-splat` (3), `gib-land` (3), `ichor-hit` (3), `metal-hit` (3), `wood-hit` (3), `steel-ding` (3, inharmonic plate modes), `steel-topple` (2), `gel-burst` (2), `melon-burst` (2), `drip` (3). Replace any file in place with a real recording if wanted.

## Bullet flight sounds (`sounds/weapon/`)

Synthesized by `tools/ballistics/gen-sounds.js` (no third-party material, CC0 like the rest of our generated audio), then levelled by `tools/soundsrc/loudness.js` (classes `bullet crack`, `bullet whiz`, `ricochet`). `bullet-crack` (3): the N-wave snap of a supersonic bullet passing within about 4 m, with a short ground slap-back. `bullet-whiz` (2): a subsonic bullet passing within 2.5 m. `ricochet` (3): impact tick and the falling, wobbling whine of a tumbling bullet. Played on the client from its own flight simulation (realistic ballistics only).

## Hearing and sound (v0.6)
Built by `tools/soundgen/gen-hearing.js` (release.ps1 `-Sounds` runs it before the loudness pass); credits in `ModernArsenal/CREDITS-SOUNDS.md`.

| Asset location | Purpose | Duration (s) | Source |
|---|---|---|---|
| `modernarsenal:sounds/weapon/distant-pistol1..2` | Far pistol / SMG shot: dull pop (low-passed about 1 kHz, short echoes) | 1.3 / 1.2 | derived from m1911-fire1 / m9-fire1 (CC0, Free Firearm Sound Library) |
| `modernarsenal:sounds/weapon/distant-rifle1..2` | Far rifle / shotgun / LMG shot: rolling crack (low-passed about 1.4 kHz, five reflections over 1.1 s) | 2.6 | derived from m4a1-fire1 / ak47-fire2 (CC0) |
| `modernarsenal:sounds/weapon/distant-heavy1..2` | Far Barrett / RPG shot: deep boom (low-passed about 500 Hz, bass boost, reflections over 2 s) | 3.6 | derived from barrett-fire1 / rpg7-fire1 (CC0) |
| `modernarsenal:sounds/weapon/ear-ring` | Ear ringing after loud enclosed shots (quiet, short; the flashbang keeps `explosive/tinnitus`) | 1.6 | synthesized |

Loudness classes: distant pistol -33, rifle -30, heavy -27 LUFS-M (5 to 7 LU under the close counterpart; the engine attenuates them further by distance). `ear-ring` is left as authored.

## Bayonet sounds (v0.6)
Synthesized by `tools/ballistics/gen-bayonet-sounds.js` (release.ps1 `-Sounds`; no third-party material, CC0 like the rest of our generated audio). Not in the loudness ladder (left as authored).

| Asset location | Purpose | Duration (s) | Source |
|---|---|---|---|
| `modernarsenal:sounds/weapon/bayonet-swish1..2` | Bayonet thrust (air whoosh) | 0.34 | synthesized |
| `modernarsenal:sounds/weapon/bayonet-stab1..2` | Bayonet hit (thud + wet burst) | 0.32 | synthesized |
| `modernarsenal:sounds/weapon/bayonet-break1` | Bayonet breaks (steel snap) | 0.70 | synthesized |
