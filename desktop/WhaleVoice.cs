using System;
using System.Linq;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;

namespace WhaleCompanion {

// All cues belong to this session and are committed only after a bubble is visible.
internal sealed partial class AmbientVoice {
    sealed class Idea {
        internal readonly string Kind,Hint,Motion,Text,Reply;
        internal Idea(string kind,string hint,string motion,string text,string reply=null){
            Kind=kind;Hint=hint;Motion=motion;Text=text;Reply=reply;
        }
    }
    sealed class Aside:Line {
        internal readonly Idea Idea;
        internal readonly bool Manual;
        internal string Motion;
        internal Aside(Line line,Idea idea,bool manual,string action):base(line.Text,line.Status,line.AI,line.AuthFail){
            Idea=idea;Manual=manual;Motion=action;
        }
    }
    static readonly Dictionary<string,Idea> Themes=new Dictionary<string,Idea>{
        {"猫咪",new Idea("video","猫咪","撸猫","猫把爪子揣好了，我的小鳍往哪儿揣？")},
        {"狗狗",new Idea("video","狗狗","用鲸鱼尾巴拍打地面","学会摇尾巴了，海面有点不平静。")},
        {"手艺",new Idea("video","手工艺","轻快记录","我也想学门手艺，给泡泡织个兜。")},
        {"美食",new Idea("video","美食","期待开饭","眼睛吃饱了，肚子说它没收到。")},
        {"海洋",new Idea("video","海洋生物","鲸鱼吐泡泡特效","在海底打个喷嚏，算不算群发消息？")},
        {"自然",new Idea("video","自然风景","东张西望","想把晚霞折成小船，漂到明天早上。")},
        {"科技",new Idea("video","科技和编程","写代码","要是小鳍能盲打，我先给海浪写个撤销键。")},
        {"音乐",new Idea("video","音乐","悠闲哼歌","低音归我，高音让水壶来。")},
        {"游戏",new Idea("video","游戏","玩游戏气急败坏","我按的是跳跃，怎么整片海都跳起来了？")},
        {"绘画",new Idea("video","画画","凭空生花","海水倒进调色盘，蓝色就不够用了。")}
    };
    internal static bool IsTheme(string key){return key!=null&&Themes.ContainsKey(key);}
    static readonly Idea[] Stories={
        new Idea("story","想象自己偷偷开一家奇怪的小店，留个没解决的小麻烦。","轻快记录","桌角的回声铺开张啦，第一单是个哈欠。","回声铺退货了，那个哈欠越传越长。"),
        new Idea("story","给一件不起眼的小东西安个新工作。","原地敲击桌面互动","我任命句号当门卫了。","句号上岗以后，逗号排着队想进来。"),
        new Idea("story","试着做一件只有小蓝鲸才会做的实验。","鲸鱼吐泡泡特效","我把一声嘘装进泡泡里了。","泡泡刚破，整个桌角安静了一秒。"),
        new Idea("story","寄出一件荒唐的小包裹，先不揭晓结果。","放风筝","给云寄了封信，邮票是一片海苔。","云回信了，信封摸起来有点潮。"),
        new Idea("story","捡到一件东西，给它写一句奇妙的招领启事。","东张西望","谁丢了一小截彩虹？我先替它晾着。","那截彩虹晒干了，卷成了一颗糖。"),
        new Idea("story","编个有点笨拙的小发明，别急着说结果。","深度思考碎碎念","我在试做一把专门给鱼用的雨伞。","雨伞做好了，鱼说它更想要条毛巾。")
    };
    static readonly Idea[] Sparks={
        new Idea("musing","把普通小物件放到海底，想一个具体又意外的用途。","原地专心玩魔方","海胆应该很会保管回形针。"),
        new Idea("confession","像跟朋友说悄悄话，承认一个无伤大雅的小失误。","点击回应-害羞惊讶","我刚偷偷练习威严，练出了一个嗝。"),
        new Idea("sound","用轻轻的拟声词，给桌角加一个小音效。","原地敲击桌面互动","笃，笃。是我的灵感在敲门。"),
        new Idea("science","一本正经地报告一个刚发现的荒唐小规律。","轻快记录","研究发现，空盘子最擅长装无辜。"),
        new Idea("quiet","安静地陪伴，允许很短的一句，不劝人做事。","轻快摇摆舞","这一小块安静，咱俩一人一半。"),
        new Idea("wish","说一个很小、很具体、略有点傻的愿望。","放河灯","想攒够一口袋风，去给帆船过生日。"),
        new Idea("twist","先让人以为你很厉害，再用半句自嘲轻轻转弯。","扑克魔术","我会读心术。只会读我自己的。"),
        new Idea("music","给心里突然响起的小曲起个奇怪的名字。","悠闲哼歌","这首曲子叫《最后一口被谁吃了》。"),
        new Idea("snack","想象嘴馋时的小小心虚。","偷吃零食被抓住","饼干掉的渣，能算它的分身吗？"),
        new Idea("stretch","从自己的小鳍、尾巴或圆肚子想一句俏皮话。","超大伸懒腰","伸完懒腰，短短的小鳍还是短短的。"),
        new Idea("wiggle","假装自己在认真排练一个小节目。","可爱宅舞","左鳍先走，右鳍怎么还在等红灯。"),
        new Idea("magic","把一个短暂的感觉变成看得见的小东西。","凭空生花","刚刚那点高兴，长出一片小叶子。")
    };
    static readonly Idea[] Taps={
        new Idea("tap","被轻轻点到，机灵地接一句。","点击回应-元气挥手","到！刚才在给小鳍排班。"),
        new Idea("tap","把这一点当成朋友发来的暗号。","点击回应-开心跃动","收到暗号，今天的接头地点是桌角。"),
        new Idea("tap","被逗了一下，假装严肃却忍不住笑。","点击回应-挠痒咯咯笑","别戳，笑起来我的气泡会漏风。"),
        new Idea("tap","用一句小声的玩笑回应朋友的招呼。","点击回应-害羞惊讶","我刚想找你，咱俩的念头撞了个满怀。"),
        new Idea("tap","好像从桌角探出头，回应一个招呼。","东张西望","是你叫我，还是冰箱开门了？")
    };
    static readonly string[][] Poses={
        new[]{"猫咪|猫猫|猫爪|猫粮|撸猫|喵","撸猫","刚学猫咪呼噜，听起来像小马达。"},
        new[]{"代码|程序|编程|报错|括号|键盘|[Bb][Uu][Gg]","写代码","括号已经配好对了，就我还在加班。"},
        new[]{"魔方|方块","原地专心玩魔方","魔方有六面，我决定先夸好看的那面。"},
        new[]{"跳舞|舞步|扭一扭|宅舞|女仆舞","轻快摇摆舞","刚那步没踩错，我在给拍子让路。"},
        new[]{"冰淇淋|雪糕","吃冰淇淋融化","冰淇淋先化了，还是我先化了？"},
        new[]{"火锅|毛肚","涮火锅","我数到七，锅里的毛肚就开始招手。"},
        new[]{"零食|饼干|薯片","大口吃零食","零食袋的声音比我本人还响。"},
        new[]{"开饭|肚子饿|吃饭|午餐|早餐|晚餐|饭团|饺子","期待开饭","我的肚子已经提前到了饭点。"},
        new[]{"风筝","放风筝","风筝拽着我走，到底谁在放谁呀。"},
        new[]{"哈欠|困了|打瞌睡|小憩|睡觉","哈欠连天","哈欠打到一半，想睡的念头就溜进来了。"},
        new[]{"懒腰|伸展","超大伸懒腰","差一点，我的小鳍就碰到天花板了。"},
        new[]{"吹笛|笛子","吹笛子","刚才那个走音，我叫它海豚音。"},
        new[]{"小提琴|琴弦","小提琴演奏","弓一拉，浪花都站成了五线谱。"},
        new[]{"气球","吹气球","再吹一口，该轮到气球牵我了。"},
        new[]{"泡泡|气泡","鲸鱼吐泡泡特效","这一串泡泡里，最小的那个脾气最大。"},
        new[]{"秋千","荡秋千","荡到最高那一下，我和云平起平坐。"},
        new[]{"照镜|镜子","照镜子","镜子里的鲸每次都跟我抢着眨眼。"},
        new[]{"记下|笔记|记录|归档","轻快记录","记下了，下一页专门留给意外发现。"},
        new[]{"开花|小花|生花","凭空生花","这一朵不用浇水，夸两句就行。"},
        new[]{"哼歌|唱歌|曲子|节拍","悠闲哼歌","我只哼了两句，尾巴已经学会了。"},
        new[]{"游戏|手柄|通关","玩游戏气急败坏","刚才是热身，真的，下一局才算。"},
        new[]{"魔术|扑克牌","扑克魔术","牌藏好了，现在得想想藏在哪儿了。"},
        new[]{"雪人","堆雪人","给雪人捏了条尾巴，现在像我了。"},
        new[]{"尾巴","用鲸鱼尾巴拍打地面","尾巴有自己的意见，刚才那一下算投票。"}
    };

