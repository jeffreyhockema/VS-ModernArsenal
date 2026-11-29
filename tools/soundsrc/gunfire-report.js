// v052-gunfire: measurements for docs/reports/v052-gunfire.md. Changes nothing.
//
//   node tools/soundsrc/gunfire-report.js [--before <git rev>] [--md]
//
// For every gunfire file (weapon/*-fire<n>, suppressed-*, distant-*): the file before the bake (from git, default 1d6c2ec = v051-integration
// before v052-gunfire) and the shipped file now: max momentary M (ffmpeg EBU R128, padded to 2 s, as loudness.js), max short-term S,
// max 100 ms loudness (K-weighted, own meter), true peak TP (ffmpeg), the crack gain reduction of the bake (OpenAL limiter model on the
// old file x3, threshold as the bake), and the sound test's 300 % path rendered offline: the OLD file as the game decodes it, three
// coherent voices at volume 1 (x3), through the OpenAL Soft 1.23 limiter model at its real threshold (0 dBFS), measured with the same
// meter; plus the hard-clip bracket (a float output without the limiter, clipped at full scale by the sink).
'use strict';
const fs = require('fs'), path = require('path'), os = require('os');
const { execFileSync, spawnSync } = require('child_process');
const OpenAL = require('./openal-limiter.js');

const FFMPEG_PINNED = 'C:/ProgramData/miniconda3/Library/bin/ffmpeg.exe';
const FF = process.env.MA_FFMPEG || (fs.existsSync(FFMPEG_PINNED) ? FFMPEG_PINNED : 'ffmpeg');
const SR = 44100;
const ROOT = path.resolve(__dirname, '../..');
const SND = path.join(ROOT, 'ModernArsenal/assets/modernarsenal/sounds');
const args = process.argv.slice(2);
const opt = (k, d) => { const i = args.indexOf(k); return i >= 0 ? args[i + 1] : d; };
const BEFORE = opt('--before', '1d6c2ec');
const TMP = fs.mkdtempSync(path.join(os.tmpdir(), 'ma-gunfire-'));

function decode(file) {
  const b = execFileSync(FF, ['-v', 'error', '-i', file, '-ac', '1', '-ar', String(SR), '-f', 'f32le', '-'], { maxBuffer: 1 << 28 });
  return new Float32Array(b.buffer.slice(b.byteOffset, b.byteOffset + b.length));
}
function ffMeasure(file) {
  const r = spawnSync(FF, ['-nostats', '-hide_banner', '-i', file, '-af', 'apad=whole_dur=2,ebur128=peak=true', '-f', 'null', '-'], { encoding: 'utf8', maxBuffer: 1 << 26 });
  const log = r.stderr || '';
  let m = -Infinity, s = -Infinity;
  for (const k of log.matchAll(/\bM:\s*(-?[\d.]+|-inf)\s+S:\s*(-?[\d.]+|-inf)/g)) {
    const mv = k[1] === '-inf' ? -Infinity : parseFloat(k[1]), sv = k[2] === '-inf' ? -Infinity : parseFloat(k[2]);
    if (mv > m) m = mv; if (sv > s) s = sv;
  }
  const sum = log.slice(log.lastIndexOf('Summary:'));
  return { m, s, tp: parseFloat((sum.match(/Peak:\s+(-?[\d.]+)\s+dBFS/) || [])[1]) };
}

