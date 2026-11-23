#!/usr/bin/env node
// v06p-pistols: where the hands of every "hipAlign" gun (the pistols) land, in the view-model emulator (same math as the game).
// Prints, per gun and pose (hip / sprint / ADS), the eye-space palm centre of both hands (cm: right, up, forward) and its pixel on a
// 1600x900 screen, plus the sight pixel. Exit 1 when a gun's firing hand is more than TOL cm from its reference gun's at hip or sprint.
//   node tools/shapepreview/pistol-hands.js [gun ...] [--json out.json]
'use strict';
const VM = require('./viewmodel-emu.js'), ARMS = require('./arms-emu.js'), E = require('./vsemu.js');
const M = E.M, D2R = Math.PI / 180, TOL = 0.1;
const args = process.argv.slice(2), ji = args.indexOf('--json'), jsonOut = ji >= 0 ? args.splice(ji, 2)[1] : null;
const ids = args.length ? args : Object.keys(VM.CFG.guns).filter(id => { try { return VM.gunSetup(id).G.hipAlign; } catch { return false; } });
const POSES = { hip: {}, sprint: { sprint: 1 }, ads: { ads: 1 } };
const out = {};
for (const id of ids) {
  const S = VM.gunSetup(id);
  out[id] = { ref: S.G.hipAlign };
  for (const [pn, st] of Object.entries(POSES)) {
    const ev = VM.evaluate(S, Object.assign({ ammo: 5 }, st));
    const res = ARMS.solve({ CFG: VM.CFG, cat: S.cat, gun: ev.m, partMats: ev.partMats, anchors: S.G.anchors, restL: S.G.leftRest || 'gripL', scale: S.G.scale, motion: M.ident(), clip: null, t: 0, sprint: st.sprint || 0 });
    const proj = M.perspective(ev.fov * D2R, 16 / 9, 0.069, 1000);
    const px = p => { const c = M.pt(proj, p); return [Math.round((c[0] / c[3] + 1) * 800), Math.round((1 - c[1] / c[3]) * 450)]; };
    const r = {};
    for (const h of ['R', 'L']) { const pc = M.pt(res[h].mats.hand, [1.65 / 16, 0, 0]).slice(0, 3); r[h] = { cm: [pc[0], pc[1], -pc[2]].map(v => +(v * 100).toFixed(2)), px: px(pc) }; }
    r.sightPx = px(M.pt(ev.m, S.sight).slice(0, 3));
    out[id][pn] = r;
  }
}
let bad = 0;
for (const id of ids) {
  for (const pn of Object.keys(POSES)) {
    const r = out[id][pn], ref = out[out[id].ref] && out[out[id].ref][pn];
    const d = ref && pn !== 'ads' ? Math.hypot(...r.R.cm.map((v, i) => v - ref.R.cm[i])) : null;
    if (d !== null && d > TOL) bad++;
    console.log(id.padEnd(8), pn.padEnd(7), 'R palm cm', JSON.stringify(r.R.cm).padEnd(24), 'px', JSON.stringify(r.R.px).padEnd(12), 'L palm cm', JSON.stringify(r.L.cm).padEnd(24), 'px', JSON.stringify(r.L.px).padEnd(12), 'sight px', JSON.stringify(r.sightPx), d !== null ? ' dR ' + d.toFixed(3) + ' cm' : '');
  }
}
if (jsonOut) require('fs').writeFileSync(jsonOut, JSON.stringify(out, null, 1));
if (bad) { console.error(bad + ' pose(s) with the firing hand more than ' + TOL + ' cm from the reference gun'); process.exit(1); }
