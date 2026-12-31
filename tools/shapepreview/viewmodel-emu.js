// CoD-style first-person view model emulator. Mirrors ModernArsenal/src/Firearms/Client/ViewModel/* exactly (same config
// file, same pose / clip / part math), so what it renders is what the custom FP renderer draws (minus lighting details).
// Usage:
//   node tools/shapepreview/viewmodel-emu.js [gun ...] [--att reddot,extmag]   -> tools/shapepreview/out/vm/<gun>.png
//   node tools/shapepreview/viewmodel-emu.js sheet                              -> out/vm/sheet-hip.png (all guns, hip)
//   node tools/shapepreview/viewmodel-emu.js attsheet                           -> out/vm/sheet-attachments.png (side / hip / ADS)
// Every tile is a 16:9 screen; the white cross is the crosshair; the yellow dot is where the muzzle flash is spawned
// (ViewModelAnimator.EyePoint: rescaled from the view-model FOV to the world FOV) and must sit on the drawn muzzle.
'use strict';
const fs = require('fs'), path = require('path');
const E = require('./vsemu.js');
const M = E.M, D2R = E.D2R;
const A = path.join(E.ROOT, 'ModernArsenal/assets/modernarsenal');
const OUT = path.join(__dirname, 'out', 'vm');
const readJson = p => JSON.parse(fs.readFileSync(p, 'utf8'));
const CFG = readJson(path.join(A, 'config/viewmodel.json'));
const GRIP_ELEMS = ['pistol_grip', 'grip_frame', 'stock_wrist', 'grip_rear'];
const WORLD_FOV = 70;
const ARMS = require('./arms-emu.js');

// ------------------------------------------------------------------ config (same merge rules as ViewModelConfig.cs)
function catCfg(cat) { return CFG.categories[cat] || CFG.categories.rifle; }
function gunCfg(id, cat) {
  const c = catCfg(cat), g = (CFG.guns || {})[id] || {};
  return {
    scale: g.scale ?? c.scale ?? 0.5, sightHeight: g.sightHeight ?? c.sightHeight ?? 1, adsDist: g.adsDist ?? c.adsDist ?? 0.2, adsFov: g.adsFov ?? c.adsFov ?? null,   // v051-hands3: adsFov
    pivot: g.pivot || c.pivot || [0.1, 0, 0], hip: g.hip || c.hip, sprint: g.sprint || c.sprint, kick: Object.assign({}, c.kick, g.kick),
    shellPose: g.shellPose || c.shellPose, clips: Object.assign({}, c.clips, g.clips), sounds: Object.assign({}, c.sounds, g.sounds),
    hipAlign: g.hipAlign !== undefined ? g.hipAlign : c.hipAlign ?? null,   // v06p-pistols (null on a gun = off)
    sight: g.sight || null, adsParts: g.adsParts || {}, adsShoulder: g.adsShoulder || null, adsClipDamp: g.adsClipDamp ?? 0, anchors: g.anchors || {}, leftRest: g.leftRest || null, parts: g.parts || {}, parents: g.parents || {}, pivots: g.pivots || {}, emptyLock: g.emptyLock || {}, emptyHide: g.emptyHide || [], noHoldOpen: g.noHoldOpen || [], attachClips: g.attachClips || {}, attachHip: g.attachHip || {}, slideTravel: g.slideTravel ?? c.slideTravel ?? 1.5,
  };
}

