# Kitty Tools Windows 版：第五十九版方案（识字换成随包的 PP-OCRv6）

2026-12-19 写，2026-12-28 跟到 0.7.1 之后的代码（号从 v47 挪到 v59）。起因：用户 2026-12-16 转来的真机反馈——「OCR 没那么好用」，有人为了识字想换回别的截图工具。
PLAN-v10 D6 / PLAN-v11 B3 留过这一条（「放大重认还不够准，就上本地的 PaddleOCR」），这次比过了，确实不够准。
审查方（Claude，**在这台 Windows 上**）读了识字的代码、做了对比试验（16 张答案已知的截图，Windows 识字 vs PP-OCRv6），结论在 §0。
用户看完结果选了「写接入方案」，原话（按钮带的消息，用户自己点的）：**「把 PP-OCRv6 small 接进 Windows 版：写成 PLAN 交给 Windows agent 做，
模型随包带，Windows 识字留作退路，全半角标点做后处理。」**——这四条是已定的（§2 D1–D4），§2 Q1–Q4 是剩下要用户定的，**没回之前照推荐做**。

**这一版由 Windows 的 agent 自己写、自己编译、自己验**（同 PLAN-v16 / v22）。三批，照 `AGENTS.md`「每一批的流程」和自查清单走；
交接写在 `REVIEW.md`「PLAN-v59」，手测接着 `HANDTEST.md` 末尾往下编（§5 是草稿）。

- **参考原型**：`reference/ppocr/`（README 先读）。审查方在这台机器上**编过、跑过、AOT 发布过**（零警告、发布出来的 exe 跑出同样的结果），
  不是没编译的代码：检测 + 识别、DB 后处理、CTC 解码、行框收紧到墨迹、按 CTC 帧推词框、西文空格、全半角，对比程序和 16 张测试图都在里面。
  App 里可以整段搬，分层（纯函数进 Core、配单测）、命名、日志按 App 的规矩重排。
- **基线**：`windows` = `f9aae55a`（0.7.1 已发布）。原型在这一版的 Core 上重新编过、跑过，数字不变。路径相对 `windows/`。
- **mac 没有对应的改动**：mac 一直用系统的 Vision（准），这一版是 Windows 独有的，记进 `MAC-DIFF.md`「长期例外」（§3.8）。

## 0. 为什么换（对比试验，详细数字在 `reference/ppocr/README.md`）

i7-14650HX（8 大核 + 8 小核），16 张图：聊天气泡（100% / 150%）、新闻段落、12px 设置页小字、深色界面、中英混排带行内代码、表格、英文段落、
12px 宋体公文、彩色横幅、浅灰小字、大标题、ClearType 彩边字、两张模拟手机拍的纸质通知（斜、糊、有噪点）、带手机号 / 邮箱 / 身份证 / 卡号的聊天。

| | Windows 识字（App 现在） | PP-OCRv6 tiny | **PP-OCRv6 small（这一版用的）** |
|---|---|---|---|
| 字错率（去空白后的编辑距离 ÷ 字数） | **17.0%** | 1.3% | **0.3%**（16 张里 14 张一个字不差） |
| 一张图（中位数，几次跑下来的范围） | 117–234 ms | 71–88 ms | 150–310 ms（最慢那张约 0.5 s） |
| 第一次用：建会话 / 第一张 | — | 128 / 207 ms | 252 / 475 ms |
| 跑完后专用内存（起点约 26 MB） | 56–83 MB | 58–98 MB | 97–166 MB（识字那一下峰值工作集 308–365 MB） |

**换它是为了准，不是为了快**：耗时和 Windows 识字差不多或略慢，同一台机器不同时候能差一倍。普通笔记本没测，估计慢 2–3 倍。

Windows 识字的毛病：中文形近字（「周五送到」→「周而讠关到」、「作业」→「亻乍业」、「Kitty@2026」→「Ki 可@2026」）、标点数字周围插空格（「3 ： 42」）、
表格按列读、日期「2026-12-16」→「2026 一 12 一 16」、拍照的图基本认不出（84%）。代码里一大半是在给它打补丁（`OcrText.RemoveCjkSpaces`、`JoinWords`、
`OcrScale` 放大重认），排版补得回来，认错的字补不回来。另外它要系统装了中文的「光学字符识别」组件，没装就整个不能用。

模型：PaddlePaddle 官方 2026-06 发的 PP-OCRv6（Apache-2.0），small 档 = 检测 9.9 MB + 识别 21.2 MB；字表 18708 个字（简繁中文、日文假名、英文、
带重音的拉丁字母、希腊字母；**没有韩文、西里尔、泰文、阿拉伯文**）。运行时：ONNX Runtime 1.32.0（微软的包，CPU）。

