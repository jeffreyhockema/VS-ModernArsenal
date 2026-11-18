# Modern Arsenal: second review, Explosives / Gunsmith / Debug / entry point (read-only)

Scope: `src/Explosives/**`, `src/Gunsmith/**`, `src/Debug/**` (test menu, target dummy, creature modes, `/arsenal`), `src/ModernArsenalSystem.cs`, and the JSON they consume (`itemtypes/grenade.json`, `entities/*.json`, `blocktypes/gunsmithbench.json`, `itemtypes/attachment/*.json`). This builds on `docs/reports/review.md`. Items fixed there are not repeated.

The engine behaviour below was checked by decompiling the 1.22.7 DLLs with `ilspycmd`: `VintagestoryLib` (`ServerSystemMonitor`, `EventManager`, `GameTickListener`, `ServerMain` tick loop, `ServerSystemInventory`, `ServerSystemEntitySimulation`, `CmdTime`), `VintagestoryAPI` (`Entity.ToBytes/FromBytes`, `EntityPlayer.Die/TryStopHandAction/ShouldReceiveDamage`, `PlayerAnimationManager`, `EntityBehaviorPassivePhysics`, `Block.OnBlockExploded`, `BlockMaterialUtil`, `LandClaim`) and `VSEssentials` (`AiTaskRegistry`, `EntityBehaviorRepulseAgents`, `WeatherSystemCommands`). I also used the `docs/reference/*.cs` excerpts.

## How the "too many errors" shutdown actually happens (applies to every finding marked *incident class*)

- `ServerSystemMonitor.OnEntryAdded` counts **every `Logger.Error` and `Logger.Fatal` entry** for the whole lifetime of the server. It never resets, and the server stops at `DieAboveErrorCount` (default 100 000).
- `GameTickListener.OnTriggered` rethrows when no `errorHandler` was registered. `LastUpdateMilliseconds` is only updated after the handler returns, so a throwing listener **fires again on the very next server tick**.
- `EventManager.TriggerGameTick` calls `DelayedCallback` handlers (`RegisterCallback`) without a try. A callback is only removed (`deletable`) after it returns, so a throwing callback **stays queued and re-throws every tick forever**.
- The exception escapes to `ServerMain`'s per-tick `catch (Exception e) { Logger.Fatal(e); }`. That skips the rest of the tick, including `ProcessMain()`, so client packets and main-thread tasks are not processed.

Result: one throwing tick listener or callback means one Fatal per tick (every few ms on an idle server). The server stops answering and shuts down within minutes. Our own `Logger.Error` calls also count towards the limit, so recoverable failures should use `Warning`.

Severity counts (all sections): **critical 0, high 1, medium 9, low 22**.

---

## Bugs

### B1 (HIGH) Aggressive creature spawns throw a NullReferenceException: only 1 of N creatures spawns and the footer says "failed"
- `Debug/CreatureModes.cs:103-106` (`EngageNow`) and `:211-225` (`TryAggro` uses `t.Tm.GetTasks<AiTaskSeekEntity>()` at :218).
- Called from `Debug/TestMenuServer.cs:225`.

**Scenario.** Targets tab, mode Aggressive, count 3/5/10, click a drifter.
1. `Track(e)` creates a `Tracked` whose `Tm` is still null. `Tm` is only filled by `Enforce` in the 500 ms tick.
2. `EngageNow` → `TryAggro` passes the owner, alive, dimension and range checks (the spawner is always within 63 blocks).
3. It then dereferences `t.Tm` → NRE.
4. The exception leaves `SpawnCreatures`. `OnAction` catches it, logs a Warning and replies "testmenu-failed". The loop stops after the first creature, which only starts seeking on a later tick.

Every Aggressive spawn with count > 1 is broken, and count 1 always reports failure. The headless self-test in `testmenu.md` never ran `EngageNow` with a player.

**Fix.**
```csharp
public bool EngageNow(Entity e)
{
    if (!tracked.TryGetValue(e.EntityId, out Tracked t) || t.Mode != CreatureMode.Aggressive) return false;
    t.Tm ??= e.GetBehavior<EntityBehaviorTaskAI>()?.TaskManager;
    return t.Tm != null && TryAggro(t);
}
private bool TryAggro(Tracked t)
{
    if (t.Tm == null) return false;
    ...
}
```

### B2 (MEDIUM) Block-damaging blasts ignore land claims next to the blast centre
- `Explosives/Explosion.cs:34` (`destroy = ... BlocksAllowed(world, pos, ...)`) and `:55-61`.

