#!/usr/bin/env node
// v051-hands2: before / after comparison sheets from the v051-hands2-run.ps1 captures (ffmpeg on PATH). Per gun two rows (BEFORE, AFTER)
// of the same frames: hip, hip looking down, ADS, sprint and one action-clip phase; optional crop (source pixels of the 1280x720 captures).
// Usage: node v051-hands2-sheet.js <beforeDir> <afterDir> <out.jpg> <gun,gun,...> [--tile 400] [--crop x:y:w:h] [--frames hip,ads,...]
'use strict';
const fs = require('fs'), path = require('path');
const { execFileSync } = require('child_process');
const args = process.argv.slice(2);
const [bdir, adir, out, gunsArg] = args;
if (!gunsArg) { console.error('usage: v051-hands2-sheet.js <beforeDir> <afterDir> <out.jpg> <gun,...> [--tile 400] [--crop x:y:w:h] [--frames ...]'); process.exit(2); }
const opt = (n, d) => { const i = args.indexOf('--' + n); return i >= 0 ? args[i + 1] : d; };
const tw = +opt('tile', 400), crop = opt('crop', null) ? opt('crop').split(':').map(Number) : null;
const th = Math.round(tw * (crop ? crop[3] / crop[2] : 9 / 16));
const frames = opt('frames', 'a_hip,a_hipdown,c_ads,c_sprint,d').split(',');
const font = 'C\\:/Windows/Fonts/consola.ttf';
/** capture file for a frame key: exact name, or (d) the last capture of the clip shot = the last clipT value */
function pick(dir, gun, key) {
  const all = fs.readdirSync(dir).filter(f => f.startsWith(gun + '_') && f.endsWith('.png')).sort();
  if (key === 'd' || key.startsWith('d:')) {
    const clip = all.filter(f => f.startsWith(gun + '_d_'));
    if (key === 'd') return clip[clip.length - 1];
    return clip.find(f => f.includes(key.slice(2)));
  }
  return all.find(f => f === gun + '_' + key + '.png');
}
const inputs = [], filters = [], layout = [];
let n = 0;
const guns = gunsArg.split(',');
guns.forEach((gun, gi) => {
  [['BEFORE', bdir], ['AFTER', adir]].forEach(([tag, dir], ri) => {
    frames.forEach((k, ci) => {
      const f = pick(dir, gun, k);
      if (!f) { console.error('missing ' + tag + ' ' + gun + ' ' + k); process.exit(1); }
      inputs.push('-i', path.resolve(dir, f));
      const label = (tag + ' ' + f.replace(/\.png$/, '')).replace(/[:']/g, '');
      filters.push(`[${n}:v]${crop ? `crop=${crop[2]}:${crop[3]}:${crop[0]}:${crop[1]},` : ''}scale=${tw}:${th},drawtext=fontfile='${font}':text='${label}':x=5:y=5:fontsize=${Math.max(11, tw / 30 | 0)}:fontcolor=white:box=1:boxcolor=black@0.55[v${n}]`);
      layout.push(`${ci * tw}_${(gi * 2 + ri) * th}`);
      n++;
    });
  });
});
const fc = filters.join(';') + ';' + Array.from({ length: n }, (_, i) => `[v${i}]`).join('') + `xstack=inputs=${n}:layout=${layout.join('|')}:fill=black[o]`;
fs.mkdirSync(path.dirname(path.resolve(out)), { recursive: true });
const fcFile = path.resolve(out) + '.filter.txt'; fs.writeFileSync(fcFile, fc);
execFileSync('ffmpeg', ['-y', '-loglevel', 'error', ...inputs, '-filter_complex_script', fcFile, '-map', '[o]', '-q:v', '4', out]);
fs.unlinkSync(fcFile);
console.log(out + ': ' + guns.length + ' guns x ' + frames.length + ' frames');
