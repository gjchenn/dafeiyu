using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using System.Reflection;
using System.Threading;
using System.Windows.Forms;
using System.Drawing;
using System.Text;
using System.Linq;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;

[assembly: AssemblyTitle("我的小屋")]
[assembly: AssemblyProduct("我的小屋")]
[assembly: AssemblyVersion("1.2.1.0")]
[assembly: AssemblyFileVersion("1.2.1.0")]
internal static class Program {
    internal static string Root=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"DshCottage");
    internal static string Bundle;
    internal static bool Check,Playback;
    internal static readonly List<EventWaitHandle> signals=new List<EventWaitHandle>();
    internal static EventWaitHandle inbox;
    static System.IO.MemoryMappedFiles.MemoryMappedFile order;
    [DllImport("user32.dll")] static extern bool SetProcessDpiAwarenessContext(IntPtr value);
    [DllImport("kernel32.dll",CharSet=CharSet.Unicode)] static extern IntPtr LoadLibrary(string path);
    internal static void Log(string text){
        if(!Check)return;
        try{File.AppendAllText(Path.Combine(Root,"selfcheck.log"),DateTime.Now.ToString("HH:mm:ss.fff")+" "+text+"\r\n");}catch{}
    }
    static Assembly Resolve(object sender,ResolveEventArgs args){
        var name=new AssemblyName(args.Name).Name;
        if(name!="Microsoft.Web.WebView2.Core"&&name!="Microsoft.Web.WebView2.WinForms")return null;
        return Assembly.LoadFrom(Path.Combine(Bundle,name+".dll"));
    }
    static void Extract(){
        var asm=Assembly.GetExecutingAssembly();
        Bundle=Path.Combine(Root,"v"+asm.ManifestModule.ModuleVersionId.ToString("N"));
        Directory.CreateDirectory(Path.Combine(Bundle,"media"));
        foreach(var name in asm.GetManifestResourceNames()){
            string file=Path.Combine(Bundle,name.Replace('/',Path.DirectorySeparatorChar));
            using(var src=asm.GetManifestResourceStream(name)){
                if(File.Exists(file)&&new FileInfo(file).Length==src.Length&&name.EndsWith(".mp4"))continue;
                var tmp=file+"."+Guid.NewGuid().ToString("N")+".tmp";
                using(var dst=new FileStream(tmp,FileMode.CreateNew,FileAccess.Write,FileShare.None))src.CopyTo(dst);
                if(File.Exists(file))File.Replace(tmp,file,null);else File.Move(tmp,file);
            }
        }
        AppDomain.CurrentDomain.AssemblyResolve+=Resolve;
        if(LoadLibrary(Path.Combine(Bundle,"WebView2Loader.dll"))==IntPtr.Zero)throw new InvalidOperationException("请使用 64 位 Windows。");
    }
    [STAThread] static int Main(string[] args){
        Playback=args.Contains("--check-playback");
        Check=Playback||args.Contains("--check");
        var request=args.FirstOrDefault(a=>a.StartsWith("--scene="));
        var scene=request==null?null:request.Substring(8);
        if(Array.IndexOf(RoomBus.Keys,scene)<1||Array.IndexOf(RoomBus.Keys,scene)>8)scene=null;
        string mode=args.Contains("--exit")?"exit":args.Contains("--wallpaper")?"wallpaper":args.Contains("--pause")?"pause":args.Contains("--resume")?"resume":"preview";
        bool owns;
        using(var m=new Mutex(true,@"Local\DshRoom_897BCFF0_v1",out owns)){
            if(!owns){
                if(Check)return 10;
                for(int n=0;n<30;n++){if(RoomBus.Send(scene??mode))return 0;Thread.Sleep(80);}
                return 11;
            }
            if(mode=="exit"||mode=="pause"||mode=="resume")return 0;
            try{
                Directory.CreateDirectory(Root);
                if(Check)File.WriteAllText(Path.Combine(Root,"selfcheck.log"),"");
                order=RoomBus.Listen();
                inbox=new EventWaitHandle(false,EventResetMode.AutoReset,RoomBus.Key("inbox"));
                foreach(var verb in RoomBus.Keys)signals.Add(new EventWaitHandle(false,EventResetMode.AutoReset,RoomBus.Key(verb)));
                try{SetProcessDpiAwarenessContext(new IntPtr(-4));}catch(EntryPointNotFoundException){}
                Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);
                Extract();Start(mode=="wallpaper",scene);
                return Environment.ExitCode;
            }catch(Exception e){
                Log(e.ToString());
                if(!Check)MessageBox.Show("小屋暂时无法启动。请检查 WebView2 运行时和本地存储空间。\n"+e.GetType().Name,"我的小屋");
                return 1;
            }finally{foreach(var s in signals)s.Dispose();if(inbox!=null)inbox.Dispose();if(order!=null)order.Dispose();}
        }
    }
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
    static void Start(bool wallpaper,string scene){using(var form=new Cottage(wallpaper,scene))Application.Run(form);}
}
internal sealed class Cottage:Form {
    readonly WebView2 browser=new WebView2();
    readonly NotifyIcon tray=new NotifyIcon();
    readonly DesktopLayer layer=new DesktopLayer();
    readonly System.Windows.Forms.Timer timer=new System.Windows.Forms.Timer{Interval=90};
    bool ready,closing,paused,firstFrame,pinOnStart;
    string pending;
    int ticks;
    ToolStripMenuItem toggle,pause,quality,transitions;
    DateTime since=DateTime.UtcNow;
    static readonly string[] titles={"发呆","看书","画画","看窗外","用电脑","看手机","睡觉","出门"};
    public Cottage(bool wallpaper,string scene){
        Text="我的小屋";StartPosition=FormStartPosition.CenterScreen;BackColor=Color.FromArgb(16,23,43);
        AutoScaleMode=AutoScaleMode.None;
        double scale;using(var g=Graphics.FromHwnd(IntPtr.Zero))scale=g.DpiX/96;
        var area=Screen.PrimaryScreen.WorkingArea;
        int w=(int)Math.Min(1030*scale,Math.Min(area.Width*.9,(area.Height*.92-135*scale)*1.75));
        ClientSize=new Size(w,(int)(w/1.75+85*scale));MinimumSize=new Size((int)(610*scale),(int)(380*scale));
        Icon=Icon.ExtractAssociatedIcon(Application.ExecutablePath);
        pinOnStart=wallpaper;pending=scene;
        browser.Dock=DockStyle.Fill;browser.DefaultBackgroundColor=BackColor;Controls.Add(browser);
        var list=new ContextMenuStrip{ShowImageMargin=false};
        toggle=new ToolStripMenuItem("设为主屏壁纸",null,delegate{SetDesktop(!layer.Active);});
        pause=new ToolStripMenuItem("暂停播放",null,delegate{Command(paused?"resume":"pause");});
        list.Items.Add(toggle);list.Items.Add(pause);
        quality=new ToolStripMenuItem("高清增强  ✓"){Checked=true,CheckOnClick=true};
        transitions=new ToolStripMenuItem("完整过场"){CheckOnClick=true};
        quality.Click+=delegate{Quality();};
        transitions.Click+=delegate{Transitions();};
        list.Items.Add(quality);list.Items.Add(transitions);
        var choices=new ToolStripMenuItem("小屋动作");
        for(int i=0;i<titles.Length;i++){string key=RoomBus.Keys[i+1];choices.DropDownItems.Add(titles[i],null,delegate{RoomBus.ManualPick();Command(key);});}
        list.Items.Add(choices);
        list.Items.Add(new ToolStripSeparator());
        list.Items.Add("退出小屋并恢复桌面",null,delegate{Close();});
        list.Opening+=delegate{toggle.Text=layer.Active?"返回窗口，恢复桌面":"设为主屏壁纸";pause.Text=paused?"继续播放":"暂停播放";};
        tray.Icon=Icon;tray.Text="我的小屋  ·  双击返回窗口";tray.ContextMenuStrip=list;tray.Visible=true;
        tray.DoubleClick+=delegate{SetDesktop(false);};
        timer.Tick+=Tick;timer.Start();
        if(Program.Playback)ClientSize=Screen.PrimaryScreen.Bounds.Size;
        if(Program.Check){StartPosition=FormStartPosition.Manual;Location=new Point(-16000,-16000);ShowInTaskbar=false;}
        Shown+=delegate{Init();};
    }
    protected override bool ShowWithoutActivation{get{return Program.Check||pinOnStart;}}
    async void Init(){
        try{
            var path=Path.Combine(Program.Bundle,"index.html");
            var url=new Uri(path).AbsoluteUri;
            var env=await CoreWebView2Environment.CreateAsync(null,Path.Combine(Program.Root,"player"));
            if(closing)return;
            await browser.EnsureCoreWebView2Async(env);
            if(closing)return;
            var core=browser.CoreWebView2;
            var options=core.Settings;
            options.AreDefaultContextMenusEnabled=false;options.AreDevToolsEnabled=false;
            options.IsStatusBarEnabled=false;options.IsZoomControlEnabled=false;options.AreBrowserAcceleratorKeysEnabled=false;
            core.IsMuted=true;
            core.NewWindowRequested+=(s,e)=>e.Handled=true;
            core.PermissionRequested+=(s,e)=>e.State=CoreWebView2PermissionState.Deny;
            core.NavigationStarting+=(s,e)=>{if(e.Uri.Split('#')[0]!=url)e.Cancel=true;};
            core.WebMessageReceived+=(s,e)=>{
                if(e.Source.Split('#')[0]!=url||closing)return;
                string msg=e.TryGetWebMessageAsString();
                Program.Log(msg);
                if(msg=="ready"){ready=true;Quality();Transitions();RefreshArt();return;}
                if(msg=="picked")RoomBus.ManualPick();
                if(msg=="sd-fallback"){quality.Checked=false;Quality();}
                if(msg=="paused"||msg=="resumed")paused=msg=="paused";
                if(msg=="attach")SetDesktop(true);
                if(msg.StartsWith("frame:")&&!firstFrame){
                    firstFrame=true;
                    if(pinOnStart)SetDesktop(true);
                    if(pending!=null){Command(pending);if(finishPending)Post("finished");}
                    if(Program.Check)CheckDesktop();
                }
            };
            core.ProcessFailed+=(s,e)=>{if(!closing&&e.ProcessFailedKind==CoreWebView2ProcessFailedKind.BrowserProcessExited)Close();};
            core.Navigate(url+"#native"+(pinOnStart||Program.Playback?"-wallpaper":""));
        }catch(Exception ex){Fail(ex);}
    }
    void Fail(Exception e){
        if(closing)return;
        Program.Log(e.ToString());Environment.ExitCode=1;
        if(!Program.Check)MessageBox.Show("小屋未能打开。请检查 Microsoft Edge WebView2 运行时。\n"+e.GetType().Name,Text);
        Close();
    }
    void Quality(){
        quality.Text=quality.Checked?"高清增强  ✓":"高清增强";
        Post(quality.Checked?"hd":"standard");
    }
    void Transitions(){
        transitions.Text=transitions.Checked?"完整过场  ✓":"完整过场";
        Post(transitions.Checked?"long":"fast");
    }
    void Post(string code){if(!closing&&ready)browser.CoreWebView2.PostWebMessageAsString(code);}
    void SetDesktop(bool pin){
        if(!firstFrame){pinOnStart=pin;return;}
        if(pin){
            Post("wallpaper");
            if(!layer.Attach(this)){
                Post("preview");Post("attachFailed");Program.Log("attach failed");return;
            }
            if(!Program.Check)tray.ShowBalloonTip(2500,"我的小屋","右键托盘的小屋图标，可暂停或恢复原桌面。",ToolTipIcon.Info);
        }else{
            layer.Detach();Post("preview");WindowState=FormWindowState.Normal;
            if(!Program.Check){Show();Activate();}
        }
    }
    bool finishPending;
    DateTime artDeadline=DateTime.MaxValue;
    // The preview is atomically replaced on each successful painting. Its UTC
    // timestamp survives sleep, a restart and a switch to wallpaper mode.
    internal static string WallPreview(string path,DateTime now,out DateTime deadline){
        deadline=DateTime.MaxValue;
        var f=new FileInfo(path);
        if(!f.Exists||f.Length<=0||f.Length>4*1024*1024||(f.Attributes&FileAttributes.ReparsePoint)!=0)return "";
        var written=f.LastWriteTimeUtc;
        if(written>now||now-written>=TimeSpan.FromHours(24))return "";
        string image=Convert.ToBase64String(File.ReadAllBytes(path));
        deadline=written.AddHours(24);
        return image;
    }
    void RefreshArt(){
        if(Program.Check)return;
        string path=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"DshPetTools","Studio","room-art.png");
        string image="";
        try{image=WallPreview(path,DateTime.UtcNow,out artDeadline);}
        catch(IOException){artDeadline=DateTime.UtcNow.AddSeconds(2);}
        catch(UnauthorizedAccessException){}
        Post("art:"+image);
    }
    void Command(string cmd){
        Program.Log("signal:"+cmd);
        switch(cmd){
            case "exit":Close();return;
            case "artwork":RefreshArt();return;
            case "finished":if(!firstFrame)finishPending=true;else Post(cmd);return;
            case "wallpaper":SetDesktop(true);return;
            case "preview":SetDesktop(false);return;
            case "pause":case "resume":paused=cmd=="pause";Post(cmd);return;
        }
        if(!firstFrame){pending=cmd;finishPending=false;return;}
        if(cmd.StartsWith("act",StringComparison.Ordinal)){
            int n;
            if(!int.TryParse(cmd.Substring(3),out n)||n<0||n>=RoomBus.Names.Length)return;
            string name=RoomBus.Names[n]+".webm";
            var root=Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            var single=Path.Combine(root,"WhaleCompanionDesktop");
            string local=Path.Combine(root,"FatFishChatter","motion",name);
            try{
                if(Directory.Exists(single)){
                    foreach(var parent in Directory.GetDirectories(single,"media-*").OrderByDescending(d=>Directory.GetLastWriteTimeUtc(d))){
                        var p=Path.Combine(parent,name);
                        if(File.Exists(p)){local=p;break;}
                    }
                }
                if(File.Exists(local))Post("sprite:"+new Uri(local).AbsoluteUri);
            }catch(IOException){}catch(UnauthorizedAccessException){}
        }else Post(cmd);
    }
    void Tick(object sender,EventArgs e){
        if(closing)return;
        if(ready&&DateTime.UtcNow>=artDeadline)RefreshArt();
        if(Program.inbox.WaitOne(0)){
            var latest=RoomBus.Take();
            if(latest!=null)Command(latest);
            for(int i=0;i<Program.signals.Count;i++)if(Program.signals[i].WaitOne(0)){
                Command(RoomBus.Keys[i]);if(closing)return;
            }
        }
        if((++ticks%20)==0 && layer.Active && (!layer.Attached||DesktopLayer.Rect(Handle)!=Screen.PrimaryScreen.Bounds)){
            if(!layer.Attached||!layer.Position())SetDesktop(false);
        }
        if(!firstFrame && (DateTime.UtcNow-since).TotalSeconds>35)Fail(new TimeoutException());
    }
    async System.Threading.Tasks.Task TimeScene(string key,string expected){
        var watch=System.Diagnostics.Stopwatch.StartNew();
        RoomBus.Send(key);
        while(watch.ElapsedMilliseconds<6500){
            await System.Threading.Tasks.Task.Delay(35);
            if(await browser.ExecuteScriptAsync("document.body.dataset.clip")==("\""+expected+"\"")){
                Program.Log("scene="+expected+" ms="+watch.ElapsedMilliseconds);return;
            }
        }
        throw new TimeoutException(key);
    }
    async System.Threading.Tasks.Task CheckPlayback(){
        await System.Threading.Tasks.Task.Delay(850);
        Program.Log("screen="+await browser.ExecuteScriptAsync("[innerWidth,innerHeight,devicePixelRatio]"));
        await TimeScene("read","read");
        await System.Threading.Tasks.Task.Delay(1800);
        Program.Log("read="+await browser.ExecuteScriptAsync("(()=>{const v=document.querySelector('.front'),q=v.getVideoPlaybackQuality();return [v.videoWidth,v.videoHeight,q.totalVideoFrames,q.droppedVideoFrames]})()"));
        using(var file=File.Create(Path.Combine(Program.Root,"reading-hd.png")))await browser.CoreWebView2.CapturePreviewAsync(CoreWebView2CapturePreviewImageFormat.Png,file);
        await TimeScene("desk","desk");
        RoomBus.Send("chat");
        await System.Threading.Tasks.Task.Delay(2400);
        var test=await browser.ExecuteScriptAsync("(()=>{const v=document.querySelector('.front'),q=v.getVideoPlaybackQuality();return [document.body.dataset.clip,v.videoWidth,v.videoHeight,q.totalVideoFrames,q.droppedVideoFrames]})()");
        Program.Log("after-chat="+test);
        if(!test.Contains("\"desk\",2688,1536"))throw new Exception("check desk");
        await TimeScene("painting","draw");
        await TimeScene("writing","desk");
        RoomBus.Send("finished");
        await TimeScene("read","read");
        Program.Log("journal-scenes=OK");
        RoomBus.Send("act4");
        await System.Threading.Tasks.Task.Delay(800);
        Program.Log("sprite="+await browser.ExecuteScriptAsync("document.querySelector('#actor').currentTime"));
        RoomBus.Send("read");RoomBus.Send("phone");
        await TimeScene("draw","draw");
        await System.Threading.Tasks.Task.Delay(400);
        quality.Checked=false;Quality();
        await System.Threading.Tasks.Task.Delay(900);
        if(await browser.ExecuteScriptAsync("document.querySelector('.front').videoWidth")!="1344")throw new Exception("check quality");
        Program.Log("quality-switch=OK");
    }
    async void CheckDesktop(){
        try{
            if(Program.Playback){await CheckPlayback();Close();return;}
            await System.Threading.Tasks.Task.Delay(900);
            using(var file=File.Create(Path.Combine(Program.Root,"preview.png")))await browser.CoreWebView2.CapturePreviewAsync(CoreWebView2CapturePreviewImageFormat.Png,file);
            SetDesktop(true);await System.Threading.Tasks.Task.Delay(1150);
            Program.Log(layer.Report());
            string moving=await browser.ExecuteScriptAsync("document.querySelector('.front').currentTime>0 && !document.body.classList.contains('preview')");
            bool ok=layer.Attached&&moving=="true";
            SetDesktop(false);
            Program.Log("video="+moving+" detached="+(!layer.Active));
            if(!ok)Environment.ExitCode=2;
            RoomBus.Send("window");
            await System.Threading.Tasks.Task.Delay(5700);
            var scene=await browser.ExecuteScriptAsync("document.body.dataset.clip");
            Program.Log("selected="+scene);
            if(scene!="\"window\"")Environment.ExitCode=3;
            RoomBus.Send("act4");
            await System.Threading.Tasks.Task.Delay(1800);
            using(var file=File.Create(Path.Combine(Program.Root,"activation.png")))await browser.CoreWebView2.CapturePreviewAsync(CoreWebView2CapturePreviewImageFormat.Png,file);
            Program.Log("sprite="+await browser.ExecuteScriptAsync("document.querySelector('#actor').currentTime"));
            Close();
        }catch(Exception ex){Fail(ex);}
    }
    protected override void OnFormClosing(FormClosingEventArgs e){
        closing=true;timer.Stop();layer.Detach();tray.Visible=false;
        base.OnFormClosing(e);
    }
    protected override void Dispose(bool disposing){
        if(disposing){timer.Dispose();tray.Dispose();}
        base.Dispose(disposing);
    }
}
