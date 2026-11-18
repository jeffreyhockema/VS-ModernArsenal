// Generates ModernArsenal/assets/modernarsenal/{itemtypes,blocktypes,entities,recipes,lang}
// Run: node tools/datagen/gen.js   (output is strict JSON)
const fs = require('fs');
const path = require('path');
const ROOT = path.resolve(__dirname, '..', '..', 'ModernArsenal', 'assets', 'modernarsenal');
const D = 'modernarsenal';

function w(rel, obj) {
  const p = path.join(ROOT, rel);
  fs.mkdirSync(path.dirname(p), { recursive: true });
  fs.writeFileSync(p, JSON.stringify(obj, null, '\t') + '\n');
}
const TAB = { general: ['*'], modernarsenal: ['*'] };

// ---------------------------------------------------------------- storage helpers (ground storage, tool rack, shelf, display case)
// Shapes are only READ (bounding box in voxels). Vanilla conventions (verified against survival/itemtypes 1.22.7):
//   - GroundStorable behaviour; 'Quadrants' (4 per block), 'SingleCenter' (1), 'Messy12' (stacks, like blasting powder), 'Stacking' needs a pile model
//   - tool rack accepts items with attributes.rackable + toolrackTransform (bow/spear style; no `tool` needed)
//   - shelf: attributes.shelvable + displayable.shelf.size (voxels), display case: displaycaseable + onDisplayTransform
// Mesh space is 0..1 per block, i.e. shape voxels / 16, transforms rotate/scale about origin (0.5, 0.5, 0.5). The numbers are computed
// from the bounding box (centred, lying on the ground); they are a best effort and are listed in docs/reports/data-fixes.md for in-game tuning.
const SHAPES = path.join(ROOT, 'shapes');
const r3 = (n) => Math.round(n * 1000) / 1000;
function bbox(shapeRel) {
  const f = path.join(SHAPES, shapeRel.replace(/^modernarsenal:/, '') + '.json');
  const mn = [1e9, 1e9, 1e9], mx = [-1e9, -1e9, -1e9];
  const walkEl = (els) => { for (const e of els || []) { for (let i = 0; i < 3; i++) { mn[i] = Math.min(mn[i], e.from[i]); mx[i] = Math.max(mx[i], e.to[i]); } walkEl(e.children); } };
  walkEl(JSON.parse(fs.readFileSync(f, 'utf8')).elements);
  return { mn, mx, len: mx[0] - mn[0], h: mx[1] - mn[1], wd: mx[2] - mn[2], c: [(mn[0] + mx[0]) / 32, (mn[1] + mx[1]) / 32, (mn[2] + mx[2]) / 32] };
}
const clamp = (v, lo, hi) => Math.max(lo, Math.min(hi, v));
// long item lying on its side (rotation x 90), centred in its cell and resting on the floor
function lyingTransform(b, scale) {
  const tx = -scale * (b.c[0] - 0.5);
  const tz = -scale * (b.c[1] - 0.5);
  const ty = (b.wd / 32) * scale - 0.48;
  return { translation: { x: r3(tx), y: r3(ty), z: r3(tz) }, rotation: { x: 90, y: 0, z: 0 }, scale: r3(scale) };
}
// small item standing upright (natural orientation), centred, resting on the floor
function uprightTransform(b, scale) {
  const tx = -scale * (b.c[0] - 0.5);
  const tz = -scale * (b.c[2] - 0.5);
  const ty = 0.02 - (0.5 + scale * (b.mn[1] / 16 - 0.5));
  return { translation: { x: r3(tx), y: r3(ty), z: r3(tz) }, rotation: { x: 0, y: 0, z: 0 }, scale: r3(scale) };
}
// hangs sideways on a tool rack (barrel pointing right), centred like the vanilla hammer
function rackTransform(b, scale) {
  const tx = 0.225 - 0.5 - scale * (b.c[0] - 0.5);
  const ty = 0.19 - 0.5 - scale * (b.c[1] - 0.5);
  return { translation: { x: r3(tx), y: r3(ty), z: 0 }, rotation: { x: 0, y: 0, z: 0 }, scale: r3(scale) };
}
const GS_BOX = { x1: 0, y1: 0, z1: 0, x2: 1, y2: 0.125, z2: 1 };
const groundStorable = (layout) => [{ name: 'GroundStorable', properties: { layout, collisionBox: GS_BOX } }];
const shelfInfo = (b) => ({
  shelvable: true, displaycaseable: true,
  displayable: { shelf: { size: { width: clamp(Math.ceil(b.wd), 1, 16), height: clamp(Math.ceil(b.h), 1, 16), length: clamp(Math.ceil(b.mx[0] - b.mn[0]), 1, 16) } } },
  onDisplayTransform: { origin: { x: 0.5, y: 0, z: 0.5 }, scale: 0.75 },
});
// storage block for an item with ONE shape (or a representative shape); `layout` is the ground layout, opts.shelf adds shelf/display support
function storage(shapeRel, layout, opts = {}) {
  const b = bbox(shapeRel);
  const maxDim = Math.max(b.mx[0] - b.mn[0], b.h, b.wd) / 16;
  const att = {};
  if (opts.rack) {
    att.rackable = true;
    att.toolrackTransform = rackTransform(b, clamp(1.36 / ((b.mx[0] - b.mn[0]) / 16), 0.45, 3));
  }
  if (opts.lying) {
    const L = (b.mx[0] - b.mn[0]) / 16;
    att.groundStorageTransform = lyingTransform(b, layout === 'Quadrants' ? Math.min(1, 0.46 / L) : Math.min(1.1, 1.15 / L));
  } else {
    att.groundStorageTransform = uprightTransform(b, clamp(0.35 / maxDim, 0.6, 2));
  }
  if (opts.shelf) Object.assign(att, shelfInfo(b));
  if (opts.groupBy) att.handbook = { groupBy: opts.groupBy };
  return { behaviors: groundStorable(layout), attributes: att };
}
function mergeAttrs(obj, st) {
  obj.behaviors = st.behaviors;
  obj.attributes = Object.assign({}, obj.attributes || {}, st.attributes);
}

