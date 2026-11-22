// Generates the player-facing guide (handbook), WS-A of the premium plan:
//   config/handbook/00-modernarsenal.json + 10..16-*.json   guide pages (Getting started, Controls, Ammo, Bench, Wear, Explosives, Gore, Server)
//   patches/handbook-extra.json                              handbook "extraSections" for guns, ammo, parts, kit, bench (as JSON patches,
//                                                             so no item JSON is rewritten and gen.js / art passes cannot clobber it)
//   docs/lang-keys-guide.json                                all guide + extraSections text (an OVERRIDE file of merge-lang.js; it also holds
//                                                             the unified "Modern Arsenal: ..." hotkey names and the numbered titles of the
//                                                             rusted / finishes / targets pages)
// Reads item JSON, patches/traders.json and lang/en.json, so the text never drifts from the data.
// Standalone:  node tools/datagen/gen-guide.js   (then node tools/datagen/merge-lang.js; it runs the merge itself unless --no-merge)
// gen.js calls run() as well. Writes only the files above.
const fs = require('fs'), path = require('path');
const ROOT = path.resolve(__dirname, '..', '..');
const MOD = path.join(ROOT, 'ModernArsenal', 'assets', 'modernarsenal');
const D = 'modernarsenal';
const readJ = (p) => JSON.parse(fs.readFileSync(p, 'utf8'));
const writeJ = (p, o) => { fs.mkdirSync(path.dirname(p), { recursive: true }); fs.writeFileSync(p, JSON.stringify(o, null, '\t') + '\n'); };

// ---------------------------------------------------------------- helpers (handbook rich text = VTML)
const item = (code, text) => `<a href="handbook://item-${D}:${code}">${text}</a>`;
const block = (code, text) => `<a href="handbook://block-${D}:${code}">${text}</a>`;
const page = (code, text) => `<a href="handbook://${code}">${text}</a>`;
const vanilla = (code, text) => `<a href="handbook://item-${code}">${text}</a>`;
const hk = (code) => `<hk>${code}</hk>`;
const H = (t) => `<strong>${t}</strong><br>`;
const BR = '<br>';
const P = (...s) => s.join('') + BR + BR;
const KEY = { reload: 'modernarsenal-reload', mode: 'modernarsenal-firemode', ammo: 'modernarsenal-ammotype', inspect: 'modernarsenal-inspect', menu: 'modernarsenal-testmenu' };

