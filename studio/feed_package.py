from pathlib import Path
root=Path(__file__).resolve().parent

def watch(s,one):
    s=one(s,'      await this.finishRun(status, lastError, lastErrorCode);',
          '''      try { await this.controller.petReleasePlayback?.(this.runId); }
      finally { await this.finishRun(status, lastError, lastErrorCode); }''')
    s=one(s,'  async run() {',(root/'watch-feed.js').read_text(encoding='utf-8')+'\n  async run() {')
    s=one(s,"this.save({shareProgress:null,decisionRetry:null});","this.petSeen=new Set();this.save({shareProgress:null,decisionRetry:null,petWatched:0});")
    s=one(s,"    if (blocker) throw blocker;\n    this.onEvent(redact({ type: 'watch.tool'", """    if (blocker) throw blocker;
    if (this.petSeen && readyVideo(state) && !state.video.paused && !state.videoSelection?.ambiguous && !state.videoSelection?.identityConflict && !this.petSeen.has(state.video.id)) {
      this.petSeen.add(state.video.id);this.save({petWatched:this.petSeen.size});
    }
    this.onEvent(redact({ type: 'watch.tool'""")
    s=one(s,'options: this.optionsService.state().policy, lastDecision:', 'options: this.optionsService.state().policy, petMinimized:!!(ownRun&&this.controller.petRenderer?.runId===this.runId), petWatched:selectedSaved.petWatched||0, lastDecision:')
    s=one(s,'      let resampledPauseId = null;', """      const petAsked=new Set();
      let resampledPauseId = null;""")
    s=one(s,'        const sampleStartedAt = this.now();',"""        if(this.controller.petRenderer && readyVideo(current.state||current)){
          const rolling=await this.petWaitForPlayback(current);
          if(!rolling)throw this.petPausedError();
          if((rolling.state||rolling).video?.id!==(current.state||current).video.id){current=rolling;continue;}
          current=rolling;
        }
        const petModelPaced=options.clipSeconds===0;
        const petStart=(current.state||current).video;
        if(petModelPaced && readyVideo(current.state||current) && petAsked.has(petStart.id)){
          current=await this.petFinishVideo(current,petStart.id,this.now(),0,null,true);
          continue;
        }
        const sampleStartedAt = this.now();""")
    s=one(s,'        watchDecisionMessages(observation);',"""        watchDecisionMessages(observation);
        if(petModelPaced && (petAsked.has(observedState.video.id)||this.petAtEnd(observedState,petStart))){
          current=await this.petFinishVideo(observation,observedState.video.id,this.now(),0,null,true);
          continue;
        }""")
    s=one(s,'try{this.reserveRequest();result=await this.agent.decideWatch({ observation, context, watchOptions: options,',
             '''try{this.reserveRequest();petAsked.add(observedState.video.id);result=await this.petChooseVideo({ observation, context, watchOptions: options,''')
    s=one(s,"        const evidenceId = observation.personaEvidenceId || observation.state?.personaEvidenceId || this.personaMemory.recordObservation",
      """        if(this.source==='api'&&readyVideo(observedState))globalThis.petVideoIdea?.(observedState);
        const evidenceId = observation.personaEvidenceId || observation.state?.personaEvidenceId || this.personaMemory.recordObservation""")
    anchor="        if(decisionError){current=await this.recoverDecision(decisionError);continue;}"
    s=one(s,anchor,"""        if(result?.petBoundary){
          const last=result.petBoundary, page=last.state||last;
          if(!readyWork(page)&&!isLivePreview(page)&&!isLiveRoom(page))
            throw failure('等待模型时播放器已变化，请检查推荐页。','needs_user','WATCH_WORK_UNAVAILABLE');
          current=await this.petFinishVideo(last,observedState.video.id,this.now(),0,null,true);
          continue;
        }
"""+anchor)
    anchor='        let gapTrusted = false, waited = null;'
    s=one(s,anchor,"""        if(petModelPaced && decision.action!=='stop' && this.petAtEnd(freshState,observedState.video)){
          current=await this.petFinishVideo(current,observedState.video.id,this.now(),0,null,true);
          continue;
        }
"""+anchor)
    # Replace the old stay-and-resample branch, leaving the interest update intact.
    start=s.index("        } else if (decision.action === 'stay') {\n          const stayBefore = current, beforeState = freshState;")
    end=s.index('        if (learned && decision.topics.length)',start)
    s=s[:start]+"""        } else if (decision.action === 'stay') {
          let stayed=false;
          current=await this.petFinishVideo(current,observedState.video.id,
            petModelPaced?freshAt:sampleStartedAt,petModelPaced?decision.seconds:options.clipSeconds,
            (from,to,since)=>{
              const sample=this.viewing(evidenceId,from,to,since,'watch:'+this.runId+':stay-view:'+randomUUID());
              if(sample?.accepted===true)stayed=true;
            },petModelPaced);
          if(stayed)learned=this.behavior(evidenceId,'stay')?.accepted===true;
        }
"""+s[end:]
    anchor="        if (['share', 'comment', 'like', 'favorite'].includes(decision.action)) current = await this.execute('douyin_status');"
    s=one(s,anchor,"""        if (['share', 'comment', 'like', 'favorite'].includes(decision.action)) {
          current = await this.execute('douyin_status');
          current=await this.petFinishVideo(current,observedState.video.id,sampleStartedAt,options.clipSeconds,null,petModelPaced);
        }""")
    return s

