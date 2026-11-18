// Model-agent-B overlay: reference photo (semi-transparent) + our model side silhouette, aligned by 2 point correspondences (tools/proportion/refs.json).
// usage: node tools/proportion/overlay-b.js <gun> [--live]   (default: staged shapes)
// refs.json: { gun: { img, zoom, model:{P:[x,y]=muzzle bore pt,B:[x,y]=butt-axis pt}, photo:{P,Q} in photo px } }
'use strict';
const fs=require('fs'),path=require('path');
const {decodePng,encodePng}=require('../modelgen/lib.js');
const ROOT=path.resolve(__dirname,'..','..');
const gun=process.argv[2],live=process.argv.includes('--live');
const shapeRoot=live?path.join(ROOT,'ModernArsenal/assets/modernarsenal'):path.join(ROOT,'tools/proportion/staged/assets/modernarsenal');
const cfg=JSON.parse(fs.readFileSync(path.join(__dirname,'refs.json')))[gun];
const shape=JSON.parse(fs.readFileSync(path.join(shapeRoot,'shapes/item/gun',gun+'.json')));
const img=decodePng(fs.readFileSync(path.resolve(ROOT,cfg.img)));
const Z=cfg.zoom||1,W=img.w*Z,H=img.h*Z;
const mP=cfg.model.P,mB=cfg.model.B,pP=cfg.photo.P.map(v=>v*Z),pQ=cfg.photo.Q.map(v=>v*Z);
const dm=[mP[0]-mB[0],-(mP[1]-mB[1])],dp=[pP[0]-pQ[0],pP[1]-pQ[1]];
const s=Math.hypot(...dp)/Math.hypot(...dm),th=Math.atan2(dp[1],dp[0])-Math.atan2(dm[1],dm[0]);
const map=(x,y)=>{const u=[x-mB[0],-(y-mB[1])];const c=Math.cos(th),sn=Math.sin(th);return [pQ[0]+s*(c*u[0]-sn*u[1]),pQ[1]+s*(sn*u[0]+c*u[1])];};
const out=Buffer.alloc(W*H*4);
for(let y=0;y<H;y++)for(let x=0;x<W;x++){const q=((Math.floor(y/Z))*img.w+Math.floor(x/Z))*4,o=(y*W+x)*4;for(let i=0;i<3;i++)out[o+i]=img.data[q+i]*0.6+255*0.4;out[o+3]=255;}
const quads=shape.elements.map(e=>{const x0=e.from[0],x1=e.to[0],y0=e.from[1],y1=e.to[1];let pts=[[x0,y0],[x1,y0],[x1,y1],[x0,y1]];
 if(e.rotationZ){const o=e.rotationOrigin,a=e.rotationZ*Math.PI/180;pts=pts.map(p=>{const dx=p[0]-o[0],dy=p[1]-o[1];return [o[0]+dx*Math.cos(a)-dy*Math.sin(a),o[1]+dx*Math.sin(a)+dy*Math.cos(a)];});}
 return pts.map(p=>map(p[0],p[1]));});
const inQuad=(q,x,y)=>{let sg=0;for(let i=0;i<4;i++){const a=q[i],b=q[(i+1)%4];const c=(b[0]-a[0])*(y-a[1])-(b[1]-a[1])*(x-a[0]);if(c!==0){if(sg===0)sg=c>0?1:-1;else if((c>0?1:-1)!==sg)return false;}}return true;};
const dist=(q,x,y)=>{let m=1e9;for(let i=0;i<4;i++){const a=q[i],b=q[(i+1)%4];const dx=b[0]-a[0],dy=b[1]-a[1];const t=Math.max(0,Math.min(1,((x-a[0])*dx+(y-a[1])*dy)/(dx*dx+dy*dy||1)));m=Math.min(m,Math.hypot(x-a[0]-t*dx,y-a[1]-t*dy));}return m;};
for(const q of quads){const xs=q.map(p=>p[0]),ys=q.map(p=>p[1]);
 for(let y=Math.max(0,Math.floor(Math.min(...ys))-2);y<Math.min(H,Math.ceil(Math.max(...ys))+2);y++)for(let x=Math.max(0,Math.floor(Math.min(...xs))-2);x<Math.min(W,Math.ceil(Math.max(...xs))+2);x++){
  const o=(y*W+x)*4;if(inQuad(q,x+.5,y+.5)){out[o]=out[o]*0.8+230*0.2;out[o+1]=out[o+1]*0.8+40*0.2;out[o+2]=out[o+2]*0.8+40*0.2;}
  if(dist(q,x+.5,y+.5)<0.8){out[o]=210;out[o+1]=0;out[o+2]=0;}}}
const dst=path.join(__dirname,'out',gun+'-overlay'+(live?'-live':'')+'.png');
fs.writeFileSync(dst,encodePng(W,H,out));console.log(gun,'px per model u (zoom1):',(s/Z).toFixed(2),'->',dst);
