# Kitty Tools Windows 版：第五十版方案（PLAN-v47「shot」块：框选、标注、图上选字、钉图、角落缩略图、晾衣绳、截图历史）

2026-12-23。PLAN-v47 §2 的 shot 一块：mac 0.12.0 更新日志第 12、19、20、45、46、49、85、90（截图历史那一处）、96 条，0.11.0 补进去的第 25、26、40、41 条，
MAC-DIFF 里遮罩的三条旧账，再把遮罩、工具栏、钉图、角落缩略图、晾衣绳、截图历史、长图标注窗口对着 mac `f50c5fbe` 整个过一遍。

**状态：在 Mac 上写的，一行没编译、没跑单测、没上机。** 分支 `claude/win-v47-shot`（从 `claude/win-v47` 的 `d20f762e` 切），交接 R265–R272，手测 3590–3649。
规格 `reference/mac-0.12/b-screenshot.md`（B1–B11，先写的规格后写的代码）。
`REVIEW.md`、`HANDTEST.md`、`MAC-DIFF.md`、`STATUS.md`、`AGENTS.md`、`changelog.json`、`Directory.Build.props` 没碰。

- 对照的 mac：钉图 `d33f60f4` `2d657f50` `d6fe3f7b` `0ff23d5a` `c4345255` `d3bd197f`，晾衣绳 `cf6fd34f` `d1f37877` `ff653d44` `4e945a77` `fc2d046f` `fde69e4d`，拖开 `b40d8215` `d15b4933`，
  选字 `ceee2ff9` `a39c6872`，`80a58550` `02e7fa01` `ea7f5e59` `57c22b2d` `def3eec1` `91eb61b7`；样子以 `f50c5fbe` 为准。路径相对 `windows/`，App 工程省掉 `KittyTools/`，`Screenshot/` 里的只写文件名。
- 设置同步表：**Shared +3**（`screenshotPicksText`、`clotheslineReveal`、`clotheslineRevealDelay`，`SettingsSyncTests` 137 → 140），**C 组 +0**。
  没有要迁移的（`Settings.Version`、`Schema.Steps` 不动）。没用临时热键号（940–944 空着）。`NativeMethods.txt` 没加东西。
- 只留在本机的两个键：`ClotheslineHintShown`（介绍过晾衣绳没有）、`ShotHistoryWindowBounds`（截图历史窗口的位置和大小），不导出、不同步。

- 新文件：`KittyTools.Core/TextPicker.cs`、`KittyTools.Core/L10n/L10nTable.Shot.cs`、`KittyTools.Tests/TextPickerTests.cs`；
  `SelectionOverlayWindow.Frame.cs`（遮罩的画面）、`.Drag.cs`（三样能拖）、`.Menu.cs`（HUD 菜单什么时候开收）、`.PickText.cs`（图上选字）、`HudMenu.cs`、`StyleTray.cs`、`AnnotationTextBox.cs`、
  `LongAnnotateWindow.Canvas.cs`；`App/Settings.Shot.cs`、`App/UiSnapshotProbe.Shot.cs`、`Settings/SettingsWindow.Shot.cs`。
  删了 `ShotFlash.cs`（「都不要」不再闪白）。

## 1. 逐条对照

| mac | 提交 | Windows 原来 | 怎么做 | R | 规模 |
|---|---|---|---|---|---|
| 识字能切成「在图上选字」，识字、翻译旁各一颗 ▾，设置里也能选（更新日志 12） | `ceee2ff9` `a39c6872` | 识字只有整段拷走；翻译按设置，工具栏上换不了 | **照做**：`SelectionOverlayWindow.PickText.cs`；选哪一段抽成 Core `TextPicker`，钉图共用 | R266 | 大 |
| 打码第三种「涂黑」（19） | `80a58550` | 模糊、像素两种 | **照做**：`Core/MosaicBurn.cs`（`Cover` / `BlackOut`）、`Annotation.cs` | R267 | 小 |
| 矩形、椭圆第三档「不透明」（20） | `02e7fa01` | 空心、实心两档 | **照做** | R267 | 小 |
| 晾衣绳从哪里叫出来四档、停多久三档（45） | `ff653d44` `4e945a77` | 屏幕最上沿整条、固定停 0.3 秒，划过去也会出来 | **照做**：没有刘海、菜单栏，按「没有刘海的屏」分左右半边，见 §2 第 1 条 | R270 | 中 |
| 绳上转 GIF、压缩、修剪出来的也挂上（46） | `fc2d046f` | 只进历史 | **照做** | R270 | 小 |
| 截图、录屏拍得到自己的提示和胶囊（49），菜单、工具提示开着时也截得进（85） | `57c22b2d` `def3eec1` | 冻结那一下先收提示，活动一律不进截屏 | **照做**：`Shell/Notice.cs`、`Shell/NoticeActivities.cs`、`WindowList.cs`；菜单、工具提示在 Windows 上本来就在画面里 | R272 | 中 |
| 截图历史空着时的猫（90） | `19290123` `b3b53927` | 一行字 | **照做**（PLAN-v47 §4 的 `EmptyState.WithCat`） | R271 | 小 |
| 角落叠满时介绍一次晾衣绳（96） | `91eb61b7` | 没有 | **照做**：`ScreenshotCard.SuggestClothesline` | R270 | 小 |
| 钉图上放大、缩小两颗钮（0.11.0 25），停上去就能捏、不漂（41） | `d33f60f4` `d6fe3f7b` `0ff23d5a` `c4345255` | 钮已有；连点会抖、会消失，连续缩放会漂 | **改**：`PinWindow.cs`、`Core/PinFrame.cs`（从没取整的框接着算）；捏合 Windows 上没有 mac 那个毛病 | R269 | 中 |
| 尺寸、译文卡片、录制条能拖开（26），尺寸贴着选区左边（40） | `b40d8215` `d15b4933` | 只有工具栏能拖；尺寸会跑到右边中间 | **照做**：`SelectionOverlayWindow.Drag.cs`、`Core/SelectionChrome.cs` | R268 | 中 |
| 只冻结鼠标所在的屏幕（R248） | `ea7f5e59` | 已经写了 | 核过，和 `ea7f5e59` 一样，没有要改的 | — | — |
| 晾衣绳 ✕ 左边的图钉 | `cf6fd34f` `d1f37877` | 已有；固定以后钮不先收，滑过来的那张不出钮 | **改** | R270 | 小 |
| 遮罩三条旧账：保持原色、放大镜、样式托盘摆哪 | `f50c5fbe` | 各差一点 | **照做**（`SelectionOverlayWindow.Frame.cs`、`SelectionChrome.TrayLane`） | R265 | 中 |
| 提示带缩略图 | `f50c5fbe` | 只有转 GIF、修剪的带 | **照做**：全汇到 `ScreenshotOutput`、`ShotFeedback` | R272 | 小 |
| 遮罩整个过一遍 | `f50c5fbe` | 单击就出图、没有双击；提示卡、手柄、放大镜、菜单各是各的样子 | **照 mac 重画**：单击先选中、双击直接拷贝；HUD 菜单、改键的小胶囊、样式托盘单独成一个控件 | R265 | 大 |
| 长图标注窗口过一遍 | `f50c5fbe` | 普通窗口、一行提示字；截图历史改标注有两条路 | **重写**：整块屏压暗、两段工具栏、样式托盘；不分大小都走它 | R271 | 大 |
| 角落缩略图过一遍 | `f50c5fbe` | 按图定大小、录屏录音长截图不飞、「都不要」闪白 | **照做**：按选区定大小，都飞过来 | R270 | 中 |
| 截图历史过一遍 | `f50c5fbe` | 左右两栏一直在、没有吸顶的组名 | **照做** | R271 | 中 |
| 拷贝、存储先记进截图历史；存不成改放进剪贴板 | `f50c5fbe` | 拷成、存成了才记：没存成、另存为点了取消，图就没了 | **照做**：`ScreenshotSession.StoreAsync`、`ScreenshotOutput.SaveFailedAsync` | R272 | 小 |
| 另存为先收掉盖着屏幕的窗口，再问存哪儿 | `f50c5fbe` | 框选、标注窗口的存盘框浮在压暗的屏幕上，多屏时可能开在另一块屏 | **照做**：`ScreenshotOutput.SavePngAsAsync(PixelBounds, …)`，框选、长截图、标注窗口都走它；存盘框开在截的那块屏上，关掉以后前台还给原来的程序 | R272 | 小 |
| 录不了屏时说清是哪一样，录过的区域算上次区域 | `f50c5fbe` | 都说「正在录制，先停掉再录」，正在装更新时不拦；录屏的区域不记 | **照做**：`ScreenshotSession.RecordingBlocker` | R268 | 小 |

复查时顺手修的（不在 mac 那几个提交里，都是 Windows 自己的毛病）：

- **框好选区以后按 C 会取色并结束截图，标注全丢**；吸管取色时按 C 同样。照 mac：只有放大镜露着、显示色值时才取，别的时候键吃掉、不做事（R265）。
- 打着字时点吸管，第一下取不到色；输着尺寸直接点工具栏按旧尺寸出图；打着字点字号会把字收下（R265）。
- 按下选区不拖时工具栏闪一下、边跳到光标上（R265）。
- **角落的录屏 / 录音卡悬停按 Ctrl+C、Ctrl+S 拿封面图当截图拷走、存盘**；改成 Ctrl+C 拷那个文件、不挂 Ctrl+S（R270）。
- 「窗口截图带阴影」开着、单击选中整扇窗口、就地翻译以后再出图，图上没有译文（出图时又去单独抓了一遍窗口，R265）。
- 长截图裁剪松手就把原图裁掉、撤销栈清空；改成只记一个框，能一再拉开、Esc 退回（R271）。
- 截图历史里再钉窗口截图带一圈黑边（R269）。
- 按住钉图上的 Ctrl+S 不放会存一串（R269）。

不跟：没有。做不到的几处写在 §6。

## 2. 替用户定的（mac 没有答案，或者 Windows 只能换个做法）

**晾衣绳**

1. **没有刘海、菜单栏，屏幕最上沿怎么分**：照 mac「没有刘海的屏」——左半边是屏幕左边到正中，右半边是正中到右边；触发的那一条是最上沿 2 个物理像素（mac 整条菜单栏高）。默认左半边：最大化窗口的关闭按钮在右上角，右半边容易误触。
   顶部胶囊（提示、活动）占着的那一段归胶囊。
2. **「停」= 6 DIP 以内**（按那块屏的缩放换成像素），按过鼠标用轮询 `GetAsyncKeyState` 看：不为它另装鼠标钩子。菜单开着看前台线程的菜单标志（`GetGUIThreadInfo`）。
3. **「自己选过放哪」怎么认**：mac 看「存过这个偏好没有」，Windows 的设置文件每个键都存、分不出来；在设置里点过「截完图放哪」就记成介绍过（`ClotheslineHintShown`），开着同步的另看「存过的键」（`SyncStoredKeys`）。
   这一版之前就自己选过「角落的缩略图」又没开同步的人，会被介绍一次。
4. 介绍的那条提示用信息图标：Segoe Fluent 里没有晾衣绳的符号。

**钉图**

5. **停上去临时接键盘留着**：mac 0.12.0 撤了（对捏合没用、偶尔吞一个键）；Windows 是临时挂热键、不认的键不吞，任务单也要「停上去就能捏合和按键」。
6. **调过透明度的钉图是分层窗口**（`WS_EX_LAYERED`，用到才加）：原来只把图调淡，底下是黑的。这一样没在真机上试过，退路写在 R269。
7. 剪贴板内容、剪贴板历史、资源管理器右键、没地方可回的截图都钉在鼠标那块屏正中（同 mac，原来跟着光标）；裁过的再钉也在正中。关掉只淡出（mac 另缩到 0.92：窗口缩不了）。
8. 选字：单击不再选中一个字、双击选一个词（系统断词 `WordsSegmenter`），Alt + 方向键也不挪钉图。
9. 「关闭全部钉图」说一声关了几张；关掉「截图」功能时钉图、延时截图、截图历史窗口、标注窗口一起收。

**角落缩略图、录完以后**

10. **录屏、录音、长截图也照 mac 飞过来**：用户 2026-12-15 定的 PLAN-v42 Q1「照 mac 飞过去」推到这几样；PLAN-v43 记的「录屏停下不飞」跟着作废。
11. **「都不要」从右下角闪白改成卡片飞过来、停 0.9 秒滑走**（同 mac），停着时点不到它。
12. 录完飞过去了不再另出「已保存录屏 / 录音」提示：结果在角标上，悬停能打开文件夹；录制中断、麦克风断开的照出。
13. 录屏的封面改成**最后一帧**（原来第 0.5 秒；历史、提示的小图跟着变，以前录的不重做）；录音的波形图、录屏录音的来源程序进截图历史。
14. 小截图的卡片不再放大、也没有下限（同 mac）；晾衣绳上没有图的卡不画种类图标，没有封面的录制卡不写文件名。
15. 刚截完有卡片在角标上说结果时，不再出「已复制截图」提示；从历史、标注窗口改完不再出角落卡；历史窗口里转 GIF / 压缩 / 修剪只进历史（都同 mac）。

