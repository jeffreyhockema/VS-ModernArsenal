// Recipes: how each output sound is built from the registered sources. See process.js for the layer fields:
//  s source id, t start (s), d length (s), g gain, r playback rate (pitch+speed), hp/lp Hz, at delay (s),
//  eq extra ffmpeg filter, n=false to skip per-layer peak normalization.
// Recipe fields: peak (dBFS), max (s), fade (s), sat (soft saturation drive), loop (crossfade seconds).
'use strict';
const { ff, metal, bang, click, swish, boom, eg } = require('./sources');
const PRE = 0.02; // start a little before the detected onset, the processor trims to ~2 ms
const gun = (gunDir, file, onset, o = {}) => ({ s: ff(gunDir, file), t: Math.max(0, onset - PRE), d: o.d || 3, ...o, d: o.d || 3 });
// v051 sound (audit #15): the 1911 "A_34P" take is a mid-distance recording with a wall echo: crack, ~50 ms of near-silence, then a
// slap-back as loud as the crack (heard as a double bang, worst on the full-auto Thompson/UMP). `mid1911` keeps only its crack (the first
// ~55 ms, gated with a short fade) and borrows the decay from the near A_42P take (from +50 ms, where that take is already past its own crack).
const midTake = (gunDir, midFile, crackAt, nearFile, tailAt, o = {}) => {
  const g = o.g === undefined ? 1 : o.g, r = o.r || 1;
  return [
    { s: ff(gunDir, midFile), t: Math.max(0, crackAt - PRE), d: 0.12, r, hp: o.hp, g, eq: 'afade=t=out:st=0.04:d=0.02' },
    { s: ff(gunDir, nearFile), t: tailAt + 0.05, d: 2, r: r * 0.98, hp: o.hp, g: 0.5 * g, n: false, at: (PRE + 0.05) / r, eq: 'afade=t=in:st=0:d=0.01' }];
};
const mid1911 = (crackAt, tailAt, o) => midTake('1911', 'A_34P', crackAt, 'A_42P', tailAt, o);
const midS38 = (crackAt, tailAt, o) => midTake('Smith & Wesson 642', 'V_22P', crackAt, 'V_27P', tailAt, o);
const R = []; // recipes
const def = (out, layers, o = {}) => R.push({ out, layers, ...o });

