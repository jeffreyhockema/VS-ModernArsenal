#!/usr/bin/env node
'use strict';
// Generates the recoloured ammo textures of the special ammo types (pure Node): the bullet tip / jacket (AP black, HP copper, incendiary red)
// and the 12 gauge hull (slug olive, dragon's breath orange). They keep the grain of the existing item/ammo/jacket.png and shell.png.
// Usage: node tools/texgen/ammo-types.js   (run again after changing the colours; datagen references the file names)
const fs = require('fs');
const path = require('path');
const zlib = require('zlib');

const DIR = path.resolve(__dirname, '..', '..', 'ModernArsenal', 'assets', 'modernarsenal', 'textures', 'item', 'ammo');

const CRC = new Uint32Array(256);
for (let n = 0; n < 256; n++) { let c = n; for (let k = 0; k < 8; k++) c = (c & 1) ? (0xEDB88320 ^ (c >>> 1)) : (c >>> 1); CRC[n] = c >>> 0; }
function crc32(buf) { let c = 0xFFFFFFFF; for (let i = 0; i < buf.length; i++) c = CRC[(c ^ buf[i]) & 0xFF] ^ (c >>> 8); return (c ^ 0xFFFFFFFF) >>> 0; }
function chunk(type, data) {
  const len = Buffer.alloc(4); len.writeUInt32BE(data.length, 0);
  const td = Buffer.concat([Buffer.from(type, 'ascii'), data]);
  const crc = Buffer.alloc(4); crc.writeUInt32BE(crc32(td), 0);
  return Buffer.concat([len, td, crc]);
}
function encode(w, h, px) {
  const raw = Buffer.alloc((w * 4 + 1) * h);
  for (let y = 0; y < h; y++) { raw[y * (w * 4 + 1)] = 0; px.copy(raw, y * (w * 4 + 1) + 1, y * w * 4, (y + 1) * w * 4); }
  const ihdr = Buffer.alloc(13); ihdr.writeUInt32BE(w, 0); ihdr.writeUInt32BE(h, 4); ihdr[8] = 8; ihdr[9] = 6;
  return Buffer.concat([Buffer.from([137, 80, 78, 71, 13, 10, 26, 10]), chunk('IHDR', ihdr), chunk('IDAT', zlib.deflateSync(raw, { level: 9 })), chunk('IEND', Buffer.alloc(0))]);
}
// decoder for the 8 bit RGBA, non-interlaced PNGs this repo writes
function decode(buf) {
  let off = 8, w = 0, h = 0; const idat = [];
  while (off < buf.length) {
    const len = buf.readUInt32BE(off), type = buf.toString('ascii', off + 4, off + 8), data = buf.subarray(off + 8, off + 8 + len);
    if (type === 'IHDR') { w = data.readUInt32BE(0); h = data.readUInt32BE(4); if (data[8] !== 8 || data[9] !== 6 || data[12] !== 0) throw new Error('unsupported PNG'); }
    else if (type === 'IDAT') idat.push(data);
    off += 12 + len;
  }
  const raw = zlib.inflateSync(Buffer.concat(idat)), stride = w * 4, px = Buffer.alloc(stride * h);
  for (let y = 0; y < h; y++) {
    const f = raw[y * (stride + 1)];
    for (let x = 0; x < stride; x++) {
      const v = raw[y * (stride + 1) + 1 + x];
      const a = x >= 4 ? px[y * stride + x - 4] : 0, b = y > 0 ? px[(y - 1) * stride + x] : 0, c = x >= 4 && y > 0 ? px[(y - 1) * stride + x - 4] : 0;
      let r = v;
      if (f === 1) r = v + a; else if (f === 2) r = v + b; else if (f === 3) r = v + ((a + b) >> 1);
      else if (f === 4) { const p = a + b - c, pa = Math.abs(p - a), pb = Math.abs(p - b), pc = Math.abs(p - c); r = v + (pa <= pb && pa <= pc ? a : pb <= pc ? b : c); }
      px[y * stride + x] = r & 255;
    }
  }
  return { w, h, px };
}

