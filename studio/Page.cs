using System;
using System.IO;
using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Threading.Tasks;
using Microsoft.Web.WebView2.Wpf;
using Microsoft.Web.WebView2.Core;
namespace WhaleCompanion {

internal sealed partial class Settings {
    Button studioNav;
    Grid studioHost;
    Border actionFooter;
    Options live;
    StudioPane studio;
    bool expandedStudio;
    Button diaryNav;
    StudioPane journal;
    internal static Window JournalWindow {get;private set;}
    internal static void CloseJournal(){if(JournalWindow!=null)JournalWindow.Close();}
    internal static void OpenJournal(Options opt){
        if(!RoomLink.EnabledFor(opt))return;
        if(JournalWindow!=null){
            if(JournalWindow.WindowState==WindowState.Minimized)JournalWindow.WindowState=WindowState.Normal;
            JournalWindow.Activate();return;
        }
        var icon=PetIcon.For();
        var pane=new StudioPane(opt,delegate{},icon as BitmapSource,true,true);
        var size=SystemParameters.WorkArea;
        var win=new Window{Title="大肥鱼日记",Icon=icon,Content=pane,Background=Brushes.White,
            Width=Math.Min(868,size.Width-16),Height=Math.Min(825,size.Height-24),
            MinWidth=Math.Min(490,size.Width-16),MinHeight=Math.Min(390,size.Height-24),
            WindowStartupLocation=WindowStartupLocation.CenterScreen,UseLayoutRounding=true,SnapsToDevicePixels=true};
        JournalWindow=win;
        win.Closed+=delegate{pane.Release();if(JournalWindow==win)JournalWindow=null;};
        System.Windows.Forms.Integration.ElementHost.EnableModelessKeyboardInterop(win);
#if STUDIO_TEST
        win.ShowInTaskbar=false;win.ShowActivated=false;win.WindowStartupLocation=WindowStartupLocation.Manual;win.Left=-9000;
#endif
        win.Show();
    }
    void AddDiaryNav(StackPanel tabs){
        diaryNav=Btn("");
        var name=T("大肥鱼日记",14);
        name.ClearValue(TextBlock.ForegroundProperty);name.ClearValue(TextBlock.FontWeightProperty);
        diaryNav.Content=Bar(Glyph("\uE8F1"),name);diaryNav.HorizontalContentAlignment=HorizontalAlignment.Left;
        System.Windows.Automation.AutomationProperties.SetName(diaryNav,"大肥鱼日记");
        diaryNav.Height=44;diaryNav.ToolTip="翻阅大肥鱼的日记，设置每天动笔的时间";
        studioNav.Margin=M(0,0,0,7);
        diaryNav.Click+=delegate{Go(6);};tabs.Children.Add(diaryNav);
    }
    void StudioNavigation(int page){
        if(studioNav==null)return;
        bool show=page==5,diary=page==6;
        studioNav.Background=show?C("#DDEBFF"):Brushes.Transparent;
        studioNav.Foreground=C(show?"#165FC6":"#4B627E");
        studioNav.FontWeight=show?FontWeights.SemiBold:FontWeights.Normal;
        diaryNav.Background=diary?C("#DDEBFF"):Brushes.Transparent;
        diaryNav.Foreground=C(diary?"#165FC6":"#4B627E");
        diaryNav.FontWeight=diary?FontWeights.SemiBold:FontWeights.Normal;
        actionFooter.Visibility=view.Visibility=show||diary?Visibility.Collapsed:Visibility.Visible;
        studioHost.Visibility=show||diary?Visibility.Visible:Visibility.Collapsed;
        if(studio!=null)studio.Visibility=show?Visibility.Visible:Visibility.Collapsed;
        if(journal!=null)journal.Visibility=diary?Visibility.Visible:Visibility.Collapsed;
        if(diary){
            diaryNav.BringIntoView();
            if(journal==null){
                journal=new StudioPane(live,delegate{Go(3);},Icon as BitmapSource,true);
                studioHost.Children.Add(journal);
                Closed+=delegate{journal.Release();};
            }else journal.RefreshJournal();
        }
        if(!show)return;
        studioNav.BringIntoView();
        if(!expandedStudio&&WindowState==WindowState.Normal){
            expandedStudio=true;
            Rect area=SystemParameters.WorkArea;
            Width=Math.Max(Width,Math.Min(1230,area.Width-20));
            Height=Math.Max(Height,Math.Min(794,area.Height-22));
            if(IsLoaded){
                Left=area.X+(area.Width-Width)/2;
                Top=area.Y+(area.Height-Height)/2;
            }
        }
        if(studio==null){
            studio=new StudioPane(live,delegate{Go(3);},Icon as BitmapSource);
            studioHost.Children.Add(studio);
            Closed+=delegate{studio.Release();};
        }else {studio.Check();studio.ForwardDraft();}
    }
}
internal sealed class StudioPane:Grid {
    readonly bool diary,standalone;
    readonly Options live;
    readonly Action manage;
    readonly BitmapSource icon;
    WebView2 web;
    StudioWorker worker;
    static bool sdk;
    bool disposed,starting,waiting;
    readonly System.Windows.Threading.DispatcherTimer poll=new System.Windows.Threading.DispatcherTimer{Interval=TimeSpan.FromSeconds(2)};
    internal StudioPane(Options o,Action profile,BitmapSource avatar,bool diary=false,bool standalone=false){
        this.diary=diary;this.standalone=standalone;
        live=o;manage=profile;icon=avatar;
        Background=Brushes.White;
        Message(diary?"正在准备日记本…":"正在准备抖音助手…","首次打开会解压本地组件，请稍候。",false);
        Loaded+=delegate{if(!disposed&&!starting&&web==null)Begin();};
        poll.Tick+=delegate{Check();};
    }
    internal async void RefreshJournal(){
        Check();
        if(!diary||disposed||web==null||web.CoreWebView2==null)return;
        try{await web.ExecuteScriptAsync("window.dispatchEvent(new Event('petjournalrefresh'))");}catch{}
    }
    internal async void ForwardDraft(){
        if(diary)return;
        if(web==null||web.CoreWebView2==null||disposed||String.IsNullOrEmpty(DouyinAssistant.Pending))return;
        string text=DouyinAssistant.Pending;DouyinAssistant.Pending=null;
        try{
            var script="window.petComposerReady&&(window.dispatchEvent(new CustomEvent('petdraft',{detail:"+StudioWorker.Json().Serialize(text)+"})),true)";
            if(await web.ExecuteScriptAsync(script)=="true")return;
        }catch{}
        if(DouyinAssistant.Pending==null)DouyinAssistant.Pending=text;
    }
    internal void Check(){
        if(waiting&&!starting&&!disposed&&!StudioWorker.OtherRunning()){waiting=false;poll.Stop();Begin();return;}
        if(!diary&&!disposed&&web!=null&&!starting&&!String.IsNullOrEmpty(DouyinAssistant.Pending))ForwardDraft();
        if(!starting&&!disposed&&web!=null&&worker!=null&&!worker.Running){
            DropView();Message(diary?"日记已断开":"助手已停止",diary?"重新连接后可以继续翻阅日记。":"重新连接后可以继续查看任务和记录。",true);
        }
    }
    void DropView(){
        poll.Stop();
        if(web!=null){Children.Remove(web);web.Dispose();web=null;}
    }
    internal void Release(){disposed=true;DropView();}
    void Message(string title,string body,bool retry){
        Children.Clear();
        var box=new StackPanel{VerticalAlignment=VerticalAlignment.Center,HorizontalAlignment=HorizontalAlignment.Center,MaxWidth=450};
        box.Children.Add(new Image{Source=icon,Width=60,Height=60,Margin=new Thickness(0,0,0,15)});
        box.Children.Add(new TextBlock{Text=title,TextAlignment=TextAlignment.Center,FontWeight=FontWeights.SemiBold,FontSize=21,Foreground=new SolidColorBrush(Color.FromRgb(26,51,82))});
        box.Children.Add(new TextBlock{Text=body,TextAlignment=TextAlignment.Center,TextWrapping=TextWrapping.Wrap,Margin=new Thickness(18,10,18,18),FontSize=14,Foreground=new SolidColorBrush(Color.FromRgb(78,104,134))});
        if(retry){
            var b=new Button{Content="重新连接",Height=38,Width=116};
            b.Click+=delegate{Begin();};box.Children.Add(b);
        }
        Children.Add(box);
    }
    string Avatar(){
        using(var stream=new MemoryStream()){
            var png=new PngBitmapEncoder();png.Frames.Add(BitmapFrame.Create(icon));png.Save(stream);
            return "data:image/png;base64,"+Convert.ToBase64String(stream.ToArray());
        }
    }
    async void Begin(){
        if(disposed||starting)return;
        waiting=false;
        starting=true;
        Message(diary?"正在翻开日记…":"正在连接抖音助手…","沿用桌宠已保存的 API 设置",false);
        string step="服务";
        try{
            worker=await DouyinAssistant.Ensure(live);
            if(disposed)return;
            step="页面";
            if(!sdk){CoreWebView2Environment.SetLoaderDllFolderPath(Path.Combine(worker.Folder,"sdk"));sdk=true;}
            var env=await CoreWebView2Environment.CreateAsync(null,Path.Combine(StudioFiles.Root,"Panel"),null);
            if(disposed)return;
            var browser=new WebView2{HorizontalAlignment=HorizontalAlignment.Stretch,VerticalAlignment=VerticalAlignment.Stretch};
            web=browser;Children.Add(browser);
            await browser.EnsureCoreWebView2Async(env);
            if(disposed)return;
            var core=browser.CoreWebView2;
            core.Settings.AreDefaultContextMenusEnabled=false;
            core.Settings.AreDevToolsEnabled=false;
            core.Settings.IsPasswordAutosaveEnabled=false;
            core.Settings.IsGeneralAutofillEnabled=false;
            core.Settings.AreHostObjectsAllowed=false;
            core.Settings.IsZoomControlEnabled=false;
            var origin=worker.Origin+"/";
            core.NavigationStarting+=delegate(object sender,CoreWebView2NavigationStartingEventArgs e){if(e.Uri!=origin)e.Cancel=true;};
            core.NewWindowRequested+=delegate(object sender,CoreWebView2NewWindowRequestedEventArgs e){e.Handled=true;};
            core.PermissionRequested+=delegate(object sender,CoreWebView2PermissionRequestedEventArgs e){e.State=CoreWebView2PermissionState.Deny;};
            core.AddWebResourceRequestedFilter(origin+"*",CoreWebView2WebResourceContext.All);
            core.WebResourceRequested+=delegate(object sender,CoreWebView2WebResourceRequestedEventArgs e){
                if(e.Request.Uri.StartsWith(origin,StringComparison.Ordinal))e.Request.Headers.SetHeader("X-Pet-Session",worker.Session);
            };
            core.WebMessageReceived+=delegate(object sender,CoreWebView2WebMessageReceivedEventArgs e){
                if(disposed||e.Source!=origin)return;
                string action;try{action=e.TryGetWebMessageAsString();}catch{return;}
                if(diary){
                    if(action=="artApi"&&DouyinAssistant.Route!=null)DouyinAssistant.Route(Settings.ArtApiPage);
                    if(action=="journalWindow"&&!standalone)Settings.OpenJournal(live);
                    if(action=="journalFolder"||action=="journalArtFolder")try{
                        var target=Directory.CreateDirectory(Path.Combine(worker.Memory,"diary"));
                        if(action=="journalArtFolder"&&(target.Attributes&FileAttributes.ReparsePoint)==0)
                            target=target.CreateSubdirectory("插画");
                        if((target.Attributes&FileAttributes.ReparsePoint)==0)Process.Start(new ProcessStartInfo(target.FullName){UseShellExecute=true});
                    }catch{}
                    return;
                }
                if(action=="profile")manage();
                if((action=="memory"||action=="persona")&&Directory.Exists(worker.Memory)){
                    string folder=action=="memory"?worker.Memory:Path.Combine(worker.Memory,"persona");
                    try{if(Directory.Exists(folder))Process.Start(new ProcessStartInfo(folder){UseShellExecute=true});}catch{}
                }
            };
            var settings=StudioWorker.Json().Serialize(new{model=worker.Model,ready=worker.Online,localOnly=worker.LocalOnly,icon=Avatar(),diary=diary,standalone=standalone});
            await core.AddScriptToExecuteOnDocumentCreatedAsync("if(location.origin==='"+worker.Origin+"')window.__pet=Object.freeze("+settings+");");
            if(disposed)return;
            core.NavigationCompleted+=delegate(object sender,CoreWebView2NavigationCompletedEventArgs e){
                if(disposed||web!=browser)return;
                if(!e.IsSuccess||e.HttpStatusCode>=400){
                    Dispatcher.BeginInvoke((Action)delegate{if(disposed||web!=browser)return;DropView();Message("页面没有加载成功","请重新连接本地助手。",true);});
                }
            };
            core.Navigate(origin);poll.Start();
        }catch(Exception e){
            if(!disposed){
#if STUDIO_TEST
                Console.WriteLine(e);
#endif
                DropView();
                string msg=step=="服务"&&e is InvalidOperationException?e.Message:"请检查 WebView2 运行时及本地目录权限。";
                if(StudioWorker.OtherRunning()&&step=="服务"){
                    waiting=true;Message("正在等待独立版退出","请在任务栏托盘右键旧抖音助手，选择「退出软件」。\n本页会自动连接，沿用桌宠的 API 和已有观看记录。",false);
                    poll.Start();return;
                }
                Message(diary?"无法打开日记":"无法启动抖音助手",msg+"  ·  "+step+" / "+e.GetType().Name,true);
            }
        }finally{starting=false;}
    }
}
}