**Cause.** `BlocksAllowed` tests `Claims.TestAccess` only at `pos.AsBlockPos`. Vanilla `CreateExplosion` (RockBlast) carves rays `0.8r..1.2r` long: up to 3.6 blocks for the rocket (r = 3) and 2.4 for the frag (r = 2). `Block.OnBlockExploded` does **no** claim check (verified; it goes straight to `BulkBlockAccessor.SetBlock(0, pos)`).

**Scenario.** With `ExplosionsDestroyBlocks = true`, a griefer stands on unclaimed ground and fires an RPG at the outer wall of a claimed base, or lobs a frag against it. The impact point is 0.2 blocks in front of the wall, which is outside the claim, so the check passes and claimed blocks are destroyed. This contradicts the README ("never inside foreign land claims").

**Fix.** Refuse when any claim that intersects the blast cube denies the owner:
```csharp
private static bool BlocksAllowed(IWorldAccessor world, Vec3d pos, Entity shooter, string uid, float radius)
{
    int r = (int)Math.Ceiling(radius * 1.2f) + 1;
    BlockPos c = pos.AsBlockPos;
    var box = new Cuboidi(c.X - r, c.Y - r, c.Z - r, c.X + r, c.Y + r, c.Z + r);
    IPlayer player = (shooter as EntityPlayer)?.Player;
    bool playerCaused = uid != null || shooter is EntityPlayer;
    foreach (LandClaim claim in world.Claims.All)
    {
        if (!claim.Intersects(box)) continue;
        if (!playerCaused || player == null) return false;   // non-player / offline owner: never inside any claim
        if (claim.TestPlayerAccess(player, EnumBlockAccessFlags.BuildOrBreak) == EnumPlayerAccessResult.Denied) return false;
    }
    return !playerCaused || player != null;
}
```
Pass `destructionRadius` from `Do`.

### B3 (MEDIUM) Test menu privilege escalation: time and weather run with `"*"` privileges
- `Debug/TestMenuServer.cs:390-403` (`RunCommand`) and `:405-421` (`ClearWeather`): `CallerPrivileges = new[] { "*" }`.

**What vanilla requires.** `/time` requires `Privilege.time` (`CmdTime`), and `/weather` requires `Privilege.controlserver` (`WeatherSystemCommands`). The menu only checks `gamemode`.

**Scenario.** In the default role set the creative player role has `gamemode` but not `time` or `controlserver`. On a creative or community server, any such player opens F8 and can set day/night and the weather for everyone.

**Fix.** Check the real privilege and run the command with the player's own privileges:
```csharp
case TestOp.SetTime:
    if (!from.HasPrivilege(Privilege.time)) { msg = LFor(from, "testmenu-noperm"); break; }
    ...
Caller = new Caller { Player = pl, CallerPrivileges = pl.Privileges, CallerRole = pl.Role?.Code },
```
Use `Privilege.controlserver` for weather. Optionally hide those buttons client-side when the privilege is missing.

### B4 (MEDIUM, incident class) Unguarded server-side delayed callback in the grenade throw
- `Explosives/MAItemGrenade.cs:167`: `byEntity.World.RegisterCallback(dt => byEntity.AnimManager?.StopAnimation("throw"), 450)`.
- It also runs on the **server**, because `OnHeldInteractStop` calls `PlayThrowAnimation` at `:92` after the client branch.

**Why it matters.** The `StartAnimation` beside it is wrapped in try/catch, which shows the author expected the animation manager to throw (as in the incident, where `PlayerAnimationManager` threw while a player entity was initialising). The callback is not wrapped. If it ever throws (player entity re-initialising, a mod replacing the animation manager, a respawn inside the 450 ms), it is never removed and re-throws on every server tick. That is the full shutdown mechanism above.

The server call is also redundant: the client already starts `throw` locally at `:78`, and server-started player animations are synced back to the owner as well.

**Fix.** Animate on the client only, and guard the callback anyway:
```csharp
private static void PlayThrowAnimation(EntityAgent byEntity)
{
    if (byEntity.World.Side != EnumAppSide.Client) return;
    try { byEntity.AnimManager?.StartAnimation("throw"); } catch (Exception) { return; }
    byEntity.World.RegisterCallback(_ => { try { byEntity.AnimManager?.StopAnimation("throw"); } catch (Exception) { } }, 450);
}
```
Remove the server-side call at `:92`.

