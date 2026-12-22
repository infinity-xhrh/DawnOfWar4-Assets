# 原体试兵场 · 三位忠嗣

**Primarch Atelier 1.4.0**　·　单人四波防御　·　Steam 7153.120364

![三位原体的兵牌画像](../../assets/Primarchs/Previews/三位原体-并排头像.png)

只影响「小规模冲突 → 对战类型 → 防御 → 原体试兵场 · 三位忠嗣」中玩家一的三个指定角色。保留玩家一的星际战士席位。末波的原版狮王仍然持盾。进入对局后会正常记录小规模冲突进度。

| 基里曼 | 圣吉列斯 | 察合台可汗 |
| --- | --- | --- |
| ![动力拳迎击](../../assets/Primarchs/Previews/G-demo-I31.png) | ![长剑斜接](../../assets/Primarchs/Previews/S-demo-I31.png) | ![弯刀低位迎击](../../assets/Primarchs/Previews/K-demo-I31.png) |
| 左手以动力拳迎击，右手留出剑路 | 空手向侧后收回，用剑斜接，行军时收翼 | 左手扶刀鞘，右手低位横刀，披风随腰转动 |

上表为自编第八段动作的离线定格。游戏内依据原生挂点实时调整双臂，伤害、碰撞、技能、语音和命中时序仍由原版单位决定。快速混合动作可能漏判，部分瞬时刃光仍沿用原轨迹。正式四人守城图未改。

[图文说明](使用说明.md)　·　[编译与验证](source/编译与验证.md)　·　[三维检阅页生成方法](../../tools/primarchs/)　·　[九套战斗方案](../../assets/Primarchs/三位原体-战斗方案.md)

## 从源码验证

本分支提供 1.4.0 源码、发行清单和脚本。仓库目录中无编译好的 DLL。直接看兵模和动作只需要生成检阅页。运行游戏另需本地安装的游戏、BepInEx IL2CPP、DoW4CustomMaps、对应版本的底图缓存，以及 Python 3.9 或以上版本。

在本目录打开 PowerShell，按本机路径设置游戏目录。编译需要 .NET SDK、.NET 6 引用程序集和已经初始化的游戏互操作程序集。

```powershell
$gameRoot = 'D:\SteamLibrary\steamapps\common\DawnOfWar4'
$scratch = Join-Path ([IO.Path]::GetTempPath()) ('Atelier-' + [guid]::NewGuid().ToString('N'))
.\source\Build.ps1 -Game $gameRoot -Destination $scratch -Test
$dll = Join-Path $scratch 'out\PrimarchAtelier.dll'
$manifest = Get-Content -LiteralPath '.\manifest.json' -Raw -Encoding UTF8 | ConvertFrom-Json
if ((Get-FileHash -LiteralPath $dll -Algorithm SHA256).Hash -ne $manifest.files.'PrimarchAtelier.dll') {
    throw 'Different build. Keep the release manifest intact.'
}
```

测试在新建的临时目录执行，不安装插件。若摘要一致，先把本目录复制到独立安装目录，再将验证过的 DLL 放在副本中 manifest.json 旁，按[说明](使用说明.md)校验、安装或回退。编译器和依赖版本变化可能改变摘要，请保留发行校验。

## 验证范围

五轮实机迭代和一次补验均通过四波单人地图。补验使用带取景和姿态记录的测试构建。游玩包移除记录工具后，另做了源码复编、动作、资源回收和地图发现检查，未用精简版重新通关或测试联机。

历史版本的 [1.3.0 安装包](https://github.com/infinity-xhrh/DawnOfWar4-Assets/releases/download/assets-2026.12.19/PrimarchAtelier-1.3.0.zip) 和 [旧版截图](previews/) 仍保留供对照。