// ---------------- gunshots ----------------
const SHOT = { peak: -1, sat: 1.6 };
// Pistols
def('weapon/m1911-fire1', [gun('1911', 'A_42P', 0.938, { hp: 40 })], { ...SHOT, max: 0.9, fade: 0.35 });
// v051 sound (audit #32): fire2 of several guns was a near copy of fire1 (same take family, HP>1 kHz correlation 0.5-0.85): fire2 now differs in pitch and top end
def('weapon/m1911-fire2', [gun('1911', 'A_42P', 4.999, { hp: 40, r: 0.95, eq: 'treble=g=-3:f=3500' })], { ...SHOT, max: 0.9, fade: 0.35 });
def('weapon/m1911-fire3', mid1911(1.541, 0.938, { hp: 40, r: 1.03 }), { ...SHOT, max: 0.9, fade: 0.35 });
def('weapon/m9-fire1', [gun('Walther PPQ', 'X_39P', 1.407, { hp: 60 })], { ...SHOT, max: 0.75, fade: 0.3 });
def('weapon/m9-fire2', [gun('Walther PPQ', 'X_39P', 10.656, { hp: 60, r: 0.96, eq: 'treble=g=-2:f=4000' })], { ...SHOT, max: 0.75, fade: 0.3 });
def('weapon/m9-fire3', [gun('Walther PPQ', 'X_31P', 1.083, { hp: 60, r: 1.03 })], { ...SHOT, max: 0.75, fade: 0.3 });
// Deagle: heavy, 1911 + .38 revolver pitched down, extra low end and a longer tail
const deagle = (a, ao, b, bo, r2) => [gun('1911', a, ao, { r: 0.8, hp: 35 }), gun('Smith & Wesson 642', b, bo, { r: r2, g: 0.85, hp: 35 })];
def('weapon/deagle-fire1', deagle('A_42P', 0.938, 'V_27P', 0.803, 0.76), { ...SHOT, max: 1.5, fade: 0.6, eq: 'bass=g=4:f=110' });
def('weapon/deagle-fire2', deagle('A_42P', 4.999, 'V_27P', 6.216, 0.74), { ...SHOT, max: 1.5, fade: 0.6, eq: 'bass=g=4:f=110' });
def('weapon/deagle-fire3', [...mid1911(1.541, 4.999, { hp: 35, r: 0.8 }), ...midS38(0.668, 6.216, { r: 0.78, g: 0.85, hp: 35 })], { ...SHOT, max: 1.5, fade: 0.6, eq: 'bass=g=4:f=110' });
// SMGs
def('weapon/mp5-fire1', [gun('Carl Gustav M45', 'G_31P', 0.309, { r: 1.04, hp: 80 })], { ...SHOT, max: 0.55, fade: 0.2 });
def('weapon/mp5-fire2', [gun('Carl Gustav M45', 'G_31P', 3.497, { r: 1.10, hp: 80, eq: 'treble=g=-3:f=4000' })], { ...SHOT, max: 0.55, fade: 0.2 });
def('weapon/mp5-fire3', [gun('Carl Gustav M45', 'G_31P', 6.725, { r: 0.95, hp: 80, eq: 'treble=g=2:f=3000' })], { ...SHOT, max: 0.55, fade: 0.2 });
const ump = (o, r) => [gun('PPSh', 'P_30P', o, { r, hp: 50 }), gun('1911', 'A_42P', 0.938, { g: 0.5, r: 1.0, hp: 50 })];
def('weapon/ump45-fire1', ump(0.968, 0.9), { ...SHOT, max: 0.7, fade: 0.25 });
def('weapon/ump45-fire2', [gun('PPSh', 'P_30P', 4.385, { r: 0.88, hp: 50 }), gun('1911', 'A_42P', 4.999, { g: 0.5, hp: 50 })], { ...SHOT, max: 0.7, fade: 0.25 });
def('weapon/ump45-fire3', [gun('PPSh', 'P_30P', 8.241, { r: 0.92, hp: 50 }), ...mid1911(1.541, 0.938, { g: 0.5, hp: 50 })], { ...SHOT, max: 0.7, fade: 0.25 });
// Rifles
def('weapon/m4a1-fire1', [gun('AR-15', 'D_32P', 0.703, { hp: 50 })], { ...SHOT, max: 1.1, fade: 0.5 });
def('weapon/m4a1-fire2', [gun('AR-15', 'D_32P', 5.647, { hp: 50, r: 0.94, eq: 'treble=g=-3:f=4000' })], { ...SHOT, max: 1.1, fade: 0.5 });
def('weapon/m4a1-fire3', [gun('AR-15', 'D_24P', 0.549, { hp: 50, r: 1.02 })], { ...SHOT, max: 1.1, fade: 0.5 });
def('weapon/ak47-fire1', [gun('AK-47', 'C_28P', 0.609, { hp: 50 })], { ...SHOT, max: 1.2, fade: 0.55 });
def('weapon/ak47-fire2', [gun('AK-47', 'C_28P', 3.253, { hp: 50, r: 0.95, eq: 'treble=g=-3:f=3500' })], { ...SHOT, max: 1.2, fade: 0.55 });
def('weapon/ak47-fire3', [gun('AK-47', 'C_28P', 6.016, { hp: 50, r: 0.97 })], { ...SHOT, max: 1.2, fade: 0.55 });
const scar = (o, so, r) => [gun('SKS', 'U_14P', o, { r, hp: 45 }), gun('Savage 10 .300 Blackout', 'T_27P', so, { r, g: 0.7, hp: 45 })];
def('weapon/scarh-fire1', scar(3.577, 0.948, 0.9), { ...SHOT, max: 1.4, fade: 0.6, eq: 'bass=g=3:f=100' });
def('weapon/scarh-fire2', scar(6.755, 4.964, 0.88), { ...SHOT, max: 1.4, fade: 0.6, eq: 'bass=g=3:f=100' });
def('weapon/scarh-fire3', scar(10.207, 0.948, 0.92), { ...SHOT, max: 1.4, fade: 0.6, eq: 'bass=g=3:f=100' });
// Shotguns
def('weapon/r870-fire1', [gun('Model 12', 'K_22P', 0.838, { hp: 40 })], { ...SHOT, max: 1.6, fade: 0.7, eq: 'bass=g=3:f=100' });
def('weapon/r870-fire2', [gun('Model 12', 'K_22P', 7.443, { hp: 40 })], { ...SHOT, max: 1.6, fade: 0.7, eq: 'bass=g=3:f=100' });
def('weapon/r870-fire3', [gun('Model 12', 'K_17P', 0.903, { hp: 40, r: 0.98 })], { ...SHOT, max: 1.6, fade: 0.7, eq: 'bass=g=3:f=100' });
def('weapon/spas12-fire1', [gun('Nova', 'O_21P', 0.429, { hp: 40, r: 0.96 })], { ...SHOT, max: 1.5, fade: 0.65 });
def('weapon/spas12-fire2', [gun('Nova', 'O_21P', 3.462, { hp: 40, r: 0.94 })], { ...SHOT, max: 1.5, fade: 0.65 });
def('weapon/spas12-fire3', [gun('Nova', 'O_17P', 0.693, { hp: 40, r: 0.95 })], { ...SHOT, max: 1.5, fade: 0.65 });
// Sniper rifles
def('weapon/m40a3-fire1', [gun('Tikka', 'W_29P', 0.574, { hp: 40 })], { ...SHOT, max: 2.0, fade: 0.9 });
def('weapon/m40a3-fire2', [gun('Tikka', 'W_29P', 5.662, { hp: 40, r: 0.98 })], { ...SHOT, max: 2.0, fade: 0.9 });
def('weapon/m40a3-fire3', [gun('Tikka', 'W_24P', 0.753, { hp: 40 })], { ...SHOT, max: 2.0, fade: 0.9 });
const bar = (a, ao, b, bo, r) => [gun('Mosin Nagant', a, ao, { r, hp: 30 }), gun('1917', b, bo, { r: r + 0.03, g: 0.7, hp: 30 })];
def('weapon/barrett-fire1', bar('M_21P', 1.033, 'B_24P', 1.307, 0.72), { ...SHOT, max: 2.4, fade: 1.1, eq: 'bass=g=6:f=90' });
def('weapon/barrett-fire2', bar('M_21P', 5.019, 'B_24P', 6.730, 0.70), { ...SHOT, max: 2.4, fade: 1.1, eq: 'bass=g=6:f=90' });
def('weapon/barrett-fire3', bar('M_26P', 1.137, 'B_16P', 0.604, 0.74), { ...SHOT, max: 2.4, fade: 1.1, eq: 'bass=g=6:f=90' });
// LMG (real M249 recordings, CC BY)
// v051 sound (audit #5): the real M249 recording is distant and dull (95 % of the energy under 1.3 kHz) and sits on a -46 dB noise plateau, so an LMG sounded
// smaller than the M4A1 on the same 5.56 round. The recording is kept for its body (gated: its noise floor fades out over 0.2-0.45 s) and an AR-15 5.56
// crack (D_32P, near mic) is laid over it; the shorter tail suits 750 rpm.
const m249 = (o, r, ar, arOn) => [
  { s: 'fs:568007', t: o - PRE, d: 0.55, r, hp: 50, g: 0.8, eq: 'afade=t=out:st=0.2:d=0.3' },
  gun('AR-15', ar, arOn, { r: r * (ar === 'D_32P' && arOn > 5 && o > 11 ? 1.0 : 0.96), hp: 160, g: 0.9, d: 0.8 })];
def('weapon/m249-fire1', m249(8.725, 1, 'D_32P', 0.703), { ...SHOT, max: 0.8, fade: 0.3 });
def('weapon/m249-fire2', m249(10.616, 0.98, 'D_32P', 5.647), { ...SHOT, max: 0.8, fade: 0.3 });
def('weapon/m249-fire3', m249(11.823, 1.02, 'D_32P', 5.647), { ...SHOT, max: 0.8, fade: 0.3 });
// RPG-7: firework cannon thump + distant explosion body + whoosh
const rpg = (c, ex, ex_r, sw) => [
  { s: bang(c), t: 0, d: 2.0, g: 1 },
  { s: 'oga:muffled', t: 0, d: 2.2, g: 0.7, lp: 500, r: ex_r },
  { s: swish(sw), t: 0, d: 0.8, g: 0.5, at: 0.03, r: 0.8, hp: 300 }];
def('weapon/rpg7-fire1', rpg('cannon_01', 0, 1.0, 7), { ...SHOT, max: 2.2, fade: 1.0 });
def('weapon/rpg7-fire2', rpg('cannon_02', 0, 0.9, 9), { ...SHOT, max: 2.2, fade: 1.0 });
def('weapon/rpg7-fire3', rpg('cannon_03', 0, 1.1, 3), { ...SHOT, max: 2.2, fade: 1.0 });
// Suppressed: low-passed, quick fade (a crude "can" simulation of real recordings)
def('weapon/suppressed-pistol1', [gun('Ruger Mark III', 'R_30P', 0.454, { lp: 1800, hp: 120, r: 0.9, d: 0.6 })], { peak: -1, sat: 1.4, max: 0.4, fade: 0.2 });
def('weapon/suppressed-pistol2', [gun('Ruger Mark III', 'R_35P', 0.479, { lp: 1500, hp: 120, r: 0.85, d: 0.6 })], { peak: -1, sat: 1.4, max: 0.4, fade: 0.2 });
def('weapon/suppressed-rifle1', [gun('AR-15', 'D_24P', 0.549, { lp: 1400, hp: 80, r: 0.85, d: 0.7 })], { peak: -1, sat: 1.4, max: 0.5, fade: 0.25 });
def('weapon/suppressed-rifle2', [gun('AK-47', 'C_31P', 0.334, { lp: 1200, hp: 80, r: 0.88, d: 0.7 })], { peak: -1, sat: 1.4, max: 0.5, fade: 0.25 });

