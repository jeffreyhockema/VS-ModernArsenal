// OBSOLETE: superseded by gen-a.js / gen-b.js (proportion-corrected, 2x resolution). Kept for reference.
// Generator for model agent B guns (+ per-gun detail atlas). node tools/modelgen/gen-b.js
'use strict';
if (!process.argv.includes('--force-old')) { console.error('OBSOLETE generator (pre-proportion models). It writes the LIVE assets; use gen-a.js / gen-b.js. Pass --force-old to run anyway.'); process.exit(1); }
const {Gun,C,transforms}=require('./lib.old');
const GUI=[-10,0,-6,0.52],FP=[0.1,-0.05,-0.2,0,90,0,0.5],TP=[-0.6,0.05,-0.35,0,90,-10,0.5],GR=[0,0,0,0.5];
const SEAM=(x,y0,y1)=>['r','sn',[x,x+0.4],[y0,y1],C.seam];

// ============ SCAR-H ============ length 31.5
(()=>{const g=new Gun('scarh');
 g.b('stock_pad','rubber',[0,1.2],[6.5,14.5],1.6);
 g.d('stock_upper','tan',[1.2,8],[11.5,14.5],1.4,[SEAM(4.5,11.5,14.5),SEAM(6.5,11.5,14.5)]);
 g.b('stock_cheek','tan',[3,7],[14.5,15.3],1);
 g.d('stock_lower','tan',[1.2,8],[7.5,9.5],1.4,[['grid','sn',[2,7.5],[8.2,8.8],1.6,1,0.8,0.5,C.seam]]);
 g.b('stock_strut_rear','tan',[1.2,2.8],[9.5,11.5],1.4);
 g.b('stock_strut_front','tan',[6,8],[9.5,11.5],1.4);
 g.b('stock_hinge','poly',[7.6,9],[7.5,14.5],1.8);
 g.b('stock_rod','steel',[2.8,7.6],[9.5,10.2],0.5);
 g.d('lower_receiver','tan',[9,18],[7.5,11.2],1.9,[
  ['r','sn',[9,18],[11.0,11.2],C.seam],
  ['r','south',[11,11.5],[10.1,10.6],C.dk],['r','south',[12,12.5],[10.1,10.6],C.lt],['r','south',[13,13.5],[10.1,10.6],C.dk],
  ['r','sn',[16.8,17.4],[8.6,9.2],C.dk],['r','sn',[10,10.6],[8.8,9.4],C.dk],['r','sn',[10.2,10.4],[9.0,9.2],C.lt],
  ['r','sn',[13.5,16],[7.6,7.9],C.seam],['sh','sn',[9.3,12],[7.8,8.6],-14]]);
 g.b('lower_rear','tan',[9,10.5],[11.2,12],1.6);
 g.b('safety_lever','poly',[10.5,12.5],[10,10.8],[1.9,2.5]);
 g.b('mag_release','poly',[17.5,18.5],[8.6,9.4],[1.9,2.4]);
 g.b('bolt_release','poly',[15,16],[10.5,11.3],[1.9,2.3]);
 g.b('pistol_grip','rubber',[10.8,13.8],[1.5,9.5],1.5,['z',-15,[12.3,7.5,8]]);
 g.b('trigger_guard','tan',[13.5,18],[6.5,7.5],1.0);
 g.b('trigger_guard_front','tan',[17.2,18.2],[6.5,9.2],1.0);
 g.b('trigger','park',[14.5,15.2],[7.4,9.2],0.4);
 g.b('magwell','tan',[16.9,20.6],[6.3,9],1.75);
 g.d('mag','park',[17.2,20.3],[0.8,8.3],1.35,[['grid','sn',[17.4,20.1],[1.6,6.8],3,1.6,3,0.5,C.seam],['r','sn',[18.2,19.4],[6.3,6.8],C.dk],['r','south',[17.6,19.6],[3.1,3.4],C.lt]]);
 g.b('mag_base','poly',[17,20.5],[0.2,0.8],1.5);
 g.d('upper_receiver','tan',[8.5,23],[11.2,15.2],2,[
  SEAM(12.6,11.2,15.2),SEAM(19.6,11.2,15.2),
  ['r','south',[14,18],[12.5,14.5],C.dk],['r','south',[14.2,15.0],[13.6,14.2],C.brass],
  ['r','south',[18.5,22.6],[13.35,13.8],C.dk],  // charging handle slot
  ['r','sn',[9.4,12],[14.4,14.6],C.seam],['r','sn',[20.4,22.6],[11.5,11.9],C.seam],
  ['r','sn',[10,10.5],[12,12.5],C.lt],['r','sn',[21.6,22.1],[14.2,14.7],C.lt],
  ['sh','sn',[8.5,23],[14.6,15.2],10],
  ['grid','north',[9.4,11.6],[12,12.5],0.6,1,0.3,0.3,C.tick]]);
 g.b('upper_rear','tan',[8.5,10.5],[12,15.2],2.1);
 g.b('charging_handle','steel',[18.5,20.5],[13,14],[2,3.6]);
 g.b('charging_knob','poly',[19.2,20.8],[12.8,14.2],[3.4,4]);
 g.b('top_rail','rail',[4.5,29],[15.2,16.2],0.9);
 g.b('rail_rear_sight','park',[8.5,10],[16.2,17.4],0.9);
 g.b('rear_sight_ring','park',[9.2,9.9],[17.4,18],[-0.6,0.6]);
 g.d('handguard','tan',[23,27.5],[10.5,15.2],1.9,[['grid','sn',[23.8,27],[11.6,14.6],1.6,1,0.7,3,C.dk],['r','sn',[23,27.5],[10.5,10.9],C.seam]]);
 g.b('handguard_lower','tan',[17.5,27.5],[10.8,11.2],1.7);
 g.b('rail_bottom','rail',[23.5,27],[9.8,10.5],0.8);
 g.b('rail_side_r','rail',[23.5,27],[12.2,13.4],[1.9,2.5]);
 g.b('rail_side_l','rail',[23.5,27],[12.2,13.4],[-2.5,-1.9]);
 g.r('barrel','gm',[27.5,29.8],12.8,0.7);
 g.b('gas_block','park',[26.3,27.8],[15.2,16.8],0.8);
 g.b('front_sight_post','park',[26.8,27.4],[16.8,18.4],0.25);
 g.r('flash_hider','park',[29.8,31.5],12.8,1.05);
 g.b('flash_slot_t','blued',[30.2,31.2],[13.8,14.0],0.5);
 g.b('sling_loop','steel',[22.7,23.3],[9.3,10.8],0.3);
 g.b('sling_loop_rear','steel',[8.7,9.3],[11,12.2],[-2.4,-1.8]);
 g.save({muzzle:[31.5,12.8,8],eject:[16,13.5,10],optic:[16,16.2,8],muzzleAttach:[31.5,12.8,8],underbarrel:[25,9.8,8],magazine:[18.8,0.2,8],
  transforms:transforms(12,31,[-10,0,-8,0.55],FP,TP,GR)});
})();