## 1. 现状（`f9aae55a`）

识字只有一个入口 `Screenshot/OcrService.cs`：`RecognizeAsync(bgra, w, h, joined, separator)` → `(Text, IReadOnlyList<OcrLine> Lines)`，
`OcrLine` = 行字 + 行框 + 词框（`KittyTools.Core/OcrText.cs`：中日文一个字一个词、西文一个词一个），`RecognizeTallAsync`（比 10000 像素高的切段）、
`CopyBarcodesAsync`（先认码）、`HasEngine`（挑得到 Windows 识字引擎）。谁在用、用到什么：

| 调用方 | 用到 |
|---|---|
| `ScreenshotSession`：Alt + O 识字、截图翻译（交给浮窗） | 字 |
| `ScreenshotTranslator`：截图翻译「盖回截图上」→ `ScreenshotOverlay.Prepare`（分段、量墨迹、排版） | 行框、词框（认行内代码块、被长词挤断的行），**排版是照「框贴着墨迹」调的** |
| `SelectionOverlayWindow.PickText`：**截图选区里「在图上选字」**（0.7.0 新加，PLAN-v50；设置默认关） | 词框（标出有字的地方、拖选、双击选词）——框贴不贴字一眼就看得出 |
| `PinWindow`：O 识字并拷贝、右键翻译；钉图上直接拖选字（和上一行共用 `TextPicker` / `PinTextSelection`） | 字；词框（选字的最小单位） |
| `SelectionOverlayWindow.Redact` / `LongAnnotateWindow`：一键打码（`Redaction.Boxes`）、长图识字并拷贝 | 词框（盖号码）；字 |
| `ShotHistoryWindow`（识字并拷贝）、`ShotHistory`（后台补字，搜图里的字） | 字 |
| `ExplorerMenuHost`：资源管理器右键「拷贝图中文字」 | 字 |
| `App/OverlayTranslateProbe`（自检） | 行框、词框 |
| `Clipboard/OcrQueue`（剪贴板图片后台识字）——**不走 OcrService**，自己 `OcrEngine.TryCreateFromUserProfileLanguages()` | 字 |

`HasEngine` 为 false 时各处提示「没装中文识字组件」+「打开设置」（`ms-settings:regionlanguage`）。

## 2. 拍板

已定（用户 2026-12-19）：

| # | 定了的 |
|---|---|
| D1 | 识字换成 **PP-OCRv6 small**（检测 + 识别两个 ONNX 模型）+ ONNX Runtime，在本机 CPU 上跑，不联网。 |
| D2 | **模型随包带**（安装包、App 内更新的 zip 里都有），不在第一次用时下载。 |
| D3 | **Windows 识字留作退路**：模型或运行库加载不了、某一次识字出错、用户的语言模型认不了（§3.4）时，走现在这条路，行为和现在一样。 |
| D4 | **全半角标点做后处理**：挨着中日韩字的半角 `, : ; ? ! ( ) .` 换成全角（模型常把「（）？：，」认成半角）。 |

要用户定（没回之前照推荐做）：

| # | 问题 | 推荐 | 别的选择 |
|---|---|---|---|
| Q1 | 后台识字（剪贴板图片 `OcrQueue`、截图历史补字 `ShotHistory`）也换吗 | **A 也换**：搜图里的字和识字一样准（mac 两处都用同一个 Vision）。代价：复制一张带字的图多 0.2–0.5 s CPU、模型在内存里多留 60 秒 | B 后台照旧用 Windows 识字（`ShotHistory` 要显式指定引擎） |
| Q2 | 版本和分支 | **A** 从 `windows` 切 `windows-ocr` 做，三批核完再并回，**单独做一版**（现在是 0.7.1，下一个号；这一版只有这一个改动，好测、好退）。打好包就停，发布等用户 | B 和下一批别的改动一起发 |
| Q3 | 设置里要不要「识字用系统的识字组件」开关 | **A 不加**（mac 没有；自动挑 + 自动退回）；环境变量 `KITTY_OCR_ENGINE=windows / paddle` 只在测试档认（自检、排查用） | B 设置 › 截图加一个开关（默认关） |
| Q4 | 已经识过的旧图（截图历史、剪贴板）用新引擎重识吗 | **A 不重识**，新识的才用新引擎 | B 截图历史在空闲时按新引擎慢慢重识一遍（库里记识字引擎的版本） |

## 3. 做法

### 3.1 依赖、文件、打包

