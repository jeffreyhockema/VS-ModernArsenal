// WARNING: all sounds except explosive/tinnitus are now SOURCED from real recordings by tools/soundsrc/process.js
// (see ModernArsenal/assets/modernarsenal/sounds/CREDITS.md). Running this generator would overwrite them with the
// old synthesized placeholders, so by default it only regenerates tinnitus. Pass --overwrite-sourced to force it.
// Modern Arsenal procedural sound synthesizer. Pure Node. Usage: node gen.js
// Renders 44.1kHz mono 16-bit WAV to a temp dir, converts to ogg via ffmpeg.
'use strict';
const fs = require('fs'), path = require('path'), os = require('os');
const { execFileSync } = require('child_process');
const SR = 44100;
const OUT = path.resolve(__dirname, '../../ModernArsenal/assets/modernarsenal/sounds');
const TMP = fs.mkdtempSync(path.join(os.tmpdir(), 'masnd-'));

// ---------- RNG (deterministic, seeded per file name) ----------
function hashStr(s) { let h = 2166136261; for (const c of s) { h ^= c.charCodeAt(0); h = Math.imul(h, 16777619); } return h >>> 0; }
function rngFor(name) {
  let a = hashStr(name) || 1;
  return () => { a |= 0; a = a + 0x6D2B79F5 | 0; let t = Math.imul(a ^ a >>> 15, 1 | a); t = t + Math.imul(t ^ t >>> 7, 61 | t) ^ t; return ((t ^ t >>> 14) >>> 0) / 4294967296; };
}
let R = Math.random;
const noiseBuf = n => { const b = new Float32Array(n); for (let i = 0; i < n; i++) b[i] = R() * 2 - 1; return b; };

// ---------- filters ----------
function biquad(x, type, f, q = 0.707) {
  const w = 2 * Math.PI * Math.min(f, SR * 0.45) / SR, c = Math.cos(w), al = Math.sin(w) / (2 * q);
  let b0, b1, b2; const a0 = 1 + al; let a1 = -2 * c, a2 = 1 - al;
  if (type === 'lp') { b0 = (1 - c) / 2; b1 = 1 - c; b2 = b0; }
  else if (type === 'hp') { b0 = (1 + c) / 2; b1 = -(1 + c); b2 = b0; }
  else { b0 = al; b1 = 0; b2 = -al; }
  b0 /= a0; b1 /= a0; b2 /= a0; a1 /= a0; a2 /= a0;
  const y = new Float32Array(x.length); let x1 = 0, x2 = 0, y1 = 0, y2 = 0;
  for (let i = 0; i < x.length; i++) { const v = b0 * x[i] + b1 * x1 + b2 * x2 - a1 * y1 - a2 * y2; x2 = x1; x1 = x[i]; y2 = y1; y1 = v; y[i] = v; }
  return y;
}
const lp = (x, f, q) => biquad(x, 'lp', f, q), hp = (x, f, q) => biquad(x, 'hp', f, q), bp = (x, f, q = 4) => biquad(x, 'bp', f, q);

// ---------- generators ----------
function env(x, attack, decay) { // linear attack, exponential decay to -40dB at `decay` seconds
  const a = Math.max(1, attack * SR);
  for (let i = 0; i < x.length; i++) x[i] *= Math.min(1, i / a) * Math.exp(-(i / SR) / decay * 4.6);
  return x;
}
const noiseBurst = (dur, decay, attack = 0.0005) => env(noiseBuf(Math.round(dur * SR)), attack, decay);
function thump(dur, f0, f1, decay, k = 25) { // pitch-dropping sine
  const n = Math.round(dur * SR), y = new Float32Array(n); let ph = 0;
  for (let i = 0; i < n; i++) { const t = i / SR, f = f1 + (f0 - f1) * Math.exp(-t * k); ph += 2 * Math.PI * f / SR; y[i] = Math.sin(ph) * Math.exp(-t / decay * 4.6) * Math.min(1, i / (0.001 * SR)); }
  return y;
}
function modes(dur, freqs, decay) { // metallic ping from detuned decaying sines; entries are f or [f, amp, decay]
  const n = Math.round(dur * SR), y = new Float32Array(n);
  for (const [f0, a, d] of freqs.map(f => Array.isArray(f) ? f : [f, 1, decay])) {
    const f = f0 * (1 + (R() - 0.5) * 0.02), ph = R() * 6.28;
    for (let i = 0; i < n; i++) { const t = i / SR; y[i] += Math.sin(2 * Math.PI * f * t + ph) * a * Math.exp(-t / d * 4.6); }
  }
  for (let i = 0; i < Math.min(n, 30); i++) y[i] *= i / 30;
  return y;
}
function mix(len, layers) { // layers: [offsetSec, buf, gain]
  const y = new Float32Array(Math.round(len * SR));
  for (const [off, b, g = 1] of layers) { const o = Math.round(off * SR); for (let i = 0; i < b.length && o + i < y.length; i++) y[o + i] += b[i] * g; }
  return y;
}
const scale = (x, g) => { for (let i = 0; i < x.length; i++) x[i] *= g; return x; };
function resample(x, ratio) {
  const n = Math.floor(x.length / ratio), y = new Float32Array(n);
  for (let i = 0; i < n; i++) { const p = i * ratio, k = Math.floor(p), f = p - k; y[i] = (x[k] || 0) * (1 - f) + (x[k + 1] || 0) * f; }
  return y;
}
function softclip(x, drive = 1.5) { const n = Math.tanh(drive); for (let i = 0; i < x.length; i++) x[i] = Math.tanh(x[i] * drive) / n; return x; }

