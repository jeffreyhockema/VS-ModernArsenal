// v06-audio: builds the sounds of "hearing and sound" (docs/handbook page 26). Pure Node + ffmpeg, deterministic (bitexact encodes).
//   weapon/distant-pistol1..2  dull pop of a far pistol / SMG shot
//   weapon/distant-rifle1..2   rolling crack of a far rifle / shotgun / LMG shot
//   weapon/distant-heavy1..2   deep boom of a far Barrett / RPG shot
// v06g-gunpack: the class of a gun is picked in C# (Audio/GunAcoustics.ClassOf): marlin39a (.22 LR), sw27 (pistol) and thompson (smg) use distant-pistol; marlin336,
//   model70, garand, bar and win21 use distant-rifle; nothing new needs distant-heavy. No new distant file is needed.
//   weapon/ear-ring            short, quiet tinnitus tone for the first loud shots in an enclosed space (synthesized)
// The distant variants are DERIVED from the pristine masters of our own CC0 gunshots (tools/soundsrc/loudness-orig/, built by
// tools/soundsrc/process.js from the Free Firearm Sound Library, rubberduck and NenadSimic, all CC0): sound that travels far loses its
// highs (air absorption and ground attenuation) and arrives as a smeared train of echoes from terrain and trees. No new third-party
// material, so the credits are the sources of the masters (see credits-extra.md).
// After running: node tools/soundsrc/loudness.js --apply --filter distant   (levels the distant class; ear-ring is left as authored).
// Usage: node tools/soundgen/gen-hearing.js
'use strict';
const fs = require('fs'), path = require('path'), os = require('os');
const { execFileSync } = require('child_process');
const SR = 44100;
const SND = path.resolve(__dirname, '../../ModernArsenal/assets/modernarsenal/sounds');
const ORIG = path.resolve(__dirname, '../soundsrc/loudness-orig');
const TMP = fs.mkdtempSync(path.join(os.tmpdir(), 'mahear-'));

// [output, master (relative to loudness-orig), ffmpeg filter chain, seconds, fade-out seconds, peak dBFS]
const DISTANT = [
  // pistol: only the low "thump" survives; two short room-less echoes
  ['weapon/distant-pistol1', 'weapon/m1911-fire1', 'highpass=f=60,lowpass=f=800,lowpass=f=1000,aecho=0.7:0.6:80|190|360:0.35|0.22|0.12', 1.3, 0.5],
  ['weapon/distant-pistol2', 'weapon/m9-fire1', 'asetrate=40000,aresample=44100,highpass=f=60,lowpass=f=900,lowpass=f=1100,aecho=0.7:0.6:70|170|330:0.35|0.22|0.12', 1.2, 0.5],
  // rifle: the crack is gone, what is left is a boom followed by a rolling train of reflections
  ['weapon/distant-rifle1', 'weapon/m4a1-fire1', 'highpass=f=50,lowpass=f=1200,lowpass=f=1500,aecho=0.8:0.7:110|260|470|760|1100:0.5|0.4|0.32|0.22|0.14', 2.6, 1.0],
  ['weapon/distant-rifle2', 'weapon/ak47-fire2', 'asetrate=41000,aresample=44100,highpass=f=50,lowpass=f=1100,lowpass=f=1400,aecho=0.8:0.7:130|300|520|820|1200:0.5|0.4|0.3|0.2|0.12', 2.6, 1.0],
  // heavy: sub-heavy boom with a long roll
  ['weapon/distant-heavy1', 'weapon/barrett-fire1', 'asetrate=38000,aresample=44100,highpass=f=35,lowpass=f=450,lowpass=f=600,bass=g=5:f=80,aecho=0.8:0.75:180|450|850|1400|2000:0.55|0.45|0.35|0.25|0.15', 3.6, 1.4],
  ['weapon/distant-heavy2', 'weapon/rpg7-fire1', 'highpass=f=35,lowpass=f=420,lowpass=f=560,bass=g=5:f=80,aecho=0.8:0.75:160|420|800|1300|1900:0.55|0.45|0.35|0.25|0.15', 3.6, 1.4],
];

