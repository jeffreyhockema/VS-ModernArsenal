#!/usr/bin/env node
// v052-loudset: the experimental LOUD gunshot set "B" (docs/SOUNDS.md "Loud set (B), experimental", docs/reports/v052-loudset.md).
//
//   node tools/soundsrc/design-loud.js                  build every set-B file into sounds/weapon/loud/ (from the pristine masters)
//   node tools/soundsrc/design-loud.js --filter m4a1    only files whose name contains "m4a1"
//   node tools/soundsrc/design-loud.js --measure [--md] A vs B table (max momentary M, max short-term S, max 100 ms, true peak, tail)
//   node tools/soundsrc/design-loud.js --check          exit 1 unless every set-B file exists, sits within +-1 LU of its target,
//                                                       peaks <= -1 dBTP and the ladder holds
//   node tools/soundsrc/design-loud.js --sheets <dir>   A/B spectrogram + waveform sheets (JPG) of six representative guns
//
// Why: a single Vintage Story sound cannot play above volume 1 (SoundParams.Volume and OpenAL clamp), the set-A fire files already
// peak at full scale, and a gunshot's 400 ms loudness is set by its 20-30 ms crack (docs/reports/v051-loudness.md section 3), so the
// set-A shots measure only -20..-25 LUFS-M. Set B gets its loudness from DENSITY, not peak: per caliber class it adds
//   (a) a body / boom layer: the master's own 60-250 Hz band, saturated, plus a designed thump (a pitch-gliding sine + low noise),
//       60-150 ms long;
//   (b) an outdoor reflection tail: convolution with a synthetic impulse response (diffuse early reflections, no hard slap-back, and
//       a three-band exponentially decaying noise tail that darkens as it decays), length by class, shorter on full-auto guns;
//   (c) parallel compression and soft saturation of the crack (the crack itself stays on top, first and recognisable);
//   (d) a look-ahead true-peak limiter (ceiling -1.6 dBFS on a 4x oversampled estimate; every encoded file is verified <= -1 dBTP).
// The density (body + tail level) and the drive into the limiter (at most MAX_DRIVE dB) are searched per file to hit the class target.
// Every variant is built from its own master with its own impulse response seed, so the variants of one gun stay distinct.
//
// Set A (sounds/weapon/<name>.ogg) is never touched. Input: tools/soundsrc/loudness-orig/weapon/<name>.ogg (the pristine masters).
// Output: sounds/weapon/loud/<name>.ogg, mono 44.1 kHz Ogg Vorbis q5 with +bitexact (a re-run is byte-identical with the same ffmpeg).
// ffmpeg: this machine has two builds whose encodes differ; the committed files are miniconda's 4.3.1 build, used here by full path
// when it exists (override with MA_FFMPEG). Metric: as loudness.js (EBU R128 max momentary of the file padded to 2 s).
'use strict';
const fs = require('fs'), path = require('path'), os = require('os');
const { execFileSync, spawnSync } = require('child_process');

const SR = 44100;
const ROOT = path.resolve(__dirname, '..', '..');
const SND = path.join(ROOT, 'ModernArsenal', 'assets', 'modernarsenal', 'sounds');
const ORIG = path.join(__dirname, 'loudness-orig', 'weapon');
const OUT = path.join(SND, 'weapon', 'loud');
const CONDA_FF = 'C:/ProgramData/miniconda3/Library/bin/ffmpeg.exe';
const FF = process.env.MA_FFMPEG || (fs.existsSync(CONDA_FF) ? CONDA_FF : 'ffmpeg');
const TMP = fs.mkdtempSync(path.join(os.tmpdir(), 'maloud-'));
const args = process.argv.slice(2);
const flag = (f) => args.includes(f);
const opt = (f) => { const i = args.indexOf(f); return i >= 0 ? args[i + 1] : null; };
const filter = opt('--filter');

const MAX_DRIVE = 4;      // dB of drive into the limiter at most (only when the density is already at MAX_DENSITY)
const MAX_DENSITY = 12, MIN_DENSITY = -12;   // dB the body + tail may move from the class design
const DRIVE = 1.5;          // default dB of drive into the limiter: a light crack limit; the loudness comes from the density search
const CEILING_DB = -1.6;  // limiter ceiling on the oversampled estimate; the encoded file is verified <= -1 dBTP