// Freeverb-style reverb (8 combs + 4 allpass)
function reverb(x, room = 0.84, damp = 0.3, wet = 0.4, extra = 1.0) {
  const combT = [1116, 1188, 1277, 1356, 1422, 1491, 1557, 1617].map(v => Math.round(v * extra)), apT = [556, 441, 341, 225];
  const out = new Float32Array(x.length);
  for (const d of combT) {
    const b = new Float32Array(d); let idx = 0, st = 0;
    for (let i = 0; i < x.length; i++) { const o = b[idx]; st = o * (1 - damp) + st * damp; b[idx] = x[i] * 0.015 + st * room; if (++idx >= d) idx = 0; out[i] += o; }
  }
  let y = out;
  for (const d of apT) {
    const b = new Float32Array(d); let idx = 0; const z = new Float32Array(y.length);
    for (let i = 0; i < y.length; i++) { const o = b[idx]; z[i] = -y[i] + o; b[idx] = y[i] + o * 0.5; if (++idx >= d) idx = 0; }
    y = z;
  }
  const r = new Float32Array(x.length); for (let i = 0; i < x.length; i++) r[i] = x[i] * (1 - wet * 0.5) + y[i] * wet * 6;
  return r;
}

// ---------- finishing ----------
function finish(x, { fadeIn = 0.002, fadeOut = 0.03, peak = 0.891, trim = true } = {}) {
  let n = x.length;
  if (trim) { let m = 0; for (const v of x) m = Math.max(m, Math.abs(v)); const th = m * 0.003; while (n > 1 && Math.abs(x[n - 1]) < th) n--; n = Math.min(x.length, n + Math.round(0.01 * SR)); }
  let y = x.slice(0, n);
  if (trim) y = hp(y, 20, 0.707); // DC removal
  const fi = Math.round(fadeIn * SR), fo = Math.min(n, Math.round(fadeOut * SR));
  for (let i = 0; i < fi && i < n; i++) y[i] *= i / fi;
  for (let i = 0; i < fo; i++) y[n - 1 - i] *= i / fo;
  let m = 0; for (const v of y) m = Math.max(m, Math.abs(v));
  if (m > 0) scale(y, peak / m);
  return y;
}
function wav(x) {
  const n = x.length, b = Buffer.alloc(44 + n * 2);
  b.write('RIFF', 0); b.writeUInt32LE(36 + n * 2, 4); b.write('WAVEfmt ', 8); b.writeUInt32LE(16, 16); b.writeUInt16LE(1, 20); b.writeUInt16LE(1, 22);
  b.writeUInt32LE(SR, 24); b.writeUInt32LE(SR * 2, 28); b.writeUInt16LE(2, 32); b.writeUInt16LE(16, 34); b.write('data', 36); b.writeUInt32LE(n * 2, 40);
  for (let i = 0; i < n; i++) b.writeInt16LE(Math.round(Math.max(-1, Math.min(1, x[i])) * 32767), 44 + i * 2);
  return b;
}

