# 战场渲染插件 CoopRender

面向 Windows《战争黎明 IV》7153.120364 和本机 BepInEx 6 IL2CPP。三个插件合在一个 `CoopRender.dll` 中，分别用配置开关控制。多人游戏各台电脑可以使用不同的本地画质设置。

## 下载与安装

[完整优化包](https://github.com/infinity-xhrh/DawnOfWar4-Assets/releases/download/assets-2026.12.19/CoopRender-7153.zip)　·　[仅下载 CoopRender.dll](https://raw.githubusercontent.com/infinity-xhrh/DawnOfWar4-Assets/main/PerfPack/dist/CoopRender.dll)　·　[仅下载 CoopVfx.dll](https://raw.githubusercontent.com/infinity-xhrh/DawnOfWar4-Assets/main/PerfPack/dist/CoopVfx.dll)　·　[校验值](dist/SHA256SUMS.txt)

适用游戏版本 7153.120364，需先安装匹配的 BepInEx IL2CPP。退出游戏，检查 BepInEx/plugins 下有无同名 DLL。若需要更新，请先将已有文件备份到插件目录之外，再把 dist 中需要的文件放进 BepInEx/plugins/CoopKit。停用时退出游戏，把这两个文件移出插件目录即可。同一插件只保留一份。

两个 DLL 均可选用。CoopRender 调整画质，CoopVfx 管理特效开销，默认设置见下文。实际帧率取决于硬件、分辨率和同屏单位数量。它们不调整出兵、资源或选牌逻辑，也不保证消除联机不同步。

## 三个开关

配置位于游戏的 `BepInEx/config` 目录。初次加载会生成 `.cfg` 文件。在对应文件的 `[Render]` 下，把 `Enabled = true` 改成 `Enabled = false` 就能单独关闭该项。

| 插件 | 配置文件 | 默认效果 |
|---|---|---|
| RTS Scale | `local.dow4.rtsscale.cfg` | 战场相机请求按原宽高的 67% 渲染，再放大到输出尺寸。画面细节会变软。 |
| RTS Shadows | `local.dow4.rtsshadows.cfg` | 关闭实时阴影贴图、接触阴影和屏幕空间阴影，光照层次会减少。 |
| RTS Post | `local.dow4.rtspost.cfg` | 使用 SMAA 时调到低档，关闭运动模糊、景深、色差、胶片颗粒、屏幕镜头光斑和扭曲。 |

第一项的 `Percent = 67` 为线性缩放百分比，可填 50 到 100 的整数。若 67% 偏糊，试试 75 或 80。若摄像机已经允许动态分辨率、DLSS 或 FSR2，插件会跳过缩放。画质选项建议在进对局前调好。HDRP 分辨率策略由渲染管线共享，对局期间其他已开启动态分辨率的相机也可能使用这一比例。

## 同一局切换

在 `BepInEx/config` 下放一个名为 `coop-vanilla.flag` 的空文件可暂时停用以上三项。移走这个文件即可重新启用。战场相机运行满 10 秒且至少 60 帧后，插件约每 0.9 秒检查一次。若暂停游戏时相机不更新，需恢复后再看结果。

查看 `BepInEx/LogOutput.log` 的 `RTS Scale` 记录。出现 `Mode VANILLA` 表示读取到恢复开关。`Mode OPTIMIZED` 表示使用当前配置。`Camera=CAM_Ingame_RTS` 行给出请求的设置，`RTS output` 行显示相机输出尺寸和实际读回的配置。输出尺寸可以保持不变。缩放到 67% 时，理论目标像素数约为原来的 45%。实际帧率提升取决于 GPU、CPU、场面和帧率上限。

## 恢复与限制

退出游戏后，从 `BepInEx/plugins` 中移走 `CoopRender.dll` 可卸载整套插件。配置文件可保留。不需要移动自定义地图插件。插件仅对指定游戏版本和战场相机启用，离开对局后恢复本次接管的设置。切换分辨率或抗锯齿前可先临时停用，避免同时修改相同设置。

插件观察本地对战、联网对战、回放开始和离开事件，在战场相机更新后调整画面。不会改游戏速度、模拟步长、单位、命令、网络协议、同步检查或帧率上限。CPU 模拟瓶颈、其他电脑落后、网络波动或真实状态分歧需要另外排查。

## 可选的特效插件 CoopVfx

`dist/CoopVfx.dll` 可单独安装和移走，与画质插件共用临时停用文件 `coop-vanilla.flag`。进入战场后约 10 秒开始工作。配置保存在 `BepInEx/config/local.dow4.coopvfx.cfg`。

| `[VFX]` 配置项 | 默认值 | 说明 |
|---|---|---|
| `Enabled` | true | 整个特效插件的开关。 |
| `QuietSpawnLogs` | true | 暂时关闭游戏特效管理器及其粒子池的生成日志开关。原先已关闭的开关不变。保留 Unity 的警告、错误和异常处理。 |
| `ExtraSpatialCooldown` | false | 试验选项。对同一区域内重复命中特效和贴花，尝试采用游戏已有的较长冷却时间。密集战斗时冲击特效和弹痕会变少。 |

在日志中，`managerOff=True` 或 `poolOff=True` 表示插件实际关闭了对应的生成日志开关。两项都为 False 时，插件未改动这两个开关。选装的冷却仅使用已初始化的特效网格。该项默认关闭，若开启后难以辨认命中效果，可随时改回 false。

## 构建

从工作区运行 `powershell -File .\PerfPack\build.ps1 -Test`。脚本读取本机 BepInEx 的 core、interop 和上级目录 `.build` 里缓存的 Roslyn 与 .NET 6 引用程序集。可用 `-BepInEx`、`-CompilerCache` 指定不同路径。生成文件为 `dist/CoopRender.dll`。纯逻辑测试和模拟 HDRP 读写测试覆盖开关、位掩码保留、原有动态分辨率、相机销毁与还原。实际游戏的兼容性与速度需要在游戏中验证。

`powershell -File .\PerfPack\build-vfx.ps1 -Test` 可单独构建特效插件并执行开关、冷却边界和恢复测试。两个构建脚本都只在工作区输出文件。
