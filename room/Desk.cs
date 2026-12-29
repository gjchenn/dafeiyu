using System;
using System.Drawing;
using System.Windows.Forms;
using System.Runtime.InteropServices;
using System.ComponentModel;

internal sealed class DesktopLayer {
    const int Style=-16,Extended=-20;
    const int Child=0x40000000, Popup=unchecked((int)0x80000000);
    const int Tool=0x80,NoActivate=0x08000000,Layered=0x80000,RedirectionOff=0x200000;
    const uint NoFocus=0x10,Frame=0x20,Visible=0x40;
    delegate bool Visit(IntPtr handle,IntPtr data);
    [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern IntPtr FindWindow(string cls,string title);
    [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern IntPtr FindWindowEx(IntPtr parent,IntPtr after,string cls,string title);
    [DllImport("user32.dll")] static extern bool EnumWindows(Visit visitor,IntPtr data);
    [DllImport("user32.dll")] static extern IntPtr GetParent(IntPtr h);
    [DllImport("user32.dll")] static extern bool IsWindow(IntPtr h);
    [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr h);
    [DllImport("user32.dll")] static extern int GetWindowLong(IntPtr h,int index);
    [DllImport("user32.dll",SetLastError=true)] static extern int SetWindowLong(IntPtr h,int index,int value);
    [DllImport("user32.dll",SetLastError=true)] static extern IntPtr SetParent(IntPtr h,IntPtr host);
    [DllImport("user32.dll",SetLastError=true)] static extern bool SetWindowPos(IntPtr h,IntPtr after,int x,int y,int w,int height,uint flags);
    [DllImport("user32.dll")] static extern bool SetLayeredWindowAttributes(IntPtr h,uint key,byte alpha,uint flags);
    [DllImport("user32.dll")] static extern bool ScreenToClient(IntPtr h,ref Point p);
    [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr h,out Rectangle r);
    [DllImport("user32.dll")] static extern IntPtr SendMessageTimeout(IntPtr h,uint msg,IntPtr w,IntPtr l,uint flags,uint ms,out IntPtr result);
    [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr h,out uint pid);
    [DllImport("user32.dll")] static extern IntPtr GetWindow(IntPtr h,uint command);
    [DllImport("user32.dll")] static extern IntPtr GetShellWindow();
    [DllImport("user32.dll")] internal static extern IntPtr GetForegroundWindow();
    static bool SameProcess(IntPtr a,IntPtr b){
        uint pa,pb;GetWindowThreadProcessId(a,out pa);GetWindowThreadProcessId(b,out pb);return pa!=0&&pa==pb;
    }
    IntPtr hwnd,container,icons;
    int style,ex;
    Rectangle bounds;
    bool raised;
    public bool Active {get{return hwnd!=IntPtr.Zero;}}
    public bool Attached {get{return Active&&IsWindow(container)&&IsWindowVisible(hwnd)&&GetParent(hwnd)==container;}}
    internal static Rectangle Rect(IntPtr h){
        Rectangle r;GetWindowRect(h,out r);
        return Rectangle.FromLTRB(r.X,r.Y,r.Width,r.Height);
    }
    internal string Report(){
        return (raised?"raised":"legacy")+" valid="+Attached+" icons="+IsWindowVisible(icons)+" parent="+GetParent(hwnd)+" pos="+Rect(hwnd);
    }
    bool FindDesktop(){
        IntPtr shell=GetShellWindow();
        if(shell==IntPtr.Zero)return false;
        var pm=FindWindow("Progman",null);
        if(pm==IntPtr.Zero||!SameProcess(pm,shell))return false;
        icons=FindWindowEx(pm,IntPtr.Zero,"SHELLDLL_DefView",null);
        raised=(GetWindowLong(pm,Extended)&RedirectionOff)!=0 && icons!=IntPtr.Zero;
        if(raised){container=pm;return true;}
        for(int attempt=0;attempt<2;attempt++){
            container=IntPtr.Zero;
            EnumWindows(delegate(IntPtr top,IntPtr l){
                var view=FindWindowEx(top,IntPtr.Zero,"SHELLDLL_DefView",null);
                if(view!=IntPtr.Zero && SameProcess(top,pm)){
                    var worker=FindWindowEx(IntPtr.Zero,top,"WorkerW",null);
                    if(worker!=IntPtr.Zero && SameProcess(worker,pm) && IsWindowVisible(worker) &&
                        Rect(worker).Contains(Screen.PrimaryScreen.Bounds)){
                        container=worker;icons=view;return false;
                    }
                }
                return true;
            },IntPtr.Zero);
            if(container!=IntPtr.Zero)return true;
            if(attempt==0){
                IntPtr ret;
                SendMessageTimeout(pm,0x052C,new IntPtr(13),IntPtr.Zero,2,700,out ret);
                SendMessageTimeout(pm,0x052C,new IntPtr(13),new IntPtr(1),2,700,out ret);
            }
        }
        return false;
    }
    public bool Position(){
        if(!Active)return false;
        var r=Screen.PrimaryScreen.Bounds;
        var p=r.Location;if(!ScreenToClient(container,ref p))return false;
        return SetWindowPos(hwnd,raised?icons:IntPtr.Zero,p.X,p.Y,r.Width,r.Height,NoFocus|Frame|Visible)
            && Attached && Rect(hwnd)==r;
    }
    public bool Attach(Form form){
        if(Active)return Position();
        if(!FindDesktop())return false;
        form.WindowState=FormWindowState.Normal;
        hwnd=form.Handle;style=GetWindowLong(hwnd,Style);ex=GetWindowLong(hwnd,Extended);
        bounds=Rect(hwnd);
        SetWindowLong(hwnd,Style,(style & ~(Popup|0x00cf0000))|Child);
        SetWindowLong(hwnd,Extended,(ex & ~(0x40000|0x0301))|Tool|NoActivate|(raised?Layered:0));
        SetParent(hwnd,container);
        if(GetParent(hwnd)==container && (!raised||SetLayeredWindowAttributes(hwnd,0,255,2))&& Position())return true;
        Detach();return false;
    }
    public void Detach(){
        if(!Active)return;
        var h=hwnd;hwnd=IntPtr.Zero;
        if(!IsWindow(h))return;
        SetParent(h,IntPtr.Zero);SetWindowLong(h,Style,style);SetWindowLong(h,Extended,ex);
        SetWindowPos(h,IntPtr.Zero,bounds.Left,bounds.Top,bounds.Width,bounds.Height,NoFocus|Frame|Visible);
    }
}
