// STAGED proportion-corrected generator for model agent B guns. Writes ONLY under tools/proportion/staged/assets/modernarsenal.
// node tools/proportion/gen-b.staged.js   (element names, mount-point keys, axes: unchanged; geometry rebuilt from real-photo measurements)
'use strict';
const {Gun,C}=require('./lib.staged');
const mk=(B)=>({B,Y:(a,b)=>[B+a,B+b],y:(v)=>B+v});

// ============ SCAR-H ============ 965 mm = 31 u; (photo-measured heights relative to bore)
(()=>{const {B,Y,y}=mk(6.2);const g=new Gun('scarh');
 g.b('stock_pad','rubber',[0,0.5],Y(-3.8,1.0),1.0);
 g.d('stock_upper','tan',[0.5,8.6],Y(-1.0,1.2),0.85,[['r','sn',[4.5,4.8],Y(-1.0,1.2),C.seam],['r','sn',[6.6,6.9],Y(-1.0,1.2),C.seam],['r','sn',[0.5,8.6],Y(1.0,1.2),[255,255,255,25]]]);
 g.b('stock_cheek','tan',[1.5,6],Y(1.2,1.5),0.5);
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
  ['r','sn',[12.6,12.9],Y(-0.8,1.2),C.seam],['r','sn',[19.6,19.9],Y(-0.8,1.2),C.seam],
  ['r','south',[14,18],Y(-0.1,0.9),C.dk],['r','south',[14.2,15.0],Y(0.3,0.6),C.brass],
  ['r','south',[16.5,22.6],Y(0.55,0.8),C.dk],
  ['r','sn',[9.4,12],Y(0.6,0.7),C.seam],['r','sn',[20.4,22.6],Y(-0.6,-0.4),C.seam],['r','sn',[10,10.5],Y(0.1,0.4),C.lt]]);
 g.b('upper_rear','tan',[8.6,9.8],Y(-0.5,1.3),1.1);
 g.b('charging_handle','steel',[16.5,18.5],Y(0.5,0.8),[1.05,1.9]);
 g.b('charging_knob','poly',[17.4,18.6],Y(0.35,0.95),[1.8,2.2]);
 g.ribs('top_rail','rail',[8.6,28.2],Y(1.2,1.75),0.5,1.0,0.5,0.35);
 g.b('rail_rear_sight','park',[8.7,9.7],Y(1.55,2.2),0.4);
 g.b('rear_sight_ring','park',[9.1,9.4],Y(2.2,2.6),[-0.3,0.3]);
 g.d('handguard','tan',[19.5,27.7],Y(-0.95,1.2),1.1,[['grid','sn',[20.4,27.2],Y(-0.4,0.8),1.5,1,0.6,1.2,C.dk],['r','sn',[19.5,27.7],Y(-0.95,-0.85),C.seam]]);
 g.b('handguard_lower','tan',[17.5,19.5],Y(-0.95,-0.8),0.9);
 g.ribs('rail_bottom','rail',[21,27.2],Y(-1.5,-0.95),0.5,1.0,0.5,0.25);
 g.b('rail_side_r','rail',[21,27.2],Y(0.1,0.6),[1.1,1.4]);
 g.b('rail_side_l','rail',[21,27.2],Y(0.1,0.6),[-1.4,-1.1]);
 g.r('barrel','gm',[27.7,29.8],B,0.33);
 g.b('gas_block','park',[26.4,27.9],Y(1.2,1.7),0.35);
 g.b('front_sight_post','park',[26.7,27.1],Y(1.7,2.7),0.15);
 g.r('flash_hider','park',[29.8,31.6],B,0.5);
 g.b('flash_slot_t','blued',[30.1,31.3],Y(0.5,0.65),0.15);
 g.b('sling_loop','steel',[21,21.5],Y(-1.5,-0.9),0.25);g.b('sling_loop_a','steel',[21,22],Y(-1.75,-1.5),0.25);g.b('sling_loop_b','steel',[21.5,22],Y(-1.75,-0.9),0.25);
 g.b('mag_catch_pin','steel',[15.5,16.0],Y(-2.0,-1.5),[1.0,1.3]);g.b('selector_pad','poly',[10.4,10.9],Y(-1.3,-0.9),[1.4,1.7]);
 g.b('sling_loop_rear','steel',[8.7,9.3],Y(-0.5,0.5),[-1.3,-1.1]);
 g.save({muzzle:[31.6,B,8],eject:[16,y(0.4),9.05],optic:[18,y(1.55),8],muzzleAttach:[31.6,B,8],underbarrel:[24,y(-1.35),8],magazine:[15,y(-5.7),8]});
})();

