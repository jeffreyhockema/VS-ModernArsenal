#!/usr/bin/env node
'use strict';
// v052-compat: soft compatibility with "Quivers and Sheaths Fork" (modid quiversfork, Alodh; Maltiez's Quivers And Sheaths on 1.22).
// Writes ModernArsenal/assets/modernarsenal/patches/compat-quiversfork.json. Every op has "dependsOn": [{"modid": "quiversfork"}], so without that
// mod the file does nothing and logs nothing (same pattern as the community "Shuffle's Frontier Firearms - Quivers And Sheaths Fork Compatch").
//
// How the other mod decides (read from quiversfork 0.9.32 + OverhaulLib Legacy Compat 1.2.17, ItemSlotBagContentWithWildcardMatch.CanHold):
//   a stack fits a slot when ANY of: the slot's canHoldWildcards match the item code path OR the full "domain:code", the item's tags satisfy the slot's
//   canHoldItemTags, or a bool item attribute named in canHoldItemAttributes is true. Ammo pouch and bandolier use wildcards only; the gun slings and
//   pistol sheaths use item tags ("firearm" / "pistol"). The stored item is drawn from item attribute InSheathVariantCodeByType (shape name under
//   quiversandsheaths:shapes/slings/weapons/<side>/ or sheaths/empty/); the default "default" has no shape for guns, so we name one.
// What this adds:
//   - ammo: cartridges and shells only, one "modernarsenal:ammo-<caliber>*" wildcard per caliber of ammo.json plus "modernarsenal:ammocorroded-*",
//     into the firearms pouch and the bandolier. Rockets and 40 mm grenades stay out (user decision 2026-12-01). A new caliber needs this script re-run.
//   - guns: tag "pistol" (category pistol) or "firearm" (everything else) plus InSheathVariantCodeByType/MetalVariantCodeByType, one op pair per
//     gun item file in itemtypes/gun. A new gun (e.g. the SMLE) needs this script re-run (it runs in tools/release.ps1 after gen.js; the unit test
//     QuiversCompatTests fails when a gun is missing).
// Run: node tools/datagen/gen-v052-compat.js
const fs = require('fs');
const path = require('path');

const ROOT = path.resolve(__dirname, '..', '..');
const MOD = path.join(ROOT, 'ModernArsenal', 'assets', 'modernarsenal');
const DEP = [{ modid: 'quiversfork' }];

// Shape names that exist in quiversfork 0.9.32 (slings/weapons/<side>/*.json, sheaths/empty/*.json). Stand-ins: no MA-specific models.
const LONG_SHAPE = { lmg: 'musket', sniper: 'musket', launcher: 'musket', hunting: 'carbine', shotgun: 'arquebus', default: 'carbine' };
const SHAPE_OVERRIDE = { marlin336: 'repeating', marlin39a: 'repeating' };   // lever actions

const ops = [];
const add = (file, p, value, op = 'addmerge') => ops.push({ op, path: p, value, file, dependsOn: DEP });

// Cartridges and shotgun shells only (user decision 2026-12-01): no RPG-7 rocket (ammo-rocket) and no 40 mm grenades (ammo-40mm*). One wildcard per
// caliber of itemtypes/ammo.json (plus the corroded rounds), so a new caliber is picked up when this script runs (release.ps1 runs it after gen.js).
const ammoJson = JSON.parse(fs.readFileSync(path.join(MOD, 'itemtypes', 'ammo.json'), 'utf8'));
const calStates = (ammoJson.variantgroups || ammoJson.variantGroups).find((g) => g.code === 'caliber').states;
const AMMO_EXCLUDE = new Set(['rocket']);
const calibers = [...new Set(calStates.map((st) => st.split('-')[0]))].filter((c) => !AMMO_EXCLUDE.has(c));
// v053-simpleammo: the class rounds of a Simple Ammo world (config/simpleammo.json classes with items of their own: ammo-pistol*, ammo-rifle*)
const SIMPLE = JSON.parse(fs.readFileSync(path.join(MOD, 'config', 'simpleammo.json'), 'utf8'));
const classKeys = Object.values(SIMPLE.classes).filter((c) => c.reference).map((c) => c.key).filter((k) => !calibers.includes(k));
const AMMO_WILDCARDS = [...calibers.map((c) => `modernarsenal:ammo-${c}*`), ...classKeys.map((k) => `modernarsenal:ammo-${k}*`), 'modernarsenal:ammocorroded-*'];
add('quiversandsheaths:itemtypes/beltbags/pouch-firearms.json', '/behaviors/0/properties/canHoldWildcards', AMMO_WILDCARDS);
add('quiversandsheaths:itemtypes/front/bandolier.json', '/behaviors/0/properties/slots/0/canHoldWildcards', AMMO_WILDCARDS);

const gunDir = path.join(MOD, 'itemtypes', 'gun');
const summary = [];
for (const f of fs.readdirSync(gunDir).filter((n) => n.endsWith('.json')).sort()) {
  const j = JSON.parse(fs.readFileSync(path.join(gunDir, f), 'utf8'));
  const cat = j.attributes && j.attributes.firearm && j.attributes.firearm.category;
  if (!cat) throw new Error(f + ': no attributes.firearm.category');
  const pistol = cat === 'pistol';
  const shape = SHAPE_OVERRIDE[f.replace(/\.json$/, '')] || (pistol ? 'pistol_steel' : (LONG_SHAPE[cat] || LONG_SHAPE.default));
  const file = 'modernarsenal:itemtypes/gun/' + f;
  add(file, '/tags', [pistol ? 'pistol' : 'firearm']);
  add(file, '/attributes/InSheathVariantCodeByType', { '*': shape });
  add(file, '/attributes/MetalVariantCodeByType', { '*': 'steel' });
  summary.push(j.code + ' -> ' + (pistol ? 'pistol' : 'firearm') + ' / ' + shape);
}

const out = path.join(MOD, 'patches', 'compat-quiversfork.json');
fs.writeFileSync(out, JSON.stringify(ops, null, '\t') + '\n');
console.log('wrote ' + path.relative(ROOT, out) + ' (' + ops.length + ' ops)\n  ' + summary.join('\n  '));
