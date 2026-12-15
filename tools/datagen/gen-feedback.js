// Generates (1) assets/modernarsenal/config/configlib-patches.json (optional ConfigLib integration for the client config
// ModConfig/modernarsenal-client.json, see src/Config/ClientConfig.cs) and (2) docs/lang-keys-feedback.json (labels for the
// settings, used by ConfigLib AND the built-in .maconfig dialog, plus the HUD / help / feedback strings).
// Run: node tools/datagen/gen-feedback.js, then node tools/datagen/gen.js (merges the lang keys into en.json).
'use strict';
const fs = require('fs'), path = require('path');
const ROOT = path.resolve(__dirname, '..', '..');

// [code, type, default, min, max, step, label, comment, values?]  (values: a 'string' setting chosen from a list; each value gets
// a label key cfg-<code>-<value>)
const S = [
  ['sep:Aiming', 'Aiming'],
  ['AdsToggle', 'boolean', false, 0, 0, 0, 'Toggle aim (instead of hold)', 'Press the right mouse button once to aim and again to stop.'],
  ['AdsSensitivityMult', 'float', 1.0, 0.2, 3.0, 0.05, 'Aim sensitivity multiplier', 'Mouse sensitivity while aiming down sights, as a multiple of the normal value.'],
  ['AdsSensitivityExponent', 'float', 1.0, 0.0, 1.5, 0.05, 'Aim sensitivity zoom scaling', '1 = sensitivity drops in proportion to the zoom, 0 = same turn speed at any zoom.'],
  ['AdsZoomStrength', 'float', 1.0, 0.0, 1.0, 0.05, 'Aim zoom strength', 'How much the field of view narrows when aiming down sights. 0 = no zoom, 1 = full magnification. Applies to iron sights, red dots and optics.'],
  ['ScopeZoomAlways', 'boolean', true, 0, 0, 0, 'Scopes always zoom fully', 'Guns with a real scope (scope overlay) keep their full zoom even when the aim zoom strength is lowered. Turn off to make scopes follow the strength too (they keep at least 1.25x).'],
  ['ScopeBoltCycleOffScope', 'boolean', true, 0, 0, 0, 'Come off the scope to work the bolt', 'After a shot with a full-screen scope (M40A3, a scoped hunting rifle) the view comes off the scope while the bolt or lever is worked, so you see the animation, then settles back into the scope while you keep aiming. Off: the scope stays up and hides the cycle.'],
  ['sep:Effects', 'Effects and audio'],
  ['MuzzleFlashIntensity', 'float', 1.0, 0.0, 1.0, 0.05, 'Muzzle flash intensity', 'Size and brightness of the muzzle flash and its dynamic light. 0 turns both off (for photosensitive players).'],
  ['WeaponVolume', 'float', 1.0, 0.0, 1.0, 0.05, 'Weapon volume', 'Volume of all Modern Arsenal gun sounds: your shots, the shots of other players, reloads and hit ticks.'],
  ['GunshotVolume', 'float', 1.0, 0.0, 1.0, 0.05, 'Gunshot volume', 'Volume of gunshots and explosions only (yours and those of other players, near and distant, grenades and rockets), on top of the weapon volume. Turn it down if shots are too loud for you; reloads keep their level.'],   // v051-loud
  ['sep:ViewModel', 'First-person gun'],
  ['ViewModelBob', 'float', 1.0, 0.0, 1.0, 0.05, 'Gun walk bob', '0 turns the walking bob of the first-person gun off.'],
  ['ViewModelSway', 'float', 1.0, 0.0, 1.0, 0.05, 'Gun sway', 'Mouse-look sway and breathing of the first-person gun. 0 = off.'],
  ['ViewModelFov', 'float', 0.0, 0.0, 90.0, 1.0, 'Gun field of view (0 = default)', 'Field of view used to draw the first-person gun: 0 (use the default) or 30 to 90. Larger makes the gun look smaller.'],
  ['FpArmsStyle', 'string', 'world', 0, 0, 0, 'First-person arms', 'How your arms look while you hold a gun or a grenade. World default: what the world setting First-person arms says (native unless the world was made with gloved arms). Native: blocky arms like the vanilla ones, showing your character\'s own skin and the clothes you wear. Gloved: the shaped arms with fingers in field gloves and sleeves tinted after your clothes.', ['world', 'native', 'gloved']],   // v052-nativearms; v053-worldopts: world (default)
  ['KeepFpHands', 'boolean', false, 0, 0, 0, 'Keep vanilla hands', 'Keep the vanilla first-person hands and off-hand items visible while holding a gun (they do not follow the gun).'],
  ['sep:Hits', 'Hit feedback'],
  ['HitmarkerEnabled', 'boolean', true, 0, 0, 0, 'Hitmarker', 'Show a marker at the crosshair when you hit something.'],
  ['HitmarkerVolume', 'float', 0.6, 0.0, 1.0, 0.05, 'Hitmarker volume', 'Volume of the hit tick.'],
  ['HitmarkerScale', 'float', 1.0, 0.5, 3.0, 0.1, 'Hitmarker size', 'Size of the hit, headshot and kill markers.'],
  ['KillSoundEnabled', 'boolean', true, 0, 0, 0, 'Kill sound', 'Play a sound when a shot kills.'],
  ['KillSoundVolume', 'float', 0.9, 0.0, 1.0, 0.05, 'Kill sound volume', 'Volume of the sound played when a shot kills.'],
  ['HeadshotSoundEnabled', 'boolean', true, 0, 0, 0, 'Headshot sound', 'Play a ding on headshots.'],
  ['HeadshotSoundVolume', 'float', 0.8, 0.0, 1.0, 0.05, 'Headshot sound volume', 'Volume of the ding played on headshots.'],
  ['sep:Hud', 'Ammo display'],
  ['HudCorner', 'integer', 0, 0, 3, 1, 'Ammo display corner', '0 = bottom right, 1 = bottom left, 2 = top right, 3 = top left.'],
  ['HudOffsetX', 'integer', 0, -600, 600, 5, 'Ammo display offset X', 'Moves the display away from its corner (positive = inwards).'],
  ['HudOffsetY', 'integer', 0, -600, 600, 5, 'Ammo display offset Y', 'Moves the display away from its corner (positive = inwards).'],
  ['HudScale', 'float', 1.0, 0.6, 2.0, 0.05, 'Ammo display scale', 'Size of the ammo display, from 60 % to 200 %.'],
  ['HudBackground', 'boolean', false, 0, 0, 0, 'Ammo display background', 'Draw a dark box behind the ammo display. Off (default): outlined text only, so the gun stays visible behind it.'],
  ['HudTextFull', 'boolean', false, 0, 0, 0, 'Full HUD text', 'Off (default): minimal text. Jams, empty magazines, fire modes and breakage show as icons, colors and sounds, and only one short first-use hint appears. On: the full status line, mode names, notice toasts and all tips.'],
  ['sep:Flash', 'Flashbang accessibility'],
  ['FlashMaxOpacity', 'float', 0.95, 0.05, 1.0, 0.05, 'Flashbang max brightness', 'Highest opacity of the white-out. Lower it to keep the screen from whiting out completely.'],
  ['ReducedFlash', 'boolean', false, 0, 0, 0, 'Reduced flash', 'Gray instead of white, with a longer, gentler fade.'],
  ['sep:Gore', 'Gore (damage visuals)'],
  ['GoreLevel', 'integer', 2, 0, 2, 1, 'Gore level', '0 = off (no blood, wounds or severed parts), 1 = reduced, 2 = full. The server can cap this.'],
  ['BloodOnGun', 'boolean', true, 0, 0, 0, 'Blood on the gun and scope', 'Flecks of blood on your first-person gun and scope lens after a point-blank kill. Needs gore level 2.'],
  ['MaxDecalsClient', 'integer', 200, 0, 1000, 50, 'Maximum decals', 'Your own cap of splats, wounds and bullet holes shown at once (the server value is the ceiling).'],
  ['DecalLifetimeClient', 'float', 60.0, 5, 180, 5, 'Decal lifetime (seconds)', 'How long splats and holes stay before fading (the server value is the ceiling).'],
  ['GoreLodDistance', 'float', 64.0, 16, 256, 8, 'Gore draw distance', 'Blood effects and wounds are skipped beyond this distance in blocks.'],
  ['ShowWoundsOnPlayers', 'boolean', true, 0, 0, 0, 'Wounds on players', 'Show bullet wounds on other players. Players are never dismembered.'],
  ['BulletHoles', 'boolean', true, 0, 0, 0, 'Bullet holes on blocks', 'Bullet holes and scorch marks on blocks. Not gore: shown at every gore level.'],
  // v06-feedback
  ['ImpactPuffs', 'boolean', true, 0, 0, 0, 'Far impact puffs', 'Dust, chips and splashes where a bullet lands. They grow and linger with distance, so even a miss at 200 m shows in a scope.'],
  ['SoftSmoke', 'boolean', true, 0, 0, 0, 'Soft round smoke', 'Round soft smoke for muzzle smoke, rocket trails and impacts. Off: the old square vanilla smoke particles.'],
  ['BodyHitSoundVolume', 'float', 0.5, 0.0, 1.0, 0.05, 'Body hit thud volume', 'A quiet thud when your bullet strikes a creature, played only when the gore system makes no hit sound of its own. 0 = off.'],
  // v06-smallwins
  ['sep:Shake', 'Camera shake'],
  ['CameraShakeIntensity', 'float', 1.0, 0.0, 1.0, 0.05, 'Camera shake intensity', 'Scales every camera shake Modern Arsenal causes: rocket backblast, nearby block-destroying explosions and flashbang blasts. 0 = off. Gun recoil is not a shake and is server-controlled.'],
  // v06-audio
  ['sep:Hearing', 'Hearing'],
  ['EarRinging', 'boolean', true, 0, 0, 0, 'Ear ringing', 'A ringing in your ears after loud unsuppressed shots in enclosed spaces (caves, tunnels, small rooms), yours or fired right next to you. Only the first shots ring; you get used to it.'],
  ['EarRingingVolume', 'float', 0.5, 0.0, 1.0, 0.05, 'Ear ringing volume', 'Volume of the ringing tone.'],
  ['MuffleAudio', 'boolean', true, 0, 0, 0, 'Muffle sounds while ringing', 'Briefly muffle the other game sounds while your ears ring and after a flashbang. Temporary, nothing is saved to your settings.'],
  ['DistantGunshotSounds', 'boolean', true, 0, 0, 0, 'Distant gunshot sounds', 'Far-away shots sound dull and rolling and arrive after the speed-of-sound delay (the server sets the range). Off: the close sound only.'],
  // v06r-config
  ['sep:Cues', 'Accessibility cues'],
  ['VisualSoundCues', 'boolean', false, 0, 0, 0, 'Visual cues for sound-only events', 'Shows a small, brief click mark beside the ammo counter when the game answers with a sound only: a jam, an empty-magazine click, an unavailable ammo choice. A worn gun always shows a diamond next to the counter.'],
  // v052-world
  ['sep:World', 'World reacts'],
  ['TerrainEchoes', 'boolean', true, 0, 0, 0, 'Terrain echoes', 'Shots you hear echo back from cliffs, hillsides and big structures within 300 m, delayed by the distance: a valley gives several echoes, an open plain almost none, a forest a short diffuse tail. No terrain echo in caves (they have their own reverb).'],
  ['MuzzleBlastDust', 'boolean', true, 0, 0, 0, 'Muzzle blast on the ground', 'When the muzzle is close to the ground (crouched, from a ledge, over snow or water) the blast kicks up dust, snow, grass bits or spray; the RPG-7 also throws a cloud from the ground behind the shooter. Suppressors reduce it.'],
  // v052-underfire
  ['sep:UnderFire', 'Under fire'],
  ['CloseImpactEffects', 'boolean', true, 0, 0, 0, 'Close impact fragments', 'A bullet that strikes a block within 3 m of you throws a few fragments toward you (dirt, splinters, chips and sparks, snow, splash) and adds a sharp snap to the impact sound.'],
  ['BrassSurfaceSounds', 'boolean', true, 0, 0, 0, 'Brass sounds by surface', 'Ejected cases ring on stone and metal, tick on wood, thud on soil, sand and snow and plop in water; shotgun hulls sound hollow and also change with the surface. Off: the single old tinkle.'],
  // v052-heavy
  ['BarrelSmoke', 'boolean', true, 0, 0, 0, 'Barrel smoke', 'Thin smoke wisps rising from a hot barrel for a few seconds after sustained fire, the hotter the barrel the more (every gun, yours and other players). Off: none.'],
  // v052-gaps
  ['sep:Bayonet', 'Bayonet'],
  ['BayonetImpactFx', 'boolean', true, 0, 0, 0, 'Bayonet block hits', 'A bayonet thrust that meets a block makes a sound and throws a few chips: a thud into wood and soil, a scrape and a few sparks on stone and metal. Off: silent and without particles (the thrust still stops at the block).'],
];

