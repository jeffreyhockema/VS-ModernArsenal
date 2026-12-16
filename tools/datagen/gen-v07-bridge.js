#!/usr/bin/env node
'use strict';
// v07-bridge: the corroded rounds (modernarsenal:ammocorroded-<caliber>), their pull-down recipes, handbook page 29 and lang keys.
//   itemtypes/ammocorroded.json            12 items (class MAItemAmmo, ammo type "old", tag OLD, damageMult 0.9; transforms and storage copied from the
//                                          caliber's standard round; shapes from tools/modelgen/gen-v07-bridge.js, textures from tools/texgen/gen-v07-bridge.js)
//   recipes/grid/pulldown/<cal>.json       pull-down: one corroded round + a knife (isTool) -> lead bits, with the worn case as the ingredient's returnedStack
//   config/handbook/29-modernarsenal-corroded.json + docs/lang-keys-v07-bridge.json   the page and every new text key (merged by merge-lang.js)
// Run AFTER tools/datagen/gen.js (it reads itemtypes/ammo.json) and before gen-guide's second pass / merge-lang. The loot switch (the "corroded ammo"
// roll giving these items) is in gen-rusted.js. Exports the data for the unit tests' expectations and the translation draft script.
//
// PULL-DOWN: why a grid recipe and not the Gunsmith Bench. The bench is a GUI for guns (attachments, repair, restoration, finishes); every small
// material job of the mod (handloading, casing reloads) is a grid recipe with a tool, so the pull-down follows that pattern. VS gives a
// recipe ONE output, so the lead is the output and the worn case rides on the round as its `returnedStack` (vanilla does this for hides).
// Yields (BIT_GR = 150 gr of lead per metal bit, ballistics-data.js): lead bits = max(1, round(bullet weight / 150 gr)) per round.
// Exceptions (the contract): .22 LR is rimfire (the 40 gr bullet is too small for a bit, so FOUR rounds give one bit), 7.62x39 is
// steel-cased and Berdan primed (no case to reuse: lead plus an iron scrap bit), the 12 gauge returns a worn HULL (and 3 bits for the 486 gr of 00 buck).
// v051-bridge (0.510 ammo chain, no factory ammo): the pull-down gives COMPONENTS only, never a cartridge: the bullet's lead and the case. The .22 LR
// gives its spent rimfire cases (casing-22lr, ammo-types.js RIMFIRE_CASING: never reloadable, they melt down to brass), one per round pulled. The powder
// and the primer are not returned: they are what makes the round misfire (spoiled), and one round holds well under the smallest powder unit.
const fs = require('fs');
const path = require('path');

const ROOT = path.resolve(__dirname, '..', '..');
const MOD = path.join(ROOT, 'ModernArsenal', 'assets', 'modernarsenal');
const D = 'modernarsenal';
const BD = require('./ballistics-data.js');
const AT = require('./ammo-types.js');

const CALIBERS = ['9mm', '45acp', '22lr', '12ga', '357', '3030', '3006', '556', '762x39', '762x51', '50ae', '50bmg', '303', '762x25', '762x54r', '792x57'];   // = CorrodedRounds.Calibers (C#); 0.520: .303 British appended (the contract order is kept); 0.600.0-pre.1: 7.62x25 Tokarev, 7.62x54R, 7.92x57mm Mauser appended in that order
const CAL_NAME = { '9mm': '9mm Parabellum', '45acp': '.45 ACP', '22lr': '.22 LR', '12ga': '12 gauge', '357': '.357 Magnum', '3030': '.30-30 Winchester', '3006': '.30-06 Springfield',
  '556': '5.56x45mm NATO', '762x39': '7.62x39mm', '762x51': '7.62x51mm NATO', '50ae': '.50 AE', '50bmg': '.50 BMG', '303': '.303 British', '762x25': '7.62x25mm Tokarev', '762x54r': '7.62x54mmR', '792x57': '7.92x57mm Mauser' };
const MISFIRE = 0.15, DAMAGE = 0.9;   // = CorrodedRounds.DefaultMisfireChance / DamageMult (C#)
const WORN = (code) => code + '-worn';   // wear tier 2 of handloading/casing.json and hull.json