// ============ Remington 870 ============ 20" barrel, ~1.02 m = 32.5 u
(()=>{const {B,Y,y}=mk(7.0);const g=new Gun('r870');g.flat=new Set(['wood','blued']);
 const GR=(seed)=>[['grain','sn',seed,14,8,-20],['grain','sn',seed+3,8,6,12]];
 g.b('recoil_pad','rubber',[0,0.8],Y(-5.0,-1.5),0.65);
 g.d('stock_butt','wood',[0.8,3.2],Y(-5.0,-1.45),0.65,GR(3));
 g.d('stock_heel','wood',[3.2,6],Y(-3.5,-1.05),0.62,GR(5));
 g.d('stock_neck','wood',[6,8.4],Y(-2.9,-0.7),0.6,GR(8));
 g.d('stock_wrist','wood',[8.4,10.2],Y(-2.0,-0.45),0.55,GR(11));
 g.b('sling_stud','steel',[1.6,2.0],Y(-5.1,-4.7),0.15);
 g.d('receiver','blued',[10.2,16.2],Y(-1.3,0.4),0.55,[
  ['r','sn',[11.4,14.6],Y(-0.2,0.2),[0,0,0,170]],['r','sn',[10.2,16.2],Y(-1.3,-1.2),C.seam],['r','sn',[15.6,15.8],Y(-1.3,0.4),C.seam]]);
 g.b('receiver_top','blued',[10.6,15.8],Y(0.4,0.5),0.25);
 g.b('rear_sight','blued',[15.2,15.9],Y(0.5,0.75),0.15);
 g.b('loading_port','black',[11.8,14.8],Y(-1.35,-1.25),0.35);
 g.b('safety_button','steel',[11.4,12.2],Y(0.1,0.5),[-0.2,0.2]);
 g.b('trigger_plate','black',[10.8,13.4],Y(-1.7,-1.3),0.35);
 g.b('guard_bottom','black',[11,14.2],Y(-2.3,-2.05),0.3);
 g.b('guard_rear','black',[11,11.3],Y(-2.3,-1.5),0.3);
 g.b('guard_front','black',[13.9,14.2],Y(-2.3,-1.5),0.3);
 g.b('trigger','steel',[12.3,12.55],Y(-2.0,-1.3),0.15);
 g.b('action_bar_r','steel',[16.2,20.8],Y(-0.7,-0.4),[0.3,0.5]);
 g.b('action_bar_l','steel',[16.2,20.8],Y(-0.7,-0.4),[-0.5,-0.3]);
 g.r('barrel','blued',[16.2,32.5],B,0.3);
 g.r('mag_tube','blued',[16.2,30],y(-0.85),0.27);
 g.b('mag_cap','steel',[30,30.7],Y(-1.3,-0.4),0.35);
 g.d('forend','wood',[17.4,24.2],Y(-1.7,-0.1),0.7,[
  ['grid','sn',[18.0,23.6],Y(-1.5,-0.3),1.0,3,0.4,3,[25,12,4,150]],['grain','sn',21,6,3,-14],['r','sn',[17.4,24.2],Y(-1.7,-1.6),C.seam]]);
 for(let i=0;i<6;i++){g.b('forend_ridge_r'+i,'wood',[18.0+i*1.0,18.5+i*1.0],Y(-1.5,-0.3),[0.7,0.95]);g.b('forend_ridge_l'+i,'wood',[18.0+i*1.0,18.5+i*1.0],Y(-1.5,-0.3),[-0.95,-0.7]);}
 g.b('forend_cap_r','steel',[17.1,17.5],Y(-1.8,0.0),0.75);
 g.b('forend_cap_f','steel',[24.0,24.4],Y(-1.75,-0.05),0.72);
 g.b('barrel_band','steel',[29.3,29.8],Y(-0.4,0.4),0.45);
 g.b('swivel_front','steel',[29.4,29.8],Y(-1.2,-0.4),0.15);
 g.b('front_bead','chrome',[31.9,32.3],Y(0.2,0.7),0.12);
 g.b('muzzle_ring','steel',[31.9,32.5],Y(-0.35,0.35),0.4);
 g.save({muzzle:[32.5,B,8],eject:[13,y(0.0),8.55],optic:[13,y(0.5),8],muzzleAttach:[32.5,B,8],underbarrel:[21,y(-1.7),8],magazine:[13,y(-1.3),8]});
})();

