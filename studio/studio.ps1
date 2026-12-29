$base+=@('..\studio\Service.cs','..\studio\DiaryArt.cs','..\studio\Page.cs','/resource:..\studio\studio.zip,studio.zip','/resource:..\studio\manifest.txt,studio.manifest')
$base+=@('..\studio\ArtPanel.cs','..\studio\TokenUsage.cs')
$common+=@('/platform:x64','/r:System.IO.Compression.dll','/r:System.IO.Compression.FileSystem.dll')
foreach($lib in 'Microsoft.Web.WebView2.Core.dll','Microsoft.Web.WebView2.Wpf.dll'){
  $common+="/r:..\studio\sdk\$lib"
  $base+="/resource:..\studio\sdk\$lib,studio.$lib"
}
