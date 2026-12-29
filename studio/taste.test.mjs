// Isolated, deterministic observations. Never connect to a real account.
import assert from 'node:assert/strict';
import fs from 'node:fs';
import path from 'node:path';
import {pathToFileURL} from 'node:url';
const home=fs.mkdtempSync(path.resolve('edge-check/taste-test-'));
process.env.USERPROFILE=home;
process.env.DOUYIN_STATE_DIR=path.join(home,'state');
const load=name=>import(pathToFileURL(path.resolve(process.argv[2],name+'.mjs')));
const {PersonaMemory}=await load('persona-memory');
const {parseWatchDecision,watchDecisionMessages}=await load('api-agent');
let ts=Date.now(),seq=0;
const m=new PersonaMemory({memoryDir:home,clock:()=>++ts});
m.initialize();
const origin={source:'api'};
function observe(topic,proposal,action,extra=0,wait=7,duration=80){
  const id=String(1234567890123456789n+BigInt(++seq));
  const state=time=>({pageKind:'video',url:'https://www.douyin.com/recommend',loginRequired:false,verificationRequired:false,privateChatVisible:false,
    video:{id,url:'https://www.douyin.com/video/'+id,time,duration,paused:false,readyState:4,title:'test'}});
  const evidenceId=m.recordObservation(state(3),origin).evidenceId;
  const view=(kind,start,len)=>m.recordViewing({evidenceId,from:state(start),to:state(start+len),wallSeconds:len,sampleId:'watch:offline:'+kind+':'+seq},origin);
  view('observe',0,3);
  if(wait)view('model-wait',3,wait);
  if(extra)view('stay-view',3+wait,extra);
  if(action)m.recordBehavior({evidenceId,action,confirmed:true,sampleId:'action-'+seq},origin);
  const topics=[{topic,signal:proposal}];
  if(topic==='拖沓剪辑')topics.push({topic:'旅行',signal:'neutral'});
  const submit=()=>m.updateAgentInterests({evidenceId,topics,reflection:'测试感想'},origin);
  submit();submit();
  return state(3);
}
const lookup=name=>m.snapshot({allTopics:true}).interests.find(x=>x.topic===name);
const state=observe('拖沓剪辑','dislike','skip',0,18);
assert.equal(lookup('拖沓剪辑').signal,'dislike');
assert.equal(lookup('拖沓剪辑').counts.dislike,1);
assert.equal(lookup('旅行').signal,'neutral');
assert.equal(lookup('旅行').evidence[0].modelWaitSeconds,18);
observe('看腻了','neutral','skip');
observe('未确认','dislike',null);
observe('等待回复','neutral','stay',1,20);
for(const name of ['看腻了','未确认','等待回复'])assert.equal(lookup(name).signal,'neutral');
observe('手工','like','stay',5);
assert.equal(lookup('手工').signal,'like');
for(let i=0;i<4;i++)observe('故事','like','stay',10);
for(let i=0;i<3;i++)observe('故事','dislike','skip');
assert.equal(lookup('故事').signal,'dislike');
assert.equal(lookup('故事').counts.like,4);
assert.equal(lookup('故事').counts.dislike,3);
assert.equal(m.snapshot().interests.find(t=>t.topic==='故事').signal,'dislike');
console.log('ok latency, confirmed skip, unrelated topic, deduplication, taste changes');
const decision={action:'stay',reason:'test',reflection:'',topics:[],seconds:75};
for(const [mediaKind,modelPaced,seconds] of [['video',true,75],['video',false,10],['live-room',true,10],['image-post',true,10]]){
  assert.equal(parseWatchDecision(decision,{mediaKind,modelPaced}).seconds,seconds);
}
assert.equal(parseWatchDecision({...decision,seconds:500},{mediaKind:'video',modelPaced:true}).seconds,180);
assert.throws(()=>parseWatchDecision({...decision,seconds:-2},{mediaKind:'video',modelPaced:true}));
const msg=watchDecisionMessages({state,frames:[{mimeType:'image/png',data:'YQ==',videoId:state.video.id}]},{watchOptions:{clipSeconds:0}});
assert(msg[0].content.includes('1至180整数')&&!msg[0].content.includes('1至10整数'));
assert(msg[1].content[0].text.includes('约剩 77 秒'));
console.log('ok prompt, flexible pacing, cap and non-video limits');
