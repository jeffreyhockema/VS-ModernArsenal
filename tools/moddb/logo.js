#!/usr/bin/env node
/*
 * The ModDB logo and banner, without any release label: the AK-47 and the M4A1 (their real in-game models, gun-render.js) crossed over an
 * in-game landscape, the title under them. Laid out as HTML and captured with headless Edge (or Chrome).
 *
 *   node tools/moddb/logo.js --bg <gunless landscape image> --banner-src <1920x1080 screenshot> [--out docs/cover] [--front ak47] [--back m4a1]
 *
 * Writes cover-1440.png, cover-480.png (the 480x480 logo ModDB asks for) and banner-1920x1080.png.
 */
'use strict';
const fs = require('fs');
const os = require('os');
const path = require('path');
const { execFileSync } = require('child_process');

const REPO = path.resolve(__dirname, '..', '..');
const args = { front: 'ak47', back: 'm4a1', out: path.join(REPO, 'docs', 'cover') };
for (let i = 2; i < process.argv.length; i += 2) args[process.argv[i].replace(/^--/, '')] = process.argv[i + 1];
if (!args.bg || !args['banner-src']) { console.error('usage: logo.js --bg <image> --banner-src <image> [--out dir] [--front id] [--back id]'); process.exit(2); }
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
const gun = (id, flip) => {
  const f = path.join(tmp, `${id}-${flip}.png`);
  execFileSync(process.execPath, [path.join(__dirname, 'gun-render.js'), id, f, '--w', '1500', '--pitch', '10', '--flip', String(flip)], { stdio: 'ignore' });
  return f;
};

try {
  const big = shoot('cover-1440', 1440, 1440, `<div class="bg"></div><div class="sh"></div>
<img class="g" src="${url(gun(args.back, 1))}" style="width:1200px;transform:translate(-50%,-50%) rotate(38deg)">
<img class="g" src="${url(gun(args.front, 0))}" style="width:1230px;transform:translate(-50%,-50%) rotate(-38deg)">
<div class="t m" style="left:0;right:0;top:1000px;font-size:150px;letter-spacing:64px;text-indent:64px">MODERN</div>
<div class="t" style="left:0;right:0;top:1118px;font-size:300px;letter-spacing:22px;text-indent:22px">ARSENAL</div>`,
    `.bg{position:absolute;inset:-30px;background:url("${url(args.bg)}") 50% 0/cover;filter:blur(4px) brightness(.92)}
.sh{position:absolute;inset:0;background:radial-gradient(circle at 50% 40%,rgba(0,0,0,0) 30%,rgba(8,7,4,.72) 92%),linear-gradient(to bottom,rgba(8,7,4,0) 55%,rgba(8,7,4,.93) 80%)}
.g{position:absolute;left:50%;top:530px;filter:drop-shadow(0 0 2px #000) drop-shadow(0 0 3px #000) drop-shadow(0 16px 22px rgba(0,0,0,.75)) brightness(1.18) contrast(1.08)}`);
  execFileSync('ffmpeg', ['-y', '-v', 'error', '-i', big, '-vf', 'scale=480:480:flags=lanczos,unsharp=5:5:0.4:5:5:0', '-frames:v', '1', path.join(OUT, 'cover-480.png')]);
  shoot('banner-1920x1080', 1920, 1080, `<div class="bg"></div><div class="sh"></div>
<div class="t" style="left:80px;top:64px;font-size:170px;letter-spacing:12px"><span style="color:#e8b95a">MODERN</span> ARSENAL</div>`,
    `.bg{position:absolute;inset:0;background:url("${url(args['banner-src'])}") 50% 50%/cover}
.sh{position:absolute;inset:0;background:linear-gradient(to bottom,rgba(8,7,4,.72),rgba(8,7,4,0) 34%)}`);
  console.log('cover-1440.png, cover-480.png, banner-1920x1080.png -> ' + path.relative(REPO, OUT));
} finally { try { fs.rmSync(tmp, { recursive: true, force: true, maxRetries: 5, retryDelay: 300 }); } catch { /* the browser may still hold its profile */ } }
