# Solemnace 1.0.0 · 塔拉辛研究原型

[仓库首页](../../README.md)　·　[塔拉辛雕塑工程](../../assets/Trazyn/)　·　[文件校验](SHA256SUMS.txt)

> **阶段：研究插件，不是可玩的新单位。** 本目录的 `Trazyn.dll` 是本机最新安装的 Debug 构建。正常启动只绑定研究补丁并记录 `Vault ready`；它不会在正常游戏中把塔拉辛加入绿皮、太空死灵或任何生产栏，也不会替换现有单位模型。当前模型只有 Blender 静态展示稿，见 [assets/Trazyn](../../assets/Trazyn/)。

## 这个原型在做什么

- `Plugin.cs` 预留了塔拉辛的候选单位、躯体与武器标识（`unit_nec_trazyn_default`、`md_nec_trazyn`、`wpn_nec_trazyn_obliterator`），建立 `local.necron.solemnace` 插件的 Harmony 入口，并提供读取 IL2CPP `SystemDataList` 的帮助方法。
- `Trial.cs` 是仅在 `DEBUG` 编译的研究代码：当且仅当 `BepInEx/plugins/Solemnace/trial.once` 存在时，它会读取若干现有死灵单位的数据、切换到死灵并尝试单人开局，采样后自动退出。该标记是破坏性/自动化的本机测试开关，普通安装请保持它不存在；仓库的 `dist` 不附带这个标记。
- 已在本机日志中做的：列出 `unit_nec_chronomancuniq_default`、`unit_nec_lychguard_hyperphaseswd_default`、`unit_nec_warrior_gaussflayer_default` 的数据，选择死灵，进入 `DesertWasteland_BarrenFrontline_..._2p_01` 单人遭遇战并记录单位位置，最后 `Test ended`。这些是研究采样，不是塔拉辛的实战测试。
- 尚未实现的：把 `assets/Trazyn/model/Trazyn.blend` 导入游戏、注册新单位/模型/武器、生产按钮、动画与统一联机码。因此不要把本原型与正式可玩模组混为一谈。

## 文件

| 路径 | 说明 |
| --- | --- |
| `dist/BepInEx/plugins/Solemnace/Trazyn.dll` | 本机安装的 Debug 构建，程序集名 `Trazyn`、插件 GUID `local.necron.solemnace`、版本 1.0.0；与工作目录 `Trazyn/bin/Debug/net6.0/Trazyn.dll` 逐字节相同。 |
| `src/Plugin.cs`、`src/Trial.cs` | 上述入口与 DEBUG 试验代码。 |
| `src/Trazyn.csproj`、`src/Build.ps1` | 研究工程的编译定义与本地构建脚本。`Base`、dotnet 与安装输出路径写的是原制作机位置，搬到其他电脑要先修改。 |
| `SHA256SUMS.txt` | 提交的 DLL 的 SHA-256。 |

## 安装研究构建（可选）

1. 退出游戏，备份可能已有的 `BepInEx/plugins/Solemnace/`。
2. 将 `dist/BepInEx/plugins/Solemnace/` 放进游戏外层 `DawnOfWar4/`，即最终为 `DawnOfWar4/BepInEx/plugins/Solemnace/Trazyn.dll`。不要创建 `trial.once`。
3. 正常启动只会在日志看到 `Solemnace` 与 `Vault ready`。若希望离线编译不带自动试验的版本，用 `Build.ps1` 的 Release 配置；本次提交的 `dist` 并未替换为本机之外重建的二进制。

该目录没有赋予任何正式模组版权许可；它是本仓库作者自制的研究代码。游戏内现有死灵单位、标识与资源属于各自权利方，仓库不包含游戏程序集或原始资源包。
