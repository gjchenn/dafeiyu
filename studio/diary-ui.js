// A diary window only mounts the journal and its local endpoints.
function PetJournalRoot(){
  const h=v.jsx, [client]=J.useState(()=>vw()), [status,set]=J.useState(''),[retry,again]=J.useState(0);
  J.useEffect(()=>{
    let live=true;
    set('');
    client.bootstrap().then(()=>{if(live)set('ready');}).catch(()=>{if(live)set('failed');});
    return ()=>{live=false;};
  },[client,retry]);
  if(status!=='ready')return h('div',{className:'whale-load',children:status==='failed'?
    h('button',{onClick:()=>again(retry+1),children:'重新连接日记本'}):'正在翻开日记…'});
  return h(PetDiaryPage,{api:client.request,connected:true});
}
function PetDiaryPage({api,connected}){
  const h=v.jsx,b=v.jsxs;
  const [data,update]=J.useState(null),[chosen,choose]=J.useState(''),[busy,setBusy]=J.useState(''),[error,warn]=J.useState('');
  const revision=J.useRef(0),pending=J.useRef(false);
  const [artSettings,configure]=J.useState(null),[setup,showSetup]=J.useState(false),[artError,failed]=J.useState('');
  function openSetup(){
    showSetup(true);
    requestAnimationFrame(()=>document.querySelector('.whale-pages')?.scrollIntoView({block:'start'}));
  }
  J.useEffect(()=>{
    if(!connected)return;
    let rev=0;
    const refresh=()=>{
      const id=++rev;
      api('/api/pet/art').then(s=>{if(id===rev){configure(s);failed('')}}).catch(e=>{if(id===rev)failed(e.message)});
    };
    refresh();
    window.addEventListener('petjournalrefresh',refresh);
    window.addEventListener('focus',refresh);
    return ()=>{rev++;window.removeEventListener('petjournalrefresh',refresh);window.removeEventListener('focus',refresh)};
  },[api,connected]);
  const date=chosen||data?.today, entry=data?.date===date?data?.entry:null;
  const days=data?.dates||[],writing=busy==='draft'||data?.writing?.includes(date);
  async function request(action){
    if(!connected||pending.current)return;
    const rev=++revision.current;
    if(action){pending.current=true;setBusy(action)}
    try{
      const url='/api/pet/diary';
      const result=action?await api(url,{date,action}):await api(url+(chosen?'?date='+encodeURIComponent(chosen):''));
      if(revision.current===rev){update(result);warn('');}
    }catch(e){if(rev===revision.current)warn(e.message||'暂时没能翻开日记。')}
    finally{if(action){pending.current=false;setBusy('')}}
  }
  J.useEffect(()=>{
    request();
    const refresh=()=>request();
    const id=setInterval(refresh,12000);
    window.addEventListener('petjournalrefresh',refresh);
    window.addEventListener('focus',refresh);
    return ()=>{clearInterval(id);revision.current++;window.removeEventListener('petjournalrefresh',refresh);window.removeEventListener('focus',refresh)};
  },[connected,chosen]);
  const button=(text,id,fn,main=false)=>h('button',{type:'button',className:main?'whale-primary':'','data-diary':id,onClick:fn,disabled:!!busy||!connected,children:text});
  const subtitle=date?new Date(date+'T00:00:00Z').toLocaleDateString('zh-CN',{timeZone:'UTC',month:'long',day:'numeric',year:'numeric',weekday:'long'}):'';
  const prose=entry&&b('div',{className:'whale-text',children:[
    h('div',{className:'whale-prose',children:entry.body}),
    h('div',{className:'whale-sign',children:'大肥鱼'}),
    entry.source==='local'&&h('small',{children:entry.reason?entry.reason+'，这篇用本地素材写成。':'这篇用本地素材写成。'})
  ]});
  return h('div',{className:'whale-journal',children:b('div',{className:'whale-pages',children:[
    b('header',{children:[
      b('div',{className:'whale-heading',children:[h('img',{src:window.__pet.icon,alt:''}),h('h1',{children:'大肥鱼日记'})]}),
      b('div',{className:'whale-tools',children:[
        button('绘画设置','art-settings',()=>showSetup(!setup)),
        button('日记文件夹','folder',()=>window.chrome.webview.postMessage('journalFolder')),
        !window.__pet.standalone&&button('独立窗口 ↗','window',()=>window.chrome.webview.postMessage('journalWindow'))
      ]})
    ]}),
    artError&&h('p',{role:'alert',children:artError}),
    setup&&artSettings&&h(PetArtSettings,{api,initial:artSettings,done:s=>{configure(s);showSetup(false)}}),
    b('div',{className:'whale-days whale-tools',children:[
      h('input',{'aria-label':'日记日期',type:'date',value:date||'',max:data?.today,disabled:!!busy,onChange:e=>choose(e.target.value)}),
      button('今天','today',()=>choose('')),
      h('select',{'aria-label':'翻阅日记',value:days.includes(date)?date:'',disabled:!days.length||!!busy,onChange:e=>choose(e.target.value),children:[
        h('option',{value:'',disabled:true,children:days.length?'往期日记':'暂无归档'},'none'),
        ...days.map(d=>h('option',{value:d,children:d},d))
      ]})
    ]}),
    error&&h('p',{role:'alert',className:'pet-routine-warning',children:error}),
    b('article',{className:'whale-paper','aria-label':'日记正文',children:[
      b('div',{className:'whale-stamp',children:[h('span',{children:subtitle}),h('span',{children:entry?.saved?'已归档':entry?'草稿':'大肥鱼的手记'})]}),
      h('h2',{children:writing?'正在想今天要写什么…':entry?.title||(!data?'翻开日记…':date===data.today?'今天这一页，留给晚上的我':'这一天还没有日记')}),
      writing?h('p',{role:'status',children:'我在挑一件舍不得忘的小事。'}):entry?.saved?
        h(PetIllustration,{api,date,entry,settings:artSettings,children:prose},date):entry?prose:
        data&&h('p',{children:'你可以先看看草稿。没有留下记录的地方，我会留白。'}),
      !writing&&data&&!entry?.saved&&b('div',{className:'whale-tools',children:[
        button(entry?'重新写草稿':'先写一篇草稿','draft',()=>request('draft'),!entry),
        entry&&button('保存这篇','save',()=>request('save'),true),
        h('small',{children:entry?artSettings?.auto&&!artSettings.local?'保存后会自动请求一幅插画，可能产生费用。':'手动保存后，这一天不会自动重写。':'草稿临时保留，定时写作会使用最新素材。'})
      ]})
    ]}),
    data&&!entry?.saved&&!writing&&b('div',{className:'whale-mini whale-tools',children:[
      h('span',{children:'日记插画'}),h('small',{children:artSettings?.local?'仅本地模式，自动配图已暂停。':artSettings?.auto?'新日记保存后自动配图。'+(artSettings.wall?'新画会在小屋展示 24 小时。':''):artSettings?.configured?'保存这篇后，就能给它画一幅插画。':'先设置独立的绘画接口，保存日记后就能配图。'}),
      !setup&&button(artSettings?.configured?'调整画风':'配置绘画 API','setup',artSettings?.configured?openSetup:openArtApi)
    ]}),
    h(PetRoutineControls,{api,connected,report:true})
  ]})});
}

