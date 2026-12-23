# 无尽者塔拉辛 · 可编辑模型与动作工程

[仓库首页](../../README.md)　·　[安装插件 Solemnace 1.4.0 与完整玩法](../../plugins/Solemnace/README.md)　·　[审查与验证记录](../../plugins/Solemnace/REVIEW.md)　·　[好友联机整包 2.1.0](../../plugins/FriendsUnits/)　·　[文件校验](SHA256SUMS.txt)

![塔拉辛持无情湮灭杖的最终渲染](previews/Trazyn.png)

太空死灵无尽者塔拉辛（Trazyn the Infinite）的成品角色工程。青绿漆与黑曜石色甲片、古金纹饰、骨色胸腹甲与垂饰，手持泛绿光的无情湮灭杖。角色从 1.3.0 起已在游戏的单人遭遇战中作为可招募英雄运行；**1.4.0 的好友房补丁位于插件，模型、三档网格、头像与立绘沿用上一版**。本目录保留可继续编辑的美术工程、网格制作脚本和成品预览，完整可编译插件源码在 [plugins/Solemnace/src/](../../plugins/Solemnace/src/)。

## 工程与预览

| 路径 | 说明 |
| --- | --- |
| [`model/Trazyn.blend`](model/Trazyn.blend) | Blender 5.2 可编辑角色工程。第一个集合为角色、独立分件和材质，第二个集合为棚拍灯光、相机与底座；底座不随角色进入游戏。 |
| [`model/MotionStudy.blend`](model/MotionStudy.blend) | 动作回放工程：来自测试局实际关节旋转，移除地图位移与整体朝向，打开后按空格播放，便于观察脚步、握杖、前饰与披风。 |
| [`previews/Trazyn.png`](previews/Trazyn.png) | 最终高分辨率角色渲染。 |
| [`previews/portrait.png`](previews/portrait.png)、[`previews/bust.png`](previews/bust.png) | 游戏内独立头像与半身像的原创立绘。 |
| [`previews/trial-final.png`](previews/trial-final.png) | 最终回归测试的单人遭遇战实机画面（Debug 构建；试验程序补过支配力，正式版不会）。 |

## 制作与打包

`source/` 是便于随模型查看的脚本副本；数据文件、完整可运行相对布局和验证记录在 [plugins/Solemnace/src/](../../plugins/Solemnace/src/)，重跑时以该整理源码包为准。

- [`source/sculpt.py`](source/sculpt.py)：在空场景程序化生成角色分件、材质、分组关系、展台、照明与相机。它按 Blender 5.x 编写；运行前按自己的输出目录和 Blender 配置调整。
- [`source/pack.py`](source/pack.py)：从已打开的工程读取网格、分件及环境遮蔽，写出三档 SOL4 游戏网格 `Solemnace.mesh`。
- [`source/verify.py`](source/verify.py)：与同目录的 `Solemnace.mesh` 核对 SOL4 版本、18 个分组、3 个 LOD、材质坐标、索引与退化三角形。本次在整理源码包中重跑输出：三档分别为 **132314、100542、26904** 个三角形，退化三角形为 0，结果 `OK`。
- [`source/motionread.py`](source/motionread.py)：仅在原制作机读取本地 Unity 动作作节奏和位移分析，报告不导出原版动画轨道；它依赖 `UnityPy` 和玩家自己的游戏资源，不在仓库内。测量摘要见 [motion-review.txt](../../plugins/Solemnace/src/motion-review.txt)。
- [`source/playback.py`](source/playback.py)、[`source/checkpose.py`](source/checkpose.py)：从本模组测试局记录的 `study.bin` 生成动作工程，并对 `movement.bin` 的 932 帧姿势核对握点、杖杆间隙与脚/下摆离地。本次重跑 `checkpose.py movement.bin`：握点偏差 0，杖杆/下摆离地检查无负值，结果 `OK`。

游戏实际加载的是 [Solemnace 运行目录](../../plugins/Solemnace/dist/BepInEx/plugins/Solemnace/) 中的 `Trazyn.dll`、`Solemnace.mesh`、`portrait.png` 与 `bust.png`。1.4.0 只更新了 `Trazyn.dll` 及相关插件源码，其余三项资源未变。整理后的源码、动作数据、预览及测试记录保存在 [plugins/Solemnace/src/](../../plugins/Solemnace/src/)；完整联机安装建议使用 [Friends-Units 2.1.0](../../plugins/FriendsUnits/) 整包。

## 游戏内边界

Solemnace 1.4.0 可单独用于普通单人遭遇战；好友私人遭遇战须全员使用含 Coop Gate Compat 2.1.0 的四单位整包。公开房、匹配、排位、战役、远征、最后一战、誓约高原、WaveDefense 及多人读档不启用塔拉辛。上一版 1.3.0 完成了本机单人实机验证；1.4.0 的多人选将、按席位注册与替身宿主结算通过了离线模拟，真实多机仍待实测，不能把上版单人日志当成联机验收。详情、限制与测试输出见 [REVIEW.md](../../plugins/Solemnace/REVIEW.md)。

非官方玩家同人作品；Warhammer、Necron、Trazyn 及相关名称归 Games Workshop 等权利方。仓库不包含原版游戏模型、贴图包、动作文件或程序集。
