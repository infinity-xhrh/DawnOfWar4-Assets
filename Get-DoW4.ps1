#requires -Version 5.1
<#
.SYNOPSIS
按用途和完整版本下载或复核战争黎明 IV 模组。只解压，不安装或执行包内内容。
.EXAMPLE
.\Get-DoW4.ps1 -List
.EXAMPLE
.\Get-DoW4.ps1 -Destination D:\DoW4
.EXAMPLE
.\Get-DoW4.ps1 -Kind Dev -Version 1.1.0-rc.2 -Destination D:\DoW4
#>
[CmdletBinding()]
param(
    [ValidateSet('Play','Dev')][string]$Kind = 'Play',
    [string]$Version,
    [string]$Destination,
    [string]$Archive,
    [switch]$List
)
$ErrorActionPreference = 'Stop'
$ProgressPreference = 'SilentlyContinue'
$project = 'infinity-xhrh/DawnOfWar4-Assets'
$site = 'https://github.com/' + $project
$catalog = Join-Path $PSScriptRoot '版本管理/index.json'
$remote = "https://raw.githubusercontent.com/$project/main/" + [Uri]::EscapeDataString('版本管理') + '/index.json'
if (Test-Path -LiteralPath $catalog -PathType Leaf) {
    $index = [IO.File]::ReadAllText($catalog) | ConvertFrom-Json
} else {
    [Net.ServicePointManager]::SecurityProtocol = [Net.SecurityProtocolType]::Tls12
    $reply = Invoke-WebRequest -Uri $remote -UseBasicParsing -TimeoutSec 45
    $index = [Text.Encoding]::UTF8.GetString($reply.RawContentStream.ToArray()) | ConvertFrom-Json
}
if ($index.schema -ne 1 -or $index.project -cne $project -or
    $index.stable -cnotmatch '^[0-9]+\.[0-9]+\.[0-9]+\z') { throw '版本索引无效，请重新获取下载工具和清单。' }

