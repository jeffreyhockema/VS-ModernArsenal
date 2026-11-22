# v06-holster: slings, holsters and the draw / stow key

Branch `v06-holster`. The most asked-for gap of `docs/reports/community-research.md` (item 6, "Slings and back carry"; also the "ammo pouch" requests): a long gun carried on the back, a pistol on the hip, one key to swap between them, both visible on the player.

## What was built

| Part | Where |
|---|---|
| **Leather Rifle Sling** `modernarsenal:gunsling` and **Leather Holster** `modernarsenal:gunholster`: bag-slot gear (one of the 4 backpack slots, like vanilla bags) | `tools/datagen/gen-v06-holster.js` -> `itemtypes/gear/*.json`, `shapes/item/gear/*.json`, `recipes/grid/gunsling.json`, `gunholster.json` |
| Per-slot rules: slot 0 = exactly one gun (sling: everything with `attributes.firearm` that is not a pistol, so future launchers too; holster: pistols), the rest is an ammo pouch (sling 4 slots: ammo + grenades; holster 2: ammo) | `src/Holster/GunBag.cs` (`MABehaviorGunBag` = behavior `MAGunBag`, `ItemSlotGunBag`, `GunBagRules`) |
| Holster key (smart swap), server-authoritative | `src/Holster/HolsterRules.cs` (pure rules), `HolsterServer.cs`, `HolsterClient.cs`, `HolsterHooks.cs` (packets + the draw hooks) |
| Draw time (pistol 0.4 s, long gun 0.8 s): no shot before, first-person raise from below of that length, reload cancelled | hooks in `FirearmServer.HandleFire`, `FirearmClient.TrackHeld/Equip`, `ViewModelAnimator.SetRaiseSeconds` |
| Slung long gun diagonally across the back, pistol in the worn holster on the right hip, for other players and yourself in third person (real composite mesh: attachments + finish) | `src/Holster/SlungGunRenderer.cs`, `HolsterPlacement.cs`, `config/holster.json`, `patches/holster-attachpoint.json` |
| Offline preview with the same numbers | `tools/shapepreview/render-holster.js` (`node tools/shapepreview/render-holster.js m4a1 m1911`, `... sheet`) |
| Test menu: sling and holster in "Attachments & gear" | `Debug/Client/GuiDialogTestMenu.cs`, `Debug/TestCatalog.cs` (2 small hooks) |
| Handbook page 20 "Slings and holsters" | `config/handbook/20-modernarsenal-holster.json` (generated) |
| Dev staging for AutoShot (`/maholster equip|sling <gun> [att] [camo]|holster <gun>|press|clear`, registered only with `MA_AUTOSHOT`) | `src/Holster/HolsterDevCommand.cs` |
| Tests | `tests/ModernArsenal.Tests/HolsterRulesTests.cs` (18 tests) |

### The key, rule by rule (`HolsterRules.Plan`)