function openArtApi(){window.chrome.webview.postMessage('artApi')}
function PetArtSettings({api,initial,done}){
  const h=v.jsx,b=v.jsxs;
  const [changes,edit]=J.useState({}),[busy,wait]=J.useState(false),[error,warn]=J.useState('');
  const fields={...initial,...changes};
  if(!initial.configured)fields.auto=false;
  const field=(id,title,values)=>b('label',{className:'wa-'+id,children:[
    h('span',{children:title}),h('select',{value:fields[id],
      onChange:e=>edit({...changes,[id]:e.target.value}),
      children:values.map(([value,label])=>h('option',{value,children:label},value))})
  ]});
  const check=(id,label)=>b('label',{className:'wa-check',children:[
    h('input',{type:'checkbox',checked:fields[id],disabled:id==='auto'&&!initial.configured,onChange:e=>edit({...changes,[id]:e.target.checked})}),h('span',{children:label})
  ]});
  async function save(){
    if(busy)return;
    wait(true);warn('');
    try{
      const {style,size,auto,wall,version}=fields;
      done(await api('/api/pet/art',{action:'preferences',style,size,auto,wall,version}));
    }catch(e){warn(e.message)}finally{wait(false)}
  }
  return b('section',{className:'whale-art whale-setup','aria-label':'绘画设置',children:[
    b('div',{className:'whale-tools wa-connection',children:[
      h('strong',{children:initial.configured?initial.model:'尚未配置绘画接口'}),
      h('button',{type:'button',disabled:busy,onClick:openArtApi,children:'管理绘画 API ↗'})
    ]}),
    b('div',{className:'wa-fields',children:[
      field('style','画风',['大肥鱼蜡笔手账','小鳍涂鸦','小屋单格','蓝鲸贴纸','透明水彩','彩铅手绘','电影光影','像素画','自由发挥'].map(x=>[x,x])),
      field('size','画幅',[['1024x1024','方形 · 1024 × 1024'],['1536x1024','横幅 · 1536 × 1024'],['1024x1536','竖幅 · 1024 × 1536'],['','模型默认']])
    ]}),
    check('auto','每篇新日记自动配一幅画（含手动保存、定时归档和补写）'),
    check('wall','最新画作在小屋展示 24 小时，有新画时提前替换'),
    h('small',{children:'作画会将画面描述和风格发给绘画服务，可能产生费用。自动配图使用过滤后的日记片段，关闭挂画会移除墙上的画，保留原图。'}),
    error&&h('div',{role:'alert',children:error}),
    b('div',{className:'whale-tools',children:[
      h('button',{className:'whale-primary',disabled:busy,onClick:save,children:busy?'保存中…':'保存绘画设置'}),
      h('button',{disabled:busy,onClick:()=>done(initial),children:'取消'})
    ]})
  ]});
}

