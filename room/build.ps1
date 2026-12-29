$ErrorActionPreference='Stop'
Set-Location -LiteralPath $PSScriptRoot
foreach($d in 'native'){Copy-Item -LiteralPath 'index.html','room.js' -Destination ".\$d" -Force}
$compiler=Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
$flags=@('/nologo','/utf8output','/codepage:65001','/target:winexe','/platform:x64','/optimize+','/win32icon:room.ico','/out:Dafeiyu-Room.exe','/r:System.Drawing.dll','/r:System.Windows.Forms.dll','/r:sdk\Microsoft.Web.WebView2.Core.dll','/r:sdk\Microsoft.Web.WebView2.WinForms.dll')
foreach($item in (Get-ChildItem .\sdk -File)){ $flags+="/resource:sdk\$($item.Name),$($item.Name)" }
foreach($item in (Get-ChildItem .\native -File)){ $flags+="/resource:native\$($item.Name),$($item.Name)" }
$clips=@(Get-ChildItem .\native\media -File -Filter '*.mp4')
if($clips.Count -ne 26){throw 'Expected 26 room clips'}
foreach($item in $clips){ $flags+="/resource:native\media\$($item.Name),media/$($item.Name)" }
foreach($key in 'idle','phone','desk','read','sleep','window','draw','empty'){
  if(!(Test-Path -LiteralPath ".\boost\$key.mp4")){throw "Missing HD loop: $key"}
  $flags+="/resource:boost\$key.mp4,media/hd-$key.mp4"
}
& $compiler @flags /resource:..\desktop\actions.txt,actions.txt Program.cs ..\desktop\RoomBus.cs Desk.cs
if($LASTEXITCODE -ne 0){throw 'Build failed'}
Get-Item .\Dafeiyu-Room.exe|Select-Object Name,Length
