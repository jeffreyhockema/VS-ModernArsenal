# Modern Arsenal - Feature Opportunities

Research basis: VS ModDB pages and comments for Firearms (Maltiez), Century Arms, Rusty Shell, Extra Firearms, More Smoke and Powder, Combat Overhaul; TaCZ and Vic's Point Blank pages (Minecraft). Web search was limited (no Reddit or full forum threads surfaced). Demand claims below are marked **[cited]** where a page said it, or **[inferred]** where it comes from genre norms. I did not review the codebase beyond DESIGN.md, so effort estimates assume the module layout in DESIGN.md.

## What the VS audience says (evidence)

- Players keep asking for more guns and for full-auto/MG weapons, but the base game's setting pushes back: a forum poster says modern cartridge arms are "a whole different animal" and out of lore. Century Arms' author declined full-auto/mounted guns for WWI-focus reasons. [Extra Firearms thread](https://www.vintagestory.at/forums/topic/15442-extra-firearms-an-addon-for-maltiezs-firearms-mod), [Century Arms](https://mods.vintagestory.at/show/mod/46369). Modern Arsenal fills an unserved niche; lore framing matters.
- Balance vs. other mods: a server admin said gun speed/damage "cant keep up" with strengthened drifters and asked for a config option. [More smoke and powder](https://mods.vintagestory.at/show/mod/25011). Damage multipliers and config are a repeat ask.
- Dependencies: users ask for gun mods that do not require Combat Overhaul. [Rusty Shell](https://mods.vintagestory.at/rustyshell). Being standalone is a selling point; keep CO compat optional.
- Confusing mechanics and no docs: Rusty Shell commenters want a how-to guide; Firearms commenters complain about unexplained reloading/powder flask and unclear config docs. [Firearms](https://mods.vintagestory.at/firearms). Handbook pages and tooltips are high value.
- Bugs/crashes dominate complaints (crashes firing cannons/throwing grenades, FPS drops and server death in multiplayer, sounds not playing, server config not registering, reload animation loops). Stability, server perf and config sync are features. [Rusty Shell](https://mods.vintagestory.at/rustyshell), [Firearms](https://mods.vintagestory.at/firearms).
- Version churn: Firearms had no 1.22 build; players wait for forks. Being 1.22-native is a differentiator.
- Praise: sounds and animations (Mannlicher in Century Arms), thematic pixel art, step-by-step loading, particles/screenshake, wind, landmines, gas weapons, "clutch" sidearm for early game. Requests: slings/sheaths/quiver compatibility, early muskets, wagons/mounted guns, display placement of guns, XSkills reload perk, disable aim FOV change. [Century Arms](https://mods.vintagestory.at/show/mod/46369), [Rusty Shell](https://mods.vintagestory.at/rustyshell), [Firearms](https://mods.vintagestory.at/firearms).
- Minecraft analogues: TaCZ sells unique per-gun reload and inspect animations, attachments incl. choke/slug/laser, ammo sorting, and animation scripting; gun packs without code. [TaCZ changelog](https://modrinth.com/mod/timeless-and-classics-zero/changelog). Vic's Point Blank sells ~40 animated guns, attachments, skins, and no-code custom guns. [Point Blank](https://modrinth.com/mod/vics-point-blank). Skins, packs, and polish are the long-tail draw.

---

## QUICK WINS (<= 1 day each)

### 1. Hit marker + headshot ding + kill sound (client options)
- **What:** Crosshair hitmarker flash and distinct headshot/kill sounds, each toggleable and volume-adjustable.
- **Why:** Standard in every gun mod; makes the already-built damage-number/headshot system feel good. [inferred, TaCZ/PB genre norm]
- **Lore/balance:** Pure feedback, no balance impact.
- **Effort:** 0.5 day. **Risk:** Server must tell client hit result (small packet). **Config:** client `hitMarker`, `hitSound`, `killSound`, `hitSoundVolume`.

### 2. Handbook guide pages
- **What:** Handbook entries for every gun, ammo, attachment, bench, jam/clean mechanics, noise, with stats tables.
- **Why:** Repeated complaints about unexplained mechanics and missing guides. [cited: Rusty Shell, Firearms]
- **Fit:** Native VS idiom. **Effort:** 1 day (lang + `handbook` attributes, a few guide pages). **Risk:** Text upkeep. **Config:** none.

### 3. Weapon inspect (key press) animation
- **What:** Press a key to play a short procedural inspect (turn gun, check chamber, show ammo count and durability %).
- **Why:** TaCZ headline feature; great for screenshots. [cited: TaCZ changelog]
- **Effort:** 1 day on top of the procedural view model. **Risk:** Animation-state conflicts with reload/ADS. **Config:** `inspectKey` (hotkey), none server-side.

### 4. Muzzle flash dynamic light
- **What:** 1-2 frame point light at the muzzle (server-visible via light-emitting particle or client dynamic light); stronger for unsuppressed, none for suppressed. Dark caves and night fights look great.
- **Why:** Showcase moment; ties into noise/stealth. [inferred]
- **Effort:** 0.5 day. **Risk:** VS dynamic light limits (may need a short-lived light entity/particle emitter with glow). **Config:** client `muzzleFlashLight`.

### 5. Server-side damage/noise/jam multipliers
- **What:** Global `damageMult`, `pveDamageMult`, `pvpDamageMult`, `jamChanceMult`, `noiseRadiusMult`, `durabilityLossMult`, per-gun override table.
- **Why:** Admins ask for exactly this to match drifter-boosting and difficulty mods. [cited: More smoke and powder comment]
- **Effort:** 0.5 day (config already exists). **Risk:** Config sync must be correct (commenters report server config not registering in Firearms). **Config:** the toggles themselves.

### 6. Accessibility pack
- **What:** Toggles: reduce recoil camera kick, reduce screen shake/muzzle flash, hold-vs-toggle ADS, hold-vs-toggle sprint-cancel, high-contrast crosshair, scope-overlay opacity, FOV-zoom-off option for ADS.
- **Why:** Firearms commenters asked to disable aim FOV change. [cited: Firearms]
- **Effort:** 1 day. **Risk:** Low. **Config:** client settings (see #8).

### 7. Disable-FOV / vignette / sway client options + ADS toggle mode
- Merge with #6 in implementation; listed separately because it is the single most-asked toggle. **Effort:** 0.25 day.

### 8. ConfigLib client/server settings integration
- **What:** Expose config via ConfigLib (YAML `configlib-patches` style) so settings appear in the in-game UI; server settings behind admin. Fall back to JSON if ConfigLib absent.
- **Why:** Players hate hand-editing JSON; commenters call config docs unclear. [cited: Firearms]
- **Effort:** 1 day (soft dependency, attribute-driven). **Risk:** ConfigLib schema changes; keep optional. **Config:** n/a.

### 9. Hot-swap ammo count display fix + magazine/ammo sort tooltips
- **What:** Tooltip lines (loaded/total, mode, noise radius, falloff) and ammo grouped in creative/handbook tabs.
- **Why:** TaCZ added ammo sorting; confusing UX is a top complaint. [cited]
- **Effort:** 0.5 day. **Risk:** Low.

### 10. Suppressor durability + subsonic ammo note
- **What:** Suppressor loses wear per shot, degrades noise reduction as it wears (x0.3 to x0.7), can be repaired at bench.
- **Why:** Fixes a "free forever" attachment and creates upkeep, in line with "strong but costly" design. [inferred]
- **Effort:** 0.5-1 day. **Risk:** Rebalance noise values. **Config:** `suppressorWear`, `suppressorWearPerShot`.

### 11. Gun display blocks (wall mount / rack)
- **What:** Wall-mounted single gun hook and 3-5 slot rack; items render their model. Also allow guns in vanilla display containers (fix "can't be placed in displays" complaint).
- **Why:** Players explicitly complained about guns not placing in displays. [cited: Firearms]
- **Effort:** 1 day (use vanilla `ToolRack`-like behaviour). **Risk:** Composite attachment rendering on a block. **Config:** none.

---

## MEDIUM (2-7 days)

### 12. Ammo types: AP, hollow point, buckshot/slug, tracer, incendiary
- **What:** Ammo variants per caliber with modifiers. AP: more penetration and armour pierce, less flesh damage; HP: more flesh damage, worse vs armour; 12ga buckshot vs slug (slug = single projectile, long range); incendiary: sets fire to target/flammable block (config-gated); tracer.
- **Why:** Century Arms already ships AP/lead variants and a swage die; TaCZ added slug attachment. [cited]
- **Fit:** Metal/powder crafting already exists; incendiary needs sulfur/oil or other VS resource.
- **Effort:** 4-5 days (ammo selection UI, bench or hotkey to cycle). **Risk:** Mixed-ammo magazine bookkeeping; balance. **Config:** `ammoTypesEnabled`, `incendiaryBlockFire`, per-type multipliers.

### 13. Armour penetration vs VS armour tiers
- **What:** Each bullet has `armorPierce`; vanilla armour (and CO/Armory armour if present) reduces damage per tier; 9mm struggles against steel plate, .50/7.62 NATO do not. Hook into `ReceiveDamage` / armour stat via the damage source.
- **Why:** Gives purpose to caliber progression; avoids guns trivialising armoured PvP. [inferred; admin balance concern cited]
- **Effort:** 3-4 days. **Risk:** VS vanilla armour is flat protection per slot; CO replaces the system, so an adapter per mod is needed. **Config:** `armorPierceEnabled`, `armorTierTable`.

### 14. Weapon cleaning/maintenance minigame
- **What:** Fouling stat rises with shots (faster with cheap ammo, mud/water); high fouling increases jam chance; clean with gun-kit (oil/linen) in a short hold-to-clean action or at the bench. Replaces pure durability-driven jams.
- **Why:** Adds survival-sim texture; Firearms balance relies on upkeep. [cited: Firearms balance via maintenance]
- **Effort:** 2-3 days. **Risk:** Annoyance; keep short and optional. **Config:** `foulingEnabled`, `foulingPerShot`, `cleanTime`.

### 15. Magazine items
- **What:** Real magazine items (loaded count stored on item), swap mags mid-combat, bench to fill. Tactical vs empty reload times. Ties into extended mags.
- **Why:** TaCZ/PB style; makes reload loop deeper and encourages loadout prep. [inferred]
- **Effort:** 5-7 days (inventory, reload refactor, HUD). **Risk:** Large refactor of the current "pull from inventory" reload; backwards-compat for saves. **Config:** `useMagazineItems` (off = current behaviour).

### 16. Scope zeroing and variable zoom
- **What:** Scroll to adjust zoom on ACOG/8x/sniper scopes; range zeroing click that offsets holdover. With bullet drop (#17) it becomes meaningful.
- **Why:** Sniper-fan staple. [inferred]
- **Effort:** 2-3 days. **Risk:** Client-server desync of zoom affecting hit calc (hitscan is server-side; send zoom state). **Config:** `variableZoom`.

### 17. Bullet drop and travel time for sniper tier (optional "ballistic mode")
- **What:** Sniper rounds become fast projectiles with gravity and wind-free drop; others stay hitscan. Per-gun flag.
- **Why:** Long-range satisfaction; showcases the Barrett. [inferred]
- **Effort:** 3-4 days. **Risk:** Server perf with many projectiles; lag-compensation; keep hitscan fallback. **Config:** `ballisticSnipers`, `projectileSpeed`.

### 18. Rusted guns in ruins and restoration
- **What:** Loot in vanilla ruin/trader structures: "Rusted M1911", "corroded receiver" etc. Restore at the gunsmith bench with steel + oil + time to a working gun with reduced durability. Traders sell parts or ammo at high price.
- **Why:** Perfect VS lore fit (Rust, collapsed old world, ruins to explore); gives a finder's progression path besides crafting. [inferred; lore concern cited in Extra Firearms thread]
- **Effort:** 4-5 days (worldgen loot via `blockLayer`/structure patches or `chest` loot tables, restore recipe, trader list). **Risk:** Worldgen patching differs per version; keep as loot-table JSON patches. **Config:** `ruinLootEnabled`, `ruinLootRate`, `traderSellsGuns`.

### 19. Black-powder early tier (hunting rifle / flintlock) bridging to modern
- **What:** A flintlock/bolt-action hunting rifle at copper/bronze tier using powder + lead; progression from muskets to modern; optionally compat with Maltiez Firearms instead of duplicating it.
- **Why:** Early-game access; "early muskets or rifles" requested; "clutch" early sidearm. [cited: Rusty Shell, Firearms]
- **Effort:** 4-6 days (2-3 guns, models, ammo). **Risk:** Overlaps Maltiez; maybe provide bridge recipes rather than own guns. **Config:** `earlyTierEnabled`.

### 20. Camo/skins at the gunsmith bench
- **What:** Paint/finish slot (desert, woodland, rust-weathered, "Rust-stained" temporal tint) applied via texture variants on composite render; dyes from vanilla pigments.
- **Why:** Skins listed as a draw in Point Blank; cosmetic hook for multiplayer showing off. [cited: Point Blank]
- **Effort:** 3-4 days (texture generation script + bench slot). **Risk:** Texture atlas growth. **Config:** `skinsEnabled`.

### 21. Sound propagation / occlusion
- **What:** Noise radius reduced through walls/enclosed spaces (raycast or simple room check); distant-shot muffled sound for other players; mobs in a cave still hear you but less.
- **Why:** Improves stealth gameplay and realism of the noise system. [inferred]
- **Effort:** 3 days. **Risk:** Raycast cost per shot; throttle. **Config:** `noiseOcclusion`.

### 22. Compat patches: Combat Overhaul, XSkills, Armory, CartridgeLib
- **What:** Soft-integration: CO damage-type/armour hook; XSkills perk (reload speed, jam reduction, headshot) via public perk API; shared ammo with CartridgeLib users; patch vanilla armour classes.
- **Why:** Users run CO/XSkills; they also ask for no hard dependency and for an XSkills reload perk. [cited: Firearms comments, Rusty Shell]
- **Effort:** 4-6 days (each ~2 days). **Risk:** API churn (CO fork vs original, Overhaul lib change); keep as optional `dependencies` with `ModSystem` guards. **Config:** `coCompat`, `xskillsCompat`.

---

## BIG FEATURES (1+ week)

### 23. Temporal-storm tie-ins: "unstable" ammo and storm-forged weapon
- **What:** Ammo/charms made with temporal gears: "temporal rounds" (damage bonus vs drifters/locusts, ignores their resistance, but drains player stability when fired; or glitches during storms), a storm-forged rifle that gains accuracy during a storm and jams in stable zones; drifter-themed drops (rusty gears feed a "temporal rifle").
- **Why:** Ties modern firepower to VS's strongest identity (temporal storms/stability, eerie tone) and softens the lore objection. [inferred; lore friction cited]
- **Effort:** 7-10 days. **Risk:** Stability API use, balance with player stability. **Config:** `temporalAmmoEnabled`, `stabilityDrain`.

### 24. Turrets and traps
- **What:** Deployable auto-turret (powered by ammo box, targets hostile mobs only, limited arc), tripwire grenade, claymore-style mine, with landmine signs (Rusty Shell has landmines, praised).
- **Why:** Base defence during storms is a core VS loop; landmines and fortifications were praised/requested. [cited: Rusty Shell]
- **Effort:** 8-12 days (entity, AI targeting, ammo feed, config). **Risk:** Server perf, griefing/PvP (respect claims and PvP rules). **Config:** `turretsEnabled`, `turretDamageMult`, `turretTargetsPlayers=false`, `trapBlockDamage`.

### 25. Ballistic shield / riot shield
- **What:** Heavy shield block-slot item that absorbs bullets from the front, slows movement; breakable.
- **Why:** Co-op role-play (tank + shooter); VS has shield demand in CO/Armory. [inferred]
- **Effort:** 5-8 days (item slot, hit direction check, CO compat). **Risk:** Shield slot/offhand variance between vanilla and CO. **Config:** `ballisticShieldEnabled`.

### 26. Multiplayer showpieces: events and progression
- **What:** (a) Weapon mastery stats (kills, headshots, longest shot, shown in inspect) unlocking cosmetic skins/charms; (b) "Supply drop"/crashed-cache loot event on storm start with guarded high-tier loot; (c) server-wide leaderboard command; (d) optional killcam/long-shot chat message.
- **Why:** Long-term engagement and multiplayer bragging rights; PB/TaCZ lean on cosmetics and packs. [inferred]
- **Effort:** 8-12 days total, can be sliced. **Risk:** Scope creep, PvP imbalance, server data persistence. **Config:** per sub-feature toggles.

### 27. Content-pack / data-driven guns
- **What:** Document the JSON schema and ship a sample pack; allow other mods to add guns/attachments without code (item class already data-driven via `attributes.firearm`).
- **Why:** TaCZ and Point Blank are sustained by community packs; Century Arms commenters constantly ask for more guns. [cited]
- **Effort:** 5-7 days (schema validation, docs, example). **Risk:** Support load. **Config:** none.

### 28. Controller / gamepad support
- **What:** Map ADS/fire/reload/fire-mode/inspect to gamepad; aim assist optional. VS itself has little native gamepad support so most work is bespoke.
- **Why:** Accessibility/audience reach. [inferred; low confirmed demand]
- **Effort:** 7+ days. **Risk:** VS lacks a gamepad input layer; likely poor ROI. **Config:** `gamepad`. Recommend deferring.

---

## Top 10 by (excitement x feasibility)

1. Hit markers + headshot/kill sounds with client options (#1) - cheap, instantly satisfying.
2. Server damage/noise/jam multipliers and ConfigLib UI (#5 + #8) - addresses the most-cited admin complaint.
3. Handbook guide pages + tooltips (#2/#9) - fixes the most-cited usability complaint.
4. Rusted guns in ruins + bench restoration (#18) - best lore fit and a real progression hook.
5. Ammo types: AP/HP/buckshot/slug/incendiary (#12) - depth with existing crafting pipeline.
6. Armour penetration vs VS armour tiers (#13) - gives caliber meaning, answers the balance worry.
7. Weapon inspect animation + muzzle-flash light (#3 + #4) - showcase moments for screenshots/videos.
8. Camo/skins at the bench (#20) - cosmetic multiplayer flex.
9. Temporal-storm ammo/weapons (#23) - strongest VS identity tie-in, answers the lore objection.
10. Gun racks/wall display + display-container support (#11) - explicit player request.

Honorable mentions: cleaning/fouling (#14), scope zeroing + bullet drop (#16/#17), turrets/traps (#24), Combat Overhaul/XSkills compat (#22).
