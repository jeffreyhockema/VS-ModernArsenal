// Merges transforms into item/block JSON (idempotent, repeatable).
//  - guns:  config/mountpoints/<id>.json "transforms" -> itemtypes/gun/<id>.json (gui/tpHand/ground)
//  - misc:  docs/transforms-misc.json -> attachment, ammo, grenade, gunpart, gunkit (ByType maps for variant items)
// fpHandTransform is obsolete in 1.22 (first person uses tpHandTransform), so it is removed. v060-fix-items: the misc items' first-person hold
// goes into attributes.maFpHand instead (applied by src/Shared/FpHeldItems.cs in first person only).
// guns also lose heldTpUseAnimation (core suppresses it). Output keeps tab indentation like the other generated JSON.
const fs = require('fs'), path = require('path');
const A = path.resolve(__dirname, '..', '..', 'ModernArsenal', 'assets', 'modernarsenal');
const misc = require(path.resolve(__dirname, '..', '..', 'docs', 'transforms-misc.json'));
const rd = (p) => JSON.parse(fs.readFileSync(p, 'utf8'));
const wr = (p, o) => fs.writeFileSync(p, JSON.stringify(o, null, '\t') + '\n');
const v3 = (v) => Array.isArray(v) ? { x: v[0], y: v[1], z: v[2] } : v;
function norm(t) {
  const o = {};
  if (t.translation) o.translation = v3(t.translation);
  if (t.rotation) o.rotation = v3(t.rotation);
  if (t.origin) o.origin = v3(t.origin);
  if (t.scale !== undefined) o.scale = t.scale;
  return o;
}
const KEYS = ['guiTransform', 'tpHandTransform', 'groundTransform'];
function strip(o) { delete o.fpHandTransform; for (const k of KEYS) { delete o[k]; delete o[k + 'ByType']; } }

// guns. The mount point files are written by tools/shapepreview/derive-transforms.js (derived from the VS render math).
// Besides the transforms they carry the hold animation (driven by code, so the vanilla held-anim keys are removed: vanilla
// stops those whenever LMB/RMB is down, which would drop the gun while firing/aiming) and the ADS view-model offsets.
for (const f of fs.readdirSync(path.join(A, 'itemtypes/gun'))) {
  const id = f.replace(/\.json$/, '');
  const mp = rd(path.join(A, 'config/mountpoints', id + '.json'));
  const p = path.join(A, 'itemtypes/gun', f), o = rd(p);
  strip(o); delete o.heldTpUseAnimation; delete o.heldTpIdleAnimation; delete o.heldRightReadyAnimation; delete o.heldRightTpIdleAnimation;
  for (const k of KEYS) o[k] = norm(mp.transforms[k]);
  o.attributes = o.attributes || {};
  o.attributes.heldItemPitchFollow = 1; // the gun follows the camera pitch exactly (vanilla default 0.75)
  const fa = o.attributes.firearm || (o.attributes.firearm = {});
  // third-person pose animations (tools/tppose/gen-tppose.js): hold / aim (also while firing) / sprint / reload
  for (const k of ['holdAnimation', 'aimAnimation', 'sprintAnimation', 'reloadAnimation', 'stabAnimation', 'drawAnimation']) { if (mp[k]) fa[k] = mp[k]; else delete fa[k]; }   // v052-gaps: stab / draw
  if (mp.viewModel) fa.viewModel = Object.assign({}, fa.viewModel || {}, mp.viewModel);
  wr(p, o);
}
// misc: item file -> { codeSuffix -> shape key }
function apply(file, mapping) {
  const p = path.join(A, 'itemtypes', file), o = rd(p);
  strip(o);
  // the misc transforms are derived for the default "helditemready" hand pose
  delete o.heldTpIdleAnimation; delete o.heldRightReadyAnimation; delete o.heldRightTpIdleAnimation;
  const entries = Object.entries(mapping);
  o.attributes = o.attributes || {};
  if (entries.length === 1 && entries[0][0] === '') {
    const m = misc[entries[0][1]];
    for (const k of KEYS) o[k] = norm(m[k]);
    if (m.fpHandTransform) o.attributes.maFpHand = { '*': norm(m.fpHandTransform) };
  } else {
    for (const k of KEYS) {
      const bt = {};
      for (const [code, shape] of entries) bt[o.code + '-' + code] = norm(misc[shape][k]);
      o[k + 'ByType'] = bt;
    }
    // v060-fix-items: the first-person hold (src/Shared/FpHeldItems.cs), keyed by the item code (no ByType for one attribute)
    o.attributes.maFpHand = Object.fromEntries(entries.filter(([, shape]) => misc[shape].fpHandTransform).map(([code, shape]) => [o.code + '-' + code, norm(misc[shape].fpHandTransform)]));
  }
  wr(p, o);
}
for (const a of ['acog', 'extmag', 'foregrip', 'laser', 'reddot', 'scope', 'suppressor', 'bayonet-6kh2', 'bayonet-m9', 'drum50', 'bayonet-s8498', 'bayonet-p1907']) apply('attachment/' + a + '.json', { '': 'item/attachment/' + a });
apply('attachment/bayonet-mosin.json', { '': 'item/attachment/bayonet-mosin' });   // v053-54r
const AMMO_TYPES = require(path.resolve(__dirname, '..', 'datagen', 'ammo-types.js'));
apply('ammo.json', Object.fromEntries(AMMO_TYPES.allItems().map((it) => [it.state, 'item/ammo/' + it.cal])));
apply('grenade.json', { frag: 'item/grenade/frag', flash: 'item/grenade/flash' });
apply('gunkit.json', { '': 'item/gunkit' });
// handloading (v0.4)
apply('handloading/casing.json', Object.fromEntries(rd(path.join(A, 'itemtypes/handloading/casing.json')).variantgroups[0].states.map((c) => [c, 'item/casing/' + c.split('-')[0]])));
apply('handloading/hull.json', Object.fromEntries(rd(path.join(A, 'itemtypes/handloading/hull.json')).variantgroups[0].states.map((c) => [c, 'item/casing/12ga'])));
for (const h of ['primer', 'primingcompound', 'reloadingpress', 'bulletmould', 'crudepress', 'casedie', 'blackpowder']) apply('handloading/' + h + '.json', { '': 'item/handloading/' + h });   // 0.510: crude press, case dies, black powder
// 0.5 primer sizes share the primer model
for (const h of ['largepistol', 'smallrifle', 'largerifle', 'shotshell', '50bmg']) apply('handloading/primer-' + h + '.json', { '': 'item/handloading/primer' });
const gp = rd(path.join(A, 'itemtypes/gunpart.json'));
apply('gunpart.json', Object.fromEntries(gp.variantgroups[0].states.map((s) => [s, 'item/gunpart/' + s.replace(/-(iron|steel)$/, '')])));
// bench: block, only drop obsolete fp key (it has its own tpHandTransform)
{ const p = path.join(A, 'blocktypes/gunsmithbench.json'), o = rd(p); delete o.fpHandTransform; wr(p, o); }

