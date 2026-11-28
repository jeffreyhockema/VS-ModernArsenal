#!/usr/bin/env node
// Synthesizes the gore sounds (no third-party material): ModernArsenal/assets/modernarsenal/sounds/gore/*.ogg
// Pure Node + ffmpeg (libvorbis). Deterministic. Usage: node tools/gore/gen-sounds.js [name-filter]
// Variants are numbered (flesh-hit1..4) so SoundUtil resolves "sounds/gore/flesh-hit" to the wildcard.
'use strict';
const fs = require('fs'), path = require('path'), os = require('os');
const { execFileSync } = require('child_process');
const { ASSETS, rng } = require('./lib.js');
const SR = 44100, OUT = path.join(ASSETS, 'sounds', 'gore');
const ORIG = path.resolve(__dirname, '../soundsrc/loudness-orig/gore');   // loudness.js keeps the pre-loudness masters here

// ---------------------------------------------------------------- DSP
const buf = s => new Float32Array(Math.round(s * SR));
function noise(len, R) { const y = buf(len); for (let i = 0; i < y.length; i++) y[i] = R() * 2 - 1; return y; }
function biquad(x, type, f, q = 0.707) {
  const w = 2 * Math.PI * f / SR, c = Math.cos(w), a = Math.sin(w) / (2 * q); let b0, b1, b2;
  if (type === 'lp') { b0 = (1 - c) / 2; b1 = 1 - c; b2 = b0; } else if (type === 'hp') { b0 = (1 + c) / 2; b1 = -(1 + c); b2 = b0; } else { b0 = a; b1 = 0; b2 = -a; }
  const a0 = 1 + a, a1 = -2 * c, a2 = 1 - a, y = new Float32Array(x.length); let x1 = 0, x2 = 0, y1 = 0, y2 = 0;
  for (let i = 0; i < x.length; i++) { const v = (b0 * x[i] + b1 * x1 + b2 * x2 - a1 * y1 - a2 * y2) / a0; x2 = x1; x1 = x[i]; y2 = y1; y1 = v; y[i] = v; }
  return y;
}
const lp = (x, f, q) => biquad(x, 'lp', f, q), hp = (x, f, q) => biquad(x, 'hp', f, q), bp = (x, f, q = 1.2) => biquad(x, 'bp', f, q);
function env(x, attack, decay) { // exp decay (decay = seconds to -60 dB)
  for (let i = 0; i < x.length; i++) { const t = i / SR; x[i] *= Math.min(1, t / Math.max(attack, 1e-5)) * Math.pow(10, -3 * t / decay); }
  return x;
}
function tone(len, f0, f1, decay) { // sine with exponential frequency sweep
  const y = buf(len); let p = 0;
  for (let i = 0; i < y.length; i++) { const f = f0 * Math.pow(f1 / f0, i / y.length); p += 2 * Math.PI * f / SR; y[i] = Math.sin(p) * Math.pow(10, -3 * (i / SR) / decay); }
  return y;
}
function modes(len, parts, R) { // modal bell / plate / bar: [freq, amp, decaySec]
  const y = buf(len);
  for (const [f, a, d] of parts) { const ph = R() * 6.28; for (let i = 0; i < y.length; i++) { const t = i / SR; y[i] += a * Math.sin(2 * Math.PI * f * t + ph) * Math.pow(10, -3 * t / d); } }
  return y;
}
function mixInto(dst, src, at = 0, g = 1) { const o = Math.round(at * SR); for (let i = 0; i < src.length && o + i < dst.length; i++) dst[o + i] += src[i] * g; return dst; }
function pops(len, R, rate, f0, f1, decayMs) { // random wet bubbles
  const y = buf(len), n = Math.round(len * rate);
  for (let k = 0; k < n; k++) { const at = R() * (len - 0.05), f = f0 + R() * (f1 - f0), g = 0.3 + R() * 0.7; mixInto(y, tone(decayMs * 3 / 1000, f, f * 1.8, decayMs / 1000), at, g); }
  return y;
}
function finish(x, peakDb, fade = 0.02) {
  let pk = 0; for (const v of x) pk = Math.max(pk, Math.abs(v));
  const g = Math.pow(10, peakDb / 20) / (pk || 1), fl = Math.round(fade * SR);
  for (let i = 0; i < x.length; i++) { x[i] *= g; const r = x.length - i; if (r < fl) x[i] *= r / fl; }
  return x;
}
function sat(x, d = 1.5) { for (let i = 0; i < x.length; i++) x[i] = Math.tanh(x[i] * d); return x; }

