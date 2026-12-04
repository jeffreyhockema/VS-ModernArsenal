// VS shape JSON -> orthographic preview PNG (side / top / front / 3-quarter).
// Usage: node tools/shapepreview/render.js <shape.json> [out.png] [--scale N]
// Colors: average color of the referenced PNG texture if it resolves under ModernArsenal/assets/<domain>/textures,
// otherwise a deterministic color from the texture key name. Faces are flat-shaded by normal.
'use strict';
const fs = require('fs'), path = require('path'), zlib = require('zlib');

const args = process.argv.slice(2);
if (!args.length) { console.error('usage: node render.js shape.json [out.png] [--scale N]'); process.exit(1); }
const shapePath = args[0];
const outPath = (args[1] && !args[1].startsWith('--')) ? args[1] : shapePath.replace(/\.json$/i, '.preview.png');
const scaleArg = args.indexOf('--scale'); let SCALE = scaleArg >= 0 ? +args[scaleArg + 1] : 0;
const noTex = args.includes('--flat'); // --flat: average colours only (no texture sampling)

const ROOT = path.resolve(__dirname, '..', '..');
const shape = JSON.parse(fs.readFileSync(shapePath, 'utf8').replace(/^\uFEFF/, ''));

// ---------- PNG decode (8-bit RGB/RGBA, non-interlaced) for average texture color ----------
function decodePng(buf) {
  let p = 8, w, h, ct, bd, idat = [], plte = null;
  while (p < buf.length) {
    const len = buf.readUInt32BE(p), type = buf.toString('ascii', p + 4, p + 8), data = buf.slice(p + 8, p + 8 + len);
    if (type === 'IHDR') { w = data.readUInt32BE(0); h = data.readUInt32BE(4); bd = data[8]; ct = data[9]; }
    else if (type === 'PLTE') plte = data;
    else if (type === 'IDAT') idat.push(data);
    else if (type === 'IEND') break;
    p += 12 + len;
  }
  if (bd !== 8) return null;
  const ch = { 0: 1, 2: 3, 3: 1, 4: 2, 6: 4 }[ct]; const raw = zlib.inflateSync(Buffer.concat(idat));
  const stride = w * ch, out = Buffer.alloc(w * h * 4); let prev = Buffer.alloc(stride);
  for (let y = 0; y < h; y++) {
    const f = raw[y * (stride + 1)], line = Buffer.from(raw.slice(y * (stride + 1) + 1, (y + 1) * (stride + 1)));
    for (let i = 0; i < stride; i++) {
      const a = i >= ch ? line[i - ch] : 0, b = prev[i], c = i >= ch ? prev[i - ch] : 0;
      if (f === 1) line[i] = (line[i] + a) & 255; else if (f === 2) line[i] = (line[i] + b) & 255;
      else if (f === 3) line[i] = (line[i] + ((a + b) >> 1)) & 255;
      else if (f === 4) { const pp = a + b - c, pa = Math.abs(pp - a), pb = Math.abs(pp - b), pc = Math.abs(pp - c); line[i] = (line[i] + (pa <= pb && pa <= pc ? a : pb <= pc ? b : c)) & 255; }
    }
    for (let x = 0; x < w; x++) {
      const o = (y * w + x) * 4, s = x * ch;
      if (ct === 6) { out[o] = line[s]; out[o + 1] = line[s + 1]; out[o + 2] = line[s + 2]; out[o + 3] = line[s + 3]; }
      else if (ct === 2) { out[o] = line[s]; out[o + 1] = line[s + 1]; out[o + 2] = line[s + 2]; out[o + 3] = 255; }
      else if (ct === 0 || ct === 4) { out[o] = out[o + 1] = out[o + 2] = line[s]; out[o + 3] = ct === 4 ? line[s + 1] : 255; }
      else if (ct === 3) { const k = line[s] * 3; out[o] = plte[k]; out[o + 1] = plte[k + 1]; out[o + 2] = plte[k + 2]; out[o + 3] = 255; }
    }
    prev = line;
  }
  return { w, h, data: out };
}
function avgColorOf(code) {
  if (!code) return null;
  let domain = 'game', p = code; if (code.includes(':')) [domain, p] = code.split(':');
  const candidates = [path.join(ROOT, 'ModernArsenal', 'assets', domain, 'textures', p + '.png')];
  if (domain === 'game') candidates.push(path.join('G:/Games/Vintagestory/assets/survival/textures', p + '.png'), path.join('G:/Games/Vintagestory/assets/game/textures', p + '.png'));
  for (const f of candidates) {
    if (!fs.existsSync(f)) continue;
    try { const img = decodePng(fs.readFileSync(f)); if (!img) continue; let r = 0, g = 0, b = 0, n = 0;
      for (let i = 0; i < img.data.length; i += 4) if (img.data[i + 3] > 20) { r += img.data[i]; g += img.data[i + 1]; b += img.data[i + 2]; n++; }
      if (n) return [r / n, g / n, b / n];
    } catch { }
  }
  return null;
}
const NAMED = { gunmetal: [70, 72, 76], 'blued-steel': [52, 58, 70], 'steel-worn': [120, 122, 125], parkerized: [80, 82, 78], chrome: [190, 192, 196],
  'polymer-black': [35, 35, 38], 'polymer-tan': [170, 150, 110], 'polymer-olive': [90, 95, 60], 'wood-walnut': [100, 60, 35], 'wood-light': [170, 125, 80],
  brass: [190, 155, 60], copper: [180, 100, 60], lead: [110, 110, 120], 'rubber-grip': [30, 30, 30], 'glass-lens': [90, 140, 200], 'glass-red': [220, 40, 40],
  'rpg-olive': [85, 90, 55], 'warhead-olive': [75, 85, 50], 'shell-red': [170, 30, 30], cardboard: [160, 125, 85], leather: [120, 75, 45], aluminum: [165, 168, 172],
  rail: [45, 45, 48], knurled: [60, 60, 62], 'black-paint': [25, 25, 25], 'orange-tip': [230, 120, 30] };
