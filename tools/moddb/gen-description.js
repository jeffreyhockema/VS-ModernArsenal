// Builds the ModDB page description: docs/moddb-description.html (paste into the ModDB editor's source/HTML view)
// and docs/moddb-description.md (plain fallback). Same layout family as the Backrooms: Survival Story page.
//   node tools/moddb/gen-description.js [--img-base <url ending in />]
// Images are referenced from IMG_BASE + <file in docs/moddb/img/>. ModDB cannot see local files, so the images must be
// hosted somewhere public first (the Backrooms page uses raw.githubusercontent.com of its public repo).
'use strict';
const fs = require('fs');
const path = require('path');

const ROOT = path.join(__dirname, '..', '..');
const arg = (k, d) => { const i = process.argv.indexOf(k); return i > 0 ? process.argv[i + 1] : d; };
// public GitHub repo the page links to (README, changelog, issues) and serves the images from; same setup as Backrooms
const REPO = arg('--repo', 'jeffreyhockema/VS-ModernArsenal');
const IMG_BASE = arg('--img-base', `https://raw.githubusercontent.com/${REPO}/main/docs/moddb/img/`);
const GH = `https://github.com/${REPO}`;
const modinfo = JSON.parse(fs.readFileSync(path.join(ROOT, 'ModernArsenal', 'modinfo.json'), 'utf8'));
const VERSION = modinfo.version;
const BACKROOMS = 'https://mods.vintagestory.at/backrooms';
const imgDir = path.join(ROOT, 'docs', 'moddb', 'img');
const have = (f) => fs.existsSync(path.join(imgDir, f));

// ---------------------------------------------------------------- palette (gunmetal, olive drab, brass)
const C = {
  text: '#23251f', soft: '#4b4e44', mute: '#6b6e62', page: '#fbfaf5', line: '#dcd8c8',
  dark: '#22261f', brass: '#d9a84a', brassSoft: '#fbf1da', brassLine: '#e2c27c', card: '#f4f2e9', cardLine: '#e3dfcf',
  warn: '#fff1d6', warnLine: '#e0a93a', warnHead: '#e7a537',
};
const S = {
  wrap: `max-width: 1080px; margin: 0 auto; font-family: Inter, 'Segoe UI', Roboto, Helvetica, Arial, sans-serif; font-size: 16.5px; line-height: 1.65; color: ${C.text}; background: ${C.page}; border: 1px solid ${C.line}; border-radius: 16px; overflow: hidden; box-shadow: 0 10px 30px rgba(0,0,0,0.07);`,
  img: 'display: block; width: 100%; height: auto;',
  box: `margin: 20px 32px; background: #ffffff; border: 1px solid ${C.line}; border-radius: 12px; overflow: hidden;`,
  head: `padding: 12px 20px; background: ${C.dark}; color: ${C.brass}; font-weight: 800; font-size: 1.05em; letter-spacing: 0.02em; border-left: 6px solid ${C.brass};`,
  card: `flex: 1 1 calc(33.333% - 10px); min-width: 240px; background: ${C.card}; border: 1px solid ${C.cardLine}; border-radius: 10px; overflow: hidden;`,
  card2: `flex: 1 1 calc(50% - 7px); min-width: 260px; background: ${C.card}; border: 1px solid ${C.cardLine}; border-radius: 10px; overflow: hidden;`,
  cap: 'padding: 10px 12px; font-size: 0.92em;',
  td: `padding: 8px 14px; border-bottom: 1px solid ${C.cardLine};`,
};
const esc = (s) => s; // content below is authored HTML

const img = (f, alt, extra = '') => have(f) || process.argv.includes('--all-images')
  ? `<img style="${S.img}${extra}" src="${IMG_BASE}${f}" alt="${alt}" width="1280">` : '';
const shotCard = (f, title, text, style = S.card) => (have(f) || process.argv.includes('--all-images'))
  ? `<div style="${style}">${img(f, title)}<div style="${S.cap}"><strong>${title}</strong><br>${text}</div></div>` : '';
