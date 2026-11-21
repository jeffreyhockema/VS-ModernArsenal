// Translation coverage checker (A9).
//   node tools/lang/lang-coverage.js [--dir <lang folder>] [--en <en.json>] [--json] [--strict]
// For every lang/*.json next to en.json it reports, against en.json:
//   - MISSING keys (in en, not in the translation)          -> error
//   - EXTRA keys (in the translation, not in en)             -> warning (error with --strict)
//   - PLACEHOLDER mismatches: the set of {0} {1} ... differs  -> error
//   - TAG mismatches: VS formatting tags (<strong> <i> <hk> <a href=...> <br> ...) or ' ' escapes differ -> error
//   - untranslated values (identical to English, longer than 12 chars) are counted as information only
// Keys starting with "_" (e.g. "_translation-note") are metadata and ignored.
// Exit code 1 when any error is found (so release scripts can gate on it).
const fs = require('fs'), path = require('path');
const arg = (n, d) => { const i = process.argv.indexOf(n); return i >= 0 ? process.argv[i + 1] : d; };
const ROOT = path.resolve(__dirname, '..', '..');
const dir = path.resolve(arg('--dir', path.join(ROOT, 'ModernArsenal', 'assets', 'modernarsenal', 'lang')));
const enPath = path.resolve(arg('--en', path.join(dir, 'en.json')));
const asJson = process.argv.includes('--json');
const strict = process.argv.includes('--strict');

const load = (p) => { const o = JSON.parse(fs.readFileSync(p, 'utf8')); const r = {}; for (const [k, v] of Object.entries(o)) if (!k.startsWith('_')) r[k] = v; return r; };
const phs = (s) => (String(s).match(/\{[0-9]+\}/g) || []).sort().join(',');
// opening tags with their attributes and closing tags, order independent
const tags = (s) => (String(s).match(/<\/?[a-zA-Z]+[^>]*>/g) || []).map((t) => t.replace(/\s+/g, ' ')).sort().join('|');
const tagNames = (s) => (String(s).match(/<\/?[a-zA-Z]+/g) || []).sort().join('|');
const hrefs = (s) => (String(s).match(/href="[^"]*"/g) || []).sort().join('|');

const en = load(enPath);
const files = fs.readdirSync(dir).filter((f) => f.endsWith('.json') && f !== path.basename(enPath) && f !== 'en.json').sort();
const report = []; let errors = 0, warnings = 0;
for (const f of files) {
  const tr = load(path.join(dir, f));
  const r = { lang: f.replace(/\.json$/, ''), total: Object.keys(en).length, missing: [], extra: [], placeholders: [], tags: [], untranslated: 0 };
  for (const k of Object.keys(en)) {
    if (!(k in tr)) { r.missing.push(k); continue; }
    if (phs(en[k]) !== phs(tr[k])) r.placeholders.push(k);
    if (tagNames(en[k]) !== tagNames(tr[k]) || hrefs(en[k]) !== hrefs(tr[k]) || (/<hk>/.test(en[k]) && tags(en[k]) !== tags(tr[k]))) r.tags.push(k);
    if (tr[k] === en[k] && en[k].length > 12 && /[A-Za-z]{4}/.test(en[k])) r.untranslated++;
  }
  for (const k of Object.keys(tr)) if (!(k in en)) r.extra.push(k);
  r.errors = r.missing.length + r.placeholders.length + r.tags.length + (strict ? r.extra.length : 0);
  errors += r.errors; warnings += strict ? 0 : r.extra.length;
  report.push(r);
}
if (asJson) { console.log(JSON.stringify({ en: Object.keys(en).length, languages: report, errors }, null, 1)); process.exit(errors ? 1 : 0); }
const list = (a) => a.slice(0, 12).join(', ') + (a.length > 12 ? ` ... (+${a.length - 12})` : '');
console.log(`en.json: ${Object.keys(en).length} keys, ${files.length} translation(s) checked`);
for (const r of report) {
  const done = r.total - r.missing.length;
  console.log(`\n${r.lang}: ${done}/${r.total} keys (${(100 * done / r.total).toFixed(1)}%), ${r.untranslated} value(s) still identical to English`);
  if (r.missing.length) console.log(`  ERROR missing ${r.missing.length}: ${list(r.missing)}`);
  if (r.placeholders.length) console.log(`  ERROR placeholder mismatch ${r.placeholders.length}: ${list(r.placeholders)}`);
  if (r.tags.length) console.log(`  ERROR formatting-tag / link mismatch ${r.tags.length}: ${list(r.tags)}`);
  if (r.extra.length) console.log(`  ${strict ? 'ERROR' : 'WARN '} extra (not in en.json) ${r.extra.length}: ${list(r.extra)}`);
  if (!r.errors && !r.extra.length) console.log('  OK');
}
console.log(`\n${errors} error(s), ${warnings} warning(s)`);
process.exit(errors ? 1 : 0);