// ---------------------------------------------------------------- recipes
const J = {};
const def = (name, n, fn) => { for (let v = 1; v <= n; v++) J[name + v] = () => fn(rng(name.length * 977 + v * 7919 + name.charCodeAt(0) * 31), v - 1); };

def('flesh-hit', 4, (R, v) => {
  const L = 0.3, y = buf(L);
  mixInto(y, env(tone(0.2, 120 - v * 8, 55, 0.07), 0.001, 0.08), 0, 1.0);
  mixInto(y, env(bp(noise(L, R), 700 + v * 160, 0.9), 0.001, 0.08), 0, 1.1);
  mixInto(y, env(hp(noise(0.03, R), 3000), 0.0005, 0.012), 0, 0.5);
  mixInto(y, env(lp(noise(0.2, R), 1100), 0.01, 0.1), 0.03, 0.4);
  return finish(sat(y, 1.3), -6, 0.05);
});
def('flesh-heavy', 3, (R, v) => {
  const L = 0.55, y = buf(L);
  mixInto(y, env(tone(0.45, 80 - v * 6, 38, 0.18), 0.001, 0.2), 0, 1.3);
  mixInto(y, env(bp(noise(L, R), 500 + v * 120, 0.8), 0.001, 0.16), 0, 1.0);
  mixInto(y, env(lp(noise(L, R), 1800), 0.004, 0.3), 0.01, 0.7);
  mixInto(y, env(hp(noise(0.04, R), 2500), 0.0005, 0.02), 0, 0.6);
  mixInto(y, pops(0.4, R, 14, 250, 600, 22), 0.08, 0.35);
  return finish(sat(y, 1.5), -4, 0.08);
});
def('headshot-burst', 2, (R, v) => {
  const L = 0.7, y = buf(L);
  mixInto(y, env(hp(noise(0.02, R), 1800), 0.0003, 0.012), 0, 1.0);
  mixInto(y, env(tone(0.5, 95, 42, 0.22), 0.001, 0.25), 0, 1.2);
  mixInto(y, env(bp(noise(L, R), 900 + v * 250, 0.7), 0.002, 0.28), 0, 1.0);
  mixInto(y, env(lp(noise(L, R), 2200), 0.01, 0.4), 0.02, 0.6);
  mixInto(y, pops(0.5, R, 22, 200, 700, 20), 0.06, 0.4);
  return finish(sat(y, 1.6), -3, 0.1);
});
def('sever', 2, (R, v) => {
  const L = 0.5, y = buf(L);
  mixInto(y, env(tone(0.15, 150, 70, 0.05), 0.001, 0.06), 0, 1.0);
  mixInto(y, env(modes(0.2, [[1700 + v * 200, 1, 0.03], [2900, 0.5, 0.02], [800, 0.6, 0.05]], R), 0.0005, 0.04), 0.005, 0.7);
  mixInto(y, env(bp(noise(L, R), 1200, 0.8), 0.01, 0.2), 0.02, 0.9);
  mixInto(y, pops(0.3, R, 12, 300, 800, 18), 0.1, 0.35);
  return finish(sat(y, 1.4), -5, 0.08);
});
def('gib-splat', 3, (R, v) => {
  const L = 1.0, y = buf(L);
  mixInto(y, env(tone(0.6, 70 - v * 6, 32, 0.28), 0.002, 0.3), 0, 1.4);
  mixInto(y, env(lp(noise(L, R), 1600 - v * 150), 0.003, 0.45), 0, 1.0);
  mixInto(y, env(bp(noise(L, R), 600, 0.6), 0.002, 0.3), 0, 0.8);
  mixInto(y, env(hp(noise(0.05, R), 2000), 0.0005, 0.03), 0, 0.5);
  mixInto(y, pops(0.75, R, 24, 150, 600, 28), 0.05, 0.6);
  return finish(sat(y, 1.7), -3, 0.15);
});
def('gib-land', 3, (R, v) => {
  const L = 0.35, y = buf(L);
  mixInto(y, env(tone(0.2, 90 - v * 8, 50, 0.07), 0.001, 0.08), 0, 1.0);
  mixInto(y, env(lp(noise(L, R), 900), 0.002, 0.1), 0, 0.8);
  mixInto(y, pops(0.2, R, 8, 250, 500, 15), 0.03, 0.4);
  return finish(sat(y, 1.2), -8, 0.05);
});
def('ichor-hit', 3, (R, v) => {
  const L = 0.45, y = buf(L);
  mixInto(y, env(tone(0.2, 150, 70, 0.06), 0.001, 0.07), 0, 0.8);
  mixInto(y, env(bp(noise(L, R), 1000 + v * 200, 1.0), 0.001, 0.09), 0, 0.9);
  mixInto(y, env(hp(noise(L, R), 4500), 0.02, 0.22), 0.02, 0.35);
  mixInto(y, pops(0.3, R, 14, 500, 1400, 14), 0.04, 0.45);
  return finish(sat(y, 1.3), -6, 0.08);
});
def('metal-hit', 3, (R, v) => {
  const L = 0.5, y = buf(L), f = 780 + v * 140;
  mixInto(y, env(modes(L, [[f, 1, 0.1], [f * 2.33, 0.7, 0.07], [f * 4.1, 0.5, 0.05], [f * 6.3, 0.3, 0.03]], R), 0.0004, 0.12), 0, 1.0);
  mixInto(y, env(hp(noise(0.05, R), 2500), 0.0003, 0.02), 0, 0.8);
  mixInto(y, env(tone(0.1, 160, 90, 0.04), 0.001, 0.05), 0, 0.5);
  return finish(y, -6, 0.1);
});
def('wood-hit', 3, (R, v) => {
  const L = 0.35, y = buf(L), f = 230 + v * 40;
  mixInto(y, env(modes(L, [[f, 1, 0.07], [f * 2.1, 0.6, 0.04], [f * 3.9, 0.35, 0.025]], R), 0.0005, 0.06), 0, 1.0);
  mixInto(y, env(bp(noise(L, R), 1800, 0.9), 0.0004, 0.03), 0, 0.8);
  mixInto(y, env(lp(noise(0.1, R), 800), 0.001, 0.04), 0, 0.5);
  return finish(sat(y, 1.2), -6, 0.06);
});
// steel plate ding: inharmonic plate modes, three base pitches (size variants)
def('steel-ding', 3, (R, v) => {
  const L = 1.8, f = [1050, 1320, 880][v], y = buf(L);
  const ratios = [1, 2.32, 3.97, 5.88, 8.1, 10.7, 13.5], amps = [1, 0.75, 0.55, 0.4, 0.3, 0.2, 0.14], dec = [1.5, 1.1, 0.8, 0.55, 0.4, 0.3, 0.2];
  mixInto(y, modes(L, ratios.map((r, i) => [f * r * (1 + (R() - 0.5) * 0.006), amps[i], dec[i]]), R), 0, 1.0);
  mixInto(y, env(hp(noise(0.03, R), 3000), 0.0002, 0.012), 0, 0.5);
  mixInto(y, env(tone(0.08, 220, 120, 0.03), 0.0005, 0.04), 0, 0.5);
  for (let i = 0; i < y.length; i++) y[i] *= Math.min(1, i / (0.0003 * SR));
  return finish(y, -5, 0.3);
});
def('steel-topple', 2, (R, v) => {
  const L = 1.3, y = buf(L);
  mixInto(y, env(modes(0.5, [[600, 1, 0.12], [1480, 0.6, 0.08], [2700, 0.4, 0.05]], R), 0.0004, 0.15), 0, 0.9);
  mixInto(y, env(bp(noise(0.5, R), 1800, 1.0), 0.05, 0.25), 0.05, 0.4);
  mixInto(y, env(modes(0.6, [[420 + v * 60, 1, 0.18], [1010, 0.7, 0.12], [2300, 0.5, 0.08]], R), 0.0004, 0.2), 0.42, 1.0);
  mixInto(y, env(tone(0.25, 90, 45, 0.1), 0.001, 0.12), 0.42, 0.8);
  mixInto(y, env(modes(0.4, [[900, 0.6, 0.1], [2000, 0.4, 0.06]], R), 0.0004, 0.1), 0.75, 0.5);
  return finish(sat(y, 1.2), -5, 0.2);
});
def('gel-burst', 2, (R, v) => {
  const L = 0.8, y = buf(L);
  mixInto(y, env(tone(0.5, 75, 38, 0.2), 0.001, 0.22), 0, 1.3);
  mixInto(y, env(tone(0.3, 320 - v * 40, 90, 0.12), 0.002, 0.14), 0.01, 0.6);
  mixInto(y, env(lp(noise(L, R), 2300), 0.003, 0.35), 0, 1.0);
  mixInto(y, env(hp(noise(0.04, R), 2500), 0.0005, 0.02), 0, 0.5);
  mixInto(y, pops(0.5, R, 16, 200, 700, 24), 0.06, 0.5);
  return finish(sat(y, 1.5), -4, 0.12);
});
def('melon-burst', 2, (R, v) => {
  const L = 0.8, y = buf(L);
  mixInto(y, env(bp(noise(0.08, R), 3200 + v * 500, 1.2), 0.0003, 0.03), 0, 1.0);
  mixInto(y, env(modes(0.08, [[1800, 1, 0.02], [2600, 0.6, 0.015]], R), 0.0002, 0.03), 0, 0.6);
  mixInto(y, env(tone(0.4, 110, 48, 0.14), 0.001, 0.16), 0.005, 1.1);
  mixInto(y, env(lp(noise(L, R), 3400), 0.01, 0.34), 0.02, 0.9);
  mixInto(y, pops(0.5, R, 18, 250, 900, 18), 0.07, 0.45);
  return finish(sat(y, 1.4), -4, 0.12);
});
def('drip', 3, (R, v) => {
  const y = buf(0.18);
  mixInto(y, env(tone(0.1, 800 + v * 200, 1900 + v * 300, 0.035), 0.0005, 0.04), 0, 1.0);
  mixInto(y, env(hp(noise(0.02, R), 4000), 0.0002, 0.008), 0, 0.3);
  return finish(y, -10, 0.04);
});

