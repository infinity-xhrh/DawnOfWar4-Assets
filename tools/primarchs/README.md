# 兵模制作脚本

这里保留创建盔甲、头部、兵器、羽翼以及近中远三档战斗网格的 Blender Python 脚本。直接编辑请先打开 [六个可动工程](../../assets/Primarchs/) 中对应的 .blend 文件。工程已带骨架和动作，建议使用 Blender 4.5 LTS。

| 文件 | 用途 |
| --- | --- |
| core.py、figures.py、heads.py | 材质、分件与脸部塑形 |
| torso.py、armour.py、ornament.py、weapons.py | 躯干、护甲、装饰与武器 |
| wings.py、wingmarch.py、angel.py | 羽翼结构与地面步态 |
| fittings.py、combat.py、motion.py | 附属挂点、分级网格和动作 |
| director.py、reels.py、gallery.js | 检阅动作与离线展示 |

脚本保留制作时的工作目录约定，需要额外的 Blender 构建环境、头部拓扑输入和本地骨骼挂点缓存。仓库不包含游戏导出缓存，不能直接从空白目录一键复刻构建流程。模型使用和素材来源见 [打开与编辑](../../assets/Primarchs/打开与编辑.md)。
