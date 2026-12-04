// v052-gaps: clip check of slung long guns against the head, neck and upper arms, with exactly the placement the game uses
// (config/holster.json + HolsterPlacement.LocalMatrix, as tools/shapepreview/render-holster.js) and, for the AK-47 and the M4A1, the
// bayonet fitted (AttachmentRenderer draws it on the muzzle mount; the sling reference point stays the bare gun's bounds centre, as
// in SlungGunRenderer.BoundsOf).
//
// Poses: standing (idle), crouching (sneakidle), walking (walk), crouch-walking (sneakwalk) and sprinting (sprint), every 2nd frame,
// alone and with a pistol held (the usual case with a rifle on the back: hold and aim pose of the pistol group), and every 4th frame
// with the head turned the way other players see it (EntityHeadController: Head degOffZ = 0.35 x HeadPitch, Neck 0.4 x; degOffY 0.45 /
// 0.35 x HeadYaw; HeadPitch = 0.75 x look pitch, at most 69 deg; HeadYaw at most 43 deg): looking fully up / down, half up / down,
// left / right and the four diagonals.
// Measure: points sampled on every gun triangle (corners, edge points, centre) tested against each body box; the depth of a point
// inside a box is its distance to the nearest face. Reported in shape pixels (1/16 block). Pass: no point deeper than LIMIT_PX into the
// head, the neck or a shoulder (a sling strap brushes the shoulder in real life too, a stock through the cheek does not).
// Usage: node tools/shapepreview/holster-clip.js [gun,gun,...] [--json] [--by-pose]     exit 1 when a gun fails
'use strict';
const fs = require('fs'), path = require('path');
const E = require('./vsemu.js');
const M = E.M;
const A = path.join(E.ROOT, 'ModernArsenal/assets/modernarsenal');
const PLACE = JSON.parse(fs.readFileSync(path.join(A, 'config/holster.json'), 'utf8'));
// --delta dx,dy,dz (shape px) and --barrel x,y,z / --up x,y,z: try another sling placement without regenerating config/holster.json
(function () {
  const arg = (f) => { const i = process.argv.indexOf(f); return i > 0 ? process.argv[i + 1].split(',').map(Number) : null; };
  const d = arg('--delta'); if (d) PLACE.sling.pos = PLACE.sling.pos.map((v, i) => v + d[i]);
  const b = arg('--barrel'); if (b) PLACE.sling.barrel = b;
  const u = arg('--up'); if (u) PLACE.sling.up = u;
})();
const MM = E.playerModelMat({ fp: false });
const BAYONET_OF = require('../datagen/gen-v06-bayonet.js').BAYONET_OF;
const TP = JSON.parse(fs.readFileSync(path.join(__dirname, '../tppose/tppose.json'), 'utf8'));
// regions: a body element, optionally only a slice of its box along its local Y (0 = elbow end, 1 = shoulder joint for the upper arms).
// The shoulders are the upper 40 % of the upper arms; the whole upper arm is reported too (info: in a sprint the arm swings back through
// the space beside the torso where any long gun on the back hangs; a real arm brushes a slung rifle there as well).
const REGIONS = { Head: ['Head', 0, 1], Neck: ['Neck', 0, 1], ShoulderR: ['UpperArmR', 0.6, 1], ShoulderL: ['UpperArmL', 0.6, 1], ArmR: ['UpperArmR', 0, 1], ArmL: ['UpperArmL', 0, 1],
  Torso: ['UpperTorso', 0, 1], Hips: ['LowerTorso', 0, 1], LegR: ['UpperFootR', 0, 1], LegL: ['UpperFootL', 0, 1] };
const CHECK = ['Head', 'Neck', 'ShoulderR', 'ShoulderL'];   // pass / fail
const INFO = ['ArmR', 'ArmL', 'Torso', 'Hips', 'LegR', 'LegL'];   // info only: how deep the gun lies in the back, the hips and the thighs
const LIMIT_PX = 0.5;

