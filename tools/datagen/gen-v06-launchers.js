// v06-launchers: the 40x46mm grenade launchers (M79 standalone, M203 under-barrel for the M4A1) and their ammunition.
// Called by tools/datagen/gen.js (run(ctx), before the lang merge, so docs/lang-keys-v06-launchers.json is current when en.json is built).
// Writes (never hand-edit these):
//   itemtypes/gun/m79.json                       the M79 (class MAItemFirearm; transforms come from config/mountpoints/m79.json via merge-transforms)
//   itemtypes/attachment/m203.json               the M203 (slot underbarrel, M4A1 only: attributes.attachment.compatibleGuns)
//   itemtypes/launcher/ammo-40mm.json            M406 HE (the caliber's standard round, type "fmj", tag HE)
//   itemtypes/launcher/ammo-40mm-buck4.json      M576 multiple projectile (type "buck4": 20 pellets, close to #4 buck by weight)
//   entities/grenade40.json                      the flying 40 mm round (MAEntityGrenade40: own flight model, arming distance)
//   recipes/grid/{gun-m79,attachment-m203,ammo-40mm,ammo-40mm-buck4}.json
//   config/ballistics/loads-40mm.json            the M576 pellet load, merged into the load table at start (Launchers/LaunchersModule.cs)
//   config/handbook/21-modernarsenal-launchers.json + docs/lang-keys-v06-launchers.json
// Real-world numbers and their sources: docs/reports/v06-launchers.md (summary in the comments below).
'use strict';
const fs = require('fs'), path = require('path');
const ROOT = path.resolve(__dirname, '..', '..');
const MOD = path.join(ROOT, 'ModernArsenal', 'assets', 'modernarsenal');
const D = 'modernarsenal';

// ---------------------------------------------------------------- real data (sources: docs/reports/v06-launchers.md)
// M79: 2.7 kg empty, 731 mm, 356 mm (14 in) barrel, 76 m/s, max range 400 m, effective 350 m, leaf sight 75-375 m in 25 m steps (Wikipedia "M79 grenade launcher").
// M203: 1.36 kg empty / 1.6 kg loaded, 305 mm (12 in) barrel, 76 m/s, max 400 m, point target 150 m / area 350 m (Wikipedia "M203 grenade launcher").
// M406 HE: 0.23 kg, 76 m/s, 32 g Composition B, M551 point-detonating fuze arming at 14-27 m, kill radius 5 m (inetres.com 40mm ammo table; fas.org m406).
// M576: 20 metal pellets of 24 g in all (1.2 g = 18.5 gr each), 269 m/s, maximum effective range about 30 m, 13 of 20 pellets in a 1.5 m circle at 40 m
//       (Wikipedia "M576 40 mm grenade"; inetres.com).
// Flight: no drag data is public (firing tables are restricted), so the drag is FITTED: k = 0.5 * rho * Cd * A / m with Cd 0.32 gives the published 400 m
//       maximum range at 76 m/s (about 42 degrees, 9.5 s). Same constants in src/Launchers/Grenade40Flight.cs (unit tested).
const M406 = { massKg: 0.23, v0: 76, fillerG: 32, armMin: 14, armMax: 27, cd: 0.32, diaM: 0.040 };
const M576 = { pellets: 20, pelletGr: 18.5, pelletMm: 5.9, v0: 269 };
const LEAF = { min: 50, max: 350, step: 25, def: 100 };   // the user's 50-350 m (real M79 leaf: 75-375 m); PageUp / PageDown pick the range

// blast "in line with the frag grenade" (M67: injure 5, 30 at the centre, destruction 2). M406 carries 32 g of Comp B against the M67's 180 g, but both
// list a 5 m kill radius (fragments do the work), so the injure radius stays 5 and the centre damage and the crater are smaller.
const BLAST = { blastDamage: 26, blastInjureRadius: 5, blastDestructionRadius: 1.5, directDamage: 6, dudDamage: 9 };