// ============ SPAS-12 ============ 1041 mm = 33.3 u, extended folding stock
(()=>{const {B,Y,y}=mk(7.6);const g=new Gun('spas12');
 g.b('butt_plate','rubber',[0,0.9],Y(-3.7,-0.9),0.9);
 // stock arm: stepped slope from receiver rear down to the butt plate
 g.b('stock_tube_top_r','blued',[3.6,8.9],Y(-0.8,-0.1),[0.2,0.6]);
 g.b('stock_tube_top_l','blued',[3.6,8.9],Y(-0.8,-0.1),[-0.6,-0.2]);
 g.b('stock_tube_low_r','blued',[0.9,6.2],Y(-1.95,-1.0),[0.2,0.6]);
 g.b('stock_tube_low_l','blued',[0.9,6.2],Y(-1.95,-1.0),[-0.6,-0.2]);
 g.b('stock_brace_r','blued',[0.9,3.6],Y(-1.35,-0.8),[0.2,0.6]);
 g.b('stock_brace_l','blued',[0.9,3.6],Y(-1.35,-0.8),[-0.6,-0.2]);
 g.b('stock_cross','blued',[6.1,6.6],Y(-1.2,-0.3),0.6);
 g.b('arm_hook_post','blued',[0.2,0.8],Y(-4.8,-3.7),0.3);
 g.b('arm_hook','blued',[0.2,3.6],Y(-5.3,-4.8),0.3);
 g.b('arm_hook_tip','blued',[3.1,3.6],Y(-4.8,-3.7),0.3);
 g.b('stock_hinge','steel',[8.2,9.0],Y(-1.2,0.55),0.8);
 g.d('receiver','poly',[8.9,15.3],Y(-0.9,0.55),0.8,[
  ['r','sn',[11.6,14.4],Y(-0.35,0.2),C.dk],['r','sn',[12.0,12.5],Y(-0.2,0.0),C.brass],
  ['r','sn',[8.9,15.3],Y(0.35,0.45),C.seam],['r','sn',[14.6,14.9],Y(-0.9,0.35),C.seam]]);
 g.b('receiver_top','poly',[9.4,15,],Y(0.55,0.7),0.4);
 g.b('rear_sight','poly',[14.0,14.7],Y(0.5,1.1),0.25);
 g.b('safety_cross','steel',[10.4,11.0],Y(0.2,0.5),[-0.9,0.9]);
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
 g.d('shield','alu',[18.0,25.4],Y(0.3,0.85),0.6,[
  ['grid','sn',[18.5,25.0],Y(0.45,0.75),0.9,0.3,0.45,0.2,C.hole],
  ['grid','up',[18.5,25.0],[-0.4,0.4],0.9,0.5,0.45,0.25,C.hole]],{k:3});
 g.b('shield_rail','poly',[18.0,25.4],Y(0.1,0.3),0.4);
 g.b('shield_end','blued',[25.4,25.9],Y(-0.2,0.85),0.5);
 g.b('front_sight','blued',[28.3,28.8],Y(0.3,1.3),0.15);
 g.b('swivel','steel',[30.9,31.3],Y(-1.2,-0.4),0.15);
 g.save({muzzle:[33.3,B,8],eject:[12,y(0.0),8.8],optic:[12,y(0.7),8],muzzleAttach:[33.3,B,8],underbarrel:[21,y(-1.9),8],magazine:[11,y(-0.9),8]});
})();

