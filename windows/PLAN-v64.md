# Kitty Tools Windows 版：第六十四版方案（PLAN-v62「ocr」块：截图里的识字、打码、盖回原图、长截图）

2026-12-31。总方案 `PLAN-v62.md`；规格 `reference/mac-0.12.1/ocr.md`；清单 `reference/mac-0.12.1/points/ocr.txt`（69 行，全部在 §7）。
**状态：在 Mac 上写的，一行没编译、没跑单测、没上机。** 分支 `claude/win-v62-ocr-afe9ce`，交接 R367–R376，手测 4380–4459（用满）。
第二轮（2026-12-31，合并之后）：复查的 14 条和别的块留的话都处理了，写在 §8；mac 当天中午的 `dd4e9b07` 也跟上了；之后查漏归这一块的几处也补了（§8 末尾）。

- 路径相对 `windows/`，`Screenshot/` 指 `KittyTools/Screenshot/`，`Core/` 指 `KittyTools.Core/`。对照的 mac 是 `41cd47d1`，`dd4e9b07` 归这一块的两处另加。
- **设置同步表：Shared +1**（`translateOverlayService`；合并后一共 182），C 组 +0；导出文件也带它（键名同 mac）。没有新设置行；退役两行（见 R372）。
- **要迁移的**：`Settings.Version` 7（R372；6 是 calm 块的）。
- `NativeMethods.txt` 没加东西。临时热键号没用（987–989 空着）。英文表：`L10nTable.Kept.cs` 删了三句没人用的（`翻译：盖回原图`、`翻译：在浮窗里看`、自动打码的旧说明），`L10nTable.Capture.cs` 删了一句（`截图翻译失败`），`L10nTable.Shot.cs` 删了一句（设置里「识字」那一行的说明），新用到的句子都在 `L10nTable.Mac.cs`。
- 识字引擎没动，还是系统的 Windows.Media.Ocr（PP-OCRv6 是 PLAN-v59）。
- 新文件：`Core/` 的 `OcrBands`（切段）、`OcrCode`（认代码）、`OcrTable`（表格）、`OcrProof`（改字的三份草稿）、`TextProofLayout`、`OverlayKeptText`（网址照原样）、`OverlayPreview`（先贴几段）、`OverlayPage`（页面上的小规则）；
  `Screenshot/TextProofWindow.cs`、`TextProofPicture.cs`、`ScreenshotSession.Ocr.cs`；`App/Settings.Ocr.cs`、`App/OverlayScreenProbe.Ocr.cs`；八个单测文件。
- 自己这一块以外动了的（都只加接线）：`Screenshot/SelectionOverlayWindow.cs`、`.Chrome.cs`、`.ShotKeys.cs`、`ScreenshotSession.cs`、`StyleTray.cs`（自动打码的说明加「和密钥」）、`Core/SelectionChrome.cs`（归 shot）；`Shell/ShellRuntime.cs` 一行；`App/Settings.cs`、`App/Settings.Shot.cs`、`Core/NewInstallDefaults.cs`（默认值）；
  `Core/Sync/SettingsSyncMap.cs`、`Storage/SettingsSyncFields.cs`、`Storage/ArchiveService.cs`（新键）；`App/OverlayScreenProbe.cs` 两行。
  第二轮另动了：`Clipboard/OcrQueue.cs`、`ClipboardStore.cs`、`ClipEntry.cs`、`Core/MultiPaste.cs`（剪贴板图片识字，clip 说好不碰）；`Translate/TranslateHost.cs`、`TranslateCoordinator.cs`（trans 让删的）。

## 1. 逐条对照

| 条目 | mac | Windows 原来 | 怎么做 | R |
|---|---|---|---|---|
| 新 5 对照原图改字 | `TextProofWindow` / `TextProofView` | 没有 | **照做**，新窗口 | R369 |
| 新 6 表格还原 | `OCRTable.swift` | 没有 | **照做**：在改字窗口里换成「表格」，拷 TSV + CF_HTML 或 Markdown | R369 |
| 新 26 盖回后当场换语言 / 服务 | 地球、▾ | 没有 | **照做**：语言只管这一次，服务记住、跟着同步 | R371 R372 |
| 新 27 点一段看原文译文 | `blockPress` | 没有 | **照做** | R371 |
| 新 28 挪选区自动重翻 | 停 0.4 秒 | 动了就换回原图，要再点一次 | **照做** | R371 |
| 新 29 打码认密钥 | `Redaction.secrets` | 只认手机号、邮箱、卡号、身份证号 | **照做**：单行、折行、私钥块、标签和值分左右两块 | R368 |
| 新 43 默认盖回原图、去掉开关 | 默认 true | 默认关（新装开） | **照做**：没动过的跟着开，特意关过的不变 | R372 |
| 新 44 默认在图上选字 | 默认 true | 默认整段拷走 | **照做**，▾ 里「拷贝全部文字」只管这一次 | R372 R373 |
| 新 54 翻好几段先显示几段 | `OverlayPreview` | 全翻完才贴 | **照做** | R370 |
| 新 55 放不下再缩一轮、不盖小图标 | `ScreenshotOverlay.layout` | 一轮排不下就进卡片；按整块 3% 看空不空 | **照做** | R370 |
| 新 57 长图切段识字 | 1280 一段、叠 96 | 高过引擎上限才按空白行切，长图标注另有一套 | **照做**，两套旧的删掉，全 App 识字共用一条 | R367 |
| 新 59 代码保留换行缩进 | `OCR.codeText` | 接成一行 | **照做** | R367 |
| 新 60 网址、邮箱、@账号照原样 | `KeptText` | 送去翻、常被改写 | **照做** | R370 |
| 新 61 代码和命令照原样 | `markSourceCode` | 一起翻 | **照做**，注释和正文照翻 | R370 |
| 新 62 小字认得准 | 长边 ≤ 1400 的小字放大 2 倍再认 | **已有**，而且更宽：平均字高不到 40 像素就按比例放大（最多 4 倍），认不出还换倍数再试（`Core/OcrScale.cs`） | 核过，不改（见「不跟」） | — |
| 新 83 长截图半点选区 | 扩到整点 | 选区本来就是物理像素 | **不适用** | — |
| 新 83 后半：位移和滚的方向相反 | 不接 | 照接 | **照做** | R374 |
| 新 94 打码盖住的字不拿去识、翻、记 | `masked` | 整张送去识 | **照做**：拿去识字的那份涂成底色 | R370 |
| 新 95 部分没翻成 | 翻好的留着，说几段 | 一批失败整张失败 | **照做** | R370 |
| 旧 122 相关：「在浮窗里看」只管这一次 | ▾ | ▾ 是记住的二选一 | **照做** | R372 |
| 没列在日志里：识字分段 | 标题和小字断开；一列短标签一行一段；行前图标认成的字去掉 | 没有 | **照做** | R367 |
| 没列在日志里：正在一键打码时出图 | 挡住，说「正在打码，稍等再出图」 | 出图等它做完再出，按了没反应的样子；识字、翻译照走 | **照做**（截图里的拷贝、识字、翻译；长图标注的拷贝、存储、识字、完成；截图里的存储、钉图归 shot） | R368 R375 |

顺着 mac 源码逐处对的时候改掉的（不在日志里）：

- 识字、截图翻译（交给浮窗那条路）失败时提示上写着系统的错误原文 → 「文字识别失败 / 请重试」（`AGENTS.md` 的红线：给用户看的错误里不放原文）。
- 没有一段要翻（全是代码、网址，或者本来就是目标语言）报成「合成失败」→ 「没有要翻译的文字」。
- 识字拷贝完的提示标题「已复制识别的文字」→ 「已复制」，带「对照着改」。
- 截图翻译正在翻时误拖了一下选区：原来只有截图翻译那条路接着翻，现在都接着翻。
- 译文卡片换内容时重放一遍长出来的动画、拖开过的跳回原位 → 原地换。
- 点选区里、点图上一段分不开 → 按住拖开 3 DIP 才算挪选区。
- 长截图面板的「存储 ▾」是系统菜单、速度分段选中那段是灰的、高度数字淡变 0.12 秒 → R374。
- 长图标注双击第二下一按就做、框外的标注还看得见 → R375。
- 识字、认码、对照改字、截图翻译慢的时候没有「识别中…」→ 过 0.3 秒出提示（R367）。
- 截图翻译、对照改字失败时一声不吭或者只在遮罩顶上说 → 提示里也说一遍（R371、R369）。
- 长图标注「另存为」点了取消，图就没了 → 刚拼好的长图、钉图上标的也给「拷贝 / 继续标注」（R375）。
- 松开鼠标就来的 Ctrl + C（划词软件替用户发的）在长图标注里被当真 → 不当真（R375）。
- 剪贴板历史里图片的字，中文之间带空格、搜不到 → R367。

**不跟**：

- **mac 的 `readsBetterEnlarged`**：Windows 识字器的毛病不一样，`OcrScale` 本来就先量字高再放大，范围比 mac 大。照 mac 再加一层只会多认一遍。
- **系统的选字层**（VisionKit 的 `ImageAnalysisOverlayView`）：Windows 没有。字框、压暗、选中底自己画（`MAC-DIFF` 已有）。
- **改字窗口里拖字进去**：RichEditBox 放开 `AllowDrop` 就会连格式、图片一起收进来，关不成只收文字，所以关着；粘贴是纯文字的。
- **「正在认表格…」**：mac 认表格要再跑一次识别（或 Vision 的文档识别）；Windows 从已经认好的行框推，当场出来，没有要等的时候。