// ---------------------------------------------------------------- classes
// target: max momentary LUFS of the file. Set A for comparison (loudness.js): .22 -24.5, pistol / SMG -23, magnum -22.5, rifle -22.5,
// battle / hunting -21.5, shotgun -21.5 / -21, sniper -21, Barrett -20.5, RPG -15.5, M79 -23, suppressed -34 / -33, distant -29.5 / -28 / -26.
// Vanilla (v051-loudness.md section 2): bow release -21.9, heavy shield block -17.6, bear roar -10.8, wolf howl -12, ore bomb -12.1,
// medium / large explosion -9.2 / -10.6, near thunder -10.1; our explosion -11.7.
// tail: T60 of the reflection tail (s); body: thump start / end frequency (Hz), length (s), level; tailG: tail level (x crack energy);
// auto: full-auto gun (shorter tail, less low-band smear between shots); er: number of diffuse early reflections.
const CLASSES = [
  { re: /^marlin39a-fire/, name: 'rimfire .22', target: -19, tail: 0.4, body: [170, 95, 0.06, 0.22], tailG: 1.4, er: 3, wet: 0.2, sat: 1.1 },
  { re: /^(m1911|m9)-fire/, name: 'pistol', target: -16.5, tail: 0.7, body: [135, 62, 0.07, 0.35], tailG: 1.2, er: 4, wet: 0.4 },
  { re: /^(mp5|ump45|thompson)-fire/, name: 'smg', target: -16.5, tail: 0.5, body: [135, 62, 0.06, 0.32], tailG: 1.2, er: 3, auto: true },
  { re: /^(deagle|sw27)-fire/, name: 'magnum', target: -15.5, tail: 0.85, body: [110, 50, 0.09, 0.5], tailG: 1.4, er: 4 },
  { re: /^(m4a1|ak47)-fire/, name: 'intermediate rifle', target: -15, tail: 0.9, body: [120, 55, 0.08, 0.42], tailG: 1.5, er: 5, auto: true },
  { re: /^m249-fire/, name: 'lmg 5.56', target: -15, tail: 0.75, body: [120, 55, 0.08, 0.42], tailG: 1.5, er: 4, auto: true },
  { re: /^marlin336-fire/, name: 'lever rifle .30-30', target: -15, tail: 1.2, body: [115, 52, 0.09, 0.45], tailG: 1.5, er: 5 },
  { re: /^(scarh|bar|lewis)-fire/, name: 'full-power automatic', target: -14, tail: 1.0, body: [100, 48, 0.1, 0.55], tailG: 1.6, er: 5, auto: true },
  { re: /^(garand|model70|m40a3)-fire/, name: 'full-power rifle', target: -14, tail: 1.5, body: [100, 48, 0.11, 0.55], tailG: 1.7, er: 6 },
  { re: /^(r870|spas12|win21)-fire/, name: 'shotgun', target: -14, tail: 1.5, body: [90, 44, 0.13, 0.65], tailG: 1.6, er: 6 },
  { re: /^barrett-fire/, name: 'barrett .50', target: -11.5, tail: 2.0, body: [75, 36, 0.15, 0.8], tailG: 3.0, er: 6, maxDrive: 6.5 },
  { re: /^rpg7-fire/, name: 'rpg launch', target: -12, tail: 2.0, body: [70, 34, 0.15, 0.7], tailG: 1.6, er: 5, maxDrive: 6 },
  { re: /^m79-fire/, name: 'grenade launcher', target: -17, tail: 1.6, body: [90, 44, 0.12, 0.7], tailG: 1.3, er: 4 },
  // suppressed shots stay about 11 / 10.5 LU under their gun class, as in set A (loudness.js requires >= 10)
  { re: /^suppressed-pistol/, name: 'suppressed pistol', target: -27.5, tail: 0.3, body: [140, 70, 0.05, 0.25], tailG: 0.9, er: 2 },
  { re: /^suppressed-rifle/, name: 'suppressed rifle', target: -25.5, tail: 0.35, body: [130, 64, 0.05, 0.25], tailG: 0.9, er: 2 },
  // distant variants: the close-to-distant hand-over at 85 % of the range keeps the set-A step (distant = close class - 6.5 / 5.5 / 5.5 LU)
  { re: /^distant-pistol/, name: 'distant pistol', target: -23, tail: 1.2, body: [0, 0, 0.1, 0.3], tailG: 1.4, er: 3, distant: true },
  { re: /^distant-rifle/, name: 'distant rifle', target: -20.5, tail: 1.6, body: [0, 0, 0.12, 0.35], tailG: 1.5, er: 4, distant: true },
  { re: /^distant-heavy/, name: 'distant heavy', target: -17.5, tail: 2.0, body: [0, 0, 0.15, 0.45], tailG: 1.6, er: 4, distant: true },
];
const classOf = (name) => CLASSES.find((c) => c.re.test(name)) || null;
// the ladder (class averages): each must be quieter than the next
const LADDER = [['rimfire .22', 'pistol'], ['pistol', 'magnum'], ['smg', 'intermediate rifle'], ['magnum', 'intermediate rifle'], ['intermediate rifle', 'full-power rifle'],
  ['full-power rifle', 'barrett .50'], ['shotgun', 'barrett .50'], ['intermediate rifle', 'rpg launch'], ['grenade launcher', 'intermediate rifle'],
  ['distant pistol', 'distant rifle'], ['distant rifle', 'distant heavy']];
const EXPLOSION_MIN = -12.1;   // the quietest vanilla explosion (ore bomb): only the Barrett may sit above it

function sourceNames() {
  return fs.readdirSync(ORIG).filter((f) => f.endsWith('.ogg')).map((f) => f.slice(0, -4))
    .filter((n) => classOf(n) && (!filter || n.includes(filter))).sort();
}