// ============ M40A3 ============ 1124 mm = 36 u, McMillan A4-style stock, 3-12x scope ~0.36 m
(()=>{const {B,Y,y}=mk(4.6);const g=new Gun('m40a3');
 const fleck=[['noise','sn',11,0.12,16]];
 g.b('butt_pad','rubber',[0,1.0],Y(-3.2,1.3),0.9);
 g.d('stock_rear','olive',[1.0,5],Y(-2.7,1.1),0.9,[...fleck,['r','sn',[2.4,2.8],Y(-1,0),C.dk]]);
 g.b('stock_cheek','olive',[1.5,6.5],Y(1.1,1.5),0.5);
 g.d('stock_mid','olive',[5,13.5],Y(-1.9,0.3),0.85,fleck);
 g.b('pistol_grip','rubber',[8.6,11.6],Y(-4.0,-0.2),0.75,['z',-12,[10.1,y(-0.2),8]]);
 g.d('forend','olive',[13.5,27.5],Y(-1.7,-0.1),0.85,[...fleck,['r','sn',[17,21],Y(-1.2,-1.0),C.seam]]);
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
  ['r','sn',[16,21],Y(-0.15,0.4),C.dk],['r','south',[19,19.6],Y(-0.8,-0.5),C.lt],['r','sn',[22,22.3],Y(-0.9,0.65),C.seam],['r','sn',[13.4,15.2],Y(-0.8,-0.6),C.seam]]);
 g.b('receiver_bridge','park',[15,16.5],Y(0.65,1.0),0.45);
 g.b('bolt_body','steel',[10.5,13],Y(-0.4,0.3),0.35);
 g.b('bolt_shroud','blued',[9,10.5],Y(-0.4,0.35),0.4);
 g.b('bolt_stem','steel',[17,17.7],Y(0.0,0.25),[0.6,2.3]);
 g.d('bolt_knob','park',[16.6,18],Y(-0.25,0.5),[2.2,3.0],[['grid','south',[16.8,17.8],Y(-0.1,0.4),0.4,0.4,0.2,0.4,C.dk]]);
 g.b('safety','steel',[10.4,11.4],Y(0.3,0.6),[-0.2,0.2]);
 g.r('barrel','blued',[22.5,36],B,0.38);
 g.r('barrel_heavy','blued',[22.5,31],B,0.48);
 g.b('muzzle_crown','steel',[35.3,36],Y(-0.46,0.46),0.46);
 const sy=1.9;
 g.b('ring_rear','black',[14.3,15.2],Y(0.65,sy),0.45);
 g.b('ring_front','black',[20.6,21.5],Y(0.65,sy),0.45);
 g.r('scope_tube','black',[11.5,23],y(sy),0.5);
 g.r('scope_ocular','black',[9.3,11.5],y(sy),0.7);
 g.r('scope_ocular_cap','rubber',[8.8,9.3],y(sy),0.78);
 g.r('scope_objective','black',[23,26.5],y(sy),0.95);
 g.d('scope_lens','glass',[26.5,26.9],Y(sy-0.85,sy+0.85),0.85,[['r','east',[-0.8,0.8],Y(sy-0.8,sy+0.8),[110,160,210,255]],['r','east',[-0.6,-0.2],Y(sy+0.2,sy+0.7),C.glint],['r','east',[0,0.3],Y(sy-0.2,sy+0.1),C.glint]]);
 g.d('scope_ocular_lens','glass',[8.6,8.8],Y(sy-0.55,sy+0.55),0.55,[['r','west',[-0.5,0.5],Y(sy-0.5,sy+0.5),[70,110,160,255]],['r','west',[-0.03,0.03],Y(sy-0.5,sy+0.5),C.dk]],{k:2});
 g.d('scope_turret_top','black',[16.8,18],Y(sy+0.45,sy+0.95),0.4,[['grid','sn',[17,17.8],Y(sy+0.5,sy+0.9),0.4,0.4,0.2,0.4,C.tick]]);
 g.d('scope_turret_side','black',[16.8,18],Y(sy-0.3,sy+0.3),[0.45,0.95],[['grid','south',[17,17.8],Y(sy-0.2,sy+0.2),0.4,0.4,0.2,0.4,C.tick]]);
 g.b('scope_power_ring','knurl',[12.6,13.4],Y(sy-0.58,sy+0.58),0.58);
 g.b('scope_band_front','knurl',[21.8,22.4],Y(sy-0.58,sy+0.58),0.58);
 g.save({muzzle:[36,B,8],eject:[18.5,y(0.1),8.7],optic:[18,y(0.65),8],muzzleAttach:[36,B,8],underbarrel:[22,y(-2.0),8],magazine:[17.3,y(-1.9),8]});
})();

