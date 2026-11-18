# Explosives report

## Done (all in `ModernArsenal/src/Explosives/`, compiles clean; only unrelated Gunsmith errors remained in the shared build)
- `ExplosivesModule`: registers `MAItemGrenade`, `MAEntityRocket`, `MAEntityGrenade`, channel `modernarsenal-explosives` (`FlashPacket`); client creates the `FlashEffect` renderer; Dispose cleans up.
- `ExplosivesApi.LaunchRocket(EntityAgent, Vec3d origin, Vec3d dir, float speed)` (signature kept). `speed` is blocks/s, converted to motion units (/60, clamped 5..120 b/s). Server spawn via `SpawnPriorityEntity`.
- `MAEntityRocket`: server sweeps a ray from last to current position every tick (avoids tunnelling), 200 ms shooter grace, 40 direct damage (`PiercingAttack`, CauseEntity = shooter, scaled by Global/PlayerDamageMult), then `Explosion.Do` (injure 5, dmg 30, destruction 3; overridable in rocket.json `attributes`: `directDamage, blastDamage, blastInjureRadius, blastDestructionRadius`). 6 s lifetime, `OnCollided` safety net. Client: smoke + fire particle trail, looping `rocket-loop` ILoadedSound (disposed in `OnEntityDespawn`), oriented along velocity.
- `Explosion.Do(world, pos, injureRadius, centerDamage, destructionRadius, shooter, projectile = null, soundPath = null)`: per-entity LOS (centre/head/feet samples), linear falloff, `Source = Explosion`, `Type = BluntAttack`, `CauseEntity = shooter`, `IgnoreInvFrames`, `ExplosionDamageMult`, extra knockback shove for non-players. Vanilla `CreateExplosion` with injureRadius 0 for visuals/sound: `RockBlast` + radius only if `ExplosionsDestroyBlocks` AND (for player shooters) land-claim `BuildOrBreak` is granted; otherwise `EntityBlast` radius 1 (breaks essentially nothing). Plus our `explosion*` sound (range 96).
- `MAItemGrenade`: RMB hold = pin (server plays pin sound, sets a "pulled" flag on the thrower), fuse starts at pull; release = throw, power = hold/`maxThrowCharge` (0.35..1.0 of max speed), `grenade-throw` sound, throw animation `throw`; hold past fuse = explodes in hand; slot change/drop/death with pin pulled = grenade dropped live at feet. Stack decremented server-side (not in creative). Tooltip + interaction help.
- `MAEntityGrenade`: tumbling, bounce with damping (0.45 horizontal reflect, 0.4 vertical, 0.7 friction, settles when weak), bounce sound (rate-limited), fuse (remaining time from the hand) kept in WatchedAttributes, detonates via `GrenadeProps.Detonate`.
- Frag = `Explosion.Do` with JSON radius/damage/destruction. Flash = `Flashbang.Detonate`: flashbang sound, white particle burst, per-player intensity = distance factor (1.0 -> 0.3 at 14 blocks) x facing factor (0.3 looking away .. 1.0 looking at it), LOS required, duration = flashDuration*(0.4+0.6*intensity) -> packet. Client: white Ortho overlay (hold 20 % then ease-out fade) and `tinnitus` at listener, volume scaled by intensity.
- Mob stun (when `FlashbangAffectsMobs`, within `stunRadius` 8, LOS): `TaskManager.StopTasks()`, `Controls.StopAllMovement()`, walkspeed stat -1, veto via `OnShouldExecuteTask` for `stunTime` s, then restored by a server callback. Not stunned: players.
- `GrenadeProps` parses `attributes.grenade` (data agent's schema). Item `throwSpeed` 0.9 is interpreted as `0.9 * 0.4` motion units (~21 blocks/s max).

## Not done / stubs
- Muffling of game sounds during a flash: no public API, skipped (only tinnitus).
- Fuse HUD while cooking: only the tooltip shows the fuse length (no live countdown).
- Rocket `Pitch` sign and shape nose orientation (+X nose assumed, yaw as vanilla projectiles) are unverified in-game.
- Throw animation `throw` has easeIn 999 / weight 20 in vanilla; look may be subtle.

## JSON changes needed (I changed none)
- None required. Optional: `entities/rocket.json` `"attributes"` may add `directDamage, blastDamage, blastInjureRadius, blastDestructionRadius`. rocket.json has no `textures` block: the shape must use only textures resolvable by itself (check in game). `despawn` behavior (20/30 s) is fine as a backstop.
- `itemtypes/grenade.json` sound paths are base names; code resolves to the exact file or `*` variants. `heldTpUseAnimation: interactstatic` is fine.
- `rpg7.json` `launchSpeed: 1.6` / `rocketGravity` are not read by me; core passes speed (b/s). Gravity is the entity's `gravityFactor` (0.1).

## Lang keys
`docs/lang-keys-explosives.json` (keys are WITHOUT domain, put them into `lang/en.json` as-is; code calls `Lang.Get("modernarsenal:<key>")`): grenade-info-fuse, grenade-info-flash, grenade-info-frag, grenade-info-hint, grenade-help-throw.

## In-game test checklist
1. Spawn rocket via RPG: flies straight with slight drop, smoke trail, hiss loop audible and stops at impact (no lingering sound after despawn).
2. Rocket hits ground / wall / mob / player (PvP off: no damage to other players; on: damage). Shooter ignored for first 0.2 s but self-damage by blast works.
3. 6 s lifetime explosion when shot into the sky.
4. Blocks intact by default; with `ExplosionsDestroyBlocks=true` craters (radius 3) and nothing inside a foreign land claim.
5. Explosion damage falls off linearly, is blocked by walls, `ExplosionDamageMult` scales it; mobs get knocked back.
6. Frag: RMB hold plays pin, release throws (tap = short weak lob, 0.5 s = full), bounces with sounds, settles, explodes at 3.5 s from the PIN (cooking shortens flight fuse). Hold 3.5 s: explodes in hand, only one grenade consumed, no second grenade thrown on release.
7. Switching hotbar slot with pin pulled drops a live grenade. Creative mode does not consume.
8. Flash: facing it = nearly full white for ~1 s then fade up to 4 s + tinnitus; facing away = weak; behind a wall = nothing; 14+ blocks = nothing. Multiplayer: only the affected players see it.
9. Mobs within 8 blocks freeze for 3 s and then resume normally; `FlashbangAffectsMobs=false` disables.
10. No log errors/spam; quitting to menu mid-flash leaves no overlay or sound.
