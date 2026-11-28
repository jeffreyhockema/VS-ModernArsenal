// Shared helpers for shape generators: cuboid builder, round (octagonal) parts, per-gun detail atlas painter.
'use strict';
const fs=require('fs'),path=require('path'),zlib=require('zlib');
const ROOT=path.resolve(__dirname,'..','..');
const LIVE=path.join(ROOT,'ModernArsenal/assets/modernarsenal');
const ASSETS=LIVE; // LIVE output (was tools/proportion/staged during the proportion audit)
const SH=path.join(ASSETS,'shapes/item/gun');
const MP=path.join(ASSETS,'config/mountpoints');
const MATDIR=path.join(LIVE,'textures/item/gun/mat');
const MAT={gm:'gunmetal',blued:'blued-steel',steel:'steel-worn',park:'parkerized',poly:'polymer-black',tan:'polymer-tan',olive:'polymer-olive',
 wood:'wood-walnut',woodl:'wood-light',brass:'brass',rubber:'rubber-grip',glass:'glass-lens',rail:'rail',knurl:'knurled',alu:'aluminum',
 leather:'leather',black:'black-paint',rpg:'rpg-olive',warhead:'warhead-olive',orange:'orange-tip',card:'cardboard',chrome:'chrome'};
const r2=v=>Math.round(v*100)/100;

// ---- PNG ----
function decodePng(buf){
 let p=8,w,h,ct,bd,idat=[];
 while(p<buf.length){const len=buf.readUInt32BE(p),type=buf.toString('ascii',p+4,p+8),data=buf.slice(p+8,p+8+len);
  if(type==='IHDR'){w=data.readUInt32BE(0);h=data.readUInt32BE(4);bd=data[8];ct=data[9];}else if(type==='IDAT')idat.push(data);else if(type==='IEND')break;p+=12+len;}
 const ch={0:1,2:3,4:2,6:4}[ct];const raw=zlib.inflateSync(Buffer.concat(idat));const stride=w*ch,out=Buffer.alloc(w*h*4);let prev=Buffer.alloc(stride);
 for(let y=0;y<h;y++){const f=raw[y*(stride+1)],line=Buffer.from(raw.slice(y*(stride+1)+1,(y+1)*(stride+1)));
  for(let i=0;i<stride;i++){const a=i>=ch?line[i-ch]:0,b=prev[i],c=i>=ch?prev[i-ch]:0;
   if(f===1)line[i]=(line[i]+a)&255;else if(f===2)line[i]=(line[i]+b)&255;else if(f===3)line[i]=(line[i]+((a+b)>>1))&255;
   else if(f===4){const pp=a+b-c,pa=Math.abs(pp-a),pb=Math.abs(pp-b),pc=Math.abs(pp-c);line[i]=(line[i]+(pa<=pb&&pa<=pc?a:pb<=pc?b:c))&255;}}
  for(let x=0;x<w;x++){const o=(y*w+x)*4,s=x*ch;
   if(ct===6){out[o]=line[s];out[o+1]=line[s+1];out[o+2]=line[s+2];out[o+3]=line[s+3];}
   else if(ct===2){out[o]=line[s];out[o+1]=line[s+1];out[o+2]=line[s+2];out[o+3]=255;}
   else{out[o]=out[o+1]=out[o+2]=line[s];out[o+3]=ct===4?line[s+1]:255;}}
  prev=line;}
 return {w,h,data:out};
}
const CRC=(()=>{const t=[];for(let n=0;n<256;n++){let c=n;for(let k=0;k<8;k++)c=c&1?0xedb88320^(c>>>1):c>>>1;t[n]=c>>>0;}return t;})();
function crc32(b){let c=0xffffffff;for(const x of b)c=CRC[(c^x)&255]^(c>>>8);return (c^0xffffffff)>>>0;}
function encodePng(w,h,rgba){
 const raw=Buffer.alloc((w*4+1)*h);for(let y=0;y<h;y++){raw[y*(w*4+1)]=0;rgba.copy(raw,y*(w*4+1)+1,y*w*4,(y+1)*w*4);}
 const chunk=(t,d)=>{const l=Buffer.alloc(4);l.writeUInt32BE(d.length);const td=Buffer.concat([Buffer.from(t),d]);const c=Buffer.alloc(4);c.writeUInt32BE(crc32(td));return Buffer.concat([l,td,c]);};
 const ih=Buffer.alloc(13);ih.writeUInt32BE(w,0);ih.writeUInt32BE(h,4);ih[8]=8;ih[9]=6;
 return Buffer.concat([Buffer.from([137,80,78,71,13,10,26,10]),chunk('IHDR',ih),chunk('IDAT',zlib.deflateSync(raw)),chunk('IEND',Buffer.alloc(0))]);
}
const palCache={};
function pal(key){const n=MAT[key];if(palCache[n]!==undefined)return palCache[n];
 let t=null;try{t=decodePng(fs.readFileSync(path.join(MATDIR,n+'.png')));}catch(e){}return palCache[n]=t;}
