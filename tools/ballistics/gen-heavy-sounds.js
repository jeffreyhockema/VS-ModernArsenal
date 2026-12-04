#!/usr/bin/env node
// v052-heavy: synthesizes the bipod sounds (no third-party material, CC0 like the rest of our generated audio):
//   sounds/weapon/bipod-deploy1..2   legs swing down and lock: a short spring-loaded scrape, a bright latch click and a dull thunk of the
//                                    feet / yoke settling (the "click-thunk")
//   sounds/weapon/bipod-fold1..2     legs fold up: the latch click first, a lighter scrape, a small tap as the legs meet the stock / barrel
// Pure Node + ffmpeg (libvorbis, +bitexact like the other generators). Deterministic. Usage: node tools/ballistics/gen-heavy-sounds.js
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
const def = (name, n, fn) => { for (let v = 1; v <= n; v++) J[name + v] = () => fn(rng(name.length * 911 + v * 4099 + name.charCodeAt(2) * 31), v - 1); };
function click(R, len, f, decay) { return env(hp(noise(len, R), f), 0.0001, decay); }
function ring(len, parts, k) { const y = buf(len); for (const [f, g, d] of parts) mixInto(y, env(tone(len, f * k, f * k * 0.996), 0.0002, d), 0, g); return y; }

def('bipod-deploy', 2, (R, v) => {
  const L = 0.36, y = buf(L), k = 1 + v * 0.06;
  mixInto(y, env(bp(noise(0.09, R), 2200 + v * 300, 1.6), 0.01, 0.05), 0, 0.35);                    // the leg swinging past its spring
  const t = 0.075 + v * 0.012;
  mixInto(y, click(R, 0.012, 3200, 0.004), t, 0.9);                                                 // latch
  mixInto(y, ring(0.2, [[2650, 0.35, 0.05], [4120, 0.22, 0.035], [5900, 0.12, 0.02]], k), t, 0.5);  // steel of the latch
  mixInto(y, env(tone(0.16, 140 - v * 12, 70), 0.001, 0.055), t + 0.012, 0.85);                      // the thunk: yoke and feet settle
  mixInto(y, env(lp(noise(0.06, R), 700), 0.001, 0.025), t + 0.012, 0.5);
  return finish(y, -3, 0.04);
});

def('bipod-fold', 2, (R, v) => {
  const L = 0.32, y = buf(L), k = 1.04 + v * 0.05;
  mixInto(y, click(R, 0.01, 3400, 0.0035), 0, 0.85);                                                // latch released
  mixInto(y, ring(0.15, [[2900, 0.3, 0.04], [4500, 0.18, 0.03]], k), 0, 0.45);
  mixInto(y, env(bp(noise(0.12, R), 1900 + v * 250, 1.4), 0.02, 0.06), 0.02, 0.3);                  // legs swinging up
  const t = 0.13 + v * 0.015;
  mixInto(y, env(tone(0.1, 210 - v * 15, 120), 0.0008, 0.03), t, 0.55);                              // tap against the gun
  mixInto(y, click(R, 0.008, 2500, 0.004), t, 0.4);
  return finish(y, -4, 0.04);
});

function writeOgg(name, samples, dir = OUT) {
  const tmp = path.join(os.tmpdir(), 'ma-heavy-' + name + '.wav');
  const pcm = Buffer.alloc(samples.length * 2);
  for (let i = 0; i < samples.length; i++) pcm.writeInt16LE(Math.max(-32768, Math.min(32767, Math.round(samples[i] * 32767))), i * 2);
  const h = Buffer.alloc(44);
  h.write('RIFF', 0); h.writeUInt32LE(36 + pcm.length, 4); h.write('WAVEfmt ', 8); h.writeUInt32LE(16, 16); h.writeUInt16LE(1, 20); h.writeUInt16LE(1, 22);
  h.writeUInt32LE(SR, 24); h.writeUInt32LE(SR * 2, 28); h.writeUInt16LE(2, 32); h.writeUInt16LE(16, 34); h.write('data', 36); h.writeUInt32LE(pcm.length, 40);
  fs.writeFileSync(tmp, Buffer.concat([h, pcm]));
  fs.mkdirSync(dir, { recursive: true });
  execFileSync('ffmpeg', ['-y', '-loglevel', 'error', '-i', tmp, '-c:a', 'libvorbis', '-q:a', '5', '-fflags', '+bitexact', '-flags:a', '+bitexact', path.join(dir, name + '.ogg')]);
  fs.unlinkSync(tmp);
  console.log(name + '.ogg', (samples.length / SR).toFixed(2) + 's');
}

for (const [name, fn] of Object.entries(J)) {
  writeOgg(name, fn());
  fs.rmSync(path.resolve(__dirname, '../soundsrc/loudness-orig/weapon', name + '.ogg'), { force: true });   // stale loudness master
}
