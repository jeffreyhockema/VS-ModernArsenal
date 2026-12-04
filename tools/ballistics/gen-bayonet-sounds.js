#!/usr/bin/env node
// v06-bayonet: synthesizes the bayonet sounds (no third-party material, CC0 like the rest of our generated audio):
//   sounds/weapon/bayonet-swish1..2   air whoosh of a quick thrust (band-limited noise swelling and falling, slight pitch glide)
//   sounds/weapon/bayonet-stab1..2    blade into flesh/cloth: a dull low thud plus a short wet noise burst
//   sounds/weapon/bayonet-break1      steel snapping: bright inharmonic ring plus a click
//   sounds/explosive/grenade40-dud1..2  (v052-dud) a dud 40 mm round hitting: dull thunk, a bright inharmonic steel clink and a smaller second tink
//   sounds/explosive/grenade-throw1..2  (v051 sound) an overarm throw: a wider, slower whoosh than the swish (the sourced swishes are all sub-300 Hz rumble)
//   sounds/weapon/bayonet-wood1..3, -soil1..2, -stone1..3, -metal1..2  (v052-gaps) the thrust striking a block: a hollow thunk into wood, a dull
//     crunching thud into soil, a gritty scrape with a tick on stone, a scrape and a short inharmonic clank on metal
// Pure Node + ffmpeg (libvorbis, +bitexact like the other generators). Deterministic. Usage: node tools/ballistics/gen-bayonet-sounds.js [name prefix ...]
// (v052-gaps) With prefixes only the matching files are written: the shipped files went through the loudness pass, rewriting them all would
// replace them with the raw masters (run tools/soundsrc/loudness.js --apply after a full run).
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