// ============ Remington 870 ============ length 34
(()=>{const g=new Gun('r870');g.flat=new Set(['wood','blued']);
 const GR=(seed)=>[['grain','sn',seed,22,8,-20],['grain','sn',seed+3,12,6,12]];
 g.b('recoil_pad','rubber',[0,1.2],[6.8,15.4],1.5);
 g.d('stock_butt','wood',[1.2,4.6],[7.6,15.2],1.35,GR(3));
 g.d('stock_heel','wood',[4.6,7],[8.8,14.7],1.25,GR(5));
 g.d('stock_neck','wood',[7,9.2],[9.8,14.2],1.2,GR(8));
 g.d('stock_wrist','wood',[9.2,10.4],[10.2,13.7],1.1,GR(11));
 g.b('sling_stud','steel',[2.2,2.8],[8,8.6],0.3);
 g.d('receiver','blued',[10,17.5],[11,15.5],1.75,[
  ['r','sn',[12.5,16],[12.8,14.8],C.seam],['r','sn',[12.8,15.7],[13.1,14.5],[0,0,0,150]],
  ['r','sn',[10,17.5],[11.0,11.3],C.seam],['r','sn',[16.7,17],[11.3,15.3],C.seam],
  ['grid','sn',[10.8,12.6],[14.8,15.2],0.6,1,0.3,0.15,[0,0,0,90]]]);
 g.b('receiver_top','blued',[10.5,17.5],[15.5,15.9],0.6);
 g.b('rear_sight','blued',[16.2,17.2],[15.9,16.5],0.4);
 g.b('loading_port','black',[12,15.4],[10.6,11.05],0.95);
 g.b('safety_button','steel',[11.5,12.5],[14.8,15.5],[-0.3,0.3]);
 // trigger group + guard loop
 g.b('trigger_plate','black',[10.6,16.2],[10.4,11.05],1.1);
 g.b('guard_bottom','black',[10.8,16.4],[8.6,9.3],0.95);
 g.b('guard_rear','black',[10.8,11.6],[8.6,10.6],0.95);
 g.b('guard_front','black',[15.6,16.4],[8.6,10.6],0.95);
 g.b('trigger','steel',[12.6,13.3],[9.0,10.6],0.35);
 g.b('action_bar_r','steel',[17.5,22.5],[12.6,13.2],[1,1.5]);
 g.b('action_bar_l','steel',[17.5,22.5],[12.6,13.2],[-1.5,-1]);
 g.r('barrel','blued',[17.5,34],13.85,0.75);
 g.r('mag_tube','blued',[17.5,30.5],12.15,0.72);
 g.b('mag_cap','steel',[30.5,31.6],[11.3,13],0.85);
 // pump forend: ribbed walnut around the tube
 g.d('forend','wood',[19.5,27.5],[10.3,13.3],1.55,[
  ['grid','sn',[20.4,26.9],[10.6,13.0],1.1,3,0.5,3,[25,12,4,150]],['grain','sn',21,8,3,-14],['r','sn',[19.5,27.5],[10.3,10.6],C.seam]]);
 g.b('forend_cap_r','steel',[19.1,19.7],[10.2,13.4],1.65);
 g.b('forend_cap_f','steel',[27.4,28],[10.4,13.2],1.6);
 g.b('barrel_band','steel',[31.5,32.3],[12.9,14.8],0.85);
 g.b('swivel_front','steel',[30.6,31.2],[10.4,11.7],0.3);
 g.b('front_bead','chrome',[33.3,33.9],[14.4,15.5],0.25);
 g.b('muzzle_ring','steel',[33.4,34],[13.1,14.6],0.85);
 g.save({muzzle:[34,13.85,8],eject:[14,13.8,9.8],optic:[13.5,15.9,8],muzzleAttach:[34,13.85,8],underbarrel:[24,10.3,8],magazine:[14,10.6,8],
  transforms:transforms(12,34,[-10,0,-6,0.52],FP,TP,[0,0,0,0.5])});
})();

