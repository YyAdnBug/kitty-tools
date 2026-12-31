# Kitty Tools Windows 版：第六十三版方案（PLAN-v62「shot」块：截图的框选、标注）

2026-12-31。总方案 `PLAN-v62.md`；规格 `reference/mac-0.12.1/shot.md`；清单 `reference/mac-0.12.1/points/shot.txt`（139 行，全部在 §7）。
**状态：在 Mac 上写的，一行没编译、没跑单测、没上机。** 分支 `claude/win-v62-shot-1faff6`，交接 R357–R366 和 §8，手测 4300–4379（用完了）。
2026-12-31 补：各块合进 `claude/win-v62` 之后，用户定「触控板触感」要做，写在 §8（岛、缩略图、截图一起接），底子是合并后的 `f6bafcb1`。
同日第二轮：接上别的块的话、改掉复查找到的问题、跟上 mac 当天中午的 `dd4e9b07`，逐条在 §9。
同日第三轮查漏：没截成、没编成、取色没拷成都说一声，抓屏等 5 秒，样式托盘的影子跟着滑，在 §9.1。

- 路径相对 `windows/`；没写目录的在 `KittyTools/Screenshot/`，`Core/` 指 `KittyTools.Core/`，「遮罩」= `SelectionOverlayWindow*.cs`（`.Frame.cs` 这类是它的分部）。对照的 mac 是 `41cd47d1`。
- **设置同步表：Shared +1（`haptics`，§8）、C 组 +0**，没有要迁移的；新设置行一个：设置 › 通用 › 高级「触控板触感」。`ScreenshotPasteApps`（贴过哪几个程序）、`RecordingLastRegion`（录屏上次框的区域）是这台电脑自己的状态，不导出、不同步（mac 同）。
- 新全局动作两个：`scrollScreenshot`「长截图」、`pickColor`「取色」，默认不设键（要 settings 补图标，§3.9）。截图时的键多一个 `paste`（V）。
- 临时热键号没用（983–986 空着）。`NativeMethods.txt` 没加东西（P/Invoke 写在类里）。英文写在 `L10nTable.Shot.cs`，别的句子 `L10nTable.Mac.cs` 都有。
- 第三轮在别的块的文件里动了：input 的 `Shell/Motion.cs`（`SlideFrom` 尾上一个可选参数 `speed`）和 clip 的 `Motion.clip.cs`（一处 `cref` 跟着改）；新文件 `Core/TimeLimit.cs`、`KittyTools.Tests/TimeLimitTests.cs`（3 条）。
- 新文件：`SelectionOverlayWindow.WindowGroup.cs`（一次截几扇窗口）、`.Paste.cs`（贴进 App 的钮和菜单）、`ShotPaste.cs`（切过去、按 Ctrl+V）、`StylePanel.cs`（更多样式）、`ShotCursors.cs`（手形光标）、`BarShade.cs`（栏的影子）、
  `Core/TextRow.cs`、`Core/WindowGroup.cs`、`Core/ShotPasteRules.cs`、`App/MotionScreenProbe.Shot.cs`、`KittyTools.Tests/PlanV63ShotTests.cs`（23 条，期望值照 mac 的单测）。
- 第二轮在别的块的文件里动了（都小，和 ocr、pin 正在改的那几份试合过，不冲突）：pin 的 `Clothesline.cs`、`ScreenshotCard.cs`、`ShotHistory.cs`（先起飞后拷贝，R364 下面那条）；
  ocr 的 `.PickText.cs`（`CaretPair` 拼成一颗）、`.Redact.cs`（`RefusedByRedaction` 改 internal、文件头）；input 的 `Shell/Motion.cs`（`PressScale` 尾上一个可选参数 `whole`）。
- 自己这一块以外动了：`Core/ActionSections.cs`、`App/HotKeyDefaults.cs`、`Shell/ShellRuntime.cs`（两个动作接线）、`App/MotionScreenProbe.cs`（四行）、
  归 pin 的 **`ScreenshotOutput.cs`**（「另存为点了取消」的标记，两处）和 **`Core/ShotHistoryRules.cs`**（历史里的标注多粗细、不透明度、虚线三个可选字段，旧数据照读）。

## 1. 逐条对照

| 条目 | mac | Windows 原来 | 怎么做 | R |
|---|---|---|---|---|
| 新 1 贴进 App | `9a833139` | 没有 | **照做**：钉图后面一颗钮带 ▾，键 V | R362 |
| 新 2 标注更多样式 | `14def841` `9a833139` | 三档粗细、预设色 | **照做**：任意颜色、不透明度、粗细、虚线、点线、椭圆聚光灯 | R357 |
| 新 3 按住 ⌘ 点几扇窗口截成一张 | `ffe360b4` | 没有 | **照做**，按住 Ctrl | R358 |
| 新 8 荧光笔贴着字行 | `14def841` | 随手画 | **照做**，按住 Alt 不贴 | R357 |
| 新 13 点一下边 / 角，方向键只动它 | `bd77cdb8` | 方向键挪整块 | **照做** | R360 |
| 新 41 悬停先框整颗按钮、整行、整段 | `f0d56b0a` | 停在最小那一层（按钮里的字） | **照做**，滚轮往下才是里面的小块 | R359 |
| 新 58 标注待在框里 | `f6ccface` | 能画出去，框外看得见 | **照做** | R357 |
| 新 88 另存为取消不丢图 | `cabaef73` | 历史关着时图就没了 | **照做**：提示上「拷贝」「继续标注」 | R362 |
| 新 89 放大镜让开正在拖的选区 | `cabaef73` | 只躲屏幕边 | **照做** | R360 |
| 新 90 录屏和截图各记上次区域 | `cabaef73` | 共用一份，互相顶掉 | **照做** | R363 |
| 新 91 滚轮连着换粗细并成一次撤销 | `cabaef73` | 一格一步 | **照做** | R357 |
| 旧 24 长截图、取色单设快捷键 | `4a16eba2` | 要先开截图再按 S / C | **照做**；取色用自己的放大镜（§2 第 6 条） | R363 |
| 旧 107 划词软件代发的 ⌘C 不理 | `765a21db` | 当真，截图自己拷贝收起 | **照做** | R363 |
| 旧 108 触控板轻点两下按住拖 | `765a21db` | 第二下一按就当双击，图直接拷走 | **照做**：没拖开、松手才算双击 | R360 |
| 旧 122 透明的全屏悬浮窗不挡单击 | `cabaef73` | 单击只选得中整块屏 | **照做**，时机不同（§2 第 8 条） | R363 |
| 旧 122 快门声不卡 | `cabaef73` | 在界面线程上放 | **照做** | R363 |
| 遮罩盖到别家更高的窗口上面 | `cabaef73`（`coverLevel`） | 最顶层窗口、出来时排到最前 | 核过，不改：Windows 没有 mac 那种层级数字，同是最顶层时后排上来的在上面 | — |
| 触控板触感 | `Shell/Haptics.swift` | 没有，写成「没有接口」 | **照做**（§8，用户 2026-12-31 定） | §8 |
| ▾ 和它的本体拼成一颗钮 | `dd4e9b07` | ▾ 宽 14、圆角 12，悬停底两头尖 | **照做**：`CaretPair` 一处，截图工具栏四处和长图标注都走它 | R364 |
| 窄栏的底浅一档 | `dd4e9b07`（只在 macOS 26 起） | 和菜单一样浓 | **照做**（§2 第 12 条） | R364 |
| 没截成、没编成、取色没拷成 | `ScreenshotController`、`SelectionView+Output` | 一声不吭 | **照做**：各说一句，还能重来的把遮罩留着 | §9.1 |
| 抓屏卡住 5 秒就不等了 | `ScreenCapture.within` | 没有时限 | **照做** | §9.1 |
| 每处动画和操作 | `41cd47d1` | — | 逐处对，改掉的在 §7 | R359–R366 |

**不跟**：录屏时在画面上画（rec）；截图翻译、识字、打码的改动（ocr）；快门声走提示音服务（`NSSound` 的事）；⌃ 点 = 右键（Windows 没有这个习惯，Ctrl 归一次截几扇窗口用）。

## 2. 替用户定的

