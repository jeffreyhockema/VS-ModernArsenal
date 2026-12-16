#!/usr/bin/env node
// Target blocks of the gore feature: steel plate, ballistic gel, melon.
//   textures/block/target/{steel-plate,steel-stand,gel,melon-rind,melon-stem}.png
//   shapes/block/target/{steeltarget-stand,steeltarget-plate,geltarget,melontarget}.json   (z-fight checked by the caller / validate-refs)
//   blocktypes/target/{steeltarget,geltarget,melontarget}.json
//   recipes/grid/{steeltarget,geltarget}.json
//   config/handbook/03-modernarsenal-targets.json
//   docs/lang-keys-gore-targets.json
// Usage: node tools/gore/gen-targets.js
'use strict';
const path = require('path');
const { ASSETS, DOCS, clamp, mixc, rng, noiser, Img, writeFile, writeJson } = require('./lib.js');
const D = 'modernarsenal';
const smoothstep = (a, b, v) => { const t = Math.max(0, Math.min(1, (v - a) / (b - a))); return t * t * (3 - 2 * t); };
const px = (w, h, fn) => Img.paint(w, h, fn);
const sh = (c, d, a = 1) => [c[0] + d, c[1] + d, c[2] + d, a];
const TEX = path.join(ASSETS, 'textures', 'block', 'target'), SHP = path.join(ASSETS, 'shapes', 'block', 'target');

// ---------------------------------------------------------------- textures (16x16, VS pixel style)
(() => {
  const R = rng(5), N = noiser(5);
  // brushed plate steel, dark rim, four bolts, a few scratches
  writeFile(path.join(TEX, 'steel-plate.png'), px(16, 16, (x, y) => {
    let c = [128, 134, 144];
    const brush = N.fbm(x * 0.15, y * 1.6, 3);
    c = mixc([104, 110, 120], [150, 156, 166], brush);
    const edge = Math.min(x, y, 15 - x, 15 - y);
    if (edge === 0) c = [66, 70, 78]; else if (edge === 1) c = mixc(c, [172, 178, 188], 0.35);
    const bolt = [[2, 2], [13, 2], [2, 13], [13, 13]].some(([bx, by]) => (x - bx) ** 2 + (y - by) ** 2 <= 1.5);
    if (bolt) c = [58, 60, 66];
    if (((x * 7 + y * 3) % 31) === 0) c = [150, 156, 166];
    return sh(c, (R() - 0.5) * 8);
  }).png());
  writeFile(path.join(TEX, 'steel-stand.png'), px(16, 16, (x, y) => {
    let c = mixc([56, 60, 68], [84, 88, 98], N.fbm(x * 0.4, y * 0.4, 3));
    // rust: soft-edged blooms (smoothstep on low-frequency noise, not a hard threshold), orange core fading to brown, stretched
    // vertically like run streaks, so it reads as corrosion and not as square pixel blotches
    const bloom = N.fbm(x * 0.28 + 30, y * 0.16 + 5, 3) * 0.7 + N.fbm(x * 0.9, y * 0.1 + 9, 2) * 0.3;
    c = mixc(c, mixc([108, 62, 38], [158, 92, 48], N.fbm(x * 0.7 + 4, y * 0.7, 2)), smoothstep(0.5, 0.7, bloom) * 0.9);
    return sh(c, (R() - 0.5) * 8);
  }).png());
  // ballistic gel: amber, translucent, darker 1px frame, faint 5 cm grid, a few trapped bubbles
  writeFile(path.join(TEX, 'gel.png'), px(16, 16, (x, y) => {
    const n = N.fbm(x * 0.3 + 11, y * 0.3, 3);
    let c = mixc([226, 152, 52], [244, 186, 82], n), a = 0.56 + 0.1 * n;
    const edge = Math.min(x, y, 15 - x, 15 - y);
    if (edge === 0) { c = [168, 96, 28]; a = 0.85; }
    else if (edge === 1) { c = mixc(c, [255, 224, 150], 0.4); a = 0.62; }
    if (x === 8 || y === 8) { c = mixc(c, [150, 84, 24], 0.3); a = Math.max(a, 0.66); }
    const bubble = (x * 5 + y * 11) % 37 === 0 && edge > 2; if (bubble) { c = [255, 240, 200]; a = 0.8; }
    return sh(c, (R() - 0.5) * 6, a);
  }).png());
  writeFile(path.join(TEX, 'melon-rind.png'), px(16, 16, (x, y) => {
    const stripe = Math.sin(x * 1.1 + 2.5 * N.fbm(x * 0.2, y * 0.35, 2)) * 0.5 + 0.5;
    let c = mixc([40, 96, 42], [92, 156, 66], stripe * 0.8 + 0.2 * N.fbm(x * 0.6, y * 0.6, 2));
    return sh(c, (R() - 0.5) * 8);
  }).png());
  writeFile(path.join(TEX, 'melon-stem.png'), px(16, 16, (x, y) => sh(mixc([88, 70, 34], [130, 104, 52], N.fbm(x * 0.5, y * 0.5, 2)), (R() - 0.5) * 8)).png());
})();