// ---- textures blocks: copy each shape's texture map into item "textures"/"texturesByType" and entity client.textures ----
// (VS falls back to shape.textures, but declaring them makes the atlas stitch them at load and is what vanilla items do)
const shapeTex = (base) => { const s = rd(path.join(A, 'shapes', base.replace(/^modernarsenal:/, '') + '.json')); const o = {}; for (const [k, v] of Object.entries(s.textures || {})) o[k] = { base: v }; return o; };
function itemTextures(file) {
  const p = path.join(A, 'itemtypes', file), o = rd(p);
  delete o.textures; delete o.texturesByType;
  const groups = o.variantgroups || [];
  let combos = [{ code: o.code, vars: {} }];
  for (const g of groups) combos = combos.flatMap((c) => g.states.map((s) => ({ code: c.code + '-' + s, vars: { ...c.vars, [g.code]: s } })));
  const shapeFor = (c) => { const sh = o.shape || (o.shapeByType && o.shapeByType[c.code]); return sh.base.replace(/\{(\w+)\}/g, (m, k) => c.vars[k]); };
  const per = combos.map((c) => [c.code, shapeTex(shapeFor(c))]);
  if (file === 'ammo.json') { // special ammo types recolour the bullet tip / shell hull (tools/datagen/ammo-types.js, textures: tools/texgen/ammo-types.js)
    for (const it of AMMO_TYPES.allItems()) {
      const ov = AMMO_TYPES.texOverrides(it.cal, it.type), entry = per.find((x) => x[0] === it.code);
      for (const [k, v] of Object.entries(ov)) entry[1][k] = { base: v };
    }
  }
  if (/^handloading\/(casing|hull)\.json$/.test(file.split(path.sep).join('/'))) { // 0.5 case wear: tarnished brass / faded hull textures (tools/texgen/ammo-types.js)
    for (const [code, tex] of per) {
      const tier = /-(worn|tired)$/.exec(code);
      if (!tier) continue;
      const key = /casing/.test(file) ? 'case' : 'shell';
      tex[key] = { base: 'modernarsenal:item/ammo/' + key + '-' + tier[1] };
    }
  }
  if (per.length === 1) o.textures = per[0][1];
  else { const first = JSON.stringify(per[0][1]); if (per.every((x) => JSON.stringify(x[1]) === first)) o.textures = per[0][1]; else o.texturesByType = Object.fromEntries(per); }
  wr(p, o);
}
// v06-integration: itemtypes/gear/ (sling, holster) is owned by tools/datagen/gen-v06-holster.js, which writes its textures itself; rewriting it
// here moved the key order every time gen.js ran after the holster generator (a full chain must leave no diff)
const OWNED_ELSEWHERE = new Set(['gear']);
const walkItems = (d) => { for (const e of fs.readdirSync(path.join(A, 'itemtypes', d), { withFileTypes: true })) { if (e.isDirectory()) { if (!(d === '' && OWNED_ELSEWHERE.has(e.name))) walkItems(path.join(d, e.name)); } else itemTextures(path.join(d, e.name)); } };
walkItems('');
for (const [f, shape] of [['rocket', 'entity/rocket'], ['grenade-frag', 'item/grenade/frag'], ['grenade-flash', 'item/grenade/flash']]) {
  const p = path.join(A, 'entities', f + '.json'), o = rd(p); o.client.textures = shapeTex('modernarsenal:' + shape); wr(p, o);
}
console.log('transforms + textures merged');