// ---------------- mechanical components (peak -6) ----------------
const MECH = { peak: -6, thr: 0.03 };
const comp = {
  'magout-pistol': [{ s: 'fs:396331', t: 0.0, d: 0.26 }],
  'magin-pistol': [{ s: 'fs:685445', t: 1.34, d: 0.38 }],
  'slide-release': [{ s: 'fs:233320', t: 0, d: 0.29 }],
  'magout-smg': [{ s: 'oga:reload-gun', t: 0.15, d: 0.3 }],
  'magin-smg': [{ s: 'oga:reload-gun', t: 0.66, d: 0.3 }],
  'charge-smg': [{ s: 'fs:787669', t: 0.05, d: 0.42, r: 1.1 }],
  'magout-rifle': [{ s: 'fs:256912', t: 0.93, d: 0.32 }],
  'magin-rifle': [{ s: 'fs:256912', t: 1.36, d: 0.32 }],
  'charge-rifle': [{ s: 'fs:262598', t: 1.45, d: 0.55, lp: 9000, eq: 'bass=g=5:f=220' }],   // v051 sound: low shelf (the cocking was all >5 kHz)
  'magout-lmg': [{ s: 'fs:256912', t: 0.93, d: 0.34, r: 0.8 }, { s: metal('metal_hit_03'), t: 0, d: 0.3, g: 0.5, r: 0.7, lp: 3000 }],
  'magin-lmg': [{ s: 'fs:256912', t: 1.36, d: 0.36, r: 0.8 }, { s: metal('metal_hit_01'), t: 0, d: 0.3, g: 0.6, r: 0.6, lp: 2500 }],
  'magout-sniper': [{ s: 'fs:432141', t: 0.64, d: 0.3, r: 0.88 }],
  'magin-sniper': [{ s: 'oga:reload-ar', t: 1.02, d: 0.32, r: 0.9 }],
  'bolt-open': [{ s: 'fs:263459', t: 1.87, d: 0.5 }],
  'bolt-close': [{ s: 'fs:263459', t: 2.54, d: 0.55 }],
  'pump-back': [{ s: 'fs:370344', t: 2.46, d: 0.26 }],
  'pump-forward': [{ s: 'fs:370344', t: 2.72, d: 0.3 }],
  'lmg-lid-open': [{ s: metal('metal_open_01'), t: 0, d: 0.6 }],
  'lmg-lid-close': [{ s: metal('metal_close_01'), t: 0, d: 0.5 }],
  'lmg-belt': [{ s: 'fs:387240', t: 5.88, d: 0.45, lp: 9000, eq: 'bass=g=6:f=250' }],
  'rpg-load': [{ s: metal('metal_slam_01'), t: 0, d: 0.5, r: 0.85, hp: 120 }, { s: metal('metal_close_01'), t: 0, d: 0.4, g: 0.6, r: 0.8, at: 0.15 }],
};
for (const [k, l] of Object.entries(comp)) def('weapon/' + k, l, { ...MECH, max: 0.6, fade: 0.06 });
const at = (name, delay, extra = {}) => comp[name].map(l => ({ ...l, at: (l.at || 0) + delay, ...extra }));
const seq = (...parts) => parts.flat();
// Combined reloads (same assets the animation keyframes use, laid out in time)
const RL = { ...MECH, fade: 0.2, noTrim: true };
def('weapon/reload-pistol', seq(at('magout-pistol', 0), at('magin-pistol', 0.55), at('slide-release', 1.05)), RL);
def('weapon/reload-smg', seq(at('magout-smg', 0), at('magin-smg', 0.65), at('charge-smg', 1.2)), RL);
def('weapon/reload-rifle', seq(at('magout-rifle', 0), at('magin-rifle', 0.75), at('charge-rifle', 1.45)), RL);
def('weapon/reload-lmg', seq(at('lmg-lid-open', 0), at('lmg-belt', 0.7), at('lmg-belt', 1.05, { r: 1.1 }), at('lmg-lid-close', 1.5), at('charge-rifle', 2.1, { r: 0.9 })), RL);
def('weapon/reload-sniper', seq(at('magout-sniper', 0), at('magin-sniper', 0.8), at('bolt-open', 1.5), at('bolt-close', 2.0)), RL);
// v051 sound (audit #18): BAR (magazine) and Barrett (semi-auto) no longer play the LMG belt chain / a Mosin bolt to other players
def('weapon/reload-bar', seq(at('magout-lmg', 0), at('magin-lmg', 0.7), at('charge-rifle', 1.4, { r: 0.9 })), RL);
def('weapon/reload-barrett', seq(at('magout-sniper', 0), at('magin-lmg', 0.8), at('charge-rifle', 1.55, { r: 0.8 })), RL);
def('weapon/reload-rpg', seq(at('rpg-load', 0), [{ s: metal('metal_close_01'), t: 0, d: 0.4, g: 0.5, r: 0.7, at: 0.9 }], [{ s: 'fs:387482', t: 0.04, d: 0.2, at: 1.4, g: 0.8, r: 0.8 }]), RL);
def('weapon/pump', [{ s: 'fs:613801', t: 0.02, d: 0.8 }], { ...MECH, max: 0.8, fade: 0.1 });
def('weapon/bolt-cycle', [{ s: 'fs:263459', t: 1.87, d: 1.1 }], { ...MECH, max: 1.1, fade: 0.12 });
def('weapon/shell-insert1', [{ s: 'oga:clipload1', t: 0, d: 0.26, r: 0.85 }], { ...MECH, max: 0.26, fade: 0.05 });
def('weapon/shell-insert2', [{ s: 'oga:clipload2', t: 0, d: 0.22, r: 0.8 }], { ...MECH, max: 0.22, fade: 0.05 });
// v051 sound (audit #32): dryfire / firemode / jam / unjam were single files played bit-identically; 3 / 3 / 2 / 2 variants now (same sources, different pitch, EQ
// and offsets) and the call sites randomise the pitch a little as well
const dryV = [[0.04, 1, 0], [0.04, 0.9, 3], [0.045, 1.1, -2]];
dryV.forEach(([t, r, bassG], i) => def('weapon/dryfire' + (i + 1), [{ s: 'fs:387482', t, d: 0.25, r, eq: bassG ? `bass=g=${bassG}:f=250` : undefined }], { ...MECH, max: 0.25, fade: 0.05 }));
[[1, 300, 0.02], [0.88, 250, 0.02], [1.15, 350, 0.025]].forEach(([r, hp, t], i) => def('weapon/firemode' + (i + 1), [{ s: click(12), t, d: 0.12, hp, r, eq: i === 1 ? 'bass=g=3:f=300' : undefined }], { ...MECH, max: 0.15, fade: 0.04 }));
def('weapon/jam1', [{ s: 'fs:387482', t: 0.04, d: 0.25 }, { s: metal('metal_hit_02'), t: 0, d: 0.3, g: 0.7, r: 0.9, at: 0.14, lp: 6000 }], { ...MECH, max: 0.45, fade: 0.1 });
def('weapon/jam2', [{ s: 'fs:387482', t: 0.04, d: 0.25, r: 0.92, eq: 'bass=g=3:f=250' }, { s: metal('metal_hit_04'), t: 0, d: 0.3, g: 0.6, r: 0.8, at: 0.12, lp: 5000 }], { ...MECH, max: 0.45, fade: 0.1 });
def('weapon/unjam1', [{ s: 'fs:263459', t: 1.87, d: 0.6, r: 1.05 }, { s: metal('metal_hit_04'), t: 0, d: 0.25, g: 0.5, at: 0.55, lp: 5000 }], { ...MECH, max: 0.9, fade: 0.12 });
def('weapon/unjam2', [{ s: 'fs:263459', t: 2.54, d: 0.6, r: 0.97 }, { s: metal('metal_hit_02'), t: 0, d: 0.25, g: 0.5, at: 0.5, r: 0.9, lp: 5000 }], { ...MECH, max: 0.9, fade: 0.12 });
def('weapon/casing1', [{ s: 'fs:490309', t: 0.2, d: 0.4, hp: 600 }], { peak: -9, thr: 0.03, max: 0.4, fade: 0.12 });
def('weapon/casing2', [{ s: 'fs:490309', t: 1.77, d: 0.4, hp: 600, r: 1.05 }], { peak: -9, thr: 0.03, max: 0.4, fade: 0.12 });
def('weapon/casing3', [{ s: 'fs:490309', t: 5.94, d: 0.45, hp: 600, r: 0.95 }], { peak: -9, thr: 0.03, max: 0.45, fade: 0.12 });
def('weapon/hitmarker', [{ s: click(1), t: 0.01, d: 0.06, hp: 2500 }], { peak: -8, thr: 0.03, max: 0.06, fade: 0.02 });

