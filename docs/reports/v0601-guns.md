# v0.700: Thompson drum fix, sawn-off Winchester 21, TT-33, MG 42, real magazine sizes

Work from player feedback on ModDB (December 2026). Branch `v051-integration`. No new caliber, no new dependency.

## 1. Thompson
- The Type L drum model lay a quarter turn wrong. Now 171 mm across the gun, thin along the bore (`tools/modelgen-misc.js`), moved clear of the trigger guard.
- An empty stick magazine holds the bolt open, so its empty reload has no cocking and the knob stays back. The drum does not hold it (`viewmodel.json` `noHoldOpen`), so its empty reload cocks first.

## 2. The guns

| | Sawn-off Winchester 21 | TT-33 | MG 42 |
|---|---|---|---|
| caliber | 12 gauge | 7.62x25 | 7.92x57 |
| tier | iron (made from the Winchester 21) | iron | steel, two plates |
| damage / rpm / rounds | 3.5 x 8 / 180 / 2 | 5.0 / 400 / 8 | 9.5 / 1200 / 50 |
| barrel | 305 mm | 116 mm | 533 mm |
| attachments | none | suppressor | none |

- **Sawn-off**: pattern 1.3 in per yard against 0.65. That is a game value: a published test of cylinder-bore guns averaged about 0.6 in per yard and no test of a 12 inch barrel was found.
- **TT-33**: iron tier so that there is a second early pistol beside the M1911A1.
- **MG 42**: 1200 rounds a minute, single belt of 50. Not mountable on the M192 tripod: that is the American mount for the M249.

