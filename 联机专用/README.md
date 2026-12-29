# 联机专用  ·  1.0.0

[按版本选游玩纯净包](../游玩纯净包/) · [对应开发包](../开发包/) · [全部版本和下载工具](../版本管理/)

[**下载 Windows x64 联机整合包**](https://github.com/infinity-xhrh/DawnOfWar4-Assets/releases/download/coop-v1.0.0/DoW4-Coop-v1.0.0-win-x64.zip)　·　[安装与回退](安装指南.md)　·　[给其他 AI 的安装协议](AI-INSTALL.md)　·　[版本记录](CHANGELOG.md)

这是朋友一起玩《战争黎明 IV》的统一安装入口。当前玩家包为 `DoW4-Coop-v1.0.0-win-x64.zip`，约 193 MiB，适用 Steam Windows 版本 `7153.120364`。房主和加入者都用这一份。GitHub 自动提供的 Source code 仅含仓库内容，玩家请下载上方指定 ZIP。

**私人房联测**　[1.1.0-rc.2 候选包与安装说明](candidates/1.1.0-rc.2/) · [波次与构筑](candidates/1.1.0-rc.2/平衡与突变.md) · [候选版 JSON](CANDIDATE.json)。增加八席界面调整、骑士预读、剑卫扩编、同局诊断与突变围城。RC1 首启可能缺钢铁迷宫校验文件，旧围城祝福也可能失效。联测请统一用 RC2。默认脚本继续取稳定版，只有指定 `-Version 1.1.0-rc.2` 才选择候选版。

**稳定版首启排查**　如果 1.0.0 首启并正常退出后仍显示 10/11，且仅缺钢铁迷宫生成文件，可检查与 RC1 同版的地图加载器。先退出游戏并备份 `BepInEx/config/narfman0.dow4.custommaps.cfg`，若已有 `[General]` 下的 `Diagnostics = false`，改成 `Diagnostics = true` 并保留 `LocalizeHook = true`。再从 Steam 启动到主菜单、退出、用同版本 02 复核。缺少其他文件或摘要错误时不要套用此步骤。生成文件包含本机地图数据，请勿分享。此项在相同加载器的 RC1 上复现和验证，RC2 已自动配置。

## 现在就开局

| 顺序 | 操作 | 怎么知道成功了 |
| --- | --- | --- |
| 1 | 退出游戏，完整解压到游戏以外的目录，双击 **01 安装或更新.cmd** | 显示备份编号和首启提示。已有模组时需要确认整体备份 |
| 2 | 从 Steam 启动到主菜单，等加载完成，再正常退出 | 加载器在本机生成游戏接口与钢铁迷宫数据 |
| 3 | 双击 **02 联机核对.cmd**，把完整核对码发给房主 | 每台电脑均显示 **11 / 11** 且文件码一致 |
| 4 | 房主创建私人遭遇战新局，邀请好友 | 各人在准备前确认英雄与队伍。四人防守选「誓约高原 · 三原体围城」或「誓约高原 · 四人守城 · 20 波」 |

**1.0.0 的完整联机文件码**

```text
4E5EEFE1CFD16BC70A5D43570722BE2919993EEEAFEBF8016C7BDC868B9FADFF
```

先在本机核对，再比较这串码。加入房间使用游戏邀请。下载时核对的 [ZIP SHA-256](versions/1.0.0/SHA256SUMS.txt) 与联机码用途不同。旧版装过失落高原、其他单位包或开发版试兵场的电脑也需切换到本版。

**回退**　退出游戏，双击同一版的 **03 回退到安装前.cmd**。备份在含游戏 EXE 文件夹的上一级 `DoW4-Coop-Backups` 下。旧版设置、其他模组和本次换下的文件均保留在对应备份中。

## 包里有什么

| 模块 | 版本和内容 |
| --- | --- |
| 单位与联机 | [十单位 B1](../plugins/Units-Balance-20261228/README.md)，Coop Gate Compat 2.2.1。兽人六种单位、两种帝国骑士、灵族幻影泰坦、无尽者塔拉辛 |
| 遭遇战 | [工厂突袭、钢铁熔炉、钢铁迷宫](../maps/CustomMaps/README.md) 共 8 张，覆盖 2v2、3v3、4v4 |
| 四人防守 | [誓约高原 4.0.4](../maps/OathGuard/README.md) 和 [三原体围城 5.1.1](../maps/TrinityGuard/README.md)，各 20 波。三原体围城含指挥官配音 |
| 独立试兵 | [原体试兵场](../maps/PrimarchTrial/README.md) 配套 Primarch Atelier 1.3.0，用于单人检阅 |
| 操作和画面 | [F2 全选 1.0.0](https://github.com/infinity-xhrh/DawnOfWar4-Assets/tree/55672dc40f533aa681a215e8428c5c76a24ba708/plugins/F2SelectAll)、[CoopRender 1.0.1、CoopVfx 1.0.0](../PerfPack/README.md) |
| 运行环境 | DoW4 Custom Maps 0.2.0、BepInEx 6.0.0-be.793 与适配组件。安装无本地缓存时需下载约 3 MB 的 [Unity 基础库](https://unity.bepinex.dev/libraries/6000.3.23.zip) |

只带当前版本要用的模组、加载器、核对工具和许可。游戏本体、存档、用户配置、运行日志、生成的 interop 和调试探针不随包发布。[归档地图](../archive/README.md)、旧四单位包、拆分兵种包及开发分支请勿叠装。

## 转给其他 AI

**房主指定 1.1.0-rc.2 时**，使用下面这段交接说明。

> 请安装战争黎明 IV 私人房联测包 1.1.0-rc.2。按[候选版安装协议](candidates/1.1.0-rc.2/AI-INSTALL.md)和[固定版清单](candidates/1.1.0-rc.2/release.json)下载并核验同版 ZIP。先运行 inspect 和 plan，核对游戏目录、备份旧环境。首启后 verify 通过、11 张地图齐全且实际联机码与 expectedCode 一致才报告成功。保留回退编号和路径。

**日常联机使用稳定版时**，使用下方说明。

> 请按 [安装协议](AI-INSTALL.md) 和 [当前版本清单](LATEST.json) 安装战争黎明 IV 联机专用包。先核对 ZIP、运行 inspect 和 plan，确认游戏目录及旧环境备份范围。按退出码处理首启和回退。只有 verify 返回 verified 且 11 张地图全部通过，才报本机核对码。请保留备份路径。

[固定版本记录](versions/1.0.0/release.json) · [逐文件 SHA-256](versions/1.0.0/manifest.json) · [测试范围](versions/1.0.0/验证.md) · [构建与发布](src/README.md)

仅用于好友私人新局。钢铁迷宫可能提示底图差异，首次可选择工厂突袭。文件核对不覆盖网络状态，也无法证明多机整局同步。
