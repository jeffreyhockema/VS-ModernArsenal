# 0.510 art batch F: sound

Rows of [v051-asset-audit.md](v051-asset-audit.md) handled here: #15, #16, #26, #32 and the cheap P3 items. The auditor could not listen and neither could this batch: every judgment below rests on measurements (ffmpeg EBU R128 max momentary LUFS, 25 ms RMS envelopes, FFT centroid / roll-off, onset-aligned cross-correlation of the >1 kHz band). Spectral calls were kept conservative. Source recordings were re-downloaded with `tools/soundsrc/fetch.sh` (the v06g clips were already in `%TEMP%/ma-v06g-sounddl`; on this machine `fetch.sh` needs Windows `tar.exe` first on PATH for the 7z). The rebuilt masters of untouched recipes decode to the same PCM as the shipped ones, so only the intended files changed.

Checks: `loudness.js --check` OK; validate-json, validate-refs, completeness, check-guide-links, test-ballistics PASS; 624 unit tests pass; Release build OK; headless boot errors=0. `release.ps1 -Check` stops at the known lang-coverage failure (pre-existing), the remaining steps were run by hand.

## #15 double bang on the 1911 `A_34P` variants (fixed)
`A_34P` is a mid-distance take with a wall echo: crack (0-50 ms), a gap, then a slap-back 85 ms after the crack as loud as the crack. Both takes (1.541 and 6.655) have it, and so does `V_22P` (S&W 642 mid take, used by deagle-fire3 and sw27-fire3). `recipes.js` `midTake()` keeps only the crack of the mid take (first 60 ms, 20 ms fade) and takes the decay from the near take (A_42P / V_27P from +50 ms). `thompson-fire3` also used the PPSh burst take `P_32P` (a rattle every 50 ms); it now uses a single `P_30P` shot.

25 ms RMS envelope (dB, first windows, master before loudness):

| file | before | after |
|---|---|---|
| m1911-fire3 | -23 -45 -60 -34 -26 -27 -25 -24 (whoomp from window 4) | -11 -38 -49 -63 -59 -50 -36 -36 (fire1: -17 -35 -52 -66 -63) |
| thompson-fire1 | -21 -38 -58 -33 -25 -25 -26 -22 | -10 -30 -47 -58 -61 -52 -39 -33 |
| thompson-fire3 | pulses (-18 every 50 ms) | -11 -35 -56 -63 -64 -53 -39 -36 |
| ump45-fire3, deagle-fire3, sw27-fire1/3 | same shape | monotone decay like fire1/2 |

## #16 gore / bayonet / grenade handling levels (fixed)
New classes in `loudness.js`. Effective level = file M + 20 log10(call volume). Impacts now sit under the pistol (-28) that caused them; handling sits at the handling level.

| sound (call volume) | before M | after M | after, incl. volume |
|---|---|---|---|
| headshot-burst (0.95) | -19.5 | -30.1 | -30.5 |
| gib-splat (0.8-0.9) | -18.1 | -31.1 | -32.0 |
| gel-burst / melon-burst | -21.4 / -21.1 | -31.1 | -31.1 |
| flesh-heavy (0.75) | -22.7 | -29.0 | -31.5 |
| steel-ding | -18.9 | -28.9 | -28.9 |
| sever (0.9) / ichor-hit | -24.6 / -27.4 | -31.2 | -32.1 / -31.2 |
| grenade pin (0.8) | -22.9 | -30.1 | -32.0 |
| grenade bounce (1.0) | -21.8 | -29.1 | -29.1 |
| bayonet swish (0.7) | -18.8 | -31.2 | -34.3 |
| bayonet stab / break | -24.9 / -20.3 | -29.0 / -27.1 | same |
| tinnitus | -12.9 | -22.0 | -22.0 (explosion -15, ear-ring -21.8) |
| rocket-loop (0.6) | -18.1 | -22.1 | -26.5 |
| enbloc-ping (0.9) | -30.1 | -27.1 | -28.0 |