// ---------------------------------------------------------------- guns
const CAT = {
  pistol:   { slots: ['muzzle', 'magazine', 'underbarrel'], adsMove: 0.8,  adsTime: 0.15, noise: 32, held: 1.0,  fire: 'suppressed-pistol', reload: 'reload-pistol', anim: 'holdbothhands' },
  smg:      { slots: ['optic', 'muzzle', 'magazine', 'underbarrel'], adsMove: 0.75, adsTime: 0.18, noise: 40, held: 1.0, fire: 'suppressed-pistol', reload: 'reload-smg', anim: 'holdbothhands' },
  rifle:    { slots: ['optic', 'muzzle', 'magazine', 'underbarrel'], adsMove: 0.65, adsTime: 0.25, noise: 40, held: 1.0, fire: 'suppressed-rifle', reload: 'reload-rifle', anim: 'holdbothhandslarge' },
  shotgun:  { slots: ['optic', 'underbarrel'], adsMove: 0.7, adsTime: 0.22, noise: 48, held: 1.0, fire: null, reload: 'shell-insert', anim: 'holdbothhandslarge' },
  battle:   { slots: ['optic', 'muzzle', 'magazine', 'underbarrel'], adsMove: 0.65, adsTime: 0.25, noise: 40, held: 1.0, fire: 'suppressed-rifle', reload: 'reload-rifle', anim: 'holdbothhandslarge' },
  sniper:   { slots: ['muzzle', 'magazine'], adsMove: 0.5, adsTime: 0.4, noise: 60, held: 0.92, fire: 'suppressed-rifle', reload: 'reload-sniper', anim: 'holdbothhandslarge' },
  lmg:      { slots: ['optic', 'magazine', 'underbarrel'], adsMove: 0.45, adsTime: 0.45, noise: 64, held: 0.85, fire: null, reload: 'reload-lmg', anim: 'holdbothhandslarge' },
  launcher: { slots: [], adsMove: 0.55, adsTime: 0.4, noise: 64, held: 0.85, fire: null, reload: 'reload-rpg', anim: 'holdbothhandslarge' },
};
// per-gun noise radius (blocks) where it differs from the category default (review2 B1/B3/B4/B9)
const NOISE = { deagle: 44, spas12: 52, barrett: 90 };
// id, name, cat, caliber, dmg, pellets, rpm, modes, action, cycle, mag, reload, rtype, hip, ads, recP, recY, fall, range, zoom, dur, hs, reliab, tier
const GUNS = [
  ['m1911', 'M1911', 'pistol', '45acp', 6.0, 1, 400, ['semi'], 'semi', 0, 7, 1.6, 'mag', 2.5, 0.6, 1.6, 0.5, 20, 50, 1.25, 800, 1.6, 1.0, 'iron'],
  ['m9', 'M9 Beretta', 'pistol', '9mm', 5.0, 1, 450, ['semi'], 'semi', 0, 15, 1.5, 'mag', 2.2, 0.5, 1.2, 0.4, 20, 50, 1.25, 900, 1.6, 1.0, 'iron'],
  ['deagle', 'Desert Eagle', 'pistol', '50ae', 14.0, 1, 170, ['semi'], 'semi', 0, 7, 1.9, 'mag', 3.0, 0.6, 4.4, 1.0, 30, 70, 1.3, 600, 1.7, 0.8, 'steel'],
  ['mp5', 'MP5', 'smg', '9mm', 4.5, 1, 800, ['auto', 'burst', 'semi'], 'auto', 0, 30, 2.3, 'mag', 3.0, 0.8, 0.8, 0.35, 25, 55, 1.35, 1500, 1.5, 1.0, 'iron'],
  ['ump45', 'UMP45', 'smg', '45acp', 5.8, 1, 600, ['auto', 'burst', 'semi'], 'auto', 0, 25, 2.4, 'mag', 3.2, 0.9, 1.1, 0.4, 25, 55, 1.35, 1500, 1.5, 1.0, 'iron'],
  ['m4a1', 'M4A1', 'rifle', '556', 6.5, 1, 800, ['auto', 'burst', 'semi'], 'auto', 0, 30, 2.4, 'mag', 3.5, 0.3, 1.1, 0.4, 50, 110, 1.5, 2000, 1.6, 1.0, 'steel'],
  ['ak47', 'AK-47', 'rifle', '762x39', 8.5, 1, 600, ['auto', 'semi'], 'auto', 0, 30, 2.6, 'mag', 4.0, 0.4, 1.6, 0.6, 45, 100, 1.5, 2400, 1.6, 0.5, 'iron'],
  ['scarh', 'SCAR-H', 'battle', '762x51', 9.5, 1, 550, ['auto', 'semi'], 'auto', 0, 20, 2.6, 'mag', 3.8, 0.3, 1.9, 0.6, 60, 130, 1.5, 2000, 1.6, 1.0, 'steel'],
  ['r870', 'Remington 870', 'shotgun', '12ga', 3.5, 8, 70, ['semi'], 'pump', 0.75, 6, 0.55, 'single', 6.0, 4.5, 4.0, 1.0, 8, 25, 1.15, 1200, 1.3, 1.0, 'iron'],
  ['spas12', 'SPAS-12', 'shotgun', '12ga', 3.2, 8, 140, ['semi'], 'semi', 0, 8, 0.5, 'single', 6.5, 5.0, 3.5, 1.0, 8, 25, 1.15, 1200, 1.3, 0.8, 'steel'],
  ['m40a3', 'M40A3', 'sniper', '762x51', 28.0, 1, 40, ['semi'], 'bolt', 1.2, 5, 2.6, 'mag', 8.0, 0.0, 5.0, 0.8, 150, 220, 6.0, 1200, 2.5, 1.0, 'steel'],
  ['barrett', 'Barrett M82', 'sniper', '50bmg', 45.0, 1, 60, ['semi'], 'semi', 0, 5, 4.2, 'mag', 12.0, 0.05, 9.0, 1.5, 200, 280, 8.0, 800, 2.0, 0.8, 'steel'],
  ['m249', 'M249 SAW', 'lmg', '556', 6.0, 1, 700, ['auto'], 'auto', 0, 100, 6.0, 'mag', 6.0, 0.9, 1.0, 0.5, 55, 120, 1.4, 3000, 1.4, 0.9, 'steel'],
  ['rpg7', 'RPG-7', 'launcher', 'rocket', 40.0, 1, 30, ['semi'], 'semi', 0, 1, 3.5, 'mag', 2.0, 1.0, 6.0, 1.0, 200, 200, 1.4, 200, 1.0, 1.0, 'steel'],
];

