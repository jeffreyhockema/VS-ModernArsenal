# v0.6 bayonet stream

Branch `v06-bayonet`. Two bayonet attachments (AK-47 and M4A1 only), a new `bayonet` attachment slot, a server-side bayonet thrust on key V, models, sounds, handbook page 24.

Previews (offline renders of the real shapes mounted on the gun): `docs/reports/v06-bayonet-ak47.png`, `docs/reports/v06-bayonet-m4a1.png`.

## Which guns really took a bayonet (research)

| Gun | Bayonet as issued? | Decision |
|---|---|---|
| AK-47 | Yes: the **6Kh2** bayonet-knife was adopted with the rifle (1953; some sources say 1955). The AKM's **6Kh3** (1959) has a single-edged blade and different attachment, "AKM-specific, cannot be used with the older AK-47". | **6Kh2** for our AK-47, named correctly in the item. |
| M4A1 | Yes: the **M9 bayonet** (Phrobis III, adopted 1986 for the M16A2) fits the M4 family through the lug on the front sight base. | M9 bayonet; the item text says it is the bayonet, not the M9 pistol. |
| M1911, M9 (pistol), Desert Eagle, MP5, UMP45 | No standard bayonet. | none |
| SCAR-H | No: the SCAR has no bayonet lug in the standard configuration (a lug for the M9 bayonet existed on a trial variant for the Individual Carbine competition). | none |
| Remington 870 | The USMC **Mk 1** (1966) had a bayonet adapter on the magazine extension taking an M7 bayonet; the generic 870 and the later MCS do not (aftermarket adapters exist). Our 870 is the generic gun. | **not added**; if a later version wants an "870 Mk 1" variant it would be a separate gun. |
| SPAS-12, M40A3, Barrett M82, M249, RPG-7 | No standard bayonet in my search (not individually confirmed by source for SPAS-12 / M249; I found nothing that says otherwise). | none |

Sources: Wikipedia "6KH2 bayonet" and "6KH3 bayonet"; thefirearmblog "History and Evolution of Soviet/Russian AK Bayonets"; ar15.com "definitive guide to AK bayonets"; Wikipedia "FN SCAR" (variant with a bayonet lug); rem870.com "USMC Mark 1 bayonet adapter" and alloutdoor "USMC Model 870 Mark 1". Honest caveat: the SPAS-12 / M249 / MP5 rows rest on absence of evidence, not a source that says "no".

## What was built

