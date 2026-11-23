# v06r-config: config sanitising, admin UX, settings dialog, accessibility

Branch `v06r-config` (from c8245da). Hooks are marked `// v06r-config`.

## Findings

| Id | Change | Test / evidence |
|---|---|---|
| UI-2 / SRV-6 / BAL-9 / CLI-9 / UI-4 / GORE-5 | New `ConfigSanity` (NaN or Infinity -> default; a negative where the range starts at 0 -> default (lead decision); then clamp; one warning per corrected key). `ConfigSchema` is the one range table; `ArsenalConfig.Sanitize` and `GoreServerConfig.Sanitize` apply it to all fields V1 lists plus the gore floats. Client `Clamp` uses the same helper (client keeps clamp for negatives). Client `Set` rejects NaN / Infinity. GunOverrides: non-finite value dropped (no default exists), negative floored to 0, `rpm` >= 1, unknown key warned (in Sanitize; unknown gun ids still warned by `ValidateOverrides`). | `ConfigV06rTests` (NaN, Infinity, negative, huge per key; gore; overrides; client) |
| M203 floor | `ConfigSanity.ReloadSeconds` (0.05 s, NaN-proof) on server and client. | `LauncherReloadHasAFloor` |
| UI-1 | `TestMenuGate.Normalize`: unknown, empty or null means Off; `Sanitize` logs a warning; a null/missing key keeps the default "Always"; the ConfigVersion migration is unchanged. | `UnknownTestMenuModeMeansOffWithAWarning`, `TestMenuDefaultAndMigrationStay` |
| SRV-7 | `/arsenal config key value` reads the applied value back after the reload; "(clamped from X)" when it differs. | helper `AppliedText`; clamp logic covered by Sanitize tests |
| UI-5 / CLI-16 | Sliders apply at once with `Set(..., save:false)`; the file is written on mouse release, tab change, dialog close and client shutdown (`SaveIfPending`). | by inspection (log of writes not added) |
| UI-6 / CLI-16 | ViewModelFov: Clamp now means 0 or anything below 30 = default, 30..90 as is; ConfigLib keeps 0..90 (matches); the dialog slider runs 29..90, lowest position = default, the label shows the value. | `ViewModelFovRange`; screenshots |
| UI-7 | `gen-feedback.js` comments for KillSoundVolume, HeadshotSoundVolume, HudScale. | en.json has the 3 keys |

## UX features

(a) `/arsenal config` with no argument lists every option grouped by section: value, default, allowed range, `*` when changed; `/arsenal config <section>` lists one. `/arsenal status` has a "Disabled features" line (`ConfigListing.DisabledFeatures`).

(b) `/arsenal preset pvp|hardcore|casual` previews each change (`old -> new` or "already"), changes nothing; `... confirm` applies through the same file-edit-and-reload path. One data table, `ConfigPresets.cs`, from the FAQ:

| Preset | Sets |
|---|---|
| pvp | PlayerDamageMult 0.5, PlayerHeadshotMult 0.7 |
| hardcore | BossDamageMult 0.35, EnableJamming true, EnableDurability true |
| casual | EnableJamming false, BossDamageMult 1 |

Proposed README text: "Presets: `/arsenal preset pvp`, `hardcore` or `casual` shows exactly which options it would change; add `confirm` to apply it (PvP: players take half damage and softer headshots; hardcore: bosses at 0.35, jamming and wear forced on; casual: no jams, bosses at vanilla strength)."

(c) Settings dialog: "Reset this tab to defaults" button, gore slider labelled off / reduced / full, unbound hotkey `modernarsenal-settings` ("Modern Arsenal: settings dialog", registered with `GlKeys.Unknown`; the dialog is registered so the hotkey toggles it).

(d) HUD: a worn gun (durability under 25 %) shows an orange diamond glyph (also in full-text mode when no status line is shown). New client option `VisualSoundCues` (default off; gen-feedback row, dialog row, ConfigLib, Accessibility tab): a ring-with-ticks mark at the bottom left of the ammo panel for 0.6 s on every `DryClick` (jam, empty click, broken, no ammo type, M203 empty). The grenade-40 dud sound is played by the server at impact with no client event, so it has no cue (left out).

## Changed meaning / translations
- Existing English whose meaning changed: none edited. (ViewModelFov label "Gun FOV (0 = default)" still accurate.)
- New English keys (43) in `docs/lang-keys-v06r-config.json` and via gen-feedback (`VisualSoundCues`, `VisualSoundCuesComment`, `cfg-sep-Cues`, three `*Comment`); lang-coverage fails only on those.

## Behaviour changes worth a CHANGELOG line
- RustedGunLootMult NaN or negative now means the default 1 (was 0); other negative multipliers mean the default.
- ViewModelFov 1..29 now means default (was raised to 30). Existing test updated.
- Unknown TestMenuMode means Off.

Proposed CHANGELOG: "Config values are sanitised (NaN, Infinity, negatives, out-of-range) with a log warning; unknown TestMenuMode means Off; `/arsenal config` shows the applied value and lists all options by section; `/arsenal preset pvp|hardcore|casual`; `/arsenal status` lists disabled features; settings dialog: reset-tab button, gore off/reduced/full label, unbound settings hotkey, saves on slider release; worn-gun HUD glyph; option for visual cues for sound-only events; M203 reload floor 0.05 s."

## Verification
- `dotnet test`: 526 pass. `release.ps1 -Check`: all pass except lang-coverage (own new keys only). `pistol-hands.js` ran.
- AutoShot, settings dialog at 1280x720 and 1600x900, all tabs (scratch data path, lock taken and released): see SCREENS below.

Results: the dialog fits all six tabs at 1280x720 (three columns on Feedback, reset button visible above the hotbar) and at 1600x900 (two columns). Gore shows "Gore level: full", the gun FOV slider rests at its lowest position = default. Worn-gun diamond verified in game (m4a1 at 12 % durability, minimal HUD). The sound cue drawing was verified by forcing it on for one frame (temporary code, reverted): the AutoShot trigger path bypasses `DryClick`, so the real jam / empty-click trigger was not exercised in game. The unbound hotkey was not checked in Settings > Controls (no registration error was logged); `GlKeys.Unknown` as the default binding is the thing to confirm. Preset apply and the `/arsenal config` listing are covered by unit tests only (not run on a server).
