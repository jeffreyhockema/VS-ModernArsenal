# 0.510 loudness pass: gunshots in line with Vintage Story, and loud

Branch `v051-loud` (from v051-integration @0357059). The request: "the gun shots were definitely too quiet previously. can we make sure they're somewhat in line with the other vintage story sounds, but also with the reality of being loud firearms." Nothing was listened to (no audio device here); every figure below is measured with ffmpeg (EBU R128 max momentary loudness "M" of a 400 ms window, file padded to 2 s as `loudness.js` does, and true peak "TP"), the same method as the audit ([v051-audit-sounds.md](v051-audit-sounds.md)). **Effective level = file M + 20 log10(call volume)**, i.e. what the listener gets standing at the source. Helper scripts (Node + ffmpeg, kept out of the repo): a K-weighted sliding-window meter (checked against ffmpeg: identical M), the vanilla table, the old/new ladder (old = the files at HEAD), a limiter check and the distance model below.

## 1. How VS 1.22.7 plays a sound (decompiled)

Decompiled with ilspycmd from `G:\Games\Vintagestory` (VintagestoryLib, VintagestoryAPI, VSEssentials, VSSurvivalMod 1.22.7); OpenAL is OpenAL Soft 1.23.0 (`Lib/OpenAL32.dll`).

| Question | Answer | Source |
|---|---|---|
| Is a call volume above 1.0 honoured? | **No.** The `SoundParams.Volume` setter clamps to 0..1, and `PlaySoundAtInternal` does `sparams.Volume *= volume`, so `PlaySoundAt(..., volume: 2)` plays at 1. AL_GAIN = Volume x slider / 100; AL_MAX_GAIN is never set, so OpenAL clamps the attenuated gain to 1 once more (OpenAL 1.1: max gain applies after distance attenuation). | API `Vintagestory.API.Client/SoundParams.cs` (Volume setter); Lib `ClientMain.PlaySoundAtInternal`; Lib `Vintagestory.Client/LoadedSoundNative.cs` (source setup, `GlobalVolume`) |
| Range and rolloff | `AL.DistanceModel(0xD006)` = exponent distance, clamped. Rolloff = ln(100) / ln(range); reference distance = max(3, sqrt(range) - 2) (unless `SoundParams.ReferenceDistance` is changed from its default 3); max distance 9999. Gain = (max(d, ref) / ref)^-rolloff. The client skips the sound when the listener is further than `range`. So `range` sets the whole curve: a larger range means a larger full-volume radius AND a flatter fall-off, i.e. louder at every distance, not only audible further. At `range` itself a sound is about -20 to -24 dB, then it is cut. | `LoadedSoundNative.cs` (AL.Source 4129 rolloff, 4128 reference distance, 4131 max distance); `ClientMain.PlaySoundAtInternal` (range test) |
| Sound category and slider | `GlobalVolume` by `SoundType`: Music -> musicLevel, Weather -> weatherSoundLevel, Ambient -> ambientSoundLevel, Entity -> entitySoundLevel, everything else -> soundLevel (the "Sound level" slider). `EnumSoundType.Sound` is the default of every `PlaySoundAt` overload and of `SoundAttributes`, so gunshots, anvils, bows, creature AI sounds (howls, attacks) and block sounds all share the Sound slider; thunder uses Weather. `PlaySoundAt` returns at once when soundLevel is 0. | `LoadedSoundNative.GlobalVolume`; API `EnumSoundType.cs`, `SoundAttributes.cs`; VSEssentials `LightningFlash.cs:82` (`(EnumSoundType)3`) |
| Global master gain | The master slider is the OpenAL listener gain (`AudioOpenAl.MasterSoundLevel`, set from `masterSoundLevel` by `ScreenManager`). All sliders default to 100. Nothing else scales sounds. | Lib `AudioOpenAl.cs:53`, `ScreenManager.cs:209,811`, `ClientSettings.cs:1966` |
| Stereo files | OpenAL Soft does not spatialise multi-channel buffers, so they get no distance attenuation: vanilla's `smallexplosion` and `mediumexplosion` are stereo and play at full level anywhere inside their range. (OpenAL Soft's documented AL_SOURCE_SPATIALIZE_SOFT default, not from the decompile.) | - |