**图上选字**

16. 没有系统的选字层，字自己标：选区里没字的地方压 0.35，有字的一行一块圆角亮块，选中的垫强调色。认字用系统识字（同一键打码），拖选按词。
17. 跨屏的选区照旧整段拷走（字标不到一块遮罩上）；没装识字组件时识字不带 ▾（同「认不了实况文本的 Mac 没有」）。
18. 顶部那句提示停 1.5 秒，和别的临时提示一样。

**遮罩**

19. 悬停的洞从一扇窗口直接跳到另一扇（用户 0.1.0 定的，不滑）；手柄从 0、放大镜从 0.7 弹出照 mac。
20. 单击桌面选整块屏；**快速模式（框完就出图）不悬停、也不单击认窗口**，和原来一样。
21. 影子是八层叠出来的近似，不起效果链（光标一动整屏重画），也不跟着栏淡入淡出（0.1 秒的事）。
22. 触控板滚动攒够一格才换一档；滚轮换层只报大小，最大那层报「窗口」。
23. 坐标写这块屏里的像素；色值卡只在截图时有（都同 mac）。
24. 误拖打断了**别的屏上**正在翻的那次，不接着翻。
25. 一键打码途中出图是等它做完（mac 是提示音、不出）：号码不会跟着图出去，也不用再按一次。
26. 改快捷键的小胶囊躲开样式托盘；开着 HUD 菜单时按任何非修饰键、在图上按右键都先收菜单；等新键时任何一下鼠标按下都停。
27. 存储钮、菜单写资源管理器里的文件夹名（网络盘上的不去问系统，写路径最后一段）。长截图的提示第二行多写「Shift 向上 · 自动滚」（Windows 多的两样）。
28. 拖动的光标是四向箭头：Windows 没有张开的手、握拳。
29. 工具栏、样式托盘、尺寸胶囊空白处按右键和在图上按一样（回到待选）；翻译钮也能右键改键。
30. Ctrl+= / Ctrl+− 对所有标注都换一档（mac 只管文字）；输着尺寸、打着字时照旧归它们。
31. 裁剪的提示停 4 秒（mac 的遮罩没有裁剪；工具栏那颗「裁剪」留着，PLAN-v42 Q3）。
32. 录屏短边不到 64 DIP 不开始（同 mac）。悬停、单击认窗口时不认点穿的、不进截图的窗口和桌面本身。

**标注窗口（长截图「标注」、截图历史「改标注」）**

33. **很长的图按宽适配**：mac 按高缩成 240 宽的细条，字看不清。Windows 让框按宽占满、上下滚。**这一条要用户看一眼定**（交回主会话时单列）。
34. 自动打码识整张（mac 只识看得见的那一段）：滚下去再点一遍容易漏。
35. 没选中标注时方向键滚动（mac 只响一声）；Ctrl + 滚轮按滚的量连续缩放；裁着时 Tab 放过。
36. 底是打开前冻的那一帧屏幕、压暗：不用透明窗口（透明的 WinUI 窗口在用户机器上是白的）。
37. 画了又撤掉的不算改过，Esc 一下就关；放弃时第一下只有提示音和读屏（同 mac）。

**截图历史**

38. 钉图的单键是 **P**（mac 是 T，同截图时的钉图键；Windows 截图时就是 P）。
39. 吸顶的组名底是页面的底色、比 mac 高一点；窗口第一次开在鼠标那块屏正中 960 × 620，之后记住。
40. 搜索框里按 Esc 先清字、再按回到网格。

**截取上次区域**

41. **照旧不出遮罩、按一下直接拷走飞到角落**（PLAN-v3 §7 定的，之后几版都照它）。mac 是打开遮罩、一开始就选中上次那块，能再挪、能标，按 Enter 才拷；这处不一样 `MAC-DIFF.md` 一直没记。
    这次没改。**这一条要用户定**（交回主会话时单列）；要照 mac 的话：`ScreenshotSession.Start` 加一个「先选上次区域」，遮罩出来就调现成的 `SelectLastRegion()`，删 `StartLast` 那一支；
    「只冻结鼠标所在的屏幕」开着时冻上次区域所在的那块屏。

**存不成、点了取消的时候**

42. 没有写权限只给「更改保存位置」：mac 另有「打开系统设置」（去「文件和文件夹」授权），Windows 没有按文件夹给的授权。剪贴板也放不进去才说「没能保存」（mac 照说已复制）。
43. 标注窗口的「另存为」：截图历史关着、没有可以回写的那一条时，照旧开着窗口问，点了取消还能接着标。mac 一律先收掉，历史关着时点取消，标注就没了。

## 3. 交接（Windows 那边编译后先核对的）

- **R265 遮罩的画面、菜单、按键**（`SelectionOverlayWindow.cs`、`.Frame.cs`、`.Chrome.cs`、`.Menu.cs`、`.ShotKeys.cs`、`.Style.cs`、`HudMenu.cs`、`StyleTray.cs`、`AnnotationTextBox.cs`、`Core/SelectionChrome.cs`、`RegionMath.cs`、`ElementLayers.cs`）。先核：
  1. 编译。最容易出错的几处：`CanvasTypography.AddFeature(…, 1u)`、`InputSystemCursor` 的形状、`StyleTray` / `HudMenu` 继承 `Grid`（要 `partial`）、`AddHandler` 传的委托。
  2. 单击选中 → 双击间隔里工具栏正好长在鼠标底下，第二下要归遮罩（直接拷贝），不能点到栏上（`AwaitsSecondClick`）。
  3. 只在动的那一小段连着重画（`Animate`），停了以后 GPU、CPU 要回到零；框好以后指针在选区里挪，不整屏重画（issue #80）。
  4. HUD 菜单开着时：点图上只收菜单，点别的钮先收再做，Esc 只收菜单；打着字时开字号菜单，输入框的光标不丢。
  5. 样式托盘、放大镜、提示卡、手柄的影子在 100% / 150% / 200% 各看一眼（八层叠的近似）。
  6. 右键一颗钮改快捷键：那颗钮里的底在呼吸（`ColorAnimation` 动的是模板里的三把画刷），停了以后颜色要回到原样。
- **R266 图上选字**（`SelectionOverlayWindow.PickText.cs`、`Core/TextPicker.cs`、`OcrService.RecognizeAsync(joined: false)`、`Settings/SettingsWindow.Shot.cs`）。先核：
  认出来的词框和图上的字对得上（缩放 100% / 150% / 200% 各一次；认字用的是出图那一张的像素，超过系统上限时缩小过再换算回来）；双击中文选的是一个词；没装识字组件的机器上识字没有 ▾；`TextPickerTests` 5 条。
- **R267 涂黑、不透明**（`Core/MosaicBurn.cs`、`Core/AnnotationGeometry.cs`、`Annotation.cs`、`SelectionOverlayWindow.Redact.cs`）。先核：涂黑导出的 PNG 里那一块逐像素是 (0, 0, 0, 255)、框外一个不动；截图历史里再改标注时那一块还是黑的、挪不开；
  0.6.0 打开这一版存的「不透明」画成空心、不报错。
- **R268 拖开**（`SelectionOverlayWindow.Drag.cs`、`Core/SelectionChrome.cs`、`Recording/RecordingHud.cs`）。先核：尺寸胶囊按下不拖、松手才算点数字（按下时别先进编辑）；拖过录制条再开录，控制条的右边线、底边对着录制条的；拖开的位置在选区一重新框时作废；
  录着音、倒数着各按一次 R，说的是「正在录音」「已经在录屏」，截图还在。
- **R269 钉图**（`PinWindow.cs`、`Core/PinFrame.cs`、`Shell/KeyActivity.cs`）。先核：
  1. **整窗透明**：调到 50% 是不是真的透出底下的窗口；窗口没变白、没消失；关掉时淡出不闪。不行就把 `SetWindowAlpha` 退回只写 `_image.Opacity`，`FadeOut` 改成直接 `Close()`。
  2. 调淡的钉图进不进截图：截图用的 `BitBlt` 没带 `CAPTUREBLT`。不进的话在 `ScreenCapture` 那一处补上这个标志（自检的 WGC 拍不到整窗透明度，只能手测）。
  3. 连点「放大」十下：右上角钉住不动、四颗钮不抖不消失；窗口框和里面的内容是同一帧到的（`ExactFrame` / `SettleLayout`）。
  4. 右键只弹一份菜单（`RightTapped` 和 `ContextRequested` 都挂了），键盘的菜单键也弹得出来。
  5. 截图历史、角落卡、晾衣绳再钉一张窗口截图：没有黑边，大小和原来的窗口一样。
- **R270 晾衣绳、角落卡、录完以后**（`Clothesline.cs`、`ClotheslineCard.cs`、`ScreenshotCard.cs`、`ShotToss.cs`、`ShotFeedback.cs`、`Recording/RecordingHost.cs`、`AudioHost.cs`、`GifService.cs`、`CompressionService.cs`、`TrimService.cs`、`Core/ClotheslineLayout.cs`、`ShelfCardRules.cs`）。先核：
  1. 屏幕最上沿停 0.3 秒绳子下来；沿着上沿划过去、点最大化窗口的关闭按钮、拖窗口贴靠、菜单开着，都不下来。
  2. 很小、很窄的角落卡站不站得住（DWM 的小窗有最小宽，靠 `NoteDeckTiny.Allow` 放开）。
  3. 录屏最后一帧取不取得到（`GetThumbnailAsync` 在结尾前 0.1 秒；取不到再放宽成最近的关键帧，还不行就是没有封面的卡）。
  4. 录完整屏飞第一帧卡不卡；长截图只露开头那一屏；录音从控制条那里飞；「都不要」停 0.9 秒滑走，停着时点它没反应、点得到后面的窗口。
  5. 录屏、录音飞上晾衣绳：绳子没被「录屏时收起」挡着（`_layerOff` 在 `RecordingHost.Changed` 时先更新，`Saved` 在它之后）。
- **R271 标注窗口、截图历史**（`LongAnnotateWindow.cs`、`.Canvas.cs`、`ShotHistoryWindow.cs`、`ShotHistory.cs`、`ScreenshotSession.StartEditing`、`Core/ImageCrop.cs`、`ZoomSteps.cs`、`ShotHistoryRules.cs`）。**整个重写过，真机先从这里看**：
  1. 盖住整块屏、连任务栏；几块屏缩放不同时开在鼠标那块上，大小对；先隐身、画好第一帧再显形，不闪白。
  2. 打开时先点一下「裁剪」再 Esc、画一样再撤销、打码以后「完成」：改完回写的是同一条，缩略图跟着换。
  3. 裁过、打过码的截图从历史再改：看到的是裁过的，打码的那块不能揭开。
  4. 三种导出（拷贝、存储、钉图）在很长的图（2 万行以上）上不报错；一键打码没做完时出图会等它。
  5. 历史窗口：滚动时组名吸顶、不盖住选中的那张；方向键挪到的滚进视野；删掉一张以后焦点还在网格。
- **R272 拍得到自己、提示带小图**（`Shell/Notice.cs`、`Shell/NoticeActivities.cs`、`WindowList.cs`、`ScreenCapture.cs`、`ScreenshotOutput.cs`、`ShotFeedback.cs`）。先核：提示开着时截图、录屏里有它；「截图、录屏时藏起来」开着时没有、别的程序共享屏幕也没有（`SetWindowDisplayAffinity`）；
  长截图期间换成不进画面、完了换回来；悬停认窗口时不落到角落卡、晾衣绳的卡、录制条、桌面上；
  快速保存的文件夹换成写不进去的（`C:\Windows`）、换成拔掉的盘各存一次：图在剪贴板里，截图历史里也有；
  在副屏上框选、长截图、标注窗口各点一次「另存为」：自己的窗口先收掉，存盘框开在副屏上、在最前面，关掉以后键盘回到原来那个程序（归看不见的 `HiddenWindow` 所有，开之前把它挪过去）。

### 主会话转来的七条（2026-12-23，都做了）

录屏那块复查里落在这边方法里的六条：录制条右边不另加 2 的边距；录过的区域记成「上次区域」；确认选区那一刻再查一次录不录得了；按 R 时「已经在录屏」「正在录音」分开说，倒数也算在录；录制条的开关只有点的那颗淡着换图（以上 `22a7f0c1`）；开录时收掉压在选区上的角落卡（`5b6c602c`，长截图用同一个 `ScreenshotCard.DismissCovering`）。
另存为先收再问：框选在 `22a7f0c1` 里就先收了；`292ec618` 把标注窗口也改成先收，存盘框开在截的那块屏上。复查笔记里「存好再记历史、取消就是不存」没照做：mac 是先记历史，取消了也还在。

### 自检

