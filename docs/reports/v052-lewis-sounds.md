# v0.52 Lewis gun sounds

Six new files in `ModernArsenal/assets/modernarsenal/sounds/weapon/`, made by `tools/soundsrc/process.js` (recipes.js, "v052 Lewis gun" block) and then levelled by `tools/soundsrc/loudness.js`. Nothing was judged by ear; every statement about character below is intent, not a listening result.

## Sources (all downloaded material was read only by ffmpeg)
The source downloads still existed on this machine (`%TEMP%/ma-art-sound/dl`, `%TEMP%/ma-v06g-sounddl`), so no new download and no fallback to our own masters was needed. `fetch.sh` unchanged. Licences: all CC0 1.0.
- Free Firearm Sound Library (CC0): Mosin Nagant M_21P / M_26P, Springfield 1917 B_16P / B_24P, Tikka W_24P.
- 100 CC0 metal and wood SFX (rubberduck, CC0): metal_hit_01..03, lock_open_01, metal_falling_02, metal_slam_01, metal_hit_05, metal_close_01.
- Freesound CC0: 256912 Kodack (Assault Rifle Reload, used pitched down for the pan lift), 262598 ricexzeeb (Gun Cocking Sound, via `charge-rifle`).

## Gunshots
`lewis-fire1..3`: Mosin Nagant 7.62x54R take (pitch x0.91-0.95, HP 55 Hz) + a second take from Springfield 1917 / Tikka (x0.88-0.92, gain 0.5) + a faint metal-hit "clack" (gain 0.18, 600-4500 Hz, at +35 ms). Master EQ `bass=g=3:f=170, equalizer f=450 Hz g=+2.5` for low-mid body / hollow shroud thump; sat 1.6, max 0.68 s, fade 0.24 s (BAR: 0.65 / 0.22).
Takes used: Mosin M_21P at 9.154 s and 14.133 s, M_26P at 6.101 s (none of these are used by bar / model70 / garand / barrett; barrett uses the Mosin 1.033/5.019/1.137 shots); 1917 B_16P 5.971 s (unused elsewhere), 1917 B_24P 1.307 s (also in model70-fire1 and barrett, but different layer mix and pitch), Tikka W_24P 0.753 s (m40a3-fire3). Offsets measured with onsets.js.
## Mechanics
- `lewis-panoff` (0.57 s): lock_open_01 latch click, then Kodack reload clip x0.7 (sheet-metal-ish lift) + metal_falling_02 scrape.
- `lewis-panon` (0.59 s): metal_slam_01 x0.75 low-passed (hollow clunk) + metal_hit_05 + metal_close_01 click at +0.34 s.
- `reload-lewis` (3.02 s): panoff at 0, panon at 1.3 s, `charge-rifle` x0.9 at 2.4 s (same `RL` options as `reload-bar`).

## Loudness (max momentary LUFS, `loudness.js`)
Ladder: `^weapon/(bar|lewis)-fire` -> 'automatic rifle' -21.5; new `lewis-pan` added to the 'handling' (-30) pattern; `reload-lewis` already matched `^weapon/reload`.
| file | master | after | gain | true peak |
|---|---|---|---|---|
| lewis-fire1 | -18.7 | -21.5 | -2.8 | -3.7 dBTP |
| lewis-fire2 | -17.2 | -21.6 | -4.3 | -5.1 |
| lewis-fire3 | -20.3 | -21.6 | -1.2 | -2.1 |
| lewis-panoff | -22.3 | -30.2 | -7.7 | -14.1 |
| lewis-panon | -25.0 | -30.2 | -5.0 | -11.5 |
| reload-lewis | -22.3 | -30.3 | -7.7 | -13.7 |
`node tools/soundsrc/loudness.js --check` passes. Masters copied to `tools/soundsrc/loudness-orig/weapon/` (6 new files only). All six: mono, 44.1 kHz, Vorbis, 0.57-3.02 s.

## Verification / notes
- Re-running process.js + loudness.js reproduced all 6 masters and finals byte-identically (deterministic).
- No existing .ogg changed. `docs.js` run through `docs.write` directly (not via process.js --docs, which would have rebuilt the files): README.md and `docs/reports/sounds-sourced.md` were reverted (only counts changed); in CREDITS-SOUNDS.md and docs/SOUNDS.md the unrelated m249 / m79 duration drift the generator also produced was reverted by hand, so those two files only gain the 6 new entries.
- Not verified: how the shots actually sound versus the BAR (no listening, no spectral comparison beyond the recipe differences), whether the pan clunk/latch reads as sheet metal.
