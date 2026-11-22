#!/usr/bin/env node
/*
 * Builds the ModDB cover art from an in-game screenshot with ffmpeg (no Python / PIL needed):
 *   <out>/cover-1440.png, <out>/cover-480.png (the required 480x480 ModDB logo) and <out>/banner-1920x1080.png.
 *
 *   node tools/moddb/cover.js --src <screenshot> [--shift 0] [--banner-src <screenshot>] [--out docs/cover]
 *        [--title "MODERN ARSENAL"] [--sub "VINTAGE STORY · PRE-RELEASE"] [--font C:/Windows/Fonts/impact.ttf]
 *        [--subfont ...] [--sample <dir>]   (--sample: one cover per candidate font, for picking)
 *
 * Layout as the Backrooms cover (tools/shotbot/cover.py in that repo): the square is cut from the middle of the frame (moved by
 * --shift source pixels, + = right), graded a little (contrast, vignette), shaded dark from the top for the title and lightly at the
 * bottom, the title is letter-spaced and fitted to the width with a soft shadow, and the subtitle sits under it between two rules.
 */
'use strict';
const fs = require('fs');
const path = require('path');
const { execFileSync } = require('child_process');
const ttf = require('./ttf');

const args = {};
for (let i = 2; i < process.argv.length; i++) {
  const a = process.argv[i];
  if (a.startsWith('--')) { const v = process.argv[i + 1]; args[a.slice(2)] = v; i++; }
}
const REPO = path.resolve(__dirname, '..', '..');
const SRC = args.src;
if (!SRC) { console.error('usage: cover.js --src <screenshot> [--shift px] [--banner-src img] [--out dir]'); process.exit(2); }
const OUT = path.resolve(args.out || path.join(REPO, 'docs', 'cover'));
const TITLE = args.title || 'MODERN ARSENAL';
const SUB = args.sub || 'VINTAGE STORY \u00B7 PRE-RELEASE';
const FONT = args.font || 'C:/Windows/Fonts/AGENCYB.TTF';   // Agency FB Bold: tall, condensed, technical
const SUBFONT = args.subfont || 'C:/Windows/Fonts/FRADMCN.TTF';
const TITLE_COL = args.titlecol || '0xF3EEE4';
const SUB_COL = args.subcol || '0xE3B25A';
const SHADE = args.shade || '0x0B0A08';

function probe(file) {
  const out = execFileSync('ffprobe', ['-v', 'error', '-select_streams', 'v:0', '-show_entries', 'stream=width,height', '-of', 'csv=p=0', file]).toString().trim();
  const [w, h] = out.split(',').map(Number);
  return { w, h };
}