`--ui-snapshots` 新出：`shot-tray-opaque`、`shot-tray-blackout`、`shot-menu-recognize`、`shot-menu-translate`、`shot-dragged`、`shot-pick-text`、`shot-idle`、`shot-card-small`、`shot-card-long`，只在自检档出的 `shot-card-audio`、`shot-card-audio-plain`、
`settings-shot-clothesline`、`settings-shot-clothesline-advanced`、`shot-history-empty`；`--long-annotate-probe` 看标注窗口。去掉了 `shot-flash`。编译过了先跑它们，再上机。

新写、换掉的单测 24 条（`SelectionChromeTests` 6、`TextPickerTests` 5、`ClotheslineTests` 3、`PinFrameTests` 3、`ScreenshotCoreTests` 2、`PlanV11Batch7Tests` 2，`MosaicBurnTests`、`ElementLayersTests`、`ShelfCardRulesTests` 各 1，期望值照 mac，换成左上原点；没有 .NET，几条用 Python 照同一个公式重算过，别的手算核过）。

### 合并时要对的

2026-12-23 拿这份代码和各块当时的头逐个试并过（`git merge-tree`，没真并，自动合上的行也看过）：camera `5c01c3fe`、calm `3d5702e4`、upload `9d50f3d4`、log `266a27cd`、settings `f1305520`、clip `a2883beb`、launch `d0139db5`、island `d2b62adf`、input `007224cf`、windows `45d1cfe1`；
和底子 `claude/win-v47` 没有冲突。`L10nTable.cs` 登记分表的那一行、`SettingsSyncTests.cs` 的条数块块都撞：行都留，条数按合完的数写（这一块占 Shared 3）。

- **文本合得上、编不过的一处**：`Shell/Glyphs.cs` 和 clip 都加了 `Filter = "\uE71C"`，删一个。
- **camera（PLAN-v52）**：
  - `RecordingHud.cs` 两处都取它的：`Anchor` 两边是同一个元组，接在哪的先后它那份全有。
  - `ScreenshotSession.cs`：`SwitchToRecording`、`BeginRecordingSelection` 取我的。它多出来的「从截图历史打开的不能录屏」「正在录制，先停掉再录」两段不要（历史改标注不再进遮罩；挡录屏的话汇在 `RecordingBlocker()`，按 R、开始录制都问它）；
    `_handsCameraOver = true;` 放在 `RecordingHud.Anchor = …` 和 `Finish()` 之间（挡下的那一支不放，小窗跟着 `Finish()` 收）。
  - `RecordingHost.cs`：`Saved` 取我的，末尾换成它的 `RecordingAccess.OpenPendingPage()`；它新加的 `NotSaved` 留。它的 `Toggle` / `RefusesAudio` 里也有「正在录音」「正在更新」的判断，字一样，可以并成一处。`_region` 两边一字不差，自动成一份。
  - `SelectionOverlayWindow.cs` 只撞 `BuildRecordBar` 上面的注释：取我的、补一句摄像头；它那颗 `Toggle(…)` 直接能用。遮罩上它的 `IsDrawing`（`.Camera.cs`）和我的 `IsFraming` 是同一句，合完可以留一个。
  - 录制条拖到的位置存在 `_toolbarOrigin`，它的 `RecordBarFrame()`、`RecordBarDragged` 照读，不用改。R288 说的录制卡小标记、矮卡门槛、「关」的字色已经改了。
- **calm（PLAN-v54）**：
  - `PinWindow.cs` 右键「透明度」那行留我的 `at`、去掉 `T("Alt+滚轮")`；`ScreenshotCard.cs` 解码的宽高留我的 `_cardWidth`、`_cardHeight`。
  - `SelectionOverlayWindow.Chrome.cs`：文件头取我的、删掉「Windows 版全 App 不做从小放大」那句；`OnToolbarTimer` 留我的 `open` 那几行和末尾的 `_canvas.Invalidate()`，两行动画换成它的 `GrowToolbar(); GrowTray();`。
  - 选区手柄、放大镜我已经照 mac 做了，它交接里那两行不用做。合完以后，录制条开关换图可以换成它的 `Motion.SwapGlyph`，`HudMenu.Show`、标注窗口的栏和托盘可以换成 `Motion.Grow`（代码里有 `ponytail:` 注释）。
  - 另存为的文件框只在 `ScreenshotOutput.SavePngAsAsync(AppWindow, …)` 那一个里接它的 `HiddenWindow.PickerOwner(appWindow.Id)` + `AfterPicker(appWindow.Id)`（钉图、截图历史、历史关着时的标注窗口）。
    传 `PixelBounds` 的那个自己挪主人、自己还前台，**别再过 `AfterPicker`**：它会把前台还给那扇看不见的窗口。
  - 工具栏、样式托盘收起时的淡出（0.10 秒）、标注窗口的入场动效，用的方法在它那边，主会话合并后挂，这一块没做。
- **upload（PLAN-v51）**：
  - `ScreenshotSession.cs` 六处都取我的，再补五行 `ShotUploader.Auto(…)`，**都放在成了以后**：框选、长截图拷成之后，上次区域两处的 `if (… is { } copied)` 里面，`StoreAsync` 里 `MarkSaved` 之后。
    别放在拷之前：它拿开始那一刻的剪贴板号判断有没有被别处写过，放早了链接写不进剪贴板。比例用 `screen.Scale`（`OutputScale` 没有了）。
  - `ScrollPreviewPanel.cs` 两处存储的字，两样都要：文字用我的 `ScreenshotOutput.SaveTitle`（写的是文件夹的显示名），键用它的——提示写成 `L10n.Id("shot.keyTip", "{0}（{1}）", ScreenshotOutput.SaveTitle, "Ctrl+S")`，菜单项带 `KeyboardAcceleratorTextOverride = "Ctrl+S"`；`folder` 那个变量删掉。
  - 标注窗口的自动上传（存储、另存为两条路都走得到），和角落卡、晾衣绳、历史、钉图的菜单项，自动合上就是对的。
- **log（PLAN-v58）**：
  - `AudioHost.cs`、`RecordingHost.cs` 的日志行取它的（带时长、为什么停、大小；这边的两行已经不写文件名）；它那边旧的 `RecordFileAsync`、`ShowFile` / `ShowCardAsync` 不要（换成了 `LandAsync`）。
  - `SelectionOverlayWindow.cs` 松手那处两句都留：`_session.LogSelected(); AnnounceSelection();`。`ScreenshotSession.FinishWithText`（图上选完字拷走）补一句 `Outcome = "ocr";`。
  - `App/ShellLog.cs` 的 `Local` 加 `ClotheslineHintShown`、`ShotHistoryWindowBounds`。没起新的日志前缀。
  - `AutoUpdater.IsBusy` 的意思由它改准（后台悄悄下着的不算）：没合之前单独编这一块，后台下载着时按 R 也会说「正在更新」，不是错。
- **launch（PLAN-v49）**：`SelectionOverlayWindow.Translate.cs` 取我的，那句调用末尾补 `prefersPanel: TranslateCoordinator.PrefersPanel`。译文卡片上的「在浮窗里看」自动合上，卡片能拖以后不用另外处理（按在钮上不算拖，`IsBlank`）。
- **island（PLAN-v57）**：`NoticeActivities.cs` 留我的 `RefreshCapture();`，接它的 `if (!shown) { Reveal(); }`；`SetWindowDisplayAffinity(…, ActivityAffinity)` 那行不要，`ActivityAffinity`、`HideForCapture` 没有了，进不进画面都归 `RefreshCapture`。
- **settings（PLAN-v53）**：`SettingsIndex.cs`、`SettingsWindow.cs`、`UiSnapshotProbe.cs` 照它 §3「并的时候」取。另有一句文案归它改：设置 › 截图「框选时显示操作提示」的说明换成 mac 那句「拖动框选、单击选中、双击直接拷贝这些，3 秒后自己淡出。」（现在写的是旧的「单击窗口截整窗」）。
- **windows（PLAN-v55）**：`L10nTests.cs` 的 `WholeFiles`、`SettingsWindow.Find.cs` 两边的行都留。**input（PLAN-v56）** 只有开头说的那两样。
- 碰到的别处的文件：`Clipboard/ClipboardPanel.xaml.cs`（钉图那几行）、`ExplorerMenu/ExplorerMenuHost.cs`（`PinCentered` 挪进 `PinHost`）、`Launcher/LauncherActions.cs`、`Shell/HomePanel.cs`、`Shell/TrayMenu.cs`（「关闭全部钉图」换成 `PinHost.CloseAllByUser`）、`Shell/ShellRuntime.cs`（关掉截图时一起收）、
  `Shell/Motion.cs`（`PressScale` 多两个带默认值的参数，camera 那边是逐字一样的改动）、`Settings/ShortcutsSheet.cs`（截图的几组）、`StatusScreen/StatusScreenPanel.cs`（一句注释）、`App/MemoryProbe.cs`（钉图淡完再量，等 0.3 秒）、`App/UiSnapshotProbe.cs`（插了几处调用）、`KittyTools.Tests/L10nTests.cs`（白名单一行）。
- `Theme.Shot.Dim`、`LabelBackground`、`Outline`、`SelectedFill` 没人用了，留给收尾一起清。

## 4. 手测（3590–3649，写法照 `HANDTEST.md`）

**遮罩**

3590. 按截图键 → 整块屏淡淡压暗，顶上浮起一条深色胶囊「拖动框选 · 单击选中 · 滚轮 换大小 · Tab 只认窗口 · 双击直接拷贝 · Esc 取消」，3 秒后自己淡出。指着一扇窗口 → 它亮出来、别处更暗、蓝边里淡淡一层强调色；从一扇挪到另一扇是直接跳过去，不滑。
3591. 单击一扇窗口 → **不出图**，先框住它：八个白手柄从左上角顺时针依次弹出来，尺寸、工具栏接着出来，改一改再拷贝。
3592. 双击一扇窗口 → 直接拷走、遮罩收起；第二下正好落在刚长出来的工具栏上也算，不会点到栏上的钮。单击桌面 → 选中整块屏。
3593. 按下去手抖了两三个像素再松 → 选中的还是按下那一刻指着的那扇，不会框出一个小点。
3594. 框好以后指着一条边、一个角 → 那条边变粗、手柄放大一点；很小的选区（约 40 × 40）中间还能按住平移，边上也拉得动。选区贴着屏幕四边时框、手柄都整个看得见。
3595. 放大镜：没框好、拖框、拖手柄时有；调整好了、平移、画标注、指针在工具栏上时没有。靠到屏幕右边、下边 → 滑到光标另一侧。色值卡上的坐标从这块屏的左上角数起（副屏也从 0 起）。
3596. 设置 › 截图 › 高级 打开「框选时保持屏幕原色」→ 待选、框好都不压暗，指着的窗口只描边；放大镜正中那一格的颜色没被染。
3597. 框好、画一个箭头，按 C → 什么都不发生，标注还在。没框好、放大镜露着时按 C → 拷走色值，提示左边是那个颜色的小方块。点托盘上的吸管再按 C → 取到的颜色给标注用，截图不结束。
3598. 工具栏：左段六个小点的把手 ｜ 十个工具 ｜ 撤销、重做；右段识字 ▾、翻译 ▾、长截图、录屏、钉图 ｜ 存储 ▾ ｜ ✕、✓。悬停提示写着键：「识字并拷贝（O）」「存储到「桌面」（S）」「拷贝（Enter）」。按下去的钮缩一点。
3599. 点存储旁的 ▾ → 深色小菜单从按钮下面放大出来，「存储到「…」」「另存为…」右边有键。开着时：点图上只收菜单，再点 ▾ 收起，点另一颗 ▾ 换成那一个，Esc 只收菜单、截图还在。选区贴着屏幕底时菜单翻到上面。点「另存为…」→ 遮罩先收起、再出存盘框（在副屏上截的就开在副屏）；点取消 → 截图历史里还有这一张，键盘回到原来那个程序。
3600. 右键「钉到屏幕」→「改「钉到屏幕」的快捷键…」→ 那颗钮里强调色的底一亮一暗，工具栏旁边一条小胶囊「按下新的键给「钉到屏幕」· Esc 取消」。按 G → 「快捷键改成了 G」；再右键 → 多一项「恢复默认」。改到已经用着的键 → 说为什么、接着等；等着时点一下鼠标 → 不改了。
3601. 样式托盘：选中的色点外面一圈强调色的环、整体大一点；换工具时托盘的内容换、宽度滑过去。选区占满屏幕、工具栏进了选区时，托盘也在选区里、离边一点。
3602. 打着字：点托盘的颜色、字号、「A+」→ 字跟着变，输入框不收；点数字出档位菜单，选一档照样接着打。Esc 的先后：菜单 → 取色 → 选字 → 打字 → 选中的标注 → 工具 → 退出；画过标注的最后要按两次。

**在图上选字**

