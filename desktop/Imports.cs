using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Web.Script.Serialization;
using System.Diagnostics;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace WhaleCompanion {
internal sealed class Extra {
    public string Name="",File="";
    public bool Auto;
}
internal static class Extras {
    public static string Folder=Data.PathFor("custom-actions");
    static string Index {get{return Path.Combine(Folder,"index.json");}}
    static List<Extra> rows;
    static bool invalid;
    static readonly string[] Extensions={".webm",".gif",".apng",".png"};
    public static bool Allowed(string path){return Extensions.Contains(Path.GetExtension(path).ToLowerInvariant());}
    public static void Reload(){
        invalid=false;rows=new List<Extra>();
        if(!File.Exists(Index))return;
        try{
            var items=new JavaScriptSerializer().Deserialize<List<Extra>>(File.ReadAllText(Index));
            foreach(var item in items){
                Guid guid;
                if(item==null || String.IsNullOrWhiteSpace(item.Name) || String.IsNullOrWhiteSpace(item.File) ||
                   item.File!=Path.GetFileName(item.File) || !Allowed(item.File) ||
                   !Guid.TryParseExact(Path.GetFileNameWithoutExtension(item.File),"N",out guid))continue;
                if(File.Exists(Path.Combine(Folder,item.File)))rows.Add(item);
            }
        }catch{invalid=true;}
    }
    internal static List<Extra> All{get{if(rows==null)Reload();return rows;}}
    public static Extra Find(string name){return All.FirstOrDefault(e=>e.Name==name);}
    public static string PathOf(Extra item){return Path.Combine(Folder,item.File);}
    static void Commit(List<Extra> next){
        if(invalid)throw new ArgumentException("动作索引无法读取，请先备份并检查 index.json。");
        Directory.CreateDirectory(Folder);
        var temp=Path.Combine(Folder,Guid.NewGuid().ToString("N")+".tmp");
        try{
            File.WriteAllText(temp,new JavaScriptSerializer().Serialize(next),new UTF8Encoding(false));
            if(File.Exists(Index))File.Replace(temp,Index,null);else File.Move(temp,Index);
            rows=next;
        }finally{if(File.Exists(temp))File.Delete(temp);}
    }
    public static void Remove(Extra item){Commit(All.Where(v=>v.File!=item.File).ToList());}
    public static Extra Save(string file,string title,bool random,Extra prior){
        string name=title.Trim();int number;
        if(name.Length==0||name.Length>30||name.Any(c=>Char.IsControl(c))||int.TryParse(name,out number))
            throw new ArgumentException("请填写 1 至 30 个字符的名称，不能全是数字。");
        if(Library.Actions.Contains(name,StringComparer.OrdinalIgnoreCase) || All.Any(x=>x!=prior&&String.Equals(x.Name,name,StringComparison.OrdinalIgnoreCase)))
            throw new ArgumentException("已有同名动作，请换一个名称。");
        if(!Allowed(file)||!File.Exists(file))throw new ArgumentException("请选择有效的动作文件。");
        var obj=new Extra{Name=name,File=prior==null?Guid.NewGuid().ToString("N")+Path.GetExtension(file).ToLowerInvariant():prior.File,Auto=random};
        var next=All.Where(r=>r!=prior).ToList();next.Insert(0,obj);
        Directory.CreateDirectory(Folder);
        if(prior==null)File.Copy(file,PathOf(obj),false);
        try{Commit(next);}
        catch{if(prior==null)File.Delete(PathOf(obj));throw;}
        return obj;
    }
    public static string Input(string path){
        switch(Path.GetExtension(path).ToLowerInvariant()){
            case ".webm":return "-f matroska -c:v libvpx-vp9";
            case ".gif":return "-f gif -ignore_loop 1";
            case ".apng":case ".png":return "-f apng -ignore_loop 1";
            default:throw new ArgumentException("支持 WebM、动态 GIF 或 APNG。");
        }
    }
    public static ProcessStartInfo Start(string path,string options,string output) {
        if(path.IndexOf('"')>=0 || !Path.IsPathRooted(path))throw new ArgumentException("请选择本机的动作文件。");
        return new ProcessStartInfo(Library.Decoder) {
            CreateNoWindow=true,UseShellExecute=false,RedirectStandardOutput=true,RedirectStandardError=true,
            WorkingDirectory=Path.GetDirectoryName(Library.Decoder),
            Arguments="-nostdin -hide_banner -loglevel error -xerror -protocol_whitelist file,pipe -threads 2 "+options+" "+Input(path)+
                " -i \""+path+"\" -an -sn -dn -threads 1 "+output+" -pix_fmt bgra -f rawvideo pipe:1"
        };
    }
    // Probe the unpadded pixels. The alpha of any letterbox must not count as transparency.
    public static int Inspect(string path,CancellationToken token) {
        if(!Allowed(path))throw new ArgumentException("请选择 VP9 WebM、动态 GIF 或 APNG 文件。");
        if(new FileInfo(path).Length>100L*1024*1024)throw new ArgumentException("请选择不超过 100 MB 的文件。");
        var info=Start(path,"","-vf fps=12,scale=128:72:flags=bilinear,format=bgra -frames:v 361");
        using(var proc=Process.Start(info))
        using(var timeout=CancellationTokenSource.CreateLinkedTokenSource(token)){
            timeout.CancelAfter(25000);
            using(timeout.Token.Register(delegate{try{if(!proc.HasExited)proc.Kill();}catch{}})){
                proc.BeginErrorReadLine();
                int frames=0;bool transparent=false,visible=false,different=false;
                var frame=new byte[128*72*4];byte[] first=null;
                Stream s=proc.StandardOutput.BaseStream;
                try{
                    while(true){
                        int pos=0;
                        while(pos<frame.Length){
                            int read=s.Read(frame,pos,frame.Length-pos);if(read==0)break;
                            pos+=read;
                        }
                        if(pos!=frame.Length)break;
                        frames++;
                        if(first==null)first=(byte[])frame.Clone();
                        else if(!different)different=!first.SequenceEqual(frame);
                        int empty=0,full=0;
                        for(int i=3;i<frame.Length;i+=4){if(frame[i]<30)empty++;if(frame[i]>80)full++;}
                        if(empty>48&&full>10)transparent=true;
                        if(full>10)visible=true;
                    }
                    proc.WaitForExit();token.ThrowIfCancellationRequested();
                    if(timeout.IsCancellationRequested)throw new ArgumentException("解码超时，请先缩短或缩小素材。");
                    if(proc.ExitCode!=0)throw new ArgumentException("解码失败。请检查文件是否完整，WebM 须使用 VP9 编码。");
                    if(frames>360)throw new ArgumentException("动作最长 30 秒，请先截短再导入。");
                    if(frames<2 || !different)throw new ArgumentException("没有检测到动画，请选择多帧文件。");
                    if(!visible || !transparent)throw new ArgumentException("没有可见的透明背景，请使用带 Alpha 通道的动画。");
                    return frames;
                }finally{try{if(!proc.HasExited)proc.Kill();}catch{}}
            }
        }
    }
}
}
