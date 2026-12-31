// Loudness pass for the shipped sounds (WS-C C5). Gain-only (plus a safety limiter) on top of the existing oggs, so it works without
// the downloaded source material that tools/soundsrc/process.js needs.
//
//   node tools/soundsrc/loudness.js --measure          print the loudness of every file (no changes)
//   node tools/soundsrc/loudness.js --apply            set every classified file to its class target (always from the pristine originals)
//   node tools/soundsrc/loudness.js --apply --filter m9   only files whose path contains "m9"
//   node tools/soundsrc/loudness.js --check            exit 1 unless every file is within +-1 LU of its target and the hierarchy holds
//   --json                                              machine readable output
//   --apply --stage1                                    gunfire classes: write only stage 1 (their pre-bake level, = the files before v052-gunfire)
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
//
// v052-gunfire bake (docs/reports/v052-gunfire.md): the user set all gunfire to the sound test's 300 % (three identical voices at volume 1,
// +9.54 dB, through OpenAL Soft's output limiter) and asked for that as the default. Gunfire classes therefore have two stages:
//   1. the level the class had before (`pre`, the old ladder, exactly the old pass: gain + alimiter -2 dBFS),
//   2. `bake: 'x3'`: x3 amplitude (+9.54 dB) through a model of OpenAL Soft 1.23's output limiter (openal-limiter.js) with its
//      threshold lowered until the encoded file is <= -1 dBTP; `bake: 'follow'` (suppressed and distant shots): the same limiter, the
//      gain chosen so the class rises exactly as much as its reference close class (`ref`), which keeps the suppressed-to-unsuppressed
//      gap and the near-to-distant hand-over step. `target` is the level of the shipped (baked) file, checked by --check.
// Both stages run from the pristine masters in loudness-orig/ in one go (stage 1 is rendered as float, not encoded twice).
'use strict';
const fs = require('fs'), path = require('path'), os = require('os');
const { execFileSync, spawnSync } = require('child_process');
const OpenAL = require('./openal-limiter.js');
// v052-gunfire: one ffmpeg for every encode and measurement (the committed oggs are miniconda's 4.3.1 encodes; WinGet's 7.1.1 on the
// PowerShell PATH re-encodes everything with up to 0.3 LU differences). MA_FFMPEG overrides.
const FFMPEG_PINNED = 'C:/ProgramData/miniconda3/Library/bin/ffmpeg.exe';
const FFMPEG = process.env.MA_FFMPEG || (fs.existsSync(FFMPEG_PINNED) ? FFMPEG_PINNED : 'ffmpeg');
const SR = 44100;

const SND = path.resolve(__dirname, '../../ModernArsenal/assets/modernarsenal/sounds');
const ORIG = path.join(__dirname, 'loudness-orig');
const args = process.argv.slice(2);
const flag = (f) => args.includes(f);
const filter = (() => { const i = args.indexOf('--filter'); return i >= 0 ? args[i + 1] : null; })();

