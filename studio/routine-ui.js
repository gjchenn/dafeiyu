function PetRoutineControls({api,connected,schedule,report=false,resume,available}) {
  const h=v.jsx, list=v.jsxs;
  const [saved,setSaved]=J.useState(null), [draft,editTime]=J.useState(null),
        [busy,saving]=J.useState(false), [error,show]=J.useState('');
  const current=saved||schedule?.routine;
  const revision=J.useRef(0);
  J.useEffect(()=>{
    if(!connected)return;
    let active=true;
    const load=async()=>{
      const rev=revision.current;
      try{
        const next=await api('/api/pet/routine');
        if(active&&rev===revision.current)setSaved(next);
      }catch(err){if(active&&rev===revision.current)show(err.message);}
    };
    load();
    const timer=setInterval(load,report?30000:5000);
    if(report){window.addEventListener('petjournalrefresh',load);window.addEventListener('focus',load)}
    return ()=>{active=false;clearInterval(timer);window.removeEventListener('petjournalrefresh',load);window.removeEventListener('focus',load)};
  },[connected,report]);
  async function save(change){
    if(!connected||busy)return;
    saving(true);show('');revision.current++;
    try{
      setSaved(await api('/api/pet/routine',change));
      if(change.reportTime)editTime(null);
    }catch(err){show(err.message||'保存失败，请重试。');}
    finally{revision.current++;saving(false);}
  }
  const hint=text=>h('div',{className:'pet-limit-hint',children:text});
  if(!current)return hint(error||'正在读取作息设置…');
  const disabled=busy||!connected;
  const toggle=(key,title)=>list('div',{className:'switch-row',children:[
    h('strong',{children:title}),h(Yn,{label:title,checked:current[key],disabled,onChange:val=>save({[key]:val})})
  ]});
  const message=error&&h('div',{className:'pet-routine-warning',role:'alert',children:error});
  if(report){
    const at=draft??current.reportTime;
    return list('div',{className:'pet-limits pet-routine',children:[
      toggle('reportEnabled','每天自动写日记'),
      current.reportEnabled&&list('form',{className:'pet-limit-row',onSubmit:ev=>{ev.preventDefault();save({reportTime:at})},children:[
        h('label',{htmlFor:'pet-report-time',children:'北京时间'}),
        h('input',{id:'pet-report-time',type:'time',required:true,step:60,value:at,disabled,onChange:ev=>editTime(ev.target.value)}),
        h('button',{type:'submit',disabled:disabled||!at||at===current.reportTime,'data-save-time':true,children:'保存时间'}),
        hint(at!==current.reportTime?'时间尚未保存':'下次写入 '+current.nextReport)
      ]}),
      current.reportEnabled&&toggle('includeLife','记住桌角的小事'),
      hint('开启后记录动作、休息、桌宠聊天主题和过滤后的气泡，写完清理当天素材。聊天仅提取常见话题，不读抖音私信。'),
      hint('写作时将人设、当天的视频片段摘要和选用的素材交给已配置的模型，每次写作请求一次。离线时本地写，错过时间会在下次启动补写。'),
      current.lastAt&&hint('上次归档 '+current.lastAt+' · '+current.lastDay+' 日记'),
      current.notice&&h('div',{className:'pet-routine-warning',children:current.notice}),message
    ]});
  }
  const resting=schedule?.routine?.resting??current.resting;
  return list('div',{className:'pet-routine',children:[
    toggle('selfPaced','让大肥鱼自己决定休息'),
    hint(current.selfPaced?'它可以休息 5、10、20 或 30 分钟。到点且解锁后，仍按允许时段和剩余额度观看。手动暂停后只能由你继续。':'按原有时段和额度连续观看，不新增自主休息。'),
    resting&&schedule?.policy?.enabled&&!schedule?.pausedByUser&&list('div',{className:'pet-usage',children:[
      h('span',{children:'大肥鱼休息到 '+(schedule?.routine?.returnAt||current.returnAt)+'（北京时间）'}),
      h('button',{type:'button',disabled:disabled||!available,onClick:resume,children:'现在继续'})
    ]}),
    list('div',{className:'pet-limit-row',children:[
      h('strong',{children:'画面采样'}),
      ...[['adaptive','自适应'],['quick','快速 3 帧']].map(([key,text])=>h('button',{type:'button','data-sampling':key,
        'aria-pressed':current.sampling===key,disabled,onClick:()=>save({sampling:key}),children:text},key))
    ]}),
    hint(current.sampling==='adaptive'?'短视频约 3 秒取 3 帧，超过 12 秒的作品用 5 至 8 秒取 4 帧。临近片尾会少取。':'约 3 秒内最多取 3 帧，适合快速浏览。'),
    message
  ]});
}
