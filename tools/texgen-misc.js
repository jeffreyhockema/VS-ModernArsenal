// Detail textures for non-gun items (pure Node). Run: node tools/texgen-misc.js
'use strict';
const fs = require('fs'), path = require('path'), zlib = require('zlib');
const TEX = path.resolve(__dirname, '..', 'ModernArsenal/assets/modernarsenal/textures');

const crcT = (() => { const t = []; for (let n = 0; n < 256; n++) { let c = n; for (let k = 0; k < 8; k++) c = c & 1 ? 0xEDB88320 ^ (c >>> 1) : c >>> 1; t[n] = c >>> 0; } return t; })();
const crc = b => { let c = 0xFFFFFFFF; for (const x of b) c = crcT[(c ^ x) & 255] ^ (c >>> 8); return (c ^ 0xFFFFFFFF) >>> 0; };
function png(w, h, rgba) {
  const raw = Buffer.alloc((w * 4 + 1) * h);
  for (let y = 0; y < h; y++) { raw[y * (w * 4 + 1)] = 0; rgba.copy(raw, y * (w * 4 + 1) + 1, y * w * 4, (y + 1) * w * 4); }
  const chunk = (t, d) => { const l = Buffer.alloc(4); l.writeUInt32BE(d.length); const td = Buffer.concat([Buffer.from(t), d]); const c = Buffer.alloc(4); c.writeUInt32BE(crc(td)); return Buffer.concat([l, td, c]); };
  const ih = Buffer.alloc(13); ih.writeUInt32BE(w, 0); ih.writeUInt32BE(h, 4); ih[8] = 8; ih[9] = 6;
  return Buffer.concat([Buffer.from([137, 80, 78, 71, 13, 10, 26, 10]), chunk('IHDR', ih), chunk('IDAT', zlib.deflateSync(raw)), chunk('IEND', Buffer.alloc(0))]);
}
class Img {
  constructor(n) { this.w = this.h = n; this.d = Buffer.alloc(n * n * 4); }
  set(x, y, c, a = 255) { if (x < 0 || y < 0 || x >= this.w || y >= this.h) return; const i = (y * this.w + x) * 4; this.d[i] = Math.max(0, Math.min(255, c[0])); this.d[i + 1] = Math.max(0, Math.min(255, c[1])); this.d[i + 2] = Math.max(0, Math.min(255, c[2])); this.d[i + 3] = a; }
  get(x, y) { const i = (y * this.w + x) * 4; return [this.d[i], this.d[i + 1], this.d[i + 2]]; }
  fill(fn) { for (let y = 0; y < this.h; y++) for (let x = 0; x < this.w; x++) { const r = fn(x, y); this.set(x, y, r.slice(0, 3), r[3] === undefined ? 255 : r[3]); } return this; }
  shade(f) { for (let y = 0; y < this.h; y++) for (let x = 0; x < this.w; x++) { const c = this.get(x, y), k = f(x, y); const i = (y * this.w + x) * 4; this.set(x, y, c.map(v => v + k), this.d[i + 3]); } return this; }
  edges(hi = 30, lo = 35) { // 1px edge highlight (top/left) and dark seam (bottom/right)
    for (let i = 0; i < this.w; i++) { this.add(i, 0, hi); this.add(0, i, hi * 0.6); this.add(i, this.h - 1, -lo); this.add(this.w - 1, i, -lo * 0.6); } return this; }
  add(x, y, k) { const c = this.get(x, y), i = (y * this.w + x) * 4; this.set(x, y, c.map(v => v + k), this.d[i + 3]); }
  save(rel) { const p = path.join(TEX, rel + '.png'); fs.mkdirSync(path.dirname(p), { recursive: true }); fs.writeFileSync(p, png(this.w, this.h, this.d)); console.log(rel); }
}
const n = (x, y, s = 1) => { let h = (x * 374761393 + y * 668265263 + s * 2147483647) >>> 0; h = (h ^ (h >>> 13)) * 1274126177 >>> 0; return ((h ^ (h >>> 16)) & 255) / 255 - 0.5; };
// cylindrical shading across u (specular at ~28%, dark right)
const cyl = x => { const u = x / 31; return 18 * Math.exp(-Math.pow((u - 0.28) / 0.14, 2)) - 28 * Math.pow(Math.max(0, u - 0.55) / 0.45, 1.5) + 6; };
function metal(base, noise = 5) { return new Img(32).fill((x, y) => base.map(v => v + n(x, y) * noise)).shade((x, y) => cyl(x) - y * 0.35); }