1. **`Microsoft.ML.OnnxRuntime` 1.32.0**（微软的包，符合 `AGENTS.md` 红线）加到 `KittyTools/KittyTools.csproj`。包里带全平台的原生库，`-r win-x64 / win-arm64` 发布只拷对应那一份。
   发布目录里**去掉** `onnxruntime_providers_shared.dll` 和所有 `*.lib`（`onnxruntime_providers_azure.lib` 有 20.9 MB；原型删掉后照样跑）：
   写进 csproj 的发布后目标（照 `CopyPriFileToPublish` 那样），别只写在 `build-release.ps1` 里——`dotnet publish` 直接出的目录也要干净。
   `onnxruntime.dll` x64 19.6 MB（压缩后 6.9 MB）、ARM64 18.2 MB。
2. **VC++ 运行库随包（app-local）**——**最容易漏的一条**：`onnxruntime.dll` 依赖 `MSVCP140.dll`、`MSVCP140_1.dll`、`VCRUNTIME140.dll`、`VCRUNTIME140_1.dll`
   （`dumpbin /dependents` 查的），App 现有的 DLL（WinUI、Win2D、AOT 的 exe）**都不依赖**它。没装 VC++ 运行库的电脑上加载会失败（`DllNotFoundException`），
   App 会安静地退回 Windows 识字，看起来就像「没换」。
   - 来源：本机 VS 2022 Build Tools 的 `VC\Redist\MSVC\14.44.35112\<x64|arm64>\Microsoft.VC143.CRT\`（14.44.35211；本机 System32 里也是这一版，原型就是靠它跑的）。
     这四个文件是微软允许随程序分发的；路径用 `vswhere` 找（`C:\Program Files (x86)\Microsoft Visual Studio\Installer\vswhere.exe`，写全路径：它不在 PATH 里，`build-release.ps1` 现在也没用它），取最新的那个 `MSVC\*` 目录。
   - 放在 exe 旁边（DLL 搜索顺序先找程序目录）。x64 四个共约 0.75 MB，ARM64 约 1.6 MB。
   - 同样写进 csproj 的发布后目标；拷不到就**发布失败**（不能悄悄出一个缺运行库的包）。
   - 验：在没装 VC++ 运行库的 Win10 虚拟机里装新包识字（§5）；没有这样的机器就记「没测」，并至少用 `dumpbin /dependents` 列一遍发布目录里每个 DLL 的依赖，确认都能在包里或系统自带的里找到。
3. **模型**：不进 git（一个版本 31 MB，每换一次都永久留在历史里），`tools/fetch-ocr-models.ps1` 按**固定版本号**下、核 **SHA-256**，
   放到 `KittyTools/Resources/Ocr/`（同目录放一个 `.gitignore` 写 `*.onnx`，不动根目录的）：

   | 文件 | 地址（`https://huggingface.co/PaddlePaddle/` 之后） | SHA-256 |
   |---|---|---|
   | `ppocrv6_small_det.onnx` | `PP-OCRv6_small_det_onnx/resolve/28fe5895c24fd108c19eb3e8479f4ab385fbfc62/inference.onnx` | `d73e0058b7a8086bbd57f3d10b8bcd4ff95363f67e06e2762b5e814fe9c9410e` |
   | `ppocrv6_small_rec.onnx` | `PP-OCRv6_small_rec_onnx/resolve/b8f84f0b80c529de40b4fbb3544b84fa7233a513/inference.onnx` | `5435fd747c9e0efe15a96d0b378d5bd157e9492ed8fd80edf08f30d02fa24634` |

   - 脚本：已经有、哈希对得上就跳过；下载先写临时名、核对了再改名；哈希不对删掉并报错。没有 `pwsh`，写成 PS 5.1 能跑的（有中文就带 BOM）。
   - **字表进 git**：`KittyTools/Resources/Ocr/ppocrv6_small_dict.txt`，一行一个字、UTF-8 无 BOM，从识别模型自带的 `inference.yml`
     （同一个版本号，SHA-256 `ab078671bb49f06228eadccd34f1bb501e157f7a047095ffb943ba81512c77d1`）的 `PostProcess.character_dict` 抽出来：
     18708 行。抽法：`character_dict:` 下面每行 `  - ` 之后的值；单引号包着的去掉引号、`''` 换成 `'`；双引号包着的按 JSON 字符串解；其余照原样。
     `reference/ppocr/harness/models/small_dict.json` 是抽好的同一份（JSON 数组），直接转成一行一个即可。两个坑（核过的）：
     ① 字表里有一个**全角空格 U+3000**，读的时候**别 Trim、别跳过空白行**，不然后面的字整体错一位；
     ② 有 **904 个 emoji**（都在基本平面以外，一个元素两个 UTF-16 字符）：按「一行一个元素」读、别按 `char` 数；
     解码时一个类别可能追加两个 `char`，记字中心的数组要跟着追加两次（原型 `RecognizeBatch` 就是这么做的），不然后面切词的下标全错。
   - 类别数 = 字表 + 2：第 0 类是 CTC 的空白，最后一类是空格。加载识别模型后看输出的最后一维，**对不上就当模型不可用**（退回 Windows 识字、记日志），别硬解。
   - **许可**：`KittyTools/Resources/Ocr/LICENSE.txt` 写明 PP-OCRv6 模型（Apache-2.0，附全文和来源）和 ONNX Runtime（MIT；附它 nupkg 里的 `LICENSE` 和 `ThirdPartyNotices.txt`），
     照 `Resources/StatusEmoji/LICENSE.txt`、`notes-LICENSE.txt` 的做法随包发。
   - csproj：`Resources\Ocr\*.onnx`、`*.txt` 是 `Content` + `CopyToOutputDirectory`（发布只拷标了的，`windows-build-env` 记过这个坑）；
     **Release 发布时模型缺了就失败**（像 `VerifyPriInPublish`），Debug 只打一行提示（开发时没拉模型也能编、能跑，识字走 Windows）。
