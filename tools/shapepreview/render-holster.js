// v06-holster: offline preview of slung long guns (on the "Back" attachment point) and holstered pistols (on the patched "MaHolster"
// point) with exactly the placement the game uses: config/holster.json + the same local-matrix rule as
// ModernArsenal/src/Holster/HolsterPlacement.cs (T(pos/16) * basis(barrel, up) * S(tp scale) * T(-ref)).
// Usage: node tools/shapepreview/render-holster.js [long,long,...] [pistol] [--anim walk] [--look pitch,yaw] [--bayonet]
//        (v052-gaps: --look turns the head as other players see it, e.g. --look -67.5,43 = looking fully up and left; --bayonet fits the
//        AK-47 / M4A1 bayonet on the muzzle mount)
//        -> tools/shapepreview/out/holster/<long>+<pistol>.png (views: back, right side, front quarter, third-person camera)
//        node tools/shapepreview/render-holster.js sheet   -> every long gun with the M1911 (back + side views)
'use strict';
const fs = require('fs'), path = require('path');
const E = require('./vsemu.js');
const M = E.M;
const OUT = path.join(__dirname, 'out', 'holster');
const A = path.join(E.ROOT, 'ModernArsenal/assets/modernarsenal');
const PLACE = JSON.parse(fs.readFileSync(path.join(A, 'config/holster.json'), 'utf8'));
const MM = E.playerModelMat({ fp: false });

const FACES = [[[1, 0, 0], [0, 0, 0], [0, 1, 0], [1, 1, 0]], [[1, 0, 1], [1, 0, 0], [1, 1, 0], [1, 1, 1]], [[0, 0, 1], [1, 0, 1], [1, 1, 1], [0, 1, 1]],
  [[0, 0, 0], [0, 0, 1], [0, 1, 1], [0, 1, 0]], [[0, 1, 1], [1, 1, 1], [1, 1, 0], [0, 1, 0]], [[0, 0, 0], [1, 0, 0], [1, 0, 1], [0, 0, 1]]];
const COL = { Head: [226, 190, 160], Neck: [210, 170, 140], UpperTorso: [70, 90, 120], LowerTorso: [60, 70, 90], UpperArmR: [80, 100, 130], UpperArmL: [80, 100, 130],
  LowerArmR: [214, 170, 140], LowerArmL: [214, 170, 140], UpperFootR: [70, 70, 70], UpperFootL: [70, 70, 70], LowerFootR: [60, 50, 40], LowerFootL: [60, 50, 40] };
function bodyTris(pose) {
  const tris = [];
  for (const [nm, col] of Object.entries(COL)) {
    const e = pose.elems[nm], m = M.mul(MM, pose.mats[nm]); if (!e) continue;
    const size = [(e.to[0] - e.from[0]) / 16, (e.to[1] - e.from[1]) / 16, (e.to[2] - e.from[2]) / 16];
    for (const c of FACES) { const p = c.map(k => M.pt(m, [k[0] * size[0], k[1] * size[1], k[2] * size[2]]).slice(0, 3)); tris.push({ p: [p[0], p[1], p[2]], col }, { p: [p[0], p[2], p[3]], col }); }
  }
  return tris;
}
const gunCache = {};
const BAYONET = process.argv.includes('--bayonet') ? require('../datagen/gen-v06-bayonet.js').BAYONET_OF : {};
function gun(id) {
  if (gunCache[id]) return gunCache[id];
  const item = JSON.parse(fs.readFileSync(path.join(A, 'itemtypes/gun', id + '.json'), 'utf8'));
  const tex = {}; for (const [k, v] of Object.entries(item.textures || {})) tex[k] = v.base || v;
  const tris = E.tesselate(E.loadShape('modernarsenal:item/gun/' + id), { textures: tex, domain: 'modernarsenal' });
  const sc = (item.tpHandTransform && item.tpHandTransform.scale) || 1;
  const b = E.bounds(tris);   // the bare gun's bounds: the game's reference point ignores attachments
  if (BAYONET[id]) {
    const mp = JSON.parse(fs.readFileSync(path.join(A, 'config/mountpoints', id + '.json'), 'utf8')).muzzleAttach;
    for (const t of E.tesselate(E.loadShape('modernarsenal:item/attachment/' + BAYONET[id]), { domain: 'modernarsenal' })) tris.push(Object.assign({}, t, { p: t.p.map(q => [q[0] + mp[0] / 16, q[1] + mp[1] / 16, q[2] + mp[2] / 16]) }));
  }
  return gunCache[id] = { tris, b, scale: sc, cat: item.attributes.firearm.category };
}
const holsterTris = E.tesselate(E.loadShape('modernarsenal:item/gear/gunholster'), { domain: 'modernarsenal' });

