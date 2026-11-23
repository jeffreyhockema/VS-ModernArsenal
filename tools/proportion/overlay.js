// Overlay a real side-profile photo (scaled to real length) with our model's side silhouette.
// Usage: node tools/proportion/overlay.js <ref> [--live]   (shapes: the live assets; BASEDIR=<assets/modernarsenal folder> overlays another shape set, e.g. a "before" copy)
// Reference photos live in the agent scratchpad (never shipped); REFDIR env var overrides. Env: GL = gun length in output px (1500),
// DY = vertical model offset in u (absorbs a photo tilt), REFJSON = another reference table (default refs-v06p.json, merged over the table below).
'use strict';
const fs = require('fs'), path = require('path'), zlib = require('zlib'), cp = require('child_process');
const ROOT = path.resolve(__dirname, '..', '..');
const REFDIR = process.env.REFDIR || require('path').join(__dirname, 'out', 'refimg');
// v06p: align 'butt' places model x = 0 on the photo's rear-most point (use it when the photographed gun has another muzzle device than the model); L = real length of the PHOTOGRAPHED gun.
// file, flip (muzzle is on the left in the photo), L = real overall length (mm), x0 = muzzle-tip x, x1 = rear-most x, by = bore y at muzzle (all in ORIGINAL photo px),
// up/down = crop extents as fraction of gun length above/below the bore
const REF = Object.assign({
  m1911: { file: 'm1911/raw_M1911A1.png', flip: true, L: 216, x0: 22, x1: 1452, by: 154, up: 0.25, down: 0.5 },
  m9: { file: 'm9/raw_M9_pistolet.png', flip: true, L: 217, x0: 25, x1: 1120, by: 95, up: 0.25, down: 0.5 },
  deagle: { file: 'deagle/raw_Desert_Eagle_p1030134.png', flip: false, L: 273, x0: 1790, x1: 78, by: 205, up: 0.25, down: 0.5 },
  mp5: { file: 'mp5/raw_MP5.png', flip: false, L: 680, x0: 1200, x1: 58, by: 160, up: 0.12, down: 0.45 },
  ump45: { file: 'ump45/raw_HKUMP45.png', flip: true, L: 690, x0: 15, x1: 1525, by: 183, up: 0.12, down: 0.45 },
  m4a1: { file: 'm4a1/taiwan.png', flip: true, L: 838, x0: 35, x1: 1905, by: 280, up: 0.12, down: 0.42 },
  ak47: { file: 'ak47/raw_AK_47_type_II_noBG.png', flip: true, L: 880, x0: 78, x1: 1890, by: 235, up: 0.12, down: 0.45 },
}, JSON.parse(fs.readFileSync(process.env.REFJSON || path.join(__dirname, 'refs-v06p.json'), 'utf8')));   // v06p: the pack guns' photos, align "butt", tilt / bty
const tag = process.argv[2], live = process.argv.includes('--live');
const R = REF[tag]; if (!R) { console.error('unknown ref'); process.exit(1); }
const gun = R.gun || tag;   // refs may be a second photo of the same gun ('thompson_b' -> thompson)
const base = process.env.BASEDIR ? process.env.BASEDIR : (live || R.live !== false) ? path.join(ROOT, 'ModernArsenal/assets/modernarsenal') : path.join(ROOT, 'tools/proportion/staged/assets/modernarsenal');
const shape = JSON.parse(fs.readFileSync(path.join(base, 'shapes/item/gun', gun + '.json'), 'utf8'));
const mpts = JSON.parse(fs.readFileSync(path.join(base, 'config/mountpoints', gun + '.json'), 'utf8'));
const src = path.join(REFDIR, R.file);
const dims = cp.execFileSync('ffprobe', ['-v', 'error', '-show_entries', 'stream=width,height', '-of', 'csv=p=0', src]).toString().trim().split(',').map(Number);
const [W, H] = dims;
const GL = +process.env.GL || 1500; // gun length in output px
const inPxPerMm = Math.abs(R.x1 - R.x0) / R.L, P = GL / R.L; // output px per mm
const f = P / inPxPerMm;
const SW = Math.round(W * f), SH = Math.round(H * f);
const raw = cp.execFileSync('ffmpeg', ['-v', 'error', '-i', src, '-vf', (R.flip ? 'hflip,' : '') + `scale=${SW}:${SH}`, '-f', 'rawvideo', '-pix_fmt', 'rgba', 'pipe:1'], { maxBuffer: 1 << 30 });
const mx = (R.flip ? W - R.x0 : R.x0) * f, my = R.by * f; // muzzle position in scaled photo
const AL = (R.tilt || 0) * Math.PI / 180, ca = Math.cos(AL), sa = Math.sin(AL);
let bxp = (R.flip ? W - R.x1 : R.x1) * f;
if (AL) { const dxb = bxp - mx, dyb = (R.bty || R.by) * f - my; bxp = mx + dxb * ca - dyb * sa; }
const x0 = Math.round((R.align === 'butt' ? bxp : mx - GL) - 60), x1 = Math.round((R.align === 'butt' ? bxp + GL : mx) + 60), y0 = Math.round(my - R.up * GL), y1 = Math.round(my + R.down * GL);
const CW = x1 - x0, CH = y1 - y0;
const out = Buffer.alloc(CW * CH * 4, 255);
for (let y = 0; y < CH; y++) for (let x = 0; x < CW; x++) {
  let sx = x + x0, sy = y + y0;
  if (AL) { const dx = sx - mx, dy = sy - my; sx = Math.round(mx + dx * ca + dy * sa); sy = Math.round(my - dx * sa + dy * ca); }   // inverse of the levelling rotation about the muzzle
  if (sx < 0 || sy < 0 || sx >= SW || sy >= SH) continue;
  const i = (sy * SW + sx) * 4, o = (y * CW + x) * 4, a = raw[i + 3] / 255 * 0.55;
  for (let c = 0; c < 3; c++) out[o + c] = Math.round(255 * (1 - a) + raw[i + c] * a);
}
// model silhouette
const ppu = P * 1000 / 32; // px per model unit
const mu = mpts.muzzle; // [x,y,z]
const toC = (X, Y) => [(R.align === 'butt' ? (bxp - x0) + X * ppu : (mx - x0) + (X - mu[0]) * ppu), (my - y0) - (Y - mu[1] + (+process.env.DY || 0)) * ppu];
const mask = new Uint8Array(CW * CH);
for (const e of shape.elements) {
  const [fx, fy] = e.from, [tx, ty] = e.to; let pts = [[fx, fy], [tx, fy], [tx, ty], [fx, ty]];
  if (e.rotationZ) { const a = e.rotationZ * Math.PI / 180, c = Math.cos(a), s = Math.sin(a), o = e.rotationOrigin; pts = pts.map(([x, y]) => { const dx = x - o[0], dy = y - o[1]; return [o[0] + dx * c - dy * s, o[1] + dx * s + dy * c]; }); }
  const cp2 = pts.map(([x, y]) => toC(x, y));
  const minx = Math.max(0, Math.floor(Math.min(...cp2.map(p => p[0])))), maxx = Math.min(CW - 1, Math.ceil(Math.max(...cp2.map(p => p[0]))));
  const miny = Math.max(0, Math.floor(Math.min(...cp2.map(p => p[1])))), maxy = Math.min(CH - 1, Math.ceil(Math.max(...cp2.map(p => p[1]))));
  for (let y = miny; y <= maxy; y++) for (let x = minx; x <= maxx; x++) {
    let pos = 0, neg = 0; for (let k = 0; k < 4; k++) { const a = cp2[k], b = cp2[(k + 1) % 4]; const cr = (b[0] - a[0]) * (y + 0.5 - a[1]) - (b[1] - a[1]) * (x + 0.5 - a[0]); if (cr > 0) pos++; else neg++; }
    if (pos === 4 || neg === 4) mask[y * CW + x] = 1;
  }
}
for (let y = 0; y < CH; y++) for (let x = 0; x < CW; x++) {
  if (!mask[y * CW + x]) continue; const o = (y * CW + x) * 4;
  const edge = x === 0 || y === 0 || !mask[y * CW + x - 1] || !mask[y * CW + x + 1] || !mask[(y - 1) * CW + x] || !mask[(y + 1) * CW + x];
  if (edge) { out[o] = 230; out[o + 1] = 20; out[o + 2] = 20; } else if (process.env.NOFILL) { /* outline only (photo2) */ } else { out[o] = Math.round(out[o] * 0.6 + 40 * 0.4 + 0); out[o + 1] = Math.round(out[o + 1] * 0.6 + 80 * 0.4); out[o + 2] = Math.round(out[o + 2] * 0.6 + 220 * 0.4); }
}
// model-unit grid: every 1 u (0.5 u when pistol), darker every 5 u (labels: X columns multiples of 5 are dark)
const half = ppu > 120;
for (let k = -200; k <= 200; k++) for (const [ux, isX] of [[k, 1], [k, 0]]) for (let step = 0; step < (half ? 2 : 1); step++) { const u = ux + step * 0.5; const strong = (u % 5 === 0); const pos = isX ? Math.round(toC(u, 0)[0]) : Math.round((my - y0) - (u - mu[1]) * ppu); if (isX && (pos < 0 || pos >= CW)) continue; if (!isX && (pos < 0 || pos >= CH)) continue; const len = isX ? CH : CW; for (let t = 0; t < len; t++) { if ((t % 4) > 1 && !strong) continue; const o = isX ? (t * CW + pos) * 4 : (pos * CW + t) * 4; if (mask[isX ? t * CW + pos : pos * CW + t]) continue; out[o] = strong ? 255 : 160; out[o + 1] = strong ? 140 : 200; out[o + 2] = strong ? 0 : 160; } }
// 50 mm ticks along the bottom + bore line
for (let mm = 0; mm <= R.L; mm += 50) { const x = Math.round((R.align === 'butt' ? bxp - x0 + mm * P : mx - x0 - mm * P)); for (let y = CH - 14; y < CH; y++) if (x >= 0 && x < CW) { const o = (y * CW + x) * 4; out[o] = 0; out[o + 1] = 120; out[o + 2] = 0; } }
const by = Math.round(my - y0); for (let x = 0; x < CW; x += 6) { const o = (by * CW + x) * 4; out[o] = 0; out[o + 1] = 160; out[o + 2] = 0; }
// PNG
const crcT = (() => { const t = []; for (let n = 0; n < 256; n++) { let c = n; for (let k = 0; k < 8; k++) c = c & 1 ? 0xEDB88320 ^ (c >>> 1) : c >>> 1; t[n] = c >>> 0; } return t; })();
const crc = b => { let c = 0xFFFFFFFF; for (const x of b) c = crcT[(c ^ x) & 255] ^ (c >>> 8); return (c ^ 0xFFFFFFFF) >>> 0; };
const chunk = (t, d) => { const b = Buffer.alloc(12 + d.length); b.writeUInt32BE(d.length, 0); b.write(t, 4, 'ascii'); d.copy(b, 8); b.writeUInt32BE(crc(b.slice(4, 8 + d.length)), 8 + d.length); return b; };
const rows = Buffer.alloc((CW * 4 + 1) * CH); for (let y = 0; y < CH; y++) out.copy(rows, y * (CW * 4 + 1) + 1, y * CW * 4, (y + 1) * CW * 4);
const ih = Buffer.alloc(13); ih.writeUInt32BE(CW, 0); ih.writeUInt32BE(CH, 4); ih[8] = 8; ih[9] = 6;
fs.mkdirSync(path.join(ROOT, 'tools/proportion/out'), { recursive: true });
const dest = path.join(ROOT, 'tools/proportion/out', tag + '-overlay' + (live ? '-live' : '') + '.png');
fs.writeFileSync(dest, Buffer.concat([Buffer.from([137, 80, 78, 71, 13, 10, 26, 10]), chunk('IHDR', ih), chunk('IDAT', zlib.deflateSync(rows)), chunk('IEND', Buffer.alloc(0))]));
console.log('wrote', dest, CW + 'x' + CH, 'model length mm', ((Math.max(...shape.elements.map(e => e.to[0])) - Math.min(...shape.elements.map(e => e.from[0]))) * 31.25).toFixed(0), 'real', R.L);