4. **体积**：每个架构安装后多约 50 MB（运行库 19.6 + 模型 29.7 + VC++ 0.75），zip / 安装包各多约 32 MB（模型几乎压不动）。0.7.0 的 x64 是 120 MB / zip 53.1 MB / 安装包 41.4 MB。GitCode 镜像对单个附件的大小限制没查，打出包来先问一声。
   App 内更新每次都下整个 zip，以后每次更新多下这 32 MB（D2 定了随包；嫌大以后可以照动画表情包那样单独发，§6）。

### 3.2 Core 的纯函数（配单测）

照原型拆，放 `KittyTools.Core`（单测项目只引 Core，不引 ONNX Runtime）。输入都是普通数组，单测用造出来的数据：

| 文件 | 内容（原型里对应的） | 单测要盖住的 |
|---|---|---|
| `OcrDetect.cs` | 检测的输入尺寸（`DetResizeForTest`：短边不足 64 才放大、长边封顶 4000、取 32 的倍数，`Math.Round` 是银行家舍入，和 Python 的 `round` 一样）；DB 后处理：概率图 > 0.2 的 8 连通域 → 每行最左最右的像素 → 凸包 → 最小外接旋转矩形 → 框里平均概率 ≥ 0.45 → 按 `面积 × 1.4 ÷ 周长` 外扩 → 换回原图坐标；`get_mini_boxes` 排角；`sorted_boxes`（上沿差 < 10 像素算同一行，左右排）；摆正抠图的几何（`PaddleOcr.cs` 的 `Detect` / `MinAreaRect` / `Order` / `Score` / `Sort` / `Crop`） | 横的、斜 3° 的、两个挨着的矩形各成一个框；太小（短边 < 3）、太淡（分数不够）的丢掉；外扩量；排序（同一行左右、跨行上下）；斜框摆正后的尺寸 |
| `OcrCtc.cs` | CTC 贪心解码：每帧取最大的类，0 是空白、和上一帧同类不重复；记每个字第一帧和最后一帧 → 字中心在行图里的横坐标（`帧 × 输入宽 ÷ 帧数 × 行图宽 ÷ 缩放后的宽`）；平均置信度 | 「a a」中间隔空白出两个 a、连着的只出一个；最后一类是空格；类别数和字表对不上时报错；中心坐标换算 |
| `OcrShape.cs` | 原型的同名文件整份：墨迹外接框（背景 = 四边像素中位数，离背景 ≥ max(48, 最远的四成)）、按墨迹空隙补西文空格（≥ max(3, 0.28 个墨迹高)）、按字中心切词（中日韩一个字一个词、西文连着的一个词、空格断开）、全半角（括号成对换） | 墨迹框在纯色底、深色底、彩色底上；「6222 021234567891233」+ 真实的空隙 → 补回「6222 0212 3456 7891 233」，「Release」里不插空格；切词；全半角：「看看?」→「看看？」、「(周六)」→「（周六）」、「getUserInfo(user_id)时」两个括号都不换、「8:00」「1,299」「3.14」「v2.14.0」不换 |

`OcrText`、`OcrScale`、`Redaction`、`PinTextSelection` 不改（Windows 识字那条路照旧用）。

### 3.3 App 的识别器 `Screenshot/PaddleOcr.cs`

- 两个 `InferenceSession`（检测、识别），**懒建**：第一次要用时在后台线程建（约 0.25 s），建不成（文件缺、DLL 加载不了、类别数对不上……）记一次
  `ocr.paddle-unavailable <异常类型>`，这次运行不再试，一律走 Windows 识字。