// pull-down data per caliber: { roundsIn, lead, casing (item path or null), scrap (item path or null) }
function pulldown(cal) {
  const ld = BD.loadOf('ammo-' + cal);
  if (!ld) throw new Error('no load for ' + cal);
  const gr = ld.bulletGr;
  const rimfire = !!ld.rimfire, steel = !!ld.steelCase;
  const roundsIn = rimfire ? Math.ceil(BD.BIT_GR / gr) : 1;
  const lead = Math.max(1, Math.round(roundsIn * gr / BD.BIT_GR));
  const std = AT.CASING[cal];
  if (rimfire) return { cal, roundsIn, lead, casing: AT.RIMFIRE_CASING[cal] || null, casingQty: roundsIn, rimfire: true, scrap: null, bulletGr: gr };   // v051-bridge: the spent rimfire case, not reloadable
  return { cal, roundsIn, lead, casing: steel || !std ? null : WORN(std), casingQty: 1, rimfire: false, scrap: steel ? 'metalbit-iron' : null, bulletGr: gr };
}
const PULLDOWN = Object.fromEntries(CALIBERS.map((c) => [c, pulldown(c)]));

function w(rel, obj) {
  const p = path.join(MOD, rel);
  fs.mkdirSync(path.dirname(p), { recursive: true });
  fs.writeFileSync(p, JSON.stringify(obj, null, '\t') + '\n');
}