// ------------------------------------------------------------------ clip sampling (ViewModelConfig.cs: VmTrack.Sample)
const EASE = {
  linear: x => x, in: x => x * x, out: x => 1 - (1 - x) * (1 - x), inout: x => x * x * (3 - 2 * x), snap: x => (x < 1 ? 0 : 1),
  back: x => { const c = 1.70158; const y = x - 1; return 1 + (c + 1) * y * y * y + c * y * y; },
};
function normTrack(keys) {
  const out = []; let pos = [0, 0, 0], rot = [0, 0, 0], hide = null;
  if (!keys || !keys.length) return out;
  if (keys[0].t > 0) out.push({ t: 0, pos, rot, ease: 'inout', hide: null });
  for (const k of keys) { pos = k.pos || pos; rot = k.rot || rot; out.push({ t: k.t, pos, rot, ease: k.ease || 'inout', hide: k.hide === undefined ? null : k.hide }); }
  return out;
}
function sampleTrack(keys, t) {
  if (!keys.length) return { pos: [0, 0, 0], rot: [0, 0, 0], hidden: false };
  let hidden = false; for (const k of keys) { if (k.t <= t && k.hide !== null) hidden = k.hide; }
  if (t <= keys[0].t) return { pos: keys[0].pos, rot: keys[0].rot, hidden };
  for (let i = 0; i + 1 < keys.length; i++) {
    const a = keys[i], b = keys[i + 1];
    if (t <= b.t) {
      const span = b.t - a.t, x = span <= 1e-6 ? 1 : (t - a.t) / span, e = EASE[b.ease] ? EASE[b.ease](x) : EASE.inout(x);
      return { pos: a.pos.map((v, j) => v + (b.pos[j] - v) * e), rot: a.rot.map((v, j) => v + (b.rot[j] - v) * e), hidden };
    }
  }
  const l = keys[keys.length - 1]; return { pos: l.pos, rot: l.rot, hidden };
}
function clip(name) {
  const c = CFG.clips[name]; if (!c) return null;
  const parts = {}; for (const [k, v] of Object.entries(c.parts || {})) parts[k] = normTrack(v);
  return { gun: normTrack(c.gun), parts, actionUnit: c.actionUnit, events: c.events || [], hands: c.hands || null, grip: c.grip === true };   // v06p-pistols: grip
}