- 会话选项（原型量过，§0 / README「线程和内存」）：
  - `IntraOpNumThreads = Math.Clamp(Environment.ProcessorCount / 2, 1, 4)`。**别用默认值**：这台默认 16 个线程，一张图 1.5–1.9 s；4 个 0.27 s；8 个反而 0.76 s（小核拖后腿）。
    测试档认 `KITTY_OCR_THREADS` 好量；报告里写这台上 2 / 4 的实测。
  - `GraphOptimizationLevel = ORT_ENABLE_ALL`；内存池开着，`RunOptions` 加 `memory.enable_memory_arena_shrinkage = cpu:0`（每次跑完把池缩回去）。
    不缩：跑完常驻 500 MB；关掉池：慢 40%。
  - **识别一行一跑**（不按批）：Paddle 默认 6 行一批、补到最宽那行，长行多时更慢、内存翻倍（原型同是 4 线程：按批 0.37 s / 880 MB，一行一跑 0.27 s / 500 MB，都是没缩内存池时的数）。
- 一次识字：检测 → 排序 → 每个框摆正抠出来 → 识别 → 每行：墨迹框（`OcrShape.Ink`）→ 补空格 → 全半角 → 切词 → 词框和行框都换回原图坐标（摆正的逆变换，取外接矩形）。
  - **行框用收紧到墨迹的那个**，不用 DB 的外扩框：原型对比（125 行）收紧的框和 Windows 识字的框交并比 0.94、高度比 0.96；外扩框只有 0.81、高 1.17 倍。
    `OcrText.Groups` 的分段、`ScreenshotOverlay` 的排版、钉图选字的高亮都是照贴着墨迹的框调的。
  - 行字：补空格、全半角之后，多个空格并成一个、`OcrText.RemoveCjkSpaces`。**不走** `OcrText.JoinWords` 和 `OcrScale` 的放大重认（那是给 Windows 识字打的补丁；
    PP-OCR 检测在原始分辨率上做、识别把每行缩放到 48 像素高，12px 的字原型认得全对）。
  - 置信度低的行**不丢**（Paddle 默认门槛 0）；`OcrLine` 不加置信度字段。
- 并发：一个 `SemaphoreSlim(1)`，同一时间只跑一个识字（钉图后台读字和工具栏识字撞上时排队）；整个识字在线程池上跑（`Task.Run`），**不占 UI 线程**。
- 回收：最后一次识字后 **60 秒**没再用就释放两个会话（约 80 MB 回来），另外 `IdleReclaimer.Register` 也释放；释放要等手上那次跑完（先拿信号量）。
  下次再用重建（0.25 s + 第一张多 0.2 s）。
- 预热：`OcrService.Prewarm()`：选的是 PP-OCR、会话还没建就在后台建。`ScreenshotSession.Start` 在 `Ocr` / `Translate` 模式调（用户框选的这一两秒正好把会话建好）；
  普通截图不预热（不是每次截图都识字，不该白占 80 MB）。
- 日志（**不带识出来的字**，红线）：`ocr.paddle-ready threads=4 load=252ms`、`ocr.recognize engine=paddle ms=177 lines=14 det=26 rec=131`、`ocr.paddle-failed <异常类型>`（这次退回 Windows）、`ocr.paddle-released`。

### 3.4 `OcrService` 接进来

- **挑引擎**：设置里翻译的第一、第二语言（`NeededTags()`，没设 = 简体中文 + 英文）都在模型认得的范围里 → PP-OCR；有一个不在 → 整个走 Windows 识字（和现在一模一样）。
  模型认得的：`zh`（简繁都算）、`en`、`ja`、`fr`、`de`、`es`、`it`、`pt`、`nl`（按语言的主标签比；韩文、俄文这类模型的字表里没有）。测试档的 `KITTY_OCR_ENGINE` 能强制一边（Q3）。
- **退路**：PP-OCR 不可用 → Windows；某一次出错 → 这一次换 Windows 再认一遍（记 `ocr.paddle-failed`）。两边都没有 → 现在的「没装中文识字组件」提示。
- `HasEngine` = PP-OCR 可用（文件在、这次运行没判过不可用）**或者** Windows 挑得到引擎。各处「没装中文识字组件」的检查不用改，只是 PP-OCR 在时不会再走到。
  `OcrService.Installed`（0.7.0 加的，记住「装着」不再重查，「在图上选字」靠它决定出不出 ▾）跟着 `HasEngine` 走，不用另改；它一旦是 true 就不会变回去，
  所以 PP-OCR 半路判成不可用、系统又没装识字组件时，要靠 `PickTextAsync` 里「没有可选的字就照旧整段识字」那条路把话说清楚，核一遍。
  注意 `HasEngine` 现在每次调都去挑 Windows 引擎（`PickEngine` 新建一个 `OcrEngine`）；PP-OCR 那一半只看文件在不在、标记有没有置上，别为了判断去建会话。
