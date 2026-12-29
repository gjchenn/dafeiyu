import { strict as assert } from 'node:assert';
import fs from 'node:fs';
import path from 'node:path';
import { pathToFileURL } from 'node:url';

const home=fs.mkdtempSync(path.resolve('edge-check/routine-'));
process.env.USERPROFILE=home;
const stateDir=process.env.DOUYIN_STATE_DIR=path.join(home,'state');
const load=file=>import(pathToFileURL(path.resolve(process.argv[2]||'edge-check/watch-candidate',file+'.mjs')));
const {PetRoutine,petSamplePlan}=await load('pet-routine');
const {PetDiary,safeFragment}=await load('pet-diary');
const {ScheduledWatch}=await load('scheduled-watch');
const {watchDecisionMessages,playbackWatchDecision}=await load('api-agent');
const {BrowserController}=await load('core');
let time;
const setTime=s=>{time=Date.parse('2026-12-'+s+'+08:00')};
const now=()=>time;
const folder=path.join(home,'memory','persona');
fs.mkdirSync(folder,{recursive:true});
const generated=[],written=[];
const source={observations:[],interests:[]};
const personaMemory={readEvidence:()=>({state:source}),snapshot:()=>({manualText:'你是桌角一条爱吃饭的大肥鱼。'})};
const boot=()=>{
  const diary=new PetDiary({now,stateDir,memoryDir:path.dirname(folder),personaMemory,config:{apiKey:'placeholder',baseUrl:'https://localhost.invalid',model:'fixture'},fetchImpl:async(url,init)=>{
    const payload=JSON.parse(init.body);
    const data=JSON.parse(payload.messages[1].content);
    generated.push(data.date);written.push(data);
    return {ok:true,json:async()=>({choices:[{message:{content:'一颗冒泡的米粒\n我本想把这颗米粒悄悄装进兜里，又忽然记起小鳍上哪来的兜呢。\n\n真想给自己缝一个。'}}]})};
  }});
  return new PetRoutine({stateDir,now,diary});
};
setTime('26T22:59:59');
let r=boot();
r.start();
r.configure({includeLife:true});
r.remember('chat','猫咪');r.remember('chat','这是原始聊天句子');
r.remember('bubble','我想给饭粒准备一双小鞋子。');r.remember('bubble','验证码 １２３４５６');
r.remember('play','荡秋千');r.remember('rest','10');
source.observations.push({observedAt:time,id:'a',videoId:'id',title:'猫咪爬树',kind:'visual',frameCount:4,author:'PRIVATE'},
  {observedAt:time-86400000,id:'b',videoId:'id2',title:'昨天',kind:'visual',frameCount:3},
  {observedAt:time,id:'c',videoId:'id3',title:'密码不要外传',kind:'visual',frameCount:1});
