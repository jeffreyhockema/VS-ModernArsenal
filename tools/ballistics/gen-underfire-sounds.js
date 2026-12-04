#!/usr/bin/env node
// v052-underfire: synthesizes the brass-by-surface landing sounds and the close impact snap (no third-party material, CC0 like the rest of our
// generated audio). Every sound has 2 to 3 variants so a burst never repeats a file:
//   sounds/weapon/brass-ring1..3   a rifle / pistol case on stone, metal, ceramic or glass: a bright inharmonic ring with two smaller bounces
//   sounds/weapon/brass-tick1..3   on wood: a dry knock with a short wooden resonance and a small second bounce
//   sounds/weapon/brass-thud1..3   on soil, sand, grass or snow: a soft muffled thud and a faint ruffle, one tiny bounce
//   sounds/weapon/brass-plop1..2   in water: a small rising bubble plop and a splash tick
//   sounds/weapon/hull-clack1..2   a shotgun hull on a hard surface: a hollow plastic clack (two tube resonances) with two bounces
//   sounds/weapon/hull-tock1..2    on wood: a lower, duller hollow tock
//   sounds/weapon/hull-dull1..2    on soft ground: a muffled thump
//   sounds/weapon/impact-snap1..3  the close snap layered over a bullet strike within 3 m: a short crack with a small pop
// File names avoid the prefixes "casing" and "hull-eject" on purpose: the engine resolves a base path as a wildcard (path*), so a name that
// starts with an existing base would be picked up by that sound.
// Pure Node + ffmpeg (libvorbis, +bitexact like the other generators). Deterministic. Usage: node tools/ballistics/gen-underfire-sounds.js
'use strict';
const fs = require('fs'), path = require('path'), os = require('os');
const { execFileSync } = require('child_process');
const SR = 44100;
const OUT = path.resolve(__dirname, '../../ModernArsenal/assets/modernarsenal/sounds/weapon');
const FFMPEG_PINNED = 'C:/ProgramData/miniconda3/Library/bin/ffmpeg.exe';
const FFMPEG = process.env.MA_FFMPEG || (fs.existsSync(FFMPEG_PINNED) ? FFMPEG_PINNED : 'ffmpeg');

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
/** One struck-object hit: inharmonic partials [freq, gain, decay s] scaled by `k` in pitch, plus a click of high-passed noise. */
function ring(len, partials, k, clickHz, clickGain, R) {
  const y = buf(len);
  mixInto(y, env(hp(noise(0.012, R), clickHz), 0.0001, 0.004), 0, clickGain);
  for (const [f, g, d] of partials) mixInto(y, env(tone(len, f * k, f * k * 0.997, R() * 6.28), 0.0002, d), 0.0005, g);
  return y;
}

const J = {};
const def = (name, n, fn) => { for (let v = 1; v <= n; v++) J[name + v] = () => fn(rng(name.length * 911 + v * 7919 + name.charCodeAt(2) * 31), v - 1); };

// brass on a hard surface: ~2.6-9 kHz ring, a first bounce 70-85 ms later at 45 %, a second at 130-150 ms at 20 % and a little lower
def('brass-ring', 3, (R, v) => {
  const L = 0.55, y = buf(L), k = [1.0, 1.08, 0.93][v];
  const part = [[2650, 0.55, 0.20], [4180, 0.45, 0.16], [6330, 0.30, 0.11], [8900, 0.16, 0.07]];
  const gaps = [[0, 1], [0.072 + v * 0.007, 0.45], [0.135 + v * 0.01, 0.2]];
  gaps.forEach(([at, g], i) => mixInto(y, ring(0.36, part, k * (1 - i * 0.025), 3500, 0.5, R), at, g));
  return finish(y, -3, 0.08);
});

// brass on wood: a dry knock (1.0-2.4 kHz resonance, 35 ms) and a small bounce
def('brass-tick', 3, (R, v) => {
  const L = 0.3, y = buf(L), k = [1.0, 1.12, 0.9][v];
  const hit = () => {
    const h = buf(0.12);
    mixInto(h, env(bp(noise(0.06, R), 1500 * k, 1.1), 0.0002, 0.02), 0, 1);
    for (const [f, g, d] of [[1150, 0.6, 0.035], [2350, 0.3, 0.02], [3800, 0.12, 0.012]]) mixInto(h, env(tone(0.12, f * k, f * k * 0.99), 0.0002, d), 0, g);
    mixInto(h, env(hp(noise(0.01, R), 3000), 0.0001, 0.003), 0, 0.3);
    return h;
  };
  mixInto(y, hit(), 0, 1);
  mixInto(y, hit(), 0.085 + v * 0.01, 0.35);
  return finish(lp(y, 6500, 0.6), -3, 0.05);
});

// brass on soil, sand, grass, snow: low-passed thump, a ruffle, one tiny bounce
def('brass-thud', 3, (R, v) => {
  const L = 0.28, y = buf(L), k = [1.0, 1.15, 0.88][v];
  mixInto(y, env(lp(noise(0.12, R), 520 * k, 0.7), 0.0008, 0.04), 0, 1);
  mixInto(y, env(tone(0.14, 170 * k, 90 * k), 0.001, 0.05), 0, 0.8);
  mixInto(y, env(bp(noise(0.1, R), 3200, 0.8), 0.004, 0.035), 0.004, 0.10);   // grass / grit
  mixInto(y, env(lp(noise(0.08, R), 450 * k, 0.7), 0.0008, 0.03), 0.085 + v * 0.01, 0.3);
  return finish(lp(y, 3500, 0.6), -3, 0.04);
});