const texCodes = shape.textures || {};
const TEXW = shape.textureWidth || 16, TEXH = shape.textureHeight || 16;
const imgCache = {};
function imageFor(key) {
  key = (key || '').replace(/^#/, '');
  if (key in imgCache) return imgCache[key];
  const code = texCodes[key]; let res = null;
  if (code) {
    let domain = 'game', p = code; if (code.includes(':')) [domain, p] = code.split(':');
    const cands = [path.join(ROOT, 'tools', 'proportion', 'staged', 'assets', domain, 'textures', p + '.png'), path.join(ROOT, 'ModernArsenal', 'assets', domain, 'textures', p + '.png')];
    if (domain === 'game') cands.push(path.join('G:/Games/Vintagestory/assets/survival/textures', p + '.png'), path.join('G:/Games/Vintagestory/assets/game/textures', p + '.png'));
    for (const f of cands) { if (!fs.existsSync(f)) continue; try { res = decodePng(fs.readFileSync(f)); } catch { } if (res) break; }
  }
  return imgCache[key] = res;
}
const colorCache = {};
function colorFor(key) {
  key = (key || '').replace(/^#/, '');
  if (colorCache[key]) return colorCache[key];
  const code = texCodes[key]; let c = avgColorOf(code);
  if (!c) { const base = (code || key).split('/').pop(); c = NAMED[base] || NAMED[key]; }
  if (!c) { let h = 0; for (const ch of key) h = (h * 31 + ch.charCodeAt(0)) >>> 0; c = [80 + h % 150, 80 + (h >> 8) % 150, 80 + (h >> 16) % 150]; }
  return colorCache[key] = c;
}

// ---------- math ----------
const rad = d => d * Math.PI / 180;
function rotX(v, a) { const c = Math.cos(a), s = Math.sin(a); return [v[0], v[1] * c - v[2] * s, v[1] * s + v[2] * c]; }
function rotY(v, a) { const c = Math.cos(a), s = Math.sin(a); return [v[0] * c + v[2] * s, v[1], -v[0] * s + v[2] * c]; }
function rotZ(v, a) { const c = Math.cos(a), s = Math.sin(a); return [v[0] * c - v[1] * s, v[0] * s + v[1] * c, v[2]]; }
// transform chain: list of {origin, rx, ry, rz}, applied innermost-first
function applyChain(p, chain) {
  for (let i = chain.length - 1; i >= 0; i--) {
    const t = chain[i]; let v = [p[0] - t.o[0], p[1] - t.o[1], p[2] - t.o[2]];
    if (t.rx) v = rotX(v, rad(t.rx)); if (t.ry) v = rotY(v, rad(t.ry)); if (t.rz) v = rotZ(v, rad(t.rz));
    p = [v[0] + t.o[0], v[1] + t.o[1], v[2] + t.o[2]];
  }
  return p;
}

const quads = []; // {pts:[[x,y,z]x4], n:[x,y,z], color, name}
let elemCount = 0;
const FACE_DEF = { // corner indices into box corners, outward normal
  north: [[1, 0, 0], [0, 0, 0], [0, 1, 0], [1, 1, 0]], south: [[0, 0, 1], [1, 0, 1], [1, 1, 1], [0, 1, 1]],
  east: [[1, 0, 1], [1, 0, 0], [1, 1, 0], [1, 1, 1]], west: [[0, 0, 0], [0, 0, 1], [0, 1, 1], [0, 1, 0]],
  up: [[0, 1, 1], [1, 1, 1], [1, 1, 0], [0, 1, 0]], down: [[0, 0, 0], [1, 0, 0], [1, 0, 1], [0, 0, 1]] };
function walk(elems, offset, chain) {
  for (const e of elems || []) {
    elemCount++;
    const from = [e.from[0] + offset[0], e.from[1] + offset[1], e.from[2] + offset[2]];
    const to = [e.to[0] + offset[0], e.to[1] + offset[1], e.to[2] + offset[2]];
    const ro = e.rotationOrigin ? [e.rotationOrigin[0] + offset[0], e.rotationOrigin[1] + offset[1], e.rotationOrigin[2] + offset[2]] : from;
    const myChain = chain.concat([{ o: ro, rx: e.rotationX || 0, ry: e.rotationY || 0, rz: e.rotationZ || 0 }]);
    const faces = e.faces || {};
    for (const [fname, def] of Object.entries(FACE_DEF)) {
      const f = faces[fname]; if (!f || f.enabled === false) continue;
      const pts = def.map(c => applyChain([c[0] ? to[0] : from[0], c[1] ? to[1] : from[1], c[2] ? to[2] : from[2]], myChain));
      const a = pts[0], b = pts[1], c = pts[2], u = [b[0] - a[0], b[1] - a[1], b[2] - a[2]], v = [c[0] - a[0], c[1] - a[1], c[2] - a[2]];
      let n = [u[1] * v[2] - u[2] * v[1], u[2] * v[0] - u[0] * v[2], u[0] * v[1] - u[1] * v[0]]; const l = Math.hypot(...n) || 1; n = n.map(x => x / l);
      // UV per corner (corners are BL, BR, TR, TL as seen from outside the face); face.rotation rotates the mapping
      let uvs = null; const tex = noTex ? null : imageFor(f.texture);
      if (tex && f.uv) {
        const [u1, v1, u2, v2] = f.uv; uvs = [[u1, v2], [u2, v2], [u2, v1], [u1, v1]];
        const r = (((f.rotation || 0) / 90) % 4 + 4) % 4; for (let k = 0; k < r; k++) uvs.push(uvs.shift());
      }
      quads.push({ pts, n, color: colorFor(f.texture), name: e.name, tex, uvs, ts: (shape.textureSizes || {})[(f.texture || '').replace(/^#/, '')] });
    }
    if (e.children) walk(e.children, from, myChain);
  }
}
walk(shape.elements, [0, 0, 0], []);

// ---------- views ----------
// each view: project(p) -> [sx, sy, depth] where larger depth = closer to viewer; sy grows downward
const views = [
  { title: 'SIDE (+Z toward viewer, muzzle right)', proj: p => [p[0], -p[1], p[2]] },
  { title: 'TOP (+Y toward viewer)', proj: p => [p[0], p[2], p[1]] },
  { title: 'FRONT (muzzle toward viewer)', proj: p => [-p[2], -p[1], p[0]] },
  { title: '3/4', proj: p => { let v = rotY(p, rad(-35)); v = rotX(v, rad(25)); return [v[0], -v[1], v[2]]; } },
];
const LIGHT = (() => { const l = [0.4, 0.8, 0.5], n = Math.hypot(...l); return l.map(x => x / n); })();
const allPts = quads.flatMap(q => q.pts);
if (!allPts.length) { console.error('no faces'); process.exit(2); }
const W = 480, H = 360, PAD = 20;
const img = Buffer.alloc(W * 2 * H * 2 * 4);
const IW = W * 2;
function setPx(x, y, c) { if (x < 0 || y < 0 || x >= IW || y >= H * 2) return; const o = (y * IW + x) * 4; img[o] = c[0]; img[o + 1] = c[1]; img[o + 2] = c[2]; img[o + 3] = 255; }
for (let y = 0; y < H * 2; y++) for (let x = 0; x < IW; x++) { const chk = ((x >> 4) + (y >> 4)) & 1; setPx(x, y, chk ? [205, 210, 215] : [225, 228, 232]); }

views.forEach((view, vi) => {
  const ox = (vi % 2) * W, oy = Math.floor(vi / 2) * H;
  const pp = allPts.map(view.proj);
  const minX = Math.min(...pp.map(p => p[0])), maxX = Math.max(...pp.map(p => p[0])), minY = Math.min(...pp.map(p => p[1])), maxY = Math.max(...pp.map(p => p[1]));
  const s = SCALE || Math.min((W - 2 * PAD) / Math.max(1e-6, maxX - minX), (H - 2 * PAD - 14) / Math.max(1e-6, maxY - minY));
  const cx = ox + W / 2 - (minX + maxX) / 2 * s, cy = oy + 14 + (H - 14) / 2 - (minY + maxY) / 2 * s;
  // z-buffer per view
  const zb = new Float32Array(W * H).fill(-Infinity);
  for (const q of quads) {
    const P = q.pts.map(view.proj).map(p => [cx + p[0] * s, cy + p[1] * s, p[2]]);
    const lit = 0.45 + 0.55 * Math.max(0, q.n[0] * LIGHT[0] + q.n[1] * LIGHT[1] + q.n[2] * LIGHT[2]);
    const col = q.color.map(c => Math.min(255, Math.round(c * lit)));
    // rasterize two triangles with depth (and UV) interpolation
    for (const [ia, ib, ic] of [[0, 1, 2], [0, 2, 3]]) {
      const a = P[ia], b = P[ib], c = P[ic];
      const ua = q.uvs && q.uvs[ia], ub = q.uvs && q.uvs[ib], uc = q.uvs && q.uvs[ic]; const x0 = Math.max(ox, Math.floor(Math.min(a[0], b[0], c[0]))), x1 = Math.min(ox + W - 1, Math.ceil(Math.max(a[0], b[0], c[0])));
      const y0 = Math.max(oy, Math.floor(Math.min(a[1], b[1], c[1]))), y1 = Math.min(oy + H - 1, Math.ceil(Math.max(a[1], b[1], c[1])));
      const den = (b[1] - c[1]) * (a[0] - c[0]) + (c[0] - b[0]) * (a[1] - c[1]); if (Math.abs(den) < 1e-9) continue;
      for (let y = y0; y <= y1; y++) for (let x = x0; x <= x1; x++) {
        const px = x + 0.5, py = y + 0.5;
        const w1 = ((b[1] - c[1]) * (px - c[0]) + (c[0] - b[0]) * (py - c[1])) / den, w2 = ((c[1] - a[1]) * (px - c[0]) + (a[0] - c[0]) * (py - c[1])) / den, w3 = 1 - w1 - w2;
        if (w1 < -1e-4 || w2 < -1e-4 || w3 < -1e-4) continue;
        const z = w1 * a[2] + w2 * b[2] + w3 * c[2], zi = (y - oy) * W + (x - ox);
        if (z > zb[zi] + 1e-4) {
          if (ua) {
            const u = w1 * ua[0] + w2 * ub[0] + w3 * uc[0], v = w1 * ua[1] + w2 * ub[1] + w3 * uc[1], T = q.tex;
            const tsz = q.ts || [TEXW, TEXH]; let tx = Math.floor(u / tsz[0] * T.w), ty = Math.floor(v / tsz[1] * T.h);
            tx = ((tx % T.w) + T.w) % T.w; ty = ((ty % T.h) + T.h) % T.h;
            const o = (ty * T.w + tx) * 4;
            if (T.data[o + 3] < 10) continue; // transparent texel
            zb[zi] = z; setPx(x, y, [T.data[o] * lit, T.data[o + 1] * lit, T.data[o + 2] * lit].map(v2 => Math.min(255, Math.round(v2))));
          } else { zb[zi] = z; setPx(x, y, col); }
        }
      }
    }
  }
  // edge darkening (outline where depth discontinuity) for readability
  for (let y = 1; y < H - 1; y++) for (let x = 1; x < W - 1; x++) {
    const z = zb[y * W + x]; if (z === -Infinity) continue;
    const nb = [zb[y * W + x - 1], zb[y * W + x + 1], zb[(y - 1) * W + x], zb[(y + 1) * W + x]];
    if (nb.some(n => n === -Infinity || Math.abs(n - z) > 0.6)) { const o = ((oy + y) * IW + ox + x) * 4; img[o] *= 0.55; img[o + 1] *= 0.55; img[o + 2] *= 0.55; }
  }
  // frame + scale ticks every 8 units along bottom
  for (let x = ox; x < ox + W; x++) { setPx(x, oy, [120, 120, 120]); setPx(x, oy + H - 1, [120, 120, 120]); }
  for (let y = oy; y < oy + H; y++) { setPx(ox, y, [120, 120, 120]); setPx(ox + W - 1, y, [120, 120, 120]); }
  drawText(view.title + `  [${(maxX - minX).toFixed(1)} x ${(maxY - minY).toFixed(1)} u]`, ox + 6, oy + 4);
});

// tiny 3x5 font
function drawText(str, x, y) {
  const F = { A: '010101111101101', B: '110101110101110', C: '011100100100011', D: '110101101101110', E: '111100110100111', F: '111100110100100', G: '011100101101011', H: '101101111101101', I: '111010010010111', J: '001001001101010', K: '101101110101101', L: '100100100100111', M: '101111111101101', N: '110101101101101', O: '010101101101010', P: '110101110100100', Q: '010101101110011', R: '110101110101101', S: '011100010001110', T: '111010010010010', U: '101101101101111', V: '101101101101010', W: '101101111111101', X: '101101010101101', Y: '101101010010010', Z: '111001010100111', '0': '111101101101111', '1': '010110010010111', '2': '110001010100111', '3': '110001010001110', '4': '101101111001001', '5': '111100110001110', '6': '011100111101111', '7': '111001010010010', '8': '111101111101111', '9': '111101111001110', '.': '000000000000010', '/': '001001010100100', '(': '010100100100010', ')': '010001001001010', '[': '110100100100110', ']': '011001001001011', '+': '000010111010000', '-': '000000111000000', ',': '000000000010100', ' ': '000000000000000', x: '000101010101000' };
  let cx = x; for (const ch of str) { const g = F[ch] || F[ch.toUpperCase()] || F[' ']; for (let i = 0; i < 15; i++) if (g[i] === '1') { setPx(cx + i % 3 * 2, y + Math.floor(i / 3) * 2, [20, 20, 20]); setPx(cx + i % 3 * 2 + 1, y + Math.floor(i / 3) * 2, [20, 20, 20]); setPx(cx + i % 3 * 2, y + Math.floor(i / 3) * 2 + 1, [20, 20, 20]); setPx(cx + i % 3 * 2 + 1, y + Math.floor(i / 3) * 2 + 1, [20, 20, 20]); } cx += 8; }
}

// ---------- PNG encode ----------
function crc32(buf) { let c, crc = ~0; for (let n = 0; n < buf.length; n++) { c = (crc ^ buf[n]) & 255; for (let k = 0; k < 8; k++) c = c & 1 ? 0xEDB88320 ^ (c >>> 1) : c >>> 1; crc = (crc >>> 8) ^ c; } return ~crc >>> 0; }
function chunk(type, data) { const len = Buffer.alloc(4); len.writeUInt32BE(data.length); const td = Buffer.concat([Buffer.from(type), data]); const crc = Buffer.alloc(4); crc.writeUInt32BE(crc32(td)); return Buffer.concat([len, td, crc]); }
const IH = H * 2, rows = Buffer.alloc((IW * 4 + 1) * IH);
for (let y = 0; y < IH; y++) { rows[y * (IW * 4 + 1)] = 0; img.copy(rows, y * (IW * 4 + 1) + 1, y * IW * 4, (y + 1) * IW * 4); }
const ihdr = Buffer.alloc(13); ihdr.writeUInt32BE(IW, 0); ihdr.writeUInt32BE(IH, 4); ihdr[8] = 8; ihdr[9] = 6;
fs.mkdirSync(path.dirname(path.resolve(outPath)), { recursive: true });
fs.writeFileSync(outPath, Buffer.concat([Buffer.from([137, 80, 78, 71, 13, 10, 26, 10]), chunk('IHDR', ihdr), chunk('IDAT', zlib.deflateSync(rows)), chunk('IEND', Buffer.alloc(0))]));
console.log(`rendered ${elemCount} elements / ${quads.length} faces -> ${outPath}`);
