# Modern Arsenal: code review (read-only)

Scope: `ModernArsenal/src/**` (Firearms, Explosives, Gunsmith, Shared, Config), checked against DESIGN.md (including §9b), API_NOTES.md, `docs/reference/*.cs`, and fresh decompiles of `VintagestoryAPI.dll` and `VintagestoryLib.dll` (EntityStats, EntityFloatStats, Entity.ToBytes, VAO, RenderAPIGame, LoadedSoundNative, JsonObject, InventoryBase, ServerSystemEntitySimulation).

Severity counts: **critical 0, high 2, medium 6, low 11**.

---

## HIGH

### 1. Server-side `Dispose` tears down client-only static GL caches (singleplayer thread race, GL calls from a thread with no context)
- `Gunsmith/GunsmithModule.cs:70-75`: `Dispose()` calls `AttachmentRenderer.Dispose()` unconditionally.
- `Firearms/FirearmsModule.cs:41-49`: `Dispose()` calls `EmptyLauncherMesh.Dispose()` unconditionally.
- `Explosives/ExplosivesModule.cs:33-39`: `Flashbang.Dispose()` (server-only data) also runs on the client.
- The caches: `AttachmentRenderer.cs:32-37,158-165` and `EmptyLauncherMesh.cs:17-18,60-65`. These are static `Dictionary`/`HashSet`, which are not thread-safe.

**Failure scenario.** In singleplayer the integrated server has its own `ModernArsenalSystem`, so its own `GunsmithModule` and `FirearmsModule`, and it disposes them on the **server thread** while the client keeps its own instances. All of these share the static caches. When the server disposes:
1. It walks `cache.Values` and calls `MultiTextureMeshRef.Dispose()`. That calls `VAO.Dispose()`, which runs `GL.DeleteBuffer` directly (verified in VintagestoryLib) on a thread with no GL context. The result is a GL error or a driver access violation.
2. It sets `Disposed = true`, so the client's later dispose skips those meshes and the GPU memory leaks.
3. It mutates the dictionary at the same time as the client render thread. The client can be in `ApplyToRender`/`Build` (cache insert) or in its own `LeaveWorld`→`AttachmentRenderer.Dispose`. You get `InvalidOperationException` or a corrupted dictionary.

`EmptyLauncherMesh` is not cleared on `LeaveWorld`, so the RPG's empty mesh is still alive when the server disposes. In the other direction, the client's `ExplosivesModule.Dispose` clears the server's `stunnedUntil` from the client thread.

**Fix.** Only the side that created the state should dispose it:
```csharp
// FirearmsModule
public void Dispose() {
    server?.Dispose(); server = null;
    if (client != null) { client.Dispose(); client = null; EmptyLauncherMesh.Dispose(); }
    SoundUtil.ClearCache(); // ConcurrentDictionary, safe
}
// GunsmithModule
public void Dispose() {
    if (clientApi == null) return;            // server instance: nothing client-side to free
    clientApi.Event.LeaveWorld -= AttachmentRenderer.Dispose;
    clientApi.Event.ReloadTextures -= AttachmentRenderer.Dispose;
    clientApi.Event.ReloadShapes -= AttachmentRenderer.Dispose;
    AttachmentRenderer.Dispose();
    foreach (var s in iconSurfaces.Values) s?.Dispose(); iconSurfaces.Clear();
}
// ExplosivesModule: private bool serverSide;  set in StartServerSide;  if (serverSide) Flashbang.Dispose();
```
Also call `EmptyLauncherMesh.Dispose` from a client `LeaveWorld` handler, so it is gone before the integrated server shuts down.

### 2. The client controls the ray origin within 1.5 blocks plus 6× motion: shots and rockets go through walls
- `Firearms/Server/FirearmServer.cs:116-125`: the origin is accepted if `DistanceTo(eye) <= 1.5 + |Motion|*6`.
- `FirearmServer.cs:145-150`: the rocket spawns at `origin + mean*1.2` with no check.

**Failure scenario.** A modified client stands against a 1-block wall or a closed door and sends an origin 1.4 blocks forward, on the far side. `ShotTracer.TraceBlocks` starts behind the wall, so the shooter hits players or mobs they cannot see, and is safe from return fire. While falling or riding, the allowance grows (motion 1.0 gives 7.5 blocks). For the RPG, a legitimate player hugging a wall can also launch the rocket from 1.2 blocks past the wall, so it explodes on the other side.