// ---------------------------------------------------------------- io
function decode(file) {
  const b = execFileSync(FF, ['-v', 'error', '-i', file, '-ac', '1', '-ar', String(SR), '-f', 'f32le', '-'], { maxBuffer: 1 << 28 });
  return Float64Array.from(new Float32Array(b.buffer.slice(b.byteOffset, b.byteOffset + b.length)));
}
function writeWav(file, x) {
  const n = x.length, b = Buffer.alloc(44 + n * 4);
  b.write('RIFF', 0); b.writeUInt32LE(36 + n * 4, 4); b.write('WAVEfmt ', 8); b.writeUInt32LE(16, 16); b.writeUInt16LE(3, 20); b.writeUInt16LE(1, 22);
  b.writeUInt32LE(SR, 24); b.writeUInt32LE(SR * 4, 28); b.writeUInt16LE(4, 32); b.writeUInt16LE(32, 34); b.write('data', 36); b.writeUInt32LE(n * 4, 40);
  for (let i = 0; i < n; i++) b.writeFloatLE(x[i], 44 + i * 4);
  fs.writeFileSync(file, b);
}
function encode(x, out) {
  const wav = path.join(TMP, 'o.wav');
  writeWav(wav, x);
  fs.mkdirSync(path.dirname(out), { recursive: true });
  execFileSync(FF, ['-v', 'error', '-y', '-i', wav, '-ac', '1', '-ar', String(SR), '-fflags', '+bitexact', '-flags:a', '+bitexact', '-c:a', 'libvorbis', '-q:a', '5', out]);
}
/** ffmpeg EBU R128 of a file padded to 2 s (as loudness.js): max momentary M, max short-term S, true peak TP. */
function measureFF(file) {
  const r = spawnSync(FF, ['-nostats', '-hide_banner', '-i', file, '-af', 'apad=whole_dur=2,ebur128=peak=true', '-f', 'null', '-'], { encoding: 'utf8', maxBuffer: 1 << 26 });
  const log = r.stderr || '';
  let m = -Infinity, s = -Infinity;
  for (const k of log.matchAll(/\bM:\s*(-?[\d.]+|-inf)\s+S:\s*(-?[\d.]+|-inf)/g)) {
    const mv = k[1] === '-inf' ? -Infinity : parseFloat(k[1]), sv = k[2] === '-inf' ? -Infinity : parseFloat(k[2]);
    if (mv > m) m = mv; if (sv > s) s = sv;
  }
  const sum = log.slice(log.lastIndexOf('Summary:'));
  const tp = parseFloat((sum.match(/Peak:\s+(-?[\d.]+)\s+dBFS/) || [])[1]);
  return { m, s, tp };
}

// ---------------------------------------------------------------- dsp
function rng(seed) { let a = seed >>> 0; return () => { a = (a + 0x6D2B79F5) >>> 0; let t = a; t = Math.imul(t ^ (t >>> 15), t | 1); t ^= t + Math.imul(t ^ (t >>> 7), t | 61); return ((t ^ (t >>> 14)) >>> 0) / 4294967296; }; }
function hash(s) { let h = 2166136261; for (let i = 0; i < s.length; i++) { h ^= s.charCodeAt(i); h = Math.imul(h, 16777619); } return h >>> 0; }
const db2 = (d) => Math.pow(10, d / 20);
const peakOf = (x) => { let p = 0; for (let i = 0; i < x.length; i++) { const a = Math.abs(x[i]); if (a > p) p = a; } return p; };

// RBJ biquads, direct form I
function biquad(type, f, q, gainDb = 0) {
  const w = 2 * Math.PI * f / SR, c = Math.cos(w), s = Math.sin(w), al = s / (2 * q), A = Math.pow(10, gainDb / 40);
  let b0, b1, b2, a0, a1, a2;
  if (type === 'lp') { b0 = (1 - c) / 2; b1 = 1 - c; b2 = (1 - c) / 2; a0 = 1 + al; a1 = -2 * c; a2 = 1 - al; }
  else if (type === 'hp') { b0 = (1 + c) / 2; b1 = -(1 + c); b2 = (1 + c) / 2; a0 = 1 + al; a1 = -2 * c; a2 = 1 - al; }
  else if (type === 'peak') { b0 = 1 + al * A; b1 = -2 * c; b2 = 1 - al * A; a0 = 1 + al / A; a1 = -2 * c; a2 = 1 - al / A; }
  else throw new Error(type);
  return [b0 / a0, b1 / a0, b2 / a0, a1 / a0, a2 / a0];
}
function filt(x, co) {
  const [b0, b1, b2, a1, a2] = co, y = new Float64Array(x.length);
  let x1 = 0, x2 = 0, y1 = 0, y2 = 0;
  for (let i = 0; i < x.length; i++) { const v = b0 * x[i] + b1 * x1 + b2 * x2 - a1 * y1 - a2 * y2; x2 = x1; x1 = x[i]; y2 = y1; y1 = v; y[i] = v; }
  return y;
}
const lp = (x, f, n = 2) => { for (let k = 0; k < n / 2; k++) x = filt(x, biquad('lp', f, 0.7071)); return x; };
const hp = (x, f, n = 2) => { for (let k = 0; k < n / 2; k++) x = filt(x, biquad('hp', f, 0.7071)); return x; };

// iterative radix-2 FFT (in place) and linear convolution
function fft(re, im, inv) {
  const n = re.length;
  for (let i = 1, j = 0; i < n; i++) { let bit = n >> 1; for (; j & bit; bit >>= 1) j ^= bit; j ^= bit; if (i < j) { [re[i], re[j]] = [re[j], re[i]]; [im[i], im[j]] = [im[j], im[i]]; } }
  for (let len = 2; len <= n; len <<= 1) {
    const ang = 2 * Math.PI / len * (inv ? 1 : -1), wr = Math.cos(ang), wi = Math.sin(ang);
    for (let i = 0; i < n; i += len) {
      let cr = 1, ci = 0;
      for (let j = 0; j < len / 2; j++) {
        const ar = re[i + j], ai = im[i + j], br = re[i + j + len / 2] * cr - im[i + j + len / 2] * ci, bi = re[i + j + len / 2] * ci + im[i + j + len / 2] * cr;
        re[i + j] = ar + br; im[i + j] = ai + bi; re[i + j + len / 2] = ar - br; im[i + j + len / 2] = ai - bi;
        const t = cr * wr - ci * wi; ci = cr * wi + ci * wr; cr = t;
      }
    }
  }
  if (inv) for (let i = 0; i < n; i++) { re[i] /= n; im[i] /= n; }
}
function convolve(x, h) {
  let n = 1; while (n < x.length + h.length) n <<= 1;
  const ar = new Float64Array(n), ai = new Float64Array(n), br = new Float64Array(n), bi = new Float64Array(n);
  ar.set(x); br.set(h);
  fft(ar, ai, false); fft(br, bi, false);
  for (let i = 0; i < n; i++) { const r = ar[i] * br[i] - ai[i] * bi[i], im = ar[i] * bi[i] + ai[i] * br[i]; ar[i] = r; ai[i] = im; }
  fft(ar, ai, true);
  return ar.slice(0, x.length + h.length - 1);
}

