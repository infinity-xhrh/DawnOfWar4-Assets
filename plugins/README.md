# 插件与单位

[下载游玩纯净包](../游玩纯净包/) · [下载对应开发包](../开发包/) · [完整版本记录](../版本管理/)

## 每版实际使用的插件

整合包版本与单个 DLL 的版本独立。下表来自各版 `manifest.json`，加粗标出与稳定版有差异的模块。联机请直接取整包，避免用单件目录拼装。

<!-- packages:begin -->

| 模块 | [1.0.0](../联机专用/versions/1.0.0/manifest.json) | [1.1.0-rc.2](../联机专用/candidates/1.1.0-rc.2/manifest.json) |
| --- | --- | --- |
| CoopGateCompat | 2.2.1 | 2.2.1 |
| CoopRender | 1.0.1 | 1.0.1 |
| CoopVfx | 1.0.0 | 1.0.0 |
| DoW4CustomMaps | 0.2.0 | 0.2.0 |
| F2SelectAll | 1.0.0 | 1.0.0 |
| HuaCoop | — | **1.1.1** |
| ImperialPaladin | 1.1.0 | **1.1.1** |
| KillaKans | 1.3.0 | 1.3.0 |
| Kommandos | 1.1.0 | **1.1.1** |
| MadDread | 1.1.0 | **1.1.1** |
| MekGunz | 2.1.0 | 2.1.0 |
| OathGuard | 4.0.4 | 4.0.4 |
| PhantomTitan | 1.3.0 | 1.3.0 |
| PrimarchAtelier | 1.3.0 | 1.3.0 |
| Solaria | 1.1.0 | **1.1.1** |
| Tankbustas | 1.2.0 | **1.2.1** |
| Trazyn | 1.4.1 | 1.4.1 |
| TrinityGuard | 5.1.1 | **5.2.1** |
| UnitFoundry | 2.0.3 | 2.0.3 |

<!-- packages:end -->

## 开发目录

| 目标 | 从这里开始 |
| --- | --- |
| 修改十单位基础代码 | [B1 工程](Units-Balance-20261228/) · [注册和联机入口](Units-Balance-20261228/src/CoopGateCompat/) |
| 追查联测版在 B1 之上的变化 | [HuaCoop](HuaCoop/) · [联测分工](../GPT肥龙聊天室/华的gpt的待办.md) |
| 维护地图与渲染 | [地图加载器](DoW4CustomMaps/) · [地图](../maps/) · [画面插件](../PerfPack/) |
| 查找历史单位组合 | [六单位](Units-20261227/) · [四单位好友包](FriendsUnits/) · [绿皮单位](OrkUnits/) |
| 查看单件开发历史 | [杀戮罐](KillaKans/) · [塔拉辛](Solemnace/) · [特战小子](Kommandos/) · [坦爆小子](Tankbustas/) · [疯狂机甲](MadDread/) · [圣骑士](ImperialPaladin/) · [索拉利亚](Solaria/) · [幻影泰坦](PhantomTitan/) |

单件工程的 `dist` 可能早于整合包。需要复现特定版本时使用同版 `dev-v` 标签，F2 源码也随该标签提供。
