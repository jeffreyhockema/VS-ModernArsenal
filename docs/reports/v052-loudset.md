# 0.520 louder gunshots: set B for an A/B listening test, and audible sound-test gains above 100 %

> **Outcome (v052-gunfire, 2026-11-28): set B rejected by the user on listening** ("The new B sounds were not good."). Set B, `design-loud.js`, the A/B switch, the comma key, the remap and the per-test preference were removed; the layered playback above 100 % (section 1) stays. The user then chose set A at the sound test's 300 % for all gunfire and a longer distance fall-off, both now shipped: [v052-gunfire.md](v052-gunfire.md). This report is kept as history; its scripts (`v052-loudset-run.ps1`, `-shots.js`) are gone with the feature.

Branch `v052-loudset` (from v051-integration @fabe5e0). The request, after the user tried the sound test: "the volume adjustment isn't making the sounds any louder than at 100 %. In general all of the gunshot sounds need to be louder... the vanilla explosions are definitely louder sounding. Something like the wind sound on a windy day about matches the sound of the .22 rounds."

**Nothing was listened to here** (no audio device; AutoShot mutes the game). Everything below is either *measured* (ffmpeg 4.3.1 EBU R128 on the encoded files, the generator's own meter, the client log) or *needs the user's ear* (marked "listen"). The new set does not replace anything: outside a sound-test session the shipped set A plays, unchanged and byte-identical.

## 1. Why 100 %+ was silent, and the layered preview (part 1)

`SoundParams.Volume` clamps to 0..1 and OpenAL clamps the source gain to 1 (decompiled, [v051-loudness.md](v051-loudness.md) section 1), so the sound test's 110-300 % multiplied a volume the engine then cut back to 1. A single voice cannot be louder.

**Layering**: when a sound-test gain above 100 % pushes a sound's volume over 1, it now plays as `n = ceil(volume)` identical voices (at most 3) at `volume / n` each: the wildcard is resolved once to one concrete numbered file (`SoundUtil.Concrete`), one pitch is drawn (the engine's own `0.75 + 0.5 x rand` when the call randomises pitch), and all voices start in the same frame at the same position. In-phase copies add coherently: 150 % = 2 voices at 0.75 = +3.5 dB, 200 % = +6 dB, 300 % = 3 voices at 1.0 = +9.5 dB. OpenAL Soft's output limiter (on by default) catches overs. It is an approximation ("layered preview (approximate)" under the sliders; the % text shows `x2` / `x3`): two OpenAL sources started in one frame are mixed from the same mixing update, so they are expected to be sample-aligned, but this was not verified on an audio device (listen: at 200 % a gunshot should be clearly louder, not flanged or doubled).

Where: `SoundUtil.PlayAt` (every gun, impact, gore and UI sound of the mod), `PlayUi` (n `LoadSound` voices), the explosion helper (client and the server fallback), the view-model reload keyframe sounds, and every direct `PlaySoundAt` site (gib, steel target, bench, holster client / server, gun rack, tripod, dummy) through the new `SoundUtil.PlayTunedAt`. Server-played sounds in singleplayer go through the same helper (the integrated server shares the gain table and sends n sound packets with one pitch; they arrive together). Not layered, still capped at 100 %: the rocket loop, tinnitus and ear ring (single long `LoadSound` voices whose volume is changed while they play). Outside a session (gain factor 1) the code path is exactly the old `PlaySoundAt` call. Each layered play logs `Sound test: layered <key> file <file> x<n> at <v> each (+<dB>)`. Unit tests: `LoudSetTests` (voices, per-voice volume, coherent sum, max 3).

## 2. Set B: louder by density (part 2)

`tools/soundsrc/design-loud.js` builds `sounds/weapon/loud/<same name>.ogg` for 82 files: the fire sounds of all 24 guns (incl. the Lewis gun, the M79 / M203 and the RPG-7 launch), the suppressed pistol / rifle classes and the distant variants (so the close-to-distant hand-over step stays as in set A). Input: the pristine masters in `tools/soundsrc/loudness-orig/weapon/` (peak -1 dBFS, before the loudness pass; the downloaded recordings were not needed). Output: mono 44.1 kHz Vorbis q5, `+bitexact`, ffmpeg 4.3.1 by full path (a re-run is byte-identical, checked).

Why density: a set-A master at full scale measures only -20..-25 LUFS-M because the 400 ms window is dominated by a 20-30 ms crack, and limiting the crack buys under 1 LU per 4 dB (v051-loudness section 3). Per caliber class the generator adds:

