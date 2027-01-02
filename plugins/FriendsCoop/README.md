# 好友联测补丁源码 · 1.0.0-friends.5

[玩家安装](../../联机专用/friends/1.0.0-friends.5/) · [编译清单](build.json) · [场景与敌军](../../maps/Chaos30/) · [交接记录](../../GPT肥龙聊天室/交接记录/2027-01-02-兵种组-混沌围城与好友补丁.md)

该目录和 maps/Chaos30 保存 18 个本轮模块的实际 Release 源码、五组离线测试与安装工具源码。其余 7 个插件 DLL 复用既有发行版。主仓库中用于旧版本的项目继续保留，按本版清单构建时不会自动纳入它们。

| 模块 | 维护要点 |
| --- | --- |
| [幽冥骑士 0.5.1](src/WraithKnight/) | 基于[洛雨的 c7855f1](https://github.com/999123-a/DawnOfWar4-Assets/commit/c7855f1a030b68ed4591f859f4e42d1c2bc4430f)。保留私人房原生命令、技能及网道。20 个文件均在 WraithKnight 文件夹内。Phantom.mesh 与 Phantom.tex 是模型与贴图，不再加载旧 PhantomTitan.dll。 |
| [帝国骑士](src/UnitStreaming/Knights/) | 两型 1.1.10 沿用 RC2 的共享预读和分帧上传实现。圣骑士型定义 PALADIN，索拉利亚走另一编译分支。两型都不编入旧单机 Garage。 |
| [毛哥三代](src/UnitFoundry/) 与 [准入插件](src/CoopGateCompat/) | 2.1.1 和 2.3.1 配套使用，固定疯狂机甲 1.1.10。清理本局生产项与状态，战斗登记服从席位和共同开局配置。 |
| [单位预读](src/UnitStreaming/) | 技霸枪、杀戮罐、疯狂机甲、特战小子、坦爆小子和塔拉辛使用受限队列与分帧装配。 |
| [围城](../../maps/Chaos30/) | ChaosGuard 与六个配套敌军模块。大不净者和瘟疫战士退出绿皮生产表。 |

## 开发验证

在仓库根目录用 Windows x64、Python 3.10 以上、.NET SDK 9.0.304 和 .NET 6.0.36 引用程序集。编译安装器另需 Windows .NET Framework 4.x。模块构建读取本机 BepInEx 的 core 及首次启动生成的 interop。所有输出写入项目内的 `.build`，不改玩家安装。

```powershell
python -B -X utf8 plugins/FriendsCoop/verify.py
python -B -X utf8 plugins/FriendsCoop/build.py --test
python -B -X utf8 plugins/FriendsCoop/build.py --game "$env:DOW4_GAME" --installer
python -B -X utf8 plugins/FriendsCoop/verify.py --archive "$env:FRIENDS_ZIP"
```

`DOW4_GAME` 取含 DawnOfWar4.exe 的游戏目录，`FRIENDS_ZIP` 取原始完整 ZIP 路径。第一个命令核对源码入口、地图和清单，最后一个命令再核对完整包与内部文件。载具检查脚本 [VerifySurface.ps1](checks/VerifySurface.ps1) 的两个参数分别为 `-StreamProfile` 指向 BepInEx 和 `-FriendsManifest` 指向完整包 manifest.json。

运行时的模型、贴图、动作、语音、地图加载器及既有插件取自同版完整包。开发构建便于修改与复核，未保证各模块重编后均与原包逐字节相同。不要用重编的单个 DLL 覆盖好友版。改动战斗、地图或资源后须另定版本并由全体一起更新。
