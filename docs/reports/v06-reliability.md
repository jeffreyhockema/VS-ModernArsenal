# v0.6 reliability stream (`v06-reliability`)

Why: in other VS gun mods the handbook recipe pages crashed clients (and servers), reloads crashed, and multiplayer desynced (aim pose, sounds). This stream builds the tooling to catch that class of problem on the real game, runs it, and fixes what it finds. Everything is re-runnable on the merged build.

## What was built (tools, all re-runnable)

| Tool | Command | What it does |
| --- | --- | --- |
| Handbook + tooltip sweep | `powershell -File tools/reliability/sweep.ps1 [-What handbook\|tooltips\|both] [-SkipBuild]` | Real client (AutoShot, scratch data path, AutoShot lock). Opens **every** handbook page of the mod domain (items, blocks, guide pages, with their grid-recipe and "also found / sold by" sections), waits 4 frames on each, and renders every creative-inventory tooltip. Records exceptions and Error/Fatal/Warning log lines per page, prints PASS/FAIL. |
| Two-player MP test | `powershell -File tools/mp/run-mp.ps1 [-SkipBuild]` | Scratch dedicated server + two real clients (`--connect`), scripted session, logs of all three processes checked. See "Multiplayer" below for the vanilla quirks it works around. |

Code: `ModernArsenal/src/Debug/Client/AutoShotRunner.Sweep.cs` (shot key `"sweep"`), `AutoShotRunner.Mp.cs` (shot key `"mp"`), both dev-only (`MA_AUTOSHOT`); `tools/reliability/*`, `tools/mp/*`; `run.ps1` gained `-Connect -PlayerName -PlayerUid -Window -Online`, `prep-settings.js` the matching env vars. Documented in `docs/DEVELOPMENT.md` ("Reliability tools").

MP_SECTION_PLACEHOLDER