1. **一次截几扇窗口按住 Ctrl**（mac ⌘）。Ctrl 本来是十字准线，点了第一扇窗口后准线收起（mac 的 ⌘ 也是这样两用）。
2. **悬停的洞改成滑过去**：0.1.0 时用户定过「洞直接跳」。这一轮的要求是动画逐处照 mac，所以推翻那一条；不喜欢滑的话把 `.Frame.cs` 的 `MoveHole` 里 `GlideSpring` 换成 null 就回去了。
3. **单击一扇窗口出的图，画面用冻结的那一帧**，只有被别的程序盖住的几块换成单独抓的（原来整张重抓，菜单、悬停态会没）。画了标注的整窗也按窗口形状、带阴影（mac 同）。阴影的数留着 Windows 原来的（四周 32、往下 6、模糊 12、0.4）。
4. **贴进 App 记的是 exe 名**，最近 5 个；名单里没有资源管理器（mac 没有访达，一个道理）、没有我们自己。程序以管理员身份运行时系统不让普通程序替它按键，只提示「已拷贝，按 Ctrl+V 粘贴」。
5. **按 Ctrl+V 之前认「剪贴板还是不是我们的」看主人，不看序号**：剪贴板里的图是用到才画的，被别的程序读走时序号会变。
6. **「取色」用冻结帧 + 自己的方形放大镜**：Windows 没有给程序用的取色器（mac 是系统那个圆的）。不压暗、不认窗口，点一下拷贝，Esc 取消；按截图里取色的键 C 同样认。
7. **手形光标自己画**：Windows 的系统光标里没有张开的手和握着的手。大小跟着屏幕缩放和系统的「鼠标指针大小」。
8. **透明的全屏悬浮窗，等遮罩出来以后再查**（mac 和冻结一起）：在 Windows 上单独抓一扇窗口要几十到几百毫秒，不让截图等它。查完之前那一瞬单击仍会选中整块屏。
9. **鼠标指针只带进截图**：开着「截图带上指针」时，识字、截图翻译、录屏的框选不带（mac 同，原来都带）。
10. **取消时淡掉的前提是键盘还得回去**：原来那扇窗口已经不在了，遮罩当场收，不拿着键盘慢慢淡。
11. **正改着宽高、取着色时按右键只退这一步**（收下数字 / 不取色了）；mac 两种都直接回待选、选区没了。留着 Windows 原来的，不容易误伤选区（复查 9）。
12. **窄栏浅一档照 macOS 26 的数**：工具栏、录制条、样式托盘的着色和亮度各乘 0.70 / 0.82，托盘没选中的字 0.60 → 0.80；开着高对比度不调浅。
    菜单、译文卡片字多，照旧。尺寸胶囊也照旧：它在 Windows 上是平的底、没有模糊，再浅数字就看不清了。

## 3. 交接

**先核对编译**：静态检查脚本没有新问题。最可能断的地方：`ShotCursors.cs` 的 `CreateFromHCursor`（自己按 vtable 调 `IInputCursorStaticsInterop`）和 `CreateIconIndirect`；`.WindowGroup.cs` 的 `CanvasGeometry` 合并和 `async` 里的位图；
`.Drag.cs` 的 `DragBy` 元组多了一项 `Held`；`StyleTray.Actions` 尾上加的可选参数；遮罩里新加的三个 `LibraryImport`（`GetWindowLongW` / `SetWindowLongW` / `SetLayeredWindowAttributes`，同 `PinWindow`）。

- **R357 标注**（`Core/AnnotationGeometry.cs`、`Core/AnnotationDocument.cs`、`Core/TextRow.cs`、`Annotation.cs`、`StyleTray.cs`、`StylePanel.cs`、`.Style.cs`）。更多样式是装在 `HudMenu` 里的五条滑杆：拖着只改样子，松手记一步撤销。
  **核对**：① 半透明的箭头、带影子的线，叠着的地方不更深；② 4K 上拖色相滑杆不卡（每下重画整层标注）；③ 旧的截图历史里的标注照样打得开。
- **R358 一次截几扇窗口**（`Core/WindowGroup.cs`、`.WindowGroup.cs`、`WindowShadowShot.cs`）。单击选中一扇走同一条出图。
  **先核对**：单独抓的那张和 DWM 报的边框差不差超过 2 像素（`Matches`）：差得多就一直用不上，被盖住的地方会露出盖着它的窗口。日志 `screenshot.window-shape` 那一行的 `patched` 是换上了几块，`size-mismatch` 是差太多没用上。
- **R359 悬停**（`Core/ElementLayers.cs`、`ElementFinder.cs`、`.Frame.cs` 的 `MoveHole` / `HoleNow`）。洞和悬停框是同一个形状，从正画着的样子接着滑。网页的树在 0.4 / 1.2 / 2.5 / 5 秒各重读一次。
  **核对**：`--element-probe` 过；浏览器、资源管理器、设置里各停一停，先框的是整颗按钮、整行。
- **R360 按下和拖**（遮罩的 `OnPointerPressed` / `UpdateDrag` / `OnPointerReleased`、`Core/SelectionChrome.cs` 的 `Nudged` / `MagnifierSide`）。
  **核对**：触控板轻点两下、第二下按住拖，要在真触控板上试。
- **R361 光标**（`ShotCursors.cs`、`CursorNow`）。**先核对**：两只手在 100% / 150% / 200% 上清不清楚、热点准不准；做不出来时退回四向箭头，日志有 `shot.cursor-failed`。
- **R362 贴进 App、另存为取消**（`ShotPaste.cs`、`.Paste.cs`、`Core/ShotPasteRules.cs`、`ScreenshotSession.SaveAsCancelledAsync`）。
  **先核对**：微信、Slack、Word、浏览器的输入框各贴一次；切过去最多等 2 秒、每 40 毫秒看一次、连着三次在前台才按。
- **R363 快捷键和几处边角**（`ScreenshotSession.Start(mode, autoScroll, picksColor)`、`DropIfClearAsync`、`IsStrayCopy`、`ShotFeedback`、`LastRegion`）。
  **核对**：代发的 Ctrl+C 要装一个划词软件试；透明悬浮窗用语音输入类的工具试，没有就看日志 `screenshot.clear-window-dropped`。
- **R364 栏、提示、焦点环**（`BarShade.cs`、`.Chrome.cs`、`.Drag.cs`、`HudMenu.cs`）。影子画在画布上、栏是 XAML，两边用同一条曲线各走各的。**先核对**：慢放看影子和栏是不是一起长、一起淡，差一帧看不出来，差两帧就看得出。
  **▾ 拼成一颗**（`SelectionOverlayWindow.CaretPair`）：圆角只在外面两头；整对垫半份悬停底，指着的那半自己再叠半份；按下缩整对（`Motion.PressScale` 的 `whole` 按下那一刻现问是不是在一对里）。
  **先核对编译**：`Dress` 里 `button.Parent is StackPanel { Tag: PairTag } pair ? pair : button` 靠目标类型推断成 `FrameworkElement`。
  **窄栏浅一档**（`HudMaterial(bar: true)`）：亚克力的两档本来就是估的，真机上压在白网页上看字和图标清不清楚，不够就把那个 0.70 调回去。
- **先起飞后拷贝**（第二轮，PLAN-v65 §3.9 ②；`ShotFeedback.DeliverAsync`、`ScreenshotSession.CopySelectionAsync` / `StoreAsync` / `StartLast`、`Clothesline.StoredAsync`、`ScreenshotCard.ShowOutcomeAsync`）。
  遮罩一收就响快门、卡片起飞，同时拷贝 / 存储；落到了、也拷好了（后到的那个）才弹角标、托盘图标弹一下（PLAN-v74 §3.9）、开始计时；没成的卡片停 0.9 秒滑走、绳子上的取下来。关了动画效果、录着屏时不飞，照旧拷好了才出卡片。
  画了标注的图要先编没画标注的那张，历史的编号、来源就先占好（`ShotHistory.Reserve`）：绳子和文件名里的「App」当场就查得到，所以不用再传 PLAN-v65 说的 `app` 参数。
  带阴影边的窗口截图按整张图的大小起飞、排卡片（`WindowShadowShot.Framed`），钉回去认阴影边的那条仍拿没外扩的框。
  **核对**：4K 整屏拷贝，遮罩收起到卡片动起来比以前短；存储失败时提示和卡片都对。编码还在起飞之前（`ponytail`）。
- **R365 取消时淡掉**（`ScreenshotSession.Cancel`、遮罩的 `CloseFading` / `EndLeaving`）。先把键盘还给原来的窗口，再把遮罩变成分层窗口、整扇透明度 0.15 秒匀速降到 0；从取消那一刻起点按漏给底下。
  **先核对**：① 加上分层样式那一帧不黑、不白、不闪（钉图是同一招，没设「不进截图」，应该没事）；② Esc 之后马上打字，字进原来的程序；③ 两块屏一起淡；④ 0.15 秒内又按截图，冻结帧里没有半截遮罩。①不行就把 `Cancel` 改回直接 `Finish()`，别的不动。
- **R366 自检**：`--motion-screen-test=<目录>` + `KITTY_MOTION_ONLY=shot`，11 段 `shot-01`–`shot-11`，约 15 秒，期望值在 §4 末尾。合成的冻结帧、两扇假窗口，不抓桌面。

### 3.9 给别的块

写给别的块的话，第二轮逐条回代码看过对方接了没有（2026-12-31 14 点，看的是各自工作树里的样子，有的还没提交）。

**还要接的**：

- **settings**（三行，都是图标，不接也能用、只是图标不对）：`HotKeyGlyph` 加 `HotKeyActions.ScrollScreenshot => Glyphs.LongScreenshot`、`HotKeyActions.PickColor => Glyphs.Eyedropper`
  （现在落到最后一行，都是截图的图标；快捷键页、速查表、托盘菜单、主界面都走它）；`SettingsWindow.ShotKeys.cs` 的 `ShotKeyGlyph` 加 `"paste" => Glyphs.OpenInNewWindow`（现在是键盘图标）。
