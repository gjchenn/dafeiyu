// Isolated blank Edge context. Never open a Douyin URL.
import assert from 'node:assert/strict';
import {chromium} from './edge-check/watch-candidate/playwright-runtime.mjs';
import {ChatBrowser} from './edge-check/watch-candidate/chat-browser.mjs';
const browser=await chromium.launch({channel:'msedge',headless:true});
try {
  const ctx=await browser.newContext({viewport:{width:1071,height:852}});
  await ctx.route('**/*',r=>r.abort());
  const page=await ctx.newPage();
  await page.setContent('<style>aside{width:0;overflow:hidden;transition:width .2s}.drawer{width:356px;position:fixed;right:0;top:60px;transform:translate(100%);transition:transform .2s}aside.open{width:356px}aside.open>.drawer{transform:translate(0px)}[data-e2e=conversation-item]{height:67px;width:324px}</style><div data-e2e="im-entry" style="width:32px;height:44px"><div data-e2e="something-button" style="width:24px;height:44px">消息</div></div><aside><div class="drawer"><div data-e2e="im-dialog" style="display:none"><div data-e2e="conversation-item">fixture</div></div></div></aside>');
  const chat=new ChatBrowser({controller:{executionMode:async()=>'background'}});
  const row=page.locator('[data-e2e=conversation-item]');
  await row.evaluate(el=>el.setAttribute('data-deepseek-chat-id','conv:'+'1'.repeat(64)));
  await page.evaluate(()=>{
    Object.defineProperty(document,'visibilityState',{get:()=>'hidden'});
    window.log=[];
    document.querySelector('[data-e2e=something-button]').onclick=()=>{
      log.push('open');document.querySelector('[data-e2e=im-dialog]').style.display='block';
      document.querySelector('aside').classList.add('open');
      for(const a of document.getAnimations())a.playbackRate=0.001;
    };
    const row=document.querySelector('[data-e2e=conversation-item]');
    for(const event of ['mousedown','mouseup','click'])row.addEventListener(event,()=>log.push(event));
  });
  const signal=AbortSignal.timeout(13000);
  await chat.dialog(page,signal,{open:true});
  await chat.dialog(page,signal,{open:true});
  assert(await chat.receivesPointer(row));
  await chat.clickNavigation(page,row,signal);
  assert.deepEqual(await page.evaluate(()=>log),['open','mousedown','mouseup','click']);
  await row.evaluate(el=>el.setAttribute('data-deepseek-chat-id','invalid'));
  await assert.rejects(chat.clickNavigation(page,row,signal),{code:'CHAT_SNAPSHOT_CHANGED'});
  assert.equal(await page.evaluate(()=>log.length),4);
  await page.evaluate(()=>{document.title='验证码中间页';});
  assert((await chat.dialog(page,signal,{open:true})).blocked);
  assert.equal(await page.evaluate(()=>log.length),4);
  console.log('ok hidden drawer, stalled transition, row mouse sequence, invalid marker and verification');
} finally{await browser.close()}
