// Damage audit (0.600.0-pre.1): every bullet gun's damage against the energy law, with its role factor.
//   base = 10.5 x (E_muzzle / E_garand)^0.6   (the M1 Garand's .30-06 M2 ball from 610 mm is the anchor; 0.6 = Ballistics.cs exponent)
//   role factor = damage / base: about 1.0 rifles and machine guns, 1.3 to 1.6 for handguns and SMGs (the sublinear law underpays small cases), about 1.5 to 1.6 for bolt guns.
// Usage: node tools/datagen/damage-audit.js [--md]   (reads the generated itemtypes/gun and config/ballistics/loads.json)
const fs = require('fs'), path = require('path');
const MOD = path.join(__dirname, '..', '..', 'ModernArsenal', 'assets', 'modernarsenal');
const L = JSON.parse(fs.readFileSync(path.join(MOD, 'config', 'ballistics', 'loads.json'), 'utf8'));
const energy = (cal, barrelMm) => {
  const ld = L.loads[L.calibers[cal].standardLoad];
  const v = ld.refVelocity + ld.velPerMm * (barrelMm - ld.refBarrelMm);
  return 0.5 * (ld.bulletGr * 0.00006479891) * v * v;
};
const EG = energy('3006', 610);
const rows = [];
for (const f of fs.readdirSync(path.join(MOD, 'itemtypes', 'gun')).filter((x) => x.endsWith('.json'))) {
  const fa = JSON.parse(fs.readFileSync(path.join(MOD, 'itemtypes', 'gun', f), 'utf8')).attributes.firearm;
  if (!fa || !L.calibers[fa.caliber] || !L.calibers[fa.caliber].standardLoad || fa.caliber === 'rocket' || fa.caliber === '40mm' || fa.caliber === '12ga') continue;
  const E = energy(fa.caliber, fa.barrelMm), base = 10.5 * Math.pow(E / EG, 0.6);
  rows.push({ id: f.replace('.json', ''), cat: fa.category, cal: fa.caliber, E, dmg: fa.damage, base, role: fa.damage / base });
}
rows.sort((a, b) => a.role - b.role);
if (process.argv.includes('--md')) {
  console.log('| Gun | Category | Caliber | Muzzle energy (J) | Damage | Energy-law base | Role factor |\n|---|---|---|---|---|---|---|');
  for (const r of rows) console.log(`| ${r.id} | ${r.cat} | ${r.cal} | ${Math.round(r.E)} | ${r.dmg} | ${r.base.toFixed(1)} | ${r.role.toFixed(2)} |`);
} else for (const r of rows) console.log(r.id.padEnd(10), r.cat.padEnd(8), r.cal.padEnd(7), String(Math.round(r.E)).padStart(5), 'J  dmg', String(r.dmg).padStart(5), ' base', r.base.toFixed(1).padStart(5), ' role', r.role.toFixed(2));
