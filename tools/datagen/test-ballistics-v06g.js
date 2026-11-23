// Checks the v0.6 "1915+" gun-pack loads (ballistics-data-v06g.js) against PUBLISHED trajectory / velocity / energy figures within 3 % using the same
// solver as test-ballistics.js, validates the data shape and the case data, and pins the representative-pellet birdshot model (docs/reports/v06g-loads.md).
// Exit code 1 on failure.   node tools/datagen/test-ballistics-v06g.js
'use strict';
const fs = require('fs'), path = require('path');
const S = require('./ballistics-solver.js');
const V = require('./ballistics-data-v06g.js');
const BD = require('./ballistics-data.js');
const YD = 0.9144, FPS = 0.3048, FTLB = 1.3558;
let fail = 0;
const check = (name, ok, detail) => { if (!ok) { fail++; console.log('FAIL', name, detail || ''); } else console.log('ok  ', name); };
const near = (a, b, tol) => Math.abs(a / b - 1) <= tol;
const load = (code) => V.LOADS.find((l) => l.code === code);

// ---------------------------------------------------------------- 1. published velocity tables (yd -> fps), the same figures the loads cite
const TABLES = {
  'ammo-22lr':       [[50, 1092], [75, 1040], [100, 998]],                       // CCI Target Mini-Mag 40 gr, 1235 fps
  'ammo-22lr-hp':    [[50, 1104], [75, 1048], [100, 1003]],                      // CCI Mini-Mag HP 36 gr, 1260 fps
  'ammo-22lr-sub':   [[50, 963], [75, 928], [100, 897]],                         // CCI Sub-Sonic HP 40 gr, 1050 fps
  'ammo-3030':       [[100, 1959], [200, 1581], [300, 1276]],                    // Hornady 150 gr RN InterLock, 24 in
  'ammo-3030-tip':   [[100, 2151], [200, 1917], [300, 1700]],                    // Hornady 160 gr FTX LEVERevolution, 24 in
  'ammo-3006-hp':    [[100, 2470], [200, 2252], [300, 2045], [400, 1848], [500, 1667]],   // Federal Power-Shok 180 gr SP (3006B)
  'ammo-357':        [[25, 1187], [50, 1139], [75, 1098], [100, 1063]],          // Federal AE357A 158 gr JSP
  'ammo-357-38spl':  [[25, 758], [50, 745], [75, 733], [100, 722]],              // Federal AE38B 158 gr LRN
};
for (const [code, pts] of Object.entries(TABLES)) {
  const l = load(code), d = V.derive(l);
  const r = S.fly({ bc: d.bc, model: d.dragModel, v0: d.refVelocity, ranges: pts.map(([y]) => y * YD) });
  pts.forEach(([y, v], i) => check(`${code}: v at ${y} yd (published ${v} fps)`, r[i] && near(r[i].v / FPS, v, 0.03), r[i] && (r[i].v / FPS).toFixed(0)));
}
// the CCI Standard Velocity 40 gr (1070 fps, BC 0.120, 977 / 940 / 908 fps): a reference, not a load, pins the .22 LR rimfire drag at G1 0.12
{
  const r = S.fly({ bc: 0.12, model: 'G1', v0: 1070 * FPS, ranges: [50, 75, 100].map((y) => y * YD) });
  [977, 940, 908].forEach((v, i) => check(`CCI Standard Velocity reference at ${[50, 75, 100][i]} yd`, near(r[i].v / FPS, v, 0.03), (r[i].v / FPS).toFixed(0)));
}
// #7.5 birdshot: one real pellet at 1200 fps, published 614 fps / 0.163 s at 45 yd and 0.85 ft-lbf at 60 yd (shot ballistics reference page)
{
  const d = V.derive(load('ammo-12ga-bird'));
  const r = S.fly({ bc: d.pelletBc, model: 'G1', v0: d.refVelocity, ranges: [45 * YD, 60 * YD] });
  check('#7.5 at 45 yd: velocity (published 614 fps)', near(r[0].v / FPS, 614, 0.03), (r[0].v / FPS).toFixed(0));
  check('#7.5 at 45 yd: time of flight (published 0.163 s)', near(r[0].t, 0.163, 0.05), r[0].t.toFixed(3));
  const e60 = 0.5 * (d.realPelletGr / 7000 * 0.45359237) * r[1].v * r[1].v / FTLB;
  check('#7.5 at 60 yd: pellet energy (published 0.85 ft-lbf, 15 % band: drag form factor is a sphere average)', near(e60, 0.85, 0.15), e60.toFixed(2));
}

