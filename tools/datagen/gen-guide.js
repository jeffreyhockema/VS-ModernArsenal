// Generates the player-facing guide (handbook), WS-A of the premium plan:
//   (the guide pages are joined from the texts by handbook-layout.js)
//   patches/handbook-extra.json                              handbook "extraSections" for guns, ammo, parts, kit, bench (as JSON patches,
//                                                             so no item JSON is rewritten and gen.js / art passes cannot clobber it)
//   docs/lang-keys-guide.json                                all guide + extraSections text (an OVERRIDE file of merge-lang.js; it also holds
//                                                             the unified "Modern Arsenal: ..." hotkey names and the numbered titles of the
//                                                             rusted / finishes / targets pages)
// Reads item JSON, patches/traders.json and lang/en.json, so the text never drifts from the data.
// Standalone:  node tools/datagen/gen-guide.js   (then node tools/datagen/merge-lang.js; it runs the merge itself unless --no-merge)
// gen.js calls run() as well. Writes only the files above.
const fs = require('fs'), path = require('path');
const HLD = require('./gen-handloading.js');   // 0.510: the ammunition chain numbers (dies, crude press, black powder, melting)
const BD0 = require('./ballistics-data.js');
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
const KEY = { reload: 'modernarsenal-reload', mode: 'modernarsenal-firemode', ammo: 'modernarsenal-ammotype', inspect: 'modernarsenal-inspect', menu: 'modernarsenal-testmenu',
  holster: 'modernarsenal-holster', bayonet: 'modernarsenal-bayonet' };   // v06-holster (HolsterClient.Hotkey), v06-bayonet (FirearmClient.HotkeyBayonet)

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
    return { id: o.code.replace(/^attachment-/, ''), code: o.code, slot: a.slot, compat: a.compatible || [], guns: a.compatibleGuns || [], excl: a.excludeGuns || [] };   // v06-bayonet / v06-launchers: compatibleGuns = only these guns (bayonets, the M203); 0.520: excludeGuns = not these (the laser: the 1920s-30s guns)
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
  const catName = { pistol: 'pistols', smg: 'submachine guns', rifle: 'assault rifles', battle: 'battle rifles', hunting: 'hunting rifles', shotgun: 'shotguns', sniper: 'sniper rifles', lmg: 'machine guns', launcher: 'launchers' };
  const slotName = { optic: 'Optic', muzzle: 'Muzzle', magazine: 'Magazine', underbarrel: 'Underbarrel', bayonet: 'Bayonet' };   // v06-bayonet
  const join = (a) => (a.length <= 1 ? a.join('') : a.slice(0, -1).join(', ') + ' and ' + a[a.length - 1]);
  const calName = { '556': '5.56x45', '9mm': '9mm', '45acp': '.45 ACP', '50ae': '.50 AE', '762x39': '7.62x39', '762x51': '7.62x51', '12ga': '12 gauge', '50bmg': '.50 BMG', rocket: 'PG-7V rocket', '40mm': '40x46mm',
    '22lr': '.22 LR', '3030': '.30-30', '3006': '.30-06', '357': '.357 Magnum', '303': '.303 British', '762x25': '7.62x25 Tokarev', '762x54r': '7.62x54mmR', '792x57': '7.92x57mm Mauser' };   // v06-launchers: 40mm; v06g-gunpack: the 1915+ calibers; 0.520: .303
  const typeTag = { ap: 'AP', hp: 'HP', inc: 'incendiary', slug: 'slug', sub: 'subsonic', m193: 'M193', match: 'match', plusp: '+P', buck4: '#4 buckshot', brass: 'brass-cased',
    tip: 'polymer-tip', '38spl': '.38 Special', bird: 'birdshot', bp: 'black powder' };   // v06g-gunpack; 0.510: black powder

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
    P('<strong>1. Buy one.</strong> Traders may stock them: the survival goods trader may sell an ', item('gun-m1911', 'M1911A1'), ' with 9mm, .45 and 12 gauge ammunition (and, for a hunter, a ', item('gun-marlin39a', 'Marlin 39A'), ' or a ', item('gun-win21', 'Winchester Model 21'), ' with .22 LR, .30-30, .30-06, .357 and birdshot); the treasure hunter may sell an ', item('gun-m9', 'M9'), ' and flashbangs; the commodities trader may sell ', item('gunkit', 'Gun Repair Kits'), ' and lenses. Each trader offers a random pick of its list, so check a few and come back later. This is the fastest start if you cannot smelt iron yet.' + BR +
      '<strong>2. Dig one up.</strong> Clay loot vessels in ruins now and then hold a rusted gun (usually with a few rounds of its caliber), old rounds and rusted parts; chests in underground ruins hold the odd handful of rounds, cases and primers. Restore them at a ', block('gunsmithbench-north', 'Gunsmith Bench'), ': see ', page('modernarsenal-rusted', 'Rusted guns'), '.' + BR +
      '<strong>3. Build one.</strong> Forge the metal parts on an anvil, craft stocks, grips and lenses, then lay the parts out like the gun in the crafting grid. The recipe is shown in the entry of every gun.') +
    H('Materials checklist') +
    P('Iron or steel ingots for barrels, receivers and firing mechanisms (steel for the heavy guns). The strongest automatic guns also take steel plates (two steel ingots each, smithed on the anvil): one for the M4A1, SCAR-H, BAR, Lewis gun, M249 and MP40, two for the AK-47, the Barrett, the PPSh-41 and the MG 42. Planks, leather and flax twine for stocks and grips. Clear quartz and glass for lenses. A saw and a hammer. Ammunition is never crafted ready-made: every round is a case, a primer, powder and a bullet put together in a press, so keep the spent brass your gun throws out. In the copper age a ', item('crudepress', 'Crude Reloading Press'), ', a ', item('bulletmould', 'Bullet Mould'), ', primers, lead bits and ', item('blackpowder', 'black powder'), ' (saltpeter, sulfur and charcoal) reload it five rounds at a time (ten for pistol calibers). In the iron age a smithed ', item('casedie-9mm', 'case die'), ' draws new cases from ', vanilla('ingot-brass', 'brass ingots'), ', the iron ', item('reloadingpress', 'Reloading Press'), ' reloads a full batch, and ', vanilla('blastingpowder', 'blasting powder'), ' gives full power. The rimfire .22 LR cannot be reloaded: new rounds come from the ', item('casedie-22lr', '.22 LR rimfire die'), '. See ', page('modernarsenal-handloading', 'Handloading'), '.') +
    H('Which tier?') +
    P('Iron tier: ', join(['m1911', 'tt33', 'r870', 'win21', 'marlin39a'].map((g) => item('gun-' + g, name('gun-' + g)))), ' (and, as a revolver, the S&W .357 Magnum). Every rifle and everything else, including the M9, MP5, UMP45 and AK-47, is steel tier, and iron-tier recipes also accept steel parts. Iron parts can also be smithed from a meteoric iron ingot: they count as iron parts, and a gun built only from meteoric metal parts shows a faint blue-grey sheen on its metal (looks only, no other difference).') +
    H('Where to read next') +
    P(page('modernarsenal-controls', 'Controls and HUD'), ', ', page('modernarsenal-ammo', 'Ammunition and armor'), ', ', page('modernarsenal-bench', 'Gunsmith Bench and attachments'), ', ', page('modernarsenal-wear', 'Wear, jams and repair'), '.'));

  // ---------------- 02 controls and HUD
  addPage('10-modernarsenal-controls.json', 'modernarsenal-controls', 'controls', T(2, 'Controls and HUD'),
    H('Controls') +
    P(hk('leftmouse'), ': fire (hold for full-auto).' + BR + hk('rightmouse'), ': aim down sights (hold, or toggle in the settings).' + BR +
      hk(KEY.reload), ': reload; clears a jam when the gun is jammed. Lever guns, the revolver, the Model 70 and the Winchester 21 load round by round (fire to close the action early); hold ', hk(KEY.reload), ' on an M1 Garand to eject a partly fired clip and load a full one (see ', page('modernarsenal-hunting', 'Hunting'), ').' + BR +   // v06g-mech
      hk(KEY.mode), ': switch fire mode (auto, burst, semi; with an M203 fitted to the M4A1 also GL: then ', hk(KEY.reload), ' loads the launcher, ', hk(KEY.ammo), ' picks its round and fire launches it; see ', page('modernarsenal-launchers', 'Grenade launchers'), ').' + BR +   // v06-launchers
      hk(KEY.ammo), ': select the next ammo type (applies on the next reload).' + BR +
      hk(KEY.inspect), ': inspect the weapon.' + BR +
      hk(KEY.holster), ': draw / stow, while you wear a Leather Rifle Sling or Leather Holster in a bag slot (also with no gun in hand): see ', page('modernarsenal-holster', 'Slings and holsters'), '.' + BR +   // v06-holster
      hk(KEY.bayonet), ': bayonet thrust, with a bayonet fitted to an AK-47, M4A1, Lee-Enfield or Kar98k: see ', page('modernarsenal-bayonet', 'Bayonets'), '.' + BR +   // v06-bayonet
      hk('modernarsenal-zeroup'), ' / ', hk('modernarsenal-zerodown'), ': zero an ACOG or a scope (100 to 600 m; the Barrett to 1000 m), or set the leaf sight of the M79 and of the M203 in GL mode (50 to 350 m in 25 m steps). Iron sights are zeroed at 100 m (pistols and shotguns 25 m), red dots at 50 m.' + BR +
      hk(KEY.menu), ': the test menu (only where the server allows it).' + BR +
      hk('sneak'), ' + ', hk('rightmouse'), ': use a block or entity while holding a gun.' + BR +
      hk('sneak'), ' + ', hk('ctrl'), ' + ', hk('rightmouse'), ': lean the gun against a wall or put it on the floor.' + BR +
      'Grenade: hold ', hk('rightmouse'), ' to pull the pin and cook the fuse, release to throw.' + BR +
      'M192 tripod: ', hk('rightmouse'), ' it with an M249 to mount the gun, ', hk('rightmouse'), ' it again to man it (then fire, aim and reload as usual); ', hk('sneak'), ' or a move key lets go; ', hk('sneak'), ' + ', hk('rightmouse'), ' with an empty hand takes the gun back, then folds the tripod. See ', page('modernarsenal-tripod', 'Tripod-mounted machine gun'), '.' + BR +   // v06-tripod
      'Crouch (', hk('sneak'), ') to steady your aim: less spread and sway while standing still, half the bonus while crouch-walking.' + BR +   // v06-smallwins
      'Bipods (M249, MG 42, BAR, Lewis gun): aim while standing still with the legs resting on a block edge in front of you, crouched behind a one-block wall or standing at a chest-high ledge; they fold out by themselves. See ', page('modernarsenal-heavy', 'Machine guns'), '.') +   // v052-heavy
    P('Every key can be rebound under Settings &gt; Controls: search for "Modern Arsenal". The keys only act while you hold a firearm (the draw / stow key while you wear a sling or holster), so they pass through to other mods the rest of the time. While a gun is held, ', hk('leftmouse'), ' never breaks blocks.') +
    H('The ammo display') +
    P('Shows the rounds in the gun and what you carry, the fire mode and the loaded ammo type, with almost no text: a red counter and a warning sign mean jammed or broken, a flashing red counter means empty, an orange counter means worn, and dots show the fire mode (1 semi, 3 burst, 5 auto). A bar shows reload and jam-clearing progress. The client setting HudTextFull brings back written messages.') +
    H('Your hands') +
    P('Custom first-person arms hold the gun, load it and work the bolt. By default they are blocky arms like the vanilla ones, showing your character\'s own skin and the clothes you wear; the shaped gloved arms with fingers, whose sleeves take the color of your clothes, are the other style. The world chooses the default (world setting First-person arms, see ', page('modernarsenal-world', 'World settings'), '); the setting FpArmsStyle (World default, Native or Gloved) lets you pick your own. Other players see you shoulder long guns with both hands. If you prefer the vanilla hands, turn on KeepFpHands in the settings.') +
    H('Settings') +
    P('Open the settings window with the chat command <strong>.maconfig</strong>, or from the Gunsmith Bench. It covers aiming sensitivity and toggle, view model bob and sway, hitmarkers and kill sounds, the HUD position and size, flash accessibility and the gore level. If the ConfigLib mod is installed the same options appear there. Camera recoil is controlled by the server and is deliberately not an option.') +
    P('More options: AdsZoomStrength and ScopeZoomAlways (how much aiming zooms), MuzzleFlashIntensity (0 turns the flash and its light off), WeaponVolume (all gun sounds) and DevTools (developer commands, not needed for play). New in 0.500.0-pre.2: CameraShakeIntensity (accessibility tab); EarRinging, EarRingingVolume, MuffleAudio and DistantGunshotSounds (see ', page('modernarsenal-hearing', 'Hearing and sound'), '); BodyHitSoundVolume, ImpactPuffs and SoftSmoke (see ', page('modernarsenal-feedback', 'Reading your shots'), '). <strong>.arsenal settings</strong> opens the same window; <strong>.arsenal tips status</strong>, <strong>reset</strong>, <strong>on</strong> or <strong>off</strong> controls the first-time hints.') +
    P('A key clash with another mod? Rebind either one in Settings &gt; Controls.'));

  // ---------------- 03 ammunition and armor
  const ammoLinks = ['9mm', '45acp', '50ae', '556', '762x39', '762x51', '12ga', '50bmg', 'rocket', '22lr', '3030', '3006', '357', '303', '762x25', '762x54r', '792x57'].map((c) => item('ammo-' + c, calName[c]));
  addPage('11-modernarsenal-ammo.json', 'modernarsenal-ammo', 'ammo', T(3, 'Ammunition and armor'),
    H('Calibers') +
    P('Every gun fires one caliber: ', join(ammoLinks), '. Check the caliber in the gun\'s tooltip. There is no recipe for a finished cartridge: every round is loaded from a case, a primer, powder and a bullet in a reloading press, with the real powder charge of each load (see ', page('modernarsenal-handloading', 'Handloading'), '). New cases are drawn from brass in a case die; the rimfire .22 LR and the steel-cased military 7.62x39 are made whole in their die. Rockets take iron, steel and four blasting powder; the 40 mm grenades have their own recipes.') +
    H('Ammo types') +
    P('Besides the standard round (FMJ; buckshot for the 12 gauge) some calibers have special rounds, loaded in the same cases with another bullet row in the press.' + BR +
      '<strong>AP</strong> (armor-piercing, a steel core from steel bits): penetrates armor better, a little less damage to flesh.' + BR +
      '<strong>HP</strong> (hollow point): about a quarter more damage to unarmored targets, much worse against armor, never passes through a second target.' + BR +
      '<strong>Incendiary</strong> (sulfur): a bit more damage and sets the target on fire. The 12 gauge version is dragon\'s breath.' + BR +
      '<strong>Slug</strong> (12 gauge, a solid lead slug): one projectile, high damage, long range, tight spread.' + BR +
      '<strong>Subsonic</strong> (9mm 147 gr): below the speed of sound, so almost silent from a suppressed gun, with less reach.' + BR +
      '<strong>M193</strong> (5.56, 55 gr): faster and flatter than the standard M855 but lighter.' + BR +
      '<strong>Match</strong> (5.56 77 gr OTM and 7.62x51 175 gr M118LR): high ballistic coefficient and a tighter spread for long range.' + BR +
      '<strong>+P</strong> (.45 ACP): an overpressure load with more velocity.' + BR +
      '<strong>#4 buck</strong> (12 gauge): more, smaller pellets than 00 buck, and a pattern about 15 % wider. Shotgun pellets scatter by the choke of the gun (SPAS-12: cylinder bore, about 1 inch of pattern per yard, 0.28 m wide at 10 m and 0.7 m at 25 m; Remington 870: modified choke, about 0.75 inch per yard); aiming error is separate, so a steady aim keeps the whole pattern on target. Slugs have no pattern.' + BR +
      '<strong>Brass-cased</strong> (7.62x39): the standard 7.62x39 is military steel-cased ammunition, which cannot be reloaded; this commercial brass-cased load can.' + BR +
      '<strong>Polymer tip</strong> (.30-30, copper): a pointed bullet that is safe in a tube magazine, flatter than the round-nose soft point and a bit harder hitting.' + BR +
      '<strong>.38 Special</strong> (.357 Magnum revolver): a milder, cheaper load that does about half the damage and leaves its own, shorter cases.' + BR +
      '<strong>Birdshot</strong> (12 gauge): hundreds of tiny #7.5 pellets, simulated as 24 representative pellets. It kills hares and birds out to about 25 m but only stings a deer.' + BR +
      '<strong>Black powder</strong> (every caliber that can be reloaded, and the .22 LR): the standard round loaded with ' + item('blackpowder', 'black powder') + ' instead of blasting powder. Pistol calibers are about ' + Math.round((1 - BD0.BP_VEL) * 100) + ' % slower (about 0.82 times the damage), rifle calibers ' + Math.round((1 - BD0.BP_VEL_RIFLE) * 100) + ' % slower (about 0.65 times the damage) and the 12 gauge ' + Math.round((1 - BD0.BP_VEL_SHOT) * 100) + ' % slower (about 0.81 times), with a little more drop, and every shot leaves a thick cloud of smoke. The powder of the copper age. The .22 LR is rimfire: its cases are recovered but can never be reloaded, only melted down to brass.') +
    H('Choosing a type') +
    P('Press ', hk(KEY.ammo), ' to select the next type you carry. It applies on the next reload; rounds already loaded keep their type, and reloading with another type returns them to your inventory. If the selected type runs out, an empty gun falls back to the next one you carry. The tag on the ammo display shows the loaded type.') +
    H('Armor') +
    P('Armor protects less the higher the <strong>tier</strong> of the round is above its own protection tier, and wears faster. Pistol and SMG rounds are tier 2, 5.56 and 7.62x39 tier 3, 7.62x51 tier 4, .50 BMG tier 5, buckshot tier 1. AP adds one or two tiers, HP removes one.') +
    P('Where to get it: traders may stock 9mm, .45 and 12 gauge rounds (and a little 9mm AP and HP, 9mm subsonic, .45 +P and #4 buck) and the hunting calibers .22 LR, .30-30, .30-06, .357 and birdshot. Everything else has to be loaded by hand. The tooltip of each round shows its load, muzzle velocity and energy, and what the type changes. Every load is modelled on a real cartridge: see ', page('modernarsenal-ballistics', 'Ballistics and loads'), ' for the numbers. Spent cases can be reloaded: see ', page('modernarsenal-handloading', 'Handloading'), '.'));

  // ---------------- 04 bench and attachments
  const attLines = atts.map((a) => {
    const cats = a.guns.length ? join(a.guns.map((g) => name('gun-' + g))) : a.compat.length ? join(a.compat.map((c) => catName[c] || c)) : 'every firearm with that slot';
    const not = a.excl.length ? ` (not the ${join(a.excl.map((g) => name('gun-' + g))).replace(/ and ([^,]*)$/, ' or $1')})` : '';   // 0.520: the laser
    return `${item(a.code, name(a.code))} (${slotName[a.slot] || a.slot}): ${cats}${not}.`;
  });
  addPage('12-modernarsenal-bench.json', 'modernarsenal-bench', 'bench', T(4, 'Gunsmith Bench and attachments'),
    H('The Gunsmith Bench') +
    P('Craft a ', block('gunsmithbench-north', 'Gunsmith Bench'), ' from five planks, two iron ingots and a hammer. Place it and use it with a gun in your hand, or open it and put the gun in the firearm slot. The bench shows the gun\'s stats before and after, and is where you install and remove attachments, repair with a ', item('gunkit', 'Gun Repair Kit'), ', restore ', page('modernarsenal-rusted', 'rusted guns'), ' and apply ', page('modernarsenal-showcase', 'finishes'), '. With a saw in your bags you can also cut a ', item('gun-win21', 'Winchester Model 21'), ' down to a ', item('gun-sawnoff', 'sawn-off shotgun'), ' here, for good. A Settings button opens the client settings.') +
    H('Attachments') +
    P('Put the attachment next to the gun and click the slot. Each gun only accepts the slots and categories that make sense for it. The size of the ', item('attachment-extmag', 'Extended Magazine'), ' depends on the gun: its tooltip lists them all. The sniper rifles have integral scopes, and the RPG-7 takes no attachments.') +
    P(attLines.join(BR)) +
    H('Slots per category') +
    P('Pistols: muzzle, magazine, underbarrel. SMGs, rifles and battle rifles: optic, muzzle, magazine, underbarrel. Shotguns: optic and underbarrel. Machine gun: optic and underbarrel. Snipers: muzzle and magazine.'));

  // ---------------- 05 wear, jams, repair
  addPage('13-modernarsenal-wear.json', 'modernarsenal-wear', 'wear', T(5, 'Wear, jams and repair'),
    H('Wear') +
    P('Guns lose durability with every shot and jam more often as they wear. Some designs are less reliable from the start: the AK-47 jams the most, and the Barrett, SPAS-12 and Desert Eagle are a little temperamental. The tooltip shows the condition and the reliability.') +
    H('Jams') +
    P('A jammed gun stops firing and the gun clicks dry, twitches, and the ammo counter turns red with a warning sign. Press ', hk(KEY.reload), ' to clear the jam; it takes a moment. Jamming can be switched off by the server.') +
    H('Repair') +
    P('A broken gun will not fire, but it is never destroyed. Put it on a ', block('gunsmithbench-north', 'Gunsmith Bench'), ' with a ', item('gunkit', 'Gun Repair Kit'), ' (flax twine, fat and an iron ingot; four uses) and press Repair: each repair takes one use, restores half of the durability and clears a jam, and the bench tells you what it did (for example +50%, 3 uses left). A restored rusted gun stays worn until you repair it fully once.') +
    H('Noise') +
    P('Gunshots attract hostile creatures. A ', item('attachment-suppressor', 'suppressor'), ' greatly reduces the noise; the louder the gun, the further it carries.'));

  // ---------------- 06 explosives
  addPage('14-modernarsenal-explosives.json', 'modernarsenal-explosives', 'explosives', T(6, 'Explosives'),
    H('Grenades') +
    P('The ', item('grenade-frag', 'M67 fragmentation grenade'), ' (3.5 second fuse) damages everything with line of sight to the blast. The ', item('grenade-flash', 'M84 flashbang'), ' (1.8 seconds) blinds and deafens players and stuns nearby creatures. Hold ', hk('rightmouse'), ' to pull the pin and cook the fuse, which a shrinking bar shows, and release to throw. Do not hold it too long.') +
    H('RPG-7') +
    P('The ', item('gun-rpg7', 'RPG-7'), ' fires a rocket with a direct hit plus a large blast. The rocket is ', item('ammo-rocket', 'ammunition'), ' made from iron, steel and four blasting powder, two rockets per craft.') +
    H('Blocks and claims') +
    P('Explosions damage creatures and players and, by default, break soft blocks by material: soil, gravel, sand, snow, wood, leaves and glass blow apart and throw chunks and dust, brick only at the core of an RPG blast, while stone, ore and metal stay intact. Containers, reinforced blocks and claimed land you cannot build in are never destroyed. Servers can switch this off or to every material (ExplosionBlockDamage). Bullets break glass unless the server turns that off.'));

  // ---------------- 07 gore
  addPage('15-modernarsenal-gore.json', 'modernarsenal-gore', 'gore', T(7, 'Gore and damage effects'),
    H('What it does') +
    P('Hits leave bullet holes in blocks and blood on creatures, the ground and, at close range, your own gun. Wounds stay on bodies and corpses and follow them as they move. Large calibers and explosions can sever heads and limbs from creatures, and a rocket can blow a body apart. Severed pieces and chunks can be harvested for what the animal would give. Players are never dismembered.') +
    H('Turning it down or off') +
    P('Every player decides what <strong>they</strong> see: GoreLevel in the settings (<strong>.maconfig</strong>) is 0 (off: no blood, wounds or severed parts), 1 (reduced) or 2 (full). More options: BloodOnGun, BulletHoles, ShowWoundsOnPlayers, the decal limit and lifetime and the draw distance. Bullet holes in blocks can stay on at level 0.') +
    P('Servers can switch the whole system off, cap the level every client may use, and turn wounds, dismemberment, gibbing and blood trails on or off separately. See ', page('modernarsenal-server', 'Server settings'), '. The client can only ever show less than the server allows.'));

  // ---------------- 11 server settings
  addPage('16-modernarsenal-server.json', 'modernarsenal-server', 'server', T(11, 'Server settings'),
    H('Where') +
    P('The server writes <strong>ModConfig/modernarsenal.json</strong> on first start and syncs it to every client. Missing options are added to existing files, keeping your values. Admins with the controlserver privilege apply edits without a restart with <strong>/arsenal reloadconfig</strong>.') +
    P('<strong>/arsenal status</strong> (any player) shows the version and the key settings; <strong>/arsenal config [key] [value]</strong> shows or changes one option and saves it; <strong>/arsenal loottest [count] [type]</strong> breaks real loot vessels and reports the rusted loot. The last two need the controlserver privilege.') +
    H('The options most servers touch') +
    P('GlobalDamageMult and PlayerDamageMult scale damage; HeadshotMult and EnableHeadshots the headshot bonus; PreciseHits (bullets must strike the creature model, headshots on its head) and HitForgiveness (how near a miss still hits, 0.08 blocks); EnableJamming and EnableDurability the wear system; NoiseAttractsMobs and NoiseRadiusMult how gunshots alert creatures; RecoilMult, SpreadMult and ReloadTimeMult handling; ExplosionBlockDamage (off, material or all), ExplosionProtectContainers, ExplosionBlockDropChance, ExplosionMaxBlocks and BulletsBreakGlass block damage; EnableAmmoTypes the special rounds; CasingRecovery (inventory, ground or off) and CasingRecoveryChance the spent cases for handloading; DisabledGuns removes guns by id (for example barrett or rpg7); RustedGunLoot and RustedGunLootMult the ruin loot (RuinAmmoLootMult only its rounds, cases and primers); GunOverrides per-gun stats; TestMenuMode who may open the test menu (Off, Creative or Always: the pre-release default lets every player with the gamemode privilege use it); and the Gore block for the damage visuals.') +
    P('BallisticsMode: <strong>realistic</strong> (default) simulates every bullet with its real muzzle velocity, drop, drag and time of flight, energy-based damage, penetration through soft blocks and ricochets off stone and metal; <strong>hitscan</strong> restores the old instant shots. BallisticWind (default on) lets the world wind drift bullets at long range.') +
    H('New in 0.500.0-pre.2') +   // v06 streams: one line per feature, each with its page
    P('<strong>Wildlife:</strong> NoiseScaresAnimals (prey flees from gunfire) and NearMissStartles (a bullet passing close startles a creature, even from a suppressed gun). <strong>Aim:</strong> CrouchSpreadMult (0.7: spread while crouched). <strong>Bosses:</strong> BossDamageMult (0.17: all Modern Arsenal damage to bosses is cut to about a sixth (a third of the earlier 0.5 default), so a boss takes a real fight and no storm boss dies to one sniper headshot; see ', page('modernarsenal-shotstokill', 'Shots to kill'), ').' + BR +
      '<strong>Hearing:</strong> EnclosedNoiseMult (1.4: gunshots in caves and rooms alert creatures further), DistantGunshots, DistantRangeMult (2.5) and SpeedOfSoundDelay (see ', page('modernarsenal-hearing', 'Hearing and sound'), ').' + BR +
      '<strong>Grenade launchers:</strong> the Launchers block: Enabled, DamageMult, BlockDamageRadiusMult, ArmingMinM and ArmingMaxM (fuze arming distance, 14 to 27 m); DisabledGuns also accepts m79 and m203 (see ', page('modernarsenal-launchers', 'Grenade launchers'), ').' + BR +   // v06-launchers
      '<strong>Tripod:</strong> the Tripod block: Enabled, SpreadMult (0.35) and RecoilMult (0.3) on the mount, TraverseDeg (25.3), ElevationDeg (17.4) and DepressionDeg (11.25), the real M192 limits (see ', page('modernarsenal-tripod', 'Tripod-mounted machine gun'), ').' + BR +   // v06-tripod
      '<strong>Bayonets:</strong> EnableBayonet, BayonetDamageMult, BayonetCooldownMult and BayonetWearMult (see ', page('modernarsenal-bayonet', 'Bayonets'), ').' + BR +
      '<strong>Slings and holsters:</strong> EnableHolster (the draw / stow key) and HolsterDrawTimeMult (time until a drawn gun can fire; see ', page('modernarsenal-holster', 'Slings and holsters'), ').' + BR +
      '<strong>Machine guns (0.520):</strong> EnableBipods, BipodRecoilMult (0.4), BipodSwayMult (0.3) and BipodSpreadMult (0.7) (see ', page('modernarsenal-heavy', 'Machine guns'), ').') +   // v052-heavy
    H('PvP tip') +
    P('Players have 15 HP, so snipers, close-range shotguns, the RPG and frag grenades kill in one hit by default. Try PlayerDamageMult 0.5 and a PlayerHeadshotMult below 1, or disable the guns you do not want.') +
    P('A gun in DisabledGuns cannot be fired, and it is also taken out of trader stock and of the rusted-gun loot at run time.', ' The world setting Gun era (Create World screen) caps the guns by year (see ', page('modernarsenal-era', 'Gun era limit'), '); the server option EraLimit overrides it (a year, 0 = follow the world setting, -1 = no limit) and applies after a restart.', ' The world setting Starter weapon picks the gun of the starting kit; StartingKit false turns the kit off and a StartingKitItems list replaces it (null, the default, follows the world setting; see ', page('modernarsenal-world', 'World settings'), ').'));   // v052-era; v053-worldopts

  // ---------------- 12 handloading (v0.4; 0.5: real powder charges, primer sizes, case wear; data: gen-handloading.js + ballistics-data.js)
  const HL = require('./gen-handloading.js');
  const BD = require('./ballistics-data.js');
  const SOLVER = require('./ballistics-solver.js');
  const casingLink = (cal) => item(HL.casingOf(cal), cal === '12ga' ? '12 gauge hulls' : (calName[cal] || HL.CAL_NAME[cal]) + ' cases');
  const calList = [...new Set(HL.RELOAD.map((r) => r.cal))];
  const caseKeys = [...new Set(HL.RELOAD.map((r) => r.ck || r.cal))];   // v06r-dataqol DATA-6: case families (.38 Special cases) as well as calibers
  const fmtGr = (g) => (Math.abs(g - Math.round(g)) < 0.05 ? String(Math.round(g)) : g.toFixed(1));
  const reloadLine = (r) => {
    const l = r.load;
    const bullet = [r.leadBits && `${r.leadBits} lead bits`, r.jacketBits && `${r.jacketBits} copper or brass bits`, r.coreBits && `${r.coreBits} steel bits`, r.sulfur && `${r.sulfur} sulfur`, r.wad && `${r.wad} flax fibers`].filter(Boolean).join(', ');
    return `<strong>${item(r.ammo, l.name)}</strong>: ${fmtGr(l.powder)} gr ${l.powderName} = ${r.powder} ${r.powderItem.name}, ${r.out} ${item(r.primer, HL.PRIMERS[r.primer].short + ' primers')}, ${bullet}`;
  };
  const wearRows = caseKeys.map((cal) => {
    const cc = BD.CASES[cal] || BD.CALIBERS[cal], m = cc.maxReloads, tl = HL.tierLengths(m), sp = cc.split;
    return `<strong>${HL.CAL_NAME[cal]}</strong>: about ${m} reloads; once-fired ${tl[0]}, worn ${tl[1]}, tired ${tl[2]}; ${sp.map((s) => Math.round(s * 100) + '%').join(' / ')} split at the press`;
  });
  const reloadSections = calList.map((cal) => {
    const rows = HL.RELOAD.filter((r) => r.cal === cal && r.tier === 1);
    return `<strong>${HL.CAL_NAME[cal]}</strong> (${rows[0].cases} ${casingLink(cal)} per batch)` + BR + rows.map(reloadLine).join(BR);
  });
  // 0.510: the ammunition chain (case dies, crude press, black powder, rimfire die, melting); numbers from gen-handloading.js
  const cp = HL.COMPONENTS.crudepress, bpw = HL.COMPONENTS.blackpowder;
  const dieLink = (k, t) => item('casedie-' + (k === '38spl' ? '357' : k), t || ((calName[k] || HL.CAL_NAME[k]) + ' case die'));
  const drawRows = HL.DRAW.map((d) => `${dieLink(d.key, (d.key === '38spl' ? '.357' : d.key === '12ga' ? '12 gauge hull' : (calName[d.key] || HL.CAL_NAME[d.key])) + ' die')}: ${d.brass === 'ingot-brass' ? (d.n > 1 ? d.n + ' brass ingots' : 'a brass ingot') : d.n + ' brass bits and ' + d.paper + ' parchment'} = ${d.out} ${d.key === '12ga' ? item('hull-12ga', 'hulls') : casingLink(d.key)} (about ${HL.CASE_GR[d.key]} grains of brass each)`);
  const meltRows = HL.MELT.map((m) => `${item(m.item, m.key === '22lr' ? 'spent .22 LR cases' : 'tired ' + (calName[m.key] || HL.CAL_NAME[m.key]) + ' cases')}: ${m.ratio} per ingot`);
  const crudeRow = (cal) => { const rs = HL.RELOAD_CRUDE.filter((r) => (r.ck || r.cal) === cal && r.type === (HL.RELOAD.find((x) => (x.ck || x.cal) === cal).type)); return `<strong>${HL.CAL_NAME[cal]}</strong>: ${rs.map((r) => r.cases).join(' / ')} cases for ${rs[0].out} rounds`; };
  const rim = HL.RIMFIRE.find((r) => r.type === 'fmj'), stl = HL.STEEL.find((r) => r.type === 'fmj');
  addPage('17-modernarsenal-handloading.json', 'modernarsenal-handloading', 'handloading', T(12, 'Handloading'),
    H('Making ammunition') +
    P('There is no recipe for a finished cartridge. Every round is put together from a case, a primer, powder and a bullet, so ammunition is scarce at first and gets easier as your metalwork improves. Every shot leaves an empty case behind, and a press loads it again; powder, lead, jacket metal and a primer are spent every time, so reloading is never free.' + BR +
      '<strong>Copper age:</strong> the ' + item('crudepress', 'Crude Reloading Press') + ', a ' + item('bulletmould', 'Bullet Mould') + ', primers, lead bits and ' + item('blackpowder', 'black powder') + ' reload the cases you recover, ' + cp.out + ' rounds at a time (' + cp.outPistol + ' for pistol calibers). Spent .22 LR and tired cases melt down to brass in a crucible.' + BR +
      '<strong>Bronze age:</strong> ' + vanilla('blastingpowder', 'blasting powder') + ' (bituminous coal) for full-power loads, and brass (copper and zinc) for new cases.' + BR +
      '<strong>Iron age:</strong> a smithed case die draws new cases from brass, the iron ' + item('reloadingpress', 'Reloading Press') + ' reloads a full batch, and the ' + dieLink('22lr', '.22 LR rimfire die') + ' makes new .22 LR rounds.') +
    H('Spent cases and wear') +
    P('Every gun except the RPG-7 ejects a case per shot: ', join(caseKeys.map(casingLink).concat([item('casing-22lr', '.22 LR cases')])), '. The server recovers most of them (by default 80%; the rest are lost or split). By default they go straight into your bags (topping up cases already in your bags or hotbar, but never filling an empty hotbar slot) and land on the ground next to you when there is no room. Servers can instead drop them on the ground next to you, or switch recovery off. Ruin loot vessels sometimes hold a handful of old brass, and traders buy spent cases for a little money.') +
    P('Cases wear. A case you recover, or a new one from a die, is <strong>once-fired</strong>; every reload and shot moves it, on average, towards <strong>worn</strong> and then <strong>tired</strong>, and a tired case is eventually scrap. Each tier is its own item, so cases of the same wear stack together. Reload recipes take cases of one tier and give rounds that remember it, so the case you recover from them is one tier older. The worse the case, the more of a batch splits at the press and is thrown away (the yield drops). Case life differs by caliber: pistol brass lasts about 10 reloads, rifle brass about 5, hardy .50 BMG brass 10, shotgun hulls only 4. Reloads per tier, then the share that splits at the press (once-fired / worn / tired):' + BR + wearRows.join(BR)) +
    H('New cases: the case dies') +
    P('Smith a case die on the anvil from an iron, meteoric iron or steel ingot (one die per caliber; the .357 die also draws the shorter .38 Special case). Put the die and brass in the grid: the die stays and wears by one point per batch (' + HL.COMPONENTS.casedie.durability + ' batches). The brass follows the real weight of each case, about ' + Math.round(HL.DRAW_EFF * 100) + ' % of the metal ends up in the cases, so rifle and .50 BMG brass is expensive:' + BR + drawRows.join(BR) + BR +
      'New cases are once-fired cases: load them with the recipes below.') +
    H('.22 LR (rimfire)') +
    P('The priming of a .22 LR is spun into the rim of a thin case, so a fired case can never be reloaded. The ' + dieLink('22lr', '.22 LR rimfire die') + ' makes whole new rounds: ' + rim.brassBits + ' brass bits, ' + rim.compound + ' ' + item('primingcompound', 'priming compound') + ', ' + rim.powder + ' powder, ' + rim.leadBits + ' lead bits and the mould give <strong>' + rim.out + ' rounds</strong>. The hollow point takes a copper bit for the plating, the subsonic round a little fat to lube its lead bullet, and black powder makes the black powder round. Spent .22 cases are still recovered: melt them down to brass.') +
    H('Steel-cased 7.62x39') +
    P('Military 7.62x39 ammunition is loaded in steel cases with Berdan primers: two flash holes and no removable primer, so the case cannot be depinned and reloaded. It leaves scrap, not a case. The 7.62x39 case die draws its steel case from an iron or steel ingot and loads the round in the same craft: ' + stl.out + ' rounds of ', item('ammo-762x39', 'M43 ball'), ' (or AP / API) per ingot with ' + stl.out + ' large rifle primers, ' + stl.powder + ' blasting powder, lead and jacket bits. The brass-cased, Boxer-primed ', item('ammo-762x39-brass', '7.62x39 FMJ'), ' and the hollow point can be reloaded.') +
    H('Tools') +
    P(item('crudepress', 'Crude Reloading Press'), ' (copper age): three copper or bronze ingots, a stick and three planks, no anvil work. It loads <strong>' + cp.out + ' rounds</strong> per craft (<strong>' + cp.outPistol + '</strong> for 9mm, .45 ACP, .50 AE, .357 and .38 Special), crushes about one case in ' + Math.round(1 / cp.crush) + ' on top of the normal splits (the recipe simply takes more cases: once-fired / worn / tired), and lasts about ' + cp.durability + ' crafts:' + BR + calList.map((c) => crudeRow(c)).join(BR) + BR +
      item('reloadingpress', 'Reloading Press'), ' (iron age): three iron (or steel) ingots, a firing mechanism and three planks; a full batch per craft (' + HL.COMPONENTS.reloadingpress.durability + ' crafts). ', item('bulletmould', 'Bullet Mould'), ': two copper, brass or iron ingots and two sticks. All of them are tools: every recipe wears them by one point, and they stay in the grid.') +
    H('Primers') +
    P(item('primingcompound', 'Priming compound'), ': cinnabar ore, saltpeter and sulfur powder make ', String(HL.COMPONENTS.primingcompound.yield), '. Without cinnabar, two saltpeter, two sulfur powder and charcoal make ', String(HL.COMPONENTS.primingcompound.altYield), '. A primer is a metal cup charged with the compound. There are six sizes, each for its own cases (as in real life, they are not interchangeable):' + BR +
      Object.entries(HL.PRIMERS).map(([code, p]) => `${item(code, p.name)}: ${p.yield} from ${p.pattern.split(',')[0].split('').filter((c) => c === 'B').length > 1 ? 'two bits' : 'one bit'} (${p.bit.length === 1 ? 'brass' : 'copper or brass'}) and compound. ${HL.PRIMER_WHY[code]}`).join(BR)) +
    H('Powder: blasting powder and black powder') +
    P('Every load uses its real powder charge from reloading manuals, in grains. One ', vanilla('blastingpowder', 'blasting powder'), ' stands for <strong>' + BD.GR_PER_POWDER + ' grains</strong> (6.5 g); a batch needs its total charge, rounded to whole units. That is why a .50 BMG round (about 225 grains) takes about fifty times the powder of a 9mm round (about 4 grains). Bullets are cast and swaged from metal bits: one bit stands for <strong>' + BD.BIT_GR + ' grains</strong> of metal (a chisel splits an ingot into 20), so lead follows the bullet weight, jackets need copper or brass bits, and AP cores need steel bits.' + BR +
      item('blackpowder', 'Black powder') + ': ' + bpw.saltpeter + ' saltpeter, ' + bpw.sulfur + ' sulfur powder and ' + bpw.charcoal + ' charcoal make ' + bpw.yield + ', with no coal needed. It takes the place of blasting powder one for one and makes the black powder round of the caliber: pistol calibers about ' + Math.round((1 - BD.BP_VEL) * 100) + ' % slower (about 0.82 times the damage of the standard round), rifle calibers ' + Math.round((1 - BD.BP_VEL_RIFLE) * 100) + ' % slower (about 0.65 times), 12 gauge ' + Math.round((1 - BD.BP_VEL_SHOT) * 100) + ' % slower, and a thick cloud of smoke at every shot. Blasting powder stays the full-power powder.' + BR +
      'The powder charges are typical mid-range figures from published manuals for the named powder; in the game they are a measure of cost, not load advice.') +
    H('Melting brass') +
    P('Tired cases and spent .22 LR cases melt down to brass in a crucible (brass melts at 920 °C: a charcoal fire is hot enough). You never get back more brass than drawing the cases cost: about ' + Math.round(HL.MELT_EFF * 100) + ' % of the metal in the cases comes back, and a die only puts about ' + Math.round(HL.DRAW_EFF * 100) + ' % of an ingot into its cases. Cases per ingot of brass (mix them with brass bits or nuggets to fill the mould):' + BR + meltRows.join(BR)) +
    H('Recipes') +
    P('Layout: the cases, primers and the press (top row), powder, lead bits and the mould (middle row), and the bullet row (jacket, core, wad or sulfur) at the bottom; the bullet row differs per load, and black powder rounds have black powder in the powder cell. The figures below are for once-fired cases in the iron press; worn and tired cases give fewer rounds, and the crude press always gives ' + cp.out + ' (' + cp.outPistol + ' for pistol calibers):' + BR + BR + reloadSections.join(BR + BR)));

  // ---------------- 13 ballistics and loads (0.5; numbers: ballistics-solver.js with the ballistics-data.js loads)
  const dropTxt = (cm) => (Math.abs(cm) >= 100 ? (cm / 100).toFixed(1) + ' m' : Math.round(cm) + ' cm');
  const loadRows = (cal) => BD.LOADS.filter((l) => l.cal === cal).map((l) => {
    const d = BD.derive(l);
    const r = SOLVER.fly({ bc: d.bc, model: d.dragModel, v0: d.refVelocity, ranges: [100, 200, 300] });
    const shot = l.pellets > 1 ? `${l.pellets} pellets of ${d.pelletGr} gr` : '';
    const bcTxt = l.pellets > 1 ? `pellet BC ${d.bc.toFixed(3)} G1` : `BC ${d.bc.toFixed(3)} ${d.dragModel}`;
    const wt = l.pellets > 1 ? `${fmtGr(l.bulletGr)} gr total (${shot})` : `${fmtGr(l.bulletGr)} gr`;
    return `<strong>${item(l.code, l.name)}</strong>: ${wt}, ${Math.round(d.refVelocity)} m/s, ${Math.round(BD.energyJ(l))} J, ${bcTxt}; drop ${r.map((s) => dropTxt(s.drop * 100)).join(' / ')}` + (l.note ? ` (${l.note})` : '');
  });
  // v06r-gorebal BAL-4: the page lists every caliber that has loads (the .22 LR has none to reload), then the 40 mm M576 pellet load
  const ballCals = [...calList, ...[...new Set(BD.LOADS.map((l) => l.cal))].filter((c) => !calList.includes(c))];
  const load40 = (() => { try { return Object.entries(JSON.parse(fs.readFileSync(path.join(__dirname, '..', '..', 'ModernArsenal', 'assets', 'modernarsenal', 'config', 'ballistics', 'loads-40mm.json'), 'utf8')).loads); } catch { return []; } })();
  const load40Rows = load40.map(([code, l]) => {
    const r = SOLVER.fly({ bc: l.pelletBc || l.bc, model: l.pelletDragModel || l.dragModel, v0: l.refVelocity, ranges: [100, 200, 300] });
    const j = 0.5 * BD.kg(l.bulletGr) * l.refVelocity * l.refVelocity;
    return `<strong>${item(code, l.name)}</strong>: ${fmtGr(l.bulletGr)} gr total (${l.pellets} pellets of ${l.pelletGr} gr), ${Math.round(l.refVelocity)} m/s, ${Math.round(j)} J, pellet BC ${(l.pelletBc || l.bc).toFixed(3)} G1; drop ${r.map((s) => dropTxt(s.drop * 100)).join(' / ')} (buckshot is always aimed for 25 m, not the leaf range)`;
  });
  addPage('18-modernarsenal-ballistics.json', 'modernarsenal-ballistics', 'ballistics', T(13, 'Ballistics and loads'),
    H('Real loads') +
    P('Every round is modelled on a real cartridge: the real bullet weight, muzzle velocity, ballistic coefficient (BC) and powder charge. The tables below list the load, its bullet weight in grains, the muzzle velocity from the test barrel, the muzzle energy, the drag model and BC, and the bullet <strong>drop below the line of the bore</strong> at 100 / 200 / 300 m, computed with the same point-mass physics as the game (sea-level air, no wind). A gun with a shorter or longer barrel than the test barrel shoots slower or faster.') +
    P('The BC says how well a bullet keeps its speed against air drag (higher is better). Two drag shapes are used: G1 (flat-base) and G7 (boat-tail, long-range bullets). Calibers: ' + join(ballCals.map((c) => calName[c]).concat(load40.length ? [calName['40mm'] + ' (M576 buckshot)'] : [])) + '.') +
    ballCals.map((cal) => `<strong>${BD.CALIBERS[cal].name}</strong> (test barrel ${BD.derive(BD.LOADS.find((l) => l.cal === cal)).refBarrelMm} mm)` + BR + loadRows(cal).join(BR) + BR + BR).join('') +
    (load40Rows.length ? `<strong>${calName['40mm']}</strong> (M79 and M203, test barrel ${load40[0][1].refBarrelMm} mm)` + BR + load40Rows.join(BR) + BR + BR : '') +
    H('Sources and stand-ins') +
    P('Weights and velocities come from manufacturer data (Federal, Hornady, Sierra, Barrett, Lake City), military data (TM 43-0001-27 and public reference data) and published reloading manuals. Loads marked stand-in have no real counterpart (for example a 5.56 incendiary, or the dragon’s breath shell) and are modelled on the nearest real round. Some ballistic coefficients are estimates. The full list, with a source per load, is the file config/ballistics/loads.json of the mod.') +
    P('Reloading these loads yourself: see ', page('modernarsenal-handloading', 'Handloading'), '. The ammunition types and armor tiers are explained on ', page('modernarsenal-ammo', 'Ammunition and armor'), '.'));

  // ---------------- 24 world settings (v053-worldopts: the Modern Arsenal tab of the Create World screen; data: config/starterweapons.json, eras.json, gun JSON)
  {
    const SW = readJ(path.join(MOD, 'config', 'starterweapons.json'));
    const ERA = readJ(path.join(MOD, 'config', 'eras.json'));
    const pool = SW.poolRounds * SW.poolDamagePerShot;
    const gunOf = (id) => { const f = path.join(MOD, 'itemtypes', 'gun', id + '.json'); return fs.existsSync(f) ? readJ(f).attributes.firearm : null; };
    const loose = (fa) => Math.max(1, Math.min(1000, Math.round(pool / (fa.damage * Math.max(1, fa.pellets || 1)))));   // = StarterWeapons.LooseRounds (C# rounds half away from zero; no .5 case here)
    const calText = (c) => (calName[c] || c) + (c === '12ga' ? ' shells' : '');
    const gn = (id) => name('gun-' + id).replace(/&/g, '&amp;');   // plain text only: VTML link text shows &amp; literally (seen in game), so item() links get the raw name
    const rows = SW.weapons.filter((id) => gunOf(id)).map((id) => {
      const fa = gunOf(id);
      return `<strong>${item('gun-' + id, name('gun-' + id))}</strong>${id === SW.default ? ' (default)' : ''}: ${fa.magSize} loaded + ${loose(fa)} ${calText(fa.caliber)}`;
    });
    rows.push('<strong>None</strong>: no gun.');
    const fb = ERA.starterFallback.filter((id) => gunOf(id));
    const fbNames = join(fb.map((id) => gn(id)));
    const first = fb[0], firstFa = gunOf(first);
    const lateAt1945 = SW.weapons.filter((id) => ERA.guns[id] && ERA.guns[id].year > 1945).map((id) => gn(id));
    addPage('32-modernarsenal-world.json', 'modernarsenal-world', 'world', T(24, 'World settings'),
      // v0.600 fix pass: a title and a short player summary first; the config keys and commands moved to "For server admins" at the end
      H('World settings') + '<i>Three choices made when the world is created.</i>' + BR + BR +
      P('On the Create World screen, open Customize and the <strong>Modern Arsenal</strong> tab. <strong>Gun era</strong> caps the guns by the year they came out, <strong>Starter weapon</strong> picks the gun every new player starts with, and <strong>First-person arms</strong> sets the look of the arms that hold your gun.') +
      H('Starter weapon') +
      P('Every player gets a starting kit once, the first time they join as a survival player: the chosen gun at half durability with a full magazine, plus loose rounds. The loose rounds of every choice are worth the same damage as the default kit\'s ' + SW.poolRounds + ' .22 LR rounds.' + BR + rows.join(BR)) +
      P('A starter weapon that came out after the world\'s gun era is swapped for the first allowed gun of ' + fbNames + ', with rounds worth the same damage. Up to 1918 that is the ' + gn(first) + ' with ' + firstFa.magSize + ' + ' + loose(firstFa) + ' ' + calText(firstFa.caliber) + (lateAt1945.length ? '; up to 1945 the ' + join(lateAt1945) + ' become' + (lateAt1945.length === 1 ? 's' : '') + ' the ' + gn(first) : '') + '.') +
      H('First-person arms') +
      P('<strong>Native</strong> (the default): Vintage Story\'s blocky arms in your character\'s own skin and clothes. <strong>Gloved</strong>: shaped arms with fingers in field gloves. Each player can still pick their own look with FpArmsStyle in <strong>.maconfig</strong>; World default (the default) follows this setting. KeepFpHands shows the vanilla hands instead of either.') +
      H('Gun era') +
      P('Caps the guns by the year they came out: see ', page('modernarsenal-era', 'Gun era limit'), '.') +
      H('For server admins') +
      P('On a running world an admin can change the three settings with <strong>/worldconfig</strong> maEraLimit, maStarterWeapon and maFpArms. The gun era applies after a restart, the starter weapon to players who have not had their kit yet, the arms when a player joins or after <strong>/arsenal reloadconfig</strong>.') +
      P('Loose rounds of a kit = ' + Math.round(pool) + ' damage (' + SW.poolRounds + ' x ' + SW.poolDamagePerShot + ') / the damage of one round, a shotgun shell counting all its pellets; the full magazine comes on top. The server option StartingKit false gives no kit at all. StartingKitItems empty (null, the default) follows the world setting; a list of items gives exactly that list instead (a gun past the era limit is still swapped, its rounds scaled the same way). Configs from before 0.600.0-pre.1 that still held the old default list follow the world setting, and so do player settings that held the old default arms, Native. <strong>/arsenal status</strong> shows the kit this world gives; <strong>/arsenal startkit give|reset</strong> hands it out again.'));
  }

  // ---------------- retitled pages owned by other generators (numbering only)
  L['handbook-rusted-title'] = T(8, 'Rusted guns');
  L['handbook-showcase-title'] = T(9, 'Finishes and gun racks');
  L['handbook-targets-title'] = T(10, 'Targets');
  // v0.6 pages (titles numbered in file order, no gaps; file 22 is unused since the sentry stream was dropped)
  L['handbook-holster-title'] = T(14, 'Slings and holsters');      // 20-modernarsenal-holster.json (gen-v06-holster.js)
  L['handbook-launchers-title'] = T(15, 'Grenade launchers');    // 21-modernarsenal-launchers.json (gen-v06-launchers.js)
  L['handbook-tripod-title'] = T(16, 'Tripod-mounted machine gun');   // 23-modernarsenal-tripod.json (gen-v06-tripod.js)
  L['handbook-bayonet-title'] = T(17, 'Bayonets');                 // 24-modernarsenal-bayonet.json (gen-v06-bayonet.js)
  L['handbook-feedback-title'] = T(18, 'Reading your shots');      // 25-modernarsenal-feedback.json (gen-v06-feedback.js)
  L['handbook-hearing-title'] = T(19, 'Hearing and sound');       // 26-modernarsenal-hearing.json (gen-v06-audio.js)
  L['handbook-shotstokill-title'] = T(20, 'Shots to kill');       // 27-modernarsenal-shotstokill.json (gen-v06-smallwins.js)
  L['handbook-hunting-title'] = T(21, 'Hunting');   // 28-modernarsenal-hunting.json (gen-v06g-guide.js, v06g gun pack)

  // ---------------- hotkey names under one prefix
  L['hotkey-reload'] = 'Modern Arsenal: reload / clear jam';
  L['hotkey-firemode'] = 'Modern Arsenal: switch fire mode';
  L['hotkey-ammotype'] = 'Modern Arsenal: cycle ammo type';
  L['hotkey-inspect'] = 'Modern Arsenal: inspect weapon';
  L['hotkey-testmenu'] = 'Modern Arsenal: test menu (testers)';

  // ---------------- write pages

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
  // v0.700: the Simple Ammo section (its texts: gen-simpleammo.js) belongs in this file. It was a patch file of its own that added to the sections made here,
  // but the game applies patch files in the order the disk lists them: by name on Windows, any order on Linux, and there every one of those patches failed.
  const simpleCals = new Set(Object.values(readJ(path.join(MOD, 'config', 'simpleammo.json')).classes).flatMap((c) => c.calibers));
  const addGunSections = (g, sections) => addSections(`itemtypes/gun/${g.id}.json`, '/attributes',
    simpleCals.has(g.cal) ? sections.concat([['handbook-extra-simpleammo-title', `handbook-extra-simpleammo-${g.id}`]]) : sections);
  for (const g of guns) {
    const calStates = ammoStates.filter((s) => baseCal(s) === g.cal);
    if (g.cal === '40mm') calStates.push('40mm', '40mm-buck4');   // v06-launchers: the 40 mm rounds are their own items (itemtypes/launcher/)
    const parts = calStates.map((s) => { const t = s.split('-')[1]; return item('ammo-' + s, t ? `${calName[g.cal]} ${typeTag[t]}` : (g.cal === '12ga' ? '12 gauge buckshot' : g.cal === 'rocket' ? 'PG-7V rocket' : g.cal === '40mm' ? '40x46mm HE' : calName[g.cal] + ' rounds')); });
    L[`handbook-extra-ammo-${g.id}`] = `Fires ${join(parts)}. ${g.cal === 'rocket' ? '' : 'Press the ammo type key to choose between the rounds you carry.'}`.trim();
    const sections = [['handbook-extra-ammo-title', `handbook-extra-ammo-${g.id}`]];
    // slots
    const lines = [];
    for (const slot of ['optic', 'muzzle', 'magazine', 'underbarrel', 'bayonet']) {
      if (!g.slots.includes(slot)) continue;
      const fit = atts.filter((a) => a.slot === slot && (!a.compat.length || a.compat.includes(g.cat)) && (!a.guns.length || a.guns.includes(g.id)) && !a.excl.includes(g.id));
      if (fit.length) lines.push(`<strong>${slotName[slot]}: </strong>${join(fit.map((a) => item(a.code, name(a.code))))}`);
    }
    if (g.integral) lines.push('Integral scope.');
    if (g.id === 'rpg7' || !g.slots.length) lines.push('Takes no attachments.');
    // 0.520 (translation review): a gun with no slot content says only that ("Takes no attachments. Install them at..." contradicted itself)
    const fits = lines.some((l) => l.startsWith('<strong>'));
    L[`handbook-extra-slots-${g.id}`] = lines.join('<br>') + (fits ? '<br>Install them at a ' + block('gunsmithbench-north', 'Gunsmith Bench') + '.' : '');
    sections.push(['handbook-extra-slots-title', `handbook-extra-slots-${g.id}`]);
    if (g.id === 'sawnoff') {   // v0.700: cut down at the bench, never found
      L['handbook-extra-source-sawnoff'] = `Put a ${item('gun-win21', 'Winchester Model 21')} on a ${block('gunsmithbench-north', 'Gunsmith Bench')} without attachments, carry a saw (hotbar or bags) and press Saw off barrels twice. The cut costs the saw some wear and cannot be undone. The gun keeps its condition and the shells in it.`;
      sections.push(['handbook-extra-source-title', 'handbook-extra-source-sawnoff']);
      addGunSections(g, sections);
      continue;
    }
    if (g.id === 'win21') {
      L['handbook-extra-use-win21'] = `With a saw in your hotbar or bags you can cut it down to a ${item('gun-sawnoff', 'Sawn-Off Winchester 21')} at a ${block('gunsmithbench-north', 'Gunsmith Bench')}. There is no way back.`;
      sections.push(['handbook-extra-use-title', 'handbook-extra-use-win21']);
    }
    L[`handbook-extra-rusted-${g.id}`] = `A ${item('rustedgun-' + g.id, 'rusted ' + name(g.code))} can turn up in ruin loot vessels. Restore it at a ${block('gunsmithbench-north', 'Gunsmith Bench')}.`;
    sections.push(['handbook-extra-rusted-title', `handbook-extra-rusted-${g.id}`]);
    const sb = sellers(g.code);
    if (sb) { L[`handbook-extra-soldby-${g.id}`] = sb; sections.push(['handbook-extra-soldby-title', `handbook-extra-soldby-${g.id}`]); }
    addGunSections(g, sections);
  }
  // rusted guns
  for (const g of guns) {
    if (g.id === 'sawnoff') continue;   // v0.700: no rusted version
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
  L['handbook-extra-soldby-ammo'] = (tl.length ? tl.join('<br>') + '<br>' : '') + 'There is no recipe for a finished round: load it from a case, a primer, powder and a bullet in a reloading press (new cases come from a case die and brass; the .22 LR and the steel-cased 7.62x39 from their die): see ' + page('modernarsenal-handloading', 'Handloading') + '.';
  for (const s of ammoStates) addSections('itemtypes/ammo.json', `/attributesByType/ammo-${s}`, [['handbook-extra-firedby-title', 'handbook-extra-firedby-ammo'], ['handbook-extra-soldby-title', 'handbook-extra-soldby-ammo']]);
  // kit, lens, bench
  L['handbook-extra-soldby-kit'] = 'Sold by ' + join([...new Set(soldBy['gunkit'] || [])]) + '. Use it at a ' + block('gunsmithbench-north', 'Gunsmith Bench') + ' to repair a gun, clear its wear and restore rusted guns.';
  addSections('itemtypes/gunkit.json', '/attributes', [['handbook-extra-soldby-title', 'handbook-extra-soldby-kit']]);
  L['handbook-extra-soldby-bench'] = 'Place it with a gun in your hand or open it to install attachments, repair, restore rusted guns and apply finishes. See ' + page('modernarsenal-bench', 'Gunsmith Bench and attachments') + '.';
  addSections('blocktypes/gunsmithbench.json', '/attributes', [['handbook-extra-use-title', 'handbook-extra-soldby-bench']]);
  // handloading items: where they come from / what they are for
  L['handbook-extra-use-casing'] = 'Recovered when you fire (server setting CasingRecovery), drawn new from brass with a case die and found in ruin loot. Reload them with a ' + item('reloadingpress', 'Reloading Press') + ' or a ' + item('crudepress', 'Crude Reloading Press') + ' and a ' + item('bulletmould', 'Bullet Mould') + '; tired cases melt down to brass: see ' + page('modernarsenal-handloading', 'Handloading') + '.';
  for (const cal of HL.CASING_CALS) for (const T2 of HL.TIERS) addSections('itemtypes/handloading/casing.json', '/attributesByType/casing-' + cal + T2.suffix, [['handbook-extra-use-title', 'handbook-extra-use-casing']]);
  // 0.510: the .22 LR case, the dies, the crude press, black powder
  L['handbook-extra-use-casing22'] = 'Recovered when you fire a .22 LR (server setting CasingRecovery). Rimfire: it can never be reloaded. Melt it down to brass in a crucible; new .22 LR rounds come from the ' + item('casedie-22lr', '.22 LR rimfire die') + '. See ' + page('modernarsenal-handloading', 'Handloading') + '.';
  addSections('itemtypes/handloading/casing.json', '/attributesByType/casing-22lr', [['handbook-extra-use-title', 'handbook-extra-use-casing22']]);
  L['handbook-extra-use-casedie'] = 'Smithed on the anvil from an iron or steel ingot. In the crafting grid with brass it draws new cases (the .22 LR die makes whole rounds, the 7.62x39 die also steel-cased rounds from an iron ingot). See ' + page('modernarsenal-handloading', 'Handloading') + '.';
  addSections('itemtypes/handloading/casedie.json', '/attributes', [['handbook-extra-use-title', 'handbook-extra-use-casedie']]);
  L['handbook-extra-use-blackpowder'] = 'Replaces blasting powder in every reloading recipe and in new .22 LR rounds: the black powder round of the caliber is slower, weaker and smoky. See ' + page('modernarsenal-handloading', 'Handloading') + '.';
  addSections('itemtypes/handloading/blackpowder.json', '/attributes', [['handbook-extra-use-title', 'handbook-extra-use-blackpowder']]);
  for (const T2 of HL.TIERS) addSections('itemtypes/handloading/hull.json', '/attributesByType/hull-12ga' + T2.suffix, [['handbook-extra-use-title', 'handbook-extra-use-casing']]);
  L['handbook-extra-use-reloading'] = 'Part of every reloading recipe. See ' + page('modernarsenal-handloading', 'Handloading') + '.';
  for (const c of ['primingcompound', 'reloadingpress', 'crudepress', 'bulletmould'].concat(Object.keys(HL.PRIMERS))) addSections(`itemtypes/handloading/${c}.json`, '/attributes', [['handbook-extra-use-title', 'handbook-extra-use-reloading']]);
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
