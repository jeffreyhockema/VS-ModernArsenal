# Visual polish loop (in-game screenshots)

Goal (user): "Do another detailed pass on the visuals ... launch the client and grab screenshots ... until we really have a polished AAA-quality product. Take a closer look at the animations, how the user sees the animations, the positions of the guns, etc."

Method: the AutoShot harness (`src/Debug/Client/AutoShot*.cs`, env-gated, see `docs/DEVELOPMENT.md`) drives the real VS 1.22.7 client on a scratch data path and captures PNGs (1600x900, FOV 70, GUI scale default). Every round captures the shot list for all 14 guns, then every capture is reviewed (contact sheets per gun and per topic) and critiqued like an AAA FPS art/animation director (CoD / Battlefield reference). Fixes go into `config/viewmodel.json`, the view-model code and the model generators; then the round is re-captured.

## Round 0: harness bring-up (smoke runs)

Problems the harness itself surfaced, all fixed:
- A fresh world opens the character-creation dialog; the singleplayer game pauses when the window loses focus (`pauseGameOnLostFocus`), which also stops server ticks. The harness confirms the dialog and keeps the game unpaused; the scratch settings turn the focus pause off.
- Commands through chat cluttered the HUD; they now go to the in-process server through a queue.
- HUD clutter (intro tip, minimap, coordinates, block info) is turned off in the scratch settings only.
- **Real bug found: quitting the game while holding a gun left "hide first-person hands" switched on for good.** VS saves `clientsettings.json` before mods are disposed, so the restore on exit never reached the file, and the crash-recovery file had already been deleted. `FpHandsHider.Restore` now saves the settings right away and keeps the recovery file until the save succeeded. It also only resets the setting when it is still on (review #10: never override a choice the player made mid-hold).