// ---------------- explosives ----------------
const EXP = { peak: -1, sat: 1.3, fade: 1.2 };
def('explosive/explosion1', [{ s: 'fs:609587', t: 0, d: 4.5 }, { s: 'oga:chunky', t: 0, d: 3.0, g: 0.5, lp: 250 }], { ...EXP, max: 3.3 });
def('explosive/explosion2', [{ s: 'fs:398283', t: 0, d: 3.1, r: 0.92 }, { s: 'oga:muffled', t: 0, d: 3.1, g: 0.55, lp: 300 }], { ...EXP, max: 3.3 });
def('explosive/explosion3', [{ s: 'oga:chunky', t: 0, d: 4.5, r: 0.9 }, { s: boom(8), t: 0, d: 1.6, g: 0.6, r: 0.9 }, { s: 'fs:609587', t: 0, d: 4.5, g: 0.4, r: 1.1, lp: 3000 }], { ...EXP, max: 3.3 });
def('explosive/flashbang1', [{ s: bang('bang_05'), t: 0, d: 1.1 }, { s: bang('bang_10'), t: 0, d: 1.0, g: 0.6, at: 0.01 }], { peak: -1.5, sat: 1.5, max: 0.7, fade: 0.35 });
def('explosive/flashbang2', [{ s: bang('bang_05'), t: 0, d: 1.1, r: 0.93 }, { s: bang('bang_09'), t: 0, d: 1.0, g: 0.6, at: 0.012, r: 1.05 }], { peak: -1.5, sat: 1.5, max: 0.7, fade: 0.35 });   // v051 sound: a second variant, peak -1.5 (the master was -0.7 dBTP)
// the pin pull is a 12 kHz centroid tick: low-passed and given a low shelf (audit #13/#24), two variants
def('explosive/pin1', [{ s: 'fs:93837', t: 0.42, d: 0.3, lp: 9000, eq: 'bass=g=6:f=300' }], { ...MECH, max: 0.3, fade: 0.08 });
def('explosive/pin2', [{ s: 'fs:93837', t: 0.42, d: 0.3, r: 0.88, lp: 8000, eq: 'bass=g=4:f=250' }], { ...MECH, max: 0.3, fade: 0.08 });
def('explosive/bounce1', [{ s: metal('metal_hit_03'), t: 0, d: 0.3, r: 0.9, lp: 6000 }], { ...MECH, max: 0.3, fade: 0.1 });
def('explosive/bounce2', [{ s: metal('metal_hit_04'), t: 0, d: 0.3, r: 0.8, lp: 5000 }], { ...MECH, max: 0.3, fade: 0.1 });
// explosive/grenade-throw1..2: synthesized (tools/ballistics/gen-bayonet-sounds.js); the swish sources are all sub-300 Hz rumble
def('explosive/rocket-loop', [{ s: 'fs:171106', t: 0, d: 3.2, hp: 60 }], { peak: -3, loop: 0.5, noTrim: true });

// ---------------- gunsmith bench ----------------
def('block/bench-attach', [{ s: metal('metal_hit_02'), t: 0, d: 0.25, lp: 7000 }, { s: click(12), t: 0.02, d: 0.12, g: 0.7, at: 0.06, hp: 300 }], { ...MECH, max: 0.28, fade: 0.08 });
def('block/bench-repair', [{ s: metal('hammer_01'), t: 0, d: 0.4 }, { s: metal('hammer_03'), t: 0, d: 0.4, at: 0.3, r: 1.05 }, { s: metal('metal_spring_01'), t: 0, d: 0.4, at: 0.55, g: 0.5 }], { ...MECH, max: 0.95, fade: 0.2 });

// ---- v06-launchers: M79 / M203 40 mm grenade launcher sounds (rubberduck CC0 packs + NenadSimic CC0) ----
// The thoomp: pitched-down, low-passed firework-cannon thump plus a very low muffled-explosion body, no crack, short tail.
const m79 = (c, cr, ex, exr, o = {}) => [
  { s: bang(c), t: 0, d: 1.2, r: cr, lp: 900, hp: 35, g: 1 },
  { s: 'oga:muffled', t: 0, d: 1.2, r: exr, lp: 260, hp: 30, g: 0.9, at: 0.01 },
  { s: bang('shot_02'), t: 0, d: 0.3, r: 0.55, lp: 600, hp: 50, g: 0.35, at: 0.005 },
  { s: bang('shot_03'), t: 0, d: 0.25, r: 0.8, hp: 800, g: 0.3, at: 0.005 }];   // v051 sound (audit #32): a short unfiltered pop on top, the shot was lowpassed to 1.2 kHz and read as muffled
