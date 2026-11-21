# tools/_old: retired scripts (kept for reference, do not run)

Moved here by WS-C (premium plan C4); nothing was deleted.

| Item | Why it is retired |
|---|---|
| `transforms-misc.js` | Superseded by `tools/shapepreview/derive-transforms.js --write` (writes `docs/transforms-misc.json` from the VS render math). It already refused to run. |
| `report-misc.js` | One-off generator of the old "Models C" report (it cites `transforms-misc.js`); nothing requires it. |
| `proportion/*.staged.js`, `proportion/staged/`, `proportion/backup-pre-merge/` | Staging copies from the proportion pass (docs/reports/proportions-*.md); merged long ago. `staged/` and `backup-pre-merge/` are git-ignored local copies, moved here untouched. |

Not moved (art territory, see docs/reports/ws-c.md): `tools/texgen/gen-killmarker.py` (Python, not installed; `textures/gui/killmarker.png` is already generated) and `tools/modelgen/*.old.js` (pre-proportion generators that refuse to run without `--force-old`).
