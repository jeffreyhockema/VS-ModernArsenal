// v06g-gunpack: seeds config/viewmodel.json guns.<id> for the 8 gun-pack guns (parts, parents, pivots, sight, a few clip/sound reuses).
// The numbers come from tools/modelgen/v06g-parts.json (the shape generator's real pivots) and docs/reports/v06g-models.md.
// Only NEW guns.<id> entries are touched; keys that already exist are left alone, so hand tuning (phase 2b) survives a re-run.
// Usage: node tools/shapepreview/v06g-viewmodel-seed.js [--write]   (then derive-anchors.js --write adds the hand anchors)
'use strict';
const VM = require('./autoshot/vmjson.js');
const SEED = {
  marlin39a: { parts: { lever: ['lever*'], action: ['bolt'], round: ['round_load*'] }, pivots: { lever: [14.05, 4.0, 8] }, sight: [21.5, 5.68, 8] },
  marlin336: { parts: { lever: ['lever*'], action: ['bolt', 'bolt_b'], round: ['round_load*'] }, pivots: { lever: [14.4, 3.75, 8] }, sight: [20.0, 5.68, 8] },
  win21: { parts: { barrels: ['barrel*', 'forend*'], topLever: ['top_lever*'], shell: ['shell_load', 'shell_load_head'], shell2: ['shell_load2', 'shell_load2_head'] },
    parents: { shell: 'barrels', shell2: 'barrels' }, pivots: { barrels: [15.35, 5.15, 8], topLever: [12.9, 6.6, 8] }, sight: [13.0, 6.75, 8] },
  sw27: { parts: { crane: ['crane*'], cylinder: ['cylinder*'], ejector: ['ejector_rod'], hammer: ['hammer*'], round: ['round_load*'] },
    parents: { cylinder: 'crane', ejector: 'cylinder' }, pivots: { crane: [4.45, 3.4, 7.6], cylinder: [3.6, 4.0, 8], hammer: [2.2, 3.95, 8] }, sight: [2.84, 5.3, 8] },
  // the Model 70 reuses the m40a3 bolt clips and sounds (part keys action / boltHandle); the handle droop sign is unchecked (2b)
  model70: { parts: { action: ['bolt_body*', 'bolt_shroud', 'bolt_safety'], boltHandle: ['bolt_stem', 'bolt_knob'], round: ['round_load*'] },
    parents: { boltHandle: 'action' }, pivots: { boltHandle: [11.0, 4.75, 8] }, sight: [22.0, 5.53, 8],
    clips: { reloadEmpty: 'bolt-reload', reloadTactical: 'bolt-reload', cycle: 'bolt-cycle', unjam: 'bolt-unjam' },
    sounds: { magout: 'magout-sniper', magin: 'round-insert', charge: 'charge-rifle', open: 'bolt-open', close: 'bolt-close' } },
  thompson: { parts: { mag: ['mag', 'mag_base'], action: ['charging_handle*'] }, sight: [9.85, 7.45, 8], sounds: { magout: 'thompson-magout', magin: 'thompson-magin' } },
  garand: { parts: { action: ['bolt', 'bolt_roller', 'op_rod*'], clip: ['clip_l', 'clip_r', 'clip_base'], clipRounds: ['clip_round*'] }, parents: { clipRounds: 'clip' }, sight: [10.52, 6.57, 8],
    sounds: { magin: 'enbloc-insert', magout: 'enbloc-ping' } },
  bar: { parts: { mag: ['mag', 'mag_base'], action: ['charging_handle*'] }, sight: [10.95, 7.2, 8], clips: { reloadEmpty: 'mag-empty-ar' } },
};
const vm = VM.load();
for (const [id, seed] of Object.entries(SEED)) {
  const g = (vm.guns[id] = vm.guns[id] || {});
  for (const [k, v] of Object.entries(seed)) if (g[k] === undefined) g[k] = v;
}
if (process.argv.includes('--write')) { VM.save(vm); console.log('seeded guns.<id> for', Object.keys(SEED).join(' ')); }
else console.log('dry run; use --write');