// Render keys (gui/tpHand/ground transforms, hold animation, ADS view model, heldItemPitchFollow) are NOT generated here:
// they are derived from the VS render math by tools/shapepreview/derive-transforms.js into config/mountpoints/<gun>.json and
// docs/transforms-misc.json, and merged by tools/merge/merge-transforms.js, which this script runs at the end.
const gunTransforms = () => ({});

for (const g of GUNS) {
  const [id, , cat, cal, dmg, pel, rpm, modes, action, cycle, mag, rel, rtype, hip, ads, rp, ry, fs0, range, zoom, dur, hs, relia] = g;
  const c = CAT[cat];
  const sniper = cat === 'sniper';
  const obj = {
    code: `gun-${id}`,
    class: 'MAItemFirearm',
    tags: ['weapon', 'weapon-ranged'],
    maxstacksize: 1,
    durability: dur,
    shape: { base: `${D}:item/gun/${id}` },
    creativeinventory: TAB,
    attributes: {
      firearm: {
        category: cat, caliber: cal,
        damage: dmg, pellets: pel, headshotMult: hs, penetration: id === 'barrett' ? 2 : 0,
        rpm, fireModes: modes, burstCount: 3, action, cycleTime: cycle,
        magSize: mag, reloadTime: rel, reloadType: rtype,
        hipSpread: hip, adsSpread: ads, moveSpreadMult: 1.8,
        recoilPitch: rp, recoilYaw: ry,
        falloffStart: fs0, range, minDamageMult: cat === 'shotgun' ? 0.2 : (cat === 'launcher' ? 1.0 : 0.5),
        adsZoom: zoom, adsTime: c.adsTime, adsMoveSpeedMult: c.adsMove, heldMoveSpeedMult: c.held,
        integralScope: sniper, scopeOverlay: sniper,
        noiseRadius: NOISE[id] || c.noise, reliability: relia,
        attachmentSlots: c.slots,
        projectile: id === 'rpg7' ? `${D}:rocket` : null,
        sounds: {
          fire: `${D}:sounds/weapon/${id}-fire`,
          fireSuppressed: c.fire ? `${D}:sounds/weapon/${c.fire}` : null,
          reload: `${D}:sounds/weapon/${c.reload}`,
          cycle: action === 'pump' ? `${D}:sounds/weapon/pump` : (action === 'bolt' ? `${D}:sounds/weapon/bolt-cycle` : null),
          dry: `${D}:sounds/weapon/dryfire`,
          firemode: `${D}:sounds/weapon/firemode`,
          jam: `${D}:sounds/weapon/jam`,
          unjam: `${D}:sounds/weapon/unjam`,
        },
      },
    },
    ...gunTransforms(cat),
  };
  // storage: pistols lie in a ground quadrant and fit shelves/display cases; every gun hangs on a tool rack
  mergeAttrs(obj, storage(`item/gun/${id}`, cat === 'pistol' ? 'Quadrants' : 'SingleCenter', { lying: true, rack: true, shelf: cat === 'pistol' }));
  if (id === 'rpg7') obj.attributes.firearm.launchSpeed = 32; // blocks per second (rocket drop comes from the entity's gravityFactor)
  w(`itemtypes/gun/${id}.json`, obj);
}

