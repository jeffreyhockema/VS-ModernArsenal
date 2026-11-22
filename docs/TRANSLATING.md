# Translating Modern Arsenal

Modern Arsenal ships machine-drafted translations for German (`de`), French (`fr`), Spanish (`es-es`, copied to `es-419`), Russian (`ru`), Brazilian Portuguese (`pt-br`), Polish (`pl`) and Simplified Chinese (`zh-cn`). They are **drafts**: corrections from native speakers are very welcome, and new languages too.

## Where the files are

`ModernArsenal/assets/modernarsenal/lang/<code>.json`. The file name is the game's language code (see `Vintagestory/assets/game/lang/`; Spanish is `es-es`, not `es`). `en.json` is the source and is **generated**: do not edit it by hand (strings come from `docs/lang-keys-*.json` and `tools/datagen/`). The translation files are hand-maintained.

## Rules

- Same keys as `en.json`; translate only the values. Keys starting with `_` (the `_translation-note` header) are metadata.
- Keep placeholders such as `{0}` and `{1}` (you may reorder them). Keep the degree sign in `{0}°`.
- Keep the Vintage Story rich-text tags: `<strong>`, `<i>`, `<br>`, `<hk>keycode</hk>` (never change the code inside) and links `<a href="handbook://...">text</a>` (never change the `href`, translate the text).
- Do not translate gun names and designations (M1911, AK-47 ...), config option names (`GoreLevel`), commands (`.maconfig`, `/arsenal reloadconfig`) or paths.
- Reuse the game's own vocabulary (ingot, plank, anvil, handbook, gears ...): search `assets/game/lang/<code>.json`.
- Keep HUD and button texts short.
- `testmenu-*` and `cmd-*` (developer and admin texts) may stay English: they are English in de, ru, fr and pl for now, and translations are welcome but not a priority.
- English text uses American spelling (armor, color, gray, calibers); the translations are not affected.

## Checking your work

```
node tools/lang/lang-coverage.js            # all languages
node tools/lang/lang-coverage.js --json     # machine readable
node tools/lang/lang-coverage.js --dir <folder> --en <en.json>   # another folder
```

It reports, per language, **missing** keys, **extra** keys (warning), **placeholder** mismatches and **formatting-tag / link** mismatches, plus how many values are still identical to English. It exits with 1 on any error, so a release script can gate on it. `node tools/lang/check-guide-links.js` checks that every handbook link in `en.json` points at an existing item, block or guide page.

## When English changes

New or changed strings appear in `en.json` after a release or a merge (`node tools/datagen/merge-lang.js`). Run the coverage tool; it lists the missing keys per language. Missing keys fall back to English in game, so an outdated translation never breaks anything. Please send corrections as a pull request or an issue with the key and your proposed text.
