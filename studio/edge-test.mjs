import { spawn } from 'node:child_process';
import path from 'node:path';
import net from 'node:net';
import {mkdirSync} from 'node:fs';
import {pathToFileURL} from 'node:url';
const root=path.resolve(process.argv[2]||'upstream');
const {launchWindowsVisibleEdge,sanitizeBrowserFailure}=await import(pathToFileURL(path.join(root,'browser-host.mjs')));
const profile=process.argv[4]==='dedicated'?path.join(process.env.USERPROFILE,'.dsh','douyin-browser','cli-profile'):path.resolve('edge-check','test-one');
mkdirSync(profile,{recursive:true});
const listen=net.createServer();
await new Promise(r=>listen.listen(0,'127.0.0.1',r));
const port=Number(process.argv[5])||listen.address().port;await new Promise(r=>listen.close(r));
const now=Date.now();
const log=(...args)=>console.log(Date.now()-now,...args);
let child;
try {
  const host=await launchWindowsVisibleEdge({profile,port,spawnEdge(file,args,options){
    const mode=process.argv[3]||'standard';
    if(mode==='show') options.windowsHide=false;
    if(mode==='plain') args=args.filter(a=>!a.startsWith('--disable-')&&!a.startsWith('--autoplay-'));
    const c=spawn(file,args,mode==='ignore'?options:{...options,stdio:['ignore','ignore','pipe']});child=c;
    log('spawned',c.pid,mode,port);
    let cap=12;
    c.stderr?.on('data',b=>{if(cap-->0)log(sanitizeBrowserFailure(b.toString()).slice(0,240))});
    c.on('exit',(code,signal)=>log('EXIT',code,signal));
    return c;
  }});
  log('host ready');
  await new Promise(r=>setTimeout(r,900));
  await host.close();
  log('closed test host');
}catch(e){log('error',sanitizeBrowserFailure(e.message));process.exitCode=1;}
