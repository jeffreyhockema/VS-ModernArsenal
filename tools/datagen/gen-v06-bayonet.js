// v06-bayonet data: the bayonet attachments, which guns get the bayonet slot, their recipes, the handbook page and all lang keys.
//   require('./gen-v06-bayonet.js')  from gen.js:  ATT (attachment table rows), slotsFor(gunId, slots), recipes(ctx)
//   node tools/datagen/gen-v06-bayonet.js         writes config/handbook/24-modernarsenal-bayonet.json and docs/lang-keys-v06-bayonet.json
//                                                  (run BEFORE gen.js: gen.js merges the lang file; tools/release.ps1 does)
//
// Which guns take a bayonet (researched; see docs/reports/v06-bayonet.md for the sources). Only guns of ours that really took one as
// issued: the AK-47 (6Kh2 bayonet-knife, adopted with the rifle in 1953; the AKM's 6Kh3 is a different lug/ring and does NOT fit the
// early rifle) and the M4A1 (M9 bayonet, adopted 1986 for the M16A2 and used on the M4 family through the lug on the front sight base).
// No bayonet as issued: M1911, M9 pistol, Desert Eagle, MP5, UMP45, SCAR-H (the lug existed only on a trial variant), SPAS-12, M40A3,
// Barrett M82, M249, RPG-7. Remington 870: the USMC Mk 1 (1966) had a bayonet adapter (M7) but the generic 870 does not: not added.
// v053-mauser: the period rifles with their own issue bayonets: the Kar98k (S84/98 III knife bayonet, introduced with the rifle in the
// mid-1930s, about 1934; its pommel slides onto the bayonet lug under the nose cap, no muzzle ring) and the Lee-Enfield SMLE (Pattern 1907
// sword bayonet, designed 1906-07 and introduced 1908; the muzzle ring goes over the boss under the muzzle, the pommel onto the bayonet bar;
// the hooked quillon was dropped from 1913, ours is the straight one). Both rifles are category 'battle' (tools/datagen/v052-guns.json and
// the v053 Kar98k row), so their rows list 'battle'; AttachmentProps.FitsCategory checks the category, compatibleGuns narrows it to the gun.
'use strict';
const fs = require('fs'), path = require('path');
const ROOT = path.resolve(__dirname, '..', '..');
const MOD = path.join(ROOT, 'ModernArsenal', 'assets', 'modernarsenal');
const DOCS = path.join(ROOT, 'docs');
const D = 'modernarsenal';

// gun id -> bayonet item (the item code is attachment-<key>)
const BAYONET_OF = { ak47: 'bayonet-6kh2', m4a1: 'bayonet-m9',
  mosin: 'bayonet-mosin',   // 0.600 pre.1 (v053-54r): the M91/30 spike bayonet (the pack guns take their slots from v052-guns.json, the row lists 'bayonet')
  kar98k: 'bayonet-s8498', smle: 'bayonet-p1907' };   // v053-mauser: the S84/98 and the Pattern 1907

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
  // 0.600 pre.1 (v053-54r): the M91/30 spike bayonet. A 430 mm four-edged spike on a socket that slides over the muzzle and locks on the front sight
  // base with a spring catch (worldbayonets.com Russia 2: 502 mm overall, blade 429 to 432 mm). The rifle reaches 1.66 m with it: more reach
  // than the knife bayonets (3.2 against 2.8 / 2.9; the steel spear 3.5) and a slightly slower recovery (1.0 s). Soviet rifles were sighted
  // in with the bayonet fixed and usually carried with it, so it costs no steadiness (adsSpreadMult 1.0), only the weight out front.
  'bayonet-mosin': {
    slot: 'bayonet', compatible: ['battle'], compatibleGuns: ['mosin'], blocksSlots: ['muzzle'],
    adsTimeMult: 1.1, adsSpreadMult: 1.0,
    bayonet: { damage: 4.0, reach: 3.2, cooldown: 1.0, damageTier: 4, wearPerHit: 1 },
    durability: 600,
  },
  // v053-mauser. Reach: the length the thrust reaches ahead of the shoulder is about rifle + blade past the muzzle: AK-47 + 6Kh2 ~1.08 m
  // (reach 2.9), M4A1 + M9 ~1.02 m (2.8), Kar98k (1110 mm) + S84/98 (253 mm past the muzzle) ~1.36 m, SMLE (1132 mm) + P1907 (433 mm past
  // the muzzle) ~1.57 m. Reach grows by about half of the extra length over the AK (+0.28 m -> 3.0, +0.49 m -> 3.2), so the longest rifle
  // and bayonet still stays under the vanilla spear (attackRange 3.5), which remains the reach weapon.
  'bayonet-s8498': {
    // a knife blade like the 6Kh2's (25 cm, 0.4 kg): the same damage (4.0) and cooldown (0.9 s) and the same handling cost (1.08 / 1.05:
    // a similar weight hung a little further forward on a heavier rifle); reach 3.0 from the longer rifle (see above)
    slot: 'bayonet', compatible: ['battle'], compatibleGuns: ['kar98k'], blocksSlots: ['muzzle'],
    adsTimeMult: 1.08, adsSpreadMult: 1.05,
    bayonet: { damage: 4.0, reach: 3.0, cooldown: 0.9, damageTier: 4, wearPerHit: 1 },
    durability: 500,   // a plain forged steel blade, like the M9 bayonet
  },
  'bayonet-p1907': {
    // a 43 cm sword blade (16.5 oz = 0.47 kg with its weight ~15 cm ahead of the muzzle): the longest reach of all (3.2, see above), a
    // little more damage from the heavier, longer blade (4.2: the vanilla iron spear, still under the steel spear's 4.4), a slower recovery
    // of the long, front-heavy rifle (1.0 s) and the largest handling cost (adsTimeMult 1.10, adsSpreadMult 1.06)
    slot: 'bayonet', compatible: ['battle'], compatibleGuns: ['smle'], blocksSlots: ['muzzle'],
    adsTimeMult: 1.10, adsSpreadMult: 1.06,
    bayonet: { damage: 4.2, reach: 3.2, cooldown: 1.0, damageTier: 4, wearPerHit: 1 },
    durability: 500,
  },
};

