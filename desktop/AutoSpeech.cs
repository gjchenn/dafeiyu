using System;

namespace DesktopSpeech {
// Monotonic time. Only a displayed automatic line advances the regular cadence.
// Manual speech, chat and appearances must never rearm a full interval.
internal sealed class AutoSchedule {
    int minutes=-1;
    double next;
    public bool Greeting {get;private set;}
    public void Configure(int value,double now){
        if(minutes==value)return;
        Greeting=minutes<=0 && value>0;
        minutes=value;
        next=now+(Greeting?8000:minutes*60000.0);
    }
    public bool Due(double now){return minutes>0 && now>=next;}
    public void Displayed(double now){
        Greeting=false;next=now+minutes*60000.0;
    }
    public void Retry(double now){if(Due(now))next=now+15000;}
    public string Describe(double now,string pause,bool busy,bool bubble){
        if(minutes<=0)return "已暂停自动碎碎念";
        if(pause!=null)return pause;
        if(busy)return "正在想下一句…";
        int s=(int)Math.Ceiling(Math.Max(0,next-now)/1000.0);
        if(s==0)return bubble?"当前气泡结束后发言":"即将自动发言";
        return (Greeting?"开场问候  ":"下次发言  ")+(s/60).ToString("00")+":"+(s%60).ToString("00");
    }
}
}