Consequence: **headroom can only come from the files.** And the files are already at full scale (next section), so "louder" means placing every shot at or near its full-scale ceiling instead of below it, and giving the guns the larger ranges that make them louder for everyone around.

## 2. Vanilla references

Each file measured from `G:\Games\Vintagestory\assets` (read only); call volume and range from the decompiled call site or the entity JSON.

| Sound | File(s) | M (file) | TP | 100 ms | Call volume | Range | Effective | Source |
|---|---|---|---|---|---|---|---|---|
| Anvil, hammer strike | `effect/anvilhit1`, `effect/anvilhit2`, `effect/anvilhit3` | -26.2 / -21.3 / -24.6 | -7.5 / -2.2 / -6.5 | -20.4 / -15.4 / -18.8 | 0.35 | 16 | **-35.3 / -30.4 / -33.7** | VSSurvivalMod ItemHammer.cs:362 |
| Anvil, merge strike | `effect/anvilmergehit` | -20.8 | -3.4 | -15 | 0.35 | 16 | **-29.9** | ItemHammer.cs:362 |
| Helve hammer on anvil | `effect/anvilhit2` | -21.3 | -2.2 | -15.4 | 1.0 (pitch 0.3-0.5) | 12 | **-21.3** | BEHelveHammer.cs:102 |
| Ore bomb (blast radius 4: small explosion, stereo) | `effect/smallexplosion` | -12.1 | -1.3 | -9.8 | 1.0 | 24*sqrt(r) = 48 | **-12.1** | VintagestoryLib ServerMain.CreateExplosion |
| Medium / large explosion (radius > 6 / > 12) | `effect/mediumexplosion`, `effect/largeexplosion` | -9.2 / -10.6 | -0.2 / 0.5 | -8.1 / -7.1 | 1.0 | 24*sqrt(r) | **-9.2 / -10.6** | ServerMain.CreateExplosion |
| Thunder, strike within 150 blocks | `weather/lightning-verynear`, `weather/lightning-nodistance` | -10.1 / -12.6 | 0.3 / -7.2 | -8.4 / -11.6 | 1 - d/180; max(0.1, 1 - d/70) | listener-relative (Weather slider) | **-10.1 / -12.6** | VSEssentials LightningFlash.cs:82,245 |
| Thunder, near / distant ambience | `weather/lightning-near`, `weather/lightning-distant` | -12.4 / -15.4 | -0.3 / -0.3 | -11.1 / -12 | 0.5..1 / 0..1 (random) | listener-relative | **-12.4 / -15.4** | WeatherSimulationLightning.cs:124-152 |
| Stone block, break / hit (pickaxe) | `block/rock-break-pickaxe`, `block/rock-hit-pickaxe` | -34.8 / -32.4 | -8.5 / -7.9 | -29 / -26.4 | 1.0 | block sound default | **-34.8 / -32.4** | API Block.cs:1097/1170 |
| Tool / armour breaks | `effect/toolbreak` | -25.7 | -9.6 | -20 | 1.0 | 32 | **-25.7** | ModSystemWearableStats.cs:220 and others |
| Mold shatters (ceramic break) | `block/ceramicbreak` | -22.1 | -7.2 | -16.5 | 1.0 | 32 | **-22.1** | BlockEntityToolMold.cs:695 |
| Tree falls | `effect/treefell` | -21.4 | -6 | -16.5 | 0.25..1 (by tree size) | 32 | **-21.4** | ItemAxe.cs:219 |
| Bow release | `bow-release` | -21.9 | 0.3 | -15.9 | 1.0 | 8 | **-21.9** | ItemBow.cs:236 |
| Arrow impact | `arrow-impact` | -21.2 | -4.5 | -15.1 | 1.0 | 24 | **-21.2** | VSEssentials EntityProjectileBase.cs:271 |
| Projectile hit notify (shooter) | `player/projectilehit` | -30.4 | -15.8 | -24.9 | 1.0 | 24 | **-30.4** | EntityProjectileBase.cs:278 |
| Spear strike | `player/strike1`, `player/strike2` | -28.8 / -28.7 | -10.1 / -9.9 | -22.8 / -22.7 | 0.35 | 16 | **-37.9 / -37.8** | ItemSpear.cs:118 |
| Knife stab | `player/stab` | -21.2 | -3.3 | -15.4 | 0.3 | 12 | **-31.7** | ItemKnife.cs:177 |
| Sling release | `tool/sling1` | -20.9 | -4.9 | -15.2 | 0.25 | 8 | **-32.9** | ItemSling.cs:237 |
| Shield block, heavy (metal / wood) | `held/shieldblock-metal-heavy`, `held/shieldblock-wood-heavy` | -18.2 / -17.6 | 0.2 / -2.2 | -13.3 / -11.9 | 1.0 | 32 | **-18.2 / -17.6** | ModSystemWearableStats.cs:346 |
| Shield block, light (metal / wood) | `held/shieldblock-metal-light`, `held/shieldblock-wood-light` | -24.5 / -27.6 | -6.3 / -5.2 | -19.4 / -21.6 | 1.0 | 32 | **-24.5 / -27.6** | ModSystemWearableStats.cs:346 |
| Player hurt | `player/hurt1`, `player/hurt2` | -30.2 / -32 | -17.7 / -15.3 | -26 / -26.2 | 1.0 (entity sound) | 32 | **-30.2 / -32** | API SoundAttributes defaults |
| Thrown stone thud | `thud` | -30.2 | -7.3 | -24.2 | 1.0 | 32 | **-30.2** | EntityThrownStone.cs:278 |
| Wolf howl | `creature/wolf/howl1`, `creature/wolf/howl2` | -12 / -14.3 | -6.8 / -8.7 | -11.4 / -13.1 | 1.0 | 110 | **-12 / -14.3** | wolf-adult.json idle task; AiTaskBase.cs:465 |
| Wolf attack | `creature/wolf/attack1`, `creature/wolf/attack2` | -16.8 / -18.5 | -5.5 / -3.9 | -14.8 / -12.8 | 1.0 | 16 | **-16.8 / -18.5** | wolf-adult.json meleeattack; AiTaskBase |
| Wolf growl | `creature/wolf/growl1` | -19.1 | -5.8 | -16.6 | 1.0 | 16 | **-19.1** | AiTaskBase |
| Bear attack roar / aggro | `creature/bear/attack`, `creature/bear/aggro` | -10.8 / -18.8 | -0.5 / -5.4 | -8.4 / -17.4 | 1.0 | 16 | **-10.8 / -18.8** | bear-adult.json; AiTaskBase |
| Drifter aggro / hit | `creature/drifter-aggro1`, `creature/drifter-hit` | -22.8 / -25.8 | -11 / -7.6 | -19.8 / -19.8 | 1.0 | 16 | **-22.8 / -25.8** | drifter.json; AiTaskBase |
| Drifter hurt / idle / death | `creature/drifter-hurt`, `creature/drifter-idle1`, `creature/drifter-death` | -34.1 / -31.7 / -33.9 | -18.8 / -18 / -21.8 | -29.1 / -29 / -30.7 | 1.0 | 16-32 | **-34.1 / -31.7 / -33.9** | entity sounds |
| Footsteps (stone / gravel / grass) | `walk/stone1`, `walk/gravel1`, `walk/grass1` | -44.3 / -45.1 / -52.5 | -20.8 / -23.1 / -34.8 | -38.3 / -39.7 / -47 | file | - | **-44.3 / -45.1 / -52.5** | context |
| Creek ambience / leafy wind | `environment/creek`, `weather/wind-leafy` | -39 / -32.3 | -19.9 / -21.8 | -37.7 / -31.8 | file (Ambient / Weather slider) | - | **-39 / -32.3** | context |