- **ocr**：
  1. `LongAnnotateWindow.cs:594` 收起工具那一下换成 `SelectionOverlayWindow.ShrinkChip(_toolChip)`（mac 0.12 秒 easeIn，复查 6）。
  1b. 同一个文件 649 行：换工具时托盘的影子没跟着滑，连着换会先跳到上一次的终点（截图遮罩这边补了，§9.1）。换成
     `var (dx, dy, speed) = _trayShade.Slide(oldFrame with { Width = oldWidth }, _trayFrame);` 和 `Motion.SlideFrom(_tray, dx, dy, MotionCurve.Settle, speed);`，下一行 `WidthFrom` 不动。
  2. 长截图面板的「存储」和 ▾（`ScrollPreviewPanel.cs` 约 143–156 行）换成 `SelectionOverlayWindow.CaretPair(save, saveMenu, _ => ToggleSaveMenu(save, saveMenu))`，宽、字号、颜色那几行都省了（mac `dd4e9b07`）。
  3. 译文卡片上 24 的小钮圆角用 6（control），不是 12：12 画出来是个圆（同一个提交）。
  4. `TranslateOverlayShot` 你那边正在删，我没动，免得撞。
- **pin**：① 钉图 22 的圆钮，悬停底的圆角和圆钮同心（mac `dd4e9b07`，11 减去材质内缩 0.5）；
  ② 识字拷贝完换 `TextProofWindow.NotifyCopied`（PLAN-v64 §3.9「shot / pin」，`ShotHistoryWindow.cs`、`PinWindow.cs` 都是你的）；
  ③ 你的 `Clothesline.cs`、`ScreenshotCard.cs`、`ShotHistory.cs` 我动了哪几处看 §3「先起飞后拷贝」，和你工作树里的改动试合过，不冲突。
- **主会话**：
  1. **触控板触感做了**（§8）。`PLAN-v65.md`（第 373 行）、`PLAN-v67.md`（第 195、204、242 行）、`PLAN-v73.md`（第 284 行）里「Windows 没有接口」「mac 独有」的说法都不对了，做不到的条数各减一；要改的 MAC-DIFF 在 §6。
  2. `Motion.PopScale`（1 → 1.28 → 1，总方案记在 shot 名下）截图里没人用，只有 `Shell/NoticeShelf.cs`（island）那一处；island 换掉以后可以删。

**对方已经接了的**：ocr 的更多样式、`ShotCursors`、`BarShade`、「和密钥」、点一段看原文的手指；代发的 Ctrl+C、长图标注另存为取消在它工作树里。settings 的速查表三行。launch 的「长截图」「取色」在它工作树里。island 的快捷动作没有这两个（mac 也没有）。

**别的块留给 shot 的**：

| 谁 | 说什么 | 结果 |
|---|---|---|
| ocr（PLAN-v64 §3.9）1、2 | 合并脚本、`after-shot` 补丁 | 主会话合的时候跑过了，回代码看过：更多样式、荧光笔贴字、`Annotation.Cover` 都在 |
| ocr 3 | 它在我的文件里加的都留着 | 九处逐个查过，都在；`ForgetInterruptedTranslation` 没有残留 |
| ocr 4 | 可以删的旧件 | 删了 `SelectionChrome.CardMinWidth`、`TranslatedHint` 和它的三条断言。`AnnotationDocument.RestyleSelected` 只剩单测在用，留着（规矩是不删测试） |
| ocr 5 | 打码识着字时存储、另存为、钉图、上传不出图 | **做了**：响一声、说「正在打码，稍等再出图」（`.Redact.cs` `RefusedByRedaction`）。拷贝和贴进 App 接在 `ScreenshotSession.CopySelectionAsync`，存储和另存为接在 `SaveSelectionAsync`，钉图接在遮罩 `PinSelectionAsync`，识字、翻译在 `.PickText.cs`（ocr 接的）。上传在截图里没有单独的钮，只跟在拷贝、存储成了之后，前面挡住了就到不了。`SelectionPngAsync` 里的等待留作兜底 |
| ocr「shot / pin」 | `NotifyCopied` | 两处都在 pin 的文件里，见上 |
| pin（PLAN-v65 §3.9）① | 存储、另存为传 `app` | **不用传，结果一样**：图一编好、开始存之前就按图记下来源（截图 `ShotHistory.Reserve`，长截图 `ShotHistory.RecordAsync` 开头那几句；历史关着也记），存的时候 `AppFor` 当场查得到。进遮罩时就没拿到来源的，传了也是 null，照样看这会儿的前台（mac 同）。逐条路走了一遍，真漏的是**另一条**：历史关着、长截图点「标注」时那扇窗口正改着别的图，这张存进文件夹时没记来源，**补了**（`CompleteScrollingAsync`） |
| pin ② | 先飞、拷好了再出角标 | **做了**，§3「先起飞后拷贝」 |
| input（PLAN-v74 §3.9） | 卡片落地 `Tray.Pop()` | **做了**，和角标同一下。角落卡在 `ScreenshotCard.ShowOutcomeAsync`（截图、录屏、录音都从这里过）；晾衣绳在 `Clothesline.cs` 两处：落到时已经拷好的当场弹，后拷好的在 `StoredAsync` 弹。转成 GIF、压缩、剪出来的不弹（不是飞过去的，mac 同） |
| rec、settings（PLAN-v66、v73 §3.9） | 告知两句 | 不用改 |
| input（PLAN-v74 §3.9） | 收起时整扇淡出用 `PanelStandIn.Cover` | shot 没有要接的窗口。它点名的 `PinWindow`、`ScreenshotCard`、`ClotheslineCard`、`Clothesline`、`ShotHistoryWindow` 都归 pin；遮罩取消时已经整扇淡（遮罩 `CloseFading`，R365），出图当场没（mac 同），延时截图是提示条。「截图开始前要藏起来的不给」也守着：开始抓屏前 `EndLeaving` 把还在淡的遮罩当场收掉 |

## 4. 手测（4300–4379，写法照 `HANDTEST.md`；都**没测**）

慢放：手机 240 帧拍屏，或者录屏后逐帧看。标 ★ 的先走。

### 进出和悬停

4300. ★ **进来**：按截图 → 屏幕约 0.15 秒变暗一点，顶上的提示从下面浮上来，3 秒后淡掉。**慢放看**：变暗是匀着的，不是一下子暗；提示不冲过头。
4301. ★ **取消淡掉**：不框、直接按 Esc → 整屏约 0.15 秒匀着亮回来，不是一下子。框了以后右键、再右键，点 ✕，Ctrl+W → 一样。**慢放看**：没有黑的、白的、空的一帧，工具栏跟着一起淡。
4302. ★ **取消后马上打字**：在记事本里打字、按截图、按 Esc、紧接着打字 → 一个字都不丢。取消那一刻马上点下面的窗口 → 点得到。
4303. **出图当场没**：拷贝、钉图、存储 → 遮罩当场没，不淡。
4304. **连着按**：Esc 后马上再按截图 → 新的一张里没有上一次的暗色和工具栏。
4305. ★ **洞滑过去**：指针从一扇窗口移到另一扇 → 亮的那块连着粉框滑过去、同时改大小，约 0.35 秒停；快速来回移 → 从半路接着滑，不跳。从桌面移到窗口上 → 从指针那一点长出来；移回桌面 → 缩回指针那里。
4306. ★ **先框整颗**：指针停在按钮的字上 → 框的是整颗按钮；列表里的字 → 整行；网页一段话 → 整段。滚轮往下一格 → 里面的字；往上 → 外面一层，最外是整扇窗口。读屏念「按钮 120 × 32」这样的。
4307. **网页慢慢读出来**：刚打开的网页上马上截图、停在一颗按钮上 → 一两秒内框从整扇窗口滑到那颗按钮，之后不乱跳。
4308. ★ **单击选中**：悬停在一扇窗口上单击 → 八个手柄从左上角起一个接一个弹出来，紧接着工具栏长出来。**慢放看**：手柄隔 15 毫秒一个，冲过头一点点；工具栏的影子和栏一起长、一起浓。
4309. **减弱动态效果**：系统关了动画效果 → 洞直接换，手柄、提示、放大镜只淡入，取消当场没。

### 框、边、放大镜

4310. ★ **点一下边**：框好以后点一下右边（不拖）→ 右边一直加粗、手柄变大；方向键 → 只有右边动，一下 1 像素，按住 Shift 10。点一下左上角 → 只动这个角。Esc → 先放开它，再按才往外退。
4311. **方向键挪整块**：没点过边时 → 挪整块，一下 1 像素。Alt + 方向键往里收、Ctrl + 方向键往外推。
4312. ★ **轻点两下按住拖**（触控板开着「轻点两下并拖动」）：框好以后在选区里轻点两下、第二下按住拖 → 选区跟着挪，不拷贝。原地双击 → 拷贝。在标注上、边上同样。
4313. **放大镜**：从右下往左上拖框 → 放大镜不压在框上，换到别的角时滑过去、接着跟手。四个角都放不下时照旧压着。
4314. ★ **光标**：选区里是张开的手，按下去就握着；工具栏空白、尺寸胶囊上也是；按住 Alt 拖标注 → 箭头带加号；边上是双向箭头，线的两端是手指；画着是十字，打字是 I 形。100% 和 150% 的屏上都清楚。
4315. **工具栏拖开、双击回去**：拖把手 → 握着的手；双击把手 → 回原处。

