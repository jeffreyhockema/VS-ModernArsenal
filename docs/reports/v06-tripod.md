# v06-tripod: tripod-mounted M249 (M192 Lightweight Ground Mount)

Branch `v06-tripod`. Handbook page 23. Stream brief: a tripod for the M249 that a player can man, fired through the normal
server-authoritative pipeline, multiplayer-safe, with a real-world basis.

## Is it realistic? Yes

The M249 really is fired from a tripod: FM 3-22.68 (Crew-Served Machine Guns, 2006) lists the "tripod-mounted position" among the
M249's firing positions and describes mounting it on the M122 tripod; the M192 Lightweight Ground Mount replaced the M122/M122A1
from 2005 and is fielded for the M249 and the M240B/L. So the feature is built as asked, with the real numbers below.

### Sources and the numbers used

| Fact | Value | Source |
|---|---|---|
| M192 weight | 11.5 lb / 5.2 kg (6.5 lb lighter than the M122A1) | Valor Tactical (the designer, ex-Capco) data sheet "M192 with MWO kit"; Wikipedia "M192 Lightweight Ground Mount" (citing PEO Soldier, Picatinny) |
| M192 height on level | 25.9 cm | Valor data sheet |
| M192 length | stowed 61 cm, extended 80.6 cm | Valor data sheet |
| M192 traverse | total range 0-900 mils | Valor data sheet |
| M192 elevation and depression | total range 0-510 mils | Valor data sheet |
| T&E | integrated, a pair of levers: pulled back = free ("bold") adjustment, pushed = ratchet; traverse limit stop | Wikipedia (Picatinny release), PEO Soldier portfolio |
| How the M249 mounts | front mounting pins (between handguard and bipod) into the pintle; the hole above the trigger guard pinned to the T&E adapter | FM 3-22.68 1-18 (M122; the M192 takes the gun the same way) |
| M249 on the tripod | 16 in (41 cm) high on the M122A1 | FM 3-22.68 Table 1-1 |
| M122 limits (reference) | traversing bar 450 mils left / 425 right; T&E +-50 mils; elevation +-200 mils controlled, +445 free | FM 3-22.68 1-18, Table 1-1 |
| Accuracy | max effective range, point target: tripod 800 m vs bipod 600 m; area target 1000 vs 800 m | FM 3-22.68 Table 1-1 |

Links: [Valor M192 data sheet](https://assets-global.website-files.com/64befc452a9ffc274499b4f7/65b540c4f88fe0f870ebdcad_M192.pdf),
[FM 3-22.68 (archive.org)](https://archive.org/details/milmanual-fm-3-22.68-crew-served-machine-guns-5.56-mm-and-7.62-mm),
[Wikipedia M192](https://en.wikipedia.org/wiki/M192_lightweight_ground_mount), [PEO Soldier M192](https://peo360portfolio.com/product-details/product/194).

### Decisions from those numbers

- **Arc**: 900 mils of traverse centred on the front leg = +-450 mils = **+-25.3 degrees** (6400 mils = 360). The 510 mils of
  elevation + depression are split **-200 mils (-11.25 degrees) / +310 mils (+17.4 degrees)**: the data sheet gives only the
  total, the -200 is the M122's controlled depression. These are the free ("bold") limits of the levers; fine T&E clicks are not
  modelled (the mouse is the T&E). Config: `Tripod.TraverseDeg / ElevationDeg / DepressionDeg`.
- **Spread x 0.35, recoil x 0.3** (`Tripod.SpreadMult / RecoilMult`). The manual rates the tripod 33 % further than the bipod for
  point targets (800 vs 600 m), and the bipod is itself much steadier than the shoulder our base numbers model; the M249's
  hip cone (6 degrees) becomes 2.1, the ADS cone 0.9 becomes 0.32 degrees (about 5.5 mils: a 1 m group at 180 m), bloom scales the
  same. Camera recoil per round 1 degree -> 0.3: the T&E holds the gun, so at 700 rpm the climb is about 3.5 degrees/s instead
  of 12. The view-model kick keeps 35 % so firing still reads. Fun over pedantry: a real tripod with the T&E locked barely moves
  at all; some climb is kept so the trigger discipline of bursts still matters.
- **Stance (fun over pedantry, said plainly)**: real M192 gunners lie **prone** (the gun is 41 cm high). Vintage Story has no prone
  pose, and the existing third-person poses are standing poses, so the tripod offers two stances, decided when the gunner mans it
  from the blocks behind it:
  - **Fighting position** (preferred, and doctrinal: a machine-gun position has the gun on the parapet / firing platform at ground
    level and the gunner standing in the hole): the tripod stands on a block one level above the gunner. He stands behind it, the
    gun's own third-person aim pose shoulders the stock (the seat is placed so the pose's butt-pad point meets the tripod gun's
    butt pad), the camera is on the sight line (1.50 m above his floor).
  - **Ground**: tripod on the gunner's floor. He sits on the ground behind it (vanilla floor-sit body pose, the gun's arm pose on
    top), camera 0.8 m. The gun's hold (low ready) pose is used here so the hands reach down to the receiver; it is close, not exact.
- **Pintle height 0.40 m** (pins; bore ~0.43 m): FM 3-22.68's 16 in for the M122A1; the M192 is 25.9 cm to the head, the cradle and
  the gun's pins add the rest.
- **Model**: the tripod is generated (cuboids) from the real dimensions: front leg 0.45 m ahead, rear legs 0.34 m back and 0.29 m
  out each side (80 cm extended length), 25.9 cm head, a black T&E housing with two levers and a traverse limit stop, rubber feet.
  The gun is drawn at true size (item shapes are 2x) with its front pins on the pintle fork and a T&E arm / adapter under the
  hole above the trigger guard.

## What was built

- `M192 Tripod` block (`modernarsenal:tripod-m192-<side>`): steel tier recipe (steel firing mechanism + steel plate + 3 steel
  ingots), placed on a solid top face facing the way you look, falls (drops) when the ground under it goes.
- Right-click with an M249: the gun item moves into the tripod's block entity (one slot; rounds, attachments, finish, wear, jam
  state all stay on the stack) and is drawn on the pintle. Sneak + right-click with an empty hand: the gun comes back; sneak +
  right-click on an empty tripod: it is folded into the inventory. Breaking the tripod drops the tripod and the gun.
