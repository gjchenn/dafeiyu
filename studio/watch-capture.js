async petCaptureFrame(expected, signal) {
    const { id, viewport:box } = expected;
    const unavailable = () => Object.assign(new Error('暂时读不到视频画面。请还原抖音专用窗口，确认视频正在播放，再点「继续观看」。'),{code:'WATCH_FRAME_UNAVAILABLE',watchStatus:'needs_user'});
    const same = s => !s.loginRequired && !s.verificationRequired && !s.privateChatVisible && !s.unsupportedPage &&
      !s.livePreview && !s.liveRoom && !s.imagePost && s.video?.id === id && s.video.readyState >= 2 &&
      !s.videoSelection?.identityConflict && !s.videoSelection?.ambiguous &&
      ['x','y','width','height'].every(key=>Math.abs(s.video.viewport[key]-box[key])<2);
    // Recheck the foreground player before every fallback. Never reuse a frame across works.
    for (let attempt=0;attempt<2;attempt++) {
      aborted(signal);
      await this.checkVideoLimits('douyin_observe');
      const frame=await this.evaluatePage(readPageState,{petFrameId:id},signal);
      if (frame?.jpeg) return {data:Buffer.from(frame.jpeg,'base64'),at:frame.at,method:'video'};
      if (frame?.fallback) break;
      const check=await this.state({record:false});
      if(!same(check))return null;
      if(attempt===1)throw unavailable();
      await wait(250,signal);
    }
    const clip={x:box.x,y:box.y,width:box.width,height:box.height};
    for (const method of ['viewport','surface']) {
      aborted(signal);
      const fresh=await this.state({record:false});
      if(!same(fresh))return null;
      await this.checkVideoLimits('douyin_observe');
      aborted(signal);
      try {
        let data;
        if(method==='viewport') {
          data=await this.page.screenshot({type:'jpeg',quality:65,clip,animations:'allow',caret:'initial',timeout:3000});
        } else {
          const page=this.page;
          let timer, session, finished=false;
          const read=async()=>{
            session=await page.context().newCDPSession(page);
            if(finished || signal?.aborted){await session.detach().catch(()=>{});return null;}
            const result=await session.send('Page.captureScreenshot',{format:'jpeg',quality:65,clip:{...clip,scale:1},captureBeyondViewport:false,fromSurface:true});
            return Buffer.from(result.data,'base64');
          };
          try {
            data=await Promise.race([read(),new Promise(resolve=>{timer=setTimeout(()=>resolve(null),3200);})]);
          } finally {
            finished=true; clearTimeout(timer);
            if(session)void session.detach().catch(()=>{});
          }
        }
        aborted(signal);
        if(data?.length>100 && data[0]===255 && data[1]===216) return {data,at:fresh.video.time,method};
      }catch(error){
        aborted(signal);
        if(this.page?.isClosed()||/has been closed|Target closed|disconnected/i.test(error.message))throw error;
      }
    }
    throw unavailable();
  }