// [regex source on path under sounds/ without extension, class name, target max-momentary LUFS, optional max boost dB]
// Pistols < SMG < rifle < shotgun < sniper < Barrett/RPG; suppressed >= 10 LU below its unsuppressed class.
// v051-loud (docs/reports/v051-loudness.md): the fire masters are peak-normalised to -1 dBFS and a gunshot's 400 ms loudness is set by
// its 20-30 ms crack, so a master sits at about -20..-23 LUFS-M at full scale and limiting the crack buys almost nothing (+4 dB of
// drive = +0.4..+1 LU on most masters). The old ladder stepped every gun DOWN from that ceiling (pistol -28, .22 -34); the gunshots
// now sit at or just under their full-scale ceiling, level with the loudest vanilla impulsive sounds at full volume (bow release
// -21.9, arrow impact -21.2) and far above an anvil strike as vanilla plays it (-30). The weakest variant of each set sets the class
// target (check tolerance +-1 LU). How much bigger a rifle is than a pistol for other players comes from soundRange (FirearmProps).
const CLASSES = [
  ['^weapon/suppressed-pistol', 'suppressed pistol', null, undefined, { pre: -34, bake: 'follow', ref: 'pistol' }],   // v051-loud: was -40 (11 LU under the pistol; also the .22, SMG and Deagle suppressed shot)
  ['^weapon/suppressed-rifle', 'suppressed rifle', null, undefined, { pre: -33, bake: 'follow', ref: 'rifle' }],     // v051-loud: was -37
  ['^weapon/(m1911|m9)-fire', 'pistol', -21.0, undefined, { pre: -23, bake: 'x3' }],                // v051-loud: was -28 (m9-fire3 reaches -23.6 at full drive)
  ['^weapon/deagle-fire', 'magnum pistol', -20.6, undefined, { pre: -22.5, bake: 'x3' }],           // was -26
  ['^weapon/(mp5|ump45)-fire', 'smg', -20.2, undefined, { pre: -23, bake: 'x3' }],                  // was -26
  ['^weapon/(m4a1|ak47)-fire', 'rifle', -19.7, undefined, { pre: -22.5, bake: 'x3' }],              // was -25 (m4a1-fire1 tops out at -22.0)
  ['^weapon/scarh-fire', 'battle rifle', -19.8, undefined, { pre: -21.5, bake: 'x3' }],             // was -24
  ['^weapon/(r870|spas12)-fire', 'shotgun', -18.6, undefined, { pre: -21.5, bake: 'x3' }],          // was -23
  ['^weapon/m79-fire', 'grenade launcher', -21.1, undefined, { pre: -31, bake: 'x3' }],   // v052-gunfire ladder fix: pre lowered from -23 (the dense thoomp kept almost all of the 300 %): level with the pistols
  ['^weapon/m249-fire', 'lmg', -18.9, 7, { pre: -22.5, bake: 'x3' }],   // v051 sound: was -26, below the M4A1 on the same 5.56 round; v051-loud: level with the rifles (6-7 dB of crack limiting)
  // v06-audio: distant variants (played from afar, the engine attenuates them further), about 5 LU below their close counterpart, same
  // ladder. v051-loud: chosen so the switch from the close sound at 85 % of the range is a step of 2 dB or less (pistol, rifle, Barrett).
  ['^weapon/distant-pistol', 'distant pistol', null, undefined, { pre: -29.5, bake: 'follow', ref: 'pistol' }],      // was -33
  ['^weapon/distant-rifle', 'distant rifle', null, undefined, { pre: -28, bake: 'follow', ref: 'rifle' }],          // was -30
  ['^weapon/distant-heavy', 'distant heavy', null, undefined, { pre: -26, bake: 'follow', ref: 'barrett' }],          // was -27
  ['^weapon/m40a3-fire', 'sniper', -18.2, undefined, { pre: -21, bake: 'x3' }],                    // was -22
  ['^weapon/barrett-fire', 'barrett', -18.0, undefined, { pre: -20.5, bake: 'x3' }],               // unchanged: already at its full-scale ceiling (-20.7)
  ['^weapon/rpg7-fire', 'rpg', -14.0, undefined, { pre: -15.5, bake: 'x3' }],                      // was -19 (-14.5 needed up to 3 dB of limiting through the dense launch)
  ['^explosive/explosion', 'explosion', -11.5],             // was -15; vanilla bombs -12.1 (small) / -9.2 (medium) / -10.6 (large), thunder -10.1 (-10.5 needed 3-4 dB of limiting through the body)
  ['^explosive/rocket-loop', 'rocket loop', -22],
  // bullet flight (tools/ballistics/gen-sounds.js): a supersonic crack at the ear is as sharp as a rifle report but shorter;
  // the subsonic whiz is faint; a ricochet whine sits with the handling sounds
  ['^weapon/bullet-crack', 'bullet crack', -34],   // a 0.4 ms impulse: sounds far louder than its LUFS
  ['^weapon/bullet-whiz', 'bullet whiz', -36],
  ['^weapon/ricochet', 'ricochet', -30],
  ['^weapon/(hitmarker|killconfirm|headshot)$', 'ui', -31],
  ['^explosive/grenade40-dud', 'dud impact', -26],   // v052-dud: was -32 (quiet thunk); a metallic clink the shooter must notice, between handling (-30) and the bayonet break (-27)
  ['^weapon/(m79-(open|insert|close)|m203-(open|close))$', 'handling', -30],   // v06-launchers
  // v06g-gunpack (v051-loud ladder: .22 -24.5 < pistol -23 = smg < .357 magnum -22.5 = rifle < BAR = Garand = Model 70 -21.5 <
  // Win 21 -21 = sniper < Barrett -20.5; the .22 stays the quietest unsuppressed gun, 5.5 LU over an anvil strike)
  ['^weapon/marlin39a-fire', 'rimfire rifle', -23.0, undefined, { pre: -32.5, bake: 'x3' }],   // v052-gunfire ladder fix: pre lowered from -24.5 so the baked .22 sits 1.5 LU under the quietest pistol (S&W 27 -21.5)
  ['^weapon/sw27-fire', 'magnum revolver', -21.5, undefined, { pre: -22.5, bake: 'x3' }],          // was -26.5
  ['^weapon/thompson-fire', 'smg', -21.2, undefined, { pre: -23, bake: 'x3' }],
  ['^weapon/marlin336-fire', 'rifle', -19.9, undefined, { pre: -22.5, bake: 'x3' }],
  ['^weapon/(bar|lewis)-fire', 'automatic rifle', -17.3, undefined, { pre: -21.5, bake: 'x3' }],           // was -24
  ['^weapon/garand-fire', 'battle rifle .30-06', -19.1, undefined, { pre: -21.5, bake: 'x3' }],    // was -23.5
  ['^weapon/model70-fire', 'hunting rifle .30-06', -19.0, undefined, { pre: -21.5, bake: 'x3' }],  // was -23
  ['^weapon/smle-fire', 'service rifle .303', -19.7, undefined, { pre: -21.5, bake: 'x3' }],      // v052-303: the full-power bolt rifle class (Garand, Model 70)
  ['^weapon/ppsh-fire', 'smg', -21.2, undefined, { pre: -23.5, bake: 'x3' }],                     // 0.600 pre.1 (v053-ppsh): the SMG class (Thompson); pre 0.5 LU lower than its -23 (the burst take fire1 is denser)
  ['^weapon/mp40-fire', 'smg', -20.1, undefined, { pre: -23, bake: 'x3' }],                     // v053-mp40: the 9 mm SMG class (MP5, Thompson)
  ['^weapon/mosin-fire', 'service rifle 7.62x54R', -19.7, undefined, { pre: -21.5, bake: 'x3' }],   // v053-54r: the full-power bolt rifle class next to the SMLE (.303)
  // v053-54r: a semi-auto full-power rifle (SVD, 7.62x54R, 620 mm barrel, flash hider): between the Garand (-19.1, an en-bloc .30-06 battle rifle)
  // and the M40A3 (-18.2, the match sniper); the shorter, sharper crack than a bolt rifle but not a sniper's: -18.7
  ['^weapon/svd-fire', 'designated marksman rifle', -18.7, undefined, { pre: -21, bake: 'x3' }],
  ['^weapon/kar98k-fire', 'service rifle 7.92x57', -19.5, undefined, { pre: -28.5, bake: 'x3' }],      // v053-mauser: the 7.92 is a touch above the .303, but these Arisaka/Springfield masters are denser, so pre is lowered (as the m79) to land the baked file on the ladder
  ['^weapon/win21-fire', 'double shotgun', -18.1, undefined, { pre: -21, bake: 'x3' }],            // was -22.5
  // v0.700: the sawn-off a touch over the Model 21 (short barrels), the TT-33 in the pistol class, the MG 42 between the BAR and the M249
  ['^weapon/sawnoff-fire', 'sawn-off shotgun', -18.0, undefined, { pre: -23, bake: 'x3' }],
  ['^weapon/tt33-fire', 'pistol 7.62x25', -20.8, undefined, { pre: -23, bake: 'x3' }],
  ['^weapon/mg42-fire', 'machine gun 7.92x57', -18.2, undefined, { pre: -21.5, bake: 'x3' }],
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
  ['^explosive/flashbang', 'flashbang', -20],       // the limiter ceiling also fixes the -0.7 dBTP of the master (v051-loud: was -20.5; flashbang1 tops out at -19.1)
  ['^explosive/tinnitus', 'tinnitus', -22],         // was -12.9: louder than the explosion; the volume is already scaled by intensity
  ['^weapon/enbloc-ping', 'enbloc ping', -27],      // the Garand's signature cue sits ~3 LU above the handling class
  ['^weapon/(lever|round-insert|break|revolver-(open|close|cock|eject)|enbloc|thompson-mag|lewis-pan|smle-charger)', 'handling', -30],
  ['^weapon/ppsh-drum', 'handling', -30],          // 0.600 pre.1 (v053-ppsh): drum off / on
  ['^weapon/hull-eject', 'casing', -34],
  ['^weapon/(reload|magin|magout|charge|bolt|pump|lmg|rpg-load|slide|shell|firemode|dryfire|jam|unjam)', 'handling', -30],
  ['^weapon/casing', 'casing', -34],
  ['^weapon/(brass-|hull-(clack|tock|dull))', 'brass landing', -34],   // v052-underfire: the landing sound by surface sits with the old casing tinkle
  ['^weapon/impact-snap', 'impact snap', -32],   // v052-underfire: a short crack on top of a close strike (3 m); under the bullet crack's perceived level, over the casing
  ['^block/', 'bench', -30],
  // v052-world (tools/soundgen/gen-world.js): the terrain echoes sit under the distant layer they imitate (the in-game gain, at most 0.7 and falling with the reflected path, does the rest)
  ['^world/echo-pistol', 'echo pistol', -29],
  ['^world/echo-rifle', 'echo rifle', -28],
  ['^world/echo-heavy', 'echo heavy', -27],
  ['^weapon/bipod', 'handling', -30],               // v052-heavy: bipod click-thunk (tools/ballistics/gen-heavy-sounds.js)
  // gore, grenade handling, bounce and tinnitus are left as authored (gore has its own pass, tinnitus is a deliberate effect)
  // v052-gaps: the thrust striking a block (played 0.7-0.85): level with the stab into flesh, under any shot
  ['^weapon/bayonet-(wood|soil|stone|metal)', 'bayonet block hit', -29],
];
const MAX_BOOST_DB = 4;
// v052-gunfire: a 'follow' class rises exactly as much as its reference close class (the first row of that name): target = pre + lift.
const rowOf = (name) => CLASSES.find((r) => r[1] === name);
const followTarget = (opts) => { const r = rowOf(opts.ref); return opts.pre + (r[2] - r[4].pre); };
const classOf = (rel) => {
  for (const [src, name, t, boost, opts] of CLASSES) if (new RegExp(src).test(rel)) {
    const o = opts || {};
    return { name, src, target: o.bake === 'follow' ? followTarget(o) : t, maxBoost: boost || MAX_BOOST_DB, pre: o.pre, bake: o.bake || null };
  }
  return null;
};