- Right-click a tripod with a gun: man it (vanilla mount seat, the same mechanism as the bed). The camera is clamped to the arc
  (vanilla `HeadYawLimits` for the yaw, a per-frame clamp for the pitch), LMB fires, RMB aims (ADS works, view model in first
  person), the fire mode is the gun's, R reloads from the player's inventory (ammo types, fallback, swap all as usual), jams /
  unjam, durability and the HUD work unchanged. Sneak or any movement key (or jump) lets go. Other players see the gunner at the
  gun (standing in the fighting position or seated), the gun turning with his aim, the muzzle flash at the tripod's muzzle,
  tracers and the sounds.
- Handbook page 23 ("Modern Arsenal 23: Tripod-mounted machine gun"), interaction help on the block, block info (gun, rounds,
  gunner), test menu entry (Attachments & gear tab), tester command `/matripod emplaced|ground [man] | leave` (privilege
  `gamemode`, builds a test position 2 blocks ahead with a loaded M249).

## How the firing works (hooks)

The firing path is keyed to "the held gun's slot" and to the slot number every gun packet carries (`FirePacket.HotbarSlot`,
`GunActionPacket.HotbarSlot`, `GunEventPacket.HotbarSlot`). The smallest clean change: while a player mans a tripod,
**the tripod's gun slot is the held gun and the packets carry the pseudo slot number `TripodHooks.MountSlot` (200)** instead of a
hotbar index. Nothing else in the pipeline changes: timing, rate limiter, Seq anti-replay, ammo consumption, ballistics, wear and
jam rolls, noise, FX broadcast, reloads (`AmmoUtil.TakeAmmo(player.Entity)`), all operate on "the slot" and "the player".
`ItemSlot.MarkDirty()` on the tripod's slot syncs the block entity (data only, no chunk redraw).

Every hook is one line or a small block marked `// v06-tripod`:

| File | Hook |
|---|---|
| `Firearms/Server/FirearmServer.cs` | `TryGetHeldGun`: manned tripod slot first; new `GunSlotNumber(player)` used for the packet slot check (fire, actions), `SendEvent` default, reload / unjam slot, tick; tick creates shooter state for a gunner; `OnSlotChanged` ignored while manning; **shots outside the arc (+4 degrees) are rejected**; `PoseFor`: gunner pose |
| `Firearms/Client/FirearmClient.cs` | `TrackHeld`: manned tripod slot + `MountSlot`; `OnInWorldAction`: LMB/RMB never break/use while manning, the tripod keeps its plain right click; `CurrentSpread` x spread mult; `FireOne` recoil x mult, third-person muzzle and casings from the tripod gun; `OnShotFx`: observers' muzzle flash and casings at the tripod; `UpdateHoldAnimation`: gunner pose (`TripodHooks.GunnerPose`) |
| `Firearms/MAItemFirearm.cs` | `OnHeldInteractStart`: plain right click on a tripod (like the gun rack); `OnBeforeRender`: no gun drawn in the hand of a player who mans a tripod |
| `Config/ArsenalConfig.cs` | `Tripod` section (`// --- v06-tripod ---`) |
| `Debug/TestCatalog.cs`, `Debug/Client/GuiDialogTestMenu.cs` | giveable + gear tab entry |
| `tools/release.ps1` | one step: `gen-v06-tripod.js` |
| `tools/merge/validate-json.js` | one line: the tripod shapes are known ("not in DESIGN" check) |
| `docs/DESIGN.md`, `docs/API_NOTES.md` | appended sections (v0.6 tripod; §23 mount seats on block entities) |

