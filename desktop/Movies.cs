using System;
using System.IO;
using System.Drawing;
using System.Linq;
using System.Collections.Generic;
using System.Collections.Concurrent;
using System.Diagnostics;
using System.Threading;
namespace WhaleCompanion {
internal static class Library {
    public const string Rest="待机呼吸休闲";
    public const string Hello="点击回应-元气挥手", Think="工作状态-思考冒泡",
        Drop="原地重力下蹲压缩", Listen="被鼠标拖拽悬空反馈";
    public static string Root{get{return Portable.Root;}}
    public static string Decoder{get{return Path.Combine(Root,"ffmpeg.exe");}}
    public static string FileOf(string key){return Path.Combine(Root,key+".webm");}
    static string[] ReadActions(){
        using(var s=typeof(Library).Assembly.GetManifestResourceStream("actions.txt"))
        using(var rd=new StreamReader(s,System.Text.Encoding.UTF8))
            return rd.ReadToEnd().Split(new[]{'\n','\r'},StringSplitOptions.RemoveEmptyEntries);
    }
    public static readonly string[] Actions=ReadActions();
    public static bool Has(string key){return Actions.Contains(key);}
    public static readonly string[] Groups={"全部","日常","玩耍","美食","互动","工作","节日","其他","我的动作"};
    public static bool Installed{get{return File.Exists(Decoder)&&Actions.Length==115&&Actions.All(key=>File.Exists(FileOf(key)));}}
    static readonly Random Rng=new Random();
    static bool Has(string s,string words){return words.Split('|').Any(t=>s.Contains(t));}
    public static int Group(string s){
        if(Extras.Find(s)!=null)return 8;
        if(Has(s,"余额-|碰撞|睡觉-"))return 7;
        if(Has(s,"工作状态|代码|记录|思考"))return 5;
        if(Has(s,"节|雪人|圣诞|中秋|南瓜|茱萸|红包|灯|乞巧|写福|舞狮|烟花|重阳|粽子|年糕|腊八|元宵"))return 6;
        if(Has(s,"吃|火锅|饭|零食"))return 3;
        if(Has(s,"点击|碎碎念|拖拽|互动|生气|吓一跳|开心小跑|奔跑|压缩|急躁跑|挥手|抓碎"))return 4;
        if(Has(s,"待机|东张|漂浮|刷牙|瞌睡|小憩|礼仪|伸懒腰|哈欠|照镜|哼歌|摇扇|走路|旋转|尾巴|落叶|换装|吐泡泡|撸猫"))return 1;
        return 2;
    }
    static string last="";
    public static string Pick(string prefix){
        var names=Actions.Where(s=>s.StartsWith(prefix,StringComparison.Ordinal)&&s!=last).ToArray();
        if(names.Length==0)return Rest;
        return last=names[Rng.Next(names.Length)];
    }
    public static string RandomMotion(){
        var source=Actions.Where(s=>s!=Rest && Group(s)<=3);
        var choices=source.Concat(Extras.All.Where(x=>x.Auto).Select(x=>x.Name)).Where(s=>s!=last).ToArray();
        return last=choices.Length>0?choices[Rng.Next(choices.Length)]:Rest;
    }
}
// Read existing transparent VP9 clips directly. Only a few decoded frames stay in memory.
internal sealed class Movie:IDisposable {
    readonly ConcurrentQueue<byte[]> recycled=new ConcurrentQueue<byte[]>();
    readonly BlockingCollection<byte[]> queue=new BlockingCollection<byte[]>(4);
    readonly CancellationTokenSource stop=new CancellationTokenSource();
    readonly int length;
    readonly string file;readonly bool custom,loop;
    public const int DragRate=30,StandardRate=24;
    public readonly int Rate;
    public readonly string Name;
    public bool Failed;
    public bool Finished{get{return queue.IsCompleted;}}
    public Movie(string name,Size size,string previewFile=null,bool repeat=false){
        var entry=Extras.Find(name);
        bool builtin=Library.Has(name);
        Rate=StandardRate;
        if(previewFile==null && entry==null && !builtin)throw new ArgumentException("找不到这个动作");
        loop=repeat && builtin;
        custom=previewFile!=null||entry!=null;
        file=previewFile??(builtin?Library.FileOf(name):Extras.PathOf(entry));
        Name=name;length=checked(size.Width*size.Height*4);
        var worker=new Thread(()=>Decode(size)){IsBackground=true,Name="WebM playback"};worker.Start();
    }
    internal static void Premultiply(byte[] frame){
        for(int i=0;i<frame.Length;i+=4){
            int alpha=frame[i+3];
            if(alpha==255)continue;
            if(alpha==0){frame[i]=frame[i+1]=frame[i+2]=0;continue;}
            frame[i]=(byte)((frame[i]*alpha+127)/255);
            frame[i+1]=(byte)((frame[i+1]*alpha+127)/255);
            frame[i+2]=(byte)((frame[i+2]*alpha+127)/255);
        }
    }
    void Decode(Size size){
        try{
            string fit=custom?":force_original_aspect_ratio=decrease:flags=bilinear,format=bgra,pad="+size.Width+":"+size.Height+":(ow-iw)/2:(oh-ih)/2:color=black@0":":flags=bilinear,format=bgra";
            var info=Extras.Start(file,loop?"-stream_loop -1 ":"","-vf fps="+Rate+",scale="+size.Width+":"+size.Height+fit);
            using(var process=Process.Start(info)){
                try{
                    process.BeginErrorReadLine();
                    var stream=process.StandardOutput.BaseStream;
                    while(!stop.IsCancellationRequested){
                        byte[] frame;
                        if(!recycled.TryDequeue(out frame))frame=new byte[length];
                        int read=0;
                        while(read<length) {
                            int n=stream.Read(frame,read,length-read);
                            if(n==0){if(read!=0||!process.WaitForExit(400)||process.ExitCode!=0)Failed=true;return;}
                            read+=n;
                        }
                        Premultiply(frame);
                        queue.Add(frame,stop.Token);
                    }
                }finally{try{if(!process.HasExited)process.Kill();process.WaitForExit(1500);}catch{}}
            }
        }catch(OperationCanceledException){}catch{Failed=true;}
        finally{queue.CompleteAdding();}
    }
    public bool Next(out byte[] frame){return queue.TryTake(out frame);}
    public void Return(byte[] frame){recycled.Enqueue(frame);}
    public void Dispose(){stop.Cancel();}
}
}