- **出来的形状不变**：`(Text, Lines)`，`Lines` 里是 §3.3 的行（墨迹框 + 词框），再照旧 `OcrText.Text(lines, joined, separator)`。所有调用方不用改签名。
- **长图**：PP-OCR 检测的长边封顶 4000（再大就缩，字就糊了），所以 PP-OCR 那条路里**比 4000 高的先切段**：照 `RecognizeTallAsync` 的切法（`OcrScale.Bands(height, 4000, 400, IsBlank)`，
  段尾往上 400 行里找一行空白），每段认完把框往下挪回原位，行按段的顺序接起来。比 4000 宽的（跨几块屏）照官方做法整张缩去检测——识别抠的是原图，只有检测会糊，
  ponytail 写上「宽过 8000 时小字可能检测不到，要支持就横着也切」。`RecognizeTallAsync`、`ShotHistory`、`LongAnnotateWindow` 现在按 10000（Windows 识字的上限）切的地方不用改：
  它们切出来的每一段进来以后，PP-OCR 自己再按 4000 切。
- `CopyBarcodesAsync`（先认码）不动。

### 3.5 各入口

全部走 `OcrService`，自动换，不用逐个改；逐个核一遍（§4 第 2 批的验收）：

| 入口 | 要核的 |
|---|---|
| Alt + O 识字、截图工具栏「识字并拷贝」、钉图 O、截图历史 / 长图标注「识字并拷贝」、资源管理器右键「拷贝图中文字」 | 字对；`OcrJoinLines` 开 / 关两种都对（PP-OCR 的行框能让 `OcrText.Groups` 分段，原型 16 张里 11 张段数和 Windows 一样，其余 5 张各差一段：两张聊天少一段、技术混排多一段、大标题页少一段、拍照小字少一段——逐张看哪边对） |
| 截图翻译（交给浮窗）、「盖回截图上」 | `--overlay-translate-probe` **改前改后各跑一遍**，before / after 图并排看、`report.md` 的每段容器和字号逐条比；`ScreenshotOverlay` 里给 Windows 识字打的补丁（行内代码块那里一行切成几段、先接回再分段）留着，PP-OCR 走不到也无害；`MAC-DIFF.md` 记的「识字常丢下划线、译文里认不出代码词」看换了以后还在不在 |
| **截图选区里「在图上选字」**（`ScreenshotPicksText`，0.7.0） | 有字的地方标得准、别处压暗；拖选、双击选词（`OcrService.WordAt` 按「一个字一个框」去断词，PP-OCR 的词框也是中日韩一个字一个，接得上）；Ctrl + C、Enter、✓、Ctrl + A 都对；叠了标注、打过码的认不出来。认字时本来就有光带扫过，第一次多出来的 0.7 s 不用另做提示 |
| 钉图上拖选字 | 中文一个字一个字地选、英文按词选，高亮贴着字；`PinWindow.ReadWordsAsync` 现在「图比 `OcrEngine.MaxImageDimension` 大就不认」，PP-OCR 时这条也照旧（长截图的钉图本来就只能整张挪） |
| 一键打码（截图遮罩、长图标注） | 手机号（带空格 / 横线）、邮箱、身份证号、四位一组带空格的卡号都盖住。**原型踩过的坑**：模型把卡号组间的窄空格丢了（「6222 021234567891233」），`Redaction` 的卡号规则就认不出——靠 `OcrShape.Spaces` 按墨迹空隙补回来，补了以后 `16_redact_14` 两边都找到 4 处。长图标注的 `long-annotate.probe` 那条（「每段号码拿 64 行的窄条单独识字，看是不是都被盖住」）照跑 |
| 后台（Q1） | 见 §3.6 |

### 3.6 后台识字（照 Q1，推荐 A）

- `Clipboard/OcrQueue.cs` 不再自己建 `OcrEngine`，改调 `OcrService.RecognizeAsync(..., joined: false)` 拿字（超过上限先缩的那段可以删掉，PP-OCR 自己处理大图；
  「全部识完 1.5 秒后释放引擎」改成交给 §3.3 的 60 秒回收）。`ShotHistory` 本来就走 `OcrService`，自动换；补字本来就隔 5 秒一张（`_textTimer`），剪贴板队列隔 0.2 秒一张（`Task.Delay(200)`）——一次复制很多图时别把 4 个核一直占满，PP-OCR 时改成至少歇 1 秒。
- 选 B（后台不换）的话：`OcrService.RecognizeAsync` 加一个 `preferSystem` 参数，`ShotHistory` 传 true；`OcrQueue` 不动。
- Q4 推荐 A：已经识过的不重识（库里 `ocr_text` 有值的不动）。