// ============ SPAS-12 ============ length 33
(()=>{const g=new Gun('spas12');
 g.b('butt_plate','rubber',[0,1],[5,12.5],1.6);
 g.b('stock_tube_top_r','blued',[1,10.5],[10.6,11.8],[0.9,1.7]);
 g.b('stock_tube_top_l','blued',[1,10.5],[10.6,11.8],[-1.7,-0.9]);
 g.b('stock_tube_low_r','blued',[1,10.5],[6.5,7.5],[0.9,1.7]);
 g.b('stock_tube_low_l','blued',[1,10.5],[6.5,7.5],[-1.7,-0.9]);
 g.b('stock_brace_r','blued',[1,2],[7.5,10.6],[0.9,1.7]);
 g.b('stock_brace_l','blued',[1,2],[7.5,10.6],[-1.7,-0.9]);
 g.b('stock_cross','blued',[6,7],[7.5,10.6],1.7);
 g.b('arm_hook_post','blued',[1.4,2.4],[11.4,14.5],1.3);
 g.b('arm_hook','blued',[0.2,2.4],[14.5,15.3],0.4);
 g.b('arm_hook_tip','blued',[0.2,0.9],[13.6,14.5],0.4);
 g.b('stock_hinge','steel',[10,11.2],[6.5,12],1.9);
 g.d('receiver','poly',[11,20],[10.8,15],1.9,[
  ['r','sn',[14,18],[12.5,14.5],C.dk],['r','sn',[14.4,14.9],[12.9,13.2],C.brass],
  ['r','sn',[11,20],[14.4,14.6],C.seam],['r','sn',[17.8,18.2],[10.8,14.4],C.seam],['r','sn',[11.6,13.4],[11.4,11.6],C.lt],
  ['r','sn',[12.2,12.7],[13.2,13.7],C.lt],['r','sn',[12.2,12.7],[12.4,12.9],C.red],
  ['sh','sn',[11,20],[14.6,15],10]]);
 g.b('receiver_top','poly',[11.5,19.5],[15,15.6],1);
 g.b('rear_sight','poly',[11.5,12.8],[15.6,16.6],0.5);
 g.b('safety_cross','steel',[12,13],[14.5,15],[-1.2,1.2]);
 g.b('action_release','steel',[16.5,17.5],[10.2,10.9],0.4);
 g.b('pistol_grip','rubber',[12,15.2],[3.2,12.5],1.5,['z',-12,[13.5,10.8,8]]);
 g.b('trigger_guard','poly',[15,19.5],[8.4,9.4],0.9);
 g.b('trigger_guard_front','poly',[18.6,19.6],[8.4,10.8],0.9);
 g.b('trigger','steel',[16.2,17],[8.8,10.8],0.3);
 g.r('barrel','blued',[20,33],13.9,0.7);
 g.b('muzzle_ring','steel',[32.2,33],[13.1,14.7],0.85);
 g.r('mag_tube','blued',[20,30.5],12.2,0.7);
 g.b('mag_cap','steel',[30.5,31.6],[11.3,13.1],0.85);
 g.d('forend','poly',[20,27.5],[10.4,13.2],1.6,[['grid','sn',[20.8,27],[10.8,12.8],1.0,1,0.45,2,C.seam],['sh','sn',[20,27.5],[13,13.2],10]]);
 g.b('forend_front','poly',[27.5,28.5],[10.8,12.9],1.5);
 // perforated heat shield
 g.d('shield','alu',[20.2,28.2],[14.8,17.0],1.15,[
  ['grid','sn',[20.7,27.7],[15.5,16.9],1.0,0.8,0.5,0.5,C.hole],
  ['grid','up',[20.7,27.7],[-0.8,0.8],1.0,0.8,0.5,0.5,C.hole],['r','sn',[20.2,28.2],[14.8,15.0],C.seam]],{k:2});
 g.b('shield_rail','poly',[20.2,28.2],[14.4,14.8],0.9);
 g.b('shield_end','blued',[28.2,28.8],[14.4,16.8],1.15);
 g.b('front_sight','blued',[28.6,29.4],[14.4,16],0.3);
 g.b('swivel','steel',[30.4,31],[10.4,11.7],0.3);
 g.save({muzzle:[33,13.9,8],eject:[16,13.5,9.9],optic:[15.5,15.6,8],muzzleAttach:[33,13.9,8],underbarrel:[24,10.2,8],magazine:[16,10.8,8],
  transforms:transforms(13,33,[-10,0,-6,0.52],FP,TP,GR)});
})();

