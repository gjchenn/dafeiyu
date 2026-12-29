"""Adapt the two private-message entry points in the packaged desktop runtime."""

def adapt_message_panel(path, data, one):
    if path == 'chat-browser.mjs':
        s = data.decode()
        start = '  async dialog(page, signal, { open = false } = {}) {'
        s = one(s, start, '''  async openMessageEntry(page, entry, signal) {
    // On a hidden tab clickNavigation invokes element.click(). A click on the
    // outer im-entry never reaches the button nested underneath it.
    stop(signal);
    const unavailable = () => Object.assign(new Error('未能唯一定位消息按钮，请检查专用消息页。'), {code:'CHAT_PAGE_NOT_OPEN'});
    if(await entry.count()!==1)throw unavailable();
    const buttons=entry.locator('[data-e2e="something-button"]').filter({visible:true});
    const count=await buttons.count();
    if(count>1)throw unavailable();
    const button=count===1?buttons:entry;
    if(await page.locator('[data-e2e="im-dialog"]:visible').count())return;
    await this.clickNavigation(page,button,signal);
  }
''' + start)
        s=one(s,'if (!await dialog.isVisible()) await this.clickNavigation(page, entry, signal);',
              'if (!await dialog.isVisible()) await this.openMessageEntry(page, entry, signal);')
        s=one(s,'''      const entry = page.locator('[data-e2e="im-entry"]').first();
      if (await entry.count() === 1) await this.clickNavigation(page, entry, signal).catch(() => {});
      await dialog.waitFor({ state: 'visible', timeout: 5000 }).catch(() => {});''',
              '''      return this.dialog(page, signal, { open:true });''')
        s=one(s,"await dialog.waitFor({ state: 'visible', timeout: 4500 });",
              "await dialog.waitFor({ state: 'visible', timeout: 8000 });")
        s=one(s,'''    return status();
  }
  async gotoWithRetry''','''    const current=await status();
    if(current.blocked)return current;
    // In an inactive tab Chromium can leave the 200ms IM drawer transition
    // at t=0 indefinitely. Only settle a verified opening animation, never
    // resize the viewport, move a row, or bypass the subsequent hit tests.
    const inView=el=>{
      const r=el.getBoundingClientRect();
      return r.width>0&&r.height>0&&r.left<innerWidth-4&&r.right>4&&r.top<innerHeight&&r.bottom>0;
    };
    if(!await dialog.evaluate(inView,null,{timeout:1200}).catch(()=>false)){
      await page.waitForTimeout(300);
      stop(signal);
      const checked=await status();
      if(checked.blocked)return checked;
      if(await dialog.count()!==1)throw ambiguous();
      await dialog.evaluate(el=>{
        if(document.visibilityState!=='hidden'||el.getBoundingClientRect().left<innerWidth-1)return;
        const aside=el.closest('aside');
        if(!aside||!globalThis.CSSTransition)return;
        for(let p=el.parentElement;p&&p!==aside;p=p.parentElement){
          if(getComputedStyle(p).position!=='fixed')continue;
          const short=a=>a instanceof CSSTransition&&a.playState==='running'&&a.effect.getTiming().duration<=600;
          const move=p.getAnimations().find(a=>short(a)&&a.transitionProperty==='transform'&&
            ['translate(0px)','translateX(0px)','none'].includes(a.effect.getKeyframes().at(-1)?.transform));
          const grow=aside.getAnimations().find(a=>short(a)&&a.transitionProperty==='width'&&
            parseFloat(a.effect.getKeyframes().at(-1)?.width)>0);
          if(move){move.finish();grow?.finish();}
          break;
        }
      },null,{timeout:1200});
      stop(signal);
      if(!await dialog.evaluate(inView,null,{timeout:1200}).catch(()=>false))throw Object.assign(new Error('消息面板仍在可视区域外，请在专用窗口查看消息。'),{code:'CHAT_PAGE_NOT_OPEN'});
    }
    return current;
  }
  async gotoWithRetry''')
        s=one(s,'''          node.click();
          return true;
        }, point);''','''          // The desktop IM list selects its conversation on mousedown.
          // Stay on the exact marked row. Never dispatch to its avatar, a
          // descendant control, an editor, or a send/forward button.
          if(point.marker&&node.matches('[data-e2e="conversation-item"]')&&node.closest('[data-e2e="im-dialog"]')){
            const init={bubbles:true,cancelable:true,composed:true,view:window,button:0,clientX:point.x,clientY:point.y};
            const stable=()=>node.isConnected&&node.getAttribute('data-deepseek-chat-id')===point.marker&&
              node.contains(document.elementFromPoint(point.x,point.y))&&document.visibilityState==='hidden'&&
              location.origin===point.origin&&node.matches('[data-e2e="conversation-item"]')&&
              node.closest('[data-e2e="im-dialog"]')&&!node.matches(':disabled,[aria-disabled="true"]');
            if(!/^conv:[0-9a-f]{64}$/.test(point.marker)||!stable())return false;
            node.dispatchEvent(new MouseEvent('mousedown',{...init,buttons:1}));
            if(!stable())return true;
            node.dispatchEvent(new MouseEvent('mouseup',{...init,buttons:0}));
            if(!stable())return true;
          }
          node.click();
          return true;
        }, point);''')
        return s.encode()
    if path=='video-forward.mjs':
        s=data.decode()
        anchor='  async prepareContact(recipientId, signal, { backgroundOnly = false } = {}) {'
        s=one(s,anchor,'''  // Only recover before the conversation baseline. Never repeat a send,
  // change a permission, start polling replies or relax identity matching.
  async prepareShareRecipient(recipientId, signal, monitor){
    if(!monitor)return this.prepareContact(recipientId,signal);
    const stored=this.policyContact(recipientId);
    const authorizePrepare=async()=>{
      stop(signal);
      await monitor();
      const current=this.policyContact(recipientId);
      if(!matchesAuthorizedContact(stored,current)||!matchesAuthorizedContact(current,stored))
        throw new Error('许可对象已变更，未继续准备分享。');
      stop(signal);
    };
    await authorizePrepare();
    const check=()=>this.prepareContact(recipientId,signal,{backgroundOnly:true});
    try {return await check();}
    catch(error){
      if(error?.code!=='CHAT_PAGE_NOT_OPEN')throw error;
      await authorizePrepare();
      const result=await this.chatBrowser.prepareChat({signal,automatic:true,authorizePrepare,allowForegroundBrowsing:true});
      if(!result?.prepared)throw Object.assign(new Error('消息页需要登录或验证，请在专用窗口完成。'),{code:'CHAT_LOGIN_REQUIRED',needsUserAction:true});
      await authorizePrepare();
      return check();
    }
  }
''' + anchor)
        s=one(s,'const contact = await this.prepareContact(recipientId, signal, { backgroundOnly: Boolean(authorize) });',
              "const contact = await this.prepareShareRecipient(recipientId, signal, authorize ? () => authorized('monitor') : null);")
        return s.encode()
    return data