const esc = s => s.replace(/\\/g, '/').replace(/:/g, '\\:');
const escText = s => s.replace(/\\/g, '\\\\').replace(/'/g, "\u2019").replace(/:/g, '\\:').replace(/%/g, '\\%');

/** drawtext filters for a letter-spaced line: one drawtext per character so the tracking is exact. Returns {filters, width}. */
function line(text, fontFile, px, tracking, cx, baseline, color, extra = '') {
  const f = ttf.load(fontFile);
  const adv = [...text].map(ch => f.advance(ch, px));
  const width = adv.reduce((a, b) => a + b, 0) + tracking * (text.length - 1);
  let x = cx - width / 2;
  const filters = [];
  [...text].forEach((ch, i) => {
    if (ch !== ' ') filters.push(`drawtext=fontfile='${esc(fontFile)}':text='${escText(ch)}':fontsize=${px.toFixed(1)}:fontcolor=${color}:x=${x.toFixed(1)}:y=${baseline.toFixed(1)}-ascent${extra}`);
    x += adv[i] + tracking;
  });
  return { filters, width, font: f };
}

/** Title block: the title fitted to `width`, the subtitle under it with rules either side. All filters for one RGBA layer. */
function titleBlock(cx, top, width, color, subColor) {
  const tf = ttf.load(FONT);
  // fit: total width at size px = px * (sum adv/em + tracking factor)
  const trackK = parseFloat(args.track || '0.045');
  const em = [...TITLE].reduce((a, ch) => a + tf.advance(ch, 1), 0) + trackK * (TITLE.length - 1);
  const px = width / em;
  const capPx = tf.cap / tf.upem * px;
  const base = top + capPx;
  const t = line(TITLE, FONT, px, px * trackK, cx, base, color);
  const subPx = px * parseFloat(args.subscale || '0.23');
  const sf = ttf.load(SUBFONT);
  const subCap = sf.cap / sf.upem * subPx;
  const subBase = base + px * parseFloat(args.subgap || '0.17') + subCap;
  const s = line(SUB, SUBFONT, subPx, subPx * 0.28, cx, subBase, subColor);
  const ry = subBase - subCap / 2, gap = subPx * 0.7, lw = Math.max(2, Math.round(subPx * 0.08));
  const half = t.width / 2;
  const rules = [
    [cx - half, cx - s.width / 2 - gap],
    [cx + s.width / 2 + gap, cx + half],
  ].map(([a, b]) => `drawbox=x=${a.toFixed(0)}:y=${(ry - lw / 2).toFixed(0)}:w=${(b - a).toFixed(0)}:h=${lw}:color=${subColor}:t=fill`);
  return { filters: t.filters.concat(s.filters, rules), bottom: subBase + subPx * 0.3, px };
}

/**
 * One output: crop/scale the source to W x H, grade, shade, title with shadow, grain.
 * crop: {x, y, w, h} in source pixels.
 */
function render(src, crop, W, H, block, outFile, shadeTop, shadeBottom) {
  const { cx, top, width } = block;
  const shadow = titleBlock(cx, top + W * 0.004, width, 'black@0.85', 'black@0.85');
  const glowBlur = (shadow.px * 0.035).toFixed(1);
  const main = titleBlock(cx, top, width, TITLE_COL, SUB_COL);
  const [tFrac, tStr] = shadeTop, [bFrac, bStr] = shadeBottom;
  const g = [
    `[0:v]crop=${crop.w}:${crop.h}:${crop.x}:${crop.y},scale=${W}:${H}:flags=lanczos,format=rgb24,eq=contrast=1.06:saturation=1.04,vignette=angle=0.55:mode=forward[base]`,
    // top and bottom shade as one RGBA layer
    `color=c=${SHADE}:s=${W}x${H},format=rgba,geq=r='r(X,Y)':g='g(X,Y)':b='b(X,Y)':a='255*min(1,${tStr}*pow(max(0,1-Y/(${H}*${tFrac})),1.6)+${bStr}*pow(max(0,(Y-${H}*(1-${bFrac}))/(${H}*${bFrac})),1.8))'[shade]`,
    `[base][shade]overlay=format=auto[shaded]`,
    `color=c=black@0:s=${W}x${H},format=rgba,${shadow.filters.join(',')},gblur=sigma=${glowBlur}[sh]`,
    `[shaded][sh]overlay=format=auto[withsh]`,
    `[withsh]${main.filters.join(',')},noise=alls=2:allf=u,format=rgb24[out]`,
  ];
  const gfile = outFile + '.filter.txt';
  fs.writeFileSync(gfile, g.join(';\n'));
  execFileSync('ffmpeg', ['-y', '-v', 'error', '-i', src, '-filter_complex_script', gfile, '-map', '[out]', '-frames:v', '1', outFile], { stdio: 'inherit' });
  fs.unlinkSync(gfile);
}

function cover(src, shift, outDir, tag = '') {
  const { w, h } = probe(src);
  const side = h;
  const left = Math.min(Math.max(Math.round((w - side) / 2 + shift * w / 1920), 0), w - side);
  const big = path.join(outDir, `cover-1440${tag}.png`);
  render(src, { x: left, y: 0, w: side, h: side }, 1440, 1440, { cx: 720, top: 88, width: 1270 }, big,
    [parseFloat(args.topfrac || '0.40'), parseFloat(args.topstr || '0.86')], [0.16, 0.45]);
  const small = path.join(outDir, `cover-480${tag}.png`);
  execFileSync('ffmpeg', ['-y', '-v', 'error', '-i', big, '-vf', 'scale=480:480:flags=lanczos,unsharp=5:5:0.55:5:5:0', '-frames:v', '1', small]);
  console.log('cover', path.relative(REPO, small), path.relative(REPO, big));
}

function banner(src, outDir) {
  const { w, h } = probe(src);
  const ch = Math.round(w * 9 / 16) <= h ? Math.round(w * 9 / 16) : h;
  const cw = Math.round(ch * 16 / 9);
  const out = path.join(outDir, 'banner-1920x1080.png');
  render(src, { x: Math.round((w - cw) / 2), y: Math.round((h - ch) / 2), w: cw, h: ch }, 1920, 1080, { cx: 960, top: 64, width: 1060 }, out,
    [0.38, 0.82], [0.14, 0.35]);
  console.log('banner', path.relative(REPO, out));
}

fs.mkdirSync(OUT, { recursive: true });
if (args.sample) {
  // one cover per candidate title font (pick by eye), into --sample dir
  const dir = path.resolve(args.sample);
  fs.mkdirSync(dir, { recursive: true });
  for (const f of ['impact.ttf', 'TCCEB.TTF', 'FRADMCN.TTF', 'BERNHC.TTF', 'AGENCYB.TTF', 'ARIALNB.TTF', 'STENCIL.TTF', 'GILLUBCD.TTF']) {
    const full = 'C:/Windows/Fonts/' + f;
    if (!fs.existsSync(full)) continue;
    const child = process.argv.slice(2).filter((a, i, all) => a !== '--sample' && all[i - 1] !== '--sample');
    execFileSync(process.execPath, [__filename, ...child, '--font', full, '--out', path.join(dir, f.replace(/\..*$/, '')), '--nobanner', '1'], { stdio: 'inherit' });
  }
} else {
  cover(path.resolve(SRC), parseFloat(args.shift || '0'), OUT);
  if (!args.nobanner) banner(path.resolve(args['banner-src'] || SRC), OUT);
}