### 3.7 自检

1. **`--ocr-probe=<目录>`**（只在测试档，照 `OverlayTranslateProbe` 的样子）：读 `<目录>` 里的 `*.png` / `*.jpg` 和 `gt.json`（格式同 `reference/ppocr/fixtures/`，直接拿那个目录跑），
   每张图 PP-OCR 和 Windows 各认一遍，`report.md` 写每张的字错率（严格 / 宽松，口径同原型）、耗时、行数、和 Windows 行框的交并比中位数、`Redaction.Boxes` 找到几处、
   `OcrText.Groups` 段数，最后一行汇总；再写一个 `<名字>-boxes.png`（照原型 `BoxCheck` 的颜色）。**验收**：PP-OCR 总字错率 ≤ 1%（原型 0.3%），
   `16_redact_14` 找到 4 处，交并比中位数 ≥ 0.9。这个探针是以后换模型、调参数的回归口径。
2. **内存探针**（`App/MemoryProbe.cs`）：在 `pin-window` 之后加两步：在后台识一张探针自己画的图（几行中英文，别读用户的东西）→ 空闲 `IdleSeconds` 后记 `ocr`；
   再等过 60 秒回收 + `SettleSeconds` 记 `ocr-settled`。**验收**：`ocr-settled` 回到识字之前 +5 MB 以内。
3. **`--smoke`**（打包时 `build-release.ps1` 会跑）：加一步建一下 PP-OCR 的两个会话再释放——挡住「模型没进包」「VC++ 运行库没进包」「onnxruntime.dll 缺」。
   建不成就 `--smoke` 失败（退出码另取一个没用过的，`ShellRuntime` 里 1–5 都有主了，写进那段的注释）。
4. 单测：§3.2 的三个文件。

### 3.8 文档

- `MAC-DIFF.md`「长期例外」加一条：识字引擎——mac 用系统的 Vision，Windows 用随包的 PP-OCRv6（系统的 `Windows.Media.Ocr` 中文字错率 17%，§0），
  用户的第一 / 第二语言里有模型认不了的（韩文、俄文……）时退回系统识字。原来几条「Windows 的识字……」（`MAC-DIFF.md` 里搜「识字」：行内代码块切段、丢下划线、
  截图历史进程内识、`E7 不适用` 那几处）按换了以后的实际改写或注明「只在退回系统识字时」。
- `STATUS.md`：识字那一行、发布体积、内存数字。
- 更新日志（Q2 定的那一版；写在 `items` 里，`scopeEn`、`textEn` 和这一版的 `summaryEn` 缺一个 `build-release.ps1` 就中止）：`{ "type": "feat", "scope": "截图", "scopeEn": "Screenshot", "text": "识字换成随包的识别模型：中文、中英混排、小字、表格和手机拍的图都认得准多了，也不用再装系统的中文识字组件",
  "textEn": "Text recognition now uses a bundled model: far more accurate on Chinese, mixed Chinese and English, small text, tables and photos, and no longer needs the Windows OCR language pack" }`
  （Q1 选 A 时再加一句「剪贴板和截图历史里搜图里的字也更准了」）。

## 4. 分批

| 批 | 内容 | 验收 |
|---|---|---|
| 1 | §3.1 依赖、拉模型脚本、字表、许可、csproj 的内容项和发布后目标（VC++ 运行库、去掉 `.lib` / `providers_shared`、Release 缺模型就失败）；§3.2 Core 三个文件 + 单测；§3.3 `PaddleOcr`；§3.7 `--ocr-probe` | `dotnet test` 全过；Release AOT x64 / ARM64 零警告，发布目录里有两个模型、字表、许可、`onnxruntime.dll`、四个 VC++ DLL，没有 `.lib` 和 `providers_shared`；`--ocr-probe` 拿 `reference/ppocr/fixtures` 跑出 §3.7 的验收数（和原型差不多：总字错率 ≤ 1%、打码 4 处、交并比 ≥ 0.9）；探针里写这台上 2 / 4 线程的耗时 |
| 2 | §3.4 `OcrService` 接进来（挑引擎、退路、`HasEngine`、长图切段、预热、回收、日志）；§3.5 逐个入口核；§3.6 后台（Q1）；§3.7 内存探针两步；§3.8 `MAC-DIFF.md` | `--overlay-translate-probe` 改前改后对比写进报告（哪几张变了、为什么）；`long-annotate.probe` 的打码覆盖照过；内存探针 `ocr-settled` 在 +5 MB 内、其余各项和上一批比；日志里 grep 不到识出来的字；退路三种（改名模型文件、`KITTY_OCR_ENGINE=windows`、第二语言设成韩语）都走到 Windows 识字 |
| 3 | §3.7 `--smoke` 那一步；`build-release.ps1` 跑通（拉模型、发布后目标、冒烟）、体积写进 `SIZES.txt` / `STATUS.md`；Win10 虚拟机（没装 VC++ 运行库）装包识字；版本号和更新日志（Q2）；`STATUS.md` | 打出来的 x64 / ARM64 zip 和安装包里文件齐；`setup-e2e.ps1` 过；`--update-live` 过；Win10 / 没装运行库那条测过或写明没测；ARM64 没真机写「没测」 |

