# v0.4 hud-text: on-screen text cut to the essentials

> **Screenshots:** the images this report refers to were removed from the repository in the 0.500 cleanup (they remain in the git history).

Setting: `HudTextFull` (ClientConfig, row in gen-feedback.js, Ammo display tab). Default false = minimal. true = the 0.3.0 wording.

## Inventory (before -> after, default minimal mode)

| Source | Before | After (minimal) | Class |
|---|---|---|---|
| HUD status line (jam, unjam, reload, sprint, empty, broken) | red sentence ("! JAMMED [R] to clear", "RELOAD [R]", "! NO 9mm AMMO ...") | empty. Jam/broken: red counter + red warning triangle; clearing: yellow triangle + progress bar; empty: red counter that flashes on a dry click; low durability (<25%): orange counter | b |
| HUD fire mode word (AUTO/BURST/SEMI) | text | pips (1 semi, 3 burst, 5 auto), hidden on single-mode guns; click + firemode clip already existed | b |
| HUD ammo type tag (FMJ, "FMJ > AP") | text | unchanged (information, not a message) | a |
| Jam event | silent (HUD only) | dry click + short view-model twitch (Kick 0.35) + red counter/glyph | b |
| Unjam | HUD text + clip + sound | clip + sound + yellow glyph + bar | b |
| Sprint-fire error toast | IngameError | removed (the gun just does not fire) | c |
| Broken gun on R / shot | IngameError x3 | dry click, red counter + glyph | b |
| No ammo for reload | IngameError | dry click + flashing red counter | b |
| Server: no type left / auto fallback / no other type | IngameDiscovery from server | now GunEvents (11-13): minimal = click only (type tag shows the result); full = old toast | b |
| Tips: firearm, grenade, jam, noammo, bench, rusted, settings | up to 7 toasts | one short hint on first gun hold ("R reload, B fire mode, N ammo type. More: handbook."), once, then never. Others only in full mode | a / c |
| Tips master switch | `.arsenal tips off` | unchanged (turns tips off completely) | a |
| Key conflict chat line | once per clash set | unchanged (actionable, rare) | a |
| Bench repair/camo/restore success chat lines | 3 chat lines | removed (the gun visibly changes, bench plays a sound); keys deleted from lang | c |
| Bench / rack reject errors, gun-disabled notice | IngameError / chat | unchanged (answer a user action; gun-disabled is an admin state) | a |
| Grenade cook HUD, hit/kill markers, gore, dummy | no text | n/a | |

Tips default: ON, but minimal (one hint). Chose this over off-by-default because the first hint is the only place the keys are named; the handbook covers the rest. Revisit if you want it fully off.

## Files
FirearmClient.cs (FullText gating, jam cue, HUD cue wiring, new events), HudAmmo.cs (glyph, pips, tint), FirearmPackets.cs (GunEvent 11-13, Type field 6), FirearmServer.cs (3 notices -> events), TipsSystem.cs, MABEGunsmithBench.cs, ClientConfig.cs/ClientConfigUi.cs, gen-feedback.js, gen-rusted.js, gen-showcase.js (dropped 3 keys), AutoShot.cs (`/mashot jam [0|1]` dev hook), lang-keys-feedback/onboarding/rusted/showcase, all lang/*.json (new keys in English; 3 dead keys removed).

## Verification
Build 0 warnings/errors; 68 unit tests pass; validate-json/refs/completeness OK; lang-coverage 0 errors; check-guide-links 0 broken; boot-test errors=0. AutoShot (scratch profile, so the first-use tip is visible): docs/reports/v04-hud-text/m4a1_normal.png, m4a1_jam.png, m4a1_empty.png. The only text on screen is the one-time tip and the counter.

## Known limits
- Jam twitch uses the existing recoil Kick, not a dedicated animation clip. Sounds are the existing dry click.
- Pips/glyph are cairo-drawn; no per-language text left in minimal mode apart from the tip.
- Fire-mode screenshot (m4a1_firemode_t50.png) is a frozen clip frame; the pips are identical to the normal shot.
- Existing players with tips already seen see nothing new.