const textCard = (title, text) => `<div style="${S.card2} padding: 12px 14px;"><strong>${title}</strong> ${text}</div>`;
const section = (title, body) => `<div style="${S.box}">\n<div style="${S.head}">${title}</div>\n${body}\n</div>`;
const grid = (cards, pad = '16px 20px') => `<div style="padding: ${pad}; display: flex; flex-wrap: wrap; gap: 14px;">\n${cards.filter(Boolean).join('\n')}\n</div>`;
const para = (html) => `<div style="padding: 18px 20px 4px;">${html}</div>`;
const p = (html, m = '0 0 12px') => `<p style="margin: ${m};">${html}</p>`;
const tile = (big, small) => `<div style="flex: 1 1 calc(25% - 9px); min-width: 150px; background: ${C.dark}; color: ${C.brass}; border-radius: 12px; padding: 14px 16px; text-align: center;"><div style="font-size: 1.9em; font-weight: 800; line-height: 1.1;">${big}</div><div style="font-size: 0.9em; color: #e9e4d2; margin-top: 4px;">${small}</div></div>`;
const btn = (href, label, primary) => `<a style="flex: 1 1 calc(25% - 8px); min-width: 180px; display: block; text-align: center; padding: 11px 14px; background: ${primary ? C.brass : C.brassSoft}; color: ${C.dark}; border-radius: 10px; font-weight: ${primary ? 700 : 600}; text-decoration: none; border: 1px solid ${C.brassLine};" href="${href}" target="_blank" rel="noopener">${label}</a>`;
const table = (head, rows, widths = []) => `<table style="border-collapse: collapse; width: 100%; font-size: 0.95em;">\n<thead><tr style="background: ${C.dark}; color: ${C.brass};">${head.map((h, i) => `<th style="text-align: left; padding: 10px 14px;${widths[i] ? ` width: ${widths[i]};` : ''}">${h}</th>`).join('')}</tr></thead>\n<tbody>\n${rows.map((r) => `<tr>${r.map((c) => `<td style="${S.td}">${c}</td>`).join('')}</tr>`).join('\n')}\n</tbody>\n</table>`;

// ---------------------------------------------------------------- content
const GUNS = [
  ['M1911', 'Pistol', '.45 ACP', 'Iron'], ['M9 Beretta', 'Pistol', '9mm', 'Iron'], ['Desert Eagle', 'Pistol', '.50 AE', 'Steel'],
  ['MP5', 'Submachine gun', '9mm', 'Iron'], ['UMP45', 'Submachine gun', '.45 ACP', 'Iron'],
  ['M4A1', 'Rifle', '5.56x45', 'Steel'], ['AK-47', 'Rifle', '7.62x39', 'Iron'], ['SCAR-H', 'Battle rifle', '7.62x51', 'Steel'],
  ['Remington 870', 'Shotgun', '12 gauge', 'Iron'], ['SPAS-12', 'Shotgun', '12 gauge', 'Steel'],
  ['M40A3', 'Bolt-action sniper', '7.62x51', 'Steel'], ['Barrett M82', 'Anti-materiel rifle', '.50 BMG', 'Steel'],
  ['M249 SAW', 'Light machine gun', '5.56x45', 'Steel'], ['RPG-7', 'Rocket launcher', 'PG-7V rocket', 'Steel'],
];

const out = [];
out.push(`<div style="${S.wrap}">`);
out.push(img('hero.jpg', 'Modern Arsenal'));

// ---- intro
out.push(`<div style="padding: 28px 32px 8px;">`);
out.push(`<p style="margin: 0 0 8px; font-size: 1.65em; font-weight: 700; line-height: 1.2; letter-spacing: -0.01em;">Steel, powder and patience.</p>`);
out.push(`<p style="margin: 0 0 14px; font-size: 1.1em; color: ${C.soft};">Fourteen modern firearms, grenades and a rocket launcher for Vintage Story, forged from the iron, steel, brass and blasting powder you already know. Every round is a real round: real bullet weights, real muzzle velocities, real drop and drag at true 1:1 scale, and spent brass you can reload by hand when the world runs out of factories.</p>`);
out.push(`<p style="margin: 0 0 18px; font-size: 1.1em; font-weight: 600;">Not a power fantasy. A late-game tool you build, feed and maintain like everything else you own.</p>`);
out.push(`<div style="display: flex; flex-wrap: wrap; gap: 12px; margin: 0 0 16px;">`);
out.push([tile('14', 'guns, pistols to an RPG'), tile('33', 'real, sourced loads'), tile('1 : 1', 'simulated ballistics'), tile('9', 'calibers, 9mm to .50 BMG')].join('\n'));
out.push(`</div>`);
out.push(`<div style="display: flex; flex-wrap: wrap; gap: 10px; margin: 0 0 8px;">`);
out.push([btn(`${GH}#readme`, 'Player guide', true), btn(`${GH}/blob/main/CHANGELOG.md`, 'Changelog'), btn(`${GH}/issues`, 'Report a bug'), btn(BACKROOMS, 'Backrooms: Survival Story')].join('\n'));
out.push(`</div>`);
out.push(`<p style="margin: 10px 0 0; font-size: 0.92em; color: ${C.mute};"><strong>Requires Vintage Story 1.22.7.</strong> Install on the server and on every client, with the same version for everyone. No other mods required.</p>`);
out.push(`</div>`);

