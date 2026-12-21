# OrkUnits 2.0.2 · 毛哥机甲与技霸炮小车

[仓库首页](../../README.md)　·　[游戏内直接使用的 dist/BepInEx](dist/BepInEx/)　·　[源码](src/)　·　[文件校验](SHA256SUMS.txt)

| ![毛哥机甲](../../assets/Morkanaut/previews/Morkanaut-Ironjaw.png) | ![技霸炮小车](../../assets/MekGunz/previews/MekGunz.png) |
| --- | --- |

把自定义单位加进绿皮生产栏的联机兼容版。`Unit Foundry`、`Mek Gunz` 与新的协调插件 `Coop Gate Compat` 统一版本 **2.0.2**，三项必须整套同版本。

## 在游戏里

- 选绿皮，在自己的总部生产 **毛哥机甲**，或选中总部按 F8。它沿用原版搞哥系单位的规则、费用、科技、队列、取消和退款；资源仍由游戏检查，基础生产时间 60 秒。
- 在绿皮废料场生产 **技霸炮小车**，按钮沿用「技霸枪」。小车使用新模型、炮手和射击，行走扬尘在 2.0.2 受到单独限制。
- 两单位有独立的模拟注册与移动护盾；毛哥机甲护盾上限 10000、半径 40，延迟 10 秒后按每秒 100 恢复，击破后阈值为 50%。原版搞哥和其他原版单位的共享资源保持原样。
- 支持普通单人遭遇战，以及在 `Coop Gate Compat` 白名单里、场景与战场 ID 相同的九张自定义图（七张仅中路预设、钢铁迷宫、以及 Oath20）。不是任意地图的通用解锁器。

模型工程、预览和生成脚本分别在 [assets/Morkanaut](../../assets/Morkanaut/) 与 [assets/MekGunz](../../assets/MekGunz/)；本目录保存可运行插件。

## 安装

适用本机 Windows Steam `7153.120364`、BepInEx `6.0.0-be.793`、DoW4 Custom Maps `0.2.0`。Oath Guard `4.0.4` 只在玩誓约高原时另需。先安装地图与 Oath，再安装本包。

1. 全员退出游戏，备份游戏 `BepInEx/plugins/` 里的 `UnitFoundry`、`MekGunz`、`CoopGateCompat`。将旧的 `RedMork`、独立 `Morkanaut` 等冲突单位插件移出。其他插件保持原位。
2. 将 [dist/BepInEx](dist/BepInEx/) 合并进含 `DawnOfWar4.exe` 的目录。完成后应有这七个文件：
   - `BepInEx/plugins/UnitFoundry/UnitFoundry.dll`、`Morkanaut.lod`、`Morkanaut.mrk`
   - `BepInEx/plugins/MekGunz/MekGunz.dll`、`Enamel.tex`、`Runts.mesh`
   - `BepInEx/plugins/CoopGateCompat/CoopGateCompat.dll`
3. 启动后先看 `BepInEx/LogOutput.log`：应有 `Unit Foundry 2.0.2`、`Mek Gunz 2.0.2`、`Coop v2.0.2 ready | Game.SetupBattle | maps=9`。进入被允许的战场后还应有 `SetupBattle ... allowed=True`、`Bound 15`（Unit Foundry 回调）、`Bound 7`（Mek Gunz 回调）和 `Coop v2.0.2 ACTIVE | Morkanaut + Mek Gunz | ...`。只看到 ready 不等于单位已注册。
4. `SHA256SUMS.txt` 可按下方命令复核；路径相对本目录。手动安装不需要额外的 `.deps.json`、`.pdb` 或安装器。

~~~powershell
Get-Content -LiteralPath '.\SHA256SUMS.txt' -Encoding UTF8 | ForEach-Object {
    if ($_ -notmatch '^([0-9a-f]{64})  (.+)$') { throw '清单行格式无效' }
    $actual = (Get-FileHash -LiteralPath $Matches[2] -Algorithm SHA256).Hash.ToLowerInvariant()
    if ($actual -ne $Matches[1]) { throw "校验未通过  $($Matches[2])" }
    Write-Output "通过  $($Matches[2])"
}
~~~

## 从 2.0.1 到 2.0.2

2.0.2 的代码差异是版本统一，再修复技霸炮小车沿用原生 walker 组件时产生的大块落脚尘土：`MekGunz/Cart.cs` 为小车的 `WalkerIKFootHandler` 克隆独立 `WalkerFootstepConfig`，将 `FootprintScale` 调到 `0.0001`，销毁时还原配置引用并销毁副本，不改原版单位的共享配置。模型、贴图、装甲、武器和联机放行名单未在这一版重做。