def options(s,one):
    s=one(s,"mode: 'recommend', topics: [], exclude: []","mode: 'recommend', topics: [], exclude: [], clipSeconds:15")
    s=one(s,"!['mode', 'topics', 'exclude'].includes(key)","!['mode', 'topics', 'exclude', 'clipSeconds'].includes(key)")
    s=one(s,"return { mode: value.mode, topics:", """const clipSeconds=value.clipSeconds===undefined?15:value.clipSeconds;
  if(![0,10,15,30,60].includes(clipSeconds))throw new Error('请选择有效的单条观看时间。');
  return { mode: value.mode, clipSeconds, topics:""")
    s=one(s,"const policy = validateWatchOptions(value); this.state();",
          "const previous=this.state().policy; const policy=validateWatchOptions({...value,clipSeconds:value?.clipSeconds===undefined?previous.clipSeconds:value.clipSeconds});")
    return s

def schedule(s,one):
    # This is a user pause, independent of daily quotas and active hours. No synthetic failures.
    s=one(s,"  policy(){return policyOf", """  holdForUser({explicit=false}={}){
    if(!explicit)throw Error('暂停需要用户确认。');
    this.control(()=>{const ledger=this.ledger();ledger.pausedByUser=true;write(this.ledgerFile,ledger);});
  }
  policy(){return policyOf""")
    s=one(s,"protocol: 'scheduled-watch-v2', policy, last,", "protocol: 'scheduled-watch-v2', policy, pausedByUser:ledger.pausedByUser===true, last,")
    s=one(s,"write(this.policyFile,policy);if(policy.enabled){const ledger=this.ledger();",
            "write(this.policyFile,policy);if(policy.enabled){const ledger=this.ledger();delete ledger.pausedByUser;")
    s=one(s,"    const recovered=await this.recoverRound?.();","    if(this.ledger().pausedByUser)return;\n    const recovered=await this.recoverRound?.();")
    s=one(s,"const failed = ledger.runs.find(item => item.key === slot.key","if(ledger.pausedByUser)return;\n      const failed = ledger.runs.find(item => item.key === slot.key")
    return s

def api(s,one):
    s=one(s,'await controller.applyWatchMode({ minimize: state.silent })','await controller.applyWatchMode({ minimize: false })')
    anchor="      if (url.pathname === '/api/watch/options') {"
    s=one(s,anchor,"""      if(url.pathname==='/api/pet/pace' && request.method==='POST'){
        const input=await readJson(request);
        if(!input||Object.keys(input).length!==1||![0,10,15,30,60].includes(input.clipSeconds))return reply(response,400,{error:'单条观看时间无效。'});
        const result=optionsService.configure({...optionsService.state().policy,clipSeconds:input.clipSeconds},{explicit:true});
        return reply(response,200,result.policy);
      }
"""+anchor)
    return s