## 2. 替用户定的

1. **选区跨两块屏时点「翻译」直接走翻译浮窗**：译文贴不回一块屏上（原来就这样，这次默认换成盖回以后仍旧）。
2. **翻译浮窗里亮着「增量翻译」时，截图里点「翻译」也走浮窗**：PLAN-v60 第 56 行写的是「自己选了盖回原图的照旧盖回」，那时盖回要特意选；现在是默认，照旧的话增量翻译就接不上截图了。mac 也是这样（HANDTEST「默认盖回原图」第 2 条）。
3. **「没动过」怎么认**：`settings.json` 每一项都写着，关着的分不出是默认还是特意关的，看设置同步记的「存过的键」（没开同步也记）。那份记录是后来才有的，再早以前关过、之后没再动过的认不出来，会跟着换成新默认；设置里拨不回去，要走 ▾ 或导入。
4. **看原文开着时眼睛只染强调色**，没有实心的字形（mac `eye.fill`）。
5. **「按住拖开 3 DIP 才挪选区」只在翻好的段上**，别处照旧一按就跟手。（现在归 shot 的 `DoublePress`，也是 3 DIP。）
6. **对照原图改字**：打开时光标直接在文字里，不用先点；Ctrl + W 也能关；Tab 在文字里打制表符（表格要用），出文字用 Shift + Tab 或鼠标；查找条是自己的一行（RichEditBox 没有现成的）；点提示上的「对照着改」用刚才认好的行，不再认一遍；一格滚轮缩放约 10%（系统给的步子）。
7. **长截图面板的「存储到「X」」**：文件夹名字太长时在 216 宽里截断，菜单不伸出面板（面板是单独一扇窗口，伸不出去）。
8. **长图标注的一键打码认整张**；mac 只认看得见的那一段。整张更放心，留着（`MAC-DIFF` 已有）。
9. **长图标注 Ctrl + 滚轮以指针为中心缩放**；mac 只有捏合这样，没有滚轮缩放。
10. **跨屏时撤销、重做也不能用**（响一声、说为什么，两颗钮变淡）：跨屏的图不带标注，放回来的打码屏上看着盖了、出去的图没盖。mac 没有跨屏选区。
11. **长图标注「另存为」取消**：刚拼好的长图、从钉图打开的给「拷贝 / 继续标注」，从截图历史打开的不提示（同 mac 的代码）。钉图那条有三处和 mac 不一样：说明写「已标到钉图上」（mac 写「没记进截图历史，不拷贝就没了」，可标好的其实已经在钉图上）；「继续标注」完成以后还回到那张钉图（mac 另开一张，和钉图没关系了）；「拷贝」不自动上传（同标注窗口里的规矩：钉图是旧图）。
    从它打开别的窗口时它先让到后面（mac 的一直在最上面，新窗口被盖着）。
12. **剪贴板里已经识过的旧图不重识**：搜的时候把中文之间的空格去掉就搜得到；旧的那几条「复制图中文字」拷出来照旧带空格。
13. 截图里的 HUD（译文卡片、菜单）字号照 mac 原数，不加 1，和这一层别的字一致。

## 3. 交接

**先核对编译**：静态检查脚本没有新问题，但没有编译器。最可能断的地方：

- `Screenshot/TextProofWindow.cs`：RichEditBox 的 `Document.Selection`、`GetRange(…).ParagraphFormat` 整个赋回去、`AddTab`（单位是磅）、`Selection.TypeText`；标题栏正中的分段和拖动区。
- `Screenshot/ScreenshotTranslator.cs`：`Outcome` / `Recognized` 两个 record 的可空参数、`Task.WhenAll` 里的局部函数、`TranslateError.Stopped` / `Refused` / `Truncated` 用 `ReferenceEquals` 比，它们得是单例（是）。
- `Core/ScreenshotOverlay.cs`：排版改成队列以后的局部函数捕获（CS0165 / CS0136）。
- `SelectionOverlayWindow.TranslationCard.cs`：`(RectD Area, string Source, string Translation)?` 这种可空的带名字元组。
- `OcrService.SayIfSlowAsync<TResult>`：包着返回元组的 `Task`（`Task<(string, IReadOnlyList<OcrLine>)>`）时类型推得出来；`LongAnnotateWindow.OfferAfterCancelAsync` 里 `ScreenshotSession.Taken` 的 `new(…)` 按位置传参。

- **R367 识字：切段、认代码、分行**（`Core/OcrBands.cs`、`OcrCode.cs`、`OcrText.cs`，`Screenshot/OcrService.cs`）。高过两段的图切成 1280 行一段、叠 96 行，最多 3 段一起认；切口上的半行、两段都认出来的行去掉；一段里一个字没有就再切两半。
  一行行像代码、终端输出的不接行，换行、缩进（按字宽算、两格一档）、空行补回来。**所有识字都走这里**（快捷键识字、截图、钉图、历史、长图标注、剪贴板图片）。`OcrScale` 里按空白行切段的旧办法删了。
  不高的图也走同一条路：一个字没有、又高过 384 行就切两半再认。盖回原图时，一行只有一个字、比正文高 1.3 倍、近似方的（图标认成的字）不要（`OcrText.DroppingIconLines`）。
  剪贴板历史的图片（`Clipboard/OcrQueue.cs`）走 `ShotHistory.RecognizeFileAsync`：长图按段解码，存着换行；搜索和摘要去掉中文之间的空格（`OcrHit.Searchable`），旧的那几条也搜得到。
  识得慢（过 0.3 秒）出一条「识别中…」（`OcrService.SayIfSlowAsync`），出了结果就换掉；对照改字开窗、译文贴上之前自己收（`HideSlowNotice`）。
  三份共用的（都在 `OcrService`，别再各写各的）：`SayNotInstalled()` 没装识字组件时说去哪装、带「打开设置」；`CopyText(text, html = null)` 写剪贴板 + 记历史，没写进去就说「没能复制 · 剪贴板被别的程序占着，稍后再试」、交回 false，调用方就此停下；`KeepRecognized(text)` 截图翻译认出的原文，按「复制识别出的原文」拷或只记历史。
  **核对**：日志 `ocr.bands count=… lines=…`；4K 整屏的识字时间不比原来慢（切成两三段并行，应该更快）；代码识出来的缩进对不对（引擎给的词框贴着墨迹，和 mac 的行框不一样，要是整体偏一格，调 `OcrCode` 里取字宽的分位数）。
- **R368 打码认密钥**（`Core/Redaction.cs`、`SelectionOverlayWindow.Redact.cs`、`LongAnnotateWindow.Canvas.cs`）。规则、正则照 mac 抄，期望值照 mac 的 `RedactionTests`。
  正在识字找要打码的内容时，拷贝、识字、翻译先挡住：响一声、说「正在打码，稍等再出图」（`RefusedByRedaction`，截图遮罩和长图标注各一个）；截图里的存储、钉图、贴进 App 由 shot 用同一个挡。
  **跨屏时撤销、重做不能用**（`StepHistory`）：以前画了打码、撤销、把选区拖成跨屏、再重做，打码又画在屏上，出去的图却没盖。
  **核对**：Windows 的识字常把 `_` 丢掉、`l` 认成 `I`；拿真的 `sk-…`、`ghp_…` 样子的假密钥截几张，认得出几成写进报告。
- **R369 对照原图改字**（`Screenshot/TextProofWindow.cs`、`TextProofPicture.cs`，`Core/OcrProof.cs`、`OcrTable.cs`、`TextProofLayout.cs`）。左图右字，三档排版各记各的改动，光标在哪行图上标哪行，点图上一行右边选中它；
  「拷贝全部」在表格档放 TSV + CF_HTML；改过没拷就关的记进剪贴板历史；关掉截图功能时一起收。
  在「照原图分行」里改了字，「表格」跟着重认。左图按过倍数（Ctrl + 滚轮、捏合）以后才不跟着窗口变；图没拿到时说「文字识别失败 / 请重试」。
  **核对**：① 输入法组字中不当成改过、不挪标记；② 表格档的制表位把几列对齐（设了 32 个，超过 32 列的后面几列不保证对齐）；③ 粘进 Excel / WPS 一格一格；④ 图高过 16384 像素时显示得出来（缩过再贴）；⑤ 深色、高对比度各看一眼；⑥ 开一张比左栏宽的图，一开就正好按宽放下（`ChangeView` 第一次可能被系统忽略，那样会在下一拍再来一次）。