What the table says:
* **Vanilla's impulsive sounds sit at full scale with M about -18 to -22**: bow release -21.9 (TP +0.3, it clips), arrow impact -21.2, a heavy hit on your shield -17.6 / -18.2, a mold shattering -22.1. They are short events like a gunshot (their 100 ms loudness is 5-6 LU above M, the same shape as our cracks). Smithing is quiet as played: the hammer strike file is -21.3 at best but the hammer plays it at volume 0.35, **-30.4 at the smith's ear** (merge strike -29.9). Spear, knife and sling are played at 0.25-0.35 (-32 to -38).
* **The loudest vanilla sounds are long, dense ones**: thunder within 150 blocks -10.1 (Weather slider, listener-relative), explosions -9.2 to -12.1 (the ore bomb is the small one, -12.1, stereo, so no distance fall-off inside 48 blocks), the bear's attack roar -10.8, a wolf howl -12 (range 110).
* Footsteps -44 to -52, ambience -32 to -39.

## 3. Why the old shots were quiet, and the ceiling

The fire masters (`tools/soundsrc/loudness-orig/`) are peak-normalised to -1 dBFS. A gunshot's 400 ms loudness is set by its 20-30 ms crack (10 ms RMS envelopes: about -8 dB for 20 ms, then a fall of 20-40 dB before the echo), so **a master at full scale measures only -20 to -23 LUFS-M**. The old ladder then stepped every gun DOWN from that ceiling so the Barrett could stay on top: pistol -28 (5-7 dB under its own master), .22 -34.3 (12 dB under; quieter than an anvil strike as vanilla plays it).

