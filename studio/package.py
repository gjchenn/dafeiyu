"""Build desk pet backend and renderer from LockyBee's unpacked 1.5.1 api-runtime.
The release sources in upstream/ remain unchanged. No user directories are copied.
"""
import hashlib, zipfile, pathlib, re
from routine_package import adapt_routine
from taste_package import adapt_taste
from message_panel import adapt_message_panel
p=pathlib.Path(__file__).resolve().parent
src=p/'upstream'
out=p/'studio.zip'
def one(s,a,b):
    if s.count(a)!=1:raise RuntimeError(f'Expected one occurrence of {a[:40]}')
    return s.replace(a,b)
def label(s):
    return ''.join('\\u%04X'%ord(c) if ord(c)>127 else c for c in s)
def renderer(s):
    # Desktop API editor is replaced by a route to the native control panel.
    start=s.index('function cL({settings:')
    end=s.index('function Pw({state:',start)
    s=s[:start]+'function cL(){return null}'+s[end:]
    s=one(s,'bl=!t.configured||i,','bl=!1,')
    s=one(s,'onClick:()=>r(!0),children:"'+label('配置模型与 API Key')+'"','onClick:()=>window.douyinDesktop.manage(),children:"管理桌宠 API"')
    s=one(s,'var wl="./assets/brand-KNG5GTST.png"','var wl=window.__pet.icon')
    s=s.replace(label('先在设置中连接 API Key'),'请在桌宠 API 连接页选择模型')
    s=one(s,'onClick:()=>wr(!0),children:"'+label('检查更新')+'"','onClick:()=>location.reload(),children:"刷新"')
    s=s.replace(label('独立 API 版'),'桌宠版')
    a=s.index('(0,v.jsxs)("div",{className:"brand",',s.index('function uL('))
    b=s.index('(0,v.jsx)(le,{variant:"outline",className:"new-task"',a)
    s=s[:a]+s[b:]
    s=one(s,'(0,v.jsx)("h1",{children:"'+label('想让大肥鱼看什么？')+'"})',
        '(0,v.jsxs)("div",{className:"pet-intro",children:[(0,v.jsx)("img",{src:wl,alt:""}),(0,v.jsx)("h1",{children:"今天想看点什么？"}),(0,v.jsx)("p",{children:"发来抖音链接，或告诉我想看的主题。我会边看边记。"}),(0,v.jsx)("div",{className:"pet-seeds",children:[["找个视频","帮我找一条适合下班后做的家常菜视频，整理食材和步骤。"],["提炼要点","帮我总结这条抖音视频的三个重点："],["回顾今天","回顾今天看过的视频，列出最值得记住的内容。"]].map(([label,text])=>(0,v.jsx)("button",{type:"button",onClick:()=>{qn(text);document.querySelector(".composer textarea")?.focus()},children:label},label))})]})')
    for a,b in [(' ',''),('◌ 对话与视频','视频任务'),('☷ 业务设置','助手设置'),('◉ 自主观看记录','观看记录'),('展开快捷控制','快捷控制')]:
        if a!=' ':s=s.replace(label(a),b)
    s=one(s,'(0,v.jsx)("div",{className:"sidebar-label",children:"'+label('最近任务')+'"})','(0,v.jsx)("button",{className:"sidebar-label",onClick:()=>document.body.classList.toggle("show-recent"),children:"最近任务 ▾"})')
    s=one(s,'[en,Nt]=(0,J.useState)("settings")','[en,Nt]=(0,J.useState)("chat")')
    s=one(s,'className:"composer-footer",children:Se?', '''className:"composer-footer",children:[!Ja&&Fi&&p&&(p.manual||p.reasonCode==="disabled")&&(0,v.jsx)("button",{className:"pet-allow",type:"button",disabled:X.has("manual"),onClick:()=>Re("manual",async()=>{u(await We("/api/video/manual",{enabled:!p.manual}))}),children:p.manual?"暂停手动任务":"允许本次手动观看"}),Se?''')
    s=one(s,'\\u2191"})})]})','\\u2191"})]})]})')
    s=one(s,'children:p?.reason||','children:p?.reasonCode==="disabled"?"手动观看仅在本次运行有效，不会启用定时任务。":p?.reason||')
    return s
