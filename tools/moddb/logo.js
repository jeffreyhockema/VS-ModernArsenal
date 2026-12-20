#!/usr/bin/env node
/*
 * The ModDB logo and banner, without any release label: real in-game screenshots (AutoShot captures), cropped and lightly graded, with the
 * title over the sky. Nothing is composited into the picture. Laid out as HTML and captured with headless Edge (or Chrome).
 *
 *   node tools/moddb/logo.js --cover-src <1920x1080 screenshot> --banner-src <1920x1080 screenshot> [--cover-x 280] [--bright 1.45] [--out docs/cover]
 *
 * --cover-x is the left edge of the 1620x1080 (3:2) area taken from the cover screenshot, --bright its brightness.
 * Writes cover-1440.png (1440x960), cover-480.png (the 480x320 ModDB logo) and banner-1920x1080.png.
 */
'use strict';
const fs = require('fs');
const os = require('os');
const path = require('path');
const { execFileSync } = require('child_process');

const REPO = path.resolve(__dirname, '..', '..');
const args = { 'cover-x': '280', bright: '1.45', out: path.join(REPO, 'docs', 'cover') };
for (let i = 2; i < process.argv.length; i += 2) args[process.argv[i].replace(/^--/, '')] = process.argv[i + 1];
if (!args['cover-src'] || !args['banner-src']) { console.error('usage: logo.js --cover-src <image> --banner-src <image> [--cover-x px] [--bright f] [--out dir]'); process.exit(2); }
const BROWSER = ['C:/Program Files (x86)/Microsoft/Edge/Application/msedge.exe', 'C:/Program Files/Microsoft/Edge/Application/msedge.exe', 'C:/Program Files/Google/Chrome/Application/chrome.exe'].find(p => fs.existsSync(p));
if (!BROWSER) { console.error('needs Edge or Chrome'); process.exit(2); }

const tmp = fs.mkdtempSync(path.join(os.tmpdir(), 'ma-logo-'));
const OUT = path.resolve(args.out);
fs.mkdirSync(OUT, { recursive: true });
const url = f => 'file:///' + path.resolve(f).replace(/\\/g, '/').split('/').map((s, i) => i ? encodeURIComponent(s) : s).join('/');

function shoot(name, w, h, body, css) {
  const html = path.join(tmp, name + '.html'), png = path.join(OUT, name + '.png');
  fs.writeFileSync(html, `<!DOCTYPE html><meta charset="utf-8"><style>*{margin:0;box-sizing:border-box}
body{width:${w}px;height:${h}px;overflow:hidden;background:#0a0905;position:relative;font-family:'Agency FB',sans-serif}
.t{position:absolute;text-align:center;font-weight:bold;line-height:1;white-space:nowrap;color:#f5f0e6;text-shadow:0 .03em .09em rgba(0,0,0,.9),0 .01em 0 #000}
.t.m{color:#e8b95a}${css}</style>${body}`);
  fs.rmSync(png, { force: true });
  execFileSync(BROWSER, ['--headless=new', '--disable-gpu', '--hide-scrollbars', '--allow-file-access-from-files', '--user-data-dir=' + path.join(tmp, 'profile'), `--window-size=${w},${h}`, '--screenshot=' + png, url(html)], { stdio: 'ignore' });
  if (!fs.existsSync(png)) throw new Error('no capture: ' + png);
  return png;
}
try {
  const k = 960 / 1080;   // a 3:2 crop of a 1080 px high screenshot, scaled to the cover
  const big = shoot('cover-1440', 1440, 960, `<div class="bg"></div><div class="sh"></div>
<div class="t m" style="left:0;right:0;top:40px;font-size:120px;letter-spacing:64px;text-indent:64px">MODERN</div>
<div class="t" style="left:0;right:0;top:132px;font-size:240px;letter-spacing:18px;text-indent:18px">ARSENAL</div>`,
    `.bg{position:absolute;inset:0;background:url("${url(args['cover-src'])}") ${-args['cover-x'] * k}px 0/${1920 * k}px 960px no-repeat;filter:contrast(1.06) saturate(1.1) brightness(${args.bright})}
.sh{position:absolute;inset:0;background:linear-gradient(to bottom,rgba(8,7,4,.45),rgba(8,7,4,.3) 28%,rgba(8,7,4,0) 48%)}`);
  execFileSync('ffmpeg', ['-y', '-v', 'error', '-i', big, '-vf', 'scale=480:320:flags=lanczos,unsharp=5:5:0.4:5:5:0', '-frames:v', '1', path.join(OUT, 'cover-480.png')]);
  shoot('banner-1920x1080', 1920, 1080, `<div class="bg"></div><div class="sh"></div>
<div class="t" style="left:80px;top:64px;font-size:170px;letter-spacing:12px"><span style="color:#e8b95a">MODERN</span> ARSENAL</div>`,
    `.bg{position:absolute;inset:0;background:url("${url(args['banner-src'])}") 50% 50%/cover}
.sh{position:absolute;inset:0;background:linear-gradient(to bottom,rgba(8,7,4,.72),rgba(8,7,4,0) 34%)}`);
  console.log('cover-1440.png, cover-480.png, banner-1920x1080.png -> ' + path.relative(REPO, OUT));
} finally { try { fs.rmSync(tmp, { recursive: true, force: true, maxRetries: 5, retryDelay: 300 }); } catch { /* the browser may still hold its profile */ } }