// ---------------------------------------------------------------- shapes
const faces = (sz, tex, uvScale = 1, fullNS = false) => {
  const f = (a, b) => ({ texture: '#' + tex, uv: [0, 0, Math.min(16, a * uvScale), Math.min(16, b * uvScale)] });
  const full = () => ({ texture: '#' + tex, uv: [0, 0, 16, 16] });
  return { north: fullNS ? full() : f(sz[0], sz[1]), south: fullNS ? full() : f(sz[0], sz[1]), east: f(sz[2], sz[1]), west: f(sz[2], sz[1]), up: f(sz[0], sz[2]), down: f(sz[0], sz[2]) };
};
const box = (name, from, to, tex, extra = {}) => ({ name, from, to, faces: faces([to[0] - from[0], to[1] - from[1], to[2] - from[2]], tex, 1, !!extra.fullNS), ...(extra.fullNS ? {} : extra) });
const shape = (textures, elements) => ({ editor: { allAngles: false, entityTextureMode: false }, textureWidth: 16, textureHeight: 16, textures, elements });
const T = (n) => `${D}:block/target/${n}`;

// Geometry shared with the C# code (MABESteelTarget): pivot at (8, 3.5, 8) in 1/16 block, plate 9 wide (x 3.5..12.5).
const PLATE = { x0: 3.5, x1: 12.5, y0: 3, y1: 12, z0: 7.5, z1: 8.5, pivot: [8, 3.5, 8] };
writeJson(path.join(SHP, 'steeltarget-stand.json'), shape({ stand: T('steel-stand') }, [
  box('rail', [1, 0, 3], [15, 2, 13], 'stand'),
  box('postL', [2, 2, 7], [3.5, 6, 9], 'stand'),
  box('postR', [12.5, 2, 7], [14, 6, 9], 'stand'),
  box('pin', [2.2, 3, 7.6], [13.8, 4, 8.4], 'stand'),
]));
writeJson(path.join(SHP, 'steeltarget-plate.json'), shape({ plate: T('steel-plate') }, [
  box('body', [PLATE.x0, PLATE.y0, PLATE.z0], [PLATE.x1, 8, PLATE.z1], 'plate', { fullNS: true }),
  box('head', [5.5, 8, PLATE.z0], [10.5, PLATE.y1, PLATE.z1], 'plate', { fullNS: true }),
]));
writeJson(path.join(SHP, 'geltarget.json'), shape({ gel: T('gel') }, [box('gel', [1, 0, 1], [15, 14, 15], 'gel')]));
// v0.600 fix pass: the melon read as a cube with flat rind panels stuck on its sides (two 1 px slabs whose stripes restarted at
// each face's corner). Now a stepped round profile of nested boxes, each step half a pixel, and the rind UVs follow the block
// position (u = x or z, v = height), so the stripes run on across every step instead of restarting on each slab.
const posBox = (name, from, to, tex) => {
  const U = (a, b, c, d) => ({ texture: '#' + tex, uv: [a, b, c, d] });
  const [x0, y0, z0] = from, [x1, y1, z1] = to, v0 = 16 - y1, v1 = 16 - y0;
  return { name, from, to, faces: { north: U(16 - x1, v0, 16 - x0, v1), south: U(x0, v0, x1, v1), east: U(16 - z1, v0, 16 - z0, v1), west: U(z0, v0, z1, v1), up: U(x0, z0, x1, z1), down: U(x0, z0, x1, z1) } };
};
writeJson(path.join(SHP, 'melontarget.json'), shape({ rind: T('melon-rind'), stem: T('melon-stem') }, [
  posBox('core', [4, 0, 4], [12, 10, 12], 'rind'),                 // the crown and the flattened base it sits on
  posBox('belly', [3, 0.5, 3], [13, 9.5, 13], 'rind'),
  posBox('bellyX', [2, 1.5, 3.5], [14, 8.5, 12.5], 'rind'),         // the widest band, two half-pixel steps round
  posBox('bellyZ', [3.5, 1.6, 2], [12.5, 8.4, 14], 'rind'),
  posBox('round', [2.5, 1, 2.5], [13.5, 9, 13.5], 'rind'),         // fills the corners between the two bands
  box('stem', [7.5, 10, 7.5], [8.5, 11.5, 8.5], 'stem'),
]));

