#!/usr/bin/env node
'use strict';
// v06-feedback: handbook page 25 "Reading your shots" (precise hits and the hit / miss cues) and its lang keys.
//   config/handbook/25-modernarsenal-feedback.json   the page (pageCode modernarsenal-feedback)
//   docs/lang-keys-v06-feedback.json                 title + text (merged into lang/en.json by merge-lang.js)
// Usage: node tools/datagen/gen-v06-feedback.js   (run after gen-guide.js; then merge-lang.js)
const fs = require('fs');
const path = require('path');

const ROOT = path.resolve(__dirname, '..', '..');
const MOD = path.join(ROOT, 'ModernArsenal', 'assets', 'modernarsenal');
const D = 'modernarsenal';
const page = (code, text) => `<a href="handbook://${code}">${text}</a>`;
const H = (t) => `<strong>${t}</strong><br>`;
const P = (...t) => t.join('') + '<br><br>';
const BR = '<br>';

const text =
  P('Bullets in Modern Arsenal fly, drop and drift, and they hit what they really touch. The game gives you no on-screen verdict, only what you would see and hear, so here is how to read it.') +
  H('Precise hits') +
  P('A bullet must strike the creature’s body, not the invisible box the game uses to select it. That box is bigger than the animal: it is taller than a bear’s back, wider than a deer’s legs, and it never bends with the pose. A shot that crosses the box but passes over the back, under the belly or between the legs flies on and lands in whatever is behind. That is not a bug; it is what makes headshots mean something. The head, body and limbs are real parts: a shot that hits the head is a headshot.') +
  H('A hit') +
  P('The bullet arrives, and you get all of these together: the hit tick at the crosshair (you can turn it off), a quiet dull thud from the creature, and a small puff on its body at the exact spot (blood and spray with gore on, fur and dust with gore off). Kills and headshots add the usual sounds.') +
  H('A miss') +
  P('No tick, no thud, no blood. Look past the target instead: every bullet that strikes a block kicks up a puff where it lands, made of what it hit. Dust for soil and sand, chips for wood, sparks and dust for stone and metal, a splash on water, leaf bits in foliage, a white puff in snow. The puff grows and stays a little longer the farther away it is, so a miss at 200 m still shows in your scope. It is also timed with the bullet: at long range it appears a moment after you fire, because the bullet needs that long to get there.') +
  H('Correcting a shot') +
  P('Read the puff against the target. Puff above or behind: you are high, aim lower. Puff short: the bullet dropped, aim higher at distance. Puff to one side: wind or your aim. If a creature stands in front of a wall and you see the puff on the wall and nothing on the creature, the bullet passed it. Hit the middle of the body, not the edge of the shape you see, because a small error shifts a shot off a thin animal.') +
  H('Smoke') +
  P('Muzzle smoke, rocket trails and impact dust are now soft round puffs that drift with the wind and hang around for a second or two; a long burst leaves a thin haze. If you prefer the old square smoke, turn off Soft round smoke in the settings.') +
  H('Settings') +
P('Client settings (open them with .maconfig, or ConfigLib): Hitmarker, Far impact puffs, Soft round smoke, Body hit thud volume, Suppression effect (0 = off; the camera shake setting also scales the flinch), Close impact fragments and Brass sounds by surface. Server admins: PreciseHits switches precise hits on or off, and HitForgiveness sets how near a miss can pass a limb and still count (see ', page('modernarsenal-server', 'Server settings'), '). Gore settings are on the ', page('modernarsenal-gore', 'gore page'), '. Under fire: when another player’s bullet passes within about 3 m of your head, or an explosion goes off near you, the screen edges darken a little and your view flinches for a quarter of a second (at most 1.5 degrees, and it always comes back). Several rounds in a row build it up and it fades with a half-life of 3 seconds. Rifle rounds count more than pistol rounds, a .50 BMG most, a buckshot pellet barely. It is only what you see: your aim, spread and damage are not touched, and your own shots never do it. A bullet that strikes a block within 3 m of you also throws a few fragments toward you (clods, splinters, chips and sparks, snow, splash) with a sharp snap on top of the impact sound, and ejected cases and hulls ring on stone and metal, tick on wood, thud on soil, sand and snow and plop in water.');

fs.mkdirSync(path.join(MOD, 'config', 'handbook'), { recursive: true });
fs.writeFileSync(path.join(MOD, 'config', 'handbook', '25-modernarsenal-feedback.json'),
  JSON.stringify({ pageCode: 'modernarsenal-feedback', title: `${D}:handbook-feedback-title`, text: `${D}:handbook-feedback-text` }, null, '\t') + '\n');

const lang = {
  'handbook-feedback-title': 'Modern Arsenal 25: Reading your shots',
  'handbook-feedback-text': text,
};
fs.writeFileSync(path.join(ROOT, 'docs', 'lang-keys-v06-feedback.json'), JSON.stringify(lang, null, 2) + '\n');
// v052-underfire: the text changed after the first merge, and merge-lang never changes an existing value: write it into en.json too (as gen-v06-smallwins does)
const enPath = path.join(MOD, 'lang', 'en.json');
if (fs.existsSync(enPath)) {
  const raw = fs.readFileSync(enPath, 'utf8'), en = JSON.parse(raw), nl = raw.includes('\r\n') ? '\r\n' : '\n';
  if (en['handbook-feedback-text'] !== undefined && en['handbook-feedback-text'] !== text) {
    en['handbook-feedback-text'] = text;
    fs.writeFileSync(enPath, JSON.stringify(en, null, '\t').replace(/\n/g, nl) + (raw.endsWith('\n') ? nl : ''));
  }
}
console.log('v06-feedback: handbook page 25 + ' + Object.keys(lang).length + ' lang keys -> docs/lang-keys-v06-feedback.json');
