// Render items AS VINTAGE STORY DRAWS THEM (see vsemu.js): GUI slot, first person, third person, ground.
// Usage:
//   node tools/shapepreview/emu-render.js vanilla            -> tools/shapepreview/out/emu/vanilla-*.png
//   node tools/shapepreview/emu-render.js mod [id ...]       -> tools/shapepreview/out/emu/mod-*.png (guns + misc items)
//   node tools/shapepreview/emu-render.js sheet              -> contact sheets of all GUI icons (vanilla + mod)
// The item JSON is read from the real asset files (byType resolved for the given full code).
'use strict';
const fs = require('fs'), path = require('path');
const E = require('./vsemu.js');
const OUT = path.join(__dirname, 'out', 'emu');

// ---- VS wildcard / byType resolution (exact > "@regex" > glob with *)
function matchCode(pattern, code) {
  if (pattern.startsWith('@')) return new RegExp('^' + pattern.slice(1) + '$').test(code);
  if (pattern.includes('*')) return new RegExp('^' + pattern.split('*').map(s => s.replace(/[.+?^${}()|[\]\\]/g, '\\$&')).join('.*') + '$').test(code);
  return pattern === code;
}
function byType(obj, code) { if (!obj) return undefined; for (const [k, v] of Object.entries(obj)) if (matchCode(k, code)) return v; return undefined; }
function prop(item, key, code) { return item[key] !== undefined ? item[key] : byType(item[key + 'ByType'], code); }
function subst(v, vars) { return JSON.parse(JSON.stringify(v).replace(/\{(\w+)\}/g, (m, k) => vars[k] ?? m)); }

/** Load an item JSON file and resolve everything the renderer needs for one full code. */
function resolveItem(file, code, vars, domain) {
  const item = E.readJsonLoose(file);
  const r = k => { const v = prop(item, k, code); return v === undefined ? undefined : subst(v, vars); };
  const shape = r('shape');
  const textures = r('textures') || {};
  const out = { code, domain, shape, textures, gui: r('guiTransform'), tp: r('tpHandTransform'), ground: r('groundTransform'),
    ready: r('heldRightReadyAnimation'), tpIdle: r('heldRightTpIdleAnimation') ?? r('heldTpIdleAnimation'), item };
  // guns: the hold animation is driven by code (MAItemFirearm returns null for the vanilla held animations)
  const hold = item.attributes && item.attributes.firearm && item.attributes.firearm.holdAnimation;
  if (hold) { out.ready = hold; out.tpIdle = null; }
  return out;
}
function meshOf(it, ignore) {
  const sh = E.loadShape(it.shape.base, it.domain);
  const tex = {}; for (const [k, v] of Object.entries(it.textures || {})) tex[k] = typeof v === 'object' ? v.base : v;
  return E.tesselate(sh, { textures: tex, domain: it.domain, ignore });
}

function renderSet(it, outFile, label, extra = {}) {
  const tris = meshOf(it, e => /^(Knife|saw|Shovel)/.test(e.name || ''));
  const W = 1180, H = extra.ads ? 620 : 420;
  const cv = new E.Canvas(W, H, [28, 30, 36]);
  E.renderGui(cv, tris, it.gui, 10, 30, 4);                         // 192 x 192 slot (48 px at GUI scale 4)
  E.renderFp(cv, tris, it.tp, { readyAnim: it.ready, tpIdle: it.tpIdle, vp: [212, 30, 640, 360] });
  E.renderTp(cv, tris, it.tp, { readyAnim: it.ready, tpIdle: it.tpIdle, vp: [862, 30, 300, 220] });
  E.renderGround(cv, tris, it.ground, { vp: [862, 260, 300, 150] });
  E.text(cv, (label || it.code) + '   GUI | FIRST PERSON (FOV 75, 16:9) | THIRD PERSON / GROUND', 10, 8, [230, 230, 230], 2);
  E.text(cv, 'MAGENTA = BACK FACES SEEN BY THE CAMERA', 10, 400, [200, 120, 200], 2);
  if (extra.ads) {
    E.renderFp(cv, tris, extra.ads, { readyAnim: it.ready, tpIdle: it.tpIdle, vp: [212, 420, 340, 191] });
    E.text(cv, 'ADS (VIEWMODEL OFFSETS AT FULL AIM, HAND FOV)', 216, 424, [0, 0, 0], 1);
    E.renderTp(cv, tris, it.tp, { readyAnim: it.ready, tpIdle: it.tpIdle, vp: [562, 420, 290, 191], camPos: [-2.6, 1.5, 0.5], target: [0, 1.1, 0.35] });
    E.renderTp(cv, tris, it.tp, { readyAnim: it.ready, tpIdle: it.tpIdle, vp: [862, 420, 300, 191], camPos: [1.2, 1.9, -2.4], target: [0, 1.1, 0.2] });
  }
  cv.save(outFile);
  return outFile;
}