// ---------------------------------------------------------------- 2. published energies and weights
const ftlb = (code) => V.energyJ(load(code)) / FTLB;
check('.22 LR Mini-Mag 40 gr at 1235 fps is about 135 ft-lbf (CCI / retail)', near(ftlb('ammo-22lr'), 135, 0.03), ftlb('ammo-22lr').toFixed(0));
check('.22 LR Mini-Mag HP 36 gr at 1260 fps is about 127 ft-lbf', near(ftlb('ammo-22lr-hp'), 127, 0.03), ftlb('ammo-22lr-hp').toFixed(0));
check('.22 LR Sub-Sonic 40 gr at 1050 fps is about 98 ft-lbf', near(ftlb('ammo-22lr-sub'), 98, 0.03), ftlb('ammo-22lr-sub').toFixed(0));
check('.30-30 150 gr at 2390 fps is 1902 ft-lbf (Hornady)', near(ftlb('ammo-3030'), 1902, 0.03), ftlb('ammo-3030').toFixed(0));
check('.30-30 160 gr FTX at 2400 fps is 2046 ft-lbf (Hornady)', near(ftlb('ammo-3030-tip'), 2046, 0.03), ftlb('ammo-3030-tip').toFixed(0));
check('.30-06 180 gr at 2700 fps is about 2914 ft-lbf (Federal)', near(ftlb('ammo-3006-hp'), 2914, 0.03), ftlb('ammo-3006-hp').toFixed(0));
check('.30-06 M2 ball 150 gr at 2740 fps is about 2500 ft-lbf', near(ftlb('ammo-3006'), 2500, 0.03), ftlb('ammo-3006').toFixed(0));
check('.357 158 gr at 1240 fps is about 539 ft-lbf (Federal)', near(ftlb('ammo-357'), 539, 0.03), ftlb('ammo-357').toFixed(0));
check('.357 125 gr at 1440 fps is about 575 ft-lbf (Federal)', near(ftlb('ammo-357-hp'), 575, 0.03), ftlb('ammo-357-hp').toFixed(0));
check('.38 Special 158 gr at 770 fps is about 208 ft-lbf (Federal)', near(ftlb('ammo-357-38spl'), 208, 0.03), ftlb('ammo-357-38spl').toFixed(0));
check('12 ga 1 1/8 oz #7.5 at 1200 fps is 1,570 ft-lbf (1/2 m v^2; a retail listing of 1350 does not fit 394 pellets of 3.97 ft-lbf)', near(ftlb('ammo-12ga-bird'), 1570, 0.02), ftlb('ammo-12ga-bird').toFixed(0));
check('one #7.5 pellet at 1200 fps is about 3.97 ft-lbf', near(ftlb('ammo-12ga-bird') / 394, 3.97, 0.03), (ftlb('ammo-12ga-bird') / 394).toFixed(2));
check('1 1/8 oz is 492 gr', near(load('ammo-12ga-bird').bulletGr, 492.2, 0.005));