// ---------- gunshot ----------
function gunshot(p) {
  const len = p.tail + 0.15, pitch = p.pitch || 1;
  const crack = hp(noiseBurst(0.02, p.crackDecay || 0.006, 0.0002), p.crackHp || 2500);
  const crack2 = bp(noiseBurst(0.03, 0.01, 0.0003), p.crackBp || 4000, 1.2);
  const boomN = lp(noiseBurst(p.boomDur, p.boomDecay, 0.0008), p.boomLp);
  const th = thump(p.boomDur + 0.1, p.f0 * pitch, p.f1 * pitch, p.thumpDecay, p.k || 28);
  const sub = p.sub ? thump(0.6, p.sub[0], p.sub[1], 0.35, 12) : new Float32Array(1);
  const click = modes(0.12, [[3100 * pitch, 1, 0.03], [4700 * pitch, 0.6, 0.02], [1900 * pitch, 0.5, 0.04]], 0.03);
  const dry = mix(len, [[0, crack, p.crack * 1.5], [0.0005, crack2, p.crack * 0.7], [0, boomN, p.boom * 2], [0, th, p.thump], [0, sub, p.sub ? p.sub[2] : 0], [0.004, click, p.click]]);
  softclip(dry, p.drive || 1.6);
  const tn = lp(noiseBurst(p.tail, p.tail * 0.28, 0.004), p.tailLp);
  const tailBuf = mix(len, [[0.01, tn, p.tailGain * 4]]);
  const rev = reverb(dry, 0.80 + Math.min(0.1, p.tail * 0.04), 0.35, p.wet, 1 + p.tail * 0.3);
  const out = mix(len, [[0, rev, 1], [0, tailBuf, 1], [0, dry, 0.5]]);
  return finish(softclip(out, 1.15), { fadeOut: 0.08 });
}
const G = o => Object.assign({ crack: 1, boom: 0.8, thump: 0.9, click: 0.15, f0: 130, f1: 45, boomLp: 600, boomDur: 0.25, boomDecay: 0.07, thumpDecay: 0.12, tailLp: 1800, tailGain: 0.05, wet: 0.35, tail: 0.6, drive: 1.6 }, o);
const GUNS = {
  m1911: G({ tail: 0.6, crackHp: 2800, boom: 0.6, thump: 0.8, f0: 150, f1: 55, boomLp: 900, boomDur: 0.15, click: 0.25 }),
  m9: G({ tail: 0.5, crackHp: 3400, crack: 1.1, boom: 0.5, thump: 0.6, f0: 170, f1: 70, boomLp: 1100, boomDur: 0.12, click: 0.25, pitch: 1.1 }),
  deagle: G({ tail: 0.9, crackHp: 2200, boom: 1, thump: 1.1, f0: 110, f1: 40, boomLp: 700, boomDur: 0.3, boomDecay: 0.1, thumpDecay: 0.16, click: 0.2, wet: 0.45 }),
  mp5: G({ tail: 0.35, crackHp: 3200, boom: 0.45, thump: 0.5, f0: 190, f1: 80, boomLp: 1200, boomDur: 0.1, boomDecay: 0.04, thumpDecay: 0.06, click: 0.3, wet: 0.25, pitch: 1.1 }),
  ump45: G({ tail: 0.4, crackHp: 2600, boom: 0.55, thump: 0.65, f0: 150, f1: 60, boomLp: 1000, boomDur: 0.12, boomDecay: 0.05, thumpDecay: 0.08, click: 0.25, wet: 0.25 }),
  m4a1: G({ tail: 0.9, crackHp: 3000, crack: 1.2, boom: 0.75, thump: 0.8, f0: 140, f1: 55, boomLp: 800, boomDur: 0.18, boomDecay: 0.06, click: 0.15, tailGain: 0.06, wet: 0.4 }),
  ak47: G({ tail: 1.0, crackHp: 2000, crack: 1.1, boom: 1, thump: 1.0, f0: 105, f1: 42, boomLp: 600, boomDur: 0.25, boomDecay: 0.09, thumpDecay: 0.14, click: 0.12, tailLp: 1500, wet: 0.45 }),
  scarh: G({ tail: 1.1, crackHp: 2400, crack: 1.2, boom: 0.95, thump: 1.1, f0: 100, f1: 40, boomLp: 650, boomDur: 0.25, boomDecay: 0.08, thumpDecay: 0.15, click: 0.12, wet: 0.45, drive: 1.9 }),
  r870: G({ tail: 1.3, crackHp: 1500, crack: 0.8, boom: 1.3, thump: 1.3, f0: 85, f1: 32, boomLp: 450, boomDur: 0.4, boomDecay: 0.14, thumpDecay: 0.22, click: 0.1, tailLp: 1100, wet: 0.5, drive: 2.0 }),
  spas12: G({ tail: 1.2, crackHp: 1700, crack: 0.9, boom: 1.25, thump: 1.25, f0: 90, f1: 34, boomLp: 500, boomDur: 0.35, boomDecay: 0.12, thumpDecay: 0.2, click: 0.12, tailLp: 1200, wet: 0.5, drive: 2.0 }),
  m40a3: G({ tail: 1.8, crackHp: 2000, crack: 1.3, boom: 1.1, thump: 1.2, f0: 95, f1: 36, boomLp: 600, boomDur: 0.35, boomDecay: 0.12, thumpDecay: 0.2, click: 0.08, tailLp: 1400, tailGain: 0.08, wet: 0.6, drive: 2.0 }),
  barrett: G({ tail: 2.2, crackHp: 1500, crack: 1.3, boom: 1.4, thump: 1.4, f0: 80, f1: 28, boomLp: 500, boomDur: 0.5, boomDecay: 0.18, thumpDecay: 0.3, sub: [48, 20, 1.2], click: 0.06, tailLp: 1200, tailGain: 0.1, wet: 0.65, drive: 2.4 }),
  m249: G({ tail: 0.9, crackHp: 2800, crack: 1.2, boom: 0.8, thump: 0.85, f0: 130, f1: 52, boomLp: 750, boomDur: 0.18, boomDecay: 0.06, click: 0.2, wet: 0.4, pitch: 0.97 }),
};
function suppressed(kind) {
  const big = kind === 'rifle';
  const th = thump(0.25, big ? 95 : 120, big ? 50 : 65, 0.07, 30);
  const puff = lp(noiseBurst(0.2, 0.05, 0.002), big ? 1400 : 1800);
  const mech = modes(0.08, [[2200, 1, 0.012], [3300, 0.5, 0.01]], 0.012);
  const hiss = bp(noiseBurst(0.3, 0.1, 0.003), 3000, 0.8);
  const crack = hp(noiseBurst(0.01, 0.003, 0.0003), 4000);
  const dry = softclip(mix(0.5, [[0, th, 0.9], [0, puff, 1.2], [0.004, mech, 0.2], [0, hiss, 0.2], [0, crack, 0.15]]), 1.3);
  const r = reverb(dry, 0.75, 0.5, 0.25, 0.8);
  return finish(mix(0.5, [[0, r, 0.8], [0, dry, 0.6]]), { fadeOut: 0.06 });
}
function rpgFire() {
  const n = Math.round(1.8 * SR), w = new Float32Array(n), nz = noiseBuf(n);
  let z1 = 0, z2 = 0;
  for (let i = 0; i < n; i++) { // state-variable bandpass sweeping up then down
    const t = i / SR, f = 400 + 2600 * Math.sin(Math.PI * Math.min(1, t / 1.4)) ** 2;
    const wc = 2 * Math.sin(Math.PI * f / SR), q = 0.35;
    z2 += wc * z1; const hpv = nz[i] - z2 - q * z1; z1 += wc * hpv;
    w[i] = z1 * Math.min(1, t / 0.06) * Math.exp(-Math.max(0, t - 0.3) * 1.8);
  }
  let m = 0; for (const v of w) m = Math.max(m, Math.abs(v)); scale(w, 1 / (m || 1));
  const th = thump(0.5, 90, 35, 0.15, 18), boom = lp(noiseBurst(0.4, 0.1, 0.001), 500);
  const pop = hp(noiseBurst(0.03, 0.008, 0.0003), 1500);
  const d = softclip(mix(2, [[0, w, 0.5], [0, th, 1.1], [0, boom, 1.8], [0, pop, 0.7]]), 1.8);
  return finish(mix(2, [[0, reverb(d, 0.82, 0.4, 0.3), 0.9], [0, d, 0.6]]), { fadeOut: 0.15 });
}

