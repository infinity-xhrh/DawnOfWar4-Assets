# 毛哥机甲 · Ironjaw

[仓库首页](../../README.md)　·　[运行插件 OrkUnits 2.0.2](../../plugins/OrkUnits/)　·　[文件校验](SHA256SUMS.txt)

![红漆铁牙毛哥机甲](previews/Morkanaut-Ironjaw.png)

为《战争黎明 IV》绿皮遭遇战重新雕刻的红色毛哥机甲（Morkanaut）「Ironjaw」。它的脸部以折面眉甲、窄红眼、带四根支臂的暖色眼炮、锯齿下颚与铁牙重做；保留红漆、腹部黄色标记、左右武器布局和机械爪。这是自制的可编辑网格与贴图工程，不是从原版游戏中解包的模型。

## 工程文件

| 路径 | 说明 |
| --- | --- |
| [`model/Morkanaut-Ironjaw.blend`](model/Morkanaut-Ironjaw.blend) | 最终高精度工程，含打包的颜料、金属磨损遮罩、发光、法线材质与展示灯光。 |
| [`previews/Morkanaut-Ironjaw.png`](previews/Morkanaut-Ironjaw.png) | 最终模型正面三分之四渲染。 |
| [`previews/Ironjaw-face.png`](previews/Ironjaw-face.png)、[`previews/Ironjaw-lods.png`](previews/Ironjaw-lods.png) | 脸部近景与最高档/低画质近景/低画质远景的三档对照。 |
| [`source/ironjaw.py`](source/ironjaw.py) | 主生成脚本：独立重建网格、分层材质、配色与展台，保存 `.blend`、`.mrk` 和主预览。使用 Blender 5.2.2 LTS 时的记录见原开发资料。 |
| [`source/detail12.py`](source/detail12.py)、[`source/pack12.py`](source/pack12.py) | 从同一批部件和关节导出中远景，再打包为最终的 `assets12/Morkanaut.lod` 与 `assets12/Morkanaut.mrk`。 |
| [`source/face12.py`](source/face12.py)、[`source/compare12.py`](source/compare12.py) | 重渲染脸部特写与三档对照。 |
| [`MorkWorkshop/fitting.log`](MorkWorkshop/fitting.log) | `ironjaw.py` 读取的座舱/关节在引擎中的实测帧；原始脚本按 `source/` 的父目录寻找它，所以在这里保留此相对路径。 |

## 最终运行资源

游戏实际加载的是 [OrkUnits 的 UnitFoundry 目录](../../plugins/OrkUnits/dist/BepInEx/plugins/UnitFoundry/) 中的两个打包文件，与 D:\Ai Work\UnitFoundry\assets12 的最终输出逐字节相同：

- `Morkanaut.lod`：8,418,946 字节，按镜头大小切换的五档网格（近到远三角形数约 146,614、59,142、36,396、22,644、17,652）。
- `Morkanaut.mrk`：23,462,549 字节，压缩的分件骨架姿态、颜料/金属粗糙度/发光贴图以及高画质额外使用的凹痕法线。

`UnitFoundry` 按游戏画质选择最精细档与贴图边长：低 512、中 1024、高最多 2048；低阴影/远景关闭本机的实时投影。模型只在符合条件的战斗里创建，护盾为模拟侧独立维护，细节与 2.0.2 联机兼容说明见 [OrkUnits 文档](../../plugins/OrkUnits/README.md)。

## 从脚本重建

完整工作区中的顺序为：Blender 后台执行 `ironjaw.py` → `detail12.py`，再用 Blender 随附的 Python（需要 NumPy）执行 `pack12.py`。`ironjaw.py` 会尝试利用已有 `foundry-12.npz` 缓存，否则重新计算贴图图集；随后产生 `Morkanaut-Ironjaw.blend/.mrk/.png`、`levels12.lod` 与 `assets12/`。`face12.py`、`compare12.py` 用于额外预览。脚本按 Blender 5.2.2 LTS 编写，需要本机安装的路径、Blender 及 NumPy；旧版本 Blender 的 API 或打包差异未验证。生成中间文件、缓存与本机绝对路径不随仓库分发，重建时输出到自己的新目录，保留本目录原件。

这些脚本与工程是玩家自制的非官方作品。原作单位名称与游戏素材归相应权利方，仓库不包含原版资源包；参考过《战争黎明 III》的公开设计资料，但发布工程只含重新制作的网格、贴图与代码。
