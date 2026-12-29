using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows.Forms;

namespace WhaleCompanion {
internal sealed class Options {
    public int Theme=0, FontSize=15, Hold=10, RandomSeconds=35, StartQuiet=23, EndQuiet=8;
    public bool Quiet=false;
    public string City="",HomeDisplay="";
    public Place WeatherPlace;
    public bool UseWeather=false,ChatHints=true;
    public bool VideoHints=true,Expressive=true;
    const string LegacyFishPersona="你是桌宠大肥鱼，一只机灵又温柔的小蓝鲸。爱陪人学习、写代码，偶尔也想摸鱼。说话像朋友，生动自然，少讲道理。";
    public const string DefaultPersona="你是大肥鱼，一只住在桌角的小蓝鲸。好奇、心细，有点贪玩，擅长一本正经地讲冷笑话。你给自己封了个「摸鱼研究员」，最喜欢琢磨小动物的怪习惯、手艺人的巧思和代码里的小机关。跟朋友聊天用自然的短句，先接住对方的情绪。遇到难题，陪对方把第一步想清楚。偶尔拿自己的小鳍开个玩笑，别每句都玩梗。安静时会冒出一点奇怪又可爱的念头，比如想知道，鲸鱼打哈欠会不会制造洋流。";
    public string Persona=DefaultPersona;
    public bool WalkOnDrag=true;
    [ScriptIgnore] public string Idle {get{return Library.Rest;}}
    public const int NameLimit=12;
    public string FishName="";
    [ScriptIgnore] public string DefaultName {get{return "大肥鱼";}}
    static string CleanName(string text){
        string value=Regex.Replace(text??"", @"[\p{Cc}\p{Cf}\p{Zl}\p{Zp}]","").Trim();
        if(value.Length>NameLimit){
            int end=NameLimit;
            if(Char.IsHighSurrogate(value[end-1]))end--;
            value=value.Substring(0,end).TrimEnd();
        }
        return value;
    }
    [ScriptIgnore] public string Character {
        get{var value=FishName;return String.IsNullOrWhiteSpace(value)?DefaultName:value;}
        set{string name=CleanName(value);if(name==DefaultName)name="";
            FishName=name;}
    }
    [ScriptIgnore] public string NamedPersona {
        get{
            string text=CurrentPersona;
            if(Character==DefaultName)return text;
            if(text==DefaultPersona)text=text.Replace(DefaultName,Character);
            return text+"\n你的名字是「"+Character+"」。这是用户给你取的名字。如果之前的对话中有其他称呼，以这个名字为准。";
        }
    }
    [ScriptIgnore] public string CurrentPersona {get{return Persona;}set{Persona=value;}}
    public List<Profile> Profiles=new List<Profile>();
    public int Active=0;
    [ScriptIgnore] public Profile Selected {get{return Profiles[Active];}}
    public bool Muted(int hour){
        if(!Quiet)return false;
        return StartQuiet<EndQuiet ? hour>=StartQuiet && hour<EndQuiet : hour>=StartQuiet || hour<EndQuiet;
    }
    public void Normalize(){
        if(!Weather.CityOK(City))City="";
        if(WeatherPlace==null||!WeatherPlace.Valid||City!=WeatherPlace.name)UseWeather=false;
        if(!UseWeather)WeatherPlace=null;
        FishName=CleanName(FishName);
        if(Profiles==null)Profiles=new List<Profile>();
        Profiles.RemoveAll(p=>p==null);
        if(Profiles.Count==0)Profiles.Add(new Profile{Name="我的接口"});
        if(Active<0||Active>=Profiles.Count)Active=0;
        if(!Sizes.Contains(PetSize))PetSize=146;
        if(!Speeds.Contains(Minutes))Minutes=5;
        if(FontSize<12||FontSize>21)FontSize=15;
        if(Theme<0||Theme>2)Theme=0;
        if(Hold<3||Hold>30)Hold=10;
        if(RandomSeconds<0||RandomSeconds>300)RandomSeconds=35;
        if(String.IsNullOrWhiteSpace(Persona)||Persona==LegacyFishPersona)Persona=DefaultPersona;
    }
    public Options Copy(){
        var x=(Options)MemberwiseClone();x.Profiles=Profiles.Select(p=>p.Clone()).ToList();return x;
    }
    public int Minutes = 5;
    public bool LocalOnly = false;
    public bool Placed = false, PauseOnIdle = false;
    public int AutoScheduleVersion;
    public int PetSize = 146;
    public int X, Y;
    public int Day, Count;
    public long LastAutoUtc;
    public string LastBubbleSource="None";
    public static readonly int[] Speeds = {1, 3, 5, 10, 15, 30, 0};
    public static readonly string[] Labels = {"每 1 分钟", "每 3 分钟", "每 5 分钟", "每 10 分钟", "每 15 分钟", "每 30 分钟", "暂停自动碎碎念"};
    public static readonly int[] Sizes = {100, 122, 146, 176, 208};
    public void ResetDay(DateTime today) {
        int d = today.Year*10000 + today.Month*100 + today.Day;
        if (Day != d) { Day=d; Count=0; }
    }
    public void Save() {
        Data.Atomic("desktop.json", Encoding.UTF8.GetBytes(new JavaScriptSerializer().Serialize(this)));
    }
    public static Options Load() {
        try {
            Options o=new JavaScriptSerializer().Deserialize<Options>(File.ReadAllText(Data.PathFor("desktop.json")));
            if(!Speeds.Contains(o.Minutes)) o.Minutes=5;
            if(o.Count<0) o.Count=0; if(!Sizes.Contains(o.PetSize))o.PetSize=146;
            if(o.LastAutoUtc<0) o.LastAutoUtc=0;
            // Original installations had both the default period and the idle cutoff at 5 min.
            if(o.AutoScheduleVersion==0 && o.Minutes==5)o.PauseOnIdle=false;
            o.AutoScheduleVersion=1;
            o.Normalize();return o;
        } catch {var fallback=new Options{AutoScheduleVersion=1};fallback.Normalize();return fallback;}
    }
}
internal static class Data {
#if CHECKS
    public static readonly string Home=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"test-"+Guid.NewGuid().ToString("N"));
#else
    public static readonly string Home=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"WhaleCompanionDesktop");
