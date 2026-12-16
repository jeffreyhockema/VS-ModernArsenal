#!/usr/bin/env node
'use strict';
// v07-bridge: shapes of the corroded rounds. Each is the standard cartridge shape of its caliber (shapes/item/ammo/<cal>.json) with the
// metal, lead and hull textures swapped for the corroded ones (tools/texgen/gen-v07-bridge.js): same geometry, so the GUI icon, the held
// round and the tray in the ground pile all read as "the same cartridge, left in a ruin for a century".
//   Writes shapes/item/ammo/corroded/<cal>.json
// Usage: node tools/modelgen/gen-v07-bridge.js   (after tools/modelgen-misc.js, which writes the standard shapes)
const fs = require('fs');
const path = require('path');

const ROOT = path.resolve(__dirname, '..', '..', 'ModernArsenal', 'assets', 'modernarsenal', 'shapes', 'item', 'ammo');
const CALIBERS = ['9mm', '45acp', '22lr', '12ga', '357', '3030', '3006', '556', '762x39', '762x51', '50ae', '50bmg', '303', '762x25', '762x54r', '792x57'];   // = CorrodedRounds.Calibers (C#); 0.520 pre.4: + 7.62x25
// texture key of the standard shape -> corroded texture (keys not listed keep their texture: tray, label, headstamp)
const SWAP = {
  case: 'modernarsenal:item/ammo/corroded/case', jacket: 'modernarsenal:item/ammo/corroded/jacket', leadj: 'modernarsenal:item/ammo/corroded/lead',
  shell: 'modernarsenal:item/ammo/corroded/shell', shellbase: 'modernarsenal:item/ammo/corroded/shellbase', shellcrimp: 'modernarsenal:item/ammo/corroded/shellcrimp',
  'orange-tip': 'modernarsenal:item/ammo/corroded/rust-tip', 'steel-worn': 'modernarsenal:item/ammo/corroded/steel-rust',
};
fs.mkdirSync(path.join(ROOT, 'corroded'), { recursive: true });
for (const cal of CALIBERS) {
  const s = JSON.parse(fs.readFileSync(path.join(ROOT, cal + '.json'), 'utf8'));
  for (const k of Object.keys(s.textures)) if (SWAP[k]) s.textures[k] = SWAP[k];
  fs.writeFileSync(path.join(ROOT, 'corroded', cal + '.json'), JSON.stringify(s, null, 1) + '\n');
}
console.log('v07-bridge: ' + CALIBERS.length + ' corroded ammo shapes -> shapes/item/ammo/corroded/');
