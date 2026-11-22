// Synthesizes the two small UI feedback sounds (no third-party material): weapon/headshot.ogg (bright "ding") and
// weapon/killconfirm.ogg (short low-mid double tick). Pure Node + ffmpeg. Usage: node tools/soundgen/gen-feedback.js
'use strict';
const fs = require('fs'), path = require('path'), os = require('os');
const { execFileSync } = require('child_process');
const SR = 44100;
const OUT = path.resolve(__dirname, '../../ModernArsenal/assets/modernarsenal/sounds/weapon');
const TMP = fs.mkdtempSync(path.join(os.tmpdir(), 'mafb-'));

function tone(len, parts) { // parts: [freq, amp, decaySec, startSec]
  const y = new Float32Array(Math.round(len * SR));
  for (const [f, a, d, s = 0] of parts) {
    const o = Math.round(s * SR);
    for (let i = 0; o + i < y.length; i++) {
      const t = i / SR;
      y[o + i] += Math.sin(2 * Math.PI * f * t) * a * Math.exp(-t / d * 4.6) * Math.min(1, i / (0.0015 * SR));
    }
  }
  return y;
}
function finish(x, peakDb) { // normalize + short fade-out
  let pk = 0; for (const v of x) pk = Math.max(pk, Math.abs(v));
  const g = Math.pow(10, peakDb / 20) / (pk || 1), fade = Math.round(0.02 * SR);
  for (let i = 0; i < x.length; i++) { x[i] *= g; const r = x.length - i; if (r < fade) x[i] *= r / fade; }
  return x;
}
function wav(x) {
  const b = Buffer.alloc(44 + x.length * 2);
  b.write('RIFF', 0); b.writeUInt32LE(36 + x.length * 2, 4); b.write('WAVEfmt ', 8); b.writeUInt32LE(16, 16); b.writeUInt16LE(1, 20); b.writeUInt16LE(1, 22);
  b.writeUInt32LE(SR, 24); b.writeUInt32LE(SR * 2, 28); b.writeUInt16LE(2, 32); b.writeUInt16LE(16, 34); b.write('data', 36); b.writeUInt32LE(x.length * 2, 40);
  for (let i = 0; i < x.length; i++) b.writeInt16LE(Math.round(Math.max(-1, Math.min(1, x[i])) * 32767), 44 + i * 2);
  return b;
}
const jobs = {
  headshot: finish(tone(0.32, [[2637, 1, 0.12], [3951, 0.45, 0.08], [5274, 0.2, 0.05]]), -8),
  killconfirm: finish(tone(0.22, [[880, 1, 0.05, 0], [1318, 0.5, 0.04, 0], [660, 1, 0.09, 0.07], [990, 0.5, 0.07, 0.07]]), -8),
};
for (const [name, x] of Object.entries(jobs)) {
  const wp = path.join(TMP, name + '.wav');
  fs.writeFileSync(wp, wav(x));
  execFileSync('ffmpeg', ['-y', '-loglevel', 'error', '-i', wp, '-ac', '1', '-fflags', '+bitexact', '-flags:a', '+bitexact', '-c:a', 'libvorbis', '-q:a', '5', path.join(OUT, name + '.ogg')]);
  console.log(name + '.ogg ' + (x.length / SR).toFixed(2) + 's');
}
fs.rmSync(TMP, { recursive: true, force: true });
