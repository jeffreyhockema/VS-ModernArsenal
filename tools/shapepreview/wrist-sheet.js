// v051-hands2: emulator sheet of the left hand for candidate support-hand specs (one row per candidate).
//   node tools/shapepreview/wrist-sheet.js <id> <out.png> <label=jsonSpec> [...] [--key gripL] [--atts a,b] [--clip name:t,...]
// jsonSpec = overrides of the derive-anchors.js spec ('{}' = the spec as it is now). Columns: HIP, ADS, SPRINT and close-ups of the
// left hand (L LEFT, L BELOW, HIP FRONT, L RIGHT), plus --clip phases; env TW = tile width, COLS = comma list of the columns to keep.
'use strict';
const DA = require('./derive-anchors.js'), VE = require('./viewmodel-emu.js'), WA = require('./wrist-audit.js');
const E = require('./vsemu.js'); const M = E.M;
const args = process.argv.slice(2);
const ci = args.indexOf('--clip'); let clips = []; if (ci >= 0) { clips = args[ci + 1].split(',').map(s => { const [n, t] = s.split(':'); return { n, t: +t }; }); args.splice(ci, 2); }
const ki = args.indexOf('--key'); let key = 'gripL'; if (ki >= 0) { key = args[ki + 1]; args.splice(ki, 2); }
const ai = args.indexOf('--atts'); let atts = []; if (ai >= 0) { atts = args[ai + 1].split(','); args.splice(ai, 2); }
const [id, out, ...cands] = args;
if (!out) { console.error('usage: wrist-sheet.js <id> <out.png> <label=jsonSpec> [...] (see the header)'); process.exit(2); }
const orig = { ...DA.SPECS[id] };
const specKey = key === 'gripLgl' || key === 'gripLfg' ? null : key;
const tw = +(process.env.TW || 480), th = Math.round(tw * 9 / 16);
const rows = cands.map(c => { const i = c.indexOf('='); return [c.slice(0, i), JSON.parse(c.slice(i + 1))]; });
const ncol = (process.env.COLS ? process.env.COLS.split(',').length : 7) + clips.length;
const cv = new E.Canvas(ncol * (tw + 4) + 4, rows.length * (th + 4) + 4, [24, 26, 30]);
rows.forEach(([label, o], r) => {
  DA.SPECS[id] = { ...orig };
  const S = VE.gunSetup(id, atts);
  if (specKey || Object.keys(o).length) {
    if (specKey) { DA.SPECS[id] = { ...orig, [key]: { ...orig[key], ...o } }; S.G.anchors = { ...S.G.anchors, [key]: DA.derive(id)[key] }; }
    else S.G.anchors = { ...S.G.anchors, [key]: { ...S.G.anchors[key], ...o } };   // gripLfg / gripLgl: raw anchor overrides
  }
  const ev = VE.evaluate(S, { ammo: 5 });
  const an = S.G.anchors[key]; const base = an.part ? ev.partMats[an.part] : ev.m;
  const pl = M.pt(base, an.p.map(v => v / 16)).slice(0, 3);
  const gd = d => { const v = M.dir(ev.m, d); const l = Math.hypot(...v); return v.map(q => q / l); };
  const cam = d => { const dir = gd(d), up = gd([0, 1, 0]); return { eye: pl.map((v, i) => v + dir[i] * 0.3), at: pl, up, fov: 40 }; };
  const fl = { eye: [-0.6, 0.15, -1.2], at: [0.05, -0.12, -0.3], fov: 45 };
  let tiles = [['HIP', {}], ['ADS', { ads: 1 }], ['SPRINT', { sprint: 1 }], ['L LEFT', { cam: cam([0.1, -0.5, -1]) }], ['L BELOW', { cam: cam([0.2, -1, 0.1]) }], ['HIP FRONT', { cam: fl }], ['L RIGHT', { cam: cam([0.1, -0.3, 1]) }]];
  if (process.env.COLS) { const keep = process.env.COLS.split(','); tiles = tiles.filter(t => keep.includes(t[0])); }
  for (const c of clips) tiles.push([c.n + ' ' + c.t, { clip: c.n, t: c.t }]);
  const w = WA.audit(id, atts, { S, noAds: true });
  tiles.forEach(([lab, st], i) => VE.drawTile(cv, [4 + i * (tw + 4), 4 + r * (th + 4), tw, th], S, { ammo: 5, outfit: 'field', ...st }, i === 0 ? label + ' ' + lab + ' ' + w.hip.bend.toFixed(0) : i === 1 ? lab + ' ' + w.ads.bend.toFixed(0) : i === 2 ? lab + ' ' + w.sprint.bend.toFixed(0) : lab));
});
cv.save(out); console.log(out);
