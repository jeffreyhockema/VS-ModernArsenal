// Generates the target dummy assets (shape + 4 procedural 16x16 textures). No dependencies.
// Usage: node tools/testmenu/gen-dummy.js
// Output: ModernArsenal/assets/modernarsenal/shapes/entity/targetdummy.json
//         ModernArsenal/assets/modernarsenal/textures/entity/targetdummy/{wood,burlap,target,face}.png
// The shape is authored centred on (8, y, 8) like vanilla entity shapes (the renderer translates by -0.5 block).
'use strict';
const fs = require('fs'), path = require('path'), zlib = require('zlib');
const ROOT = path.resolve(__dirname, '..', '..', 'ModernArsenal', 'assets', 'modernarsenal');
const TEX_DIR = path.join(ROOT, 'textures', 'entity', 'targetdummy');
const SHAPE_FILE = path.join(ROOT, 'shapes', 'entity', 'targetdummy.json');

// ---- tiny PNG writer (RGBA, 8 bit)
const crcT = (() => { const t = new Uint32Array(256); for (let n = 0; n < 256; n++) { let c = n; for (let k = 0; k < 8; k++) c = c & 1 ? 0xedb88320 ^ (c >>> 1) : c >>> 1; t[n] = c >>> 0; } return t; })();
function crc32(buf) { let c = 0xffffffff; for (const b of buf) c = crcT[(c ^ b) & 255] ^ (c >>> 8); return (c ^ 0xffffffff) >>> 0; }
function chunk(type, data) { const len = Buffer.alloc(4); len.writeUInt32BE(data.length); const td = Buffer.concat([Buffer.from(type, 'ascii'), data]); const crc = Buffer.alloc(4); crc.writeUInt32BE(crc32(td)); return Buffer.concat([len, td, crc]); }
function png(w, h, rgba) {
  const raw = Buffer.alloc((w * 4 + 1) * h);
  for (let y = 0; y < h; y++) { raw[y * (w * 4 + 1)] = 0; rgba.copy(raw, y * (w * 4 + 1) + 1, y * w * 4, (y + 1) * w * 4); }
  const ihdr = Buffer.alloc(13); ihdr.writeUInt32BE(w, 0); ihdr.writeUInt32BE(h, 4); ihdr[8] = 8; ihdr[9] = 6;
  return Buffer.concat([Buffer.from([137, 80, 78, 71, 13, 10, 26, 10]), chunk('IHDR', ihdr), chunk('IDAT', zlib.deflateSync(raw, { level: 9 })), chunk('IEND', Buffer.alloc(0))]);
}
// deterministic noise
let seed = 1234567;
const rnd = () => { seed = (seed * 1664525 + 1013904223) >>> 0; return seed / 4294967296; };
function canvas(w, h, fn) {
  const b = Buffer.alloc(w * h * 4);
  for (let y = 0; y < h; y++) for (let x = 0; x < w; x++) { const c = fn(x, y); const o = (y * w + x) * 4; b[o] = c[0]; b[o + 1] = c[1]; b[o + 2] = c[2]; b[o + 3] = c[3] === undefined ? 255 : c[3]; }
  return b;
}
const clamp = v => Math.max(0, Math.min(255, Math.round(v)));
const shade = (c, d) => [clamp(c[0] + d), clamp(c[1] + d), clamp(c[2] + d)];

function genWood() {
  // horizontal planks, 4 rows of 4 px with grain streaks and a dark nail in two corners
  const base = [150, 108, 66];
  return png(16, 16, canvas(16, 16, (x, y) => {
    const row = y >> 2, ry = y & 3;
    let d = (row % 2 ? -10 : 6) + (rnd() - 0.5) * 14 + Math.sin((x + row * 5) * 0.9) * 5;
    if (ry === 3) d -= 26;           // seam between planks
    if (ry === 0) d += 8;
    return shade(base, d);
  }));
}
// v0.600 fix pass: the weave read as a 2-tone checker from 4 to 25 blocks (and through a scope): the over / under contrast and the
// per-thread tones were too strong (+-13 and +9/-7) and every face started at the tile's dark seam row. Now a soft 1 px weave
// (thread tones sd ~3.5, over / under +-3), slub runs of a few px along random warp threads, a few open gaps, no seams.
function burlapTones() {
  const warp = [], weft = [];
  for (let i = 0; i < 16; i++) { warp.push((rnd() - 0.5) * 12); weft.push((rnd() - 0.5) * 12); }
  const slub = new Map();                                                 // "x,y" -> lift: 2-4 px runs along a warp thread
  for (let i = 0; i < 7; i++) { const x = (rnd() * 16) | 0, y0 = (rnd() * 16) | 0, n = 2 + ((rnd() * 3) | 0), l = 6 + rnd() * 5; for (let k = 0; k < n; k++) slub.set(x + ',' + ((y0 + k) & 15), l); }
  const gap = new Set(); for (let i = 0; i < 5; i++) gap.add(((rnd() * 16) | 0) + ',' + ((rnd() * 16) | 0));
  return (x, y) => {
    const over = ((x + y) & 1) === 0;
    let d = over ? warp[x] + 3 : weft[y] - 3;
    d += (rnd() - 0.5) * 6;
    d += slub.get(x + ',' + y) || 0;
    if (gap.has(x + ',' + y)) d -= 24;                                  // open gap between threads
    return d;
  };
}
function genBurlap() {
  const base = [186, 152, 102], tone = burlapTones();
  return png(16, 16, canvas(16, 16, (x, y) => shade(base, tone(x, y))));
}
function genTarget() {
  // bullseye: white / red concentric rings on a cardboard square, thin dark border
  const cx = 7.5, cy = 7.5;
  return png(16, 16, canvas(16, 16, (x, y) => {
    const dx = x - cx, dy = y - cy, r = Math.sqrt(dx * dx + dy * dy);
    if (x === 0 || y === 0 || x === 15 || y === 15) return [70, 52, 34];
    let c;
    if (r < 1.6) c = [190, 30, 28];
    else if (r < 3.2) c = [238, 236, 228];
    else if (r < 4.8) c = [190, 30, 28];
    else if (r < 6.4) c = [238, 236, 228];
    else if (r < 8.0) c = [190, 30, 28];
    else c = [226, 218, 196];
    return shade(c, (rnd() - 0.5) * 8);
  }));
}
function genFace() {
  // burlap head with a stitched-on cross eyes and mouth
  const base = [196, 168, 112];
  const dark = [60, 40, 28], tone = burlapTones();
  const pix = (x, y) => {
    const eyeL = (x === 4 || x === 5 || x === 6) && (y === 6 || y === 7 || y === 8) && (x - 4 === y - 6 || x - 4 === 8 - y);
    const eyeR = (x === 9 || x === 10 || x === 11) && (y === 6 || y === 7 || y === 8) && (x - 9 === y - 6 || x - 9 === 8 - y);
    const mouth = y === 11 && x >= 4 && x <= 11 && (x % 2 === 0);
    const mouth2 = y === 10 && (x === 4 || x === 11);
    if (eyeL || eyeR || mouth || mouth2) return dark;
    return shade(base, tone(x, y));
  };
  return png(16, 16, canvas(16, 16, pix));
}