3603. 点识字旁的 ▾ →「拷贝全部文字 / 在图上选字」，勾着前一个。选「在图上选字」→ 选区上一条光带扫过，认出来的字一行一块亮着、别处压暗，顶上「拖动选字 · Ctrl+C 拷贝 · 没选就拷全部 · Esc 退出选字」；识字钮的图标变成强调色。
3604. 拖着选几个字、跨两行 → 高亮跟着走；双击一个中文词 → 选中一个词。Ctrl+C（或 Enter、✓）→ 剪贴板里是选的那几个字，截图结束，提示「已复制」带开头几个字。什么都不选按 Enter → 拷全部。
3605. 选着字按 Esc → 先清掉选的；再按 → 退出选字，手柄回来；再按 → 退出截图。空白处按一下只清掉选的，不挪选区。
3606. 右键 → 「拷贝选中的文字 Ctrl+C / 全选 Ctrl+A / 退出选字 Esc」。选字时方向键、Delete、Tab 不动选区和标注；点工具、按 R 切录屏、撤销、拉动选区外面 → 都退出选字。
3607. 框一块没有字的图再选字 → 自己退出选字，提示「没有识别到文字」；框一个二维码 → 照旧拷走码的内容。
3608. 用打码涂掉一行字，再选字 → 那一行选不到。下次截图：识字钮记着「在图上选字」（悬停提示写着），设置 › 截图「识字」那一行也变成它；在设置里换回去，截图里跟着变。
3609. 翻译旁的 ▾ →「在浮窗里看 / 盖回原图」，选哪个当场照做；设置 › 翻译「截图翻译」跟着变。翻译功能关着 → 翻译和它的 ▾ 都没有；没装识字组件的系统 → 识字没有 ▾。

**涂黑、不透明**

3610. 打码 → 托盘上「模糊 / 像素 / 涂黑」，选涂黑：拖出来是纯黑块，三档强弱变灰、点不动，托盘宽度不变。拷贝出去用画图取色 → 块里全是 #000000。
3611. 选着涂黑点「自动」→ 手机号、邮箱、银行卡号、身份证号那几处都是黑块，一步撤销全收回。下次截图打码仍是涂黑。
3612. 矩形、椭圆 →「空心 / 实心 / 不透明」，不透明铺满同色、看不见底下；点中间也能选中、能挪开。
3613. 涂黑过的截图从截图历史里「改标注」→ 黑块在图里、挪不开；不透明的矩形能挪开。这一版存的不透明矩形拿回 0.6.0 打开 → 画成空心，不报错。

**拖开**

3614. 框好 → 尺寸贴着选区左边、在上面；选区顶着屏幕上边 → 到左下角下面；上下都放不下才进选区。不会再跑到右边中间。
3615. 按住尺寸拖开 → 跟着走、停在那里；挪选区、改大小它不动；重新框一个 → 回到选区旁边。不拖、点一下数字 → 照旧改宽 / 高。
3616. 按录屏键框一块，按住录制条上没钮的地方拖开 → 跟着走，双击空白处回去。拖开以后按 Enter 开录 → 控制条的右边线、底边和录制条的对齐；再录一次不拖 → 回到原来的地方。点一颗开关 → 只有它的图淡着换，别的不闪。录完按「截取上次区域」的键 → 截的是刚录的那一块。
3617. 截图里先拖开工具栏、再按 R → 录制条也在拖到的地方。录着音时按 R → 切不过去，顶上「正在录音 · 先停止这一段再录」，截图还在；画着标注按 R → 说的是「录屏不带标注，先撤销或 Esc 退出」。
3618. 盖回原图的翻译 → 译文卡片按住标题、边距拖开，双击回去；卡片里的译文字照样能选；尺寸让着卡片。

**钉图**（前台放一个别的程序，不要点钉图）

3619. 指针停到钉图上 0.3 秒 → 右上角四颗小圆钮：缩小、放大、透明度、关闭。连点「放大」八下 → 右上角一动不动，四颗钮一直在、不抖。
3620. 触控板两指捏合、Ctrl + 滚轮 → 以指针为中心缩放，经过 100% 不卡；来回捏二十次 → 大小回到原样时位置也在原处。
3621. 指针停着按 = / − / 0 / 方向键 → 有反应；在别的程序里接着打字 → 一个键都不少。
3622. 右键「透明度」调到 50%（或 Alt + 滚轮）→ **真的透出底下的窗口**，窗口没变白、没消失；调回 100% 正常。关掉 → 整扇淡出、不闪。调到 50% 时按截图键 → 看冻结的画面里有没有这张钉图，记下来（R269 第 2 条）。
3623. 剪贴板里有图，按「钉剪贴板」的键（或托盘那一项）→ 钉在鼠标那块屏正中；再来一张 → 往右下错开一点。
3624. 截图历史里挑一张窗口截图（带阴影的）、一张长截图、一张裁过的，各按 P 钉出来 → 没有黑边；长截图按当时选区的宽、顶边对齐；裁过的不变形。
3625. 键盘菜单键（Shift + F10）在钉图上 → 弹出右键那一份；右键只弹一份。按住 Ctrl+S 不放 → 只存一张。
3626. 托盘「关闭全部钉图」→ 都关了，提示关了几张。设置 › 通用 › 功能 里关掉截图 → 钉图、截图历史窗口、标注窗口一起收走。

**晾衣绳**（设置 › 截图「截完图放哪」选「挂到晾衣绳上」）

3627. 设置里下面多出「叫出晾衣绳」，默认「停在屏幕顶边左半边」；选「缩略图」时这一行没有。「高级」里「叫出晾衣绳前停多久」0.3 / 0.6 / 1 秒；选了「不用悬停」它变灰。
3628. 指针在屏幕最上沿左半边停住 → 约 0.3 秒绳子滑下来；停在右半边 → 不出来。换成右半边、任意处各试一次；「不用悬停」只有快捷键、主界面叫得出来。
3629. 沿着最上沿一直划过去 → 不出来。点最大化窗口的 ×、切浏览器标签页、把窗口拖到顶上贴靠、开着一个菜单 → 都不出来；绳子出着时在最上沿按一下鼠标 → 收起。顶部胶囊露着时停在胶囊上 → 归胶囊。
3630. 悬停一张卡 → 右上角图钉、×。点图钉 → 它自己的钮先收、滑到最前面；停下来以后指针底下的那张出钮。
3631. 绳上一段录屏右键「转成 GIF」「压缩」「修剪…」→ 做好的也挂到绳子上、亮一下；在截图历史窗口里点同样的 → 只进历史。
3632. 挂着绳子按截图、录屏键框一块、长截图、录音各一次 → 图都从选区（录音从控制条）飞上绳子；录屏的那张是最后一帧。
3633. 「截完图放哪」没动过（缩略图）、「保留截图历史」开着，连着截三张 → 提示「连着截图可以先挂起来 · 挂到晾衣绳上，截完一起拿」，点「看看」到设置里那一行。再截三张 → 不再说。

**角落缩略图、录完以后**

3634. 截一块 300 × 100 的 → 卡片从选区飞到右下角，大小按选区缩、不放大；截一个 90 × 60 的小图标 → 小卡片，放不下的钮不画，右键菜单照样全。
3635. 长截图存完 → 卡片露出开头那一屏；录音停下 → 从控制条那里飞出一张波形图；录屏停下 → 飞出最后一帧。角标 ✓ 或「文件夹」弹一下，**不另外出「已保存」提示**；悬停能打开文件夹。
3636. 「截完图放哪」选「都不要」→ 卡片照样飞到角落，停不到一秒自己滑走；停着时点它没反应，点得到后面的窗口。
3637. 录屏卡悬停按 Ctrl+C，粘到文件夹里 → 是那个视频文件；Ctrl+S 没反应。双击 → 打开视频。文件先删掉再点「拷贝」「转成 GIF」→ 说「文件已不存在」。
3638. 点「拷贝」「存储」时胶囊变淡、中间转圈，连点不会做两遍。讲述人移到卡上 → 念得到「截图」「录屏」和时长。
3639. 角落挂着卡片时，在它那一块开始长截图、录屏 → 压着的那张先收走。
3640. 录制中拔掉麦克风、把录制的那块屏拔掉 → 该说的提示照旧出。

**标注窗口、截图历史**

3641. 长截图按「标注」→ 整块屏压暗（连任务栏），图按宽摆在正中、下面两段工具栏；打开、关掉都不闪白。滚轮上下滚，Ctrl + 滚轮缩放，Ctrl+0 适应宽度、Ctrl+1 原大。
3642. 点「裁剪」→ 图上一个框、八个手柄，拉开、再拉、整个挪、从外面重新拉都行；Enter 完成，Esc 退回原来的；完成以后再点「裁剪」还能拉回来。拷贝出来的是裁过的。
3643. 按住 Alt 拖标注 → 复制一份；Ctrl+D 同样；方向键挪 1、加 Shift 挪 10；拖到窗口上下边 → 自己滚。改过以后 Esc 一下只响一声，再按才关；没改过一下就关。
3644. 截图历史里选一张普通截图「改标注」→ 开的是**同一种窗口**（不再是截图遮罩），点「完成」→ 历史里那一张换成改过的，没有多出一条。画一笔再按 Ctrl+Shift+S → 窗口先收起、再出存盘框；点取消 → 历史里那一张带着刚画的。关掉 设置 › 截图「保留截图历史」、长截图按「标注」画一笔再另存为 → 窗口留着，点取消还能接着标。
3645. 截图历史窗口：滚动时日期标题贴在顶上；打开时没有选中谁、右边那一栏不出来；选一张 → 右边出来。换「全部 / 截图 / 长截图 / 录制」；删一张以后方向键接着能用；P 钉图。关了再开 → 位置和大小记得。
3646. 历史清空以后 → 猫趴在窗口底边，「还没有截图」；搜一个没有的词 → 放大镜，「没有匹配的截图」。

**拍得到自己、提示**

3647. 复制一段字让提示露着，马上按截图键 → 冻结的画面里有这条提示，能框它；录屏里也有。设置 › 通用 打开「截图、录屏时藏起来」→ 都没有。长截图期间提示从不进画面。开着启动器、右键菜单、悬停提示时按截图键 → 都截得进去。
3648. 拷贝、存储以后的提示左边是那张图的小图（长图只露开头），存储的写「已保存到「文件夹」」。设置 › 截图「快速保存到」换成写不进去的文件夹（如 `C:\Windows`），截图按 S → 「保存失败，截图已复制到剪贴板」带一颗「更改保存位置」，粘出来是这张图。

**英文、读屏**

3649. 英文界面走一遍截图、标注窗口、截图历史、设置 › 截图：没有中文、不截断（HUD 菜单、改键的小胶囊最容易长）。讲述人：选中后念「已选中 宽 × 高」，▾ 念「识字的方式」，选字时念那四句。

## 5. 更新日志建议

- feat · 截图：截图工具栏的「识字」能切成「在图上选字」：认出的字直接标在截图上，拖动挑要的几句，Ctrl+C 或 Enter 拷贝；识字、翻译按钮旁各多一个 ▾，能切换「拷贝全部文字 / 在图上选字」「在浮窗里看 / 盖回原图」，设置 › 截图「识字」里也能选
  / Capture Text on the screenshot toolbar can now Select Text in Image: recognized text is marked right on the screenshot, so you can drag to select the lines you want and press Ctrl+C or Enter to copy. The Capture Text and Translate buttons each have a ▾ to switch between Copy All Text / Select Text in Image and In the Panel / On the Image; you can also choose in Settings › Screenshot › Capture Text
- feat · 截图：截图打码加「涂黑」：模糊、像素之外多一种纯黑实色覆盖，导出的图里那一块全是纯黑、反推不出原来的内容；截图历史、自动打码、记住上次的种类照常
  / The screenshot Blur tool adds Black Out: besides blurring and pixelating, it can cover an area in solid black, so that part of the exported image is pure black and can’t be recovered; Screenshot History, Auto Blur and remembering the last style work as usual
- feat · 截图：截图标注的矩形和椭圆在空心、实心之外多一档「不透明」：铺满同色的实底，当色块用；它是能挪开的标注，要盖住隐私请用打码的「涂黑」
  / Rectangles and ellipses in screenshot markup get a third style, Opaque, besides Outline and Filled: a solid fill in the same color, for color blocks. It stays a movable annotation, so use Black Out under Blur to hide private content
- feat · 截图：框选时单击先选中指着的窗口、改好再拷贝，双击直接拷贝（原来单击就出图）；尺寸、译文卡片、录制条和工具栏一样能拖开，译文卡片和录制条双击空白处回去；拖过录制条再开录，录制时的控制条接在那里
  / When selecting an area, a click now selects the window under the pointer so you can adjust it first, and a double-click copies it right away (a click used to take the shot); the size, the translation card and the recording bar can be dragged away like the toolbar; double-click an empty spot on the card or bar to put it back, and if you start recording after dragging the bar, the controls appear right where you left it
- feat · 截图：连着截了几张、角落叠满时，会介绍一次晾衣绳
  / When several screenshots pile up in the corner, Kitty introduces the Clothesline once
