// Regenerates the data tables of README.md (between the <!-- X-START --> / <!-- X-END --> markers) from the real data:
//   LOADS-TABLE   every load: real name, bullet, velocity and energy, tracer, case, and its reload batch (once-fired cases)
//   WEAR-TABLE    case life, tier lengths, split chance and yields per caliber (iron press), cases per crude-press batch, new cases per die batch
//   PRIMER-TABLE  the six primer sizes
//   node tools/docs/gen-readme-tables.js         (rewrites README.md; run after changing loads or handloading data)
//   node tools/docs/gen-readme-tables.js --check (exit 1 when README.md is out of date)
'use strict';
const fs = require('fs'), path = require('path');
const ROOT = path.resolve(__dirname, '..', '..');
const BD = require('../datagen/ballistics-data.js');
const HL = require('../datagen/gen-handloading.js');
const AT = require('../datagen/ammo-types.js');
const loads = JSON.parse(fs.readFileSync(BD.OUT, 'utf8')).loads;

const TAG = (l) => (l.type === 'fmj' ? (AT.FMJ_TAG[l.cal] || 'FMJ') : AT.TYPES[l.type].tag);   // v06-integration: per-caliber standard tags (BUCK, LRN, SP, JSP)
// v06-integration: caliber order of the loads list (integer-like keys such as '357' or '3006' would otherwise sort first in Object.keys)
const CAL_ORDER = [...new Set(BD.LOADS.map((l) => l.cal))].filter((c) => BD.CALIBERS[c]);
const CAL = Object.assign({ '22lr': '.22 LR' }, HL.CAL_NAME);   // v06-integration: the rimfire .22 LR has no handloading name
const num = (x) => (Math.round(x * 10) / 10).toString();

function loadsTable() {
  let o = '| Caliber | Load (tag) | Bullet | Velocity | Energy | Tracer | Reload batch from once-fired cases |\n|---|---|---|---|---|---|---|\n';
  for (const l of CAL_ORDER.flatMap((c) => BD.LOADS.filter((x) => x.cal === c))) {   // 0.510: grouped by caliber (the black powder loads are appended to LOADS)
    const d = loads[l.code];
    const wt = l.pellets > 1 ? `${l.pellets} x ${num(d.pelletGr)} gr` : `${num(l.bulletGr)} gr`;
    const tr = l.tracer ? { red: 'red', green: 'green', fire: 'orange' }[l.tracer] : '';
    let rl;
    const x = HL.RELOAD.find((r) => r.ammo === l.code && r.tier === 1);
    if (!x) {   // v06-integration: .22 LR; 0.510: made whole in its die
      const rim = HL.RIMFIRE.find((r) => r.ammo === l.code), st = HL.STEEL.find((r) => r.ammo === l.code);
      rl = rim ? `rimfire, not reloadable: ${rim.out} per batch from the rimfire die` : st ? `steel case, not reloadable: ${st.out} per iron or steel ingot in the 7.62x39 die` : 'not reloadable';
    }
    else {
      const bits = [`${x.powder} powder (${num(x.powderGr)} gr/round)`, `${x.leadBits} lead`];
      if (x.jacketBits) bits.push(`${x.jacketBits} jacket`);
      if (x.coreBits) bits.push(`${x.coreBits} core`);
      if (x.wad) bits.push(`${x.wad} flax fibers`);
      if (x.sulfur) bits.push(`${x.sulfur} sulfur`);
      rl = `${x.cases} cases, ${x.out} primers, ${bits.join(', ')} = ${x.out} rounds` + (x.type === 'bp' ? ' (black powder)' : '');
    }
    o += `| ${l.cal === '12ga' ? '12 gauge' : CAL[l.cal]} | ${l.name} (${TAG(l)}) | ${wt} | ${Math.round(d.refVelocity)} m/s | ${Math.round(BD.energyJ(l))} J | ${tr} | ${rl} |\n`;
  }
  return o;
}

function wearTable() {
  let o = '| Caliber | Case life | Reloads per tier (once-fired / worn / tired) | Split at the press | Rounds per batch (once-fired / worn / tired) | Crude press: cases per batch (5 rounds, 10 for pistols) | New cases per die batch | Primer |\n|---|---|---|---|---|---|---|---|\n';
  for (const cal of CAL_ORDER) {
    const c = BD.CALIBERS[cal];
    const any = HL.RELOAD.find((r) => r.cal === cal);
    if (!any) continue;   // v06-integration: rimfire .22 LR has no case to reload
    const first = any.ammo;
    const rows = HL.RELOAD.filter((r) => r.ammo === first).sort((a, b) => a.tier - b.tier);
    const crude = HL.RELOAD_CRUDE.filter((r) => r.ammo === first).sort((a, b) => a.tier - b.tier).map((r) => r.cases).join(' / ');
    const d = HL.DRAW.find((x) => x.key === cal);
    const die = d ? `${d.out} from ${d.brass === 'ingot-brass' ? d.n + ' brass ingot' + (d.n > 1 ? 's' : '') : d.n + ' brass bits + ' + d.paper + ' parchment'}` : '';
    o += `| ${cal === '12ga' ? '12 gauge' : CAL[cal]} | about ${c.maxReloads} | ${HL.tierLengths(c.maxReloads).join(' / ')} | ${c.split.map((s) => Math.round(s * 100) + '%').join(' / ')} | ${rows.map((r) => r.out).join(' / ')} of ${rows[0].cases} | ${crude} | ${die} | ${HL.PRIMERS[c.primer].short} |\n`;
  }
  return o;
}

function primerTable() {
  let o = '| Primer | Used for | Yield | Metal bits per recipe |\n|---|---|---|---|\n';
  const used = {};
  for (const [cal, c] of CAL_ORDER.map((k) => [k, BD.CALIBERS[k]])) if (c.primer) (used[c.primer] = used[c.primer] || []).push(cal === '12ga' ? '12 gauge' : CAL[cal]);
  for (const [code, p] of Object.entries(HL.PRIMERS)) {
    const bits = p.pattern.split(',')[0].split('').filter((c) => c === 'B').length;
    o += `| ${p.name} | ${(used[code] || []).join(', ')} | ${p.yield} | ${bits} ${p.bit.length === 1 ? 'brass' : 'copper or brass'} |\n`;
  }
  return o;
}

const TABLES = { 'LOADS-TABLE': loadsTable, 'WEAR-TABLE': wearTable, 'PRIMER-TABLE': primerTable };
const file = path.join(ROOT, 'README.md');
const raw = fs.readFileSync(file, 'utf8');
const crlf = raw.includes('\r\n');
let md = raw.replace(/\r\n/g, '\n');
const orig = md;
for (const [k, fn] of Object.entries(TABLES)) {
  const re = new RegExp(`(<!-- ${k}-START -->\\n)[\\s\\S]*?(<!-- ${k}-END -->)`);
  if (!re.test(md)) { console.error(`README.md has no ${k} markers`); process.exit(1); }
  md = md.replace(re, (m, a, b) => a + fn() + b);
}
if (process.argv.includes('--check')) {
  if (md !== orig) { console.error('README.md tables are out of date: run node tools/docs/gen-readme-tables.js'); process.exit(1); }
  console.log('README tables up to date');
} else { fs.writeFileSync(file, crlf ? md.replace(/\n/g, '\r\n') : md); console.log('README tables written'); }
