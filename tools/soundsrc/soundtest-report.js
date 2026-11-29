#!/usr/bin/env node
// Markdown report of an in-game sound test (docs/DEVELOPMENT.md "Sound test").
//
//   node tools/soundsrc/soundtest-report.js <modernarsenal-soundtest.json> [--out report.md]
//
// Input: ModConfig/modernarsenal-soundtest.json written by the in-game sound test (per test: rating, loudness felt, notes, done; per
// sound: gain factor; files saved before v052-gunfire may also hold the removed A/B fields GunshotSet / PreferredSet, which are ignored).
// Output: the tests with ratings and notes, every tuned sound with its gain in % and dB grouped by loudness class
// (CLASSES of tools/soundsrc/loudness.js), and concrete proposals for new defaults. NOTHING is changed: baking the volumes in is a
// separate step (loudness class targets: edit CLASSES and run loudness.js --apply; call-site volumes: edit the code location printed).
'use strict';
const fs = require('fs'), path = require('path');

const ROOT = path.resolve(__dirname, '..', '..');
const args = process.argv.slice(2);
const outIdx = args.indexOf('--out');
const file = args.find((a, i) => !a.startsWith('--') && !(outIdx >= 0 && i === outIdx + 1));
if (!file || args.includes('--help')) {
  console.error('usage: node tools/soundsrc/soundtest-report.js <modernarsenal-soundtest.json> [--out report.md]');
  process.exit(file ? 0 : 2);
}
const data = JSON.parse(fs.readFileSync(file, 'utf8').replace(/^﻿/, ''));
const rawGains = data.Gains || data.gains || {};
// v052-gunfire: gains of gunfire sounds saved against the levels before the gunfire bake (GainBaseline missing or 0) would apply twice;
// the game moves them to SupersededGains when it loads the file, and this report treats a not yet migrated file the same way.
const baseline = data.GainBaseline ?? data.gainBaseline ?? 0;
const isGunfireKey = (k) => !k.includes(':') && /^weapon\/([a-z0-9]+-fire$|suppressed-|distant-)/.test(k);
const superseded = Object.assign({}, data.SupersededGains || data.supersededGains || {});
const gains = {};
for (const [k, g] of Object.entries(rawGains)) { if (baseline < 1 && isGunfireKey(k)) superseded[k] = g; else gains[k] = g; }
const tests = data.Tests || data.tests || {};

// ---- loudness classes (read from loudness.js without running it)
const src = fs.readFileSync(path.join(__dirname, 'loudness.js'), 'utf8');
const start = src.indexOf('const CLASSES = [');
const classes = start < 0 ? [] : new Function('return [' + src.slice(start + 'const CLASSES = ['.length, src.indexOf('\n];', start)) + ']')();
function classOf(key) {
  if (key.includes(':')) return null;
  for (const [re, name, t, , opts] of classes) if (new RegExp(re).test(key)) {
    // v052-gunfire: a 'follow' row has no literal target (pre + the lift of its reference class); a baked row is tuned through its `pre`
    let target = t;
    if (opts && opts.bake === 'follow') { const r = classes.find((c) => c[1] === opts.ref); target = opts.pre + (r[2] - r[4].pre); }
    return { name, target, re, baked: !!(opts && opts.bake) };
  }
  return null;
}

