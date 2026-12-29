using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;

namespace WhaleCompanion {
// The 24-frame cycle is stationary in pet coordinates. The last six cels plant
// the feet. There is no decoder seek, scheduled turnaround or travel baked in.
internal sealed class Stride {
    public const int Cycle=24, Standing=29;
    const int Columns=6;
    readonly int w,h,top,left;
    readonly int[] pixels,row;
    readonly byte[] surface;
    public readonly Size Size;
    public bool Right {get;private set;}
    public int Frame {get;private set;}
    public bool Stopped {get;private set;}
    double phase,distance,reverse,lastMotion;
    int settling;
    bool fresh;

    public Stride(Size size){
        Size=size;w=(int)Math.Round(size.Width*.6);h=size.Height;
        top=0;left=(size.Width-w)/2;
        surface=new byte[size.Width*size.Height*4];
        row=new int[w];pixels=new int[Columns*w*5*h];
        LoadFish();Stopped=true;Frame=Standing;
    }
    // Use only the existing side-on steps and stand from the installed WebM.
    // Decode once per display size. Changing direction never starts a process.
    void LoadFish(){
        string file=System.IO.Path.Combine(Library.Root,"原地左转奔跑.webm");
        var info=Extras.Start(file,"","-vf \"select='between(n,54,77)+between(n,153,158)',setpts=N/(24*TB),"+
            "crop=384:360:128:0,scale="+w+":"+h+":flags=bilinear,format=bgra,tile=6x5\" -frames:v 1");
        var raw=new byte[pixels.Length*4];
        using(var process=System.Diagnostics.Process.Start(info))
        using(var timeout=new System.Threading.CancellationTokenSource(3000))
        using(timeout.Token.Register(delegate{try{if(!process.HasExited)process.Kill();}catch{}})){
            process.BeginErrorReadLine();
            var stream=process.StandardOutput.BaseStream;
            for(int pos=0;pos<raw.Length;){
                int count=stream.Read(raw,pos,raw.Length-pos);
                if(count<=0)throw new System.IO.InvalidDataException("未能读取小跑动作。");
                pos+=count;
            }
            process.WaitForExit();
            if(process.ExitCode!=0)throw new System.IO.InvalidDataException("小跑动作不可用。");
        }
        Movie.Premultiply(raw);
        Buffer.BlockCopy(raw,0,pixels,0,raw.Length);
    }
    public void Begin(double now){
        phase=0;distance=reverse=0;settling=0;Stopped=false;fresh=true;lastMotion=now;Frame=0;
    }
    public void Travel(int dx,int dy,double now){
        if(dx==0&&dy==0)return;
        if(Stopped||settling>0){phase=18;settling=0;Stopped=false;distance=0;}
        // Ignore small horizontal mouse jitter during a mostly vertical drag.
        reverse=Math.Max(0,reverse+(Right?-dx:dx));
        if((fresh&&Math.Abs(dx)>=Math.Abs(dy)*.3&&dx!=0)||reverse>=Math.Max(2,Size.Height*.023)){
            Right=dx>0;reverse=0;
        }
        fresh=false;
        double length=Math.Sqrt((double)dx*dx+(double)dy*dy);
        // A fast flick must not jump across a whole stride or keep walking after the pointer stops.
        distance=Math.Min(4,distance+length*Cycle/(Size.Height*.71));
        lastMotion=now;
    }
    public void Step(double now){
        if(Stopped)return;
        if(now-lastMotion>105){
            distance=0;
            Frame=Cycle+settling++;
            if(Frame>=Standing){Frame=Standing;Stopped=true;}
            return;
        }
        double taken=Math.Min(distance,2.0);
        phase=(phase+taken)%Cycle;distance-=taken;
        Frame=(int)phase;
    }
    public byte[] Draw(){
        int origin=(Frame/Columns)*h*Columns*w+(Frame%Columns)*w;
        for(int y=0;y<h;y++){
            int src=origin+y*w*Columns,dst=((top+y)*Size.Width+left)*4;
            if(Right){
                for(int x=0;x<w;x++)row[w-1-x]=pixels[src+x];
                Buffer.BlockCopy(row,0,surface,dst,w*4);
            }else Buffer.BlockCopy(pixels,src*4,surface,dst,w*4);
        }
        return surface;
    }
}
}