$seen = @{}
foreach ($pair in $index.packages) {
    $v = $pair.version
    $stable = $v -cmatch '^[0-9]+\.[0-9]+\.[0-9]+\z' -and $v -ceq $index.stable -and $pair.channel -ceq 'stable'
    $rc = $v -cmatch '^[0-9]+\.[0-9]+\.[0-9]+-rc\.[1-9][0-9]*\z' -and $v -ceq $index.candidate -and $pair.channel -ceq 'candidate'
    if (!$v -or !($stable -or $rc) -or $seen.ContainsKey($v) -or
        @($index.archived | Where-Object { $_.version -ceq $v }).Count) { throw '版本号重复、已归档或渠道不对应。' }
    $seen[$v] = $pair
    $slug = "DoW4-Coop-v$v-win-x64"
    if ($pair.play.tag -cne "coop-v$v" -or $pair.dev.tag -cne "dev-v$v" -or
        $pair.play.root -cne $slug -or $pair.play.name -cne "$slug.zip" -or
        $pair.dev.root -cne "DawnOfWar4-Assets-dev-v$v" -or $pair.dev.name -cne "DoW4-Dev-v$v-src.zip" -or
        $pair.play.url -cne "$site/releases/download/coop-v$v/$slug.zip" -or
        $pair.dev.url -cne "$site/archive/refs/tags/dev-v$v.zip" -or $pair.dev.files -le 0 -or
        $pair.play.bytes -le 0 -or $pair.dev.releaseCommit -cnotmatch '^[0-9a-f]{40}\z') { throw "版本路径不匹配 $v" }
    foreach ($h in $pair.play.sha256,$pair.play.manifestSha256,$pair.play.installerSha256,$pair.dev.manifestSha256,$pair.expectedCode) {
        if ($h -notmatch '^[0-9a-f]{64}\z') { throw "缺少文件摘要 $v" }
    }
}
if (!$seen.ContainsKey($index.stable) -or ($index.candidate -and !$seen.ContainsKey($index.candidate))) {
    throw '版本索引缺少稳定版或候选版记录。'
}
if ($List) {
    $index.packages | ForEach-Object {
        [PSCustomObject]@{Version=$_.version; Channel=$_.channel; Game=$_.gameBuild; Play=$_.play.name; Dev=$_.dev.tag}
    }
    return
}
if (!$Version) { $Version = $index.stable }
if (!$seen.ContainsKey($Version) -or $seen[$Version].version -cne $Version) {
    throw "版本 $Version 已归档或未发布。使用 -List 查看当前可用版本。"
}
if (!$Destination) { throw '请用 -Destination 指定游戏目录外的下载位置。' }
if ($Kind -eq 'Dev') { $Kind = 'Dev' } else { $Kind = 'Play' }
$release = $seen[$Version]
$pkg = $release.$Kind
$base = [IO.Path]::GetFullPath($ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($Destination))
$parent = Join-Path $base $Kind
$target = Join-Path $parent $Version
if ($target -match '(?i)[\\/]steamapps[\\/]common[\\/]' -or $target.Length -gt 110) {
    throw '请选择游戏外的短路径，例如 D:\DoW4。'
}
if (Test-Path -LiteralPath $target) { throw "已存在 $target，请换用新的下载位置以保留原文件。" }
if ($Archive) {
    $inputZip = Get-Item -LiteralPath $Archive
    if ($inputZip.PSIsContainer -or $inputZip.Length -gt 1GB) { throw '请指定有效的 ZIP 文件。' }
}
Add-Type -AssemblyName System.IO.Compression.FileSystem
function Assert-PackageDigest([string]$Path, [string]$Hash) {
    if ((Get-FileHash -Algorithm SHA256 -LiteralPath $Path).Hash -ne $Hash) {
        throw "文件校验失败 $([IO.Path]::GetFileName($Path))。请检查版本、用途和下载完整性。"
    }
}
function Expand-CheckedPackage([string]$Path, [string]$Into) {
    $zip = [IO.Compression.ZipFile]::OpenRead($Path)
    try {
        $prefix = $pkg.root + '/'
        $names = @{}
        $total = [long]0
        foreach ($entry in $zip.Entries) {
            $name = $entry.FullName
            $total += $entry.Length
            if (!$name.StartsWith($prefix,[StringComparison]::Ordinal) -or
                $name -match '[\\:*?"<>|\x00-\x1f]|//|(^|/)\.{1,2}(/|$)|[. ](/|$)|(^|/)(con|prn|aux|nul|com[0-9]|lpt[0-9])(\.|/|$)' -or
                $names.ContainsKey($name) -or $total -gt 1GB -or $names.Count -gt 6000 -or
                (($entry.ExternalAttributes -band 0xF0000000) -eq 0xA0000000)) {
                throw '压缩包路径、根目录、大小或重复项异常。'
            }
            $names[$name] = $true
        }
        if ($Kind -eq 'Dev' -and !$names.ContainsKey($prefix+'DEVKIT.json')) { throw '开发包缺少 DEVKIT.json。' }
        if ($Kind -eq 'Play' -and !$names.ContainsKey($prefix+'manifest.json')) { throw '游玩包缺少 manifest.json。' }
    } finally { $zip.Dispose() }
    [IO.Compression.ZipFile]::ExtractToDirectory($Path,$Into)
}
function Test-SourceContents([string]$Source) {
    $manifest = Join-Path $Source 'DEVKIT.json'
    Assert-PackageDigest $manifest $pkg.manifestSha256
    $dev = [IO.File]::ReadAllText($manifest) | ConvertFrom-Json
    if ($dev.schema -ne 1 -or $dev.project -cne $project -or $dev.kind -cne 'dev' -or
        $dev.version -cne $Version -or $dev.tag -cne $pkg.tag -or $dev.releaseCommit -cne $pkg.releaseCommit -or
        $dev.playTag -cne $release.play.tag -or $dev.playSha256 -cne $release.play.sha256) { throw '开发包和游玩包版本不对应。' }
    $hashes = @{}
    foreach ($prop in $dev.files.PSObject.Properties) { $hashes[$prop.Name] = $prop.Value }
    foreach ($file in Get-ChildItem -LiteralPath $Source -File -Recurse -Force) {
        $key = $file.FullName.Substring($Source.Length+1).Replace('\','/')
        if ($key -ceq 'DEVKIT.json') { continue }
        if (!$hashes.ContainsKey($key)) { throw "开发包混入清单外的文件 $key" }
        Assert-PackageDigest $file.FullName $hashes[$key]
        $hashes.Remove($key)
    }
    if ($hashes.Count -or @($dev.files.PSObject.Properties).Count+1 -ne $pkg.files) { throw '开发包文件缺失。' }
}

[void][IO.Directory]::CreateDirectory($parent)
$stage = Join-Path $parent ('.dow4-' + [Guid]::NewGuid().ToString('N'))
[void][IO.Directory]::CreateDirectory($stage)
try {
    $zipFile = Join-Path $stage $pkg.name
    if ($Archive) {
        [IO.File]::Copy($inputZip.FullName,$zipFile,$false)
    } else {
        [Net.ServicePointManager]::SecurityProtocol = [Net.SecurityProtocolType]::Tls12
        Invoke-WebRequest -UseBasicParsing -Uri $pkg.url -OutFile $zipFile -TimeoutSec 900
    }
    if ($Kind -eq 'Play') {
        if ((Get-Item -LiteralPath $zipFile).Length -ne $pkg.bytes) { throw '游玩 ZIP 大小不符，已停止。' }
        Assert-PackageDigest $zipFile $pkg.sha256
    }
    Expand-CheckedPackage $zipFile $stage
    $root = Join-Path $stage $pkg.root
    if ($Kind -eq 'Dev') {
        Test-SourceContents $root
    } else {
        $manifest = Join-Path $root 'manifest.json'
        Assert-PackageDigest $manifest $pkg.manifestSha256
        Assert-PackageDigest (Join-Path $root 'Coop.exe') $pkg.installerSha256
        $game = [IO.File]::ReadAllText($manifest) | ConvertFrom-Json
        if ($game.version -cne $Version -or $game.tag -cne $pkg.tag -or $game.expectedCode -cne $release.expectedCode) {
            throw '联机清单和所选版本不对应。'
        }
    }
    [IO.Directory]::Move($stage,$target)
    [PSCustomObject]@{status='download_verified';kind=$Kind;version=$Version;channel=$release.channel
        archive=(Join-Path $target $pkg.name);package=(Join-Path $target $pkg.root);installed=$false}
} finally {
    if ((Test-Path -LiteralPath $stage) -and [IO.Path]::GetDirectoryName($stage) -eq $parent -and
        [IO.Path]::GetFileName($stage) -match '^\.dow4-[0-9a-f]{32}$') {
        [IO.Directory]::Delete($stage,$true)
    }
}
