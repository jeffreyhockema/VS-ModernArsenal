// Kill-confirm hitmarker: a full, thick X with a hollow centre, 64x64 white RGBA (tinted red in game).
// Node port of the old gen-killmarker.py (Pillow). Usage: node tools/texgen/gen-killmarker.js [--out <file>]
// Draws four thick diagonal bars on a 256x256 canvas (dark 30 px outline first, then the white 18 px core overwrites it,
// as Pillow's ImageDraw.line does), then box-filters 4x4 down to 64x64 with premultiplied alpha.
'use strict';
const fs = require('fs'), path = require('path'), zlib = require('zlib');

const S = 256, OUT = 64, K = S / OUT, c = S / 2;
const out = process.argv.includes('--out') ? process.argv[process.argv.indexOf('--out') + 1]
  : path.join(__dirname, '..', '..', 'ModernArsenal', 'assets', 'modernarsenal', 'textures', 'gui', 'killmarker.png');

// the four bars (each from 100 to 26 px away from the centre, along a diagonal)
const segs = [];
for (const [sx, sy] of [[-1, -1], [1, -1]]) {
  segs.push([c + sx * 100, c + sy * 100, c + sx * 26, c + sy * 26]);
  segs.push([c - sx * 100, c - sy * 100, c - sx * 26, c - sy * 26]);
}
// point inside the rectangle of half width w/2 around a segment (flat caps, like PIL's wide lines)
function inside(px, py, [x0, y0, x1, y1], w) {
  const dx = x1 - x0, dy = y1 - y0, l2 = dx * dx + dy * dy;
  const t = ((px - x0) * dx + (py - y0) * dy) / l2;
  if (t < 0 || t > 1) return false;
  const qx = x0 + t * dx - px, qy = y0 + t * dy - py;
  return qx * qx + qy * qy <= (w / 2) * (w / 2);
}
const big = new Uint8Array(S * S * 4);
for (const [w, col] of [[30, [0, 0, 0, 140]], [18, [255, 255, 255, 255]]]) {
  for (let y = 0; y < S; y++) for (let x = 0; x < S; x++) {
    if (segs.some((s) => inside(x + 0.5, y + 0.5, s, w))) big.set(col, (y * S + x) * 4);
  }
}
const px = Buffer.alloc(OUT * OUT * 4);
for (let y = 0; y < OUT; y++) for (let x = 0; x < OUT; x++) {
  let r = 0, g = 0, b = 0, a = 0;
  for (let j = 0; j < K; j++) for (let i = 0; i < K; i++) {
    const o = ((y * K + j) * S + x * K + i) * 4, al = big[o + 3];
    r += big[o] * al; g += big[o + 1] * al; b += big[o + 2] * al; a += al;
  }
  const o = (y * OUT + x) * 4, n = K * K;
  if (a > 0) { px[o] = Math.round(r / a); px[o + 1] = Math.round(g / a); px[o + 2] = Math.round(b / a); px[o + 3] = Math.round(a / n); }
}

const CRC = new Uint32Array(256);
for (let n = 0; n < 256; n++) { let v = n; for (let k = 0; k < 8; k++) v = (v & 1) ? (0xEDB88320 ^ (v >>> 1)) : (v >>> 1); CRC[n] = v >>> 0; }
const crc32 = (buf) => { let v = 0xFFFFFFFF; for (let i = 0; i < buf.length; i++) v = CRC[(v ^ buf[i]) & 0xFF] ^ (v >>> 8); return (v ^ 0xFFFFFFFF) >>> 0; };
const chunk = (type, data) => {
  const len = Buffer.alloc(4); len.writeUInt32BE(data.length);
  const td = Buffer.concat([Buffer.from(type, 'ascii'), data]);
  const crc = Buffer.alloc(4); crc.writeUInt32BE(crc32(td));
  return Buffer.concat([len, td, crc]);
};
const raw = Buffer.alloc((OUT * 4 + 1) * OUT);
for (let y = 0; y < OUT; y++) px.copy(raw, y * (OUT * 4 + 1) + 1, y * OUT * 4, (y + 1) * OUT * 4);
const ihdr = Buffer.alloc(13); ihdr.writeUInt32BE(OUT, 0); ihdr.writeUInt32BE(OUT, 4); ihdr[8] = 8; ihdr[9] = 6;
fs.writeFileSync(out, Buffer.concat([Buffer.from([137, 80, 78, 71, 13, 10, 26, 10]), chunk('IHDR', ihdr), chunk('IDAT', zlib.deflateSync(raw, { level: 9 })), chunk('IEND', Buffer.alloc(0))]));
console.log('wrote', path.normalize(out));
