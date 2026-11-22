// PG-7V / PG-7VM rocket profile shared by every shape that shows the round:
//   tools/modelgen/gen-b.js       RPG-7 launcher (the loaded round, element prefix "warhead", view-model part "warhead")
//   tools/modelgen-misc.js        item/ammo/rocket (full round) and entity/rocket (flight body)
// Distances in mm from the nose tip (0) to the tail (950); r = radius in mm. Real round (PG-7V): ~950 mm with the booster,
// 85 mm HEAT warhead (PG-7VM: 70 mm) with an ogive and a piezo nose fuse, a narrow sustainer motor with a nozzle ring behind the
// warhead, a paper-cased 40 mm booster charge (PG-7P) screwed on behind the motor around the tail tube, and 4 stabiliser fins at the
// tail (folded while loaded, open in flight). Loaded, the booster and the motor sit inside the 40 mm tube: only the warhead and the
// nozzle ring stick out of the muzzle.
'use strict';

const LENGTH = 950;          // mm, nose to tail with the booster
const MUZZLE_AT = 347;       // mm from the nose where the launcher's muzzle sits when loaded (warhead + a little nozzle ring outside)
const U_PER_MM = 0.032;      // 32 shape units per metre (item and gun shapes)

// role: warhead | motor | booster | stem | tail.  m: material key (gen-b short keys).  lr: launcher radius in u (0.25 grid; parts
// behind the muzzle must stay inside the tube's +-0.75 u, so they use 0.5).
const SEGMENTS = [
  { n: 'tip',       a: 0,   b: 20,  r: 7,    m: 'orange',  lr: 0.25, role: 'warhead' },   // piezo fuse nose cap
  { n: 'fuse',      a: 20,  b: 48,  r: 11,   m: 'steel',   lr: 0.25, role: 'warhead' },   // fuse head
  { n: 'cone',      a: 48,  b: 100, r: 16,   m: 'warhead', lr: 0.5,  role: 'warhead' },   // ogive, thin end
  { n: 'ogive2',    a: 100, b: 145, r: 25,   m: 'warhead', lr: 0.75, role: 'warhead' },
  { n: 'ogive1',    a: 145, b: 190, r: 34,   m: 'warhead', lr: 1.0,  role: 'warhead' },
  { n: 'body',      a: 190, b: 290, r: 42.5, m: 'warhead', lr: 1.25, role: 'warhead' },   // 85 mm HEAT body
  { n: 'base',      a: 290, b: 315, r: 33,   m: 'warhead', lr: 1.0,  role: 'warhead' },   // rear cone
  { n: 'base2',     a: 315, b: 332, r: 24,   m: 'warhead', lr: 0.75, role: 'warhead' },
  { n: 'nozzles',   a: 332, b: 362, r: 21,   m: 'black',   lr: 0.5,  role: 'motor' },     // sustainer nozzle ring (motor neck)
  { n: 'motor',     a: 362, b: 612, r: 19,   m: 'rpg',     lr: 0.5,  role: 'motor' },     // sustainer motor tube
  { n: 'booster',   a: 612, b: 872, r: 20,   m: 'card',    lr: 0.5,  role: 'booster' },   // PG-7P paper-cased booster charge
  { n: 'stem',      a: 612, b: 880, r: 9,    m: 'steel',   lr: 0.25, role: 'stem' },      // tail tube (inside the booster until it burns off)
  { n: 'finroot',   a: 872, b: 940, r: 10,   m: 'black',   lr: 0.5,  role: 'tail' },      // fin hinge block
  { n: 'tracer',    a: 940, b: 950, r: 8,    m: 'black',   lr: 0.25, role: 'tail' },      // tracer / tail cap
];
// Thin rings drawn over a segment (decals that stand proud by the z-fight resolver): name, a, b, r, material.
const BANDS = [
  { n: 'seam1',        a: 188, b: 194, r: 43.5, m: 'black', lr: 1.5, role: 'warhead' },
  { n: 'band',         a: 228, b: 238, r: 43.5, m: 'band',  lr: 1.5, role: 'warhead' },   // stencil band (the item shapes map /band/ to the yellow band)
  { n: 'seam2',        a: 286, b: 292, r: 43.5, m: 'black', lr: 1.5, role: 'warhead' },
  { n: 'booster_ring', a: 612, b: 624, r: 21,   m: 'black', lr: 0.5, role: 'booster' },   // threaded joint to the motor
  { n: 'booster_band', a: 700, b: 712, r: 20.6, m: 'band',  lr: 0.5, role: 'booster' },
];
// Fins: folded (loaded / item) lie flat along the tail inside the 40 mm envelope; deployed (flight) stand out radially.
const FINS_FOLDED = { a: 874, b: 938, r0: 9, r1: 19, t: 4 };
const FINS_OPEN = { a: 884, b: 946, r0: 9, r1: 56, t: 3 };

/** Segments + bands of one body: 'round' (full round with the booster: item, launcher) or 'flight' (no booster, open fins). */
function body(kind) {
  const keep = (s) => kind === 'flight' ? s.role !== 'booster' : s.role !== 'stem';
  return { segments: SEGMENTS.filter(keep), bands: BANDS.filter(keep), fins: kind === 'flight' ? FINS_OPEN : FINS_FOLDED };
}

module.exports = { LENGTH, MUZZLE_AT, U_PER_MM, SEGMENTS, BANDS, FINS_FOLDED, FINS_OPEN, body };
