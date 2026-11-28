# 0.510 art batch B: the 14 original guns

Branch v051-art-orig. Sheets (emulator `viewmodel-emu.js`, hip left / ADS right): [before-a](img/v051-art-orig/before-a.jpg) / [after-a](img/v051-art-orig/after-a.jpg) (M4A1, SCAR-H, M249, R870), [before-b](img/v051-art-orig/before-b.jpg) / [after-b](img/v051-art-orig/after-b.jpg) (UMP45, Barrett, M40A3, MP5, Deagle, M9).

Key finding: the ADS eye sits at sight.x minus adsDist/scale (about 6.4 u behind the sight point). A rear sight further back than that is never drawn, which is why the SCAR-H aperture was invisible. Also `Gun.b()` snaps every cuboid to a 0.25 u grid, so thin sight ears were impossible; `lib.js` gained `bf()` (same as `b()`, no snap, additive).

| Row | What changed (file) | Result |
|---|---|---|
| #2 M4A1 | gen-a.js: housing 0.56 u wide (was 0.8), 0.13 u ears, 0.3 u aperture on the sight line, charge handle lower/narrower. Part names unchanged (foldWithOptic still valid). | Reads as a ring round the front post, no slab. |
| #8 SCAR-H | gen-b.js: Picatinny 0.5 u wide, ribs 0.1 u proud (new `top_rail2_rib*`, gap under the sight), flip-up ring moved to x 14.2..14.8 (eye-distance) on `rail_rear_sight`, 0.3 u hole. | Pyramid gone; real aperture with post centred. |
| #9 M249 | gen-b.js: leaves 0.15 u (notch 0.54), base slimmer, carry-handle posts 0.18 u. | U-notch with post visible; handle bar still pokes above at the left. |
| #10 R870 | gen-b.js: rear notch between two thin ears, bead raised, `guns.r870.sight` y 7.75 -> 8.05 (the old line grazed the receiver top), receiver pins, step line, roll-mark dashes. | Bead-in-notch picture; receiver rear face is still a big dark block. |
| #11 Barrett, M40A3 | gen-b.js `ocularRing()`: rubber eyecup ring (`scope_eyecup_t/b/l/r`, replaces M40A3 `scope_eyecup`), recessed pane, reticle bar removed, glass decal colour deep blue-green with a glint. | Dark glass in a ring; no blue sticker. Lens texture still batch C's. |
| #21 UMP45 | gen-a.js: low drum, 0.11 u ears (notch), rail ribs 0.13 u. | Post visible in a notch; hip battlements flattened. Receiver side still plain. |
| P3 | Deagle/M9 rear sights thinner with 0.3 u notch, MP5 drum narrower (rear_sight_hole_* moved to stay connected), SPAS shield alu -> gm, M40A3 cheek highlight 10 -> 3. | done |
| #35 texel density | skipped: needs a global palette-density change that touches textures (batch D) and risks the look. | not done |
| SPAS hinge, RPG PGO box | not touched. | not done |

Not done: no in-game AutoShot round (emulator only); judge the real client before release.

Checks: z-fight 0, conn all 14 guns one component, 624 tests pass, build ok, boot errors=0, check-guide-links, test-ballistics, loudness OK. `release.ps1` stops at lang-coverage (68 untranslated 0.510 keys on the base branch, not ours).

Hand-offs: translations for the 68 keys (lang owner); lens glass texture (batch C).

## Follow-up (lead review) and in-game round

- SCAR-H: the rear aperture is now a slim flip-up: a 0.12 u stem carries a square ring (wall 0.09 u, 0.3 u hole on the sight line); emulator ADS shows a thin ring with the post centred.
- M249: leaves 0.08 u, base and notch block narrower and lower, carry handle bar and posts lowered (about 0.3-0.4 u). In the real client the M249 leaves still read as chunky posts because the gun is drawn larger than in the emulator; the final 0.08 u thinning came after the in-game round and was not re-shot.
- One AutoShot round (hip + ADS of m4a1, scarh, m249, r870, ump45, barrett, m40a3, deagle, m9, mp5): [ingame-a](img/v051-art-orig/ingame-a.jpg), [ingame-b](img/v051-art-orig/ingame-b.jpg). Read: M4A1, SCAR-H, R870 and UMP45 ADS show a thin ring or notch with the post centred; Barrett and M40A3 hip scopes show dark glass in a rubber ring (their ADS is the scope overlay); Deagle, M9 and MP5 sights are no longer cubes. The first-run help text over m4a1/scarh is the game's hint dialog, not ours.
