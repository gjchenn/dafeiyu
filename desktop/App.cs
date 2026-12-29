using System;
using System.Drawing;
using System.IO;
using System.Net;
using System.Threading;
using System.Windows.Forms;
using Timer=System.Windows.Forms.Timer;

[assembly:System.Reflection.AssemblyTitle("大肥鱼")]
[assembly:System.Reflection.AssemblyProduct("大肥鱼")]
namespace WhaleCompanion {
internal static class Program {
    const string Instance=@"Local\WhaleCompanionDesktop_97F254A6";
    internal static EventWaitHandle VideoSignal;
    [STAThread] static void Main(string[] args) {
        DouyinAssistant.Install();Desktop.SetProcessDPIAware();Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);
        ServicePointManager.SecurityProtocol=SecurityProtocolType.Tls12;
        using(Graphics g=Graphics.FromHwnd(IntPtr.Zero)) Ui.Scale=g.DpiX/96f;
        bool first;
        bool speak=Array.IndexOf(args,"--say")>=0;
        bool chat=Array.IndexOf(args,"--chat")>=0;
        bool video=Array.IndexOf(args,"--douyin")>=0||Array.IndexOf(args,"--video")>=0;
        using(VideoSignal=new EventWaitHandle(false,EventResetMode.AutoReset,Instance+"_Video"))
        using(var notify=new EventWaitHandle(false,EventResetMode.AutoReset,Instance,out first))
        using(var chatSignal=new EventWaitHandle(false,EventResetMode.AutoReset,Instance+"_Chat"))
        using(var request=new EventWaitHandle(false,EventResetMode.AutoReset,Instance+"_Say")) {
            if(video)VideoSignal.Set();else if(chat)chatSignal.Set();else if(speak)request.Set();
            if(!first){if(!speak&&!chat&&!video)notify.Set();return;}
            try {
                Directory.CreateDirectory(Data.Home);
                Portable.Ensure();
                if(!Library.Installed)throw new FileNotFoundException("内置动画或播放器缺失，请重新获取完整的大肥鱼程序。");
                using(var app=new Companion(notify,request,chatSignal,Array.IndexOf(args,"--journal")>=0?-2:Array.IndexOf(args,"--diary")>=0?6:Array.IndexOf(args,"--actions")>=0?1:Array.IndexOf(args,"--settings")>=0?0:-1))Application.Run(app);
            } catch(FileNotFoundException ex){MessageBox.Show(ex.Message,"大肥鱼",MessageBoxButtons.OK,MessageBoxIcon.Warning);}
              catch(Exception ex){MessageBox.Show("无法启动桌宠，请检查动画资源和本地目录权限。\n"+ex.GetType().Name,"大肥鱼",MessageBoxButtons.OK,MessageBoxIcon.Warning);}
        }
    }
}

