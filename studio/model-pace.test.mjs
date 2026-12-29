// Isolated scheduler loop. All observations, model responses and inputs are in memory.
import assert from 'node:assert/strict';
import path from 'node:path';
import {mkdtempSync} from 'node:fs';
import {pathToFileURL} from 'node:url';
const stateDir=mkdtempSync(path.resolve('edge-check/model-pace-'));
process.env.DOUYIN_STATE_DIR=process.env.USERPROFILE=stateDir;
const load=file=>import(pathToFileURL(path.resolve(process.argv[2]||'edge-check/watch-candidate',file+'.mjs')));
const {AutonomousWatch}=await load('autonomous-watch');
const {WatchOptions}=await load('watch-options');
const {watchDecisionMessages}=await load('api-agent');
const opts=new WatchOptions({stateDir});
opts.configure({...opts.state().policy,clipSeconds:0},{explicit:true});
const id=n=>String(1234567890123456789n+BigInt(n));
const make=(i,time,duration=92.7)=>({url:'https://www.douyin.com/recommend',pageKind:'video',video:{id:id(i),paused:false,readyState:4,time,duration}});
const sample=state=>({state,personaEvidenceId:'offline',frames:[{mimeType:'image/png',data:'YQ==',videoId:state.video.id}]});
assert(watchDecisionMessages(sample(make(0,1)),{watchOptions:opts.state().policy})[1].content[0].text.includes('单次决策模式'));
for(const scenario of ['normal','replayed','end-during-wait','stale','verification','switch-failed','duplicate-feed','invalid','short','ended','skip','story','finish-story']){
  let index=0,now=0,finish,changes=0,aborted=false,called=0,afterModel=false,seen=new Set(),elapsed,requests=0;
  const feed=scenario==='duplicate-feed'?[0,1,0,2]:[0,1];
  const snapshot=()=>{
    if(index)return make(feed[index],1);
    if(scenario==='replayed')return make(0,afterModel?15.7:80.6);
    if(scenario==='end-during-wait')return make(0,afterModel?.01:92.55);
    if(scenario==='short')return make(0,92+Math.max(0,now-6000)/1000);
    if(scenario==='ended'&&afterModel)return {...make(0,1),video:{...make(0,92.7).video,ended:true,paused:true}};
    if(scenario==='verification'&&afterModel)return {...make(0,2),verificationRequired:true};
    if(scenario==='stale'&&afterModel){index++;return make(1,1)}
    return make(0,5+now/1000);
  };
  const agent={
    async decideWatch({observation,signal}){
      const key=observation.state.video.id;called++;
      assert(!seen.has(key),'second decision on the same video');seen.add(key);
      const decision=action=>({action,reason:'fixture',topics:[],reflection:'',...(action==='stay'?{seconds:scenario==='story'?38:scenario==='finish-story'?180:5}:{})});
      if(index===feed.length-1)return {decision:decision('stop')};
      afterModel=true;
      if(scenario==='end-during-wait')return new Promise((_,reject)=>{
        signal.addEventListener('abort',()=>{aborted=true;reject(signal.reason)},{once:true});
      });
      now+=6000;
      if(scenario==='invalid')throw Object.assign(Error('invalid response'),{code:'WATCH_DECISION_FORMAT'});
      return {decision:decision(scenario==='skip'?'skip':'stay')};
    }
  };
  const controller={async execute(name,args,extra){
    if(name==='douyin_status')return snapshot();
    if(name==='douyin_observe')return sample(snapshot());
    assert.equal(name,'douyin_next','unauthorized command in fixture');
    assert.equal(extra.expectedVideoId,id(feed[index]));
    changes++;
    if(!elapsed)elapsed=now;
    if(scenario==='switch-failed')return {changed:false,before:snapshot().video,state:snapshot(),reasonCode:'switch-not-confirmed'};
    index++;return {changed:true,state:snapshot()};
  }};
  const w=new AutonomousWatch({stateDir,source:'api',videoLimits:{state:()=>({}),notePlayback(){}},
    controller,agent,personaMemory:{context:()=>''},now:()=>now,delayImpl:async ms=>{now+=ms}});
  Object.assign(w,{runId:'fixture',abort:new AbortController(),assertAllowed(){if(now>100000)throw Error('timeout')},reserveRequest(){requests++},save(){},state:()=>({}),
    shareContext:()=>({}),commentContext:()=>({}),reactionContext:()=>({}),finishRun:async(status,error,code)=>{finish={status,error,code}}});
  await w.run();
  const detail=scenario+' '+JSON.stringify({finish,changes,elapsed,requests});
  assert.equal(requests,called,detail);assert.equal(called,seen.size,detail);
  if(scenario==='verification'){assert.equal(finish.code,'WATCH_VERIFICATION_REQUIRED',detail);assert.equal(changes,0);}
  else if(scenario==='switch-failed'){assert.equal(finish.code,'WATCH_SWITCH_UNCONFIRMED',detail);assert.equal(changes,1);}
  else{
    assert.equal(finish.status,'stopped',detail);assert.equal(requests,scenario==='duplicate-feed'?3:2,detail);
    assert.equal(changes,scenario==='duplicate-feed'?3:scenario==='stale'?0:1,detail);
    if(scenario==='normal')assert.equal(elapsed,11000,detail);
    if(scenario==='story')assert.equal(elapsed,44000,detail);
    if(scenario==='finish-story')assert(elapsed>=87590 && elapsed<87800,detail);
    if(scenario==='replayed'||scenario==='skip')assert.equal(elapsed,6000,detail);
    if(scenario==='end-during-wait')assert(aborted && elapsed===0,detail);
    if(scenario==='short')assert(elapsed>6500&&elapsed<6800,detail);
  }
  console.log('ok',scenario);
}
