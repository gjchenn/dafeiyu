using System;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32.SafeHandles;

namespace WhaleCompanion {
// One deadline for one frame. Keep UI work on the owner thread and never
// change the PC's global timer resolution. Older Windows builds use WM_TIMER.
internal sealed class FrameClock:IDisposable {
    [DllImport("kernel32.dll",EntryPoint="CreateWaitableTimerExW",SetLastError=true)]
    static extern IntPtr CreateTimer(IntPtr security,IntPtr name,uint flags,uint access);
    [DllImport("kernel32.dll",SetLastError=true)]
    static extern bool SetWaitableTimer(SafeWaitHandle timer,ref long due,int period,IntPtr callback,IntPtr data,bool resume);
    [DllImport("kernel32.dll")]
    static extern bool CancelWaitableTimer(SafeWaitHandle timer);
    sealed class NativeTimer:WaitHandle {
        public NativeTimer(IntPtr handle){SafeWaitHandle=new SafeWaitHandle(handle,true);}
    }
    readonly Control owner;
    readonly Action render;
    readonly System.Windows.Forms.Timer fallback=new System.Windows.Forms.Timer {Interval=15};
    NativeTimer signal;
    RegisteredWaitHandle wait;
    volatile bool running,disposed;
    public FrameClock(Control window,Action draw){
        owner=window;render=draw;
        fallback.Tick+=delegate{if(running)render();};
        try{
            var handle=CreateTimer(IntPtr.Zero,IntPtr.Zero,2,0x100002);
            if(handle!=IntPtr.Zero){
                signal=new NativeTimer(handle);
                wait=ThreadPool.RegisterWaitForSingleObject(signal,Wake,null,Timeout.Infinite,false);
            }
        }catch(EntryPointNotFoundException){}
    }
    void Wake(object state,bool timeout){
        if(!running||disposed)return;
        try{owner.BeginInvoke((Action)delegate{if(running&&!disposed)render();});}
        catch(InvalidOperationException){}
    }
    public static double Now {get{return Stopwatch.GetTimestamp()*(1000.0/Stopwatch.Frequency);}}
    public void Arm(double when){
        if(!running||disposed||fallback.Enabled)return;
        long due=-(long)(Math.Max(.8,when-Now)*10000);
        if(signal==null||!SetWaitableTimer(signal.SafeWaitHandle,ref due,0,IntPtr.Zero,IntPtr.Zero,false))fallback.Start();
    }
    public void Start(){running=true;Arm(Now);}
    public void Stop(){
        if(disposed)return;
        running=false;fallback.Stop();
        if(signal!=null)CancelWaitableTimer(signal.SafeWaitHandle);
    }
    public void Dispose(){
        if(disposed)return;
        Stop();disposed=true;
        if(wait!=null)wait.Unregister(null);
        if(signal!=null)signal.Dispose();
        fallback.Dispose();
    }
}
}
