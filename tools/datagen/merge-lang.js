// Lang-only merge tool (A0): merges every docs/lang-keys-*.json into ModernArsenal/assets/modernarsenal/lang/en.json
// and touches NOTHING else (no item JSON, no handbook files). Safe to run any time, even during an art pass.
//
//   node tools/datagen/merge-lang.js           merge + write (prints a summary)
//   node tools/datagen/merge-lang.js --check   write nothing, exit 1 if en.json is out of date or a conflict exists
//
// Rules
//  - Normal files (docs/lang-keys-<name>.json) are ADDITIVE: they add keys that en.json does not have yet and never
//    change an existing value (the gen.js text fixes win, exactly like a full gen.js run).
//  - OVERRIDE files (lang-keys-guide.json, lang-keys-polish.json) are applied last, in that order, and replace values.
//  - Two normal files defining the same key with different values is an error (exit 1).
//  - Key order is stable: existing keys keep their position, new keys are appended in file order.
//  - The guide pages are joined from the topic texts afterwards (handbook-layout.js, v0.700); en.json holds only the finished pages.
//  - gen.js uses applyLangKeys() below, so a full regeneration gives the same result as this tool.
const fs = require('fs'), path = require('path');
const ROOT = path.resolve(__dirname, '..', '..');
const DOCS = path.join(ROOT, 'docs');
const EN = path.join(ROOT, 'ModernArsenal', 'assets', 'modernarsenal', 'lang', 'en.json');
const handbook = require('./handbook-layout');
const OVERRIDE_FILES = ['lang-keys-guide.json', 'lang-keys-polish.json'];

function listFiles() {
  return fs.readdirSync(DOCS).filter((n) => /^lang-keys-.*\.json$/.test(n)).sort();
}

// Applies all lang-keys files onto the `lang` object (mutates it). Returns { added, overridden, conflicts }.
function applyLangKeys(lang) {
  const res = { added: 0, overridden: 0, conflicts: [], tables: '' };
  handbook.reset(lang);   // v0.700: the finished guide pages are built again from the topic texts
  const files = listFiles();
  const seen = {};
  for (const f of files.filter((n) => !OVERRIDE_FILES.includes(n))) {
    const o = JSON.parse(fs.readFileSync(path.join(DOCS, f), 'utf8'));
    for (const [k, v] of Object.entries(o)) {
      if (k in seen && seen[k].v !== v) res.conflicts.push(`${k}: ${seen[k].f} vs ${f}`);
      seen[k] = { f, v };
      if (!(k in lang)) { lang[k] = v; res.added++; }
    }
  }
  for (const f of OVERRIDE_FILES.filter((n) => files.includes(n))) {
    const o = JSON.parse(fs.readFileSync(path.join(DOCS, f), 'utf8'));
    for (const [k, v] of Object.entries(o)) {
      if (!(k in lang)) res.added++;
      else if (lang[k] !== v) res.overridden++;
      lang[k] = v;
    }
  }
  res.tables = handbook.tablesMarkdown(lang);
  handbook.compose(lang);
  return res;
}
module.exports = { applyLangKeys, EN };

if (require.main === module) {
  const check = process.argv.includes('--check');
  const before = fs.readFileSync(EN, 'utf8').replace(/\r\n/g, '\n'); // review-2026-12: EOL-agnostic compare (CRLF checkouts)
  const lang = JSON.parse(before);
  const res = applyLangKeys(lang);
  const after = JSON.stringify(lang, null, '\t') + '\n';
  for (const c of res.conflicts) console.log('CONFLICT duplicate key with different values: ' + c);
  if (res.conflicts.length) process.exit(1);
  const tablesOld = fs.existsSync(handbook.TABLES_FILE) ? fs.readFileSync(handbook.TABLES_FILE, 'utf8').replace(/\r\n/g, '\n') : '';
  if (check && tablesOld !== res.tables) { console.log('merge-lang: docs/HANDBOOK_TABLES.md is OUT OF DATE; run without --check'); process.exit(1); }
  if (!check) { handbook.writePages(); if (tablesOld !== res.tables) fs.writeFileSync(handbook.TABLES_FILE, res.tables); }
  if (after === before) { console.log('merge-lang: en.json up to date (' + Object.keys(lang).length + ' keys)'); process.exit(0); }
  if (check) { console.log('merge-lang: en.json is OUT OF DATE (' + res.added + ' to add, ' + res.overridden + ' to override); run without --check'); process.exit(1); }
  fs.writeFileSync(EN, after);
  console.log(`merge-lang: wrote en.json (${Object.keys(lang).length} keys, +${res.added} added, ${res.overridden} overridden)`);
}
