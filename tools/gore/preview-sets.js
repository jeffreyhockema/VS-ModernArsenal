// node tools/gore/preview-sets.js <out.png> <bg: dark|chalk> <scale> set[:variant] ...   (crops tiles out of the generated atlas)
const { Img, ASSETS, writeFile } = require('./lib.js');
const D = require('./gen-decals.js');
const [out, bg, scale, ...want] = process.argv.slice(2);
const sets = D.build(); const tiles = [];
for (const w of want) { const [n, v] = w.split(':'); const s = sets.find(x => x.name === n); if (!s) continue; (v === undefined ? s.tiles : [s.tiles[+v]]).forEach(t => tiles.push(t)); }
const k = +scale, pad = 6; let W = pad, H = 0; for (const t of tiles) { W += t.w * k + pad; H = Math.max(H, t.h * k); }
const wrap = Math.min(W, 1800); let x = pad, y = pad, rowH = 0; const place = [];
for (const t of tiles) { if (x + t.w * k + pad > wrap) { x = pad; y += rowH + pad; rowH = 0; } place.push([t, x, y]); x += t.w * k + pad; rowH = Math.max(rowH, t.h * k); }
const bgc = bg === 'chalk' ? [226, 222, 210] : [24, 24, 28];
const im = Img.paint(wrap, y + rowH + pad, () => [...bgc, 1]);
for (const [t, px, py] of place) { const b = t.scaled(k); for (let yy = 0; yy < b.h; yy++) for (let xx = 0; xx < b.w; xx++) { const q = (yy * b.w + xx) * 4; im.over(px + xx, py + yy, [b.d[q], b.d[q + 1], b.d[q + 2], b.d[q + 3]]); } }
writeFile(out, im.png());
