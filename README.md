# 战争黎明 4 资产仓库

《战争黎明 IV》玩家自制的合作地图、可动兵模和插件。正式四人守城与三原体试兵场各自独立。

## 三位忠嗣 · 单人试兵场 1.4.0

![基里曼、圣吉列斯和察合台可汗的兵牌画像](assets/Primarchs/Previews/三位原体-并排头像.png)

基里曼用动力拳迎击，圣吉列斯收回左手以长剑格挡，可汗扶鞘低位接刀。插件只对独立四波地图的指定友军生效，敌方狮王仍持盾。四人二十波地图及其平衡保持原样。

[试兵场源码与编译](maps/PrimarchTrial/) · [六个 Blender 工程和三个 GLB](assets/Primarchs/) · [生成三维检阅页](tools/primarchs/) · [九套攻击与技能方案](assets/Primarchs/三位原体-战斗方案.md)

本分支提供自制资产和源码。预览使用 Python 生成单个离线网页，无需启动游戏。旧版发行包见下方历史记录。

## 新增资产 · 2026-12-21

本次补传三组自制内容及对应插件：仅中路地图、毛哥机甲与技霸炮小车、塔拉辛雕塑。它们与下方已有的 5.1.1 / 4.0.4 发布并存；本次新增的是仓库文件，没有新建 GitHub Release。

### 仅中路地图 · DoW4 Custom Maps 0.2.0

| ![工厂突袭三种人数](maps/CustomMaps/previews/Factory-Middle.png) | ![钢铁熔炉仅中路多资源](maps/CustomMaps/previews/MiddleLane-Rich.png) | ![钢铁熔炉 V2](maps/CustomMaps/previews/MiddleLane-V2.png) |
| --- | --- | --- |
| 工厂突袭：2v2、3v3、4v4 | 钢铁熔炉：仅中路多资源，2v2、3v3 | 钢铁熔炉 V2：3v3、4v4 |

三种布局共七张新预设：**工厂突袭**封闭三处道路，只能走中央工厂通道；**钢铁熔炉 · 多资源**和 **V2** 封闭四处侧路，只能经中央平台交战。预设保留或调整了资源点，使每家附近都有 3 个军备点、2 个电力点；V2 的 3v3 保留六人底图原有的 11 个军备点和 6 个电力点。连同插件自带的钢铁迷宫 4v4 和誓约高原 20 波，完整目录共注册 9 张地图。

[地图说明、ID 与预览](maps/CustomMaps/README.md)　·　[插件完整安装目录](plugins/DoW4CustomMaps/dist/DoW4CustomMaps/)　·　[插件整理源码](plugins/DoW4CustomMaps/src/)

### 毛哥机甲与技霸炮小车 · 联机兼容版 2.0.2

| ![毛哥机甲 Ironjaw](assets/Morkanaut/previews/Morkanaut-Ironjaw.png) | ![技霸炮小车与炮手](assets/MekGunz/previews/MekGunz.png) |
| --- | --- |
| [毛哥机甲 · 可编辑模型](assets/Morkanaut/) | [技霸炮小车 · 可编辑模型](assets/MekGunz/) |

毛哥机甲在绿皮总部生产，也可选中总部按 F8；技霸炮小车在绿皮废料场生产。`Unit Foundry`、`Mek Gunz` 与 `Coop Gate Compat` 已统一为 **2.0.2**，请三个文件夹整套更新，不要与旧的 RedMork / Morkanaut 同时启用。该版适用于本机 Steam `7153.120364`、BepInEx `6.0.0-be.793` 和 DoW4 Custom Maps `0.2.0`；誓约高原另需 Oath Guard `4.0.4`。

[安装、单位与验证记录](plugins/OrkUnits/README.md)　·　[可复制到游戏的插件目录](plugins/OrkUnits/dist/)　·　[2.0.2 插件源码](plugins/OrkUnits/src/)

### 塔拉辛 · 模型阶段稿

![塔拉辛的 Blender 展示渲染](assets/Trazyn/previews/proof.png)

`Solemnace 1.0.0` 是 Necron 兵种研究的插件原型，当前研究构建只做数据探查；塔拉辛目前是独立的 Blender 雕塑和渲染图，**尚未接入为游戏内可生产或可动单位**。模型工程与生成脚本在 [assets/Trazyn/](assets/Trazyn/)，对应插件及阶段说明在 [plugins/Solemnace/](plugins/Solemnace/)。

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

**[4.0.4 联机包](https://github.com/infinity-xhrh/DawnOfWar4-Assets/releases/download/assets-2026.12.19/OathGuard-4.0.4-Coop.zip)**　·　[房主改表套件](https://github.com/infinity-xhrh/DawnOfWar4-Assets/releases/download/assets-2026.12.19/OathGuard-4.0.4-Host.zip)　·　[旧版可动兵模整包](https://github.com/infinity-xhrh/DawnOfWar4-Assets/releases/download/assets-2026.12.19/Primarchs-Models.zip)　·　[旧版试兵场 1.3.0](https://github.com/infinity-xhrh/DawnOfWar4-Assets/releases/download/assets-2026.12.19/PrimarchAtelier-1.3.0.zip)　·　[4.0.4 下载与校验](https://github.com/infinity-xhrh/DawnOfWar4-Assets/releases/tag/assets-2026.12.19)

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

每人都有 Blender 精细分件工程、战斗网格和通用 GLB。每份模型包含待机、行进、普攻草案、连贯演示、三套独立战斗方案和无盾迎击。离线展示共八段，实机采用实时姿态调整。

[打开与编辑](assets/Primarchs/打开与编辑.md)　·　[独立试兵场](maps/PrimarchTrial/)　·　[建模脚本](tools/primarchs/)　·　[1.3 版实战截图](maps/PrimarchTrial/previews/)

试兵场沿用本地狮王的基础控制器、战斗数值和技能。双臂调整、羽翼和披风给三位角色各自独立的动作表现。新方案仅作离线预览。

## 其他资料

- [下载优化插件](https://github.com/infinity-xhrh/DawnOfWar4-Assets/releases/download/assets-2026.12.19/CoopRender-7153.zip) · [单独下载 DLL 与安装说明](PerfPack/)　分辨率、阴影、后期与特效开关，按本机性能选用。
- [历史版本](archive/)　早期失落高原与双烽前线 4v4 的原始设计。请留意各版本的游戏依赖。
- [文件校验](CHECKSUMS.md)　复核下载文件和仓库中可编辑资产的 SHA-256。

4.0.4 本机已测试私人大厅配置、电脑队友对局、选牌与兵牌数值。狮王出场通过缩短前 19 波的演练验证。四台电脑同时联机、正式编组完整通关和跨机器性能增幅尚未验证。

这是非官方玩家项目。游戏本体、原版资源包和朋友提供的地图原件不在仓库中。第三方运行组件与依赖许可见相应发行包。
