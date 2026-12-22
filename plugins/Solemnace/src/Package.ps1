$ErrorActionPreference='Stop'
Set-Location $PSScriptRoot
$version='1.3.0'
if((Test-Path ../DawnOfWar4/BepInEx/plugins/Solemnace/trial.once)){throw 'Pending local test'}
if(Get-Process -Name DawnOfWar4 -ErrorAction SilentlyContinue){throw 'Game is running'}
$root=Resolve-Path ../DawnOfWar4/BepInEx/plugins/Solemnace
New-Item -ItemType Directory -Force ./release/Solemnace | Out-Null
$files='Trazyn.dll','Solemnace.mesh','portrait.png','bust.png'
foreach($f in $files){
    $src=if($f -eq 'Trazyn.dll'){'./bin/Release/net6.0/Trazyn.dll'}else{Join-Path $PSScriptRoot $f}
    Copy-Item -LiteralPath $src -Destination (Join-Path ./release/Solemnace $f)
    Copy-Item -LiteralPath (Join-Path ./release/Solemnace $f) -Destination (Join-Path $root $f)
}
& ./Audit.ps1 | Tee-Object -FilePath release-check.txt
Copy-Item -LiteralPath ./README.md,./REVIEW.md -Destination ./release
Compress-Archive -LiteralPath ./release/Solemnace,./release/README.md,./release/REVIEW.md -DestinationPath "./Solemnace-$version.zip" -Force
$items='Plugin.cs','Hero.cs','Recruitment.cs','Wargear.cs','Relics.cs','Cabinet.cs','Portrait.cs','Regalia.cs','Motion.cs','Trial.cs','motionread.py','motion-review.txt','playback.py','checkpose.py','study.bin','movement.bin','pose-check.txt','MotionStudy.blend','REVIEW.md','Trazyn.csproj','Build.ps1','Audit.ps1','Package.ps1','CheckTrial.py','NuGet.Config','README.md','sculpt.py','pack.py','verify.py','Trazyn.blend','Trazyn.png','Cloak.png','portrait.png','bust.png','Solemnace.mesh','geometry.txt','release-check.txt','battle-check.txt','trial-final.log'
Compress-Archive -LiteralPath $items -DestinationPath "./Solemnace-$version-source.zip" -Force
foreach($file in Get-ChildItem "Solemnace-$version*.zip"){
    $archive=[System.IO.Compression.ZipFile]::OpenRead($file.FullName)
    try{
        Write-Output "$($file.Name) $($file.Length) bytes, $($archive.Entries.Count) files"
        foreach($entry in $archive.Entries){
            $name=$entry.FullName
            if($name.EndsWith('/')){continue}
            $local=if($file.Name.Contains('source')){$name}else{Join-Path ./release $name}
            $infile=$entry.Open()
            try{if((Get-FileHash -InputStream $infile).Hash -ne (Get-FileHash -LiteralPath $local).Hash){throw "archive mismatch $name"}}finally{$infile.Dispose()}
        }
    }finally{$archive.Dispose()}
}
