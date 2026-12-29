using System;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;
using System.Diagnostics;
using System.Reflection;
using System.Security.Cryptography;
using System.Threading;
using System.Threading.Tasks;
using System.Collections.Generic;
using System.Collections.Concurrent;
namespace WhaleCompanion {

// One process owner for the user-scoped history and the scheduled watch service.
internal static class DouyinAssistant {
    public static Action<int> Route;
    static StudioWorker active;
    internal static string TakeVideoIdea(){var w=active;return w==null?null:w.TakeTheme();}
    // Only predefined subject labels leave the desktop chat, never the message.
    static readonly string[] labels={"猫咪","狗狗","小动物","编程","科研","学习","游戏","音乐","美食","电影","阅读","运动","天气","绘画","睡觉","出游","桌宠"};
    static readonly string[] words={"猫","狗|柴犬","小动物|宠物","编程|写代码|调试|程序|python|bug","科研|论文|实验|文献","读书|学习|作业|考试|复习|课程","游戏|开黑","音乐|听歌|唱歌","美食|吃饭|晚饭|午饭|早餐|做菜|奶茶","电影|追剧","阅读|小说|看书","跑步|运动|健身","天气|下雨|下雪","画画|插画|绘画","晚安|睡觉|睡不着|午睡","旅行|旅游|出游","桌宠|大肥鱼|小鲸鱼"};
    internal static string Topic(string text){
        if(String.IsNullOrEmpty(AmbientVoice.Snippet(text)))return "";
        for(int i=0;i<words.Length;i++)if(Regex.IsMatch(text,words[i],RegexOptions.IgnoreCase))return labels[i];
        return "";
    }
    internal static void NoteTopic(string text){Moment("chat",Topic(text));}
    internal static void NoteMove(string name,bool chosen){
        if(String.IsNullOrEmpty(name)||name==Library.Rest)return;
        if(!Library.Has(name))return;
        Moment(chosen?"play":"move",name.Substring(name.IndexOf('-')+1));
    }
    internal static void Moment(string kind,string value){
        var w=active;if(w==null||String.IsNullOrWhiteSpace(value))return;
        Task.Run(delegate{try{w.Moment(kind,value);}catch{}});
    }
    static Task<StudioWorker> starting;
    static int epoch;
    static Options current;
    static string binding;
    static readonly string[] views={"Microsoft.Web.WebView2.Core","Microsoft.Web.WebView2.Wpf"};
    public static void Install(){
        AppDomain.CurrentDomain.AssemblyResolve+=delegate(object s,ResolveEventArgs e){
            var name=new AssemblyName(e.Name).Name;
            if(!views.Contains(name))return null;
            using(var data=typeof(DouyinAssistant).Assembly.GetManifestResourceStream("studio."+name+".dll"))
            using(var buf=new MemoryStream()){data.CopyTo(buf);return Assembly.Load(buf.ToArray());}
        };
    }
    internal static string Pending;
    internal static bool IsDraft(string text){
        return !String.IsNullOrEmpty(text)&&text.Length<=1800&&(
            Regex.IsMatch(text,@"^(?:请|帮我|请帮我)?(?:在|用|打开)?抖音[，,：:\s]*(?:帮我)?(?:搜|找|看|总结|整理|回顾|播放|推荐).+")||
            Regex.IsMatch(text,@"^https://(?:www\.|v\.)?douyin\.com/[a-zA-Z0-9_/?&=.%\-]+$"));
    }
    internal static bool IsCommand(string text){
        if(IsDraft(text))return true;
        if(String.IsNullOrWhiteSpace(text)||text.Length>42)return false;
        string s=Regex.Replace(text,@"[\s，。！!~～]+","");
        return Regex.IsMatch(s,@"^(?:大肥鱼|小鱼)?(?:请|帮我|请你)?(?:打开|启动|呼出|切到|去|刷刷?|看|开始刷)?(?:一?会儿?)?(?:抖音|douyin)(?:助手|独立版)?(?:吧|一下|啦)?$",RegexOptions.IgnoreCase)
            ||s=="刷视频"||s=="打开视频助手";
    }
    internal static void Draft(Options opt,string text){Pending=IsDraft(text)?text:null;Open(opt);}
    internal static void Open(Options opt){if(RoomLink.EnabledFor(opt)&&Route!=null)Route(5);}
    static string Binding(Options o){
        if(!RoomLink.EnabledFor(o))return "cat";
        var p=o.Selected;
        return String.Join("\n",o.LocalOnly.ToString(),p.Base,p.Model,p.Secret,p.Anonymous.ToString());
    }
    internal static void Bind(Options o,Action<int> route){
        Route=route;current=o;binding=Binding(o);
        if(RoomLink.EnabledFor(o)&&ShouldRun(!o.LocalOnly&&o.Selected.Ready))Background(o);
    }
    static bool ShouldRun(bool online){
#if CHECKS
        // A test profile must never start the signed-in desktop watcher.
        return false;
#else
        try{
            var dir=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),".dsh","douyin-browser","state");
            Func<string,bool> enabled=name=>{
                var path=Path.Combine(dir,name+"-policy.json");
                return File.Exists(path)&&new JavaScriptSerializer().Deserialize<Dictionary<string,object>>(File.ReadAllText(path))["enabled"].Equals(true);
            };
            var routine=Path.Combine(dir,"pet-routine.json");
            if(File.Exists(routine)&&new JavaScriptSerializer().Deserialize<Dictionary<string,object>>(File.ReadAllText(routine))["reportEnabled"].Equals(true))return true;
            return online&&(enabled("watch-schedule")||enabled("friend-interactions"));
        }catch{return false;}
#endif
    }
    static async void Background(Options opt){try{await Ensure(opt);}catch{}}
    public static void Changed(Options o){
        if(active!=null)active.ThemesEnabled=o.VideoHints&&!o.LocalOnly&&RoomLink.EnabledFor(o);
        if(current==null||binding==Binding(o))return;
        bool running=active!=null||starting!=null;
        Shutdown();binding=Binding(o);
        if(RoomLink.EnabledFor(o)&&(running||ShouldRun(!o.LocalOnly&&o.Selected.Ready)))Background(o);
    }
    public static Task<StudioWorker> Ensure(Options o){
        if(active!=null&&active.Running)return Task.FromResult(active);
        if(starting!=null&&!starting.IsCompleted)return starting;
        if(active!=null){active.Dispose();active=null;}
        return starting=Make(o.Copy(),++epoch);
    }
    static async Task<StudioWorker> Make(Options saved,int version){
        var worker=new StudioWorker(saved);
        try{
            await Task.Run((Action)worker.Start);
            if(version!=epoch)throw new OperationCanceledException();
            active=worker;return worker;
        }catch{worker.Dispose();throw;}
    }
    public static void Shutdown(){
        Settings.CloseJournal();
        epoch++;starting=null;
        if(active!=null){active.Dispose();active=null;}
    }
}

