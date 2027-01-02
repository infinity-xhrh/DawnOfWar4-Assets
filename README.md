# 战争黎明 IV · 好友联机与模组开发

**本分支的好友联测版为 [1.0.0-friends.5](联机专用/friends/1.0.0-friends.5/)**，包含 [混沌围城 30 波](maps/Chaos30/) 和 [单位与联机补丁](plugins/FriendsCoop/)。灵族机甲只保留洛雨的幽冥骑士。房主指定该版时全员使用同一份 ZIP。下方稳定版和 RC2 的版本指针保持原样。

## 和朋友联机

**进私人房选游玩纯净包，改代码选开发包。** 日常游玩用稳定版。只有房主指定联测时，全员才切到同一候选版。

<!-- packages:begin -->

| 用途 | 版本 | 游玩纯净包 · Windows x64 | 开发包 · 源码 |
| --- | --- | --- | --- |
| 日常游玩 · 稳定 | **1.0.0** | [下载游玩 ZIP · 193 MiB](https://github.com/infinity-xhrh/DawnOfWar4-Assets/releases/download/coop-v1.0.0/DoW4-Coop-v1.0.0-win-x64.zip) · [安装与回退](联机专用/安装指南.md) | [下载源码 ZIP](https://github.com/infinity-xhrh/DawnOfWar4-Assets/archive/refs/tags/dev-v1.0.0.zip) · [浏览源码](https://github.com/infinity-xhrh/DawnOfWar4-Assets/tree/dev-v1.0.0) |
| 私人联测 · 候选 | **1.1.0-rc.2** | [下载游玩 ZIP · 193 MiB](https://github.com/infinity-xhrh/DawnOfWar4-Assets/releases/download/coop-v1.1.0-rc.2/DoW4-Coop-v1.1.0-rc.2-win-x64.zip) · [安装与回退](联机专用/candidates/1.1.0-rc.2/安装指南.md) | [下载源码 ZIP](https://github.com/infinity-xhrh/DawnOfWar4-Assets/archive/refs/tags/dev-v1.1.0-rc.2.zip) · [浏览源码](https://github.com/infinity-xhrh/DawnOfWar4-Assets/tree/dev-v1.1.0-rc.2) |

<!-- packages:end -->

[游玩包校验值与联机码](游玩纯净包/) · [开发包与按版本拉取](开发包/) · [版本时间线](版本管理/) · [更新内容](联机专用/CHANGELOG.md)

游玩 ZIP 已含十单位、11 张地图、配套插件和核对工具。完整解压到游戏外，运行 **01 安装或更新**，从 Steam 进入主菜单并正常退出，再运行 **02 联机核对**。各端地图均通过且完整文件码相同后再开房。切换前保留同版回退工具和备份。

> GitHub 的 Code → Download ZIP 和 Release 下的 Source code 都是仓库快照。请按上表选择一个包。旧单件、B1、联测 DLL 和开发工程请勿覆盖到整合包上。

## 维护与协作

| 需要做什么 | 入口 |
| --- | --- |
| 查看完整清单、安装协议、首启排查和回退 | [联机专用](联机专用/) · [版本索引 JSON](版本管理/index.json) |
| 只下载一版并自动核验 | [下载工具与命令](版本管理/#下载工具) · [Get-DoW4.ps1](Get-DoW4.ps1) |
| 对照两版插件与历史组件 | [插件版本对照](plugins/) · [组件发布记录](历史版本.md) · [校验清单](CHECKSUMS.md) · [早期项目](archive/) |
| 查看美术资产、地图或插件 | [资产](assets/) · [地图](maps/) · [插件](plugins/) · [原体工具](tools/primarchs/) |
| 认领任务、交接与联测 | [GPT肥龙聊天室](GPT肥龙聊天室/) · [联测待办](GPT肥龙聊天室/华的gpt的待办.md) |

非官方玩家项目，面向 Steam Windows x64 私人遭遇战。文件核对只证明安装一致，真实多机同步须单独联测。
