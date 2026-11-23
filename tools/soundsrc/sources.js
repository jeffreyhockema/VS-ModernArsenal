// Source registry for the sourced sounds. Every downloaded file used by process.js must be registered here
// with title / author / URL / license so CREDITS.md can be generated. Downloads live under DL (untrusted data;
// only ever read through ffmpeg).
'use strict';
const path = require('path');
const DL = process.env.SOUNDDL || require('path').join(__dirname, 'out', 'sounddl');

const LIC = {
  'CC0': { name: 'CC0 1.0', url: 'https://creativecommons.org/publicdomain/zero/1.0/' },
  'CC-BY-3.0': { name: 'CC BY 3.0', url: 'https://creativecommons.org/licenses/by/3.0/' },
  'CC-BY-4.0': { name: 'CC BY 4.0', url: 'https://creativecommons.org/licenses/by/4.0/' },
};

const S = {}; // id -> {file, title, author, url, lic}
const add = (id, o) => { S[id] = o; };

// ---- OpenGameArt: The Free Firearm Sound Library (CC0) ----
const FF_URL = 'https://opengameart.org/content/the-free-firearm-sound-library';
const FF_AUTH = 'Ben Jaszczak, Brian Nelson, Kevin Heras, Matthew Nanney (uploaded to OGA by bart)';
function ff(gun, file) {
  const id = 'ff:' + gun + '/' + file;
  if (!S[id]) add(id, { file: path.join(DL, 'oga-firearm-lib/Prepared SFX Library', gun, file + '.wav'),
    title: `The Free Firearm Sound Library, "${gun}/${file}.wav" (real firearm recording)`, author: FF_AUTH, url: FF_URL, lic: 'CC0' });
  return id;
}

// ---- OpenGameArt single packs ----
const oga = (id, dir, file, title, author, url, lic = 'CC0') =>
  add(id, { file: path.join(DL, dir, file), title, author, url, lic });
const metal = f => { const id = 'metalwood:' + f; if (!S[id]) oga(id, 'oga-metalwood', f + '.ogg', `100 CC0 metal and wood SFX, "${f}.ogg"`, 'rubberduck', 'https://opengameart.org/content/100-cc0-metal-and-wood-sfx'); return id; };
const bang = f => { const id = 'bang:' + f; if (!S[id]) oga(id, 'oga-bang', f + '.ogg', `25 CC0 bang / firework SFX, "${f}.ogg"`, 'rubberduck', 'https://opengameart.org/node/92774'); return id; };
const click = n => { const id = 'click:' + n; if (!S[id]) oga(id, 'oga-clickclips', `click${n}.wav`, `87 Clickety Clips, "click${n}.wav"`, 'OwlishMedia', 'https://opengameart.org/node/86927'); return id; };
const swish = n => { const id = 'swish:' + n; if (!S[id]) oga(id, 'oga-swishes/swishes', `swish-${n}.wav`, `Swishes Sound Pack, "swish-${n}.wav"`, 'artisticdude', 'https://opengameart.org/content/swishes-sound-pack'); return id; };
const boom = n => { const id = 'boom:' + n; if (!S[id]) oga(id, 'oga-boompack', `boom${n}.wav`, `Boom Pack 1, "boom${n}.wav"`, 'dklon', 'https://opengameart.org/content/boom-pack-1', 'CC-BY-3.0'); return id; };
oga('oga:reload-ar', 'oga-reload', 'assaultriflereload1_0.wav', 'Gun reload sounds, "assaultriflereload1.wav"', 'SpringySpringo', 'https://opengameart.org/content/gun-reload-sounds');
oga('oga:reload-gun', 'oga-reload', 'gunreload1.wav', 'Gun reload sounds, "gunreload1.wav"', 'SpringySpringo', 'https://opengameart.org/content/gun-reload-sounds');
oga('oga:shotguncock', 'oga-reload', 'shotguncock_0.wav', 'Gun reload sounds, "shotguncock.wav"', 'SpringySpringo', 'https://opengameart.org/content/gun-reload-sounds');
oga('oga:clipload1', 'oga-clipload', 'clipload1.wav', 'Gun Reload Sound Effects, "clipload1.wav"', 'BMacZero', 'https://opengameart.org/content/gun-reload-sound-effects');
oga('oga:clipload2', 'oga-clipload', 'clipload2.wav', 'Gun Reload Sound Effects, "clipload2.wav"', 'BMacZero', 'https://opengameart.org/content/gun-reload-sound-effects');
oga('oga:equipclicks', 'oga-clicks2', 'equipmentclicks.wav', 'Equipment Clicks II', 'LFA', 'https://opengameart.org/node/3782');
oga('oga:chunky', 'oga-chunky', 'chunky.mp3', 'Chunky Explosion', 'Joth', 'https://opengameart.org/content/chunky-explosion');
oga('oga:muffled', 'oga-muffled', 'muffled.wav', 'Muffled Distant Explosion', 'NenadSimic', 'https://opengameart.org/content/muffled-distant-explosion');
const eg = n => { const id = 'eg:' + n; if (!S[id]) oga(id, 'oga-impacts/Impacts', n + '.wav', `Impacts/Gun/sfx, "${n}.wav"`, 'Eldritch Grim', 'https://opengameart.org/content/impactsgunsfx'); return id; };