**Fix.** Keep the tolerance, but require a clear line from the server eye to the claimed origin, and from the origin to the launch point. Also cap the motion allowance:
```csharp
static bool ClearPath(IWorldAccessor w, Vec3d a, Vec3d b) {
    BlockSelection bs = null; EntitySelection es = null;
    w.RayTraceForSelection(a, b, ref bs, ref es, Explosion.SolidFilter(w), e => false);
    return bs == null;
}
double speedAllowance = Math.Min(ent.Pos.Motion.Length() * 6, 2.0);
if (!finite || origin.DistanceTo(eye) > OriginTolerance + speedAllowance || !ClearPath(sapi.World, eye, origin)) origin = eye;
...
Vec3d launch = origin.AddCopy(mean.X * 1.2, mean.Y * 1.2, mean.Z * 1.2);
if (!ClearPath(sapi.World, origin, launch)) launch = origin.Clone();
```

---

## MEDIUM

### 3. A shooter who has disconnected (or cannot be resolved) breaks blast damage and bypasses land claims
- `Explosives/MAEntityRocket.cs:62-70` (`ResolveShooter` falls back to the stale `firedBy`) and `:138-153` (`DirectHit`, no try/catch).
- `Explosives/MAEntityGrenade.cs:120-126`.
- `Explosives/Explosion.cs:50-57` (`BlocksAllowed`) and `:84-95`.

**Failure scenario.** A player throws a frag (3.5 s fuse) or fires an RPG, then logs off or times out. Their `EntityPlayer` object is still referenced, but `ep.Player` (`World.PlayerByUid`) is now null.
- **Damage throws.** Vanilla `EntityAgent.ShouldReceiveDamage` does `entityPlayer.Player.HasPrivilege("attackcreatures")` with no null check (verified at `docs/reference/EntityAgent.cs:517`), and `EntityPlayer.ShouldReceiveDamage` does the same when PvP is on. So every damage check throws `NullReferenceException`:
  - In `Explosion.DamageEntities` the exception is caught by the `try` in `Do`. The blast damages **nobody**, and the full stack is logged.
  - In `MAEntityRocket.DirectHit` it escapes `OnGameTick`. The server catches and logs it per tick (verified in `ServerSystemEntitySimulation`), the rocket keeps flying, and it later explodes harmlessly.
- **Claims bypass.** `BlocksAllowed` returns **true** when `ep.Player == null` or the shooter is null. The latter happens after a chunk reload, because `firedBy` is resolved by an entity id that is not stable across sessions. With `ExplosionsDestroyBlocks` on, a griefer can throw into a claim and disconnect, or rely on a saved in-flight grenade, and blocks are destroyed.

**Fix.**
1. Also store the thrower's `PlayerUID` in `WatchedAttributes` (`ma:firedByUid`).
2. When the shooter is an `EntityPlayer`, only treat it as resolved if `ep.Player is IServerPlayer sp && sp.ConnectionState == EnumClientState.Playing`. Otherwise set `CauseEntity = null` and apply PvP manually:
   ```csharp
   bool playerCaused = uid != null;
   if (target is EntityPlayer && playerCaused && cause == null && !sapi.Server.Config.AllowPvP) continue;
   ```
3. In `BlocksAllowed`, return `false` when a UID is known but the player is offline or null.
4. Wrap `DirectHit` in a try/catch, and set `exploded = true` before damaging.

### 4. The flashbang's player effect does not work: the overlay is only an outline and the ringing plays at world (0,0,0)
- `Explosives/FlashEffect.cs:90`: `capi.Render.RenderRectangle(...)`. This draws an **outline**: it renders `whiteRectangleRef = LineMeshUtil.GetRectangle(-1)`, a line mesh (verified in `RenderAPIBase`/`RenderAPIGame`; the XML doc says "Renders a rectangle outline"). `OverlayRenderer.cs:154` already documents this trap.
- `FlashEffect.cs:58-66`: `SoundParams` has no `Position` and `RelativePosition = false`. `LoadedSoundNative` then leaves the AL source at absolute (0,0,0) with source-relative off, so the tinnitus plays roughly 500k blocks away and is silent.