### 一次截几扇窗口

4316. ★ **点几扇**：按住 Ctrl，点两扇不挨着的窗口 → 两扇都亮，顶上「已选 2 扇窗口 · 松开 Ctrl 一起截」；松开 → 框住两扇，拷贝出来：中间是透明的，窗口是圆角的。
4317. ★ **被挡住的**：一扇压着另一扇的一角，只点下面那扇（按住 Ctrl 点、松开）→ 出的图里那一角是下面那扇自己的内容，不是压着它的。
4318. **去掉、点桌面**：再点一次 → 去掉那扇；点了一扇以后点桌面 → 响一声；一扇都没点时点桌面 → 照旧截整块屏。
4319. **标注和阴影**：截两扇后画个箭头跨过空隙 → 箭头完整；开着「窗口截图带阴影」→ 整张外面有影子。单击截一扇、画标注 → 也带阴影，截图历史里还能改这些标注。
4320. **改了框**：截两扇以后拖一下边 → 变成平常的矩形，空隙里是桌面。

### 标注

4321. ★ **更多样式**：选箭头，点托盘上三条滑杆那颗 → 出来五条滑杆：色相、饱和度、亮度、不透明度、粗细。拖 → 选中的标注跟着变，颜色点也变；松手后 Ctrl+Z 一次 → 回到拖之前。下次选箭头 → 还是这个样子。
4322. **半透明**：不透明度拖到 50% → 箭头的头和杆叠着的地方不更深。
4323. ★ **虚线、点线**：矩形、椭圆、箭头、直线各画一条 → 段数正好、角上不断开，箭头的头是整个的。再点一次「虚线」→ 实线。填充选「不透明」→ 两颗钮灰掉。
4324. **椭圆聚光灯**：聚光灯选「椭圆」→ 亮的是椭圆。
4325. ★ **待在框里**：从选区中间往外拖画矩形 → 停在边上，线是整条的；按住 Shift 画斜线 → 方向不变、变短。把画好的往外拖 → 至少留一小截在里面。选区拖小 → 外面的不显示、也点不中；拖回来 → 一点不少。
4326. ★ **荧光笔贴字**：选荧光笔，指针放到一行字上 → 光标是和字一样高的竖条；横着划 → 一条直的、正好盖住这一行。按住 Alt 划、斜着划 → 照旧随手画。空白处 → 照旧。
4327. ★ **滚轮换粗细**：选中一个箭头，滚轮连着拨五格 → 越来越粗；Ctrl+Z 一次 → 回到最开始。
4328. **打着字按右键**：打了几个字、在图上按右键 → 字还在、还能接着打，顶上「有标注时右键不清空 · Esc 退出」。一个字没打就按右键 → 回到待选。
4329. **旧历史**：截图历史里升级之前标过的图 → 打开标注都在、样子没变。

### 贴进 App、另存为

4330. ★ **第一次**：开着微信（或别的聊天程序）和浏览器，框好点工具栏「贴进 App」（或按 V）→ 弹出「贴进哪个 App」，每行有图标；选一个 → 遮罩收起、切过去、图贴进输入框。
4331. ★ **第二次**：再截一张 → 那颗钮变成那个程序的图标，点一下直接贴；▾ 能换别的。
4332. **没贴成**：目标程序以管理员身份运行 → 切过去、提示「已拷贝，按 Ctrl+V 粘贴」，自己按得进去。那个程序关了 → 钮变回通用图标。
4333. **排法**：贴过的在最前，再是屏幕上从前到后的窗口，最小化的在后；没有我们自己和资源管理器；最多 8 个。
4334. ★ **另存为取消**：关掉「保留截图历史」，截一张、另存为、点取消 → 顶上「没有另存 · 没记进截图历史，不拷贝就没了」，「拷贝」拷得到，「继续标注」接着画。历史开着时说「这张图在截图历史里」。

### 快捷键和别的

4335. ★ **长截图快捷键**：设置 › 快捷键给「长截图」设一个 → 按了框一块，松手直接开始长截图；框得太矮 → 说为什么，留在那里让你拖高。
4336. ★ **取色快捷键**：给「取色」设一个 → 屏幕不暗，指针边上放大镜和色值，点一下 → 拷贝 #RRGGBB、提示上有色块；Esc → 取消。
4337. **各记各的**：录屏框一块，再截图按 D → 是上次截图的那一块；录屏里按 D → 是上次录的那一块。
4338. ★ **代发的 Ctrl+C**：开着划词软件，截图框一块松手 → 遮罩还在，不自己拷贝收起。自己按 Ctrl+C → 照常拷贝。
4339. **透明悬浮窗**：开着铺满屏幕的语音输入 / 自动化工具 → 截图时单击窗口 → 选中的是那扇窗口。
4340. **快门声**：蓝牙耳机刚唤醒时截图 → 遮罩收起不卡。
4341. **带指针**：开着「截图带上指针」→ 截图里有指针，识字、截图翻译的图里没有。

### 动画慢放

4342. ★ **样式托盘**：选工具 → 托盘从那颗工具按钮下面长出来，影子一起；换工具 → 托盘滑到新位置、改宽，不闪；再点一次 → 0.1 秒淡掉，影子一起淡。
4343. **当前工具的底**：第一次选 → 从 0.6 弹出来；换 → 滑过去；取消 → 缩回去淡掉。
4344. ★ **拖选区时栏让开**：拖边 → 工具栏在原地淡掉，不跟着跑；松手 → 从新位置长出来。
4345. **悬停底**：指针扫过一排按钮 → 灰底一颗颗淡进淡出（0.1 秒）；▾ 菜单里的行当场换。按下按钮 → 缩到九成，松手弹回。
4346. **菜单**：点 ▾ → 从按钮那边长出来，影子一起；点外面 → 当场没。
4347. **改尺寸**：点宽的数字 → 框外面有一圈淡淡的强调色光。
4348. **H 藏起栏**：按 H → 栏和影子一起淡掉；再按 → 长回来。

### 自检、合并后

4349. ★ **逐帧自检**：`KITTY_MOTION_ONLY=shot` 跑 `--motion-screen-test`，11 段对着下面的期望值看；`--element-probe` 跑一遍。
4350. **多屏**：两块屏（100% + 150%）上走 4301、4305、4316。
4351. **跨屏选区**：一个选区跨两块屏，拷贝、取消各一次 → 两块屏一起淡。
4352. **内存**：连着截十次、取消十次 → 内存回到差不多的数（取消时冻结帧等淡完才放）。
4353. **英文界面**：更多样式、贴进 App、几扇窗口的提示都是英文。
4354. **高对比度、关掉透明效果**：栏、托盘、滑杆看得清。
4355. **长图标注**：打开一张长图标注 → 工具栏、托盘照旧能用，「更多样式」、荧光笔贴字和截图里一样。
4356. **录屏框选**：录制条、摄像头小窗照旧；取消时小窗也收。

### 触控板触感（§8）

要 Windows 11 24H2 起、带触感的触控板（Surface 那种按下去是震出来的）或带触感的鼠标；没有的只走 4362、4363。

4357. ★ **截图吸附**：框选时慢慢拖到一扇窗口的边、屏幕边 → 参考线出来的那一下，触控板轻轻一下；贴着边走不再震，换到另一条边再震一下；离开不震。拖边、拖角同样。
4358. **扫得快**：一下子扫过好几扇窗口 → 不会嗡嗡连着震。拖着不动、只按 Shift → 不震。
4359. **缩略图**：两指往右推角落缩略图，推过松手就走的地方 → 一下；退回来 → 又一下。指针已经离开卡片、还在推时也看一次。
4360. ★ **刘海岛**：两指左右滑切歌 → 一下，比吸附那下实；停上去或点开卡片 → 一下；往上推过一半 → 一下，退回来又一下；进度条拖到最左、最右 → 一下，停在那头不再震。
4361. **关掉**：设置 › 通用 › 高级关「触控板触感」→ 上面都不震；打开当场就有。
4362. ★ **没有触感的电脑、Windows 10**：上面每一步都照常，不慢、不报错；日志最多一行 `haptics.unavailable`。
4363. **同步**：两台电脑开着设置同步 → 关掉它，另一台（包括 Mac）跟着关。

### 第二轮（复查、先起飞后拷贝、▾）