// ---- Freesound (public HQ previews from the CDN; see tools/soundsrc/fetch.sh) ----
const fsn = (id, user, title, lic) => add('fs:' + id, { file: path.join(DL, 'freesound', id + '.mp3'), title: `"${title}"`, author: user, url: `https://freesound.org/people/${user}/sounds/${id}/`, lic });
fsn(432141, 'MaximBomba', 'Rifle-or-shotgun-reload.wav', 'CC0');
fsn(396331, 'nioczkus', '1911 Reload', 'CC0');
fsn(787669, 'SecureSubset', 'Gun Reload', 'CC0');
fsn(370344, 'Zott820', 'Pump Action Shotgun Cycle', 'CC0');
fsn(370345, 'Zott820', 'Mosin Nagant Bolt Action Cycle', 'CC0');
fsn(613801, 'Krovi', 'Shotgun Rack Sample.wav', 'CC0');
fsn(233320, 'ngphil22', 'Pistol slide release.mp3', 'CC0');
fsn(609587, 'unfa', 'Grenade Explosion SFX (medium-sized, meaty, realistic)', 'CC0');
fsn(171106, 'qubodup', 'Rocket Flight Loop', 'CC0');
fsn(398283, 'FlashTrauma', 'Explosion', 'CC0');
fsn(262598, 'ricexzeeb', 'Gun Cocking Sound.wav', 'CC0');
fsn(263459, 'rammbostein', 'Mosin Nagant Bolt.wav', 'CC0');
fsn(490309, 'Nox_Sound', 'Foley_Ammo_Bullet_Shell_Concrete_Drop_Sequence_Mono.wav', 'CC0');
fsn(256912, 'Kodack', 'Assault Rifle Reload', 'CC0');
fsn(387240, 'nettimato', 'chain', 'CC0');
fsn(685445, 'natures.secret', 'Pistol Hand Gun Mag Insert & Cock Back Load (Mono)', 'CC-BY-4.0');
fsn(93837, 'CGEffex', 'Grenade pin pull.flac', 'CC-BY-4.0');
fsn(466453, 'Patrick_Corra', 'Grenade bouncing', 'CC-BY-4.0');
fsn(161622, 'ryanconway', 'Grenade Throw', 'CC-BY-4.0');
fsn(568007, 'Baelphazoar', '249 single shot.wav', 'CC-BY-4.0');
fsn(568008, 'Baelphazoar', '249 short burst.wav', 'CC-BY-4.0');
fsn(387482, 'CosmicEmbers', 'empty-gun-failure-to-fire-trigger-pull.wav', 'CC-BY-3.0');
fsn(213607, 'Dpoggioli', 'Ammo Pick-Up', 'CC-BY-4.0');


// ---- v06g gun pack: extra Freesound clips (CC0 or CC BY only). Downloaded by the v06g block of fetch.sh into DLG/freesound ----
const DLG = process.env.SOUNDDL_V06G || require('path').join(require('os').tmpdir(), 'ma-v06g-sounddl');
const fsg = (id, user, title, lic, userSlug) => add('fs:' + id, { file: path.join(DLG, 'freesound', id + '.mp3'), title: '"' + title + '"', author: user, url: 'https://freesound.org/people/' + (userSlug || user) + '/sounds/' + id + '/', lic });
const SERO_SLUG = 'ser%C3%B8ut%C5%8Dnin--depriv%C9%99d';
fsg(698492, 'smill.and.welson', 'Marlin 1894 Lever Open Empty (2).ogg', 'CC-BY-4.0');
fsg(698487, 'smill.and.welson', 'Marlin 1894 Lever Close (2).ogg', 'CC-BY-4.0');
fsg(858556, 'smill.and.welson', 'Stoeger Coach Gun Break (2) Release', 'CC-BY-4.0');
fsg(858557, 'smill.and.welson', 'Stoeger Coach Gun Break (3) Close', 'CC-BY-4.0');
fsg(880305, 'smill.and.welson', 'M1928 Mag Out (2)', 'CC-BY-4.0');
fsg(880302, 'smill.and.welson', 'M1928 Mag In (3)', 'CC-BY-4.0');
fsg(523402, 'C-V', 'Lever action cocking 2.wav', 'CC0');
fsg(706980, 'JesterWhoo', 'Realoding a 30-30 Rifle. OWI.wav', 'CC0');
fsg(725398, 'serøutōnin--deprivəd', 'An M1 Garand clip being ejected w/ ping', 'CC0', SERO_SLUG);
fsg(725399, 'serøutōnin--deprivəd', 'An M1 Garand being reloaded while empty; full sequence', 'CC0', SERO_SLUG);
fsg(177863, 'Dredile', 'Clean Revolver Reload', 'CC0');
fsg(693125, 'serøutōnin--deprivəd', '22lr Revolver ejecting bullets from cylinder', 'CC0', SERO_SLUG);
fsg(240698, 'ajoyce86', 'Revolver Cocking.wav', 'CC0');
fsg(52202, 'sentryx86', 'Single Barreled Shotgun Loading.wav', 'CC0');
fsg(436070, 'rammbostein', '12 Gauge Shell drop', 'CC0');
fsg(773860, 'MrGungus', '12 guage shotgun shell drop', 'CC0');
fsg(431830, 'moosegravy', 'Loading bullets into Sauer 404 mag.wav', 'CC0');

module.exports = { S, LIC, DL, ff, metal, bang, click, swish, boom, eg };
