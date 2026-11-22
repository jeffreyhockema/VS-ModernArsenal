#!/usr/bin/env node
// Synthesizes the bullet flight sounds (no third-party material, CC0 like the rest of our generated audio):
//   sounds/weapon/bullet-crack1..3  supersonic near miss: the N-wave "snap" of the shock cone plus a short slap-back off the ground
//   sounds/weapon/bullet-whiz1..2   subsonic near miss: a quick Doppler-falling hiss
//   sounds/weapon/ricochet1..3      ricochet: impact tick plus the falling, wobbling whine of a tumbling bullet
// Pure Node + ffmpeg (libvorbis). Deterministic. Usage: node tools/ballistics/gen-sounds.js [name-filter]
// Then run the loudness pass: node tools/soundsrc/loudness.js --apply (this script removes the stale masters from loudness-orig/).
'use strict';
const fs = require('fs'), path = require('path'), os = require('os');
const { execFileSync } = require('child_process');

const SR = 44100;
const OUT = path.resolve(__dirname, '../../ModernArsenal/assets/modernarsenal/sounds/weapon');
const ORIG = path.resolve(__dirname, '../soundsrc/loudness-orig/weapon');   // loudness.js keeps the pre-loudness masters here

function rng(seed) { let s = (seed >>> 0) || 1; return () => { s ^= s << 13; s >>>= 0; s ^= s >>> 17; s ^= s << 5; s >>>= 0; return s / 4294967296; }; }
const buf = (sec) => new Float32Array(Math.round(sec * SR));
function noise(len, R) { const y = buf(len); for (let i = 0; i < y.length; i++) y[i] = R() * 2 - 1; return y; }
function biquad(x, type, f, q = 0.707) {
  const w = 2 * Math.PI * f / SR, c = Math.cos(w), a = Math.sin(w) / (2 * q); let b0, b1, b2;
  if (type === 'lp') { b0 = (1 - c) / 2; b1 = 1 - c; b2 = b0; } else if (type === 'hp') { b0 = (1 + c) / 2; b1 = -(1 + c); b2 = b0; } else { b0 = a; b1 = 0; b2 = -a; }
  const a0 = 1 + a, a1 = -2 * c, a2 = 1 - a, y = new Float32Array(x.length); let x1 = 0, x2 = 0, y1 = 0, y2 = 0;
  for (let i = 0; i < x.length; i++) { const v = (b0 * x[i] + b1 * x1 + b2 * x2 - a1 * y1 - a2 * y2) / a0; x2 = x1; x1 = x[i]; y2 = y1; y1 = v; y[i] = v; }
  return y;
}
const lp = (x, f, q) => biquad(x, 'lp', f, q), hp = (x, f, q) => biquad(x, 'hp', f, q), bp = (x, f, q = 1.2) => biquad(x, 'bp', f, q);
function env(x, attack, decay) { for (let i = 0; i < x.length; i++) { const t = i / SR; x[i] *= Math.min(1, t / Math.max(attack, 1e-5)) * Math.pow(10, -3 * t / decay); } return x; }
function mixInto(dst, src, at = 0, g = 1) { const o = Math.round(at * SR); for (let i = 0; i < src.length && o + i < dst.length; i++) dst[o + i] += src[i] * g; return dst; }
function finish(x, peakDb, fade = 0.02) {
  let pk = 0; for (const v of x) pk = Math.max(pk, Math.abs(v));
  const g = Math.pow(10, peakDb / 20) / (pk || 1), fl = Math.round(fade * SR);
  for (let i = 0; i < x.length; i++) { x[i] *= g; const r = x.length - i; if (r < fl) x[i] *= r / fl; }
  return x;
}

// N-wave: instant rise to +1, linear fall to -1 over `dur`, instant return to 0 (the shock cone of a supersonic bullet)
function nwave(dur) {
  const n = Math.max(4, Math.round(dur * SR)), y = new Float32Array(n + 2);
  for (let i = 0; i < n; i++) y[i] = 1 - 2 * i / (n - 1);
  return y;
}

const J = {};
const def = (name, n, fn) => { for (let v = 1; v <= n; v++) J[name + v] = () => fn(rng(name.length * 977 + v * 7919 + name.charCodeAt(0) * 31), v - 1); };

