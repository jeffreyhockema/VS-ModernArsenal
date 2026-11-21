# WS-D: client comfort options

New client options (`ModConfig/modernarsenal-client.json`, `.maconfig`, settings dialog, ConfigLib via `gen-feedback.js`; lang in `docs/lang-keys-feedback.json`, merged with `tools/datagen/merge-lang.js`):

| Key | Default | Effect |
|---|---|---|
| `AdsZoomStrength` 0..1 | 1 | ADS magnification = 1 + (zoom-1) * strength. 0 = no FOV zoom. Mouse sensitivity follows the real zoom. |
| `ScopeZoomAlways` | true | Guns with a real scope overlay keep full zoom regardless of the strength. Off: scopes follow the strength but keep a 1.25x floor. Decision: scopes are the one place zoom is the point, so the default protects them. |
| `MuzzleFlashIntensity` 0..1 | 1 | Scales flash particle size/alpha, the first-person flash sprite (size, brightness), the dynamic light range and the view-model light pulse. 0 = no flash, no light (own and other players' shots; smoke stays). |
| `WeaponVolume` 0..1 | 1 | Scales every gun sound played through `SoundUtil` on the client (shots, reloads, jam, casings, view-model keyframe sounds, hit/kill/headshot ticks). Gore impact sounds also go through `SoundUtil` so they scale too. Grenade/rocket sounds (`src/Explosives`) are not scaled. |
| `DevTools` | false | Registers `.mavm`. Also on with env `MA_DEV=1`. Not shown in the dialog. `.maconfig` stays public. |

## Remote sounds
The server no longer plays gun sounds in the world. `FirearmServer.PlayRemote` sends a new `GunSoundPacket` (path, position, range, volume) to nearby players (range + 4 blocks, shooter excluded where the old call excluded it); the client plays it via `SoundUtil.PlayAt` with the local WeaponVolume. Suppressed (`SuppressedSoundRange`) and unsuppressed (`SoundRange`) ranges are unchanged. Hit/kill/headshot ticks are now non-positional (`SoundUtil.PlayUi`, listener-relative).

## Lang
Hard-coded `.maconfig` messages moved to lang (`cfg-reloaded`, `cfg-usage*`, `cfg-err-*`). The `.mavm` messages stay English (dev only). No other player-facing literals found in `src/Firearms` / `src/Config`.

## Verification
- Build 0 warnings 0 errors (own dirs, deleted afterwards); validate-json OK; validate-refs: only WS-B gunsmith lang-key errors at the time (not mine; all my keys resolve).
- Boot test: the new zip boots, mod loads; `errors=30`, all from `patches/handbook-extra.json` (WS-A in progress, `extraSections` path), none from this work.
- In game (AutoShot, scratch data path, login copy deleted): ADS m4a1 wall width at strength 1 / 0.5 / 0 = overflows screen / ~1050 px / ~850 px (monotone). Flash at 1 shows the sprite, at 0 only the tracer. M40A3 scope at strength 0 still full scope zoom (ScopeZoomAlways).
- Not verified in game: WeaponVolume on other players' shots (needs a second client; the single-player AutoShot never sends the packet). Code path reviewed only.
