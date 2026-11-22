#!/usr/bin/env node
/*
 * Turns the picked AutoShot captures into the ModDB gallery: docs/moddb/img/<file>, 1280 px wide progressive JPEGs (quality 88),
 * cropped and graded gently with ffmpeg (slight contrast / saturation, light sharpening, nothing that is not in the game).
 *
 *   node tools/moddb/finish.js [picks.json] [--shots <dir with the run folders>] [--only 03-tracers.jpg,...]
 *
 * picks.json: { "<file>": { "src": "<run>/<capture>.png", "crop": [x, y, w, h], "width": 1280, "height": 360,
 *                            "contrast": 1.05, "saturation": 1.05, "brightness": 0, "gamma": 1, "sharpen": 0.45 } }
 * "crop" is in source pixels (default: the whole frame); "height" forces an exact output height (the hero banner).
 * The progressive encode uses Pillow when a Python with it is found (the miniconda one on this machine); otherwise ffmpeg writes
 * a baseline JPEG and a warning is printed.
 */
'use strict';
const fs = require('fs');
const path = require('path');
const os = require('os');
const { execFileSync } = require('child_process');

const REPO = path.resolve(__dirname, '..', '..');
const argv = process.argv.slice(2);
const opt = k => { const i = argv.indexOf('--' + k); return i >= 0 ? argv[i + 1] : null; };
const picksFile = argv[0] && !argv[0].startsWith('--') ? argv[0] : path.join(__dirname, 'picks.json');
const shotsRoot = opt('shots') || path.join(os.tmpdir(), 'ma-shots', 'out');
const only = opt('only') ? opt('only').split(',') : null;
const OUT = path.join(REPO, 'docs', 'moddb', 'img');
fs.mkdirSync(OUT, { recursive: true });

const PY = ['C:/ProgramData/miniconda3/python.exe'].find(p => fs.existsSync(p));
let warned = false;

const picks = JSON.parse(fs.readFileSync(picksFile, 'utf8'));
for (const [file, p] of Object.entries(picks)) {
  if (file.startsWith('_') || (only && !only.includes(file))) continue;
  const src = path.isAbsolute(p.src) ? p.src : path.join(shotsRoot, p.src);
  if (!fs.existsSync(src)) { console.error('missing ' + src); process.exitCode = 1; continue; }
  const W = p.width || 1280;
  const vf = [];
  if (p.crop) vf.push(`crop=${p.crop[2]}:${p.crop[3]}:${p.crop[0]}:${p.crop[1]}`);
  vf.push(p.height ? `scale=${W}:${p.height}:flags=lanczos` : `scale=${W}:-2:flags=lanczos`);
  vf.push(`eq=contrast=${p.contrast ?? 1.05}:saturation=${p.saturation ?? 1.05}:brightness=${p.brightness ?? 0}:gamma=${p.gamma ?? 1}`);
  if ((p.sharpen ?? 0.45) > 0) vf.push(`unsharp=5:5:${p.sharpen ?? 0.45}:5:5:0`);
  const dst = path.join(OUT, file);
  const tmp = path.join(os.tmpdir(), 'ma-finish-' + process.pid + '.png');
  execFileSync('ffmpeg', ['-y', '-v', 'error', '-i', src, '-vf', vf.join(','), '-frames:v', '1', tmp]);
  let done = false;
  if (PY) {
    try {
      execFileSync(PY, ['-c', 'import sys;from PIL import Image;Image.open(sys.argv[1]).convert("RGB").save(sys.argv[2],"JPEG",quality=int(sys.argv[3]),progressive=True,optimize=True,subsampling=0 if int(sys.argv[3])>=92 else 2)', tmp, dst, String(p.quality || 88)], { cwd: os.tmpdir(), stdio: 'pipe' });
      done = true;
    } catch (e) { /* no Pillow there: fall back to ffmpeg below */ }
  }
  if (!done) {
    if (!warned) { console.warn('WARNING: no Python with Pillow found; writing baseline (not progressive) JPEGs with ffmpeg'); warned = true; }
    execFileSync('ffmpeg', ['-y', '-v', 'error', '-i', tmp, '-q:v', '3', dst]);
  }
  fs.unlinkSync(tmp);
  console.log(file.padEnd(28) + Math.round(fs.statSync(dst).size / 1024) + ' KB  <- ' + p.src);
}
