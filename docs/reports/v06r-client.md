# v06r-client: client review fixes (branch v06r-client, from main @c8245da)

Verified versions of the findings were implemented (verify-V1/V2/V3). Hooks are marked `// v06r-client`.

## Per finding
| id | change | test / evidence |
|---|---|---|
| CLI-1 | `overlay.DotAlpha = 0; DotSpec = null` next to every `ScopeAlpha = 0` (Unequip, Teardown, no-gun branch) in `FirearmClient.cs` | traced; AutoShot not needed (visual state reset) |
| CLI-2 | `AdsController.Update`: on a foreign FOV/sensitivity write, each value is restored only while it still equals what we wrote (`ShouldRestore`) | `AdsRestoresOnlyTheValueThatStillHoldsOurWrite`, `AdsDoesNotRewriteAValueItNeverChanged` |
| CLI-3 | `FirearmEffects.MuzzleFlash` / `Casing` take an explicit `bool own` (true from `FireOne`, GL and lobbed fire, the cycle casing callbacks and the en-bloc casings; false from `OnShotFx`). It replaces the distance guesses (flash, flash pulse, near smoke, `NearOwnHidden`). No packet change: `ShotFxPacket` already carries `ShooterId` and is only ever sent to other players, so a received shot is never your own. | compile-time (the parameter is required at every call site) |
| CLI-4 | All own-player sound positions use `Pos.InternalY` (dry, unjam, fire mode, zero keys, bayonet, view-model component sounds, holster rustle). `HearingClient` distance and enclosure probe use InternalY; `EnclosureProbe` splits InternalY into dimension and local Y and sets the `BlockPos` dimension (rain-map early-out only in dim 0). Server `PlayRemote` calls (`FirearmServer.cs` 602/619/707, `.Actions.cs` 149/201) use `InternalY + 1.2`. | `InternalYSplitsIntoDimensionAndLocalY` |
| CLI-5 | `FpHandsHider`: recovery-file write/delete run on a worker (latest state wins, delete delayed 3 s so an autosave has persisted the restored setting first); no per-restore `Save(true)`. `Flush()` does the synchronous save and is called on LeaveWorld and in `FirearmClient.Dispose`. | by inspection; AutoShot ran clean (hands hide/restore on equip) |
| CLI-6 | `MuffleLowPass` = 0.06 (vanilla's value, so the shared EFX filter is the same whoever creates it); `EndMuffle` restores 0.06 when `IsEyesSubmerged()` else 1, not the stale saved value | by inspection |
| CLI-8 | `api = null` in `HearingClient.Reset` (after ending the muffle) and `ClientConfigUi.Dispose` | |
| CLI-11 | `GrenadeViewModel.Frame`: null entity returns after `Off()` | |
| CLI-12 | casing-landing callback wrapped in `SafeRun.Guard` | |
| CLI-13 | `SoftSmoke.Dispose` disposes the program; `LoadShader` disposes the previous one | |
| CLI-14 / UI-8 | `KeyConflicts`: zero keys added; pure `FindPure` also compares our keys pairwise (each pair once); holster key gets `keyconflict-holster`, own clashes `keyconflict-own` | `TwoOfOurKeysOnTheSameKeyClash`, `ModifiersDecideAClashAndUnboundKeysNeverClash`, `OurKeysIncludeTheZeroKeysAndTheHolsterKey` |
| CLI-15 | ammo-type key returns false when disabled / launcher gun | |
| CLI-7 | `TpAimFollow.Ensure` throttled to 4 Hz | |
| GORE-8 | `TargetFxPacket.Dim` (ProtoMember 14, appended; old peers read 0). `TargetUtil.SendFx(sapi, p, dim)` uses InternalY and `GoreSettings.Server.FxBroadcastRange`; `DecalNet` scorch uses the same range (was a fixed 128; targets 96); client resolves the block with the dimension and `TargetFx.Burst` adds the dimension offset to the particle Y. `BlockDestruction.FxRange` (128, explosives) was left alone. `GoreServer.Send` already used the dimension-aware `SquareDistanceTo`. | `TargetFxPacketCarriesTheDimensionAndDefaultsToZero` |

## UX: key tips once
- `Onboarding/TipsSystem.cs` no longer returns early in the minimal HUD: first gun, jam, no ammo, Gunsmith Bench, rusted gun and `.maconfig` tips are shown once each (7 s apart, per player UID, `.arsenal tips off` still silences them, `reset` shows them again). Only the grenade hint still needs `HudTextFull`.
- New `Onboarding/TipPolicy.cs` (pure; ids, minimal-HUD rule, text keys).
- First-gun tip (minimal HUD) is the new key `tip-firearm-start`: left click fires, right click aims, reload / fire mode / ammo type keys, holster key, ammo is crafted or bought, handbook pointer. The old `tip-firearm-short` is now unused (left in en.json and the translations).
- No-ammo tip names the caliber (`tip-noammo-gun`, uses `caliber-<code>`); unchanged `tip-jam`, `tip-bench`, `tip-rusted`, `tip-settings` are reused.
- Tests: `EveryImportantTipShowsInTheMinimalHud`, `EveryTipHasAnEnglishText`, `FirstGunTipNamesFireAimAmmoAndHolster`.
- AutoShot (lock taken, scratch data path, default minimal HUD, fresh tips file): the client log shows `Showing tip: firearm`, `jam`, `rusted` in that run and the tips file recorded all three. The vanilla discovery toast is transient and did not land in the captured frames, so the log and the tips file are the evidence. The HUD itself (ammo count, jam triangle) renders as before.

## New English keys (`docs/lang-keys-v06r-client.json`, need translation)
`tip-firearm-start`, `tip-noammo-gun`, `keyconflict-own`, `keyconflict-holster`. No existing English text changed meaning. lang-coverage fails only on these four keys.

## Checks
`tools/release.ps1 -Check`: all PASS except lang-coverage (the 4 new keys); the later steps were run by hand: `dotnet test` 485 passed, `build.ps1` ok, `boot-test -FailOnError` errors=0. `node tools/shapepreview/pistol-hands.js` ok. Handbook content unchanged, so no sweep.

## Proposed CHANGELOG lines
- Fixed: the red-dot reticle no longer stays on screen after switching away from an aimed gun.
- Fixed: when another mod changes the field of view while aiming, your mouse sensitivity (or FOV) is still restored.
- Fixed: a teammate firing next to you no longer flashes your own gun; their muzzle flash and smoke show.
- Fixed: reload, dry-fire and mode sounds, ear ringing, and target / scorch effects work in non-zero dimensions.
- Fixed: ear-ring muffle uses the same strength as the underwater effect and no longer leaves sounds muffled or unmuffled after a dive.
- Fixed: the ammo-type key passes through when it does nothing; key-conflict warnings now cover the zero keys and clashes between Modern Arsenal keys, with a proper message for the holster key.
- Improved: the important first-time tips (jam, no ammo, bench, rusted guns, settings) now also show once in the default minimal HUD; the first-gun tip explains fire, aim, ammo and holster.
- Smaller: no hitch when equipping a gun (hands setting file handled off-thread), third-person aim scan throttled, shader program and static references released on leaving a world.

## Not done / notes
- CLI-10, CLI-9, CLI-16 and the other UX suggestions were not in the list.
- The 40 mm dud, sprint and broken-gun messages (UX-3) were not part of this task.
