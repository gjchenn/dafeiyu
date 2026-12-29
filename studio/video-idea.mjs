// Only pass a broad theme to the pet, never the work, author or chat text.
const themes=[
 ['猫咪',/猫咪|小猫|猫猫|猫主子|铲屎官|橘猫|布偶猫|猫爪/],
 ['狗狗',/狗狗|狗子|小狗|金毛|哈士奇|柯基|柴犬|边牧/],
 ['手艺',/手工|非遗|木工|剪纸|陶艺|刺绣|编织|雕刻|榫卯/],
 ['美食',/美食|做饭|下厨|烘焙|面包|甜品|火锅|夜宵|菜谱/],
 ['海洋',/海豚|水母|海洋|鲸鱼|深海|潜水|海底|珊瑚/],
 ['自然',/风景|旅行|徒步|晚霞|日落|日出|山川|极光|星空/],
 ['科技',/编程|程序员|写代码|机器人|数码|芯片|机械键盘/],
 ['音乐',/钢琴|吉他|演奏|乐器|唱歌|合唱|小提琴|音乐/],
 ['游戏',/电竞|游戏|通关|闯关|像素风/],
 ['绘画',/素描|绘画|水彩|插画|油画|画画/]
];
export function videoIdea(state){
  if(state?.pageKind!=='video'||state.unsupportedPage||state.loginRequired||state.verificationRequired||state.privateChatVisible||state.blocked||
    state.videoSelection?.ambiguous||state.videoSelection?.identityConflict||state.video?.paused!==false||state.video?.readyState<2)return;
  const title=state.video?.title;
  if(typeof title!=='string'||!title.trim()||title.length>800)return;
  const plain=title.replace(/https?:\/\/\S+|@[^\s#]+/g,' ');
  if(/事故|去世|失踪|遇难|哀悼|灾害|诈骗|虐待|疾病|受伤|私信|隐私|死亡|救命/.test(plain))return;
  return themes.find(([,pattern])=>pattern.test(plain))?.[0];
}
