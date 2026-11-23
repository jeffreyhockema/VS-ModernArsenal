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
{ // lens glass: deep blue-green, soft diagonal highlight top-left, 1 px darker rim. No reticle (the ADS overlays draw those)
  const N = 64, im = new Img(N);
  for (let y = 0; y < N; y++) for (let x = 0; x < N; x++) {
    const dx = (x - 31.5) / 32, dy = (y - 31.5) / 32, d = Math.min(1, Math.sqrt(dx * dx + dy * dy)), k = 1 - d * d;
    let c = [10 + 14 * k, 16 + 24 * k, 20 + 28 * k], a = 235;
    const diag = (x + y) - 34;           // soft highlight band, top-left
    if (diag > -4 && diag < 6 && x + y < 60) { const t = 1 - Math.abs(diag - 1) / 5; const hl = Math.max(0, t) * 0.6; c = c.map((v, q) => v + (190 - v + q * 8) * hl); a = Math.min(255, a + 15 * hl); }
    if (x === 0 || y === 0 || x === N - 1 || y === N - 1) c = [5, 8, 10];
    im.set(x, y, c, a);
  }
  im.save('item/attachment/lens');
}
{ // clear window for the red dot's rear lens: nearly transparent, faintly amber, one small glint
  new Img(64).fill((x, y) => { let c = [30, 22, 12], a = 120; const diag = (x + y) - 30; if (diag > -2 && diag < 3 && x + y < 46) { c = [120, 100, 70]; a = 170; }
    if (x === 0 || y === 0 || x === 63 || y === 63) { c = [8, 8, 8]; a = 255; } return [c[0], c[1], c[2], a]; }).save('item/attachment/lensclear');
}
{ // red-dot front lens: dark red-tinted glass, small glint (the dot itself is the HUD reticle)
  new Img(64).fill((x, y) => { const dx = (x - 31.5) / 32, dy = (y - 31.5) / 32, d = Math.sqrt(dx * dx + dy * dy), k = Math.max(0, 1 - d);
    let c = [34 + 60 * k, 8 + 8 * k, 8 + 6 * k], a = 225; const diag = (x + y) - 34; if (diag > -3 && diag < 4 && x + y < 56) { c = [200, 150, 140]; a = 235; }
    if (x === 0 || y === 0 || x === 63 || y === 63) { c = [10, 8, 8]; a = 255; } return [c[0], c[1], c[2], a]; }).save('item/attachment/reddotlens');
}
{ // anodized aluminium: matte black with faint horizontal machining streaks (optics and laser bodies)
  new Img(64).fill((x, y) => { const b = 30 + n(x, y) * 8 + n(0, y, 77) * 6; return [b, b + 1, b + 4]; }).save('item/attachment/anodized');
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
// ammo tray card, one tint per caliber (identity at icon size) + a white label strip
const trayTint = { '9mm': [112, 124, 140], '45acp': [70, 100, 62], '50ae': [52, 52, 56], '556': [112, 122, 66], '762x39': [138, 76, 56], '762x51': [176, 156, 100], '50bmg': [74, 98, 66], '12ga': [168, 62, 52],
  '22lr': [150, 128, 84], '3030': [126, 70, 54], '3006': [98, 106, 80], '357': [96, 88, 112] };   // v06g-gunpack
for (const [k, t] of Object.entries(trayTint)) new Img(64).fill((x, y) => { const f = n(x, y) * 10 + (x % 16 < 1 ? -6 : 0); return [t[0] + f, t[1] + f, t[2] + f]; }).save('item/ammo/tray-' + k);
new Img(16).fill((x, y) => [232 + n(x, y) * 6, 228 + n(x, y) * 6, 212 + n(x, y) * 6]).shade((x, y) => (y === 0 || y === 15 ? -40 : 0)).save('item/ammo/traylabel');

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
