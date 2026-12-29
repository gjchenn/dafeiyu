using System;
using System.Drawing;
using System.Windows.Forms;
using System.Runtime.InteropServices;
namespace WhaleCompanion {
internal static class Docking {
    // Bounds of the opaque part of an entire idle loop on the original 640 x 360 canvas.
    const bool DefaultCat=false;
    public static bool IsCat(Options o){
        return DefaultCat;
    }
    public static Point Home(Rectangle area,Size frame,bool cat=DefaultCat){
        int right=cat?447:436,bottom=cat?334:330;
        int x=area.Right-Ui.P(18)-(int)Math.Ceiling(frame.Width*right/640.0);
        int y=area.Bottom-Ui.P(14)-(int)Math.Ceiling(frame.Height*bottom/360.0);
        return new Point(Math.Max(area.Left-frame.Width/4,x),Math.Max(area.Top,y));
    }
    public static Point Limit(Point point,Size size,Rectangle area,bool cat=DefaultCat){
        area.Inflate(size.Width*29/100,0);
        area.Height+=(int)(size.Height*(cat?26:30)/360.0);
        return Desktop.Clamp(point,size,area);
    }
    public static Screen Monitor(string name){
        foreach(var screen in Screen.AllScreens)
            if(String.Equals(name,screen.DeviceName,StringComparison.OrdinalIgnoreCase))return screen;
        return Screen.PrimaryScreen;
    }
    static readonly IntPtr Topmost=new IntPtr(-1);
    [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr hwnd,out uint pid);
    [DllImport("user32.dll")] static extern IntPtr GetWindow(IntPtr hwnd,uint cmd);
    [DllImport("user32.dll")] static extern IntPtr WindowFromPoint(Point point);
    [DllImport("user32.dll")] static extern IntPtr GetAncestor(IntPtr hwnd,uint flags);
    [DllImport("user32.dll")] static extern int GetWindowLong(IntPtr hwnd,int index);
    [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr hwnd,IntPtr after,int x,int y,int w,int h,uint flags);
    [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr hwnd,out NativeRect zone);
    [StructLayout(LayoutKind.Sequential)] struct NativeRect{public int left,top,right,bottom;}
    static readonly uint self=(uint)System.Diagnostics.Process.GetCurrentProcess().Id;
    static IntPtr previous,previousOverlay;
    public static void Raise(Floating layer){
        if(layer==null || !layer.OnDesktop)return;
        // Keep coordinates, owner order and current keyboard focus unchanged.
        SetWindowPos(layer.Handle,Topmost,0,0,0,0,0x0010|0x0001|0x0002|0x0200);
    }
    static bool Lost(Floating layer){
        return layer.OnDesktop && (GetWindowLong(layer.Handle,-20)&8)==0;
    }
    static bool CoveredByForeground(Floating layer,IntPtr fg){
        if(!layer.OnDesktop||fg==IntPtr.Zero)return false;
        NativeRect r;
        if(!GetWindowRect(fg,out r)||!layer.Bounds.IntersectsWith(Rectangle.FromLTRB(r.left,r.top,r.right,r.bottom)))return false;
        IntPtr at=layer.Handle;
        for(int i=0;i<64;i++){
            at=GetWindow(at,3);
            if(at==IntPtr.Zero)return false;
            if(at==fg)return true;
        }
        return false;
    }
    public static void KeepVisible(Pet pet,Speech bubble){
        if(!pet.OnDesktop)return;
        IntPtr fg=GetForegroundWindow();
        uint pid;GetWindowThreadProcessId(fg,out pid);
        bool changed=fg!=previous;previous=fg;
        if(pid==self)return;
        // A floating panel can appear over the pet without taking focus. Promote
        // once per new occluder so two pinned windows don't constantly compete.
        var center=new Point(pet.Left+pet.Width/2,pet.Top+pet.Height/2);
        IntPtr overlay=GetAncestor(WindowFromPoint(center),2);
        bool obscured=false;
        if(overlay!=IntPtr.Zero && overlay!=previousOverlay && overlay!=fg && overlay!=pet.Handle){
            uint owner;GetWindowThreadProcessId(overlay,out owner);
            obscured=owner!=self && CoveredByForeground(pet,overlay);
        }
        previousOverlay=overlay;
        if(changed||obscured||Lost(pet)||Lost(bubble)||CoveredByForeground(pet,fg)||CoveredByForeground(bubble,fg)){
            Raise(pet);Raise(bubble);
        }
    }
}
internal sealed partial class Pet {
    Rectangle lastWork;
    Point edgeInset;
    // Measure only the strips that would overrun the work area. Move the
    // whole window, keeping all source frames and click targets intact.
    internal static Point RequiredInset(byte[] pixels,Size size,Point home,Rectangle work){
        int width=size.Width,height=size.Height;
        int limitX=Math.Max(0,work.Right-home.X),limitY=Math.Max(0,work.Bottom-home.Y);
        int right=limitX,bottom=limitY;
        if(limitX>=width && limitY>=height)return Point.Empty;
        for(int y=0;y<height;y++){
            int min=y>=limitY?0:right;
            for(int x=width-1;x>=min;x--){
                if(pixels[(y*width+x)*4+3]<32)continue;
                right=Math.Max(right,x+1);
                bottom=Math.Max(bottom,y+1);
                break;
            }
        }
        return new Point(right-limitX,bottom-limitY);
    }
    void FitDockedFrame(byte[] pixels){
        if(o.Placed || pressed || moving || lastWork.IsEmpty)return;
        var home=Docking.Home(lastWork,Size,Docking.IsCat(o));
        if(movie.Name==o.Idle && edgeInset.IsEmpty)return;
        var need=RequiredInset(pixels,Size,home,lastWork);
        int step=Math.Max(2,Width/62);
        Point next=new Point(Math.Max(need.X,edgeInset.X-step),Math.Max(need.Y,edgeInset.Y-step));
        if(next==edgeInset)return;
        edgeInset=next;
        Location=new Point(home.X-next.X,home.Y-next.Y);
        if(Moved!=null)Moved();
    }
    internal void ReturnHome(){
        var monitor=Screen.FromRectangle(Head);
        o.HomeDisplay=monitor.DeviceName;o.Placed=false;
        Adjust(true);Command(o.Idle);Docking.Raise(this);
    }
    internal void CheckWorkArea(){
        if(moving||pressed)return;
        var monitor=o.Placed?Screen.FromRectangle(Head):Docking.Monitor(o.HomeDisplay);
        var area=monitor.WorkingArea;
        if(!area.IntersectsWith(Head)){
            o.Placed=false;o.HomeDisplay=monitor.DeviceName;Adjust(true);o.Save();return;
        }
        var basePoint=new Point(Left+edgeInset.X,Top+edgeInset.Y);
        if(lastWork!=area||(!o.Placed && basePoint!=Docking.Home(area,Size,Docking.IsCat(o)))){
            Adjust(false);
        }
    }
}
}