// ------------------------------------------------------------------ gun setup (ViewModelMeshes.cs: part split, grip, sight)
function gunSetup(id, atts = []) {
  const nade = id.startsWith('grenade-');   // grenade view model (GrenadeViewModel.cs): no mount points, category "grenade"
  const item = readJson(path.join(A, nade ? 'itemtypes/grenade.json' : 'itemtypes/gun/' + id + '.json'));
  const cat = nade ? 'grenade' : item.attributes.firearm.category, G = gunCfg(id, cat);
  const mp = nade ? { optic: [8, 8, 8], muzzle: [8, 9.4, 8], eject: [8, 8, 8] } : readJson(path.join(A, 'config/mountpoints', id + '.json'));
  const tex = {}; for (const [k, v] of Object.entries((nade ? item.texturesByType[id] : item.textures) || {})) tex[k] = v.base || v;
  const shape = E.loadShape(nade ? 'modernarsenal:item/grenade/' + id.slice(8) : 'modernarsenal:item/gun/' + id);
  const all = E.tesselate(shape, { textures: tex, domain: 'modernarsenal' });
  const partOf = n => { for (const [p, names] of Object.entries(G.parts)) for (const s of names) if (s === n || (s.endsWith('*') && n.startsWith(s.slice(0, -1)))) return p; return null; };
  const meshes = { body: [] }; for (const p of Object.keys(G.parts)) meshes[p] = [];
  for (const t of all) { const p = partOf(t.name); (p ? meshes[p] : meshes.body).push(t); }
  // attachments: optic / muzzle / underbarrel on the body, extmag on the mag part (moves with it)
  let sightH = G.sightHeight, opticOn = false, noHoldOpen = false;
  const slotOf = { reddot: 'optic', acog: 'optic', scope: 'optic', suppressor: 'muzzleAttach', extmag: 'magazine', drum50: 'magazine', foregrip: 'underbarrel', laser: 'underbarrel', m203: 'underbarrel' };   // v06-launchers: m203
  for (const a of atts) {
    const ap = readJson(path.join(A, 'itemtypes/attachment', a + '.json')).attributes.attachment, own = (ap.gunModels || {})[id];   // v0.700: the extended magazine has a model per gun
    const at = own ? E.tesselate(E.loadShape(own.shape), { textures: tex, domain: 'modernarsenal' }) : E.tesselate(E.loadShape('modernarsenal:item/attachment/' + a), { domain: 'modernarsenal' });
    const mount = mp[slotOf[a]]; if (!mount && !own) continue;
    const k = (ap.scaleByCategory || {})[cat] || 1;   // v0.700: smaller on a pistol
    if (!own) for (const t of at) t.p = t.p.map(p => p.map((v, i) => v * k + mount[i] / 16));
    // v0.700: a magazine attachment rides the mag part; the elements it replaces (hideGunElements, or per gun) come off the model
    const hide = (own ? own.hide : ap.hideGunElements) || [];
    if (hide.length) for (const p of Object.keys(meshes)) meshes[p] = meshes[p].filter(t => !hide.includes(t.name));
    (slotOf[a] === 'magazine' && meshes.mag ? meshes.mag : meshes.body).push(...at);
    if (slotOf[a] === 'magazine') { Object.assign(G.clips, G.attachClips['attachment-' + a] || {}); noHoldOpen = G.noHoldOpen.includes('attachment-' + a); }
    const sh = (CFG.opticSightHeight || {})['attachment-' + a]; if (sh !== undefined && !item.attributes.firearm.integralScope) { sightH = sh; opticOn = true; }
  }
  // grip: GRIP_ELEMS bounds centre at 65 % height (same as derive-transforms.js / ViewModelMeshes.GripPoint)
  let grip = null;
  for (const n of GRIP_ELEMS) { const sel = all.filter(t => t.name === n); if (!sel.length) continue; const b = E.bounds(sel); grip = [(b.lo[0] + b.hi[0]) / 2, b.lo[1] + (b.hi[1] - b.lo[1]) * 0.65, (b.lo[2] + b.hi[2]) / 2]; break; }
  if (!grip) { const b = E.bounds(all); grip = [b.lo[0] + (b.hi[0] - b.lo[0]) * 0.35, (b.lo[1] + b.hi[1]) / 2, (b.lo[2] + b.hi[2]) / 2]; }
  // sight point: per-gun "sight" (shape units, iron sights / integral scope axis) unless an optic attachment is mounted
  const sight = G.sight && !opticOn ? G.sight.map(v => v / 16) : [mp.optic[0] / 16, (mp.optic[1] + sightH) / 16, mp.optic[2] / 16];
  const pivots = {};
  for (const p of Object.keys(G.parts)) {
    if (G.pivots[p]) pivots[p] = G.pivots[p].map(v => v / 16);
    else if (meshes[p].length) { const b = E.bounds(meshes[p]); pivots[p] = [0, 1, 2].map(i => (b.lo[i] + b.hi[i]) / 2); } else pivots[p] = [0, 0, 0];
  }
  // v0.600 fix2 (ViewModelMeshes / VmGunConfig.AddAttachHip): the fitted attachments' "attachHip" offsets are added to the hip pose
  const ah = atts.map(a => G.attachHip['attachment-' + a]).filter(Boolean);
  if (ah.length) G.hip = { pos: G.hip.pos.map((v, i) => ah.reduce((q, o) => q + ((o.pos || [])[i] || 0), v)), rot: G.hip.rot.map((v, i) => ah.reduce((q, o) => q + ((o.rot || [])[i] || 0), v)) };
  const foregrip = atts.includes('foregrip'), gl = atts.includes('m203');   // v06-launchers: gl = M203 fitted (left hand on gripLgl)
  return { id, cat, G, item, mp, meshes, grip, sight, pivots, muzzle: mp.muzzle, eject: mp.eject, foregrip, gl, noHoldOpen, hipPoint: hipPoint(G, cat) };
}
/** v06p-pistols: hand-normalized hip pose (ViewModelConfig.ResolveHipPoint / HipGripAlign.cs): the hip and sprint poses place the gun by
 *  hipPoint = hand - (refHand - refSight) (shape units; hand = gripR palm centre = wrist + x * 1.65 * handScale), so every gun's firing
 *  hand lands where the reference gun's does; null = the sight. */
function hipPoint(G, cat) {
  const ref = G.hipAlign && (CFG.guns || {})[G.hipAlign], a = G.anchors.gripR;
  if (!ref || !a || !a.pos || !ref.anchors || !ref.anchors.gripR || !ref.sight) return null;
  const arms = CFG.arms || {}, hs = ((arms.categories || {})[cat] || {}).handScale ?? arms.handScale ?? 1;
  const hand = an => { const x = an.x || [0, 0, 0], l = Math.hypot(...x); return l < 1e-6 ? an.pos.slice() : an.pos.map((v, i) => v + x[i] * 1.65 * hs / l); };
  const h = hand(a), rh = hand(ref.anchors.gripR);
  return h.map((v, i) => v - (rh[i] - ref.sight[i]));
}

