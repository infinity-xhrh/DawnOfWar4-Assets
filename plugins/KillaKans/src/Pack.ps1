param([switch]$Install)
$ErrorActionPreference='Stop'
Set-Location $PSScriptRoot
$env:DOTNET_CLI_TELEMETRY_OPTOUT='1'
$env:DOTNET_CLI_HOME="$PSScriptRoot\obj\home"
dotnet build KillaKans.csproj --nologo -c Release -v:q -p:NuGetAudit=false
if($LASTEXITCODE){throw "Build failed"}
$dest=Join-Path $PSScriptRoot '..\DawnOfWar4\BepInEx\plugins\KillaKans'
$pkg=Join-Path $PSScriptRoot 'release\KillaKans'
New-Item -ItemType Directory -Force $pkg|Out-Null
Copy-Item bin\Release\net6.0\KillaKans.dll $pkg
foreach($file in 'bust.png','portrait.png','Kans.mesh','steel.bin'){Copy-Item -LiteralPath (Join-Path payload $file) $pkg}
$items=Get-ChildItem -LiteralPath $pkg -File
if($items.Count -ne 5){throw 'Unexpected package contents'}
if($Install){
 if(Get-Process DawnOfWar4 -ErrorAction SilentlyContinue){throw "Game still running"}
 New-Item -ItemType Directory -Force $dest|Out-Null
 foreach($item in $items){
  Copy-Item -LiteralPath $item.FullName -Destination $dest
  if((Get-FileHash -LiteralPath (Join-Path $dest $item.Name)).Hash -ne (Get-FileHash $item.FullName).Hash){throw $item.Name}
 }
}
Compress-Archive -LiteralPath $pkg -DestinationPath 'KillaKans-1.2.0.zip' -Force
$zip=[IO.Compression.ZipFile]::OpenRead("$pwd\KillaKans-1.2.0.zip")
try{
 if($zip.Entries.Count -ne 5){throw 'Unexpected archive'}
 foreach($entry in $zip.Entries){
  $stream=$entry.Open()
  try{
   if((Get-FileHash -InputStream $stream).Hash -ne (Get-FileHash (Join-Path $pkg $entry.Name)).Hash){throw $entry.Name}
  }finally{$stream.Dispose()}
  Write-Output "OK $($entry.FullName)"
 }
}finally{$zip.Dispose()}
