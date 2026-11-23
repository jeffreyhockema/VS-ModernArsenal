// v06p-ads: dumps gun + hand matrices of every gun in the non-ADS states (hip, sprint, every clip at 11 phases) for a before/after diff.
const VM=require('./viewmodel-emu.js'),ARMS=require('./arms-emu.js'),E=require('./vsemu.js'),M=E.M;
const out={};
for(const id of Object.keys(VM.CFG.guns)){
  let S;try{S=VM.gunSetup(id,[]);}catch(e){continue;}
  const states=[['hip',{}],['sprint',{sprint:1}]];
  for(const c of new Set(Object.values(S.G.clips)))for(let i=0;i<=10;i++)states.push([c+'@'+i,{clip:c,t:i/10,shell:1}]);
  const r={};
  for(const [n,st] of states){
    const ev=VM.evaluate(S,Object.assign({ammo:5},st));
    const restL=S.G.leftRest||'gripL';
    const res=ARMS.solve({CFG:VM.CFG,cat:S.cat,gun:ev.m,partMats:ev.partMats,anchors:S.G.anchors,restL,scale:S.G.scale,motion:M.ident(),clip:ev.C,t:st.t||0,sprint:st.sprint||0});
    r[n]=JSON.stringify([ev.m,Object.values(res.R.mats),Object.values(res.L.mats)].flat(3).map(v=>+v.toFixed(4)));
  }
  out[id]=r;
}
require('fs').writeFileSync(process.argv[2],JSON.stringify(out));