source.interests.push({topic:'猫咪',evidence:[{at:time,evidenceId:'a',videoId:'id',reflection:'起跳前尾巴先动'}]});
assert.equal(safeFragment('手机 １３８ １２３４ ５６７８'),'');
assert.equal(safeFragment('secret@localhost'),'');
assert.throws(()=>r.diary.file('../secret'));
assert.throws(()=>r.diary.file('2026-12-32'));
assert.equal(r.state().reportTime,'23:00');
assert.throws(()=>r.configure({reportTime:'25:00'}));
assert.throws(()=>r.configure({until:0}));
assert.throws(()=>r.configure({selfPaced:'true'}));
assert.deepEqual(generated,[]);
setTime('26T23:00:00');
await Promise.all([r.tickDiary(),r.tickDiary()]);
assert.deepEqual(generated,['2026-12-26'],JSON.stringify(r.state()));
const md=r.diary.file(generated[0]);
assert.equal(r.diary.read(generated[0]).source,'model');
assert.equal(written[0].clips.length,1);assert.equal(written[0].clips[0].thought,'起跳前尾巴先动');
assert.equal(written[0].life.chat.length,1);assert.equal(written[0].life.bubble.length,1);assert.equal(written[0].life.rest.length,1);
assert.equal(written[0].life.play[0].text,'荡秋千');
assert(!/PRIVATE|昨天|验证码|密码|原始聊天/.test(JSON.stringify(written)));
assert.equal(r.diary.moments(generated[0]).length,0);
assert(fs.readFileSync(md,'utf8').includes('小鳍'));
r.configure({reportTime:'23:30'});
setTime('28T01:00:00');
r=boot();await Promise.all([r.tickDiary(),r.tickDiary()]);
assert.deepEqual(generated,['2026-12-26','2026-12-27']);
setTime('28T23:29:59');
await r.tickDiary();assert.equal(generated.length,2);
setTime('28T23:30:00');
await r.tickDiary();assert.equal(generated.length,3);
r.configure({reportEnabled:false});
setTime('30T16:00:00');
await r.tickDiary();assert.equal(generated.length,3);
r.configure({reportEnabled:true});
const hand=r.diary.file('2026-12-30');fs.writeFileSync(hand,'do not overwrite');
setTime('30T23:30:00');await r.tickDiary();
assert.equal(fs.readFileSync(hand,'utf8'),'do not overwrite');
assert.equal(generated.length,3);
assert.equal(written[1].clips.length,0);
source.observations.push({observedAt:Date.parse('2026-12-29T13:12:00+08:00'),id:'c29',videoId:'v29',title:'爬山',kind:'visual',frameCount:3});
source.interests.push({topic:'雪山徒步',evidence:[{at:Date.parse('2026-12-29T13:13:00+08:00'),evidenceId:'c29',videoId:'v29',reflection:'已看约四成，两个人背着包走向雪山，继续观察结尾，先短留。'}]});
const pendingDiary=new PetDiary({stateDir,memoryDir:path.dirname(folder),now,personaMemory,config:{apiKey:'mock'},fetchImpl:async(_,opts)=>{
  assert.equal(opts.petDiary,true);
  throw new Error('连接超时');
}});
const timedOut=await pendingDiary.draft('2026-12-29',r.state());
assert.equal(timedOut.reason,'等待模型超时');
assert(!/已看|短留|观察结尾/.test(timedOut.body));
assert(timedOut.body.includes('两个人背着包走向雪山'));
const fallback=new PetDiary({stateDir,memoryDir:path.dirname(folder),now,personaMemory,config:{}});
const entry=await fallback.draft('2026-12-29',r.state());
assert.equal(entry.saved,false);assert.equal(entry.source,'local');assert(entry.body.includes('我'));
assert(!fs.existsSync(fallback.file(entry.date)));
fallback.save(entry.date);
assert(fallback.read(entry.date).saved);
assert.equal(r.state().nextDay,'2026-12-31');
console.log('ok Beijing boundary, custom time, missed report, pause, idempotency, manual edits');

let allowed=true,unlocked=true,starts=0,windows=['00:00-24:00'];
globalThis.petCanWatch=()=>unlocked;
const schedule=()=>Object.assign(new ScheduledWatch({stateDir,now,
  getVideoLimits:()=>({state:()=>({policy:{windows},allowed})}),
  getWatchState:()=>({running:false,status:'stopped'}),startRound:async()=>{starts++;return {sessionId:'test'}}}),{petRoutine:boot()});
let s=schedule();
s.configure({enabled:true},{explicit:true});
r.configure({selfPaced:true});
const id='1234567890123456789';
const decision={action:'stop',restMinutes:20,topics:[],reason:'休息一下',reflection:'想歇歇'};
assert.throws(()=>playbackWatchDecision({...decision,restMinutes:1}));
assert.throws(()=>playbackWatchDecision({...decision,action:'skip'}));
const parsed=playbackWatchDecision(decision).decision;
assert.equal(parsed.restMinutes,20);
r.takeBreak(parsed.restMinutes,id);
assert.equal(s.state().routine.returnAt,'23:50');
await s.tick();assert.equal(starts,0);
await s.close();s=schedule();
time+=1199999;await s.tick();assert.equal(starts,0);
time++;unlocked=false;await s.tick();assert.equal(starts,0);
unlocked=true;allowed=false;await s.tick();assert.equal(starts,0);
allowed=true;windows=['02:00-04:00'];await s.tick();assert.equal(starts,0);
windows=['00:00-24:00'];await s.tick();assert.equal(starts,1,JSON.stringify(s.state()));
assert.equal(r.previous(),id);assert.equal(r.previous(),null);
r.takeBreak();assert.equal(r.state().returnAt,'00:00');
s.holdForUser({explicit:true});time+=15*60000;await s.close();s=schedule();
await s.tick();assert.equal(starts,1);
r.configure({sampling:'quick'});await s.tick();assert.equal(starts,1);
s.configure({enabled:true},{explicit:true});r.endBreak();await s.tick();assert.equal(starts,2);
await s.close();
console.log('ok rest choice, restart, lock, budget, time windows, midnight, manual pause');
r.takeBreak(10,id);
assert(r.state().resting);
r.configure({selfPaced:false});
assert(!r.state().resting && !r.state().until);
r.configure({selfPaced:true});
assert(!r.state().resting && !r.previous());