// ---- pre-release notice
out.push(`<div style="margin: 20px 32px; background: ${C.warn}; border: 1px solid ${C.warnLine}; border-radius: 12px; overflow: hidden;">`);
out.push(`<div style="padding: 12px 20px; background: ${C.warnHead}; color: ${C.dark}; font-weight: 800; font-size: 1.05em; letter-spacing: 0.02em;">Early pre-release ${VERSION}, for testers</div>`);
out.push(`<div style="padding: 14px 20px 6px;">`);
out.push(p(`This is the <strong>first public build</strong>. Everything on this page is in it and works, but it has been played by very few people so far. Please treat it as a test version:`));
out.push(`<ul style="margin: 0 0 12px; padding-left: 22px;">
<li style="margin-bottom: 6px;"><strong>Back up your world</strong> before adding it, and expect bugs, rough edges and balance changes between pre-releases.</li>
<li style="margin-bottom: 6px;"><strong>Multiplayer has had very little testing.</strong> Everything is server-authoritative and built for it, but please report anything odd on servers: desync, lag with many shooters, other players' shots or poses.</li>
<li style="margin-bottom: 6px;"><strong>Translations are machine-drafted</strong> (German, French, Spanish, Russian, Brazilian Portuguese, Polish, Simplified Chinese). Corrections are very welcome.</li>
<li style="margin-bottom: 6px;">Saves and settings are meant to carry over to later versions, but no promise can be made until 1.0.</li>
</ul>`);
out.push(p(`Bug reports (<a style="color: ${C.dark}; font-weight: 700;" href="${GH}/issues" target="_blank" rel="noopener">on GitHub</a> or in the comments), screenshots and balance opinions shape the next versions directly.`, '0 0 8px'));
out.push(`</div></div>`);

// ---- ballistics
out.push(section('Ballistics, for real', [
  para(p(`Every bullet and every buckshot pellet is <strong>simulated in flight</strong>: its real muzzle velocity, gravity and air drag from published G1/G7 drag tables and ballistic coefficients, at Vintage Story's own 1 block = 1 metre. Checked against published trajectory tables, the in-game flight lands within about 1 % on velocity and drop out to 1,000 yards. Hits land when the bullet arrives, so you lead moving targets at range, and damage comes from the energy the bullet still carries.`)),
  grid([
    shotCard('02-long-range.jpg', 'Hold over, or dial it in', 'Iron sights are zeroed at 100 m, red dots at 50 m. Scopes and the ACOG dial their zero with PageUp / PageDown, out to 1,000 m on the Barrett. Gentle world wind drifts bullets at long range.'),
    shotCard('03-tracers.jpg', 'Tracers on the real arc', 'Tracer rounds glow red, or green for the Russian 7.62x39, and follow the true trajectory. Supersonic rounds crack past your ears; subsonic ones only whiz.'),
    shotCard('04-penetration.jpg', 'Walls are not cover', 'Rounds pass through planks, glass, leaves and bodies by the energy they carry, and ricochet off stone and metal at shallow angles. A 9mm stops in a plank wall; a .50 BMG goes through several.'),
    shotCard('05-shotgun.jpg', 'Real buckshot', '9 pellets of 00 or 27 of #4 per shell, in a real choke pattern: about 0.3 m at 10 m from the SPAS-12. Slugs fly as one.'),
  ]),
  para(p(`<strong>Hits are precise.</strong> Vintage Story's hitboxes are upright boxes, often far bigger than the creature: the polar bear's is 2.9 blocks tall. Here a bullet must strike the creature's actual model in its current pose, so a round over a bear's back flies on and hits what is behind it, and a headshot is a hit on the head. This works for creatures from other mods too.`, '0 0 12px') +
    p(`Gun damage up close is the same as a hand-tuned shooter; servers that prefer it can switch back to instant hitscan shots with one setting.`, '0 0 8px')),
].join('\n')));

