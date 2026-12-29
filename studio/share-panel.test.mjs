// Run against the packaged candidate only. Do not connect to a browser or account.
import assert from 'node:assert/strict';
import {ChatBrowser} from './edge-check/watch-candidate/chat-browser.mjs';
import {VideoForwarder} from './edge-check/watch-candidate/video-forward.mjs';

const signal=AbortSignal.timeout(3000);
for(const [inner,visible,expected] of [[1,0,'button'],[0,0,'wrapper'],[1,1,null],[2,0,'error']]){
  let clicked=null;
  const nested={count:async()=>inner};
  const entry={count:async()=>1,locator:q=>{assert.equal(q,'[data-e2e="something-button"]');return {filter:o=>{assert(o.visible);return nested;}}}};
  const page={locator:()=>({count:async()=>visible})};
  const chat=Object.create(ChatBrowser.prototype);
  chat.clickNavigation=async(p,target)=>{assert.equal(p,page);assert(!clicked);clicked=target===nested?'button':'wrapper';};
  const job=chat.openMessageEntry(page,entry,signal);
  if(expected==='error'){await assert.rejects(job,{code:'CHAT_PAGE_NOT_OPEN'});assert.equal(clicked,null);}
  else{await job;assert.equal(clicked,expected);}
}
console.log('ok nested message button, legacy entry, open and ambiguous panels');
const key='1'.repeat(64),id='conv:'+key;
const saved={id,name:'fixture',isGroup:false,identityHash:key,identityBinding:'binding:'+'2'.repeat(64),identityVersion:2,identityVerified:true,identityKind:'native-conversation',authorizationKind:'existing-conversation',verifiedAt:'2026-01-01T10:30:00Z',relationshipStatus:'unavailable',followed:null};
for(const mode of ['ok','ready','blocked','closed','revoked','changed','foreground','failed']){
  let lists=0,prepares=0,checks=0;
  const f=Object.create(VideoForwarder.prototype);
  const current=mode==='changed'?{...saved,identityBinding:'binding:'+'3'.repeat(64)}:saved;
  f.policyContact=v=>{assert.equal(v,id);return saved;};
  f.chatBrowser={
    contacts:new Map([[id,current]]),
    async listContacts(opts){
      assert(opts.backgroundOnly&&!opts.verifyFollowing);
      lists++;
      if(mode==='foreground')throw Object.assign(Error(),{code:'CHAT_FOREGROUND'});
      if((lists===1&&mode!=='ready')||mode==='closed')throw Object.assign(Error(),{code:'CHAT_PAGE_NOT_OPEN'});
      return {contacts:[current]};
    },
    async prepareChat(opts){
      prepares++;assert(opts.automatic);await opts.authorizePrepare();
      if(mode==='failed')throw Error('failed');
      return {prepared:mode!=='blocked'};
    }
  };
  const job=f.prepareShareRecipient(id,signal,async()=>{checks++;if(mode==='revoked'&&checks===2)throw Error('revoked')});
  if(['ok','ready'].includes(mode))assert.equal((await job).id,id);
  else await assert.rejects(job);
  assert.equal(prepares,['ready','foreground','revoked'].includes(mode)?0:1);
  assert(lists<=2);
}
console.log('ok share-only, already open, verification, single retry, revoked, changed identity, foreground and failed entry');
