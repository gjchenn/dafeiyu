(0,v.jsxs)("div",{className:"pet-limits",children:[
  (0,v.jsxs)("div",{className:"pet-limit-row",children:[
    (0,v.jsx)("strong",{children:"每日自主观看时长"}),
    (0,v.jsxs)("label",{children:[
      (0,v.jsx)("input",{"aria-label":"每日观看上限",type:"number",min:1,step:1,disabled:!r||!e?.policy,
        value:b.unlimitedMinutes?"":b.dailyMinutes,placeholder:b.unlimitedMinutes?"不限":"自定义",
        onChange:ev=>f({dailyMinutes:ev.target.value,unlimitedMinutes:!1})}),"分钟"
    ]})
  ]}),
  (0,v.jsxs)("div",{className:"pet-limit-choices",role:"group","aria-label":"观看时长快捷设置",children:[
    [10,30,60,120].map(mins=>(0,v.jsx)("button",{type:"button","data-minutes":mins,
      disabled:!r||!e?.policy,"aria-pressed":!b.unlimitedMinutes&&Number(b.dailyMinutes)===mins,
      onClick:()=>f({dailyMinutes:mins,unlimitedMinutes:!1},{immediate:!0}),children:mins+" 分钟"},mins)),
    (0,v.jsx)("button",{type:"button","data-limit":"minutes",disabled:!r||!e?.policy,
      "aria-pressed":b.unlimitedMinutes,"aria-label":"不限每日观看时长",
      onClick:()=>f({unlimitedMinutes:!b.unlimitedMinutes,dailyMinutes:Number(b.dailyMinutes)>0?b.dailyMinutes:10},{immediate:!0}),children:"不设限"})
  ]}),
  (0,v.jsxs)("div",{className:"pet-limit-row pet-request-limit",children:[
    (0,v.jsx)("strong",{children:"每日模型请求"}),
    (0,v.jsxs)("label",{children:[
      (0,v.jsx)("input",{"aria-label":"每日观看模型请求上限",ref:requestBox,type:"number",min:1,step:1,disabled:!r||!e?.policy||b.unlimitedRequests,
        value:b.unlimitedRequests?"":b.dailyRequests,placeholder:b.unlimitedRequests?"不限":"自定义",
        onChange:ev=>f({dailyRequests:ev.target.value,unlimitedRequests:!1})}),"次"
    ]}),
    (0,v.jsx)("button",{type:"button","data-limit":"custom-requests",disabled:!r||!e?.policy,
      "aria-pressed":!b.unlimitedRequests,"aria-label":"自定义每日模型请求次数",
      onClick:()=>{
        if(b.unlimitedRequests)f({unlimitedRequests:!1,dailyRequests:lastCap.current},{immediate:!0});
        requestAnimationFrame(()=>{requestBox.current?.focus();requestBox.current?.select()})
      },children:"自定义"}),
    (0,v.jsx)("button",{type:"button","data-limit":"requests",disabled:!r||!e?.policy,
      "aria-pressed":b.unlimitedRequests,"aria-label":"不限每日模型请求次数",
      onClick:()=>{if(!b.unlimitedRequests)f({unlimitedRequests:!0},{immediate:!0})},children:"不设限"})
  ]}),
  e?.daily&&(0,v.jsxs)("div",{className:"pet-usage",children:[
     (0,v.jsxs)("span",{children:["今日已用 ",e.daily.requests," 次"]}),
     (0,v.jsx)("span",{children:e.daily.remainingRequests===null?"今日不限次数":"今日剩余 "+e.daily.remainingRequests+" 次"})
  ]}),
  (0,v.jsx)("div",{className:"pet-limit-hint",children:b.unlimitedMinutes&&b.unlimitedRequests?
    "两项均不设限。仍按下方时段观看，模型用量会持续增加。":
    b.unlimitedMinutes?"输入次数后自动保存。达到上限后暂停观看，每天北京时间零点重新计数。":
    "时长按当天累计。修改后自动保存，输入数字可恢复上限。"}),
  (0,v.jsx)(Ht,{status:x.status})
]})