// ---------- mechanical ----------
const click = (f = 2500, dec = 0.01, g = 1, q = 3) => scale(bp(noiseBurst(0.06, dec, 0.0002), f, q), g * 4);
const clack = (f = 1500, g = 1, ring = [1800, 2700]) => mix(0.2, [[0, click(f, 0.006, g, 1.5), 1], [0, modes(0.2, ring.map((r, i) => [r, 0.5 / (i + 1), 0.04])), 0.4]]);
const slide = (dur, f = 1500, g = 0.4) => { const b = bp(noiseBuf(Math.round(dur * SR)), f, 1.2); for (let i = 0; i < b.length; i++) b[i] *= g * 4 * Math.sin(Math.PI * i / b.length) ** 0.7; return b; };
const thud = (f = 150, g = 1, d = 0.05) => scale(thump(0.2, f * 1.5, f, d, 40), g);
const metalSq = () => modes(0.25, [[2700, 1, 0.06], [3900, 0.6, 0.05], [5200, 0.3, 0.04], [1700, 0.4, 0.08]]);
const seq = mix;
const ticks = () => [1.15, 1.2, 1.28, 1.35, 1.45, 1.52, 1.6, 1.7, 1.8].map((t, i) => [t, click(2600 + (i * 370) % 1100, 0.004, 0.9, 5), 1]);
function casing(n) {
  const pitch = [1, 1.18, 0.88][n - 1], items = []; let t = 0, g = 1, gap = 0.12;
  for (let i = 0; i < 5; i++) { const f = pitch * (1 + (R() - 0.5) * 0.15); items.push([t, scale(modes(0.4, [[4200 * f, 1, 0.09], [6300 * f, 0.5, 0.07], [2900 * f, 0.4, 0.12], [8100 * f, 0.2, 0.04]]), g), 1]); t += gap; gap *= 0.62; g *= 0.55; }
  return mix(1, items);
}
function impact(v) {
  const th = thump(0.25, 140 + v * 20, 55, 0.08, 30), wet = lp(noiseBurst(0.12, 0.03, 0.001), 1200 + v * 300), sq = bp(noiseBurst(0.1, 0.03, 0.002), 700, 2);
  return mix(0.3, [[0, th, 1], [0, wet, 1.6], [0.02, sq, 0.8]]);
}
const MECH = {
  dryfire: () => seq(0.2, [[0, click(2200, 0.006, 1, 2), 1], [0.002, modes(0.1, [[1400, 1, 0.015], [2600, .5, .01]], 0.015), 0.3]]),
  firemode: () => seq(0.25, [[0, click(3000, 0.005, 1, 3), 1], [0.06, click(2000, 0.008, 0.8, 2), 1], [0.06, modes(0.1, [[2300, 0.5, 0.02]], .02), 0.3]]),
  'reload-pistol': () => seq(1.4, [[0, click(3500, 0.006, 0.8), 1], [0.04, slide(0.18, 1800), 1], [0.35, slide(0.1, 1200, .3), 1], [0.55, clack(1600, 1, [2100, 3100]), 1.1], [0.62, thud(180, 0.3), 1], [0.95, slide(0.12, 2000), 0.9], [1.05, click(2400, 0.007, 1.1, 2), 1], [1.1, metalSq(), 0.15]]),
  'reload-smg': () => seq(1.8, [[0, click(3000, 0.006), 1], [0.05, slide(0.25, 1700), 1], [0.45, thud(160, 0.4), 1], [0.7, slide(0.12, 1400, 0.3), 1], [0.9, clack(1500, 1, [1900, 2900]), 1.2], [1.0, thud(170, 0.4), 1], [1.4, slide(0.1, 1000), 1], [1.5, click(2200, 0.008, 1.2, 2), 1], [1.55, click(1600, 0.012, 1, 1.5), 1]]),
  'reload-rifle': () => seq(2.2, [[0, click(2800, 0.006), 1.1], [0.05, slide(0.3, 1600), 1], [0.5, thud(150, 0.5), 1], [0.9, slide(0.15, 1300, 0.3), 1], [1.1, clack(1400, 1.2, [1700, 2500]), 1.3], [1.2, thud(130, 0.5), 1], [1.55, slide(0.18, 900, 0.8), 1], [1.75, click(2000, 0.01, 1.3, 2), 1.1], [1.78, metalSq(), 0.2], [1.95, slide(0.08, 1100), 1], [2.0, clack(1200, 1.2, [1500, 2300]), 1.2], [2.0, thud(110, 0.6), 1]]),
  'reload-lmg': () => seq(3.6, [[0, click(2000, 0.01, 1.2, 2), 1], [0.04, thud(100, 0.8, 0.1), 1], [0.06, metalSq(), 0.3], [0.5, slide(0.3, 1000), 1], [0.9, thud(90, 0.6), 1], [1.0, modes(0.5, [[3200, 1, 0.1], [4100, .6, .08], [2400, .5, .12]]), 0.4], ...ticks(), [2.0, slide(0.12, 1200), 1], [2.2, click(2500, 0.006, 1, 3), 1], [2.35, click(2900, 0.006, 1, 3), 1], [2.5, thud(80, 1.3, 0.1), 1], [2.5, clack(1000, 1.2, [1300, 2000]), 1.3], [2.55, metalSq(), 0.3], [2.95, slide(0.2, 900, .9), 1], [3.2, click(1800, 0.01, 1.3, 2), 1], [3.25, clack(1200, 1, [1600, 2400]), 1.1], [3.25, thud(100, 0.5), 1]]),
  'reload-sniper': () => seq(3.0, [[0, click(2500, 0.006), 1], [0.05, slide(0.2, 1500), 1], [0.5, thud(150, 0.4), 1], [0.8, click(2000, 0.008, 1, 2), 1], [1.0, clack(1400, 1.2, [1800, 2600]), 1.2], [1.05, thud(130, 0.5), 1], [1.6, slide(0.12, 1200), 1], [1.7, click(2400, 0.01, 1.2, 2), 1.1], [1.75, metalSq(), 0.15], [2.1, slide(0.15, 1000, 0.8), 1], [2.3, clack(1100, 1.3, [1500, 2200]), 1.3], [2.3, thud(100, 0.6), 1]]),
  'reload-rpg': () => seq(2.8, [[0, click(1800, 0.01, 1, 2), 1], [0.05, slide(0.4, 700, 0.5), 1], [0.6, thud(120, 0.8, 0.08), 1], [0.8, slide(0.5, 900, 0.5), 1], [1.4, clack(900, 1.2, [1200, 1900]), 1.3], [1.45, thud(90, 0.9, 0.1), 1], [1.5, modes(0.5, [[1100, 1, 0.12], [2300, .5, .1]]), 0.3], [2.1, click(1500, 0.01, 1.2, 2), 1.1], [2.2, click(2200, 0.01, 1, 2), 1], [2.3, metalSq(), 0.2]]),
  'shell-insert1': () => seq(0.3, [[0, click(1800, 0.01, 1, 2), 1], [0.01, thud(220, 0.4, 0.03), 1], [0.05, click(3200, 0.006, 0.8, 4), 1], [0.06, modes(0.15, [[3000, 1, 0.03], [4500, .4, .02]], 0.03), 0.2]]),
  'shell-insert2': () => seq(0.3, [[0, click(1500, 0.012, 1.1, 2), 1], [0.01, thud(200, 0.45, 0.03), 1], [0.055, click(2800, 0.006, 0.9, 4), 1], [0.06, modes(0.15, [[2800, 1, 0.03], [4200, .4, .02]], 0.03), 0.2]]),
  pump: () => seq(0.7, [[0, click(1800, 0.01, 1.1, 2), 1], [0.01, slide(0.18, 1200, .6), 1], [0.17, clack(1000, 1.3, [1500, 2200]), 1.3], [0.17, thud(130, 0.6), 1], [0.32, slide(0.1, 1400, 0.5), 1], [0.4, clack(1500, 1.3, [1900, 2800]), 1.3], [0.4, thud(150, 0.5), 1], [0.42, metalSq(), 0.15]]),
  'bolt-cycle': () => seq(1.1, [[0, click(2000, 0.008, 1, 2), 1], [0.02, modes(0.15, [[1800, 1, .02], [2700, .5, .02]], .02), 0.3], [0.05, slide(0.25, 1800, 0.5), 1], [0.3, clack(1200, 1.2, [1700, 2500]), 1.2], [0.3, thud(120, 0.5), 1], [0.55, slide(0.2, 1500, 0.5), 1], [0.78, clack(1400, 1.3, [2000, 3000]), 1.3], [0.78, thud(140, 0.6), 1], [0.82, click(2800, 0.006, 1, 3), 1], [0.85, metalSq(), 0.2]]),
  jam: () => seq(0.6, [[0, click(2400, 0.008, 1, 2), 1], [0.02, slide(0.08, 1500, .5), 1], [0.12, clack(1800, 1.4, [2400, 3600]), 1.2], [0.13, thud(180, 0.6), 1], [0.15, click(1200, 0.02, 1.2, 1.5), 1], [0.3, click(1300, 0.015, 0.7, 1.5), 1]]),
  unjam: () => seq(0.9, [[0, click(2000, 0.008, 1, 2), 1], [0.04, slide(0.2, 1500, .6), 1], [0.3, clack(1300, 1.2, [1800, 2700]), 1.2], [0.31, thud(130, .5), 1], [0.5, modes(0.2, [[4200, 1, 0.05], [6000, .4, .04]]), 0.2], [0.55, slide(0.12, 1800, .5), 1], [0.7, clack(1500, 1.3, [2000, 3000]), 1.2], [0.7, thud(150, .5), 1]]),
  pin: () => seq(0.5, [[0, click(3000, 0.004, 1, 4), 1], [0.01, modes(0.3, [[3800, 1, 0.12], [5100, .5, .1], [2600, .4, .14]]), 0.5], [0.12, click(2500, 0.004, 0.5, 4), 1]]),
  bounce1: () => seq(0.6, [[0, thud(240, 1.1, 0.04), 1], [0, modes(0.25, [[1400, 1, .05], [2300, .5, .04]]), 0.5], [0.14, thud(260, 0.5, 0.03), 1], [0.14, modes(0.2, [[1500, .8, .04]]), 0.25], [0.25, thud(280, 0.25, 0.02), 1]]),
  bounce2: () => seq(0.6, [[0, thud(200, 1.1, 0.05), 1], [0, modes(0.25, [[1200, 1, .05], [2000, .5, .04]]), 0.5], [0.16, thud(220, 0.5, 0.03), 1], [0.16, modes(0.2, [[1300, .8, .04]]), 0.25], [0.28, thud(240, 0.25, 0.02), 1]]),
  'grenade-throw': () => seq(0.5, [[0, slide(0.3, 800, 0.9), 1], [0.02, slide(0.25, 2200, 0.4), 1], [0.25, thud(150, 0.2, 0.04), 1]]),
  'bench-attach': () => seq(0.5, [[0, thud(160, 0.8, 0.05), 1], [0, clack(1200, 1, [1600, 2400]), 1], [0.1, click(2500, 0.006, 1, 3), 1], [0.12, metalSq(), 0.2], [0.22, click(3000, 0.005, 1, 4), 1]]),
  'bench-repair': () => seq(1.0, [[0, click(1500, 0.015, 1, 2), 1], [0.08, click(1700, 0.015, .9, 2), 1], [0.16, click(1600, 0.015, 1, 2), 1], [0.3, slide(0.2, 2500, .6), 1], [0.5, clack(1200, 1.2, [1800, 2600]), 1.1], [0.5, thud(130, .6), 1], [0.65, click(3000, 0.005, 1, 4), 1], [0.68, metalSq(), 0.25], [0.8, click(2400, 0.006, 1, 3), 1]]),
  hitmarker: () => mix(0.08, [[0, click(3500, 0.004, 1, 2), 1], [0, modes(0.06, [[2400, 1, 0.012]]), 0.3]]),
  'impact-flesh1': () => impact(1),
  'impact-flesh2': () => impact(2),
};

