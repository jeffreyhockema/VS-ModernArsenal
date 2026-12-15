#!/usr/bin/env node
// v052-win21hand: emulator close-ups of the support hand on the gun for candidate anchor specs (one row per candidate), with the
// hand-clip.js penetration of each tile in its label.
//   node tools/shapepreview/hand-clip-sheet.js <id> <out.png> <label=jsonSpec> [...] [--key gripL] [--pose ads|sprint] [--clip name:t,...]
// jsonSpec = overrides of the derive-anchors.js spec ('{}' = as it is now). --pose: the overrides go into the spec's ads / sprint variant.
// Columns: HIP, ADS (eye views), then cameras 0.22 blocks from the held point: LEFT, RIGHT, TOP, FRONT (from the muzzle), BELOW, and
// the --clip phases (eye view). env TW = tile width, ARMS_DEBUG=1 = flat colour per bone, COLS = comma list of columns to keep,
// POSE = the pose of the close-up cameras ('ads' / 'sprint', default hip).
'use strict';
const DA = require('./derive-anchors.js'), VE = require('./viewmodel-emu.js'), HC = require('./hand-clip.js'), WA = require('./wrist-audit.js');
const E = require('./vsemu.js'); const M = E.M;
const args = process.argv.slice(2);
const val = (n, d) => { const i = args.indexOf('--' + n); if (i < 0) return d; const v = args[i + 1]; args.splice(i, 2); return v; };
const clips = (val('clip', '') || '').split(',').filter(Boolean).map(s => { const [n, t] = s.split(':'); return { n, t: +t }; });
const key = val('key', 'gripL'), pose = val('pose', null);
const [id, out, ...cands] = args;
if (!out) { console.error('usage: hand-clip-sheet.js <id> <out.png> <label=jsonSpec> [...] (see the header)'); process.exit(2); }
const orig = { ...DA.SPECS[id] };
const tw = +(process.env.TW || 400), th = Math.round(tw * 9 / 16);
const rows = cands.map(c => { const i = c.indexOf('='); return [c.slice(0, i), JSON.parse(c.slice(i + 1))]; });
const camPose = process.env.POSE === 'ads' ? { ads: 1 } : process.env.POSE === 'sprint' ? { sprint: 1 } : {};
let cols = ['HIP', 'ADS', 'LEFT', 'RIGHT', 'TOP', 'FRONT', 'BELOW'];
if (process.env.COLS) cols = process.env.COLS.split(',');
const ncol = cols.length + clips.length;
const cv = new E.Canvas(ncol * (tw + 4) + 4, rows.length * (th + 4) + 4, [24, 26, 30]);
rows.forEach(([label, o], r) => {
  const sp = pose ? { ...orig[key], [pose]: { ...(orig[key][pose] || {}), ...o } } : { ...orig[key], ...o };
  DA.SPECS[id] = { ...orig, [key]: sp };
  const S = VE.gunSetup(id);
  const an0 = DA.derive(id); S.G.anchors = { ...S.G.anchors, ...an0 };
  DA.SPECS[id] = { ...orig };
  const ev = VE.evaluate(S, { ammo: 5, ...camPose });
  const an = S.G.anchors[key]; const base = an.part ? ev.partMats[an.part] : ev.m;
  const pl = M.pt(base, an.p.map(v => v / 16)).slice(0, 3);
  const gd = d => { const v = M.dir(ev.m, d); const l = Math.hypot(...v); return v.map(q => q / l); };
  const cam = (d, up = [0, 1, 0], k = 0.22, fov = 40) => ({ eye: pl.map((v, i) => v + gd(d)[i] * k), at: pl, up: gd(up), fov });
  const CAMS = { LEFT: cam([0, 0, -1]), RIGHT: cam([0, 0, 1]), TOP: cam([0, 1, 0], [1, 0, 0]), FRONT: cam([1, 0.05, 0]), BELOW: cam([0, -1, 0], [1, 0, 0]), 'LEFT LOW': cam([0.1, -0.5, -1]),
    // SECTION: from the muzzle side, the eye 0.11 blocks ahead of the held point: the near plane cuts the gun just ahead of the fingertips,
    // so the forend / barrel section shows (back faces tinted) with the hand inside it
    SECTION: cam([1, 0, 0], [0, 1, 0], +(process.env.SECT || 0.11), 60), EYE: cam([-0.55, 0.45, -0.7], [0, 1, 0], 0.3, 40) };
  const tiles = cols.map(c => [c, c === 'HIP' ? {} : c === 'ADS' ? { ads: 1 } : c === 'SPRINT' ? { sprint: 1 } : { ...camPose, cam: CAMS[c] }]);
  for (const c of clips) tiles.push([c.n + ' ' + c.t, { clip: c.n, t: c.t, shell: /insert/.test(c.n) ? 1 : 0 }]);
  const w = WA.audit(id, [], { S, noAds: true });
  tiles.forEach(([lab, st], i) => {
    const s2 = { ...st }; delete s2.cam;
    const p = HC.clipPairs(S, s2, { min: 0.05 });
    const pen = p.length ? ` PEN ${p[0].d.toFixed(2)} ${p[0].bone}/${p[0].gun}` : ' PEN 0';
    const bend = lab === 'HIP' ? ' W' + w.hip.bend.toFixed(0) : lab === 'ADS' ? ' W' + w.ads.bend.toFixed(0) : lab === 'SPRINT' ? ' W' + w.sprint.bend.toFixed(0) : '';
    VE.drawTile(cv, [4 + i * (tw + 4), 4 + r * (th + 4), tw, th], S, { ammo: 5, outfit: 'field', noFx: true, ...st }, (i === 0 ? label + ' ' : '') + lab + bend + (st.cam ? '' : pen));
  });
});
cv.save(out); console.log(out);
