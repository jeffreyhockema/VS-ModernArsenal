#!/usr/bin/env node
// Writes the four client scripts of the two-player test (see docs/reports/v06-reliability.md): A stays connected for the whole run;
// B1 plays the duel and is killed while cooking a grenade; B2 logs in again and is killed during a reload; B3 logs in a third time
// and must find everything working. The "mp" block is played by ModernArsenal/src/Debug/Client/AutoShotRunner.Mp.cs.
// Usage: node tools/mp/make-mp-shotlists.js <workDir> <serverPort>
'use strict';
const fs = require('fs'), path = require('path');
const work = path.resolve(process.argv[2] || '.');
const port = process.argv[3] || '42420';
const sync = path.join(work, 'sync');
fs.mkdirSync(sync, { recursive: true });
for (const [file, name, peer, scenario] of [['a', 'A', 'B', 'A'], ['b1', 'B', 'A', 'B1'], ['b2', 'B', 'A', 'B2'], ['b3', 'B', 'A', 'B3']]) {
  const list = {
    out: path.join(work, 'out-' + file), width: 800, height: 450, startDelay: 6, timeoutMinutes: 14,
    defaults: {}, shots: [], mp: { name, peer, dir: sync, scenario, hop: '127.0.0.1:' + port },
  };
  fs.mkdirSync(list.out, { recursive: true });
  fs.writeFileSync(path.join(work, file + '.json'), JSON.stringify(list, null, 1));
}
console.log('wrote a.json b1.json b2.json b3.json in ' + work);
