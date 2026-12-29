#requires -Version 5.1
<#
.SYNOPSIS
Downloads and verifies LATEST.json unless an exact stable version or the active RC was requested.
Never writes to Steam, starts the game, or runs an executable.
.EXAMPLE
.\Get-Coop.ps1 -Destination 'D:\Coop\1.0.0'
.EXAMPLE
.\Get-Coop.ps1 -Version 1.1.0-rc.2 -Destination 'D:\Coop\RC2'
.EXAMPLE
.\Get-Coop.ps1 -Archive 'D:\Downloads\DoW4-Coop-v1.0.0-win-x64.zip' -Destination 'D:\Coop\verified'
#>
[CmdletBinding()]
param(
    [Parameter(Mandatory=$true)][string]$Destination,
    [string]$Archive,
    [string]$Version
)
$ErrorActionPreference='Stop'
$ProgressPreference='SilentlyContinue'
$record=Join-Path $PSScriptRoot 'LATEST.json'
$candidate=$false
if ($Version) {
    if ($Version -cmatch '^\d+\.\d+\.\d+-rc\.[1-9]\d*$') {
        $candidate=$true
        $record=Join-Path $PSScriptRoot ("candidates\{0}\release.json" -f $Version)
        $active=Join-Path $PSScriptRoot 'CANDIDATE.json'
        if (!(Test-Path -LiteralPath $active -PathType Leaf) -or
            !(Test-Path -LiteralPath $record -PathType Leaf) -or
            (Get-FileHash -LiteralPath $active -Algorithm SHA256).Hash -ne
            (Get-FileHash -LiteralPath $record -Algorithm SHA256).Hash) {
            throw 'Inactive or unverified candidate. See CANDIDATE.json or use the stable version.'
        }
    } elseif ($Version -cmatch '^\d+\.\d+\.\d+$') {
        $record=Join-Path $PSScriptRoot ("versions\{0}\release.json" -f $Version)
    } else {throw 'Expected x.y.z or x.y.z-rc.N'}
}
$release=Get-Content -Raw -Encoding UTF8 -LiteralPath $record | ConvertFrom-Json
if ($release.schema -ne 1 -or $release.project -cne 'infinity-xhrh/DawnOfWar4-Assets' -or ($Version -and $release.version -cne $Version)) {throw 'Unexpected release record'}
if ($candidate) {
    if ($release.channel -cne 'candidate' -or $release.prerelease -ne $true) {throw 'Unexpected candidate record'}
} elseif ($release.channel -cne 'stable' -or $release.version -cnotmatch '^\d+\.\d+\.\d+$') {throw 'Unexpected stable record'}
$slug='DoW4-Coop-v'+$release.version+'-win-x64'
$url='https://github.com/infinity-xhrh/DawnOfWar4-Assets/releases/download/coop-v'+$release.version+'/'+$slug+'.zip'
if ($release.archive.url -cne $url -or $release.archive.root -cne $slug -or $release.archive.sha256 -notmatch '^[0-9a-f]{64}$') {throw 'Unexpected URL, root, or digest'}
$dest=[IO.Path]::GetFullPath($ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($Destination)).TrimEnd('\')
if((Test-Path -LiteralPath $dest) -or $dest.Length -gt 120 -or $dest -match '(?i)\\steamapps\\common\\') {throw 'Use a NEW short directory outside the Steam library'}
if($Archive) {
    $inputFile=(Get-Item -LiteralPath $Archive).FullName
} else {
    [Net.ServicePointManager]::SecurityProtocol = [Net.SecurityProtocolType]::Tls12
    $inputFile=Join-Path ([IO.Path]::GetTempPath()) ($slug+'-'+[Guid]::NewGuid().ToString('N')+'.zip')
    Invoke-WebRequest -UseBasicParsing -Uri $url -OutFile $inputFile
}
if ((Get-Item -LiteralPath $inputFile).Length -ne $release.archive.bytes -or (Get-FileHash -Algorithm SHA256 -LiteralPath $inputFile).Hash -ne $release.archive.sha256) {throw 'ZIP integrity failure. Nothing extracted.'}
Add-Type -AssemblyName System.IO.Compression.FileSystem
$zip=[IO.Compression.ZipFile]::OpenRead($inputFile)
try {
    foreach ($entry in $zip.Entries) {
        if (!$entry.FullName.StartsWith($slug+'/',[StringComparison]::Ordinal) -or $entry.FullName -match '\\|:|(^|/)\.\.?(/|$)') {throw 'Invalid ZIP entry'}
        $target=[IO.Path]::GetFullPath([IO.Path]::Combine($dest,$entry.FullName))
        if (!$target.StartsWith($dest+'\',[StringComparison]::OrdinalIgnoreCase)) {throw 'Path outside destination'}
    }
} finally {$zip.Dispose()}
[IO.Compression.ZipFile]::ExtractToDirectory($inputFile,$dest)
$root=Join-Path $dest $slug
if ((Get-FileHash -LiteralPath (Join-Path $root 'Coop.exe') -Algorithm SHA256).Hash -ne $release.installer.sha256 -or (Get-FileHash -LiteralPath (Join-Path $root 'manifest.json') -Algorithm SHA256).Hash -ne $release.manifest.sha256) {throw 'Installer or manifest hash mismatch'}
[PSCustomObject]@{channel=$release.channel;version=$release.version;status='download_verified';archive=$inputFile;package=$root;ready=$false}|ConvertTo-Json -Compress