internal static class StudioFiles {
#if STUDIO_TEST
    internal static readonly string Root=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"DshPetTools","Test");
    internal static readonly string TestHome=Path.Combine(Root,"test-user-"+Guid.NewGuid().ToString("N"));
#else
    internal static readonly string Root=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"DshPetTools","Studio");
#endif
    static string Hash(Stream data){
        using(var sha=SHA256.Create())return BitConverter.ToString(sha.ComputeHash(data)).Replace("-","").ToLowerInvariant();
    }
    static bool Good(string path,string hex){
        if(!File.Exists(path))return false;
        using(var file=File.OpenRead(path))return Hash(file)==hex;
    }
    internal static string Prepare(){
        var asm=typeof(StudioFiles).Assembly;
        var index=new Dictionary<string,string>();
        string name;
        using(var data=asm.GetManifestResourceStream("studio.manifest")){
            name=Hash(data).Substring(0,20);data.Position=0;
            using(var reader=new StreamReader(data)){
                string line;while((line=reader.ReadLine())!=null)index.Add(line.Substring(65),line.Substring(0,64));
            }
        }
        string root=Path.Combine(Root,"runtime-"+name);
        Directory.CreateDirectory(root);
        using(var zip=new ZipArchive(asm.GetManifestResourceStream("studio.zip"),ZipArchiveMode.Read)){
            foreach(var entry in zip.Entries){
                var file=Path.GetFullPath(Path.Combine(root,entry.FullName));
                if(!file.StartsWith(root+Path.DirectorySeparatorChar,StringComparison.OrdinalIgnoreCase))throw new InvalidDataException();
                var expected=index[entry.FullName];index.Remove(entry.FullName);
                if(Good(file,expected))continue;
                Directory.CreateDirectory(Path.GetDirectoryName(file));
                string tmp=file+"."+Guid.NewGuid().ToString("N")+".tmp";
                try{
                    using(var read=entry.Open())
                    using(var write=File.Open(tmp,FileMode.CreateNew,FileAccess.Write,FileShare.None))read.CopyTo(write);
                    if(!Good(tmp,expected))throw new InvalidDataException();
                    if(File.Exists(file))File.Replace(tmp,file,null);else File.Move(tmp,file);
                }finally{if(File.Exists(tmp))File.Delete(tmp);}
            }
        }
        if(index.Count!=0)throw new InvalidDataException();
        return root;
    }
}