function rng(seed){let s=seed>>>0||1;return()=>{s^=s<<13;s>>>=0;s^=s>>>17;s^=s<<5;s>>>=0;return s/4294967296;};}

// colour presets
const C={dk:[10,10,12,255],seam:[0,0,0,105],lt:[170,172,176,255],glint:[235,245,255,255],brass:[200,160,60,255],red:[190,40,30,255],
 hole:[6,6,8,255],white:[225,225,225,255],tick:[200,200,190,255],dkbrown:[45,25,12,255],lightbrown:[150,95,55,255],blk:[20,20,22,255]};

const FACES=['north','east','south','west','up','down'];
class Gun{
 constructor(id){this.id=id;this.el=[];this.used=new Set();this.AT=64;this.R=2;this.atlas=Buffer.alloc(this.AT*this.R*this.AT*this.R*4);this.sx=1;this.sy=1;this.rowH=0;this.usedDetail=false;this.seed=7;}
 uniq(name){if(this.el.some(q=>q.name===name))throw new Error('dup '+name);}
 base(name,tex,x,y,z,rot){
  const zz=typeof z==='number'?[-z,z]:z;
  const sn=this._ns?((lo,hi)=>[lo,hi]):(lo,hi)=>{const th=hi-lo;let a=Math.round(lo*4)/4,b=Math.round(hi*4)/4;if(b-a<0.25){const m=(a+b)/2;a=m-0.125;b=m+0.125;a=Math.round(a*4)/4;b=a+(th>=0.4?0.5:0.25);}else if(b-a<0.5&&th>=0.4){b=a+0.5;}return [a,b];};
  const sx=sn(x[0],x[1]),sy=sn(y[0],y[1]),sz=sn(zz[0],zz[1]);
  const f=[sx[0],sy[0],8+sz[0]],t=[sx[1],sy[1],8+sz[1]];
  const dx=t[0]-f[0],dy=t[1]-f[1],dz=t[2]-f[2];
  const c=(w,h)=>[0,0,Math.min(32,Math.max(.5,r2(w))),Math.min(32,Math.max(.5,r2(h)))];
  const F=u=>({texture:'#'+tex,uv:u});
  const e={name,from:f.map(r2),to:t.map(r2),faces:{north:F(c(dx,dy)),east:F(c(dz,dy)),south:F(c(dx,dy)),west:F(c(dz,dy)),up:F(c(dx,dz)),down:F(c(dx,dz))}};
  if(rot){e.rotationOrigin=(rot[2]||[(f[0]+t[0])/2,(f[1]+t[1])/2,8]).map(r2);e['rotation'+rot[0].toUpperCase()]=rot[1];}
  this.used.add(tex);this.uniq(name);this.el.push(e);return e;
 }
 b(name,tex,x,y,z,rot){this.base(name,tex,x,y,z,rot);return this;}
 // bf: like b() but WITHOUT the 0.25 u grid snap (thin sight ears, low rail ribs); the caller keeps the geometry sensible.
 bf(name,tex,x,y,z,rot){this._ns=true;try{this.base(name,tex,x,y,z,rot);}finally{this._ns=false;}return this;}
 mirror(name,tex,x,y,z,rot){this.b(name+'_r',tex,x,y,[z[0],z[1]],rot);this.b(name+'_l',tex,x,y,[-z[1],-z[0]],rot);return this;}
 // round part along X: centre (cy, cz offset), radius rad. Two overlapping cuboids -> octagon-ish cross section.
 r(name,tex,x,cy,rad,cz=0){
  if(rad<0.6){this.b(name,tex,[x[0],x[1]],[cy-rad,cy+rad],[cz-rad,cz+rad]);return this;}
  const a=rad,bb=Math.round(rad*0.72*4)/4;
  this.b(name,tex,[x[0],x[1]],[cy-a,cy+a],[cz-bb,cz+bb]);
  this.b(name+'_b',tex,[x[0]+0.02,x[1]-0.02],[cy-bb,cy+bb],[cz-a,cz+a]);
  return this;
 }
 // ribbed strip: base plate + raised ribs along X (pitch/width in u); axis 'x'
 ribs(name,tex,x,y,z,pitch,width,baseH){const bh=baseH||0.25;this.b(name,tex,x,[y[0],y[0]+bh],z);let i=0;for(let a=x[0];a+width<=x[1]+1e-6;a+=pitch,i++)this.b(name+'_rib'+i,tex,[a,a+width],[y[0]+bh,y[1]],z);return this;}
 // detailed cuboid: ops painted into the atlas. opts.faces extra faces to detail. opts.rot rotation
 d(name,tex,x,y,z,ops,opts={}){
  const e=this.base(name,tex,x,y,z,opts.rot);
  ops=ops.flatMap(o=>o[1]==='sn'?[[o[0],'south',...o.slice(2)],[o[0],'north',...o.slice(2)]]:[o]);
  const faces=new Set(opts.faces||[]);for(const o of ops)faces.add(o[1]);
  const lo=[e.from[0],e.from[1],e.from[2]-8],hi=[e.to[0],e.to[1],e.to[2]-8];
  for(const fn of faces){
   const K=opts.k||1;const w=Math.max(1,Math.round((hi[0]-lo[0])*K)),h=Math.max(1,Math.round((hi[1]-lo[1])*K)),dz=Math.max(1,Math.round((hi[2]-lo[2])*K));
   let pw,ph;
   if(fn==='north'||fn==='south'){pw=w;ph=h;}else if(fn==='up'||fn==='down'){pw=w;ph=dz;}else{pw=dz;ph=h;}
   const pos=this.alloc(pw,ph);const RR=this.R;
   const cv=this.canvas({x:pos.x*RR,y:pos.y*RR},pw*RR,ph*RR,tex,opts.flat||(this.flat&&this.flat.has(tex)));
   // axis mapping: [axisA, flipA, axisB, flipB]
   const M={south:['x',0,'y',1],north:['x',1,'y',1],up:['x',0,'z',0],down:['x',0,'z',1],east:['z',1,'y',1],west:['z',0,'y',1]}[fn];
   const ix={x:[lo[0],hi[0]],y:[lo[1],hi[1]],z:[lo[2],hi[2]]};
   const conv=(ax,flip,a,b)=>{const L=ix[ax][0],H=ix[ax][1];return (flip?[H-b,H-a]:[a-L,b-L]).map(v=>v*K*this.R);};
   const rect=(A,B,col)=>{const pa=conv(M[0],M[1],A[0],A[1]),pb=conv(M[2],M[3],B[0],B[1]);
    let x0=Math.floor(pa[0]+1e-6),x1=Math.max(x0+1,Math.round(pa[1])),y0=Math.floor(pb[0]+1e-6),y1=Math.max(y0+1,Math.round(pb[1]));
    for(let yy=y0;yy<y1;yy++)for(let xx=x0;xx<x1;xx++)cv.set(xx,yy,col);};
   const shade=(A,B,dl)=>{const pa=conv(M[0],M[1],A[0],A[1]),pb=conv(M[2],M[3],B[0],B[1]);
    const x0=Math.floor(pa[0]+1e-6),x1=Math.max(x0+1,Math.round(pa[1])),y0=Math.floor(pb[0]+1e-6),y1=Math.max(y0+1,Math.round(pb[1]));
    for(let yy=y0;yy<y1;yy++)for(let xx=x0;xx<x1;xx++)cv.shade(xx,yy,dl);};
   // the full-range default
   const full=[[ix[M[0]][0],ix[M[0]][1]],[ix[M[2]][0],ix[M[2]][1]]];
   for(const o of ops){if(o[1]!==fn)continue;
    const kind=o[0];
    if(kind==='r')rect(o[2],o[3],o[4]);
    else if(kind==='sh')shade(o[2],o[3],o[4]);
    else if(kind==='grid'){ // ['grid',face,A,B,stepA,stepB,sizeA,sizeB,col]
     for(let a=o[2][0];a<o[2][1]-1e-6;a+=o[4])for(let bq=o[3][0];bq<o[3][1]-1e-6;bq+=o[5])rect([a,a+o[6]],[bq,bq+o[7]],o[8]);}
    else if(kind==='noise'){ // ['noise',face,seed,density,delta]
     const R=rng(o[2]);for(let yy=0;yy<ph*RR;yy++)for(let xx=0;xx<pw*RR;xx++)if(R()<o[3])cv.shade(xx,yy,(R()<0.5?-1:1)*o[4]);}
    else if(kind==='grain'){ // ['grain',face,seed,count,len,delta]  streaks along u
     const R=rng(o[2]);for(let i=0;i<o[3];i++){const yy=Math.floor(R()*ph*RR),xx=Math.floor(R()*pw*RR),L=1+Math.floor(R()*o[4]);for(let k=0;k<L;k++)cv.shade(xx+k,yy,o[5]);}}
    else if(kind==='vgrain'){const R=rng(o[2]);for(let i=0;i<o[3];i++){const yy=Math.floor(R()*ph*RR),xx=Math.floor(R()*pw*RR),L=1+Math.floor(R()*o[4]);for(let k=0;k<L;k++)cv.shade(xx,yy+k,o[5]);}}
    else if(kind==='full')rect(full[0],full[1],o[2]);
   }
   if(!opts.noedge)cv.edges();
   e.faces[fn]={texture:'#detail',uv:[pos.x,pos.y,pos.x+pw,pos.y+ph]};
  }
  this.usedDetail=true;
  return this;
 }
 alloc(w,h){
  const AT=this.AT;
  if(this.sx+w+1>AT){this.sx=1;this.sy+=this.rowH+1;this.rowH=0;}
  if(this.sy+h+1>AT)throw new Error(this.id+' atlas full at '+w+'x'+h);
  const p={x:this.sx,y:this.sy};this.sx+=w+1;this.rowH=Math.max(this.rowH,h);return p;
 }
 canvas(pos,pw,ph,tex,flat){
  const A=this.atlas,AT=this.AT*this.R,P=pal(tex);
  const idx=(x,y)=>((pos.y+y)*AT+pos.x+x)*4;
  for(let y=0;y<ph;y++)for(let x=0;x<pw;x++){const o=idx(x,y);
   if(P&&flat){if(!P.avg){let a=[0,0,0];for(let i=0;i<P.data.length;i+=4){a[0]+=P.data[i];a[1]+=P.data[i+1];a[2]+=P.data[i+2];}const n=P.data.length/4;P.avg=a.map(v=>v/n);}const j=((x*7+y*13)%5)-2;A[o]=P.avg[0]+j;A[o+1]=P.avg[1]+j;A[o+2]=P.avg[2]+j;A[o+3]=255;}else if(P){const q=((y%P.h)*P.w+(x%P.w))*4;A[o]=P.data[q];A[o+1]=P.data[q+1];A[o+2]=P.data[q+2];A[o+3]=255;}else{A[o]=90;A[o+1]=90;A[o+2]=90;A[o+3]=255;}}
  const cl=v=>Math.max(0,Math.min(255,v));
  return {
   set(x,y,c){if(x<0||y<0||x>=pw||y>=ph)return;const o=idx(x,y);if(c[3]!==undefined&&c[3]<255){const a=c[3]/255;for(let i=0;i<3;i++)A[o+i]=cl(A[o+i]*(1-a)+c[i]*a);}else{A[o]=c[0];A[o+1]=c[1];A[o+2]=c[2];A[o+3]=255;}},
   shade(x,y,d){if(x<0||y<0||x>=pw||y>=ph)return;const o=idx(x,y);for(let i=0;i<3;i++)A[o+i]=cl(A[o+i]+d);},
   edges(){if(pw<3||ph<3)return;
    for(let x=0;x<pw;x++){this.shade(x,0,16);this.shade(x,ph-1,-24);}
    for(let y=1;y<ph-1;y++){this.shade(0,y,8);this.shade(pw-1,y,-14);}}
  };
 }
 save(mp){
  const textures={};for(const k of this.used)textures[k]='modernarsenal:item/gun/mat/'+MAT[k];
  const shape={textureWidth:32,textureHeight:32};
  if(this.usedDetail){
   textures.detail='modernarsenal:item/gun/'+this.id+'/detail';shape.textureSizes={detail:[this.AT,this.AT]};
   const d=path.join(ASSETS,'textures/item/gun',this.id);fs.mkdirSync(d,{recursive:true});
   fs.writeFileSync(path.join(d,'detail.png'),encodePng(this.AT*this.R,this.AT*this.R,this.atlas));
  }
  shape.textures=textures;shape.elements=this.el;
  fs.mkdirSync(SH,{recursive:true});fs.mkdirSync(MP,{recursive:true});
  fs.writeFileSync(path.join(SH,this.id+'.json'),JSON.stringify(shape,null,1));
  // Only the 6 mount-point keys are generated; every other key (transforms, holdAnimation, viewModel, view: written by
  // tools/shapepreview/derive-transforms.js) is preserved.
  let live={};try{live=JSON.parse(fs.readFileSync(path.join(LIVE,'config/mountpoints',this.id+'.json')));}catch(e){}
  fs.writeFileSync(path.join(MP,this.id+'.json'),JSON.stringify(Object.assign({},live,mp),null,1));
  const L=Math.max(...this.el.map(e=>e.to[0]));
  console.log(this.id,'elements',this.el.length,'length',L,'atlas rows to y',this.sy+this.rowH);
 }
}
function transforms(gx,len,gui,fp,tp,gr){
 return {
  fpHandTransform:{translation:{x:fp[0],y:fp[1],z:fp[2]},rotation:{x:fp[3],y:fp[4],z:fp[5]},origin:{x:gx/16,y:0.5,z:0.5},scale:fp[6]},
  tpHandTransform:{translation:{x:tp[0],y:tp[1],z:tp[2]},rotation:{x:tp[3],y:tp[4],z:tp[5]},origin:{x:gx/16,y:0.5,z:0.5},scale:tp[6]},
  guiTransform:{translation:{x:0,y:0,z:0},rotation:{x:gui[0],y:gui[1],z:gui[2]},origin:{x:len/32,y:0.5,z:0.5},scale:gui[3],rotate:false},
  groundTransform:{translation:{x:0,y:0,z:0},rotation:{x:gr[0],y:gr[1],z:gr[2]},origin:{x:len/32,y:0.5,z:0.5},scale:gr[3]}
 };
}
module.exports={Gun,C,transforms,decodePng,encodePng};