- feat · 截图：长截图和截图历史的标注窗口重做：盖住整块屏、和截图时同一套工具栏，裁剪能反复调整、随时退回，多了 Alt 拖动复制、方向键微调
  / The markup window for scrolling screenshots and Screenshot History has been rebuilt: it fills the screen with the same toolbar you get when taking a screenshot, cropping can be adjusted again or undone at any time, and you can Alt-drag to duplicate and nudge with the arrow keys
- fix · 截图：晾衣绳改成鼠标停在屏幕最上沿的左半边就滑下来，划过去、点窗口的关闭按钮不再误触；设置 › 截图 能换成右半边、整条或只用快捷键，停多久也能改
  / Clothesline now slides down when you rest the pointer on the left half of the very top of the screen, and no longer drops down when you sweep past or click a window’s Close button. In Settings › Screenshot you can switch to the right half, the whole edge, or shortcut only, and change how long to wait
- fix · 截图：晾衣绳上的录屏右键「转成 GIF」「压缩」「修剪…」，做好的那份也挂到绳子上（原来只进了截图历史，绳子上看不到）
  / Converting a screen recording on the Clothesline with Convert to GIF, Compress or Trim… now hangs the result on the Clothesline too (it used to go only to Screenshot History)
- fix · 截图：截图、录屏拍得到 Kitty Tools 自己的提示和顶部胶囊（跟着 设置 › 通用「截图、录屏时藏起来」走）
  / Screenshots and screen recordings now capture Kitty Tools’ own notifications and the top capsule (they follow Hide in Screenshots and Recordings under Settings › General)
- fix · 截图：框好以后的尺寸固定贴着选区左边：上面放不下就放到下面，再放不下才进选区，不再跑到选区右边中间、挨着拉手
  / After you select an area, the size stays along the selection’s left edge: below it when there’s no room above and inside only when neither fits, instead of jumping to the middle of the right edge next to the handle
- fix · 截图：钉图上的放大、缩小能连着点，不抖也不消失，连着缩放不再慢慢往一边漂；调淡以后真的透出底下的窗口，剪贴板里的图钉在屏幕正中
  / Zoom in and out on a pinned screenshot can be clicked repeatedly without the buttons shaking or disappearing, and repeated zooming no longer drifts to one side; lowering its opacity now really shows the windows underneath, and images from the clipboard are pinned in the middle of the screen
- fix · 截图：框好选区以后按 C 不再取色并结束截图、丢掉画好的标注
  / Pressing C after selecting an area no longer picks a color, ends the screenshot and discards your annotations
- fix · 截图：角落的录屏、录音卡片悬停时按 Ctrl+C 拷的是那个文件，不再是封面图
  / Pressing Ctrl+C over a recording in the corner now copies the file itself, not its cover image
- fix · 截图：截图存不进文件夹时改放进剪贴板并说明原因；另存为点了取消，这张图也还在截图历史里（原来都丢了）
  / If a screenshot can’t be saved to the folder, it’s copied to the clipboard instead and you’re told why; canceling Save As… keeps the screenshot in Screenshot History (both used to lose it)
- fix · 截图：「另存为」先收起截图画面再问存到哪，存盘窗口开在截图的那块屏幕上（原来浮在压暗的画面上，接着几块屏时可能开到别的屏）
  / Save As… now closes the screenshot overlay before asking where to save, and the dialog opens on the screen you captured (it used to float over the dimmed screen, sometimes on another display)
- ui · 截图：录屏、录音、长截图停下以后也像截图一样飞到角落（或晾衣绳上），小截图的卡片不再放大；拷贝、存储的提示左边带那张图的小图
  / Screen recordings, audio recordings and scrolling screenshots now fly to the corner (or the Clothesline) just like screenshots, small screenshots keep their size, and the messages for copying and saving show a thumbnail of the image
- ui · 截图：截图的压暗、手柄、放大镜、提示、菜单和样式栏都换成更清楚的新样子；按提示里的键能右键直接改
  / The screenshot overlay has a clearer new look for dimming, handles, the magnifier, hints, menus and the style bar; right-click a toolbar button to change its shortcut
- ui · 截图：截图历史按天分组、滚动时日期贴在顶上，窗口记住位置和大小，还没有截图时有只猫
  / Screenshot History keeps the date at the top as you scroll through each day, remembers the window’s position and size, and shows Peek the cat when it’s empty

（空状态的猫、面板只淡入这些全 App 的几条，合并时跟别的块并成一条。）

## 6. `MAC-DIFF.md` 要加 / 要删的

行号是 `d20f762e` 上的。

**删**（现在都和 mac 一样了）：

- 53 行「截完图放哪」选「都不要」那条（闪白、录屏录音什么都不出）。
- 166–170 行「截图遮罩」整条：保持原色、放大镜什么时候出、坐标、样式托盘都照 mac 了；只留一句「放大镜、栏、手柄的影子是叠层近似的（Win2D 不起效果链）」。
- 172 行里「截图工具栏、样式托盘、放大镜照旧不放大」：手柄、放大镜照 mac 弹出，栏和托盘归 calm 那一条说。
- 179 行「截图那几条提示还没带缩略图」。
- 204 行「胶囊和卡片一律不进截图、录屏」、378 行「提示 › 截图、录屏时藏起来」里「Kitty Tools 自己录屏、长截图时提示照样不进，截图冻结那一下先把露着的那条收起」：改成「这个开关开着时谁截都不进（mac 只管别的程序时另滤自家的）；长截图时一直不进」。
- 212 行「长图标注窗口是铺满工作区的深色窗口」：改成「长图标注窗口的暗底是打开前冻的那一帧屏幕压暗（透明的窗口在用户机器上是白的），所以底下的画面不会动」。
- 217 行前半句「识字并拷贝认完窗口留着」（mac 也留着）；后半句「按空白行切段」留着。
- 347 行「把手是 Fluent 的 GripperBarVertical 字形」（现在是两列三行的小圆点）；光标、HUD 间距两句留着。
- 351 行「完成：截图遮罩和长图标注两处都有」（只剩标注窗口）。
- 419 行、501 行「出来的触发是屏幕最上沿 2 个像素停 0.3 秒」：改成「触发的那一条是屏幕最上沿 2 个像素（mac 是整条菜单栏），左右半边从屏幕正中分」；501 行「长截图照旧不飞」删。
- 507 行「历史里再钉窗口截图带四周阴影边」。「钉上不从 1.04 弹回」归 calm。
- 515 行「结果提示的封面是修剪版第 0.5 秒那一帧，mac 是最后一帧」。

**加**：

- **截图遮罩**（PLAN-v50）：
  - 悬停的洞从一扇窗口直接跳到另一扇（mac 磁吸变形过去；用户 0.1.0 定的）。
  - 工具栏多一颗「裁剪」（X）；Ctrl+= / Ctrl+− 对所有标注都换一档（mac 只管文字）；一键打码途中出图等它做完（mac 提示音、不出）。
  - 打着字时在图上按右键先收下字（mac 不收）；标注伸出选区的那一段点不中（mac 点得中）；遮罩本身没有读屏的状态名（「正在选字」这类），改成播报。
  - 尺寸输入框没有焦点环外面那圈淡光；看原文的眼睛没有实心的字形，用染色分；换图标没有 SF 符号的替换动画（录制条的开关是新的图淡进来，别处直接换）。
  - 长截图面板的存储 ▾、右键是系统菜单（面板放不下 HUD 菜单）。
- **在图上选字**：没有系统的选字层，标字和高亮自己画（没字的地方压 0.35、有字的一行一块圆角亮块）；按词选；跨屏的选区照旧整段拷；没装识字组件时没有这一项。
- **标注窗口**：很长的图按宽适配、上下滚（mac 按高缩成 240 宽的一条）；一键打码识整张（mac 只识看得见的）；没选中标注时方向键滚动。
- **钉图**：停上去接得到键盘（mac 0.12.0 要点一下；Windows 临时挂热键、不认的键不吞）；关掉只淡出、不缩到 0.92；设了「截图圆角」的图钉出来，8 DIP 以外的角是黑的（窗口圆角是 DWM 的 8）；剪贴板里同时有图和文件时先取图。
- **角落缩略图**：转出来的 GIF、压缩版、修剪版的卡只淡入（mac 从 0.85 弹出）、出在鼠标那块屏（mac 在录的那块）；角标伸不出卡片（mac 伸出 10）；甩走时没有触控板的轻震；录屏开着时新截图的卡不飞；飞过去的卡等弹簧静下来（0.75 秒）才弹角标。
- **晾衣绳**：没有刘海，左右半边从屏幕正中分；「停」是 6 DIP；按过鼠标、开着菜单靠轮询看。
- **截图历史**：钉图单键是 P（mac T）；吸顶的组名底是页面的底色；窗口第一次开 960 × 620。
- **存不成**：没有写权限只给「更改保存位置」（mac 另有「打开系统设置」）；剪贴板也放不进去才说「没能保存」（mac 照说已复制）。
- **截取上次区域**：按一下直接拷走（mac 打开遮罩、先选中上次那块，能再挪、能标，Enter 才拷）。
- **光标**：能拖的地方是四向箭头（mac 张开的手 / 握拳），按住 Alt 复制着拖没有复制光标。
- **字体**：色值用 Cascadia Mono（mac SF Mono）；HUD 是窗口内亚克力（mac vibrancy）。

**`HANDTEST.md` 里跟着变的**（请主会话改；行号是 `d20f762e` 上的）：

- 892（190 行）：长图裁剪松手就裁、清空撤销 → 现在裁剪只是一个框，能一再拉开，Esc 退回，出图时才裁。
- 898（196 行）：没有「缩放 100%」那行提示了（mac 也没有）；缩放、平移照旧。
- 899（197 行）：「颜色和粗细」弹层没有了，和截图遮罩同一条样式托盘（打码多「涂黑」、矩形椭圆多「不透明」）。
- 1268（723 行）：等新键的那句从屏幕顶部挪到那颗钮旁边的小胶囊里。
- 1447（1002 行）：速查表「长图标注」一组改名「标注」（mac 的叫法）。
- W5（84 行）、1351（862 行）、1907（1406 行）、2056（1511 行）、2423（1956 行）、2424（1957 行）：单击窗口现在是先选中，双击才直接拷走。
- 1922（1417 行）：提示换成「拖动框选要翻译的文字 · 单击翻译 · 滚轮 换大小 · Tab 只认窗口 · Esc 取消」。
- 2312（1826 行）：历史里改普通截图也开标注窗口，截图遮罩上不再有「完成」。
- 2576（2178 行）、3085（2992 行）：录完飞到角落的不再出「已保存录屏」提示，写在角标上。
- 2403 行引用的旧提示「拖动框选（按住空格平移） · 单击窗口截整窗 · …」：句子换成 mac 的了。
- 自检图 `shot-flash.png`（「都不要」闪白）没有了。

## 7. 细节核对表（规格逐条 → 代码在哪 / 为什么不一样）

行号是本分支最后一个提交的。规格是 `reference/mac-0.12/b-screenshot.md`，小节号照它。单独写「§2 第 N 条」指本文件。路径省掉 `KittyTools/`；下面这些另有简写：

- `Pin` = `Screenshot/PinWindow.cs`，`PinFrame` = `KittyTools.Core/PinFrame.cs`，`Line` = `Screenshot/Clothesline.cs`，`LineLayout` = `KittyTools.Core/ClotheslineLayout.cs`，`LineCard` = `Screenshot/ClotheslineCard.cs`。
- `Sel` = `Screenshot/SelectionOverlayWindow.cs`，它的分部文件写 `Sel.Chrome`、`Sel.Drag`、`Sel.Frame`、`Sel.Menu`、`Sel.PickText`、`Sel.Redact`、`Sel.ShotKeys`、`Sel.Translate`、`Sel.Card`（= `.TranslationCard`）；`Session` = `Screenshot/ScreenshotSession.cs`。
- `Chrome` = `KittyTools.Core/SelectionChrome.cs`，`Geo` = `KittyTools.Core/AnnotationGeometry.cs`，`Picker` = `KittyTools.Core/TextPicker.cs`，`Burn` = `KittyTools.Core/MosaicBurn.cs`，`Ink` = `Screenshot/Annotation.cs`。
- `Card` = `Screenshot/ScreenshotCard.cs`，`CardRules` = `KittyTools.Core/ShelfCardRules.cs`，`History` = `Screenshot/ShotHistoryWindow.cs`，`HistoryRules` = `KittyTools.Core/ShotHistoryRules.cs`，`Long` / `Long.Canvas` = `Screenshot/LongAnnotateWindow(.Canvas).cs`，`Tray` = `Screenshot/StyleTray.cs`，`Hud` = `Screenshot/HudMenu.cs`。
- `SetShot` = `Settings/SettingsWindow.Shot.cs`，`Index` = `KittyTools.Core/SettingsIndex.cs`。

### B1.1 钉图的圆钮