internal sealed class StudioWorker:IDisposable {
    class Wire {
        public string type{get;set;} public string body{get;set;} public string memory{get;set;}
        public int port{get;set;} public int id{get;set;} public bool journal{get;set;}
    }
    internal static JavaScriptSerializer Json(){return new JavaScriptSerializer{MaxJsonLength=48*1024*1024,RecursionLimit=155};}
    readonly Profile profile;
    readonly DiaryArt art;
    readonly bool roomEnabled;
    readonly ConcurrentDictionary<int,CancellationTokenSource> requests=new ConcurrentDictionary<int,CancellationTokenSource>();
    readonly ManualResetEventSlim ready=new ManualResetEventSlim();
    readonly object gate=new object();
    Process process;
    StreamWriter pipe;
    FileStream owner;
    volatile bool stopped;
    System.Threading.Timer desktopStatus;
    internal readonly bool Online,LocalOnly;
    readonly object themeLock=new object();
    string theme;
    DateTime expires;
    bool themes;
    internal bool ThemesEnabled{set{lock(themeLock){themes=value;if(!value)theme=null;}}}
    internal void ReceiveTheme(string value){
        if(!AmbientVoice.IsTheme(value))return;
        lock(themeLock){if(themes){theme=value;expires=DateTime.UtcNow.AddMinutes(15);}}
    }
    internal string TakeTheme(){
        lock(themeLock){var value=themes&&DateTime.UtcNow<expires?theme:null;theme=null;return value;}
    }
    internal string Model{get{return profile.Model;}}
    internal string Folder,Origin,Memory;
    internal readonly string Session=Guid.NewGuid().ToString("N")+Guid.NewGuid().ToString("N");
    internal bool Running{get{return !stopped&&process!=null&&!process.HasExited;}}
    internal StudioWorker(Options options){
        profile=options.Selected.Clone();
        LocalOnly=options.LocalOnly;
        roomEnabled=RoomLink.EnabledFor(options);
        art=DiaryArt.ForDesktop(LocalOnly);
        Online=!LocalOnly&&profile.Ready&&RoomLink.EnabledFor(options);
        ThemesEnabled=Online&&options.VideoHints;
    }
    internal static bool OtherRunning(){
        var old=Process.GetProcessesByName("大肥鱼抖音助手");
        foreach(var proc in old)proc.Dispose();
        return old.Length!=0;
    }
    internal void Start(){
#if !STUDIO_TEST
        if(OtherRunning())
            throw new InvalidOperationException("独立版正在使用观看记录。请从它的托盘菜单退出，再点重试。");
#endif
        Directory.CreateDirectory(StudioFiles.Root);
        try{owner=File.Open(Path.Combine(StudioFiles.Root,"watch.lock"),FileMode.OpenOrCreate,FileAccess.ReadWrite,FileShare.None);}
        catch(IOException){throw new InvalidOperationException("另一个桌宠正在运行抖音助手，请先退出那一版桌宠。");}
        Folder=StudioFiles.Prepare();
        var file=Path.Combine(Folder,"node","node.exe");
        var info=new ProcessStartInfo(file,"bridge.mjs"){
            WorkingDirectory=Folder,UseShellExecute=false,CreateNoWindow=true,
            RedirectStandardError=true,RedirectStandardOutput=true,RedirectStandardInput=true,
            StandardOutputEncoding=Encoding.UTF8,StandardErrorEncoding=Encoding.UTF8
        };
        foreach(string key in info.EnvironmentVariables.Keys.Cast<string>().ToArray()){
            if(Regex.IsMatch(key,@"^(NODE_|ELECTRON_|DOUYIN_|DEEPSEEK_|OPENAI_)|(_API_KEY|_TOKEN)$",RegexOptions.IgnoreCase))
                info.EnvironmentVariables.Remove(key);
        }
#if !STUDIO_TEST
        var state=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),".dsh","douyin-browser");
        if(!File.Exists(Path.Combine(state,"runtime-location.json"))){
            info.EnvironmentVariables["DOUYIN_STATE_DIR"]=Path.Combine(state,"state");
            info.EnvironmentVariables["DEEPSEEK_SHARED_MEMORY_DB"]=Path.Combine(state,"memory","shared.sqlite");
        }
#endif
#if STUDIO_TEST
        string home=StudioFiles.TestHome;
        Directory.CreateDirectory(home);
        info.EnvironmentVariables["USERPROFILE"]=home;
        info.EnvironmentVariables["DOUYIN_STATE_DIR"]=Path.Combine(home,"state");
        info.EnvironmentVariables["DOUYIN_RUNTIME_LOCATION_FILE"]=Path.Combine(home,"location.json");
        info.EnvironmentVariables["DEEPSEEK_SHARED_MEMORY_DB"]=Path.Combine(home,"memory","shared.sqlite");
