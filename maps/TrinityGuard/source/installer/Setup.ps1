#Requires -Version 5.1
[CmdletBinding()]
param(
    [ValidateSet('Install','Check','Disable','Reduced','Full')][string]$Mode='Install',
    [string]$GameDir,
    [switch]$WaitForGame
)
$ErrorActionPreference='Stop'
Set-StrictMode -Version Latest
$expected = 'ff8ccddca8c9dd077c820900bc61629bd47875782a4caeb2ee997cc4b3fbf2a8'
$mapId = 'Highlands_PrismSite_Custom_Trinity'
$files = @('meta.json','scenario.json','battlefield.json','battleplan.json',"config\ScriptingTemplates\BaseTemplates\$($mapId)_BP_Template_01.json")
$original = @('scenario.json','battlefield.json','battleplan.json','basetemplate.json')
$package = [IO.Path]::GetFullPath($PSScriptRoot)
function Get-OathHash([string]$Path) {
    if (![IO.File]::Exists($Path)) { throw "找不到文件 $Path" }
    $stream=[IO.File]::OpenRead($Path)
    $alg=[Security.Cryptography.SHA256]::Create()
    try { return [BitConverter]::ToString($alg.ComputeHash($stream)).Replace('-','').ToLowerInvariant() }
    finally { $alg.Dispose(); $stream.Dispose() }
}
function Get-OathBytesHash([byte[]]$Bytes) {
    $alg = [Security.Cryptography.SHA256]::Create()
    try { return [BitConverter]::ToString($alg.ComputeHash($Bytes)).Replace('-','').ToLowerInvariant() }
    finally { $alg.Dispose() }
}
function Test-OathFile([string]$Path,[string]$MatchHash) {
    return [IO.File]::Exists($Path) -and (Get-OathHash $Path) -eq $MatchHash
}
function Confirm-OathFile([string]$Path,[string]$MatchHash) {
    if (!(Test-OathFile $Path $MatchHash)) { throw "文件缺失或版本不一致，请对照本次安装包检查 $Path" }
}
function Find-OathGame([string]$Location) {
    $roots = @()
    if ($Location) { $roots += $Location.Trim('"') }
    else {
        $key = 'HKLM:\SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\Steam App 2272360'
        $roots += Get-ItemPropertyValue -LiteralPath $key -Name InstallLocation -ErrorAction SilentlyContinue
        $steam = Get-ItemPropertyValue -LiteralPath 'HKCU:\Software\Valve\Steam' -Name SteamPath -ErrorAction SilentlyContinue
        if ($steam) {
            $roots += Join-Path $steam 'steamapps\common\DawnOfWar4'
            $vdf = Join-Path $steam 'steamapps\libraryfolders.vdf'
            if ([IO.File]::Exists($vdf)) {
                foreach ($line in [IO.File]::ReadLines($vdf)) {
                    if ($line -match '^\s*"path"\s+"([^"]+)"') {
                        $roots += Join-Path ($Matches[1].Replace('\\','\')) 'steamapps\common\DawnOfWar4'
                    }
                }
            }
        }
    }
    $dirs = @(foreach ($item in $roots) {
        if (!$item) { continue }
        if ([IO.File]::Exists($item) -and [IO.Path]::GetFileName($item) -eq 'DawnOfWar4.exe') { $item=[IO.Path]::GetDirectoryName($item) }
        foreach ($dir in $item,(Join-Path $item 'DawnOfWar4')) {
            if ([IO.File]::Exists((Join-Path $dir 'DawnOfWar4.exe')) -and [IO.File]::Exists((Join-Path $dir 'GameAssembly.dll'))) {
                [IO.Path]::GetFullPath($dir).TrimEnd('\')
            }
        }
    })
    $dirs=@($dirs | Sort-Object -Unique)
    if ($dirs.Count -ne 1) {
        if (!$Location -and $WaitForGame) {
            $manual=Read-Host '未能唯一定位游戏，请把含 DawnOfWar4.exe 的游戏文件夹拖入窗口，按回车'
            if ($manual) { return Find-OathGame $manual.Trim().Trim('"') }
        }
        throw '无法唯一定位 Steam 版游戏。请加 -GameDir 并指定含 DawnOfWar4.exe 的文件夹。'
    }
    return $dirs[0]
}
function Test-OathBusy {
    foreach ($p in Get-Process -Name DawnOfWar4 -ErrorAction SilentlyContinue) {
        if (!$p.Path -or $p.Path -eq "$game\DawnOfWar4.exe") { return $true }
    }
    return $false
}
function Confirm-OathClosed {
    if (Test-OathBusy) { throw '请先从主菜单退出游戏，等进程关闭后再运行。' }
}
function Confirm-OathPath([string]$Path) {
    $t=[IO.Path]::GetFullPath($Path)
    if (!$t.StartsWith($game+'\',[StringComparison]::OrdinalIgnoreCase) -or $t.Substring(2).Contains(':')) {
        throw "目标目录不正确 $t"
    }
    if ($t.Length -gt 258) { throw "路径过长，请将 Steam 库迁到较短的路径。$t" }
    while ($t -and $t -ne $game) {
        if ([IO.File]::Exists($t) -or [IO.Directory]::Exists($t)) {
            if ([IO.File]::GetAttributes($t) -band [IO.FileAttributes]::ReparsePoint) { throw "请先检查链接文件或目录 $t" }
        }
        $t=[IO.Path]::GetDirectoryName($t)
    }
}
function New-OathDir([string]$Path) {
    Confirm-OathPath $Path
    [void][IO.Directory]::CreateDirectory($Path)
}
function Get-OathStage {
    if (!$script:stage) {
        $id=(Get-Date -Format 'yyMMdd-HHmmss')+'-'+[Guid]::NewGuid().ToString('N').Substring(0,6)
        $script:stage="$game\CoopKit-backups\TG-$id"
        if (Test-Path -LiteralPath $stage) { throw '备份目录冲突，请重试。' }
        New-OathDir $stage
    }
    return $script:stage
}
function Move-OathItem([string]$From,[string]$To) {
    Confirm-OathPath $From
    Confirm-OathPath $To
    if (Test-Path -LiteralPath $To) { throw "目标已存在，已保留 $To" }
    $parent=[IO.Path]::GetDirectoryName($To)
    if ($parent -ne $game) { New-OathDir $parent }
    if ([IO.Directory]::Exists($From)) { [IO.Directory]::Move($From,$To) }
    else { [IO.File]::Move($From,$To) }
    [void]$script:changes.Add(@($From,$To))
}
function Install-OathPart([string]$Path,[string]$To,[string]$Hash) {
    Confirm-OathPath $To
    if ([IO.File]::Exists($To)) { Confirm-OathFile $To $Hash; return }
    $localFile=Join-Path (Get-OathStage) ([IO.Path]::GetFileName($Path))
    Confirm-OathPath $localFile
    [IO.File]::Copy($Path,$localFile)
    Confirm-OathFile $localFile $Hash
    Move-OathItem $localFile $To
}
function Undo-OathMoves {
    for ($i=$changes.Count-1;$i -ge 0;$i--) {
        $a=$changes[$i][1]; $z=$changes[$i][0]
        try {
            Confirm-OathPath $a
            Confirm-OathPath $z
            if ([IO.Directory]::Exists($a)) { [IO.Directory]::Move($a,$z) }
            else { [IO.File]::Move($a,$z) }
        } catch { Write-Warning "请手动查看原路径 $z 及备份 $a" }
    }
}
function Confirm-OathRuntime {
    foreach ($r in $manifest.runtime.PSObject.Properties) {
        $filePath=Join-Path $game $r.Name
        Confirm-OathPath $filePath
        Confirm-OathFile $filePath $r.Value
    }
    $ds=[IO.File]::ReadAllText("$game\doorstop_config.ini")
    if ($ds -notmatch '(?im)^\s*enabled\s*=\s*true\s*$' -or $ds -notmatch '(?im)^\s*target_assembly\s*=\s*BepInEx[\\/]core[\\/]BepInEx.Unity.IL2CPP.dll\s*$') {
        throw '当前加载器已关闭，或加载目标不同。保留了原配置，请先检查 doorstop_config.ini。'
    }
    if ([IO.File]::Exists($locale) -and [IO.File]::ReadAllText($locale) -match '(?im)^\s*LocalizeHook\s*=\s*false\s*$') {
        throw '地图本地化已被关闭。请将 BepInEx\config\narfman0.dow4.custommaps.cfg 中的 LocalizeHook 改为 true。'
    }
}
function Install-OathRuntime {
    if ([IO.File]::Exists("$game\winhttp.dll")) { Confirm-OathRuntime; return }
    foreach ($fileName in @('BepInEx','dotnet','winhttp.dll','MelonLoader','.doorstop_version','doorstop_config.ini','version.dll','dinput8.dll')) {
        if (Test-Path -LiteralPath (Join-Path $game $fileName)) { throw "检测到已有组件 $fileName，未覆盖。先确认原加载器是否完整。" }
    }
    Write-Host '正在准备随包离线加载器，首启需要生成游戏接口。'
    $tree=Join-Path (Get-OathStage) 'fresh'
    Confirm-OathPath $tree
    Add-Type -AssemblyName System.IO.Compression.FileSystem
    [IO.Compression.ZipFile]::ExtractToDirectory("$package\runtime.zip",$tree)
    [IO.File]::Move("$tree\changelog.txt","$tree\BepInEx\changelog.txt")
    [IO.File]::Copy("$package\LibCpp2IL.dll","$tree\BepInEx\core\LibCpp2IL.dll",$true)
    New-OathDir "$tree\BepInEx\config"
    $settings=@'
[Logging]
UnityLogListening = false

[Logging.Console]
Enabled = false

[IL2CPP]
UnityBaseLibrariesSource =
ScanMethodRefs = false
PreloadIL2CPPInteropAssemblies = false
'@
    [IO.File]::WriteAllText("$tree\BepInEx\config\BepInEx.cfg",$settings+[Environment]::NewLine)
    Confirm-OathClosed
    foreach ($part in @('dotnet','BepInEx','.doorstop_version','doorstop_config.ini','winhttp.dll')) {
        Move-OathItem "$tree\$part" "$game\$part"
    }
    Confirm-OathRuntime
}
function Read-OathLayout {
    $mem=New-Object IO.MemoryStream
    try {
        foreach ($fileName in $original) {
            $path="$source\$fileName"
            Confirm-OathPath $path
            if (![IO.File]::Exists($path)) { throw "首次准备没有完成，缺少 $fileName。请在退出游戏后检查 BepInEx\CoopPlateau\7153.120364\inspect.txt。" }
            $raw=[IO.File]::ReadAllText($path)
            $short=[Regex]::Replace($raw,'("(?:\\.|[^"\\])*")|[ \r\n\t]+','$1')
            $buf=[Text.Encoding]::UTF8.GetBytes($short)
            $mem.Write($buf,0,$buf.Length)
        }
        $result=$mem.ToArray()
        if ((Get-OathBytesHash $result) -ne $manifest.base) { throw '本机底图校验失败，已保留原文件。确认游戏版本和是否使用了更改底图的模组。' }
        return ,$result
    } finally { $mem.Dispose() }
}
function Expand-OathMap([string]$Dest) {
    [byte[]]$base=Read-OathLayout
    $reader=[IO.BinaryReader]::new([IO.File]::OpenRead("$package\layout.ogd"))
    try {
        if ([Text.Encoding]::ASCII.GetString($reader.ReadBytes(4)) -cne 'TG5D' -or $reader.ReadByte() -ne 1) { throw '地图配方格式错误。' }
        for ($k=0;$k -lt $files.Count;$k++) {
            $length=$reader.ReadInt32()
            if ($length -le 0 -or $length -gt 4194304) { throw '地图配方长度异常。' }
            $bytes=[byte[]]::new($length)
            $i=0
            while ($i -lt $length) {
                $v=$reader.ReadInt32()
                $amount=[Math]::Abs($v)
                if ($amount -le 0 -or $amount -gt ($length-$i)) { throw '地图配方范围异常。' }
                if ($v -lt 0) {
                    $chunk=$reader.ReadBytes($amount)
                    if ($chunk.Length -ne $amount) { throw '地图配方不完整。' }
                    [Buffer]::BlockCopy($chunk,0,$bytes,$i,$amount)
                } else {
                    $from=$reader.ReadInt32()
                    if ($from -lt 0 -or $from -gt ($base.Length-$amount)) { throw '底图范围异常。' }
                    [Buffer]::BlockCopy($base,$from,$bytes,$i,$amount)
                }
                $i+=$amount
            }
            if ((Get-OathBytesHash $bytes) -ne $manifest.outputs[$k]) { throw "本机生成的地图不同，请核对游戏版本。$($files[$k])" }
            $path=Join-Path $Dest $files[$k]
            Confirm-OathPath $path
            New-OathDir ([IO.Path]::GetDirectoryName($path))
            [IO.File]::WriteAllBytes($path,$bytes)
        }
        if ($reader.BaseStream.Position -ne $reader.BaseStream.Length) { throw '地图配方有额外内容。' }
    } finally { $reader.Dispose() }
}
function Confirm-OathTree([string]$Folder,[string[]]$Allowed) {
    if (![IO.Directory]::Exists($Folder)) { return }
    $todo=New-Object System.Collections.Stack
    $todo.Push($Folder)
    while ($todo.Count -gt 0) {
        $dir=[string]$todo.Pop()
        Confirm-OathPath $dir
        foreach ($item in [IO.Directory]::EnumerateFileSystemEntries($dir)) {
            Confirm-OathPath $item
            $rel=$item.Substring($Folder.Length+1)
            if ([IO.Directory]::Exists($item)) {
                if (!($Allowed | Where-Object { $_.StartsWith($rel+'\',[StringComparison]::OrdinalIgnoreCase) })) { throw "保留自定义目录，请先移走 $item" }
                $todo.Push($item)
            } elseif ($Allowed -notcontains $rel) { throw "保留额外文件，请先移走 $item" }
        }
    }
}
function Test-OathInstalled {
    if (!(Test-OathFile "$pluginDir\TrinityGuard.dll" $manifest.files.plugin)) { return $false }
    for ($k=0;$k -lt $files.Count;$k++) {
        if (!(Test-OathFile (Join-Path $map $files[$k]) $manifest.outputs[$k])) { return $false }
    }
    return $true
}
function Confirm-OathInstall {
    Confirm-OathRuntime
    Confirm-OathFile "$custom\DoW4CustomMaps.dll" $manifest.files.custom
    Confirm-OathFile "$pluginDir\TrinityGuard.dll" $manifest.files.plugin
    for ($k=0;$k -lt $files.Count;$k++) { Confirm-OathFile (Join-Path $map $files[$k]) $manifest.outputs[$k] }
    if ([IO.File]::Exists($probe)) { throw '布局准备插件仍在，请退出游戏后再运行一次安装。' }
    Write-Host "`n誓约高原 · 三原体围城" -ForegroundColor White
    Write-Host "地图 5 项、三原体围城插件、自定义地图插件、加载器关键组件通过核对。" -ForegroundColor Green
    Write-Host "联机码  $($manifest.code)" -ForegroundColor Cyan
    Write-Host '请四人核对联机码并使用私人房间。其他模组、网络延迟和实际联机同步不在此核对范围。'
}
function Confirm-OathGameFolders {
    foreach ($path in @($custom,$map,$pluginDir,$probe,$source,$locale,$effects,"$game\doorstop_config.ini")) {
        Confirm-OathPath $path
    }
    foreach ($name in $files) { Confirm-OathPath (Join-Path $map $name) }
    Confirm-OathTree $map $files
    Confirm-OathTree $pluginDir @('TrinityGuard.dll')
}
function Get-OathOtherPlugins {
    $found=@()
    if (!(Test-Path -LiteralPath $plugins)) { return }
    $todo=New-Object System.Collections.Stack
    $todo.Push($plugins)
    while ($todo.Count -gt 0) {
        $folder=[string]$todo.Pop()
        foreach ($entry in [IO.Directory]::EnumerateFileSystemEntries($folder)) {
            if ([IO.File]::GetAttributes($entry) -band [IO.FileAttributes]::ReparsePoint) { Write-Warning "跳过链接 $entry"; continue }
            if ([IO.Directory]::Exists($entry)) { $todo.Push($entry); continue }
            if ($entry -notlike '*.dll' -or $entry -in @("$pluginDir\TrinityGuard.dll","$custom\DoW4CustomMaps.dll",$probe)) { continue }
            $baseName=[IO.Path]::GetFileName($entry)
            if ($baseName -in @('TrinityGuard.dll','OathLab.dll','DoW4CustomMaps.dll','FourFront.dll','AshTrace.dll')) {
                throw "存在同名或会影响席位的测试插件，已保留。请核对 $entry"
            }
            if ($baseName -eq 'DefenseRead.dll' -and !(Test-OathFile $entry $manifest.files.reader)) { throw "布局工具版本冲突 $entry" }
            $found+=$baseName
        }
    }
    if ($found.Count) { Write-Host ('本机另有插件，未做改动  '+($found -join '  ')) -ForegroundColor DarkYellow }
}
function Backup-OathCurrent {
    if (Test-Path -LiteralPath $map) { Move-OathItem $map (Join-Path (Get-OathStage) 'prior-map') }
    if (Test-Path -LiteralPath $pluginDir) { Move-OathItem $pluginDir (Join-Path (Get-OathStage) 'prior-plugin') }
}
function Save-OathEffects([int]$value) {
    $settings="[LocalDisplay]"+[Environment]::NewLine+"Projection = $value"
    if ([IO.File]::Exists($effects)) {
        $settings=[IO.File]::ReadAllText($effects)
        if ($settings -notmatch '(?im)^[ \t]*Projection[ \t]*=[ \t]*[012][ \t]*\r?$') { throw '投影设置已被编辑。请在配置文件中直接设置 Projection。' }
        $settings=[regex]::Replace($settings,'(?im)^[ \t]*Projection[ \t]*=[ \t]*[012][ \t]*',"Projection = $value")
        Move-OathItem $effects (Join-Path (Get-OathStage) 'prior.cfg')
    }
    $p=Join-Path (Get-OathStage) 'local.cfg'
    [IO.File]::WriteAllText($p,$settings)
    Move-OathItem $p $effects
    if ($value -eq 1) { Write-Host '已改为仅染色，关闭流动粒子。只影响本机画面。' }
    else { Write-Host '已恢复敌军染色和流动粒子。只影响本机画面。' }
}
function Start-OathPreparation {
    if ([IO.File]::Exists("$source\ready.txt")) { return $true }
    if ([IO.Directory]::Exists($source)) {
        foreach ($part in $original+@('ready.txt','inspect.txt')) { Confirm-OathPath "$source\$part" }
    }
    Install-OathPart "$package\DefenseRead.dll" $probe $manifest.files.reader
    Write-Host '首次准备  现在请从 Steam 正常启动游戏，进入主菜单后正常退出。' -ForegroundColor Yellow
    Write-Host '本次只读取已安装游戏的底图。第一次启动生成接口可能需要几分钟，暂时还看不到三原体围城。'
    $script:changes.Clear()
    if ($WaitForGame) {
        Write-Host '让本窗口保持打开，退出游戏后会自动完成。窗口若已关闭，再运行一次安装即可。'
        $limit=[DateTime]::UtcNow.AddMinutes(14)
        $started=$false
        while ([DateTime]::UtcNow -lt $limit) {
            if (Test-OathBusy) { $started=$true }
            elseif ([IO.File]::Exists("$source\ready.txt")) { return $true }
            elseif ($started) { break }
            Start-Sleep -Seconds 2
        }
    }
    Write-Host '准备阶段尚未结束。请在到达游戏主菜单并退出后重新运行安装。'
    return $false
}
function Invoke-OathMain {
    if ($Mode -ne 'Check') { Confirm-OathClosed }
    Confirm-OathGameFolders
    if ($Mode -eq 'Disable') {
        Backup-OathCurrent
        if (Test-OathFile $probe $manifest.files.reader) { Move-OathItem $probe (Join-Path (Get-OathStage) 'DefenseRead.off') }
        Write-Host '本图及选牌插件已停用，保留其他地图、共享加载器和本地底图。再次安装即可恢复本版。'
        return
    }
    $vpath=Join-Path ([IO.Path]::GetDirectoryName($game)) 'version.txt'
    if (![IO.File]::Exists($vpath) -or [IO.File]::ReadAllLines($vpath)[0].Trim() -cne $manifest.build) {
        throw "当前游戏版本不在验证范围内，需要 $($manifest.build)。"
    }
    Get-OathOtherPlugins
    if ($Mode -eq 'Check') { Confirm-OathInstall; return }
    if ($Mode -in @('Reduced','Full')) {
        Confirm-OathFile "$pluginDir\TrinityGuard.dll" $manifest.files.plugin
        if ($Mode -eq 'Full') { Save-OathEffects 2 } else { Save-OathEffects 1 }
        return
    }
    Install-OathRuntime
    Install-OathPart "$package\DoW4CustomMaps.dll" "$custom\DoW4CustomMaps.dll" $manifest.files.custom
    if (![IO.File]::Exists("$custom\LICENSE")) { Install-OathPart "$package\LICENSE" "$custom\LICENSE" $manifest.files.license }
    if (!(Test-OathInstalled)) {
        if (!(Start-OathPreparation)) { $script:incomplete=$true; return }
        Confirm-OathClosed
        Confirm-OathGameFolders
        Confirm-OathRuntime
        $temp=Get-OathStage
        Write-Host '正在组合本机底图，核对四人席位、二十波和三原体围城插件的文件版本。'
        Expand-OathMap "$temp\new-map"
        New-OathDir "$temp\new-plugin"
        [IO.File]::Copy("$package\TrinityGuard.dll","$temp\new-plugin\TrinityGuard.dll")
        Confirm-OathFile "$temp\new-plugin\TrinityGuard.dll" $manifest.files.plugin
        Confirm-OathClosed
        Backup-OathCurrent
        Move-OathItem "$temp\new-map" $map
        Move-OathItem "$temp\new-plugin" $pluginDir
    }
    if ([IO.File]::Exists($probe)) {
        Confirm-OathFile $probe $manifest.files.reader
        Move-OathItem $probe (Join-Path (Get-OathStage) 'DefenseRead.off')
    }
    Confirm-OathInstall
    Write-Host '安装完成。下次进入游戏，选择防御模式下的「誓约高原 · 三原体围城」。' -ForegroundColor Green
}
$stage=''
$changes=New-Object System.Collections.ArrayList
$incomplete=$false
try {
    Confirm-OathFile "$package\manifest.json" $expected
    $manifest=([IO.File]::ReadAllText("$package\manifest.json") | ConvertFrom-Json)
    $hashes=@($manifest.build,$manifest.base,$manifest.files.custom,$manifest.files.plugin)+@($manifest.outputs)
    $key=(Get-OathBytesHash ([Text.Encoding]::UTF8.GetBytes(($hashes -join '|')))).ToUpperInvariant()
    $code='TG5-'+$key.Substring(0,4)+'-'+$key.Substring(4,4)+'-'+$key.Substring(8,4)
    if ($manifest.code -cne $code -or $manifest.outputs.Count -ne 5) { throw '安装包清单不完整。请重新解压。' }
    if ($Mode -eq 'Install') {
        $payload=@{runtime='runtime.zip'; lib='LibCpp2IL.dll'; custom='DoW4CustomMaps.dll'; license='LICENSE'; plugin='TrinityGuard.dll'; reader='DefenseRead.dll'; delta='layout.ogd'}
        foreach ($k in $payload.Keys) { Confirm-OathFile (Join-Path $package $payload[$k]) $manifest.files.$k }
    }
    $game=Find-OathGame $GameDir
    if ([IO.File]::GetAttributes($game) -band [IO.FileAttributes]::ReparsePoint) { throw '请使用游戏目录的真实路径。' }
    if ($package.StartsWith($game+'\',[StringComparison]::OrdinalIgnoreCase)) { throw '请先把整个安装包解压到游戏目录之外。' }
    Write-Host "已定位  $game"
    $bep="$game\BepInEx"
    $plugins="$bep\plugins"
    $custom="$plugins\DoW4CustomMaps"
    $map="$custom\maps\$mapId"
    $pluginDir="$plugins\TrinityGuard"
    $probe="$plugins\OathSetup\DefenseRead.dll"
    $source="$bep\CoopPlateau\7153.120364"
    $locale="$bep\config\narfman0.dow4.custommaps.cfg"
    $effects="$bep\config\local.dow4.trinity.guard.cfg"
    Invoke-OathMain
    if ($stage -and [IO.Directory]::Exists($stage) -and [IO.Directory]::GetFileSystemEntries($stage).Length -gt 0) {
        Write-Host "保留目录  $stage"
    }
    if ($incomplete) { exit 3 }
    exit 0
} catch {
    $why=$_.Exception.Message
    $at=$_.InvocationInfo.ScriptLineNumber
    if ($changes.Count -gt 0) {
        Write-Warning '本次操作中断，正在还原已移动的文件。'
        Undo-OathMoves
    }
    Write-Host "未完成  $why  （第 $at 行）" -ForegroundColor Red
    if ($stage) { Write-Host "备份与检查目录  $stage" }
    exit 1
}
