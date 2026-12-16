// v06g-mech: offline preview of the gun-pack clips through the view-model emulator (same math as the game's ViewModelAnimator).
//   node tools/shapepreview/v06g-mech-clips.js --sheet [gun ...]   -> tools/shapepreview/out/v06g-mech/<gun>.png
// Each sheet: first person at the clip keyframes, plus a side camera (the moving parts seen from the left of the gun).
'use strict';
const path = require('path');
const E = require('./vsemu.js');
const VM = require('./viewmodel-emu.js');
const OUT = path.join(__dirname, 'out', 'v06g-mech');

const PLAN = {
  marlin39a: [['lever-cycle-39a', [0.2, 0.4, 0.65]], ['tube-insert-front', [0.2, 0.45, 0.58], { shell: 1 }]],
  marlin336: [['lever-cycle-336', [0.2, 0.4, 0.65]], ['tube-insert-gate', [0.2, 0.45, 0.58], { shell: 1 }]],
  win21: [['break-open', [0.3, 0.7, 1]], ['break-insert-r', [0.2, 0.45, 0.6], { shell: 1 }], ['break-insert-l', [0.3, 0.6], { shell: 1 }], ['break-close', [0.3, 0.6]]],
  sw27: [['revolver-open', [0.5, 1]], ['revolver-eject', [0.3, 0.5]], ['revolver-insert', [0.2, 0.45, 0.6], { shell: 1 }], ['revolver-close', [0.3, 0.7]], ['revolver-shot', [0.05, 0.4]]],
  model70: [['m70-bolt-cycle', [0.3, 0.45]], ['m70-bolt-open', [0.45, 1]], ['m70-round-insert', [0.3, 0.58], { shell: 1 }], ['m70-bolt-close', [0.3, 0.6]]],
  garand: [['enbloc-ping', [0.1, 0.3, 0.5], { ammo: 0 }], ['', [0], { ammo: 0, label: 'EMPTY' }], ['enbloc-reload', [0.2, 0.45, 0.6, 0.8], { ammo: 0 }], ['enbloc-eject-reload', [0.1, 0.17, 0.5]]],
  // 0.600 pre.1 (v053-mauser): the Kar98k (bolt, one stripper clip)
  kar98k: [['k98-bolt-cycle', [0.17, 0.2, 0.3, 0.45, 0.6, 0.7]], ['k98-bolt-open', [0.45, 1]], ['k98-clip-insert', [0.1, 0.24, 0.5, 0.68, 0.82]], ['k98-bolt-close', [0.3, 0.6]]],
};
// 0.600 pre.1 (v053-ppsh): the PPSh-41 (cocking handle at rest = cocked; EMPTY = the handle forward, emptyLock)
PLAN.ppsh = [['', [0], { ammo: 0, label: 'EMPTY' }], ['ppsh-shot', [0.2, 0.42, 0.7]], ['ppsh-drum-empty', [0.2, 0.45, 0.7, 0.84, 0.92], { ammo: 0 }], ['ppsh-drum-tactical', [0.3, 0.6, 0.85]], ['ppsh-unjam', [0.2, 0.4, 0.5]]];
// 0.600 pre.1 (v053-mp40): the MP40 (magazine change, cocking on the left, unjam, the handle running with the bolt on a shot)
PLAN.mp40 = [['mp40-mag-empty', [0.15, 0.3, 0.45, 0.55, 0.7, 0.79, 0.86, 0.9], { ammo: 0 }], ['tommy-mag-tactical', [0.3, 0.6]], ['mp40-unjam', [0.3, 0.42, 0.6, 0.65, 0.7]], ['mp40-shot', [0.35, 0.7]]];

PLAN.mosin = [['mosin-bolt-cycle', [0.27, 0.45, 0.62]], ['mosin-bolt-open', [0.5, 1], { ammo: 0 }], ['mosin-charger-insert', [0.1, 0.3, 0.5, 0.7, 0.9], { shell: 1, ammo: 0 }], ['mosin-bolt-close', [0.3, 0.6]]];   // v053-54r

function run(ids) {
  if (!ids.length) ids = Object.keys(PLAN);
  require('fs').mkdirSync(OUT, { recursive: true });
  for (const id of ids) {
    const S = VM.gunSetup(id);
    const tiles = [['HIP', {}]];
    for (const [clip, ts, extra] of PLAN[id] || []) for (const t of ts) {
      const st = Object.assign({ clip: clip || undefined, t }, extra || {});
      const label = (extra && extra.label) || (clip + ' ' + t).toUpperCase();
      tiles.push([label, st]);
    }
    const side = { eye: [-0.9, 0.1, -0.32], at: [0.05, -0.1, -0.32], fov: 40 };
    const all = [];
    for (const [l, st] of tiles) { all.push([l, st]); if (st.clip) all.push([l + ' SIDE', Object.assign({ cam: side }, st)]); }
    const tw = 480, th = 270, cols = 4, rows = Math.ceil(all.length / cols);
    const cv = new E.Canvas(cols * tw + (cols + 1) * 6, rows * th + (rows + 1) * 6 + 20, [24, 26, 30]);
    E.text(cv, id + ' v06g-mech clips', 6, 6, [230, 230, 230], 2);
    all.forEach(([label, st], i) => VM.drawTile(cv, [6 + (i % cols) * (tw + 6), 26 + Math.floor(i / cols) * (th + 6), tw, th], S, Object.assign({ ammo: 5 }, st), label));
    const f = path.join(OUT, id + '.png'); cv.save(f); console.log(f);
  }
}
module.exports = { run, PLAN };
