# 战争黎明 IV · 开发包 1.1.0-rc.2

**仅供开发**　Steam 7153.120364 · [对应游玩包](https://github.com/infinity-xhrh/DawnOfWar4-Assets/releases/tag/coop-v1.1.0-rc.2) · [分发说明](https://github.com/infinity-xhrh/DawnOfWar4-Assets/tree/main/开发包)

基于 [`coop-v1.1.0-rc.2`](https://github.com/infinity-xhrh/DawnOfWar4-Assets/tree/28a478b92f96beb22dbee7f46d2a43cdd19db90c) 提取。这里有本版源码、构建输入、必要美术资源、测试和依赖锁。没有安装器成品、游戏本体、玩家配置或编译后的 DLL。请在游戏目录外工作。

1. 初次解压后运行 `python -B verify.py` 核对本地文件。若用 Git 克隆，请先从此标签新建自己的工作分支。
2. [整合包构建说明](联机专用/candidates/1.1.0-rc.2/src/README.md) 中列出了工具链与外部依赖。构建脚本的入口为 `联机专用/candidates/1.1.0-rc.2/src/build.py`，按 `sources.lock.json` 获取固定输入。接口由本机同版 Steam 游戏生成。
3. 十单位基础代码在 [B1](plugins/Units-Balance-20261228/src/)，其 Build.ps1 需要 `-BepInEx`。另见 [地图加载器](plugins/DoW4CustomMaps/src/)、[F2](plugins/F2SelectAll/src/)、[画面插件](PerfPack/)、[守城](maps/OathGuard/source/)、[围城](maps/TrinityGuard/source/)、[试兵场](maps/PrimarchTrial/source/)。

## 这一版的联测改动

从 [HuaCoop](plugins/HuaCoop/README.md) 构建候选程序集，随后按本版构建说明传入 `--compiled`。
围城的基线配方仅供重建。骑士模型测试若需要 `--units`，请指向从已核验同版玩家包
`data/payload.zip` 解出的 `BepInEx/plugins`，无需安装。请把资源、编译输出和缓存放在源码目录以外。

[DEVKIT.json](DEVKIT.json) 记录各输入提交、游玩 ZIP 摘要与逐文件 SHA-256。原始模块说明中涉及的独立下载、预览、旧版和完整工程可在[对应发行提交](https://github.com/infinity-xhrh/DawnOfWar4-Assets/tree/28a478b92f96beb22dbee7f46d2a43cdd19db90c)查看。
要与其他开发者协作，请在主仓库的开发分支提交修改，避免把精简快照整体合并回 main。
