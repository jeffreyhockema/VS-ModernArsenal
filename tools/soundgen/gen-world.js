// v052-world: builds the sounds of "the world reacts". Pure Node + ffmpeg, deterministic (seeded noise, bitexact encodes).
//   world/bird-flush1..2   a flock leaving a canopy: overlapping trains of wing claps (band-limited noise bursts at 8-13 Hz) over a leaf rustle
//   world/bird-alarm1..2   alarm calls: 1 = three or four harsh falling caws (sawtooth through two formants), 2 = a run of rising chirps
//   world/echo-pistol, echo-rifle, echo-heavy   the terrain echo of a shot: the mod's own gunshot masters, hard low-passed (a reflection off
//                          rock or trees keeps only the low end), with a short tail; played by WorldFx/TerrainEchoes.cs at the surface's direction
// The bird sounds are synthesized (no third-party material). The echoes are DERIVED from the pristine masters of our own CC0 gunshots
// (tools/soundsrc/loudness-orig/, the same sources as the distant shots: see tools/soundsrc/credits-extra.md).
// After running: node tools/soundsrc/loudness.js --apply --filter world
// Usage: node tools/soundgen/gen-world.js
'use strict';
const fs = require('fs'), path = require('path'), os = require('os');
const { execFileSync } = require('child_process');
const SR = 44100;
const SND = path.resolve(__dirname, '../../ModernArsenal/assets/modernarsenal/sounds');
const ORIG = path.resolve(__dirname, '../soundsrc/loudness-orig');
const TMP = fs.mkdtempSync(path.join(os.tmpdir(), 'maworld-'));
const FFMPEG_PINNED = 'C:/ProgramData/miniconda3/Library/bin/ffmpeg.exe';
const FFMPEG = process.env.MA_FFMPEG || (fs.existsSync(FFMPEG_PINNED) ? FFMPEG_PINNED : 'ffmpeg');

// ---- helpers
function rng(seed) { let a = seed >>> 0; return () => { a = (a + 0x6D2B79F5) >>> 0; let t = a; t = Math.imul(t ^ (t >>> 15), t | 1); t ^= t + Math.imul(t ^ (t >>> 7), t | 61); return ((t ^ (t >>> 14)) >>> 0) / 4294967296; }; }
// RBJ band-pass (constant 0 dB peak gain) as a stateful function
function bandpass(fc, q) {
  const w = 2 * Math.PI * fc / SR, al = Math.sin(w) / (2 * q), cw = Math.cos(w);
  const b0 = al, b2 = -al, a0 = 1 + al, a1 = -2 * cw, a2 = 1 - al;
  let x1 = 0, x2 = 0, y1 = 0, y2 = 0;
  return (x) => { const y = (b0 * x + b2 * x2 - a1 * y1 - a2 * y2) / a0; x2 = x1; x1 = x; y2 = y1; y1 = y; return y; };
}
function wav(x) {
  const n = x.length, b = Buffer.alloc(44 + n * 2);
  b.write('RIFF', 0); b.writeUInt32LE(36 + n * 2, 4); b.write('WAVEfmt ', 8); b.writeUInt32LE(16, 16); b.writeUInt16LE(1, 20); b.writeUInt16LE(1, 22);
  b.writeUInt32LE(SR, 24); b.writeUInt32LE(SR * 2, 28); b.writeUInt16LE(2, 32); b.writeUInt16LE(16, 34); b.write('data', 36); b.writeUInt32LE(n * 2, 40);
  for (let i = 0; i < n; i++) b.writeInt16LE(Math.max(-32768, Math.min(32767, Math.round(x[i] * 32767))), 44 + i * 2);
  return b;
}
function finish(x, fade, peakDb, attack) {
  let pk = 0; for (const v of x) pk = Math.max(pk, Math.abs(v));
  const g = Math.pow(10, peakDb / 20) / (pk || 1), nf = Math.min(x.length, Math.round(fade * SR)), na = Math.round((attack || 0.004) * SR);
  for (let i = 0; i < x.length; i++) {
    let m = g;
    if (i < na) m *= i / na;
    const r = x.length - i; if (r < nf) m *= 0.5 * (1 + Math.cos(Math.PI * (1 - r / nf)));
    x[i] *= m;
  }
  return x;
}
function encode(x, rel) {
  const wp = path.join(TMP, 'o.wav'), out = path.join(SND, rel + '.ogg');
  fs.writeFileSync(wp, wav(x));
  fs.mkdirSync(path.dirname(out), { recursive: true });
  execFileSync(FFMPEG, ['-y', '-v', 'error', '-i', wp, '-ac', '1', '-ar', String(SR), '-fflags', '+bitexact', '-flags:a', '+bitexact', '-c:a', 'libvorbis', '-q:a', '5', out]);
  fs.rmSync(path.join(ORIG, rel + '.ogg'), { force: true });   // the loudness pass starts from pristine copies: a stale one would shadow this rebuild
  console.log(rel + '.ogg ' + (x.length / SR).toFixed(2) + 's');
}

