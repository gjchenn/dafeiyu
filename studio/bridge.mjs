// Desk pet adapter for LockyBee/dsh-douyin-agent 1.5.1. Private stdio only.
import { createInterface } from 'node:readline';
import { randomBytes } from 'node:crypto';
import path from 'node:path';
import { fileURLToPath } from 'node:url';
const base = path.dirname(fileURLToPath(import.meta.url));
const send = data => process.stdout.write(JSON.stringify(data)+'\n');
console.log=console.info=console.debug=console.warn=()=>{};
const url = 'https://pet.invalid/v1', localId=randomBytes(24).toString('hex');
import {videoIdea} from './video-idea.mjs';
globalThis.petVideoIdea=state=>{
  const theme=videoIdea(state);
  if(theme)send({type:'theme',body:theme});
};
const input=createInterface({input:process.stdin,terminal:false,crlfDelay:Infinity});
const pending=new Map();
let next=0,closing=false,server;
globalThis.petJournalScene=body=>{if(!closing)send({type:'journalScene',body})};
globalThis.petArt=body=>new Promise((resolve,reject)=>{
  if(closing)return reject(new Error('桌宠正在关闭。'));
  const id=++next;
  const timer=setTimeout(()=>{
    pending.delete(id);send({type:'cancel',id});reject(new Error('绘画连接超时，未自动重试。'));
  },body.action==='paint'?225000:12000);
  pending.set(id,msg=>{
    clearTimeout(timer);pending.delete(id);
    if(msg.error)return reject(new Error(msg.error));
    try{resolve(JSON.parse(msg.data))}catch{reject(new Error('绘画服务响应异常。'))}
  });
  send({type:'art',id,body:JSON.stringify(body)});
});
const fetchRemote=globalThis.fetch.bind(globalThis);
globalThis.fetch=async(resource,options={})=>{
  const target=String(resource?.url||resource);
  if (!target.startsWith(url+'/')) return fetchRemote(resource,options);
  if (target!==url+'/chat/completions'||options.method!=='POST'||options.headers?.authorization!=='Bearer '+localId) throw new Error('模型请求与桌宠配置不匹配。');
  const signal=options.signal;
  signal?.throwIfAborted();
  if(closing || pending.size>=10) throw new Error('桌宠正在切换连接，请稍后重试。');
  const id=++next;
  return new Promise((resolve,reject)=>{
    const abort=()=>{pending.delete(id);send({type:'cancel',id});reject(signal.reason);};
    const cleanup=()=>signal?.removeEventListener('abort',abort);
    signal?.addEventListener('abort',abort,{once:true});
    pending.set(id, msg=>{
      cleanup();pending.delete(id);
      if(msg.error) return reject(new Error(msg.error));
      resolve(new Response(msg.data,{status:200,headers:{'content-type':'application/json'}}));
    });
    send({type:'model',id,body:options.body,journal:options.petDiary===true});
  });
};
async function stop(code=0){
  if(closing)return;
  closing=true;
  const timeout=setTimeout(()=>process.exit(code),4800);
  for(const complete of pending.values())complete({error:'桌宠已断开。'});
  try{await server?.stop()}catch{}
  clearTimeout(timeout);process.exit(code);
}
process.stdin.once('end',()=>stop());
process.stdout.on('error',()=>stop(1));
process.once('SIGTERM',()=>stop());
process.once('SIGINT',()=>stop());
let started=false, unlockedUntil=0;
function desktop(msg){unlockedUntil=msg.unlocked===true?Date.now()+12000:0;}
globalThis.petCanWatch=()=>Date.now()<unlockedUntil;
async function start(msg){
  if(started||typeof msg.session!=='string'||!msg.session)throw Error('init');
  started=true;
  desktop(msg);
  globalThis.petSession=msg.session;
  const {startApiServer}=await import('./app.mjs');
  const {normalizeApiConfig}=await import('./api-agent.mjs');
  const {resolveRuntimePaths}=await import('./runtime-paths.mjs');
  const config=normalizeApiConfig({apiKey:msg.ready?localId:'',baseUrl:url,model:msg.model||'未连接'});
  const staticRoot=path.join(base,'public');
  server=await startApiServer({port:0,config,staticRoot,htmlFile:path.join(staticRoot,'index.html')});
  send({type:'ready',port:server.address().port,memory:resolveRuntimePaths().memoryDir});
}
input.on('line',line=>{
  try{
    const msg=JSON.parse(line);
    if(msg.type==='response') pending.get(msg.id)?.(msg);
    else if(msg.type==='moment')server?.petRoutine?.remember(msg.kind,msg.value);
    else if(msg.type==='desktop')desktop(msg);
    else if(msg.type==='stop')void stop();
    else if(msg.type==='init')start(msg).catch(e=>{send({type:'failed',kind:e?.code||'init'});void stop(1)});
  }catch{void stop(1)}
});
