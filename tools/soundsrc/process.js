// Modern Arsenal sound processor. Usage: node process.js [filter-substring] [--docs]
// Builds every output in recipes.js from the downloaded source files (see fetch.sh / sources.js):
// decode (ffmpeg) -> per-layer pitch/EQ/trim -> mix -> trim leading silence -> fade -> saturate -> normalize
// -> mono 44.1 kHz Ogg Vorbis q5. Downloaded files are only ever passed to ffmpeg as arguments.
'use strict';
const fs = require('fs'), path = require('path'), os = require('os');
const { execFileSync } = require('child_process');
const { S, LIC } = require('./sources');
const { R } = require('./recipes');
const SR = 44100;
const OUT = path.resolve(__dirname, '../../ModernArsenal/assets/modernarsenal/sounds');
const TMP = fs.mkdtempSync(path.join(os.tmpdir(), 'masrc-'));

function decodeLayer(l) {
  const src = S[l.s]; if (!src) throw new Error('unknown source ' + l.s);
  if (!fs.existsSync(src.file)) throw new Error('missing file ' + src.file);
  const f = ['aresample=' + SR];
  if (l.r && l.r !== 1) f.push(`asetrate=${Math.round(SR * l.r)}`, 'aresample=' + SR);
  if (l.hp) f.push(`highpass=f=${l.hp}`);
  if (l.lp) f.push(`lowpass=f=${l.lp}`);
  if (l.eq) f.push(l.eq);
  // -ss/-t apply to the source (before rate change); length is divided by rate in the output, so read d as source seconds
  const args = ['-v', 'error', '-ss', String(l.t || 0), '-t', String(l.d || 3), '-i', src.file, '-af', f.join(','), '-ac', '1', '-ar', String(SR), '-f', 'f32le', '-'];
  const b = execFileSync('ffmpeg', args, { maxBuffer: 1 << 28 });
  return new Float32Array(b.buffer.slice(b.byteOffset, b.byteOffset + b.length));
}
const peakOf = x => { let p = 0; for (let i = 0; i < x.length; i++) { const a = Math.abs(x[i]); if (a > p) p = a; } return p; };

function render(rc) {
  const parts = rc.layers.map(l => {
    let x = decodeLayer(l);
    if (l.n !== false) { const p = peakOf(x) || 1; for (let i = 0; i < x.length; i++) x[i] /= p; }
    const g = l.g === undefined ? 1 : l.g; if (g !== 1) for (let i = 0; i < x.length; i++) x[i] *= g;
    return { x, off: Math.round((l.at || 0) * SR) };
  });
  let len = 0; for (const p of parts) len = Math.max(len, p.off + p.x.length);
  let m = new Float32Array(len);
  for (const p of parts) for (let i = 0; i < p.x.length; i++) m[p.off + i] += p.x[i];
  if (rc.eq) m = filterThrough(m, rc.eq);
  // trim leading silence: first sample above 8% of peak, keep 2 ms before it
  if (!rc.noTrim) {
    const pk = peakOf(m); let s = 0; while (s < m.length && Math.abs(m[s]) < (rc.thr || 0.08) * pk) s++;
    s = Math.max(0, s - Math.round(0.002 * SR)); m = m.slice(s);
  }
  if (rc.max && m.length > rc.max * SR) m = m.slice(0, Math.round(rc.max * SR));
  if (rc.loop) { // equal-power crossfade tail->head for a seamless loop
    const n = Math.round(rc.loop * SR), L = m.length, o = new Float32Array(L - n);
    for (let i = 0; i < o.length; i++) o[i] = m[i];
    for (let i = 0; i < n; i++) { const a = i / n; o[i] = m[i] * Math.sin(a * Math.PI / 2) + m[L - n + i] * Math.cos(a * Math.PI / 2); }
    m = o;
  } else {
    const nf = Math.min(m.length, Math.round((rc.fade || 0.1) * SR));
    for (let i = 0; i < nf; i++) { const a = i / nf; m[m.length - nf + i] *= 0.5 * (1 + Math.cos(Math.PI * a)); }
  }
  // soft saturation (adds body, tames the transient spike), then peak normalize
  if (rc.sat) { const pk = peakOf(m) || 1, k = rc.sat, d = Math.tanh(k); for (let i = 0; i < m.length; i++) m[i] = Math.tanh(k * m[i] / pk) / d; }
  const pk = peakOf(m) || 1, gain = Math.pow(10, rc.peak / 20) / pk;
  for (let i = 0; i < m.length; i++) m[i] *= gain;
  return m;
}
function filterThrough(x, af) {
  const inp = path.join(TMP, 'f_in.raw');
  fs.writeFileSync(inp, Buffer.from(x.buffer, x.byteOffset, x.byteLength));
  const b = execFileSync('ffmpeg', ['-v', 'error', '-f', 'f32le', '-ar', String(SR), '-ac', '1', '-i', inp, '-af', af, '-f', 'f32le', '-'], { maxBuffer: 1 << 28 });
  return new Float32Array(b.buffer.slice(b.byteOffset, b.byteOffset + b.length));
}
function writeWav(file, x) {
  const n = x.length, b = Buffer.alloc(44 + n * 2);
  b.write('RIFF', 0); b.writeUInt32LE(36 + n * 2, 4); b.write('WAVEfmt ', 8); b.writeUInt32LE(16, 16); b.writeUInt16LE(1, 20); b.writeUInt16LE(1, 22);
  b.writeUInt32LE(SR, 24); b.writeUInt32LE(SR * 2, 28); b.writeUInt16LE(2, 32); b.writeUInt16LE(16, 34); b.write('data', 36); b.writeUInt32LE(n * 2, 40);
  for (let i = 0; i < n; i++) b.writeInt16LE(Math.max(-32768, Math.min(32767, Math.round(x[i] * 32767))), 44 + i * 2);
  fs.writeFileSync(file, b);
}

function main() {
  const filt = process.argv.slice(2).find(a => !a.startsWith('--'));
  let n = 0;
  for (const rc of R) {
    if (filt && !rc.out.includes(filt)) continue;
    const wav = path.join(TMP, 'o.wav'), out = path.join(OUT, rc.out + '.ogg');
    writeWav(wav, render(rc));
    fs.mkdirSync(path.dirname(out), { recursive: true });
    execFileSync('ffmpeg', ['-v', 'error', '-y', '-i', wav, '-ac', '1', '-ar', String(SR), '-fflags', '+bitexact', '-flags:a', '+bitexact', '-c:a', 'libvorbis', '-q:a', '5', out]);
    n++; console.log('built', rc.out);
  }
  console.log(n + ' files');
  if (process.argv.includes('--docs')) require('./docs').write(R, S, LIC, OUT);
}
main();