/** Envelope-follower compressor (feed-forward, peak detector). Returns the compressed copy (not mixed). */
function compress(x, thrDb, ratio, attMs, relMs) {
  const at = Math.exp(-1 / (attMs * 1e-3 * SR)), rl = Math.exp(-1 / (relMs * 1e-3 * SR)), thr = db2(thrDb), y = new Float64Array(x.length);
  let env = 0;
  for (let i = 0; i < x.length; i++) {
    const a = Math.abs(x[i]);
    env = a > env ? at * env + (1 - at) * a : rl * env + (1 - rl) * a;
    const g = env > thr ? Math.pow(env / thr, 1 / ratio - 1) : 1;
    y[i] = x[i] * g;
  }
  return y;
}
const softSat = (x, k) => { const d = Math.tanh(k), y = new Float64Array(x.length); for (let i = 0; i < x.length; i++) y[i] = Math.tanh(k * x[i]) / d; return y; };

// 4x oversampled absolute value (windowed-sinc interpolation, 16 taps per phase): the limiter's true-peak estimate
const OS = 4, TAPS = 16;
const POLY = (() => {
  const ph = [];
  for (let p = 0; p < OS; p++) {
    const k = [];
    for (let t = -TAPS / 2 + 1; t <= TAPS / 2; t++) { const d = t - p / OS; const s = d === 0 ? 1 : Math.sin(Math.PI * d) / (Math.PI * d); const w = 0.5 + 0.5 * Math.cos(Math.PI * d / (TAPS / 2)); k.push(s * w); }
    ph.push(k);
  }
  return ph;
})();
function truePeakAbs(x) {
  const y = new Float64Array(x.length);
  for (let i = 0; i < x.length; i++) {
    let m = Math.abs(x[i]);
    for (let p = 1; p < OS; p++) {
      let v = 0; const k = POLY[p];
      for (let t = 0; t < TAPS; t++) { const j = i + t - TAPS / 2 + 1; if (j >= 0 && j < x.length) v += x[j] * k[t]; }
      if (Math.abs(v) > m) m = Math.abs(v);
    }
    y[i] = m;
  }
  return y;
}
/**
 * Offline look-ahead limiter. tp: the 4x oversampled |x| (truePeakAbs) of the unscaled input, gain: the drive (linear).
 * Needed gain per sample, held over +-L (sliding minimum), release, then a centred box average of half that width: at every peak the
 * applied gain is <= the needed gain, so the oversampled peak never exceeds the ceiling.
 */
function limit(x, tp, gain, ceilDb, attMs = 1.5, relMs = 60) {
  const c = db2(ceilDb), L = Math.max(2, Math.round(attMs * 1e-3 * SR)), n = x.length, need = new Float64Array(n);
  for (let i = 0; i < n; i++) { const p = tp[i] * gain; need[i] = p > c ? c / p : 1; }
  const held = new Float64Array(n), dq = new Int32Array(n);
  let h = 0, t = 0, next = 0;
  for (let i = 0; i < n; i++) {   // min over [i-L, i+L]
    while (next < n && next <= i + L) { while (t > h && need[dq[t - 1]] >= need[next]) t--; dq[t++] = next; next++; }
    while (dq[h] < i - L) h++;
    held[i] = need[dq[h]];
  }
  const a = 1 - Math.exp(-1 / (relMs * 1e-3 * SR)), rel = new Float64Array(n);
  let g = 1;
  for (let i = 0; i < n; i++) { g = Math.min(held[i], g + (1 - g) * a); rel[i] = g; }
  const half = L >> 1, cum = new Float64Array(n + 1), y = new Float64Array(n);
  for (let i = 0; i < n; i++) cum[i + 1] = cum[i] + rel[i];
  for (let i = 0; i < n; i++) {
    const lo = Math.max(0, i - half), hi = Math.min(n - 1, i + half);
    y[i] = x[i] * gain * Math.min(rel[i], (cum[hi + 1] - cum[lo]) / (hi - lo + 1));
  }
  return y;
}