const VAN = path.join(E.VS, 'assets/survival/itemtypes');
const VANILLA = [
  { file: 'tool/knife.json', code: 'knife-generic-flint', vars: { material: 'flint' } },
  { file: 'tool/spear.json', code: 'spear-generic-copper', vars: { material: 'copper', metal: 'copper' } },
  { file: 'tool/bow.json', code: 'bow-simple', vars: { type: 'simple' } },
  { file: 'tool/scythe.json', code: 'scythe-copper', vars: { metal: 'copper', material: 'copper' } },
  { file: 'tool/prospectingpick.json', code: 'prospectingpick-copper', vars: { metal: 'copper', material: 'copper' } },
  { file: 'tool/pickaxe.json', code: 'pickaxe-copper', vars: { metal: 'copper', material: 'copper' } },
  { file: 'tool/hammer.json', code: 'hammer-copper', vars: { metal: 'copper', material: 'copper' } },
];

const MODA = path.join(E.ROOT, 'ModernArsenal/assets/modernarsenal/itemtypes');
const GUNS = ['m1911', 'm9', 'deagle', 'mp5', 'ump45', 'm4a1', 'ak47', 'scarh', 'r870', 'spas12', 'm40a3', 'barrett', 'm249', 'rpg7',
  'marlin39a', 'win21', 'sw27', 'model70', 'marlin336', 'thompson', 'garand', 'bar', 'lewis', 'smle', 'ppsh', 'mp40', 'mosin', 'svd', 'kar98k', 'sawnoff', 'tt33', 'mg42'];   // v06g-gunpack; 0.600 pre.1: ppsh
function modItems() {
  const list = GUNS.map(g => ({ file: path.join(MODA, 'gun', g + '.json'), code: 'gun-' + g, vars: {} }));
  for (const a of ['reddot', 'acog', 'scope', 'suppressor', 'extmag', 'foregrip', 'laser', 'drum50']) list.push({ file: path.join(MODA, 'attachment', a + '.json'), code: 'attachment-' + a, vars: {} });
  for (const c of ['9mm', '45acp', '50ae', '556', '762x39', '762x51', '12ga', '50bmg', 'rocket', '22lr', '3030', '3006', '357']) list.push({ file: path.join(MODA, 'ammo.json'), code: 'ammo-' + c, vars: { caliber: c } });
  for (const g of ['frag', 'flash']) list.push({ file: path.join(MODA, 'grenade.json'), code: 'grenade-' + g, vars: { type: g } });
  // v06-launchers: M79, M203, 40 mm rounds
  list.push({ file: path.join(MODA, 'gun', 'm79.json'), code: 'gun-m79', vars: {} }, { file: path.join(MODA, 'attachment', 'm203.json'), code: 'attachment-m203', vars: {} });
  for (const c of ['ammo-40mm', 'ammo-40mm-buck4']) list.push({ file: path.join(MODA, 'launcher', c + '.json'), code: c, vars: {} });
  for (const p of ['barrelshort-iron', 'barrellong-steel', 'barrelheavy-steel', 'receiversmall-iron', 'receiverlarge-steel', 'mechanism-iron', 'launchtube-steel', 'stock', 'grip', 'lens'])
    list.push({ file: path.join(MODA, 'gunpart.json'), code: 'gunpart-' + p, vars: { type: p } });
  list.push({ file: path.join(MODA, 'gunkit.json'), code: 'gunkit', vars: {} });
  for (const a of ['bayonet-6kh2', 'bayonet-m9', 'bayonet-mosin']) list.push({ file: path.join(MODA, 'attachment', a + '.json'), code: 'attachment-' + a, vars: {} });   // v053-54r
  list.push({ file: path.join(MODA, 'ammo.json'), code: 'ammo-762x54r', vars: { caliber: '762x54r' } });   // v053-54r
  for (const g of ['gunsling', 'gunholster']) list.push({ file: path.join(MODA, 'gear', g + '.json'), code: g, vars: {} });   // v060-fix-back
  return list;
}
function itemCodeFromFile(file) { try { return E.readJsonLoose(file).code; } catch { return null; } }
function fixModCode(x) {
  // the JSON "code" plus variant groups determine the full code; we built codes by convention, verify they match a byType key
  return x;
}

