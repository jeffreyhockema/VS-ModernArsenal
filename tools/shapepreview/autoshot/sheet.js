#!/usr/bin/env node
// Contact sheets from AutoShot captures (ffmpeg on PATH).
// Usage: node sheet.js <shotsDir> <out.png> <regex> [cols=4] [tileW=480] [--crop x:y:w:h]
//   e.g. node sheet.js shots/r1 sheets/m4a1.png "^m4a1_(hip|ads|sprint)" 3
// Also: node sheet.js <shotsDir> <out.gif> <regex> --gif [fps=20] [w=640]   (animated GIF of the matching frames, sorted)
'use strict';
const fs = require('fs');
const path = require('path');
const { execFileSync } = require('child_process');

const args = process.argv.slice(2);
const [dir, out, re] = args;
if (!dir || !out || !re) { console.error('usage: sheet.js <shotsDir> <out> <regex> [cols] [tileW] | --gif [fps] [w]'); process.exit(2); }
const rx = new RegExp(re);
const files = fs.readdirSync(dir).filter((f) => f.endsWith('.png') && rx.test(f.replace(/\.png$/, ''))).sort();
if (!files.length) { console.error('no matching captures for ' + re); process.exit(1); }
fs.mkdirSync(path.dirname(path.resolve(out)), { recursive: true });

if (args.includes('--gif')) {
  const i = args.indexOf('--gif');
  const fps = +(args[i + 1] || 20), w = +(args[i + 2] || 640);
  const list = path.join(path.dirname(path.resolve(out)), path.basename(out) + '.txt');
  fs.writeFileSync(list, files.map((f) => `file '${path.resolve(dir, f).replace(/\\/g, '/')}'\nduration ${1 / fps}`).join('\n') + '\n');
  execFileSync('ffmpeg', ['-y', '-loglevel', 'error', '-f', 'concat', '-safe', '0', '-i', list,
    '-vf', `fps=${fps},scale=${w}:-1:flags=lanczos,split[a][b];[a]palettegen[p];[b][p]paletteuse`, out]);
  fs.unlinkSync(list);
  console.log(`${files.length} frames -> ${out}`);
  process.exit(0);
}

const ci = args.indexOf('--crop');
const crop = ci >= 0 ? args[ci + 1].split(':').map(Number) : null;   // x:y:w:h in source pixels (1600x900 captures)
const cols = +(args[3] || 4), tw = +(args[4] || 480), th = Math.round(tw * (crop ? crop[3] / crop[2] : 9 / 16));
const font = 'C\\:/Windows/Fonts/consola.ttf';
const inputs = [], filters = [], layout = [];
files.forEach((f, i) => {
  inputs.push('-i', path.resolve(dir, f));
  const label = f.replace(/\.png$/, '').replace(/[:']/g, '');
  filters.push(`[${i}:v]${crop ? `crop=${crop[2]}:${crop[3]}:${crop[0]}:${crop[1]},` : ""}scale=${tw}:${th},drawtext=fontfile='${font}':text='${label}':x=6:y=6:fontsize=${Math.max(12, tw / 28 | 0)}:fontcolor=white:box=1:boxcolor=black@0.55[v${i}]`);
  layout.push(`${(i % cols) * tw}_${Math.floor(i / cols) * th}`);
});
let graph;
if (files.length === 1) graph = filters[0].replace('[v0]', '');
else {
  // pad the grid with black tiles so xstack gets a full rectangle
  const rows = Math.ceil(files.length / cols);
  graph = filters.join(';') + ';' + files.map((_, i) => `[v${i}]`).join('') +
    `xstack=inputs=${files.length}:layout=${layout.join('|')}:fill=black,pad=${cols * tw}:${rows * th}:0:0:black`;
}
execFileSync('ffmpeg', ['-y', '-loglevel', 'error', ...inputs, '-filter_complex', graph, '-frames:v', '1', out]);
console.log(`${files.length} tiles -> ${out}`);