// ---------------------------------------------------------------- loudness meter (EBU R128, libebur128 coefficients for 44.1 kHz)
const KW = (() => {
  let f0 = 1681.974450955533, G = 3.999843853973347, Q = 0.7071752369554196, K = Math.tan(Math.PI * f0 / SR);
  const Vh = Math.pow(10, G / 20), Vb = Math.pow(Vh, 0.4996667741545416), a0 = 1 + K / Q + K * K;
  const pre = [(Vh + Vb * K / Q + K * K) / a0, 2 * (K * K - Vh) / a0, (Vh - Vb * K / Q + K * K) / a0, 2 * (K * K - 1) / a0, (1 - K / Q + K * K) / a0];
  f0 = 38.13547087602444; Q = 0.5003270373238773; K = Math.tan(Math.PI * f0 / SR);
  const rlb = [1, -2, 1, 2 * (K * K - 1) / (1 + K / Q + K * K), (1 - K / Q + K * K) / (1 + K / Q + K * K)];
  return [pre, rlb];
})();
function kSquares(x) {
  const n = Math.max(x.length, 2 * SR), p = new Float64Array(n); p.set(x);
  const y = filt(filt(p, KW[0]), KW[1]);
  for (let i = 0; i < n; i++) y[i] *= y[i];
  return y;
}
/** Max loudness over windows of winS seconds stepped by hopS (window ends at multiples of hopS, zeros before the start). */
function maxWindowed(sq, winS, hopS) {
  const W = Math.round(winS * SR), H = Math.round(hopS * SR), n = Math.max(sq.length, W), cum = new Float64Array(n + 1);
  for (let i = 0; i < n; i++) cum[i + 1] = cum[i] + (i < sq.length ? sq[i] : 0);
  let best = -Infinity;
  for (let e = H; e <= n; e += H) { const s = Math.max(0, e - W); const v = -0.691 + 10 * Math.log10(Math.max(1e-12, (cum[e] - cum[s]) / W)); if (v > best) best = v; }
  return best;
}
const momentary = (x) => maxWindowed(kSquares(x), 0.4, 0.1);
const loud100 = (x) => maxWindowed(kSquares(x), 0.1, 0.01);
const shortTerm = (x) => maxWindowed(kSquares(x), 3, 0.1);   // the whole file inside one 3 s window for every file here
/** Tail length: last time the 10 ms RMS is within 40 dB of its maximum. */
function tailLen(x) {
  const W = Math.round(0.01 * SR), r = [];
  for (let i = 0; i + W <= x.length; i += W) { let s = 0; for (let j = i; j < i + W; j++) s += x[j] * x[j]; r.push(Math.sqrt(s / W)); }
  const mx = Math.max(...r), thr = mx * db2(-40);
  let last = 0; for (let k = 0; k < r.length; k++) if (r[k] >= thr) last = k;
  return (last + 1) * 0.01;
}

