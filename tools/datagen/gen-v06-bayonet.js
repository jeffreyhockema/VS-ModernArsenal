// v06-bayonet data: the two bayonet attachments, which guns get the bayonet slot, their recipes, the handbook page and all lang keys.
//   require('./gen-v06-bayonet.js')  from gen.js:  ATT (attachment table rows), slotsFor(gunId, slots), recipes(ctx)
//   node tools/datagen/gen-v06-bayonet.js         writes config/handbook/24-modernarsenal-bayonet.json and docs/lang-keys-v06-bayonet.json
//                                                  (run BEFORE gen.js: gen.js merges the lang file; tools/release.ps1 does)
//
// Which guns take a bayonet (researched; see docs/reports/v06-bayonet.md for the sources). Only guns of ours that really took one as
// issued: the AK-47 (6Kh2 bayonet-knife, adopted with the rifle in 1953; the AKM's 6Kh3 is a different lug/ring and does NOT fit the
// early rifle) and the M4A1 (M9 bayonet, adopted 1986 for the M16A2 and used on the M4 family through the lug on the front sight base).
// No bayonet as issued: M1911, M9 pistol, Desert Eagle, MP5, UMP45, SCAR-H (the lug existed only on a trial variant), SPAS-12, M40A3,
// Barrett M82, M249, RPG-7. Remington 870: the USMC Mk 1 (1966) had a bayonet adapter (M7) but the generic 870 does not: not added.
'use strict';
const fs = require('fs'), path = require('path');
const ROOT = path.resolve(__dirname, '..', '..');
const MOD = path.join(ROOT, 'ModernArsenal', 'assets', 'modernarsenal');
const DOCS = path.join(ROOT, 'docs');
const D = 'modernarsenal';

// gun id -> bayonet item (the item code is attachment-<key>)
const BAYONET_OF = { ak47: 'bayonet-6kh2', m4a1: 'bayonet-m9',
  mosin: 'bayonet-mosin' };   // 0.530 (v053-54r): the M91/30 spike bayonet (the pack guns take their slots from v052-guns.json, the row lists 'bayonet')

// Numbers. Vanilla 1.22 reference (survival/itemtypes/tool/spear.json): steel spear attackpower 4.4, iron 4.2, tin bronze 3.75, attackRange 3.5.
// A bayonet thrust is a short lunge with a rifle: a bit less damage than the steel spear (4.0), less reach (2.8-2.9 vs 3.5), and a ~0.9 s
// cooldown (no melee cooldown exists in vanilla; the spear's hit animation runs about a second). Handling cost: the weight on the muzzle
// makes the rifle slower to bring up and a little less steady aimed (adsTimeMult 1.08, adsSpreadMult 1.05).
const ATT = {
  'bayonet-6kh2': {
    slot: 'bayonet', compatible: ['rifle'], compatibleGuns: ['ak47'], blocksSlots: ['muzzle'],
    adsTimeMult: 1.08, adsSpreadMult: 1.05,
    bayonet: { damage: 4.0, reach: 2.9, cooldown: 0.9, damageTier: 4, wearPerHit: 1 },
    durability: 450,
  },
  'bayonet-m9': {
    slot: 'bayonet', compatible: ['rifle'], compatibleGuns: ['m4a1'], blocksSlots: ['muzzle'],
    adsTimeMult: 1.08, adsSpreadMult: 1.05,
    bayonet: { damage: 4.0, reach: 2.8, cooldown: 0.9, damageTier: 4, wearPerHit: 1 },
    durability: 500,
  },
  // 0.530 (v053-54r): the M91/30 spike bayonet. A 430 mm four-edged spike on a socket that slides over the muzzle and locks on the front sight
  // base with a spring catch (worldbayonets.com Russia 2: 502 mm overall, blade 429 to 432 mm). The rifle reaches 1.66 m with it: more reach
  // than the knife bayonets (3.2 against 2.8 / 2.9; the steel spear 3.5) and a slightly slower recovery (1.0 s). Soviet rifles were sighted
  // in with the bayonet fixed and usually carried with it, so it costs no steadiness (adsSpreadMult 1.0), only the weight out front.
  'bayonet-mosin': {
    slot: 'bayonet', compatible: ['battle'], compatibleGuns: ['mosin'], blocksSlots: ['muzzle'],
    adsTimeMult: 1.1, adsSpreadMult: 1.0,
    bayonet: { damage: 4.0, reach: 3.2, cooldown: 1.0, damageTier: 4, wearPerHit: 1 },
    durability: 600,
  },
};

/** The attachment slots of a gun: its category slots plus "bayonet" for the guns that took one. */
function slotsFor(gunId, slots) { return BAYONET_OF[gunId] ? slots.concat(['bayonet']) : slots; }

/** Recipes (called from gen.js with its helpers). Steel blade (2 ingots) plus the handle: planks (6Kh2, wooden handle) or a gun grip part (M9, polymer). */
function recipes({ G, ing, INGOT, PL, part, out }) {
  G('attachment-bayonet-6kh2', 'S,S,P', { S: INGOT('steel'), P: PL }, out('attachment-bayonet-6kh2'));
  G('attachment-bayonet-m9', 'S,S,G', { S: INGOT('steel'), G: part('grip') }, out('attachment-bayonet-m9'));
  G('attachment-bayonet-mosin', 'S,S,I', { S: INGOT('steel'), I: INGOT('iron') }, out('attachment-bayonet-mosin'));   // 0.530: an all-steel spike on an iron socket
}

module.exports = { BAYONET_OF, ATT, slotsFor, recipes };

