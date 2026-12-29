// Offline browser test. Intercept every network request before opening the fixture URL.
import assert from 'node:assert/strict';
import path from 'node:path';
import {pathToFileURL} from 'node:url';
import {mkdirSync, mkdtempSync} from 'node:fs';
const root=path.resolve(process.argv[2]||'edge-check/watch-candidate');
const load=name=>import(pathToFileURL(path.join(root,name+'.mjs')));
mkdirSync('edge-check',{recursive:true});
const user=mkdtempSync(path.resolve('edge-check/watch-user-'));
const systemProfile=process.env.USERPROFILE;
process.env.USERPROFILE=user;
process.env.DOUYIN_STATE_DIR=path.join(user,'state');
process.env.DOUYIN_RUNTIME_LOCATION_FILE=path.join(user,'location.json');
process.env.DEEPSEEK_SHARED_MEMORY_DB=path.join(user,'memory','shared.sqlite');
const {chromium}=await load('playwright-runtime');
const {BrowserController,readPageState}=await load('core');
const {AutonomousWatch}=await load('autonomous-watch');
const legacy=process.argv.includes('--legacy');
const mini=process.argv.includes('--minimized');
import {spawn} from 'node:child_process';
import {readFileSync} from 'node:fs';
import {setTimeout as pause} from 'node:timers/promises';
const profile=path.join(user,'isolated');
mkdirSync(profile);
const edge=spawn('C:\\Program Files (x86)\\Microsoft\\Edge\\Application\\msedge.exe',
 ['--user-data-dir='+profile,...(mini?['--enable-automation','--disable-background-timer-throttling','--disable-backgrounding-occluded-windows','--disable-renderer-backgrounding']:['--headless=new']),'--disable-background-networking','--no-first-run','--no-default-browser-check','--disable-sync','--disable-extensions','--mute-audio',
 '--remote-debugging-address=127.0.0.1','--remote-debugging-port=0','about:blank'],
 {env:{...process.env,USERPROFILE:systemProfile},stdio:'ignore',windowsHide:true});