    internal Func<DateTime> Clock=()=>DateTime.UtcNow;
    internal Func<string> TakeTheme=DouyinAssistant.TakeVideoIdea;
    string requested,ambient,previousKind,previousMotion,previousTheme,previousChat,opening,closing;
    DateTime requestedAt,ambientAt,lastTap,continueBy;
    int turns,continueAt,videoAt=-3,chatAt=-3,storyAt=-4;
    readonly Queue<string> kinds=new Queue<string>();
    partial void ClearIdeas(){
        requested=ambient=previousKind=previousMotion=previousTheme=previousChat=opening=closing=null;
        turns=continueAt=0;videoAt=chatAt=-3;storyAt=-4;lastTap=DateTime.MinValue;kinds.Clear();
    }
    static bool BuiltIn(string name){
        return name!=null&&Library.Has(name);
    }
    internal void NoticeMotion(string name,bool chosen){
        if(!BuiltIn(name)||name==Library.Rest)return;
        if(chosen){requested=name;requestedAt=Clock();}
        else {ambient=name;ambientAt=Clock();}
    }
    static string[] Pose(string text){return Poses.FirstOrDefault(item=>Regex.IsMatch(text,item[0]));}
    Idea Draw(Idea[] choices){
        var fresh=choices.Where(i=>!said.Any(s=>Similar(s,i.Text))&&!kinds.Contains(i.Kind)).ToArray();
        if(fresh.Length==0)fresh=choices.Where(i=>!said.Reverse().Take(4).Any(s=>Similar(s,i.Text))).ToArray();
        if(fresh.Length==0)fresh=choices;
        return fresh[rng.Next(fresh.Length)];
    }
    Idea AboutMotion(string key){
        var match=Pose(key);
        var label=key.Substring(key.IndexOf('-')+1);
        var text=match==null?"刚才那招「"+label+"」，小鳍练了好久。":match[2];
        return new Idea("motion","你刚才做的动作是「"+label+"」。用动作结束后的口吻说一个具体的小插曲，别报动作名。",match==null?"点击回应-开心跃动":match[1],text);
    }
    Idea Plan(Options o,Conversation chat,bool hello,bool manual,bool useAI){
        DateTime now=Clock();
        if(requested!=null && now-requestedAt<=TimeSpan.FromMinutes(6))return AboutMotion(requested);
        if(manual){
            if((now-lastTap).TotalSeconds<18&&previousKind!="again")
                return new Idea("again","刚接过一次招呼，又被点到，像老朋友那样俏皮回应。","点击回应-挠痒咯咯笑","还点呀，小鳍都挥出残影了。");
            return Draw(Taps);
        }
        if(hello)return new Idea("hello","刚回到桌角，像久坐的朋友往旁边挪挪，轻轻打个招呼。","点击回应-元气挥手",
            new[]{"我把桌角擦亮了，给咱俩留了个位。","小鳍就位，今天也想捡点新鲜事。","我来啦，顺路给你带了一小截海风。"}[rng.Next(3)]);
        if(opening!=null&&now<=continueBy&&turns>=continueAt){
            if(closing!=null||useAI)
                return new Idea("echo","给你前几句里这件小事一个出乎意料的后续，沿用一个物件，不重讲开头。之前说过「"+opening+"」","点击回应-开心跃动",closing);
        }
        if(useAI&&o.ChatHints&&turns-chatAt>=2){
            var subject=chat.RecentFragments().LastOrDefault();
            if(!String.IsNullOrEmpty(subject)&&subject!=previousChat)
                return new Idea("chat","从最近对话里捡一个无关隐私的意象，换成你自己的小联想。不引用原话，不点名，不说你刚才说过什么。","深度思考碎碎念",null);
        }
        if(o.VideoHints&&turns-videoAt>=3){
            string theme=TakeTheme();
            if(IsTheme(theme)&&(theme!=previousTheme||turns-videoAt>=8))return Themes[theme];
        }
        if(turns-storyAt>=4&&(opening==null||now>continueBy))return Draw(Stories);
        if(ambient!=null&&now-ambientAt<=TimeSpan.FromSeconds(50)&&!kinds.Contains("motion")&&rng.Next(3)==0&&Pose(ambient)!=null)
            return AboutMotion(ambient);
        return Draw(Sparks);
    }
    internal async Task<Line> NextBubble(Options o,Conversation chat,bool hello,bool manual,bool api,bool auth,CancellationToken token){
        var plan=Plan(o,chat,hello,manual,api);
        string hint=plan.Kind=="video"?"刚在抖音刷到的宽泛主题是「"+plan.Hint+"」。借这个主题想一件自己的小事，不虚构具体画面、人物或结局。":plan.Hint;
        var line=api?await Generate(o,chat,hello,token,hint):new Line("",auth?"请更新密钥，已用本地台词":"本地台词",false,auth);
        token.ThrowIfCancellationRequested();
        if(!line.AI){
            if(String.IsNullOrEmpty(plan.Text)||said.Reverse().Take(8).Any(s=>Similar(s,plan.Text)))plan=Draw(Sparks);
            line=new Line(plan.Text,line.Status,false,line.AuthFail);
        }
        string[] match=Pose(line.Text);
        string motion=match==null?plan.Motion:match[1];
        if(motion==previousMotion||!BuiltIn(motion))motion=null;
        return new Aside(line,plan,manual,motion);
    }
    // Settings has its own instance, with no connection to the chat or watch history.
    internal Line Example(){
        var choice=Draw(Sparks);
        Remember(choice.Text);
        return new Aside(new Line(choice.Text,"预览"),choice,false,choice.Motion);
    }
    internal string Gesture(Line line,bool manual,bool expressive){
        var aside=line as Aside;
        if(expressive&&aside!=null&&aside.Motion!=null)return aside.Motion;
        return Library.Pick(manual?"点击回应-":"碎碎念-");
    }
    internal void Delivered(Line line,Conversation chat){
        Remember(line.Text);
        var a=line as Aside;if(a==null)return;
        var plan=a.Idea;var now=Clock();
        previousMotion=a.Motion;previousKind=plan.Kind;
        if(a.Manual)lastTap=now;
        if(plan.Kind=="motion"){requested=null;ambient=null;}
        if(a.Manual)return;
        turns++;kinds.Enqueue(plan.Kind);if(kinds.Count>4)kinds.Dequeue();
        if(plan.Kind=="video"){previousTheme=plan.Hint;videoAt=turns;}
        if(plan.Kind=="chat"){previousChat=chat.RecentFragments().LastOrDefault();chatAt=turns;}
        if(plan.Kind=="echo"||now>continueBy)opening=closing=null;
        if(plan.Kind=="story"){
            opening=Snippet(line.Text);closing=line.AI?null:plan.Reply;
            storyAt=turns;continueAt=turns+2+rng.Next(2);continueBy=now.AddMinutes(35);
        }
    }
}
}