// ---------------------------------------------------------------- ammo
const CAL = {
  '9mm': ['9mm Parabellum Rounds', 64], '45acp': ['.45 ACP Rounds', 64], '50ae': ['.50 AE Rounds', 64],
  '556': ['5.56x45mm NATO Rounds', 64], '762x39': ['7.62x39mm Rounds', 64], '762x51': ['7.62x51mm NATO Rounds', 64],
  '12ga': ['12 Gauge Shells', 32], '50bmg': ['.50 BMG Rounds', 32], 'rocket': ['PG-7V Rocket', 4],
};
const calStates = Object.keys(CAL);
const stackBy = {}, attrBy = {};
for (const k of calStates) { stackBy[`ammo-${k}`] = CAL[k][1]; attrBy[`ammo-${k}`] = { ammo: { caliber: k } }; }
const AMMO_ST = storage(`item/ammo/556`, 'Messy12', { shelf: true });
for (const k of calStates) {
  const st = storage(`item/ammo/${k}`, 'Messy12', { shelf: true, groupBy: ['ammo-*'] });
  attrBy[`ammo-${k}`] = Object.assign(attrBy[`ammo-${k}`], st.attributes);
}
const itemXf = () => ({}); // transforms come from docs/transforms-misc.json via tools/merge/merge-transforms.js
w('itemtypes/ammo.json', {
  code: 'ammo', class: 'MAItemAmmo',
  variantgroups: [{ code: 'caliber', states: calStates }],
  behaviors: AMMO_ST.behaviors,
  maxstacksizeByType: stackBy,
  shape: { base: `${D}:item/ammo/{caliber}` },
  attributesByType: attrBy,
  creativeinventory: TAB,
  ...itemXf(2.6, 0.7),
});

