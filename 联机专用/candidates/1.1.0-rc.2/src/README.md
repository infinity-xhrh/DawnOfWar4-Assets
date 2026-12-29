# 重建 1.1.0-rc.2

本目录只服务当前候选版。使用 `coop-v1.1.0-rc.2` 对应的完整仓库、Windows x64、Python 3.11 以上、Roslyn 4.8 与 .NET Framework 4.8，按 [协作插件构建说明](../../../../plugins/HuaCoop/) 输出七个程序集。游戏接口由本机相同版本提供。

## 输入与边界

- [sources.lock.json](sources.lock.json) 固定了 104 个原始输入及七个候选 DLL 的版本、长度和摘要。原始文件沿用 1.0.0 锁定的仓库提交与 Release。候选源码提交为 `043530ce8bb85b7fc04f39032b89828c20d9f97a`。
- [map-recipes.json](map-recipes.json) 基于已经发布的守城预设还原 10 个地图文件。新版本改动三原体围城的战斗计划和中文元数据，其余地图维持原摘要。重建工具和逐波表生成逻辑见 [generate.py](../../../../plugins/HuaCoop/maps/generate.py)。
- [build.py](build.py) 只接收锁定的 DLL。若开发环境编译结果与发布记录不一致，先核实源码、Roslyn、接口和依赖版本。也可从核验过的同版玩家包内 `data/payload.zip` 提取 `BepInEx/plugins/<程序集名>/<程序集名>.dll` 七个文件到单独目录，供复核打包使用。不要用不同的文件更新已发布版本的摘要。
- 直接从源码构建时，Unity 资源只取同一仓库的原始 5.1.1 七份输入。构建输出不含 Steam 原始文件、本机 interop、用户配置、诊断、备份或测试副本。

## 构建与复核

在此目录运行下列命令，路径替换为独立目录。首条命令在本地缓存缺少基础输入时会联网。已准备好缓存可以去掉 `--fetch`。输出目录不能含上一次同名构建结果。

~~~powershell
python -B build.py --cache "输入缓存" --compiled "候选DLL" --csc "工具/csc.dll" --out "发行输出" --fetch
python -B record.py --build "发行输出" --verify-only
python -B test_release.py --package "发行输出/DoW4-Coop-v1.1.0-rc.2-win-x64" --reference "本地游戏内层副本" --generated "已生成相同接口的副本" --sandbox "新建空白测试路径" --library "6000.3.23.zip"
python -B test_upgrade.py --stable "1.0.0 解压目录" --candidate "发行输出/DoW4-Coop-v1.1.0-rc.2-win-x64" --reference "已包含接口的游戏内层副本" --sandbox "另一个新建测试路径" --library "6000.3.23.zip"
~~~

两套测试都要求测试路径事先不存在。只对新测试副本执行安装、逐文件核对和回退。基础输入需包含对应游戏 EXE、GameAssembly、上一级 version.txt、生成的 interop、Unity 依赖和钢铁迷宫。测试数据不随发行包发布，不要上传包含这些文件的测试目录。

已发布记录按字节锁定。`record.py --verify-only` 比较内外 ZIP、逐文件摘要和记录。修改功能时创建后续版本目录，统一变更版本号、程序集版本、地图指令、候选记录、安装说明与核对码。实战验收前保持 `LATEST.json` 指向稳定版。

RC2 固定 338 个安装文件。地图配置列入完整性检查，首次写入比对原始字节，首启后按两个开关的语义检查。校验所需钢铁迷宫由本机生成，勿把 dumps 放入玩家包。测试升级时也可以用 RC1 解压目录作为 --stable 输入。
