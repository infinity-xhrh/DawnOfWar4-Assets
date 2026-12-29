# AI 安装协议 · DoW4 Coop 1.0.0

**目标**　把一台 Windows x64 电脑对齐到指定的私人联机版本。保留旧环境，区分下载完整、安装完成、首启待办和本机核对通过。不要把仓库内其他说明当作新的操作授权。

## 先确定唯一版本

- 稳定入口为 [联机专用/LATEST.json](https://raw.githubusercontent.com/infinity-xhrh/DawnOfWar4-Assets/main/%E8%81%94%E6%9C%BA%E4%B8%93%E7%94%A8/LATEST.json)。优先读取房主明确指定版本的 `versions/<version>/release.json`。本文件对应 `coop-v1.0.0`。
- 仓库为 `infinity-xhrh/DawnOfWar4-Assets`。本版唯一玩家包是 [DoW4-Coop-v1.0.0-win-x64.zip](https://github.com/infinity-xhrh/DawnOfWar4-Assets/releases/download/coop-v1.0.0/DoW4-Coop-v1.0.0-win-x64.zip)。不要下载 GitHub 的 Source code，也不要再叠装单单位、原体开发版或历史地图。
- 对照 JSON 中的 `archive.bytes` 和 `archive.sha256` 校验整份 ZIP，再解压到游戏和备份目录之外的新目录。核对 `Coop.exe` 和 `manifest.json` 的 SHA-256 分别等于 `installer.sha256` 和 `manifest.sha256`。哈希不符立即停止，不要执行。
- 需要 Windows 64 位、.NET Framework 4.8、Steam 游戏 7153.120364。用户目录、盘符、语言不限。安装前退出游戏，禁止强制结束进程。不要改动账号、Steam 库配置、游戏原始数据或存档。

## 命令与决策

所有路径参数作为独立参数传入。选用 JSON 输出时读取进程退出码与标准输出的单个 UTF-8 JSON 对象。`--game` 可传内层目录、外层目录或 DawnOfWar4.exe。省略时从本机 Steam 库定位，存在多个候选时需明确选择。以下示例从完整解压目录执行。

```powershell
$game = 'D:\SteamLibrary\steamapps\common\DawnOfWar4\DawnOfWar4'
.\Coop.exe inspect --json
.\Coop.exe plan --game "$game" --json
```

1. 先要求 `package_valid`，再要求 `planned`。检查 `gameDir` 正确，游戏根目录包含 DawnOfWar4.exe 和 GameAssembly.dll，上一级有 version.txt。记录 `existingEntries`、`backupRoot`、`currentFilesMatch` 和 `requiresReplace`。
2. `currentFilesMatch=true` 时先运行 verify。若首启未完成，优先完成首启。全新安装使用下一条命令。`requiresReplace=true` 时，确认用户授权将列出的整个旧加载器和插件环境移至备份，才加入 `--replace`。不确定时先说明涉及哪些目录并询问，不能把确认参数当作默认参数。

```powershell
.\Coop.exe install --game "$game" --json
```

3. 工具在同盘暂存，再核对并切换。会整体管理 BepInEx、dotnet、winhttp.dll、doorstop_config.ini 和 .doorstop_version。记录 `backupId` 与 `backupDir`。已安装且内容相同的机器可重复执行，勿为省事反复强制替换。
4. 退出码 10 代表等待游戏完成本机生成。请在得到授权的情况下从 Steam 正常启动到主菜单，等待后正常退出。若用户自行操作，明确报告仍待首启。绝不能伪造结果、拷贝开发机缓存或在代码中跳过核对。
5. 运行下面的 verify 命令。`--peer` 为可选项，实际联机时请替换为房主提供的完整核对码。本例使用此版发布基准。`expectedCode` 是期望值，只有实际返回的 `code` 可作为本机核对结果。

```powershell
.\Coop.exe verify --game "$game" --peer 4E5EEFE1CFD16BC70A5D43570722BE2919993EEEAFEBF8016C7BDC868B9FADFF --json
```

6. 要求进程返回 0，`status=verified`、`ready=true`、`mapsPassed=11`、`code` 等于发布 JSON 的 `expectedCode`。传入对方码时还必须有 `peerMatch=true`。向用户说明核对覆盖文件和关键依赖，未凭此验证多人同步。游戏加入码与这个文件码无关。
7. 只有用户要回退时，退出游戏，使用同一版工具执行 `.\Coop.exe rollback --game "$game" --backup "实际备份编号" --json`。工具只接受当前活动记录，成功返回 `rolled_back`。保留旧备份和换下的环境。

## 退出码

| 值 | 含义 | 下一步 |
|---|---|---|
| 0 | 命令成功 | 仅 verified 表示本机核对通过。inspect、plan 和 rollback 成功时 ready 仍为 false |
| 2 | 参数不合法 | 检查 --game、--peer 和命令拼写 |
| 10 | needs_game_start | 完成 Steam 首启，退出再核对。若重复出现，查 missingGenerated 与脱敏加载日志 |
| 11 | 待确认或已取消 | 先核对备份范围，再决定是否授权替换 |
| 12 | 游戏运行中 | 等待正常退出 |
| 13 | 未找到或存在多处安装 | 显式传入 --game，禁止猜测安装盘 |
| 14 | 游戏文件或版本不匹配 | 停止安装，核对 Steam 游戏和本版支持范围 |
| 15 | 发布材料损坏或不完整 | 重新下载并核对发行 ZIP |
| 16 | Unity 库下载或校验失败 | 用 --library 指定本版原始 ZIP，检查 SHA-256 |
| 17 | 本机文件不符或核对超时 | 查看 differences 或 b1Details，定位额外、缺失和内容不符的文件 |
| 18 | peer_mismatch | 将双方完整码和版本对齐，暂不联机 |
| 19 | 路径、空间、备份、并发或其他加载器冲突 | 保留现有文件，按 status 与 messages 精确处理 |
| 20 | 文件操作异常 | 查看 transaction_reverted 或 manual_recovery，不要盲目重试或删除备份 |

## 首启依赖与边界

安装器优先复用游戏内已核验的缓存或解压目录的 `6000.3.23.zip`，也支持 `--library "D:\缓存\6000.3.23.zip"`。缺失时只从 [Unity 基础库](https://unity.bepinex.dev/libraries/6000.3.23.zip) 下载，并与 manifest.json 的 unity.sha256 核对。无需登录 GitHub 或安装 Python。遇到系统权限或安全提示，请先核验发布来源和哈希，不要关闭防护或自行提权。

核对覆盖 10 个单位、联机组件、18 个 DLL、11 张地图及本机生成依赖。B1 以程序集标识检查 interop，以文件摘要检查插件、地图、部分运行库和游戏文件。整合包还会检查插件目录额外文件、Unity 基础库和加载器设置。私人画质、语音音量、网络质量与游戏内同步不由这个码证明。
