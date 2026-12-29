#if STUDIO_TEST
using System;
using System.Text;
using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
namespace WhaleCompanion {
internal sealed partial class Settings {
    internal void CheckArtPanel(int port){
        if(artSection.Visibility!=Visibility.Visible||chatSection.Visibility==Visibility.Visible||
            artOriginal.style!="大肥鱼蜡笔手账"||artOriginal.secret!="")throw new Exception("initial drawing tab");
        var address="http://127.0.0.1:"+port+"/v1";
        artUrl.Text=address+"/images/generations";artModel.Text="fixture";
        artKey.Password="offline-art-test-only";
        Go(3);
        if(chatSection.Visibility!=Visibility.Visible||artSection.Visibility==Visibility.Visible)throw new Exception("chat tab");
        Commit();
        if(artSection.Visibility!=Visibility.Visible||artOriginal.secret!="")throw new Exception("unsaved changes");
        Commit();
        if(artUrl.Text!=address||artOriginal.secret==""||artKey.Password!="")throw new Exception("save");
        string encrypted=artOriginal.secret;
        artKey.Password="transient";artUrl.Text=address+"/other";Commit();
        if(!hint.Text.Contains("更换地址")||artKey.Password!=""||artwork.Connection().secret!=encrypted)throw new Exception("address binding");
        artUrl.Text=address;Commit();
        if(artOriginal.secret!=encrypted)throw new Exception("blank key must be preserved");
        clearArt.IsChecked=true;Commit();
        if(artwork.Connection().secret!=""||artOriginal.auto)throw new Exception("clear");
        artKey.Password="offline-art-test-only";Commit();
        if(artOriginal.secret==""||draft.Selected.Model!="offline"||draft.Selected.Secret!="")throw new Exception("chat isolation");
        Go(3);Go(ArtApiPage);
        var element=(FrameworkElement)Content;
        element.Measure(new Size(878,650));element.Arrange(new Rect(0,0,878,650));element.UpdateLayout();
        var bmp=new RenderTargetBitmap(878,650,96,96,PixelFormats.Pbgra32);bmp.Render(element);
        var png=new PngBitmapEncoder();png.Frames.Add(BitmapFrame.Create(bmp));
        using(var f=File.Create("edge-check/art-connection.png"))png.Save(f);
    }
}
internal static class ArtTestHost {
    [STAThread] static void Main(string[] args){
        DouyinAssistant.Install();
        Ui.Scale=1;
        Run(int.Parse(args[0]));
    }
    static void Run(int port){
        Console.OutputEncoding=new UTF8Encoding(false);
        var opt=new Options();
        opt.Profiles.Add(new Profile{Name="Test",Base="http://127.0.0.1:1",Model="offline"});
        opt.Normalize();
        bool touched=false;
        var panel=new Settings(opt,delegate{touched=true;},delegate{},delegate{},"",Settings.ArtApiPage);
        panel.CheckArtPanel(port);
        if(touched)throw new Exception("chat profile written");
        panel.Close();
        using(var worker=new StudioWorker(opt)){
            worker.Start();
            Console.WriteLine(StudioWorker.Json().Serialize(new{home=StudioFiles.TestHome,session=worker.Session,origin=worker.Origin}));
            Console.ReadLine();
        }
    }
}
}
#endif