// ------------------------------------------------------------------ pose (ViewModelAnimator.ComputePose)
const lerp = (a, b, t) => a + (b - a) * t, lerp3 = (a, b, t) => a.map((v, i) => lerp(v, b[i], t));
const smooth = x => x * x * (3 - 2 * x);
/** state: { ads, sprint, crouch, raise, clip, t, ammo, kick, motion: {pos:[r,u,f], rot:[yaw,pitch,roll]} } */
function evaluate(S, st) {
  const G = S.G, s = G.scale;
  // Gun-local frame: origin at the rear sight, x = muzzle, y = up, z = right side, blocks (true size). Poses place the SIGHT.
  const adsPos = [0, 0, G.adsDist];                                       // full ADS: sight on the view axis, bore parallel
  const ae = smooth(st.ads || 0), sw = smooth(st.sprint || 0);
  let pos = lerp3(G.hip.pos, adsPos, ae), rot = lerp3(G.hip.rot, [0, 0, 0], ae);
  pos = lerp3(pos, G.sprint.pos, sw); rot = lerp3(rot, G.sprint.rot, sw);
  pos = [pos[0], pos[1] - CFG.motion.crouchDrop * (st.crouch || 0) * (1 - ae), pos[2]];
  const raise = 1 - smooth(st.raise ?? 1); pos[1] -= 0.22 * raise; rot = [rot[0], rot[1], rot[2] - 35 * raise];
  // gun-local animation offset (clip gun track + shell pose + kick)
  let aPos = [0, 0, 0], aRot = [0, 0, 0];
  const parts = {};
  if (G.shellPose && st.shell) { aPos = lerp3(aPos, G.shellPose.pos, smooth(st.shell)); aRot = lerp3(aRot, G.shellPose.rot, smooth(st.shell)); }
  const C = st.clip ? clip(st.clip) : null;
  if (C) {
    const g = sampleTrack(C.gun, st.t), cd = 1 - (G.adsClipDamp || 0) * ae;   // v051-hands3: adsClipDamp (the clip's gun track damped at ADS)
    aPos = aPos.map((v, i) => v + g.pos[i] * cd); aRot = aRot.map((v, i) => v + g.rot[i] * cd);
    for (const [p, keys] of Object.entries(C.parts)) {
      const r = sampleTrack(keys, st.t);
      const k = p === 'action' && C.actionUnit === 'slideTravel' ? G.slideTravel : 1;
      parts[p] = { pos: r.pos.map(v => v * k), rot: r.rot, hidden: r.hidden };
    }
  }
  if (S.cat === 'pistol' && !(C && C.parts.action)) { const lock = st.ammo === 0 ? 1 : (st.blowback || 0); if (lock) parts.action = { pos: [-G.slideTravel * lock, 0, 0], rot: [0, 0, 0], hidden: false }; }
  if (S.G.parts.warhead && st.ammo === 0 && !(C && C.parts.warhead)) parts.warhead = { pos: [0, 0, 0], rot: [0, 0, 0], hidden: true };
  // v06g-mech: empty-gun state (ViewModelAnimator: emptyLock offsets, emptyHide parts) for parts the clip does not move
  if (st.ammo === 0 && !S.noHoldOpen) for (const p of Object.keys(S.G.parts)) if (!(C && C.parts[p]) && (G.emptyLock[p] || G.emptyHide.includes(p))) parts[p] = { pos: G.emptyLock[p] || [0, 0, 0], rot: [0, 0, 0], hidden: G.emptyHide.includes(p) };
  // v051-hands3: ADS part offsets (ViewModelAnimator / VmAdsPart: weight smoothstep((adsE - from) / (1 - from)), added to the part offset)
  for (const [p, a] of Object.entries(G.adsParts)) {
    const from = Math.max(0, Math.min(0.95, a.from || 0)); if (!(ae > from) || !S.G.parts[p]) continue;
    const w = smooth(Math.min(1, (ae - from) / (1 - from))), cur = parts[p] || { pos: [0, 0, 0], rot: [0, 0, 0], hidden: false };
    parts[p] = { ...cur, pos: cur.pos.map((v, i) => v + (a.pos || [0, 0, 0])[i] * w), rot: cur.rot.map((v, i) => v + (a.rot || [0, 0, 0])[i] * w) };
  }
  const k = st.kick || 0;
  aPos[0] -= G.kick.back * k; aRot[2] += G.kick.pitch * k; aRot[0] += G.kick.roll * k * (st.kickRollSign || 1);
  const mot = st.motion || { pos: [0, 0, 0], rot: [0, 0, 0] };
  // ---- matrix (eye space, GL: x right, y up, -z forward)
  let m = M.ident();
  m = M.T(m, pos[0] + mot.pos[0], pos[1] + mot.pos[1], -(pos[2] + mot.pos[2]));
  m = M.RY(m, mot.rot[0] * D2R); m = M.RX(m, mot.rot[1] * D2R); m = M.RZ(m, mot.rot[2] * D2R);
  m = M.RY(m, 90 * D2R);                                                   // gun-local -> eye (muzzle +X -> -Z)
  m = M.RY(m, rot[1] * D2R); m = M.RZ(m, rot[2] * D2R); m = M.RX(m, rot[0] * D2R);
  m = M.T(m, aPos[0], aPos[1], aPos[2]);
  // v06p-pistols: the placed point (HipGripAlign.Blend): the hand-normalized hip point at the hip / sprint, the sight at full ADS
  const sp = S.hipPoint ? S.hipPoint.map((v, i) => S.sight[i] + (v / 16 - S.sight[i]) * (1 - ae)) : S.sight;
  const pv = [0, 1, 2].map(i => s * (S.grip[i] - sp[i]) + G.pivot[i]); m = M.T(m, pv[0], pv[1], pv[2]);
  m = M.RY(m, aRot[1] * D2R); m = M.RZ(m, aRot[2] * D2R); m = M.RX(m, aRot[0] * D2R);
  m = M.T(m, -pv[0], -pv[1], -pv[2]);
  m = M.S(m, s, s, s);
  m = M.T(m, -sp[0], -sp[1], -sp[2]);
  const partMats = {};
  const partMat = p => {
    if (partMats[p]) return partMats[p];
    const base = S.G.parents[p] ? partMat(S.G.parents[p]) : m;
    const a = parts[p]; if (!a) return (partMats[p] = base);
    const q = S.pivots[p];
    let pm = M.T(base, a.pos[0] / 16, a.pos[1] / 16, a.pos[2] / 16);
    pm = M.T(pm, q[0], q[1], q[2]); pm = M.RY(pm, a.rot[1] * D2R); pm = M.RZ(pm, a.rot[2] * D2R); pm = M.RX(pm, a.rot[0] * D2R); pm = M.T(pm, -q[0], -q[1], -q[2]);
    return (partMats[p] = pm);
  };
  for (const p of Object.keys(S.G.parts)) partMat(p);
  const hidden = p => (parts[p] && parts[p].hidden) || (S.G.parents[p] && hidden(S.G.parents[p]));
  return { m, partMats, hidden, fov: lerp(CFG.fov, G.adsFov ?? CFG.adsFov, ae), C, mot };   // v051-hands3: per-gun / category adsFov
}
/** ViewModelAnimator.EyePoint: shape point -> [right, up, forward] blocks in the WORLD-fov frame (what the FX code uses). */
function fxPoint(ev, shapePt, worldFov = WORLD_FOV) {
  const p = M.pt(ev.m, shapePt.map(v => v / 16));
  const k = Math.tan(worldFov * D2R / 2) / Math.tan(ev.fov * D2R / 2);
  return [p[0] * k, p[1] * k, -p[2]];
}