// ---- generic z-fight resolver (used by gen-a.js; mirrors tools/modelgen/zfight.js criteria) ----
// For every pair of enabled faces that face the same way, lie in the same plane (EPS) and overlap, the DETAIL element (smaller face
// / smaller volume / later in the list) gets that one face pushed outward by `push` (default 0.03 u) along its local axis, so it
// protrudes cleanly over the host. Iterates until nothing is left. Works for rotationZ-only elements (all gun parts).
function resolveZFight(els,opt){
 opt=opt||{};const EPS=opt.eps||0.004,MIN=opt.minArea||0.0025,PUSH=opt.push||0.03;
 const FACES={north:[2,-1],south:[2,1],east:[0,1],west:[0,-1],up:[1,1],down:[1,-1]};
 const rotz=(p,o,a)=>{const c=Math.cos(a),s=Math.sin(a),x=p[0]-o[0],y=p[1]-o[1];return [o[0]+x*c-y*s,o[1]+x*s+y*c,p[2]];};
 const vol=e=>(e.to[0]-e.from[0])*(e.to[1]-e.from[1])*(e.to[2]-e.from[2]);
 const faceArea=(e,k)=>{const d=[0,1,2].map(i=>e.to[i]-e.from[i]);return d[(k+1)%3]*d[(k+2)%3];};
 function quad(e,name){ // world corner points of a face, plane normal, plane offset, 2D basis
  const [k,s]=FACES[name];const f=e.from,t=e.to;const c=[];
  const lo=[f[0],f[1],f[2]],hi=[t[0],t[1],t[2]];
  const fixed=s>0?hi[k]:lo[k];const a=(k+1)%3,b=(k+2)%3;const pts=[];
  for(const [pa,pb] of [[lo[a],lo[b]],[hi[a],lo[b]],[hi[a],hi[b]],[lo[a],hi[b]]]){const p=[0,0,0];p[k]=fixed;p[a]=pa;p[b]=pb;pts.push(p);}
  const ang=(e.rotationZ||0)*Math.PI/180;const o=e.rotationOrigin||[0,0,0];
  const w=ang?pts.map(p=>rotz(p,o,ang)):pts;
  const n=[0,0,0];n[k]=s;const nw=ang?rotz(n,[0,0,0],ang):n;
  const d=nw[0]*w[0][0]+nw[1]*w[0][1]+nw[2]*w[0][2];
  // 2D basis: world images of local axes a and b
  const ea=[0,0,0];ea[a]=1;const eb=[0,0,0];eb[b]=1;const wa=ang?rotz(ea,[0,0,0],ang):ea,wb=ang?rotz(eb,[0,0,0],ang):eb;
  return {w,n:nw,d,wa,wb};
 }
 const dot=(a,b)=>a[0]*b[0]+a[1]*b[1]+a[2]*b[2];
 function overlap(A,B){ // project onto A's basis (rectangles with identical orientation up to 90deg swaps)
  const pr=(Q,P)=>Q.w.map(p=>[dot(p,P.wa),dot(p,P.wb)]);
  const a=pr(A,A),b=pr(B,A);
  const bb=P=>[Math.min(...P.map(p=>p[0])),Math.max(...P.map(p=>p[0])),Math.min(...P.map(p=>p[1])),Math.max(...P.map(p=>p[1]))];
  const [ax0,ax1,ay0,ay1]=bb(a),[bx0,bx1,by0,by1]=bb(b);const w=Math.min(ax1,bx1)-Math.max(ax0,bx0),h=Math.min(ay1,by1)-Math.max(ay0,by0);
  return w>0&&h>0?w*h:0;
 }
 const faceOn=e=>Object.keys(FACES).filter(n=>!(e.faces&&e.faces[n]&&e.faces[n].enabled===false));
 let fixes=0;
 for(let iter=0;iter<400;iter++){
  let hit=null;
  const Q=els.map(e=>{const o={};for(const n of faceOn(e))o[n]=quad(e,n);return o;});
  outer:for(let i=0;i<els.length;i++)for(let j=i+1;j<els.length;j++)for(const na in Q[i])for(const nb in Q[j]){
   const A=Q[i][na],B=Q[j][nb];if(dot(A.n,B.n)<0.9995||Math.abs(A.d-B.d)>EPS)continue;
   const ov=overlap(A,B);if(ov<MIN)continue;hit={i,j,na,nb,ov};break outer;}
  if(!hit)break;
  const {i,j,na,nb,ov}=hit;const ai=faceArea(els[i],FACES[na][0]),aj=faceArea(els[j],FACES[nb][0]);
  let L; // loser = detail element that protrudes
  if(Math.abs(ai-aj)>1e-6)L=ai<aj?[i,na]:[j,nb];else L=vol(els[i])<=vol(els[j])?(vol(els[i])<vol(els[j])?[i,na]:[j,nb]):[j,nb];
  const e=els[L[0]],[k,s]=FACES[L[1]];if(s>0)e.to[k]=r2x(e.to[k]+PUSH);else e.from[k]=r2x(e.from[k]-PUSH);fixes++;
 }
 return fixes;
}
function r2x(v){return Math.round(v*1000)/1000;}
module.exports.resolveZFight=resolveZFight;