4364. ★ **先起飞后拷贝**：4K 整屏截一张、拷贝 → 遮罩一收卡片就起飞，落定时角标 ✓ 弹出来，托盘图标跟着弹一下；马上去粘贴 → 贴得到。存储、截取上次区域、长截图各一次，一样。
4365. **没存成**：把截图文件夹设到一个拔掉的 U 盘，截一张、存储 → 顶上说为什么没存成，角落那张卡停一下自己滑走，晾衣绳上的那张取下来，不出角标。
4366. ★ **带阴影的窗口截图**：开着「窗口截图带阴影」，单击截一扇窗口、拷贝 → **慢放看**起飞第一帧窗口不缩、底边不被裁；提示和剪贴板历史里的宽高就是贴出来那张图的宽高；从卡片上钉回去 → 不带阴影边。
4367. **马上存的文件名**：文件名规则里放上「App」，画几笔标注马上按 Ctrl+S → 文件名里是截的那个程序；关掉截图历史再来一次，也对。
4368. **录完挂绳子**：「截完放哪」选晾衣绳，录一段 → 飞上去、落定时右上角弹出文件夹角标。
4369. ★ **跨屏拖完的代发拷贝**：两块屏、开着划词软件，从一块屏拖到另一块松手 → 遮罩还在。点一下工具栏的按钮后也不自己收起。
4370. ★ **点过边再按 D**：点一下选区右边，再按 D → 新选区四条边一样粗，方向键挪整块，Esc 一次就往外退。
4371. **打码识着字**：一张满是字的 4K 图点「自动」打码，马上按 Ctrl+S、P、Ctrl+C → 各响一声、说「正在打码，稍等再出图」，遮罩还在；码打好再按 → 照常出。
4372. **翻译时按右键**：画了标注、点翻译、扫着光时按右键 → 说「有标注时右键不清空」，翻译照跑、译文照贴。
4373. ★ **减弱动态效果**：系统关了动画效果 → ▾ 菜单、更多样式当场出现，影子一起；栏、手柄、放大镜淡入 0.2 秒，慢起慢收，不是匀着的。
4374. **刚取消就截上次区域**：Esc 后马上按「截取上次区域」的快捷键，连做五次 → 图里都没有半透明的暗色和工具栏。
4375. ★ **▾**：指着「存储」→ 它和 ▾ 是一整颗圆角的底，「存储」亮、▾ 淡一档；移到 ▾ → 反过来，▾ 右边是圆的、不是尖的。按下哪一半都整颗一起缩。识字、翻译、贴进 App、长图标注的存储同样。
4376. **▾ 改键**：右键「存储」改它的键、等新键时 → 呼吸的强调色底左边圆、右边直，和 ▾ 接得上。
4377. **窄栏浅一档**：选区拖到满屏，让工具栏、样式托盘压在白网页上 → 比 ▾ 菜单看得出透一点，图标、托盘里没选中的字都看得清；开高对比度 → 和菜单一样浓。
4378. **收起工具**：再点一次当前工具 → 它的底 0.12 秒缩到六成、淡掉，先慢后快；**慢放看**不是一下子缩下去再慢慢淡。

### 第三轮（查漏）

4379. ★ **没成的都说一声，换工具时影子跟着**：① 让一个小程序一直占着剪贴板（`OpenClipboard` 不关），截图里按 C 点一下取色 → 说「没能复制 · 剪贴板被别的程序占着，稍后再试」，遮罩还在；放开以后再点 → 拷贝成功、收起；
   ② 截一次，再按「截取上次区域」，一块屏和跨两块屏各一次 → 照常出图；③ 「箭头」「文字」来回快按 → **慢放看**样式托盘和影子一起滑、一起变宽，连着按时不跳。

**逐帧自检的期望值**（`KITTY_MOTION_ONLY=shot`；弹簧的数按 `Core/SpringEase` 同一个公式算的）：

| 段 | 看什么 |
|---|---|
| `shot-01-enter` | 亮度从 1 匀着降到 0.82，0.15 秒 |
| `shot-02-hover` | 粉框从指针那一点长到左边那扇：0.07 秒到一半、0.14 秒到九成，冲过头不到 0.2%，约 0.35 秒停；洞外 0.12 秒从 0.18 深到 0.45 |
| `shot-03-glide` | 粉框和亮的那块一起从左边滑到右边，时间同上；中间每一帧都是一个完整的圆角框 |
| `shot-04-desktop` | 缩回指针那一点，时间同上；洞外 0.12 秒变回 0.18 |
| `shot-05-pick` | 八个手柄从左上顺时针依次 0 → 1，隔 15 毫秒；每个 0.14 秒到九成、冲过头约 3%；第 40 毫秒起工具栏 0.94 → 1、往上 8 收到 0，0.12 秒淡入，影子同步 |
| `shot-06-tray` | 托盘从箭头那颗按钮长出来：0.9 → 1、6 → 0，0.16 秒到九成；工具的底 0.6 → 1 |
| `shot-07-switch` | 托盘的位置、宽和影子一起变，0.15 秒到九成、不冲过头；工具的底滑到打码那颗 |
| `shot-08-tray-leave` | 0.10 秒淡掉，位置不动，影子一起 |
| `shot-09-bars-leave` / `-10-bars-back` | 同 08 / 同 05 里工具栏那一半 |
| `shot-11-cancel` | 整块区域（压暗、粉框、栏）一起匀着淡回底板，0.15 秒；没有黑帧、白帧 |

## 5. 更新日志建议（0.8.0）

| type | 中文 | English |
|---|---|---|
| feat | 截完一键贴进聊天、文档：工具栏上点「贴进 App」或按 V，自动切过去贴好，下次点一下就是上回那个 App | Paste a screenshot straight into a chat or document: click Paste into App on the toolbar or press V. It switches over and pastes, and remembers the app for next time |
| feat | 按住 Ctrl 点几扇窗口，松开就一起截成一张，窗口之间是透明的，被挡住的地方也是完整的 | Hold Ctrl and click several windows, then release to capture them in one image, with transparent gaps and no covered-up parts |
| feat | 标注能调任意颜色、不透明度和粗细，矩形、椭圆、箭头、直线能画虚线和点线，聚光灯多了椭圆 | Give annotations any color, opacity, and thickness, draw dashed or dotted rectangles, ellipses, arrows, and lines, and use an oval spotlight |
| feat | 荧光笔在一行字上横着划，会自动贴住这一行、和字一样高；按住 Alt 照旧随手画 | The highlighter snaps to the line of text you drag across. Hold Alt to draw freely |
| feat | 「长截图」「取色」能各设一个快捷键，不用先打开截图 | Scrolling Screenshot and Pick Color can each have their own shortcut |
| feat | 框选时点一下某条边或某个角，方向键就只动它，一次一个像素 | Click an edge or corner of the selection, and the arrow keys move just that part, one pixel at a time |
| feat | 触控板触感：截图框选吸到边上、刘海岛切歌和展开时，触控板轻轻震一下。要 Windows 11 24H2 和带触感的触控板或鼠标，在 设置 › 通用 › 高级 里能关 | Touchpad haptics: a light tap when a screenshot selection snaps to an edge or the Notch switches tracks or expands. Needs Windows 11 24H2 and a touchpad or mouse with haptics. Turn it off in Settings › General › Advanced |
| ui | 截图时指着按钮、列表、网页，先框住整颗按钮、整行、整段字，滚轮再换大小 | Pointing at a button, list, or web page now selects the whole button, row, or paragraph first. Scroll to go smaller or larger |
| ui | 截图的动画更顺：悬停的框在窗口之间滑过去，工具栏和影子一起出入，取消时屏幕淡回来 | Smoother screenshot animations: the highlight glides between windows, toolbars move with their shadows, and canceling fades the screen back |
| ui | 标注待在选区里，不再露出半截；放大镜会让开正在拖的选区 | Annotations stay inside the selection, and the magnifier keeps clear of the area you’re dragging |
| perf | 截完图，卡片马上飞过去，不用等拷贝或存储做完 | The thumbnail flies off as soon as you capture, without waiting for the copy or save to finish |
| fix | 没截成时会说一声、能马上再试，不再点了没反应；抓屏卡住 5 秒就提示，不用一直等 | If a screenshot fails, you now see a message and can try again right away. A capture that stops responding gives up after 5 seconds |
| fix | 截图工具栏上小箭头的悬停底不再是两头尖的，和旁边的按钮拼成一颗 | The small arrows on the screenshot toolbar now share one rounded highlight with the button next to them |
| fix | 带阴影的窗口截图：提示和剪贴板历史里的宽高和图对得上，飞过去时窗口不再缩一下 | Window screenshots with a shadow now show their real size and no longer shrink for a moment as they fly off |
| fix | 「另存为」点了取消，图不再丢：提示上能接着拷贝或标注 | Canceling Save As no longer loses the screenshot. Copy it or keep annotating from the message |
| fix | 开着划词软件时，框完不再自己拷贝收起；触控板轻点两下按住拖，不再当成双击 | Screenshots no longer copy and close on their own when a text-selection tool is running, and tap-and-drag on a touchpad is no longer taken for a double-click |
| fix | 屏幕上铺着透明的悬浮窗时，单击照样能选中窗口；录屏和截图各记各的上次区域；滚轮连着换粗细，撤销一次就回去 | You can click to select windows under a transparent full-screen overlay, recordings and screenshots remember their own last area, and one undo reverts a whole run of scroll-wheel thickness changes |

## 6. `MAC-DIFF.md` 要加 / 要删的