- **R370 盖回原图：认、翻、贴**（`Screenshot/ScreenshotTranslator.cs`，`Core/ScreenshotOverlay.cs`、`OverlayKeptText.cs`、`OverlayPreview.cs`、`OverlayRequests.cs`、`OverlayRetry.cs`、`OverlayPixels.cs`）。
  顺序：打码盖住的地方涂成那一圈的底色 → 识字 → 分段（代码段打上记号）→ 合批翻，翻好一批就把已经有的贴一遍（同时只贴一遍）→ 少了网址的拆开翻中间的字 → 排版：放不下的排到队尾再缩一轮（最小 10 磅、行挨着行、上下用到相邻段的正中间）→ 去字、画字。
  一批没成只是那几段留原文；断网直接停；被拦下、被截断的那一批逐段补（`TranslateError.Refused` / `Stopped`）。
  **核对**：① 日志 `screenshot.overlay-timing` 里的 read / segments / code；② 一整页英文几秒内先出来几段，已经贴上的不来回跳；③ 中文密排的设置页译成英文，译文不压到旁边的图标。
- **R371 盖回原图：页面**（`SelectionOverlayWindow.Translate.cs`、`.TranslationCard.cs`、`ScreenshotSession.Ocr.cs`，`Core/OverlayPage.cs`）。翻译 ▾ 和卡片上的地球：译成（自动、常用、更多…）、服务（开着的多于一个才有）；换了马上重翻，字不重认。
  点图上一段看它；挪了选区停 0.4 秒重翻；加了、挪了打码也按新的重翻。扫光、压暗（图上选字的也是）跟着选区的圆角；翻译失败、没开服务、合成失败时提示里也说一遍。**核对**：① 语言「更多…」那一长串不出屏（`SelectionChrome.Menu` 夹住了）；② 译文卡片里能选字、Ctrl + C 拷选中的，Esc、工具键还归截图页；③ 切去录屏时译文、卡片都撤掉。
- **R372 默认值和设置**（`App/Settings.cs` 迁移、`Core/NewInstallDefaults.FollowsNewDefault`、`App/Settings.Ocr.cs`）。`TranslateScreenshotOverlay`、`ScreenshotPicksText` 默认换成 true；设置里那两行由 settings 块退役（只给存过 false 的人留着）。
  `translateOverlayService` 存服务 id，跟着同步和导出；停用了、删掉了当没选过。**核对**：拿一份 0.7.5 的 `settings.json`（两项都 false、`SyncStoredKeys` 里没有）打开 → 两项变 true；`SyncStoredKeys` 里有的不变。
- **R373 识字钮和图上选字**（`SelectionOverlayWindow.PickText.cs`）。▾ = 拷贝全部文字（设置成直接拷的人是「在图上选字」）+ 对照原图改字…，都只管这一次、不打勾；打码盖住的字选不到、拷不走。`CaretPair`（钮和 ▾ 拼成一颗）在这个文件里，shot 按 mac `dd4e9b07` 改成一整块悬停底。
- **R374 长截图**（`Core/ScrollStitcher.cs`、`Screenshot/ScrollPreviewPanel.cs`、`ScrollHeightReading.cs`）。认出来的位移和正在滚的方向相反时不接；「存储 ▾」换成 HUD 菜单（同一份 `HudMenu`，按键先收它）；速度分段选中那段是强调色；高度数字换成 0.16 秒的淡变、等宽数字；▶ 往右 1。存储和 ▾ 用截图工具栏那一对 `CaretPair`（mac `dd4e9b07`），悬停底跟着一起变。
  **核对**：面板是不激活的窗口，HUD 菜单在里面点得到、点外面收得掉。
- **R375 长图标注窗口**（`Screenshot/LongAnnotateWindow.cs`、`.Canvas.cs`）。双击松手时没拖开才算；收下裁剪以后框外的标注不画、点不中、不起笔；Ctrl + 滚轮、捏合以指针为中心；标的是钉图时打码不烧进去、「完成」说标到钉图上（pin 块交过来的）。
  接上了 shot 的接口：标注待在裁剪框 / 图里、荧光笔贴着字行、「更多样式」、握手和竖条光标、托盘和菜单的影子跟着动。
  正在一键打码时拷贝、存储、识字、「完成」响一声、不出（`RefusedByRedaction`）；松开鼠标就来的 Ctrl + C 不当真（`IsStrayCopy`：别的程序发的 0.25 秒内、键盘来的 0.15 秒内，从松开左键算，这扇窗口里按钮上松的也算）；
  刚拼好的长图、钉图上标的「另存为」点了取消 → `ScreenshotSession.SaveAsCancelledAsync` 那条提示，「继续标注」打开的是没打码的原图加全部标注，钉图上标的完成后回到那张钉图。
  从这里点「对照着改」「打开设置」时，这扇窗口先不置顶（`LongAnnotateWindow.StepBack`），点回来再置顶：它盖满整屏，不让开的话新窗口开在底下看不见。
  **核对**：先取消置顶、再开新窗口，新窗口应该在上面；没在上面就改成把新窗口也置顶。拷贝、存储时图没编成说「截图编码失败 · 请重试」，窗口已经关了，提示上给「拷贝」「继续标注」（R477）。
- **R376 逐帧自检**（`App/OverlayScreenProbe.Ocr.cs`）：`--overlay-screen-test=<目录>` + `KITTY_OVERLAY_ONLY=ocr`，九步，期望值在 §7.7；长截图面板看原有的 `scroll` 段。用这一套是因为 `MotionScreenProbe` 每段开头会把底板提到最前，盖住截图遮罩。

### 3.9 给别的块

合并时的三处冲突、`v62-ocr-after-shot.patch` 都已经做进 `claude/win-v62`。现在还剩的：

- **shot 都接了**（它的 `0495f668`，合进来就有）：截图里的拷贝、存储、另存为、钉图在一键打码时先挡住；有标注时按右键不停掉正在翻的（复查第 5 条）；`CaretPair` 的整块悬停底。和这条分支试合过，不冲突。
- **shot 的 `ShrinkChip`**：`SelectionOverlayWindow.Chrome.cs` 里那三小段（`using`、调用、函数）从 `0495f668` 原样拿过来的，这样长图标注单独也编得过；试合出来和 shot 那份逐字一样，不会出两份。
- **shot / pin / input**：`ShotHistoryWindow.cs`、`PinWindow.cs`（识字拷贝那处）、`ExplorerMenu/ExplorerMenuHost.cs`（`CopyImageTextAsync`、`TranslateImageTextAsync`）的 `OcrService.RecognizeAsync` 外面包一层 `OcrService.SayIfSlowAsync(…)` 就有「识别中…」（mac 这几处都有）；自己不出结果提示的，做完调 `OcrService.HideSlowNotice()`。
  没装识字组件那句换成 `OcrService.SayNotInstalled()`（钉图、截图历史现在说明是空的，右键那两处自己写了一遍）；识字拷贝那几行换成 `if (!OcrService.CopyText(text)) return;`（钉图、截图历史没写进去时现在还说「已复制」）。`SayIfSlowAsync`、`NotifyCopied` 的签名没动。
- **shot**：取色 `ScreenshotSession.CopyColor` 没写进剪贴板时一声不吭就收遮罩，查漏第 3 条归 shot，也可以用 `OcrService.CopyText(hex)`。
- **settings / trans / pin 交过来的都做了**：旧说明文字删了、`TranslateOverlayShot` 和 `ShowRecognized` 的 `shot` 参数删了、钉图上画的打码完成以后还能再改、从钉图开的不再说「已存回截图历史」。截图历史、钉图识字拷贝完的「对照着改」（`TextProofWindow.NotifyCopied`）pin 正在接（同一时刻看它的检出，还没提交）。
- **input 说的整扇淡入淡出、手形链接按钮，这一块没有要接的**：mac 的 `AnnotateOverlay`、`ScrollCapture` 收起都是当场没（`orderOut`），`TextProofWindow` 是普通窗口；这几处也没有 `.pointerStyle(.link)`。

## 4. 手测（4380–4459，写法照 `HANDTEST.md`；都**没测**）

慢放：手机 240 帧拍屏，或者录屏后逐帧看。标 ★ 的先走。

### 识字

4380. ★ **图上选字是默认**：没动过识字方式的，截图框一段字按 O → 字亮成一块一块、别处压暗；拖选一句 Ctrl + C 拷的是这一句，什么都不选拷全部。
4381. **只管这一次**：识字 ▾ →「拷贝全部文字」→ 整段拷走；下一次按 O 还是在图上选。▾ 里没有打勾。
4382. **特意选过的不变**：0.7.5 里把识字改成过「拷贝全部文字」又升级的 → 按 O 照旧整段拷，设置里那一行还在；改回「在图上选字」、关窗再开 → 那一行没了。
4383. ★ **长图识字**：长截图一页五六屏长的网页，拼完识字 → 从头到尾都在，没有一行出现两遍，也没有半行。历史里再识一次也一样。
4384. **整屏小字**：100% 缩放的屏上截整屏（终端、代码编辑器、网页脚注）识字 → 大多认得出，不说「没有识别到文字」。
4385. ★ **代码**：框一段带缩进的代码（VS Code、终端输出）识字 → 换行、缩进、空行都在；框一段正文 → 照旧接成段。
4386. **设置页、菜单**：框系统设置左边那一列 → 一项一行，不接成一句；前面的图标没有变成乱字。

### 对照原图改字