#endif
        info.EnvironmentVariables["DOUYIN_NODE_EXECUTABLE"]=file;
        process=Process.Start(info);
        process.ErrorDataReceived+=delegate{};process.BeginErrorReadLine();
        pipe=new StreamWriter(process.StandardInput.BaseStream,new UTF8Encoding(false)){AutoFlush=true};
        Task.Run((Action)Read);
        Send(new{type="init",model=Model,ready=Online,session=Session,unlocked=Desktop.Unlocked()});
        desktopStatus=new System.Threading.Timer(delegate(object unusedTimerState){
            if(stopped)return;
            try{Send(new{type="desktop",unlocked=Desktop.Unlocked()});}catch{}
        },null,3000,3000);
        if(!ready.Wait(24000)||Origin==null||!Running)throw new InvalidOperationException("抖音服务启动失败，请检查可用磁盘空间和本地文件后重试。");
    }
    internal void Moment(string kind,string value){if(!stopped)Send(new{type="moment",kind=kind,value=value});}
    void Send(object value){
        var json=Json().Serialize(value);
        lock(gate){if(pipe!=null)pipe.WriteLine(json);}
    }
    void Read(){
        try{
            string line;
            while((line=process.StandardOutput.ReadLine())!=null){
                var msg=Json().Deserialize<Wire>(line);
                if(msg.type=="ready"&&msg.port>0&&msg.port<65536){
                    Origin="http://127.0.0.1:"+msg.port;Memory=msg.memory;ready.Set();
                }else if(msg.type=="failed")ready.Set();
                else if(msg.type=="theme"&&!stopped)ReceiveTheme(msg.body);
                else if((msg.type=="model"||msg.type=="art")&&!stopped){Answer(msg);}
#if !STUDIO_TEST
                else if(msg.type=="journalScene"&&!stopped&&roomEnabled&&
                    (msg.body=="writing"||msg.body=="painting"||msg.body=="finished"))RoomBus.Send(msg.body);
#endif
                else if(msg.type=="cancel"){
                    CancellationTokenSource c;if(requests.TryGetValue(msg.id,out c))try{c.Cancel();}catch{}
                }
            }
        }catch{}finally{ready.Set();}
    }
    async void Answer(Wire msg){
        var cancel=new CancellationTokenSource();
        if(!requests.TryAdd(msg.id,cancel)){cancel.Dispose();return;}
        try{
            if(msg.type=="art"){
                var data=await Task.Run(()=>art.Handle(msg.body,Memory,cancel.Token)).ConfigureAwait(false);
                if(!stopped&&!cancel.IsCancellationRequested)Send(new{type="response",id=msg.id,data=data});
                return;
            }
            if(!Online||stopped)throw new Failure("当前处于本地模式，请在桌宠 API 连接中启用模型。");
            var body=Json().Deserialize<Dictionary<string,object>>(msg.body);
            if(body==null||!body.ContainsKey("messages")||!(body["messages"] is System.Collections.ArrayList))throw new Failure("模型请求不完整。");
            body["model"]=Model;body["stream"]=false;
            if(Model=="DeepSeek"){
                if(!msg.journal)body.Remove("thinking");
                body["max_tokens"]=Math.Max(1600,body.ContainsKey("max_tokens")?Convert.ToInt32(body["max_tokens"]):0);
            }else if(!Regex.IsMatch(Model,@"deepseek",RegexOptions.IgnoreCase)){
                body.Remove("thinking");
                if(Regex.IsMatch(Model,@"^(o[134]|gpt-[56])",RegexOptions.IgnoreCase)&&body.ContainsKey("max_tokens")){
                    body["max_completion_tokens"]=body["max_tokens"];body.Remove("max_tokens");
                }
            }
            if(stopped)throw new OperationCanceledException();
            var result=await Gateway.Request(profile,body,cancel.Token,msg.journal).ConfigureAwait(false);
            if(!stopped&&!cancel.IsCancellationRequested)Send(new{type="response",id=msg.id,data=result});
        }catch(Exception ex){
            try{
                if(!stopped&&!cancel.IsCancellationRequested)Send(new{type="response",id=msg.id,error=ex is Failure?ex.Message:msg.type=="art"?"绘画处理失败，请检查图片格式与本地存储。":"处理模型请求失败，请检查桌宠 API 连接。"});
            }catch{}
        }finally{
            CancellationTokenSource unused;requests.TryRemove(msg.id,out unused);cancel.Dispose();
        }
    }
    public void Dispose(){
        if(stopped)return;
        stopped=true;
        if(desktopStatus!=null)desktopStatus.Dispose();
        foreach(var c in requests.Values)try{c.Cancel();}catch{}
        try{Send(new{type="stop"});}catch{}
        try{lock(gate){if(pipe!=null)pipe.Close();pipe=null;}}catch{}
        try{if(process!=null&&!process.WaitForExit(5600))process.Kill();}catch{}
        if(process!=null)process.Dispose();
        if(owner!=null)owner.Dispose();
    }
}
}
