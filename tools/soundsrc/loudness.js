// Loudness pass for the shipped sounds (WS-C C5). Gain-only (plus a safety limiter) on top of the existing oggs, so it works without
// the downloaded source material that tools/soundsrc/process.js needs.
//
//   node tools/soundsrc/loudness.js --measure          print the loudness of every file (no changes)
//   node tools/soundsrc/loudness.js --apply            set every classified file to its class target (always from the pristine originals)
//   node tools/soundsrc/loudness.js --apply --filter m9   only files whose path contains "m9"
//   node tools/soundsrc/loudness.js --check            exit 1 unless every file is within +-1 LU of its target and the hierarchy holds
//   --json                                              machine readable output
//
// Metric: the MAXIMUM MOMENTARY loudness (EBU R128 400 ms window, LUFS) of the file. For a one-shot effect that is the loudness a
// listener perceives and it does not depend on how long the tail is (integrated loudness of a 0.5 s shot vs. a 2 s shot is not comparable).
// For events up to 0.4 s it equals the integrated loudness.
//
// Originals: the first --apply copies the current oggs to tools/soundsrc/loudness-orig/ (not shipped) and every later run starts from
// those copies, so repeated runs never stack encoder generations and the pass is reversible (--restore). After re-running process.js
// (which rebuilds the oggs from recipes at peak -1 dBFS), delete loudness-orig/ first so the new masters are picked up.
//
// Targets: see CLASSES. Audit I3/I4: suppressed shots at least 10 LU below the unsuppressed gun, pistols < rifles < Barrett/RPG.
// Output stays mono 44.1 kHz Ogg Vorbis q5 and a true peak of at most -1 dBTP (limiter ceiling -2 dBFS, then verified).
'use strict';
const fs = require('fs'), path = require('path');
const { execFileSync, spawnSync } = require('child_process');

const SND = path.resolve(__dirname, '../../ModernArsenal/assets/modernarsenal/sounds');
const ORIG = path.join(__dirname, 'loudness-orig');
const args = process.argv.slice(2);
const flag = (f) => args.includes(f);
const filter = (() => { const i = args.indexOf('--filter'); return i >= 0 ? args[i + 1] : null; })();