**删**：
- 「窗口截图带阴影：画了标注的照旧按矩形裁（mac 带标注也出阴影图）」（第 122 行后半句，带了）。
- 「### 截图（PLAN-v50）·截图遮罩」里：「悬停的洞从一扇窗口直接跳到另一扇……用户 0.1.0 定的」；「它们的影子当场没」；「打着字时在图上按右键先收下字（mac 不收）」；「标注伸出选区的那一段点不中（mac 点得中）」（mac 也改成只认选中的了）；「尺寸输入框没有焦点环外面那圈淡光」。
- 第 343 行「拖把手时光标是四向箭头……」半句（自己画了手）；同一条后面录制 HUD 间距那半句留着。

**改**：
- 第 125 行「识别元素」里网页重读的时间改成「0.4 / 1.2 / 2.5 / 5 秒各重读一次」。
- 第 144 行「截图时的键」：加「贴进 App（V）」，「一共 24 个（mac 21 个）」改成「25 个（mac 22 个）」。
- 「放大镜、栏、手柄的影子是叠层近似的」留着，改成一句：「影子叠八层近似高斯模糊，角上略方」。
- 「没有触感反馈」「系统没有给程序用的触控板触感接口」（第 188、198、497 行）：删掉那几句，做了（§8）。第 437 行「mac 独有的词」里去掉「触控板触感」（加了这一行，搜得到）。

**加**（长期例外）：
- **取色**：用自己的方形放大镜（系统没有给程序用的取色器，mac 是系统那个圆的）。
- **贴进 App**：对方以管理员身份运行时只切过去、留在剪贴板里（系统不让普通程序替它按键）；名单里没有资源管理器。
- **手形光标**是自己画的（系统没有张开 / 握着的手）。
- **触控板触感**：要 Windows 11 24H2 起、设备自己带触感；带触感的鼠标和笔也会震（mac 只有触控板）。
- **取消截图时淡掉**靠整扇窗口的透明度；原来的窗口已经不在了就当场收。
- **透明的全屏悬浮窗**：遮罩出来以后才查（mac 冻结时就查）。
- **荧光笔永远在最底下**：画在箭头、矩形、打码块上面的荧光笔，颜色被它们盖住；mac 只有它垫的那份底图在最下面，颜色按先后正片叠底。Windows 上要把每一笔先合进一张离屏的图再混合，拖着画时每一下都要重来，太重。
- **正改着宽高、取着色时按右键**：只退这一步，选区还在（mac 直接回待选）。
- 「飞入」那一条（第 491–492 行）里「起飞要先解开选区那张 PNG……」留着，补一句：拷贝、存储已经和 mac 一样边飞边做，只有编码还在起飞之前；角标等飞完、也拷好了才弹。
- 截图窄栏浅一档照 macOS 26 的数；尺寸胶囊没有模糊，照旧（mac 26 上也浅了）。

## 7. 动画和交互对照表

`points/shot.txt` 139 行都在这里（同一件事的并成一行；「略」= 只是曲线定义或者把事件转出去的一行）。「减弱」= 系统关了动画效果。没写「改了」「做了」的就是原来就一样。

### 7.1 `RegionSelector.swift`（进来、出去）

| mac 行 | 是什么 | Windows 现在 | 结果 | 改在哪 |
|---|---|---|---|---|
| 560 | 一出来光标就是十字 | 同 | 一样 | — |
| 578 | 只冻住一块屏、还没框选时点到别的屏上就收起，那一下照给对方 | 靠失去前台认出来 | 一样 | 遮罩 `OnActivated` |
| 674（655–684） | 取消：键盘当场还回去、光标回箭头、遮罩匀速 0.15 秒淡掉；减弱时当场没。出图：当场没 | 都是当场没 | **改了** | `ScreenshotSession.Cancel`、遮罩 `CloseFading` |

### 7.2 `SelectionView+Drawing.swift`（压暗、洞、手柄、放大镜、提示）

| mac 行 | 是什么 | Windows 现在 | 结果 | 改在哪 |
|---|---|---|---|---|
| 28、31 | 压暗 0 → 1，0.15 秒匀速 | 同 | 一样 | `.Frame.cs` `ShadeColor` |
| 46、47、56、57、76 | 提示从下面 8 浮上来（settle）+ 0.12 秒 easeOut 淡入，3 秒后 0.10 秒 easeIn 淡出；减弱只淡 0.2 秒 | 淡是匀速的 | **改了**缓动 | `.Frame.cs` `DrawHint` |
| 106、126 | 停在桌面上时，洞的起点跟着指针 | 没有洞的变形 | **做了** | `.Frame.cs` `DrawShade` 的 `_holeSpot` |
| 301、306、319、328 | 悬停的洞和粉框在窗口、元素、桌面之间变形（glide），从正画着的样子接着走 | 直接跳 | **改了** | `.Frame.cs` `MoveHole` / `HoleNow` |
| 309 | 单击选中悬停的那块：用 pop 补上没滑完的那截 | 直接到位 | **改了** | 同上 |
| 342、345 | 洞外 0.18 ↔ 0.45，0.12 秒 | 同 | 一样 | `ShadeNow` |
| 385、386、391、392 | 手柄从左上顺时针依次 0 → 1（pop），隔 15 毫秒；减弱 0.2 秒 easeInOut 淡入 | 同；减弱时原来是匀速的 | 一样 / **改了**减弱的缓动 | `TrackHandles` / `DrawHandles`、`ReducedFade` |
| 407、408 | 指着的手柄 1.3 倍（pop），移开回 1 | 同；点过的那一个也一直 1.3 | 一样 / **做了** | `HotHandle` |
| 672、673、679 | 放大镜 0.7 → 1（pop）；换边 glide、边滑边跟手；减弱 0.2 秒 easeInOut 淡入 | 同；多一条「让开正在拖的选区」；减弱时原来是匀速的 | 一样 / **做了** / **改了**减弱的缓动 | `DrawMagnifier`、`ReducedFade`、`Core/SelectionChrome.MagnifierSide` |
| 163、164、167 | 翻译时的扫光 | — | 归 ocr | — |

### 7.3 `EditorToolbar.swift`（工具栏、托盘、菜单、按钮）

| mac 行 | 是什么 | Windows 现在 | 结果 | 改在哪 |
|---|---|---|---|---|
| 51、53、57、66、83 | 栏、托盘、菜单出入：从锚点 0.94（托盘 0.9）+ 8（托盘 6）长出来，spring(0.32, 0.18) + 0.12 秒淡入；收起 0.10 秒淡掉；减弱时栏、托盘 0.2 秒 | 栏一样；**影子当场出现、当场没** | **改了**影子 | `BarShade.cs` |
| 1521（菜单用 snap） | 减弱时菜单当场出现，不淡 | 淡 0.2 秒 | **改了** | `HudMenu.Show`、`BarShade.Draw` |
| 同上，让开时 | 拖选区时栏在原地淡掉 | 一边淡一边跟着选区跑 | **改了** | `.Chrome.cs` `PositionToolbar` |
| 481、484 | 改键时那颗钮呼吸 0.55 ↔ 0.22；减弱定在 0.4 | 同 | 一样 | `.ShotKeys.cs` `PulseKey` |
| 541、548 | 右键一颗钮改它的键；按在间隙里往上交给遮罩 | 同 | 一样 | `.ShotKeys.cs` |
| 601、603、606、623、624、632、633、640、642 | 当前工具的底：无 → 有 0.6 弹出 + 淡入，有 → 无 0.12 秒 easeIn 缩回淡掉（减弱时只淡），换工具滑过去、带着速度 | 同；收起原来是一根弹簧，先快后慢 | 一样 / **改了**收起 | `.Chrome.cs` `UpdateToolChip`、`ShrinkChip` |
| 932 | 录制条的开关换图 `.replace` | 换上的从 0.6 弹出来 | 一样 | 遮罩 `BuildRecordBar` |
| 1315、1320 | 换工具时托盘位置、宽、影子一起 settle；没滑完又换从眼下的位置、带着速度接着走 | 影子当场跳过去；连着换先跳到上一次的终点（这一行原来写成改过了，其实没做，第三轮补的） | **改了** | 遮罩 `UpdateStyleTray`、`BarShade.Slide` |
| 1438、1439、1443 | 选中的色点 1.1 倍（pop）、环 0.12 秒淡入 | 同 | 一样 | `StyleTray.cs` |
| 1502、1503 | 菜单吞掉落在自己上面的点按 | 同 | 一样 | `HudMenu.cs` |
| 1561、1572、1574、1576 | 菜单行：悬停当场换底、松手才执行 | 悬停有 0.083 秒的淡 | **改了** | `HudMenu.Row` |
| 1707、1722、1730、1732、1740、1742 | 按钮悬停底 0.10 秒淡入淡出 | 系统默认 0.083 秒 | **改了** | 遮罩 `HoverFade` |
| 1757、1760 | 按下缩到 0.9，按下松手都 0.12 秒 easeOut | 同 | 一样 | `Motion.PressScale` |
| `e1117d8a` 的 `BarButton.join` | 本体和 ▾ 一整颗悬停底，指着的那半亮、另一半淡一档，0.10 秒淡入淡出；按下整颗一起缩 | 各画各的，▾ 两头尖 | **改了** | `CaretPair`、`Dress` |
| `e1117d8a` 的 `barFill` / `barSecondaryText` | 窄栏的底 0.82 → 0.70，托盘没选中的字 0.60 → 0.80 | 和菜单一样 | **改了** | `HudMaterial(bar: true)`、`StyleTray.Mark` |