def minimized_switch(s,one):
    # Use the site's single-step shortcut only in a managed minimized feed.
    # Keep the same work, origin, geometry and trusted event checks as pointer input.
    s=one(s,'const inspectSwitchInput=({action,currentToken,expectedIdentity,selector})=>{',
          'const inspectSwitchInput=({action,currentToken,expectedIdentity,selector,feedKey})=>{')
    s=one(s,"      const types=element?['pointerdown','mousedown','mouseup','click']:['wheel'];",
          """      const neutral=()=>[document.body,document.documentElement].includes(document.activeElement)
        && ![...document.querySelectorAll('[role="dialog"],[aria-modal="true"],[role="menu"],[data-e2e="im-dialog"]')].some(visible);
      if(feedKey && !neutral())return false;
      const types=feedKey?['keydown']:element?['pointerdown','mousedown','mouseup','click']:['wheel'];""")
    s=one(s,'if(!entry.armed||!event.isTrusted)return;',
          "if(!entry.armed||!event.isTrusted||feedKey&&event.key!=='ArrowDown')return;")
    s=one(s,'targetMatches=element?target&&',"""targetMatches=feedKey?
          neutral() && target===document.activeElement && !event.repeat && !event.shiftKey && !event.ctrlKey && !event.altKey && !event.metaKey :
          element?target&&""")
    assert s.count("event.type===(element?'click':'wheel')")==2
    s=s.replace("event.type===(element?'click':'wheel')","event.type===(feedKey?'keydown':element?'click':'wheel')")
    s=one(s,"const installed=await this.page.evaluate(inspectSwitchInput,{currentToken:token,expectedIdentity:beforeIdentity,selector:controlSelector});",
          """const feedKey=!!(this.petRenderer?.page===this.page && direction===1 && expectedVideoId &&
        before.pageKind==='video' && !before.videoSelection?.ambiguous && isRecommendationAddress(before.url) &&
        (await (await this.getWatchMode()).target(this.page)).bounds.windowState==='minimized' &&
        await this.page.evaluate(()=>document.activeElement===document.body||document.activeElement===document.documentElement));
      const installed=await this.page.evaluate(inspectSwitchInput,{currentToken:token,expectedIdentity:beforeIdentity,selector:controlSelector,feedKey});""")
    anchor="      if(control){\n        if(!await armInput())return denied(before,'switch-control-changed');"
    s=one(s,anchor,"""      if(feedKey){
        if(!await armInput())return denied(before,'switch-control-changed');
        aborted(signal);
        await this.page.keyboard.press('ArrowDown');
      }else if(control){
        if(!await armInput())return denied(before,'switch-control-changed');""")
    return s

def core(s,one):
    s=minimized_switch(s,one)
    s=one(s,"if(expectedVideoId!==undefined&&(!['douyin_next','douyin_previous'].includes(name)||",
          "if(expectedVideoId!==undefined&&(!['douyin_next','douyin_previous'].includes(name)&&!(autonomousRunId&&name==='douyin_play')||")
    s=one(s,'预期作品ID只供换片宿主使用','预期作品ID只供换片或自主播放宿主使用')
    a=s.index("          if (mode.state().silent && appliedMode?.executionMode !== 'background') {")
    b=s.index('        await this.checkVideoLimits(name);',a)
    s=s[:a]+"""          if(autonomousRunId)
            await this.petPreparePlayback(this.page,mode,appliedMode,autonomousRunId,signal);
        }
"""+s[b:]
    s=one(s,"await (await this.currentVideo()).evaluate(async(video, play)=>{ if(play) await video.play();else video.pause(); },name==='douyin_play');",
          """if(name==='douyin_play' && autonomousRunId) await this.petStartPlayer(expectedVideoId,signal);
          else await (await this.currentVideo()).evaluate(async(video, play)=>{ if(play) await video.play();else video.pause(); },name==='douyin_play');""")
    return one(s,'async petCaptureFrame(expected, signal) {',
               (root/'watch-background.js').read_text(encoding='utf-8')+'\n  async petCaptureFrame(expected, signal) {')