4387. ★ 截图框一段字，识字 ▾ →「对照原图改字…」→ 出一扇窗口，左图右字，光标在字里；挪光标 → 图上对着的那一行跟着标出来；点图上一行 → 右边选中那一行。
4388. **三档**：改一个字 → 换「照原图分行」→ 换回来，改的还在；每一档各记各的。
4389. ★ **表格**：框一张表（网页、Excel 截图），换到「表格」→ 几列对齐；拷贝全部，粘进 Excel → 一格一格；「拷贝成 Markdown」粘进记事本 → 有表头和分隔行。不是表格的图换到这一档 → 说「这张图里没认出表格」。
4390. **快捷键**：Ctrl + Enter 拷贝全部；Ctrl + F 出查找条，Enter 下一个、Esc 收起；Ctrl + W 关窗；查找条没开着时 Esc 什么都不做（同 mac）；Shift + Tab 从文字里出去。
4391. **缩放**：Ctrl + 滚轮、触控板捏合放大图 → 以指针那一点为中心，最大 4 倍；放大以后拉宽窗口图不跟着变；没放大过的跟着变宽。
4392. **没拷就关**：改一个字、不拷、关窗 → 剪贴板历史里多一条改过的；没改过的不多。
4393. **开几扇**：连开三扇 → 一扇比一扇往右下错开；设置里关掉「截图」→ 全收掉。
4394. **提示上的「对照着改」**：▾「拷贝全部文字」→ 提示「已复制」带「对照着改」→ 点它开同一扇窗口。识字快捷键、长图标注里的识字也有。
4395. **中文输入**：在右边用拼音打几个字 → 组字时图上的标记不乱跳，确认以后才算改过。
4396. **深色、高对比度、英文界面**各开一次：底、分段、标记都看得清，按钮文字不被截。

### 打码

4397. ★ **密钥**：记事本里写几行假的（`sk-` 加二十几个字母数字、`API Key: …`、`Bearer …`、一段 `-----BEGIN PRIVATE KEY-----`），截图点打码的「自动」→ 都盖上，折成两行的下半行也盖上；旁边的普通单词、网址不盖。
4398. **标签和值分两块**：网页后台里左边「Secret」右边一长串 → 右边盖上。
4399. **识着的时候**：点「自动」以后马上 Ctrl + C → 响一声、说「正在打码，稍等再出图」，不出图；一两秒后再按正常。
4400. **长图**：长图标注里一键打码 → 整张都找到，切段的地方没有漏一半的。

### 盖回原图

4401. ★ **默认盖回**：没动过那个开关的，按截图翻译快捷键框一段外文 → 留在截图页，译文盖回原处；浮窗「⋯」和设置里都没有这个开关了。特意关过的照旧出浮窗，设置里那一行还在。
4402. **在浮窗里看**：翻译 ▾ 或卡片上的钮 → 这一次出浮窗；下一次照旧盖回。
4403. ★ **换语言**：翻好以后点卡片上的地球 →「译成：自动…」→「日语」→ 很快换成日语（不再停在识字那一下）；收起截图再截一张 → 语言回到原来的，翻译浮窗顶上的没变。
4404. **换服务**：「服务：…」换一家 → 卡片标题写着新的那家，下一次截图还是它；选「按设置里的顺序」→ 回去。只开着一家时没有这一项。
4405. **「更多…」**：语言那一长串 → 不伸出屏幕（选区贴着屏幕上边、下边各试一次）；再点一次那颗钮收起，点外面也收起。
4406. ★ **点一段**：点图上翻好的一段 → 描出一圈，卡片里是它的原文（灰）和译文，都能拖选、Ctrl + C 拷选中的，「拷贝译文」只拷这段。卡片原地换，不重新长出来；拖开过的卡片不跳。再点它、点 Esc → 回到平常的卡片。
4407. **按住拖**：在翻好的一段上按住拖开 → 照旧是挪选区；指针停在段上是手指，别处是拖动的光标。
4408. ★ **挪了重翻**：翻好以后拖一下选区的边、按几下方向键 → 换回原文、说「选区变了，停下后重新翻译」，停不到半秒自动翻；按着不放时不翻。另框一个新的 → 不自动翻（截图翻译进来的照旧框完就翻）。
4409. ★ **先出来几段**：框一整页英文（十几段）→ 一两秒内先出来几段，后面陆续换上，扫光一直在；已经出来的不来回跳。翻到一半挪选区 → 马上换回原文，之后没有译文再冒出来。
4410. ★ **断网**：翻到一半关 Wi-Fi → 出来的留着，说「有 N 段没翻成，点「翻译」再试一次」；开网再点全翻好。一开始就断网 → 几秒内说翻译失败，图是原文。
4411. ★ **打码盖住的**：框一段英文，打码盖住一行、再盖住另一行的半截，点翻译 → 盖住的那行没有译文，剪贴板历史新的那条原文里也没有；半截那行留原文、译文在卡片里。撤掉打码 → 底下还是原来的英文。
4412. **译文上再打码**：翻好以后在译文上画一块打码 → 说「打码变了，重新翻译」，按新的重翻。
4413. **网址照原样**：框一段有网址、邮箱、@账号的英文 → 它们一个字不差，只有别的字翻了；单独一行网址不动。
4414. ★ **代码照原样**：框一段带代码的英文文档 → 正文和 `//` 注释翻了，代码不动；只框代码 → 「没有要翻译的文字」。
4415. ★ **放不下再缩**：框一段快占满的中文列表译成英文 → 每条都换成英文、长的折成两行小一圈，没有半中半英，上下不叠；平常的英文网页译成中文 → 和以前一样大、位置没变。
4416. **不盖图标**：框一块带小图标、头像、开关的界面来回译 → 图标都完整。
4417. **看原文**：点眼睛 → 图上换回原文、眼睛染上强调色；再点换回译文；看着原文时拷贝截图 → 出的是原文那张。
4418. **增量翻译亮着**：浮窗里开着增量翻译，截图点「翻译」→ 接到浮窗里，不盖回。
4419. **跨两块屏的选区**：点翻译 → 直接走浮窗。

### 盖回原图的动画（慢放看）

4420. ★ **扫光**：一道白光从左到右 1.1 秒一轮，两头慢中间快，循环没有顿；选区先暗一点点。
4421. ★ **贴上去、看原文**：两张图交叉淡变约 0.18 秒，没有闪白、闪黑。
4422. ★ **卡片**：晚一点点从靠选区的那条边长出来（0.94 → 1、挪 8），约 0.35 秒停稳、冲过头看不太出；关掉当场没。影子跟着一起长。
4423. **减弱动态效果**：系统关掉动画 → 没有扫光、只暗一点；贴译文照旧淡；卡片只淡入。
4424. **取消**：翻到一半按 Esc → 当场换回原图，没有动画。

### 长截图

4425. ★ **存储 ▾**：长截图面板点 ▾ → 出的是截图里那种深色小菜单，不是系统菜单；再点一下收起，点面板别处收起，菜单开着按 Ctrl + S 先收它。
4426. **速度**：慢 / 中 / 快选中的那段是强调色。
4427. **高度数字**：滚的时候数字原地淡变、不左右抖；旧的淡掉新的淡出来约 0.16 秒。
4428. ★ **往回滚**：自动滚动时，页面里有几段一模一样的列表 → 不会接反、不会忽然短一截。
4429. **纸带、接缝、抖动**：新接的一段从下面滑进来 0.2 秒，接缝处一道光 0.4 秒灭；滚太快 → 那行提示字横着抖一下、边框变橙。

### 长图标注

4430. ★ **双击**：双击一段字 → 松手时才进去改；第二下按住拖开 → 挪这段字，不进改字。双击箭头中间的点 → 拉直。
4431. ★ **裁剪**：把裁剪框拖小、按 Enter → 框外的标注看不见、点不中，在框外按下不画；再裁大 → 又都在。调着框时标注都看得见。
4432. **缩放**：Ctrl + 滚轮、触控板捏合 → 指针底下那一点不动；Ctrl + = / − 以画面正中。
4433. **钉图按 A**：钉一张图、按 A、打一块码、画个箭头、点「完成」（提示「完成：标到钉图上，不出图」）→ 钉图换成标过的、说「已标到钉图上」；再按 A → 打码还能挪、能删。截图历史里的照旧说「已存回截图历史」。
4434. **待在框里**：矩形、箭头往图外拖 → 停在图边；挪出去至少留一截。
4435. **荧光笔**：在一行字上横着涂 → 贴住这一行、和字一样高；按住 Alt 随手涂；落笔前光标是一根竖条、和字一样高，放大图跟着变高。
4436. **更多样式**：点色点后面那颗滑杆钮 → 颜色、不透明度、粗细；拖着图上跟着变，松手记一步撤销。
4437. **光标**：指着标注是张开的手、按着是握住的手，按住 Alt 拖是带加号的箭头，按空格是手。

### 其他

4438. **同步、导出**：换过一次「先用哪家服务」→ 另一台电脑（或 Mac）同步后也是它；导出的 JSON 里有 `translateOverlayService`，没选过的没有。
4439. **读屏**：讲述人念识字 ▾「识字的方式」、翻译 ▾「翻译的方式」、地球「语言和服务」、眼睛的「图上是原文 / 图上是译文」。
4440. **逐帧自检**：`KITTY_OVERLAY_ONLY=ocr` 跑 `--overlay-screen-test`，九步对着 §7.7 看。

### 第二轮改的