Limiting the crack does not buy loudness: the limiter in `loudness.js` (ceiling -2 dBFS, attack 1 ms, release 40 ms) at +4 dB of drive raises M by only 0.4-1 LU on most masters (M4A1 fire1: +9 dB of drive gives +1.2 LU and squares off the crack). Measured ceiling per master (M at +4 dB of drive): .22 -22.3 (weakest variant), M1911 -22.8, M9 -23.6, Deagle -22.1, S&W -22.8, MP5 -22.4, Thompson -23.1, M4A1 -22.0, AK -21.1, Marlin 336 -22.0, M249 -23.6 (+7 dB: -22.5), SCAR -21.1, BAR -20.5, Garand -21.2, Model 70 -21.1, R870 -21.5, SPAS -21.8, Win 21 -20.8, M40A3 -21.2, Barrett -20.7, RPG -13.9, explosions -10.6, flashbang -19.1. The class target is set by the weakest variant of each set (the check allows +-1 LU), so every centerfire gun lands in -23 .. -20.5.

So the honest result: **the shots now match the loudest vanilla impulsive sounds at full volume (bow release, arrow impact) and cannot exceed them in M at the same peak level with these recordings.** A further step for big guns needs denser masters (a designed body/boom layer per class, a sound-design pass with listening), not gain. What makes a rifle much bigger than a pistol in game is the range (section 5): the bigger guns stay loud far further out.

## 4. The ladder, old and new

