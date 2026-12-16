#!/usr/bin/env node
'use strict';
// v06-holster: generates everything data-side of the sling / holster feature (run after gen.js; independent of the other generators):
//   itemtypes/gear/gunsling.json, itemtypes/gear/gunholster.json   bag-slot gear (behavior MAGunBag: per-slot rules in C#)
//   shapes/item/gear/gunsling.json, shapes/item/gear/gunholster.json  item shapes (vanilla leather / strap / iron textures, no new art)
//   recipes/grid/gunsling.json, recipes/grid/gunholster.json       grid recipes
//   config/holster.json                                              third-person placement on the body (read by Holster/SlungGunRenderer.cs
//                                                                    and by tools/shapepreview/render-holster.js, so preview == game)
//   patches/holster-attachpoint.json                                 a "MaHolster" attachment point on the seraph's LowerTorso (hip)
//   config/handbook/20-modernarsenal-holster.json                    handbook page 20
//   docs/lang-keys-v06-holster.json                                  every lang key of the feature (merged by merge-lang.js)
// Usage: node tools/datagen/gen-v06-holster.js [--merge-lang]
//
// Real-world references (cited in the handbook text and docs/reports/v06-holster.md):
//  - Two-point rifle slings are ~1.25 in (32 mm) wide leather or nylon straps of 1.2-1.5 m with two swivels / a buckle (US M1907 leather
//    sling: 1.25 in x ~4 ft, brass hooks). Pistol belt holsters are moulded or stitched leather with a belt loop and a retention strap.
//  - Draw times (FirearmServer/HolsterRules): a competent pistol draw from a belt holster to the gun in hand is ~0.6-1.0 s (USPSA/IDPA
//    draw-to-first-shot 1.0-1.5 s includes aiming); a rifle slung on the back takes noticeably longer to bring around. The game uses
//    0.4 s / 0.8 s to the gun being ready (fun over pedantry: the old 180 ms equip delay stays the floor), scaled by HolsterDrawTimeMult.
const fs = require('fs');
const path = require('path');

const ROOT = path.resolve(__dirname, '..', '..', 'ModernArsenal', 'assets', 'modernarsenal');
const DOCS = path.resolve(__dirname, '..', '..', 'docs');
const D = 'modernarsenal';
const r3 = (v) => Math.round(v * 1000) / 1000;
function w(rel, obj) {
  const p = path.join(ROOT, rel);
  fs.mkdirSync(path.dirname(p), { recursive: true });
  fs.writeFileSync(p, JSON.stringify(obj, null, '\t') + '\n');
}

// ---------------------------------------------------------------- shapes (units: the mod's 32 units = 1 m, like the guns)
const TEX = {
  leather: 'game:item/bag/backpack/leather',
  strap: 'game:item/bag/backpack/straps',
  metal: 'game:block/metal/sheet/iron1',
};
const FACE_DIMS = { north: [0, 1], south: [0, 1], east: [2, 1], west: [2, 1], up: [0, 2], down: [0, 2] };
function box(name, from, to, tex, skip = []) {
  const faces = {};
  for (const [f, [a, b]] of Object.entries(FACE_DIMS)) {
    if (skip.includes(f)) continue;
    // 1 texel per unit on the 32 px vanilla textures; a per-element offset keeps neighbouring faces from repeating the same patch
    const wdt = Math.min(32, Math.max(0.5, Math.abs(to[a] - from[a]))), hgt = Math.min(32, Math.max(0.5, Math.abs(to[b] - from[b])));
    const off = (name.length * 5 + f.length * 3) % Math.max(1, Math.floor(32 - Math.max(wdt, hgt)));
    faces[f] = { texture: '#' + tex, uv: [off, off, r3(off + wdt), r3(off + hgt)] };
  }
  return { name, from: from.map(r3), to: to.map(r3), faces };
}
function shape(elements) {
  return { textureWidth: 32, textureHeight: 32, textures: { ...TEX }, elements };
}

