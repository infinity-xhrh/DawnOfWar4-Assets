# 幽冥泰坦 · Phantom Titan 1.1.0

[仓库首页](../../README.md)　·　[完整安装目录](dist/BepInEx/plugins/PhantomTitan/)　·　[源码与检查脚本](src/)　·　[文件校验](SHA256SUMS.txt)

![幽冥泰坦预览](previews/Phantom.png)

为《战争黎明 IV》星际战士制作的自制超重型步行机甲。它把原版无畏与骑士的武器挂点、动作和技能管线拼装成一台灵族风格的幻影泰坦；游戏内本地化名显示为「灵族幻影泰坦」。

**1.1.0 准入更新**：自己的 `Policy.cs` 不再维护九图白名单或 `Oath` / `WaveDefense` / `CoopPlateau` 名称关键字，所有原版及自制遭遇战地图（本机 11 张，含 20 波誓约高原、三原体围城、原体试兵场）都可以在单人遭遇战和非排位多人玩家大厅中生产。公开或私人玩家大厅均可（推荐私人）；不自动创建或加入大厅，排位、匹配、战役、远征、最后一战不启用。本插件独立运行，不依赖 Coop Gate Compat 或 Friends-Units 整包。

> 验证边界：1.1.0 在本机 7153.120364 的单人实机中确认三原体围城可注册并出现生产项；1.0.0 的 T1 / T2 实机日志和 1.1.0 的准入离线测试见下。真实双机 / 多机同步尚未实测。

## 生产与属性

- 选择星际战士，在总部 `bdg_spm_hq_s1` 的生产列表中选择这台泰坦；沿用原版生产队列、取消和退款，资源由游戏检查。
- 花费 **1500 征用、250 电力**，基础生产时间 **60 秒**，占用人口 24，征用维护 92。
- 生命 **15500**，护甲 10，具有 **25% 特殊保护**（原生 invulnerabilitySave = 0.25）。
- 射程 72，视野 82，近战距离 8。为全体实际选择星际战士的席位注册生产项，按 `BattleSlotId` 固定顺序处理。

| 武器 | 数值（每 60 秒伤害/穿甲） | 说明 |
| --- | --- | --- |
| 扭曲重炮 · Phantom Distortion Cannon | 320 / 10 | 主炮之一，射程 72，冷却 2.05 秒 |
| 脉冲光矛 · Phantom Pulsar | 510 / 13 | 主炮之一，射程 72，冷却 2.7 秒，穿甲更高 |
| 泰坦践踏 · Titan Stomp | 7200 / 9 | 近战反击 |

单位克隆自原版无畏的底层控制器，使用自己的模拟数据、武器共享数据和设置；不会改写原版单位。技能说明与武器名称由本地化覆盖提供。

## 安装

1. 退出游戏。把本目录的 `dist/BepInEx/plugins/PhantomTitan/` 整体复制到含 `DawnOfWar4.exe` 的游戏目录下（与外层 `DawnOfWar4/` 里的 `BepInEx/plugins` 合并）。运行文件要齐全：`PhantomTitan.dll`、`Phantom.mesh`、`Phantom.tex`、`portrait.png`、`bust.png`。
2. 从 Steam 启动。若之前装过旧 PhantomTitan，请整个目录替换，不要两个版本混放。
3. 进入单人遭遇战或多人玩家大厅，选星际战士，在总部生产列表末尾看到泰坦即可。多人时全体玩家必须使用同一份 1.1.0 插件；公开大厅请自行确认同房玩家的插件一致。

也可以把 `dist/BepInEx/` 合并到已有 `Friends-Units 2.2.0` 整包的游戏目录，与其他四个单位（毛哥机甲、技霸炮小车、杀戮罐、塔拉辛）同时使用。

## 1.1.0 的改动与验证

- `Policy.cs`：不再枚举地图 ID 或按名字排除地图；`Allowed` 只核对遭遇战 modes 9 / 10 / 11、场景与战场标识一致，以及多人局在 `OnGameStarted(Async)` 捕获到的非排位玩家大厅场景。`Plugin.cs` 在 `SetupBattle` 按全体 `BattleSetup.Slots` 找出星际战士席位并注册。
- 2026-12-24 本机单人实机（游戏 7153.120364，BepInEx 6.0.0-be.793）：`Highlands_PrismSite_Custom_Trinity` 单人星际战士，日志依次出现 `SPM slots 1 on Highlands_PrismSite_Custom_Trinity`、`Phantom registered | 15500 HP, distortion cannon, pulsar, stomp`、`HQ bdg_spm_hq_s1 production 5 -> 6`，战斗 tick 60 时在 HQ 生产项中读到 `unit_spm_phantomtitan_default`。
- 1.0.0 的 T1 / T2 实机日志见 `src/T1-bep.log`、`src/T2-bep.log`：在沙漠 2 人图与钢铁熔炉 4 人图完成了生产、行走、切换近战、与敌人交战的截图回归（日志为旧版本，仅作为单位本体/模型的证据）。
- 离线构建：.NET SDK 9.0.304，Release 0 警告 0 错误。`Policy` / `Plugin` 的公开与私人大厅、排位过滤、模式位判定与 Coop Gate Compat 2.2.0 同构，已通过同名离线策略测试。
- 未验证：真实双机 / 多机同步、远端席位、完整对局、读档。T1 / T2 中的 `Trial.cs` 仅存在于 Debug 构建，Release 的 `dist` 不含测试探针。

## 源码与制作资料

`src/` 是整理后的可编译源码与制作脚本：

| 文件 | 说明 |
| --- | --- |
| `Plugin.cs` | 单位定义、武器、总部生产项、本地化、全员 SM 席位处理与 `SetupBattle` 准入。 |
| `Policy.cs` | 1.1.0 的新准入规则。 |
| `Garage.cs` / `Walker.cs` / `Motion.cs` / `HullSurface.cs` / `Fleet.cs` / `Portrait.cs` | 装配外观、行走与动作、材质队列/车辆层修复、编队跟随与头像。 |
| `Trial.cs` | 仅 Debug 的自动实机回归；Release 由 csproj 排除。 |
| `bake.py`、`tex.py`、`rgm.py`、`motion.py`、`weights.py`、`review.py` 等 | 从工作区本地资源生成 `Phantom.mesh` / `Phantom.tex`、动作与对比预览的脚本；按原制作机的相对目录编写，重跑要按自己的路径调整。 |
| `Checks/Check.ps1`、`Pack.ps1` | 本机只读核对与打包脚本。仓库不含游戏本体、原版资源包与 BepInEx 运行库。 |

`previews/` 是高分辨率模型渲染、侧视与实机回归截图。`src/baseline.json`、`PairResults.txt` 与 `*.log` 是制作/对比记录；原版动作与贴图只从本机游戏读取，不随本插件分发。

非官方玩家同人作品，与游戏开发商、发行商及 Games Workshop 无关。