// ---- ammunition & handloading
out.push(section('Ammunition and handloading', [
  para(p(`<strong>33 real loads across 9 calibers</strong>, each with its real bullet weight, velocity and ballistic coefficient and a cited source: M855 and M193, 77 grain match, M80 ball and the M118LR long-range load, M33 ball and M2 armour-piercing .50 BMG, 00 and #4 buckshot, the Foster slug, 147 grain subsonic 9mm, .45 ACP +P and more. Armour-piercing, hollow-point and incendiary rounds work against Vintage Story's armour tiers.`)),
  grid([
    shotCard('06-handloading.jpg', 'Reload your brass', 'Fired cases come back to your inventory. Priming compound from cinnabar, saltpeter and sulfur, primers in six sizes, real powder charges in grains, lead by bullet weight, a reloading press and a bullet mould.'),
    shotCard('17-ammunition.jpg', 'Brass wears out', 'Cases go once-fired, worn, tired, then scrap, after about as many reloads as the real thing. Military steel-cased 7.62x39 is Berdan-primed and cannot be reloaded; the brass-cased load can.'),
    shotCard('07-ballistics-handbook.jpg', 'The numbers are in the book', 'The handbook has a Ballistics and loads page with velocity, energy and drop tables for every load, and a full handloading guide.'),
  ]),
].join('\n')));

// ---- the arsenal
out.push(section('The arsenal', [
  para(p(`Forge barrels, receivers and firing mechanisms from iron or steel on the anvil, craft stocks, grips and lenses, then lay the parts out like the gun in the crafting grid. Or find a rusted one in a ruin and restore it at the bench.`)),
  table(['Gun', 'Type', 'Caliber', 'Tier'], GUNS.map((g) => [`<strong>${g[0]}</strong>`, g[1], g[2], g[3]]), ['26%', '30%', '24%', '20%']),
  `<p style="margin: 12px 20px 14px; font-size: 0.92em; color: ${C.mute};">Plus frag grenades and flashbangs (cook the fuse), seven attachments and eight camo finishes.</p>`,
].join('\n')));

// ---- in your hands
out.push(section('In your hands', grid([
  shotCard('01-first-person.jpg', 'Gloved first-person arms', 'Hands that hold, load, charge, inspect and unjam every gun, with sleeves that take the colour of what you wear.'),
  shotCard('10-grenade.jpg', 'Pull the pin', 'Hold to pull the pin and cook the fuse, release to throw. Hold too long and you will regret it.'),
  shotCard('13-pistol-night.jpg', 'A proper grip', 'Two-handed pistol grip, recoil, sway and bob; muzzle flash lights the room around you.'),
  shotCard('14-third-person.jpg', 'Other players see it too', 'Shouldered two-handed poses for hold, aim, sprint and reload in third person.'),
  shotCard('11-rpg-reload.jpg', 'The whole rocket', 'An accurate PG-7V round, loaded from the muzzle; its flame and smoke trail come off the tail in flight.'),
  shotCard('12-blast-debris.jpg', 'Soft cover does not last', 'Explosions break soil, sand, wood, leaves and glass and throw the pieces; stone, ore and metal hold. Containers and land claims are always safe.'),
])));

// ---- workshop
out.push(section('The workshop', grid([
  shotCard('08-gunsmith-bench.jpg', 'The Gunsmith Bench', 'Red dot, ACOG, scope, suppressor, extended magazine, foregrip and laser, with before-and-after stats. Repairs, restoration and finishes.'),
  shotCard('09-gun-racks.jpg', 'Show them off', 'Wall-mounted gun racks, and eight camo finishes from the bench.'),
  shotCard('15-rusted-find.jpg', 'Finds from the old world', 'Rusted guns and parts turn up in ruins. Restore them at the bench instead of building from scratch.'),
])));