// Sling (inventory / ground item): a flat coil of strap with its buckle and two belt pouches (the "ammo pouch" of the sling).
const slingShape = shape([
  box('StrapFront', [0, 0, 0], [12, 0.35, 1.3], 'strap'),
  box('StrapBack', [0, 0, 7.7], [12, 0.35, 9], 'strap'),
  box('StrapLeft', [0, 0, 1.3], [1.3, 0.35, 7.7], 'strap'),
  box('StrapRight', [10.7, 0, 1.3], [12, 0.35, 7.7], 'strap'),
  box('Coil2Front', [1.6, 0.35, 0.2], [10.4, 0.65, 1.4], 'strap', ['down']),
  box('Coil2Left', [0.2, 0.35, 1.6], [1.4, 0.65, 7.4], 'strap', ['down']),
  box('Buckle', [5, 0.36, -0.25], [6.6, 0.85, 1.55], 'metal', ['down']),
  box('BuckleTongue', [5.5, 0.85, 0.3], [6.1, 0.95, 1.1], 'metal', ['down']),
  box('SwivelA', [11.2, 0.36, 3.6], [12.5, 0.6, 5.4], 'metal', ['down']),
  box('PouchA', [2.2, 0.36, 2.4], [5.6, 2.6, 6.6], 'leather', ['down']),
  box('PouchAFlap', [2.1, 2.6, 2.3], [5.7, 2.9, 6.7], 'leather', ['down']),
  box('PouchASnap', [3.5, 1.6, 2.15], [4.3, 2.4, 2.3], 'metal', ['south']),
  box('PouchB', [6.2, 0.36, 2.4], [9.6, 2.6, 6.6], 'leather', ['down']),
  box('PouchBFlap', [6.1, 2.6, 2.3], [9.7, 2.9, 6.7], 'leather', ['down']),
  box('PouchBSnap', [7.5, 1.6, 2.15], [8.3, 2.4, 2.3], 'metal', ['south']),
]);

// Holster, authored in the PISTOL frame (barrel +X, top +Y, centred z = 8; the guns' 32 units = 1 m) so the worn holster and the
// holstered pistol share one transform. Reference point = the rear top of the slide (config/holster.json holster.holsterRef):
// the pistol's own rear-top point is placed there, so the grip and the rear of the slide stick out and the trigger guard is covered.
const HREF = [2, 6, 8];
const holsterShape = shape([
  box('Body', [3.3, 3.2, 6.8], [11.2, 6.3, 9.2], 'leather'),
  box('Guard', [3.3, 2.1, 6.8], [6.4, 3.2, 9.2], 'leather', ['up']),
  box('Toe', [11.2, 3.6, 7.1], [11.7, 5.9, 8.9], 'leather', ['west']),
  box('Welt', [3.8, 6.3, 8.6], [11.0, 6.55, 9.0], 'leather', ['down']),
  box('BeltLoop', [3.2, 0.6, 6.3], [5.4, 8.6, 6.8], 'strap', ['south']),
  box('Retention', [1.5, 6.25, 7.0], [2.9, 6.75, 9.0], 'strap', ['down']),
  box('RetentionTab', [2.9, 5.2, 8.95], [3.6, 6.75, 9.35], 'strap', ['west', 'north']),
  box('Snap', [3.0, 5.6, 9.35], [3.5, 6.1, 9.5], 'metal', ['north']),
]);

w('shapes/item/gear/gunsling.json', slingShape);
w('shapes/item/gear/gunholster.json', holsterShape);

// ---------------------------------------------------------------- items
// Transforms: derived with the VS render math (tools/shapepreview/derive-transforms.js deriveMisc), like the other misc items.
const { deriveMisc } = require('../shapepreview/derive-transforms.js');
const tfSling = deriveMisc('item/gear/gunsling', { gui: 'iso', size: 0.3, groundBlocks: 0.45 });
const tfHolster = deriveMisc('item/gear/gunholster', { gui: 'side', size: 0.3, groundBlocks: 0.4, guiTiltZ: -65 });

const TAB = { general: ['*'], [D]: ['*'] };
function gear(code, kind, slots, pouch, tf, bg) {
  const r = {
    code,
    maxstacksize: 1,
    storageFlags: 2,   // like vanilla bags: goes into the 4 bag slots
    behaviors: [{ name: 'MAGunBag' }],
    attributes: {
      // read by vanilla CollectibleBehaviorHeldBag (quantity, colour); MAGunBag adds the per-slot rules
      backpack: { quantitySlots: slots, slotBgColor: bg },
      maGunBag: { kind, gunSlots: 1, pouch },
    },
    shape: { base: `${D}:item/gear/${code}` },
    textures: Object.fromEntries(Object.entries(TEX).map(([k, v]) => [k, { base: v }])),
    creativeinventory: TAB,
    combustibleProps: { burnTemperature: 600, burnDuration: 10 },
    materialDensity: 900,
    guiTransform: tf.guiTransform,
    tpHandTransform: tf.tpHandTransform,
    groundTransform: tf.groundTransform,
  };
  if (tf.fpHandTransform) r.attributes.maFpHand = { '*': tf.fpHandTransform };   // v060-fix-items: first-person hold (src/Shared/FpHeldItems.cs)
  return r;
}
w('itemtypes/gear/gunsling.json', gear('gunsling', 'sling', 5, ['ammo', 'grenade'], tfSling, '#5a4128'));
w('itemtypes/gear/gunholster.json', gear('gunholster', 'holster', 3, ['ammo'], tfHolster, '#4a3422'));