internal sealed class Companion:ApplicationContext {
    readonly Options o=Options.Load();
    Icon icon;
    readonly NotifyIcon tray=new NotifyIcon();
    readonly QuickMenu menu;
    readonly Timer tick=new Timer {Interval=1000};
    readonly EventWaitHandle showSettings, request, chatSignal;
    readonly ChatHistory history=new ChatHistory();
    ChatWindow chat;
    bool ChatBusy {get{return chat!=null && chat.Sending;}}
    readonly Pet pet;
    readonly Speech bubble;
    Settings settings;
    Line last;
    string report="准备好了";
    bool busy,closed,authFailed;int opening;
    int generation;
    readonly AmbientVoice voice=new AmbientVoice();
    CancellationTokenSource speechStop;
    System.Threading.Tasks.Task<Line> openingLine;
    Conversation CurrentChat {get{return history.Fish;}}
    void CancelSpeech(){
        generation++;
        openingLine=null;
        var source=speechStop;speechStop=null;
        if(source!=null){source.Cancel();source.Dispose();}
    }
    void Forget(){
        CancelSpeech();voice.Clear();last=null;
    }
    System.Threading.Tasks.Task<Line> RequestLine(bool openingGreeting,bool manual=false){
        if(speechStop!=null)speechStop.Dispose();
        speechStop=new CancellationTokenSource();
        return voice.NextBubble(o.Copy(),CurrentChat,openingGreeting,manual,true,false,speechStop.Token);
    }
    readonly DesktopSpeech.AutoSchedule schedule=new DesktopSpeech.AutoSchedule();
    public Companion(EventWaitHandle handle,EventWaitHandle speak,EventWaitHandle chatRequest,int startSettings) {
        showSettings=handle;request=speak;opening=startSettings;chatSignal=chatRequest;
        DouyinAssistant.Bind(o,PanelAt);
        o.ResetDay(DateTime.Today);
        history.CheckProvider(o);CurrentChat.Cleared+=Forget;
        pet=new Pet(o);bubble=new Speech(pet,o);
        pet.Asked+=Manual;pet.Moved+=bubble.Follow;pet.ChatRequested+=OpenChat;
        pet.RandomAction+=delegate(string key){{voice.NoticeMotion(key,false);DouyinAssistant.NoteMove(key,false);}};
        menu=new QuickMenu(o,Dispatch);
        pet.MouseUp+=Popup;
        bubble.MouseUp+=Popup;
        UpdateIcon();
        tray.MouseClick+=delegate(object sender,MouseEventArgs e){if(e.Button==MouseButtons.Left)Manual();else Popup(sender,e);};
        Wake();schedule.Configure(o.Minutes,FrameClock.Now);Refresh();tray.Visible=true;
        tick.Tick+=OnTick;tick.Start();
    }
    void UpdateIcon(){
        var old=icon;
        icon=PetIcon.Tray();tray.Icon=icon;
        if(old!=null)old.Dispose();
    }
    void Popup(object sender,MouseEventArgs e){
        if(e.Button!=MouseButtons.Right||closed)return;
        Refresh();UpdateClock(PauseReason());menu.Pop();
    }
    void Dispatch(string command,int value){
        switch(command) {
        case "panel": PanelAt(value);break;
        case "journal": Settings.OpenJournal(o);break;
        case "video": DouyinAssistant.Open(o);break;
        case "room": RoomLink.Open();break;
        case "chat": OpenChat();break;
        case "say": Manual();break;
        case "again": if(last!=null){Wake();bubble.Present(last);}break;
        case "speed": o.Minutes=value;Changed();break;
        case "size": o.PetSize=value;Wake();pet.Adjust(false);if(!o.Placed)o.Save();Refresh();break;
        case "local": o.LocalOnly=!o.LocalOnly;Changed();ReopenChat();break;
        case "reset": pet.ReturnHome();Wake();o.Save();break;
        case "hide":
            if(pet.Visible){CancelSpeech();if(chat!=null)chat.Close();pet.Hide();bubble.Dismiss();}else Wake();
            Refresh();break;
        case "quit": ExitThread();break;
        }
    }
    void Wake(){if(!pet.Visible)pet.ShowPet();}
    void ReopenChat(){
        bool reopen=chat!=null;
        if(reopen)chat.Close();
        history.CheckProvider(o);
        if(reopen)OpenChat();
    }
    void OpenChat(){
        if(closed || !Desktop.Unlocked())return;
        Wake();bubble.Dismiss();
        if(chat!=null){
            if(chat.WindowState==System.Windows.WindowState.Minimized)chat.WindowState=System.Windows.WindowState.Normal;
            chat.Activate();chat.FocusInput();return;
        }
        history.CheckProvider(o);
        chat=new ChatWindow(o,history.Fish,PanelAt,delegate(bool writing,bool replied){
            if(closed)return;
            if(writing){CancelSpeech();bubble.Dismiss();}
            pet.Working(writing);
            if(replied && pet.Visible && Desktop.Unlocked())pet.Command(Library.Pick("点击回应-"));
            Refresh();
        });
        chat.Closed+=delegate{chat=null;Refresh();};
        if(busy){CancelSpeech();pet.Working(false);}
        chat.OpenNear(pet.Head);
    }
    void Changed() {
        DouyinAssistant.Changed(o);
        CancelSpeech();authFailed=false;schedule.Configure(o.Minutes,FrameClock.Now);report="设置已保存";
        bubble.Dismiss();if(!ChatBusy)pet.Working(false);o.Save();Refresh();
    }
    string Summary() {return busy?"正在想下一句…":report;}
    void Refresh() {
        menu.Working=busy||ChatBusy;menu.HasLine=last!=null;menu.HiddenPet=!pet.Visible;
        tray.Text=o.Character+"  ·  "+(o.LocalOnly||!o.Selected.Ready?"本地":authFailed?"请更新密钥":"API 已配置")+"  ·  "+
            (pet.Visible?Options.Labels[Array.IndexOf(Options.Speeds,o.Minutes)]:"已隐藏")+"\n双击桌宠聊天，右键设置";
    }
    void Open(){PanelAt(0);}
    void PanelAt(int page){
        if(settings!=null){
            if(settings.WindowState==System.Windows.WindowState.Minimized)settings.WindowState=System.Windows.WindowState.Normal;
            settings.Go(page);settings.Activate();return;
        }
        var window=new Settings(o,Commit,delegate(string n){
            Wake();pet.Command(n);RoomLink.Play(o,n);
            {voice.NoticeMotion(n,true);DouyinAssistant.NoteMove(n,true);}
        },delegate(Options draft){
            Wake();
            var example=settings.PreviewLine;
            if(example==null)return;
            if(!ChatBusy&&!busy&&!pet.Dragging)
                pet.Command(voice.Gesture(example,false,draft.Expressive));
            bubble.Present(example,draft);
        },Summary(),page);
        settings=window;
        window.Closed+=delegate{settings=null;};
        UpdateClock(PauseReason());window.Show();window.Activate();
    }
    void Commit(Options d) {
        bool renamed=d.Character!=o.Character;
        bool resetChat=d.LocalOnly!=o.LocalOnly||history.ProviderChanged(d);
        d.Count=o.Count;d.Day=o.Day;d.LastAutoUtc=o.LastAutoUtc;d.LastBubbleSource=o.LastBubbleSource;
        d.X=o.X;d.Y=o.Y;d.Placed=o.Placed;
        d.HomeDisplay=o.HomeDisplay;
        d.Save();
        if(resetChat || renamed || o.City!=d.City || o.UseWeather!=d.UseWeather || d.ChatHints!=o.ChatHints||d.VideoHints!=o.VideoHints||d.Persona!=o.Persona)Forget();
        foreach(var field in typeof(Options).GetFields(System.Reflection.BindingFlags.Public|System.Reflection.BindingFlags.Instance))
            field.SetValue(o,field.GetValue(d));
        if(renamed){
            pet.Text=o.Character+" · 桌面伙伴";
            if(chat!=null&&!resetChat)chat.RefreshIdentity();
        }
        pet.Adjust(false);Changed();if(resetChat)ReopenChat();
    }
    void Manual(){if(!busy && !ChatBusy && Desktop.Unlocked()){Wake();Speak(true,false);}}
    async void Speak(bool manual,bool hello) {
        if(busy || closed)return;
        busy=true;int version=generation;Refresh();
        try {
            bool api=o.Selected.Ready && !o.LocalOnly && (!authFailed || manual);
            var prepared=openingLine;openingLine=null;
            if(!manual && api && prepared==null)o.Count++;
            if(api){bubble.Dismiss();pet.Working(true);}
            Line result=api?await (prepared??RequestLine(hello,manual)):
                await voice.NextBubble(o,CurrentChat,hello,manual,false,authFailed,CancellationToken.None);
            if(closed || version!=generation)return;
            if(api)authFailed=result.AuthFail;
            report=result.Status;
            if(!manual && (PauseReason()!=null || bubble.Visible))return;
            if(pet.Visible && Desktop.Unlocked()){
                last=result;
                pet.Working(false);pet.Command(voice.Gesture(result,manual,o.Expressive));bubble.Present(last);
                if(bubble.OnDesktop && pet.OnDesktop){
                    voice.Delivered(result,CurrentChat);
                    if(RoomLink.EnabledFor(o))DouyinAssistant.Moment("bubble",AmbientVoice.Snippet(result.Text));
                    if(!manual){schedule.Displayed(FrameClock.Now);o.LastAutoUtc=DateTime.UtcNow.Ticks;}
                    o.LastBubbleSource=result.AI?o.Selected.Model:"Local";o.Save();
                }else if(!manual)schedule.Retry(FrameClock.Now);
            }
        } catch(OperationCanceledException){}catch {if(!manual)schedule.Retry(FrameClock.Now);report="本次未能显示，请稍后重试";}
        finally {busy=false;if(!closed){if(!ChatBusy)pet.Working(false);Refresh();}}
    }
    string PauseReason(){
        if(o.Minutes==0)return "已暂停自动碎碎念";
        if(!pet.Visible||!pet.OnDesktop)return "桌宠已隐藏";
        if(o.Muted(DateTime.Now.Hour))return "免打扰时段";
        if(ChatBusy)return "聊天回复中";
        if(pet.Dragging)return "正在拖动桌宠";
        if(o.PauseOnIdle && Desktop.Idle()>=300)return "闲置暂停，操作后继续";
        return null;
    }
    void UpdateClock(string pause){
        string text=schedule.Describe(FrameClock.Now,pause,busy,bubble.Visible);
        menu.SetSchedule(text);
        if(settings!=null)settings.SetSchedule(text);
    }
    void OnTick(object sender,EventArgs e) {
        if(Program.VideoSignal!=null&&Program.VideoSignal.WaitOne(0)&&Desktop.Unlocked())DouyinAssistant.Open(o);
        if(chatSignal.WaitOne(0)){OpenChat();return;}
        if(opening==-2){opening=-1;Settings.OpenJournal(o);return;}
        if(showSettings.WaitOne(0) || opening>=0){int page=Math.Max(0,opening);opening=-1;Wake();PanelAt(page);return;}
        if(request.WaitOne(0)){Manual();return;}
        o.ResetDay(DateTime.Today);
        if(!Desktop.Unlocked()){if(bubble.Visible)bubble.Dismiss();if(openingLine!=null)CancelSpeech();return;}
        if(pet.Visible){
            pet.CheckWorkArea();
            if(!menu.IsVisible)Docking.KeepVisible(pet,bubble);
        }
        string pause=PauseReason();
        if(menu.IsVisible || settings!=null)UpdateClock(pause);
        if(pause!=null || busy || bubble.Visible)return;
        // Start generating during the launch delay, but present only when due.
        if(schedule.Greeting && !schedule.Due(FrameClock.Now) && openingLine==null &&
           o.Selected.Ready && !o.LocalOnly && !authFailed){
            o.Count++;openingLine=RequestLine(true);
        }
        if(schedule.Due(FrameClock.Now))Speak(false,schedule.Greeting);
    }
    protected override void ExitThreadCore() {
        closed=true;CancelSpeech();tick.Stop();tray.Visible=false;DouyinAssistant.Shutdown();
        if(chat!=null)chat.Close();
        if(settings!=null)settings.Close();
        bubble.Dismiss();pet.Hide();base.ExitThreadCore();
    }
    protected override void Dispose(bool disposing) {
        if(disposing){closed=true;CancelSpeech();if(chat!=null)chat.Close();tick.Dispose();tray.Visible=false;tray.Dispose();bubble.Dispose();pet.Dispose();menu.Close();icon.Dispose();}
        base.Dispose(disposing);
    }
}
}