| Sound set | Old M | New M | Change | New TP (max) | 100 ms old -> new |
|---|---|---|---|---|---|
| Marlin 39A (.22 LR) (`weapon/marlin39a-fire1..3`) | -34.3 | **-24.7** (-24.7..-24.7) | +9.6 | -2.6 | -29.9 -> -20.3 |
| M1911 (`weapon/m1911-fire1..3`) | -28.2 | **-23** (-23.2..-22.8) | +5.2 | -1.6 | -22.2 -> -17.1 |
| M9 (`weapon/m9-fire1..3`) | -28.2 | **-23.3** (-23.6..-23.2) | +4.9 | -1.6 | -22.3 -> -17.6 |
| Desert Eagle (`weapon/deagle-fire1..3`) | -26.1 | **-22.6** (-22.9..-22.3) | +3.5 | -1.8 | -20.1 -> -16.6 |
| S&W Model 27 (`weapon/sw27-fire1..3`) | -26.6 | **-22.5** (-22.8..-22.2) | +4.1 | -1.3 | -20.6 -> -16.5 |
| MP5 (`weapon/mp5-fire1..3`) | -26.2 | **-23.2** (-23.3..-23.1) | +3.0 | -1.4 | -20.2 -> -17.2 |
| UMP45 (`weapon/ump45-fire1..3`) | -26.2 | **-23.2** (-23.3..-23.2) | +3.0 | -2.8 | -20.2 -> -17.3 |
| Thompson (`weapon/thompson-fire1..3`) | -26.2 | **-23.3** (-23.4..-23.2) | +2.9 | -1.5 | -20.2 -> -17.4 |
| M4A1 (`weapon/m4a1-fire1..3`) | -25.1 | **-22.8** (-22.9..-22.6) | +2.3 | -1.6 | -20.2 -> -17.9 |
| AK-47 (`weapon/ak47-fire1..3`) | -25.1 | **-22.6** (-22.6..-22.6) | +2.5 | -2.2 | -19.1 -> -16.6 |
| Marlin 336 (`weapon/marlin336-fire1..3`) | -25 | **-22.6** (-22.7..-22.6) | +2.4 | -2 | -20.2 -> -17.8 |
| M249 (`weapon/m249-fire1..3`) | -24.8 | **-22.5** (-22.7..-22.3) | +2.3 | -1.5 | -18.9 -> -16.8 |
| SCAR-H (`weapon/scarh-fire1..3`) | -24 | **-21.6** (-21.7..-21.5) | +2.4 | -1.7 | -18.1 -> -15.6 |
| BAR (`weapon/bar-fire1..3`) | -24.1 | **-21.7** (-21.8..-21.6) | +2.4 | -1.8 | -19.3 -> -16.9 |
| M1 Garand (`weapon/garand-fire1..3`) | -23.6 | **-21.7** (-21.8..-21.6) | +1.9 | -1.8 | -18.5 -> -16.7 |
| Model 70 (`weapon/model70-fire1..3`) | -23.1 | **-21.7** (-21.9..-21.5) | +1.4 | -1.7 | -18.1 -> -16.6 |
| Remington 870 (`weapon/r870-fire1..3`) | -23.2 | **-21.5** (-21.7..-21.3) | +1.7 | -1.4 | -18.1 -> -16.6 |
| SPAS-12 (`weapon/spas12-fire1..3`) | -23.1 | **-21.7** (-21.8..-21.6) | +1.4 | -1.5 | -17.9 -> -16.5 |
| Winchester 21 (`weapon/win21-fire1..3`) | -22.6 | **-21** (-21.2..-20.8) | +1.6 | -1.6 | -17.2 -> -15.7 |
| M40A3 (`weapon/m40a3-fire1..3`) | -22.1 | **-21.2** (-21.2..-21.2) | +0.9 | -1.3 | -17.3 -> -16.5 |
| Barrett M82 (`weapon/barrett-fire1..3`) | -20.8 | **-20.7** (-20.9..-20.6) | +0.1 | -1.7 | -15.4 -> -15.3 |
| M79 / M203 (`weapon/m79-fire1..3`) | -27 | **-23** (-23..-23) | +4.0 | -8.1 | -23.3 -> -19.3 |
| RPG-7 (`weapon/rpg7-fire1..3`) | -19.1 | **-15.7** (-15.8..-15.6) | +3.4 | -1.4 | -15.4 -> -12.2 |
| suppressed pistol class (.22, pistols, SMGs) (`weapon/suppressed-pistol1..2`) | -40.2 | **-34.2** (-34.2..-34.1) | +6.0 | -10.6 | -34.7 -> -28.7 |
| suppressed rifle class (`weapon/suppressed-rifle1..2`) | -37.1 | **-33** (-33.1..-33) | +4.1 | -12.3 | -33.7 -> -29.7 |
| distant pop (pistol, SMG, .22) (`weapon/distant-pistol1..2`) | -33.1 | **-29.6** (-29.6..-29.6) | +3.5 | -7.9 | -27.8 -> -24.4 |
| distant crack (rifle, shotgun, LMG, .308) (`weapon/distant-rifle1..2`) | -30 | **-28.1** (-28.1..-28) | +1.9 | -8.2 | -27.3 -> -25.4 |
| distant boom (Barrett, launchers) (`weapon/distant-heavy1..2`) | -27 | **-26** (-26..-26) | +1.0 | -7.7 | -24.1 -> -23 |
| explosion (grenade, rocket, 40 mm HE) (`explosive/explosion1..3`) | -15.1 | **-11.7** (-11.8..-11.6) | +3.4 | -1.6 | -13.5 -> -10.5 |
| flashbang bang (`explosive/flashbang1..2`) | -20.7 | **-20.2** (-20.3..-20.1) | +0.5 | -2 | -15.9 -> -15.4 |

For comparison (effective, section 2): anvil strike -30.4, bow release -21.9, arrow impact -21.2, shield block (heavy) -17.6 / -18.2, wolf howl -12, ore bomb -12.1, medium / large explosion -9.2 / -10.6, near thunder -10.1. Fire sounds are played at volume 1 for the shooter and for other players (WeaponVolume / GunshotVolume 1), so file M is the effective level.

