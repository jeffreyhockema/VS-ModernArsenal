// Generates CREDITS.md (shipped in the mod), the README sound-credits section, docs/SOUNDS.md and
// docs/reports/sounds-sourced.md from the recipes + source registry. Run via: node process.js --docs
'use strict';
const fs = require('fs'), path = require('path');
const { execFileSync } = require('child_process');
const ROOT = path.resolve(__dirname, '../..');
const ORIG = path.join(__dirname, 'loudness-orig');   // pre-loudness masters (see loudness.js)

const PURPOSE = [
  [/-fire\d$/, 'Gunshot'], [/^weapon\/suppressed/, 'Suppressed shot'], [/enbloc-ping/, 'M1 Garand en-bloc clip ping (the signature cue after the last round)'], [/enbloc-insert/, 'Garand en-bloc clip pushed in'], [/dryfire/, 'Empty-chamber click (3 variants)'],
  [/lever-open/, 'Lever down (open)'], [/lever-close/, 'Lever up (close)'], [/lever-cycle/, 'Lever cycle (open+close)'], [/round-insert/, 'Round pushed into a tube / gate / cylinder'],
  [/break-open/, 'Break-open action opened'], [/break-close/, 'Break-open action closed'], [/hull-eject/, 'Shotgun hull ejected (played for shotguns instead of the brass casing)'],
  [/revolver-open/, 'Revolver cylinder swung out'], [/revolver-close/, 'Revolver cylinder closed'], [/revolver-eject/, 'Revolver ejector rod / cases out'], [/revolver-cock/, 'Revolver hammer thumbed back (after each shot)'],
  [/ppsh-drumout/, 'PPSh-41 drum magazine unlatched and pulled down off the housing'], [/ppsh-drumin/, 'PPSh-41 drum magazine pushed up into the housing until the catch clicks'],
  [/smle-charger/, 'Lee-Enfield charger seated and the five rounds thumbed down into the magazine'], [/lewis-panoff/, 'Lewis gun pan magazine lifted off its post'], [/lewis-panon/, 'Lewis gun pan magazine dropped on and latched'], [/reload-lewis/, 'Combined Lewis gun reload (what other players hear)'], [/reload-bar/, 'Combined BAR reload (what other players hear)'], [/reload-barrett/, 'Combined Barrett reload (what other players hear)'], [/thompson-mag/, 'Thompson M1928 magazine'],
  [/reload-/, 'Combined reload (sequence of the component sounds)'], [/magout/, 'Magazine removed (reload keyframe)'],
  [/magin/, 'Magazine inserted (reload keyframe)'], [/slide-release/, 'Slide release'], [/charge-/, 'Charging handle'],
  [/bolt-open/, 'Bolt open'], [/bolt-close/, 'Bolt close'], [/bolt-cycle/, 'Bolt cycle (open+close)'],
  [/pump-back/, 'Pump back'], [/pump-forward/, 'Pump forward'], [/weapon\/pump/, 'Pump rack (back+forward)'],
  [/lmg-lid-open/, 'LMG feed cover open'], [/lmg-lid-close/, 'LMG feed cover close'], [/lmg-belt/, 'LMG belt placement'],
  [/rpg-load/, 'RPG rocket load'], [/shell-insert/, 'Shotgun shell insert'], [/firemode/, 'Fire-mode switch (3 variants)'],
  [/weapon\/jam/, 'Jam (2 variants)'], [/unjam/, 'Clear jam (2 variants)'], [/casing/, 'Brass casing'], [/hitmarker/, 'Hit tick (quiet)'],
  [/explosion/, 'Explosion'], [/flashbang/, 'Flashbang bang'], [/tinnitus/, 'Ringing after flashbang/blast (quiet, class -22 LUFS-M)'],
  [/rocket-loop/, 'Seamless looping rocket hiss'], [/explosive.pin/, 'Grenade pin pull (2 variants)'], [/bounce/, 'Grenade bounce'], [/grenade-throw/, 'Grenade throw whoosh (synthesized, 2 variants)'],
  [/m79-fire/, 'Gunshot (40 mm launcher thoomp)'], [/m79-open/, 'M79 barrel open'], [/m79-insert/, 'M79 round inserted'], [/m79-close/, 'M79 barrel close'], [/m203-open/, 'M203 launcher slide forward (open)'], [/m203-close/, 'M203 launcher slide back (locked)'], [/grenade40-dud/, '40 mm dud impact'], // v06-launchers
  [/bench-attach/, 'Gunsmith: attach part'], [/bench-repair/, 'Gunsmith: repair'],
];
const purpose = o => (PURPOSE.find(([re]) => re.test(o)) || [0, ''])[1];