// ------------------------------------------------------------------ drawing
function drawTile(cv, vp, S, st, label) {
  const ev = evaluate(S, st);
  for (let y = vp[1]; y < vp[1] + vp[3]; y++) { const c = y < vp[1] + vp[3] / 2 ? [122, 160, 205] : [92, 116, 70]; for (let x = vp[0]; x < vp[0] + vp[2]; x++) cv.px(x, y, c); }
  for (let i = vp[1]; i < vp[1] + vp[3]; i++) cv.z.fill(Infinity, i * cv.w + vp[0], i * cv.w + vp[0] + vp[2]);
  let proj = M.perspective(ev.fov * D2R, vp[2] / vp[3], 0.069, 1000);
  if (st.cam) proj = M.mul(M.perspective((st.cam.fov || 50) * D2R, vp[2] / vp[3], 0.02, 100), M.lookAt(st.cam.eye, st.cam.at, st.cam.up || [0, 1, 0]));
  E.drawMesh(cv, S.meshes.body, ev.m, proj, { viewport: vp, backTint: true });
  for (const p of Object.keys(S.G.parts)) if (!ev.hidden(p)) E.drawMesh(cv, S.meshes[p], ev.partMats[p], proj, { viewport: vp, backTint: true });
  if (CFG.arms && CFG.arms.enabled !== false && !st.noArms) {
    const restL = S.G.leftRest || (S.gl && S.G.anchors.gripLgl ? 'gripLgl' : S.foregrip && S.G.anchors.gripLfg ? 'gripLfg' : 'gripL');   // v06-launchers: gripLgl
    const motion = M.T(M.ident(), ev.mot.pos[0], ev.mot.pos[1], -ev.mot.pos[2]);
    const res = ARMS.draw(cv, { CFG, cat: S.cat, gun: ev.m, partMats: ev.partMats, anchors: S.G.anchors, restL, scale: S.G.scale, motion, clip: ev.C, t: st.t || 0, sprint: smooth(st.sprint || 0), ads: smooth(st.ads || 0), adsShoulder: S.G.adsShoulder }, proj, vp, ARMS.OUTFITS[st.outfit || 'field']);
    if (st.debugArms) for (const h of ['R', 'L']) { const c = M.pt(proj, res[h].elbow); E.text(cv, h + ' K' + res[h].stretch.toFixed(2) + ' GAP' + (res[h].reach * 100).toFixed(1), vp[0] + 4, vp[1] + vp[3] - (h === 'R' ? 14 : 26), [255, 255, 0], 1); void c; }
  }
  const cx = vp[0] + vp[2] / 2 | 0, cy = vp[1] + vp[3] / 2 | 0; if (!st.cam) for (let d = -5; d <= 5; d++) { cv.px(cx + d, cy, [255, 255, 255]); cv.px(cx, cy + d, [255, 255, 255]); }
  if (st.cam) { // eye marker + view axis
    const pt = q => { const c = M.pt(proj, q); return [vp[0] + (c[0] / c[3] + 1) / 2 * vp[2], vp[1] + (1 - c[1] / c[3]) / 2 * vp[3]]; };
    const e = pt([0, 0, 0]); for (let dy = -3; dy <= 3; dy++) for (let dx = -3; dx <= 3; dx++) cv.px(e[0] + dx, e[1] + dy, [255, 60, 60]);
    for (let i = 1; i < 40; i++) { const q = pt([0, 0, -i * 0.02]); cv.px(q[0], q[1], [255, 255, 255]); }
  }
  if (!st.noFx && !st.cam) { // muzzle-flash spawn point projected with the world FOV
    const f = fxPoint(ev, S.muzzle); const wp = M.perspective(WORLD_FOV * D2R, vp[2] / vp[3], 0.05, 1000);
    const c = M.pt(wp, [f[0], f[1], -f[2]]); const sx = vp[0] + (c[0] / c[3] + 1) / 2 * vp[2], sy = vp[1] + (1 - c[1] / c[3]) / 2 * vp[3];
    for (let dy = -2; dy <= 2; dy++) for (let dx = -2; dx <= 2; dx++) cv.px(sx + dx, sy + dy, [255, 230, 0]);
  }
  E.text(cv, label, vp[0] + 4, vp[1] + 4, [0, 0, 0], 2);
}
function gunSheet(id, atts) {
  const S = gunSetup(id, atts);
  const C = S.G.clips;
  const tiles = [['HIP', {}], ['ADS', { ads: 1 }], ['SPRINT', { sprint: 1 }], ['HALF ADS', { ads: 0.5 }], ['KICK', { kick: 1, blowback: 1 }]];
  const rel = C.reloadEmpty;
  if (rel) for (const t of [0.15, 0.3, 0.5, 0.8]) tiles.push([rel.toUpperCase() + ' ' + t, { clip: rel, t }]);
  if (C.shellInsert) { tiles.push(['SHELL POSE', { shell: 1 }], ['SHELL INSERT .58', { shell: 1, clip: C.shellInsert, t: 0.58 }], ['PUMP RACK .4', { clip: C.pumpRack, t: 0.4 }]); }
  if (C.cycle) tiles.push(['CYCLE .4', { clip: C.cycle, t: 0.4 }]);
  if (S.cat === 'pistol') tiles.push(['SLIDE LOCK (EMPTY)', { ammo: 0 }]);
  if (S.G.parts.warhead) tiles.push(['EMPTY', { ammo: 0 }]);
  if (C.unjam) tiles.push(['UNJAM .38', { clip: C.unjam, t: 0.38 }]);
  const tw = 480, th = 270, cols = 3, rows = Math.ceil(tiles.length / cols);
  const cv = new E.Canvas(cols * tw + (cols + 1) * 6, rows * th + (rows + 1) * 6 + 20, [24, 26, 30]);
  E.text(cv, id + (atts.length ? ' + ' + atts.join(' ') : '') + '  VIEWMODEL FOV ' + CFG.fov + ' (ADS ' + CFG.adsFov + ')  16:9  YELLOW = FLASH SPAWN', 6, 6, [230, 230, 230], 2);
  tiles.forEach(([label, st], i) => drawTile(cv, [6 + (i % cols) * (tw + 6), 26 + Math.floor(i / cols) * (th + 6), tw, th], S, Object.assign({ ammo: 5 }, st), label));
  const f = path.join(OUT, id + (atts.length ? '-' + atts.join('-') : '') + '.png'); cv.save(f); return f;
}
/** Attachment check: per combo a side view (gun turned 90 degrees, far away), the hip pose and full ADS. */
function attSheet() {
  const combos = [['m4a1', ['reddot', 'suppressor', 'foregrip', 'extmag']], ['m4a1', ['acog', 'laser']], ['m4a1', ['scope']], ['ak47', ['reddot', 'suppressor', 'extmag']],
    ['mp5', ['reddot', 'suppressor', 'laser']], ['scarh', ['acog', 'suppressor', 'foregrip']], ['m1911', ['suppressor', 'laser']], ['m9', ['suppressor']], ['deagle', ['laser']],
    ['ump45', ['reddot', 'suppressor']], ['m249', ['acog']], ['r870', ['reddot', 'laser']], ['spas12', ['reddot']]];
  const tw = 400, th = 225, cols = 3;
  const cv = new E.Canvas(cols * tw + (cols + 1) * 6, combos.length * (th + 6) + 26, [24, 26, 30]);
  E.text(cv, 'ATTACHMENTS: SIDE VIEW / HIP / ADS', 6, 6, [230, 230, 230], 2);
  combos.forEach(([id, atts], r) => {
    const S = gunSetup(id, atts);
    const y = 26 + r * (th + 6), label = id + ' ' + atts.join(' ');
    const side = gunSetup(id, atts); side.G.hip = { pos: [0, -0.02, S.cat === 'pistol' ? 0.45 : 1.15], rot: [0, -90, 0] };
    drawTile(cv, [6, y, tw, th], side, { ammo: 5, noFx: true }, label);
    drawTile(cv, [12 + tw, y, tw, th], S, { ammo: 5 }, 'HIP');
    drawTile(cv, [18 + 2 * tw, y, tw, th], S, { ammo: 5, ads: 1 }, 'ADS');
  });
  const f = path.join(OUT, 'sheet-attachments.png'); cv.save(f); return f;
}
function hipSheet() {
  const ids = ['m1911', 'm9', 'deagle', 'mp5', 'ump45', 'm4a1', 'ak47', 'scarh', 'r870', 'spas12', 'm40a3', 'barrett', 'm249', 'rpg7'];
  const tw = 400, th = 225, cols = 4, rows = Math.ceil(ids.length / cols);
  const cv = new E.Canvas(cols * tw + (cols + 1) * 6, rows * th + (rows + 1) * 6 + 20, [24, 26, 30]);
  E.text(cv, 'HIP POSE, ALL GUNS (VIEWMODEL FOV ' + CFG.fov + ')', 6, 6, [230, 230, 230], 2);
  ids.forEach((id, i) => drawTile(cv, [6 + (i % cols) * (tw + 6), 26 + Math.floor(i / cols) * (th + 6), tw, th], gunSetup(id), { ammo: 5 }, id));
  const f = path.join(OUT, 'sheet-hip.png'); cv.save(f); return f;
}

