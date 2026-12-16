// Model generator B (proportion-corrected, 2x resolution; canonical since the merge, see docs/reports/proportions-b.md). Writes the LIVE assets.
// node tools/modelgen/gen-b.js   (element names, mount-point keys, axes: unchanged; geometry rebuilt from real-photo measurements)
'use strict';
const {Gun,C,decodePng}=require('./lib');
const fsx=require('fs'),pathx=require('path');
// ---- B-only z-fight resolver: any two same-facing, coplanar, overlapping faces of axis-aligned elements are separated by
// nudging the SMALLER element's face outward by 0.03 u (details/end caps protrude; octagon tube end caps separate). Iterates until clean.
function fixZ(g){
 const E=g.el.filter(e=>!e.rotationX&&!e.rotationY); // Z-rotated parts only take part for their z-facing (north/south) planes
 const vol=e=>(e.to[0]-e.from[0])*(e.to[1]-e.from[1])*(e.to[2]-e.from[2]);
 const ext=(e,k)=>{ // extent on axis k; Z-rotated parts use their rotated xy bounds
  if(!e.rotationZ||k===2)return [e.from[k],e.to[k]];const o=e.rotationOrigin,a=e.rotationZ*Math.PI/180,c=Math.cos(a),sn=Math.sin(a);
  const v=[];for(const x of [e.from[0],e.to[0]])for(const y of [e.from[1],e.to[1]]){const dx=x-o[0],dy=y-o[1];v.push(k===0?o[0]+dx*c-dy*sn:o[1]+dx*sn+dy*c);}return [Math.min(...v),Math.max(...v)];};
 const info=(e,ax,side)=>{const fn=ax===2?(side?'south':'north'):ax===0?(side?'east':'west'):(side?'up':'down');const f=e.faces[fn];return f&&f.enabled!==false;};
 for(let it=0;it<12;it++){let changed=0;
  for(let ax=0;ax<3;ax++)for(let side=0;side<2;side++){
   const o=[0,1,2].filter(k=>k!==ax);
   for(let i=0;i<E.length;i++)for(let j=i+1;j<E.length;j++){
    const a=E[i],b=E[j];
    if((a.rotationZ||b.rotationZ)&&ax!==2)continue;
    if(!info(a,ax,side)||!info(b,ax,side))continue;
    const pa=side?a.to[ax]:a.from[ax],pb=side?b.to[ax]:b.from[ax];
    if(Math.abs(pa-pb)>0.004)continue;
    const A0=ext(a,o[0]),A1=ext(a,o[1]),B0=ext(b,o[0]),B1=ext(b,o[1]);const w=Math.min(A0[1],B0[1])-Math.max(A0[0],B0[0]),h=Math.min(A1[1],B1[1])-Math.max(A1[0],B1[0]);
    if(w<=0||h<=0||w*h<0.0025)continue;
    const m=vol(a)<=vol(b)?a:b;
    if(side)m.to[ax]=Math.round((m.to[ax]+0.03)*1000)/1000;else m.from[ax]=Math.round((m.from[ax]-0.03)*1000)/1000;
    changed++;}
  }
  if(!changed)break;}
}
// ---- B-only: default "game art" finishing on every detailed (d) part: bottom grime, top-edge wear highlight, subtle top-face wear noise
// (FP players mostly see the top and left (north) faces). Opt out with opts.nograime.
const _d=Gun.prototype.d;
Gun.prototype.d=function(name,tex,x,y,z,ops,opts={}){
 const extra=[];
 if(!opts.nograime&&x[1]-x[0]>=1.5&&y[1]-y[0]>=0.75){
  extra.push(['sh','sn',[x[0],x[1]],[y[0],y[0]+0.35],-16]);
  extra.push(['sh','sn',[x[0],x[1]],[y[1]-0.25,y[1]],12]);
  extra.push(['noise','up',Math.floor(x[0]*13+y[0]*7+1),0.05,6]);
  {const zz=typeof z==='number'?[-z,z]:z;if(zz[1]-zz[0]>=0.9){extra.push(['sh','up',[x[0],x[1]],[zz[0],zz[1]],6]);extra.push(['sh','up',[x[0],x[1]],[zz[0],zz[0]+0.25],14]);extra.push(['sh','up',[x[0],x[1]],[zz[1]-0.25,zz[1]],14]);extra.push(['sh','sn',[x[0],x[1]],[y[1]-0.5,y[1]-0.25],7]);}}
 }
 return _d.call(this,name,tex,x,y,z,[...ops,...extra],opts);
};

// ================= B-only material system =================
// Every non-glass face is mapped to a clean procedural swatch in the per-gun atlas (fine stipple / brushed streaks / long grain) instead of the
// shared palette tiles, whose large low-frequency mottling read as smeared blotches on the big faces seen in first person.
const MATN={gm:'gunmetal',blued:'blued-steel',steel:'steel-worn',park:'parkerized',poly:'polymer-black',tan:'polymer-tan',olive:'polymer-olive',
 wood:'wood-walnut',woodl:'wood-light',brass:'brass',rubber:'rubber-grip',rail:'rail',knurl:'knurled',alu:'aluminum',leather:'leather',black:'black-paint',
 rpg:'rpg-olive',warhead:'warhead-olive',orange:'orange-tip',card:'cardboard',chrome:'chrome'};
const MATDIR=pathx.join(__dirname,'..','..','ModernArsenal/assets/modernarsenal/textures/item/gun/mat');
const avgC={};
function avg(key){if(avgC[key])return avgC[key];let a=[90,90,90];
 try{const P=decodePng(fsx.readFileSync(pathx.join(MATDIR,MATN[key]+'.png')));let r=0,g=0,b=0,n=0;for(let i=0;i<P.data.length;i+=4)if(P.data[i+3]>40){r+=P.data[i];g+=P.data[i+1];b+=P.data[i+2];n++;}if(n)a=[r/n,g/n,b/n];}catch(e){}
 return avgC[key]=a;}
const hash=(x,y,s)=>{let h=(x*374761393+y*668265263+s*2147483647)|0;h=(h^(h>>>13))*1274126177|0;h^=h>>>16;return ((h>>>0)%10007)/10007;}; // 0..1
const POLY=new Set(['tan','olive','poly','brass','orange','warhead','rpg','card','leather','chrome','copper']);
const METAL=new Set(['gm','blued','steel','park','black','alu']);
function matPix(key,x,y){
 const a=avg(key);let d=0,m=1;
 if(POLY.has(key)){d=(hash(x,y,1)-0.5)*9;}                                   // fine even matte stipple
 else if(METAL.has(key)){const st=(hash(0,y,2)-0.5)*(key==='steel'?9:6);d=st+(hash(x,y,3)-0.5)*3;}   // fine brushed / parkerized streaks
 else if(key==='wood'||key==='woodl'){const row=(hash(0,Math.floor(y/1),4)-0.5)*8,lowf=Math.sin(x*0.07+hash(0,y,5)*6)*3+Math.sin(x*Math.PI*2/40)*4;d=row+lowf+(hash(x,y,6)-0.5)*3;if(hash(Math.floor(x/20),y,7)<0.03)d-=16;} // long clean grain along u
 else if(key==='rubber'){d=hash(x,y,8)<0.14?10:(hash(x,y,9)<0.3?-4:0);}       // stippled dots
 else if(key==='rail'||key==='knurl'){d=((x+y)&1)?5:-5;d+=(hash(x,y,10)-0.5)*3;}
 else d=(hash(x,y,11)-0.5)*6;
 return [a[0]*m+d,a[1]*m+d,a[2]*m+d];
}
const _canvas=Gun.prototype.canvas;
Gun.prototype.canvas=function(pos,pw,ph,tex,flat){
 const cv=_canvas.call(this,pos,pw,ph,tex,true);const A=this.atlas,AT=this.AT*this.R;
 if(tex!=='glass')for(let y=0;y<ph;y++)for(let x=0;x<pw;x++){const o=((pos.y+y)*AT+pos.x+x)*4,c=matPix(tex,pos.x+x,pos.y+y);A[o]=Math.max(0,Math.min(255,c[0]));A[o+1]=Math.max(0,Math.min(255,c[1]));A[o+2]=Math.max(0,Math.min(255,c[2]));A[o+3]=255;}
 return cv;};
