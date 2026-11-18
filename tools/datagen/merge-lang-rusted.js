// Additively merges docs/lang-keys-rusted.json into lang/en.json (what gen.js does on a full run). Safe to run any time.
const fs = require('fs'), path = require('path');
const en = path.resolve(__dirname, '..', '..', 'ModernArsenal', 'assets', 'modernarsenal', 'lang', 'en.json');
const cur = JSON.parse(fs.readFileSync(en, 'utf8'));
const add = JSON.parse(fs.readFileSync(path.resolve(__dirname, '..', '..', 'docs', 'lang-keys-rusted.json'), 'utf8'));
let n = 0;
for (const [k, v] of Object.entries(add)) if (!(k in cur)) { cur[k] = v; n++; }
if (n) fs.writeFileSync(en, JSON.stringify(cur, null, '\t') + '\n');
console.log('merged', n, 'keys');