| 规格 | 代码 | 对没对上 |
|---|---|---|
| 停 0.3 秒淡入 0.12，移开淡出 0.10，看不见时点不到 | `Pin:343`、`Pin:286` | 同 |
| 从左到右 缩小、放大、透明度、关闭；22 圆钮、间距 6、离右上各 6；按下 0.90 | `Pin:343` | 同；半圆的符号自己画（`Pin:450`） |
| 窄于 118 收起前两颗，按这次要到的宽度判断 | `Pin:469`、`Pin:975` | 同 |
| 小于 64 × 34 整栏不出 | `Pin:426` | 同 |
| 点一下以右上角为锚、一档 1.25、一下子到，能连着点 | `Pin:1048`、`Pin:967` | 同（单测 `ZoomButtonsKeepTheCornerUnderThePointer`） |
| 右上角钉住、边框不抖 | `Pin:1020` | 同；做法是 Windows 自己的：XAML 比窗口晚一帧，换窗口大小之前先按新大小把里面排好 |
| 名字和提示 | `Pin:343` | 同 |

### B1.2 误报的「离开」

| 规格 | 代码 | 对没对上 |
|---|---|---|
| 指针还在框里、下面最上层的窗口就是它，不算离开 | `Pin:254`、`Shell/KeyActivity.cs:67` | 同；真走了系统不一定再报，另隔 0.2 秒看一眼 |

### B1.3 连续缩放不漂

| 规格 | 代码 | 对没对上 |
|---|---|---|
| 记没取整的框和落下的框；窗口还在落下的那里就从没取整的接着算，对不上从窗口重算 | `Pin:975`、`Pin:1003`、`PinFrame:41`、`PinFrame:55` | 同（单测 `ZoomingDoesNotDrift`） |
| 按键、圆钮找中心和右上角也用没取整的 | `Pin:1048`、`Pin:1055` | 同 |

### B1.4 捏合、键盘

| 规格 | 代码 | 对没对上 |
|---|---|---|
| 指针停在钉图上就能捏，锚点是指针，过 100% 不卡 | `Pin:847`（Core `PinWheel`） | 同；Windows 的捏合到程序这里是 Ctrl + 滚轮，本来就送给指针下面的窗口，不用另读触控板 |
| 停上去不接键盘，点过一下才接（mac 0.12.0 撤掉的） | `Pin:507`、`Pin:561` | **不一样**：停上去就接，§2 第 5 条、§6 |

### B2.1 晾衣绳从哪里叫出来

| 规格 | 代码 | 对没对上 |
|---|---|---|
| 选了晾衣绳才有这一行；搜到它落到「截完图放哪」 | `Settings/SettingsWindow.cs:4006`、`SetShot:63`、`Settings/SettingsWindow.Find.cs:50` | 同 |
| 四档、默认左半边、副标题随选项换 | `SetShot:34`、`SetShot:54`、`LineLayout:332` | 同；「菜单栏」写成「屏幕顶边」，§2 第 1 条 |
| 停多久 0.3 / 0.6 / 1 秒，夹在 0.1–3，没选晾衣绳或不用悬停时变灰 | `SetShot:67`、`LineLayout:335`、`LineLayout:347` | 同（单测 `RevealSettingsAreNotTrusted`） |
| 认不得的按左半边 | `LineLayout:338` | 同（同一条单测） |
| 跟着导出、同步 | `Storage/ArchiveService.cs:618`、`Storage/ArchiveService.cs:888`、`Storage/SettingsSyncFields.cs:205`、`KittyTools.Core/Sync/SettingsSyncMap.cs:225` | 同 |
| 搜索词 | `Index:529`、`Index:550` | 同，没有菜单栏、刘海这些词 |
| 左到正中、右从正中起、整条、没有 | `LineLayout:357` | 同「没有刘海的屏」（单测 `ShowsOnTheChosenPartButNotUnderTheCapsule`）；高度是最上沿 2 个像素（`LineLayout:130`） |
| 岛占着的那一段不算 | `Line:1598`、`Shell/Notice.cs:765` | 同，这里是顶部胶囊 |

### B2.2 真的停住才出来

| 规格 | 代码 | 对没对上 |
|---|---|---|
| 离开始停的那一点 6 以内算停着，挪远重新计时 | `LineLayout:375`、`Line:1537` | 同（单测 `OnlyRestingCounts`），按那块屏的缩放换成像素 |
| 到点再核一遍；有菜单开着不出 | `Line:1544`、`Line:1613` | 同；自己画菜单的程序（浏览器）看不出来 |
| 在那一条上按下鼠标：这一趟不出，出着的收起；有卡片飞来时不收 | `Line:1528`、`Line:1561`、`Line:1605` | 同；靠轮询，按得比 150 毫秒还快的偶尔漏一下（`ponytail:`）。mac 的「刚截完在等也不收」这里不用：收了以后记进历史时绳子自己再出来 |
| 先看几何，最后才看别的功能占不占着屏幕 | `Line:855` | 同 |
| 离开 0.4 秒收起，换屏跟过去 | `LineLayout:133`、`Line:1569` | 同 |

### B2.3 图钉

| 规格 | 代码 | 对没对上 |
|---|---|---|
| 右上角两颗 22 圆钮，间隔 4、离边 6，从 0.6 弹到 1 | `LineLayout:123`、`LineCard:528`、`LineCard:582` | 同 |
| 没固定空心、固定着实心，点的那一刻再看 | `LineCard:621`、`Line:664` | 同 |
| 固定那一下先收钮，停下来按指针实际在哪张卡上重认 | `Line:697`、`Line:1123`、`Line:1645` | 同；减弱动态效果时弹簧当场就位，下一拍就认 |

### B2.4 转出来的也挂上

| 规格 | 代码 | 对没对上 |
|---|---|---|
| 绳上转 GIF、压缩、修剪做好的挂上，亮 2.5 秒 | `Line:1744`、`Line:1749`、`LineLayout:135`、`Line:459` | 同 |
| 从截图历史里点的只进历史 | `History:1375`、`History:1387` | 同 |
| 三样各自做好以后问挂不挂 | `Recording/GifService.cs:128`、`Recording/CompressionService.cs:132`、`Recording/TrimService.cs:119` | 同 |
| 截图关了、换了放法时不挂 | `Line:143` | 同 |

### B3.1 尺寸胶囊放哪

| 规格 | 代码 | 对没对上 |
|---|---|---|
| 贴选区左边那条线：左上外 → 左下外 → 里面 → 左侧 → 右侧；挂着译文卡片时左右两侧排到里面前头 | `Chrome:164`、`Sel.Chrome:327` | 同（单测 `SizeCapsuleStaysOnTheLeftLine`，20 种摆法照 mac 的数） |
| 左右各外扩 6 再比挡没挡到 | `Chrome:164` | 同 |
| 都不行：放进左上角、只读 | `Sel.Chrome:327` | 同，只读时不出比例钮 |

### B3.2 三样能拖

| 规格 | 代码 | 对没对上 |
|---|---|---|
| 尺寸：拖开 3 才算拖，没拖开松手才算点（左半改宽、右半改高，比例钮外扩 3） | `Sel.Drag:51`、`Sel.Drag:196` | 同 |
| 尺寸：比例菜单先收，夹屏内 10，这个选区里一直留在那里，没有双击回去 | `Sel.Drag:41`、`Chrome:82`、`Sel.Chrome:327` | 同 |
| 录制条：没按钮的地方拖、双击回去，和工具栏共用拖到的位置，没有把手 | `Sel.Drag:171`、`Sel:2441` | 同 |
| 译文卡片：边距、标题、原文拖，双击回去，译文字照常选；拖着时尺寸让着它 | `Sel.Drag:217`、`Sel.Drag:234` | 同 |
| 光标：能拖的地方张开的手，拖着握拳；尺寸上平时是箭头 | `Sel.Drag:139` | **不一样**：四向箭头，§2 第 28 条 |
| 拖动时放大镜不出 | `Sel.Drag:26`、`Sel.Frame:768` | 同 |
| 拖过录制条再开录：录制 HUD 接在它的右边线、竖着对齐；倒数时右边线短 32；压过记着的位置、不记成这块屏的 | `Session:650`、`Sel:2569`、`Recording/RecordingHud.cs:240`、`Recording/RecordingHud.cs:37` | 同；两条一样高（40），对中线就是对底边 |

### B4.1 识字、翻译右边的 ▾

| 规格 | 代码 | 对没对上 |
|---|---|---|
| 识字、翻译各 30 宽，紧挨着 14 宽的 ▾；箭头 9 号半粗、次要色 | `Sel.PickText:93`、`Sel:900`、`Sel:902` | 同，存储那一对用同一个函数 |
| 认不了字的机器没有识字的 ▾；翻译关着没有翻译和它的 ▾ | `Sel.PickText:46`、`Sel:869` | 同，这里是没装识字组件 |
| 名字和提示「识字的方式」「翻译的方式」 | `Sel:900`、`Sel:902` | 同 |
| 菜单锚在那两颗下面、左边对齐，再点一次收起 | `Sel.PickText:82`、`Sel.Menu:101`、`Chrome:136` | 同（单测 `MenuHangsUnderItsButton`） |
| 识字两项、勾着现在的，识字的键写在勾着的那项后面 | `Sel.PickText:123` | 同 |
| 翻译两项、没有键；这次不能就地翻时只有第一项 | `Sel.PickText:150` | 同，这里是跨屏的选区 |
| 点一项就照它做这一次、记成以后的方式 | `Sel.PickText:134`、`Sel.PickText:162` | 同 |
| 已经在选字时再选「在图上选字」不变；选「拷贝全部文字」退出、整段拷走 | `Sel.PickText:134` | 同 |
| 识字钮换图标和名字，翻译钮换名字，提示后面带键 | `Sel.PickText:174`、`Sel.ShotKeys:66` | 同 |
| 正在选字时识字钮的图标染强调色 | `Sel:1334` | 同 |
| 翻译点的那一刻才看设置 | `Session:1183` | 同 |

### B4.2 在图上选字

| 规格 | 代码 | 对没对上 |
|---|---|---|
| 键 `screenshotPicksText`、默认拷贝全部，跟着导出、同步 | `App/Settings.Shot.cs:10`、`Storage/ArchiveService.cs:617`、`Storage/ArchiveService.cs:885`、`Storage/SettingsSyncFields.cs:204`、`KittyTools.Core/Sync/SettingsSyncMap.cs:224` | 同 |
| 识字快捷键、标注窗口、截图历史的识字不跟它 | `Session:686`、`Long:1010` | 同，只有框选工具栏的识字钮和它的键看它（`Sel.PickText:55`） |
| 正在就地翻译、一键打码：提示音、不做 | `Sel.PickText:225` | 同 |
| 先收菜单、收下尺寸和打着的字、不取色了、放下工具、取消选中 | `Sel.PickText:225`、`Sel.Menu:22` | 同，正裁着也退出 |
| 认的是出图那一张，打过码的认不出来 | `Sel.PickText:225`（`RenderSelection`） | 同 |
| 播报「正在认字」，选区上扫光带，手柄藏起、描边照旧 | `Sel.PickText:225`、`Sel.Translate:249`、`Sel.Frame:318` | 同 |
| 认出来：别处压暗、字露出来；提示和播报同样四句 | `Sel.PickText:494`、`Sel.PickText:510` | 同；没有系统的选字层，自己画（压 0.35），§2 第 16、18 条 |
| 认不出字、出错：退出选字，照旧识字并拷贝 | `Sel.PickText:225`、`Session:1151` | 同 |
| 字上拖动选、双击选词，字上 I 形、别处箭头 | `Picker:55`、`Picker:71`、`Sel:3085` | 同（单测 `DragSelectsAcrossLines`、`DoubleClickTakesWholeWord`），按词选 |
| 选区里（和外面 8 以内）空白处按下：只清掉选中的 | `Sel.PickText:403` | 同（单测 `BlankPressLeavesItToTheCaller`） |
| 点到选区外：先退出，这一下照常 | `Sel:1752` | 同 |
| Ctrl+A 全选；Ctrl+C、Enter、✓ 拷选中的（没选就全部）并结束，进剪贴板历史、记成上次区域、提示带摘录；双击不算拷贝 | `Sel.PickText:354`、`Sel.PickText:462`、`Session:1162` | 同（单测 `AllTextAndLineBoxes`） |
| 还在认字时按：提示音 +「正在认字，稍等」 | `Sel.PickText:354` | 同 |
| Esc 先清选中的、再退出并播报；排在菜单、吸管之后，译文卡片之前 | `Sel.PickText:380`、`Sel:2673` | 同 |
| 方向键、Delete、Tab、Ctrl+D 不做事 | `Sel.PickText:462` | 同 |
| 右键：拷贝选中的文字（没选是拷贝全部文字）、全选、退出选字，开在按下的地方；不回到待选 | `Sel.PickText:434`、`Sel:1951` | 同 |
| 退出的时机：选区变了、标注变了、选了工具、就地翻译、切到录屏、会话收了、再按一次识字 | `Sel.Translate:206`、`Sel.PickText:345`、`Sel:1262`、`Sel.Translate:49`、`Sel.Chrome:623`、`Sel:222`、`Sel.PickText:213` | 同，正裁着也退出（`Sel:1595`） |
| 读屏：遮罩的标签里多一句「正在选字」 | — | **不一样**：进出都播报，没有状态名，§6 |
| 设置「识字」两张缩略图、下面那句随选项换、ⓘ | `SetShot:17`、`SetShot:83` | 同 |
| 搜索词 | `Index:533` | 同，少「实况文本」 |