const M79 = { peak: -1, sat: 1.2, max: 0.6, fade: 0.3, eq: 'bass=g=3:f=70' };
def('weapon/m79-fire1', m79('cannon_04', 0.62, 0, 0.9), M79);
def('weapon/m79-fire2', m79('cannon_05', 0.58, 0, 0.85), M79);
def('weapon/m79-fire3', m79('cannon_04', 0.55, 0, 1.0), M79);
const m79c = {
  'm79-open': [{ s: metal('lock_open_01'), t: 0, d: 0.45, hp: 150 }, { s: metal('metal_open_01'), t: 0.1, d: 0.5, g: 0.8, at: 0.16, r: 0.9 }],
  'm79-insert': [{ s: metal('metal_slam_01'), t: 0, d: 0.4, r: 0.7, lp: 3000, hp: 150 }, { s: metal('metal_hit_05'), t: 0, d: 0.25, g: 0.5, at: 0.12, r: 0.75, lp: 2500 }],
  'm79-close': [{ s: metal('metal_close_01'), t: 0, d: 0.45, r: 0.95 }, { s: metal('metal_hit_01'), t: 0, d: 0.2, g: 0.6, at: 0.03, r: 1.1, hp: 300 }],
  'm203-open': [{ s: metal('lock_open_01'), t: 0, d: 0.35, r: 1.1, hp: 200 }, { s: metal('metal_open_01'), t: 0.05, d: 0.6, g: 0.9, at: 0.1, r: 0.85 }],
  'm203-close': [{ s: metal('metal_open_01'), t: 0, d: 0.5, r: 0.9, g: 0.6 }, { s: metal('metal_close_01'), t: 0, d: 0.4, at: 0.3, r: 1.05 }, { s: metal('metal_hit_01'), t: 0, d: 0.2, g: 0.6, at: 0.34, r: 1.1, hp: 300 }],
};
for (const [k, l] of Object.entries(m79c)) def('weapon/' + k, l, { ...MECH, max: 0.8, fade: 0.1 });
def('weapon/reload-m79', seq(m79c['m79-open'].map(l => ({ ...l, at: (l.at || 0) + 0 })), m79c['m79-insert'].map(l => ({ ...l, at: (l.at || 0) + 0.85 })), m79c['m79-close'].map(l => ({ ...l, at: (l.at || 0) + 1.8 }))), { ...MECH, fade: 0.25, noTrim: true, max: 2.6 });
// ---------------- v06g gun pack (1915+): Marlin 39A, Win 21, S&W .357, Model 70, Marlin 336, Thompson, Garand, BAR ----------------
// Real recordings only (Free Firearm Sound Library + Freesound CC0 / CC BY, see sources.js). Clip offsets measured with onsets.js.
{
  const fire = (id, layers, o) => [1, 2, 3].forEach(i => def('weapon/' + id + '-fire' + i, layers[i - 1], { ...SHOT, ...o }));
  // .22 LR: small dry crack, short tail (Ruger Single Six / Mark III, high-passed so there is no body)
  fire('marlin39a', [
    [gun('Ruger Single Six', 'S_14P', 0.663, { hp: 250, r: 1.1, d: 0.6 })],
    [gun('Ruger Single Six', 'S_11P', 4.909, { hp: 220, r: 1.05, d: 0.6 })],
    [gun('Ruger Mark III', 'R_35P', 0.479, { hp: 250, r: 1.12, d: 0.6 })]], { max: 0.45, fade: 0.18 });
  // 12 ga side-by-side: Mossberg 190 + Model 12 stacked, low end added, long boom tail
  fire('win21', [
    [gun('Mossberg', 'N_30P', 1.696, { hp: 40 }), gun('Model 12', 'K_22P', 0.838, { hp: 40, g: 0.6, r: 0.9 })],
    [gun('Mossberg', 'N_30P', 4.959, { hp: 40, r: 0.97 }), gun('Model 12', 'K_22P', 7.443, { hp: 40, g: 0.6, r: 0.88 })],
    [gun('Mossberg', 'N_26P', 0.783, { hp: 40 }), gun('Model 12', 'K_17P', 0.903, { hp: 40, g: 0.6, r: 0.9 })]], { max: 1.8, fade: 0.8, eq: 'bass=g=4:f=90' });
  // .357 Magnum: the .38 revolver pitched down a little plus a 1911 layer for body: sharp and loud
  fire('sw27', [
    [gun('Smith & Wesson 642', 'V_27P', 0.803, { hp: 45, r: 0.95 }), ...mid1911(1.541, 0.938, { hp: 120, g: 0.45, r: 1.12 })],
    [gun('Smith & Wesson 642', 'V_27P', 6.216, { hp: 45, r: 0.93 }), gun('1911', 'A_42P', 0.938, { hp: 120, g: 0.45, r: 1.1 })],
    [...midS38(0.668, 0.803, { hp: 45, r: 0.97 }), ...mid1911(6.655, 4.999, { hp: 120, g: 0.45, r: 1.1 })]], { max: 1.0, fade: 0.45, eq: 'bass=g=3:f=120' });
  // .30-06 hunting rifle: the real Springfield 1917 (.30-06) as is
  fire('model70', [
    [gun('1917', 'B_24P', 1.307, { hp: 40 })],
    [gun('1917', 'B_24P', 6.730, { hp: 40, r: 0.98 })],
    [gun('1917', 'B_16P', 0.604, { hp: 40 })]], { max: 1.5, fade: 0.7 });
  // .30-30: the real Marlin 336 recording, a little lighter than the .30-06
  fire('marlin336', [
    [gun('Marlin 336', 'I_22P', 0.738, { hp: 50 })],
    [gun('Marlin 336', 'I_22P', 6.999, { hp: 50, r: 0.94, eq: 'treble=g=-3:f=3500' })],
    [gun('Marlin 336', 'I_17P', 0.599, { hp: 50 })]], { max: 1.2, fade: 0.5 });
  // M1 Garand (.30-06): the Arisaka recording (labelled .30-06 in the library), plain
  fire('garand', [
    [gun('Arisaka', 'E_25P', 0.524, { hp: 50 })],
    [gun('Arisaka', 'E_25P', 4.026, { hp: 50, r: 0.98 })],
    [gun('Arisaka', 'E_18P', 4.485, { hp: 50, r: 1.02 })]], { max: 1.3, fade: 0.55 });
  // BAR (.30-06, full auto): Tikka .30-06 + Arisaka, higher high-pass and a short tail so the shots do not smear at 550 rpm
  fire('bar', [
    [gun('Tikka', 'W_29P', 0.574, { hp: 70, r: 1.04, d: 1.0 }), gun('Arisaka', 'E_25P', 0.524, { hp: 70, g: 0.5, d: 1.0 })],
    [gun('Tikka', 'W_29P', 5.662, { hp: 70, r: 1.02, d: 1.0 }), gun('Arisaka', 'E_25P', 4.026, { hp: 70, g: 0.5, d: 1.0 })],
    [gun('Tikka', 'W_24P', 5.373, { hp: 70, r: 1.05, d: 1.0 }), gun('Arisaka', 'E_18P', 4.485, { hp: 70, g: 0.5, d: 1.0 })]], { max: 0.65, fade: 0.22 });
  // Thompson (.45 ACP, about 700 rpm): 1911 thump with a PPSh rattle layer, short tail
  fire('thompson', [
    [...mid1911(6.655, 0.938, { hp: 60, r: 0.96 }), gun('PPSh', 'P_30P', 11.419, { hp: 90, g: 0.4, r: 0.95, d: 0.8 })],
    [gun('1911', 'A_42P', 4.999, { hp: 60, r: 0.93, d: 0.8 }), gun('PPSh', 'P_30P', 15.086, { hp: 90, g: 0.4, r: 0.97, d: 0.8 })],
    [...mid1911(1.541, 4.999, { hp: 60, r: 0.95 }), gun('PPSh', 'P_30P', 8.241, { hp: 90, g: 0.4, r: 0.97, d: 0.8 })]], { max: 0.6, fade: 0.22, eq: 'bass=g=2:f=100' });
}
// mechanics
def('weapon/lever-open', [{ s: 'fs:698492', t: 0, d: 0.26 }, { s: 'fs:523402', t: 0.30, d: 0.22, g: 0.5 }], { ...MECH, max: 0.3, fade: 0.06 });
def('weapon/lever-close', [{ s: 'fs:698487', t: 0, d: 0.28 }, { s: 'fs:523402', t: 0.70, d: 0.22, g: 0.5 }], { ...MECH, max: 0.3, fade: 0.06 });
def('weapon/lever-cycle', [{ s: 'fs:698492', t: 0, d: 0.26 }, { s: 'fs:523402', t: 0.30, d: 0.22, g: 0.5 }, { s: 'fs:698487', t: 0, d: 0.28, at: 0.26 }, { s: 'fs:523402', t: 0.70, d: 0.22, g: 0.5, at: 0.26 }], { ...MECH, max: 0.6, fade: 0.1 });
def('weapon/round-insert1', [{ s: 'fs:706980', t: 1.86, d: 0.3 }], { ...MECH, max: 0.3, fade: 0.06 });
def('weapon/round-insert2', [{ s: 'fs:706980', t: 3.16, d: 0.32, r: 1.03 }], { ...MECH, max: 0.32, fade: 0.06 });
def('weapon/round-insert3', [{ s: 'fs:431830', t: 2.78, d: 0.3 }], { ...MECH, max: 0.3, fade: 0.06 });
def('weapon/break-open', [{ s: 'fs:52202', t: 0.30, d: 0.5 }, { s: 'fs:858556', t: 0, d: 0.07, g: 0.6 }], { ...MECH, max: 0.5, fade: 0.1 });
def('weapon/break-close', [{ s: 'fs:858557', t: 0, d: 0.25, lp: 9000 }, { s: 'fs:52202', t: 3.58, d: 0.35, g: 0.6 }], { ...MECH, max: 0.4, fade: 0.08 });
def('weapon/hull-eject1', [{ s: 'fs:436070', t: 1.56, d: 0.7, hp: 300 }], { peak: -9, thr: 0.03, max: 0.7, fade: 0.2 });
def('weapon/hull-eject2', [{ s: 'fs:773860', t: 0.22, d: 0.8, hp: 300, r: 0.95 }], { peak: -9, thr: 0.03, max: 0.8, fade: 0.2 });
def('weapon/revolver-open', [{ s: 'fs:177863', t: 0.27, d: 0.35, lp: 9000, eq: 'bass=g=4:f=200' }], { ...MECH, max: 0.35, fade: 0.08 });
def('weapon/revolver-close', [{ s: 'fs:177863', t: 2.80, d: 0.45, lp: 9000, eq: 'bass=g=4:f=200' }], { ...MECH, max: 0.45, fade: 0.1 });
def('weapon/revolver-eject', [{ s: 'fs:693125', t: 0, d: 1.3 }], { ...MECH, max: 1.3, fade: 0.3 });
def('weapon/revolver-cock', [{ s: 'fs:240698', t: 0.28, d: 0.35, lp: 9000, eq: 'bass=g=4:f=200' }], { ...MECH, max: 0.35, fade: 0.08 });
def('weapon/enbloc-insert', [{ s: 'fs:725399', t: 3.15, d: 0.45 }, { s: 'fs:725399', t: 5.55, d: 0.6, at: 0.5 }], { ...MECH, max: 1.1, fade: 0.15 });
def('weapon/enbloc-ping', [{ s: 'fs:725398', t: 0, d: 1.1 }], { ...MECH, max: 1.1, fade: 0.4, noTrim: true });
// real M1928 Thompson magazine sounds (clearly better than the generic SMG ones)
def('weapon/thompson-magout', [{ s: 'fs:880305', t: 0.07, d: 0.5 }], { ...MECH, max: 0.5, fade: 0.08 });
def('weapon/thompson-magin', [{ s: 'fs:880302', t: 0.40, d: 0.6 }], { ...MECH, max: 0.6, fade: 0.08 });