// ---------------------------------------------------------------- block types
const SIDES = { north: 0, east: 270, south: 180, west: 90 };
const bx = (x0, y0, z0, x1, y1, z1) => ({ x1: x0 / 16, y1: y0 / 16, z1: z0 / 16, x2: x1 / 16, y2: y1 / 16, z2: z1 / 16 });
const steelBoxes = () => {
  const list = [bx(1, 0, 3, 15, 2, 13), bx(2, 2, 7, 3.5, 6, 9), bx(12.5, 2, 7, 14, 6, 9), bx(PLATE.x0, PLATE.y0, PLATE.z0, PLATE.x1, PLATE.y1, PLATE.z1)];
  return list.map((b) => ({ ...b, rotateYByType: { '*-north': 0, '*-east': 270, '*-south': 180, '*-west': 90 } }));
};
const TAB = { general: ['*-north'], [D]: ['*-north'] };
writeJson(path.join(ASSETS, 'blocktypes', 'target', 'steeltarget.json'), {
  code: 'steeltarget',
  class: 'MABlockSteelTarget',
  entityClass: 'MABESteelTarget',
  behaviors: [{ name: 'HorizontalOrientable' }],
  variantgroups: [{ code: 'side', states: Object.keys(SIDES) }],
  shapeByType: Object.fromEntries(Object.entries(SIDES).map(([s, r]) => [`*-${s}`, { base: `${D}:block/target/steeltarget-stand`, rotateY: r }])),
  textures: { stand: { base: 'block/target/steel-stand' }, plate: { base: 'block/target/steel-plate' } },
  attributes: {
    handbook: { groupBy: ['steeltarget-*'] },
    reinforcable: true,
    toppleImpulse: 30,
    goreNoDecals: true,   // W2: do not stamp a static hole decal on this block (the plate moves; the lead marks are attached decals)
    resetSeconds: 6,
    // plate geometry in 1/16 block, shape space (read by MABESteelTarget): x0,x1,y0,y1,z0,z1, pivot x,y,z
    plate: [PLATE.x0, PLATE.x1, PLATE.y0, PLATE.y1, PLATE.z0, PLATE.z1, ...PLATE.pivot],
    plateShape: `${D}:shapes/block/target/steeltarget-plate.json`,
  },
  creativeinventory: TAB,
  blockmaterial: 'Metal',
  lightAbsorption: 0,
  faceCullMode: 'NeverCull',
  sidesolid: { all: false },
  sideopaque: { all: false },
  replaceable: 300,
  resistance: 3,
  maxStackSize: 8,
  collisionboxes: steelBoxes(),
  selectionboxes: steelBoxes(),
  sounds: { place: 'game:block/anvil', break: 'game:block/anvil', hit: 'game:block/anvil', walk: 'game:walk/stone' },
  guiTransform: { rotation: { x: -22, y: -45, z: 0 }, origin: { x: 0.5, y: 0.4, z: 0.5 }, scale: 1.1 },
  heldTpIdleAnimation: 'holdbothhandslarge',
});
const fruit = (code, kind, extra) => ({
  code,
  class: 'MABlockFruitTarget',
  entityClass: 'MABEFruitTarget',
  attributes: { handbook: { groupBy: [code + '-*'] }, kind, ...extra.attributes },
  creativeinventory: { general: ['*'], [D]: ['*'] },
  blockmaterial: 'Other',
  lightAbsorption: 0,
  sidesolid: { all: false },
  sideopaque: { all: false },
  replaceable: 300,
  resistance: 1,
  maxStackSize: 16,
  ...extra.block,
});
writeJson(path.join(ASSETS, 'blocktypes', 'target', 'geltarget.json'), fruit('geltarget', 'gel', {
  attributes: { hits: 24, goreHole: 'hole-gel', goreMaterial: 'gel' },
  block: {
    shape: { base: `${D}:block/target/geltarget` },
    textures: { gel: { base: 'block/target/gel' } },
    renderpass: 'Transparent',
    collisionbox: { x1: 1 / 16, y1: 0, z1: 1 / 16, x2: 15 / 16, y2: 14 / 16, z2: 15 / 16 },
    selectionbox: { x1: 1 / 16, y1: 0, z1: 1 / 16, x2: 15 / 16, y2: 14 / 16, z2: 15 / 16 },
    sounds: { place: 'game:block/plant', break: 'game:block/plant', hit: 'game:block/plant', walk: 'game:walk/grass' },
    guiTransform: { rotation: { x: -22, y: -45, z: 0 }, origin: { x: 0.5, y: 0.4, z: 0.5 }, scale: 1.15 },
  },
}));
writeJson(path.join(ASSETS, 'blocktypes', 'target', 'melontarget.json'), fruit('melontarget', 'melon', {
  attributes: { hits: 3, goreHole: 'hole-melon', goreMaterial: 'juice' },
  block: {
    shape: { base: `${D}:block/target/melontarget` },
    textures: { rind: { base: 'block/target/melon-rind' }, stem: { base: 'block/target/melon-stem' } },
    collisionbox: { x1: 2 / 16, y1: 0, z1: 2 / 16, x2: 14 / 16, y2: 10 / 16, z2: 14 / 16 },
    selectionbox: { x1: 2 / 16, y1: 0, z1: 2 / 16, x2: 14 / 16, y2: 10 / 16, z2: 14 / 16 },
    sounds: { place: 'game:block/plant', break: 'game:block/plant', hit: 'game:block/plant', walk: 'game:walk/grass' },
    guiTransform: { rotation: { x: -22, y: -45, z: 0 }, origin: { x: 0.5, y: 0.3, z: 0.5 }, scale: 1.4 },
  },
}));