// ---- bird flush: a flock taking off
function birdFlush(seed, birds, len) {
  const r = rng(seed), x = new Float32Array(Math.round(len * SR));
  for (let b = 0; b < birds; b++) {
    const t0 = 0.02 + r() * 0.3, rate = 8 + r() * 5, dur = 0.55 + r() * 0.55, amp = 0.5 + r() * 0.5, fc = 900 + r() * 1400;
    const bp = bandpass(fc, 0.8), bp2 = bandpass(fc * 2.1, 1.2);
    const flaps = Math.floor(dur * rate);
    for (let k = 0; k < flaps; k++) {
      const tk = t0 + k / rate + (r() - 0.5) * 0.012, bl = Math.round((0.022 + r() * 0.012) * SR), s0 = Math.round(tk * SR);
      const a = amp * Math.exp(-(k / rate) / 0.75) * (0.55 + 0.45 * r());
      for (let i = 0; i < bl && s0 + i < x.length; i++) {
        const env = Math.pow(Math.sin(Math.PI * i / bl), 2);
        const n = r() * 2 - 1;
        x[s0 + i] += a * env * (bp(n) + 0.4 * bp2(n));
      }
    }
  }
  // leaf rustle: a short band of noise as the branches whip back
  const rb = bandpass(4200, 0.6), rr = rng(seed + 99);
  for (let i = 0; i < x.length; i++) { const t = i / SR; x[i] += 0.22 * rb(rr() * 2 - 1) * Math.min(1, t / 0.02) * Math.exp(-t * 3.2); }
  return finish(x, 0.3, -3);
}

// ---- alarm call 1: harsh falling caws
function caws(seed, count) {
  const r = rng(seed), len = 0.1 + count * 0.3 + 0.3, x = new Float32Array(Math.round(len * SR));
  for (let c = 0; c < count; c++) {
    const t0 = 0.06 + c * (0.27 + r() * 0.06), dur = 0.15 + r() * 0.05, f0 = 480 + r() * 160, f1 = f0 * (0.62 + r() * 0.12);
    const f1b = bandpass(950 + r() * 150, 4), f2b = bandpass(1900 + r() * 400, 5), nb = bandpass(2600, 1.5);
    const s0 = Math.round(t0 * SR), n = Math.round(dur * SR);
    let ph = 0;
    for (let i = 0; i < n && s0 + i < x.length; i++) {
      const u = i / n, f = f0 + (f1 - f0) * u + 18 * Math.sin(2 * Math.PI * 38 * (i / SR));   // a harsh flutter on the pitch
      ph += f / SR; const saw = 2 * (ph - Math.floor(ph)) - 1;
      const src = saw + 0.25 * (r() * 2 - 1);
      const env = Math.min(1, i / (0.012 * SR)) * Math.min(1, (n - i) / (0.06 * SR)) * (0.75 + 0.25 * Math.sin(Math.PI * u));
      x[s0 + i] += env * (1.1 * f1b(src) + 0.8 * f2b(src) + 0.12 * nb(src));
    }
  }
  return finish(x, 0.25, -3);
}

// ---- alarm call 2: a run of rising chirps
function chirps(seed, count) {
  const r = rng(seed), len = 0.15 + count * 0.095 + 0.35, x = new Float32Array(Math.round(len * SR));
  for (let c = 0; c < count; c++) {
    const t0 = 0.05 + c * (0.085 + r() * 0.025), dur = 0.055 + r() * 0.02, f0 = 2300 + r() * 500, f1 = f0 + 900 + r() * 600, amp = 0.55 + 0.45 * Math.sin(Math.PI * (c + 0.5) / count) * (0.7 + 0.3 * r());
    const s0 = Math.round(t0 * SR), n = Math.round(dur * SR);
    let ph = 0;
    for (let i = 0; i < n && s0 + i < x.length; i++) {
      const u = i / n, f = f0 + (f1 - f0) * u * u;
      ph += f / SR;
      const env = Math.pow(Math.sin(Math.PI * u), 0.8);
      x[s0 + i] += amp * env * (Math.sin(2 * Math.PI * ph) + 0.35 * Math.sin(4 * Math.PI * ph + 0.7));
    }
  }
  return finish(x, 0.2, -3);
}

encode(birdFlush(7001, 6, 1.7), 'world/bird-flush1');
encode(birdFlush(7002, 8, 1.9), 'world/bird-flush2');
encode(caws(7101, 3), 'world/bird-alarm1');
encode(chirps(7102, 7), 'world/bird-alarm2');

// ---- echoes: [output, master, ffmpeg filter chain, seconds, fade]
function decode(file, filter, seconds) {
  const b = execFileSync(FFMPEG, ['-v', 'error', '-i', file, '-af', 'apad=whole_dur=5,' + filter, '-t', String(seconds), '-ac', '1', '-ar', String(SR), '-f', 'f32le', '-'], { maxBuffer: 1 << 27 });
  return new Float32Array(b.buffer.slice(b.byteOffset, b.byteOffset + b.length));
}
const ECHOES = [
  ['world/echo-pistol', 'weapon/m1911-fire1', 'asetrate=40000,aresample=44100,highpass=f=80,lowpass=f=650,lowpass=f=650,aecho=0.6:0.5:70|160:0.25|0.12', 1.2, 0.5],
  ['world/echo-rifle', 'weapon/m4a1-fire1', 'asetrate=41000,aresample=44100,highpass=f=60,lowpass=f=850,lowpass=f=850,aecho=0.7:0.6:90|210|380:0.35|0.25|0.12', 2.0, 0.8],
  ['world/echo-heavy', 'weapon/barrett-fire1', 'asetrate=36000,aresample=44100,highpass=f=35,lowpass=f=380,lowpass=f=380,bass=g=4:f=80,aecho=0.8:0.7:140|330|620:0.4|0.3|0.18', 2.8, 1.1],
];
for (const [out, master, af, sec, fade] of ECHOES) {
  let src = path.join(ORIG, master + '.ogg');
  if (!fs.existsSync(src)) src = path.join(SND, master + '.ogg');
  if (!fs.existsSync(src)) throw new Error('missing master ' + master);
  encode(finish(decode(src, af, sec), fade, -1, 0.02), out);   // a reflection has no sharp front: 20 ms attack
}
fs.rmSync(TMP, { recursive: true, force: true });
