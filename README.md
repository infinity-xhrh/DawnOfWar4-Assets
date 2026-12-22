# 战争黎明 4 资产仓库

《战争黎明 IV》玩家自制的合作地图、可动兵模和插件。正式四人守城与三原体试兵场各自独立。

## F2 全选兵牌 · 1.0.0

战斗中单按 **F2** 选中自己的全部在场可控兵牌，包括已编组和屏幕外的部队。镜头位置和原有编组保持不变。原版第二个战略技能可用鼠标点击，**Ctrl+A** 仍按原版规则选择当前画面内的部队。

[下载 F2SelectAll 安装包](plugins/F2SelectAll/dist/F2SelectAll-1.0.0.zip) · [安装、停用与实测说明](plugins/F2SelectAll/README.md) · [源码](plugins/F2SelectAll/src/)

## 2026-12-22 更新 · 塔拉辛 1.3.0、杀戮罐 1.1.0 与 OrkUnits 2.0.3

本次补传可玩的 **无尽者塔拉辛 1.3.0**、新单位 **杀戮罐 1.1.0**，以及为这两个单位和实机渲染配套更新的 **OrkUnits 2.0.3**。交付文件均从本机最终的 Release 成品和整理后的源码包核对；与下方已有的 5.1.1 / 4.0.4 发布并存，没有新建 GitHub Release。

### 无尽者塔拉辛 · Solemnace 1.3.0

| ![塔拉辛的最终 Blender 渲染](assets/Trazyn/previews/Trazyn.png) | ![塔拉辛在单人遭遇战中的最终回归画面](assets/Trazyn/previews/trial-final.png) |
| --- | --- |
| 最终可编辑角色工程渲染 | 最终回归的本机单人遭遇战画面（Debug 构建） |

在单人遭遇战里选择太空死灵，点击带头像的指挥官卡或按 **左 Alt + T**。进入战场后，在古墓要塞的生产列表末尾以 **50 支配力、30 秒** 招募；开局未选择他的玩家看不到这一项。无情湮灭杖为近战 **200 DPS**，默认带 **4+ 特殊保护**；战甲栏可购买 **远古收集者**（30 支配力，传送一队巫妖卫士，120 秒冷却）与 **替身宿主**（40 支配力，由附近己方武士分担伤害）。原版两位死灵指挥官仍可选。

模型已按 18 个独立分件接入游戏动作，含三档网格、独立头像/半身像、行走/挥杖/披风与下摆运动。仅单人遭遇战；不支持联机、战役、远征、最后一战、誓约高原或 WaveDefense。旧版 1.0.0 阶段稿已被本目录的 1.3.0 成品替换；新版网格为 SOL4，DLL 与 `Solemnace.mesh` 必须配套。

[可编辑模型、动作工程与最终预览](assets/Trazyn/)　·　[安装、玩法与完整说明](plugins/Solemnace/README.md)　·　[审查与验证记录](plugins/Solemnace/REVIEW.md)　·　[可复制到游戏的插件目录](plugins/Solemnace/dist/BepInEx/plugins/Solemnace/)

### 杀戮罐 · Killa Kans 1.1.0

| ![杀戮罐与五种武器组件预览](assets/KillaKans/previews/Kans.png) | ![四台杀戮罐在单人遭遇战中](assets/KillaKans/previews/test-four-alive.png) |
| --- | --- |
| 红漆、黄牙、动力爪与五种武器组件 | 单人遭遇战实机画面 |

新的绿皮步行机甲小队。选绿皮，在本机废料场生产「杀戮罐」：285 征用、30 电力、20 Waaagh!，18 秒，占 6 人口；出厂两台共 3900 生命。左、中两个武器栏可分别给两台换装，可同装或混装，选项有哒咔、火箭、震荡枪、杀戮锯、喷火器；第三栏「再来两罐！」可把满编扩至四台。选中缺员小队按 **T** 可用原版付费补员，已装武器会随补回的武器手带回；脱战自动回血，阵亡单位需补员。