assert.deepEqual(petSamplePlan({time:1,duration:8},3),{samples:3,seconds:3});
assert.deepEqual(petSamplePlan({time:1,duration:45},3),{samples:4,seconds:5});
assert.deepEqual(petSamplePlan({time:1,duration:120},3),{samples:4,seconds:8});
assert.deepEqual(petSamplePlan({time:1,duration:120},3,'quick'),{samples:3,seconds:3});
assert.equal(petSamplePlan({time:60,duration:60.3},3).samples,1);
r.configure({sampling:'adaptive'});
const start=Date.now();
const video=()=>({id,time:(Date.now()-start)/1000+1,duration:15,paused:false,readyState:4,viewport:{x:0,y:0,width:300,height:440}});
const ctrl={petRoutine:r,state:async()=>({video:video(),pageKind:'video'}),checkVideoLimits(){},
  async petCaptureFrame(v){return {data:Buffer.from('fixture'),at:v.time}}};
const obs=await BrowserController.prototype.capture.call(ctrl,3,new AbortController().signal,{petPace:true});
assert.equal(obs.frames.length,4);assert(obs.frames[3].time-obs.frames[0].time>=4.7);
const messages=watchDecisionMessages(obs,{watchOptions:{clipSeconds:0,petRhythm:{count:5,minutes:2}}});
assert.match(messages[1].content[0].text,/restMinutes/);
assert.equal(messages[1].content.filter(m=>m.type==='image_url').length,4);
console.log('ok actual four-frame capture, single prompt, short videos and clip end');

const {AutonomousWatch}=await load('autonomous-watch');
const {WatchOptions}=await load('watch-options');
const options=new WatchOptions({stateDir});
options.configure({...options.state().policy,clipSeconds:0},{explicit:true});
let currentId=id,asked=[],switches=0;
const state=()=>({url:'https://www.douyin.com/recommend',pageKind:'video',video:{...video(),id:currentId,time:2}});
const controller={execute:async(name)=>{
  if(name==='douyin_status')return state();
  if(name==='douyin_observe')return {state:state(),personaEvidenceId:'fixture',frames:[{mimeType:'image/png',data:'YQ==',videoId:currentId}]};
  assert.equal(name,'douyin_next');
  currentId='1234567890123456790';switches++;
  return {changed:true,state:state()};
}};
const agent={decideWatch:async request=>{
  assert(request.watchOptions.petRhythm);
  asked.push(currentId);
  return {decision};
}};
for(let round=0;round<2;round++){
  const watcher=new AutonomousWatch({stateDir,controller,agent,source:'api',personaMemory:{context:()=>''},
    videoLimits:{state:()=>({}),notePlayback(){}},now,delayImpl:async ms=>{time+=ms}});
  let stopped;
  Object.assign(watcher,{petRoutine:boot(),runId:'mock',abort:new AbortController(),save(){},state:()=>({}),
    assertAllowed(){},reserveRequest(){},shareContext:()=>({}),commentContext:()=>({}),reactionContext:()=>({}),
    finishRun:async(status,error)=>{stopped={status,error}}});
  await watcher.run();
  assert.equal(stopped.status,'stopped',JSON.stringify(stopped));
  assert.equal(r.state().until,time+1200000);
  time+=1200000;
}
assert.deepEqual(asked,[id,'1234567890123456790']);assert.equal(switches,1);
console.log('ok two autonomous runs, rest persisted and prior clip skipped on return');