**Failure scenario.** Every flashbang produces a 1 px white border and no ringing.

**Fix.** Reuse the 1×1 white texture technique, and make the sound listener-relative:
```csharp
white ??= new LoadedTexture(capi, 0, 1, 1);
if (white.TextureId == 0) capi.Render.LoadOrUpdateTextureFromRgba(new[] { -1 }, false, 0, ref white);
capi.Render.Render2DTexture(white.TextureId, 0, 0, capi.Render.FrameWidth, capi.Render.FrameHeight, 200f, new Vec4f(1, 1, 1, a));
// sound
new SoundParams { Location = ..., Position = new Vec3f(), RelativePosition = true, ... }
```
Dispose `white` in `Dispose()`.

### 5. Sneak+RMB never opens doors, chests or traders while a gun is held (contradicts `FirearmClient.cs:541-544`)
- `Firearms/MAItemFirearm.cs:62-66`: `OnHeldInteractStart` always sets `PreventDefault`.

**Failure scenario.** With Shift held, vanilla (`SystemMouseInWorldInteractions`, block path) calls `TryBeginUseActiveSlotItem` **before** `TryBeginUseBlock` for blocks without `PlacedPriorityInteract`. Our `PreventDefault` makes that call return true, so the block or entity is never used. Without Shift, `OnInWorldAction` already blocks it. The result: with a gun in hand you cannot open doors or chests or talk to traders at all.

**Fix.**
```csharp
public override void OnHeldInteractStart(ItemSlot slot, EntityAgent byEntity, BlockSelection blockSel, EntitySelection entitySel, bool firstEvent, ref EnumHandHandling handling)
{
    if (byEntity.Controls.ShiftKey && (blockSel != null || entitySel != null)) return; // NotHandled -> vanilla uses the block/entity
    handling = EnumHandHandling.PreventDefault;
}
```

### 6. Rate limiter allows an instant double-tap on slow guns
- `Firearms/Server/ShooterState.cs:10-12,41-49` (`MaxCredit = 2` for every gun).
- `FirearmServer.cs:110-113`.

**Failure scenario.** After 2× the interval of idle time (M40A3: 2.7 s; R870: 1.7 s; Barrett: 1.3 s), the bucket holds 2 credits. A modified client sends 2 fire packets in the same tick. The M40A3 deals 2×24 instantly, bypassing the bolt cycle, and the R870 fires two 8-pellet blasts at once. A burst depth of 2 is only needed for high-rpm guns, where network jitter bunches packets.

**Fix.** Scale the bucket depth by the interval:
```csharp
public bool TryConsumeShot(long nowMs, double intervalSec) {
    intervalSec = Math.Max(0.001, intervalSec);
    double maxCredit = 1.0 + Math.Min(1.0, 0.1 / intervalSec); // 800 rpm -> 2, bolt/pump -> ~1.08
    double elapsed = Math.Max(0, (nowMs - CreditMs) / 1000.0);
    CreditMs = nowMs;
    Credit = Math.Min(maxCredit, Credit + elapsed / intervalSec * (1 + RateTolerance));
    if (Credit < 1.0) return false;
    Credit -= 1.0; return true;
}
```

### 7. The entity raytrace scans a cube of edge 2×range around the muzzle on every shot and every laser frame
- `Firearms/Ballistics/ShotTracer.cs:81-90` (`TraceEntity` → `RayTraceForSelection`). Vanilla gathers `GetEntitiesAround(ray.origin, len, len)` (API_NOTES §4, `GameMain.cs`) and runs the `IsShootable` filter on every entity in that cube.
- Callers: `Firearms/Server/ShotResolver.cs:71-96`, run once per pellet and once per penetration step; `FirearmClient.cs:406-414` (prediction, per pellet); `FirearmClient.Lasers.cs:69-75` (every frame while a laser is equipped).

**Failure scenario.**
- A Barrett shot in open terrain does 3 traces, each scanning every entity within ±280 blocks.
- An M249 at 800 rpm does about 13 scans per second of a ±110 cube per shooter.
- With several shooters near a busy base (item drops, animals) this is a measurable server tick cost.

