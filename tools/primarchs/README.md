# 三位忠嗣 · 建模与动作检阅

## 直接看三维动画

下载本分支完整源码，在仓库根目录执行以下命令。生成器只用 Python 3.9 或更新版本的标准库，无需游戏或 Blender。

```powershell
python tools/primarchs/build_viewer.py
```

用支持 WebGL 2 的浏览器打开 `.build/Primarchs-1.4.0.html`。该页可离线打开或单独复制给朋友。若之前的同名页面内容不同，生成器会停止，请先将旧页改名。若本机有 Node.js 18 或更新版本，可额外执行 `node tools/primarchs/gallery_check.cjs` 核对嵌入的网格、动作和关节。

默认查看无盾迎击。按 0 至 3 切换全体或单人，空格暂停，方向键逐帧检查，A、B、C 观看对应方案，Home 复位镜头。生成的页面只含自制网格、画像、展示动作和示意特效。技能参数与特效仅供选案，均未接入战斗结算。

[编辑工程与动作索引](../../assets/Primarchs/打开与编辑.md) · [九套战斗方案](../../assets/Primarchs/三位原体-战斗方案.md) · [单人地图源码](../../maps/PrimarchTrial/)

## 制作脚本

| 文件 | 用途 |
| --- | --- |
| core.py、figures.py、heads.py | 材质、分件与头部塑形 |
| torso.py、armour.py、ornament.py、regalia.py、weapons.py | 躯干、甲片、徽记、发饰和武器 |
| wings.py、wingmarch.py、angel.py、fieldangel.py | 羽翼与地面行军姿态 |
| fittings.py、combat.py、motion.py、roundtrip.py | 挂点、三级网格、骨架动画和导出回读 |
| director.py、choreography.py、flight.py | 前七段自编动作与附加翼部演出 |
| Intercept.cs、Carry.cs | 为展示数据添加第八段迎击，调整可汗前七段动作中持鞘手的位置 |
| techniques.json、gallery.html、gallery.js、build_viewer.py | 战斗方案、离线 3D 渲染、界面与打包 |

`assets/Primarchs/Motion` 中每个 pose 文件以 32 位小端帧数开头。每帧按 P4M4 骨架顺序写入位置 XYZ 和四元数 XYZW，共七个小端单精度数。八段各含 73、33、57、145、85、85、85、73 帧，合计 636。profiles.json 用于按各段动作取景。sockets.json 标出武器和足部的局部挂点。插件测试中的 test 文件是前七段的输入流，和此处完成解算的 pose 文件用途不同。

建模脚本保留 Blender 4.5 制作时的工作目录约定，需要头部拓扑输入及本地挂点缓存，仓库不含原版游戏导出缓存。从空目录完整重做雕刻需补齐这些输入。两个 C# 烘焙工具各自含 Main 入口，分别与 [PrimarchData.cs](../../maps/PrimarchTrial/source/PrimarchData.cs) 编译，在临时工作副本中操作。请勿直接向 Motion 中的原件写入。
