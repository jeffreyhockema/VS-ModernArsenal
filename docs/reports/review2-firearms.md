# Modern Arsenal: Firearms deep review #2 (read-only)

**Scope.** This review covers:
- `ModernArsenal/src/Firearms/**`: Server, Client (including ViewModel/), Ballistics, Net and the item classes;
- `src/Shared/**` and `src/Config/**`;
- how that code consumes `config/viewmodel.json`, `config/mountpoints/*.json` and `itemtypes/gun/*.json`.

**Method.**
- I read every file in scope.
- I verified API semantics by decompiling `VintagestoryLib.dll` and `VintagestoryAPI.dll` with ilspycmd, plus `docs/reference/`. The types checked were:
  - client loop: `ClientEventManager.TriggerRenderStage`, `EventManager.TriggerGameTick`, `ClientMain.MainGameLoop`, `ScreenManager.Render`;
  - server: `ServerMain.ProcessMain` (packet loop), `ServerMain.HandleMoveKeyChange`, `ServerEventManager.Trigger*`;
  - animation: `PlayerAnimationManager`;
  - coordinates: `EntityPos` (`Y` / `InternalY` / `XYZ`), `Entity.IntersectsRay`;
  - rendering: `RenderAPIGame.RenderLine`, `IRenderAPI`;
  - settings and input: `ClientMain.AddCameraShake`, `ClientSettings` (viewBobbing, cameraShakeStrength), `HotkeyManager` / `HotKey.FallbackDidPress`, `SystemRenderAim`, `SystemRenderPlayerAimAcc`.
- I also checked the live logs in `%APPDATA%\VintagestoryData\Logs`:
  - the archived `2026-11-17_22_33_07/server-main.log` has the original `SetHoldAnimation` NRE storm (`PlayerAnimationManager.StartAnimation`, during "Delayed join").
  - `client-crash.log` shows that a vanilla client tick-listener NRE ends in "Critical error occurred". That is the same path our client ticks and renderers use.

**Line numbers** are relative to `ModernArsenal/src/`.

**Severity counts** (this report): **critical 0 · high 1 · medium 7 · low 24**
- Bugs: 1 high, 3 medium, 8 low.
- Inconsistencies: 7 low.
- UX: 3 medium, 5 low.
- Deferred-item proposals: 1 medium, 4 low.

**Previous fixes re-checked and OK.** These hold as implemented and are not re-reported:
- #1: side-correct dispose.
- #2: `ClearPath` eye→origin and origin→launch.
- #5: sneak+RMB returns NotHandled, and the client lets RMB through with Shift.
- #6: the bucket depth scales with the interval. Note that a too-tight bucket has a new side effect, see B4.
- #7: one candidate set per shot. I re-derived that the cylinder covers every pellet endpoint.
- #9: HUD guard.
- #13: own inventories only.
- #14: other players' lasers.
- #15 (part): `ResetRendererFailed`.
- The server delayed-join fix in `FirearmServer.OnTick` (`ConnectionState` guard plus per-player try/catch) is correct for the tick.

---

## 1. Bugs

### B1 [HIGH] The client has no exception guard anywhere, and every client-side exception is fatal to the game (the same class as the server incident, but with a worse outcome)
- **Verified.** `ClientEventManager.TriggerRenderStage` calls `Renderer.OnRenderFrame` with no try/catch. `EventManager.TriggerGameTick` (client tick listeners and `RegisterCallback`) has no try/catch either. Neither do `ClientMain.MainGameLoop`, `GuiScreenRunningGame.RenderToPrimary` or `ScreenManager.Render`. The exception reaches the crash reporter.
  - `client-crash.log` (10/4/2026) shows exactly this: a tick-listener NRE (vanilla `HudElementInteractionHelp`) ended in "Critical error occurred".
- **Where it can happen.** On the server, VS tolerated our per-tick errors until "too many errors". On the client, **the first exception kills the session**, and our unguarded per-frame, per-tick and per-packet entry points are:
  - `Firearms/Client/FirearmClient.cs:174-219` (`OnRenderFrame`, every frame), which includes:
    - **`UpdateHoldAnimation` :230-242 and `StopHoldAnimation` :244-249.** These are the *same* `PlayerAnimationManager.StartAnimation/StopAnimation` calls that threw NRE on the server during the delayed join. On the client, `StopAnimation` also dereferences `plrEntity.OtherAnimManager` (decompiled `PlayerAnimationManager.StopAnimation`, client branch).
    - `Equip`→`vmCfg.For`; see B2.
    - `DrawLasers` / `FireOne` (raytraces, particles).
  - `Client/ViewModel/ViewModelRenderer.cs:43-103`. A throw between `Set3DProjection` (:65) and `Reset3DProjection` (:102) also leaves the projection and cull state wrong.
  - `Client/LineFxRenderer.cs:59-84` and `Client/OverlayRenderer.cs:56-89`.
  - `OnHudTick` (`FirearmClient.cs:744-771`) and `RefreshOtherLasers` (`FirearmClient.Lasers.cs:21-36`): tick listeners.
  - Packet handlers `OnGunEvent` / `OnShotFx` / `OnHitConfirm` (`FirearmClient.cs:644-740`): main-thread tasks, also uncaught.
- **Scenario.** A player-model mod, or a moment in respawn, join or camera-mode switch where the local `AnimManager` / `OtherAnimManager` is not wired up, makes `StartAnimation`/`StopAnimation` throw once. The game crashes with "Critical error occurred in the following mod: modernarsenal". B2 is a second, data-driven trigger.
- **Fix.** Wrap every client entry point in a guard with throttled logging and a circuit breaker. On the client, never let an exception escape.
  ```csharp
  // Shared/ClientGuard.cs (client only)
  internal sealed class ClientGuard {
      private readonly ICoreClientAPI capi; private readonly string name; private int errors; private long lastLog;
      public bool Tripped => errors >= 50;
      public ClientGuard(ICoreClientAPI capi, string name) { this.capi = capi; this.name = name; }
      public void Run(Action a) {
          if (Tripped) return;
          try { a(); errors = 0; }
          catch (Exception e) {
              errors++;
              long now = capi.ElapsedMilliseconds;
              if (errors == 1 || now - lastLog > 10000) { lastLog = now; capi.Logger.Error("[ModernArsenal] {0} failed ({1}x): {2}", name, errors, e); }
              if (Tripped) capi.Logger.Error("[ModernArsenal] {0} disabled for this session after repeated errors.", name);
          }
      }
  }
  // FirearmClient
  private readonly ClientGuard frameGuard, hudGuard, laserGuard, netGuard;
  public void OnRenderFrame(float dt, EnumRenderStage stage) => frameGuard.Run(() => RenderFrameInner(dt));
  // on Tripped: call Teardown() once (restores FOV/sens/hands/stats) so a broken frame loop cannot leave settings changed
  private void UpdateHoldAnimation(IClientPlayer plr) {
      try { /* existing body */ }
      catch (Exception) { holdAnim = null; }   // same rule as FirearmServer.SetHoldAnimation: cosmetic, retried next frame
  }
  // ViewModelRenderer: try { ...draw... } finally { prog?.Stop(); rapi.GlEnableCullFace(); rapi.Reset3DProjection(); }
  // channel.SetMessageHandler<GunEventPacket>(p => netGuard.Run(() => OnGunEvent(p)));  (same for ShotFx / HitConfirm)
  ```
  `Teardown()` itself must use the same try/catch rule for each step. It already does this for `Ads.Reset`; add it to `StopHoldAnimation` and `fpHands.Restore`.

