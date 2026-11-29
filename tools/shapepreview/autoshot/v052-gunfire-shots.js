#!/usr/bin/env node
// v052-gunfire: in-game proof of the stretched gunfire curve. The sound-test preview takes the in-game path of a remote shot
// (FirearmServer.ShotPacket -> HearingClient.PlayShot -> SoundUtil.PlayGunfireAt), and the session's gunfire trace logs the layer, the
// SoundParams the engine got and what the OpenAL source holds (AL_GAIN, AL_ROLLOFF_FACTOR, AL_REFERENCE_DISTANCE) for 10, 30, 100 and
// 200 m. Run with MA_SOUNDPATH=1 (sound slider 100, master 0: real sources, no sound out). Usage: node v052-gunfire-shots.js <out.json> <shotsDir>
'use strict';
const fs = require('fs');
const path = require('path');
const [outFile, shotsDir] = process.argv.slice(2);
const cat = fs.readFileSync(path.join(__dirname, '..', '..', '..', 'ModernArsenal', 'src', 'Debug', 'SoundTestCatalog.cs'), 'utf8');
const ids = [...cat.matchAll(/\b(?:Gun|Add)\("([a-z0-9-]+)", "[a-z]+"/g)].map(m => m[1]);
const ix = id => { const i = ids.indexOf(id); if (i < 0) throw new Error('no test ' + id); return i; };
const shots = [];
// the session starts on the M4A1 test (equipped); the HUD shows its gain: a seeded pre-bake 300 % must read 100 % now (baseline migration)
shots.push({ name: 'hud_m4a1', ui: `soundtest-hud:${ix('m4a1')}`, settle: 2.5 });
const plan = [
  ['weapon/m4a1-fire', [1, 2, 3, 4]],        // rifle 128: close at all four (hand-over 363 m)
  ['weapon/m1911-fire', [1, 2, 3, 4]],       // pistol 64: close to 181 m, distant at 200 m
  ['weapon/barrett-fire', [1, 2, 3, 4]],     // sniper 160: close to 453 m
  ['weapon/marlin39a-fire', [3, 4]],         // .22 48: distant from 136 m
  ['weapon/suppressed-rifle', [2, 3]],       // suppressed 16: audible to 53 m, silent at 100 m
  ['weapon/rpg7-fire', [4]],                 // close at 200 m (the trimmed distant boom starts at 453 m)
  ['weapon/distant-heavy', [4]],             // the RPG-class distant file as the Barrett's distant layer (trim 0) at 200 m
];
for (const [key, dists] of plan) for (const di of dists) {
  shots.push({ name: `dist${di}_${key.split('/')[1]}_set`, ui: `soundtest-act:dist=${di}`, settle: 0.2, hud: false });
  shots.push({ name: `dist${di}_${key.split('/')[1]}`, ui: `soundtest-act:play=${key}`, settle: 0.6, hud: false });
}
shots.push({ name: 'own_dist0', ui: 'soundtest-act:dist=0', settle: 0.2, hud: false });
shots.push({ name: 'own_fire', fire: 1, settle: 0.6 });                   // the shooter's own shot: layer "own" on the close curve
shots.push({ name: 'panel_m4a1', ui: `soundtest:${ix('m4a1')}`, settle: 1.0 });   // the panel with the 200 m button and the gains at 100 %
shots.push({ name: 'end', ui: 'soundtest-act:end', settle: 0.5 });
fs.writeFileSync(outFile, JSON.stringify({ out: shotsDir, width: 1600, height: 900, startDelay: 10, timeoutMinutes: 15, defaults: { scene: 'day', yaw: 180, pitch: 0, settle: 0.6, hud: true }, shots }, null, 1));
console.log('wrote', outFile, shots.length, 'shots');
