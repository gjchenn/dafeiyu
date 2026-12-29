"""Desktop-only changes to the upstream watcher, without editing release sources."""
from pathlib import Path
here = Path(__file__).resolve().parent
multiple = '页面上有多个播放器，没能确认当前作品，尚未切换。请回到抖音推荐页，再点「继续观看」。'
not_ready = '当前作品还没准备好，尚未切换。请等视频开始播放，再点「继续观看」。'
paused = '视频暂停了。点「继续观看」可恢复播放。若仍暂停，请先在抖音手动播放一次。'
after = '已尝试切换，但没看到另一条可播放的视频。请检查推荐页是否加载完成，再点「继续观看」。'
legacy = '未确认切换到另一条就绪作品，已停止自主观看。'

def core(s, one):
    player = (here/'watch-player.js').read_text(encoding='utf-8')+'\n'
    # All these callbacks run in isolated browser evaluations.
    s = one(s, 'const element = videoElements[0]?.element;', player+'''
  const primaryPlayer = petPrimary(videoElements);
  const element = (primaryPlayer || videoElements[0])?.element;''')
    s = one(s, 'ambiguous: videoElements.length > 1 || videoIdentityConflict',
            'ambiguous: (videoElements.length > 1 && !primaryPlayer) || videoIdentityConflict')
    match = 'const matches=candidates.filter(candidate=>candidate.id===wanted);'
    s = one(s, match, player+'''
            const primary = petPrimary(candidates);
            if(primary) return primary.id===wanted ? 'video:'+wanted : null;
            '''+match)
    # Use the same primary player when binding the control to a modal.
    s = one(s, "const modal=videos[0]?.closest(", player+"""
        const primary = petPrimary(videos.filter(video=>!video.closest('[data-e2e="im-dialog"],[data-e2e="conversation-item"]')).map(video=>({video})));
        const modal=(primary?.video || videos[0])?.closest(""")
    a = s.index("    const index = await this.page.locator('video').evaluateAll",s.index('  async currentVideo()'))
    b = s.index('    if(index===undefined)',a)
    block = s[a:b].replace('evaluateAll(videos=>videos.map','evaluateAll(videos=>{\n'+player+'const rows = videos.map')
    block = block.replace('return {index,area:painted?', 'return {video,index,area:painted?')
    block = one(block, '.sort((a,b)=>b.area-a.area)[0]?.index);','''.sort((a,b)=>b.area-a.area);
      return (petPrimary(rows) || rows[0])?.index;
    });''')
    return s[:a]+block+s[b:]