const hex = (h) => [parseInt(h.slice(1, 3), 16), parseInt(h.slice(3, 5), 16), parseInt(h.slice(5, 7), 16)];
// recolour: keep the source's luminance grain, replace the hue/colour
function tint(src, color) {
  const [cr, cg, cb] = hex(color);
  const out = Buffer.alloc(src.px.length);
  let mean = 0, n = 0;
  for (let i = 0; i < src.px.length; i += 4) { mean += 0.3 * src.px[i] + 0.59 * src.px[i + 1] + 0.11 * src.px[i + 2]; n++; }
  mean /= n;
  for (let i = 0; i < src.px.length; i += 4) {
    const l = (0.3 * src.px[i] + 0.59 * src.px[i + 1] + 0.11 * src.px[i + 2]) / mean;
    const k = Math.max(0.55, Math.min(1.45, Math.pow(l, 0.8)));
    out[i] = Math.min(255, Math.round(cr * k)); out[i + 1] = Math.min(255, Math.round(cg * k)); out[i + 2] = Math.min(255, Math.round(cb * k));
    out[i + 3] = src.px[i + 3];
  }
  return { w: src.w, h: src.h, px: out };
}

const jacket = decode(fs.readFileSync(path.join(DIR, 'jacket.png')));
const shell = decode(fs.readFileSync(path.join(DIR, 'shell.png')));
const brassCase = decode(fs.readFileSync(path.join(DIR, 'case.png')));
const JOBS = [
  ['tip-ap', jacket, '#2a2a30'],       // black tip
  ['tip-hp', jacket, '#c4743f'],       // copper hollow point
  ['tip-inc', jacket, '#d0301f'],      // red tip
  ['shell-slug', shell, '#4f6d2e'],    // olive hull
  ['shell-inc', shell, '#e0851f'],     // orange hull (dragon's breath)
  ['tip-sub', jacket, '#4a6fa5'],      // 0.5: blue tip, subsonic
  ['tip-m193', jacket, '#b9b4a6'],     // plain silver-grey, M193 ball
  ['tip-match', jacket, '#e6e2d3'],    // white tip, match / OTM
  ['tip-plusp', jacket, '#d6a82a'],    // yellow tip, +P
  ['tip-brass', jacket, '#b8923a'],    // brass case (commercial 7.62x39)
  ['shell-buck4', shell, '#2f4f8f'],
  // 0.5 case wear tiers (casing-<cal>-worn / -tired, hull-12ga-worn / -tired): tarnished brass, faded hull
  ['case-worn', brassCase, '#8c6d36'],     // v060: dull tarnished brass (was #9a5f2e, read as copper)
  ['case-tired', brassCase, '#6a5638'],    // v060: dark brown-grey, sooty brass near its last reload (was #4a5a48, read as green plastic)
  ['shell-worn', shell, '#b3453a'],
  ['shell-tired', shell, '#7a4a44'],  // blue hull, #4 buck
  // v06g-gunpack: polymer tip (.30-30 FTX, brick red), .38 Special lead round nose (lead grey), birdshot hull (pale yellow)
  ['tip-ftx', jacket, '#9d3a2c'],
  ['tip-lead', jacket, '#8a8d93'],
  ['shell-bird', shell, '#d8c35a'],
  // 0.510: black powder handloads: a sooty dark lead tip, a brown paper hull
  ['tip-bp', jacket, '#55504a'],
  ['shell-bp', shell, '#8a6a44'],
];
for (const [name, src, color] of JOBS) {
  const t = tint(src, color);
  fs.writeFileSync(path.join(DIR, name + '.png'), encode(t.w, t.h, t.px));
  console.log('wrote item/ammo/' + name + '.png');
}
