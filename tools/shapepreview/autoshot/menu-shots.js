#!/usr/bin/env node
// Shot lists for the Create World screen (AutoShotRunner.Menu.cs): one list per language, the mod's Customize tab with every option's
// tooltip and every dropdown opened. Usage: node menu-shots.js <dir> [lang ...]   (default: en de)
// Then, per language (the language comes from the scratch settings):
//   $env:MA_LANG = "de"; powershell -File tools/shapepreview/autoshot/run.ps1 -DataPath <scratch>\vsmenu -ShotList <dir>\menu-de.json
'use strict';
const fs = require('fs'), path = require('path');
const [dir, ...langs] = process.argv.slice(2);
if (!dir) { console.error('usage: menu-shots.js <dir> [lang ...]'); process.exit(2); }
fs.mkdirSync(dir, { recursive: true });
for (const l of langs.length ? langs : ['en', 'de']) {
  const list = { out: path.resolve(dir, 'menu', l), width: 1920, height: 1080, startDelay: 14, timeoutMinutes: 10,
    menu: { tab: 'modernarsenal', prefix: l, hover: true, open: true }, shots: [] };
  const f = path.join(dir, 'menu-' + l + '.json');
  fs.writeFileSync(f, JSON.stringify(list, null, 1));
  console.log(f + ' -> ' + list.out);
}
