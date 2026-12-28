# 六单位合包 · 2026-12-28 幻影泰坦模型更新

> 本目录保留六单位旧版。需要新版数值和好友联机核对工具，请使用[十单位平衡版 B1](../Units-Balance-20261228/)，不要将这两份包叠装。

[仓库首页](../../README.md) · [安装说明](安装与联机.txt) · [离线打包脚本](Pack.ps1) · [六项核对入口](Check-All.cmd)

适用 Steam Windows x64 `7153.120364`，需要 BepInEx 6.0.0-be.793 IL2CPP。六个单位可以单独使用，也可以一起安装。[Friends-Units 2.2.0](../FriendsUnits/) 仍单独提供毛哥机甲、技霸炮小车、杀戮罐和塔拉辛。

| 单位 | 版本 | 生产位置 | 文件 |
| --- | --- | --- | --- |
| [特战小子](../Kommandos/) | 1.0.0 | 兽人 · 小子堡垒 | [安装文件](../Kommandos/dist/) · [核对清单](../Kommandos/SHA256SUMS.txt) |
| [坦爆小子](../Tankbustas/) | 1.1.0 | 兽人 · 小子堡垒 | [安装文件](../Tankbustas/dist/) · [核对清单](../Tankbustas/SHA256SUMS.txt) |
| [疯狂机甲](../MadDread/) | 1.0.0 | 兽人 · 废料堆 | [安装文件](../MadDread/dist/) · [核对清单](../MadDread/SHA256SUMS.txt) |
| [帝国骑士·圣骑士型](../ImperialPaladin/) | 1.0.0 | 星际战士 · 战团堡垒 | [安装文件](../ImperialPaladin/dist/) · [核对清单](../ImperialPaladin/SHA256SUMS.txt) |
| [帝国骑士·索拉利亚](../Solaria/) | 1.0.0 | 星际战士 · 战团堡垒 | [安装文件](../Solaria/dist/) · [核对清单](../Solaria/SHA256SUMS.txt) |
| [灵族幻影泰坦](../PhantomTitan/) | 1.2.0 | 星际战士 · 战团堡垒 | [安装文件](../PhantomTitan/dist/) · [核对清单](../PhantomTitan/SHA256SUMS.txt) |

## 直接安装

**只更新幻影泰坦**时，整目录替换 [PhantomTitan](../PhantomTitan/dist/BepInEx/plugins/PhantomTitan/)，同时更新核对器和清单。1.2.0 使用新的网格、贴图、头像和 DLL，其他五个单位仍沿用 12 月 27 日的版本。

下载仓库后退出游戏。把旧版同名单位目录完整移出 `BepInEx/plugins`，再把所选单位的 `dist/BepInEx` 合并到含 `DawnOfWar4.exe` 的目录。保留其他模组。无需复制 `src`、`previews` 或 `model`。不要把两个同名核对工具合并到一起。

只装部分单位时，在每个单位的 `dist` 里运行各自的核对工具。装齐六个时，可直接把游戏目录拖到本目录下的 `Check-All.cmd` 上。

## 给朋友打同一份安装包

在仓库根目录用 PowerShell 7 运行以下命令。脚本从六份已发布的 `dist` 读取文件，先核对 SHA-256，再创建 `DoW4-Units-20261228.zip`。不联网，不改游戏目录，也不覆盖已有压缩包。

```powershell
pwsh -NoProfile -File .\plugins\Units-20261227\Pack.ps1
```

全员使用同一份 ZIP，完整解压后只合并 `BepInEx` 目录。把含 `DawnOfWar4.exe` 的目录拖到压缩包解压后的 `Check-All.cmd` 上。六个工具分别保留在 `Checks` 子目录内，按顺序运行。

- 六项都通过后，比对最后一项 Solaria 的完整核对码。不同单位的核对码计算范围不同，请在相同工具之间比较。
- 原版遭遇战不要求自制图。使用自制图时，另装相同的地图与配套规则，确认所选图在通过列表中。钢铁迷宫有基础地图版本变化提示，文件核对无法判断该图的实战表现。
- 房主创建非排位私人遭遇战，每位玩家照常选择阵营和英雄。建议先用原版双人图，对照生产、战斗与下一局的生产列表。不要用于公开匹配或排位。

## 测试和构建

六个单位共有 32 个运行文件，已对照各自发布包并在独立安装副本中核对。六个核对器均通过，11 张自制图的文件符合参考版本。离线检查覆盖原版地图样本、11 张自制图的开局条件和渲染队列。单人实机记录见各单位页。**尚未实测跨电脑同步**，也未逐张进行完整对局。

维护者可用 .NET SDK 9 和 .NET 6 目标包从 `src` 重建。下例将 `$bep` 指向本机已生成 `interop` 的 BepInEx 路径。在仓库根目录执行，输出到临时目录。核对工具独立于游戏插件，`Trial.cs` 只用于调试，发行构建排除它。

```powershell
$bep = 'D:\Games\DawnOfWar4\BepInEx'
foreach ($unit in 'Kommandos','Tankbustas','MadDread','ImperialPaladin','Solaria','PhantomTitan') {
    $out = Join-Path $env:TEMP "DoW4-Units\$unit"
    dotnet build ".\plugins\$unit\src\$unit.csproj" -c Release "-p:Base=$bep" "-p:BaseOutputPath=$out\bin\" "-p:BaseIntermediateOutputPath=$out\obj\"
    if ($LASTEXITCODE) { throw $unit }
}
```

完整安装原四单位包和本次六个单位后，可运行[载具材质回归检查](../KillaKans/src/Checks/VerifySurface.ps1)并传入 `-BepInEx $bep`。检查会自动识别已安装的幻影泰坦、疯狂机甲和两种帝国骑士。
