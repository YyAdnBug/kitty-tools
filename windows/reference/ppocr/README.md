# 识字换引擎的原型和对比试验（PLAN-v59 的参考）

2026-12-16 – 19，审查方（Claude）**在这台 Windows 上**写的，编过、跑过、AOT 发布过（零警告，发布出来的 exe 跑出同样的结果）。
**只读参考、不参与 App 的构建**：App 里照 PLAN-v59 重写，这里的代码可以整段搬，但分层、命名、日志按 App 的规矩来。

## 目录

| 路径 | 是什么 |
|---|---|
| `harness/PaddleOcr.cs` | PP-OCRv6 的检测 + 识别（ONNX Runtime）：预处理、DB 后处理（连通域 → 凸包 → 最小外接旋转矩形 → 打分 → unclip）、排序、摆正抠图、CTC 解码；每行出收紧到墨迹的行框和按 CTC 帧推出来的词框 |
| `harness/Core/OcrShape.cs` | 纯函数：墨迹外接框、按墨迹空隙补西文空格、按字的中心切词、挨着中日韩字的半角标点换全角 |
| `harness/Program.cs` | 对比程序：一次跑一个引擎，量字错率、耗时、内存 |
| `harness/BoxCheck.cs` | `--boxes`：同一张图两个引擎的行框 / 词框对比、分段数、一键打码找到几处，画框存图 |
| `harness/models/*_dict.json` | 从模型自带的 `inference.yml` 里抽出来的字表（small 18708 个、tiny 6904 个；类别数 = 字表 + 2：0 是空白，最后一个是空格）。small 里有一个全角空格 U+3000 和 904 个基本平面以外的 emoji（一个元素两个 UTF-16 字符） |
| `fixtures/` | 16 张答案已知的测试图（内容、号码都是编的）+ `gt.json`（`{ 图名: [一行一行的字] }`） |
| `gen/` | 怎么生成的这些图：`make_html.py` + `shoot.py`（Edge 无头模式拍 1–12）、`gdi.ps1` + `gdi.cs` + `gdi_cases.json`（GDI+ 画 13–15，14 / 15 存成 JPEG 质量 90）、`extra/16_redact_14.html` |

App 的 Core 里识字用到的五个文件（`RegionMath.cs`、`OcrScale.cs`、`OcrText.cs`、`Redaction.cs`、`PinTextSelection.cs`）是 csproj 里链接过来的，没另拷。

## 跑

模型不进仓库，照固定版本号下、核 SHA-256（PaddlePaddle 官方仓库，Apache-2.0）：

| 放到 `harness/models/` 叫 | 地址（`https://huggingface.co/PaddlePaddle/` 之后） | SHA-256 |
|---|---|---|
| `small_det.onnx`（9.9 MB） | `PP-OCRv6_small_det_onnx/resolve/28fe5895c24fd108c19eb3e8479f4ab385fbfc62/inference.onnx` | `d73e0058b7a8086bbd57f3d10b8bcd4ff95363f67e06e2762b5e814fe9c9410e` |
| `small_rec.onnx`（21.2 MB） | `PP-OCRv6_small_rec_onnx/resolve/b8f84f0b80c529de40b4fbb3544b84fa7233a513/inference.onnx` | `5435fd747c9e0efe15a96d0b378d5bd157e9492ed8fd80edf08f30d02fa24634` |
| `tiny_det.onnx`（1.8 MB，只比较用） | `PP-OCRv6_tiny_det_onnx/resolve/main/inference.onnx` | `193bab7a04fca699a6c82e6abb5b81bdb28177f0abd4062552b04908dafb19f8` |
| `tiny_rec.onnx`（4.5 MB，只比较用） | `PP-OCRv6_tiny_rec_onnx/resolve/main/inference.onnx` | `9ef676d6ed3c88256a2d92c640c44f25b0c40947e111b14b8be8f594091563e6` |

```powershell
dotnet build windows/reference/ppocr/harness -c Release
$exe = "windows/reference/ppocr/harness/bin/Release/net10.0-windows10.0.22621.0/win-x64/OcrHarness.exe"
$root = (Resolve-Path windows/reference/ppocr).Path
& $exe --engine=win   --root=$root --repeat=3                                   # App 现在的识字
& $exe --engine=small --root=$root --repeat=3 --threads=4 --batch=1 --shrink=1  # PLAN-v59 用的设置
& $exe --boxes --root=$root                                                     # 框的对比，图在 results/boxes/
```