// ---------------------------------------------------------------- recipes
// Sling: 3 leather (strap + two pouches), 1 flax twine (stitching), 1 metal nails and strips (buckle, swivels). Cheaper than a vanilla
// backpack (8 leather for 6 free slots) because the slots are restricted; not free (leather needs a tannery).
// Holster: 2 leather, 1 flax twine, 1 metal nails and strips (rivets, snap).
w('recipes/grid/gunsling.json', {
    ingredientPattern: 'LTL,_NL',
    ingredients: {
      L: { type: 'item', code: 'game:leather-normal-plain' },
      T: { type: 'item', code: 'game:flaxtwine' },
      N: { type: 'item', code: 'game:metalnailsandstrips-*', name: 'metal' },
    },
    width: 3,
    height: 2,
    output: { type: 'item', code: `${D}:gunsling`, quantity: 1 },
});
w('recipes/grid/gunholster.json', {
    ingredientPattern: 'LT,LN',
    ingredients: {
      L: { type: 'item', code: 'game:leather-normal-plain' },
      T: { type: 'item', code: 'game:flaxtwine' },
      N: { type: 'item', code: 'game:metalnailsandstrips-*', name: 'metal' },
    },
    width: 2,
    height: 2,
    output: { type: 'item', code: `${D}:gunholster`, quantity: 1 },
});

// ---------------------------------------------------------------- body placement (read by C# and the preview tool)
// Seraph model frame (shape units, element-local): front = -X, back = +X, up = +Y, the RIGHT side = -Z.
// Long gun: on the "Back" attachment point of the UpperTorso (pos 5,3,3 = middle of the back), lying flat against the back, muzzle up
// over the right shoulder at 50 degrees. Pistol: on the "MaHolster" attachment point this generator patches onto the LowerTorso
// (right hip), muzzle down, canted 12 degrees forward, slide toward the front, grip to the back like a belt holster.
const deg = Math.PI / 180;
// v052-gaps: the sling angle went from 50 to 35 degrees and the gun a little lower, further right and 1.5 units off the back: looking up
// (the head tilts back by up to 50 degrees, EntityHeadController) pushed the back of the head 1 to 2 units into every long gun; checked
// by tools/shapepreview/holster-clip.js (head, neck and shoulders clear in idle / sneak / walk / sprint frames and every head turn).
const SLING_A = 35 * deg, CANT = 10 * deg;
w('config/holster.json', {
  _comment: 'Generated by tools/datagen/gen-v06-holster.js. Placement of slung / holstered guns in third person. pos: shape units in the frame of the attachment point (element-local, seraph front = -X, right = -Z); barrel / up: directions of the gun\'s +X (muzzle) and +Y (top) in that frame. Preview: node tools/shapepreview/render-holster.js',
  sling: {
    attachPoint: 'Back', fallbackAttachPoint: null,
    pos: [3.05, -1.9, -1.5],   // v052-gaps: was [1.55, -0.4, 0]
    barrel: [0, r3(Math.sin(SLING_A)), r3(-Math.cos(SLING_A))],
    up: [0, r3(Math.cos(SLING_A)), r3(Math.sin(SLING_A))],
    // per category nudges (shape units, added to pos): long launchers / rifles sit a bit lower so the muzzle clears the head
    categoryPos: { sniper: [0.25, -1.6, 0], launcher: [0.6, -2.0, 0], lmg: [0.3, -0.8, 0], shotgun: [0, -0.6, 0], hunting: [0.15, -1.1, 0] },   // v06-visual lowered sniper / launcher; v06g-gunpack hunting (Model 70 36 u, Marlins 31 to 32 u), v06-integration: -1.1 keeps it between the shotgun and the lowered sniper
  },
  holster: {
    attachPoint: 'MaHolster', fallbackAttachPoint: 'Back', fallbackPos: [-2.4, -6.6, -3.9],
    pos: [0, 0, 0],
    barrel: [r3(Math.sin(CANT)), r3(-Math.cos(CANT)), 0],
    up: [r3(-Math.cos(CANT)), r3(-Math.sin(CANT)), 0],
    holsterShape: `${D}:shapes/item/gear/gunholster.json`,
    holsterRef: HREF,
    holsterScale: 0.88,
  },
});
// The hip attachment point: right side (z = -1.3, outside the 0..6 deep LowerTorso), middle front/back (x 2.5), near the bottom (y 1.2).
w('patches/holster-attachpoint.json', [
  {
    op: 'add',
    path: '/elements/0/children/0/attachmentpoints',
    value: [{ code: 'MaHolster', posX: '3.2', posY: '1.6', posZ: '-1.05', rotationX: '0.0', rotationY: '0.0', rotationZ: '0.0' }],
    file: 'game:shapes/entity/humanoid/seraph-faceless.json',
    side: 'Universal',
  },
]);

