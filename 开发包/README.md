# 开发包

[回到首页](../README.md) · [游玩纯净包](../游玩纯净包/) · [发布流程](../版本管理/#发布下一版)

开发包按对应的 `coop-v` 发行标签提取。`dev-v` 标签只包含该版源码、测试、构建输入、模块许可与依赖锁，省去旧安装包、编译产物、全套建模工程和仓库历史。开发机仍需准备本机游戏接口和工具链。正式联机统一使用原始游玩 ZIP。

**两种取法任选一种。** 直接下载 ZIP 后在解压根目录运行 Python 命令，或执行 Git 命令只取该版。GitHub 会重新压缩源码 ZIP，核验以 `DEVKIT.json` 摘要和包内逐文件清单为准。

<!-- packages:begin -->

## 日常游玩 · 稳定 · 1.0.0

**[下载开发 ZIP](https://github.com/infinity-xhrh/DawnOfWar4-Assets/archive/refs/tags/dev-v1.0.0.zip)** · [浏览 dev-v1.0.0](https://github.com/infinity-xhrh/DawnOfWar4-Assets/tree/dev-v1.0.0) · [逐文件清单](https://github.com/infinity-xhrh/DawnOfWar4-Assets/blob/dev-v1.0.0/DEVKIT.json) · [对应游玩版提交 1586132](https://github.com/infinity-xhrh/DawnOfWar4-Assets/tree/1586132b34a0f73a2345e12ee20391e31474eb35)

`252` 个文件，开发提交 `2fd4ae701fa702411ce8daa6e2a3008a63fba39f`。解压到新目录后核验，或用 Git 只取此版本。

~~~powershell
python -B verify.py --manifest-sha256 b8e7be2c4307adb8c70d62c17414c51367e8fda37d2f8c1a16cd3d655499b25c
~~~

~~~powershell
git clone --depth 1 --single-branch --branch dev-v1.0.0 https://github.com/infinity-xhrh/DawnOfWar4-Assets.git DoW4-Dev-1.0.0
~~~

## 私人联测 · 候选 · 1.1.0-rc.2

**[下载开发 ZIP](https://github.com/infinity-xhrh/DawnOfWar4-Assets/archive/refs/tags/dev-v1.1.0-rc.2.zip)** · [浏览 dev-v1.1.0-rc.2](https://github.com/infinity-xhrh/DawnOfWar4-Assets/tree/dev-v1.1.0-rc.2) · [逐文件清单](https://github.com/infinity-xhrh/DawnOfWar4-Assets/blob/dev-v1.1.0-rc.2/DEVKIT.json) · [对应游玩版提交 28a478b](https://github.com/infinity-xhrh/DawnOfWar4-Assets/tree/28a478b92f96beb22dbee7f46d2a43cdd19db90c)

`283` 个文件，开发提交 `cd80ac9098fc554f4a60d218e52a8c057927905a`。解压到新目录后核验，或用 Git 只取此版本。

~~~powershell
python -B verify.py --manifest-sha256 928db57c68fefb76bd8455ea8654f047d0d53cf00595bd7da9e2dadce4b3305d
~~~

~~~powershell
git clone --depth 1 --single-branch --branch dev-v1.1.0-rc.2 https://github.com/infinity-xhrh/DawnOfWar4-Assets.git DoW4-Dev-1.1.0-rc.2
~~~

<!-- packages:end -->

## 开发边界

- 先读包根目录的 `README.md`。`DEVKIT.json` 标出发行提交、插件源提交、B1 和 F2 的独立来源、玩家 ZIP 摘要与具体构建目录。部分模块引用较早的上游提交，切勿自行替换为 main 最新文件。
- 安装器和整合包脚本按 `sources.lock.json` 取回指定原料。保留 `dist/checks.json` 供 B1 编译后核对，地图加载器保留原许可。测试资源、编译器、实机生成的 interop 不随包分发。
- 轻量克隆是独立的源码快照。需要协作开发时，在主仓库新建功能分支，只提交改动过的源码。请勿把整棵精简快照合并到 main，或把编译输出覆盖到朋友使用的纯净包。
- 需要可编辑兵模、预览和独立模块历史时，从[组件发布记录](../历史版本.md)单独取用。多人联测与任务分工见[聊天室](../GPT肥龙聊天室/)。

## 本机重建时的差异

本次用 .NET 9 SDK 和 .NET 6 引用包编译了 B1 的 11 个模块及 RC2 的 7 个程序集。RC2 本地编译结果与 `sources.lock.json` 的发布摘要不同。复核发行包时，请按[候选版重建说明](../联机专用/candidates/1.1.0-rc.2/src/)从核验过的同版游玩 ZIP 取七个原始 DLL。不要改锁文件来接受不同构建。

若 F2 的 `Build.ps1` 遇到 `CS0656`，且报错只涉及 `NullableAttribute` 和 `NullableContextAttribute` 缺少构造器，参见[本机编译说明](编译辅助/)。这份辅助代码只用于本地编译，游玩包和开发标签保留原始文件。
