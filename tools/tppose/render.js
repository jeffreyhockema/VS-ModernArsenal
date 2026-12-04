// Emulator previews of the third-person gun poses, evaluated the way the game does it: vsemu.js loads the vanilla seraph +
// the mod's patches (patches/player-tppose.json), blends the running animations (idle + the pose, elementWeight / blend modes)
// and poses the gun with its tpHandTransform (tools/tppose/tppose.json) on the RightHand attachment point.
// Usage: node tools/tppose/render.js [gun,gun,...]   -> tools/tppose/out/<gun>.png (rows: states, columns: views)
//        node tools/tppose/render.js sheet          -> tools/tppose/out/sheet-<state>.png (all guns, side + front-quarter views)
'use strict';
const fs = require('fs'), path = require('path');
const E = require('../shapepreview/vsemu.js');
const M = E.M, D2R = E.D2R;
const OUT = path.join(__dirname, 'out');
const TP = JSON.parse(fs.readFileSync(path.join(__dirname, 'tppose.json'), 'utf8')).guns;
const STATES = ['hold', 'aim', 'sprint', 'reload'];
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
const meshCache = {};
function gunTris(id, bayonet) {
  if (bayonet) return bayonetTris(id);
  if (meshCache[id]) return meshCache[id];
  const item = JSON.parse(fs.readFileSync(path.join(E.ROOT, 'ModernArsenal/assets/modernarsenal/itemtypes/gun', id + '.json'), 'utf8'));
  const tex = {}; for (const [k, v] of Object.entries(item.textures || {})) tex[k] = v.base || v;
  return meshCache[id] = E.tesselate(E.loadShape('modernarsenal:item/gun/' + id), { textures: tex, domain: 'modernarsenal' });
}
// v052-gaps: the gun with its bayonet on the muzzle mount (AttachmentRenderer: the bayonet shape's origin is the muzzle tip)
const BAYONET_OF = require('../datagen/gen-v06-bayonet.js').BAYONET_OF;
function bayonetTris(id) {
  const k = id + '+bayonet'; if (meshCache[k]) return meshCache[k];
  const tris = gunTris(id).slice(); const b = BAYONET_OF[id];
  if (b) {
    const mp = JSON.parse(fs.readFileSync(path.join(E.ROOT, 'ModernArsenal/assets/modernarsenal/config/mountpoints', id + '.json'), 'utf8')).muzzleAttach;
    for (const t of E.tesselate(E.loadShape('modernarsenal:item/attachment/' + b), { domain: 'modernarsenal' })) tris.push(Object.assign({}, t, { p: t.p.map(q => [q[0] + mp[0] / 16, q[1] + mp[1] / 16, q[2] + mp[2] / 16]) }));
  }
  return meshCache[k] = tris;
}
// world at yaw 0: right = -X, forward = +Z
const VIEWS = {
  front: { eye: [-0.9, 1.75, 2.3], at: [-0.05, 1.3, 0.2] },
  side: { eye: [-2.6, 1.5, 0.35], at: [0, 1.3, 0.35] },
  back: { eye: [-0.85, 2.05, -2.2], at: [0, 1.4, 0.4] },
  top: { eye: [-0.05, 3.6, 0.35], at: [0, 1.3, 0.36], up: [0, 0, 1] },
};
function draw(cv, vp, id, state, view, frame) {
  const g = TP[id]; const stow = state.startsWith('stow-'); const code = stow ? 'ma-' + state : g[state + 'Animation'];   // stow: the empty hand
  const pose = E.seraphPose(['idle', frame !== undefined ? code + '@' + frame : code]);
  const V = VIEWS[view];
  const VP = M.mul(M.perspective(40 * D2R, vp[2] / vp[3], 0.05, 100), M.lookAt(V.eye, V.at, V.up || [0, 1, 0]));
  for (let y = vp[1]; y < vp[1] + vp[3]; y++) { for (let x = vp[0]; x < vp[0] + vp[2]; x++) cv.px(x, y, [150, 170, 190]); cv.z.fill(Infinity, y * cv.w + vp[0], y * cv.w + vp[0] + vp[2]); }
  const floor = []; for (let gx = -2; gx < 2; gx++) for (let gz = -2; gz < 2; gz++) { const c = (gx + gz) & 1 ? [110, 130, 90] : [100, 120, 82]; floor.push({ p: [[gx, 0, gz], [gx + 1, 0, gz], [gx + 1, 0, gz + 1]], col: c }, { p: [[gx, 0, gz], [gx + 1, 0, gz + 1], [gx, 0, gz + 1]], col: c }); }
  E.drawMesh(cv, floor, M.ident(), VP, { viewport: vp, ambient: 1 });
  E.drawMesh(cv, bodyTris(pose), M.ident(), VP, { viewport: vp });
  if (!stow) E.drawMesh(cv, gunTris(id, state === 'stab'), E.heldItemMatrix(MM, pose, g.tpHandTransform), VP, { viewport: vp, backTint: true });
  E.text(cv, `${id} ${state} ${view}${frame !== undefined ? ' f' + frame : ''}`, vp[0] + 4, vp[1] + 4, [20, 20, 20], 2);
}
function main() {
  const arg = process.argv[2] || 'm4a1,m1911,rpg7';
  const W = 300, H = 300;
  fs.mkdirSync(OUT, { recursive: true });
  // v052-gaps: node tools/tppose/render.js action <stab|draw|stow-long|stow-pistol> <gun> [view,view] [every]  -> out/<gun>-<action>.png (rows: frames)
  if (arg === 'action') {
    const act = process.argv[3] || 'stab', id = process.argv[4] || 'm4a1', views = (process.argv[5] || 'side,front,back').split(','), every = +(process.argv[6] || 2);
    const code = act.startsWith('stow-') ? 'ma-' + act : TP[id][act + 'Animation']; if (!code) throw new Error(id + ' has no ' + act + ' animation');
    const n = E.seraph().animByCode[code].quantityframes; const frames = []; for (let f = 0; f < n; f += every) frames.push(f); if (frames[frames.length - 1] !== n - 1) frames.push(n - 1);
    const cols = Math.min(frames.length, 7), rows = Math.ceil(frames.length / cols);
    const cv = new E.Canvas(W * cols, H * rows * views.length);
    views.forEach((v, j) => frames.forEach((f, i) => draw(cv, [(i % cols) * W, (j * rows + Math.floor(i / cols)) * H, W, H], id, act, v, f)));
    const file = path.join(OUT, id + '-' + act + '.png'); cv.save(file); console.log('written', file);
    return;
  }
  if (arg === 'sheet') {
    const ids = Object.keys(TP);
    for (const st of STATES) {
      const views = ['side', 'front'];
      const cv = new E.Canvas(W * ids.length / 2 * views.length | 0, H * 2);
      ids.forEach((id, i) => views.forEach((v, j) => draw(cv, [((i % 7) * views.length + j) * W, Math.floor(i / 7) * H, W, H], id, st, v)));
      cv.save(path.join(OUT, `sheet-${st}.png`));
    }
    console.log('sheets written to', OUT);
    return;
  }
  for (const id of arg.split(',')) {
    const views = Object.keys(VIEWS);
    const cv = new E.Canvas(W * views.length, H * STATES.length);
    STATES.forEach((st, i) => views.forEach((v, j) => draw(cv, [j * W, i * H, W, H], id, st, v)));
    cv.save(path.join(OUT, id + '.png'));
    console.log('written', path.join(OUT, id + '.png'));
  }
}
main();