模型依照参考照片重做成红漆、黄牙与金属磨损外观，并额外制作四种武器组件；每台约 5600～6300 个三角面，接入行走、待机、两种近战和火箭等动作。支持普通单人遭遇战，可与本机 2.0.3 的毛哥机甲、技霸炮小车同时使用。DLL 与 `Kans.mesh` 必须一起更新；旧版或其他模组的单位不需要替换。

[模型工程与预览](assets/KillaKans/)　·　[完整玩法、安装与源码说明](plugins/KillaKans/README.md)　·　[可复制到游戏的插件目录](plugins/KillaKans/dist/BepInEx/plugins/KillaKans/)　·　[1.1.0 插件源码](plugins/KillaKans/src/)

### OrkUnits 2.0.3 · 毛哥机甲与技霸炮小车

| ![毛哥机甲 Ironjaw](assets/Morkanaut/previews/Morkanaut-Ironjaw.png) | ![技霸炮小车与炮手](assets/MekGunz/previews/MekGunz.png) |
| --- | --- |
| [毛哥机甲 · 可编辑模型](assets/Morkanaut/) | [技霸炮小车 · 可编辑模型](assets/MekGunz/) |

`Unit Foundry`、`Mek Gunz`、`Coop Gate Compat` 本次同步到 **2.0.3**，三个文件夹仍须整套安装。2.0.3 把两款自制载具的私有材质最终渲染队列固定为游戏车辆驱动材质使用的 **2225** 并校验写入结果，修正地面痕迹/履带叠到车壳的问题；另补齐炮车和机甲恢复渲染、还原落脚配置时的异常隔离与日志，并加入 65536 种渲染层掩码及 HDRP 校验模拟测试。单位、贴图、武器和数值未在 2.0.3 重做。

毛哥机甲在绿皮总部生产，也可选中总部按 F8；技霸炮小车在绿皮废料场生产。该版适用于本机 Steam `7153.120364`、BepInEx `6.0.0-be.793` 和 DoW4 Custom Maps `0.2.0`；誓约高原另需 Oath Guard `4.0.4`。请勿同时启用旧的 RedMork / 独立 Morkanaut。

[安装、单位、2.0.3 改动与验证记录](plugins/OrkUnits/README.md)　·　[可复制到游戏的插件目录](plugins/OrkUnits/dist/)　·　[2.0.3 插件源码](plugins/OrkUnits/src/)

## 仅中路地图 · DoW4 Custom Maps 0.2.0

| ![工厂突袭三种人数](maps/CustomMaps/previews/Factory-Middle.png) | ![钢铁熔炉仅中路多资源](maps/CustomMaps/previews/MiddleLane-Rich.png) | ![钢铁熔炉 V2](maps/CustomMaps/previews/MiddleLane-V2.png) |
| --- | --- | --- |
| 工厂突袭：2v2、3v3、4v4 | 钢铁熔炉：仅中路多资源，2v2、3v3 | 钢铁熔炉 V2：3v3、4v4 |

三种布局共七张仅中路预设：**工厂突袭**封闭三处道路，只能走中央工厂通道；**钢铁熔炉 · 多资源**和 **V2** 封闭四处侧路，只能经中央平台交战。预设保留或调整了资源点，使每家附近都有 3 个军备点、2 个电力点；V2 的 3v3 保留六人底图原有的 11 个军备点和 6 个电力点。连同插件自带的钢铁迷宫 4v4 和誓约高原 20 波，完整目录共注册 9 张地图。

[地图说明、ID 与预览](maps/CustomMaps/README.md)　·　[插件完整安装目录](plugins/DoW4CustomMaps/dist/DoW4CustomMaps/)　·　[插件整理源码](plugins/DoW4CustomMaps/src/)

## 誓约高原 · 三原体围城 5.1.1

四人合作防御　·　20 波　·　简体中文　·　英文配音　·　Steam Windows x64 `7153.120364`