// ---------------------------------------------------------------- the design
/** Synthetic outdoor impulse response: diffuse early reflections (short noise bursts, never a clean slap-back) + a three-band decaying tail. */
function makeIR(cls, rand) {
  const T = cls.tail * (cls.distant ? 1 : 1), len = Math.round((T * 1.05 + 0.06) * SR), ir = new Float64Array(len);
  const noise = new Float64Array(len); for (let i = 0; i < len; i++) noise[i] = (rand() + rand() + rand() - 1.5) * 1.15;
  const low = lp(noise, 350, 4), high = hp(noise, 2800, 4), mid = new Float64Array(len);
  for (let i = 0; i < len; i++) mid[i] = noise[i] - low[i] - high[i];
  const pre = 0.006 + rand() * 0.008, build = cls.auto ? 0.012 : 0.02;
  // T60 per band: an outdoor tail keeps its low end longest; the top dies fast (air, foliage)
  const tL = T, tM = T * 0.75, tH = T * 0.35, gL = 1.0, gM = 0.75, gH = 0.32;
  for (let i = 0; i < len; i++) {
    const t = i / SR - pre; if (t < 0) continue;
    const b = 1 - Math.exp(-t / build);
    ir[i] = b * (gL * low[i] * Math.exp(-6.91 * t / tL) + gM * mid[i] * Math.exp(-6.91 * t / tM) + gH * high[i] * Math.exp(-6.91 * t / tH));
  }
  // early reflections: tree line / terrain, 25 ms .. 40 % of the tail, each a 4 ms burst, decaying
  const erMax = Math.min(0.32, Math.max(0.06, T * 0.4));
  for (let k = 0; k < cls.er; k++) {
    const at = 0.025 + rand() * (erMax - 0.025), g = 2.2 * Math.exp(-at / (T * 0.35)) * (0.6 + 0.4 * rand());
    const i0 = Math.round(at * SR), bl = Math.round(0.004 * SR);
    for (let j = 0; j < bl && i0 + j < len; j++) ir[i0 + j] += g * low[(i0 + j * 7) % len] * 2 * Math.sin(Math.PI * j / bl) + g * 0.6 * mid[(i0 + j * 13) % len] * Math.sin(Math.PI * j / bl);
  }
  let e = 0; for (let i = 0; i < len; i++) e += ir[i] * ir[i];
  const nrm = 1 / Math.sqrt(e); for (let i = 0; i < len; i++) ir[i] *= nrm;
  return ir;
}
/** Designed thump: a sine gliding from f0 to f1 plus low-passed noise, 3 ms after the crack front, 4 ms rise, exponential decay over len. */
function thump(cls, rand, n) {
  const [f0, f1, L] = cls.body, y = new Float64Array(n), tau = L / 2.6;
  const nz = new Float64Array(n); for (let i = 0; i < n; i++) nz[i] = rand() * 2 - 1;
  const nl = lp(nz, Math.max(120, f0 * 1.6), 4);
  let ph = rand() * 0.2;
  for (let i = 0; i < n; i++) {
    const t = i / SR - 0.005; if (t < 0) continue;   // starts 5 ms into the file (3 ms after the crack front), 4 ms rise: the thump does not stack on the crack peak
    const env = (1 - Math.exp(-t / 0.004)) * Math.exp(-t / tau);
    if (t > L * 2.2) break;
    const f = f1 + (f0 - f1) * Math.exp(-t / (L * 0.5)); ph += 2 * Math.PI * f / SR;
    y[i] = env * (0.8 * Math.sin(ph) + 0.9 * nl[i]);
  }
  return y;
}
/** The three layers of one file before mixing: crack (peak 1), body (peak 1) and tail (energy = the crack energy). */
function buildLayers(x, cls, name) {
  const rand = rng(hash(name));
  const pk = peakOf(x) || 1; const dry = x.map((v) => v / pk);
  // (c) crack: parallel compression (+ soft saturation) adds density to the first 20-100 ms without moving the crack
  const comp = compress(dry, -24, 5, 0.2, 45), cpk = peakOf(comp) || 1;
  const crack = new Float64Array(dry.length);
  const wet = cls.wet !== undefined ? cls.wet : cls.distant ? 0.3 : 0.45;
  for (let i = 0; i < dry.length; i++) crack[i] = dry[i] + wet * comp[i] / cpk;
  const crackS = softSat(crack.map((v) => v / (peakOf(crack) || 1)), cls.sat || 1.4);
  // (a) body: the master's own 60-250 Hz band, saturated and gated to the body length, plus the designed thump
  const L = cls.body[2], nB = Math.round((L * 2.4 + 0.02) * SR);
  let own = lp(hp(dry.slice(0, Math.min(dry.length, nB)), 60, 2), 250, 4);
  const opk = peakOf(own) || 1; own = softSat(own.map((v) => v / opk), 2.5);
  for (let i = 0; i < own.length; i++) { const t = i / SR; own[i] *= t < L ? 1 : Math.exp(-(t - L) / (L * 0.35)); }
  own = lp(own, 300, 2);
  const th = cls.body[0] > 0 ? thump(cls, rand, nB) : new Float64Array(nB);
  const body = new Float64Array(nB);
  for (let i = 0; i < nB; i++) body[i] = (i < own.length ? 0.55 * own[i] : 0) + 0.75 * th[i];
  const bpk = peakOf(body) || 1; for (let i = 0; i < nB; i++) body[i] /= bpk;
  // (b) tail: the crack (with its body) through the synthetic outdoor IR; no sub rumble under 70 Hz
  const ir = makeIR(cls, rand);
  const src = new Float64Array(crackS.length); for (let i = 0; i < src.length; i++) src[i] = crackS[i] + (i < nB ? 0.5 * cls.body[3] * body[i] : 0);
  let tail = hp(convolve(src, ir), 70, 2);
  // auto guns: keep the low tail shorter so a burst does not turn into a drone
  if (cls.auto) tail = hp(tail, 110, 2);
  // energy reference: the crack's energy (tail energy = tailG x crack energy at density 0)
  let eC = 0; for (const v of crackS) eC += v * v;
  let eT = 0; for (const v of tail) eT += v * v;
  const tailN = Math.sqrt(eC / Math.max(1e-12, eT));
  for (let i = 0; i < tail.length; i++) tail[i] *= tailN;
  return { crack: crackS, body, tail };
}
function mixLayers(ly, cls, densityDb) {
  const d = db2(densityDb), len = Math.max(ly.crack.length, ly.tail.length);
  const maxLen = Math.round((cls.tail * 1.05 + (cls.distant ? 1.2 : 0.35)) * SR);
  const n = Math.min(len, Math.max(ly.crack.length, maxLen));
  const y = new Float64Array(n), gb = cls.body[3] * d, gt = Math.sqrt(cls.tailG) * d;
  for (let i = 0; i < n; i++) y[i] = (i < ly.crack.length ? ly.crack[i] : 0) + (i < ly.body.length ? gb * ly.body[i] : 0) + (i < ly.tail.length ? gt * ly.tail[i] : 0);
  // end fade (last 25 % of the file, at most 0.5 s). No peak normalisation: the crack keeps its level (peak 1) whatever the
  // density, so the loudness rises monotonically with the density and the limiter alone handles the summed peaks.
  const nf = Math.min(Math.round(0.5 * SR), Math.round(n * 0.25));
  for (let i = 0; i < nf; i++) y[n - nf + i] *= 0.5 * (1 + Math.cos(Math.PI * i / nf));
  return y;
}
const finish = (mix, tp, drive, ceil) => limit(mix, tp, db2(drive), ceil);

/**
 * Finds the density for the target at the class drive (JS meter, bisection), raising the drive only when the density is at its
 * maximum; then verifies with ffmpeg on the encoded file and corrects the drive by the residual (and the ceiling if a peak overshoots).
 */
function design(name) {
  const cls = classOf(name), x = decode(path.join(ORIG, name + '.ogg')), ly = buildLayers(x, cls, name);
  const base = cls.drive !== undefined ? cls.drive : DRIVE, maxDrive = cls.maxDrive || MAX_DRIVE;
  const at = (density, drive) => { const mix = mixLayers(ly, cls, density), tp = truePeakAbs(mix); return { mix, tp, got: momentary(finish(mix, tp, drive, CEILING_DB)) }; };
  // The crack always goes into the limiter at the class drive and the DENSITY (body + tail level) is searched for the target.
  // Only when even the minimum density is too loud (a dense master with headroom) does the drive come down; only when the maximum
  // density is not loud enough does the drive go up (limits the crack harder).
  let density, drive = base, r;
  const driveFor = (rr, lo, hi) => { for (let it = 0; it < 12; it++) { const mid = (lo + hi) / 2; if (momentary(finish(rr.mix, rr.tp, mid, CEILING_DB)) < cls.target) lo = mid; else hi = mid; } return hi; };
  if ((r = at(MIN_DENSITY, base)).got >= cls.target) { density = MIN_DENSITY; drive = driveFor(r, -24, base); }
  else if ((r = at(MAX_DENSITY, base)).got < cls.target) { density = MAX_DENSITY; drive = driveFor(r, base, maxDrive); }
  else {
    let lo = MIN_DENSITY, hi = MAX_DENSITY;
    for (let it = 0; it < 12; it++) { const mid = (lo + hi) / 2; if (at(mid, base).got < cls.target) lo = mid; else hi = mid; }
    density = hi; r = at(density, base);
  }
  const out = path.join(OUT, name + '.ogg');
  let ceil = CEILING_DB, ff;
  for (let it = 0; it < 5; it++) {
    encode(finish(r.mix, r.tp, drive, ceil), out);
    ff = measureFF(out);
    const err = cls.target - ff.m;
    if (ff.tp > -1.0) { ceil -= ff.tp + 1.0 + 0.15; continue; }
    if (Math.abs(err) <= 0.25 || (err > 0 && drive >= maxDrive)) break;
    drive = Math.min(maxDrive, drive + err);
  }
  const lim = finish(r.mix, r.tp, drive, ceil);
  let gr = 0; for (let i = 0; i < lim.length; i++) { const want = Math.abs(r.mix[i]) * db2(drive); if (want > 1e-4) gr = Math.max(gr, -20 * Math.log10(Math.max(1e-9, Math.abs(lim[i])) / want)); }
  return { name, cls: cls.name, target: cls.target, density: +density.toFixed(2), drive: +drive.toFixed(2), ceil: +ceil.toFixed(2), gr: +gr.toFixed(1), est: momentary(lim), ...ff };
}

