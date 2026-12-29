import assert from 'node:assert/strict';
import {setTimeout as pause} from 'node:timers/promises';

export async function testWindow(browser,load){
  const {BrowserLauncher}=await load('browser-launcher');
  const {WatchMode}=await load('watch-mode');
  const {adoptSharedPreparePage}=await load('browser-pages');
  const context=browser.contexts()[0];
  await context.route('**/*',route=>route.fulfill({status:200,contentType:'text/html',body:'<!doctype html><title>offline</title><body><video muted></video><button id="play">Play</button></body>'}));
  const getBrowser=async()=>browser, signal=AbortSignal.timeout(15000);
  let page;
  const options={getBrowser,preferExistingWatchPage:true,preferredSource:'api'};
  const showPage=async p=>{page=p;};
  const original=new BrowserLauncher(options);
  await original.open({signal,showPage});
  assert.equal(await page.evaluate(()=>window.name),'deepseek-douyin-launcher');
  await page.evaluate(()=>{
    const v=document.querySelector('video');
    const canvas=document.createElement('canvas');
    canvas.width=320;canvas.height=180;
    const ctx=canvas.getContext('2d');
    setInterval(()=>{ctx.fillStyle='orange';ctx.fillRect(0,0,320,180);},40);
    v.muted=true;v.srcObject=canvas.captureStream(20);
    document.querySelector('button').onclick=()=>v.play().catch(()=>{});
  });
  await page.click('#play');await pause(250);
  assert.equal(await page.evaluate(()=>document.querySelector('video').paused),true);
  console.log('ok reproduced play being immediately paused on the old landing page');
  const old=page;
  const desktop=new BrowserLauncher(options);
  const open=()=>desktop.open({signal,showPage,interactive:true});
  const result=await open();
  assert.equal(result.mode,'prepare');
  assert.equal(old,page);
  assert.equal(await page.evaluate(()=>document.querySelector('video').paused),true);
  await page.click('#play');await pause(450);
  assert.equal(await page.evaluate(()=>document.querySelector('video').paused),false);
  await open();await pause(125);
  assert.equal(await page.evaluate(()=>document.querySelector('video').paused),false);
  assert.equal(await page.evaluate(()=>document.querySelector('video').currentTime>0),true);
  console.log('ok manual playback progresses, reopening preserves playback');
  await page.evaluate(()=>document.body.insertAdjacentHTML('beforeend','<div id="captcha_container">verification required</div>'));
  await assert.rejects(adoptSharedPreparePage(browser,{signal}),{code:'BROWSER_PREPARE_PROTECTED'});
  await page.evaluate(()=>document.querySelector('#captcha_container').remove());
  assert.equal(await adoptSharedPreparePage(browser,{signal}),page);
  assert.equal((await open()).mode,'watch');assert.equal(page,old);
  console.log('ok protected page still blocked, verified landing page reused');
  let minimized=true,restoreCalls=0,frontCalls=0;
  const mode=new WatchMode({stateDir:process.env.DOUYIN_STATE_DIR});
  mode.target=async()=>({targetId:'fixture',windowId:123,bounds:{windowState:minimized?'minimized':'normal'}});
  const fake={bringToFront:async()=>{frontCalls++},context:()=>({newCDPSession:async()=>({
    send:async(name,options)=>{assert.equal(name,'Browser.setWindowBounds');assert.equal(options.windowId,123);
      assert.equal(options.bounds.windowState,'normal');restoreCalls++;setTimeout(()=>{minimized=false},120)},
    detach:async()=>{}
  })})};
  await mode.revealWindow(fake);await mode.revealWindow(fake);
  assert.equal(restoreCalls,1);assert.equal(frontCalls,2);assert.equal(minimized,false);
  console.log('ok delayed window restoration, normal window preserved');
}