// HolsterPlacement.LocalMatrix
function localMatrix(pos, barrel, up, scale, ref) {
  const nrm = (v) => { const l = Math.hypot(...v); return v.map(x => x / l); };
  const x = nrm(barrel); const u = nrm(up); const d = x[0] * u[0] + x[1] * u[1] + x[2] * u[2];
  const y = nrm([u[0] - d * x[0], u[1] - d * x[1], u[2] - d * x[2]]);
  const z = [x[1] * y[2] - x[2] * y[1], x[2] * y[0] - x[0] * y[2], x[0] * y[1] - x[1] * y[0]];
  const m = [x[0] * scale, x[1] * scale, x[2] * scale, 0, y[0] * scale, y[1] * scale, y[2] * scale, 0, z[0] * scale, z[1] * scale, z[2] * scale, 0, 0, 0, 0, 1];
  for (let i = 0; i < 3; i++) m[12 + i] = (pos[i] || 0) / 16 - (m[i] * ref[0] + m[4 + i] * ref[1] + m[8 + i] * ref[2]);
  return m;
}
// AnimModelMatrix(element owning the AP) * T(ap.pos / 16): the frame the game's renderer starts from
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
function holsterMatrices(pose, g) {
  const s = PLACE.holster; const f = apFrame(pose, s.attachPoint);
  const out = { holster: M.mul(MM, M.mul(f, localMatrix(s.pos, s.barrel, s.up, s.holsterScale, s.holsterRef.map(v => v / 16)))) };
  if (g) out.pistol = M.mul(MM, M.mul(f, localMatrix(s.pos, s.barrel, s.up, g.scale, [g.b.lo[0], g.b.hi[1], (g.b.lo[2] + g.b.hi[2]) / 2])));
  return out;
}
// world at yaw 0: model +X = back... the player looks along +Z here (playerModelMat yaw 0); right = -X
const VIEWS = {
  back: { eye: [0.1, 1.6, -2.4], at: [0, 1.15, 0.3] },
  right: { eye: [-2.5, 1.3, 0.3], at: [0, 1.05, 0.3] },
  frontq: { eye: [-1.6, 1.7, 2.4], at: [0, 1.1, 0.3] },
  tpcam: { eye: [-0.7, 2.3, -2.8], at: [0, 1.4, 0.6] },
  hipright: { eye: [-1.9, 1.0, 0.25], at: [0, 0.8, 0.3] },
  hipback: { eye: [-0.5, 1.1, -1.7], at: [-0.1, 0.8, 0.3] },
};
function draw(cv, vp, longId, pistolId, view, anims) {
  const li = process.argv.indexOf('--look'); const lk = li > 0 ? process.argv[li + 1].split(',').map(Number) : null;
  const pose = E.seraphPose(anims, lk ? { Head: { ry: lk[1] * 0.45, rz: lk[0] * 0.35 }, Neck: { ry: lk[1] * 0.35, rz: lk[0] * 0.4 } } : null);
  const V = VIEWS[view];
  const VP = M.mul(M.perspective(40 * Math.PI / 180, vp[2] / vp[3], 0.05, 100), M.lookAt(V.eye, V.at, V.up || [0, 1, 0]));
  for (let y = vp[1]; y < vp[1] + vp[3]; y++) { for (let x = vp[0]; x < vp[0] + vp[2]; x++) cv.px(x, y, [150, 170, 190]); cv.z.fill(Infinity, y * cv.w + vp[0], y * cv.w + vp[0] + vp[2]); }
  const floor = []; for (let gx = -2; gx < 2; gx++) for (let gz = -2; gz < 2; gz++) { const c = (gx + gz) & 1 ? [110, 130, 90] : [100, 120, 82]; floor.push({ p: [[gx, 0, gz], [gx + 1, 0, gz], [gx + 1, 0, gz + 1]], col: c }, { p: [[gx, 0, gz], [gx + 1, 0, gz + 1], [gx, 0, gz + 1]], col: c }); }
  E.drawMesh(cv, floor, M.ident(), VP, { viewport: vp, ambient: 1 });
  E.drawMesh(cv, bodyTris(pose), M.ident(), VP, { viewport: vp });
  if (longId) { const g = gun(longId); E.drawMesh(cv, g.tris, slungMatrix(pose, g), VP, { viewport: vp, backTint: true }); }
  const pg = pistolId ? gun(pistolId) : null; const hm = holsterMatrices(pose, pg);
  if (pg) E.drawMesh(cv, pg.tris, hm.pistol, VP, { viewport: vp, backTint: true });
  E.drawMesh(cv, holsterTris, hm.holster, VP, { viewport: vp, backTint: true });
  E.text(cv, `${longId || '-'} ${pistolId || '-'} ${view} ${anims.slice(1).join('+')}`, vp[0] + 4, vp[1] + 4, [20, 20, 20], 2);
}
function main() {
  const args = process.argv.slice(2).filter((a, i, all) => !a.startsWith('--') && !(i > 0 && /^--(anim|size|views|look)$/.test(all[i - 1])));
  const ai = process.argv.indexOf('--anim'); const anims = ['idle'].concat(ai > 0 ? process.argv[ai + 1].split(',') : []);
  const si = process.argv.indexOf("--size"); const W = si > 0 ? +process.argv[si + 1] : 300, H = W;
  const vi = process.argv.indexOf("--views"); const VSEL = vi > 0 ? process.argv[vi + 1].split(",") : null;
  fs.mkdirSync(OUT, { recursive: true });
  if (args[0] === 'sheet') {
    const ids = fs.readdirSync(path.join(A, 'itemtypes/gun')).map(f => f.replace('.json', '')).filter(id => gun(id).cat !== 'pistol');
    const views = ['back', 'right'];
    const cv = new E.Canvas(W * views.length * 3, H * Math.ceil(ids.length / 3));
    ids.forEach((id, i) => views.forEach((v, j) => draw(cv, [((i % 3) * views.length + j) * W, Math.floor(i / 3) * H, W, H], id, 'm1911', v, anims)));
    cv.save(path.join(OUT, 'sheet.png'));
    console.log('written', path.join(OUT, 'sheet.png'));
    return;
  }
  const longs = (args[0] || 'm4a1').split(','), pistol = args[1] || 'm1911';
  for (const id of longs) {
    const views = VSEL || Object.keys(VIEWS);
    const cv = new E.Canvas(W * views.length, H);
    views.forEach((v, j) => draw(cv, [j * W, 0, W, H], id, pistol, v, anims));
    const li = process.argv.indexOf('--look');
    const f = path.join(OUT, `${id}+${pistol}${anims.length > 1 ? '-' + anims.slice(1).join('+') : ''}${li > 0 ? '-look' + process.argv[li + 1].replace(/,/g, '_') : ''}.png`);
    cv.save(f);
    console.log('written', f);
  }
}
main();
