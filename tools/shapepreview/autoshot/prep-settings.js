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
// Deterministic window and view settings. Same rules as the Real World client rig (tools/clientlaunch): a plain window (never
// fullscreen: it would take the screen and minimize itself on focus loss), 1920x1080, several instances allowed, all sound off.
set('intSettings', 'screenWidth', 1920);
set('intSettings', 'screenHeight', 1080);
set('intSettings', 'gameWindowMode', 0);
set('intSettings', 'fieldOfView', 70);
set('intSettings', 'maxFps', 60);
set('intSettings', 'viewDistance', parseInt(process.env.MA_VIEWDIST || '128', 10));   // MA_VIEWDIST: long-range ballistics shots
set('intSettings', 'maxDynamicLights', 10);
// Silent: the harness fires guns and plays reloads; do not blast the user's speakers.
for (const k of ['masterSoundLevel', 'soundLevel', 'musicLevel', 'entitySoundLevel', 'ambientSoundLevel', 'weatherSoundLevel']) set('intSettings', k, 0);
// v052-gunfire: MA_SOUNDPATH=1 keeps the engine's sound path alive (the sound slider at 100, so PlaySoundAt / LoadSound create real OpenAL
// sources whose parameters can be logged) and silences the output with the master level (the OpenAL listener gain) at 0 instead.
if (process.env.MA_SOUNDPATH === '1') { set('intSettings', 'soundLevel', 100); set('intSettings', 'masterSoundLevel', 0); }
// v06-reliability (tools/mp): a second test identity on a server that does not verify logins; a custom window size.
if (process.env.MA_PLAYERNAME) { j.stringSettings = j.stringSettings || {}; j.stringSettings.playername = process.env.MA_PLAYERNAME; changed.push('stringSettings.playername'); }
if (process.env.MA_PLAYERUID) { j.stringSettings = j.stringSettings || {}; j.stringSettings.playeruid = process.env.MA_PLAYERUID; changed.push('stringSettings.playeruid'); }
if (process.env.MA_PLAYERNAME) set('boolSettings', 'disableModSafetyCheck', true);   // offline test client: do not wait for the (unreachable) blocked-mods list of the mod db
if (process.env.MA_WINDOW) { const [ww, wh] = process.env.MA_WINDOW.split('x').map(n => parseInt(n, 10)); set('intSettings', 'screenWidth', ww); set('intSettings', 'screenHeight', wh); }
if (process.env.MA_LANG) { j.stringSettings = j.stringSettings || {}; j.stringSettings.language = process.env.MA_LANG; changed.push('stringSettings.language'); }   // e.g. MA_LANG=de: check the translated dialogs
set('boolSettings', 'hideFpHands', false);
set('boolSettings', 'immersiveFpMode', false);
set('boolSettings', 'startupErrorDialog', false);
set('boolSettings', 'pauseGameOnLostFocus', false);   // the harness runs while the window is in the background
set('boolSettings', 'multipleInstances', true);        // parallel dev clients (several agents / the user's own game) must not block on the "already running" dialog
set('boolSettings', 'viewBobbing', true);
// Clean HUD: no intro tip, minimap or coordinates box over the screenshots (the hotbar and the mod's ammo HUD stay).
for (const k of ['showCreativeHelpDialog', 'showSurvivalHelpDialog', 'showMinimapHud', 'showCoordinateHud', 'showBlockInfoHud', 'showBlockInteractionHelp']) set('boolSettings', k, false);
// MA_GFX=high: release screenshots (tools/moddb): the game's best graphics, window size from MA_SCREEN ("1920x1080").
if (process.env.MA_GFX === 'high') {
  const [sw, sh] = (process.env.MA_SCREEN || '1920x1080').split('x').map(n => parseInt(n, 10));
  set('intSettings', 'screenWidth', sw);
  set('intSettings', 'screenHeight', sh);
  set('intSettings', 'ssaoQuality', 2);
  set('intSettings', 'shadowMapQuality', 4);
  set('intSettings', 'godRays', 1);
  set('boolSettings', 'bloom', true);
  set('floatSettings', 'ambientBloomLevel', 0.35);
  set('boolSettings', 'fxaa', true);
  set('floatSettings', 'ssaa', parseFloat(process.env.MA_SSAA || '1.5'));
  set('boolSettings', 'smoothShadows', true);
  set('boolSettings', 'wavingStuff', true);
  set('boolSettings', 'dynamicColorGrading', true);
  set('boolSettings', 'liquidFoamAndShinyEffect', true);
  set('boolSettings', 'highQualityAnimations', true);
  set('intSettings', 'cloudRenderMode', 1);
  set('floatSettings', 'lodBias', 0.5);
  set('floatSettings', 'lodBiasFar', 1);
  set('intSettings', 'particleLevel', 100);
  set('boolSettings', 'selectedBlockOutline', false);
  // The mod's one-time tip toasts (ModConfig/modernarsenal-tips.json, Enabled false), beside the scratch settings.
  const mc = path.join(path.dirname(path.resolve(file)), 'ModConfig');
  fs.mkdirSync(mc, { recursive: true });
  fs.writeFileSync(path.join(mc, 'modernarsenal-tips.json'), JSON.stringify({ Enabled: false, Players: {} }, null, 2));
  changed.push('ModConfig/modernarsenal-tips.json');
}
fs.writeFileSync(file, JSON.stringify(j, null, 2));
console.log('scratch settings prepared (' + changed.length + ' keys): ' + changed.join(', '));