// [regex source on path under sounds/ without extension, class name, target max-momentary LUFS]
// Pistols < SMG < rifle < shotgun < sniper < Barrett/RPG; suppressed = 12 LU below its unsuppressed class. All existing oggs are
// peak-normalised to -1 dBFS (about -20 LUFS-M), so absolute loudness can only go DOWN from there without limiting: the targets are a
// relative ladder anchored so that the loudest guns (Barrett/RPG) stay near today's level and everything else steps down from them.
const CLASSES = [
  ['^weapon/suppressed-pistol', 'suppressed pistol', -40],
  ['^weapon/suppressed-rifle', 'suppressed rifle', -37],
  ['^weapon/(m1911|m9)-fire', 'pistol', -28],
  ['^weapon/deagle-fire', 'magnum pistol', -26],
  ['^weapon/(mp5|ump45)-fire', 'smg', -26],
  ['^weapon/(m4a1|ak47)-fire', 'rifle', -25],
  ['^weapon/scarh-fire', 'battle rifle', -24],
  ['^weapon/(r870|spas12)-fire', 'shotgun', -23],
  ['^weapon/m79-fire', 'grenade launcher', -27],   // v06-launchers: a low-pressure thoomp, no crack: a little below the rifle class (-25) and well below shotguns (-23)
  ['^weapon/m249-fire', 'lmg', -24.5],   // v051 sound: was -26, below the M4A1 on the same 5.56 round
  // v06-audio: distant variants (played from afar, the engine attenuates them further): 5-7 LU below their close counterpart, same ladder
  ['^weapon/distant-pistol', 'distant pistol', -33],
  ['^weapon/distant-rifle', 'distant rifle', -30],
  ['^weapon/distant-heavy', 'distant heavy', -27],
  ['^weapon/m40a3-fire', 'sniper', -22],
  ['^weapon/barrett-fire', 'barrett', -20.5],
  ['^weapon/rpg7-fire', 'rpg', -19],
  ['^explosive/explosion', 'explosion', -15],
  ['^explosive/rocket-loop', 'rocket loop', -22],
  // bullet flight (tools/ballistics/gen-sounds.js): a supersonic crack at the ear is as sharp as a rifle report but shorter;
  // the subsonic whiz is faint; a ricochet whine sits with the handling sounds
  ['^weapon/bullet-crack', 'bullet crack', -34],   // a 0.4 ms impulse: sounds far louder than its LUFS
  ['^weapon/bullet-whiz', 'bullet whiz', -36],
  ['^weapon/ricochet', 'ricochet', -30],
  ['^weapon/(hitmarker|killconfirm|headshot)$', 'ui', -31],
  ['^explosive/grenade40-dud', 'dud impact', -32],   // v06-launchers: quiet metal thunk
  ['^weapon/(m79-(open|insert|close)|m203-(open|close))$', 'handling', -30],   // v06-launchers
  // v06g-gunpack (ladder: pistol -28 < .357 magnum -26.5 < smg -26 < rifle -25 < BAR -24 < Garand -23.5 < Model 70 -23 < Win 21 double -22.5 < sniper -22; a .22 is far below all)
  ['^weapon/marlin39a-fire', 'rimfire rifle', -34],
  ['^weapon/sw27-fire', 'magnum revolver', -26.5],
  ['^weapon/thompson-fire', 'smg', -26],
  ['^weapon/marlin336-fire', 'rifle', -25],
  ['^weapon/bar-fire', 'automatic rifle', -24],
  ['^weapon/garand-fire', 'battle rifle .30-06', -23.5],
  ['^weapon/model70-fire', 'hunting rifle .30-06', -23],
  ['^weapon/win21-fire', 'double shotgun', -22.5],
  // v051 sound (audit rows #16/#26): gore, bayonet, grenade handling and the tinnitus never went through the ladder; the effective level at the
  // call site is file LUFS + 20*log10(volume): impacts and gore sit clearly UNDER the gunshot that caused them (pistol -28, rifle -25),
  // handling sounds at the handling level (-30), tinnitus under the explosion that caused it and just above the ear ring (-22).
  ['^gore/headshot-burst', 'gore burst', -30],      // played 0.95 (+ gib 0.8): together about the pistol level
  ['^gore/gib-splat', 'gore gib', -31],
  ['^gore/(gel|melon)-burst', 'gore burst', -31],
  ['^gore/flesh-heavy', 'gore heavy', -29],         // vol 0.75; flesh-hit (-30, vol 0.55-0.75) stays the light hit
  ['^gore/sever', 'gore sever', -31],
  ['^gore/steel-ding', 'steel ding', -29],          // a plate rings: audible hit feedback, still under a pistol
  ['^gore/steel-topple', 'steel topple', -30],
  ['^gore/ichor-hit', 'gore ichor', -31],
  ['^weapon/bayonet-swish', 'bayonet swish', -31],  // served at 0.7 / 0.6: a swing is a whoosh, far below a shot
  ['^weapon/bayonet-stab', 'bayonet stab', -29],
  ['^weapon/bayonet-break', 'bayonet break', -27],
  ['^explosive/(pin|grenade-throw)', 'handling', -30],
  ['^explosive/bounce', 'grenade bounce', -29],     // a thump heard at range (vol up to 1.0, 32 blocks)
  ['^explosive/flashbang', 'flashbang', -20.5],     // the limiter ceiling also fixes the -0.7 dBTP of the master
  ['^explosive/tinnitus', 'tinnitus', -22],         // was -12.9: louder than the explosion; the volume is already scaled by intensity
  ['^weapon/enbloc-ping', 'enbloc ping', -27],      // the Garand's signature cue sits ~3 LU above the handling class
  ['^weapon/(lever|round-insert|break|revolver-(open|close|cock|eject)|enbloc|thompson-mag)', 'handling', -30],
  ['^weapon/hull-eject', 'casing', -34],
  ['^weapon/(reload|magin|magout|charge|bolt|pump|lmg|rpg-load|slide|shell|firemode|dryfire|jam|unjam)', 'handling', -30],
  ['^weapon/casing', 'casing', -34],
  ['^block/', 'bench', -30],
  // gore, grenade handling, bounce and tinnitus are left as authored (gore has its own pass, tinnitus is a deliberate effect)
];
const MAX_BOOST_DB = 4;
const classOf = (rel) => { for (const [src, name, t] of CLASSES) if (new RegExp(src).test(rel)) return { name, target: t }; return null; };

