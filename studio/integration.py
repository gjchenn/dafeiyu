def adapt(path,s,one,label):
    if path=='public/app.js':
        s=one(s,'[xn,qn]=(0,J.useState)(""),','[xn,qn]=(0,J.useState)(window.__pet.draft||""),')
        s=one(s,'let We=(se,De)=>e.request(se,De),', '''(0,J.useEffect)(()=>{const fn=evt=>{if(evt.detail){ce(null);Nt("chat");qn(current=>current.trim()?current+"\\n"+evt.detail:evt.detail);}};window.addEventListener("petdraft",fn);window.petComposerReady=true;return ()=>window.removeEventListener("petdraft",fn)},[]);let We=(se,De)=>e.request(se,De),''')
        a='onChange:M=>{ee(M)}})]}),'
        s=one(s,a,a+'''(0,v.jsx)("p",{className:"pet-policy",children:"以下功能只对许可名单生效。关闭好友互动会同时暂停两项。"}),...["reply","share"].map(kind=>(0,v.jsxs)("div",{className:"switch-row",children:[(0,v.jsx)("span",{children:kind==="reply"?"自动回复新私信":"主动分享视频"}),(0,v.jsx)(Yn,{label:kind==="reply"?"自动回复新私信":"主动分享视频",checked:n?.channels?.[kind]===true,disabled:!o||!n?.channels||r.has("channels"),onChange:value=>i("channels",()=>a("/api/interactions/channel",{channel:kind,enabled:value}))})]},kind)),''')
    if path in ('chat-service.mjs','autonomous-share.mjs','friend-interactions.mjs','app.mjs'):
        s="import {channels,setChannel} from './channels.mjs';\n"+s
    if path in ('chat-service.mjs','autonomous-share.mjs'):
        kind="reply" if path.startswith('chat') else 'share'
        s=s.replace("readFriendInteractionsEnabled(this.stateDir)","(channels(this.stateDir)."+kind+" && readFriendInteractionsEnabled(this.stateDir))")
    if path=='friend-interactions.mjs':
        s=one(s,"const defaults = () => ({ version: 1, enabled: true });","const defaults = () => ({ version: 1, enabled: false });")
        s=one(s,'if (!shareState.enabled && !shareState.paused && !shareState.recoveryRequired) {', '''const allow=channels(this.stateDir);
    if (!allow.share && shareState.enabled) await this.share.configure({enabled:false},{explicit:true});
    if (allow.share && !shareState.enabled && !shareState.paused && !shareState.recoveryRequired) {''')
        s=one(s,'if (active(chatState)) {\n      const browserError', '''if (!channels(this.stateDir).reply) {
      this.abortStart();
      if(active(chatState))await this.chat.stop({preservePending:false,reason:'user-stop'});
      this.status='waiting';this.lastError='';this.waitReason=allow.share?'已暂停私信回复，仅分享给许可对象。':'请选择要开启的互动功能。';return;
    }
    if (active(chatState)) {
      const browserError''')
    if path=='app.mjs':
        s=one(s,"const interactionSnapshot = () =>", """const interactionSnapshot = () => ({...baseInteractionSnapshot(),channels:channels(stateDir)});
  const baseInteractionSnapshot = () =>""")
        s=one(s,"if (url.pathname === '/api/interactions/configure'", """if (url.pathname==='/api/interactions/channel' && request.method==='POST') {
        setChannel(stateDir,await readJson(request));
        await friendInteractions.reconcile();
        return reply(response,200,interactionSnapshot());
      }
      if (url.pathname === '/api/interactions/configure'""")
    return s
