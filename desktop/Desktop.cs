using System;
using System.Diagnostics;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace WhaleCompanion {
internal static class Desktop {

    [StructLayout(LayoutKind.Sequential)] struct Input { public uint size, last; }
    [DllImport("user32.dll")] static extern bool GetLastInputInfo(ref Input data);
    [DllImport("user32.dll")] static extern IntPtr OpenInputDesktop(int flags,bool inherit,int access);
    [DllImport("user32.dll")] static extern bool CloseDesktop(IntPtr h);
    [DllImport("user32.dll")] internal static extern bool SetProcessDPIAware();
    [DllImport("user32.dll")] internal static extern bool DestroyIcon(IntPtr h);
    public static uint Idle() {
        Input x=new Input {size=8};
        return GetLastInputInfo(ref x) ? (unchecked((uint)Environment.TickCount-x.last))/1000 : uint.MaxValue;
    }
    public static bool Unlocked() {
        IntPtr desk=OpenInputDesktop(0,false,1);
        if(desk==IntPtr.Zero)return false;
        CloseDesktop(desk);return true;
    }
    public static Point Clamp(Point pt,Size sz,Rectangle area){
        return new Point(Math.Max(area.Left,Math.Min(area.Right-sz.Width,pt.X)),
                         Math.Max(area.Top,Math.Min(area.Bottom-sz.Height,pt.Y)));
    }
}
internal static class Ui {
    public static byte[] Pixels(Bitmap bmp) {
        var d=bmp.LockBits(new Rectangle(Point.Empty,bmp.Size),ImageLockMode.ReadOnly,PixelFormat.Format32bppPArgb);
        try {var bytes=new byte[d.Stride*bmp.Height];Marshal.Copy(d.Scan0,bytes,0,bytes.Length);return bytes;}
        finally {bmp.UnlockBits(d);}
    }
    public static float Scale=1;
    public static int P(int v){return (int)Math.Round(v*Scale);}
    public static Color Navy=Color.FromArgb(16,47,77), Blue=Color.FromArgb(17,99,176),
        Muted=Color.FromArgb(70,102,126), Ice=Color.FromArgb(239,247,252);
    public static Font Font(int px,bool bold=false){return new Font("Microsoft YaHei UI",P(px),bold?FontStyle.Bold:FontStyle.Regular,GraphicsUnit.Pixel);}
    public static GraphicsPath Rounded(Rectangle b,int r) {
        GraphicsPath path=new GraphicsPath(); int d=r*2;
        path.AddArc(b.Left,b.Top,d,d,180,90);path.AddArc(b.Right-d,b.Top,d,d,270,90);
        path.AddArc(b.Right-d,b.Bottom-d,d,d,0,90);path.AddArc(b.Left,b.Bottom-d,d,d,90,90);
        path.CloseFigure();return path;
    }
    public static Bitmap Whale(int side) {
        Bitmap b=new Bitmap(side,side);
        using(Graphics g=Graphics.FromImage(b))using(Brush ocean=new SolidBrush(Blue)) {
            g.SmoothingMode=SmoothingMode.AntiAlias;g.ScaleTransform(side/64f,side/64f);
            g.FillEllipse(ocean,1,1,62,62);
            using(var p=new GraphicsPath()) {
                p.AddBezier(10,37,10,19,32,17,39,30);p.AddBezier(39,30,44,39,47,35,47,31);
                p.AddBezier(47,31,42,31,39,24,42,21);p.AddBezier(42,21,46,21,49,23,50,26);
                p.AddBezier(50,26,53,23,56,24,58,25);p.AddBezier(58,25,57,29,55,32,51,33);
                p.AddBezier(51,33,49,54,12,54,10,37);p.CloseFigure();g.FillPath(Brushes.White,p);
            }
            g.FillEllipse(ocean,18,32,5,5);g.FillEllipse(Brushes.PaleTurquoise,22,13,6,6);
            g.FillEllipse(Brushes.PaleTurquoise,30,8,4,4);
        }return b;
    }
    public static Icon FishIcon(){
        using(Bitmap b=Whale(64)) {
            IntPtr h=b.GetHicon();
            try{using(Icon temp=Icon.FromHandle(h))return (Icon)temp.Clone();}finally{Desktop.DestroyIcon(h);}
        }
    }
}
}
