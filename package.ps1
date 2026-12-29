param([string]$Output = "SFMS-Source.zip")
$ErrorActionPreference='Stop'
Add-Type -AssemblyName System.IO.Compression
Add-Type -AssemblyName System.IO.Compression.FileSystem
$root=(Resolve-Path $PSScriptRoot).Path
$destination=[IO.Path]::GetFullPath((Join-Path (Split-Path $root -Parent) $Output))
if(Test-Path -LiteralPath $destination){throw "Archive already exists. Choose a different output name."}
function Get-ProjectSource([string]$Directory){
 foreach($item in Get-ChildItem -LiteralPath $Directory -Force){
  if($item.Attributes -band [IO.FileAttributes]::ReparsePoint){continue}
  if($item.PSIsContainer){
   if($item.Name -notin @('.git','.tools','.vs','.idea','TestResults','node_modules','bin','obj','dist','test-results','edge-results','playwright-report')){
    Get-ProjectSource $item.FullName
   }
  }elseif($item.Name -notmatch '(\.local|\.log|\.user|\.db|\.trx|\.zip|\.pfx|\.pem)$|^\.env(?!\.example$)'){
   $item
  }
 }
}
$files=@(Get-ProjectSource $root)
$zip=[IO.Compression.ZipFile]::Open($destination,[IO.Compression.ZipArchiveMode]::Create)
try{
 foreach($f in $files){
  $name='SFMS/'+$f.FullName.Substring($root.Length+1).Replace('\','/')
  [IO.Compression.ZipFileExtensions]::CreateEntryFromFile($zip,$f.FullName,$name) | Out-Null
 }
}finally{$zip.Dispose()}
$zip=[IO.Compression.ZipFile]::OpenRead($destination)
try{
 if($zip.Entries.Count -ne $files.Count){throw 'File count mismatch'}
 foreach($entry in $zip.Entries){
  $inputStream=$entry.Open()
  try{$hash=(Get-FileHash -InputStream $inputStream).Hash}finally{$inputStream.Dispose()}
  $source=Join-Path $root $entry.FullName.Substring(5)
  if($hash -ne (Get-FileHash -LiteralPath $source).Hash){throw "Hash mismatch for $source"}
 }
 Write-Output "Verified $($files.Count) files in $destination"
}finally{$zip.Dispose()}