def ui(s,one,label):
    a=s.index('function Pw(')
    b=s.index('}function ',s.index('pet-limits',a))+1
    v=s[a:b]
    anchor='let m=ce=>'
    v=one(v,anchor,'''let pace=Wt({value:t?.options,initial:{clipSeconds:15},read:val=>({clipSeconds:val?.clipSeconds??15}),encode:val=>val,write:val=>a("/api/pet/pace",val),available:r&&!!t?.options});'''+anchor)
    v=one(v,'ve=he&&(he===te&&t?.recovery||{action:"diagnostics",message:he})','ve=L&&n?.pausedByUser?{action:"resume",message:"已暂停。点「继续观看」开始新一轮。"}:he&&(he===te&&t?.recovery||{action:"diagnostics",message:he})')
    v=one(v,'L?he?"已暂停 · 待处理"','L?n?.pausedByUser?"已暂停":he?"已暂停 · 待处理"')
    v=one(v,'className:"pet-limits",children:[','''className:"pet-limits",children:[
      (0,v.jsx)("div",{className:"pet-limit-row",children:(0,v.jsx)("strong",{children:"单条停留时间"})}),
      (0,v.jsx)("div",{className:"pet-limit-choices",role:"group","aria-label":"单条停留时间",children:[10,15,30,60,0].map(seconds=>(0,v.jsx)("button",{type:"button","data-pace":seconds,"aria-pressed":seconds===pace.draft.clipSeconds,disabled:!r||!t?.options,onClick:()=>pace.edit({clipSeconds:seconds},{immediate:!0}),children:seconds?seconds+" 秒":"模型决定"},seconds))}),
      (0,v.jsx)("div",{className:"pet-limit-hint",children:pace.draft.clipSeconds?"普通视频通常只问一次模型。到时或接近播完就切换，模型回复慢时会延后。":"每轮每条普通视频只问一次。可以直接划走，也可以按兴趣再看 1 秒到 3 分钟。播完就换，不循环。"}),
      (0,v.jsx)(Ht,{status:pace.status}),''')
    v=one(v,'children:he&&!t?.running?"关闭自动观看":"暂停观看"', 'children:(he||n?.pausedByUser)&&!t?.running?"关闭自动观看":"暂停观看"')
    v=one(v,'error:!0,children:c.ready&&ve.action===','error:!n?.pausedByUser,children:c.ready&&ve.action===')
    s=s[:a]+v+s[b:]
    s=one(s,'children:["'+label('自主观看进行中')+' ', 'children:[f?.petMinimized?"已最小化 · ":"","本轮已看 ",f?.petWatched||0," 条 · ",f?.phase==="switching"?"切换中":f?.phase==="model"?"等模型回复":f?.phase==="observing"?"读取画面":"观看中"," ')
    s=one(s,label('静默观看（静音，有窗时最小化）'),'静音后台（支持最小化到任务栏）')
    s=one(s,label('后台观看（无窗口）'),'无窗口后台（切换时重启浏览器）')
    anchor='p&&(0,ae.jsx)("p",{className:"notice",role:"status",children:p==="background"'
    s=one(s,anchor,'''(0,ae.jsx)("div",{className:"pet-limit-hint",children:"想最小化后继续刷？关闭无窗口后台，打开静音后台，开始观看后最小化抖音专用窗口。请保留窗口和观看标签页。遇到登录或安全验证时，点「打开抖音」手动处理。"}),'''+anchor)
    return s

def adapt_feed(path,data,one,label):
    if path=='api-agent.mjs':
        before='  return messages;\n}\n\nexport class ApiAgent'
        return one(data.decode(),before,'''  if(!imagePost&&!live&&watchOptions?.clipSeconds===0)
    messages[1].content[0].text+='\\n当前是单次决策模式。每条普通视频只做一次决定。skip 立即换片，stay 的 seconds 指回复后再看 1 至 10 秒，到时或播放结束就换片。根据内容选择实际需要的秒数，完成互动也会换片。';
'''+before).encode()
    if path=='watch-mode.mjs':
        s=one(data.decode(), "普通窗口可按静默设置静音、最小化。", "静音后台可将抖音专用窗口最小化到任务栏。")
        s=one(s,"visibilityEmulation: false, minimizeManagedWindow:", "visibilityEmulation: true, minimizeManagedWindow:")
        return one(s, ": '没有找到可处理的专用抖音页面；下次浏览时应用。'", ": pages.some(p=>p.applied) ? '专用窗口已静音，保留当前登录。' : '将在专用窗口就绪后静音。'").encode()
    if path=='public/app.js':return ui(data.decode(),one,label).encode()
    fn={'watch-options.mjs':options,'autonomous-watch.mjs':watch,'scheduled-watch.mjs':schedule,'core.mjs':core,'app.mjs':api}.get(path)
    return fn(data.decode(),one).encode() if fn else data
