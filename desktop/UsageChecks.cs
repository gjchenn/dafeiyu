using System;
using System.IO;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Web.Script.Serialization;

namespace WhaleCompanion {
internal sealed partial class Settings {
    internal void CheckUsage(bool art,string total,string calls){
        Go(art?ArtApiPage:3);
        if(usageValues[0,2].Text!=total||usageValues[0,3].Text!=calls)
            throw new Exception("Usage tab did not refresh "+usageValues[0,2].Text);
        var root=(FrameworkElement)Content;
        root.Measure(new Size(878,650));root.Arrange(new Rect(0,0,878,650));root.UpdateLayout();
        var bitmap=new RenderTargetBitmap(878,650,96,96,PixelFormats.Pbgra32);
        bitmap.Render(root);
        var png=new PngBitmapEncoder();png.Frames.Add(BitmapFrame.Create(bitmap));
        using(var f=File.Create(art?"usage-art.png":"usage-chat.png"))png.Save(f);
    }
}
internal static class UsageChecks {
    static void Check(bool ok,string label){
        if(!ok)throw new InvalidOperationException(label);
        Console.WriteLine("OK "+label);
    }
    static void ResetCache(){
        typeof(TokenUsage).GetField("ledger",BindingFlags.NonPublic|BindingFlags.Static).SetValue(null,null);
    }
    [STAThread] static int Main(string[] args){
        DouyinAssistant.Install();Ui.Scale=1;
        var home=Data.Home;
        Directory.CreateDirectory(Path.Combine(home,"diary"));
        var path=Data.PathFor(TokenUsage.FileName);
        var png=Path.Combine(home,"diary","插画","2026-01-01-abcdefabcdeffedc-1800000000000-123456abcdef.png");
        try{
            var json=new JavaScriptSerializer();
            var p=new Profile{Name="本机测试",Base="http://127.0.0.1:"+int.Parse(args[0])+"/v1",Model="local-test",Anonymous=true};
            var opt=new Options();opt.Profiles.Add(p.Clone());opt.Normalize();
            Gateway.Models(p).GetAwaiter().GetResult();
            p.Model="failed";
            try{Gateway.Ask(p,"fixture","test").GetAwaiter().GetResult();throw new Exception("Expected 429");}catch(Failure){}
            Check(TokenUsage.Read(false).All.Calls==0,"skip model list and HTTP failure");
            p.Model="local-test";
            Gateway.Ask(p,"private fixture","test").GetAwaiter().GetResult();
            var chat=TokenUsage.Read(false);
            Check(chat.All.Total==13023 && chat.All.Input==12345 && chat.All.Output==678 && chat.All.Calls==1,"chat input + output without double-counting cached tokens");
            var art=new DiaryArt(home,false);
            var conf=art.SaveConnection(art.Connection(),p.Base,"image-fixture","offline-only",false);
            art.Handle(json.Serialize(new {action="preferences",wall=false,style=conf.style,size=conf.size,version=conf.version}),home,CancellationToken.None).GetAwaiter().GetResult();
            Check(TokenUsage.Read(true).All.Calls==0,"preferences do not count");
            art.Handle(json.Serialize(new {action="paint",version=art.Connection().version,prompt="private fixture",file=Path.GetFileName(png)}),home,CancellationToken.None).GetAwaiter().GetResult();
            var image=TokenUsage.Read(true).Today;
            Check(image.Input==123 && image.Output==1234 && image.Total==1357 && image.Calls==1 && File.Exists(png),"real image response parser and separate totals");
            var view=new Settings(opt,delegate{},delegate{},delegate{},"",3);
            view.CheckUsage(false,13023L.ToString("N0"),"1");
            view.CheckUsage(true,1357L.ToString("N0"),"1");
            p.Model="no-usage";Gateway.Ask(p,"hello","test").GetAwaiter().GetResult();
            view.CheckUsage(false,13023L.ToString("N0")+"*","2");view.Close();
            ResetCache();
            Check(TokenUsage.Read(false).All.Calls==2 && TokenUsage.Read(false).All.TotalReports==1 && TokenUsage.Read(true).All.Total==1357,"stored counts and missing usage");
            var data=File.ReadAllText(path);
            Check(!data.Contains("test")&&!data.Contains("fixture")&&!data.Contains("offline")&&!data.Contains("127.0.0.1"),"no private request data");
            var state=json.Deserialize<TokenUsage.Ledger>(data);
            state.Date="2001-01-01";
            File.WriteAllText(path,json.Serialize(state));ResetCache();
            Check(TokenUsage.Read(true).Today.Calls==0 && TokenUsage.Read(false).All.Total==13023,"midnight rollover while idle");
            Parallel.For(0,20,i=>TokenUsage.ChatResponse("{\"usage\":{\"total_tokens\":11}}"));
            TokenUsage.Record(true,null);
            Check(TokenUsage.Read(false).Today.Total==220 && TokenUsage.Read(false).All.Total==13243 &&
                  TokenUsage.Read(false).Today.InputReports==0 && TokenUsage.Read(true).Today.TotalReports==0 &&
                  TokenUsage.Read(true).Today.Calls==1 && TokenUsage.Read(true).All.Total==1357,"concurrency, total-only and unreported usage");
            ResetCache();File.WriteAllText(path,"broken");
            TokenUsage.ChatResponse("{}");
            Check(TokenUsage.Read(false).Warning!="" && File.ReadAllText(path)=="broken","malformed local file kept intact");
            return 0;
        }catch(Exception ex){Console.Error.WriteLine(ex);return 1;}
        finally{
            foreach(string file in new[]{path,png,Path.Combine(home,"diary-art.json")})if(File.Exists(file))File.Delete(file);
            foreach(string dir in new[]{Path.GetDirectoryName(png),Path.Combine(home,"diary"),home})
                if(Directory.Exists(dir)&&Directory.GetFileSystemEntries(dir).Length==0)Directory.Delete(dir);
        }
    }
}
}