// ---- shape (units: 1/16 block, centred on x=8,z=8; total height 31 => 1.94 blocks)
const T = { wood: '#wood', burlap: '#burlap', target: '#target', face: '#face' };
function box(name, from, to, faceTex, opts = {}) {
  const sz = [to[0] - from[0], to[1] - from[1], to[2] - from[2]];
  const faces = {};
  const uvFor = (a, b) => [0, 0, Math.min(16, a), Math.min(16, b)];
  const def = {
    north: [sz[0], sz[1]], south: [sz[0], sz[1]], east: [sz[2], sz[1]], west: [sz[2], sz[1]], up: [sz[0], sz[2]], down: [sz[0], sz[2]],
  };
  for (const f of Object.keys(def)) {
    const tex = (opts.faces && opts.faces[f]) || faceTex;
    const full = opts.fullUv && opts.fullUv.includes(f);
    faces[f] = { texture: tex, uv: full ? [0, 0, 16, 16] : uvFor(def[f][0], def[f][1]) };
  }
  return { name, from, to, faces };
}
function shape() {
  // Entity shapes face local -X (the renderer turns the model by the entity yaw + 90 degrees: a creature spawned with its yaw towards
  // the player shows that side to the player). The board and the face are on the west / east sides (both sides alike), the arms on
  // the north / south. (Until 0.500 they were on north / south, so a dummy spawned 'facing' the player showed it its flank.)
  const els = [
    box('base', [2.5, 0, 2.5], [13.5, 2, 13.5], T.wood),
    box('post', [6.5, 2, 6.5], [9.5, 14, 9.5], T.wood),
    box('torso', [5.5, 14, 3], [10.5, 24, 13], T.wood, { faces: { west: T.target, east: T.target }, fullUv: ['west', 'east'] }),
    // stuffed sack arms: a short upper arm out to the side, the forearm hanging down from it (v0.600: they were T-pose stubs)
    box('arm_l', [6.5, 18.5, 13], [9.5, 23, 16.5], T.burlap),
    box('forearm_l', [6.7, 13.5, 14.2], [9.3, 18.5, 16.6], T.burlap),
    box('arm_r', [6.5, 18.5, -0.5], [9.5, 23, 3], T.burlap),
    box('forearm_r', [6.7, 13.5, -0.6], [9.3, 18.5, 1.8], T.burlap),
    box('neck_rope', [4.9, 23.7, 4.9], [11.1, 24.3, 11.1], T.wood),
    box('head', [4.5, 24, 4.5], [11.5, 31, 11.5], T.burlap, { faces: { west: T.face, east: T.face }, fullUv: ['west', 'east'] }),
  ];
  return {
    editor: { allAngles: false, entityTextureMode: false },
    textureWidth: 16, textureHeight: 16,
    textures: {
      wood: 'modernarsenal:entity/targetdummy/wood', burlap: 'modernarsenal:entity/targetdummy/burlap',
      target: 'modernarsenal:entity/targetdummy/target', face: 'modernarsenal:entity/targetdummy/face',
    },
    elements: els,
  };
}

fs.mkdirSync(TEX_DIR, { recursive: true });
fs.mkdirSync(path.dirname(SHAPE_FILE), { recursive: true });
fs.writeFileSync(path.join(TEX_DIR, 'wood.png'), genWood());
fs.writeFileSync(path.join(TEX_DIR, 'burlap.png'), genBurlap());
fs.writeFileSync(path.join(TEX_DIR, 'target.png'), genTarget());
fs.writeFileSync(path.join(TEX_DIR, 'face.png'), genFace());
fs.writeFileSync(SHAPE_FILE, JSON.stringify(shape(), null, '\t') + '\n');
console.log('wrote', SHAPE_FILE, 'and 4 textures in', TEX_DIR);
