param(
    [string]$AssetsDirectory = (Join-Path $PSScriptRoot 'assets'),
    [switch]$Download,
    [switch]$Test
)
# Run in a fresh x64 pwsh session. Read only verified build assets from the two
# pinned release files. None of their application entry points is invoked here.
$ErrorActionPreference='Stop'
if(-not [Environment]::Is64BitProcess -or !$IsWindows){throw 'Use PowerShell 7 x64 on Windows.'}
$src=$PSScriptRoot
$assets=[IO.Path]::GetFullPath($AssetsDirectory)
$baseUrl='https://github.com/gjchenn/dafeiyu/releases/download/v1.8.2.12/'
$expected=@{
    'Dafeiyu.exe'='6265BA158670DFD8DA032D6B2DCF13415BF43C3879FDE87BC612346A014497B9'
    'Dafeiyu-Room.exe'='7391B682BDD7814777CF39EBFE42CAC8E4DD0544094DD42D7C5371C8EFA38ACB'
}
function Assert-DafeiyuDigest($path,$digest) {
    if((Get-FileHash -LiteralPath $path -Algorithm SHA256).Hash -ne $digest){throw "SHA-256 mismatch: $path"}
}
Assert-DafeiyuDigest (Join-Path $src 'vendor.zip') 'be5837b36fe4503a46831ed504c3e3e86de6ca97607a8e4a6eb4a070a6e26272'
foreach($item in $expected.Keys){
    $path=Join-Path $assets $item
    if(!(Test-Path -LiteralPath $path)){
        if(!$Download){throw "Missing $path. See BUILD.md or use -Download."}
        [IO.Directory]::CreateDirectory($assets)|Out-Null
        $temp=$path+'.'+[guid]::NewGuid().ToString('N')+'.part'
        Invoke-WebRequest -Uri ($baseUrl+$item) -OutFile $temp
        Assert-DafeiyuDigest $temp $expected[$item]
        [IO.File]::Move($temp,$path)
    }
    Assert-DafeiyuDigest $path $expected[$item]
}
$tree=Join-Path $src ('build\'+[guid]::NewGuid().ToString('N'))
[IO.Directory]::CreateDirectory($tree)|Out-Null
foreach($dir in 'desktop','studio','room'){
    Copy-Item -LiteralPath (Join-Path $src $dir) -Destination (Join-Path $tree $dir) -Recurse
}
[IO.Compression.ZipFile]::ExtractToDirectory((Join-Path $src 'vendor.zip'),$tree)
function Write-DafeiyuStream($stream,$dest){
    try{
        [IO.Directory]::CreateDirectory([IO.Path]::GetDirectoryName($dest))|Out-Null
        $target=[IO.File]::Open($dest,[IO.FileMode]::CreateNew)
        try{$stream.CopyTo($target)}finally{$target.Dispose()}
    }finally{$stream.Dispose()}
}
$pet=[Reflection.Assembly]::LoadFile((Join-Path $assets 'Dafeiyu.exe'))
$reader=[IO.StreamReader]::new($pet.GetManifestResourceStream('bundle.index'))
try{
    while($null -ne ($row=$reader.ReadLine())){
        $res,$name,$length,$sha=$row.Split([char]9)
        if([IO.Path]::GetFileName($name) -cne $name){throw 'Invalid asset name'}
        if($name -eq 'ffmpeg.exe'){
            $stream=[IO.Compression.DeflateStream]::new($pet.GetManifestResourceStream($res),[IO.Compression.CompressionMode]::Decompress)
            $dest=Join-Path $tree 'desktop\ffmpeg.exe'
        }elseif($name.EndsWith('.webm')){
            $stream=$pet.GetManifestResourceStream($res)
            $dest=Join-Path $tree ('desktop\media\'+$name)
        }else{continue}
        Write-DafeiyuStream $stream $dest
        Assert-DafeiyuDigest $dest $sha
    }
}finally{$reader.Dispose()}
$pkg=[IO.Compression.ZipArchive]::new($pet.GetManifestResourceStream('studio.zip'))
try{
    $node=Join-Path $tree 'studio\node\node.exe'
    Write-DafeiyuStream ($pkg.GetEntry('node/node.exe').Open()) $node
    Assert-DafeiyuDigest $node 'c6335d08331c23d68b9f2b18adb102002d76ef150b47248e954c507e0d033664'
}finally{$pkg.Dispose()}
$room=[Reflection.Assembly]::LoadFile((Join-Path $assets 'Dafeiyu-Room.exe'))
foreach($key in $room.GetManifestResourceNames()){
    if($key -notmatch '^media/([^/\\]+\.mp4)$'){continue}
    $clip=$Matches[1]
    if($clip.StartsWith('hd-')){$rel='room\boost\'+$clip.Substring(3)}
    else{$rel='room\native\media\'+$clip}
    Write-DafeiyuStream ($room.GetManifestResourceStream($key)) (Join-Path $tree $rel)
}
Push-Location $tree
try{
    python .\studio\package.py
    if($LASTEXITCODE){throw 'Studio packaging failed'}
    & "$tree\desktop\build.ps1"
    & "$tree\room\build.ps1"
    if($Test){
        & "$tree\desktop\build.ps1" --test
        & "$tree\desktop\build.ps1" --art-test
        & "$tree\desktop\build.ps1" --usage-test
        Set-Location -LiteralPath "$tree\studio"
        [IO.Compression.ZipFile]::ExtractToDirectory("$tree\studio\studio.zip","$tree\studio\edge-check\release")
        foreach($caseFile in 'art.test.mjs','routine.test.mjs','taste.test.mjs','model-pace.test.mjs','video-idea.test.mjs'){
            & $node $caseFile .\edge-check\release
            if($LASTEXITCODE){throw "Failed: $caseFile"}
        }
    }
    Get-FileHash -LiteralPath "$tree\desktop\Dafeiyu.exe","$tree\room\Dafeiyu-Room.exe"
    Write-Host "Output: $tree"
}finally{Pop-Location}
