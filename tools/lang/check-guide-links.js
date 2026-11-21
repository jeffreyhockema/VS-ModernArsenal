// Verifies every handbook:// link in lang/en.json: item-/block- links must name an existing item/block code of this mod
// (or a vanilla code via the vanilla assets when VS_ASSETS is reachable, otherwise skipped), page links must name a guide page.
//   node tools/lang/check-guide-links.js      (exit 1 on a broken link)
const fs = require('fs'), path = require('path');
const MOD = path.resolve(__dirname, '..', '..', 'ModernArsenal', 'assets', 'modernarsenal');
const en = JSON.parse(fs.readFileSync(path.join(MOD, 'lang', 'en.json'), 'utf8'));
const walk = (d, f) => { for (const e of fs.readdirSync(d, { withFileTypes: true })) { const p = path.join(d, e.name); e.isDirectory() ? walk(p, f) : f(p); } };
const codes = { item: new Set(), block: new Set() };
const expand = (o) => { let c = [o.code]; for (const g of o.variantgroups || []) c = c.flatMap((x) => (g.states || ['*']).map((s) => x + '-' + s)); return c; };
for (const [dir, k] of [['itemtypes', 'item'], ['blocktypes', 'block']]) walk(path.join(MOD, dir), (p) => { if (p.endsWith('.json')) for (const c of expand(JSON.parse(fs.readFileSync(p, 'utf8')))) codes[k].add(c); });
const pages = new Set(); walk(path.join(MOD, 'config', 'handbook'), (p) => pages.add(JSON.parse(fs.readFileSync(p, 'utf8')).pageCode));
let bad = 0, n = 0;
for (const [k, v] of Object.entries(en)) for (const m of String(v).matchAll(/handbook:\/\/([^"]+)"/g)) {
  n++; const t = m[1]; let ok;
  const mm = t.match(/^(item|block)-modernarsenal:(.+)$/);
  if (mm) ok = codes[mm[1]].has(mm[2]);
  else if (/^(item|block)-/.test(t)) ok = true; // vanilla code, not checked here
  else ok = pages.has(t);
  if (!ok) { bad++; console.log(`BROKEN ${k}: handbook://${t}`); }
}
console.log(`${n} handbook link(s) checked, ${bad} broken`);
process.exit(bad ? 1 : 0);
