# 技霸炮小车 · Mek Gunz Cart

[仓库首页](../../README.md)　·　[运行插件 OrkUnits 2.0.2](../../plugins/OrkUnits/)　·　[文件校验](SHA256SUMS.txt)

![黄色技霸炮小车与绿色炮手](previews/MekGunz.png)

在绿皮废料场生产的轻型炮车：四轮底盘、黄色磨损涂装、等离子炮与绿色兽人炮手。模型工程是 Blender 5.2.2 LTS 下制作的自定义重新拼装/雕刻，含可编辑的车体、炮、四个轮位和炮手；预览由 `garage.py --final` 生成。炮车在游戏中沿用原生 walker 骨架与动画，2.0.2 的插件为该单位克隆并压低落脚尘土配置，不修改原版单位。

## 工程文件

| 路径 | 说明 |
| --- | --- |
| [`model/MekGunz.blend`](model/MekGunz.blend) | 最终可编辑工程，材质贴图已打包。 |
| [`previews/MekGunz.png`](previews/MekGunz.png) | 最终展示渲染（1560 × 1160）。 |
| [`source/garage.py`](source/garage.py) | 主生成脚本：拼装车体、炮、轮胎与炮手，布置 Cycles 展台，带 `--final` 时打包贴图并保存工程。 |
| [`source/parts.py`](source/parts.py) | 炮车额外外壳、武器和细节的生成函数，由 `garage.py` 装入。 |
| [`source/finish.py`](source/finish.py)、[`source/textures.py`](source/textures.py) | 烘焙基色、遮罩、磨损与炮手配色，再打为运行时的 `Enamel.tex`。 |
| [`source/export.py`](source/export.py) | 将三个 LOD 的 Hull、Kannon、四个轮位导出为 `Runts.mesh`；由 `garage.py` 调用。 |
| [`source/grot.py`](source/grot.py) | 制作炮手中间数据的开发脚本。 |

## 最终运行资源

游戏从 [OrkUnits 的 MekGunz 目录](../../plugins/OrkUnits/dist/BepInEx/plugins/MekGunz/) 读取两个打包文件，与 D:\Ai Work\MekGunz\MekGunz 的最终输出逐字节相同：

- `Enamel.tex`：6,878,615 字节，压缩的 HDRP 基色/遮罩贴图。
- `Runts.mesh`：1,668,704 字节，三个 LOD 的压缩网格；LOD0 由车体、炮与四个独立轮位及炮手组成。

`MekGunz.dll`、生产接入、`Coop Gate Compat` 与 2.0.2 扬尘修正见 [OrkUnits 文档](../../plugins/OrkUnits/README.md)。本目录只保存模型及可编辑制作资料，不重复放置已验证的 DLL。

## 从脚本重建的边界

这些脚本按原制作机的 `D:\Ai Work\MekGunz` 工作目录编写，`garage.py` / `finish.py` 需要同级的 `src/` 提取中间文件（`.npz` 几何、若干从本机游戏提取并重着色的贴图 PNG）以及烘焙后的 `Gun.png`、`Drive.png`。**这些原版/提取中间文件不包含在仓库中**，所以此目录不是一键可重建包；它保留了自行制作部分的模型、材质工程、生成与打包代码供检查、修改和学习。需要重跑时，应先确认自己有权使用并自行准备所缺的中间文件，在独立工作目录调整路径，不要把本机提取结果当作可再分发资产。

非官方玩家作品，与游戏开发商、发行商及 Games Workshop 无关联。兽人、技霸枪（Mek Gun）等原设名称与游戏原始素材归相应权利方；本仓库不包含原版游戏安装包或原始资源包。
