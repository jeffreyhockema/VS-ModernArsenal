# Leftovers before 0.3.0

`tools/release.ps1`: 21/21 PASS (107 s), boot test `errors=0`, no new warnings (the validate-refs "declared but unused" and orphan-asset warnings were already there). `dist/modernarsenal_0.3.0.zip` built, not installed.

## 0. Guard against a truncated gen.js
`tools/merge/validate-completeness.js` now reports an error for every gun item whose JSON lacks `textures`, `tpHandTransform` or `holdAnimation` (searched recursively, also inside `attributes`). It runs in release.ps1 as the "validate: completeness" step, so a gen.js that loses its tail (lang, guide, `merge-transforms`) fails the release instead of silently dropping item data.

## 1. README and guide
- Already complete when checked field by field against `src/Config/ArsenalConfig.cs`, `ClientConfig.cs` and `GoreServerConfig`: every server, client and gore option.
- Added/fixed in README: `/arsenal config [key] [value]` (list, show, set; dotted keys, comma lists), `/arsenal loottest [count] [type]`, `.arsenal tips status|reset|on|off`, `.maconfig set KEY VALUE`; `DisabledGuns` now documented as a runtime filter of trader stock and the rusted-gun loot roll (README table, Known limitations, `docs/FAQ.md`, `MODDB.md` known-issues line; the MODDB screenshot table was not touched).
- Guide pages (`tools/datagen/gen-guide.js`): Controls page gets a "More options" paragraph (AdsZoomStrength, ScopeZoomAlways, MuzzleFlashIntensity, WeaponVolume, DevTools, `.arsenal settings`, `.arsenal tips ...`); Server page gets a command paragraph (`/arsenal status`, `config`, `loottest`) and a new traders sentence.

## 2. WeaponVolume
- Gore impact sounds were already routed through `SoundUtil` (`GoreFxClient`, `TargetUtil`). The gib landing sound (`MAGibRenderer`) now uses `SoundUtil` too.
- Grenade, rocket, flashbang and bounce sounds were played by the server (`world.PlaySoundAt`), so a client could not scale them. `ExplosiveSounds.PlayAt` now: on a client multiplies by `WeaponVolume`; on the server sends the existing `GunSoundPacket` (firearms channel) to every player in range and each client plays it locally. `GunSoundPacket` got an optional `FixedPitch` field (ProtoMember 7, for the flashbang), which is a protocol change covered by `networkVersion` 0.3.0. Falls back to the old server sound if the channel is missing. Not covered: the vanilla explosion sound from `CreateExplosion`, the vanilla gib-harvest squish and the steel target clang (server-played game sounds).

## 3. Gore particle budget
`GoreSprayer.Entry/Exit` (client): droplets, mist and fine mist now use exact counts instead of min + random(min) (about 1.5x the nominal number), with fewer and bigger droplets (1.4x / 1.5x size) and slightly larger mist quads. Rifle hit at Full, expected particles: entry 10 drops + 4 mist + 3 fine = 17; exit 14 + 6 + 3 + 4 fine + 5 jet + 3 gobbets = 35; total about 52 (was 70-90, budget 60). The caliber and material tables are unchanged. Headshot, gib, kill-cloud and fountain bursts are unchanged. `docs/PERFORMANCE.md` (B6 and finding 1) updated. Counted from the code, not measured in game: worth a look in the client.

## 4. Lang delta
`lang-coverage`: 803/803 keys in all 8 drafts before and after; nothing missing. The only new/changed English texts were the guide paragraphs from item 1 (Controls "More options", Server commands and traders) and the item 6 escapes; they were machine-drafted into de, fr, es-es, es-419, ru, pt-br, pl and zh-cn (tags and command names kept; `cmd-*` stay English).

## 5. Release prep
- `modinfo.json`: version and `networkVersion` 0.3.0.
- CHANGELOG: `[Unreleased]` is now `[0.3.0] - 2026-11-21`; added entries for the art passes, premium WS-A..D, the particle budget, WeaponVolume, admin tools, the sound-loader fix, the gen.js fix and guard, the VTML fix and the killmarker port.
- `tools/texgen/gen-killmarker.js` replaces the Python script (removed with `git rm`, not committed). Compared against the existing `killmarker.png`: same size and layout, total alpha within 0.4 %, edge pixels differ by up to 70/255 alpha (line cap shape). The shipped PNG was left as is.

## 6. `.maconfig` VTML error
Cause: bare `>` characters in chat-rendered lang texts (VTML): `cmd-maconfig-desc`, `cfg-usage`, `cfg-usage-set` (`<key> <value>`), and "Settings > Controls" in `keyconflict` and the handbook controls page. Fixed in the generator sources, `docs/lang-keys-*.json`, `en.json` and all 8 translations: `<key> <value>` became `KEY VALUE`, ` > ` became ` &gt; `. I could not reproduce the log line without the client; the QA agent should confirm `.maconfig` opens cleanly and that the handbook renders "Settings > Controls".