其它开关：`--engine=tiny`、`--det=tiny --rec=small`（混搭）、`--threads=N`（0 = ONNX Runtime 默认）、`--batch=6`（Paddle 默认的按批识别）、
`--arena=0`（关内存池）、`--detscale=2`（检测前整张放大）、`--only=<图名前缀>`、`--images=<另一个图目录>`（里面要有 `gt.json`）。
结果写在 `results/<tag>.json`（每张图的字、耗时、错几个字）。

## 量到的（i7-14650HX，8 大核 + 8 小核，系统空闲；16 张图）

字错率 = 去掉空白后和答案的编辑距离 ÷ 答案的字数。「宽松」= 再把全半角、引号方向、破折号写法当成一样。

| | Windows 识字（App 现在） | PP-OCRv6 tiny | **PP-OCRv6 small** |
|---|---|---|---|
| 字错率 / 宽松 | 17.0% / 15.7% | 1.3% / 1.1% | **0.3% / 0.1%** |
| 一张图（中位数，几次跑下来的范围） | 117–234 ms | 71–88 ms | 150–310 ms |
| 第一次用：建会话 / 第一张 | — | 128 / 207 ms | 252 / 475 ms |
| 跑完后专用内存（起点约 26 MB） | 56–83 MB | 58–98 MB | 97–166 MB（峰值工作集 308–365 MB） |

small 16 张里 14 张一个字不差；错的是文章那张的引号方向、破折号（6 个）和拍照小字那张的一个字。
Windows 识字错在：形近字（「周五送到」→「周而讠关到」、「作业」→「亻乍业」）、标点数字周围插空格（「3 ： 42」）、表格按列读、拍照的图基本认不出（84%）。

线程和内存（small）：

| 设置 | 一张图（中位数） | 跑完后专用内存 |
|---|---|---|
| 默认线程（这台是 16）、按批 6 | 1485 ms | 895 MB |
| 4 线程、一行一跑、内存池开 | 265 ms | 501 MB |
| 4 线程、一行一跑、内存池关 | 395 ms | 109 MB |
| **4 线程、一行一跑、内存池开 + 每次跑完缩回去**（`memory.enable_memory_arena_shrinkage = cpu:0`） | 150–310 ms | 97–166 MB |
| 8 线程 / 2 线程 / 1 线程（一行一跑） | 758 / 444 / 769 ms | — |

大小核混着的 CPU 上线程多了反而慢（小核拖后腿）；按批会把一批补到最宽那行，长行多时更慢。

框（`--boxes`，125 行）：收紧到墨迹的行框和 Windows 识字的行框交并比中位数 0.94、高度比 0.96；没收紧的 DB 框只有 0.81、高 1.17 倍。
`OcrText.Groups` 分出的段数 16 张里 11 张一样，其余 5 张各差一段（`01`、`02`、`12`、`15` 少一段，`06` 多一段）；一键打码（`Redaction.Boxes`）在 `16_redact_14` 上两边都找到 4 处（手机号、邮箱、身份证号、卡号）。

发布：AOT 零 trim / AOT 警告；`onnxruntime.dll` x64 19.6 MB（压缩后 6.9 MB）、ARM64 18.2 MB；small 两个模型 29.7 MB（压缩后 24.9 MB，几乎压不动）。
`onnxruntime_providers_shared.dll` 和几个 `.lib` 不用（删掉照样跑）。**`onnxruntime.dll` 依赖 VC++ 运行库**（MSVCP140、MSVCP140_1、VCRUNTIME140、VCRUNTIME140_1），
App 现有的 DLL 都不依赖它——要随包带（PLAN-v59 §3.1）。

## 和 PaddleOCR 原版不一样的地方

- 检测框：连通域只取每行最左、最右的像素算凸包（够算外接矩形），不走轮廓；unclip 直接按矩形外扩（矩形外扩后再取最小外接矩形还是同方向的矩形）。
- 竖长条（高 ≥ 1.5 倍宽）原版转 90° 当竖排认，这里不转：截图里几乎没有竖排，转了反而把单个窄字认坏。
- 抠图用双线性（原版 `warpPerspective` 立方插值）。
- 行框收紧到墨迹、西文空格按墨迹空隙补、半角标点换全角：原版没有，是为了和 App 现有的分段 / 打码 / 钉图选字对得上。
- 识字的字表里**没有**韩文、西里尔、泰文、阿拉伯文（有简繁中文、日文假名、英文和带重音的拉丁字母、希腊字母）。
