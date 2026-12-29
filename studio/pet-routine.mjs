import fs from 'node:fs';
import path from 'node:path';
import { atomicJsonWrite, withJsonControlGuard } from './atomic-file.mjs';

const minute = 60000;
const beijing = ms => new Date(ms + 480 * minute).toISOString();
const day = ms => beijing(ms).slice(0,10);
const clock = ms => beijing(ms).slice(11,16);
const nextDay = date => day(Date.parse(date+'T00:00:00+08:00')+86400000);
const defaults = {includeLife:false,reportEnabled:true, reportTime:'23:00', sampling:'adaptive', selfPaced:false};
const valid = p => typeof p.includeLife==='boolean' && typeof p.reportEnabled==='boolean' && typeof p.selfPaced==='boolean' &&
  typeof p.reportTime==='string' && /^(?:[01]\d|2[0-3]):[0-5]\d$/.test(p.reportTime) &&
  ['adaptive','quick'].includes(p.sampling);
const invalid = () => Object.assign(new Error('请检查采样选项、开关和北京时间（HH:mm）。'),{status:400});

// Only normal video observation uses this plan. Do not seek or wait through a replay.
export function petSamplePlan(video, seconds, mode='adaptive') {
  const duration=video?.duration, time=video?.time;
  const left=Number.isFinite(duration)&&duration>0&&Number.isFinite(time)?Math.max(0,duration-time-0.65):Infinity;
  const longer=mode==='adaptive'&&seconds>0&&duration>12&&left>=5;
  const span=Math.min(left,longer?(duration>45?8:5):seconds);
  return {seconds:span, samples:span<0.45?1:span<1.2?2:longer?4:3};
}

export class PetRoutine {
  constructor({stateDir,diary,now=Date.now}) {
    this.file=path.join(stateDir,'pet-routine.json');
    this.diary=diary;
    this.now=now;
  }
  read() {
    let p;
    try { p=JSON.parse(fs.readFileSync(this.file,'utf8')); }
    catch(e){ if(e.code==='ENOENT')return {...defaults,nextDay:day(this.now())}; throw e; }
    if(p.includeLife===undefined)p.includeLife=false;
    if(!valid(p)||!/^\d{4}-\d{2}-\d{2}$/.test(p.nextDay)||!Number.isFinite(Date.parse(p.nextDay))||
       (p.until!=null&&!Number.isSafeInteger(p.until)))throw new Error('作息文件无法读取，已保留原设置。');
    return p;
  }
  update(change) {
    fs.mkdirSync(path.dirname(this.file),{recursive:true});
    return withJsonControlGuard(this.file+'.lock',()=>{
      const p=this.read();
      if(change(p)!==false)atomicJsonWrite(this.file,p);
    },Object.assign(new Error('作息设置正在保存，请稍后再试。'),{status:409}));
  }
  state() {
    const p=this.read(), now=this.now(), resting=p.selfPaced && p.until>now;
    return {...p,resting,returnAt:resting?clock(p.until):'',
      nextReport:p.reportEnabled?p.nextDay+' '+p.reportTime:'',
      notice:this.error||p.warning||''};
  }
  configure(partial) {
    if(!partial||Array.isArray(partial)||typeof partial!=='object'||!Object.keys(partial).length||
       Object.keys(partial).some(k=>!Object.hasOwn(defaults,k)))throw invalid();
    this.update(p=>{
      if(!valid({...p,...partial}))throw invalid();
      if(!p.reportEnabled&&partial.reportEnabled)p.nextDay=p.lastDay===day(this.now())?nextDay(p.lastDay):day(this.now());
      Object.assign(p,partial);
      if(!p.selfPaced){delete p.until;delete p.previousId;}
    });
    void this.tickDiary();
    return this.state();
  }
  takeBreak(minutes,videoId) {
    if(!this.read().selfPaced)return;
    this.update(p=>{
      if(!p.selfPaced)return false;
      const duration=[5,10,20,30].includes(minutes)?minutes:10;
      this.diary?.remember('rest',String(duration),p);
      p.until=this.now()+duration*minute;
      p.previousId=typeof videoId==='string'?videoId.slice(0,64):null;
    });
  }
  endBreak() {
    if(this.read().until)this.update(p=>{delete p.until;});
  }
  previous() {
    const p=this.read();
    if(!p.previousId)return null;
    this.update(item=>{if(item.previousId===p.previousId)delete item.previousId;});
    return p.selfPaced?p.previousId:null;
  }
  remember(kind,text){try{this.diary?.remember(kind,text,this.read());}catch{}}
  async tickDiary() {
    if(!this.diary||this.writing||this.closed)return;
    this.writing=true;
    try {
      if(!fs.existsSync(this.file))this.update(()=>{});
      if(!this.read().diaryVersion)this.update(p=>{
        p.diaryVersion=1;
        if(p.nextDay>day(this.now()))p.nextDay=day(this.now());
        delete p.lastDay;delete p.lastAt;delete p.warning;
      });
      const p=this.read(),date=p.nextDay;
      const due=q=>!this.closed&&q.reportEnabled&&q.nextDay===date&&q.includeLife===p.includeLife&&
        (date<day(this.now())||date===day(this.now())&&q.reportTime<=clock(this.now()));
      if(!due(p))return;
      const entry=await this.diary.generate({date,settings:p,stillDue:()=>due(this.read())});
      if(!entry?.saved)return;
      this.update(q=>{
        if(q.nextDay!==date)return false;
        q.lastDay=date;q.lastAt=day(this.now())+' '+clock(this.now());q.nextDay=nextDay(date);
      });
      this.error='';
    }catch{this.error='暂时没能写完日记，稍后自动重试。';}
    finally{this.writing=false;}
  }
  start() {
    if(this.timer)return;
    void this.tickDiary();
    this.timer=setInterval(()=>void this.tickDiary(),30000);
    this.timer.unref?.();
  }
  close(){this.closed=true;this.diary?.close();clearInterval(this.timer);this.timer=null;}
}