function walk(d, f) { for (const e of fs.readdirSync(d, { withFileTypes: true })) { const p = path.join(d, e.name); e.isDirectory() ? walk(p, f) : f(p); } }

// ---- measurement
function measure(file) {
  const r = spawnSync('ffmpeg', ['-nostats', '-hide_banner', '-i', file, '-af', 'apad=whole_dur=2,ebur128=peak=true', '-f', 'null', '-'], { encoding: 'utf8', maxBuffer: 1 << 26 });
  const log = (r.stderr || '');
  let mmax = -Infinity;
  for (const m of log.matchAll(/\bM:\s*(-?[\d.]+|-inf)/g)) { const v = m[1] === '-inf' ? -Infinity : parseFloat(m[1]); if (v > mmax) mmax = v; }
  const sum = log.slice(log.lastIndexOf('Summary:'));
  const I = parseFloat((sum.match(/\bI:\s+(-?[\d.]+)\s+LUFS/) || [])[1]);
  const tp = parseFloat((sum.match(/Peak:\s+(-?[\d.]+)\s+dBFS/) || [])[1]);
  return { m: mmax, i: I, tp };
}

function listFiles() {
  const out = [];
  walk(SND, (p) => {
    if (!p.endsWith('.ogg')) return;
    const rel = path.relative(SND, p).split(path.sep).join('/').replace(/\.ogg$/, '');
    if (filter && !rel.includes(filter)) return;
    out.push({ rel, file: p, cls: classOf(rel) });
  });
  return out.sort((a, b) => a.rel.localeCompare(b.rel));
}

function ensureOriginals() {
  walk(SND, (p) => {
    const rel = path.relative(SND, p);
    const dst = path.join(ORIG, rel);
    if (!fs.existsSync(dst)) { fs.mkdirSync(path.dirname(dst), { recursive: true }); fs.copyFileSync(p, dst); }
  });
}

function applyOne(f) {
  const src = path.join(ORIG, f.rel + '.ogg');
  const before = measure(src);
  let gain = Math.min(MAX_BOOST_DB, f.cls.target - before.m);   // never crush a file with a big boost: a loud class target may be missed instead (reported)
  // limiter: ceiling -2 dBFS (0.794) leaves headroom for the Vorbis encoder overshoot. Positive gains are limited, not clipped, so a
  // boost can undershoot; up to 3 refinement passes add the residual (always from the original, never re-encoding a result).
  for (let it = 0; it < 4; it++) {
    const af = `volume=${gain.toFixed(2)}dB,alimiter=limit=0.794:attack=1:release=40:level=0`;
    execFileSync('ffmpeg', ['-v', 'error', '-y', '-i', src, '-af', af, '-ac', '1', '-ar', '44100', '-fflags', '+bitexact', '-flags:a', '+bitexact', '-c:a', 'libvorbis', '-q:a', '5', f.file]);
    const got = measure(f.file).m, err = f.cls.target - got;
    if (Math.abs(err) <= 0.4) break;
    gain = Math.min(MAX_BOOST_DB, gain + err);
  }
  return { gain, before };
}

const files = listFiles();
const rows = [];

if (flag('--restore')) {
  let n = 0;
  walk(ORIG, (p) => { fs.copyFileSync(p, path.join(SND, path.relative(ORIG, p))); n++; });
  console.log('restored ' + n + ' originals');
  process.exit(0);
}

if (flag('--apply')) ensureOriginals();