// ---------------------------------------------------------------- write
function wav(x) {
  const b = Buffer.alloc(44 + x.length * 2);
  b.write('RIFF', 0); b.writeUInt32LE(36 + x.length * 2, 4); b.write('WAVEfmt ', 8); b.writeUInt32LE(16, 16); b.writeUInt16LE(1, 20); b.writeUInt16LE(1, 22);
  b.writeUInt32LE(SR, 24); b.writeUInt32LE(SR * 2, 28); b.writeUInt16LE(2, 32); b.writeUInt16LE(16, 34); b.write('data', 36); b.writeUInt32LE(x.length * 2, 40);
  for (let i = 0; i < x.length; i++) b.writeInt16LE(Math.round(Math.max(-1, Math.min(1, x[i])) * 32767), 44 + i * 2);
  return b;
}
const filter = process.argv[2];
fs.mkdirSync(OUT, { recursive: true });
const TMP = fs.mkdtempSync(path.join(os.tmpdir(), 'magore-'));
let n = 0;
for (const [name, fn] of Object.entries(J)) {
  if (filter && !name.includes(filter)) continue;
  const x = hp(fn(), 20, 0.6), wp = path.join(TMP, name + '.wav');   // 20 Hz high-pass: removes the DC offset (0.002-0.005) that made a step at the attack
  fs.writeFileSync(wp, wav(x));
  execFileSync('ffmpeg', ['-y', '-loglevel', 'error', '-i', wp, '-ac', '1', '-ar', '44100', '-fflags', '+bitexact', '-flags:a', '+bitexact', '-c:a', 'libvorbis', '-q:a', '5', path.join(OUT, name + '.ogg')]);
  fs.rmSync(path.join(ORIG, name + '.ogg'), { force: true });   // stale loudness master: the next loudness --apply snapshots the new file
  n++;
}
fs.rmSync(TMP, { recursive: true, force: true });
console.log(n + ' sounds -> sounds/gore/');