// ---------- attachments (64 px: 2x texel density, same 0..32 UV space) ----------
const cyl64 = x => { const u = x / 63; return 18 * Math.exp(-Math.pow((u - 0.28) / 0.14, 2)) - 28 * Math.pow(Math.max(0, u - 0.55) / 0.45, 1.5) + 6; };
{ // coated optical glass: a blue-green anti-reflection tint that warms to amber at the lower edge, a soft vertical gradient, a faint rim reflection
  // and one soft diagonal sheen. No reticle (the ADS overlays draw those)
  const N = 64, im = new Img(N);
  for (let y = 0; y < N; y++) for (let x = 0; x < N; x++) {
    const dx = (x - 31.5) / 32, dy = (y - 31.5) / 32, d = Math.min(1, Math.sqrt(dx * dx + dy * dy)), k = 1 - d * d, v = y / (N - 1);
    // base coat: teal in the upper half, a purple-amber bloom at the bottom (the two coatings of a real objective)
    let c = [18 + 26 * k + 34 * v * v, 52 + 50 * k - 14 * v, 62 + 48 * k - 28 * v], a = 240;
    const diag = (x + y) - 36;               // soft sheen band, top-left
    if (diag > -6 && diag < 8 && x + y < 64) { const t = Math.max(0, 1 - Math.abs(diag - 1) / 7); const hl = t * t * 0.5; c = c.map((q, i) => q + (200 - q + i * 6) * hl); }
    const rim = Math.max(0, d - 0.82) / 0.18;   // inner rim reflection: a lighter ring just inside the edge
    if (rim > 0 && rim < 1) c = c.map(q => q + 38 * Math.sin(rim * Math.PI));
    if (x === 0 || y === 0 || x === N - 1 || y === N - 1) c = [8, 14, 16];
    im.set(x, y, c, a);
  }
  im.save('item/attachment/lens');
}
{ // clear window for the red dot's rear lens: nearly transparent, faintly amber, one small glint
  new Img(64).fill((x, y) => { let c = [58, 44, 22], a = 130; const diag = (x + y) - 30; if (diag > -2 && diag < 3 && x + y < 46) { c = [150, 124, 80]; a = 175; }
    if (x === 0 || y === 0 || x === 63 || y === 63) { c = [8, 8, 8]; a = 255; } return [c[0], c[1], c[2], a]; }).save('item/attachment/lensclear');
}
{ // red-dot front lens: ruby-tinted glass with a bright amber-red bloom toward the lower edge and a glint
  new Img(64).fill((x, y) => { const dx = (x - 31.5) / 32, dy = (y - 31.5) / 32, d = Math.sqrt(dx * dx + dy * dy), k = Math.max(0, 1 - d), v = y / 63;
    let c = [70 + 70 * k + 50 * v * v, 14 + 14 * k + 10 * v, 18 + 12 * k], a = 235; const diag = (x + y) - 34; if (diag > -3 && diag < 5 && x + y < 58) { c = [225, 170, 160]; }
    const rim = Math.max(0, d - 0.84) / 0.16; if (rim > 0 && rim < 1) c = c.map(q => q + 30 * Math.sin(rim * Math.PI));
    if (x === 0 || y === 0 || x === 63 || y === 63) { c = [14, 8, 8]; a = 255; } return [c[0], c[1], c[2], a]; }).save('item/attachment/reddotlens');
}
{ // anodized aluminium: matte black with faint horizontal machining streaks (optics and laser bodies)
  new Img(64).fill((x, y) => { const b = 30 + n(x, y) * 8 + n(0, y, 77) * 6; return [b, b + 1, b + 4]; }).save('item/attachment/anodized');
}
{ // navy anodised aluminium (red dot housing)
  new Img(64).fill((x, y) => { const b = n(x, y) * 7 + n(0, y, 77) * 5; return [30 + b, 44 + b, 74 + b]; }).save('item/attachment/anodblue');
}
{ // ACOG fibre strip: orange tube with bright core, end glints, coil rings
  new Img(64).fill((x, y) => { const m = 1 - Math.abs(y - 31.5) / 32; const ring = (x % 16 < 2) ? -30 : 0; return [215 + 40 * m + ring, 110 + 100 * m + ring, 15 + 70 * m + ring]; })
    .shade((x, y) => -((x < 5 || x > 58) ? 45 : 0) + (y < 3 ? 25 : y > 60 ? -30 : 0)).save('item/attachment/fibre');
}
{ // turret: gunmetal with ticks, long ticks, knurled band, seam
  const im = new Img(64).fill((x, y) => { const b = 64 + n(x, y) * 7; return [b, b + 2, b + 8]; }).shade((x, y) => cyl64(x) * 0.7 - y * 0.15);
  for (let x = 2; x < 62; x += 4) for (let y = 12; y < ((x - 2) % 16 === 0 ? 34 : 26); y++) im.add(x, y, 42);
  for (let x = 0; x < 64; x++) { im.add(x, 42, -34); im.add(x, 43, 26); }
  for (let y = 46; y < 62; y++) for (let x = 0; x < 64; x++) if (((x + y) % 4 < 2) !== ((x - y + 64) % 4 < 2)) im.add(x, y, 16);
  im.edges(34, 40).save('item/attachment/turret');
}
{ // knurl: fine diamond pattern
  new Img(64).fill((x, y) => { const v = ((x + y) % 6 < 3) !== ((x - y + 96) % 6 < 3); const b = v ? 84 : 36; return [b, b + 1, b + 5]; }).edges(18, 28).save('item/attachment/knurl');
}
{ // suppressor: matte, baffle seams, gas ports, end bands
  const im = new Img(64).fill((x, y) => { const b = 66 + n(x, y) * 8; return [b, b + 3, b + 9]; }).shade((x, y) => cyl64(x) * 0.45 + (y < 6 ? 6 : 0));
  for (let x = 0; x < 64; x++) for (const y of [0, 21, 42]) { im.add(x, y, -26); im.add(x, y + 1, 20); im.add(x, y + 2, 8); }
  for (let y = 0; y < 64; y++) for (const x of [0, 32]) { im.add(x, y, -22); im.add(x + 1, y, 16); }
  for (let y = 8; y < 40; y += 9) for (let x = 6; x < 64; x += 16) { for (let a = 0; a < 3; a++) for (let b = 0; b < 3; b++) im.add(x + a, y + b, -30); } // gas port dimples
  im.edges(14, 24).save('item/attachment/suppressor');
}