// ---- wear & maintenance + gore
out.push(section('Grounded survival', grid([
  textCard('Guns wear and jam.', 'Every shot costs durability, and a worn gun jams more often. Clearing a jam takes a moment you may not have. A broken gun is never destroyed, only repaired.'),
  textCard('Noise travels.', 'Gunshots carry and draw creatures from far away. A suppressor and subsonic rounds keep you quiet.'),
  textCard('Strong but costly.', 'Guns are late-game: steel parts, brass, lead and powder. One rifle round costs real powder; a .50 BMG costs a lot of it.'),
  textCard('Little on screen.', 'No pop-up text in normal play. Jams, empty magazines and fire modes show on the ammo counter and through sound and the gun itself.'),
], '18px 20px')));

out.push(section('Gore (optional)', [
  grid([shotCard('16-gore.jpg', 'Wounds that stay', 'Bullet wounds stay where they hit, on every creature, with blood in each creature\'s own fluid.', S.card2),
    `<div style="${S.card2} padding: 12px 14px;"><p style="margin: 0 0 10px;">Blood, wounds and bullet holes, heads that burst under a .50 BMG and limbs taken by explosions, harvestable gibs. <strong>Creatures only: players bleed but are never dismembered.</strong></p><p style="margin: 0;">Every player picks a gore level (off, reduced or full) in the settings, and servers can cap or switch it off. Gore-free play is a first-class option; bullet holes in blocks stay either way.</p></div>`]),
].join('\n')));

// ---- Backrooms
out.push(`<div style="margin: 20px 32px; background: ${C.dark}; color: #efe9d6; border: 1px solid #14160f; border-radius: 12px; overflow: hidden;">`);
out.push(`<div style="padding: 12px 20px; background: #f3d56b; color: #2b2722; font-weight: 800; font-size: 1.05em; letter-spacing: 0.02em;">Also by us: Backrooms: Survival Story</div>`);
out.push(`<div style="display: flex; flex-wrap: wrap; align-items: center;">`);
if (have('18-backrooms.jpg')) out.push(`<img style="display: block; flex: 1 1 320px; max-width: 100%; height: auto;" src="${IMG_BASE}18-backrooms.jpg" alt="Modern Arsenal in the Backrooms" width="640">`);
out.push(`<div style="flex: 1 1 320px; padding: 16px 20px;">`);
out.push(p(`<strong>Wake up in the Backrooms with nothing.</strong> A complete survival game built on Vintage Story's own systems, moved into a building with no outside: dozens of levels, the creatures that live in them, and a world you learn to survive in.`));
out.push(p(`The two mods work together. Every Backrooms creature has a Modern Arsenal body map: heads, limbs and weak spots for precise hits, and the right debris, so paper and clay creatures throw paper and clay instead of blood.`));
out.push(`<p style="margin: 0 0 4px;"><a style="display: inline-block; padding: 9px 16px; background: #f3d56b; color: #2b2722; border-radius: 10px; font-weight: 700; text-decoration: none;" href="${BACKROOMS}" target="_blank" rel="noopener">Backrooms: Survival Story on ModDB</a></p>`);
out.push(`</div></div></div>`);

// ---- getting started
out.push(section('Getting started', `<div style="padding: 18px 20px; display: flex; flex-wrap: wrap; gap: 20px; align-items: flex-start;">
<div style="flex: 1 1 320px; min-width: 260px;">
<ol style="margin: 0; padding-left: 22px;">
<li style="margin-bottom: 8px;">Install on the server and every client (same version for everyone).</li>
<li style="margin-bottom: 8px;"><strong>Get a gun:</strong> buy an M1911 from a survival goods trader, restore a rusted gun from a ruin at a Gunsmith Bench, or forge the parts and craft one.</li>
<li style="margin-bottom: 8px;"><strong>Feed it:</strong> a casing ingot, a lead ingot and blasting powder make a batch of rounds; later, reload your own brass.</li>
<li style="margin-bottom: 8px;">Press <strong>H</strong> and read the <strong>Modern Arsenal</strong> guide pages. Testers in creative mode can open the test menu with <strong>F8</strong> to try everything at once.</li>
</ol>
</div>
<div style="flex: 1 1 320px; min-width: 260px; background: ${C.brassSoft}; border-left: 5px solid ${C.brass}; border-radius: 10px; padding: 12px 16px;">
<p style="margin: 0 0 8px; font-weight: 700;">Controls (all rebindable, only while you hold a gun)</p>
<table style="border-collapse: collapse; width: 100%; font-size: 0.95em;"><tbody>
${[['Fire / aim', 'Left / right mouse'], ['Reload, clear a jam', 'R'], ['Fire mode', 'B'], ['Ammo type (next reload)', 'N'], ['Inspect', 'I'], ['Zero a scope or ACOG', 'PageUp / PageDown'], ['Grenade', 'Hold right mouse, release to throw'], ['Use a block with a gun in hand', 'Sneak + right mouse']]
    .map(([a, b]) => `<tr><td style="padding: 5px 8px 5px 0; vertical-align: top;"><strong>${a}</strong></td><td style="padding: 5px 0; vertical-align: top;">${b}</td></tr>`).join('\n')}
</tbody></table>
</div>
</div>`));

