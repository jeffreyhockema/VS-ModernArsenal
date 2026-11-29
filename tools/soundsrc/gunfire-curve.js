// v052-gunfire: the gunfire distance curves, old vs new, per gun, from the measured file levels. Changes nothing.
//
//   node tools/soundsrc/gunfire-curve.js [--levels <gunfire-report.js --json output>] [--md] [--check]
//
// Engine facts (VintagestoryLib 1.22.7, LoadedSoundNative.createSoundSource, see docs/reports/v051-loudness.md section 1): OpenAL
// exponent-distance-clamped model, rolloff k = ln(100) / ln(Range), reference distance = SoundParams.ReferenceDistance when it is not the
// default 3, else max(3, sqrt(Range) - 2); gain = (max(d, ref) / ref)^-k; PlaySoundAt skips the sound when the listener is beyond Range.
//
// Old (v051-loud .. v052-loudset): PlaySoundAt(range): close layer up to 0.85 x range (remote shots: range capped at 128), distant layer
// PlaySoundAt(min(320, 2.5 x range)) beyond. New (v052-gunfire, GunAcoustics.Curve): SoundParams with Range = the same range (same k) and
// ReferenceDistance = old ref x 10/3, so gain_new(d) = gain_old(0.3 d); the mod skips beyond min(640, range x 10/3); the hand-over moves
// to 0.85 x range x 10/3 (remote close range capped at 160); the distant layer gets a per-gun trim (GunAcoustics.DistantTrimDb, applied
// through its reference distance) that keeps the hand-over step within 2 dB.
// Levels: the file's max momentary loudness M plus the distance gain in dB = LUFS at the listener (call volume 1).
'use strict';
const fs = require('fs'), path = require('path');
const { execFileSync } = require('child_process');

const ROOT = path.resolve(__dirname, '../..');
const args = process.argv.slice(2);
const opt = (k, d) => { const i = args.indexOf(k); return i >= 0 ? args[i + 1] : d; };

// ---- constants mirrored from the C# (checked by --check against the sources)
const STRETCH = 10 / 3, MAX_AUDIBLE = 640, MAX_CLOSE = 160, OLD_MAX_CLOSE = 128, MAX_DISTANT = 320, DISTANT_MULT = 2.5, NEAR_FRACTION = 0.85;
const acoustics = fs.readFileSync(path.join(ROOT, 'ModernArsenal/src/Audio/GunAcoustics.cs'), 'utf8');
const props = fs.readFileSync(path.join(ROOT, 'ModernArsenal/src/Shared/FirearmProps.cs'), 'utf8');

const rolloff = (range) => -Math.log(0.01) / Math.log(range);
const engineRef = (range) => Math.max(3, Math.sqrt(range) - 2);
const db = (g) => 20 * Math.log10(g);
/** Old: PlaySoundAt(range). */
const oldGainDb = (range, d) => (d > range ? -Infinity : db(Math.pow(Math.max(d, engineRef(range)) / engineRef(range), -rolloff(range))));
/** New: SoundParams Range = range, ReferenceDistance = ref x STRETCH (x the trim), skipped beyond min(MAX_AUDIBLE, range x STRETCH). */
function curve(range, trimDb = 0) {
  const k = rolloff(range);
  return { range, k, ref: engineRef(range) * STRETCH * Math.pow(10, trimDb / (20 * k)), end: Math.min(MAX_AUDIBLE, range * STRETCH) };
}
const newGainDb = (c, d) => (d > c.end ? -Infinity : db(Math.pow(Math.max(d, c.ref) / c.ref, -c.k)));

