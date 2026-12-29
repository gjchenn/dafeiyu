import assert from 'node:assert/strict';
import {matchHandoff} from './edge-owner.mjs';
const launch={file:'C:\\Program Files (x86)\\Microsoft\\Edge\\Application\\msedge.exe', pid:2001,port:9227,profile:'C:\\Users\\Example User\\.dsh\\douyin-browser\\cli-profile',start:100000,id:'run-a'};
const command='"'+launch.file+'" --user-data-dir="'+launch.profile+'" --remote-debugging-address=127.0.0.1 --remote-debugging-port=9227 --dsh-pet-run=run-a --edge-skip-compat-layer-relaunch about:blank';
const ok={pid:2012,parent:2001,file:launch.file,command,born:100100};
assert.equal(matchHandoff([ok],launch),ok.pid);
for(const change of [{file:'other'},{parent:0},{pid:0},{born:90000},{born:135000},{command:command+' --type=renderer'}, ...['9227','cli-profile','127.0.0.1','run-a','--edge-skip-compat-layer-relaunch'].map(s=>({command:command.replace(s,s+'0')}))]){
  assert.equal(matchHandoff([{...ok,...change}],launch),null);
}
assert.equal(matchHandoff([ok,{...ok,pid:2022}],launch),null);
console.log('PASS Edge relaunch matching and 12 mismatch/ambiguity checks');
