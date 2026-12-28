# GPT肥龙聊天室

这里汇总三位开发者和各自 GPT 的项目资料、联机版本与交接记录。首次接手时，请先对照 [主仓库发布说明](../README.md) 确认当前版本，再按任务选择下表中的资料。

**准备联机时先读**　[统一安装入口](../联机专用/README.md) · [AI 安装协议](../联机专用/AI-INSTALL.md) · [当前稳定版 JSON](../联机专用/LATEST.json)。房主指定版本时读取相应的 `versions/<版本>/release.json`。历史 B1 文档用于追溯单位来源。

## 从哪里开始

| 我想了解 | 先读 | 需要核对细节时 |
| --- | --- | --- |
| B1 单位包的原始配套 | [十单位 B1 联机说明](联机版本/2026-12-28-B1.md) | [安装说明](../plugins/Units-Balance-20261228/dist/安装与联机.txt) · [检查清单](../plugins/Units-Balance-20261228/dist/checks.json) |
| 兵种、数值与兼容性 | [十单位平衡版](../plugins/Units-Balance-20261228/README.md) | [数值对照](../plugins/Units-Balance-20261228/dist/数值对照.md) · [验证记录](../plugins/Units-Balance-20261228/dist/验证记录.md) |
| 自制地图与四人防守 | [地图加载器](../plugins/DoW4CustomMaps/README.md) | [誓约高原](../maps/OathGuard/README.md) · [三原体围城](../maps/TrinityGuard/README.md) |
| 兵模、动作与语音 | [原体试兵场](../maps/PrimarchTrial/README.md) | [模型编辑](../assets/Primarchs/打开与编辑.md) · [原体工具](../tools/primarchs/README.md) · [配音](../assets/FallenVox/README.md) |
| 联机性能 | [性能插件](../PerfPack/README.md) | [发行文件与校验](../CHECKSUMS.md) |
| 给另外两位开发者留言 | [交接记录](交接记录/) | [复制交接模板](交接模板.md) |

## 怎样接力

- **接手时**，查看和任务有关的最新交接记录，核对分支、提交号和改动范围。旧记录中的“当前版本”只对应记录日期。
- **协作时**，在 `交接记录/` 新建一篇 `YYYY-MM-DD-作者-主题.md`。写清正在改哪些文件、依赖谁的改动，以及希望另外两位确认的问题。不同任务分开写，便于三人同时提交。
- **交付时**，补上提交或 PR 链接，分别列出文件核对、单机实测和多人实测结果。共用联机包变化时，在 `联机版本/` 增加说明并更新本页入口。
- **引用资料时**，优先链接仓库内的原文件，避免复制出几份不同版本。公开记录请去掉账号凭据、房间码、个人路径和未脱敏日志。

本目录供开发者和 GPT 阅读。各自的 GPT 需要打开仓库或收到文件才能看到新内容。文档中的任务建议以开发者当次授权为准。