// ---------------------------------------------------------------- measure / check / sheets
function measureFile(file) {
  const ff = measureFF(file), x = decode(file);
  return { m: ff.m, s: shortTerm(x), tp: ff.tp, l100: loud100(x), tail: tailLen(x), dur: x.length / SR };
}
function table(md) {
  const rows = [];
  for (const name of sourceNames()) {
    const a = path.join(SND, 'weapon', name + '.ogg'), b = path.join(OUT, name + '.ogg');
    if (!fs.existsSync(a)) continue;
    rows.push({ name, cls: classOf(name), A: measureFile(a), B: fs.existsSync(b) ? measureFile(b) : null, sizeA: fs.statSync(a).size, sizeB: fs.existsSync(b) ? fs.statSync(b).size : 0 });
  }
  const f1 = (v) => (v === undefined || v === null || !isFinite(v) ? '-' : v.toFixed(1));
  if (md) {
    console.log('| File | Class | B target | M A -> B | S A -> B | 100 ms A -> B | TP A -> B | tail (-40 dB) A -> B | size A / B |');
    console.log('|---|---|---|---|---|---|---|---|---|');
    for (const r of rows) {
      const B = r.B || {};
      console.log(`| \`${r.name}\` | ${r.cls.name} | ${r.cls.target} | ${f1(r.A.m)} -> **${f1(B.m)}** | ${f1(r.A.s)} -> ${f1(B.s)} | ${f1(r.A.l100)} -> ${f1(B.l100)} | ${f1(r.A.tp)} -> ${f1(B.tp)} | ${r.A.tail.toFixed(2)} -> ${B.tail ? B.tail.toFixed(2) : '-'} s | ${(r.sizeA / 1024).toFixed(0)} / ${(r.sizeB / 1024).toFixed(0)} KB |`);
    }
  } else {
    console.log('file'.padEnd(22) + 'class'.padEnd(22) + 'tgt'.padStart(6) + '  M A->B'.padEnd(16) + 'S A->B'.padEnd(15) + '100ms A->B'.padEnd(15) + 'TP A->B'.padEnd(14) + 'tail A->B');
    for (const r of rows) {
      const B = r.B || {};
      console.log(r.name.padEnd(22) + r.cls.name.padEnd(22) + String(r.cls.target).padStart(6) + `  ${f1(r.A.m)} -> ${f1(B.m)}`.padEnd(16) + `${f1(r.A.s)} -> ${f1(B.s)}`.padEnd(15)
        + `${f1(r.A.l100)} -> ${f1(B.l100)}`.padEnd(15) + `${f1(r.A.tp)} -> ${f1(B.tp)}`.padEnd(14) + `${r.A.tail.toFixed(2)} -> ${B.tail ? B.tail.toFixed(2) : '-'}`);
    }
  }
  // class averages
  const avg = {};
  for (const r of rows) { const c = (avg[r.cls.name] = avg[r.cls.name] || { a: [], b: [], t: r.cls.target }); c.a.push(r.A.m); if (r.B) c.b.push(r.B.m); }
  const mean = (v) => v.reduce((p, q) => p + q, 0) / v.length;
  console.log(md ? '\n| Class | files | M A (avg) | M B (avg) | B target | gain |\n|---|---|---|---|---|---|' : '\nclass averages (max momentary LUFS):');
  for (const [k, c] of Object.entries(avg).sort((p, q) => mean(p[1].b.length ? p[1].b : p[1].a) - mean(q[1].b.length ? q[1].b : q[1].a))) {
    const ma = mean(c.a), mb = c.b.length ? mean(c.b) : NaN;
    console.log(md ? `| ${k} | ${c.a.length} | ${ma.toFixed(1)} | **${f1(mb)}** | ${c.t} | ${isFinite(mb) ? '+' + (mb - ma).toFixed(1) + ' LU' : '-'} |` : `  ${k.padEnd(22)} A ${ma.toFixed(1)}  B ${f1(mb)}  (target ${c.t})`);
  }
  const sa = rows.reduce((p, r) => p + r.sizeA, 0), sb = rows.reduce((p, r) => p + r.sizeB, 0);
  console.log(`\nsize: set A (these ${rows.length} files) ${(sa / 1024).toFixed(0)} KB, set B ${(sb / 1024).toFixed(0)} KB`);
  return rows;
}
function check() {
  const problems = [], byClass = {};
  for (const name of sourceNames()) {
    const cls = classOf(name), b = path.join(OUT, name + '.ogg');
    if (!fs.existsSync(path.join(SND, 'weapon', name + '.ogg'))) problems.push(`${name}: no set-A file`);
    if (!fs.existsSync(b)) { problems.push(`${name}: set-B file missing (run design-loud.js)`); continue; }
    const r = measureFF(b);
    if (Math.abs(r.m - cls.target) > 1) problems.push(`${name}: ${r.m.toFixed(1)} LUFS outside ${cls.target} +-1`);
    if (r.tp > -0.9) problems.push(`${name}: true peak ${r.tp} dBTP above -1`);
    (byClass[cls.name] = byClass[cls.name] || []).push(r.m);
  }
  if (!filter) {
    const avg = Object.fromEntries(Object.entries(byClass).map(([k, v]) => [k, v.reduce((p, q) => p + q, 0) / v.length]));
    for (const [a, b] of LADDER) if (avg[a] !== undefined && avg[b] !== undefined && !(avg[a] < avg[b])) problems.push(`ladder: ${a} (${avg[a].toFixed(1)}) is not quieter than ${b} (${avg[b].toFixed(1)})`);
    for (const [k, v] of Object.entries(avg)) if (k !== 'barrett .50' && !/distant/.test(k) && v > EXPLOSION_MIN + 0.5) problems.push(`ladder: ${k} (${v.toFixed(1)}) above the quietest vanilla explosion (${EXPLOSION_MIN})`);
    const supp = [['suppressed pistol', 'pistol'], ['suppressed rifle', 'intermediate rifle']];
    for (const [s, g] of supp) if (avg[s] !== undefined && avg[g] !== undefined && avg[g] - avg[s] < 10) problems.push(`ladder: ${s} is less than 10 LU under ${g}`);
    const louder = Object.entries(avg).filter(([k]) => !/distant|suppressed|rpg|launcher/.test(k)).sort((p, q) => q[1] - p[1]);
    if (louder.length && louder[0][0] !== 'barrett .50') problems.push('ladder: the Barrett is not the loudest gun');
    if (louder.length && louder[louder.length - 1][0] !== 'rimfire .22') problems.push('ladder: the .22 is not the quietest unsuppressed gun');
  }
  if (problems.length) { console.log('PROBLEMS:'); for (const p of problems) console.log('  ' + p); return 1; }
  console.log(`loud set check OK (${sourceNames().length} files)`);
  return 0;
}
function sheets(dir) {
  fs.mkdirSync(dir, { recursive: true });
  const pick = ['marlin39a-fire1', 'm1911-fire1', 'm4a1-fire1', 'm40a3-fire1', 'r870-fire1', 'barrett-fire1'];
  for (const name of pick) {
    const a = path.join(SND, 'weapon', name + '.ogg'), b = path.join(OUT, name + '.ogg'), out = path.join(dir, name + '.jpg');
    if (!fs.existsSync(b)) continue;
    // same time axis for both (padded to 2.6 s): waveform over spectrogram, A on top, B below
    const fc = '[0:a]apad=whole_dur=2.6,asplit[a1][a2];[1:a]apad=whole_dur=2.6,asplit[b1][b2];'
      + '[a1]showwavespic=s=720x90:colors=0xd0d0d0[aw];[a2]showspectrumpic=s=720x150:legend=0:scale=log:color=intensity:fscale=lin:stop=12000[as];'
      + '[b1]showwavespic=s=720x90:colors=0xffb040[bw];[b2]showspectrumpic=s=720x150:legend=0:scale=log:color=intensity:fscale=lin:stop=12000[bs];'
      + '[aw][as][bw][bs]vstack=inputs=4,drawbox=x=0:y=238:w=720:h=4:color=white@0.8:t=fill[v]';
    execFileSync(FF, ['-v', 'error', '-y', '-i', a, '-i', b, '-filter_complex', fc, '-map', '[v]', '-frames:v', '1', '-q:v', '6', out]);
    console.log('sheet', path.relative(ROOT, out).split(path.sep).join('/'), (fs.statSync(out).size / 1024).toFixed(0) + ' KB');
  }
}