// ---------------------------------------------------------------- grenades
const GREN_ST = { frag: storage('item/grenade/frag', 'Messy12', { shelf: true, groupBy: ['grenade-*'] }), flash: storage('item/grenade/flash', 'Messy12', { shelf: true, groupBy: ['grenade-*'] }) };
w('itemtypes/grenade.json', {
  code: 'grenade', class: 'MAItemGrenade',
  behaviors: GREN_ST.frag.behaviors,
  variantgroups: [{ code: 'type', states: ['frag', 'flash'] }],
  maxstacksize: 8,
  shape: { base: `${D}:item/grenade/{type}` },
  attributesByType: {
    'grenade-frag': { grenade: { type: 'frag', fuse: 3.5, maxThrowCharge: 0.5, throwSpeed: 0.9, injureRadius: 5, damage: 30, destructionRadius: 2, entity: `${D}:grenade-frag`,
      sounds: { pin: `${D}:sounds/explosive/pin`, throw: `${D}:sounds/explosive/grenade-throw`, bounce: `${D}:sounds/explosive/bounce`, explode: `${D}:sounds/explosive/explosion` } } },
    'grenade-flash': { grenade: { type: 'flash', fuse: 1.8, maxThrowCharge: 0.5, throwSpeed: 0.9, injureRadius: 0, damage: 0, destructionRadius: 0, flashRadius: 14, flashDuration: 4, stunRadius: 8, stunTime: 3, entity: `${D}:grenade-flash`,
      sounds: { pin: `${D}:sounds/explosive/pin`, throw: `${D}:sounds/explosive/grenade-throw`, bounce: `${D}:sounds/explosive/bounce`, explode: `${D}:sounds/explosive/flashbang`, ringing: `${D}:sounds/explosive/tinnitus` } } },
  },
  heldTpUseAnimation: 'interactstatic',
  creativeinventory: TAB,
  ...itemXf(2.8, 0.7),
});

{ // grenade storage attributes (per type)
  const p = path.join(ROOT, 'itemtypes/grenade.json'), o = JSON.parse(fs.readFileSync(p, 'utf8'));
  for (const t of ['frag', 'flash']) Object.assign(o.attributesByType[`grenade-${t}`], GREN_ST[t].attributes);
  w('itemtypes/grenade.json', o);

