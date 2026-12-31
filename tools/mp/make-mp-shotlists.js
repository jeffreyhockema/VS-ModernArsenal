#!/usr/bin/env node
// Writes the four client scripts of the two-player test (see docs/reports/v06-reliability.md): A stays connected for the whole run;
// B1 plays the duel and is killed while cooking a grenade; B2 logs in again and is killed during a reload; B3 logs in a third time
// and must find everything working. The "mp" block is played by ModernArsenal/src/Debug/Client/AutoShotRunner.Mp.cs.
// v052-gaps: scenario "gaps" writes only a.json (GA, observer) and b1.json (GB, actor): B draws, stabs, hits a block and stows; A
// watches from the side, captures frames and checks the synced third-person animations.
// Usage: node tools/mp/make-mp-shotlists.js <workDir> <serverPort> [default|gaps|laser|guns]
'use strict';
const fs = require('fs'), path = require('path');
const work = path.resolve(process.argv[2] || '.');
const port = process.argv[3] || '42420';
const scen = process.argv[4] || 'default';
const sync = path.join(work, 'sync');
fs.mkdirSync(sync, { recursive: true });
const roles = scen === 'gaps' ? [['a', 'A', 'B', 'GA'], ['b1', 'B', 'A', 'GB']]
  : scen === 'laser' ? [['a', 'A', 'B', 'LA'], ['b1', 'B', 'A', 'LB']]   // v0.600: A watches B's laser (hold and aim poses)
  : scen === 'guns' ? [['a', 'A', 'B', 'NA'], ['b1', 'B', 'A', 'NB']]   // v0.700: A watches B use the new guns, the holster and the bench's saw button
  : [['a', 'A', 'B', 'A'], ['b1', 'B', 'A', 'B1'], ['b2', 'B', 'A', 'B2'], ['b3', 'B', 'A', 'B3']];
for (const [file, name, peer, scenario] of roles) {
  const list = {
    out: path.join(work, 'out-' + file), width: scen !== 'default' ? 960 : 800, height: scen !== 'default' ? 540 : 450, startDelay: 6, timeoutMinutes: 14,
    defaults: {}, shots: [], mp: { name, peer, dir: sync, scenario, hop: '127.0.0.1:' + port },
  };
  fs.mkdirSync(list.out, { recursive: true });
  fs.writeFileSync(path.join(work, file + '.json'), JSON.stringify(list, null, 1));
}
console.log('wrote ' + roles.map(r => r[0] + '.json').join(' ') + ' in ' + work);
