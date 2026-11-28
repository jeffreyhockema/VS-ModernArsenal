// Expected ruin-loot find rates (0.510 loot, docs/reports/v051-loot.md). Reads the generated config/rustedloot.json (vessels, bundles) and config/ruinloot.json
// (chests) and prints finds per hour of exploring under the exposure assumptions below (est.: accurate to within about 3x).
//   node tools/datagen/ruinloot-rates.js           print the table
//   node tools/datagen/ruinloot-rates.js --check   exit 1 when a rate leaves its target band
const fs = require('fs'), path = require('path');
const CFG = path.resolve(__dirname, '..', '..', 'ModernArsenal', 'assets', 'modernarsenal', 'config');
const vessels = JSON.parse(fs.readFileSync(path.join(CFG, 'rustedloot.json'), 'utf8'));
const chests = JSON.parse(fs.readFileSync(path.join(CFG, 'ruinloot.json'), 'utf8'));
// exposure per hour of exploring (v051-early-balance.md section 3: 10 vessels/h over the 7 variants, evenly)
const VESSELS_PER_H = { tool: 10 / 7, ore: 10 / 7 };
// stack-randomizer rolls per hour: schematic counts decoded from the 1.22.7 schematics (rolls per schematic: underground resource .86, gear 1.35, mining .25,
// copperweapon .16, coppertool .18, ruinedweapon .09; translocator resource 2.5, gear 3, copperweapon .75; surface ruin resource .32, gear .54, mining .07, copperweapon .03,
// coppertool .02, ruinedweapon .02) x est. 2 underground sites/h, 0.1 translocator sites/h, 6 ruined houses with chests/h. Upper bound (totalChance of a slot ignored).
const SITES = { under: 2, trans: 0.1, surf: 6 };
const PER = { resource: [0.86, 2.5, 0.32], gear: [1.35, 3, 0.54], 'materials-mining': [0.25, 0, 0.07], copperweapon: [0.16, 0.75, 0.03], coppertool: [0.18, 0, 0.02], ruinedweapon: [0.09, 0, 0.02] };
const rollsPerH = Object.fromEntries(Object.entries(PER).map(([k, [u, t, s]]) => [k, u * SITES.under + t * SITES.trans + s * SITES.surf]));

// v051-bridge: loot rounds are the corroded rounds (ammocorroded-<cal>); they count like the plain round of the caliber
const cls = (code) => { const p = code.split(':')[1].replace(/^ammocorroded-/, 'ammo-'); if (p.startsWith('rustedgun-')) return 'gun'; if (p.startsWith('rustedpart-')) return 'part'; if (p === 'ammo-22lr' || p === 'casing-22lr') return 'small22'; if (p.startsWith('primer')) return 'primer'; if (p.startsWith('ammo-') || p.startsWith('casing-') || p.startsWith('hull-')) return 'other'; return p; };
const acc = { vessel: {}, chest: {}, bundle: {} };
const add = (where, k, v) => { acc[where][k] = (acc[where][k] || 0) + v; };
for (const [type, groups] of Object.entries(vessels.vessels)) {
  for (const g of groups) {
    const tot = g.entries.reduce((a, e) => a + e.weight, 0);
    for (const e of g.entries) add('vessel', cls(e.code), VESSELS_PER_H[type] * g.chance * e.weight / tot);
  }
}
// bundles: guns and parts that drop in vessels bring companions (same vessel); count the finds the bundle adds
for (const [type, groups] of Object.entries(vessels.vessels)) {
  for (const g of groups) {
    const tot = g.entries.reduce((a, e) => a + e.weight, 0);
    for (const e of g.entries) {
      const comp = vessels.companions[e.code]; if (!comp) continue;
      const rate = VESSELS_PER_H[type] * g.chance * e.weight / tot;
      for (const cg of comp) { const ct = cg.entries.reduce((a, x) => a + x.weight, 0); for (const c of cg.entries) add('bundle', cls(c.code), rate * cg.chance * c.weight / ct); }
    }
  }
}
for (const [type, list] of Object.entries(chests.randomizers)) for (const e of list) add('chest', cls(e.code), rollsPerH[type] * e.P);
const totals = {};
for (const w of ['vessel', 'chest', 'bundle']) for (const [k, v] of Object.entries(acc[w])) totals[k] = (totals[k] || 0) + v;
const fmt = (v) => (v ? (1 / v).toFixed(1) + ' h' : '-');
console.log('rolls per hour', JSON.stringify(Object.fromEntries(Object.entries(rollsPerH).map(([k, v]) => [k, +v.toFixed(2)]))));
console.log('class'.padEnd(10), 'vessels/h'.padStart(10), 'chests/h'.padStart(9), 'bundles/h'.padStart(10), 'total/h'.padStart(8), 'one every');
for (const k of ['small22', 'primer', 'other', 'part', 'gun']) console.log(k.padEnd(10), String((acc.vessel[k] || 0).toFixed(3)).padStart(10), String((acc.chest[k] || 0).toFixed(3)).padStart(9), String((acc.bundle[k] || 0).toFixed(3)).padStart(10), String((totals[k] || 0).toFixed(3)).padStart(8), fmt(totals[k]));
const independent22 = (acc.vessel.small22 || 0) + (acc.chest.small22 || 0);   // finds that are not an add-on to a gun or part
const bands = [['small22 (standalone, vessels+chests) one every 1-2.5 h', 1 / independent22, 1, 2.5], ['primers one every 2.5-4.5 h', 1 / ((acc.vessel.primer || 0) + (acc.chest.primer || 0)), 2.5, 4.5], ['rusted guns one every 12-24 h', 1 / (acc.vessel.gun || 0), 12, 24]];
let bad = 0;
for (const [n, v, lo, hi] of bands) { const ok = v >= lo && v <= hi; if (!ok) bad++; console.log((ok ? 'ok   ' : 'FAIL ') + n + ': ' + v.toFixed(2) + ' h'); }
if (process.argv.includes('--check') && bad) process.exit(1);