* **(a) body / boom**: the master's own 60-250 Hz band, saturated and gated to the body length, plus a designed thump (a sine gliding from 170 -> 95 Hz for the .22 down to 75 -> 36 Hz for the Barrett, with low-passed noise), 60-150 ms, starting 3 ms after the crack front so it does not stack on the crack peak.
* **(b) outdoor reflection tail**: FFT convolution of the crack with a synthetic impulse response per file (own seed, so the variants stay distinct): 2-6 diffuse early reflections (4 ms noise bursts between 25 ms and 40 % of the tail, never a clean slap-back, cf. audit #15), then a three-band exponentially decaying noise tail (low band T60 = class tail, mid 0.75x, top 0.35x: it darkens as it decays), high-passed at 70 Hz (110 Hz on full-auto guns). Tail T60: .22 0.4 s, pistol 0.7, SMG 0.5, magnum 0.85, M4A1 / AK 0.9, M249 0.75, Marlin 336 1.2, SCAR-H / BAR / Lewis 1.0, Garand / Model 70 / M40A3 1.5, shotguns 1.5, Barrett and RPG 2.0, M79 1.6; suppressed 0.3-0.35; distant 1.2-2.0.
* **(c) crack**: parallel compression (-24 dB, 5:1, 0.2 / 45 ms, 45 % wet; 20 % on the .22, 40 % on pistols) and tanh saturation: denser first 20-100 ms, crack still first and on top.
* **(d)** a look-ahead limiter on a 4x oversampled peak estimate (ceiling -1.6 dBFS, 1.5 ms, 60 ms release), drive 1.5 dB; every encoded file is re-measured and must be <= -1 dBTP.

The body + tail level ("density", +-12 dB around the class design) is searched per file at the fixed drive until the file hits its class target (JS K-weighted meter, verified against ffmpeg within 0.1 LU, then corrected on the encoded file). Only the dense masters (suppressed, distant, M79, some third variants) needed less than the minimum density and were simply set lower; no file needed more drive than 2.6 dB. The limiter's gain reduction at the loudest instant (crack + body + early tail summed) is 0-6.5 dB on most files and 7.6-9.6 dB on the SCAR-H, BAR fire2 and Barrett fire1 / fire2, whose dense starts stack highest; it recovers within about 60 ms (listen: whether those cracks keep their snap).

### Targets, justified against vanilla

Vanilla effective levels (v051-loudness section 2): bow release -21.9, arrow impact -21.2, heavy shield block -17.6 / -18.2, wolf howl -12, bear attack roar -10.8, ore bomb (small explosion) -12.1, medium / large explosion -9.2 / -10.6, near thunder -10.1; our explosion -11.7.

| Class | Set A M | Set B target | B measured (avg) | Change | Where it sits |
|---|---|---|---|---|---|
| .22 Marlin 39A | -24.7 | -19 | **-19.2** | +5.5 LU | 2.7 LU over a bow release, under a heavy shield block: still the quietest gun |
| pistols (M1911, M9) | -23.2 | -16.5 | **-16.6** | +6.6 | just over the heaviest vanilla hit (shield block -17.6) |
| SMGs (MP5, UMP45, Thompson) | -23.2 | -16.5 | **-16.7** | +6.6 | as pistols; 0.5 s tail for bursts |
| magnums (Deagle, S&W 27) | -22.5 | -15.5 | **-15.6** | +6.9 | |
| intermediate rifles (M4A1, AK-47) | -22.7 | -15 | **-15.1** | +7.6 | |
| M249 | -22.5 | -15 | **-15.1** | +7.4 | |
| Marlin 336 | -22.6 | -15 | **-15.2** | +7.5 | |
| full-power automatics (SCAR-H, BAR, Lewis) | -21.6 | -14 | **-14.1** | +7.5 | 2 LU under a wolf howl, 2-5 LU under the explosions |
| full-power rifles (Garand, Model 70, M40A3) | -21.5 | -14 | **-14.1** | +7.4 | |
| shotguns (R870, SPAS-12, Win 21) | -21.4 | -14 | **-14.2** | +7.3 | |
| Barrett M82 | -20.7 | -11.5 | **-11.6** | +9.1 | level with the ore bomb (-12.1) and a wolf howl, under the medium / large explosion and near thunder |
| RPG-7 launch | -15.7 | -12 | **-12.2** | +3.5 | under our explosion (-11.7) |
| M79 / M203 | -23.0 | -17 | **-17.0** | +6.0 | a thoomp under the rifles |
| suppressed pistol / rifle | -34.2 / -33.0 | -27.5 / -25.5 | **-27.6 / -25.6** | +6.6 / +7.4 | 11 / 10.5 LU under their class, as in A |
| distant pistol / rifle / heavy | -29.6 / -28.1 / -26.0 | -23 / -20.5 / -17.5 | **-23.1 / -20.5 / -17.5** | +6.5 / +7.6 / +8.5 | keeps the A hand-over step at 85 % of the range |

Ladder (`design-loud.js --check`, all pass): every file within +-1 LU of its target (all within 0.5), true peak <= -1.0 dBTP on every file, .22 < pistol < magnum < rifle < full-power < Barrett, SMG < rifle, shotgun < Barrett, rifle < RPG, M79 < rifle, distant pistol < rifle < heavy, suppressed >= 10 LU under their gun class, the Barrett the loudest and the .22 the quietest unsuppressed gun, and no class but the Barrett above the quietest vanilla explosion. 6 LU is roughly 1.5x as loud, 9 LU nearly 2x (10 LU per doubling).

What the numbers do not answer (listen): whether the .22 at -19 now beats "wind on a windy day" by enough (the leafy-wind file is -32 LUFS-M before the weather slider, so by file level the .22 was already 7 LU over it in set A: the user's impression is about character and density, which is what set B changes); whether the tails sound like "outdoors" or like a room; whether full-auto bursts (M249, Thompson, M4A1) smear; whether any crack lost its snap under the peak limiting (up to 9.6 dB on the SCAR-H and Barrett).

## 3. A vs B per file

M = max momentary (400 ms) LUFS of the file padded to 2 s, as `loudness.js`; S = max short-term (3 s, the whole shot); 100 ms = max K-weighted 100 ms loudness; TP = true peak dBTP; tail = time until the 10 ms RMS stays 40 dB under its maximum. `node tools/soundsrc/design-loud.js --measure --md` regenerates this table.

| File | Class | B target | M A -> B | S A -> B | 100 ms A -> B | TP A -> B | tail (-40 dB) A -> B | size A / B |
|---|---|---|---|---|---|---|---|---|
| `ak47-fire1` | intermediate rifle | -15 | -22.6 -> **-15.1** | -31.3 -> -23.8 | -16.6 -> -10.4 | -3.0 -> -1.3 | 0.40 -> 0.79 s | 14 / 15 KB |
| `ak47-fire2` | intermediate rifle | -15 | -22.6 -> **-15.1** | -31.4 -> -23.8 | -16.7 -> -11.2 | -2.8 -> -1.4 | 0.43 -> 0.78 s | 14 / 15 KB |
| `ak47-fire3` | intermediate rifle | -15 | -22.6 -> **-15.2** | -31.3 -> -23.8 | -16.6 -> -11.3 | -2.2 -> -1.7 | 0.42 -> 0.84 s | 14 / 15 KB |
| `bar-fire1` | full-power automatic | -14 | -21.8 -> **-14.1** | -30.6 -> -22.8 | -15.9 -> -10.7 | -1.8 -> -1.0 | 0.43 -> 0.71 s | 10 / 15 KB |
| `bar-fire2` | full-power automatic | -14 | -21.6 -> **-14.2** | -30.3 -> -22.8 | -15.7 -> -10.8 | -2.1 -> -1.5 | 0.43 -> 0.74 s | 10 / 15 KB |
| `bar-fire3` | full-power automatic | -14 | -21.7 -> **-14.2** | -30.4 -> -22.7 | -19.2 -> -11.8 | -4.6 -> -1.7 | 0.58 -> 0.82 s | 11 / 15 KB |
| `barrett-fire1` | barrett .50 | -11.5 | -20.6 -> **-11.6** | -29.3 -> -19.5 | -14.6 -> -10.7 | -1.7 -> -1.3 | 0.55 -> 1.58 s | 23 / 25 KB |
| `barrett-fire2` | barrett .50 | -11.5 | -20.9 -> **-11.5** | -29.6 -> -19.5 | -14.9 -> -10.6 | -1.9 -> -1.4 | 0.58 -> 1.66 s | 23 / 25 KB |
| `barrett-fire3` | barrett .50 | -11.5 | -20.6 -> **-11.6** | -29.1 -> -19.0 | -16.2 -> -10.3 | -4.9 -> -1.2 | 1.74 -> 2.10 s | 24 / 25 KB |
| `deagle-fire1` | magnum | -15.5 | -22.3 -> **-15.6** | -31.0 -> -24.2 | -16.4 -> -11.9 | -1.8 -> -1.6 | 0.59 -> 1.01 s | 17 / 17 KB |
| `deagle-fire2` | magnum | -15.5 | -22.6 -> **-15.6** | -31.3 -> -24.2 | -16.6 -> -10.8 | -3.2 -> -1.2 | 0.52 -> 1.01 s | 17 / 17 KB |
| `deagle-fire3` | magnum | -15.5 | -22.9 -> **-15.6** | -31.7 -> -24.2 | -16.9 -> -11.3 | -1.8 -> -1.4 | 0.52 -> 0.96 s | 16 / 17 KB |
| `distant-heavy1` | distant heavy | -17.5 | -26.0 -> **-17.5** | -33.0 -> -23.4 | -22.0 -> -14.2 | -7.7 -> -1.7 | 2.05 -> 2.56 s | 25 / 31 KB |
| `distant-heavy2` | distant heavy | -17.5 | -26.0 -> **-17.5** | -32.7 -> -22.3 | -24.1 -> -16.2 | -9.7 -> -4.2 | 2.73 -> 3.08 s | 22 / 26 KB |
| `distant-pistol1` | distant pistol | -23 | -29.6 -> **-23.1** | -38.3 -> -31.7 | -24.5 -> -19.0 | -9.7 -> -7.0 | 0.67 -> 0.88 s | 12 / 16 KB |
| `distant-pistol2` | distant pistol | -23 | -29.6 -> **-23.1** | -38.3 -> -31.8 | -24.3 -> -18.7 | -7.9 -> -5.8 | 0.54 -> 0.76 s | 12 / 15 KB |
| `distant-rifle1` | distant rifle | -20.5 | -28.1 -> **-20.5** | -35.9 -> -27.7 | -25.4 -> -19.0 | -8.2 -> -5.1 | 1.31 -> 1.57 s | 19 / 23 KB |
| `distant-rifle2` | distant rifle | -20.5 | -28.0 -> **-20.5** | -36.0 -> -27.8 | -25.4 -> -18.7 | -9.1 -> -5.2 | 1.41 -> 1.66 s | 19 / 24 KB |
| `garand-fire1` | full-power rifle | -14 | -21.8 -> **-14.1** | -30.5 -> -22.7 | -15.8 -> -11.7 | -2.0 -> -1.5 | 0.43 -> 0.99 s | 15 / 19 KB |
| `garand-fire2` | full-power rifle | -14 | -21.7 -> **-14.1** | -30.4 -> -22.7 | -15.8 -> -11.6 | -1.8 -> -1.5 | 0.45 -> 1.06 s | 15 / 19 KB |
| `garand-fire3` | full-power rifle | -14 | -21.6 -> **-14.1** | -30.3 -> -22.2 | -18.5 -> -12.0 | -2.7 -> -1.2 | 1.06 -> 1.33 s | 16 / 20 KB |
| `lewis-fire1` | full-power automatic | -14 | -21.5 -> **-14.1** | -30.2 -> -22.6 | -17.5 -> -11.8 | -3.7 -> -1.0 | 0.61 -> 0.82 s | 10 / 15 KB |
| `lewis-fire2` | full-power automatic | -14 | -21.6 -> **-14.1** | -30.3 -> -22.6 | -17.4 -> -11.8 | -5.1 -> -1.5 | 0.60 -> 0.83 s | 10 / 15 KB |
| `lewis-fire3` | full-power automatic | -14 | -21.6 -> **-14.1** | -30.4 -> -22.8 | -16.0 -> -11.1 | -2.1 -> -1.5 | 0.37 -> 0.66 s | 10 / 15 KB |
| `m1911-fire1` | pistol | -16.5 | -23.1 -> **-16.7** | -31.8 -> -25.4 | -17.2 -> -12.0 | -2.6 -> -1.3 | 0.48 -> 0.78 s | 12 / 13 KB |
| `m1911-fire2` | pistol | -16.5 | -23.2 -> **-16.6** | -31.9 -> -25.3 | -17.2 -> -12.3 | -3.1 -> -1.2 | 0.55 -> 0.76 s | 12 / 14 KB |
| `m1911-fire3` | pistol | -16.5 | -22.8 -> **-16.6** | -31.5 -> -25.3 | -16.9 -> -12.5 | -1.6 -> -1.1 | 0.52 -> 0.78 s | 13 / 14 KB |
| `m249-fire1` | lmg 5.56 | -15 | -22.7 -> **-15.2** | -31.4 -> -23.8 | -16.9 -> -11.4 | -2.0 -> -2.0 | 0.49 -> 0.74 s | 11 / 13 KB |
| `m249-fire2` | lmg 5.56 | -15 | -22.5 -> **-15.1** | -31.3 -> -23.8 | -16.9 -> -11.4 | -2.2 -> -1.3 | 0.53 -> 0.75 s | 11 / 13 KB |
| `m249-fire3` | lmg 5.56 | -15 | -22.3 -> **-15.1** | -31.1 -> -23.8 | -16.7 -> -11.1 | -1.5 -> -1.3 | 0.54 -> 0.70 s | 11 / 13 KB |
| `m40a3-fire1` | full-power rifle | -14 | -21.2 -> **-14.1** | -30.0 -> -22.7 | -15.4 -> -11.4 | -1.3 -> -1.1 | 0.50 -> 1.08 s | 21 / 21 KB |
| `m40a3-fire2` | full-power rifle | -14 | -21.2 -> **-14.1** | -30.0 -> -22.7 | -15.3 -> -11.7 | -1.6 -> -1.4 | 0.45 -> 1.04 s | 20 / 21 KB |
| `m40a3-fire3` | full-power rifle | -14 | -21.2 -> **-14.2** | -29.8 -> -22.1 | -18.7 -> -11.7 | -3.8 -> -1.3 | 1.54 -> 1.66 s | 21 / 22 KB |
| `m4a1-fire1` | intermediate rifle | -15 | -22.9 -> **-15.1** | -31.7 -> -23.8 | -17.0 -> -11.9 | -1.6 -> -1.8 | 0.44 -> 0.87 s | 13 / 15 KB |
| `m4a1-fire2` | intermediate rifle | -15 | -22.9 -> **-15.1** | -31.6 -> -23.8 | -16.9 -> -11.2 | -2.1 -> -1.3 | 0.47 -> 0.89 s | 13 / 15 KB |
| `m4a1-fire3` | intermediate rifle | -15 | -22.6 -> **-15.1** | -31.3 -> -23.3 | -19.9 -> -12.1 | -3.2 -> -1.0 | 0.93 -> 1.04 s | 14 / 16 KB |
| `m79-fire1` | grenade launcher | -17 | -23.0 -> **-17.1** | -31.7 -> -25.5 | -19.7 -> -14.8 | -8.4 -> -6.1 | 0.56 -> 1.02 s | 8 / 15 KB |
| `m79-fire2` | grenade launcher | -17 | -23.0 -> **-17.0** | -31.7 -> -25.5 | -18.7 -> -13.7 | -8.1 -> -4.5 | 0.55 -> 0.97 s | 8 / 15 KB |
| `m79-fire3` | grenade launcher | -17 | -23.0 -> **-17.0** | -31.7 -> -25.5 | -19.3 -> -14.4 | -10.1 -> -6.9 | 0.56 -> 1.04 s | 8 / 15 KB |
| `m9-fire1` | pistol | -16.5 | -23.2 -> **-16.7** | -32.0 -> -25.5 | -17.2 -> -12.4 | -1.7 -> -1.4 | 0.34 -> 0.60 s | 11 / 13 KB |
| `m9-fire2` | pistol | -16.5 | -23.2 -> **-16.6** | -31.9 -> -25.3 | -17.2 -> -11.9 | -1.8 -> -1.2 | 0.35 -> 0.64 s | 11 / 13 KB |
| `m9-fire3` | pistol | -16.5 | -23.6 -> **-16.6** | -32.4 -> -25.3 | -18.3 -> -13.0 | -1.6 -> -1.2 | 0.59 -> 0.74 s | 11 / 13 KB |
| `marlin336-fire1` | lever rifle .30-30 | -15 | -22.6 -> **-15.2** | -31.4 -> -23.8 | -16.6 -> -11.7 | -2.0 -> -1.7 | 0.34 -> 0.81 s | 14 / 17 KB |
| `marlin336-fire2` | lever rifle .30-30 | -15 | -22.7 -> **-15.1** | -31.5 -> -23.8 | -16.7 -> -11.5 | -2.2 -> -1.7 | 0.30 -> 0.83 s | 14 / 17 KB |
| `marlin336-fire3` | lever rifle .30-30 | -15 | -22.6 -> **-15.2** | -31.3 -> -23.4 | -20.0 -> -12.7 | -2.7 -> -1.7 | 1.02 -> 1.26 s | 15 / 18 KB |
| `marlin39a-fire1` | rimfire .22 | -19 | -24.7 -> **-19.2** | -33.4 -> -27.9 | -19.2 -> -14.8 | -2.6 -> -1.1 | 0.38 -> 0.50 s | 9 / 11 KB |
| `marlin39a-fire2` | rimfire .22 | -19 | -24.7 -> **-19.2** | -33.4 -> -27.9 | -22.0 -> -16.1 | -3.2 -> -1.1 | 0.37 -> 0.43 s | 9 / 11 KB |
| `marlin39a-fire3` | rimfire .22 | -19 | -24.7 -> **-19.2** | -33.4 -> -28.0 | -19.8 -> -15.0 | -6.9 -> -3.5 | 0.39 -> 0.47 s | 9 / 11 KB |
| `model70-fire1` | full-power rifle | -14 | -21.9 -> **-14.1** | -30.6 -> -22.7 | -15.9 -> -12.3 | -1.7 -> -1.4 | 0.44 -> 1.09 s | 17 / 20 KB |
| `model70-fire2` | full-power rifle | -14 | -21.5 -> **-14.1** | -30.3 -> -22.7 | -15.6 -> -11.2 | -2.5 -> -1.2 | 0.41 -> 1.05 s | 17 / 20 KB |
| `model70-fire3` | full-power rifle | -14 | -21.6 -> **-14.1** | -30.3 -> -21.9 | -18.3 -> -12.0 | -2.6 -> -1.2 | 1.24 -> 1.47 s | 18 / 20 KB |
| `mp5-fire1` | smg | -16.5 | -23.1 -> **-16.7** | -31.9 -> -25.5 | -17.2 -> -12.3 | -1.9 -> -1.6 | 0.32 -> 0.55 s | 9 / 11 KB |
| `mp5-fire2` | smg | -16.5 | -23.1 -> **-16.7** | -31.9 -> -25.4 | -17.2 -> -12.2 | -1.4 -> -1.2 | 0.35 -> 0.54 s | 9 / 11 KB |
| `mp5-fire3` | smg | -16.5 | -23.3 -> **-16.7** | -32.0 -> -25.4 | -17.3 -> -12.1 | -2.0 -> -1.5 | 0.35 -> 0.55 s | 9 / 11 KB |
| `r870-fire1` | shotgun | -14 | -21.3 -> **-14.1** | -30.0 -> -22.6 | -15.4 -> -11.4 | -1.6 -> -1.0 | 0.81 -> 1.27 s | 18 / 20 KB |
| `r870-fire2` | shotgun | -14 | -21.6 -> **-14.2** | -30.3 -> -22.7 | -15.7 -> -12.2 | -1.5 -> -1.5 | 0.81 -> 1.27 s | 18 / 20 KB |
| `r870-fire3` | shotgun | -14 | -21.7 -> **-14.2** | -30.2 -> -21.7 | -18.5 -> -13.0 | -1.4 -> -1.5 | 1.34 -> 1.63 s | 18 / 21 KB |
| `rpg7-fire1` | rpg launch | -12 | -15.8 -> **-12.1** | -24.3 -> -20.0 | -13.5 -> -10.1 | -1.4 -> -1.1 | 1.42 -> 1.81 s | 21 / 23 KB |
| `rpg7-fire2` | rpg launch | -12 | -15.6 -> **-12.1** | -24.1 -> -20.3 | -11.5 -> -8.9 | -2.0 -> -1.3 | 1.40 -> 1.91 s | 22 / 24 KB |
| `rpg7-fire3` | rpg launch | -12 | -15.7 -> **-12.3** | -24.3 -> -20.2 | -11.9 -> -9.4 | -2.0 -> -1.1 | 1.26 -> 1.79 s | 20 / 23 KB |
| `scarh-fire1` | full-power automatic | -14 | -21.5 -> **-14.1** | -30.3 -> -22.7 | -15.6 -> -10.9 | -1.7 -> -1.4 | 0.45 -> 1.02 s | 16 / 16 KB |
| `scarh-fire2` | full-power automatic | -14 | -21.5 -> **-14.1** | -30.3 -> -22.8 | -15.6 -> -10.6 | -2.2 -> -1.4 | 0.37 -> 0.98 s | 16 / 16 KB |
| `scarh-fire3` | full-power automatic | -14 | -21.7 -> **-14.2** | -30.5 -> -22.8 | -15.8 -> -10.7 | -1.7 -> -1.2 | 0.45 -> 1.02 s | 16 / 16 KB |
| `spas12-fire1` | shotgun | -14 | -21.6 -> **-14.1** | -30.4 -> -22.7 | -15.7 -> -11.7 | -1.7 -> -1.6 | 0.69 -> 1.20 s | 17 / 20 KB |
| `spas12-fire2` | shotgun | -14 | -21.8 -> **-14.2** | -30.5 -> -22.7 | -15.9 -> -11.3 | -1.5 -> -1.8 | 0.86 -> 1.28 s | 17 / 20 KB |
| `spas12-fire3` | shotgun | -14 | -21.7 -> **-14.2** | -30.3 -> -21.7 | -18.0 -> -12.7 | -2.3 -> -1.2 | 1.20 -> 1.46 s | 18 / 21 KB |
| `suppressed-pistol1` | suppressed pistol | -27.5 | -34.2 -> **-27.5** | -42.9 -> -36.3 | -28.4 -> -23.0 | -10.6 -> -7.0 | 0.34 -> 0.38 s | 7 / 8 KB |
| `suppressed-pistol2` | suppressed pistol | -27.5 | -34.1 -> **-27.6** | -42.9 -> -36.4 | -28.9 -> -23.4 | -14.5 -> -12.0 | 0.36 -> 0.41 s | 7 / 8 KB |
| `suppressed-rifle1` | suppressed rifle | -25.5 | -33.1 -> **-25.6** | -41.9 -> -34.3 | -30.1 -> -22.9 | -13.0 -> -10.0 | 0.44 -> 0.50 s | 8 / 9 KB |
| `suppressed-rifle2` | suppressed rifle | -25.5 | -33.0 -> **-25.6** | -41.7 -> -34.3 | -29.3 -> -23.1 | -12.3 -> -9.7 | 0.42 -> 0.51 s | 8 / 9 KB |
| `sw27-fire1` | magnum | -15.5 | -22.2 -> **-15.6** | -31.0 -> -24.3 | -16.2 -> -11.8 | -1.3 -> -1.2 | 0.38 -> 0.74 s | 13 / 15 KB |
| `sw27-fire2` | magnum | -15.5 | -22.8 -> **-15.6** | -31.6 -> -24.3 | -16.9 -> -11.7 | -2.0 -> -1.3 | 0.45 -> 0.78 s | 13 / 15 KB |
| `sw27-fire3` | magnum | -15.5 | -22.4 -> **-15.6** | -31.1 -> -24.4 | -16.4 -> -11.5 | -1.4 -> -1.1 | 0.37 -> 0.70 s | 12 / 15 KB |
| `thompson-fire1` | smg | -16.5 | -23.2 -> **-16.6** | -31.9 -> -25.3 | -17.2 -> -11.5 | -2.1 -> -1.6 | 0.42 -> 0.62 s | 10 / 12 KB |
| `thompson-fire2` | smg | -16.5 | -23.3 -> **-16.6** | -32.1 -> -25.3 | -17.4 -> -11.8 | -1.7 -> -1.3 | 0.44 -> 0.59 s | 10 / 11 KB |
| `thompson-fire3` | smg | -16.5 | -23.4 -> **-16.7** | -32.1 -> -25.4 | -17.5 -> -12.3 | -1.5 -> -2.0 | 0.44 -> 0.65 s | 10 / 12 KB |
| `ump45-fire1` | smg | -16.5 | -23.2 -> **-16.7** | -32.0 -> -25.4 | -17.3 -> -12.2 | -2.8 -> -1.1 | 0.49 -> 0.66 s | 10 / 11 KB |
| `ump45-fire2` | smg | -16.5 | -23.3 -> **-16.7** | -32.0 -> -25.4 | -17.3 -> -11.8 | -4.2 -> -1.3 | 0.48 -> 0.61 s | 10 / 12 KB |
| `ump45-fire3` | smg | -16.5 | -23.2 -> **-16.7** | -32.0 -> -25.4 | -17.3 -> -11.8 | -3.4 -> -1.1 | 0.47 -> 0.65 s | 10 / 12 KB |
| `win21-fire1` | shotgun | -14 | -21.2 -> **-14.2** | -30.0 -> -22.7 | -15.3 -> -11.4 | -2.0 -> -1.6 | 0.72 -> 1.30 s | 20 / 21 KB |
| `win21-fire2` | shotgun | -14 | -20.8 -> **-14.2** | -29.5 -> -22.6 | -15.0 -> -11.1 | -1.6 -> -1.5 | 0.92 -> 1.45 s | 20 / 21 KB |
| `win21-fire3` | shotgun | -14 | -21.1 -> **-14.1** | -29.7 -> -22.1 | -16.9 -> -12.9 | -2.4 -> -1.2 | 1.39 -> 1.59 s | 20 / 21 KB |

| Class | files | M A (avg) | M B (avg) | B target | gain |
|---|---|---|---|---|---|
| suppressed pistol | 2 | -34.2 | **-27.6** | -27.5 | +6.6 LU |
| suppressed rifle | 2 | -33.0 | **-25.6** | -25.5 | +7.4 LU |
| distant pistol | 2 | -29.6 | **-23.1** | -23 | +6.5 LU |
| distant rifle | 2 | -28.1 | **-20.5** | -20.5 | +7.6 LU |
| rimfire .22 | 3 | -24.7 | **-19.2** | -19 | +5.5 LU |
| distant heavy | 2 | -26.0 | **-17.5** | -17.5 | +8.5 LU |
| grenade launcher | 3 | -23.0 | **-17.0** | -17 | +6.0 LU |
| smg | 9 | -23.2 | **-16.7** | -16.5 | +6.6 LU |
| pistol | 6 | -23.2 | **-16.6** | -16.5 | +6.6 LU |
| magnum | 6 | -22.5 | **-15.6** | -15.5 | +6.9 LU |
| lever rifle .30-30 | 3 | -22.6 | **-15.2** | -15 | +7.5 LU |
| lmg 5.56 | 3 | -22.5 | **-15.1** | -15 | +7.4 LU |
| intermediate rifle | 6 | -22.7 | **-15.1** | -15 | +7.6 LU |
| shotgun | 9 | -21.4 | **-14.2** | -14 | +7.3 LU |
| full-power automatic | 9 | -21.6 | **-14.1** | -14 | +7.5 LU |
| full-power rifle | 9 | -21.5 | **-14.1** | -14 | +7.4 LU |
| rpg launch | 3 | -15.7 | **-12.2** | -12 | +3.5 LU |
| barrett .50 | 3 | -20.7 | **-11.6** | -11.5 | +9.1 LU |

Sheets (waveform over spectrogram, A on top, B below, both on a 2.6 s axis, 0-12 kHz): [.22 Marlin 39A](img/v052-loudset/marlin39a-fire1.jpg), [M1911](img/v052-loudset/m1911-fire1.jpg), [M4A1](img/v052-loudset/m4a1-fire1.jpg), [M40A3](img/v052-loudset/m40a3-fire1.jpg), [Remington 870](img/v052-loudset/r870-fire1.jpg), [Barrett](img/v052-loudset/barrett-fire1.jpg) (`--sheets`). They show the crack kept at the front, the body filling the first 100-150 ms and the tail spreading the energy to 0.5-2 s; the A spectrogram's energy is almost all in the first 50 ms.

## 4. A/B switching (part 3)

* Panel: a row "Gunshot set: **A (current)** / **B (loud)**" (with the bound key shown) and "Preferred here: A / B / -" per test. The HUD strip shows "Set A" / "Set B (loud)" and `, set A/B`.
* Hotkey **,** (comma, `modernarsenal-soundtest-set`, rebindable, CharacterControls, acts only while a session runs). "/" was suggested but is vanilla's server-command key (`beginservercommand`, API_NOTES section 12); comma is free in vanilla and in our list, and it is in the key-conflict check (`KeyConflicts.OurCodes`).
* `SoundUtil.LoudSet` (true only while a session is active and B is selected): `SoundUtil.Resolve` maps `modernarsenal:sounds/weapon/<x>` to `.../weapon/loud/<x>` when that file or its numbered variants exist (client side only; separate cache entry). This covers own and remote shots, suppressed and distant shots and the Play buttons. The sound-test gain is still looked up by the set-A key, so a tuned gain applies to both sets.
* Saved in `ModConfig/modernarsenal-soundtest.json`: `GunshotSet` ("A" / "B", the session's choice) and per test `PreferredSet` ("A", "B" or ""). `soundtest-report.js` adds a "Preferred set" column and a section that counts the preferences and proposes adopting B, mixing per gun, or keeping A.
* Ending the session (or leaving the world) turns set B off: outside a session set A always plays. No default changed.

Validators: `validate-completeness.js` accepts `sounds/weapon/loud/<x>.ogg` exactly when `sounds/weapon/<x>.ogg` exists (an explicit rule; a loud file without an A twin is an error). `loudness.js` skips the loud folder (it neither measures, levels nor copies it into `loudness-orig/`). The sound-test coverage unit test skips it and `LoudSetTests` instead requires every set-A fire / suppressed / distant file to have a B twin and vice versa.

## 5. In-game check (AutoShot)

`powershell -File tools/shapepreview/autoshot/v052-loudset-run.ps1` (own data path `%TEMP%\ma-loudset\vsclient`, BuildTag `loudset`, inside `%TEMP%\ma-autoshot.lock`, `-Cleanup` and lock removal in `finally`; 17 shots at 1600x900, GUI scale 1.5). AutoShot mutes the game, so "played" means the mod asked the engine to play that file: the log lines below come from our code after the A/B resolution and the voice split, which is what this check is about. Client log (`client-main.log`), in order:

```
Sound test: session started (38 tests, 0 tuned sounds, apply=True, gunshot set A)
Sound test: gunshot set B (loud, sounds/weapon/loud/)
Sound test: gain weapon/m4a1-fire = 250 % (+8.0 dB)
Sound test: m4a1 preferred set = B
Sound test: played weapon/m4a1-fire gain 2.50 (+8.0 dB)                                                       (a real shot, set B)
Sound test: layered weapon/loud/m4a1-fire file modernarsenal:sounds/weapon/loud/m4a1-fire3 x3 at 0.83 each (+8.0 dB)
Sound test: preview weapon/m4a1-fire at 10 m, range 96, gain 2.50, set B -> modernarsenal:sounds/weapon/loud/m4a1-fire*
Sound test: layered weapon/loud/m4a1-fire file modernarsenal:sounds/weapon/loud/m4a1-fire2 x3 at 0.83 each (+8.0 dB)   (the Play button)
Sound test: gunshot set A (current)                                                                            (the , key handler)
Sound test: layered weapon/m4a1-fire file modernarsenal:sounds/weapon/m4a1-fire2 x3 at 0.83 each (+8.0 dB)     (a shot, set A)
Sound test: gain weapon/m4a1-fire = 150 % (+3.5 dB)
Sound test: layered weapon/m4a1-fire file modernarsenal:sounds/weapon/m4a1-fire1 x2 at 0.75 each (+3.5 dB)     (2 voices)
Sound test: gain weapon/m4a1-fire = 100 % (+0.0 dB)
Sound test: gunshot set B (loud, sounds/weapon/loud/)
Sound test: played weapon/m4a1-fire gain 1.00 (+0.0 dB)                                                       (100 %: one voice, no layering)
Sound test: session ended
```

So: with set B the shot and the Play button resolve to `weapon/loud/`, with set A to the shipped files; 250 % plays 3 voices of one concrete variant at 0.83, 150 % 2 voices at 0.75, 100 % a single plain call. The casing sound in the same frames stayed `gain 1.00`, unlayered. No warning or error from the mod; the only exception in the log is the known vanilla `GuiScreenRunningGame.RenderToPrimary` NullReferenceException of the harness's soft exit after "Exit request by client" (see gore-w2.md). Not checked in game: a layered play of a server-sent sound (unit-tested math, same helper).

Screenshots: the [panel](img/v052-loudset/panel-1600x900.jpg) with the new "Gunshot set" row (A selected, the key, "Preferred here"), the layered-preview note under the sliders; the HUD strip with [set B at 250 %](img/v052-loudset/hud-setB-250pct.jpg) (`Set B (loud)`, `250 % (+8.0 dB) x3`, `, set A/B`) and [after toggling back (the , key handler)](img/v052-loudset/hud-setA.jpg) (`Set A`). The harness closes the panel after each UI shot, so the panel with B selected was not captured in this round; the shot list now reopens it (`panel_m4a1_setB`) for the next run.

## 6. Checks

* `node tools/merge/validate-json.js` OK; `validate-refs.js` 0 errors; `validate-completeness.js` 0 errors (the loud files are not orphans); `tools/lang/check-guide-links.js` 846 links, 0 broken; `tools/datagen/test-ballistics.js` passed; `node tools/datagen/merge-lang.js` added the 12 keys of `docs/lang-keys-v052-loudset.json` (English only, like the other dev-tool strings); its `--check` reports "out of date (0 to add, 0 to override)" on this Windows checkout only because git's autocrlf gives `en.json` CRLF line endings while the tool writes LF (no content difference, as on the base commit).
* `node tools/soundsrc/loudness.js --check` OK and `git status` shows no change to any set-A file (byte-identical); `node tools/soundsrc/design-loud.js --check` OK (82 files).
* `dotnet test`: 727 passed (706 + 21 new in `LoudSetTests`).
* `build.ps1`: 0 errors, `dist/modernarsenal_0.520.0-pre.1.zip` 10972 KB; `boot-test.ps1 -FailOnError`: errors=0.
* **Zip size**: +1.3 MB (82 loud entries, 1297 KB compressed; set B is 1359 KB on disk against 1159 KB for the same 82 set-A files), about +13 % of the mod zip. If B is adopted for good it replaces A and the growth is about +0.2 MB.

## 7. What to listen for (the user)

1. Open the sound test (K), pick the M4A1 test, close the panel and shoot, pressing **,** between bursts: A vs B. Then a .22, an M1911, the Model 70, the R870 and the Barrett. Mark "Preferred here" per test.
2. Next to the vanilla buttons: a B Barrett next to "small explosion" should be about level; a B rifle a little under; a B .22 clearly above a bow release.
3. Full auto (M249, Thompson, MP5) in B: no droning wash between shots.
4. Distances 10 / 30 / 100 m with the Play buttons: B should stay more present at 30-100 m.
5. Any gain at 150-300 %: louder, without a phasey double. If 300 % sounds distorted, that is OpenAL's limiter; the layering is a preview, not a final level.
6. Then `node tools/soundsrc/soundtest-report.js %APPDATA%\VintagestoryData\ModConfig\modernarsenal-soundtest.json` gives the A/B tally and the proposal.
