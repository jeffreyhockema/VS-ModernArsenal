// Point-mass exterior-ballistics solver (G1 / G7) for the handbook "Ballistics & loads" tables (0.5).
// It uses the standard published drag tables (the G1 and G7 reference-projectile Cd vs Mach tables of the Ingalls / McCoy tradition that
// JBM, GNU Exterior Ballistics, Hornady 4DOF "G-model" output and the Army/Aberdeen tables are built on), the same retardation law
// the in-game simulator is specified to use:
//     a_drag = (pi / 8) * rho * v^2 * Cd(Mach) / BC_SI          BC_SI = BC[lb/in^2] * 703.0696 kg/m^2
//     rho = 1.225 kg/m^3, speed of sound 343 m/s (loads.json "atmosphere"), g = 9.80665 m/s^2, no wind, flat fire.
// Cross-check after the merge against the C# simulator: node tools/datagen/ballistics-solver.js prints a reference table; the unit
// tests (tests/ModernArsenal.Tests/BallisticsDataTests.cs) pin this solver to published points within ~3 %.
'use strict';

// [Mach, Cd] G1 reference projectile
const G1 = [[0, .2629], [.05, .2558], [.1, .2487], [.15, .2413], [.2, .2344], [.25, .2278], [.3, .2214], [.35, .2155], [.4, .2104], [.45, .2061], [.5, .2032], [.55, .2020], [.6, .2034], [.7, .2165], [.725, .2230], [.75, .2313], [.775, .2417], [.8, .2546], [.825, .2706], [.85, .2901], [.875, .3136], [.9, .3415], [.925, .3734], [.95, .4084], [.975, .4448], [1, .4805], [1.025, .5136], [1.05, .5427], [1.075, .5677], [1.1, .5883], [1.125, .6053], [1.15, .6191], [1.2, .6393], [1.25, .6518], [1.3, .6589], [1.35, .6621], [1.4, .6625], [1.45, .6607], [1.5, .6573], [1.55, .6528], [1.6, .6474], [1.65, .6413], [1.7, .6347], [1.75, .628], [1.8, .621], [1.85, .6141], [1.9, .6072], [1.95, .6003], [2, .5934], [2.05, .5867], [2.1, .5804], [2.15, .5743], [2.2, .5685], [2.25, .563], [2.3, .5577], [2.35, .5527], [2.4, .5481], [2.45, .5438], [2.5, .5397], [2.6, .5325], [2.7, .5264], [2.8, .5211], [2.9, .5168], [3, .5133], [3.1, .5105], [3.2, .5084], [3.3, .5067], [3.4, .5054], [3.5, .504], [3.6, .503], [3.7, .5022], [3.8, .5016], [3.9, .501], [4, .5006], [4.2, .4998], [4.4, .4995], [4.6, .4992], [4.8, .499], [5, .4988]];
// [Mach, Cd] G7 reference projectile
const G7 = [[0, .1198], [.05, .1197], [.1, .1196], [.15, .1194], [.2, .1193], [.25, .1194], [.3, .1194], [.35, .1194], [.4, .1193], [.45, .1193], [.5, .1194], [.55, .1193], [.6, .1194], [.65, .1197], [.7, .1202], [.725, .1207], [.75, .1215], [.775, .1226], [.8, .1242], [.825, .1266], [.85, .1306], [.875, .1368], [.9, .1464], [.925, .166], [.95, .2054], [.975, .2993], [1, .3803], [1.025, .4015], [1.05, .4043], [1.075, .4034], [1.1, .4014], [1.125, .3987], [1.15, .3955], [1.2, .3884], [1.25, .381], [1.3, .3732], [1.35, .3657], [1.4, .358], [1.45, .351], [1.5, .344], [1.55, .3376], [1.6, .3315], [1.65, .326], [1.7, .3209], [1.75, .316], [1.8, .3117], [1.85, .3078], [1.9, .3042], [1.95, .301], [2, .298], [2.05, .2951], [2.1, .2922], [2.15, .2892], [2.2, .2864], [2.25, .2835], [2.3, .2807], [2.35, .2779], [2.4, .2752], [2.45, .2725], [2.5, .2697], [2.55, .267], [2.6, .2643], [2.65, .2615], [2.7, .2588], [2.75, .2561], [2.8, .2533], [2.85, .2506], [2.9, .2479], [2.95, .2451], [3, .2424], [3.1, .2368], [3.2, .2313], [3.3, .2258], [3.4, .2205], [3.5, .2154], [3.6, .2106], [3.7, .206], [3.8, .2017], [3.9, .1975], [4, .1935], [4.2, .1861], [4.4, .1793], [4.6, .173], [4.8, .1672], [5, .1618]];