function dur(file) { return +execFileSync('ffprobe', ['-v', 'error', '-show_entries', 'format=duration', '-of', 'csv=p=0', file]).toString().trim(); }

function modText(rc) {
  const ls = rc.layers.map((l, i) => {
    const bits = [];
    bits.push(`${l.t || 0}s+${l.d || 3}s`);
    if (l.r && l.r !== 1) bits.push(`pitch x${l.r}`);
    if (l.hp) bits.push(`HP ${l.hp} Hz`);
    if (l.lp) bits.push(`LP ${l.lp} Hz`);
    if (l.g !== undefined && l.g !== 1) bits.push(`gain ${l.g}`);
    if (l.at) bits.push(`placed at ${l.at}s`);
    return bits.join(', ');
  });
  const lay = rc.layers.length > 1 ? `layered/sequenced ${rc.layers.length} clips` : 'single clip';
  const g = [`${lay}`, 'converted to mono 44.1 kHz', rc.noTrim ? 'not trimmed' : 'leading silence trimmed (transient within ~2 ms)', rc.loop ? `tail crossfaded into head (${rc.loop}s) for a seamless loop` : `cosine fade-out ${rc.fade || 0.1}s`, rc.eq ? `EQ (${rc.eq})` : null, rc.sat ? 'soft tanh saturation' : null, `peak-normalized to ${rc.peak} dBFS`, 'encoded Ogg Vorbis q5'].filter(Boolean);
  return { layers: ls, general: g.join('; ') };
}