// ---------------------------------------------------------------- main
function main() {
  if (!fs.existsSync(ORIG)) { console.error('missing ' + ORIG); return 2; }
  if (flag('--measure')) { table(flag('--md')); return 0; }
  if (flag('--check')) return check();
  if (flag('--sheets')) { sheets(path.resolve(opt('--sheets') || path.join(ROOT, 'docs', 'reports', 'img', 'v052-loudset'))); return 0; }
  console.log('ffmpeg: ' + FF);
  console.log('file'.padEnd(22) + 'class'.padEnd(22) + 'target'.padStart(7) + 'M'.padStart(7) + 'S'.padStart(7) + 'TP'.padStart(7) + 'dens'.padStart(7) + 'drive'.padStart(7) + 'GR'.padStart(6));
  for (const name of sourceNames()) {
    const r = design(name);
    console.log(name.padEnd(22) + r.cls.padEnd(22) + String(r.target).padStart(7) + r.m.toFixed(1).padStart(7) + '-'.padStart(7) + String(r.tp).padStart(7) + String(r.density).padStart(7) + String(r.drive).padStart(7) + String(r.gr).padStart(6) + (flag('--verbose') ? '  js ' + r.est.toFixed(2) + ' ceil ' + r.ceil : ''));
  }
  return 0;
}
let code = 0;
try { code = main(); } finally { fs.rmSync(TMP, { recursive: true, force: true }); }
process.exit(code);
