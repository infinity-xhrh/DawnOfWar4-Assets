# 杀戮罐 · Killa Kans 模型与制作工程（1.2.0 外观）

[仓库首页](../../README.md)　·　[安装、玩法、渲染修复与插件说明](../../plugins/KillaKans/README.md)　·　[好友联机整包 2.1.0](../../plugins/FriendsUnits/)　·　[文件校验](SHA256SUMS.txt)

![红漆杀戮罐的武器组件展示渲染](previews/Kans.png)

为绿皮制作的 **Killa Kans 杀戮罐**小队外观。依照红色机甲参考照片，重做红漆、黄牙与金属磨损，保留动力爪和火箭臂，并自行制作哒咔枪、震荡枪、杀戮锯、喷火器等附加武器组件。最终运行模型由 32 根骨骼和动作蒙皮，枪口、火箭弹头与锯片跟在前臂上；本目录保存造型工程、渲染预览与生成脚本，运行文件在 [KillaKans 插件目录](../../plugins/KillaKans/)。

**1.1.1 / 1.2.0 更新的是运行渲染与联机补丁，模型、贴图、头像和本目录的展示预览没有变化**：1.1.1 起对每套私有车壳/武器/发光材质在 HDRP 校验后设置 `renderQueue=2225` 并回读，渲染层加入车辆层 7、移出地表层 6/10/11，修正地面纹理覆盖机身与武器；1.2.0 把杀戮罐接入四单位好友私人房。代码与回归检查见 [插件说明](../../plugins/KillaKans/README.md)。

| 预览 | 内容 |
| --- | --- |
| [`previews/Kans.png`](previews/Kans.png) | Blender/Cycles 展示渲染：不同武器组件与姿态。 |
| [`previews/test-four-alive.png`](previews/test-four-alive.png) | 单人遭遇战中的四台小队实机截图。 |
| [`previews/test-strike12.png`](previews/test-strike12.png) | 1.1.0 最终回归阶段的战斗截图。 |

## 制作文件

- [`model/KillaKans.blend`](model/KillaKans.blend) — `studio.py` 保存的 Blender 5.2 预览工程，含六组机甲、已打包的 `steel.png` 配色材质、灯光和相机。它是造型/头像/展示渲染工程，不是完整的游戏骨骼运行时；游戏用蒙皮网格是 `Kans.mesh`。
- [`source/forge.py`](source/forge.py) — 主网格/贴图生成脚本：重着色并合并图集、生成武器组件、按三代杀戮罐绑定蒙皮，写出 `payload/Kans.mesh`、`payload/steel.bin` 与中间 `kan.npz`/`steel.png`。脚本直接读取原制作机中的 `reference3/`、`geo3/` 等本机原始参考与提取文件；**这些原始游戏文件和中间缓存不在仓库中**，所以它不是脱离游戏资源的独立一键重建包。
- [`source/studio.py`](source/studio.py) — 读取 `kan.npz`/`steel.png` 布置六台模型，生成 `Kans.png`、头像与半身像并保存 `KillaKans.blend`。
- [`source/skin.py`](source/skin.py)、[`source/motion.py`](source/motion.py)、[`source/relic.py`](source/relic.py)、[`source/hk.py`](source/hk.py)、[`source/rigdata.py`](source/rigdata.py) — 读取本地三代装甲、绑定与动画数据的模型制作工具；只把重新拼装、重着色后的结果写进发行网格，不附带原始资源包或原始动作导出。
- [`source/verify.py`](source/verify.py)、[`source/audit.py`](source/audit.py)、[`source/articulation.py`](source/articulation.py)、[`source/rack_check.py`](source/rack_check.py)、[`source/battle_check.py`](source/battle_check.py) — 检查网格索引/三角面/贴图、正式 DLL 无调试入口、关节行程、挂点，以及已记录对局的回血、付费补员、武器保留与两套近战转向。`textures.py`、`parts3.py`、`measure3.py`、`extract.py`、`configs.py`、`index4.py`、`native.py`、`idxreinforce.py`、`units.py` 等研究/解包脚本一并归档供研究，部分同样依赖本机原始数据。

模型归档时从原工作目录重跑：`python audit.py` 输出 `Loaded rocket heads 3` 与 `Release binary, archive, geometry and normals checked`；`python verify.py payload` 输出各武器组件 **5569～6325** 个三角面并通过；`python battle_check.py` 的回血、付费补员、丢失武器恢复、火箭可见与双近战转向断言全部通过。1.2.0 插件补丁另在 [插件源码](../../plugins/KillaKans/src/) 归档了 `SurfaceTests`、`Observe.cs` 与实际 DLL 的 IL 顺序检查 `VerifySurface.ps1`。运行 DLL 与网格的最终对应见 [插件说明](../../plugins/KillaKans/README.md)。

## 运行文件与兼容性

游戏从 [plugins/KillaKans/dist/BepInEx/plugins/KillaKans/](../../plugins/KillaKans/dist/BepInEx/plugins/KillaKans/) 读取五个文件：`KillaKans.dll`、`Kans.mesh`、`steel.bin`、`portrait.png`、`bust.png`。1.2.0 只替换了 `KillaKans.dll`，四个模型资源与 1.1.0 相同；归档文件与本机安装版本、`KillaKans-1.2.0.zip` 和 `Friends-Units-2.1.0` 内的对应文件逐字节相符。它可与 OrkUnits 2.0.3 的毛哥机甲、技霸炮小车同时使用；单机可独立安装该目录，好友私人遭遇战请使用 [FriendsUnits 2.1.0](../../plugins/FriendsUnits/) 整包。多人部分经过离线检查，尚待真实多机实测。

非官方玩家自制作品，与游戏开发商、发行商及 Games Workshop 无关联。兽人与 Killa Kan 原设名称、游戏原始素材归相应权利方；本仓库不包含游戏安装包或未经加工的原始资源包。