// ---------- ammo ----------
const cyl2 = (base, extra) => new Img(32).fill((x, y) => base.map(v => v + n(x, y) * 4)).shade((x, y) => cyl(x) + (extra ? extra(x, y) : 0));
cyl2([205, 160, 60], (x, y) => (y < 2 ? 25 : y > 29 ? -40 : 0)).edges(20, 30).save('item/ammo/case');
cyl2([186, 108, 58], (x, y) => 22 - y * 1.2).edges(30, 40).save('item/ammo/jacket');
cyl2([116, 118, 128], (x, y) => 20 - y * 1.2).edges(30, 40).save('item/ammo/lead');
{ // headstamp: brass disc, ring, primer
  const im = new Img(32).fill((x, y) => { const b = 190 + n(x, y) * 8; return [b, b * 0.78, b * 0.3]; });
  for (let y = 0; y < 32; y++) for (let x = 0; x < 32; x++) { const d = Math.hypot(x - 15.5, y - 15.5);
    if (d > 13 && d < 15) im.add(x, y, -50); if (d > 8.5 && d < 10) im.add(x, y, -55); if (d < 5) { im.set(x, y, [170 + 30 * (1 - d / 5), 110, 70]); } if (d > 4.5 && d < 5.8) im.add(x, y, -50);
    if ((Math.abs(x - 15.5) < 1.2 && d > 10.5 && d < 13) || (Math.abs(y - 15.5) < 1.2 && d > 10.5 && d < 13)) im.add(x, y, -30); }
  im.save('item/ammo/headstamp');
}
{ // shotshell hull: red plastic, subtle vertical ribs, no cylinder shading (tile mode: each face shows a slice)
  new Img(32).fill((x, y) => [176 + n(x, y) * 8 - (x % 4 === 0 ? 12 : 0), 38 + n(x, y, 3) * 4, 32 + n(x, y, 5) * 4]).save('item/ammo/shell');
  new Img(32).fill((x, y) => { const b = n(x, y) * 8; return [205 + b, 160 + b, 60 + b]; }).edges(14, 20).save('item/ammo/shellbase');
  // crimp: darker red with a 6-point star fold
  new Img(32).fill((x, y) => { const dx = x - 15.5, dy = y - 15.5, ang = Math.atan2(dy, dx), d = Math.hypot(dx, dy); const star = Math.abs(Math.sin(ang * 3)) < 0.12 && d > 1.5; const c = star ? 60 : 118; return [c + n(x, y) * 6, c * 0.2 + 6, c * 0.18 + 6]; }).save('item/ammo/shellcrimp');
}
// ammo tray card, one distinct hue per caliber (identity at icon size) + a label strip with a caliber colour bar and tick marks
const trayTint = { '9mm': [96, 128, 176], '45acp': [60, 112, 58], '50ae': [46, 46, 52], '556': [150, 158, 48], '762x39': [168, 72, 44], '762x51': [190, 162, 96], '50bmg': [36, 94, 86], '12ga': [168, 62, 52],
  '22lr': [222, 208, 160], '3030': [102, 54, 40], '3006': [112, 114, 126], '357': [126, 80, 150],   // v06g-gunpack
  '303': [44, 58, 104],   // 0.520: .303 British, navy
  '762x25': [118, 104, 64],   // 0.600.0-pre.1 PPSh: 7.62x25 Tokarev, Soviet khaki
  '762x54r': [86, 96, 52],   // 0.600 pre.1: 7.62x54mmR, olive drab (the Soviet spam-can green)
  '792x57': [86, 98, 78],   // 0.600 pre.1: 7.92x57mm Mauser, field grey-green
  pistol: [140, 142, 150], rifle: [92, 102, 60] };   // v053-simpleammo: the class rounds of a Simple Ammo world (light grey pistol, olive drab rifle)
