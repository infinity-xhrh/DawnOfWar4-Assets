# 维护联机整合包

玩家请使用[正式下载入口](../README.md)。这里保存 Windows 安装器源码、复核脚本和发行输入清单。不要将此目录直接复制进游戏。

## 文件职责

| 文件 | 用途 |
| --- | --- |
| [sources.lock.json](sources.lock.json) | 固定 104 个输入的版本、下载 URL、大小与 SHA-256，另含 Unity 基础库版本及其文件摘要 |
| [map-recipes.json](map-recipes.json) | 用仓库发布的誓约高原自制地图预设作为公共数据，重建试兵场及三原体围城的 10 个自制配置文件。每个输出均与 B1 清单核对 |
| [build.py](build.py) | 按允许清单收集发行文件，验证依赖、计算 B1 兼容核对码，编译安装器并封装 ZIP |
| [Coop.cs](Coop.cs) 和 [Coop.exe.config](Coop.exe.config) | 只读检查、游戏识别、暂存与备份切换、首启判断、调用原版 B1 核对器、回退和 JSON 接口 |
| [test_release.py](test_release.py) | 在新建的隔离目录测试安装、异常、文件码和回退。不会启动游戏 |
| [record.py](record.py) | 复查 ZIP 和内层文件清单。生成或验证不可覆盖的版本记录及 SHA256SUMS.txt |

B1 文件来自[十单位平衡版](https://github.com/infinity-xhrh/DawnOfWar4-Assets/tree/473e180f421729b2e020978b79f466455b960dd8/plugins/Units-Balance-20261228)，F2 来自[已固定的功能分支提交](https://github.com/infinity-xhrh/DawnOfWar4-Assets/tree/55672dc40f533aa681a215e8428c5c76a24ba708/plugins/F2SelectAll)。加载器、适配组件和许可来自 [Trinity Guard 5.1.1](https://github.com/infinity-xhrh/DawnOfWar4-Assets/releases/tag/trinity-5.1.1)。誓约及试兵场使用[原发行包](https://github.com/infinity-xhrh/DawnOfWar4-Assets/releases/tag/assets-2026.12.19)的二进制。地图、性能插件和其余文件逐一锁定到具体提交。

## 复核本版

建议在单独的工作目录使用 Windows x64、Python 3.12、.NET Framework 4.8，另备 dotnet 和 Roslyn csc.dll。本次构建用 Python 3.12.14 和 Roslyn 4.8.0。玩家不需要 Python、编译器或 SDK。

从本目录运行，以下示例使用新的缓存和构建路径。若已提供 dotnet SDK，构建器会查找其 Roslyn。也可以追加 `--csc "C:\工具\Roslyn\bincore\csc.dll"`。

```powershell
python .\build.py --cache D:\d4-build\inputs --out D:\d4-build\out --fetch
python .\record.py --build D:\d4-build\out --verify-only
```

`--fetch` 只拉取锁文件中的 Git 对象和已发布附件，坏缓存会报错。去掉该选项只读本地输入。重新构建若编译器、引用程序集或压缩库不同，整包字节可能变化。不要拿重建出的 ZIP 覆盖已发布附件。对外联机请始终下载发行包。

在有同版游戏和本机已生成接口、地图的维护机上执行以下集成检查。游戏目录只读，测试目录必须从未使用过。测试会复制少量本机游戏文件到该目录，请将其放在仓库以外，禁止上传测试目录。

```powershell
$game = 'D:\SteamLibrary\steamapps\common\DawnOfWar4\DawnOfWar4'
python .\test_release.py --package D:\d4-build\out\DoW4-Coop-v1.0.0-win-x64 --reference "$game" --sandbox D:\d4-build\run-001 --library "$game\BepInEx\unity-libs\6000.3.23.zip"
```

可用 `--generated` 指定另一个含 BepInEx/interop、BepInEx/unity-libs 与地图生成结果的测试输入目录。`--online` 用于测试首次下载 Unity 库。测试脚本在安装后复制既有首启文件作为验证输入。实际 Steam 首启和真实多机对局需要另行记录。

## 核对码与版本

1. 发布 ZIP 的 SHA-256 保证下载文件与发行记录逐字节相符。安装器内嵌 manifest.json 的 SHA-256，再校验内层组件，安装前后逐项验证。配置文件首启后会被加载器重写，因此再次验证时按关键字段检查。
2. 联机码沿用 [B1 核对器](https://github.com/infinity-xhrh/DawnOfWar4-Assets/blob/473e180f421729b2e020978b79f466455b960dd8/plugins/Units-Balance-20261228/src/Checker/UnitsCheck.cs) 的计算方法。相对路径统一为小写正斜杠。文件 SHA-256 使用大写，互操作程序集使用完整标识。以路径按 Ordinal 排序，将 `path=value` 用 LF 连接，不加尾换行，再对 UTF-8 字节计算 SHA-256。本版共 190 个键，额外插件会改变结果。
3. 只在资料发生变化时更新版本清单。新增版本要更新锁文件、来源、组件版本、文件计数、上游检查器和地图配方，按新包重新核验。先生成 `--payload-only` 预览，更新两份安装指南中的预期码，再用新目录构建完整包。保留旧发布标签。
4. 新版首次写入可执行 `record.py --build <新目录> --distribution <发布目录>`。只发布发行 ZIP、release.json 和 SHA256SUMS.txt。提交代码与元数据后把标签 `coop-vX.Y.Z` 指向同一提交，确认公开下载与哈希、运行安装及回退复核。不要把缓存、用户备份、游戏文件或日志加入 Git。

## 供其他 AI 下载

[Get-Coop.ps1](../Get-Coop.ps1) 是可选的下载助手，读取相邻 LATEST.json。可使用 `-Version 1.0.0` 选择历史记录，`-Archive` 复用已下载文件。它在新目录解压并校验 ZIP、安装器与清单，不会安装或启动游戏。可在允许执行本地脚本的 PowerShell 7 环境中运行。

```powershell
.\Get-Coop.ps1 -Destination D:\D4Coop\verified-1.0.0
```

若系统限制 PowerShell 脚本，直接按[玩家指南](../安装指南.md)下载解压即可，无需改动系统执行策略。AI 操作与退出码请读 [AI-INSTALL.md](../AI-INSTALL.md)。