function swatches(g){
 const tiles={},T=24,R=g.R,AT=g.AT*R,cl=v=>Math.max(0,Math.min(255,v));
 const get=(key)=>{if(tiles[key])return tiles[key];const pos=g.alloc(T,T);tiles[key]=pos;
  for(let y=0;y<T*R;y++)for(let x=0;x<T*R;x++){const o=((pos.y*R+y)*AT+pos.x*R+x)*4,c=matPix(key,x,y);g.atlas[o]=cl(c[0]);g.atlas[o+1]=cl(c[1]);g.atlas[o+2]=cl(c[2]);g.atlas[o+3]=255;}
  return pos;};
 for(const e of g.el)for(const fn of Object.keys(e.faces)){const f=e.faces[fn];if(!f||!f.texture)continue;const key=f.texture.replace(/^#/,'');
  if(key==='detail'||key==='glass'||!MATN[key])continue;
  const pos=get(key),w=Math.min(T,f.uv[2]-f.uv[0]),h=Math.min(T,f.uv[3]-f.uv[1]);
  f.texture='#detail';f.uv=[pos.x,pos.y,pos.x+w,pos.y+h];}
 g.usedDetail=true;
}
const _save=Gun.prototype.save;Gun.prototype.save=function(mp){fixZ(this);swatches(this);return _save.call(this,mp);};
const G=(id)=>{const g=new Gun(id);g.AT=128;g.atlas=Buffer.alloc(g.AT*g.R*g.AT*g.R*4);return g;};
// Lens rule (art triage): only the face pointing out of the optic keeps the glass texture; the other 5 faces take the housing material.
function lensOnly(g,name,face,housing){const e=g.el.find(q=>q.name===name);if(!e)throw new Error('no '+name);
 for(const fn of Object.keys(e.faces)){if(fn===face)continue;e.faces[fn]={texture:'#'+housing,uv:[0,0,1,1]};}g.used.add(housing);}
// Art pass (orig): rubber eyecup ring around a recessed eyepiece pane (four unsnapped strips; x0..x1 = ring depth, yc = centre, hz/hy = pane half size).
function ocularRing(g,x0,x1,yc,hz,hy,t){const o=hz+t,p=hy+t;
 g.bf('scope_eyecup_t','rubber',[x0,x1],[yc+hy,yc+p],[-o,o]);g.bf('scope_eyecup_b','rubber',[x0,x1],[yc-p,yc-hy],[-o,o]);
 g.bf('scope_eyecup_l','rubber',[x0,x1],[yc-hy,yc+hy],[-o,-hz]);g.bf('scope_eyecup_r','rubber',[x0,x1],[yc+hy,yc-hy].sort((a,b)=>a-b),[hz,o]);}
// Fine rib row: ribs of width w every pitch p along x (name_rib0..), standing on a base plate made by the caller.
function ribRow(g,name,tex,x0,x1,p,w,y,z,fine){let i=0;for(let a=x0;a+w<=x1+1e-6;a+=p,i++)g[fine?'bf':'b'](name+'_rib'+i,tex,[a,a+w],y,z);}
const PORT=[30,31,34,255],BOLT=[105,108,114,255];
const mk=(B)=>({B,Y:(a,b)=>[B+a,B+b],y:(v)=>B+v});

// ============ SCAR-H ============ 965 mm = 31 u; (photo-measured heights relative to bore)
(()=>{const {B,Y,y}=mk(6.2);const g=G('scarh');
 g.b('stock_pad','rubber',[0,0.5],Y(-3.8,1.0),1.0);
 g.d('stock_upper','tan',[0.5,6.9],Y(-1.0,1.2),0.85,[['r','sn',[4.5,4.8],Y(-1.0,1.2),C.seam],['r','sn',[6.6,6.9],Y(-1.0,1.2),C.seam],['r','sn',[0.5,6.9],Y(1.0,1.2),[255,255,255,25]],
  ['r','sn',[1.2,3.8],Y(-0.6,0.6),[10,10,12,140]],['r','sn',[4.6,6.4],Y(-0.6,0.6),[10,10,12,140]]]); // lightening pockets
 g.b('stock_upper_front','tan',[6.9,8.6],Y(-0.6,1.2),0.85); // tapered front of the stock
 g.b('stock_cheek','tan',[1.5,6],Y(1.2,1.5),0.5);
 g.b('stock_comb_riser','tan',[1.5,5.5],Y(1.5,1.75),0.4);
 g.d('stock_lower','tan',[0.5,3.5],Y(-3.8,-1.0),0.85,[['r','sn',[1.0,2.8],Y(-3.4,-3.1),C.seam],['r','sn',[1.0,2.8],Y(-2.2,-1.9),C.seam]]);
 g.b('stock_strut_rear','tan',[3.5,6],Y(-2.4,-1.0),0.85);
 g.b('stock_strut_front','tan',[6,8.6],Y(-1.9,-1.0),0.85);
 g.b('stock_hinge','poly',[8.3,9.1],Y(-1.9,1.3),1.0);
 g.b('stock_rod','steel',[3,8],Y(-1.2,-0.9),0.3);
 g.d('lower_receiver','tan',[9,17.5],Y(-1.9,-0.8),1.0,[
  ['r','sn',[9,17.5],Y(-0.9,-0.8),C.seam],
  ['r','south',[10.6,11.0],Y(-1.35,-1.0),C.dk],['r','south',[11.4,11.8],Y(-1.35,-1.0),C.lt],['r','south',[12.2,12.6],Y(-1.35,-1.0),C.dk],
  ['r','sn',[15.8,16.4],Y(-1.6,-1.3),C.dk],['r','sn',[9.8,10.4],Y(-1.5,-1.0),C.dk],['r','sn',[13,16],Y(-1.85,-1.75),C.seam]]);
 g.b('lower_rear','tan',[9,10.4],Y(-0.8,-0.3),0.8);
 g.b('receiver_seam','black',[9.0,17.5],Y(-0.85,-0.75),1.06);
 g.b('brass_deflector','steel',[14.0,14.6],Y(-0.1,0.9),[1.05,1.35]);
 g.b('safety_lever_l','poly',[10.4,12],Y(-1.3,-1.0),[-1.4,-1.0]);
 g.b('mag_release_l','poly',[16.2,17.2],Y(-1.7,-1.4),[-1.3,-1.0]);
 g.b('stock_latch','poly',[8.8,9.3],Y(-0.6,0.0),[-1.25,-1.0]);
 g.b('safety_lever','poly',[10.4,12],Y(-1.3,-1.0),[1.0,1.4]);
 g.b('mag_release','poly',[16.2,17.2],Y(-1.7,-1.4),[1.0,1.3]);
 g.b('bolt_release','poly',[14.6,15.4],Y(-1.0,-0.7),[1.0,1.3]);
 g.b('pistol_grip','rubber',[10.3,12.7],Y(-5.2,-1.6),0.7,['z',-20,[11.5,y(-1.6),8]]);
 g.b('trigger_guard','tan',[12.4,15.6],Y(-2.5,-2.2),0.4);
 g.b('trigger_guard_front','tan',[15.2,15.6],Y(-2.5,-1.8),0.4);
 g.b('trigger','park',[13.6,14.0],Y(-2.3,-1.7),0.25);
 g.b('magwell','tan',[13.4,16.6],Y(-2.3,-1.6),1.0);
 g.d('mag','park',[13.7,16.3],Y(-5.7,-1.8),0.85,[['grid','sn',[13.9,16.1],Y(-5.4,-2.4),3,0.9,3,0.3,C.seam],['r','south',[14.4,15.6],Y(-3.0,-2.8),C.lt]]);
 g.b('mag_base','poly',[13.5,16.5],Y(-6.0,-5.7),0.95);
g.d('upper_receiver','tan',[8.6,27.7],Y(-0.8,1.2),1.05,[
  ['r','sn',[12.6,13.1],Y(-0.8,1.2),C.seam],['r','sn',[19.6,20.1],Y(-0.8,1.2),C.seam],['r','sn',[12.1,12.6],Y(-0.8,1.2),[255,255,255,22]],
  ['r','south',[13.8,18.2],Y(-0.15,0.95),PORT],['r','south',[14.6,17.4],Y(0.05,0.35),BOLT],['r','south',[14.0,18.0],Y(0.75,0.95),[255,255,255,40]],['r','south',[14.5,15.5],Y(0.2,0.6),C.brass],   // ejection port + brass
  ['r','north',[16.0,23.0],Y(0.5,0.85),PORT],['r','north',[16.0,23.0],Y(0.85,0.95),[255,255,255,40]],  // charging handle slot (left)
  ['r','sn',[12,12.25],Y(0.0,1.2),C.seam],['r','sn',[19,19.25],Y(0.0,1.2),C.seam],['r','sn',[23,23.25],Y(0.0,1.2),C.seam],['r','south',[13.6,13.8],Y(-0.25,1.05),C.seam],['r','south',[18.2,18.4],Y(-0.25,1.05),C.seam],
  ['r','sn',[9.4,12.1],Y(0.55,0.8),C.seam],['r','sn',[9.6,10.1],Y(0.0,0.4),C.lt],['r','sn',[20.6,21.1],Y(-0.55,-0.3),C.seam],
  ['r','up',[12.6,13.1],[-1.05,1.05],C.seam],['r','up',[19.6,20.1],[-1.05,1.05],C.seam],
  ['grid','sn',[21.5,27.0],Y(-0.55,-0.4),1.0,1,0.5,0.25,C.seam]]);
g.b('upper_rear','tan',[8.6,9.8],Y(-0.5,1.3),1.1);
g.b('charging_handle','poly',[16.5,18.5],Y(0.5,0.8),[-1.7,-1.0]);
g.b('charging_knob','poly',[17.5,18.25],Y(0.35,0.95),[-1.95,-1.55]);
 // Art pass (orig): slim 0.5 u Picatinny with ribs only 0.1 u proud (was a stepped pyramid from the ADS eye). The ADS eye sits at x ~11.6
 // (sight x 18 minus adsDist/scale), so the old flip-up at x 8.7 was behind it; the rear aperture is now a flip-up ring at x 14.2..14.9 on
 // rail_rear_sight: 0.12 u ears, a 0.3 u hole centred on the sight line (y 9.0).
 g.b('top_rail','rail',[8.6,28.2],Y(1.2,1.55),0.35);ribRow(g,'top_rail','rail',9.75,13.8,0.5,0.25,[7.75,7.85],0.35,true);ribRow(g,'top_rail2','rail',15.25,28.2,0.5,0.25,[7.75,7.85],0.35,true);
 g.b('rail_rear_sight','park',[14.2,14.9],Y(1.55,1.75),0.25);
 // slim flip-up BUIS: a 0.12 u stem carries a square ring (wall 0.09 u, 0.3 u hole on the sight line y 9.0)
 g.bf('rear_sight_ring_low','park',[14.3,14.7],[7.95,8.85],[-0.06,0.06]);
 g.bf('rear_sight_ring_l','park',[14.3,14.7],[8.75,9.25],[-0.24,-0.15]);
 g.bf('rear_sight_ring_r','park',[14.3,14.7],[8.75,9.25],[0.15,0.24]);
 g.bf('rear_sight_ring','park',[14.3,14.7],[9.15,9.25],[-0.24,0.24]);
 g.bf('rear_sight_ring_bot','park',[14.3,14.7],[8.75,8.85],[-0.24,0.24]);
g.d('handguard','gm',[19.5,27.7],Y(-0.95,1.2),1.1,[['grid','sn',[20.5,27.0],Y(-0.4,0.8),1.5,1,0.75,1.2,C.hole],['r','sn',[19.5,27.7],Y(-0.95,-0.7),C.seam]]);
 g.b('handguard_lower','tan',[17.5,19.5],Y(-0.95,-0.8),0.9);
 g.b('rail_bottom','rail',[21,27.2],Y(-1.25,-0.95),0.5);ribRow(g,'rail_bottom','rail',21,27.2,0.5,0.25,Y(-1.5,-1.25),0.5);
 g.b('rail_side_r','rail',[21,27.2],Y(0.1,0.6),[1.1,1.4]);ribRow(g,'rail_side_r','rail',21,24,0.5,0.25,Y(0.1,0.6),[1.3,1.75]);
 g.b('rail_side_l','rail',[21,27.2],Y(0.1,0.6),[-1.4,-1.1]);ribRow(g,'rail_side_l','rail',21,24,0.5,0.25,Y(0.1,0.6),[-1.75,-1.3]);
 g.r('barrel','gm',[27.7,29.8],B,0.33);
 g.b('gas_block','park',[26.4,27.9],Y(1.2,1.7),0.35);
 g.b('front_sight_post','park',[26.7,27.1],Y(1.7,2.7),0.15);
 g.r('flash_hider','park',[29.8,31.6],B,0.5);
 g.b('flash_slot_t','blued',[30.1,31.3],Y(0.5,0.65),0.15);g.b('flash_slot_b','blued',[30.1,31.3],Y(-0.65,-0.5),0.15);
 g.b('sling_loop','steel',[21,21.5],Y(-1.5,-0.9),0.25);g.b('sling_loop_a','steel',[21,22],Y(-1.75,-1.5),0.25);g.b('sling_loop_b','steel',[21.5,22],Y(-1.75,-0.9),0.25);
 g.b('mag_catch_pin','steel',[15.5,16.0],Y(-2.0,-1.5),[1.0,1.3]);g.b('selector_pad','poly',[10.4,10.9],Y(-1.3,-0.9),[1.4,1.7]);
 g.b('sling_loop_rear','steel',[8.7,9.3],Y(-0.5,0.5),[-1.3,-1.1]);
 g.save({muzzle:[31.6,B,8],eject:[16,y(0.4),9.05],optic:[18,y(1.55),8],muzzleAttach:[31.6,B,8],underbarrel:[24,y(-1.35),8],magazine:[15,y(-5.7),8]});
})();

// ============ Remington 870 ============ 20" barrel, ~1.02 m = 32.5 u
(()=>{const {B,Y,y}=mk(7.0);const g=G('r870');g.flat=new Set(['wood','blued']);
 const GR=(seed)=>[['grain','sn',seed,14,8,-20],['grain','sn',seed+3,8,6,12]];
 g.b('recoil_pad','rubber',[0,0.8],Y(-5.0,-1.5),0.65);
 g.d('stock_butt','wood',[0.8,2.0],Y(-5.0,-1.45),0.65,GR(3));
 // comb line drops toward the butt, belly rises to the wrist (rotationZ > 0 about the front pivot drops the rear end)
 g.d('stock_comb','wood',[0.8,8.6],Y(-2.0,-0.7),0.6,GR(5),{rot:['z',6,[8.6,y(-0.7),8]]});
 g.d('stock_belly','wood',[0.8,8.4],Y(-2.8,-1.8),0.55,GR(8),{rot:['z',17,[8.4,y(-1.8),8]]});
 g.d('stock_wrist','wood',[8.4,10.2],Y(-2.0,-0.45),0.55,GR(11));
 // v0.600 fix: the real stock is solid; comb (6 deg) and belly (17 deg) diverge toward the butt and left a see-through triangle (x 2..7.3,
 // ~1.1 u tall at the butt). The web sits between them at the mean angle, pivoted on the apex where the two meet, a hair inside both sides.
 // Unsnapped (z 0.47, just inside the 0.5 comb) so it is not coplanar with comb/belly and fixZ does not push the wrist (the grip anchor) out.
 g._ns=true;try{g.d('stock_web','wood',[1.0,7.5],Y(-2.75,-1.5),0.47,GR(14),{rot:['z',11.5,[7.3,y(-2.15),8]]});}finally{g._ns=false;}
 g.b('sling_stud','steel',[1.6,2.0],Y(-5.1,-4.7),0.15);
 // v0.600 fix: the receiver is one blued slab (it was gunmetal with pins, roll marks, a mid band and milled step lines that the
 // 2 px/u detail atlas turned into a dark/grey checker at the hip). Kept: the rear face, a light top edge, the bottom seam, the front
 // joint, the ejection port with its bolt (right side) and the two trigger-plate pins.
 g.d('receiver','blued',[10.2,16.2],Y(-1.3,0.4),0.55,[['r','west',[-0.2,0.2],Y(-0.8,0.1),C.dk],
  ['r','sn',[10.2,16.2],Y(0.3,0.4),[255,255,255,28]],['r','sn',[10.2,16.2],Y(-1.3,-1.2),C.seam],['r','sn',[15.6,15.8],Y(-1.3,0.4),C.seam],
  ['r','south',[11.6,14.4],Y(-0.55,0.0),PORT],['r','south',[12.4,13.6],Y(-0.4,-0.2),BOLT],['r','sn',[11.5,11.75],Y(-1.15,-1.0),[150,152,156,255]],['r','sn',[13.0,13.25],Y(-1.15,-1.0),[150,152,156,255]]]);
 g.b('receiver_top','blued',[10.6,15.8],Y(0.4,0.5),0.25);
 // art pass: a real rear reference, a 0.27 u wide notch between two thin ears (bead sits in it at ADS), receiver-top groove look
 g.bf('rear_sight','blued',[14.7,15.9],Y(0.5,0.65),0.3);
 g.bf('rear_sight_ear_l','blued',[14.9,15.9],Y(0.65,1.3),[-0.28,-0.14]);
 g.bf('rear_sight_ear_r','blued',[14.9,15.9],Y(0.65,1.3),[0.14,0.28]);
 g.b('loading_port','black',[11.8,14.8],Y(-1.35,-1.25),0.35);
 g.b('safety_button','steel',[11.4,12.2],Y(0.1,0.5),[-0.2,0.2]);
 g.b('trigger_plate','black',[10.8,13.4],Y(-1.7,-1.3),0.35);
 g.b('guard_bottom','black',[11,14.2],Y(-2.3,-2.05),0.3);
 g.b('guard_rear','black',[11,11.3],Y(-2.3,-1.5),0.3);
 g.b('guard_front','black',[13.9,14.2],Y(-2.3,-1.5),0.3);
 g.b('trigger','steel',[12.3,12.55],Y(-2.0,-1.3),0.15);
 g.b('bolt_release','steel',[13.4,14.3],Y(-1.45,-1.15),[0.55,0.8]);
 g.b('shell_lifter','steel',[11.8,13.4],Y(-1.45,-1.3),0.3);
 // Visual pass: the shell the view model pushes into the loading port (viewmodel.json part 'shell'). At rest it sits fully
 // inside the receiver (invisible in every view); the shell-insert clip brings it up from below the port.
 g.b('shell_load','orange',[12.75,14.5],Y(-1.0,-0.5),0.25);
 g.b('shell_load_head','brass',[12.25,12.75],Y(-1.0,-0.5),0.25);
 g.b('receiver_step','blued',[10.4,15.8],Y(0.4,0.65),0.35);
 g.b('action_bar_r','steel',[16.2,20.8],Y(-0.7,-0.4),[0.3,0.5]);
 g.b('action_bar_l','steel',[16.2,20.8],Y(-0.7,-0.4),[-0.5,-0.3]);
 g.r('barrel','blued',[16.2,32.5],B,0.3);
 g.b('barrel_rib','blued',[16.5,32],Y(0.25,0.5),0.25);
 g.r('mag_tube','blued',[16.2,30],y(-0.85),0.27);
 g.b('mag_cap','steel',[30,30.7],Y(-1.3,-0.4),0.35);
 g.d('forend','wood',[17.4,24.2],Y(-1.7,-0.1),0.7,[
  ['grid','sn',[18.0,23.6],Y(-1.5,-0.3),1.0,3,0.4,3,[25,12,4,150]],['grain','sn',21,6,3,-14],['r','sn',[17.4,24.2],Y(-1.7,-1.6),C.seam]]);
 for(let i=0;i<6;i++){g.b('forend_ridge_r'+i,'wood',[18.0+i*1.0,18.5+i*1.0],Y(-1.5,-0.3),[0.7,0.95]);g.b('forend_ridge_l'+i,'wood',[18.0+i*1.0,18.5+i*1.0],Y(-1.5,-0.3),[-0.95,-0.7]);}
 g.b('forend_cap_r','steel',[17.1,17.5],Y(-1.8,0.0),0.75);
 g.b('forend_cap_f','steel',[24.0,24.4],Y(-1.75,-0.05),0.72);
 g.b('barrel_band','steel',[29.3,29.8],Y(-0.4,0.4),0.45);
 g.b('swivel_front','steel',[29.4,29.8],Y(-1.2,-0.4),0.15);
 g.bf('front_bead','chrome',[31.9,32.3],Y(0.2,1.05),0.12);
 g.b('muzzle_ring','steel',[31.9,32.5],Y(-0.35,0.35),0.4);
 g.save({muzzle:[32.5,B,8],eject:[13,y(0.0),8.55],optic:[13,y(0.5),8],muzzleAttach:[32.5,B,8],underbarrel:[21,y(-1.7),8],magazine:[13,y(-1.3),8]});
})();

// ============ SPAS-12 ============ 1041 mm = 33.3 u, extended folding stock
(()=>{const {B,Y,y}=mk(7.6);const g=G('spas12');
 g.b('butt_plate','rubber',[0,0.9],Y(-3.7,-0.9),0.9);
 // stock arm: stepped slope from receiver rear down to the butt plate
 g.b('stock_tube_top_r','blued',[3.6,8.9],Y(-0.8,-0.1),[0.2,0.6]);
 g.b('stock_tube_top_l','blued',[3.6,8.9],Y(-0.8,-0.1),[-0.6,-0.2]);
 g.b('stock_tube_low_r','blued',[0.9,6.2],Y(-1.95,-1.0),[0.2,0.6]);
 g.b('stock_tube_low_l','blued',[0.9,6.2],Y(-1.95,-1.0),[-0.6,-0.2]);
 g.b('stock_brace_r','blued',[0.9,3.6],Y(-1.35,-0.8),[0.2,0.6]);
 g.b('stock_brace_l','blued',[0.9,3.6],Y(-1.35,-0.8),[-0.6,-0.2]);
 g.b('stock_cross','blued',[6.1,6.6],Y(-1.2,-0.3),0.6);
 g.b('arm_hook_post','blued',[0.2,0.8],Y(-4.0,-3.4),0.3);
 g.b('arm_hook','blued',[0.2,3.6],Y(-4.0,-3.7),0.3);
 g.b('arm_hook_tip','blued',[3.1,3.6],Y(-4.0,-3.4),0.3);
 g.b('stock_hinge','blued',[8.2,9.0],Y(-0.9,0.4),0.8);
 g.d('receiver','poly',[8.9,15.3],Y(-0.9,0.55),0.8,[
  ['r','sn',[11.6,14.4],Y(-0.35,0.2),PORT],['r','sn',[12.4,13.6],Y(-0.2,0.0),BOLT],['r','sn',[12.0,12.5],Y(-0.2,0.0),C.brass],
  ['r','sn',[8.9,15.3],Y(0.35,0.45),C.seam],['r','sn',[14.6,14.9],Y(-0.9,0.35),C.seam]]);
 g.b('receiver_top','poly',[9.4,15,],Y(0.55,0.7),0.4);
 // Visual pass: shell for the view-model shell insert, hidden inside the receiver at rest (see r870).
 g.b('shell_load','orange',[10.75,12.5],Y(-0.6,-0.1),0.25);
 g.b('shell_load_head','brass',[10.25,10.75],Y(-0.6,-0.1),0.25);
 g.b('rear_sight','poly',[14.0,14.7],Y(0.5,1.1),0.25);
 g.b('safety_cross','steel',[10.4,11.0],Y(0.2,0.5),[-0.9,0.9]);
 g.b('bolt_release_btn','steel',[13.2,14.2],Y(-0.95,-0.7),[0.8,1.05]);
 g.b('receiver_step','poly',[9.4,14.6],Y(0.55,0.8),0.55);
 g.b('action_release','steel',[13.3,13.9],Y(-1.15,-0.8),0.25);
 g.d('forend','poly',[15.3,25.6],Y(-1.9,0.3),0.85,[['grid','sn',[17.8,25.0],Y(-1.6,-0.1),0.9,3,0.35,3,C.seam],['r','sn',[15.3,25.6],Y(-1.9,-1.8),C.seam]]);
 g.b('forend_front','poly',[25.6,26.5],Y(-1.6,0.1),0.75);
 for(let i=0;i<8;i++){g.b('forend_ridge_r'+i,'rubber',[17.5+i*1.0,18+i*1.0],Y(-1.7,-0.1),[0.85,1.05]);g.b('forend_ridge_l'+i,'rubber',[17.5+i*1.0,18+i*1.0],Y(-1.7,-0.1),[-1.05,-0.85]);}
 g.b('pistol_grip','rubber',[8.6,10.8],Y(-4.4,-0.8),0.65,['z',-22,[9.7,y(-0.8),8]]);
 g.b('trigger_guard','poly',[9.9,12.8],Y(-2.2,-1.95),0.3);
 g.b('trigger_guard_front','poly',[12.5,12.8],Y(-2.2,-0.9),0.3);
 g.b('trigger','steel',[10.6,10.85],Y(-1.95,-0.9),0.15);
 g.r('barrel','blued',[26.5,33.3],B,0.3);
 g.b('muzzle_ring','steel',[32.8,33.3],Y(-0.38,0.38),0.38);
 g.r('mag_tube','blued',[26.5,31.4],y(-0.78),0.27);
 g.b('mag_cap','steel',[31.4,32.0],Y(-1.2,-0.4),0.35);
 g.d('shield','gm',[18.0,25.4],Y(0.3,0.85),0.6,[
  ['grid','sn',[18.5,25.0],Y(0.45,0.75),0.9,0.3,0.45,0.2,C.hole],
  ['grid','up',[18.5,25.0],[-0.4,0.4],0.9,0.5,0.45,0.25,C.hole],
  ['grid','up',[18.95,24.5],[-0.15,0.15],0.9,0.5,0.45,0.25,C.hole]],{k:3});
 g.b('shield_rail','poly',[18.0,25.4],Y(0.1,0.3),0.4);
 g.b('shield_end','blued',[25.4,25.9],Y(-0.2,0.85),0.5);
 g.b('front_sight','blued',[28.3,28.8],Y(0.3,1.3),0.15);
 g.b('swivel','steel',[30.9,31.3],Y(-1.2,-0.4),0.15);
 g.save({muzzle:[33.3,B,8],eject:[12,y(0.0),8.8],optic:[12,y(0.7),8],muzzleAttach:[33.3,B,8],underbarrel:[21,y(-1.9),8],magazine:[11,y(-0.9),8]});
})();

// ============ M40A3 ============ 1124 mm = 36 u, McMillan A4-style stock, 3-12x scope ~0.36 m
(()=>{const {B,Y,y}=mk(4.6);const g=G('m40a3');
 const fleck=[['noise','sn',11,0.24,16],['noise','sn',13,0.1,-12]];const topw=(s)=>['noise','up',s,0.2,12];
 g.b('butt_pad','rubber',[0,1.0],Y(-3.2,1.3),0.9);
 g.d('stock_rear','olive',[1.0,5],Y(-2.7,0.8),0.9,[...fleck,['r','sn',[2.4,2.8],Y(-1,0),C.dk]]);
 g.d('stock_rear_belly','olive',[1.0,6.5],Y(-2.4,-1.4),0.85,fleck,{rot:['z',8,[6.5,y(-1.4),8]]}); // McMillan A4 drop: lower toe
 g.d('stock_cheek','olive',[1.5,6.5],Y(0.6,1.5),0.5,[['sh','sn',[1.5,6.5],Y(0.85,1.5),3],['r','sn',[1.5,6.5],Y(0.6,0.85),C.seam],topw(17)]); // lighter adjustable cheek piece + dark seam under it
 g.d('stock_mid','olive',[5,13.5],Y(-1.9,0.3),0.85,[...fleck,topw(19)]);
 // v0.600 fix: a McMillan A4 grip (about 50 mm front to back, steeper), not a 3 u wide paddle
 g.b('pistol_grip','olive',[9.25,10.75],Y(-3.75,-0.2),0.75,['z',-18,[10.0,y(-0.2),8]]);
 g.b('grip_palm_swell','olive',[9.5,10.5],Y(-3.0,-1.0),0.85,['z',-18,[10.0,y(-0.2),8]]);
 g.d('forend','olive',[13.5,27.5],Y(-1.7,-0.1),0.85,[...fleck,topw(23),['r','sn',[17,21],Y(-1.2,-1.0),C.seam]]);
 g.b('forend_taper','olive',[27.5,31],Y(-1.3,-0.2),0.65);
 g.ribs('forend_rail','rail',[16,26],Y(-2.2,-1.7),0.5,1.0,0.5,0.25);
 g.b('forend_pad','rubber',[13.5,27.5],Y(-1.85,-1.7),0.8);
 g.b('swivel_stud','steel',[22.5,23],Y(-2.4,-1.8),0.15);
 g.b('floorplate','steel',[15,19.5],Y(-1.9,-1.7),0.6);
 g.b('mag_box','park',[15.2,19.3],Y(-1.8,-0.9),0.55);
 g.b('trigger_guard','steel',[12.5,16],Y(-1.9,-1.65),0.35);
 g.b('trigger_guard_rear','steel',[12.5,12.8],Y(-1.9,-0.9),0.35);
 g.b('trigger','steel',[14,14.3],Y(-1.65,-0.9),0.15);
 g.d('receiver','park',[13,22.5],Y(-0.9,0.65),0.65,[
  ['r','sn',[16,21],Y(-0.15,0.4),PORT],['r','sn',[16.8,20],Y(0.0,0.2),BOLT],['r','south',[19,19.6],Y(-0.8,-0.5),C.lt],['r','sn',[22,22.3],Y(-0.9,0.65),C.seam],['r','sn',[13.4,15.2],Y(-0.8,-0.6),C.seam]]);
 g.b('receiver_bridge','park',[15,16.5],Y(0.65,1.0),0.45);
 g.b('bolt_body','steel',[10.5,13],Y(-0.4,0.3),0.35);
g.d('bolt_shroud','blued',[9,10.5],Y(-0.4,0.35),0.4,[['r','west',[-0.3,0.3],Y(-0.15,0.1),C.dk],['r','west',[-0.12,0.12],Y(0.05,0.3),C.red],['r','sn',[9.4,9.7],Y(-0.4,0.35),C.seam],['r','sn',[10.0,10.3],Y(-0.4,0.35),C.seam]],{nograime:true});
 g.b('bolt_stem','steel',[17,17.7],Y(0.0,0.25),[0.6,2.3]);
 g.d('bolt_knob','park',[16.6,18],Y(-0.25,0.5),[2.2,3.0],[['grid','south',[16.8,17.8],Y(-0.1,0.4),0.4,0.4,0.2,0.4,C.dk]]);
 g.b('safety','steel',[10.4,11.4],Y(0.3,0.6),[-0.2,0.2]);
 g.r('barrel','blued',[22.5,36],B,0.38);
 g.r('barrel_heavy','blued',[22.5,31],B,0.48);
 g.b('muzzle_crown','steel',[35.3,36],Y(-0.46,0.46),0.46);
 const sy=1.9;
 g.b('ring_rear','steel',[14.3,15.2],Y(0.65,sy),0.45);
 g.b('ring_front','steel',[20.6,21.5],Y(0.65,sy),0.45);
 g.r('scope_tube','black',[11.5,23],y(sy),0.5);
 g.r('scope_ocular','black',[9.3,11.5],y(sy),0.7);
 g.r('scope_ocular_cap','rubber',[8.8,9.3],y(sy),0.78);
 g.r('scope_objective','black',[23,26.5],y(sy),0.95);
 g.d('scope_lens','glass',[26.5,26.9],Y(sy-0.85,sy+0.85),0.85,[['r','east',[-0.8,0.8],Y(sy-0.8,sy+0.8),[110,160,210,255]],['r','east',[-0.6,-0.2],Y(sy+0.2,sy+0.7),C.glint],['r','east',[0,0.3],Y(sy-0.2,sy+0.1),C.glint]]);
 g.d('scope_ocular_lens','glass',[8.62,8.82],Y(sy-0.55,sy+0.55),0.55,[['r','west',[-0.5,0.5],Y(sy-0.5,sy+0.5),[30,58,74,255]],['r','west',[-0.4,-0.15],Y(sy+0.15,sy+0.4),[120,150,170,255]]],{k:2});
 g.d('scope_turret_top','black',[16.8,18],Y(sy+0.45,sy+0.95),0.4,[['grid','sn',[17,17.8],Y(sy+0.5,sy+0.9),0.4,0.4,0.2,0.4,C.tick]]);
 g.d('scope_turret_side','black',[16.8,18],Y(sy-0.3,sy+0.3),[0.45,0.95],[['grid','south',[17,17.8],Y(sy-0.2,sy+0.2),0.4,0.4,0.2,0.4,C.tick]]);
 lensOnly(g,'scope_lens','east','black');lensOnly(g,'scope_ocular_lens','west','black');
 g.b('scope_power_ring','knurl',[12.6,13.4],Y(sy-0.58,sy+0.58),0.58);
 g.b('scope_band_front','knurl',[21.8,22.4],Y(sy-0.58,sy+0.58),0.58);
 g.b('scope_turret_cap','knurl',[17.0,17.8],Y(sy+0.95,sy+1.15),0.3);
 ocularRing(g,8.34,8.86,B+sy,0.5,0.5,0.2);
 g.b('scope_ocular_ring','knurl',[10.2,10.7],Y(sy-0.78,sy+0.78),0.78);
 g.save({muzzle:[36,B,8],eject:[18.5,y(0.1),8.7],optic:[18,y(0.65),8],muzzleAttach:[36,B,8],underbarrel:[22,y(-2.0),8],magazine:[17.3,y(-1.9),8]});
})();

// ============ Barrett M82A1 ============ 1448 mm = 46.3 u
(()=>{const {B,Y,y}=mk(6.8);const g=G('barrett');g.flat=new Set(['park']);
 g.d('butt_pad','rubber',[0,0.7],Y(-3.4,0.9),1.0,[['grid','sn',[0.1,0.6],Y(-3.2,0.7),1,0.4,0.5,0.2,C.dk]]);
 g.b('stock_tube','poly',[0.7,5.3],Y(-3.4,-2.9),0.5);
 g.b('stock_lower_strut','poly',[4.8,5.3],Y(-2.9,-0.9),0.5);
 g.b('stock_rear_cheek','poly',[1.5,5],Y(0.9,1.1),0.5);
 g.b('monopod_post','steel',[2,2.5],Y(-4.5,-2.9),0.25);
 g.b('monopod_foot','rubber',[1.6,2.9],Y(-5.0,-4.5),0.35);
 g.d('lower_receiver','park',[5.3,22.5],Y(-2.5,-0.9),1.1,[
  ['r','sn',[5.3,22.5],Y(-1.0,-0.9),C.seam],['r','sn',[12.6,12.9],Y(-2.5,-0.9),C.seam],['sh','sn',[5.3,22.5],Y(-2.5,-1.0),-10],
  ['r','sn',[7,7.5],Y(-1.9,-1.4),C.dk],['r','sn',[17,17.5],Y(-1.9,-1.4),C.dk],['r','sn',[20,20.5],Y(-1.9,-1.4),C.dk],['r','sn',[7,7.5],Y(-2.4,-2.3),C.seam]]);
 g.b('pistol_grip','rubber',[8.8,10.8],Y(-6.4,-2.2),0.6,['z',-15,[9.8,y(-2.2),8]]);
 g.b('trigger_guard','poly',[11,14.5],Y(-3.2,-2.9),0.35);
 g.b('trigger_guard_front','poly',[14.2,14.5],Y(-3.2,-2.4),0.35);
 g.b('trigger','steel',[11.9,12.2],Y(-2.9,-2.4),0.2);
 g.b('mag_well','park',[13,18.3],Y(-3.1,-2.4),1.2);
 g.d('mag','park',[13.3,18],Y(-6.2,-2.8),1.05,[['grid','sn',[13.6,17.7],Y(-5.9,-3.1),1.4,1.3,1.1,0.3,C.seam],['r','sn',[13.4,17.9],Y(-6.2,-6.05),C.seam]]);
 g.b('mag_base','poly',[13,18.3],Y(-6.5,-6.2),1.2);
 g.d('upper_receiver','park',[0.7,22.5],Y(-0.9,0.9),1.2,[
  ['r','sn',[9,14],Y(-0.4,0.5),PORT],['r','sn',[9.8,13.2],Y(-0.1,0.2),BOLT],['r','sn',[9,14],Y(0.5,0.6),[255,255,255,50]],['r','sn',[3.0,3.3],Y(-0.9,0.9),C.seam],['r','sn',[20.5,20.8],Y(-0.9,0.9),C.seam],
  ['r','sn',[1.5,2.0],Y(-0.3,0.2),C.dk],['r','sn',[0.7,22.5],Y(0.8,0.9),C.seam],['r','sn',[6.4,6.65],Y(-0.9,0.9),C.seam],['r','sn',[16.0,16.25],Y(-0.9,0.9),C.seam]]);
 g.b('upper_rear_cap','poly',[0,0.7],Y(0.9,1.1),0.9);
 for(let i=0;i<3;i++){const x=[6,11.5,19][i];g.b('receiver_pin_r'+i,'steel',[x,x+0.5],Y(-0.4,0.1),[1.2,1.45]);g.b('receiver_pin_l'+i,'steel',[x,x+0.5],Y(-0.4,0.1),[-1.45,-1.2]);}
 g.b('recoil_buffer','steel',[0.7,1.2],Y(-0.6,0.6),0.8);
 g.b('charging_handle','steel',[12.5,15],Y(0.2,0.5),[1.2,2.2]);
 g.b('charging_knob','poly',[13.3,14.8],Y(0.1,0.6),[2.1,2.6]);
 g.b('safety','steel',[3,4],Y(-0.5,-0.2),[1.2,1.5]);
 g.ribs('top_rail','rail',[7,27],Y(0.9,1.5),0.5,1.0,0.5,0.3);
 // forward shroud (ventilated receiver extension) + barrel
 g.r('shroud_core','gm',[22.5,29.9],B,1.0);
 for(let i=0;i<5;i++){const x=23+i*1.35;g.r('shroud_flute'+i,'park',[x,x+0.7],B,1.08);}
 g.r('shroud_front_ring','steel',[29.5,30.0],B,1.1);
 g.r('barrel','blued',[30,43],B,0.42);
 g.r('brake_core','steel',[42.2,46.3],B,0.45);
 g.d('brake_chamber1','steel',[42.3,43.5],Y(-1.0,1.0),1.0,[['r','sn',[42.5,43.3],Y(-0.5,0.5),C.hole]],{k:2});
 g.b('brake_baffle','steel',[44.0,44.5],Y(-1.0,1.0),1.0);
 g.d('brake_chamber2','steel',[45.0,46.3],Y(-1.0,1.0),1.0,[['r','sn',[45.2,46.1],Y(-0.5,0.5),C.hole]],{k:2});
 g.b('brake_side_r','steel',[43.5,45.0],Y(-1.0,1.0),[0.75,1.0]);g.b('brake_side_l','steel',[43.5,45.0],Y(-1.0,1.0),[-1.0,-0.75]);
 g.d('brake_top_fin','steel',[42.5,46],Y(1.0,1.25),0.4,[['r','up',[43.5,44.0],[-0.5,0.5],C.dk],['r','up',[44.5,45.0],[-0.5,0.5],C.dk]]);
 // carry handle hoop under the forward receiver
 g.b('handle_post_rear','steel',[20.8,21.2],Y(-2.6,-0.9),0.2);
 g.b('handle_post_front','steel',[24.5,24.9],Y(-2.6,-0.9),0.2);
 g.b('handle_bar','rubber',[20.8,24.9],Y(-2.9,-2.6),0.4);
 // folded bipod along underside
 g.b('bipod_pivot','steel',[26.0,27.2],Y(-1.6,-0.9),[-1.5,1.5]);
 g.mirror('bipod_leg','park',[18.5,26.5],Y(-1.6,-1.2),[1.1,1.5]);
 g.mirror('bipod_foot','rubber',[17.8,18.6],Y(-1.8,-1.0),[1.0,1.6]);
 // scope (axis ~2.7 above bore)
 const sy=2.7;
 g.b('ring_rear','black',[11.5,12.2],Y(1.3,sy),0.5);
 g.b('ring_front','black',[16.2,16.9],Y(1.3,sy),0.5);
 g.r('scope_tube','black',[10.3,18.5],y(sy),0.62);
 g.r('scope_ocular','black',[9.4,10.3],y(sy),0.78);
 g.r('scope_ocular_cap','rubber',[9.0,9.4],y(sy),0.85);
 g.r('scope_objective','black',[18.5,20.4],y(sy),1.0);
 g.d('scope_lens','glass',[20.4,20.8],Y(sy-0.9,sy+0.9),0.9,[['r','east',[-0.85,0.85],Y(sy-0.85,sy+0.85),[110,160,210,255]],['r','east',[-0.6,-0.2],Y(sy+0.25,sy+0.75),C.glint],['r','east',[0,0.3],Y(sy-0.2,sy+0.1),C.glint]]);
 g.d('scope_ocular_lens','glass',[8.82,9.0],Y(sy-0.6,sy+0.6),0.6,[['r','west',[-0.55,0.55],Y(sy-0.55,sy+0.55),[30,58,74,255]],['r','west',[-0.45,-0.2],Y(sy+0.2,sy+0.45),[120,150,170,255]]],{k:2});
 ocularRing(g,8.45,9.0,B+sy,0.55,0.55,0.2);
 g.d('scope_turret','black',[14,15],Y(sy+0.5,sy+1.0),0.4,[['grid','sn',[14.1,14.9],Y(sy+0.55,sy+0.95),0.4,0.4,0.2,0.4,C.tick]]);
 g.b('scope_turret_side','black',[14,15],Y(sy-0.3,sy+0.3),[0.55,1.15]);
 lensOnly(g,'scope_lens','east','black');lensOnly(g,'scope_ocular_lens','west','black');
 g.b('scope_band','knurl',[12.6,13.2],Y(sy-0.68,sy+0.68),0.68);
 g.save({muzzle:[46.3,B,8],eject:[12,y(0.3),9.2],optic:[13,y(1.3),8],muzzleAttach:[46.3,B,8],underbarrel:[27,y(-1.7),8],magazine:[15.6,y(-6.5),8]});
})();

// ============ M249 ============ 1040 mm = 33 u
(()=>{const {B,Y,y}=mk(6.8);const g=G('m249');
 g.b('butt_pad','rubber',[0,0.7],Y(-5.3,-1.2),1.0);
 g.d('stock_top','poly',[0.7,4.2],Y(-5.2,-1.3),0.95,[['r','sn',[2.0,3.5],Y(-3.4,-2.9),C.dk]]);
 g.b('stock_belly','poly',[3.8,6.6],Y(-4.2,-3.4),0.85,['z',20,[6.6,y(-3.4),8]]);
 g.b('stock_bottom','poly',[4.2,6.4],Y(-4.3,-1.9),0.85);
 g.b('stock_rear_web','poly',[6.4,7.8],Y(-3.2,-1.2),0.8);
 g.b('stock_front_web','poly',[7.0,7.7],Y(-3.0,-1.0),0.8);
 g.b('stock_cheek','poly',[0.7,4.2],Y(-1.3,-1.0),0.5);
 g.d('receiver','park',[7.6,17.7],Y(-2.8,0.5),1.2,[
  ['r','sn',[12,15.5],Y(-1.1,-0.1),PORT],['r','sn',[12.6,14.8],Y(-0.7,-0.45),BOLT],['r','sn',[12,15.5],Y(-0.1,0.0),[255,255,255,50]],
  ['r','sn',[9.4,9.9],Y(-2.8,0.5),C.seam],['r','sn',[15.9,16.4],Y(-2.8,0.5),C.seam],['r','sn',[8.2,9.0],Y(-1.9,-1.4),C.dk],['r','sn',[7.6,17.7],Y(-2.8,-2.7),C.seam]]);
 g.b('receiver_rear','park',[7.6,8.8],Y(0.5,1.0),0.5);
 g.d('feed_cover','olive',[12.6,17.7],Y(0.5,1.0),0.95,[
  ['r','sn',[13.4,13.7],Y(0.5,1.0),C.seam],['r','sn',[16.2,16.5],Y(0.5,1.0),C.seam],['r','up',[14.5,15.5],[-0.8,0.8],C.seam],['r','up',[16.3,17.5],[-0.65,-0.35],C.lt],['r','up',[16.3,17.5],[0.35,0.65],C.lt]]);
 g.b('feed_cover_latch','steel',[17.7,18.4],Y(0.3,0.9),0.45);
 g.ribs('top_rail','rail',[12.5,16.5],Y(1.0,1.5),0.5,1.0,0.5,0.25);
 // Visual pass: real M249 leaf sight, tall enough to clear the top rail, with a 0.5 u notch on the sight line (y = B + 1.95; gen-b snaps to a 0.25 u grid).
 g.bf('rear_sight','park',[10,12],[7.25,8.0],0.22);
 g.bf('rear_sight_leaf_l','park',[10.5,11.25],Y(1.2,1.95),[-0.45,-0.37]); // art pass: thin 0.15 u leaves, 0.54 u notch
 g.bf('rear_sight_leaf_r','park',[10.5,11.25],Y(1.2,1.95),[0.37,0.45]);
 g.bf('rear_sight_notch','park',[10.5,11.25],Y(1.2,1.45),[-0.45,0.45]);
 g.b('feed_tray','steel',[13,17.7],Y(-0.9,-0.6),[-1.0,1.4]);
 g.b('charging_handle','steel',[12,15],Y(-0.3,0.0),[1.2,2.2]);
 g.b('charging_knob','poly',[12.8,14.2],Y(-0.4,0.1),[2.1,2.6]);
 g.b('pistol_grip','rubber',[9.4,12.3],Y(-6.5,-2.7),0.75,['z',-17,[11,y(-2.7),8]]);
 g.b('trigger_guard','poly',[12.4,15.6],Y(-3.6,-3.3),0.4);
 g.b('trigger_guard_rear','poly',[12.4,12.8],Y(-3.6,-2.7),0.4);
 g.b('trigger','steel',[13.5,13.8],Y(-3.3,-2.7),0.2);
 g.d('ammo_box','olive',[17.6,22.6],Y(-3.4,0.0),1.3,[
  ['grid','sn',[17.8,22.4],Y(-3.2,-0.2),2,1,0.5,0.5,[0,0,0,40]],['grid','sn',[17.8,22.4],Y(-3.2,-0.2),1,2,0.4,1,[0,0,0,28]],
  ['r','sn',[19.5,20.4],Y(-3.4,0.0),[70,60,40,255]],['r','sn',[19.3,20.6],Y(-1.8,-1.4),C.lt],['r','sn',[17.6,22.6],Y(-3.4,-3.2),C.seam]],{faces:['east','west']});
 g.b('box_collar','park',[17.4,23.0],Y(0.0,0.5),1.0);
 g.b('ammo_box_lid','olive',[17.4,22.8],Y(-0.1,0.0),1.35);
 g.b('ammo_strap','leather',[19.4,20.6],Y(-3.45,0.15),1.36);
 g.b('ammo_buckle','steel',[19.6,20.4],Y(-1.9,-1.4),[1.36,1.55]);
 g.b('ammo_buckle_l','steel',[19.6,20.4],Y(-1.9,-1.4),[-1.55,-1.36]);
 g.d('belt','brass',[16.8,20.8],Y(-1.3,-0.4),[1.3,1.7],[
  ['grid','south',[16.9,20.7],Y(-1.25,-0.45),1.0,0.8,0.8,0.7,[210,170,70,255]],['grid','south',[16.9,20.7],Y(-1.25,-0.45),1.0,0.8,0.2,0.7,C.dk]],{noedge:true,k:2});
 for(let i=0;i<5;i++)g.b('belt_link'+i,'brass',[16.9+i*0.75,17.4+i*0.75],Y(-1.3+i*0.2,-0.8+i*0.2),[1.3,1.75]);
 g.b('belt_feed','steel',[17.7,18.4],Y(-0.2,0.3),[1.0,1.7]);
 g.d('handguard','poly',[23.0,26.3],Y(-0.7,0.6),0.8,[['grid','sn',[23.4,26],Y(-0.4,0.4),0.9,0.55,0.4,0.3,C.hole]],{k:2});
 g.b('handguard_shield','poly',[23.0,26.3],Y(0.6,0.9),0.6);
 g.b('gas_tube','steel',[23.5,28.5],Y(-0.9,-0.55),0.3);
 g.d('gas_regulator','knurl',[26.0,27.2],Y(-1.0,-0.45),0.4,[['grid','sn',[26.1,27.1],Y(-0.9,-0.55),0.4,1,0.2,0.3,C.dk]]);
 g.r('barrel','blued',[26,33],B,0.28);
 g.r('flash_hider','park',[31.8,33],B,0.42);
 g.b('front_sight_post','park',[26.2,26.9],Y(0.3,1.9),0.2);
 // The carry handle sits on the LEFT of the barrel (as on the real gun), so it no longer blocks the iron sight line.
 g.bf('carry_handle_post_rear','steel',[17.5,17.8],Y(0.95,2.0),[-1.05,-0.87]);
 g.b('carry_handle_bar','rubber',[17.5,20.8],Y(2.0,2.3),[-1.25,-0.65]);
 g.bf('carry_handle_post_front','steel',[20.5,20.8],Y(0.4,2.1),[-1.05,-0.87]);
 g.b('swivel','steel',[25.2,25.7],Y(-1.2,-0.7),0.15);
 g.b('bipod_pivot','steel',[25.5,26.8],Y(-1.0,-0.4),[-1.75,1.75]);
 g.mirror('bipod_leg','park',[19.8,26.0],Y(-1.4,-1.05),[1.35,1.75]);
 g.mirror('bipod_foot','rubber',[19.2,19.9],Y(-1.55,-0.95),[1.3,1.8]);
 g.save({muzzle:[33,B,8],eject:[13.5,y(-0.2),6.8],optic:[14.5,y(1.3),8],muzzleAttach:[33,B,8],underbarrel:[24.5,y(-0.9),8],magazine:[20,y(-3.4),8]});
})();

// ============ RPG-7 ============ launcher 950 mm = 30.4 u; PG-7V bulb 85 mm = 2.7 u vs 1.5 u tube; full round 950 mm (pg7.js)
(()=>{const {B,Y,y}=mk(5.0);const g=G('rpg7');
 g.r('venturi_1','blued',[0,1.6],B,1.6);
 g.r('venturi_2','blued',[1.6,3.4],B,1.25);
 g.r('venturi_3','blued',[3.4,5.5],B,0.95);
 g.r('venturi_lip','steel',[0,0.3],B,1.7);
 g.r('venturi_ring','steel',[1.5,1.8],B,1.3);
 g.r('venturi_ring2','steel',[3.3,3.6],B,1.05);
 g.r('tube_rear','blued',[5.5,6.4],B,0.8);
 g.d('heat_guard','wood',[6.4,19.9],Y(-0.95,0.95),1.1,[['grain','sn',3,16,9,-26],['grain','sn',8,10,6,18],['grain','up',4,10,8,-24],['r','sn',[6.4,19.9],Y(-0.95,-0.85),C.seam]]);
 g.d('heat_guard_cap_top','wood',[6.4,19.9],Y(0.95,1.2),0.7,[['grain','up',5,6,8,-24]]);
 g.b('heat_guard_cap_bottom','wood',[6.4,19.9],Y(-1.2,-0.95),0.7);
 g.b('heat_guard_ring_f','steel',[19.5,20.1],Y(-1.25,1.25),1.25);
 g.b('heat_guard_ring_r','steel',[6.0,6.6],Y(-1.25,1.25),1.25);
 g.b('hammer_housing','blued',[20.1,24.3],Y(-0.9,1.2),0.9);
 g.r('tube_front','blued',[24.3,30],B,0.85);
 g.r('muzzle_flare','blued',[29.8,30.4],B,1.0);
 g.r('muzzle_lip','steel',[30.2,30.5],B,1.05);
 g.d('grip_front','wood',[20.4,22.5],Y(-4.4,-1.0),0.55,[['grain','sn',2,6,3,-22],['vgrain','sn',6,5,3,16]]);
 g.b('grip_front_cap','steel',[20.2,22.7],Y(-4.7,-4.4),0.65);
 g.b('grip_rear','wood',[24.6,26.8],Y(-4.2,-1.0),0.55,['z',-12,[25.7,y(-1.0),8]]);
 g.b('grip_rear_cap','steel',[24.6,26.7],Y(-4.5,-4.2),0.65,['z',-12,[25.7,y(-1.0),8]]);
 g.b('trigger_housing','blued',[23.8,27.4],Y(-1.4,-0.9),0.6);
 g.b('trigger_guard','blued',[24.3,27.6],Y(-2.1,-1.9),0.3);
 g.b('trigger_guard_front','blued',[27.3,27.6],Y(-2.1,-1.4),0.3);
 g.b('trigger','steel',[25.5,25.8],Y(-1.9,-1.4),0.2);
 g.b('rear_sight_post','steel',[20.5,21.0],Y(1.2,1.9),[0.25,0.5]);g.b('rear_sight_post_l','steel',[20.5,21.0],Y(1.2,1.9),[-0.5,-0.25]);g.b('front_sight_hood','steel',[28.0,28.5],Y(0.85,1.75),[-0.25,0.25]);g.b('trigger_curve','steel',[25.5,26.0],Y(-1.9,-1.65),[-0.15,0.15]);g.b('hammer_spur','steel',[20.4,20.9],Y(1.2,1.5),[-0.25,0.25]);
 g.b('front_sight_post','steel',[28.4,28.7],Y(0.85,1.5),0.12);
 g.b('swivel','steel',[6.5,7.0],Y(-1.5,-1.1),0.15);
 g.b('optic_bracket','steel',[22,23.2],Y(1.1,1.7),[-0.3,0.3]);
 g.b('optic_mount','steel',[21.6,23.6],Y(1.5,1.7),[-1.7,0]);
 g.r('optic_body','park',[20.5,26.8],y(2.3),0.6,-1.5);
 g.d('optic_ocular','black',[19.6,20.5],Y(1.8,2.9),[-2.1,-0.9],[['r','west',[-2.0,-1.0],Y(1.9,2.8),[60,100,150,255]],['r','west',[-1.5,-1.45],Y(1.9,2.8),C.dk],['r','west',[-2.0,-1.0],Y(2.3,2.35),C.dk]],{k:2});
 g.r('optic_eyecup','rubber',[19.0,19.6],y(2.3),0.75,-1.5);
 g.b('heat_guard_band','steel',[12.9,13.5],Y(-1.25,1.25),1.25);
 g.b('heat_guard_band2','steel',[16.4,17.0],Y(-1.25,1.25),1.25);
 g.b('heat_guard_shade1','black',[13.5,13.75],Y(-1.2,1.2),1.2);g.b('heat_guard_shade2','black',[17.0,17.25],Y(-1.2,1.2),1.2);
 g.b('optic_seam','black',[23.5,23.75],Y(1.6,3.0),[-2.2,-0.8]);
 g.b('optic_knob','black',[22,22.5],Y(2.9,3.4),[-1.75,-1.25]);
 g.b('safety_lever','steel',[24.2,25.0],Y(-1.2,-0.9),[0.6,0.85]);
 g.d('optic_lens','glass',[26.8,27.1],Y(1.8,2.8),[-2.0,-1.0],[['r','east',[-1.9,-1.1],Y(1.9,2.7),[110,160,210,255]],['r','east',[-1.5,-1.45],Y(1.9,2.7),[40,40,60,255]],['r','east',[-1.9,-1.1],Y(2.3,2.35),[40,40,60,255]]],{k:2});
 // Loaded PG-7V round (tools/modelgen/pg7.js), every element prefixed "warhead": the view-model part "warhead" (reload) and the
 // empty-launcher mesh (EmptyLauncherMesh.cs) take the whole round. Booster, motor and folded fins sit inside the tube (hidden when
 // loaded); only the warhead and the nozzle ring stick out of the muzzle. The reload slides the full round in from the front.
 {const P7=require('./pg7'),TIP=30.4+P7.MUZZLE_AT*P7.U_PER_MM,X=mm=>TIP-mm*P7.U_PER_MM,R=P7.body('round');
  for(const q of R.segments)g.r('warhead_'+q.n,q.m,[X(q.b),X(q.a)],B,q.lr);
  for(const q of R.bands)g.r('warhead_'+q.n,q.m==='band'?'orange':q.m,[X(q.b),X(q.a)],B,q.lr);
  // parts inside the tube: 0.02 u under the 0.25 grid so no face is coplanar with a launcher face (rotated grip planes included)
  for(const e of g.el)if(e.name.startsWith('warhead_')&&e.to[0]<=30.4)for(const k of [1,2]){e.from[k]=Math.round((e.from[k]+0.02)*1000)/1000;e.to[k]=Math.round((e.to[k]-0.02)*1000)/1000;}}
 g.save({muzzle:[41.5,B,8],eject:[0,B,8],optic:[23.4,y(1.7),6.3],muzzleAttach:[30.4,B,8],underbarrel:[21.5,y(-1.25),8],magazine:[30.4,B,8]});
})();
require('./gen-v06-launchers.js')({ G, mk, C, PORT, BOLT, ribRow, lensOnly }); // v06-launchers: M79