// ---------- explosives ----------
function explosion(v) {
  const len = 3.4 + v * 0.1, pitch = [1, 0.9, 1.1][v - 1];
  const th = thump(1.2, 70 * pitch, 24, 0.7, 7), th2 = thump(0.5, 130 * pitch, 40, 0.25, 15);
  const boom = lp(noiseBurst(1.2, 0.35, 0.002), 700 * pitch);
  const crackle = hp(noiseBurst(0.6, 0.15, 0.0005), 3000);
  const sp = new Float32Array(Math.round(len * SR));
  for (let i = 0; i < 80; i++) { const t = 0.05 + Math.pow(R(), 1.6) * 1.6, b = scale(hp(noiseBurst(0.01 + R() * 0.02, 0.006, 0.0002), 2000 + R() * 3000), (0.5 + R()) * (1 - t / 2) * 0.6); const o = Math.round(t * SR); for (let j = 0; j < b.length && o + j < sp.length; j++) sp[o + j] += b[j]; }
  const rumbleN = lp(noiseBurst(len, len * 0.3, 0.05), 300 * pitch);
  const rumble = new Float32Array(rumbleN.length); for (let i = 0; i < rumble.length; i++) rumble[i] = rumbleN[i] * (1 + 0.5 * Math.sin(i / SR * 2 * Math.PI * (9 + v * 2)));
  const dry = softclip(mix(len, [[0, th, 1.2], [0, th2, 0.9], [0, boom, 2.0], [0, crackle, 0.5], [0, sp, 0.6], [0.05, scale(rumble, 8), 1]]), 2.0);
  const r = reverb(dry, 0.9, 0.5, 0.5, 1.6);
  return finish(mix(len, [[0, r, 0.9], [0, dry, 0.6]]), { fadeOut: 0.3 });
}
function flashbang() {
  const len = 1.0;
  const c = hp(noiseBurst(0.3, 0.06, 0.0002), 1500), c2 = bp(noiseBurst(0.3, 0.12, 0.0003), 6000, 0.7);
  const th = thump(0.3, 150, 60, 0.08, 30), ring = modes(0.8, [[5200, 1, 0.5], [7300, 0.4, 0.3]]);
  const d = softclip(mix(len, [[0, c, 1.4], [0, c2, 1.4], [0, th, 0.6], [0, ring, 0.15]]), 3);
  return finish(mix(len, [[0, reverb(d, 0.78, 0.2, 0.3, 0.8), 0.8], [0, d, 0.7]]), { fadeOut: 0.15 });
}
function tinnitus() {
  const n = Math.round(3.2 * SR), y = new Float32Array(n);
  for (let i = 0; i < n; i++) { const t = i / SR, e = Math.sin(Math.PI * Math.min(1, t / 3.2)) ** 1.5; y[i] = (Math.sin(2 * Math.PI * 5200 * t) + 0.15 * Math.sin(2 * Math.PI * 4100 * t + 1)) * e; }
  return finish(y, { peak: 0.25, fadeIn: 0.01, fadeOut: 0.1, trim: false });
}
function rocketLoop() {
  const L = 2.0, X = 0.25, n = Math.round((L + X) * SR);
  const x = lp(noiseBuf(n), 2500), lo = lp(noiseBuf(n), 250), hi = hp(noiseBuf(n), 3500);
  for (let i = 0; i < n; i++) x[i] = x[i] * 0.5 + lo[i] * 1.2 + hi[i] * 0.25;
  const out = new Float32Array(Math.round(L * SR)), xs = Math.round(X * SR);
  for (let i = 0; i < out.length; i++) out[i] = x[i];
  for (let i = 0; i < xs; i++) { const a = i / xs; out[i] = x[i] * Math.sin(a * Math.PI / 2) + x[out.length + i] * Math.cos(a * Math.PI / 2); }
  return finish(out, { trim: false, fadeIn: 0, fadeOut: 0, peak: 0.7 });
}

