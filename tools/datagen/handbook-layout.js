// v0.700: the handbook's guide pages. The generators write one text per topic (docs/lang-keys-*.json, keys handbook-<topic>-text, paragraphs parted by
// <br><br>); this module joins and shortens them into the PAGES below. merge-lang.js calls compose() on every merge, so en.json holds the finished pages
// only, and writePages() for config/handbook/*.json. The tables that are too long for the handbook go to docs/HANDBOOK_TABLES.md (writeTables).
//   The translations hold the finished pages too and are edited by hand (their paragraphs match the English ones).
// Page part: [topic, paragraphs, options]. Paragraph: a number or [number, [line numbers], how the last line's lead-in ends]:
//   'dot' = its closing colon becomes a full stop, 'cut' = its last sentence is dropped (both when the list it introduces is left out).
// Options: head = the topic whose title replaces the heading of the first paragraph.
const fs = require('fs'), path = require('path');
const ROOT = path.resolve(__dirname, '..', '..');
const MOD = path.join(ROOT, 'ModernArsenal', 'assets', 'modernarsenal');
const DIR = path.join(MOD, 'config', 'handbook');

const PAGES = [
  ['guide', [['guide', [0, 1, 2, 3, 4]], ['TOC']]],
  ['controls', [['controls', [0, 1, 2, 3, 4]]]],
  ['ammo', [['ammo', [0, 1, 2, 3, 4]]]],
  ['simpleammo', [['simpleammo', [0, 1, 2, 3, 4]]]],
  ['handloading', [['handloading', [0, 1, [2, [0], 'cut'], [3, [0, 1], 'dot'], 4, [6, [0, 1], 'dot'], [6, [17]], [7, [0, 1], 'dot'], [8, [0, 1, 2]], [9, [0, 1], 'cut'], [10, [0, 1], 'cut']]], ['part-recipes', [0]]]],
  ['bench', [['bench', [0, 1, 2]], ['wear', [0, 1, 2, 3]]]],
  ['rusted', [['rusted', [0, 1, 2, 3, 4, 5]], ['corroded', [2, 3], { heading: 'corroded' }]]],
  ['explosives', [['explosives', [0, 1, 2]], ['launchers', [0, 1, 2, 3, 4, 5]]]],
  ['heavy', [['heavy', [0, 2]], ['tripod', [0, 1, 2, 3]]]],
  ['holster', [['holster', [0, 1, 3]], ['bayonet', [0, 2, 3]]]],
  ['feedback', [['feedback', [0, 1, 2, 3, 4]], ['hearing', [0, 1, 2]], ['gore', [0, 1], { head: 'gore' }]]],
  ['hunting', [['hunting', [0, 1, 2, 3]]]],
  ['showcase', [['showcase', [0, 1, 2]], ['targets', [0, 1, 2, 3]]]],
  ['world', [['world', [1], { heading: 'world' }], ['part-world', [0]], ['world', [2, 3, 4]], ['era', [0, 1], { head: 'era' }], ['server', [0, 1]], ['part-server', [0]], ['server', [5]]]],
];
// topics without a page of their own -> the page that has their text now
const MOVED = { wear: 'bench', gore: 'feedback', targets: 'showcase', server: 'world', ballistics: 'ammo', launchers: 'explosives', tripod: 'heavy', bayonet: 'holster', hearing: 'feedback', shotstokill: 'hunting', corroded: 'rusted', era: 'world' };
// what the handbook leaves out, kept in docs/HANDBOOK_TABLES.md
const TABLES = [['shotstokill', null], ['ballistics', null], ['handloading', [2, 3, 5, 6, 7, 8, 9, 10, 11, 12, 13, 14, 15, 16, 17, 18, 19, 20, 21, 22, 23, 24, 25]], ['corroded', [4, 5]], ['hunting', null], ['era', [2, 3, 4]], ['server', [2, 3, 4, 6]]];

const isPageKey = (k) => /^handbook-(?!extra-)(part-)?[a-z]+-(title|text)$/.test(k);
const paragraphs = (s) => s.split(/(?:<br>\s*){2,}/).map((p) => p.trim());
const plainTitle = (s) => s.replace(/^Modern Arsenal \d\d\s?[:：]\s*/, '');
const tk = (t) => `handbook-${t}-text`, hk = (t) => `handbook-${t}-title`;

function endLeadIn(s, how) {
  const end = /：\s*$/.test(s) ? '。' : '.';
  if (how === 'dot') return s.replace(/\s*[:：]\s*$/, end);
  if (how === 'cut') { const i = Math.max(s.lastIndexOf('. '), s.lastIndexOf('。')); if (i < 0) throw new Error('no sentence to keep in: ' + s.slice(0, 80)); return s.slice(0, i + 1); }
  return s;
}
// links to pages that moved, and the two sentences that point at tables the handbook no longer has
function fixLinks(s) {
  return s.replace(/\s*[（(][^（()）]*<a href="handbook:\/\/modernarsenal-shotstokill">[^<]*<\/a>[^（()）]*[)）]/g, '')
    .replace(/\s*[:：][^:：<]*<a href="handbook:\/\/modernarsenal-ballistics">[^<]*<\/a>[^.。]*([.。])/g, '$1')
    .replace(/handbook:\/\/modernarsenal-([a-z]+)/g, (m, t) => 'handbook://modernarsenal-' + (MOVED[t] || t));
}