### B5 (MEDIUM) The target dummy is pushed around: by other agents, and launched by explosions
- `assets/modernarsenal/entities/targetdummy.json:22,29`: `{ "code": "repulseagents" }`. `EntityBehaviorRepulseAgents` adds motion to **itself** unless `"movable": false` (decompiled: `movable = attributes["movable"].AsBool(true)`).
- `Explosives/Explosion.cs:113-121`: the extra shove for non-players ignores `Properties.KnockbackResistance` (the dummy has 1).

**Scenario.** You walk up to the dummy, or spawn creatures next to it with the spawner, and it slides away. You throw a frag at it and it is launched about a block (`controlledphysics` moves it). The README promises "never moves, cannot be knocked back".

**Fix.**
- JSON (both sides): `{ "code": "repulseagents", "movable": false }`.
- Explosion: `double push = 0.5 * falloff / len * GameMath.Clamp(1f - e.Properties.KnockbackResistance, 0f, 1f); if (push <= 0) continue;`

### B6 (MEDIUM, incident class) One bad entity aborts the whole blast and logs an Error; joining players are damaged
- `Explosives/Explosion.cs:30-31`: a single try/catch around the whole `DamageEntities` loop, with `Logger.Error`.
- `:76`: the candidate filter has no player connection check.
- Also `:44`, the `Logger.Error` after `CreateExplosion` fails.

**Problems.**
1. Any exception for one entity cancels damage for all remaining entities in the blast, and the Error counts towards `DieAboveErrorCount`. Example: vanilla `EntityPlayer.ShouldReceiveDamage` dereferences `entityPlayer.Player` for a player cause, and another mod's health hook could also throw.
2. Unlike `Flashbang` (`ConnectionState != Playing` → skip), the blast damages players who are still in the delayed-join state. `EntityBehaviorHealth.OnEntityReceiveDamage` then calls `entity.AnimManager.StartAnimation(HurtAnimationCode)`, which is exactly the call that failed in the incident.

**Fix.** Wrap each entity, warn once per explosion, and skip non-playing players:
```csharp
foreach (Entity e in around)
{
    if (e is EntityPlayer ep && !(ep.Player is IServerPlayer sp && sp.ConnectionState == EnumClientState.Playing)) continue;
    try { DamageOne(...); }
    catch (Exception ex) { if (!warned) { warned = true; world.Logger.Warning("[ModernArsenal] Explosion damage on {0} failed: {1}", e.Code, ex.Message); } }
}
```
Use `Warning` instead of `Error` at `:31` and `:44`.

### B7 (LOW, incident class) The `CreatureModes` 500 ms tick has no `errorHandler`, and its enumeration is unprotected
- `Debug/CreatureModes.cs:58` (`RegisterGameTickListener(Tick, 500)`) and `:115-132`.

Per-entity work is inside try/catch. However, `foreach (... in tracked)` sits outside it, and `Enforce` → `StopTasks` / `Notify("seekEntity")` → vanilla task code → any `OnEntitySpawn` or `OnEntityDespawn` would modify `tracked` during the enumeration. That raises `InvalidOperationException`, which rethrows from the listener and causes the per-tick storm described above.

**Fix.** Use the overload that takes an error handler, and iterate a snapshot:
```csharp
tickId = sapi.Event.RegisterGameTickListener(Tick, ex => sapi.Logger.Warning("[ModernArsenal] creature mode tick: {0}", ex.Message), 500);
...
foreach (Tracked t in new List<Tracked>(tracked.Values)) { ... }
```
**Cross-module:** the same `errorHandler` overload should be used for `FirearmServer.OnTick` (50 ms, `FirearmServer.cs:44`). Its body is guarded now, but the `errorHandler` is the safety net that turns any future slip into one Warning instead of a shutdown.

### B8 (LOW) The spawn-position fallback can put creatures or the dummy inside terrain or in mid-air
- `Debug/TestMenuServer.cs:285-309`: the scan only covers `py+3 .. py-12`. If no spot is found, it returns `(x, player.Pos.Y, z)` unchecked.

**Scenario.** You stand at the foot of a hill or cliff facing it, distance 20/40. The column is solid from `py+3` downwards (the ground is higher than `py+3`), so the fallback places the drifters or dummy inside rock. The dummy is unkillable and unreachable there. Over a ravine they drop. `IsLiquid` is checked only at `y+1`, not `y+2`.

**Fix.**
- Scan `py+24 .. py-24`, preferring the spot closest to `py`.
- Check two free, non-liquid blocks.
- If nothing is found, skip that creature and report "no free spot" (count the skips in the reply) instead of falling back blindly.