Notes:
* .22 Marlin 39A: -34.3 -> -24.7 (+9.6 dB), now 5.7 LU over an anvil strike (-30.4) and about 3 LU under a bow release (-21.9); still the quietest unsuppressed gun. It could go 2 LU higher (its ceiling is -22.3), but then it would sit level with the pistols.
* Audit #5 (M249 under its 5.56 peers): the M249 class gets up to 7 dB of crack limiting (`loudness.js` per-class max boost) and now measures -22.5 against the M4A1 / AK / Marlin 336 at -22.8 / -22.6 / -22.6. Closed.
* Audit #1 (A_34P slap-back): closed by v051-art-sound (`midTake()` in recipes.js); the masters were not rebuilt here.
* Audit #17 (.22 range larger than the 1911's): closed by v051-art-sound (56 -> 40) and kept: the .22 is now 48 against the pistols' 64.
* Suppressed shots rise with the guns but stay 11 LU (pistol) / 10 LU (rifle) under their class: a little under a vanilla player-hurt sound (-30.2), clearly quieter, not silent.
* Distant variants rise 1-3.5 LU, chosen so the hand-over from the close sound at 85 % of the range is a step of 2 dB or less (section 5).
* Limiter check (each shipped file against its master at the same overall gain, 10 ms windows, aligned): crack gain reduction 0 to -7.2 dB (deepest: M249, then M1911 fire3 / M9 fire3 / Barrett fire1 / SPAS / Win 21 at -4.4..-5.3), and after 60 ms every set is back within 1.6 dB of the unlimited master (rpg7-fire1 1.6 dB over its dense first 100 ms; most under 1 dB, which is the measuring noise of a re-encoded transient). Release 40 ms: no audible pumping is expected; the explosion (-10.5 needed 3-4 dB of limiting through the whole body) and the RPG (-14.5 needed up to 3 dB) were set 1 LU lower for that reason. True peak of every file <= -1.3 dBTP.

## 5. Range and the distant layer

`soundRange` per category (`Shared/FirearmProps.cs`; the field default is also the range of the "battle" category of the Garand and SCAR-H, which has no case) and the per-gun overrides (`tools/datagen/gen-v06g.js`, `gen-v06-launchers.js`):

| | old | new | full-volume radius (ref) | near layer to | distant layer to |
|---|---|---|---|---|---|
| .22 Marlin 39A | 40 | 48 | 4.9 | 41 | 120 |
| pistol (M1911, M9, Deagle) | 48 | 64 | 6.0 | 54 | 160 |
| SMG, S&W 27, M79 / M203 | 64 | 80 | 6.9 | 68 | 200 |
| rifle, shotgun, LMG, battle, hunting | 96 | 128 | 9.3 | 109 | 320 (cap) |
| sniper (M40A3, Barrett), RPG | 128 / 96 | 160 | 9.3 for other players (the client caps the remote close range at 128) | 128 | 320 (cap) |
| suppressed | 16 (subsonic 10) | unchanged | | | |

Effective level for a listener at a distance (close sound inside 85 % of the range, then the distant variant; distance curve from section 1; old / new):

