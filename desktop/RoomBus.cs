using System;
using System.Threading;
using System.IO;
using System.Linq;
using System.IO.MemoryMappedFiles;

internal static class RoomBus {
    // Fixed per-session signals. Never send dialogue, configuration or filenames.
    internal static readonly string[] Keys=new[]{"chat","idle","read","draw","window","desk","phone","sleep","empty","wallpaper","preview","pause","resume","exit"}
        .Concat(Enumerable.Range(0,115).Select(n=>"act"+n))
        .Concat(new[]{"writing","painting","finished","artwork"}).ToArray();
    internal static readonly string[] Names=ReadNames();
    static string[] ReadNames(){
        const string names="actions.txt";
        using(var f=new StreamReader(typeof(RoomBus).Assembly.GetManifestResourceStream(names)))
            return f.ReadToEnd().Split(new[]{'\n','\r'},StringSplitOptions.RemoveEmptyEntries);
    }
    internal static string Key(string verb){return @"Local\DshRoom_897BCFF0_v1_"+verb;}
    // One pending visual action per desktop. A generation prevents a late
    // model reply from undoing a more recent click (even in another process).
    const int Capacity=16;
    internal static MemoryMappedFile Listen(){
        var m=MemoryMappedFile.CreateOrOpen(Key("latest"),Capacity);
        using(var v=m.CreateViewAccessor()){
            v.Write(0,DateTime.UtcNow.Ticks);v.Write(8,-1);
        }
        return m;
    }
    static bool Visual(int n){return n>=0&&(n<=8||n>=14&&n<Keys.Length-2);}
    static bool Access(Action<MemoryMappedViewAccessor> action){
        try{
            using(var m=MemoryMappedFile.OpenExisting(Key("latest")))
            using(var view=m.CreateViewAccessor())
            using(var gate=new Mutex(false,Key("order"))){
                try{if(!gate.WaitOne(80))return false;}catch(AbandonedMutexException){}
                try{action(view);return true;}finally{gate.ReleaseMutex();}
            }
        }catch(IOException){}catch(UnauthorizedAccessException){}catch(WaitHandleCannotBeOpenedException){}
        return false;
    }
    internal static long Revision(){
        long result=0;Access(v=>result=v.ReadInt64(0));return result;
    }
    internal static void ManualPick(){
        Access(v=>{v.Write(0,v.ReadInt64(0)+1);v.Write(8,-1);});
    }
    internal static string Take(){
        int n=-1;
        Access(v=>{n=v.ReadInt32(8);v.Write(8,-1);});
        return Visual(n)?Keys[n]:null;
    }
    internal static bool Send(string verb,long expected=0){

        int n=Array.IndexOf(Keys,verb);
        if(n<0)return false;
        try{
            using(var h=EventWaitHandle.OpenExisting(Key(verb)))
            using(var wake=EventWaitHandle.OpenExisting(Key("inbox"))){
                if(Visual(n)){
                    bool accepted=false;
                    if(Access(v=>{
                        long revision=v.ReadInt64(0);
                        if(expected!=0&&expected!=revision)return;
                        if(n==0&&v.ReadInt32(8)>=0)return;
                        v.Write(0,revision+1);v.Write(8,n);accepted=wake.Set();
                    }))return accepted;
                    if(expected!=0)return false;
                }
                h.Set();return wake.Set();
            }
        }
        catch(WaitHandleCannotBeOpenedException){return false;}
        catch(UnauthorizedAccessException){return false;}
        catch(System.IO.IOException){return false;}
    }
}