**Fix.** Collect the candidates once per shot, then do cheap slab tests:
```csharp
Vec3d mid = origin.AddCopy(dir.X * maxDist * 0.5, dir.Y * maxDist * 0.5, dir.Z * maxDist * 0.5);
float r = (float)(maxDist * 0.5 + 3);
Entity[] cands = world.GetEntitiesAround(mid, r, r, e => IsShootable(e, shooterId));
// per pellet / penetration step: for each cand, Cuboidd box = e.SelectionBox.ToDouble().Translate(e.Pos.X, e.Pos.Y, e.Pos.Z);
// ray-AABB slab test -> nearest t in (0, maxDist) not in exclude; hit = origin + dir * t; HitPosition = hit - e.Pos
```
- Shotguns: compute the candidates once for all pellets, using the largest `maxDist`.
- Laser: use a 48-block segment midpoint search, or skip entities and stop at the block hit (the dot sitting on an entity is cosmetic).

### 8. Your own explosions never hurt you on PvP-off servers (and the in-hand cook-off has no penalty)
- `Explosives/Explosion.cs:84-95`: `CauseEntity = shooter` is also used when `e == shooter`.

**Failure scenario.** `EntityPlayer.ShouldReceiveDamage` (`docs/reference/EntityPlayer.cs:1250`) rejects damage when `CauseEntity is EntityPlayer` and `!AllowPvP`, or when the player lacks `attackplayers`. On PvE servers, and for players without that privilege, both a grenade cooked past its fuse (DESIGN: "explodes in hand if cooked too long") and a point-blank RPG are harmless to the thrower.

**Fix.**
```csharp
var src = new DamageSource {
    Source = EnumDamageSource.Explosion, Type = EnumDamageType.BluntAttack,
    SourceEntity = projectile,
    CauseEntity = e == shooter ? null : shooter,   // self-damage must not be filtered by PvP rules
    SourcePos = center.Clone(), ...
};
```

---

## LOW

### 9. `OnHudTick` can throw after leaving the world
`Firearms/Client/FirearmClient.cs:654-668`. `Teardown()` (`:134-143`) never clears `props`, so after `LeaveWorld` or death the 100 ms tick still runs with `props != null`. `plr = capi.World.Player; plr.WorldData` then throws a `NullReferenceException` once the player is gone.
**Fix:** `IClientPlayer plr = capi.World?.Player; if (plr?.Entity == null) return;` at the top, and in `LeaveWorld` call a full `Unequip()` (it clears `props`/`stack`).

### 10. ADS restore decays slowly when a GUI or pause menu opens, then overwrites what the user changed there
`Firearms/Client/AdsController.cs:53-84,127-135`; `FirearmClient.cs:169-177`. When the mouse is released or the game pauses, ADS only lerps out over `adsTime/1.4` (and not at all if the render `dt` is 0 while paused). `Restore()` then writes the captured `baseFov`/`baseSens`, so a FOV or sensitivity the player changed in the settings menu while zoomed is lost. This also matters for 0.4–0.45 s optics.
**Fix:** in `OnRenderFrame`, `if (!inWorld && (Ads.T > 0f || Ads.Target)) { Ads.Reset(); channel.SendPacket(new GunActionPacket { Action = (int)GunAction.Ads, Value = 0, HotbarSlot = slotNum }); }`. In `Restore()`, only write the base value back if the current setting still equals the last value we wrote (`capi.Settings.Int[FovKey] == lastFov`).

### 11. The server trusts the client's spread and aim almost completely; sprint and burst are not enforced
`Firearms/Server/FirearmServer.cs:127-134`.
- The pellet clamp is around the **client-chosen mean** and is about 20° wide (`max(hip,ads)*3*moveMult+1`).
- The mean may be up to 90° away from the server look.
- So a no-spread or aimbot client is unconstrained, and all 8 pellets can be stacked on one point.
- Sprint-cannot-fire (DESIGN §3) and the burst lockout are client-only.

**Fix (cheap):** clamp the mean to about 25° of the server look. Clamp each pellet to the gun's real maximum, `hip*moveMult + 2*hip + 0.5`. Reject shots when `ent.Controls.Sprint && ent.Controls.TriesToMove`.
**Fix (full):** derive the spread on the server from a per-equip seed and `seq` (`new Random(seed ^ seq)`) and send only the aim direction.