function write(R, S, LIC, OUT) {
  // packs
  const packs = new Map(); // key url -> {n, title, author, lic, url, files:Set}
  const packOf = id => {
    const s = S[id]; const key = s.url;
    if (!packs.has(key)) packs.set(key, { n: packs.size + 1, title: s.title.split(', "')[0].replace(/^"|"$/g, ''), author: s.author, lic: s.lic, url: s.url, files: new Set() });
    const p = packs.get(key); p.files.add(s.title.includes(', "') ? s.title.split(', "')[1].replace(/"?( \(real.*\))?$/, '').replace(/"$/, '') : s.title.replace(/"/g, '')); return p;
  };
  const rows = R.map(rc => {
    const used = []; const seen = new Set();
    rc.layers.forEach(l => { const p = packOf(l.s); const f = S[l.s].title.includes(', "') ? S[l.s].title.split(', "')[1].replace(/"?( \(real.*\))?$/, '').replace(/"$/, '') : S[l.s].title.replace(/"/g, ''); const k = p.n + f; if (!seen.has(k)) { seen.add(k); used.push({ p, f }); } });
    return { rc, used, m: modText(rc), d: dur(fs.existsSync(path.join(ORIG, rc.out + '.ogg')) ? path.join(ORIG, rc.out + '.ogg') : path.join(OUT, rc.out + '.ogg')) };
  });
  const link = k => `[${LIC[k].name}](${LIC[k].url})`;
  const plist = [...packs.values()].sort((a, b) => a.n - b.n);

  // ---------- CREDITS.md ----------
  let c = `# Sound credits\n\nThe weapon, handling and explosion sounds are edited versions of real recordings from openly licensed libraries. The synthesized sounds (tinnitus, the headshot and kill-confirm tones, the gore sounds and the bullet flight sounds) contain no third-party material and are listed at the end. Modifications are listed per file below. Edits: trimmed, mono 44.1 kHz, filtered/pitched/layered as noted, normalized, loudness-matched per class (gain only), converted to Ogg Vorbis.\n\nLicenses: CC0 1.0 (public domain, no attribution required but given here), CC BY 3.0 and CC BY 4.0 (attribution required; this file provides it; the mod's sounds are adapted from the originals, changes are marked per file).\n\n## Sources\n\n| Ref | Title | Author | License | URL |\n|---|---|---|---|---|\n`;
  for (const p of plist) c += `| P${p.n} | ${p.title} | ${p.author} | ${link(p.lic)} | ${p.url} |\n`;
  c += `\nFreesound items were taken from the public HQ preview files; OpenGameArt items from the original downloads.\n\n## Files\n\nFormat: file, sources used (pack ref, file name, author, license), modifications (clip start+length in the source, pitch, filters, gain, placement), then the common processing.\n\n`;
  for (const r of rows) {
    c += `### ${r.rc.out}.ogg (${r.d.toFixed(2)} s)\n`;
    r.used.forEach(u => { c += `- Source: [P${u.p.n}] ${u.p.title}, ${u.f} - ${u.p.author} - ${LIC[u.p.lic].name} - ${u.p.url}\n`; });
    c += `- Modifications: ${r.m.layers.map((x, i) => `clip ${i + 1}: ${x}`).join(' | ')}. Then: ${r.m.general}.\n\n`;
  }
  c += `### explosive/tinnitus.ogg\n- Synthesized (sine tone) by \`tools/soundgen/gen.js\`; no third-party material.\n\n\n### explosive/grenade-throw1.ogg, grenade-throw2.ogg\n- Synthesized (band-limited noise sweep) by \`tools/ballistics/gen-bayonet-sounds.js\`; no third-party material.\n\n\n### explosive/grenade40-dud1.ogg, grenade40-dud2.ogg\n- Synthesized (thunk plus inharmonic steel partials) by \`tools/ballistics/gen-bayonet-sounds.js\`; no third-party material.\n`;
  // NOT inside assets/.../sounds/: VS's sound loader decodes EVERY asset under sounds/ as Ogg, and a .md there
  // crashes the async LoadSounds thread (csogg.Page.serialno NRE) so later sounds never load. Ship it at the mod root.
  const extraPath = path.join(__dirname, 'credits-extra.md');
  if (fs.existsSync(extraPath)) c += '\n' + fs.readFileSync(extraPath, 'utf8').replace(/^\uFEFF?<!--[\s\S]*?-->\s*/, '');
  fs.writeFileSync(path.join(ROOT, 'ModernArsenal', 'CREDITS-SOUNDS.md'), c);

  // ---------- README section ----------
  let rd = `## Sound credits\n\nThe weapon, handling and explosion sounds are edited real recordings (CC0 / CC BY); the tinnitus, headshot and kill-confirm tones, the gore sounds and the bullet flight sounds are synthesized by the mod\'s own scripts. Per-file source, author, license and the edits made are in [CREDITS-SOUNDS.md](ModernArsenal/CREDITS-SOUNDS.md) (also shipped inside the mod). Rebuild with \`node tools/soundsrc/process.js\` (downloads via \`tools/soundsrc/fetch.sh\`).\n\n| Ref | Source | Author | License | Used for |\n|---|---|---|---|---|\n`;
  const usage = new Map();
  rows.forEach(r => r.used.forEach(u => { if (!usage.has(u.p.n)) usage.set(u.p.n, new Set()); usage.get(u.p.n).add(r.rc.out); }));
  const brief = set => { const a = [...set]; return a.length > 6 ? a.slice(0, 6).join(', ') + `, ... (${a.length} files)` : a.join(', '); };
  for (const p of plist) rd += `| P${p.n} | [${p.title}](${p.url}) | ${p.author} | ${link(p.lic)} | ${brief(usage.get(p.n))} |\n`;
  rd += `\nCC BY items (attribution): ${plist.filter(p => p.lic !== 'CC0').map(p => `${p.title} by ${p.author} (${LIC[p.lic].name})`).join('; ')}.\n\nModifications for every file (trim, mono 44.1 kHz, pitch, filters, layers, normalize, Ogg Vorbis) are listed in CREDITS.md.\n`;
  let readme = fs.readFileSync(path.join(ROOT, 'README.md'), 'utf8');
  const A = '<!-- SOUND-CREDITS-START -->', B = '<!-- SOUND-CREDITS-END -->';
  const block = `${A}\n${rd}${B}\n`;
  if (readme.includes(A)) readme = readme.replace(new RegExp(A + '[\\s\\S]*' + B + '(\\r?\\n)?'), block);
  else readme = readme.replace(/\s*$/, '\n\n') + block;
  fs.writeFileSync(path.join(ROOT, 'README.md'), readme);

  // ---------- docs/SOUNDS.md ----------
  let t = `# Modern Arsenal Sounds\n\nThe weapon, handling and explosion sounds are edited real recordings (CC0 / CC BY) produced by \`tools/soundsrc/process.js\` from the sources in \`tools/soundsrc/sources.js\` (download with \`tools/soundsrc/fetch.sh\`). Format: 44.1 kHz mono Ogg Vorbis (q5); gunshots/explosions peak -1 dBFS, mechanical sounds -6 dBFS, casings -9, hitmarker -8, rocket-loop -3, tinnitus as built by soundgen/gen.js; then \`tools/soundsrc/loudness.js --apply\` sets each class to its loudness target (gain plus limiter; see the Loudness section). Full attribution and per-file edits: \`ModernArsenal/CREDITS-SOUNDS.md\`.\n\nThe synthesized sounds are listed in the sections after the source packs (gore, bullet flight) and in \`CREDITS-SOUNDS.md\`; \`tools/soundgen/gen-feedback.js\` makes the headshot and kill-confirm tones, and \`tools/soundgen/gen.js\` (the old synthesizer) now only regenerates tinnitus; it refuses to overwrite sourced files unless \`--overwrite-sourced\` is passed.\n\n## Loudness\nPer-class targets (max momentary LUFS of one shot, mono) live in \`tools/soundsrc/loudness.js\`: pistol < SMG < rifle < shotgun < sniper < Barrett < RPG < explosion, every unsuppressed shot at or just under its full-scale ceiling (v051-loud, see docs/reports/v051-loudness.md: .22 -24.5, pistol -23, rifle -22.5, shotgun -21.5, Barrett -20.5, RPG -15.5, explosion -11.5), suppressed shots at least 10 LU below their unsuppressed class, handling -30, UI -31; gore, bayonet, grenade handling, tinnitus and the rocket loop have their own classes (v051: effective call-site level = file LUFS + 20 log10(volume); impacts sit under the gunshot that causes them). Run \`node tools/soundsrc/loudness.js --apply\` after process.js (delete \`tools/soundsrc/loudness-orig/\` first if process.js rebuilt the files), \`--check\` to verify (release.ps1 does), \`--restore\` to undo. Before/after table: docs/reports/ws-c.md.\n\n## Replacing a sound\nEdit its recipe in \`tools/soundsrc/recipes.js\` (source file, start time, pitch, filters) and rerun \`node tools/soundsrc/process.js <name-filter> --docs\`; or drop a mono Ogg Vorbis file with the same name over it and add the credit by hand. Keep numbered variants (\`-fire1..3\`). \`rocket-loop\` must loop seamlessly.\n\n| Asset location | Purpose | Duration (s) | Source |\n|---|---|---|---|\n`;
  const srcShort = r => r.used.map(u => `P${u.p.n} ${u.f} (${u.p.author.split(' (')[0].split(',')[0]}${u.p.author.includes(',') && u.p.n && u.p.title.startsWith('The Free') ? ' et al.' : ''}, ${LIC[u.p.lic].name})`).join(' + ');
  for (const r of rows) {
    t += `| \`modernarsenal:sounds/${r.rc.out}\` | ${purpose(r.rc.out)} | ${r.d.toFixed(2)} | ${srcShort(r)} |\n`;
    if (r.rc.out === 'weapon/hitmarker') t += '| `modernarsenal:sounds/weapon/headshot` | Headshot ding (client option) | 0.32 | synthesized, `tools/soundgen/gen-feedback.js` |\n' +
      '| `modernarsenal:sounds/weapon/killconfirm` | Kill confirm (client option) | 0.22 | synthesized, `tools/soundgen/gen-feedback.js` |\n';
  }
  t += `| \`modernarsenal:sounds/explosive/tinnitus\` | ${purpose('tinnitus')} | 3.20 | synthesized (tools/soundgen/gen.js) |\n| \`modernarsenal:sounds/explosive/grenade-throw1..2\` | ${purpose('grenade-throw')} | 0.48 | synthesized (tools/ballistics/gen-bayonet-sounds.js) |\n| \`modernarsenal:sounds/explosive/grenade40-dud1..2\` | ${purpose('grenade40-dud')} | 0.62 | synthesized (tools/ballistics/gen-bayonet-sounds.js) |\n\n## Source packs\n\n| Ref | Title | Author | License | URL |\n|---|---|---|---|---|\n`;
  for (const p of plist) t += `| P${p.n} | ${p.title} | ${p.author} | ${link(p.lic)} | ${p.url} |\n`;
  // keep the hand-written sections after the source packs (synthesized gore and bullet flight sounds)
  const old = fs.existsSync(path.join(ROOT, 'docs/SOUNDS.md')) ? fs.readFileSync(path.join(ROOT, 'docs/SOUNDS.md'), 'utf8') : '';
  const tail = old.indexOf('\n## Gore sounds');
  if (tail >= 0) t += old.slice(tail);
  fs.writeFileSync(path.join(ROOT, 'docs/SOUNDS.md'), t);

  // ---------- report ----------
  const ccby = plist.filter(p => p.lic !== 'CC0');
  const ccbyFiles = rows.filter(r => r.used.some(u => u.p.lic !== 'CC0')).map(r => r.rc.out);
  let rp = `# Sound sourcing report\n\nReal recordings replace the synthesized placeholders. ${rows.length} files are sourced, 1 (\`explosive/tinnitus\`, a sine tone) remains synthesized.\n\n## Sources used\n\n| Ref | Title | Author | License | Files |\n|---|---|---|---|---|\n`;
  for (const p of plist) rp += `| P${p.n} | [${p.title}](${p.url}) | ${p.author} | ${link(p.lic)} | ${usage.get(p.n).size} |\n`;
  rp += `\n## License caveats\n\n- Only CC0 and CC BY material is used. CC BY sources (attribution given in CREDITS.md and README): ${ccby.map(p => `${p.title} (${p.author}, ${LIC[p.lic].name})`).join('; ')}.\n- Files containing CC BY material (${ccbyFiles.length}): ${ccbyFiles.join(', ')}.\n- Freesound previews are 128 kbps MP3 (originals need a login), so mechanical/gun sounds carry one lossy generation before the Vorbis encode.\n- No CC BY-NC, CC BY-SA, custom-license sites or game rips were used. The OGA pack "gunshot sounds" (Tabasco) was not used because its page says CC0 but the bundled text says CC BY 3.0.\n- Sound IDs and exact clip offsets are in \`tools/soundsrc/recipes.js\`.\n\n## Not auditioned\nThe processing is scripted, but clip boundaries were chosen from transient analysis (\`tools/soundsrc/onsets.js\`) and the source descriptions, not by ear. Individual picks (especially the component mechanical sounds: mag out/in, pump back/forward, bolt open/close, LMG belt) may need re-timing in recipes.js after an in-game listen.\n\n## Character mapping (real weapon recordings used)\nM1911 = 1911 .45; M9 = Walther PPQ 9mm; Deagle = 1911 + S&W 642 pitched down with a low boost; MP5 = Carl Gustav M45 9mm; UMP45 = PPSh + 1911; M4A1 = AR-15; AK47 = AK-47; SCAR-H = SKS + Savage .300 BLK pitched down; R870 = Winchester Model 12; SPAS-12 = Benelli Nova; M40A3 = Tikka T3 .30-06; Barrett = Mosin + Springfield 1917 pitched down with bass boost; M249 = real M249 (Baelphazoar); RPG-7 = firework cannon + distant explosion + whoosh; suppressed = low-passed Ruger .22 / AR-15 / AK.\n`;
  fs.mkdirSync(path.join(ROOT, 'docs/reports'), { recursive: true });
  fs.writeFileSync(path.join(ROOT, 'docs/reports/sounds-sourced.md'), rp);
  console.log('docs written; packs:', plist.length);
}
module.exports = { write };