// ---------------------------------------------------------------- shapes (written by the model generator, tools/modelgen/gen-v06-launchers.js)
const shapeFile = (rel) => path.join(MOD, 'shapes', rel + '.json');
const hasShape = (rel) => fs.existsSync(shapeFile(rel));
function shapeBounds(rel, prefix) {
  const mn = [1e9, 1e9, 1e9], mx = [-1e9, -1e9, -1e9];
  const walk = (els) => { for (const e of els || []) { if (!prefix || e.name.startsWith(prefix)) for (let i = 0; i < 3; i++) { mn[i] = Math.min(mn[i], e.from[i]); mx[i] = Math.max(mx[i], e.to[i]); } walk(e.children); } };
  walk(JSON.parse(fs.readFileSync(shapeFile(rel), 'utf8')).elements);
  return { mn, mx };
}
const r3 = (v) => Math.round(v * 1000) / 1000;

function run(ctx) {
  const { w, TAB, storage, mergeAttrs, G, ing, out } = ctx;
  const L = {};
  // misc item transforms (attachment, rounds) from the VS render math, like derive-transforms.js does for the mod's other small items
  let deriveMisc = null;
  try { deriveMisc = require('../shapepreview/derive-transforms.js').deriveMisc; } catch (e) { console.log('gen-v06-launchers: derive-transforms unavailable (' + e.message + ')'); }
  const xf = (shapeRel, cfg) => {
    if (!deriveMisc || !hasShape(shapeRel)) return {};
    const m = deriveMisc(shapeRel, cfg);
    return { guiTransform: m.guiTransform, tpHandTransform: m.tpHandTransform, groundTransform: m.groundTransform };
  };
  // v060-fix-items: the first-person hold goes into attributes.maFpHand (src/Shared/FpHeldItems.cs)
  const fpHold = (item, shapeRel, cfg) => { if (!deriveMisc || !hasShape(shapeRel)) return; const m = deriveMisc(shapeRel, cfg); if (m.fpHandTransform) item.attributes.maFpHand = { '*': m.fpHandTransform }; };
  const st = (shapeRel, layout, opts) => (hasShape(shapeRel) ? storage(shapeRel, layout, opts) : { behaviors: [], attributes: {} });

  // ---------------------------------------------------------------- M79
  const m79 = {
    code: 'gun-m79',
    class: 'MAItemFirearm',
    tags: ['weapon', 'weapon-ranged'],
    maxstacksize: 1,
    durability: 700,
    shape: { base: `${D}:item/gun/m79` },
    creativeinventory: TAB,
    attributes: {
      firearm: {
        category: 'launcher', caliber: '40mm',
        // damage = ONE M576 pellet at the muzzle (realistic ballistics scale it by energy); 20 pellets ~ 22 for a full pattern (R870 00 buck: 28)
        damage: 1.1, pellets: M576.pellets, headshotMult: 1.3, penetration: 0,
        rpm: 60, fireModes: ['semi'], burstCount: 1, action: 'semi', cycleTime: 0,
        // break open, pluck the case, insert a round, close: about 3 s (aimed rate 5-7 rounds a minute)
        magSize: 1, reloadTime: 3.0, reloadType: 'mag',
        hipSpread: 2.5, adsSpread: 0.6, moveSpreadMult: 1.8,
        recoilPitch: 5.5, recoilYaw: 1.2,
        falloffStart: 15, range: 40, minDamageMult: 0.2,
        adsZoom: 1.2, adsTime: 0.3, adsMoveSpeedMult: 0.65, heldMoveSpeedMult: 0.95,
        integralScope: false, scopeOverlay: false,
        // the "thoomp" is quiet next to a rifle (low pressure); the explosion makes its own noise
        noiseRadius: 36, soundRange: 80, reliability: 1.0, barrelMm: 356, patternInPerYd: 1.6,   // v051-loud: soundRange 64 -> 80 (pistols 64, rifles 128)
        attachmentSlots: [],
        projectile: null,
        sounds: {
          fire: `${D}:sounds/weapon/m79-fire`,
          fireSuppressed: null,
          reload: `${D}:sounds/weapon/reload-m79`,
          cycle: null,
          dry: `${D}:sounds/weapon/dryfire`,
          firemode: `${D}:sounds/weapon/firemode`,
          jam: `${D}:sounds/weapon/jam`,
          unjam: `${D}:sounds/weapon/unjam`,
        },
      },
      launcher: { leaf: LEAF },
    },
  };
  mergeAttrs(m79, st('item/gun/m79', 'SingleCenter', { lying: true, rack: true, ctrl: true, lean: true, gun: true }));
  w('itemtypes/gun/m79.json', m79);

  // ---------------------------------------------------------------- M203
  // muzzle of the launcher barrel relative to its mount origin (shape units, the element "m203_muzzle"), read by FirearmClient.Launchers (flash point)
  let m203Muzzle = [12, -1.4, 0];
  if (hasShape('item/attachment/m203')) {
    try { const b = shapeBounds('item/attachment/m203', 'm203_muzzle'); if (b.mx[0] > -1e8) m203Muzzle = [r3(b.mx[0]), r3((b.mn[1] + b.mx[1]) / 2), r3((b.mn[2] + b.mx[2]) / 2)]; } catch (e) { /* default */ }
  }
  // v0.600 fix2: the folding leaf sight (m203_leaf*) clamps on the rifle's top rail, not on the launcher: the loose item leaves it out
  // (shape "ignoreElements"; ViewModelMeshes / AttachmentRenderer draw the whole shape when the M203 is on a gun), and the item
  // transforms and shelf size are fitted to the launcher alone
  const m203Mounted = [];
  if (hasShape('item/attachment/m203')) { const walk = (els) => { for (const e of els || []) { if (e.name.startsWith('m203_leaf')) m203Mounted.push(e.name); walk(e.children); } }; walk(JSON.parse(fs.readFileSync(shapeFile('item/attachment/m203'), 'utf8')).elements); }
  const m203 = {
    code: 'attachment-m203', class: 'MAItemAttachment', maxstacksize: 1,
    shape: { base: `${D}:item/attachment/m203`, ...(m203Mounted.length ? { ignoreElements: m203Mounted } : {}) },
    creativeinventory: TAB,
    attributes: {
      attachment: {
        slot: 'underbarrel', compatible: ['rifle'], compatibleGuns: ['m4a1'],   // v06-integration: one gun-restriction attribute (shared with the bayonets)
        scopeOverlay: false,
        // +1.36 kg under the handguard (Wikipedia): slower to aim, harder to hold steady, the heavier rifle kicks a little less
        hipSpreadMult: 1.0, adsSpreadMult: 1.1, recoilMult: 0.9, magMult: 1.0, noiseMult: 1.0, damageMult: 1.0, rangeMult: 1.0, adsTimeMult: 1.3,
        suppressed: false, laser: false,
        grenadeLauncher: true, swayMult: 1.35, reloadTime: 2.6, muzzle: m203Muzzle,
      },
      launcher: { leaf: LEAF },
    },
    ...xf('item/attachment/m203', { gui: 'side', size: 0.38, ground: 2.6, guiTiltY: 30, guiTiltX: -20, ignore: m203Mounted }),   // v0.600: turned to show the muzzle and bore (was side-on, a dark box)
  };
  { const s = st('item/attachment/m203', 'Quadrants', { shelf: true, ignore: m203Mounted }); m203.behaviors = s.behaviors; Object.assign(m203.attributes, s.attributes); }
  fpHold(m203, 'item/attachment/m203', { gui: 'side', size: 0.38, ground: 2.6, ignore: m203Mounted });
  w('itemtypes/attachment/m203.json', m203);

  // ---------------------------------------------------------------- 40 mm rounds
  const kg = (gr) => gr * 0.00006479891;
  const ROUNDS = [
    { code: 'ammo-40mm', type: 'fmj', tag: 'HE', name: '40mm M406 HE Grenade', shape: 'item/ammo/40mm',
      desc: 'High-explosive 40x46mm grenade for the M79 and the M203. A slow round (76 m/s) that flies in a high arc: set the leaf sight with the zero keys. The fuze arms only after 14 to 27 meters; closer than that it hits like a thrown stone and breaks. Aluminum high-low pressure case: it cannot be reloaded.',
      ammo: { tier: 3, pellets: 1, projectile: `${D}:grenade40`, load: 'M406 HE, 32 g Comp B', v0: M406.v0, energyJ: Math.round(0.5 * M406.massKg * M406.v0 * M406.v0) } },
    { code: 'ammo-40mm-buck4', type: 'buck4', tag: 'BUCK', name: '40mm M576 Buckshot', shape: 'item/ammo/40mm-buck',
      desc: 'Multiple-projectile 40x46mm round: 20 small pellets at 269 m/s for close range (up to about 30 meters). Fires like a short shotgun from the M79 or the M203. Cannot be reloaded.',
      ammo: { tier: 1, pellets: M576.pellets, patternMult: 1, penetrates: true, load: 'M576, 20 x 1.2 g pellets', v0: M576.v0, energyJ: Math.round(0.5 * kg(M576.pelletGr * M576.pellets) * M576.v0 * M576.v0) } },
  ];
  for (const r of ROUNDS) {
    const o = {
      code: r.code, class: 'MAItemAmmo', maxstacksize: 8,
      shape: { base: `${D}:${r.shape}` },
      creativeinventory: TAB,
      attributes: {
        // no "casing": 40 mm cases are not handloadable (the server recovers nothing); "noReload" is shown in the tooltip
        ammo: Object.assign({ caliber: '40mm', type: r.type, tag: r.tag, noReload: true }, r.ammo),
        handbook: { groupBy: ['ammo-40mm*'], extraSections: [{ title: `${D}:handbook-extra-firedby-title`, text: `${D}:handbook-extra-firedby-40mm` }] },
      },
      ...xf(r.shape, { gui: 'iso', size: 0.13, ground: 5 }),
    };
    const s = st(r.shape, 'Messy12', { shelf: true });
    o.behaviors = s.behaviors; Object.assign(o.attributes, s.attributes);
    fpHold(o, r.shape, { gui: 'iso', size: 0.13, ground: 5 });
    w(`itemtypes/launcher/${r.code}.json`, o);
    L[`item-${r.code}`] = r.name;
    L[`itemdesc-${r.code}`] = r.desc;
  }

  // ---------------------------------------------------------------- the flying round
  w('entities/grenade40.json', {
    code: 'grenade40', class: 'MAEntityGrenade40',
    tags: ['inanimate', 'projectile'],
    attributes: Object.assign({ isProjectile: true, speed: M406.v0, dragK: r3(0.5 * 1.225 * M406.cd * Math.PI * (M406.diaM / 2) ** 2 / M406.massKg * 1e5) / 1e5, armMin: M406.armMin, armMax: M406.armMax }, BLAST),
    hitboxSize: { x: 0.1, y: 0.1 },
    client: {
      size: 1, renderer: 'Shape', shape: { base: `${D}:entity/grenade40` },
      behaviors: [{ code: 'interpolateposition' }],
      textures: {},
    },
    server: { behaviors: [{ code: 'despawn', minSeconds: 30 }, { code: 'entitystatetags' }] },
    sounds: {},
  });
  if (hasShape('entity/grenade40')) {
    const p = path.join(MOD, 'entities', 'grenade40.json'), o = JSON.parse(fs.readFileSync(p, 'utf8'));
    const s = JSON.parse(fs.readFileSync(shapeFile('entity/grenade40'), 'utf8'));
    o.client.textures = Object.fromEntries(Object.entries(s.textures || {}).map(([k, v]) => [k, { base: v }]));
    fs.writeFileSync(p, JSON.stringify(o, null, '\t') + '\n');
  }
  L['entity-grenade40'] = '40mm Grenade';

  // ---------------------------------------------------------------- the M576 pellet load (merged into the ballistics table at start)
  {
    const sd = (M576.pelletGr / 7000) / Math.pow(M576.pelletMm / 25.4, 2);
    const pelletBc = r3(sd / 1.85);   // the mod's sphere form factor (ballistics-data.js PELLET_FORM)
    const load = {
      caliber: '40mm', name: '20 x 1.2 g pellets (M576)', bulletGr: M576.pelletGr * M576.pellets, diameterMm: 40, bc: pelletBc, dragModel: 'G1',
      refVelocity: M576.v0, refBarrelMm: 356, velPerMm: 0, construction: 'buck', penetration: 0.5,
      pellets: M576.pellets, pelletGr: M576.pelletGr, pelletDiameterMm: M576.pelletMm, pelletBc, pelletDragModel: 'G1', tracer: false, tracerColor: '', powderGr: 0,
      source: 'M576 40x46mm multiple projectile: 20 metal pellets, 24 g in all, 269 m/s (Wikipedia "M576 40 mm grenade"; inetres.com 40mm ammunition table). Pellet diameter estimated for a 1.2 g lead-alloy sphere; BC derived from sphere drag (form factor 1.85). The high-low pressure system makes the velocity nearly independent of the barrel (velPerMm 0). [verified online / est. pellet size]',
    };
    w('config/ballistics/loads-40mm.json', { _note: 'Generated by tools/datagen/gen-v06-launchers.js. Extra loads merged into config/ballistics/loads.json at start (Launchers/LaunchersModule.cs). No caliber entry: the HE round is not a ballistic load.', loads: { 'ammo-40mm-buck4': load } });
  }

  // ---------------------------------------------------------------- recipes (steel tier, costly)
  const PART = (p, m) => ing(`${D}:gunpart-${p}${m ? '-' + m : ''}`);
  const PL = ing('plank-*');
  // M79: launch tube (the 40 mm barrel), small receiver (the break-open breech), mechanism, stock and a plank forend
  G('gun-m79', 'TrS,_MP', { T: PART('launchtube', 'steel'), r: PART('receiversmall', 'steel'), S: PART('stock'), M: PART('mechanism', 'steel'), P: PL }, out('gun-m79', 1));
  // M203: launch tube, mechanism and a steel ingot (the receiver that clamps under the handguard)
  G('attachment-m203', 'T,M,I', { T: PART('launchtube', 'steel'), M: PART('mechanism', 'steel'), I: ing('ingot-steel') }, out('attachment-m203', 1));
  // rounds: brass case (the real one is aluminum, which Vintage Story does not have), blasting powder, iron (HE body) or lead (pellets). Small batches.
  G('ammo-40mm', 'PIP,_B_', { P: ing('blastingpowder'), I: ing('ingot-iron'), B: ing('ingot-brass') }, out('ammo-40mm', 2));
  G('ammo-40mm-buck4', 'PLP,_B_', { P: ing('blastingpowder'), L: ing('ingot-lead'), B: ing('ingot-brass') }, out('ammo-40mm-buck4', 3));

  // ---------------------------------------------------------------- lang
  const item = (code, text) => `<a href="handbook://item-${D}:${code}">${text}</a>`;
  const block = (code, text) => `<a href="handbook://block-${D}:${code}">${text}</a>`;
  const page = (code, text) => `<a href="handbook://${code}">${text}</a>`;
  const hk = (code) => `<hk>${code}</hk>`;
  const BR = '<br>', P = (...s) => s.join('') + BR + BR, H = (t) => `<strong>${t}</strong><br>`;
  Object.assign(L, {
    'item-gun-m79': 'M79 Grenade Launcher',
    'itemdesc-gun-m79': 'Break-action 40mm grenade launcher with a folding leaf sight. Fires high-explosive grenades in a high arc, or buckshot at close range. Steel tier.',
    'item-attachment-m203': 'M203 Grenade Launcher',
    'itemdesc-attachment-m203': 'Under-barrel 40mm grenade launcher for the M4A1. Takes the underbarrel slot (no foregrip or laser with it); adds weight: slower to aim and less steady. With it fitted, the fire mode key also selects GL. Install at a Gunsmith Bench.',
    'caliber-40mm': '40x46mm grenade',
    'gun-category-launcher-gl': 'Grenade Launcher',
    'firemode-gl': 'GL',
    'hud-gl': 'GL',
    'hud-leaf': 'Leaf {0} m',
    'tooltip-gl-fitted': 'M203: {0}',
    'tooltip-gl-empty': 'empty',
    'tooltip-gl-loaded': 'loaded ({0})',
    'tooltip-40mm-he': 'Lobbed grenade: blast {0} at the center, {1} m radius; arms after {2}-{3} m',
    'tooltip-40mm-noreload': '40mm cases cannot be reloaded',
    'tooltip-leaf': 'Leaf sight: {0} m (zero keys: {1}-{2} m)',
    'gl-err-noammo': 'No 40mm grenades.',
    'gl-disabled': 'Grenade launchers are disabled on this server.',
    'handbook-extra-firedby-40mm': `${item('gun-m79', 'M79 Grenade Launcher')} and the ${item('attachment-m203', 'M203')} on an ${item('gun-m4a1', 'M4A1')}.`,
  });
  L['handbook-launchers-title'] = 'Modern Arsenal 21: Grenade launchers';
  L['handbook-launchers-text'] =
    H('Two launchers, one round') +
    P('The ', item('gun-m79', 'M79'), ' is a break-action launcher of its own; the ', item('attachment-m203', 'M203'), ' clips under the handguard of an ', item('gun-m4a1', 'M4A1'), ' at the ', block('gunsmithbench-north', 'Gunsmith Bench'), ' (underbarrel slot, so no foregrip or laser with it). Both fire the same 40x46mm rounds: ', item('ammo-40mm', 'M406 HE'), ' and ', item('ammo-40mm-buck4', 'M576 buckshot'), '. Press ', hk('modernarsenal-ammotype'), ' to choose which one you load next.') +
    H('Lobbing') +
    P('A 40mm grenade leaves the barrel at only 76 m/s, so it flies in a high arc and takes seconds to arrive. Set the leaf sight to the range of the target with ', hk('modernarsenal-zeroup'), ' and ', hk('modernarsenal-zerodown'), ' (50 to 350 m in 25 m steps; the HUD shows it while you aim). The crosshair then marks where the grenade comes down at that range on level ground. The greatest range is about 400 m.') +
    H('Arming distance') +
    P('The fuze arms only after the grenade has flown 14 to 27 m. Closer than that it does not explode: it hits like a heavy stone and breaks. This is real, and it is also what keeps you from blowing yourself up. Inside that range, use buckshot.') +
    H('The M203 on the M4A1') +
    P('With the M203 fitted, ', hk('modernarsenal-firemode'), ' cycles semi, burst, auto and <strong>GL</strong>. In GL mode ', hk('modernarsenal-reload'), ' loads one round into the launcher, the trigger fires it and the ammo counter shows the launcher. The rifle keeps its own magazine: switch back and it is as you left it, and the launcher keeps its round too. The launcher adds about 1.4 kg: aiming is slower and less steady.') +
    H('Blast and buckshot') +
    P('An M406 carries 32 g of explosive. It hurts like a frag grenade within about 5 m (less at the center) and breaks soft blocks, but never stone, ore, claimed land or containers (the server setting ExplosionBlockDamage). M576 buckshot throws 20 small pellets at 269 m/s: a short-range shotgun, good to about 30 m. The leaf sight is set for the lobbed HE round only: buckshot ignores it and is always aimed for 25 m, like shotgun irons.') +
    H('Crafting') +
    P('The ', item('gun-m79', 'M79'), ' takes a steel launch tube, a steel small receiver, a steel firing mechanism, a stock and a plank. The ', item('attachment-m203', 'M203'), ' takes a launch tube, a mechanism and a steel ingot. Rounds come in small batches: brass, blasting powder and iron (2 HE) or lead (3 buckshot). The real cases are aluminum and fired once: 40mm cases cannot be handloaded.') +
    P('Server: GrenadeLaunchers (the Launchers block of the config) switches both launchers off; DisabledGuns accepts m79 and m203.');
  w('config/handbook/21-modernarsenal-launchers.json', { pageCode: 'modernarsenal-launchers', title: `${D}:handbook-launchers-title`, text: `${D}:handbook-launchers-text` });

  // code-side strings (hand-maintained here so they travel with the feature)
  fs.writeFileSync(path.join(ROOT, 'docs', 'lang-keys-v06-launchers.json'), JSON.stringify(L, null, '\t') + '\n');
  return { items: 4, recipes: 4, keys: Object.keys(L).length };
}

module.exports = { run, M406, M576, LEAF, BLAST };