## 5. 手测草稿（编号实现时接着 `HANDTEST.md` 末尾排）

1. 刚启动（会话还没建）按 Alt + O 框一段聊天记录（中英混排、数字、链接、时间）→ 拷出来的字和屏上一字不差；从松手到出「已复制识别的文字」< 1.5 s，第二次 < 0.8 s。
2. 12px 小字的设置页、深色页面、彩色横幅、表格各识一次 → 字对，表格一行一行读（不是一列一列）。
3. 用看图软件打开一张手机拍的纸质通知 / 快递单，框选识字 → 基本全对（原型拍照的两张 0 和 1 个错字）。
4. 截图工具栏「识字并拷贝」、钉图按 O、截图历史「识字并拷贝」、长图标注「识字并拷贝」、资源管理器右键「拷贝图中文字」各一次 → 都是新引擎的结果（日志 `engine=paddle`）。
5. 设置 › 截图「识字后把同一段里的换行接起来」开 / 关各识一段两段的文章 → 开时段内接成一行、段间换行；关时一行一行。
6. 钉图上拖选几个中文字、几个英文词 → 高亮贴着字，Ctrl + C 拷对；Ctrl + A 全选。截图工具栏识字旁边的 ▾ 换成「在图上选字」，框一段中英混排 → 有字的地方标得准，拖选、双击选词、Ctrl + C 都对。
7. 截图遮罩一键打码：手机号（138 0013 8000 / 138-0013-8000）、邮箱、身份证号、卡号（6222 0212 3456 7891 233）→ 全盖住；长图标注里的打码同样。
8. 截图翻译「盖回截图上」：英文网页、中文软件界面、带行内代码的文档各一次 → 排版和换之前一样好或更好，不出现字压字、译文放进卡片的段变多。
9. 设置 › 翻译的第二语言改成韩语 → 识字走系统识字（日志 `engine=windows`），中文照样能认（系统装了中文识字组件时）；改回英语 → 又是 `engine=paddle`。
10. 系统设置里卸掉中文的「光学字符识别」组件 → 识字照常，不再提示「没装中文识字组件」。
11. 测试档里把模型文件改个名 → 识字退回系统识字，日志一行 `ocr.paddle-unavailable`，不弹错误。
12. 识一次字后什么都不干两分钟 → 任务管理器「内存(专用工作集)」回到识字前 +5 MB 以内。
13. （Q1 = A）复制一张带中文的图片 → 剪贴板面板里搜图里的字搜得到；新截一张带中文的图 → 截图历史搜得到。
14. 在没装 VC++ 运行库的 Win10 虚拟机里装新版 → 识字照常（不是悄悄退回系统识字：日志 `engine=paddle`）。
15. ARM64：没真机，标「没测」。

## 6. 这一版不做（以后要做再开）

- **两栏版面的阅读顺序**：PP-OCR 按「从上到下、同一行从左到右」排，两栏的文章会两栏交替着读（Windows 识字有时会按块读）。要做就在排序前按列聚类，或者加 PaddleOCR 的版面分析模型。
- **竖排文字**：原版会把竖长条转 90° 当竖排认，原型没做（截图里几乎没有，转了反而把单个窄字认坏）。
- **韩文、俄文等**：small 的字表里没有，现在退回系统识字；PaddlePaddle 有分语言的识别模型（`korean_` / `cyrillic_PP-OCRv5_mobile_rec_onnx` 等），要支持就按语言多带一个识别模型。
- **GPU / NPU**：只用 CPU。DirectML、Windows ML（`Microsoft.WindowsAppSDK.ML`，系统共用一份 ONNX Runtime，包里就不用带 `onnxruntime.dll`）都没查它们在 Win10 上的支持，以后要省体积再看。
- **低配电脑换 tiny**：tiny（6 MB，字错率 1.3%，75 ms）在慢的电脑上可能更合适；要做就按第一次识字的耗时自动选，或者设置里给一个「更快」。
- **模型单独下载**：D2 定了随包。以后嫌 App 内更新的包大，可以照动画表情包（PLAN-v36）把模型做成单独的 release 资产，第一次识字时下、下好之前先用系统识字。