/** The attachment slots of a gun: its category slots plus "bayonet" for the guns that took one. */
function slotsFor(gunId, slots) { return BAYONET_OF[gunId] && !slots.includes('bayonet') ? slots.concat(['bayonet']) : slots; }   // the Mosin's row already lists it

/** Recipes (called from gen.js with its helpers). Steel blade (2 ingots) plus the handle: planks (6Kh2, wooden handle) or a gun grip part (M9, polymer).
 *  v053-mauser: gen.js refuses two grid recipes with the same layout, so the two period bayonets cannot reuse the 6Kh2's 'S,S,P':
 *  the S84/98 adds an iron ingot for its steel pommel with the press-button catch (2 steel, 1 plank, 1 iron) and the P1907 sword blade,
 *  more than twice as long as the 6Kh2's, takes a third steel ingot (3 steel, 1 plank: the walnut grip scales). */
function recipes({ G, ing, INGOT, PL, part, out }) {
  G('attachment-bayonet-6kh2', 'S,S,P', { S: INGOT('steel'), P: PL }, out('attachment-bayonet-6kh2'));
  G('attachment-bayonet-m9', 'S,S,G', { S: INGOT('steel'), G: part('grip') }, out('attachment-bayonet-m9'));
  G('attachment-bayonet-mosin', 'S,S,I', { S: INGOT('steel'), I: INGOT('iron') }, out('attachment-bayonet-mosin'));   // 0.600 pre.1: an all-steel spike on an iron socket
  G('attachment-bayonet-s8498', 'S_,S_,PI', { S: INGOT('steel'), P: PL, I: INGOT('iron') }, out('attachment-bayonet-s8498'));   // v053-mauser
  G('attachment-bayonet-p1907', 'S_,S_,SP', { S: INGOT('steel'), P: PL }, out('attachment-bayonet-p1907'));                        // v053-mauser
}

module.exports = { BAYONET_OF, ATT, slotsFor, recipes };

