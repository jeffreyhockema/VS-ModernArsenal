#!/usr/bin/env node
'use strict';
// v06g-gunpack: handbook guide page 21 "Hunting" (run after gen.js: it reads the generated gun items, loads.json and lang/en.json).
//   (the guide pages are joined from the texts by handbook-layout.js)
//   docs/lang-keys-v06g-gunpack.json                 its strings (the ONLY place the gun pack puts text; merge-lang.js adds them to lang/en.json)
// Which gun and load for small game, deer and elk, and bears, with the real cartridge history. The hit counts are computed with the same
// damage chain as page 27 (tools/datagen/gen-v06-smallwins.js: loads.json + the solver), every projectile hitting, at 50 m, so the text
// cannot drift from the data. Creature HP comes from the vanilla entity JSON (the snapshot in creature-hp.json is only used for the bear).
// Usage: node tools/datagen/gen-v06g-guide.js
const fs = require('fs');
const path = require('path');
const SW = require('./gen-v06-smallwins.js');

const ROOT = path.resolve(__dirname, '..', '..');
const MOD = path.join(ROOT, 'ModernArsenal', 'assets', 'modernarsenal');
const D = 'modernarsenal';
const item = (code, text) => `<a href="handbook://item-${D}:${code}">${text}</a>`;
const page = (code, text) => `<a href="handbook://${code}">${text}</a>`;
const BR = '<br>', P = (...s) => s.join('') + BR + BR, H = (t) => `<strong>${t}</strong>${BR}`;

// ---------------------------------------------------------------- numbers
const { loads, guns } = SW.loadGuns();
const gun = (id) => guns.find((g) => g.id === id);
// creature HP: vanilla files when the install is present, else the documented values (hare 3, deer 21, elk 30, bear snapshot)
function hp(file, code, dflt) { try { if (fs.existsSync(SW.VANILLA)) return SW.hpOf(file, code); } catch { /* fall through */ } return dflt; }
const HP = {
  hare: hp('animal/mammal/hare-adult.json', 'hare-european-adult-male', 3),
  deer: hp('animal/mammal/hooved/deer-adult.json', 'deer-whitetail-adult-male', 21),
  elk: hp('animal/mammal/hooved/deer-adult.json', 'deer-elk-adult-male', 30),
  bear: hp('animal/mammal/bear-adult.json', 'bear-brown-adult-male', 66),
};
// damage of ONE bullet of `load` fired from `gunId` at 50 m (the page-27 chain), and the hits it takes to kill each animal
function hits(gunId, loadCode) {
  const g = gun(gunId), l = loads.loads[loadCode], std = loads.loads[loads.calibers[g.cal].standardLoad];
  const per = SW.perProjectile(g, l, std, loads);
  const at50 = per.find((p) => p && p.range === 50);
  const out = { dmg: at50 ? at50.dmg : 0 };
  for (const [k, h] of Object.entries(HP)) out[k] = out.dmg > 0 ? Math.ceil(h / out.dmg - 1e-9) : null;
  return out;
}
const H22 = hits('marlin39a', 'ammo-22lr'), H3030 = hits('marlin336', 'ammo-3030'), H3030T = hits('marlin336', 'ammo-3030-tip'),
  H3006 = hits('model70', 'ammo-3006'), H3006S = hits('model70', 'ammo-3006-hp'), H357 = hits('sw27', 'ammo-357'), HG = hits('garand', 'ammo-3006');
const f1 = (x) => (Math.round(x * 10) / 10).toString();
const hit = (n) => `${n} ${n === 1 ? 'hit' : 'hits'}`;

// ---------------------------------------------------------------- text
const gunName = { marlin39a: 'Marlin 39A', marlin336: 'Marlin 336', model70: 'Winchester Model 70', win21: 'Winchester Model 21', sw27: 'S&W .357 Magnum', garand: 'M1 Garand', bar: 'Browning Automatic Rifle', lewis: 'Lewis gun', smle: 'Lee-Enfield SMLE', thompson: 'Thompson M1928A1', mp40: 'MP40' };   // v053-mp40
Object.assign(gunName, { mosin: 'Mosin-Nagant M91/30', svd: 'SVD Dragunov' });   // 0.600 pre.1 (v053-54r)
Object.assign(gunName, { kar98k: 'Mauser Kar98k' });   // 0.600 pre.1 (v053-mauser)
Object.assign(gunName, { ppsh: 'PPSh-41' });   // v053-ppsh (name lost in the integration merge)
Object.assign(gunName, { sawnoff: 'sawn-off Winchester 21', tt33: 'TT-33', mg42: 'MG 42' });   // v0.700
const G = (id) => { if (!gunName[id]) throw new Error('gen-v06g-guide: no gunName for ' + id); return item('gun-' + id, gunName[id]); };
const A = (code, text) => item('ammo-' + code, text);