2.0.1 已有的修复也都在本包：

- `CoopGateCompat` 协调插件挂接 `Game.SetupBattle`，由同一生命周期按毛哥、小车顺序安装/卸载两项生产，处理重复开局、部分失败和清理异常；不再向抽象 `Game.StartClient` 入口追加前缀。
- 只接受 `BattleSetup` modes 的 9、10、11 三种组合。联机或多人位生效时要求场景与战场 ID 相同且在九图白名单内；普通单人遭遇战仍放行，单人防守图为 Oath20 单独开例外。
- 护盾只在模拟侧事件及按模拟时钟的补查中分配，按单位 ID 顺序处理；渲染创建/渲染帧不再发起护盾生成，避免帧率与视野影响同步分配。F8 先验证本地席位、总部可生产、可见及未锁定按钮，再调用游戏生产接口。
- 车辆层 7 与地表层 6、10、11 使用本机 Unity TagManager 核对过的数值，避免名称查询兼容警告；不重写全局画质。毛哥机甲的模型、颜色、金属/粗糙度、法线、五档网格及 16 个挂点见 [模型说明](../../assets/Morkanaut/README.md)。

## 验证记录与未验证项

本次提交前核对：

- `dist/BepInEx/plugins` 的七个文件与本机运行目录中的已安装版本逐字节相同；`SHA256SUMS.txt` 由这些提交文件计算。
- 提交前把归档到本仓库的 `src/` 指向本机 BepInEx 目录，用 .NET SDK 9.0.304 重新构建 `CoopGateCompat` 及其两个项目引用：0 警告、0 错误；`dotnet run --project Tests/Tests.csproj -c Release` 输出 `PASS policy + lifecycle: 8222`。验证输出放在临时构建目录，没有替换 `dist` 中已验证的安装二进制。
- 本机日志记录 `Unit Foundry 2.0.2`、`Mek Gunz 2.0.2`、`Coop v2.0.2 ready ... maps=9`，单人 `DesertWasteland_BarrenFrontline_..._2p_01` 场景 `SetupBattle ... modes=9 network=False allowed=True`，随后 ACTIVE；日志还记录第 5 个总部/废料场生产项、毛哥材质读取（`Armour 512px, mip levels=10`）、护盾服务与退局清理（总部相关计数回到 20 / 20 / 8 / 16，废料场回到 4）。
- 旧版 2.0.1 发布说明记录过：单人 Oath20 对局中实体 544 的小车与实体 546 的毛哥装配完成，第 1085 模拟 tick 护盾 10000/10000、半径 40；策略与生命周期自动测试 8222 项通过。2.0.1 的渲染层兼容修正及 2.0.2 的尘土修正随后重新编译，但发布说明明确未再用最终 2.0.2 做完整对局。

**未验证**：多台电脑真人联机、全程 20 波、其他每一张图的逐图实战、长时间同步、断线重连、旧存档/回放、F8 的多人远端输入，以及跨游戏版本。日志能证明加载与注册路径，不能替代朋友在同一版本上的实测。若出现不同步、缺按钮或 `setup failed` / `cleanup failed`，先停局并让所有人保留各自 `BepInEx/LogOutput.log`。

## 源码与重建

`src/` 是生成并安装 2.0.2 的源码树：`UnitFoundry/`（单位、装甲、网格档位、护盾、F8）、`MekGunz/`（小车、炮手、扬尘）、`CoopGateCompat/`（放行与生命周期）、`Tests/`（离线策略/生命周期测试）及 `Checker/`（旧发行核对工具源码）。它基于本机已安装的 Unit Foundry 1.2.0、Mek Gunz 1.0.0 修改。没有宣称拥有原插件的版权或提供独立授权；仅为这个非官方玩家项目保留可编译来源。

从本目录的 `src` 指向自己的 BepInEx 目录即可构建（路径用正斜杠或已转义的 PowerShell 字符串）。`Directory.Build.props` 的默认 `Base` 是原先位于游戏根目录下的相对布局；在仓库克隆目录中必须显式传 `-p:Base=...`：

~~~powershell
Set-Location .\plugins\OrkUnits\src
dotnet build CoopGateCompat/CoopGateCompat.csproj -m:1 -c Release "-p:Base=E:/你的路径/DawnOfWar4/DawnOfWar4/BepInEx"
dotnet run --project Tests/Tests.csproj -c Release -p:Base=E:/你的路径/DawnOfWar4/DawnOfWar4/BepInEx
~~~

需要 .NET SDK 及该游戏版本由 BepInEx 生成/附带的 `BepInEx/core`、`BepInEx/interop` 程序集；仓库不包含这些游戏程序集，也不包含在 GitHub 服务器构建的保证。