def('bullet-crack', 3, (R, v) => {
  const L = 0.35, y = buf(L);
  const nw = nwave(0.00035 + v * 0.00008);
  mixInto(y, nw, 0.002, 1.0);
  // the ear / microphone rings: a very short high band burst right after the wave
  mixInto(y, env(hp(noise(0.03, R), 2500), 0.0002, 0.012), 0.0025, 0.35);
  // slap-back off the ground and nearby surfaces (low-passed, delayed copies)
  for (let k = 0; k < 4; k++) {
    const d = 0.012 + k * (0.017 + v * 0.004) + R() * 0.006;
    mixInto(y, lp(nwave(0.0006 + k * 0.0002), 4000 - k * 600), d, 0.35 / (k + 1));
  }
  // faint air tail
  mixInto(y, env(lp(noise(L, R), 1800), 0.004, 0.12), 0.004, 0.06);
  return finish(y, -3, 0.04);
});

def('bullet-whiz', 2, (R, v) => {
  const L = 0.32, y = buf(L), x = noise(L, R);
  // Doppler: band centre falls from about 2.6 kHz to 0.9 kHz as the bullet passes
  const f0 = 2600 - v * 300, f1 = 900 - v * 100, blocks = 32, bl = Math.floor(x.length / blocks);
  for (let b = 0; b < blocks; b++) {
    const t = b / (blocks - 1), f = f0 * Math.pow(f1 / f0, t);
    const seg = bp(x.subarray(Math.max(0, b * bl - 256), (b + 1) * bl), f, 2.2);
    for (let i = 0; i < bl; i++) { const si = seg.length - bl + i; if (si >= 0) y[b * bl + i] = seg[si]; }
  }
  // swell up to the closest point (40 %) and away
  for (let i = 0; i < y.length; i++) { const t = i / y.length; const e = t < 0.4 ? Math.pow(t / 0.4, 2) : Math.pow(1 - (t - 0.4) / 0.6, 1.6); y[i] *= e; }
  return finish(y, -3, 0.03);
});

def('ricochet', 3, (R, v) => {
  const L = 0.75 + v * 0.12, y = buf(L);
  // impact tick
  mixInto(y, env(hp(noise(0.02, R), 1800), 0.0002, 0.01), 0, 0.8);
  // the whine: a falling tone with tumbling wobble (amplitude and pitch), plus a softer octave
  const f0 = 2900 + v * 350, f1 = 900 + v * 120, wob = 22 + v * 6;
  let ph = 0, ph2 = 0;
  for (let i = 0; i < y.length; i++) {
    const t = i / SR, u = t / L;
    const f = f0 * Math.pow(f1 / f0, u) * (1 + 0.025 * Math.sin(2 * Math.PI * wob * t));
    ph += 2 * Math.PI * f / SR; ph2 += 2 * Math.PI * f * 0.5 / SR;
    const am = (0.75 + 0.25 * Math.sin(2 * Math.PI * wob * 0.5 * t + 1.3)) * Math.min(1, t / 0.015) * Math.pow(1 - u, 1.4);
    y[i] += (Math.sin(ph) * 0.8 + Math.sin(ph2) * 0.25) * am * 0.6;
  }
  // a breath of air noise along the whine
  mixInto(y, env(bp(noise(L, R), 2200, 1.0), 0.01, L * 0.8), 0.005, 0.08);
  return finish(y, -2, 0.08);
});

function wav(x) {
  const b = Buffer.alloc(44 + x.length * 2);
  b.write('RIFF', 0); b.writeUInt32LE(36 + x.length * 2, 4); b.write('WAVEfmt ', 8); b.writeUInt32LE(16, 16); b.writeUInt16LE(1, 20); b.writeUInt16LE(1, 22);
  b.writeUInt32LE(SR, 24); b.writeUInt32LE(SR * 2, 28); b.writeUInt16LE(2, 32); b.writeUInt16LE(16, 34); b.write('data', 36); b.writeUInt32LE(x.length * 2, 40);
  for (let i = 0; i < x.length; i++) b.writeInt16LE(Math.round(Math.max(-1, Math.min(1, x[i])) * 32767), 44 + i * 2);
  return b;
}

const filter = process.argv[2];
fs.mkdirSync(OUT, { recursive: true });
const TMP = fs.mkdtempSync(path.join(os.tmpdir(), 'mabal-'));
let n = 0;
for (const [name, fn] of Object.entries(J)) {
  if (filter && !name.includes(filter)) continue;
  const wp = path.join(TMP, name + '.wav');
  fs.writeFileSync(wp, wav(fn()));
  execFileSync('ffmpeg', ['-y', '-loglevel', 'error', '-i', wp, '-ac', '1', '-ar', '44100', '-fflags', '+bitexact', '-flags:a', '+bitexact', '-c:a', 'libvorbis', '-q:a', '5', path.join(OUT, name + '.ogg')]);
  fs.rmSync(path.join(ORIG, name + '.ogg'), { force: true });   // stale loudness master: the next loudness --apply snapshots the new file
  n++;
}
fs.rmSync(TMP, { recursive: true, force: true });
console.log(n + ' sounds -> sounds/weapon/');
