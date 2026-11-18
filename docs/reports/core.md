# CORE (firearms) report

Build: `dotnet build ModernArsenal/ModernArsenal.csproj -c Debug -p:BaseIntermediateOutputPath=obj/core/ -p:OutputPath=bin/core/` gives **0 errors, 0 warnings** for the whole project, including the other agents' current files. Nothing was installed into the game and nothing was run in game.

## Files (all owned by core)
- `Firearms/FirearmsModule.cs`: registers `MAItemFirearm`, `MAItemAmmo` and the `modernarsenal-fire` channel (5 message types), then creates `FirearmServer` / `FirearmClient`.
- `Firearms/MAItemFirearm.cs`: vanilla suppression, `OnBeforeRender` (AttachmentRenderer first, empty-launcher mesh, view model, hide-at-scope), tooltip, interaction help.
- `Firearms/MAItemAmmo.cs`: tooltip with caliber and "Used by".
- `Firearms/Net/FirearmPackets.cs`: `FirePacket`, `GunActionPacket` (Reload / Unjam / FireMode / Ads / CancelReload), `GunEventPacket` (ReloadStart / Done / Cancel, ShellLoaded, Jammed, UnjamStart / Done, ShotRejected, Broken), `HitConfirmPacket`, `ShotFxPacket`.
- `Firearms/Ballistics/AimMath.cs` (cone sampling, cone clamp, basis) and `ShotTracer.cs` (block pass with plant pass-through and glass rule, entity pass, headshot, falloff). Both sides use them.
- `Firearms/Server/FirearmServer.cs` (validation, shots, reload / unjam timers, mode, ADS and held walk speed, wear / jam, noise, FX broadcast), `ShotResolver.cs` (hitscan + damage), `NoiseAggro.cs`, `ShooterState.cs`.
- `Firearms/Client/FirearmClient.cs` (+ `.Lasers.cs`, `.DevCommand.cs`): the per-frame controller. The other client files are `AdsController.cs`, `RecoilController.cs`, `ViewModelAnimator.cs`, `FirearmEffects.cs`, `LineFxRenderer.cs` (tracers and lasers), `MountPoints.cs`, `HudAmmo.cs`, `OverlayRenderer.cs` (scope and hitmarker) and `EmptyLauncherMesh.cs`.
- Shared additions: `GunStackUtil.cs`, `AmmoUtil.cs` and `SoundUtil.cs`; `ArsenalAttr.Seq`; and new `FirearmProps` fields (see Contract changes).