### B2 [MEDIUM] A type typo in `config/viewmodel.json` crashes the client when that gun is drawn
- **Where.** `Client/ViewModel/ViewModelConfig.cs:267-319`.
  - `For()` → `Apply()` / `Vec()` / `Pose()` use hard casts: `(float)a[0]`, `(string)p.Value`, `a.ToObject<string[]>()`. They run lazily, on first equip, from `FirearmClient.Equip` (`FirearmClient.cs:301`) inside the render frame, with no try/catch.
  - `Load()` (:201-219) only catches errors in the eagerly parsed parts (motion, clips). A bad clip key silently drops **the whole file** to defaults: no parts, no clips, no sights. The view model then looks broken with only a warning.
- **Scenario.**
  - The README tells users to paste `.mavm` output into `guns.<id>`. A hand edit such as `"hip": {"pos": [0.1, "-0.05", 0.4]}`, `"sight": [x, y]` with an object inside, or `"clips": {"cycle": 5}` throws `InvalidCastException`/`FormatException`/`ArgumentException`. Combined with B1, that is a client crash on selecting that gun.
  - `"motion": {"bobFreq": "fast"}` silently resets every view-model setting.
- **Fix.**
  1. Parse every category and gun eagerly in `Load` (fail at startup, with the key path in the log).
  2. Make `For()` total:
     ```csharp
     public VmGunConfig For(FirearmProps props) {
         string id = props?.GunId ?? "unknown";
         if (gunCache.TryGetValue(id, out var g)) return g;
         g = new VmGunConfig { GunId = id, Category = props?.Category ?? "rifle" };
         try { Apply(g, categories[g.Category] as JObject ?? categories["rifle"] as JObject ?? new JObject()); }
         catch (Exception e) { log?.Warning("[ModernArsenal] viewmodel.json categories.{0}: {1}", g.Category, e.Message); }
         try { Apply(g, guns[id] as JObject ?? new JObject()); }
         catch (Exception e) { log?.Warning("[ModernArsenal] viewmodel.json guns.{0}: {1}", id, e.Message); }
         return gunCache[id] = g;
     }
     ```
  3. Replace the casts with tolerant readers, e.g. `static float F(JToken t, float d) => t != null && (t.Type == JTokenType.Float || t.Type == JTokenType.Integer) ? (float)t : d;`.
  4. Parse each clip in its own try, so one bad clip only drops that clip.

### B3 [MEDIUM] Any exception inside the fire packet handler kicks the shooter on dedicated servers, and the handler calls into other mods' code
- **Verified.** In `ServerMain.ProcessMain`, a packet-handler exception on a dedicated server causes `DisconnectPlayer(client, "Threw an exception at the server", ...)`. In singleplayer it is logged with the full stack.
- **Where.** `FirearmServer.OnFirePacket` (`Firearms/Server/FirearmServer.cs:89-195`) runs foreign code:
  - `target.ReceiveDamage` and every entity behavior's `OnEntityReceiveDamage` (`Server/ShotResolver.cs:159`);
  - other mods' AI tasks through `AiTaskSeekEntity.IsTargetableEntity` / `Entity.Notify("seekEntity")` (`Server/NoiseAggro.cs:22-34`);
  - other mods' glass blocks through `BlockAccessor.BreakBlock` (`ShotResolver.cs:168-175`).
- **Scenario.**
  - A creature from a content mod whose damage behavior throws, for example on `DamageSource.SourceEntity` being an `EntityPlayer` without the expected attribute, disconnects the shooter on every shot at it.
  - The noise sweep (once per 0.5 s) also hits every creature in a 32–72 block radius. One bad entity anywhere nearby kicks anyone who fires.
- **Fix.** Isolate each foreign call, and never let the handler throw after the round has been consumed:
  ```csharp
  // ShotResolver damage loop
  foreach (Accum a in acc.Values) {
      try { /* build src, ReceiveDamage, outcome flags */ }
      catch (Exception e) { LogOnce(sapi, "damage:" + a.Entity.Code, e); }
  }
  // NoiseAggro.Alert
  foreach (Entity e in around) { try { /* existing body */ } catch (Exception) { /* skip this creature */ } }
  // glass
  try { world.BlockAccessor.BreakBlock(gp, player, 0f); } catch (Exception e) { LogOnce(...); }
  // OnFirePacket: wrap everything after "consume the round" in try/catch(Exception) { sapi.Logger.Error(...); }
  ```
  `LogOnce` should keep a `HashSet<string>` keyed by entity code or block code, so the log is not spammed.

### B4 [MEDIUM] The rate limiter rejects legitimate shots from slow guns under ordinary jitter ("ghost shots")
- **Where.** `Server/ShooterState.cs:47-53`: `maxCredit = 1 + min(1, 0.1/interval)`. Credit left after a shot at the cap is `e = min(1, 0.1/interval)`. The next shot is accepted only if it arrives at least `(1-e)·interval/1.15` after the previous one.
- **Tolerated early arrival** (when the previous packet was late):

  | Gun | Interval | Tolerated early arrival |
  |---|---|---|
  | Deagle | 0.30 s | **126 ms** |
  | SPAS-12 | 0.33 s | **130 ms** |
  | Barrett | 0.67 s | **174 ms** |
  | R870 | 0.86 s | **199 ms** |
  | M40A3 | 1.33 s | **261 ms** |

  The server also processes packets only once per server tick (`ServerMain.ProcessMain` packet loop), so a server stall of 150–250 ms (chunk generation, autosave, a busy tick) bunches two packets into one tick.
- **Scenario.** A player taps the SPAS-12 or Deagle at its full rate on a slightly laggy server.
  - The client already plays the flash, sound, tracer, recoil and predicted blood.
  - The server rejects the second packet: no damage, and the HUD ammo jumps back up.
  - It looks like the gun eats shots.
- **Fix.** Use a time-based jitter allowance instead of 0.1 s/interval. Keeping the depth below 2 still forbids same-tick double-taps:
  ```csharp
  public const double JitterSec = 0.25;
  double maxCredit = 1.0 + Math.Clamp(JitterSec / intervalSec, 0.1, 0.95);
  ```
  - This tolerates at least 217 ms of early arrival for every gun.
  - The sustained rate is unchanged (refill is still 1.15× the rpm).
  - The worst case is one slightly early follow-up shot after idling (M40A3: 0.94 s instead of 1.33 s, once).

### B5 [LOW] Outside dimension 0 (the 1.22 timeswitch dimension), every bullet hit is a headshot
- **Verified.** `Entity.IntersectsRay` tests the box at `Pos.InternalY`, and the ray is in internal coordinates (`EntityPos.XYZ` is InternalY-based). But `Ballistics/ShotTracer.cs:121` builds `HitPosition = hit - (Pos.X, Pos.Y, Pos.Z)` with the **dimension-local** `Pos.Y`, and `HitPoint` (:132) adds `Pos.Y` back.
- **Scenario.** In dimension *d* ≠ 0, `HitPosition.Y` is off by `d·32768`. `IsHeadshot` (:139-148) is then always true, and `DamageSource.HitPosition` is garbage. Guns are late game, which is exactly where the timeswitch content is.
- **Fix.** Use `e.Pos.InternalY` in `TraceEntity` (:121) and in `HitPoint` (:132).