### 12. Each rejected fire packet resends the whole stack
`FirearmServer.cs:93-99` (`Reject` → `SetSeq` + `slot.MarkDirty()`). A client spamming fire packets above the rate limit makes the server send one inventory slot update per packet (bandwidth amplification).
**Fix:** on a rate-limit reject, skip the reply when the last reject was under 100 ms ago, and only `MarkDirty` when the seq actually advanced. Alternatively, carry the seq in the `GunEventPacket` and drop the `MarkDirty`.

### 13. Reloads pull ammo from any opened inventory
`Shared/AmmoUtil.cs:29-59`. `EntityPlayer.WalkInventory` walks **every opened inventory** (`InventoriesOrdered` + `HasOpened`; verified `EntityPlayer.cs:1328-1346`), including an open chest, the crafting grid and the mouse slot. If you start a reload, then open a chest within the reload time, rounds are taken from the chest. The HUD reserve count also includes it.
**Fix:** walk only the player's own hotbar and backpack:
```csharp
IPlayer p = (agent as EntityPlayer)?.Player;
foreach (string cls in new[] { GlobalConstants.HotBarInvClassName, GlobalConstants.BackpackInvClassName })
    foreach (ItemSlot s in p.InventoryManager.GetOwnInventory(cls)) { ... }
```

### 14. Other players' laser beams only render while you hold a gun yourself
`FirearmClient.cs:158-163`: the frame loop returns early when `props == null`, before `DrawLasers` at `:185`.
**Fix:** call the "other players" half of `DrawLasers` before the early return (move the local-laser part behind `stats != null`).

### 15. Static state leaks across sessions and sides
- **Config.** `Config/ArsenalConfig.cs:42`: `Current` keeps the previous world or server's config on the client until the new server's packet arrives. Client prediction and HUD (`IsBroken` via `EnableDurability`, spread, recoil, `BulletsBreakGlass`) use stale values. In SP the client thread also overwrites the static the server thread reads. The values are identical today, so this is benign, but it is a trap.
  - **Fix:** keep per-side instances (`ServerCurrent`/`ClientCurrent`, with `Current(IWorldAccessor w) => w.Side == Server ? ServerCurrent : ClientCurrent`). Reset `ClientCurrent = new ArsenalConfig()` in client `StartClientSide`.
- **Renderer kill switch.** `Firearms/MAItemFirearm.cs:23,102-110`: `rendererFailed` is static and never reset, so one exception disables attachment visuals for every later world in the process.
  - **Fix:** reset it in the `FirearmClient` constructor.
- **Mod system instance.** `ModernArsenalSystem.cs:29,45`: `Instance` is overwritten by whichever side calls `Start` last in SP, which makes `Instance.ServerApi`/`ClientApi` unreliable. It is unused today.
  - **Fix:** remove it, or make it per side.

### 16. Damage config multipliers are applied inconsistently
`Explosives/Explosion.cs:28,80-82`: blast damage uses only `ExplosionDamageMult`. `PlayerDamageMult` (DESIGN: "vs players") is not applied to blasts against players, although the rocket direct hit applies both it and `GlobalDamageMult`.
**Fix:** `if (e is EntityPlayer) dmg *= cfg.PlayerDamageMult;` in `DamageEntities`, and decide or document whether `GlobalDamageMult` covers explosives.

### 17. `RenderLine` creates and deletes a GL mesh for every tracer and laser segment every frame
`Firearms/Client/LineFxRenderer.cs:76-82,86-94`. Verified in `RenderAPIGame.RenderLine`: it runs `UploadMesh` and `Dispose` per call. With up to 96 tracers plus lasers in a firefight, that is hundreds of buffer creations per frame.
**Fix:** keep one `MeshData` with `EnumDrawMode.Lines` and a capacity of 2×N. Refill the vertices each frame and call `capi.Render.UpdateMesh`, then draw it once with the autocamera shader.

### 18. A live grenade syncs its watched attributes every server tick
`Explosives/MAEntityGrenade.cs:63-72`: the `Fuse` setter writes `WatchedAttributes` (marking it dirty) every tick, so a tree update goes to every nearby client 30 times per second per grenade.
**Fix:** keep the fuse in a private field. Write it to `WatchedAttributes` only in `ToBytes(forClient:false)`, or throttle the write to every 0.5 s, and read it back in `Initialize`/`FromBytes`.