// ---------- build list ----------
const jobs = [];
const add = (sub, name, fn) => jobs.push([sub, name, fn]);
for (const [id, p] of Object.entries(GUNS)) for (let v = 1; v <= 3; v++) add('weapon', `${id}-fire${v}`, () => {
  const q = Object.assign({}, p); q.pitch = (p.pitch || 1) * (1 + (R() - 0.5) * 0.08); q.tail = p.tail * (1 + (R() - 0.5) * 0.16); q.crackHp = p.crackHp * (1 + (R() - 0.5) * 0.1); return gunshot(q);
});
for (let v = 1; v <= 3; v++) add('weapon', `rpg7-fire${v}`, () => { const w = rpgFire(); return v === 1 ? w : finish(resample(w, v === 2 ? 1.04 : 0.96), { fadeOut: 0.15 }); });
for (let v = 1; v <= 2; v++) { add('weapon', `suppressed-pistol${v}`, () => suppressed('pistol')); add('weapon', `suppressed-rifle${v}`, () => suppressed('rifle')); }
for (const k of ['dryfire', 'reload-pistol', 'reload-smg', 'reload-rifle', 'reload-lmg', 'reload-sniper', 'reload-rpg', 'shell-insert1', 'shell-insert2', 'pump', 'bolt-cycle', 'firemode', 'jam', 'unjam', 'hitmarker', 'impact-flesh1', 'impact-flesh2']) add('weapon', k, MECH[k]);
for (let v = 1; v <= 3; v++) add('weapon', `casing${v}`, () => casing(v));
for (let v = 1; v <= 3; v++) add('explosive', `explosion${v}`, () => explosion(v));
add('explosive', 'flashbang', flashbang); add('explosive', 'tinnitus', tinnitus); add('explosive', 'rocket-loop', rocketLoop);
for (const k of ['pin', 'bounce1', 'bounce2', 'grenade-throw']) add('explosive', k, MECH[k]);
add('block', 'bench-attach', MECH['bench-attach']); add('block', 'bench-repair', MECH['bench-repair']);