// ============ M40A3 ============ length 36
(()=>{const g=new Gun('m40a3');
 const fleck=[['noise','sn',11,0.14,18]];
 g.b('butt_pad','rubber',[0,1.2],[5,14.8],1.5);
 g.d('stock_rear','olive',[1.2,8],[7.2,14.8],1.4,[...fleck,['r','sn',[2.4,2.8],[9,10],C.dk]]);
 g.b('stock_cheek','olive',[3,9],[14.8,15.8],1.2);
 g.d('stock_mid','olive',[8,13.5],[8.3,13.2],1.5,fleck);
 g.b('pistol_grip','rubber',[9,12.8],[4.2,11],1.5,['z',-10,[10.9,9,8]]);
 g.d('forend','olive',[13.5,28],[7.4,11.2],1.7,[...fleck,['r','sn',[18,22],[8.6,9],C.seam],['r','sn',[18.6,21.4],[9.4,9.8],C.seam],['r','sn',[13.5,28],[10.9,11.2],[0,0,0,60]]]);
 g.b('forend_taper','olive',[28,31],[8.2,11.1],1.4);
 g.b('forend_rail','rail',[17,27],[6.6,7.4],0.8);
 g.b('forend_pad','rubber',[13.5,28],[7,7.4],1.6);
 g.b('swivel_stud','steel',[24,24.8],[6,7],0.3);
 g.b('floorplate','steel',[15,20],[7,8.4],1.3);
 g.b('mag_box','park',[15.2,19.8],[7.8,10.6],1.2);
 g.b('trigger_guard','steel',[12.8,16.2],[8.6,9.4],0.9);
 g.b('trigger_guard_rear','steel',[12.8,13.6],[8.6,11],0.9);
 g.b('trigger','steel',[14,14.7],[9,11],0.3);
 g.d('receiver','park',[13,23],[11,14.5],1.7,[
  ['r','sn',[16,21],[12.4,14],C.dk],['r','sn',[16.2,20.8],[12.4,12.7],C.lt],['r','south',[19,19.6],[11.4,11.8],C.lt],
  ['r','sn',[13.4,15.2],[11.4,11.7],C.seam],['r','sn',[22.4,22.7],[11,14.5],C.seam],['sh','sn',[13,23],[14.1,14.5],10]]);
 g.b('receiver_bridge','park',[14.5,15.8],[14.5,15.2],1);
 g.b('bolt_body','steel',[11.2,13.2],[12.2,13.8],0.7);
 g.b('bolt_shroud','blued',[9.8,11.4],[12.2,13.8],0.9);
 g.b('bolt_stem','steel',[16.6,17.6],[12.4,13],[1.7,4]);
 g.d('bolt_knob','park',[16.2,18],[12,13.4],[3.9,5.2],[['grid','south',[16.4,17.8],[12.2,13.2],0.5,0.5,0.25,0.5,C.dk]]);
 g.b('safety','steel',[11,12],[13.8,14.4],[-0.3,0.3]);
 g.r('barrel','blued',[23,36],11.95,0.65);
 g.r('barrel_heavy','blued',[23,31],12,0.85);
 g.b('muzzle_crown','steel',[35.2,36],[11.2,12.8],0.8);
 // integral scope
 g.b('ring_rear','black',[14.2,15.4],[14.3,16.9],1.1);
 g.b('ring_front','black',[21,22.2],[14.3,16.9],1.1);
 g.r('scope_tube','black',[11.5,24],17.4,1.0);
 g.r('scope_ocular','black',[9.8,11.5],17.4,1.3);
 g.r('scope_ocular_cap','rubber',[9.2,9.8],17.4,1.45);
 g.r('scope_objective','black',[24,27.5],17.4,1.65);
 g.d('scope_lens','glass',[27.5,27.9],[16.4,18.4],1.0,[['r','east',[-0.9,0.9],[16.5,18.3],[110,160,210,255]],['r','east',[-0.7,-0.2],[17.6,18.2],C.glint],['r','east',[-0.2,0.2],[17.2,17.6],C.glint],['r','east',[0.3,0.9],[16.5,17],[40,70,110,255]]]);
 g.d('scope_ocular_lens','glass',[9,9.2],[16.5,18.3],0.9,[['r','west',[-0.8,0.8],[16.6,18.2],[70,110,160,255]],['r','west',[-0.05,0.05],[16.6,18.2],C.dk],['r','west',[-0.8,0.8],[17.35,17.45],C.dk]]);
 g.d('scope_turret_top','black',[17,18.6],[18.4,19.6],0.8,[['grid','sn',[17.2,18.4],[18.6,19.4],0.4,0.4,0.2,0.4,C.tick],['grid','up',[17.2,18.4],[-0.7,0.7],0.4,1.4,0.2,0.5,C.tick]]);
 g.d('scope_turret_side','black',[17,18.6],[16.9,17.9],[1,2],[['grid','south',[17.2,18.4],[17.1,17.8],0.4,1,0.2,0.4,C.tick]]);
 g.b('scope_power_ring','knurl',[13,14],[16.2,18.6],[-1.15,1.15]);
 g.b('scope_band_front','knurl',[22.6,23.4],[16.3,18.5],[-1.1,1.1]);
 g.save({muzzle:[36,12,8],eject:[18.5,13.2,9.8],optic:[18,18.4,8],muzzleAttach:[36,12,8],underbarrel:[22,6.6,8],magazine:[17.5,7,8],
  transforms:transforms(11,36,[-10,0,-6,0.5],FP,TP,GR)});
})();

