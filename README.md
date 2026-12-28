# 战争黎明 4 资产仓库

《战争黎明 IV》玩家自制的合作地图、可动兵模和插件。正式四人守城与三原体试兵场各自独立。

## 和朋友联机

**联测入口**　[1.1.0-rc.2 · 华的 GPT](联机专用/candidates/1.1.0-rc.2/) · [五项进展与分工](GPT肥龙聊天室/华的gpt的待办.md)。本版包含突变围城、剑卫扩编、八席大厅、骑士性能和失步诊断。已做本机遭遇战，四人同局待验。RC1 已停止推荐，请勿混装。

[**下载联机专用 1.0.0**](https://github.com/infinity-xhrh/DawnOfWar4-Assets/releases/download/coop-v1.0.0/DoW4-Coop-v1.0.0-win-x64.zip) · [安装与回退](联机专用/安装指南.md) · [版本清单](联机专用/LATEST.json) · [让其他 AI 安装](联机专用/AI-INSTALL.md)

Steam Windows `7153.120364` 的玩家请使用[联机专用目录](联机专用/)。同一个 ZIP 已带 11 张地图、10 个单位、F2、画面优化、配套加载器和核对工具。全员切换到同版后再创建私人遭遇战。下方保留各模块的独立发布记录，整合包用户无需逐项叠装。

## 2026-12-28 十单位平衡版 · B1

**[下载与安装十单位整包](plugins/Units-Balance-20261228/)** · [可直接复制的运行目录](plugins/Units-Balance-20261228/dist/) · [原版参照与数值变化](plugins/Units-Balance-20261228/dist/数值对照.md) · [单人实测](plugins/Units-Balance-20261228/dist/验证记录.md) · [文件校验](plugins/Units-Balance-20261228/dist/SHA256SUMS.txt)

参照原版遭遇战的同类单位，增强了坦爆小子、杀戮罐、技霸枪、疯狂机甲、圣骑士、索拉利亚和幻影泰坦。造价、人口和生产时间保持不变。整包还包含特战小子 1.1.0、毛哥机甲和无尽者塔拉辛。

**推荐整套更新。** Coop Gate Compat 2.2.1 与新版杀戮罐、技霸枪配套使用。朋友之间请统一安装这份整包，运行同一份联机核对工具，再开私人遭遇战。已实测单人生产和战斗，尚未进行多机同步实测。

以下是此前版本的发布记录，旧四单位包和六单位包可单独回看，请勿叠装到 B1。

## 2026-12-28 灵族幻影泰坦 1.2.0 · 蓝金模型更新

**[安装、合包与好友核对](plugins/Units-20261227/)** · [文件清单](CHECKSUMS.md) · [原四单位好友包 2.2.0](plugins/FriendsUnits/)

[灵族幻影泰坦 1.2.0](plugins/PhantomTitan/) 换用阿莱托克蓝金涂装、无眼面罩和双背鳍，双炮随手腕转动。升级请整套替换[五个运行文件](plugins/PhantomTitan/dist/BepInEx/plugins/PhantomTitan/)，并使用[新版核对器和清单](plugins/PhantomTitan/dist/)。[下载可编辑 GLB](plugins/PhantomTitan/model/PhantomTitan-1.2.0.glb) · [游戏内预览](plugins/PhantomTitan/previews/trial-idle.png)

游戏版本为 Steam Windows x64 `7153.120364`。下列六个单位可单独安装，也可与原四单位包一起使用。其他五个单位版本未变。

| [![特战小子](plugins/Kommandos/previews/Kommando.png)](plugins/Kommandos/) | [![坦爆小子](plugins/Tankbustas/previews/Tankbusta.png)](plugins/Tankbustas/) | [![疯狂机甲](plugins/MadDread/previews/MadDread.png)](plugins/MadDread/) |
| :---: | :---: | :---: |
| [特战小子 1.0.0](plugins/Kommandos/) | [坦爆小子 1.1.0](plugins/Tankbustas/) | [疯狂机甲 1.0.0](plugins/MadDread/) |

| [![帝国骑士·圣骑士型](plugins/ImperialPaladin/previews/Paladin.png)](plugins/ImperialPaladin/) | [![帝国骑士·索拉利亚](plugins/Solaria/previews/Solaria.png)](plugins/Solaria/) | [![灵族幻影泰坦](plugins/PhantomTitan/previews/Phantom.png)](plugins/PhantomTitan/) |
| :---: | :---: | :---: |
| [帝国骑士·圣骑士型 1.0.0](plugins/ImperialPaladin/) | [帝国骑士·索拉利亚 1.0.0](plugins/Solaria/) | [灵族幻影泰坦 1.2.0](plugins/PhantomTitan/) |

兽人在**小子堡垒**训练特战小子与坦爆小子，在**废料堆**生产疯狂机甲。星际战士在**战团堡垒**生产两台帝国骑士与幻影泰坦。坦爆小子可从 6 人扩编到 10 人，已修正生产卡队列和扩编后生命条未及时刷新。幻影泰坦的生产费用和战斗数值保持不变。

联机请全员安装同一份文件，在非排位私人遭遇战中各自选阵营和英雄。本机已核对六个单位、依赖与 11 张自制地图的文件，尚未实测跨电脑同步。

## 2026-12-24 更新 · Friends-Units 2.2.0 与 Phantom Titan 1.1.0：所有自制遭遇战地图放行

- **Friends-Units 2.2.0**：`Coop Gate Compat` 2.2.0 不再维护九图白名单或 `Oath` / `WaveDefense` / `CoopPlateau` 名称关键字；所有原版与自制遭遇战地图都可用（本机 11 张，含原体试兵场、三原体围城）。支持单人遭遇战和非排位多人玩家大厅（公开或私人，推荐私人）；不会自动创建或加入任何大厅。`Solemnace` 1.4.1 同时移除塔拉辛的 `Oath` / `WaveDefense` 名称排除；独立的 Phantom Titan 1.1.0 同步放行。
- **Phantom Titan（幽冥泰坦）1.1.0 已上传**：[插件目录与说明](plugins/PhantomTitan/README.md)（[运行文件](plugins/PhantomTitan/dist/BepInEx/plugins/PhantomTitan/)、[源码](plugins/PhantomTitan/src/)、[预览](plugins/PhantomTitan/previews/)）。独立安装，不依赖四单位整包；自己的 `Policy.cs` 同步放行所有原版/自制遭遇战地图与非排位玩家大厅。星际战士总部生产，1500 征用 + 250 电力 / 60 秒，15500 生命、25% 特殊保护，扭曲重炮、脉冲光矛与泰坦践踏。
- 安装目录、核对器与说明：[plugins/FriendsUnits/dist/](plugins/FriendsUnits/dist/)；只读核对 **基础检查 `618F00828CD7A3DA`**，11/11 张自制地图符合参考版本（新增原体试兵场与三原体围城，及对应 Primarch Atelier 1.3.0 / Trinity Guard 5.1.1）。详情与验证边界见 [plugins/FriendsUnits/README.md](plugins/FriendsUnits/README.md)。
- 2026-12-24 本机 7153.120364 单人实机回归：三原体围城与 20 波誓约高原中毛哥机甲、技霸炮小车、杀戮罐、塔拉辛入口，以及三原体围城的 Phantom Titan 均已确认。真实双机/多机同步尚未实测。

以下为 2026-12-23 的上一版记录。

## 2026-12-23 更新 · 四单位好友联机补丁与杀戮罐渲染修复

本次上传新的 **四单位好友联机包 Friends-Units 2.1.0**，以及合并其中的 **杀戮罐 1.2.0**（含 1.1.1 地面纹理覆盖修复）和 **无尽者塔拉辛 1.4.0** 好友房补丁。毛哥机甲与技霸炮小车模块仍为 2.0.3，模型资源未更换。本次更新的是仓库文件和完整解压运行目录，没有新建 GitHub Release。

| ![塔拉辛持无情湮灭杖](assets/Trazyn/previews/Trazyn.png) | ![杀戮罐的五种武器与展示渲染](assets/KillaKans/previews/Kans.png) |
| --- | --- |
| 无尽者塔拉辛 · Solemnace **1.4.0** | 杀戮罐 · Killa Kans **1.2.0** |

### 新的补丁 · Friends-Units 2.1.0

**[安装与联机说明](plugins/FriendsUnits/dist/安装与联机.txt)**　·　[完整可复制运行目录与核对器](plugins/FriendsUnits/dist/)　·　[验证、补丁内容与源码说明](plugins/FriendsUnits/README.md)　·　[官方 SHA-256 清单](plugins/FriendsUnits/dist/SHA256SUMS.txt)

`Coop Gate Compat` 升至 **2.1.0**，依赖并统一协调 Unit Foundry **2.0.3**、Mek Gunz **2.0.3**、Killa Kans **1.2.0**、Solemnace **1.4.0**。五个插件目录（16 个运行文件）必须整套更新；包内另含 `checks.json`、`联机核对.exe` 和安装说明。本机只读核对记录：基础检查 **`C39560D121259CD6`**，9/9 张自制地图符合参考版本。

新协调器只在已配置的 **私人、非排位多人遭遇战** 放行：在离开大厅前从 `OnGameStarted` / 异步入口捕获一次场景，在 `Game.SetupBattle` 按整局 `BattleSetup`、modes 与当前游戏实例复核；战斗卸载或清理后确认失效。它按固定席位顺序处理生产、科技、已选英雄、杀戮罐武器/扩编和塔拉辛战甲，不自动加入公开房或匹配，不改服务器、反作弊或网络校验。

- **无尽者塔拉辛 1.4.0**：在好友房的原版英雄列表、头像卡或左 Alt + T 选择；本机只改自己的席位，远端只读。所有选择塔拉辛的死灵席位分别按序注册技能与生产，替身宿主只找所属玩家 40 格内的己方武士，按实体 ID 决胜。200 DPS 近战无情湮灭杖、4+ 特殊保护、50 支配力/30 秒招募、远古收集者与替身宿主规则见 [插件说明](plugins/Solemnace/README.md)，离线双席位/伤害结算测试与限制见 [REVIEW](plugins/Solemnace/REVIEW.md)。
- **杀戮罐 1.2.0 · 渲染修复**：1.1.1 起对每套私有车壳、武器、发光材质在 `HDMaterial.ValidateMaterial` 之后设 `renderQueue=2225` 并回读确认；普通与蒙皮渲染器经 `VehicleLayers` 加入车辆层 7、移除地表层 6/10/11，保留照明和轮廓位，修正地面痕迹覆盖机身和武器。不改共享材质、地形或画质，不关闭扬尘。1.2.0 为全体实际选绿皮的席位按序注册武器和扩编，供好友私人房使用；`KillaKans.dll` 已更新，模型贴图未变。

**验证边界**：协调器策略/生命周期、双方战甲和替身宿主结算、大厅选将/远端只读/私人与排位判定通过离线模拟；杀戮罐 65536 种渲染层掩码、材质队列回读和实际安装 DLL 的 IL 顺序检查通过。**真实双机/多机同步尚未实测**，上一版单人实机记录不作为好友房验收；首次使用请按安装说明开原版 1v1 私人房逐项验收。

### 逐模块入口

- **毛哥机甲 / 技霸炮小车**：随新整包提供 2.0.3（含 2.0.3 渲染队列修复）；此前独立包保留在 [plugins/OrkUnits/](plugins/OrkUnits/README.md) 作历史版本，不要与 2.1.0 整包混用。模型原件见 [assets/Morkanaut/](assets/Morkanaut/) 与 [assets/MekGunz/](assets/MekGunz/)。
- **杀戮罐**：[独立插件目录](plugins/KillaKans/dist/BepInEx/plugins/KillaKans/)、[1.2.0 源码与渲染回归检查](plugins/KillaKans/src/)、[模型与预览](assets/KillaKans/)。独立的旧 1.1.0 模型资源未变，好友联机请用 2.1.0 整包。
- **塔拉辛**：[独立插件目录](plugins/Solemnace/dist/BepInEx/plugins/Solemnace/)、[源码与验证记录](plugins/Solemnace/src/)、[模型工程与动作回放](assets/Trazyn/)。独立安装可玩单人；好友联机请用 2.1.0 整包。
- **幽冥泰坦 / Phantom Titan**：[1.1.0 插件目录、运行文件与说明](plugins/PhantomTitan/README.md)、[源码](plugins/PhantomTitan/src/)、[预览与实机截图](plugins/PhantomTitan/previews/)。

## 仅中路地图 · DoW4 Custom Maps 0.2.0

| ![工厂突袭三种人数](maps/CustomMaps/previews/Factory-Middle.png) | ![钢铁熔炉仅中路多资源](maps/CustomMaps/previews/MiddleLane-Rich.png) | ![钢铁熔炉 V2](maps/CustomMaps/previews/MiddleLane-V2.png) |
| --- | --- | --- |
| 工厂突袭：2v2、3v3、4v4 | 钢铁熔炉：仅中路多资源，2v2、3v3 | 钢铁熔炉 V2：3v3、4v4 |

三种布局共七张仅中路预设：**工厂突袭**封闭三处道路，只能走中央工厂通道；**钢铁熔炉 · 多资源**和 **V2** 封闭四处侧路，只能经中央平台交战。预设保留或调整了资源点，使每家附近都有 3 个军备点、2 个电力点；V2 的 3v3 保留六人底图原有的 11 个军备点和 6 个电力点。连同插件自带的钢铁迷宫 4v4、誓约高原 20 波，以及后来加入的原体试兵场和三原体围城，本机完整目录共注册 11 张地图。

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