function walk(d, f) { for (const e of fs.readdirSync(d, { withFileTypes: true })) { const p = path.join(d, e.name); e.isDirectory() ? walk(p, f) : f(p); } }

// ---- measurement
function measure(file) {
  const r = spawnSync(FFMPEG, ['-nostats', '-hide_banner', '-i', file, '-af', 'apad=whole_dur=2,ebur128=peak=true', '-f', 'null', '-'], { encoding: 'utf8', maxBuffer: 1 << 26 });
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

// stage-1 filter chain (the pre-v052 pass): gain, then the safety limiter at -2 dBFS
const stage1Af = (gain) => `volume=${gain.toFixed(2)}dB,alimiter=limit=0.794:attack=1:release=40:level=0`;

/** Gain search to the class target (or `target` given), encoded to `out` (default: the shipped file). */
function applyOne(f, target = f.cls.target, out = f.file) {
  const src = path.join(ORIG, f.rel + '.ogg');
  const before = measure(src);
  let gain = Math.min(f.cls.maxBoost, target - before.m);   // never crush a file with a big boost: a loud class target may be missed instead (reported)
  // limiter: ceiling -2 dBFS (0.794) leaves headroom for the Vorbis encoder overshoot. Positive gains are limited, not clipped, so a
  // boost can undershoot; up to 3 refinement passes add the residual (always from the original, never re-encoding a result).
  // v051-loud: when a pass under-delivers (the limiter is working, so +1 dB of gain gives well under +1 LU), the next step follows the
  // measured slope (secant) instead of adding the raw residual; up to 5 refinement passes; at the max boost it stops.
  let prev = null;
  for (let it = 0; it < 6; it++) {
    execFileSync(FFMPEG, ['-v', 'error', '-y', '-i', src, '-af', stage1Af(gain), '-ac', '1', '-ar', '44100', '-fflags', '+bitexact', '-flags:a', '+bitexact', '-c:a', 'libvorbis', '-q:a', '5', out]);
    const got = measure(out).m, err = target - got;
    if (Math.abs(err) <= 0.4) break;
    if (err > 0 && gain >= f.cls.maxBoost) break;   // capped: the target is missed, --check reports it
    let step = err;
    if (prev && err > 0 && got - prev.got > 0.05 && (got - prev.got) < 0.5 * (gain - prev.gain)) step = Math.min(6, err * (gain - prev.gain) / (got - prev.got));
    prev = { gain, got };
    gain = Math.min(f.cls.maxBoost, gain + step);
  }
  return { gain, before };
}

// ---- v052-gunfire: the bake (stage 2)
const X3_DB = 20 * Math.log10(3);           // the sound test's 300 %: three coherent voices at volume 1
const BAKE_THRESHOLD_DB = -0.8;             // limiter threshold of the bake (OpenAL's own is 0 dBFS); lowered per file until the encode is <= -1 dBTP
const TP_MAX = -1.0;

function renderFloat(src, af) {
  const b = execFileSync(FFMPEG, ['-v', 'error', '-i', src, '-af', af, '-ac', '1', '-ar', String(SR), '-f', 'f32le', '-'], { maxBuffer: 1 << 28 });
  return new Float32Array(b.buffer, b.byteOffset, b.length >> 2).slice();
}

function encodeFloat(pcm, out) {
  const r = spawnSync(FFMPEG, ['-v', 'error', '-y', '-f', 'f32le', '-ar', String(SR), '-ac', '1', '-i', 'pipe:0', '-fflags', '+bitexact', '-flags:a', '+bitexact', '-c:a', 'libvorbis', '-q:a', '5', out],
    { input: Buffer.from(pcm.buffer, pcm.byteOffset, pcm.byteLength), maxBuffer: 1 << 26 });
  if (r.status !== 0) throw new Error('encode failed: ' + (r.stderr || '').toString());
}

const scaled = (pcm, db) => { const k = Math.pow(10, db / 20), o = new Float32Array(pcm.length); for (let i = 0; i < pcm.length; i++) o[i] = pcm[i] * k; return o; };

/**
 * Stage 1 to the class's old level (gain search exactly as before, on a scratch encode), rendered as float from the master; stage 2:
 * +9.54 dB ('x3') or the follow gain through the OpenAL limiter model; encoded once to the shipped file.
 */
function applyBake(f) {
  if (flag('--stage1')) { const s = applyOne(f, f.cls.pre); return { ...s, gain2: 0, threshold: 0, grDb: 0 }; }   // the pre-bake file only (reproducibility check)
  const tmp = path.join(os.tmpdir(), 'ma-loudness-stage1-' + process.pid + '.ogg');
  const s1 = applyOne(f, f.cls.pre, tmp);
  try { fs.unlinkSync(tmp); } catch (e) { /* scratch */ }
  const pcm = renderFloat(path.join(ORIG, f.rel + '.ogg'), stage1Af(s1.gain));
  let g2 = f.cls.bake === 'x3' ? X3_DB : f.cls.target - f.cls.pre, thr = BAKE_THRESHOLD_DB, r = null, got = null;
  for (let it = 0; it < 8; it++) {
    r = OpenAL.limit(scaled(pcm, g2), SR, { thresholdDb: thr });
    encodeFloat(r.out, f.file);
    got = measure(f.file);
    if (got.tp > TP_MAX - 0.05) { thr -= got.tp - (TP_MAX - 0.05) + 0.05; continue; }
    if (f.cls.bake === 'follow') { const err = f.cls.target - got.m; if (Math.abs(err) > 0.25) { g2 += err; continue; } }
    break;
  }
  return { gain: s1.gain, before: s1.before, gain2: g2, threshold: thr, grDb: r.maxGrDb };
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
  const row = { file: f.rel, class: f.cls ? f.cls.name : '(untouched)', target: f.cls ? f.cls.target : null, before: before.m, beforeTp: before.tp, cls: f.cls };
  if (flag('--apply') && f.cls) {
    const r = f.cls.bake ? applyBake(f) : applyOne(f);
    row.gain = +r.gain.toFixed(2);
    if (f.cls.bake) { row.bake = f.cls.bake; row.gain2 = +r.gain2.toFixed(2); row.threshold = +r.threshold.toFixed(2); row.grDb = +r.grDb.toFixed(1); }
  }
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
// v052-gunfire: an 'x3' file keeps the spread the 300 % gave its variants (the limiter takes the crack, the tail gets the full +9.54 dB,
// and the variants' tails differ), so each file must lie between its old level and old level + 9.54 dB (it is baked, and not more),
// and the average of its CLASSES row must be within +-1 LU of the row's target.
const rowAvg = {};
for (const r of rows) if (r.cls && r.cls.bake === 'x3') { const v = r.after !== undefined ? r.after : r.before; (rowAvg[r.cls.src] = rowAvg[r.cls.src] || []).push(v); }
if (flag('--check') && !filter) for (const [src, v] of Object.entries(rowAvg)) {
  const c = CLASSES.find((x) => x[0] === src), a = avg(v);
  if (Math.abs(a - c[2]) > 1.0) problems.push(`${src}: average ${a.toFixed(1)} LUFS is outside the baked target ${c[2]} +-1`);
}
for (const r of rows) {
  const v = r.after !== undefined ? r.after : r.before;
  if (r.cls && r.cls.bake === 'x3') {
    if (flag('--check') && (v < r.cls.pre - 1.0 || v > r.cls.pre + X3_DB + 0.5)) problems.push(`${r.file}: ${v.toFixed(1)} LUFS is not between its pre-bake level ${r.cls.pre} and +9.54 dB`);
  } else if (r.target !== null && flag('--check') && Math.abs(v - r.target) > 1.0) problems.push(`${r.file}: ${v.toFixed(1)} LUFS is outside target ${r.target.toFixed(1)} +-1`);
  const tp = r.afterTp !== undefined ? r.afterTp : r.beforeTp;
  if (r.target !== null && flag('--check') && tp > -0.9) problems.push(`${r.file}: true peak ${tp} dBTP above -1`);
}

for (const r of rows) delete r.cls;
if (flag('--json')) console.log(JSON.stringify({ rows, classAvg, problems }, null, 1));
else {
  console.log('file'.padEnd(34) + 'class'.padEnd(20) + 'target'.padStart(7) + 'before'.padStart(8) + 'after'.padStart(8) + 'gain'.padStart(7) + 'TPafter'.padStart(9));
  for (const r of rows) console.log(r.file.padEnd(34) + r.class.padEnd(20) + String(r.target === null ? '-' : +r.target.toFixed(1)).padStart(7) + r.before.toFixed(1).padStart(8) + (r.after !== undefined ? r.after.toFixed(1) : '-').padStart(8) + (r.gain !== undefined ? String(r.gain) : '-').padStart(7) + (r.afterTp !== undefined ? String(r.afterTp) : (r.beforeTp !== undefined ? '(' + r.beforeTp + ')' : '-')).padStart(9));
  console.log('\nclass averages (max momentary LUFS):');
  for (const [k, v] of Object.entries(classAvg).sort((a, b) => a[1] - b[1])) console.log('  ' + k.padEnd(20) + v.toFixed(1));
  if (problems.length) { console.log('\nPROBLEMS:'); for (const p of problems) console.log('  ' + p); } else if (flag('--check')) console.log('\nloudness check OK');
}
process.exit(flag('--check') && problems.length ? 1 : 0);
