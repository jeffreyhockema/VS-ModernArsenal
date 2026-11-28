#!/usr/bin/env node
// v051-hands3: before / after comparison sheets from the v051-hands3-run.ps1 captures (ffmpeg on PATH). Cells are gun:frame pairs laid
// out left to right, --wrap per line; every line is a BEFORE row over an AFTER row of the same cells. Optional crop (source pixels of the
// 1280x720 captures).
// Usage: node v051-hands3-sheet.js <beforeDir> <afterDir> <out.jpg> <gun:frame,gun:frame,...> [--wrap 6] [--tile 320] [--crop x:y:w:h]
//   frame = the capture name after "<gun>_" without .png, e.g. c_ads, c_sprint, g_tube_t40, e_adsin_s05
'use strict';
const fs = require('fs'), path = require('path');
const { execFileSync } = require('child_process');
const args = process.argv.slice(2);
const [bdir, adir, out, cellsArg] = args;
if (!cellsArg) { console.error('usage: v051-hands3-sheet.js <beforeDir> <afterDir> <out.jpg> <gun:frame,...> [--wrap 6] [--tile 320] [--crop x:y:w:h]'); process.exit(2); }
const opt = (n, d) => { const i = args.indexOf('--' + n); return i >= 0 ? args[i + 1] : d; };
const tw = +opt('tile', 320), wrap = +opt('wrap', 6), crop = opt('crop', null) ? opt('crop').split(':').map(Number) : null;
const th = Math.round(tw * (crop ? crop[3] / crop[2] : 9 / 16));
const font = 'C\\:/Windows/Fonts/consola.ttf';
const cells = cellsArg.split(',').map(c => c.split(':'));
const inputs = [], filters = [], layout = [];
let n = 0;
cells.forEach(([gun, frame], ci) => {
  const line = Math.floor(ci / wrap), col = ci % wrap;
  [['BEFORE', bdir], ['AFTER', adir]].forEach(([tag, dir], ri) => {
    const f = path.resolve(dir, gun + '_' + frame + '.png');
    if (!fs.existsSync(f)) { console.error('missing ' + f); process.exit(1); }
    inputs.push('-i', f);
    const label = (tag + ' ' + gun + ' ' + frame).replace(/[:']/g, '');
    filters.push(`[${n}:v]${crop ? `crop=${crop[2]}:${crop[3]}:${crop[0]}:${crop[1]},` : ''}scale=${tw}:${th},drawtext=fontfile='${font}':text='${label}':x=5:y=5:fontsize=${Math.max(11, tw / 28 | 0)}:fontcolor=white:box=1:boxcolor=black@0.55[v${n}]`);
    layout.push(`${col * tw}_${(line * 2 + ri) * th}`);
    n++;
  });
});
const fc = filters.join(';') + ';' + Array.from({ length: n }, (_, i) => `[v${i}]`).join('') + `xstack=inputs=${n}:layout=${layout.join('|')}:fill=black[o]`;
fs.mkdirSync(path.dirname(path.resolve(out)), { recursive: true });
const fcFile = path.resolve(out) + '.filter.txt'; fs.writeFileSync(fcFile, fc);
execFileSync('ffmpeg', ['-y', '-loglevel', 'error', ...inputs, '-filter_complex_script', fcFile, '-map', '[o]', '-q:v', '4', out]);
fs.unlinkSync(fcFile);
console.log(out + ': ' + cells.length + ' cells');