function PetIllustration({api,date,entry,settings,children}){
  const h=v.jsx,b=v.jsxs,url='/api/pet/art',statusUrl=url+'?date='+date;
  const [art,setArt]=J.useState(null),[scene,describe]=J.useState(''),[show,expand]=J.useState(false);
  const [error,warn]=J.useState(''),[busy,wait]=J.useState(false),[pick,select]=J.useState(''),[image,preview]=J.useState(null);
  const sequence=J.useRef(0),active=J.useRef(null);
  const viewer=J.useRef(null);
  function apply(a){
    if(!a)return;
    if(active.current?.id!==a.id){describe(a.scene);select('');expand(false)}
    if(a.files[0]&&active.current?.files[0]!==a.files[0]){select('');expand(false)}
    active.current=a;setArt(a);
  }
  J.useEffect(()=>{
    const rev=++sequence.current;
    let timer;
    async function read(){
      try{
        const r=await api(statusUrl);
        if(rev===sequence.current)apply(r.art);
      }catch(e){if(rev===sequence.current)warn(e.message)}
      if(rev===sequence.current)timer=setTimeout(read,active.current?.busy?1600:12000);
    }
    if(!busy)read();
    return ()=>{clearTimeout(timer);sequence.current++};
  },[entry.title,entry.body,busy]);
  const file=art?.files.includes(pick)?pick:art?.files[0];
  J.useEffect(()=>{
    if(!file)return;
    let live=true;
    api(statusUrl+'&file='+encodeURIComponent(file)).then(r=>{if(live)preview({file,src:r.url})}).catch(e=>{if(live)warn(e.message)});
    return ()=>{live=false};
  },[file]);
  async function paint(){
    if(!art||art.busy||busy)return;
    wait(true);warn('');
    try{
      const r=await api(url,{action:'paint',date,id:art.id,version:settings.version,scene});
      apply(r.art);
    }catch(e){warn(e.message)}finally{wait(false)}
  }
  const ready=file&&image?.file===file;
  return b('div',{className:'whale-illustrated',children:[
    b('div',{className:'whale-spread',children:[
      ready&&h('button',{className:'whale-photo',type:'button','aria-label':'放大日记插画',title:'点击看大图',
        onClick:()=>viewer.current?.showModal(),children:h('img',{className:'whale-painting',src:image.src,alt:date+' 的日记插画'})}),
      children
    ]}),
    ready&&b('dialog',{ref:viewer,className:'whale-viewer','aria-label':'日记插画大图',onClick:()=>viewer.current?.close(),children:[
      h('img',{src:image.src,alt:entry.title}),h('button',{type:'button',children:'返回日记'})
    ]}),
    b('section',{className:'whale-art whale-inline','aria-label':'插画操作',children:[
    b('div',{className:'whale-tools',children:[
      (art?.busy||busy)&&h('small',{role:'status',children:'正在作画，离开这一页也能继续…'}),
      settings?.local&&h('small',{children:'仅本地模式，已暂停作画'}),
      !settings?.configured?h('button',{className:'whale-primary',onClick:openArtApi,children:'配置绘画 API'}):
      h('button',{disabled:!art||busy||art.busy||settings.local,className:'whale-primary',onClick:()=>expand(!show),children:show?'收起画稿':file?'再画一幅':'给这篇配图'}),
      art?.files.length>1&&h('select',{'aria-label':'插画版本',value:file,onChange:e=>select(e.target.value),children:art.files.map((f,i)=>h('option',{value:f,children:i?'第 '+(art.files.length-i)+' 幅':'最新一幅'},f))}),
      file&&h('button',{onClick:()=>window.chrome.webview.postMessage('journalArtFolder'),children:'打开原图文件夹'}),
      !file&&!show&&!busy&&!art?.busy&&!settings?.local&&h('small',{children:'从日记里挑一幕，也可以自己写画面。'})
    ]}),
    show&&settings?.configured&&!art?.busy&&b('div',{className:'wa-scene',children:[
      h('label',{htmlFor:'wa-scene',children:settings.style+' · 画面描述可自由修改'}),
      h('textarea',{id:'wa-scene',rows:4,maxLength:900,value:scene,onChange:e=>describe(e.target.value)}),
      h('small',{children:'仅将上面的描述和绘画指令发给 '+settings.model+'，生成 1 幅，可能收费。'+(settings.wall?'成画在小屋展示 24 小时，原图保留在日记中。':'')}),
      b('div',{className:'whale-tools',children:[
        h('button',{className:'whale-primary',disabled:busy||!scene.trim(),onClick:paint,children:'开始作画'}),
        h('button',{disabled:busy,onClick:()=>describe(art.scene),children:'还原日记片段'})
      ]})
    ]}),
    (error||art?.problem)&&h('div',{role:'alert',children:error||art?.problem})
    ]})
  ]});
}
