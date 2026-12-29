function PetTastePanel({items}){
  const h=Z.jsx, list=Z.jsxs;
  const [filter,setFilter]=J.useState('all');
  const [limit,more]=J.useState(12);
  const groups=[['all','全部'],['like','感兴趣'],['dislike','暂不感兴趣'],['neutral','待观察']];
  const selected=filter==='all'?items:items.filter(item=>item.signal===filter);
  return list('div',{className:'pet-taste',children:[
    h('h2',{children:'正在形成的兴趣'}),
    h('p',{className:'pet-taste-note',children:'每个主题看最近 5 次明确选择，同一作品只算一次。单纯划走或等待模型回复，都不算表态。'}),
    h('div',{className:'pet-taste-tabs',role:'group','aria-label':'筛选兴趣',children:groups.map(([key,name])=>
      list('button',{type:'button','aria-pressed':filter===key,onClick:()=>{setFilter(key);more(12);},
        children:[name,h('span',{children:key==='all'?items.length:items.filter(row=>row.signal===key).length})]},key))}),
    h('div',{className:'interest-records',children:selected.slice(0,limit).map(row=>h(tL,{interest:row},row.key))}),
    !selected.length && h('p',{className:'muted',children:filter==='dislike'?'还没有明确不喜欢又实际划走的主题。':'还没有这类兴趣记录。'}),
    selected.length>limit && h('button',{type:'button',className:'pet-taste-more',onClick:()=>more(n=>n+12),children:'再看一些'})
  ]});
}