4441. ★ **跨屏时打码不漏**（两块屏）：画一块打码 → Ctrl + Z → 把选区拖到跨两块屏 → Ctrl + Y → 响一声、说跨屏时不能标注，打码不回来，撤销 / 重做两颗钮是淡的。改成把选区整个挪到另一块屏再 Ctrl + Y → 也只响一声。
4442. ★ **剪贴板图片搜字**：复制一张有中文的截图，等十来秒，打开剪贴板面板搜图里的两个字 → 搜得到，摘要里字和字之间没有空格；「复制图中文字」粘出来有换行。升级前就识过的旧图也搜得到。
4443. **剪贴板里的长图**：复制一张长截图 → 搜最底下那一段的字也搜得到。
4444. **没装识字组件**：只装了英文组件的机器上复制图片 → 不报错、不反复重试；装上中文组件重开后补识。
4445. ★ **长图标注里正在打码**：点「自动」以后马上 Ctrl + C、Ctrl + S、按 O、点「完成」各试一次 → 都响一声、不出图、窗口不关；做完再按正常。
4446. **划词软件的 Ctrl + C**：开着会自动取词的软件，在长图标注里拖一笔松手 → 窗口不关、不拷贝；自己隔一会儿按 Ctrl + C 照常拷。长截图、截图历史改标注、钉图按 A 三种打开方式各试一次。
4447. ★ **长图另存为取消**：拼好的长图点标注、画两笔、打一块码 → 另存为 → 取消 → 提示上有「拷贝」「继续标注」；拷贝出来的带标注和打码；继续标注 → 打码还能挪、能删。钉一张图按 A、画一笔 → 另存为 → 取消 → 也有这条提示，写「已标到钉图上」；点「继续标注」再点「完成」→ 还是换到那张钉图上。从截图历史打开的取消 → 不提示。
4448. **「识别中…」**：识一张很长的图 → 出「识别中…」，结果出来就换掉；小图识得快 → 不闪它；对照原图改字 → 窗口一开它就没了；翻到一半按 Esc → 它跟着没。
4449. **圆角选区**：设了截图圆角，或者点选一扇圆角窗口 → 翻译时扫光、压暗，图上选字时的压暗，四个角都是圆的。
4450. **翻译失败**：断网点翻译 → 遮罩顶上和提示里都说；提示里没有网址和系统的错误原文。
4451. **图标不当字**：框一排「图标 + 一个词」的侧栏翻译 → 图标完整，词翻了，没有多出单个怪字的译文。
4452. **改字换表格**：对照原图改字，在「照原图分行」里把表格里的 O 改成 0 → 换到「表格」→ 也是 0。
4453. **改字窗口左图**：开一张比左栏宽的图 → 一开就按宽放下；拉宽窗口图跟着变宽，Ctrl + 滚轮放大过以后不再跟。
4454. **长截图面板的存储、译文卡片的小钮**：指针在存储和 ▾ 之间来回 → 两半是一整块底、指着的那半亮一点，按下一起缩（要 shot 那份合进来）；译文卡片右上角几颗小钮的悬停底是小圆角方块，不是圆。

### 查漏补的

4455. ★ **剪贴板被占着**（开一个一直占着剪贴板的小程序，占一秒多）：识字拷贝、长图标注按 O、框一个二维码、对照改字里「拷贝全部」、译文卡片「拷贝译文」、图上选字按 Ctrl + C → 都说「没能复制 · 剪贴板被别的程序占着，稍后再试」，不出现「已复制」。
4456. **复制识别出的原文**：开着这个设置、剪贴板被占着时点截图翻译 → 说没能复制，译文照出，原文照样在剪贴板历史里；关着设置 → 剪贴板不动。右键「翻译图中文字」同样。
4457. **没装识字组件**：识字、对照原图改字、截图翻译（盖回原图、走浮窗两种）、长图标注按 O → 都写着去哪装；点「打开设置」→ 系统设置在最前面，截图遮罩收起、长图标注留在后面。
4458. ★ **长图标注里对照着改**：长图标注按 O → 提示上点「对照着改」→ 改字窗口在最前面、能打字；点回长图标注 → 它回到最前面、盖住任务栏，标注都在；关掉改字窗口 → 也回来。
4459. **长图标注出图没成**：看 HANDTEST 里改过的那一条（窗口先关，提示上给「拷贝」「继续标注」）。

## 5. 更新日志建议（0.8.0）

| type | 中文 | English |
|---|---|---|
| feat | 识字能对着原图改错字：识字旁的 ▾ 选「对照原图改字…」，左边原图、右边文字，光标在哪一行图上就标出哪一行，能换排版再拷贝 | Proofread recognized text next to the image: choose Proofread Against Image… from the menu beside Capture Text, fix mistakes with the matching line highlighted, and switch layouts before copying |
| feat | 截图里的表格能还原成真正的表格：粘进表格软件一格一格放好，也能拷成 Markdown | Turn a table in a screenshot back into a real table: paste it into a spreadsheet cell by cell, or copy it as Markdown |
| feat | 截图翻译盖回原图时能当场换：点译文卡片上的地球，或「翻译」旁的 ▾，选译成什么语言、用哪家服务，马上重翻。语言只管这一次截图，服务会记住 | When a screenshot is translated in place, you can switch on the spot: click the globe on the translation card, or the arrow next to Translate, to pick a language or service. The language applies to this screenshot only; the service is remembered |
| feat | 截图翻译盖回原图后，点图上的一段，就能看这一段的原文和译文，都能选中、单独拷贝 | After a screenshot is translated in place, click any part of it to see its original text and translation. You can select either one or copy just that part |
| feat | 截图翻译盖回原图后再挪动、拉大选区，停下来会自动重新翻译，不用再点一次 | Move or resize the selection after translating a screenshot in place and it translates again on its own once you stop |
| feat | 打码的「自动」也认得出密钥了：API Key、访问令牌、私钥这些，折成几行的也会整段盖上 | The Auto button for blurring now also covers API keys, access tokens and private keys, even when they wrap onto several lines |
| ui | 截图翻译默认把译文盖回截图上，不再弹出翻译浮窗，设置里那个开关也去掉了。想对比几家或者看词典，点译文卡片上或「翻译」旁 ▾ 里的「在浮窗里看」，只管这一次；以前特意选过「在浮窗里看」的不变 | Translate Screenshot now puts the translation back on the image by default instead of opening the translation panel, and its switch is gone from Settings. To compare services or see the dictionary, choose Show in Panel on the translation card or under ▾ next to Translate; it applies to that one time only. If you had chosen the panel yourself, nothing changes |
| ui | 截图里的识字默认在图上选字：拖动挑要的几句，没选就拷全部。想直接整段拷走，点识字旁 ▾ 里的「拷贝全部文字」；有二维码要拷它的内容也走这里。以前特意选过「拷贝全部文字」的不变 | Capture Text in the screenshot toolbar now lets you select text right on the image: drag to pick the lines you want, or copy with nothing selected to get everything. To copy it all at once, or to read a QR code, choose Copy All Text under ▾ next to it. If you had chosen Copy All Text yourself, nothing changes |
| perf | 截图翻译盖回原图时，翻好几段就先显示几段，不用等整张图都翻完 | When a screenshot is translated in place, each part now appears as soon as it’s ready instead of all at the end |
| fix | 截图翻译盖回原图不再一半留着原文：译文太长放不下时，会把字再缩小一点、两行排紧贴上去；实在放不下的才留原文，译文照旧列在旁边的卡片里。也不会再盖住旁边的小图标 | Screenshots translated in place are no longer left half untranslated: when a translation is too long to fit, it’s set a little smaller and tighter. Only text that still can’t fit keeps the original, with its translation in the card beside the screenshot. Translations also no longer cover small icons nearby |
| fix | 截图翻译盖回原图时，有几段没翻成不再整张都没有译文：翻好的留着，没翻成的留原文，并告诉你有几段 | If some parts of a screenshot can’t be translated, the rest now stay translated; those parts keep their original text and you’re told how many there are |
| fix | 截图翻译盖回原图时，网址、邮箱、@账号、代码和命令原样留着，注释和正文照常翻译 | When Translate Screenshot puts the translation back on the image, web addresses, emails, @names, code and commands stay exactly as they were, while comments and body text are still translated |
| fix | 截图翻译盖回原图时，打码盖住的字不再拿去识别和翻译，也不会记进剪贴板历史 | Text you’ve redacted is no longer recognized, sent for translation or saved to clipboard history when you translate a screenshot in place |
| fix | 很长的图也能从头识字到尾，不再漏掉或重复几行，截图翻译和自动打码一起变准 | Tall images are now read from top to bottom without missing or repeating lines, which also improves screenshot translation and auto redaction |
| fix | 识字认出代码或终端里的字时保留换行和缩进，不再接成一行 | Capture Text now keeps line breaks and indentation when the text is code or terminal output, instead of joining it into one line |
| fix | 长截图自动滚动时，遇到几段一样的内容不再接反 | Scrolling captures no longer join content backwards when a page repeats the same lines during auto-scroll |
| fix | 剪贴板里的图片，图里的中文现在搜得到了；长截图从头到尾都识，复制出来的字带换行 | Chinese text inside images in the clipboard history can now be found by searching. Tall screenshots are read from top to bottom, and copied text keeps its line breaks |
| fix | 选区跨两块屏时不能再把撤销掉的打码重做回来：那样屏幕上看着盖住了，存出去的图里却没有 | You can no longer redo a blur while the selection spans two displays. It looked covered on screen but was missing from the saved image |
| fix | 识字、复制二维码、拷贝译文时，如果剪贴板正被别的软件占着，会告诉你没复制成，不再照样显示「已复制」 | If another app is holding the clipboard when you capture text, copy a QR code or copy a translation, you’re now told it wasn’t copied instead of seeing “Copied” |
| ui | 识字慢的时候会提示「识别中…」；长截图标注完点「另存为」又取消，图不会丢，可以接着标或直接拷贝 | A “Recognizing…” notice now appears when text recognition takes a while. If you cancel Save As after annotating a scrolling capture, you can keep annotating or copy it instead of losing it |
| ui | 长图标注：双击改字松手才算，按住拖开就是挪；裁剪后框外的标注不再露着；Ctrl + 滚轮以指针为中心缩放 | Annotating long screenshots: a double-click edits text only when you release without dragging, annotations outside the crop are hidden, and Ctrl + scroll zooms around the pointer |

