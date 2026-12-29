$ErrorActionPreference='Stop'
Set-Location -LiteralPath $PSScriptRoot
$csc=Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
$wpf=Join-Path (Split-Path $csc -Parent) 'WPF'
$common=@('/nologo','/define:WHALE','/codepage:65001','/utf8output','/optimize+',"/r:$wpf\WindowsBase.dll","/r:$wpf\PresentationCore.dll","/r:$wpf\PresentationFramework.dll","/r:$wpf\WindowsFormsIntegration.dll",'/r:System.Xaml.dll','/r:System.Security.dll','/r:System.Web.Extensions.dll','/r:System.Net.Http.dll','/r:System.Drawing.dll','/r:System.Windows.Forms.dll')
$base=@('RoomBus.cs','RoomLink.cs','/resource:citydata\places.tsv.gz,places.tsv.gz','/resource:citydata\LICENSE.txt,AreaCity-LICENSE.txt','/resource:citydata\coord-LICENSE,coordtransform-LICENSE.txt','AutoSpeech.cs','PlaceWeather.cs','InspirationPanel.cs','AmbientVoice.cs','WhaleVoice.cs','Docking.cs','Engine.cs','Profiles.cs','Conversation.cs','Desktop.cs','Movies.cs','Imports.cs','FrameClock.cs','Stride.cs','Player.cs','/resource:actions.txt,actions.txt')
. ..\studio\studio.ps1
$ui=@('PetIcon.cs','QuickMenu.cs','ImportWindow.cs','Bubble.cs','Panel.cs','Pages.cs','ChatWindow.cs','/resource:Chat.xaml,Chat.xaml','/resource:Theme.xaml,Theme.xaml')
$actions=Get-Content -LiteralPath .\actions.txt -Encoding UTF8
if($actions.Count -ne 115 -or ($actions | Sort-Object -Unique).Count -ne 115){throw 'Incomplete action list'}
foreach($i in 0..114){
    $ui+="/resource:thumbs\$i.png,action$i.png"
}
$player='ffmpeg.exe'
if((Get-FileHash -LiteralPath $player).Hash -ne '2CE797A0F88D7F067180338FB227F7B1928EA727BD9A4D7A1D022F7C52AF71A3'){
    throw 'Unexpected FFmpeg build'
}
$packed='player.deflate'
if(!(Test-Path -LiteralPath $packed)){
    $src=[IO.File]::OpenRead((Resolve-Path -LiteralPath $player))
    $dest=[IO.File]::Create((Join-Path $PSScriptRoot "$packed.tmp"))
    try {
        $zip=[IO.Compression.DeflateStream]::new($dest,[IO.Compression.CompressionLevel]::Optimal)
        try {$src.CopyTo($zip)} finally {$zip.Dispose()}
    } finally {$src.Dispose();$dest.Dispose()}
    Move-Item -LiteralPath "$packed.tmp" -Destination $packed
}
$files=@(foreach($name in $actions){Get-Item -LiteralPath ".\media\$name.webm"})
if($files.Count -ne 115){ throw 'Restore the matching release resources first' }
$files+=Get-Item -LiteralPath $player,'.\COPYING-FFmpeg.txt','.\FFmpeg-NOTICE.txt','.\CREDITS.txt','.\dsh-pet-LICENSE.txt'
$base+='Portable.cs'
$index=for($i=0; $i -lt $files.Count; $i++){
    $file=$files[$i]
    $data=if($file.Name -eq 'ffmpeg.exe'){$packed}else{$file.FullName}
    $base+="/resource:$data,media.$i"
    @("media.$i",$file.Name,$file.Length,(Get-FileHash -LiteralPath $file.FullName).Hash) -join [char]9
}
[IO.File]::WriteAllLines((Join-Path $PSScriptRoot 'bundle.tsv'),[string[]]$index,[Text.UTF8Encoding]::new($false))
$base+='/resource:bundle.tsv,bundle.index'
$common+='/platform:x64'
if($args -contains '--usage-test'){
    & $csc @common /target:exe /out:UsageChecks.exe /main:WhaleCompanion.UsageChecks /define:CHECKS,STUDIO_TEST,USAGE_CHECKS @base @ui App.cs UsageChecks.cs
    if($LASTEXITCODE){throw 'Usage checks build failed'}
    & python .\test_usage.py
    if($LASTEXITCODE){throw 'Usage checks failed'}
}elseif($args -contains '--art-test'){
    & $csc @common /target:exe /define:STUDIO_TEST /out:ArtTestHost.exe /main:WhaleCompanion.ArtTestHost @base @ui App.cs ..\studio\ArtTestHost.cs
    if($LASTEXITCODE -ne 0){throw 'Art test build failed'}
}elseif($args -contains '--test'){
    & $csc @common /target:exe /define:CHECKS,STUDIO_TEST /out:SoloChecks.exe /main:WhaleCompanion.SoloChecks @base @ui App.cs SoloChecks.cs ContextChecks.cs
    if($LASTEXITCODE -ne 0){throw 'Test build failed'}
    & .\SoloChecks.exe
    if($LASTEXITCODE -ne 0){throw 'Test failed'}
}else{
    & $csc @common /target:winexe /out:Dafeiyu.exe /win32icon:Fish.ico @base @ui App.cs
    if($LASTEXITCODE -ne 0){throw 'Application build failed'}
    Get-Item -LiteralPath .\Dafeiyu.exe | Select-Object Name,Length,LastWriteTime
}