// ============ Barrett M82A1 ============ 1448 mm = 46.3 u
(()=>{const {B,Y,y}=mk(6.8);const g=new Gun('barrett');g.flat=new Set(['park']);
 g.d('butt_pad','rubber',[0,0.7],Y(-3.4,0.9),1.0,[['grid','sn',[0.1,0.6],Y(-3.2,0.7),1,0.4,0.5,0.2,C.dk]]);
 g.b('stock_tube','poly',[0.7,5.3],Y(-3.4,-2.9),0.5);
 g.b('stock_lower_strut','poly',[4.8,5.3],Y(-2.9,-0.9),0.5);
 g.b('stock_rear_cheek','poly',[1.5,5],Y(0.9,1.1),0.5);
 g.b('monopod_post','steel',[2,2.5],Y(-4.5,-2.9),0.25);
 g.b('monopod_foot','rubber',[1.6,2.9],Y(-5.0,-4.5),0.35);
 g.d('lower_receiver','park',[5.3,22.5],Y(-2.5,-0.9),1.1,[
  ['r','sn',[5.3,22.5],Y(-1.0,-0.9),C.seam],['r','sn',[12.6,12.9],Y(-2.5,-0.9),C.seam],
  ['r','sn',[7,7.5],Y(-1.9,-1.4),C.dk],['r','sn',[17,17.5],Y(-1.9,-1.4),C.dk],['r','sn',[20,20.5],Y(-1.9,-1.4),C.dk],['r','sn',[7,7.5],Y(-2.4,-2.3),C.seam]]);
 g.b('pistol_grip','rubber',[8.8,10.8],Y(-6.4,-2.2),0.6,['z',-15,[9.8,y(-2.2),8]]);
 g.b('trigger_guard','poly',[11,14.5],Y(-3.2,-2.9),0.35);
 g.b('trigger_guard_front','poly',[14.2,14.5],Y(-3.2,-2.4),0.35);
 g.b('trigger','steel',[11.9,12.2],Y(-2.9,-2.4),0.2);
 g.b('mag_well','park',[13,18.3],Y(-3.1,-2.4),1.2);
 g.d('mag','park',[13.3,18],Y(-6.2,-2.8),1.05,[['grid','sn',[13.6,17.7],Y(-5.9,-3.1),1.4,1.3,1.1,0.3,C.seam],['r','sn',[13.4,17.9],Y(-6.2,-6.05),C.seam]]);
 g.b('mag_base','poly',[13,18.3],Y(-6.5,-6.2),1.2);
 g.d('upper_receiver','park',[0.7,22.5],Y(-0.9,0.9),1.2,[
  ['r','sn',[9,14],Y(-0.4,0.5),C.dk],['r','sn',[9.2,13.8],Y(0.3,0.5),C.lt],['r','sn',[3.0,3.3],Y(-0.9,0.9),C.seam],['r','sn',[20.5,20.8],Y(-0.9,0.9),C.seam],
  ['r','sn',[1.5,2.0],Y(-0.3,0.2),C.dk],['r','sn',[0.7,22.5],Y(0.8,0.9),C.seam]]);
 g.b('upper_rear_cap','poly',[0,0.7],Y(0.9,1.1),0.9);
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
 g.b('brake_top_fin','steel',[42.5,46],Y(1.0,1.25),0.4);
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
 g.d('scope_ocular_lens','glass',[8.8,9.0],Y(sy-0.6,sy+0.6),0.6,[['r','west',[-0.55,0.55],Y(sy-0.55,sy+0.55),[70,110,160,255]],['r','west',[-0.03,0.03],Y(sy-0.55,sy+0.55),C.dk]],{k:2});
 g.d('scope_turret','black',[14,15],Y(sy+0.5,sy+1.0),0.4,[['grid','sn',[14.1,14.9],Y(sy+0.55,sy+0.95),0.4,0.4,0.2,0.4,C.tick]]);
 g.b('scope_turret_side','black',[14,15],Y(sy-0.3,sy+0.3),[0.55,1.15]);
 g.b('scope_band','knurl',[12.6,13.2],Y(sy-0.68,sy+0.68),0.68);
 g.save({muzzle:[46.3,B,8],eject:[12,y(0.3),9.2],optic:[13,y(1.3),8],muzzleAttach:[46.3,B,8],underbarrel:[27,y(-1.7),8],magazine:[15.6,y(-6.5),8]});
})();