// ---- server settings
out.push(section('For server owners', para(
  p(`Everything is server-authoritative and configurable in <strong>ModConfig/modernarsenal.json</strong>, with <strong>/arsenal config</strong> to change a setting live and <strong>/arsenal status</strong> to show them. The ones most servers touch:`) +
  `<ul style="margin: 0 0 12px; padding-left: 22px;">
<li style="margin-bottom: 4px;"><strong>Damage:</strong> global and player damage multipliers, headshots, PvP-friendly presets in the README.</li>
<li style="margin-bottom: 4px;"><strong>BallisticsMode</strong> (realistic or hitscan), <strong>PreciseHits</strong>, <strong>BallisticWind</strong>.</li>
<li style="margin-bottom: 4px;"><strong>ExplosionBlockDamage</strong> (off, material or all), with containers, claims and reinforced blocks always protected.</li>
<li style="margin-bottom: 4px;">Jamming, durability, noise attraction, casing recovery, disabled guns, per-gun overrides, ruin loot and the gore cap.</li>
</ul>`)));

// ---- notes & credits
out.push(`<div style="margin: 20px 32px 24px;">
<div class="spoiler" style="margin: 0; border: 1px solid ${C.line}; border-radius: 12px; overflow: hidden; background: ${C.page};">
<div class="spoiler-toggle" style="padding: 12px 20px; background: #ebe6d2; font-weight: 700; font-size: 1em; color: ${C.dark};">Notes and credits</div>
<div class="spoiler-text" style="padding: 14px 20px 6px;">
<ul style="margin: 0 0 10px; padding-left: 22px;">
<li>Built for Vintage Story 1.22.7. Version ${VERSION} is an early pre-release for testers.</li>
<li>Ballistic data comes from manufacturer and military publications (Federal, Hornady, Speer, Sierra, Nosler, Lapua, Nammo and others); a handful of loads with no real-world equivalent are marked as estimates in the files.</li>
<li>Sounds are CC0 and CC-BY recordings, credited per file in CREDITS-SOUNDS.md inside the download.</li>
<li>Open source (<a href="${GH}" target="_blank" rel="noopener">GitHub</a>): the code is GPL-3.0, and the models, textures, sounds and text are CC BY-SA 4.0.</li>
<li>Translations into seven languages are machine-drafted for now; native corrections are welcome.</li>
<li>Yes, this was "Built by AI", but it didn't do it alone.</li>
</ul>
</div>
</div>
<p style="margin: 16px 0 0; text-align: center; color: ${C.mute}; font-size: 0.95em;">Bug reports, screenshots of your builds and opinions on the balance are very welcome.</p>
</div>`);
out.push(`</div>`);

const html = out.filter(Boolean).join('\n');
fs.writeFileSync(path.join(ROOT, 'docs', 'moddb-description.html'), html.replace(/\r?\n/g, '\n'));
const missing = ['hero.jpg', ...['01-first-person', '02-long-range', '03-tracers', '04-penetration', '05-shotgun', '06-handloading', '07-ballistics-handbook', '08-gunsmith-bench', '09-gun-racks', '10-grenade', '11-rpg-reload', '12-blast-debris', '13-pistol-night', '14-third-person', '15-rusted-find', '16-gore', '17-ammunition', '18-backrooms'].map((n) => n + '.jpg')].filter((f) => !have(f));
console.log(`docs/moddb-description.html: ${html.length} chars, version ${VERSION}, images from ${IMG_BASE}`);
if (missing.length) console.log('images not in docs/moddb/img (their cards are left out): ' + missing.join(', '));