// ---- test order and titles (the C# catalog and en.json, so the report names the tests the way the panel does)
const cat = fs.readFileSync(path.join(ROOT, 'ModernArsenal', 'src', 'Debug', 'SoundTestCatalog.cs'), 'utf8');
const order = [...cat.matchAll(/\b(?:Gun|Add)\("([a-z0-9-]+)", "[a-z]+"/g)].map((m) => m[1]);
const lang = JSON.parse(fs.readFileSync(path.join(ROOT, 'ModernArsenal', 'assets', 'modernarsenal', 'lang', 'en.json'), 'utf8'));
const title = (id) => lang['soundtest-t-' + id] || id;

const dbv = (g) => (g <= 0 ? -Infinity : 20 * Math.log10(g));
const pct = (g) => Math.round(g * 100) + ' %';
const db = (g) => (g <= 0 ? '-inf dB' : (dbv(g) >= 0 ? '+' : '') + dbv(g).toFixed(1) + ' dB');
const loudWord = ['much too quiet', 'too quiet', 'a little quiet', 'right', 'a little loud', 'too loud', 'much too loud'];
const median = (a) => { const s = [...a].sort((x, y) => x - y); const m = s.length >> 1; return s.length % 2 ? s[m] : (s[m - 1] + s[m]) / 2; };

// where a sound is played (first source hit), so a call-site volume change has an address
function callSite(key) {
  const base = key.includes(':') ? key.split(':')[1].replace(/^[a-z]+\//, '') : key.replace(/^[a-z]+\//, '');
  let hit = '';
  const walk = (d) => {
    for (const e of fs.readdirSync(d, { withFileTypes: true })) {
      if (hit) return;
      const p = path.join(d, e.name);
      if (e.isDirectory()) { if (!/^(bin|obj)$/.test(e.name)) walk(p); continue; }
      if (!p.endsWith('.cs') && !p.endsWith('.json')) continue;
      if (/[\\/](Admin|Debug)[\\/]/.test(p)) continue;
      const lines = fs.readFileSync(p, 'utf8').split(/\r?\n/);
      for (let i = 0; i < lines.length; i++) {
        if (lines[i].includes(base) && !/^\s*\/\//.test(lines[i])) { hit = path.relative(ROOT, p).split(path.sep).join('/') + ':' + (i + 1); return; }
      }
    }
  };
  try {
    walk(path.join(ROOT, 'ModernArsenal', 'src'));
    if (!hit) walk(path.join(ROOT, 'ModernArsenal', 'assets', 'modernarsenal', 'itemtypes'));
  } catch (e) { /* no address */ }
  return hit;
}

const lines = [];
const out = (s = '') => lines.push(s);
const done = Object.values(tests).filter((r) => r.Done || r.done).length;
out('# Sound test report');
out();
out(`- File: \`${path.basename(file)}\`, saved ${data.Saved || data.saved || '?'} (mod ${data.ModVersion || data.modVersion || '?'})`);
out(`- Tests with notes or ratings: ${Object.keys(tests).length} of ${order.length || '?'}, marked done: ${done}`);
out(`- Tuned sounds: ${Object.keys(gains).length}; "apply tuned volumes" was ${data.ApplyTuned === false ? 'OFF' : 'on'} when saved`);
out(`- Gain baseline: ${baseline < 1 ? '0 (saved before the v052-gunfire bake)' : baseline}${Object.keys(superseded).length ? `; ${Object.keys(superseded).length} gunfire gain(s) superseded by the v052-gunfire bake (below, not proposed)` : ''}`);
out();
out('## Tests');
out();
out('| # | Test | Done | Quality | Loudness felt | Notes |');
out('|---|---|---|---|---|---|');
const ids = order.length ? order : Object.keys(tests);
ids.forEach((id, i) => {
  const r = tests[id];
  if (!r) return;
  const loud = r.Loudness ?? r.loudness ?? 0, q = r.Rating ?? r.rating ?? 0;
  const notes = String(r.Notes ?? r.notes ?? '').replace(/\r?\n/g, ' ').replace(/\|/g, '/');
  out(`| ${i + 1} | ${title(id)} (\`${id}\`) | ${(r.Done ?? r.done) ? 'yes' : ''} | ${q ? q + '/5' : '-'} | ${loud > 0 ? '+' : ''}${loud} (${loudWord[loud + 3]}) | ${notes} |`);
});

out();
if (Object.keys(superseded).length) {
  out();
  out('## Superseded by the v052-gunfire bake');
  out();
  out('These gains were tuned against the gunfire levels before v052-gunfire, which baked the sound test\'s 300 % into every fire, suppressed and distant file (docs/reports/v052-gunfire.md). Applied now they would count twice, so the game ignores them (it shows 100 %) and this report proposes nothing for them; tune them again if needed.');
  out();
  out('| Sound | Gain when saved |');
  out('|---|---|');
  for (const [k, g] of Object.entries(superseded).sort()) out(`| \`${k}\` | ${pct(g)} (${db(g)}) - superseded by the v052-gunfire bake |`);
}

out();
out('## Tuned sounds by loudness class');
out();
const byClass = new Map();
for (const [key, g] of Object.entries(gains)) {
  const c = classOf(key);
  const name = c ? `${c.name} (target ${c.target} LUFS-M)` : key.includes(':') ? 'vanilla sound played by the mod' : 'unclassified';
  if (!byClass.has(name)) byClass.set(name, []);
  byClass.get(name).push({ key, g });
}
if (!byClass.size) out('_No sound was tuned._');
for (const [name, items] of [...byClass].sort((a, b) => a[0].localeCompare(b[0]))) {
  out(`### ${name}`);
  out();
  out('| Sound | Gain | dB |');
  out('|---|---|---|');
  for (const { key, g } of items.sort((a, b) => a.key.localeCompare(b.key))) out(`| \`${key}\` | ${pct(g)} | ${db(g)} |`);
  out();
}

// ---- proposals
out('## Proposed default changes');
out();
let n = 0;
const groups = new Map();   // class row -> tuned sounds of it
for (const [key, g] of Object.entries(gains)) {
  const c = classOf(key);
  if (!c) continue;
  const k = c.name + '|' + c.re;
  if (!groups.has(k)) groups.set(k, { c, items: [] });
  groups.get(k).items.push({ key, g });
}
const covered = new Set();
for (const { c, items } of groups.values()) {
  const dbs = items.map((i) => dbv(i.g)).filter(isFinite);
  if (items.length < 2 || !dbs.length) continue;
  const med = median(dbs), spread = Math.max(...dbs) - Math.min(...dbs);
  if (spread <= 2 && Math.abs(med) >= 0.5) {   // tuned together: change the class target
    n++;
    out(`${n}. **Class "${c.name}"**: target ${c.target} -> ${(c.target + med).toFixed(1)} LUFS-M (${med >= 0 ? '+' : ''}${med.toFixed(1)} dB, from ${items.length} tuned sounds: ${items.map((i) => '`' + i.key + '`').join(', ')}). Edit its row in \`tools/soundsrc/loudness.js\` CLASSES, then \`node tools/soundsrc/loudness.js --apply --filter <name>\`.`);
    items.forEach((i) => covered.add(i.key));
  }
}
for (const [key, g] of Object.entries(gains).sort((a, b) => a[0].localeCompare(b[0]))) {
  if (covered.has(key)) continue;
  if (isFinite(dbv(g)) && Math.abs(dbv(g)) < 0.5) continue;
  const c = classOf(key), site = callSite(key);
  n++;
  if (c && c.baked) out(`${n}. **\`${key}\`** (${c.name}, baked v052-gunfire class): ${pct(g)} (${db(g)}). Move its CLASSES row's \`pre\` by ${dbv(g) >= 0 ? '+' : ''}${dbv(g).toFixed(1)} dB (the level before the 300 % bake; the limiter makes the result non-linear), run \`node tools/soundsrc/loudness.js --apply --filter <name>\` and set the row's target to the new class average, or multiply the volume at its call site${site ? ' (' + site + ')' : ''} by ${g.toFixed(2)}.`);
  else if (c) out(`${n}. **\`${key}\`** (${c.name}): ${pct(g)} (${db(g)}). Either give the file its own target of ${(c.target + dbv(g)).toFixed(1)} LUFS-M (a per-file row before the class row in CLASSES), or multiply the volume at its call site${site ? ' (' + site + ')' : ''} by ${g.toFixed(2)}.`);
  else out(`${n}. **\`${key}\`**: ${pct(g)} (${db(g)}). Multiply the volume at its call site${site ? ' (' + site + ')' : ''} by ${g.toFixed(2)}.`);
}
if (!n) out('_No gain was changed: nothing to bake in._');

out();
out('## Loudness felt (rated per test, independent of the gain sliders)');
out();
const adv = [];
for (const id of ids) {
  const r = tests[id];
  if (!r) continue;
  const loud = r.Loudness ?? r.loudness ?? 0;
  if (!loud) continue;
  adv.push(`- \`${id}\` felt "${loudWord[loud + 3]}" (${loud > 0 ? '+' : ''}${loud}): ${String(r.Notes ?? r.notes ?? '').replace(/\r?\n/g, ' ').slice(0, 120) || 'no note'}`);
}
out(adv.length ? adv.join('\n') : '_Every rated test was "right"._');
out();
out('_Dev tool output: no default was changed. A gain is a factor on the played volume (1.00 = shipped): +3 dB is a factor 1.41, +6 dB a factor 2._');
const text = lines.join('\n') + '\n';
if (outIdx >= 0 && args[outIdx + 1]) { fs.writeFileSync(args[outIdx + 1], text); console.error('wrote ' + args[outIdx + 1]); } else process.stdout.write(text);