### B9 (LOW) Cheat toggles survive privilege removal
- `Debug/TestMenuServer.cs:369-378`: `OnPlayerJoin` and `OnPlayerRespawn` re-apply god mode without `HasPrivilege(gamemode)`.
- The `ArsenalTestHooks` consumers (`FirearmServer.cs:146,205`) never re-check either.

**Scenario.** An admin enables god mode or infinite ammo for a helper and later revokes `gamemode`. The flags stay active until the server restarts, including across relogs.

**Fix.** On join and respawn: `if (!pl.HasPrivilege(Privilege.gamemode)) { ArsenalTestHooks.Set(uid, all, false); return; }`. Cheaper alternative: `ArsenalTestHooks.InfiniteAmmo(p) => p.HasPrivilege(Privilege.gamemode) && Has(...)`.

### B10 (LOW) Rockets detonate on spectators and other non-interactable agents
- `Explosives/MAEntityRocket.cs:123`: the sweep's entity filter is `e is EntityAgent && e.Alive`, with no `e.IsInteractable`.

**Scenario.** A spectator-mode admin watching a fight is invisible, but blows up every rocket that passes through them.

**Fix.** Add `&& e.IsInteractable` to the filter.

### B11 (LOW) Cooking a grenade and then opening a GUI or disconnecting does not behave as the code comment says
- `Explosives/MAItemGrenade.cs:59-72` (the comment at `:63` says "GUI ... falls at the player's feet") and `:38` (`AttrPulled` is stored in `Entity.Attributes`, which `Entity.ToBytes(forClient:false)` persists).

**What actually happens.**
- **Opening a GUI.** `GuiDialogInventory.OnGuiOpened` calls `TryStopHandAction(true, OpenedGui)` **on the client only** and no packet is sent. The server keeps stepping the use in `ServerSystemInventory.OnUsingTick`, so the grenade **explodes in your hand** when the fuse runs out, while your client shows nothing.
- **Re-pressing RMB** before the fuse ends restarts the fuse (`UsingBeginMS` is reset and `AttrPulled` is set again).
- **Disconnecting** with the pin pulled sends no cancel: no explosion, and the stale flag is saved with the player.

Death does work: `EntityPlayer.Die` calls `TryStopHandAction(true, Death)` server-side **before** the inventory drop (the drop is deferred to `SendPlayerEntityDeaths`), so a live grenade drops at your feet.

**Fix.**
- In `OnHeldInteractStart` (server), when `AttrPulled` is already set and the elapsed time exceeds the fuse, explode before re-arming. Otherwise drop the old one live first.
- Handle `sapi.Event.PlayerDisconnect`: if `AttrPulled`, drop a live grenade at the player's position (or detonate) and clear the flag.
- Correct the comment, or send a cancel packet from a client `OnGuiOpened` hook. The client cannot easily hook the inventory dialog, so the server-side handling is simpler.

### B12 (LOW) A stale bench main-thread task after leaving the world
- `Gunsmith/GuiDialogGunsmith.cs:26` queues `SetupDialog`, and `:33` dereferences `capi.World.Player` with no guard.

If the last slot update arrives as you quit, the queued task runs with `capi.World.Player == null` and throws a client error. It also recomposes a closed dialog.

**Fix.** `if (!IsOpened() || capi.World?.Player == null) return;` at the top of `SetupDialog`.

### B13 (LOW) Grenade rotation is driven server-side every tick
- `Explosives/MAEntityGrenade.cs:71-79`: `Pos.Pitch/Yaw` is changed on both sides every tick.

On the server this makes every tick a position packet (`BasicallySameAs` includes the angles). On the client the `interpolateposition` behaviour fights the local spin, so the grenade jitters.

**Fix.** Tumble only when `World.Side == EnumAppSide.Client`, by adding to a render-only angle or setting `Pos` angles only on the client.

---

## Inconsistencies (docs vs code, divergent logic, config)