function run() {
  const en = readJ(path.join(MOD, 'lang', 'en.json'));
  const name = (code) => en['item-' + code] || en['block-' + code] || code;

  // ---------------- data
  const guns = fs.readdirSync(path.join(MOD, 'itemtypes', 'gun')).filter((f) => f.endsWith('.json')).sort().map((f) => {
    const o = readJ(path.join(MOD, 'itemtypes', 'gun', f)); const fa = o.attributes.firearm;
    return { id: o.code.replace(/^gun-/, ''), code: o.code, cat: fa.category, cal: fa.caliber, slots: fa.attachmentSlots || [], integral: !!fa.integralScope };
  });
  const atts = fs.readdirSync(path.join(MOD, 'itemtypes', 'attachment')).filter((f) => f.endsWith('.json')).sort().map((f) => {
    const o = readJ(path.join(MOD, 'itemtypes', 'attachment', f)); const a = o.attributes.attachment;
    return { id: o.code.replace(/^attachment-/, ''), code: o.code, slot: a.slot, compat: a.compatible || [] };
  });
  const ammoDef = readJ(path.join(MOD, 'itemtypes', 'ammo.json'));
  const ammoStates = ammoDef.variantgroups[0].states; // '9mm', '9mm-ap', ...
  const baseCal = (s) => s.split('-')[0];
  const trades = readJ(path.join(MOD, 'patches', 'traders.json'));
  const TRADER = { 'trader-survivalgoods': 'the survival goods trader', 'trader-commodities': 'the commodities trader', 'trader-treasurehunter': 'the treasure hunter' };
  const soldBy = {}; // item code (no domain) -> [trader names]
  for (const p of trades) {
    if (!p.path.startsWith('/selling')) continue;
    const c = p.value.code.replace(/^modernarsenal:/, '');
    const t = TRADER[path.basename(p.file, '.json').replace(/^game:/, '')];
    (soldBy[c] = soldBy[c] || []).push(t || p.file);
  }
  const catName = { pistol: 'pistols', smg: 'submachine guns', rifle: 'assault rifles', battle: 'battle rifles', shotgun: 'shotguns', sniper: 'sniper rifles', lmg: 'machine guns', launcher: 'launchers' };
  const slotName = { optic: 'Optic', muzzle: 'Muzzle', magazine: 'Magazine', underbarrel: 'Underbarrel' };
  const join = (a) => (a.length <= 1 ? a.join('') : a.slice(0, -1).join(', ') + ' and ' + a[a.length - 1]);
  const calName = { '556': '5.56x45', '9mm': '9mm', '45acp': '.45 ACP', '50ae': '.50 AE', '762x39': '7.62x39', '762x51': '7.62x51', '12ga': '12 gauge', '50bmg': '.50 BMG', rocket: 'PG-7V rocket' };
  const typeTag = { ap: 'AP', hp: 'HP', inc: 'incendiary', slug: 'slug' };

  const L = {}; // new lang keys
  const pages = []; // [file, pageCode, titleKey, textKey]
  const addPage = (file, code, short, title, text) => {
    L[`handbook-${short}-title`] = title; L[`handbook-${short}-text`] = text;
    pages.push([file, code, short]);
  };
  const T = (n, t) => `Modern Arsenal ${String(n).padStart(2, '0')}: ${t}`;

  // ---------------- 01 getting started
  addPage('00-modernarsenal.json', 'modernarsenal-guide', 'guide', T(1, 'Getting started'),
    H('Modern Arsenal') + '<i>Steel, powder and patience.</i>' + BR + BR +
    P('Modern firearms, grenades and a gunsmith\'s workshop for the world of Vintage Story. Hold a gun, press ', hk(KEY.reload), ' to load it, hold ', hk('rightmouse'), ' to aim and press ', hk('leftmouse'), ' to fire. Everything that matters is decided by the server, so it is safe for multiplayer.') +
    H('Three ways to your first gun') +
    P('<strong>1. Buy one.</strong> The survival goods trader sells an ', item('gun-m1911', 'M1911'), ' with 9mm, .45 and 12 gauge ammunition; the treasure hunter sells an ', item('gun-m9', 'M9'), ' and flashbangs; the commodities trader sells ', item('gunkit', 'Gun Repair Kits'), ' and lenses. This is the fastest start if you cannot smelt iron yet.' + BR +
      '<strong>2. Dig one up.</strong> Clay loot vessels in ruins now and then hold a rusted gun, old rounds and rusted parts. Restore them at a ', block('gunsmithbench-north', 'Gunsmith Bench'), ': see ', page('modernarsenal-rusted', 'Rusted guns'), '.' + BR +
      '<strong>3. Build one.</strong> Forge the metal parts on an anvil, craft stocks, grips and lenses, then lay the parts out like the gun in the crafting grid. The recipe is shown in the entry of every gun.') +
    H('Materials checklist') +
    P('Iron or steel ingots for barrels, receivers and firing mechanisms (steel for the heavy guns). Planks, leather and flax twine for stocks and grips. Clear quartz and glass for lenses. A saw and a hammer. For ammunition: a copper or brass ingot for the casing, a lead ingot and ', vanilla('blastingpowder', 'blasting powder'), ' per batch.') +
    H('Which tier?') +
    P('Iron tier: ', join(['m1911', 'm9', 'mp5', 'ump45', 'r870', 'ak47'].map((g) => item('gun-' + g, name('gun-' + g)))), '. Everything else is steel tier, and iron-tier recipes also accept steel parts.') +
    H('Where to read next') +
    P(page('modernarsenal-controls', 'Controls and HUD'), ', ', page('modernarsenal-ammo', 'Ammunition and armour'), ', ', page('modernarsenal-bench', 'Gunsmith Bench and attachments'), ', ', page('modernarsenal-wear', 'Wear, jams and repair'), '.'));

  // ---------------- 02 controls and HUD
  addPage('10-modernarsenal-controls.json', 'modernarsenal-controls', 'controls', T(2, 'Controls and HUD'),
    H('Controls') +
    P(hk('leftmouse'), ': fire (hold for full-auto).' + BR + hk('rightmouse'), ': aim down sights (hold, or toggle in the settings).' + BR +
      hk(KEY.reload), ': reload; clears a jam when the gun is jammed.' + BR +
      hk(KEY.mode), ': switch fire mode (auto, burst, semi).' + BR +
      hk(KEY.ammo), ': select the next ammo type (applies on the next reload).' + BR +
      hk(KEY.inspect), ': inspect the weapon.' + BR +
      hk('modernarsenal-zeroup'), ' / ', hk('modernarsenal-zerodown'), ': zero an ACOG or a scope (100 to 600 m; the Barrett to 1000 m). Iron sights are zeroed at 100 m (pistols and shotguns 25 m), red dots at 50 m.' + BR +
      hk(KEY.menu), ': the creative test menu (only where the server allows it).' + BR +
      hk('sneak'), ' + ', hk('rightmouse'), ': use a block or entity while holding a gun.' + BR +
      hk('sneak'), ' + ', hk('ctrl'), ' + ', hk('rightmouse'), ': lean the gun against a wall or put it on the floor.' + BR +
      'Grenade: hold ', hk('rightmouse'), ' to pull the pin and cook the fuse, release to throw.') +
    P('Every key can be rebound under Settings &gt; Controls: search for "Modern Arsenal". The keys only act while you hold a firearm, so they pass through to other mods the rest of the time. While a gun is held, ', hk('leftmouse'), ' never breaks blocks.') +
    H('The ammo display') +
    P('Shows the rounds in the gun and what you carry, the fire mode and the loaded ammo type, plus what to do: a reload prompt, <strong>JAMMED</strong> with your reload key, a missing-ammo notice, <strong>BROKEN</strong> and a progress bar while reloading. The help under the crosshair lists the bound keys.') +
    H('Your hands') +
    P('Custom first-person arms hold the gun, load it and work the bolt. Their sleeves take the colour of the clothes you wear. Other players see you shoulder long guns with both hands. If you prefer the vanilla hands, turn on KeepFpHands in the settings.') +
    H('Settings') +
    P('Open the settings window with the chat command <strong>.maconfig</strong>, or from the Gunsmith Bench. It covers aiming sensitivity and toggle, view model bob and sway, hitmarkers and kill sounds, the HUD position and size, flash accessibility and the gore level. If the ConfigLib mod is installed the same options appear there. Camera recoil is controlled by the server and is deliberately not an option.') +
    P('More options: AdsZoomStrength and ScopeZoomAlways (how much aiming zooms), MuzzleFlashIntensity (0 turns the flash and its light off), WeaponVolume (all gun sounds) and DevTools (developer commands, not needed for play). <strong>.arsenal settings</strong> opens the same window; <strong>.arsenal tips status</strong>, <strong>reset</strong>, <strong>on</strong> or <strong>off</strong> controls the first-time hints.') +
    P('A key clash with another mod? Rebind either one in Settings &gt; Controls.'));

  // ---------------- 03 ammunition and armour
  const ammoLinks = ['9mm', '45acp', '50ae', '556', '762x39', '762x51', '12ga', '50bmg', 'rocket'].map((c) => item('ammo-' + c, calName[c]));
  addPage('11-modernarsenal-ammo.json', 'modernarsenal-ammo', 'ammo', T(3, 'Ammunition and armour'),
    H('Calibers') +
    P('Every gun fires one caliber: ', join(ammoLinks), '. Check the caliber in the gun\'s tooltip. Ammunition is crafted from a copper or brass casing ingot, a lead ingot and ', vanilla('blastingpowder', 'blasting powder'), ', shaped per caliber. 5.56, 7.62x51 and .50 BMG need brass. Rockets take iron, steel and four blasting powder.') +
    H('Ammo types') +
    P('Besides the standard round (FMJ; buckshot for the 12 gauge) some calibers have special rounds that cost an extra ingredient and yield fewer rounds.' + BR +
      '<strong>AP</strong> (armour-piercing, needs steel and brass): penetrates armour better, a little less damage to flesh.' + BR +
      '<strong>HP</strong> (hollow point, extra lead): about a quarter more damage to unarmoured targets, much worse against armour, never passes through a second target.' + BR +
      '<strong>Incendiary</strong> (sulfur): a bit more damage and sets the target on fire. The 12 gauge version is dragon\'s breath.' + BR +
      '<strong>Slug</strong> (12 gauge, extra lead): one projectile, high damage, long range, tight spread.') +
    H('Choosing a type') +
    P('Press ', hk(KEY.ammo), ' to select the next type you carry. It applies on the next reload; rounds already loaded keep their type, and reloading with another type returns them to your inventory. If the selected type runs out, an empty gun falls back to the next one you carry. The tag on the ammo display shows the loaded type.') +
    H('Armour') +
    P('Armour protects less the higher the <strong>tier</strong> of the round is above its own protection tier, and wears faster. Pistol and SMG rounds are tier 2, 5.56 and 7.62x39 tier 3, 7.62x51 tier 4, .50 BMG tier 5, buckshot tier 1. AP adds one or two tiers, HP removes one.') +
    P('Where to get it: traders sell 9mm, .45 and 12 gauge rounds (and a little 9mm AP and HP). Everything else is craft-only. The tooltip of each round lists what it changes. Spent cases can be reloaded: see ', page('modernarsenal-handloading', 'Handloading'), '.'));

  // ---------------- 04 bench and attachments
  const attLines = atts.map((a) => {
    const cats = a.compat.length ? join(a.compat.map((c) => catName[c] || c)) : 'every firearm with that slot';
    return `${item(a.code, name(a.code))} (${slotName[a.slot] || a.slot}): ${cats}.`;
  });
  addPage('12-modernarsenal-bench.json', 'modernarsenal-bench', 'bench', T(4, 'Gunsmith Bench and attachments'),
    H('The Gunsmith Bench') +
    P('Craft a ', block('gunsmithbench-north', 'Gunsmith Bench'), ' from planks, an iron ingot and a hammer. Place it and use it with a gun in your hand, or open it and put the gun in the firearm slot. The bench shows the gun\'s stats before and after, and is where you install and remove attachments, repair with a ', item('gunkit', 'Gun Repair Kit'), ', restore ', page('modernarsenal-rusted', 'rusted guns'), ' and apply ', page('modernarsenal-showcase', 'finishes'), '. A Settings button opens the client settings.') +
    H('Attachments') +
    P('Put the attachment next to the gun and click the slot. Each gun only accepts the slots and categories that make sense for it. The sniper rifles have integral scopes, and the RPG-7 takes no attachments.') +
    P(attLines.join(BR)) +
    H('Slots per category') +
    P('Pistols: muzzle, magazine, underbarrel. SMGs, rifles and battle rifles: optic, muzzle, magazine, underbarrel. Shotguns: optic and underbarrel. Machine gun: optic, magazine, underbarrel. Snipers: muzzle and magazine.'));

  // ---------------- 05 wear, jams, repair
  addPage('13-modernarsenal-wear.json', 'modernarsenal-wear', 'wear', T(5, 'Wear, jams and repair'),
    H('Wear') +
    P('Guns lose durability with every shot and jam more often as they wear. Some designs are less reliable from the start: the AK-47 jams the most, and the Barrett, SPAS-12 and Desert Eagle are a little temperamental. The tooltip shows the condition and the reliability.') +
    H('Jams') +
    P('A jammed gun stops firing and the ammo display says <strong>JAMMED</strong>. Press ', hk(KEY.reload), ' to clear the jam; it takes a moment. Jamming can be switched off by the server.') +
    H('Repair') +
    P('A broken gun will not fire, but it is never destroyed. Put it on a ', block('gunsmithbench-north', 'Gunsmith Bench'), ' with a ', item('gunkit', 'Gun Repair Kit'), ' (flax twine, fat and an iron ingot; four uses) and press Repair. A restored rusted gun stays worn until you repair it fully once.') +
    H('Noise') +
    P('Gunshots attract hostile creatures. A ', item('attachment-suppressor', 'suppressor'), ' greatly reduces the noise; the louder the gun, the further it carries.'));

  // ---------------- 06 explosives
  addPage('14-modernarsenal-explosives.json', 'modernarsenal-explosives', 'explosives', T(6, 'Explosives'),
    H('Grenades') +
    P('The ', item('grenade-frag', 'M67 fragmentation grenade'), ' (3.5 second fuse) damages everything with line of sight to the blast. The ', item('grenade-flash', 'M84 flashbang'), ' (1.8 seconds) blinds and deafens players and stuns nearby creatures. Hold ', hk('rightmouse'), ' to pull the pin and cook the fuse, which a HUD countdown shows, and release to throw. Do not hold it too long.') +
    H('RPG-7') +
    P('The ', item('gun-rpg7', 'RPG-7'), ' fires a rocket with a direct hit plus a large blast. The rocket is ', item('ammo-rocket', 'ammunition'), ' made from iron, steel and four blasting powder.') +
    H('Blocks and claims') +
    P('Explosions damage creatures and players and, by default, break soft blocks by material: soil, gravel, sand, snow, wood, leaves and glass blow apart and throw chunks and dust, brick only at the core of an RPG blast, while stone, ore and metal stay intact. Containers, reinforced blocks and claimed land you cannot build in are never destroyed. Servers can switch this off or to every material (ExplosionBlockDamage). Bullets break glass unless the server turns that off.'));

  // ---------------- 07 gore
  addPage('15-modernarsenal-gore.json', 'modernarsenal-gore', 'gore', T(7, 'Gore and damage effects'),
    H('What it does') +
    P('Hits leave bullet holes in blocks and blood on creatures, the ground and, at close range, your own gun. Wounds stay on bodies and corpses and follow them as they move. Large calibres and explosions can sever heads and limbs from creatures, and a rocket can blow a body apart. Severed pieces and chunks can be harvested for what the animal would give. Players are never dismembered.') +
    H('Turning it down or off') +
    P('Every player decides what <strong>they</strong> see: GoreLevel in the settings (<strong>.maconfig</strong>) is 0 (off: no blood, wounds or severed parts), 1 (reduced) or 2 (full). More options: BloodOnGun, BulletHoles, ShowWoundsOnPlayers, the decal limit and lifetime and the draw distance. Bullet holes in blocks can stay on at level 0.') +
    P('Servers can switch the whole system off, cap the level every client may use, and turn wounds, dismemberment, gibbing and blood trails on or off separately. See ', page('modernarsenal-server', 'Server settings'), '. The client can only ever show less than the server allows.'));

  // ---------------- 11 server settings
  addPage('16-modernarsenal-server.json', 'modernarsenal-server', 'server', T(11, 'Server settings'),
    H('Where') +
    P('The server writes <strong>ModConfig/modernarsenal.json</strong> on first start and syncs it to every client. Missing options are added to existing files, keeping your values. Admins with the controlserver privilege apply edits without a restart with <strong>/arsenal reloadconfig</strong>.') +
    P('<strong>/arsenal status</strong> (any player) shows the version and the key settings; <strong>/arsenal config [key] [value]</strong> shows or changes one option and saves it; <strong>/arsenal loottest [count] [type]</strong> breaks real loot vessels and reports the rusted loot. The last two need the controlserver privilege.') +
    H('The options most servers touch') +
    P('GlobalDamageMult and PlayerDamageMult scale damage; HeadshotMult and EnableHeadshots the headshot bonus; EnableJamming and EnableDurability the wear system; NoiseAttractsMobs and NoiseRadiusMult how gunshots alert creatures; RecoilMult, SpreadMult and ReloadTimeMult handling; ExplosionBlockDamage (off, material or all), ExplosionProtectContainers, ExplosionBlockDropChance, ExplosionMaxBlocks and BulletsBreakGlass block damage; EnableAmmoTypes the special rounds; CasingRecovery (inventory, ground or off) and CasingRecoveryChance the spent cases for handloading; DisabledGuns removes guns by id (for example barrett or rpg7); RustedGunLoot and RustedGunLootMult the ruin loot; GunOverrides per-gun stats; TestMenuMode who may open the creative test menu (Off, Creative or Always); and the Gore block for the damage visuals.') +
    P('BallisticsMode: <strong>realistic</strong> (default) simulates every bullet with its real muzzle velocity, drop, drag and time of flight, energy-based damage, penetration through soft blocks and ricochets off stone and metal; <strong>hitscan</strong> restores the old instant shots. BallisticWind (default on) lets the world wind drift bullets at long range.') +
    H('PvP tip') +
    P('Players have 15 HP, so snipers, close-range shotguns, the RPG and frag grenades kill in one hit by default. Try PlayerDamageMult 0.5 and a PlayerHeadshotMult below 1, or disable the guns you do not want.') +
    P('A gun in DisabledGuns cannot be fired, and it is also taken out of trader stock and of the rusted-gun loot at run time.'));

  // ---------------- 12 handloading (v0.4; data: tools/datagen/gen-handloading.js)
  const HL = require('./gen-handloading.js');
  const casingLink = (cal) => item(HL.casingOf(cal), cal === '12ga' ? '12 gauge hulls' : calName[cal] + ' cases');
  const reloadRows = Object.entries(HL.RELOAD).map(([k, r]) => {
    const cal = k.split('-')[0];
    const what = k === '12ga-slug' ? item(r.ammo, '12 gauge slugs') : k === '12ga' ? item(r.ammo, '12 gauge buckshot') : item(r.ammo, calName[cal] + ' rounds');
    return `<strong>${what}</strong>: ${r.cases} ${casingLink(cal)}, ${r.out} primers, ${r.powder} blasting powder, ${r.lead} lead ingot${r.lead > 1 ? 's' : ''}${r.wad ? ', ' + r.wad + ' flax fibers' : ''} = ${r.out} rounds`;
  });
  addPage('17-modernarsenal-handloading.json', 'modernarsenal-handloading', 'handloading', T(12, 'Handloading'),
    H('Why reload') +
    P('A fresh batch of cartridges needs a brass or copper ingot for the cases. Every shot leaves an empty case behind, and with a press, a mould and a few primers you can load it again. Powder and lead are still spent per round, so reloading is cheaper than new ammunition but never free.') +
    H('Spent cases') +
    P('Every gun except the RPG-7 ejects a case per shot: ', join(Object.keys(HL.RELOAD).filter((k) => !k.includes('-')).map(casingLink)), '. The server recovers most of them (by default 80%; the rest are lost or split). By default they go straight into your bags, then your hotbar, and are dropped at your feet when both are full. Servers can instead drop them on the ground next to you, or switch recovery off. Special rounds (AP, HP, incendiary, slug) leave the same case as the standard round. Ruin loot vessels sometimes hold a handful of old brass, and traders buy spent cases for a little money.') +
    H('Tools') +
    P(item('reloadingpress', 'Reloading Press'), ': three iron (or steel) ingots, a firing mechanism and three planks. ', item('bulletmould', 'Bullet Mould'), ': two copper, brass or iron ingots and two sticks. Both are tools: every reloading recipe wears them by one point, and they stay in the grid.') +
    H('Components') +
    P(item('primingcompound', 'Priming compound'), ': cinnabar ore, saltpeter and sulfur powder make ', String(HL.COMPONENTS.primingcompound.yield), '. Without cinnabar, two saltpeter, two sulfur powder and charcoal make ', String(HL.COMPONENTS.primingcompound.altYield), '.' + BR +
      item('primer', 'Primers'), ': one copper or brass metal bit (a chisel splits an ingot into 20 bits) and one priming compound make ', String(HL.COMPONENTS.primer.yield), '. Every reloaded round needs one primer, shotgun shells too.' + BR +
      'Powder is ', vanilla('blastingpowder', 'blasting powder'), ', the bullets and shot are cast from ', vanilla('ingot-lead', 'lead ingots'), ', and shotgun shells take ', vanilla('flaxfibers', 'flax fibers'), ' as the wad.') +
    H('Recipes') +
    P('Lay out the cases, primers, powder and lead with the press and the mould in the crafting grid. About one case in ten splits and is thrown away, so the batch gives 90% of the cases as rounds:' + BR + reloadRows.join(BR)) +
    P('Reloads are standard rounds (FMJ, buckshot) and slugs. AP, hollow point and incendiary rounds still need their own recipes.'));

  // ---------------- retitled pages owned by other generators (numbering only)
  L['handbook-rusted-title'] = T(8, 'Rusted guns');
  L['handbook-showcase-title'] = T(9, 'Finishes and gun racks');
  L['handbook-targets-title'] = T(10, 'Targets');

  // ---------------- hotkey names under one prefix
  L['hotkey-reload'] = 'Modern Arsenal: reload / clear jam';
  L['hotkey-firemode'] = 'Modern Arsenal: switch fire mode';
  L['hotkey-ammotype'] = 'Modern Arsenal: cycle ammo type';
  L['hotkey-inspect'] = 'Modern Arsenal: inspect weapon';
  L['hotkey-testmenu'] = 'Modern Arsenal: test menu (creative)';

  // ---------------- write pages
  for (const [file, code, short] of pages) writeJ(path.join(MOD, 'config', 'handbook', file), { pageCode: code, title: `${D}:handbook-${short}-title`, text: `${D}:handbook-${short}-text` });

  // ---------------- extraSections (as JSON patches)
  const patches = [];
  // JSON-patch "add" needs the parent: create /handbook when the item has none, else add extraSections into the existing one (groupBy)
  const addSections = (file, ptr, sections) => {
    const def = readJ(path.join(MOD, file.replace(/^modernarsenal:/, '')));
    const node = ptr.split('/').filter(Boolean).reduce((o, k) => (o ? o[k] : undefined), def);
    const value = sections.map(([t, x]) => ({ title: `${D}:${t}`, text: `${D}:${x}` }));
    const has = node && node.handbook;
    patches.push(has ? { op: 'add', path: ptr + '/handbook/extraSections', value, file: `${D}:${file}`, side: 'Universal' }
      : { op: 'add', path: ptr + '/handbook', value: { extraSections: value }, file: `${D}:${file}`, side: 'Universal' });
  };
  L['handbook-extra-ammo-title'] = 'Ammunition';
  L['handbook-extra-slots-title'] = 'Attachment slots';
  L['handbook-extra-rusted-title'] = 'Also found';
  L['handbook-extra-soldby-title'] = 'Sold by';
  L['handbook-extra-firedby-title'] = 'Fired by';
  L['handbook-extra-source-title'] = 'Where to find it';
  L['handbook-extra-use-title'] = 'Use';

  const sellers = (c) => soldBy[c] && soldBy[c].length ? 'Sold by ' + join([...new Set(soldBy[c])]) + '.' : null;
  for (const g of guns) {
    const calStates = ammoStates.filter((s) => baseCal(s) === g.cal);
    const parts = calStates.map((s) => { const t = s.split('-')[1]; return item('ammo-' + s, t ? `${calName[g.cal]} ${typeTag[t]}` : (g.cal === '12ga' ? '12 gauge buckshot' : g.cal === 'rocket' ? 'PG-7V rocket' : calName[g.cal] + ' rounds')); });
    L[`handbook-extra-ammo-${g.id}`] = `Fires ${join(parts)}. ${g.cal === 'rocket' ? '' : 'Press the ammo type key to choose between the rounds you carry.'}`.trim();
    const sections = [['handbook-extra-ammo-title', `handbook-extra-ammo-${g.id}`]];
    // slots
    const lines = [];
    for (const slot of ['optic', 'muzzle', 'magazine', 'underbarrel']) {
      if (!g.slots.includes(slot)) continue;
      const fit = atts.filter((a) => a.slot === slot && (!a.compat.length || a.compat.includes(g.cat)));
      if (fit.length) lines.push(`<strong>${slotName[slot]}: </strong>${join(fit.map((a) => item(a.code, name(a.code))))}`);
    }
    if (g.integral) lines.push('Integral scope.');
    if (g.id === 'rpg7') lines.push('Takes no attachments.');
    L[`handbook-extra-slots-${g.id}`] = lines.join('<br>') + '<br>Install them at a ' + block('gunsmithbench-north', 'Gunsmith Bench') + '.';
    sections.push(['handbook-extra-slots-title', `handbook-extra-slots-${g.id}`]);
    L[`handbook-extra-rusted-${g.id}`] = `A ${item('rustedgun-' + g.id, 'rusted ' + name(g.code))} can turn up in ruin loot vessels. Restore it at a ${block('gunsmithbench-north', 'Gunsmith Bench')}.`;
    sections.push(['handbook-extra-rusted-title', `handbook-extra-rusted-${g.id}`]);
    const sb = sellers(g.code);
    if (sb) { L[`handbook-extra-soldby-${g.id}`] = sb; sections.push(['handbook-extra-soldby-title', `handbook-extra-soldby-${g.id}`]); }
    addSections(`itemtypes/gun/${g.id}.json`, '/attributes', sections);
  }
  // rusted guns
  for (const g of guns) {
    L[`handbook-extra-source-rusted-${g.id}`] = `Found in clay loot vessels in ruins and dungeons. Restore it at a ${block('gunsmithbench-north', 'Gunsmith Bench')} with a firing mechanism, a barrel, fat and a ${item('gunkit', 'Gun Repair Kit')} to get a working ${item('gun-' + g.id, name('gun-' + g.id))}. See ${page('modernarsenal-rusted', 'Rusted guns')}.`;
    addSections(`itemtypes/rustedgun/${g.id}.json`, '/attributes', [['handbook-extra-source-title', `handbook-extra-source-rusted-${g.id}`]]);
  }
  // rusted parts
  L['handbook-extra-source-rustedpart'] = `Found in clay loot vessels in ruins and dungeons. Counts as an iron part when you restore a ${page('modernarsenal-rusted', 'rusted gun')} at a ${block('gunsmithbench-north', 'Gunsmith Bench')}.`;
  for (const c of ['rustedpart-mechanism', 'rustedpart-barrel']) addSections('itemtypes/rustedpart.json', `/attributesByType/${c}`, [['handbook-extra-source-title', 'handbook-extra-source-rustedpart']]);
  // ammo: shared (grouped handbook entry)
  const byCal = {};
  for (const g of guns) (byCal[g.cal] = byCal[g.cal] || []).push(g);
  const calLines = Object.keys(byCal).map((c) => `<strong>${calName[c]}: </strong>${join(byCal[c].map((g) => item(g.code, name(g.code))))}`);
  L['handbook-extra-firedby-ammo'] = calLines.join('<br>');
  const perTrader = {};
  for (const [c, v] of Object.entries(soldBy)) if (c.startsWith('ammo-')) for (const t of new Set(v)) (perTrader[t] = perTrader[t] || []).push(c);
  const tl = Object.entries(perTrader).map(([t, cs]) => `Sold by ${t}: ${join(cs.map((c) => item(c, name(c))))}.`);
  L['handbook-extra-soldby-ammo'] = (tl.length ? tl.join('<br>') + '<br>' : '') + 'Every round can be crafted from a casing ingot, a lead ingot and blasting powder, or reloaded from spent cases: see ' + page('modernarsenal-handloading', 'Handloading') + '.';
  for (const s of ammoStates) addSections('itemtypes/ammo.json', `/attributesByType/ammo-${s}`, [['handbook-extra-firedby-title', 'handbook-extra-firedby-ammo'], ['handbook-extra-soldby-title', 'handbook-extra-soldby-ammo']]);
  // kit, lens, bench
  L['handbook-extra-soldby-kit'] = 'Sold by ' + join([...new Set(soldBy['gunkit'] || [])]) + '. Use it at a ' + block('gunsmithbench-north', 'Gunsmith Bench') + ' to repair a gun, clear its wear and restore rusted guns.';
  addSections('itemtypes/gunkit.json', '/attributes', [['handbook-extra-soldby-title', 'handbook-extra-soldby-kit']]);
  L['handbook-extra-soldby-bench'] = 'Place it with a gun in your hand or open it to install attachments, repair, restore rusted guns and apply finishes. See ' + page('modernarsenal-bench', 'Gunsmith Bench and attachments') + '.';
  addSections('blocktypes/gunsmithbench.json', '/attributes', [['handbook-extra-use-title', 'handbook-extra-soldby-bench']]);
  // handloading items: where they come from / what they are for
  L['handbook-extra-use-casing'] = 'Recovered when you fire (server setting CasingRecovery) and found in ruin loot. Reload them with a ' + item('reloadingpress', 'Reloading Press') + ' and a ' + item('bulletmould', 'Bullet Mould') + ': see ' + page('modernarsenal-handloading', 'Handloading') + '.';
  for (const cal of HL.CASING_CALS) addSections('itemtypes/handloading/casing.json', '/attributesByType/casing-' + cal, [['handbook-extra-use-title', 'handbook-extra-use-casing']]);
  addSections('itemtypes/handloading/hull.json', '/attributes', [['handbook-extra-use-title', 'handbook-extra-use-casing']]);
  L['handbook-extra-use-reloading'] = 'Part of every reloading recipe. See ' + page('modernarsenal-handloading', 'Handloading') + '.';
  for (const c of ['primer', 'primingcompound', 'reloadingpress', 'bulletmould']) addSections(`itemtypes/handloading/${c}.json`, '/attributes', [['handbook-extra-use-title', 'handbook-extra-use-reloading']]);
  writeJ(path.join(MOD, 'patches', 'handbook-extra.json'), patches);

  writeJ(path.join(ROOT, 'docs', 'lang-keys-guide.json'), L);
  return { pages: pages.length, keys: Object.keys(L).length, patches: patches.length };
}
module.exports = { run };
if (require.main === module) {
  const r = run();
  console.log(`gen-guide: ${r.pages} guide pages, ${r.keys} lang keys, ${r.patches} extraSections patches`);
  if (!process.argv.includes('--no-merge')) require('child_process').execFileSync(process.execPath, [path.join(__dirname, 'merge-lang.js')], { stdio: 'inherit' });
}
