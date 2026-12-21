# 塔拉辛 · Solemnace 雕塑阶段稿

[仓库首页](../../README.md)　·　[研究插件 Solemnace 1.0.0](../../plugins/Solemnace/)　·　[文件校验](SHA256SUMS.txt)

![塔拉辛持湮灭杖的展示渲染](previews/proof.png)

太空死灵无尽者塔拉辛（Trazyn the Infinite）的 Blender 阶段稿。画面是独立的展示雕塑：青绿漆与黑曜石色甲片、古金纹饰、甲虫徽记、骨色胸腹甲与垂饰，一手持泛绿光的湮灭杖，立于圆形展台。它是模型与渲染成果，**不是游戏内已实装的可动单位**；对应的 Solemnace 插件目前只做到数据探查，详见下方边界。

## 工程文件

| 路径 | 说明 |
| --- | --- |
| [`model/Trazyn.blend`](model/Trazyn.blend) | Blender 最终阶段稿，含角色分件、材质、灯光、正交相机、圆形展台与场景。 |
| [`previews/proof.png`](previews/proof.png) | Blender Cycles 展示渲染的阶段预览图。 |
| [`source/sculpt.py`](source/sculpt.py) | Blender Python 生成脚本：从空场景生成网格分件、材质、父子关节关系、展台、相机和照明，打包保存 `.blend` 并设置渲染输出。 |

## 重新生成

脚本面向 Blender 5.x，用 Blender 的 Python 执行；第 5 行的 `D=Path(r'E:/SteamLibrary/steamapps/common/DawnOfWar4/Trazyn')` 是原制作机的输出目录，运行前改到自己的新目录。脚本假定当前场景为空（`assert not list(S.objects)`），建议用 `blender -b --factory-startup -P source/sculpt.py`；它会保存同名 `Trazyn.blend` 并渲染 `Trazyn.png`。仓库中的预览名为 `proof.png`，是本次阶段成果的留档；重跑时不要把输出写回并覆盖自己的原件。

生成一次的中间网格与最终 `.blend` 已在工程中；不依赖 BepInEx、游戏程序集或游戏原始资源包。`rig.py`、`catalog.py`、`api.py` 等另一批只在本机用于查询死灵单位/骨架与游戏索引的研究草稿没有收入本目录，也不影响打开或重建这份纯程序生成的雕塑。

## 与游戏的当前关系

当前未完成：将工程转换为游戏网格/材质与骨架、导入单位、武器或生产栏注册、动画、平衡和联机校验。因此本目录提供的是可继续开发的模型原件与预览；[Solemnace 插件](../../plugins/Solemnace/README.md) 是同一研究方向的原型脚手架，不应被当作已完成的塔拉辛模组安装说明。

非官方玩家同人作品；Warhammer、Necron、Trazyn 及相关名称归 Games Workshop 等权利方。仓库不包含游戏原始模型、贴图包或程序集。