// ---- guns: category default ranges from FirearmProps.cs, overrides and sounds from the item JSONs
const catRange = {};
for (const m of props.matchAll(/case "([a-z]+)":[^\n]*?p\.SoundRange = (\d+)f/g)) catRange[m[1]] = +m[2];
const defRange = +(/public float SoundRange = (\d+)f/.exec(props)[1]);
const gunDir = path.join(ROOT, 'ModernArsenal/assets/modernarsenal/itemtypes/gun');
const guns = fs.readdirSync(gunDir).filter((f) => f.endsWith('.json')).sort().map((f) => {
  const j = JSON.parse(fs.readFileSync(path.join(gunDir, f), 'utf8')), fa = j.attributes.firearm;
  const range = fa.soundRange || catRange[fa.category] || defRange;
  const heavy = !!fa.projectile || fa.caliber === '50bmg', pistol = fa.caliber === '22lr' || fa.category === 'pistol' || fa.category === 'smg';
  return { id: j.code.replace(/^gun-/, ''), category: fa.category, caliber: fa.caliber, range, fire: fa.sounds.fire.replace(/^modernarsenal:sounds\//, ''),
    dist: heavy ? 'weapon/distant-heavy' : pistol ? 'weapon/distant-pistol' : 'weapon/distant-rifle' };
});

// ---- the per-gun distant trims in GunAcoustics.cs
const trims = {};
for (const m of acoustics.matchAll(/\{\s*"(weapon\/[a-z0-9]+-fire)",\s*(-?[\d.]+)f\s*\}/g)) trims[m[1]] = +m[2];

// ---- measured levels (old = before the bake, new = now)
let levels = opt('--levels', null);
const rows = levels ? JSON.parse(fs.readFileSync(levels, 'utf8')) : JSON.parse(execFileSync('node', [path.join(__dirname, 'gunfire-report.js'), '--json'], { maxBuffer: 1 << 26 }));
const avgOf = (base, key) => { const v = rows.filter((r) => r.name.replace(/\d+$/, '') === base.replace(/^weapon\//, '')).map((r) => r[key]); return v.reduce((a, b) => a + b, 0) / v.length; };

function levelsFor(g, d) {
  const mcO = avgOf(g.fire, 'mA'), mdO = avgOf(g.dist, 'mA'), mcN = avgOf(g.fire, 'mB'), mdN = avgOf(g.dist, 'mB');
  const far = Math.min(MAX_DISTANT, Math.max(g.range, g.range * DISTANT_MULT));
  // old (remote listener)
  const cO = Math.min(g.range, OLD_MAX_CLOSE), nearO = Math.min(Math.max(8, g.range * NEAR_FRACTION), cO);
  const oldL = d <= nearO ? mcO + oldGainDb(cO, d) : mcO !== null && d <= far ? mdO + oldGainDb(far, d) : -Infinity;
  // new
  const cN = Math.min(g.range, MAX_CLOSE), nearN = Math.max(8, cN * NEAR_FRACTION) * STRETCH;
  const cc = curve(cN), dc = curve(far, trims[g.fire] || 0);
  const newL = d <= nearN ? mcN + newGainDb(cc, d) : mdN + newGainDb(dc, d);
  return { oldL, newL, layerO: d <= nearO ? 'close' : d <= far ? 'distant' : '-', layerN: d <= nearN ? 'close' : d <= dc.end ? 'distant' : '-',
    nearO, nearN, far, cc, dc, mcO, mdO, mcN, mdN, cO, cN };
}

function handover(g) {
  const L = levelsFor(g, 1);
  const h = L.nearN;
  const close = L.mcN + newGainDb(L.cc, h), dist = L.mdN + newGainDb(L.dc, h);
  const hO = L.nearO, closeO = L.mcO + oldGainDb(L.cO, hO), distO = L.mdO + oldGainDb(L.far, hO);
  return { h, step: dist - close, hO, stepO: distO - closeO, trim: trims[g.fire] || 0, untrimmed: dist - (trims[g.fire] || 0) - close };
}

const D = [5, 10, 30, 60, 100, 200, 300, 500, 640];
const f = (v) => (v === -Infinity ? '-' : v.toFixed(0));
const problems = [];
if (args.includes('--md')) {
  console.log('| Gun (range) | ' + D.map((d) => d + ' m').join(' | ') + ' | hand-over old -> new (step) | audible to |');
  console.log('|---|' + D.map(() => '---|').join('') + '---|---|');
}
for (const g of guns) {
  const h = handover(g), L = levelsFor(g, 1);
  const cells = D.map((d) => { const l = levelsFor(g, d); return `${f(l.oldL)} / **${f(l.newL)}**`; });
  const line = `| ${g.id} (${g.range}) | ${cells.join(' | ')} | ${h.hO.toFixed(0)} m (${h.stepO >= 0 ? '+' : ''}${h.stepO.toFixed(1)} dB) -> ${h.h.toFixed(0)} m (${h.step >= 0 ? '+' : ''}${h.step.toFixed(1)} dB${h.trim ? ', trim ' + h.trim + ' dB' : ''}) | ${L.dc.end.toFixed(0)} m |`;
  if (args.includes('--md')) console.log(line);
  else console.log(g.id.padEnd(10), String(g.range).padEnd(4), 'step old', h.stepO.toFixed(1).padStart(5), 'new', h.step.toFixed(1).padStart(5), 'untrimmed', h.untrimmed.toFixed(1).padStart(5), 'trim', h.trim, 'near', h.h.toFixed(0), 'end', L.dc.end.toFixed(0));
  if (Math.abs(h.step) > 2) problems.push(`${g.id}: hand-over step ${h.step.toFixed(1)} dB (> 2 dB): set a DistantTrimDb of about ${(-h.untrimmed).toFixed(1)}`);
}
// the curve identity gain_new(d) = gain_old(0.3 d) inside the old range
for (const r of [16, 48, 64, 80, 128, 160, 320]) for (const d of [1, 5, 10, 20, 0.3 * r * 0.999]) {
  const a = newGainDb(curve(r), d / 0.3), b = oldGainDb(r, d);
  if (Math.abs(a - b) > 1e-6 && !(a === -Infinity && b === -Infinity)) problems.push(`curve identity broken at range ${r}, d ${d}: ${a} vs ${b}`);
}
for (const [name, v, re] of [['DistanceStretch', STRETCH, /DistanceStretch = 10f \/ 3f/], ['MaxAudibleDistance', MAX_AUDIBLE, /MaxAudibleDistance = 640f/], ['MaxCloseRange', MAX_CLOSE, /MaxCloseRange = 160f/]])
  if (!re.test(acoustics)) problems.push(`GunAcoustics.${name} is no longer ${v}: update gunfire-curve.js`);
if (args.includes('--check') || problems.length) {
  if (problems.length) { console.log('\nPROBLEMS:'); for (const p of problems) console.log('  ' + p); process.exit(1); }
  console.log('\ngunfire curve check OK (hand-over steps within 2 dB, curve identity, constants)');
}