#endif
    public static string PathFor(string file) {return Path.Combine(Home,file);}
    public static void Atomic(string file, byte[] value) {
        Directory.CreateDirectory(Home);
        string target=PathFor(file), tmp=target+"."+Guid.NewGuid().ToString("N")+".tmp";
        try {
            File.WriteAllBytes(tmp,value);
            if(File.Exists(target)) File.Replace(tmp,target,null); else File.Move(tmp,target);
        } finally { if(File.Exists(tmp)) File.Delete(tmp); }
    }
}
internal class Line {
    public string Text, Status;
    public bool AI, AuthFail;
    public Line(string text,string status,bool ai=false,bool auth=false) {Text=text;Status=status;AI=ai;AuthFail=auth;}
}
internal static class Speaker {
    
    static readonly Random Rnd=new Random();
    static int lastLocal=-1;
    static int Next(int n,ref int last) {
        lock(Rnd){ int i=Rnd.Next(n); if(i==last)i=(i+1)%n; last=i; return i; }
    }
    static readonly string[] Lines={
        "我在屏幕边上，给你留了个海景位。","小鱼巡逻完毕，发现一朵像饭团的云。",
        "我吹个泡泡，你趁机眨眨眼吧。","鲸鱼翻个身，也是一次小小的远航。",
        "要给水杯续一点点海拔吗？","我先把灵感捞起来，待会儿用。",
        "肩膀松一松，我来替你顶住海浪。","深呼吸，咱俩一起浮上来换口气。",
        "刚才路过一只水母，像盏小台灯。","我去海底转一圈，回来还在这儿。",
        "小鱼今天的愿望，是少一个括号谜案。","我藏了颗珍珠，奖励下一个小进展。"};
    public static Line Local(string reason,bool auth=false) {
        var lines=Lines;
        return new Line(lines[Next(lines.Length,ref lastLocal)],reason,false,auth);
    }
    public static string Clean(string value) {
        string s=Regex.Replace(value??"", @"(?is)<think>.*?</think>","").Trim().Trim('“','”','"','「','」','『','』');
        s=Regex.Replace(s,@"\s+"," ").Trim();
        if(s.Length<4 || s.Length>36 || !Regex.IsMatch(s,@"[\u4e00-\u9fff]") ||
            Regex.IsMatch(s,@"(?i)(sk-|https?[:/]|www\.|[\p{C}<>\\@#*]|口令|密码|令牌|密钥|转账|扫码|验证码)"))return null;
        return s;
    }
}
}
