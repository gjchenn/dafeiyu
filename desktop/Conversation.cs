using System;
using System.Linq;
using System.Collections.Generic;
using System.Text.RegularExpressions;

namespace WhaleCompanion {
// Only successful exchanges can be included in later requests. A session lives
// in the UI process and is never part of the serialized desktop settings.
internal sealed class Conversation {
    const int VisibleTurns=50, ContextTurns=8, ContextChars=12000;
    public const int MaxInput=3000;
    readonly List<ChatEntry> entries=new List<ChatEntry>();
    public IEnumerable<ChatEntry> Entries {get{return entries.AsReadOnly();}}
    public int Count {get{return entries.Count;}}
    public string Draft="";
    public event Action Cleared;
    readonly Queue<KeyValuePair<DateTime,string[]>> topics=new Queue<KeyValuePair<DateTime,string[]>>();
    public string[] RecentFragments(){
        return topics.Where(pair=>pair.Key>=DateTime.UtcNow.AddHours(-1)).SelectMany(pair=>pair.Value).ToArray();
    }
    public void Clear(){entries.Clear();Draft="";topics.Clear();if(Cleared!=null)Cleared();}
    public bool Record(string question,string answer){
        string user=AmbientVoice.Snippet(question),response=AmbientVoice.Snippet(answer);
        topics.Enqueue(new KeyValuePair<DateTime,string[]>(DateTime.UtcNow,
            user.Length==0||response.Length==0?new string[0]:new[]{user,response}));
        if(topics.Count>3)topics.Dequeue();
        entries.Add(new ChatEntry("user",question));
        entries.Add(new ChatEntry("assistant",answer));
        if(entries.Count<=VisibleTurns*2)return false;
        entries.RemoveRange(0,2);return true;
    }
    public ChatEntry[] Prompt(string persona,string text){
        var list=new List<ChatEntry>();
        list.Add(new ChatEntry("system",persona+"\n你正在桌宠聊天框里和用户一对一聊天。用自然、亲切的语气直接回应对方，默认用简短的中文纯文本，可分段。需要时给具体建议。你只能看到这段聊天，无法读取屏幕或控制电脑。"));
        int start=entries.Count, left=ContextChars-text.Length;
        while(start>=2 && entries.Count-start<ContextTurns*2){
            left-=entries[start-1].content.Length+entries[start-2].content.Length;
            if(left<0)break;
            start-=2;
        }
        list.AddRange(entries.GetRange(start,entries.Count-start));
        list.Add(new ChatEntry("user",text));
        return list.ToArray();
    }
    public static string Plain(string text){
        var s=Regex.Replace(text??"", @"(?is)<think>.*?(?:</think>|\z)","").Trim();
        if(s.Length==0)throw new Failure("没有收到可显示的内容，请重试。");
        if(s.Length>12000)throw new Failure("回复太长了，试试让它分段回答。");
        return s;
    }
}

internal sealed class ChatHistory {
    public readonly Conversation Fish=new Conversation();
    Profile last;
    int active;
    public bool ProviderChanged(Options o){
        var p=o.Selected;
        return last!=null && (o.Active!=active || p.Base!=last.Base || p.Model!=last.Model ||
            p.Anonymous!=last.Anonymous || p.Secret!=last.Secret || p.Name!=last.Name);
    }
    public void CheckProvider(Options o){
        if(ProviderChanged(o)){Fish.Clear();}
        last=o.Selected.Clone();active=o.Active;
    }
}
}
