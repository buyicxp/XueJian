# 雪笺 · XueJian

把 Windows 桌面变成一片可以写字的雪地。用鼠标在雪面上拖动，留下一道道带光照和阴影的真实凹痕；松手之后雪会慢慢被新雪覆盖，也可以自己写字、画图，让程序替你"写"到雪上。

纯 C# / WinForms 单文件程序，**全部本地运行，不联网、不采集数据**。

![雪笺实绘效果](checks/heart.png)

## 特性

- **真实的雪地笔迹**：以 CPU 高度图记录每一笔，逐像素计算局部光照、斜面和堆雪高光，而不是画一条半透明线。
- **四种内置雪景**：黄昏雪境、冬日晴雪、静谧雪夜、北欧雪林，全部以资源形式嵌入 EXE。
- **导入自己的雪景照片**：内置 [CLIPSeg](https://huggingface.co/CIDAS/clipseg-rd64-refined) 量化模型 + ONNX Runtime，在本机识别照片里的地面积雪；识别不准可以手动补涂或擦除，范围按 `SHA-256` 指纹缓存。
- **飘雪与自动覆盖**：粒子雪花落在雪面上，笔迹会按设定时间被新雪逐渐抹平。
- **边缘渐浅 / 近大远小**：靠近雪地边界和画面远端的笔画会自动变淡变细。
- **雪地创作**：把文字（支持竖排）、线稿图片、12 个内置图案按任意大小、角度、笔画粗细"写"到雪上，可选立即完成或 3/10/30 秒动画播放。
- **托盘常驻 + 全局快捷键**：窗口收起后依然可用；切换场景保留笔画，导出为 PNG。
- **不碰系统壁纸**：图层嵌入桌面，退出即恢复原样；不改注册表、不设开机自启。

## 快速开始

### 直接使用

从 [Releases](https://github.com/buyicxp/XueJian/releases/latest) 下载 `XueJian-1.0.0-win64.zip`，解压后双击 `雪笺.exe`，按 **Win + D** 回到桌面，用左键在雪地上拖动即可。

> `AI` 文件夹必须和 `雪笺.exe` 放在同一目录。移动程序时整个文件夹一起复制。

### 从源码构建

需要 Windows 10/11 x64 与 .NET Framework 4.x（系统自带）：

```powershell
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\build.ps1
```

脚本直接调用 `%SystemRoot%\Microsoft.NET\Framework64\v4.0.30319\csc.exe` 编译 `src\*.cs`，嵌入 `assets\` 下的四张场景图与图标，输出 `雪笺.exe`。

加 `-Check` 会编译并运行自动化校验（DPI 缩放 85%–200% 的控件越界/重叠、雪地边缘衰减、透视、自动绘制与导出），截图写入 `checks\tmp\`：

```powershell
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\build.ps1 -Check
```

`-Check -Drag` 额外跑一遍鼠标拖动路径的模拟。

### 启用照片雪地识别（可选）

仓库不包含模型权重（约 160 MB），需要时按 [AI/README.md](AI/README.md) 放两个文件到 `AI\` 目录：

| 文件 | 说明 |
| --- | --- |
| `AI\clipseg.onnx` | [Xenova/clipseg-rd64-refined](https://huggingface.co/Xenova/clipseg-rd64-refined) 的 `model_quantized.onnx`，重命名后使用，SHA-256 `049010b152839f339d6115e668d560860d0031f7b750b24828c07167ba68812a` |
| `AI\onnxruntime.dll` | [Microsoft ONNX Runtime](https://github.com/microsoft/onnxruntime) 1.32.0 Windows x64 |

缺少 `AI` 文件夹时程序照常运行，只是导入照片后需要手动涂抹雪地范围。

## 操作

| 操作 | 效果 |
| --- | --- |
| 左键拖动 | 写字、画画，反复划过会加深 |
| Shift + 左键拖动 | 抚平经过的雪面 |
| Ctrl + 左键拖动 | 交给桌面框选图标 |
| 右键 | 保留系统桌面菜单 |
| 单击托盘图标 / 再次运行 EXE | 打开设置 |
| Ctrl + Alt + Z | 全局撤销上一笔、一次自动绘制或上一次清空 |
| Ctrl + Alt + X | 全局清空雪面 |
| Ctrl + Alt + S | 另存为 PNG |

完整说明见 [使用说明.md](使用说明.md)，包括雪地创作、导入照片、编辑雪地范围与设置项的细节。

## 界面

| 设置窗口 | 雪地创作 |
| --- | --- |
| ![设置](checks/settings.png) | ![雪地创作](checks/creator.png) |

| 字迹效果对比（左：关闭 / 右：开启） | 雪地范围编辑器 |
| --- | --- |
| ![效果对比](checks/effects.png) | ![编辑器](checks/editor.png) |

![素材库](checks/motifs.png)

## 目录结构

```
src/           C# 源码（约 2700 行）
  App.cs         程序主体：托盘、主循环、设置持久化、场景切换
  Snow.cs        高度图渲染：笔刷、光照着色、瓦片脏区、撤销栈、自动覆盖
  Desktop.cs     桌面图层嵌入、鼠标钩子、全局热键、桌面图标命中
  LocalAI.cs     通过 ONNX Runtime C API 运行 CLIPSeg（无 Python 依赖）
  Zone.cs        雪地掩码的压缩缓存与跨分辨率重采样
  Settings.cs    设置窗口（全部自绘控件）
  Creator.cs     雪地创作窗口
  SnowCanvas.cs  创作预览与动画播放
  Imprint.cs     摆放规划：读取桌面图标矩形，寻找最大空位
  Tracing.cs     图片转笔画：Guo-Hall 细化、边缘跟踪、照片降噪
  Motifs.cs      12 个内置图案的贝塞尔定义
  ZoneEditor.cs  雪地范围编辑器
assets/        场景底图与图标（构建时嵌入 EXE）
AI/            离线识别组件说明与第三方许可（权重需自行下载）
checks/        校验程序与实绘截图
concepts/      场景概念图与生成提示词
build.ps1      csc 构建脚本
```

## 数据与隐私

设置、自定义图片副本、雪地掩码都保存在 `%LOCALAPPDATA%\XueJian\`：

- `settings.txt`：场景、笔宽、飘雪量、覆盖速度、可写范围等
- `custom.png`：导入图片的本地副本（最长边最多 5120 像素）
- `snow.area`：识别出的雪地范围，附带图片指纹

笔迹只保存在内存中，退出即清空。程序没有网络服务、没有遥测，图片只在本机处理。

## 已知限制

- 只使用主显示器；更换主屏分辨率会清空雪面（请先导出 PNG）并重新生成雪地范围。
- 桌面图层嵌入方式参考 [Lively 的 Windows 11 分层讨论](https://github.com/lively-community/lively/issues/2074)，系统大版本变化或资源管理器重启可能影响显示，重新启动程序即可。
- 若同时运行其他动态壁纸程序，建议一次只启用一个。
- 自动绘制的笔顺由字形轮廓决定，和真人书写顺序不一定一致；细线、相邻笔画可能被合并。

## 许可

- 项目源码：[MIT](LICENSE)
- 场景底图与图标：由内置 ImageGen 生成，提示词见 [concepts/生成提示词.md](concepts/生成提示词.md) 与 [assets/moon-heart.md](assets/moon-heart.md)
- CLIPSeg 模型：Apache-2.0，见 [AI/Apache-2.0.txt](AI/Apache-2.0.txt)
- ONNX Runtime：MIT，见 [AI/ONNXRuntime-LICENSE.txt](AI/ONNXRuntime-LICENSE.txt) 与 [AI/ThirdPartyNotices.txt](AI/ThirdPartyNotices.txt)

## English

XueJian ("snow note") turns the Windows desktop into writable snow. Drag the left mouse button to carve trails with real per-pixel relief lighting, watch fresh snow slowly cover them, or let the app write text, line art and built-in motifs into the snow for you.

Single-file C# / WinForms application for Windows 10/11 x64, built with `csc` against the in-box .NET Framework 4.x. Everything runs offline; the optional photo snow-mask detection uses a quantized CLIPSeg model through ONNX Runtime.
