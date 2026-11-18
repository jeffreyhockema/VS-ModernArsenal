// connectivity check: node tools/modelgen/conn.js id...  (AABB touch/overlap, rotated parts use padded bounds)
const fs=require('fs');
for(const id of process.argv.slice(2)){
 const s=JSON.parse(fs.readFileSync((process.env.SH||"ModernArsenal/assets/modernarsenal")+`/shapes/item/gun/${id}.json`));
 const E=s.elements.map(e=>{let f=[...e.from],t=[...e.to];if(e.rotationZ||e.rotationX||e.rotationY){const p=0.9;f=f.map(v=>v-p);t=t.map(v=>v+p);}return {n:e.name,f,t};});
 const par=E.map((_,i)=>i);const find=i=>par[i]===i?i:(par[i]=find(par[i]));
 for(let i=0;i<E.length;i++)for(let j=i+1;j<E.length;j++){const a=E[i],b=E[j];let ok=true;for(let k=0;k<3;k++)if(a.f[k]>b.t[k]+0.02||b.f[k]>a.t[k]+0.02)ok=false;if(ok)par[find(i)]=find(j);}
 const comp={};E.forEach((e,i)=>(comp[find(i)]=comp[find(i)]||[]).push(e.n));
 const cs=Object.values(comp).sort((a,b)=>b.length-a.length);
 console.log(id,'components',cs.length,cs.slice(1).map(c=>c.join('+')).join(' | '));
}
