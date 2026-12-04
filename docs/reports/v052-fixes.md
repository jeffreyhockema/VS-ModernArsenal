# v052-fixes: confirmed review bugs (2026-12-03)

Branch v052-fixes, cut from v051-integration 17aa1da. Seven bugs from the code review of the "cooler" wave.

1. Draw pose stuck for observers: HolsterServer.DrawPose now starts the pose through `HolsterHooks.DrawPoseStart` (set by FirearmServer to `StartDrawPose`), which records it in `ShooterState.HoldAnim` / `PoseSpeed` via SetHoldAnimation. OnSlotChanged now stops the recorded pose (`StopPose`; ResetPlayer already did), so draw and stab poses cannot outlive a slot change or death.
2. `StabUntilMs = -100000` in OnSlotChanged and ResetPlayer.
3. Bipod sprint: the server requires `!(Sprint && TriesToMove)` like the client.
4. Bipod and crouch no longer stack: `BipodRules.Steady(crouch, bipodBlend)` = the smaller factor. Used for client spread (the bloom keeps the bipod factor as before), sway and breathing (ViewModelAnimator steadyK). Crouched on the ground: spread 0.7, sway 0.3, same as a ledge. The server only uses the crouch factor for the shotgun plausibility floor, which has no bipod term, so nothing to change there. README, DESIGN and the CHANGELOG pre.3 bipod line updated.
5. BipodProbe.Clear adds `dim * 32768` to both ray endpoints (InternalY convention, as EnclosureProbe).
6. `BipodVisuals.Clear` is a Teardown step (runs on LeaveWorld and death).
7. `ServerDrawPose` ends at `end - ServerToleranceMs`, same as ServerDrawing, so a late thrust shows the stab.

Tests (V052FixesTests, V052GapsTests updated): Steady (folded, deployed ground = ledge values, continuity), ServerDrawPose tolerance. Not unit-tested (need the live game): items 1, 2, 3, 5, 6 (server and client wiring, world raycast).

In game (one AutoShot round, `tools/shapepreview/autoshot/v052-fixes-run.ps1`; new harness key `standSprint` holds the sprint key while standing): M249 crouched behind a one-block wall deployed once ("bipod deploy (Ground ...)") and the log shows no fold/deploy flicker while the sprint key was held standing still. The two-client draw-then-switch check was not run (AutoShotRunner.Mp.cs not exercised).

Lead review note: the first commit (9eb7f19) declared `StartDrawPose` / `StopPose` and the hook but never wired them, and did not reset `StabUntilMs` (items 1 and 2 were described but not in the code). The follow-up commit sets `HolsterHooks.DrawPoseStart` in FirearmServer.Start (cleared in Dispose), resets `StabUntilMs` in OnSlotChanged and ResetPlayer, and on a slot change stops only a transient `ma-draw-*` / `ma-stab-*` pose (a plain hold pose is left for the tick to swap, so observers see no gap).