// ============ M249 ============ 1040 mm = 33 u
(()=>{const {B,Y,y}=mk(6.8);const g=new Gun('m249');
 g.b('butt_pad','rubber',[0,0.7],Y(-5.3,-1.2),1.0);
 g.b('stock_top','poly',[0.7,4.2],Y(-5.2,-1.3),0.95);
 g.b('stock_bottom','poly',[4.2,6.4],Y(-4.3,-1.9),0.85);
 g.b('stock_rear_web','poly',[6.4,7.8],Y(-3.2,-1.2),0.8);
 g.b('stock_front_web','poly',[7.0,7.7],Y(-3.0,-1.0),0.8);
 g.b('stock_cheek','poly',[0.7,4.2],Y(-1.3,-1.0),0.5);
 g.d('receiver','park',[7.6,17.7],Y(-2.8,0.5),1.2,[
  ['r','sn',[12,15.5],Y(-1.1,-0.1),C.dk],['r','south',[12,15.5],Y(-1.1,-0.9),C.lt],
  ['r','sn',[9.4,9.9],Y(-2.8,0.5),C.seam],['r','sn',[15.9,16.4],Y(-2.8,0.5),C.seam],['r','sn',[8.2,9.0],Y(-1.9,-1.4),C.dk],['r','sn',[7.6,17.7],Y(-2.8,-2.7),C.seam]]);
 g.b('receiver_rear','park',[7.6,8.8],Y(0.5,1.0),0.5);
 g.d('feed_cover','olive',[12.6,17.7],Y(0.5,1.0),0.95,[
  ['r','sn',[13.4,13.7],Y(0.5,1.0),C.seam],['r','sn',[16.2,16.5],Y(0.5,1.0),C.seam],['r','up',[14.5,15.5],[-0.8,0.8],C.seam]]);
 g.b('feed_cover_latch','steel',[17.7,18.4],Y(0.3,0.9),0.45);
 g.ribs('top_rail','rail',[12.5,16.5],Y(1.0,1.5),0.5,1.0,0.5,0.25);
 g.b('rear_sight','park',[10,12],Y(0.5,1.1),0.5);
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
 g.b('front_sight_post','park',[26.2,26.9],Y(0.3,1.6),0.2);
 g.b('carry_handle_post_rear','steel',[17.5,17.8],Y(2.1,2.4),0.2);
 g.b('carry_handle_bar','rubber',[17.5,20.8],Y(2.4,2.8),0.4);
 g.b('carry_handle_post_front','steel',[20.5,20.8],Y(0.4,2.6),0.2);
 g.b('swivel','steel',[25.2,25.7],Y(-1.2,-0.7),0.15);
 g.b('bipod_pivot','steel',[25.5,26.8],Y(-1.0,-0.4),[-1.75,1.75]);
 g.mirror('bipod_leg','park',[19.8,26.0],Y(-1.4,-1.05),[1.35,1.75]);
 g.mirror('bipod_foot','rubber',[19.2,19.9],Y(-1.55,-0.95),[1.3,1.8]);
 g.save({muzzle:[33,B,8],eject:[13.5,y(-0.2),6.8],optic:[14.5,y(1.3),8],muzzleAttach:[33,B,8],underbarrel:[24.5,y(-0.9),8],magazine:[20,y(-3.4),8]});
})();