/** Arms check: big FP tiles + external debug cameras (left side, top, front-left) for one gun / outfit. */
function armSheet(id, atts, outfit, only) {
  const S = gunSetup(id, atts), C = S.G.clips;
  const side = { eye: [-1.1, 0.05, -0.35], at: [0.05, -0.12, -0.35], fov: 45 }, top = { eye: [0.05, 1.2, -0.3], at: [0.05, -0.1, -0.31], fov: 45 }, fl = { eye: [-0.6, 0.15, -1.2], at: [0.05, -0.12, -0.3], fov: 45 };
  const tiles = [['HIP', {}], ['HIP SIDE', { cam: side }], ['HIP TOP', { cam: top }], ['HIP FRONT', { cam: fl }], ['ADS', { ads: 1 }], ['SPRINT', { sprint: 1 }]];
  { // close-ups of both hands (camera 0.25 blocks from the held point, from the outside)
    const ev = evaluate(S, { ammo: 5 }), rest = S.gl && S.G.anchors.gripLgl ? 'gripLgl' : S.foregrip && S.G.anchors.gripLfg ? 'gripLfg' : 'gripL';   // v06-launchers: gripLgl
    const P = n => { const an = S.G.anchors[n]; if (!an) return null; const base = an.part ? ev.partMats[an.part] : ev.m; return M.pt(base, an.p.map(v => v / 16)).slice(0, 3); };
    const pr = P('gripR'), pl = P(rest);
    const gd = d => { const v = M.dir(ev.m, d); const l = Math.hypot(...v); return v.map(q => q / l); };
    const cam = (p, d, label) => { const dir = gd(d), up = gd([0, 1, 0]); tiles.push([label, { cam: { eye: p.map((v, i) => v + dir[i] * 0.3), at: p, up, fov: 40 } }]); };
    if (pr) { cam(pr, [0.15, 0.1, 1], 'R CLOSE RIGHT'); cam(pr, [0.15, 0.1, -1], 'R CLOSE LEFT'); }
    if (pl) { cam(pl, [0.1, -0.5, -1], 'L CLOSE LEFT'); cam(pl, [0.1, -0.3, 1], 'L CLOSE RIGHT'); }
  }
  for (const [role, ts] of [['reloadEmpty', [0.1, 0.2, 0.3, 0.45, 0.55, 0.62, 0.72, 0.82, 0.9]], ['shellInsert', [0.1, 0.3, 0.5, 0.7]], ['cycle', [0.3, 0.45, 0.6]], ['inspect', [0.3, 0.6, 0.8]], ['firemode', [0.3]], ['unjam', [0.38]], ['cook', [0.2, 0.4, 1]], ['throw', [0.12, 0.25, 0.45]]])
    if (C[role]) for (const t of ts) tiles.push([(C[role] + ' ' + t).toUpperCase(), { clip: C[role], t, shell: role === 'shellInsert' ? 1 : 0 }]);
  if (only) { const re = new RegExp(only, 'i'); for (let i = tiles.length - 1; i >= 0; i--) if (!re.test(tiles[i][0])) tiles.splice(i, 1); }
  const big = !!only, tw = big ? 960 : 640, th = big ? 540 : 360, cols = big ? 2 : 3, rows = Math.ceil(tiles.length / cols);
  const cv = new E.Canvas(cols * tw + (cols + 1) * 6, rows * th + (rows + 1) * 6 + 20, [24, 26, 30]);
  E.text(cv, id + (atts.length ? ' + ' + atts.join(' ') : '') + ' ARMS  OUTFIT ' + outfit, 6, 6, [230, 230, 230], 2);
  tiles.forEach(([label, st], i) => drawTile(cv, [6 + (i % cols) * (tw + 6), 26 + Math.floor(i / cols) * (th + 6), tw, th], S, Object.assign({ ammo: 5, outfit, debugArms: true }, st), label));
  const f = path.join(OUT, 'arms-' + id + (atts.length ? '-' + atts.join('-') : '') + (outfit !== 'field' ? '-' + outfit : '') + '.png'); cv.save(f); return f;   // v052-nativearms: outfit in the name
}

if (require.main === module) {
  const args = process.argv.slice(2);
  const ai = args.indexOf('--att'); let atts = [];
  if (ai >= 0) { atts = args[ai + 1].split(','); args.splice(ai, 2); }
  const oi = args.indexOf('--outfit'); let outfit = 'field'; if (oi >= 0) { outfit = args[oi + 1]; args.splice(oi, 2); }
  const fi = args.indexOf('--only'); let only = null; if (fi >= 0) { only = args[fi + 1]; args.splice(fi, 2); }
  if (args[0] === 'arms') for (const id of args.slice(1)) console.log(armSheet(id, atts, outfit, only));
  else if (args[0] === 'sheet') console.log(hipSheet());
  else if (args[0] === 'attsheet') console.log(attSheet());
  else for (const id of (args.length ? args : ['m4a1', 'ak47', 'mp5', 'm1911', 'r870', 'm40a3', 'm249', 'rpg7'])) console.log(gunSheet(id, atts));
}
module.exports = { gunSetup, evaluate, fxPoint, sampleTrack, normTrack, CFG, drawTile };
