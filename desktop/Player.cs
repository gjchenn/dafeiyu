using System;
using System.ComponentModel;
using System.Linq;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace WhaleCompanion {
internal class Floating : Form {
    [StructLayout(LayoutKind.Sequential)]
    struct Header {public int size,w,h;public short planes,bits;public int compression,imageSize,x,y,colors,important;}
    [StructLayout(LayoutKind.Sequential,Pack=1)]
    struct Blend {public byte op,flags,alpha,format;}
    [DllImport("gdi32.dll")] static extern IntPtr CreateCompatibleDC(IntPtr h);
    [DllImport("gdi32.dll")] static extern bool DeleteDC(IntPtr h);
    [DllImport("gdi32.dll")] static extern IntPtr SelectObject(IntPtr h,IntPtr obj);
    [DllImport("gdi32.dll")] static extern bool DeleteObject(IntPtr obj);
    [DllImport("gdi32.dll")] static extern IntPtr CreateDIBSection(IntPtr h,ref Header hdr,uint usage,out IntPtr ptr,IntPtr section,uint offset);
    [DllImport("user32.dll",SetLastError=true)] static extern bool UpdateLayeredWindow(IntPtr h,IntPtr dest,
        ref Point location,ref Size extent,IntPtr source,ref Point origin,uint color,ref Blend blend,uint flags);
    [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr h);
    protected override bool ShowWithoutActivation {get{return true;}}
    protected override CreateParams CreateParams {get {var c=base.CreateParams;c.ExStyle|=0x08080080;return c;}}
    IntPtr dc, surface, backing, memory;
    Size extent;
    public bool OnDesktop {get{return IsHandleCreated && IsWindowVisible(Handle);}}
    public Floating() {
        AutoScaleMode=AutoScaleMode.None;ShowInTaskbar=false;FormBorderStyle=FormBorderStyle.None;
        StartPosition=FormStartPosition.Manual;TopMost=true;Cursor=Cursors.Hand;
        SetStyle(ControlStyles.UserPaint|ControlStyles.AllPaintingInWmPaint,true);
    }
    protected byte OpacityByte=255;
    public void Push(byte[] pixels){
        if(pixels.Length!=Width*Height*4)throw new ArgumentException("图层尺寸不匹配");
        if(dc==IntPtr.Zero || extent!=Size) {
            ReleaseLayer();extent=Size;dc=CreateCompatibleDC(IntPtr.Zero);
            Header h=new Header {size=40,w=Width,h=-Height,planes=1,bits=32};
            surface=CreateDIBSection(dc,ref h,0,out memory,IntPtr.Zero,0);
            if(surface==IntPtr.Zero || memory==IntPtr.Zero)throw new Win32Exception();
            backing=SelectObject(dc,surface);
        }
        Marshal.Copy(pixels,0,memory,pixels.Length);
        Point pos=Location,zero=Point.Empty;Blend b=new Blend{alpha=OpacityByte,format=1};
        if(!UpdateLayeredWindow(Handle,IntPtr.Zero,ref pos,ref extent,dc,ref zero,0,ref b,2))
            throw new Win32Exception(Marshal.GetLastWin32Error());
    }
    protected override void WndProc(ref Message m){
        if(m.Msg==0x0021){m.Result=new IntPtr(3);return;}
        base.WndProc(ref m);
    }
    void ReleaseLayer(){
        if(dc!=IntPtr.Zero){if(backing!=IntPtr.Zero)SelectObject(dc,backing);if(surface!=IntPtr.Zero)DeleteObject(surface);DeleteDC(dc);}
        dc=surface=backing=memory=IntPtr.Zero;
    }
    protected override void Dispose(bool disposing){ReleaseLayer();base.Dispose(disposing);}
}

internal sealed partial class Pet : Floating {
    readonly Options o;
    readonly FrameClock clock;
    bool pressed,moving,thinking,secondClick;
    readonly Timer tap=new Timer{Interval=SystemInformation.DoubleClickTime};
    Point tapAt;
    Point initial,anchor;
    Movie movie;
    Stride stride;
    bool Walking {get{return moving && stride!=null;}}
    public bool Dragging {get{return moving;}}
    double nextFrame;
    long randomDue,retryAt;
    int errors;
#if CHECKS
    internal Action<string,double> Presented;
    internal string CheckMode {get{return Walking?(stride.Right?"R":"L"):movie==null?"":movie.Name;}}
    internal void CheckBegin(){
        OpacityByte=0;
        if(!Visible)ShowPet();
        initial=Location=anchor=new Point(240,240);
        moving=false;pressed=true;
    }
    internal void CheckMove(int x,int y){MoveTo(new Point(anchor.X+x,anchor.Y+y));}
    internal void CheckRelease(){FinishDrag(false);}
#endif
    public event Action Asked, Moved, ChatRequested;
    public event Action<string> RandomAction;
    public Pet(Options options) {
        o=options;Text=o.Character+" · 桌面伙伴";
        clock=new FrameClock(this,Render);Adjust(true);
        tap.Tick+=delegate{tap.Stop();if(Visible && Asked!=null)Asked();};
        MouseDown+=delegate(object sender, MouseEventArgs e){
            var delta=SystemInformation.DoubleClickSize;
            secondClick=tap.Enabled && Math.Abs(Cursor.Position.X-tapAt.X)<=delta.Width &&
                Math.Abs(Cursor.Position.Y-tapAt.Y)<=delta.Height;
            tap.Stop();
            if(e.Button!=MouseButtons.Left)return;
            pressed=true;moving=false;Capture=true;anchor=Cursor.Position;initial=Location;
        };
        MouseMove+=delegate {
            if(!pressed)return;Point pt=Cursor.Position;
            MoveTo(pt);
        };
        MouseUp+=delegate(object sender,MouseEventArgs e){
            if(!pressed || e.Button!=MouseButtons.Left)return;
            if(moving){FinishDrag(true);return;}
            pressed=false;Capture=false;
            if(secondClick){if(ChatRequested!=null)ChatRequested();}
            else {tapAt=Cursor.Position;tap.Start();}
        };
        MouseCaptureChanged+=delegate{if(!Capture && pressed)FinishDrag(false);};
        VisibleChanged+=delegate{if(Visible)clock.Start();else {tap.Stop();pressed=moving=false;clock.Stop();StopMovie();}};
    }
    void MoveTo(Point pt){
        int dx=pt.X-anchor.X,dy=pt.Y-anchor.Y;
        if(!moving && Math.Abs(dx)+Math.Abs(dy)<Ui.P(5))return;
        bool first=!moving;
        Point previous=Location;
        Point target=Limit(new Point(initial.X+dx,initial.Y+dy),Size,Screen.FromPoint(pt).WorkingArea);
        moving=true;
        if(first){
            if(Walking){
                StopMovie();retryAt=0;nextFrame=0;stride.Begin(FrameClock.Now);
            }else Command(Drag);
        }
        Location=target;
        if(Walking){
            bool resume=stride.Stopped;
            stride.Travel(target.X-previous.X,target.Y-previous.Y,FrameClock.Now);
            if(first || (resume&&!stride.Stopped))RenderWalk();
        }
        if(Moved!=null)Moved();
    }
    void RenderWalk(){
        double now=FrameClock.Now;
        if(now+.25<nextFrame){clock.Arm(nextFrame);return;}
        stride.Step(now);Push(stride.Draw());
        if(!stride.Stopped){
            double step=1000.0/Movie.DragRate;
            nextFrame=(nextFrame==0||now-nextFrame>step*.66?now:nextFrame)+step;
            clock.Arm(nextFrame);
        }
    }
    void FinishDrag(bool save){
        bool wasMoving=moving,walked=Walking;
        moving=pressed=false;Capture=false;
        if(!wasMoving)return;
        if(save)SavePlace();
        randomDue=Now()+o.RandomSeconds*1000L;
        Command(thinking?Think:walked?o.Idle:Library.Drop);
    }
    public Rectangle Head {
        get {return new Rectangle(Left+Width/3,Top+Height*14/100,Width/3,Height*78/100);}
    }
    Point Limit(Point p,Size size,Rectangle area){
        return Docking.Limit(p,size,area);
    }
    void StopMovie(){if(movie!=null)movie.Dispose();movie=null;}
    string Drag {get{return Library.Listen;}}
    string Think {get{return Library.Think;}}
    public void Command(string name){
        if(!Visible||Walking)return;
        if(!Library.Has(name)&&Extras.Find(name)==null)name=o.Idle;
        if(name==o.Idle && movie!=null && movie.Name==name)return;
        StopMovie();movie=new Movie(name,Size,null,name==o.Idle);nextFrame=retryAt=0;clock.Arm(FrameClock.Now+3);
    }
    public void ShowPet(){
        if(!Visible)Show();
        Docking.Raise(this);
        Command(o.Idle);randomDue=Now()+o.RandomSeconds*1000L;
        Render();
    }
    static long Now(){return System.Diagnostics.Stopwatch.GetTimestamp()*1000L/System.Diagnostics.Stopwatch.Frequency;}
    void SavePlace() {o.X=Left;o.Y=Top;o.Placed=true;o.Save();}
    public void Adjust(bool reset){
        int w=Ui.P(o.PetSize);
        Size s=new Size((int)Math.Round(w*2.08),(int)Math.Round(w*1.17));
        Point p;
        if(!o.Placed){
            var display=Docking.Monitor(o.HomeDisplay);
            lastWork=display.WorkingArea;
            p=Docking.Home(lastWork,s);
        }else{
            p=reset?new Point(o.X,o.Y):new Point(Left+(Width-s.Width)/2,Bottom-s.Height);
            lastWork=Screen.FromRectangle(new Rectangle(p,s)).WorkingArea;
            p=Limit(p,s,lastWork);
        }
        if(Size!=s){StopMovie();retryAt=0;}
        if(!o.WalkOnDrag)stride=null;
        else if(stride==null||stride.Size!=s){
            stride=null;
            try{stride=new Stride(s);}
            catch(System.IO.InvalidDataException){}
            catch(System.IO.IOException){}
            catch(System.ComponentModel.Win32Exception){}
            if(Walking)stride.Begin(FrameClock.Now);
        }
        edgeInset=Point.Empty;Bounds=new Rectangle(p,s);
        randomDue=Now()+o.RandomSeconds*1000L;
        if(!reset && o.Placed)SavePlace();
        if(Visible)Render();
        if(Moved!=null)Moved();
    }
    public void Working(bool active){
        if(thinking==active)return;
        thinking=active;Command(active?Think:o.Idle);
    }
    void Render(){
        long time=Now();
        if(!Visible)return;
        if(Walking){RenderWalk();return;}
        if(time<retryAt){clock.Arm(retryAt);return;}
        if(movie==null)Command(o.Idle);
        if(o.RandomSeconds>0 && time>=randomDue && !moving && !thinking && movie.Name==o.Idle && !o.Muted(DateTime.Now.Hour)){
            randomDue=time+o.RandomSeconds*1000L;
            var randomAction=Library.RandomMotion();Command(randomAction);
            if(RandomAction!=null)RandomAction(randomAction);
        }
        double now=FrameClock.Now;
        if(now+.25<nextFrame){clock.Arm(nextFrame);return;}
        byte[] next;
        if(movie.Next(out next)){
            double step=1000.0/movie.Rate;
            // Preserve fractional deadlines. Rebase after a stall instead of bursting through the queue.
            nextFrame=(nextFrame==0 || now-nextFrame>step*.66?now:nextFrame)+step;
            FitDockedFrame(next);Push(next);movie.Return(next);errors=0;clock.Arm(nextFrame);
#if CHECKS
            if(Presented!=null)Presented(movie.Name,FrameClock.Now);
#endif
        } else if(movie.Finished) {
            bool failed=movie.Failed||movie.Name==o.Idle;
            StopMovie();
            if(failed){
                // Avoid relaunching a broken decoder on every timer tick.
                if(++errors<2){Command(o.Idle);return;}
                retryAt=time+15000;clock.Arm(retryAt);
                using(var frame=new Bitmap(Width,Height))
                using(var icon=Ui.Whale(Height*2/3)){
                    using(var g=Graphics.FromImage(frame))g.DrawImageUnscaled(icon,(Width-icon.Width)/2,(Height-icon.Height)/2);
                    Push(Ui.Pixels(frame));
                }
                return;
            }
            Command(moving?Drag:thinking?Think:o.Idle);
        }else clock.Arm(FrameClock.Now+5);
    }
    protected override void Dispose(bool disposing){if(disposing){tap.Dispose();clock.Dispose();StopMovie();}base.Dispose(disposing);}
}
}
