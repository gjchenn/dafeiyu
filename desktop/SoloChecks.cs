using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using System.Web.Script.Serialization;
using Size=System.Drawing.Size;
using Forms=System.Windows.Forms;
namespace WhaleCompanion {
internal static class SoloChecks {
    static void Check(bool ok,string message){if(!ok)throw new Exception(message);}
    static T Field<T>(object w,string key){return (T)w.GetType().GetField(key,BindingFlags.NonPublic|BindingFlags.Instance).GetValue(w);}
    static void Show(Window w){
        w.Left=-24000;w.Top=-24000;w.ShowInTaskbar=false;w.Opacity=0;w.ShowActivated=false;
        w.WindowStartupLocation=WindowStartupLocation.Manual;w.Show();
        w.Dispatcher.Invoke(DispatcherPriority.ApplicationIdle,(Action)delegate{});
    }
    static void Draw(Window w,string name){
        w.UpdateLayout();
        var v=(FrameworkElement)w.Content;
        var bmp=new RenderTargetBitmap((int)v.ActualWidth,(int)v.ActualHeight,96,96,PixelFormats.Pbgra32);
        bmp.Render(v);
        var writer=new PngBitmapEncoder();writer.Frames.Add(BitmapFrame.Create(bmp));
        using(var f=File.Create(name+".png"))writer.Save(f);
    }
    static void TimingTests(){
        var s=new DesktopSpeech.AutoSchedule();
        s.Configure(5,0);
        Check(s.Greeting && !s.Due(7999) && s.Due(8000),"8s greeting");
        Check(s.Describe(1000,null,false,false).EndsWith("00:07"),"opening ETA");
        s.Displayed(8000);
        Check(!s.Greeting && s.Describe(8000,null,false,false).EndsWith("05:00"),"full timer");
        s.Configure(5,290000);
        Check(!s.Due(307999) && s.Due(308000),"unrelated changes do not defer auto");
        Check(s.Describe(308001,null,false,true).Contains("气泡"),"manual bubble guard");
        Check(s.Describe(308001,"免打扰时段",false,false)=="免打扰时段","pause reason");
        s.Retry(308200);Check(!s.Due(323199)&&s.Due(323200),"retry");
        s.Configure(0,400000);Check(!s.Due(9999999),"disabled");
        s.Configure(5,500000);Check(s.Greeting && s.Due(508000),"resume");
        var defaults=Options.Load();
        Check(defaults.Minutes==5 && !defaults.PauseOnIdle,"new default");
        var previous=new Options{Minutes=5,PauseOnIdle=true,AutoScheduleVersion=0};
        previous.Normalize();previous.Save();
        var loaded=Options.Load();
        Check(loaded.Minutes==5&&!loaded.PauseOnIdle,"v1 idle conflict");
        loaded.PauseOnIdle=true;loaded.Save();
        Check(Options.Load().PauseOnIdle,"idle opt-in preserved");
        previous.Minutes=0;previous.Save();loaded=Options.Load();
        Check(loaded.Minutes==0&&loaded.PauseOnIdle,"preserve pause");
        previous.Minutes=1;previous.Save();loaded=Options.Load();
        Check(loaded.Minutes==1&&loaded.PauseOnIdle,"preserve custom interval");
        loaded.Quiet=true;loaded.StartQuiet=23;loaded.EndQuiet=8;
        Check(loaded.Muted(23)&&loaded.Muted(3)&&!loaded.Muted(8),"overnight quiet");
        defaults.Save();Console.WriteLine("PASS: first line, five minutes, pause, retry, migration, re-enable, custom interval, quiet hours.");
    }
    static void TestUI(){
        var o=Options.Load();
        Check(o.WalkOnDrag && !o.Selected.Ready && o.Selected.Base=="" && o.Selected.Secret=="" && o.Character=="大肥鱼" && o.Idle==Library.Rest,"defaults");
        string picked="";
        bool saved=false;
        var w=new Settings(o,d=>{d.Save();saved=true;},n=>picked=n,delegate{},"准备好了",1);
        Show(w);
        var tiles=Field<WrapPanel>(w,"chips");
        Check(tiles.Children.Count==115,"115 buttons");
        foreach(Button tile in tiles.Children){
            tile.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Check(picked==(string)tile.Tag && Library.Has(picked),"tile action");
        }
        var group=Field<ComboBox>(w,"category");
        for(int i=1;i<group.Items.Count;i++){
            group.SelectedIndex=i;
            Check((string)group.SelectedItem=="我的动作"||tiles.Children.OfType<Button>().Any(),"category empty");
        }
        group.SelectedIndex=0;
        Draw(w,"library");
        w.Go(4);Draw(w,"inspiration");w.Go(2);w.SetSchedule("下次发言  04:52");Draw(w,"talk");w.Go(3);Draw(w,"blank-api");w.Go(0);Draw(w,"solo-appearance");
        Field<TextBox>(w,"petName").Text="奶糖";
        Field<Button>(w,"apply").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        o=Options.Load();
        Check(saved && o.Character=="奶糖" && o.NamedPersona.Contains("奶糖") && !o.NamedPersona.Contains("大肥鱼") && !o.Selected.Ready,"offline name save");
        var popup=new QuickMenu(o,delegate{});popup.Build(0);popup.Build(1);popup.Build(0);
        popup.SetSchedule("下次发言  04:52");Show(popup);((FrameworkElement)popup.Content).Margin=new Thickness(0);Draw(popup,"countdown");popup.Close();
        var chat=new ChatWindow(o,new Conversation(),delegate{},delegate{});
        Show(chat);Draw(chat,"chat-empty");
        Check(chat.Title=="奶糖 · 聊天" && !Field<Button>(chat,"send").IsEnabled,"chat offline");
        chat.Close();
        o.Selected.Base="http://localhost:4000/v1";o.Selected.Model="test";o.Selected.Anonymous=true;
        var log=new Conversation();
        chat=new ChatWindow(o,log,delegate{},delegate{});
        bool gotName=false;
        chat.Complete=(p,msg,tok)=>{gotName=msg[0].content.Contains("奶糖");return System.Threading.Tasks.Task.FromResult("听见啦。");};
        Show(chat);Field<TextBox>(chat,"input").Text="你好";
        Field<Button>(chat,"send").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Check(log.Count==2 && gotName,"mock chat");chat.Close();
        Console.WriteLine("UI: all 115 tiles, offline save, rename, chat and mock reply OK");
        using(var pet=new Pet(o)){
            int frames=0;pet.Presented=(a,t)=>frames++;
            pet.CheckBegin();pet.CheckMove(30,0);Check(pet.CheckMode=="R","walk right");
            pet.CheckMove(-20,3);Check(pet.CheckMode=="L","walk left");
            pet.CheckRelease();Check(pet.CheckMode==Library.Rest,"release");
            ContextChecks.Layers(pet,o);
            var watch=Stopwatch.StartNew();
            while(watch.ElapsedMilliseconds<1800){Forms.Application.DoEvents();Thread.Sleep(1);}
            Console.WriteLine("Frames rendered in 1.8s including start: "+frames);Check(frames>25,"render");
            pet.Hide();
            o.WalkOnDrag=false;pet.Adjust(true);
            pet.CheckBegin();pet.CheckMove(30,0);Check(pet.CheckMode==Library.Listen,"drag suspension");
            pet.CheckRelease();Check(pet.CheckMode==Library.Drop,"drop");
            pet.Hide();
        }
    }
    static int Play(string name,int max){
        int n=0, valid=0;
        using(var m=new Movie(name,new Size(304,171),null,max>0)){
            var timer=Stopwatch.StartNew();Check(m.Rate==24,"rate");
            while(!m.Finished){
                Check(timer.ElapsedMilliseconds<13000,"timeout");
                byte[] frame;
                if(!m.Next(out frame)){Thread.Yield();continue;}
                int visible=0,empty=0;
                for(int i=3;i<frame.Length;i+=4){
                    if(frame[i]>127)visible++;
                    if(frame[i]<5)empty++;
                }
                Check(empty>500,"alpha "+name+" "+n);
                if(visible>120)valid++;
                m.Return(frame);n++;
                if(max>0 && n==max)break;
            }
            Check(!m.Failed && valid>0,"decoder "+name);
        }
        return n;
    }
    [STAThread] static int Main(){
        try{
            DouyinAssistant.Install();Desktop.SetProcessDPIAware();Forms.Application.EnableVisualStyles();
            Console.WriteLine("Test cache: "+Data.Home);
            var watch=Stopwatch.StartNew();
            Portable.Ensure();Check(Library.Installed,"cold install");Console.WriteLine("Extract: "+watch.ElapsedMilliseconds+" ms");
            File.WriteAllText(Library.FileOf(Library.Rest),"damaged test file");
            Portable.Ensure();Check(new FileInfo(Library.FileOf(Library.Rest)).Length>100000,"repair");
            watch.Restart();Portable.Ensure();Console.WriteLine("Warm verification: "+watch.ElapsedMilliseconds+" ms");
            TimingTests();ContextChecks.Verify();TestUI();if(Environment.GetEnvironmentVariable("PET_TEST_QUICK")=="1")return 0;
            int total=0;
            var expected=new JavaScriptSerializer().Deserialize<Dictionary<string,int>>(File.ReadAllText("frames.json"));
            foreach(string key in Library.Actions){
                int frames=Play(key,0);total+=frames;
                int wanted=expected[Path.GetFileName(Library.FileOf(key))];
                if(frames!=wanted)throw new Exception("Mismatch "+key+" "+frames+"/"+wanted);
            }
            Console.WriteLine("Transparent frames: "+total+"/27214");
            Check(total==27214 && Play(Library.Rest,490)==490,"frames or loop");
            var extra=Extras.Save(Library.FileOf(Library.Hello),"独立测试",false,null);
            Check(Extras.Inspect(Extras.PathOf(extra),CancellationToken.None)>2,"extra");
            Extras.Remove(extra);
            Console.WriteLine("Loop, custom animation and cache repair OK");
            return 0;
        }catch(Exception ex){Console.Error.WriteLine(ex);return 1;}
    }
}
}