| Gun (M old / new, range old / new) | 5 b | 10 b | 20 b | 30 b | 50 b | 80 b | 120 b | 200 b | 300 b |
|---|---|---|---|---|---|---|---|---|---|
| .22 Marlin 39A | -36 / **-25** | -43 / **-32** | -51 / **-39** | -55 / **-43** | -49 / **-44** | -53 / **-48** | - / **-51** | - / - | - / - |
| M1911 / M9 | -28 / **-23** | -36 / **-28** | -43 / **-35** | -47 / **-39** | -47 / **-44** | -51 / **-45** | -55 / **-49** | - / - | - / - |
| MP5 / UMP / Thompson | -26 / **-23** | -31 / **-27** | -38 / **-33** | -42 / **-37** | -46 / **-41** | -49 / **-44** | -52 / **-47** | - / **-51** | - / - |
| M4A1 / AK-47 | -25 / **-23** | -27 / **-23** | -33 / **-29** | -37 / **-32** | -41 / **-37** | -46 / **-40** | -46 / **-42** | -50 / **-46** | - / **-48** |
| R870 / SPAS-12 | -23 / **-22** | -25 / **-22** | -31 / **-28** | -35 / **-31** | -39 / **-35** | -44 / **-39** | -46 / **-42** | -50 / **-46** | - / **-48** |
| M40A3 | -22 / **-21** | -23 / **-22** | -28 / **-28** | -32 / **-31** | -36 / **-35** | -40 / **-39** | -44 / **-42** | -48 / **-46** | -50 / **-48** |
| Barrett | -21 / **-21** | -21 / **-21** | -27 / **-27** | -31 / **-30** | -35 / **-35** | -39 / **-38** | -41 / **-42** | -45 / **-44** | -47 / **-46** |
| RPG-7 | -19 / **-16** | -21 / **-16** | -27 / **-22** | -31 / **-25** | -35 / **-30** | -40 / **-33** | -43 / **-37** | -47 / **-44** | - / **-46** |
| Explosion (close only) | -15 / **-12** | -17 / **-14** | -23 / **-20** | -27 / **-24** | -31 / **-28** | -36 / **-32** | - / - | - / - | - / - |

"-" = not heard (beyond the distant range). Values are LUFS at the listener (old / **new**), from the measured file levels and the decompiled curve; the explosion has no distant layer (range 96; the vanilla small-explosion sound the engine adds is stereo, so flat -12.1 inside its 24-block range).

The near-to-distant hand-over step drops for every class (.22 11.1 -> 4.3 dB, pistol 4.4 -> 1.9, rifle 2.5 -> 1.5, Barrett 1.8, RPG -3.2: its launch is far louder than any distant boom). A rifle at 50 blocks is now about as loud as a pistol was at 10, a pistol at 30 as a rifle was at 50; the Barrett hardly changes (it was already at its ceiling; between 109 and 128 blocks it now keeps the close report instead of the boom). The 320-block distant cap (`GunAcoustics.MaxDistantRange`, packet fan-out bound) and the 2.5x `DistantRangeMult` are unchanged: rifles, snipers and the Barrett all reach 320 m. The noise radius that aggroes creatures (`NoiseRadius`) is a separate value and is not changed.

## 6. Client setting: Gunshot volume

`GunshotVolume` (0..1, default 1) in `ModConfig/modernarsenal-client.json`, a slider in `.maconfig` (Feedback tab, next to Weapon volume) and on the ConfigLib screen (`tools/datagen/gen-feedback.js` row; labels in the generated `docs/lang-keys-feedback.json`). It multiplies, for the local listener only, every Modern Arsenal gunshot and blast: own and remote fire sounds, suppressed and distant shots, explosions and flashbangs (`SoundUtil.IsBlast` / `ClientVolume`, applied in `SoundUtil.PlayAt` and `ExplosiveSounds.PlayAt`), on top of the existing `WeaponVolume` (which still scales everything incl. reloads). Reloads, handling, casings, gore and UI ticks are not affected. A value above 1 could not be honoured anyway (section 1), so the range is 0..1. Unit tests: the clamp and which paths count as blasts.

## 7. Hearing model

* Ear ringing (`HearingClient`): triggered by category (`GunAcoustics.RingLoudness`), not by file level, so nothing changed in when or how strongly it rings. The ring tone is -21.8 LUFS-M played at `EarRingingVolume` 0.5 x strength, at most -27.8: before, it was as loud as the pistol shot that caused it (-28); now it sits 5-7 LU under the shot (pistol -23, rifle -22.7, Barrett -20.7). The flashbang tinnitus (-22) stays just under its bang (-20.2).
* Enclosed spaces (`EnclosedNoiseMult`) scale the creature noise radius on the server; independent of file levels and ranges, unchanged.
* Hearing protection: the mod has none. `GunshotVolume` is the player's own lever.
* Muffle after a strong ring / flashbang: unchanged (on/off engine filter).
* Gore, impacts, handling (-29..-31) now sit 7-9 LU under the shots instead of 2-4.

## 8. Verification