## Features done
- **Input**: the frame loop runs in the `Before` render stage. Trigger and ADS come from the raw `InWorldMouseButton` state. Vanilla never starts a second held-use while one is running, and it resets when LMB and RMB are held together, so the `OnHeldAttack*` hooks can't drive auto fire while aiming.
  - Fire modes: auto; burst (BurstCount at the gun's rpm, then a 0.25 s lockout); semi with a 150 ms trigger buffer. The cadence is exact (`nextShot += interval`).
  - Firing is blocked while sprinting, during a magazine reload, while jammed, broken or unjamming, during the pump/bolt cycle, and for 180 ms after drawing the gun.
  - Firing interrupts a shell-by-shell reload.
  - Pulling the trigger on an empty gun gives a dry click and auto-reloads if you have ammo.
  - Hotkeys `modernarsenal-reload` (R: reload, or unjam when jammed) and `modernarsenal-firemode` (B) are rebindable `CharacterControls` hotkeys. Handlers only consume the key while a gun is held.
- **Vanilla suppression**: while a gun is held, `InWorldAction` swallows LMB (no block breaking, no creative instabreak, no melee). It also swallows RMB unless sneaking, so aiming at a chest or door doesn't use it; Shift+RMB still uses blocks and entities. As a fallback, `OnHeldAttack/Interact*` return `PreventDefault` and Step/Cancel return true, `OnBlockBreaking` returns the remaining resistance, and `GetHeldTpUseAnimation` / `GetHeldTpHitAnimation` return null.
- **Networking and authority**: the client sends its eye origin, the spread directions (one per pellet), a sequence number and the hotbar slot. The server checks:
  - the gun is held in that slot; the player isn't a spectator and is alive;
  - not broken, jammed, unjamming, or in a magazine reload (a shell reload is cancelled instead);
  - a token-bucket rate limit at rpm × 1.15 with 2 shots of credit; pump/bolt guns use `max(60/rpm, cycleTime)`;
  - ammo > 0;
  - the origin is within 1.5 blocks (plus a movement allowance) of the server eye, otherwise the server eye is used;
  - pellets are clamped to a cone around their mean, and a mean more than 90° from the server look is replaced by the server look.

  Every processed packet, rejected or not, writes `ma:seq` to the stack. The client shows `serverAmmo - unacknowledged shots`, so ammo prediction never drifts.
- **Hitscan (server)**:
  - Blocks are traced with a filter that only accepts blocks that have collision boxes, so grass, plants and liquids let bullets through.
  - Glass (`BlockMaterial.Glass`) breaks and lets the bullet continue when `BulletsBreakGlass` is on and the land claim grants BuildOrBreak; otherwise glass is solid. Glass is broken with `BreakBlock(pos, player, 0)`, which gives no drops.
  - Entities are traced up to the block hit, ignoring the shooter, dead entities and item entities.
  - Penetration: `penetration` extra entities at ×0.7 each.
  - Headshots use the top 20 % of the selection box or within 0.3 of the eye height.
  - Falloff is linear down to `minDamageMult`; players also take ×`PlayerDamageMult`.
  - Pellets are summed into **one** `ReceiveDamage` per entity: `Source = Player`, `SourceEntity = CauseEntity = shooter` (PvP and privileges apply), `PiercingAttack`, `DamageTier = 3`, `IgnoreInvFrames`.
  - A `HitConfirmPacket` (headshot / kill) goes back to the shooter.
- **Reload**: magazine reloads move `min(mag - loaded, available)` rounds when the timer ends; a tactical reload keeps the loaded rounds. Shell reloads load one shell per `reloadTime` and stop when full, out of shells, on firing (cancel) or on slot change. Ammo is taken by caliber from all of the player's inventories. Creative mode reloads without consuming ammo, and the HUD shows ∞. All timing is server-side; the client mirrors it through events, with safety timeouts for its visuals.
- **Cycle**: pump and bolt guns can't fire for `cycleTime` after a shot. The cycle sound and the casing come at +0.3 s, on both sides.
- **Durability and jams**:
  - Wear per shot costs `1/DurabilityMult`, with the fraction applied probabilistically, through `DamageItem(..., destroyOnZeroDurability: false)`.
  - Broken = 0 durability. A broken gun can't fire and shows BROKEN; it is never destroyed.
  - The jam roll follows the DESIGN formula. A jam sets `ma:jammed`, plays the jam sound for everyone and sends a `Jammed` event. R clears it in 1.0 s.
  - Respects `EnableDurability` and `EnableJamming`.
- **Noise**: `NoiseAggro` runs at most one sweep per shooter per 0.5 s within `NoiseRadius` (already ×suppressor and ×config). Each creature's `AiTaskSeekEntity.IsTargetableEntity` is checked, then `Notify("seekEntity", shooter)`.
- **RPG**: the server calls `ExplosivesApi.LaunchRocket(shooter, eye + dir*1.2, dir, LaunchSpeed /*blocks per second*/)`, which matches the explosives agent's implementation. The client spawns backblast smoke and a camera shake.
  - The warhead is hidden when the launcher is unloaded: a cached alternate mesh is built through `CompositeShape.IgnoreElements` = all `warhead*` element names. This works in GUI, ground and hand, and only applies when no attachment mesh is active.
- **Effects** (client particles only; other clients draw from `ShotFxPacket`, sent to players within the sound range + 32):
  - Emissive muzzle-flash quads plus smoke; suppressed guns get a smoke puff only.
  - Tracers: a 3.5-block streak travelling at 450 b/s, drawn with `IRenderAPI.RenderLine`, on every shot and every pellet.
  - Block-coloured impact debris (`SpawnCubeParticles`) plus dust; red blood cubes on entity hits.
  - Casings ejected to the right from the `eject` mount (red hulls for shotguns, none for the RPG), with a throttled `casing*` tinkle where they land.
  - Laser: a red beam plus a dot for the local player, and for other players within 64 blocks (checked every 500 ms).
  - Mount points are loaded once per gun from `config/mountpoints/<id>.json`. Shape points map to world space approximately: the first-person frame is 0.35 forward, 0.2 right and 0.2 down from the eye, and centres while aiming; there is also a third-person frame.
- **Sounds** (`SoundUtil`): plays `<path>` if `<path>.ogg` exists, else `<path>*` if `<path>1.ogg` exists, otherwise warns once. Results are cached and the check works on both sides.
  - The shooter plays its own sounds locally; the server plays with `dualCallByPlayer = shooter`.
  - Fire ranges by category: pistol 48, smg 64, rifle / shotgun / lmg / launcher 96, sniper 128; suppressed 16.
  - Also handled: dry fire, reload (once for magazines, per shell for shotguns), cycle, fire mode (local only), jam (everyone), unjam, a hitmarker tick heard only by the shooter, casings.
- **ADS**:
  - The FOV goes from the base value to `2·atan(tan(fov/2)/zoom)` through `capi.Settings.Int["fieldOfView"]`, with smoothstep over `adsTime`; it is only written when the integer changes.
  - Sensitivity is `base / zoom`.
  - The base values are captured once per aim and restored on release, slot change, death, LeaveWorld and Dispose. They are also written to `ModData/modernarsenal/ads-restore.json`, which is applied and deleted at the next start if the game crashed while zoomed.
  - Walk speed uses the `maads` stat on the client (instantly) and on the server (from the ADS packet).
  - Sniper zoom: `FirearmStats.Compute` already ignores the optic on `integralScope` guns, and an optic's `adsZoom` overrides the gun's otherwise.
  - The scope overlay fades in from 85 % to 100 % ADS, and the gun model is hidden above 90 % (`renderinfo.ModelRef = null` for the local first-person HandTp only).
- **Recoil and bloom**: each shot queues a pitch kick (×0.8 while aiming) and a random yaw. The kick is applied over about 0.1 s, changing `Pos.Pitch` and `capi.Input.MousePitch` together (clamped), and `MouseYaw` with `Pos.Yaw`. 60 % of the climb recovers over 0.3 s once firing stops. Bloom adds 0.25° at hip or 0.05° aimed, is capped at 2× hip spread and decays at 4°/s. Moving or airborne multiplies hip spread by `moveSpreadMult`.
- **View model**: procedural sight pose, kick (translation + rotation), reload/unjam dip and tilt, and cycle tilt, applied to a **clone** of `renderinfo.Transform` for the local first-person gun only.
- **HUD**: a bottom-right panel `loaded / reserve  MODE`, with a red status line for BROKEN, CLEARING JAM, JAMMED, RELOADING, `RELOAD [R]` (empty) or NO AMMO, updated every 100 ms and only when the text changes. The hitmarker flashes for 0.15 s at the crosshair, white for a hit and red for a headshot.
- **Tooltip**: type, caliber, JAMMED/BROKEN, loaded/mag, damage (× pellets), range and falloff, penetration, headshot multiplier, rpm, modes, reload (per shell), hip/ADS spread, recoil, zoom, suppressed, installed attachments. All values are effective (`FirearmStats.Compute`), and vanilla durability is shown above them.
- **Held move speed**: the `maheld` walkspeed stat is set while a gun is in the active slot (client on equip, server on a 50 ms tick, only when it changes) and removed when switching away, on death and on disconnect.
- **Config**: every `ArsenalConfig` field relevant to guns is used: damage, player damage, headshot (enable + mult), jamming, durability (enable + mult), noise (enable + radius mult), recoil, spread, reload time, glass breaking, and GunOverrides through `FirearmStats.Compute`.
- **Dev tool**: `.mavm [ads x y z [rx ry rz] | kick back rot | dip y roll]` live-tunes the held gun's first-person offsets in memory and prints the `viewModel` JSON.

## Stubbed or not done / limits
- **The first-person view-model offsets are guesses.** In 1.22 the FP gun is posed by the seraph hand animation plus `tpHandTransform`, and the axes of that frame can only be checked in game. The defaults are small (`adsY 0.06, adsZ 0.22, kickBack 0.06, kickRot 4, dipY -0.18, dipRoll 25`). Tune them with `.mavm` and paste the JSON into each gun's `attributes.firearm.viewModel`.
- The third-person aim animation is **off by default**. Vanilla `bowaim` also drives the FP arms and the ItemAnchor, which would twist the view model. It is opt-in per gun with `attributes.firearm.aimAnimation`; the server starts and stops it from the ADS packet.
- There is no dynamic muzzle light (no API); the flash uses emissive particles with `LightEmission`.
- Effect positions are approximate (a fixed eye-relative frame), not an exact match to the view model.
- Engine limits that aren't verified: very low FOV values (sniper 8× ≈ 9°) and how often the client settings file is rewritten while zooming.
- `ammoYieldMult` (DESIGN §8) isn't in ArsenalConfig and isn't implemented; recipes are static.
- The server doesn't re-check sprinting (the client blocks it; sprint state races the fire packets).

## Contract changes (all backward compatible)
- `ArsenalAttr.Seq = "ma:seq"`: a new stack int, written by the server on every processed shot.
- `FirearmProps`:
  - `Sounds.Firemode` (JSON `sounds.firemode`).
  - `LaunchSpeed` in blocks/s (JSON `launchSpeed`; values below 5 are treated as the old placeholder and become 32).
  - `SoundRange` (category default, JSON `soundRange`) and `SuppressedSoundRange` = 16.
  - `ViewModel` (JSON `viewModel`).
  - Helpers `NeedsCycle`, `IsPistol`, `EjectsCasings`.
- New Shared helpers others may use:
  - `GunStackUtil`: ammo, mode, jam, seq, `IsBroken`, `JamChance`.
  - `AmmoUtil`: `CaliberOf`, `CountAmmo`, `TakeAmmo`, `GiveAmmo` (server: gives rounds back and drops the rest).
  - `SoundUtil.Resolve/PlayAt`.
- `MAItemFirearm.AimAnimationOf(collectible)` (static), `FirearmClient.HotkeyReload/HotkeyFireMode`, and `FirearmServer.StatAds/StatHeld` (`"maads"`, `"maheld"`).
- I call `ExplosivesApi.LaunchRocket` with speed in **blocks per second**, as DESIGN §9b says and as the explosives agent implemented it.

## Lang keys
New keys are in `docs/lang-keys-firearms.json`. They are unprefixed like the data agent's keys; code calls `Lang.Get("modernarsenal:<key>")`.
`hotkey-reload, hotkey-firemode, heldhelp-fire, heldhelp-ads, heldhelp-reload, heldhelp-firemode, hud-reloading, hud-unjamming, hud-reload, hud-noammo, err-broken, err-noammo, tooltip-category, tooltip-caliber, tooltip-loaded, tooltip-damage, tooltip-damage-pellets, tooltip-launcher, tooltip-range, tooltip-penetration, tooltip-headshot, tooltip-rpm, tooltip-modes, tooltip-reload, tooltip-reload-shell, tooltip-spread, tooltip-recoil, tooltip-zoom, tooltip-suppressed, tooltip-jammed, tooltip-broken, tooltip-attachments, tooltip-noattachments, tooltip-attachment-line, tooltip-usedby, attach-slot-optic, attach-slot-muzzle, attach-slot-magazine, attach-slot-underbarrel, caliber-9mm, caliber-45acp, caliber-50ae, caliber-556, caliber-762x39, caliber-762x51, caliber-12ga, caliber-50bmg, caliber-rocket`.
I reuse these existing en.json keys: `hud-jammed, hud-broken, firemode-auto, firemode-burst, firemode-semi, gun-category-*`. The `attach-slot-*` keys have the same text in gunsmith's file, so either copy can be merged.

## Data-JSON fixes for integration
1. `gun/rpg7.json`: set `"launchSpeed": 32` (blocks per second; the code already treats 1.6 as 32). `rocketGravity` is unused; rocket drop comes from the entity's `gravityFactor`.
2. The `heldTpUseAnimation: "interactstatic"` on guns is ignored (code returns null) and can be removed. `fpHandTransform` is obsolete; `tpHandTransform` drives first and third person.
3. Optional per-gun `attributes.firearm` additions: `viewModel { adsX, adsY, adsZ, adsRotX, adsRotY, adsRotZ, kickBack, kickRot, dipY, dipRoll }` (from `.mavm`), `aimAnimation` (e.g. `"bowaim"`, only after checking it in game) and `soundRange`.
4. Merge `docs/lang-keys-firearms.json` into `lang/en.json`. The creative tab key `game:tabname-modernarsenal` fix is integration's job.

## In-game test checklist
1. **Input and suppression**: hold any gun. LMB never breaks blocks (survival and creative) and never melees. RMB aims at a chest or door without opening it; Shift+RMB opens it. R and B appear under Controls and can be rebound.
2. **Fire modes**: M4 auto at a steady 800 rpm. Press B and the HUD shows BURST: exactly 3 rounds per click, then a short lockout. SEMI: one round per click, and fast clicks buffer. Sprinting blocks fire; drawing a gun blocks fire for about 0.2 s.
3. **Ammo**: the HUD shows `30 / reserve AUTO` and the count drops instantly when firing. After relogging or a lag spike the count matches the server; it should never show more rounds than the server.
4. **Reload**:
   - Magazine: R plays the sound and dip; you can't fire for the reload time; the tactical reload keeps rounds; it only takes the right caliber.
   - R870 / SPAS: one shell at a time with a sound per shell; firing interrupts; it stops when full or out of shells.
   - Creative mode doesn't consume ammo and shows ∞.
   - An empty trigger pull gives a dry click and starts a reload.
5. **Pump / bolt**: R870 and M40A3 can't fire again until the cycle ends; the cycle sound plays and the casing ejects at about 0.3 s.
6. **Damage**:
   - 9mm kills a drifter in 2–3 body hits; headshots show a red hitmarker and do more damage; .50 BMG one-shots a bear.
   - All shotgun pellets on one target land in the same instant (no i-frame loss).
   - The Barrett passes through two mobs in a line.
   - PvP off: no damage to players. PvP on: damage, scaled by PlayerDamageMult.
7. **Blocks**: bullets pass through tall grass, flowers and water. Glass breaks (no drop) and the bullet continues; with `BulletsBreakGlass=false`, or inside someone else's claim, glass stops it.
8. **Durability and jams**: durability drops per shot; at 0 the gun shows BROKEN, can't fire, and isn't destroyed. AK-47 at low durability jams sometimes: jam sound, HUD JAMMED, R gives CLEARING JAM for 1 s, then it fires again. Disabling jamming or durability in the config disables them.
9. **ADS**:
   - The FOV zooms smoothly; releasing RMB restores the exact original FOV and sensitivity, as do switching slots, dying, leaving the world, and Alt+F4 mid-aim followed by a restart (look for the log line "Restored field of view").
   - Walking is slower while aiming, and other players see the slower speed.
   - M40A3 / Barrett show the scope overlay with black side bars, and the gun is hidden at full zoom.
   - An ACOG on an M4 gives 4×, and a sniper ignores optics.
10. **Recoil**: the camera kicks up with some sideways jitter, about 60 % returns after a burst, and no snapping. Hip-fire bloom grows during auto fire; aimed spread stays tight.
11. **Effects**: muzzle flash (none with a suppressor, smoke only), a tracer on every shot, block-coloured debris, blood on mobs, casings to the right with a tinkle, shotgun red hulls. A laser attachment shows a red beam with a dot on the crosshair target. A second client sees the flash, tracers, impacts and sounds of the first. The suppressor reduces the audible range to 16 blocks.
12. **RPG**: the warhead is visible when loaded and missing when empty (hand and hotbar). Firing launches the explosives rocket with backblast smoke and a camera shake; reloading takes a rocket item.
13. **Noise**: shots draw drifters and wolves from the noise radius (with world creatureHostility set to aggressive); a suppressed shot draws far fewer.
14. **Held speed**: LMG and RPG slow walking while held and stop slowing it on slot change.
15. **Tooltips**: gun stats change with attachments installed at the bench; the ammo tooltip lists the guns that use it.
16. **View model**: run `.mavm` with a gun held; tune `ads`, `kick` and `dip` so the sights centre, and copy the JSON into the item files.
17. **Logs**: no spam while firing; a missing sound logs one warning.
