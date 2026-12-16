// v060-handflicker: AutoShot shot list for the wrist flicker check of the first-person arms (Native and Gloved style). Per style, outfit
// and gun: a static frame (motion frozen) and a live sequence (idle sway on, 10 frames 60 ms apart) at the hip, and the same at ADS for
// the rifle; v060-handflicker-diff.js crops the wrists and diffs consecutive frames (z-fighting = speckle that flips frame to frame).
// Usage: node v060-handflicker-shots.js <out.json> <shotsDir>      Env SHOT_FILTER=<regex> keeps only matching shot names.
'use strict';
const fs = require('fs'), path = require('path');
const [out, dir] = process.argv.slice(2);
if (!out || !dir) { console.error('usage: v060-handflicker-shots.js <out.json> <shotsDir>'); process.exit(2); }
const OUTFITS = {
  shirt: ['wear UpperBodyOver none', 'wear Hand none', 'wear Arm none', 'wear UpperBody game:clothes-upperbody-hunter-shirt', 'skin skin4'],
  shortgloves: ['wear UpperBodyOver none', 'wear Arm none', 'wear UpperBody game:clothes-upperbody-commoner-shirt', 'wear Hand game:clothes-hand-hunter-gloves', 'skin skin14'],
  bare: ['wear UpperBody none', 'wear UpperBodyOver none', 'wear Hand none', 'wear Arm none', 'skin skin5'],
};
const shots = [];
let style = null, outfit = null;
const add = (st, of, s) => {
  const cmds = [];
  if (style !== st) { cmds.push('cfg FpArmsStyle ' + st); style = st; }
  if (outfit !== of) { cmds.push(...OUTFITS[of]); outfit = of; }
  if (cmds.length) { s.cmds = cmds.concat(s.cmds || []); s.waitMs = Math.max(s.waitMs || 0, 2500); }
  shots.push({ scene: 'day', ...s, name: st + '_' + of + '_' + s.name });
};
for (const [st, ofs] of [['native', ['shirt', 'shortgloves', 'bare']], ['gloved', ['shirt']]])
  for (const of of ofs)
    for (const g of ['m4a1', 'm1911']) {
      add(st, of, { gun: g, name: g + '_hip' });
      add(st, of, { gun: g, name: g + '_hipseq', motion: true, settle: 1.0, seq: { frames: 10, everyMs: 60 } });
      if (g === 'm4a1') {
        add(st, of, { gun: g, name: g + '_ads', ads: true, settle: 0.9 });
        add(st, of, { gun: g, name: g + '_adsseq', ads: true, motion: true, settle: 1.0, seq: { frames: 10, everyMs: 60 } });
      }
    }
const flt = process.env.SHOT_FILTER ? new RegExp(process.env.SHOT_FILTER) : null;
const list = { out: path.resolve(dir), width: 1600, height: 900, startDelay: 12, timeoutMinutes: 25,
  defaults: { yaw: 180, pitch: 0, settle: 0.7, hud: false, cam: 'fp' }, shots: flt ? shots.filter(s => flt.test(s.name)) : shots };
fs.mkdirSync(path.dirname(path.resolve(out)), { recursive: true });
fs.writeFileSync(out, JSON.stringify(list, null, 1));
console.log(list.shots.length + ' shots -> ' + out);
