// OBSOLETE: superseded by tools/shapepreview/derive-transforms.js (which writes docs/transforms-misc.json from the VS render math).
// Running this would overwrite the derived values with the old guesses, so it now refuses to run.
if (require.main === module) { console.error("tools/transforms-misc.js is obsolete: run node tools/shapepreview/derive-transforms.js --write"); process.exit(1); }
// Generates docs/transforms-misc.json (starting transforms for non-gun items) from shape bounding boxes.
const fs=require('fs'),path=require('path');
const ROOT=path.resolve(__dirname,'..'),SH=path.join(ROOT,'ModernArsenal/assets/modernarsenal/shapes');
const list=['item/attachment/reddot','item/attachment/acog','item/attachment/scope','item/attachment/suppressor','item/attachment/extmag','item/attachment/foregrip','item/attachment/laser','item/ammo/9mm','item/ammo/45acp','item/ammo/50ae','item/ammo/556','item/ammo/762x39','item/ammo/762x51','item/ammo/12ga','item/ammo/50bmg','item/ammo/rocket','item/grenade/frag','item/grenade/flash','entity/rocket','item/gunpart/barrelshort','item/gunpart/barrellong','item/gunpart/barrelheavy','item/gunpart/receiversmall','item/gunpart/receiverlarge','item/gunpart/mechanism','item/gunpart/stock','item/gunpart/grip','item/gunpart/launchtube','item/gunpart/lens','item/gunkit'];
const r=v=>Math.round(v*1000)/1000;const out={_note:'Starting-point ModelTransform values for non-gun items (VS units: translation in block fractions = shape units/16, origin 0..1). Each translation recentres the shape bbox on (8,8,8) so scale/rotation pivot about its centre. Tune in game with .tfedit. Item shapes use 32 units = 1 m, hence the large scales. entity/rocket has no item transforms; only "entityScale" hint.'};
for(const k of list){
  const j=JSON.parse(fs.readFileSync(path.join(SH,k+'.json'),'utf8'));
  const mn=[1e9,1e9,1e9],mx=[-1e9,-1e9,-1e9];
  for(const e of j.elements){ // conservative bbox (ignores rotation, fine for octagon/fins)
    for(let i=0;i<3;i++){mn[i]=Math.min(mn[i],e.from[i]);mx[i]=Math.max(mx[i],e.to[i]);}}
  const c=[0,1,2].map(i=>(mn[i]+mx[i])/2), d=[0,1,2].map(i=>mx[i]-mn[i]);
  const md=Math.max(...d);
  if(k==='entity/rocket'){out[k]={bbox:{min:mn.map(r),max:mx.map(r)},entityScale:r(1/2),note:'1 unit=1/32 m; VS entity shape scale 1 = 16u/block, so use scale ~0.5 if matching real size, up to 1 for visibility. Centre at origin, +X forward.'};continue;}
  const gs=r(Math.min(Math.max(11/md,0.3),7));
  const tr=f=>[r((8-c[0])/16*f),r((8-c[1])/16*f),r((8-c[2])/16*f)];
  const org=[0.5,0.5,0.5];
  const big=md>=14;
  out[k]={
    bbox:{min:mn.map(r),max:mx.map(r)},
    guiTransform:{translation:tr(gs),rotation:big?[-20,-35,0]:[-25,-30,0],origin:org,scale:gs},
    fpHandTransform:{translation:[0,0,0],rotation:[0,-80,0],origin:org,scale:r(gs*0.55)},
    tpHandTransform:{translation:[-0.9,-0.1,-0.7],rotation:[0,0,-90],origin:org,scale:r(gs*0.4)},
    groundTransform:{translation:[0,0,0],rotation:[0,0,0],origin:org,scale:r(gs*0.35)},
    groundTransformNote:'translation here is residual after recentring; add ('+tr(1).map(r).join(', ')+') * scale if the shape pivots off-centre'
  };
}
out['block/gunsmithbench']={note:'Block shape at 16u = 1 block; no item transforms needed beyond defaults (blocktype can reuse vanilla block gui/fp/tp/ground defaults; gui rotation [-22.6,-45,0] scale 0.7 is typical).'};
fs.writeFileSync(path.join(ROOT,'docs/transforms-misc.json'),JSON.stringify(out,null,1));