edge.unref();
let endpoint;
for(let i=0;i<100;i++){
  try{
    const [port,ws]=readFileSync(path.join(profile,'DevToolsActivePort'),'utf8').trim().split(/\r?\n/);
    if(/^\d+$/.test(port)&&ws?.startsWith('/devtools/browser/')) { endpoint='ws://127.0.0.1:'+port+ws;break; }
  }catch{}
  await pause(125);
}
assert(endpoint,'isolated headless Edge did not launch');
const browser=await chromium.connectOverCDP(endpoint);
try{
  if(process.argv.includes('--window')){
    const {testWindow}=await import('./watch-window.test.mjs');
    await testWindow(browser,load);
  }
  const context=mini?browser.contexts()[0]:await browser.newContext({viewport:{width:1200,height:720},serviceWorkers:'block'});
  await context.route('**/*',route=>route.fulfill({status:200,contentType:'text/html',body:'<!DOCTYPE html><body></body>'}));
  const page=mini?context.pages()[0]:await context.newPage();
  await page.goto('https://www.douyin.com/recommend');
  const first='1234567890123456789';
  const controller=Object.assign(Object.create(BrowserController.prototype),{
    page, state:()=>page.evaluate(readPageState),checkVideoLimits:async()=>{}
  });
  const next=expectedVideoId=>controller.switchVideo(1,new AbortController().signal,{recordLearning:false,expectedVideoId});
  const fixture=async(mode,arrow=true)=>page.evaluate(({mode,arrow,id})=>{
    document.body.innerHTML='<style>body{margin:0}#feed{position:absolute;top:20px;left:80px;width:900px;height:630px;overflow:hidden}video{position:absolute;inset:0;width:100%;height:100%;background:#ccc}#next{position:absolute;left:1020px;top:300px;height:50px}</style><div id="feed" data-e2e="feed-active-video"><div data-e2e="player-container" id="player"><video id="preload"></video><video id="main"></video></div></div>';
    const player=document.querySelector('#player'), pre=document.querySelector('#preload'), main=document.querySelector('#main');
    for (const v of [main,pre]) {
      if(mode==='native')continue;
      Object.defineProperties(v,{readyState:{value:4},paused:{value:v===pre&&mode!=='competing',writable:true},ended:{value:false,writable:true},currentTime:{value:3},duration:{value:8.1},videoWidth:{value:720},videoHeight:{value:1280}});
      v.play=async()=>{v.paused=false;};
    }
    if(mode==='small')Object.assign(pre.style,{width:'105px',height:'90px'});
    if(mode==='clipped')pre.style.top='94%';
    if(mode==='conflict')main.setAttribute('data-e2e-aweme-id','9876543210123456789');
    if(mode==='login')document.body.insertAdjacentHTML('beforeend','<span>手机扫码登录</span>');
    if(mode==='chat')document.body.insertAdjacentHTML('beforeend','<div data-e2e="im-dialog">chat</div>');
    if(mode==='verify')document.body.insertAdjacentHTML('beforeend','<div id="captcha_container">verify</div>');
    if(mode==='single')pre.remove();
    if(mode==='paused')main.paused=true;
    window.inputs=0;
    const bind=()=>{player.className='video_'+(BigInt(id)+BigInt(window.inputs));};
    bind();
    const advance=()=>{window.inputs++;if(mode!=='stuck')bind()};
    if(arrow){
      document.body.insertAdjacentHTML('beforeend','<button data-e2e="video-switch-next-arrow" id="next">下一条</button>');
      document.querySelector('#next').onclick=advance;
    }else document.querySelector('#feed').addEventListener('wheel',advance);
  },{mode,arrow,id:first});
  const count=()=>page.evaluate(()=>window.inputs);
  await fixture('duplicate');
  if(mini){
    const {WatchMode}=await load('watch-mode');
    const {browserPageLabel}=await load('browser-pages');
    const mode=new WatchMode({stateDir:path.join(user,'mode-state'),source:'api'});
    controller.getWatchMode=async()=>mode;
    mode.configure({silent:true},{explicit:true});
    await page.evaluate(label=>window.name=label,browserPageLabel('api'));
    await page.setViewportSize({width:1200,height:720});
    await fixture('native');
    const ac=new AbortController();
    const refresh=async()=>controller.petPreparePlayback(page,mode,await mode.apply(page),'fixture',ac.signal);
    await refresh();
    assert(!controller.petRenderer);
    await page.evaluate(async()=>{
      document.querySelector('#preload').remove();
      const v=document.querySelector('#main');
      delete v.play;
      document.querySelector('#next').onclick=()=>{window.inputs+=100};
      document.addEventListener('keydown',event=>{
        if(event.key==='ArrowDown'){
          window.inputs++;
          document.querySelector('#player').className='video_1234567890123456790';
        }
      });
      const canvas=document.createElement('canvas');
      canvas.width=320;canvas.height=240;
      const ctx=canvas.getContext('2d');
      setInterval(()=>{ctx.fillStyle='red';ctx.fillRect(0,0,320,240)},40);
      v.srcObject=canvas.captureStream(20);v.muted=true;await v.play();
      document.addEventListener('visibilitychange',()=>{if(document.hidden)v.pause()});
    });
    assert((await mode.minimizeManagedWindow(page)).minimized);
    await pause(450);
    const before=await controller.state();
    console.log('native minimized',before.video?.paused,await page.evaluate(()=>[document.visibilityState,document.hasFocus(),innerWidth,innerHeight]));
    await refresh();
    assert(controller.petRenderer);
    await page.evaluate(()=>document.querySelector('#main').pause());
    await controller.petStartPlayer('1234567890123456799',ac.signal);
    assert((await controller.state()).video.paused);
    await controller.petStartPlayer(first,ac.signal);
    await pause(900);
    const after=await controller.state();
    console.log('minimized playback',after.video?.paused,after.video?.time-before.video?.time);
    assert(!after.video.paused && after.video.time-before.video.time>.2);
    assert.equal((await mode.target(page)).bounds.windowState,'minimized');
    assert.equal((await controller.petCaptureFrame(after.video)).method,'video');
    const switched=await next(first);
    console.log('switch',switched.reasonCode,await count(),switched.state?.video?.id);
    assert(switched.changed,switched.reasonCode);
    assert.equal(await count(),1);
    await fixture('verify');await refresh();
    assert(!controller.petRenderer);
    const blocked=await next(first);
    assert(!blocked.changed && await count()===0);
    assert.equal((await mode.target(page)).bounds.windowState,'minimized');
    await fixture('single');await refresh();
    assert(controller.petRenderer);
    await controller.petReleasePlayback('different-run');
    assert(controller.petRenderer);
    await controller.petReleasePlayback('fixture');
    assert(!controller.petRenderer);
    await refresh();
    assert(controller.petRenderer);
    await mode.revealWindow(page);await refresh();
    assert(!controller.petRenderer);
    console.log('ok minimized playback, frame, switch, verification and restore');
  }else if(legacy){
    const result=await next(first);
    assert.equal(await count(),0);
    assert.equal(result.reasonCode,'video-identity-not-ready');
    console.log('reproduced original failure: two elements, same ID, no input');
  }else{
    await fixture('single');
    const {WatchMode}=await load('watch-mode');
    const {browserPageLabel}=await load('browser-pages');
    const mode=new WatchMode({stateDir:path.join(user,'mode-state'),source:'api'});
    await page.evaluate(label=>window.name=label,browserPageLabel('api'));
    mode.configure({silent:true},{explicit:true});
    const applied=await mode.apply(page);
    assert(applied.applied && applied.muted && !applied.playbackChanged && !applied.focusRequested);
    assert(await page.evaluate(()=>document.querySelector('video').muted && !document.querySelector('video').paused));
    await fixture('single');
    assert(await page.evaluate(()=>document.querySelector('video').muted));
    await fixture('verify');
    const denied=await mode.apply(page);assert(denied.blocked && denied.verificationRequired);
    let touched=false;
    await controller.petPreparePlayback(page,{identity:p=>mode.identity(p),target(){touched=true;}});
    assert(!touched);assert.equal(await count(),0);
    await fixture('single');
    mode.configure({silent:false},{explicit:true});await mode.apply(page);
    assert(await page.evaluate(()=>!document.querySelector('video').muted));
    console.log('ok silent mode mutes replacement video, respects verification, restores sound');
    const origin=await controller.state();
    const realScreenshot=page.screenshot.bind(page);
    let screenshots=0;
    page.screenshot=async()=>{screenshots++;throw new Error('page.screenshot: Timeout 10000ms exceeded.');};
    // Real canvas video stream, kept offline. Check actual JPEG pixel data and both fallback paths.
    await page.evaluate(async()=>{
      const canvas=document.createElement('canvas');
      canvas.width=720; canvas.height=1280;
      const ctx=canvas.getContext('2d');
      const v=document.querySelector('video');v.muted=true;
      v.srcObject=canvas.captureStream(10);
      const started=HTMLVideoElement.prototype.play.call(v);
      ctx.fillStyle='red';ctx.fillRect(0,0,720,1280);
      setTimeout(()=>{ctx.fillStyle='red';ctx.fillRect(0,0,720,1280)},125);
      await started;
    });
    const frame=await controller.petCaptureFrame(origin.video);
    assert.equal(frame.method,'video');
    assert.equal(screenshots,0);
    assert(await page.evaluate(async data=>{
       const im=new Image();im.src='data:image/jpeg;base64,'+data;await im.decode();
       const canvas=document.createElement('canvas'), c=canvas.getContext('2d');c.drawImage(im,0,0);
       const [r,g,b]=c.getImageData(10,10,1,1).data;return r>200&&g<20&&b<20;
    },frame.data.toString('base64')));
    const cap=await controller.capture(0);
    assert.equal(cap.frames.length,1);
    console.log('ok real video decoded without screenshot');
    await page.evaluate(()=>{window.origCanvas=HTMLCanvasElement.prototype.toDataURL;HTMLCanvasElement.prototype.toDataURL=()=>{throw Error('canvas permission denied')}});
    const fallback=await controller.petCaptureFrame(origin.video);
    assert.equal(fallback.method,'surface');
    assert.equal(screenshots,1);
    console.log('ok screenshot timeout recovered through clipped surface');
    await page.evaluate(()=>{HTMLCanvasElement.prototype.toDataURL=window.origCanvas;document.body.insertAdjacentHTML('beforeend','<div id="captcha_container">verify</div>')});
    assert.equal((await controller.capture(0)).frames.length,0);
    assert.equal(screenshots,1);
    assert.equal(await controller.petCaptureFrame(origin.video),null);
    console.log('ok verification blocks all capture paths');
    page.screenshot=realScreenshot;
    if(process.argv.includes('--frames')){console.log('done');}else{
    for(const [mode,arrow,rounds] of [['duplicate',true,3],['clipped',false,2],['small',true,1],['single',true,1]]){
      await fixture(mode,arrow);
      for(let step=0;step<rounds;step++){
        const before=await controller.state();
        assert.equal(before.videoSelection.ambiguous,false,mode);
        assert.equal(await (await controller.currentVideo()).getAttribute('id'),'main');
        const result=await next(before.video.id);
        assert.equal(result.changed,true,mode+' '+result.reasonCode);
        assert.equal(result.after.id,String(BigInt(first)+BigInt(step+1)));
        assert.equal(await count(),step+1);
      }
      console.log('ok',mode,arrow?'arrow':'wheel',rounds);
    }
    await fixture('duplicate');
    assert.equal((await next('7654321012345678901')).staleObservation,true);
    assert.equal(await count(),0);
    console.log('ok stale decision blocked');
    for(const mode of ['competing','conflict','login','verify','chat','stuck']){
      await fixture(mode);
      const outcome=await next(first);
      assert.equal(outcome.changed,false,mode);
      assert.equal(await count(),mode==='stuck'?1:0,mode);
      console.log('ok',mode,outcome.reasonCode);
    }
    await fixture('paused');
    const current = await controller.currentVideo();
    assert.equal(await current.getAttribute('id'),'main');
    await current.evaluate(video=>video.play());
    assert.equal((await controller.state()).video.paused,false);
    assert.equal(await page.locator('#preload').evaluate(video=>video.paused),true);
    console.log('ok continue targets the foreground player');
    await fixture('single');
    await page.evaluate(()=>document.querySelector('#main').paused=true);
    const initial=await controller.state();
    let polls=0;
    const watch=Object.assign(Object.create(AutonomousWatch.prototype),{
      assertAllowed(){},delayImpl:async()=>{},abort:new AbortController(),
      async execute(name){
        assert.equal(name,'douyin_status');
        polls++;
        if(polls===3)await page.evaluate(()=>document.querySelector('#main').paused=false);
        const check=await controller.state();
        if(!check.video.paused)check.video.time+=polls*.25;
        return check;
      }
    });
    assert.equal((await watch.petWaitForPlayback(initial)).video.paused,false);
    assert.equal(polls,4);
    polls=0;watch.execute=async name=>{assert.equal(name,'douyin_status');polls++;return initial};
    assert.equal(await watch.petWaitForPlayback(initial),null);
    assert.equal(polls,12);
    console.log('ok transient pause recovered, persistent pause respected');
    watch.runId='paused-player';
    watch.controller={petRenderer:{runId:watch.runId}};
    let plays=0;
    watch.execute=async(name,args,opts)=>{
      if(name==='douyin_play'){
        assert.equal(opts.expectedVideoId,initial.video.id);
        plays++;return initial;
      }
      assert.equal(name,'douyin_status');
      return initial;
    };
    assert.equal(await watch.petWaitForPlayback(initial),null);
    assert.equal(plays,1);
    watch.execute=async name=>{
      assert.equal(name,'douyin_status');
      return {...initial,video:{...initial.video,paused:false,time:2}};
    };
    assert.equal(await watch.petWaitForPlayback(initial),null);
    console.log('ok bounded resume, stalled player rejected');
    }
  }
  if(process.argv.includes('--taste')){
    const {testTastePanel}=await import('./taste-ui.test.mjs');
    await testTastePanel(browser,root);
  }
}finally{const session=await browser.newBrowserCDPSession();await session.send('Browser.close').catch(()=>{}); await browser.close()}
