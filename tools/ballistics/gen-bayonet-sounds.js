#!/usr/bin/env node
// v06-bayonet: synthesizes the bayonet sounds (no third-party material, CC0 like the rest of our generated audio):
//   sounds/weapon/bayonet-swish1..2   air whoosh of a quick thrust (band-limited noise swelling and falling, slight pitch glide)
//   sounds/weapon/bayonet-stab1..2    blade into flesh/cloth: a dull low thud plus a short wet noise burst
//   sounds/weapon/bayonet-break1      steel snapping: bright inharmonic ring plus a click
// Pure Node + ffmpeg (libvorbis, +bitexact like the other generators). Deterministic. Usage: node tools/ballistics/gen-bayonet-sounds.js
'use strict';
const fs = require('fs'), path = require('path'), os = require('os');
const { execFileSync } = require('child_process');
const SR = 44100;
const OUT = path.resolve(__dirname, '../../ModernArsenal/assets/modernarsenal/sounds/weapon');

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
function tone(len, f0, f1, phase0 = 0) {
  const y = buf(len); let ph = phase0;
  for (let i = 0; i < y.length; i++) { const t = i / y.length; ph += 2 * Math.PI * (f0 + (f1 - f0) * t) / SR; y[i] = Math.sin(ph); }
  return y;
}

const J = {};
const def = (name, n, fn) => { for (let v = 1; v <= n; v++) J[name + v] = () => fn(rng(name.length * 733 + v * 6151 + name.charCodeAt(1) * 17), v - 1); };

def('bayonet-swish', 2, (R, v) => {
  const L = 0.34, x = noise(L, R), y = buf(L), blocks = 24, bl = Math.floor(L * SR / blocks);
  const f0 = 1500 + v * 250, f1 = 3200 - v * 300;   // the band rises as the blade accelerates through the air
  for (let b = 0; b < blocks; b++) {
    const f = f0 + (f1 - f0) * b / (blocks - 1);
    const seg = bp(x.subarray(Math.max(0, b * bl - 256), (b + 1) * bl), f, 1.4);
    for (let i = 0; i < bl; i++) { const si = seg.length - bl + i; if (si >= 0) y[b * bl + i] = seg[si]; }
  }
  for (let i = 0; i < y.length; i++) { const t = i / y.length; y[i] *= t < 0.35 ? Math.pow(t / 0.35, 1.7) : Math.pow(1 - (t - 0.35) / 0.65, 2.0); }
  return finish(y, -4, 0.04);
});

def('bayonet-stab', 2, (R, v) => {
  const L = 0.32, y = buf(L);
  mixInto(y, env(mulSine(tone(0.2, 120 - v * 15, 55), 1), 0.002, 0.09), 0, 0.9);              // body thud
  mixInto(y, env(lp(noise(0.14, R), 1500 + v * 300), 0.0015, 0.05), 0.004, 0.8);              // blade slipping in
  mixInto(y, env(hp(noise(0.02, R), 2500), 0.0002, 0.008), 0, 0.35);                          // the point's first tick
  return finish(y, -3, 0.03);
});
function mulSine(x, g) { return x.map((v) => v * g); }

def('bayonet-break', 1, (R) => {
  const L = 0.7, y = buf(L);
  mixInto(y, env(hp(noise(0.02, R), 3000), 0.0002, 0.01), 0, 0.9);                            // snap
  for (const [f, g, d] of [[1830, 0.6, 0.28], [2970, 0.4, 0.22], [4410, 0.25, 0.16], [6120, 0.15, 0.1]]) mixInto(y, env(tone(L, f, f * 0.995), 0.0003, d), 0.002, g);   // ringing steel
  mixInto(y, env(lp(noise(0.12, R), 900), 0.001, 0.05), 0.01, 0.4);
  return finish(y, -3, 0.06);
});

function writeOgg(name, samples) {
  const tmp = path.join(os.tmpdir(), 'ma-bayonet-' + name + '.wav');
  const pcm = Buffer.alloc(samples.length * 2);
  for (let i = 0; i < samples.length; i++) pcm.writeInt16LE(Math.max(-32768, Math.min(32767, Math.round(samples[i] * 32767))), i * 2);
  const h = Buffer.alloc(44);
  h.write('RIFF', 0); h.writeUInt32LE(36 + pcm.length, 4); h.write('WAVEfmt ', 8); h.writeUInt32LE(16, 16); h.writeUInt16LE(1, 20); h.writeUInt16LE(1, 22);
  h.writeUInt32LE(SR, 24); h.writeUInt32LE(SR * 2, 28); h.writeUInt16LE(2, 32); h.writeUInt16LE(16, 34); h.write('data', 36); h.writeUInt32LE(pcm.length, 40);
  fs.writeFileSync(tmp, Buffer.concat([h, pcm]));
  fs.mkdirSync(OUT, { recursive: true });
  execFileSync('ffmpeg', ['-y', '-loglevel', 'error', '-i', tmp, '-c:a', 'libvorbis', '-q:a', '5', '-fflags', '+bitexact', '-flags:a', '+bitexact', path.join(OUT, name + '.ogg')]);
  fs.unlinkSync(tmp);
  console.log(name + '.ogg', (samples.length / SR).toFixed(2) + 's');
}
for (const [name, fn] of Object.entries(J)) writeOgg(name, fn());
