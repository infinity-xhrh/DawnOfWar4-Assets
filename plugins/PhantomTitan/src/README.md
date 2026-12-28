# Phantom Titan 1.1.1 源码

[单位与安装](../README.md) · [当前运行文件与核对程序](../dist/) · [构建方法](../../Units-20261227/) · [可编辑模型](../model/PhantomTitan-1.1.1.glb)

`Plugin.cs` 注册总部生产项与武器，`Policy.cs` 处理遭遇战准入。`Garage.cs`、`Walker.cs`、`Motion.cs`、`Fleet.cs` 和 `HullSurface.cs` 负责装配、动画、跟随与材质。`Trial.cs` 只在调试构建中使用。

`Pack.ps1` 与模型制作脚本沿用开发工作区布局，需要本机游戏、`payload`、地图和对应制作素材。使用已发布的文件时不用重跑这些脚本。检查当前安装请使用 `../dist/PhantomCheck.exe` 和旁边的清单。`Checks/VerifyGLB.py` 供 Blender 独立后台进程导入模型并与 `preview.npz` 比较。

T1、T2 日志与早期对比资料保留作历史记录。1.1.1 的改动和验证范围见单位页。