### 7.4 `SelectionView+Mouse.swift`（鼠标和光标）

| mac 行 | 是什么 | Windows 现在 | 结果 | 改在哪 |
|---|---|---|---|---|
| 14、18、28、580（和 `SelectionView.swift` 802） | 跟着指针；多屏时键盘、放大镜跟到指针那块屏 | 每 20 毫秒看一次光标 | 一样 | 遮罩 `PollCursor` |
| 35、84、93、120 | 按下的先后：手柄 → 边 → 标注 → 工具 / 平移 → 框外；连击的第二下松手、没拖开才算 | 先后一样；第二下一按就算 | **改了**后一半 | 遮罩 `OnPointerPressed` / `OnPointerReleased` |
| 58 | 单击选中后，双击间隔内再点一下 = 直接拷贝 | 同 | 一样 | `AwaitsSecondClick` |
| 81、91、189、229、237、240 | 按下、拖着：握着的手 | 四向箭头 | **改了** | `ShotCursors.Hand` |
| 110 | ⌃ 点 = 右键 | 没有 | 不跟（§1） | — |
| 159、285 | ⌥ 拖标注：复制箭头 | 四向箭头 | **改了** | `ShotCursors.Copy` |
| 197、399 | 拖、松手 | 同 | 一样 | `UpdateDrag` |
| 305、517、533、550 | 框外、取色、画着：十字；打字工具 I 形 | 同 | 一样 | `CursorNow` |
| 494 | 右键：待选时取消，有选区回待选，有标注（含没收下的字）不清、提示，正在翻的照翻 | 打着字时先把字收下；有标注时翻译也被停掉 | **改了** | 遮罩 `OnRightClick` |
| 519、529 | 翻译卡片上 I 形 / 张开的手 | — | 归 ocr | — |
| 525 | 栏、录制条空白处：张开的手 | 四向箭头 | **改了** | `.Drag.cs` `DragSurface` |
| 531、535 | 控件上箭头，输入框里 I 形 | 同 | 一样 | — |
| 540、558、563 | 边、角双向箭头；线的两端、弯曲手柄手指 | 同 | 一样 | `HandleCursor` / `EdgeCursor` |
| 542、553 | 标注上、选区里：张开的手 | 四向箭头 | **改了** | `CursorNow` |
| 552 | 翻好的一段上：手指 | 钩子留好了 | 归 ocr | `_blockPress` |
| 清单外 375–397 | 吸附到窗口边时触控板轻轻一下 | 没有 | **做了** | 遮罩 `FeelSnap`、`Core/RegionMath.FeelsSnap`（§8） |

### 7.5 键盘、滚轮、别的文件

| mac 行 | 是什么 | Windows 现在 | 结果 | 改在哪 |
|---|---|---|---|---|
| `+Keyboard` 15、30、55、133、135、174、178、200 | 键盘分发：Esc 一层层退、空格平移、方向键、⌥ / ⌘ + 方向键、Tab、⌘D、工具键 | 同；多了「点过的边 / 角」这一层 | 一样 / **做了** | 遮罩 `OnKeyDown` |
| `+Output` 297 | 卡片里按的键交还遮罩 | — | 归 ocr | — |
| `+Output` 346、348 | 换成译图交叉淡 0.18 秒 | — | 归 ocr | — |
| `+Output` 651、655 | 滚轮：待选时换层，选中标注时换粗细 | 同；连着换并成一步撤销 | 一样 / **做了** | 遮罩 `OnPointerWheel`、`Core/AnnotationDocument` |
| `+Text` 117 | 打字时 Esc 收下、↩ 换行 | 同 | 一样 | `AnnotationTextBox.cs` |
| `+Toolbar` 359 | 改键的提示 0.12 秒淡入、当场没 | 同 | 一样 | `.ShotKeys.cs` `ShowRebindTip` |
| `SelectionView` 711 | 选字层上的右键 | — | 归 ocr | — |
| `SelectionView` 859 | 尺寸胶囊上的右键往上交 | 同 | 一样 | `.ShotKeys.cs` `RightTapsThrough` |
| `ShotKeys` 16 | 松开鼠标 0.25 秒内别的程序发的 ⌘C 不理，在哪块屏、哪颗钮上松的都算 | 当真 | **做了** | 遮罩 `IsStrayCopy`（几扇遮罩共用一个 `_releasedAt`）、`.Menu.cs` `WatchMenu` |
| `SizeField` 240、245、252、256、268 | 点数字改、拖胶囊挪、Esc 放弃；拖开后握着的手 | 光标是四向箭头 | **改了**光标 | `.Drag.cs` `DragSizeCapsule` |
| `StylePanel` 160、161、162 | 滑杆点哪跳哪、接着拖；松手记一步 | 没有 | **做了** | `StylePanel.cs` `HudSlider` |
| `AnnotateOverlay` 395、398、511、524、525、528、529 | 长图标注的按键、点按分发 | — | 归 ocr（§3.9） | — |

### 7.6 清单里没有、顺着源码读到的

| mac | 是什么 | Windows 现在 | 结果 | 改在哪 |
|---|---|---|---|---|
| `SizeField` 焦点环 | 正在改的那个框外面一圈淡光 | 没有 | **改了** | `.Chrome.cs` `FocusGlow` |
| `EditorToolbar` 把手 | 两列三行的点，光标是手 | 光标四向箭头 | **改了** | `.Chrome.cs` `BarGrip` |
| 选区挪动 | 一律 1 个像素 | 按 1 DIP（150% 屏上是 1.5） | **改了** | 遮罩 `Nudge` |
| 换了选区（按 D） | 点过的边 / 角放开 | 新选区那条边还粗着 | **改了** | `.Drag.cs` `SelectedAnew` |
| `+Output` 出图 | 先响快门、起飞，成了再 `land`（角标 + 菜单栏图标弹一下），没成 0.9 秒后滑走 | 拷好了才起飞，托盘不弹 | **改了** | `ShotFeedback.DeliverAsync`、`ScreenshotCard.ShowOutcomeAsync`、`Clothesline.StoredAsync` |
| `WindowShot.padded` | 带阴影边的窗口截图，框往外扩、和图一样大 | 按窗口的框起飞，第一帧缩成 0.93 倍 | **改了** | `WindowShadowShot.Framed` |
| 录制挂上绳子 | 落定时弹文件夹角标 | 没有角标（注释写成了 mac 没有） | **改了** | `Clothesline.PegFile` |
| 打码识着字时出图 | 响一声、说一句，不出 | 等它做完再出 | **改了** | `RefusedByRedaction` |
| 栏什么时候让开 | 选区真的变了才让 | 按下就让 | **改了** | `.Drag.cs` / `UpdateDrag` |
| 录屏选区框的圆角 | 直角 | 同 | 一样 | `FrameRadius` |
| 双描边、手柄大小、加粗的边 2.5、准线、参考线、比例菜单 | — | 同（准线是 Ctrl） | 一样 | — |
| Windows 有、mac 没有的动画 | — | 这一块里没找到。总方案点名的 `Motion.PopScale`（1 → 1.28 → 1）截图早就不用了，只剩岛上文件暂存那一处 | 归 island（§3.9） | — |

### 7.7 新功能的细节

| 细节 | mac | Windows |
|---|---|---|
| 几扇窗口：只点一扇就松开 | 等于单击那一扇 | 同 |
| 选过几扇、没松键就普通单击 | 先收成一组 | 同 |
| 几扇窗口：有打码时 | 挡住的地方不换 | 同 |
| 挡住的那几块多算一圈影子 | 上 30、左右 48、下 64 | 同，按那块屏的缩放换算 |
| 单独抓的不像（开着毛玻璃、抓成黑的） | 不用它 | 同（`WindowGroup.Fits`） |
| 粗细范围 | 线 1–20，荧光笔 8–60 | 同 |
| 自调过粗细后滚轮 | 一格 ×1.25，取整到 0.5 | 同 |
| 贴着字的荧光笔 | 高度不记成工具的粗细 | 同 |
| 画在边上的序号 | 往里挪到整个圆在框里 | 同 |
| 贴进 App 之前 | 前台、键盘、剪贴板三样都对才按 | 前台连看三次 + 剪贴板主人；键盘在不在输入框不查（mac 也只查有没有接键盘的窗口） |
| 贴进 App 和自动上传 | 先贴 | 同 |
| 长截图快捷键：框得太矮 | 说为什么，留着调 | 同 |
| 录屏没录过时按「上次区域」 | 用截图的那一块 | 同 |
| 裁剪 X、Ctrl+= / − 对所有标注、钉图 P、翻译 T、选区能跨屏 | 没有 / 只管文字 / T / 没有键 / 不能 | 留着（用户拍板过，或者 Windows 多的，MAC-DIFF 已有） |

### 7.8 做不到（2 处）、近似（1 处）