function gun(id, withBayonet) {
  const item = JSON.parse(fs.readFileSync(path.join(A, 'itemtypes/gun', id + '.json'), 'utf8'));
  const tex = {}; for (const [k, v] of Object.entries(item.textures || {})) tex[k] = v.base || v;
  const bare = E.tesselate(E.loadShape('modernarsenal:item/gun/' + id), { textures: tex, domain: 'modernarsenal' });
  const b = E.bounds(bare);
  let tris = bare;
  if (withBayonet && BAYONET_OF[id]) {
    const mp = JSON.parse(fs.readFileSync(path.join(A, 'config/mountpoints', id + '.json'), 'utf8')).muzzleAttach;
    tris = bare.concat(E.tesselate(E.loadShape('modernarsenal:item/attachment/' + BAYONET_OF[id]), { domain: 'modernarsenal' })
      .map(t => Object.assign({}, t, { p: t.p.map(q => [q[0] + mp[0] / 16, q[1] + mp[1] / 16, q[2] + mp[2] / 16]) })));
  }
  return { id, tris, b, scale: (item.tpHandTransform && item.tpHandTransform.scale) || 1, cat: item.attributes.firearm.category };
}
// HolsterPlacement.LocalMatrix (same as render-holster.js)
function localMatrix(pos, barrel, up, scale, ref) {
  const nrm = (v) => { const l = Math.hypot(...v); return v.map(x => x / l); };
  const x = nrm(barrel); const u = nrm(up); const d = x[0] * u[0] + x[1] * u[1] + x[2] * u[2];
  const y = nrm([u[0] - d * x[0], u[1] - d * x[1], u[2] - d * x[2]]);
  const z = [x[1] * y[2] - x[2] * y[1], x[2] * y[0] - x[0] * y[2], x[0] * y[1] - x[1] * y[0]];
  const m = [x[0] * scale, x[1] * scale, x[2] * scale, 0, y[0] * scale, y[1] * scale, y[2] * scale, 0, z[0] * scale, z[1] * scale, z[2] * scale, 0, 0, 0, 0, 1];
  for (let i = 0; i < 3; i++) m[12 + i] = (pos[i] || 0) / 16 - (m[i] * ref[0] + m[4 + i] * ref[1] + m[8 + i] * ref[2]);
  return m;
}
function apFrame(pose, code) {
  for (const [nm, e] of Object.entries(pose.elems)) {
    const ap = (e.attachmentpoints || []).find(a => a.code === code);
    if (ap) return M.T(pose.mats[nm], +ap.posX / 16, +ap.posY / 16, +ap.posZ / 16);
  }
  return null;
}
function slungMatrix(pose, g) {
  const s = PLACE.sling; let pos = s.pos.slice();
  const add = (s.categoryPos || {})[g.cat]; if (add) pos = pos.map((v, i) => v + add[i]);
  const ref = [0, 1, 2].map(i => (g.b.lo[i] + g.b.hi[i]) / 2);
  return M.mul(MM, M.mul(apFrame(pose, s.attachPoint), localMatrix(pos, s.barrel, s.up, g.scale, ref)));
}
// inverse of an affine 4x4 (column-major)
function inv(m) {
  const a = m[0], b = m[4], c = m[8], d = m[1], e = m[5], f = m[9], g = m[2], h = m[6], i = m[10];
  const A0 = e * i - f * h, B0 = -(d * i - f * g), C0 = d * h - e * g, det = a * A0 + b * B0 + c * C0;
  const r = [A0 / det, B0 / det, C0 / det, 0, -(b * i - c * h) / det, (a * i - c * g) / det, -(a * h - b * g) / det, 0,
    (b * f - c * e) / det, -(a * f - c * d) / det, (a * e - b * d) / det, 0, 0, 0, 0, 1];
  const t = M.dir(r, [m[12], m[13], m[14]]); r[12] = -t[0]; r[13] = -t[1]; r[14] = -t[2];
  return r;
}
function samples(p) {
  const out = [p[0], p[1], p[2]], N = 4;
  for (const [u, v] of [[0, 1], [1, 2], [2, 0]]) for (let k = 1; k < N; k++) { const t = k / N; out.push(p[u].map((x, j) => x + (p[v][j] - x) * t)); }
  out.push([0, 1, 2].map(j => (p[0][j] + p[1][j] + p[2][j]) / 3));
  return out;
}
function pointsOf(g) {   // sample points of every triangle, deduplicated, cached per gun
  if (g.points) return g.points;
  const seen = new Map();
  for (const t of g.tris) for (const q of samples(t.p)) seen.set(q.map(v => v.toFixed(4)).join(','), q);
  return g.points = [...seen.values()];
}
function depthIn(pose, gm, g) {
  const res = {};
  for (const nm of CHECK.concat(INFO)) {
    const [el, y0, y1] = REGIONS[nm];
    const e = pose.elems[el]; if (!e) continue;
    const full = [(e.to[0] - e.from[0]) / 16, (e.to[1] - e.from[1]) / 16, (e.to[2] - e.from[2]) / 16];
    const size = [full[0], full[1] * (y1 - y0), full[2]];
    const toLocal = M.mul(M.T(M.ident(), 0, -full[1] * y0, 0), M.mul(inv(M.mul(MM, pose.mats[el])), gm));
    // cull: the box centre in gun space and its radius there (the gun matrix may scale)
    const c = M.pt(inv(toLocal), [size[0] / 2, size[1] / 2, size[2] / 2]);
    const sc = Math.hypot(toLocal[0], toLocal[1], toLocal[2]) || 1;
    const r2 = Math.pow(Math.hypot(...size) / 2 / sc, 2);
    let worst = 0, at = null, atBox = null;
    for (const q of pointsOf(g)) {
      const dx = q[0] - c[0], dy = q[1] - c[1], dz = q[2] - c[2];
      if (dx * dx + dy * dy + dz * dz > r2) continue;
      const l = M.pt(toLocal, q);
      const dd = Math.min(l[0], size[0] - l[0], l[1], size[1] - l[1], l[2], size[2] - l[2]);
      if (dd > worst) { worst = dd; at = q; atBox = l; }
    }
    res[nm] = worst * 16;
    // where on the gun (0..1 of its bare bounds: x = stock..muzzle, y = bottom..top, z)
    if (at) res['@' + nm] = [0, 1, 2].map(i => ((at[i] - g.b.lo[i]) / (g.b.hi[i] - g.b.lo[i])).toFixed(2)).join('/')
      + ' box ' + [0, 1, 2].map(i => (atBox[i] / size[i]).toFixed(2)).join('/');
  }
  return res;
}
const POSES = [['standing', ['idle'], 50], ['crouching', ['sneakidle'], 35], ['walking', ['walk'], 25], ['crouch-walking', ['sneakwalk'], 40], ['sprinting', ['sprint'], 24]];
function poseSets() {
  const pistolHold = TP.m1911 && TP.m1911.holdAnimation, pistolAim = TP.m1911 && TP.m1911.aimAnimation;
  const sets = [];
  const looks = [];
  for (const pitch of [-67.5, -35, 0, 35, 67.5]) for (const yaw of [-43, 0, 43]) if (pitch || yaw) looks.push({ pitch, yaw });
  for (const [name, codes, frames] of POSES) {
    for (let f = 0; f < frames; f += 2) {
      sets.push({ name, f, anims: codes.map(c => c + '@' + f) });
      if (f % 4 === 0) for (const l of looks) sets.push({ name: name + ' look ' + l.pitch + '/' + l.yaw, f, anims: codes.map(c => c + '@' + f),
        offs: { Head: { ry: l.yaw * 0.45, rz: l.pitch * 0.35 }, Neck: { ry: l.yaw * 0.35, rz: l.pitch * 0.4 } } });
      if (pistolHold) sets.push({ name: name + '+pistol', f, anims: codes.map(c => c + '@' + f).concat([pistolHold]) });
      if (pistolAim) sets.push({ name: name + '+pistol aim', f, anims: codes.map(c => c + '@' + f).concat([pistolAim]) });
    }
  }
  return sets;
}
function main() {
  const args = process.argv.slice(2).filter((a, i, all) => !a.startsWith('--') && !(i > 0 && /^--(delta|barrel|up)$/.test(all[i - 1])));
  const all = fs.readdirSync(path.join(A, 'itemtypes/gun')).map(f => f.replace('.json', ''))
    .filter(id => JSON.parse(fs.readFileSync(path.join(A, 'itemtypes/gun', id + '.json'), 'utf8')).attributes.firearm.category !== 'pistol');
  const ids = args[0] ? args[0].split(',') : all;
  const sets = poseSets().map(s => Object.assign(s, { pose: E.seraphPose(s.anims, s.offs) }));
  const report = []; let fail = 0;
  for (const id of ids) for (const bay of BAYONET_OF[id] ? [false, true] : [false]) {
    const g = gun(id, bay);
    const worst = {}; const where = {}; const byPose = {};
    for (const s of sets) {
      const d = depthIn(s.pose, slungMatrix(s.pose, g), g);
      const m = Math.max(...CHECK.map(nm => d[nm] || 0)); if (!(byPose[s.name] >= m)) byPose[s.name] = m;
      for (const nm of CHECK.concat(INFO)) { const v = d[nm]; if (!(worst[nm] >= v)) { worst[nm] = v; where[nm] = s.name + '@' + s.f + (d['@' + nm] ? ' gun ' + d['@' + nm] : ''); } }
    }
    const max = Math.max(...CHECK.map(nm => worst[nm]));
    const ok = max <= LIMIT_PX; if (!ok) fail++;
    report.push({ gun: id + (bay ? '+bayonet' : ''), ok, worst, where });
    const cols = CHECK.map(nm => `${nm} ${worst[nm].toFixed(2)}${worst[nm] > LIMIT_PX ? ' (' + where[nm] + ')' : ''}`).join(', ')
      + ' | info ' + INFO.map(nm => `${nm} ${worst[nm].toFixed(2)}`).join(', ');
    if (process.argv.includes('--by-pose')) for (const [n, v] of Object.entries(byPose)) if (v > 0.05) console.log('     ', n.padEnd(40), v.toFixed(2));
    console.log(`${ok ? 'ok  ' : 'CLIP'} ${(id + (bay ? '+bayonet' : '')).padEnd(18)} ${cols}`);
  }
  console.log(`${report.length - fail}/${report.length} clear (limit ${LIMIT_PX} px, ${sets.length} poses)`);
  if (process.argv.includes('--json')) fs.writeFileSync(path.join(__dirname, 'out', 'holster-clip.json'), JSON.stringify(report, null, 1));
  process.exitCode = fail ? 1 : 0;
}
if (require.main === module) main();
module.exports = { PLACE, gun, poseSets, depthIn, slungMatrix, CHECK, INFO, BAYONET_OF, A };