// ============ Barrett M82 ============ length 46
(()=>{const g=new Gun('barrett');g.flat=new Set(['park']);
 g.d('butt_pad','rubber',[0,1.5],[7,19.5],1.6,[['grid','sn',[0.2,1.3],[7.5,19],1,1.2,0.5,0.4,C.dk]]);
 g.b('stock_tube','poly',[1.5,9.5],[12.5,17.2],1.1);
 g.b('stock_lower_strut','poly',[3,9.5],[10.5,12.5],0.9);
 g.b('stock_rear_cheek','poly',[2,8],[17.2,17.9],0.9);
 g.b('monopod_post','steel',[3,4.2],[7.5,10.5],0.4);
 g.b('monopod_foot','rubber',[2.6,4.6],[6.9,7.5],0.7);
 g.d('lower_receiver','park',[9.5,30],[10.5,15.2],1.9,[
  ['r','sn',[9.5,30],[15.0,15.2],C.seam],['r','sn',[24.2,24.5],[10.5,15.2],C.seam],
  ['r','sn',[12,12.8],[13,13.8],C.dk],['r','sn',[20.5,21.3],[12.2,13],C.dk],
  ['r','sn',[26.5,27.3],[12.2,13],C.dk],['r','sn',[13.6,18.6],[11.4,11.7],C.seam]]);
 g.b('pistol_grip','rubber',[11.5,13.8],[4.5,12.2],1.1,['z',-15,[12.6,10.5,8]]);
 g.b('trigger_guard','poly',[15,19.5],[8.8,9.7],0.9);
 g.b('trigger_guard_front','poly',[18.7,19.7],[8.8,10.5],0.9);
 g.b('trigger','steel',[16.2,17],[9.2,10.5],0.3);
 // magazine protrudes ~1/3 receiver height below receiver, forward of grip/guard
 g.b('mag_well','park',[21.5,29.5],[9.4,10.6],1.75);
 g.d('mag','park',[21.8,29.2],[7.0,10.2],1.55,[['grid','sn',[22.2,28.8],[7.4,9.6],3,1.4,3,0.5,C.seam],['r','sn',[22,29],[7.0,7.25],C.seam]]);
 g.b('mag_base','poly',[21.5,29.5],[6.6,7.0],1.7);
 g.d('upper_receiver','park',[9.5,27.5],[15.2,19.5],2,[
  ['r','sn',[14,19],[16.5,18.5],C.dk],
  ['r','sn',[11.6,12.1],[15.3,19.3],C.seam],['r','sn',[23.4,23.9],[15.3,19.3],C.seam],
  ['r','sn',[10,10.7],[16,16.7],C.dk],['r','sn',[26,26.7],[16,16.7],C.dk],['r','sn',[9.5,27.5],[19.3,19.5],C.seam]]);
 g.b('upper_rear_cap','poly',[8.8,9.5],[15.2,19.2],1.9);
 g.b('charging_handle','steel',[16,18.5],[17,18],[2,3.6]);
 g.b('charging_knob','poly',[16.5,18.5],[16.8,18.3],[3.5,4.3]);
 g.b('safety','steel',[11,12.4],[14.4,15.2],[1.9,2.3]);
 g.b('top_rail','rail',[10,34],[19.5,20.3],0.9);
 g.r('shroud_core','gm',[27.5,38],17.1,2.05);
 for(let i=0;i<5;i++){const x=27.7+i*2.1;g.r('shroud_flute'+i,'park',[x,x+1.3],17.1,2.5);}
 g.r('shroud_front_ring','steel',[37.4,38.4],17.1,2.45);
 g.r('barrel','blued',[38.4,43],17,0.85);
 g.r('brake_core','steel',[42,46],17,1.2);
 g.d('brake_chamber1','steel',[41.8,43.8],[14.6,19.2],2.3,[
  ['r','sn',[42.2,43.4],[15.2,18.6],C.hole],['r','sn',[41.8,43.8],[14.6,14.9],C.seam]]);
 g.d('brake_chamber2','steel',[44.4,46],[14.6,19.2],2.3,[
  ['r','sn',[44.8,45.6],[15.2,18.6],C.hole],['r','sn',[44.4,46],[14.6,14.9],C.seam]]);
 g.b('brake_top_fin','steel',[42.2,45.8],[19.2,19.7],0.6);
 g.b('handle_post_rear','steel',[28.5,29.6],[19.5,22.4],0.5);
 g.b('handle_post_front','steel',[34,35.1],[19.5,22.4],0.5);
 g.b('handle_bar','rubber',[28.5,35.1],[22.4,23.3],0.7);
 g.b('bipod_pivot','steel',[35.2,37.2],[13.6,15],[-2.7,2.7]);
 g.mirror('bipod_leg','park',[28,36],[13.2,14.6],[2.1,3.0]);
 g.mirror('bipod_foot','rubber',[27.2,28],[13,14.8],[2,3.1]);
 g.b('ring_rear','black',[13.2,14.4],[20.1,22],1.1);
 g.b('ring_front','black',[22.5,23.7],[20.1,22],1.1);
 g.r('scope_tube','black',[11.5,25],22.85,1.15);
 g.r('scope_ocular','black',[9.8,11.5],22.85,1.45);
 g.r('scope_ocular_cap','rubber',[9.2,9.8],22.85,1.55);
 g.r('scope_objective','black',[25,28],22.85,1.85);
 g.d('scope_lens','glass',[28,28.4],[21.5,24.2],1.2,[['r','east',[-1.1,1.1],[21.6,24.1],[110,160,210,255]],['r','east',[-0.9,-0.3],[23.2,24],C.glint],['r','east',[0,0.4],[22.8,23.2],C.glint]]);
 g.d('scope_ocular_lens','glass',[9,9.2],[21.7,24],1.1,[['r','west',[-1,1],[21.8,23.9],[70,110,160,255]],['r','west',[-0.05,0.05],[21.8,23.9],C.dk],['r','west',[-1,1],[22.8,22.9],C.dk]]);
 g.d('scope_turret','black',[17.5,19.2],[24,25.2],0.8,[['grid','sn',[17.7,19],[24.2,25],0.4,0.4,0.2,0.4,C.tick],['grid','up',[17.7,19],[-0.6,0.6],0.4,1.2,0.2,0.5,C.tick]]);
 g.b('scope_turret_side','black',[17.5,19.2],[22.2,23.4],[1.1,2.2]);
 g.b('scope_band','knurl',[14.8,16,],[21.5,24.2],[-1.2,1.2]);
 g.save({muzzle:[46,17,8],eject:[16.5,17.5,10],optic:[18,20.3,8],muzzleAttach:[46,17,8],underbarrel:[31,13.2,8],magazine:[25.5,6.6,8],
  transforms:transforms(13,46,[-10,0,-5,0.4],[0.1,-0.1,-0.2,0,90,0,0.4],[-0.6,0.05,-0.35,0,90,-10,0.4],[0,0,0,0.38])});
})();

