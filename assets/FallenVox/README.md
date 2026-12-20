# 堕落阿斯塔特 · 敌方通讯

[离线逐波试听](https://github.com/infinity-xhrh/DawnOfWar4-Assets/releases/download/trinity-5.1.1/FallenVox-5.1.1-Listen.html)　·　[动态配音选段](https://github.com/infinity-xhrh/DawnOfWar4-Assets/releases/download/trinity-5.1.1/FallenVox-5.1.1-Preview.mp4)　·　[完整连播 MP3](https://github.com/infinity-xhrh/DawnOfWar4-Assets/releases/download/trinity-5.1.1/FallenVox-5.1.1-Full.mp3)　·　[双语字幕 SRT](https://github.com/infinity-xhrh/DawnOfWar4-Assets/releases/download/trinity-5.1.1/FallenVox-5.1.1-Full.srt)　·　[27 段分轨及台词](https://github.com/infinity-xhrh/DawnOfWar4-Assets/releases/download/trinity-5.1.1/FallenVox-5.1.1-Stems.zip)

![带动态头像的逐句试听页](../../maps/TrinityGuard/previews/Listening.png)

下载 HTML 后用浏览器离线打开。可筛选重点敌袭和终战，在游戏单声道、立体声和独立人声之间切换，并保存单句。试听页共 27 段，约 3 分 27 秒。完整连播含段间停顿，约 3 分 42 秒，MP3 和同名 SRT 可放在同一目录使用。

[逐句中英定稿](中英台词定稿.md)　·　[第 20 波《回应》](audio/20-Three.wav)　·　[中陨《盾碎》](audio/26-Shields.wav)　·　[实机配音记录](../../maps/TrinityGuard/本机配音演练.md)

## 制作与文件

英文配音由本地 Qwen3-TTS 根据文字设计声线并合成。后期使用低声部、反向混响、延时及程序生成的金属和脉冲音色。分轨包提供游戏内 24 kHz 单声道 PCM16、24 位立体声与独立人声。未打包语音模型、原版游戏录音或其他作品中的对白。

- [Fallen.blend](model/Fallen.blend) 为 Blender 4.5 动态头像工程。24 帧每秒，共 240 帧。骨架动作、视线、光照和阴影在三维场景里生成。工程已检查外部引用。
- [model/fallen.py](model/fallen.py) 可重新生成场景。[model/pack_portrait.py](model/pack_portrait.py) 将 240 帧图像打为 16 × 15 的 BC7 纹理图集，并移除备用 PNG 的工程路径。需要 FFmpeg、NumPy、ispc_texcomp 与 texture2ddecoder。
- [audio/mix.py](audio/mix.py) 供单句后期处理。输入 24 kHz 单声道音频，需要带 rubberband 的 FFmpeg、NumPy、SciPy、soundfile、soxr、pyloudnorm 与 praat-parselmouth。发布录音逐句调整过语速和停顿，脚本默认预设用于新录音。
- [audio/bank_io.py](audio/bank_io.py) 仅依赖 Python 标准库。游戏语音库有 31 个槽位，其中 27 段有配音，4 条为自定义编组的备用文字。审稿序号按左、右、中排列，游戏按左、中、右索引。脚本会自动转换。
- [player/build_player.py](player/build_player.py) 使用 Python 3.10 或更高版本和 FFmpeg 构建离线试听页。语音来自本次发布的分轨压缩包。

## 使用示例

在本目录运行，文件路径按实际下载位置调整。重新生成的资源放入新目录，保留原件。

~~~powershell
python audio/bank_io.py ../../maps/TrinityGuard/source/Art/Herald.en.bin --extract 游戏配音
python audio/bank_io.py ../../maps/TrinityGuard/source/Art/Herald.en.bin --replace 游戏配音 --out 新配音.bin
python player/build_player.py FallenVox-5.1.1-Stems.zip --out 逐波试听.html
python audio/mix.py 录音.wav 新音轨 --cue 26
blender -b --factory-startup -P model/fallen.py -- 新场景 --px 640 --samples 10 --save --frames 1:240
python model/pack_portrait.py 新场景 新图集
~~~

更换配音时，使用审稿序号命名，如 `26.wav` 对应中陨。将新语音库作为 `Herald.en.bin` 嵌入重新编译的插件。游戏不会扫描松散的 WAV 文件。已发布的联机包无需额外安装这些素材。
