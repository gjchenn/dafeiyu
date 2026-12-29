using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Windows.Forms;
using System.Collections.Generic;
using System.Linq;
using System.Diagnostics;
namespace WhaleCompanion {
internal sealed class Caption {
    public readonly int FontPx, Theme;
    public readonly Size Extent;
    public readonly string[] Rows;
    public const int Pad=16;
    static Font Face(int px){
        var f=new Font("MiSans",px,FontStyle.Regular,GraphicsUnit.Pixel);
        if(f.Name.IndexOf("MiSans",StringComparison.OrdinalIgnoreCase)>=0)return f;
        f.Dispose();return new Font("Microsoft YaHei UI",px,FontStyle.Regular,GraphicsUnit.Pixel);
    }
    // Minimise the widest line and avoid stranded punctuation or one-character last lines.
    public static string[] Split(string s,int limit) {
        if(s.Length<=limit)return new[]{s};
        int count=(s.Length+limit-1)/limit;
        var rows=new List<string>();
        while(count>1){
            int middle=(int)Math.Ceiling((double)s.Length/count),cut=middle;double cost=10000;
            for(int i=Math.Max(2,Math.Max(middle-4,s.Length-(count-1)*limit));i<=Math.Min(limit,s.Length-2);i++){
                double x=Math.Abs(i-middle);
                if("。！？；，、）】」』…：！,.?!~～".Contains(s[i]))x+=100;
                if("（【「『".Contains(s[i-1]))x+=70;
                if("，。！？；、：?!, ".Contains(s[i-1]))x-=3.4;
                if(s[i]<128 && s[i-1]<128 && char.IsLetterOrDigit(s[i]) && char.IsLetterOrDigit(s[i-1]))x+=10;
                if(x<cost){cost=x;cut=i;}
            }
            rows.Add(s.Substring(0,cut).Trim());s=s.Substring(cut).Trim();count--;
        }
        rows.Add(s);return rows.ToArray();
    }
    public Caption(string text,Options o,float scale) {
        Theme=o.Theme;FontPx=(int)Math.Round(o.FontSize*scale);
        Rows=Split(text,Math.Min(16,Math.Max(12,245/o.FontSize)));
        using(var bitmap=new Bitmap(1,1))using(var g=Graphics.FromImage(bitmap))using(var font=Face(FontPx)){
            g.TextRenderingHint=TextRenderingHint.AntiAliasGridFit;
            int widest=(int)Math.Ceiling(Rows.Max(s=>g.MeasureString(s,font,1000,StringFormat.GenericTypographic).Width));
            Extent=new Size(Math.Max(FontPx*5,widest)+4*FontPx,(int)Math.Ceiling(FontPx*(3.7+1.53*Rows.Length)));
        }
    }
    public Bitmap Draw(bool above,int tip) {
        int w=Extent.Width,h=Extent.Height;float f=FontPx;
        var bitmap=new Bitmap(w,h,PixelFormat.Format32bppPArgb);
        using(var g=Graphics.FromImage(bitmap)){
            g.SmoothingMode=SmoothingMode.AntiAlias;g.TextRenderingHint=TextRenderingHint.AntiAliasGridFit;
            float x=f, y=(above?.72f:1.36f)*f, b=h-(above?1.58f:.94f)*f,right=w-x;
            float r=Math.Min(f*1.16f,(b-y)/2),d=2*r;
            float center=Math.Max(x+r+f*.6f,Math.Min(right-r-f*.6f,tip));
            using(var p=new GraphicsPath()){
                p.AddArc(x,y,d,d,180,90);
                if(!above)Tail(p,center,y,-1,f);
                p.AddArc(right-d,y,d,d,270,90);p.AddArc(right-d,b-d,d,d,0,90);
                if(above)Tail(p,center,b,1,f);
                p.AddArc(x,b-d,d,d,90,90);p.CloseFigure();
                var high=new[]{Color.FromArgb(249,255,255,255),Color.FromArgb(250,236,252,255),Color.FromArgb(245,41,61,94)}[Theme];
                var low=new[]{Color.FromArgb(244,254,254,255),Color.FromArgb(248,213,239,255),Color.FromArgb(246,24,39,69)}[Theme];
                var ink=new[]{Color.FromArgb(39,49,63),Color.FromArgb(18,68,102),Color.FromArgb(241,248,255)}[Theme];
                g.TranslateTransform(0,f*.22f);
                for(int i=12;i>=1;i--){
                    using(var pn=new Pen(Color.FromArgb((int)(1+6*Math.Pow(1-i/13.0,2)),10,31,60),i*f*.115f)){pn.LineJoin=LineJoin.Round;g.DrawPath(pn,p);}
                }
                g.ResetTransform();
                using(var fill=new LinearGradientBrush(new PointF(0,0),new PointF(0,h),high,low))
                using(var edge=new Pen(Color.FromArgb(Theme==2?50:155,255,255,255),Math.Max(.8f,f*.06f))){
                    g.FillPath(fill,p);g.DrawPath(edge,p);
                }
                using(var brush=new SolidBrush(ink))using(var font=Face(FontPx))
                using(var fmt=new StringFormat(StringFormat.GenericTypographic){Alignment=StringAlignment.Center,LineAlignment=StringAlignment.Center,FormatFlags=StringFormatFlags.NoWrap}){
                    for(int i=0;i<Rows.Length;i++){
                        float middle=(y+b)/2+(i-(Rows.Length-1)/2f)*f*1.53f-f*.025f;
                        g.DrawString(Rows[i],font,brush,new PointF(w/2f,middle),fmt);
                    }
                }
            }
        }return bitmap;
    }
    static void Tail(GraphicsPath p,float x,float y,float sign,float f){
        float a=f*sign;
        p.AddBezier(x+.75f*a,y,x+.32f*a,y,x+.18f*a,y+.59f*a,x,y+.59f*a);
        p.AddBezier(x,y+.59f*a,x-.18f*a,y+.59f*a,x-.32f*a,y,x-.75f*a,y);
    }
}
internal sealed class Speech:Floating {
    readonly Pet pet;readonly Options o;
    readonly Timer pulse=new Timer{Interval=24};
    readonly Stopwatch life=new Stopwatch();
    Caption text;bool up;int tip=-1;byte[] buf;int closing;
    public Speech(Pet owner,Options options) {
        pet=owner;o=options;Text="桌宠碎碎念";
        pulse.Tick+=delegate{
            double ms=life.Elapsed.TotalMilliseconds;
            double v=Math.Min(1,Math.Min(ms/185.0,(closing-ms)/240.0));
            if(ms>=closing){Dismiss();return;}
            byte alpha=(byte)(255*(1-Math.Pow(1-v,2)));
            if(alpha!=OpacityByte && buf!=null){OpacityByte=alpha;Push(buf);}
            if(ms>210 && ms<closing-310)pulse.Interval=Math.Max(15,(int)(closing-265-ms));else pulse.Interval=22;
        };
        MouseClick+=delegate(object sender,MouseEventArgs e){if(e.Button==MouseButtons.Left){closing=(int)life.ElapsedMilliseconds+145;pulse.Interval=16;}};
    }
    public void Present(Line next,Options sample=null) {
        if(!pet.Visible)return;
        text=new Caption(next.Text,sample??o,Ui.Scale);Size=text.Extent;
        tip=-1;OpacityByte=12;Position();if(!Visible)Show();
        Docking.Raise(pet);Docking.Raise(this);
        closing=(sample??o).Hold*1000;life.Restart();pulse.Interval=20;pulse.Start();
    }
    public void Dismiss(){pulse.Stop();life.Stop();Hide();buf=null;}
    public void Follow(){if(Visible)Position();}
    public static Point GetPlacement(Rectangle target,Rectangle area,Size size,out bool above,out int arrow) {
        int center=target.Left+target.Width/2;
        above=target.Top-size.Height+Ui.P(11)>=area.Top;
        int y=above?target.Top-size.Height+Ui.P(11):target.Bottom-Ui.P(11);
        Point pos=Desktop.Clamp(new Point(center-size.Width/2,y),size,area);
        arrow=Math.Max(Ui.P(29),Math.Min(size.Width-Ui.P(29),center-pos.X));
        return pos;
    }
    void Position(){
        int current;bool above;Location=GetPlacement(pet.Head,Screen.FromRectangle(pet.Bounds).WorkingArea,Size,out above,out current);
        if(tip==current && up==above)return;
        tip=current;up=above;
        using(var image=text.Draw(up,tip))buf=Ui.Pixels(image);
        Push(buf);
    }
    protected override void Dispose(bool disposing){if(disposing)pulse.Dispose();base.Dispose(disposing);}
}
}