**[四人联机包](https://github.com/infinity-xhrh/DawnOfWar4-Assets/releases/download/trinity-5.1.1/TrinityGuard-5.1.1-Coop.zip)**　·　[房主改表套件](https://github.com/infinity-xhrh/DawnOfWar4-Assets/releases/download/trinity-5.1.1/TrinityGuard-5.1.1-Host.zip)　·　[离线逐波试听](https://github.com/infinity-xhrh/DawnOfWar4-Assets/releases/download/trinity-5.1.1/FallenVox-5.1.1-Listen.html)　·　[5.1.1 全部下载](https://github.com/infinity-xhrh/DawnOfWar4-Assets/releases/tag/trinity-5.1.1)

和朋友直接玩，只需下载上面的联机包。四人退出游戏后完整解压，各运行 **01 安装或更新** 和 **02 联机核对**，确认联机码为 **`TG5-2FDC-6E58-4C15`**。房主创建私人大厅，按「防御」筛选，选择「誓约高原 · 三原体围城」。四人都放在队伍 1，进攻方由地图控制。

![堕落阿斯塔特的动态通讯与逐句试听](maps/TrinityGuard/previews/Listening.png)

守军有两分钟布防。前 19 波清场后各自选择誓约。三台堡主骑士、无畏与处决者、格克机甲、墓石和虚空龙分别考验不同防线。终战左翼为基里曼，右翼为圣吉列斯，中路是莱昂·艾尔庄森。三位均为 10 级，击倒原体可解除所在路线的军令。

堕落阿斯塔特通过左侧动态头像、27 段英文语音和中文字幕预告进攻。语音内置，联机无需单独装声音包。[动态配音选段](https://github.com/infinity-xhrh/DawnOfWar4-Assets/releases/download/trinity-5.1.1/FallenVox-5.1.1-Preview.mp4)　·　[完整连播 MP3](https://github.com/infinity-xhrh/DawnOfWar4-Assets/releases/download/trinity-5.1.1/FallenVox-5.1.1-Full.mp3)　·　[分轨、台词和动画工程](assets/FallenVox/)

[玩法与安装](maps/TrinityGuard/)　·　[20 波编辑表](maps/TrinityGuard/房主改表/四人防守-20波敌袭.xlsx)　·　[本机配音实测](maps/TrinityGuard/本机配音演练.md)　·　[插件源码](maps/TrinityGuard/source/)　·　[文件校验](CHECKSUMS.md)

本版本已完成本机安装和单人通讯演练。尚未验证四台电脑联机同步或默认编组完整通关。旧版与新版请分别组房。

## 历史版本 · 四人守城 4.0.4

**[4.0.4 联机包](https://github.com/infinity-xhrh/DawnOfWar4-Assets/releases/download/assets-2026.12.19/OathGuard-4.0.4-Coop.zip)**　·　[房主改表套件](https://github.com/infinity-xhrh/DawnOfWar4-Assets/releases/download/assets-2026.12.19/OathGuard-4.0.4-Host.zip)　·　[可动兵模整包](https://github.com/infinity-xhrh/DawnOfWar4-Assets/releases/download/assets-2026.12.19/Primarchs-Models.zip)　·　[独立试兵场](https://github.com/infinity-xhrh/DawnOfWar4-Assets/releases/download/assets-2026.12.19/PrimarchAtelier-1.3.0.zip)　·　[4.0.4 下载与校验](https://github.com/infinity-xhrh/DawnOfWar4-Assets/releases/tag/assets-2026.12.19)

![三位原体的可动兵模预览](assets/Primarchs/Previews/Three-Primarchs.png)


**Windows x64**　·　Steam `7153.120364`　·　Oath Guard `4.0.4`　·　联机码 **`OG4-3E92-9BAF-7CC4`**

1. 四人下载同一份 [联机包](https://github.com/infinity-xhrh/DawnOfWar4-Assets/releases/download/assets-2026.12.19/OathGuard-4.0.4-Coop.zip)，退出游戏，完整解压，运行「01 安装或更新」。如提示首次准备，从 Steam 进入主菜单后正常退出一次。
2. 各自运行「02 联机核对」，确认四人都通过检查且联机码相同。
3. 房主创建私人大厅，在「防御」筛选中选择 **誓约高原 · 四人守城 · 20 波**。四人进入队伍 1 的 A 至 D，进攻方由地图控制。

每位守军有 3 处军备点和 3 处电力点。前 19 波清场后，每人各自三选一。悬停在兵牌或右侧头像的徽记上可查看增益数值与期限。第 20 波敌方狮王莱昂·艾尔庄森带领 3 辆处决者坦克、5 台救赎者无畏、10 队剑卫、10 队终结者及辅助部队进攻。

| 清场后挑选誓约 | 悬停查看常驻与限时效果 |
| --- | --- |
| ![半透明选牌面板](maps/OathGuard/previews/正式07-半透明誓约三选一.jpeg) | ![兵牌悬停增益](maps/OathGuard/previews/正式11-兵牌限时减伤与常驻加成.jpeg) |

[安装与恢复](maps/OathGuard/联机安装说明.txt)　·　[20 波工作簿](maps/OathGuard/房主改表/四人防守-20波敌袭.xlsx)　·　[离线兵牌与敌袭速查](https://github.com/infinity-xhrh/DawnOfWar4-Assets/releases/download/assets-2026.12.19/OathGuard-4.0.4-Guide.html)　·　[地图及誓约源码](maps/OathGuard/source/)

## 编辑三位原体

| [基里曼](assets/Primarchs/01-Roboute-Guilliman/) | [圣吉列斯](assets/Primarchs/02-Sanguinius/) | [察合台可汗](assets/Primarchs/03-Jaghatai-Khan/) |
| :---: | :---: | :---: |
| ![基里曼](assets/Primarchs/Previews/G-HQ-hero.png) | ![圣吉列斯](assets/Primarchs/Previews/S-HQ-hero.png) | ![察合台可汗](assets/Primarchs/Previews/K-HQ-hero.png) |
| 19 个关节 | 27 个关节，含双翼 | 20 个关节 |

每人都有 Blender 精细分件工程、战斗工程和通用 GLB。三人各含待机、行进、挥砍和连贯演示动作。[可动兵模整包](https://github.com/infinity-xhrh/DawnOfWar4-Assets/releases/download/assets-2026.12.19/Primarchs-Models.zip) 另附视频和可离线旋转、逐帧检查的三维检阅页。

[打开与编辑](assets/Primarchs/打开与编辑.md)　·　[独立试兵场](maps/PrimarchTrial/)　·　[建模脚本](tools/primarchs/)　·　[原体实战截图](maps/PrimarchTrial/previews/)

试兵场仅供单人检阅，沿用本地游戏内狮王的动作和战斗数值。三位原体均未加入正式守城奖励池。

## 其他资料

- [下载优化插件](https://github.com/infinity-xhrh/DawnOfWar4-Assets/releases/download/assets-2026.12.19/CoopRender-7153.zip) · [单独下载 DLL 与安装说明](PerfPack/)　分辨率、阴影、后期与特效开关，按本机性能选用。
- [历史版本](archive/)　早期失落高原与双烽前线 4v4 的原始设计。请留意各版本的游戏依赖。
- [文件校验](CHECKSUMS.md)　复核下载文件和仓库中可编辑资产的 SHA-256。

4.0.4 本机已测试私人大厅配置、电脑队友对局、选牌与兵牌数值。狮王出场通过缩短前 19 波的演练验证。四台电脑同时联机、正式编组完整通关和跨机器性能增幅尚未验证。

这是非官方玩家项目。游戏本体、原版资源包和朋友提供的地图原件不在仓库中。第三方运行组件与依赖许可见相应发行包。