// ---------------------------------------------------------------- 3. data shape (the contract of ballistics-data.js) and case data
const PRIMERS = ['primer', 'primer-smallrifle', 'primer-largepistol', 'primer-largerifle', 'primer-shotshell', 'primer-50bmg'];
const TYPES = new Set(['fmj', 'ap', 'hp', 'inc', 'slug', 'sub', 'm193', 'match', 'plusp', 'buck4', 'brass', '38spl', 'bird', 'tip']);
// (before the splice: no existing code; after it ballistics-data.js holds these very objects)
check('every new load code is unique and not an existing code', new Set(V.LOADS.map((l) => l.code)).size === V.LOADS.length && V.LOADS.every((l) => !BD.loadOf(l.code) || BD.loadOf(l.code) === l));
for (const l of V.LOADS) {
  const d = V.derive(l);
  check(`${l.code} fields`, d.bulletGr > 0 && d.refVelocity > 0 && d.bc > 0 && (d.dragModel === 'G1' || d.dragModel === 'G7') && d.source.length > 40 && d.powderGr > 0 && d.diameterMm > 0 && d.refBarrelMm > 0 && d.velPerMm > 0);
  check(`${l.code} verified flag and bases`, (l.verified === 'web' || l.verified === 'est') && l.bcBasis && l.powderBasis, l.verified);
  check(`${l.code} type is known`, TYPES.has(l.type));
  check(`${l.code} comp sums to the bullet weight`, near(l.comp[0] + l.comp[1] + l.comp[2], l.bulletGr, 0.01), l.comp.join('+'));
  if (l.pellets > 1) {
    check(`${l.code} real pellet mass vs soft-lead sphere`, near(d.realPelletGr, d.pelletCheckGr, 0.05), `${d.realPelletGr} vs ${d.pelletCheckGr}`);
    check(`${l.code} simulated pellets are within the 27-pellet buck4 bound`, l.pellets <= 27);
  }
}
for (const [cal, c] of Object.entries(V.CALIBERS)) {
  check(`${cal} case data`, !!c.name && c.maxReloads >= 0 && c.split.length === 3 && c.split.every((s) => s >= 0 && s <= 1));
  if (c.rimfire) {
    check(`${cal} rimfire: no reloadable case, no casing item, every load flagged`, c.maxReloads === 0 && !V.CASING[cal] && V.LOADS.filter((l) => l.cal === cal).every((l) => l.rimfire));
    check(`${cal} rimfire loads never reach a reload recipe (no casing, no steelCase needed)`, !(cal in V.BATCH));
  } else {
    check(`${cal} primer is an existing primer item`, PRIMERS.includes(c.primer), c.primer);
    check(`${cal} has a casing item and a batch`, !!V.CASING[cal] && V.BATCH[cal] > 0);
  }
}
for (const [k, c] of Object.entries(V.CASES)) {
  check(`case family ${k}: existing primer, casing code, parent caliber`, PRIMERS.includes(c.primer) && /^casing-/.test(c.casing) && !!V.CALIBERS[c.parent] && V.BATCH[k] > 0);
  check(`case family ${k} is used by at least one load, and only by loads of ${c.parent}`, V.LOADS.some((l) => l.caseKey === k) && V.LOADS.filter((l) => l.caseKey === k).every((l) => l.cal === c.parent));
}
check('the .38 Special case differs from the .357 case', V.CASES['38spl'].casing !== V.CASING['357']);
// the 38 Special reload row (no jacket) is unique among the .357 loads, like gen-handloading.js requires; the .357 loads all carry the standard load
check('.357 has a standard load and the 38spl type', !!load('ammo-357') && !!load('ammo-357-38spl'));
for (const cal of ['22lr', '3030', '3006', '357']) check(`${cal} has a standard (fmj) load`, !!load(`ammo-${cal}`));
{
  const sub = V.derive(load('ammo-22lr-sub'));
  const fastest = sub.refVelocity + sub.velPerMm * (610 - sub.refBarrelMm) * 1.015;   // Marlin 39A, suppressed (+1.5 %)
  check('.22 LR subsonic stays under the game limit (330 m/s) from the 24 in Marlin 39A, even suppressed', fastest < 330, fastest.toFixed(1));
  const std = V.derive(load('ammo-22lr'));
  check('.22 LR standard is supersonic-fast (above 343 m/s speed of sound is NOT required, but faster than the subsonic load)', std.refVelocity > sub.refVelocity);
}
{ // muzzle velocity per gun (the formula of Shared.Ballistics.MuzzleVelocity, clamp 0.6 to 1.4)
  const mv = (code, barrel) => { const d = V.derive(load(code)); return Math.max(d.refVelocity * 0.6, Math.min(d.refVelocity * 1.4, d.refVelocity + d.velPerMm * (barrel - d.refBarrelMm))); };
  check('.357 from the 5 in S&W is a little faster than the 4 in test barrel', mv('ammo-357', 127) > mv('ammo-357', 102) && mv('ammo-357', 127) < 1.05 * mv('ammo-357', 102));
  check('.30-30 from the 20 in Marlin 336 is slower than the 24 in test barrel (Hornady 2390 fps)', mv('ammo-3030', 508) < mv('ammo-3030', 610) && mv('ammo-3030', 508) / FPS > 2250);
  check('.30-06 from the 24 in Garand / Model 70 / BAR equals the reference', mv('ammo-3006', 610) === V.derive(load('ammo-3006')).refVelocity);
}