## 6. `MAC-DIFF.md` 要加 / 要删的（行号是 `claude/win-v62` 的）

**改**：

- 145「识字接行：截图翻译不进截图页（没开「盖回截图上」）时…」→ 括号改成「（特意选了在浮窗里看、增量翻译亮着、选区跨屏）」。
- 217「长图标注的「识字并拷贝」：比识字引擎上限高的长图按空白行切段分开认」→ 整条删掉：现在照 mac 按 1280 一段切，所有识字都一样。
- 218 高度数字：保留「Segoe UI 半粗（Windows 没有 mac 的圆体）」，后面补「等宽数字、淡变同 mac」。
- 550 「一键打码途中出图等它做完（mac 提示音、不出）」→ 整句删掉：截图里的由 shot、长图标注的由这一块，都照 mac 做了。
- 552 删掉「长截图面板的存储 ▾、右键是系统菜单（面板放不下 HUD 菜单）」里「存储 ▾」那半句（换成 HUD 菜单了，在 216 宽里截断）；「看原文的眼睛没有实心的字形，用染色分」留着。
- 554 标注窗口：补「Ctrl + 滚轮以指针为中心缩放（mac 只有捏合）；从钉图打开的「另存为」取消，提示写「已标到钉图上」、继续标注后还回到那张钉图（mac 写没记进历史、另开一张）；从它打开「对照着改」、系统设置时先让到后面（mac 一直在最上面）」。

**加**（「在图上选字」那条旁边）：

- **对照原图改字**：表格从行框推，当场出来，没有「正在认表格…」；查找条是自己的一行；拼写检查关着，不另外出系统的建议；多一个 Ctrl + W 关窗；Tab 在文字里是制表符；不能把字拖进来（RichEditBox 放开拖放会连格式、图片一起收）；超过 32 列的表格后面几列不保证对齐。
- **跨屏的选区**：撤销、重做也不能用（mac 没有跨屏选区）。
- **小字识字**：Windows 自己的放大规则（平均字高不到 40 像素就放大，最多 4 倍），不照 mac 的 1400 / 2 倍那条。

## 7. 动画和交互对照表

`points/ocr.txt` 69 行都在这里（同一件事的并成一行）。「改在哪」没写目录的在 `Screenshot/`。第二轮把写「一样」「已有」的每一行又回代码里对了一遍（曲线、时长、先后、光标、键），改正的在行里写明。

### 7.1 `ScrollCanvas.swift`（长图标注的画布）

| mac 行 | 是什么 | Windows 现在 | 结果 | 改在哪 |
|---|---|---|---|---|
| 668 | 打着字按 Esc 收下文字，组字时先给输入法；Enter 换行 | `AnnotationTextBox` 同样 | 一样 | — |
| 681、685、693 | 指针动就按底下的东西换光标，离开画布回箭头 | `OnMoved` → `UpdateCursor`；离开由系统换 | 一样 | — |
| 696 | 按下的先后：空格平移 → 裁剪 → 取色 → 收下打着的字 → 手柄 → 标注 → 工具 → 取消选中 | `OnPressed` / `BeginDrag` 同一个顺序 | 一样 | — |
| 706 | 空格按着拖：握住的手，画布跟手 | 平移一样；光标是四向箭头 | **改了** | `LongAnnotateWindow.Canvas.cs` `CursorNow` |
| 739 | 双击改字、拉直弯箭头：第二下**松手时没拖开（屏幕上不到 3）**才做，拖开就是普通的拖、⌥ 不复制 | 第二下一按就做 | **改了** | `BeginDrag` / `DragTo` / `EndDrag` |
| 767、864 | 按住标注是握住的手，⌥ 拖副本是带 + 的箭头 | 四向箭头 | **改了** | `CursorNow` |
| 791 | 拖：画、挪、改大小、裁、平移；⇧ 约束、⌥ 从中心 / 复制；停在框边；拖到窗口边自动滚 | 都有；不停在框边 | **改了**（停在框边、荧光笔贴字行）；自动滚离边 32 就开始、越近越快（mac 出了可见区才滚），已有 | `DragTo` |
| 881 | 松手：太小的不留、画完自动选中、⌥ 单击不留副本、裁剪框太小退回 | 同 | 一样 | — |
| 927、931、942 | 空格、裁剪框里、标注上：张开的手 | 四向箭头 | **改了** | `CursorNow` |
| 928、930 | 取色、裁剪框外：十字 | 同 | 一样 | — |
| 936 | 裁剪框的角是十字、左右边、上下边是双向箭头 | 角是斜向箭头 | 一样（Windows 有斜向的系统光标，mac 没有公开的） | — |
| 939 | 打着字：框里工字形、框外箭头 | 同（框里由输入框自己给） | 一样 | — |
| 950 | 荧光笔是和这一笔一样高的竖条；文字工字形、没工具箭头、别的十字 | 荧光笔也是十字 | **改了**（竖条跟着字高和缩放） | `BarCursor` |
| 954 | 手柄上的光标同截图遮罩 | 共用 `SelectionOverlayWindow.HandleCursor` | 一样 | — |
| 960、984、998、1004 | 键：空格；裁着时 Esc 退、Enter 收，别的不管；工具键；Esc 一层层退（取色 → 打字 → 工具 → 选中 → 窗口）；Delete；方向键挪 1、⇧ 挪 10；别的往下传 | 同；没选中标注时方向键滚动（已有的例外） | 一样 | — |
| 1017、1026 | 撤销、重做、带 ⌘ 的工具键照截图时的键；⌘D 复制 | 同（Ctrl） | 一样 | — |

清单里没有、顺着同一个文件读到的：

| mac | 是什么 | Windows 现在 | 结果 | 改在哪 |
|---|---|---|---|---|
| `area` | 收下裁剪以后框外不画、不起笔；正调着框时照画 | 框外照画，只压暗 | **改了** | `HitAt`、`DrawBand`、`BeginDrag` |
| `AnnotateOverlay` 捏合 | 以两指中间那一点缩放 | 以画面正中 | **改了**（Ctrl + 滚轮同样） | `OnWheel`、`SetZoom` |
| 出现、收起、缩放 | 都没有动画 | 同 | 一样 | — |
| 工具栏的底块、样式托盘 | 底块滑过去，收起工具时 0.12 秒缓入缩到 0.6 淡掉；托盘从工具那儿 0.9 → 1 长出来 | 滑、长同（`MoveChip`、`GrowFrom`）；收起走弹簧；影子当场出现 | **改了**（收起用 `ShrinkChip`；影子跟着，`BarShade`） | `MoveChip`、`OnBackdropDraw` |

### 7.2 `ScrollCapture.swift`（长截图）

| mac 行 | 是什么 | Windows 现在 | 结果 | 改在哪 |
|---|---|---|---|---|
| 176、862 | Esc：第一下「再按一次放弃」2 秒，再按放弃 | 同；键盘钩子只看不吞，被截的程序也收得到 | 一样（不吞是已有的例外，PLAN-v11 M13） | — |
| 202 | 看滚轮和拖动，知道用户开始滚了 | Raw Input 认滚轮和左键按下 | 一样（已有的例外） | — |
| 654、658 | 自动滚动发的是连续的像素滚轮 | 发 `WHEEL_DELTA` 的零头，不认的程序按整格 | 一样（`ScrollPacer` 归别人，没动） | — |
| 778、781 | 边框蚂蚁线 [8, 6]，0.5 秒一轮匀速 | `RecordingFrame` 同 | 一样（rec 块 PLAN-v66 核过） | — |
| 785、788 | 光 0.25 ↔ 0.6，1.2 秒一程来回；自动滚动停在 0.4；跟丢 0.2 秒变橙 | 同上 | 一样 | — |
| 898、904、1287 | 预览跟着屏幕刷新走 | `CompositionTarget.Rendering` | 一样 | — |
| 1164、1168 | 滚轮在预览上往回看，不停自动滚动 | 同 | 一样 | — |
| 1195、1198、1200 | 双击预览回到最新 | 同 | 一样 | — |
| 1220、1222 | 跟丢：那行状态字横着抖 [0, −6, 6, −4, 4, 0]，0.35 秒 | `Motion.Shake` 同一组数、直线走 | 一样 | — |
| 1264、1267 | 纸带：新接的几行滑进来 0.2 秒 easeOut | 同 | 一样 | — |
| 1280、1283 | 接缝：24 高的一道光 0.25 → 0，0.4 秒 | 同 | 一样 | — |
| 1412、1413 | 高度数字原地淡变，snap（0.16） | 0.12 秒，数字宽窄不一会抖 | **改了**（0.16、等宽数字） | `ScrollHeightReading` |

