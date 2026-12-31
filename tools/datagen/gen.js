// Generates ModernArsenal/assets/modernarsenal/{itemtypes,blocktypes,entities,recipes,lang}
// Run: node tools/datagen/gen.js   (output is strict JSON)
const fs = require('fs');
const path = require('path');
const ROOT = path.resolve(__dirname, '..', '..', 'ModernArsenal', 'assets', 'modernarsenal');
const D = 'modernarsenal';
const BAYONET = require('./gen-v06-bayonet.js');   // v06-bayonet
const V06G = require('./gen-v06g.js');   // v06g-gunpack: the 1915+ gun pack data (8 guns, ammo texts, traders)
const HEAVY = require('./gen-v052-heavy.js');   // v052-heavy: bipods, barrel heat, the Thompson drum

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
function bbox(shapeRel, ignore) {   // v0.600 fix2: ignore = element names the item shape leaves out (ignoreElements)
  const f = path.join(SHAPES, shapeRel.replace(/^modernarsenal:/, '') + '.json');
  const mn = [1e9, 1e9, 1e9], mx = [-1e9, -1e9, -1e9];
  const walkEl = (els) => { for (const e of els || []) { if (!(ignore && ignore.includes(e.name))) for (let i = 0; i < 3; i++) { mn[i] = Math.min(mn[i], e.from[i]); mx[i] = Math.max(mx[i], e.to[i]); } walkEl(e.children); } };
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
// long gun leaning upright against a wall (v052-wallgun; ground storage block modernarsenal:leanedgun, layout WallHalves, two guns per
// wall block at +-0.25 along the wall; local +z of the cell points at the wall). Shape space: x = butt (0) to muzzle, y up, z across.
// rotation z 90 stands the muzzle up and turns the gun's side to face along the wall; the gun is scaled like the floor pose (so it
// stays the same size), its butt rests on the floor (y 0.02), it is centred across the wall block and its back touches the wall.
// Derived from the shape bounds, nothing is tuned per gun.
function leanTransform(b, scale) {
  const tx = scale * (b.c[1] - 0.5);                              // centre the profile height (becomes x) in the cell
  const ty = 0.02 - 0.5 - scale * (b.mn[0] / 16 - 0.5);           // butt on the floor
  const tz = 0.95 - 0.5 - scale * (b.mx[2] / 16 - 0.5);           // back plane against the wall (0.05 gap)
  return { translation: { x: r3(tx), y: r3(ty), z: r3(tz) }, rotation: { x: 0, y: 0, z: 90 }, scale: r3(scale) };
}
const GS_BOX = { x1: 0, y1: 0, z1: 0, x2: 1, y2: 0.125, z2: 1 };
// guns need ctrl+shift to lean on the ground (plain sneak + right click is how you use blocks, benches and racks with a gun in hand)
const groundStorable = (layout, ctrl, lean) => [...(lean ? [{ name: 'MALeanable' }] : []), { name: 'GroundStorable', properties: { layout, ...(ctrl ? { ctrlKey: true } : {}), collisionBox: GS_BOX } }];
const shelfInfo = (b) => ({
  shelvable: true, displaycaseable: true,
  displayable: { shelf: { size: { width: clamp(Math.ceil(b.wd - 0.01), 1, 16), height: clamp(Math.ceil(b.h - 0.01), 1, 16), length: clamp(Math.ceil(b.mx[0] - b.mn[0] - 0.01), 1, 16) } } },
  onDisplayTransform: { origin: { x: 0.5, y: 0, z: 0.5 }, scale: 0.75 },
});
// v060-fix-back: ONE world scale for guns lying on the floor, leaning on a wall and hanging on the MA gun rack (0.5 = true size,
// 0.55 = 1.1x), so a carbine is shorter than a Barrett and a pistol is pistol sized wherever it is put down. Same number as
// src/Showcase/RackLayout.cs WorldScale: keep them in sync. Only the very longest guns are capped (WORLD_MAX_LEN blocks).
const WORLD_SCALE = 0.55, WORLD_MAX_LEN = 1.6;
const worldScale = (L) => Math.min(WORLD_SCALE, WORLD_MAX_LEN / L);
// storage block for an item with ONE shape (or a representative shape); `layout` is the ground layout, opts.shelf adds shelf/display support
// (opts.gun: a firearm, drawn at the world scale above instead of fit to its cell)
function storage(shapeRel, layout, opts = {}) {
  const b = bbox(shapeRel, opts.ignore);
  const maxDim = Math.max(b.mx[0] - b.mn[0], b.h, b.wd) / 16;
  const att = {};
  if (opts.rack) {
    att.rackable = true;
    att.toolrackTransform = rackTransform(b, clamp(1.36 / ((b.mx[0] - b.mn[0]) / 16), 0.45, 3));
  }
  if (opts.lying) {
    const L = (b.mx[0] - b.mn[0]) / 16;
    att.groundStorageTransform = lyingTransform(b, opts.gun ? worldScale(L) : layout === 'Quadrants' ? Math.min(1, 0.46 / L) : Math.min(1.1, 1.15 / L));
  } else {
    att.groundStorageTransform = uprightTransform(b, clamp(0.35 / maxDim, 0.6, 2));
  }
  if (opts.lean) att.groundLeanTransform = leanTransform(b, opts.gun ? worldScale((b.mx[0] - b.mn[0]) / 16) : Math.min(1.1, 1.15 / ((b.mx[0] - b.mn[0]) / 16)));
  if (opts.shelf) Object.assign(att, shelfInfo(b));
  if (opts.groupBy) att.handbook = { groupBy: opts.groupBy };
  return { behaviors: groundStorable(layout, opts.ctrl, opts.lean), attributes: att };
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
  lmg:      { slots: ['optic', 'underbarrel'], adsMove: 0.45, adsTime: 0.45, noise: 64, held: 0.85, fire: null, reload: 'reload-lmg', anim: 'holdbothhandslarge' },
  ...V06G.CAT,   // v06g-gunpack: hunting
  launcher: { slots: [], adsMove: 0.55, adsTime: 0.4, noise: 64, held: 0.85, fire: null, reload: 'reload-rpg', anim: 'holdbothhandslarge' },
};
// per-gun noise radius (blocks) where it differs from the category default (review2 B1/B3/B4/B9)
const NOISE = { deagle: 44, spas12: 52, barrett: 90, ...V06G.NOISE };   // v06g-gunpack
// real barrel length (mm): sets each load's muzzle velocity (Shared.Ballistics.MuzzleVelocity, v0.5 ballistics)
const BARREL_MM = { m1911: 127, m9: 125, deagle: 152, mp5: 225, ump45: 200, m4a1: 368, ak47: 415, scarh: 406, r870: 470, spas12: 546, m40a3: 635, barrett: 737, m249: 465, rpg7: 950, ...V06G.BARREL_MM };   // v06g-gunpack
// id, name, cat, caliber, dmg, pellets, rpm, modes, action, cycle, mag, reload, rtype, hip, ads, recP, recY, fall, range, zoom, dur, hs, reliab
// shotgun pattern (inches of diameter per yard; docs/reports/v05-fixup.md): R870 modified choke, SPAS-12 cylinder bore
const PATTERN_IN_PER_YD = { r870: 0.75, spas12: 1.0, ...V06G.PATTERN_IN_PER_YD };   // v06g-gunpack: win21 0.65
const GUNS = [
  ['m1911', 'M1911A1', 'pistol', '45acp', 6.0, 1, 400, ['semi'], 'semi', 0, 7, 1.6, 'mag', 2.5, 0.6, 1.6, 0.5, 20, 50, 1.25, 800, 1.6, 1.0],
  ['m9', 'M9 Beretta', 'pistol', '9mm', 5.0, 1, 450, ['semi'], 'semi', 0, 15, 1.5, 'mag', 2.2, 0.5, 1.2, 0.4, 20, 50, 1.25, 900, 1.6, 1.0],
  ['deagle', 'Desert Eagle', 'pistol', '50ae', 14.0, 1, 170, ['semi'], 'semi', 0, 7, 1.9, 'mag', 3.0, 0.6, 4.4, 1.0, 30, 70, 1.3, 600, 1.7, 0.8],
  ['mp5', 'MP5', 'smg', '9mm', 5.0, 1, 800, ['auto', 'burst', 'semi'], 'auto', 0, 30, 2.3, 'mag', 3.0, 0.8, 0.8, 0.35, 25, 55, 1.35, 1500, 1.5, 1.0],
  ['ump45', 'UMP45', 'smg', '45acp', 5.8, 1, 600, ['auto', 'burst', 'semi'], 'auto', 0, 25, 2.4, 'mag', 3.2, 0.9, 1.1, 0.4, 25, 55, 1.35, 1500, 1.5, 1.0],
  ['m4a1', 'M4A1', 'rifle', '556', 6.5, 1, 800, ['auto', 'burst', 'semi'], 'auto', 0, 30, 2.4, 'mag', 3.5, 0.3, 1.1, 0.4, 50, 110, 1.5, 2000, 1.6, 1.0],
  ['ak47', 'AK-47', 'rifle', '762x39', 8.5, 1, 600, ['auto', 'semi'], 'auto', 0, 30, 2.6, 'mag', 4.0, 0.4, 1.6, 0.6, 45, 100, 1.5, 2400, 1.6, 0.5],
  ['scarh', 'SCAR-H', 'battle', '762x51', 9.5, 1, 550, ['auto', 'semi'], 'auto', 0, 20, 2.6, 'mag', 3.8, 0.3, 1.9, 0.6, 60, 130, 1.5, 2000, 1.6, 1.0],
  ['r870', 'Remington 870', 'shotgun', '12ga', 3.5, 8, 70, ['semi'], 'pump', 0.75, 6, 0.55, 'single', 3.0, 1.0, 4.0, 1.0, 8, 25, 1.15, 1200, 1.3, 1.0],
  ['spas12', 'SPAS-12', 'shotgun', '12ga', 3.2, 8, 140, ['semi'], 'semi', 0, 8, 0.5, 'single', 3.0, 1.2, 3.5, 1.0, 8, 25, 1.15, 1200, 1.3, 0.8],
  ['m40a3', 'M40A3', 'sniper', '762x51', 17.0, 1, 40, ['semi'], 'bolt', 1.2, 5, 2.6, 'mag', 8.0, 0.0, 5.0, 0.8, 150, 220, 6.0, 1200, 2.5, 1.0],
  ['barrett', 'Barrett M82', 'sniper', '50bmg', 45.0, 1, 60, ['semi'], 'semi', 0, 5, 4.2, 'mag', 12.0, 0.05, 9.0, 1.5, 200, 280, 8.0, 800, 2.0, 0.8],
  ['m249', 'M249 SAW', 'lmg', '556', 6.0, 1, 700, ['auto'], 'auto', 0, 100, 6.0, 'mag', 6.0, 0.9, 1.0, 0.5, 55, 120, 1.4, 3000, 1.4, 0.9],
  ['rpg7', 'RPG-7', 'launcher', 'rocket', 40.0, 1, 30, ['semi'], 'semi', 0, 1, 3.5, 'mag', 2.0, 1.0, 6.0, 1.0, 200, 200, 1.4, 200, 1.0, 1.0],
];
GUNS.push(...V06G.GUNS);   // v06g-gunpack: rows 16-23 (the M79 is #15, generated by gen-v06-launchers.js)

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
        noiseRadius: NOISE[id] || c.noise, reliability: relia, barrelMm: BARREL_MM[id], patternInPerYd: PATTERN_IN_PER_YD[id],
        attachmentSlots: BAYONET.slotsFor(id, c.slots),   // v06-bayonet: the AK-47 and M4A1 also get a bayonet slot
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
  if (id === 'barrett') obj.attributes.firearm.sounds.reload = 'modernarsenal:sounds/weapon/reload-barrett';   // v051 sound: semi-auto, no Mosin bolt in the remote reload
  V06G.patchGun(id, obj.attributes.firearm, c);   // v06g-gunpack: soundRange, held speed, slots, per-gun sounds
  HEAVY.patchGun(id, obj.attributes.firearm, cat);   // v052-heavy: bipod geometry, barrel heat
  // storage: pistols lie in a ground quadrant and fit shelves/display cases; every gun hangs on a tool rack
  mergeAttrs(obj, storage(`item/gun/${id}`, cat === 'pistol' ? 'Quadrants' : 'SingleCenter', { lying: true, rack: true, ctrl: true, lean: cat !== 'pistol', shelf: cat === 'pistol', gun: true }));
  if (id === 'rpg7') obj.attributes.firearm.launchSpeed = 32; // blocks per second (rocket drop comes from the entity's gravityFactor)
  w(`itemtypes/gun/${id}.json`, obj);
}