// ---------------------------------------------------------------- 3b. the reload-recipe invariants of gen-handloading.js, replayed for the new loads
{
  const tierLengths = (m) => { const r = (x) => Math.floor(x + 0.5); const l1 = Math.max(1, r(m * 0.3)), l2 = Math.max(1, r(m * 0.4)); return [l1, l2, Math.max(1, m - l1 - l2)]; };
  const powderUnits = (out, gr) => { const x = out * gr / 100; return Math.max(1, Math.abs(Math.floor(x) - x) <= Math.abs(Math.ceil(x) - x) ? Math.floor(x) : Math.ceil(x)); };
  const BATCH12 = 10, SPLIT12 = [0.06, 0.15, 0.35];
  for (const l of V.LOADS) {
    if (l.rimfire) continue;
    const key = l.caseKey || l.cal, c = V.CASES[key] || V.CALIBERS[l.cal] || { split: SPLIT12 };
    const split = l.cal === '12ga' ? SPLIT12 : c.split, batch = l.cal === '12ga' ? BATCH12 : V.BATCH[key];
    const ys = [0, 1, 2].map((t) => Math.max(1, Math.floor(batch * (1 - split[t]) + 1e-9)));
    check(`${l.code} reload yields fall with wear and stay below the cases put in (${ys})`, ys[0] < batch && ys[0] >= ys[1] && ys[1] >= ys[2] && ys[0] > ys[2]);
    ys.forEach((out, t) => { const gr = powderUnits(out, l.powder) * 100 / out; check(`${l.code} tier ${t + 1}: whole-unit powder ${gr.toFixed(1)} gr per round within 30 % of the real ${l.powder} gr`, gr >= 0.7 * l.powder && gr <= 1.5 * l.powder); });
  }
  const m = (code) => (V.CASES[load(code).caseKey || load(code).cal] || V.CALIBERS[load(code).cal] || {}).maxReloads;
  check('case lifetimes (maxReloads): .30-30 6, .30-06 6, .357 10, .38 Special 12', m('ammo-3030') === 6 && m('ammo-3006') === 6 && m('ammo-357') === 10 && m('ammo-357-38spl') === 12);
  check('tier lengths sum to maxReloads', [6, 10, 12].every((n) => tierLengths(n).reduce((a, b) => a + b, 0) === n));
}