* `node tools/soundsrc/loudness.js --check`: OK. Every classified file within +-1 LU of its target, the ladder checks hold (suppressed >= 10 LU under, pistol < rifle < sniper < Barrett, shotgun < Barrett, rifle < RPG, distant pistol < rifle < heavy), true peak of every levelled file <= -1.3 dBTP.
* `tools/release.ps1 -Sounds` (FULL): every generator step PASS (sound steps: gore, bullet flight, bayonet, process.js skipped without `SOUNDDL`, gen-hearing, loudness --apply), validate-json, validate-refs + z-fight, validate-completeness PASS; it stops at **validate: translations** as expected (the two new keys `GunshotVolume`, `GunshotVolumeComment` join the 70 untranslated 0.510 keys; English lives in the generated `docs/lang-keys-feedback.json` like every client setting). The steps after it, run by hand: check-guide-links 793 links, 0 broken; test-ballistics passed; loudness --check OK; `dotnet test` **645 passed** (631 + 14 new cases: the GunshotVolume clamp, the blast paths, the battle / launcher ranges, the pistol range 64); `build.ps1` Release 0 warnings, 0 errors, `dist/modernarsenal_0.510.0-pre.1.zip` 9360 KB; `tools/merge/boot-test.ps1 -FailOnError` **errors=0**.
* Changed files: 83 sounds (every fire file except barrett-fire3, whose target and gain did not change, suppressed x4, distant x6, explosion x3, flashbang x2), no handling, gore, UI or master (`loudness-orig/`) file. Data: `soundRange` in `m79.json`, `marlin39a.json`, `sw27.json` (from the generators), `configlib-patches.json`, `en.json` (GunshotVolume labels, hearing page ranges).
* **Two ffmpeg builds on this machine** (hand-off): Git Bash resolves miniconda's ffmpeg 4.3.1 (`C:\ProgramData\miniconda3\Library\bin`), PowerShell and therefore `release.ps1` resolve WinGet's ffmpeg 7.1.1. Every committed .ogg (HEAD and this commit) is a 4.3.1 encode. Run from PowerShell, `release.ps1 -Sounds` re-encodes about 230 sound files (handling, gore and the distant masters in `loudness-orig/` too) with level differences up to 0.3 LU: a fixed point per ffmpeg build, not across them. This commit keeps the 4.3.1 builds (the sound steps re-run from Git Bash after the PowerShell chain; only the 83 intended files differ from HEAD). Suggest pinning one ffmpeg in `release.ps1` / the sound scripts.

## 9. In-game listening checklist

1. **Anvil**: smith at an anvil (hammer strikes), then fire the Marlin 39A beside it: the .22 should be clearly louder than a hammer strike, not jarring. Then the M1911, the M4A1, the R870: each a small step up; the Barrett and the RPG on top.
2. **Bow**: shoot a vanilla bow, then the 39A, an M1911 and an M4A1: by the numbers the .22 is a little quieter than the bow release, the pistol about level, the rifle level to slightly louder. If that feels too tame for firearms, the next step is denser fire masters (section 3), not gain. If shots now feel too loud, the **Gunshot volume** slider in `.maconfig` should take them down without touching reloads.
3. **Thunder / wolves**: in a storm, a near thunderclap and a grenade 10 blocks away should be in the same league; a wolf howl next to you a little louder than a rifle shot.
4. **Distance (two clients, `tools/mp/run-mp.ps1` or a friend)**: one fires an M1911, M4A1 and Barrett at 10, 30, 60, 110 and 200 blocks. The pistol should still be clearly audible at 30-50, the rifle loud at 60 and present at 110 (hand-over to the rolling distant crack, no jump), the Barrett a deep boom at 200. A .22 at 40-50 blocks: faint pop.
5. **Full auto**: long M249 and M4A1 bursts and a Thompson burst: no crackle, no "breathing" tail between shots.
6. **Suppressed**: a suppressed M4A1 and a suppressed .22 next to you: clearly quieter than unsuppressed, still audible; nothing at 30 blocks.
7. **Cave**: an M4A1 shot in a cave: ring under the shot, muffle as before.
8. **Explosions**: a grenade and an RPG hit at 10-30 blocks, an ore bomb for comparison: about the same, no distortion. Flashbang at 5 blocks.
9. **Gunshot volume** slider at 0.5 and at 0: shots and explosions drop, reloads and hit ticks unchanged.
