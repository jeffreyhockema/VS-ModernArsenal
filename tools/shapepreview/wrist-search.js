// v051-hands2: grid search of the support-hand frame (gripL x / y) shared by one or more guns, scored with wrist-audit.js.
// Frame: X (metacarpals) from rise (up) / yaw (towards the right side), Y (back of the hand) = down normal to X rolled about X.
// Cost per gun = max(hip, ADS, half-ADS bend) + share of the clip and sprint bend [+ ADS sight-picture / fingertip penalties]; the
// result lists the best frames with every gun's numbers. Hold point and pose come from derive-anchors.js (--fix overrides them).
//   node tools/shapepreview/wrist-search.js <id,id,...> [--top 12] [--rise a:b:s] [--yaw a:b:s] [--roll a:b:s] [--wrap 25] [--palm 0.5]
//        [--yz 0.1] [--yzmin -1] [--yy 0.3] [--xy 1] [--wspr 0.15] [--sightw 0] [--hiy px] [--tipw 0] [--norax] [--fix '{"at":[..]}']
//   --wrap: min angle of the metacarpals off the bore; --palm: max |Y.x|; --yz/--yzmin/--yy: limits of Y's z / y; --xy: max |X.y|;
//   --sightw: penalty per 100 extra ADS hand pixels above the gun / in the sight window (vs the current frame); --hiy: min rows below
//   the crosshair for the highest hand pixel; --tipw: penalty per shape unit of fingertip above the held part; --norax: no rAxis.
'use strict';
const DA = require('./derive-anchors.js'), WA = require('./wrist-audit.js'), VE = require('./viewmodel-emu.js');
const D2R = Math.PI / 180;
const args = process.argv.slice(2);
const opt = (n, d) => { const i = args.indexOf('--' + n); return i >= 0 ? args[i + 1] : d; };
if (!args[0] || args[0].startsWith('--')) { console.error('usage: wrist-search.js <id,id,...> [options] (see the header)'); process.exit(2); }
const ids = args[0].split(','), key = 'gripL';
const rng = s => { const [a, b, st] = s.split(':').map(Number); const o = []; for (let v = a; v <= b + 1e-9; v += st) o.push(v); return o; };
const fix = JSON.parse(opt('fix', '{}'));
const hiYMin = opt('hiy', null), tipW = +opt('tipw', 0), sightW = +opt('sightw', 0), xyMax = +opt('xy', 1), yzMin = +opt('yzmin', -1), rax = args.includes('--norax') ? undefined : [1, 0, 0];
const yzMax = +opt('yz', 0.1), yyMax = +opt('yy', 0.3), wSpr = +opt('wspr', 0.15), wrapMin = +opt('wrap', 25), palmMax = +opt('palm', 0.5), top = +opt('top', 12);
const norm = a => { const l = Math.hypot(...a); return a.map(v => v / l); };
const dot = (a, b) => a[0] * b[0] + a[1] * b[1] + a[2] * b[2];
const cross = (a, b) => [a[1] * b[2] - a[2] * b[1], a[2] * b[0] - a[0] * b[2], a[0] * b[1] - a[1] * b[0]];
function rotAxis(v, a, deg) { const c = Math.cos(deg * D2R), s = Math.sin(deg * D2R), d = dot(a, v), cr = cross(a, v); return v.map((q, i) => q * c + cr[i] * s + a[i] * d * (1 - c)); }
function frame(rise, yaw, roll) {
  const X = norm([Math.cos(rise * D2R) * Math.cos(yaw * D2R), Math.sin(rise * D2R), Math.cos(rise * D2R) * Math.sin(yaw * D2R)]);
  const d = [0, -1, 0]; let Y = norm(d.map((v, i) => v - X[i] * dot(d, X)));
  return { X, Y: norm(rotAxis(Y, X, roll)) };
}
const G = ids.map(id => {
  const S = VE.gunSetup(id), orig = { ...DA.SPECS[id] };
  const scan = WA.clipScan(S, 0.04), samples = [];
  for (const [k, c] of Object.entries(scan)) if (c.rest) { const [role, name] = k.split(':'); samples.push({ ammo: 5, clip: name, t: c.rest.t, shell: role.startsWith('shellInsert') ? 1 : 0, label: k }); }
  const g = { id, S, orig, samples, spec0: { ...orig[key], ...fix } }; if (sightW) { apply(g, g.spec0); g.s0 = WA.adsAbove(S); } return g;
});
function apply(g, spec) { DA.SPECS[g.id] = { ...g.orig, [key]: spec }; g.S.G.anchors = { ...g.S.G.anchors, [key]: DA.derive(g.id)[key] }; DA.SPECS[g.id] = { ...g.orig }; }
function evalOne(g, spec) {
  apply(g, spec);
  const S = g.S, st = { ammo: 5 };
  const hip = WA.measure(S, st).L, ads = WA.measure(S, { ...st, ads: 1 }).L, half = WA.measure(S, { ...st, ads: 0.5 }).L, sprint = WA.measure(S, { ...st, sprint: 1 }).L;
  let clip = 0, cl = ''; for (const s of g.samples) { const w = WA.measure(S, s).L; if (w.bend > clip) { clip = w.bend; cl = s.label; } }
  const main = Math.max(hip.bend, ads.bend, half.bend);
  let pen = 0, sg = null; if (sightW) { sg = WA.adsAbove(S); pen = sightW * (Math.max(0, sg.above - g.s0.above) + Math.max(0, sg.win - g.s0.win)) / 100; if (hiYMin != null && sg.vis) pen += 3 * Math.max(0, +hiYMin - sg.hiY); }
  const tip = WA.tipAbove(S, g.orig[key].elems); if (tipW) pen += tipW * Math.max(0, tip);
  return { hip, ads, half, sprint, clip, cl, main, sg, tip, cost: main + pen + 0.35 * Math.max(0, clip - main) + wSpr * sprint.bend + 0.1 * (hip.bend + ads.bend) };
}
const res = [];
for (const rise of rng(opt('rise', '-10:60:5'))) for (const yaw of rng(opt('yaw', '0:80:5'))) {
  const wrap = Math.acos(Math.cos(rise * D2R) * Math.cos(yaw * D2R)) / D2R;
  if (wrap < wrapMin) continue;
  for (const roll of rng(opt('roll', '-90:90:10'))) {
    const { X, Y } = frame(rise, yaw, roll);
    if (Math.abs(Y[0]) > palmMax || Y[2] > yzMax || Y[2] < yzMin || Y[1] > yyMax || Math.abs(X[1]) > xyMax) continue;
    const spec = (g) => ({ ...g.spec0, x: X.map(v => +v.toFixed(3)), y: Y.map(v => +v.toFixed(3)), rAxis: rax });
    const per = G.map(g => evalOne(g, spec(g)));
    res.push({ rise, yaw, roll, wrap, x: X.map(v => +v.toFixed(3)), y: Y.map(v => +v.toFixed(3)), per, cost: Math.max(...per.map(p => p.cost)) + 0.2 * per.reduce((a, p) => a + p.cost, 0) / per.length });
  }
}
res.sort((a, b) => a.cost - b.cost);
const f = w => `${w.bend.toFixed(0)}(${w.ext.toFixed(0)}/${w.dev.toFixed(0)})`;
const line = (g, p, sight) => `   ${g.id.padEnd(9)} hip ${f(p.hip)} ads ${f(p.ads)} half ${f(p.half)} spr ${f(p.sprint)} clip ${p.clip.toFixed(0)} ${p.cl} tip ${p.tip.toFixed(2)} K ${p.hip.stretch.toFixed(2)}/${p.ads.stretch.toFixed(2)} sight ${sight ? `${sight.above}/${sight.win}/${sight.hiY}` : ''}`;
for (const g of G) { const p = evalOne(g, g.spec0); apply(g, g.spec0); console.log('BASE', line(g, p, WA.adsAbove(g.S))); }
for (const r of res.slice(0, top)) {
  console.log(`rise ${r.rise} yaw ${r.yaw} roll ${r.roll} wrap ${r.wrap.toFixed(0)} cost ${r.cost.toFixed(1)} x ${JSON.stringify(r.x)} y ${JSON.stringify(r.y)}`);
  G.forEach((g, i) => { apply(g, { ...g.spec0, x: r.x, y: r.y, rAxis: rax }); console.log(line(g, r.per[i], WA.adsAbove(g.S))); });
}
