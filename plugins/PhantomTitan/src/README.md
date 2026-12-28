# Phantom Titan 1.2.0 源码与模型

[单位与安装](../README.md) · [运行文件和核对器](../dist/) · [Release 构建方法](../../Units-20261227/) · [蓝金模型](../model/PhantomTitan-1.2.0.glb)

`Garage.cs` 加载机体和双炮，核对网格、骨骼权重与新版贴图头。`Walker.cs` 管理挂点、动作与炮口，`HullSurface.cs` 设置车辆材质。`Plugin.cs` 和 `Policy.cs` 处理总部生产和遭遇战准入。`Trial.cs` 只参与调试构建。

## 验证模型

直接查看可用 `model/PhantomTitan-1.2.0.glb`。从本目录在独立的 Blender 后台进程中运行以下命令，可检查骨骼、三角面、材质、内嵌贴图与全部动作，再对照 `preview.npz` 的待机顶点。

```powershell
blender --background --factory-startup --disable-autoexec --python-exit-code 1 --python Checks/VerifyGLB.py
```

## 从本地素材重建

只有需要重新制作模型时才需执行这一步。准备 Python 3.10 或更高版本、NumPy、Pillow 和 Blender 5.2。使用自己的 `WKFX.blend` 场景，将 `wraithknight_standard_common.rgm`、`wraithcannon_standard_common_left.rgm`、`wraithcannon_standard_common_right.rgm` 与 `wraithknight_2range.rhka` 放入 `art`。这些原始输入不随本次更新分发。

```powershell
python -B convert.py --art art --scene .\WKFX.blend --blender "C:\Program Files\Blender Foundation\Blender 5.2\blender.exe" --out result
```

输出目录需尚未创建。`convert.py` 调用 `Checks/Original` 中的材质与几何脚本、`bake.py`、`export_glb.py` 和 `Checks/VerifyGLB.py`，在新目录中生成和检查 GLB、网格及贴图。`render.py` 用于制作头像和预览。独立插件的 `Pack.ps1` 沿用本地开发目录布局，需要游戏、生成的 `payload`、地图和相应开发文件。只安装单位时请直接使用 [dist](../dist/)。
