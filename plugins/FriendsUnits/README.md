# 四单位好友联机包 · Friends-Units 2.1.0

[仓库首页](../../README.md)　·　[完整安装目录与官方校验清单](dist/SHA256SUMS.txt)　·　[安装与联机说明](dist/安装与联机.txt)　·　[本机只读核对记录](verification.txt)　·　[完整源码](src/)

| ![无尽者塔拉辛](../../assets/Trazyn/previews/Trazyn.png) | ![杀戮罐武器与展示渲染](../../assets/KillaKans/previews/Kans.png) |
| --- | --- |

本包把 **毛哥机甲、技霸炮小车、杀戮罐、无尽者塔拉辛** 四个自制单位放进同一份补丁，由新的 **Coop Gate Compat 2.1.0** 统一协调。目标场景是全员安装同一版本的自建私人遭遇战，也保留单机遭遇战。公开房、匹配、排位、战役、远征、最后一战和多人读档不在支持范围。

> **验证边界**：准入、席位、战甲、伤害转移、材质和包内文件经过离线模拟/本机只读核对；**尚未完成两台或更多电脑的真实多人实测**。请先按安装说明用原版 1v1 私人房逐项验收。核对码只证明本机文件符合清单，不能证明跨机同步。

## 包内容

`dist/` 是从本机最终导出包逐字节归档的解压目录，共 16 个运行文件和 4 个说明/核对文件：

| 模块 | 版本 | 作用 |
| --- | --- | --- |
| `CoopGateCompat` | **2.1.0** | 统一联机准入与生命周期；在 `Game.SetupBattle` 依据整局配置协调四个单位。依赖 Unit Foundry 2.0.3、Mek Gunz 2.0.3、Killa Kans 1.2.0、Solemnace 1.4.0。 |
| `UnitFoundry` | 2.0.3 | 毛哥机甲、装甲/护盾、生产；模型 `Morkanaut.lod/.mrk` 未更换。 |
| `MekGunz` | 2.0.3 | 技霸炮小车；`Enamel.tex/Runts.mesh` 未更换。 |
| `KillaKans` | **1.2.0** | 杀戮罐；含 1.1.1 的地面纹理覆盖修复、1.2.0 的私人房注册与补员/改装协调；模型资源未更换。 |
| `Solemnace` | **1.4.0** | 无尽者塔拉辛；好友房选将、按席位注册战甲与多人替身宿主结算；网格和立绘未更换。 |

`dist/BepInEx/plugins/` 可直接复制到游戏外层 `DawnOfWar4/`。五个目录必须整套使用。`dist/checks.json` 是核对基准，`dist/联机核对.exe` 只读本机文件、不启动游戏、不访问网络；`dist/安装与联机.txt` 有备份、安装、私人房流程和双机验收步骤。官方 `dist/SHA256SUMS.txt` 给出整个导出目录的校验值。

## 这次补丁改了什么

- **私人房准入只认已配置的私人遭遇战**：`CoopGateCompat/Policy.cs` 要求多人模式、非排位、多人类型大厅、`LobbyVisibility.Private`、BattleSetup modes 为 10 或 11，且地图不是受限防守图；自家九图仍在精确白名单。`Plugin.cs` 在 `SetupGame` 清掉旧的启动判断，在 `OnGameStarted` 及异步入口离房前捕获一次场景；`SetupBattle` 再核对当前 `BattleSetup` 与游戏实例。确认的 `BattleSetup` 只对当次战斗生效，退出/清理即失效。
- **杀戮罐与塔拉辛接入同一门禁**：协调插件把只读判定注入 `KillaKans.Plugin.FriendBattle` 与 `Solemnace.Plugin.FriendBattle/FriendLobby`。未安装协调器时它们仍可用于各自允许的单人遭遇战，但不能凭旧版协调器使用好友联机。
- **杀戮罐 1.2.0**：全体绿皮席位按 `BattleSlotId` 排序注册，只对开战配置中实际选绿皮的席位安装武器与扩编，不再只认本机或房主。1.1.1 的渲染修复随 DLL 一起交付：每套私有材质在 HDRP 校验后设 `renderQueue=2225` 并回读；车壳/武器渲染器统一通过 `HullSurface.VehicleLayers` 加车辆层 7、移出地表层 6/10/11；不改共享材质、地形或画质，也不关闭扬尘。详见 [KillaKans 说明](../KillaKans/README.md)。
- **塔拉辛 1.4.0**：从原版英雄列表、头像卡或左 Alt + T 选择；私人大厅只允许本机改自己的席位，远端选择只读。开战时收集全体选择塔拉辛的死灵席位并按编号排序，分别注册战甲选项、古墓要塞生产与替身宿主。生产项使用固定 ID；宿主只找所属玩家 40 格内的己方死灵武士，距离相同时按实体 ID 决胜，结算状态只依赖模拟。详见 [Solemnace 说明](../Solemnace/README.md) 与 [审查记录](../Solemnace/REVIEW.md)。
- **未变的模块原样保留**：Unit Foundry 2.0.3、Mek Gunz 2.0.3 的 DLL 和资源，以及 KillaKans、Trazyn 的模型/贴图/头像未重编或替换。Coop Gate Compat 从 2.0.3 升到 2.1.0，不再能与旧版四个单位混装。

