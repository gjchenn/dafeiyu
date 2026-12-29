import path from 'node:path';
import assert from 'node:assert/strict';
import {mkdtempSync} from 'node:fs';
import {pathToFileURL} from 'node:url';
const user=mkdtempSync(path.resolve('edge-check/pace-'));
process.env.USERPROFILE=user;
const stateDir=process.env.DOUYIN_STATE_DIR=path.join(user,'state');
const load=filename=>import(pathToFileURL(path.resolve(process.argv[2]||'edge-check/watch-candidate/',filename+'.mjs')));
const {AutonomousWatch}=await load('autonomous-watch');
const {ScheduledWatch}=await load('scheduled-watch');
const {WatchOptions}=await load('watch-options');
const {VideoLimits}=await load('video-limits');
let ts=Date.now(),clicks=0;
const first='1234567890123456789',other='1234567890123456790';
const make=(id,time=1,duration=700)=>({url:'https://www.douyin.com/',pageKind:'video',video:{id,paused:false,readyState:4,time,duration}});
const agent=Object.assign(Object.create(AutonomousWatch.prototype),{now:()=>ts,abort:new AbortController(),assertAllowed(){},save(){},async delayImpl(n){ts+=n},async execute(name,params,extra){
 if(name==='douyin_status')return make(first,ts/1000);
 assert.equal(name,'douyin_next');assert.equal(extra.expectedVideoId,first);
 clicks++;return {changed:true,state:make(other)};
}});
const opts=new WatchOptions({stateDir}),args={explicit:true};
assert.equal(opts.state().policy.clipSeconds,15);
assert.throws(()=>opts.configure({...opts.state().policy,clipSeconds:-2},args));
opts.configure({...opts.state().policy,clipSeconds:30},args);
assert.equal(opts.configure({mode:'recommend',topics:[],exclude:[]},args).policy.clipSeconds,30);
const limits=new VideoLimits({stateDir});
let starts=0;const schedule=()=>new ScheduledWatch({stateDir,getVideoLimits:()=>limits,getWatchState:()=>({running:false,status:'stopped'}),startRound:async()=>{starts++;return {sessionId:'example'}}});
let s=schedule();s.configure({enabled:true},args);s.holdForUser(args);await s.close();
s=schedule();await s.tick();assert(s.state().pausedByUser);assert.equal(starts,0);s.configure({enabled:true},args);await s.tick();assert.equal(starts,1);await s.close();
ts=3200;
let outcome=await agent.petFinishVideo(make(first,3.2),first,0,15);
assert.equal(ts,15000);assert.equal(clicks,1);assert.equal(outcome.state.video.id,other);
await agent.petFinishVideo(make(other),first,0,15);assert.equal(clicks,1);
await agent.petFinishVideo(make(first,95,100),first,ts,15);assert.equal(clicks,2);
await assert.rejects(agent.petFinishVideo({...make(first),verificationRequired:true},first,ts,15),{code:'WATCH_VERIFICATION_REQUIRED'});
assert.equal(clicks,2);
console.log('ok target dwell, near end, stale work, verification blocked, pause through restart, resume, policy');

// Run the production observation / decision loop with a scripted model and no live profile.
for (const block of [false,true]) {
  let calls=0, advances=0, learned=0, now=0, ended, visits=0;
  const trace=[];
  opts.configure({...opts.state().policy,clipSeconds:60},args);
  const decision=action=>({action,reason:'fixture',topics:[{topic:'cat',signal:'like'}],reflection:'ok'});
  const watch=new AutonomousWatch({stateDir,source:'api',videoLimits:{state:()=>({}),notePlayback(){}},
    personaMemory:{context:()=>'',recordViewing(x){assert(x.wallSeconds<=30);trace.push(x.wallSeconds);return {accepted:true}},
      recordBehavior(x){assert.equal(x.action,'stay');learned++;return {accepted:true}},updateAgentInterests(){visits++}},
    agent:{async decideWatch(){if(++calls>2)throw Error('duplicate model request');return {decision:decision(calls===1?'stay':'stop')}}},
    now:()=>now,delayImpl:async ms=>{now+=ms},
    controller:{async execute(name,args,extra){
      const id=advances?other:first;
      if(name==='douyin_next'){assert.equal(extra.expectedVideoId,first);advances++;return {changed:true,state:make(other)};}
      const state=make(id,1+now/1000);
      if(block && now>8000)state.verificationRequired=true;
      if(name==='douyin_status')return state;
      assert.equal(name,'douyin_observe');
      return {state,personaEvidenceId:'sample',frames:[{mimeType:'image/png',data:'YQ==',videoId:id}]};
    }}
  });
  Object.assign(watch,{runId:'offline',abort:new AbortController(),assertAllowed(){},reserveRequest(){},save(){},state:()=>({}),
    shareContext:()=>({}),commentContext:()=>({}),reactionContext:()=>({}),
    finishRun:async(status,error,code)=>{ended={status,error,code}}});
  await watch.run();
  if(block){assert.equal(ended.code,'WATCH_VERIFICATION_REQUIRED',JSON.stringify(ended));assert.equal(calls,1);assert.equal(advances,0);assert.equal(learned,0);}
  else{assert.equal(ended.status,'stopped',JSON.stringify(ended));assert.equal(calls,2);assert.equal(advances,1);assert.equal(learned,1);assert.equal(visits,1);assert.equal(Math.round(trace.reduce((a,b)=>a+b,0)),60);}
  console.log('ok loop',block?'challenge holds without further model requests':'one decision per video, interest and viewing preserved');
}
