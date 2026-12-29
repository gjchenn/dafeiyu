import fs from 'node:fs';
import path from 'node:path';
import {atomicJsonWrite} from './atomic-file.mjs';
import {acquireFriendInteractionDispatch} from './friend-interactions-guard.mjs';

// These switches can only narrow LockyBee's master switch and authorized contacts.
export function channels(dir){
  try{
    const x=JSON.parse(fs.readFileSync(path.join(dir,'pet-channels.json'),'utf8'));
    return {reply:x.reply===true,share:x.share===true};
  }catch{return {reply:false,share:false};}
}
export function setChannel(dir,change){
  if(!change||!['share','reply'].includes(change.channel)||typeof change.enabled!=='boolean'||Object.keys(change).length!==2)
    throw Object.assign(Error('请选择私信回复或视频分享。'),{status:400});
  const release=acquireFriendInteractionDispatch(dir);
  try{
    atomicJsonWrite(path.join(dir,'pet-channels.json'),{...channels(dir),[change.channel]:change.enabled});
  }finally{release();}
}
