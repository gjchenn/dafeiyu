using System.Drawing;
using System.Windows.Media;
using System.Windows.Media.Imaging;
namespace WhaleCompanion {
internal static class PetIcon {
    static BitmapSource fish;
    public static BitmapSource For(){
        if(fish==null){
            using(var b=Ui.Whale(128)){
                fish=BitmapSource.Create(128,128,96,96,PixelFormats.Pbgra32,null,Ui.Pixels(b),512);
                fish.Freeze();
            }
        }
        return fish;
    }
    public static Icon Tray(){return Ui.FishIcon();}
}
}
