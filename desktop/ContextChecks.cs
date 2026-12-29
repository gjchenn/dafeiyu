using System;
using System.Linq;
using System.Drawing;
using System.Threading;
using System.Threading.Tasks;
using System.Runtime.InteropServices;
using System.Web.Script.Serialization;
using System.Windows.Forms;

namespace WhaleCompanion {

internal static class ContextChecks {
    static void Assert(bool ok,string error){if(!ok)throw new Exception(error);}
    public static void Verify(){
        var o=Options.Load();
        Assert(!o.UseWeather && o.City=="" && o.ChatHints,"defaults");
        int requests=0;
        Weather.Fetch=(url,token)=>{
            requests++;
            if(url.StartsWith("https://geocoding-api.open-meteo.com/")){
                if(url.EndsWith(Uri.EscapeDataString("测试城市")))return Task.FromResult("{}");
                Assert(url.EndsWith(Uri.EscapeDataString("测试城")),"query format");
                return Task.FromResult(@"{""results"":[{""name"":""测试城"",""country"":""测试国"",""latitude"":32.125,""longitude"":118.52}]}");
            }
            Assert(url.StartsWith("https://api.open-meteo.com/v1/forecast?latitude=32.125&longitude=118.52&current="),"weather request");
            long t=(long)(DateTime.UtcNow-new DateTime(1970,1,1,0,0,0,DateTimeKind.Utc)).TotalSeconds;
            return Task.FromResult(new JavaScriptSerializer().Serialize(new{utc_offset_seconds=28800,current=new{time=t,temperature_2m=15.2,weather_code=61}}));
        };
        var ct=CancellationToken.None;
        foreach(var q in new[]{"常熟","常熟市","苏州常熟","江苏省苏州市常熟市","Changshu"}){
            var local=Weather.Search(q,ct).Result.First();
            Assert(local.Label=="江苏省 · 苏州市 · 常熟市" && local.Coordinates=="31.658&longitude=120.7481" && requests==0,"county search without network");
        }
        var voice=new AmbientVoice();var conv=new Conversation();
        var dt=Weather.ForPrompt(o,ct).Result;Assert(requests==0 && dt.Contains("电脑当地时间"),"time, no weather calls");
        o.City="测试城";
        Assert(Weather.ForPrompt(o,ct).Result.Contains(o.City)&&requests==0,"region without weather");
        o.WeatherPlace=Weather.Search(o.City,ct).Result.Single();o.UseWeather=true;
        Assert(Weather.ForPrompt(o,ct).Result.Contains("小雨")&&Weather.ForPrompt(o,ct).Result.Contains("15.2")&&requests==3,"weather and cache");
        o.WeatherPlace.latitude=43;
        Weather.Fetch=(url,t)=>{throw new System.IO.IOException();};
        Assert(!Weather.ForPrompt(o,ct).Result.Contains("小雨"),"offline fallback and no cache leak");
        o.WeatherPlace.latitude=32.125;
        conv.Record("旧的信息","最旧的对话");
        conv.Record("今早在画花","好期待你的画呀");
        conv.Record("口令是123456","不要写出来");
        conv.Record("醒来很开心","那我也开心");
        var fragments=conv.RecentFragments();
        Assert(fragments.Length==4&&fragments.Contains("今早在画花")&&!fragments.Any(s=>s.Contains("口令")||s.Contains("旧的")),"filtered recent turns");
        o.Selected.Anonymous=true;o.Selected.Base="http://localhost:43127/v1";o.Selected.Model="mock";
        int calls=0;
        voice.Remember("我想给月亮系一条围巾。");
        voice.Complete=(profile,messages,t)=>{
            calls++;
            var msg=messages.Last().content;
            Assert(msg.Contains("今早在画花") && msg.Contains("小雨") && msg.Contains("电脑当地时间") && msg.Contains("测试城") &&
                msg.Contains("给月亮系") && !msg.Contains("123456"),"context selection");
            return Task.FromResult(calls==1?"我想给月亮系一条围巾！":"今天的云好像棉花糖。");
        };
        var first=voice.Generate(o,conv,true,ct).Result;
        Assert(first.AI && calls==2 && first.Text.Contains("棉花糖"),"API opening and repeat rejection");
        o.ChatHints=false;o.UseWeather=false;
        voice.Complete=(profile,messages,t)=>{
            var msg=messages.Last().content;
            Assert(!msg.Contains("今早在画花")&&!msg.Contains("小雨"),"disabled hints");
            return Task.FromResult("奶油风吹来了。");
        };
        Assert(voice.Generate(o,conv,false,ct).Result.AI,"follow-up generation");
        voice.Complete=(profile,messages,t)=>{throw new Failure("模拟连接失败");};
        Assert(!voice.Generate(o,conv,false,ct).Result.AI,"local fallback");
        conv.Clear();Assert(conv.RecentFragments().Length==0,"forget");
        Assert(!new JavaScriptSerializer().Serialize(o).Contains("今早在画花"),"history must remain in memory");
        foreach(var area in new[]{new Rectangle(0,0,1920,1040),new Rectangle(-1920,-400,1920,1080),new Rectangle(1440,100,1280,940)}){
            foreach(int z in Options.Sizes){
                var size=new Size((int)Math.Round(z*2.08),(int)Math.Round(z*1.17));
                Point p=Docking.Home(area,size);
                const int right=436,bottom=330;
                Assert(Math.Abs(area.Right-p.X-size.Width*right/640d-Ui.P(18))<=1 && Math.Abs(area.Bottom-p.Y-size.Height*bottom/360d-Ui.P(14))<=1,"visible right/bottom");
                var data=new byte[size.Width*size.Height*4];
                Assert(Pet.RequiredInset(data,size,p,area).IsEmpty,"transparent padding");
                data[data.Length-1]=255;
                var inset=Pet.RequiredInset(data,size,p,area);
                Assert(p.X-inset.X+size.Width<=area.Right && p.Y-inset.Y+size.Height<=area.Bottom,"full-width clip stays visible");
            }
        }
        Console.WriteLine("PASS: time, recent chat, duplicate retry, weather off, city, cache, failure, privacy, 15 monitor/size combinations");
    }
    [DllImport("user32.dll")] static extern int GetWindowLong(IntPtr hwnd,int index);
    [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr hwnd,IntPtr after,int x,int y,int w,int h,uint flags);
    internal static void Layers(Pet pet,Options o){
        using(var bubble=new Speech(pet,o)){
            var before=GetForegroundWindow();
            pet.ReturnHome();Application.DoEvents();
            var area=Screen.FromRectangle(pet.Head).WorkingArea;
            Assert(!o.Placed && pet.Location==Docking.Home(area,pet.Size),"reset and home position");
            int original=o.PetSize;o.PetSize=208;pet.Adjust(false);pet.CheckWorkArea();
            Assert(!o.Placed && pet.Location==Docking.Home(area,pet.Size),"home resize");
            o.PetSize=original;pet.Adjust(false);
            SetWindowPos(pet.Handle,new IntPtr(-2),0,0,0,0,0x13);
            Assert((GetWindowLong(pet.Handle,-20)&8)==0,"simulate lost topmost");
            Docking.KeepVisible(pet,bubble);
            Assert((GetWindowLong(pet.Handle,-20)&8)!=0,"topmost restored");
            Assert(before==GetForegroundWindow(),"no focus theft");
            Console.WriteLine("PASS: native home, size change and restoration of lost topmost without activation");
        }
    }
}
}