- **Slot and items.** New attachment slot `bayonet` (`ArsenalAttr.Slots` fifth entry). Items `attachment-bayonet-6kh2` (fits only `ak47`, durability 450, reach 2.9) and `attachment-bayonet-m9` (only `m4a1`, durability 500, reach 2.8). New attachment attributes: `compatibleGuns`, `blocksSlots`, `bayonet {damage, reach, cooldown, damageTier, wearPerHit}`. The AK-47 and M4A1 item JSON gained `"bayonet"` in `attachmentSlots` (generator hook, see below).
- **Compatibility.** A bayonet and a muzzle device exclude each other (the real bayonet's muzzle ring sits over the flash hider / muzzle; a suppressor does not fit under it), symmetric: you cannot fit the suppressor while the bayonet is on, nor the bayonet while a suppressor is on (new message `attach-err-conflict`). Optic, magazine and underbarrel attachments (foregrip, laser) are unaffected. The real M4 + M203 + M9 bayonet combination exists; see "Coexisting with the M203 stream" below.
- **Recipes (grid).** 6Kh2: two steel ingots + a plank (wooden handle). M9 bayonet: two steel ingots + a gun grip part (polymer).
- **Bench.** A fifth slot in the attachment row (bench slot id 9, so no existing bench slot id moved). Slot icon `textures/gui/slot-bayonet.png` (texgen), label "Bayo". The stats panel was narrowed by 7 px.
- **Thrust (key V, fallback Z).** `FirearmClient.Bayonet.cs` / `FirearmServer.Bayonet.cs` / `Shared/BayonetRules.cs`. Client: key pass-through when no gun or no bayonet; ignored while reloading / clearing a jam / on cooldown; drops the ADS toggle and blocks re-entering ADS for 0.5 s; plays the first-person lunge (`ViewModelAnimator.StartThrust`: the whole gun moves 0.42 blocks forward and dips slightly, fast out, slow back; the arms follow the gun anchors), a swish, and sends `GunActionPacket{Action=8}`. Server: validates held gun with a bayonet, `EnableBayonet`, not busy / mounted / spectator, cooldown (0.9 s x `BayonetCooldownMult`, 150 ms jitter tolerance), then traces from the player's OWN eye and look direction (the packet carries no aim, nothing to forge): blocks first (a wall stops the thrust), then entities with the precise hit test (`ShotTracer.TraceEntity`), reach 2.8-2.9 + 0.35 slack. Damage through `ReceiveDamage` (PiercingAttack, `CauseEntity` = the player, damage tier 4, knockback 0.35), so PvP rules and creature behaviors apply exactly as for bullets. Hit confirm packet to the shooter (hitmarker / kill sound). A landed thrust costs 1 durability (none in creative); at 0 the bayonet breaks, leaves the gun and a chat notice appears.
- **Damage numbers, justified.** Vanilla 1.22.7 `spear.json`: steel spear attackpower 4.4, iron 4.2, tin bronze 3.75, attackRange 3.5, no cooldown (the hit animation paces it). A rifle-mounted bayonet is a shorter blade on a lunge: damage 4.0 (about 90 % of a steel spear), reach 2.8 / 2.9 (80 %), cooldown 0.9 s. The player's `meleeWeaponsDamage` stat applies like it does to vanilla melee; players take `PlayerDamageMult`.
- **Gore.** A synthetic `GoreShotContext` with the new caliber profile `bayonet` in `config/gore/calibers.json` (class Pistol, small wound size, `exitThickness` 0 so no exit, `minSeverDamage` 99 so it never severs). Same hand-off as bullets (`ShotGoreContext.Begin/Pellet/Result`, `GoreServerHooks.Shot`), so wounds and blood follow the normal rules and the GoreEnabled / level switches.
- **Models.** `tools/modelgen-bayonet.js` (12 and 21 cuboid elements, real sizes at 32 u/m: 6Kh2 blade 20 cm, M9 blade 18 cm with sawback teeth, polymer grip grooves, muzzle ring). Origin at the muzzle tip (`muzzleAttach` mount point of each gun), so no per-gun mount data was needed and the gun mount files are untouched. Drawn by `AttachmentRenderer` (inventory, third person, ground, gun racks through `BuildMeshData`) and `ViewModelMeshes` (first person). Camo: like every other attachment, the bayonet is NOT camo-coloured (the finish applies to the gun's own furniture only).
- **Sounds.** Synthesized, CC0, `tools/ballistics/gen-bayonet-sounds.js`: `bayonet-swish1..2`, `bayonet-stab1..2`, `bayonet-break1` (ffmpeg `+bitexact`). Hit and break sounds go through `GunSoundPacket` (WeaponVolume applies); the thrusting client plays its own swish at once, the server sends the swish to the others only on a miss.
- **Handling cost.** `adsTimeMult 1.08`, `adsSpreadMult 1.05` on both bayonets (shown in the attachment tooltip and the bench stats): front-heavy rifle, slightly slower and less steady aimed.
- **Third person.** No new keyframed animation (too costly: the pose set is IK-solved). A thrust sets the same "just fired" state the shots use, so for 450 ms every player sees the gun in the raised aim pose, i.e. the muzzle comes forward from the low hold pose and drops back (server-side `LastShotMs`, client `poseShotMs`). Simple, honest: it reads as a short jab, not a full lunge. A real stab animation is a candidate follow-up.
- **Handbook page 24** "Modern Arsenal 24: Bayonets" (`config/handbook/24-modernarsenal-bayonet.json`), plus the gun pages of the AK-47 and M4A1 list the Bayonet slot, and the bench page lists both bayonets (`gen-guide.js`).
- **Test menu.** The Attachments and gear tab and `/arsenal kit attachments` enumerate every `attachment-*` item, so both bayonets appear automatically. No dedicated button.

## Coexisting with the M203 stream
The bayonet is its own slot (`bayonet`), not `underbarrel`, so an M203 launcher on the M4A1 (underbarrel-class) and the M9 bayonet can be fitted together, as on the real M4 + M203 + M9 combination (the M203 replaces the handguard, the bayonet still rides on the lug and ring). The only exclusion is the muzzle device. If the M203 stream adds a new slot or widens the bench, the integration pass must reconcile the bench slot ids (mine: 9 = bayonet, `SlotCount = 10`) and the 5-column slot row in `GuiDialogGunsmith.cs`.

## Files touched
New: `Shared/BayonetRules.cs`, `Firearms/Server/FirearmServer.Bayonet.cs`, `Firearms/Client/FirearmClient.Bayonet.cs`, `tests/ModernArsenal.Tests/BayonetRulesTests.cs`, `tools/modelgen-bayonet.js`, `tools/datagen/gen-v06-bayonet.js`, `tools/ballistics/gen-bayonet-sounds.js`, `docs/lang-keys-v06-bayonet.json` (generated), shapes, sounds, `slot-bayonet.png`, handbook page 24.

Shared files with a small `// v06-bayonet` hook:
- `Shared/ArsenalAttr.cs` (slot, constants), `AttachmentProps.cs` (`CompatibleGuns`, `BlocksSlots`, `BayonetProps`), `AttachmentUtil.cs` (gun check, conflict check, `CanAttach` got an optional `world` parameter, `CacheKey` appends the bayonet segment only when fitted so old keys are unchanged).
- `Gunsmith/`: `InventoryGunsmith.cs` (slot id 9, `SlotIdOf` / `SlotNameOf` helpers), `GuiDialogGunsmith.cs` (5 slots, stats box moved 7 px), `GunsmithModule.cs` (icon), `AttachmentRenderer.cs` (fifth attachment, mount = muzzleAttach), `MAItemAttachment.cs` (tooltip).
- `Firearms/`: `Net/FirearmPackets.cs` (`GunAction.Bayonet = 8`), `Server/FirearmServer.cs` (one `case`), `Server/ShooterState.cs` (`BayonetNextMs`), `Client/FirearmClient.cs` (register key, `BayonetBlocksAds`), `Client/ViewModel/ViewModelAnimator.cs` (`StartThrust`, lunge offset), `Client/ViewModel/ViewModelMeshes.cs` (fifth attachment).
- `Config/ArsenalConfig.cs` (block `// --- v06-bayonet ---`).
- Data/tools: `config/gore/calibers.json` (+ `bayonet` profile), `tools/datagen/gen.js` (3 hook lines + durability pass-through), `gen-guide.js` (slot name, per-gun filter, gun-specific compat text), `tools/merge/merge-transforms.js`, `validate-json.js`, `validate-refs.js`, `tools/shapepreview/derive-transforms.js` (MISC rows), `tools/texgen/gen.js` (slot icon), `tools/release.ps1` (3 steps), `docs/DESIGN.md` section 11, `docs/API_NOTES.md`. Regenerated: gun JSON of the AK-47 and M4A1, the rusted guns, `docs/transforms-misc.json`, `docs/lang-keys-guide.json`, `lang/en.json`, mount points untouched in content.

## Config
`EnableBayonet` (true), `BayonetDamageMult` (1), `BayonetCooldownMult` (1, clamped 0.25..4 at use), `BayonetWearMult` (1; 0 = no wear). Clamping happens in `BayonetRules`, so `ArsenalConfig.Sanitize` is untouched. `ConfigVersion` not bumped.

## Lang keys (all in `docs/lang-keys-v06-bayonet.json`, English)
`handbook-bayonet-title/-text`, `hotkey-bayonet`, `attach-slot-bayonet`, `bench-slot-short-bayonet`, `attach-err-conflict`, `attach-tt-guns`, `attach-tt-bayonet`, `bayonet-broke`, `item-attachment-bayonet-6kh2` / `-m9`, `itemdesc-...`. `lang-coverage` reports these 13 as missing in the 8 translations (expected) and a "tag/link mismatch" for `handbook-bench-text`, `handbook-extra-slots-ak47`, `handbook-extra-slots-m4a1` (English text of existing keys gained the bayonet links; the translators must re-sync those three).

## Tests
`BayonetRulesTests` (12 tests): per-gun fit, missing slot, bayonet vs suppressor conflict both ways, cache key, props parsing, cooldown clamp / tolerance, reach slack, damage multipliers, wear, lunge curve. `dotnet test`: 292 passed. Generators re-run clean, validators: validate-json OK, validate-refs 0 errors, validate-completeness 0 errors, check-guide-links 0 broken, loudness check OK, `build.ps1` and `boot-test.ps1 -FailOnError` clean (errors=0).

## Known gaps and risks (not verified in a running client)
- Nothing was run in a real client: the first-person lunge amount (0.42 blocks, 4 degrees pitch), the bench's fifth slot layout, the blade position relative to each gun's handguard and the third-person pose need an in-game look. Models were only checked in the offline renderer.
- The thrust does not hit blocks (no block damage, no impact effect); a thrust into a wall is a silent miss with the swish.
- Third person is only the existing raised-aim pose for 450 ms (no stab keyframes).
- Server hit uses the server's idea of the player's pitch/yaw (a few ticks behind); reach slack 0.35 covers it. Not tested under latency.
- The bayonet has no sheath/knife use (not asked for), no melee while ADS is held beyond the cancel.
- Loudness: the new sounds are not in the loudness ladder (`loudness.js --check` passes; they were not run through `--apply`).
- SPAS-12 / M249 / MP5 "no bayonet" is from absence of evidence (see research table).
- The merge with the M203 stream will conflict (bench slot ids, 5-column grid, `ArsenalAttr.Slots`); resolve by keeping both slots.

## Proposed README text
> **Bayonets.** The AK-47 and the M4A1 (the two guns of ours that really took one) accept a bayonet in its own Gunsmith Bench slot: the 6Kh2 for the AK-47, the M9 bayonet (not the pistol) for the M4A1. Craft one from two steel ingots and a handle. With a bayonet fitted, press V to thrust: about 2.8 blocks of reach, roughly steel-spear damage, a 0.9 s cooldown, server-side with the precise hit test; it wears the bayonet and cannot be used while reloading. A bayonet needs the muzzle, so it cannot be combined with a suppressor, and it makes the rifle a little slower to aim. Server options: `EnableBayonet`, `BayonetDamageMult`, `BayonetCooldownMult`, `BayonetWearMult`.

## Proposed CHANGELOG entry
> Added: bayonets (6Kh2 for the AK-47, M9 bayonet for the M4A1) in a new Bayonet attachment slot; bayonet thrust on V (server-side melee hit, wears the bayonet); handbook page 24; four server options. Attachment tooltips list the guns an attachment fits.

## Proposed FAQ entry
> **Can I stab with my gun?** Only the AK-47 and the M4A1 take a bayonet. Craft one, fit it at a Gunsmith Bench, then press V (rebind it under Settings > Controls). Remove the suppressor first: the bayonet and the muzzle device share the muzzle.

## In-game checklist (and AutoShot ideas)
1. Bench: AK-47 shows five slots incl. Bayo; the M4A1 too; any other gun greys the Bayo slot. 6Kh2 into the M4A1 slot is refused (incompatible), M9 bayonet into the AK-47 likewise.
2. Fit the suppressor, then the bayonet: refused with the conflict message; and the other way round.
3. Bayonet drawn correctly on the gun in first person (hip and ADS), third person, inventory icon, on the ground, and on a gun rack; in the hand with camo applied (bayonet unchanged).
4. V with the bayonet: lunge animation, swish, ADS drops; V with another gun or an unfitted gun: nothing happens and another mod can use V.
5. Thrust at a drifter: damage about 4 x melee stat (use the target dummy for numbers), small wound and blood but no dismemberment, hit marker; a second V inside 0.9 s does nothing.
6. Cannot thrust while reloading or clearing a jam. Thrust at 3.5 blocks: miss; at 2.5: hit; through a wall: miss.
7. PvP off: no damage to a player; PvP on: damage shown with PlayerDamageMult.
8. Wear: durability bar of the bayonet in the bench slot decreases per landed thrust; at 0 it breaks with sound and message; creative mode: no wear.
9. `/arsenal config EnableBayonet false` then V does nothing; `BayonetDamageMult 2` doubles the damage.
10. Handbook page 24 opens from the Handbook list, links work; the AK-47 / M4A1 pages list the Bayonet slot.
AutoShot shot list: first person hip (bayonet visible forward), first person mid-thrust (set `VmDebug` to a fixed thrust time), third person from the side during a thrust, bench dialog with the AK-47, gun rack with an AK-47 + 6Kh2.