const trayTicks = { '9mm': 2, '45acp': 3, '50ae': 4, '556': 3, '762x39': 4, '762x51': 5, '50bmg': 6, '12ga': 5, '22lr': 1, '3030': 4, '3006': 5, '357': 3, '303': 5, '762x25': 2, pistol: 2, rifle: 5, '762x54r': 5, '792x57': 5 };   // size class: more ticks = bigger round
for (const [k, t] of Object.entries(trayTint)) {
  new Img(64).fill((x, y) => { const f = n(x, y) * 10 + (x % 16 < 1 ? -6 : 0); return [t[0] + f, t[1] + f, t[2] + f]; }).save('item/ammo/tray-' + k);
  const dark = t.map(v => Math.max(0, v * 0.45)), im = new Img(16).fill((x, y) => [236 + n(x, y) * 5, 232 + n(x, y) * 5, 216 + n(x, y) * 5]);
  for (let y = 0; y < 16; y++) for (let x = 0; x < 16; x++) { if (y < 4) im.set(x, y, t.map(v => v * 1.05)); if (y === 0 || y === 15) im.add(x, y, -40); }
  for (let i = 0; i < trayTicks[k]; i++) for (let y = 7; y < 14; y++) { im.set(2 + i * 2, y, dark); }
  im.save('item/ammo/traylabel-' + k);
}
new Img(16).fill((x, y) => [232 + n(x, y) * 6, 228 + n(x, y) * 6, 212 + n(x, y) * 6]).shade((x, y) => (y === 0 || y === 15 ? -40 : 0)).save('item/ammo/traylabel');

// ---------- primers: a label / band colour and a cup metal per size, so the six sizes read apart ----------
const PRIMER = { small: { lab: [58, 160, 72], cup: [196, 112, 62] }, largepistol: { lab: [44, 110, 200], cup: [200, 118, 66] }, smallrifle: { lab: [206, 52, 44], cup: [196, 198, 204] },
  largerifle: { lab: [228, 182, 32], cup: [200, 202, 208] }, shotshell: { lab: [140, 62, 180], cup: [214, 170, 66] }, '50bmg': { lab: [236, 234, 226], cup: [70, 74, 82] },
  pistol: { lab: [150, 152, 160], cup: [198, 114, 64] }, rifle: { lab: [96, 108, 62], cup: [200, 202, 208] } };   // v053-simpleammo: the class primers