- No sling and no holster worn: the key is not ours, it passes through (the handler returns false).
- Long gun in hand and a sling: the gun goes onto the sling; if the holster has a pistol it comes into the hand. Sling already full: the two long guns swap.
- Pistol in hand and a holster: it goes into the holster; the slung long gun comes out. Holster full: the pistols swap.
- Anything else in hand (also nothing, or a gun whose gear you do not wear): that item moves to a free bag slot, else to another free hotbar slot (0..9, never the off-hand or skill slot), and the slung long gun comes into the active slot, else the holstered pistol. The next press swaps long gun <-> pistol as above.
- Fails softly (quiet low leather rustle + a short message, nothing moves): nothing to draw, no room for the held item, or a non-gun item is in use (eating, cooking a grenade, a tool / bench action: never yanked out mid-use). Disabled by the server: message.
- The stacks move as objects, so loaded rounds (with their case wear), jams, zero, fire mode, selected ammo type, attachments and finish stay with the gun. A reload or unjam in progress is cancelled by the existing firearm tick (it compares the slot's stack identity) and the client resets its reload state when the gun leaves the hand.
- Server validation: playing, alive, not a spectator, the active hotbar slot the client saw (else a silent fail), 250 ms between accepted presses; the handler never throws (SafeRun). Every server action re-checks the slot rules (`Accepts`) before moving anything.

### Design decisions

- **Bag behavior, not a new inventory.** Vanilla bags already persist their contents in the bag stack, sync them, save them with the player and drop the bag with its contents on death. The only missing piece is per-slot rules, and `GetOrCreateSlots` is not virtual. `MABehaviorGunBag` subclasses `CollectibleBehaviorHeldBag` and re-declares `IHeldBag`, so the interface call that `BagInventory` makes lands in our `GetOrCreateSlots`, which returns `ItemSlotGunBag` slots (role check in `CanHold` / `CanTakeFrom`, `MaxSlotStackSize` 1 for the gun slot). Same code on both sides: the client predicts, the server enforces. Nothing else in vanilla calls the non-virtual method for the player's bags. Classification is by attributes (`firearm.category`, `ammo`, `grenade`), not by class, so the launchers stream's items work if they carry `attributes.firearm`.
- **Ammo pouch = bag contents.** `AmmoUtil.WalkOwn` walks the whole "backpack" inventory and `InventoryBase` enumerates bag contents too, so reloading, the HUD reserve count and the ammo-type list already see the pouches. No change needed (verified in the decompiled `InventoryBase.GetEnumerator`).
- **Hotkey Z (not G, not X).** Both requested keys are vanilla 1.22.7 defaults: G = "Sit down" (read as a raw key code in `SystemPlayerControl.OnKeyDown`, so it would toggle floor sitting whatever our handler returns) and X = "Flip left/right hand contents" (a registered handler). Plain Z is unbound in vanilla and by the other streams (bayonet uses V, its fallback Z is unused). The key is registered in `KeyConflicts` so a clash with another mod is reported. **Integration: confirm Z with the user.**
- **Draw times.** Real competent belt-holster draws put the pistol in hand in about 0.6-1.0 s (USPSA/IDPA draw-to-first-shot par times of 1.0-1.5 s include the aim); a rifle slung on the back takes noticeably longer to bring around. The game counts the time until the gun is ready: 0.4 s pistol, 0.8 s long gun (the user's numbers; fun over pedantry, about half of real), scaled by `HolsterDrawTimeMult`. Only the gun that comes into the hand counts; stowing is free (the hand is then empty or holds the drawn gun). The normal 180 ms equip delay stays the floor. The server's lockout has 100 ms tolerance because the client starts its own lockout only when the slot update arrives.
- **Costs.** Sling: 3 leather, 2 flax twine, 1 metal nails and strips (any metal; buckle and swivels). Holster: 2 leather, 1 flax twine, 1 nails and strips (rivets, snap). Real references: a US M1907 leather rifle sling is a 1.25 in x ~4 ft strap with brass hooks; a belt holster is one piece of stitched leather with a belt loop and a retention strap. Cheaper than a vanilla backpack (8 leather for 6 free slots) because the slots are restricted, but not free (leather needs a tannery). Both are tier-appropriate for anyone who can make a gun.
- **Sounds: vanilla, no new files.** Leather = `game:sounds/wearable/leather*` (vanilla's own armour equip sounds), the metal holster snap / sling swivel = the mod's existing `weapon/firemode` click at low volume, played by the server for everyone in 10-12 blocks. The fail sound is the same leather at low pitch and volume, local only. Nothing to source, nothing to credit (vanilla assets are referenced, not redistributed).
- **Rendering on attachment points.** `ModelMat` of the entity renderer (public, computed this frame by the entities' Opaque pass at order 0.4; our renderer runs at 0.41) times the attachment point's per-entity animated matrix. Element poses were avoided on purpose: `GetPosebyName(...).AnimModelMatrix` can be shared between entities that use the cached animator (API_NOTES 23). The long gun uses the vanilla `Back` point (UpperTorso), so it follows the walk cycle and the aim-follow torso bend; the pistol uses `MaHolster`, a point the JSON patch adds to the LowerTorso (right hip, x 3.2 / y 1.6 / z -1.05: behind the hanging arm, "4 o'clock" carry, 10 degree FBI cant). Seraph frame: front = -X, right = -Z.
  - Placement data: `config/holster.json` (barrel and top directions instead of Euler angles, positions in shape units in the attachment point frame, per-category nudges for snipers, launchers, the LMG and shotguns so the muzzle clears the head). `render-holster.js` reads the same file with the same formula, so the offline preview equals the game.
  - Mesh: the vanilla item mesh, replaced by the gunsmith's cached composite (`AttachmentRenderer.ApplyToRender`: attachments + finish) and the warhead-less RPG mesh when it is empty; scale = the gun's `tpHandTransform` scale (slung and held guns are the same size). Long guns hang by their bounds centre, pistols by the rear top of the slide (so every pistol sits the same way in the holster; the holster is long enough for the Desert Eagle). The worn holster is the holster item's own mesh, authored in the pistol frame.
  - Cost: bag contents are read every 250 ms (also for other players: a client knows every player's bag stacks from vanilla's player data broadcast); meshes, bounds and local matrices are cached per stack / item; the frame loop allocates nothing; players further than 64 blocks, spectators, sleeping players (`lie`) and the own player in first person are skipped. Disposed meshes are never drawn (generation check + `Disposed`); caches drop on shape / texture reload and on leaving the world.
  - Other players see changes because the server sends a (throttled, at most 4/s per player) `BroadcastPlayerData` after every holster action and when a gun is put on / taken off the sling or holster by hand: vanilla sends bag CONTENTS only to the owner.
  - Fallback: without `MaHolster` (another mod's player shape) the holster uses `Back` with an offset; without `Back` nothing is drawn (one warning). Shadows are not drawn for slung guns (cheap; held items do cast them).

## Files touched

New: `src/Holster/*` (8 files), `tools/datagen/gen-v06-holster.js`, `tools/shapepreview/render-holster.js`, `tests/ModernArsenal.Tests/HolsterRulesTests.cs`, `docs/lang-keys-v06-holster.json`, generated assets (`itemtypes/gear/`, `shapes/item/gear/`, `recipes/grid/gunsling.json`, `gunholster.json`, `config/holster.json`, `patches/holster-attachpoint.json`, `config/handbook/20-modernarsenal-holster.json`), this report.

Shared files (each change is small and commented `v06-holster`):

| File | Change |
|---|---|
| `src/Config/ArsenalConfig.cs` | `// --- v06-holster ---` block: `EnableHolster`, `HolsterDrawTimeMult` (after `Gore`) |
| `src/Firearms/Server/FirearmServer.cs` | 1 line in `HandleFire`: reject shots while `HolsterHooks.ServerDrawing` |
| `src/Firearms/Client/FirearmClient.cs` | `TrackHeld` re-equips on `HolsterHooks.ClientRedraw` (a drawn gun of the same type), `Equip` takes the draw time for `nextShotMs` and the raise |
| `src/Firearms/Client/ViewModel/ViewModelAnimator.cs` | `SetRaiseSeconds` + a `raiseSeconds` override of `RaiseSeconds` (reset in `Reset`) |
| `src/Onboarding/KeyConflicts.cs` | the holster hotkey in `OurCodes` |
| `src/Debug/Client/GuiDialogTestMenu.cs`, `src/Debug/TestCatalog.cs` | sling + holster in the gear tab / give whitelist |
| `tools/release.ps1` | one `Node-Step` line after gen-showcase (`gen-v06-holster.js --merge-lang`) |
| `tools/merge/validate-json.js` | one line: shapes under `item/gear/` are known (DESIGN 9c) |
| `docs/DESIGN.md` | new section 9c "Slings and holsters" |
| `docs/API_NOTES.md` | new section 23 (bags with per-slot rules, attachment points, other players' bags, hotkeys G/X) |
| `lang/en.json` | regenerated |

Wiring touches no shared file: `HolsterSystem` is its own `ModSystem` (`ExecuteOrder` 0.12, after `ModernArsenalSystem`), with its own channel `modernarsenal-holster`. `ConfigVersion`, modinfo, CHANGELOG untouched. Note for integration: two new synced config fields and a new channel are a protocol change, so `networkVersion` needs the bump the integration pass does anyway.

## Config and keys

- Server (`ModConfig/modernarsenal.json`, synced): `EnableHolster` (true): the draw / stow key works; when false the gear still stores its gun and pouch contents (rendering stays too). `HolsterDrawTimeMult` (1.0, clamped 0..5 where used): time until a drawn gun can fire.
- Hotkey `modernarsenal-holster`, "Modern Arsenal: draw / stow (sling and holster)", default **Z**, rebindable.
- Lang keys: `docs/lang-keys-v06-holster.json` (16 keys, English only; lang-coverage reports them missing in the 8 translations, as expected).

## Tests

`HolsterRulesTests` (18): pass-through without gear; sling / holster / draw / swap / full-gear swap / empty hand / other item / gun without its gear / no room / nothing to draw / busy; draw times and the multiplier clamp; categories (everything but `pistol` is long, also future categories); slot roles of both bags; the local matrix (rotation x scale, right handed, ref point lands on pos, muzzle direction), degenerate input, ref points and bounds; data guards: the patch path points at the vanilla LowerTorso (which has no attachment points to overwrite) and `Back` exists on the UpperTorso; `config/holster.json` parses. Full suite: 298 passing.

## Verification

- `dotnet build` 0 warnings / 0 errors; `dotnet test` 298/298; validators: validate-json OK, validate-refs 0 errors, validate-completeness 0 errors (warnings: the two gear items have "no detected use", like other end products not on its allow-list), lang-coverage only the 16 new keys per translation, check-guide-links 0 broken; `merge-lang --check` current; `build.ps1`; boot test `-FailOnError` clean (both mod systems listed, 0 errors). A full data-generator chain (gen, rusted, showcase, holster, guide, merge-lang) leaves no diff.
- Offline: `render-holster.js` renders of all 10 long guns with a pistol (back and side views, idle and walk) and close-ups of the hip; item icons checked with the GUI emulator.
- In game (AutoShot): see "AutoShot run" below.

### AutoShot run (real client, superflat world, 14 shots, lock taken and released)

Staged with `/maholster` (sling + holster in bag slots 0 and 1, guns put on them, key presses through the server path):

- M4A1 with red dot + suppressor on the sling, M1911 in the holster: back (tp), side and front views. The rifle lies diagonally across the back, muzzle over the right shoulder, both attachments drawn; the holster with the pistol grip showing hangs on the right hip behind the arm; both follow the idle animation.
- First person looking down: nothing extra drawn (only the vanilla shadow).
- Barrett with scope (back + side), AK-47 with the Woodland finish, RPG-7 (loaded, warhead up behind the head), M9 / Desert Eagle in the holster: all placed correctly, finish visible.
- Key presses (`/maholster press`, the same handler as the packet): empty hand -> the M4A1 comes into the hand (first person and side views show it held, the sling is empty, the pistol stays holstered); second press -> the rifle goes back on the sling and the M1911 is in the hand (side view: pistol in hand, rifle on the back, holster empty); third press -> pistol holstered, rifle in hand again (first person).
- Not captured: the first-person raise mid-motion (the shot settled after the raise had finished), sounds (AutoShot mutes audio), other players (single client), the draw lockout timing (covered by code and the server reject path, not measured in game), the fail message.


## Known gaps and risks

- **Hotkey**: Z instead of G/X (see above); needs the user's OK.
- **Holster vs. the arm**: VS arms hang straight down beside the hips, exactly where a hip holster goes. The holster sits behind the arm (4 o'clock); when walking the arm swings through its front edge for a moment. A drop-leg holster on the thigh would clip the hand the same way.
- **No draw animation for other players**: they see the gun appear in the hand with its normal pose (the first-person raise is local). A third-person draw pose would need a new seraph animation.
- **Same-type swap edge case**: the client applies the draw lockout to the first new stack object that arrives after the server's reply. If a server sync of the OLD gun arrives in between (rare), the old gun gets the raise and the new one does not; the server lockout still applies, so a shot in that window is rejected and resynced.
- **Other back-carry mods** (Quivers and Sheaths, toolbelts, visible backpacks) may draw into the same space; no compatibility patch was made (community-research suggests one for Quivers and Sheaths: not done).
- **Pouch size**: pouch slots take full stacks (vanilla stack sizes), so the sling pouch can carry more than a real magazine pouch would. Fun over pedantry; easy to limit with `MaxSlotStackSize` if wanted.
- **No client option** to hide slung guns (it is cheap: a few draw calls per visible player). Shadows are not cast by slung guns.
- **Guide pages owned by gen-guide**: the Controls page and the hotkey list do not mention the new key yet; integration should add it to `gen-guide.js` (`KEY`, Controls page, numbered title list).
- **`MAGunBag` relies on interface re-implementation**: if a future VS makes `GetOrCreateSlots` virtual or stops using the interface, the slots become plain bag slots (no rules) rather than breaking; the unit tests do not cover that runtime path.

## Proposed text for the integration pass

**README** (features list, after the gunsmith / finishes part):

> **Slings and holsters.** Craft a Leather Rifle Sling and a Leather Holster and put them into your bag slots. The sling carries one long gun on your back plus four pouch slots for ammunition and grenades; the holster carries one pistol on your hip plus two ammunition slots. Reloading takes rounds from the pouches. Press **Z** to draw and stow: with a rifle in hand it goes on your back and the pistol comes out, and the other way round; with anything else in hand, that item is put away and your slung gun comes out. A drawn pistol is ready after 0.4 s, a long gun after 0.8 s. Everyone sees your slung rifle and holstered pistol, with attachments and finish.

README server configuration table: `EnableHolster` (true) "Slings and holsters: the draw / stow key works.", `HolsterDrawTimeMult` (1.0) "Scales the time until a drawn gun can fire (pistol 0.4 s, long gun 0.8 s)."

README controls table: `Z` "Draw / stow (sling and holster; works without a gun in hand while you wear one)".

**CHANGELOG**:

> - New: Leather Rifle Sling and Leather Holster (bag-slot gear). The sling holds one long gun and 4 stacks of ammo or grenades, the holster one pistol and 2 stacks of ammo; reloads take rounds from them.
> - New: draw / stow key (default Z): long gun to the sling and pistol out, pistol to the holster and long gun out, or anything else put away and the slung gun drawn. Draw time 0.4 s (pistol) / 0.8 s (long gun) before the gun can fire; a reload in progress is cancelled. Server options `EnableHolster`, `HolsterDrawTimeMult`.
> - New: slung long guns are drawn across the back and holstered pistols on the right hip, with attachments and finish, for other players and in third person.

**FAQ**:

> **Why Z and not G for the holster?** G is vanilla's "sit down" and X flips the hand slots. Rebind it in Settings > Controls ("Modern Arsenal: draw / stow").
> **Can I carry two rifles?** One on the sling, one in the hand (or in the hotbar). Pressing the key with a rifle in hand and a rifle on the sling swaps them.
> **I don't see other players' slung guns.** They must wear the sling in a bag slot (not just have it in the inventory). Another mod that replaces the player model can hide them.

## In-game checklist (integration pass)

1. Test menu F8 > Attachments & gear: take a sling and a holster; both go into empty bag slots (or put them there by hand). Tooltip: "Holds 1 long gun ...", "Carrying: nothing", "Draw / stow: Z".
2. Craft both in survival (3 leather + 2 flax twine + nails and strips; 2 leather + flax twine + nails and strips).
3. Open the inventory: the sling shows 5 slots (first darker), the holster 3. Try to put a pistol / ammo / a rock into the sling's first slot (refused except long guns), a long gun into the pouch (refused), grenades into the holster pouch (refused). Shift-click ammo: it may land in a pouch.
4. M4A1 in hand, M1911 in the holster: press Z: the rifle goes to the sling, the pistol comes out (leather + click), FP raise ~0.4 s, shooting is blocked until then. Press Z again: pistol holstered, rifle drawn (~0.8 s).
5. Empty hand: Z draws the rifle. Holding a torch: Z puts the torch into a free bag slot (or hotbar) and draws the rifle. Fill every bag and hotbar slot: Z fails softly with a message.
6. Start a reload, press Z mid-reload: reload cancelled, no ammo lost, the gun keeps its rounds; draw it again: same rounds, fire mode, ammo type, zero, attachments, finish.
7. Jammed gun: holster and draw: still jammed.
8. Rifle on the sling and another rifle in hand: Z swaps them. Same for two pistols.
9. Eat something (hold RMB) and press Z: nothing happens (busy message).
10. Reload with all ammo in the sling pouch: works; HUD reserve counts it.
11. Second player (or F5): rifle across the back (muzzle over the right shoulder), pistol on the right hip in the holster, attachments and finish visible; walking and aiming up/down: the rifle follows the torso. Put a gun onto the sling by hand: the other player sees it within ~0.25 s.
12. Die: the sling and holster drop with their contents.
13. Server config `EnableHolster: false` + `/arsenal reloadconfig`: Z shows "disabled"; `HolsterDrawTimeMult: 2`: draws take twice as long.
14. Without wearing either: Z does nothing (passes through to any other binding).

AutoShot shot-list ideas (`/maholster` exists only with `MA_AUTOSHOT`): `cmds: ["/maholster equip", "/maholster sling barrett scope", "/maholster holster deagle"]` then `cam: tp / tpside / tpfront`; `"/maholster press"` with `cam: fp, settle: 0.05..0.4` for the raise; a `walk: true` side shot; every long gun on the sling (one per shot, `tp` camera) for a contact sheet.
