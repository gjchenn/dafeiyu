'use strict';
(() => {
  const host=location.hash.includes('native') && window.chrome && window.chrome.webview;
  const ext=host?'mp4':'webm';
  const q=s=>document.querySelector(s), videos=Array.from(document.querySelectorAll('main>video'));
  const actor=q('#actor'),vacant=q('#vacant'),extra=q('#extra');
  let spriteId=0;
  const post=s=>{if(host)host.postMessage(s)};
  const actions={
    idle:   ['发呆',[],[],'M3 7v13m18 0v-7a3 3 0 0 0-3-3h-6v6M3 16h18 M7.5 10a2 2 0 1 0 .01 4 2 2 0 0 0-.01-4'],
    read:   ['看书',['read_in'],['read_out'],'M12 6C8 3 6 4 2 4v15c4-1 7-1 10 1 3-2 6-2 10-1V4c-4-1-7-1-10 2v14'],
    draw:   ['画画',['draw_in'],['draw_out'],'M12 3a9 9 0 1 0 0 18c4 0-1-6 4-6h2a4 4 0 0 0 4-4c0-5-5-8-10-8 M6.5 13h.5 M9 8h.5 M14 7h.5 M18 10h.5'],
    window: ['看窗外',['window_in'],['window_out'],'M4 20V9a8 8 0 1 1 16 0v11M2 21h20M12 2v19M4 11h16'],
    desk:   ['电脑',['desk_happy_in','desk_mid'],['desk_out'],'M4 17V6a1 1 0 0 1 1-1h14a1 1 0 0 1 1 1v11M2 17h20l-2 3H4zM9 11l2 2 4-4'],
    phone:  ['手机',['grab'],['grab_rev'],'M7 2h10q2 0 2 2v16q0 2-2 2H7q-2 0-2-2V4q0-2 2-2M11 18h2'],
    sleep:  ['睡觉',['sleep_in'],['sleep_out'],'M20 15a9 9 0 0 1-11-11A9 9 0 1 0 20 15ZM14 4h6l-6 6h6'],
    empty:  ['出门',['leave'],['come_back'],'M12 4H4v16h8M10 12h12m-5-5 5 5-5 5']
  };
  const icon=d=>'<svg viewBox="0 0 24 24" aria-hidden="true"><path d="'+d+'"/></svg>';
  const valid=x=>Object.prototype.hasOwnProperty.call(actions,x);
  const focus={desk:'75%',desk_mid:'64%',desk_out:'60%',window:'28%',empty:'50%',draw:'68%',draw_in:'54%',draw_out:'56%',read:'69%',read_in:'55%',read_out:'54%'};
  let active=null, position='idle', target='idle', loop='', working=false, manualPause=false, hidden=false, auto=false, chatTimeout, priorChat, waitStart;
  const delay=ms=>new Promise(resolve=>setTimeout(resolve,ms));
  let tipTimer;
  const frame=document.createElement('button'),gallery=q('#gallery');
  frame.id='wall';frame.hidden=true;frame.title='放大最新的日记插画';
  frame.innerHTML='<img alt="小屋挂画">';
  const stage=q('main');stage.append(frame);
  frame.onclick=()=>gallery.showModal();
  gallery.onclick=()=>gallery.close();
  function fitFrame(){
    if(frame.hidden)return;
    const w=stage.clientWidth,h=stage.clientHeight,k=Math.max(w/1080,h/616);
    const pan=matchMedia('(max-aspect-ratio: 5/4)').matches?parseFloat(focus[document.body.dataset.clip]||'35%')/100:.5;
    const x=(w-1080*k)*pan+583*k,y=(h-616*k)/2+66*k;
    Object.assign(frame.style,{left:x+'px',top:y+'px',width:105*k+'px',height:93*k+'px',fontSize:10*k+'px'});
  }
  new ResizeObserver(fitFrame).observe(stage);
  let job='',beforeJob='',backTimer,started;
  function cancelJob(){job='';clearTimeout(backTimer)}
  function restore(){
    if(!job)return;
    cancelJob();choose(beforeJob);
  }
  function journal(s){
    if(s==='finished'){
      if(job){clearTimeout(backTimer);backTimer=setTimeout(restore,Math.max(1800,5200-(Date.now()-started)))}
      return;
    }
    if(manualPause||spriteBusy)return;
    if(!job)beforeJob=priorChat||target;
    job=s;started=Date.now();clearTimeout(backTimer);
    backTimer=setTimeout(restore,235000);
    choose(s==='writing'?'desk':'draw',true);
  }
  function tip(text){q('#notice').textContent=text;clearTimeout(tipTimer);tipTimer=setTimeout(()=>q('#notice').textContent='',3000)}
  function ui(){
    const state=actions[target][0];
    q('#state').textContent=manualPause?'已暂停':extra.classList.contains('playing')?'桌宠点播':working?'切换中 · '+state:({idle:'正在发呆',desk:'正在用电脑',empty:'已出门',phone:'正在看手机'}[target]||'正在'+state);
    if(job&&!manualPause)q('#state').textContent=job==='writing'?'正在写日记':'正在画日记插画';
    document.querySelectorAll('nav button').forEach(b=>b.setAttribute('aria-pressed',b.dataset.scene===target));
    q('#pause').innerHTML=icon(manualPause?'M7 4l13 8-13 8z':'M8 5v14M16 5v14');
    q('#pause').title=manualPause?'继续':'暂停';
    q('#pause').setAttribute('aria-label',q('#pause').title);
  }
  function pause(value,system=false){
    if(system)hidden=value;else manualPause=value;
    const list=extra.classList.contains('playing')?[vacant,actor]:[active];
    for(const el of list)if(el){if(manualPause||hidden)el.pause();else el.play().catch(()=>tip('视频播放已暂停'))}
    if(!manualPause&&!hidden&&waitStart){waitStart();waitStart=null}
    ui();
  }
  function endSprite(){
    spriteBusy=false;spriteId++;actor.onended=actor.onerror=null;actor.pause();vacant.pause();
    if(!extra.classList.contains('playing'))return;
    extra.classList.remove('playing');ui();
    if(active&&!manualPause&&!hidden)active.play().catch(()=>{});
  }
  async function sprite(url){
    if(!host||!url.startsWith('file:///')||!url.endsWith('.webm')||manualPause)return;
    endSprite();spriteBusy=true;const id=spriteId;
    if(priorChat){clearTimeout(chatTimeout);priorChat=null;target='idle';change()}
    const background=media('empty',hd);
    if(vacant.getAttribute('src')!==background)vacant.src=background;
    actor.src=url;
    try{
      await Promise.all([vacant.play(),actor.play()]);
      if(id!==spriteId)return;
      if(active&&!working)active.pause();
      extra.classList.add('playing');actor.onended=actor.onerror=endSprite;ui();post('sprite');
    }catch(e){if(id===spriteId){endSprite();tip('无法播放这个桌宠动作');post('sprite-failed')}}
  }
  function untilReady(v){
    return new Promise((ok,fail)=>{
      const done=(err)=>{v.onloadeddata=v.onerror=null;clearTimeout(tid);err?fail(Error('视频未就绪')):ok()};
      const tid=setTimeout(()=>done(true),9000);
      v.onloadeddata=()=>done(false);v.onerror=()=>done(true);v.load();
    });
  }
  let hd=!!host, full=!host, generation=0, retryTimer, interrupt, spriteBusy=false;
  const media=(name,enhanced)=>'media/'+(enhanced?'hd-':'')+name+'.'+ext;
  async function play(name,repeat,id,enhanced=false){
    if(hidden||manualPause)await new Promise(r=>waitStart=r);
    if(id!==generation)return;
    const previous=active;
    const v=videos[active===videos[0]?1:0];
    v.loop=repeat;v.muted=true;v.className='';
    v.src=media(name,enhanced);
    await untilReady(v);
    if(id!==generation)return;
    v.playbackRate=repeat?1:1.48;
    if(hidden||manualPause)await new Promise(r=>waitStart=r);
    if(id!==generation)return;
    await v.play();
    if(v.requestVideoFrameCallback)await Promise.race([new Promise(r=>v.requestVideoFrameCallback(r)),delay(240)]);
    if(id!==generation){v.pause();return}
    if(v.error)throw Error('视频解码失败');
    active=v;
    document.body.dataset.clip=name;
    document.body.dataset.quality=enhanced?'hd':'standard';
    document.body.style.setProperty('--focus',focus[name]||'35%');
    requestAnimationFrame(fitFrame);
    if(previous)previous.pause();
    v.style.zIndex='3';v.className='front blend';
    if(hidden||manualPause||extra.classList.contains('playing'))v.pause();
    post('frame:'+name);
    await delay(245);
    if(previous){previous.className='';previous.style.zIndex='';}
    v.style.zIndex='2';v.classList.remove('blend');
    if(!repeat && !v.ended && id===generation)await new Promise((ok,fail)=>{
      let stall=0,last=-1;
      const end=err=>{interrupt=null;clearInterval(watch);v.onended=v.onerror=null;err?fail(Error('视频播放中断')):ok()};
      interrupt=()=>end(false);
      const watch=setInterval(()=>{
        if(hidden||manualPause||spriteBusy)return;
        if(v.ended){end(false);return}
        stall=v.currentTime===last?stall+1:0;last=v.currentTime;
        if(stall>10)end(true);
      },800);
      v.onended=()=>end(false);v.onerror=()=>end(true)
    });
  }
  async function run(){
    if(working)return;
    working=true;ui();
    try{
      while(loop!==target){
        const id=generation, next=target;
        if(full && position!==next){
          const route=[...actions[position][2],...actions[next][1]];
          if(next==='desk'&&Math.random()<.45)route[route.indexOf('desk_happy_in')]='desk_reluctant_in';
          loop='';
          for(const name of route){
            await play(name,false,id);
            if(id!==generation)break;
          }
          if(id!==generation){position='idle';continue}
        }
        try{await play(next,true,id,hd)}
        catch(e){
          if(id!==generation)continue;
          if(!hd)throw e;
          hd=false;post('sd-fallback');tip('已切换为原画质');
          await play(next,true,id);
        }
        if(id===generation){position=next;loop=next}
        else if(active&&document.body.dataset.clip===next)loop='';
      }
    }catch(e){
      tip('片段暂不可用，已保留原画面');post('fault:'+target);
      position=target=loop||'idle';
      if(active&&!manualPause&&!hidden)active.play().catch(()=>{});
      if(!active)retryTimer=setTimeout(run,5000);
    }finally{working=false;ui()}
  }
  function change(){
    clearTimeout(retryTimer);generation++;
    if(interrupt)interrupt();
    ui();run();
  }
  function choose(s,fromJournal=false){
    if(!valid(s))return;
    if(!fromJournal)cancelJob();
    endSprite();
    clearTimeout(chatTimeout);priorChat=null;
    if(target===s&&working){ui();return}
    target=s;change();
  }
  function command(s){
    if(s.startsWith('art:')){
      const image=s.slice(4);
      if(gallery.open)gallery.close();
      frame.hidden=!image;
      for(const img of [frame.firstChild,gallery.querySelector('img')]){
        if(image)img.src='data:image/png;base64,'+image;else img.removeAttribute('src');
      }
      fitFrame();return;
    }
    if(['writing','painting','finished'].includes(s)){journal(s);return}
    if(s.startsWith('sprite:'))cancelJob();
    if(s==='wallpaper'&&gallery.open)gallery.close();
    if(s==='hd'||s==='standard'){
      if(hd!==(s==='hd')){hd=s==='hd';loop='';change()}
      return;
    }
    if(s==='fast'||s==='long'){
      full=s==='long';if(!full&&working&&interrupt)change();
      return;
    }
    if(s.startsWith('sprite:')){sprite(s.slice(7));return}
    if(s==='pause'||s==='resume'){pause(s==='pause');return}
    if(s==='suspend'||s==='wake'){pause(s==='suspend',true);return}
    if(s==='wallpaper'||s==='preview'){
      document.body.classList.toggle('preview',s==='preview');return;
    }
    if(s==='chat'){
      if(target!=='idle'||working||manualPause||hidden||spriteBusy)return;
      choose('phone');priorChat='idle';
      chatTimeout=setTimeout(()=>{if(priorChat==='idle')choose('idle')},14000);
    }else if(valid(s))choose(s);
  }
  for(const [key,a] of Object.entries(actions)){
    const btn=document.createElement('button');btn.dataset.scene=key;
    btn.innerHTML=icon(a[3])+'<span>'+a[0]+'</span>';
    btn.onclick=()=>{if(manualPause){pause(false);post('resumed')}post('picked');choose(key)};q('#picks').append(btn)
  }
  q('#pause').onclick=()=>{pause(!manualPause);post(manualPause?'paused':'resumed')};
  q('#desk').onclick=()=>post('attach');
  if(host){
    document.body.classList.toggle('preview',!location.hash.includes('wallpaper'));
    host.addEventListener('message',e=>{if(e.data==='attachFailed')tip('桌面暂时无法连接，已返回窗口');else command(e.data)});
    post('ready');
  }else{
    auto=true;
    window.wallpaperPropertyListener={
      applyUserProperties(p){
        if(p.activity){auto=p.activity.value==='auto';choose(auto?'idle':p.activity.value)}
        if(p.dim)document.body.style.setProperty('--shade',Math.min(.7,Math.max(0,Number(p.dim.value)/100)));
      },setPaused(value){pause(value,true)}
    };
    const tour=['window','read','phone','desk','draw','sleep'];let i=0;
    setInterval(()=>{if(auto&&!working&&!hidden)choose(position==='idle'?tour[i++%tour.length]:'idle')},45000);
  }
  ui();run();
})();
