#!/usr/bin/env node
// v051-hands3: emulator sheet of per-pose anchor variants (derive-anchors.js spec keys 'ads' / 'sprint'), one row per candidate:
// the first-person view at the hip, half-way into the pose and in the pose, plus close-ups of the hand IN the pose (from the left, from
// below / above) so the variant's wrist can be judged, not the hip anchor's.
//   node tools/shapepreview/variant-sheet.js <id> <out.png> --pose ads|sprint [--key gripL] <label=jsonVariant> [...]
// jsonVariant = the variant spec ('{}' = no variant, i.e. the anchor as it is without one; 'live' = derive-anchors.js as it is now).
// Env TW = tile width (default 400).
'use strict';
const DA = require('./derive-anchors.js'), VE = require('./viewmodel-emu.js'), WA = require('./wrist-audit.js');
const E = require('./vsemu.js'); const M = E.M;
const args = process.argv.slice(2);
const take = (k, d) => { const i = args.indexOf('--' + k); if (i < 0) return d; const v = args[i + 1]; args.splice(i, 2); return v; };
const pose = take('pose', 'ads'), key = take('key', 'gripL');
const [id, out, ...cands] = args;
if (!out || !cands.length) { console.error('usage: variant-sheet.js <id> <out.png> --pose ads|sprint [--key gripL] <label=jsonVariant> [...]'); process.exit(2); }
const orig = { ...DA.SPECS[id] }, base = orig[key];
const tw = +(process.env.TW || 400), th = Math.round(tw * 9 / 16);
const P = pose === 'ads' ? { ads: 1 } : { sprint: 1 }, H = pose === 'ads' ? { ads: 0.5 } : { sprint: 0.5 };
const rows = cands.map(c => { const i = c.indexOf('='); return [c.slice(0, i), c.slice(i + 1)]; });
const cols = 7;
const cv = new E.Canvas(cols * (tw + 4) + 4, rows.length * (th + 4) + 4, [24, 26, 30]);
rows.forEach(([label, js], r) => {
  if (js !== 'live') { const v = JSON.parse(js); const sp = { ...base }; delete sp.ads; delete sp.sprint; if (Object.keys(v).length) sp[pose] = v; DA.SPECS[id] = { ...orig, [key]: sp }; }
  const S = VE.gunSetup(id); const an = DA.derive(id); S.G.anchors = { ...S.G.anchors, ...an };
  DA.SPECS[id] = { ...orig };
  const st = { ammo: 5, ...P }, ev = VE.evaluate(S, st), a = S.G.anchors[key];
  const m0 = a.part ? ev.partMats[a.part] : ev.m, pl = M.pt(m0, a.p.map(v => v / 16)).slice(0, 3);
  const gd = d => { const v = M.dir(ev.m, d); const l = Math.hypot(...v); return v.map(q => q / l); };
  const cam = d => { const dir = gd(d), up = gd([0, 1, 0]); return { eye: pl.map((v, i) => v + dir[i] * 0.3), at: pl, up, fov: 40 }; };
  const w = WA.measure(S, st), h = WA.measure(S, { ammo: 5, ...H }), w0 = WA.measure(S, { ammo: 5 }), hand = base.hand === 'R' ? 'R' : 'L';
  const tiles = [[label + ' HIP ' + w0[hand].bend.toFixed(0), { ammo: 5 }], ['HALF ' + h[hand].bend.toFixed(0), { ammo: 5, ...H }], [pose.toUpperCase() + ' ' + w[hand].bend.toFixed(0) + ' K' + w[hand].stretch.toFixed(2), st],
    ['LEFT', { ...st, cam: cam([0.1, -0.5, -1]) }], ['BELOW', { ...st, cam: cam([0.2, -1, 0.1]) }], ['ABOVE', { ...st, cam: cam([0.1, 1, -0.3]) }], ['RIGHT', { ...st, cam: cam([0.1, -0.3, 1]) }]];
  tiles.forEach(([lab, s], i) => VE.drawTile(cv, [4 + i * (tw + 4), 4 + r * (th + 4), tw, th], S, { outfit: 'field', noFx: true, ...s }, lab));
});
cv.save(out); console.log(out);
