// v053-worldopts: AutoShot shot list for the world settings (docs/reports/v053-worldopts.md): a FRESH survival join on a dedicated server whose
// world was made with Starter weapon = Lee-Enfield SMLE and First-person arms = Gloved (v053-worldopts-run.ps1 starts it). The client hops
// to the server ("mp": scenario "shots") and runs the normal shot list there; server commands go through the chat.
// Usage: node v053-worldopts-shots.js <out.json> <shotsDir> <host:port>
'use strict';
const fs = require('fs'), path = require('path');
const [out, dir, hop] = process.argv.slice(2);
if (!out || !dir || !hop) { console.error('usage: v053-worldopts-shots.js <out.json> <shotsDir> <host:port>'); process.exit(2); }
const shots = [
  // the kit as given on the first join: nothing is handed out by the harness, slot 0 is what the starting kit put there
  { name: 'kit_hotbar', hud: true, waitMs: 1500 },
  { name: 'kit_hip' },
  { name: 'kit_ads', ads: true, settle: 1.0 },
  { name: 'kit_inventory', ui: 'inventory', hud: true, waitMs: 800 },
  // what the server says: the status line of the kit and the rounds the player carries
  { name: 'kit_status', hud: true, cmds: ['/arsenal status'], waitMs: 1500 },
  { name: 'kit_count', hud: true, cmds: ['/mashot count modernarsenal:ammo-'], waitMs: 1500 },
  // the arms: World default follows the world (gloved); a player's own choice wins; back to World default
  { name: 'arms_player_native', cmds: ['cfg FpArmsStyle native'], waitMs: 800 },
  { name: 'arms_player_world', cmds: ['cfg FpArmsStyle world'], waitMs: 800 },
  { name: 'arms_tp_side', cam: 'tpside', tpDist: 1.8 },
  // the new handbook page
  { name: 'handbook_world', hud: true, handbook: 'modernarsenal-world', waitMs: 500 },
];
const list = { out: path.resolve(dir), width: 1600, height: 900, startDelay: 10, timeoutMinutes: 10,
  defaults: { yaw: 180, pitch: 0, settle: 0.7, hud: false, cam: 'fp' }, shots,
  mp: { name: 'W', peer: '-', dir: path.join(path.resolve(dir), 'sync'), scenario: 'shots', hop } };
fs.mkdirSync(list.out, { recursive: true });
fs.mkdirSync(path.dirname(path.resolve(out)), { recursive: true });
fs.writeFileSync(out, JSON.stringify(list, null, 1));
console.log(shots.length + ' shots -> ' + out);