// ---------------------------------------------------------------- ammo
// Standard rounds keep `ammo-<caliber>`; special types are `ammo-<caliber>-<type>` (table: tools/datagen/ammo-types.js).
// real-world data (0.5): generates config/ballistics/loads.json BEFORE the items so that items and recipes can read it
const BD = require('./ballistics-data.js');
BD.write();
const AT = require('./ammo-types.js');
const CAL = AT.CAL;
const calStates = Object.keys(CAL);
const AMMO_ITEMS = AT.allItems();
const stackBy = {}, attrBy = {}, shapeByAmmo = {};
const AMMO_ST = storage(`item/ammo/556`, 'Messy12', { shelf: true });
for (const it of AMMO_ITEMS) {
  stackBy[it.code] = CAL[it.cal][1];
  shapeByAmmo[it.code] = { base: `${D}:item/ammo/${it.cal}` };
  const st = storage(`item/ammo/${it.cal}`, 'Messy12', { shelf: true, groupBy: ['ammo-*'] });
  attrBy[it.code] = Object.assign({ ammo: it.props }, st.attributes);
}
const itemXf = () => ({}); // transforms come from docs/transforms-misc.json via tools/merge/merge-transforms.js
w('itemtypes/ammo.json', {
  code: 'ammo', class: 'MAItemAmmo',
  variantgroups: [{ code: 'caliber', states: AMMO_ITEMS.map((it) => it.state) }],
  behaviors: AMMO_ST.behaviors,
  maxstacksizeByType: stackBy,
  shapeByType: shapeByAmmo,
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

}

// ---------------------------------------------------------------- attachments
const ATT = {
  reddot:     { slot: 'optic', compatible: ['smg', 'rifle', 'battle', 'lmg', 'shotgun'], adsZoom: 1.6, adsSpreadMult: 0.85 },
  acog:       { slot: 'optic', compatible: ['smg', 'rifle', 'battle', 'lmg'], adsZoom: 4.0, adsTimeMult: 1.25, adsSpreadMult: 0.7 },
  scope:      { slot: 'optic', compatible: ['rifle', 'battle'], adsZoom: 8.0, scopeOverlay: true, adsTimeMult: 1.5, adsSpreadMult: 0.5 },
  suppressor: { slot: 'muzzle', compatible: ['pistol', 'smg', 'rifle', 'battle', 'sniper'], suppressed: true, noiseMult: 0.3, damageMult: 0.92, rangeMult: 0.85, scaleByCategory: { pistol: 0.88 } },   // v0.700: 33 mm across on a pistol
  // no 'lmg': a 150-round box on a 100-round belt gun is not a thing (review2 B5)
  // v0.700: the size that magazine really comes in for each gun, not 1.5 times the standard one, and a quarter slower to reload. Factory or common
  // aftermarket sizes (docs/reports/v0601-guns.md); the UMP45's 30 is ours: no longer magazine was made for it. magMult = guns of other mods.
  extmag:     { slot: 'magazine', compatible: ['pistol', 'smg', 'rifle', 'battle', 'sniper'], magMult: 1.5, reloadMult: 1.25,
    magSizes: { m1911: 10, m9: 20, deagle: 10, mp5: 40, ump45: 30, thompson: 30, m4a1: 40, ak47: 40, scarh: 30, m40a3: 10, barrett: 10 },
    gunModels: require('../modelgen/gen-extmags.js').gunModels() },   // the gun's own magazine, longer, in place of its normal one
  foregrip:   { slot: 'underbarrel', compatible: ['smg', 'rifle', 'battle', 'lmg', 'shotgun'], recoilMult: 0.75, hipSpreadMult: 0.9 },
  // 0.520 (user decision 2026-12-04): the laser fits the M249 (real ones carry AN/PEQ-2 / PEQ-15 aiming lasers on their rails; the
  // other 'lmg' guns, the BAR and the Lewis, have no underbarrel slot) and no longer fits the 1920s-30s guns: lasers came in the 1960s.
  // A laser already fitted on one of excludeGuns is taken off and given back (Shared/AttachmentMigration.cs).
  laser:      { slot: 'underbarrel', compatible: ['pistol', 'smg', 'rifle', 'battle', 'lmg', 'shotgun'], excludeGuns: ['thompson', 'win21', 'sw27'], hipSpreadMult: 0.6, laser: true, scaleByCategory: { pistol: 0.68 } },   // v0.700: a pistol-size laser
};
for (const n of V06G.ATT_HUNTING) ATT[n].compatible = ATT[n].compatible.concat('hunting');   // v06g-gunpack: the hunting category takes scopes, red dots and suppressors
Object.assign(ATT, BAYONET.ATT);   // v06-bayonet: bayonet-6kh2, bayonet-m9
Object.assign(ATT, HEAVY.ATT);     // v052-heavy: the Thompson 50-round drum
for (const [n, a] of Object.entries(ATT)) {
  const att = { slot: a.slot, compatible: a.compatible, scopeOverlay: false, hipSpreadMult: 1.0, adsSpreadMult: 1.0, recoilMult: 1.0, magMult: 1.0, noiseMult: 1.0, damageMult: 1.0, rangeMult: 1.0, adsTimeMult: 1.0, suppressed: false, laser: false };
  Object.assign(att, a); delete att.durability;   // v06-bayonet: item-level durability, not an attachment attribute
  w(`itemtypes/attachment/${n}.json`, {
    code: `attachment-${n}`, class: 'MAItemAttachment', maxstacksize: 1, durability: a.durability,
    shape: { base: `${D}:item/attachment/${n}` },
    behaviors: groundStorable('Quadrants'),
    attributes: Object.assign({ attachment: att }, storage(`item/attachment/${n}`, 'Quadrants', { shelf: true }).attributes),
    creativeinventory: TAB,
    ...itemXf(3, 0.8),
  });
}

// ---------------------------------------------------------------- gunparts
const PARTS = [];
for (const p of ['barrelshort', 'barrellong', 'barrelheavy', 'receiversmall', 'receiverlarge', 'mechanism'])
  for (const m of ['iron', 'steel']) if (!(p === 'barrelheavy' && m === 'iron')) PARTS.push(`${p}-${m}`);
PARTS.push('launchtube-steel', 'stock', 'grip', 'lens');
const shapeBy = {};
for (const s of PARTS) shapeBy[`gunpart-${s}`] = { base: `${D}:item/gunpart/${/-iron$/.test(s) && fs.existsSync(path.join(SHAPES, `item/gunpart/${s}.json`)) ? s : s.replace(/-(iron|steel)$/, "")}` };   // v051-art-items: iron parts have their own darker, pitted shapes
const partAttrs = {};
for (const sx of PARTS) partAttrs[`gunpart-${sx}`] = storage(`item/gunpart/${sx.replace(/-(iron|steel)$/, '')}`, 'Messy12', { shelf: true, groupBy: ['gunpart-*'] }).attributes;
w('itemtypes/gunpart.json', {
  code: 'gunpart', class: 'MAItemGunPart',   // v053-meteoric: names and describes the meteoric iron parts (Gunsmith/MAItemGunPart.cs)
  behaviors: groundStorable('Messy12'),
  attributesByType: partAttrs,
  variantgroups: [{ code: 'type', states: PARTS }],
  maxstacksize: 16,
  shapeByType: shapeBy,
  creativeinventory: TAB,
  ...itemXf(3, 0.8),
});

// ---------------------------------------------------------------- gunkit
w('itemtypes/gunkit.json', {
  code: 'gunkit', class: 'MAItemGunKit', maxstacksize: 1, durability: 4,
  behaviors: groundStorable('Quadrants'),
  attributes: storage('item/gunkit', 'Quadrants', { shelf: true }).attributes,
  shape: { base: `${D}:item/gunkit` },
  creativeinventory: TAB,
  ...itemXf(2.6, 0.8),
});

// ---------------------------------------------------------------- bench
const rot = { north: 0, east: 270, south: 180, west: 90 };
w('blocktypes/gunsmithbench.json', {
  code: 'gunsmithbench',
  class: 'MABlockGunsmithBench',
  entityClass: 'MABEGunsmithBench',
  variantgroups: [{ code: 'side', states: ['north', 'east', 'south', 'west'] }],
  shapeByType: Object.fromEntries(Object.entries(rot).map(([s, r]) => [`*-${s}`, { base: `${D}:block/gunsmithbench`, rotateY: r }])),
  creativeinventory: { general: ['*-north'], modernarsenal: ['*-north'], construction: ['*-north'] },
  blockmaterial: 'Wood',
  resistance: 3.0,
  lightAbsorption: 0,
  sideopaque: { all: false },
  sidesolid: { all: false, down: true },
  replaceable: 100,
  drops: [{ type: 'block', code: `${D}:gunsmithbench-north`, quantity: { avg: 1 } }],
  collisionSelectionBox: { x1: 0, y1: 0, z1: 0, x2: 1, y2: 0.9375, z2: 1 },
  sounds: { place: 'game:block/planks', hit: 'game:block/planks', break: 'game:block/planks', walk: 'game:walk/wood' },
  attributes: { reinforcable: true },
  materialDensity: 700,
  heldTpIdleAnimation: 'holdunderarm',
  tpHandTransform: { translation: { x: -0.8, y: -0.68, z: -0.41 }, rotation: { x: 99, y: -10, z: -6 }, scale: 0.5 },
  combustibleProps: { burnTemperature: 600, burnDuration: 40 },
});

// ---------------------------------------------------------------- entities
const projSounds = {};
// v0.600 fix pass: the thrown grenades draw the item shape, whose elements stand 6 px above the shape origin (the hand pose wants that),
// so the entity hovered 0.375 block above its own position. VS draws an entity shape from its feet, rotated about half the hitbox
// height (EntityShapeRenderer), and moves the mesh by the composite shape's offsetX/Y/Z (blocks) first. The offsets below put the
// shape's vertical centre on that pivot (an even tumble in flight), and since MAEntityGrenade lays a grenade on its side when it is
// on the ground (roll +90 degrees: shape +X up, -X down), offsetX lowers it until its round body (the shape's lowest X) touches the ground.
function grenadeShape(shape, hb) {
  const b = bbox(shape), pivot = hb.y / 2;
  return { base: shape, offsetX: r3(0.5 - b.mn[0] / 16 - pivot), offsetY: r3(pivot - (b.mn[1] + b.mx[1]) / 32) };
}
function proj(code, cls, shape, hb, size, phys, despawn, extraAttrs = {}) {
  w(`entities/${code}.json`, {
    code, class: cls,
    tags: ['inanimate', 'projectile'],
    attributes: { isProjectile: true, ...extraAttrs },
    hitboxSize: hb,
    behaviorConfigs: { passivephysics: phys },
    client: {
      size, renderer: 'Shape', shape: cls === 'MAEntityGrenade' ? grenadeShape(shape, hb) : { base: shape },
      behaviors: [{ code: 'passivephysics' }, { code: 'interpolateposition' }],
    },
    server: {
      behaviors: [{ code: 'passivephysics' }, { code: 'despawn', minSeconds: despawn }, { code: 'entitystatetags' }],
    },
    sounds: projSounds,
  });
}
// the rocket numbers are data driven: MAEntityRocket reads these attributes (the config multipliers apply on top of them)
proj('rocket', 'MAEntityRocket', `${D}:entity/rocket`, { x: 0.2, y: 0.2 }, 1, { groundDragFactor: 1, airDragFactor: 0, gravityFactor: 0.1 }, 20,
  { directDamage: 40, blastDamage: 30, blastInjureRadius: 5, blastDestructionRadius: 3 });
proj('grenade-frag', 'MAEntityGrenade', `${D}:item/grenade/frag`, { x: 0.15, y: 0.15 }, 1, { groundDragFactor: 1, airDragFactor: 0.25, gravityFactor: 1 }, 30);
proj('grenade-flash', 'MAEntityGrenade', `${D}:item/grenade/flash`, { x: 0.15, y: 0.15 }, 1, { groundDragFactor: 1, airDragFactor: 0.25, gravityFactor: 1 }, 30);

// ---------------------------------------------------------------- creative tab config
// the creative tab is added by patches/creativetabs.json (a mod-domain config/creativetabs.json is ignored by VS)

// ---------------------------------------------------------------- recipes
// vanilla codes need an explicit game: domain (bare codes in recipes resolve to the mod's own domain)
const ing = (code, extra = {}, type = 'item') => ({ type, code: code.includes(':') ? code : `game:${code}`, ...extra });
const out = (code, quantity = 1, type = 'item') => ({ type, code: code.includes(':') ? code : `${D}:${code}`, quantity });
const part = (p, m) => ing(`${D}:gunpart-${p}${m ? '-' + m : ''}`);
const PL = ing('plank-*'), LEA = ing('leather-*');
// iron-tier recipes also take the steel version of a metal part (review2 P1): a steel-age player can still build the iron guns
const partAny = (p) => ing(`${D}:gunpart-${p}-*`, { allowedVariants: ['iron', 'steel'] });
const INGOT = (m) => ing(`ingot-${m}`);

function grid(file, pattern, ingredients, output, extra = {}) {
  const rows = pattern.split(',');
  const o = { ingredientPattern: pattern, ingredients, width: rows[0].length, height: rows.length, output, ...extra };
  w(`recipes/grid/${file}.json`, o);
  return o;
}
const ALL_GRID = [];
const G = (file, pattern, ingredients, output, extra) => { const o = grid(file, pattern, ingredients, output, extra); ALL_GRID.push({ file, pattern, ingredients, output }); return o; };

// parts
G('gunpart-stock', 'PP,_S', { P: PL, S: { type: 'item', tags: ['tool-saw'], isTool: true, toolDurabilityCost: 2 } }, out('gunpart-stock', 1));
G('gunpart-grip', 'PL,PT', { P: PL, L: LEA, T: ing('flaxtwine') }, out('gunpart-grip', 1)); // twine keeps the 2x2 shape unique among mods (review2 P6)
G('gunpart-lens', 'QGQ', { Q: ing('clearquartz'), G: ing('glass-plain', {}, 'block') }, out('gunpart-lens', 2));

// guns
const IRON = 'iron', STEEL = 'steel';
const ST = () => part('stock'), GR = () => part('grip'), LN = () => part('lens');
const GUNREC = {
  m1911:  ['Br,MG',        IRON,  { B: 'barrelshort', r: 'receiversmall', M: 'mechanism', G: null }],
  m9:     ['BrM,_G_',      STEEL,  { B: 'barrelshort', r: 'receiversmall', M: 'mechanism', G: null }],
  deagle: ['Hr,MG',        STEEL, { H: 'barrelheavy', r: 'receiversmall', M: 'mechanism', G: null }],
  mp5:    ['BrS,_MG',      STEEL,  { B: 'barrelshort', r: 'receiversmall', S: null, M: 'mechanism', G: null }],
  ump45:  ['BrS,GM_',      STEEL,  { B: 'barrelshort', r: 'receiversmall', S: null, M: 'mechanism', G: null }],
  m4a1:   ['LRS,_MG,T__',  STEEL, { L: 'barrellong', R: 'receiverlarge', S: null, M: 'mechanism', G: null, T: 'PLATE1' }],
  ak47:   ['LRS,GMP,T__',  STEEL,  { L: 'barrellong', R: 'receiverlarge', S: null, M: 'mechanism', G: null, P: 'PLANK', T: 'PLATE2' }],
  scarh:  ['HRS,_MG,T__',  STEEL, { H: 'barrelheavy', R: 'receiverlarge', S: null, M: 'mechanism', G: null, T: 'PLATE1' }],
  r870:   ['LLr,_MS',      IRON,  { L: 'barrellong', r: 'receiversmall', M: 'mechanism', S: null }],
  spas12: ['LrS,LMG',      STEEL, { L: 'barrellong', r: 'receiversmall', S: null, M: 'mechanism', G: null }],
  m40a3:  ['HRS,NGM',      STEEL, { H: 'barrelheavy', R: 'receiverlarge', S: null, N: 'LENS', G: null, M: 'mechanism' }],
  barrett:['HHS,NRG,RMT',  STEEL, { H: 'barrelheavy', S: null, N: 'LENS', R: 'receiverlarge', G: null, M: 'mechanism', T: 'PLATE2' }],
  m249:   ['LHS,RMG,_RT',  STEEL, { L: 'barrellong', H: 'barrelheavy', S: null, R: 'receiverlarge', M: 'mechanism', G: null, T: 'PLATE1' }],
  rpg7:   ['T_S,RMG',      STEEL, { T: 'launchtube', S: null, R: 'receiverlarge', M: 'mechanism', G: null }],
};
// v06g-gunpack: tier rule (iron = m1911, r870, win21, marlin39a, and from 0.600.0-pre.1 sw27; the rest steel, so m9, mp5, ump45 and ak47 moved to steel) and the 8 pack recipes
for (const [id, row] of Object.entries(V06G.GUNREC)) GUNREC[id] = row;
const gunCost = {};
for (const [id, [pat, metal, map]] of Object.entries(GUNREC)) {
  const ingredients = {};
  const cost = {};
  for (const [k, v] of Object.entries(map)) {
    if (v === null) {
      ingredients[k] = k === 'S' ? ST() : GR();
      cost[k === 'S' ? 'stock' : 'grip'] = pat.split('').filter((c) => c === k).length;
    } else if (v === 'PLANK') ingredients[k] = PL;
    else if (/^PLATE[0-9]$/.test(v)) { const n = +v.slice(5); ingredients[k] = { type: 'item', code: 'game:metalplate-steel', quantity: n }; cost.plate = n; }   // 0.600.0-pre.1: steel plates (2 steel ingots each) on the strongest guns
    else if (v === 'LENS') { ingredients[k] = LN(); cost.lens = 1; }
    else { ingredients[k] = (metal === IRON && v !== 'launchtube') ? partAny(v) : part(v, v === 'launchtube' ? STEEL : metal); cost[v] = (cost[v] || 0) + pat.split('').filter((c) => c === k).length; }
  }
  G(`gun-${id}`, pat, ingredients, out(`gun-${id}`, 1));
  gunCost[id] = { metal, cost, pattern: pat };
}

// v06g-gunpack: no two grid recipes may share a layout (identical layouts would shadow each other in VS)
{
  const key = (v) => (v ? JSON.stringify([v.type, v.code, v.allowedVariants || null]) : '_');
  const sig = (r) => JSON.stringify(r.pattern.split(',').map((row) => row.split('').map((c) => (c === '_' ? '_' : key(r.ingredients[c])))));
  const seen = new Map();
  for (const r of ALL_GRID) { const s = sig(r); if (seen.has(s)) throw new Error('duplicate grid recipe layout: ' + r.file + ' / ' + seen.get(s)); seen.set(s, r.file); }
}

// ammo (0.510): there are no grid recipes for finished cartridges any more. Every round is made in a press from a case, a primer, powder and a
// bullet (or, for the rimfire .22 LR and the steel-cased 7.62x39, in its die): tools/datagen/gen-handloading.js. Only the rocket keeps its recipe
// (the 40 mm rounds are made by gen-v06-launchers.js). Stale cartridge recipe files of 0.500 are removed so an old tree regenerates cleanly.
const PW = ing('blastingpowder'), TW = ing('flaxtwine');
{ const dir = path.join(ROOT, 'recipes', 'grid');
  const CART = new RegExp('^ammo-(' + Object.keys(CAL).filter((c) => c !== 'rocket').join('|') + ')(-[a-z0-9]+)*[.]json$');
  for (const f of fs.existsSync(dir) ? fs.readdirSync(dir) : []) if (CART.test(f)) fs.unlinkSync(path.join(dir, f)); }
const AMMO = { 'rocket': ['PIP,_S_,P_P', { P: PW, I: INGOT('iron'), S: INGOT('steel') }, 1] };
for (const [cal, [pat, ings, q]] of Object.entries(AMMO)) G(`ammo-${cal}`, pat, ings, out(`ammo-${cal}`, q));

// handloading (v0.4): spent cases, primers, press, mould and the reloading recipes (tools/datagen/gen-handloading.js)
{ const r = require('./gen-handloading.js').run({ w, D, TAB, storage, groundStorable, G, ing, out, ALL_GRID }); console.log('handloading:', r.items, 'items,', r.recipes, 'recipes'); }

// grenades (frag now costs 2 blasting powder per craft, review2 B8)
G('grenade-frag', '_C_,IPI,_I_', { C: TW, I: INGOT('iron'), P: { ...PW, quantity: 2 } }, out('grenade-frag', 2));
G('grenade-flash', '_C_,XPX,_Y_', { C: TW, X: ing('powder-sulfur'), P: PW, Y: INGOT('copper') }, out('grenade-flash', 2));

// attachments
G('attachment-reddot', '_N_,III', { N: LN(), I: INGOT('iron') }, out('attachment-reddot'));
G('attachment-acog', 'NIN,_I_', { N: LN(), I: INGOT('iron') }, out('attachment-acog'));
G('attachment-scope', 'NSN,SSS', { N: LN(), S: INGOT('steel') }, out('attachment-scope'));
G('attachment-suppressor', 'S,B,S', { S: INGOT('steel'), B: part('barrelshort', STEEL) }, out('attachment-suppressor'));
G('attachment-extmag', 'II,MI', { I: INGOT('iron'), M: partAny('mechanism') }, out('attachment-extmag'));
G('attachment-foregrip', 'P,L,P', { P: PL, L: LEA }, out('attachment-foregrip'));
BAYONET.recipes({ G, ing, INGOT, PL, part, out });   // v06-bayonet
HEAVY.recipes({ G, INGOT, part, out, STEEL });   // v052-heavy: the Thompson drum (steel tier)
G('attachment-laser', 'N,C,G', { N: LN(), C: INGOT('copper'), G: ing('glass-plain', {}, 'block') }, out('attachment-laser'));

// bench + kit
G('gunsmithbench', 'PPP,IHI,P_P', { P: PL, I: INGOT('iron'), H: { type: 'item', tags: ['tool-hammer'], isTool: true, toolDurabilityCost: 10 } }, out('gunsmithbench-north', 1, 'block'));
G('gunkit', 'FAF,_I_', { F: TW, A: ing('fat'), I: INGOT('iron') }, out('gunkit'));

{ const r = V06G.run(ROOT); console.log('v06g traders:', r.rows, 'rows'); }   // v06g-gunpack: rewrites patches/traders.json (base rows kept, pack rows appended)

// ---------------------------------------------------------------- smithing
function vox(layers) { return layers.flat().join('').split('').filter((c) => c === '#').length; }
function smith(part, metals, layers) {
  const widths = new Set(layers.flat().map((r) => r.length));
  if (widths.size !== 1) throw new Error('ragged ' + part);
  const v = vox(layers);
  if (v > 42) throw new Error(`${part} voxels ${v}`);
  SMITHVOX[part] = v;
  w(`recipes/smithing/gunpart-${part}.json`, {
    ingredient: { type: 'item', code: 'game:ingot-*', name: 'metal', allowedVariants: metals },
    pattern: layers,
    name: `gunpart-${part}`,
    code: `gunpart-${part}-{metal}`, // 1.22 warns without a unique code (required in 1.23)
    output: { type: 'item', code: `${D}:gunpart-${part}-{metal}` },
  });
  // v053-meteoric (research-balance P9): vanilla meteoric iron is metal tier 3 like iron, and the case dies and presses already take it.
  // An iron-tier part can be smithed from it too: the output is the IRON part (so it is iron tier in every recipe, restoration and era
  // rule, and no item, recipe or save changes) marked with ma:meteoric, which only names it and gives a gun built from such parts a
  // faint blue-grey on its metal (Shared/MeteoricRules.cs, CamoUtil). A separate recipe because a smithing recipe has one output code.
  if (metals.includes('iron')) w(`recipes/smithing/gunpart-${part}-meteoric.json`, {
    ingredient: { type: 'item', code: 'game:ingot-meteoriciron' },
    pattern: layers,
    name: `gunpart-${part}-meteoric`,
    code: `gunpart-${part}-meteoriciron`,
    output: { type: 'item', code: `${D}:gunpart-${part}-iron`, attributes: { 'ma:meteoric': true } },
  });
}
const SMITHVOX = {};
const BOTH = ['iron', 'steel'];
smith('barrelshort', BOTH, [["########", "########"], ["########", "########"]]);
smith('barrellong', BOTH, [["############", "###_________"], ["############", "____________"]]);
smith('barrelheavy', ['steel'], [["#########", "#########", "###______"], ["#########", "_________", "_________"]]);
smith('receiversmall', BOTH, [["######", "######", "######"], ["######", "#____#", "######"]]);
smith('receiverlarge', BOTH, [["########", "########", "########"], ["########", "#______#", "________"]]);
smith('mechanism', BOTH, [["##_##", "#####", "##_##", "#####"], ["_###_", "_###_", "_###_", "_###_"]]);
smith('launchtube', ['steel'], [["###########", "###########"], ["###########", "___________"]]);

// v06-launchers: M79, M203, 40 mm rounds, the grenade entity, recipes, handbook page 21 and docs/lang-keys-v06-launchers.json
{ const r = require('./gen-v06-launchers.js').run({ w, D, TAB, storage, mergeAttrs, G, ing, out }); console.log('launchers:', r.items, 'items,', r.recipes, 'recipes'); }

// ---------------------------------------------------------------- handbook guide pages, extraSections and the unified hotkey names: tools/datagen/gen-guide.js (called after en.json is written, below)

// ---------------------------------------------------------------- lang
const lang = {};
lang['game:tabname-modernarsenal'] = 'Modern Arsenal'; // Lang.Get("tabname-...") resolves in the game domain
const catName = { pistol: 'Pistol', smg: 'Submachine Gun', rifle: 'Assault Rifle', shotgun: 'Shotgun', sniper: 'Sniper Rifle', lmg: 'Light Machine Gun', launcher: 'Rocket Launcher' };
for (const [k, v] of Object.entries(catName)) lang[`gun-category-${k}`] = v;
lang['gun-category-battle'] = 'Battle Rifle';
for (const [k, v] of Object.entries(V06G.CAT_NAME)) lang[`gun-category-${k}`] = v;   // v06g-gunpack
const DESC = {
  m1911: 'Classic .45 ACP semi-automatic pistol (the M1911A1 of 1924). Heavy hitting, 7-round magazine. Iron tier.',   // v06g-gunpack: M1911A1
  m9: 'Reliable 9mm service pistol with a 15-round magazine. Steel tier.',   // v06g-gunpack: tier rule
  deagle: 'Massive .50 AE hand cannon. Brutal stopping power, heavy recoil and a loud report. Steel tier.',
  mp5: 'Compact 9mm submachine gun with selectable fire modes. Steel tier.',   // v06g-gunpack: tier rule
  ump45: 'Hard-hitting .45 ACP submachine gun with selectable fire modes. Steel tier.',   // v06g-gunpack: tier rule
  m4a1: 'Accurate 5.56mm carbine. Full-auto, burst or semi. Steel tier.',
  ak47: 'Rugged 7.62x39mm assault rifle built from steel parts. Hits hard but jams more often as it wears. Steel tier.',   // v06g-gunpack: tier rule
  scarh: 'Battle rifle chambered in 7.62x51mm NATO. Heavy recoil, long reach. Steel tier.',
  r870: 'Pump-action 12 gauge shotgun. Loads shell by shell. Iron tier.',
  spas12: 'Semi-automatic 12 gauge combat shotgun. Fast but less reliable than the pump. Steel tier.',
  m40a3: 'Bolt-action 7.62x51mm sniper rifle with an integral scope. It hits as hard as the .30-06 Model 70 (the same bullet energy), and the scope, the x2.5 headshot and the accuracy make it the sniper. Steel tier.',
  barrett: 'Anti-materiel .50 BMG sniper rifle with an integral scope. Slow, loud and powerful; penetrates targets. Steel tier.',
  m249: 'Belt-fed 5.56mm light machine gun with a 100-round box. Slows you down. Steel tier.',
  rpg7: 'Shoulder-fired rocket launcher. Direct hit plus a large blast. Steel tier.',
};
Object.assign(DESC, V06G.DESC);   // v06g-gunpack
for (const g of GUNS) { lang[`item-gun-${g[0]}`] = g[1]; lang[`itemdesc-gun-${g[0]}`] = DESC[g[0]]; }
for (const it of AMMO_ITEMS) {
  if (it.type === 'bp') continue;   // 0.510: the black powder rounds are named in docs/lang-keys-v051-ammo.json (gen-handloading.js)
  const [n] = CAL[it.cal];
  const t = AT.TYPES[it.type];
  const short = n.replace(/ (Rounds|Shells)$/, '');
  let name = n, desc;
  if (it.cal === 'rocket') desc = 'Ammunition for the RPG-7.';
  else if (it.type === 'fmj') {
    if (it.cal === '12ga') name = '12 Gauge Buckshot Shells';
    desc = it.cal === '12ga' ? 'Buckshot for 12 Gauge firearms: nine 00 pellets per shell. The standard shotgun round.' : it.cal === '762x39' ? 'Military steel-cased full metal jacket ammunition for 7.62x39mm firearms. Berdan-primed steel cases cannot be reloaded: new rounds are drawn and loaded in one go in the 7.62x39 case die from an iron or steel ingot.' : `Standard full metal jacket ammunition for ${short} firearms.`;
  } else if (it.type === 'slug') { name = '12 Gauge Slugs'; desc = 'A single heavy slug for 12 Gauge firearms: high damage, long range and a tight spread, but no spread of pellets.'; }
  else if (it.type === 'inc' && it.cal === '12ga') { name = "12 Gauge Dragon's Breath"; desc = "Incendiary shotgun shells: slightly more damage, and the burning pellets set the target on fire. Takes sulfur."; }
  else {
    name = `${n.replace(/ (Rounds|Shells)$/, '')} ${t.name === 'Incendiary' ? 'Incendiary' : t.name} Rounds`;
    desc = { ap: `Armor-piercing ${short} ammunition: a higher armor penetration tier, slightly less damage to flesh. Its steel core takes steel bits.`,
      hp: `Hollow point ${short} ammunition: more damage to unarmored targets, poor against armor, never passes through a second target.`,
      inc: `Incendiary ${short} ammunition: slightly more damage, sets the target on fire, and the rounds double as tracers. Takes sulfur.`,
      sub: `147 gr subsonic ${short}: below the speed of sound, nearly silent with a suppressor, shorter reach.`,
      m193: '55 gr M193 ball: faster and flatter than M855, but lighter.',
      match: 'High-BC match load: tighter spread at long range.',
      plusp: 'Overpressure .45 ACP load with more velocity.',
      brass: 'Commercial brass-cased 7.62x39. Unlike the military steel-cased round, its cases can be reloaded.',
      buck4: '27 smaller #4 pellets per shell, a pattern about 15% wider than 00.' }[it.type];
    if (it.type === 'ap' && it.cal === '762x39') desc = desc.replace('Its steel core takes steel bits.', 'Steel-cased like the military ball round: made in the 7.62x39 die from an iron or steel ingot, with steel bits for the core.');
  }
  if (V06G.AMMO_TEXT[it.code]) { name = V06G.AMMO_TEXT[it.code].name; desc = V06G.AMMO_TEXT[it.code].desc; }   // v06g-gunpack: the new calibers and loads
  lang[`item-${it.code}`] = name;
  lang[`itemdesc-${it.code}`] = desc;
}
lang['item-grenade-frag'] = 'M67 Fragmentation Grenade';
lang['itemdesc-grenade-frag'] = 'Hold right mouse to pull the pin, release to throw. 3.5 second fuse; it starts when you pull the pin.';
lang['item-grenade-flash'] = 'M84 Flashbang';
lang['itemdesc-grenade-flash'] = 'Blinds and stuns nearby targets. 1.8 second fuse; it starts when you pull the pin.';
const ATTN = { reddot: ['Red Dot Sight', 'Low-magnification optic with a clear aiming point: tighter aimed spread.'], acog: ['ACOG Sight', '4x optic. Slower to aim, much tighter spread.'], scope: ['Long-Range Scope', '8x scope with overlay. Assault, battle and hunting rifles only.'], suppressor: ['Suppressor', 'Greatly reduces noise and muzzle flash at some cost to damage and range.'], extmag: ['Extended Magazine', 'A longer magazine: more rounds, slower to reload. How many depends on the gun and follows the magazines really made for it.'], foregrip: ['Foregrip', 'Reduces recoil and hip-fire spread.'], laser: ['Laser Sight', 'Greatly tightens hip-fire spread.'] };
for (const [k, [n, d]] of Object.entries(ATTN)) { lang[`item-attachment-${k}`] = n; lang[`itemdesc-attachment-${k}`] = d + ' Install at a Gunsmith Bench.'; }
const PARTN = { barrelshort: 'Short Barrel', barrellong: 'Long Barrel', barrelheavy: 'Heavy Barrel', receiversmall: 'Small Receiver', receiverlarge: 'Large Receiver', mechanism: 'Firing Mechanism', launchtube: 'Launch Tube', stock: 'Gun Stock', grip: 'Gun Grip', lens: 'Optical Lens' };
for (const s of PARTS) {
  const m = s.match(/^(.*)-(iron|steel)$/);
  const base = m ? m[1] : s;
  lang[`item-gunpart-${s}`] = m ? `${m[2][0].toUpperCase() + m[2].slice(1)} ${PARTN[base]}` : PARTN[base];
}
const PARTD = {
  barrelshort: 'A short barrel for pistols and submachine guns.', barrellong: 'A long barrel for rifles and shotguns.',
  barrelheavy: 'A heavy barrel for battle rifles, the Desert Eagle and sniper rifles. Steel only.',
  receiversmall: 'A small receiver for pistols, submachine guns and shotguns.', receiverlarge: 'A large receiver for rifles, snipers and the machine gun.',
  mechanism: 'A firing mechanism. Every firearm needs one.', launchtube: 'The launch tube of a rocket launcher. Steel only.',
};
for (const sx of PARTS) {
  const m = sx.match(/^(.*)-(iron|steel)$/);
  if (m) lang[`itemdesc-gunpart-${sx}`] = PARTD[m[1]] + (m[2] === 'steel' && m[1] !== 'barrelheavy' && m[1] !== 'launchtube' ? ' Steel parts also work in iron-tier recipes.' : '');
}
lang['itemdesc-gunpart-stock'] = 'A wooden gun stock. Part of most long guns.';
lang['itemdesc-gunpart-grip'] = 'A wooden grip wrapped in leather. Part of every firearm.';
lang['itemdesc-gunpart-lens'] = 'A ground optical lens. Used for scopes, sights and lasers.';
lang['item-gunkit'] = 'Gun Repair Kit';
lang['itemdesc-gunkit'] = 'Used at a Gunsmith Bench to repair a firearm and clear jams (1 use each) or to restore a rusted gun (2 uses). 4 uses.';
lang['block-gunsmithbench-north'] = 'Gunsmith Bench';
for (const s of ['east', 'south', 'west']) lang[`block-gunsmithbench-${s}`] = 'Gunsmith Bench';
for (const sd of ['north', 'east', 'south', 'west']) lang[`blockdesc-gunsmithbench-${sd}`] = 'Install attachments on firearms and repair them with a Gun Repair Kit.';
lang['entity-rocket'] = 'Rocket';
lang['entity-grenade-frag'] = 'Fragmentation Grenade';
lang['entity-grenade-flash'] = 'Flashbang';
Object.assign(lang, {
  'attach-err-slot': 'This firearm has no slot for that attachment.',
  'attach-err-incompatible': 'That attachment is not compatible with this firearm.',
  'attach-err-occupied': 'That slot is already occupied.',
  'hud-jammed': 'JAMMED',
  'hud-broken': 'BROKEN',
  'firemode-auto': 'AUTO',
  'firemode-burst': 'BURST',
  'firemode-semi': 'SEMI',
  'bench-repair': 'Repair',
  'bench-title': 'Gunsmith Bench',
});
// text fixes for keys owned by the docs/lang-keys-*.json files (these win because they are set before the merge below)
Object.assign(lang, {
  'tooltip-spread': 'Spread: {0}° hip, {1}° aimed',
  'tooltip-recoil': 'Recoil: {0}°',
  'heldhelp-ads': 'Aim down sights (sneak: use blocks)',
  'bench-kit-slot': 'Gun Repair Kit',
  'bench-repair-hint': 'Place a firearm and a Gun Repair Kit, then press Repair.',
  'bench-err-no-kit': 'A Gun Repair Kit is required.',
  'bench-err-kit-only': 'Only Gun Repair Kits fit here.',
  'cmd-kit-desc': 'Gives you a test kit: every gun (loaded), 2 stacks of each ammo, every attachment, grenades, Gun Repair Kits, a Gunsmith Bench, and linen sacks in any empty bag slots. Optional part: guns, ammo, attachments or bags.',
  'tooltip-reliability-low': 'Prone to jamming',
  'tooltip-reliability-mid': 'Jams slightly more often than average',
  'tooltip-noise': 'Noise: {0} blocks',
  'tooltip-disabled': 'Disabled by the server',
  'testmenu-disabled': 'The test menu is disabled on this server (EnableTestMenu).',
  'gun-disabled': 'This firearm is disabled on this server.',
  'cmd-reloadconfig-desc': 'Reloads ModConfig/modernarsenal.json and sends it to every player. Needs the controlserver privilege.',
  'cmd-reloadconfig-ok': 'Modern Arsenal config reloaded and sent to {0} player(s).',
  'cmd-reloadconfig-fail': 'Could not read ModConfig/modernarsenal.json ({0}). The previous settings stay active.',
});
// code agents' UI keys live in docs/lang-keys-*.json; merge-lang.js applies them (additive files first, override files
// lang-keys-guide.json / lang-keys-polish.json last) so a regeneration gives the same result as the lang-only tool.
{ const r = require('./merge-lang.js').applyLangKeys(lang); if (r && r.conflicts && r.conflicts.length) throw new Error('lang-keys conflicts: ' + JSON.stringify(r.conflicts)); }
w('lang/en.json', lang);

// ---------------------------------------------------------------- handbook guide pages + extraSections (WS-A)
{ const r = require('./gen-guide.js').run(); console.log(`guide: ${r.pages} pages, ${r.keys} keys, ${r.patches} extraSections patches`);
  const L = JSON.parse(fs.readFileSync(path.join(__dirname, '..', '..', 'ModernArsenal', 'assets', 'modernarsenal', 'lang', 'en.json'), 'utf8'));
  require('./merge-lang.js').applyLangKeys(L); w('lang/en.json', L); }

// ---------------------------------------------------------------- summary for the report
fs.writeFileSync(path.join(__dirname, 'summary.json'), JSON.stringify({ gunCost, SMITHVOX, ammo: Object.fromEntries(Object.entries(AMMO).map(([k, v]) => [k, v[0]])) }, null, 1));   // 0.510: only the rocket has a grid recipe
console.log('done; grid recipes:', ALL_GRID.length);
// re-apply the derived render data (transforms, hold animation, ADS view model, texture blocks)
require('../merge/merge-transforms.js');
