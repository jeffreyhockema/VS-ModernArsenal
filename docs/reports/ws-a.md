# WS-A report: docs, handbook, release package

## Delivered
- A0 `tools/datagen/merge-lang.js`: lang-only merge (additive files, override files `lang-keys-guide.json` / `lang-keys-polish.json`, duplicate-conflict error, `--check`); gen.js now uses it. Idempotent.
- A1 handbook: 8 generated guide pages (`tools/datagen/gen-guide.js`: getting started, controls, ammo, bench, wear, explosives, gore, server) + the 3 existing pages, all titled "Modern Arsenal NN: ...". Live `<hk>` tags (reload, firemode, ammotype, inspect, testmenu), 265 item/block/page links (checked by `tools/lang/check-guide-links.js`, 0 broken).
- A3 extraSections as **JSON patches** (`patches/handbook-extra.json`, 59 ops; ammo, attachment slots, also found, sold by for 14 guns; rusted guns/parts source; ammo fired-by/sold-by; kit; bench). No item JSON rewritten. Parent path fixed after the lead's boot error (creates `/handbook` when absent).
- A2 unified hotkey names "Modern Arsenal: ..." (lang only, in lang-keys-guide.json).
- A4 README rewrite (features, install, controls incl. I and F8, client + server + Gore tables, compatibility, updating, removal, limitations, licence); stale lines in DEVELOPMENT.md / DESIGN.md fixed; versioning rule documented.
- A5 MODDB.md (889 words), A6 CHANGELOG.md (0.1.0, 0.2.0, Unreleased 0.3.0), A7 docs/FAQ.md, A8 modinfo description (no website; networkVersion rule in DEVELOPMENT.md; must be 0.3.0 at release).
- A9/A10 `tools/lang/lang-coverage.js`, `docs/TRANSLATING.md`, machine-drafted de, fr, es-es (+ copy es-419), ru, pt-br, pl, zh-cn: 803/803 keys, 0 errors.

## Notes
- Spanish code is `es-es` (game has no `es`); `es.json` would never load.
- Translations are a snapshot of 803 keys; later keys (e.g. WS-B `bench-settings`, not yet in en.json) will show up as missing: rerun the checker.
- Screenshots in MODDB.md are interim; exactly one gore image.
- Guide text mentions the bench Settings button, tips, `/arsenal status|config`: WS-B items, verify at release.
- Verified: validate-json OK, validate-refs 0 errors, coverage 0 errors, Release build, boot-test errors=0. No in-game handbook check done (link format `item-modernarsenal:<code>` derived from decompiled `PageCodeForStack`).