// ============ RPG-7 ============ launcher 950 mm = 30.4 u; PG-7V bulb 85 mm = 2.7 u vs 1.7 u tube
(()=>{const {B,Y,y}=mk(5.0);const g=new Gun('rpg7');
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
 g.r('optic_body','black',[20.5,26.8],y(2.3),0.6,-1.5);
 g.d('optic_ocular','black',[19.6,20.5],Y(1.8,2.9),[-2.1,-0.9],[['r','west',[-2.0,-1.0],Y(1.9,2.8),[60,100,150,255]],['r','west',[-1.5,-1.45],Y(1.9,2.8),C.dk],['r','west',[-2.0,-1.0],Y(2.3,2.35),C.dk]],{k:2});
 g.d('optic_lens','glass',[26.8,27.1],Y(1.8,2.8),[-2.0,-1.0],[['r','east',[-1.9,-1.1],Y(1.9,2.7),[110,160,210,255]],['r','east',[-1.5,-1.45],Y(1.9,2.7),[40,40,60,255]],['r','east',[-1.9,-1.1],Y(2.3,2.35),[40,40,60,255]]],{k:2});
 // PG-7V warhead (prefix warhead)
 g.r('warhead_stem','warhead',[30.0,31.6],B,0.45);
 g.r('warhead_taper','warhead',[31.6,32.5],B,0.9);
 g.r('warhead_body','warhead',[32.5,35.0],B,1.35);
 g.r('warhead_band','orange',[33.4,33.8],B,1.42);
 g.r('warhead_seam1','black',[32.5,32.7],B,1.4);
 g.r('warhead_seam2','black',[34.8,35.0],B,1.4);
 g.r('warhead_ogive1','warhead',[35.0,37.0],B,1.05);
 g.r('warhead_ogive2','warhead',[37.0,38.8],B,0.65);
 g.r('warhead_cone','warhead',[38.8,40.0],B,0.38);
 g.r('warhead_fuse_band','steel',[39.2,39.45],B,0.42);
 g.r('warhead_tip','orange',[40.0,40.8],B,0.25);
 g.save({muzzle:[40.8,B,8],eject:[0,B,8],optic:[23.4,y(1.7),6.3],muzzleAttach:[30.4,B,8],underbarrel:[21.5,y(-1.25),8],magazine:[30.4,B,8]});
})();