for (const f of files) {
  const before = fs.existsSync(path.join(ORIG, f.rel + '.ogg')) ? measure(path.join(ORIG, f.rel + '.ogg')) : measure(f.file);
  const row = { file: f.rel, class: f.cls ? f.cls.name : '(untouched)', target: f.cls ? f.cls.target : null, before: before.m, beforeTp: before.tp };
  if (flag('--apply') && f.cls) { const r = applyOne(f); row.gain = +r.gain.toFixed(2); }
  if (flag('--apply') || flag('--check') || fs.existsSync(path.join(ORIG, f.rel + '.ogg'))) {
    const after = measure(f.file); row.after = after.m; row.afterTp = after.tp;
  }
  rows.push(row);
}

// ---- hierarchy checks on the current files
const cur = {};
for (const r of rows) { const v = r.after !== undefined ? r.after : r.before; (cur[r.class] = cur[r.class] || []).push(v); }
const avg = (a) => a.reduce((x, y) => x + y, 0) / a.length;
const classAvg = Object.fromEntries(Object.entries(cur).map(([k, v]) => [k, avg(v)]));
const problems = [];
if (!filter) {
  const lt = (a, b, msg) => { if (classAvg[a] !== undefined && classAvg[b] !== undefined && !(classAvg[a] < classAvg[b])) problems.push(msg); };
  if (classAvg['suppressed pistol'] !== undefined && classAvg['pistol'] !== undefined && classAvg['pistol'] - classAvg['suppressed pistol'] < 10) problems.push('suppressed pistol is less than 10 LU below the pistol class');
  if (classAvg['suppressed rifle'] !== undefined && classAvg['rifle'] !== undefined && classAvg['rifle'] - classAvg['suppressed rifle'] < 10) problems.push('suppressed rifle is less than 10 LU below the rifle class');
  lt('pistol', 'rifle', 'pistols are not quieter than rifles');
  lt('smg', 'rifle', 'SMGs are not quieter than rifles');
  lt('rifle', 'sniper', 'rifles are not quieter than snipers');
  lt('sniper', 'barrett', 'sniper is not quieter than the Barrett');
  lt('shotgun', 'barrett', 'shotguns are not quieter than the Barrett');
  lt('rifle', 'rpg', 'rifles are not quieter than the RPG');
  lt('distant pistol', 'distant rifle', 'distant pistols are not quieter than distant rifles');   // v06-audio
  lt('distant rifle', 'distant heavy', 'distant rifles are not quieter than the distant boom');
}
for (const r of rows) {
  const v = r.after !== undefined ? r.after : r.before;
  if (r.target !== null && flag('--check') && Math.abs(v - r.target) > 1.0) problems.push(`${r.file}: ${v.toFixed(1)} LUFS is outside target ${r.target} +-1`);
  const tp = r.afterTp !== undefined ? r.afterTp : r.beforeTp;
  if (r.target !== null && flag('--check') && tp > -0.9) problems.push(`${r.file}: true peak ${tp} dBTP above -1`);
}

if (flag('--json')) console.log(JSON.stringify({ rows, classAvg, problems }, null, 1));
else {
  console.log('file'.padEnd(34) + 'class'.padEnd(20) + 'target'.padStart(7) + 'before'.padStart(8) + 'after'.padStart(8) + 'gain'.padStart(7) + 'TPafter'.padStart(9));
  for (const r of rows) console.log(r.file.padEnd(34) + r.class.padEnd(20) + String(r.target === null ? '-' : r.target).padStart(7) + r.before.toFixed(1).padStart(8) + (r.after !== undefined ? r.after.toFixed(1) : '-').padStart(8) + (r.gain !== undefined ? String(r.gain) : '-').padStart(7) + (r.afterTp !== undefined ? String(r.afterTp) : (r.beforeTp !== undefined ? '(' + r.beforeTp + ')' : '-')).padStart(9));
  console.log('\nclass averages (max momentary LUFS):');
  for (const [k, v] of Object.entries(classAvg).sort((a, b) => a[1] - b[1])) console.log('  ' + k.padEnd(20) + v.toFixed(1));
  if (problems.length) { console.log('\nPROBLEMS:'); for (const p of problems) console.log('  ' + p); } else if (flag('--check')) console.log('\nloudness check OK');
}
process.exit(flag('--check') && problems.length ? 1 : 0);