from integration import adapt
from edge_package import adapt_edge
from watch_package import adapt_watch
from watch_recovery import improve
from interactive_window import adapt_window
from feed_package import adapt_feed
from persona_package import adapt_persona
def patch(path,data):
    if path in ('browser-host.mjs','core.mjs'):
        return adapt_edge(path,data.decode(),one).encode()
    if path in ('api-agent.mjs','app.mjs'):
        data=data.decode().replace('未配置 DeepSeek API Key，请打开本机 API 设置。','请在桌宠的 API 连接页配置模型并关闭本地模式。').replace('DeepSeek 正在判断','桌宠模型正在判断').replace('DeepSeek 请求失败','桌宠模型请求失败').encode()
    if path=='friend-interactions-guard.mjs':
        data=one(data.decode(),"if(error.code==='ENOENT')return true;","if(error.code==='ENOENT')return false;").encode()
    if path in ('public/app.js','app.mjs','chat-service.mjs','autonomous-share.mjs','friend-interactions.mjs'):
        data=adapt(path,data.decode(),one,label).encode()
    if path=='video-limits.mjs':
        return one(data.decode(),'if(schedule)input.enabled=schedule.enabled;','if(schedule)input.enabled=schedule.enabled;if(this.petManual===true)input.enabled=true;').encode()
    if path=='app.mjs':
        s=data.decode()
        s=one(s,"const hostCount = request.rawHeaders.filter", """if (!globalThis.petSession || request.headers['x-pet-session']!==globalThis.petSession) return reply(response,403,{error:'请从桌宠打开助手。'});
      const hostCount = request.rawHeaders.filter""")
        s=one(s,"if (request.method === 'GET' && url.pathname === '/api/video/status') return reply(response, 200, videoLimits.state());","""if (request.method === 'GET' && url.pathname === '/api/video/status') return reply(response, 200, {...videoLimits.state(),manual:!!videoLimits.petManual});
        if(request.method==='POST' && url.pathname==='/api/video/manual'){
          const body=await readJson(request);
          if(typeof body.enabled!=='boolean'||Object.keys(body).length!==1)return reply(response,400,{error:'手动观看设置无效。'});
          if(watchService?.state().running||active||forwardAbort)return reply(response,409,{error:'请先停止正在进行的任务。'});
          videoLimits.petManual=body.enabled;
          if(!body.enabled)await enforceVideo();
          return reply(response,200,{...videoLimits.state(),manual:!!videoLimits.petManual});
        }""")
        s=one(s,"const saved=await watchSchedule.configure(body,{explicit:true});","const saved=await watchSchedule.configure(body,{explicit:true});videoLimits.petManual=false;")
        s=s.replace("script-src 'self' 'unsafe-inline'","script-src 'self'")
        return s.encode()
    if path=='public/index.html':
        return b'<!doctype html><html lang="zh-CN"><head><meta charset="utf-8"><meta name="viewport" content="width=device-width,initial-scale=1"><link rel="stylesheet" href="/app.css"><link rel="stylesheet" href="/pet.css"></head><body><div id="pet-nav"><strong>&#25238;&#38899;&#21161;&#25163;</strong><button id="pet-model"></button></div><div id="root"></div><script src="/pet.js"></script><script type="module" src="/app.js"></script></body></html>'
    if path=='public/app.js':return renderer(data.decode()).encode()
    return data
def sha(data):return hashlib.sha256(data).hexdigest()
assert sha((p/'node/node.exe').read_bytes())=='c6335d08331c23d68b9f2b18adb102002d76ef150b47248e954c507e0d033664'
manifest=[]
with zipfile.ZipFile(out,'w',compression=zipfile.ZIP_DEFLATED,compresslevel=4) as z:
    def add(name,data):
        info=zipfile.ZipInfo(name)
        z.writestr(info,data,compress_type=zipfile.ZIP_DEFLATED,compresslevel=4)
        manifest.append(sha(data)+' '+name)
    for f in sorted(src.rglob('*')):
        if f.is_file():
            path=f.relative_to(src).as_posix()
            assert f.name not in ['.env','api-settings.json','desktop.json','runtime-location.json']
            data=adapt_watch(path,patch(path,f.read_bytes()),one,label)
            data=adapt_window(path,improve(path,data,one,label),one,label)
            data=adapt_feed(path,data,one,label)
            data=adapt_message_panel(path,data,one)
            data=adapt_routine(path,adapt_persona(path,data,one,label),one,label)
            add(path,adapt_taste(path,data,one,label))
    for n in ['node/node.exe','node/LICENSE','node/provenance.json','LICENSE.txt','bridge.mjs','pet-diary.mjs','pet-routine.mjs','video-idea.mjs','channels.mjs','edge-owner.mjs','sdk/Microsoft.Web.WebView2.Wpf.dll','sdk/Microsoft.Web.WebView2.Core.dll','sdk/WebView2Loader.dll','sdk/LICENSE.txt']:add(n,(p/n).read_bytes())
    add('public/pet.css',b'\n'.join((p/n).read_bytes() for n in ['pet.css','watch-limits.css','diary.css','taste.css']))
    add('public/pet.js',(p/'pet.js').read_bytes())
(p/'manifest.txt').write_text('\n'.join(manifest)+'\n',encoding='utf8')
print('Bundled',len(manifest),'files',out.stat().st_size)
