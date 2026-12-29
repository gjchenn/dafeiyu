"""Editable whale identity for the desktop build. Never load the user's real card at build time."""
import json
from pathlib import Path

CARD = (Path(__file__).parent/'whale-persona.md').read_text(encoding='utf-8').strip()+'\n'
DEFAULT = json.dumps(CARD, ensure_ascii=False)

def adapt_persona(path, data, one, label):
    if path=='persona-memory.mjs':
        s=data.decode()
        existing=next(line for line in s.splitlines() if line.startswith('const DEFAULT_CARD = '))
        return one(s,existing,'const DEFAULT_CARD = '+DEFAULT+';').encode()
    if path!='public/app.js': return data
    s=data.decode()
    s=one(s,'let pace=Wt({value:t?.options', '''let requestBox=(0,J.useRef)(null),lastCap=(0,J.useRef)(300);
      (0,J.useEffect)(()=>{const saved=e?.policy?.dailyRequests;if(Number.isSafeInteger(saved)&&saved>0)lastCap.current=saved},[e?.policy?.dailyRequests]);
      let pace=Wt({value:t?.options''')
    s=one(s,'children:"'+label('查看当前生效人格')+'"','children:"当前人格与自定义"')
    s=one(s,'onClick:he,children:"'+label('编辑人格')+'"','onClick:he,children:"自定义人格"')
    anchor='(0,Z.jsxs)("label",{className:"field",children:[(0,Z.jsx)("span",{children:"'+label('编辑人格正文，离开输入框自动保存')+'"})'
    s=one(s,anchor,'''(0,Z.jsx)("div",{className:"actions",children:(0,Z.jsx)(le,{
      size:"sm",variant:"outline",disabled:ee||!o||C||ie||p===WHALE_CARD,
      onMouseDown:ev=>ev.preventDefault(),onClick:ev=>{
        const area=ev.currentTarget.closest("details")?.querySelector("textarea");
        if(!area)return;
        I.current+=1;F.current=!0;B.current.draft=WHALE_CARD;u(WHALE_CARD);area.focus();
        x("已填入默认人格。离开输入框保存，点「取消编辑」可以撤销本次输入。");
      },children:"填入大肥鱼默认人格"})}),'''.replace('WHALE_CARD',DEFAULT)+anchor)
    return s.encode()
