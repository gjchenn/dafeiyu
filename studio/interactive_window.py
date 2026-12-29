"""Make the desktop's explicit Open and Verify commands reveal the assigned Edge window."""
def launcher(s,one):
    # Keep the original non-interactive launcher's pause policy. An explicit desktop
    # open pauses a newly loaded feed once and releases old persistent listeners.
    anchor='function pauseResult() {'
    s=one(s,anchor,"""function petReleasePreparation() {
  const release=()=>{
    if (location.origin!=='https://www.douyin.com' || window.name!=='deepseek-douyin-launcher') return;
    const entry=window.__dafeiyuPrepareLease;
    if (entry?.version===2 && entry.label===window.name && !entry.adopted && typeof entry.release==='function') entry.release();
  };
  release();
  if (document.readyState==='loading') document.addEventListener('DOMContentLoaded',release,{once:true});
}
"""+anchor)
    s=one(s,'this.installed = new WeakSet();','this.interactive = new WeakSet(); this.installed = new WeakSet();')
    s=one(s,'async open({ signal, showPage = page => page.bringToFront() } = {})',
            'async open({ signal, interactive=false, showPage = page => page.bringToFront() } = {})')
    anchor='    const token=this.preparedOwnership.get(page)?.token'
    s=one(s,anchor,"""    if(interactive) {
      // A preparation tab may still carry v1.7.3's document-wide play interceptor.
      // Do not force a reload, touch forms, or move it into the automatic watch pool.
      if (!this.interactive.has(page)) {
        await page.addInitScript(petReleasePreparation);
        this.interactive.add(page);
      }
      if(page.url()==='about:blank'){
        await abortable(page.evaluate(label=>{window.name=label;},PREPARE_PAGE_NAME),signal);
        await abortable(page.goto(this.homeUrl,{waitUntil:'domcontentloaded',timeout:25000}),signal);
        await abortable(page.evaluate(label=>{
          if(location.origin==='https://www.douyin.com'&&!window.name)window.name=label;
        },PREPARE_PAGE_NAME),signal);
      }
      const owned = await abortable(page.evaluate(label=>location.origin==='https://www.douyin.com' && window.name===label,PREPARE_PAGE_NAME),signal);
      if(!owned)throw new Error('未找到抖音专用准备页，请检查专用窗口。');
      await abortable(page.evaluate(petReleasePreparation),signal);
      if(!reused || claimable) await abortable(page.evaluate(pauseResult),signal);
      worker = this.getWatchState();
      if(worker) return this.showWatch(browser,worker,signal,showPage);
      await abortable(showPage(page),signal);
      return {opened:true,mode:'prepare',reused,paused:null,watchPreserved:false,sessionChanged:false,message:'已显示抖音专用窗口，支持手动播放。'};
    }
"""+anchor)
    return s

def core(s,one):
    # bringToFront alone selects a tab but may leave its Windows window minimized.
    s=one(s,"if (modeChange !== 'visible') return await this.browserLauncher.open({ signal });",
      """if (modeChange !== 'visible') {
          const watchMode = await this.getWatchMode();
          return await this.browserLauncher.open({signal,interactive:true,showPage:page=>watchMode.revealWindow(page)});
        }""")
    s=one(s,'this.browserLauncher.open({ signal, showPage: page => { browsingPage = page; } })',
      'this.browserLauncher.open({ signal, interactive:true, showPage: page => { browsingPage = page; } })')
    s=one(s,'return { href: location.href, verificationRequired, loginRequired, loaded, ready };',
        """return { href: location.href, verificationRequired, loginRequired, loaded, ready,
    preparation:window.name==='deepseek-douyin-launcher' };""")
    s=one(s,'port = PORT, pageSource } = {})','port = PORT, pageSource, includePreparation=false } = {})')
    s=one(s,'const pageLabels = pageSource ? browserPageAliases(pageSource) : null;',"""const pageLabels = pageSource ? browserPageAliases(pageSource) : null;
  if(includePreparation && pageSource==='api')pageLabels.push('deepseek-douyin-launcher');""")
    a=s.index('export async function inspectDedicatedVerification(')
    b=s.index('async function retireDedicatedHost(',a)
    body=one(s[a:b],'const states = results.flatMap','let states = results.flatMap')
    anchor='  if (pageLabels && (states.length !== 1'
    body=one(body,anchor,"""  // Match the launcher's priority: a work page takes precedence over a spare landing tab.
  if(includePreparation && pageSource==='api' && states.some(row=>!row.preparation)) {
    states=states.filter(row=>!row.preparation);
  }
"""+anchor)
    return s[:a]+body+s[b:]

def mode(s,one):
    return one(s,'      const shown = await this.target(page);',"""      let shown = await this.target(page);
      for(let retry=0;retry<8 && shown.windowId===target.windowId && shown.bounds.windowState==='minimized';retry++){
        await new Promise(resolve=>setTimeout(resolve,100));
        shown=await this.target(page);
      }""")

def adapt_window(path,data,one,label):
    if path=='browser-launcher.mjs':return launcher(data.decode(),one).encode()
    if path=='core.mjs':return core(data.decode(),one).encode()
    if path=='watch-mode.mjs':return mode(data.decode(),one).encode()
    if path=='app.mjs':
        s=one(data.decode(),"pageSource:controller.source||'api',signal:","pageSource:controller.source||'api',includePreparation:true,signal:")
        # Verification is no authorization to resume publishing or sharing.
        s=one(s,'    checkWatchVerification: async () => Boolean(config.apiKey) && await controller.isWatchReady?.() === true,',
                '    // Desktop: wait for the explicit Continue action after manual verification.')
        return s.encode()
    if path=='public/app.js':
        s=one(data.decode(),'nn={status:"opened"};',"""const check=await We("/api/browser/watch-verification").catch(()=>null);
        nn=check?.status==="ready"&&check?.verificationRequired===!1?check:{status:"opened",verificationRequired:check?.verificationRequired};""")
        s=one(s,'children:ve.message===','children:c.ready&&ve.action==="verify"?"抖音窗口已就绪，可手动播放。点「继续观看」才会恢复自动观看。":ve.message===')
        s=one(s,'请在抖音专用窗口完成验证，再点「检查验证」。验证通过后，已开启的自动观看可能自行恢复。',
                '点「辅助验证」还原专用窗口。完成登录或验证后，点「检查验证」，再点「继续观看」。')
        s=one(s,'className:"verification-button",disabled:_s,title:Lt?"'+label('抖音需要安全验证')+'":void 0',
              'className:"verification-button",disabled:_s,title:"显示并还原抖音专用窗口，支持手动播放"')
        return s.encode()
    return data