### B5.1 涂黑

| 规格 | 代码 | 对没对上 |
|---|---|---|
| 打码第三项「涂黑」，存盘的下标 2；托盘上的先后是模糊、像素、涂黑 | `Geo:285`、`Geo:291` | 同（单测 `MosaicToolIsRenamedAndBlursFirst`） |
| 不取冻结帧，四边往外取整、不抗锯齿地填纯黑，屏幕上和导出同一段 | `Ink:396`、`Burn:34` | 同 |
| 导出图里那一块每个像素都是纯黑，框外不动 | `Burn:39` | 同（单测 `BlackOutCoversEveryPixelOfTheBox`，框和倍数照 mac） |
| 选了涂黑时三档灰掉、不藏 | `Tray:122` | 同 |
| 滚轮、换档原样返回，不记撤销；只认打码的第三项 | `Geo:130`、`Geo:295` | 同（单测 `TextSizeStepsAndPickedColorInk`、`ToolMetadata`） |
| 自动打码用打码工具现在的样式 | `Sel.Redact:32`、`Long.Canvas:900` | 同 |
| 每个工具记住上次的样式，第一次仍是模糊 | `Geo:194`、`Geo:161` | 同（单测 `StylesAreRememberedPerTool`） |
| 存进历史：直接打进存下的原图，不进标注 | `Sel:264`、`Sel:272`、`Ink:552` | 同 |
| 整块点得中，垫在聚光灯下面 | `Geo:413` | 同（单测 `HitTestingPerTool`、`TopmostFollowsTheDrawingLayers`） |
| 单击整扇窗口出图时画了打码，不补挡住的块 | `Screenshot/WindowShadowShot.cs:2` | 同；画过标注就不单独去抓那扇窗口 |

### B5.2 不透明

| 规格 | 代码 | 对没对上 |
|---|---|---|
| 矩形、椭圆第三项「不透明」，下标 2；底铺满同色，描边和阴影同实心 | `Geo:282`、`Ink:133` | 同 |
| 点中认整块 | `Geo:361` | 同（单测 `HitTestingPerTool`） |
| 照旧存进历史的标注里、能挪开；旧版本读到 2 画成空心 | `HistoryRules:353` | 同：0.6.0 只认「等于 1 是实心」，读到 2 走空心 |

### B6 拍得到自己

| 规格 | 代码 | 对没对上 |
|---|---|---|
| 面板、设置窗、便签、截图历史：截图拍、录屏录 | `Session:103` | 同；都没设「不进截图」，冻结那一下照样在屏幕上 |
| 钉图、便签：截图拍、录屏录；长截图时压在选区上的让开 | `Screenshot/ScrollingCapture.cs:125`、`Screenshot/ScrollingCapture.cs:126` | 同；钉图是藏起来不是淡掉（`MAC-DIFF.md` 215 行已记） |
| 提示、顶部胶囊：截图拍、录屏录；「截图、录屏时藏起来」开着不拍；长截图不拍 | `Shell/Notice.cs:906`、`Shell/Notice.cs:911`、`Shell/NoticeActivities.cs:610`、`Shell/NoticeActivities.cs:888`、`Screenshot/ScrollingCapture.cs:156`、`Screenshot/ScrollingCapture.cs:321` | 同；Windows 一个开关管所有截屏，长截图那几秒别的程序也拍不到 |
| 提示的窗口不给悬停、单击选中 | `Screenshot/WindowList.cs:58`、`Shell/Notice.cs:920` | 同 |
| 自己的菜单、子菜单：开着时拍，冻结完再收 | `Session:176` | 同（托盘菜单）；别的弹出菜单跟着遮罩拿走焦点自己收 |
| 工具提示：看得见就拍 | `Session:138` | 同；抓的是整块屏，屏上有什么就是什么 |
| 角落缩略图、录制 HUD、录制边框、长截图面板、晾衣绳的卡和放大：都不拍 | `Card:625`、`Recording/RecordingHud.cs:285`、`Recording/RecordingFrame.cs:199`、`Screenshot/ScrollPreviewPanel.cs:259`、`LineCard:765`、`Screenshot/ClotheslinePreview.cs:194` | 同 |
| 晾衣绳的绳子不拍 | `Screenshot/ScreenCapture.cs:90` | 同；它是分层窗口、设不了，拍之前先藏 |
| 飞过去的卡片不录 | `Card:301` | 同；录屏开着时截图的卡不飞 |

### B7 只冻结鼠标所在的屏幕

| 规格 | 代码 | 对没对上 |
|---|---|---|
| 设置那一行、副标题、ⓘ、搜索词 | `Settings/SettingsWindow.cs:4319`、`Index:555` | 同；ⓘ 少「截取上次区域时是上次区域所在的那块」（§2 第 41 条，这里不出遮罩），多一句选区不跨屏 |
| 默认关，跟着导出、同步 | `App/Settings.cs:406`、`Storage/ArchiveService.cs:615`、`Storage/ArchiveService.cs:882`、`Storage/SettingsSyncFields.cs:191`、`KittyTools.Core/Sync/SettingsSyncMap.cs:207` | 同 |
| 只截鼠标那块屏、只盖一块；认不出、只有一块屏时照旧每块 | `Screenshot/ScreenCapture.cs:87` | 同，是系统一句 `MonitorFromPoint`，没有另写纯函数和单测 |
| 截图、截图翻译、识字、录屏的框选都管 | `Session:138` | 同 |
| 还没选区时点到没盖的屏就收，那一下照常；有选区、标注的不收 | `Session:101`、`Session:168`、`Sel:799` | 同 |

### B8 角落叠满时介绍一次晾衣绳

| 规格 | 代码 | 对没对上 |
|---|---|---|
| 卡片加进去之后，某一块屏上没在滑走的满 3 张 | `Card:325`、`Card:310`、`Card:540` | 同；飞过来的等落到了再看 |
| 截图历史开着、这台电脑没提过、没自己选过「截完图放哪」 | `Card:328`、`Settings/SettingsWindow.cs:3993` | 同；「自己选过」的认法不一样，§2 第 3 条 |
| 条件都过才记，只提一次；不导出、不同步 | `Card:335`、`App/Settings.Shot.cs:25` | 同 |
| 标题、说明、「看看」打开「截完图放哪」那一行，点提示本身也算 | `Card:338` | 同；图标用信息那个，§2 第 4 条 |

### B9.1 截图历史的空状态

| 规格 | 代码 | 对没对上 |
|---|---|---|
| 先后：没搜到 → 历史关着 → 这一类没有 → 一条都没有 | `History:812` | 同 |
| 没搜到：放大镜 + 两句 | `History:818` | 同 |
| 历史关着：时钟 + 去哪开（最宽 360）+「打开设置」 | `History:822` | 同 |
| 这一类没有：筛选的三道杠，没有说明，不出猫 | `History:832` | 同 |
| 一条都没有：猫 + 留多少天（0 = 一直留着） | `History:838` | 同 |

### B9.2 带小图的结果

| 规格 | 代码 | 对没对上 |
|---|---|---|
| 拷贝：「已复制截图」带图 | `Screenshot/ScreenshotOutput.cs:102`、`Screenshot/ShotFeedback.cs:23`、`History:1438` | 同，框选、钉图、历史、晾衣绳、标注窗口都走这一处 |
| 存储：「已保存到「桌面」」带图 | `Screenshot/ScreenshotOutput.cs:106`、`Screenshot/ShotFeedback.cs:32`、`Card:1248` | 同 |
| 录屏、录音、GIF 的拷贝带图 | `Card:1432`、`History:1465` | 同 |
| 「先完成或放弃正在标的那张」带图 | `Session:1016` | 同 |
| 转 GIF、压缩、修剪的结果带图 | `Recording/GifService.cs:134`、`Recording/CompressionService.cs:137`、`Recording/TrimService.cs:125` | 同；压缩那条原来漏了，写这张表时补上的 |
| 取色是一块色 | `Session:1214` | 同 |
| 识字、出错、授权没有 | — | 同 |

### B10.1 框选时保持屏幕原色

| 规格 | 代码 | 对没对上 |
|---|---|---|
| 压暗：待选 0.18、有洞时洞外 0.45、保持原色一律 0 | `Chrome:198` | 同（单测 `ShadeIsLightUntilThereIsAHole`） |
| 待选那一下 0.15 秒淡入，两档之间 0.12 秒 | `Sel.Frame:214` | 同 |
| 悬停的那一块：填强调色 0.12 + 往里 2 宽的描边；保持原色只描边 | `Sel.Frame:233` | 同 |
| 换窗口时洞和框变形过去 | `Sel.Frame:233` | **不一样**：直接跳过去，§2 第 19 条 |
| 放大镜的十字带：平时填 0.18，保持原色只描 1 宽的边 | `Sel.Frame:853` | 同 |

### B10.2 放大镜

| 规格 | 代码 | 对没对上 |
|---|---|---|
| 什么时候出、什么时候不出 | `Sel.Frame:768`、`Sel.Frame:753` | 同 |
| 设置里选了不显示：只有吸管时出；十字准线不看这个设置 | `Sel.Frame:789`、`Sel.Chrome:737` | 同；十字准线这里是按住 Ctrl |
| 只在指针那块屏上 | `Sel.Frame:768` | 同 |
| 15 × 15 个像素、每个 9，圆角 10、白环 2，格线 0.5，中心格按底的亮度描黑或白 | `Sel.Frame:717`、`Sel.Frame:853` | 同；阴影是几层叠的，§2 第 21 条 |
| 信息卡：色块 16、HEX 13、坐标 10（这块屏里的像素）、右边取色键的键帽；识字、翻译、录屏没有 | `Sel.Frame:853` | 同；字体是 Cascadia Mono（§6），键跟着改过的走 |
| 指针右下各 20，翻边滑过去；出现 0.7 → 1 | `Sel.Frame:796` | 同 |

### B10.3 样式托盘夹在哪

| 规格 | 代码 | 对没对上 |
|---|---|---|
| 离栏 6，栏在下往下叠、在上 / 里往上叠，叠不下换另一边；横着对着那颗工具钮 | `Sel:1058` | 同 |
| 栏在选区旁边：夹在那一侧、离选区和屏边各 10；栏进了选区：夹在里面、离左右 8；放不下退回屏内 10 | `Chrome:95` | 同（单测 `TrayStaysOnTheToolbarSide`） |

### B11.1 框选遮罩

| 规格 | 代码 | 对没对上 |
|---|---|---|
| 顶部提示：字 13、「 · 」淡一档，内边距 14 × 7，离屏顶 64 | `Sel.Frame:496`、`Sel.Frame:576`、`Sel.Frame:587` | 同 |
| 从下面 8 浮上来 + 淡入，3 秒后淡出，再出一次重新计时 | `Sel.Frame:644`、`Sel:3027`、`Sel.Frame:558` | 同 |
| 最宽 = 屏宽 − 64、不窄于 240；只在段与段之间折行，各行差不多宽，圆角照一行时的 | `Chrome:201`、`Chrome:208`、`Sel.Frame:587` | 同（单测 `HintRowsBreakBetweenParts`） |
| 有选区就不在，只有临时那句（1.5 秒）露出来 | `Sel.Frame:530`、`Sel.Translate:191` | 同 |
| 「框选时显示操作提示」关着时只有临时那句 | `Sel:3025` | 同；Tab 换认法那一句照旧说（mac 也是） |
| 选区双描边：里 1.5 强调色、外 1 黑 0.28；贴着屏边的画在屏里 | `Sel.Frame:293`、`Sel.Frame:86` | 同 |
| 整扇窗口按窗口自己的圆角、「截图圆角」按设的，洞、框同心；录屏直角 | `Sel:1643`、`Sel:1671` | 同 |
| 手柄：角 10 的圆、边中点 16 × 5（短边 < 40 不画），白底 1.5 环，淡影子；贴边的往里挪到整个露出来 | `Sel.Frame:435` | 同 |
| 从左上角顺时针依次弹出，隔 15 毫秒 | `Sel.Frame:304`、`Sel.Frame:352` | 同 |
| 指着的那条边加粗到 2.5、手柄放大 1.3；拖过对边换到另一侧 | `Sel.Frame:329`、`Sel.Frame:387` | 同（单测 `HandleFacingFlipsAcrossTheOppositeEdge`） |
| 小选区里边的命中往里收，中间还能拖着平移 | `Sel.Frame:322` | 同（单测 `EdgeInnerShrinksWithSmallSelections`） |
| 吸附参考线：1 宽虚线 [4, 3] 横穿整屏 | `Sel:2932` | 同 |
| 十字准线：白 0.6 + 黑 0.25 各 1 宽 | `Sel.Chrome:740` | 同；按住 Ctrl，所以吸附不能用它暂停（`MAC-DIFF.md` 已记） |
| 单击选中后手柄、尺寸、工具栏接着出；双击间隔里的第二下归遮罩 | `Sel.Frame:996`、`Sel.Frame:999` | 同；单击桌面选整屏，§2 第 20 条 |
| Esc 次序：菜单 → 吸管 → 选中的字 / 选字 → 有放不下的译文卡片 → 尺寸输入 → 文字 → 选中 → 工具 → 退出 | `Sel.Menu:25`、`Sel:2673`、`Sel.Chrome:204` | 同；中间多一档裁剪（mac 遮罩里没有裁剪，§6） |
| 画过标注时最后一下按两次 | `Sel:1619` | 同 |
| 右键：等新键的不改了、选字的出菜单；有标注不清空；有选区回到待选；没有就退出 | `Sel:1948`、`Sel.Menu:36` | 同；工具栏空白处右键同图上，§2 第 29 条 |