function decode(file, filter, seconds) {
  const b = execFileSync('ffmpeg', ['-v', 'error', '-i', file, '-af', 'apad=whole_dur=5,' + filter, '-t', String(seconds), '-ac', '1', '-ar', String(SR), '-f', 'f32le', '-'], { maxBuffer: 1 << 27 });
  return new Float32Array(b.buffer.slice(b.byteOffset, b.byteOffset + b.length));
}
function wav(x) {
  const n = x.length, b = Buffer.alloc(44 + n * 2);
  b.write('RIFF', 0); b.writeUInt32LE(36 + n * 2, 4); b.write('WAVEfmt ', 8); b.writeUInt32LE(16, 16); b.writeUInt16LE(1, 20); b.writeUInt16LE(1, 22);
  b.writeUInt32LE(SR, 24); b.writeUInt32LE(SR * 2, 28); b.writeUInt16LE(2, 32); b.writeUInt16LE(16, 34); b.write('data', 36); b.writeUInt32LE(n * 2, 40);
  for (let i = 0; i < n; i++) b.writeInt16LE(Math.max(-32768, Math.min(32767, Math.round(x[i] * 32767))), 44 + i * 2);
  return b;
}
function finish(x, fade, peakDb) {
  let pk = 0; for (const v of x) pk = Math.max(pk, Math.abs(v));
  const g = Math.pow(10, peakDb / 20) / (pk || 1), nf = Math.min(x.length, Math.round(fade * SR));
  const attack = Math.round(0.012 * SR);   // no click, and the far shot has no sharp front
  for (let i = 0; i < x.length; i++) {
    let m = g;
    if (i < attack) m *= i / attack;
    const r = x.length - i; if (r < nf) m *= 0.5 * (1 + Math.cos(Math.PI * (1 - r / nf)));
    x[i] *= m;
  }
  return x;
}
function encode(x, rel) {
  const wp = path.join(TMP, 'o.wav'), out = path.join(SND, rel + '.ogg');
  fs.writeFileSync(wp, wav(x));
  fs.mkdirSync(path.dirname(out), { recursive: true });
  execFileSync('ffmpeg', ['-y', '-v', 'error', '-i', wp, '-ac', '1', '-ar', String(SR), '-fflags', '+bitexact', '-flags:a', '+bitexact', '-c:a', 'libvorbis', '-q:a', '5', out]);
  // the loudness pass starts from pristine copies: a stale one would shadow this rebuild
  fs.rmSync(path.join(ORIG, rel + '.ogg'), { force: true });
  console.log(rel + '.ogg ' + (x.length / SR).toFixed(2) + 's');
}

for (const [out, master, af, sec, fade] of DISTANT) {
  // pristine master (loudness-orig); right after process.js rebuilt the masters it was dropped and the shipped file IS the master
  let src = path.join(ORIG, master + '.ogg');
  if (!fs.existsSync(src)) src = path.join(SND, master + '.ogg');
  if (!fs.existsSync(src)) throw new Error('missing master ' + master);
  encode(finish(decode(src, af, sec), fade, -1), out);
}

// ---- ear ring: two close partials beating slowly plus a weak third, soft attack, exponential tail (about 1.6 s, peak -14 dBFS; the
// flashbang tinnitus is 3.2 s at -12 dBFS and stays separate)
{
  const len = 1.6, x = new Float32Array(Math.round(len * SR));
  const parts = [[3150, 1.0, 0], [3190, 0.7, 0.9], [4800, 0.25, 0.4], [6200, 0.12, 1.3]];
  for (let i = 0; i < x.length; i++) {
    const t = i / SR;
    const env = Math.min(1, t / 0.03) * Math.exp(-t * 2.4) * (1 + 0.12 * Math.sin(2 * Math.PI * 5.5 * t));
    let s = 0;
    for (const [f, a, ph] of parts) s += a * Math.sin(2 * Math.PI * f * t + ph);
    x[i] = s * env;
  }
  encode(finish(x, 0.25, -14), 'weapon/ear-ring');
}
fs.rmSync(TMP, { recursive: true, force: true });
