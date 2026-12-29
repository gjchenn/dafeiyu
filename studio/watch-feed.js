  petPausedError(){
    return failure('视频进度没有前进。请打开抖音检查缓冲或暂停提示，再点「继续观看」。','needs_user','WATCH_PLAYBACK_PAUSED');
  }
  // One decision per regular video in a model-paced round. Do not send a second
  // request when the site loops, playback resumes or the model response is invalid.
  petAtEnd(state,previous){
    const v=state?.video;
    if(!v||state.videoSelection?.ambiguous||state.videoSelection?.identityConflict)return false;
    return v.ended===true || v.duration>0 && v.time>=v.duration-.10 ||
      previous?.id===v.id && Number.isFinite(previous.time) && v.time<previous.time-.35;
  }
  async petChooseVideo(request){
    if(request.watchOptions.clipSeconds!==0)return this.agent.decideWatch(request);
    const initial=(request.observation.state||request.observation).video;
    const local=new AbortController();
    const signal=AbortSignal.any([local.signal,request.signal]);
    const pending=this.agent.decideWatch({...request,signal});
    let previous=initial;
    try{
      // Check close to the end even if a slow model has not replied. Only a
      // fresh read of the same player can trigger a switch, never this timer.
      while(previous.duration>0 && previous.time>=0 && !previous.paused){
        const ms=Math.min(2500,Math.max(120,Math.round((previous.duration-previous.time-.06)*1000)));
        const winner=await Promise.race([pending,delay(ms,null,{signal})]);
        if(winner!==null)return winner;
        this.assertAllowed();
        const snapshot=await this.execute('douyin_status');
        const state=snapshot.state||snapshot;
        if(!readyVideo(state)||state.video.id!==initial.id||state.videoSelection?.identityConflict||state.videoSelection?.ambiguous)
          return {petBoundary:snapshot};
        if(this.petAtEnd(state,previous))return {petBoundary:snapshot};
        previous=state.video;
      }
      return await pending;
    }finally{local.abort();}
  }

  // Fixed time includes model latency. Model-selected seconds start at the reply.
  async petFinishVideo(current,id,startedAt,seconds,recordStay,modelPaced=false) {
    const deadline=startedAt+seconds*1000;
    let prior=null, slowSince=null, segment=current, since=this.now();
    this.phase='waiting';this.save({phase:this.phase,pendingRequests:0});
    for(;;) {
      this.assertAllowed();
      const state=current.state||current;
      const blocked=watchPageBlocker(state);
      if(blocked)throw blocked;
      if(!readyVideo(state)||state.video.id!==id)return current;
      const v=state.video;
      if(state.videoSelection?.identityConflict||state.videoSelection?.ambiguous)throw failure('作品标识不一致，未执行换片。','needs_user','WATCH_SWITCH_UNCONFIRMED');
      if(v.paused&&!v.ended){
        const resumed=await this.petWaitForPlayback(current);
        if(!resumed)throw failure('视频暂停了。请确认抖音窗口可以播放，再点「继续观看」。','needs_user','WATCH_PLAYBACK_PAUSED');
        current=resumed;prior=null;slowSince=null;continue;
      }
      const now=this.now();
      const wrapped=prior!==null&&v.time<prior-.35;
      const done=now>=deadline||wrapped||v.ended||
        (modelPaced?this.petAtEnd(state):v.duration>0&&v.time>=v.duration*.94);
      // Keep memory based on verified playback, even with 60s pacing.
      if(recordStay && !v.paused && !wrapped && !state.videoSelection?.ambiguous &&
         now>since && (done || now-since>=15000)){
        const start=(segment.state||segment);
        if(!start.videoSelection?.ambiguous && !start.video.paused && v.time>start.video.time)
          recordStay(segment,current,since);
        segment=current;since=now;
      }
      if(done)break;
      if(prior!==null&&Math.abs(v.time-prior)<.01)slowSince??=now;
      else slowSince=null;
      if(slowSince!==null&&now-slowSince>=3000){
        if(!this.controller?.petRenderer)break;
        const rolling=await this.petWaitForPlayback(current);
        if(!rolling)throw this.petPausedError();
        current=rolling;prior=null;slowSince=null;continue;
      }
      prior=v.time;
      const untilEnd=modelPaced&&v.duration>0?Math.max(80,Math.round((v.duration-v.time-.06)*1000)):850;
      await this.delayImpl(Math.max(1,Math.min(850,deadline-now,untilEnd)),this.abort.signal);
      current=await this.execute('douyin_status');
    }
    this.assertAllowed();
    this.phase='switching';this.save({phase:this.phase,pendingRequests:0});
    const switched=await this.execute('douyin_next',{}, {expectedVideoId:id});
    const next=switched.state||switched;
    if(switched.staleObservation===true&&switched.reasonCode==='observed-video-changed'&&
       switched.expectedVideoId===id&&readyVideo(next)&&next.video.id!==id)return switched;
    if(switched.changed===true&&(isLivePreview(next)||readyWork(next)&&currentWorkId(next)!==id))return switched;
    const settled=await this.settledSwitch(switched,id);
    if(settled)return settled;
    const reason=switched.reasonCode==='video-identity-not-ready'?'未确认哪个播放器在前台，尚未切换。':
       switched.reasonCode==='switch-not-confirmed'?'已切换一次，但没有确认新作品开始播放。':'没有找到可用的切换控件。';
    throw failure(reason+'请检查抖音推荐页，确认后点「继续观看」。','needs_user','WATCH_SWITCH_UNCONFIRMED');
  }