### 19. The repair packet does not require the bench to be open
`Gunsmith/MABEGunsmithBench.cs:82-87`. Anyone within 8 blocks with Use access can trigger repairs and spend another player's kit.
**Fix:** `if (!player.InventoryManager.HasInventory(inventory)) return;`

---

## Verified OK
- **Networking.** All three channels and their message types are registered in `Start` on both sides; handlers are attached per side. Every packet has explicit `ProtoMember`s and a parameterless constructor. Empty arrays arriving as null are handled (`OnShotFx`, `ParseDirs`). Stale-slot fire and action packets are dropped by `HotbarSlot`, and `GunEventPacket`s are filtered by slot on the client.
- **Damage.** Bullets use `CauseEntity` = shooter, `Source = Player` and `IgnoreInvFrames`. Shotgun pellets are summed into one `ReceiveDamage` per entity. Penetration steps ×0.7 and is traced only up to the block hit. Falloff, the headshot rule (top 20% or eye ±0.3) and the `EnableHeadshots` gate match DESIGN.
- **Ammo authority.** Ammo is decremented only on the server. Magazine reloads take rounds at completion. A reload is cancelled on slot change, item change or not holding the gun. There is no dupe from dropping or moving the gun mid-reload, and shell-by-shell reloads are interrupted by firing on both sides. Creative ammo is infinite.
- **Durability and jams.** The wear cost is `1/DurabilityMult` (probabilistic). `DamageItem(..., destroyOnZeroDurability:false)` was verified to clamp at 0, and a gun at 0 is broken, not destroyed. The jam formula matches DESIGN §4. The fire mode index is validated server-side.
- **Walk speed stats.** These are additive codes using `Set`/`Remove` with no stacking. They are non-persistent, and `Entity.ToBytes(forClient:false)` strips non-persistent stats (verified), so nothing leaks into saves. They are removed on death, disconnect and slot change (server), and on Unequip/Teardown (client). The flashbang stun stat is removed by a callback and is not persisted.
- **FOV and sensitivity.** Restored on Unequip, death, `LeaveWorld` and `Dispose`, plus a crash-recovery file on the next start.
- **Rendering.** The view-model transform is cloned and never mutates the shared item transform. A null `ModelRef` is skipped by `EntityShapeRenderer.RenderItem` (verified). The attachment mesh cache is bounded, is keyed per gun code plus attachment combination, and is disposed on `LeaveWorld`, `ReloadTextures` and `ReloadShapes`.
- **Gunsmith (no dupes found).**
  - Attachment slots strictly mirror the gun's tree.
  - `DropAll` clears the mirrors before dropping.
  - Removing the gun clears the mirrors, and the gun keeps its attachments.
  - Swaps and reinstalls keep the item count constant.
  - Installs are revalidated server-side.
  - The extended-mag clamp and round return happen on the server only.
  - Hopper push/pull is disabled (the `GetAutoPullFromSlot` default is null, verified).
- **Grenades.** The stack is decremented only on the server and then `MarkDirty`. `AttrPulled` prevents double throws and cook-off-then-Stop. Cancel paths drop a live grenade at the player's feet.
- **Explosions.** Entity damage is done by our code with LOS samples and linear falloff, and vanilla `CreateExplosion` gets `injureRadius = 0`. Rocket speed is converted from blocks/s to motion units (/60).
- **Noise aggro.** Throttled to 0.5 s per shooter. `AiTaskSeekEntity.IsTargetableEntity` plus `Notify("seekEntity")` were verified in the reference code.
- **Particles and tick cost.** Per-shot effects are client-side only; the only server-side particles are one flashbang burst using stock `SimpleParticleProperties`. The server tick (50 ms), HUD (100 ms), other-laser scan (500 ms) and client stats refresh (250 ms) are cheap.
- **Exceptions.** An exception thrown from an entity's `OnGameTick` is caught and logged by the server (verified), so finding 3 does not crash the server.
- **Thread safety of shared caches.** `FirearmProps`, `AttachmentProps` (`ConditionalWeakTable`), `SoundUtil` and `GrenadeProps` (`ConcurrentDictionary`) are thread-safe and hold read-only data, so sharing them between the SP client and server threads is fine.

---

## Fixes applied

