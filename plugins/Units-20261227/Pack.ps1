# Requires Windows PowerShell 5.1+ or PowerShell 7 on Windows. No game files or network required.
[CmdletBinding()]
param([string]$OutputPath = (Join-Path (Get-Location).Path 'DoW4-Units-20261228.zip'))
$ErrorActionPreference='Stop'
Set-StrictMode -Version Latest
Add-Type -AssemblyName System.IO.Compression
Add-Type -AssemblyName System.IO.Compression.FileSystem
$plugins=Split-Path -Parent $PSScriptRoot
$entries=[ordered]@{}
$digests=[System.Collections.Generic.List[string]]::new()
function Add-ReleaseFile([string]$Source,[string]$Entry,[string]$Expected) {
    if ($entries.Contains($Entry) -or $Entry -match '(^|/)\.\.(/|$)|[:\\]|^/') {throw "Invalid or duplicate entry $Entry"}
    $digest=(Get-FileHash -LiteralPath $Source -Algorithm SHA256).Hash.ToLowerInvariant()
    if ($Expected -and $digest -ne $Expected) {throw "SHA-256 mismatch for $Source"}
    $entries[$Entry]=$Source
    $digests.Add("$digest  $Entry")
}
foreach ($unit in 'Kommandos','Tankbustas','MadDread','ImperialPaladin','Solaria','PhantomTitan') {
    $folder=Join-Path $plugins $unit
    $runtime=0
    $other=0
    foreach ($line in Get-Content -Encoding UTF8 -LiteralPath (Join-Path $folder 'SHA256SUMS.txt')) {
        if ($line -notmatch '^([a-f0-9]{64})  (.+)$') {throw "Invalid SHA256SUMS.txt in $unit"}
        $digest=$Matches[1]
        $rel=$Matches[2]
        if (!$rel.StartsWith('dist/')) {continue}
        $entry=$rel.Substring(5)
        if ($entry.StartsWith("BepInEx/plugins/$unit/")) {
            $runtime++
        } elseif (!$entry.Contains('/')) {
            $entry="Checks/$unit/$entry"
            $other++
            # These two standalone manifests refer to their original dist paths.
            if ($rel -eq 'dist/SHA256SUMS.txt') {continue}
        } else {throw "Unexpected file $rel"}
        Add-ReleaseFile (Join-Path $folder $rel) $entry $digest
    }
    $required=if ($unit -eq 'Kommandos') {7} else {5}
    if ($runtime -ne $required -or $other -ne 4) {throw "Incomplete package for $unit"}
}
foreach ($name in 'Check-All.cmd','安装与联机.txt') {
    Add-ReleaseFile (Join-Path $PSScriptRoot $name) $name ''
}
$path=$ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($OutputPath)
if ([IO.Path]::GetExtension($path) -ne '.zip') {throw 'Use a new .zip file as the output.'}
# Create mode refuses to overwrite an existing file.
$zip=[IO.Compression.ZipFile]::Open($path,[IO.Compression.ZipArchiveMode]::Create)
try {
    foreach ($name in $entries.Keys) {
        $entry=$zip.CreateEntry($name,[IO.Compression.CompressionLevel]::Optimal)
        $entry.LastWriteTime=[DateTimeOffset]::new(2026,12,28,0,0,0,[TimeSpan]::Zero)
        $stream=$entry.Open()
        try {
            $source=[IO.File]::OpenRead($entries[$name])
            try { $source.CopyTo($stream) } finally { $source.Dispose() }
        } finally { $stream.Dispose() }
    }
    $entry=$zip.CreateEntry('SHA256SUMS.txt')
    $entry.LastWriteTime=[DateTimeOffset]::new(2026,12,28,0,0,0,[TimeSpan]::Zero)
    $writer=[IO.StreamWriter]::new($entry.Open(),[Text.UTF8Encoding]::new($false))
    try { $writer.Write(($digests -join [char]10)+[char]10) } finally { $writer.Dispose() }
} finally { $zip.Dispose() }
Get-FileHash -LiteralPath $path -Algorithm SHA256
