# DoW4 Custom Maps 0.2.0 · 完整地图包

[地图布局、游戏内标题与安装说明](../../maps/CustomMaps/README.md)　·　[仓库首页](../../README.md)

本目录保存能直接安装到 `BepInEx/plugins/` 的 DoW4 Custom Maps 0.2.0，以及本机新增地图所用配置。

## 内容

| 路径 | 用途 |
| --- | --- |
| `dist/DoW4CustomMaps/` | 完整运行目录。复制整个文件夹到游戏的 `BepInEx/plugins/`，其中含 DLL、八张物化地图预设、钢铁迷宫配方、上游 README 与 MIT LICENSE。 |
| `src/` | 从本机 0.2.0 程序集整理的参考源码；本次没有用这棵源码树重新编译或替换发行 DLL。 |
| `SHA256SUMS.txt` | `dist/DoW4CustomMaps/` 下每个运行文件的 SHA-256。 |

## 九张地图

- 新增：工厂突袭 2v2 / 3v3 / 4v4，钢铁熔炉 · 仅中路多资源 2v2 / 3v3，钢铁熔炉 V2 3v3 / 4v4。
- 随插件保留：钢铁迷宫 4v4，由原始配方运行时构建。
- 誓约高原 · 四人守城 · 20 波：供 Oath Guard 使用的物化地图预设；它是该地图包的依赖项，不是本次三种仅中路布局之一。完整的游戏内防守规则与发行包仍见 [maps/OathGuard](../../maps/OathGuard/README.md)。

## 来源与边界

上游为 narfman0 的 [DoW4 Custom Maps](https://github.com/narfman0/dow4-custom-maps)，MIT 许可；版权与许可原文保留在 `dist/DoW4CustomMaps/LICENSE`。本仓库的改动是地图预设与配方，不是对游戏本体或上游作者的认领。运行仍需要玩家自己的正版游戏与适用于该游戏的 BepInEx；`dist` 不包含 BepInEx、游戏程序集或原作资源包。

启动记录见 [地图说明](../../maps/CustomMaps/README.md#已核对的范围)。