Also: the gore generator removes DC with a 20 Hz high-pass and low-passes ichor-hit at 9 kHz; tinnitus gets a slow beat and a third partial; flashbang true peak is -2.1 dBTP (was -0.7); `bullet-crack` call volume 1.0 -> 0.7 (`ClientBallistics.cs`).

## #26 M249 and grenade throw
- m249-fire: the shipped recording is distant and dull with a -46 dB noise plateau. Now the recording (gated, noise tail faded out) plus an AR-15 near-mic crack layer (`recipes.js` m249), tail 1.0 -> 0.8 s, class target -26 -> -24.5. Centroid 691 -> 774-958 Hz, energy >10 kHz -37 -> -25 dB, 99 % roll-off 3.6 -> 5.8-7.1 kHz, M -26.4 -> -24.6 (M4A1 -25.2).
- grenade-throw: 95 % of the energy was under 345 Hz (the sourced swishes are all sub-300 Hz rumble at any pitch). Now synthesized (`gen-bayonet-sounds.js`, 2 variants `grenade-throw1..2`: band-limited noise sweep 650-2700 Hz): centroid 212 -> 2300 Hz, share under 300 Hz 0 dB -> -28 dB, level -30.

## #32 variants, wiring, timbre
- fire1/fire2 near-copies: fire2 of m1911, m9 (another take, 10.656), m4a1, ak47, marlin336 and fire2/fire3 of mp5 now differ in pitch (0.94-1.10) and top-end EQ. Onset-aligned correlation (>1 kHz) fire1/fire2: m9 0.85 -> 0.56, m4a1 0.78 -> 0.54, m1911 0.68 -> 0.25, ak47 0.56 -> 0.23, marlin336 0.58 -> 0.50, mp5 0.47 -> 0.22 (fire1/3 0.61 -> 0.26).
- Shotguns eject `hull-eject` (FirearmEffects.Casing); casing/hull call volume 0.45 -> 0.7, range 10 -> 14 (audit #20).
- `revolver-cock` plays 0.09 s after each revolver shot (client clip legacy sound in FirearmClient.Actions.cs; other players hear it from FirearmServer.Actions.cs MechAfterShot, 110 ms later).
- dryfire x3, firemode x3, jam x2, unjam x2 variants; dry-fire and fire-mode clicks now use pitch randomisation.
- m79-fire: an unfiltered `shot_03` pop (hp 800) on top, tail 0.7 -> 0.6 s. The 99 % roll-off stays near 1.1-1.2 kHz because the thump dominates the spectrum, so this is a modest change; the shot remains dark by design. Ear check advised.
- Timbre (#13/#24): low shelf and/or 9 kHz low-pass on charge-rifle, lmg-belt, revolver-open/close/cock, break-close, pin; hp on rpg-load / m79-insert. Not done: a crest cap in the handling class (sample peaks still vary).

## P3 items
- BAR and Barrett got `reload-bar` and `reload-barrett` (item JSON via the sound fields in gen-v06g.js / gen.js).
- marlin39a soundRange 56 -> 40 (gen-v06g.js OVERRIDE).
- flashbang 2 variants, pin 2 variants; docs.js labels enbloc-ping correctly and describes lever, round-insert, break, hull-eject, revolver sounds; rocket-loop -22.
- Not done: bench-attach/bench-repair variants (the bench plays them with a plain PlaySoundAt without wildcard resolution), suppressed-heavy (#16), explosion crack layer (#22), wood-hit body (#21), a second steel-topple take, a listening pass on the v06g clips.

## Hand-offs
- `tools/merge/validate-json.js` (not owned): added `reload-bar`, `reload-barrett` to the sound whitelist (one token pair).
- `docs/DESIGN.md` section 9b still lists the old single-file names (`dryfire`, `firemode`, `jam`, `pin`, `flashbang`, `grenade-throw`); they are now numbered variants resolved by the wildcard.
- `tools/soundsrc/loudness-orig/` was updated for every rebuilt master; `release.ps1 -Sounds` without `SOUNDDL` keeps them.
- Nothing was listened to; an ear check is advised for the m249, m79, grenade-throw and the mid-take hybrids (A_34P crack + A_42P tail).