const TEXT =
  H('Which gun for which game') +
  P('Hunting in Vintage Story is a matter of matching the load to the animal. The numbers below are hits to kill at 50 m with the standard load of each gun: every bullet landing in the body, vanilla armor ignored, server defaults (the full tables are on ', page('modernarsenal-shotstokill', 'Shots to kill'), ').') +
  H('Small game: hares, chickens and fowl') +
  P('A hare has ', String(HP.hare), ' HP and a bullet or a handful of pellets is plenty. The ', G('marlin39a'), ' with ', A('22lr', '.22 LR'), ' does ', f1(H22.dmg), ' damage at 50 m: one body hit kills a hare out to about 50 m, and it takes ', String(H22.deer), ' hits for a deer, so leave big game alone. Take ', A('22lr-sub', '.22 subsonic'), ' with a suppressor for a rifle you can barely hear, and keep them for what matters: a rimfire case cannot be reloaded, so new rounds wait for the iron-age .22 LR rimfire die (60 per batch from brass bits, priming compound, powder and lead). The ', G('win21'), ' with ', A('12ga-bird', '12 gauge birdshot'), ' is the bird gun: at 20 m a full pattern of #7.5 kills a hare and takes only about a fifth of a deer\'s health, and the effective range ends around 25 m (the pellets are far too light to reach the vitals of anything big). The Marlin is the better rifle at range, the shotgun the better gun for a flushing bird.') +
  H('Deer and elk') +
  P('A deer has ', String(HP.deer), ' HP and an elk ', String(HP.elk), '. The ', G('marlin336'), ' fires the ', A('3030', '.30-30 Winchester'), ': ', hit(H3030.deer), ' for a deer at 50 m, ', String(H3030.elk), ' for an elk, and the ', A('3030-tip', 'polymer-tip load'), ' is a little better (', String(H3030T.deer), ' for a deer) and flatter at range. It is the handy brush gun: quick to the shoulder, a good 100 m. For longer shots take the ', G('model70'), ' with the ', A('3006-hp', '.30-06 soft point'), ': ', hit(H3006S.deer), ' for a deer and ', String(H3006S.elk), ' for an elk at 50 m, still dependable past 150 m, and the optic slot takes the scope. Aim for the head and the multiplier does the rest.') +
  H('Bears and things that bite back') +
  P('A bear has ', String(HP.bear), ' HP. Do not meet it with a .22 (', String(H22.bear), ' hits) or a .30-30 (', String(H3030.bear), '). The ', G('model70'), ' needs ', String(H3006S.bear), ' body hits with soft points' + (H3006.bear === H3006S.bear ? ' or ball' : ' and ' + H3006.bear + ' with ball') + '; the ', G('garand'), ' needs ', String(HG.bear), ' but fires 8 in a row; the ', G('sw27'), ' (', String(H357.bear), ' hits) is the sidearm for when it gets close. A shotgun with buckshot at point blank is the other answer. Birdshot is not.') +
  H('The cartridges, briefly') +
  P(A('22lr', '.22 Long Rifle'), ': 1887, from the J. Stevens Arms and Tool Company, and the most produced cartridge in the world. It is a rimfire: the primer is in the rim of a thin case, so the fired case cannot be reloaded. The game still gives the spent case back: melt it down to brass in a crucible.') +
  P(A('3030', '.30-30 Winchester'), ': 1895, introduced with the Winchester Model 1894, the first American sporting cartridge made for smokeless powder. A round nose is what a tube magazine needs (a pointed bullet could set off the primer ahead of it), which is why the polymer tip, a 2000s invention, is soft and flexible. The Marlin 336 followed in 1948 and became one of the most popular deer rifles in America.') +
  P(A('3006', '.30-06 Springfield'), ': adopted by the U.S. Army in 1906 and carried through two world wars in the Springfield, the Garand and the BAR. After the war it became the great American big-game cartridge, and the Winchester Model 70 (1936) was built around it. The M2 ball and the black-tipped armor-piercing round are the military loads; the soft point is the hunter\'s.') +
  P(A('303', '.303 British'), ': adopted by the British Army in 1888 and the round of the ', G('smle'), ' and the Lewis gun through both world wars; the 174 grain Mk VII spitzer ball came in 1910. A rimmed case like the .30-30, nearly as strong as the .30-06. The ', A('303-hp', 'soft point'), ' took deer and moose across the Commonwealth.') +
  P(A('762x25', '7.62x25mm Tokarev'), ': the Soviet pistol and submachine gun round of 1930, a hotter copy of the 7.63 Mauser in a small bottleneck case: the 85 grain Type P ball leaves the ', G('ppsh'), ' at about 1600 fps, and the shorter ', G('tt33'), ' at about 1400. A fast, light bullet that goes through a lot and stops little; it is not a hunting round.') +   // 0.600 pre.1 (v053-ppsh)
  P(A('762x54r', '7.62x54mmR'), ': adopted by the Russian army in 1891 with the Mosin-Nagant three-line rifle and still in service, the oldest military cartridge in use. A rimmed case like the .303 British and about as strong as the .30-06; the 148 grain light ball came in 1908. The ', G('mosin'), ' and the ', G('svd'), ' fire it, and the ', A('762x54r-hp', 'soft point'), ' is a common hunting load for deer, elk and boar.') +   // 0.600 pre.1 (v053-54r)
  P(A('792x57', '7.92x57mm Mauser'), ': the German service round from 1888; the pointed S bullet (adopted in 1903, in service by 1905) brought the wider 8.2 mm bullet it still has today, and the heavy 198 grain s.S. boat-tail ball became the standard load in the 1930s, the round of the ', G('kar98k'), ', the MG 34 and the ', G('mg42'), ' through the Second World War. A rimless case, a little stronger than the .30-06 in its military loading. As the 8x57 IS it is still one of the most common hunting cartridges in Europe, and the ', A('792x57-hp', 'soft point'), ' is the hunter\'s load.') +   // 0.600 pre.1 (v053-mauser)
  P(A('357', '.357 Magnum'), ': 1935, when Smith and Wesson lengthened the .38 Special case at the urging of Elmer Keith and Phil Sharpe so that the hot load could not fit an old revolver. The new gun was the first magnum handgun, the later Model 27, and it still fires ', A('357-38spl', '.38 Special'), ' (cheap and mild, with its own, shorter cases) from the same cylinder.') +
  P(A('12ga-bird', '12 gauge birdshot'), ': a 2 3/4 inch shell with about 390 pellets of #7.5 shot (2.4 mm). The game simulates 24 representative pellets that fly like the real ones and carry their share of the energy, but a wound factor stops pellets from reaching the vitals of big animals.') +
  H('Setting up') +
  P('The ', G('model70'), ' and the Marlins take a scope or red dot; the ', G('marlin39a'), ' and the Model 70 also take a suppressor. Hunting rifles and the Garand hang on the sling at your back (', page('modernarsenal-holster', 'Slings and holsters'), '), the revolver in a holster. Spent .30-30, .30-06, .303, 7.62x54R, 7.92x57, .357 and .38 cases can be reloaded: see ', page('modernarsenal-handloading', 'Handloading'), '.') +
  P('There are also the ', G('thompson'), ' (.45 ACP, 1928), the ', G('bar'), ' (.30-06, 1918) and the ', G('lewis'), ' (.303 British, 1915, a 47 round pan on top), and the ', G('mp40'), ' (9 mm, 1940, a 32 round stick magazine, automatic only). They are war guns, not hunting guns: expect to spend a lot of lead for one deer. The ', G('smle'), ' (.303 British, 1916) is a war rifle too, but with ', A('303-hp', 'soft points'), ' it hunts deer and elk much like the Model 70; it has iron sights only, and its ten rounds go in from the top, five at a time on a charger. The ', G('kar98k'), ' (7.92x57mm Mauser, 1935) is its German counterpart and hunts the same way with ', A('792x57-hp', 'soft points'), ': iron sights, five rounds from a stripper clip.' +
    ' The ', G('ppsh'), ' (7.62x25 Tokarev, 1941) empties a 71 round drum at about 1000 rounds a minute: a gun for close fights, not for game.'+
    ' The ', G('mg42'), ' (7.92x57mm Mauser, 1942) is louder and faster still: 1200 rounds a minute from a 50 round belt, best fired in short bursts from its bipod. The ', G('sawnoff'), ' is the bird gun cut down at the bench: two shells and a very wide pattern for across a room, and it fits the holster.') +   // 0.600 pre.1 (v053-ppsh)
  P('The ', G('mosin'), ' (7.62x54mmR, 1930) is a war rifle that hunts like the SMLE: iron sights, five rounds pressed in from a stripper clip, and a spike bayonet. The ', G('svd'), ' (7.62x54mmR, 1963) is a semi-automatic marksman rifle with a fixed PSO-1 scope and a ten round magazine: each shot hits softer than the Mosin, but it fires as fast as you can aim.');   // 0.600 pre.1 (v053-54r)

fs.writeFileSync(path.join(ROOT, 'docs', 'lang-keys-v06g-gunpack.json'), JSON.stringify({
  'handbook-hunting-title': 'Modern Arsenal 21: Hunting',
  'handbook-hunting-text': TEXT,
}, null, '\t') + '\n');
// merge-lang never changes an existing key, so refresh our two keys in en.json directly (the text is computed from the data and must not lag a run behind)
{ const en = path.join(MOD, 'lang', 'en.json'), L = JSON.parse(fs.readFileSync(en, 'utf8'));
  L['handbook-hunting-title'] = 'Modern Arsenal 21: Hunting'; L['handbook-hunting-text'] = TEXT;
  fs.writeFileSync(en, JSON.stringify(L, null, '\t') + '\n'); }
console.log('v06g-gunpack: handbook page 21 (hunting guide) + docs/lang-keys-v06g-gunpack.json; 50 m hits to kill:', JSON.stringify({ H22, H3030, H3030T, H3006, H3006S, H357 }));