for (const [k, p] of Object.entries(PRIMER)) {
  const im = new Img(32).fill((x, y) => p.lab.map(v => v + n(x, y) * 5));
  // v060-fix-items: the label is the round lid top now, so a frame (not two rules = stripes) and a centre dot for the .50 BMG
  const rule = k === '50bmg' ? [24, 24, 26] : p.lab.map(v => v * 0.45);
  for (let y = 0; y < 32; y++) for (let x = 0; x < 32; x++) if (Math.min(x, y, 31 - x, 31 - y) >= 2 && Math.min(x, y, 31 - x, 31 - y) < 4) im.set(x, y, rule);
  if (k === '50bmg') for (let y = 0; y < 32; y++) for (let x = 0; x < 32; x++) if (Math.hypot(x - 15.5, y - 15.5) < 7) im.set(x, y, [24, 24, 26]);
  im.save('item/handloading/primerlabel-' + k);
  new Img(32).fill((x, y) => p.cup.map(v => v + n(x, y) * 4)).edges(34, 30).save('item/handloading/primercup-' + k);
}
// ---------- priming compound (v060-fix-items): a tin with a bright red label band (a white rule across it) and a pale yellow-grey paste ----------
{ const im = new Img(32).fill((x, y) => [188 + n(x, y) * 8, 44 + n(x, y, 3) * 5, 36 + n(x, y, 5) * 5]).shade((x, y) => cyl(x) * 0.6);
  for (let x = 0; x < 32; x++) { for (const y of [0, 1, 30, 31]) im.add(x, y, -55); for (const y of [13, 14, 15, 16, 17]) im.set(x, y, [232 + n(x, y) * 5, 226 + n(x, y) * 5, 208 + n(x, y) * 5]); }
  im.save('item/handloading/compoundlabel');
  new Img(32).fill((x, y) => { const b = n(x, y) * 14 + (n(x >> 1, y >> 1, 7) > 0.25 ? -16 : 0); return [214 + b, 204 + b, 162 + b]; }).save('item/handloading/paste'); }
// ---------- case dies: a coloured caliber band (the tray's hue) with dark rules ----------
for (const [k, t] of Object.entries(trayTint)) {
  const im = new Img(32).fill((x, y) => t.map(v => v + n(x, y) * 5)).shade((x, y) => cyl(x) * 0.5);
  for (let x = 0; x < 32; x++) for (const y of [0, 1, 30, 31]) im.add(x, y, -60);
  im.save('item/handloading/dieband-' + k);
}
// ---------- gun parts: rough forged iron (warm brown-grey, pitted) vs bright machined steel ----------
// v060-fix2-rust2: the two metals are told apart the vanilla way, by the colour of their ingots (iron ingot ~ 88,77,71 warm brown-grey,
// steel ~ 107,105,103 neutral and lighter): the iron parts were a near-black brown and the steel parts the dark gun palette, so at slot
// size every part was a dark blob in one of two near-identical darks
new Img(32).fill((x, y) => { const b = 90 + n(x, y) * 14 + (n(x >> 1, y >> 1, 9) > 0.3 ? -16 : 0) + (n(x >> 2, y >> 2, 4) > 0.38 ? 8 : 0); return [b + 12, b + 2, b - 6]; }).edges(16, 24).save('item/gunpart/iron');
// v060-fix-rust: the filed / polished bearing surfaces of an iron part (chamber, lugs, crown, pins, selector), so an iron part is not one dark blob
new Img(32).fill((x, y) => { const b = 132 + n(x, y) * 12 + (n(x >> 1, y >> 1, 11) > 0.45 ? -10 : 0); return [b + 10, b + 3, b - 5]; }).edges(16, 20).save('item/gunpart/iron-bright');
// v060-fix2-rust2: the steel parts' machined steel (fine lengthwise tool marks) and its polished bearing surfaces
new Img(32).fill((x, y) => { const b = 118 + n(x, y) * 6 + n(0, y, 5) * 12; return [b - 3, b, b + 5]; }).edges(18, 24).save('item/gunpart/steel');
new Img(32).fill((x, y) => { const b = 166 + n(x, y) * 6 + n(0, y, 6) * 10; return [b - 2, b + 1, b + 6]; }).edges(16, 22).save('item/gunpart/steel-bright');