// ---------------- v052 Lewis gun (0.520.0-pre.1 / pre.2 the US Savage M1917 in .30-06, since v052-303 the British Mk I in .303; 47-round pan, ~550 rpm open bolt) ----------------
// Fire: Mosin Nagant (7.62x54R, near-.30-06 ballistics) takes the BAR/Barrett/Model 70/Garand do not use, pitched down for the heavy gun, plus a
// second layer from an unused Springfield 1917 / Tikka take; low-mid shelf + a 450 Hz bump for the hollow radiator-shroud body, a faint
// metallic clack from the bolt. Short tail (max 0.68 s) for 550 rpm.
{
  const lew = (i, m, mo, mr, b, bo, br) => [
    gun('Mosin Nagant', m, mo, { hp: 55, r: mr, d: 1.0 }),
    gun(b[0], b[1], bo, { hp: 55, g: 0.5, r: br, d: 1.0 }),
    { s: metal('metal_hit_0' + i), t: 0, d: 0.2, g: 0.18, at: 0.035, r: 1.1 - 0.1 * i, hp: 600, lp: 4500 }];
  const L = { ...SHOT, max: 0.68, fade: 0.24, eq: 'bass=g=3:f=170,equalizer=f=450:t=q:w=1.1:g=2.5' };
  def('weapon/lewis-fire1', lew(1, 'M_21P', 9.154, 0.93, ['1917', 'B_16P'], 5.971, 0.9), L);
  def('weapon/lewis-fire2', lew(2, 'M_26P', 6.101, 0.91, ['Tikka', 'W_24P'], 0.753, 0.88), L);
  def('weapon/lewis-fire3', lew(3, 'M_21P', 14.133, 0.95, ['1917', 'B_24P'], 1.307, 0.92), L);
}
const lewisPan = {
  off: [{ s: metal('lock_open_01'), t: 0, d: 0.2, hp: 200 }, { s: 'fs:256912', t: 0.93, d: 0.32, r: 0.7, g: 0.8, at: 0.14 }, { s: metal('metal_falling_02'), t: 0, d: 0.4, g: 0.35, r: 0.9, at: 0.2, lp: 5000, hp: 200 }],
  on: [{ s: metal('metal_slam_01'), t: 0, d: 0.35, r: 0.75, lp: 3200, hp: 150 }, { s: metal('metal_hit_05'), t: 0, d: 0.25, g: 0.5, at: 0.1, r: 0.8, lp: 3000 }, { s: metal('metal_close_01'), t: 0, d: 0.3, g: 0.6, at: 0.34, r: 1.1, hp: 250 }],
};
def('weapon/lewis-panoff', lewisPan.off, { ...MECH, max: 0.55, fade: 0.1 });
def('weapon/lewis-panon', lewisPan.on, { ...MECH, max: 0.65, fade: 0.1 });
def('weapon/reload-lewis', seq(lewisPan.off, lewisPan.on.map(l => ({ ...l, at: (l.at || 0) + 1.3 })), at('charge-rifle', 2.4, { r: 0.9 })), RL);

