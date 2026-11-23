#!/usr/bin/env node
// Pass/fail summary of a crash sweep run: reads <outDir>/sweep-*.json (written by AutoShotRunner.Sweep.cs), <outDir>/autoshot.log,
// and the client logs of the scratch data path. Exit code 1 on any failure (or when the sweep never finished = a hard crash:
// the last "[n/m] page" line of autoshot.log names the page that was open).
// Usage: node tools/reliability/summarize-sweep.js <outDir> [<dataPath>]
'use strict';
const fs = require('fs'), path = require('path');
const [outDir, dataPath] = process.argv.slice(2);
if (!outDir) { console.error('usage: summarize-sweep.js <outDir> [dataPath]'); process.exit(2); }
let fail = 0;
const done = fs.existsSync(path.join(outDir, 'DONE'));
if (!done) { console.log('FAIL: the run did not finish (no DONE file): client crash or timeout'); fail++; }
const al = path.join(outDir, 'autoshot.log');
if (fs.existsSync(al)) {
  const lines = fs.readFileSync(al, 'utf8').split(/\r?\n/).filter(l => /\[\d+\/\d+\]/.test(l));
  if (!done && lines.length) console.log('last page opened before the stop: ' + lines[lines.length - 1].trim());
}
for (const f of fs.readdirSync(outDir).filter(f => /^sweep-.*\.json$/.test(f))) {
  const j = JSON.parse(fs.readFileSync(path.join(outDir, f), 'utf8'));
  const bad = j.results.filter(r => !r.ok);
  const byKind = {};
  for (const r of j.results) byKind[r.kind] = (byKind[r.kind] || 0) + 1;
  console.log(`${j.sweep}: ${j.pages} checked (${Object.entries(byKind).map(([k, n]) => n + ' ' + k).join(', ')}), ${bad.length} failed, ${j.seconds.toFixed(1)} s`);
  for (const r of bad) { console.log('  FAIL ' + r.page + (r.exception ? '\n    ' + r.exception.split('\n').slice(0, 4).join('\n    ') : '') + (r.log ? '\n    ' + r.log.slice(0, 3).join('\n    ') : '')); fail++; }
}
if (dataPath) {
  // Known harness artifact: AutoShot closes the window with WindowExit(SoftExit) from inside a render callback, and the vanilla
  // GuiScreenRunningGame.RenderToPrimary then throws a NullReferenceException on the way out (a [Fatal] in client-main.log and a
  // client-crash.log written AFTER the DONE file). It is harmless and not a mod bug, so it is reported but not counted.
  const exitCrash = (text) => done && /RenderToPrimary/.test(text) && !/ at ModernArsenal/.test(text);
  for (const f of ['client-main.log', 'client-crash.log']) {
    const p = path.join(dataPath, 'Logs', f);
    if (!fs.existsSync(p)) continue;
    const text = fs.readFileSync(p, 'utf8');
    if (exitCrash(text)) {
      const errs = text.split(/\r?\n/).filter(l => /\[Error\]/.test(l));
      console.log(f + ': the known AutoShot exit crash (GuiScreenRunningGame.RenderToPrimary) ignored; ' + errs.length + ' [Error] lines');
      for (const l of errs.slice(0, 10)) console.log('  ' + l.slice(0, 220));
      if (errs.length) fail++;
      continue;
    }
    const bad = text.split(/\r?\n/).filter(l => /\[(Error|Fatal)\]|Exception/.test(l) && !/AutoShot/.test(l));
    if (f === 'client-crash.log' && fs.statSync(p).size > 0) { console.log('FAIL: ' + f + ' is not empty'); fail++; }
    console.log(`${f}: ${bad.length} error/exception lines`);
    for (const l of bad.slice(0, 15)) console.log('  ' + l.slice(0, 220));
    if (f === 'client-main.log' && bad.length) fail++;
  }
}
console.log(fail ? `RESULT: FAIL (${fail})` : 'RESULT: PASS');
process.exit(fail ? 1 : 0);
