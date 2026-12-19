#requires -Version 5.1
[CmdletBinding()]
param(
    [Parameter(Position=0)][string]$GameDir,
    [string]$LogDir = (Join-Path $env:USERPROFILE 'AppData\LocalLow\KingArt GmbH\DawnOfWar4'),
    [switch]$Details
)
$ErrorActionPreference = 'Stop'
$script:incomplete = $false
$culture = [Globalization.CultureInfo]::InvariantCulture

function Find-DowFolder([string]$Candidate) {
    if (-not $Candidate -or $Candidate -match '^\\\\') { return }
    foreach ($sub in @('', 'DawnOfWar4', 'DawnOfWar4\DawnOfWar4', 'steamapps\common\DawnOfWar4\DawnOfWar4')) {
        $dir = [IO.Path]::Combine($Candidate,$sub)
        if ([IO.File]::Exists([IO.Path]::Combine($dir,'DawnOfWar4.exe'))) {
            return [IO.Path]::GetFullPath($dir).TrimEnd('\')
        }
    }
}

function Resolve-DowRoot {
    if ($GameDir) { return Find-DowFolder $GameDir }
    $steam = @()
    foreach ($key in @('HKCU:\Software\Valve\Steam','HKLM:\SOFTWARE\WOW6432Node\Valve\Steam','HKLM:\SOFTWARE\Valve\Steam')) {
        $entry = Get-ItemProperty -LiteralPath $key -ErrorAction SilentlyContinue
        if ($entry.SteamPath) { $steam += $entry.SteamPath }
        if ($entry.InstallPath) { $steam += $entry.InstallPath }
    }
    $steam += [IO.Path]::Combine([Environment]::GetEnvironmentVariable('ProgramFiles(x86)'),'Steam')
    $roots = @('E:\Program Files (x86)') + $steam
    foreach ($folder in ($steam | Sort-Object -Unique)) {
        if ($folder -match '^\\\\') { continue }
        $vdf = [IO.Path]::Combine($folder,'steamapps','libraryfolders.vdf')
        if (-not [IO.File]::Exists($vdf)) { continue }
        foreach ($line in [IO.File]::ReadLines($vdf)) {
            if ($line -match '^\s*"(?:path|\d+)"\s*"([^"]+)"') {
                $roots += $Matches[1].Replace('\\','\')
            }
        }
    }
    foreach ($candidate in $roots) {
        $found = Find-DowFolder $candidate
        if ($found) { return $found }
    }
}

function Get-DowDataHash([string]$Text) {
    $sha = [Security.Cryptography.SHA256]::Create()
    try { return [BitConverter]::ToString($sha.ComputeHash([Text.Encoding]::UTF8.GetBytes($Text))).Replace('-','') }
    finally { $sha.Dispose() }
}

function Get-DowFileHash([string]$Path) {
    if (-not [IO.File]::Exists($Path)) { return '缺少文件' }
    try {
        $stream = [IO.File]::OpenRead($Path)
        try {
            $sha = [Security.Cryptography.SHA256]::Create()
            try { return [BitConverter]::ToString($sha.ComputeHash($stream)).Replace('-','') }
            finally { $sha.Dispose() }
        } finally { $stream.Dispose() }
    } catch { $script:incomplete = $true; return '无法读取' }
}

function Format-DowHash([string]$Hash) {
    if (-not $Details -and $Hash.Length -eq 64) { return $Hash.Substring(0,16) }
    return $Hash
}

function Show-DowMap([IO.DirectoryInfo]$Folder) {
    $id = $Folder.Name
    $label = switch ($id) {
        'Highlands_PrismSite_Custom_Defense4P20W' {'失落高原 · 狮王降临 · 四人守城'}
        'HiveCity_Manufactorum_Custom_SinglePass_8P' {'仅中路 4v4 · 钢铁熔炉 V2'}
        'HiveCity_Manufactorum_Custom_SinglePass_6P' {'仅中路 3v3 · 钢铁熔炉 V2'}
        'HiveCity_Manufactorum_Custom_MidRich_4P' {'仅中路 2v2 多资源'}
        'HiveCity_Manufactorum_Custom_MidRich_6P' {'仅中路 3v3 多资源'}
        default { $id }
    }
    $records = [Collections.Generic.List[string]]::new()
    $invalid = $false
    $files = @(Get-ChildItem -LiteralPath $Folder.FullName -Filter '*.json' -Recurse -File -Force)
    foreach ($file in $files) {
        $relative = $file.FullName.Substring($Folder.FullName.Length+1).Replace('\','/').ToLowerInvariant()
        $h = Get-DowFileHash $file.FullName
        if ($h.Length -ne 64) { $invalid=$true }
        $records.Add($relative + ' ' + $h)
    }
    foreach ($expected in @('scenario.json','battlefield.json','battleplan.json')) {
        if (-not [IO.File]::Exists([IO.Path]::Combine($Folder.FullName,$expected))) { $invalid=$true }
    }
    $records.Sort([StringComparer]::Ordinal)
    $display = '缺少主要文件或读取失败'
    if ($invalid) { $script:incomplete=$true }
    else {
        $manifest = $id.ToLowerInvariant() + [char]10 + [string]::Join([char]10,$records.ToArray())
        $display = Format-DowHash (Get-DowDataHash $manifest)
    }
    Write-Output ('  {0}    {1}    {2} 个 JSON' -f $display,$label,$files.Count)
    if ($Details) {
        Write-Output ('    maps/' + $id)
        foreach ($record in $records) { Write-Output ('    ' + $record) }
    }
}

function Show-DowFiles([string]$Root) {
    $versionFile = [IO.Path]::Combine($Root,'..','version.txt')
    if (-not [IO.File]::Exists($versionFile)) { $versionFile = [IO.Path]::Combine($Root,'version.txt') }
    $version = '未找到版本文件'
    if ([IO.File]::Exists($versionFile)) {
        $version = ([IO.File]::ReadAllText($versionFile).Trim() -split '\r?\n')[0]
        if ($version -notmatch '^[0-9][0-9A-Za-z._ -]{0,80}$') { $version='格式无法识别' }
    } else { $script:incomplete=$true }
    $gameHash = Get-DowFileHash $versionFile
    Write-Output ('游戏版本    {0}    版本文件 {1}' -f $version,(Format-DowHash $gameHash))
    $door = [IO.Path]::Combine($Root,'doorstop_config.ini')
    if ([IO.File]::Exists($door)) {
        $contents=[IO.File]::ReadAllText($door)
        if ($contents -match '(?im)^\s*enabled\s*=\s*false\b') {
            Write-Output '提示：Doorstop 已停用，目录中的插件可能不会加载。'
        }
    }
    $bep = [IO.Path]::Combine($Root,'BepInEx')
    $plugins = [IO.Path]::Combine($bep,'plugins')
    if (-not [IO.Directory]::Exists($plugins)) {
        Write-Output '未找到 BepInEx 插件目录。'
        $script:incomplete=$true
        return
    }
    $dlls = @(Get-ChildItem -LiteralPath $plugins -Filter '*.dll' -Recurse -File | Sort-Object Name)
    $loaders = @($dlls | Where-Object Name -eq 'DoW4CustomMaps.dll')
    Write-Output '地图插件和配置'
    if ($loaders.Count -ne 1) {
        Write-Output ('  警告：找到 {0} 个 DoW4CustomMaps.dll，预期为 1 个。' -f $loaders.Count)
        $script:incomplete=$true
    }
    foreach ($loader in $loaders) {
        $hash = Get-DowFileHash $loader.FullName
        Write-Output ('  {0}    DoW4CustomMaps.dll' -f (Format-DowHash $hash))
    }
    $cfg = [IO.Path]::Combine($bep,'config','narfman0.dow4.custommaps.cfg')
    Write-Output ('  {0}    地图插件配置（含标题和诊断开关，仅供排查）' -f (Format-DowHash (Get-DowFileHash $cfg)))
    $mapsRoot = [IO.Path]::Combine($plugins,'DoW4CustomMaps')
    if ($loaders.Count -eq 1) { $mapsRoot=$loaders[0].DirectoryName }
    $maps = [IO.Path]::Combine($mapsRoot,'maps')
    $recipes = [IO.Path]::Combine($mapsRoot,'recipes')
    Write-Output '按地图比对（包含子目录模板和 meta.json）'
    $count=0
    if ([IO.Directory]::Exists($maps)) {
        foreach ($folder in (Get-ChildItem -LiteralPath $maps -Directory | Sort-Object Name)) {
            Show-DowMap $folder
            $count++
        }
    }
    if ($count -eq 0) { Write-Output '  未找到已展开的地图。' }
    Write-Output '配方地图（使用该配方时再比对）'
    $count=0
    if ([IO.Directory]::Exists($recipes)) {
        foreach ($file in (Get-ChildItem -LiteralPath $recipes -File -Recurse -Filter '*.json' | Sort-Object Name)) {
            $name=$file.FullName.Substring($recipes.Length+1).Replace('\','/')
            Write-Output ('  {0}    {1}' -f (Format-DowHash (Get-DowFileHash $file.FullName)),$name)
            $count++
        }
    }
    if ($count -eq 0) { Write-Output '  未找到配方。' }
    $draft = @($dlls | Where-Object Name -eq 'PlateauDraft.dll')
    Write-Output '本图选牌插件（四人必须一致）'
    if ($draft.Count -ne 1) {
        Write-Output ('  发现 {0} 份 PlateauDraft.dll。应安装且仅保留一份。' -f $draft.Count)
        $script:incomplete=$true
    } else {
        $actual = Get-DowFileHash $draft[0].FullName
        $expected = Get-DowFileHash ([IO.Path]::Combine($PSScriptRoot,'PlateauDraft.dll'))
        Write-Output ('  {0}    PlateauDraft.dll' -f (Format-DowHash $actual))
        if ($actual -ne $expected) {
            $script:incomplete=$true
            Write-Output '  与本包不一致，请先运行「应用波次」。'
        }
    }
    $local = @('CoopRender.dll','CoopVfx.dll','CoopMeter.dll')
    Write-Output '其他插件或依赖（可能修改规则的插件也要与房主核对）'
    $other = @($dlls | Where-Object {$_.Name -notin $local -and $_.Name -notin @('DoW4CustomMaps.dll','PlateauDraft.dll')})
    if (!$other.Count) { Write-Output '  无' }
    foreach ($file in $other) { Write-Output ('  {0}    {1}' -f (Format-DowHash (Get-DowFileHash $file.FullName)),$file.Name) }
    $opts = @($dlls | Where-Object {$_.Name -in $local} | ForEach-Object Name)
    if (!$opts.Count) { $opts=@('无') }
    Write-Output ('仅本机画面、特效日志或采样插件，可各自选择    ' + ($opts -join '、'))
    if ([IO.Directory]::Exists([IO.Path]::Combine($maps,'Highlands_PrismSite_Custom_Defense4P20W_Dev')) -or @($dlls | Where-Object Name -eq 'AshTrace.dll').Count -gt 0) {
        $script:incomplete=$true
        Write-Output '发现演练文件。请先退出游戏并运行「应用波次」，再开始正常联机。'
    }
    $vfx=[IO.Path]::Combine($bep,'config','local.dow4.plateau.draft.cfg')
    $mode=2
    if ([IO.File]::Exists($vfx)) {
        $localDisplay=$false
        foreach ($line in [IO.File]::ReadLines($vfx)) {
            if ($line -match '^\s*\[') { $localDisplay=($line.Trim() -eq '[LocalDisplay]') }
            if ($localDisplay -and $line -match '^\s*Projection\s*=\s*([012])\s*$') { $mode=[int]$Matches[1] }
        }
    }
    Write-Output ('本机敌军投影设置    ' + @('关闭','仅染色','染色和流动粒子')[$mode] + '    可与队友不同')
    $sessionLog=[IO.Path]::Combine($bep,'LogOutput.log')
    if ([IO.File]::Exists($sessionLog)) {
        try {
            $seen=$false
            $tint=$false
            $particles=$false
            $fallback=$false
            $warning=$false
            foreach ($line in (Get-Content -LiteralPath $sessionLog -Tail 6000 -Encoding UTF8)) {
                if ($line -notmatch 'Plateau Draft\]') {continue}
                if ($line.Contains('PD3 linked at tick')) { $seen=$true }
                if ($line.Contains('PD3 projection attached') -and $line -match 'meshes=[1-9]') { $tint=$true }
                if ($line.Contains('PD3 visible particle pass active')) { $particles=$true }
                if ($line.Contains('Artwork fallback')) { $fallback=$true }
                if ($line -match 'PD3 inactive|Local projection:|Display error|VFX unavailable') { $warning=$true }
            }
            if ($seen) {
                $parts=@('选牌逻辑')
                if ($tint) { $parts+='装甲染色' }
                if ($particles) { $parts+='流动粒子' }
                Write-Output ('最近一次启动的日志已记录    ' + ($parts -join '、'))
            }
            if ($fallback) {Write-Output '最近日志提示纹理解码失败，请检查选牌插件版本。'}
            if ($warning) {Write-Output '最近日志有选牌或投影报错。可以单独关闭投影后排查。'}
        } catch {Write-Output '最近的插件日志暂不可读。'}
    }
}

function Read-DowSamples([string]$Path) {
    $rows = [Collections.Generic.List[object]]::new()
    $previousId=$null
    $lastTime=-1.0
    $stream=[IO.File]::Open($Path,[IO.FileMode]::Open,[IO.FileAccess]::Read,([IO.FileShare]::ReadWrite -bor [IO.FileShare]::Delete))
    try {
        $reader=[IO.StreamReader]::new($stream,[Text.Encoding]::UTF8,$true)
        try {
            while (($line=$reader.ReadLine()) -ne $null) {
                if (!$line.Contains('"AvgFramerate"') -or !$line.Contains('"IsSynchronizing"')) { continue }
                $start=$line.IndexOf('{')
                $end=$line.LastIndexOf('}')
                if ($start -lt 0 -or $end -le $start) { continue }
                try {
                    $sample = ConvertFrom-Json -InputObject $line.Substring($start,$end-$start+1) -ErrorAction Stop
                    if ($null -eq $sample.MissionGameTime -or $null -eq $sample.AvgPing -or $null -eq $sample.AvgFramerate) { continue }
                    $second=[Convert]::ToDouble($sample.MissionGameTime,$culture)
                    $ping=[Convert]::ToDouble($sample.AvgPing,$culture)
                    $fps=[Convert]::ToDouble($sample.AvgFramerate,$culture)
                    $sync=[Convert]::ToBoolean($sample.IsSynchronizing,$culture)
                    if ($second -lt 0 -or $fps -lt 0 -or $ping -lt 0 -or [double]::IsNaN($second+$fps+$ping) -or [double]::IsInfinity($second+$fps+$ping)) { continue }
                } catch { continue }
                $id=[string]$sample.GameSessionId
                if (($id -and $previousId -and $id -ne $previousId) -or ($second -lt ($lastTime-1))) { $rows.Clear() }
                $previousId=$id
                $lastTime=$second
                $rows.Add([pscustomobject]@{Second=$second; Ping=$ping; FPS=$fps; Sync=$sync})
            }
        } finally { $reader.Dispose() }
    } finally { $stream.Dispose() }
    return $rows.ToArray()
}

function Show-DowInterval([string]$Label,[object[]]$Samples) {
    if (!$Samples.Count) { Write-Output ("  $Label    无采样"); return }
    $sumFPS=0.0
    $sumPing=0.0
    $synchronizing=0
    foreach ($row in $Samples) {
        $sumFPS+=$row.FPS
        $sumPing+=$row.Ping
        if ($row.Sync) { $synchronizing++ }
    }
    Write-Output ('  {0}    {1:N1} FPS    {2:N1} ms    同步中 {3}/{4} 个采样' -f $Label,($sumFPS/$Samples.Count),($sumPing/$Samples.Count),$synchronizing,$Samples.Count)
}

function Show-DowNetwork {
    Write-Output ''
    Write-Output '最近一局有网络采样的对战'
    foreach ($name in @('Player.log','Player-prev.log')) {
        $file=[IO.Path]::Combine($LogDir,$name)
        if (-not [IO.File]::Exists($file)) { continue }
        try { $rows=@(Read-DowSamples $file) }
        catch { Write-Output ("  $name 暂时无法读取。"); continue }
        if (!$rows.Count) { continue }
        $end=$rows[-1].Second
        Write-Output ('  来自 {0}，对局内采样时间 {1:N1} 至 {2:N1} 分钟。' -f $name,($rows[0].Second/60),($end/60))
        Show-DowInterval '开场十分钟  ' @($rows | Where-Object {$_.Second -le 600})
        Show-DowInterval '末尾十分钟  ' @($rows | Where-Object {$_.Second -gt ($end-600) -or $end -le 600})
        Show-DowInterval '全部采样    ' $rows
        if ($end -lt 1200) { Write-Output '  对局不足 20 分钟，首尾统计时段有重叠。' }
        Write-Output '  帧率和延迟为采样均值。同步中为 IsSynchronizing 为真的采样数，不能据此判断实际断线次数或排除采样间的卡顿。'
        return
    }
    Write-Output '  两份日志中未找到完整网络采样。可在联机对战结束后立即再查。'
}

try {
    Write-Output '战争黎明 IV 联机自检   只读本机，不上传数据'
    Write-Output '请与房主核对游戏版本、地图插件、所选地图内容码和其他改规则插件。文件一致也不能保证联机一定同步。'
    if ($Details) { Write-Output '内容码为 SHA-256，详细模式列出各地图文件。' }
    else { Write-Output '内容码显示 SHA-256 前 16 位，使用 -Details 可查看完整值。' }
    Write-Output ''
    $root=Resolve-DowRoot
    if ($root) { Show-DowFiles $root }
    else {
        Write-Output '没有找到 DawnOfWar4.exe。可将所在目录拖到 CoopCheck.cmd，或传入 -GameDir 参数。'
        $script:incomplete=$true
    }
} catch {
    Write-Output '部分游戏文件无法读取。请核对游戏目录和文件权限。'
    $script:incomplete=$true
}
try { Show-DowNetwork } catch { Write-Output '日志统计暂不可用。' }
if ($script:incomplete) { exit 1 }
exit 0