// ---- K-weighted meter (BS.1770 pre-filter + RLB at 44.1 kHz), windows ending on a hop grid, file padded to 2 s
const KW = (() => {
  let f0 = 1681.974450955533, G = 3.999843853973347, Q = 0.7071752369554196, K = Math.tan(Math.PI * f0 / SR);
  const Vh = Math.pow(10, G / 20), Vb = Math.pow(Vh, 0.4996667741545416), a0 = 1 + K / Q + K * K;
  const pre = [(Vh + Vb * K / Q + K * K) / a0, 2 * (K * K - Vh) / a0, (Vh - Vb * K / Q + K * K) / a0, 2 * (K * K - 1) / a0, (1 - K / Q + K * K) / a0];
  f0 = 38.13547087602444; Q = 0.5003270373238773; K = Math.tan(Math.PI * f0 / SR);
  const rlb = [1, -2, 1, 2 * (K * K - 1) / (1 + K / Q + K * K), (1 - K / Q + K * K) / (1 + K / Q + K * K)];
  return [pre, rlb];
})();
function filt(x, co) {
  const [b0, b1, b2, a1, a2] = co, y = new Float64Array(x.length);
  let x1 = 0, x2 = 0, y1 = 0, y2 = 0;
  for (let i = 0; i < x.length; i++) { const v = b0 * x[i] + b1 * x1 + b2 * x2 - a1 * y1 - a2 * y2; x2 = x1; x1 = x[i]; y2 = y1; y1 = v; y[i] = v; }
  return y;
}
function kSquares(x) {
  const n = Math.max(x.length, 2 * SR), p = new Float64Array(n); p.set(x);
  const y = filt(filt(p, KW[0]), KW[1]);
  for (let i = 0; i < n; i++) y[i] *= y[i];
  return y;
}
function maxWindowed(sq, winS, hopS) {
  const W = Math.round(winS * SR), H = Math.round(hopS * SR), n = Math.max(sq.length, W), cum = new Float64Array(n + 1);
  for (let i = 0; i < n; i++) cum[i + 1] = cum[i] + (i < sq.length ? sq[i] : 0);
  let best = -Infinity;
  for (let e = H; e <= n; e += H) { const s = Math.max(0, e - W); const v = -0.691 + 10 * Math.log10(Math.max(1e-12, (cum[e] - cum[s]) / W)); if (v > best) best = v; }
  return best;
}
// ffmpeg's ebur128 updates M every 100 ms; the same grid here (checked: the JS M of a file equals ffmpeg's within 0.1 LU)
const momentary = (x) => maxWindowed(kSquares(x), 0.4, 0.1);
const loud100 = (x) => maxWindowed(kSquares(x), 0.1, 0.01);
const shortTerm = (x) => maxWindowed(kSquares(x), 3, 0.1);   // ffmpeg reports no short-term value for a 2 s file; the whole shot sits in one 3 s window

function gunfireFiles() {
  return fs.readdirSync(path.join(SND, 'weapon')).filter((f) => /^[a-z0-9]+-fire\d\.ogg$|^(suppressed|distant)-[a-z]+\d\.ogg$/.test(f)).sort();
}

const X3 = 3, BAKE_THR = -0.8;
function row(name) {
  const rel = 'ModernArsenal/assets/modernarsenal/sounds/weapon/' + name;
  const oldFile = path.join(TMP, name);
  fs.writeFileSync(oldFile, execFileSync('git', ['show', BEFORE + ':' + rel], { cwd: ROOT, maxBuffer: 1 << 26 }));
  const nowFile = path.join(ROOT, rel);
  const a = ffMeasure(oldFile), b = ffMeasure(nowFile);
  const xa = decode(oldFile), xb = decode(nowFile);
  const sum = OpenAL.voices(xa, X3, 1);
  const lim0 = OpenAL.limit(sum, SR, { thresholdDb: 0 });       // the sound test at 300 %, OpenAL's real threshold
  const limB = OpenAL.limit(sum, SR, { thresholdDb: BAKE_THR });   // the bake's start threshold (lowered per file for the true peak)
  const clip = OpenAL.clip(sum, 1);
  return {
    name: name.replace(/\.ogg$/, ''),
    mA: a.m, mB: b.m, sA: shortTerm(xa), sB: shortTerm(xb), tpA: a.tp, tpB: b.tp, l100A: loud100(xa), l100B: loud100(xb),
    mJsB: momentary(xb), m300: momentary(lim0.out), m300clip: momentary(clip), gr300: lim0.maxGrDb, grBake: limB.maxGrDb,
  };
}

const f1 = (v) => (v === -Infinity ? '-inf' : v.toFixed(1));
const rows = gunfireFiles().map(row);
fs.rmSync(TMP, { recursive: true, force: true });
if (args.includes('--json')) { console.log(JSON.stringify(rows, null, 1)); process.exit(0); }
console.log('| File | M before -> after | S before -> after | 100 ms before -> after | TP before -> after | crack GR (bake) | 300 % path: M (OpenAL limiter 0 dBFS) / M (hard clip) | baked - 300 % |');
console.log('|---|---|---|---|---|---|---|---|');
let worst = 0;
for (const r of rows) {
  const d = r.mJsB - r.m300; if (Math.abs(d) > Math.abs(worst)) worst = d;
  console.log(`| \`${r.name}\` | ${f1(r.mA)} -> **${f1(r.mB)}** | ${f1(r.sA)} -> ${f1(r.sB)} | ${f1(r.l100A)} -> ${f1(r.l100B)} | ${f1(r.tpA)} -> ${f1(r.tpB)} | ${r.grBake.toFixed(1)} dB | ${f1(r.m300)} / ${f1(r.m300clip)} | ${d >= 0 ? '+' : ''}${d.toFixed(1)} |`);
}
console.log(`\nlargest |baked - 300 % path| = ${Math.abs(worst).toFixed(2)} LU (JS meter on both; JS vs ffmpeg M of the shipped files: max ${Math.max(...rows.map((r) => Math.abs(r.mJsB - r.mB))).toFixed(2)} LU)`);