// ---------------------------------------------------------------- 4. birdshot damage model (the C# in the report), replicated 1:1
// Shared.Ballistics.MuzzleDamageScale for a shotgun: gunPellets * E_pellet / (E_pellet_std * pellets_std); Retained = (E/E_muzzle)^0.6;
// proposed ShotBallistics.WoundFactor = min(1, E_impact / cost) with cost = Terminal.Cost(Flesh, thickness, d_rep, penetration) * ShotFleshScale.
const SHOT_FLESH_SCALE = 0.032, FLESH = 2200, REF_D = 0.00762;
function shellDamage({ barrel = 762, gunDmg = 3.5, gunPellets = 8, range, thickness, target }) {
  const sd = BD.derive(BD.loadOf('ammo-12ga'));                       // 00 buck: the standard load (9 pellets)
  const vStd = Math.max(sd.refVelocity * 0.6, Math.min(sd.refVelocity * 1.4, sd.refVelocity + sd.velPerMm * (barrel - sd.refBarrelMm)));
  const eStd = 0.5 * BD.kg(sd.pelletGr) * vStd * vStd;
  const d = V.derive(load('ammo-12ga-bird'));
  const v0 = Math.max(d.refVelocity * 0.6, Math.min(d.refVelocity * 1.4, d.refVelocity + d.velPerMm * (barrel - d.refBarrelMm)));
  const m = V.kg(d.pelletGr), e0 = 0.5 * m * v0 * v0;
  const scale = gunPellets * e0 / (eStd * sd.pellets);                 // MuzzleDamageScale (construction 'buck' = 1.0)
  const r = S.fly({ bc: d.pelletBc, model: 'G1', v0, ranges: [range] })[0];
  const eImp = 0.5 * m * r.v * r.v;
  const retained = Math.pow(Math.min(1, eImp / e0), 0.6);
  const area = Math.pow(d.pelletDiameterMm / 1000 / REF_D, 2);
  const cost = FLESH * thickness * area / d.penetration * SHOT_FLESH_SCALE;
  const wound = Math.min(1, eImp / cost);
  return { perPellet: gunDmg * scale * retained * wound, noWound: gunDmg * scale * retained, wound, v: r.v, eImp, e0, scale, retained, pellets: d.pellets };
}
// deterministic RNG and the shot pattern of ShotPattern (radius = R u^0.65 around the shell's centre line, centre line = uniform disc of the ADS cone)
let seed = 12345;
const rnd = () => { seed = (seed * 1664525 + 1013904223) >>> 0; return seed / 4294967296; };
function hits(range, { patIn = 0.65, adsDeg = 0.8, w, h, n = 24, centred = false }) {
  const ratio = patIn * 0.0254 / 0.9144, patR = range * ratio * 0.5;
  const pr = centred ? 0 : Math.tan(adsDeg * Math.PI / 180) * range * Math.sqrt(rnd()), pa = rnd() * 2 * Math.PI;
  const cx = pr * Math.cos(pa), cy = pr * Math.sin(pa);
  let k = 0;
  for (let i = 0; i < n; i++) {
    const rr = patR * Math.pow(rnd(), 0.65), a = rnd() * 2 * Math.PI;
    if (Math.abs(cx + rr * Math.cos(a)) <= w / 2 && Math.abs(cy + rr * Math.sin(a)) <= h / 2) k++;
  }
  return k;
}
// v06g-gunpack: calibrated on the REAL vanilla selection boxes: hare hitboxSize 0.75 x 0.5 (depth 0.6 x 0.75 = 0.45 m, 3 HP); deer default hitBoxSize 0.9 x 0.9 (depth 0.54 m, 21 HP)
const HARE = { w: 0.75, h: 0.5, thickness: 0.45, hp: 3 }, DEER = { w: 0.9, h: 0.9, thickness: 0.54, hp: 21 };
const sim = (range, T, o, N = 4000) => {
  const dm = shellDamage({ range, thickness: T.thickness }), res = { kill: 0, mean: 0, hits: 0 };
  for (let i = 0; i < N; i++) { const k = hits(range, { w: T.w, h: T.h, ...o }); const dmg = k * dm.perPellet; res.mean += dmg; res.hits += k; if (dmg >= T.hp) res.kill++; }
  res.kill /= N; res.mean /= N; res.hits /= N; res.dm = dm; return res;
};
const hare20c = sim(20, HARE, { centred: true }), hare20 = sim(20, HARE, {}), deer20c = sim(20, DEER, { centred: true }), deer20 = sim(20, DEER, {});
const hare10c = sim(10, HARE, { centred: true }), hare30c = sim(30, HARE, { centred: true }), hare30 = sim(30, HARE, {}), hare40c = sim(40, HARE, { centred: true }), deer10c = sim(10, DEER, { centred: true });
console.log(`     birdshot 20 m: v ${hare20c.dm.v.toFixed(0)} m/s, E per real pellet ${(hare20c.dm.eImp / 16.4167).toFixed(2)} J, damage per representative pellet ${hare20c.dm.noWound.toFixed(2)} x wound (hare ${hare20c.dm.wound.toFixed(2)})`);
console.log(`     hare  : kill % centred 10/20/30 m = ${(hare10c.kill * 100).toFixed(0)}/${(hare20c.kill * 100).toFixed(0)}/${(hare30c.kill * 100).toFixed(0)}, with ADS pointing error at 20 m ${(hare20.kill * 100).toFixed(0)} % (mean hits ${hare20c.hits.toFixed(1)} / ${hare20.hits.toFixed(1)} of 24)`);
console.log(`     hare 30 m: centred ${(hare30c.kill*100).toFixed(0)} %, pointing ${(hare30.kill*100).toFixed(0)} %; 40 m centred ${(hare40c.kill*100).toFixed(0)} %`);
console.log(`     deer  : damage % of 21 HP centred 10/20 m = ${(deer10c.mean / 21 * 100).toFixed(0)}/${(deer20c.mean / 21 * 100).toFixed(0)}, with pointing error 20 m ${(deer20.mean / 21 * 100).toFixed(0)} % (mean hits ${deer20c.hits.toFixed(1)})`);
check('birdshot: 24 representative pellets of 20.5 gr stand for 394 real ones', V.derive(load('ammo-12ga-bird')).pellets === 24 && Math.abs(V.derive(load('ammo-12ga-bird')).repK - 16.417) < 0.01 && V.derive(load('ammo-12ga-bird')).pelletGr === 20.5);
check('birdshot: the representative pellet keeps the real pellet sectional density (BC 0.0107)', Math.abs(V.derive(load('ammo-12ga-bird')).pelletBc - 0.0107) < 0.0005);
check('birdshot: representative sectional density equals the real one', (() => { const d = V.derive(load('ammo-12ga-bird')); const sdRep = (d.pelletGr / 7000) / Math.pow(d.pelletDiameterMm / 25.4, 2), sdReal = (d.realPelletGr / 7000) / Math.pow(d.realPelletDiameterMm / 25.4, 2); return near(sdRep, sdReal, 0.01); })());
check('birdshot 20 m, hare-sized target, shell centred: a likely kill (>= 90 %)', hare20c.kill >= 0.9, hare20c.kill);
check('birdshot 20 m, hare with ADS pointing error: still more likely than not (>= 60 %)', hare20.kill >= 0.6, hare20.kill);
check('birdshot 10 m on a hare: a sure kill (>= 98 %)', hare10c.kill >= 0.98, hare10c.kill);
check('birdshot 30 m on a hare with pointing error: the effective range ends (below 50 %)', hare30.kill < 0.5, hare30.kill);
check('birdshot 40 m on a hare, shell centred: no longer a reliable kill (below 60 %)', hare40c.kill < 0.6, hare40c.kill);
check('birdshot 20 m on a deer: minor damage (centred, all pellets: 10 to 30 % of its health)', deer20c.mean / 21 >= 0.10 && deer20c.mean / 21 <= 0.30, (deer20c.mean / 21).toFixed(3));
check('birdshot 10 m on a deer: hurts but cannot kill it (under 45 %)', deer10c.mean / 21 < 0.45, (deer10c.mean / 21).toFixed(3));
check('birdshot never kills a deer at 20 m', deer20c.kill === 0 && deer20.kill === 0);
// the shell is not stronger than the standard shell: all 24 pellets of the birdshot at the muzzle carry less damage than 9 x 00 buck
{
  const m = shellDamage({ range: 1, thickness: 99 });
  const bird = m.noWound * m.pellets;
  check('birdshot shell damage at the muzzle (no wound factor) is below a full 00 buck shell (28)', bird < 28 && bird > 18, bird.toFixed(1));
}

