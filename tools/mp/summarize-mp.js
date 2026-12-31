#!/usr/bin/env node
// Pass/fail summary of a tools/mp/run-mp.ps1 run: the CHECK lines of every client script, the server log, the client logs.
// Usage: node tools/mp/summarize-mp.js <workDir>      (exit 1 on any failure)
'use strict';
const fs = require('fs'), path = require('path');
const work = path.resolve(process.argv[2] || '.');
let fail = 0;
const lines = (p) => (fs.existsSync(p) ? fs.readFileSync(p, 'utf8').split(/\r?\n/) : []);
// the vanilla / harness exit noise that is not ours (see tools/reliability/summarize-sweep.js)
// "closed pipe": the game's own UriHandler when a client that owns the vintagestory:// pipe closes
const noise = /RenderToPrimary|AutoShot|Server overloaded|advertise|UriHandler threw|Cannot access a closed pipe/;
// v052-gaps: the "gaps" scenario has only a.json and b1.json, and nobody is killed
const gaps = !fs.existsSync(path.join(work, 'b2.json'));
for (const f of gaps ? ['a', 'b1'] : ['a', 'b1', 'b2', 'b3']) {
  const res = path.join(work, 'out-' + f, 'mp-result.json');
  const log = path.join(work, 'out-' + f, 'autoshot.log');
  if (!gaps && (f === 'b1' || f === 'b2')) {
    // these two are killed on purpose; the checks they reached are still in autoshot.log
    const checks = lines(log).filter(l => /CHECK /.test(l));
    console.log(`client ${f} (killed on purpose): ${checks.filter(l => /PASS/.test(l)).length} pass, ${checks.filter(l => /FAIL/.test(l)).length} fail`);
    for (const l of checks.filter(l => /FAIL/.test(l))) { console.log('  ' + l.trim()); fail++; }
    if (!checks.length) { console.log('  FAIL: no checks logged'); fail++; }
    continue;
  }
  if (!fs.existsSync(res)) {
    console.log(`client ${f}: FAIL no result (did not finish)`); fail++;
    for (const l of lines(log).filter(Boolean).slice(-3)) console.log('  ' + l);
    continue;
  }
  const j = JSON.parse(fs.readFileSync(res, 'utf8'));
  console.log(`client ${f}: ${j.pass} pass, ${j.fail} fail`);
  for (const c of j.checks.filter(c => /FAIL/.test(c))) { console.log('  ' + c); fail++; }
}
const bad = /\[(Error|Fatal)\]|Exception|\[Warning\].*(modernarsenal|ModernArsenal)/;
for (const [label, p] of [['server-main.log', path.join(work, 'server', 'Logs', 'server-main.log')], ['server-event.log', path.join(work, 'server', 'Logs', 'server-event.log')]]) {
  const b = lines(p).filter(l => bad.test(l) && !noise.test(l));
  console.log(`${label}: ${b.length} error/warning lines`);
  for (const l of b.slice(0, 25)) console.log('  ' + l.slice(0, 240));
  fail += b.length;
}
// v06-integration: the "same-process session" noise (duplicate hotkey "selectionhandbook" + LevelFinalize, the doubled seraph patch "Two or more
// animations use the same code", the MeshDataRecycler race on the tesselateterrain thread) came from the harness hop, not from vanilla or the mod:
// MpHopOnce set exitToMainMenu directly, so DestroyGameSession returned early and ClientMain.Dispose never ran (assets, mod origins, hotkey handlers and
// the mesh recycler of the first session leaked into the second). The hop now leaves like the escape menu does, and these lines COUNT as errors again.
for (const d of ['clientA', 'clientB1', 'clientB2', 'clientB3']) {
  const p = path.join(work, d, 'Logs', 'client-main.log');
  if (!fs.existsSync(p)) continue;
  const text = fs.readFileSync(p, 'utf8');
  const isExitCrash = /RenderToPrimary/.test(text);
  const all = text.split(/\r?\n/);
  const b = [];
  for (const l of all) {
    if (bad.test(l) && !noise.test(l) && !(isExitCrash && /\[Fatal\] Game Version|NullReferenceException/.test(l))) b.push(l);
  }
  const killed = !gaps && (d === 'clientB1' || d === 'clientB2');
  console.log(`${d} client-main.log: ${b.length} error/warning lines${killed ? ' (killed client)' : ''}`);
  for (const l of b.slice(0, 15)) console.log('  ' + l.slice(0, 240));
  fail += b.length;
}
console.log(fail ? `RESULT: FAIL (${fail})` : 'RESULT: PASS');
process.exit(fail ? 1 : 0);
