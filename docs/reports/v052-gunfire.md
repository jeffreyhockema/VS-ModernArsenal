# 0.520 gunfire: the sound test's 300 % baked in, and shots that carry three times as far

Branch `v052-gunfire` (from v051-integration @1d6c2ec). The user listened in the in-game sound test and decided:

1. "The new B sounds were not good." -> the louder designed set B ([v052-loudset.md](v052-loudset.md)) is removed.
2. "Let's just set all the gunfire to 300 %." -> the sound test's 300 % (three identical voices at volume 1, +9.54 dB, summed in OpenAL) is now the shipped level of every gunshot.
3. "I can't hear the sounds at all at 100 m, but I should be able to hear it at 100 m at the level currently audible at the 30 m test." -> the gunfire distance curve is stretched by 10/3: the level at 100 m is the old level at 30 m, at 33 m the old 10 m.

**Nothing was listened to here** (no audio device; AutoShot runs silent). Everything below is *measured* (ffmpeg 4.3.1 EBU R128 on the encoded files, a K-weighted meter checked against it within 0.05 LU, a sample-accurate model of OpenAL Soft's limiter, the decompiled engine, the OpenAL source state read back in the real client) or *needs the user's ear* (section 8).

## 1. Set B removed

Deleted: `sounds/weapon/loud/` (82 files), `tools/soundsrc/design-loud.js`, the AutoShot scripts `v052-loudset-run.ps1` / `-shots.js`, the A/B toggle in the panel, the comma hotkey (`modernarsenal-soundtest-set`, also out of `KeyConflicts`), `SoundUtil.LoudSet` / `LoudPath` / the remap in `Resolve`, the per-test preference (`PreferredSet`) and the session's `GunshotSet`, the `validate-completeness.js` exception for the loud folder, the loud-folder skip in `loudness.js`, the ten set-B lang keys (en.json and `docs/lang-keys-v052-loudset.json`), the B-only unit tests (the remap theory, `LoudSetIsOffByDefault`, the twin-file and key tests) and the A/B part of `soundtest-report.js`. Old `modernarsenal-soundtest.json` files that still contain `GunshotSet` / `PreferredSet` load without errors (Newtonsoft ignores unknown members; unit test `AnOldFileWithTheRemovedSetBFieldsStillLoads`). **Kept**: the layered playback above 100 % (it is how the user tunes), its tests (now `LayeredPlaybackTests`) and its two lang keys. [v052-loudset.md](v052-loudset.md) keeps its content with an "Outcome: rejected on listening" note.

## 2. Engine and OpenAL facts (decompiled / read, sources)

| Question | Answer | Source |
|---|---|---|
| Can a mod set the rolloff per sound? | **No field for it.** `SoundParams` has `Location, Position, RelativePosition, ShouldLoop, DisposeOnFinish, Pitch, LowPassFilter, ReverbDecayTime, ReferenceDistance (default 3), Volume (setter clamps 0..1), Range (default 32), SoundType`. | VintagestoryAPI 1.22.7 `Vintagestory.API.Client.SoundParams` (ilspycmd) |
| How is the final gain computed? | `createSoundSource`: `AL.DistanceModel(AL_EXPONENT_DISTANCE_CLAMPED)`, `AL_ROLLOFF_FACTOR = -ln(0.01) / ln(Range)`, `AL_REFERENCE_DISTANCE = ReferenceDistance != 3 ? ReferenceDistance : max(3, sqrt(Range) - 2)`, `AL_MAX_DISTANCE = 9999`, `AL_GAIN = Volume x GlobalVolume` (the Sound slider / 100). Gain at distance d = (max(d, ref) / ref)^-rolloff, then OpenAL clamps to 1. | VintagestoryLib `Vintagestory.Client.LoadedSoundNative.createSoundSource` |
| Where is a sound cut off? | Only `PlaySoundAtInternal` skips it (listener further than `range`), and it returns at once when the Sound slider is 0 or 250 sounds play. `LoadSound(SoundParams)` has no range test: the source plays at any distance on its curve. Under water `PlaySoundAt` adds the 0.06 low-pass, `LoadSound` only the pitch offset; both add the room reverb. | VintagestoryLib `ClientMain.PlaySoundAtInternal`, `StartPlaying`, `LoadSound` |
| Random pitch | `RandomPitch() = 0.75 + 0.5 x rand`. | VintagestoryLib `GameMain.RandomPitch` |
| OpenAL Soft version and limiter | `Lib/OpenAL32.dll` is OpenAL Soft 1.23.0 (v051-loudness). The output limiter (`CreateDeviceLimiter`) is a `Compressor` with AutoKnee, AutoAttack, AutoRelease, AutoPostGain, AutoDeclip; look-ahead 1 ms, hold 2 ms, pre / post gain 0 dB, ratio infinity, knee 0 dB, attack 20 ms, release 200 ms; threshold = full scale of the output format (0 dBFS for float / 32-bit, -0.0003 dB for 16-bit). The gain computer works in the log domain on a 2 ms sliding peak hold read 1 ms ahead; attack and release are scaled by the squared crest factor of 200 ms peak / RMS detectors (t_att = 2 x 20 ms / crest^2, t_rel = 2 x 200 ms / crest^2 - t_att), the post gain follows a 2 s average of the gain deviation and declipping lowers it whenever the delayed sample would still exceed the threshold. | OpenAL Soft 1.23.0 `alc/alc.cpp` (`CreateDeviceLimiter`, `UpdateDeviceParams`), `core/mastering.cpp` (`Compressor::Create`, `CrestDetector`, `PeakHoldDetector`, `GainCompressor`) |
| Is the limiter on in Vintage Story? | **Not certain.** VS creates its context with only the HRTF attributes (`ALC_HRTF_SOFT`, `ALC_OUTPUT_MODE_SOFT`), never `ALC_OUTPUT_LIMITER_SOFT`, and there is no `alsoft.ini` on this machine. OpenAL Soft 1.23 then enables the limiter only for integer output formats; the default sample type is float (`DevFmtTypeDefault = DevFmtFloat`) and WASAPI shared mode accepts float, so on a typical Windows setup the limiter is probably **off** and the summed overs go to the Windows audio engine as float (which then clamps or limits them at the endpoint). The bake models the OpenAL limiter as the task asked; section 3 also gives the hard-clip bracket. | `AudioOpenAl` (VintagestoryLib), `alc.cpp` 2244-2296, `core/devformat.h`, `alc/backends/wasapi.cpp` |

Two further approximations of "what the user heard": a centred mono source is panned to both stereo channels at about -3 dB each (OpenAL Soft's pan law), so the overs at the device were about 3 dB smaller than in a mono model; and the user's ears and speakers, not a meter, judged the result.

## 3. The bake: +9.54 dB through the OpenAL limiter, from the masters

**Pipeline** (`tools/soundsrc/loudness.js`, CLASSES rows with `{ pre, bake }`): stage 1 is the old pass unchanged (gain search to the class's old level `pre`, `alimiter` -2 dBFS); it is rendered as float from the pristine master in `loudness-orig/` (`--apply --stage1` writes it encoded instead: **all 82 gunfire files and every other sound came out byte-identical to the committed files**, so the ladder is reproducible). Stage 2 (`bake: 'x3'`): x3 amplitude (+9.54 dB), the OpenAL Soft 1.23 limiter model (`tools/soundsrc/openal-limiter.js`, a sample-by-sample port of the code above, mono, 44.1 kHz, starting from 100 ms of silence), threshold -0.8 dBFS lowered per file until the encode is <= -1 dBTP (final thresholds -0.8 to -2.3 dBFS), then one Vorbis q5 encode (`+bitexact`, a re-run is byte-identical). Suppressed and distant files (`bake: 'follow'`) take the same limiter with the gain that lifts them exactly as much as their close class (`ref`: pistol, rifle, Barrett), which keeps the suppressed gap (`--check`: >= 10 LU) and the near-to-distant hand-over. ffmpeg is pinned to `C:/ProgramData/miniconda3/Library/bin/ffmpeg.exe` (4.3.1) in `loudness.js` (`MA_FFMPEG` overrides). Changed: exactly the 82 gunfire files; nothing else under `sounds/` and nothing in `loudness-orig/`.

**`--check`** now tests a baked file between its `pre` level and `pre` + 9.54 dB and the average of its CLASSES row within +-1 LU of the row's target (the row targets are the measured averages), the follow rows against `pre` + their reference's lift, and the old ladder rules: all pass.

### Per class (averages over the variants; full per-file table in the appendix)

M = max momentary (400 ms) LUFS, S = max short-term (3 s), 100 ms = max 100 ms K-weighted loudness, TP = true peak (dBTP). Crack GR = the limiter's deepest gain reduction (model at the bake's start threshold -0.8 dBFS). "300 % path" = the sound test at 300 % rendered offline: the **old** shipped file as the game decodes it, three coherent voices at volume 1, through the OpenAL limiter model at its real threshold (0 dBFS) / through a hard clip at full scale (the float-without-limiter bracket); measured with the same K-weighted meter as the baked file.

| Row (files) | M before -> after | S before -> after | 100 ms before -> after | TP max after | crack GR | 300 % path M (limiter / clip) | baked - 300 % |
|---|---|---|---|---|---|---|---|
| .22 Marlin 39A (3) | -24.7 -> **-19.1** | -33.4 -> -27.9 | -20.3 -> -15.3 | -1.1 | 3.6..7.6 dB | -18.0 / -16.1 | -1.2 |
| M1911, M9 (6) | -23.2 -> **-21.0** | -31.9 -> -29.7 | -17.3 -> -15.5 | -1.1 | 7.5..8.8 dB | -19.6 / -16.2 | -1.4 |
| Desert Eagle (3) | -22.6 -> **-20.6** | -31.3 -> -29.2 | -16.6 -> -14.8 | -1.1 | 7.1..8.7 dB | -19.2 / -15.5 | -1.3 |
| S&W Model 27 (3) | -22.5 -> **-21.5** | -31.2 -> -30.2 | -16.5 -> -15.7 | -1.2 | 8.8..10.6 dB | -20.3 / -16.0 | -1.2 |
| MP5, UMP45 (6) | -23.2 -> **-20.2** | -32.0 -> -28.9 | -17.3 -> -14.5 | -1.1 | 6.2..8.9 dB | -18.9 / -15.7 | -1.3 |
| Thompson (3) | -23.3 -> **-21.2** | -32.0 -> -29.9 | -17.4 -> -15.5 | -1.1 | 8.3..8.7 dB | -19.7 / -15.8 | -1.5 |
| M4A1, AK-47 (6) | -22.7 -> **-19.7** | -31.4 -> -28.4 | -17.3 -> -14.4 | -1.1 | 7.4..9.1 dB | -18.5 / -15.4 | -1.2 |
| Marlin 336 (3) | -22.6 -> **-19.9** | -31.4 -> -28.7 | -17.8 -> -15.0 | -1.1 | 8.2..9.0 dB | -18.5 / -15.6 | -1.4 |
| M249 (3) | -22.5 -> **-18.9** | -31.2 -> -27.6 | -16.8 -> -14.0 | -1.2 | 8.4..10.2 dB | -18.0 / -14.8 | -0.8 |
| SCAR-H (3) | -21.6 -> **-19.8** | -30.3 -> -28.5 | -15.6 -> -14.0 | -1.1 | 8.5..8.6 dB | -18.4 / -14.9 | -1.3 |
| BAR, Lewis (6) | -21.6 -> **-17.3** | -30.4 -> -26.0 | -16.9 -> -13.4 | -1.1 | 6.6..8.5 dB | -16.3 / -13.8 | -0.9 |
| M1 Garand (3) | -21.7 -> **-19.1** | -30.4 -> -27.8 | -16.7 -> -14.5 | -1.1 | 8.4..10.6 dB | -18.1 / -14.6 | -1.0 |
| Model 70 (3) | -21.7 -> **-18.6** | -30.4 -> -27.2 | -16.6 -> -13.9 | -1.1 | 7.8..8.9 dB | -17.5 / -14.6 | -1.0 |
| M40A3 (3) | -21.2 -> **-18.2** | -29.9 -> -26.8 | -16.5 -> -13.9 | -1.2 | 7.9..8.8 dB | -17.2 / -14.0 | -1.0 |
| R870, SPAS-12 (6) | -21.6 -> **-18.6** | -30.3 -> -27.2 | -16.5 -> -14.3 | -1.1 | 7.8..8.9 dB | -17.4 / -14.5 | -1.2 |
| Winchester 21 (3) | -21.0 -> **-18.1** | -29.8 -> -26.7 | -15.7 -> -14.0 | -1.2 | 7.9..8.6 dB | -16.9 / -13.8 | -1.2 |
| Barrett M82 (3) | -20.7 -> **-17.7** | -29.3 -> -26.3 | -15.3 -> -13.1 | -1.1 | 6.0..8.7 dB | -16.5 / -13.8 | -1.2 |
| M79 / M203 (3) | -23.0 -> **-14.5** | -31.7 -> -23.1 | -19.3 -> -10.9 | -1.1 | 0.3..2.9 dB | -13.9 / -13.5 | -0.5 |
| RPG-7 launch (3) | -15.7 -> **-13.5** | -24.2 -> -21.7 | -12.3 -> -10.1 | -1.1 | 8.6..10.4 dB | -12.1 / -8.2 | -1.4 |
| suppressed pistol / rifle (2 + 2) | -34.2 / -33.0 -> **-31.9 / -30.1** | -42.9 / -41.8 -> -40.6 / -38.8 | -28.7 / -29.7 -> -26.3 / -26.7 | -8.3 / -9.3 | 0 | -24.6 / -23.5 (follow: not x3) | -7.2 / -6.5 |
| distant pistol / rifle / heavy (2 each) | -29.6 / -28.1 / -26.0 -> **-27.5 / -25.1 / -23.4** | -38.3 / -36.0 / -32.8 -> -36.2 / -33.1 / -30.3 | -24.4 / -25.4 / -23.1 -> -22.3 / -22.4 / -20.5 | -5.8 / -5.1 / -5.1 | 0.6..2.7 dB | -20.4 / -18.8 / -16.8 (follow) | -7.1 / -6.4 / -6.6 |

What the numbers say:

* **The crack hardly moves, the body and tail rise 9.5 dB.** The limiter takes 6-11 dB off each crack (they were already within 1-3 dB of full scale), so M (400 ms, crack-dominated) rises only 1-3 LU for most guns while S (the whole shot) rises about 3 LU and everything after the first 20-30 ms rises the full 9.54 dB. Dense sounds without a sharp crack keep more: the M79 thoomp +8.5 LU, the .22 +5.6, the BAR / Lewis +4.3; the third variants (long tails) of most sets now sit 3-4 LU over the first two (`--check` allows this spread on purpose: it is what the 300 % gave each variant).
* **Baked vs the 300 % path** (close shots, 72 files): the baked file is 0.2 to 2.6 LU under the offline 300 % render, median 1.2 LU (61 of 72 within 1.5 LU, 23 within 1.0). The gap is the headroom the -1 dBTP rule costs: the 300 % path peaks at OpenAL's 0 dBFS, the baked crack 0.8-2.3 dB lower before the Vorbis overshoot. A hard-clipping output (no limiter) would be about 3 LU louder still, and distorted.
* **Suppressed and distant follow their class** (+2.1 to +2.9 LU, the same lift as the pistol, rifle or Barrett row), not the 9.5 dB a 300 % on those sounds alone would give (their peaks are low, the limiter would barely act): this keeps the suppressed shots 10.9 / 10.4 LU under their gun class and the hand-over steps of section 4. If the user wants suppressed shots at a literal 300 %, make their rows `bake: 'x3'`: they would then sit only about 3 LU under the guns.
* **Ladder changes the bake brought** (listen, section 8): the .22 (-19.1) now measures above the pistols (-21.0) and level with the rifles in M, and the M79 / M203 (-14.5) above every gun but the RPG, because both had headroom under full scale and denser bodies; the S&W 27 gained only 1 LU (its cracks were the hottest). The `--check` ladder (pistol < rifle < sniper < Barrett, shotgun < Barrett, rifle < RPG, SMG < rifle, distant order, suppressed gap) holds.
* **Against vanilla** (v051-loudness section 2, effective levels): bow release -21.9, arrow impact -21.2, heavy shield block -17.6 / -18.2, wolf howl -12, bear attack roar -10.8, ore bomb -12.1, medium / large explosion -9.2 / -10.6, near thunder -10.1; our explosion -11.7. Pistols (-21) now sit at a bow release, rifles (-19.7) 2 LU over it, the shotguns, M40A3, Barrett and LMGs (-17.3 .. -18.9) at a heavy shield block, the M79 and RPG launch (-14.5 / -13.5) between that and a wolf howl. In S (the whole shot) the gain is larger: about +3 LU everywhere.

## 4. Distance: gain_new(d) = gain_old(0.3 d)

**Math.** The engine's curve for a sound of range R is g(d) = (max(d, r) / r)^-k with k = ln 100 / ln R and r = max(3, sqrt(R) - 2), cut at R. Substituting d -> 0.3 d: g(0.3 d) = (max(0.3 d, r) / r)^-k = (max(d, r / 0.3) / (r / 0.3))^-k. So the stretched curve is the engine's own curve with **the same rolloff (the same `SoundParams.Range`) and the reference distance times 10/3**, cut at R x 10/3. `PlaySoundAt(range)` cannot express that (its range sets rolloff, reference and cut-off together), so every gunfire voice now goes through `SoundUtil.PlayGunfireAt`: `capi.World.LoadSound(new SoundParams { Range = R, ReferenceDistance = r x 10/3, Volume, Pitch (0.75..1.25 like the engine), Position, LowPassFilter (0.06 when the eyes are under water, like the engine) })` and the mod skips the voice beyond `GunAcoustics.AudibleEnd(R) = min(640, R x 10/3)`, as the engine skips a `PlaySoundAt` beyond its range (and, like the engine, when the Sound slider is 0). WeaponVolume, GunshotVolume, the sound-test gain and the layered voices above 100 % apply as before. Covered: the shooter's own shot (`FirearmClient`, the M79 lobbed and the M203 underbarrel shot), other players' close and suppressed shots and the distant layer (`HearingClient.PlayShot`), and the sound-test preview. Other packet sounds (explosions, flashbangs, remote handling sounds) keep `PlaySoundAt` with their range.

**Hand-over and caps.** The near-to-distant hand-over moves to 0.85 x R x 10/3 (it is the same point on the stretched curve, so the step there is the old step plus the bake's lift difference). The remote close range cap (`GunAcoustics.MaxCloseRange`) is now 160 instead of 128: it was a sanity clamp on the packet value that gave other players' M40A3 / Barrett / RPG shots a shorter curve than the shooter's own; 160 is the largest category range, so every gun now uses one curve for everyone. The distant layer's curve range stays min(320, 2.5 R) (`MaxDistantRange`, `DistantRangeMult`), its audible end becomes min(640, that x 10/3); the server's packet fan-out radius follows the audible end (`FirearmServer.PlayShotRemote`, at most 644 blocks). 640 m (`MaxAudibleDistance`) bounds the fan-out and the speed-of-sound delay (1.9 s); the stretched rifle distant curve would reach the old 320-block end level (-46 LUFS) only at 1067 m, at 640 m it is still -42 (small but audible; the old far end was -46..-50).

**Hand-over steps** (distant level minus close level at the hand-over, LUFS from the measured files; `node tools/soundsrc/gunfire-curve.js --check` requires |step| <= 2 dB): within 2 dB for 21 guns as they are; three needed a per-gun trim of the distant layer, applied through its reference distance (exact beyond the reference, which works upward too, unlike the volume that clamps at 1): **M9 -2 dB** (+2.2 -> +0.2), **RPG-7 +4.5 dB** (-4.7 -> -0.2; it was already -3.2 before), and after the ladder fix (section 9) **.22 -4.5 dB** (+4.7 -> +0.2; the old 4.3 dB jump is gone) and **M79 / M203 -4 dB** (+3.8 -> -0.2). All 24 guns: -1.9 .. +1.8 dB (table below, last column; the .22 and M79 rows are the pre-fix ones, section 9 has theirs).

### Gain of the curve alone, old / **new** (dB, 0 = full volume, "-" = not played)

| Curve range (class) | ref old -> new | end old -> new | 5 m | 10 m | 30 m | 60 m | 100 m | 200 m | 300 m |
|---|---|---|---|---|---|---|---|---|---|
| 16 (suppressed) | 3.0 -> 10.0 m | 16 -> 53 m | -7.4 / **0.0** | -17.4 / **0.0** | - / **-15.8** | - / **-** | - / **-** | - / **-** | - / **-** |
| 48 (.22 Marlin 39A) | 4.9 -> 16.4 m | 48 -> 160 m | -0.1 / **0.0** | -7.3 / **0.0** | -18.7 / **-6.2** | - / **-13.4** | - / **-18.7** | - / **-** | - / **-** |
| 64 (pistol) | 6.0 -> 20.0 m | 64 -> 213 m | 0.0 / **0.0** | -4.9 / **0.0** | -15.5 / **-3.9** | -22.1 / **-10.6** | - / **-15.5** | - / **-22.1** | - / **-** |
| 80 (SMG, S&W 27, M79 / M203) | 6.9 -> 23.1 m | 80 -> 267 m | 0.0 / **0.0** | -3.3 / **0.0** | -13.4 / **-2.4** | -19.7 / **-8.7** | - / **-13.4** | - / **-19.7** | - / **-** |
| 128 (rifle, shotgun, LMG, battle, hunting) | 9.3 -> 31.0 m | 128 -> 427 m | 0.0 / **0.0** | -0.6 / **0.0** | -9.6 / **0.0** | -15.4 / **-5.4** | -19.6 / **-9.6** | - / **-15.4** | - / **-18.7** |
| 160 (sniper: M40A3, Barrett; RPG-7) | 10.6 -> 35.5 m | 160 -> 533 m | 0.0 / **0.0** | 0.0 / **0.0** | -8.2 / **0.0** | -13.6 / **-4.1** | -17.7 / **-8.2** | - / **-13.6** | - / **-16.8** |
| 120 (distant layer of the .22) | 9.0 -> 29.8 m | 120 -> 400 m | 0.0 / **0.0** | -0.9 / **0.0** | -10.1 / **0.0** | -15.9 / **-5.8** | -20.2 / **-10.1** | - / **-15.9** | - / **-19.3** |
| 160 (distant layer of the pistols) | 10.6 -> 35.5 m | 160 -> 533 m | 0.0 / **0.0** | 0.0 / **0.0** | -8.2 / **0.0** | -13.6 / **-4.1** | -17.7 / **-8.2** | - / **-13.6** | - / **-16.8** |
| 200 (distant layer of the SMGs, S&W 27, M79) | 12.1 -> 40.5 m | 200 -> 640 m | 0.0 / **0.0** | 0.0 / **0.0** | -6.8 / **0.0** | -12.1 / **-3.0** | -15.9 / **-6.8** | -21.2 / **-12.1** | - / **-15.1** |
| 320 (distant layer of rifles and up) | 15.9 -> 53.0 m | 320 -> 640 m | 0.0 / **0.0** | 0.0 / **0.0** | -4.4 / **0.0** | -9.2 / **-0.9** | -12.8 / **-4.4** | -17.6 / **-9.2** | -20.4 / **-12.0** |

### What a listener gets, old / **new** (LUFS at the listener: file M + curve; close layer to the hand-over, then the distant layer)

Old = the files before the bake on the v051 curves (other players' close range capped at 128); new = the baked files on the stretched curves with the trims. `node tools/soundsrc/gunfire-curve.js --md` regenerates it.

| Gun (range) | 5 m | 10 m | 30 m | 60 m | 100 m | 200 m | 300 m | 500 m | 640 m | hand-over old -> new (step) | audible to |
|---|---|---|---|---|---|---|---|---|---|---|---|
| ak47 (128) | -23 / **-20** | -23 / **-20** | -32 / **-20** | -38 / **-25** | -42 / **-29** | -46 / **-35** | -48 / **-38** | - / **-41** | - / **-42** | 109 m (+1.5 dB) -> 363 m (+1.4 dB) | 640 m |
| bar (128) | -22 / **-18** | -22 / **-18** | -31 / **-18** | -37 / **-24** | -41 / **-28** | -46 / **-34** | -48 / **-37** | - / **-41** | - / **-42** | 109 m (+0.6 dB) -> 363 m (+0.0 dB) | 640 m |
| barrett (160) | -21 / **-18** | -21 / **-18** | -30 / **-18** | -36 / **-22** | -40 / **-26** | -44 / **-31** | -46 / **-35** | - / **-39** | - / **-41** | 128 m (+1.8 dB) -> 453 m (-0.6 dB) | 640 m |
| deagle (64) | -23 / **-21** | -28 / **-21** | -38 / **-24** | -43 / **-31** | -47 / **-36** | - / **-41** | - / **-44** | - / **-48** | - / **-** | 54 m (+1.3 dB) -> 181 m (+1.4 dB) | 533 m |
| garand (128) | -22 / **-19** | -22 / **-19** | -31 / **-19** | -37 / **-25** | -41 / **-29** | -46 / **-34** | -48 / **-38** | - / **-41** | - / **-42** | 109 m (+0.6 dB) -> 363 m (+0.9 dB) | 640 m |
| lewis (128) | -22 / **-16** | -22 / **-16** | -31 / **-16** | -37 / **-22** | -41 / **-26** | -46 / **-32** | -48 / **-35** | - / **-41** | - / **-42** | 109 m (+0.4 dB) -> 363 m (-1.9 dB) | 640 m |
| m1911 (64) | -23 / **-21** | -28 / **-21** | -39 / **-24** | -43 / **-31** | -47 / **-36** | - / **-41** | - / **-44** | - / **-48** | - / **-** | 54 m (+1.8 dB) -> 181 m (+1.4 dB) | 533 m |
| m249 (128) | -23 / **-19** | -23 / **-19** | -32 / **-19** | -38 / **-24** | -42 / **-29** | -46 / **-34** | -48 / **-38** | - / **-41** | - / **-42** | 109 m (+1.4 dB) -> 363 m (+0.6 dB) | 640 m |
| m40a3 (160) | -21 / **-18** | -22 / **-18** | -31 / **-18** | -37 / **-22** | -41 / **-26** | -46 / **-32** | -48 / **-35** | - / **-41** | - / **-42** | 128 m (+0.3 dB) -> 453 m (-1.8 dB) | 640 m |
| m4a1 (128) | -23 / **-20** | -23 / **-20** | -32 / **-20** | -38 / **-25** | -42 / **-29** | -46 / **-35** | -48 / **-38** | - / **-41** | - / **-42** | 109 m (+1.7 dB) -> 363 m (+1.5 dB) | 640 m |
| m79 (80) | -23 / **-14** | -26 / **-14** | -36 / **-17** | -43 / **-23** | -44 / **-28** | -49 / **-34** | - / **-37** | - / **-41** | - / **-43** | 68 m (+2.8 dB) -> 227 m (+0.1 dB, trim 3 dB) | 640 m |
| m9 (64) | -23 / **-21** | -28 / **-21** | -39 / **-25** | -43 / **-32** | -47 / **-37** | - / **-43** | - / **-46** | - / **-50** | - / **-** | 54 m (+2.1 dB) -> 181 m (+0.2 dB, trim -2 dB) | 533 m |
| marlin336 (128) | -23 / **-20** | -23 / **-20** | -32 / **-20** | -38 / **-25** | -42 / **-30** | -46 / **-35** | -48 / **-39** | - / **-41** | - / **-42** | 109 m (+1.5 dB) -> 363 m (+1.7 dB) | 640 m |
| marlin39a (48) | -25 / **-19** | -32 / **-19** | -43 / **-25** | -45 / **-33** | -50 / **-38** | - / **-43** | - / **-47** | - / **-** | - / **-** | 41 m (+4.3 dB) -> 136 m (+0.8 dB) | 400 m |
| model70 (128) | -22 / **-19** | -22 / **-19** | -31 / **-19** | -37 / **-24** | -41 / **-28** | -46 / **-34** | -48 / **-37** | - / **-41** | - / **-42** | 109 m (+0.5 dB) -> 363 m (+0.3 dB) | 640 m |
| mp5 (80) | -23 / **-21** | -26 / **-21** | -37 / **-23** | -43 / **-29** | -46 / **-34** | -51 / **-40** | - / **-43** | - / **-46** | - / **-48** | 68 m (+1.4 dB) -> 227 m (+1.0 dB) | 640 m |
| r870 (128) | -22 / **-18** | -22 / **-18** | -31 / **-18** | -37 / **-24** | -41 / **-28** | -46 / **-34** | -48 / **-37** | - / **-41** | - / **-42** | 109 m (+0.4 dB) -> 363 m (+0.1 dB) | 640 m |
| rpg7 (160) | -16 / **-14** | -16 / **-14** | -25 / **-14** | -31 / **-18** | -35 / **-22** | -44 / **-27** | -46 / **-30** | - / **-35** | - / **-36** | 128 m (-3.2 dB) -> 453 m (-0.2 dB, trim 4.5 dB) | 640 m |
| scarh (128) | -22 / **-20** | -22 / **-20** | -31 / **-20** | -37 / **-25** | -41 / **-29** | -46 / **-35** | -48 / **-38** | - / **-41** | - / **-42** | 109 m (+0.4 dB) -> 363 m (+1.5 dB) | 640 m |
| spas12 (128) | -22 / **-19** | -22 / **-19** | -31 / **-19** | -37 / **-24** | -41 / **-28** | -46 / **-34** | -48 / **-37** | - / **-41** | - / **-42** | 109 m (+0.6 dB) -> 363 m (+0.6 dB) | 640 m |
| sw27 (80) | -22 / **-21** | -26 / **-21** | -36 / **-24** | -42 / **-30** | -46 / **-35** | -51 / **-41** | - / **-43** | - / **-46** | - / **-48** | 68 m (+0.7 dB) -> 227 m (+1.8 dB) | 640 m |
| thompson (80) | -23 / **-21** | -27 / **-21** | -37 / **-24** | -43 / **-30** | -46 / **-35** | -51 / **-41** | - / **-43** | - / **-46** | - / **-48** | 68 m (+1.5 dB) -> 227 m (+1.5 dB) | 640 m |
| ump45 (80) | -23 / **-20** | -27 / **-20** | -37 / **-22** | -43 / **-28** | -46 / **-33** | -51 / **-39** | - / **-43** | - / **-46** | - / **-48** | 68 m (+1.5 dB) -> 227 m (-0.0 dB) | 640 m |
| win21 (128) | -21 / **-18** | -22 / **-18** | -31 / **-18** | -36 / **-23** | -41 / **-28** | -46 / **-33** | -48 / **-37** | - / **-41** | - / **-42** | 109 m (-0.1 dB) -> 363 m (-0.2 dB) | 640 m |

**Max audible distance per class** (any layer): suppressed 53 m (subsonic 33 m), .22 400 m, pistols 533 m, SMGs / S&W 27 / M79 / M203 640 m, rifles, shotguns, LMGs, snipers, Barrett and RPG-7 640 m. Full volume (inside the reference distance): suppressed 10 m, .22 16 m, pistols 20 m, SMG class 23 m, rifle class 31 m, sniper class 36 m.

**Gameplay ranges: unchanged.** `FirearmProps.SoundRange` (`soundRange` in the gun JSON) keeps its numbers and its game uses: the packet's `Range` / `NearRange` / `DistantRange` are still sent in those units (the client stretches them), the ballistic observer radius (`FireBallistic(..., range + 32)`) is untouched. Creature alerting and the Backrooms bridge's `modernarsenal:noise` event use `NoiseRadius` / `EnclosedNoiseRadius` (not touched); ear ringing uses `RingRadius` 6 m and the category loudness (not touched); the explosion and flashbang sounds keep their ranges. No field had to be split: the audio curve is derived from `SoundRange` in `GunAcoustics.Curve` and only audio code reads it.

## 5. Sound test

* **Preview = gameplay.** The Play buttons for gunfire now build the shot exactly as the server does (`FirearmServer.ShotPacket`, factored out of `PlayShotRemote`: the gun's own `SoundRange`, class, distant file and ranges from the item, the server config's `DistantGunshots`, `DistantRangeMult`, `SpeedOfSoundDelay`) and play it through the client's path for another player's shot (`HearingClient.PlayShot`: layer by distance, curves, trims, the distant layer's speed-of-sound delay). Suppressed files play as the suppressed M9 / M4A1, distant files as the distant layer of the M1911 / M4A1 / Barrett (forced at any distance; in game they start at the hand-over). Before, the preview used rough catalog ranges (96 for most rifles, 64 for pistols) with `PlaySoundAt`, so at 100 m the engine skipped every gunshot: **that is why nothing was heard at 100 m**; and the "30 m" the user judged was the rifle curve of range 96 (-11.8 dB), 2 dB under the real in-game rifle at 30 m (-9.6 dB), which is what 100 m now gives.
* A **200 m** preview distance (0 / 10 / 30 / 100 / 200 m).
* **Gunfire trace**: during a session every gunfire play logs its layer, file, distance, voices, the SoundParams the engine got and, read back by reflection from the OpenAL source, `AL_GAIN`, `AL_ROLLOFF_FACTOR`, `AL_REFERENCE_DISTANCE`, `AL_MAX_DISTANCE` (`Debug/Client/AlProbe.cs`), at most one line per layer every 150 ms.
* **Gain baseline** (part D): `SoundTestFile.GainBaseline` (0 = a file from before this change, which has no such field; 1 = now). On load, `MigrateBaseline` moves every gain of a `weapon/*-fire`, `weapon/suppressed-*` or `weapon/distant-*` key saved against baseline 0 into `SupersededGains` (kept, never applied), so a 300 % saved before would not count twice; the panel and HUD show 100 % for them; the log says how many. `soundtest-report.js` lists them under "Superseded by the v052-gunfire bake" (also for a file the game has not migrated yet) and proposes nothing for them; for a baked class it proposes moving the row's `pre` level, since the limiter makes the result non-linear. Unit tests: `GainsSavedBeforeTheBakeAreSupersededForGunfireOnly`, `GainsSavedAfterTheBakeStay`, `AnOldFileWithTheRemovedSetBFieldsStillLoads`.

## 6. In-game proof (AutoShot)

`powershell -File tools/shapepreview/autoshot/v052-gunfire-run.ps1` (lock `%TEMP%\ma-autoshot.lock` created before and removed in `finally`, BuildTag `gunfire`, own data path `%TEMP%\ma-gunfire\vsclient`, `-Cleanup`; 41 shots). It seeds a pre-bake sound-test file (`weapon/m4a1-fire` 300 %, `weapon/distant-rifle` 200 %, `weapon/casing` 90 %, plus the removed `GunshotSet` / `PreferredSet`) and runs with `MA_SOUNDPATH=1` (new in `prep-settings.js`: the Sound slider at 100 so the engine creates real OpenAL sources, the master volume at 0 so nothing is heard). Client log (prefix `[ModernArsenal] Sound test: ` removed; `| OpenAL source: ... AL_MAX_DISTANCE 9999` shortened to the values):

```
2 gunfire gain(s) saved before the v052-gunfire bake are superseded (kept in SupersededGains, not applied)
preview weapon/m4a1-fire at 10 m as gun-m4a1 (sound range 128, near 109, distant modernarsenal:sounds/weapon/distant-rifle range 320), gain 1.00
gunfire close .../m4a1-fire1.ogg at 10.0 m: 1 voice(s), SoundParams Volume 1.000, Range 128.0 (engine rolloff 0.949), ReferenceDistance 31.05 m, audible to 427 m; curve gain 0.0 dB (= old curve at 3.0 m)    | AL_GAIN 1.000, AL_ROLLOFF_FACTOR 0.949, AL_REFERENCE_DISTANCE 31.05
gunfire close .../m4a1-fire2.ogg at 30.0 m:  ... Range 128.0 (0.949), ReferenceDistance 31.05 m; curve gain 0.0 dB (= old curve at 9.0 m)     | AL 1.000 / 0.949 / 31.05
gunfire close .../m4a1-fire2.ogg at 100.0 m: ... Range 128.0 (0.949), ReferenceDistance 31.05 m; curve gain -9.6 dB (= old curve at 30.0 m)   | AL 1.000 / 0.949 / 31.05
gunfire close .../m4a1-fire3.ogg at 200.0 m: ... Range 128.0 (0.949), ReferenceDistance 31.05 m; curve gain -15.4 dB (= old curve at 60.0 m)  | AL 1.000 / 0.949 / 31.05
gunfire close .../m1911-fire2.ogg at 10.0 m:  ... Range 64.0 (1.107), ReferenceDistance 20.00 m, audible to 213 m; curve gain 0.0 dB    | AL 1.000 / 1.107 / 20.00
gunfire close .../m1911-fire3.ogg at 30.0 m:  ... curve gain -3.9 dB (= old curve at 9.0 m)                                                  | AL 1.000 / 1.107 / 20.00
gunfire close .../m1911-fire1.ogg at 100.0 m: ... curve gain -15.5 dB (= old curve at 30.0 m)                                                | AL 1.000 / 1.107 / 20.00
preview weapon/m1911-fire at 200.0 m -> layer Distant
gunfire distant, delayed 583 ms .../distant-pistol1.ogg at 200.0 m: ... Range 160.0 (0.907), ReferenceDistance 35.50 m, audible to 533 m; curve gain -13.6 dB (= old curve at 60.0 m) | AL 1.000 / 0.907 / 35.50
gunfire close .../barrett-fire3.ogg at 10.0 m:  ... Range 160.0 (0.907), ReferenceDistance 35.50 m, audible to 533 m; curve gain 0.0 dB  | AL 1.000 / 0.907 / 35.50
gunfire close .../barrett-fire1.ogg at 30.0 m:  ... curve gain 0.0 dB (= old curve at 9.0 m)                                              | AL 1.000 / 0.907 / 35.50
gunfire close .../barrett-fire2.ogg at 100.0 m: ... curve gain -8.2 dB (= old curve at 30.0 m)                                            | AL 1.000 / 0.907 / 35.50
gunfire close .../barrett-fire2.ogg at 200.0 m: ... curve gain -13.6 dB (= old curve at 60.0 m)                                           | AL 1.000 / 0.907 / 35.50
gunfire close .../marlin39a-fire3.ogg at 100.0 m: ... Range 48.0 (1.190), ReferenceDistance 16.43 m, audible to 160 m; curve gain -18.7 dB | AL 1.000 / 1.190 / 16.43
gunfire distant, delayed 583 ms .../distant-pistol1.ogg at 200.0 m: ... Range 120.0 (0.962), ReferenceDistance 29.85 m, audible to 400 m; -15.9 dB | AL 1.000 / 0.962 / 29.85
gunfire close .../suppressed-rifle1.ogg at 30.0 m: ... Range 16.0 (1.661), ReferenceDistance 10.00 m, audible to 53 m; curve gain -15.8 dB | AL 1.000 / 1.661 / 10.00
gunfire silent .../suppressed-rifle at 100.0 m: not played (beyond the audible end; curve range 16 (rolloff 1.661), ref 10.0 m, end 53 m)
gunfire close .../rpg7-fire2.ogg at 200.0 m: ... Range 160.0 (0.907), ReferenceDistance 35.50 m; curve gain -13.6 dB                     | AL 1.000 / 0.907 / 35.50
gunfire distant, delayed 583 ms .../distant-heavy1.ogg at 200.0 m: ... Range 320.0 (0.798), ReferenceDistance 52.96 m, audible to 640 m; -9.2 dB | AL 1.000 / 0.798 / 52.96
gunfire own .../m4a1-fire3.ogg at 0.0 m: 1 voice(s), SoundParams Volume 1.000, Range 128.0 (0.949), ReferenceDistance 31.05 m          | AL 1.000 / 0.949 / 31.05   (a real shot)
played weapon/casing gain 0.90 (-0.9 dB)
```

So in the real client: OpenAL holds exactly the rolloff of the old range and the stretched reference distance for every layer; the curve gain at 100 m equals the old curve at 30 m and at 30 m the old 9 m; the M1911 switches to the delayed distant pop at 200 m (hand-over 181 m), the M4A1 and Barrett stay on the close report at 200 m, the suppressed rifle is cut beyond 53 m; the seeded 300 % on `weapon/m4a1-fire` and the 200 % on `weapon/distant-rifle` were superseded (the saved file now has `GainBaseline: 1` and both in `SupersededGains`), `weapon/casing` kept its 90 %. Screenshots: [panel](img/v052-gunfire/panel_m4a1.jpg) (no set row, the 200 m button, `weapon/m4a1-fire` at 100 %) and [HUD](img/v052-gunfire/hud_m4a1.jpg) (`weapon/m4a1-fire 100 % (+0.0 dB)`). No mod warning or error in the log; the only exception is the known vanilla `GuiScreenRunningGame.RenderToPrimary` NullReferenceException of the harness's soft exit. Not exercised in game: a second player (the remote path is the same `PlayShot`, unit-tested math), the under-water low-pass.

## 7. Checks

* `node tools/merge/validate-json.js` OK; `validate-refs.js` 0 errors; `validate-completeness.js` 0 errors; `tools/lang/check-guide-links.js` 846 links, 0 broken; `tools/datagen/test-ballistics.js` passed; `node tools/datagen/merge-lang.js --check` up to date (1435 keys).
* `node tools/soundsrc/loudness.js --check` OK; `node tools/soundsrc/gunfire-curve.js --check` OK (hand-over steps, the curve identity for ranges 16-320, the constants against `GunAcoustics.cs`).
* `dotnet test`: **749 passed** (727 before, minus 13 set-B cases, plus 35 in `GunfireCurveTests`: the curve identity per range, 100 m = old 30 m, rolloff / reference / never 3, the audible ends and the 640 cap, the hand-over and the 160 cap, the trims, `IsGunfire`, the baseline migration and the old-file load).
* `build.ps1`: 0 warnings, 0 errors, `dist/modernarsenal_0.520.0-pre.1.zip` **9700 KB** (v051-integration with set B: 10972 KB; -1272 KB, set B's 82 files gone, the baked gunfire files about the same size). `tools/merge/boot-test.ps1 -FailOnError`: errors=0 (bridge and noise self-tests OK). `release.ps1` was not run (it stops at the known lang-coverage step; `-Sounds` was not used).

## 8. What to listen for (the user)

1. Fire each gun in the sound test at 100 % now (old 300 % gains are ignored): it should sound like the 300 % you chose. The .22 and the M79 came out louder than their neighbours (section 3): if the .22 now feels as loud as a pistol, lower its row's `pre` by 2-3 dB; if the M79 is too big, its `pre`.
2. Play at 10, 30, 100 and 200 m: a rifle at 100 m should be as loud as the old in-game 30 m (louder than the old 30 m preview, which used a shorter range), a pistol at 200 m a delayed distant pop, a suppressed shot gone by about 50 m.
3. Suppressed shots: they rose 2-3 LU with their class, not 9.5 dB. If they should be at a literal 300 % too, say so (one CLASSES change each).
4. Full auto (M249, Lewis, Thompson): the tails now carry 9.5 dB more; check that bursts do not smear.
5. If 300 % in the sound test sounded distorted before, that was the summed overs; the baked files are limited, never clipped.

## 9. Ladder fix (lead review)

The bake put the .22 (-19.1) above the pistols and the M79 / M203 (-14.5) above every gun but the RPG. Fixed in the same branch through the rows' `pre` in `loudness.js` (the bake itself unchanged): **.22 pre -24.5 -> -32.5, M -19.1 -> -23.0** (1.5 LU under the quietest pistol, the S&W 27 at -21.5; 2.0 under the M1911 / M9 at -21.0); **M79 / M203 pre -23 -> -31, M -14.5 -> -21.1** (level with the pistols). At the lower pre level the limiter barely acts (the M79 now peaks at -6 dBTP, the .22 at -1.5), so most of the +9.54 dB survives. Their suppressed and distant layers come from the pistol / rifle classes and are unchanged. New hand-over trims: .22 -4.5 dB (step +4.7 -> +0.2), M79 / M203 -4 dB (+3.8 -> -0.2). Files changed: the six marlin39a / m79 fire files. Levels at the listener, old / **new**:

| Gun (range) | 5 m | 10 m | 30 m | 60 m | 100 m | 200 m | 300 m | 500 m | 640 m | hand-over old -> new (step) | audible to |
|---|---|---|---|---|---|---|---|---|---|---|---|
| m79 (80) | -23 / **-21** | -26 / **-21** | -36 / **-24** | -43 / **-30** | -44 / **-34** | -49 / **-41** | - / **-44** | - / **-48** | - / **-50** | 68 m (+2.8 dB) -> 227 m (-0.2 dB, trim -4 dB) | 640 m |
| marlin39a (48) | -25 / **-23** | -32 / **-23** | -43 / **-29** | -45 / **-36** | -50 / **-42** | - / **-48** | - / **-51** | - / **-** | - / **-** | 41 m (+4.3 dB) -> 136 m (+0.2 dB, trim -4.5 dB) | 400 m |

Checks after the fix: `loudness.js --check` OK, `gunfire-curve.js --check` OK (all 24 steps within 2 dB), dotnet test, build.ps1 and boot-test as in section 7. The per-class table of section 3 and the appendix show the bake before this fix for these two rows.

## Appendix: every gunfire file

`node tools/soundsrc/gunfire-report.js` (before = 1d6c2ec). Crack GR: the bake's limiter at its start threshold (-0.8 dBFS); the 300 % path columns as in section 3.

| File | M before -> after | S before -> after | 100 ms before -> after | TP before -> after | crack GR (bake) | 300 % path: M (OpenAL limiter 0 dBFS) / M (hard clip) | baked - 300 % |
|---|---|---|---|---|---|---|---|
| `ak47-fire1` | -22.6 -> **-19.5** | -31.3 -> -28.2 | -16.6 -> -13.8 | -3.0 -> -1.2 | 7.4 dB | -18.0 / -15.1 | -1.4 |
| `ak47-fire2` | -22.6 -> **-19.7** | -31.4 -> -28.5 | -16.7 -> -14.0 | -2.8 -> -1.1 | 7.7 dB | -18.5 / -15.4 | -1.2 |
| `ak47-fire3` | -22.6 -> **-19.7** | -31.3 -> -28.5 | -16.6 -> -14.1 | -2.2 -> -1.1 | 8.3 dB | -18.4 / -15.5 | -1.3 |
| `bar-fire1` | -21.8 -> **-19.7** | -30.6 -> -28.4 | -15.9 -> -14.2 | -1.8 -> -1.1 | 8.5 dB | -18.5 / -14.8 | -1.2 |
| `bar-fire2` | -21.6 -> **-19.7** | -30.3 -> -28.4 | -15.7 -> -14.3 | -2.1 -> -1.3 | 8.3 dB | -18.4 / -15.1 | -1.3 |
| `bar-fire3` | -21.7 -> **-15.4** | -30.4 -> -24.1 | -19.2 -> -12.3 | -4.6 -> -1.5 | 6.8 dB | -14.4 / -12.5 | -1.1 |
| `barrett-fire1` | -20.6 -> **-19.0** | -29.3 -> -27.7 | -14.6 -> -13.6 | -1.7 -> -1.1 | 8.7 dB | -17.8 / -14.7 | -1.2 |
| `barrett-fire2` | -20.9 -> **-19.0** | -29.6 -> -27.7 | -14.9 -> -13.5 | -1.9 -> -1.3 | 8.6 dB | -17.9 / -14.9 | -1.1 |
| `barrett-fire3` | -20.6 -> **-15.1** | -29.1 -> -23.5 | -16.2 -> -12.2 | -4.9 -> -1.1 | 6.0 dB | -13.8 / -11.7 | -1.3 |
| `deagle-fire1` | -22.3 -> **-20.5** | -31.0 -> -29.1 | -16.4 -> -14.8 | -1.8 -> -1.2 | 8.6 dB | -19.2 / -15.1 | -1.2 |
| `deagle-fire2` | -22.6 -> **-19.6** | -31.3 -> -28.3 | -16.6 -> -13.9 | -3.2 -> -1.1 | 7.1 dB | -18.3 / -15.1 | -1.4 |
| `deagle-fire3` | -22.9 -> **-21.6** | -31.7 -> -30.3 | -16.9 -> -15.7 | -1.8 -> -1.2 | 8.7 dB | -20.2 / -16.3 | -1.4 |
| `distant-heavy1` | -26.0 -> **-23.4** | -33.0 -> -30.5 | -22.0 -> -19.5 | -7.7 -> -5.1 | 2.7 dB | -17.2 / -16.7 | -6.3 |
| `distant-heavy2` | -26.0 -> **-23.5** | -32.7 -> -30.2 | -24.1 -> -21.6 | -9.7 -> -6.8 | 0.8 dB | -16.5 / -16.5 | -7.0 |
| `distant-pistol1` | -29.6 -> **-27.5** | -38.3 -> -36.2 | -24.5 -> -22.4 | -9.7 -> -7.6 | 0.6 dB | -20.0 / -20.0 | -7.5 |
| `distant-pistol2` | -29.6 -> **-27.5** | -38.3 -> -36.3 | -24.3 -> -22.2 | -7.9 -> -5.8 | 2.5 dB | -20.8 / -20.2 | -6.7 |
| `distant-rifle1` | -28.1 -> **-25.1** | -35.9 -> -33.0 | -25.4 -> -22.4 | -8.2 -> -5.1 | 2.2 dB | -18.9 / -18.6 | -6.2 |
| `distant-rifle2` | -28.0 -> **-25.2** | -36.0 -> -33.2 | -25.4 -> -22.5 | -9.1 -> -6.3 | 1.3 dB | -18.6 / -18.5 | -6.6 |
| `garand-fire1` | -21.8 -> **-20.1** | -30.5 -> -28.8 | -15.8 -> -14.6 | -2.0 -> -1.3 | 8.4 dB | -18.7 / -15.4 | -1.4 |
| `garand-fire2` | -21.7 -> **-19.7** | -30.4 -> -28.4 | -15.8 -> -14.4 | -1.8 -> -1.4 | 8.4 dB | -18.6 / -15.2 | -1.1 |
| `garand-fire3` | -21.6 -> **-17.6** | -30.3 -> -26.1 | -18.5 -> -14.6 | -2.7 -> -1.1 | 10.6 dB | -17.0 / -13.2 | -0.6 |
| `lewis-fire1` | -21.5 -> **-15.1** | -30.2 -> -23.7 | -17.5 -> -12.7 | -3.7 -> -1.2 | 6.6 dB | -14.4 / -13.1 | -0.7 |
| `lewis-fire2` | -21.6 -> **-16.5** | -30.3 -> -25.1 | -17.4 -> -14.0 | -5.1 -> -1.2 | 7.6 dB | -15.6 / -12.8 | -0.8 |
| `lewis-fire3` | -21.6 -> **-17.4** | -30.4 -> -26.1 | -16.0 -> -13.0 | -2.1 -> -1.3 | 8.4 dB | -16.8 / -14.5 | -0.6 |
| `m1911-fire1` | -23.1 -> **-20.4** | -31.8 -> -29.2 | -17.2 -> -14.7 | -2.6 -> -1.3 | 7.7 dB | -19.2 / -15.4 | -1.2 |
| `m1911-fire2` | -23.2 -> **-20.1** | -31.9 -> -28.8 | -17.2 -> -14.4 | -3.1 -> -1.1 | 7.5 dB | -19.2 / -15.6 | -0.9 |
| `m1911-fire3` | -22.8 -> **-21.3** | -31.5 -> -30.0 | -16.9 -> -16.1 | -1.6 -> -1.2 | 8.7 dB | -19.6 / -16.1 | -1.6 |
| `m249-fire1` | -22.7 -> **-20.1** | -31.4 -> -28.8 | -16.9 -> -15.1 | -2.0 -> -1.5 | 10.2 dB | -19.2 / -15.2 | -0.9 |
| `m249-fire2` | -22.5 -> **-18.6** | -31.3 -> -27.3 | -16.9 -> -13.8 | -2.2 -> -1.2 | 8.4 dB | -17.6 / -14.7 | -1.0 |
| `m249-fire3` | -22.3 -> **-17.9** | -31.1 -> -26.7 | -16.7 -> -13.2 | -1.5 -> -1.3 | 8.8 dB | -17.3 / -14.5 | -0.7 |
| `m40a3-fire1` | -21.2 -> **-19.3** | -30.0 -> -28.0 | -15.4 -> -14.9 | -1.3 -> -1.2 | 8.7 dB | -18.1 / -14.9 | -1.2 |
| `m40a3-fire2` | -21.2 -> **-19.7** | -30.0 -> -28.4 | -15.3 -> -14.2 | -1.6 -> -1.2 | 8.8 dB | -18.7 / -15.0 | -1.0 |
| `m40a3-fire3` | -21.2 -> **-15.5** | -29.8 -> -24.0 | -18.7 -> -12.6 | -3.8 -> -1.2 | 7.9 dB | -14.8 / -12.2 | -0.7 |
| `m4a1-fire1` | -22.9 -> **-20.6** | -31.7 -> -29.4 | -17.0 -> -15.0 | -1.6 -> -1.1 | 8.5 dB | -20.0 / -16.3 | -0.6 |
| `m4a1-fire2` | -22.9 -> **-20.5** | -31.6 -> -29.2 | -16.9 -> -14.8 | -2.1 -> -1.1 | 8.2 dB | -19.8 / -16.2 | -0.7 |
| `m4a1-fire3` | -22.6 -> **-18.0** | -31.3 -> -26.6 | -19.9 -> -14.7 | -3.2 -> -1.6 | 9.1 dB | -16.3 / -14.1 | -1.8 |
| `m79-fire1` | -23.0 -> **-14.5** | -31.7 -> -23.1 | -19.7 -> -11.5 | -8.4 -> -1.1 | 2.4 dB | -13.9 / -13.5 | -0.5 |
| `m79-fire2` | -23.0 -> **-15.2** | -31.7 -> -23.9 | -18.7 -> -11.2 | -8.1 -> -1.1 | 2.9 dB | -14.4 / -13.6 | -0.8 |
| `m79-fire3` | -23.0 -> **-13.7** | -31.7 -> -22.3 | -19.3 -> -10.0 | -10.1 -> -1.1 | 0.3 dB | -13.4 / -13.4 | -0.2 |
| `m9-fire1` | -23.2 -> **-22.1** | -32.0 -> -30.8 | -17.2 -> -16.2 | -1.7 -> -1.3 | 7.6 dB | -19.5 / -16.4 | -2.6 |
| `m9-fire2` | -23.2 -> **-21.6** | -31.9 -> -30.3 | -17.2 -> -15.7 | -1.8 -> -1.3 | 8.8 dB | -20.7 / -16.7 | -0.9 |
| `m9-fire3` | -23.6 -> **-20.3** | -32.4 -> -29.0 | -18.3 -> -16.1 | -1.6 -> -1.2 | 8.7 dB | -19.3 / -16.7 | -0.9 |
| `marlin336-fire1` | -22.6 -> **-21.4** | -31.4 -> -30.2 | -16.6 -> -15.5 | -2.0 -> -1.2 | 8.4 dB | -19.9 / -16.6 | -1.5 |
| `marlin336-fire2` | -22.7 -> **-21.5** | -31.5 -> -30.3 | -16.7 -> -15.6 | -2.2 -> -1.1 | 8.2 dB | -19.9 / -16.6 | -1.7 |
| `marlin336-fire3` | -22.6 -> **-16.9** | -31.3 -> -25.5 | -20.0 -> -13.7 | -2.7 -> -1.1 | 9.0 dB | -15.8 / -13.7 | -1.1 |
| `marlin39a-fire1` | -24.7 -> **-21.0** | -33.4 -> -29.8 | -19.2 -> -16.8 | -2.6 -> -1.1 | 7.6 dB | -19.7 / -17.2 | -1.4 |
| `marlin39a-fire2` | -24.7 -> **-18.2** | -33.4 -> -27.0 | -22.0 -> -14.5 | -3.2 -> -1.5 | 7.1 dB | -17.6 / -15.9 | -0.6 |
| `marlin39a-fire3` | -24.7 -> **-18.2** | -33.4 -> -27.0 | -19.8 -> -14.7 | -6.9 -> -1.4 | 3.6 dB | -16.6 / -15.4 | -1.6 |
| `model70-fire1` | -21.9 -> **-20.0** | -30.6 -> -28.7 | -15.9 -> -14.5 | -1.7 -> -1.1 | 8.6 dB | -18.9 / -15.3 | -1.1 |
| `model70-fire2` | -21.5 -> **-19.3** | -30.3 -> -28.0 | -15.6 -> -13.8 | -2.5 -> -1.2 | 7.8 dB | -18.1 / -15.3 | -1.2 |
| `model70-fire3` | -21.6 -> **-16.4** | -30.3 -> -24.9 | -18.3 -> -13.4 | -2.6 -> -1.2 | 8.9 dB | -15.6 / -13.3 | -0.8 |
| `mp5-fire1` | -23.1 -> **-20.9** | -31.9 -> -29.6 | -17.2 -> -15.1 | -1.9 -> -1.1 | 8.3 dB | -19.5 / -16.1 | -1.3 |
| `mp5-fire2` | -23.1 -> **-20.9** | -31.9 -> -29.7 | -17.2 -> -15.3 | -1.4 -> -1.2 | 8.9 dB | -20.0 / -16.5 | -0.9 |
| `mp5-fire3` | -23.3 -> **-20.3** | -32.0 -> -29.1 | -17.3 -> -14.5 | -2.0 -> -1.2 | 8.2 dB | -19.4 / -16.3 | -1.0 |
| `r870-fire1` | -21.3 -> **-19.3** | -30.0 -> -28.0 | -15.4 -> -14.3 | -1.6 -> -1.1 | 8.7 dB | -18.1 / -14.8 | -1.2 |
| `r870-fire2` | -21.6 -> **-19.6** | -30.3 -> -28.3 | -15.7 -> -14.8 | -1.5 -> -1.2 | 8.9 dB | -18.2 / -15.0 | -1.4 |
| `r870-fire3` | -21.7 -> **-16.2** | -30.2 -> -24.4 | -18.5 -> -13.2 | -1.4 -> -1.1 | 8.9 dB | -15.3 / -13.7 | -0.9 |
| `rpg7-fire1` | -15.8 -> **-13.3** | -24.3 -> -21.3 | -13.5 -> -10.5 | -1.4 -> -1.2 | 10.4 dB | -11.7 / -7.9 | -1.5 |
| `rpg7-fire2` | -15.6 -> **-13.2** | -24.1 -> -21.4 | -11.5 -> -9.5 | -2.0 -> -1.3 | 8.6 dB | -11.8 / -8.0 | -1.4 |
| `rpg7-fire3` | -15.7 -> **-14.1** | -24.3 -> -22.3 | -11.9 -> -10.3 | -2.0 -> -1.1 | 10.3 dB | -12.8 / -8.6 | -1.3 |
| `scarh-fire1` | -21.5 -> **-19.4** | -30.3 -> -28.1 | -15.6 -> -13.7 | -1.7 -> -1.3 | 8.6 dB | -18.1 / -14.7 | -1.3 |
| `scarh-fire2` | -21.5 -> **-19.7** | -30.3 -> -28.4 | -15.6 -> -13.9 | -2.2 -> -1.1 | 8.5 dB | -18.4 / -14.8 | -1.2 |
| `scarh-fire3` | -21.7 -> **-20.2** | -30.5 -> -28.9 | -15.8 -> -14.5 | -1.7 -> -1.4 | 8.6 dB | -18.8 / -15.2 | -1.4 |
| `spas12-fire1` | -21.6 -> **-20.4** | -30.4 -> -29.1 | -15.7 -> -15.0 | -1.7 -> -1.4 | 8.7 dB | -18.9 / -15.2 | -1.5 |
| `spas12-fire2` | -21.8 -> **-20.1** | -30.5 -> -28.8 | -15.9 -> -14.6 | -1.5 -> -1.2 | 8.7 dB | -18.7 / -15.1 | -1.3 |
| `spas12-fire3` | -21.7 -> **-15.9** | -30.3 -> -24.4 | -18.0 -> -13.7 | -2.3 -> -1.1 | 7.8 dB | -14.9 / -13.3 | -1.0 |
| `suppressed-pistol1` | -34.2 -> **-31.9** | -42.9 -> -40.6 | -28.4 -> -26.1 | -10.6 -> -8.3 | 0.0 dB | -24.6 / -24.6 | -7.2 |
| `suppressed-pistol2` | -34.1 -> **-31.8** | -42.9 -> -40.5 | -28.9 -> -26.6 | -14.5 -> -12.3 | 0.0 dB | -24.6 / -24.6 | -7.2 |
| `suppressed-rifle1` | -33.1 -> **-30.0** | -41.9 -> -38.8 | -30.1 -> -27.0 | -13.0 -> -9.9 | 0.0 dB | -23.6 / -23.6 | -6.4 |
| `suppressed-rifle2` | -33.0 -> **-30.1** | -41.7 -> -38.8 | -29.3 -> -26.4 | -12.3 -> -9.3 | 0.0 dB | -23.4 / -23.4 | -6.7 |
| `sw27-fire1` | -22.2 -> **-21.6** | -31.0 -> -30.3 | -16.2 -> -15.8 | -1.3 -> -1.2 | 10.0 dB | -20.6 / -16.1 | -0.9 |
| `sw27-fire2` | -22.8 -> **-21.2** | -31.6 -> -30.0 | -16.9 -> -15.6 | -2.0 -> -1.2 | 8.8 dB | -20.2 / -16.0 | -1.0 |
| `sw27-fire3` | -22.4 -> **-21.6** | -31.1 -> -30.4 | -16.4 -> -15.8 | -1.4 -> -1.7 | 10.6 dB | -20.1 / -15.9 | -1.5 |
| `thompson-fire1` | -23.2 -> **-21.0** | -31.9 -> -29.7 | -17.2 -> -15.3 | -2.1 -> -1.1 | 8.3 dB | -19.2 / -15.6 | -1.8 |
| `thompson-fire2` | -23.3 -> **-21.3** | -32.1 -> -30.0 | -17.4 -> -15.5 | -1.7 -> -1.3 | 8.7 dB | -20.4 / -15.6 | -0.9 |
| `thompson-fire3` | -23.4 -> **-21.2** | -32.1 -> -30.0 | -17.5 -> -15.8 | -1.5 -> -1.1 | 8.5 dB | -19.5 / -16.1 | -1.7 |
| `ump45-fire1` | -23.2 -> **-20.4** | -32.0 -> -29.1 | -17.3 -> -14.8 | -2.8 -> -1.4 | 7.6 dB | -18.5 / -15.4 | -1.8 |
| `ump45-fire2` | -23.3 -> **-19.0** | -32.0 -> -27.8 | -17.3 -> -13.3 | -4.2 -> -1.1 | 6.2 dB | -17.7 / -15.0 | -1.3 |
| `ump45-fire3` | -23.2 -> **-19.6** | -32.0 -> -28.3 | -17.3 -> -13.8 | -3.4 -> -1.1 | 6.9 dB | -18.3 / -15.1 | -1.2 |
| `win21-fire1` | -21.2 -> **-19.3** | -30.0 -> -28.0 | -15.3 -> -13.7 | -2.0 -> -1.2 | 8.5 dB | -18.1 / -14.2 | -1.3 |
| `win21-fire2` | -20.8 -> **-18.9** | -29.5 -> -27.5 | -15.0 -> -13.9 | -1.6 -> -1.6 | 8.6 dB | -17.7 / -14.1 | -1.2 |
| `win21-fire3` | -21.1 -> **-16.0** | -29.7 -> -24.4 | -16.9 -> -14.4 | -2.4 -> -1.2 | 7.9 dB | -14.8 / -13.1 | -1.1 |