function writeOgg(name, samples, dir = OUT) {
  const tmp = path.join(os.tmpdir(), 'ma-bayonet-' + name + '.wav');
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
// v051 sound (audit #14/#26): the sourced grenade-throw was a sub-bass rumble (95 % of the energy under 345 Hz): a real whoosh is band-limited noise
// whose centre rises through ~700-2800 Hz as the arm accelerates, swells over the first half and falls away; plus a faint low body for the arm.
def('grenade-throw', 2, (R, v) => {
  const L = 0.46, x = noise(L, R), y = buf(L), blocks = 30, bl = Math.floor(L * SR / blocks);
  const f0 = 650 + v * 120, f1 = 2700 - v * 350;
  for (let b = 0; b < blocks; b++) {
    const f = f0 + (f1 - f0) * Math.pow(b / (blocks - 1), 0.8);
    const seg = bp(x.subarray(Math.max(0, b * bl - 256), (b + 1) * bl), f, 1.1);
    for (let i = 0; i < bl; i++) { const si = seg.length - bl + i; if (si >= 0) y[b * bl + i] = seg[si]; }
  }
  for (let i = 0; i < y.length; i++) { const t = i / y.length; y[i] *= t < 0.45 ? Math.pow(t / 0.45, 1.5) : Math.pow(1 - (t - 0.45) / 0.55, 1.8); }
  const body = env(bp(noise(L, R), 320, 0.8), 0.06, 0.18); mixInto(y, body, 0.02, 0.35);
  return finish(lp(y, 6500, 0.6), -3, 0.06);
});
// v052-dud: the old sourced dud was a quiet thunk. A dud has to read as "that did not go off": a sharp metallic CLINK (inharmonic partials of a struck
// steel case, bright, ~0.3 s ring) on a short dull thunk, then a smaller tink as the round skips (0.11-0.14 s later).
def('grenade40-dud', 2, (R, v) => {
  const L = 0.62, y = buf(L), k = 1 + v * 0.07;
  mixInto(y, env(tone(0.18, 150 - v * 20, 70), 0.001, 0.07), 0, 0.8);                          // dull thunk of the body
  mixInto(y, env(hp(noise(0.02, R), 2800), 0.0001, 0.007), 0, 0.7);                            // impact tick
  for (const [f, g, d] of [[1210, 0.55, 0.30], [2260, 0.5, 0.24], [3340, 0.4, 0.18], [4870, 0.3, 0.12], [6930, 0.18, 0.07]]) mixInto(y, env(tone(L, f * k, f * k * 0.997), 0.0002, d), 0.001, g);   // the clink
  const t2 = 0.11 + v * 0.03;
  mixInto(y, env(hp(noise(0.015, R), 3500), 0.0001, 0.006), t2, 0.3);
  for (const [f, g, d] of [[1830 * k, 0.35, 0.16], [3780 * k, 0.25, 0.1], [5600 * k, 0.15, 0.06]]) mixInto(y, env(tone(L, f, f * 0.996), 0.0002, d), t2, g);   // the second, smaller tink
  return finish(y, -3, 0.08);
});
// ---------------------------------------------------------------- v052-gaps: the blade strikes a block
// Steel point meets a surface: a first tick (the point), then the material: wood resonates (band-passed body at a few hundred Hz, short),
// soil swallows it (low-passed thud plus a little grit), stone grinds (a gritty band of noise with granular flutter as the point skids)
// and metal rings (a few inharmonic partials, much shorter and quieter than the break) over the same scrape.
function grit(len, R, f, q, rate) {   // band noise with random granular amplitude: a point skidding over a rough surface
  const y = bp(noise(len, R), f, q); let g = 0, n = 0;
  for (let i = 0; i < y.length; i++) { if (n-- <= 0) { g = 0.25 + R() * 0.75; n = Math.round(SR / (rate * (0.6 + R() * 0.8))); } y[i] *= g; }
  return y;
}
def('bayonet-wood', 3, (R, v) => {
  const L = 0.3, y = buf(L), k = 1 + (v - 1) * 0.08;
  mixInto(y, env(hp(noise(0.012, R), 2200), 0.0002, 0.005), 0, 0.5);                          // the point
  mixInto(y, env(bp(noise(0.2, R), 420 * k, 3.5), 0.001, 0.06), 0.002, 1.0);                  // hollow body of the board
  mixInto(y, env(bp(noise(0.2, R), 980 * k, 4), 0.001, 0.035), 0.002, 0.5);
  mixInto(y, env(tone(0.15, 190 * k, 120 * k), 0.002, 0.05), 0.002, 0.5);                     // low knock
  mixInto(y, env(grit(0.08, R, 1600 * k, 1.5, 180), 0.004, 0.04), 0.012, 0.25);               // fibres giving way
  return finish(lp(y, 7000), -3, 0.04);
});
def('bayonet-soil', 2, (R, v) => {
  const L = 0.26, y = buf(L);
  mixInto(y, env(lp(noise(0.2, R), 320 + v * 60, 0.9), 0.003, 0.07), 0, 1.0);                 // dull thud
  mixInto(y, env(tone(0.12, 95 - v * 10, 60), 0.003, 0.05), 0, 0.5);
  mixInto(y, env(grit(0.1, R, 2400 + v * 400, 0.9, 260), 0.003, 0.045), 0.006, 0.22);          // grit and crumbs
  return finish(y, -3, 0.04);
});
def('bayonet-stone', 3, (R, v) => {
  const L = 0.34, y = buf(L), k = 1 + (v - 1) * 0.1;
  mixInto(y, env(hp(noise(0.01, R), 3500), 0.0001, 0.004), 0, 0.9);                           // tick of the point
  const sc = grit(0.22, R, 3100 * k, 1.6, 140 + v * 30);                                       // the skid
  for (let i = 0; i < sc.length; i++) { const t = i / sc.length; sc[i] *= Math.min(1, t / 0.08) * Math.pow(1 - t, 1.6); }
  mixInto(y, sc, 0.004, 0.75);
  mixInto(y, env(bp(noise(0.12, R), 700 * k, 2), 0.001, 0.035), 0, 0.45);                     // the blow into the rock
  for (const [f, g, d] of [[2650 * k, 0.12, 0.07], [4180 * k, 0.08, 0.05]]) mixInto(y, env(tone(0.25, f, f * 0.996), 0.0002, d), 0.001, g);   // faint ring of the blade
  return finish(lp(y, 9000), -3, 0.05);
});
def('bayonet-metal', 2, (R, v) => {
  const L = 0.45, y = buf(L), k = 1 + v * 0.06;
  mixInto(y, env(hp(noise(0.012, R), 3000), 0.0001, 0.005), 0, 0.8);
  for (const [f, g, d] of [[910 * k, 0.5, 0.16], [1530 * k, 0.45, 0.13], [2470 * k, 0.32, 0.1], [3710 * k, 0.2, 0.07]]) mixInto(y, env(tone(L, f, f * 0.997), 0.0002, d), 0.001, g);   // clank
  const sc = grit(0.16, R, 4200 * k, 2, 200);
  for (let i = 0; i < sc.length; i++) { const t = i / sc.length; sc[i] *= Math.min(1, t / 0.1) * Math.pow(1 - t, 1.4); }
  mixInto(y, sc, 0.01, 0.5);                                                                   // the edge scraping off
  return finish(y, -3, 0.06);
});

const ONLY = process.argv.slice(2);
const EXPL = path.resolve(OUT, '../explosive');
for (const [name, fn] of Object.entries(J)) {
  if (ONLY.length && !ONLY.some((p) => name.startsWith(p))) continue;
  if (name.startsWith('grenade-throw') || name.startsWith('grenade40-dud')) {
    writeOgg(name, fn(), EXPL);
    fs.rmSync(path.resolve(__dirname, '../soundsrc/loudness-orig/explosive', name + '.ogg'), { force: true });   // stale loudness master
  } else writeOgg(name, fn());
}
fs.rmSync(path.join(EXPL, 'grenade-throw.ogg'), { force: true });   // the sourced single file: the wildcard grenade-throw* now picks a variant
fs.rmSync(path.resolve(__dirname, '../soundsrc/loudness-orig/explosive/grenade-throw.ogg'), { force: true });
