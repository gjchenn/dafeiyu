  // Only the dedicated watch tab may keep rendering. Never restore the native
  // window, activate a different tab, or change the account/browser profile.
  async petReleasePlayback(runId) {
    const lease=this.petRenderer;
    if(!lease || runId && lease.runId!==runId)return;
    this.petRenderer=null;
    lease.signal?.removeEventListener('abort',lease.release);
    lease.page.off('close',lease.release);
    lease.page.off('framenavigated',lease.navigate);
    try { await lease.session.send('Emulation.setFocusEmulationEnabled',{enabled:false}); }
    catch {} finally { await lease.session.detach().catch(()=>{}); }
  }
  async petPreparePlayback(page,mode,applied,runId,signal) {
    if(!runId||!applied?.silent||!applied.applied||applied.blocked||applied.executionMode==='background'||
       applied.executionMode!=='visible'&&this.getBrowserMode().state().recordedMode!=='visible')
      return this.petReleasePlayback();
    const target=await mode.target(page);
    if(target.bounds.windowState!=='minimized')return this.petReleasePlayback();
    const prior=this.petRenderer;
    if(prior?.page===page && prior.runId===runId && prior.targetId===target.targetId)return;
    await this.petReleasePlayback();
    const identity=await mode.identity(page);
    if(!identity.managed||identity.blocked||identity.origin!=='https://www.douyin.com')return;
    const state=await this.evaluatePage(readPageState,undefined,signal);
    if(state.loginRequired||state.verificationRequired||state.privateChatVisible||state.unsupportedPage)return;
    aborted(signal);
    const session=await page.context().newCDPSession(page);
    const release=()=>{ if(this.petRenderer?.session===session)void this.petReleasePlayback(runId); };
    const navigate=frame=>{ if(frame===page.mainFrame())release(); };
    this.petRenderer={session,runId,targetId:target.targetId,page,signal,release,navigate};
    page.once('close',release);
    page.on('framenavigated',navigate);
    signal?.addEventListener('abort',release,{once:true});
    try {
      aborted(signal);
      await session.send('Emulation.setFocusEmulationEnabled',{enabled:true});
    } catch(error) {
      await this.petReleasePlayback(runId);
      aborted(signal);
      throw Object.assign(new Error('最小化后播放器无法保持运行。请还原抖音专用窗口，再点「继续观看」。'),
        {watchStatus:'needs_user',code:'WATCH_PLAYBACK_PAUSED',cause:error});
    }
  }
  async petStartPlayer(expectedVideoId,signal) {
    const id=expectedVideoId || (await this.state({record:false})).video?.id;
    if(!id)return;
    aborted(signal);
    // The page validates player identity and blockers in the same browser turn.
    // play() can stay pending while minimized. Verify the media clock on the host.
    await this.evaluatePage(readPageState,{petPlayId:id},signal);
  }