function run() {
  const std = JSON.parse(fs.readFileSync(path.join(MOD, 'itemtypes', 'ammo.json'), 'utf8'));
  const item = (code, text) => `<a href="handbook://item-${D}:${code}">${text}</a>`;
  const page = (code, text) => `<a href="handbook://${code}">${text}</a>`;
  const lang = {};

  // ---------------------------------------------------------------- items
  const itemJson = { code: 'ammocorroded', class: 'MAItemAmmo', variantgroups: [{ code: 'caliber', states: CALIBERS }], behaviors: std.behaviors,
    maxstacksizeByType: {}, shapeByType: {}, attributesByType: {}, creativeinventory: std.creativeinventory,
    guiTransformByType: {}, tpHandTransformByType: {}, groundTransformByType: {}, texturesByType: {} };
  for (const cal of CALIBERS) {
    const sc = `ammo-${cal}`, cc = `ammocorroded-${cal}`;
    for (const k of ['maxstacksizeByType', 'guiTransformByType', 'tpHandTransformByType', 'groundTransformByType']) {
      if (std[k] && std[k][sc] !== undefined) itemJson[k][cc] = std[k][sc];
    }
    itemJson.shapeByType[cc] = { base: `${D}:item/ammo/corroded/${cal}` };
    // the item's texture block mirrors the shape's (the standard rounds do the same; validate-refs warns otherwise)
    const shape = JSON.parse(fs.readFileSync(path.join(MOD, 'shapes', 'item', 'ammo', 'corroded', cal + '.json'), 'utf8'));
    itemJson.texturesByType[cc] = Object.fromEntries(Object.entries(shape.textures).map(([k, v]) => [k, { base: v }]));
    const a = JSON.parse(JSON.stringify(std.attributesByType[sc]));
    Object.assign(a.ammo, { type: 'old', tag: 'OLD', damageMult: DAMAGE });
    const pd = PULLDOWN[cal];
    const where = `Found in the ruins: loot vessels, the rounds that come with a rusted gun or part, and chests and crates (see ${page('modernarsenal-corroded', 'Corroded rounds')}).`;
    const take = `Take it apart with a knife in the crafting grid: ${pd.roundsIn > 1 ? pd.roundsIn + ' rounds give' : 'one round gives'} ${pd.lead} lead bit${pd.lead > 1 ? 's' : ''}${pd.rimfire ? ` and ${pd.casingQty} spent .22 cases (not reloadable; they melt down to brass)` : pd.casing ? ' and a worn case' : ''}${pd.scrap ? ' and an iron scrap bit' : ''}.`;
    lang[`handbook-extra-source-corroded-${cal}`] = where;
    lang[`handbook-extra-use-corroded-${cal}`] = take;
    a.handbook = { groupBy: ['ammocorroded-*'], extraSections: [
      { title: `${D}:handbook-extra-source-title`, text: `${D}:handbook-extra-source-corroded-${cal}` },
      { title: `${D}:handbook-extra-use-title`, text: `${D}:handbook-extra-use-corroded-${cal}` }] };
    itemJson.attributesByType[cc] = a;
    lang[`item-ammocorroded-${cal}`] = `Corroded ${CAL_NAME[cal]} Rounds`;
    lang[`itemdesc-ammocorroded-${cal}`] = `Old, pitted ${CAL_NAME[cal]} rounds from the ruins. Fits the same guns as the standard round and is selected with the ammo type key (tag OLD). About ${Math.round(MISFIRE * 100)} percent of them misfire (the gun jams, press R) and the rest hit about ${Math.round((1 - DAMAGE) * 100)} percent softer. Can be pulled down with a knife for its lead and case.`;
  }
  // v060-fix-items: the first-person hold, as the standard round's (merge-transforms.js writes ammo.json attributes.maFpHand)
  const fp = std.attributes && std.attributes.maFpHand;
  if (fp) itemJson.attributes = { maFpHand: Object.fromEntries(CALIBERS.filter((c) => fp[`ammo-${c}`]).map((c) => [`ammocorroded-${c}`, fp[`ammo-${c}`]])) };
  w('itemtypes/ammocorroded.json', itemJson);

  // ---------------------------------------------------------------- pull-down recipes
  for (const cal of CALIBERS) {
    const pd = PULLDOWN[cal];
    const round = { type: 'item', code: `${D}:ammocorroded-${cal}` };
    if (pd.roundsIn > 1) round.quantity = pd.roundsIn;
    const ret = pd.casing ? { type: 'item', code: `${D}:${pd.casing}` } : pd.scrap ? { type: 'item', code: `game:${pd.scrap}` } : null;
    if (ret && pd.casing && pd.casingQty > 1) ret.quantity = pd.casingQty;   // JsonItemStack: quantity = StackSize (one returned stack per craft)
    if (ret) round.returnedStack = ret;
    w(`recipes/grid/pulldown/${cal}.json`, {
      ingredientPattern: 'RK',
      ingredients: { R: round, K: { type: 'item', tags: ['tool-knife'], isTool: true, toolDurabilityCost: 1 } },
      width: 2, height: 1,
      output: { type: 'item', code: 'game:metalbit-lead', quantity: pd.lead },
    });
  }

  // ---------------------------------------------------------------- handbook page 29 (title number 22)
  const bits = (n) => `${n} lead bit${n > 1 ? 's' : ''}`;
  const lines = CALIBERS.map((cal) => {
    const pd = PULLDOWN[cal];
    const give = [bits(pd.lead)];
    if (pd.rimfire && pd.casing) give.push(`${pd.casingQty} spent .22 cases`);
    else if (pd.casing) give.push(cal === '12ga' ? 'a worn hull' : 'a worn case');
    if (pd.scrap) give.push('an iron scrap bit');
    return `${item('ammocorroded-' + cal, CAL_NAME[cal])}: ${pd.roundsIn > 1 ? pd.roundsIn + ' rounds give' : '1 round gives'} ${give.join(' and ')}.`;
  });
  const P = (...t) => t.join('') + '<br><br>';
  const H = (t) => `<strong>${t}</strong><br>`;
  lang['handbook-corroded-title'] = 'Modern Arsenal 22: Corroded rounds';
  lang['handbook-corroded-text'] =
    P('<i>Ammunition that outlived its makers.</i>') +
    P('Every round you find in the ruins is an old one that survived: pitted brass, green-crusted jackets, chalky lead. They turn up in clay loot vessels, next to a rusted gun or part, and in the chests and crates of underground ruins, translocator sites and ruined houses. There is one item for each of the ' + ({ 12: 'twelve', 13: 'thirteen', 14: 'fourteen', 15: 'fifteen', 16: 'sixteen' }[CALIBERS.length] || String(CALIBERS.length)) + ' calibers that have a loose round (', CALIBERS.map((c) => item('ammocorroded-' + c, CAL_NAME[c])).join(', '), '), and they come from the same loot switches as the ', page('modernarsenal-rusted', 'rusted guns'), '.') +
    H('Firing them') +
    P('A corroded round fits the same guns as the standard round of its caliber and is its own ammo type: <hk>modernarsenal-ammotype</hk> selects it and the counter shows <strong>OLD</strong>. About ', String(Math.round(MISFIRE * 100)), ' percent of the shots misfire: the round is spent, nothing leaves the barrel and the gun jams, so press <hk>modernarsenal-reload</hk> to clear it like any jam. The server rolls it from the gun\'s own shot seed, so every player sees the same result. The rounds that do fire hit about ', String(Math.round((1 - DAMAGE) * 100)), ' percent softer. If a server turns special ammo off, corroded rounds do not work and the ruins give plain rounds instead.') +
    H('Pulling them down') +
    P('Do not trust them? Put a corroded round (left) and a knife (right) in the crafting grid to get the lead and the case back. The powder and the primer are spoiled (that is why the rounds misfire), so they do not come back. The knife wears a little each time.') +
    lines.join('<br>') + '<br><br>' +
    P('The .22 LR is rimfire: its small bullet needs four rounds for one bit of lead, and the four spent cases cannot be reloaded but melt down to brass, like the ones your rifle leaves. The 7.62x39mm has a steel case that does not survive, so you get an iron scrap bit instead. The 12 gauge returns a worn hull. Worn cases and hulls can be reloaded like any others with a press, a primer, powder and lead: see ', page('modernarsenal-handloading', 'Handloading'), '.') +
    H('Server settings') +
    P('CorrodedMisfireChance in ModConfig/modernarsenal.json (0 to 1, default ', String(MISFIRE), '; 0 turns misfires off). RustedGunLoot, RustedGunLootMult and RuinAmmoLootMult decide whether and how often the ruins give them.');
  lang['cmd-bridgetest-desc'] = 'Developer harness for the cross-mod bridge: pushes modernarsenal:bridge and prints the filled tree; "noise" logs every modernarsenal:noise event.';
  lang['cmd-noisetest-desc'] = 'Developer harness (also from the server console): pushes modernarsenal:noise at x y z through the real shot / explosion code. Kind: a gun id (default m4a1), frag, flash, rocket or 40mm; add "suppressed" for a suppressed shot.';
  lang['tooltip-ammo-corroded'] = 'Corroded: misfires about {0}% of the time (the gun jams, R clears it), {1}% damage';

  w('config/handbook/29-modernarsenal-corroded.json', { pageCode: 'modernarsenal-corroded', title: `${D}:handbook-corroded-title`, text: `${D}:handbook-corroded-text` });
  fs.writeFileSync(path.join(ROOT, 'docs', 'lang-keys-v07-bridge.json'), JSON.stringify(lang, null, '\t') + '\n');
  // merge-lang never changes an existing key and this runs after gen.js: refresh the keys in en.json directly so one full run settles (like gen-v06-smallwins.js)
  {
    const enFile = path.join(MOD, 'lang', 'en.json');
    const EN = JSON.parse(fs.readFileSync(enFile, 'utf8'));
    let changed = false;
    for (const [k, v] of Object.entries(lang)) if (k in EN && EN[k] !== v) { EN[k] = v; changed = true; }
    if (changed) fs.writeFileSync(enFile, JSON.stringify(EN, null, '\t') + '\n');
  }
  return { items: CALIBERS.length, keys: Object.keys(lang).length };
}

module.exports = { CALIBERS, CAL_NAME, PULLDOWN, MISFIRE, DAMAGE, run };
if (require.main === module) {
  const r = run();
  console.log(`gen-v07-bridge: ${r.items} corroded ammo items + pull-down recipes, handbook page 29, ${r.keys} lang keys -> docs/lang-keys-v07-bridge.json`);
  if (!process.argv.includes('--no-merge')) require('child_process').execFileSync(process.execPath, [path.join(__dirname, 'merge-lang.js')], { stdio: 'inherit' });
}
