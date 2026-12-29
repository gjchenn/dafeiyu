// Validate Edge's Windows compatibility restart. Query only direct msedge children
// of this launch, and ask the browser itself for its PID separately in browser-host.
import {execFile} from 'node:child_process';
import {promisify} from 'node:util';
import path from 'node:path';
import {setTimeout as delay} from 'node:timers/promises';
const run=promisify(execFile);
const inspection=String.raw`
$ErrorActionPreference='Stop'
[Console]::OutputEncoding=[Text.UTF8Encoding]::new($false)
$parent=[int]$env:PET_EDGE_PARENT
$session=[System.Diagnostics.Process]::GetCurrentProcess().SessionId
$rows=@(Get-CimInstance Win32_Process -Filter ("Name='msedge.exe' AND ParentProcessId="+$parent) | Where-Object {$_.SessionId -eq $session} | ForEach-Object {
  [pscustomobject]@{pid=$_.ProcessId; parent=$_.ParentProcessId; file=$_.ExecutablePath; command=$_.CommandLine; born=([DateTimeOffset]$_.CreationDate.ToUniversalTime()).ToUnixTimeMilliseconds()}
})
[Console]::Write((ConvertTo-Json -InputObject $rows -Compress))
`;
export function matchHandoff(rows,launch){
  if(!Array.isArray(rows))return null;
  const matches=rows.filter(r=>{
    if(!Number.isSafeInteger(r.pid)||r.pid<=0||r.parent!==launch.pid||r.pid===launch.pid||
       !Number.isFinite(r.born)||r.born<launch.start-100||r.born>launch.start+20000||
       typeof r.file!=='string'||r.file.toLowerCase()!==launch.file.toLowerCase()||
       typeof r.command!=='string')return false;
    const command=' '+r.command.replaceAll('"','').toLowerCase()+' ';
    const exact=part=>command.includes(' '+part.toLowerCase()+' ');
    return !command.includes(' --type=')&&exact('--user-data-dir='+launch.profile)&&
      exact('--remote-debugging-address=127.0.0.1')&&exact('--remote-debugging-port='+launch.port)&&
      exact('--dsh-pet-run='+launch.id)&&exact('--edge-skip-compat-layer-relaunch');
  });
  return matches.length===1?matches[0].pid:null;
}
export async function resolveHandoff(launch,signal){
  if(process.platform!=='win32'||!Number.isInteger(launch.pid))return null;
  const shell=path.join(process.env.SystemRoot,'System32','WindowsPowerShell','v1.0','powershell.exe');
  for(let n=0;n<2;n++){
    if(n)await delay(250,undefined,{signal});
    const result=await run(shell,['-NoLogo','-NoProfile','-NonInteractive','-Command',inspection],{
      env:{...process.env,PET_EDGE_PARENT:String(launch.pid)},windowsHide:true,signal,timeout:4000,maxBuffer:32768,encoding:'utf8'
    });
    const id=matchHandoff(JSON.parse(result.stdout),launch);
    if(id)return id;
  }
  return null;
}