// ---------------- v052-303 Lee-Enfield SMLE Mk III* (.303 British, bolt action) ----------------
// Fire: the library has no Lee-Enfield; the Mosin Nagant (7.62x54R: a rimmed full-power military bolt rifle of the same era and power
// as the .303) is the closest real recording. Takes the Lewis gun does not use (it uses M_21P 9.154 / 14.133 and M_26P 6.101, pitched
// down with a shroud EQ; the Barrett pitches 1.033 / 5.019 down by 0.7), plain and at their own pitch, a Model 70 length tail.
// Charger: the charger seated in the guide (a short steel click) and the five rounds thumbed down into the magazine (the quick run of
// cartridge clicks of the Sauer 404 magazine take, sped up a little). Bolt open / close / cycle: the shared Mosin bolt sounds.
{
  const S3 = { ...SHOT, max: 1.5, fade: 0.7 };
  def('weapon/smle-fire1', [gun('Mosin Nagant', 'M_21P', 5.019, { hp: 40 })], S3);
  def('weapon/smle-fire2', [gun('Mosin Nagant', 'M_21P', 1.033, { hp: 40, r: 0.98, eq: 'treble=g=-2:f=3500' })], S3);
  def('weapon/smle-fire3', [gun('Mosin Nagant', 'M_26P', 10.741, { hp: 40, r: 1.01 })], S3);
}
def('weapon/smle-charger', [{ s: metal('lock_open_01'), t: 0, d: 0.16, hp: 250, r: 1.25 }, { s: 'fs:431830', t: 6.45, d: 0.8, r: 1.15, at: 0.2 }], { ...MECH, max: 1.0, fade: 0.12 });
// ---------------- v053-mauser Mauser Kar98k (7.92x57mm, bolt action, 600 mm barrel) ----------------
// Fire: the library has no Kar98k. The two full-power military bolt rifles of the era (Springfield 1917 .30-06 and the Arisaka) are the
// closest recordings, and every loud take of them is already used (Model 70: B_24P 1.307 / 6.730, B_16P 0.604; Lewis: B_16P 5.971; Garand and
// BAR: E_25P 0.524 / 4.026, E_18P 4.485). The one unused shot is the Arisaka E_18P at 0.359 (fire1 and, with a brighter top and a little
// B_16P crack, fire2); fire3 is the B_24P 6.730 take pitched well down (0.90) with a duller top, a heavier 7.92 / 600 mm report than the Model 70's 0.98.
{
  const S3 = { ...SHOT, max: 1.4, fade: 0.65 };
  def('weapon/kar98k-fire1', [gun('Arisaka', 'E_18P', 0.359, { hp: 45, r: 0.97 })], S3);
  def('weapon/kar98k-fire2', [gun('Arisaka', 'E_18P', 0.359, { hp: 45, r: 1.04, eq: 'treble=g=2:f=3000' }), gun('1917', 'B_16P', 0.604, { hp: 90, g: 0.35, r: 1.12 })], S3);
  def('weapon/kar98k-fire3', [gun('1917', 'B_24P', 6.730, { hp: 45, r: 0.90, eq: 'treble=g=-2:f=3500' })], S3);
}

// ---------------- 0.600 pre.1 (v053-ppsh) PPSh-41 (7.62x25 Tokarev, open bolt, about 1000 rpm, 71-round drum) ----------------
// Fire: the library's own PPSh recordings (near, front of the shooter). fire1 = the second round of the first short burst of P_32P
// (its start carries the first round's decay, the burst's body); fire2 / fire3 = single shots of P_30P the other guns do not use as their main
// layer (the UMP-45 builds on 0.968 / 4.385 / 8.241, the Thompson adds 11.419 / 15.086 / 8.241 as a quiet rattle at 0.4). Short tail
// (max 0.5 s) so the rounds do not smear at 60 ms a round.
// Drum (CC0 metal and wood pack): out = the catch clicks, the drum slides down off the housing, the rounds shift inside; in = the feed
// tower knocks into the housing, the palm slaps it home, the catch clicks.
{
  const P = { ...SHOT, max: 0.5, fade: 0.2, eq: 'bass=g=2:f=110' };
  def('weapon/ppsh-fire1', [gun('PPSh', 'P_32P', 0.888, { hp: 60, d: 0.8 })], P);
  def('weapon/ppsh-fire2', [gun('PPSh', 'P_30P', 15.086, { hp: 60, r: 0.98, d: 0.8, eq: 'treble=g=-2:f=3500' })], P);   // the second burst of P_32P (4.535) baked 2.8 LU louder than the class
  def('weapon/ppsh-fire3', [gun('PPSh', 'P_30P', 11.419, { hp: 60, r: 1.02, d: 0.8 })], P);
}
def('weapon/ppsh-drumout', [{ s: metal('lock_open_01'), t: 0, d: 0.18, hp: 200, r: 1.2 }, { s: metal('metal_open_01'), t: 0, d: 0.35, g: 0.7, r: 0.9, at: 0.08, lp: 5000, hp: 150 },
  { s: metal('metal_spring_01'), t: 0, d: 0.25, g: 0.3, r: 1.1, at: 0.14, hp: 300 }], { ...MECH, max: 0.6, fade: 0.1 });
def('weapon/ppsh-drumin', [{ s: metal('metal_hit_03'), t: 0, d: 0.2, r: 0.85, lp: 4000, hp: 120 }, { s: metal('metal_slam_01'), t: 0, d: 0.3, g: 0.9, r: 0.9, at: 0.12, lp: 3500, hp: 120 },
  { s: metal('lock_open_01'), t: 0, d: 0.16, g: 0.6, r: 1.3, at: 0.22, hp: 250 }], { ...MECH, max: 0.6, fade: 0.1 });

