# 版本管理

[游玩纯净包](../游玩纯净包/) · [开发包](../开发包/) · [更新内容](../联机专用/CHANGELOG.md) · [机器索引](index.json)

同一个版本号对应两个用途。`coop-vX` 指向发布游戏整合包时的原始提交，`dev-vX` 指向精简源码快照。请核对完整版本号，包括 `-rc.N`。联测通过后另发正式版本，保留候选标签和验证记录。

<!-- packages:begin -->

| 版本 | 发布日期 | 状态 | 游玩包记录 | 开发包 |
| --- | --- | --- | --- |
| 1.1.0-rc.2 | 2026-12-29 | 仅供联测 | [发行清单](../联机专用/candidates/1.1.0-rc.2/release.json) | [dev-v1.1.0-rc.2](https://github.com/infinity-xhrh/DawnOfWar4-Assets/archive/refs/tags/dev-v1.1.0-rc.2.zip) |
| 1.1.0-rc.1 | 2026-12-28 | 已归档，停止分发 | [发行清单](../联机专用/candidates/1.1.0-rc.1/release.json) | 仅供追溯 |
| 1.0.0 | 2026-12-28 | 默认稳定版 | [发行清单](../联机专用/versions/1.0.0/release.json) | [dev-v1.0.0](https://github.com/infinity-xhrh/DawnOfWar4-Assets/archive/refs/tags/dev-v1.0.0.zip) |

<!-- packages:end -->

## 下载工具

可[单独下载 Get-DoW4.ps1](https://raw.githubusercontent.com/infinity-xhrh/DawnOfWar4-Assets/main/Get-DoW4.ps1)，在允许运行本地脚本的 PowerShell 7 中使用。若系统限制未签名脚本，直接从上方页面下载所需 ZIP 即可，无需调整执行策略。工具只下载、核验和解压，不运行安装程序、不启动游戏。默认只取稳定游玩包。

~~~powershell
.\Get-DoW4.ps1 -List
.\Get-DoW4.ps1 -Destination D:\DoW4
.\Get-DoW4.ps1 -Kind Dev -Destination D:\DoW4
~~~

房主指定候选版时，必须明确给出完整版本。以下是按版本和复用本地 ZIP 的例子。

~~~powershell
.\Get-DoW4.ps1 -Kind Play -Version 1.1.0-rc.2 -Destination D:\DoW4
.\Get-DoW4.ps1 -Kind Dev -Version 1.1.0-rc.2 -Destination D:\DoW4
.\Get-DoW4.ps1 -Kind Play -Version 1.0.0 -Archive D:\Downloads\DoW4-Coop-v1.0.0-win-x64.zip -Destination D:\Checks
~~~

- 工具按 `Play\<版本>` 与 `Dev\<版本>` 分目录。目标版本目录已存在时停止，保护原有工作。离线复核使用相邻的 `版本管理/index.json` 和 `-Archive`。只下载了脚本时会从本仓库读取索引。
- 游玩包核对整个 ZIP 的字节数、SHA-256、安装器和清单。开发包先比对 `DEVKIT.json` 摘要，再逐项检查内容。GitHub 重新压缩源码不影响文件级核验。
- 安装和回退仍由原包内的工具完成。`download_verified` 只表示取包成功。实机首启、11 张地图与全员同版须按[游玩指南](../游玩纯净包/)另行核对。
- 旧版按[历史发布记录](../历史版本.md)追溯。已归档的 RC 不进入日常下载。旧脚本 [Get-Coop.ps1](../联机专用/Get-Coop.ps1) 继续用于已检出联机专用目录的玩家。

## 发布下一版

1. 在[聊天室](../GPT肥龙聊天室/)认领版本任务。整合包维护者按[构建流程](../联机专用/src/)生成新版本。每版单独保留 `release.json`、`manifest.json`、`SHA256SUMS.txt`、测试与依赖锁。禁止覆盖已发 ZIP、旧标签或旧清单。
2. 发布 `coop-vX` 后检查对应 ZIP 和核对码。`联机专用/LATEST.json` 是默认稳定版，`联机专用/CANDIDATE.json` 是可选联测版，两者必须分别与版本目录的 `release.json` 完全一致。停止联测时移除候选指针，保留历史目录。
3. 在含发布标签、当前源码和锁定 F2 提交的仓库中，使用 Python 3.10+ 运行下列命令。若上游更换路径或引入新的资源格式，先复核 [devkit.py](devkit.py) 的输入清单。只从发行提交组包，禁止复制本地工作区、游戏目录、测试数据或凭据。
4. 在隔离目录验证开发包和对应游玩包，再推送新开发标签与索引。`devkit.py` 只创建本地标签。同名标签已存在时只比对，绝不移动。发布时只推目标标签，避免批量推送个人标签。两包的验证结果和提交号回填原认领记录。

~~~powershell
git fetch origin --tags
git fetch origin refs/heads/codex/f2-select-unit-cards
$version = (Get-Content -Raw -Encoding UTF8 联机专用/LATEST.json | ConvertFrom-Json).version
python -B 版本管理/devkit.py $version --create
python -B 版本管理/catalog.py --write
python -B 版本管理/catalog.py --tags
python -B 版本管理/test_packages.py
~~~

候选发布时将取版本的文件改为 `CANDIDATE.json`。工具按当前渠道生成两份下载页、首页表格、[插件版本对照](../plugins/)和本页时间线。日常执行 `python -B 版本管理/catalog.py` 即可离线检查清单和页面。需要完整校验时使用 `--tags` 比对两套源码树、依赖及固定发布提交。

源码快照没有历史父提交，复用主仓库的 Git 对象。按标签克隆不会带入大体积历史模型和旧成品。主分支保留原始项目目录，避免影响已发布的锁文件、安装协议和协作分支。