if (require.main === module) {
  const w = (p, o) => { fs.mkdirSync(path.dirname(p), { recursive: true }); fs.writeFileSync(p, JSON.stringify(o, null, '\t') + '\n'); };
  const item = (code, text) => `<a href="handbook://item-${D}:${code}">${text}</a>`;
  const hk = (code) => `<hk>${code}</hk>`;
  const BR = '<br>';
  const HB = [
    '<strong>Bayonets</strong><br><i>Cold steel on a rifle.</i><br><br>',
    'Only three of the guns really took a bayonet, so only three bayonets exist: the ', item('attachment-bayonet-6kh2', '6Kh2 bayonet'), ' for the ', item('gun-ak47', 'AK-47'), ', the ', item('attachment-bayonet-m9', 'M9 bayonet'), ' for the ', item('gun-m4a1', 'M4A1'), ' and the ', item('attachment-bayonet-mosin', 'M91/30 spike bayonet'), ' for the ', item('gun-mosin', 'Mosin-Nagant M91/30'), '. The 6Kh2 is the bayonet-knife of the early AK (the later AKM got the 6Kh3, which does not fit this rifle); the M9 bayonet is the Army\'s 1986 bayonet for the M16A2 and M4 family, not the M9 pistol. The Mosin\'s bayonet is a long four-edged spike on a socket that slides over the muzzle: Soviet soldiers sighted their rifles in with it fixed and kept it there, so on the Mosin it costs no steadiness and reaches further than the knives (3.2 blocks), at a slightly slower thrust.', BR, BR,
    '<strong>Making and fitting</strong>', BR,
    'Craft a bayonet from two steel ingots and a handle (planks for the 6Kh2, a gun grip part for the M9 bayonet; an iron ingot for the socket of the spike bayonet). Fit and remove it at a Gunsmith Bench in its own <strong>Bayonet</strong> slot, next to the optic, muzzle, magazine and underbarrel slots. It rides on the muzzle ring, so it cannot be fitted together with a suppressor (or any other muzzle device), and the suppressor cannot be fitted while the bayonet is on. Every other attachment works with it. Underbarrel attachments (foregrip, laser) and optics work with it.', BR, BR,
    '<strong>The thrust</strong>', BR,
    'With a bayonet fitted, press ', hk('modernarsenal-bayonet'), ' to thrust: a quick lunge with the muzzle forward, about 2.8 blocks of reach and roughly the damage of a steel spear (4.0), once every 0.9 seconds. It is a melee hit decided by the server and uses the same precise hit test as bullets, so it follows the same PvP and claim rules as a gunshot. It cannot be used while reloading or clearing a jam, and it lowers your sights. Each thrust that lands wears the bayonet down; a worn-out bayonet breaks and is gone. Stabs leave small wounds and never dismember. Other players see the stab: a short wind-up, then a lunge of both arms and the rifle. A thrust that meets a block stops there with a thud (wood, soil) or a scrape and a few sparks (stone, metal); it never breaks the block and wears the bayonet like a landed stab. Without a bayonet the key does nothing and passes through to other mods.', BR, BR,
    '<strong>Handling cost</strong>', BR,
    'The extra weight on the muzzle makes the gun about 8 percent slower to aim and 5 percent less steady when aimed.', BR, BR,
    '<strong>Server settings</strong>', BR,
    'EnableBayonet, BayonetDamageMult, BayonetCooldownMult and BayonetWearMult in ModConfig/modernarsenal.json.',
  ].join('');
  const lang = {
    'handbook-bayonet-title': 'Modern Arsenal 24: Bayonets',
    'handbook-bayonet-text': HB,
    'hotkey-bayonet': 'Modern Arsenal: bayonet thrust',
    'attach-slot-bayonet': 'Bayonet',
    'bench-slot-short-bayonet': 'Bayo',
    'attach-err-conflict': 'That attachment cannot be fitted together with one already on the gun (a bayonet needs the muzzle free).',
    'attach-tt-guns': 'Fits: {0}',
    'attach-tt-bayonet': 'Bayonet thrust: {0} damage, {1} blocks reach, {2} s cooldown.',
    'bayonet-broke': 'Your {0} broke.',
    'item-attachment-bayonet-6kh2': '6Kh2 Bayonet',
    'itemdesc-attachment-bayonet-6kh2': 'The 6Kh2 bayonet-knife of the early AK, issued with the AK-47 from 1953 (the AKM\'s 6Kh3 does not fit this rifle). Fits the AK-47 only. Press the bayonet key to thrust. It sits on the muzzle, so no suppressor. Install at a Gunsmith Bench.',
    'item-attachment-bayonet-m9': 'M9 Bayonet',
    'itemdesc-attachment-bayonet-m9': 'The M9 bayonet (not the M9 pistol): the US bayonet for the M16A2 and M4 family, adopted in 1986. Fits the M4A1 only. Press the bayonet key to thrust. It sits on the muzzle, so no suppressor. Install at a Gunsmith Bench.',
    'item-attachment-bayonet-mosin': 'M91/30 Spike Bayonet',
    'itemdesc-attachment-bayonet-mosin': 'The four-edged spike bayonet of the Mosin-Nagant M91/30 (1930): a 43 cm spike on a socket that slides over the muzzle and locks with a spring catch. Soviet rifles were sighted in with it fixed, so it costs no steadiness. Fits the Mosin-Nagant M91/30 only. Press the bayonet key to thrust. Install at a Gunsmith Bench.',
  };
  w(path.join(MOD, 'config', 'handbook', '24-modernarsenal-bayonet.json'), { pageCode: 'modernarsenal-bayonet', title: `${D}:handbook-bayonet-title`, text: `${D}:handbook-bayonet-text` });
  w(path.join(DOCS, 'lang-keys-v06-bayonet.json'), lang);
  console.log('v06-bayonet: handbook page 24 and', Object.keys(lang).length, 'lang keys written');
}
