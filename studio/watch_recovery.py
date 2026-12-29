"""Keep assistant-specific recovery code separate from upstream files."""
from pathlib import Path
here=Path(__file__).resolve().parent

def capture(s,one):
    anchor='  return { url: u.href, title: document.title, video, imagePost, liveRoom,'
    s=one(s,anchor,(here/'watch-frame.js').read_text(encoding='utf-8')+'\n'+anchor)
    anchor='  async capture(seconds,signal,{recordLearning=true,sharedCaptureMode}={}) {'
    s=one(s,anchor,(here/'watch-capture.js').read_text(encoding='utf-8')+'\n'+anchor)
    s=one(s,"const data=await this.page.screenshot({type:'jpeg',quality:65,clip:{x,y,width,height},animations:'allow',caret:'initial',timeout:10_000});",
        """const petFrame=await this.petCaptureFrame(state.video,signal);""")
    anchor="frames.push({mimeType:'image/jpeg',data:data.toString('base64'),time:state.video.time,videoId:state.video.id});"
    s=one(s,anchor,"""if(!petFrame || checked.videoSelection?.ambiguous || checked.videoSelection?.identityConflict) {
        throw Object.assign(new Error('播放器仍在切换，没能确认取帧对象。请等待画面稳定，再点「继续观看」。'),{code:'WATCH_FRAME_UNAVAILABLE',watchStatus:'needs_user'});
      }
      frames.push({mimeType:'image/jpeg',data:petFrame.data.toString('base64'),time:petFrame.at,videoId:state.video.id});""")
    return one(s,"采集的是实际视频视口画面；没有音频，只能说明这些采样时刻。","画面来自视频帧或播放器可见区域，可能不含网页叠加字幕。没有音频，只能说明这些采样时刻。")

def routes(s,one):
    anchor="      if (url.pathname === '/api/browser/mode') {"
    return one(s,anchor,"""      if (url.pathname === '/api/browser/watch-verification' && request.method === 'GET') {
        const {inspectDedicatedVerification}=await import('./core.mjs');
        const result=await inspectDedicatedVerification(undefined,{
          profile:controller.browserProfile,controlDir:controller.controlDirectory,port:controller.browserPort,
          pageSource:controller.source||'api',signal:AbortSignal.timeout(10000)
        });
        return reply(response,200,{status:result.status,verificationRequired:result.verificationRequired??null});
      }
"""+anchor)

def errors(s,one):
    s=one(s,"['WATCH_WORK_UNAVAILABLE', 'resume'],","""['WATCH_WORK_UNAVAILABLE', 'resume'],
  ['WATCH_FRAME_UNAVAILABLE', 'resume'],
  ['WATCH_BROWSER_CLOSED', 'browser'],""")
    # Existing on-disk errors also require user-readable recovery actions.
    anchor="  if (lastError.startsWith('专用浏览器宿主启动时间暂时无法核实'))"
    s=one(s,anchor,r"""  if (/page\.screenshot:.*Timeout|waiting for fonts to load/i.test(lastError)) return { action:'resume',message:'上次读取画面超时。新版会优先读取视频帧，点「继续观看」重试。' };
  if (/Target page, context or browser has been closed|Target closed|browser has disconnected/i.test(lastError)) return { action:'browser',message:'抖音专用窗口已关闭或正在重启。请重新打开抖音，再点「继续观看」。' };
"""+anchor)
    anchor="      lastErrorCode = stopActions.has(reason.code) ? reason.code : null;"
    s=one(s,anchor,anchor+r"""
      if (/Target page, context or browser has been closed|Target closed|browser has disconnected/i.test(lastError)) {
        status='needs_user';lastErrorCode='WATCH_BROWSER_CLOSED';
        lastError='抖音专用窗口已关闭或正在重启。请重新打开抖音，再点「继续观看」。';
      } else if (/page\.screenshot:.*Timeout|waiting for fonts to load/i.test(lastError)) {
        status='needs_user';lastErrorCode='WATCH_FRAME_UNAVAILABLE';lastError='读取画面超时。请将抖音窗口还原并确认视频可以播放，再点「继续观看」。';
      }
      lastError=lastError.replace(/\x1b\[[\d;]*m/g,'').split('\nCall log:')[0].slice(0,360);""")
    # Previous player reset while the site is loading. Never repeat an unconfirmed input.
    s=one(s,"const reason = reasonCode === 'video-identity-not-ready'", """const reason = reasonCode === 'switch-not-confirmed' && current.after?.paused && current.after?.time===0
              ? '切换后播放器停在开头，仍是上一条视频。请在专用窗口确认能下滑到下一条，再点「继续观看」。'
              : reasonCode === 'video-identity-not-ready'""")
    return s

def renderer(s,one,label):
    s=one(s,'ed=typeof n?.openBrowserVerification=="function"&&typeof n?.checkBrowserVerification=="function"', 'ed=!0')
    s=one(s,'let nn=await(se?n.checkBrowserVerification():n.openBrowserVerification());','''let nn;
      if(se)nn=await We("/api/browser/watch-verification");
      else {
        if(E?.mode==="background"){
          if(f?.running)throw new Error("请先暂停观看，再切换到有窗口模式完成验证。");
          await We("/api/browser/mode",{mode:"visible"});
        } else await We("/api/browser/open",{});
        nn={status:"opened"};
      }''')
    # Clearly label a background-to-visible switch before the user clicks.
    s=one(s,'children:["'+label('辅助验证')+'",Lt&&','children:[E?.mode==="background"?"切到有窗模式验证":"辅助验证",Lt&&')
    s=one(s,'onClick:()=>c.start(!1),children:"'+label('辅助验证')+'"',
          'onClick:()=>c.start(!1),children:o?.mode==="background"?"切到有窗模式验证":"辅助验证"')
    s=one(s,'c.canCheck&&(0,v.jsx)(le,','(c.canCheck||Be)&&(0,v.jsx)(le,')
    s=one(s,'canCheck:["opened","required","login-required"].includes(Kn)','canCheck:["opened","required","login-required","checking"].includes(Kn)')
    s=one(s,'de&&o?.mode==="background"&&(0,v.jsx)(Ln,','Be&&(0,v.jsx)(Ln,{children:o?.mode==="background"?"在有窗模式下手动完成验证。验证后将保留有窗模式，需要时可自行切回后台。":"请在抖音专用窗口完成验证，再点「检查验证」。验证通过后，已开启的自动观看可能自行恢复。"}),de&&o?.mode==="background"&&(0,v.jsx)(Ln,')
    s=one(s,'"/browser/open":','"/browser/watch-verification":"检查抖音验证","/browser/open":')
    return s

def improve(path,data,one,label):
    if path=='core.mjs':return capture(data.decode(),one).encode()
    if path=='app.mjs':return routes(data.decode(),one).encode()
    if path=='autonomous-watch.mjs':return errors(data.decode(),one).encode()
    if path=='public/app.js':return renderer(data.decode(),one,label).encode()
    return data