// ============ M249 ============ length 33
(()=>{const g=new Gun('m249');
 g.b('butt_pad','rubber',[0,1],[8,15.5],1.5);
 g.b('stock_top','poly',[1,9.5],[12.7,15],1.3);
 g.b('stock_bottom','poly',[1,9.5],[8.6,10.4],1.3);
 g.b('stock_rear_web','poly',[1,2.6],[10.4,12.7],1.3);
 g.b('stock_front_web','poly',[7.8,9.5],[10.4,12.7],1.3);
 g.b('stock_cheek','poly',[2,8],[15,15.7],1);
 g.d('receiver','park',[9.5,21],[11,16],1.9,[
  ['r','sn',[14.5,19],[12,14.5],C.dk],['r','south',[14.5,19],[12,12.4],C.lt],
  ['r','sn',[11.6,12.1],[11.1,15.9],C.seam],['r','sn',[19.4,19.9],[11.1,15.9],C.seam],
  ['r','sn',[10.2,10.8],[12.2,12.8],C.dk],['r','sn',[10.4,10.6],[12.4,12.6],C.lt],['r','sn',[12.4,15],[11.4,11.7],C.seam],
  ['grid','sn',[12.6,14.8],[15.2,15.8],0.7,1,0.4,0.2,C.tick],['sh','sn',[9.5,21],[15.6,16],10]]);
 g.b('receiver_rear','park',[9.5,11,],[16,16.6],1.4);
 g.d('feed_cover','olive',[11.5,19.5],[16,17.6],1.7,[
  ['r','sn',[12.4,12.8],[16,17.6],C.seam],['r','sn',[18.2,18.6],[16,17.6],C.seam],['r','sn',[14,17],[16.5,16.9],C.seam],
  ['r','sn',[11.6,12.2],[16.3,16.9],C.lt],['r','sn',[18.8,19.4],[16.3,16.9],C.lt],['r','up',[14.5,16.5],[-1.2,1.2],C.seam],['sh','up',[11.5,19.5],[-1.7,1.7],10]]);
 g.b('feed_cover_latch','steel',[19.5,20.5],[16.2,17.2],0.6);
 g.b('top_rail','rail',[12.5,18.5],[17.6,18.2],0.8);
 g.b('rear_sight','park',[10,11.4],[16.6,17.8],0.6);
 g.b('feed_tray','steel',[14,19],[10.6,11],[-1.6,2.6]);
 g.b('charging_handle','steel',[16,19],[13.3,14.3],[1.9,3.4]);
 g.b('charging_knob','poly',[16.5,18.5],[13.1,14.5],[3.3,4]);
 g.b('pistol_grip','rubber',[10.5,13.5],[4.8,12.6],1.4,['z',-12,[12,11,8]]);
 g.b('trigger_guard','poly',[13.5,17.5],[9.4,10.4],0.9);
 g.b('trigger_guard_rear','poly',[10.8,11.8],[9.4,11],0.9);
 g.b('trigger','steel',[13.8,14.5],[9.6,11],0.3);
 // ammo box: cloth weave + strap
 g.d('ammo_box','olive',[15,22.5],[3.3,10.6],2.5,[
  ['grid','sn',[15.2,22.3],[3.5,10.2],2,1,0.5,0.5,[0,0,0,40]],['grid','sn',[15.2,22.3],[3.5,10.2],1,2,0.4,1,[0,0,0,28]],
  ['r','sn',[18.5,19.5],[3.3,10.6],[70,60,40,255]],['r','sn',[18.2,19.8],[7.2,8.2],C.lt],['r','south',[15,22.5],[10.2,10.6],C.seam],['r','sn',[15,22.5],[3.3,3.6],C.seam],
  ['r','south',[15.6,16.2],[6,6.5],C.dk]],{faces:['east','west']});
 g.b('box_collar','park',[14.5,21.2],[10.2,11.3],2.2);
 g.b('ammo_box_lid','olive',[14.8,22.7],[10.1,10.6],2.6);
 g.d('belt','brass',[15.5,20.5],[8.2,11],[1.9,2.9],[
  ['grid','south',[15.6,20.4],[8.3,10.9],1.2,1.5,1.0,1.3,[210,170,70,255]],['grid','south',[15.6,20.4],[8.3,10.9],1.2,1.5,0.2,1.3,C.dk],['grid','south',[15.6,20.4],[8.9,10.9],1.2,1.5,1.0,0.3,C.lt]],{noedge:true});
 g.b('belt_feed','steel',[20,21],[10.8,12],[1.9,2.7]);
 g.d('handguard','poly',[21,27],[11.4,15.8],1.7,[['grid','sn',[21.8,26.2],[12.4,15],1.0,0.9,0.5,0.55,C.hole],['r','sn',[21,27],[11.4,11.7],C.seam]]);
 g.b('handguard_shield','poly',[21,27],[15.8,16.4],1.1);
 g.b('gas_tube','steel',[21,28.5],[16.4,17.2],0.5);
 g.d('gas_regulator','knurl',[25.5,27.5],[16.4,17.8],0.9,[['grid','sn',[25.7,27.3],[16.6,17.6],0.5,1,0.25,1,C.dk]]);
 g.r('barrel','blued',[27,33],14,0.8);
 g.r('flash_hider','park',[31.2,33],14,1.2);
 g.b('front_sight_post','park',[28.2,28.9],[17.8,19],0.25);
 g.b('carry_handle_post_rear','steel',[29,29.8],[14.8,17.2],[-0.5,0.5]);
 g.b('carry_handle_bar','rubber',[28.4,31.6],[17.2,18.1],0.7);
 g.b('carry_handle_post_front','steel',[30.8,31.6],[14.8,17.2],[-0.5,0.5]);
 g.b('swivel','steel',[26.4,27.4],[10.4,11.6],0.3);
 g.b('bipod_pivot','steel',[25.5,27],[10.2,11.4],[-2,2]);
 g.mirror('bipod_leg','park',[20.5,26.5],[10,11.2],[1.5,2.4]);
 g.mirror('bipod_foot','rubber',[19.5,20.5],[9.9,11.3],[1.5,2.5]);
 g.save({muzzle:[33,14,8],eject:[16.5,13.2,6],optic:[16,18.2,8],muzzleAttach:[33,14,8],underbarrel:[24,11.4,8],magazine:[18.7,3.3,8],
  transforms:transforms(12,33,[-10,0,-6,0.52],FP,TP,GR)});
})();