## 已执行的验证

- 导出目录官方 `SHA256SUMS.txt` 列出的 19 个文件逐字节核对通过（清单本身不计入，压缩包共 20 项）；16 个运行文件与本机安装版本、KillaKans/Trazyn 的 release 目录一致。`verification.txt` 记录的只读核对结果为 **基础检查通过 `C39560D121259CD6`**，九张自制地图全部符合参考版本；该记录列出本机其他常驻渲染/地图/誓约插件的摘要。
- 从本仓库 `src/` 用 .NET SDK 9.0.304 重建 `CoopGateCompat` 及四个被引用单位项目：五个 Release DLL 全部生成，0 警告、0 错误。验证产物写入临时目录，未替换 `dist/` 中经过官方清单与核对器核验的二进制。
- 协调器离线测试 `Tests/Tests.csproj`：`PASS policy + lifecycle: 40088`；`PASS UnitFoundry 65536 masks, 8 material loads and queue write failure`；`PASS MekGunz 65536 masks, 8 material loads and queue write failure`；`PASS Relics hooks: two owners, other faction, no HUD, reversed entities, tied distances, spillover, unload`。
- 大厅双打测试 `Tests/lobby_check.py`：`PASS lobby doubles: native hero list & click, remote read-only, private/public/ranked, five views, lobby discarded, one-shot consent, ordered Ork and Trazyn slots`。它从实际源码截取逻辑，在隔离的 C# 替身上执行，不启动游戏或连接大厅。
- KillaKans 独立检查：`SurfaceTests` 输出 `PASS KillaKans 65536 masks, 8 material loads and queue write failure`；`VerifySurface.ps1` 读取本机安装的 UnitFoundry 2.0.3、MekGunz 2.0.3、KillaKans 1.2.0 DLL，确认 HDRP 校验后才设 2225、随后回读，且安装文件匹配 release。审查记录明确本轮没有把上一版单人实机日志当作 1.4.0 的联机验证。

**尚未验证**：真实双机/多机同步、非本机房主、两位死灵玩家各自选将、远端购买/施放/伤害转移、完整对局、断线重连、读档及所有地图。测试中若选将不同、按钮缺失或出现不同步提示，先停止该局并让所有玩家保留各自的 `BepInEx/LogOutput.log`。

## 归档源码与重建

`src/` 是四项单位和协调器的完整可编译归档：`CoopGateCompat/`、`UnitFoundry/`、`MekGunz/`、`KillaKans/`、`Solemnace/`、`Tests/`，另存 `Checker/Check.cs`（核对器源码）、`Tests/lobby_check.py`（大厅逻辑替身测试）与 `tools/package.py`。为适应本仓库的目录布局，归档副本只调整了两个项目路径：`CoopGateCompat.csproj` 的项目引用指向同级 `KillaKans`/`Solemnace`，`Tests.csproj` 从同级 `Solemnace/Relics.cs` 取源码。`Checker`、大厅替身与 `package.py` 按原工作区相对路径编写，重跑要按 README 改路径；正式运行文件以 `dist` 为准。

~~~powershell
Set-Location .\plugins\FriendsUnits\src
dotnet build .\CoopGateCompat\CoopGateCompat.csproj -m:1 -c Release "-p:Base=E:/你的路径/DawnOfWar4/DawnOfWar4/BepInEx"
dotnet run --project .\Tests\Tests.csproj -c Release "-p:Base=E:/你的路径/DawnOfWar4/DawnOfWar4/BepInEx"
~~~

需要 .NET SDK 与对应游戏版本的 BepInEx IL2CPP 程序集；仓库不含这些游戏程序集。`dist` 是已由原制作树构建、安装并通过核对器的 Release 文件集，重建产物不会替换它。

非官方玩家项目，与游戏开发商、发行商及 Games Workshop 无关；游戏本体、地图底图、原版资源包和 BepInEx 运行库不随本包发行。
