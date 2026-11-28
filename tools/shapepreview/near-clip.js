#!/usr/bin/env node
// v051-hands3: near-plane clipping check of the first-person view model. Geometry closer to the eye than the camera's near plane is cut
// away by the GPU; a solid (gun box, glove, sleeve) that crosses the near plane INSIDE the view frustum shows its cut open there (the
// interior or the far faces, a flat-edged hole in the stock / hand). This finds every triangle that crosses the near plane and measures
// the part of its cut line that lies inside the frustum, in pixels of a 1280 x 720 frame.
//   node tools/shapepreview/near-clip.js [gun ...] [--ads 1] [--sprint 0] [--fov 70] [--verbose]
// Near plane (decompiled VintagestoryLib ClientMain.OnFowChanged): ZNear = clamp(0.1 - fov / 90 / 25, 0.025, 0.1) with fov = the world
// FOV in degrees, which ADS narrows (AdsController: fov' = round(2 atan(tan(fov / 2) / zoom)), zoom = 1 + (adsZoom - 1) * smoothstep(ads)).
// The view-model projection (ViewModelRenderer: Set3DProjection with the view-model FOV) uses the same ZNear. Default world FOV 70; a
// player with a narrower FOV has a farther near plane (base 50: about 0.083 blocks at ADS).
'use strict';
const VE = require('./viewmodel-emu.js'), ARMS = require('./arms-emu.js'), E = require('./vsemu.js');
const M = E.M, D2R = E.D2R;
const smooth = x => x * x * (3 - 2 * x);

/** ZNear (blocks) at ADS weight `ads` for a gun with attributes.firearm.adsZoom `zoom` and the player's world FOV `fov` */
function zNear(zoom, ads, fov = 70) {
  const z = 1 + (Math.max(1, zoom || 1) - 1) * smooth(Math.max(0, Math.min(1, ads || 0)));
  const f = Math.max(1, Math.min(fov, Math.round(2 * Math.atan(Math.tan(fov * 0.5 * D2R) / z) / D2R)));
  return Math.max(0.025, Math.min(0.1, 0.1 - f / 90 / 25));
}

let armMeshes = null;
/** cut length (px, 1280x720) of every solid crossing the near plane inside the frustum: { gun, arms, near, worst: [[name, px], ...] } */
function nearClip(S, st = { ads: 1 }, opt = {}) {
  if (!armMeshes) armMeshes = ARMS.boneMeshes(ARMS.OUTFITS.field);
  const ev = VE.evaluate(S, { ammo: 5, ...st });
  const n = zNear(S.item.attributes.firearm && S.item.attributes.firearm.adsZoom, st.ads, opt.fov || 70);
  const tv = Math.tan(ev.fov * D2R / 2), th = tv * 16 / 9, H = 360, W = 640;
  const sets = [];
  sets.push(['gun', S.meshes.body, ev.m]);
  for (const p of Object.keys(S.G.parts)) if (!ev.hidden(p)) sets.push(['gun', S.meshes[p], ev.partMats[p]]);
  if (!opt.noArms) {
    const restL = S.G.leftRest || (S.gl && S.G.anchors.gripLgl ? 'gripLgl' : S.foregrip && S.G.anchors.gripLfg ? 'gripLfg' : 'gripL');
    const motion = M.T(M.ident(), ev.mot.pos[0], ev.mot.pos[1], -ev.mot.pos[2]);
    const res = ARMS.solve({ CFG: VE.CFG, cat: S.cat, gun: ev.m, partMats: ev.partMats, anchors: S.G.anchors, restL, scale: S.G.scale, motion, clip: ev.C, t: st.t || 0, sprint: smooth(st.sprint || 0), ads: smooth(st.ads || 0), adsShoulder: S.G.adsShoulder });
    for (const h of ['R', 'L']) for (const [b, m] of Object.entries(res[h].mats)) if (armMeshes[b]) sets.push(['arms', armMeshes[b], m, h + ':' + b]);
  }
  const out = { gun: 0, arms: 0, near: n, worst: {} };
  for (const [kind, tris, m, label] of sets) for (const t of tris) {
    const v = t.p.map(p => M.pt(m, p)), d = v.map(q => -q[2]);
    if (Math.min(...d) >= n || Math.max(...d) <= n) continue;
    const pts = [];   // the triangle's cut line on the plane d = n
    for (let i = 0; i < v.length; i++) {
      const a = v[i], b = v[(i + 1) % v.length], da = d[i], db = d[(i + 1) % v.length];
      if ((da - n) * (db - n) < 0) { const k = (n - da) / (db - da); pts.push([a[0] + (b[0] - a[0]) * k, a[1] + (b[1] - a[1]) * k]); }
    }
    if (pts.length < 2) continue;
    // clip the segment to the frustum rectangle at the near plane (|x| <= n th, |y| <= n tv), Liang-Barsky
    let [p0, p1] = pts, t0 = 0, t1 = 1; const dx = p1[0] - p0[0], dy = p1[1] - p0[1], X = n * th, Y = n * tv;
    let ok = true;
    for (const [pp, qq] of [[-dx, p0[0] + X], [dx, X - p0[0]], [-dy, p0[1] + Y], [dy, Y - p0[1]]]) {
      if (Math.abs(pp) < 1e-12) { if (qq < 0) { ok = false; break; } continue; }
      const r = qq / pp; if (pp < 0) { if (r > t1) { ok = false; break; } t0 = Math.max(t0, r); } else { if (r < t0) { ok = false; break; } t1 = Math.min(t1, r); }
    }
    if (!ok || t1 <= t0) continue;
    const px = Math.hypot(dx * (t1 - t0) / X * W, dy * (t1 - t0) / Y * H);
    out[kind] += px;
    const key = label || t.name; out.worst[key] = (out.worst[key] || 0) + px;
  }
  out.worst = Object.entries(out.worst).sort((a, b) => b[1] - a[1]).slice(0, 6).map(([k, v]) => [k, Math.round(v)]);
  out.gun = Math.round(out.gun); out.arms = Math.round(out.arms);
  return out;
}

if (require.main === module) {
  const args = process.argv.slice(2);
  const num = (k, d) => { const i = args.indexOf('--' + k); if (i < 0) return d; const v = +args[i + 1]; args.splice(i, 2); return v; };
  const ads = num('ads', 1), sprint = num('sprint', 0), fov = num('fov', 70), verbose = args.includes('--verbose');
  const ids = args.filter(a => !a.startsWith('--'));
  for (const id of ids.length ? ids : require('./wrist-audit.js').LONG) {
    const r = nearClip(VE.gunSetup(id), { ads, sprint }, { fov });
    console.log(id.padEnd(10), 'near', (r.near * 32).toFixed(2), 'u  cut px gun', String(r.gun).padStart(5), ' arms', String(r.arms).padStart(5), verbose ? JSON.stringify(r.worst) : '');
  }
}
module.exports = { nearClip, zNear };