// ---------------- v053-mp40 MP40 (9 mm Parabellum, open bolt, about 500 rpm) ----------------
// Fire: the library's Carl Gustav M45 (the Swedish K: a 9 mm open-bolt submachine gun of the same kind, 600 rpm) is the closest real
// recording. The MP5 uses its single-shot take G_31P; the MP40 uses the LAST shot of the near short / long bursts (G_33P, G_35P: a
// clean tail after the burst), pitched down 4-9 % for the heavier, slower bolt and with a small low shelf; Thompson-length tail.
{
  const M4 = { ...SHOT, max: 0.6, fade: 0.22, eq: 'bass=g=2:f=120' };
  def('weapon/mp40-fire1', [gun('Carl Gustav M45', 'G_33P', 0.639, { r: 0.94, hp: 70 })], M4);
  def('weapon/mp40-fire2', [gun('Carl Gustav M45', 'G_33P', 8.201, { r: 0.91, hp: 70, eq: 'treble=g=-2:f=4000' })], M4);
  def('weapon/mp40-fire3', [gun('Carl Gustav M45', 'G_35P', 1.063, { r: 0.96, hp: 70 })], M4);
}

// ---------------- v053-54r Mosin-Nagant M91/30 and SVD Dragunov (7.62x54R) ----------------
// The library's Mosin takes are all in use already (smle 5.019 / 1.033 / 10.741, barrett 1.033 / 5.019 / 1.137, lewis 9.154 / 14.133 / 6.101), so the
// Mosin rifle gets takes at their own pitch: each one raised (x1.04-1.08, the SMLE sits at 0.98-1.01, the Lewis and Barrett pitch down) and with a
// harsher top end, the bigger and sharper unsuppressed 730 mm bolt rifle. Mosin fire1 pairs the 1.137 take (the Barrett's, pitched down there)
// with M_26P, fire2 the Lewis's 9.154 shot, fire3 the Lewis's 14.133 shot, each at a different pitch/EQ than there.
// SVD: shorter and sharper (slotted flash hider, 620 mm barrel): the same cartridge at a higher pitch (x1.10-1.15), HP 90 Hz so it is thinner
// than the Mosin, a short tail, plus a low-gain layer of the SKS (gas-operated semi-auto, 7.62x39) crack/clack from 1.5 kHz up, 25 ms late: the action.
{
  const MS = { ...SHOT, max: 1.7, fade: 0.8 }, SV = { ...SHOT, max: 1.2, fade: 0.5 };
  def('weapon/mosin-fire1', [gun('Mosin Nagant', 'M_26P', 1.137, { hp: 40, r: 1.05, eq: 'treble=g=2:f=3000' })], MS);
  def('weapon/mosin-fire2', [gun('Mosin Nagant', 'M_21P', 9.154, { hp: 40, r: 1.04 })], { ...MS, eq: 'bass=g=2:f=120' });
  def('weapon/mosin-fire3', [gun('Mosin Nagant', 'M_21P', 14.133, { hp: 50, r: 1.08, eq: 'treble=g=1.5:f=3500' })], MS);
  const svd = (file, on, r, sf, so, eq) => [gun('Mosin Nagant', file, on, { hp: 90, r, eq }),
    { ...gun('SKS', sf, so, { hp: 1500, g: 0.3, d: 0.4 }), at: 0.025 }];
  def('weapon/svd-fire1', svd('M_26P', 6.101, 1.12, 'U_19P', 2.614, 'treble=g=3:f=3500'), SV);
  def('weapon/svd-fire2', svd('M_21P', 5.019, 1.15, 'U_14P', 13.290, 'treble=g=2:f=4000'), SV);
  def('weapon/svd-fire3', svd('M_26P', 10.741, 1.10, 'U_19P', 12.786, 'treble=g=2.5:f=3000'), SV);
}

// ---------------- v0.700 sawn-off Winchester 21, TT-33, MG 42 ----------------
// Sawn-off (12 ga, 12 in barrels): the Model 12 and Nova shells, pitched up and brighter with less bass than the Model 21: a short barrel
// gives a sharper, harder blast. Shorter tail.
// TT-33 (7.62x25 Tokarev): the library's PPSh recordings are the same cartridge; its single shots, pitched up a little for the light
// pistol, with a pistol length tail (the UMP-45 uses the same takes pitched down under a 1911).
// MG 42 (7.92x57, 1200 rpm): Mosin Nagant (full-power rifle) under SKS takes for the crack, one rifle take at three pitches so a burst stays level, thinned out low down (hp 90) and
// cut short (0.42 s), so 20 rounds a second run together as the ripping sound and not as mush.
{
  const SO = { ...SHOT, max: 1.25, fade: 0.55, eq: 'treble=g=3:f=2500' };
  def('weapon/sawnoff-fire1', [gun('Model 12', 'K_17P', 7.054, { hp: 55, r: 1.05 }), gun('Nova', 'O_21P', 3.462, { hp: 70, g: 0.6, r: 1.1 })], SO);
  def('weapon/sawnoff-fire2', [gun('Nova', 'O_21P', 0.429, { hp: 55, r: 1.08 }), gun('Model 12', 'K_17P', 0.903, { hp: 70, g: 0.6, r: 1.1 })], SO);
  def('weapon/sawnoff-fire3', [gun('Model 12', 'K_17P', 7.054, { hp: 55, r: 0.99 }), gun('Mossberg', 'N_30P', 4.959, { hp: 70, g: 0.6, r: 1.12 })], SO);
  const TT = { ...SHOT, max: 0.75, fade: 0.3, eq: 'treble=g=2:f=3000' };
  def('weapon/tt33-fire1', [gun('PPSh', 'P_30P', 0.968, { hp: 65, r: 1.07, d: 1.2 })], TT);
  def('weapon/tt33-fire2', [gun('PPSh', 'P_30P', 4.385, { hp: 65, r: 1.04, d: 1.2 })], TT);
  def('weapon/tt33-fire3', [gun('PPSh', 'P_30P', 8.241, { hp: 65, r: 1.10, d: 1.2 })], TT);
  const M42 = { ...SHOT, max: 0.42, fade: 0.17, eq: 'treble=g=2:f=2800' };
  const mg = (m, mo, mr, u, uo) => [gun('Mosin Nagant', m, mo, { hp: 90, r: mr, d: 0.8 }), gun('SKS', u, uo, { hp: 110, g: 0.55, r: 1.05, d: 0.8 })];
  def('weapon/mg42-fire1', mg('M_26P', 1.137, 1.06, 'U_19P', 2.614), M42);
  def('weapon/mg42-fire2', mg('M_26P', 1.137, 1.02, 'U_19P', 8.012), M42);
  def('weapon/mg42-fire3', mg('M_26P', 1.137, 1.10, 'U_19P', 12.786), M42);
}

module.exports = { R };