清单里没有的：

| mac | 是什么 | Windows 现在 | 结果 | 改在哪 |
|---|---|---|---|---|
| 存储 ▾ | HUD 菜单，再点收起、按键先收 | 系统菜单 | **改了** | `ScrollPreviewPanel` |
| 存储和 ▾ 的悬停底（`dd4e9b07`） | 两半拼成一颗：一整块底，指着的那半亮、另一半淡一档，按下一起缩 | 各亮各的 | **改了**（换成共用的 `CaretPair`；样子在 shot 那份里） | 同上 |
| 速度分段 | 选中那段强调色 | 灰 | **改了** | 同上 |
| ▶ ⏸ | ▶ 按重心往右 1；开着是品牌色 | 没挪 | **改了** | 同上 |
| 面板出现、收起 | 没有动画 | 同 | 一样 | — |
| 空格 0.3 秒内第二下不算 | 防长按连发 | 热键带「不重复」 | 一样 | — |
| 位移和正在滚的方向相反 | 不接 | 照接 | **改了** | `Core/ScrollStitcher.cs` |

### 7.3 `SelectionView+PickText.swift`、`TextRow.swift`

| mac 行 | 是什么 | Windows 现在 | 结果 | 改在哪 |
|---|---|---|---|---|
| PickText 167 | 选字时：字上工字形、别处箭头 | 同 | 一样 | — |
| TextRow 116、118、131 | 荧光笔的竖条光标：和这一笔一样高，只留最近一个 | 截图遮罩归 shot（`ShotCursors.Bar`）；长图标注十字 | **改了** | `BarCursor` |

### 7.4 `TextProofView.swift`、`TextProofWindow.swift`（对照原图改字）

| mac 行 | 是什么 | Windows 现在 | 结果 | 改在哪 |
|---|---|---|---|---|
| TextProofView.swift:40、TextProofView.swift:41 | 「拷贝全部」⌘↩，悬停说快捷键 | 没有这扇窗口 | **做了**（Ctrl + Enter，提示写着） | `TextProofWindow` |
| TextProofView.swift:127、TextProofView.swift:129 | ⌘ 滚轮以指针为中心缩放，不按 ⌘ 照旧滚 | 没有 | **做了**（Ctrl + 滚轮、捏合） | `TextProofPicture` |
| TextProofView.swift:191 | 按下就算：点图上一行 → 右边选中那一行（手指按下多半要拖，点一下才算） | 没有 | **做了** | 同上 |
| TextProofWindow.swift:18、:54、:93 | 「表格」这一档：出 TSV、不标行 | 没有 | **做了** | `Core/OcrProof.cs` |

窗口出现、换档、标记换行都没有动画（mac 也没有）。

### 7.5 `TranslationCard.swift`

| mac 行 | 是什么 | Windows 现在 | 结果 | 改在哪 |
|---|---|---|---|---|
| `barButton` 小于 28 的（`dd4e9b07`） | 小图标钮的悬停底圆角 6 | 12，在 24 的钮上是个圆 | **改了** | `CardButton` |
| 179、274 | 卡片上、卡片的字上右键什么都不出 | 字上出系统的浅色菜单 | **改了** | `TranslationCard.CardText` |
| 254、255 | 字拿着焦点时：⌘C、⌘A、⇧方向键留给字，别的键还给截图页 | Esc、工具键被文字吃掉 | **改了** | `OnCardTextKeyDown` |
| 258、262 | 点进字里：先收下输着的尺寸、打着的字，再让它选 | 没收 | **改了** | `OnCardTextPressed` |

### 7.6 盖回原图（`SelectionView+Output.swift`，清单里归 shot，这块做的）

| mac | 是什么 | Windows 原来 | 结果 | 改在哪 |
|---|---|---|---|---|
| `sweep` | 扫光 1.1 秒一轮、easeInEaseOut、循环；底下先压 0.10；减弱时只压暗；都跟着选区圆角 | 匀速、直角 | **改了** | `.Translate.cs` `DrawTranslating` |
| `crossfadeImage` | 贴上译文、看原文 / 译文：交叉淡变 0.18；减弱时照淡 | 先贴的那几遍当场换 | **改了** | `CrossfadeFrom` |
| `card.grow` | 卡片：晚 0.04、0.94 → 1、偏 8、pop 回弹 0.18、淡入 0.12 | 同（`GrowFrom`）；影子原来当场出现 | 长法一样，影子**改了**（跟着一起长） | `PlaceTranslationCard`、`_cardShade` |
| `placeTranslationCard` 换内容 | 原地换、不重放，拖开过的不动，看着原文的照旧 | 重放一遍、跳回原位 | **改了** | 同上 |
| `closeTranslationCard` | 当场拿掉 | 同 | 一样 | — |
| `blockOutline` | 单独看的那一段描一圈 1.5、圆角 4、外扩 3，没有动画 | 没有 | **做了** | `DrawShownBlock` |
| `blockPress` | 没选工具时点一段；再点、Esc 收；拖开是挪；悬停是手指 | 没有 | **做了** | `BlockPress` / `EscapeShownBlock` |
| `retranslateSoon` | 停 0.4 秒重翻；按着、画着、打着字、开着菜单时等着 | 要再点一次 | **做了** | `RetranslateSoon` |
| `HUDMenu`（译成、服务、更多…） | 从钮那儿 0.94 长出来（snap）、收起当场没；换下一级在同一个锚点 | 没有这几项 | **做了**（`HudMenu` 归 shot，没动） | `ToggleCardOptions` / `ShowLanguages` |
| 取消、选区动了换回原图 | 没有动画 | 同 | 一样 | — |

### 7.7 逐帧自检的期望值（`KITTY_OVERLAY_ONLY=ocr`）

| 步 | 看什么 |
|---|---|
| 1-扫光 | 白光从左到右 1.1 秒，中间快两头慢（走到一半正好在正中）；2.4 秒里看得到两轮多，接头不顿 |
| 2-译文贴上 | 选区里从原图均匀淡到浅灰，约 0.18 秒，没有更亮、更暗的中间帧 |
| 3-卡片出现 | 晚约 0.04 秒；靠选区那条边不动，另一边从小到大、冲过头不到 2 像素，约 0.35 秒停稳；亮度 0.12 秒到位 |
| 4-换成列着字的 | **一帧**换好，没有从小变大 |
| 5-看原文、6-看译文 | 同 2，来回各一次 |
| 7-翻译菜单 | 从钮那条边 0.94 长出来，约 0.2 秒；影子在 |
| 8-菜单收起 | **一帧**没掉 |
| 9-图上选字 | 当场压暗、字的那一块亮着，没有淡入 |

### 7.8 做不到（3 处）

| 哪里 | 为什么 |
|---|---|
| 高度数字的圆体（mac `.rounded`） | Windows 没有能用的圆体数字；用 Segoe UI 半粗（`MAC-DIFF` 已有） |
| 看原文的眼睛换成实心 | Segoe Fluent Icons 没有实心的眼睛，用强调色分（`MAC-DIFF` 已有） |
| 图上选字用系统的选字层（长按出放大镜、系统的手柄、查询菜单） | 没有对应的系统控件，自己画的字框和选中底（`MAC-DIFF` 已有） |

### 7.9 新功能细节核对

| 规格（`ocr.md`） | 代码 |
|---|---|
| 1280 / 96、同时 3 段、半行和重复行、空段再切最多 3 层（不高的图也切） | `Core/OcrBands.cs`、`OcrService.RecognizeAsync` |
| 代码的 11 条样子、提示符、注释、缩进两格一档、1.6 倍补空行 | `Core/OcrCode.cs` |
| 密钥的 known / label / value、折行、私钥块、左右两块 | `Core/Redaction.cs`（单测照 `RedactionTests`） |
| 表格：同一行、列缝、至少 2 列 2 行；TSV、HTML、Markdown 的转义 | `Core/OcrTable.cs` |
| 改字窗口 900 × 560、最小 620 × 340、错开 24、每边最窄 260、底栏 44、分段最窄 280 | `TextProofWindow` |
| 标记：圆角 4、0.18 底 + 1.5 边、外扩 (4, 2)、滚到看得见 | `TextProofPicture` |
| 起始那一档看「把同一段里的换行接起来」；改过没拷的关窗记历史；字数、没认出表格的说法 | `TextProofWindow`、`OcrProof` |
| 常用语言的先后、去重、「更多…」是其余全部；服务多于一个才出 | `Core/OverlayPage.cs`、`.Translate.cs` |
| 语言只管这一次、几块屏共用；服务存 id | `ScreenshotSession.TranslateTarget`、`Settings.TranslateOverlayService` |
| 换语言不重认（选区、打码没变时） | `.Translate.cs` `_recognition` |
| 先贴几段：同时只贴一遍、全到齐不贴半截、重翻不贴半截、取消等正在贴的收尾 | `Core/OverlayPreview.cs` |
| 一批失败容忍、断网直接停、合批对不上或被拦下逐段补 | `Core/OverlayRequests.cs`、`OverlayRetry.cs` |
| 网址、邮箱、@账号：整段只有它们不送；译文少了拆开翻中间 | `Core/OverlayKeptText.cs` |
| 缩一轮：下限 10 磅、行距 0.14、到相邻段正中间、两种宽度各试两次、容器里同样 | `Core/ScreenshotOverlay.cs` |
| 小图标：按格看、三成不是底色就不算空 | 同上 `IsBlank` |
| 打码：涂成一圈底色、压着字的段进卡片、别的当障碍、底下像素不动 | `Core/ScreenshotOverlay.cs`、`OverlayPixels.cs` |
| 打码、不透明的矩形和椭圆才算盖住 | `Annotation.Cover`、`OverlayPage.Covered` |
| 卡片 280–420、标题三种、五颗钮的先后、单独一段时原文 13 号灰、间隔 8 | `.TranslationCard.cs` |
| 翻完顶上说什么（四种） | `Core/OverlayPage.cs` |