const lang = {};
const settings = [];
for (const row of S) {
  if (row[0].startsWith('sep:')) {
    const t = 'cfg-sep-' + row[0].slice(4);
    settings.push({ type: 'separator', title: t });
    lang[t] = row[1];
    continue;
  }
  const [code, type, def, min, max, step, label, comment, values] = row;
  const o = { code, type, default: def };
  // ConfigLib looks labels up by the setting code / title key itself (the demo mod has plain keys named like its codes); the
  // built-in .maconfig dialog (src/Config/ClientConfigUi.cs) uses the same plain keys.
  lang[code] = label;
  if (comment) { o.comment = code + 'Comment'; lang[code + 'Comment'] = comment; }
  if (values) {   // v052-nativearms: a choice list instead of a range
    o.values = values;
    for (const v of values) lang['cfg-' + code + '-' + v] = { world: 'World default', native: 'Native (your skin and clothes)', gloved: 'Gloved' }[v] || v;
  } else if (type !== 'boolean') o.range = { min, max, step };
  settings.push(o);
}
fs.writeFileSync(path.join(ROOT, 'ModernArsenal/assets/modernarsenal/config/configlib-patches.json'),
  JSON.stringify({ version: 1, file: 'modernarsenal-client.json', patches: {}, settings }, null, 2) + '\n');