| # | Sev | Where | Issue | Fix |
|---|---|---|---|---|
| I1 | low | README "Clear spawned removes everything the menu spawned"; `TestMenuServer.cs:247-270` | Only **loaded** entities are counted (`MaxSpawnedTotal`) and cleared. Test creatures in unloaded chunks persist in the save indefinitely. | Document it, or keep a persisted list of spawned ids and clear those when their chunk loads (in `OnEntityLoaded`: if a "cleared" generation counter on the entity is older than the server's, despawn it). |
| I2 | low | `GrenadeProps.cs:21,67`, `FlashEffect.cs:65` | `sounds.ringing` from `grenade.json` is parsed but the client hard-codes `tinnitus`. The flash tooltip says "Blinds and **deafens**", but game audio is not muffled (README known limitation). | Send the ringing path in `FlashPacket`, or drop the JSON key; reword the tooltip ("ringing in the ears"). |
| I3 | low | `MAItemGrenade.cs:149-154` vs the README test-menu "Infinite ammo" | The infinite-ammo toggle does not cover grenades, so testing grenades in survival mode consumes them. | `if (ArsenalTestHooks.InfiniteAmmo(ep.Player as IServerPlayer)) return;` in `Consume`. |
| I4 | low | `MABEGunsmithBench.cs:82-115`, `GunStatsText.cs` | With `EnableDurability = false`, the bench still shows durability, Repair stays enabled for worn guns, and kits are consumed for nothing (only jams matter). | Skip the durability part (and the "nothing to repair" check) when durability is disabled; hide the durability line. |
| I5 | low | `MAEntityTargetDummy.cs:79,87` | The "Remove (empty hand)" hint is shown to everyone, but removal needs `gamemode`. | Return the hint only when `player.HasPrivilege(Privilege.gamemode)` (client privileges are synced). |
| I6 | low | `Flashbang.cs:58`, `Explosion.SolidFilter` | Line of sight for the flash uses collision boxes, so glass windows and leaves fully block a flashbang (DESIGN: "line of sight"). | Use a filter that ignores `EnumBlockMaterial.Glass`/`Leaves` (and plants) for the flash ray. |
| I7 | low | `CreatureModes.cs:196-200`, README "Passive: never targets players" | A Passive bell still runs `AiTaskBellAlarm` (verified in `bell.json`) and summons drifters that are not passive. | Add `AiTaskBellAlarm` to the vetoed set for Passive (veto unconditionally, since it has no target), or note it. |
| I8 | low | `ModernArsenalSystem.cs:37-43` | The cheat/test module always loads in production. Only the `gamemode` check protects it, and creative roles have `gamemode` by default (see B3). | Add an `EnableTestMenu` server config option (default on in dev builds) and skip `TestMenuModule.StartServerSide` and the `/arsenal menu` registration when it is off. |

---

## UX improvements

### U1 (MEDIUM) The test menu footer is drawn over the button row on the Weapons and Gear tabs
- `Debug/Client/GuiDialogTestMenu.cs:102,140-141,179,199`.
- Content height `h = 250`. The status line sits at `top + 222 .. 248`, but the button row is at `top + 208 .. 238`. That is 16 px of overlap: the feedback text ("Gave M4A1 ...") is printed across "Give all guns" / "Refill held gun" / "Max ammo".
- On the Targets tab (`h = 395`) the 3-line mode hint (`top + 326`, about 51 px tall, though the bounds are only 44) runs into the footer at `top + 367`.

**Fix.** Lay out top-down and put the footer below the last element:
```csharp
double used = composeTab(c, contentTop);           // each Compose* returns its bottom y
c.AddDynamicText(status, font, ElementBounds.Fixed(0, used + 8, W, 26), "status");
```
Alternatively set tab 0/2 `h = 290` and tab 3 `h = 420`, with a 60 px-high mode hint.

### U2 (LOW) The test menu does not fit small windows at GUI scale ≥ 1.5
The dialog is fixed at 640 + padding wide and up to about 470 px (Targets) unscaled. At 1280×720 and GUI scale 1.5 it is about 1000 × 705 plus title and padding, which exceeds 720 px. At scale 2 it is wider than 1280.
**Fix.** Clamp with `Math.Min(1, (capi.Render.FrameHeight / RuntimeEnv.GUIScale - 80) / neededHeight)` and reduce the cell sizes. Simplest: drop the creature list to 6 rows × 5 columns (cell 122 × 26).

### U3 (MEDIUM) The bench only opens with Shift + RMB while holding a gun or grenade, and nothing says so
- `Gunsmith/MABlockGunsmithBench.cs` has no `GetPlacedBlockInteractionHelp`.
- Players bring their gun to the bench and right-click: the gun goes into ADS (`MAItemFirearm.OnHeldInteractStart` → PreventDefault without Shift). With a grenade in hand, RMB **pulls the pin** next to the bench.

**Fix.**
1. Add interaction help:
```csharp
public override WorldInteraction[] GetPlacedBlockInteractionHelp(IWorldAccessor world, BlockSelection sel, IPlayer forPlayer) =>
    new[] { new WorldInteraction { ActionLangCode = "modernarsenal:bench-help-open", MouseButton = EnumMouseButton.Right },
            new WorldInteraction { ActionLangCode = "modernarsenal:bench-help-open-armed", MouseButton = EnumMouseButton.Right, HotKeyCode = "shift" } }
    .Append(base.GetPlacedBlockInteractionHelp(world, sel, forPlayer));
```
2. Cross-module: in `MAItemFirearm`/`MAItemGrenade.OnHeldInteractStart`, return NotHandled when `blockSel?.Block is MABlockGunsmithBench`, so a plain RMB opens the bench.

### U4 (LOW, verify in game) The bench stats panel probably overflows 220 px
- `Gunsmith/GuiDialogGunsmith.cs:59` (`255 × 220`) at font 15.
- The panel holds about 13 lines (name, 9 stat rows, blank line, durability, kit uses), which is about 247 px. The last lines (durability, JAMMED/BROKEN, kit uses) are clipped or drawn outside the background.

**Fix.** Make it 255 × 270 and the inner bounds 590 × 300, or drop the blank line and use font 14.

### U5 (LOW) Bench slot labels overlap
- `GuiDialogGunsmith.cs:73`: each label box is 55 px wide at 13 px. "Underbarrel" (about 72 px) and "Magazine" (about 52 px) collide over the third and fourth slots.

**Fix.** Use short labels ("Optic / Muzzle / Mag / Under"), or a 2-line font-11 label. Better: show the slot name only as the slot tooltip, since the background icons already exist.

### U6 (LOW) The bench gives no reason for disabled slots and no success feedback
A greyed slot explains nothing until you try to drop something into it, and a successful repair only plays a sound.
**Fix.**
- Add a small line under the attachment row: "Slots: optic, muzzle, magazine, underbarrel" listing the gun's supported slots, with greyed names for the unsupported ones.
- Repair success: `splayer.SendIngameDiscovery` or a chat-free toast `bench-repair-ok` ("+50% durability, jam cleared").

### U7 (MEDIUM) There is no feedback while cooking a grenade (README known limitation, but it is the main grenade UX)
The client gets nothing, not even when the server has already cooked the grenade off in your hand (B11).

**Fix (client only, no protocol).** `OnHeldInteractStep` runs on the client with `secondsUsed`, so:
- Cache `cookStart` on the first step.
- Draw a small radial or bar fuse meter under the crosshair from a client renderer: green, then red in the last second.
- Play a soft tick at 1 Hz, rising to 4 Hz in the last second.

### U8 (MEDIUM) Flashbang accessibility
- `Explosives/FlashEffect.cs:34-43,97`: at intensity 1 the overlay is a fully opaque white screen for 20 % of up to 4 s (0.8 s), then fades. There is no client option to reduce it. This is a photosensitivity risk, and it is unpleasant on streams.

**Fix.**
- Add client settings (`ModConfig/modernarsenal-client.json`): `FlashMaxOpacity` (default 0.95) and `ReducedFlash` (use a 60 % grey with a slow fade instead of pure white).
- Clamp `peak = Math.Min(peak, cfg.FlashMaxOpacity)`.
- Also add a short "flashed" vignette for intensity < 0.3 rather than a faint full-screen wash.

### U9 (LOW) No feedback when explosions do not damage blocks
With `ExplosionsDestroyBlocks = false` (the default), or when B2's claim check refuses, nothing tells the thrower.
**Fix.**
- Add a tooltip line from the synced config: "Block damage: off on this server" / "on (not in claims)".
- When a claim refuses, send the owner one ingame error per 10 s: `sp.SendIngameError("ma-noblast", Lang.Get("modernarsenal:explosion-claim-blocked"))`.

### U10 (LOW) "Clear spawned" has no confirmation and removes everyone's test entities
- `TestMenuServer.cs:257-270`: radius 0 means every loaded entity, from every player.

**Fix.**
- Default to the caller's own spawns (`AttrOwner == uid`) within 128 blocks.
- Shift-click clears all.
- Report "removed N (M of other players kept)".

### U11 (LOW) Remaining test-menu polish
- The creature spawn reply does not say when the spot fallback was used (see B8).
- Count, distance and mode are click-to-cycle with no preview. Right-click to cycle backwards would help.
- The status line is not cleared when you switch tabs, so old messages look like new results.

---

## Verified OK (no finding)

- **Bench: no duplication found.**
  - Shift-click in and out uses `GetSuitability` → `CanHold`. An occupied mirror slot is never a merge target because `CanTakeFrom` requires `Empty`.
  - Flipping (mouse, and number keys while hovering) goes through `TryFlipWith` → `OnItemSlotModified` on both slots, so the gun tree is updated.
  - Q-drop from a hovered mirror slot removes the attachment from the gun.
  - Removing or swapping the gun re-syncs the mirrors (the gun keeps its attachments).
  - `DropAll` skips the mirrors.
  - With two players on the same bench, the server serialises the packets, so whoever is second acts on the current state.
  - The extended-magazine surplus is returned only on the server. `Actor` is null only for moves that come through the player-inventory packet path, and then the rounds drop at the bench.
  - Repair requires the bench to be open (fixed in review 1).
- **Creature-mode persistence.** `Entity.Attributes` is written in `ToBytes(forClient:false)` and read back in `FromBytes(!isSync)`. `OnEntityLoaded` re-tracks, hooks attach lazily, and the non-persistent walkspeed stat is re-applied. Vanilla creatures in the list use the non-`-r` tasks (`seekentity`, `meleeattack`, `throwatentity`, `turretmode`, `stayinrange`), so `IsAttackTask` matches them. `targetablePlayerMode` rejects players who are not `Playing`, so Aggressive never chases a joining or offline owner.
- **God mode.** `onDamaged` delegates run after `TurnIntoDoTEffect`. DoT ticks re-enter `ReceiveDamage` and are zeroed, and healing passes through. Respawn keeps the same entity and the hook is re-bound idempotently.
- **Grenade death path.** `EntityPlayer.Die` cancels the hand use server-side before the inventory drop, which is deferred to `SendPlayerEntityDeaths`, so the live grenade drops at your feet. On a slot change the client sends the cancel before changing slot. `OnHeldInteractStop` after an in-hand explosion is guarded by `AttrPulled` (the server calls Stop when Step returns false).
- **Grenade bounce.** In 1.22 `OnCollided` fires only on the transition into contact (`!collidedBefore && Collided`), so the `MarkAllDirty` there is per bounce, not per tick.
- **EntityBlast radius 1 when block damage is off.** All EntityBlast resistances are ≥ 1.2 except Air, Fire and Meta, and the ray budget is ≤ 1.2, so nothing but fire is removed. `injureRadius 0` means the engine damages nobody.
- **Flashbang and dummy player loops.** Both skip players who are not `Playing` or have no entity. The test menu re-checks `gamemode` on every packet, and item and creature whitelists and parameter clamps are server-side.
- **Rocket.** The grace period, try/catch on the direct hit, one-shot detonation (`exploded` is set before damage, `Die` in a finally), the 6 s lifetime and the client loop-sound disposal on despawn are fine. In unloaded chunks the rocket halts and detonates at its lifetime.

## Cross-module notes (for the Firearms / Shared reviewer)

- Register every server tick listener with the `errorHandler` overload (`FirearmServer.cs:44`), and never use `RegisterCallback` without a try/catch inside the lambda (`FirearmServer.cs:174`, `FirearmClient.cs:507`, `FirearmEffects.cs:155`). The mechanism is explained at the top of this report.
- `FirearmServer.ResetPlayer` (`:566`) calls `AnimManager.StopAnimation` unguarded on the death and disconnect events. It is not per tick, but it is the same API that threw in the incident.
- `FirearmServer.cs:159` logs a failed `LaunchRocket` as `Error`. Use `Warning`, because Errors count towards the shutdown limit.
- U3 needs `MAItemFirearm.OnHeldInteractStart` to pass RMB through when the target block is a `MABlockGunsmithBench`.

---

## Fixes applied (other-modules fix agent)

Files: `Explosives/{Explosion,MAItemGrenade,MAEntityGrenade,Flashbang,FlashEffect,ExplosivesModule}.cs`, new `Explosives/GrenadeCookHud.cs`, `Gunsmith/{GuiDialogGunsmith,GunStatsText,MABEGunsmithBench,MABlockGunsmithBench}.cs`, `Debug/{CreatureModes,TestMenuServer,TestMenuPackets,MAEntityTargetDummy}.cs`, `Debug/Client/GuiDialogTestMenu.cs`, `entities/targetdummy.json`, `lang/en.json` (new keys appended/updated). `MAEntityRocket.cs`, `src/Config/**` untouched.

**Bugs**
- B1: `EngageNow` fills `Tm` from the entity's `EntityBehaviorTaskAI` when still null; `TryAggro` null-guards it.
- B2: `BlocksAllowed` checks every claim intersecting the blast cube (`destructionRadius * 1.2 + 1`) with `TestPlayerAccess`; non-player or offline cause is refused for any claim.
- B3: time needs `Privilege.time`, weather needs `Privilege.controlserver`, checked per action; commands run with the player's own privileges and role; client greys out the Day/Night/Weather buttons without them. New lang keys `testmenu-noperm-time/-weather`.
- B4: throw animation is client-only; the delayed stop is try/catch guarded; server-side call removed.
- B5: dummy `repulseagents` has `"movable": false` (client and server); explosion shove scales by `1 - KnockbackResistance`.
- B6: per-entity try/catch (one Warning per blast), players not in `Playing` state are skipped, both `Logger.Error` became Warning.
- B7: creature tick uses the `errorHandler` overload and iterates a snapshot.
- B8: spawn spot scans +-24 blocks nearest-first, needs 2 free non-liquid blocks above solid floor; no blind fallback: creatures are skipped and the reply says "no free spot".
- B9: join/respawn re-applies god mode only with `gamemode`; otherwise all cheat flags are cleared.
- B10: lives in `MAEntityRocket.cs` (DATA agent): add `&& e.IsInteractable` to the sweep filter (not done by me).
- B11: server stores `ma:grenadePulledAt`; a re-press resolves a stale cook first (explodes if the fuse ran out, else drops live); `PlayerDisconnect` drops/detonates a pulled grenade; `PlayerNowPlaying` clears a stale flag; comment corrected.
- B12: `SetupDialog` returns when the dialog is closed or `capi.World.Player` is null.
- B13: grenade tumble runs on the client only.

**Inconsistencies**: I1 documented here (Clear spawned only reaches loaded chunks). I2: tooltip reworded to "ringing in the ears" (JSON `ringing` key still unused). I3: infinite-ammo toggle now also keeps grenades. I4: with `EnableDurability=false` the bench hides the durability line, Repair only enables/works for jams and no longer consumes a kit for nothing. I5: dummy removal hint only with `gamemode`. I6: flash line of sight ignores glass, leaves and plants (`HasLineOfSight(..., seeThrough)`). I7: Passive vetoes any task whose type name starts with `AiTaskBellAlarm`. I8: NOT done, needs a Config field (see below).

**UX**
- U1/U2: status line now sits below the last element of each tab (single `Bottom()` layout source), width shrinks to the window (480..640), cell heights shrink down to 70% so the tallest tab fits at GUI scale 1.5-2, creature list is 6 columns. No scrolling: below roughly 1280x720 at scale 2 it can still overflow.
- U3: bench has `GetPlacedBlockInteractionHelp` (open, and "while holding a firearm or grenade" with Shift); `MAItemGrenade` passes RMB through when aiming at the bench. Firearms still need the same pass-through (see below).
- U4/U5: stats panel is 255x270 (inner 590x300); slot labels use short names at font 11.
- U6: "Slots: ..." line lists the gun's supported slots; successful repair sends a "Gun repaired" info message.
- U7: `GrenadeCookHud`: fuse bar under the crosshair (green to red, blinking in the last second), fed by `OnHeldInteractStep`, self-hides 0.4 s after the last update. No tick sound (no asset).
- U8: client-only `ModConfig/modernarsenal-client.json` (`FlashClientConfig`: `FlashMaxOpacity` default 0.95, `ReducedFlash` grey and slower fade), read through a lazy getter inside `FlashEffect`. No Config change needed.
- U10: Clear spawned removes only your own (plus owner-less legacy) entities within 128 blocks; shift-click clears everyone's; reply reports kept entities. The dummy now records its owner.
- U11: status cleared on tab switch; shift-click on Count/Distance/Mode cycles backwards; spawn reply reports skipped spots.
- U9 (explosion/claim feedback tooltip) not done.

**For other agents / lead**
- Config agent: add `public bool EnableTestMenu = true;` (I8). Then `ModernArsenalSystem`/`TestMenuModule.StartServerSide` should skip the module and `/arsenal menu` when false.
- Firearms agent: `MAItemFirearm.OnHeldInteractStart` should return NotHandled (no ADS) when `blockSel?.Block is MABlockGunsmithBench`; `FirearmServer.OnTick` should use the `errorHandler` overload.
- Rocket (DATA agent): B10 `IsInteractable` filter.
