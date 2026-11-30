import {id,set,get} from './xp.mjs'; import {appendFileSync,writeFileSync,existsSync,rmSync,readFileSync} from 'node:fs';
const DRILL=process.argv[3]==='drill';const GA=process.argv[3]==='ga';const ORBIT=process.argv[3]==='hold'||DRILL||GA;let gaOn=false,gaStep='wait',flapCmd=0;let bankCmd=-15,bankTarget=-15,speedT=DRILL?105:100;const LOG=process.argv[2]+(ORBIT?(DRILL?'/drill.log':GA?'/ga.log':'/hold.log'):'/fly.log'), STOP=process.argv[2]+'/stop'; writeFileSync(LOG,''); rmSync(STOP,{force:true});
const log=(...a)=>{appendFileSync(LOG,a.join(' ')+'\n')};
const reads={ias:'sim/flightmodel/position/indicated_airspeed',th:'sim/flightmodel/position/theta',ph:'sim/flightmodel/position/phi',psi:'sim/flightmodel/position/psi',vs:'sim/flightmodel/position/vh_ind_fpm',agl:'sim/flightmodel/position/y_agl',el:'sim/flightmodel/position/elevation',gnd:'sim/flightmodel/failures/onground_any',P:'sim/flightmodel/position/P',Q:'sim/flightmodel/position/Q',R:'sim/flightmodel/position/R',t:'sim/time/total_running_time_sec'};
const writes={y:'sim/joystick/yoke_pitch_ratio',r:'sim/joystick/yoke_roll_ratio',h:'sim/joystick/yoke_heading_ratio',thr:'sim/cockpit2/engine/actuators/throttle_ratio_all',trim:'sim/cockpit2/controls/elevator_trim'};
const rid={},names={},wid={};for(const[k,n]of Object.entries(reads)){const d=await id(n);rid[k]=d.id;names[d.id]=k}for(const[k,n]of Object.entries(writes))wid[k]=(await id(n)).id;
const thuse=(await id('sim/flightmodel/engine/ENGN_thro_use')).id;const flapId=(await id(process.env.FLAPREF||'sim/cockpit2/controls/flap_ratio')).id;
await set('sim/operation/override/override_joystick',1);await set('sim/operation/override/override_throttles',1);
const keep=setInterval(()=>{},1000);
let ws;for(let i=0;i<8;i++){try{ws=await new Promise((res,rej)=>{const w=new WebSocket('ws://localhost:8086/api/v3');w.onopen=()=>res(w);w.onerror=()=>rej(new Error('ws'));w.onclose=()=>rej(new Error('closed'));});break;}catch(e){log('ws retry',i);await new Promise(r=>setTimeout(r,700));}}
if(!ws){log('EXIT ws failed');await set('sim/operation/override/override_joystick',0);await set('sim/operation/override/override_throttles',0);process.exit(1);}
let req=10;
ws.send(JSON.stringify({req_id:req++,type:'dataref_subscribe_values',params:{datarefs:Object.values(rid).map(id=>({id}))}}));
const S={};let release=async()=>{};
const clamp=(v,a,b)=>Math.min(b,Math.max(a,v));const norm=a=>((a+540)%360)-180;
let phase=ORBIT?'hold':'roll',start=null,trim=0.07,I=0,Ir=0,thr=.12,psi0=null,lastT=null,tick=0,thetaT=0,phiT=0,frozen=null,th0=null,base=null,attempt=null,stable=0,phaseT=0,thS=0,thN=0,altHold=6000,thrI=0,hdg=null;
const API='http://localhost:4300/api';
function go(p){phase=p;phaseT=0;log('PHASE',p,`ias=${S.ias?.toFixed(1)} th=${S.th?.toFixed(1)} alt=${alt().toFixed(0)}`)}
const alt=()=>S.el*3.28084;
async function startAttempt(){const r=await fetch(API+'/exercises/elevator/attempts',{method:'POST'});const j=await r.json();attempt=j.id;log('ATTEMPT',JSON.stringify(j));}
async function pollDone(){if(!attempt)return;const j=await (await fetch(API+'/attempts/'+attempt)).json();if(j.status==='finished'){log('FINISHED passed=',j.grade?.passed);log('RESULT',JSON.stringify(j.grade));attempt=null;go('hold');}}
if(ORBIT){trim=await get('sim/cockpit2/controls/elevator_trim');}else await set('sim/cockpit2/controls/parking_brake_ratio',0);
function step(dt){phaseT+=dt;let y=0,r=0,h=0;const a=alt();
 if(psi0===null){psi0=S.psi;if(ORBIT){altHold=Math.round(alt()/100)*100;hdg=S.psi;thrI=.25;thS=-3.4;I=-.05;}log('heading',psi0.toFixed(1));}
 const rudderHold=()=>clamp(.09*norm(psi0-S.psi)-.04*S.R,-1,1);
 if(phase==='roll'){thr=Math.min(1,thr+dt/3);h=rudderHold();if(S.ias>=55)go('rotate');}
 else if(phase==='rotate'){thetaT=8;h=rudderHold();if(!S.gnd&&S.agl>5)go('climb');}
 else if(phase==='climb'){thr=1;thetaT=clamp(7+.6*(S.ias-75),0,11);h=.12;const turn=S.agl*3.28>400;phiT=turn?-20:clamp(.8*norm(psi0-S.psi),-10,10);if(a>=5900){altHold=a<6000?6000:a;hdg=S.psi;go('level');}}
 else if(phase==='level'||phase==='hold'||phase==='trimhold'){
  const vsT=clamp((altHold-a)*1.5,-500,500);thetaT=clamp(3+.0035*(vsT-S.vs)+thS,-3,8);thS=clamp(thS+.0008*(vsT-S.vs)*dt,-5,5);phiT=clamp(1.5*norm(hdg-S.psi),-15,15);
  if(ORBIT){bankCmd+=clamp(bankTarget-bankCmd,-5*dt,5*dt);phiT=bankCmd;}const e=(ORBIT?speedT:105)-S.ias;if(frozen===null){thrI=clamp(thrI+.01*e*dt,-.4,.3);thr=clamp(.7+.02*e+thrI,.35,1);}h=.04;
  if(phase==='level'){stable=(Math.abs(e)<2&&Math.abs(altHold-a)<40&&Math.abs(S.ph)<3&&Math.abs(S.vs)<120)?stable+dt:0;if(stable>12){frozen=thr;log('FROZEN thr',thr.toFixed(3),'trim',trim.toFixed(3));go('settle');}}
 }
 else if(phase==='settle'){thetaT=th0??(th0=S.th);phiT=clamp(1.5*norm(hdg-S.psi),-15,15);h=.04;thN++;if(phaseT>3&&!attempt){startAttempt();}if(phaseT>10){base=S.ias;log('BASE',S.th.toFixed(2),S.ias.toFixed(1));go('push');}}
 else if(phase==='push'){const f=Math.min(1,phaseT/4);thetaT=th0-4*f;phiT=clamp(1.5*norm(hdg-S.psi),-15,15);h=.04;if(S.ias>=base+11.5)go('push-back');if(phaseT>90){go('push-back');}}
 else if(phase==='push-back'){const f=Math.min(1,phaseT/4);thetaT=th0-4*(1-f);phiT=clamp(1.5*norm(hdg-S.psi),-15,15);h=.04;if(phaseT>9){go('recover');}}
 else if(phase==='recover'){const vsT=clamp((altHold-a)*1.5,-400,400);thetaT=th0+clamp(.0035*(vsT-S.vs),-1.2,1.2);phiT=clamp(1.5*norm(hdg-S.psi),-15,15);h=.04;if(Math.abs(S.ias-base)<1.5&&Math.abs(altHold-a)<60&&phaseT>10||phaseT>150){th0=S.th;go('resettle');}}
 else if(phase==='resettle'){thetaT=th0;phiT=clamp(1.5*norm(hdg-S.psi),-15,15);h=.04;if(phaseT>8){base=S.ias;log('BASE2',S.th.toFixed(2),S.ias.toFixed(1));go('pull');}}
 else if(phase==='pull'){const f=Math.min(1,phaseT/4);thetaT=th0+4*f;phiT=clamp(1.5*norm(hdg-S.psi),-15,15);h=.04;if(S.ias<=base-11.5)go('pull-back');if(phaseT>120)go('pull-back');}
 else if(phase==='pull-back'){const f=Math.min(1,phaseT/4);thetaT=th0+4*(1-f);phiT=clamp(1.5*norm(hdg-S.psi),-15,15);h=.04;if(phaseT>9)go('await');}
 else if(phase==='await'){thetaT=th0;phiT=0;h=.04;if(phaseT>6&&attempt)fetch(API+'/attempts/'+attempt+'/finish',{method:'POST'}).catch(()=>{});if(phaseT>6&&!attempt)go('hold');}
 if(GA&&gaOn){phiT=rwyHdg===null?0:clamp(1.5*norm(rwyHdg-clamp(gaOffset*.35,-25,25)-S.psi),-12,12);
  if(gaStep==='slow'){thr=.12;flapCmd=0;thetaT=4;if(S.ias<=80){gaStep='approach';log('GA below flap speed',S.ias.toFixed(1));}}
  else if(gaStep==='approach'){thr=.22;thetaT=clamp(-1+.6*(S.ias-70),-7,5);flapCmd=1;}
  else if(gaStep==='full'){thr=Math.min(1,thr+dt/2);thetaT=clamp(1+.3*(S.ias-68),-3,6);flapCmd=1;}
  else if(gaStep==='f20'){thr=1;flapCmd=.667;thetaT=clamp(2+.4*(S.ias-68),-3,7);}
  else if(gaStep==='f10'){thr=1;flapCmd=.333;thetaT=clamp(4+.4*(S.ias-70),-3,8);}
  else if(gaStep==='clean'){thr=1;flapCmd=0;thetaT=clamp(6+.6*(S.ias-75),0,10);}
 }
 const flying=phase!=='roll';
 if(flying&&!S.gnd&&S.ias<60)thetaT=Math.min(thetaT,-1); // Stall protection.
 if(flying){const e=thetaT-S.th;I=clamp(I+.012*e*dt,-.5,.5);y=clamp(.05*e+I-.02*S.Q,-.7,.8);}
 if(!S.gnd){const e=phiT-S.ph;r=clamp(.03*e-.012*S.P,-.6,.6);}
 if(['climb','level','hold'].includes(phase)){trim=clamp(trim+.05*y*dt,-1,1);}
 const t=frozen!==null?frozen:thr;
 const dr=[{id:wid.y,value:y},{id:wid.r,value:r},{id:wid.h,value:h},{id:wid.thr,value:t},{id:wid.trim,value:trim},{id:thuse,index:0,value:t},{id:flapId,value:flapCmd}];
 ws.send(JSON.stringify({req_id:req++,type:'dataref_set_values',params:{datarefs:dr}}));
 if(tick++%10===0)log(phase,`ias=${S.ias.toFixed(1)} th=${S.th.toFixed(1)}/${thetaT.toFixed(1)} ph=${S.ph.toFixed(1)} vs=${S.vs.toFixed(0)} alt=${a.toFixed(0)} agl=${(S.agl*3.28).toFixed(0)} hdg=${S.psi.toFixed(0)} y=${y.toFixed(2)} thr=${t.toFixed(2)} gnd=${S.gnd}`);
}
let done=false;const finish=async why=>{if(done)return;done=true;log('EXIT',why);clearInterval(pi);await set('sim/operation/override/override_joystick',0);await set('sim/operation/override/override_throttles',0);process.exit(0)};
ws.onmessage=e=>{const m=JSON.parse(e.data);if(m.type==='result'){if(!m.success)log('ERR',e.data);return;}if(m.type!=='dataref_update_values')return;for(const[k,v]of Object.entries(m.data)){const n=names[k.trim()];if(n)S[n]=v;}if(S.ias===undefined||S.th===undefined||S.t===undefined)return;const dt=lastT===null?.1:Math.max(.02,Math.min(.5,S.t-lastT));lastT=S.t;step(dt);};
ws.onclose=()=>finish('ws closed');
const W=ms=>new Promise(r=>setTimeout(r,ms));
let rwyHdg=null,gaOffset=0;setInterval(async()=>{try{const l=await (await fetch(API+'/live')).json();if(l.centerlineOffsetM!==undefined)gaOffset=l.centerlineOffsetM;}catch{}},500);
async function ga(){const G='go-ga';log('GA armed');bankTarget=0;
 while(!existsSync(process.argv[2]+'/'+G))await W(300);rmSync(process.argv[2]+'/'+G);
 gaOn=true;gaStep='approach';thr=.22;flapCmd=1;log('GA button pressed');while(!(await (await fetch(API+'/live')).json()).attempt)await W(300);rwyHdg=S.psi;log('GA attempt started, runway heading',rwyHdg.toFixed(1));
 const order=[['approach','full'],['full','f20'],['f20','f10'],['f10','clean']];
 for(const [m,next] of order){while(true){const l=await (await fetch(API+'/live')).json();const ms=l.attempt?.grade?.tasks?.[0]?.milestones??[];if(ms.includes(m))break;if(!l.attempt){log('GA attempt ended early');break;}await W(400);}log('heard after',m,'-> doing',next,`ias=${S.ias.toFixed(1)} vs=${S.vs.toFixed(0)} flap=${flapCmd}`);await W(m==='approach'?2500:5000);gaStep=next;}
 while((await (await fetch(API+'/live')).json()).attempt)await W(500);
 log('GA finished');gaOn=false;flapCmd=0;thrI=.2;altHold=alt();bankTarget=-15;speedT=100;log('GA back to orbit');}