// ---------- grenades ----------
{ // frag: olive, segmented grid with highlighted cells
  const im = new Img(32).fill((x, y) => { const b = n(x, y) * 6; return [74 + b, 84 + b, 48 + b]; });
  for (let y = 0; y < 32; y++) for (let x = 0; x < 32; x++) { const gx = x % 6, gy = y % 6; if (gx === 0 || gy === 0) im.add(x, y, -34); else if (gx === 1 || gy === 1) im.add(x, y, 14); }
  im.save('item/grenade/frag');
}
{ // flash: dark steel w/ rolled seams + ports hint
  const im = new Img(32).fill((x, y) => { const b = 50 + n(x, y) * 6; return [b, b + 1, b + 4]; });
  for (let y = 0; y < 32; y += 8) for (let x = 0; x < 32; x++) { im.add(x, y, -22); im.add(x, y + 1, 14); }
  for (let x = 0; x < 32; x += 11) for (let y = 0; y < 32; y++) im.add(x, y, -15);
  im.save('item/grenade/flash');
}
metal([150, 154, 160], 5).edges(45, 40).save('item/grenade/metal');
new Img(32).fill((x, y) => { const b = 14 + n(x, y) * 4; return [b, b, b + 2]; }).save('item/grenade/hole');   // vent holes: dark, not black paint

// ---------- misc ----------
{ // rocket warhead: olive with seams and rivets
  const im = new Img(32).fill((x, y) => { const b = n(x, y) * 5; return [62 + b, 72 + b, 42 + b]; });
  for (let x = 0; x < 32; x++) for (const y of [0, 11, 22]) { im.add(x, y, -30); im.add(x, y + 1, 14); }
  for (let y = 0; y < 32; y++) im.add(16, y, -20);
  for (let y = 4; y < 32; y += 11) for (let x = 3; x < 32; x += 5) { im.add(x, y, 28); im.add(x, y + 1, -22); }
  im.save('item/misc/warhead');
}
{ // stencil colour band: yellow with dark rules and tick blocks (no text)
  const im = new Img(32).fill((x, y) => [212 + n(x, y) * 6, 176, 40]);
  for (let x = 0; x < 32; x++) for (const y of [2, 3, 28, 29]) im.add(x, y, -75);
  for (let x = 4; x < 28; x += 6) for (let y = 9; y < 22; y++) { im.add(x, y, -85); im.add(x + 1, y, -85); }
  im.save('item/misc/band');
}
{ // cloth weave
  new Img(32).fill((x, y) => { const t = (x + y) % 2 ? 8 : -8; const th = (x % 4 === 0 || y % 4 === 0) ? -14 : 0; return [154 + t + th + n(x, y) * 8, 128 + t + th + n(x, y) * 8, 88 + t + th + n(x, y) * 6]; }).save('item/misc/cloth');
}
{ // bench detail (16x16): machined steel, bright edges, dark seams
  const im = new Img(16).fill((x, y) => { const b = 100 + n(x, y) * 8 + (15 - y) * 1.5 + (x < 8 ? 8 : 0); return [b, b + 2, b + 6]; });
  for (let i = 0; i < 16; i++) { im.add(i, 0, 45); im.add(0, i, 25); im.add(i, 15, -50); im.add(15, i, -35); }
  for (let x = 3; x < 13; x++) im.add(x, 8, -22);
  im.save('block/gunsmithbench/detail');
}
{ // leather mat: brown pebbled leather with a stitched edge (1 px light dashes, 2 px in)
  const im = new Img(32).fill((x, y) => [112 + n(x, y) * 10, 70 + n(x, y) * 8, 42 + n(x, y) * 6]);
  for (let i = 3; i < 29; i++) if (i % 3 !== 0) for (const [x, y] of [[i, 2], [i, 29], [2, i], [29, i]]) im.set(x, y, [196, 160, 112]);
  im.edges(10, 18).save('item/misc/leathermat');
}
