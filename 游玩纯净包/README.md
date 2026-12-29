# 游玩纯净包

[回到首页](../README.md) · [版本变更](../联机专用/CHANGELOG.md) · [开发包](../开发包/)

这里只列可以组房的原始发行 ZIP。**日常用稳定版，联测由房主指定完整版本。** 纯净包包含游玩所需的模组、加载器、配套安装与核对工具、许可和说明。开发工程、测试探针、玩家存档和游戏本体均已排除。联测版另带同局问题对照工具。

<!-- packages:begin -->

## 日常游玩 · 稳定 · 1.0.0

**[下载 DoW4-Coop-v1.0.0-win-x64.zip](https://github.com/infinity-xhrh/DawnOfWar4-Assets/releases/download/coop-v1.0.0/DoW4-Coop-v1.0.0-win-x64.zip)** · 193 MiB · [安装与回退](../联机专用/安装指南.md) · [AI 安装协议](../联机专用/AI-INSTALL.md) · [验证范围](../联机专用/versions/1.0.0/验证.md)

2026-12-28 · Steam 7153.120364 · 11 张地图 · 10 个单位 · [固定清单](../联机专用/versions/1.0.0/release.json)

| 核对时机 | 应当一致的值 |
| --- | --- |
| [下载后核对 ZIP 的 SHA-256](../联机专用/versions/1.0.0/SHA256SUMS.txt) | `26de0270905c04b5c1ef246896a20c1e05f0955d76bb0c3cb7f27bd4ae047c8e` |
| 首启退出后用 02 核对联机文件码 | `4E5EEFE1CFD16BC70A5D43570722BE2919993EEEAFEBF8016C7BDC868B9FADFF` |

## 私人联测 · 候选 · 1.1.0-rc.2

**[下载 DoW4-Coop-v1.1.0-rc.2-win-x64.zip](https://github.com/infinity-xhrh/DawnOfWar4-Assets/releases/download/coop-v1.1.0-rc.2/DoW4-Coop-v1.1.0-rc.2-win-x64.zip)** · 193 MiB · [安装与回退](../联机专用/candidates/1.1.0-rc.2/安装指南.md) · [AI 安装协议](../联机专用/candidates/1.1.0-rc.2/AI-INSTALL.md) · [验证范围](../联机专用/candidates/1.1.0-rc.2/验证.md)

2026-12-29 · Steam 7153.120364 · 11 张地图 · 10 个单位 · [固定清单](../联机专用/candidates/1.1.0-rc.2/release.json)

| 核对时机 | 应当一致的值 |
| --- | --- |
| [下载后核对 ZIP 的 SHA-256](../联机专用/candidates/1.1.0-rc.2/SHA256SUMS.txt) | `305b65d8b8a154f262ed6cfd22a1d994f7dafd9adcfe21603b0dbe3dc1446869` |
| 首启退出后用 02 核对联机文件码 | `CD69C7E6660FA49DA187DE8A5086E841A0666EB79987930539EE725EF094A011` |

<!-- packages:end -->

## 如何更新

1. 先退出游戏。选上面的一份 ZIP，完整解压到游戏外的新目录。保留旧目录和备份，避免混用各版的安装器。
2. 双击 **01 安装或更新.cmd**。如需替换已有环境，核对范围再确认备份。按提示从 Steam 启动到主菜单并正常退出。
3. 双击 **02 联机核对.cmd**。全员对照同一行版本，核对地图和整串联机文件码。地图或文件缺失时先看[首启排查](../联机专用/README.md)。下载摘要用于检查 ZIP，联机码用于比较安装结果。
4. 回退用最后一次安装的同版 **03 回退到安装前.cmd**，按备份顺序恢复。重开私人遭遇战前，全员再核对一次。

也可使用[按版本下载工具](../版本管理/#下载工具)。它只下载并核验，不执行安装。旧组件和停止分发的候选版仅供[历史追溯](../版本管理/)。