Sources: [MG 42](https://en.wikipedia.org/wiki/MG_42), [MG 42 (US wartime report)](https://lonesentry.com/articles/ttt/mg42.html), [TT pistol](https://en.wikipedia.org/wiki/TT_pistol), [Tokarev TT-33 (Small Arms Survey)](https://www.smallarmssurvey.org/sites/default/files/SAS-weapons-pistols-Tokarev-TT-33.pdf), [shotgun pattern test](https://fishgame.com/?p=36072).

## 3. Extended magazine sizes

| gun | normal | before (+50 %) | now | basis |
|---|---|---|---|---|
| M1911A1 | 7 | 11 | 10 | [commercial 10-round magazines](https://www.americanrifleman.org/content/10-round-magazines-for-m1911s) |
| M9 | 15 | 23 | 20 | [Beretta 20-round](https://beretta.com/en-us/product/beretta-92fs-magazine-9mm-20-rounds-13859791) |
| Desert Eagle | 7 | 11 | 10 | aftermarket |
| MP5 | 30 | 45 | 40 | [aftermarket 40-round](https://gunmagwarehouse.com/ets-hk-mp5-sp5-hk94-9mm-40-round-magazine.html) |
| UMP45 | 25 | 38 | 30 | **game value**: the factory only makes 10 and [25](https://en.wikipedia.org/wiki/Heckler_%26_Koch_UMP) |
| Thompson | 20 | 30 | 30 | the 30-round stick |
| M4A1, AK-47 | 30 | 45 | 40 | 40-round box magazines |
| SCAR-H | 20 | 30 | 30 | 30-round 7.62 magazines |
| M40A3 | 5 | 8 | 10 | 10-round box |
| Barrett | 5 | 8 | 10 | [Barrett's own standard size](https://barrett.net/support/faq/) |

Reload time x1.25. Guns of other mods without an entry keep +50 %.

## 4. Sounds
Free Firearm Sound Library (CC0): the TT-33 uses its PPSh recordings (the same cartridge), the sawn-off Model 12, Nova and Mossberg shells pitched up, the MG 42 a Mosin-Nagant take with an SKS crack cut to 0.42 s. Loudness: `tools/soundsrc/loudness.js --check`.

## 5. In-game check
`tools/shapepreview/autoshot/v0601-guns-run.ps1` (shot list `v0601-guns-shots.js`), real client, survival mode: hip, sights, fire, reload from partial and from empty and third person for the three guns; the Thompson's drum on the gun and its reloads from empty (drum: cocks first; stick: no cocking); the bench's saw button (no saw, ready, second click asked, cut). Rounds are taken from the stack as expected, no warnings or errors in the logs.

Not checked: the sounds by ear, and the near-to-distant loudness hand-over of the three new guns (`tools/soundsrc/gunfire-curve.js` compares with an old commit that lacks every gun added since).

## 6. Simple Ammo by default
Reason: 77 kinds of round (all calibers and loads) are too many for a first look at the mod, and the setting that cuts them to 28 was off by default and not explained. `maSimpleAmmo` now defaults to true.

| world | first start with this version |
|---|---|
| new | the Create World setting (on unless turned off) |
| existing, never had the mod | on |
| played with 0.520 or older (no stored setting) | off, keeps its rounds |
| played with 0.600 (setting stored) | keeps the stored setting |

All four were run on a scratch server (two starts per world). The first version read the save's item list in `AssetsLoaded`, when the game had already added the new items, so a world without the mod counted as an old one; it is read in `StartPre` now.

The handbook leaves out the items of the other setting, redirects links to the round the world uses, and says on the ammunition page which setting is on.

## 7. Fitted attachments
The extended magazine was drawn over the gun's own magazine. `tools/modelgen/gen-extmags.js` now makes a longer version of each gun's magazine (11 shapes in `shapes/item/gunmag/`), and the gun's own magazine elements are hidden. The suppressor (0.88) and laser (0.68) are smaller on pistols.

In-game check: `tools/shapepreview/autoshot/v0601-attach-run.ps1` (`-Classic` for a world with per-caliber rounds). All 11 magazines from the hip and in third person, one in camouflage, three reloads with rounds from the stack; suppressor and laser on two pistols; the handbook in both ammunition settings (132 items left out with Simple Ammo, 23 without). No warnings or errors in the logs.

The dev command `/mashot stack` now turns a per-caliber round, case or primer into the one the world uses, so the older shot lists still work with Simple Ammo as the default; `=code` gives exactly that item.

## 8. Two players
`tools/mp/run-mp.ps1 -Scenario guns` (new) and the standard session, two real clients on a scratch server: both pass. Covered: the TT-33, MG 42 and an M4A1 with the extended magazine fired and reloaded, the sawn-off drawn from and put back in the holster, the saw button, Simple Ammo as the default on both clients, and what the other player sees of it.

It found a bug older than this version: the bench did not send its changes to players who did not have it open, and opening it sends nothing, so a second player could see an old gun on it. `MABEGunsmithBench` now syncs on every slot change.

## 9. Special ammunition as a world option

`maSpecialAmmo` (worldconfig.json, default on). `ArsenalConfig.AmmoTypesOn` is the server option `EnableAmmoTypes` and the world setting together; every reader asks it. The server writes the result to `maSpecialAmmoActive` for the clients' handbook, and the config packet carries the world setting (`NoSpecialAmmo`). When it is off: no recipes, no trader stock, plain rounds instead of corroded ones in ruins, special rounds inert in the guns, and the handbook leaves them out and sends their links to the standard round. Side effect to know about: black powder rounds are special loads, so without them reloading starts with blasting powder.

Tests: `SpecialAmmoWorldTests.cs`; server start with it off: `tools/merge/boot-test.ps1 -WorldSpecialAmmo false`; handbook: `v0601-attach-run.ps1 -Guns book -NoSpecial`.

## 10. Shorter handbook

26 guide pages became 14. `tools/datagen/handbook-layout.js` puts them together from the text blocks the generators write; the long tables went to `docs/HANDBOOK_TABLES.md`. The eight translations were converted once with the same layout, so they keep their existing wording; only the page titles and the world settings paragraph are new.