// ---------------------------------------------------------------- recipes
writeJson(path.join(ASSETS, 'recipes', 'grid', 'steeltarget.json'), {
  ingredientPattern: 'PP,NI',
  ingredients: {
    P: { type: 'item', code: 'game:metalplate-steel' },
    N: { type: 'item', code: 'game:metalnailsandstrips-iron' },
    I: { type: 'item', code: 'game:ingot-iron' },
  },
  width: 2, height: 2,
  output: { type: 'block', code: `${D}:steeltarget-north`, quantity: 1 },
});
writeJson(path.join(ASSETS, 'recipes', 'grid', 'geltarget.json'), {
  ingredientPattern: 'FR,RF',
  ingredients: {
    F: { type: 'item', code: 'game:fat' },
    R: { type: 'item', code: 'game:resin' },
  },
  width: 2, height: 2,
  output: { type: 'block', code: `${D}:geltarget`, quantity: 1 },
});

// ---------------------------------------------------------------- handbook + lang
writeJson(path.join(ASSETS, 'config', 'handbook', '03-modernarsenal-targets.json'), { pageCode: 'modernarsenal-targets', title: `${D}:handbook-targets-title`, text: `${D}:handbook-targets-text` });
const lang = {
  'handbook-targets-title': 'Modern Arsenal: Targets',
  'handbook-targets-text':
    '<strong>Steel plate</strong><br>A silhouette plate on a stand. Every hit rings and swings the plate on its hinge and leaves a lead mark; hits that carry enough punch (.50 BMG, slugs, rockets) knock it down. It stands itself up again after a few seconds, or right-click it to stand it up and repaint it. Craft it from 2 steel plates, an iron ingot and iron nails.<br><br>' +
    '<strong>Ballistic gel</strong><br>A block of gel that shows what a round does: pistol and rifle rounds leave a clean hole, heavy rounds (7.62x51, .50, slugs, buckshot at point-blank range) and explosions burst it. Craft it from 2 animal fat and 2 resin.<br><br>' +
    '<strong>Melon</strong><br>Stand-in for a head. It bursts after a few hits, or in one go from heavy rounds. Available from the test menu.<br><br>' +
    '<strong>Target dummy</strong><br>Hits leave bullet holes in the wooden dummy and splinters fly. Right-click it with an empty hand to patch the holes.<br>',
  'target-help-reset': 'Stand up and repaint',
  'target-help-patch': 'Patch up',
  'testmenu-btn-steel': 'Steel plate',
  'testmenu-btn-gel': 'Ballistic gel',
  'testmenu-btn-melon': 'Melon',
};
for (const s of Object.keys(SIDES)) { lang[`block-steeltarget-${s}`] = 'Steel Plate Target'; lang[`blockdesc-steeltarget-${s}`] = 'A silhouette plate that rings, swings and topples when shot.'; }
lang['block-geltarget'] = 'Ballistic Gel';
lang['blockdesc-geltarget'] = 'A block of gel. Holes for small rounds, bursts for big ones.';
lang['block-melontarget'] = 'Melon Target';
lang['blockdesc-melontarget'] = 'A melon on a block. Bursts when shot.';
writeFile(path.join(DOCS, 'lang-keys-gore-targets.json'), JSON.stringify(lang, null, 2) + '\n');
console.log('targets: 5 textures, 4 shapes, 3 blocktypes, 2 recipes, handbook page, ' + Object.keys(lang).length + ' lang keys');