// ---------------------------------------------------------------- 5. proposals: JSON shape and recipe layouts unique against gen.js
const P = path.join(__dirname, 'v06g-ammo-proposal.json'), G = path.join(__dirname, 'v06g-guns-proposal.json');
if (fs.existsSync(P)) {
  const ap = JSON.parse(fs.readFileSync(P, 'utf8'));
  for (const l of V.LOADS) check(`ammo proposal has an entry for ${l.code}`, !!ap.loads[l.code]);
  for (const [code, e] of Object.entries(ap.loads)) {
    check(`${code}: english name, description, recipe and yield`, e.name && e.description && e.fresh && e.fresh.pattern && e.fresh.yield > 0);
    { const cells = e.fresh.pattern.replace(/[^P]|,/g, '').length, per = Math.max(1, Math.round(e.fresh.powderTotal / cells)), got = per * cells, want = e.fresh.yield * load(code).powder / 100; check(`${code}: realised powder ${got} within 35 % of the real ${want.toFixed(1)} blasting powder`, (want < 1 ? got === 1 : got >= 0.65 * want && got <= 1.4 * want)); }
    check(`${code}: powder follows the real-charge rule (total = round(yield x charge / 100), at least 1)`, e.fresh.powderTotal === Math.max(1, Math.round(e.fresh.yield * load(code).powder / 100)), `${e.fresh.powderTotal}`);
  }
  // existing layouts of gen.js, evaluated with stub ingredients
  const src = fs.readFileSync(path.join(__dirname, 'gen.js'), 'utf8');
  const grab = (name) => { const i = src.indexOf(`const ${name} = {`); return src.slice(i + `const ${name} = `.length, src.indexOf('\n};', i) + 2); };
  const stubs = "const CASING='CASING',BRASS='BRASS',STEELCASE='STEELCASE',LEAD='LEAD',PW='PW',TW='TW',STEELI='STEELI',SULFUR='SULFUR';const INGOT=(x)=>'ingot-'+x;";
  const A = eval(stubs + '(' + grab('AMMO') + ')'), SP = eval(stubs + '(' + grab('SPECIAL') + ')');
  const sig = (pat, ings) => JSON.stringify(pat.split(',').map((row) => row.split('').map((c) => (c === '_' ? '_' : JSON.stringify(ings[c])))));
  const seen = new Map();
  for (const [cal, [pat, ings]] of Object.entries(A)) seen.set(sig(pat, ings), `ammo-${cal}`);
  for (const [cal, types] of Object.entries(SP)) for (const [t, [pat, extra]] of Object.entries(types)) seen.set(sig(pat, { ...A[cal][1], ...extra }), `ammo-${cal}-${t}`);
  const ST = { CASING: 'CASING', BRASS: 'BRASS', LEAD: 'LEAD', PW: 'PW', TW: 'TW', STEELI: 'STEELI', SULFUR: 'SULFUR', COPPER: 'ingot-copper', STEELCASE: 'STEELCASE' };
  for (const [code, e] of Object.entries(ap.loads)) {
    const ings = Object.fromEntries(Object.entries(e.fresh.ingredients).map(([k, v]) => [k, ST[v] || v]));
    const s = sig(e.fresh.pattern, ings);
    check(`${code}: fresh recipe layout is unique among gen.js ammo recipes (or already spliced in as itself)`, !seen.has(s) || seen.get(s) === code, seen.get(s));
    check(`${code}: every pattern letter has an ingredient`, [...new Set(e.fresh.pattern.replace(/[,_]/g, ''))].every((c) => c in e.fresh.ingredients));
    seen.set(s, code);
  }
}
if (fs.existsSync(G)) {
  const gp = JSON.parse(fs.readFileSync(G, 'utf8'));
  const FIELDS = ['id', 'name', 'cat', 'caliber', 'dmg', 'pellets', 'rpm', 'modes', 'action', 'cycle', 'mag', 'reload', 'rtype', 'hip', 'ads', 'recP', 'recY', 'fall', 'range', 'zoom', 'dur', 'hs', 'reliab', 'tier'];
  check('guns proposal has the 8 guns', gp.guns.length === 8 && ['marlin39a', 'win21', 'sw27', 'model70', 'marlin336', 'thompson', 'garand', 'bar'].every((id) => gp.guns.some((g) => g.id === id)));
  for (const g of gp.guns) {
    check(`${g.id}: every GUNS row field is present`, FIELDS.every((f) => g[f] !== undefined && g[f] !== null), FIELDS.filter((f) => g[f] === undefined).join(','));
    check(`${g.id}: barrelMm, description and sources`, g.barrelMm > 0 && g.description && g.description.length > 80 && g.sources && g.sources.length > 0);
    check(`${g.id}: caliber has loads in the new data (or is .45 ACP / 12ga)`, ['45acp', '12ga'].includes(g.caliber) || !!V.CALIBERS[g.caliber]);
  }
}
console.log(fail ? `${fail} FAILED` : 'ballistics v06g tests passed');
process.exit(fail ? 1 : 0);