// brass in water: a bubble rising through ~400-1100 Hz, a splash tick, nothing else
def('brass-plop', 2, (R, v) => {
  const L = 0.32, y = buf(L), k = [1.0, 1.18][v];
  mixInto(y, env(tone(0.16, 420 * k, 1150 * k), 0.002, 0.06), 0, 0.9);
  mixInto(y, env(lp(noise(0.12, R), 2400, 0.7), 0.0015, 0.045), 0, 0.5);
  mixInto(y, env(hp(noise(0.02, R), 3000), 0.0003, 0.007), 0, 0.2);
  mixInto(y, env(tone(0.1, 700 * k, 1500 * k), 0.002, 0.03), 0.07 + v * 0.01, 0.25);   // the small second bubble
  return finish(lp(y, 6000, 0.6), -3, 0.05);
});

// shotgun hull on a hard surface: hollow plastic tube: two resonances (~520 / 1380 Hz), a click, two bounces
def('hull-clack', 2, (R, v) => {
  const L = 0.4, y = buf(L), k = [1.0, 1.1][v];
  const hit = () => {
    const h = buf(0.2);
    mixInto(h, env(hp(noise(0.012, R), 2200), 0.0001, 0.004), 0, 0.5);
    for (const [f, g, d] of [[520, 0.7, 0.07], [1380, 0.5, 0.05], [2900, 0.22, 0.03]]) mixInto(h, env(tone(0.2, f * k, f * k * 0.985), 0.0003, d), 0, g);
    mixInto(h, env(bp(noise(0.05, R), 1100 * k, 2.5), 0.0003, 0.02), 0, 0.5);
    return h;
  };
  mixInto(y, hit(), 0, 1);
  mixInto(y, hit(), 0.11 + v * 0.01, 0.4);
  mixInto(y, hit(), 0.19 + v * 0.015, 0.14);
  return finish(lp(y, 6000, 0.6), -3, 0.06);
});

// hull on wood: lower and duller hollow tock
def('hull-tock', 2, (R, v) => {
  const L = 0.34, y = buf(L), k = [1.0, 0.9][v];
  const hit = () => {
    const h = buf(0.16);
    mixInto(h, env(lp(noise(0.05, R), 1600, 0.7), 0.0003, 0.02), 0, 0.6);
    for (const [f, g, d] of [[330, 0.8, 0.06], [760, 0.45, 0.04], [1400, 0.15, 0.02]]) mixInto(h, env(tone(0.16, f * k, f * k * 0.98), 0.0004, d), 0, g);
    return h;
  };
  mixInto(y, hit(), 0, 1);
  mixInto(y, hit(), 0.12 + v * 0.012, 0.35);
  return finish(lp(y, 4500, 0.6), -3, 0.05);
});

// hull on soil, sand, grass, snow: a muffled thump
def('hull-dull', 2, (R, v) => {
  const L = 0.26, y = buf(L), k = [1.0, 0.88][v];
  mixInto(y, env(lp(noise(0.12, R), 380 * k, 0.7), 0.001, 0.05), 0, 1);
  mixInto(y, env(tone(0.14, 130 * k, 80 * k), 0.001, 0.06), 0, 0.7);
  mixInto(y, env(tone(0.1, 260 * k, 240 * k), 0.001, 0.035), 0, 0.2);   // a hint of the hollow tube
  return finish(lp(y, 2500, 0.6), -3, 0.04);
});

// the close snap: a short sharp crack (high-passed noise burst + a band at 3 kHz), a small pop and a debris tick
def('impact-snap', 3, (R, v) => {
  const L = 0.14, y = buf(L);
  mixInto(y, env(hp(noise(0.03, R), 1800 + v * 450), 0.0001, 0.007), 0, 1);
  mixInto(y, env(bp(noise(0.04, R), 3200 + v * 500, 1.0), 0.0001, 0.012), 0, 0.7);
  mixInto(y, env(tone(0.06, 240 - v * 25, 120), 0.0005, 0.022), 0, 0.45);
  mixInto(y, env(hp(noise(0.012, R), 4000), 0.0001, 0.004), 0.014 + v * 0.004, 0.25);
  return finish(y, -2, 0.03);
});

function writeOgg(name, samples, dir = OUT) {
  const tmp = path.join(os.tmpdir(), 'ma-underfire-' + name + '.wav');
  const pcm = Buffer.alloc(samples.length * 2);
  for (let i = 0; i < samples.length; i++) pcm.writeInt16LE(Math.max(-32768, Math.min(32767, Math.round(samples[i] * 32767))), i * 2);
  const h = Buffer.alloc(44);
  h.write('RIFF', 0); h.writeUInt32LE(36 + pcm.length, 4); h.write('WAVEfmt ', 8); h.writeUInt32LE(16, 16); h.writeUInt16LE(1, 20); h.writeUInt16LE(1, 22);
  h.writeUInt32LE(SR, 24); h.writeUInt32LE(SR * 2, 28); h.writeUInt16LE(2, 32); h.writeUInt16LE(16, 34); h.write('data', 36); h.writeUInt32LE(pcm.length, 40);
  fs.writeFileSync(tmp, Buffer.concat([h, pcm]));
  fs.mkdirSync(dir, { recursive: true });
  execFileSync(FFMPEG, ['-y', '-loglevel', 'error', '-i', tmp, '-c:a', 'libvorbis', '-q:a', '5', '-fflags', '+bitexact', '-flags:a', '+bitexact', path.join(dir, name + '.ogg')]);
  fs.unlinkSync(tmp);
  console.log(name + '.ogg', (samples.length / SR).toFixed(2) + 's');
}
for (const [name, fn] of Object.entries(J)) {
  writeOgg(name, fn());
  fs.rmSync(path.resolve(__dirname, '../soundsrc/loudness-orig/weapon', name + '.ogg'), { force: true });   // stale loudness master: the loudness pass picks up the new one
}
