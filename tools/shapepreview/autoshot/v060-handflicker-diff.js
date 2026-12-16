// v060-handflicker: flicker map of AutoShot sequences (the "seq" frames <name>_sNN.png of v060-handflicker-shots.js).
// A pixel "toggles" in frame i when it differs from both neighbours (i-1, i+1) by more than --thr while the neighbours agree with each
// other (A -> B -> A): what z-fighting does while the arms sway slowly; plain motion changes a pixel once and does not come back.
// Per sequence: the toggle count over the whole frame and inside --roi, a heat map (frame 0 darkened, toggles red) and a 4x crop
// of the ROI from frames 0..3 next to the toggle map.
//   node v060-handflicker-diff.js <shotsDir> <outDir> [--thr 24] [--roi x,y,w,h] [--filter regex]
'use strict';
const fs = require('fs'), path = require('path');
const E = require('../vsemu.js');
const args = process.argv.slice(2);
const val = (k, d) => { const i = args.indexOf(k); if (i < 0) return d; const v = args[i + 1]; args.splice(i, 2); return v; };
const thr = +val('--thr', 24), roiArg = val('--roi', null), filter = val('--filter', null);
const [dir, outDir] = args;
if (!dir || !outDir) { console.error('usage: v060-handflicker-diff.js <shotsDir> <outDir> [--thr 24] [--roi x,y,w,h] [--filter regex]'); process.exit(2); }
fs.mkdirSync(outDir, { recursive: true });
const groups = {};
for (const f of fs.readdirSync(dir)) { const m = /^(.*)_s(\d\d)\.png$/.exec(f); if (m && (!filter || new RegExp(filter).test(m[1]))) (groups[m[1]] = groups[m[1]] || []).push(f); }
const load = f => E.decodePng(fs.readFileSync(path.join(dir, f)));
const dif = (a, b, o) => Math.max(Math.abs(a.data[o] - b.data[o]), Math.abs(a.data[o + 1] - b.data[o + 1]), Math.abs(a.data[o + 2] - b.data[o + 2]));
const results = {};
for (const [name, files] of Object.entries(groups).sort()) {
  files.sort();
  const fr = files.map(load), { w, h } = fr[0];
  const roi = roiArg ? roiArg.split(',').map(Number) : null;
  const cnt = new Uint16Array(w * h);
  let all = 0, inRoi = 0;
  for (let i = 1; i + 1 < fr.length; i++)
    for (let p = 0; p < w * h; p++) {
      const o = p * 4;
      if (dif(fr[i], fr[i - 1], o) > thr && dif(fr[i], fr[i + 1], o) > thr && dif(fr[i - 1], fr[i + 1], o) <= thr / 2) {
        cnt[p]++; all++;
        if (roi) { const x = p % w, y = (p / w) | 0; if (x >= roi[0] && y >= roi[1] && x < roi[0] + roi[2] && y < roi[1] + roi[3]) inRoi++; }
      }
    }
  // heat map
  const hm = { w, h, data: Buffer.alloc(w * h * 4) };
  for (let p = 0; p < w * h; p++) {
    const o = p * 4;
    if (cnt[p]) { hm.data[o] = 255; hm.data[o + 1] = 0; hm.data[o + 2] = 0; }
    else { hm.data[o] = fr[0].data[o] * 0.45; hm.data[o + 1] = fr[0].data[o + 1] * 0.45; hm.data[o + 2] = fr[0].data[o + 2] * 0.45; }
    hm.data[o + 3] = 255;
  }
  if (roi) for (let x = roi[0]; x < roi[0] + roi[2]; x++) for (const y of [roi[1], roi[1] + roi[3] - 1]) { const o = (y * w + x) * 4; hm.data[o + 1] = 255; }
  fs.writeFileSync(path.join(outDir, name + '_toggles.png'), E.encodePng(hm));
  if (roi) {   // 4x crops: frames 0..3 and the toggle map, side by side
    const k = 4, cw = roi[2] * k, ch = roi[3] * k, n = Math.min(4, fr.length), sheet = { w: (n + 1) * (cw + 4), h: ch, data: Buffer.alloc((n + 1) * (cw + 4) * ch * 4, 30) };
    const blit = (img, slot) => { for (let y = 0; y < ch; y++) for (let x = 0; x < cw; x++) { const s = ((roi[1] + ((y / k) | 0)) * w + roi[0] + ((x / k) | 0)) * 4, d = (y * sheet.w + slot * (cw + 4) + x) * 4; img.data.copy(sheet.data, d, s, s + 4); } };
    for (let i = 0; i < n; i++) blit(fr[i], i);
    blit(hm, n);
    fs.writeFileSync(path.join(outDir, name + '_roi.png'), E.encodePng(sheet));
  }
  results[name] = { frames: fr.length, toggles: all, roi: roi ? inRoi : undefined };
  console.log(name.padEnd(40), 'frames', fr.length, ' toggle px', all, roi ? ' in roi ' + inRoi : '');
}
fs.writeFileSync(path.join(outDir, 'toggles.json'), JSON.stringify(results, null, 1));