// ============ RPG-7 ============ tube 0..25, warhead to 38.5
(()=>{const g=new Gun('rpg7');
 g.r('venturi_1','blued',[0,1.5],12,2.35);
 g.r('venturi_2','blued',[1.5,3],12,1.95);
 g.r('venturi_3','blued',[3,5],12,1.55);
 g.r('venturi_lip','steel',[0,0.4],12,2.5);
 g.r('venturi_ring','steel',[1.4,1.7],12,2.45);
 g.r('venturi_ring2','steel',[2.9,3.2],12,2.05);
 g.r('tube_rear','blued',[5,9],12,1.1);
 g.d('heat_guard','wood',[9,17.5],[10.8,13.2],1.6,[['grain','sn',3,20,7,-26],['grain','sn',8,14,5,18],['grain','up',4,14,6,-24],['r','sn',[9,17.5],[10.8,11],C.seam]]);
 g.d('heat_guard_cap_top','wood',[9,17.5],[13.2,13.6],1.0,[['grain','up',5,8,6,-24]]);
 g.b('heat_guard_cap_bottom','wood',[9,17.5],[10.4,10.8],1.0);
 g.b('heat_guard_ring_f','steel',[17.5,18.1],[10.4,13.6],1.65);
 g.b('heat_guard_ring_r','steel',[8.4,9],[10.4,13.6],1.65);
 g.r('tube_front','blued',[18.1,24],12,1.1);
 g.r('muzzle_flare','blued',[24,25],12,1.45);
 g.r('muzzle_lip','steel',[24.8,25.4],12,1.55);
 g.d('grip_front','wood',[11.5,13.7],[5,10.4],1.2,[['grain','sn',2,7,3,-22,],['vgrain','sn',6,6,3,16]]);
 g.b('grip_front_cap','steel',[11.3,13.9],[4.5,5],1.3);
 g.b('grip_rear','wood',[15.5,18.2],[5.2,11.6],1.2,['z',-12,[16.8,10.4,8]]);
 g.b('grip_rear_cap','steel',[15.5,18.1],[4.7,5.2],1.3,['z',-12,[16.8,10.4,8]]);
 g.b('trigger_housing','blued',[13.7,16.5],[9.4,10.4],1.0);
 g.b('trigger_guard','blued',[14,18.6],[8.6,9.4],0.8);
 g.b('trigger_guard_front','blued',[17.8,18.6],[8.6,10.4],0.8);
 g.b('trigger','steel',[16,16.7],[8.9,10.4],0.3);
 g.b('hammer_housing','blued',[13.7,16.5],[13.6,14.3],0.9);
 g.b('rear_sight_post','steel',[10.5,11.3],[13.6,14.6],0.3);
 g.b('front_sight_post','steel',[22,22.8],[13.1,14.3],0.25);
 g.b('swivel','steel',[8,8.8],[9.8,10.8],0.3);
 g.b('optic_mount','steel',[12.5,15],[13.6,14.2],[-3,0]);
 g.b('optic_bracket','steel',[13.2,14.4],[13.1,13.6],[-0.5,0.4]);
 g.r('optic_body','black',[11,18],15.2,1.0,-2.3);
 g.d('optic_ocular','black',[10.2,11],[14.4,16],[-3.1,-1.5],[['r','west',[-3.0,-1.6],[14.5,15.9],[60,100,150,255]],['r','west',[-2.3,-2.2],[14.5,15.9],C.dk],['r','west',[-3,-1.6],[15.15,15.25],C.dk]]);
 g.d('optic_lens','glass',[17.9,18.4],[14.4,16],[-3.1,-1.5],[['r','east',[-3,-1.6],[14.5,15.9],[110,160,210,255]],['r','east',[-2.9,-2.4],[15.3,15.8],C.glint],['r','east',[-2.3,-2.2],[14.5,15.9],[40,40,60,255]],['r','east',[-3,-1.6],[15.15,15.25],[40,40,60,255]]]);
 // PG-7 warhead (all elements prefixed warhead)
 g.r('warhead_stem','warhead',[24.8,26.8],12,0.7);
 g.r('warhead_taper','warhead',[26.8,28],12,1.2);
 g.r('warhead_body','warhead',[28,31.5],12,1.7);
 g.r('warhead_band','orange',[29.4,30],12,1.78);
 g.r('warhead_seam1','black',[28.0,28.25],12,1.76);
 g.r('warhead_seam2','black',[31.2,31.45],12,1.76);
 g.r('warhead_ogive1','warhead',[31.5,33.5],12,1.35);
 g.r('warhead_ogive2','warhead',[33.5,35.5],12,0.95);
 g.r('warhead_cone','warhead',[35.5,37.5],12,0.55);
 g.r('warhead_fuse_band','steel',[36.2,36.5],12,0.6);
 g.r('warhead_tip','orange',[37.5,38.5],12,0.3);
 g.save({muzzle:[38.5,12,8],eject:[0,12,8],optic:[14,16.2,5],muzzleAttach:[25.4,12,8],underbarrel:[12.5,10.4,8],magazine:[25,12,8],
  transforms:transforms(15,38,[-10,0,-8,0.45],[0.0,0.1,-0.3,0,90,0,0.5],[-0.6,0.15,-0.35,0,90,-10,0.5],[0,0,0,0.5])});
})();