def autonomous(s, one):
    old = "['"+legacy+"', 'resume'],"
    s = one(s,old,old+''.join("\n  ['"+text+"', 'resume']," for text in [multiple,not_ready,paused,after]))
    s = one(s,"throw failure('"+legacy+"', 'failed', 'WATCH_SWITCH_UNCONFIRMED');","""const selection = (current.state || current).videoSelection;
            const reason = reasonCode === 'video-identity-not-ready'
              ? (selection?.candidateCount > 1 ? '"""+multiple+"' : '"+not_ready+"""')
              : reasonCode === 'switch-not-confirmed' ? '"""+after+"""' : '未能安全切换视频。请检查抖音页面，再点「继续观看」。';
            throw failure(reason, 'failed', 'WATCH_SWITCH_UNCONFIRMED');""")
    s=one(s,"if ((current.state || current).video?.paused !== false) current = await this.execute('douyin_play');","""if ((current.state || current).video?.paused !== false) {
          const prior = current.state || current;
          if (prior.videoSelection?.identityConflict || (prior.videoSelection?.ambiguous && prior.videoSelection?.candidateCount > 1))
            throw failure('"""+multiple+"""', 'needs_user', 'WATCH_SWITCH_UNCONFIRMED');
          try { current = await this.execute('douyin_play', {}, {expectedVideoId:prior.video?.id}); }
          catch (error) {
            if (!/NotAllowedError|play\\(\\) failed because|playback was prevented/i.test(error?.message || '')) throw error;
            throw failure('请先在抖音页面点一次播放，再点「继续观看」。', 'needs_user', 'WATCH_PLAYBACK_PAUSED');
          }
          const started = current.state || current;
          if (readyVideo(started) && started.video.paused) {
            const recovered = await this.petWaitForPlayback(current,false);
            if (!recovered) throw failure('"""+paused+"""', 'needs_user', 'WATCH_PLAYBACK_PAUSED');
            current = recovered;
          }
        }""")
    # The old implementation took one sample with no delay, then stopped even on buffering.
    # Never replay a decision (especially a social action) after a pause or work change.
    a=s.index("          // 只复查，不替用户按播放。")
    b=s.index("\n        }\n        if (decision.action !== 'stop') current = await this.readyAfterModel",a)
    s=s[:a]+"""          const resumed = await this.petWaitForPlayback(current);
          if (resumed) {
            resampledPauseId = observedState.video.id;
            current = resumed;
            this.save({lastDecision:null, usage:result.usage});
            this.onEvent({type:'watch.decision-discarded', action:decision.action, reasonCode:'transient-pause'});
            continue;
          }"""+s[b:]
    s=one(s,'  async readyAfterModel(current) {',"""  async petWaitForPlayback(current,allowResume=true) {
    const initial = current.state || current;
    const id = initial.video?.id;
    let previous = null, position;
    for (let i = 0; i < 12; i++) {
      this.assertAllowed();
      await this.delayImpl(250, this.abort.signal);
      const snapshot = await this.execute('douyin_status', {}, {allowLoading:true});
      const state = snapshot.state || snapshot;
      if (state.unsupportedPage || state.videoSelection?.identityConflict || state.loginRequired ||
          state.verificationRequired || state.privateChatVisible) return null;
      const work = !state.videoSelection?.ambiguous && playingWork(state);
      if (work && work === previous && (!readyVideo(state) || state.video.time>position+.01)) return snapshot;
      if (readyVideo(state) && state.video.id === id && state.video.ended && !state.videoSelection?.ambiguous)
        return this.recoverAfterStay(snapshot, id);
      // Only a known minimized, muted, autonomous player can resume here.
      // A user-paused foreground player must remain paused.
      if(allowResume && i>=1 && this.runId && this.controller?.petRenderer?.runId===this.runId &&
         readyVideo(state) && state.video.id===id && state.video.paused && !state.videoSelection?.ambiguous){
        this.assertAllowed();
        allowResume=false;
        await this.execute('douyin_play',{}, {expectedVideoId:id});
      }
      previous = work;
      position=state.video?.time;
    }
    return null;
  }
  async readyAfterModel(current) {""")
    s=s.replace("throw failure('视频已暂停。', 'needs_user', 'WATCH_PLAYBACK_PAUSED')",
                "throw failure('"+paused+"', 'needs_user', 'WATCH_PLAYBACK_PAUSED')")
    return s

def ui(s, one, label):
    a=s.index('function Pw(')
    b=s.index('}function ',s.index(label('不限每日观看时长'),a))+1
    v=s[a:b]
    start=v.index('(0,v.jsxs)("details",{children:[(0,v.jsx)("summary",{children:"'+label('高级选项'))
    end=v.index('(0,v.jsx)(Ht,{status:x.status}),',start)+len('(0,v.jsx)(Ht,{status:x.status}),')
    v=v[:start]+v[end:]
    panel=(here/'watch-limits.js').read_text(encoding='utf-8').strip()
    anchor='(0,v.jsxs)("div",{className:"actions",children:[!ve&&'
    v=one(v,anchor,panel+','+anchor)
    v=one(v,'L?he?"'+label('已停止')+'"','L?he?"已暂停 · 待处理"')
    v=one(v,'children:"'+label('暂停观看')+'"','children:he&&!t?.running?"关闭自动观看":"暂停观看"')
    v=one(v,'children:ve.message','''children:ve.message==="'''+legacy+'''"&&t?.lastSwitchDiagnostic?.reasonCode==="video-identity-not-ready"&&t?.lastSwitchDiagnostic?.selection?.candidateCount>1?"'''+multiple+'''":ve.message==="视频已暂停。"?"'''+paused+'''":ve.message''')
    return s[:a]+v+s[b:]

def adapt_watch(path,data,one,label):
    if path=='core.mjs':return core(data.decode(),one).encode()
    if path=='autonomous-watch.mjs':return autonomous(data.decode(),one).encode()
    if path=='public/app.js':return ui(data.decode(),one,label).encode()
    return data