Build: `build.ps1` Release, 0 errors, 0 warnings. Headless boot test (`tools/merge/boot-test.ps1`): server reached "Dedicated Server now running", no modernarsenal errors or warnings.

| # | Change | Files |
|---|--------|-------|
| 1 | Each module disposes only the state of its own side: Gunsmith returns early on the server instance and unhooks its client events; Firearms frees `EmptyLauncherMesh` only if it owns a client (plus on client `LeaveWorld`); Explosives clears `Flashbang` only if it ran server-side. | `Gunsmith/GunsmithModule.cs`, `Firearms/FirearmsModule.cs`, `Explosives/ExplosivesModule.cs` |
| 2 | Server requires a clear path eye->origin (otherwise falls back to the server eye) and origin->rocket launch point (otherwise launches from the origin). Motion allowance capped at 2.0 blocks. | `Firearms/Server/FirearmServer.cs` |
| 3 | Owner UID stored in `ma:firedByUid` on rocket and grenade. A player owner resolves only while online (`Explosion.ResolveOnline`); otherwise `CauseEntity` is null, PvP is applied by hand for other players, and block destruction is refused. `DirectHit` is wrapped in try/catch. | `Explosives/Explosion.cs`, `MAEntityRocket.cs`, `MAEntityGrenade.cs`, `GrenadeProps.cs` |
| 4 | Flash overlay is a full-screen tinted 1x1 white texture via `Render2DTexture` (disposed); tinnitus is `RelativePosition = true`. | `Explosives/FlashEffect.cs` |
| 5 | Sneak + RMB on a block or entity returns NotHandled, so vanilla uses doors, chests, traders and the gunsmith bench. | `Firearms/MAItemFirearm.cs` |
| 6 | Token-bucket depth scales with the fire interval (about 1.08 for bolt/pump, 2 for fast guns). | `Firearms/Server/ShooterState.cs` |
| 7 | New `ShotTracer.Candidates` (cylinder around the segment midpoint from the chunk-partitioned lookup) computed once per shot (all pellets and penetration steps); `TraceEntity` runs per-candidate `IntersectsRay` (same engine test and selection result as vanilla). Client prediction does the same, capped at 160 blocks. The laser uses a per-ray midpoint search (48 blocks). | `Firearms/Ballistics/ShotTracer.cs`, `Server/ShotResolver.cs`, `Client/FirearmClient.cs` |
| 8 | Own blasts and rockets no longer set `CauseEntity` on the owner, so they always hurt the owner. PvP governs only other players. | `Explosives/Explosion.cs`, `MAEntityRocket.cs` |
| 9 | `OnHudTick` null-guards the player. | `Firearms/Client/FirearmClient.cs` |
| 13 | Ammo count and take walk only the player's own hotbar and backpack. | `Shared/AmmoUtil.cs` |
| 14 | Other players' lasers draw even when you hold no gun. | `FirearmClient.cs`, `FirearmClient.Lasers.cs` |
| 15 (part) | `rendererFailed` reset when a client session starts. | `MAItemFirearm.cs`, `FirearmClient.cs` |
| 16 | `PlayerDamageMult` applied to blast damage on players. | `Explosives/Explosion.cs` |
| 18 | Grenade fuse kept in a field; written to `WatchedAttributes` only in `ToBytes(forClient:false)`. | `Explosives/MAEntityGrenade.cs` |
| 19 | Repair requires `HasInventory(inventory)` (bench open for that player). | `Gunsmith/MABEGunsmithBench.cs` |

### Deferred
- **10** (ADS restore vs settings changed in a menu): needs in-game testing of the FOV/sensitivity capture logic; risk of regressions for a rare case.
- **11** (spread/sprint/burst trust): sprint/burst enforcement needs server-side control state that is not reliably synced; the full fix (server-derived spread) is a protocol change. Origin and rate are now constrained; aim stays trusted.
- **12** (reject resend amplification): changing the seq-ack protocol is not small or safe; the rate-limit reject cost is bounded by packet rate.
- **15** (per-side `ArsenalConfig` and `Instance`): the values are identical on both sides today; a refactor touching every call site.
- **17** (`RenderLine` per-frame mesh): a rendering refactor, should be verified visually in game.
- GlobalDamageMult is not applied to explosives (only `ExplosionDamageMult` and `PlayerDamageMult`); documented choice, not changed.
