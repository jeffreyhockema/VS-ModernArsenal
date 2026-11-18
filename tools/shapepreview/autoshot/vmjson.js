// Load / save config/viewmodel.json in its hand-readable layout (1-space indent, keyframes and short objects on one line).
// Used by the polish scripts that edit the view-model config programmatically.
'use strict';
const fs = require('fs');
const path = require('path');

const FILE = path.resolve(__dirname, '../../../ModernArsenal/assets/modernarsenal/config/viewmodel.json');

function inline(v) {
  if (v === null || typeof v !== 'object') return JSON.stringify(v);
  if (Array.isArray(v)) return '[' + v.map(inline).join(', ') + ']';
  const ks = Object.keys(v);
  if (!ks.length) return '{}';
  return '{ ' + ks.map((k) => JSON.stringify(k) + ': ' + inline(v[k])).join(', ') + ' }';
}

function fmt(v, depth) {
  if (v === null || typeof v !== 'object') return JSON.stringify(v);
  const pad = ' '.repeat(depth + 1), end = ' '.repeat(depth);
  const one = inline(v);
  const prim = Array.isArray(v) && v.every((x) => x === null || typeof x !== 'object');
  if (prim || (depth >= 2 && one.length + depth <= 170) || (v && typeof v === 'object' && !Array.isArray(v) && 't' in v)) return one;
  if (Array.isArray(v)) return '[\n' + v.map((x) => pad + fmt(x, depth + 1)).join(',\n') + '\n' + end + ']';
  const ks = Object.keys(v);
  if (!ks.length) return '{}';
  return '{\n' + ks.map((k) => pad + JSON.stringify(k) + ': ' + fmt(v[k], depth + 1)).join(',\n') + '\n' + end + '}';
}

module.exports = {
  FILE,
  load: () => JSON.parse(fs.readFileSync(FILE, 'utf8')),
  save: (j) => fs.writeFileSync(FILE, fmt(j, 0) + '\n'),
  fmt,
};