const TABLES = { G1, G7 };
const RHO = 1.225, SOUND = 343, G = 9.80665, LB_IN2 = 703.0696, GR_KG = 0.00006479891, FT = 0.3048;

function cd(model, mach) {
  const t = TABLES[model];
  if (!t) throw new Error('unknown drag model ' + model);
  if (mach <= t[0][0]) return t[0][1];
  if (mach >= t[t.length - 1][0]) return t[t.length - 1][1];
  let lo = 0, hi = t.length - 1;
  while (hi - lo > 1) { const mid = (lo + hi) >> 1; if (t[mid][0] <= mach) lo = mid; else hi = mid; }
  const f = (mach - t[lo][0]) / (t[hi][0] - t[lo][0]);
  return t[lo][1] + f * (t[hi][1] - t[lo][1]);
}

// Integrates a flat-fire trajectory from the muzzle along the bore line (launch angle theta radians above horizontal).
// Returns samples at the requested ranges (m): { range, t, v, drop (m below the bore line, positive down), y (m, absolute) }.
function fly({ bc, model = 'G1', v0, ranges, theta = 0, rho = RHO, sound = SOUND, dt = 0.0005 }) {
  const bcSI = bc * LB_IN2, k = (Math.PI / 8) * rho / bcSI;
  let x = 0, y = 0, vx = v0 * Math.cos(theta), vy = v0 * Math.sin(theta), t = 0;
  const out = [], rs = [...ranges].sort((a, b) => a - b);
  let i = 0;
  while (i < rs.length && t < 60) {
    const v = Math.hypot(vx, vy);
    const a = k * v * cd(model, v / sound);   // a_drag = k * v^2 * Cd  =>  per unit velocity: k * v * Cd
    // RK2 (midpoint) step
    const ax1 = -a * vx, ay1 = -a * vy - G;
    const vxm = vx + ax1 * dt / 2, vym = vy + ay1 * dt / 2, vm = Math.hypot(vxm, vym), am = k * vm * cd(model, vm / sound);
    const ax2 = -am * vxm, ay2 = -am * vym - G;
    const nx = x + vxm * dt, ny = y + vym * dt;
    const nvx = vx + ax2 * dt, nvy = vy + ay2 * dt;
    if (nx >= rs[i]) {   // interpolate to the exact range
      const f = (rs[i] - x) / (nx - x);
      const yy = y + f * (ny - y), vvx = vx + f * (nvx - vx), vvy = vy + f * (nvy - vy), tt = t + f * dt;
      out.push({ range: rs[i], t: tt, v: Math.hypot(vvx, vvy), y: yy, drop: rs[i] * Math.tan(theta) - yy });
      i++; continue;
    }
    x = nx; y = ny; vx = nvx; vy = nvy; t += dt;
    if (Math.hypot(vx, vy) < 20) break;
  }
  return out;
}

const energyJ = (massKg, v) => 0.5 * massKg * v * v;
const grToKg = (gr) => gr * GR_KG;

module.exports = { G1, G7, cd, fly, energyJ, grToKg, RHO, SOUND, G, FT };

if (require.main === module) {
  // reference table for the lead's cross-check against the C# simulator
  const cases = [['M193 55gr G1 .243', .243, 'G1', 965], ['M855 62gr G7 .151', .151, 'G7', 920], ['168gr SMK G1 .462', .462, 'G1', 808], ['175gr M118LR G7 .250', .25, 'G7', 792], ['M33 .50 G1 .62', .62, 'G1', 838]];
  for (const [n, bc, m, v0] of cases) {
    const r = fly({ bc, model: m, v0, ranges: [100, 200, 300, 500, 1000] });
    console.log(n.padEnd(22), r.map((s) => `${s.range}m v=${s.v.toFixed(0)} drop=${(s.drop * 100).toFixed(0)}cm t=${s.t.toFixed(3)}`).join(' | '));
  }
}