| 哪里 | 为什么 |
|---|---|
| **做不到**：取色用的不是系统取色器 | Windows 没有给程序用的取色器；用冻结帧和自己的方形放大镜 |
| **做不到**：贴不进以管理员身份运行的程序 | 系统的规矩（UIPI）：普通程序发的按键到不了管理员窗口 |
| **近似**：影子角上略方 | 光标一动整屏重画，每帧给放大镜、栏、手柄各起一条模糊效果链太重；叠八层半透明圆角矩形，离远看一样 |

## 8. 触控板触感（2026-12-31 用户定「要做」）

**用什么**：Windows 11 24H2（10.0.26100）起的 `Windows.Devices.Haptics.InputHapticsManager`，震的是最近把输入送到这个线程的那个设备。
**没有升 SDK**：`Shell/Haptics.cs` 按 vtable 调，接口编号和方法先后照 Windows SDK 的 `windows.devices.haptics.h`（和 `ShotCursors` 同一种写法，取工厂那一段挪成了共用的 `Shell/WinRtFactory.cs`）。旧系统上第一次就认出来、以后不再试。微软的 PowerToys 用的是同一个接口。

| mac | 什么时候 | mac 的样子 | Windows 的波形 | 改在哪 |
|---|---|---|---|---|
| `SelectionView+Mouse` 377–397 | 框选、拖边时参考线刚出来或换了一条边 | 系统的对齐过滤器 | Align | 遮罩 `FeelSnap` |
| `ShotShelf` 852 | 缩略图推过松手就走的 50 点、退回来 | alignment | Align | `ScreenshotCard.Swiped` |
| `Island` 1041 | 两指切歌 | generic | Step | `NoticeNotch.cs` `Skip` |
| `Island` 1112 | 轮到快捷动作那一张 | alignment | Align | `RotateCard` |
| `Island+Activity` 78 | 活动展开成卡片 | alignment | Align | `ExpandActivity` |
| `Island+Pull` 109 | 推过一半、退回来 | alignment | Align | `Pull` |
| `Island+Shelf` 138 | 拖着文件靠近、开出暂存那一格 | alignment | Align | `ReceiveShelf` |
| `IslandMedia` 812 | 进度条拖到头、到尾 | levelChange | Collide | `NoticeMedia.cs`、`Core/IslandRules.HitsEnd` |
| `IslandMedia` 764 | 音量滑杆拖到头 | levelChange | — | 岛上没有音量滑杆（PLAN-v67 §2） |
| `LaunchpadModel` 1362、触控板手势的边缘滑动 | — | — | — | Windows 没有这两个功能 |

**替用户定的**：
1. 设置叫「触控板触感」，默认开，放在 设置 › 通用 › 高级（mac 同名、同位置）；系统或设备不支持时这一行照样在，说明里写清楚要什么。
2. 刘海岛不再单独给一个触感开关：mac 自己也把那一行删了，归这一个。
3. 吸附离上一下不到 0.1 秒不震：mac 由系统的过滤器挡，Windows 没有这个，不挡的话快速扫过一排窗口会连着震。
4. 带触感的鼠标、笔也会震：接口认的是最近在用的那个设备，没有去挡。

**先核对编译**：`Shell/Haptics.cs`、`Shell/WinRtFactory.cs` 的函数指针；`ShotCursors.FromHandle` 改用后者。
**先核对真机**：① 遮罩、岛的指针输入算不算「送到这个线程」：不算的话 `TrySendHapticWaveform` 返回 false、一处都不震，改用 `TryGetForThread` 换成收输入的那个线程；
② 缩略图在指针离开卡片以后靠鼠标钩子接着收，那一段多半不震；③ 从资源管理器拖文件过来时输入归资源管理器，「拖着文件靠近」那一处多半不震。②③ 不震就写进 MAC-DIFF，不用再试。

## 9. 复查（第二轮，2026-12-31）

独立复查报告（该修 4 条、可不修 6 条）逐条回代码走过，都属实；改了 8 条，2 条不改。同样没编译。

| # | 说的是 | 结论 | 改在哪 |
|---|---|---|---|
| 1 | 跨屏拖完，代发的 Ctrl+C 挡不住 | **改了**：松手的时刻几扇遮罩共用；工具栏上松手也记 | 遮罩 `_releasedAt`、`.Menu.cs` `WatchMenu` |
| 2 | 带阴影边的图，尺寸写小、起飞第一帧缩一下 | **改了**：宽高问图自己，起飞和卡片按外扩过的框；`SaveLast`、钉回去仍用没外扩的。历史里记的框没动 | `WindowShadowShot.Framed`、`CopySelectionAsync`、`ScreenshotCard`、`Clothesline.Peg` |
| 3 | 减弱时菜单淡了 0.2 秒 | **改了**：当场出现，影子一起 | `HudMenu.Show`、`BarShade.Draw` |
| 4 | 点过边再按 D，新选区那条边还粗着 | **改了**：清的是新选区所在那扇遮罩 | `.Drag.cs` `SelectedAnew` |
| 5 | 减弱时手柄、放大镜匀速淡入 | **改了**：三处共用一条 easeInOut | `.Frame.cs` `ReducedFade` |
| 6 | 收起工具的底先快后慢 | **改了**；长图标注那处归 ocr，§3.9 留了话 | `.Chrome.cs` `ShrinkChip` |
| 7 | 刚取消就截上次区域，拍进正在淡的遮罩 | **改了** | `ScreenshotSession.StartLast` |
| 8 | 有标注时按右键，翻译也停了 | **改了**：先看有没有标注 | 遮罩 `OnRightClick` |
| 9 | 改着尺寸、取着色时按右键和 mac 不一样 | **不改**：只退一步不会误伤选区。写进 §2 第 11 条、§6 | — |
| 10 | 荧光笔永远垫在最下面 | **不改**：照 mac 要逐笔离屏合成再混合，拖着画时太重；v9 起就这样。写进 §6 | — |

**顺着同类又过了一遍**：减弱动态效果的每个分支（遮罩各分部、托盘、菜单、影子、出图反馈）逐处对 mac，除上面 3、5、6 都对得上；每扇遮罩自己记的状态里会跨屏的，只有松手时刻和点过的边这两个，就是上面 1 和 4；
§7 点名的方法都查过真的存在、真的有人调。另外自己查到两处写错的：录制挂上绳子 mac 有角标、打码识着字时 mac 不出图，都改了，补在 §7.6。

**检查**：`run.sh`（基准 `claude/win-v62`）除原有的 `Program.DataFolder x2` 外没有新问题；`tools/l10n-mac.py --leaks` 无输出；`git diff --check` 干净；和 ocr、pin 工作树里正在改的同名文件试合过，没有冲突。

### 9.1 查漏（第三轮，2026-12-31）

- **83 处动画没对上行号**（`v62-audit/miss-shot.txt`）：都在 §7 里，对不上是因为 §7 按「51、53–57」这样并着写。逐处回代码看过，**真漏的 1 处**：样式托盘换工具时影子没跟着滑（§7.3 那一行写成了改过），
  顺着又看到连着换工具会先跳到上一次的终点，一起补了。托盘的宽只接位置、不接速度（XAML 的依赖动画带不了速度），0.24 秒里看不出来。§7 里别的「改了」「做了」也都回代码核过，都在。
- **没截成**（`gap-5` 第 1 条，属实）：抓屏抛错、一块屏都没抓到 →「没能截图 · 抓不到屏幕内容」（`ScreenshotSession.Freeze`，框选和截取上次区域共用）。
- **没编成**（同上）：拷贝、存储、另存为、截取上次区域（一块屏、跨屏）、长截图、钉到屏幕 →「截图编码失败 · 请重试」（`SayNotEncoded`）。`ExportPngAsync` 整段包进 try：以前裁图、拼跨屏时抛错会让「正在出图」一直占着，之后点什么都没反应。
  钉图没编成时遮罩留着。取文字、翻译拿不到图那一半 ocr 已经做了，没碰。
- **取色没拷成**（第 3 条，属实）：说「没能复制 · 剪贴板被别的程序占着，稍后再试」，遮罩留着，能再点一次；写成了才收起。
- **抓屏的时限做成了**：几块屏一共 5 秒（`Core/TimeLimit`，抓取放到另一根线程上，到点不等了），说「截屏没有响应 · 请再试一次」。靠单测 `TimeLimitTests` 守着，真机上造不出卡住，手测里没有。上限三条：
  等的时候界面线程停着（和原来抓屏时一样，最多 5 秒）；卡住的那根线程叫不停，留着等系统自己返回；藏桌面图标时等合成器那一下、长截图每一拍、录屏的退路不在时限里（mac 的长截图也没有）。
- 截图历史关着、长截图点「标注」没开成、存进文件夹的那张，文件名里的「App」空着或者写成别的程序：来源没跟着图记下，补了（§3.9 pin ①）。手测并进 4379：关掉截图历史、文件名规则放上「App」，开着一扇改过的标注窗口再长截一张点「标注」→ 存下的文件名里是滚的那个程序。
- 顺手修的：列显示器用的静态表，录屏退路的线程和截图可能同时在用，改成每根线程一份。

**检查**：同 §9（基准 `claude/win-v62`），三样都干净。没编译、没跑单测、没上机。
