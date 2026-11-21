// Part map families for tools/gore/gen-partmaps.js (W3). A creature shape is claimed by the FIRST family below whose
// "shapes" wildcard matches it and whose every part root / torso element exists in it (case-insensitive).
// Q(head, frontLeft, frontRight, hindLeft, hindRight, tail, shares) builds the usual quadruped part list.
// Roots are the joint BELOW the shoulder / haunch so a stump stays on the body.
'use strict';
module.exports = (Q) => {
  const animal = 'game:entity/animal/';
  return [
    // ---------------------------------------------------------------- lore
    { family: 'drifter-doubleheaded', shapes: ['game:entity/lore/drifter/double-headed'],
      parts: [
        { code: 'head', root: 'Neck 1', kind: 'head', harvestShare: 0.05 },
        { code: 'head2', root: 'Neck 2', kind: 'head', harvestShare: 0.05 },
        { code: 'head3', root: 'Extra neck', kind: 'head', harvestShare: 0.04 },
        { code: 'armL', root: 'L upper arm', kind: 'limb', harvestShare: 0.07 },
        { code: 'armR', root: 'R upper arm', kind: 'limb', harvestShare: 0.07 },
        { code: 'legL', root: 'L thigh', kind: 'limb', harvestShare: 0.08 },
        { code: 'legR', root: 'R thigh', kind: 'limb', harvestShare: 0.08 },
      ], torso: ['Body', 'Abdomen'], gibChunks: 4 },
    { family: 'drifter', shapes: ['game:entity/lore/drifter/*'],
      parts: [
        { code: 'head', root: 'Neck', kind: 'head', harvestShare: 0.1 },
        { code: 'armL', root: 'L upper arm', kind: 'limb', harvestShare: 0.07 },
        { code: 'armR', root: 'R upper arm', kind: 'limb', harvestShare: 0.07 },
        { code: 'legL', root: 'L thigh', kind: 'limb', harvestShare: 0.08 },
        { code: 'legR', root: 'R thigh', kind: 'limb', harvestShare: 0.08 },
      ], torso: ['Body', 'Abdomen'], gibChunks: 4 },
    { family: 'bowtorn-tainted', shapes: ['game:entity/lore/bowtorn/tainted'],
      comment: 'The tainted bowtorn left leg shares element names (chunk1..3) with its pelvis, so only the head and the right leg come off.',
      parts: [
        { code: 'head', root: 'Neck1', kind: 'head', harvestShare: 0.1 },
        { code: 'legR', root: 'R Thigh', kind: 'limb', harvestShare: 0.08 },
      ], torso: ['Pelvis', 'Midsection', 'Chest'], gibChunks: 4 },
    { family: 'bowtorn', shapes: ['game:entity/lore/bowtorn/*'],
      parts: [
        { code: 'head', root: 'Neck1', kind: 'head', harvestShare: 0.1 },
        { code: 'legL', root: 'L Thigh', kind: 'limb', harvestShare: 0.08 },
        { code: 'legR', root: 'R Thigh', kind: 'limb', harvestShare: 0.08 },
      ], torso: ['Pelvis', 'Midsection', 'Chest'], gibChunks: 4 },
    { family: 'shiver-deepsplit', shapes: ['game:entity/lore/shiver/deepsplit'],
      parts: [
        { code: 'headL', root: 'L ThickNeck', kind: 'head', harvestShare: 0.05 },
        { code: 'headR', root: 'R ThickNeck', kind: 'head', harvestShare: 0.05 },
        { code: 'legL', root: 'L Thigh', kind: 'limb', harvestShare: 0.08, stumpOn: 'TorsoLow' },
        { code: 'legR', root: 'R Thigh', kind: 'limb', harvestShare: 0.08, stumpOn: 'TorsoLow' },
      ], torso: ['TorsoLow', 'TorsoUp'], gibChunks: 5 },
    { family: 'shiver-bellhead', shapes: ['game:entity/lore/shiver/bellhead'],
      parts: [
        { code: 'head', root: 'Neck', kind: 'head', harvestShare: 0.08 },
        { code: 'armL', root: 'L Shoulder', kind: 'limb', harvestShare: 0.07, stumpOn: 'TorsoUp' },
        { code: 'armR', root: 'R Shoulder', kind: 'limb', harvestShare: 0.07, stumpOn: 'TorsoUp' },
        { code: 'legL', root: 'L Thigh', kind: 'limb', harvestShare: 0.08, stumpOn: 'TorsoLow' },
        { code: 'legR', root: 'R Thigh', kind: 'limb', harvestShare: 0.08, stumpOn: 'TorsoLow' },
      ], torso: ['TorsoLow', 'TorsoUp'], gibChunks: 5 },
    { family: 'shiver', shapes: ['game:entity/lore/shiver/*'],
      parts: [
        { code: 'headL1', root: 'L Neck1', kind: 'head', harvestShare: 0.03, stumpOn: 'Neck' },
        { code: 'headR1', root: 'R Neck1', kind: 'head', harvestShare: 0.03, stumpOn: 'Neck' },
        { code: 'headL2', root: 'L Neck2', kind: 'head', harvestShare: 0.03, stumpOn: 'Neck' },
        { code: 'headR2', root: 'R Neck2', kind: 'head', harvestShare: 0.03, stumpOn: 'Neck' },
        { code: 'armL', root: 'L Shoulder', kind: 'limb', harvestShare: 0.07, stumpOn: 'TorsoUp' },
        { code: 'armR', root: 'R Shoulder', kind: 'limb', harvestShare: 0.07, stumpOn: 'TorsoUp' },
        { code: 'legL', root: 'L Thigh', kind: 'limb', harvestShare: 0.08, stumpOn: 'TorsoLow' },
        { code: 'legR', root: 'R Thigh', kind: 'limb', harvestShare: 0.08, stumpOn: 'TorsoLow' },
      ], torso: ['TorsoLow', 'TorsoUp'], gibChunks: 5 },
    { family: 'locust', shapes: ['game:entity/lore/locust/*'],
      comment: 'Mechanical: legs break off as scrap (material oil, chunk set scrap).',
      parts: [
        { code: 'leg1L', root: 'leg 1 L', kind: 'limb', harvestShare: 0.05 },
        { code: 'leg2L', root: 'leg 2 L', kind: 'limb', harvestShare: 0.05 },
        { code: 'leg3L', root: 'leg 3 L', kind: 'limb', harvestShare: 0.05 },
        { code: 'leg1R', root: 'leg 1 R', kind: 'limb', harvestShare: 0.05 },
        { code: 'leg2R', root: 'leg 2 R', kind: 'limb', harvestShare: 0.05 },
        { code: 'leg3R', root: 'leg 3 R', kind: 'limb', harvestShare: 0.05 },
      ], torso: ['body', 'abdomen'], gibChunks: 3 },
    { family: 'locust-sawblade', shapes: ['game:entity/lore/locust/*'],
      parts: [
        { code: 'leg1L', root: 'leg 1 L', kind: 'limb', harvestShare: 0.05 },
        { code: 'leg2L', root: 'leg 2 L', kind: 'limb', harvestShare: 0.05 },
        { code: 'leg3L', root: 'leg 3 L', kind: 'limb', harvestShare: 0.05 },
        { code: 'leg1R', root: 'leg 1 R', kind: 'limb', harvestShare: 0.05 },
        { code: 'leg2R', root: 'leg 2 R', kind: 'limb', harvestShare: 0.05 },
        { code: 'leg3R', root: 'leg 3 R', kind: 'limb', harvestShare: 0.05 },
      ], torso: ['body'], gibChunks: 3 },

    // ---------------------------------------------------------------- never severed: bosses, bells, mechanical helpers, worms
    { family: 'nosever', shapes: ['game:entity/lore/bell/*', 'game:entity/lore/eidolon/*', 'game:entity/lore/erel/*', 'game:block/clutter/mech-helper', 'game:entity/animal/invertebrate/*'],
      comment: 'No severable parts (bosses and bells are also noDismember in materials.json). Wounds only.',
      parts: [], torso: [], gibChunks: 0 },

    // ---------------------------------------------------------------- humanoid NPCs and dummies: never dismembered (like players)
    { family: 'humanoid', shapes: ['game:entity/humanoid/*', 'game:entity/nonliving/*'],
      comment: 'Humanoid NPCs (traders, villagers, bots) and dummies: wounds only, never severed or gibbed (same rule as players).',
      parts: [], torso: [], gibChunks: 0 },

    // ---------------------------------------------------------------- big quadrupeds (Origin/Rear/Midsection/Chest skeleton)
    { family: 'wolf', shapes: [animal + 'mammal/wolf/*'],
      parts: Q('Head', 'L ArmUp', 'R ArmUp', 'L LegUp', 'R LegUp', 'Tail'), torso: ['Chest', 'Midsection', 'Rear'], gibChunks: 4 },
    { family: 'pig', shapes: [animal + 'mammal/hooved/pig/*'],
      parts: Q('Head', 'L ArmUp', 'R ArmUp', 'L LegUp', 'R LegUp', 'Tail'), torso: ['Chest', 'Midsection', 'Rear'], gibChunks: 4 },
    { family: 'pig-baby', shapes: [animal + 'mammal/hooved/pig/*'],
      parts: Q('Head', 'L ArmUp', 'R ArmUp', 'L LegUp', 'R LegUp', 'Tail'), torso: ['Chest', 'Rear'], gibChunks: 2 },
    { family: 'deer', shapes: [animal + 'mammal/hooved/deer/*'],
      parts: Q('Head', 'L ArmUp', 'R ArmUp', 'L LegUp', 'R LegUp', 'Tail'), torso: ['Chest', 'Midsection', 'Rear'], gibChunks: 5 },
    { family: 'sheep', shapes: [animal + 'mammal/hooved/sheep/*'],
      parts: Q('Neck2', 'L ArmUp', 'R ArmUp', 'L LegUp', 'R LegUp', 'Tail'), torso: ['Chest', 'Midsection', 'Rear'], gibChunks: 4 },

    // ---------------------------------------------------------------- goat / gazelle (Body/rear + Thigh/Upper Arm skeleton)
    { family: 'goat', shapes: [animal + 'mammal/hooved/goat/*', animal + 'mammal/hooved/gazelle/*'],
      parts: Q('neck2', 'L front Upper Arm', 'R front Upper Arm', 'L back Upper Arm', 'R back Upper Arm', 'tail'), torso: ['Body'], gibChunks: 4 },
    { family: 'goat-baby', shapes: [animal + 'mammal/hooved/goat/*', animal + 'mammal/hooved/gazelle/*'],
      comment: 'Young goats / gazelles without a neck2 element: the head itself comes off.',
      parts: Q('head', 'L front Upper Arm', 'R front Upper Arm', 'L back Upper Arm', 'R back Upper Arm', 'tail'), torso: ['Body'], gibChunks: 2 },

    // ---------------------------------------------------------------- small / medium quadrupeds (body/neck/head, "L front leg")
    { family: 'bear', shapes: [animal + 'mammal/bear/*'],
      parts: Q('head', 'L front leg', 'R front leg', 'L back leg', 'R back leg', 'tail', { head: 0.07, leg: 0.06 }), torso: ['body', 'shoulders', 'abdomen'], gibChunks: 6 },
    { family: 'smallquad', shapes: [animal + 'mammal/*'],
      comment: 'Fox, hare, raccoon, hyena, young wolves.',
      parts: Q('head', 'L front leg', 'R front leg', 'L back leg', 'R back leg', 'tail'), torso: ['body', 'abdomen'], gibChunks: 3 },
    { family: 'smallquad-young', shapes: [animal + 'mammal/*'],
      comment: 'Young hyenas (single body element).',
      parts: Q('head', 'L front leg', 'R front leg', 'L back leg', 'R back leg', 'tail'), torso: ['body'], gibChunks: 2 },

    // ---------------------------------------------------------------- birds
    { family: 'chicken', shapes: [animal + 'bird/chicken/*'],
      parts: [
        { code: 'head', root: 'head', kind: 'head', harvestShare: 0.06 },
        { code: 'legL', root: 'leg left', kind: 'limb', harvestShare: 0.06 },
        { code: 'legR', root: 'leg right', kind: 'limb', harvestShare: 0.06 },
        { code: 'wingL', root: 'left wing', kind: 'limb', harvestShare: 0.06 },
        { code: 'wingR', root: 'right wing', kind: 'limb', harvestShare: 0.06 },
      ], torso: ['Body'], gibChunks: 2 },
    { family: 'chicken-rooster', shapes: [animal + 'bird/chicken/*'],
      comment: 'Rooster and chicks.',
      parts: [
        { code: 'head', root: 'head', kind: 'head', harvestShare: 0.06 },
        { code: 'legL', root: 'L leg', kind: 'limb', harvestShare: 0.06 },
        { code: 'legR', root: 'R leg', kind: 'limb', harvestShare: 0.06 },
        { code: 'wingL', root: 'L wing', kind: 'limb', harvestShare: 0.06 },
        { code: 'wingR', root: 'R wing', kind: 'limb', harvestShare: 0.06 },
      ], torso: ['body'], gibChunks: 2 },
  ];
};