## 8. 复查（第二轮，2026-12-31）

报告是共享笔记夹的 `v62-review-ocr.md`：必修 0、该修 5、可不修 9。**改了 12 条，1 条归 shot，1 条一半改说法、一半不改。** 没有一条是看错的。

| # | 说的是什么 | 结果 |
|---|---|---|
| 1 | 剪贴板图片的识字没走新的一套 | 改了：`OcrQueue` 走 `ShotHistory.RecognizeFileAsync`，存着换行；旧文字搜的时候去掉中文之间的空格，不重识 |
| 2 | 打码 → 撤销 → 拖成跨屏 → 重做，屏上盖着、出去的图没盖 | 改了：`StepHistory` 开头挡住，两颗钮一起变淡；选区整个挪到别的屏时也不放回来 |
| 3 | 不高的图一个字没认出来时不切半 | 改了：单段也走 `RecognizeRowsAsync` |
| 4 | 长图标注正在打码时出图，干等着不说话 | 改了：拷贝、存储、识字、「完成」响一声、不出 |
| 5 | 有标注时按右键，正在翻的被停了 | **shot 改了**（说好的，它的 `0495f668`：先看有没有标注再停） |
| 6 | 分行那一档改过的字，换到「表格」变回去 | 改了：`OcrProof.Edit` 跟着改行里的词，表格重认 |
| 7 | 扫光、压暗是直角 | 改了；图上选字的压暗同样 |
| 8 | 对照改字没拿到图时一声不吭 | 改了；识字拷贝、走浮窗的翻译同样 |
| 9 | 识字慢时没有「识别中…」 | 改了：识字、认码、对照改字、截图翻译、长图标注五处 |
| 10 | 翻译失败、合成失败只在遮罩顶上说 | 改了：提示里也说；没开服务也说 |
| 11 | 图标认成单个字，被当成一段去翻、去擦 | 改了：`OcrText.DroppingIconLines` |
| 12 | 「被长词挤断」只看下一行第一个词 | 改了：看第一个带字母、数字的词 |
| 13 | 制表位只设 32 个、方案写 63；改字窗口不能拖字进去 | 前半改了方案的说法（32 列够用）；后半**不改**，原因在 §1「不跟」 |
| 14 | 改字窗口左图第一次可能没按宽放（没走通） | 防着改了：记「用户自己缩放过」，`ChangeView` 没被理会就下一拍再来；真机看 4453 |

**顺着同类再过一遍**：§7 里写「一样」「已有」的每一行都回代码里对过——长图标注的按下先后、双击、拖、松手、光标、键；长截图的预览、纸带、接缝、抖动、数字、键；盖回原图的几条复查已经逐条对过。
另外找到、一起改了的：长图标注把划词软件发的 Ctrl + C 当真；长图「另存为」取消图就没了；§7 有一行写错（抖的是那行状态字，不是整个面板）。

**检查**：静态检查（基准 `claude/win-v62`）、`--leaks` 都过；新加 4 条单测（`OcrTextGroupTests` 两条、`OcrProofTests`、`PlanV3Batch4Tests`）。**照旧没编译、没跑单测、没上机。**

### 查漏（同一天，第二轮之后）

- `v62-audit/gap-5.md` 第 3 条（没写进剪贴板照样说「已复制」）：识字拷贝、长图标注的识字、复制二维码三处是真的，改了；译文卡片的「拷贝译文」只说「拷贝失败」、不说为什么，换成同一句；截图翻译和右键「翻译图中文字」开着「复制识别出的原文」时没写进去一声不吭，补上（`TranslateHost.ShowRecognized` 改一处，两边共用）；对照改字、图上选字本来就对，改成共用的一份。截图「拷贝」、长截图本来就说。
- 长图标注的「拷贝」没写进去时，后面一句「没能拷贝 · 再试一次」把真正的原因盖掉了；存储拿不到图时什么都不说。都改了。
- 第 2 条里归这一块的：没装识字组件那句做成一份 `OcrService.SayNotInstalled()`，长图标注接上；盖回原图那条以前只在遮罩顶上说，也接上。
- **顺着看到的**：长图标注置顶、盖满整屏，从它点「对照着改」，改字窗口开在它底下，等于没反应（第一轮就有）。改成先让到后面。
- `v62-audit/miss-ocr.txt` 的 3 处（`TextProofView.swift` 127、129、191）**不是漏**：§7.4 有，行号写成了「View 127、129」，这次写全。代码又看了一遍：Ctrl + 滚轮以指针为中心缩放，不按 Ctrl 照旧滚，鼠标按下就选那一行。
- `dd4e9b07` 的长截图面板 ▾：`3de9c784` 已经换成共用的 `CaretPair`；shot 提交了的那份（`0495f668`）签名没变，合进来就是一整块悬停底、按下一起缩。mac 的面板本身照旧用深一档的底，没有要调的。

### 查漏第 4 份，和 v63、v65 留的话逐条勾（同一天）

- `gap-4.md` 第 2 条（划词软件的 Ctrl + C）：`3de9c784` 已经接了。长截图、截图历史改标注、钉图标注都是同一扇 `LongAnnotateWindow`、同一个 `OnKeyDown`，三处都挡得住。这次补一点：只从松开**左键**算（mac 同，右键、中键松开不算）。
- 第 3 条（「另存为」取消）：长截图已经接了；**钉图标注漏了**（当时和截图历史一起算成「不提示」），补上，和 mac 不一样的三处在 §2 第 11 条。截图历史打开的不提示。历史关着的长图窗口本来就不收，接着标就行。

| 谁留的 | 说什么 | 接在哪 |
|---|---|---|
| v63 第一轮 1 | 更多样式 | `LongAnnotateWindow.cs` 建 `StyleTray` 时给了 `More`，点开是 `ShowStylePanel`；拖滑杆只改样子、松手记一步在 `.Canvas.cs` 的 `ApplyStyle` |
| v63 第一轮 2 | 光标换 `ShotCursors` | `.Canvas.cs` 的 `CursorNow`、`BarCursor` |
| v63 第一轮 2 | 影子换 `BarShade` | 样式托盘 `_trayShade`、菜单 `menu.Shade`，都在 `OnBackdropDraw` 画；译文卡片是 `_cardShade`。栏一开窗就在、不长出来，影子照旧直接画 |
| v63 第一轮 3 | 代发的 Ctrl + C | `LongAnnotateWindow.OnKeyDown` 开头 |
| v63 第一轮 4 | 「另存为」取消 | `LongAnnotateWindow.Save` → `OfferAfterCancelAsync` → `ScreenshotSession.SaveAsCancelledAsync` |
| v63 第一轮 5 | 「自动」的提示加「和密钥」 | `StyleTray.cs` 那一颗，截图遮罩和长图标注共用 |
| v63 第一轮 6 | 点一段看原文 | `SelectionOverlayWindow.cs` 里 `_blockPress = BlockPress`（函数在 `.Translate.cs`）；手形光标、点下去看这一段都问它 |
| v63 第二轮 1 | 收起工具 0.12 秒 | **这次接的**：`LongAnnotateWindow.MoveChip` 用 `SelectionOverlayWindow.ShrinkChip` |
| v63 第二轮 2 | 长截图面板的存储 ▾ | `ScrollPreviewPanel.cs` 用 `CaretPair` |
| v63 第二轮 3 | 译文卡片小钮圆角 6 | `SelectionOverlayWindow.TranslationCard.cs` |
| v63 第二轮 4 | `TranslateOverlayShot` | 删了，搜不到了 |
| v65 1 | 从钉图开的「完成」不说「已存回截图历史」 | `LongAnnotateWindow.FinishToHistory`（钉图换好后自己念「已标到钉图上」）；那颗钮的提示也分开写了 |
| v65 2 | 钉图上的打码还能挪、能删 | `LongAnnotateWindow.WriteBack`：钉图来的不烧进原图，打码跟着标注一起交过去 |

十二条都接上了（光标和影子原来是一条）。静态检查、`--leaks` 过了；和 shot、pin、trans 检出里眼下的样子试合都不冲突。照旧没编译、没上机。