function main() {
  const mode = process.argv[2] || 'vanilla';
  fs.mkdirSync(OUT, { recursive: true });
  if (mode === 'vanilla') {
    for (const v of VANILLA) {
      const it = resolveItem(path.join(VAN, v.file), v.code, v.vars, 'game');
      console.log(renderSet(it, path.join(OUT, 'vanilla-' + v.code + '.png')));
    }
  } else if (mode === 'mod') {
    const only = process.argv.slice(3);
    for (const m of modItems()) {
      if (only.length && !only.some(o => m.code.includes(o))) continue;
      try {
        const it = resolveItem(m.file, fixModCode(m.code), m.vars, 'modernarsenal');
        if (!it.shape) { console.log('no shape for', m.code); continue; }
        const vm = it.item.attributes && it.item.attributes.firearm && it.item.attributes.firearm.viewModel; let ads = null;
        if (vm && vm.adsX !== undefined) { ads = JSON.parse(JSON.stringify(it.tp)); ads.translation.x += vm.adsX; ads.translation.y += vm.adsY; ads.translation.z += vm.adsZ; ads.rotation.x += vm.adsRotX; ads.rotation.y += vm.adsRotY; ads.rotation.z += vm.adsRotZ; }
        console.log(renderSet(it, path.join(OUT, 'mod-' + m.code + '.png'), null, { ads }));
      } catch (e) { console.log('ERR', m.code, e.message); }
    }
  } else if (mode === 'derived') {
    // preview of tools/shapepreview/derive-transforms.js output without writing anything
    const D = require('./derive-transforms.js');
    const only = process.argv.slice(3);
    for (const id of D.GUNS) {
      if (only.length && !only.some(o => id.includes(o))) continue;
      const g = D.deriveGun(id);
      const it = resolveItem(path.join(MODA, 'gun', id + '.json'), 'gun-' + id, {}, 'modernarsenal');
      Object.assign(it, { gui: g.gui, tp: g.tp, ground: g.ground, ready: g.C.hold, tpIdle: null });
      console.log(renderSet(it, path.join(OUT, 'derived-gun-' + id + '.png'), 'gun-' + id + ' (derived, hold ' + g.C.hold + ')', { ads: g.ads }));
    }
    for (const m of modItems().filter(m => !m.code.startsWith('gun-'))) {
      if (only.length && !only.some(o => m.code.includes(o))) continue;
      const it = resolveItem(m.file, m.code, m.vars, 'modernarsenal'); if (!it.shape) continue;
      const key = it.shape.base.replace(/^modernarsenal:/, ''); const d = D.deriveMisc(key, D.MISC[key]);
      Object.assign(it, { gui: d.guiTransform, tp: d.tpHandTransform, ground: d.groundTransform, ready: undefined, tpIdle: null });
      console.log(renderSet(it, path.join(OUT, 'derived-' + m.code + '.png'), m.code + ' (derived)'));
    }
  } else if (mode === 'gunsheet') {
    // all guns, one row each: GUI | FP hip | FP ADS | TP. Source = current item JSON, or --derived (derive-transforms.js preview)
    const D = require('./derive-transforms.js'); const derived = process.argv.includes('--derived');
    const ids = D.GUNS; const per = 7;
    for (let part = 0; part * per < ids.length; part++) {
      const rows = ids.slice(part * per, part * per + per);
      const cv = new E.Canvas(1230, rows.length * 190 + 10, [28, 30, 36]);
      rows.forEach((id, i) => {
        const y = 10 + i * 190;
        const it = resolveItem(path.join(MODA, 'gun', id + '.json'), 'gun-' + id, {}, 'modernarsenal');
        let ads = null;
        if (derived) { const g = D.deriveGun(id); Object.assign(it, { gui: g.gui, tp: g.tp, ground: g.ground, ready: g.C.hold, tpIdle: null }); ads = g.ads; }
        else {
          const fa = it.item.attributes.firearm; const hold = fa.holdAnimation; if (hold) Object.assign(it, { ready: hold, tpIdle: null });
          const vm = fa.viewModel; if (vm && vm.adsX !== undefined) { const t = JSON.parse(JSON.stringify(it.tp)); t.translation.x += vm.adsX; t.translation.y += vm.adsY; t.translation.z += vm.adsZ; t.rotation.x += vm.adsRotX; t.rotation.y += vm.adsRotY; t.rotation.z += vm.adsRotZ; ads = t; }
        }
        const tris = meshOf(it);
        E.renderGui(cv, tris, it.gui, 10, y, 3.5);
        E.renderFp(cv, tris, it.tp, { readyAnim: it.ready, tpIdle: it.tpIdle, vp: [190, y, 320, 180] });
        if (ads) E.renderFp(cv, tris, ads, { readyAnim: it.ready, tpIdle: it.tpIdle, vp: [520, y, 320, 180] });
        E.renderTp(cv, tris, it.tp, { readyAnim: it.ready, tpIdle: it.tpIdle, vp: [850, y, 180, 180], camPos: [-2.6, 1.5, 0.5], target: [0, 1.1, 0.35] });
        E.renderGround(cv, tris, it.ground, { vp: [1040, y, 180, 180] });
        E.text(cv, id, 194, y + 4, [0, 0, 0], 2);
      });
      const f = path.join(OUT, 'gunsheet' + (derived ? '-derived' : '') + '-' + (part + 1) + '.png'); cv.save(f); console.log(f);
    }
  } else if (mode === 'sheet') {
    const sets = [['vanilla', VANILLA.map(v => resolveItem(path.join(VAN, v.file), v.code, v.vars, 'game'))],
      ['mod', modItems().map(m => { try { return resolveItem(m.file, m.code, m.vars, 'modernarsenal'); } catch { return null; } }).filter(x => x && x.shape)]];
    for (const [name, items] of sets) {
      const k = 2, slot = 48 * k, cols = 8, rows = Math.ceil(items.length / cols);
      const cv = new E.Canvas(cols * (slot + 8) + 8, rows * (slot + 22) + 8, [28, 30, 36]);
      items.forEach((it, i) => {
        const x = 8 + (i % cols) * (slot + 8), y = 8 + Math.floor(i / cols) * (slot + 22);
        try { E.renderGui(cv, meshOf(it), it.gui, x, y, k); } catch (e) { console.log('ERR', it.code, e.message); }
        E.text(cv, it.code.replace(/^(gun|attachment|gunpart)-/, '').slice(0, 23), x, y + slot + 4, [220, 220, 220], 1);
      });
      const f = path.join(OUT, 'sheet-gui-' + name + '.png'); cv.save(f); console.log(f);
    }
  }
}
if (require.main === module) main();
module.exports = { resolveItem, meshOf, renderSet, VANILLA, modItems, GUNS };