const already = /-fire\d$|^suppressed|^explosion|^flashbang|^tinnitus|^rocket-loop/;
const manifest = [];
const OVERWRITE = process.argv.includes('--overwrite-sourced');
for (const [sub, name, fn] of jobs) {
  if (!OVERWRITE && name !== 'tinnitus') continue; // sourced files are protected
  R = rngFor(sub + '/' + name);
  let x = fn();
  if (!already.test(name)) x = finish(x, { fadeOut: 0.02, peak: name === 'hitmarker' ? 0.4 : 0.891 });
  const dir = path.join(OUT, sub); fs.mkdirSync(dir, { recursive: true });
  const wp = path.join(TMP, `${sub}-${name}.wav`), op = path.join(dir, name + '.ogg');
  fs.writeFileSync(wp, wav(x));
  execFileSync('ffmpeg', ['-y', '-loglevel', 'error', '-i', wp, '-ac', '1', '-c:a', 'libvorbis', '-q:a', '5', op]);
  let pk = 0, ss = 0; for (const v of x) { pk = Math.max(pk, Math.abs(v)); ss += v * v; }
  manifest.push({ sub, name, dur: +(x.length / SR).toFixed(2), peakDb: +(20 * Math.log10(pk)).toFixed(1), rmsDb: +(10 * Math.log10(ss / x.length + 1e-12)).toFixed(1) });
  console.log(`${sub}/${name}.ogg  ${(x.length / SR).toFixed(2)}s  peak ${(20 * Math.log10(pk)).toFixed(1)} dB`);
}
if (OVERWRITE) fs.writeFileSync(path.join(__dirname, 'manifest.json'), JSON.stringify(manifest, null, 1));
fs.rmSync(TMP, { recursive: true, force: true });
console.log(`done: ${manifest.length} files`);
