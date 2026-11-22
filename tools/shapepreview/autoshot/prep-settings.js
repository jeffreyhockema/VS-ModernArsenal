#!/usr/bin/env node
// Adjusts a SCRATCH copy of clientsettings.json for the AutoShot harness, in place. Never point this at the real
// %APPDATA%\VintagestoryData\clientsettings.json. Prints only the keys it changed, never any values from the file
// (it contains the login session).
// Usage: node prep-settings.js <scratch clientsettings.json> <scratch mods dir>
'use strict';
const fs = require('fs');
const path = require('path');

const [file, modsDir] = process.argv.slice(2);
if (!file || !modsDir) { console.error('usage: prep-settings.js <clientsettings.json> <modsDir>'); process.exit(2); }
const real = path.resolve(process.env.APPDATA || '', 'VintagestoryData', 'clientsettings.json').toLowerCase();
if (path.resolve(file).toLowerCase() === real) { console.error('refusing to edit the real clientsettings.json'); process.exit(3); }

const j = JSON.parse(fs.readFileSync(file, 'utf8'));
const changed = [];
const set = (group, key, val) => { j[group] = j[group] || {}; j[group][key] = val; changed.push(group + '.' + key); };

// Only the game's own Mods folder (vanilla) + the scratch mods dir with the dev build. Never the user's real Mods folder.
set('stringListSettings', 'modPaths', ['Mods', path.resolve(modsDir)]);
set('stringListSettings', 'disabledMods', []);
// Deterministic window and view settings.
set('intSettings', 'screenWidth', 1600);
set('intSettings', 'screenHeight', 900);
set('intSettings', 'gameWindowMode', 0);
set('intSettings', 'fieldOfView', 70);
set('intSettings', 'maxFps', 60);
set('intSettings', 'viewDistance', parseInt(process.env.MA_VIEWDIST || '128', 10));   // MA_VIEWDIST: long-range ballistics shots
set('intSettings', 'maxDynamicLights', 10);
// Silent: the harness fires guns and plays reloads; do not blast the user's speakers.
for (const k of ['soundLevel', 'musicLevel', 'entitySoundLevel', 'ambientSoundLevel', 'weatherSoundLevel']) set('intSettings', k, 0);
set('boolSettings', 'hideFpHands', false);
set('boolSettings', 'immersiveFpMode', false);
set('boolSettings', 'startupErrorDialog', false);
set('boolSettings', 'pauseGameOnLostFocus', false);   // the harness runs while the window is in the background
set('boolSettings', 'multipleInstances', true);        // parallel dev clients (several agents / the user's own game) must not block on the "already running" dialog
set('boolSettings', 'viewBobbing', true);
// Clean HUD: no intro tip, minimap or coordinates box over the screenshots (the hotbar and the mod's ammo HUD stay).
for (const k of ['showCreativeHelpDialog', 'showSurvivalHelpDialog', 'showMinimapHud', 'showCoordinateHud', 'showBlockInfoHud', 'showBlockInteractionHelp']) set('boolSettings', k, false);
fs.writeFileSync(file, JSON.stringify(j, null, 2));
console.log('scratch settings prepared (' + changed.length + ' keys): ' + changed.join(', '));
