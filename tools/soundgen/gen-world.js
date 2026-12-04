// v052-world: builds the sounds of "the world reacts". Pure Node + ffmpeg, deterministic (bitexact encodes).
//   world/echo-pistol, echo-rifle, echo-heavy   the terrain echo of a shot: the mod's own gunshot masters, hard low-passed (a reflection off
//                          rock or trees keeps only the low end), with a short tail; played by WorldFx/TerrainEchoes.cs at the surface's direction
// The echoes are DERIVED from the pristine masters of our own CC0 gunshots (tools/soundsrc/loudness-orig/, the same sources as the distant
// shots: see tools/soundsrc/credits-extra.md). (v052-trim, 2026-12-03: the bird flush sounds were removed with the bird flush.)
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
