// ModDB page helper. docs/moddb-description.html is the source of truth and is edited by hand (paste it into the ModDB editor's
// HTML/source view). This script never rewrites the page's text; it only does the mechanical parts:
//
//   node tools/moddb/gen-description.js                     check: version, image files, links; writes the local preview
//   node tools/moddb/gen-description.js --write             also updates the version strings to ModernArsenal/modinfo.json and
//                                                           puts the shared sections (below) on the page
//   node tools/moddb/gen-description.js --repo you/Name     retargets every GitHub link and image URL to another repo (implies --write)
//
// Three sections are the same on all of the author's mod pages. They live in docs/moddb/ and go between the markers
// <!-- name --> and <!-- /name --> on the page. Don't edit their text here or on the page; refresh the files, then run --write:
//   ai-top, ai-transparency   python -X utf8 "../VS AI Transparency/ai_transparency.py" "." --also "../VS Arsenal"
//                             (no colour or margin options: this page uses the tool's defaults)
//   more-mods                 python "../VS Modern Power Tools/tools/moddb/more_mods.py" --page arsenal, saved as docs/moddb/more-mods.html
//                             (its logos load from the Modern Power Tools repository; the margin is set to this page's here)
//
// The preview (tools/moddb/out/preview.html, gitignored) shows the page with the local docs/moddb/img files, so it can be
// checked in a browser before the images are pushed to GitHub (the live page loads them from raw.githubusercontent.com).
// (Up to 0.500.0-pre.1 this script generated the whole page; since then the author edits the HTML directly.)
'use strict';
const fs = require('fs');
const path = require('path');

const ROOT = path.join(__dirname, '..', '..');
const HTML = path.join(ROOT, 'docs', 'moddb-description.html');
const IMG_DIR = path.join(ROOT, 'docs', 'moddb', 'img');
const arg = (k) => { const i = process.argv.indexOf(k); return i > 0 ? process.argv[i + 1] : null; };
const newRepo = arg('--repo');
const write = process.argv.includes('--write') || !!newRepo;

let html = fs.readFileSync(HTML, 'utf8');
const version = JSON.parse(fs.readFileSync(path.join(ROOT, 'ModernArsenal', 'modinfo.json'), 'utf8')).version;
let problems = 0;
const warn = (m) => { problems++; console.log('WARN ' + m); };

// ---- shared sections: the page holds the current text of docs/moddb/<name>.html
const eol = html.includes('\r\n') ? '\r\n' : '\n';
const block = (name) => new RegExp(`<!-- ${name} -->[\\s\\S]*?<!-- /${name} -->`);
for (const name of ['ai-top', 'more-mods', 'ai-transparency']) {
  const text = fs.readFileSync(path.join(ROOT, 'docs', 'moddb', name + '.html'), 'utf8').trim()
    .replace(/margin: 20px 3%/g, 'margin: 20px 32px').replace(/\r?\n/g, eol);
  const want = `<!-- ${name} -->${eol}${text}${eol}<!-- /${name} -->`;
  const have = html.match(block(name));
  if (!have) warn(`no <!-- ${name} --> markers on the page`);
  else if (have[0] === want) console.log(`section: ${name}`);
  else if (write) { html = html.replace(have[0], () => want); console.log(`section: ${name} updated`); }
  else warn(`section ${name} differs from docs/moddb/${name}.html (run with --write)`);
}

// ---- repo: every github.com / raw.githubusercontent.com link must point at the same repo (the more-mods logos have their own)
const moreMods = (html.match(block('more-mods')) || [''])[0];
const HOLD = '<!-- more-mods held -->';
if (moreMods) html = html.replace(moreMods, () => HOLD);
const repos = new Set([...html.matchAll(/(?:github\.com|raw\.githubusercontent\.com)\/([\w.-]+\/[\w.-]+)/g)].map((m) => m[1]));
if (newRepo) {
  for (const r of repos) html = html.split(`github.com/${r}`).join(`github.com/${newRepo}`).split(`githubusercontent.com/${r}`).join(`githubusercontent.com/${newRepo}`);
  console.log(`repo: ${[...repos].join(', ') || '(none)'} -> ${newRepo}`);
} else if (repos.size > 1) warn(`links point at more than one repo: ${[...repos].join(', ')}`);
else console.log(`repo: ${[...repos][0] || '(none)'}`);

// ---- version: "pre-release X, for testers" and "Version X is an early pre-release" follow modinfo.json
const verRe = /\b\d+\.\d+\.\d+(?:-[0-9A-Za-z.]+)?\b(?=(?:, for testers| is an early pre-release))/g;
const found = [...new Set(html.match(verRe) || [])];
if (found.some((v) => v !== version)) {
  if (write) { html = html.replace(verRe, version); console.log(`version: ${found.join(', ')} -> ${version}`); }
  else warn(`page says ${found.join(', ')} but modinfo.json is ${version} (run with --write)`);
} else console.log(`version: ${version}`);

// ---- images: every referenced file exists locally (pushed to the repo with the docs)
const imgs = [...html.matchAll(/src="[^"]*\/docs\/moddb\/img\/([^"]+)"/g)].map((m) => m[1]);
for (const f of imgs) if (!fs.existsSync(path.join(IMG_DIR, f))) warn(`image missing: docs/moddb/img/${f}`);
const unused = fs.readdirSync(IMG_DIR).filter((f) => !imgs.includes(f));
console.log(`images: ${imgs.length} referenced${unused.length ? `, not used: ${unused.join(', ')}` : ''}`);


// ---- local preview with the local images
const outDir = path.join(__dirname, 'out');
fs.mkdirSync(outDir, { recursive: true });
const preview = html.replace(/https:\/\/raw\.githubusercontent\.com\/[\w.-]+\/[\w.-]+\/[\w.-]+\/docs\/moddb\/img\//g, '../../../docs/moddb/img/')
  .replace(HOLD, () => moreMods);
html = html.replace(HOLD, () => moreMods);
if (write) fs.writeFileSync(HTML, html);
fs.writeFileSync(path.join(outDir, 'preview.html'),
  '<!doctype html><meta charset="utf-8"><meta name="viewport" content="width=device-width, initial-scale=1"><title>ModDB preview</title><body style="background:#e9e6dc;padding:24px">' + preview + '</body>');
console.log(`preview: ${path.relative(ROOT, path.join(outDir, 'preview.html'))}${problems ? `  (${problems} warning(s))` : ''}`);
process.exitCode = problems ? 1 : 0;