async function drill(){await W(3000);bankTarget=0;log('DRILL start');
 for(const [n,bank] of [[1,30],[2,34]]){
  const X='level-turn';let r=await fetch(API+'/exercises/'+X+'/setup',{method:'POST'});log('setup',r.status);trim=-0.15;await W(4000);altHold=alt();thS=-3;I=0;bankCmd=0;bankTarget=0;await W(28000);
  log('status level',S.ias.toFixed(1),S.vs.toFixed(0),S.ph.toFixed(1));
  r=await fetch(API+'/exercises/'+X+'/attempts',{method:'POST'});const a=await r.json();log('attempt',JSON.stringify(a));await W(9000);
  for(const dir of [-1,1]){bankTarget=dir*bank;await W(34000);bankTarget=0;await W(22000);}
  await W(3000);const st=await (await fetch(API+'/attempts/'+a.id)).json();if(st.status==='recording'){await fetch(API+'/attempts/'+a.id+'/finish',{method:'POST'});await W(1500);}
  const d=await (await fetch(API+'/attempts/'+a.id)).json();log('RESULT',n,'passed',d.passed,'score',d.grade.score,JSON.stringify(d.grade.tasks.map(t=>[t.taskId,t.status,t.score,t.checks.map(c=>c.id+':'+c.status+':'+c.actual)])));
 }
 bankTarget=-15;speedT=100;log('DRILL done');
}
const pi=setInterval(()=>{if(ORBIT&&existsSync(process.argv[2]+'/cmd.json')){try{const c=JSON.parse(readFileSync(process.argv[2]+'/cmd.json','utf8'));if(c.bank!==undefined)bankTarget=c.bank;if(c.alt)altHold=c.alt;}catch{}}if(existsSync(STOP))finish('stop file');pollDone().catch(()=>{})},1000);
setTimeout(()=>finish('time cap'),12*3600*1000);process.on('SIGTERM',()=>finish('term'));if(DRILL)drill().catch(e=>log('DRILL ERR',e.message));if(GA)ga().catch(e=>log('GA ERR',e.message));