// ---------------------------------------------------------------- handbook + lang
const item = (code, text) => `<a href="handbook://item-${D}:${code}">${text}</a>`;
const hk = (code) => `<hk>${code}</hk>`;
const HK = 'modernarsenal-holster';
const HB =
  '<strong>Slings and holsters</strong><br>Two pieces of leather gear for your bag slots: the ' + item('gunsling', 'Leather Rifle Sling') + ' carries one long gun (rifles, submachine guns, shotguns, sniper rifles, hunting rifles, the machine gun and launchers) and has four pouch slots for ammunition and grenades; the ' + item('gunholster', 'Leather Holster') + ' carries one pistol and has two pouch slots for ammunition. Put them into one of the four bag slots of your inventory like a backpack. Reloading takes rounds from the pouches like from any bag.<br><br>' +
  '<strong>Draw and stow</strong><br>Press ' + hk(HK) + '. Holding a long gun, it goes onto the sling and your holstered pistol comes into your hand; holding the pistol, it goes into the holster and the slung long gun comes out. Holding anything else (or nothing), that item moves to a free bag or hotbar slot and the slung gun comes out (the pistol when nothing is slung). With a full sling or holster the two guns swap places. If nothing fits, nothing happens. A drawn pistol is ready after about 0.4 s, a long gun after about 0.8 s; a reload in progress is cancelled. Loaded rounds, jams, zero, fire mode, ammo type, attachments and finish stay with the gun.<br><br>' +
  '<strong>Seen by others</strong><br>Other players (and you in third person) see the slung gun across your back and the pistol in its holster on your right hip, with attachments and finish. They also see you draw: a long gun comes off your back over the right shoulder, a pistol up out of the holster, as long as the draw takes; putting a gun away shows your hand going back to the shoulder or the hip.<br><br>' +
  '<strong>Making them</strong><br>Sling: three leather, one flax twine and metal nails and strips (buckle and swivels). Holster: two leather, flax twine and metal nails and strips (rivets and the snap). When you die they drop with their contents like any bag.<br>';
w('config/handbook/20-modernarsenal-holster.json', { pageCode: 'modernarsenal-holster', title: `${D}:handbook-holster-title`, text: `${D}:handbook-holster-text` });

const lang = {
  'handbook-holster-title': 'Modern Arsenal 20: Slings and holsters',
  'handbook-holster-text': HB,
  'item-gunsling': 'Leather Rifle Sling',
  'itemdesc-gunsling': 'Goes into a bag slot. Carries one long gun on your back and has four pouch slots for ammunition and grenades. Draw and stow with the holster key.',
  'item-gunholster': 'Leather Holster',
  'itemdesc-gunholster': 'Goes into a bag slot. Carries one pistol on your hip and has two pouch slots for ammunition. Draw and stow with the holster key.',
  'hotkey-holster': 'Modern Arsenal: draw / stow (sling and holster)',
  'holster-tt-sling': 'Holds 1 long gun and {0} ammunition or grenade stacks.',
  'holster-tt-holster': 'Holds 1 pistol and {0} ammunition stacks.',
  'holster-tt-carrying': 'Carrying: {0}',
  'holster-tt-empty': 'Carrying: nothing',
  'holster-tt-key': 'Draw / stow: {0}',
  'holster-err-nothing': 'Nothing to draw: the sling and the holster are empty.',
  'holster-err-noroom': 'No free slot for the item in your hand.',
  'holster-err-busy': 'Finish what you are doing first.',
  'holster-err-disabled': 'Slings and holsters are disabled on this server.',
};
fs.writeFileSync(path.join(DOCS, 'lang-keys-v06-holster.json'), JSON.stringify(lang, null, 2) + '\n');
console.log('v06-holster: 2 gear items + shapes + recipes, config/holster.json, hip attachment point patch, handbook page 20, ' + Object.keys(lang).length + ' lang keys -> docs/lang-keys-v06-holster.json');

if (process.argv.includes('--merge-lang')) {
  const p = path.join(ROOT, 'lang', 'en.json');
  const en = JSON.parse(fs.readFileSync(p, 'utf8'));
  let added = 0;
  for (const [k, v] of Object.entries(lang)) if (en[k] !== v) { en[k] = v; added++; }   // these keys are owned by this generator
  if (added) fs.writeFileSync(p, JSON.stringify(en, null, '\t') + '\n');
  console.log('lang/en.json: ' + added + ' key(s) added');
}
