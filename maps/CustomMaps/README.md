# 仅中路地图与 DoW4 Custom Maps 0.2.0

[DoW4 Custom Maps 插件完整安装目录](../../plugins/DoW4CustomMaps/dist/DoW4CustomMaps/)　·　[整理源码](../../plugins/DoW4CustomMaps/src/)　·　[仓库首页](../../README.md)

![工厂突袭的 2v2、3v3、4v4 三种预设](previews/Factory-Middle.png)

这些预设在 Highlands 与 HiveCity 的底图上封闭侧路、调整出生点与资源点，让地面部队集中到中央通道。位置、底图与归属仍由各台电脑自己的游戏文件生成；仓库只保存插件需要的配置与预设，不包含游戏本体资源。

## 布局一览

| 布局 | 人数 | 游戏内标题 | 通道与资源 |
| --- | --- | --- | --- |
| [工厂突袭](previews/Factory-Middle.png) | 2v2（4P） | 仅中路 2v2 高资源 · 工厂突袭 | 三处道路封闭，只能走中央工厂通道；每家附近 3 军备、2 电力，全图 12 军备、8 电力 |
| 工厂突袭 | 3v3（6P） | 仅中路 3v3 高资源 · 工厂突袭 | 同上；全图 18 军备、12 电力 |
| 工厂突袭 | 4v4（8P） | 仅中路 4v4 高资源 · 工厂突袭 | 同上；全图 24 军备、16 电力 |
| [钢铁熔炉 · 多资源](previews/MiddleLane-Rich.png) | 2v2（4P） | 仅中路 2v2 多资源 · 钢铁熔炉 | 四处侧路断桥，只能经中央平台交战；每家附近 3 军备、2 电力，全图 12 军备、8 电力 |
| 钢铁熔炉 · 多资源 | 3v3（6P） | 仅中路 3v3 多资源 · 钢铁熔炉 | 同上；全图 18 军备、12 电力 |
| [钢铁熔炉 V2](previews/MiddleLane-V2.png) | 3v3（6P） | 仅中路 3v3 · 钢铁熔炉 V2 | 四处侧路断桥；保留六人底图的出生点、11 个军备点和 6 个电力点 |
| 钢铁熔炉 V2 | 4v4（8P） | 仅中路 4v4 · 钢铁熔炉 V2 | 四处侧路断桥；每家附近 3 军备、2 电力 |
| 插件自带 · 钢铁迷宫 | 4v4（8P） | Labyrinth of Steel (8 players) | 6P 底图新增两个出生点；15 军备、8 电力，最多 8 队；使用 `recipes/` 中的原始配方运行时生成 |
| 插件自带 · 誓约高原 | 四人合作 | 誓约高原 · 四人守城 · 20 波 | 由 Oath Guard 4.0.4 使用；规则与联机安装见 [maps/OathGuard](../OathGuard/)，不在本次仅中路预设内 |

## 安装

1. 先退出游戏。备份现有的 `BepInEx/plugins/DoW4CustomMaps/`，并确认已安装适用于本游戏的 BepInEx 6。
2. 把 [插件的完整运行目录](../../plugins/DoW4CustomMaps/dist/DoW4CustomMaps/) 整个放进 `BepInEx/plugins/DoW4CustomMaps/`。该目录已经包含 `DoW4CustomMaps.dll`、`maps/`、`recipes/`、原版 `README.md` 与 MIT `LICENSE`；不要只复制 DLL。
3. 启动游戏。`BepInEx/LogOutput.log` 应出现 `DoW4 Custom Maps armed: 9 map(s)`；进入大厅后可在自定义地图中选到上表各图。
4. 仅体验新增预设时，不必安装 Oath Guard 或 OrkUnits。要加入誓约高原的誓约/波次规则才另装对应的 `maps/OathGuard` 版本；要使用毛哥机甲与技霸炮小车则另装 [OrkUnits 2.0.2](../../plugins/OrkUnits/)。

## 目录与文件

- 本目录的 `previews/` 是部署地图时从地图文件生成的俯视预览：橙色叉号是封闭/断桥位置，绿色虚线是保留的地面通道，金点为军备，蓝点为电力。它们是预览，不是可由游戏直接加载的地图。
- 实际安装的八张物化图（七张仅中路预设、誓约高原）位于 [插件目录的 `maps/`](../../plugins/DoW4CustomMaps/dist/DoW4CustomMaps/maps/)；每张图含 `meta.json`、`battlefield.json`、`battleplan.json`、`scenario.json` 及该图 `config/ScriptingTemplates/BaseTemplates/` 下的布局模板。钢铁迷宫没有物化目录，由 `recipes/HiveCity_Manufactorum_Custom_Labyrinth_8P.json` 在启动时构建。
- 插件 DLL 版本为 DoW4 Custom Maps `0.2.0`，上游作者 narfman0，MIT 许可。`dist/DoW4CustomMaps/README.md`、`LICENSE` 是随插件原样保留的上游文件。`plugins/DoW4CustomMaps/src/` 是从本机 0.2.0 程序集整理的参考源码，本次没有用它重新编译发行 DLL。

## 已核对的范围

本机 Steam `7153.120364`、BepInEx `6.0.0-be.793` 的启动日志记录：9 张图已 armed 并注册，八张物化图的配置在启动时正常读入。钢铁迷宫虽能注册，日志会对底图数据指纹发出警告（配方期望 `cc563469033ccf36`，当前底图数据为 `5cba0673e771b623`），首次尝试建议先用工厂突袭。现有记录不替代逐图完整对局、四台电脑真人联机或跨游戏版本的验证；更新游戏后请先看 `LogOutput.log` 中的 DoW4 Custom Maps 条目。

非官方玩家制作，与 KING Art Games、Deep Silver、Games Workshop 及相关权利方无关。