if (require.main === module) {
  const w = (p, o) => { fs.mkdirSync(path.dirname(p), { recursive: true }); fs.writeFileSync(p, JSON.stringify(o, null, '\t') + '\n'); };
  const item = (code, text) => `<a href="handbook://item-${D}:${code}">${text}</a>`;
  const hk = (code) => `<hk>${code}</hk>`;
  const BR = '<br>';
  const HB = [
    '<strong>Bayonets</strong><br><i>Cold steel on a rifle.</i><br><br>',
    'Five of the rifles really took a bayonet as issued, and each has its own: the ', item('attachment-bayonet-6kh2', '6Kh2 bayonet'), ' for the ', item('gun-ak47', 'AK-47'), ', the ', item('attachment-bayonet-m9', 'M9 bayonet'), ' for the ', item('gun-m4a1', 'M4A1'), ', the ', item('attachment-bayonet-mosin', 'M91/30 spike bayonet'), ' for the ', item('gun-mosin', 'Mosin-Nagant M91/30'), ', the ', item('attachment-bayonet-s8498', 'S84/98 bayonet'), ' for the ', item('gun-kar98k', 'Kar98k'), ' and the ', item('attachment-bayonet-p1907', 'Pattern 1907 bayonet'), ' for the ', item('gun-smle', 'Lee-Enfield SMLE'), '. ',
    'The 6Kh2 is the bayonet-knife of the early AK (the later AKM got the 6Kh3, which does not fit this rifle); the M9 bayonet is the Army\'s 1986 bayonet for the M16A2 and M4 family, not the M9 pistol. ',
    'The Mosin\'s bayonet is a long four-edged spike on a socket that slides over the muzzle: Soviet soldiers sighted their rifles in with it fixed and kept it there, so on the Mosin it costs no steadiness. ',
    'The S84/98 is the German knife bayonet that came with the Kar98k in the mid-1930s (about 1934/35): it has no muzzle ring, its pommel slides onto the bayonet lug under the nose cap. ',
    'The Pattern 1907 is the British sword bayonet of 1907/08, the longest of the blades: its muzzle ring goes over the boss under the SMLE\'s muzzle and its pommel locks onto the bayonet bar of the nose cap.', BR, BR,
    '<strong>Making and fitting</strong>', BR,
    'Craft a bayonet from steel ingots and a handle: two steel ingots and planks for the 6Kh2, two steel ingots and a gun grip part for the M9 bayonet, two steel ingots and an iron ingot (the socket) for the M91/30 spike bayonet, two steel ingots, planks and an iron ingot (the pommel catch) for the S84/98, and three steel ingots and planks for the long Pattern 1907. Each fits only its own rifle. Fit and remove it at a Gunsmith Bench in its own <strong>Bayonet</strong> slot, next to the optic, muzzle, magazine and underbarrel slots. It sits on the muzzle, so it cannot be fitted together with a suppressor (or any other muzzle device), and the suppressor cannot be fitted while the bayonet is on. Optics, magazines and underbarrel attachments (foregrip, laser) work with it.', BR, BR,
    '<strong>The thrust</strong>', BR,
    'With a bayonet fitted, press ', hk('modernarsenal-bayonet'), ' to thrust: a quick lunge with the muzzle forward, roughly the damage of a spear, decided by the server with the same precise hit test as bullets, so it follows the same PvP and claim rules as a gunshot. The longer the rifle and the blade, the further it reaches: about 2.8 blocks with the M9 bayonet, 2.9 with the 6Kh2, 3.0 with the S84/98 and 3.2 with the Mosin\'s spike and the Pattern 1907 (a vanilla spear reaches 3.5). The knife bayonets hit for 4.0 once every 0.9 seconds; the Mosin\'s spike also hits for 4.0 but needs 1.0 second between thrusts, and the heavier sword blade of the Pattern 1907 hits for 4.2, also once a second. The attachment tooltip shows the numbers. ',
    'A thrust cannot be made while reloading or clearing a jam, and it lowers your sights. Each thrust that lands wears the bayonet down; a worn-out bayonet breaks and is gone. Stabs leave small wounds and never dismember. Other players see the stab: a short wind-up, then a lunge of both arms and the rifle. A thrust that meets a block stops there with a thud (wood, soil) or a scrape and a few sparks (stone, metal); it never breaks the block and wears the bayonet like a landed stab. Without a bayonet the key does nothing and passes through to other mods.', BR, BR,
    '<strong>Handling cost</strong>', BR,
    'The extra weight on the muzzle makes the gun slower to aim and less steady when aimed: about 8 percent slower and 5 percent less steady with the 6Kh2, the M9 bayonet and the S84/98, 10 and 6 percent with the long Pattern 1907, and 10 percent slower but no less steady with the Mosin\'s spike.', BR, BR,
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
    'item-attachment-bayonet-s8498': 'S84/98 Bayonet',
    'itemdesc-attachment-bayonet-s8498': 'The S84/98 III knife bayonet of the Kar98k, German, from about 1934: no muzzle ring, the pommel slides onto the lug under the nose cap. Fits the Kar98k only. Press the bayonet key to thrust. It sits on the muzzle, so no suppressor. Install at a Gunsmith Bench.',
    'item-attachment-bayonet-p1907': 'Pattern 1907 Bayonet',
    'itemdesc-attachment-bayonet-p1907': 'The British Pattern 1907 sword bayonet of the Lee-Enfield SMLE (1907, issued from 1908): a 43 cm blade, the muzzle ring over the boss under the muzzle, the pommel on the bayonet bar. Fits the SMLE only. Press the bayonet key to thrust: the longest reach of all bayonets, with the Mosin\'s spike. It sits on the muzzle, so no suppressor. Install at a Gunsmith Bench.',
  };
  w(path.join(MOD, 'config', 'handbook', '24-modernarsenal-bayonet.json'), { pageCode: 'modernarsenal-bayonet', title: `${D}:handbook-bayonet-title`, text: `${D}:handbook-bayonet-text` });
  w(path.join(DOCS, 'lang-keys-v06-bayonet.json'), lang);
  console.log('v06-bayonet: handbook page 24 and', Object.keys(lang).length, 'lang keys written');
}
