// Analysis helper: node onsets.js <file> [thresholdDb]  -> prints duration, peak, and transient onset times.
// Only ever passes the path to ffmpeg as an argument (downloaded files are untrusted).
'use strict';
const { execFileSync } = require('child_process');
function decode(file) {
  const b = execFileSync('ffmpeg', ['-v', 'error', '-i', file, '-ac', '1', '-ar', '44100', '-f', 'f32le', '-'], { maxBuffer: 1 << 29 });
  return new Float32Array(b.buffer, b.byteOffset, b.length >> 2);
}
if (require.main === module) {
  const f = process.argv[2], thr = +(process.argv[3] || 14);
  const x = decode(f), SR = 44100, W = 220; // 5ms windows
  let pk = 0; for (const v of x) pk = Math.max(pk, Math.abs(v));
  const env = []; for (let i = 0; i + W <= x.length; i += W) { let m = 0; for (let j = i; j < i + W; j++) m = Math.max(m, Math.abs(x[j])); env.push(m); }
  const out = []; let last = -1e9;
  for (let k = 4; k < env.length; k++) {
    const prev = Math.max(1e-5, Math.max(env[k - 1], env[k - 2], env[k - 3], env[k - 4]) );
    const db = 20 * Math.log10(env[k] / prev), lvl = 20 * Math.log10(env[k] / pk + 1e-9);
    if (db > thr && lvl > -30 && k * W / SR - last > 0.08) { out.push((k * W / SR).toFixed(3) + '(' + lvl.toFixed(0) + 'dB)'); last = k * W / SR; }
  }
  console.log(f.split(/[\/]/).pop(), 'dur', (x.length / SR).toFixed(2), 'peak', (20 * Math.log10(pk)).toFixed(1), 'onsets', out.join(' '));
}
module.exports = { decode };