### B11.2 工具栏、样式托盘、HUD 菜单、录制条

| 规格 | 代码 | 对没对上 |
|---|---|---|
| 两段胶囊隔 6，高 40、圆角 16，两圈描边 | `Sel:1014`、`Sel.Frame:153` | 同；材质用窗口内的亚克力（§6） |
| 按钮 32，悬停底圆角 12，按下缩到 0.90、不换色，禁用整颗 0.35 | `Sel:1137`、`Sel:1198` | 同 |
| 左段：把手、十个工具 ｜ 撤销、重做 | `Sel:820`、`Sel.Chrome:757` | 同，撤销前面多一颗裁剪（§6） |
| 当前工具的强调色底块在工具之间滑 | `Sel.Chrome:550` | 同 |
| 右段：识字 ▾、翻译 ▾、长截图、录屏、钉图 ｜ 存储 ▾ ｜ 取消、拷贝；本体 30、▾ 14 | `Sel:865`、`Sel.PickText:93` | 同；翻译、录制关着时没有它们的钮 |
| 拷贝是 28 的强调色圆、粗对勾，悬停不出底，和 ✕ 隔 4 | `Sel.Chrome:582` | 同 |
| 有键的钮提示里写键；右键改快捷键（呼吸的底 + 旁边一枚胶囊，最多等 60 秒） | `Sel.ShotKeys:41`、`Sel.ShotKeys:102`、`Sel.ShotKeys:160`、`Chrome:146` | 同（单测 `KeyTipHangsBesideTheToolbar`）；胶囊让开样式托盘，§2 第 26 条 |
| 托盘高 34、圆角 10；色点 14（选中外圈 22 的 2 宽环、整体 1.1），取的颜色一颗，吸管 | `Tray:52`、`Tray:145`、`Tray:312` | 同 |
| 三档 4 / 7 / 10；文字「A− 字号 A+」；选中的序号「− n +」 | `Tray:199`、`Tray:191`、`Tray:213` | 同 |
| 选项分段：轨道 26、里面 22；打码最后一颗「自动」 | `Tray:249`、`Tray:238`、`Tray:227` | 同 |
| HUD 菜单：行高 28、最窄 130，圆角 10；离锚点 6、左边对齐、夹在屏内 6；勾是强调色，右边键帽 | `Hud:111`、`Hud:76`、`Chrome:136` | 同（单测 `MenuHangsUnderItsButton`） |
| 录制条：GIF ｜ 系统声音、麦克风、显示点按、显示按键 ｜ 取消、开始；GIF 开着时声音那两颗灰掉 | `Sel:2441`、`Sel:2586` | 同；摄像头归 camera 块 |
| 录制条的开关换图：符号替换过渡，GIF 小标直接换；右边留 6 | `Sel:2488`、`Sel:974` | 同，新的图淡进来 0.18 秒（§6）；6 是从内圈描边里量的 |

### B11.3 标注

| 规格 | 代码 | 对没对上 |
|---|---|---|
| 选中：1 宽虚线框 [4, 3] 往外 3（线类不画框），9 的白圆手柄 1.5 环，弯曲手柄 7 | `Sel:658` | 同 |
| 矩形类四角 + 四边中点，边 < 24 不给；拖了保持按下时离手柄的距离 | `Geo:519`、`Sel:597` | 同（单测 `HandlesAndResize`） |
| 离手柄 7 以内算按在它上面，取最近的，比选区的边优先 | `Sel:534` | 同 |
| 工具十个，键 1–0（能改） | `Geo:234`、`Geo:252` | 同 |
| 第一次红色中号，荧光笔黄、打码模糊；每个工具记住上次的 | `Geo:158`、`Geo:194` | 同（单测 `StylesAreRememberedPerTool`） |
| 拖着标注时撤销、删除、复制、方向键都不响应 | `Sel:557`、`Sel:559`、`Sel:611`、`Sel:633`、`Sel:694` | 同 |
| 方向键挪选中的标注，1、Shift 10；没选中时挪选区 | `Sel:633` | 同 |
| ⌘D 复制一份往右下偏 12，序号接着编 | `Sel:611`、`Sel:626` | 同，键是 Ctrl+D |

### B11.4 角落缩略图（钉图见 B1，晾衣绳见 B2，介绍见 B8）

| 规格 | 代码 | 对没对上 |
|---|---|---|
| 每块屏 3 张，隔 10、离边 16；让位从下往上一张接一张晚 0.04 秒 | `Card:56`、`Card:582` | 同 |
| 6 秒后滑走，移开后 2.5 秒；读屏开着、正在转 GIF / 压缩的不自己走 | `Card:133`、`Card:138`、`Card:214` | 同；刚开过共享面板的多等一分钟 |
| 中间「拷贝」「存储」两个胶囊和「改标注」圆钮（只有图标）；录屏「拷贝」「转成 GIF」 | `Card:641` | 同；转文字不跟 |
| 高 < 90 或宽 < 150 只剩圆的；比 76 × 34 小什么钮都不画；≥ 120 × 84 才有四角的圆钮 | `Card:658`、`Card:689`、`Card:697` | 同 |
| 四角：关闭、钉图 / 压缩、存过的「在资源管理器中显示」 | `Card:700`、`Card:733` | 同；压缩出来的那段没有「压缩」 |
| 右键菜单的项和顺序，读屏能一个个走到 | `Card:1447`、`Card:1565` | 同；「上传并拷贝链接」归 upload 块，转文字不跟 |
| 右上角标：拷贝过的 ✓、存过的写文件夹名，从 0.4 弹到 1 | `Card:1067` | 同；伸不出卡片（§6），文件夹写资源管理器里的名字（§2 第 27 条） |
| 双击用默认程序打开；没存过的先存，再开 | `Card:1323` | 同 |
| 改标注：接着改历史里那一条，历史关着就对着这张图开；正改着别的不开，卡片留着 | `Card:1283` | 同 |
| 横扫：往右跟手、往左越拉越沉，够远或够快就接着手速滑走，不然弹回 | `Card:2119`、`Card:2254` | 同（单测 `FollowsAndFlings`）；停 0.12 秒算松手 |
| 关掉时 0.28 秒缓入滑出 | `Card:1908` | 同（单测 `EaseInStartsSlowAndEndsAtOne`） |
| 指针停够了才接 ⌘C、⌘S、Esc，移开就还 | `Card:1689`、`Card:1719` | 同，键是 Ctrl+C、Ctrl+S、Esc；录制卡没有存储 |
| 卡片多大照选区，不放大 | `CardRules:20` | 同（单测 `SizeFollowsTheSelectionAndNeverGrows`）；小截图没有下限，§2 第 14 条 |

### B11.5 截图历史窗口

| 规格 | 代码 | 对没对上 |
|---|---|---|
| 卡 168 × 112、间距 12、组间 18、四边 16 | `History:53`、`History:2051` | 同 |
| 组名吸顶，下一组顶上来时把它推走 | `History:777`、`History:765` | 同；底是页面的底色，§2 第 39 条 |
| 角标半粗、时间、命中的字多一行摘录（黄底） | `History:851`、`History:956` | 同 |
| 右边 280：预览 180、两行说明、分隔线、一列操作；没选中时收起 | `History:244`、`History:1056`、`History:1102` | 同 |
| 多选「已选 N 项」画在预览框里，下面写各几个、一共多大 | `History:1145` | 同 |
| 操作的顺序、叫法、键；存储写存到哪 | `History:1266` | 同；钉图是单键 P（§2 第 38 条），上传归 upload 块 |
| 换选中时把那张滚进视野 | `History:1056` | 同；上面给吸顶的组名留出地方 |
| 搜索框里的 Esc | `History:1628` | 先清字、再回到网格，§2 第 40 条 |

### B11.6 长图标注窗口

| 规格 | 代码 | 对没对上 |
|---|---|---|
| 整屏压暗 0.68，图在正中往上 28；最宽 0.84、最高 0.78，框不小于 240 × 160 | `Long:452`、`Chrome:115` | 同（单测 `ImageBoxFitsTheScreen`）；暗底是冻下来的一帧（§2 第 36 条），很长的图按宽适配（§2 第 33 条） |
| 图外两道描边，同选区 | `Long:452` | 同 |
| 右段只有裁剪、识字 ｜ 存储 ▾ ｜（从历史开的多「完成」）取消、拷贝；识字没有 ▾ | `Long:203` | 同 |
| 栏贴在图下面正中，不跟「工具栏位置」走 | `Long:383` | 同 |
| ⌘0 适宽、⌘1 原大、⌘+ / ⌘−（打着字、选中文字时换字号）；换缩放时画面正中不动 | `Long:730`、`Long:414`、`Long:662` | 同，键是 Ctrl；Ctrl+滚轮、捏合也缩放（单测 `ZoomGoesByQuartersAndFitsTheWidth`） |
| 空格 + 拖平移；拖到边上自动滚 | `Long:662`、`Long.Canvas:588` | 同 |
| 裁剪：X 开、↩ 收下、Esc 退回；框外压暗，边角能拖 | `Long.Canvas:638`、`Long.Canvas:663`、`Long.Canvas:686` | 同（单测 `CropBoxDragsByEdgesAndStaysInside`） |
| 手柄 7 以内取最近的，缩着看时按屏幕上的大小算 | `Long.Canvas:508` | 同 |
| 打码涂黑、矩形不透明同截图；「自动」 | `Long.Canvas:882`、`Long.Canvas:897` | 同；识的是整张，§2 第 34 条 |
| 出图等自动打码做完，忙时栏变淡；从历史开的把标注写回那一条 | `Long:904`、`Long:957`、`Long:1104` | 同 |
| 「完成」只存回历史、不出图；「识字」全部拷走 | `Long:985`、`Long:1010` | 同 |
| Esc 一层层退；改过的要按两下、没改过的一下就关 | `Long:838`、`Long:864` | 同；画了又撤掉的不算改过，§2 第 37 条 |
| 改过的那张不被别的顶掉，提到前面说一声 | `Long:313`、`Long:353` | 同 |

### B11.7 出图、存不成、录不了屏

| 规格 | 代码 | 对没对上 |
|---|---|---|
| 先记历史再写剪贴板 / 存文件；没拷成、没存成、点了取消，图都还在历史里 | `Session:716`、`Session:747`、`Session:864`、`Session:894`、`Session:987` | 同；框选、上次区域、长截图各处 |
| 成了才在角标上说，历史里那一条记上存到哪 | `Session:728`、`Session:771`、`Session:782` | 同 |
| 另存为：遮罩先收、只放快门声、不飞卡片，存好出一条「已保存」 | `Session:758`、`Session:763`、`Session:764` | 同 |
| 标注窗口的另存为：先把标注回写历史、收掉再问 | `Long:1070`、`Long:1112` | 同；历史关着时照旧开着问，§2 第 43 条 |
| 存盘框在最前面，关掉以后前台还给原来的程序 | `Screenshot/ScreenshotOutput.cs:339`、`Screenshot/ScreenshotOutput.cs:349` | 同；开在截的那块屏上。「最前面」要等 calm 那块把隐藏窗口改成置顶的 |
| 存不成：改放进剪贴板，警告里带原因；没有写权限的快速保存给「更改保存位置」 | `Screenshot/ScreenshotOutput.cs:273`、`Screenshot/ScreenshotOutput.cs:301`、`Screenshot/ScreenshotOutput.cs:327` | **不一样**：没有「打开系统设置」，§2 第 42 条 |
| 录不了屏的三种说法 | `Session:631` | 同 |
| 按 R：先看画没画标注，再问录不录得了；切不了时提示音 + 顶部提示 + 播报，截图留着 | `Session:590`、`Sel:722` | 同；多一句「录屏在 设置 › 通用 › 功能 里关着」（那时本来没有这颗钮） |
| 开始录时再问一次：录不了收起遮罩、出警告提示 | `Session:663` | 同 |
| 选区短边不到 64 不开始；录过的区域记成上次区域；压着的角落卡先收 | `Session:657`、`Session:671`、`Session:681` | 同 |
| 「关闭全部钉图」说几张 | `Pin:1734` | 同 |