### B6 [LOW] ReloadDone arrives before the stack sync, which causes a dry click and a phantom second reload when the trigger is held at reload end
- **Where.** `FirearmServer.TickReload` (:441-483) sends `ReloadDone` immediately. The new `ma:ammo` only arrives with the inventory slot sync, which `ServerSystemInventory` sends later in the tick. The code already works around this for `ShellLoaded` (`FirearmClient.cs:664-667`: "+1: this event usually arrives just before the stack sync").
- **Scenario.** The player holds LMB while a reload finishes, or clicks at the exact moment. `reloading=false` but `PredictedAmmo == 0`, so `HandleTrigger` (:394-404):
  1. plays the dry click;
  2. on a press edge, calls `TryStartReload` again;
  3. the server answers `ReloadCancel` (mag full), and the second reload clip starts and is aborted.
- **Fix.** Carry the authoritative count in the event and use it as a floor until the stack catches up:
  ```csharp
  // GunEventPacket: [ProtoMember(4)] public int AckSeq; [ProtoMember(5)] public int Ammo = -1;
  // server: SendEvent(player, GunEvent.ReloadDone) -> new GunEventPacket { ..., Ammo = GunStackUtil.GetAmmo(stack) }
  // client: private int ammoFloor = -1; private long ammoFloorUntil;
  //   on ReloadDone/ShellLoaded: ammoFloor = p.Ammo; ammoFloorUntil = now + 600;
  //   PredictedAmmo: int a = GetAmmo(stack); if (ammoFloor >= 0 && now < ammoFloorUntil && a < ammoFloor) a = ammoFloor; else ammoFloor = -1;
  ```

### B7 [LOW] Silent server refusals leave the client stuck in "RELOADING" / "CLEARING JAM" for up to the 2 s safety timeout
- **Where.**
  - `FirearmServer.StartReload` returns without an event on `st.Busy || IsBroken` (:340).
  - `StartUnjam` does the same on `st.Busy || !IsJammed` (:372).
  - `OnActionPacket` returns silently on `!sameSlot || !TryGetHeldGun` (:307).
  - The client has already set `reloading`/`unjamming`, started the clip and blocked firing (`FirearmClient.cs:542-551, 573-580`).
- **Scenario.** The player presses R right after the jam cleared, while the clip is blending out, or right after a slot scroll. The gun is unusable for `reloadTime + 2 s`.
- **Fix.** Answer every refusal: `SendEvent(player, GunEvent.ReloadCancel)` on each reload early-return, and a new `GunEvent.UnjamCancel` (handled like the `UnjamDone` timeout path) for unjam refusals.

### B8 [LOW] `ResetPlayer` is unguarded on death and disconnect, which leaves stale state for reconnects; tick errors are suppressed forever
- **Where.** `FirearmServer.cs:43`: `PlayerDisconnect += p => { ResetPlayer(...); states.Remove(...); }`. `ResetPlayer` (:560-574) calls `AnimManager.StopAnimation` with no try/catch. That is the API that threw during the delayed join, and on disconnect the entity is being torn down.
- **Scenario.**
  - If it throws, `ServerEventManager.Trigger` logs it and skips both the stat removal and `states.Remove`.
  - On reconnect the stale `ShooterState` says `AppliedHeldMod = -0.15` for a *fresh* entity, so `ApplyMoveStats` never re-applies the LMG, launcher, sniper or ADS walk-speed modifiers server-side.
  - Separately, `tickErrorLogged` (:402) is never cleared. After a player's first tick error, every later error for that UID is silent for the server's lifetime, including after a reconnect.
- **Fix.**
  ```csharp
  sapi.Event.PlayerDisconnect += p => { try { ResetPlayer(p, true); } catch (Exception e) { sapi.Logger.Warning(...); } finally { states.Remove(p.PlayerUID); tickErrorLogged.Remove(p.PlayerUID); } };
  // ResetPlayer: try { am?.StopAnimation(st.HoldAnim); } catch { } — then always remove stats and zero AppliedXxx
  ```

### B9 [LOW] Shell reloads drift slower than specified; reload and unjam identity is tracked by item type, not by stack
- **Drift.** `FirearmServer.cs:469`: `st.ReloadEndMs = now + ShellSeconds`, where `now` is the 50 ms tick time that is already ≥ the previous end. Each shell is up to 50 ms late, so an 8-shell SPAS reload is up to 0.4 s slower than spec and than the client's per-shell clip. Mag reloads and unjams also end up to 50 ms late.
  - **Fix:** `st.ReloadEndMs += (long)(st.ShellSeconds * 1000);`, and run the reload/unjam check in a 20 ms listener or from `OnFirePacket`.
- **Identity.**
  - `st.ReloadItemId = stack.Id` (:358, :419) is the *item type id*. Dragging another M4A1 into the active slot mid-reload completes the reload into the new gun, with the old gun's tactical or empty timing.
  - `Unjamming` checks only the slot (:424). Swapping in a different jammed gun mid-unjam clears that gun's jam in the remaining time.
  - **Fix:** at start, stamp a token, `stack.Attributes.SetInt("ma:op", st.OpToken = sapi.World.Rand.Next())`, and cancel when the held stack's token differs. Alternatively compare `slot.Itemstack` references; server stacks are stable unless moved.

### B10 [LOW] `EmptyLauncherMesh` is not rebuilt on ReloadTextures/ReloadShapes
- **Where.** `FirearmsModule.cs:39` only hooks `LeaveWorld`. `ViewModelMeshes` and the gunsmith `AttachmentRenderer` also listen to `ReloadTextures`/`ReloadShapes`.
- **Scenario.** After a texture-atlas reload (resource pack or graphics-setting change), the unloaded RPG-7 (GUI, third person, ground) keeps stale UVs until relog.
- **Fix.** `capi.Event.ReloadTextures += EmptyLauncherMesh.Dispose; capi.Event.ReloadShapes += EmptyLauncherMesh.Dispose;` and unhook them in `Dispose`.

