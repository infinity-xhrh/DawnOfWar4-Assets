# Trinity Guard 5.1.1 源码

正式构建面向 Steam Windows x64 7153.120364。先安装对应联机包并按指引启动一次游戏，令 BepInEx 生成匹配版本的 interop 程序集。游戏本体、官方资源、编译器和 .NET 引用程序集不随源码发布。

## 编译与测试

使用 Python 3.10 或更高版本、Roslyn 4.8、可运行该编译器的 dotnet 环境与 .NET 6 引用程序集。在当前目录执行下列 PowerShell 命令，路径换成本机位置，构建输出放在游戏目录外。

~~~powershell
python -B BuildDraft.py --compiler "工具目录/csc.dll" --ref "引用程序集/net6.0" --bep "游戏可执行文件目录/BepInEx" --out "构建结果"
python -B CheckSource.py --compiler "工具目录/csc.dll" --ref "引用程序集/net6.0" --games 7200
Get-FileHash -Algorithm SHA256 -LiteralPath "构建结果/TrinityGuard.dll"
~~~

在本次发布使用的编译环境中，输出的 SHA-256 为 `4049c7a2591cc6bf5461388ac017d615cfde4cb5bb1a5d1933a3ba8e358c7238`。源码附带编译时实际使用的两套外观、头像图集、备用头像和语音库。安装与联机校验按发布包内的清单进行。自改插件需要重新生成配套清单并让全员统一版本。

第二条命令在临时目录核对卡表、选牌、重抽、超时与增益过期。已运行 7,200 局逻辑模拟，合计 28,800 个席位和 547,200 次选择。它不启动游戏，也无法代替四台电脑联机测试。

## 文件索引

- `DraftPlugin.cs`、`DraftLogic.cs` 和 `DraftCards.cs` 处理随机选牌。兵牌徽记和增益说明位于 `OathStatus.cs`、`OathLedger.cs`。
- `Siege.cs` 读取波次、应用军令并按路线更新原体效果。对局逻辑只向本地演出发送事件，声音和动画不会回写战斗结算。
- `Vox.cs` 读取语音库与 240 帧动画图集。游戏中只建立一个通讯音源，陨落消息按到达顺序排队。[语音库工具](../../../assets/FallenVox/audio/)可导出和替换配音。
- `Figures/` 是两翼定制外观和状态标记。原版单位、骨架与动作由游戏在运行时提供。
- [房主改表工具](../房主改表/kit/)从本机底图和编辑表生成波次并核验结果，`host.py` 依赖完整的房主套件和同版本安装模板。
- `installer/` 提供安装脚本、读取本机底图的组件源码与默认清单。第三方依赖与许可见联机包。源码目录本身不能替代安装包。