Object.assign(lang, {
  'hud-noammo-cal': '! NO {0} AMMO',
  'hud-noammo-cal-type': '! NO {0} AMMO  ({1}: type)',
  'hud-jammed-key': '! JAMMED  [{0}] to clear',
  'hud-broken-bench': '! BROKEN: repair at a gunsmith bench',
  'hud-sprint': 'Stop sprinting to fire',
  'err-sprinting': 'Stop sprinting to fire',
  'heldhelp-ads-toggle': 'Aim down sights (toggle)',
  'heldhelp-unjam': 'Clear the jam',
  'heldhelp-ammotype': 'Cycle ammo type',
  'heldhelp-inspect': 'Inspect weapon',
  'heldhelp-use': 'Use block or entity',
  'heldhelp-broken': 'Broken: repair at a Gunsmith Bench with a Gun Repair Kit',
  'cmd-maconfig-desc': 'Client settings of Modern Arsenal: .maconfig (open the settings), .maconfig list, .maconfig reload, .maconfig set KEY VALUE.',
  'cfg-HudCorner-0': 'bottom right',
  'cfg-HudCorner-1': 'bottom left',
  'cfg-HudCorner-2': 'top right',
  'cfg-HudCorner-3': 'top left',
  'cfg-title': 'Modern Arsenal: client settings',
  'cfg-reloaded': 'Client settings reloaded.',
  'cfg-usage-set': 'Usage: .maconfig set KEY VALUE',
  'cfg-usage': 'Usage: .maconfig [list | reload | set KEY VALUE]',
  'cfg-err-unknownkey': "Unknown key '{0}'. Use .maconfig list to see the keys.",
  'cfg-err-bool': 'Expected true or false.',
  'cfg-err-value': "'{0}' is not a valid value for {1}.",
  'cfg-reset-hint': 'Settings are saved to ModConfig/modernarsenal-client.json. Camera recoil is server-controlled and cannot be changed here.',
});
fs.writeFileSync(path.join(ROOT, 'docs/lang-keys-feedback.json'), JSON.stringify(lang, null, '\t') + '\n');
console.log('settings:', settings.length, 'lang keys:', Object.keys(lang).length);