### B11 [LOW] The client fire rate is capped by frame rate (low-end machines)
- **Where.** `FirearmClient.cs:392-413` fires at most one round per frame. `nextShotMs` re-bases to `now + interval` once it lags by 1.5 intervals.
- **Scenario.** At 12 fps, an 800 rpm M4A1 or M249 fires about 600 rpm. Below 10 fps every automatic gun is frame-limited.
- **Fix.** Fire up to 3 rounds per frame while `now >= nextShotMs` (still one packet per round, so the server's bucket is unchanged):
  ```csharp
  for (int k = 0; k < 3 && wantShot && now >= nextShotMs && now >= cycleUntilMs && now >= burstLockUntilMs && PredictedAmmo(now) > 0; k++) { FireOne(now); nextShotMs += interval; ... }
  ```

### B12 [LOW] File I/O on the render thread at every ADS start and stop, and every first-person equip
- **Where.**
  - `AdsController.cs:124` (`WriteRestoreFile` on every `Capture`) and `:134` (delete on every `Restore`).
  - `FpHandsHider.cs:45`/`:55` do the same per equip, F5 toggle or slot change.
- **Scenario.** On an HDD, or with antivirus real-time scanning, each RMB press stalls the frame by several milliseconds (a hitch exactly when aiming).
- **Fix.** Write the recovery file only when the base value differs from the one already on disk (cache it). Keep the file while the session runs and delete it in `Dispose` / `LeaveWorld`, or queue the write via `TyronThreadPool`/`Task.Run`. Recovery stays correct, because the file content (the user's real FOV, sensitivity and hands setting) does not change between aims.

---

## 2. Inconsistencies

### I1 [LOW] The view-model motion ignores the vanilla "View bobbing" setting
- **Verified.** `ClientSettings` has `viewBobbing` (bool), and camera shake is already scaled by `cameraShakeStrength` (`ClientMain.AddCameraShake`). But the mod's figure-8 bob, bob roll, breathing and landing dip ignore `viewBobbing`: `Client/ViewModel/ViewModelAnimator.cs:381-387`, `:307`.
- **Scenario.** A motion-sensitive player who turned bobbing off still gets a swinging gun.
- **Fix.** In `ComputePose`: `if (!capi.Settings.Bool["viewBobbing"]) { bobK = 0; }`, scale `land` the same way, and multiply `breathK` by 0.3. Sway is fine to keep, or scale it with a client option (U1).

### I2 [LOW] `HitConfirmPacket.Kill` is computed and sent but never used
- **Where.** `ShotResolver.cs:163`, `FirearmServer.cs:164`; the client `OnHitConfirm` (`FirearmClient.cs:696-703`) ignores it.
- **Fix.** Either show a kill marker (for example a larger X for 0.3 s plus a distinct sound) or drop the field.

### I3 [LOW] `GunOverrides` is case-sensitive, silently ignores unknown keys, and cannot reach several gameplay values
- **Where.** `Config/ArsenalConfig.cs:45-58`, `Shared/FirearmStats.cs:91-111`.
  - `"M4A1": {"Damage": 7}` or `"rpm "` is silently ignored.
  - There is no override for `cycleTime`, `pellets`, `burstCount`, `penetration`, `tacticalReloadMult`, `adsMoveSpeedMult` or `heldMoveSpeedMult`.
  - An `rpm` override on the M40A3 or R870 is silently capped by `cycleTime` (server interval = `max(60/rpm, cycleTime)`, `FirearmServer.cs:119-120`).
- **Fix.**
  - In `Sanitize()`, rebuild the dictionaries as `new Dictionary<string, Dictionary<string,float>>(StringComparer.OrdinalIgnoreCase)` (inner ones too), and log unknown gun ids and keys once at load.
  - Add the missing keys to `FirearmStats` (cycle time into `Stats`, so both sides use `stats.CycleTime`).
  - Log a note when `rpm` is below `60/cycleTime`.

### I4 [LOW] The jam chance still uses wear when durability is disabled
- **Where.** `Shared/GunStackUtil.cs:66-70`. With `EnableDurability = false`, no wear is applied and `IsBroken` is false, but `JamChance` still adds `0.06·wear²` from durability lost before the switch.
- **Fix.** `float wear = ArsenalConfig.Current.EnableDurability ? 1f - DurabilityFraction(stack) : 0f;`

### I5 [LOW] Duplicated and magic timing constants that should live in props or config
- **Duplicated:** `CycleSoundDelay = 0.3f` is in both `FirearmClient.cs:32` and `FirearmServer.cs:27`.
- **Not configurable:**
  - `UnjamMs = 1000` (`FirearmServer.cs:23`) is neither per gun nor scaled by `ReloadTimeMult`, although DESIGN says "1.0s" only as a default.
  - `BurstLockoutMs = 250` is client-only.
  - The bloom (0.25 / 0.05 / 4°/s / cap 2× hip), recoil recovery (60 % / 0.3 s / 110 ms), draw delay (180 ms) and trigger buffer (150 ms) are client constants.
- **Unused and misleading:** `FirearmProps.SecondsPerRound` (`Shared/FirearmProps.cs:132`) ignores the config `rpm` override and is unused, so it is an easy wrong pick.
- **Fix.**
  - Move these into `FirearmProps` (JSON-overridable per gun).
  - Reference one shared constant class from both sides.
  - Delete `FirearmProps.SecondsPerRound`.

### I6 [LOW] ADS zoom and the scope overlay work in third person (F5)
- **Where.** `FirearmClient.cs:207-212`. ADS, the FOV zoom and `overlay.ScopeAlpha` do not depend on `CameraMode`, while the view model, `HideHeldGun` and DESIGN tie the scope to the first-person sight.
- **Scenario.** In F5, holding RMB with a sniper blacks out the screen except a circle centred on the third-person camera (not the gun), at 6–8× zoom.
- **Fix.** `bool fpView = plr.CameraMode == EnumCameraMode.FirstPerson;`, then `overlay.ScopeAlpha = fpView && stats.ScopeOverlay ? ... : 0f;`. Optionally cap the zoom at about 1.3 in third person.

### I7 [LOW] The pump rack after an empty shell reload does not block firing, and the SPAS-12 inherits a pump rack
- **Where.**
  - `ViewModelAnimator.EndShells` plays `pumpRack` for 0.6 s after `ReloadDone`, but the client can fire immediately (`cycleUntilMs` is not set), so the gun fires mid-rack.
  - `viewmodel.json` `guns.spas12` overrides only `cycle: null`, so it still inherits the shotgun `pumpRack`. Its server action is "semi".
- **Fix.**
  - In `OnGunEvent ReloadDone` for `reloadSingle` started from empty: `cycleUntilMs = now + 600`. The server should use the same value: add 0.6 s to `LastShotMs`, or treat the rack as a cycle.
  - Set `"pumpRack": null` for the SPAS-12, or make the rack conditional on `props.IsPump`.

---

## 3. UX improvements

### U1 [MEDIUM] There are no client-side (per-player) settings at all
- **Current state.** Everything is either server config or the `viewmodel.json` asset. Editing the asset is lost on mod update and is a single-player-only workflow.
- **Fix.** Add `ModConfig/modernarsenal-client.json` (`capi.LoadModConfig<ArsenalClientConfig>` in `FirearmClient` constructor; write the defaults if it is missing) with:
  - `AdsSensitivityMult` (1.0) and `AdsSensitivityExponent` (1.0 → sens = base · mult / zoom^exp; see U5);
  - `AdsToggle` (false = hold), for accessibility, RSI and trackpads;
  - `ViewModelBobMult`, `ViewModelSwayMult` (1.0; also honour vanilla `viewBobbing`, I1);
  - `HitmarkerEnabled`, `HitmarkerVolume` (0.6), `HitmarkerScale`;
  - `HudAnchor` (RightBottom), `HudOffsetX/Y`, `HudScale` (see U3);
  - `KeepFpHands` (false → `hideFpHands` handling off, so off-hand torches and shields stay visible; see U8);
  - `ShowOtherPlayersTracers` / `MaxTracerDistance` (performance; see U7).
- **Caveat.** Do **not** add a client camera-recoil multiplier. Aim is client-authoritative (deferred #11), so a client-side recoil reduction is a PvP advantage. Recoil stays server-side (`RecoilMult`).

### U2 [MEDIUM] Firing while sprinting silently does nothing
- **Where.** `FirearmClient.cs:203, 373-379`. There is no click, no hint and no pose cue.
- **Scenario.** In VS the player sprints most of the time (and some players use a toggle-sprint mod). New players think the gun is broken. CoD's answer is "trigger pull ends the sprint".
- **Fix.** On a press edge while sprinting:
  - set `sprintBlockedUntil = now + 300` and show `capi.TriggerIngameError(this, "modernarsenal-sprint", Lang.Get("modernarsenal:err-sprinting"))` at most once every 5 s ("Stop sprinting to fire");
  - add "SPRINTING" to the HUD status while LMB is held.

  Optionally add a server option `AllowSprintFire` (with a hip-spread penalty) for servers that prefer run-and-gun.

### U3 [MEDIUM] HUD readability, placement and latency
- **Where.** `Client/HudAmmo.cs:22-48`, `FirearmClient.cs:744-771`.
- **Problems.**
  1. **Fixed position.** It is anchored bottom-right at −70 px with fixed sizes, so it collides with other bottom-right HUD mods and cannot be moved or scaled.
  2. **Lag.** It refreshes only every 100 ms, so the counter visibly lags automatic fire (800 rpm is 1.3 rounds per refresh).
  3. **Vague status text.** "NO AMMO" does not say which caliber is needed, and "JAMMED" does not say which key clears it.
  4. **No reload progress.**
  5. **Colour-only state.** Status is red text only (colour-blind players), on a semi-transparent panel.
- **Fix.**
  - Call `OnHudTick(0)` at the end of `FireOne` and `OnGunEvent`.
  - Change the lang strings: `hud-noammo` → "NO {0} AMMO" with `CaliberName(props.Caliber)`; `hud-jammed` → "JAMMED [{0}]" with the hotkey name; `hud-broken` → "BROKEN – repair at bench".
  - Add a thin progress bar (`AddDynamicCustomDraw`) driven by `(now - reloadStartMs) / reloadDurationMs`. For shells, use "3 / 8" plus a bar per shell.
  - Read the anchor, offset and scale from U1.
  - Prefix the state with a glyph (⚠ / ✖), so it does not rely on colour alone.

### U4 [LOW] The interaction help is static and partly wrong
- **Where.** `MAItemFirearm.cs:33-39, 104-107`. "Switch fire mode" shows on every gun, including single-mode pistols, snipers, shotguns, the M249 and the RPG. The help does not reflect state, and Shift+RMB is buried in the ADS text.
- **Fix.** Use `WorldInteraction.ShouldApply` (verified in VintagestoryAPI.xml) and `HotKeyCodes`:
  ```csharp
  new WorldInteraction { ActionLangCode = "modernarsenal:heldhelp-firemode", HotKeyCode = FirearmClient.HotkeyFireMode, MouseButton = EnumMouseButton.None,
      ShouldApply = (wi, bs, es) => Props.FireModes.Length > 1 },
  new WorldInteraction { ActionLangCode = "modernarsenal:heldhelp-unjam", HotKeyCode = FirearmClient.HotkeyReload, MouseButton = EnumMouseButton.None,
      ShouldApply = (wi, bs, es) => GunStackUtil.IsJammed(api.World.Player?.InventoryManager?.ActiveHotbarSlot?.Itemstack) },
  new WorldInteraction { ActionLangCode = "modernarsenal:heldhelp-use", HotKeyCodes = new[] { "shift" }, MouseButton = EnumMouseButton.Right,
      ShouldApply = (wi, bs, es) => bs != null || es != null },
  ```
  `ShouldApply` is called per frame, so keep it allocation-free and cache `Props`. Also add a "Broken: repair at a Gunsmith Bench" line with `ShouldApply = IsBroken`.

### U5 [LOW] ADS sensitivity and the crosshair
- **Sensitivity is too slow at high zoom.** `AdsController.cs:73` gives `sens = base/zoom`. At 8× that is 12.5 %: 50 → 6.
  - Integer rounding also bites at low base sensitivity (base 10 at 8× gives 1, a 25 % error).
  - **Fix:** `sens = Math.Max(1, (int)Math.Round(baseSens * cfg.AdsSensitivityMult / Math.Pow(CurrentZoom, cfg.AdsSensitivityExponent)))` (U1).
- **The vanilla crosshair stays drawn over iron sights and over the scope reticle.** Verified: `SystemRenderAim` renders at Ortho order 1.02, after our overlay at 0.9, and there is no API switch to hide it.
  - **Fix:** make the scope texture's centre reticle a gap where the vanilla dot sits. For iron sights, document it, or offer a client option to fade the view-model front post.

### U6 [LOW] Spread and bloom are invisible
- **Current state.** The crosshair never reflects movement, bloom or ADS. Hip-fire on a Barrett (9° and up to 34° moving) looks as accurate as an M4 in ADS.
- **Fix.** Draw four short ticks in `OverlayRenderer` at a radius of `tan(spreadDeg) / tan(fov/2) * (h/2)` px, using `CurrentSpread()` exposed from `FirearmClient`, and fade them out with `Ads.T`.
  - Vanilla's `SystemRenderPlayerAimAcc` (Ortho 0.98, reads `EntityPlayer.Attributes "aiming"/"aimingAccuracy"`) could be reused instead, but vanilla behaviors write those keys, so a custom draw is safer.

### U7 [LOW] Hit feedback and low-end performance
- **Hit feedback.**
  - A headshot differs only by colour (red vs white). Add a larger marker or a different sound pitch.
  - The hit-marker volume is fixed (0.6 / 0.9, `FirearmClient.cs:701-702`); see U1.
  - Predicted blood spawns on players when the server has PvP off, so it looks like a hit and nothing happens. Skip predicted blood on `EntityPlayer` targets and let `HitConfirm` add it.
- **Performance on low-end machines.** In addition to B11, B12 and #17:
  - The laser does a 48-block block trace, an entity lookup (radius 28) and a particle spawn **every frame** (`FirearmClient.Lasers.cs:38-77`). Throttle the trace to 30 Hz and cache the end point.
  - `OnShotFx` spawns casings, impact debris and blood for shooters up to `soundRange + 32` (160 blocks for snipers). Skip casings and impacts beyond about 48 blocks from the camera.
  - Client prediction traces the full 280-block Barrett range per shot. Cap the block trace at 160, as the entity trace already is.
  - `PredictedAmmo` allocates a closure every call, several times per frame (`FirearmClient.cs:361`). Replace it with a manual loop.

### U8 [LOW] Keybinds and FP hands
- **Keybinds.**
  - R and B are `CharacterControls` hotkeys whose handlers return true whenever a gun is held. That consumes the key for any other mod bound to R or B, which is common for other weapon and ranged mods.
  - Verified: `HotKey.FallbackDidPress` makes Ctrl+R and Shift+R also trigger reload. That is harmless and actually good while sprinting.
  - **Fix:** document this in the README. Return false (pass through) from `OnFireModeKey` on guns with a single mode, so B stays usable by other mods there.
- **Hidden off-hand items.** `hideFpHands` hides off-hand items (torch, shield, lantern) in first person while a gun is held. This is documented, but players notice it at night. Offer `KeepFpHands` (U1).

---

## 4. Deferred items from review.md: concrete proposals

### #10 [LOW] ADS restore vs. settings changed while aiming
- **Re-check.** Renderers get the real `dt` while paused (`GuiScreenRunningGame` → `MainGameLoop(dt)`; only `TriggerGameTick` is skipped), so ADS does lerp out in ≤ 0.32 s when a menu opens. The remaining risks are:
  - (a) the 0.3 s window;
  - (b) **another mod**, such as a zoom-key mod, or the settings GUI writing `fieldOfView`/`mouseSensivity` mid-ADS, which `Restore()` then overwrites.
- **Fix.** Drop ADS instantly when not in-world, and only undo our own write.
  ```csharp
  // FirearmClient.OnRenderFrame, right after computing inWorld:
  if (!inWorld && (Ads.T > 0f || Ads.Target)) {
      bool was = Ads.Target; Ads.Reset();
      if (was) channel.SendPacket(new GunActionPacket { Action = (int)GunAction.Ads, Value = 0, HotbarSlot = slotNum });
  }
  // AdsController: detect foreign writes while captured and give up ownership instead of fighting
  public bool Update(...) {
      ...
      if (captured && (capi.Settings.Int[FovKey] != lastFov || capi.Settings.Int[SensKey] != lastSens)) {
          capi.Logger.Notification("[ModernArsenal] FOV/sensitivity changed by something else while aiming; not restoring.");
          captured = false; lastFov = lastSens = -1; DeleteRestoreFile(); T = 0f; Target = false; return true;
      }
      ...
  }
  private void Restore() {
      if (!captured) return; captured = false;
      if (capi.Settings.Int[FovKey] == lastFov && lastFov != baseFov) capi.Settings.Int[FovKey] = baseFov;
      if (capi.Settings.Int[SensKey] == lastSens && lastSens != baseSens) capi.Settings.Int[SensKey] = baseSens;
      lastFov = lastSens = -1; DeleteRestoreFile();
  }
  ```
  Apply the same ownership rule to `FpHandsHider`: only reset `hideFpHands` if it is still `true` and we set it.

### #11 [MEDIUM] Server trust in spread, aim, sprint and burst
- **Correcting the original deferral reason.** The server *does* have the authoritative control state.
  - `ServerMain.HandleMoveKeyChange` applies every key change to `Entityplayer.Controls` (or the mount's controls).
  - It does so on the same ordered TCP stream as our mod-channel packets, so `Controls.Sprint`/`TriesToMove` at the time `OnFirePacket` runs matches the client's state when it fired.
  - `FirePacket.Ads` is sent and currently ignored.
- **Tier 1 (small, safe)**, in `OnFirePacket` after the rate check:
  ```csharp
  EntityControls ctl = ent.MountedOn == null ? ent.Controls : null;
  if (ctl != null && ctl.Sprint && ctl.TriesToMove) { Reject(GunEvent.ShotRejected); return; }   // DESIGN sprintCannotFire

  // burst lockout (ShooterState: int BurstShots; long BurstLastMs)
  if (props.ModeAt(GunStackUtil.GetModeIndex(stack)) == "burst") {
      double ivMs = interval * 1000;
      if (now - st.BurstLastMs > ivMs * 1.6) st.BurstShots = 0;
      if (st.BurstShots >= props.BurstCount) {
          if (now - st.BurstLastMs < ivMs + 250 * 0.75) { Reject(GunEvent.ShotRejected); return; }
          st.BurstShots = 0;
      }
      st.BurstShots++; st.BurstLastMs = now;
  }

  // real max cone around the mean (bloom cap is 2 x hip), instead of max(hip,ads)*3*moveMult+1
  double maxCone = stats.HipSpread * Math.Max(1f, props.MoveSpreadMult) + 2.0 * stats.HipSpread + 0.5;

  // shotguns: pellets must actually spread (defeats "all 8 pellets on one point")
  if (dirs.Length >= 4) {
      double ss = 0; foreach (Vec3d d in dirs) { double a = AimMath.AngleDeg(d, mean); ss += a * a; }
      double rms = Math.Sqrt(ss / dirs.Length), minRms = 0.35 * stats.AdsSpread / Math.Sqrt(2); // uniform disc: RMS = s/sqrt2
      if (rms < minRms) for (int i = 0; i < dirs.Length; i++) dirs[i] = AimMath.SampleCone(mean, stats.AdsSpread, sapi.World.Rand);
  }
  ```
- **Tier 2 (aim check that tolerates flicks).** Keep a ring buffer of the last 12 server looks (about 600 ms), filled in `TickPlayer`. Accept the client mean if it is within 25° of any sample, **or** lies on the arc between two consecutive samples (`Angle(a,m) + Angle(m,b) <= Angle(a,b) + 5°`, which covers fast flicks between position updates). Otherwise use `look`. This replaces `MaxAimLagDeg = 90` (`FirearmServer.cs:26, 141`).
- **Tier 3 (full).** Server-only RNG for the spread. The client sends its un-spread look direction plus its claimed ADS/movement state. The server checks those against `st.Ads` (and how long ADS has been held compared with `adsTime`), its own `Controls`, and a server-side bloom tracker (same 0.25 / 0.05 / 4°/s formula, from its own shot times). It then samples the pellets with `sapi.World.Rand`.
  - A client-known seed would not work: any predictable deviation can be pre-compensated.
  - Cost: the shooter's predicted tracers and impacts can differ from the real ones, by up to the cone. Show server-confirmed impacts via a small `ShotFxPacket` back to the shooter.
  - Do Tier 1 and Tier 2 now. Tier 3 only matters for competitive PvP servers.

### #12 [LOW] Each rejected fire packet resends the whole stack
- **Fix.** Ack the seq in the event, stop `MarkDirty` on rejects, and coalesce replies.
  ```csharp
  // GunEventPacket: [ProtoMember(4)] public int AckSeq; [ProtoMember(5)] public int Ammo = -1;   (also used by B6)
  // ShooterState: public int RejectSeq = -1; public GunEvent RejectEvent; public long LastRejectSentMs;
  bool Reject(GunEvent ev) {
      GunStackUtil.SetSeq(stack, p.Seq);          // no MarkDirty: the next real slot sync carries it anyway
      st.RejectSeq = p.Seq; st.RejectEvent = ev;
      if (ev != GunEvent.ShotRejected || now - st.LastRejectSentMs >= 100) FlushReject(player, st, stack, now);
      return false;
  }
  void FlushReject(IServerPlayer pl, ShooterState st, ItemStack stack, long now) {
      if (st.RejectSeq < 0) return;
      channel.SendPacket(new GunEventPacket { Event = (int)st.RejectEvent, HotbarSlot = pl.InventoryManager.ActiveHotbarSlotNumber,
                                              AckSeq = st.RejectSeq, Ammo = GunStackUtil.GetAmmo(stack) }, pl);
      st.RejectSeq = -1; st.LastRejectSentMs = now;
  }
  // OnTick/TickPlayer: if (st.RejectSeq >= 0 && holding) FlushReject(player, st, slot.Itemstack, now);   // trailing edge, <= 50 ms later
  // client OnGunEvent: case ShotRejected/Broken: pending.RemoveAll(x => x.seq <= p.AckSeq); if (p.Ammo >= 0) { ammoFloor = p.Ammo; ammoFloorUntil = now + 600; }
  ```
- **Result.** A spamming client gets at most one 12-byte event per 100 ms instead of one full slot sync per packet. Legitimate rejects still resync instantly.

### #15 [LOW] Per-side `ArsenalConfig` (and `ModernArsenalSystem.Instance`)
- **Problem.** In singleplayer, the client packet handler (`ArsenalConfig.cs:94-105`) overwrites the static that the server thread reads. A simple "reset in `StartClientSide`" would *clobber the server's loaded config* with defaults in singleplayer, because the server starts first. That is why it needs per-side storage.
- **Fix.** A thread-affinity accessor, with no call-site changes:
  ```csharp
  private static ArsenalConfig serverCfg = new ArsenalConfig(), clientCfg = new ArsenalConfig();
  private static volatile int clientThreadId = -1; private static volatile bool serverInProcess;
  public static ArsenalConfig Current =>
      Environment.CurrentManagedThreadId == clientThreadId || !serverInProcess ? clientCfg : serverCfg;
  // StartServerSide: serverInProcess = true; serverCfg = cfg.Sanitize();
  // StartClientSide: clientThreadId = Environment.CurrentManagedThreadId; clientCfg = new ArsenalConfig();   // no stale config from the last server
  // config packet:   clientCfg = received.Sanitize();
  // server Dispose:  serverInProcess = false;
  ```
  - Dedicated server: `clientThreadId` stays −1, so it reads `serverCfg`.
  - Multiplayer client: `serverInProcess` is false, so it reads `clientCfg` on every thread.
  - Singleplayer: the client main thread reads `clientCfg` and the server threads read `serverCfg`. Network handlers, renderers and ticks on the client are all main-thread.
  - `ModernArsenalSystem.Instance` (outside my scope, owned by integration) is unused: delete it, or split it into `ServerInstance`/`ClientInstance` set in `StartServerSide`/`StartClientSide`.

### #17 [LOW] `RenderLine` creates and deletes a GL mesh per segment per frame
- **Verified.** In `RenderAPIGame.RenderLine`, each call does `new MeshData`, `UploadMesh`, `Autocamera.Use`, a draw, `meshRef.Dispose()`.
- **Fix.** One preallocated dynamic line mesh in `LineFxRenderer`, refilled per frame and drawn once:
  ```csharp
  private const int MaxSeg = 256;
  private readonly MeshData mesh; private readonly MeshRef meshRef;
  public LineFxRenderer(ICoreClientAPI capi) {
      mesh = new MeshData(MaxSeg * 2, MaxSeg * 2, withNormals: false, withUv: false, withRgba: true, withFlags: false);
      mesh.SetMode(EnumDrawMode.Lines);
      for (int i = 0; i < MaxSeg * 2; i++) { mesh.AddVertexSkipTex(0, 0, 0, 0); mesh.AddIndex(i); }
      meshRef = capi.Render.UploadMesh(mesh);  ...
  }
  public void OnRenderFrame(float dt, EnumRenderStage stage) {
      timeSec += dt; Vec3d cam = capi.World.Player.Entity.CameraPos; int n = 0;
      // for each live tracer segment and laser: Put(ref n, a - cam, b - cam, color)  -> writes mesh.xyz[6n..6n+5], mesh.Rgba[8n..8n+7]
      if (n == 0) return;
      mesh.VerticesCount = n * 2; mesh.IndicesCount = n * 2;
      capi.Render.UpdateMesh(meshRef, mesh);
      IShaderProgram prog = capi.Render.GetEngineShader(EnumShaderProgram.Autocamera);
      prog.Use(); capi.Render.LineWidth = 2f; capi.Render.BindTexture2d(0);
      capi.Render.GlPushMatrix(); capi.Render.GlLoadMatrix(capi.Render.CameraMatrixOrigin);
      prog.UniformMatrix("projectionMatrix", capi.Render.CurrentProjectionMatrix);
      prog.UniformMatrix("modelViewMatrix", capi.Render.CurrentModelviewMatrix);
      capi.Render.RenderMesh(meshRef);
      capi.Render.GlPopMatrix(); prog.Stop();
      mesh.VerticesCount = mesh.IndicesCount = MaxSeg * 2;   // keep the upload size stable for UpdateMesh
  }
  // Dispose: meshRef?.Dispose();
  ```
  - All members are verified in `IRenderAPI`: `GetEngineShader`, `LineWidth`, `GlLoadMatrix(double[])`, `CameraMatrixOrigin`, `CurrentModelviewMatrix`, `UpdateMesh`, `RenderMesh(MeshRef)`, and `EnumShaderProgram.Autocamera = 23`.
  - Camera-relative floats are precise within the 280-block maximum range. Wrap it in the B1 guard, with try/finally around Push/Pop.
  - Raise `MaxTracers` to fit `MaxSeg`.

---

## 5. Notes for other reviewers (outside my scope, seen while reading)
- `client-main.log` (17.11 23:02:44): `[Fatal] Exception in async LoadSounds thread` with an NRE in `OggDecoder.OggToWav`. A malformed `.ogg` is being loaded, either ours or backroomsss. The sounds or data reviewer should decode-check every `sounds/**/*.ogg` (for example `ffmpeg -v error -i f.ogg -f null -`).
- `GlobalDamageMult` still does not apply to explosive blast damage (a documented choice, Explosives module).

---

## 6. Fixes applied (firearms fix agent)

Build: `ModernArsenal.csproj` Debug, separate output dir, 0 errors. Boot test: see the note at the end of this section.

### New shared helpers
- `Shared/SafeRun.cs`: `Guard(log, context, action, onTrip)`, `ErrorHandler(log, context)` (for `RegisterGameTickListener(action, errorHandler, ms)`), `Warn(log, key, msg, ex)`. Logs **Warning only**, throttled (first failure, then one per 10 s per context), and trips a per-context cut-off after 50 consecutive failures (the optional `onTrip` runs once, e.g. `Teardown`). `Reset/ResetAll` clear it on world join.
- `Shared/GunTiming.cs`: one definition of `CycleSoundDelay`, `UnjamMs`, `BurstLockoutMs`, `PumpRackMs`, `RateJitterSec` for both sides (I5, partial).

### Findings
| Finding | Change | Files |
|---|---|---|
| B1 (non-visual client entry points) | `OnRenderFrame` is now a guard around `RenderFrameInner` (trip calls `Teardown`, which restores FOV/sens/hands/stats); every `Teardown` step is independent; packet handlers (`OnGunEvent/OnHitConfirm/OnShotFx`), hotkey handlers (`GuardKey`), `OnInWorldAction`, the HUD and laser tick listeners (registered with the `errorHandler` overload), HUD creation in `LevelFinalize`, the casing `RegisterCallback`, and `MAItemFirearm.OnBeforeRender` steps 2-3 are all guarded. The renderer-failure log in `OnBeforeRender` is now a Warning. | `FirearmClient.cs`, `MAItemFirearm.cs`, `Shared/SafeRun.cs` |
| B3 | `OnFirePacket` / `OnActionPacket` are wrapped (no throw reaches VS, so no kick); per-entity try/catch around `ReceiveDamage`, per-block around `BreakBlock`, per-creature around the noise sweep, plus try/catch around Resolve / BroadcastFx / the cycle-sound callback. Logs are throttled Warnings keyed by entity code. | `FirearmServer.cs`, `ShotResolver.cs`, `NoiseAggro.cs` |
| B4 | Time-based jitter allowance: `maxCredit = 1 + clamp(0.25/interval, 0.1, 0.95)`. Guns with an interval of 120 ms or less get a depth of up to 3 so a low-fps client frame carrying several rounds is accepted (see B11). | `ShooterState.cs`, `GunTiming.cs` |
| B5 | `InternalY` in `TraceEntity` and `HitPoint`. | `ShotTracer.cs` |
| B6 | `GunEventPacket.Ammo` (member 5) is sent with ReloadDone/ShellLoaded/rejects. The client keeps an "ammo hint" that is valid until the stack sync arrives with a different count (max 600 ms), so there is no dry click or phantom reload. | `FirearmPackets.cs`, `FirearmServer.cs`, `FirearmClient.cs` |
| B7 | Refused Reload/Unjam answer with `ReloadCancel` / new `GunEvent.UnjamCancel` (also when the slot or held gun does not match, using the packet's slot). While a reload is already running the duplicate is ignored silently. | `FirearmServer.cs`, `FirearmClient.cs`, `FirearmPackets.cs` |
| B8 | `PlayerDisconnect` runs `ResetPlayer` in try/catch/finally (state removed and warn-throttle cleared even if it throws); `ResetPlayer` guards each `StopAnimation` and stat removal and also stops the aim animation; `tickErrorLogged` replaced by per-player throttled `SafeRun.Warn` that is reset on disconnect. The server tick is registered with `SafeRun.ErrorHandler`. | `FirearmServer.cs` |
| B9 | Shell deadlines advance with `+=` (resync after a stall over 500 ms). Reload/unjam identity is the stack **object** (`ReloadStack`/`UnjamStack`) instead of the item type id; a swapped stack cancels and notifies the client. The 20 ms listener for the end check was **not** added (mag reloads/unjams can still end up to 50 ms late). | `FirearmServer.cs`, `ShooterState.cs` |
| B10 | `EmptyLauncherMesh.Dispose` on `ReloadTextures`/`ReloadShapes`, unhooked in `Dispose`. | `FirearmsModule.cs` |
| B11 | Up to 3 rounds per frame for guns with an interval of 120 ms or less (one packet per round). Slow guns keep one round per frame, because the server limiter would reject a same-tick second shot. | `FirearmClient.cs` |
| B12 (ADS part) | The recovery file is written/deleted on a background task (latest wanted state wins, `FlushFile()` on dispose). | `AdsController.cs` |
| I2 | The kill flag now makes the hit-marker confirm sound louder (no new overlay art). | `FirearmClient.cs` |
| I4 | Jam chance ignores wear when durability is disabled. | `GunStackUtil.cs` |
| I5 (partial) | Shared timing constants (above); deleted the unused, misleading `FirearmProps.SecondsPerRound`. | `GunTiming.cs`, `FirearmProps.cs` |
| I6 | In third person the ADS zoom is capped at 1.3 and the scope overlay is off. | `FirearmClient.cs` |
| I7 (firing part) | After an empty shell reload of a pump gun the server blocks firing for 600 ms (150 ms tolerance) and the client blocks the same time. | `FirearmServer.cs`, `ShooterState.cs`, `FirearmClient.cs` |
| Cross-module notes | tick listener `errorHandler`; `RegisterCallback` lambdas guarded (`FirearmServer`, `FirearmClient`); `ResetPlayer` guarded; rocket launch failure is a Warning; `OnHeldInteractStart` and the client RMB hook let a plain right click through to `MABlockGunsmithBench`. | see above |
| #10 | ADS is dropped at once when not in-world (menu/pause; the server is told); `AdsController` gives up ownership if FOV/sensitivity were changed by something else while aiming, and `Restore` only undoes values we wrote. | `AdsController.cs`, `FirearmClient.cs` |
| #11 Tier 1 | Server rejects shots while sprinting and moving (not mounted); server burst lockout (`BurstCount` rounds, then interval + 100 ms); max cone is now `(max(hip*moveMult, ads) + 2*hip) * 1.25 + 0.5` instead of `3 * max(...) + 1`; shotgun pellets (4 or more) whose RMS angle is below `0.35 * ads / sqrt 2` are resampled with the server RNG. No aim-history check. | `FirearmServer.cs`, `ShooterState.cs` |
| #12 | Rejects no longer `MarkDirty` the stack: the seq travels as `AckSeq` in the event, `ShotRejected` replies are coalesced to one per 100 ms, and the trailing reject is flushed from the server tick. | `FirearmServer.cs`, `ShooterState.cs`, `FirearmClient.cs` |

### Skipped, with reasons
- **B2, #17, I1, FpHandsHider ownership rule (#10), B1 for ViewModelRenderer/LineFx/OverlayRenderer/FirearmEffects and hold-pose internals**: owned by the VISUAL agent. Note for #10: `FpHandsHider` should only reset `hideFpHands` if it is still true and was set by us. B12 for `FpHandsHider` (file write on every equip) is the same file.
- **#15 (per-side config)**: needs `ArsenalConfig.Current` in `src/Config` to become a property (thread/side picker as in section 4), and `StartServerSide`/`StartClientSide`/the packet handler to set `serverCfg`/`clientCfg`. `ModernArsenalSystem.Instance` is unused and can be deleted.
- **I3** (case-insensitive `GunOverrides`, unknown-key logging, the missing override keys): all in `Config/ArsenalConfig.cs` (`Sanitize`) and `FirearmStats.Compute`; needs the Config change. Per-gun JSON-overridable timings in I5 were not done either (they need `FirearmProps` JSON parsing plus data).
- **U1-U8**: out of scope (UX), no hooks were needed. U5's integer-rounding point is untouched.
- **Tier 2 / Tier 3 of #11**: not requested.
- **B9** 20 ms listener (see above).
- **Not verifiable without a running client**: the third-person zoom cap, the in-menu ADS drop and the foreign-write detection (the settings class does not clamp, read from `docs/reference/ClientSettings.cs`).

### Behaviour notes for reviewers
- The client rate for 3 rounds per frame relies on the relaxed limiter depth for fast guns; guns slower than 120 ms/round still reject a second packet within the same server tick (by design).
- The server sprint check uses `Controls.Sprint && TriesToMove` exactly like the client's own gate.
- Boot test (scratch dir, own zip from the fixf build): server reached "Dedicated Server now running", mod system started, no firearm warnings/errors. The only Errors were the data agent's `patches/traders.json` (missing survival tradelist files).