New code is in `src/Tripod/` (own `TripodModSystem`, auto-discovered: the shared module list is untouched):
`TripodArc` (limits, clamps; pure), `TripodGeometry` (stance, seat, gun points; pure), `TripodRules` (interaction / dismount /
watchdog rules; pure), `TripodConfig`, `TripodHooks` (the surface the firearm code calls), `MABlockTripod`, `MABETripod`
(inventory, seat, server-authoritative interaction), `TripodGunRenderer` (gun + cradle), `TripodClient` (camera clamp, body yaw),
`TripodModSystem` (registration, watchdog, death / disconnect, `/matripod`).

## Multiplayer safety

- **Server authority**: every change (mount gun, take gun, fold, man) is done in `MABETripod.OnInteract` on the server after its
  own rule check (`TripodRules.Resolve` on server state), a reach check (7 blocks from the eye), claims (`Use`; folding needs
  `BuildOrBreak`) and spectator check. The client only predicts error messages and lets the interaction through. The client never
  mounts by itself: the server's `TryMount` syncs through the player's watched attribute.
- **One operator**: `CanMount` admits only the entity the server armed it for while nobody mans it; `Busy` otherwise; the gun
  cannot be taken while manned; observers' clients mount others only through the server's attribute.
- **Never duplicated or lost**: the gun exists only in the slot; mounting moves `hand.TakeOut(1)` into it; taking moves
  `TakeOutWhole()` to the inventory (or drops it). `OnBlockRemoved` drops it once (any removal: break, explosion, replacement),
  the slot is emptied before the item entity spawns. Collectible mappings are stored / fixed for schematics.
- **Ending manning**: sneak / move keys (seat controls, both sides), death and disconnect (server events, before the player is
  saved), chunk unload / block removal, and a **1 s watchdog** (operator offline, dead, not mounted here, more than 2.5 blocks from
  the seat, feature switched off). After unmounting the server puts the gunner on free ground behind the tripod (no teleport
  packet to a disconnecting player).
- **Saves**: a mount is never restored: the server-side instancer returns null unless the tripod's current operator matches, and a
  loaded tripod starts unmanned.
- **Packets**: no new packet types. The gun packets are validated as before (slot number must equal `GunSlotNumber`, Seq, rate,
  origin, cone), plus the arc check.

## Config (server, synced)

`ModConfig/modernarsenal.json` -> `"Tripod": { "Enabled": true, "SpreadMult": 0.35, "RecoilMult": 0.3, "TraverseDeg": 25.3,
"ElevationDeg": 17.4, "DepressionDeg": 11.25 }`. All getters clamp (NaN, negative, absurd values). `Enabled: false`: tripods can
still be placed, emptied and folded, nobody can mount a gun or man one, current gunners are released by the watchdog.
No new client options, no new hotkeys (R reloads as usual).

## Tests

`tests/ModernArsenal.Tests/TripodTests.cs` (38 cases): mil conversions of the limits, facing <-> yaw, yaw clamp inside / outside /
across 0, pitch clamp, `Contains` with tolerance, the full interaction table (mount / wrong gun / man / busy / no room / already
mounted / take / fold / switched off), dismount keys, watchdog rule, stance table, seat behind the pintle for every facing and its
swing with the traverse, gun points (pins on the pintle, muzzle direction, elevation, right side), eye heights, config clamping.
Full suite: 318 passed.

## Verification

- `dotnet build` clean, tests pass, generators re-run, validators (validate-json, validate-refs incl. z-fight, completeness: 0
  errors; lang-coverage: only the 21 new keys missing in the 8 translations, expected), `build.ps1`, boot test `-FailOnError`: 0 errors.
- Offline renders: tripod alone and the composite tripod + cradle + M249 (see the AutoShot section for the in-game check).

### In game (AutoShot, two short runs inside the lock; shot list `tools/shapepreview/autoshot/tripod-shots.js`)

- **Fighting position** (`/matripod emplaced man`): the gunner stands one block lower behind the parapet with the stock in his
  shoulder and both hands on the tripod gun (side and front views line up; the stock meets the shoulder within a few cm). The
  legs, head and cradle render as in the offline preview (VS uses the same rotation conventions as tools/shapepreview/render.js).
- **First person**: the normal view model (hip and ADS through the M249 sights), the tripod's world gun is hidden for the gunner
  himself; full auto fires (100 -> 95 rounds in the HUD), muzzle flash at the sight.
