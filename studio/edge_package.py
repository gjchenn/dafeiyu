def adapt_edge(path,s,one):
    if path=='core.mjs':
        return one(s,"if (readiness === 'failed') throw new Error('专用浏览器启动失败；请检查旧专用窗口是否已经退出。');","""if (readiness === 'failed') {
      const reason=state?.pid===hostPid&&sameBrowserProfile(state.profile,profile)&&state.port===port?state.launchFailure?.message:'';
      throw new Error(reason||'抖音浏览器服务已退出。请稍后重试，或在「自检与用量」中查看详情。');
    }""")
    s="import {resolveHandoff} from './edge-owner.mjs';\n"+s
    s=one(s,"  return { code, message: (browserVersion ?", """  if (error?.code==='EDGE_HANDOFF_FAILED') {code=error.code;message='Edge 启动后退出，未能核对接手的专用窗口。请关闭抖音专用空白页后重试。';}
  if (error?.code==='EDGE_PROCESS_CHANGED') {code=error.code;message='新窗口与本次启动记录不一致，已停止连接。请保留日常浏览器，仅关闭抖音专用窗口后重试。';}
  return { code, message: (browserVersion ?""")
    s=one(s,'  const child = spawnEdge(executable, [','''  const launch={file:executable,profile,port,start:Date.now(),id:randomUUID()};
  const child = spawnEdge(executable, [
    '--dsh-pet-run='+launch.id,''')
    p=s.index('  let launchFailure, exited = false')
    q=s.index('  const useVerifiedBrowser',p)
    s=s[:p]+"""  launch.pid=child.pid;
  let owner=child.pid,launchFailure,socket,launcherExited=false,exited=false,ready=false,watchdog,finish;
  const finished=new Promise(resolve=>{finish=resolve;});
  function closed(){
    if(exited)return;
    exited=true;clearInterval(watchdog);finish();
    if(ready)host.emit('close');
  }
  child.once('error',error=>{launchFailure=error});
  child.once('exit',code=>{
    launcherExited=true;
    if(ready&&owner===child.pid)closed();
  });
  async function followRestart(signal){
    if(!launcherExited||owner!==child.pid)return;
    const next=await resolveHandoff(launch,signal).catch(()=>null);
    if(!next)throw Object.assign(new Error('Edge 启动进程已退出，无法核对接手者。'),{code:'EDGE_HANDOFF_FAILED'});
    owner=next;
    watchdog=setInterval(()=>{
      try{process.kill(owner,0);}catch(e){if(e.code==='ESRCH')closed();}
    },800);
  }
""" + s[q:]
    s=one(s,"if (exited || owners.length !== 1 || owners[0].id !== child.pid) throw new Error('调试端口没有绑定本次启动的专用 Edge。');","""if(!ready&&owners.length===1&&owners[0].id!==child.pid){
        if(!launcherExited)await delay(150,undefined,{signal});
        await followRestart(signal);
      }
      if(exited||owners.length!==1||owners[0].id!==owner)throw Object.assign(new Error('调试端口没有绑定本次启动的专用 Edge。'),{code:'EDGE_PROCESS_CHANGED'});""")
    s=one(s,"if (exited) throw new Error('专用 Edge 启动进程已退出，请检查资料目录是否被占用。');","await followRestart(signal);")
    s=one(s,"    await useVerifiedBrowser(signal);","    await followRestart(signal);\n    await useVerifiedBrowser(signal);\n    ready=true;\n    if(launcherExited&&owner===child.pid)closed();")
    s=one(s,"    if (!exited && child.pid) child.kill();","    clearInterval(watchdog);\n    if (!launcherExited && !exited && child.pid) child.kill();")
    return s
