'use strict';
// Minimal TrueType metrics reader (no dependencies): units per em, ascender / descender, cap height and per-character advance
// widths from cmap format 4 + hmtx. Enough to lay out letter-spaced titles for ffmpeg drawtext (cover.js).
const fs = require('fs');

function load(file) {
  const b = fs.readFileSync(file);
  let off = 0;
  if (b.toString('ascii', 0, 4) === 'ttcf') off = b.readUInt32BE(12);   // first face of a collection
  const n = b.readUInt16BE(off + 4);
  const tables = {};
  for (let i = 0; i < n; i++) {
    const r = off + 12 + i * 16;
    tables[b.toString('ascii', r, r + 4)] = { o: b.readUInt32BE(r + 8), l: b.readUInt32BE(r + 12) };
  }
  const need = t => { if (!tables[t]) throw new Error(file + ': no ' + t + ' table'); return tables[t].o; };
  const upem = b.readUInt16BE(need('head') + 18);
  const hh = need('hhea');
  const asc = b.readInt16BE(hh + 4), desc = b.readInt16BE(hh + 6), nHM = b.readUInt16BE(hh + 34);
  let cap = asc * 0.7;
  if (tables['OS/2']) {
    const o2 = tables['OS/2'].o, ver = b.readUInt16BE(o2);
    if (ver >= 2 && tables['OS/2'].l >= 90) cap = b.readInt16BE(o2 + 88) || cap;
  }
  const hm = need('hmtx');
  const adv = g => b.readUInt16BE(hm + 4 * Math.min(g, nHM - 1));
  // cmap: Windows Unicode BMP (3,1) format 4
  const cm = need('cmap'), nSub = b.readUInt16BE(cm + 2);
  let sub = -1;
  for (let i = 0; i < nSub; i++) {
    const r = cm + 4 + i * 8, pid = b.readUInt16BE(r), eid = b.readUInt16BE(r + 2), so = cm + b.readUInt32BE(r + 4);
    if (b.readUInt16BE(so) === 4 && (pid === 3 && (eid === 1 || eid === 0) || pid === 0)) { sub = so; if (pid === 3) break; }
  }
  if (sub < 0) throw new Error(file + ': no cmap format 4');
  const segX2 = b.readUInt16BE(sub + 6), ends = sub + 14, starts = ends + segX2 + 2, deltas = starts + segX2, ranges = deltas + segX2;
  function glyph(code) {
    for (let i = 0; i < segX2 / 2; i++) {
      const end = b.readUInt16BE(ends + 2 * i);
      if (code > end) continue;
      const start = b.readUInt16BE(starts + 2 * i);
      if (code < start) return 0;
      const delta = b.readInt16BE(deltas + 2 * i), ro = b.readUInt16BE(ranges + 2 * i);
      if (ro === 0) return (code + delta) & 0xffff;
      const g = b.readUInt16BE(ranges + 2 * i + ro + 2 * (code - start));
      return g === 0 ? 0 : (g + delta) & 0xffff;
    }
    return 0;
  }
  return {
    upem, asc, desc, cap,
    /** advance of one character at font size px */
    advance: (ch, px) => adv(glyph(ch.codePointAt(0))) * px / upem,
  };
}

module.exports = { load };