function partText(lang, [topic, list, opt = {}]) {
  const src = lang[tk(topic)];
  if (src === undefined) throw new Error('handbook-layout: no text ' + tk(topic));
  const ps = paragraphs(src);
  const out = list.map((e) => {
    const [n, lines, how] = Array.isArray(e) ? e : [e];
    if (ps[n] === undefined || ps[n] === '') throw new Error(`handbook-layout: ${topic} has no paragraph ${n}`);
    if (!lines) return ps[n];
    const ls = ps[n].split('<br>');
    for (const l of lines) if (ls[l] === undefined) throw new Error(`handbook-layout: ${topic} paragraph ${n} has no line ${l}`);
    const kept = lines.map((l) => ls[l]);
    kept[kept.length - 1] = endLeadIn(kept[kept.length - 1], how);
    return kept.join('<br>');
  });
  if (opt.head) out[0] = out[0].replace(/^<strong>[^<]*<\/strong>/, `<strong>${plainTitle(lang[hk(opt.head)])}</strong>`);
  if (opt.heading) out.unshift(`<strong>${plainTitle(lang[hk(opt.heading)])}</strong>`);
  return out.join('<br><br>');
}

/** Turns the topic texts in `lang` into the finished pages (mutates it). `titles`: page -> title. */
function compose(lang) {
  const title = (i) => { const t = lang['handbook-part-title-' + PAGES[i][0]]; if (!t) throw new Error('handbook-layout: no title for ' + PAGES[i][0]); return t; };
  const done = {};
  PAGES.forEach(([page, parts], i) => {
    done[hk(page)] = title(i);
    done[tk(page)] = parts.map((p) => p[0] !== 'TOC' ? partText(lang, p)
      : paragraphs(lang[tk('guide')])[5].split('<br>')[0] + PAGES.map(([c], j) => j === i ? '' : `<br><a href="handbook://modernarsenal-${c}">${plainTitle(title(j))}</a>`).join('')).join('<br><br>') + '<br>';
  });
  for (const k of Object.keys(lang)) if (isPageKey(k) || /^handbook-part-title-/.test(k)) delete lang[k];
  Object.assign(lang, done);
  for (const k of Object.keys(lang)) if (typeof lang[k] === 'string' && lang[k].includes('handbook://modernarsenal-')) lang[k] = fixLinks(lang[k]);
}
/** Removes finished pages before a merge, so the topic texts come back from docs/lang-keys-*.json. */
function reset(lang) { for (const k of Object.keys(lang)) if (isPageKey(k)) delete lang[k]; }

function writePages() {
  const want = new Map(PAGES.map(([p], i) => [`${String(i + 1).padStart(2, '0')}-modernarsenal-${p}.json`, JSON.stringify({ pageCode: 'modernarsenal-' + p, title: `modernarsenal:${hk(p)}`, text: `modernarsenal:${tk(p)}` }, null, '\t') + '\n']));
  fs.mkdirSync(DIR, { recursive: true });
  for (const f of fs.readdirSync(DIR)) if (!want.has(f)) fs.unlinkSync(path.join(DIR, f));
  for (const [f, s] of want) { const p = path.join(DIR, f); if (!fs.existsSync(p) || fs.readFileSync(p, 'utf8').replace(/\r\n/g, '\n') !== s) fs.writeFileSync(p, s); }
}

/** The full tables, in English, from the topic texts (call before compose). */
function tablesMarkdown(lang) {
  const md = (s) => s.replace(/<a [^>]*>([^<]*)<\/a>/g, '$1').replace(/<hk>([^<]*)<\/hk>/g, '`$1`').replace(/<\/?strong>/g, '**').replace(/<\/?i>/g, '*').replace(/\*{4}/g, '').replace(/&gt;/g, '>').replace(/&amp;/g, '&')
    .split('<br>').map((l) => l.trim()).filter(Boolean).join('  \n');
  let out = '# Modern Arsenal tables\n\nThe long tables behind the in-game handbook: hits to kill, ballistics, reloading data and more. Generated from the game data by `tools/datagen/handbook-layout.js`; do not edit.\n';
  for (const [t, list] of TABLES) {
    const ps = paragraphs(lang[tk(t)]);
    out += `\n## ${plainTitle(lang[hk(t)])}\n\n` + (list ? list.map((n) => ps[n]) : ps).filter(Boolean).map(md).join('\n\n') + '\n';
  }
  return out;
}
module.exports = { PAGES, compose, reset, writePages, tablesMarkdown, TABLES_FILE: path.join(ROOT, 'docs', 'HANDBOOK_TABLES.md') };
