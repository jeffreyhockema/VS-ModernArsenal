// Icon / ground strips for the art-transforms batch: GUI slot (4x, nearest) and ground drop of selected items, from the item JSON on disk.
// Usage: node tools/shapepreview/transform-strips.js <outPrefix> [group ...]   groups: cases ammo hand guns hunt   (default all)
'use strict';
const path = require('path'), E = require('./vsemu.js'), R = require('./emu-render.js');
const MA = path.join(E.ROOT, 'ModernArsenal/assets/modernarsenal/itemtypes');
const f = (p, code, vars = {}, label) => ({ file: path.join(MA, p), code, vars, label: label || code.replace(/^[a-z]+-/, '') });
const CAL = ['22lr', '9mm', '357', '38spl', '45acp', '50ae', '556', '762x39', '762x51', '3030', '3006', '50bmg'];
const GROUPS = {
  cases: CAL.map(c => f('handloading/casing.json', 'casing-' + c, { caliber: c })),
  ammo: ['22lr', '9mm', '357', '45acp', '50ae', '556', '762x39', '762x51', '3030', '3006', '12ga', '50bmg', 'rocket'].map(c => f('ammo.json', 'ammo-' + c, { caliber: c })),
  hand: [f('handloading/blackpowder.json', 'blackpowder'), f('handloading/casedie.json', 'casedie-9mm', { caliber: '9mm' }), f('handloading/reloadingpress.json', 'reloadingpress'), f('handloading/crudepress.json', 'crudepress'),
    f('handloading/primer.json', 'primer'), f('grenade.json', 'grenade-frag', { type: 'frag' }), f('grenade.json', 'grenade-flash', { type: 'flash' })],
  guns: ['m1911', 'tt33', 'm9', 'deagle', 'sw27', 'mp5', 'ump45', 'm4a1', 'thompson'].map(g => f('gun/' + g + '.json', 'gun-' + g)),
  hunt: ['marlin39a', 'marlin336', 'model70', 'win21', 'sawnoff', 'mg42'].map(g => f('gun/' + g + '.json', 'gun-' + g)),
};
const out = process.argv[2], want = process.argv.slice(3);
const names = want.length ? want : Object.keys(GROUPS);
const items = [].concat(...names.map(n => GROUPS[n]));
const k = 4, slot = 48 * k, cols = Math.min(items.length, 8), rows = Math.ceil(items.length / cols), cellH = slot + 30 + 70;
const cv = new E.Canvas(cols * (slot + 8) + 8, rows * (cellH + 8) + 8, [28, 30, 36]);
items.forEach((m, i) => {
  const x = 8 + (i % cols) * (slot + 8), y = 8 + Math.floor(i / cols) * (cellH + 8);
  const it = R.resolveItem(m.file, m.code, m.vars, 'modernarsenal');
  const tris = R.meshOf(it);
  E.renderGui(cv, tris, it.gui, x, y, k);
  E.text(cv, '64', x + 4, y + slot - 18, [255, 255, 255], 2);   // stack count position (lower left)
  E.text(cv, m.label.slice(0, 15), x, y + slot + 4, [220, 220, 220], 1);
  try { E.renderGround(cv, tris, it.ground, { vp: [x, y + slot + 16, slot, 80] }); } catch (e) { }
});
cv.save(out);
console.log(out);
