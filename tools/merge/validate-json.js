// Validates every JSON under ModernArsenal/assets (strict JSON.parse) and runs data cross-checks.
const fs = require('fs'), path = require('path');
const ROOT = path.resolve(__dirname, '..', '..', 'ModernArsenal', 'assets', 'modernarsenal');
const VANILLA = 'G:/Games/Vintagestory/assets';
let errors = 0, count = 0;
const err = (m) => { errors++; console.log('ERROR', m); };
function walk(d, f) { for (const e of fs.readdirSync(d, { withFileTypes: true })) { const p = path.join(d, e.name); e.isDirectory() ? walk(p, f) : f(p); } }
const files = {};
walk(ROOT, (p) => { if (!p.endsWith('.json')) return; count++; try { files[path.relative(ROOT, p).split(path.sep).join('/')] = JSON.parse(fs.readFileSync(p, 'utf8')); } catch (e) { err(p + ': ' + e.message); } });
console.log('parsed', count, 'json files');

// vanilla base codes
const vcodes = new Set();
for (const dom of ['game', 'survival', 'creative']) {
  for (const sub of ['itemtypes', 'blocktypes']) {
    const base = path.join(VANILLA, dom, sub); if (!fs.existsSync(base)) continue;
    walk(base, (p) => { const m = fs.readFileSync(p, 'utf8').match(/^\s*code:\s*"([^"]+)"/m); if (m) vcodes.add(m[1]); });
  }
}
// our codes
const ours = new Set(); const gunparts = [];
for (const [f, o] of Object.entries(files)) {
  if (f.startsWith('itemtypes/') || f.startsWith('blocktypes/')) {
    if (!o.code) continue;
    if (!o.variantgroups) { ours.add(o.code); continue; }
    let combos = [o.code];
    for (const g of o.variantgroups) combos = combos.flatMap((c) => g.states.map((s) => c + '-' + s));
    combos.forEach((c) => ours.add(c));
  }
}
function oursMatch(code) { const re = new RegExp('^' + code.replace(/\*/g, '.*') + '$'); return [...ours].some((c) => re.test(c)); }
function checkCode(code, where) {
  if (!code) return;
  code = code.replace(/^game:/, '');
  if (code.startsWith('modernarsenal:')) { if (!oursMatch(code.slice(14).replace(/\{[^}]+\}/g, '*'))) err(`${where}: unknown own code ${code}`); return; }
  const base = code.split('-')[0];
  if (!vcodes.has(code) && !vcodes.has(base)) err(`${where}: unknown vanilla code ${code}`);
}
// recipes
// v053-simpleammo: outputs the class recipes replace in a Simple Ammo world (primers of the class, rounds/cases/dies of the mapped calibers)
const SA = files["config/simpleammo.json"] || { classes: {} };
const saReplaced = new Set(); const saCals = [];
for (const c of Object.values(SA.classes)) { (c.primersReplaced || []).forEach((p) => saReplaced.add(p)); saCals.push(...(c.calibers || [])); }
function saReplacedCode(code) {
  code = (code || "").replace(/^modernarsenal:/, "");
  if (saReplaced.has(code)) return true;
  const m = code.match(/^(ammo|ammocorroded|casing|casedie)-([a-z0-9]+)/); return !!m && saCals.includes(m[2]);
}
function saReplaces(a, b) {
  const sa = (x) => x.startsWith("recipes/grid/simpleammo/");
  if (sa(a) === sa(b)) return false;
  const other = sa(a) ? b : a; return saReplacedCode(files[other].output.code);
}
const sigs = new Map();
for (const [f, o] of Object.entries(files)) {
  if (f.startsWith('recipes/grid/')) {
    for (const [k, v] of Object.entries(o.ingredients)) if (v.code) checkCode(v.code, f);
    checkCode(o.output.code, f + ' output');
    const rows = o.ingredientPattern.split(',');
    if (rows.length !== o.height || rows[0].length !== o.width || rows.some((r) => r.length !== o.width)) err(f + ': dims');
    for (const ch of new Set(o.ingredientPattern.replace(/[,_]/g, ''))) if (!o.ingredients[ch]) err(f + ': missing ingredient ' + ch);
    const sig = rows.map((r) => [...r].map((c) => c === '_' ? '_' : JSON.stringify(o.ingredients[c])).join('|')).join('/');
    // v053-simpleammo: a Simple Ammo class recipe may share its layout with the per-caliber recipe it replaces (only one of the two lives in a world)
    if (sigs.has(sig) && !saReplaces(f, sigs.get(sig))) err(`${f}: collides with ${sigs.get(sig)}`); sigs.set(sig, f);
  }
  if (f.startsWith('recipes/smithing/')) {
    checkCode(o.ingredient.code, f); checkCode(o.output.code, f);
    const v = o.pattern.flat().join('').split('').filter((c) => c === '#').length; console.log(f, 'voxels', v);
    if (v > 42) err(f + ' too many voxels');
  }
}
// asset references against DESIGN.md
const design = fs.readFileSync(path.resolve(__dirname, '..', '..', 'docs', 'DESIGN.md'), 'utf8');
const refs = [];
(function scan(o, where) { if (typeof o === 'string') { if (/^modernarsenal:(sounds|item|entity|block|textures)\//.test(o)) refs.push([o, where]); } else if (o && typeof o === 'object') for (const [k, v] of Object.entries(o)) scan(v, where); })
  ;
for (const [f, o] of Object.entries(files).filter(([f]) => /^(itemtypes|blocktypes|entities)/.test(f))) (function scan(x) { if (typeof x === 'string') { if (/^modernarsenal:(sounds|item|entity|block)\//.test(x)) refs.push([x, f]); } else if (x && typeof x === 'object') for (const [k, v] of Object.entries(x)) if (!/^textures/.test(k)) scan(v); })(o);
const soundOK = (p) => { // p like sounds/weapon/m4a1-fire ; DESIGN lists <id>-fire1..3 etc
  const name = p.split('/').pop(); const dir = p.split('/').slice(0, -1).join('/');
  const ids = ['m1911', 'm9', 'deagle', 'mp5', 'ump45', 'm4a1', 'ak47', 'scarh', 'r870', 'spas12', 'm40a3', 'barrett', 'm249', 'rpg7', 'm79', 'marlin39a', 'win21', 'sw27', 'model70', 'marlin336', 'thompson', 'garand', 'bar', 'lewis', 'smle', 'ppsh', 'mp40', 'mosin', 'svd', 'kar98k', 'sawnoff', 'tt33', 'mg42'];   // v06-launchers: m79; v06g-gunpack: the 1915+ pack
  if (dir === 'sounds/weapon') return ids.some((i) => name === i + '-fire') || ['suppressed-pistol', 'suppressed-rifle', 'dryfire', 'reload-pistol', 'reload-smg', 'reload-rifle', 'reload-lmg', 'reload-sniper', 'reload-bar', 'reload-lewis', 'smle-charger', 'ppsh-drumin', 'reload-barrett', 'reload-rpg', 'reload-m79', 'round-insert', 'break-open', 'break-close', 'lever-cycle', 'revolver-open', 'thompson-magin', 'enbloc-insert', 'shell-insert', 'pump', 'bolt-cycle', 'firemode', 'jam', 'unjam'].includes(name);
  if (dir === 'sounds/explosive') return ['explosion', 'flashbang', 'tinnitus', 'pin', 'bounce', 'grenade-throw'].includes(name);
  return false;
};
const shapeOK = (p) => { const m = p.replace(/\{[^}]+\}/, '*');
  if (p.startsWith('item/gear/')) return true;   // v06-holster: sling + holster (DESIGN "Slings and holsters")
  return /^item\/(gun|gunmag)\/[a-z0-9]+$/.test(p) || /^item\/rustedgun\/[a-z0-9]+$/.test(p) /* v060-fix-rust: derived rusted shapes (gen-rusted.js) */ || /^item\/attachment\/(reddot|acog|scope|suppressor|extmag|foregrip|laser|bayonet-6kh2|bayonet-m9|bayonet-mosin|m203|drum50, reddot|acog|scope|suppressor|extmag|foregrip|laser|bayonet-6kh2|bayonet-m9|m203|drum50|bayonet-s8498|bayonet-p1907)$/.test(p) || /^item\/ammo\//.test(p) || /^item\/grenade\/(frag|flash|\{type\})$/.test(p) || p === 'entity/rocket' || p === 'entity/grenade40' /* v06-launchers */ || p === 'entity/targetdummy' || /^item\/gunpart\//.test(p) || /^item\/(casing|handloading)\//.test(p) || p === 'item/gunkit' || p === 'block/gunsmithbench' || p === 'block/gunrack' || p === 'block/gunrack-board' /* v060-fix2-rack: the placed board, pegs drawn by the block entity */ || p.startsWith('block/target/'); };
for (let i = refs.length - 1; i >= 0; i--) if (/^modernarsenal:block\/(tripod-m192(-cradle)?|leanedgun)$/.test(refs[i][0])) refs.splice(i, 1);   // v06-tripod: M192 tripod shapes (DESIGN, v0.6 tripod)
for (const [r, f] of refs) { const p = r.slice(14); if (p.startsWith('sounds/')) { if (!soundOK(p)) err(`${f}: sound ${r} not in DESIGN`); } else if (!shapeOK(p)) err(`${f}: shape ${r} not in DESIGN`); }
console.log(refs.length, 'asset refs checked');
const lang = files['lang/en.json'];
for (const c of ours) { const k = [`item-${c}`, `block-${c}`]; if (!k.some((x) => lang[x])) err('no lang name for ' + c); }
console.log(errors ? errors + ' error(s)' : 'OK');
process.exit(errors ? 1 : 0);
