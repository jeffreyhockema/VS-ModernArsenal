#!/usr/bin/env node
'use strict';
// v06-audio: generates handbook page 26 "Hearing and sound" and its lang keys.
//   config/handbook/26-modernarsenal-hearing.json   handbook page
//   docs/lang-keys-v06-audio.json                   its strings (merge-lang.js adds them to lang/en.json)
// The client settings labels (EarRinging, EarRingingVolume, MuffleAudio, DistantGunshotSounds) come from gen-feedback.js.
// Usage: node tools/datagen/gen-v06-audio.js
const fs = require('fs');
const path = require('path');

const ROOT = path.resolve(__dirname, '..', '..', 'ModernArsenal', 'assets', 'modernarsenal');
const DOCS = path.resolve(__dirname, '..', '..', 'docs');
const D = 'modernarsenal';
function w(rel, obj) {
  const p = path.join(ROOT, rel);
  fs.mkdirSync(path.dirname(p), { recursive: true });
  fs.writeFileSync(p, JSON.stringify(obj, null, '\t') + '\n');
}

const HB =
  '<strong>Ear ringing</strong><br>A loud, unsuppressed shot in a small closed space (a cave, a tunnel, a room with a roof) makes your ears ring. Only the first shots do: the first loud shot rings the strongest, the second about half as much, and then you get used to it and the next shots in that space do not ring. Stay out of loud enclosed gunfire for about 50 seconds and your ears recover (after about 25 seconds the next shot rings at half strength). A rifle rings louder than a pistol, and the Barrett and the RPG loudest. The same goes for other players who stand within a few blocks of the muzzle in the same enclosed space. Out in the open air, and with a suppressor, nothing rings. While the ears ring the other sounds are briefly muffled, and the same is true after a flashbang. Settings (client): <strong>EarRinging</strong>, <strong>EarRingingVolume</strong>, <strong>MuffleAudio</strong> (open them with <strong>.maconfig</strong> or the ConfigLib screen).<br><br>' +
  '<strong>Noise carries further indoors</strong><br>A shot fired in an enclosed space is heard further away by creatures: the noise radius is multiplied (default 1.4x) when you fire without a suppressor in a cave, tunnel or small room. Server setting <strong>EnclosedNoiseMult</strong> (1 turns it off).<br><br>' +
  '<strong>Distant gunshots</strong><br>Close shots sound as they always did. Beyond about 85 % of a gun\'s sound range (a pistol around 55 m, a rifle around 110 m) you hear a distant variant instead: a dull pop for pistols and SMGs, a rolling crack for rifles, shotguns and the LMG, and a deep boom for the Barrett and the RPG. Unsuppressed shots can be heard about 2.5 times as far as before (never more than 320 m), and the sound of a far shot arrives after the speed of sound: 343 m/s, so a shot 300 m away is heard almost a second after you see its muzzle flash. That makes long-range fights readable: count the delay. Suppressed shots have no distant sound and are not heard far. Server settings: <strong>DistantGunshots</strong>, <strong>DistantRangeMult</strong>, <strong>SpeedOfSoundDelay</strong>. Client setting: <strong>DistantGunshotSounds</strong> (off: only the close sound, as before).<br><br>' +
  '<strong>Why it matters</strong><br>A suppressor now means more than a lower noise radius: no ear ringing for you or the people next to you, no distant boom. A loud gun in a cave brings the creatures further. See also <a href="handbook://modernarsenal-explosives">Explosives</a> (flashbangs) and <a href="handbook://modernarsenal-server">Server settings</a>.<br>';

w('config/handbook/26-modernarsenal-hearing.json', { pageCode: 'modernarsenal-hearing', title: `${D}:handbook-hearing-title`, text: `${D}:handbook-hearing-text` });
fs.writeFileSync(path.join(DOCS, 'lang-keys-v06-audio.json'), JSON.stringify({
  'handbook-hearing-title': 'Modern Arsenal: Hearing and sound',
  'handbook-hearing-text': HB,
}, null, 2) + '\n');
console.log('v06-audio: handbook page 26 + docs/lang-keys-v06-audio.json');
