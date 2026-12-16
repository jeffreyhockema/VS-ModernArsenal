// Checks the JS point-mass solver (ballistics-solver.js) against PUBLISHED trajectory data (within 3 %) and its own physics, and validates
// ballistics-data.js. Exit code 1 on failure. Run by tools/release.ps1 and: node tools/datagen/test-ballistics.js
'use strict';
const S = require('./ballistics-solver.js');
const BD = require('./ballistics-data.js');
const YD = 0.9144, FPS = 0.3048;
let fail = 0;
const check = (name, ok, detail) => { if (!ok) { fail++; console.log('FAIL', name, detail || ''); } else console.log('ok  ', name); };
const near = (a, b, tol) => Math.abs(a / b - 1) <= tol;

// --- published data. Federal Gold Medal Match 175 gr Sierra MatchKing (GM308M2), 2600 fps, 24 in barrel, G1 BC 0.505:
//     velocity at 100..500 yd = 2427 2262 2102 1949 1803 fps (federalpremium.com catalog). SIG Sauer 2024 ballistics data (G1 0.496):
//     2424 2256 2094 1939 1791. Fiocchi 175 gr MatchKing 2595 fps: 2420 2251 2090 1934 1787.
for (const [name, bc, v0, ref] of [['Federal GM308M2 G1 .505', 0.505, 2600, [2427, 2262, 2102, 1949, 1803]], ['SIG 175 gr G1 .496', 0.496, 2600, [2424, 2256, 2094, 1939, 1791]], ['Fiocchi 175 gr G1 .505', 0.505, 2595, [2420, 2251, 2090, 1934, 1787]]]) {
  const r = S.fly({ bc, model: 'G1', v0: v0 * FPS, ranges: [100, 200, 300, 400, 500].map((y) => y * YD) });
  ref.forEach((v, i) => check(`${name}: v at ${(i + 1) * 100} yd`, near(r[i].v / FPS, v, 0.03), `${(r[i].v / FPS).toFixed(0)} vs ${v}`));
}
// Winchester M855, 3060 fps muzzle: 2529 fps at 200 yd, 2285 at 300 yd (G1 0.344)
{
  const r = S.fly({ bc: 0.344, model: 'G1', v0: 3060 * FPS, ranges: [200 * YD, 300 * YD] });
  check('Winchester M855 200 yd', near(r[0].v / FPS, 2529, 0.03), (r[0].v / FPS).toFixed(0));
  check('Winchester M855 300 yd', near(r[1].v / FPS, 2285, 0.03), (r[1].v / FPS).toFixed(0));
}
// the G7 table and the G1 table agree at the two points everybody knows (Mach 1)
check('G1 Cd(Mach 1) 0.4805', Math.abs(S.cd('G1', 1.0) - 0.4805) < 1e-9);
check('G7 Cd(Mach 1) 0.3803', Math.abs(S.cd('G7', 1.0) - 0.3803) < 1e-9);
// physics: vacuum limit and BC scaling law
{
  const r = S.fly({ bc: 1e6, v0: 800, ranges: [300] })[0];
  check('vacuum drop = g t^2 / 2', near(r.drop, 0.5 * S.G * r.t * r.t, 0.005), r.drop);
  const a = S.fly({ bc: 0.2, model: 'G1', v0: 900, ranges: [100], theta: 0 })[0], b = S.fly({ bc: 0.4, model: 'G1', v0: 900, ranges: [200], theta: 0 })[0];
  check('velocity scales with range / BC', near(a.v, b.v, 0.002), `${a.v.toFixed(1)} vs ${b.v.toFixed(1)}`);
}
// data sanity: every load has the contract fields, weights, energies and a drag model; subsonic load is subsonic at every barrel length
for (const l of BD.LOADS) {
  const d = BD.derive(l);
  check(`${l.code} fields`, d.bulletGr > 0 && d.refVelocity > 0 && d.bc > 0 && (d.dragModel === 'G1' || d.dragModel === 'G7') && d.source.length > 10 && d.powderGr > 0);
  if (l.pellets > 1) check(`${l.code} pellet mass vs soft-lead sphere`, near(d.pelletGr / (d.repK || 1), d.pelletCheckGr, 0.05), `${d.pelletGr / (d.repK || 1)} vs ${d.pelletCheckGr}`);   // v0.6: representative pellets (repK real pellets each)
}
{
  const sub = BD.loadOf('ammo-9mm-sub'), d = BD.derive(sub);
  const fastest = d.refVelocity + d.velPerMm * (300 - d.refBarrelMm);
  check('9mm subsonic stays subsonic up to a 300 mm barrel', fastest < 343, fastest.toFixed(0));
}
// real-world spot checks of the reference data (energy = 1/2 m v^2)
check('9mm 124 gr at 1150 fps is about 364 ft-lbf', near(BD.energyJ(BD.loadOf('ammo-9mm')) / 1.3558, 364, 0.03));
check('M33 661 gr at 2910 fps is about 12,400 ft-lbf', near(BD.energyJ(BD.loadOf('ammo-50bmg')) / 1.3558, 12430, 0.03));
check('.50 BMG at 29 in barrel is about 2,750 fps (Barrett)', near((BD.loadOf('ammo-50bmg').v + 0.12 * (737 - 1143)) / FPS, 2750, 0.03));
// v052-303: the .303 British loads (ballistics-data-v052.js) against their published velocity table and energies (3 %)
{
  const V52 = require('./ballistics-data-v052.js');
  for (const [code, pts] of Object.entries(V52.TABLES)) {
    const d = BD.derive(BD.loadOf(code));
    const r = S.fly({ bc: d.bc, model: d.dragModel, v0: d.refVelocity, ranges: pts.map(([y]) => y * YD) });
    pts.forEach(([y, v], i) => check(`${code}: v at ${y} yd (published ${v} fps)`, r[i] && near(r[i].v / FPS, v, 0.03), r[i] && (r[i].v / FPS).toFixed(0)));
  }
  for (const [code, e] of Object.entries(V52.ENERGY_FTLB)) check(`${code} energy about ${e} ft-lbf`, near(BD.energyJ(BD.loadOf(code)) / 1.3558, e, 0.03), (BD.energyJ(BD.loadOf(code)) / 1.3558).toFixed(0));
  for (const l of V52.LOADS) check(`${l.code} comp sums to the bullet weight`, near(l.comp[0] + l.comp[1] + l.comp[2], l.bulletGr, 0.01), l.comp.join('+'));
  check('.303 has a black powder load', !!BD.loadOf('ammo-303-bp'));
}
// 0.600 pre.1 (v053-ppsh): the 7.62x25 Tokarev (ballistics-data-v053-762x25.js): the solver against the Sellier & Bellot 85 gr FMJ table
// (1857 fps from its test barrel, G1 0.129), the reference energies and the component weights (3 %)
{
  const T = require('./ballistics-data-v053-762x25.js');
  const r = S.fly({ bc: T.SB_TABLE.bc, model: 'G1', v0: T.SB_TABLE.v0Fps * FPS, ranges: T.SB_TABLE.pts.map(([m]) => m) });
  T.SB_TABLE.pts.forEach(([m, v], i) => check(`S&B 7.62x25 85 gr: v at ${m} m (published ${v} fps)`, r[i] && near(r[i].v / FPS, v, 0.03), r[i] && (r[i].v / FPS).toFixed(0)));
  for (const [code, e] of Object.entries(T.ENERGY_FTLB)) check(`${code} energy about ${e} ft-lbf`, near(BD.energyJ(BD.loadOf(code)) / 1.3558, e, 0.03), (BD.energyJ(BD.loadOf(code)) / 1.3558).toFixed(0));
  for (const l of T.LOADS) check(`${l.code} comp sums to the bullet weight`, near(l.comp[0] + l.comp[1] + l.comp[2], l.bulletGr, 0.01), l.comp.join('+'));
  check('7.62x25 has a black powder load', !!BD.loadOf('ammo-762x25-bp'));
}
// v053-54r: the 7.62x54mmR loads (ballistics-data-v053-54r.js) against their published velocity table and energies (3 %)
{
  const V53 = require('./ballistics-data-v053-54r.js');
  for (const [code, pts] of Object.entries(V53.TABLES)) {
    const d = BD.derive(BD.loadOf(code));
    const r = S.fly({ bc: d.bc, model: d.dragModel, v0: d.refVelocity, ranges: pts.map(([y]) => y * YD) });
    pts.forEach(([y, v], i) => check(`${code}: v at ${y} yd (published ${v} fps)`, r[i] && near(r[i].v / FPS, v, 0.03), r[i] && (r[i].v / FPS).toFixed(0)));
  }
  for (const [code, e] of Object.entries(V53.ENERGY_FTLB)) check(`${code} energy about ${e} ft-lbf`, near(BD.energyJ(BD.loadOf(code)) / 1.3558, e, 0.03), (BD.energyJ(BD.loadOf(code)) / 1.3558).toFixed(0));
  for (const l of V53.LOADS) check(`${l.code} comp sums to the bullet weight`, near(l.comp[0] + l.comp[1] + l.comp[2], l.bulletGr, 0.01), l.comp.join('+'));
  check('7.62x54mmR has a black powder load', !!BD.loadOf('ammo-762x54r-bp'));
  check('7N1 from the SVD 620 mm barrel is about 823 m/s', near(BD.loadOf('ammo-762x54r-match').v - 0.28 * (730 - 620), 823, 0.01));
}
// v053-mauser: the 7.92x57mm Mauser loads (ballistics-data-v053-mauser.js) against their published velocity table and energies (3 %)
{
  const V53 = require('./ballistics-data-v053-mauser.js');
  for (const [code, pts] of Object.entries(V53.TABLES)) {
    const d = BD.derive(BD.loadOf(code));
    const r = S.fly({ bc: d.bc, model: d.dragModel, v0: d.refVelocity, ranges: pts.map(([y]) => y * YD) });
    pts.forEach(([y, v], i) => check(`${code}: v at ${y} yd (published ${v} fps)`, r[i] && near(r[i].v / FPS, v, 0.03), r[i] && (r[i].v / FPS).toFixed(0)));
  }
  for (const [code, e] of Object.entries(V53.ENERGY_FTLB)) check(`${code} energy about ${e} ft-lbf`, near(BD.energyJ(BD.loadOf(code)) / 1.3558, e, 0.03), (BD.energyJ(BD.loadOf(code)) / 1.3558).toFixed(0));
  for (const l of V53.LOADS) check(`${l.code} comp sums to the bullet weight`, near(l.comp[0] + l.comp[1] + l.comp[2], l.bulletGr, 0.01), l.comp.join('+'));
  check('7.92x57 has a black powder load', !!BD.loadOf('ammo-792x57-bp'));
  check('7.92x57 is rimless', !BD.CALIBERS['792x57'].rimmed);
}
console.log(fail ? `${fail} FAILED` : 'ballistics tests passed');
process.exit(fail ? 1 : 0);