- **Third-person auto fire**: muzzle flash at the tripod gun's muzzle (checked in the ground stance next to a second tripod).
  Casings came out of the gunner's head height in run 2; they now eject from the tripod gun's eject point (fixed after the run,
  not re-shot).
- **Arc**: looking 50 degrees right and up / 40 left and down keeps the body and gun at the clamped limits.
- **Leaving**: `/matripod leave` (and sneak / move keys) stand the gunner up behind the tripod on free ground, gun stays mounted.
- **Ground stance**: seated gunner. Run 1 used the aim pose (hands at chest height above the low gun); run 2 uses the hold pose
  for the ground stance (TripodHooks.GunnerPose): hands at the receiver, close to the gun. A second M249 held in the hand while
  manning is no longer drawn.
- **Removal drops the gun once**: rebuilding the test position over a manned emplaced tripod removed the block; its M249 dropped
  as an item (and was picked up), no duplicate.
- Not verified in game: two real clients (observer view, contention for the seat, disconnect while manning), a death while
  manning, claims, the R reload on the tripod (the harness has no key press; the code path is the normal reload with the tripod
  slot), the casing fix.

## Known gaps and risks

- **Prone is not available**, see "Stance". The ground stance's hands do not meet the low gun exactly.
- Only the M249 fits (block attribute `mountableGuns`; the M240 has no model in the mod).
- A laser attachment on the tripod gun is not drawn (the laser code reads the hand slot). The grenade view model is not
  suppressed if a grenade is in the hand while manning (cosmetic).
- Shots originate at the gunner's eye (the server's origin check), so in the ground stance the bullets start 0.3 m above the low gun.
- Each shot syncs the block entity to players in range (rounds and wear change every shot, like a held gun's slot sync).
- The block entity packet and the player's mount attribute arrive separately: for one frame an observer can see the gunner in the
  previous stance (fixed on the next tick).

## Proposed README / CHANGELOG / FAQ text (for the integration pass)

**README (features list)**: "**M192 tripod for the M249**: craft the lightweight ground mount (steel), set it on a wall or the
ground, put the M249 on its pintle and man it: 25 degrees of traverse each way, 17 up and 11 down like the real mount, a third
of the spread and recoil, reloads from your own ammo. Sneak or move to let go; only one gunner at a time."

**README (server config)**: "`Tripod`: `Enabled` (true), `SpreadMult` (0.35), `RecoilMult` (0.3), `TraverseDeg` (25.3),
`ElevationDeg` (17.4), `DepressionDeg` (11.25)."

**CHANGELOG**: "Added the M192 tripod (handbook page 23): mount the M249 on it and man it through the normal firing pipeline
(server-authoritative), with the real mount's traverse and elevation limits, much lower recoil and spread, a fighting-position
stance on a parapet and a seated stance on the ground; `/matripod` test command and test menu entry."

**FAQ**: "Q: Why can I not lie down behind the tripod? A: Vintage Story has no prone pose. Put the tripod on a wall or sandbag
line one block high and stand behind it (that is how a dug-in machine-gun position works), or sit behind it on the ground."
"Q: Can I put other guns on the tripod? A: Only the M249; the real M192 also takes the M240, which the mod does not have."

## In-game checklist (integration pass)

1. Craft or take the tripod (test menu, gear tab). Place it on grass: it faces your look; on a fence/slab edge it refuses.
2. Right-click with an M4: "Only the M249 fits". With an M249 (attachments + a finish): it appears on the pintle with both.
3. Right-click: you man it, seated. Look around: yaw stops at +-25 degrees, pitch at +17 / -11. LMB fires (flash at the muzzle,
   tracers), RMB aims, recoil and spread clearly lower than from the shoulder. Empty the box, R reloads from your 5.56.
4. Sneak: you stand up behind it. Press W while manning: same. Sneak + right-click empty hand: the gun comes back with its rounds;
   again: the tripod folds into your inventory.
5. Build a 1-block wall, tripod on top, stand behind and man it: standing gunner, gun at the shoulder.
6. Multiplayer (2 clients): B sees A at the gun, the gun turning and firing; B cannot man or take it while A mans it; A
   disconnects / dies / /tp's away while manning: the tripod frees within a second, the gun stays on it; break the tripod while A
   mans it: A is released, tripod + gun drop once.
7. Claims: in someone else's claim you cannot mount, take, fold or man.
8. Server config `Tripod.Enabled: false`: manning refused with a message, taking / folding still works.

AutoShot: `node tools/shapepreview/autoshot/tripod-shots.js <list.json> <shotsDir>` then `run.ps1` inside the lock (emp_* and
gnd_* shots: third-person side / front / back, clamped look, first person hip / ADS / auto fire, stepping off). The AutoShot world
is persistent: re-running builds a new test position next to the old one.
