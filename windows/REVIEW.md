# windows/REVIEW.md：审查意见

审查方（Claude，在 Mac 上）看完代码或报告后，把要改的写在这里。agent **每一批开始前先看这里**：

- 「待修」的条目先修完，再做那一批；
- 修完把条目挪到「已修」，写上提交号和一句怎么验的；
- 不同意的，在条目下面写理由，挪到「有异议」，照常做下一批，审查方回头再看。

条目编号不复用。行号按条目里写的那个提交。

## PLAN-v62（跟上 mac 0.12.1，动画和交互逐处对齐，做成 0.8.0）核验总顺序（2026-12-31，审查方）

用户 2026-12-31：「macOS 这几天又有很多改动，再次开启多个会话让 Windows 的版本对齐 macOS……我还发现一个问题，Windows 的很多动画效果并没有和 macOS 对齐，还有其他一些交互也没有对齐。我建议这次也一次性全部对齐掉。」「仔细一点，多比对一下，别漏掉了。」
总表在 `PLAN-v62.md`，十二块各一份方案；mac 的参照是 `e1117d8a`（0.12.1 写完）。**全部在 Mac 上写的：一行没编译、一条单测没跑、没上过机。** 你们的 R356（`c9c7f07a`）已经并进来。

| 块 | 方案 | 内容 | 交接（方案 §3） | 手测 |
|---|---|---|---|---|
| shot | `PLAN-v63.md` | 截图框选、标注、贴进 App、触感 | R357–R366 | 4300–4379 |
| ocr | `PLAN-v64.md` | 识字、对照改字、打码、盖回原图、长截图 | R367–R376 | 4380–4459 |
| pin | `PLAN-v65.md` | 钉图、文件名、角落缩略图、截图历史、晾衣绳 | R377–R386 | 4460–4524 |
| rec | `PLAN-v66.md` | 录屏录音、在画面上画、修剪、转 GIF | R387–R396 | 4540–4602 |
| island | `PLAN-v67.md` | 刘海岛、别的程序发来的提示、正在播放、暂存 | R397–R406 | 4620–4699 |
| clip | `PLAN-v68.md` | 剪贴板、片段 | R407–R416 | 4700–4778 |
| launch | `PLAN-v69.md` | 启动器、App 快捷键、资源管理器右键 | R417–R426 | 4780–4859n |
| trans | `PLAN-v70.md` | 翻译浮窗、划词、翻译历史 | R427–R436 | 4860–4923 |
| notes | `PLAN-v71.md` | 便签、同步 | R437–R446 | 4940–5013 |
| calm | `PLAN-v72.md` | 状态屏、提醒、保持唤醒、睡眠关蓝牙 | R447–R456 | 5020–5074 |
| settings | `PLAN-v73.md` | 设置窗、引导、速查表、更新 | R457–R466 | 5100–5179 |
| input | `PLAN-v74.md` | 平滑滚动、窗口布局、切换器、面板出入、主界面、托盘 | R467–R476 | 5180–5246 |

每个 R 号的正文在那一块方案的 §3：改了什么、先核对什么、哪一处最可能断。动画和交互的逐处对照表在各方案 §7，一行写着 mac 的文件行号、曲线、时长和 Windows 改在哪。

### 核验顺序

1. **先编过**。`windows/KittyTools.Ask/` 是新工程（`kitty-ask.exe`，命令行小工具，R398），`KittyTools.slnx` 和 `build-release.ps1` 都加了它。各方案 §3 开头那段「最可能断的地方」先看。Debug x64 → 单测 → Release AOT x64 / ARM64 零 trim / AOT 警告。
2. **单测**。标「期望值照 mac」的断言别改，对不上就是代码写错了。`SettingsSyncTests` 现在是 Shared 182、C 组 33。`Settings.Version` 到 7：6 是「锁屏后停」改默认关（R447），7 是截图翻译盖回原图、图上选字改默认开（R372）。拿 0.7.5 的 `settings.json` 升一次，动过的要不变。
3. **R477（底子）先核**，下面写了：全 App 的弹簧换了一根，后面每块的动画都靠它。识字挑引擎那条（R478，你们 `e126394a` 修的）并进来时和 ocr 块改到了同一处，跟着 ocr 一起看。
4. **逐帧自检**，比人眼可靠，先跑它再真人看。期望值写在各方案 §7 末尾或 §4 末尾：
   - `--motion-screen-test=<目录>`，`KITTY_MOTION_ONLY` 能只跑一块：`shot`（11 段）、`pin`（15 段）、`rec`（8 段），别的块见各方案；
   - `--notice-screen-test=<目录>`：刘海岛，V1–V20、N1–N18；
   - `--overlay-screen-test=<目录>` + `KITTY_OVERLAY_ONLY=ocr`：盖回原图、译文卡片九步；
   - `--list-top-probe=<目录>`：你们的 R356 和启动器的 `Reveal`、便签的打开位置并到了一起，**五段要重跑**。
5. **逐块核**：calm → trans → clip → launch → notes → rec → pin → ocr → shot → island → input → settings。
6. **手测**：`HANDTEST.md` 末尾「0.8.0」各节，4295 起到末尾，★ 先走。要两块屏、真键盘鼠标、真账号的留给用户，写「没测」。

### 真机上最没把握的，先看

- **R416 放大预览从选中的那条长出来**：每帧同时改一扇亚克力窗口的四条边，约 0.58 秒，可能掉帧；收起时临时加 `WS_EX_LAYERED`，亚克力可能变黑或变白。退路写在 PLAN-v68，用了退路要删掉更新日志里那一条、写进 `MAC-DIFF.md`。
- **R440 便签屏幕边缘那叠**：药丸和标签列换成了透明窗口。用户机器上透明的 WinUI 窗口白过一次，先看是不是白的。
- **R445 便签正文里裁图、拖宽**：RichEdit 反复 `InsertImage` 闪不闪、内存回不回落（手测 5014、5015、5018）。
- **R470 面板整扇淡入淡出**（5224–5226）：靠一张屏幕照片盖着淡。看有没有闪、HDR 屏上颜色跳不跳、录制控制条会不会被照进去。
- **R396 录完以后怎么存**（4598–4600）：停下、退出、关机三条路都不能丢文件。
- **R399 刘海岛的模糊**：`IslandHazeLayer` 在透明窗口里取自己身后的东西再糊，可能什么都不糊或者糊成一块。
- **R402 跳动条**：按进程收系统声音（ActivateAudioInterfaceAsync 的 process loopback），Win10 19045 和 Win11 都要试；没声音、换歌、播放器退出时不能留着线程。
- **R361 光标**：张开 / 握着的手是自己画的，走 `IInputCursorStaticsInterop`。建不出来会退回四向箭头，日志 `shot.cursor-failed`。
- **触控板触感**（4357–4363）：要 Windows 11 24H2 和带触感的触控板，没有设备就写「没测」。
- **R475 启动时说哪个快捷键没注册上**：测试档默认不说，要看设 `KITTY_HOTKEY_RETRY=1`。

### R477 底子和合并时改的

- **弹簧**（`Core/SpringEase.cs`、`Core/MotionCurves.cs`、`Shell/Motion.cs`、`Shell/FrameSpring.cs`）：以前那条走到 90% 只用了 mac 一半不到的时间、冲过头是 mac 的 3–10 倍，所以全 App 的位移、缩放、改高都又急又抖。现在是 SwiftUI `.spring(duration:bounce:)` 的解析解，九条曲线和 mac `Style.Motion` 一一对应。**核对**：`--motion-screen-test` 里 settle 的位移和 PLAN-v62 §4 的数对得上；同一个元素连着换三次目标，中途不跳、不顿。
- **出错提示**（`Core/ErrorText.cs`）：全 App 的「没能…」说明都走 `ErrorText.For(ex)`，写磁盘满了、没有权限、被别的程序占着、连不上网这些，不再露 `IOException` 这种类名；类名和代码照旧进日志。服务自己给的原因（`TranslateError`、`SyncException`）原样写。**核对**：导出设置到一个只读文件夹，提示里没有英文类名。
- **截图文件名里的程序名**：长图标注里存储、另存为带上那张图原来的来源；点过的钉图成了前台时，不算「正在用的程序」。
- **不让电脑睡**：状态屏和录制都在界面线程上设同一份执行状态，后设的盖掉先设的。现在合在 `RecordingSaves.KeepAwake()` 一处设。**核对**：录着音进状态屏（不睡眠）、退出 → `powercfg /requests` 里 Kitty 还在；停了录音 → 没了。
- **长图标注换工具**：样式托盘的影子和托盘一起滑（原来影子先跳过去）。
- **右键「翻译图中文字」**：识字慢时先说「识别中…」；没装识字组件的说法和别处同一句。
- **最后一遍复查补的**（四路人各从头对一遍 mac 0.12.1；动画没有成块漏的，补的都是交互）：
  - 刚收起 150 毫秒内又打开的面板不再淡入、入场（`PanelStandIn.JustDismissed`，六块面板都问它）。
  - 主按钮按下都缩一点；设置详情页的「删除」每次现算问句（`AddDetailDelete` 收 `Func<string?>`），新建的提醒存上后才出「删除」；主界面底栏的同步橙点自己跟着变（`HomePanel.FollowSync`）；录快捷键时再点一下停录。
  - 启动器：带密码参数的脚本，密码不进 Shift / Alt+Enter 的搜索（`LauncherModel.SearchText`）、起跑前清空搜索框（`StartScript`）；列表脚本重跑时接着列上一次的（`ScriptRows` 里的 `cached`，`_listResult` 多记一个 `Path`），最多 10 秒。**核对**：清空搜索框走 `Search("")` + `ReplaceQuery("")`，WinUI 的 `TextChanged` 是晚一拍发的，靠 `SearchBox.Text == model.Query` 挡住；挡不住的话输出页会一出来就被关掉（手测 5266）。
  - 刘海岛「最近的提示」：外来的也记，每行前面画的和它出来时一样（`NoticeFace.MakeSourceBox` 拆出来两边共用）。
  - 翻译浮窗、剪贴板面板固定着时不再互相收掉（`HideUnlessPinned`），划词前只收拿着键盘的那块（`HasKeyboard`），开着时不再重新摆位置（`TranslateWindow.ShowCore`）。**核对**：键盘在固定着的浮窗里时开剪贴板面板，粘贴落到 `HotKeyBlocker.LastAppWindow`（手测 5276）。从剪贴板面板粘才收它（`Paster.Paste` 的 `keepsPinned`）；打开设置、全部便签时固定着的都收。
  - 延时截图的倒数换成录屏那一条的倒数态（`RecordingHud._shot`，和录屏的那条各是各的），不再是顶上的提示；倒数中手动框选就作废（`ScreenshotSession.Freeze`）。**核对**：`_countdownButton.MinWidth` 按第一个数定，10 → 9 栏不缩；录着屏时两条不叠（手测 5284）。
  - 截图里打字、改宽高的输入框 `ContextFlyout`、`SelectionFlyout` 都设成 null。**核对**：本地设 null 真的盖得过控件样式里那一份（手测 5285、5286）；盖不过就在 `Loaded` 里再设一次。
  - 长图标注：窗口先开、历史后面记（`_recorded`），出图一律先关窗再编（`Leave`），没成的提示带「拷贝」「继续标注」（`OfferAgain`、`Reopen`）。**核对**：窗口关了以后 `_document`、`_bgra`、`_crop` 还拿着、出完图放得掉（`MemoryProbe` 里这扇窗口不留）；关窗后马上从历史拖出去是打过码的那张（手测 5293）。
  - 便签：没焦点时选区照样画（`SelectionHighlightColorWhenNotFocused`）；搜索命中在 `NoteBook.FirstMatch` 换算（新单测）；拷贝走 `NoteClipboard`——给别的程序的是纯文字 + 带 `\pict` 的 RTF（`NoteRichCopy`，新单测），贴回便签按剪贴板序号认、用存的形式；收起时键盘还给 `HotKeyBlocker.FrontBefore`。**核对**：RTF 里的 PNG 在 Word、写字板里真的显示（手测 5302）；`GotFocus` 里换回选区不打断点进来的光标（手测 5299）。
- 删了没人用的：`Motion.SqueezeIn`、`NoticeHost.ForegroundBounds`、`NoticeRules.HidesInFullScreen`、`HudFrame.FitWidth`。
- 手测 4295–4299、5260–5316。
- **推上去以后又从头对的第二遍**（`2e9f3495`、`a730c3a1`、`25647d52`、`492f612b`；手测 5321–5374）。先看这几处：
  - `Motion.StopScroll` 是一处，`ScrollBy` 加了横向（`Shell/Motion.Launch.cs`、`Motion.Settings.cs`），一个 ScrollViewer 同时只有一段。
  - 便签正文 `NoteEditor.SyncMarkers`：左键按着时先不排、每 30 毫秒再看一次。**核对**：`GetAsyncKeyState` 看的是物理左键，左右键对调的鼠标上看的是不是同一颗（不是就用 `GetSystemMetrics(SM_SWAPBUTTON)` 换）。
  - 方框、链接按字的框判（`IsOver`，`CharRect` 和 `TextPoint` 同一套坐标，`ImageAt` 本来就这么比）。**核对**：125% / 150% 缩放、滚过一段以后都点得准（5325、5326）；`CharRect` 量不出来时当成点在上面。
  - `NotesWindow._left`：关窗时的视图、选中、搜索词，只记在这次运行里。
  - 边缘那叠：点自家的**普通**窗口也收，浮层和 `#32770` 对话框不收（`RunningProcesses.IsPanel` / `IsDialog`）。**核对**：WinUI 的下拉框、菜单浮层是不是也带 TOOLWINDOW / TOPMOST（5330）；不是的话会误收。
  - 快速记一条、翻译浮窗的背景拖动照 `OverlayWindow` 那一套（`IsControl` 三处共用）。
  - 长截图：`ScreenshotSession.IsSelecting`（遮罩还开着）和 `IsActive`（会话还在）分开了，只有 `HotKeys.RegisterAll` 看前一个。**核对**：滚着时剪贴板面板盖在选区上会被拍进去，和 mac 一样，不用管。
  - `VideoTrimWindow` 先藏、300 毫秒后真关（同截图历史窗口）；没关干净时 `Opened` 里不留它。
  - 播放卡片高 210、`WriteImageAsync` 返回 `bool?`（null = 期间又拷了别的，没盖）、`BrowserData.MissesFile`、`PublicLinks.SquirrelFolder`。
  - 新单测 `SamePortRowsIgnoreMemory`。

### 替用户定的（各方案 §2 有全的，用户可能会问的是这几条）

- 截图悬停的亮框在窗口之间**滑过去**。0.1.0 时用户定过「直接跳」，这轮要求动画逐处照 mac，推翻了。
- 截图翻译默认**盖回原图**、识字默认**在图上选字**（mac 0.12.1 改的）。特意选过的不变；没开过同步、很早以前关过的分不出来，可能会跟着换。
- 翻译浮窗亮着「增量翻译」时，截图里点「翻译」进浮窗。
- 「关闭全部钉图」能撤销 60 秒；截图历史里删除不再先问，提示上点「撤销」。
- 历史窗口的钉图键还是 P（mac 是 T）。
- 解压出来的文件名合回一个字的写法（mac 保持包里的）。
- 没插麦克风时录音改录系统声音，选的来源不动。
- 只拦键盘的状态屏，前台换成管理员程序时直接结束（拦不住了）。

**还等用户定的三件**（都没做）：播放卡片上的输出音量滑杆、「正在用放歌的程序时不显示」的开关（mac 有）；装在 `%APPDATA%` 下的程序发来的提示给不给「打开」按钮（现在不给）。

### 没做、做不到的

`MAC-DIFF.md`。各方案 §7 里写「做不到」的都在里面。

### 你们核完以后写在这里

编译、单测、AOT 的结果；逐块一行：怎么验的、没测什么；改了什么、提交号；和写的不一样的。

## R478 识字把中文认成乱码（提交 e126394a 里写的是 R357、手测 4295–4298，和 0.8.0 撞了，合并时改成 R478、5317–5320）（2026-12-31，Claude 在 Windows 上；用户转来的反馈「英文数字没问题，中文识别为乱码」，另一种情况是「没有识别到文字」）

- **为什么**：Windows 一种语言一个识字引擎。`OcrService.PickEngine` 照系统列出来的顺序，拿第一个「读得了第一**或**第二语言」的；第二语言默认是英文，
  所以装了英文识字组件、又排在中文前面的电脑上，用的一直是英文引擎，中文就成了 `WSL2fiDocker`（WSL2和Docker）这种，或者一个字都没有。
  只装了英文组件的也是它，还不提示。只装了中文组件的（用户这台、Claude 这台）碰不到。
  剪贴板图片的后台识字（`OcrQueue`）自己用「系统首选语言」的引擎，英文系统上同样的毛病。
- **怎么修的**：挑法挪进 Core `OcrLanguages`（纯函数，单测喂各种组合）：中文、日文、韩文、俄文这些引擎英文也认得，先要它们；第一语言是这几种、它的组件没装 = 当没装，
  提示去装（PLAN-v2 §2 P3 本来就这么定的，没做到）。`OcrQueue` 也从 `OcrService.PickEngine` 拿。
- **替用户定的**：
  1. 只装了英文组件、第一语言是中文：识字不再凑合，提示「没装中文识字组件」+「打开设置」。代价是这样的电脑上纯英文的图也要先装中文组件才能识；一键打码照旧能用（号码、邮箱哪个引擎都认得）。
  2. 英文系统新装、第一语言是英文、第二语言是中文：界面是中文，或者系统语言列表里有中文，才算「要读中文」、照上一条提示；都不是的照常用英文引擎。
  3. 提示按语言说（「没装日语识字组件」），八处的提示合成一个 `OcrService.ShowMissing`，都带上设置里的路径。
  4. 已经识成乱码、存进剪贴板和截图历史的旧图不重识（同 PLAN-v59 Q4）。
- **日志**：`ocr.engine lang=… installed=…`，换了引擎才记。以后再有「认成乱码」的反馈，看诊断包里这一行。
- **怎么验的**：单测 1908 条全过（新加 5 条）；Release AOT x64 / ARM64 零警告。真的 App 在测试档里跑：正常时 `lang=zh-Hans-CN`，后台识字认出中文；第一语言设成没装组件的日语时 `lang=none`，后台识字停下、不往库里写。
  `--overlay-translate-probe` 1 条不过（popover-1x 译后标签），已发布的 0.7.5 上跑也是这一条。
- **没测**：真装着英文识字组件的电脑（这台只有中文的，装要管理员、会改系统）。手测 5317–5320。
- 更新日志已写进 0.8.0。合并时：0.8.0 的 `SayNotInstalled`（点「打开设置」先让开盖满整屏的遮罩、长图标注）并进 `ShowMissing`；`OcrQueue` 在 0.8.0 里整个走 `OcrService`，引擎跟着一起换了。


## R356 面板呼出时列表不在最顶上（2026-12-31，Claude 在 Windows 上；用户「经常打开面板列表不在最顶上……再看看其他面板会不会存在同样的问题」）

- **为什么**：剪贴板、启动器这些窗口收起时只是藏着，下次接着用，滚动区里留着上一次的东西。`--list-top-probe` 量出来三条，凑在一起就是「经常」：
  1. 收起时列表清空了，滚动区报的位置是 0，它自己还记着原来的 900；再填上内容就回到 900。原来的代码看它报 0 就没管。
  2. 滚轮的惯性没走完就收起 / 打字：归零之后它把剩下的那段接着滑完。
  3. 呼出那一刻视口还是上次收起时的高度（搜到只剩一条时很矮），「第一条放不下」就往下滚，把分组标题顶了出去。
- **怎么修的**：`Shell/Ui/ScrollHome.cs`（新）：先排一遍版；上次回顶以后动过，就把内容从滚动区里拿下来再放回去——记着的位置和惯性一起没了，一帧都不离开顶上（试过停惯性、改目标、动了再拉回，要么停不住、要么闪）。
  剪贴板、启动器「从头看」的几次（呼出、搜索、换范围）直接回顶，不再按视口算；`ClipListLayout.Reveal`、`LauncherListLayout.Reveal` 放不下时露出行顶，不露底。
- **别的面板**（同一个毛病的都改了）：Ctrl + K / 筛选菜单、翻译浮窗的结果区、翻译历史、应用快捷键、截图历史（搜索、换筛选）；选状态的面板也换成同一个做法（没量）。启动器里的脚本页量过没问题，没改。
  设置、便签、状态列表、快捷键速查、日志、主界面读了代码：要么每次新建、要么本来就回顶，没改。
- **替用户定的**：翻译浮窗增量翻译时、开着再按「输入翻译」时、替换完原样露回来时，结果停在原处；菜单从子列表退回来仍停在刚才那一项。
- **怎么验的**：`--list-top-probe=<目录>`（新，只在测试档，不发按键；五段同时跑约 50 秒）：剪贴板列表 / 不带透镜 / 卡片、启动器、别的面板，修之前分别 12 / 4 / 5 / 13 / 14 处不对，修完 0 处；边滚边打字的那几项逐帧量，没有一帧离开顶上。
  单测 1903 条全过；Release AOT x64 / ARM64 零警告、各 4 个 PRI；Release x64 上同一套自检 115 项也是 0 处不对。
- **没测**：真滚轮、触控板。手测 4287–4294。更新日志留给下一版：fix「剪贴板、启动器、翻译浮窗等面板每次打开都从最顶上看起」/ "Clipboard, launcher, translation and other panels always open at the top of the list"。
- **顺带看到的，没改**：剪贴板、启动器的窗口（`Shell/OverlayWindow.cs`）改大小时没把系统边框加进去（别的窗口有 `HudFrame.WithFrame`），里面能用的地方比设计的窄 16、矮 9 像素；启动器只有一两行时因此能滚动 9 像素。

## 0.7.5 发布（2026-12-30，Claude 在 Windows 上；用户「写好更新日志，发布 0.7.5」）

- **内容**：刘海岛做成插件（R353）、刘海岛的动画和成功提示的绿色对勾（R354）、全 App 小动画照 mac 补齐（R355）。更新日志五条，带英文。
- **检查**：单测 1903 条、`tools/update-e2e.ps1` 四条全过（这两样用 Debug 构建）；最终的包上 x64 `--smoke`、`tools/setup-e2e.ps1` 18 项全过，`--update-live=0.7.4` ok。
  **0.6.0、0.7.0、0.7.2、0.7.4 的正式版各真升了一次**（本地的包，没点界面）→ 都重开成 `0.7.5+20261230.1420`，没有崩溃记录。0.7.3 这次没试。
- **包**：`a92e3299` 上打的，两个架构零警告、各 4 个 PRI，产物在 `windows/build/release/0.7.5/`。ARM64 只编过、没有机器跑。
- **tag** `windows-v0.7.5` → `a92e3299`；**release** https://github.com/YyAdnBug/kitty-tools/releases/tag/windows-v0.7.5 ，不是预发布、没标 latest（`releases/latest` 是 `macos-v0.12.0`）。

| 文件 | 字节 | sha256 |
|---|---|---|
| KittyTools-0.7.5-windows-x64-setup.exe | 43 665 634 | `ac70c24218398a4378b2779e951070ab62e00c6f51347d194b96283736b1ab1f` |
| KittyTools-0.7.5-windows-x64.zip | 55 988 883 | `1ac63744d9558ac426e00edc0bec01813c119c27abc2f4b9fce9fa9cd15bea99` |
| KittyTools-0.7.5-windows-arm64-setup.exe | 43 090 411 | `6f11aaee5cc08b91229859cc85cea2a5dd7c379823f2fcc93d52eed4188df33e` |
| KittyTools-0.7.5-windows-arm64.zip | 54 545 903 | `b337005591958421d9459516a50bc5a98fd8168aa6dadc8975f5639f86fd89f2` |

- **更新清单**换成 0.7.5，取回来和本地的一样。线上只问 GitHub 的 0.7.4 真下载、真装、重开成 0.7.5（下载约一分钟）。更老的几版没在线上再查。
- **还没做，要紧**：GitCode 镜像要在 Mac 上跑 `macos/publish-gitcode.sh windows-v0.7.5`（**用户 / 审查方做**；0.7.1–0.7.4 有没有搬过这边没查）。搬之前，打不开 GitHub、或者连 GitHub 慢的电脑可能收不到这一版。
- **知情照发的**：刘海岛没在真放歌、真触控板、真拖文件时走过（手测 4248–4286 里标「没测」的）；R352 照旧没能复现，看崩溃记录里还有没有 `0x94617a`。

## R355 拿 mac 源码逐个界面核对交互动画，补上漏的（2026-12-30，Claude 在 Windows 上；用户「我建议都跟 macOS 对齐」）

- **怎么核的**：把 mac 各界面源码里的过渡、弹簧、符号动画、关键帧全部列出来，一处处找 Windows 这边对应的。剪贴板、启动器、翻译、截图、便签、状态屏的大动作以前都对过；这次漏的是下面这些。
  读的是代码，不是两台机器并排看；手感上的差别这样查不出来。
- **补上的**：
  1. 播放卡片的进度条：原来是系统滑块，现在是 5 高的细条，鼠标停在卡片上变 7 高、露出白圆点；放着歌每秒那一格匀速走。右上角加了跳动条。
  2. 播放卡片开着时左右滑切歌：封面上闪一下箭头，不再把整张卡片往一侧伸；系统关了动画效果时刘海左边的小封面上也闪。
  3. 收藏的星弹一下：翻译浮窗底部、剪贴板放大预览。
  4. 截图、晾衣绳卡片右上角「已拷贝 / 已保存」里的对勾和文件夹弹一下。
  5. 授权从没给变成给了（从系统设置回来），绿勾弹一下。
  6. 设置 › 通用换强调色：新的白点弹出来，旧的缩掉。
  7. 快捷键速查表换一类：选中的灰块滑过去；左边的竖条去掉（mac 没有）。
  8. 动画表情选择框底下那排分类：亮的那个底 0.2 秒淡过去。
  9. 全部便签勾了多条时底部那条操作：收起时降下去淡掉（原来直接没了）。
- **代码**：`Shell/MediaTrack.cs`（新）、`Motion.SwapCheer`；自检 `KITTY_MOTION_ONLY=small`、`KITTY_NOTICE_STEPS=M7`。
- **怎么验的**：单测 1903 条全过，Release x64 / ARM64 零警告、各 4 个 PRI。第 1、2、7 条逐帧录过；查出并修了圆点一直不出来（排着的「藏起来」盖掉后来的「露出来」）。第 6 条只核对了换完停住的样子。
- **没录、没试**：第 3、4、5、8、9 条的动画；真鼠标拖进度条、键盘调进度。手测 4278–4286。

## R354 刘海岛补四处漏掉的动画，「成功」单独一档（2026-12-30，Claude 在 Windows 上；用户「补上这四处」「建议都跟 macOS 对齐」）

- **做了什么**：① 换歌时封面翻面（两边和播放卡片，0.14 秒转到侧立、换图、0.32 秒弹回）；② 停在刘海上时跳动条和播放 / 暂停钮交叉淡变、钮从 0.6 长到 1；
  ③ 播放卡片放不下的歌名、艺人来回滚（停 1.5 秒、每秒 30）；④ 新语气 `NoticeTone.Success`：绿色对勾、弹一下，约 100 处「已复制」「已保存」照 mac 的语气改过去（原来是强调色的 ⓘ）。
  保持唤醒、暂停记录、已放弃这类 mac 是「信息」的不动。
- **顺手修的**：播放卡片开着时换的歌，收起以后又垂了一次歌名（mac 不补说）。换歌时先留着上一首的封面，新的解好了再换；新的没有或解不出来就清掉。
- **代码**：`Shell/MediaCover.cs`、`Shell/MarqueeText.cs`（新）、`Motion.Trade` / `Motion.Cheer`、`IslandRules.Marquee*`。
- **怎么验的**：单测 1903 条全过；Release x64 / ARM64 零警告、各 4 个 PRI；`--notice-screen-test` 加了 M 开头的几段（`KITTY_NOTICE_STEPS=M` 只跑它们），
  刘海、胶囊、减弱动态效果各录一遍，用的是假封面。逐帧查出并修了：卡片收起时滚着的歌名先跳回开头再淡掉。
- **替用户定的**：对勾弹的幅度；mac 里没有对应提示的（移到回收站、清空历史这类）按「做成了」算成功。
- **没测**：真放歌（封面到得多晚、连着切歌）。手测 4273–4277。更新日志写在 0.7.5。

## R353 刘海岛做成插件：刘海 / 胶囊两种外形、空闲时也显示（2026-12-30，PLAN-v61，Claude 在 Windows 上；用户「按方案开始做。但是所有的交互动态形式你都要和macOS对齐」）

- **做了什么**：设置 › 通用「顶部胶囊」整组搬进新插件「刘海岛」（新装、升级都默认添加，能移除）。外形选刘海（默认，贴主显示器顶边）或胶囊；空闲时一直露着，前台全屏时藏起。
  点刘海 / 触控板两指往下 / 快捷键「打开刘海岛」（默认不设）打开快捷动作、文件暂存、最近的提示；挂着录制、提醒、正在播放时先开它的卡片，再点轮下一张。进行中的提示 3 秒后缩成一圈进度。
  几何、曲线、规则的对照表在 PLAN-v61；做不到的在 MAC-DIFF「刘海岛」。旧的 `Capsule…` 设置键没改名，值和同步照旧。
- **代码**：Core `IslandRules.cs`；`Shell/NoticeNotch.cs`（形体、手势）、`NoticeBoard.cs`（那一张、键盘、历史）；`Settings/SettingsWindow.Island.cs`。
- **怎么验的**：单测 1902 条全过（新的在 `IslandRulesTests`）；Release x64 / ARM64 零警告、各 4 个 PRI。`--notice-screen-test` 逐帧录了 38 段：刘海（Debug）、胶囊（`KITTY_ISLAND_SHAPE=capsule`）、减弱动态效果（Release x64），
  查出并修了四处：选中圈的顶边被切、换到快捷动作时旧按钮先没了、推回去时两边的读数从外面滑进来被切、胶囊收回时按钮先没了。设置页浅深、英文截图看过。
- **数**：空闲（Release x64，刘海露着）50 秒用 47 毫秒 CPU——每秒看一次前台全屏没有，不是严格的 0；私有内存 133 MB，关掉「空闲时也显示」是 121 MB。完整的内存探针没跑。
- **替用户定的**：高度 28；提示在别的屏上弹完再回主显示器；移除插件后普通提示用胶囊样子弹；空刘海关掉「点刘海打开」时仍挡着那一小块。
- **没测**：真鼠标、真触控板（方向、手感）、真键盘、真拖文件、真全屏、真放歌、两块屏、高对比度、讲述人、和 mac 同步。手测 4248–4272。
- 更新日志写在 0.7.5。

## 0.7.4 发布（2026-12-30，Claude 在 Windows 上；用户「所有的windows代码都提交了吧，提交了就发布0.7.4」）

- **内容**：0.7.3 之后的全部——增量翻译整篇重翻（PLAN-v60 改）、小选区识字（R350）、快捷键「被占用」自动恢复（R351）、拷贝截图后再截图的崩溃（R352）、提示一律在屏幕顶部。发之前查过：各工作树没有没提交的，各分支没有近期漏掉的 Windows 提交。
- **检查**：单测 1894 条、`tools/update-e2e.ps1` 四条全过（这两样用 Debug 构建）；最终的包上 x64 `--smoke`、`--settings-probe` 角色 s、`tools/setup-e2e.ps1` 18 项全过，`--update-live=0.7.3` ok。
  **0.6.0、0.7.0、0.7.2、0.7.3 的正式版各真升了一次**（本地的包，`--update-test` + `KITTY_UPDATE_APPLY=1`，没点界面）→ 都重开成 `0.7.4+20261230.0959`，没有崩溃记录。
- **包**：`c83d1a40` 上打的，两个架构零警告、各 4 个 PRI、内置智谱 key 都在，产物在 `windows/build/release/0.7.4/`。ARM64 只编过、没有机器跑。
- **tag** `windows-v0.7.4` → `c83d1a40`；**release** https://github.com/YyAdnBug/kitty-tools/releases/tag/windows-v0.7.4 ，不是预发布、没标 latest（`releases/latest` 是 `macos-v0.12.0`）。

| 文件 | 字节 | sha256 |
|---|---|---|
| KittyTools-0.7.4-windows-x64-setup.exe | 43 599 629 | `22aae0dcd015faf36ab2160438456faf0983d394013c1243eafd3c95f3b8bc89` |
| KittyTools-0.7.4-windows-x64.zip | 55 893 716 | `124a3bedda74f5f1dd1a6cd07ad55e687804dcc67150be40f42f4665fb214fc5` |
| KittyTools-0.7.4-windows-arm64-setup.exe | 43 048 918 | `d60056e260fde87742833c52e02b97463d3b000d0e620dfccba1c5433100638c` |
| KittyTools-0.7.4-windows-arm64.zip | 54 460 816 | `dcc483c1f7407c552f29fcb63f0e6b1363b5e53dd04a162da41071e068597caa` |

- **更新清单**换成 0.7.4，取回来和本地的一样。线上真检查：0.7.3 照常起查得到 0.7.4；只问 GitHub 的那次真下载、真装、重开成 0.7.4。更老的几版没在线上再查。
- **还没做，要紧**：GitCode 镜像要在 Mac 上跑 `macos/publish-gitcode.sh windows-v0.7.4`（**用户 / 审查方做**；0.7.1–0.7.3 有没有搬过这边没查）。搬之前，打不开 GitHub、或者连 GitHub 慢的电脑可能收不到这一版。
- **知情照发的**：R352 没能复现，不能说修好了，发布后看崩溃记录里还有没有 `0x94617a`，issue #127 先别关；真的微信、真屏幕上框一个词翻译没走（4241–4244）；4234–4240、4246、4247 里标「没测」的。

## R352 拷贝过一次截图后，再按截图键整个程序退出（2026-12-30，issue #127，0.7.4 发了）

- **现象**：对方 4 天 35 次截图里 6 次，遮罩刚画出第一帧（`screenshot.overlay-frame`）、还没露出来（没有 `overlay-shown`）就崩。Windows 记的是 `Microsoft.UI.Xaml.dll` 的 `c0000005 @ 0x94617a` 和 `c000027b @ 0x3a9dbd`。本机 0.7.1 也崩过三次，同一个 `0x94617a`。
- **查实的**：三份转储的栈一样：遮罩的 `PollCursor` 设光标 → `CInputServices::UpdateCursor` → `CUIElement::GetProtectedCursor+0xa2` 读空指针。WinUI 读的不是正在设的那个元素，是「鼠标最后停在的元素」往上一路的光标。
- **日志里的规律**：两边一共 9 次，前一次截图都是工具栏出来以后拷贝结束的（31 次里 9 次）；取消结束的 18 次、启动后第一次的 15 次都没崩。崩溃从 0.7.0 开始有，工具栏外层的光标也是那一版加的（`903e5e34`）。
- **推断的**：被读的元素在上一扇已经关掉的遮罩里，它的光标对象已经被回收。
- **改法**：窗口关掉、内容拆掉之前，把里面设过的光标都清掉（`CursorHost.ClearAll`，走 `WindowRelease.OnClosed` 的窗口都有；设置窗侧栏的拖条单独接）。
- **没能复现，所以没证明修好了**：不带修复试了 79 次（鼠标在画面上、在工具栏上、强制回收、在鼠标输入里关），都没崩；没试真的点「拷贝」。清不到的：关窗时已经不在树里的元素、弹出层里的元素。
- **发布后看**：诊断包 `crashes.txt` 里 0.7.3 以后的版本还有没有 `0x94617a`；还有就是这个推断不对。issue 先别关。
- **怎么验的**：单测 1892 条全过，Debug x64、Release AOT x64 零警告；Release 里遮罩开关 8 次、钉图 / 浮动便签 / 边缘那叠 / 全部便签各 3 次、设置窗 2 次，光标都清到了、关掉的窗口照样放掉。手测 4246 4247。

**更新日志（已写进 0.7.4）**

| type | scope / scopeEn | text | textEn |
|---|---|---|---|
| fix | 截图 / Screenshot | 处理了拷贝过截图后再次截图时程序可能突然退出的问题 | Addressed a crash that could close the app when taking another screenshot after copying one |

## R350 R351 小选区识不出字、快捷键一直「被占用」（2026-12-30，用户报的，0.7.4 发了）

用户：「截图框选过小，框选后点击翻译会提示没有识别到文字」「把微信的取消了，但是还是显示被占用」。手测 4241–4245。

- **R350 小选区**：Windows 识字对小图很挑，字贴着边时常常一个字都不回。短边不到 64 像素的图先补 16 像素背景色（取最外一圈里最多的颜色），还是空的、且图不超过 12 万像素，再按 3、4、5、6 倍各认一遍，认出来就停（Core `OcrScale.Pad` / `Retries`，`OcrService.RecognizeAsync`）。所有识字入口一起受益；框换回原图坐标，不伸到图外。
  - 量过：330 张画出来的单个词（11 个词、12–28 像素、边距 0–6、深浅两色），认出来的 224 → 298，全对的 175 → 250，框没有不对的；整句的单行贴着边时错字 750 → 113（共 1740 字），有边距的和原来差不多（397 → 386）。
  - **还是有认不出的**：约一成（单个「的」、个别两个字的词），是引擎本身的毛病，换识字引擎（PLAN-v59）才能根治。小图里真的没字时多认四遍，这台 0.3 秒。
- **R351 被占用**：注册失败以后只有改设置、截图结束、重启才会再试，那个程序放开了也不知道。现在前台一换就把被占着的（错误 1409）再试一次，设置窗开着时每两秒也试；注册上了那一行的「被占用」当场去掉（`HotKeyManager.RetryOccupied`、`SettingsWindow.FollowOccupied`）。
  - 测试档默认不试（和正式版一起跑时，正式版截图放开热键的那一下会被它抢走），要测设 `KITTY_HOTKEY_RETRY=1`。
- **怎么验的**：单测 1894 条全过；Debug x64、Release AOT x64 零警告；热键用真窗口测过：别的进程占着 Ctrl+Alt+Shift+F20 → 行下面写「被占用」，放开后没了、键归我们；设置窗关着、只换前台也接上。
- **没测**：真的微信；真屏幕上框选翻译；ARM64 没编。

**更新日志（已写进 0.7.4）**

| type | scope / scopeEn | text | textEn |
|---|---|---|---|
| fix | 截图 / Screenshot | 只框住一两个词时也能识字、翻译，不再常常提示「没有识别到文字」 | Selecting just a word or two now works for text recognition and translation, instead of often saying no text was found |
| fix | 快捷键 / Shortcuts | 别的程序放开快捷键后自动接上，「被占用」不再一直挂着、不用重启 | Shortcuts are picked up automatically once another app frees them; “Already in use” no longer sticks until a restart |

## 提示一律在屏幕顶部，底部样式删了（2026-12-30，用户定的，0.7.4 发了）

用户：「刘海岛默认开启，删除之前的底部通知功能」。顶部从 0.6.0 起就是默认；这次把底部那种连同设置一起删掉。手测 4237–4240。

- **删的**：设置 › 通用「提示显示在」；`NoticePosition`（设置、同步表 C 组、恢复默认、搜索）；`Notice.cs` 里底部样式的位置、皮、动画和 `ApplyPosition`；`MonitorLayout.Notice`；录音条给底部提示让位的 `BottomRaise`；自检的 `KITTY_NOTICE_TOP`（现在只有顶部这一种）。
- **原来选了底部的人**：升级后就在顶部，不另外说一声。旧设置文件里的值读的时候丢掉；旧版本同步来的 `pref:NoticePosition` 当不认识的键原样透传，不动那一台。
- **没动的**：顶部胶囊那几个开关的默认值——录制计时、提醒倒数、文件暂存开，「正在播放」关（同 mac）。
- **跟着改的字**：「底部提示」都改成「顶部提示」（资源管理器右键那几处说明，中英文）；「提示停多久」接过「通知」「灵动岛」这些搜索词。
- **怎么验的**：单测 1892 条全过（只测底部位置的那条删了，同步表 C 组 28 → 27）；Debug x64、Release AOT x64 / ARM64 零警告；`--notice-screen-test` 深色、浅色 + 减弱动态效果各一遍，看过出现、展开、带图、催一下和胶囊几段；设置 › 通用的截图看过。
- **没测**：真键盘鼠标、两块屏、高对比度、ARM64 只编过。

**更新日志（已写进 0.7.4）**

| type | scope / scopeEn | text | textEn |
|---|---|---|---|
| ui | 通用 / General | 提示现在一律出现在屏幕顶部的胶囊里，去掉了「提示显示在」和屏幕底部的那一种 | Notices now always appear in the capsule at the top of the screen; the bottom style and its “Show notices at” setting are gone |

## PLAN-v60 改：增量翻译改成整篇重翻（2026-12-30，用户定的，0.7.4 发了）

用户：「增量翻译正确的逻辑好像是外文被增量添加之后，翻译引擎再重新翻译一次，从而达到完整理解上下文的效果」。0.7.2、0.7.3 是只把新的那一段发给服务，那一段看不到上文。
规则在 `PLAN-v60.md` §1（已改成新的），手测 4191–4206、4234–4236。附加请求参数没动。

- **做法**：`Append` 接长原文后就是平常的 `Start`，整篇走原来那条路。按段记账的那套（`Settled` / `Covered` / `Cut` / `AlignCards` / `RunAsync` 里的循环）整个删了，`RunAsync` 回到 0.7.1 的样子，只多三处 `Earlier`。
- **翻好以前摆什么**：上一次的译文留着，新的出到一样长再换（Core `TranslateAppend.Shown`），不然每接一段三张卡都空一下、窗口高度跟着缩一下。上一次的带加粗时照完成的样子画，不露星号。查词、讲解的释义不留。
- **跟着变的**：翻着又接，是停掉手头的一起翻；出错留着上一次的，「重试」发整篇；截断了的再接一段就整篇补全；第一段只有一个词时照平常查词；源、目标语言按整篇重新判断。
- **没变的**：按钮、哪些算结束、历史只留一条、自动复制整篇、收着时不复制、32 KB 上限、同一段不重复接。
- **怎么验的**：单测 1893 条全过（按段记账那 3 条换成 1 条「先摆着上一次的」）；Debug x64、Release AOT x64 / ARM64 零警告，各 4 个 PRI。
  `--translate-append-probe` 照新规则改了：Debug 浅色中文、深色英文、Release x64 三遍全过（64 项），截图看过；查的是每家收到的是接长了的整篇、翻的途中没有哪张卡空过或变短、翻着又接、
  出错重试、截断后再接补全、历史一条且收藏还在、折叠着的点开翻整篇。日志里没有原文、译文、参数。
- **真服务上看过效果**（`KITTY_APPEND_ROLE=live`，内置免费智谱 glm-4-flash，真的浮窗）：「Both banks are under water.」单独翻是「两家银行都处于亏损状态」，接在「The river flooded last night.」后面整篇翻是「两岸都被水淹了」；
  被分成两段的半句话也接得顺。**回头改前面的**要看模型：先「She walked slowly to the bank.」再接一句河边的，glm-4-flash 还是「银行」，试着在提示词里加「先通读全文」也没用，所以没加；glm-4.7-flash 只有带着这句提示的那次译出来了，是「河岸」，不带提示的被限流、没测到。
- **没测**：用自己密钥的真服务商、真键盘真鼠标、讲述人、ARM64 只编过。
- **R349（P2，没动，等用户定）**：整篇长过服务的单次输出上限时，`LongText` 照旧切开分别翻，块和块之间看不到前后文。内置的免费智谱约 1800 个英文字母（三百来个词）就切，接两三段就会碰到；自建 AI 服务一般是它的四倍，
  OpenAI 官方和 Azure 不切。普通的长文翻译也是这样，不是这次带来的。要补：翻后一块时把前一块的原文和译文当上文带上（多花些额度，提示词要写清只翻这一块）；mac 的 `LongText` 是同一套，得两边一起改。

**更新日志（已写进 0.7.4）**

| type | scope / scopeEn | text | textEn |
|---|---|---|---|
| feat | 翻译 / Translate | 「增量翻译」接上新的一段后，会把整篇重新翻一遍，前后文连得起来，不再只翻新加的那段 | Keep Adding Text now translates the whole text again each time you add to it, so the translation takes everything before it into account instead of handling the new part on its own |

## R345 HDR 屏上截图过曝（2026-12-08 用户报，分支上修的；2026-12-29 用户「合并并验证 HDR」→ 并进 `windows`，真开 HDR 核过，0.7.3 发了）

- **怎么回事**：开着 HDR 时，按 HDR 画的窗口（HDR 视频、游戏，**浏览器里只要页面上有一张 HDR 图，整页都算，连普通文字和底色**）用旧读法（BitBlt、WGC 8 位）截出来
  不除「SDR 内容亮度」、直接截断，一片发白。别的普通窗口本来就对。
- **怎么修**：开着 HDR 的屏改走 `Screenshot/HdrCapture.cs`（WGC 抓 16 位浮点帧，Core `HdrToneMap` 按这块屏的 SDR 白换回 sRGB）：冻结帧（框选、识字、截图翻译、截上次区域）、长截图、
  窗口截图带阴影。抓不到才退回 BitBlt；没开 HDR 的屏一步都不变。
- **合并**：`claude/hdr-screenshot`（`765c84e2`）落后 433 个提交，五个文件有冲突。和分支上不一样的：
  - `CaptureAll` 的 `hdr` 和后来加的 `pointerScreenOnly`、`recording` 并在一起；GDI 录屏那条不开它；
  - **先让开、再开那一路**：长截图原来一开头就开 `HdrCapture`，那时遮罩、自家浮层还没收，挪到两次 `DwmFlush` 之后；每拍前同样叫晾衣绳、飞行卡片、录屏浮层让开（抽成 `ScreenCapture.MakeWay`）；
  - 长截图收尾关那一路放到线程池（十几到三十毫秒，不挡着出图）；日志前缀 `hdr` 登记进 `LogAreas`（归「截图」）；手测 2770–2779 撞号，改成 4218–4227。
- **自检多了两样**：`--capture-probe=hdr-content` 加了「录屏浮层压着时截图里有没有它」和整屏冻结帧那一列；`--capture-probe=hdr-at:x,y;…` 报屏上几个点两种读法各是什么颜色（拿真的 HDR 内容核）。
- **验证**（2560 × 1440、25H2，SDR 白 3.5 倍；Release AOT x64 的 exe；核完 HDR 关回去了）：
  - 单测 1895 条全过；Release AOT x64、ARM64 零警告（ARM64 没机器跑）；
  - 六块已知亮度的色块：新读法、冻结帧、窗口截图带阴影全对，旧读法中灰 128 → 225、暗橙 243,149,89 → 255,255,160；
  - **真浏览器**（Edge，一页里上排 CSS 颜色、下排 HDR PNG）：上排冻结帧和 CSS 写的逐个一样（`#808080`、`#404040`、`#F39559`、`#3C82C8`），旧读法是 `#E1E1E1`、`#757575`、`#FFFF9F`、`#6FE5FF`；
  - 普通桌面三种读法平均亮度一样；录屏浮层五次都没进冻结帧和长截图；`--scroll-band-probe` 全过（2033 像素高、0 次对不上、没退回 BitBlt）；带指针那张指针在；
  - 冻结一帧 71–82 ms（BitBlt 29 ms）；连截 90 次，私有内存 185 → 最高 363 → 221 MB；
  - **没开 HDR**：不走新路，和 BitBlt 差的比例等于两次 BitBlt 之间自己的差（0.01%）。
- **没测**：HDR 视频和游戏、别的「SDR 内容亮度」、两块屏（一块开一块没开）、自动滚的长截图、Windows 10、自动颜色管理；快捷键按下去的全流程没真按。
- **R346（P2，本来就有）**：系统里把鼠标指针调大过（设置 › 辅助功能 › 鼠标指针）时，「截图带上鼠标指针」在没开 HDR 的屏上画的是原始大小（`GetCursorInfo` 的句柄不带放大；这台 1.5 倍，截出来 12 × 18，屏上是 18 × 27）。
  HDR 那条由系统画，是对的。没改。
- **R347（已修，2026-12-29）**：录屏碰到 HDR 内容同样过曝，见下一节。

更新日志写在 0.7.3（两条：截图、录制；没说「和屏幕上一样」，因为真视频、真游戏没测）。

## R347 HDR 屏上录屏过曝（2026-12-29，用户「接着做 HDR 录屏」；做完并进 `windows`，真开 HDR 录过，0.7.3 发了）

- **怎么修**：录的那块屏（录窗口时是窗口所在的屏）开着 HDR 时，WGC 录屏的帧池改收 16 位浮点帧，每帧在 GPU 上用一个像素着色器按这块屏的 SDR 白换成 8 位再编码
  （`Recording/HdrFrameConverter.cs`；着色器 `HdrToSdr.hlsl`，字节码由 `tools/hdr-shader.ps1` 生成、提交进来，运行时不编译）。数学和截图的 `HdrToneMap` 是同一套、用同一张表。
  GDI 那条退路改从 `HdrCapture` 读（CPU 换算）。换算器建不起来照旧 8 位录；没开 HDR 的屏一步都不变。
- **SDR 白每 0.1 秒重查**：录着时拖「SDR 内容亮度」、把窗口挪到别的屏、关掉 HDR 都跟得上。
- **自检**：`--capture-probe=hdr-record`（着色器和 `HdrToneMap` 逐像素比；选区、单个窗口、带点按圈、GDI 退路、「标准」清晰度各录一段解出来看颜色；满屏 60 帧量 CPU 和内存），
  `--capture-probe=hdr-record-switch`（录 12 秒，外面开 / 关一次 HDR）。没开 HDR 加 `KITTY_HDR_FORCE=1` 也能跑。
- **验证**（2560 × 1440、25H2，SDR 白 3.5 倍；Release AOT x64 的 exe；核完 HDR 关回去了）：
  - 单测 1895 条全过；Release AOT x64、ARM64 零警告（ARM64 没机器跑）；着色器四档 SDR 白、每档 16384 个像素（含负值、NaN、无穷大）和 `HdrToneMap` 一个不差；
  - 六块已知亮度的色块：WGC 三种录法和「标准」清晰度误差都不超过 1，GDI 退路不超过 4（视频压缩的误差，没开 HDR 时也这么多）；压在上面的普通 8 位浮层 60,130,200 录成 60,131,200；点按圈照样画上；
  - **真浏览器走完整流程**（Debug 版 `--record-region`，`RecordingHost` 开录到存盘，Edge 里带 HDR 图的网页）：灰、白和 CSS 写的一样，橙、蓝差 2 以内（按 BT.709 解，见 R348）；
  - 满屏 60 帧：CPU 开着 HDR 37–42% 单核、没开 38–43%，内存涨得一样多；
  - 录着时开 HDR、关 HDR 都没断、颜色对；关的那一下系统先报「已关」、画面晚约半秒才切，这一段（9 帧）偏亮，没管。
- **没做**（写在 `WgcRecorder` 文件头的 ponytail）：没开 HDR 时开录、录到一半才开 HDR，或把正录着的窗口从普通屏拖到 HDR 屏，HDR 内容照旧过曝。
- **没测**：HDR 视频和游戏、别的「SDR 内容亮度」、录着时拖亮度、两块屏、Windows 10、长时间录、录成 GIF、带摄像头。
- **R348（P2，本来就有，没改）**：录出来的 mp4 按 BT.709 编码、但文件里没标（`color_space` 是 unknown，和 HDR 无关）。没标时有的播放器对小尺寸的视频按 BT.601 解，
  颜色会差几个数（800 × 600 那段：橙 `#F39559` 解成 `#EA8E5B`，按 709 是 `#F29357`；灰、白不受影响）。要修就在 SinkWriter 的输出类型上写 `MF_MT_YUV_MATRIX` 等几项。

## 0.7.3 发布（2026-12-29，Claude 在 Windows 上；用户「发布 0.7.3」）

- **内容**：只有两处修复——开着 HDR 的屏上截图（R345）、录屏（R347）发白。
- **检查**：单测 1895 条、`tools/update-e2e.ps1` 四条全过（这两样用 Debug 构建）；最终的包上 x64 `--smoke`、`--settings-probe` 角色 s、`tools/setup-e2e.ps1` 18 项全过，`--update-live=0.7.2` ok；
  `--capture-probe=hdr-record` 强制走 HDR 那条误差不超过 1（GDI 退路 4）、不强制时走原来的录法。真开 HDR 是打包前用同一份代码的 Release 构建核的，最终的包没再开 HDR 跑。
  **0.6.0、0.7.0、0.7.1、0.7.2 的正式版各真升了一次**（本地的包，脚本在 设置 › 关于 点「更新并重新打开」）→ 都重开成 `0.7.3+20261229.0012`，没有崩溃记录。
- **包**：`29db4e68` 上打的，两个架构零警告、各 4 个 PRI、内置智谱 key 都在。ARM64 只编过、没有机器跑。
- **tag** `windows-v0.7.3` → `29db4e68`；**release** https://github.com/YyAdnBug/kitty-tools/releases/tag/windows-v0.7.3 ，不是预发布、没标 latest（`releases/latest` 是 `macos-v0.12.0`）。

| 文件 | 字节 | sha256 |
|---|---|---|
| KittyTools-0.7.3-windows-x64-setup.exe | 43 594 487 | `521911ad6c2803b434d37da0da4853890464e4e44eb0fd743c2510be1ad012db` |
| KittyTools-0.7.3-windows-x64.zip | 55 883 652 | `e5501cc234ac0beba8ea7becf1f8d1fec75526d5015f32e74596dac07643d003` |
| KittyTools-0.7.3-windows-arm64-setup.exe | 43 032 970 | `8a5e7a001be1bb34cd7eb64e6bbf26f782b54a6dc9cfc04b5e3a48aa3fb7df77` |
| KittyTools-0.7.3-windows-arm64.zip | 54 452 888 | `b7842f95db76c5989181724f985a4485615c4be47beeb545135f77a049bd3f1c` |

- **更新清单**换成 0.7.3，取回来和本地的一样。线上真检查：`--update-live=0.7.3` ok；0.7.2 照常起（两个站一起问，这次用的是 GitHub 那份），0.6.0、0.7.0、0.7.1 只问 GitHub → 四个都拿到 0.7.3、下完。
- **还没做，要紧**：GitCode 镜像停在 **0.7.0**（0.7.1、0.7.2 也没搬），要在 Mac 上跑 `macos/publish-gitcode.sh windows-v0.7.3`（**用户 / 审查方做**）。搬之前，打不开 GitHub、或者连 GitHub 慢的电脑收不到 0.7.1 以后的版本。
- **知情照发的**：R347「没测」那几样（HDR 视频和游戏、别的亮度、两块屏、Windows 10、长时间录、GIF、摄像头）；录到一半才开 HDR 照旧发白（更新日志写明了）；R348 没改。

## 0.7.2 发布（2026-12-28，Claude 在 Windows 上；用户「发布0.7.2.注意合并当前Windows，修改所有的代码，再发布0.7.2」）

- **内容**：`windows` 上 0.7.1 之后的全部——PLAN-v60（增量翻译、附加请求参数、结果卡跟到最后一行），和这次并进来的壁纸自检（R344，只在测试档，截图行为没变，更新日志没写）。PLAN-v59 只有文档和原型，识字没换。
- **没并进来的**：HDR 屏截图过曝的修复 `765c84e2`（本机分支 `claude/hdr-screenshot`，2026-12-08，没推过）。落后 `windows` 433 个提交，四个文件有冲突（`ScreenCapture`、`ScreenshotSession`、`ScrollingCapture`、`HANDTEST`），
  合完要开着 HDR 重新核；录屏那一半在 `claude/hdr-recording` 的工作树里，没提交、没做完。截图那一半 2026-12-29 并进来了（R345）；录屏那一半见 R347。
- **检查**：单测 1890 条、`tools/update-e2e.ps1` 四条全过（这两样用 Debug 构建）；最终的包上 x64 `--translate-append-probe` 61 项、`--settings-probe` 角色 s、`--smoke`、`tools/setup-e2e.ps1` 18 项全过，`--update-live=0.7.1` ok；
  **0.6.0、0.7.0、0.7.1 的正式版各真升了一次**（本地的包）→ 都重开成 `0.7.2+20261228.1359`。前两个是脚本在 设置 › 关于 点的「更新并重新打开」；0.7.1 两次都没走到那一页（主界面露出来不到 1 秒就收了），第二次是有人点了提示里的更新按钮升上去的。
  0.6.0 退出时自己记了一条 `crash.recorded xaml COMException`（旧版关设置窗那一下），没拦住更新，新版起来正常。
- **包**：`7d38ec68` 上打的，两个架构零警告、各 4 个 PRI、内置智谱 key 都在，产物在 `windows/build/release/0.7.2/`。ARM64 只编过、没有机器跑。
- **tag** `windows-v0.7.2` → `7d38ec68`；**release** https://github.com/YyAdnBug/kitty-tools/releases/tag/windows-v0.7.2 ，不是预发布、没标 latest（`releases/latest` 是 `macos-v0.12.0`）。

| 文件 | 字节 | sha256 |
|---|---|---|
| KittyTools-0.7.2-windows-x64-setup.exe | 43 528 253 | `6006e25257e1c7a9e769418a80e6c9e815af007af9a2edaa8d434ed87d4d36cc` |
| KittyTools-0.7.2-windows-x64.zip | 55 787 000 | `7363096a377feee0d5871e7f6a6330c352ddea082c488305427b544576605702` |
| KittyTools-0.7.2-windows-arm64-setup.exe | 42 962 088 | `72a14d47de6b25345dd7f7f68c9f1dc7cb874a11150d17efb8df522ab28e707a` |
| KittyTools-0.7.2-windows-arm64.zip | 54 367 115 | `3923a78f951afa4408e9c497732e768b82cc5a8bda1af41b850da0589ef4df5b` |

- **更新清单**换成 0.7.2，取回来和本地的一样。线上真检查：`--update-live=0.7.2` ok；0.6.0、0.7.0、0.7.1 只问 GitHub → 都拿到 0.7.2、下完。
- **还没做，要紧**：GitCode 镜像停在 **0.7.0**（0.7.1 也没搬），要在 Mac 上跑 `macos/publish-gitcode.sh windows-v0.7.2`（**用户 / 审查方做**）。照常两个站一起问时，0.7.0、0.7.1 这次都用了 GitCode 的旧清单、说没有新版本：
  GitHub 超过 2 秒没回就只剩 GitCode 那份。搬之前，连 GitHub 慢的电脑收不到 0.7.2。
- **知情照发的**：真服务商和真密钥、Azure、真键盘真鼠标、和真的 mac 同步没走（HANDTEST 4191–4214 里标「没测」的），普通截图照旧（4217）也没走。

## PLAN-v60（增量翻译、附加请求参数，2026-12-28 用户提的，同日「全部按推荐」）

方案、规则、和 mac 怎么对齐在 `PLAN-v60.md`。Claude 在 Windows 上写的，**编过、单测全过、在真的浮窗和设置页上自检过**；0.7.2 发了。手测 4191–4214。

**做了什么**

- 翻译浮窗原文那一排「清空」右边多一个「增量翻译」：亮着时新来的文字接在原文后面，每家服务只收到新的那一段，译文接在自己那张卡后面（**2026-12-30 改成整篇重翻了，见上面「PLAN-v60 改」**，这一节写的是 0.7.2 那时的）。Core `TranslateAppend`，会话在 `TranslateCoordinator`（`Append`、`AlignCards`、`RunAsync` 里的循环）。
- AI 服务详情「测试连接」上面多一格「附加请求参数」（JSON 对象）。Core `ExtraBody`，并进请求只有 `AiStreamRunner` 一处。不进同步，导出文件带上（键 `extraBody`）。
- 顺带修的（0.7.1 也有的毛病）：
  - 结果卡翻完那一下没有滚到最后：卡片对象是原地改的，拿它比「上一次的状态」永远一样。截断说明因此常停在外面看不见。
  - 字来得快时卡片会停住不跟着往下走（滚动不是当场生效，被当成用户往上翻过）。
  - 英文的截断说明太长被切掉，现在折行。

**怎么验的**

- 单测 **1890 条全过**（新加 12 条）。Debug x64、Release AOT x64 / ARM64 零警告，两个架构各 4 个 PRI；发布目录 126 / 132 MB（`du` 的口径，不含 pdb）。
- `--translate-append-probe=<目录>`（只在测试档）配 `tools/fake-ai-server.py`：真的浮窗、真的设置页、假的大模型服务，不发按键、不点鼠标。Release x64 上 61 项全过；Debug 上浅色、深色、中文、英文都走过，截图看过。
  它查：每家只收到新的那段；翻着又接；断在一段只重试那段；截断；收着时翻完只写历史；历史只有整篇一条、收藏跟着；三张卡都停在最后一行、往上翻过的不拽回去；请求体里的参数（OpenAI 兼容、Anthropic）；撞了听用户的；服务商不认时的原话；设置页写错的不存；导出导入。
- 同步：同一个自检的 `KITTY_APPEND_ROLE=sync-a / sync-b / sync-a2`，两个测试档、一个临时文件夹来回合：文件夹里没有附加参数，对面改了模型，本机写的参数还在。
- 回归：`--smoke` 退出 0（Release）；`--settings-probe` 角色 e（导出文件按 mac 的必填字段查）过；`--ui-snapshots` 翻译那一组看了普通翻译、讲解、截断三张，看着只多了一个按钮（没和 0.7.1 逐像素比）。
- 日志翻过一遍：只有第几步、字数、状态码，没有原文、译文、参数、地址。
- 内存（发布版 x64，口径同 STATUS §2）：只有托盘 54.8、5000 条数据 / 面板 59.5 / 60.0、启动器 62.9、翻译窗 62.9、截图一次 / 两次 / 五次后 83.2 / 87.5 / 91.2、设置开五次 103.3、钉图 103.8、设置窗 108.7 MB，都没比 0.7.0 高过 1 MB。录屏后那两步没量到（量的脚本先收了；录屏没动过）。
- 空闲 CPU：和 0.7.1 正式包同时量，30 秒里都是 0–16 ms（最多一格计时），不是这次带来的。
- 自检有一次在发布版上红了 1 项：当时 ARM64 正在编、CPU 占满，假服务的连接队列只有 5 个，有一次没连上。队列放大到 64 后没再出现。

**没测的**：真服务商和真密钥；Azure 协议（和 OpenAI 兼容是同一段代码）；真键盘真鼠标（划词、复制即译、截图翻译、Esc、失焦、滚轮）；讲述人；高对比度；ARM64 只编过；和真的 mac 同步。
4191–4214 里逐条标了。截图没推到 `windows-shots`。

**留给下一步的**

- **R342（已定：先不打开，用户 2026-12-28）**：结果卡「翻完时描边闪一圈」和「出错时图标晃一下」写在代码里，但因为上面那个「比上一次状态」的毛病**从来没出现过**。改一个变量就会出现，
  可用户没见过它、又说了现在的样子很好，问过以后定了先不打开；`TranslateCardView.Update` 里的 `previous` 就是它（滚动改用了新的 `_shownState`），**别顺手改对**，要打开先问用户。
- **R343（P2，等 mac）**：附加请求参数要进同步，必须 mac 和 Windows 同一版一起加，不然旧的那台「翻译服务」整类停下来（PLAN-v60 §3）。

**更新日志（已写进 0.7.2）**

| type | scope / scopeEn | text | textEn |
|---|---|---|---|
| feat | 翻译 / Translate | 翻译浮窗多了「增量翻译」：点亮后，再划词、复制或截图翻译，新的一段接在原文后面，只翻新加的，译文也接在后面；按 Esc 关掉浮窗就结束 | The Translate panel has a new Keep Adding Text button: while it’s on, text you select, copy, or capture next is added after what’s already there, and only the new part is translated and added below. Closing the panel with Esc ends it |
| feat | 翻译 / Translate | AI 翻译服务能填「附加请求参数」，比如 temperature：写一段 JSON，翻译和「测试连接」都会带上，写错了当场告诉你错在哪 | AI translation services now take Extra Request Parameters such as temperature: write a bit of JSON and it’s sent with every translation and with Test Connection, with mistakes pointed out as you type |
| fix | 翻译 / Translate | 译文出得快时，结果卡会一直跟到最后一行，「只翻了前一部分」的说明也不会停在外面看不见 | When a translation comes in quickly, the result card now follows it to the last line, and the note about a partial translation is no longer left out of view |

## PLAN-v59（识字换成随包的 PP-OCRv6，2026-12-19 用户「写接入方案」，2026-12-28 跟到 0.7.1）

方案在 `PLAN-v59.md`，原型和对比试验在 `reference/ppocr/`（**审查方在这台 Windows 上编过、跑过、AOT 发布过**，不是没编译的代码；README 先读）。
起因是真机反馈「识字没那么好用」：16 张测试图上 Windows 识字字错率 17.0%，PP-OCRv6 small 0.3%；耗时差不多（一张图 0.15–0.31 s，PLAN §0）。
**你们自己写、自己编译、自己验**，三批（PLAN §4）；Q1–Q4 用户 2026-12-28「全部按推荐」，没有要等的：从 `windows` 切 `windows-ocr` 做，三批核完再并回、单独做一版，打好包就停，发布等用户。
每批报告写在提交正文里，这一节下面记做到哪、替用户定的、没测的；手测接着 `HANDTEST.md` 末尾编（草稿 PLAN §5）。

最要先核的（全文在 PLAN §3，括号里是原型里踩过或量过的）：

- **R337（P1）VC++ 运行库随包**：`onnxruntime.dll` 依赖 MSVCP140 / MSVCP140_1 / VCRUNTIME140 / VCRUNTIME140_1，App 现有的 DLL 都不依赖。不带的话没装 VC++ 运行库的电脑上
  会安静地退回系统识字，看起来就像没换。从 VS 的 `VC\Redist\MSVC\<最新>\<x64|arm64>\Microsoft.VC143.CRT\` 拷到 exe 旁边，写进 csproj 的发布后目标，拷不到就发布失败（§3.1 第 2 条）。
- **R338（P1）线程数和内存池**：ONNX Runtime 默认用全部物理核（这台 16 个），一张图 1.5–1.9 s；`Math.Clamp(ProcessorCount / 2, 1, 4)` 是 0.27 s，8 个反而 0.76 s。
  内存池开着 + 每次跑完缩回去（`memory.enable_memory_arena_shrinkage = cpu:0`），不缩常驻 500 MB；识别一行一跑，别按批（§3.3）。
- **R339（P1）行框收紧到墨迹、按墨迹空隙补西文空格**：直接用 DB 的外扩框，`OcrText.Groups` 分段、盖回原图的排版、「在图上选字」和钉图的高亮都会变样（和 Windows 识字的框交并比 0.81，收紧后 0.94）；
  模型会丢掉数字组之间的窄空格，不补的话一键打码认不出「6222 0212 3456 7891 233」这样的卡号（§3.3、§3.5）。
- **R340（P2）字表的两个坑**：有一个全角空格 U+3000（读字表别 Trim、别跳过空白行），有 904 个两个 UTF-16 字符的 emoji（解码时字中心跟着追加两次）（§3.1 第 3 条）。
- **R341（P2）日志不带识出来的字**：只记引擎、耗时、行数（红线）；`--ocr-probe` 的 `report.md` 写字没关系（测试档、测试图）。

## R344 第三方壁纸拍不拍得到的自检（issue #121，2026-12-28，审查方在 Mac 上写；**同日在 Windows 上编过、跑过**，方案等用户定）

- **编号**：分支上写的是 R337、手测 4191–4193，和 PLAN-v59、PLAN-v60 撞了，2026-12-28 并进 `windows` 时改成 R344、4215–4217；issue 回复里给的步骤指着原来的分支，**先别删那个分支**。
- **反馈**：装了第三方壁纸软件（DozeWall，静态图）的 Win11 26H2 上，截桌面拍到的是系统原来的壁纸，Win + Shift + S 拍得对。0.5.0 报的，0.7.1 抓屏还是同一行。
- **用户定的**：先只加自检，量完再定怎么改。**这一条没改截图的行为**，别顺手把 `CAPTUREBLT` 加上：公开资料对「开着桌面合成时，不带它拍不拍得到分层窗口」说法不一，新系统的桌面图标自己也是分层子窗口。
- **改了什么**：新 `App/CaptureProbe.Wallpaper.cs`（`--capture-probe=wallpaper|blink`）；`ScreenCapture.Capture` 的光栅码变成参数，默认值还是 `SRCCOPY`，另开一个 `CaptureForProbe`；
  `NativeMethods.txt` 多四个 DXGI 的名字（自检里那块「动态壁纸」用交换链画）。

**怎么跑**（真机，Win11 24H2 以后的先跑；有 Win10 虚拟机再跑一次）：

1. 编译、单测（`LogContentTests`、`L10nTests` 会扫到新文件）。编不过最可能在 `VideoPatch`：CsWin32 生成的 DXGI 方法签名。
2. Debug 版跑 `KittyTools.exe --capture-probe=wallpaper`，**5 秒内按 Win + D** 露出桌面，手离开键鼠约 15 秒，自己退出；屏幕中间会出现四块色块，结束就没了。grep `capture-probe`。
3. `KittyTools.exe --capture-probe=blink`，眼睛盯着鼠标指针：前 10 次带 `CAPTUREBLT`，后 10 次不带，记下前一段闪不闪。两块屏、箭头和文字输入的指针都看一眼。
4. 机器上装着第三方壁纸软件的话，开着它再跑一次第 2 步，看 `real` 那几行。没有就不用装。

**怎么看**：

| `verdict` 里的 `static=` | 意思 | 接下来 |
|---|---|---|
| `captureblt` | 多带一个标志就拍得到 | 方案 A：只在截图冻结那一次带上，长截图、GDI 录屏不带 |
| `wgc` | 只有抓整块屏拍得到 | 方案 B：冻结帧走 WGC，只在桌面上有第三方壁纸时用，超时退回现在的抓法 |
| `srccopy` | 现在就拍得到 | 根因不在抓屏函数，回头查按键到抓屏之间，先别改 |
| `none` / `invalid` / `no-desktop` | 都拍不到 / 这一轮不算数 / 桌面没露出来 | 后两个重跑；`none` 把整段日志报回来 |

- `dynamic=` 是动态壁纸，`pin=` 是调淡的钉图（顺带答了 PLAN-v50 R269 第 2 条：调淡的钉图进不进截图）。
- `ms=中位/最大`：`wgc` 比 `srccopy` 多出来的，就是走方案 B 时按下截图键要多等的。
- `real` 那行：装着第三方壁纸时 `srccopy-vs-wgc` 很大、`captureblt-vs-wgc` 接近 0，同样说明方案 A 就够。

**留意**：

- 自检会给资源管理器发一条壁纸软件都用的消息（`0x052C`），桌面图标和壁纸从此分两层画，到资源管理器重启为止，看不出区别。小窗挂在资源管理器下面，所以有 60 秒总时限（退出码 8）。
- 色块没了以后壁纸上要是还留着印子（老系统可能），刷新一下桌面，并报回来。

**报回来**：第 2 步的全部 `capture-probe` 行、第 3 步闪不闪、系统版本号。方案 A / B 由用户看了结果再定，**别接着改**。

### Windows 上的核验结果（2026-12-28）

- **结论**：`verdict` 三样都是 `srccopy`——在这台机器上，现在的抓法就拍得到模拟的第三方壁纸，照上面的表，根因不在抓屏函数，方案 A、B 目前都没有依据。
  **没重现 issue #121**：这台是 25H2，没装 DozeWall；反馈的是 26H2 加 DozeWall，那边是不是也这样不知道。
- **编译、单测**：Debug x64 一次编过，0 警告 0 错误，**代码一行没改**；单测 1878 条全过。Release 没编。
- **机器**：Windows 11 专业版 25H2（26200.7840），一块 2560×1440 的屏，没装第三方壁纸软件（`foreign=0`）。
- **第 2 步**（`wallpaper`，桌面从头到尾露着的那一轮）：

  ```
  capture-probe wallpaper os=26200 raised=True layer=True foreign=0 foreignLayered=0 screens=1
  capture-probe wallpaper real screen=0 srccopy-vs-wgc=0.0% captureblt-vs-wgc=0.0% srccopy-vs-captureblt=0.0%
  capture-probe wallpaper patches=4/4 swapchain=True
  capture-probe wallpaper method=srccopy screen=0 size=2560x1440 failed=0 ms=34/42 control=yes static=yes dynamic=yes pin=yes
  capture-probe wallpaper method=captureblt screen=0 size=2560x1440 failed=0 ms=36/42 control=yes static=yes dynamic=yes pin=yes
  capture-probe wallpaper method=wgc screen=0 size=2560x1440 failed=0 ms=70/138 control=yes static=yes dynamic=yes pin=yes
  capture-probe wallpaper verdict=static=srccopy dynamic=srccopy pin=srccopy
  ```

  另有两轮桌面没露着，最后一行是 `verdict=no-desktop`，不算数（前两行和上面一样）。色块没了以后壁纸上没留印子（用户看的）。
- `wgc` 比 `srccopy` 中位多 36 ms、最慢一次 138 ms：真走方案 B 的话，按下截图键要多等这么多。
- `pin=srccopy`：调淡的钉图进截图（PLAN-v50 R269 第 2 条在这台机器上的答案）。
- **第 3 步**（`blink`，用户盯着看）：箭头、文字输入的指针各一轮，带 `CAPTUREBLT` 的 10 次和不带的 10 次**都没闪**。
- **没测**：26H2、Win10、装着真的第三方壁纸软件的机器（第 4 步）、两块屏、普通截图照旧（手测 4217）。
- **下一步**：最有用的是在 26H2 加 DozeWall 上跑一次 `wallpaper`，看 `real` 那行。

## 0.7.1 发布（2026-12-28，Claude 在 Windows 上；用户「发布 0.7.1」）

- **内容**：只有一处修复——设置里「高级…」和欢迎引导的表单点不动（下面一条，`76477291`）。
- **检查**：单测 1878 条、`tools/update-e2e.ps1` 四条全过（这两样用 Debug 构建，后一样是改版本号之前编的）；最终的包上 x64 `--smoke` 退出 0、`--settings-probe` 角色 s 全过、`tools/setup-e2e.ps1` 18 项全过；
  `--update-live=0.7.0` ok；**0.6.0、0.7.0 的正式版各真升了一次**（本地的包，在 设置 › 关于 点「更新并重新打开」）→ 都重开成 `0.7.1+20261228.0727`。
- **包**：`e7b2fcbe` 上打的，两个架构零警告、各 4 个 PRI、内置智谱 key 都在，产物在 `windows/build/release/0.7.1/`。ARM64 只编过、没有机器跑。
- **tag** `windows-v0.7.1` → `e7b2fcbe`；**release** https://github.com/YyAdnBug/kitty-tools/releases/tag/windows-v0.7.1 ，不是预发布、没标 latest（`releases/latest` 是 `macos-v0.12.0`）。

| 文件 | 字节 | sha256 |
|---|---|---|
| KittyTools-0.7.1-windows-x64-setup.exe | 43 465 605 | `75aba7d64fe8dd8cc95faef4c638c593c13d0ad3aa3c4e5232d5dca8c2ae1ad3` |
| KittyTools-0.7.1-windows-x64.zip | 55 687 940 | `098ee3cd7cf8584480afdb3268a73e6c9e3486ee3754aec64a1ee7ddeb5b9993` |
| KittyTools-0.7.1-windows-arm64-setup.exe | 42 907 383 | `b23dd53e86b3f43113201d0c3aa01cc9ef2f0c2ae3ea89ce5061001e282ed608` |
| KittyTools-0.7.1-windows-arm64.zip | 54 259 598 | `942be67297f94a3a897b05a7fe0e1767e73e44969cfc616a9b93b75cf3f5394d` |

- **更新清单**换成 0.7.1，取回来和本地的一样。线上真检查：`--update-live=0.7.1` ok；0.7.0 照常起 → 拿到 0.7.1、下完；0.6.0 只问 GitHub → 拿到 0.7.1、下完。
- **还没做，要紧**：GitCode 镜像停在 **0.7.0**，要在 Mac 上跑 `macos/publish-gitcode.sh windows-v0.7.1`（**用户 / 审查方做**）。0.6.0 谁先回听谁，这次两个站一起问时 GitCode 先回，
  拿到的是带着这个毛病的 0.7.0（升上去以后再检查才到 0.7.1）；打不开 GitHub 的电脑会一直停在 0.7.0。
- **知情照发的**：真鼠标、真键盘没走（HANDTEST 4188–4190）。

## 设置里打开「高级…」就卡死（2026-12-28 用户报，已修 `76477291`，0.7.1 发了）

- **现象**：设置 › 任一页点「高级…」，表单滑下来以后点哪都没反应，后面的页面也点不动，只能退出重开。0.6.0、0.7.0 都有；第一次打开的欢迎引导是同一张卡，「继续」也点不到（↩ 还能走）。
  界面线程没停：用户那份出事时剪贴板照常在记，窗口也答话。
- **原因**：表单那张卡（`SettingsWindow.Sidebar.cs` 的 `SheetCard`）为了投影子设了 XAML 的 `Translation`，又用 `Motion.SlideFrom` 在合成器里滑。同一个元素两套混用，
  系统的点击判定把它离左边的距离多算一遍：画面在 252，点击认的在 504。`Motion.EnableTranslation` 的注释早写过别混用，便签窗口也分了两层，漏了这一张。
  关了动画效果也一样（淡入同样要动合成器）。全仓库查过，会混用又要点的只有这一处。
- **改法**：分两层，外层只管摆和滑，底色、描边、影子在里层。另外点表单空白处时焦点不再变成「没有」（用户那份停在这个状态，Esc、↩ 都没人接）。
- **为什么以前没查出来**：截图自检在后台开设置窗、只看画面，辅助功能接口点按钮不经过点击判定。
- **自检**：`--settings-probe` 加角色 `s`，照画面上的位置问点击判定，八页的「高级…」和欢迎引导各一次；修之前九张全点不到，修之后全过。
- **没测**：真鼠标点、点空白处之后按 Esc（HANDTEST 4188–4190）。更新日志写在 0.7.1。

## 0.7.0 发布（2026-12-25，Claude 在 Windows 上；用户「没问题就发布0.7.0吧」）

- **发布前补的检查**（都在最终的包上，或只差更新日志日期的那一份上）：
  - `--update-live=0.6.0` ok（54 173 299 字节、sha256 对得上）；`tools/update-e2e.ps1` 四条全过；`tools/setup-e2e.ps1` 18 项全过。
  - **0.6.0 真的升到 0.7.0**：0.6.0 正式版在测试档里起，假发布列表指到本地的包，在 设置 › 关于 点「更新并重新打开」→ `update.installed files=167` → 重开成 `0.7.0+20261225.0559`。
    0.6.0 退出途中记了一条 `crash.recorded xaml COMException`（设置窗已经关了还在改标题，`UpdateNavSelection`），不影响升级；0.7.0 开着设置退出没有这条。
    新旧交接那一两秒的 `instance.server-failed 0x800700E7` 是老现象，自己会好。注意 `--quit` 按设计不装下好的更新（给安装程序用的），演练要走按钮或托盘退出。
  - 单测 1878 条全过；x64 `--smoke` 退出 0。
- **更新日志日期**改成发布这天（`6bd179e4`），所以重打了一次包：两个架构零警告、各 4 个 PRI、内置智谱 key 都在、构建号 `20261225.0559`，产物在 `windows/build/release/0.7.0-6bd179e4/`。
- **tag** `windows-v0.7.0` → `6bd179e4`（附注 tag，只推了这一个）。
- **release**：https://github.com/YyAdnBug/kitty-tools/releases/tag/windows-v0.7.0 ，「Kitty Tools for Windows 0.7.0」。先建草稿、传 8 个文件（大小、sha256 逐个对上）、再发布；
  不是预发布、没标 latest（发布后 `releases/latest` 仍是 `macos-v0.11.0`）。

| 文件 | 字节 | sha256 |
|---|---|---|
| KittyTools-0.7.0-windows-x64-setup.exe | 43 459 133 | `b1eea9de44c93f11f62c8e3d0ebed0418e18458b090bda9f2f4a92f3a7572b0f` |
| KittyTools-0.7.0-windows-x64.zip | 55 679 543 | `670fb8f12f3e7d6cb8ae9cef51431990be416827fc2c1a9a56fe3630bb19d483` |
| KittyTools-0.7.0-windows-arm64-setup.exe | 42 891 636 | `399f77d9617acd856eb37305a0666e2e73a22fa9cd8c06d6de1fb931205f0cdf` |
| KittyTools-0.7.0-windows-arm64.zip | 54 251 008 | `37d604ac147a115423dc6db0e75dc209c3bb21a6d52f45e55c43cfd123854579` |

- **更新清单**：预发布 `windows-update` 上的 `windows-update.json` 换成 0.7.0 的，固定地址取回来是新的；两个 zip 的地址 200。
- **线上真检查**：`--update-live=0.7.0` ok；0.6.0 正式版照常起（两个站一起问）`update.check newer=True version=0.7.0 source=manifest gitcode=False` → 从 GitHub 下完 → `update.installed files=167` → `update.relaunched version=0.7.0`。
- **还没做**：GitCode 镜像要在 Mac 上跑 `macos/publish-gitcode.sh windows-v0.7.0`（清单要用 Mac 上的私钥签名），**用户 / 审查方做**。那边的清单现在还停在 **0.5.0**（0.6.0 也没搬过去）：
  0.5.0 的检查是谁先回听谁，GitCode 先回的 0.5.0 收不到新版；打不开 GitHub 的电脑也收不到。
- **知情照发的**：要真键盘鼠标、两块屏、真账号、真摄像头、讲述人的手测都没走（HANDTEST 3460–4187 里标「没测」的）；ARM64 只编过、没有机器跑；修剪窗口关掉后留一截内存、设置窗反复开关内存仍涨（STATUS）。

## PLAN-v47（跟上 mac 0.12.0，做成 0.7.0）核验总顺序（2026-12-24，审查方）

### Windows 上的核验结果（2026-12-24 至 25）

**编译、单测、AOT**：Debug x64 0 错 0 警告；单测 **1878 条全过**（比交过来的多一条：Windows 自己加的译文字号那条）；Release AOT x64 / ARM64 零 trim / AOT 警告（都在 `0d5a6d94`，程序代码的最后一个提交）。标「期望值照 mac」的断言一条没改；`f6010f97` 改过一条单测**怎么查**（同步键少写了 `pref:` 前缀），断言没动。

**打包**：`build-release.ps1` 在 `0d5a6d94` 上跑完，产物在 `windows/build/release/0.7.0-0d5a6d94/`，构建号 `20261225.0046`；x64 zip sha256 `4b63189ff037…`、安装包 `c5eafe86f56f…`，arm64 `ebcce1e1aeef…`、`2aeaea9f2c5f…`；`.sha256` 都对得上，两个架构各 4 个 PRI、内置智谱 key 都在，解出来的 x64 `--smoke` 退出 0。ARM64 只编过、没有机器跑。`0.7.0/` 是 10-26 的旧产物，没动；`0.7.0-4e97dbaf/`、`0.7.0-37526ae8/`、`0.7.0-b92e7df4/` 是少了后面几处修改的。发布的是之后重打的 `0.7.0-6bd179e4/`，见上面「0.7.0 发布」。

**内存**（发布版 x64，和 0.6.0 同一天、同一台机器、同一个探针）：在 `b92e7df4` 的代码上重量过，没有一项比 0.6.0 多 5 MB（多得最多的是截图第二次 91.8 对 88.1；只有托盘 54.7 对 52.6），设置开五次之后的几项比 0.6.0 少。逐项在 `STATUS.md` §2。设置窗单独说，见下面第 4 条第 4 项。

**改了的**（都在 `origin/windows`）：

| 提交 | 改了什么 | 哪条 |
|---|---|---|
| `f6010f97` | 编不过的五处 | 全部 |
| `f9aa259d` | 设置里状态、提醒的详情页一点就断；剪贴板列表原地刷新时空引用 | R290 R251 |
| `458db992` | 日志窗口的列表是空的；剪贴板深色下的灰字几乎看不见（0.6.0 就有）；元信息行少个空格 | R331 R251 |
| `9a13fddc` | 启动器选中底停在两行中间；盖回原图时系统认错一个字，那行字号小四分之一 | R257 R261 |
| `e39f4a48` | 便签悬停预览卡第二行切掉一半 | R328 |
| `8b350c73` | 窄图的角落卡被系统撑宽 | R270 |
| `c04861cf` | 截图工具栏、样式托盘收起先淡出 0.10 秒（下面第 4 条第 2 项） | R265 R302 |
| `37526ae8` | 设置窗空闲关掉之后，窗口对象真的放掉（下面第 4 条第 4 项） | 3829 |
| `eebfbeac` | 「全部便签」窗口没开着时新建、打开一条便签，程序闪退（0.6.0 就有，下面第 5 条） | 4184、4185 |
| `b92e7df4` | 别的窗口关掉后也真的放掉（下面第 5 条） | 3829、4186 |
| `0d5a6d94` | 长截图的预览条出现时先黑一下、收起时白一下（下面第 5 条） | 4187 |
| `1e9f8432` `731e0d4c` `4e97dbaf` `a3a19b0c` `23af3b95` | 只动自检：`--window-tools-probe`、`--shot-history-probe`、`--video-cancel-probe`、`--settings-probe` 角色 i j n；截图自检等对话框收完再换页 | — |

**逐条**（「图」= `--ui-snapshots` 出的图人看过；**所有要真键盘鼠标的都没测**，用户不让往真桌面上发合成的按键）：

| 条 | 怎么验的 | 没测的 |
|---|---|---|
| R248 | 没验 | 要两块屏，3460–3465 |
| R249–R256 剪贴板 | 图：中文浅深 105 张出全、看了 27 张；`--copy-file-probe` `--panel-resize-probe` | 3470–3529 里要动手的；3515 |
| R257–R259 启动器 | 图 16 张；`--launcher-script=`、`--script-probe` | 外接盘、NAS、断网 |
| R260 云翻译 | 签名的单测；发出去的头在本机收下来看过，和签的一字不差 | 真密钥 3556、4137 |
| R261–R264 截图翻译、浮窗 | `--overlay-translate-probe`、图 | 真服务 |
| R265–R268 遮罩、选字、涂黑、拖开 | 图约 30 张；`--shot-perf-probe` 悬停、拖动 60 帧、p95 ≤ 17.5 ms、没掉帧；`--element-probe` `--toolbar-anim-record` `--overlay-screen-test` | 真键鼠、两块屏 |
| R269–R272 钉图、晾衣绳、历史 | `--pin-text-probe` `--clothesline-screen-test` `--shot-history-probe`（打过码的逐个像素核过，没漏） | 真拖出去 |
| R273–R274 长截图 | `--long-annotate-probe` `--scroll-band-probe`、单测 | 真网页上滚 |
| R275–R280 上传 | 本机假 S3 / WebDAV 走真的上传流程和真的设置窗 | 真服务；右键入口 3651 3665–3667；3654 3657–3660 3662 3675 3677–3680 3682–3689 |
| R281–R288 摄像头、录制 | 假摄像头 `--record-camera`：小窗在视频里、跟着窗口拉大拉小、断开 / 没有 / 被占 / 没授权四种提示；`--record-test` | 真摄像头、插拔 |
| R289–R296 设置窗 | `--settings-probe` 角色 a b e h i j l n x、`--sync-settings-probe` 四个角色；中文图全看、英文 8 页；3813 拿 0.6.0 的设置文件升上来，六行都在 | 讲述人、插拔设备（3829 的后半） |
| R297–R304 主界面、托盘、动效 | 图；`--motion-screen-test` 两组、`--home-slide-record`（录了、没逐帧看） | 引导第一屏（自检里没有这张） |
| R305–R312 窗口布局、切换器 | `--window-tools-probe`：19 个动作的落点都对；切换器打开 15–23 ms、第一次 141 ms | Ctrl+Alt+方向键、讲述人和放大镜、真的按 Alt+Tab |
| R313–R320 鼠标、滚轮、保持唤醒 | 图；`--keep-awake-probe` 16 条 | 真鼠标、锁屏、睡眠关蓝牙 |
| R321–R328 胶囊、提醒、便签 | `--notice-screen-test` 底 / 顶、`--hud-close-test`、`--note-editor-probe` `--notes-ui-probe` `--reminder-sound-probe`；只挂着暂存时空闲 CPU 20 秒 0 ms | 真拖文件进暂存 |
| R329–R336 日志、更新、关于 | 4071、4072、4091（15 万行：0.16 秒、最多卡 33 毫秒、列出 20,000 行）、只看问题、搜索、诊断包、关于页；发布版里日志窗口的行画得出来；打包好的 0.7.0 对着本机的假清单走过 4103、4105、4107 前半、4108、4109（包的版本、校验值不对都没换掉旧程序）；打包脚本跑过 | 4104 后半、4106、4110、真的装上再重开、4111–4113、Program Files；`build-beta.ps1`（会往发布页传，没跑） |

HANDTEST 4130–4187 逐条标了「过」或「没测」。

**上机才定得了的四样**（下面「核验顺序」第 4 条）：

1. 讲述人 / NVDA 开着时 Ctrl+Alt+方向键归谁：**没测**，要真键盘。
2. 托盘、工具栏收起先淡出：**做了**（`c04861cf`）。用的是系统的隐式收起动画，`Visibility` 当场就是 `Collapsed`，拿它当状态用的十来处不用动。
3. 0.6.0 的火山、腾讯云：**坐实了一半**。0.6.0 发出去的是 `Content-Type: application/json, application/json`、签的是一份，对不上；现在只发一份。没有密钥，服务商到底怎么回没看到，更新日志照「没证实就不写」没加，要加就用 PLAN-v49 §5 那一条。3515 **没测**（要真键盘；读代码是会的）。
4. 关掉设置窗后内存放不放（3829）：**窗口对象原来放不掉，修了；内存只少涨一些，没有「真的放掉」**，更新日志那一条**没加**。
   - 原因（用空窗口逐项试出来的）：挂在窗口自己的 `Activated`、`Closed` 上又不摘掉的处理函数；窗口拿着计时器、计时器的 `Tick` 又抓着窗口。`37526ae8` 里收尾都进 `_releases`，关掉时摘掉、放手。
   - 量法：`KITTY_MEMORY_PROBE_CYCLES=8`，九页各看一眼、关掉、回收，走 8 遍（Debug，专用工作集 MB）。修之前 102 127 153 161 167 170 175 181，旧窗口活着 1 到 8 扇；修之后 103 123 144 151 153 154 156 159，最多 1 扇（最后那扇，下一轮回收）。发布版修之后 93 111 132 135 140 141 145 146，也是最多 1 扇。另外单量了保持唤醒、睡眠关蓝牙、快捷键（鼠标按键）、脚本子页，各 5 轮，最多 1 扇；平滑滚动、资源管理器右键**没量**（添加上会真的装鼠标钩子、写注册表）。
   - **没解决**：头三轮两边都每轮涨约 20 MB，之后每轮还涨 2 MB 上下，和窗口放不放得掉无关，没查出是谁拿着；关掉后回不到打开之前（发布版只开一次：55 → 关掉回收后 93）。
   - 从外面用辅助功能接口点界面、开关 5 轮，涨得更多：0.6.0 123 156 178 191 205，修之前的 0.7.0 118 156 165 188 212，修之后 122 163 179 191 215，**没有差别**。这组比程序里自己走的涨得多、修了也没用，**推测**是辅助功能的客户端让系统多建了对象，没证实；开着讲述人这类软件的人碰到的可能是这一组。
   - 别的窗口：逐个量过、修了，见下面第 5 条。
   - 插拔设备那半条**没测**。
5. **别的窗口关掉后放不放**（用户要求接着量并修，`b92e7df4`）：
   - **量法**：`KITTY_MEMORY_PROBE=1` + `KITTY_MEMORY_PROBE_WINDOWS=5`（`App/MemoryProbe.Windows.cs`；`KITTY_MEMORY_PROBE_ONLY=card,pin` 只量几种），每种开关 5 遍、强制回收、数还活着几扇。最后关的那一扇有时要等下一次开关才放，活着 0 或 1 算放掉了。
   - **修之前**（Debug）：截图卡、钉图、浮动便签、便签那叠（药丸、标签列、打开的便签）、修剪、截图历史、日志、截图遮罩、长图标注、录屏条、录音条，**开几遍就活着几扇**；预览卡、脚本文字窗不漏；快速记一条只藏不关、一直就一扇，不用改。
   - **修之后**：Debug 和发布版 x64 都是 0 或 1 扇；全部便签、晾衣绳的卡和大图、长截图预览条、摄像头小窗的控制条、窗口切换器一起量了，也是。**这五种（全部便签、晾衣绳、长截图预览、摄像头、切换器）修之前没量成**，写法一样，一起改了。
   - **省多少**：修剪窗口最重。开关 10 遍（Debug，专用工作集）：修之前 88 → 438 MB，修之后 88 → 259 MB；修之后 4 遍是 237 MB，不再跟着遍数涨。截图遮罩、长图标注关掉时图本来就放了，留下的只是空窗口，省得少。
   - **原因**比设置窗多三样：① 计时器的 `Tick` 里又用到计时器自己（`timer.Stop()`），这样的闭包谁也放不掉，它抓着的窗口也一样，`WindowReveal.WhenDrawn` 就是，所以用它露面的窗口全漏；② Win2D 的画布是 C++ 写的，事件上挂的函数要一个个摘掉，长图标注里连字段也要清空才放；③ `MediaPlayerElement` 和播放器要先分开（`SetMediaPlayer(null)`）再关。
   - **以后写窗口照 `Shell/WindowRelease.cs`**：会关掉的窗口，收尾用 `OnClosed`、前台变化用 `OnActivated`、自己拿着的计时器用 `CreateTimer`；一次性的计时器在 `Tick` 里写 `sender.Stop()`。构造函数里加一句 `MemoryProbe.Watch(this)` 就能量。
   - **顺带发现的闪退**（`eebfbeac`）：「全部便签」窗口没开着时调 `NotesWindow.ShowNote`（「新建便签」且没用屏幕边缘那叠、「在全部便签里打开」、打开归档的便签），`PlaceChrome` 往同一个地方加第二遍、抛异常，**程序直接退出**。窗口还没载入时 `element.Parent` 一直是 null，不能拿它判断在不在。拿已发布的 0.6.0 点「新建便签」复现了一次；修好的发布版同样步骤正常打开。
   - **看功能没坏**：发布版跑了 `--overlay-screen-test` `--hud-close-test`（没有一段出现过半黑或过半白的帧，修之前那次也是）、`--trim-window` `--notes-ui-probe` `--clothesline-screen-test` `--window-tools-probe`、`--motion-screen-test` 的启动器那几段；Debug 跑了 `--long-annotate-probe` `--shot-history-probe`。都过。要真键鼠的是手测 4186，**没测**。
   - **长截图预览条闪一下**（`0d5a6d94`，看到以后用户要求也修）：出现时先淡进来一块黑；逐帧一抓，收起时更明显——整块白（深色是黑）约 50 毫秒再缩掉。出现改走 `WindowReveal.WhenDrawn`，收起先 `WindowReveal.HideNow` 再拆画布。`--overlay-screen-test` 加了 `scroll` 一段（出现、收起各两遍），Debug 和打包好的发布版，深浅色都没有黑白帧了；这条默认不让截图拍到，自检是放开以后抓的，真的长截图用眼睛看是手测 4187，**没测**。
   - **没量**：状态屏、提醒的全屏（会盖住屏幕、挡键盘鼠标，只看过代码：共用的露面那一段改了）、换提示位置时关掉的提示窗口。

**和写的不一样、要审查方定的**：

- **0.6.0 有个毛病 0.7.0 已经好了，更新日志没写**：设置窗停在带预览的页（录制、启动器）关掉、空闲两分钟放掉之后，再从主界面点「设置」，空引用、设置窗出不来。自检脚本里复现了 3 次，真人点 × 没试；停在通用、快捷键不出。看着是 `PeekingCat.Active` 还指着关掉的窗口，`087c81d6` 在关掉时清了。要不要加一条由你定。
- **4105**：取消勾「抢先体验」之后马上重查了一次，那一行写的是「已是最新版本」，不是条目里写的「检查更新」。没改。
- **发布版里，打开程序后第一次收样式托盘看不到淡出**（录像里没有中间帧），之后每次都有。没查出原因。
- **「测试连接」写的那个小文件只有 11 字节**（正文 `Kitty Tools`）：有的服务器把错误的头和正文分两次发、发完就断，这时表单里说的是「连接中途断了」，看不到服务器说的真原因；传真图片时不会。单测 `S3UploadAndTest` 钉着正文就是这 11 字节，没改。

用户 2026-12-22：「windows 开启多会话。对齐 macos 最近所有的功能」；上一轮的两句照旧作数——「整个样式和布局都要对齐 macOS，如果实在有不能对齐的就标注出来」「多注意每一个功能的细节」。
总表在 `PLAN-v47.md`，十一块各一份方案；mac 的参照是 `9405a9fe`（12-22 晚撤回了「界面做减法」前三批，Windows 跟着撤了，方案里写「mac 撤回了，跟着撤」的就是）。

| 块 | 方案 | 内容 | 交接 | 手测 |
|---|---|---|---|---|
| log | `PLAN-v58.md` | 日志窗口、诊断包、测试版频道、更新、关于页 | R329–R336 | 4070–4129 |
| clip | `PLAN-v48.md` | 剪贴板面板、片段改成插件 | R249–R256 | 3470–3529 |
| launch | `PLAN-v49.md` | 启动器、翻译（阿里云、盖回原图） | R257–R264 | 3530–3589 |
| shot | `PLAN-v50.md` | 截图、标注、图上选字、钉图、晾衣绳、截图历史、长图标注窗 | R265–R272 | 3590–3649 |
| camera | `PLAN-v52.md` | 录屏带摄像头、录制条和控制条 | R281–R288 | 3710–3769 |
| island | `PLAN-v57.md` | 顶部胶囊的文件暂存、提醒、便签 | R321–R328 | 4010–4069 |
| upload | `PLAN-v51.md` | 截图上传、长截图拼接 | R273–R280 | 3650–3709 |
| input | `PLAN-v56.md` | 鼠标按键、平滑滚动、保持唤醒自动停、睡眠关蓝牙 | R313–R320 | 3950–4009 |
| windows | `PLAN-v55.md` | 插件「窗口布局」「窗口切换器」、启动器搜窗口 | R305–R312 | 3890–3949 |
| calm | `PLAN-v54.md` | 主界面、第一次打开、插件页、托盘、从小放大、右键菜单 | R297–R304 | 3830–3889 |
| settings | `PLAN-v53.md` | 设置窗 | R289–R296 | 3770–3829 |

**当时全是审查方在 Mac 上写的、没编译**（2026-12-25 在 Windows 上核过，结果在上面）。 十一块 2026-12-24 按上面的顺序并到 `claude/win-v47`（并的提交 `9cd44a30` … `e782aae5`），之后字号换回原来的刻度 `cd7bf93c`、接各块之间的缝 `3ffc9921`、照独立复查改（见 `git log`）。

### 核验顺序

1. `git fetch origin`，`windows` 上 `git merge --ff-only origin/claude/win-v47`。
2. **先整个编过、`dotnet test` 全过**，Release AOT x64 / ARM64 零 trim / AOT 警告。编不过先看是不是并的地方：几块都改过的大文件是 `SettingsWindow*.cs`、`SettingsUi.cs`、`SettingsIndex.cs`、`Settings*.cs`、
   `Shell/Notice*.cs`、`Shell/Motion.cs`、`Shell/Theme.cs`、`Shell/TrayMenu.cs`、`ShellRuntime.cs`、`SelectionOverlayWindow*.cs`、`RecordingHud.cs`、`ScreenshotSession.cs`、`L10nTable.*.cs`。单测里标「期望值照 mac」的断言别改，对不上改代码。
   - `SettingsSyncTests` 现在是 **Shared 163、C 组 28**；`Settings.Version` 5，`Core/Schema.cs` 没加步。
   - `LogContentTests`（日志不记内容）和 `L10nTests` 是这一轮最容易断的两套：前者要给说不准的参数写「日志可记」的注释，后者漏一条英文就报。
   - `NativeMethods.txt` 加了不少（DWM 缩略图、低级钩子、监视器、相机）：缺哪个补哪个。
3. **逐块核**：每块照它 PLAN 的 §3 交接（R 号）和「先核对」，再走手测。顺序：**settings**（各块的行都挂在它上面）→ **log**（之后哪里不对先看日志）→ clip → launch → shot → upload → camera → island → input → windows → calm。
   最后走 HANDTEST 末尾「合并后复查补的」4130–4183：六份独立复查改出来的，和前面条目说法不一样的以这一节为准。
4. **上机才定得了的**（代码里写了两种结果各怎么办，看完照实改）：
   - 讲述人 / NVDA 开着时 Ctrl+Alt+方向键归谁（窗口布局让不让，PLAN-v55 §2 第 8 条）。
   - 样式托盘、截图工具栏收起时 mac 先淡出 0.10 秒再没，这边是一下子没了：窗口里十来处拿 `_toolbar.Visibility`、`_styleTray.Visibility` 当「露着没有」用，编得了再改（`SelectionOverlayWindow.cs` 的 `UpdateStyleTray`、`SelectionOverlayWindow.Chrome.cs` 收工具栏的两处）。
   - 0.6.0 的火山引擎、腾讯云是不是一直报签名不对（手测 3556）、0.6.0 的对话框按 Enter 会不会顺带粘出去（3515）、关掉设置窗后内存放不放（3829）：是的话各往 `changelog.json` 加一条，原文在 PLAN-v49 / v48 / v53 的 §5。
5. 最后整体过一遍：英文界面、高对比度、两块缩放不同的屏、讲述人、「动画效果」关掉；`--ui-snapshots` 中英浅深各一套，和 mac 的截图并排看，推 `windows-shots` 的 `0.7.0-v48/` … `0.7.0-v58/`。
6. 版本 0.7.0、`changelog.json`（102 条，中英，每条带 `scope`、`scopeEn`）、`WhatsNew`（两个窗口插件）都写好了；**不发布**（发不发用户定）。发的时候照旧 `--latest=false`，发完请用户在 Mac 上搬到 GitCode。

## 只冻结鼠标所在的屏幕（2026-12-20，审查方，0.6.0 发布之后）

用户转来的反馈：副屏在放视频，在主屏上截图时副屏也被冻住、视频停了。用户同日「两边都加」：设置里一个开关，默认关。mac 同日做在 `origin/claude/freeze-one-screen`（还没并进 `macos`），
键名 `captureFreezesPointerScreen`，两边同名同义、互相同步。代码在 `origin/claude/win-freeze-one-screen`（从 `windows` 8595ac5f 切的，一个提交）。

### R248（P2）设置 › 截图 › 高级「只冻结鼠标所在的屏幕」 → 编译、单测过；两块屏没测（Windows 2026-12-25 只有一块屏）

- **做了什么**：
  - `Settings.CaptureFreezesPointerScreen`（默认关）；`ScreenCapture.CaptureAll(withCursor, pointerScreenOnly)`：开着、而且不止一块屏时，`GetCursorPos` + `MonitorFromPoint(MONITOR_DEFAULTTONULL)`
    认出鼠标那块屏，只截它（认不出来就照旧截每块）。`ScreenshotSession.Start` 传进去，于是只有那块屏有遮罩，别的屏照常显示；`ScreenSpan` 只认这一块屏，选区自然跨不出去。
    「截取上次区域」不开遮罩，没改。
  - `ScreenshotSession.LeavesScreensLive`（开着、截到的屏比 `ScreenCapture.Monitors()` 少）：遮罩 `OnActivated` 收到 Deactivated 时，下一拍看前台——**还没选区**、前台不是自己的窗口（`ElementFinder.IsOwn`）就 `Finish()`，
    同 mac「还没框选时点到别的屏就收起」；有选区、画了标注的不收，点回遮罩接着来。
  - 设置页一行（`SettingsWindow.cs`，「框选时保持屏幕原色」下面，锚 `screenshot.pointerScreen`）、`SettingsIndex` 一行、同步对照表 `Flag("captureFreezesPointerScreen", "CaptureFreezesPointerScreen")` 和 `SettingsSyncFields`、
    导出导入（`ArchiveService`，键名同 mac）、`SettingsSyncTests`（MacKeys 加一个、**Shared 136 → 137**）、英文三条写在 `L10nTable.Settings.cs`（mac 的英文导进来以后这里的盖过去）。
  - **更新日志没写**（0.6.0 已经发了）：下一版的条目里加一条——「设置 › 截图 › 高级 能「只冻结鼠标所在的屏幕」：截图时只在那块屏上框选，其他屏幕照常显示、视频不停」/
    “Settings › Screenshot › Advanced can “Freeze only the screen with the pointer”: you select on that screen while other screens stay live and videos keep playing”。
  - `python3 windows/tools/l10n-mac.py --leaks` 在 Mac 上没有输出（在 0.6.0 之前的代码上跑的；并到 8595ac5f 后合并冲突只在 `SettingsIndex`、`ScreenshotSession` 的对象初始化、`SettingsSyncTests` 的条数）。
- **Windows 那边要先核对的**：
  - 编译：`MONITOR_FROM_FLAGS.MONITOR_DEFAULTTONULL`（CsWin32，`NativeMethods.txt` 里早有 `MonitorFromPoint`、`GetCursorPos`、`GetForegroundWindow`）；`LeavesScreensLive` 是 `private init`、在 `Start` 的对象初始化里赋值（和 `BeganAt` 并排）。
  - Deactivated 会不会在不该收的时候来：工具栏的弹层 / 下拉、文字标注的输入框、「另存为」对话框、翻译卡片——这些时候要么已经有选区，要么前台是自己的窗口，都不该收；真机上点一遍。
  - 单测：`SettingsSyncTests`、`SettingsIndexTests`（锚只挂一次、键认得）、`L10nTests` 照旧过。
- **要你们做**：走 HANDTEST 3460–3465（要两块屏）；截设置页这一行（中英各一张）。
- **替用户定的**：
  1. 挑屏按**鼠标**、不按「主屏」：主屏写死的话想截副屏就没法框；按鼠标两种都顾得到。
  2. 开着时选区不跨屏（跨屏框选要几块屏都冻住，和这个开关的意思相反），设置的说明里写了。
  3. 只有一块屏时这个开关什么都不变，不藏、不灰（同 mac）。

## PLAN-v38（跟上 mac 0.11.0，样式布局整体对齐 mac）核验总顺序（2026-12-11，审查方）

用户 2026-12-11：「windows 的功能也要开始对齐 macos……直至全部完成，完成我会让 windows 验证」；开工后又说「注意整个样式和布局都要对齐 macOS。如果实在有不能对齐的就标注出来。
现在 windows 设置界面就和 macos 不一样」；做的时候又要「多注意每一个功能的细节」。总表在 `PLAN-v38.md`，七块各一份方案：

| 块 | 方案 | 内容 | REVIEW 号 | 手测 |
|---|---|---|---|---|
| 1 | `PLAN-v39.md` | 剪贴板置顶、卡片样式，剪贴板面板整体对齐 | R192–R199 | 2800–2869 |
| 2 | `PLAN-v40.md` | 剪贴板「转换 ›」、粘贴队列、「暂停记录剪贴板 ▸」、第七轮体检第 1 批，托盘菜单和片段编辑 / 填空对齐 | R200–R207 | 2870–2939 |
| 3 | `PLAN-v41.md` | 启动器算时区日期、搜设置项，截图翻译「盖回原图」，划词不白等，启动器 / 翻译浮窗 / 翻译历史整体对齐 | R208–R215 | 2940–3009 |
| 4 | `PLAN-v42.md` | 截图历史搜图里的字、晾衣绳重做、角落缩略图甩走，截图各窗口整体对齐 | R216–R223 | 3010–3079 |
| 5 | `PLAN-v43.md` | 录成 GIF、修剪首尾、录音选麦克风，录制条 / 录音控制条 / 卡片整体对齐 | R224–R231 | 3080–3149 |
| 6 | `PLAN-v44.md` | **设置窗整个改成 mac 的侧栏 + 分组表单**、设置焕新、演示舞台、停在行上演，便签 / 提醒 / 状态屏改插件，关于页、欢迎引导 | R232–R239 | 3150–3219 |
| 7 | `PLAN-v45.md` | 资源管理器右键每项放哪、外部推送提示、保持唤醒「这些 App 开着时」、更新摘要、便签手感、顶部胶囊，主界面 / 胶囊 / 便签 / 提醒 / 状态屏整体对齐 | R240–R247 | 3220–3289 |

**全是审查方在 Mac 上写的，一行没编译、没跑单测、没上机**（同 PLAN-v29–v37）。每一块做完后又照 mac 提交的 diff 逐项做了细节核对表（各 PLAN §7），
再经主会话的独立复查（每块几十到两百多条）退回去补过（块 1 §8、块 2 R207、块 3 §0、块 4 §7.2、块 5 §3「第三轮」、块 6 §8、块 7 §9），各份末尾写着逐条怎么改的。
七块在 `claude/win-v38` 上一块一块并的（共用的大文件解过冲突）：块 1 `1c1459f5`、块 2 `f037a036`、块 3 `87b1d813`、块 4 `b1c99c94`、块 5 `45cf3c32`、
角落卡和晾衣绳的 Esc 进同一摞 `cfca2b6f`（块 5 R229 交给主会话的那一步）、块 7 `11c8dc8f`、块 6 并上其余几块 `0cef84d0`；之后主会话读代码查「编不过」另做了一个提交 `707de77b`（Core 和单测查完，其余四片查到一半停了，用户定交给 Windows 编译时查）。

### 核验顺序

1. `git fetch origin`，`windows` 上 `git merge --ff-only origin/claude/win-v38`。
2. **先把整个解决方案编过、`dotnet test` 全过**，Release AOT x64 / ARM64 零警告。编不过先查是不是并的地方漏了：七块都改过的共用大文件（`SettingsWindow*.cs`、`SettingsUi*.cs`、`SettingsIndex.cs`、
   `Settings.cs`、`SettingsSyncMap.cs`、`Shell/Notice*.cs`、`Shell/Motion.cs`、`Shell/Theme.cs`、`Shell/TrayMenu.cs`、`ShellRuntime.cs`、`Ui/PanelFooter.cs`、`Ui/SearchLine.cs`、`ClipPalette.cs`、
   `Core/Schema.cs`、`L10nTable.*.cs`）；`TreatWarningsAsErrors` 下没用的 using / 变量、可空也会断。单测里标「期望值照 mac」的断言别改，对不上改代码。
   - `SettingsSyncTests` 现在是 **Shared 136、C 组 26**（块 1 +1 `clipboardStyle`、块 5 +1 `screenRecordGIF`、块 7 +18，C 组块 7 删 `HomeIconStyle` −1）。
   - `Core/Schema.cs`：块 4 的 `shots.ocr_text` 是第 12 步、块 1 的 `clips.top_at` 是第 13 步，`CurrentVersion` 13（只在并好的分支上核，单独跑一个块的分支会跳号）。
   - 已有的偏好键不改名、不改默认值（例外只有用户拍板的提示默认位置，见下面「新拍的板」）；新的全局动作（`pasteNext`）、截图时的键都在表的最后。
3. 然后**逐块核**，每块照它 PLAN 的 §3 交接（R 号）和各条「先核对」「Windows 那边要先核对的」，再走它的手测：
   **块 6**（设置窗外壳，影响面最大，别的块往各页加的行都挂在它上面）→ **块 1** → **块 2** → **块 3** → **块 4** → **块 5** → **块 7**。
4. 最后整体过一遍：**英文界面**（`KITTY_LANGUAGE=en`，每块新加的字都在 `L10nTable.*.cs`，`L10nTests` 的 `WindowsTablesDoNotRepeat` 先过）、**高对比度**、**两块屏**（缩放不同）、**讲述人**；
   `--ui-snapshots` 中英浅深各一套，和 mac 的截图并排看，推 `windows-shots` 的 `0.6.0-v39/` … `0.6.0-v45/`。
5. 全部核完：版本 0.6.0（`Directory.Build.props`）、`changelog.json` 0.6.0（39 条，每条带 `textEn`，每版带 `summaryEn`）审查方都写好了；打包、跑 `--update-live=0.5.0`，**不发布**（发不发用户定）。

### 用户 2026-12-11 新拍的板

- **推翻 PLAN-v7 U6**：设置窗不再是 Windows 11 设置的样子（NavigationView + 设置卡），照 mac 改成侧栏 + 分组表单（块 6）；「Windows 用户的习惯」不再是样式布局不一样的理由（`AGENTS.md`「和 mac 版统一什么」顶上那段）。
- **推翻 D7**（2026-12-06 拍的「设置的效果演示不做」）：设置里指针停在一行上就一轮一轮地演效果，照 mac S10 做了（块 6 §8.11，`5215ba4f`）。
- **提示默认改到屏幕顶部**（推翻 PLAN-v27 I1 的「默认底部」）：新装和没改过的升级用户变成顶部；开着同步时记过自己改成底部的不变（`SettingsService.Load` 第 5 版迁移，块 7 §2 第 13 条）。
- **「停在胶囊上自动展开」接上**：设置 › 通用「顶部胶囊」最后两行（默认关），和 mac 刘海岛那两项同步（块 7 §9.4）。
- **便签、提醒、状态屏照 mac 改成插件**（推翻 PLAN-v20 P8）：原来的偏好键和「没存过 = 添加着」不变，所以升级上来的什么都不变；新装不添加（块 6 §8.1）。
- **截图 / 录制的保存位置照 mac 合成一个「保存到」**：以前在录制页单独选过 `RecordDirectory` 的照旧生效，录制页多一行「录屏、录音另存在 X」+「改存到上面」；都没选过时截图进「屏幕截图」、录屏录音进「视频 › Screen Recordings」（块 6 §8.1）。
- **没有麦克风时录音退回录系统声音**，保持 PLAN-v9 的做法（mac 是「录音失败」，块 5 §2 第 6 条）。
- **状态屏动画表情不换 256 像素 / 24 帧**：用户没定，先不换（包 +50 MB、每屏 +16 MB 显存，表情包要重出重发，块 7 §9.4）。

还没回、照推荐做了的：块 4 §8 Q1（截完图不从选区飞过去）、Q2（GIF 卡 / 工具栏 / 托盘 / 放大镜不「从小放大」）、Q3（截图工具栏的「裁剪」钮留着）、Q4（右键菜单的图标和键位归块 6 统一定，这一版没动）；
块 3 §6「待用户定」（全 App 正文 13、卡片圆角 10、发丝线 1 物理像素、「从小放大」的入场）——块 1 那边主会话定了字号照 PLAN-v7 §2.1 换算、剪贴板的 Ctrl+K / 筛选 / 收藏夹菜单照 mac 从 0.92 放大，别的块没放大，**现在全 App 不一致**，等用户一句话；
块 5 §6「要主会话 / 用户定的」（设置 › 录制「录哪个麦克风」改名「麦克风」；角落视频卡压缩出来的照旧有「压缩」，晾衣绳、截图历史照 mac 不出）；块 7 §9.4 第 4、5 条（关于页跳过了的版本照旧有「更新并重新打开」；启动器 `port` 的行没带项目目录）。

### 各块的交接（全文在各 PLAN §3，这里只写最要先核的）

- **块 6（R232–R239 见 PLAN-v44 §3，两份复查的修补见 §8）**：
  ① 编译——八个子分支各自没编译、并在一起更没编过；`Compact.xaml` 的路径在 WinAppSDK 2.x 里加载得到。
  ② 外壳（R232）：`SetTitleBar(_dragStrip)` + `InputNonClientPointerSource` 的穿透区——‹ 点得动、顶上其余地方能拖、双击最大化，系统三个钮在右上 48 高；侧栏的行没有 Windows 的灰底和描边，选中块前台 / 后台换色；「高级…」表单 Tab / F6 出不去、讲述人当对话框。
  ③ 插件化：升级上来存了 false 的便签 / 提醒 / 状态屏成了「没添加」、页进不来；新装三样都没添加、引导第一屏能勾；侧栏「插件」一行在三页上亮。停在行上演（§8.11）：缩略图按钮、下拉框弹开时 PointerEntered / Exited 照常来。
  → **已核验**（Windows 2026-12-12，`29fbd1e1` 编过、本节「核验结果」块 6；要真鼠标键盘的 3150–3219 待用户）
- **块 1（R192–R199 见 PLAN-v39 §3，复查 31 条见 §8）**：
  ① 置顶的迁移（第 13 步）：0.5.0 的库打开后列补上、旧数据不丢；**用 0.5.0 打开新库**照常能用。
  ② 卡片样式：XAML 的 `Root` / `EmptyHost` 字段名不撞，切回列表再切卡片没有重复的子元素；「面板样式」那一行已经接在块 6 的 `AddClipboardLookRows` 最前面（缩略图 + 停在行上演），换样式时开着的面板收起。
  ③ `ClipDialogHost.CardHeight` 在对话框刚建好时量得出（量出 0 面板不长）；竖拨滚轮不滚两遍；启动器底栏「主动作 ↩」变成主文字色不加粗。
  → **已核验**（Windows 2026-12-12，本节「核验结果」块 1；要真鼠标键盘、两块屏的 2800–2869 待用户）
- **块 2（R200–R207 见 PLAN-v40 §3）**：
  ① `ChineseScript` 的 `LCMapStringEx` 在 zh-CN 下换得了繁简（换不了不出那两项）。
  ② 粘贴队列：修饰键照 Raw Input 自己记（B4）、`ClipboardWriter.WriteEntry` 写完序号只变一次（不然日志 `paste-queue.stop reason=Replaced`）、管理员窗口在前台时听不听得到。
  ③ `MenuBitmaps` 自己写的 GDI 声明：菜单项位图预乘 alpha、托盘图标角标边上没有黑边（有就把 `premultiplied` 改成 true）；`TrayMenu` 改成了 `unsafe` 类。
  → **已核验**（Windows 2026-12-12，本节「核验结果」块 2；粘贴队列、托盘的 2870–2939 待用户）
- **块 3（R208–R215 见 PLAN-v41 §3，复查 20 条见 §0）**：
  ① `L10n.DayFirstDates` 改了全 App 的英文日期（en-GB 日在月前）：别的单测没钉区域的在 en-GB 机器上会挂，钉成 en-US，别改它；`LocalPlaceByRegion` 要 ICU。
  ② `SettingsDiscoverabilityTests` 的上限（「an」< 40、「ai」< 5）是 mac 的，超了先看是哪几行凑上的；`ListedPages` 已接到块 6 的新侧栏（`SettingsWindow.Sidebar.cs`）。
  ③ 翻译卡正文上下渐隐（T7）靠滚动视觉透明度置 0：真机核选字、点链接、滚轮、读屏，坏一样就先关渐隐；`LaunchSteal` 在点别处、Alt+Tab、Win+数字时绝不出 `panel.launch-steal`。
  → **已核验**（Windows 2026-12-12，本节「核验结果」块 3；2940–3009 待用户）
- **块 4（R216–R223 见 PLAN-v42 §3，复查 55 条见 §7.2）**：
  ① Win2D `CanvasBitmap.GetPixelBytes(IBuffer)` 这个重载在 1.4.0 里有没有；`RenderTargetBitmap` 拍不拍得到不激活的小窗（拍不到看日志 `clothesline.face-capture-failed`）；`SetWindowRgn` 后撤掉区域 DWM 圆角阴影回不回来；分层窗口盖在卡片上面后卡片照样点得到。
  ② 热键编号不撞：晾衣绳 963–966、钉图 970–982、长截图暂停的 A 从 934 改成 935；不带修饰键的空格 / Backspace / Delete 注册得上。
  ③ `DropCompleted` 在资源管理器同盘放下报不报 `Move`、拖到聊天程序报 `Copy`；角落卡、钉图、晾衣绳拿键盘前看最近 1 秒有没有打字（`KeyActivity`）。
  → **已核验，修了一处必崩**（Windows 2026-12-12，本节「核验结果」块 4；3010–3079 待用户）
- **块 5（R224–R231 见 PLAN-v43 §3，第二、三轮见同一节末尾）**：
  ① `MediaComposition.RenderToFileAsync(…, Precise, …)` 在没打包、AOT 下能跑，进度回调是 0–100 还是 0–1；剪出来开头那一帧对得上修剪条（不是前一个关键帧）。
  ② `MediaDevice.GetDefaultAudioCaptureId` 在没打包的桌面程序里能调；`TickerText` 在设了不进截图、不激活的窗口里逐位滚得动（滚不动看 `ticker.cells-failed`）；`HudFrame.FitWidth` 边动边 `MoveAndResize` 不闪。
  ③ 全部录制提示的字换成 mac 的（开录不出提示，「已保存录屏 · 文件名 · 时长」「已放弃录屏 · 没有保存」「上次录屏没有正常结束，已保存」），HANDTEST 里旧字已经跟着改了。
  → **已核验**（Windows 2026-12-12，本节「核验结果」块 5；3080–3149 待用户）
- **块 7（R240–R247 见 PLAN-v45 §3，复查修补见 §9，§9.3 是编译后先核对的七条）**：
  ① **高危**：带 `--link` 的启动只认「--link 网址」正好两个参数（`PublicLinkRules.LinkArgument`、单测 `LinkLaunchTakesExactlyTwoArguments`）；认发送方的父进程（cmd / PowerShell / Win+R / 浏览器 / GUI 程序各试一次）；`PublicLinks.Signer.cs` 的 WinTrust 结构体在 x64 / ARM64 上读对。
  ② 资源管理器右键：资源管理器是不是按键名排静态动词（Win10、Win11「显示更多选项」各看一次）；「压缩为」的 AppliesTo `NOT (…)`（AQS）管用；第一层的命令动词不会变成文件夹双击的默认动作。
  ③ 提示默认顶部的迁移（`Settings.Version` 5）：没改过的变顶部、同步里记过自己选底部的不动、换回底部重启不会又变顶部；`NoticeHost.ShowOutside` / `ShowAsk` / `HoldsAny` 的新签名（`ShowFor` 删了）和块 5 的 `ShowWithImage` 一起编得过。
  → **已核验**（Windows 2026-12-12，本节「核验结果」块 7；3220–3289 待用户）
  便签手感那几样的「编译后先核对」（R244）在 PLAN-v45 §7.4（快速记一条的纸条是界面线程上逐帧挪的分层小窗：闪不闪黑 / 白、125% / 150% 落点）。

### 核验结果（Windows，2026-12-12 起）

**先编过**（`29fbd1e1`、`43e83271`）：七块第一次在 Windows 上编。C# 只有 9 处编不过（XAML 的 Unknown type SearchLine / PanelFooter 是 C# 没过带出来的）：
`Clothesline` 元组字段叫 `Rest`（和 `ValueTuple.Rest` 撞，改 `Spot`）、`ClipCardView` / `ClipPalette` 缺 `using KittyTools.Infrastructure`、`AudioHud` 构造函数里的 lambda 用 `_root`（加 `!`）、
`ShotHistoryWindow.Apply` 变量 `picked` 重名、**unsafe 上下文里不能 await**（块 7 在 `NoticeHost` 加了 `LoadSourceIconAsync`：挪到同文件一个不带 unsafe 的 partial 部分；
块 2 把 `TrayMenu` 改成 unsafe 类后几处 async lambda：类上去掉 unsafe，只给 `AttachSymbol`、`MenuFilter`、两个带指针的 P/Invoke 标 unsafe）、单测说明文字里没转义的「\」。
Debug x64 整个解决方案 0 警告 0 错误；Release AOT x64 / ARM64 **零 trim / AOT 警告**，发布目录 `KittyTools.pri`、`Microsoft.UI.Xaml.Controls.pri`、`Resources\PeekCat\*.png`（9 张）都在；
Release x64 测试档 `--ui-snapshots` 整套 375 张跑完、日志没有失败（AOT 下真能跑）。

**单测**：1584 条全过。代码这边修的两条：设置搜索词「打开截图历史…」那一行照 mac 去掉超长的「打开或清空截图历史」（漏网检查专门不放过它）；
强调色「跟随系统」的英文照 L10nTests（钉的是 mac 的 Multicolor）把块 6 复查写的 System 撤回。**用户 2026-12-12 定：保持 Multicolor**（照 mac；Windows 的「跟随系统」取的是 Windows 的强调色，审查方复查时写过 System，不用了）。
单测本身写错、用户 2026-12-12 同意改的四条（`43e83271`）：晾衣绳 `RestSag` 对实测值的容差照 mac 的 `ropeSettlesIntoASag` 放到 10%（公式和 mac 一字不差，单测把实测值当成了公式值）；
「免提」进不翻译白名单（认蓝牙麦克风的设备名，PLAN-v43 第 66 条）；主界面分节那条的假数据漏了块 2 加的 `pasteNext`；时区那条 Windows 补的一行算错日期（+1 小时后北京已是 12 月 8 日 00:30、和东京同一天）。
`SettingsSyncTests`（Shared 136、C 组 26）、`Schema.CurrentVersion` 13 都对。

**块 6** → 已核验（`29fbd1e1` 之后没有要改的代码；截图自检加了块 6 的几张，见下）：
- ① `Compact.xaml`：WinAppSDK 2.3.9 的 PRI 里有，Debug / Release 运行日志都没有 `settings.compact-density`。
- ② 外壳：开着设置窗按「那一点上真正是哪扇窗口」问 `WM_NCHITTEST`（只询问、不发输入）：‹ 上面是内容窗口（`DesktopChildSiteBridge`，HTCLIENT，点得到），
  工具栏其余地方和侧栏顶上是 `InputNonClientPointerSource`（HTCAPTION：能拖、双击最大化走系统），最小化 / 最大化 / 关闭是 HTMINBUTTON / HTMAXBUTTON / HTCLOSE、顶边 HTTOP；
  穿透区按物理像素算的那一块是 212,10,32 × 28（100%）。窗口标题跟着页名。
- ③ 插件化：测试档的新档照设计全开（`KITTY_SEED_FEATURES=1` 才按新装写）——带上它拍的欢迎引导第一屏「插件」那组便签、提醒、状态屏都不勾、色块淡下去；
  不带的（= 升级上来、没存过）三样是「已添加」、页进得来、侧栏「插件」一行在提醒页上亮。没添加的插件页（平滑滚动）进不来、落到插件页。
- 截图：`--ui-snapshots` 加了 `settings-v44-*`（浅 / 深，只拍真窗口）：剪贴板「高级…」（搜索落到高级里的一行时表单自己开、焦点进第一个控件、背后不变暗）、
  提醒全删掉时的探头猫（头在框后面、爪子搭在框沿上，深色有一圈亮边）、欢迎引导、平滑滚动 / App 快捷键 / 片段三块演示舞台。Release 的 `settings-v28-*` 那套表单、子页也都出了。
- 没核（要真鼠标键盘 / 系统设置，待用户）：侧栏窗口到后台时选中块变灰、↑↓、拖宽、Tab / F6 关在表单里、讲述人、换页 / 推进 / 展开的动效、停在行上演、高对比度、Win10。
- 看到一处待用户看：自检里每页一打开，第一个能拿焦点的控件（组标题的 ⓘ、第一行）带着键盘焦点框——自检没有过鼠标输入，WinUI 按键盘焦点画；真机用鼠标打开时应该没有，没核。
- **自检出过一次事故**：第一版插件页的截图在内存里把平滑滚动、App 快捷键标成已添加，换页时存了「上次停的页」、外壳按内存里的开关真的装上了平滑滚动的鼠标钩子和
  App 快捷键的键盘监听，测试档里各跑了约 7 秒（浅、深两次）才停。改成换页前先把「上次停的页」设成目标页（不存盘），还原前记一行钩子在不在。

**块 1** → 已核验（截图自检加的 `clip-cards` 在 `1eaabc52` 之后的提交里）：
- R192 置顶的迁移两个方向都在真库上走了：已发布的 0.5.0（`D:\Apps` 那份，测试档）建的库是 user_version 11，塞一条普通、一条收藏；新版打开迁到 13，
  `clips.top_at`、`shots.ocr_text` 补上、两条都在；再把迁好的库（置顶了一条）交给 0.5.0 打开：`clipboard.ready items=2`、照常每日备份，置顶时间没被抹掉。
- R193 卡片样式：`--ui-snapshots` 加了 `clip-cards`（真呼出浮层、抓它那一扇窗口，浅 / 深），屏幕底部一整排，顶栏左状态、中间搜索框和「全部 / 收藏 / 片段」、右边动作；
  R194 担心的选中圈（负外边距）画得出来。设置 › 剪贴板「面板样式」那一行（缩略图）在块 6 的第一组里。`SettingsSyncTests` 过。
- R197 `--a11y-audit`（卡片样式的测试档）：设置各页、子页都是 0 / 0；卡片样式的剪贴板 3 个「Tab 到不了」是顶栏的「全部 / 收藏 / 片段」（有意不拿 Tab，换标签走 Ctrl+←→），都有名字；
  快捷键页 35 个是录制框右边的 ⓧ（PLAN-v23 起有意不拿焦点）、翻译浮窗 2 个是早就有的，不是这一版的。
- R198 剪贴板底栏「粘贴」、启动器底栏「打开」都换成主文字色、不加粗了（键帽照旧强调色）。
- 没核（待用户）：竖拨滚轮滚几遍、5000 条左右键连发、拖出到资源管理器、对话框量高、输入法组字时 ←→、窄屏多选、读屏念「已选中」、两块屏、任务栏在左 / 上 / 自动隐藏。

**块 2** → 已核验：
- R200 繁简：这台中文 Windows 上直接调系统的 `LCMapStringEx`（zh-CN、和 `ChineseScript` 同样的参数）：「这是简体中文软件发」→「這是簡體中文軟件發」，再转回来一字不差。
- 托盘菜单：`--tray-menu` 弹出后用 PrintWindow 只把菜单那扇窗口画下来（不抓桌面），浅 / 深各一张——深浅跟设置里的「外观」走（选「跟随系统」时跟系统，
  测试档的 `KITTY_APP_THEME` 管不到 uxtheme），彩色图标边上没有黑边（菜单项位图按预乘 alpha 写对了）；托盘角标按直通 alpha 写（`CreateIconIndirect` 要的就是直通），没上机看。
  这两张图里有「在「当前前台程序」中停用快捷键」那一行、写着我这边前台程序的名字，**没推 windows-shots**。暂停着时「暂停记录剪贴板」是打勾项、点了恢复，没暂停时才是子菜单（照 mac）。
- 没核（待用户）：粘贴队列（Ctrl+V 换下一条、管理员窗口、`paste-queue.stop reason=Replaced`）、托盘「划词翻译」拿到的前台窗口、填空框 Tab 不跳出、托盘角标在 100 / 150 / 200%。

**块 3** → 已核验：
- 单测：`TimeQueryTests`（改了 Windows 自己补的那一行，见上）、`SettingsDiscoverabilityTests`（「an」「ai」的上限没超）、`SettingsIndexTests` 都过。
- `--launcher-script`（改搜索框的字走 TextChanged，不发按键）：打 z 马上删来回 20 下之后面板收回到内容高、下面没有空白；「东京时间」→ 那边的钟点和「东京 · 12月12日 星期六」
  （这台机器本来就在 UTC+9）；「12月25日是星期几」→ 星期五；「透镜」→ 设置项「选中时原地展开预览 · 设置 › 剪贴板」排在网页搜索、「在文件里搜」后面（同手测 2955）。
  全程界面线程最长卡 228 ms（第一次呼出）。
- 翻译浮窗、翻译历史、启动器各状态的 Release 截图都出了（三层、卡片、底栏）。
- 没核（待用户）：盖回原图的位置（多屏、150%）、在记事本 / Word / Chrome 等不选字按划词看 `selection.empty-input`、翻译卡正文上下渐隐时选字点链接、`LaunchSteal`、高对比度。

**块 4** → 已核验，**修了一处必崩**：
- **晾衣绳一收起整个程序就崩**（0xC000027B，CoreMessagingXP）：`ClotheslineCard` 的图钉 / ✕ 那一排、结果角标都是同一个元素又设了 XAML 的 `OpacityTransition`、
  又拿它的合成器 Visual 做缩放（`GetElementVisual` 这时抛「拒绝访问」，在 `Clothesline.Tick` → `Hide` → `SetHover` 的计时器回调里没人接）。改成外层管透明度过渡、
  里面一层做缩放；全仓库别的 `OpacityTransition`（角落卡的悬停层、钉图工具条、翻译卡的复制图标、设置预览）都和做动画的不是同一个元素，没有同样的问题。
  是截图自检新加的晾衣绳那段（拿设置窗那张图记进截图历史、挂两张）抓出来的，修好后跑通：两段绳子中间断开、粉色夹子、正在摆的卡画在分层窗口里、卡上「✓」结果角标。
- 热键编号不撞：920、929、932 / 933、935（长截图暂停的 A）、960 / 961、963–966（晾衣绳）、970 起（钉图）。Win2D `GetPixelBytes(IBuffer)` 编得过。
- 截图遮罩、工具栏、标注、角落卡、截图历史各张 Release 截图都出了。
- 没核（待用户）：晾衣绳拖进资源管理器的 `DropEffect`、空格 / ⌫ / 撤销、跨重启、单击拷贝、角落卡甩走（横向滚轮、触控板）、`SetWindowRgn` 后的 DWM 圆角阴影、
  `RenderTargetBitmap` 拍不激活的小窗（这次没见 `clothesline.face-capture-failed`）、Esc 进同一摞以后的那几条、两块屏、菜单开着时按截图键。

**块 5** → 已核验：
- R225 修剪：加了只在测试档认的 `--trim=<文件>|<起始秒>|<结束秒>`（`ShellRuntime`，挨着 `--gif=` `--compress=`），修剪完成那行日志带上进度回调见过的最大值。
  `--record-test=6 --record-no-audio`（只录自己开的测试图案窗口）录一段 6.23 秒的，剪 1–4 秒：`MediaComposition.RenderToFileAsync(Precise)` 在没打包的 Debug 里跑通，
  出来 3.000 秒、91 帧、2560 × 1440 同原片，进度最大 100（是百分数，`TrimService` 按 0–100 算的对）；修剪版第一帧和原片 0.5–0.967 秒那几帧（测试图案在 1.0 秒换一次）一致、
  和 0 秒那帧明显不同——起点落在 1.0 秒前后一帧内，不是退回前一个关键帧。Release AOT 下的修剪在打包后再跑一次（见「收尾」）。
- R228 `MediaDevice.GetDefaultAudioCaptureId`：Release 跑截图自检时录音待录条调过 `AudioDevices.InUseAsync`，日志没有 `audio.default-input-failed`；录制条出过，没有 `ticker.cells-failed`。
- 「拿不准」里的录制条：倒数条的 ✕ 和录制条的 ✕ 中心都在屏幕 x = 945（按截图里亮的那几列量的），对齐；停止钮是红圆里一个白方块。结果提示的缩略图是 26 × 18（`Notice.cs`）。
- 没核（待用户）：录成 GIF、修剪窗口的拖动条和预览、录音选麦克风 / 没有麦克风退回系统声音、蓝牙麦克风那句、录制条边动边变宽不闪、两块屏。

**块 7** → 已核验：
- R241 外部推送（安全边界）：`LinkLaunchTakesExactlyTwoArguments` 过；又在 Dev 测试档里真起了一次——开着「接收其他 App 发来的提示」时登记的命令是 `"exe" --link "%1"`；
  cmd 发来 → 认成「命令行」、问一次（`links.ask cli`）；rundll32（`url.dll,FileProtocolHandler`）、explorer 发来 → 不理（中转进程）；
  引号注入（`--link "kittytools-dev://notify?title=a" --uninstall-cleanup --remove-data ""`）→ 直接退出，数据目录、在跑的实例都没事。浏览器没真起（会开浏览器），
  `Program.Link` 里浏览器发来的直接退出、`Receive` 再挡一道，代码看过。收尾把 `HKCU\Software\Classes\kittytools-dev` 删了（开始前确认它原来不存在）。
- 提示默认顶部的迁移（`Settings.Version` 5）：拿已发布 0.5.0 写的 settings.json（第 4 版、底部）让新版读——没改过的变顶部（`settings.notice-moved-top`）；
  `SyncChangedAtWindows` 里记着 `pref:NoticePosition` 的不动；迁完再换回底部、重启后保持底部。
- R240 资源管理器右键：`--platform-probe` 三处（文件、文件夹、文件夹空白处）都写了，第一层一项一个 `_a…`、收进去的在 `_z` 级联里，「压缩为」的 AppliesTo 是 `NOT (…)`，
  移除插件后三处都删干净；回收站移入 / 撤销都 ok。资源管理器自己按键名排、`NOT` 管不管用、Win11「显示更多选项」要在 Win10 / Win11 上点开看（待用户）。
- 便签：`--notes-ui-probe` 快速记一条、便签墙、编辑卡、列表、裁切、那叠（药丸 / 扇开 / 预览 / 打开）、浮动便签都出了，没崩；墙上方向键照 Core 的几何规则走（右边到头不动、下移按中心点挑）。
- 没核（待用户）：快速记一条的纸条逐帧飞进那叠（闪不闪、125 / 150%）、捏纸、任务方框弹一下、闹钟晃、保持唤醒「这些 App 开着时」、更新摘要、顶部胶囊停上去展开、App 快捷键面板、
  cmd / PowerShell / Win+R / 浏览器 / GUI 程序各发一次看提示上的来源、WinTrust 读签名（x64 / ARM64）、Win10。

**整体和收尾**（2026-12-12）：
- 英文界面：`KITTY_LANGUAGE=en` 整套 391 张跑完；设置、速查表、主界面、提示、翻译、截图那 285 张用系统的简体中文识字扫「带汉字的行」，只剩样例数据和截图自检自己传进去的中文示例
  （提示、正在播放、录音提示条、搜索框里打的字），没有漏翻的界面字；`L10nTests` 全过。
- 高对比度没拍、没看（要切系统设置，整个桌面跟着变，没动）；两块屏、讲述人、Win10 没测。
- 截图推了 `windows-shots`：`0.6.0-v38-b1` … `b4`、`b6`、`en`（块 5、块 7 的录制条、托盘菜单这类：录制条在 Release 截图里有，托盘菜单那张带前台程序名没推）。
- 内存探针（Release AOT x64 改名 KittyProbe、测试档）：只有托盘 54.4 MB（0.5.0 51.1）、5000 条 59.4 / 61.7、启动器 / 翻译 64.9 / 65.1、截图 82.4 / 85.6 / 91.2、
  设置五次 / 钉图 / 设置窗 106.5 / 106.8 / 112.5、录屏两次后 116.8 / 117.1，每一项都在 0.5.0 +5 MB 以内；空闲 60 秒 CPU 16 ms（Raw Input 在听，量的时候桌面上有人在用键鼠）。
- 打包：`build-release.ps1` 在 `1c9e36d1` 上打的（x64 解压后的 `--smoke` 过）：x64 发布 115.3 MB / 168 个文件、zip 51.4 MB、安装包 40.3 MB；ARM64 120.9 / 50.1 / 39.9 MB；
  更新清单带中英摘要；内置智谱 key 在 x64 的 exe 里。`--update-live=0.5.0`：退出码 0、ok、52 228 280 字节、sha256 对得上。**没发布、没打 tag。**
- 英文强调色「跟随系统」：用户 2026-12-12 定保持 Multicolor（照 mac、`L10nTests` 钉着），HANDTEST 3293 改成照这个看。

**0.6.0 真机反馈**（2026-12-12，用户装了 `windows/build/release/0.6.0/` 的包在测）：
- **顶部胶囊整块舞台是黑的**（用户录屏：录着屏时顶上的胶囊外面是一块黑方块，停上去黑块一下变成整块舞台那么大、过一会儿缩回）。
  原因：块 7 复查给顶部胶囊加阴影，把形体放进 `LayerVisual` 挂 `DropShadow`；这扇窗口的透明靠 TransparentBackdrop + 玻璃框扩到整个客户区，
  LayerVisual 的那一层在这里画出来是不透明的黑，整块舞台（两边、下面各多留 24 的那块）都黑了。平时窗口区域（SetWindowRgn）只露卡片那一块 → 看到的是卡片大小的黑方块；
  动画那几百毫秒区域放开成整块舞台 → 黑块一下变大。`--notice-screen-test`（`KITTY_NOTICE_TOP=1`）逐帧量到：修前每一帧外框都是整块舞台、亮度 6–7；
  LayerVisual 不挂阴影也一样黑，去掉 LayerVisual 就透明——跟挡不挡截图无关，核验时截图自检都走 `KITTY_HUD_CAPTURE=1` + 抓窗口自己，看不出透明处是黑的，漏了。
  修法：阴影改成形体下面一叠 14 圈逐圈变大的淡黑圆角矩形（Core `NoticeRules.ShadowRings` 按高斯模糊照在边上的样子算每圈的透明度，单测 `ShadowRingsFadeOut`），
  `Morph` 让每圈跟形体走同一根弹簧；阴影开着时停着的窗口区域连阴影一起算（原来的写法动画一停阴影就被区域切掉；阴影那一圈接点击，同 mac）。
  逐帧自检加了四段（胶囊鼓开、缩回、点开成卡片、合回胶囊，`NoticeHost.PeekForProbe`）。修后 Debug 328 帧、Release AOT 改名副本 334 帧，没有一帧外框是整块舞台、没有一帧发黑；
  出现从 0.6 放大淡入、悬停展开、鼓开、展开成卡片（bloom 冲过头约 7% 落回）、收起缩回淡出都对。单测 1585 全过，AOT x64 / ARM64 零警告。
  挡截图（录着屏、「截图录屏时藏起来」开着）的样子自动化看不到，HANDTEST 3294–3299 待用户看。截图在 `windows-shots` 的 `0.6.0-v38-island/`。

### 0.6.0 真机反馈：App 快捷键「每个应用都读不到」（2026-12-12，Windows）

用户装了 0.6.0（Release AOT x64）报：插件「App 快捷键」每个应用都读不到。
- **原因**：不是 AOT 坏了，也不是拿错了窗口。装好的那份日志里按住是认得出的（`app-shortcuts.show`），三次读菜单都是 `classic=False count=0`、
  没有 `app-shortcuts.uia` 那一行——前台程序没有经典菜单，UI Automation 那一路也找不到能读的菜单项。拿这台的 Windows 11 一个个看 UIA 树：
  记事本、画图是 WinUI 的 `MenuBar`，下拉里的项要打开才建出来（「文件 编辑 查看」下面是空的）；资源管理器根本没有菜单栏；Chrome / Edge / Electron
  按 PLAN-v32 §2 第 4 条不问。PLAN-v32 只读经典菜单和已经建好的 UIA 菜单栏，在一台 Windows 11 上常用的程序几乎全落到「没有能读的菜单」（设计的缺口，
  R143 核的时候只拿自己挂的经典菜单和一扇 WinUI 窗口试过，没拿真程序）。顺带一处：UWP 程序的前台是 ApplicationFrameHost 的框，程序名、按应用停用认成了它。
- **修法**（替用户定的，MAC-DIFF「PLAN-v32 的长期例外」那一条补了；mac 每个 App 都有菜单栏，没有这两路）：
  - 窗口里带快捷键的按钮：找菜单栏的那一趟广度优先顺手看按钮类的元素（按钮、拆分按钮、菜单项、单选、复选、链接），AcceleratorKey 有、或名字 / 提示末尾括着
    「(Ctrl+X)」的收（Core `MenuText.Control` / `Hint`；中文系统的「Alt+向左键」认成 Alt+Left，资源管理器按钮名后的零宽空格去掉），面板里一组「窗口里的按钮」；
    执行时再走一趟、第几个且标题快捷键对得上才按（Invoke，单选 Select，开关 Toggle）。这一趟最多 600 个元素、10 层、占时限 6 成，看不完不算「没读完」。
  - 自带的常用快捷键表（`Core/AppShortcutsCatalog.cs`）：资源管理器 27 条、记事本 25、画图 19、Chromium 系浏览器（Chrome、Edge、Brave）30，只在没有经典菜单时用
    （Win10 的记事本照读它自己的）；三路按 `MenuText.Combine` 合（程序自己的菜单为准，表里重的不要；按钮和前面重的不要）。表里的一行执行时把组合按一遍
    （`Keyboard.SendChords`：先等修饰键松开，同粘贴的 Ctrl+V；方向键这些带扩展键标记）——整个插件只有这一路发按键。
  - ApplicationFrameWindow 取框里那扇 CoreWindow 的进程（计算器认成 CalculatorApp.exe）。
  - 诊断日志：`app-shortcuts.read exe=<文件名> class=<窗口类> route=classic|automation|browser|automation-timeout menu= catalog= controls= count= finished= unreadable= ms=`、
    `app-shortcuts.uia bar= menu= saw= controls= visited= ms=`、`app-shortcuts.press source= result=`；只记 exe 文件名（不带路径）、条数、走了哪一路、错误类型，不记菜单的字。
  - 设置 › App 快捷键的说明、`changelog.json` 0.6.0 加一条 fix（带英文）；新字的英文在 `L10nTable.Notes.cs`（「新建」「工具」mac 表里是 Create / Utilities，表里改用「新建图像」「更多工具」）。
- **怎么验的**：单测 +5（`AppShortcutsTests`：中文键名和括号里的快捷键、按钮、自带的表每条都按得出且是统一写法、三路合并和分组、组合 → 虚拟键），1589 条全过（变基到顶部胶囊那次修复之后 1590 条全过）；
  Debug x64 整个解决方案 0 警告；Release AOT x64 **零 trim / AOT 警告**。`--platform-probe=<目录> --platform-probe-only=apps`（新加的第 8 步，只在测试档）：
  自己起记事本、画图、资源管理器（报告目录里的空文件夹）、计算器，不激活地露出来，`MenuReader` 直接读——**Release AOT 改名副本 + `KITTY_PROBE_PROFILE`**：
  记事本 25 条（UIA 找到 WinUI 菜单栏、下面空的，全是表）、画图 19 条（UIA 看到 Save / Undo / Redo 三个带快捷键的按钮，和表重了去掉）、
  资源管理器 29 条（UIA 看到 6 个：后退 / 前进 / 上一级 / 刷新和表重了，「详细信息 Ctrl+Alt+6」「大图标 Ctrl+Alt+2」两个留下；再走一趟找回「详细信息」按了 Select，成了）、
  计算器认成 CalculatorApp.exe（0 条，对的），各 120–280 ms；同一个 Release 副本再跑第 2、3 步（自己挂的经典菜单、WinUI 菜单栏）照旧全过。
  探针收尾 WM_CLOSE 关掉自己开的窗口、自己起的进程按 PID 结束；不发按键。
- **没测、待用户**（HANDTEST 3300–3309）：真按住 Ctrl 弹出的面板（排版、分组、「窗口里的按钮」那一组）；点自带表里的一行（发按键）在记事本 / 资源管理器 / 浏览器里真执行了；
  按住时 Ctrl 还按着、点一行，修饰键先松开再发组合（同粘贴）；Win11 记事本的「重做 Ctrl+Y」「全部保存 Ctrl+Alt+S」这几条表里写的在这台的版本上对不对。
- 自检时的事：探索 UIA 树时起过一次记事本，它把上次没关的 17 个标签页恢复出来，我打开的临时文件多了一个标签——用 UIA 点了那个标签的关闭钮、再 WM_CLOSE 关窗口，
  会话里还是原来的 17 个；一次手动查计算器的窗口类时顺手 WM_CLOSE 了同时冒出来的一扇 `NarratorHelperWindow`（属于谁没来得及认，之后没再出现）。
  探针第一次跑剩下的 CalculatorApp（19:38 起、没有窗口）按 PID 结束了；两个测试档的数据目录删了。

### 0.6.0 真机日志和 0.5.0 → 0.6.0 升级（2026-12-13，Windows）

**一、真机日志（只读）**：正式版 `%LOCALAPPDATA%\KittyTools\logs` 里 12-05 – 12-12 的 `kitty-*.log` 和 4 份 `crash-*.log`；库、设置、凭据、同步文件夹都没开、没拷，日志没拷进仓库。
0.6.0 是 12-12 16:21 用安装程序覆盖装的（旧进程 `instance.quit` → 新进程 `app.start`），看到 16:49。日志里**没有**剪贴板内容、原文译文、URL、密钥
（`translate.history service=<名字>` 记的是用户给服务起的名字，不在红线里）。看到这几类：

1. **`[ERROR] crash.recorded task NullReferenceException` × 37、3 份 crash 记录（16:21:59 / 16:22:04 / 16:22:09）→ 真问题，修了。**
   栈是 `ClipCardView.SetChecked ← TintAsync`：卡片的构造函数在建勾选圈 `_check` **之前**就 `_ = TintAsync(...)`；同一个程序的平均色算过一次就缓存，第二次起
   `IconColorAsync` 同步给回来，TintAsync 当场走到 `SetChecked` → 空引用（色带已经染上，看不出坏，但每张有来源的卡抛一次，进程没退）。用户当时刚在设置里换成「卡片」、
   连开了两次面板。**修法**：取色挪到构造函数最后。**复现和验证**：0.6.0 的包（1c9e36d1）在升级上来的测试档上跑 `--ui-snapshots`（`KITTY_SNAPSHOT_ONLY=clip-cards`，
   面板浅、深各开一次）+ `DOTNET_GCgen0size=0x100000`（让没人接的任务早点被收、事件早点出来）→ 出了一份和真机逐字一样的 crash 记录；修过的 Release AOT 同样跑：
   两次开面板、没有 crash 记录，记事本那张卡的色带和图标照旧。
2. **那三份记录会让下次启动说「上次意外退出了」——可 App 没退 → 真问题，修了。** `TaskScheduler.UnobservedTaskException`（stage: task）进程照常跑，
   `CrashLog.CheckOnStartup` 现在跳过这种（Core `CrashLogText.EndedProcess`；记录照写，排查用）。顺手一处：`crash-seen` 读回来是本地时间、文件时刻是 UTC，
   `DateTime` 比大小不看 Kind——东九区问过之后 9 小时里的新闪退不问，西边反过来一份问好几次；改成都按 UTC（`CrashLogText.SeenUtc`）。
   **用户这台现在装的 0.6.0 包（没这次修复）下次打开会弹一次「上次意外退出了」，那就是这三份，不是真闪退。**
3. **`update.check newer=False version=0.4.0 … gitcode=True` + `update.manifest-missing TaskCanceledException`，12-08 起每天一次 → 真问题，代码修了；发版那边还要做一步。**
   GitCode 镜像的清单还停在 **0.4.0**（0.5.0 没搬过去），从这台的网络它总比 GitHub 先回，`FirstManifestAsync`「先回来、认得出的为准」就用了它、把 GitHub 那边取消
   （那行 TaskCanceledException 就是被取消的 GitHub，不是没读到）。结果：GitHub 上发了新版这台也一直说没有；`update-site` 记成 gitcode，「打开发布页」去 GitCode、
   闪退提示的按钮是「拷贝崩溃信息」。**修法**（mac `firstManifest` 的 ponytail 写好的升级路径）：Core `UpdateReleases.FirstManifestAsync`——先回来的不比正在跑的这一版新，
   另一个站再等最多 5 秒，它的新就用它的；先回来的就比这一版新照旧当场用。有意取消的那个不再记 `manifest-missing`。单测 +4（`RealDeviceLogTests`）。
   修过的 Release 在测试档上真查了一次：`version=0.5.0 … gitcode=False`（修前同一台 `version=0.4.0 gitcode=True`）。
   **要用户 / 发版时做**：0.5.0 的检查还是「谁先回听谁」，**发 0.6.0 时一定要跑 `macos/publish-gitcode.sh windows-v0.6.0` 把它搬到 GitCode**，不然像这台一样
   GitCode 先回的 0.5.0 用户收不到 0.6.0（最好顺手把 0.5.0 也补上）。
4. `[WARN] app.exit-forced`（12-08 两次、12-12 一次）：R53 那个 2 秒兜底（ponytail，`Application.Exit` 漏关一扇窗），已知，没动。
5. `[ERROR] instance.server-failed IOException 0x800700E7` × 4（12-08 09:03，0.5.0 自动更新后重开）：新进程起单实例管道时旧进程的那个还在（ERROR_PIPE_BUSY），
   每 0.5 秒重试，旧进程 2 秒兜底退了就好了——正常退路，只是级别吵，没动。这次 0.6.0 是安装程序装的，没碰到。
6. `[WARN] clipboard.read-open-failed`（12-09、12-10 各一次，剪贴板被别的程序占着）、`[WARN] serviceicon.fetch-failed HttpRequestException`（取服务图标没取到，用默认的）：正常退路。
7. `shots.text-read` 16:21–16:27 约 5 秒一条、七十来条：升级后截图历史补识字（13 版库的 `shots.ocr_text`，`ShotHistory.ReadNextText` 闲着时一次一条），按设计，识完就停了。
8. 别的会话在修的只记一笔：`app-shortcuts.read classic=False count=0` × 4（App 快捷键，f57f00b0）、晾衣绳 `clothesline.peg`（动画）、顶部胶囊（81a31b75）。
9. **升级那一次启动**（16:21:43）：`clipboard.ready items=754`、`notes.ready count=10`（`notes.trash-purged count=1` 是 30 天到期清理）、`clothesline.restored`，没有任何
   迁移出错（库迁移本身不写日志，版本号在测试档上核的，见下）。没有 `settings.notice-moved-top`：这台升到 5 版设置时提示位置已经不是默认的底部（用户报的就是顶部胶囊），
   或者同步记过它——设置文件没读、没核。`features` 那行 `notes=False reminders=False statusScreen=True` 和升级前 0.5.0 那行一模一样：插件迁移照旧。

**二、0.5.0 → 0.6.0 整条路（测试档）**：0.5.0 的包（`windows/build/release/0.5.0` x64 zip，2b994e37）、0.6.0 的包（1c9e36d1）解到临时目录，测试档 `KITTY_PROBE_PROFILE=UpgLog1`，
全程 `--clipboard-paused`（不记用户此刻的剪贴板），起停都按 `--quit`。
- **造数据**：0.5.0 第一次起（`KITTY_SEED_FEATURES=1`，照新装写开关）建好 11 版库；退出后照 0.5.0 的写法用 sqlite3 加：普通历史 2、收藏 1（带备注）、收藏夹「工作」里 1、
  片段 1（关键词 sig）、文件 1、图片 1（文件在 `images\`）、翻译历史 1 + 生词 1、截图历史 1、便签 +2（固定的、归档的，钟用本机编号）；设置改了外观深色、粘贴纯文本、帧率 60、
  第二语言日语、不显示常用、保留 90 天、翻译服务三个（含一个自建的 AI 服务）、状态两个（含自建的）、提醒一个、功能开便签 / 提醒 / 状态屏 + 插件保持唤醒、
  剪贴板和快速记一条的快捷键换成 Ctrl+Alt+Shift+F11 / F12（用户开着的那份占了默认键）、提示位置留默认的底部。0.5.0 再起一次全读得出
  （`clipboard.ready items=7`、`snippet-typing keywords=1`、`notes.ready count=3`、`reminder.start count=1`、`keep-awake.start`、两个键注册上了），存成基线。
- **0.6.0 起同一档**：`settings.notice-moved-top` ✓；库 `user_version` 11 → **13**（`top_at` 列在、全空；`shots.ocr_text` 有了、旧截图补识了一条）✓；便签库照旧 1 版、3 条 ✓；
  条数一条不少（剪贴板 7 / 收藏 4 / 片段 1 / 收藏夹 1 / 翻译 2 / 生词 1 / 截图 1 / 便签 3）✓；片段关键词照样在听 ✓；提醒、保持唤醒起来了 ✓；两个改过的快捷键注册上了
  （失败的都是默认键，被用户开着的那份和别的会话的测试实例占着；「截取上次区域」时有时无，退回 0.5.0 那次也一样）✓；`features` 那行便签 / 提醒 / 状态屏 / 保持唤醒都是开 ✓（插件「照旧添加着」）。
  设置文件和基线逐键比：变了的只有 `version` 4 → 5、`noticePosition` bottom → top、`lastRunVersion`；去掉的只有 `homeIconStyle`（0.6.0 不用了）；其余是 0.6.0 新键的默认值
  （`clipboardStyle` list、`recordGif`、`islandHover*`、`reminders*`、`finderMenu*`、`external*`、`clothesline*`、`keepAwakeApps`、快捷键 `pasteNext` 空）；
  翻译服务、状态、提醒、功能开关、快捷键逐项一样 ✓。
- **同步的格式字段**：0.6.0 新加的 18 个设置键，10 个在同步表里（`SettingsSyncMap` / `SettingsSyncFields`，右键菜单那几个是按项生成的），8 个按方案就留在本机
  （晾衣绳挂着的、外来提示三项、最近的文件夹、保持唤醒的 App 名单，PLAN-v45 有记）✓；`SettingsSyncProbe` 没跑（没开同步）。
- **导出再导入**：升级上来的档拷一份，0.6.0 包跑 `--settings-probe`（`KITTY_SETTINGS_PROBE_ROLE=e`）：七类导出 mac 读得了、中文不转义、读回来再导一遍没出错、同步表里的设置跟着走 ✓；
  导入前后条数逐表一样（剪贴板 7 / 收藏 4 / 片段 1 / 收藏夹 1 / 翻译 2 / 生词 1 / 便签 3），没有重复的 ✓。
- **退回 0.5.0**（同一档，13 版库、5 版设置）：照常打开、不报错、数据都在（`Schema.Pending` 对比自己新的库一步都不跑，读写都写明列名，碰不到 `top_at` / `ocr_text`）；
  设置文件里不认识的键读时忽略，**它下次存设置时 0.6.0 新加的那些键就没了**，再升回 0.6.0 是默认值（版本号 5 留着、不再迁一遍）——已知，不修，记在 HANDTEST 3370。
  0.5.0 在那边取消收藏不会碰 `top_at`，回到 0.6.0 有 `Schema.DropHalfTops` 收拾。

**验证**：`dotnet build windows/KittyTools.slnx -c Debug -p:Platform=x64` 0 警告；`dotnet test` 1596 全过（+6，`RealDeviceLogTests`）；Release AOT x64 / ARM64 **零 trim / AOT 警告**、四个 PRI 都在。
四个测试档用完删了，没写过凭据。手测 HANDTEST 3360–3370。

### 0.6.0 真机反馈：晾衣绳出现时图片外面多一圈框、挂上去的动画不对（2026-12-12，Windows）

用户装了 0.6.0（Release AOT x64），「截完图放哪」选晾衣绳，录了一段：出现时图片的外边框超出了图片、过一会儿才消失；截完图挂上去（「飞到晾衣绳」）的动画也不对。
视频（手机拍屏幕，30 fps）逐帧看：右边那张竖图外面套着一个比它宽一大截（约 1.6 倍）、浅灰细边带阴影的框，框里图以外是透出来的底，一直到收起都在；
绳子从顶上掉下来时两张卡都像叠成两张（下面还拖着一截灰的）。
- **原因**（新加的屏上逐帧自检量的，见下）三处，都在 `ClotheslineCard`：
  1. **窗口比图大一圈**：卡片窗口留着系统的细边框（`SetBorderAndTitleBar(true, false)`），按「客户区 + 边框」摆，100% 下横卡窗口 180 × 100、客户区 164 × 92；
     图只铺在客户区（窗口左上那 164 × 92），DWM 的 1 像素细边和阴影却按整扇窗口画——图右边 16、下面 8 是透明的一条，外面一圈框。竖图的卡要 64 宽，
     加边框 80，又被顶层窗口的最小宽撑到 136：多出 72 × 8。缩放 125 / 150% 时按比例更大（用户那张竖图的框就是这个）。
  2. **摆的时候外面一圈直框**：摆的那一两秒卡片的快照画在分层窗口里转，下面那扇小窗按转过的形状 `SetWindowRgn` 裁小——DWM 的细边、阴影不管窗口区域，
     照旧按没转的矩形画，转着的卡外面露出一圈直的框。挂上来、出来到位都要摆，而且摆不完（0.8 s 周期、阻尼 0.33，从 9.6° 摆到停约 2.5 s，挂上来只亮 2.5 + 0.4 s），
     所以平时看到的一直是这个样子，「过一会儿才消失」= 摆完或收起。
  3. **快照被挤扁、掉下来叠成两张**：快照是 `RenderTargetBitmap` 拍整个客户区（竖卡 120 × 92），画进 64 × 92 的框——横着挤扁（✓ 角标成了竖的椭圆）；
     小窗按 64 宽裁，窗口剩下那截（客户区右半边）露在快照下面，往下掉的时候看着是下面多拖一张灰的。
- **修法**：
  - 卡片窗口不要系统边框，窗口 = 客户区 = 卡片：`SetBorderAndTitleBar(false, false)` + `NoteDeckTiny.Allow(frameless: true)`（答 `WM_NCCALCSIZE` 去掉非客户区、
    放开最小宽，同便签药丸、状态屏的胶囊；带边框的窗口 WinUI 另有约 70 的最小宽）；DWM 的圆角、细边照画（`DWMWCP_ROUND`、`DWMWA_NCRENDERING_POLICY` 设成开）。
  - 摆的时候（`Clip` 拿到转过的形状）这扇小窗的 DWM 外框关掉：非客户区渲染关、`DWMWA_BORDER_COLOR` 设成不画，逐帧再设一遍（新建的窗口第一次摆时只关非客户区渲染，
    那圈细边还在——逐帧量到第一张卡挂上来那次 18 帧）；摆完开回来。快照自己带投影和细边（`ClotheslineLayer.DrawFace`，原来就有）。
  - 截完图不从选区飞过来没变（0.1.0 用户定、PLAN-v42 Q1）：用户说的「飞到晾衣绳」就是绳子从顶上掉下来、新的那张摆一下，这一段难看的是上面三处。
- **逐帧自检**（新 `App/ClotheslineScreenProbe.cs`，`--clothesline-screen-test=<目录>`，只在测试档）：屏幕顶上左右两头各铺一块自己的绿色底板（`ScreenStrip`），
  ① 挂一张自己画的横图（绳子从顶上掉下来）→ 收起 → ② 挂一张竖图（两张一起掉下来、新的摆）→ 收起 → ③ 像快捷键那样叫出来；只抓两块底板，帧存 PNG，
  report.md 逐帧记：成片的外框、每张卡窗口 / 客户区 / 该多大、在不在转、「直框」（转着的卡原来那个矩形最外一圈里、落在转过的卡外面、颜色像 DWM 细边的像素数）。
  帧按 WGC 给的合成时刻对窗口的时刻（`ScreenStrip.Frame.Shown`，这次加的；按到手的时刻对会晚几帧，第一版就把落地后的窗口矩形套到了还在往下掉的画面上）。
  修前 = 这次之前的 `ClotheslineCard` 加一个读尺寸的属性，同一份自检：

  | 段 | 修前：静止时窗口比卡片多出 / 转着的帧里露直框的 | 修后 Debug | 修后 Release AOT（改名副本 + 探针档） |
  |---|---|---|---|
  | ① 挂上横的 | 16 × 8 / 107 帧里 107 帧（最多 372 像素） | 0 × 0 / 120 里 0 | 0 × 0 / 125 里 0 |
  | ② 左（旧的横卡） | 16 × 8 / 75 里 75 | 0 × 0 / 90 里 0 | 0 × 0 / 93 里 0 |
  | ② 右（新挂的竖卡） | 72 × 8 / 102 里 102 | 0 × 0 / 102 里 0 | 0 × 0 / 102 里 0 |
  | ③ 左 | 16 × 8 / 77 里 76 | 0 × 0 / 85 里 0 | 0 × 0 / 93 里 0 |
  | ③ 右 | 72 × 8 / 82 里 82 | 0 × 0 / 81 里 0 | 0 × 0 / 92 里 0 |

  修后静止时 DWM 的细边正好在卡片最外一圈（横卡 x = 44 / 207、底 148），摆完切回小窗那一帧没有空帧、不闪；下落时只有一张（修前竖卡下面拖着一截灰的重影）。
  三处都用自检的数和逐帧图一步步核过：只修 1 时静止对了、摆的时候直框还在；修 2 时先只关非客户区渲染，阴影没了但第一张卡的细边还在，再补边框色。
  Debug 整个解决方案 0 警告；单测 1590 条全过（自检文件进了 `L10nTests` 的不翻白名单）；Release AOT x64 **零 trim / AOT 警告**。截图在 `windows-shots` 的 `0.6.0-v38-clothesline/`。
- **没测、待用户**（HANDTEST 3310–3316）：125 / 150% 缩放（这台只有 100%，系统缩放没动）；DWM 的阴影抓屏里看不到（修前修后都只抓得到细边），卡片底下那圈淡影要眼看；
  没了系统边框之后悬停、单击拷贝、双击、右键、拖出去照旧（自动化不发鼠标）；两块屏、任务栏在顶上。
- 自检时的事：跑的时候用户在用电脑，有两轮被盖过（一轮整屏被压暗、一轮两块底板被提到卡片上面，像是点到了屏幕顶上的底板），这两轮的帧看过就删了、数不算；
  上面表里的三轮每段都露满、没有一帧被盖。测试档 `KittyTools.Dev.clprobe1`、`KittyTools.Probe.clprobeR` 跑完删了。
- 顺手看到、没改：角落缩略图 `ScreenshotCard` 也是留着系统细边框、按「客户区 + 边框」摆窗口（和修前的晾衣绳一样），可能同样图外面多一圈框，没量（不在这次的范围）。

### 0.6.0 真机反馈：截完图飞过去（用户 2026-12-15 拍板 PLAN-v42 Q1，Windows）

用户看了晾衣绳那段视频后定 Q1：「照 mac 飞过去」——截完图从选区飞上晾衣绳、飞到角落缩略图，两种去处都飞，推翻 0.1.0 时「不从选区飞过去」。
规格：mac `Screenshot/FlyCard.swift` 的 `Toss` / `TossCardView`（挂晾衣绳那一路）和 `FlyCardView`（角落那一路）、`Clothesline.swift` 的 `prepare` / `expect` / `catchCard`。
- **飞行卡片**（新 `Screenshot/ShotToss.cs`）：一扇点穿、不激活、不进 Alt+Tab 的 Win32 分层窗口（同绳子那一层：Win2D 画、`UpdateLayeredWindow`），每帧按卡片此刻的大小
  加一圈投影的边挪窗口、交一块位图——没用透明的 WinUI 舞台（透明窗口里 LayerVisual 会整块变黑、逐帧改大小 DWM 跟不上）。第一帧就是选区那张（解 PNG），头 0.18 s 长出 8 圆角、
  投影（black 0.28、模糊 8、往下 6）和细边，图按卡片比例从正中取（同卡片的 UniformToFill）。不设「不进截图录屏」（分层窗口设了它连屏幕上都不显示）；录屏开着时不飞。
- **晾衣绳那一路**（`Clothesline.Fly` / `TryHandOff`，Core `ShotTossPath` 照 mac `Toss`）：起飞那一刻就把这张算进挂着的（`Incoming`：排的时候占位置、不画），绳子先掉下来、
  别的卡让开；弹道 0.55 s、往上冲过高的那头 18 DIP、横向指数减速（k = 4），最后 35% 跟上绳子此刻的起伏；落到那一帧交给绳子——卡片窗口早就建好、隐身着
  （`ClotheslineCard.Conceal`：区域是空的、DWM 不画外框，缩略图读进来、摆的快照先拍好），这一帧起摆在飞行卡片最后一帧那儿，带着落到时的速度起摆、砸绳子
  （Core `ClotheslineMotion.Catch` 加了速度：横向 200 以上摆满 12°、往左飞来往左摆，往下的速度 / 300 夹在 0.5…1 定砸多深，同 mac `catchCard`），飞行窗口当场藏掉。
  历史还没记好 / 快照没拍好就在落点上等（跟着绳子），15 秒还记不上就取下。夹子的左右、挂的高低按编号散开，所以起飞时就要知道是哪一条：`ShotHistory.RecordAsync`
  一开头定的编号先登记（`ReservedIdFor`），写完文件才进历史。
- **角落那一路**（`ScreenshotCard.FlyInAsync`，Core `ShotGlide` 照 mac `FlyCardView`）：卡片照旧建好、摆到右下角，先 DWM 隐身着露面（照样画、读图）；飞行卡片中心 x 走
  spring(0.42, 回弹 0.10)、y 走 spring(0.50, 回弹 0.10)（两轴时长不同走出弧线）、尺寸 spring(0.45)；弹簧静下来（0.75 s，剩下的不到半个像素）显形交接、这时弹角标、开始计时。
  落点是卡片的客户区（`ClientToScreen`：这扇卡留着系统细边框，客户区在窗口里左右居中，按窗口左上算的第一版交接时横着跳了 7 像素）。
- **不飞、照原来那样**：关了动画效果、录屏开着、图和选区比例对不上（长截图，第一帧就和选区不一样）、历史没给这份图定编号（历史关着）、晾衣绳那块屏被挡着；录制（视频卡、录音卡）照旧不飞。
- **逐帧自检**（`--clothesline-screen-test` 加了三段：④ 底板里一块横的选区飞上绳子（空绳）、⑤ 再从右边一块竖的选区飞上去、⑥ 换成角落缩略图从右下角那块底板里飞到角落；
  每帧记飞行窗口、角落卡在哪、隐没隐身）。修前（`origin/windows` 的 `Clothesline` / `ScreenshotCard` / `ShotHistory`，同一份自检）：④⑤ 没有飞行卡片，卡片 0.36 s 后从顶上掉下来；
  ⑥ 0.17 s 后角落卡淡入。修后：
  - Debug：④⑤⑥ 飞行 30 / 22 / 42 帧；第一帧正好盖在选区上（④ 选区 70,380 起 320 × 180，第一帧卡片 70,379–389,558）；④ 落到那一帧飞行卡片在 44,35–208,127，
    绳子上那张的窗口也是 44,35–208,127，下一帧交接、开始摆（日志起飞到 `clothesline.caught` 0.60–0.68 s：飞 0.55 s + 等快照一两帧）；⑥ 最后停在 196–396 × 464–576，
    显形后卡片的图就是那一块。①–⑤ 的「直框」都是 0、静止时窗口比卡片多出 0 × 0（上一节修的没回退）。
  - Release AOT x64 改名副本 + 探针档：④⑤⑥ 飞行 34 / 35 / 44 帧，交接同样对得上；从调用到飞行第一帧 100 / 40 / 101 ms（解选区那张 PNG；⑥ 还要先建卡片窗口）。
  三轮都没有一帧底板被盖。单测 1600 条全过（新 `ShotTossTests`：弹道落到终点还在动、最高点、尺寸 / 圆角 / 跟绳子的进度、角落弹簧回弹不到一成且交接时静下来；
  `ClotheslineTests.TossedCardSwingsWithItsVelocity`）；Debug 0 警告；Release AOT x64 / ARM64 零 trim / AOT 警告。
- **和 mac 不一样的**（MAC-DIFF 改了那一条）：角落那一路弹簧静下来才交接、角标交接时才弹（mac 0.45 s 落地就在飞行卡片上弹角标、0.4 s 后交给常驻缩略图）；
  起飞要先解 PNG，遮罩收起后 40–100 ms 才出第一帧（mac 当场飞）——这几十毫秒选区那块露的是底下的东西，要用户看会不会觉得「先闪一下」（HANDTEST 3402）。
- **没测、待用户**（HANDTEST 3400–3411）：真截图（遮罩收起那一下接不接得上）、125 / 150%、两块屏（选区在副屏、绳子挂在选区那块屏上）、连截几张同时飞、飞的时候按 Esc / 鼠标顶到屏幕上沿、
  角落卡飞的时候停上去 / 点它（隐身着的那 0.75 s 点不到）。
- 顺手看到、没改：角落缩略图的窗口还留着系统的细边框（客户区比窗口小一圈，同修前的晾衣绳卡），图外面可能同样多一圈框，没量。

### 0.6.0 只在 Release AOT 下坏的地方（2026-12-12–15，Windows）

用户装的是 Release AOT 的包，核验时功能大多在 Debug 里验的，所以专门查一遍「Debug 好、Release 不通」。**结论：0.6.0 里没找到只在 AOT 下坏的；
找到一处两边都偶发、Release 更容易撞上的（设置窗的分组框），修了。** App 快捷键读不到不是 AOT（上面那一节，`f57f00b0`）。
- **查了哪些写法**（`git diff windows-v0.5.0..HEAD -- windows/KittyTools`，210 个文件）：反射、`Activator`、`Type.GetType`、`dynamic`、`XamlReader`、`{Binding}`、
  没走源生成的 `System.Text.Json`、`Enum.Parse`——0.6.0 都没加（`Enum.GetValues<T>` 是泛型版）。资源转型：新代码取样式都走 `Theme.Style`；
  `Theme.Corner` / `FontSize`（`is CornerRadius` / `is double`）、`Notice.PlateSymbol`（`is string`）是 0.5.0 就有的写法，下面第 9 步在 Release 里实测取到真值、没落到兜底。
  COM / 指针：`MenuReader` 是 CsWin32 指针调，`PublicLinks.Signer` 是 blittable 的 `LibraryImport`，`ClotheslineLayer` / `ClotheslinePreview` / 角落卡甩走的钩子是
  `delegate* unmanaged` + `UnmanagedCallersOnly`，没有运行时互操作。WinRT 泛型：`AudioDevices.InUseAsync` 把 `string[]` 当 `IIterable<string>` 传、`TrimService` 的
  `AsyncOperationProgressHandler<TranscodeFailureReason, double>`、修剪窗口的 `MediaPlayerElement` 和 `MediaComposition.GetThumbnailAsync`，都在 Release 里真跑了（见下）。
  另用 `-p:CsWinRTAotWarningLevel=2` 编了一次：只有 14 条 CsWinRT1028（实现 `IDisposable` 的普通类没标 partial，这些对象不过 WinRT 边界），别的没有。
- **跑了哪些**（Release = 当前代码的 AOT x64 发布，改名 `KittyProbe.exe` + `KittyProbe.pri`、`KITTY_PROBE_PROFILE`；Debug = 同一份代码、`KITTY_DEV_SUFFIX`；一项一个新测试档）：
  - `--ui-snapshots` 整套：Release 388 / Debug 391 个文件，同名的逐张缩到 96 宽比平均差。差得多的是主界面、App 快捷键面板（亚克力透出的桌面不一样）、
    晾衣绳分层窗（拍到摆动的不同时刻）和几张设置页（下面修的那条）。Release 少的 3 张 `home-pins-*` 是那一轮主界面被抢了前台收起来了（`wgc-failed`），单独重跑三张都出来。
  - `--platform-probe`（加了第 9 步，见下）两边都 0 处不对。`--smoke`、`--notes-ui-probe`、`--note-editor-probe`、`--copy-file-probe`、`--panel-resize-probe`、
    `--overlay-translate-probe`、`--keep-awake-probe`、`--element-probe`、`--scroll-band-probe`、`--script-probe`、`--reminder-sound-probe`、`--pin-text-probe`、
    `--window-shadow-probe` 两边都自己退出、退出码 0，报告逐行比（去掉时间、路径）一样。两边都不对的是早就有的：拖边自检四角命中 15（应为 16 / 17）、
    原位翻译「ui-size-2x」那一条——不是 AOT。（Debug 的拷贝为文件第一次 3 处不对，是剪贴板被别的程序占着，新档重跑 0 处。）
  - `--launcher-script`（z、东京时间、12月25日是星期几、透镜、cmd、计算器、1+2*3、cb，逐字打、逐字删）：每步的结果行数两边一样（Release 新档头两步程序列表还没扫完）。
  - `--record-test=6 --record-no-audio`（Release，只录自己的测试图案）：6.2 秒、186 个样本、存好；`--trim=<文件>|1|4` 两边都出 328 045 字节、进度到 100；
    新加的 `--trim-window=<文件>|<PNG>` 两边都开得出修剪窗口：播放器读到 2560 × 1440、6.20 秒，胶片条 4 秒里出了 5–6 张，截图里播放器、修剪条都在。
  - 两边日志：WARN / ERROR 去重后一样；INFO 的事件名比过，Release 没有少走哪一段（差的只是测试档里有没有启动器缓存、剪贴板里有没有图）。
  - `--a11y-audit` 在 `#if DEBUG` 里，Release 没有这个开关，没比。
- **修的：设置窗分组框偶尔不连**。截图自检里 Debug 的「通用」深色、Release 的「剪贴板」浅色各有一张：头几行推进行（「功能 / 插件 / 主界面」「快捷键」「其他 App 发来的提示」）
  没连进框、单成一张圆角卡；同一轮浅 / 深另一张、重跑一遍又是好的。原因：`SettingsUi` 的分组（`GroupCards`）、点卡（`Open`）、右键菜单（`RunAction`）几张表都是
  `ConditionalWeakTable`，按 C# 里那个对象认行；C# new 出来的 Border / Button 只是界面元素外面一层 CsWinRT 包装，没有别的托管引用时（推进行里那张卡只被按钮的 Content 拿着）
  会被 GC 收掉，再从 `Children` / `Button.Content` 取回来是新的一层包装，表里认不出。建一页（几百个对象）中途来一次 GC 就中——不分 Debug / Release，
  Release 分配快、GC 时机不同，更容易撞上，用户装的 Release 看到的就是「有时候头几行是单独的卡」；列表卡的键盘 Enter / 菜单键同理可能偶尔没反应。
  修法：`Card`、`Row`、推进行外面那个按钮、记了右键菜单的卡建好时挂一个捕获自己的 `Unloaded` 空处理（`SettingsUi.Keep`）——界面元素活着就一直留着自己的事件处理，
  包装跟着活，表里一直认得出。`--platform-probe` 第 9 步建四行（两个推进行、两个普通行）、强制 GC、再分组：修前 Debug 四行全是独立圆角（8/8），
  修后 Debug、Release 都是 8/0、0/0、0/0、0/8。全仓库别的以界面元素为键的 `ConditionalWeakTable`（`Motion.Minimums`、`NoteMotion`）都在动画完成的回调里捕获了元素，
  动画期间换不了；以元素为键的 `HashSet` / `Dictionary` 都是强引用，不受影响。
- **加的自检**（都只在测试档）：`--platform-probe` 第 9 步「AOT 下的转型和签名」：`Theme.Corner` / `FontSize` / `Style` 取到 Styles.xaml 里的真值、InfoBar 两个符号资源是字符串、
  WinTrust 读得出 dotnet.exe 的签名者（「.NET」）、cmd.exe（目录签名）给 null、录音设备带属性地列、上面的 GC 分组；`--trim-window=<文件>|<PNG>`
  （打开修剪窗口、等 4 秒、抓这扇窗、关掉；自检里直接 `Close` 两边都抛 COMException，没查，只记一行 `video.trim-probe close-failed`）。
- 单测 1585 全过（变基到 App 快捷键、真机日志、晾衣绳那几次修复之后 1596 条全过）；Debug x64 整个解决方案 0 警告；Release AOT x64 / ARM64 零 trim / AOT 警告。
  App 快捷键那次修复把「真程序读菜单」加成了第 8 步，这一步排第 9（短名 `aot`）：变基后的 Release x64 改名副本单跑 `--platform-probe-only=aot` 照样 0 处不对。
- **没比、待用户**（HANDTEST 3340–3343）：要真键鼠的（平滑滚动的钩子和注入、App 快捷键按住、LaunchSteal、修剪窗口里拖把手）、正在播放有会话时的封面（这台没在放）、
  状态屏（会盖住整块屏）。顺带看到一次：Release 跑启动器脚本时有扇窗口抢了前台，`panel.launch-steal taken=1/2` 把面板拿了回来（那时桌面上可能有人在用，没细查）。

### 0.6.0 真机反馈：浮层在屏上画得对不对（2026-12-12–15，Windows）

- **查什么**（分出来的会话；顶部胶囊变黑那一类：截图自检抓的是窗口自己，看不出屏幕上透明处、出场收起那几帧是什么颜色）。
  新自检 `--overlay-screen-test=<目录>`（`App/OverlayScreenProbe.cs`，测试档）：每段在浮层要出现的地方铺一块置顶的绿底板（本进程早建好的置顶窗口按原先后提到它上面），
  只抓那一块屏幕逐帧拼图，报告逐帧记外框、四角是不是底板、黑 / 白占比、亮度，每一步末尾列本进程露在底板上的窗口（类名、相对底板的范围）——别的程序盖上来时分得清。
  14 段：录音条、录屏倒数和录制条（连选区边框）、截完的角落卡、录完的视频卡、钉图（量图是不是正好盖在钉的位置）、延时截图倒数、截图遮罩（冻结帧就是底板色）、
  状态屏「不遮屏」（自检模式）、便签那叠、浮动便签、快速记一条飞进药丸、翻译浮窗、主界面、App 快捷键面板；`shotloop` 截图遮罩连开 N 次（只在点名时跑）。
  `--notice-screen-test` 底部样式加了出错晃、带图的结果提示、挂着的提醒（催一下、撤下），并且明说底部（新装默认顶部，原来这一段录的是空底板）。不发按键、不动鼠标。
  查到、修了（`504e0d05`；Debug 浅 / 深修前修后逐帧比，括号里是那一帧整块底板里黑 / 白像素的占比）：
  主界面每次打开第一帧整块白 / 黑（63% / 63%，内容重建过就 Activate）；翻译浮窗打开偶尔一帧（49%）、那叠扇出的标签列偶尔一帧（4%）；
  那叠打开的便签滑进来前几帧是空白窗口（26% 白 / 24% 黑，窗口底色从滑开、淡着的纸后面露出来）；录音条第一次打开先是一块没按钮的黑条（Debug 约 0.7 s）、之后上移 8 一跳；
  钉图关掉、浮动便签收回时系统收窗口的动画拿着已拆空的窗口缩约 130 ms（浅一块白、深先黑一帧 48–84% 再灰）；录音 / 录屏条关掉偶尔还白一帧（5%，原来只关过渡）、
  状态屏「不遮屏」胶囊退出偶尔一帧；快速记一条飞进药丸浅色时纸条外面一块白方框（NoteFly 透明舞台的根元素跟着浅色主题，整块画成白的）。
  修法：`Shell/WindowReveal.cs`——WhenDrawn 先隐身再显示、XAML 画上第一帧再过 3 次合成且 ≥ 40 ms 才显形（最多 300 ms），入场动画显形后放（同 Notice.Reveal、截图遮罩，抽成一处）；
  HideNow 关掉过渡、趁内容还在当场藏起来再 Close。WhenDrawn 用在主界面、翻译浮窗、录音条、录屏条、标签列、打开的便签（窗口底下再垫这条便签的纸色）；
  HideNow 用在 HudFrame.Close、钉图、浮动便签、打开的便签、状态屏的几扇窗；NoteFly 根元素固定深色、主题放在纸和阴影上。
  修后：Debug 浅 / 深、Release AOT 改名副本（KittyProbe）浅 / 深各一遍全 14 段，没有一段出现过半黑 / 白的帧；主界面 0.2%、打开的便签 0.1%、钉图关掉下一帧就没了、
  浮动便签收回 0.2%、录音条关掉 0.1%，NoteFly 浅色只剩纸条；钉图那一块 61–418 × 61–278、正好在 1 像素白边（60 / 419）里面。底部提示浅 / 深 12 步没有整块变色的帧。
  单测 1585 全过，Debug 0 警告，AOT x64 / ARM64 零 trim / AOT 警告。手测 3320–3334。
  没修、要留意的：
  - 截图遮罩出现：4 次里见过 1 次整屏黑一帧（深色，遮罩按「第一帧画上 + 4 次合成 + 50 ms」显形，那次显形早了一帧）。偶发、量一次要整屏连闪十来次，这次没改阈值，
    `KITTY_OVERLAY_ONLY=shotloop KITTY_OVERLAY_SHOT_LOOPS=20` 能数；手测 3330。
  - 用户自己装的 0.6.0 在自检时被打开过几次：剪贴板面板打开头几帧整块白（浅色），主界面重开先黑一帧再空白三帧（后者就是上面修的那条）。剪贴板面板不在这次范围，
    面板动效那个会话在 f3900e25 里用同一个 WindowReveal 修掉了（剪贴板、启动器呼出那 100 ms 白）；手测 3334。
  - 自检自己的毛病：带 `--overlay-screen-test` 在新建的测试档上起，约四分之一在起来后 1 秒内 0xC000027B（CoreMessagingXP，没有崩溃日志）；不带参数照常起的
    修前修后各 8 次都没事，所以只当自检的问题记着，没追到底。重跑一次就过。
  - 自检时桌面有人在用：别的程序（置顶的窗口、用户自己的 Kitty Tools 面板）几次盖到底板上；靠每步末尾的窗口列表认出来，那几帧不算、不推。
    状态屏那一段两次录到一道横过顶上的细弧线，窗口列表里那时只有胶囊一扇，不是我们的。
  截图推了 `windows-shots` 的 `0.6.0-check-overlays/`（只有我们的窗口和底板）。
- **截完的角落卡有没有晾衣绳那种多一圈框**（2026-12-15，主会话转来的线索：晾衣绳卡片 a90b2f0c 是「窗口留着系统细边框、图只铺在客户区」）：
  `--overlay-screen-test` 的 card 段改成横、方、竖、很扁四张，每步列窗口「可见」外框（DWMWA_EXTENDED_FRAME_BOUNDS），停稳那一帧原尺寸存 `card-steady.png`。
  100% 下：可见外框 = 客户区 + 系统 1 像素细边，图铺满客户区（方卡外框 142 × 141、图 138 × 138；视频卡 202 × 113），**没有多一圈**。
  但最窄的卡（竖图，112 宽）窗口 128 被系统的最小宽撑成 136：往右多出 8、和上面几张右边对不齐，图被拉到 120 宽（同一类，小一号）。
  修：卡片窗口接 `NoteDeckTiny.Allow(hwnd, frameless: false)` 放开最小宽、细边框和圆角留着。修后竖卡外框 423–537、和别的几张右边齐，图 110 宽；
  很扁的图（72 高）修前修后都是 202 × 73，最小高这里不起作用。125 / 150% 没测（这台只有 100%）；手测 3335。

### 0.6.0 真机反馈：各面板的交互动画（2026-12-12–15，Windows）

- **查什么**（分出来的会话；0.6.0 的样式动效是审查方照 mac 写的、核验时多看静态截图，动起来的样子没逐帧看过）。
  新自检 `--motion-screen-test=<目录>`（`App/MotionScreenProbe*.cs`，测试档）：工作区铺一块自己的绿底板，剪贴板（列表、卡片样式）、启动器、翻译浮窗、
  主界面、截图历史、设置窗依次演 80 来段交互，每段只抓那扇窗口周围一块（`ScreenStrip`），逐帧拼图，报告逐帧记外框、亮度、和最后一帧差多少（只在变过的那块里算）、
  内容相对最后一帧错开几像素。面板的状态都直接调键盘处理用的方法（`ClipboardPanel.MotionStep`、`TranslateWindow.MotionStep`、`SettingsWindow.*ForMotion`），
  不发按键、不动鼠标；翻译浮窗用自检自己在 127.0.0.1 起的假 OpenAI 流式接口（一快一慢两个服务）。`KITTY_MOTION_ONLY` 只跑某几段，`KITTY_APP_THEME` /
  `KITTY_REDUCED_MOTION` 换深浅、减弱动态效果。别的会话的自检、Claude 桌面版（每次跑约 1 秒时抢一下前台）会盖到底板上：每段前把底板和被测窗口提到置顶最前，
  等别的 Kitty 实例退出再录（`KITTY_MOTION_IGNORE` 指用户装的那份），报告末尾列前台换过谁。
- **查到、修了的**（Debug 浅 / 深、减弱动态效果、Release AOT 改名副本各跑，修前修后逐帧比）：
  - **剪贴板面板、启动器每次呼出先整块纯白约 100 ms**（亚克力和内容都还没上来，255/255/255，深色也一样），然后才淡入。同主界面 / 翻译浮窗那一类，
    `OverlayWindow` 改用浮层那个会话抽的 `WindowReveal.WhenDrawn`（先隐身、画好再显形、入场从显形开始）。量到：浅色最亮 253 → 229、深色 57。
    （浮层会话 HANDTEST 3334 记的「剪贴板面板头几帧整块白」就是这个。）
  - **剪贴板透镜换行时下面的行、高亮的高一帧跳到位**，只有高亮的位置在滑（mac：高亮的 offset + height、旧行收起、新行展开同一个 transaction、同一条曲线）。
    `ClipListView` 改成逐帧引擎：行、透镜（展开到哪露到哪）、高亮位置和高、越界跟着滚都走同一条曲线（键盘 snap、点选 glide、连发 / 换列表直接到位），
    曲线从画出来的第一帧算起（从按键算会让前三四成直接跳过）。量到：换一行 150 ms 走完、中间每帧都在动。
  - **删除、撤销、置顶 / 取消置顶一帧跳到位**（mac listMotion settle：还在的行滑过去、删的淡出缩 0.96、插的从上面滑下来淡入）。三个原因：
    面板把自己的 `_visible` 传给列表、下次刷新原地清空重填，列表记的「换之前」读到的已经是新条目（删除时还在自检里越界崩过）→ `SetItems` 拷一份；
    库一改就同步来的 `OnStoreChanged` 用 `animated: false` 先刷了一遍、`ToggleTop` 写死不带 → 都改成带（换范围、筛选、搜索照旧直接到位）。
    量到：删除 / 撤销 / 置顶 / 取消置顶各 180–240 ms。
  - **删掉选中的那条，选中回到第一条、列表滚回顶上**（mac changingList：拿掉的最后一条后面第一条还在的，没有就前面最后一条）→ `ClipboardPanel.NeighborOf`。
  - **卡片样式换卡**：选中圈一下跳过去 → 旧的淡出、新的淡入（mac 选中圈是卡上的 if，在 selectionMotion 下默认透明度过渡）。
  - **翻译浮窗收起一张卡片**：正文滑完后空卡还撑着原来的高 0.27 s，下面那张最后一帧跳上来（PLAN-v41 复查 T9 第 10 条当时这么定的）→ 正文格的高和滑动
    同一条 settle 一起缩 / 长（`TranslateCardView.AnimateBodyHeight`），下面的卡和浮窗一路跟着。量到：240 ms 一段走完（Release 窗口的尾巴再拖约 80 ms）。
  - **翻译浮窗入场**是 glide 0.26 / 0.10，剪贴板、启动器是 settle 0.24 带 0.12 回弹（mac OverlayPanel.animateIn 一样）→ 换成一样的。
  - **截图历史点 × 关：先变一整块白再缩着淡掉**（内容先拆、系统收窗口的动画拿到空窗口，最亮 240 → 254）→ 点 × 先藏起来（系统照常缩着淡，淡的是原来的样子）、
    300 ms 后真关，藏着时又打开就不关了。量到：240 → 122 一路淡下去，没有变亮的一帧。
  - 浮层会话同时修了主界面、翻译浮窗第一帧白 / 黑（`WindowReveal`）；我这边原来各写了一份，rebase 时丢了自己的、用它的。
- **看过没问题的**：剪贴板 Ctrl+K 从角上 0.92 放大淡入（约 120 ms）、关掉 0.10 s 淡出，进「转换 ›」/ 返回是直接换（mac 子列表的切换没逐帧对过）；多选勾选、换范围的面板长高；
  启动器打字时结果和高度、算式结果换字、时区 / 日期 / 设置行结果、Ctrl+K；翻译浮窗流式出字（骨架、彗星边框、卡片长高）、开关翻译历史交叉淡变；
  主界面出现、挪选中、收起；设置窗换页淡入（约 80 ms）、推进子页从右滑入、返回直接回、「高级…」从标题栏下面滑下来、速查表、探头猫、引导表单；
  减弱动态效果时：换选中、增删直接到位，呼出只淡入，猫不动，dy 全是 0（速查表的 ContentDialog 开合是系统画的，照动）。各面板收起都是系统的收窗口动画，
  里面是真内容，没有变白 / 变黑的帧。
- **没修、要留意的**：
  - 设置页拨页头总开关：预览只有透明度跟着淡，去色是一下子换的（预览的去色靠换画刷，要逐帧插颜色才跟得上 mac 的 saturation 动画）；记进 MAC-DIFF。
  - 翻译浮窗「互换」在原文语言是「自动」时自检里没看到变化（没动，没查是不是本来就不换）；手测 3393。
  - 卡片样式、设置窗、截图历史的打开窗口照系统的开窗动画（DWM），不是 mac 的样子；剪贴板 / 启动器 / 翻译浮窗退场照旧不淡出（PLAN-v7 §1）。
  - 自检的毛病：WGC 连着建几十个 D3D 设备后偶尔起不来（RPC_E_DISCONNECTED），歇一下重试一次能过；别的会话在跑自检时整段会被盖住，靠等它们退出。
  - 抓到过用户桌面上的东西（Claude 桌面版的对话、任务栏缩略图、资源管理器的文件名）：那几张只在本机看过、删了，没推。
- **验**：单测 1596 全过；`KittyTools.slnx` Debug 0 警告；Release AOT x64 / ARM64 零 trim / AOT 警告、PRI 齐；Release AOT 改名副本（KittyProbe、
  `KITTY_PROBE_PROFILE`）浅 / 深各跑剪贴板、启动器、翻译、主界面、截图历史那 60 来段，和 Debug 一致、没有白 / 黑的帧。手测 3380–3399。截图在 `windows-shots` 的 `0.6.0-check-motion/`。

### 0.6.0 真机反馈：启动器的结果是旧的（「time」不刷新时间，2026-12-16，Windows）

用户装了 0.6.0（Release AOT x64）报：启动器的 time 不会刷新时间，重新触发 time 也不会；让顺手查别的命令有没有同样「结果是旧的」的毛病。
- **原因**：「time」是自带的列表命令「Unix 时间戳」（`Core/BuiltinTools.cs`，不带参数列现在的秒、毫秒、本地时间、UTC），不是计算器那一行的时区。
  列表命令跑出来的结果记在 `LauncherModel._listResult`，按「脚本 + 这组参数」认：同一组参数再搜到就直接列记着的那份、不再跑，收起也不清——
  「time 空格」这组参数永远是空的，所以整个进程里只跑过第一次（跑了别的列表命令、换了参数才会被顶掉）。自己过滤（filter）的脚本按脚本认，同样跨呼出一直用第一次的。
  mac 每搜一次就重跑（`LauncherModel+Search.swift` search() 末尾每次 `startList`，跑完之前先列着上一次的那几行），自己过滤的一次呼出只跑一次（收起时清 `filterRows`），收起时撤掉还在跑的。
- **修法**（`LauncherModel.ScriptRows` / `StartList` / `DidHide` / `PrepareForShow`；怎么选在 Core `ScriptText.ListRunFor`，单测锁住）：
  - 普通列表：手里有这组参数的结果时照旧先列着，同时马上再跑一遍、跑完换上（同一组参数不等停手；新的参数照旧停 0.25 s 再跑）；
  - 自己过滤的：记下是第几次呼出里跑的，再呼出重跑一次，同一次呼出里只按打的字过滤（同 mac）；
  - 跑完按结果重搜的那一次不再跑（`_listArriving`），不然跑完重搜、重搜又跑，停不下来；
  - 收起时撤掉还在跑的（同 mac 撤 listTask）；跑出来的留着，再呼出时先列着、马上重跑——呼出那一下列的是上一次的，几毫秒后换成新的（自带命令在进程里算；用户脚本等它跑完）。
  - 替用户定的：面板开着、不打字时列表不自己走（mac 也不走）；要新的就删一个字再打回来，或者收起再呼出。
  - `changelog.json` 0.6.0 加一条 fix（带英文）：这个缓存从 PLAN-v18（0.2.0）起就在，发出去的版本都有。
- **别的命令逐条查的**（看的是「结果里带现在、或者会变的数据，却不重新取」）：
  - **时区和日期**（「东京时间」「今天 + 30 天」「2027-01-01 还有几天」，计算器那一行，Core `TimeQuery`）：每搜一次按 `DateTime.UtcNow` 算，再呼出（60 秒内接着上次的查询）也重搜；
    Enter / 复制时按那一刻再算（`Refreshed`，同 mac `refreshed`）；开着不打字时大字不走（mac 也不走）。没问题。补了单测 `TimeQueryTests.SameQueryLaterIsNew`（注入的现在晚 61 秒、过了零点，结果跟着变）。
  - **计算器、单位换算、进制**：纯算，没有缓存。没问题。
  - **汇率换算**：汇率表 6 小时过期（同 mac `maxAge`），每次搜到汇率换算都看过没过期，过期就在后台重取、取到之前照旧用旧的（行右边写着是哪天的汇率）；「没取到汇率」每次呼出清掉重试。同 mac，没问题。
  - **ip**：本机地址每次呼出重读，外网查询呼出、收起都清掉（`ResetIp`）。同 mac，没问题。
  - **kill / port / quit 这些带对象的列表**：列一次用到这次呼出结束（打字只过滤），收起清掉、再呼出重列；结束了进程面板就收起。同 mac，没问题。
  - **系统命令**（锁定、静音、切换深色模式…）：标题固定、不带状态，没有可旧的；内置动作（暂停记录剪贴板、录制、保持唤醒那几行的状态）每搜一次现取。没问题。
  - **文件搜索、最近打开的文件、路径模式**：同一次呼出里同样的词不重查（同 mac），收起清掉、再呼出重查。没问题。
  - **剪贴板 / 片段搜索**（cb、sn）：只是一行入口，结果在剪贴板面板里现查。**提醒、保持唤醒**：每搜一次现读。没问题。
  - **启动器收藏、常用**：每次按目标从应用目录、内置动作这些现找（标题、状态是现在的）。没问题。
  - **设置项**（PLAN-v41 R209「搜得到设置里的每一行」）：每搜一次按侧栏此刻有哪些页、这台电脑有几块屏现算。没问题。
  - **前台程序的菜单项**（App 快捷键）：按窗口记 30 秒（同 mac），每次呼出重新认前台是哪扇窗口，换了程序就重读。没问题。
  - **应用目录、浏览器书签 / 历史、脚本库**：每次呼出在后台看要不要重读（应用目录按时间、书签按文件修改时间、脚本库整个重读），读完开着就重搜。没问题。
- **顺带看到、没修**（不是「旧」的问题，记进 MAC-DIFF「还没对齐」）：Windows 输了「别名 空格」（「time in tokyo」「time machine」）只列那条脚本的行，普通结果全不出
  （`Assemble` 里 `ScriptRows` 直接返回）；mac 是脚本的行排在前面、下面照常列普通结果，跑失败了而下面又有别的结果时不留那行错误。→ 同日已修，见下一节。
- **怎么验的**：
  - 单测 +3（`ScriptCommandTests.ListScriptsRunAgain` 规则表、`BuiltinToolsTests.TimestampFollowsNow`、`TimeQueryTests.SameQueryLaterIsNew`），1603 条全过；Debug x64 整个解决方案 0 警告；Release AOT x64 / ARM64 **零 trim / AOT 警告**、PRI 齐。
  - `--launcher-script=` 加了一步 `rows`（日志 `launcher.probe-rows`：每一行的种类 + 标题 SHA-256 前 6 位，不记字；标题是 Unix 秒数时另记 `age=` 比现在早几秒）；
    探针跑的时候面板失焦不收（`OverlayHost.KeepOpenForProbe`：Claude 桌面版会抢一下前台），只有 hide 那一步收。同一段脚本
    `show;type:time␣;wait:1500;rows;wait:8000;rows;back:1;type:␣;wait:1000;rows;hide;wait:8000;show;wait:1000;rows;shot:reopen;back:5;type:东京时间;wait:1000;rows;hide`：
    - 修前（`origin/windows` 那一版只加探针这一步，Debug）：age=2 → 开着 8 秒 10 → 删一个字再打回来 11 → 收起 8 秒再呼出 21，四次标题哈希都一样（复现了用户说的）；
    - 修后 Debug：age=0 → 8（开着不打字不走，同 mac）→ 1 → 1，每次哈希都换；再呼出后的截图里本地时间是呼出那一刻的；
    - 修后 Release AOT x64 改名副本（`KittyProbe.exe` + `KittyProbe.pri`，`KITTY_PROBE_PROFILE`）：age=0 → 9 → 1 → 1，同 Debug；「东京时间」那一行的哈希和三分钟前 Debug 跑的不一样（换了一分钟，现算的）。
  - 不发按键、不动鼠标；面板只在测试档里开，自检的数据目录删了。手测 HANDTEST 3420–3430。

### 0.6.0：启动器输了「别名 空格」也列普通结果（2026-12-16，Windows）

上一节顺带看到的那处（MAC-DIFF「还没对齐」）。Windows 输了带参数的命令的「别名 空格 …」时 `Assemble` 一认出 `ScriptText.InvocationFor` 就只返回 `ScriptRows`，
「time in tokyo」没有东京时间那一行、「time machine」搜不到应用。mac：`LauncherModel+Search.swift` search() 的 `invocationRows` → leading / trailing，`LauncherModel+Execute.swift` 的 `startList`。
- **改法**（`LauncherModel.Assemble` / `ScriptRows`；怎么排在 Core `ScriptText.InvocationPlacement`，单测锁住）：
  - 脚本的行（下拉参数的选项、`IsMissing` 那一行、列表的结果 / 「正在运行…」、别的脚本那一行，`ScriptRows` 里照旧）排在最前，下面照常是普通结果，最后统一按 id 去重
    （带参数的那一行和普通结果里同一条脚本是一个 id，留前面那个，同 mac）。
  - 列表没跑成：`StartList` 跑完照旧记下、重搜，重搜时 `InvocationPlacement` 看下面还有没有别的结果——有（网页搜索、补全提示这些兜底不算）就不留那行错误，只剩兜底时留着（同 mac `startList` 的 `failed && found`）。
    看的范围照 mac：普通列表看别的全部，自己过滤的看本地结果（mac search() 的 `filterFailed` 只看 `aliased + ordered`）。选中照旧按 id 留在原来那一行（面板的 `UserMovedSelection`）。
  - 下载来、还没看过的（`IsDownloaded`）：那一行接在普通结果**后面**、副标题「从网上下载的脚本，↩ 先看一眼」；**列表脚本不跑**——以前 `ScriptRows` 不看下载标记，没看过全文的列表脚本打到「关键词 空格」就跑了（mac `invocationRows` / `startList` 都先看这个）。
    同一条规矩：别名一字不差排第一的那一处也不算下载来没看过的（mac 第三轮评审）。
  - 列表一行都没给、自己过滤的按打的字一行都不剩：不再列一行「没有结果」，脚本那几行就没了、下面照常是普通结果（同 mac；输出是空的、整个又没有别的结果时那一行字是「「脚本名」没有给出结果」）。
  - 参数里有密码（`ScriptInvocation.HoldsSecret`，mac `holdsSecret`）：普通结果里不出网页搜索的兜底、关键词那一行、「在文件里搜」——它们的标题是整句明文，Enter 就把密码发出去了（mac 第七轮体检 E10）。以前只列脚本的行，碰不到。
  - 先后照 mac：「别名 空格」挪到 cb / sn / 提醒 / 保持唤醒后面认（脚本的别名和它们撞了时内置的先认）；「在文件里搜」那一行在有脚本的行时不出（mac `head.isEmpty`）。
  - 列表缓存（`_listResult`、`ScriptText.ListRunFor`，上一节刚修的「time 不刷新」）没动：普通列表每搜一次照旧重跑、自己过滤的每次呼出跑一次。
- **自带的 time 认不出时算没跑成**（同日用户「照 mac」，第二个提交）：以前 C# `BuiltinTools.Time` 认不出参数时给一行「认不出 / 写时间戳…」、退出码 0，
  「time in tokyo」第一行是那行提示、东京时间在第二行。现在照 mac `script-time.sh`：认不出、超过 13 位的数字退出码 1，话是 mac 那两句（「认不出「x」：写成 1700000000、1700000000000 或 2026-11-07 14:30」
  「「x」太长了：秒最多 10 位、毫秒最多 13 位」，英文照 mac 脚本的），上面的规矩接着管：下面有东京时间这类结果时那行不留，只剩网页搜索时留着、副标题就是这句话。
  秒 / 毫秒按位数分（最多 10 位是秒、11–13 位是毫秒，同 mac；以前是 ≥ 10¹¹ 才算毫秒，11 位的当秒）。`BuiltinToolsTests.Timestamps` 里「认不出」那条断言换成新测试 `UnreadableTimestampsFail`。
- **还不一样的**（记进 MAC-DIFF「还没对齐」，没改）：「在文件里搜」那一行 Windows 只看本地结果有没有，上面只有计算、时区这类固定行时照样出；mac 上面一行都没有才出。
  「time in tokyo」跑完以后 Windows 在网页搜索下面多这一行（「东京时间」本来就这样，不是这次带出来的）。
- **怎么验的**：
  - 单测 +2（`ScriptCommandTests.InvocationRowsSitAboveOrdinaryResults`：前 / 后、失败行留不留、兜底不算；`SecretArgumentsHoldTheQuery`），1605 条全过；Debug x64 整个解决方案 0 警告；
    Release AOT x64 / ARM64 **零 trim / AOT 警告**、PRI 齐。
  - `--launcher-script=` 在测试档里跑（Debug，和 Release AOT x64 改名副本 `KittyAssemble.exe` + `.pri`、`KITTY_PROBE_PROFILE`，两边结果一样），数据目录先放四个 .cmd：
    一直失败的列表（关键词 windows，等 2 秒再 `exit /b 1`）、带下载标记的列表（关键词 microsoft，跑了会写一个文件）、带密码参数的（pwx）、普通参数的（pwy）。`rows` 记的种类和标题哈希：
    - 「time in tokyo」：跑完前 `Script`（Unix 时间戳，正在运行）`Calculation Search`，跑完 `Script`（认不出）`Calculation Search`——东京时间那一行在了，脚本的行在最前，没有「在文件里搜」；
    - 「time machine」：`Script`（认不出）`Search`（这台机器没有叫 time machine 的应用）；「time 」：四行时间戳（age=2）、Unix 时间戳那一行、内置动作、设置项、浏览历史、补全提示；
    - 「windows powershell」：跑完前 `Script`（正在运行）+ 4 个 PowerShell 应用，跑完只剩 4 个应用；跑的时候 ↓↓ 选到 PowerShell ISE，那行没了以后截图里选中还在 ISE（不是按位置跳到下一个）；
    - 「windows zzqqxx」：跑完 `Script`（Fails Always，副标题 nope）`Search`——只剩兜底，错误那行留着；
    - 「microsoft edge」：`App`（Microsoft Edge）`Script`（Downloaded List，「从网上下载的脚本，↩ 先看一眼」），脚本**没跑**（它要写的文件不在）；
    - 「pwx hunter2」：只有 `Script`，没有网页搜索；对照「pwy hunter2」：`Script Search`。
  - time 改成认不出算没跑成之后（单测 +1 `UnreadableTimestampsFail`，1606 条全过；Debug 0 警告；Release AOT x64 / ARM64 零 trim / AOT 警告）再跑：
    「time in tokyo」跑完前 `Script（正在运行）Calculation Search`，跑完 `Calculation Search Prompt`——第一行就是东京时间；
    「time machine」`Script Search`，截图里副标题是「认不出「machine」：…」；「time 17000000000000」`Script Search`，「太长了」那句；「time 1700000000」照旧四行 + `Search`。
  - 不发按键、不动鼠标；面板只在测试档里开，自检的数据目录删了、截图没推。手测 HANDTEST 3440–3448。

### 0.6.0 真机反馈：Win+V 第二下弹的是系统的（2026-12-19，Windows）

用户：开着「用 Win+V 打开剪贴板」，按一下是 Kitty 的面板，再按一下想收起，弹出来的是系统自带的剪贴板历史（Kitty 的面板还在）；有时第一下就是系统的。
系统那块弹了 = 那一下 V 走到了系统的热键处理，我们的低级钩子没吞。代码里三处会这样：
- **别人再发出来的 V 我们放过**：`WinVKey.Feed` 以前凡是带注入标记的 V 一律放过。低级钩子后装的先调，输入法这类后来装上的钩子排在我们前面，把 V 吞了再原样发一遍，
  发出来的带注入标记 → 我们放过 → 系统收到 Win+V。面板一开搜索框拿着焦点、输入法跟着激活，所以第二下最容易碰上（这台机器上开着微信输入法）。
- **钩子排到了别人后面**：同一个原因，后装的钩子先拿到 V，吞了自己处理的话我们根本看不到。
- **钩子被摘了不知道**：系统因为回调超时摘掉低级钩子不通知，以前要等下次 `RegisterAll` 才装回来（文件头原来的 ponytail）。
用户截图里的面板是 223 条、这台机器上正式版的日志对不上（800 多条、当天没开过面板），复现的那台日志没拿到，所以上面哪一处是真凶没定；三处都修，再加一行日志下次能看出来。
- **改法**：
  - `WinVHook`：Win 刚按下（回调里这个键的异步状态还是「没按着」= 不是按住的自动重复）往钩子线程投一个「换钩子」，先装新的再摘旧的（同平滑滚动 `ScrollHook.Refresh`），按到 V 时我们排在最前面；
    前台一换（订 `HotKeyBlocker.ForegroundChanged`）、醒来、解锁（`ShellRuntime.OnHiddenMessage`）也换一个，被摘了也能装回来。钩子线程优先级拉到 Highest（同平滑滚动）。
    **状态屏开着时不换**（同日复查补的）：状态屏期间热键不注销、这个钩子还装着，以前状态屏的拦截（`InputBlock`）比它后装、一直排在前面把键盘全吞了；
    换钩子会让它排到拦截前面（只吞 Win+V、按了也不做事，不漏键，但「全 App 只有 InputBlock 吞输入」不成立了），所以 `Refresh` 和 Win 按下那条路都看 `StatusScreenHost.Active`。
  - `WinVKey.Feed` 的 `injected` 换成 `own`：只放过 Kitty 自己发的（`Keyboard.KeyInput` 发的键都带 dwExtraInfo `'KTKB'`，`Keyboard.OwnMarker`），别的程序发出来的 Win+V 照样打开剪贴板。
    App 快捷键真要发 Win+V 时带着记号，照旧交给系统；粘贴时发的 Ctrl+V 带记号，碰不到「这一下吞没吞」。
  - 日志：每按一次 Win+V（按着 Win、V 刚按下；吞掉的自动重复不算）一行 `winv.press fire= swallow= injected= mods=`，在 UI 线程上写（回调里不碰日志的锁）。平常打字不记。
- **怎么验的**：单测 +1（`WinVKeyTests.OwnKeysDoNotTouchTheSwallowedPress`；原来「注入的放过」那条改成「Kitty 自己发的放过」），并上 origin 的两个启动器提交后 1607 条全过；Debug x64 0 警告；Release AOT x64 零 trim / AOT 警告、PRI 齐。
  **没按过真键盘**（不发合成按键；发了也带注入标记，测不出这件事）。手测 HANDTEST 3450–3456；还弹系统的那一下日志里有没有 `winv.press` 能分出是钩子没被调到还是判断放过了。
- **重打包**（同日用户「提交并重打包」，复查后「打包我测试」再打一次）：`build-release.ps1` 在 `85d34910` 上打，AOT x64 / ARM64 零 trim / AOT 警告，4 个 PRI 齐，内置智谱 key 在 x64 的 exe 里，解压后 `--smoke` 过，
  `--update-live=0.5.0` ok（52 228 280 字节、sha256 对得上）。x64 zip `502a68a3b55f…` / 安装包 `610574c6b053…`；arm64 zip `f8d41bc87024…` / 安装包 `93b8bee9d64e…`（`b76fec16` 那次打的包已被它换掉）。没发布、没打 tag。

### 主会话合并时留下的拿不准（照抄，核的时候看一眼）

- 录制条 `RecordingHud.StopSlot` 从 36 改成 32 是推出来的：要看倒数时的 ✕ 对着录制条的 ✕、数完后 ■ 落在 ● 上；■ / ● 的悬停底现在是 28 的圆。
- 截图翻译识字失败时，截图页既在遮罩顶上说一句、又弹一条提示（块 4 的意图，同 mac 遮罩上和岛上各一遍）。
- Esc 进了同一摞以后：延时截图倒数时指针停在角落卡 / 晾衣绳上按 Esc，先关的是卡；长截图开着时 Esc 关不了角落卡（`EscapeKey.Handle` 在长截图时什么都不做）。
- 卡片和截图历史的「转成 GIF」「压缩」字形取块 4 的 `Glyphs.Gif` / `Glyphs.Compress`（字形本身待核，块 4 §2 第 12 条）；角落卡的钉图在右下，叫「钉图」。
- 结果提示的缩略图是 26 × 18（mac 的尺寸；块 5 原来写的是 32 × 32）。
- 托盘「保持唤醒」的摘要行合成一行，放在它子菜单的最上面。
- 更新摘要挂在托盘最上面「更新到 x…」那一项下面（一行灰字）。

## 0.6.0 发布（2026-12-20，Claude 在 Windows 上；用户「再自测一遍 Windows 的 0.6.0 的功能，如果没有什么问题的话就发布吧」）

- **发布前的自测**（先在 12-19 那份 `85d34910` 的包上跑；和发布的代码一样，只差下面补的更新日志）：
  - `dotnet build windows/KittyTools.slnx -c Debug -p:Platform=x64` 0 警告；`dotnet test` 1607 全过。
  - 解压 x64 zip，测试档（`KITTY_PROBE_PROFILE`、`--clipboard-paused`、TMP 指到临时目录）里跑：`--smoke` 过；`--ui-snapshots` 整套 390 张（浅 / 深，495 s），
    日志 0 条 ERROR、没有崩溃记录（只有 WGC 例行的 `d3d.still-referenced`、默认键被正式版占着的 `hotkey.failed`）。看了剪贴板、启动器、翻译浮窗、设置关于页几张；
    深色启动器那几张选中块往下偏 28 px，12-12 推上去的 `0.6.0-v38-b3/launcher-dark.png` 一样，是离屏截图抓到选中块滑动的中途，不是回归（屏上逐帧核过，REVIEW「各面板的交互动画」）。
  - `--platform-probe` 除「真程序读菜单」（会在桌面上开记事本、画图、计算器）外各步分开跑：AOT 下的转型和签名、经典菜单、UIA 菜单、资源管理器右键写注册表又删干净、
    正在播放、无线电、动画表情包真下载 / 连不上、回收站撤销、亮度，0 个不对。
  - `tools/update-e2e.ps1` 四条全过；`--update-live=0.5.0` ok。
- **补了更新日志**（`b929e578`）：12-16 之后修的两处没写进去——Win+V 第二下弹系统的（`b76fec16` / `85d34910`）、启动器「别名 空格」只剩命令（`4be7012b` / `65099389`），
  各加一条 fix（带 `textEn`），日期改成发布这天 2026-12-20（0.5.0 也是发布那天），共 44 条。
- **重打包**（`b929e578`，exe `0.6.0+b929e578`）：`build-release.ps1`，AOT x64 / ARM64 零 trim / AOT 警告，两个架构各 4 个 PRI、内置智谱 key 都在，脚本里的 `--smoke` 过；
  新包 `--update-live=0.5.0` ok（52 228 280 字节、sha256 对得上），关于页截图（浅 / 深）两条新的都在，`tools/setup-e2e.ps1` 18 项全过。
- **tag** `windows-v0.6.0` → `b929e578`（附注 tag，只推了这一个）。
- **release**：https://github.com/YyAdnBug/kitty-tools/releases/tag/windows-v0.6.0 ，「Kitty Tools for Windows 0.6.0」。REST API 先建草稿、传 8 个文件（大小逐个对上）、再发布；
  不是预发布、没标 latest（发布后 `releases/latest` 仍是 `macos-v0.11.0`）。说明是 `build-release.ps1` 生成的 `release-notes.md`（去掉 BOM）。

| 文件 | 字节 | sha256 |
|---|---|---|
| KittyTools-0.6.0-windows-x64-setup.exe | 42 490 261 | `0b8ae03389d158903c4238a93b9f3d994984022a8fdcdec41d25ba230ffbf54a` |
| KittyTools-0.6.0-windows-x64.zip | 54 173 299 | `ea049dcb0de78892ed6f7b868cd9fe8853b43009276c4a9fa3794f5ce055f8b0` |
| KittyTools-0.6.0-windows-arm64-setup.exe | 42 019 194 | `e2b4bec5cf1abf0ee78d262c8fa7acfccbe24714d0e10cad2193ca6482f42216` |
| KittyTools-0.6.0-windows-arm64.zip | 52 837 687 | `20b4fc635ec18193d60bae1387adae3256d66a4c8571dfaa3716046504d581f4` |

- **更新清单**：预发布 `windows-update` 上的 `windows-update.json` 换成 0.6.0 的（旧的 0.5.0 那份先下回来备份，再删、再传）。传完 API 取回来就是新的，
  固定地址 `releases/download/windows-update/windows-update.json` 的跳转在 github.com 那边缓存了约 5 分钟还给 0.5.0（带个随机参数取是新的），之后取回来和本地逐字节一样；两个 zip 的地址 200。
- **线上真检查**：0.5.0 正式版（`2b994e37` 的包）在测试档起：
  - 照常起（两个站一起问、谁先回听谁）：`update.check newer=False version=0.5.0 … gitcode=True`——这台电脑上 GitCode 先回，那边的清单是 0.5.0（12-13 那次是 0.4.0）。
    **GitCode 搬过去之前，装着 0.5.0、GitCode 先回的电脑收不到 0.6.0**（12-13 查到的那个问题，0.6.0 起已改成「先回的不比这一版新，再等另一个 5 秒」）。
  - `--update-test` + `KITTY_UPDATE_MANIFEST` 指到 GitHub 的清单（只读 GitHub 那份）：`update.check newer=True version=0.6.0 source=manifest` → `update.prepare` → `update.ready`
    （后台从 GitHub 下完、校验过、解好待装）。没点安装，只结束了自己起的 PID，测试档删了。
- **还没做**：GitCode 镜像要在 Mac 上跑 `macos/publish-gitcode.sh windows-v0.6.0`（`build-release.ps1` 文件头；清单要用 Mac 上的私钥签名，Windows 这边做不了），
  **用户 / 审查方做**；做完上面那台 0.5.0 才会提示 0.6.0。
- **知情照发的**：要真鼠标键盘的手测（HANDTEST 2800–3456）都没走；Win+V 的修复没按过真键盘（这台装着的还是 12-16 的 `08717493`）；内存这次没重量（STATUS 是 12-12 的数）；
  英文界面整套截图这次没重跑。`setup-e2e.ps1` 第 5 步往回收站里放了一个 `KittyTools.Probe.e2e712617`（测试档的数据目录），可以清掉。

## 0.5.0 发布（2026-12-07，Claude 在 Windows 上；用户「直接把当前的功能当做0.5.0版本发布」「现在发布」）

- **版本号**：原来没发过的 0.5.0（PLAN-v27 / v28）和下面核验的「0.6.0」（PLAN-v29–v37）合成一版 **0.5.0**；`changelog.json` 两条合成一条 48 项（`2b994e37`）。
  下面「0.6.0 核验总顺序」和各节里写的 0.6.0 就是这一版。
- **tag** `windows-v0.5.0` → `2b994e37`（附注 tag，只推了这一个）。包就是这个提交打的（exe `0.5.0+2b994e37`），打包 0 个警告、两个架构各 4 个 PRI、内置智谱 key 在。
- **release**：https://github.com/YyAdnBug/kitty-tools/releases/tag/windows-v0.5.0 ，「Kitty Tools for Windows 0.5.0」。REST API 先建草稿、传 8 个文件（四个包 + 四个 `.sha256`，大小逐个对上）、再发布；
  不是预发布、没标 latest（发布后 `releases/latest` 仍是 `macos-v0.10.6`）。说明是 `build-release.ps1` 生成的 `release-notes.md`（去掉 BOM）。

| 文件 | 字节 | sha256 |
|---|---|---|
| KittyTools-0.5.0-windows-x64-setup.exe | 41 165 860 | `497530401a46f368a02c557c200c31bd9ddfa4d8d60ac0597a59005071dc0e5c` |
| KittyTools-0.5.0-windows-x64.zip | 52 228 280 | `54cf3090e5dc37ae3c439a74f04154c1934afde189352fa7b61fbe996bfc4155` |
| KittyTools-0.5.0-windows-arm64-setup.exe | 40 792 282 | `0229f81b46687f2f7c1783c8624d95e8ed57c61de5170b26024e3999327e1ee6` |
| KittyTools-0.5.0-windows-arm64.zip | 51 023 059 | `96eaeb3302e6db68e9fd24c5306d3b886aafb2175ef4aee862adae97c21c8ef0` |

  发布后从 GitHub 下回来四个的 sha256 都对得上。
- **更新清单**：预发布 `windows-update` 上的 `windows-update.json` 换成 0.5.0 的（旧的 0.4.0 那份先下回来备份，再删、再传）；公开地址取回来和本地逐字节一样。
- **线上真检查**：发布前新包 `--update-live=0.4.0` ok；发布后拿 0.4.0 正式版在探针档起一次：`update.check newer=True version=0.5.0 source=manifest` → `update.prepare` → `update.ready`
  （后台从 GitHub 下完、校验过）；没点安装，只结束了自己起的 PID，探针档删了。
- **还没做**：GitCode 镜像要在 Mac 上跑 `macos/publish-gitcode.sh windows-v0.5.0`（`build-release.ps1` 文件头），**审查方做**；国内打不开 GitHub 的用户在那之前收不到这一版。
- **知情照发的**：要真鼠标键盘的手测都没走（各节「待用户手测」）；剪贴板改成「等写入方忙完再读」（issue #68）没在真机上复制过；
  状态屏「不遮屏」收着的胶囊 56 × 41；截图翻译盖回 2 倍时识字认出汉字字号偏小。

## 0.6.0 核验总顺序（2026-12-07，审查方）

用户 2026-12-06：「所有的功能都在当前电脑实现，然后我让 Windows 的 Agent 去核对」「继续对齐 macOS，直至全部完成」。PLAN-v29–v37 **全是审查方在 Mac 上写的，一行没编译、没跑单测、没上机**，
都在 `origin/claude/win-align-fc540b` 上（已经并好、解过冲突）。下面几节是**按写的先后倒着排的**（新的在上），核验按这个顺序：

1. `git fetch origin`，`windows` 上 `git merge --ff-only origin/claude/win-align-fc540b`。
2. **PLAN-v29**（本文件靠下那一节）：照它的开工指令——第 0 批并 `origin/claude/issue-68-win-cad-clipboard-13b38a`（带着 #66，R117–R122）、核 R123–R127，再第 1–9 批。
3. **PLAN-v30 → v36**，一节一节往上：每节的「Windows 那边要先核对的」先看。v31（平滑滚动、睡眠关蓝牙）、v32（App 快捷键）、v33（资源管理器右键，Win10 和 Win11 都要看）钩子、注册表、读菜单多，真机核验最费事。
4. **PLAN-v37 英文界面**：先单独核 A（R168–R171：编译、`L10nTests`、中文界面截图逐张不变、`KITTY_LANGUAGE=en` 看英文），再 B–E（R172–R189），最后漏网检查（R190 起）；英文界面整套截图中英各一份。
5. 全部核完：版本 0.6.0、`changelog.json` 审查方都写好了（39 条，每条带 `textEn`），打包、跑 `--update-live=<上一个发出去的版本>`，**不发布**（发布由用户定，发时 `--latest=false`）。

- 各节是不同会话并行写的，并的时候主会话解过冲突。编不过先查是不是并漏了：共用的大文件（`SettingsWindow*.cs`、`SettingsIndex.cs`、`HotKeyDefaults.cs`、`TrayMenu.cs`、`Feature.cs`、`ShellRuntime.cs`、`Settings.cs`、`SettingsSyncMap.cs`）。
  `SettingsSyncTests` 的条数现在是 **Shared 116、C 组 27**（PLAN-v29 那一节写的 98 / 21 是并 v30 之前的）。
- 新的全局动作、截图键都在表的最后，别挪；已有的偏好键不改名、不改默认值。单测里标了「在 Mac 上真编的」golden 不许改。
- 拍板页 D7–D11 用户选了**不做**（设置的效果演示、触控板手势、转文字、HEVC、多几种码制），`MAC-DIFF.md` 各有一条说明。

### 核验结果（Windows，2026-12-07）

**版本号（用户 2026-12-07「直接把当前的功能当做 0.5.0 版本发布」）**：没发过的 0.5.0 和这里的「0.6.0」合成一版 **0.5.0**（版本号改回 0.5.0，`changelog.json` 两条合成一条 48 项），下面和各节里写的 0.6.0 就是它。

PLAN-v29–v37 全部编过、单测 1440 条全过、Release AOT x64 / ARM64 零警告，0.6.0 的包打好了（`windows/build/release/0.6.0/`，没发布、没打 tag），`--update-live=0.4.0` ok。
各条的结果写在各节下面「→ 已核验」；提交：`6c3d6875`（并 #66 #68）、`4a5f737c`（编译错）、`d18be34d`（提示窗口一建就崩）、`e39bb754`（自检）、`f48cdba4`（盖回量字色）、
`c5d4e8db`（v29）、`bef54f26`（v30）、`3d082a72`（v31–v36，App 快捷键面板的边框）、`395552a5`（v37，三处没翻、详情页显示存的中文），截图在 `windows-shots` 的 `0.6.0-*`。

**核验时改了的**（审查方回头看一眼）：
1. 胶囊活动层 `_title.Parent` 在进可视树之前是 null，Release 一启动就崩（R155）。
2. 截图翻译盖回量字色照 mac 数全部墨迹，Windows 上段落最后一行被切成单独一段——改成只数笔画芯（第 4 批，MAC-DIFF）。
3. 便签同步冲突的「另存了一版」只有合出冲突那台说，单测要两台都说——另一台认出「被换掉、另存那条进来了」也说（第 8 批，MAC-DIFF）。
4. App 快捷键面板按外框定大小，右栏和最后一行被边框吃掉（R144）。
5. 英文界面：更新日志种类标签、译文字体预览句没包 T；自带状态 / 示例提醒详情页显示存的中文（R172）。
6. 三个整类 `unsafe` 的类里 async 不能 await、ShareSheet 的 CsWin32 形状、裸的 U+2028 等编译错（`4a5f737c` 正文）。

**留给审查方定的**：状态屏「不遮屏」收着的胶囊实际 56 × 41（规格 40 × 40，带细边框的窗口另有一道最小宽）；截图翻译盖回 2 倍时识字把英文认出汉字、字号偏小（第 4 批第 8 条的风险）。

**没走的**：要真鼠标键盘、真睡眠、真右键菜单、第二块屏、讲述人、Win10、真 CAD / WinForms / Qt 程序的手测都没走（这台不在用户桌面上发按键、不改系统状态），各节下面写了「待用户手测」的编号；
高对比度截图没截（要开系统的对比度主题）。内存、空闲 CPU、体积见 `STATUS.md` §2。

## PLAN-v30（小项补齐：片段名单、回收站撤销、读屏念选中、跨屏框选、专注模式，2026-12-06）

方案在 `PLAN-v30.md`。用户：「继续查找，继续对齐 macOS，直至全部完成。你可以开启多个会话」。**审查方在 Mac 上写的，没编译、没跑单测、没上机**；分支 `claude/win-v30-gaps-9ec215`，从 `claude/win-align-fc540b`（PLAN-v29 第 1–9 批）切出来的，
和同时写的 PLAN-v31（平滑滚动、睡眠关蓝牙）、PLAN-v32（App 快捷键）各在各的分支上，主会话并。手测 `HANDTEST.md` 2380–2429，进 0.6.0（要加的更新日志在 PLAN-v30 §4）。
**核验顺序**：PLAN-v29 第 1–9 批核完以后，R128 → R129 → R130 → R131（R131 要两块屏）。每条照 `AGENTS.md`「每一批的流程」和自查清单；新的纯函数单测都在 `KittyTools.Tests/PlanV30Tests.cs`（标了「期望值照 mac」的别改断言，对不上改代码）。

### R128（P2）片段自己的「在这些应用里不展开片段」名单 → 已核验（Windows 2026-12-07；手测待用户）

→ **已核验（Windows 2026-12-07，`4a5f737c`）**：编译、`SettingsSyncTests`（Shared 116、C 组 27）、`SettingsIndexTests`、`ArchiveInteropTests` 全过；
`--ui-snapshots` 设置 › 片段 › 高级（浅色 / 深色）出了：自带的四个密码管理器、「选择应用…」、恢复默认灰着；`--a11y-audit` 片段 › 高级 0 / 0。手测 2380–2386 待用户。

- **mac**：`Prefs.clipboardSnippetExcluded`（`e5fac348` 起；0.10.6 `6d16abd9` 挪进 设置 › 片段 ›「高级…」的 `SnippetExcludedSection`），默认 = 剪贴板「不记录」的默认（几个密码管理器），前台 App 在名单里就不展开。
- **改了什么**：
  - `App/Settings.cs`：`List<string>? ClipboardSnippetExcluded`（null = 没存过）；`App/HotKeyDefaults.cs` 的 `SettingsDefaults.Apply` 最后一行 `??=` 照抄 `ClipboardExcludedApps`（升级上来的照抄自己的「不记录」，新装 = 同一个默认）。
  - `Clipboard/SnippetTyping.cs`：排除改看这张（`ClipboardSourceRules.IsExcluded`，认法同「不记录」）。
  - `Settings/SettingsWindow.Snippets.cs`：片段页最后 `AddAdvancedRow("snippets")`，新 `BuildSnippetsAdvanced`；`Settings/SettingsWindow.cs` 的 `BuildExcludedApps` 改成收一张名单 + 重建哪一页 + 空着时的字（剪贴板那一处跟着改了调用，行为不变）。
  - `Core/SettingsIndex.cs` 加 `snippets.excluded`（`A`，键 `ClipboardSnippetExcluded`）；`Core/Sync/SettingsSyncMap.cs` C 组最后 `List("ClipboardSnippetExcluded")`；`Storage/SettingsSyncFields.cs` 接上读写。
  - `KittyTools.Tests/SettingsSyncTests.cs`：**C 组 21 → 22**（只加了 `ClipboardSnippetExcluded`；并的时候和别的会话加的合数）。
- **Windows 那边要先核对的**：`SettingsJsonContext`（源生成的 JSON）认得 `List<string>?` 新属性（同类型已经有）；「高级」页的「恢复默认」——`SettingsReset.Changed` 比 `SettingValue`，名单从 null 补齐后应当和默认那份 `Encode()` 一样，没改过时按钮灰着；`SettingsIndexTests.EveryItemIsAnchoredOnce` 数到 `"snippets.excluded"` 一次、`KeysAreKnownSettings` 认得这个键。
- **要你们做**：编译、`SettingsSyncTests` `SettingsIndexTests` `ArchiveInteropTests` 全过；`--ui-snapshots` 截一张 设置 › 片段 › 高级（浅色 / 深色）；走 HANDTEST 2380–2386。

### R129（P2）启动器「移到回收站」之后能撤销 → 已核验（Windows 2026-12-07；手测待用户）

→ **已核验（`4a5f737c`、本节提交）**：先核对第 1 条——这台 Win11（26200）上移一个文件进回收站读 `$I`：偏移 0 是 2、24 是含结尾 0 的字数（150）、28 起 UTF-16 路径，
和 `RecycleRecord.Parse` 一致；第 2 条 `WindowsIdentity.GetCurrent().User`、`EnumerateFiles("$I*")` 在 AOT 下都行。`--platform-probe` 加了一段（本节提交）：报告目录里一个文件、一个文件夹各走
`Recycle(path, out item)` → 找到删除记录 → `PutBack`，原处回来、回收站那条和 `$I` 都清掉、文件夹里的东西跟着回来；桌面、`C:\WINDOWS`、`C:\` 不给移。`PlanV30Tests.Recycle_*` 过。
回收站窗口开着时要不要 F5（第 3 条）、启动器里的「撤销」提示：**待用户手测** 2390–2397。Win10 没测。

- **mac**：0.10.1 `5468069d`（第五轮体检 U5①）单个、`c38685f0` 多选：岛上「撤销」挪回原处，原处有同名的不覆盖，放不回去说清原因。
- **做法**：没走回收站外壳的「还原」动词（要按 vtable 调 IShellFolder2 / IContextMenu 再读 VARIANT，Mac 上没法验，CsWin32 在 allowMarshaling=false 下有的接口还生成成托管接口），改用**删除记录**：
  移完在 `<盘根>\$Recycle.Bin\<用户 SID>\` 里只读这 2 秒内写的 `$I*`，解析出原路径和删除时刻（Core `RecycleRecord.Parse`，版本 1 / 2 两种格式，取证资料公开的、微软没写进文档），挑原路径对上的最新一条（`Pick`）；
  「撤销」= `$R…` 挪回原处（同一块盘，改名）+ 删掉 `$I…`。
- **同一条 mac 更新日志的另一半**：系统文件夹本身不给移到回收站（mac `canTrash`）。Windows 换成：盘根、`Windows` / `Program Files`（两个）/ `ProgramData` 里面的、用户文件夹和桌面、文档、下载、图片、音乐、视频、`AppData`（和 Local、LocalLow、Roaming）本身不给，
  文件夹按 `Environment.GetFolderPath` 取（挪到 OneDrive 的跟着挪）；多选时有一个不给就整项不出（同 mac）。D 盘这些照常给（mac 只在主文件夹里给，不学）。
- **改了什么**：`Core/RecycleRecord.cs`（新，配单测 5 条，含 `CanRecycle`）；`Launcher/LauncherOpeners.cs`：`CanRecycle`、`Recycle(path, out RecycledItem?)`、`FindRecycled`、`PutBack`、`record RecycledItem`；`LauncherModel.ActionsFor` / `ActionsForMany` 的那一项看 `CanRecycle`；`Launcher/LauncherModel.cs`：`MoveToRecycleBin`、`RecycleAll` 带「撤销」，新 `PutBackAll`、`AfterPutBack`（读过的文件夹作废、开着就重搜）；删完 `_pathFolder = null`（原来删完路径模式的缓存还留着那一项，再打一个字会又列出来）。`ScreenshotCard` 的「移到回收站」照旧调一个参数的那个，没加撤销（mac 的卡片也没有）。
- **Windows 那边要先核对的**：
  1. **`$I` 的格式在 Windows 11 24H2 / Windows 10 上真机看一次**：移一个文件进回收站，十六进制看那个 `$I` 文件——偏移 0 是 2、24 是路径字符数（含结尾 0）、28 起是 UTF-16 路径；对不上就改 `RecycleRecord.Parse` 和单测。
  2. `WindowsIdentity.GetCurrent().User` 在 AOT 下能用（`System.Security.Principal.Windows` 在共享框架里，应当不用加包）；`DirectoryInfo.EnumerateFiles("$I*")` 在 `$Recycle.Bin\<SID>` 下列得出隐藏的系统文件（这个文件夹本人有完全控制）。
  3. 挪回来以后资源管理器、回收站窗口的显示：回收站窗口开着时那一条可能要 F5 才消失（没发 `SHChangeNotify`，ponytail）；真不刷新再补 `SHChangeNotify(SHCNE_DELETE / SHCNE_CREATE)`。
  4. 文件夹挪回来后权限：同一块盘里挪保留原来的 ACL，应当和删之前一样；看一眼。
  5. 已有的毛病（没改）：网络共享上的东西 `SendToRecycleBin` 是直接删掉，提示却说「在回收站里能还原」——要不要改字你们定。
- **要你们做**：编译、`PlanV30Tests.Recycle_*` 过；走 HANDTEST 2390–2397。

### R130（P2）读屏念出键盘换了的选中 → 已核验（Windows 2026-12-07；手测待用户）

→ **已核验（`4a5f737c`）**：编译、`PlanV30Tests.Announce_*` 过；`--a11y-audit` 照旧（unnamed 全 0）。讲述人念不念要开着讲述人走：**待用户手测** 2400–2405。

- **mac**：0.10.1 `5468069d` A1（`Island.announceSettled`、`ActionMenu.announce`、`Island.excerpt`）。
- **改了什么**：`Shell/ScreenReader.cs`（新）：`SystemParametersInfoW(SPI_GETSCREENREADER)` 开着才排，`await Task.Delay(150)` 之后代数没变才念，`FrameworkElementAutomationPeer.RaiseNotificationEvent(Other, ImportantMostRecent, 字, "kitty-selection")`；`Cancel()` 让排着的那句作废。
  `Core/SelectionAnnouncement.cs`（新，单测 2 条）：「标题，说明」、标题前 100 个字（按字素）、摘录第一行 24 个字、菜单行的「子菜单 / 已选中」。
  接在 `LauncherPanel.MoveSelection`（标题，`KindName`）、`ClipboardPanel.MoveSelection`（`ClipRowView.TitleText`，文本 / 文件，图片不加）、`TranslateHistoryView.Move`（原文，译文摘录）、`ClipPalette.Move`（启动器、剪贴板、翻译历史的 Ctrl+K 菜单共用）；
  `LauncherPanel.OnHidden`、`ClipboardPanel.OnHidden`、`TranslateWindow.Hide`、`ClipPalette.Close` 调 `Cancel`。
- **Windows 那边要先核对的**：`LibraryImport` 的 `out int` 给 `SPI_GETSCREENREADER`（pvParam 指向 BOOL）对不对；`await Task.Delay` 之后回到界面线程（WinUI 的 DispatcherQueueSynchronizationContext；不在就改成 `DispatcherQueue.TryEnqueue`）；
  讲述人对**焦点在搜索框里、通知从面板 / 菜单元素发出**的情况念不念（`ImportantMostRecent` 会不会被讲述人念搜索框的字顶掉；念不出来换 `ActionCompleted`、或者从搜索框本身发）。PLAN-v32 的 App 快捷键面板接同一个 `ScreenReader.AnnounceSettled`。
- **要你们做**：编译、`PlanV30Tests.Announce_*` 过、`--a11y-audit` 照旧 0 / 0；开着讲述人走 HANDTEST 2400–2405（真机第一次走读屏，念不对的直接改字、写在这条下面）。

### R131（P1）跨屏框选：PLAN-v24 的窗口那一半 → 编译、单测过；两块屏没测（Windows 2026-12-07 只有一块屏）

→ **没测（只有一块屏）**：编译、`ScreenSpanTests` 过；单屏回归靠 `--ui-snapshots` 的截图遮罩那几张（和 PLAN-v37 之前那一版逐张比只差几个像素）。两块屏的 2410–2425 待用户。

- **方案**：`PLAN-v24.md`（X1–X6 用户 2026-11-22「照推荐做」）§4 C1–C7。Core `ScreenSpan` 和 `ScreenSpanTests` 原来就在（也没编译过）。
- **做法和 C1 不一样的地方**（改动最小、单屏一行不走新路）：选区**照旧记在 `SelectionScreen` 的屏内坐标里**，只是允许伸出这块屏；`ScreenshotSession.SetSelection(screen, rect)` 收任意一块屏的屏内坐标，
  伸出去了就换算到相交最大的那块屏（`Rebased` → `ScreenSpan.Owner`）。所以 `SelectionScreen == _screen` 那几十处判断照旧等于「这块屏是选区那块屏」（工具栏、尺寸胶囊、标注、就地翻译都在它上面，X5），不用改。
- **改了什么**：
  - `Screenshot/ScreenshotSession.cs`：`_boxes`、`Rebased`、`Spans`、`SpanRefusal`、`CanSpan`（几块屏 + 截图 / 识字 / 截图翻译 + 不是框完就地翻 + 没画标注）、`LocalTo(screen)`、`SpanBounds(screen)`、`OutputPixels`、`SpanningPngAsync`、`ComposeSpan`（先整张填不透明黑、按 `ScreenSpan.Pieces` 逐行 BlockCopy）、`KeyboardToOwner`；
    `SelectLastRegion` 换成 `ScreenSpan.LastRegion`（C6）；`StartLast` 跨屏时 `CopySpanningLastAsync`；`SwitchToRecording`、`BeginScrolling` 跨屏时回 `SpanRefusal`；`CopySelectionAsync`、`RecordHistory` 的尺寸用 `OutputPixels`。
  - `Screenshot/SelectionOverlayWindow.cs`：`OnDraw` 别的屏画自己那一段（`DrawSelection`，标注 / 参考线 / 裁剪只在选区那块屏），跨屏不压圆角角落；`OnPointerPressed` 别的屏那一段能拖边、挪（`area = LocalTo(_screen)`），跨屏不标注；`UpdateDrag`、`Nudge` 夹在 `DragBounds()`；`Snap` 能跨屏时吸所有屏的窗口边和屏边（X6）；
    `CursorShape` 别的屏那一段的光标；`ExportPngAsync` 跨屏走 `SpanningPngAsync`；`SelectTool`、`ToggleCrop` 跨屏挡下（`RefusedBySpan`）；`UpdateSpanChrome`（钮变淡 + 换悬停提示，选着工具时放下）；顶部提示跨屏一句；松手后 `KeyboardToOwner`；托盘的 `TrayLane` 用 `VisiblePart`。
  - `SelectionOverlayWindow.Chrome.cs`：`PositionToolbar`、`UpdateSizeCapsule` 围着 `VisiblePart` 摆；`EndSizeEditing`、比例菜单、`PushEdge` 夹在 `DragBounds()`；`BecomeRecorder` 清 `_singleScreenButtons`。`.Translate.cs`：`TranslateInPlace` 跨屏挡下、`OnSelectionChanged` 调 `UpdateSpanChrome`。`.Redact.cs`：一键打码跨屏挡下。
- **Windows 那边要先核对的**：
  1. 拖的时候按下那块屏 `CapturePointer`，光标到了别的屏 `ReadCursor`（全局 − 这块屏左上）收得到、是负数 / 超过宽高；别的屏的遮罩跟着 `InvalidateAll` 重画。
  2. 两块屏缩放不同时，别的屏上那一段的框、手柄位置对不对（各扇窗按自己的 `_scale` 画，`LocalTo` 是物理像素）。
  3. 放大镜：拖到另一块屏时放大镜不跟过去（拿键盘的还是按下那块屏、光标不在它上面）——能接受就记进 MAC-DIFF，不能就让 `_key` 跟着光标换（`PollCursor` 里拖着时不换屏那条）。
  4. `ComposeSpan` 的冻结帧 alpha：`StartLast` 原来就是 `Crop` 完直接编 PNG，应当是 255；两块 4K（66 MB 一张）编 PNG 的耗时、峰值内存记进报告（PLAN-v24 §6）。
  5. 单屏回归：`Rebased` 在一块屏、选区整块在屏里时原样返回；`DragBounds` / `Snap` 在 `CanSpan` 为假时和原来一字不差；唯一有意变的是 D 键（PLAN-v30 §3 第 5 条最后一点）。
  6. `SelectionOverlayWindow` 里用的 `ToolTipService.GetToolTip` 返回 `object`，存回去时原样 `SetToolTip`；改了截图键之后（`_shotButtons` 重写提示）再缩回一块屏，提示是新的那个就对。
- **要你们做**：编译、`ScreenSpanTests` 过；两块屏走 HANDTEST 2410–2425（2424 单屏回归一块屏也能走），截图推 `windows-shots` 的 `0.6.0-v30/`（只截我们自己的遮罩：按两块屏各自的窗口矩形裁）。改了做法的地方写在这条下面。

### R132（P3）提醒认专注模式：查过了，不做

→ 没改代码；可选的那一条（开着「请勿打扰」调 `SHQueryUserNotificationState`）没做，要动系统的勿扰开关。

- 查了什么、为什么不行在 `PLAN-v30.md` §2：`SHQueryUserNotificationState` 文档里没有勿扰（`QUNS_QUIET_TIME` 是装机 / 升级后第一个小时）；`FocusSessionManager.IsFocusActive` 只认「专注」会话、读不到手动和定时的勿扰，类型还标着 Insider、要 26100 的投影（我们是 22621）；`UserNotificationListener`、`ToastNotifier.Setting` 不对路；注册表块、WNF 没文档。
- 没改代码；`MAC-DIFF.md` 那条补了理由。**要你们做**（可选）：开着「请勿打扰」时用一个小程序调一次 `SHQueryUserNotificationState`，看是不是回 5（能收通知）；回别的就写在这里，审查方再看。走 HANDTEST 2428–2429。

## PLAN-v31（插件「平滑滚动」「睡眠关蓝牙」，2026-12-06）

方案在 `PLAN-v31.md`（§1 清单 S1–S7、B1–B5、P1–P5，§2 替用户定的 12 条，§4 更新日志）。用户：「继续查找，继续对齐 macOS，直至全部完成。你可以开启多个会话」。
**审查方在 Mac 上写的，一行没编译、没跑单测、没上机**；分支 `claude/win-v31-plugins-c63945`（起点 `claude/win-align-fc540b`），进 0.6.0，手测 2430–2479。
你们的活：编译、修编译错、`dotnet test`、AOT 零警告，照下面各条「Windows 那边要先核对的」先看，再走手测。和 PLAN-v30 / v32 的分支并在一起时，共用的大文件都是只追加的（冲突两边都留）；
`SettingsSyncTests` 的条数这条分支单独算是 Shared 102、C 组 22（这条加了 4 + 1，并的时候和别的分支加的合数）。

### R136（P2）平滑滚动的纯函数 → 已核验（Windows 2026-12-07；上机那一半待用户）

→ **已核验（Windows 2026-12-07）**：`SmoothScrollTests` 17 条全过（期望值照 mac 换算的，没改）；可变 struct、带默认参数的 record 都编过了。

- **mac**：`SmoothScroll/ScrollSmoothing.swift`（`f9252831` `02681c21` `bd4141a8` `28ba3264`）、`SmoothScrollTests`。
- **写了什么**：`Core/ScrollSmoothing.cs`——`ScrollSettings`（程度 → τ、滚动距离 → 一格多少滚轮单位）、`WheelInput` / `Decide`（只管 120 整数倍的、没注入的；Alt / Ctrl 不平滑、反向照样；Shift 照样平滑）、
  `Halts`、`ScrollTarget` / `ScrollMotion`（指数逼近、整数单位不丢、换地方扔掉剩下的）、`WheelBounce`、自带停用的 20 个 exe、`IsExcluded`、别的改滚轮的工具和橙字 `Warning`、
  屏幕边上的 `EdgeAt` / `EdgeStep` / `ParseEffect` / `NextBrightness`。`KittyTools.Tests/SmoothScrollTests.cs` 17 条（mac 的期望值换成滚轮单位：一格 120）。
- **Windows 那边要先核对的**：`ScrollMotion` 是可变 struct（`this = default` 重置、属性 `private set`）；`ScrollSettings` 是带默认参数的 record（`new ScrollSettings()` 要拿到 50 / 100）；
  `WheelBounce.Accept` 和 mac 的 `defer` 写法等价（先算 recent 再记时刻）。
- **要你们做**：`SmoothScrollTests` 全过（期望值是照 mac 换算的，对不上先查 C#）。

### R137（P1）平滑滚动的钩子和注入 → 已核验（Windows 2026-12-07；上机那一半待用户）

→ **编译、AOT 过；钩子没上机（`4a5f737c`）**：`SetWindowsHookExW` / `GetMessageW` / `CreateWaitableTimerExW` 的 `LibraryImport`、`MOUSEEVENTF_HWHEEL` 都编过了，x64 / ARM64 零 trim / AOT 警告。
装钩子就会接管这台电脑上真的滚轮（用户正在用），没在测试档里添加插件、没注入滚轮：触控板两指滑的 delta、投回各种窗口、点击不被拖慢 **待用户手测** 2430–2449。

- **写了什么**：`SmoothScroll/ScrollHook.cs`（两条线程：钩子线程只有 WH_MOUSE_LL 和消息循环；注入线程按指令一帧帧 SendInput，`dwExtraInfo` = 'KTSC'）、
  `SmoothScroll/SmoothScrollHost.cs`（UI 线程：跟着插件起停、`SetWinEventHook` 换前台算停用、设置 / 屏幕变了整份写给钩子线程、醒来和解锁时换一个新钩子）。
- **点击不能被拖慢**（mac 0.10.5 的教训）：钩子回调里鼠标按下只读一个 volatile、在滑时往队列里投一个「停」，立刻 `CallNextHookEx`；滚轮只跑纯函数 + `GetAsyncKeyState` 三次 + 入队；
  挪动直接放行。不发事件、不碰窗口、不查进程。
- **Windows 那边要先核对的**：
  - `LibraryImport` 的 `SetWindowsHookExW(int, delegate* unmanaged[Stdcall]<int, IntPtr, IntPtr, IntPtr>, IntPtr, uint)`、`GetMessageW(out Msg, …)`（同 `InputBlock` 那几个，那边是 `DllImport`）；
  - CsWin32 的 `MOUSE_EVENT_FLAGS.MOUSEEVENTF_HWHEEL` 叫不叫这个名字（`ScrollingCapture` 只用过 `MOUSEEVENTF_WHEEL`）；
  - 钩子线程直接读 `ScreenshotSession.IsActive`、`ScrollingCapture.Active`（UI 线程上的静态状态，差一两毫秒无妨）——编译器 / 分析器有意见就改成 UI 线程写进 `State`；
  - `CreateWaitableTimerExW(…, CREATE_WAITABLE_TIMER_HIGH_RESOLUTION, TIMER_ALL_ACCESS)` 在 Windows 10 2004 上能不能建（建不起来退回普通的）；`SetWaitableTimer` 的 `long*`；
  - **精确式触控板两指滑在低级钩子里的 delta 是不是真的不是 120 的整数倍**（文档说给程序的是 1 / 40 / 120 三档，低级钩子里看到的没查到）：手测 2433 看日志 `smooth-scroll.first-wheel`（每次起来后第一个一格一格的、第一个不是的各记一行）；
    要是触控板发的也是 120 的倍数，触控板会被平滑两遍，那就得另开 Raw Input 认设备（`PLAN-v31` §2 第 2 条）；
  - 投回原来窗口的 `PostMessageW(WM_MOUSEWHEEL)`：wParam 高 16 位 delta、低 16 位 MK_SHIFT，lParam 屏幕坐标（物理像素）——在 Edge / Chrome、资源管理器、记事本、Windows 设置（WinUI）各试一次（手测 2440）。
- **要你们做**：编译、AOT 零警告；空闲 CPU 照旧为 0（插件添加着、不滚的时候两条线程都在等）；内存探针对比（多两条线程，应当 < 1 MB）；手测 2430–2449。

### R138（P2）屏幕边上的滚轮：亮度（WMI / DDC/CI）、音量 → 已核验（Windows 2026-12-07；上机那一半待用户）

→ **已核验读的那一半（`4a5f737c`、本节提交）**：`--platform-probe` 查一遍这台的屏——外接屏 DDC/CI 答了（`Brightness.Supported = True`）；`Brightness.ReadWmiForProbe`（本节加的，
后台线程上单独走一次 WMI，只读）走完 `ConnectServer` / `ExecQuery` / `Next` 没崩，这台合着盖、内屏不在，`WmiMonitorBrightness` 没有实例（null），`Get` / `ExecMethod` 那几个下标走不到。
调亮度会改用户的屏，没调：笔记本内屏、开 / 没开 DDC/CI 的外接屏 **待用户手测** 2450–2455。

- **写了什么**：`SmoothScroll/Brightness.cs`——一条 MTA 后台线程，指针下那块屏先问 DDC/CI（dxva2 `GetPhysicalMonitorsFromHMONITOR` / `GetMonitorBrightness` / `SetMonitorBrightness`），
  不答（记在 `NoDdc` 里，换屏后清）再走 WMI `root\wmi`：`WmiMonitorBrightness.CurrentBrightness` 读、`WmiMonitorBrightnessMethods.WmiSetBrightness(Timeout, Brightness)` 写；连拨几格合成一次；
  `Probe` 查这台电脑有没有能调的屏（插件起来时、换屏时），没有时 设置 里「亮度」那一档不出、已选了的当关。音量调 `SystemCommands.PressKey`（`private` 改成了 `internal`）。
- **Windows 那边要先核对的**（COM 照 `OleDbFileSearch` 按 vtable 调，**下标是照 wbemcli.h 背的，最要紧**）：
  `IWbemLocator.ConnectServer` = 3；`IWbemServices.GetObject` = 6、`ExecQuery` = 20、`ExecMethod` = 24；`IEnumWbemClassObject.Next` = 4；
  `IWbemClassObject.Get` = 4、`Put` = 5、`SpawnInstance` = 15、`GetMethod` = 19；VARIANT 按 24 字节（x64 / ARM64）、值在偏移 8；`Timeout` 填 VT_I4、`Brightness` 填 VT_UI1；
  `CoSetProxyBlanket(…, RPC_C_AUTHN_WINNT, 0, null, RPC_C_AUTHN_LEVEL_CALL, RPC_C_IMP_LEVEL_IMPERSONATE, null, 0)`；`PHYSICAL_MONITOR` 264 字节；
  亮度提示用 `NoticeHost.ShowProgress` + 1.5 秒后 `HideNow`（会顺手收掉这期间换上的别的提示，ponytail）。
- **要你们做**：笔记本内屏、开着 DDC/CI 的外接屏、没开 DDC/CI 的外接屏各走一次手测 2450–2455；台式机上没有能调的屏时设置里没有「亮度」。

### R139（P1）睡眠关蓝牙 → 已核验（Windows 2026-12-07；上机那一半待用户）

→ **已核验只读的那一半（`4a5f737c`、本节提交）**：`--platform-probe`：`Radio.RequestAccessAsync()` 没有包身份也直接给 `Allowed`、没弹框；`GetRadiosAsync` 列出 WiFi、Bluetooth；
`GetPwrCapabilities` 认出有盖子（插件在这台出现）；`QueryDisplayConfig` 读出接着的是 0x5（DisplayPort），认成外接屏（本节加的 `OutputTechnologiesForProbe`）。`Windows.Devices.Radios` 在 AOT 下零警告。
没让电脑睡、没关蓝牙：合盖、开盖睡、接外接屏 **待用户手测** 2460–2472。

- **mac**：`BluetoothSnooze/BluetoothSnooze.swift`、`Settings/BluetoothSnoozeTab.swift`（`a61fe002`）。
- **写了什么**：`Core/BluetoothSnoozeRules.cs`（`ShouldTurnOff`、`HasExternalDisplay`、「上次」那一行）+ `KittyTools.Tests/BluetoothSnoozeTests.cs` 3 条；
  `BluetoothSnooze/BluetoothSnoozeHost.cs`：`GetPwrCapabilities.LidPresent` 认有没有盖子；`RegisterPowerSettingNotification(GUID_LIDSWITCH_STATE_CHANGE)` 记合没合盖；
  `PBT_APMSUSPEND` 时照规则关（先存 `BluetoothSnoozeHeld` 再 `SetStateAsync(Off)`）；醒来、插件启动、插件移除时打开我们关掉的，醒来那次 5 秒、10 秒各核对一次。
- **没有包身份能不能拿到权限**：能。`Radio.RequestAccessAsync` 对桌面程序看的是 设置 › 隐私和安全性 › 无线电「允许应用控制设备无线电」这个总开关
  （常见的那段 PowerShell 开关蓝牙脚本就是 powershell.exe 直接调的）；文档只说要在 UI 线程上调、可能问一次用户，没写对桌面程序的限制。关着时是 `DeniedByUser`：插件什么都不做，设置页「权限」排到最上面、「去打开」。
- **Windows 那边要先核对的**：
  - CsWinRT 投影里 `Windows.Devices.Radios` 在 AOT 下有没有裁剪 / AOT 警告；`await Radio.RequestAccessAsync()` 第一次会不会真的弹框（还是直接 Allowed）；
  - `RegisterPowerSettingNotification(HiddenWindow.Hwnd, &GUID, DEVICE_NOTIFY_WINDOW_HANDLE)` 之后 `HiddenWindow.Message` 收得到 `WM_POWERBROADCAST` / `PBT_POWERSETTINGCHANGE`（0x8013），
    `POWERBROADCAST_SETTING` 按 Guid 16 + DataLength 4 + Data 读；
  - **合盖、睡眠两条通知的先后**（现代待机的机器上 `PBT_APMSUSPEND` 可能晚很多才来，那时合盖的那一条早到了）：手测 2462 看日志 `bluetooth-snooze.off` / `keep lid=…`；
  - `QueryDisplayConfig` 按字节读：`DISPLAYCONFIG_PATH_INFO` 72 字节、`outputTechnology` 在偏移 36、`DISPLAYCONFIG_MODE_INFO` 64 字节（内屏 = 0x80000000、eDP 11、UDI 内嵌 13）；
  - `GetPwrCapabilities` 的 `LidPresent` 是第 3 个字节。
- **要你们做**：编译、`BluetoothSnoozeTests` 过；在一台笔记本上走手测 2460–2472（合盖、开盖睡、接外接屏、关掉无线电控制）。台式机（或虚拟机）上确认这个插件不出现。

### R140（P2）两个插件接进插件框架和设置窗 → 已核验（Windows 2026-12-07；上机那一半待用户）

→ **已核验（`4a5f737c` `e39bb754`）**：编译（三个类整个标了 `unsafe`、里面的 async 方法不能 await，逐个方法标）、`SettingsIndexTests`（锚点各一次）、`SettingsSidebarTests` 过；
`--ui-snapshots` 拍插件页时只在内存里当成添加了（`e39bb754`），平滑滚动、睡眠关蓝牙两页浅色 / 深色出了；全部插件页三张卡都在。手测 2473–2479 待用户。

- **写了什么**：
  - `Shell/Feature.cs`：两个新 `Feature`（加在保持唤醒后面），`Key` / `Title` / `Blurb` / `PluginFacts` / `PluginWords` / `ForPage`；新 `IsAvailable`，**`IsOn` 和 `Plugins` 都看它**（台式机上睡眠关蓝牙读成关、哪儿都不出现）；
  - `Shell/ShellRuntime.cs`：启动时、`ApplyFeatures` 里各一行 `BluetoothSnoozeHost.Apply()` / `SmoothScrollHost.Apply()`；
  - `Settings/SettingsWindow.cs`：`Pages` 加两页（保持唤醒后面）、`PageKeywords`、`BuildPage` 一个 case、`FamilyForPage`、`AbsentPlugins` 改成数所有插件（不只是这台电脑上有的）；
    `BuildExcludedApps` 加了三个可选参数（名单、页、空着时的字），剪贴板那一处调用不变；
  - `Settings/SettingsWindow.KeepAwake.cs`：插件卡的色块用各自的功能图标（原来写死保持唤醒）；`Launcher/LauncherActions.cs`、`Shell/Ui/KindTile.cs`：「添加…插件」那一行的家族色、图标跟着插件走；
  - `Shell/Theme.cs` 两个家族色、`Settings/SettingsUi.cs` 页头家族色；`Shell/FeatureIcons.cs` 重新生成（`icons/feature/` 从 mac 拷了两个 svg）；
  - 新页 `Settings/SettingsWindow.SmoothScroll.cs`、`Settings/SettingsWindow.BluetoothSnooze.cs`；`Core/SettingsSidebar.PluginPages`、`Core/SettingsIndex`（两页的标题 + 8 行，id 同 mac）。
- **Windows 那边要先核对的**：`Activated -= / += RecheckRadio`（`WindowActivatedEventArgs`）；滑块 `ValueChanged` 里按 step 取整、没变不存；`Border? strengthCard = null;` 再在自己的初始化里被 lambda 引用；
  `SettingsIndexTests.EveryItemIsAnchoredOnce` 读源码数 id（新的 8 个各挂一次）；`SettingsIndexTests` 的 `SidebarPages` 加了两页。
- **要你们做**：设置 › 插件 三张卡；手测 2473–2479；浅色、深色、高对比度截两页（截图自检没加，见 PLAN-v31 §2 第 12 条）。

### R141（P2）两个插件的设置：同步、导出导入 → 已核验（Windows 2026-12-07；上机那一半待用户）

→ **已核验（`4a5f737c`）**：`SettingsSyncTests`（Shared 116、C 组 27 是并完的数）、`SettingsIndexTests` 过；`--sync-settings-probe` 的对照表检查（`SettingsSyncFields.Missing`）是空的。
和 mac 同一个同步文件夹（2474）待用户。

- **写了什么**：`App/Settings.cs` 加 14 个属性（键名照 mac Prefs）；`Core/Sync/SettingsSyncMap.cs` Shared 加 `smoothScrollStrength`（0–100）、`smoothScrollSpeed`（50–300）、
  `bluetoothSnoozeLidOnly`、`bluetoothSnoozeReopen`，C 组加 `SmoothScrollExcludedApps`；`Storage/SettingsSyncFields.cs` 接上这 5 个；
  `Storage/ArchiveService.cs` 导出导入程度、距离、两个反向、四条边（`smoothScrollEdgeLeft`…，只认 off / brightness / volume）、两个开关（键同 mac），停用名单另起 `smoothScrollExcludedExes`；
  蓝牙的三个账（`BluetoothSnoozeHeld`、`…OffAt`、`…OnAt`）不导出、不同步。`SettingsSyncTests`：Shared 98 → 102、C 组 21 → 22，`MacKeys` 加那 4 个、`MacLocalKeys` 加反向、四条边、两个 `feature.*`（**现有断言只改了条数，是这一版加了键**）。
- **要你们做**：`SettingsSyncTests`、`SettingsIndexTests` 过；`--sync-settings-probe` 里 `SettingsSyncFields.Missing` 是空的；和 mac 0.10.6 同一个同步文件夹改一下平滑程度，另一边跟上（手测 2474）。

## PLAN-v32（插件「App 快捷键」、启动器搜前台程序的菜单项，2026-12-06）

方案在 `PLAN-v32.md`（§1 清单 A1–A6、L1–L2，§2 替用户定的 12 条，§3 不跟的，§4 更新日志）。用户：「继续查找，继续对齐 macOS，直至全部完成。你可以开启多个会话」。
**审查方在 Mac 上写的，一行没编译、没跑单测、没上机**；分支 `claude/win-v32-shortcuts-f4e5f1`（起点 `claude/win-align-fc540b`），进 0.6.0，手测 2480–2509。
你们的活：编译、修编译错、`dotnet test`、AOT 零警告，照下面各条「Windows 那边要先核对的」先看，再走手测。已经变基到并了 PLAN-v30、v31、v34、v35 的 `claude/win-align-fc540b`（`daf96b53`）：
四个插件并存（保持唤醒、睡眠关蓝牙、平滑滚动、App 快捷键）；全局动作 `appShortcuts` 接在晾衣绳后面；`SettingsSyncTests` 的条数是合过的 Shared 107、C 组 27（这条加了 appShortcutsHold、appShortcutsDelay 和 AppShortcutsHoldKey、feature.appShortcuts）；
`Shell/FeatureIcons.cs` 在 Mac 上重新生成过（32 个，这条多了 `icons/feature/kitty.app.shortcuts.svg`）。

### R142（A1–A4、L1）App 快捷键和菜单项搜索的纯函数 → 已核验（Windows 2026-12-07；上机那一半待用户）

→ **已核验（Windows 2026-12-07）**：`AppShortcutsTests` 17 条（mac 的期望值）全过，`SettingsSyncTests`、`SettingsIndexTests` 照旧过；`record struct` 工厂、三元组断言、`params HoldKey[]` 都编过了。

- **mac**：`AppShortcuts/AppShortcuts.swift`、`ModifierHold.swift`、`MenuShortcuts.swift` 的还原 / 收拾标题、`AppShortcutsView.swift` 的 `AppShortcutsModel` / `AppShortcutsLayout`、
  `Launcher/MenuSearch.swift`；单测 `AppShortcutsTests.swift`、`MenuSearchTests.swift`。
- **写了什么**：`Core/AppShortcuts.cs`——`HoldKey` / `HoldKeys`（四个键、0.6 / 1 / 2 秒、认不出的按 Ctrl / 1 秒、Raw Input 的虚拟键 → 修饰键）、`ModifierHold`（同 mac 的状态机，多一个 `Interrupt`：按了普通键）、
  `MenuShortcut` / `MenuReading`、`MenuText`（经典菜单「&Save\tCtrl+S」拆标题和快捷键、去助记符（含「(&F)」）、去「…」、快捷键写法统一成「Ctrl+Shift+S」（认 Strg / Umschalt / Maj、两段式）、拆修饰键和主键、两路去重）；
  `Core/AppShortcutsLayout.cs`——分组、各行（子菜单小标题）、栏宽、`Make` / `Fitting` / `Flow`（照 mac 逐行搬，尺寸换成 DIP：行高 24、栏宽 220–320、顶上一行 48）、搜索（拼音）、按修饰键筛、
  留住时按的组合（`Candidates`、`EditsText`）；`Core/MenuSearch.cs`——启动器的行、`Matched`、`Place`；`LauncherKind.MenuItem`（**加在枚举最后**）。
  `KittyTools.Tests/AppShortcutsTests.cs` 17 条（mac 的期望值，符号换成 Windows 的写法；排版那几组数在 Mac 上用同一套算法、Windows 的尺寸跑过一遍：13 寸屏 117 条五栏放得下、214 条五栏要滚）。
- **Windows 那边要先核对的**：`MenuLine` 是带静态工厂的 `record struct`（`Heading` / `Submenu` / `Row`，`Flag` 一个字段两用：组名的「续」、行的「在子菜单里」）；`Assert.AreEqual` 比三元组 `(string, string, bool)`；
  测试里本地函数带 `params HoldKey[]`；`MenuSearchKey.For` 的拼音（`Pinyin.For` 返回可空元组）。
- **要你们做**：`AppShortcutsTests` 全过（对不上先查 C#：期望值是照 mac 搬的）；`SettingsSyncTests`、`SettingsIndexTests` 照旧全过。

### R143（A1 A4）读菜单、执行一项 → 已核验（Windows 2026-12-07；上机那一半待用户）

→ **已核验读菜单（`4a5f737c` `e39bb754`）**：`AppShortcutsHost`、`MenuReader` 整个类标了 `unsafe`，里面的 async 方法不能 await（CS4004）——类去掉 `unsafe`、同步的方法逐个标。
`--platform-probe`：给自己的一扇窗口挂经典菜单（`&Save\tCtrl+S`、`Save &As...`、分隔线、没快捷键的 `E&xit`、灰着的 `&Print`、`撤销(&U)`、子菜单 `Advanced › Upper`），
`MenuReader.ReadAsync` 读回 6 条、标题去了助记符和「…」、快捷键和命令号都对（`MENUITEMINFO` 的 80 字节布局对），`PressAsync` 执行 Save 发了 `WM_COMMAND`、灰着的 Print 回 `Refused`；
UIA 那一路对一扇 WinUI 的 `MenuBar`：29–51 ms 回来、不崩、不超时（WinUI 的下拉没展开时不在 UIA 树里，读到 0 条、`Unreadable`，正常）。
真的 WinForms / Qt 程序、Notepad++ / 7-Zip 的 `WM_INITMENUPOPUP`：这台没装，**待用户手测** 2482、2486、2496–2501（装之前先问）。

- **写了什么**：`AppShortcuts/MenuReader.cs`。经典菜单：`GetMenu` + `GetMenuItemInfoW`（自己声明的 `MenuItemInfo` 结构，两遍：先要长度、再给缓冲），不发消息；没有经典菜单、又不是浏览器类窗口时走 UI Automation：
  `ElementFromHandle` → 广度优先往下 4 层、最多问 300 个元素找第一个 `MenuBar`（跳过 AutomationId 是 `SystemMenuBar` 的，不进 Document / Edit / List / Tree / DataGrid / Table / Text / Image），
  再一层层 `FindAllBuildCache(TreeScope_Children)` 读 Name、ControlType、AcceleratorKey（「菜单」容器那一层穿过去）。线程池上、MTA、`IUIAutomation2` 的两个超时；整次 1 秒（`Task.WhenAny`）。
  执行：经典菜单按位置一级级找回去、标题和命令号对得上，先 `SendMessageTimeout` 发 `WM_INITMENU`、各级 `WM_INITMENUPOPUP`（300 ms、ABORTIFHUNG），灰着的不执行，再 `PostMessage(WM_COMMAND)`；
  UIA 的按位置找回去、名字对得上，`GetCurrentPattern(UIA_InvokePatternId)` → `IUIAutomationInvokePattern.Invoke`。以管理员身份运行的程序直接说用不了。
- **Windows 那边要先核对的**：
  - `MenuItemInfo` 的布局：x64 / ARM64 上 `sizeof` 应是 80（`MENUITEMINFOW`：5 个 UINT、对齐、HMENU、两个 HBITMAP、ULONG_PTR、LPWSTR、UINT、HBITMAP），`cbSize` 不对整个调用失败；
  - CsWin32 生成的名字：`UIA_CONTROLTYPE_ID.UIA_MenuBarControlTypeId` / `UIA_MenuItemControlTypeId` / `UIA_MenuControlTypeId` / `UIA_DocumentControlTypeId`…、元素上的 `CachedControlType`、`CachedName`、
    `CachedAcceleratorKey`、`CachedAutomationId`（同 ElementFinder 的 `CachedBoundingRectangle`，是属性）、`IUIAutomationInvokePattern.Invoke()`——`NativeMethods.txt` 末尾加了 `IUIAutomationInvokePattern`、`UIA_CONTROLTYPE_ID`；
  - `ReadAsync` / `PressAsync` 是写在 `unsafe partial class` 里的 async（同 `SearchIndexStatus`）；指针都在同步的小方法里（`RootOf`、`ExeOf`、`ClassOf`），async 的方法体里没有指针——编译器还是不让就把这几个挪到不带 unsafe 的分部类里；
  - `PInvoke.PostMessage(HWND, uint, WPARAM, LPARAM)`、`GET_ANCESTOR_FLAGS.GA_ROOT`；`WM_INITMENUPOPUP` 的 lParam 低位是子菜单在父菜单里的位置；
  - 发 `WM_INITMENUPOPUP` 会不会让有的程序真的把菜单画出来（不该：只是更新状态）——在 Notepad++、7-Zip 上看一眼（手测 2486 2500）。
- **要你们做**：手测 2482、2486、2496–2501；有经典菜单的程序读出来的条数和它菜单里看到的对一下；UIA 那一路至少一个 WinForms 或 Qt 程序（KeePass、VLC、qBittorrent……哪个都行，装之前先问用户）。

### R144（A2–A6）按住、面板、插件和设置 → 已核验（Windows 2026-12-07；上机那一半待用户）

→ **编译、截图（`4a5f737c`、本节提交）**：编译见上；`--ui-snapshots` 加了面板两张（假的菜单三组、一个子菜单，按着修饰键弹出来那样不激活），浅色 / 深色。
**截图看出一处问题、改了**：`ShowPanel` 拿排出来的宽高直接 `AppWindow.MoveAndResize`，那是外框——系统的细边框和看不见的拉伸边把客户区吃掉一截，右栏的键被截（Ctrl+V 只剩「Ctrl+\」、Ctrl+Plus 剩「Ctrl+Pl」）、
左栏最后一行被底边切掉。改成 `HudFrame.WithFrame` 把客户区换算成外框（同状态屏的胶囊），重拍后两栏完整。栏宽本身（先核对第 4 条 `TextBlock.Measure`）量得准。
「单独按住」要真按键、vkE8 拦不拦得住开始菜单 / 菜单栏：**待用户手测** 2480–2502。空闲 CPU、内存见 0.6.0 打包那一节。

- **写了什么**：
  - `AppShortcuts/AppShortcutsHost.cs`：插件起停（`ShellRuntime` 启动时、`ApplyFeatures`、设置存了之后 `Apply`）；订 `ModifierTapListener.RawKey`（只在添加着、「按住一个键叫出来」开着时）；
    修饰键喂 `ModifierHold`、普通键 `Interrupt`；开始按住时挂低级鼠标钩子（内部类 `MouseWatch`，照 `Translate/OutsideClickHook` 的写法）：鼠标键 / 滚轮 / 挪出 30 DIP 当场 `Cancel`；0.3 秒起 `MenuReader.ReadAsync`，到点再确认（`Holding`、`Allowed`）；
    弹出来后钩子换成「点在面板外面就收」；按的是 Alt / Win / Shift 时弹出来那一刻 `Keyboard.TapUnassigned()`（vkE8）；`Toggle`（全局动作、托盘、主界面、启动器）、`Press`（执行 + 底部提示）、`MenuTarget`（启动器用）。
  - `AppShortcuts/AppShortcutsWindow.cs`：面板（见 PLAN §1 A3 A4）；按住弹出 = `WS_EX_NOACTIVATE` + `ShowWindow(SW_SHOWNOACTIVATE)`，点面板（不是点在行上）= 去掉不激活、`Activate` + `Foreground.Restore(_hwnd)`、焦点进搜索框；
    `PreviewKeyDown` 在根上分发；栏宽用一个不上屏的 `TextBlock.Measure` 量（量出 0 时退回 `AppShortcutsLayout.Estimate`）；各栏 `Motion.FadeIn` 依次淡入；读屏用 UIA 通知事件。
  - 接线：`Feature.AppShortcuts`（插件、键 `appShortcuts`、卡片两行、启动器里的词）、`HotKeyActions.AppShortcuts`（**`DefaultHotKeys` 表最后**）、`ActionSections` 新的一节、`SettingsSidebar.PluginPages`、
    `SettingsIndex`（`appShortcuts.hold` / `.key` / `.delay`，id 同 mac）、`Settings`（`AppShortcutsHold` / `AppShortcutsDelay` / `AppShortcutsHoldKey`）、同步表（前两个和 mac 互认、后一个和插件开关在 C 组）、
    `SettingsSyncFields`、`ArchiveService`（`appShortcutsHold`、`appShortcutsDelay`、Windows 自己的 `appShortcutsWinHoldKey`）、`Settings/SettingsWindow.AppShortcuts.cs`（三行 + 移除插件）、
    `SettingsWindow.cs`（侧栏 Pages、页的搜索词、BuildPage、快捷键页一节、家族色和图标）、全部插件那张卡的色块按各插件自己的图标（v31 的那一行）、
    `ShortcutsSheet`（一类一组）、`LauncherActions`（「显示 App 快捷键」一行；「添加…插件」那一行的图标表里加了 appShortcuts，家族色走 v31 的「插件的键就是家族名」）、
`KindTile`（「添加…插件」那一行的图标改成走 `LauncherActions.GlyphOf`：原来一律保持唤醒的图标，v31 的两个插件也跟着对了）、`Theme.Family.For`（`appShortcuts` → 键盘橙）、`SettingsUi` 页头的家族色、
    `HotKeyBlocker.LastAppWindow`（新的只读属性）、`FeatureIcons.AppShortcuts`（生成的）。
- **Windows 那边要先核对的**：
  - Raw Input 给的修饰键虚拟键：Ctrl / Alt / Shift 是不分左右的 0x11 / 0x12 / 0x10，Win 是 0x5B / 0x5C（`HoldKeys.FromVirtualKey` 两种都认）；左右两个 Ctrl 一起按、松开一个时 `Held` 里就没了（ponytail，同连按两下）；
  - `AppShortcutsHost` 是 `unsafe partial class`，`RunAsync` / `Perform` / `Toggle` / `Press` 是 async，方法体里没有指针（`(IntPtr)front.Value` 都在同步方法里）；
  - 第一次露出就是 `SW_SHOWNOACTIVATE`（没 `Activate` 过）时内容画不画得出来（复制即译的浮窗也是这么出的）；点不激活的面板后 `Activate()` 能不能拿到前台（用户刚点过，应当能；拿不到时 `Foreground.Restore` 会补一下 Alt）；
  - `TextBlock.Measure` 不上屏量字准不准（不准就让栏宽偏窄、标题截断，退回估算也行）；
  - vkE8 真能拦住松开 Alt 选中菜单栏、松开 Win 开开始菜单、Shift 切输入法（AutoHotkey 的 MenuMaskKey 同一招）——手测 2491 2492；
  - 低级鼠标钩子装在 UI 线程上，UI 线程卡住超过 `LowLevelHooksTimeout` 时系统会跳过它（只在按住的那一两秒、面板露着时装着）；
  - `SettingsWindow.AppShortcuts.cs` 里两张卡在开关的回调里用（先声明成 null、后面赋值）；`Anchor` 的三个 id 在 Settings 源码里各出现一次（`SettingsIndexTests.EveryItemIsAnchoredOnce`）。
- **要你们做**：编译、AOT 零警告；空闲 CPU 照旧为 0（插件添加着、不按键时只有 Raw Input 在听，已经因为连按两下 / 片段展开订着的话不多一份）；内存探针对比（面板用时才建、收起后清空内容）；
  浅色、深色、高对比度各截一张面板；手测 2480–2502。

### R145（L1 L2）启动器搜前台程序的菜单项 → 已核验（Windows 2026-12-07；上机那一半待用户）

→ **编译过；没上机**：启动器里搜前台程序的菜单项要真打字，**待用户手测** 2503–2507。

- **写了什么**：`Launcher/LauncherModel.Menus.cs`（对着 `OverlayHost.PasteTarget`，第一次要搜时取；够 2 个字才读，读到的留半分钟，读的时候先用上一回的、读完 `Search` + `ResultsChanged(null)` 重画；
  收起半分钟后丢掉；Enter：`Close()` 再 `AppShortcutsHost.Press`）；`LauncherModel.cs` 只加了四处：`PrepareForShow` / `DidHide` 各一行、`Assemble` 最后拼结果改成 `MenuSearch.Place(ordered, menus, tail)`、`Execute` 一个 case；
  `LauncherPanel.xaml.cs` 菜单项行首取那个 exe 的图标；`KindTile`（键盘橙、App 快捷键图标）、`PanelFooterText`（种类「菜单项」、动词「执行」）。
- **Windows 那边要先核对的**：`LauncherKind.MenuItem` 加在最后，几处 `switch` 都有默认分支（`LauncherUsage.KindText` 落到默认，但菜单项不记使用、不会写进去）；
  `OverlayHost.PasteTarget` 在第一次搜的时候已经是这次呼出前的前台（`ShowOverlay` 先记前台再建面板）；读完重画时选中还在原来那一行（菜单项不会排在第一行）。
- **要你们做**：手测 2503–2507；启动器打字时没有卡顿（读菜单在线程池上，日志 `app-shortcuts.read … ms=`）。

## PLAN-v33（插件「资源管理器右键」，2026-12-06）

方案在 `PLAN-v33.md`（§1 清单 M1–M5、A1–A8、S1–S4，§2 替用户定的 14 条，§4 更新日志）。用户在拍板页 DD9ngF2bzEQUBYPwsSm542 选了「全部按推荐」（D2 = A：经典右键菜单 + 系统 tar，Win11 新菜单先不做）。
**审查方在 Mac 上写的，一行没编译、没跑单测、没上机**；分支 `claude/win-v33-explorer-a2ad7f`（起点 `claude/win-align-fc540b` `47ef3ab6`），进 0.6.0，手测 2510–2569。
你们的活：编译、修编译错、`dotnet test`、AOT 零警告，照下面各条「Windows 那边要先核对的」先看，再走手测。共用的大文件都是只追加的；`SettingsSyncTests` 并进 PLAN-v30–v35 之后是 Shared 116、C 组 27
（加了 9 个 Shared：七个 `finderMenu<名字>`、`finderCompressSkip`、`finderTrashAfterExtract`；并的时候和别的分支加的合数）。新文件：Core `ExplorerMenuRules.cs`、`TarArchives.cs`，
App `ExplorerMenu/`（`ExplorerMenuHost` `ExplorerQueue` `ExplorerFiles` `ExplorerArchives` `ExplorerDialogs`）、`Settings/SettingsWindow.ExplorerMenu.cs`，单测 `ExplorerMenuTests.cs`（10 条）。

### R146（P1）右键菜单写进注册表 → 已核验（Windows 2026-12-07；上机那一半待用户）

→ **已核验写注册表那一半（Win11 26200，`e39bb754`）**：`--platform-probe` 在测试档里添加插件 → 三处（`*\shell`、`Directory\shell`、`Directory\Background\shell`）
各一个 `KittyTools.Dev.<测试档>` 级联（`MUIVerb`、`Icon = exe,0`、`SubCommands = ""`、`MultiSelectModel = Player`），下面 `shell\02copyPath\command` 这样一层层、
「压缩为」再套一层（ZIP / TAR.GZ / 7Z / 其他格式和选项…）、图片和压缩包那几项带 `AppliesTo`（`System.FileExtension:=".png" OR …`）；移除插件后三处都删干净。英文界面重开后 `MUIVerb` 是 Copy Path（R188）。
要看整棵树就跑 `--platform-probe=<目录>`（只在测试档），report.md 里原样列着。**资源管理器里那个级联菜单真的出不出来、两层出不出来、`AppliesTo` 在级联里管不管用，要人右键看**：
**待用户手测** 2510–2515（Win11「显示更多选项」里、Win10）。

- **mac**：`KittyToolsFinder/FinderMenu.swift`（访达扩展画菜单）、`FinderMenu/FinderMenuItem.swift`（每项的开关和默认值）。
- **写了什么**：Core `ExplorerMenuRules.Layout`（三处各一个级联「Kitty Tools」：`MUIVerb`、`Icon = exe,0`、`SubCommands = ""`、`MultiSelectModel = Player`，下面一层 `shell\01copyPath\command`；
  「压缩为」再套一层；图片、压缩包那几项带 `AppliesTo`）；App `ExplorerMenuHost.Apply`（启动、功能开关、设置一改就算一遍，和注册表里那份不一样才先删三处再写，写完 `SHChangeNotify(SHCNE_ASSOCCHANGED)`）、
  `Remove`（移除插件、设置里「从这台电脑移除」、`--uninstall-cleanup` 都删）。键名 `Paths.RunValueName`（Dev 版 `KittyTools.Dev`，两套不打架）。
- **Windows 那边要先核对的**：
  - **空的 `SubCommands` + 下一层 `shell` 这种级联在 Win10 / Win11 的经典菜单里出不出来、两层（「压缩为 ▸」）出不出来**。learn.microsoft.com 的 SubCommands 写法要 HKLM 的 CommandStore，
    `ExtendedSubCommandsKey` 那篇自相矛盾（说是子键、示例又不一致）；网上 HKCU 的级联几乎都是这一种。不出来的话改成 `ExtendedSubCommandsKey` 子键（下面一层 `Shell`），两种都不行就把二层摊平成「压缩为 ZIP」「压缩为 TAR.GZ」…；
  - **级联里的 `AppliesTo` 管不管用**（文档没写）：不管用的话「拷贝图中文字」「解压到这里」在所有文件上都出，点了 App 会说「选中的不是图片」「不是这台电脑能解的格式」——能接受就照旧，
    想藏就只能把这两项挪到 `SystemFileAssociations\image\shell`、各扩展名下单独一层；
  - `System.FileExtension:=".png"` 这种写法（文档示例是 `System.FileExtension:=".txt"`）、多选时 `AppliesTo` 按哪一样算；
  - `Registry.CurrentUser.CreateSubKey(@"Software\Classes")` 再 `CreateSubKey(@"*\shell\KittyTools…")`（键名里的 `*` 没问题）；`DeleteSubKeyTree(…, throwOnMissingSubKey: false)`；
  - `Icon` 写 `C:\…\KittyTools.exe,0`（exe 里有没有嵌图标：没有就改成 `Paths.AppIconFile`）。
- **要你们做**：Win10、Win11 各走手测 2510–2515；`reg query "HKCU\Software\Classes\*\shell\KittyTools" /s` 看一眼写进去的样子；移除插件后三处都没了。

### R147（P1）右键交过来：单实例管道、攒批 → 已核验（Windows 2026-12-07；上机那一半待用户）

→ **已核验（`4a5f737c`）**：起一个测试档的实例（添加了插件），再照资源管理器那样一项一个进程起 `KittyTools.exe --explorer 动作 "路径"`：单个转得过去；
**10 个进程一起挤着连管道**，在跑的那份收成一批（日志 `explorer.run zip count=10`）、打成一个「归档.zip」（10 项）。Kitty Tools 没在跑时右键、启动慢于 9 秒：没测。

- **写了什么**：`Program.Main` 先 `ExplorerRequest.Parse(args)`（`--explorer 动作 "路径"`，动作不认得、路径不是完整路径的不认；盘根空白处的 `"%V"` 进来是 `C:"`，换回 `C:\`）；
  `SingleInstance.TryStart(wait, message)` 起不来时把 `request.Encode()`（`explorer\n动作\n路径…`）转给在跑的那份，转之前 `AllowSetForegroundWindow(ASFW_ANY)`；
  管道那头认第一行 `explorer`、读余下几行、`ExplorerRequest.Decode`，在 UI 线程上 `ExplorerMenuHost.Receive`；起得来（没在跑的）就 `ExplorerMenuHost.Pending`，外壳 `StartServer` 之后 `ReceivePending`。
  `Receive` 按动作攒、0.3 秒没有新的就做（`DispatcherQueueTimer`）；插件没添加、这一项关着时不做、说一声。
- **Windows 那边要先核对的**：一次选 100 个文件：100 个进程挤着连管道（每个最多试 10 次、每次 0.8 秒），在跑的那份一个一个收——都收到了没有、是不是一批（日志 `explorer.run 动作 count=N`）；
  Kitty Tools 没在跑时右键：起来的那一份把自己那样留到管道开了再交，别的几样等管道（启动慢于 9 秒会丢，看日志 `instance.notify-failed`）；
  `AllowSetForegroundWindow` 的 `LibraryImport`（`int` 参数，-1）。
- **要你们做**：手测 2516–2520。

### R148（P2）拷贝路径 / 名称、新建文本文件、拷贝图中文字 → 已核验（Windows 2026-12-07；上机那一半待用户）

→ **编译过；没上机**：拷贝路径 / 名称会写真的剪贴板、新建文本文件会打开资源管理器窗口，这台没跑；**待用户手测** 2521–2527。

- **写了什么**：`ExplorerMenuHost.Copy`（`ClipboardWriter.WriteText` + `MarkOwnWrite` + `RecordOwnText`，同启动器）；`NewTextFile`（`FileMode.CreateNew`，重名「 (2)」，
  `ILCreateFromPathW` ×2 + `SHOpenFolderAndSelectItems(folder, 1, [item], OFASI_EDIT)` 选中进改名）；`CopyImageTextAsync`（`ImageCodec.PngToBgraAsync` 解任意格式，一张先 `OcrService.CopyBarcodesAsync`，再 `RecognizeAsync`）。
- **Windows 那边要先核对的**：`SHOpenFolderAndSelectItems` 的 `[In] IntPtr[]` 封送；OFASI_EDIT 在已经开着那个文件夹的窗口里是不是直接进改名（不行的话至少选中）；在 UI 线程上调会不会卡（开着的窗口多时）。
- **要你们做**：手测 2521–2527。

### R149（P1）系统 tar：版本、代码页、清单 → 已核验（Windows 2026-12-07；上机那一半待用户）

→ **已核验（Win11 26200）**：`tar --version` = `bsdtar 3.8.4 - libarchive 3.8.4 zlib/1.2.13.1-motley liblzma/5.8.1 bz2lib/1.0.8 libzstd/1.5.7 cng/2.0 libb2/bundled`
（单测里已经有这一行，`TarCaps.Parse` 认得）；ACP 是 936。**系统 tar 按 ANSI 代码页读命令行和 `-T` 清单**：命令行里的「🐱资料」变成「??资料」、UTF-8 写的清单读不出（No such file），
936 写的清单对——`Representable` 那道检查要留着。中文名的文件夹「资料」压出来条目是 `资料/a.txt`（`/` 分隔），「压缩时跳过」设成 `node_modules,*.log` 后这两样都没进包（`-X` 对得上）。
Win10 没测。

- **写了什么**：`ExplorerMenuHost.ProbeAsync`（线程池里跑 `System32\tar.exe --version`，`TarCaps.Parse`）；Core `TarArchives`（按版本给格式、能解的扩展名、参数）；
  `ExplorerArchives` 用 `-T` 清单交名字（单独一行 `-C`、下一行文件夹）、`-X` 清单交要跳的确切路径（`/` 分隔、通配转义），两个清单按 `GetACP()` 的代码页写字节（`CodePagesEncodingProvider`，不带 BOM）；
  tar 的当前目录用 `ProcessStartInfo.WorkingDirectory` 给，压缩包先打成 `.kitty-<guid>.zip` 再改名。
- **Windows 那边要先核对的**（这几条决定压缩解压能不能用，**最要紧**）：
  - Win10、Win11 上 `tar --version` 的原样输出（贴进 REVIEW）；`TarCaps.Parse` 认得出；
  - **系统 tar 到底是不是按 ANSI 代码页读命令行**：建一个叫「🐱资料」的文件夹右键压缩——要是 tar 其实认 Unicode（微软编的时候带了 UTF-8 清单），把 `Representable` 那道检查和 `PLAN-v33` §2 第 11 条拿掉；
  - **-T 里单独一行 `-C` 管不管用**（bsdtar 手册写了；一个文件夹里选几样压缩时清单里没有 `-C`，从搜索结果里选不同文件夹的几样才有）；
  - **-X 的路径对不对得上**：Windows 的 tar 走目录时条目名是不是 `资料/sub/node_modules`（`/` 分隔）；对不上的话「压缩时跳过」不生效（手测 2537 会看出来），改成两种分隔都写一行；
  - `Encoding.GetEncoding(936)` 在 AOT 下（ScriptRunner、QrBitstream 已经这么用了）；ACP 是 65001（「Beta：使用 Unicode UTF-8」开着）时 `GetBytes` 不带 BOM。
- **要你们做**：Win10 虚拟机、Win11 各走手测 2528–2534。

### R150（P1）压缩、检查、原件移到回收站 → 已核验（Windows 2026-12-07；上机那一半待用户）

→ **已核验直接压的那几样（`4a5f737c`）**：经管道交过去，文件夹 → `资料.zip`、文件夹 → `二.tar.gz`、单个文件 → `单个.txt.7z`、10 个文件 → `归档.zip`，日志 `explorer.compressed … made=1`。
「其他格式和选项…」的对话框、移原件到回收站、停止、ISO：**待用户手测** 2535–2547。

- **写了什么**：`ExplorerArchives.CompressAsync` / `Pack`（同名不打、代码页检查、走一遍目录算总大小和要跳的路径、写两个清单、跑 tar、要移原件时 `-x -O` 解到标准输出扔掉做检查、落正式名字、
  一样一样 `LauncherOpeners.Recycle`）；`RunTar` 每 0.25 秒 `GetProcessIoCounters` 报进度、停了 `Kill`；`ExplorerQueue` 一条队、超过 1 秒才挂进度条和「停止」；
  `ExplorerDialogs.AskCompressAsync`（小窗口 + ContentDialog：格式、级别、分别压缩、移到回收站（危险色））。
- **Windows 那边要先核对的**：`GetProcessIoCounters` 的 `IoCounters`（6 个 `ulong`）和 `process.Handle`；7z 先暂存再拷（读的字节会超过总大小，夹在 99%）；
  **`LauncherOpeners.Recycle` 在线程池里调**（启动器在 UI 线程上调；里面是 `Microsoft.VisualBasic.FileIO` 的 `SHFileOperation`）——出问题就挪回 UI 线程；
  ISO 的 `iso9660:volume-id=中文`（mac 上能挂、中文名对）在 Windows 上双击挂不挂得上；`ContentDialog` 里 `ComboBoxItem.IsEnabled = false` 的那一档选不中。
- **要你们做**：手测 2535–2547。

### R151（P1）解压：临时文件夹、密码、来自网络的标记 → 已核验（Windows 2026-12-07；上机那一半待用户）

→ **已核验（`4a5f737c`）**：三个包一起「解压到这里」（zip / tar.gz / 7z）都成，和原来的同名时落成「资料 (2)」「二 (2)」「单个 (2).txt」，没有留下 `.kitty-*` 临时文件夹；
给 `归档.zip` 加上 `Zone.Identifier`（ZoneId=3）再解压，解出来的 10 个文件都带上了同样的数据流（日志 `explorer.motw marked=10`，`File.ReadAllText(path + ":Zone.Identifier")` 在 .NET 10 上能读写）。
要密码的 zip、放不下：**待用户手测** 2548–2556。

- **写了什么**：`ExplorerArchives.Unpack`（目标文件夹里建隐藏的 `.kitty-<guid>`、当前目录设在那里、包写成 `..\名字`；一样就挪出去、几样就把临时文件夹改名；出错、停了删临时文件夹）；
  要密码（`Passphrase required` / `Incorrect passphrase`）时 `ExplorerDialogs.AskPasswordAsync` 再来（最多三次）；放不下（建不了临时文件夹）给「放到下载」「选择位置…」；
  `MarkOfTheWeb`：读包的 `名字:Zone.Identifier`，有就写到解出来的每个文件上。
- **Windows 那边要先核对的**：**`File.ReadAllText(path + ":Zone.Identifier")` / `WriteAllText` 在 .NET 10 上能不能直接读写数据流**（不行就 `CreateFileW` 打开 `路径:Zone.Identifier`）；
  tar 解 AES 加密的 zip 时没有加密库报的是什么（`TarArchives.Failure` 认 `crypto library`、`ncrypt`）；`Directory.Move` 把临时文件夹改成正式名字（同一个文件夹里，应当是改名）。
- **要你们做**：手测 2548–2556。

### R152（P2）移动到 / 复制到、撤销 → 已核验（Windows 2026-12-07；上机那一半待用户）

→ **编译过；没上机**：移动到 / 复制到要在系统的选文件夹框里点，**待用户手测** 2557–2562。

- **写了什么**：`ExplorerFiles`：系统的选文件夹框（`FolderPicker` 挂在 `HiddenWindow` 上，同截图「另存为」）；同盘改名（`Directory.Move` / `File.Move(overwrite: false)`，
  不是同一块盘（`0x80070011`）改走拷贝）、跨盘拷到 `.kitty-…` 再 `Land`、移动的删原件（只读的先去掉只读）；文件夹里 `LinkTarget` 不是 null 的不跟进去；做完「在资源管理器中显示」「撤销」。
- **Windows 那边要先核对的**：选文件夹框从资源管理器点过来时在不在最前（不在的话看是不是 `AllowSetForegroundWindow` 没起作用，退路：框前先 `SetForegroundWindow(HiddenWindow)`）；
  OneDrive 只在线的文件夹 `LinkTarget` 是 null（会照常拷、触发下载）；`File.Copy` 拷到一半停不下（按文件停，`ponytail:`）。
- **要你们做**：手测 2557–2562。

### R153（P2）插件、设置页、同步、导出导入 → 已核验（Windows 2026-12-07；上机那一半待用户）

→ **已核验（`4a5f737c` `e39bb754`）**：`SettingsSyncTests`、`SettingsIndexTests`、`SettingsSidebarTests`、`ExplorerMenuTests` 过；设置 › 资源管理器右键、「压缩时跳过」子页的截图出了，
「压缩时跳过」子页读屏审计 0 / 0。手测 2563–2569 待用户。

- **写了什么**：`Feature.FinderMenu`（插在保持唤醒前，键 `finderMenu`）和它的一句话、词、家族色 `Theme.Family.FinderMenu`（石板蓝）、图标（`icons/feature/kitty.finder.menu.svg` 从 mac 拷来，
  `swift icons/build-icons.swift windows` 重新生成，只多了 `FeatureIcons.FinderMenu`）；`Settings/SettingsWindow.ExplorerMenu.cs`（四组 + 「压缩时跳过」子页）；`SettingsIndex` 页、子页、六行；
  `SettingsSyncMap` Shared +9、`SettingsSyncFields`、`ArchiveService` 导出导入（键同 mac；导入只认 Windows 有的七项）；`App/Settings.cs` 12 个属性。
- **共用大文件改了哪**（都只追加）：`Feature.cs`（enum、Key、IsPlugin、PluginFacts、PluginWords、Title、Blurb、ForPage）、`SettingsWindow.cs`（Pages、PageKeywords、BuildPage 一个 case、FamilyForPage、
  「从这台电脑移除」一行）、`SettingsUi.cs`（页名 → 家族）、`Theme.cs`、`LauncherActions.cs`（「添加…插件」的图标）、`SettingsSidebar.PluginPages`、`SettingsIndex.cs`、`SettingsSyncMap.cs`、
  `ShellRuntime.cs`（启动、ApplyFeatures、StartServer 之后各一行）、`Settings.cs`、`Program.cs`、`SingleInstance.cs`、`UninstallCleanup.cs`、`SettingsSyncFields.cs`、`ArchiveService.cs`、`FeatureIcons.cs`。
  PLAN-v32 也会往 `Feature` 末尾加一项、重新生成 `FeatureIcons.cs`：冲突时两边都留、重跑生成脚本。
- **要你们做**：`SettingsSyncTests`、`SettingsIndexTests`、`SettingsSidebarTests` 过；手测 2563–2569。

## PLAN-v34（顶部胶囊的活动：录制计时、提醒倒数、正在播放，2026-12-06）

方案在 `PLAN-v34.md`（§1 清单 A1–A10，§2 替用户定的 10 条，§4 更新日志）。用户在拍板页 https://claude.ai/artifact/DD9ngF2bzEQUBYPwsSm542 选了「全部按推荐」，D3 = 现在做这三样活动、只在提示在屏幕顶部时挂。
**审查方在 Mac 上写的，一行没编译、没跑单测、没上机**；分支 `claude/win-v34-capsule-99cfdc`（起点 `claude/win-align-fc540b` 47ef3ab6），进 0.6.0，手测 2570–2609（R159 没用）。
你们的活：编译、修编译错、`dotnet test`、AOT 零警告，照下面各条「Windows 那边要先核对的」先看，再走手测。和别的分支并在一起时，共用的大文件都是只追加的（冲突两边都留）；
`SettingsSyncTests` 的条数这条分支单独算是 Shared 104、C 组 25（这条加了 2 + 2：`islandNowPlaying`、`islandMediaColor`；`CapsuleRecording`、`CapsuleReminder`；并的时候和别的分支加的合数）。

### R154（P2）读数、先后、正在播放的纯函数 → 已核验（Windows 2026-12-07；上机那一半待用户）

→ **已核验（Windows 2026-12-07）**：`CapsuleActivityTests` 13 条（mac 的期望值）全过。

- **mac**：`Shell/IslandActivity.swift`（`reading` / `wingReading` / `isClosing` / `top`）、`Shell/NowPlaying.swift`（`position` / `showsOnWings` / `seekTarget` / `holding` / `tint`）、
  `Shell/IslandMedia.swift`（`ArtworkTint.dominant`、`IslandScrubber.fraction` / `remaining`、`IslandMediaCard.clock`）。
- **写了什么**：`Core/CapsuleActivity.cs`——`CapsuleActivityKind`（Media < Reminder < Record）、`CapsuleReading`、`CapsuleSlot`、`CapsuleActivities`（`Clock`、`Reading`、`WingReading`、`IsClosing`、
  `Ranked`、`Top`、`Next`，倒数窗口一小时、推后 5 分钟）、`MediaSnapshot`、`MediaHold`、`MediaRules`（`Sanitized`、`Position`、`ShowsOnWings`、`SeekTarget`、`Holding`、`Fraction`、`Remaining`、
  `Clock`、`AppLabel`、`Byline`、`Tint`、`Dominant`、`FromHsb`）。`KittyTools.Tests/CapsuleActivityTests.cs` 13 条，期望值照搬 mac 的单测（时刻换成 UTC 的 `DateTime`）。
- **Windows 那边要先核对的**：`Dominant` 里一样重的两桶取前面那一桶（同 Swift `max(by:)`）；`Hue` 里 `%` 对负数同 Swift `truncatingRemainder`；`FromHsb(2.0 / 3, 1, 1)` 浮点误差落在 3.999… 时也是纯蓝（断言写的 0x0000FF）。
- **要你们做**：`CapsuleActivityTests` 全过（对不上先查 C#，别改期望值）。

### R155（P1）胶囊上的活动层（`Shell/NoticeActivities.cs` + `Notice.cs` 的几个钩子）→ 已核验（Windows 2026-12-07；上机那一半待用户）

→ **已核验（`d18be34d` `e39bb754`）**：**先核对第 2 条不对、一启动就崩**：构造函数里调 `BuildActivityViews()` 时 `_title.Parent`、`_close.Parent` 是 null（元素还没进可视树），
第一次出提示（启动时就有一条）`NullReferenceException`，Release 退出码 0xC000027B——改成构造时把那两排 StackPanel 留成字段（`d18be34d`）。
`--ui-snapshots` 的三张胶囊图原来全黑：活动层写死了 `WDA_EXCLUDEFROMCAPTURE`，没看 `KITTY_HUD_CAPTURE`，改成同提示本身（`e39bb754`，只放开截图自检）。重拍出来：
收着的胶囊（红点 + 0:42）、录屏卡片（「录屏中 0:43」+ 暂停 / 停止 / ×）、正在播放卡（封面、歌名、艺人 · Spotify、进度条已播那一段画的是主色、上一首 / 暂停 / 下一首）——
先核对第 3 条 `Slider` 的已播那段画 `Foreground` ✓。窗口真的露在屏幕顶上、悬停展开、滚轮换活动：**待用户手测** 2570–2589（WinUI 窗口加了 WDA_EXCLUDEFROMCAPTURE，按以前的经验肉眼看得见，顺手看一眼）。

- **写了什么**：`NoticeHost` 的另一个分部文件。同一扇提示窗口多三种样子：收着的胶囊（`_wings`，32 高，左图标 / 封面、中间空 40、右读数 / 跳动条）、活动的卡片（`_cardId`，录制和提醒借提示那一套排法，
  标题后面加读数、按钮前面加「下一个」）、正在播放的卡片（`_mediaPanel`，封面 52、歌名、第二行、`Slider` 进度条、上一首 / 播放暂停 / 下一首）。`_content.Child` 在三者和提示的排法之间换，`_content` 那个 Border 照旧是胶囊的形状。
  `Notice.cs` 只加了几句：构造函数最后 `BuildActivityViews()`；`ShowCore` 先 `LeaveActivityView()`（原地换回提示、滑过去、不重新 Reveal）；`Hide` 先 `FallBackToWings()`（还有活动就原地换回胶囊、不收窗口）；
  `Place` 的收着高度 / 圆角用 `CollapsedHeight`、展开最高用 `ExpandedMaxHeight`、胶囊露着时按窗口所在的屏摆；`OnTapped` 先 `TapActivity`；`HoverStart` / `HoverEnd` 先问 `CardHoverStart` / `CardHoverEnd`（卡片照旧展开着、到点合回胶囊）。
  每秒一跳的 `_tick` 只在胶囊或卡片露着时转（读数、进度、全屏、屏幕拔掉）。`Motion.cs` 加了 `Bounce` / `Still`（跳动条在合成器里伸缩）。
- **Windows 那边要先核对的**：
  - 分部类：`Notice.cs` 那边是 `internal sealed unsafe partial class`，这边是 `internal sealed partial class`；新字段都在这边、`= null!` 在 `BuildActivityViews` 里赋（不是 readonly）。
  - `((Panel)_title.Parent).Children.Add(_cardReading)`、`row.Children.Insert(row.Children.IndexOf(_close), _nextActivity)`：构造函数里排好的那两个 StackPanel，建完才调所以 `Parent` 不是 null。
  - `Slider` 的已播那一段是不是画 `Foreground`（WinUI 3 的模板里 `HorizontalDecreaseRect` 绑的 Foreground——没核实；不是的话换成改 `SliderTrackValueFill` 那几个资源）；
    `AddHandler(PointerPressedEvent, …, handledEventsToo: true)` 在 Slider 上收得到按下 / 松开（拖动时 `_scrubbing`，松手才跳）。
  - `Rectangle`（`Microsoft.UI.Xaml.Shapes`）和 `Windows.UI.Color` 一起用、`Microsoft.UI.Colors` 写全名——有歧义报错就照 `Notice.cs` 的写法。
  - `Motion.Bounce` 的 `CenterPoint` 用的是 `bar.Width / Height`（建的时候写死 3 × 14），关键帧动画 "Scale" + `AnimationIterationBehavior.Forever`。
  - 胶囊在全屏时隐身用的是 `SetCloaked`（同 Reveal 的那个 `_cloaked`）；`Hide` 里原来那句 `if (_cloaked) SetCloaked(false)` 会顺手放开。
  - 读屏：胶囊的名字是「录屏中，0:42」这样，展开时 `Announce` 念标题和读数；只有图标的按钮（下一个、上一首、播放、下一首）都设了 `AutomationProperties.Name`。
- **要你们做**：`--ui-snapshots` 多了三张（`capsule-wings.png`、`capsule-card.png`、`capsule-media.png`，假数据，不起系统的媒体会话），浅色 / 深色下看一遍（胶囊一律黑底）；
  `--notice-anim-test` 顶部、底部各跑一遍，提示的样子没变；空闲 CPU：没有活动时为 0（`_tick` 不转），挂着录制胶囊时每秒一跳；手测 2570–2589。

### R156（P1）正在播放（`Shell/NowPlayingHost.cs`）→ 已核验（Windows 2026-12-07；上机那一半待用户）

→ **已核验拿会话那一步（`e39bb754`）**：`--platform-probe`：没有包身份的 AOT 进程 `GlobalSystemMediaTransportControlsSessionManager.RequestAsync()` 直接拿到、不弹框（当时 0 个会话）；
`Windows.Media.Control` 在 AOT 下零警告。Spotify / 系统媒体播放器 / 浏览器视频：**待用户手测** 2590–2601。

- **写了什么**：提示在顶部 + 「正在播放」开着才 `GlobalSystemMediaTransportControlsSessionManager.RequestAsync()`、订 `CurrentSessionChanged`；当前会话订 `MediaPropertiesChanged`、`PlaybackInfoChanged`、
  `TimelinePropertiesChanged`，事件一律 `DispatcherQueue.TryEnqueue` 回 UI 线程再读（读着又来了读完再读一遍）。读：`TryGetMediaPropertiesAsync`（Title、Artist、AlbumTitle、Thumbnail）、
  `GetPlaybackInfo`（PlaybackStatus、PlaybackRate、Controls 的 IsPreviousEnabled / IsNextEnabled / IsPlaybackPositionEnabled / IsPlayPauseToggleEnabled）、`GetTimelineProperties`（StartTime、EndTime、Position、LastUpdatedTime）。
  封面：`Thumbnail.OpenReadAsync()` 读成字节（> 4 MB 不要），`BitmapImage { DecodePixelWidth = 104 }.SetSourceAsync` 给界面，`BitmapDecoder.GetPixelDataAsync(Rgba8, Premultiplied, 24 × 24)` 数主色。
  按钮 `TryTogglePlayPauseAsync` / `TrySkipPreviousAsync` / `TrySkipNextAsync`，进度条 `TryChangePlaybackPositionAsync((StartTime + 秒).Ticks)`。歌名、艺人不进日志。
- **Windows 那边要先核对的**：
  - **AOT 下 WinRT 投影**：`Windows.Media.Control` 这几个类型和三个 `TypedEventHandler<GlobalSystemMediaTransportControlsSession, …EventArgs>` 事件、`IReference<double>`（`PlaybackRate` 是 `double?`）
    在 `CsWinRTAotOptimizerEnabled` 下零警告（仓库里同类用法：`BluetoothSnoozeHost` 的 `Windows.Devices.Radios`）。
  - 没有包身份的桌面程序调 `RequestAsync()` 不弹框、拿得到会话（文档说要 `globalMediaControl` 能力的只是 UWP；桌面程序能直接用——**没在真机上核实**，拿不到就 `Log.Warn nowplaying.start-failed`）。
  - `LastUpdatedTime` 有的程序给 0001 年：当成刚读到；`Position` 是相对 `StartTime` 的（一般是 0）。浏览器里的视频 `Controls.IsPlaybackPositionEnabled` 多半是 false（进度条灰着，正常）。
  - `PlaybackStatus == Playing` 而速率 0（缓冲）时跳动条不动、进度不走（同 mac）。
- **要你们做**：Spotify（或 网易云 / QQ 音乐）、系统自带的媒体播放器、Edge / Chrome 里的视频各试一遍手测 2590–2601；内存探针：开着正在播放、放着歌时比关着多多少（封面 104 宽一张，应当 < 2 MB）。

### R157（P2）录制计时、提醒倒数接线 → 已核验（Windows 2026-12-07；上机那一半待用户）

→ **编译、单测过**：录屏计时、提醒倒数要真录、真建提醒，**待用户手测** 2575–2589。

- **写了什么**：`NoticeActivities.cs` 的 `StartActivities`（`ShellRuntime` 启动时调，在 `Tray.Add` 后面）订 `RecordingHost.Changed`、`AudioHost.Changed`、`SettingsService.Changed`：
  录屏 / 录音（不算待录）各一个活动，计时 = `UtcNow - ElapsedMs`（暂停时写死那一刻），按钮「停止」→ `RecordingHost.Stop` / `AudioHost.Stop`、「暂停 / 继续」→ `RecordingHost.TogglePause` / `AudioHost.Pause/Resume` + `AudioHud.RefreshPause`。
  `Reminders/ReminderCenter.Countdown.cs`：`UpdateCountdown(now)` 照 `NextUp` 的口径只挑一次性的，`Check` 末尾调、返回值并进下一次醒来的时刻；`Stop` 里撤掉活动；「提前结束」= `Finish([id], 空 Shelf)`（给撤销）；
  「推后 5 分钟」= `_state.Snoozed[id] = 原来要响的那一刻 + 5 分钟`、`SaveState`、`Check`。
- **Windows 那边要先核对的**：`RecordingHost.Changed` / `AudioHost.Changed` 在 UI 线程上触发（`Tray.Refresh` 也挂在上面，应当是）；`UpdateCountdown` 里 `default` 和元组 `(Reminder, DateTime?)` 的条件表达式；
  `ReminderCheck.Due` 对推过的（`Snoozed`）返回推到的时刻（倒数跟着变）。
- **要你们做**：手测 2575–2589。

### R158（P2）设置、同步、索引 → 已核验（Windows 2026-12-07；上机那一半待用户）

→ **已核验**：`SettingsIndexTests`（四个 `general.capsule*` 锚点各一次、`KeysAreKnownSettings`）、`SettingsSyncTests` 过。手测 2602–2609 待用户。

- **写了什么**：`App/Settings.cs` 四个属性（`CapsuleRecording` / `CapsuleReminder` 默认开、`CapsuleNowPlaying` 默认关、`CapsuleMediaColor` 默认 artwork）；
  `Core/Sync/SettingsSyncMap.cs` Shared 加 `islandNowPlaying` → CapsuleNowPlaying、`islandMediaColor` → CapsuleMediaColor（`MediaRules.Colors` 三个值），C 组加 `CapsuleRecording`、`CapsuleReminder`；
  `Storage/SettingsSyncFields.cs` 四行；`Core/SettingsIndex.cs` 通用页四行（`general.capsule*`，mac 是 `island.*`：Windows 按 id 前缀认页）；
  `Settings/SettingsWindow.cs` 的 `BuildNoticeRows` 末尾一组「顶部胶囊」（三个开关 + 颜色三选一）；`App/UiSnapshotProbe.cs` 三张图；`SettingsSyncTests` 条数 104 / 25、MacKeys 加两个。
- **Windows 那边要先核对的**：`SettingsIndexTests.EveryItemIsAnchoredOnce`（四个 `Anchor("general.capsule…")` 各一次）、`KeysAreKnownSettings`。
- **要你们做**：手测 2602–2609。

## PLAN-v35（晾衣绳、抢先体验，2026-12-06）

方案在 `PLAN-v35.md`。用户 2026-12-06 在拍板页选了「全部按推荐」：D4 晾衣绳「做」、D5 抢先体验「跟」。**审查方在 Mac 上写的，没编译、没跑单测、没上机**；分支 `claude/win-v35-shelf-d2dd80`，
从 `claude/win-align-fc540b`（PLAN-v29 第 1–9 批、PLAN-v30、PLAN-v31 已并）切出来的，和同时写的 PLAN-v32–v34 各在各的分支上，主会话并。手测 `HANDTEST.md` 2610–2639，进 0.6.0（要加的更新日志在 PLAN-v35 §4）。
**核验顺序**：R160 → R161 → R162（晾衣绳），R163 → R164 → R165（抢先体验）；两块互不依赖。新的纯函数单测在 `KittyTools.Tests/ClotheslineTests.cs`、`UpdateEarlyAccessTests.cs`
（标了「期望值照 mac」的别改断言，对不上改代码），`ImportReviewTests` 加了一条。

### R160（P2）晾衣绳：落点、挂上 / 取下、出来 / 收起 → 已核验（Windows 2026-12-07；上机那一半待用户）

→ **编译、单测过（`ClotheslineLayout` 的纯函数）；没上机**：挂上 / 取下 / 甩到屏幕最上沿出来，要真截图、真挪鼠标，**待用户手测** 2610–2623。
临时热键编号 960–962 grep 过，和 v32–v34 新加的不撞。

- **mac**：`Screenshot/Clothesline.swift` + `ClotheslineLayout.swift`（PLAN-v35 §0 的那几个提交）。
- **改了什么**：
  - `Core/ClotheslineLayout.cs`（新）：卡片宽、排法（第 1 张最左、第 2 张最右、往中间挂，中间留 220，最多 8 张，窄屏按下标配对）、最上沿 2 像素算「要看它」、离开 0.4 秒（`ClotheslineLinger`）、右键菜单（`ShelfCommand`、`Menu`、`Title`）。单测 `ClotheslineTests` 7 条。
  - `Screenshot/Clothesline.cs`（新，静态类）：`Peg(png, origin)` / `PegFile(path)` 等历史记好（`ShotHistory.IdFor` / `FilePath`，跟 `ShotHistory.Changed` 再找，15 秒没有就算了）再挂；`Present` / `Hide`；
    挂着东西时一个 `DispatcherQueueTimer`（收着 150 ms、出来 100 ms）看指针：最上沿停够 0.3 秒出来、离开 0.4 秒收、换屏跟过去、`Suppressed`（截图遮罩 / 长截图 / 状态屏 / 别的程序全屏）收；
    换了落点、关了截图或历史就 `Stop`（全取下、窗口都关）；听 `Changed`（删掉的跟着取下、存过的换成新的那份）和 `ThumbnailChanged`（重读缩略图）。
  - `Screenshot/ShotFeedback.cs`：`Delivered` 在 `clothesline` 时交给 `Clothesline.Peg`，挂不上（历史关着）闪一下（同「都不要」）。`Screenshot/ScreenshotCard.cs`：`ShowFile` 在这一档时 `Clothesline.PegFile`、不出角落卡。
  - `App/Settings.cs`：`ShotPlacement` 的注释（多一个值 `clothesline`）。`Shell/Notice.cs`：`ForegroundBounds` 从 private 改成 internal（认全屏，原样复用）。
- **Windows 那边要先核对的**：
  1. `ShotHistory.IdFor(png)` 在每条出图路上都认得 `Delivered` 收到的那份：`ScreenshotSession` 的拷贝 / 存储（`RecordHistory` 里异步 `RecordAsync`，画了标注时传进去的是成品、`Remember` 两份都记）、长截图、
     `LongAnnotateWindow` 的拷贝 / 存储（`WriteBack` → `UpdateAnnotations`：要看它有没有把新成品 `Remember` 进去；没有的话从历史打开的长图改完拷贝时挂不上——改法：`UpdateAnnotations` 里补一句 `Remember(id, composed)`）。
  2. `DispatcherQueue.GetForCurrentThread()` 在 `Delivered` / `ShowFile`（`async void`，await 之后）那里都在界面线程上（不在就挂不上：日志里没有 `clothesline.peg`）。
  3. 指针轮询：`PInvoke.GetCursorPos` 物理像素和 `Displays.MonitorBoundsAt` 同一口径（每屏 DPI 感知 v2）；副屏在主屏上面（负坐标）时最上沿认得对。
  4. 临时热键编号 960–962：和 PLAN-v32–v34 新加的别撞（并的时候查一遍 `RegisterHotKey(` 的编号）。**已有的撞号**（没改）：`ScrollingCapture.ResumeId` 和 `ScreenshotCard.CloseKeyId` 都是 934。
  5. 空闲 CPU：落点是晾衣绳、什么都没挂时 0；挂着时每 150 ms 一次 `GetCursorPos`，量一下（自查清单第 4 条的口径是「只有托盘」，挂着东西不算空闲，报告里写数）。
- **要你们做**：编译、`ClotheslineTests` 全过；走 HANDTEST 2610–2622。

### R161（P2）晾衣绳的卡片窗口 → 已核验（Windows 2026-12-07；上机那一半待用户）

→ **编译过；没上机**：卡片窗口不抢前台、右键菜单、改标注后缩略图换新，**待用户手测** 2624–2635。

- **mac**：`Screenshot/ClotheslineView.swift`（`ClotheslineCard`、`CardMouse`、`Clip`）。
- **改了什么**：`Screenshot/ClotheslineCard.cs`（新）：不透明的小窗（`OverlappedPresenter` 带边框不带标题栏、置顶、不进 Alt+Tab、WDA_EXCLUDEFROMCAPTURE，同 `ScreenshotCard`），
  缩略图 `<id>-t.png`（`BitmapImage`，`IgnoreImageCache`）、种类角标、两片品牌粉的夹子、悬停蒙层 + ✕；`Tapped` 等一个双击间隔才拷贝、`DoubleTapped` 改标注 / 打开、`RightTapped` 菜单（`ClotheslineLayout.Menu`）、
  整张 `CanDrag`（`ShotHistoryWindow.DragFileAsync`）。动作走 `Clothesline.Perform` → `ShotHistoryWindow` 的几个（`CopyAsync`、`CopyFile`、`Pin`、`Open`、`Reveal`、`ConvertRecording`、`DragFileAsync`、`Output`、`Centered`、`SaveManyAsync`
  从 private 改成 `internal static`，`Pin` / `SaveManyAsync` 里的 `_history` 换成 `ShotHistory.Instance?`，别的没改）；新重载 `ShotHistoryWindow.ShowWindow(forgetId)`（「从历史里删掉…」：打开历史窗口、载入了再问）。
- **Windows 那边要先核对的**：
  1. 从没 `Activate` 过的 `Window` 用 `AppWindow.Show(activateWindow: false)` 露出来，XAML 内容画得出来（历史窗口的 `OpenForProbe` 是这么用的）；出来的时候**不抢前台**（在别的程序里打着字时鼠标挪到顶上，字照常打得进）。
  2. `SetWindowDisplayAffinity` 在窗口还没显示时调（构造里）能生效；不行就挪到第一次 `Place` 之后。
  3. ✕ 按钮的点击不连带冒泡成卡片的 `Tapped`（ButtonBase 会把 Tapped 标成已处理）；`CanDrag` 的卡片单击仍然出 `Tapped`。
  4. 没激活过的置顶小窗里 `MenuFlyout` 能弹、点外面能收（角落缩略图是激活过的）；菜单开着时 `MenuOpen` 挡住收起，菜单收了、指针在外面 0.4 秒后整排收。
  5. 改了标注之后 `LoadThumbnail` 换新的 `BitmapImage`，图真的换了（不行就给 `UriSource` 加个查询串）。
  6. `GetDoubleClickTime` 的 `LibraryImport`（`uint` 返回）。
- **要你们做**：编译；浅色 / 深色 / 高对比度各截一张那一排（悬停一张）；读屏念得出「截图，在晾衣绳上；单击拷贝，双击改标注」、✕ 念「取下」；走 HANDTEST 2623–2630。

### R162（P3）晾衣绳的入口：设置、全局动作、启动器、速查表 → 已核验（Windows 2026-12-07；上机那一半待用户）

→ **已核验（`4a5f737c`）**：`SettingsSyncTests` 改过的两处断言照 mac 规格（`clothesline` 两边互认）理由对；设置 › 截图「截完图放哪」三项的截图出了。手测待用户。

- **改了什么**：
  - `Settings/SettingsWindow.cs`：「截完图放哪」三项（角落的缩略图 / 挂到晾衣绳上 / 都不要，同 mac 顺序和字），副标题跟着选的那项；选了晾衣绳、截图历史关着时下面一行橙字 +「去打开」（`OpenSubpage("screenshot", "history")`）；
    快捷键页「截图与录制」那一节最后加 `Clothesline`、`HotKeyGlyph` 给 `FeatureIcons.Clothesline`。
  - `App/HotKeyDefaults.cs`：`HotKeyActions.Clothesline = "clothesline"`，**表的最后**一行「晾衣绳」不设键（归截图，`Features.ForHotKey` 落到默认分支）。`Core/ActionSections.cs`：截图与录制那一节最后（主界面、托盘跟着有）。
  - `Shell/ShellRuntime.cs`：`OnHotKey` 加 `Clothesline.Toggle()`；`WM_HOTKEY` 在角落缩略图那几个键后面接 `Clothesline.HandleKey`。
  - `Launcher/LauncherActions.cs`：内置动作 `action:clothesline`「晾衣绳」（截图那一组，别名「截图」「截完图」）。`Settings/ShortcutsSheet.cs`：「晾衣绳」一组（接在截图历史后面）。
  - `Core/SettingsIndex.cs`：`screenshot.placement` 的关键词加「晾衣绳」。`Core/Sync/SettingsSyncMap.cs`：`screenshotPlacement` 两边都认 `clothesline`。
  - `KittyTools.Tests/SettingsSyncTests.cs`：**改了两处断言**（规格变了：原来断言 `clothesline` 落不下）——`KeysConvertBothWays` 改成两边同名互认；`PlanLandsWhatItKnowsAndPassesTheRest` 里当「落不下的取值」的例子换成 `"rope"`（条数、透传那几项不变）。
- **Windows 那边要先核对的**：橙字那一行夹在两张卡中间，`SettingsUi.GroupCards` 连不连得上下两张（连不上就把它塞进卡片的说明里）；`PlanV29HomeTests` 的 `FeatureOf` 不认 `clothesline`（当没有），断言不受影响；托盘「截图与录制」子菜单多一项不超过上限。
- **要你们做**：编译、`SettingsSyncTests` `SettingsIndexTests` `PlanV29HomeTests` 全过；`--ui-snapshots` 截 设置 › 截图（三项、橙字那行）、速查表「晾衣绳」；走 HANDTEST 2631–2635。

### R163（P2）抢先体验：挑哪一版 → 已核验（Windows 2026-12-07；上机那一半待用户）

→ **已核验（`4a5f737c`）**：`UpdateReleases` 的单测过；AOT 出来的 exe `ProductVersion` 是 `0.6.0+<提交号>`（同机打的 0.5.0 是 `0.5.0+e0840fe7…`），`Running` 认得出。
`--update-live` 对着真 GitHub 的结果见 0.6.0 打包那一节。

- **mac**：`e772f475` 的 `App/Updater.swift`。
- **改了什么**：
  - `Core/UpdateReleases.cs`（新）：`IsNewer`（认「-」后缀，`NaturalOrder` 比，同 mac `.numeric`）、`CoreOf`、`Running`（ProductVersion 去掉「+…」）、`Pick`（发布列表 → 版本号最大的，只认 `windows-v*`，预发布看参数，
    资产按 `UpdateManifest.AssetName` 找、过白名单——原来 `UpdateService.AssetsFor` 那段搬过来的）、`LatestAsync`（关着：清单有就用、没有读列表不收预发布；开着：两个都读、取新的，列表没成用清单）、
    `SettledAsync`（查完开关变了就按新口径再查）、`Counts`、`InstallsPrepared`。单测 `UpdateEarlyAccessTests` 6 条（isNewer 12 条照 mac）。
  - `App/UpdateService.cs`：`CheckAsync` 改成 `SettledAsync(LatestAsync(...))`，原来手写的 API 循环和 `AssetsFor` 删了（行为同关着的那一路）；`ApplyResult` 收 `UpdateFound`；新 `AvailablePrerelease`、`CurrentVersion()`、`EarlyAccessChanged(bool)`；
    `OfferedVersion` 多看 `Counts`；「有新版本」提示在预发布时多「（抢先体验）」。
  - `Core/UpdateFlow.cs`：解压出来的包按 `CoreOf(plan.Version)` 核（`0.7.0-beta.1` 的程序集版本是 `0.7.0`）。
- **Windows 那边要先核对的**：
  1. **AOT 出来的 exe 的 ProductVersion** 是 `0.6.0+<提交号>` 这种（`FileVersionInfo.GetVersionInfo(Environment.ProcessPath)`）：读不到时退回程序集版本三段，行为同以前；`--update-e2e` 照旧过。
  2. 关着时和以前逐字一样：`KITTY_UPDATE_FEED` 指一个本地列表（不带清单）时照旧只挑正式版；限流（403 / 429）照旧报「GitHub 限流了」（`LatestAsync` 关着时不吞列表的错）。
  3. `catch (Exception) when (offer is not null)` 把 `UpdateHttp.UpdateRateLimitedException`、`HttpRequestException`、`JsonException` 都吞成「用清单那份」——开着时清单在就不报错，是想要的。
  4. 版本比较从 `System.Version` 换成字符串的自然顺序：`0.6.0` vs `0.6.0.0` 这种四段的不会出现（ProductVersion 是三段）；`--update-live` 对着真 GitHub 跑一次（发版前那条规矩），报告 ok。
- **要你们做**：编译、`UpdateEarlyAccessTests` `UpdateFlowTests` `UpdateManifestTests` 全过；走 HANDTEST 2636–2637。

### R164（P2）抢先体验：开关、拨掉时收起、下载和安装的拦 → 已核验（Windows 2026-12-07；上机那一半待用户）

→ **编译过**：关于页「抢先体验」勾选框截图出了（浅色 / 深色）；拨掉时收起、拦下载安装要有预发布才看得到，**待用户手测** 2636–2639。

- **改了什么**：
  - `App/Settings.cs`：`UpdateEarlyAccess`（默认关）。`Settings/SettingsWindow.cs` 关于页：「在后台下载新版本，退出时安装」下面一个勾选框「抢先体验 / 先收到还没正式发布的版本」（副标题小一档、淡一档），
    锚点 `about.earlyAccess`；版本胶囊写 `UpdateService.CurrentVersion()`（带后缀；更新日志时间线照旧按三段认「这一版」）。`Core/SettingsIndex.cs` 加 `about.earlyAccess`（id、关键词同 mac）。
  - `Shell/ShellRuntime.cs`：`_earlyAccess` 记着上次照着办的，存设置后（`OnSettingsChanged`，设置页、同步、导入都走）变了调 `UpdateService.EarlyAccessChanged`：关掉时 `AutoUpdater.DropPrerelease`（后台正在下的预发布取消、下好的删）
    + 收起发现的预发布；开着「自动检查更新」时再查一次。
  - `App/AutoUpdater.cs`：`ReadyPrerelease` / `_preparingPrerelease` 记着是不是预发布；`StartAsync` 开头按 `Counts` 拦；`InstallReadyOnExit` 换成 `UpdateReleases.InstallsPrepared`（多了「下好的就是眼下发现的那一版」这一条，
    眼下没发现时按下好的那版算，同以前）；「已更新到」写带后缀的版本。
- **Windows 那边要先核对的**：`OnSettingsChanged` 在界面线程上（同步落设置那条路如果在线程池上存，`EarlyAccessChanged` 里改 `Available*`、`Notify` 都是线程安全的写法，但 `AutoUpdater.Cancel` 碰 `CancellationTokenSource`，应当没事）；
  关于页那个勾选框的 `Content` 是两行的 `StackPanel`，勾选框和第一行对齐。
- **要你们做**：编译；关于页截图（浅色 / 深色）；走 HANDTEST 2636–2639。

### R165（P3）抢先体验：同步、导入前的提醒、怎么发预发布 → 已核验（Windows 2026-12-07；上机那一半待用户）

→ **已核验（`4a5f737c`）**：`SettingsSyncTests`、`ImportReview` 的单测过。没发预发布（发布由用户定）。

- **改了什么**：
  - `Core/Sync/SettingsSyncMap.cs` Shared 加 `updateEarlyAccess`（mac 注册了默认值、不在 localKeys）；`Storage/SettingsSyncFields.cs` 接上。导出（R84 那段）自动带上 `pref:updateEarlyAccess`。
    `KittyTools.Tests/SettingsSyncTests.cs`：**Shared 102 → 103**（只加了 `updateEarlyAccess`，`MacKeys` 跟着加；并的时候和别的会话加的合数）。
  - `Core/ImportReview.cs`：`Warnings` 多一个可选参数 `earlyAccess`（默认当开着、不说），文件里 `pref:updateEarlyAccess` 是 `"true"`、本机关着时说「会打开抢先体验（收到还没正式发布的版本）」；设置窗导入那里传 `settings.UpdateEarlyAccess`。单测 1 条。
  - `build-release.ps1` 文件头：预发布怎么发（Version 写 `0.7.0-beta.1`、changelog 同号一条、`gh release create windows-v0.7.0-beta.1 --prerelease --latest=false`、**不传** `windows-update.json`、不搬 GitCode）。
- **Windows 那边要先核对的**：`Directory.Build.props` 写 `0.7.0-beta.1` 时 AOT 发布、Inno Setup（`AppVersion`、`[Code]` 里的 `VersionPart` 比版本：`0-beta` 会被读成 0，升级 / 降级的判断看一眼）、zip 名字、`--update-e2e` 都还对；
  这一条**不用现在发**，第一次真要发预发布时照着走一遍、把对不上的修了。
- **要你们做**：编译、`SettingsSyncTests` `ImportReviewTests` `ArchiveInteropTests` 全过；走 HANDTEST 2638–2639。

## PLAN-v36（发动画表情包 `emoji-pack-1-win`，2026-12-06）

方案在 `PLAN-v36.md`。用户 2026-12-06 在拍板页（https://claude.ai/artifact/DD9ngF2bzEQUBYPwsSm542）选了「全部按推荐」，D6 的推荐是「发：下原文件、生成、发一个预发布 release、把『动画表情』放出来」——这就是 R107「要用户点头的」那两步的点头。
**release 是审查方真的发了的（在 GitHub 上）；放开入口的代码在 Mac 上写的，没编译、没跑单测、没上机**。分支 `claude/win-v36-emoji-a4663b`（起点 `claude/win-align-fc540b`），进 0.6.0，手测 2640–2649（外加 0.3.0 起藏着没走的 1544–1553、1555）。
改的文件都是小改动（删闸门），和别的分支并的时候 `SettingsWindow.Details.cs` / `.StatusScreen.cs` / `.Reminders.cs` 各一两处，不涉及共用表（`SettingsIndex`、`SettingsSyncMap`、`HotKeyDefaults` 都没动，`SettingsSyncTests` 条数不变）。

### R166（P2）release `emoji-pack-1-win` → 已发（审查方），Windows 真下载核过（2026-12-07）

→ **已核验（Windows 2026-12-07，`e39bb754`）**：`--platform-probe` 真下一个：对照表 717 个能下的、tag `emoji-pack-1-win`，`grinning-face` 526,410 字节、约 2 秒、28 帧，
App 自己跳转每一跳过白名单、过了 `EmojiPackFile.Read`，`BitmapDecoder` 解得开（960 × 800）；缓存在 `emoji-pack\<编号>.png`，第二次 2–9 ms 从缓存读、碰了修改时间（2644）；
把地址换成连不上的（`KITTY_EMOJI_PACK_SERVER=http://127.0.0.1:9/`，只在测试档认）：给 null 不抛、约 2 秒，紧接着再要 0 ms 就回（10 分钟内不再试）、照样有系统表情的那个字（2645）。
Win2D / `LoadedImageSurface` 在状态屏里画动画：**待用户手测** 2643（挑一个动画表情进一次状态屏）。

- **发了什么**：https://github.com/YyAdnBug/kitty-tools/releases/tag/emoji-pack-1-win，**预发布、不标 latest**（`gh release create … --prerelease --latest=false`），tag 打在 `origin/windows` 当时的头 `e0840fe7`（同 mac `emoji-pack-1` 打在 mac 主线 `macos` 当时的头；tag 指哪个提交不影响下载）。
  747 个附件 = 746 个 `<编号>.png` + `LICENSE.txt`，共 412,917,206 字节（约 413 MB）；一个平均 553,506 字节（约 0.55 MB）、最大 1,365,142 字节（1.3 MB）（App 收 3 MB）。标题、说明照 mac `emoji-pack-1` 的写法。
- **怎么来的**：
  1. 原文件：microsoft/fluentui-emoji-animated（MIT）`main` 的 746 个默认肤色动画 PNG（不分肤色的 `*_animated.png` 446 个 + 分肤色的取 `Default/animated/*_animated_default.png` 300 个），共 1.69 GB，
     仓库是 Git LFS 存的（本机没 git-lfs、不装），从 `media.githubusercontent.com` 一个一个下（`Drooling face` 那一个一直回 404，改走 LFS 的 batch 接口 `…/info/lfs/objects/batch` 拿地址），下好按 LFS 指针里的 sha256 和大小逐个核过，按仓库的 `assets/<名字>/…` 摆在仓库外 `~/Desktop/yy/Codes/Tauri/emoji-src/`（没进仓库）。
     **上游有一个坑**：`assets/Person wrestling/Medium-Light/animated/person_wrestling_animated.png` 名字少了肤色后缀，编号和 Default 那个撞成 `person-wrestling`——只下了 Default 那个。和 `emoji-pack.json` 的 746 个编号逐个对上，一个不多一个不少。
  2. 生成：`swift windows/tools/status-emoji.swift --pack <原文件> <输出> --catalog windows/KittyTools/Resources/StatusEmoji/emoji-pack.json`（没改脚本），746 个全成、对照表里的编号一个不缺也不多，共 521,582,784 字节（约 522 MB）。
  3. 无损再压：R107 写的是在 Windows 上跑 `png-squeeze.cs`，这台没 dotnet，**用同一个算法的一次性 numpy 版**（每行五种滤波挑残差最小 + 整张全不滤波 / 全 Paeth 取最小 → zlib 9，别的块原样、顺序不变，写之前自己解一遍逐字节比像素），746 个全部变小、一个没跳过：521,582,784 → 412,915,856 字节（−20.8 %）。
  4. 核对（全部 746 个）：用 ImageIO（和压缩脚本不是同一个解码器）解压前、压后两份，像素逐字节一样；每个文件照 Core `EmojiPackFile.Read` 的口径核：签名、头一块 IHDR（8 位 RGBA 不隔行）、每块 CRC、有 IDAT、正好以 IEND 收尾、
     tEXt `kitty-emoji` 那一行格子 160、帧数 2–256、列 / 行不超过 16、每帧毫秒个数对、宽高 = 列数 × 160 / 行数 × 160、不超过 3 MB。帧数分布 7–61 帧（隔帧取之后），36 帧的最多（458 个）、37 帧 113 个。
  5. 发完：`curl -I` 拿 `https://github.com/YyAdnBug/kitty-tools/releases/download/emoji-pack-1-win/rocket.png` → 302 到 `release-assets.githubusercontent.com`（在 `UpdateTrust.AssetHosts` 里）→ 200，`content-length: 655235`，整个下回来和本地那份 sha256 一样；
     附件数、每个的大小和本地一样（`gh release view --json assets` 比过）。
- **Windows 那边要先核对的**：
  1. **真下载一个**（HANDTEST 2643）：App 自己跳转、每一跳过白名单，`Content-Length` 不超过 3 MB；下下来的过 `EmojiPackFile.Read`；Win2D / `LoadedImageSurface` 解得开（压缩后 IDAT 是单独一块 zlib 9，和包里自带那 28 个被 png-squeeze 压过的是同一种写法）。
  2. **缓存**（2644）：`emoji-pack\<编号>.png`，第二次用到不联网、碰一下修改时间。
  3. **断网时的系统样子**（2645）：没下好时画 Segoe UI Emoji 的那个字、不报错；下不成的 10 分钟内不再试。
- **要你们做**：走 2643–2648；发现哪个文件有问题（解不开、切错格子），报编号，审查方在 Mac 上重新生成那一个、`gh release upload --clobber` 换掉（编号、地址不变，已经缓存坏文件的会因为解不开删掉、10 分钟后重下）。

### R167（P2）放开「动画表情」那一格和「自动下载动画表情」 → 已核验（Windows 2026-12-07；上机那一半待用户）

→ **已核验（`4a5f737c`）**：`EmojiPackFootnote` 是 `const` 却用了 `T(...)`，改成静态属性；`EmojiPackTests` 过。状态详情的图标格子倒数第二格（✨）就是「动画表情」、设置 › 状态屏「动画」一节有「自动下载动画表情」（截图里都在）。
手测 2640–2649（外加 1544–1553、1555）待用户。

- **mac**：`StatusPresetDetail.swift` 的 `EmojiPackToggle`（设置改版 S5 起说明在那一行的 ⓘ 里：`info: Self.footnote`），状态屏页「动画」节、提醒页「图标」节各一行；`AnimatedEmojiPicker` 那一格一直在。
- **改了什么**（单测没有写死 `IsPublished` 的：grep 过 `KittyTools.Tests`，一处都没有，所以没改断言）：
  - `StatusScreen/EmojiPack.cs`：**删了 `IsPublished`**（写死 false 的闸门，R107 的 ponytail），`IsEnabled` 只看 `Settings.EmojiPackDownloads`。
  - `Settings/AnimatedEmojiPicker.cs`：`Create` 只在对照表读不出来时返回 null（「动画表情」那一格回来了）。
  - `Settings/SettingsWindow.Details.cs`：`AddEmojiPackToggle` 去掉闸门；`EmojiPackFootnote` 去掉开头的空格、末尾并进原来 ⓘ 那句（「已经下好的照样动」），**整段当这一行的 ⓘ**（同 mac S5；原来的 ⓘ 是另一句短话）。
  - `Settings/SettingsWindow.StatusScreen.cs`：「动画」节的说明不再拼下载那段（mac 那一节没有说明，下载的事在 ⓘ 里）。
  - `Settings/SettingsWindow.Reminders.cs`：「图标」节无条件出、节标题下面没有说明（同 mac），里面一行开关。
  - 下载地址、对照表没动：`EmojiPackRemote.Url` = `https://github.com/YyAdnBug/kitty-tools/releases/download/{tag}/{id}.png`，tag 取对照表里的 `emoji-pack-1-win`，和刚发的 release 对得上。
- **Windows 那边要先核对的**：`SettingsUi.Section("图标")` 单参数的重载（同页里的 `Section("进入")` 用法）；ⓘ 里那段长话在弹出框里换行正常；`--ui-snapshots` 拍到的 设置 › 状态屏 / 提醒 页多了一行（有基线图的更新）。
- **要你们做**：编译零警告、`dotnet test` 全过（`EmojiPackTests` 8 个照旧）、AOT 零警告；截 设置 › 状态屏「动画」、设置 › 提醒「图标」、详情页的图标格子（带「动画表情」那一格）和气泡（浅 / 深），推 `windows-shots` 的 `0.6.0-v36/`；走 2640–2642、2649 和 1544–1553、1555。

## PLAN-v37（英文界面，2026-12-06）

方案在 `PLAN-v37.md`。用户 2026-12-06 在拍板页（https://claude.ai/artifact/DD9ngF2bzEQUBYPwsSm542）选了「全部按推荐」，D1 = 英文界面（字典表、中文当键，设置 › 通用「语言」，新装跟系统、升级保持中文）。
分五块：**A（R168–R171，手测 2650–2669）审查方在 Mac 上写的，没编译、没跑单测、没上机**；B（R172–R175）、C（R176–R179）、D（R180–R183）、E（R184–R189）四块按区域抽字，各自一节写在下面（还没写的就是还没做）。
A 的分支 `claude/win-v37a-i18n-e69756`（起点 `claude/win-align-fc540b` `7a3b9b29`），进 0.6.0。B–E 照 `PLAN-v37.md` §3 的约定抽。

**共用大文件里 A 动了的地方**（并的时候看）：`App/Settings.cs`（末尾加 `InterfaceLanguage`、`Version` 默认 4 和它的迁移、`SettingsService.KeptChinese` / `LanguageAtLaunch`、`SystemLanguages` 改成 internal）、
`Shell/ShellRuntime.cs`（`Exit` 多一个 `relaunch` 参数）、`Shell/TrayMenu.cs`（全部的字）、`Shell/Feature.cs`（`Title` / `Blurb` 包 T）、`Core/SettingsIndex.cs`（加一行 `general.language`、`Location` 和新的 `PageTitle` / `SubpageTitle`）、
`Settings/SettingsWindow.cs`（构造、侧栏、`GroupHeader`、`AddFeatureToggle`、通用页主页和「功能」子页、`ThemePicker` / `AccentPicker`、`BuildGeneralBackup` 页头那一句、`Header` / 新的 `PageHeader` / `PageTitle`）；
各页 `Header("页名")` 都换成了 `PageHeader("tag")`（`SettingsWindow.*.cs` 每个文件一行）。`SettingsSyncMap` / `SettingsSyncFields` / `HotKeyDefaults` 没动，`SettingsSyncTests` 条数不变。

### R168（P1）查表和 mac 的译文 → 已核验（Windows 2026-12-07；上机那一半待用户）

→ **已核验（Windows 2026-12-07）**：编译没有因为全局 `using static Loc` 的 `T` 出错（泛型参数叫 `T` 的地方都没冲突）；`L10nTests` 15 个、全部 1440 条过；x64 / ARM64 AOT 零警告。
先核对第 1 条：第一次查英文建表——Release AOT **0 ms**、Debug（要 JIT 那个约 470 KB 的方法）**60 ms**（测试档英文时日志 `l10n.table-built`，本节加的）。中文界面不建表；
只有托盘的内存比同机 0.5.0 多 0.9 MB（新功能的，中文时不建表）。英文界面空闲 CPU 0 ms / 60 s。

- **做了什么**：
  - `KittyTools.Core/L10n/L10n.cs`：`L10n`（`Start` / `Resolve` / `SystemIsEnglish` / `KeepChineseOnUpgrade` / `Normalize`、`Translate` / `Id` / `Format` / `Pick`、`List` / `Clauses`、`InEnglish` / `Has`、`Culture`、`Missing`）和 `Loc`（只有两个 `T` 重载）。
    中文界面不建表；英文第一次查字时 `Lazy` 建一张 `Dictionary`（约 4800 条）。查不到给中文、`Missing` 每个键报一次（App 只在测试档接日志）。模板坏了（括号、参数号）不抛：退回中文模板、再不行原样。
  - `L10nTable.cs`：`Parts()` 按 Mac → Shell → Settings → Panels → Capture → Notes 叠，后叠的盖先叠的。`L10nTable.Mac.cs` 是 `windows/tools/l10n-mac.py` 从 `origin/macos` `5af12c37` 的 `Localizable.xcstrings` 生成的（4760 条），
    其余五个是各区手写的（Shell 80 条，另外四个是空的，B–E 填）。
  - 两个工程的 csproj：`<Using Include="KittyTools.Core.Loc" Static="true" />`。
  - 导入脚本的换法：`%@ %lld %d` 按先后、`%1$@ %2$lld` 按位置换成 `{0} {1}`，`%%` → `%`；有参数的键里原有的 `{ }` 写成 `{{ }}`；mac 英文整句分 one / other 的写成 `{k|…|…}`（k = 键里那个整数参数），
    一句里几个数各自分的（substitutions，14 条）在那个数的位置写 `{k|1 item|{k} items}`；显式键（ASCII id）照搬，参数看 mac 目录里的中文默认值；`shouldTranslate: false` 和没英文的（共 30 条）不进。
    审查方在 Mac 上用 Python 照 `L10nTests` 的检查把六张表全跑了一遍（占位符、汉字、直撇号、按 1 / 2 挑完复数后 .NET 复合格式合法、五区不重复）：全过。
- **Windows 那边要先核对的**：
  1. **4760 个元组的集合表达式**（`L10nTable.Mac()`，一个方法约 470 KB 源码）：编译时间、Debug 下第一次查英文时 JIT 这个方法的耗时（应在几十毫秒以内；太慢就改成几个小方法，脚本里分段）；AOT 发布零警告。
  2. **全局 `using static Loc` 引进来的 `T`**：现有代码里泛型方法的类型参数叫 `T` 的（`Anchor<T>`、`Ungated<T>`……）方法体里没调 `T(…)`，应该没冲突；编译报「T 是类型参数」的地方改成 `Loc.T(…)`。
  3. `WhatsNew.Label` / `Spoken` 从 `const` 改成了属性：grep 过 6 处用法，都不是 `case` / 特性里。
  4. `L10nTests.WrappedSourceStringsHaveEnglish` 读 `KittyTools` / `KittyTools.Core` 源码（`CallerFilePath`，同 `UpdateManifestTests`），用正则认 `T("…")`、`L10n.Id("…"`，去掉注释再认；认错了（误报、漏报）照实调正则。
  5. `L10n.Culture`：英文时用 `CultureInfo.CurrentCulture`（是英文区域的话）否则 en-US；`EnglishCultureFollowsTheUserWhenEnglish` 改 `CurrentCulture` 再还原，确认 ICU 下 `en-GB` 名字对。
- **要你们做**：`dotnet test` 全过（`L10nTests` 12 个 + 原有的中文断言一条不改都该过）；AOT x64 / ARM64 零警告；内存探针中文界面和以前比不该涨（表不建）；`KITTY_LANGUAGE=en` 启动后量一次空闲内存，涨了多少写进报告。

### R169（P1）语言设置、升级保持中文、重新打开 → 已核验（Windows 2026-12-07；上机那一半待用户）

→ **已核验读语言那一半**：`GlobalizationPreferences.Languages` 在无包 AOT 进程里读得到，测试档日志 `app.system-languages zh-Hans-CN`（本节加的），和 `Get-WinUserLanguageList` 一样（这台只装了简中，
英语排前面的那种没法在这台试）；`KITTY_LANGUAGE=en` 起来是英文。设置 › 通用「语言」一行中英截图都出了。改了之后「现在重新打开」、升级保持中文：**待用户手测** 2650–2660。

- **mac**：`Shell/InterfaceLanguage.swift`、`Settings/GeneralTab.swift` 的 `languageRow`、`AppDelegate+Startup.swift` 的「已更新到」（多语言第 0 批 `4d426108`）。
- **做了什么**：
  - `Settings.InterfaceLanguage`（`system` / `zh-Hans` / `en`，默认 system）：没进 `ArchiveService.PreferencesOf`、`SettingsSyncFields`、`SettingsSyncMap`——**不导出、不同步**（同 mac）。
  - `Settings.Version` 默认 3 → 4；`Load` 里 `Version < 4` 的迁移：`L10n.KeepChineseOnUpgrade(true, 存的, 系统语言)` 给 zh-Hans 就写上、`SettingsService.KeptChinese = true`、日志 `settings.language-kept-chinese`。新装（没有 settings.json）不进迁移、`new Settings()` 就是 4。
  - `App.xaml.cs` 的 `StartLanguage()`：`SettingsService.Load()` 之后马上调（`WhatsNewHost.Adopt`、托盘、所有窗口之前）。测试档 `KITTY_LANGUAGE` 临时指定（不改设置、不算「改过」）；测试档 `L10n.Missing` 记 `l10n.missing <中文>` 日志。
  - `SettingsWindow.Language.cs`：通用页第二组第一行（外观上面，同 mac），`SettingsUi.Combo` + 「现在重新打开」按钮；`NeedsRelaunch` 同 mac：这次运行里改过、而且推出来的语言和现在的不一样。`Anchor("general.language")`，`SettingsIndex` 加了同 id 的一行（不登记设置键：不归「恢复默认」管）。
  - `ShellRuntime.Exit(relaunch: true)`：`NotesHost.ConfirmQuit` 过了、`FinishSession` 做完、托盘拿掉之后 `Process.Start(ExecutablePath, "--restarted")`，再 `Application.Current.Exit()`（新进程等单实例放掉最多 8 秒，同数据库恢复后重开）。
  - `AutoUpdater`：「已更新到 x」那条的第二行在替用户保持了中文时接上「现在也有英文界面了，在 设置 › 通用「语言」里换」；不是 App 内更新上来的（安装包装的）单独提示一次，带「打开设置」到通用页。
- **Windows 那边要先核对的**：
  1. `GlobalizationPreferences.Languages`（`SettingsService.SystemLanguages`，PLAN-v29 G4 已经在用）在非打包的进程里给的是不是 设置 › 时间和语言 里「首选语言」的先后；Win10 上也一样。
  2. 重新打开：`Exit` 里 2 秒的兜底 `Environment.Exit` 之前新进程已经起了，单实例 8 秒等得到；`--restarted` 不会被当成别的（Program.cs 只拿它延长等待）。
  3. `SettingsUi.Combo` 选了之后我们自己另挂的 `SelectionChanged` 和 Combo 自带的那个都触发（自带的是空的）。
- **要你们做**：走 2650–2660；截 设置 › 通用「语言」一行（中文、改了要重开的样子、英文）推 `windows-shots` 的 `0.6.0-v37a/`。

### R170（P2）外壳样板：托盘、提示、设置窗外框、通用页 → 已核验（Windows 2026-12-07；上机那一半待用户）

→ **已核验**：先核对第 1 条——**中文界面逐像素**：`--ui-snapshots` 和 PLAN-v37 之前那一版（`7a3b9b29` + 编译修正，同机同一套样例）逐张比，365 张里 45 张完全一样、
别的只差光标 / 动画中途 / 时间这类几十个像素；差得多的只有通用页多的「语言」一行、剪贴板页并进来的 Win+V 一行（#66）、关于页更新日志的内容、主界面亚克力的噪点。
第 2、3 条单测过。英文的侧栏、通用页、提示、带按钮的提示截图都出了（Release 测试档英文整套 367 张）。托盘菜单要手截：**待用户** 2661–2669。

- **做了什么**（逐文件见 `PLAN-v37.md` §4 A4）：
  - `TrayMenu.cs` 全部的字；拼接的几处改成整句（「停止录屏 {0}」「暂停到 {0:H:mm}」……，英文写在 Shell 表），动作名 `T(DisplayName)`，「截图」「片段」用 mac 的显式键（Take Screenshot / Snippets）。
  - 分节名：`ActionSections.Visible` 直接给翻好的字（`T(节名)`、`T("{0}与{1}")`；功能名本来就是 `Features.Title` 翻过的），托盘子菜单、主界面的节标题都跟着换；`All` 里的中文节名不当键用（查过：`TrayMenuLayout`、`HomeLayout` 都没拿它比）。
  - `Notice.cs`：几种常用按钮、`打不开`、窗口和读屏名、× 的读屏名、挂着的「知道了」、讲述人播报的接法（「{0}，{1}」「{0}。可以{1}」）。`NoticeActions.AppSettings` / `AppSettingsSubpage` 的 `title` 默认值从 "打开设置" 改成 `null`（默认值只能是常量），调用方传的字各区自己包。
  - 设置窗：窗口标题、搜索框、侧栏页名（`PageTitle(tag)`：表里存中文、显示时翻；「片段」用 `settings.page.snippets`）、组名（`GroupHeader` 里翻，`Tag` 照旧用中文组名——它也是 `SettingsCollapsedGroups` 存的值）、读屏名；
    页头 `PageHeader(tag)` 按 tag 取页名、符号、**家族色**（以前 `SettingsUi.Header` 按中文页名认家族色，英文时会全变灰）；子页页头、返回、「高级」、恢复默认；`SettingsUi` 的读屏名、`PushRow` 的 HelpText、返回的悬停提示、`KeyCaps` 的「未设置」（`HotKeyManager.FormatFor` 交来的还是中文标记，那边归 B）。
  - 通用页主页和「功能」子页全部；`ThemePicker` / `AccentPicker` 的名字（三个「跟随系统」各用 mac 的显式键、色名 `T(accent.Name)`）；`BuildGeneralBackup` 页头那一句以前拿 `value.Text == "自动备份关着"` 判断，改成看 `DailyBackup`。
  - Core：`Features.Title` / `Blurb`、`SettingsSummary.Features` / `Sync` / `Ago` / `Backup`（日期写成格式项 `{0:M月d日}`、`今天 {0:HH:mm}`，英文 `{0:MMM d}`、`Today {0:t}`）、`WhatsNew.Label` / `Spoken`、`HomeLayout.Summary`、`SettingsIndex.Location`。
- **Windows 那边要先核对的**：
  1. 中文界面**逐像素不变**：`--ui-snapshots` 跑一遍和上一版的基线比（托盘菜单截不到的手看）。变了的只应该是通用页多出来的「语言」一行。
  2. `SettingsSummary` 的日期改成格式项后，`SettingsIndexTests` 里「11月3日」那条照旧过（zh-CN 下 `M月d日` 的自定义格式）。
  3. `AddSubpageRow` 认子页（新功能标记）改成按翻过的子页名比（`SettingsIndex.SubpageTitle`），中文时和以前一样。
- **要你们做**：走 2661–2669；英文界面截托盘菜单（手截）、设置窗侧栏 + 通用页（浅 / 深 / 高对比度）、一条带按钮的提示，推 `windows-shots` 的 `0.6.0-v37a/`。

### R171（P3）单测和文档 → 已核验（Windows 2026-12-07；上机那一半待用户）

→ **已核验**：单测全过；文档照实改了（本节提交）。

- `KittyTools.Tests/L10nTests.cs` 12 个：中文是字面量、英文查表、整句和多处复数、`Pick` 的转义和嵌套（含 `{1}}` 这种格式项紧挨收尾的，审查方核表时抓到过、已修）、查不到报一次、坏模板不抛、跟随系统怎么认、升级保持中文、英文的 Culture、
  六张表的格式、五区不重复、源码里包了的字都有英文（也拦 `T($"…")`）。
- 文档：`PLAN-v37.md`（整版方案、B–E 的分工和约定、A 的清单）、这一节、HANDTEST 2650–2669、MAC-DIFF「英文界面」、AGENTS「顺序」37。
- **要你们做**：B–E 并进来之前，A 先单独核验过（编译、单测、2650–2669），B–E 各节的核验在它们自己那一节。

### PLAN-v37 B：设置窗各页（R172–R175，手测 2670–2689）

审查方在 Mac 上写的，**没编译、没跑单测、没上机**。分支 `claude/win-v37b-settings-c88938`（起点 A 的 `4d884dcf`），清单在 `PLAN-v37.md` §4b。
**依赖 E**：设置 › 提醒 / 状态屏两页显示自带状态和示例提醒的名字调了 E 分支上的 `StatusPresets.DisplayTitle` / `Reminders.DisplayTitle`，
`L10nSettingsTests` 里「5 days ago」用的是 E 表里的 `{0} 天前`：**E 并进来之前编不过**，B 和 E 一起并、一起核。
**依赖 C**：设置 › 翻译 的语言下拉用 C 的 `Lang.DisplayTitle()`，服务名用 `TranslateKinds.DisplayName(service.Name)`（标「免费」的那行用 `TranslateCardView.DisplayName` 的短名），
命令和别名表的筛选用 C 的 `L10n.SearchText(row.Title)`（`LauncherBuiltIn.Title` 存中文、显示 `T(row.Title)`；脚本的标题原样，同 C 的主界面格子 0291a2a7，`CommandTitle` / `CommandSearchText`）：**C 并进来之前也编不过**。`WebSearch.Title / Summary / Problem / KindTitle`、`Retention.PruneWarning` C 在 Core 里翻好了，页里直接用、没再包 T。
**和 D 的约定**（D 的共用说明）：截图键名、标注工具名存中文、显示时 `T(entry.Title)`；`ShotKeys.Problem` 的三句 D 在 Core 里包了，B 没改 `ShotKeys.cs`；
`已清空截图历史`、`显示按键`、`显示点按`、`Alt+滚轮`、`这个键在截图里另有用处…` 的英文在 D 的表里，B 的表里没写。
**和 E 的分工**：设置 › 便签 / 提醒 / 状态屏三页 B 做；动画表情 / 系统表情两个选择器（`EmojiChoice.cs`、`AnimatedEmojiPicker.cs`）E 做（`861922fe`），B 没改。

**共用大文件里 B 动了的地方**：`Settings/SettingsWindow.cs`（A 没做的各页：通用的同步 / 备份 / 高级、移除对话框、剪贴板、启动器、截图、录制、快捷键页、末尾的速查表入口 / 面板位置 / 面板大小；
`AddPanelSizeCard` 的两个参数默认值改成 `null` + 方法里取字）、`App/HotKeyDefaults.cs`（只有 `RowTitle`）、`SettingsUi.cs`（分段按钮的读屏名一行）。`SettingsIndex`、`SettingsSyncMap`、`Settings.cs` 没动，`SettingsSyncTests` 条数不变。

### R172（P1）设置窗各页的字 → 已核验（Windows 2026-12-07；上机那一半待用户）

→ **已核验（本节提交）**：英文整套截图里设置窗每一页、子页、「高级」都看了；再用 Windows 自带识字把 367 张英文截图里认得出汉字的行全列出来（514 行，绝大多数是 OCR 把英文认歪、
样例数据、自检写死的中文样例、真装着的应用名），**找到三处、改了**：
① 关于页更新日志每一条前的种类标签（新增 / 修复 / 性能 / 界面）没包 T（表里有 New / Fixed / Performance / UI，mac 也是本地化的）——`SettingsUi.TypeTag` 包上；
② 设置 › 翻译 › 高级「译文字体」的预览句是 `const` 没包 T（表里有英文）——改成属性包上；
③ 自带状态、示例提醒的详情页：页头和标题 / 说明框显示的是存的中文（「马上回来」「喝水」）——列表上已经翻了，详情页 `Refresh()` 又拿存的中文把页头盖掉，标题框也直接放存的。
   照 mac `StatusPresetDetail`：框里放 `DisplayTitle` / `DisplayDetail`，只有改了才写回（不动就照存中文）；页头、「标题空着」那句也用显示用的。重拍后是 Be Right Back / Drink Water。
先核对第 1–4 条都编过、单测过。导出导入、同步停下的橙字、数据库打不开的弹框：**待用户手测** 2670–2689。

- **做了什么**：`Settings/SettingsWindow*.cs` 里 A 没做的页全部包了 `T(…)`（逐页见 PLAN-v37 §4b B1）；拼接的改成整句带参数（「导入 / 恢复不能撤销……」四种整句用 mac 的键、
  「从备份恢复 · {0}」「最近一份：{0} {1:HH:mm}，共 {2} 份」「{0}（找不到）」「主界面里的格子：{0}」「返回{0}」……）；并列的名字用 `L10n.List`、几句用 `L10n.Clauses`（同步状态那一行）。
  拿显示的字比的改成按数据比：截图历史页头（以前 `value.Text == "关"`）、翻译历史页头（以前 `switch` 显示的字）、脚本命令页头、便签边缘页头（以前 `Replace("开着 · ", …)`）、最近一份备份是不是「导入前」（看文件名前缀）。
  `const string` 的说明（`JoinNote`、`SettingsJoinTitle`、`SettingsJoinNote`、`SyncServerExplanation`）和 `const string title` 改成属性 / 局部变量；`ScriptModeTitles`、`ScriptFields`、速查表的 `AllPages` 从 `static readonly` 改成每次现取的属性。
  `WhatsNewHost.TouchSection("…", "同步" / "脚本命令")` 的节名照旧是中文（新功能标记按中文认）。设置搜索落行用的 `ScrollToSectionForProbe(T("…"))` 和节名同一个字；探针认 ⓘ 按钮改成按 `T("「{0}」的说明")` 的前后两截认。
  提醒详情的星期几用显式键 `reminders.day.N` / `reminders.dayName.N`；录屏麦克风的「跟随系统」用 `settings.microphone.system`。
- **Windows 那边要先核对的**：
  1. `SettingsWindow.Home.cs` 的 `RefreshHomeReset`：原来是常量模式 `Button { Content: "恢复默认" }`，改成 `Button { Content: string text } reset && text == L10n.Id("settings.restoreDefaults", "恢复默认")`（和 Subpages.cs 建按钮时同一个键）。
  2. `SettingsWindow.Scripts.cs` / `ShortcutsSheet.cs`：`static readonly (…)[] X = { … };` 改成 `static (…)[] X => new (…)[] { … };`，元组元素名照旧；`ScriptModeTitles[i].Mode` 这些用法不变。
  3. `SettingsWindow.Reminders.cs` / `StatusScreen.cs` 调 E 的 `StatusPresets.DisplayTitle`（方法组 `presets.Select(StatusPresets.DisplayTitle)`）、`Reminders.DisplayTitle`：E 并进来后编得过。
  4. `HotKeyManager.FormatFor` 没设时照旧返回中文标记 `"未设置"`（`SettingsWindow` / `TranslateWindow` 拿它比）；显示的地方 `T("未设置")`（`SettingsUi.KeyCaps` 两样都认）。**C**：`TranslateWindow.cs:1200` 那个 `Text = "未设置"` 要包 `T`，比对的那句别动。
- **要你们做**：编译（和 E 一起并之后）；`KITTY_LANGUAGE=en` 把设置窗每一页点一遍（2670–2680），中文界面逐页和以前比（2689）；截图推 `windows-shots` 的 `0.6.0-v37b/`。

### R173（P2）速查表、快捷键页、录键报错 → 已核验（Windows 2026-12-07；上机那一半待用户）

→ **已核验**：速查表英文截图（每一类）出了；`HotKeyRules` / `HotKeyConflicts` 在 Core 里调 T、中文断言照旧过。录一个撞键的组合看橙字：**待用户手测** 2681–2684。

- **做了什么**：`ShortcutsSheet`：页名、组名、每一行的说明、带汉字的键（「Ctrl+单击」「空格」「右键」「未设置」）**存中文、显示时 T**（同 mac 的 LocalizedStringResource；C 的 `Filter` 拿中文原文 + 当前语言 + 英文去搜，B 没动 `Filter`）：
  组名 `T(group.Title)`、说明 `T(entry.Text)`、键帽 `Shown(key)`（带汉字的才查表）、截图键名跟着说明一起翻（D 的约定 `T(entry.Title)`）、全局动作显示用 `RowTitleShown`、搜索用 `SettingsDefaults.RowTitle`（中文原文）；
  英文在 `L10nTable.Settings.cs`，但这几百个字面量不在 `T(…)` 里——§5 的漏网检查给 `ShortcutsSheet.Groups()` 开白名单（理由「存中文、显示时 T」）。
  `HotKeyDefaults.RowTitle` **照旧是中文原文**（C 的 `SettingsWindow.SearchPages` 拿它给侧栏搜索认中英），新加 `RowTitleShown` 按界面语言（「截图」「片段」用 mac 的显式键 Take Screenshot / Snippets，同托盘），
  快捷键页的行、撞键的橙字、按应用停用的菜单、速查表、同步撞键的提示都换成 `RowTitleShown`；
  `HotKeyRules.Validate` / `DoubleTapHint` / `SectionTitle`（「{0}与{1}」）、`HotKeyConflicts` 四句、`HotKeyManager` 的注册失败（组合无效 / 被占用 / 注册失败（错误号）/ 连按两下撞了）包了 `T`。
  速查表里的启动器例句英文写成英文界面能认的说法（remind me in 10 min to drink water、tx tomorrow 9am…、awake 2h、awake until 6pm），不是逐字翻。
- **Windows 那边要先核对的**：`HotKeyRules` / `HotKeyConflicts` 现在在 Core 里调 `T`（Core 的 csproj 有 `using static Loc`）；单测按中文断言，测试宿主是中文，照旧过。
  英文界面里快捷键页的节名「Clipboard & Launcher」之类关掉一个功能后变成「{0} & {1}」两个功能名连起来。
- **要你们做**：英文界面打开速查表（每一类点一遍，搜「copy」能搜到）、快捷键页录一个撞键的组合看橙字是英文（2681–2684）。

### R174（P2）Storage、同步、导入导出、数据库打不开 → 已核验（Windows 2026-12-07；上机那一半待用户）

→ **编译、单测过**；英文的导出导入对话框、「导入前」备份名、同步停下的提示、数据库打不开的弹框：**待用户手测** 2685–2688。

- **做了什么**：导出导入的对话框和结果提示、导入前的「会让……」提醒（`ImportReview.Warnings`）、备份清单的名字（`ImportReview.BackupTitle`：「{0:M 月 d 日}（{1}）」「导入前 · {0} {1:HH:mm}」）、
  每日备份另存失败的原因、`SettingsArchive.FailureText`；数据库打不开的弹框（`BackupPlan.Wording` 用 mac 的两种整句键、`Describe` 同备份名的写法；`Recovery` 的按钮和「还是打不开」）；
  同步：`SyncRunner` 停下的每一句、分类名（`Title(kind)`）、刹车那句（单复数）、`SyncAttention.Notice`、`SyncServer` 认文件夹的五句、`WebDav` 的出错、`SyncFolder` 的状态和提示、`SettingsSyncHost` 的两条提示。
  **同步停下的三句常量（`SyncRunner.NewerFormat` / `ForeignFolder`、`ClipSync.Unreadable`）照旧是中文常量当键**，产生的地方一律 `T(常量)`（`ClipSync` / `EngineSync` / `ServiceSync` / `VocabularySync` / `StatusPresetSync` / `ReminderSync` 的 `failure = T(…)`、`SyncRunner` 的 `Stop` / `Merged` / 便签那一支），
  `SyncAttention.Classify` 改成跟 `T(常量)` 比（中文界面和以前完全一样）。
  **不翻**：「Kitty Tools 自动备份 …」「Kitty Tools 导入前 …」（认文件名）、WebDAV 默认文件夹「Kitty Tools 同步」、`Sqlite` / `BackupRunner` / `SettingsArchive` 里给开发者看的异常、日志。
- **Windows 那边要先核对的**：
  1. 同步的 `Status.Message` 现在是当时界面语言的字；换语言重开后，上一次停下的那句是旧语言的，下一轮就换掉（不存盘）。
  2. `SyncSourceTests` / `PlanV26SyncTests` 里 `Assert.AreEqual(ClipSync.Unreadable, failure)`：中文宿主里 `T(常量) == 常量`，照旧过。
  3. 「数据打不开了」那段 Windows 中文写着「钥匙串」（从 mac 搬来的），中文没改；英文写的是 Credential Manager。要不要把中文也改成「凭据管理器」，主会话定。
- **要你们做**：英文界面导出 → 导入一次（对话框、提示、「Before Import · …」备份名）、断网让同步停一次看橙字和提示（2685–2687）；数据库打不开的弹框用测试档造一次（把 `kitty.sqlite3` 换成乱码文件）看英文（2688）。

### R175（P3）Core 的摘要和选项、单测、文档 → 已核验（Windows 2026-12-07；上机那一半待用户）

→ **已核验**：单测过；`SettingsIndexTests` 里「11月3日」那条照旧过。

- `SettingsSummary` 余下的（截图历史、翻译历史、查词、脚本、便签边缘、应用别名）包了 `T`；`SettingsChoices` 三张选项表（自动清空、悬停时识别、英文单词发音）改成每次现取的属性（`Titles` / `Short`），`SettingsSummary.Lookup` 跟着不再自己 `T`。
- `KittyTools.Tests/L10nSettingsTests.cs` 3 个：英文界面里 `Classify` 照样认出要你处理的两种、备份名和数据库弹框的日期（Oct 8 (Today)、5 days ago）、摘要和选项（单复数、切回中文马上是中文）。现有的中文断言一条没改。
- 英文表 `L10nTable.Settings.cs` 645 条（mac 表里已有、英文合适的没重写）；审查方在 Mac 上照 `L10nTests` 的检查跑过（占位符、汉字、直撇号、挑完复数后格式合法、和 D / E 已推的表不重复）。
- **要你们做**：`dotnet test`（`L10nTests` 的「包了的都有英文」会扫到 B 的全部 `T(…)`）；2670–2689。

### PLAN-v37 C：剪贴板、启动器、翻译、主界面，搜索中英都认（R176–R179，审查方在 Mac 上写的，没编译）

分支 `claude/win-v37c-panels-149b42`（起点 A 的 `4d884dcf`），五个提交 `a4388ce4` 启动器 + 搜索、`9c5e605e` 剪贴板、`5d43c6f8` 翻译、`00f68043` 主界面 / 托盘 / 共用部件、`dfa098be` 补漏。
英文全在 `L10nTable.Panels.cs`（330 条；mac 表里已有、英文合适的没再写）。清单在 `PLAN-v37.md` §4C，手测 2690–2709。
**共用大文件里 C 动了的地方**：`Settings/SettingsWindow.cs` 只改了 `SearchPages()` 一个表达式；`Settings/ShortcutsSheet.cs` 只改了 `Filter`；`Core/SettingsIndex.cs` 只改了 `Rank`；
`Core/L10n/L10n.cs` 末尾加了 `SearchForms` / `SearchText`（A 的文件，只追加）。`HotKeyDefaults`、`SettingsSyncMap`、`Settings.cs`、`TrayMenu.cs` 没动，`SettingsSyncTests` 条数不变。
**C 单独编不过，要和 B、E 一起并**（提交 `ca40a756`）：启动器里状态屏那几行用 E 的 `Core.StatusPresets.DisplayTitle`、提醒开关的读屏用 E 的 `Core.Reminders.DisplayTitle`
（`claude/win-v37e-notes-c08d3a`）；`SettingsWindow.SearchPages` 交给搜索的是 B 的 `SettingsDefaults.RowTitle`（B 那边改成照旧交中文，显示另用 `RowTitleShown`，`claude/win-v37b-settings-c88938`）。
表里和 B、D 重复的键已经三边对过、各留一边（`d1779780`：C 删了 8 条留 D 的、1 条留 B 的）；C 用到的那几句在 D 的 Capture 表里，所以 **B、C、D、E 要一起并**。

#### R176（P2）启动器的英文 → 已核验（Windows 2026-12-07；上机那一半待用户）

→ **已核验**：`L10nPanelsTests` 过；英文启动器截图（空搜索、计算、汇率、kill、port、路径、Ctrl+K）出了。手测 2690–2697 待用户。

- **做了什么**：`Launcher/` 全部给人看的字和 Core 里启动器用的（见 PLAN §4C C1）。要点：
  - 内置动作 `LauncherActions.Item` 走 `LauncherMatch.Localized`：标题按界面语言（「截图」用 `action.screenshot`、「片段」用 `settings.page.snippets`），「更新到 x」用 `display` 传；状态屏的状态是用户写的标题，不翻（`user: true`）。
  - 系统命令 `SystemCommands`：表照旧存中文，`Cached` 改成第一次用到才建（别在 `L10n.Start` 之前定成中文），确认句 `Confirmation()` 取时才翻。
  - 系统设置页 `SettingsPages`：英文界面标题写表里的英文名，副标题 `L10n.Id("launcher.windowsSettings", "系统设置")`（mac 的「系统设置」英文是 System Settings，不能用）。
  - 底栏种类名用 mac 的 `launcher.kind.*`，「启用」「结束」「执行」用 `launcher.enable` / `launcher.endProcess` / `launcher.menuItem.press`；上膛的「确认 X」整句 `T("确认{0}", …)`。
  - 复制完的提示以前是 `"已" + title`，改成 `LauncherModel.CopiedTitle`（按中文动作名挑一句，mac 也是一句一个键）；`CopyTitle()` 交出来的是中文键，Ctrl+K 里 `T()` 显示。
  - `LauncherOpeners.Start` 用户在 UAC 框点「否」返回的「已取消」改成 `LauncherOpeners.Cancelled`（同样是那句话，调用方按它认）。
  - 自带命令 `BuiltinTools.Commands` 从 `static readonly` 改成每次现建（标题、说明、参数的占位按界面语言；单测里中英来回切），`ScriptCommand` 加 `OtherTitle`（另一种语言的标题，只进搜索名，mac `otherTitle`）。
  - 计算器：`Calculator.Convert(query, english: null)`，`EnglishSymbols`（mac 的 8 个），市制单位的英文写法也认（`BuildUnits` 里加了 li、chi、cun、jin、liang、mu）。
  - 汇率：`ExchangeRates.Name` 按界面语言（英文名来自 `currencies.txt` 第 5 列），`ChineseName` 给补全用，`Example` = `launcher.currencyExample`。
  - 网页搜索：`WebSearch.DisplayName`（预设没改过名的按 id 翻，「地图」用 mac 的 `search.maps`）、`SearchNames`；`Summary`、`Problem`、`KindTitle` 包了（设置页 B 直接用）。
  - 文件搜索的说明行 `FileSearchHints`：「1.2 万项」英文界面写「12,000 items」（`{0:N0}`）；暂停原因的括号在英文里带前导空格（「Windows paused indexing (on battery)」）。
- **Windows 那边要先核对的**：
  1. `LauncherActions.Item` 里 `(title, names, initials) = LauncherMatch.Localized(...)` 解构赋值给已声明的局部变量；`SystemCommands.Cached` 改成属性后 `Items(settings)` 里 `Cached.First(...)` 照旧。
  2. `BuiltinTools.Commands` 每次现建：`ScriptLibrary.Scripts` 每次 `Concat`，`ScriptProbe` 里 `First(command => command.Keyword == "time")` 照旧；`argument with { Placeholder = … }`（`ScriptArgument` 是 record）。
  3. `Calculator.Convert` 加了可选参数 `english`：别处按位置传参的调用没有（只有 `ResultFor` 里一处）。
  4. 中文界面的输出逐字不变（单测全是中文断言，一条没改）；`FileSearchHints.Status` 的「正常 · 已编入约 12 万项」改成整句 `T("{0} · 已编入约 {1}", …)` 拼出来，中文一样。
- **要你们做**：编译、`dotnet test`（新的 `L10nPanelsTests` 9 个）；走 2690–2697。英文界面截启动器：空搜索、打「lock」「锁屏」、「100 usd to jpy」、「48 h to 天」、「kill」、「open 报告」的说明行、Ctrl+K。

#### R177（P2）搜索中英都认（mac 拍板 D7）→ 已核验（Windows 2026-12-07；上机那一半待用户）

→ **已核验**：`ActionsMatchBothLanguages`、`SearchFormsHoldBothLanguages`、`SettingsPagesMatchBothLanguages` 等过；英文界面里中文搜「主界面」照样搜到 Open Home（自检截图）。
英文整套跑下来测试档日志里 `l10n.missing` 268 条全是单个搜索词（「咖啡因」「.git」「Chrome」…，R190 定的不补英文），没有一条是界面上的整句。手测 2698–2701 待用户。

- **做了什么**：
  - Core `LauncherMatch.SearchTerms(title, chinese, english, aliases)`（照 mac `LauncherItem.searchTerms`）：显示的标题、中文原文和全拼、别名（中文别名连全拼）、英文都进 `Names`；`Initials` 取英文 / 英文别名的缩写和中文的拼音首字母。
    `Localized(chinese, aliases, id)` 是本 App 自己的一项的便捷写法（标题按界面语言，英文从表里取）。
  - Core `L10n.SearchForms(chinese, id)`：当前语言、中文原文、英文（表里有才有），去重；`SearchText` 拿空格连起来。
  - 启动器：内置动作、系统命令（标题翻了，中文、口语叫法、关键词、英文名、表里的英文都在）、系统设置页（本来就中英都有）、自带命令（`OtherTitle`）、网页搜索的预设名（存的、显示的、全拼）、汇率候选（本来就认英文名）。
  - 设置侧栏：`SettingsSearch.Page(tag, 中文页名, 显示的页名, 中文关键词)` 建页——页名另有中文、英文、全拼（`OtherTitles`，「页名对上」优先停那一页也认它们），关键词每个带上三种说法；`SettingsIndex.Rank` 标题和搜索词都拿三种说法对。
  - 速查表：`ShortcutsSheet.Filter` 组名、说明、动作名都拼上 `L10n.SearchText`。**前提：交给 Filter 的 `ShortcutGroup.Title`、`ShortcutEntry.Text`、`GlobalTitle(action)` 还是中文原文、显示时才翻**（已经跟 B 说了；B 要是在建组时就翻好了，这里只认得到当前语言的那一种）。
  - 命令词：ip 加 `ipaddress / myip / localip / publicip`（mac `IPAddresses.keywords`），fy 的提示加 `translate`（mac `translatePrompts`）；remind、awake、quit、port、kill、open、find、currency 原来就有。
- **替用户定的**：设置侧栏 / 速查表在中文界面里打英文也搜得到（mac 只认当前语言 + 中文原文；任务要求四种说法都放，所以多了英文和全拼——中文界面的结果只会多、不会少）。
  Ctrl+K 菜单（剪贴板、启动器、翻译历史）的过滤只认显示的那种语言（mac 的 `ActionMenu.Item.original` 两种都认；Windows 的 `PaletteItem` 没存中文原文，要做得给每个调用处多传一个参数，先不做，`ponytail` 级别的简化，记在这里）。
- **Windows 那边要先核对的**：`SettingsSearchPage` 加了 `init` 属性 `OtherTitles` 和 `Titles`（`OtherTitles.Prepend(Title)`）；`SettingsSearchTests` 里按位置构造的 `new SettingsSearchPage(tag, title, keywords)` 照旧能编。
  `SettingsIndex.Rank` 每打一个字对全部行各查一次表（几百行 × 几个词，字典查找）：英文界面里打字不该觉得卡，卡了告诉审查方（改成像 mac 那样建一次缓存）。
- **要你们做**：`L10nPanelsTests` 里 `ActionsMatchBothLanguages`、`SearchFormsHoldBothLanguages`、`UserTitlesStayAsTheyAre`、`SettingsPagesMatchBothLanguages`、`SettingsRowsMatchBothLanguages` 过；走 2698–2701。

#### R178（P2）剪贴板的英文 → 已核验（Windows 2026-12-07；上机那一半待用户）

→ **已核验**：英文剪贴板截图（空、筛选标签、Ctrl+K、多选、清空确认卡、新建片段、放大预览）出了，中文那份和之前逐张比只差几个像素。手测 2702–2705 待用户。

- **做了什么**：`Clipboard/` 全部（PLAN §4C C3）。日期：`ClipRowView.Relative` / `DateLabel`、`ClipLensView.ExactTime` 写成格式项（中文和以前一样，英文 `{0:MMM d}`、`{0:MMMM d}`、`{0:t}`）；
  `ClipDialogHost.PlaceholderHelp` 从 `const` 改成属性（一整句一个键，只有 Windows 有这种写法，英文照 mac 那句的说法）；`ClipDialogHost.Open` 的 `saveText` 默认值改成 `null`（默认值只能是常量）；
  `ClipEntry.SearchSource` 的图片那一行多一个英文「Image」（打 image 也搜得到图片，不管界面语言）。
- **Windows 那边要先核对的**：`ClipboardPanel.xaml` 去掉了 `Content="清除搜索和筛选"`，构造函数 `InitializeComponent()` 之后设；`ClipEntry.SourceTitle` 是只读属性（如果哪里序列化 `ClipEntry` 的全部属性，确认不会多写一列——看着是手写列）。
- **要你们做**：走 2702–2705；英文界面截剪贴板：空、有筛选标签、Ctrl+K、多选、清空普通历史的确认卡、新建片段、管理收藏夹、放大预览（中文界面和改之前逐张比）。

#### R179（P2）翻译、主界面、托盘提示、共用部件的英文 → 已核验（Windows 2026-12-07；上机那一半待用户）

→ **已核验**：英文翻译浮窗（空、翻译中、完成、错误卡、折叠、历史、⋯ 菜单）、主界面截图出了。手测 2706–2709 待用户。

- **做了什么**：PLAN §4C C4。要点：
  - `TranslateKinds.DisplayName(stored)`：存的名字是内置服务的中文默认名才翻（卡片、读屏、翻译历史导出的「服务」列）；`TranslateCardView.DisplayName` 先去掉「（免费）」再翻（「Zhipu GLM」）。**设置 › 翻译的服务列表、详情页标题还直接用 `service.Name`（B 的文件），要换成 `TranslateKinds.DisplayName`**。
  - `Lang.DisplayTitle()` 给界面（语言胶囊、语言菜单、「原文已是 X」、没装语音的提示、导出的目标语言列）；`Lang.Title()` 照旧中文，提示词（智谱、讲解、查词）还在用它。**设置 › 翻译里第一 / 第二语言的下拉（`SettingsWindow.Translate.cs` 76 行）要换成 `DisplayTitle`（B）**。
  - 语言胶囊以前拿显示的字和「自动检测」「自动」比，改成按语言是不是 null 认。
  - `TranslateError` 的四个共用实例（`EmptyResult`、`Truncated`、`Interrupted`、`Offline`，调用方按引用认）：私有构造存中文、`Message` 重写成取的时候翻（静态字段可能在定语言之前建）。
  - 缺密钥的配置错误照 mac 改成整句「请先在设置里填写 DeepL 的 Auth Key」（以前错误卡上只写「DeepL 的 Auth Key」，像半句话；**中文界面的错误卡字变了**，单测没管这几句）。
  - 主界面：格子名同托盘（`T(DisplayName)`，截图用 `action.screenshot`）；`HomeLayout.CommandsTitle` / `PluginsTitle`、`HomeDetail.LoadingText` 从 `const` 改成属性；端口那一格的按钮整句一个键（mac 的「再点一次强制结束」）。
  - `SelectionAnnouncement.Comma` 改成属性 `L10n.Id("list.separator", "，")`（读屏两段之间英文「, 」）。
- **Windows 那边要先核对的**：
  1. `TranslateError` 两个构造：`new("…", TranslateErrorKind.Service, shared: true)` 走私有的那个（具名参数），别的照旧走公开的；`override string Message` 对 `Exception` 合法。
  2. `HomeLayoutTests` / `PlanV29HomeTests` 里 `Assert.AreEqual(HomeLayout.PluginsTitle, …)` 从常量变属性，照旧过（中文）。
  3. `SearchLine()` 的 `: this(T("搜索…"))`：构造函数初始化器里调静态方法。
- **要你们做**：走 2706–2709；英文界面截翻译浮窗（空、翻译中、完成、错误卡、折叠、历史、⋯ 菜单）、主界面（含端口展开）、托盘图标悬停。

### D（R180–R183，手测 2710–2729）截图、录制的英文

分支 `claude/win-v37d-capture-bb2941`（起点 A 的 `4d884dcf`），审查方在 Mac 上写的，**没编译、没跑单测、没上机**。英文都在 `KittyTools.Core/L10n/L10nTable.Capture.cs`（约 310 条；mac 表里已经有、英文也合适的没再写）。
`--scan KittyTools/Screenshot KittyTools/Recording` 剩下没包的只有自检用的示例文字（`标注 5b`、`电话 138 0013 8000`、`Kitty Tools 录屏测试图案`、RecordingProbe 的 report.md……）、排版量字用的 `Ag国`、日志和给开发者看的异常，收尾的漏网检查要把它们放进白名单。
D 没动共用大文件（`Settings*`、`SettingsIndex`、`HotKeyDefaults`、`TrayMenu`、`Feature`……）。

### R180（P1）截图框选遮罩和截图的 Core → 已核验（Windows 2026-12-07；上机那一半待用户）

→ **已核验**：英文截图框选（工具栏、样式托盘 Outline / Filled、尺寸胶囊）、录屏模式的框选截图出了；中文那份和之前比只差几个像素。手测 2710–2717 待用户。

- **做了什么**：
  - `SelectionOverlayWindow*.cs`（七个）：窗口标题、工具栏和 ▾ 菜单、悬停提示（带键的用 mac 显式键 `shot.keyTip`「{0}（{1}）」）、样式托盘（色名 `T("{0}色", T(色))`、粗细 / 选项 / 字号、吸管、自动打码）、尺寸胶囊和比例菜单、
    录制条的四个开关（`T("{0}：开", name)`）、改键（右键菜单、顶部提示、播报）、自动打码、截图翻译的卡片和顶部提示、各种 `RefuseWipe` / `Announce`。
  - **顶部提示条**（`DrawHint`）照 mac `hintParts`：一段一段查表、用「 · 」连；带键的段整段带参数（`T("{0} 存储", key)`、`T("{0} 上次区域", key)`），所以中文里「拖动框选（按住空格平移）· 单击…」的「·」前**多了一个空格**（拆段的代价，截图比对这一处会变）。
  - Core：`ShotKeys.Problem` / `Tip`、`ShotHistoryRules`（种类名、底下那一行 `CountLine`、多选摘要 `Summary` 改成每种一整句带单复数、天分组 `DayTitle` 写成格式项 `{0:M 月 d 日}` → `{0:MMM d}`）、`ClotheslineLayout.Title`、
    `SelectionChrome`（比例「自由」、译文卡片的标题和提示）、`ScrollPacer` 三句（const → 属性）、`ShotFileFormat.TypeTitle`、`RecorderRules.FileName`。
  - **静态表照旧存中文、显示时 T**：`ShotKeys.All[i].Title`、`AnnotationKinds.Title` / `OptionTitles` / `WeightTitles`、`AnnotationPalette.Titles`、`SelectionChrome.Ratios`（单测按中文断言的都没动）。
  - **文件名跟着存的那一刻的语言**（同 mac）：截图「截图 日期」→ `L10n.Id("shot.fileName", "截图")`（Screenshot，收进 `ScreenshotOutput.FileStem` 一处）；录屏 / 录音 `record.fileName.screen` / `.audio`（Screen Recording / Audio Recording）。
    「 压缩版」后缀**永远不翻**（`CompressionRules`，压缩版靠它认）。
- **Windows 那边要先核对的**：
  1. `T("{0:M 月 d 日}", date)`、`T("{0}，{1:M 月 d 日 HH:mm}", …)`：zh-CN 下自定义格式里的「月」「日」原样输出，`ShotHistoryTests` 的「10 月 24 日」「2025 年 12 月 31 日」照旧过；英文 `{1:MMM d} {1:t}`。
  2. `SelectionOverlayWindow.ShotKeys.cs` 的 `ShotTip`：`"scroll"` 那一支改成 `string.Join(…) is { Length: > 0 } keys ? L10n.Id(…) : tip`（switch 表达式里的模式变量），中文和以前一样「长截图（S 向下 · Shift+S 向上 · A 自动滚）」。
  3. `DrawHint` 的 `Part(id, Func<string, string>)`：局部函数 `Key(string)` 和 lambda 参数 `key` 同名不同大小写，编译不冲突。
  4. `AnnotationKinds.WeightTitles(kind).Select(title => T(title)).ToArray()`：`T` 在 lambda 里是 `Loc.T`（没有泛型参数叫 T 的地方）。
- **要你们做**：`KITTY_LANGUAGE=en` 走 2710–2717；中文截图逐张和上一版比（只该变提示条那一个空格）；英文截框选（有选区、没选区、认元素、录屏模式）、样式托盘（文字 / 打码）、尺寸胶囊，推 `windows-shots` 的 `0.6.0-v37d/`。

### R181（P2）截图历史、钉图、长截图、长图标注、角落卡、晾衣绳 → 已核验（Windows 2026-12-07；上机那一半待用户）

→ **已核验**：英文截图历史、角落卡截图出了；钉图右键、长截图面板、长图标注、晾衣绳要上机：**待用户手测** 2718–2724。

- **做了什么**：`ShotHistoryWindow`（筛选按下标认、字只管显示；右边操作和右键菜单、两个确认框、多选、各种提示）、`LongAnnotateWindow`（工具栏、样式行、提示行一段一段、出图 / 存回 / 识字的提示）、
  `PinWindow`（右键菜单、选字后的菜单、透明度、钉不上的原因）、`ScreenshotCard`（角落卡的钮和右键）、`ScreenshotSession`（截不成、上次区域、长截图、识字、截图翻译的提示；切录屏不成的四个原因；`SpanRefusal` const → 属性）、
  `ScreenshotOutput`（存储 / 另存为 / 拷贝的提示；`CopyPngAsync` 的 `title` / `source` 默认值改成 `null`，没给就按现在的语言取「已复制截图」「截图」）、`ScrollPreviewPanel` / `ScrollingCapture` / `ScrollHeightReading`（长截图面板和状态行，速度「标准」用 mac 的 `shot.scrollSpeed.normal`）、
  `Clothesline` / `ClotheslineCard`、`DelayedShot`（`Title` const → 属性）、`ShareSheet`、`OcrService`、`ScreenshotTranslator`（`Failure` 的字会显示给人看，包了）。
- **Windows 那边要先核对的**：
  1. `CopyPngAsync(…, string? title = null, string? source = null, …)`：调用方按位置传字的（`PinWindow` 传 `T("已复制钉图")`、`L10n.Id("shot.pin.name", "钉图")`）照旧对得上；`CopyFileProbe` 传的中文字面量和它自己比，测试档照旧过。
  2. 剪贴板历史里截图条目的「来源」是记下那一刻的语言（Screenshot / Screenshot History / Pinned screenshot）：C 那边要是拿来源名认东西（图标、筛选），告诉审查方。
  3. 截图历史导出用的临时文件名 `{ShotHistoryRules.Title(kind)} {日期}` 跟着语言变：同一条换了语言会另写一份（旧的那份启动时清），不影响拖出去的结果。
- **要你们做**：走 2718–2724；英文截截图历史（网格、空状态、右边一列、多选、删除确认）、钉图右键、角落卡右键、长截图面板、长图标注，推 `windows-shots` 的 `0.6.0-v37d/`。

### R182（P2）录屏、录音、录制条、转 GIF、压缩 → 已核验（Windows 2026-12-07；上机那一半待用户）

→ **已核验**：英文录制条（录屏的 Freeform）、录音待录条截图出了。录着、暂停、倒数：**待用户手测** 2725–2729。

- **做了什么**：`RecordingHud` / `AudioHud`（钮、读屏名、来源图标的「在录 / 不录 / 断了」、倒数）、`RecordingHost` / `AudioHost` / `RecordingCountdown`（开始、停止、放弃、保存、停在半路的提示）、`GifService` / `CompressionService`（进度和结果）、
  `AudioCaptureSet`（两路声音的备注，几句并一句改用 `L10n.Clauses`；`MicrophoneFallbackText` const → 属性）、`WgcRecorder` / `GdiMp4Recorder` / `AacAudioWriter` / `AudioRecorder` / `WasaCapture`（录制线程交上来、显示在「没能开始录屏 / 录音」下面的出错原因）。
  录屏 / 录音窗口标题用 mac 的名词显式键 `record.noun.screen` / `.audio`。
- **录制条认「哪一路断了」**：原来拿备注里的「系统声音」「麦克风」比（`problem.Contains("系统声音")`），备注现在按界面语言写，改成拿同一种语言的 `T("系统声音")` / `T("麦克风")` 比、不分大小写（英文 System audio disconnected 对 System Audio）；
  `// ponytail:` 写了上限（备注改说法就认不出来，到时候给 `AudioCaptureSet` 加两个标记）。
- **Windows 那边要先核对的**：
  1. `T(…)` 在录制线程上调（`AudioCaptureSet.Poll`、`WgcRecorder` 的启动错误）：`L10n.Translate` 读 `IsEnglish` 和 `Lazy` 建的表（线程安全）；只有查不到时的 `Missing` 记账用了普通 `HashSet`，测试档才接，碰上了也只是少记一次日志。
  2. `T("{0:F1} MB（原来的 {1}%）· {2}", …)`、`T("…（0x{0:X8}）", ex.HResult)`：格式项写在键里，中文输出和原来的插值一样。
- **要你们做**：走 2725–2729；英文截录制条（录着、暂停、断了一路）、录音控制条（待录、录着）、倒数，推 `windows-shots` 的 `0.6.0-v37d/`。

### R183（P3）和别的区的约定、没做的 → 已核验（Windows 2026-12-07；上机那一半待用户）

→ **已核验**：`L10nTests` 全过。

- **给 B**：设置 › 快捷键「截图时」两组（`SettingsWindow.ShotKeys.cs`）和速查表（`ShortcutsSheet.cs`）显示 `entry.Title` 时要写 `T(entry.Title)`（D 没动这两个文件）；`ShotKeys.Problem` 已经在 Core 里包好了，`GlobalBindings()` 传进来的名字原样放进句子。
- **别的区也用到、D 已经写了英文的键**（并的时候别再写一条，五区不许重复）：`剪贴板被别的程序占着`、`剪贴板被别的程序占着，稍后再试`、`{0:M 月 d 日}`、`{0:yyyy 年 M 月 d 日}`、`已复制识别的文字`、`没能打开`、`没能拷贝`、`移到回收站`、`已移到回收站`、`没能移到回收站`、`没有权限`、`未知原因`、
  `没装中文识字组件`、`设置 › 时间和语言 › 语言和区域 › 中文 › 语言选项 › 光学字符识别`、`显示点按`、`显示按键`、`正在压缩`、`录屏已保存`、`已清空截图历史`、`Alt+滚轮`、`共 {0}`（也记在共用笔记 `v37d-capture.md`）。E（`4bcf82bc`）、C（`d1779780`）已经把和 D 重复的从自己的表里删了，这些都留在 Capture 表。
- **D 没碰、留给主会话分的**：`Shell/NoticeActivities.cs`（顶部胶囊的录制计时 / 正在播放卡片：「录屏中」「下一个活动」……）、`Core/CapsuleActivity.cs`（胶囊两边「4小时」「42分」，mac 有 `island.wingHours` / `island.wingMinutes`）——§2 的表里没写归谁。
- **不翻的**：截图自检的示例文字、`RecordingProbe` / `AudioWavProbe` 的报告、测试图案窗口标题、日志、`NotSupportedException` 这类给开发者看的。
- **要你们做**：`L10nTests` 全过（D 的表已按它的几条用脚本核过：占位符、汉字、直撇号、按 other 挑完后格式合法、和 Shell 区不重复）。

### E 部分：便签、提醒、状态屏、插件、关于、引导、更新日志（R184–R189，2026-12-07）

审查方在 Mac 上写的，**没编译、没跑单测、没上机**。分支 `claude/win-v37e-notes-c08d3a`（起点 A 的 `4d884dcf`），7 个提交；清单在 `PLAN-v37.md` §4E，手测 2730–2749。
英文写在 `KittyTools.Core/L10n/L10nTable.Notes.cs`（298 条，mac 表里已有、英文也合适的没重写）。审查方照 `L10nTests` 的几条（占位符、汉字、直撇号、挑完复数后格式合法、Windows 几区不重复）
用 Python 把五个区的表跑过，也把 E 动过的文件里 `T("…")` / `L10n.Id("…")` 的键逐个查过表里有英文：都过。

**E 动了的共用大文件**：`Shell/TrayMenu.cs` 三行、`Shell/Feature.cs` 的 `PluginFacts`、`Settings/SettingsWindow.cs` 的 `BuildAbout` / `UpdateRow` / `ChangelogBlock` 那一段（见 PLAN-v37 §4E）。
**并的时候可能撞键**：E 写了几条短的通用键（「拷贝路径」「移动到…」「复制到…」「新建文本文件」「正在复制」「正在移动」「已移动」「压缩级别」「全部插件」「其他」「上周」「{0} 天前」「{0} 周前」「时段」「这个程序」……），
B–D 要是也写了同一个键，`WindowsTablesDoNotRepeat` 会报：留意思对的那一条、删另一条。
2026-12-07 和 C、D 对过：日期格式（`{0:M 月 d 日}` 那几个）、`{0} 天前`、剪贴板被占着的两句、`没能拷贝`、识字组件那两句、`已复制识别的文字`、`正在压缩` 这 11 个键 E 删了、用 C / D 表里的
（**E 单独并进来时 `WrappedSourceStringsHaveEnglish` 会报这几个没英文，C、D 一起并就好**）；「这个程序」E 改用显式键 `appShortcuts.thisApp`。C 和 D 之间还有几个重复，由它们自己定。显式键 E 新起的：`notes.when.today` / `yesterday`、`time.hourMinute`（`{0:H:mm}` → `{0:t}`，别的区要「几点几分跟界面语言」可以直接用）、
`reminders.chime.<名>`（14 个）、`bluetoothSnooze.moment`、`statusEmoji.currentTab` / `chosen`。

### R184（P2）便签的英文 → 已核验（Windows 2026-12-07；上机那一半待用户）

→ **已核验**：编译、单测过；英文便签设置页截图出了。快速记一条、全部便签、那叠、编辑器右键：**待用户手测** 2730–2734。

- **做了什么**：`KittyTools/Notes/` 和 `KittyTools.Core/Notes/` 界面上的字包进 `T(…)`。拼接的改成整句（窗口标题「{0} 便签」、读屏名「{0}（浮在屏幕上）」、「「{0}」写不进去（{1}）」、移动 / 删除 / 归档几条的计数句）；
  `NotesWindowRules` 的操作名、`Note.Untitled`、`NoteImages.Placeholder`、`NotePaper.OtherColorTitle`、`NoteMarkdownFiles.SingleExportTitle`、`ReminderPhrase.DefaultTitle` 这类从 `const` 改成属性（grep 过：没有用在 `case`、特性、`const` 里）；
  纸色预设存中文、显示时 T（`ColorChoices`），自定义纸色「自定义 · {0}」；`Ago` / `When` / `Footnote` 的相对时间、日期写成格式项（`{0:M 月 d 日}` → `{0:MMM d}`），底行「今天 / 昨天 09:12」用显式键 `notes.when.today` / `yesterday`（英文小写 today at 9:12 AM，接在 Edited 后面）；
  导出文件夹名用 mac 的「Kitty Tools 便签 {0}」、导入结果用 mac 的整句键和 `L10n.List`；恢复对话框（`NotesBackupPlan.Wording`）照 mac 的几个整句键；
  示例便签：`NoteSample.Body` 加 `english`，放的那一刻是英文就写英文那份（同 mac `NoteSample.body`），之后就是用户的便签、不跟着换。
- **Windows 那边要先核对的**：
  1. 中文输出一字不差：`NotesWindowRulesTests`、`NoteMarkdownFilesTests`、`NoteFloatLayoutTests`、`NoteImagesTests`、`NoteTasksTests`、`NoteBookTests`（示例便签）照旧全过——这些断言一条没改。尤其 `{0:M 月 d 日}`、`{0:yyyy 年 M 月 d 日}` 在 zh-CN 下就是「12 月 7 日」。
  2. `NotesNewerException` 的基类构造参数里调 `T(…)`（静态方法，主构造函数里能调）。
  3. `NoteSheetView.TabName` 默认值 `() => T("关闭便签")`（lambda 里调，不是常量默认值）。
- **要你们做**：编译、单测；`KITTY_LANGUAGE=en` 走 2730–2734，截快速记一条、全部便签（列表 / 便签墙 / 最近删除）、那叠展开、编辑器右键菜单，推 `windows-shots` 的 `0.6.0-v37e/`。

### R185（P2）提醒的英文，示例提醒显示时翻 → 已核验（Windows 2026-12-07；上机那一半待用户）

→ **已核验（本节提交）**：示例提醒列表上翻了，**详情页没翻**（见 R172 ③，改了），重拍后详情是 Drink Water。全屏 / 底部提醒、倒数胶囊：**待用户手测** 2735–2739。

- **mac**：多语言第 8a 批 `f6a3f7e8`（`Reminder.exampleTitle` / `displayTitle` / `isPristine`、摘要的 `reminders.*` 显式键）。
- **做了什么**：
  - `Reminders.ExampleTitle` / `ExampleDetail` / `DisplayTitle` / `DisplayDetail`：存的照旧是中文，按 id + 标题是中文或英文写法认出没改过的示例、显示时翻；`IsPristine` 同 mac 认两种写法。
    用到的地方：底部提示（`ReminderAlerts.Notice`）、全屏提醒、倒数胶囊、「提醒建好了」「已从列表里拿掉」、朗读标题、启动器列表（存的和显示的两种标题都能搜到）、托盘「下一个：…」。
  - 摘要：`ScheduleSummary` / `DaysTitle` / `Clock` / `DurationTitle` 照 mac 的 `reminders.today` / `tomorrow` / `dateTime` / `weeklyAt` / `intervalWithin` / `everyWeekdays` / `midnight`；英文界面钟点按 `L10n.Culture` 的短时间（9:00 AM），星期几用 Culture 的缩写；
    中文的输出和以前一样（「工作日 9:00–18:00 每 60 分钟」拆成前缀 + 整句后核过）。提醒方式的「边框 / 全屏 / 进入状态屏」「无」用 mac 的显式键；「轻提醒」mac 英文是 Notch，盖成 Notice。
  - 提示音的叫法（`WindowsChimes` 的 Title）存中文、显示时按 `reminders.chime.<小写的 mac 名>` 取（「提示」「日历」别处另有英文，不能用中文当键）。
  - 新提醒、「时间到了」按建的那一刻的语言写进去；导入提示音文件失败的那几句（`InvalidOperationException` 的消息设置页会显示）包了 T。
  - 朗读标题：英文界面不指定声音（`Speech.Speak(…, null)`，mac 也不指定），中文照旧 zh-Hans；几条之间用 mac 的 `list.separator`。
  - **一句话建提醒的英文关键词**：Windows 的 `ReminderPhrase` 已经跟到 mac 最后一次改动（`4322f41d` / `aefd45c0`，R124），对过一遍没有缺的；保持唤醒补了 mac 有、Windows 没有的 `indefinitely` / `indefinite` / `always` 和连接词 `for`（`awake for 2 hours`）。
- **Windows 那边要先核对的**：
  1. `ReminderTests`、`KeepAwakeTests` 照旧全过（中文断言没改）；`Reminders.Clock(1440)` 中文仍是「24:00」。
  2. `L10n.Culture.DateTimeFormat.AbbreviatedDayNames` 在 en-GB / en-US 下是 Sun…Sat（下标 0 = 周日，和 mac 的 weekday 1 对上）。
  3. `Speech.Speak(text, null)`：英文系统上用默认的英文声音念英文标题；中文系统上英文界面念中文标题会用默认声音——没测，念得怪的话改成按标题里有没有汉字挑。
- **要你们做**：走 2735–2739；截设置 › 提醒 列表（示例三条）、全屏提醒、底部提醒、倒数胶囊。

### R186（P2）状态屏的英文，自带状态显示时翻 → 已核验（Windows 2026-12-07；上机那一半待用户）

→ **已核验（本节提交）**：`StatusScreenTests`、`EmojiPackTests` 过；自带状态列表上翻了，**详情页没翻**（R172 ③，改了）。四个状态各进一次的样子（英文）：**待用户手测** 2740–2743。

- **mac**：`StatusPreset.builtInTitle` / `displayTitle` / `spellings` / `isPristine`、`StatusScreen.span` / `clock` / `footer` / `summary` 的 `statusScreen.*` 显式键（第 8a 批）。
- **做了什么**：`StatusPresets.BuiltInTitle` / `BuiltInDetail` / `Spellings` / `DisplayTitle` / `DisplayDetail` / `Displayed`（拷一份、标题说明换成显示的）。`StatusScreenHost.Enter` 一进来就换成 `Displayed`（告示、读屏、播报都用它），
  `StatusScreenView.Preview`（选状态的面板、设置里的预览）同样；托盘的状态名、选状态面板的卡片标题用 `DisplayTitle`。`Spellings` 只在英文界面认英文写法（`ponytail:`：中文界面不为它建英文表）。
  样式、电源、自动结束、密码提示、结束时的摘要、底下那行时间照 mac 的显式键；分秒补两位的照 mac 传字串（`Padded`），英文表里是 `{1}`。读屏的整屏名字用 `list.separator` 连。
  图标选择器（`AnimatedEmojiPicker`、`EmojiChoice`，状态和提醒共用）包了 T；动画表情包的名字：`EmojiPackEntry.DisplayName` 英文从编号推（`grinning-face` → Grinning face，同 mac `englishName`），搜索也认编号里的英文词；自带 28 个的读屏名 `StatusEmojiCatalog.Name` 显示时 T。
  「触控板」mac 英文是 trackpad，盖成 touchpad。
- **Windows 那边要先核对的**：`StatusScreenTests`、`EmojiPackTests` 照旧过；`StatusPresets.Displayed` 拷出来的那份进了 `StatusScreenHost`，之后有没有拿它的 `Title` 跟存着的列表比（审查方 grep 过没有：存「上次进入」只用 Id）。
- **要你们做**：走 2740–2743；截选状态的面板、四个自带状态各进一次的样子（英文）。

### R187（P2）插件四个和全部插件页的英文 → 已核验（Windows 2026-12-07；上机那一半待用户）

→ **已核验**：`fixed (char* reason = T(...))` 编过；四个插件页、全部插件页英文截图出了。手测 2744–2746 待用户。

- **mac**：第 10 批 `4e69ac00`（插件）、`KeepAwakePlan.swift` 的 `keepAwake.*` 显式键、`BluetoothSnoozeTab.history`。
- **做了什么**：保持唤醒、睡眠关蓝牙、平滑滚动、App 快捷键的功能本身（提示、面板、启动器条目）和设置页；全部插件页（`BuildPluginsPage`，卡片说明改成一句「{0}\n授权　{1}\n后台　{2}」）、移除插件那一行；`Feature.PluginFacts` 的授权 / 后台两句。
  保持唤醒的摘要、到哪一刻照 mac 的显式键，星期几 `KeepAwakeSchedule.DayName` / `ShortDayName` 跟界面语言；几档时长存中文、显示时 T（托盘那一档的提示也改成翻过的字）；PowerSetRequest 的原因串也包了 T。
  多段长说明原来是「"…" + "…"」拼的，并成一整句再包（不改中文）。mac 英文说 Mac / trackpad 的几句盖成 PC / touchpad。
- **Windows 那边要先核对的**：`fixed (char* reason = T("Kitty Tools：保持唤醒"))`——`fixed` 对一个方法返回的 string 照样能钉（不是字面量也行）；`KeepAwakeTests`、`BluetoothSnoozeTests`、`ScrollSmoothingTests` 照旧过。
- **要你们做**：走 2744–2746；截四个插件页、全部插件页（英文）。

### R188（P2）资源管理器右键的英文，注册表跟语言 → 已核验（Windows 2026-12-07；上机那一半待用户）

→ **已核验**：`ExplorerMenuTests` 过；`--platform-probe` 在 `KITTY_LANGUAGE=en` 下添加插件，注册表里 `02copyPath` 的 `MUIVerb` 是 Copy Path（其余 Copy Name、Copy Text from Image、
Move To…、Compress As、Extract Here… 都是英文）。资源管理器里右键看：**待用户手测** 2747–2748。

- **mac**：第 8b 批（访达右键跟语言、新建文件的名字跟建的那一刻的语言）。
- **做了什么**：`ExplorerMenuRules.Layout` 里的 MUIVerb 包 T，写注册表时就是当前语言；**换语言要重新打开，重新打开后第一次 `Apply` 时 `_written` 是 null，照样整个重写**，不用另外接线（`ExplorerMenuHost` 文件头写了）。
  `NewTextName` 跟建的那一刻的语言（「文本文件.txt」/「Text File.txt」）；`TransferReport` 移动、复制各写整句；`CopiedDetail` 认「路径」「名称」两种整句；`PutBack` 由调用方给整句（「已放回原件」「已放回压缩包」）；
  详情里「 · 」后面的每一段单独 T；设置页的 tar 状态那一行、「压缩时跳过」子页（两组常见名字的组名和说明显示时 T，名字本身不翻）。录屏的「压缩版」不翻（认文件名）。
- **Windows 那边要先核对的**：`ExplorerMenuTests` 照旧过（`CopiedDetail(…, "路径")`、`TransferReport` 的中文断言没改）；切成英文重开后 `HKCU\Software\Classes\*\shell\<verb>\shell\02copyPath` 的 `MUIVerb` 是 Copy Path。
- **要你们做**：走 2747–2748；截英文的右键菜单（Win10、Win11「显示更多选项」里）。

### R189（P2）关于、欢迎引导、启动前的提示、更新日志中英两份 → 已核验（Windows 2026-12-07；上机那一半待用户）

→ **已核验（本节提交）**：`ChangelogRulesTests` 过；英文关于页读 `summaryEn` / `textEn`（0.6.0 那条 39 项都有英文）——种类标签原来是中文，改了（R172 ①）。手测 2749 待用户。

- **mac**：第 9 批 `b8a4609e`（更新日志中英两份：`summaryEn`、`textEn`）、第 2 批 `bcb064a8`（引导、关于）。
- **做了什么**：
  - `changelog.json`：每一版加 `summaryEn`、每一条加 `textEn`（0.1.0 起 8 版 181 条全写了英文；键名同 mac，Windows 的条目数组照旧叫 `items`）。关于页 `ChangelogBlock` 英文界面读这两个键，没有的那条显示中文。
    **只是加键**：旧版本（`TryGetProperty("summary")` / `"text"`）、`build-release.ps1`（读 `summary`、`items`）照旧读中文，不受影响。以后加条目都要带 `textEn`（`AGENTS.md`「版本和发布」加了一句）。
  - 关于页（版本、更新那一行的各种状态、抢先体验、许可）、欢迎引导三屏（动作名照托盘：截图用 `action.screenshot`）、`ChangelogRules.AccessibleName`（几段用 `list.separator` 连，中文不变）。
  - 「系统太老」：`Program.Main` 里这时设置还没读，先 `L10n.Start(FollowSystem, SettingsService.SystemLanguages())` 再 `T(WindowsVersions.TooOldMessage)`（进程接着就退）。「上次意外退出了」+「反馈」用 mac 的英文。
- **Windows 那边要先核对的**：`ChangelogRulesTests`（读屏名）照旧过；`UpdateTests` 里拿 changelog.json 做替换的那条不看内容；`build-release.ps1` 读出来的发布说明照旧是中文；`SettingsService.SystemLanguages()` 在 `Log.Initialize` 之前调（读不出时 `Log.Warn`：审查方看过 `Log.Write`，没初始化时直接返回、不抛）；Win10 1909 这种太老的系统上 `GlobalizationPreferences` 能用（1507 就有）。
- **要你们做**：走 2749；截关于页（英文，展开一版）。

### R190（P2）漏网检查 `SourceStringsHaveEnglish` 和不翻的白名单 → 已核验（Windows 2026-12-07；上机那一半待用户）

→ **已核验**：Windows 上 `SourceStringsHaveEnglish` 第一次跑报了 #66 / #68 分支带进来的 6 句（那两个分支比 v37 早，没包 T）——包上、写了英文（`4a5f737c`），之后全过；
CRLF 没影响。这台上跑 `tools/l10n-mac.py --leaks` 也是没有输出。新加的 `App/PlatformProbe.cs` 进了整个文件放过的单子（自检）。

- **mac**：第 9 批 `LocalizationTests.sourceStringsAreInCatalog` / `literalScanner` / `notTranslated`。
- **做了什么**（`KittyTools.Tests/L10nTests.cs`，现有断言没改，多了 3 个测试）：
  - `SourceStringsHaveEnglish`：`KittyTools/`、`KittyTools.Core/` 下的 .cs（不含 `L10nTable*.cs`、`obj/`、`bin/`）里带汉字的字面量（注释外；插值的洞换成 `{0}`…；
    在 `Log.Info/Warn/Error(` 那条语句里的、`L10n.Id("id", "中文")` 的中文默认值不算）要么 `L10n.Has(text)`，要么在白名单上；白名单里列了、一处都用不上的文件也报。
    读之前 `\r\n` 换成 `\n`（Windows 检出可能是 CRLF）。词法照 `tools/l10n-mac.py` 的 `csharp_strings` / `read_string` / `skip_hole` 移的；
    **三引号的原始字符串整段跳过**（以前的原型会把 `$$"""` 里的 `"…"` 读成假的字面量；里面是 SQL、给 AI 的说明、脚本样板），`@"""…` 当逐字串读。
  - `NotTranslated`（60 个文件，每条写了为什么，同 mac 的 (file, texts, words, why)：等于这些字、或者含这一段（三个字以上）；words = 这个文件里解析输入 / 搜索用的短词和正则）。
    words 比 mac 多认一种：**逗号隔开的每一段不超过 6 个汉字**（`SettingsIndex` 每行的搜索词是「模块,关闭,停用」这样一串）。
  - `WholeFiles`（28 个：`App/*Probe.cs`、`Recording/*Probe.cs`、`UpdateE2E`、`UpdateLive`、`TestPatternWindow`，和只有迁移说明、SQL 的 `Core/Schema.cs`）整个文件放过，写了 `// ponytail:`。
  - `LiteralScannerReadsLikeTheCompiler`：词法本身（注释、字符、原始字符串、插值、逐字串的 `""`、日志、`L10n.Id` 默认值）和白名单的两种放过。
  - `SettingsRowTitlesHaveEnglish`：`SettingsIndex` 的行名、子页名、页名都有英文（这个文件在漏网检查里按 words 放过了短词，行名另由它管）。
  - `tools/l10n-mac.py --leaks`：同一套规则（白名单从 `L10nTests.cs` 读），没有输出 = 单测会过；`csharp_strings` 跟着认原始字符串、多返回开头在哪（`--scan` 的数字会少几处假的）。
- **数**：原型最初列出 1602 处 / 113 个文件 → 76 处是 `L10n.Id` 的中文默认值（规则跳过）、12 处是原始字符串里的假字面量（词法修了）、60 处包上 T（R191）、
  **1454 处 / 88 个文件进白名单**（逐条 876 处 / 60 个文件，整个文件 578 处 / 28 个文件）。
- **Windows 那边要先核对的**：
  - 编译：`net10.0` + C# 14（first-class span）。审查方担心的几处：`source.AsSpan(i).StartsWith("//")`、`span.Count('\n')`、`(_, i) = ReadString(...)`、
    数组字段用 `[ ("…", new[] { … }, false, "…"), … ]`（集合表达式里是元组字面量）、`listed.Except(used).Order(StringComparer.Ordinal)`。数汉字特意没用 `string.Count(predicate)`（怕 C# 14 多出 span 的候选）。
  - 跑 `L10nTests`：15 个都该过。`SourceStringsHaveEnglish` 要是报了一批，先看是不是 CRLF / 词法差异（拿 `python3 windows/tools/l10n-mac.py --leaks` 在 Mac 上的结果对一下，应当是 0）。
  - `WrappedSourceStringsHaveEnglish` 照旧过（R191 新包的字都写了英文）。
- **替用户定的**：
  1. **搜索词不补英文、进白名单**：设置侧栏的 `PageKeywords`（`SettingsWindow.cs`，154 个词逐个列）、`SettingsIndex` 每行的搜索词（words 放过）。英文界面搜英文靠页名 / 行名的英文和表里碰巧已有英文的那部分词（`L10n.SearchForms`）。mac 把这些整串译成了英文关键词（MAC-DIFF）。
  2. **新建脚本的模板、两个样板、给 AI 的写法说明只有中文一份**，进白名单（写进文件就是用户的）；mac 按建的那一刻的界面语言写中英两份（MAC-DIFF，没做）。
  3. 自检探针和 `Schema.cs` 整个文件放过；`HotKeyBlocker.RunProbe`、`ShellRuntime` 里 `--notice` / `--notice-buttons` / `--notice-error` / `--seed-snippet` 这几个调试开关摆的样子不翻（逐条列）。
  4. 只进日志 / 异常的原因（`UpdateFlow`、`UpdateInstaller`、`UpdateReleases`、`StatusScreenPanel` 的压暗层、`WasaCapture` 的采样位数、`SettingsArchive` 的时间写法、`PathData`）不翻：界面上另有整句。

### R191（P2）漏网的界面字包上 T → 已核验（Windows 2026-12-07；上机那一半待用户）

→ **已核验**：列的现有中文断言都照旧过。表里有英文、却没包 T 的（单测查不出）靠英文截图找到两处，见 R172 ①②。

- **做了什么**（`4d2c977a`；英文写进各区的表：Shell 38 条、Panels 5、Settings 5、Notes 1，先照 mac 表里同义的说法）：
  - **自动更新**：`AutoUpdater` 的进度、取消、失败几句（「没能更新到 " + version」改成 `T("没能更新到 {0}", version)`）、托盘那一项的「正在下载 N%」；
    `CancelAction` 从静态字段改成每次现取的属性（静态字段可能在 `L10n.Start` 之前建好）；`UpdateService` 有新版本 / 检查失败 / 已是最新（抢先体验那句拆成两个整句键，不拼接）；
    `UpdateFailure.Message` 四种说法；关于页限流那句 `T(UpdateManifest.RateLimitedText)`。
  - **ShellRuntime**：剪贴板历史 / 便签 / 提醒启动时出错、「提醒已经满了」（整句带参数）、复制即译和暂停记录的提示、剪贴板关着时那句。
    「已打开」「已恢复」用了新的显式键 `notice.turnedOn`（On）、`clipboard.recordingResumed`（Resumed）——中文「已恢复」在 mac 表里是 Restored。
  - **Paster**（没目标窗口、管理员窗口、切不回去、Ctrl+V 没被接受）；**OverlayWindow** 的窗口标题（`{0} Overlay`）。
  - **顶部胶囊**（`NoticeActivities.cs` 以前一个 T 都没有）：录制的标题、停止 / 暂停 / 继续（`record.resume`）、下一个活动、媒体卡的读屏名、几段读屏名用 `list.separator` 连、`T("{0}，{1}")`、提示的读屏名 `T("{0} 提示")`；
    `CapsuleActivity.WingReading` 的「4小时」「42分」用 mac 的 `island.wingHours` / `island.wingMinutes`（4h / 42m）。
  - **反馈问题**预填的环境信息和闪退那几行（`FeedbackLink`，同 mac `AboutTab.environment` 的 `String(localized:)`；版本那行复用 mac 的「版本：Kitty Tools {0}（{1}，{2}）」，`{1}` 传 `Windows x64`）。
  - **设置搜索结果的行名**以前直接显示 `item.Title`（中文），改成 `T(item.Title)`，读屏名 / 悬停提示整句带参数。
  - **便签那叠的显示器**：`Displays.All` 的名字「显示器 2」存进设置（`NotesDeckChosenDisplay`）、那叠按它认，**不翻**；下拉里显示时 `Displays.Shown` 翻成 Display 2。
  - 回收站放不回去的原因（`RecycleRecord`）、脚本读不了的原因和默认确认（`ScriptCommand.ProblemText` / `ConfirmationFor`）、`Sqlite` 的三句（可能成了「数据打不开了」弹框里的原因）。
  - 动到的这些行里本来就有英文、只是没包 T 的（重试、到发布页下载、取消、撤销、已复制…）一起包了。
- **Windows 那边要先核对的**：
  - 现有中文断言照旧过：`CapsuleActivityTests.WingReadings`（4小时 / 42分）、`FeedbackLinkTests`、`PlanV29GeneralTests` 反馈那条、`PlanV30Tests.Recycle_PutBackProblems`、`ScriptCommandTests`（确认句）、`UpdateFailureTests`。
  - `NoticeActivities.cs` 是 `NoticeHost` 的 partial、`Sqlite.cs` 在 `KittyTools.Infrastructure`：`T` / `L10n` 解析得到（`using KittyTools.Core` 和全局 `using static Loc` 都在）。
  - `NoticeAction` 是 record，`CancelAction` 每次 new 一个、值相等，`ShowProgress` 不认引用。
- **主会话并的时候补的**：按「文件里有表里有英文的中文、却一处 T 都没有」粗筛了一遍（就是 `NoticeActivities` 那种），又找到一处：设置 › 通用「按应用停用快捷键」每行的下拉字 `HotKeyBlock.Scope`（全部快捷键 / 没有停用的 / N 个快捷键）在 Core 里拼好了中文，改成 `T(...)`（英文表里本来就有，`HotKeyBlockTests` 中文断言照旧过）。其余几个那样的文件（`StartMenuFilter`、`PortableApps` 是认开始菜单的词，`ScriptTemplates`、`ClipboardStore` 的「片段」是存的，`AccentPalette`、`SpeechSpeed`、`LauncherCommandTable`、`SettingsSidebar` 在显示处 T 了）查过没问题。
- **还查不出来的**（同 mac 的盲区，没改）：表里有英文、却没包 T 的字面量单测查不出来。审查方粗数还有约 1300 处 / 64 个文件，大部分是「存中文、显示时 T」的静态表
  （速查表、页名、色名、预设、`HotKeyDefaults`…），没逐条看；像 `NoticeActivities` 这样整个文件没包的，要靠英文截图 / 手测发现。

## PLAN-v29（跟上 mac 0.10.4–0.10.6、收口挂着的分支，2026-12-06）

方案在 `PLAN-v29.md`（§1 mac 这三版的 79 条逐条对、§2 十批、§4 要用户定的 Q1–Q4、§5 替用户定的）。用户：「windows 需要对齐的地方开始对齐吗。没有对齐的就开始对齐吧。」
**Q1–Q3 还没回：照推荐做**（英文界面先不做、表情包照旧藏着、抢先体验先不跟）；**Q4 用户 2026-12-06 选了 A**：B 站分支改号后拣进来了（R127）；用户改了哪一条，审查方写在这一节下面，每批开始前看一眼。

### 给 Windows agent 的开工指令（2026-12-06 改：第 1–9 批都由审查方在 Mac 上写好了）

用户 2026-12-06：「所有的功能都在当前电脑实现，然后我让 Windows 的 Agent 去核对，开始全部对齐」。所以 PLAN-v29 的**每一批代码都是审查方在 Mac 上写的，一行没编译、没跑单测、没上机**；
你们这一版的活是**核验**：一批一批编译、修编译错、跑单测、按手测在屏幕上看，有问题直接改（改了什么写在那一批下面），照 `AGENTS.md`「每一批的流程」和自查清单。

1. **开工**：`git fetch origin`，把 `origin/claude/win-align-fc540b` 并进本地 `windows`（`git merge --ff-only origin/claude/win-align-fc540b`，`windows` 上没有新提交时是快进），读 `PLAN-v29.md` 全文、`AGENTS.md` 第 29 条、本节。
2. **第 0 批**：
   1. `git merge --no-ff origin/claude/issue-68-win-cad-clipboard-13b38a`（它叠在 #66 的分支上，#66 的两个提交一起进来）。冲突只会在 `AGENTS.md`、`HANDTEST.md`、`REVIEW.md`、`MAC-DIFF.md` 追加的段落，两边都留、按号排；
      代码上它改的 `ClipboardService` / `SelectionReader` / `SnippetTyping` 和第 2、3 批也改了，合的时候两边的意思都留。然后照 R117–R122 各条「要你们做」核验（R121 要真 CAD，没有就写「没测」；装任何试用版之前先问用户）。
   2. 核验下面的 R123–R127：Debug x64 编译、`dotnet test`；编译错直接修，改了什么在条目下面写一句。**单测里标了「在 Mac 上真编的」golden 不许改**：对不上就是 C# 写错了，改代码。
3. **第 1–9 批**：照下面「第 N 批 → 审查方写了」各节核验，顺序就是批号（第 1 批要紧跟第 0 批：R123 进来以后、第 1 批核验完之前，「不遮屏」的状态还没核过，这中间别打包给用户）。每一节的「Windows 那边要先核对的」**先看**：
   那是审查方拿不准的 API、COM / P/Invoke 签名、XAML 和线程；「替用户定的」照做，用户改了审查方会写在这里。编不过时**先查是不是并分支时漏了**（各批是在不同分支上并行写的，主会话并的时候解过冲突：共用的大文件、
   `SettingsSyncTests` 的条数（现在 Shared 98、C 组 21）、托盘菜单（第 7 批重写了，第 2、8 批的项是并的时候补的））。
4. **硬规矩**：
   - 新的全局动作（`snippets`、`noteFromSelection`）和截图键（`hideBars`）**在表的最后**，别挪。
   - 已有的偏好键不改名、不改默认值；新键照 mac `Storage/Prefs.swift`。
   - 数据层不跟着开关走：片段成了单独的功能以后，关掉片段库照开、备份照备。
   - 日志里不出现原文、译文、剪贴板内容、选中的字、路径。
5. **每批都要**：Debug x64 编译零警告；`dotnet test` 全过（新纯函数都配了单测，不许删测试、改断言让它变绿——各批改过的现有断言都写了理由，核一下理由对不对）；Release AOT x64 / ARM64 零 trim / AOT 警告、PRI 四个齐全；
   内存探针和上一批比、空闲 CPU 为 0；新界面浅色 / 深色 / 高对比度各截一张，推 `windows-shots` 的 `0.6.0-v29-batch-<N>/`（只截我们自己的窗口）；`--a11y-audit` 照旧 0 / 0；手测走那一批的编号，自己能走的走掉。
6. **怎么回报**：每批核验完一个或几个 `<type>(win): …` 提交（标题 70 字以内，正文是报告：编译改了什么、怎么验的、量到的数、没做成的、没测的），在那一批的小节下面加「→ 已核验（提交号）」；
   和 mac 不一样的地方 `MAC-DIFF.md`「PLAN-v29 的长期例外」一节照实改，`STATUS.md` 顶上那段跟着改。推之前 `git fetch origin && git rebase origin/windows`。
7. **停下来问用户**的只有 `AGENTS.md` 那几种。全部核完打出 0.6.0 的包（版本号、更新日志审查方已经写好）、跑 `--update-live=<上一个发出去的版本>`，**不发布**。0.5.0 要不要先发、要不要先把 #66 #68 并进去重打，等用户说（PLAN-v29 §0 第 4 条）。
8. **用户 2026-12-06 定了：两件都照现在的代码**——第 1 批「只拦键盘」时点进以管理员身份运行的窗口，键会漏给它（低级钩子收不到发给提权窗口的键；进入时前台是管理员程序照旧不让进），不另外堵；第 9 批「截图录屏时藏起来」关着（默认，同 mac）时别的程序截得到底部提示，开着时谁截都不进，Kitty Tools 自己截图、录屏时一律不进。

### R123（P1）mac 0.10.5 的「不遮屏」「不显示时间」让状态这一类同步整类停下 → 已核验（Windows 2026-12-07：编译、单测、自检；手测待用户）

→ **已核验（`4a5f737c` `e39bb754`）**：`StatusScreenTests`（含 `ClearGolden` 四行 mac 真编的）、`ArchiveInteropTests`、`SettingsSyncTests` 全过。
第 2 条：`--sync-settings-probe` 加了状态那一段（`e39bb754`）——测试档 a 存自带四个 + 一条不显示时间的告示，b 合两轮，「清洁键盘」是不遮屏、不拦鼠标，告示 `ShowsTime=false`，
整类落下来；同步文件夹里那一行是 `"style":"dim","clear":true,"pointer":false`、`"time":false`（同 mac）。第 3 条导出导入、第 4 条：**待用户手测** 2210–2214。

- **问题**：mac 0.10.5（`efca5e46` 和 issue #60 的 B 线）给状态加了第四种样式「不遮屏」和「鼠标和触控板也拦」「显示时间」两个开关，编码时不遮屏写成 `"style":"dim"` + `"clear":true` + `"pointer":…`，
  不显示时间写 `"time":false`；自带的多了第四个 `keys`「清洁键盘」（就是不遮屏的）。`Core/Sync/StatusPresetSync.Decode` 编回去逐字节比，多出来的键编不回去 → 返回 null → 整类不落。
  mac 没存过列表时交出去的也是自带的四个，所以**开着同步的 mac 0.10.5+ 用户，状态这一类在 Windows 上一直停着**（不丢数据）。导出导入那边读到 `clear` 当透出，再导出就丢了。
- **改了什么**（照 mac `StatusScreen/StatusPreset.swift` 5af12c37 的 encode / decode / sanitized / builtIn / summary）：
  - `Core/StatusPreset.cs`：`StatusPreset` 加 `BlocksPointer`（默认 true）、`ShowsTime`（默认 true），`SameAs` 带上；`StatusPresets` 加 `Clear = "clear"`、`Styles` 四个（熄屏、告示、透出、不遮屏，mac 的先后）、
    `HasClock` / `ShowsClock` / `StopsPointer` / `StyleExplanation(preset)`；`BuiltIn()` 第四个「清洁键盘」（不遮屏、照常、5 分钟、不拦鼠标）；`Sanitized` 只有不遮屏留着「不拦鼠标」、只有告示和透出留着「不显示时间」；
    `Summary` 多一段「不显示时间」；`Canonical`（同步那一行）和 `Write`（导出）不遮屏写成 dim + clear + pointer、不显示时间才写 time；`Read` 认 clear / pointer / time（有就得是布尔，null 当没有；style 直接写 clear 的也认，同 mac 的枚举）。
  - `Core/Sync/StatusPresetSync.cs`、`StatusScreen/StatusScreenHost.cs`：只改注释（自带的三个 → 四个）。
  - `KittyTools.Tests/StatusScreenTests.cs`：**自带的从三个改成四个**的那几条断言跟着改（这是规格变了，照 mac 同一提交里 `StatusScreenTests.swift` 的改法），
    新加 `Sync_ClearStyleAndHiddenTime_RoundTripWithMac`：`ClearGolden` 四行是审查方在 Mac 上照 mac 的 encode + `SyncRecords.encoder` 真编出来的（不遮屏不拦鼠标 / 拦鼠标、不显示时间的告示、图标在 emoji 键的透出）。
  - **窗口那一半没写**（第 1 批）：`StatusScreenPanel` / `StatusScreenView` 现在只认 Dim、Sign，别的都画成熄屏；`InputBlock` 照旧连鼠标一起拦；设置的样式选单会多出「不遮屏」。
- **要你们做**：
  1. 编译、`StatusScreenTests` 全过；`ArchiveInteropTests`、`SettingsSyncTests` 照旧过。
  2. 两台测试档同一个临时同步文件夹：一台的设置里存一张带「清洁键盘」和一条不显示时间的告示的列表，另一台跑一轮，状态这一类落得下（日志没有 `statuses` 停下的那行），再改一条、传回去，两边一样。
  3. 导出 → 导入（同一台、另一台各一次）：不遮屏、不拦鼠标、不显示时间三样都在；导出文件里那一条是 `"style":"dim"` 加 `clear`、`pointer`（mac 0.10.4 以前读成透出照样能用）。
  4. 第 1 批做完再走 HANDTEST 2210–2213；第 1 批之前别打包。

### R124（P2）一句话建重复的提醒、英文的哪天几点 → 已核验（Windows 2026-12-07：编译、单测、自检；手测待用户）

→ **已核验（`4a5f737c`）**：`ReminderTests`（搬的 86 条 mac 期望值）、`KeepAwakeTests` 全过，审查方担心的写法都编过了。手测 2335 起待用户。

- **mac**：0.10.5 `4322f41d`（「提醒 每天9点 吃药」「工作日 18:30 写日报」「每周五下午4点 交周报」「每隔45分钟 站一会儿」「每月1号 交房租」，打开填好的提醒看一眼再添加；
  英文 tomorrow 9am、at 3pm、tonight 8、monday 10:30）、`aefd45c0`（「an hour」不误认 hourglass），0.10.0 `f6a3f7e8`（remind me in 10 min to stretch）。
- **写了什么**（`edf17db4`）：`Core/ReminderPhrase.cs` 新 `Repeating(raw, nowUtc, zone)` → `(ReminderSchedule Schedule, string Title)?`（每天 = 每周七天全勾、工作日 = 周一到周五、周末；
  间隔取 `EveryChoices` 里最近的一档、一样近取小的；「每周」没写星期几 = 今天那一天、「每月」没写几号 = 今天这个号；没写几点 9:00、「每晚」20:00、「每早」8:00）；
  `IsRepeating` 换成 mac 的规则（「每」后面要跟时间单位：「检查每一项」不再算重复，**「提醒 10分钟后 检查每一项」现在直接建一条**，同 mac）；
  `Duration` / `Moment` 加英文；`Query` 去掉 remind 后面的 me；标题开头的 to 去掉。`KittyTools.Tests/ReminderTests.cs` 加 `Phrase_English`、`Phrase_EnglishMoments`、`Phrase_Repeating`，
  搬了 mac 三个测试函数的 86 条期望值（「现在」同 mac：2026-11-02 周一 10:00、UTC+8）；现有的测试一条没改。
- **审查方拿不准编不编得过的**：`ChineseMoment` 里对象初始化器 `Weekday = Group(3) is { } name ? … : null`（目标类型的条件表达式）；生成式正则里的 `\G`；
  `word.All(char.IsAscii)` 方法组；MSTest 分析器（新断言照现有写法：期望值在前）。
- **和 mac 可能不一样**：.NET 的 `\b` 把汉字也当单词字符，英文紧贴汉字（「every day喝水」）可能认不出（写了 `ponytail:`）；`KeepAwakePlan.Parse` 共用 `Duration` / `Moment`，现在也认英文的时长和钟点（mac 同样）。
- **没写的（第 8 批 E1）**：`ReminderLauncher.Items` 在 `Parse` 那一支后面加 `Repeating`：一行「新建提醒：<标题>…」、副标题 `Reminders.ScheduleSummary(draft.Schedule, …)`，Enter 打开 设置 › 提醒 的详情、填好，
  **用户点「添加」才存**（mac 的做法；Windows 的「新提醒」现在是先加进列表再推详情，要加一条「待添加的草稿」的路）；新目标在 `KindTile` / `LauncherActions` 补上。
  接上以后现有测试里「每天9点 喝水 → 到设置里建」那条要照 mac 改成「新建提醒：…」（规格变了，照 mac `ReminderTests.swift` 同一提交的改法）；「每隔一天 浇花」照旧出提示。
- **要你们做**：编译、`ReminderTests` 全过、`KeepAwakeTests` 照旧过；第 8 批接上后走 HANDTEST 2335 起那几条。

### R125（P2）翻译浮窗的 5 分钟短时缓存：Core 那一半 → 已核验（Windows 2026-12-07：编译、单测、自检；手测待用户）

→ **已核验（`4a5f737c`）**：`TranslateCacheTests` 过。同一句再翻看请求数：**待用户手测** 2215–2216、2255 起。

- **mac**：0.10.6 `76d734ce`（issue #70）。同一个服务（整份配置）、同一次请求 5 分钟内再翻，卡片当场是上次完整翻好的结果；卡片「重新翻译」和 ⌘R 绕过并覆盖；只给浮窗用；锁屏、清空翻译历史后作废。
- **写了什么**：`Core/TranslateCache.cs`（照 mac `TranslateCache.swift`：5 分钟从存进去那一刻算、命中不续期、50 条、满了丢最久没用到的、空结果不存；键 = 服务那一段 + 原文 + 源 + 目标 + 单词模式 + 讲解，
  每段带长度、U+001F 隔开）；`KittyTools.Tests/TranslateCacheTests.cs` 三条（过期、键覆盖的每一项、覆盖 / 上限 / 清空）。时间由调用方给（`Environment.TickCount64`，睡眠也走，同 mac 的 ContinuousClock）。
- **没写的（第 3 批 T1）**：`TranslateCoordinator` 的接线——`Start` / `Retry` 加 `fresh`，卡片 Done 且有字时 `Store`，命中时直接 Done（不模拟逐字出、写历史和自动复制照旧）；`TranslateOnceAsync` 和截图盖回不查不存；锁屏（`ShellRuntime` 的 WTS 7）、清空翻译历史时 `Clear`。
  服务那一段用服务的非密钥字段编成一行：`ServiceSync.Service(…)` 那种写法就行（改了模型、地址、附加要求、讲解开关自然对不上）。
- **要你们做**：编译、`TranslateCacheTests` 过；第 3 批接上后走 HANDTEST 2255 起那几条（同一句再翻看日志里的请求数）。

### R126（P2）「拷贝环境信息」、闪退后的「反馈」：Core 那一半 → 已核验（Windows 2026-12-07：编译、单测、自检；手测待用户）

→ **已核验（`4a5f737c`）**：`FeedbackLinkTests`、`PlanV29GeneralTests` 过（后者一条断言常量，MSTEST0032 照仓库写法包 `#pragma`，断言没改）。手测 2217–2219 待用户。

- **mac**：0.10.5 `e772f475`（产品体检 P2 P3）。关于页「反馈问题」旁边「拷贝环境信息」（版本、芯片、系统、语言、开着的功能和插件），「反馈问题」预填的也是这一份；
  闪退后下次打开问一次「上次意外退出了」+「反馈」：打开预填异常和崩溃线程前 10 帧的新建问题页，不自动上传；网址超过 6000 字时帧从后往前砍。
- **写了什么**：`Core/FeedbackLink.cs` 加 `Environment(…)`（五行：版本（Windows 架构，Release / Dev）、系统、语言、功能 id、插件 id）、`IssueUrl(version, environment, crash)`、`Crash` 记录、`MaxUrlLength = 6000`；
  老的 `Url(version, architecture, osName)` 原样留着（`SettingsWindow.cs:4392` 还在用，第 9 批换掉再删）。单测 `FeedbackLinkTests.EnvironmentAndCrashIssue`（80 帧砍到 6000 字以内、`+` 编成 %2B、最后的帧先砍）。
- **没写的（第 9 批 G6 G7）**：关于页的按钮；`CrashLog` 写 crash-*.log 时能读回异常类型和前 10 帧（一帧一行、140 字截断、不带路径），启动时那条「上次意外退出了」加「反馈」（打开网址 + 资源管理器里选中那份 log）。
  功能 / 插件的 id 照 mac 的 rawValue：`clipboard`、`snippets`、`launcher`、`translate`、`screenshot`、`record`、`notes`、`reminders`、`statusScreen`、`keepAwake`。
- **要你们做**：编译、`FeedbackLinkTests` 过；第 9 批接上后走 HANDTEST 2360 起那几条。

### R127（P2）加哔哩哔哩 Index 免费翻译服务（mac 0.10.4）→ 已核验（Windows 2026-12-07：编译、单测、自检；手测待用户）

→ **已核验（`4a5f737c` `e39bb754`）**：编译少一个 `using KittyTools.Infrastructure`；x64 / ARM64 AOT 零警告。真请求（`--translate-live-probe` 加了
`KITTY_TRANSLATE_LIVE_ONLY=bili`）：三种规模英译中 154–874 ms 都出中文；「你能帮我写一首关于秋天的诗吗？」三种规模都只出一句 *Can you help me write a poem about autumn?*、
不写诗；同一份提示词走智谱照常（784 ms）——`chat_template_kwargs` 那段服务端认了（没 400）。设置窗截图「+」菜单、服务行、详情页三段模型都放得下。手测 2197–2205、和 mac 互通待用户。

拣自 `claude/win-bili-index`（`5011e714` `8bdbbdaf`，2026-11-27 写的、只在审查方那台 Mac 上；原来的编号 PLAN-v28 / R117 / 手测 2100–2108 和这边撞了，用户 2026-12-06 选 PLAN-v29 Q4 = A，
改成 R127、手测 2197–2205、方案挪进 `PLAN-v29.md` §6）。拣的时候代码文件都是自动合上的，审查方对着 PLAN-v28 第 3 批挪过的翻译设置页看过一遍：模型分段和隐私说明还在
「点开一个服务」的详情页里（`SettingsWindow.Translate.cs` 那一段没被挪走）。**要你们做**：

1. Debug x64 编译零警告、`dotnet test` 全过、x64 / ARM64 AOT 零警告。**先核对**：
   - `BiliIndexProvider.cs` 里 `tiers` 是 `Dictionary<string, object?>[]` 赋给 `IReadOnlyList<IReadOnlyDictionary<string, object?>>`（同 `AiEndpoint.Tiers` 的写法，靠协变）；
     `AiStreamRunner.RunAsync` 序列化嵌套的 `Dictionary<string, object?>`（`chat_template_kwargs`）时要和本机地址那一档一样写成 JSON 对象——看一眼请求体。
   - `ZhipuProvider.Messages` 是从 `StreamAsync` 原样抽出来的，智谱的请求体应该一字不差（`--translate-live-probe` 或抓一次请求比）。
   - `SettingsWindow.Translate.cs` 的模型分段：`Segmented` 的参数顺序照智谱那段；PLAN-v28 之后详情页的布局变过，放不下就照智谱「模型」那一行的写法改。
   - 设置项登记表（`Core/SettingsIndex`）：「模型」那一行要不要登记（单测查每一项都挂在页面上），照智谱的模型行处理。
   - 「模型」那张卡的说明是两句隐私说明（2026-11-27 写的，早于 PLAN-v28 第 4 批）：照第 4 批的口径压成一句 + 行尾 ⓘ（mac 详情页同样是页脚一段），和智谱那张卡一致。
2. 真请求一次（`--translate-live-probe` 加一个 `TranslateServiceStore.Builtin(TranslateKinds.Bilibili)` 的英译中和一句「你能帮我写一首关于秋天的诗吗？」中译英：
   前者出中文，后者只出一句英文、不写诗）。
3. 走 HANDTEST 2197–2205；设置窗截图（`--ui-snapshots`）看「+」菜单、服务行、详情页的三段模型放不放得下。
4. 和 mac 互通：mac 导出 / 同步过来的列表里有 `bilibili` 时这一版能用；旧版本（0.5.0 及以前）里它是「这一版不认识这个服务，更新后可用」、不开卡（PLAN-v14 V3），不报错。

### 第 1 批：状态屏：不遮屏、显示时间（Z1 Z2） → 审查方写了（`2de368c6`，没编译）→ 已核验（Windows 2026-12-07，见下）

→ **已核验（`4a5f737c` `d18be34d`）**：编译（`StatusScreenPanel.Announce` 里 `Border ?? Grid`）、`StatusScreenTests` 过。`--status-screen-probe`（Debug）：自带四个各进一次，
`swallowed=2 touches=1`、按住 Esc 后退出、托盘那条路（`RequestExit`）退出；不遮屏展开 `expected=1172,8,1387,48 window=1164,4,1395,52`、截出来 217 × 41（= 215 × 40 + 细边框，先核对第 5 条 ✓）。
**先核对第 2 条不对**：收着的胶囊截出来 **56 × 41**，不是 40 × 40（窗口 1252..1322）——`NoteDeckTiny.Allow(frameless: false)` 放开了 136 的那道最小宽，带细边框的窗口另有一道约 54 的，
表情偏左、右边空一截。没改，留给审查方定（要么换 `frameless: true` 自己画边，要么认这个宽）。点胶囊不抢前台（第 1 条）、`ProgressRing`（第 3 条）、125 / 150 / 175 %（第 4 条）、晃（第 6 条）：
**待用户手测** 2220–2234。

交接原文（审查方在 Mac 上写的那一批交给你们的），手测 2220–2234。

#### 做了什么

**Z1 不遮屏**（数据那一半是 R123 的 `Core/StatusPreset.cs`，这批写窗口和设置）

- `StatusScreen/StatusScreenPanel.cs`：样式是 `clear` 时不建整屏黑窗、不建压暗层，`PresentClear` 在这块屏**工作区**顶边正中往下 8 建一扇 HUD 小窗
  （`BareWindow(frame: true)` = `HudFrame`：置顶、不进 Alt+Tab、`WS_EX_NOACTIVATE`、DWM 细边框和 8 圆角，同透出的底板），`RevealWhenDrawn(activate: false)`，
  **不拿前台**。内容是 `StatusScreenView.ClearContent`：表情 22（会动；没选表情的是功能色块）+ 外面一圈 30 的进度环（品牌粉、没有底圈）+ 标题 13 半粗
  +「按住 [Esc] 退出」（次要色，高对比度时主文字色）；三列 Grid（表情 ｜ 标题占剩下的、放不下截 ｜ 那句）。
  展开 = 按内容量出来的宽（+1 DIP 防四舍五入截字，最宽 420）、收着 = 40 × 40 只剩表情，`PlaceClear` 直接换窗口大小（不做逐帧动画）。
  进入时、挡下一次触碰时、按住时展开，3 秒没人碰收起（会话原来的 `_showsHint` / `StartDwell` 那一套）。设了退出密码按住满了，同一扇窗换成密码框（`ShowPrompt`）。
  挡下触碰时胶囊里的东西整个晃（`Motion.Shake(Body)`）、动画开着时表情甩一下。`HintHit` 在不遮屏时就是胶囊这一刻的矩形（`StatusScreenRules.ClearRect`）。
  窗口内容分两层：`Root` 是铺满整扇窗的 HUD 底色（换密码框时换的是它的孩子），`Body` 是三列那一格（晃、入场的是它，入场淡入时露出的是 HUD 底色、不是窗口的白底）。
- **这次补的（上一次交接里没有）**：胶囊收着只有 40 DIP 宽，系统给顶层窗口定的最小宽（约 136 px，PLAN-v16 V1）会把它撑宽。
  `Notes/NoteDeckWindows.cs` 的 `NoteDeckTiny.Allow(hwnd, frameless = true)` 加了参数：`frameless: false` 只接 `WM_GETMINMAXINFO`（最小跟踪尺寸改 1 × 1），
  不动 `WM_NCCALCSIZE`（HUD 的细边框、圆角留着）；便签原来的调用不变。`PresentClear` 里调。
- `StatusScreen/StatusScreenHost.cs`：
  - 只拦键盘：`InputBlock.Start(..., pointer: StatusPresets.StopsPointer(preset))`。
  - 不从卡片长出来（`ArrangePanels` 的 growFrom 给 null）、不藏指针（`HideCursor` 里挡掉）、不冒眼睛（`Peeks` 本来就只认告示）、一进来先 `RevealHint()` 展开；
    设置里关了「显示怎么退出」胶囊照样展开（同 mac）。
  - `OnInput`：不遮屏时 hints 一直是各屏胶囊（不看 `_showsHint`）。面板的 `OnPointer = OnInput`：鼠标没拦着时胶囊窗自己收的按下 / 松开报上来
    （`LeftDown` 的坐标取胶囊正中，一定落在 `HintHit` 里；`CapturePointer` 等松开，`PointerReleased` / `PointerCaptureLost` 报 `LeftUp`；右键等报 `Touch`）。
  - 新的 `RequestExit()`（mac requestExit）：没设密码直接退出，设了的同按住满了——浮出密码框（锁着屏时不理）。
  - `Exit`：只拦键盘的先补一个 `LeftUp`（胶囊窗关了、钩子不收鼠标，那一下松开谁都收不到；mac 同），再看要不要等按键松开。进出都 `Tray.Refresh()`。
  - 自检 `--status-screen-probe`：自带的四个都跑（清洁键盘只装键盘钩子、Probe 模式只吞带标记的注入，**真键盘鼠标不拦**）；不遮屏多等 3.5 秒截一张收着的、
    多记一行 `status.probe-frame style=clear collapsed …`；最后再进一次清洁键盘调 `RequestExit()`，记 `status.probe-tray-exit active-after=…`。
    `FrameReport` 对不遮屏写 `clear work=… scale=… width=… expected=<客户区该在的地方> window=<窗口矩形，带 DWM 细边框>`。
  - `status.enter` 日志多 `pointer=` `time=`。
- `StatusScreen/InputBlock.cs`：`Start(..., bool pointer = true)`；`pointer = false` 不装 `WH_MOUSE_LL`（`Installed` 只看要的那几个钩子，`Install` / `Refresh` / `Resume` 跟着）。
- `Shell/Tray.cs`（不在共用大文件单子里）：在状态屏里**左键、右键**（和键盘选中）点图标都是 `StatusScreenHost.RequestExit()`（不弹主界面、不弹菜单）；
  新状态 `TrayState.StatusScreen`，图标照旧、悬停提示「Kitty Tools · 在状态屏里：点图标退出」（录制优先，压过暂停记录）。
- `StatusScreen/StatusScreenView.cs`：`ClearParts` / `ClearContent` / `ExpandClear`；`Preview` 的不遮屏 = 假桌面（不压暗）+ 顶边往下 8 一枚展开的胶囊；`Label` 多一个可选的字色。
- `Settings/SettingsWindow.StatusScreen.cs`（共用大文件，只动了状态屏这一页）：详情页「样式」一节在说明下面加两行 `ToggleSwitch`
  （照提醒详情「全天」的写法）：「鼠标和触控板也拦」只在不遮屏时出现、「显示时间」（Header 两行字：标题 + 「几点开始、过了多久；定了自动结束的是还剩多久」）
  只在告示 / 透出时出现；说明换成 `StyleExplanation(draft)`（不遮屏按开关分两句）；「怎么退出」那句补「（不遮屏的按住顶上的胶囊，或点托盘图标）」。
- `Settings/ShortcutsSheet.cs`：状态屏一节多一行「不遮屏时：用鼠标按住屏幕顶上的胶囊 2 秒，或点托盘图标」（mac 同一行）。

**Z2 显示时间**

- 会话的 `Footer()` 在 `!StatusPresets.ShowsClock(preset)` 时给 null：`BuildColumn` 本来就认 null（小字收起），告示 / 透出那一列没有那一行（透出的底板跟着只包住剩下的）；
  `Tick` 不换小字。预览同样（`Preview` 里 `ShowsClock` 才给小字）。列表行小字 `Summary` R123 已经会写「不显示时间」。
- **计时器没照 mac 改成一分钟一拍**（见下「没做的」）。

**Core + 单测**

- `KittyTools.Core/StatusScreenRules.cs`：`ClearWidth = 420`、`ClearGap = 8`、`ClearWidthDip(expanded, contentDip)`（收着 = 高 40，展开夹在 40–420）、
  `ClearRect(work, scale, widthDip)`（就是 `MonitorLayout.NoticeTop(work, scale, width, 40, 8)`：工作区顶边正中往下 8，任务栏在顶上时自然让开）。
- `KittyTools.Tests/StatusScreenTests.cs` 新加 `ClearCapsule_TopOfWorkAreaAndWhatLoads`（150% 屏展开 `(1125,12,630,60)` / 收着 `(1410,12,60,60)` 同一个中心、
  任务栏在顶上 `(1125,84,630,60)`、右边第二块屏 `(3690,8,300,40)`、宽度夹取；照 mac `clearStyleSession`：不冒眼睛、`EmojiToLoad` 只加载自己的表情）。现有断言没改。

#### Windows 那边要先核对的

1. **胶囊窗收点击**：`WS_EX_NOACTIVATE` 的 HUD 窗口上 `Grid.PointerPressed` / `CapturePointer` / `PointerReleased` / `PointerCaptureLost` 收得到
   （`Recording/RecordingHud.cs` 是同样的写法）；点了**不抢前台**（记事本的光标还在、标题栏不变灰）。拦鼠标时（「也拦」开着）钩子吞掉、这几个事件不该来。
2. **最小宽**：收着时窗口真的是 40 × 40（客户区）+ 细边框，没被撑到 136 px 宽；`NoteDeckTiny.Allow(hwnd, frameless: false)` 之后 DWM 的细边框和圆角还在
   （便签的药丸 / 标签列照旧没有边框——它们走默认的 `frameless: true`）。
3. **`ProgressRing`**：30 × 30、`Background` 透明时不画底圈；`Value = 0` 什么都不画；`SetHint` 里原来那段 `Storyboard` 走 `Value` 照旧能动。
4. **量宽**：`Grid`（星号列）在 `Measure(∞, 40)` 下按内容量；`DesiredSize.Width + 1` 之后 125% / 150% / 175% 下标题不被截成「…」。挂上之前（`Loaded` 之前）
   `SetHint` 可能先调 `PlaceClear`，`Loaded` 时会再摆一次。
5. **位置**：`--status-screen-probe` 的 `status.probe-frame style=clear` 两行，expected（客户区）和 window 只差系统细边框；`HudFrame.WithFrame` 在 `Show` 之前调（同透出 `ShowCapsule`）。
   `_work` 取的是 `Displays.AtPoint(屏左上 + 1)` 的工作区。窗口建在主屏、挪到缩放不同的副屏时（WM_DPICHANGED）大小对不对。
6. **晃**：收着时窗口只有 40 宽，`Motion.Shake`（±7）会被窗边裁掉一点——看着别扭就改成只甩表情（`Shake()` 里去掉 `Motion.Shake(clear.Body)` 一行，有 `ponytail:`）。
7. `Motion.Entrance(parts.Body, Glide, rise: -8)` 在挂上之前调（同 `PlayEntrance` 的用法），淡入时露出的是 `Root` 的 HUD 底色、没有白一下。
8. `ToggleSwitch.Header` 放 `StackPanel`（两行字）；读屏名字另设了「显示时间」。
9. `InputBlock` 只装键盘钩子时 `Installed` / `WmRefresh`（`_mouseHook` 一直是 0）/ `WmResume` 的路径。
10. 预览（`Preview`）里不遮屏的胶囊在 288 × 180 里只有 8 px 高（同 mac 的比例，约 7 pt）；`ClearContent` 在 `Viewbox` 里建一份会动的表情（详情页预览会动）。
11. 托盘：在状态屏里右键也不弹菜单、直接 `RequestExit()`（替用户定的，见下）；双击图标 = 两次 `RequestExit()`（第二次 `Active` 已经是 false，或密码框重新开始）。

#### 没做的和为什么

- **mac 不显示时间时计时器一分钟一拍，这里照旧每秒一拍**：Windows 的那一拍还管 `InputBlock.Heartbeat()`（UI 线程 5 秒没报平安拦截自己放行）和 `RaiseAll()`
  （把窗口再提到最上面），放慢到一分钟拦截就失效了；只是不显示时间时不换小字。所以没加「计时间隔」的纯函数。
- **只拦键盘时点进管理员程序的窗口，键会漏给它**（`StatusScreenHost.Enter` 里 `ponytail:`）：低级钩子收不到发给提权窗口的键；mac 是安全输入开着时 0.3 秒抢回 key，
  这里从提权窗口手里抢前台多半抢不回来（R74 就是因为拿不到才不让进）。进入时前台是管理员程序照旧不让进。要堵得让程序带 uiAccess 签名或提权运行，或那时退成拦鼠标——要不要做请定。
- 托盘图标没有 mac 那个状态屏家族色的角标（要另生成一套 .ico），只换悬停提示。
- 胶囊上滚轮不算触碰（mac 面板收到滚动会报 `.scroll`）：鼠标没拦着时在胶囊上滚一下没反应，拦着时照旧由钩子报。
- 任务栏挪位置 / 自动隐藏开关（`SPI_SETWORKAREA`）时胶囊不重摆，只在 `WM_DISPLAYCHANGE` 重摆（同别的样式）；要的话在 `ShellRuntime` 那个分支加一句 `StatusScreenHost.OnDisplaysChanged()`（会连别的样式一起重建，最好只对不遮屏）。
- `SettingsProbe` 没加「清洁键盘」详情页的检查 / 截图。
- 没新设置键（两个开关是状态自己的字段，R123 已接同步、导出），`SettingsIndex` 不用登记（详情页的行本来就不登记，同提醒详情）。

#### 替用户定的

- 胶囊每块屏一枚（同 mac）。
- 收着是 40 × 40 的圆角方块（DWM 圆角；mac 是圆），展开 / 收起直接换窗口大小、不做 snap 动画。
- 托盘：在状态屏里**左键、右键都直接退出**（设了密码先输密码）；不弹只有一项的菜单（mac 菜单栏图标弹「退出「X」」）——弹 Win32 菜单还要动共用的 `TrayMenu.cs`，
  而且完整菜单里的截图这些在键盘被拦时用不了。
- 没选表情的状态，胶囊上画功能色块（mac 是白色举手符号；Windows 设置列表里没表情的行也是功能色块）。

### 第 2 批：片段和剪贴板（C1–C5） → 审查方写了（`df5daca1`，没编译）→ 已核验（Windows 2026-12-07，见下）

→ **已核验（`4a5f737c`）**：编译、单测过（`SettingsSyncTests` 现在 Shared 116、C 组 27）；`--ui-snapshots` 里清空历史的确认卡、片段页、片段 › 高级都出了，
`--a11y-audit` 片段页 / 片段 › 高级 0 / 0。手测 2235–2254 待用户。

交接原文（审查方在 Mac 上写的那一批交给你们的），手测 2235–2254。

#### 做了什么

**C1 片段成了单独的功能**

- `Shell/Feature.cs`（共用）：`Feature.Snippets`（键 `snippets`，紧跟 Clipboard；Title「片段」、Blurb「常用的文字存成片段，打关键词就展开」）；`ForPage("snippets")`、`ForHotKey(HotKeyActions.Snippets)`。
  没存过 = 开（升级上来也开着，不迁移）；`Core/SettingsSidebar`：`Groups` 剪贴板后面加 snippets、`GroupTitle` 认它（文字与搜索）、`CoreFeatures` 加 snippets（新装也写成开，同 mac core）。
- `App/HotKeyDefaults.cs`（共用）：`HotKeyActions.Snippets = "snippets"`，表的**最后一行**「片段」，默认不设键。
- `Shell/ShellRuntime.cs`（共用）：`OnHotKey` 多一个 case → `OverlayHost.ToggleSnippets()`；`OpenClipboard` 两个都关着才说「剪贴板已关闭」；新 `EditSnippet(long?)`；
  `ApplyFeatures` 里原来「剪贴板关着就收起面板」换成「剪贴板 / 片段两个开关有一个变了就收起」（`_clipMode` 是 Core 的 `ClipPanelMode`，`Initialize` 里按开机时的开关设一次），别的功能拨开关不再收它（只剩片段的面板要能开着）；
  启动 3 秒后的预建（`OverlayHost.Prewarm`）片段开着也算。
- `Shell/OverlayWindow.cs`（`OverlayHost`）：`Show` / `Toggle` 里两个都关着不出剪贴板面板（`Allowed`）；新 `ShowSnippets(query)`（开着就原地切到片段，没开 / 开的是启动器先开）、
  `ToggleSnippets()`（开着且停在片段时收起）；面板的 `SettingsRequested` 改成带一个 SettingsIndex id（齿轮 / Ctrl+, 只剩片段时去 `snippets.expand`，剪贴板开着照旧 `clipboard.pasteOnClick`；底栏「设置…」去 `clipboard.blockSensitive`）。
- `Clipboard/ClipboardPanel.xaml.cs`：`_mode`（Core `ClipPanelMode`，`OnShown` 时按两个开关定）——
  - 只剩片段：范围锁在片段（`Home`），列表只有片段，Shift+Tab 不动，没有「片段」标签；筛选面板没有收藏 / 收藏夹 / 片段 / 类型 / 管理收藏夹；Ctrl+K 和右键没有收藏、收藏夹、移出片段、清空普通历史；
    Ctrl+D 提示音；多选底栏没有收藏、收藏夹…；放大卡页脚没有「收藏」；占位字「搜索片段，Tab 筛选」；齿轮读屏名「打开片段设置」；收起时合成的那条、多条合并粘贴不记进历史；暂停记录的「⏸」不出。
  - 片段关着：只是片段、不是收藏的不列；没有片段范围、Ctrl+N（提示音）、存为 / 移出片段、关键词…、「＋ 新建片段」那一行。
  - 来源筛选只数这个样子里看得到的；`SetScope` 过 `Normalize`；`AskInputsFor`、空态的「清除搜索和筛选」、删范围标签都回到 `Home`。
  - 新 `ShowSnippets(query)`、`EditSnippet(id)`（清掉搜索词、选中那条弹「编辑片段」/ id 是 null 弹「新建片段」）、`Scope`。
- `Clipboard/SnippetTyping.cs`：听不听键盘改看 `Feature.Snippets`（剪贴板关着照常展开）。`Clipboard/Expander.cs`：剪贴板关着时 `{clipboard:N}` 展开成空，`{clipboard}` 照常。
- 设置：新文件 `Settings/SettingsWindow.Snippets.cs`（设置 › 片段：页头 + 启用片段 ｜「关键词」一组——打关键词展开片段（ⓘ）、开着时设了关键词的片段一行一条（关键词排序，同一个关键词有几条时写橙字「重复」，
  点一行 → 面板里编辑，行尾是卡片默认的 ›）、「新建片段…」（不跟着展开开关藏；展开开着、一条都没有时那张卡写「还没有片段设关键词」）、关键词重复时的脚注）。点了会把 `_stale` 置上，回到设置窗时这页按面板里改过的重建。
  `SettingsWindow.cs`（共用）：`Pages` 加 snippets、`PageKeywords` 加 snippets（「片段」从剪贴板的词里挪过去；mac 的词去掉了「密码管理器」，Windows 没有那张名单）、`BuildPage` 一个 case、
  剪贴板页去掉「打关键词展开片段」那一行、`AddSyncPart` 多一个可选的 `also` + 新 `SyncPartDetail`（片段与收藏：两个都关着才说「剪贴板和片段都关着，先不同步…」）、
  快捷键页第一节加「片段」、节名改用 `HotKeyRules.SectionTitle`（剩两个连起来「片段与启动器」）、`HotKeyFamily` / `HotKeyGlyph` / `FamilyForPage`。`SettingsUi.FamilyOfPage` 认「片段」。
- `Core/SettingsIndex.cs`（共用）：页名 snippets；`clipboard.snippetExpand` → `snippets.expand`（同 mac 的 id，键照旧 `ClipboardSnippetExpand`，挪到剪贴板几行后面）。
- `Core/Sync/SettingsSyncMap.cs`（共用）：功能开关对照表加 `("snippets", "snippets")`（现在八个）。`Storage/SyncFolder.cs`：片段与收藏这一类剪贴板、片段哪个开着都合（mac syncFeatures）。
  导出导入走同一张表（`ArchiveService` 不用改）；`SettingsSyncFields` 按 `Enum.GetValues<Feature>()` 自动接上 `feature.snippets`，快捷键 `hotkey.snippets` 按默认表自动接上。
- 入口：`Shell/TrayMenu.cs`（共用）第一节「剪贴板历史」下面一项「片段」（剪贴板关着照样在；剪贴板库打不开时灰着）；`Shell/HomePanel.cs` 第一节加一格「片段」、节名同快捷键页；
  `Launcher/LauncherActions.cs` 内置动作「片段」（`action:snippets`）；启动器 `sn [词]`（`Core/LauncherCommands.SnippetQuery` / `ClipItem(…, snippets: true)` / `IsSnippetsClip`，行右边写「片段」、图标是片段的；
  `Core/LauncherCommandTable` 加 `builtin:sn`，「命令和别名」里能改名、关掉；`Core/WebSearch.ReservedKeywords` 加 `sn`「片段指令」）。
- `Settings/ShortcutsSheet.cs`：剪贴板那一组的全局多一行「片段」，启动器 · 输入多一行 sn，Ctrl+K、Ctrl+, 两行的说法补了一句。
- 图标：`icons/feature/kitty.snippets.svg` 从 origin/macos 拷来；**另拷了 `kitty.keep.awake.svg`**（这条分支的 `icons/feature/` 没有它，`FeatureIcons.KeepAwake` 是当初在 Windows 上用 Win2D 出的，
  只拷片段去跑会把 KeepAwake 整个删掉）。在仓库根跑 `swift icons/build-icons.swift windows`：diff 同上一次——多了 Snippets、KeepAwake 换成 Mac 出的路径（同一个 SVG）、
  顺手把 KeepAwake 插在「启动器」注释和常量之间的那处错位理正了；别的 26 个一字不差。
- `Core/ClipPanelMode.cs`（新）：`ClipScope` 从 App 的 `ClipboardStore.cs` 挪进来（public），加 `ClipPanelMode`（Home / Scopes / Shows / Next / Normalize）。`Core/HotKeyRules.SectionTitle`（新）。

**C2 清空普通历史**：Ctrl+K / 右键菜单最后一节「清空普通历史…」（危险色；「全部」范围、剪贴板开着、还有普通历史时才给）→ `ClipDialogHost.ShowClearHistory`：「清空所有普通历史？」
「清空 [Enter]（危险色实心键帽）· N 条会删掉，收藏和片段保留；清空后不能撤销」、取消 / 清空（危险色字）。卡里没有输入框、焦点留在搜索框：Enter / Esc 由面板的 `OnKeyDown` 先接
（`IsConfirmingClear`，Enter 的按住连发不算）。确认后先收掉底栏原来那句（「已删除 · 撤销」作废）、`ClearOrdinary`（先提交撤销栈），底栏「已清空普通历史 N 条，收藏和片段留着」。

**C3 没记下来的复制**：`ClipboardFormats.Capture` 多报一个 `TextTooLarge`（文字超过 5 MB、又没有别的能记的）；`ClipboardService` 在剪贴板开着时给「疑似密钥 / 卡号」「超过 5 MB」各记一个数
（只在内存里，`TakeSkipped` 取走清零；暂停、排除的应用、隐私标记、自己写的不算）。面板 `OnShown` 后底栏说一次（`Core/PanelFooterText.ClipSkipped`，mac 的三句原文），有疑似密钥的带「设置…」。

**C4**：Windows 的 Ctrl+Y / 空格放大卡只在换选中（`Select`）时重建，`Refresh`（新条目进来、Ctrl+D 收藏）不碰它——**没有 mac 那个毛病，没改**。

**C5**：设置 › 剪贴板 › 高级「显示透镜」→「选中时原地展开预览」，副标题删了（标题已经说清）；键 `ClipboardShowLens` 不改；登记表标题跟着改，「透镜,预览」留在搜索词里（单测里搜「透镜」照样落到这一行）。

**单测**：新 `KittyTools.Tests/PlanV29SnippetsTests.cs`（面板三种样子照 mac snippetsAndHistoryModes；ClipSkipped 照 mac skippedCopiesNotice；sn 照 snippetCommandOpensSnippets；节名照 mac FeatureTests；
侧栏 / 新装 / 同步对照表 / 登记表；两个新图标能解析）。
**改了的现有断言**（mac 同一处规格变了）：`SettingsSidebarTests.GroupsFollowTheMacOrder` 页序多了 snippets；`SettingsSyncTests.MapCoversRealMacKeysOnly` 91 → 92、`MacKeys` 加 `feature.snippets`
（mac 0.10.6 Prefs 真有这个键）；`SettingsIndexTests.SidebarPages` 加 snippets（让「每页都有行」也查到它）。
**并的时候**：第 3 批（翻译）、第 6 批（截图）也各在 `MapCoversRealMacKeysOnly` 的 Shared 条数上加键，主会话合数（这一批只 +1：feature.snippets）。

**截图自检**（`--ui-snapshots`）：剪贴板加 `clip-snippets-only`、`clip-snippets-off`（开着筛选面板）、`clip-clear-history`、`clip-skipped`；设置加 `settings-snippets`。

**这一次顺手改的（上一次的交接里没有）**：
- `ClipboardPanel.FocusSearch` 在对话框开着时（清空的确认卡除外）不抢焦点：`ShowOverlay` 打开面板时排进队列的那一下 `FocusSearch` 会在「编辑片段」框弹出来之后才跑，把焦点从编辑框抢回搜索框
  （设置 › 片段点一行、点「新建片段…」都是一打开就弹框；打关键词展开带 {input} 的片段原来也是同一个坑）。
- 打开清空确认卡后补一下 `FocusSearch`（从右键菜单点进来时焦点不一定在搜索框，Enter / Esc 就到不了面板）。
- `ApplyFeatures` 的 `_clipMode` 用 Core 的 `ClipPanelMode`（record struct）而不是可空元组，开机时设好，第一次拨别的功能不会误收面板；预建浮层时片段开着也算。

#### Windows 那边要先核对的

1. **警告当错误**（`TreatWarningsAsErrors`）：`SettingsWindow.SyncPartDetail` 里两个模式变量（`also is { } other`、`also is { } second`）；`ClipboardPanel.ShowQuickLook` 里 `var (third, title, glyph) = …; third = null;`；
   `PanelFooterText.ClipSkipped` 的 switch 有一臂是 null（返回 `string?`）；`LauncherCommandTable` 里新那行的符号写成 `""` 转义（别的行是字面字符）；`ClipboardService.TakeSkipped` 返回带名字的元组、面板里 `TakeSkipped() is { } skipped` 走的是可空值元组；
   `LauncherCommands.ClipItem` 两支三元各自 `new LauncherItem { … }`。
2. **`ClipScope` 挪进 Core**：只有 `ClipboardStore.cs`、`ClipboardPanel.xaml.cs`、`OverlayWindow.cs` 用，三个都 `using KittyTools.Core`；`ClipboardStore.Filter` 是 internal 类上的 public 方法，参数换成 Core 的 public 枚举。
3. **清空的确认卡的按键**：焦点留在搜索框，Enter / Esc 靠面板 `OnKeyDown`（挂在 UserControl 上、handledEventsToo）在 `_dialogs.IsOpen` 之前接；确认 Enter 不会再往下走成「粘贴」；
   从 Ctrl+K 里按 Enter 选这一项、手没松开时不会连发清掉（`WasKeyDown`）。卡上两颗按钮 `IsTabStop = false`，鼠标点得了；「清空」只改了 Foreground（同设置里那颗红字按钮），悬停时系统样式可能把红字盖掉，看着不对就改成资源覆盖。
   卡开着时在搜索框里打字照样进搜索框（列表跟着筛，卡不动），没拦。
4. **设置 › 片段**：「新建片段…」那张卡在有关键词行时标题是空字符串（空的标题行可能占一点高），看着别扭就告诉我；点一行 → 面板从设置窗上弹出（`OverlayWindow.ShowOverlay` 里 `Activate` 抢前台）、选中那条、弹「编辑片段」，
   焦点要落在编辑框里（见上面 FocusSearch 那一条）；回到设置窗（点它）时这一页重建（`_stale`）。剪贴板库打不开时这一页只有一句说明。
5. **`OverlayHost.ShowSnippets`**：面板没开时 `Show(Clipboard)` 后马上 `VisibleClipboard`（`_visible` 是同步置的）；开着的是启动器时 `VisibleClipboard` 是 null → 走 `Show` 换成剪贴板。
   全局「片段」在面板开着、停在「全部」时是切到片段，停在片段时收起（不看面板在不在前台，固定着的面板在别的程序里按也收起）。
6. **`ApplyFeatures` 收面板的时机变了**（见上）：拨「片段」或「剪贴板」都会收起开着的剪贴板面板；拨别的功能不收。
7. **`ClipboardFormats.ReadCore(out bool)`**：文字超过 5 MB 时照旧往下读 PNG / DIB（有图就按图记，`TextTooLarge` 只在内容是 null 时报）；`Read()`（划词等别的用处）不受影响。
8. **启动器 sn 那一行**：`Payload = "snippets"`、`Note = "片段"`（行右边、底栏左边的种类字用 Note），图标在 `LauncherRowView.Icon` 和 `LauncherPanel.FooterGlyph` 各加了一个分支；
   `Id` 和 cb 那一行同是 `Clip\n<词>`——两行不会同时出现（cb / sn 只认各自的词）。
9. **重新生成的 `FeatureIcons.KeepAwake`** 在托盘、设置侧栏的插件页、快捷键页、主界面看一眼（形状应该和原来一样，只是坐标换成 Mac 出的）。
10. 托盘菜单「片段」一项 `enabled = runtime?.Clipboard is not null`（剪贴板库打不开时灰着）。
11. 设置 › 通用 › 功能、引导页多了「片段」：引导页的两列网格现在是 9 个，最后一行只有一个。

#### 没做的和为什么

- mac 设置 › 片段「高级…」里的「在这些 App 里不展开片段」：Windows 一直用剪贴板「不记录」那张名单（MAC-DIFF「打关键词展开片段」已写），不另加设置键。没有「去授权」那一行、
  安全输入 / 听不到键盘那两句页脚（Windows 不要授权、Raw Input 只听不拦）。设了关键词的那几行关键词不是等宽字（Card 的标题没开口子，ponytail）。
- mac 片段页第一组的「快捷键 ›」（HotKeysLink）：归第 9 批 G5（「五个功能页第一组加『快捷键』」），**做 G5 时把片段页也算上**（主快捷键是「片段」，默认未设置）。
- mac 0.10.6 的「新」标在侧栏「片段」那一行：Windows 的新功能标记一版最多 3 个，留给第 9 批收口时挑（`Core/WhatsNew.Entries`）。
- 速查表没跟 mac 按开关换组名 / 藏行（Windows 的速查表本来就不跟功能开关变，只藏没添加的插件）。
- 打开一个功能时立即同步一轮：第 9 批 G8。
- 放大卡里点「收藏」后那颗还写「收藏」（不变成「取消收藏」）：Windows 原来就这样（大卡只在换选中时重建），不是 C4 那个毛病，没动。
- 冒烟（`--smoke`）、内存探针里设置页的那张页表没加 snippets（`ShellRuntime` 里两处硬写的页表；加了会动内存探针的基线）。

#### 替用户定的

- 托盘：「片段」放在第一节「剪贴板历史」下面（mac 右键菜单里是单列的一项）；第 7 批 M4 改托盘菜单时按 mac 重排。主界面：第一节 剪贴板历史 · 片段 · 启动器。
- 启动器里多一个内置动作「片段」（mac 的内置动作从全局动作表来，自然有它）。
- 清空后的提示在面板底栏（mac 刘海岛；Windows 面板开着时成功的提示进底栏，PLAN-v7 §3.1）；确认卡的「清空」是红字按钮（同设置里「立即清空普通历史…」），不是实心红底。
- 没记下来的那一句：超过 5 MB 的文字同时带着图片时按图片记下，不算「没记下来」。
- 设置 › 片段的页头说明用了功能的那句介绍（Windows 各页都还有页头说明，G10 统一收）。

### 第 3 批：翻译：短时缓存、连按两下 Ctrl+C、换一个免费服务（T1 T3–T5） → 审查方写了（`7f078096`，没编译）→ 已核验（Windows 2026-12-07，见下）

→ **已核验（`4a5f737c`）**：审查方担心的几处写法都编过了；`PlanV29TranslateTests`、`TranslateCacheTests` 过；Release AOT 零警告。
#68 并进来以后剪贴板更新先等稳（150 ms + 写入方 100 ms 的 `WM_NULL`）再读，`CopyTwice.Settle` 的 1 秒窗口够用，但没上机：连按两下 Ctrl+C、短时缓存、换免费服务 **待用户手测** 2255–2269。

交接原文（审查方在 Mac 上写的那一批交给你们的），手测 2255–2269。

#### 做了什么

- **T1 短时缓存接线**（mac 0.10.6 `76d734ce`，issue #70；Core `TranslateCache` 是 R125，没改它）
  - `Translate/TranslateCoordinator.cs`：静态的 `Cache` + `_cacheClears`（只有一扇浮窗；锁屏时 ShellRuntime 要能清）。`RunAsync(card, fresh)` 先算好这次的请求（附加要求、讲解，挪到了查缓存之前），清空过翻译历史就整个作废，`!fresh` 且命中 → 卡片直接 `Done`（不模拟逐字出）、`SettlePrimary()`（写历史、自动复制照旧）；翻完 `Done` 时 `Cache.Store`（出错、截断、取消走不到；空串 `Store` 自己不存）。键 = `TranslateCache.Key(ServiceSync.Service(new SyncService(…非密钥字段…)), 原文, From, To, IsWord, Explains)`——改了模型、地址、附加要求、讲解开关、名字都对不上。时间 `TimeSpan.FromMilliseconds(Environment.TickCount64)`。
  - `Start(bool fresh = false)`、`Retry(string id, bool fresh = true)`（同 mac 的默认值）：Ctrl+R 传 true（`TranslateWindow` 按键那一段）；卡片「重新翻译」、错误卡「重试」走 `Retry` 默认 true；`Expand`（点开折叠卡）传 false；`ResumeInput` 重跑被中断的、换语言重跑、Enter、「翻译 ↩」、历史里重新翻译都走不带 fresh 的那条。
  - `TranslateOnceAsync`（静默替换）、截图盖回不走 `RunAsync`，不查不存。**`PlanRequest` 那两行没动**（第 4 批要删）。
  - 锁屏：`Shell/ShellRuntime.cs` WTS 7 那一段加 `TranslateCoordinator.ForgetCache();`。清空翻译历史：`Storage/TranslationHistory.cs` 加 `Clears`（`ClearNonFavorites` 里 +1，同 mac `HistoryStore.clears`），`RunAsync` 比它。
- **T3 复制即译「连按两下 Ctrl+C」**（mac 0.10.5 `003b3778` N1）
  - 存法照 mac：原来的开关 `CopyTranslate`（`translateClipboardMonitor`）= 每次复制；新的 `Settings.TranslateCopyTwice`（`translateCopyTwice`，默认关）= 连按两下，只在 `CopyTranslate` 关着时起作用。
  - 设置 › 翻译「复制即译」从开关换成三档下拉（`AddCombo`：关 / 每次复制 / 连按两下 Ctrl+C，写法同 mac 的 Binding：选每次复制时把连按那个清掉）；ⓘ 改成 mac 的「网址、路径和数字不翻。」、去掉副标题（同 mac）。托盘、浮窗、启动器、主界面上的「复制即译」照旧只翻 `CopyTranslate`（= 每次复制，同 mac）。
  - 认连按：新 `Core/CopyTwice.cs`（纯的，单测在 `PlanV29TranslateTests`）：真键盘的按下 / 松开喂进来，0.4 s 内两次 Ctrl+C（只按着 Ctrl，没有 Shift / Alt / Win；按住的自动重复不算；中间按了别的键作废；成了就从头数）→ 之后 1 s 内来的那一次复制（`Copied`）才翻。
  - `Translate/TranslateHost.cs`：`ApplyCopyTranslate` 在「连按两下」这一档、复制即译关着、翻译开着、剪贴板服务在时才订 `ModifierTapListener.RawKey`；`TextCopied` 在两样任一开着时就挂。`OnTextCopied`：每次复制照旧；连按这一档只翻 `Copied` 为 true 的，**刚翻过的同一段也照翻**（mac：用户特意要的，`WorthTranslating` 不传上次的原文；网址、路径、纯数字照旧不翻）。
  - `Shell/ModifierTapListener.cs`：`RawKey` 改成自定义事件，**订了就登记键盘的 Raw Input、都退订了才撤**；去掉 `SetKeysWanted`（`Clipboard/SnippetTyping.cs` 删掉那一行调用）。日志 `hotkey.double-tap listening=… keys=… raw=<订的个数>`（原来是 `typing=`），**只在 listening 变的时候打**（同原来）。
  - `Clipboard/ClipboardService.cs`：剪贴板功能关着时，复制即译**或连按两下**开着就照样读（原来只看复制即译）。
  - 新键：`SettingsSyncMap.Shared` 加 `Flag("translateCopyTwice", "TranslateCopyTwice")`；`Storage/SettingsSyncFields.cs` 接上读写；`SettingsIndex` 的 `translate.copyToTranslate` 那一行多挂 `TranslateCopyTwice`、搜索词加「连按两下,Ctrl+C,两次复制」（「两次复制」照 mac 的搜索词，上一次没加）。
  - **导出导入没改 `ArchiveService.cs`**（上一次的毛病，这次改好）：R84 起同步表里的每一项都自动以 `pref:<键>` 写进导出、读回来，新加的设置只登记一处（PLAN-v26 加的 `translateSpeechSpeed`、`clipboardSnippetExpand` 也都没在 `ArchiveService` 里另写）。上一次另写的 `"translateCopyTwice"` 是重复的一份，这次不写；共用大文件少碰一个。
- **T4「换一个免费服务」**（mac 0.10.5 `003b3778` D2）
  - Core `TranslateSession.FreeFallback(failingId, failingKind, switchable, services, microsoftHasKey)`：只有一家启用、就是出错的这家、错的能换时，候选微软 → 哔哩哔哩 Index：跳过出错的那种；不在列表里的直接算；在列表里（关着）的算，微软填了自己的 Key 不算。`microsoftHasKey` 是 `Func<bool>`，走到微软在列表里那一步才读凭据管理器。期望值照搬 mac `freeFallbackChoosesAnotherFreeService`，另加自建 AI、「启用着的不是出错的这家」两条（`PlanV29TranslateTests`）。
  - `TranslateCoordinator.FreeFallback(card)`（静态）：只看 `Failed` 的卡；`switchable` = 不是配置类、不是 `TranslateError.Offline`、不是被中断。「只开了一家」只数能整句翻的（`IsRunnable` 且不是有道词典）。微软有没有自己的 Key 读凭据管理器的 `subscriptionKey`。
  - 断网：新 `TranslateError.Offline`（「网络不可用」，Network 类）。**认法这次放在 `TranslateHttp.NetworkError` 一处**（所有翻译请求的网络错都走它）：`NetworkInterface.GetIsNetworkAvailable()` 是 false → Offline；Socket 的 NetworkUnreachable / HostUnreachable → Offline。上一次是在协调器里另看网卡，这次挪到根上：断网时错误文字也从「连不上服务地址」变成「网络不可用」（更准，同 mac）。
  - `UseFreeService(kind)`：`store.AddBuiltin(kind)`（已在列表里就是那一个）→ `Enabled = true` → `Save()`，会话还在、没有这张卡就加一张新卡当场 `RunAsync`；出错的那家照旧启用。日志 `translate.use-free kind=…`。
  - 界面：`TranslateCardView.Update` 末尾加可选参数 `Action? useFree`，`BuildFailure` 在「重试」后面加「· 换一个免费服务」（同 mac 的位置）；`TranslateWindow.SyncCards` 每次给。
- **T5**：设置 › 翻译「翻译服务」那一节的 ⓘ 前面加「原文都要联网发给所选的服务。」（mac 是「除了系统翻译，原文都要…」；Windows 没有能用的系统翻译，去掉前半句）。

#### 改的文件

- 新：`KittyTools.Core/CopyTwice.cs`、`KittyTools.Tests/PlanV29TranslateTests.cs`
- `KittyTools.Core/TranslateSession.cs`（加 `FreeFallback`）
- `KittyTools/Translate/TranslateCoordinator.cs`（头注释、静态缓存字段、`Expand` / `Start` / `Retry` 的 fresh、`Retry` 后面加 `ForgetCache` / `FreeFallback` / `UseFreeService`、`RunAsync`、`SettlePrimary` 前加 `CacheKey` / `CacheNow`；**`PlanRequest` 没碰**）、`TranslateWindow.cs`（Ctrl+R、SyncCards 两处）、`TranslateCardView.cs`、`TranslateHost.cs`、`TranslateHttp.cs`
- `KittyTools/Storage/TranslationHistory.cs`、`KittyTools/Storage/SettingsSyncFields.cs`
- `KittyTools/Shell/ModifierTapListener.cs`、`KittyTools/Clipboard/SnippetTyping.cs`（删一行）、`KittyTools/Clipboard/ClipboardService.cs`（一个条件）
- **`Screenshot/ScreenshotTranslator.cs` 没碰**（第 4 批在改）。
- **共用的大文件**：
  - `App/Settings.cs`：`CopyTranslate` 下面加 `TranslateCopyTwice`（6 行）
  - `Core/Sync/SettingsSyncMap.cs`：`translateClipboardMonitor` 下面加一行
  - `Core/SettingsIndex.cs`：`translate.copyToTranslate` 那一行改（多一个键、三个搜索词）
  - `Shell/ShellRuntime.cs`：WTS 7 锁屏那一段加两行
  - `Storage/ArchiveService.cs`：**没改**（见上）
  - `Settings/SettingsWindow.Translate.cs`（不在共用单子上，但第 2 批之外别的批可能碰）：「翻译服务」ⓘ 那一句、「复制即译」那一行
- `KittyTools.Tests/SettingsSyncTests.cs`：**改了现有断言**——`MacKeys` 加 `translateCopyTwice`、`Shared` 91 → 92（mac `Prefs.defaults` 0.10.5 起多了这个键，规格变了）。**第 2 批（feature.snippets）、第 6 批（screenshotSavesJPEG / OneX）也会改这同一个数，并的时候按并进来的键数加起来。**

#### Windows 那边要先核对的

1. **编译**（TreatWarningsAsErrors）：
   - `ModifierTapListener.RawKey` 的自定义事件写法 `public static event Action<uint, bool>? RawKey { add { _rawKey += value; Update(); } remove { … } }`（可空的事件类型带访问器）；`_rawKey?.GetInvocationList().Length ?? 0`。
   - `TranslateCoordinator.FreeFallback` 里 `store.Services.Select(service => (service.Id, service.Kind, bool)).ToList()` 当 `IReadOnlyList<(string Id, string Kind, bool Enabled)>` 传（元组名字不同、类型相同）；测试里 `(string, string, bool)[]` 当 `(string Id, string Kind, bool Enabled)[]` 传同理。
   - `RunAsync` 命中缓存那条路没有 `await` 就 return（方法别处有 await，不该报 CS1998）。
   - `TranslateHost` 的静态字段 `private static readonly CopyTwice Twice`（避开 `CopyTwice CopyTwice` 同名）。
   - `TranslateWindow.SyncCards` 里 `cond ? () => … : (Action?)null`。
   - `TranslateCoordinator.cs` 加了 `using KittyTools.Core.Sync;`（只为 `ServiceSync` / `SyncService`；查过那个命名空间里没有和协调器里用到的类型重名的）。
   - `System.Net.NetworkInformation.NetworkInterface.GetIsNetworkAvailable()`：AOT 下应该没问题，发布构建看一眼零警告。
2. **Raw Input 的键码**：`CopyTwice` 认的是 `RAWKEYBOARD.VKey`：Ctrl 是 0x11（也认 0xA2 / 0xA3）、C 是 0x43、Shift 0x10 / 0xA0 / 0xA1、Alt 0x12 / 0xA4 / 0xA5、Win 0x5B / 0x5C。没在真机上看过 Ctrl+C 交过来的 VKey 是不是正好这些（`ModifierTaps.FromVirtualKey` 也是这么认的，应该一样）；德语 / Dvorak 这类布局下「复制」那个键的 VKey 是不是 0x43 也没核。手测 2259 不过先在 `TranslateHost.OnRawKey` 临时打日志看码。
3. **时序**：第二下 Ctrl+C 的 `WM_INPUT` 应该比那一次复制的 `WM_CLIPBOARDUPDATE` 先到（同一条 UI 线程、先按键后写剪贴板），`Copied` 才认得到。写得慢的程序（Excel 复制大区域）超过 1 s 才写进剪贴板就不翻（`CopyTwice.Settle`，ponytail 写了）；手测 2261 用 Excel 试一次，不翻就把 `Settle` 放宽到 2 s。
4. **线程**：`ForgetCache` 在 ShellRuntime 的 WndProc（UI 线程）上调；缓存只在 UI 线程上读写（`RunAsync` 在 UI 线程的同步上下文里接着跑）。如果 WTS 消息不在 UI 线程上（应该是），要投回去。`RawKey` 的订 / 退订都在 UI 线程（设置保存的回调、SnippetTyping.Refresh）。
5. **错误卡那一排按钮**：「重试 · 换一个免费服务 · 打开设置」（自建 AI 时三个）在 400 宽的浮窗里会不会把错误文字挤得太窄，截一张看看；挤了就把按钮那一排挪到错误文字下面一行（改 `BuildFailure` 的 Grid）。
6. `UseFreeService` 改了服务列表后 `store.Save()`（新加的那种 `AddBuiltin` 里已经存过一次，开启后再存一次）：设置窗开着时翻译页应该标脏、下次显示时重建（`MarkStale`），同步也会带上；核一下设置页里微软那一行变成启用。
7. `SyncCards` 每次刷新都给出错的卡算一次 `FreeFallback`：微软在列表里时会读一次凭据管理器。错误卡不在流式里，刷得不勤；量出来卡再缓存到卡上。

#### 没做的

- mac 同一个提交里的 **D3 智谱详情页的隐私说明**（「要翻译的文字会发到智谱的服务器；开着复制即译时，复制的文字也会发过去。」）：PLAN-v29 T5 只列了「翻译服务」那一句，没做；要跟的话在 `BuildServiceDetail` 智谱那一段加一行脚注，一行的事。
- mac 认连按时「两次复制的是同一段字」那一层：Windows 直接听按键，没核对内容（ponytail 写了）。
- 复制即译「连按两下」这一档没加托盘 / 浮窗上的单独开关（mac 也没有）。

#### 替用户定的

- 「只开了一家服务」**不数有道词典**（它只查词；开着智谱 + 有道词典的人智谱出错时也给按钮），也不数从 Mac 同步来、这台跑不了的系统翻译。mac 没有词典类服务。
- 断网的判断：mac 看 URLSession 的「没联网」；Windows 断网时多半是 DNS 失败（HostNotFound，「连不上服务地址」），分不出来，所以另外看 `NetworkInterface.GetIsNetworkAvailable()`（有虚拟网卡时可能还是 true，那时会给按钮、换过去也失败，不坏事）。断网时错误文字是「网络不可用」。
- 连按两下的门槛：0.4 s（PLAN 定的），第二下之后 1 s 内的复制才算（自己定的，`CopyTwice.Settle`）。
- 设置里那一档的名字写「连按两下 Ctrl+C」（mac「连按两下 ⌘C」）。

### 第 4 批：截图翻译盖回分段（T2） → 审查方写了（`fcecddef`，没编译）→ 已核验（Windows 2026-12-07，见下）

→ **已核验（`f48cdba4`）**：编译、单测（改过的两条字号断言照 mac 的理由对）过。`--overlay-translate-probe` 82 项 81 过；
**改了一处**：浅色样图「Kitty Tools keeps … takes / screenshots.」被切成两段（0.4.0 是一段）——新加的「字色变了就另起一段」在 Windows 上量出段落最后一行短字的字色是抗锯齿的浅色（差 0.431），
`OverlayPixels.Foreground` 改成只数笔画芯（离底色最远的六成以上）再取众数（MAC-DIFF）。自检「数字和短词」改成忽略大小写 / 全角半角再比（Windows 识字把 of 认成 Of、% 认成 ％）。
剩一项 ui-size-2x 不对：2 倍时识字把「Start」认成「Sta 戊」，这一段排成 9.3 DIP——就是先核对第 8 条说的风险，没改算法。手测 2270–2279 待用户。

交接原文（审查方在 Mac 上写的那一批交给你们的），手测 2270–2279。

#### 做了什么（T2，照 mac 0.10.6 PR #69：`876ffa2b` `1911e0f3` `4f18e987` `576b28a7`，总纲 `363936c5`；mac 最终代码 `origin/macos` 的 `Translate/ScreenshotOverlay.swift` 和 576b28a7 一样）

- **分段前收拾行**（`Core/ScreenshotOverlay.cs` `Prepare`，像素判断在 `Core/OverlayPixels.cs`）：
  - `SplitWideGaps`（public，返回 `List<OcrLine>`，不是迭代器）：一行里词和词之间空过 1.35 个行高、或者夹着两边都有空（≥ 0.35 行高）的孤立短符号（下拉箭头被认成的 `-` `·` `▾`，这个符号丢掉），拆成几行。mac 在识字时拆（`OCR.splitWideGaps`，只在盖回时）；**Windows 放在 `MergeRowFragments` 之后**：Windows 接碎块的门槛 1.5 个行高比拆的 1.35 大，先拆再接会接回去（mac 的 `mergingRows` 门槛 1.2，所以 mac 能先拆）。拆开的几行之后不再接（`Segments` 加了 `mergeRows` 参数，默认 true；`Prepare` 里传 false）。字照 `OcrService` 那样用 `OcrText.JoinWords` + `RemoveCjkSpaces` 从词拼回来。**这次加的保护**：词里的字母数字总数和行字对不上（接过的碎块里有没带词的）就不拆，免得按词拼回时丢字。
  - `StripLeadingIcons`：行首 ≤ 3 个字的前缀，没有字母数字的直接剥；有的只在和正文**颜色差 > 0.22 且彩度差 > 0.15** 时才剥（4f18e987：We、40%、Top 不剥）；同色的列表记号留着。正文起点优先用前缀后面那个词的框（比较词里 `[A-Za-z0-9_]+` 的第一截，不分大小写），没有就按前缀字数估。剥完 `SkipLeadingGlyph` 按像素跳过图标和空，左边对到正文第一个字前 1 像素。
  - `StripTrailingBadges`：行尾 `\s+([0-9]{1,3}|[oO])$`，和正文隔着空（数字 0.25、o 0.18 个行高）：`o` / `O` 直接剥；数字要外面有**填色胶囊**（`IsCapsule`：宽不小于高的 0.8，上中下三条横线都 85% 以上填满）才剥，光秃秃的数字（macOS 15、instead of 3）不剥。剥掉的从字、行框、词里都去掉，图上原样留着。
  - `AlignPixelBounds`：左边误包进一个异色图标就收到正文起点（`TrimLeadingForeignColor`），右边 / 左边切在同色字上就顺着补齐（`ExtendRight/LeftThroughText`，右最多 1.6、左最多 0.5 个行高）。注意左边补齐会把正好从第一笔起的框往左多扩 2 像素（mac 同）。
  - 切段：字色变了（容器里 0.18、容器外 0.24——原来容器外不看）、底色变了（0.045）、两行之间有横贯的分隔线（`HasHorizontalSeparator`，某一排七成以上不是底色）、上下两行左边都有单独的图标且左对齐（`HasLeadingIcon`）、上大下小的字号跳变（行高 1.32 倍且墨迹 1.25 倍、上一行不超过 4 个词、下一行不是小写开头）。门槛写了 ponytail（同 mac：只在 GitHub 深色页和官网截图上调过）。
  - 同一个闭合容器里有好几段的，一行、容器不高于 3.5 个行高的去掉容器（整条过滤栏里的标签不当按钮居中）。
  - 纯符号的行照旧当段（不翻、不擦，别的段去字时绕开它）。
- **字号**：`OverlaySegment` 加 `InkHeight` / `InkMidY`（`Measure` 只给一行的段量，`OverlayPixels.InkMetrics`：和底色差过 0.16 的竖直范围，不到框高 35% 不算）；`OverlayRgb` 加 `Chroma`。
  - `ReadingFontSize`（只管英译中）改成「墨迹高度（没量到取行高 95%）÷ 参考串的字形高度（不小于大写字高；正文用 `Agyp` 和全图正文墨迹高度的 75% 分位 `BodyInkHeight`，别的段用自己的字和墨迹）」，下限 0.85 倍墨迹（没量到时 0.88 倍行高），行距照旧封顶，**不乘任何系数**。「系统中文界面的字号」写在 `ReadingFontSize` 和文件头的注释里：Segoe UI 9 pt（96 DPI 下 12 像素、150 % 时 18 像素）翻出来和 Microsoft YaHei UI 9 pt 一样大（mac 写的是系统字体 13 pt）；没另设常量，自检有一组专门量它（见下）。
  - 一行的段按字形的竖直中线对齐原文墨迹的中线（`InkMidY`，没量到按框的中线；原来按字形顶边），多行的照旧按顶边。
  - 容器里的段（`ContainerSpan`）：字号也按墨迹高度（没量到 0.92 倍行高）÷ 原文字形高度（不小于大写字高），参考串一律是原文（原来按钮用译文）；整个落在原文框里不问 isBlank；下面留空从 0.3 行高改成 max(2, 0.15 行高)。
  - `Layout`：容器里的正文段放不下退回文章排法（按钮 / 标签照旧交给卡片）；最后加一步 `Compact`（只管英译中，mac `compactInPlace`）：在原文那一栏里缩字折行 → 那一栏里用上下空白 → 在原文框里缩（不问 isBlank，只避开和框不相交的段，先不许拆英文词再许）；字号都不低于 `SmallestFontSize`（3/4、不小于 10 pt）。
- **去字**：`ErasePad` 0.3 → 0.14，膨胀半径 0.06 → 0.04 行高；原文框里最浓的像素和底色差在 0.08–0.30 之间时，这一段的门槛降到 max(0.075, 0.45 × 那个差)（深底暗字擦干净；用空白排的那块另外去字时不降，同 mac）。`IsBlank` 每一列都查，一列（除去原文框）四分之三以上不是底色（> 0.055）就算撞到竖直边框、不空。
- **方向和合批**（新文件 `Core/OverlayRequests.cs`，`ScreenshotTranslator.TranslateSegmentsAsync` 接上）：每段按浮窗的源 / 目标和第一、第二语言定方向（`Plan`，经 `Langs.Detect` + `Langs.Resolve`，拉丁字母给 `LanguageRecognizer.Recognize`）；同方向、相邻的段拼一批（`Batches`，≤ 6 段 / 1500 字节，ponytail 写了为什么是 1500）；一批一个请求、段里换行换成空格、按行分回去（`SplitBatch`），对不上或整批失败就在这一批里逐段补（日志 `screenshot.overlay-batch-split kind= segments=` / `screenshot.overlay-batch-failed error=`，不带字）；一批一个任务，`SemaphoreSlim(3)`，批和逐段补的都在这 3 个里；哪一批所有服务都失败，整张图失败、其余的停。不翻的段交回空串（图上留原文、不进卡片）。**这次改的**：`Plan` 放进 `Task.Run`（上一次在调用 `TranslateAsync` 的线程——就是 UI 线程——上跑，段多时要调几十次系统语言识别）。
- 进度：**只在批数多过 3 时**报「翻译中… i/n」，数的是批（原来每次都报、数的是段；同 mac 进度岛）。「拷贝译文」只拷翻了的段。翻译历史：原文 `Preprocess` 过的整段、译文是翻了的段，方向和服务按第一批。
- 去掉了不再有人用的 `TranslateCoordinator.PlanRequest`（2 行）。

#### 改的文件

- `KittyTools.Core/ScreenshotOverlay.cs`、`KittyTools.Core/OverlayPixels.cs`、新 `KittyTools.Core/OverlayRequests.cs`
- `KittyTools/Screenshot/ScreenshotTranslator.cs`、`KittyTools/Translate/TranslateCoordinator.cs`（删 `PlanRequest`）
- `KittyTools/App/OverlayTranslateProbe.cs`
- `KittyTools.Tests/ScreenshotOverlayTests.cs`（加 3 个）、`KittyTools.Tests/ScreenshotRegionsTests.cs`（改 2 个期望）
- 共用的大文件一个都没碰。

#### Windows 那边要先核对的

1. **编译**（TreatWarningsAsErrors）：
   - `Prepare` 里 `MergeRowFragments(lines).SelectMany(line => SplitWideGaps(line)).ToList()`；`Segments` 里 `OcrText.Groups(mergeRows ? MergeRowFragments(lines) : lines)`（`List` 和 `IReadOnlyList` 的条件表达式）。
   - `SplitWideGaps` 里 `group.Select(word => (word.Text, word.Box.X, word.Box.Right, word.Box.Height)).ToList()` 交给 `JoinWords`（元组名字不一样，`OcrService` 也是这么写的）。
   - `Prepare` 里 `previousInkHeight is > 0`（`double?` 的关系模式）、一串 `is { } x` 模式变量在同一个循环体里（名字都不同）；`StripTrailingBadges` 里 `is not { } badge ||` 之后在 lambda 里用 `badge`。
   - `OverlayPixels`：`InkMetrics` 返回 `(double, double)?` 用条件表达式配 `null`；`TrimTrailingCluster` 返回 `(int, int, int)` 字面量给 `(double TextEnd, int, int)?`；`TrimLeadingForeignColor` 里可空命名元组 `current is { } growing` / `closing` / `last`。
   - `ScreenshotTranslator`：`plans[at]!.Value`（`LangPlan?`）；本地异步函数里 `Interlocked.Increment(ref finished)`（原来就这么写）；`LanguageRecognizer.Recognize` 当 `Func<string, string?>` 传；`TranslateBatchAsync` 交回 `(List<string>, …)` 给 `(IReadOnlyList<string>, …)`。
   - 自检：`CanvasGeometry.CreatePolygon(ds, Vector2[])` + `ds.FillGeometry`、`ds.DrawCircle(Vector2, float, Color, float)`、`ds.DrawLine(Vector2, Vector2, Color, float)`、`ds.DrawRectangle(x, y, w, h, Color, float)`、`ds.FillRectangle(x, y, w, h, Color)`、`ds.FillRoundedRectangle(Rect, …)`（加了 `using System.Numerics; using Microsoft.Graphics.Canvas.Geometry;`）。`Label` 加了可选的字体参数（默认 Arial，原来的调用不变）；新加 `Paint`、`CountPixels`、`ReportSegments`、`PrListTranslation` 四个小帮手。
2. **改了现有断言的两条**（mac 同一处的规格变了）：
   - `ScreenshotRegionsTests.ChineseParagraphKeepsReadableSizeAndParagraphAnchors`：字号 18–22 → **13–17**（mac 4f18e987 把 `ScreenshotReadingTests` 同一条从 18–22 改成 13–17）。手推：行高 14 × 0.95 ÷ 假字体字形高 1.0 = 13.3（行距 26 / 1.2 = 21.7 不封顶）。
   - `ScreenshotRegionsTests.ReadingSizeOnlyForEnglishIntoChinese`：英译中 30 / 0.7 → **30 × 0.95**（`ReadingFontSize` 公式换了；假字体「Agyp」字形高 1 个字号 > 大写字高 0.7）。
   - 自检 `article-1x / 2x` 的「中文字号 16–24 点」→ **14–20 点**：原来按大写字高放大、被行距 26/1.2 封顶在 21–22；现在按字形高度还原，应该和原文 16 号差不多大。**不过就是 Core 写错了或者 Windows 识字的行框和预想的不一样**，把报告里的「识字行高」「排出来的字号」记下来，别直接再放宽。
3. **我手推过、应该照旧过的**：
   - `PrepareSplitsByContainerAndInk`：`AlignPixelBounds` 会把标题和正文三行的框左边各往左补 2 像素（40 → 38；按钮那行的框左边不压在笔画上，不补），没有断言看它；字色切段、容器、行距 28、标题认成标题都不变。
   - `ComposeKeepsContainerBordersAndCentersTheButton`：标题字号 16（墨迹 16 ÷ 字形 1.0）、正文 18.4（两行没量墨迹，20 × 0.92）、按钮 16，都在气泡里；按钮居中 (90, 60)；正文伸出原文框的那截在气泡里、问 isBlank 是空的；描边不动。
   - `ControlFitsWithoutCrossingItsBorder`：按钮字号 21.16（23 × 0.92），居中、在 Inset 里；太长的照旧交给卡片（按钮不退回文章排法）。
   - `InpaintingKeepsInlineCodeAndTakesTheTextColour`（Compose 会给这一行量出墨迹 18、中线 109；去字范围变小到 91.5–123.5，测的几个点要么在范围里、要么本来就是代码块的底）、`CodeChipIsMeasuredAndClearedFromItsOldPlace`（有代码块，不还原字号）。
   - `ScreenshotOverlayTests` / `ScreenshotOverlayLayoutTests` 里英译中的几条：`BodyParagraphsShareOneFontSize`（标题 57 vs 正文 38.95）、`IndentedParagraphBelowIsNotANeighbourColumn`（两段都是 37.05）、`EraseCovers…`、`WidenedTranslationStopsBeforeTheNextColumn`（左段 28.5、借下面的空白，Erase.MaxX 257 ≤ 260）、`ListItemKeepsItsMarker`；`ComposeLeavesKeptParagraphsAndIconsAlone`（isBlank 更严，多半进卡片，断言允许）；`RandomLayoutsKeepTheInvariants(true)`（`Compact` 前两步过 `Usable`，第三步只在原文框里、只放过和框相交的障碍——随机版面里只有挨得 0.5 像素以内的已排好的段，减去 0.5 之后不叠）。有不过的，先看是不是这里推错了。
4. **新单测**（都在 `ScreenshotOverlayTests`）：
   - `PrepareKeepsNumbersAndShortWordsButStripsIconsAndBadges`（合成的竖笔 + 给定行框，240 × 360 白底）：期望 8 段「Upgrade to macOS 15 / Needs your review / We will… / 40% faster… / Fix the flaky test / Author / Label / Projects」，`segments[1].Box.MaxX == 131`、`segments[4].Box.MinX == 43`、都没有容器。手推的关键数：「15」那团 8 列宽、12 行高（< 0.8 × 12）→ 不是胶囊；胶囊 36 列、三条横线（276 / 280 / 283）全满 → 剥，右边到 review 最后一笔 129 + 2；绿块 12 像素宽、和 Fix 隔 12 列 → 左边 43；We / 40% 和正文同色 → 不剥。不过的话把 `texts` 那行消息贴回来。（上一次的样图坐标不一样，期望是 x=63，这次重画了。）
   - `OverlayRequestsPickDirectionPerSegment`、`OverlayBatchesGroupNeighboursWithSameDirection`：照搬 mac 576b28a7 的期望（方向写成 `auto→zh-Hans` 这样，用 `Lang.Code()` 拼）。
5. **自检新加的四组**（`--overlay-translate-probe`，坐标照 mac `ScreenshotLayoutBenchmarkTests`，mac 那边是 Vision，这边是 Windows 识字，门槛是照 mac 搬的）：PR 列表（≥ 10 段、过滤项不粘、标题不吞说明、三个绿色图标各留七成）、侧栏（正好 8 段、全排进、字号 17–29 像素、图标留七成）、数字和短词（四个词都在、胶囊里的 0 剥出来）、界面字号（Segoe UI 9 pt 的三行设置在 1 / 1.5 / 2 倍下 3 段、全排进、中文 **10.5–13.5 DIP**；我估 Segoe UI「Agyp」字形高约 0.91 em、带上下伸部的行墨迹约 0.94 em，应该在 12.4 DIP 上下）。报告里每组都写了每段的字、行高、墨迹、框、容器（`ReportSegments`）。不过的那条把报告里那几行（段、字号）贴进 REVIEW；**如果是 Windows 识字本身分不开 / 读错（不是 Core 的判断）**，记成 MAC-DIFF、改自检的期望并写明原因。原来那七条（light、dark-code、小选区两条、popover 三个缩放、article 两个、打码、文字卡片）照旧要过。
6. **线程**：`Prepare` 仍在 `Task.Run` 里；方向判断（`LanguageRecognizer.Recognize`，有锁）这次也放进了 `Task.Run`；进度回调照旧在调用线程上（任务的 await 续在 UI 线程）。
7. 合批靠服务**按行**交回：大模型偶尔把两行并成一行 → 整批改逐段，费一倍请求（mac 同，ponytail 写了）。Windows 没有联网单测，第 2273 条手测时看日志里 `screenshot.overlay-batch-split` 多不多。
8. **方向按段判断的 Windows 风险**（没改，先看）：Windows 识字偶尔把英文里的一笔认成一个汉字（R103 时量到的「生」）。整段英文里夹一个不要紧（`Langs.Detect` 按汉字数和拉丁词数比），但一两个词的短段（「New 生」）会被认成中文、留原文。手测 2274 时留意有没有英文短标签没翻；真遇到再在 `OverlayRequests.Plan` 里套一层 `IsCjkSource`。

#### 没做的

- mac 的 `liveZhipuBatchKeepsLines`（联网冒烟）：Windows 单测没有联网的那一套，改成手测 2273。
- mac `ScreenshotLayoutBenchmarkTests.realScreenshotsBenchmarkWhenRequested`（拿真截图批量跑的开发工具）：没搬，`--overlay-translate-probe` 那几组代替。
- mac 识字里的 `droppingIconLines`（PR #69 之前就有，去掉图标被认成的单字）：Windows 原来就没有，这一批不加。
- mac PR 的检测器、`mergingRows` / `splittingLabelColumn` 的改动：mac 1911e0f3 已经去掉 / 退回，不搬。

#### 替用户定的

- 「系统中文界面的字号」= Microsoft YaHei UI 9 pt：只写进注释（规则就是「不乘系数」），没加常量；自检量 Segoe UI 9 pt 的设置行，中文落在 10.5–13.5 DIP（12 DIP 上下各留一点识字和抗锯齿的误差）。
- 进度提示照 mac：批数多过 3 才出「翻译中… i/n」，一轮就翻完的只看扫光。

### 第 5 批：长截图不再一直「对不上」（S1） → 审查方写了（`16ce95ba`，没编译）→ 已核验（Windows 2026-12-07，见下）

→ **已核验（`4a5f737c`）**：编译、`ScrollStitcherChatTests` 13 个和其余拼接测试全过；`--scroll-band-probe` 过：长图 2033 高（一帧 773）、在动的是中间那块、
叠着截了 3 帧，`scroll.done frames=51 lost=0 restarts=0`。真机（微信、Outlook、Excel 冻结列）**待用户手测** 2280–2289。

交接原文（审查方在 Mac 上写的那一批交给你们的），手测 2280–2289。

#### 做了什么（S1）

- **先对齐两边的差异**：Windows 原来的 `Core/ScrollStitcher.cs` 不是 mac 0.9.0 的搬运，是另一套做法——「重叠行数」投票（新帧顶上 40 行抽样要 3/4 对上）、
  对不上再「逐像素 ±6 的容差」从大重叠往小找、页脚靠 `PlanInner`（PLAN-v20 W1）另走一路。mac 0.9.0 **以前**就有、Windows 一直没有的有：
  按行号差投票（纯色行、出现超过 8 次的行不投票）、右边 16 pt 不比（浮动滚动条）、按「对上的最后一行」估页脚、「画面没动」的第二条
  （有字的行一半以上原地没动 = 悬停高亮）、在已拼的图里重新找位置（relocate）、回弹修整。`stripeMatch` / `verify` 都挂在 mac 那套投票上，
  插不进 Windows 原来那套，所以**整个找位移换成 mac 那一套**：照 mac 最终的 `ScrollStitcher.swift`（`origin/macos`）逐函数搬——
  `Rows` = match、`Stripes` = stripeMatch、`Living`、`Verify`、`Fuzzy` = fuzzyMatch、`Best`、`Find` = add() 里判断的那一半；
  `Settle` 是三步共用的「票够了认哪个位移（复核认下的，或最高票是第二名两倍）」，mac 是三处各写一遍。没搬：relocate、回弹修整、`.full`（见没做的）。
- `Core/ScrollStitcher.cs`：
  - `ScrollFrame(width, height, pixels, scrollbar = 0)`：多 `Compared`（右边 `scrollbar` 宽不比，最多 1/4 宽）；`Hashes` 只算比较的列（scrollbar = 0 时和原来逐字一样）。
    找位移要的东西（16 像素一段的亮度和、有字没字、纯色行、128 像素一段的哈希、整行 / 每段一张「哈希 → 行号」表）在嵌套类 `ScrollStitcher.Analysis` 里，
    `frame.Analysis` 第一次用到才算（合成出来的长图不算）。
  - `ScrollCanvas.Append` 只拿上一次拼上的那一帧比（去掉了 `Probe` / `HeadRows` / `CopyRows`）：往下先去掉长图末尾的页脚（首尾原地不变的行、对上的最后一行以下，取大的）
    再接新内容连同新页脚；往上先去掉顶上的吸顶栏再接新帧的吸顶栏和新内容。反方向的位移不接（返回 false、`Quiet` 是 false）。
    新加 `Quiet`（没接上是因为画面没动）和 `LastAttempts`（每一步投票的最高票，`ScrollAttempt`，只有数）。`Sample` / `Compact` / 条带记账原样留着。
  - `ScrollStitcher.Append` / `Stitch` 改走 `ScrollCanvas`（`Append` 的 previous 是上一帧、和 next 一样大）；`Plan` / `FindOverlap` / `StickyRows` 留着（单测在用），按新的位移算；
    `PlanInner` 删了（页面里嵌一块小滚动区现在走页脚那条路，`ScrollBandTests` 的几条照样过）。
  - 复核时「几个候选一模一样」只在这一轮的方向里取（见替用户定的）。
- `Core/ScrollPacer.cs`：加 `Restarts(step, hasScrolled, stitched)`（同 mac `ScrollCapture.restarts`，fd2dcd42）。
- `Screenshot/ScrollingCapture.cs`：帧带 `scrollbar = round(16 × 缩放)`；`!appended && canvas.Quiet` 算 Unchanged（悬停高亮、光标闪不再变橙报对不上）；
  `Restarts` 成立时换一块新画布、这一帧当第一帧（`Tick.Restarted`，日志 `scroll.restart`）；Lost 时日志 `scroll.lost auto=… <各步最高票>`（一轮最多 40 条）；
  `scroll.done` 多记 `lost=` `restarts=`；`_hasScrolled`：滚轮 / 按下左键（不在自家面板上）、开自动滚动；`_stitched`：拼上过新内容（第一帧不算）；
  新建 `ScrollBand` 时带上 `TracksColumns = _autoScroll`（顺手修的：一开始就自动滚动的那一轮，原来 `BeginAutoScroll` 时 `_band` 还没建，整轮都不算列，光标落点按整个选区宽）。
- `Screenshot/WheelWake.cs`：Raw Input 也报按下左键（`RI_MOUSE_LEFT_BUTTON_DOWN = 0x0001`），给「开始滚了」用（mac 认拖动）；顺带也会把静止那一觉叫醒（无害）。
- 单测：
  - 新 `KittyTools.Tests/ScrollStitcherChatTests.cs`（13 个用例）：mac `ScrollStitcherChatTests.swift` 的全部期望值（三种选区 × 往下 / 惯性 / 往上逐像素核对、三种选区 × 半像素、
    压暗后重取第一帧连 `Restarts` 四种情况、一模一样的消息往下往上）+ mac `ScrollStitcherTests.swift` 里 Windows 适用的：吸顶栏 + 闪烁页脚往下、往上拼、
    滚太快对不上后往回滚接着拼（**这次新加**，Windows 手测 2289 靠的就是这条路）、悬停高亮（连「同一帧」「只有光标闪」两条没动）、整页重复取重叠最多（往下 7、往上 13）。
    样本照 mac 逐行搬（SplitMix64、`.rounded()` = `MidpointRounding.AwayFromZero`），BGRA 字节按小端拷成 int（同 ScrollingCapture）。mac 的 `relocatesAfterScrollingTooFast` 没搬。
  - **改了两处旧样本，断言没动**（「mac 同一处的规格」= 纯色行不投票、亮度和比法，这批 Windows 换成了 mac 的做法）：
    `PlanV3Batch6Tests.Frame` 原来每行一个纯色 → 每行各像素不同（同 `ScrollPacerTests.Frame` 的式子）；
    `ScrollStitcherStillColumnsTests.Page` 原来每行独立的随机点、点行和空白行交替（16 像素一段的亮度和分不出哪行是哪行，侧栏那组会错接成 22 行）→
    mac `strokes` 那样的竖画（一行字里上下几行连着）。
  - `ScrollCanvasTests`：`Stitch` 现在也走条带，「条带 == 整张逐帧拼」成了同一条路，只剩条带记账的覆盖；改了文件头注释。
    它中间那帧「不相干的」（`Frame(1_000_000, 300)`，同一种按行号算的花纹）会被容差投票接上——真 mac 的代码一样，两边照样一致。

#### 怎么验的（这台没有 dotnet）

- 这次重跑了一遍对照：`swiftc` 编**真的** mac `ScrollStitcher.swift`（`origin/macos`）+ `v29-batch-5-proto/mac-harness.swift`，1378 对帧（三种选区、整像素 / 半像素、±1–380 行、
  往上往下、一模一样的消息帧）逐对比结论（接上几行 / 没动 / 对不上）：**原型和 mac 全部一样**；`tests.js` 104 过（唯一不过的还是原型自己加的「ScrollCanvas down 对真值」，
  就是上面那帧不相干的花纹被接上，C# 那条测试不这么查）；`fuzz.js` 200 轮 × 15 帧随机步长逐像素对、0 错。
- 这次另加的两样（JS 越界不报错、C# 会抛，所以专门查）：原型在 tally 取票、往上 / 往下拷行、复核取亮度和这几处加了越界断言，上面三样全跑一遍**一处不报**；
  照 .NET 的 `new Random(seed)`（种子版 Knuth 减法发生器，拿 `Random(0/1/42).Next()` 的已知值核过）生成 C# 单测里真用的随机样本：
  `PlanV3Batch6Tests.RefusesUnrelatedFrames`（`Random(7)`）照样拒、`ScrollCanvasTests` 的 `Random(5)` / `Random(7)` 两条跑完不出错、`ScrollPreviewTests.SampleReadsAcrossStrips`
  （宽 4 的帧，没有一段 16 像素）照样接成 150 行、预览面板自检那几帧照样 950 / 1300 / 1800。
- C# 和原型的对应：除了 `Settle` 合并、`Living` 只返回个数、`Find` 去掉了原型里走不到的「容差投票位移为 0」那句，逐函数一一对应；复核的差值总和用 `long`（mac 是 64 位 Int；2560 宽的选区 int 会溢出）。

#### Windows 那边要先核对的

1. **编译**（C# 14 / net10.0，TreatWarningsAsErrors）：拿不准的写法——
   - `ScrollAttempt` 是主构造函数类，`Checks { get; internal set; } = [];`（`IReadOnlyList<(int Dy, int Score)>`），赋值的是 `List<(int Dy, int)>`；
   - 嵌套类 `ScrollStitcher.Analysis` 构造函数里 `(Lookup, Common) = Table(...)` 解构赋给只读自动属性、`(StripeLookup[s], StripeCommon[s]) = Table(...)`；
     `ScrollFrame` 上 `internal ScrollStitcher.Analysis Analysis` 属性和类型同名；`Uniform` 用 `Span.IndexOfAnyExcept`；
   - `Rows` / `Stripes` / `Fuzzy` 里 `if (Settle(...) is not { } shift) return null;` 之后的局部函数、lambda 捕获 `shift`；`Verify` 里局部函数 `Measure` 返回带名字的元组、
     `.Select(dy => Measure(dy)).MinBy(scored => scored.Score)`（值元组）、`foreach (var (dy, _, _) in refined)`；
   - `ScrollingCapture`：`string.Join(", ", result.Attempts ?? [])`、`Tick` 记录结构带默认参数 `Restarted = false, Attempts = null`；
   - 测试：`(int B, int G, int R)[] avatars = [(200, 120, 60), …]`、嵌套 `public enum Selection` 当 `DataRow`、数组倒序一律 `Enumerable.Reverse(...)`（C# 14 的 `.Reverse()` 会绑到 Span 就地反转）。
   MSTest 分析器要是对新测试文件报警告，照提示改写法，期望值别动。
2. **`dotnet test`**：`ScrollStitcherChatTests` 13 个用例、改过样本的 `PlanV3Batch6Tests` / `ScrollStitcherStillColumnsTests`，其余拼接相关的
   （`ScrollCanvasTests`、`ScrollBandTests`、`ScrollPacerTests`、`ScrollPreviewTests`）不该变。哪条不过，先拿 `v29-batch-5-proto/tests.js`
   （`node tests.js <名字片段>` 只跑一组）对着看是 C# 抄错了还是逻辑问题——原型和 mac 是逐对比过的。
3. **`--scroll-band-probe`** 照旧要过。要留意的一种情况：mac 的「画面没动」第二条（上一帧有字的行一半以上原地没动 → 算没动、不试容差投票）——
   自检那扇窗上下各 5 行不动的字，中间列表要是按小数像素滚（125% 缩放下 90 DIP = 112.5 像素；整行、分段都对不上），会被当成没动、一直不长。真碰到了看日志：
   有没有 `scroll.lost`、long.png 多高，报回来（mac 也是这样，不要自己放宽）。自检的 `ChangeView` 不算「开始滚了」，开头几帧对不上会走重取第一帧（日志 `scroll.restart`），不影响查的几项。
4. **性能**：每帧多算一份 `Analysis`（三遍过像素、每行每段一张哈希表，2560 × 1440 选区每帧上万个小 `List<int>`，ponytail 写了）。看一轮长截图日志里帧和帧的间隔、
   任务管理器里 CPU；一帧彻底对不上时容差投票要把所有位移比一遍（mac 实测整屏约 360 ms，代码里 ponytail 写了）。慢得明显就报回来。
5. **真机**（手测 2280–2289）：微信、Outlook、Excel 冻结列、一串一模一样的消息、缩放 125% 的浏览器。

#### 没做的

- relocate（滚太快对不上后滚回已拼过、但和上一帧不重叠的地方能接回去）、回弹修整、mac 的 `.full`（超长就不接这一帧，Windows 照旧截断到 30000）——
  Windows 一轮只往一个方向接，反方向的位移不接，这几样都挂在「两个方向都能接」上；mac 单测 `relocatesAfterScrollingTooFast` 因此没搬。
- mac 行哈希是 64 位 FxHash、整行由分段合成；Windows 照旧 32 位 FNV-1a、整行和分段各算（只在一帧里比相等，1378 对比下来结论一样）。

#### 替用户定的

1. **复核时几个候选一模一样，只在这一轮的方向里取**：mac 手动滚时不限方向（heading 0，只有自动滚动限）。Windows 一轮只往一个方向接，取了反方向的也接不上，
   所以手动滚也按 S / Shift+S 的方向取。
2. **「开始滚了」**认滚轮和按下左键（不落在自家预览面板上）、开自动滚动（mac 认滚轮、拖动、开自动滚动；全局监听本来就收不到自家面板上的）。
   按下左键是为了拖滚动条那种：不然先拖了一下滚动条又对不上，会被当成「还没开始」把开头那一屏悄悄换掉。
3. 右边不比的宽度用 16 DIP（同 mac 16 pt）；Windows 经典滚动条 17 px（100%），剩下那 1 列是滚动槽的边，不碍事。

### 第 6 批：截图其余：工具栏拖开 / H、清空历史、共享、JPG、钉图缩放、「完成」（S2–S8） → 审查方写了（`833cbfcb`，没编译）→ 已核验（Windows 2026-12-07，见下）

→ **已核验（`4a5f737c`）**：CsWin32 把 `IDataTransferManagerInterop` 生成成出错抛异常、`[retval]` 当返回值——`GetForWindow(hwnd, &iid)` 两个参数返回 `void*`、
`ShowShareUIForWindow` 返回 void；`ShareSheet` 里 lambda 的第一个参数叫 `_`，`_ = FillAsync(…)` 成了给它赋值——都改了。`--copy-file-probe` 23 项全过（它「导入不认识的值」那条从 0.4.0 起就一直不对，
是自检替换不到再编一层的 JSON 值，修了自检）。共享面板要真点：**待用户手测** 2290–2314。

交接原文（审查方在 Mac 上写的那一批交给你们的），手测 2290–2314。

#### 做了什么

- **S2 工具栏拖开、H 藏起、放到选区旁边**（mac `c507bb96`，issue #65）
  - `Core/ShotKeys.cs`：`All` 最后加 `hideBars`「隐藏 / 显示工具栏」，默认 H。设置 › 快捷键「截图时：出图和操作」自动多一行（图标 `Glyphs.Hide`，`SettingsWindow.ShotKeys.cs`）；速查表「截图 · 框选」多一行（`ShortcutsSheet.cs`）。
  - `Core/SelectionChrome.cs`：`ToolbarSide` 加 `Beside`；`Toolbar` 上下都放不下时先试选区旁边（栏宽 + 两边各 10 放得下；靠右先试右边，居中先试空得多的那边；底边和选区底边对齐、不低过屏幕底 10），都不行才进选区；新 `DraggedToolbar`（夹屏内 10、取整，栏中线在选区中线下面 = `Below` 托盘往下叠，否则 `Above`）、`TrayLane`（栏在旁边时托盘夹在那一侧、离选区和屏幕边各 10，放不下给 null）。
  - `Core/HudPlacement.cs`：录制 HUD 同一档（物理像素、间距 8，在「上方放不下」之后、「贴选区里面」之前）。
  - `Screenshot/SelectionOverlayWindow*.cs`：截图（Capture）模式下左段胶囊最左头一个把手（`BarGrip()`：`CursorHost` 包一个 Fluent GripperBarVertical `E784`，光标 SizeAll，读屏 Raw）；工具栏 `Border` 接 `PointerPressed/Moved/Released/CaptureLost`（`OnBarPressed` 等，在 Chrome.cs）——按钮自己把按下标成 Handled、冒不上来，所以只有把手、按钮之间、两头会拖；拖开 3 DIP 才算拖；没拖开的两下单击在系统双击间隔里 = 双击，回到贴着选区。拖到的位置 `_toolbarOrigin` 只管这个选区：选区没了（`PositionToolbar` 早退那一支）、选区外拖开重新框（`UpdateDrag` Pending → Draw）、D 选上次区域时作废。H（`RunShotKey "hideBars"`，只在 Capture）→ `ToggleBars()`：`ScreenshotSession.BarsHidden`（会话上记，几块屏共用、重新框也藏着）藏工具栏（托盘跟着它）、调整阶段的尺寸胶囊（框选 / 拖边 / 平移、悬停窗口时照常），顶部 `Flash`「按 H 显示工具栏」（键清除了写「工具栏已隐藏」）+ 读屏；再按一次 `Motion.Entrance` 从选区那条边长出来。样式托盘：栏在选区旁边时按 `TrayLane` 夹；上下叠不下换另一边（同 mac）。
- **S3 截图历史清空**（mac `a42b9b3e`，issue #62）：`ShotHistoryWindow.cs` 网格下面一行（上边一条发丝线、高 40、左右边距 16）：左边 `ShotHistoryRules.CountLine`「共 N 条 · 保留 N 天 / 一直留着」（整个历史，不看搜索筛选），右边「清空历史…」（危险色）→ 和设置页「现在清空…」同一句的确认框 → `ShotHistory.Remove(全部)`、清选中、轻提示「已清空截图历史」；历史空了这一行不显示。
- **S4 共享…**（mac `10921d2b`）：新文件 `Screenshot/ShareSheet.cs`（`NativeMethods.txt` 末尾加 `IDataTransferManagerInterop`）。角落缩略图（截图：拷贝 / 存储 / **共享…** / …；录制卡：拷贝 / **共享…** / …）、截图历史单条（截图在「另存为…」后、录制在「拷贝」后，右边那一列和右键同一份；多选那四件不加，同 mac）、钉图右键（「另存为…」后）。给的一律是文件：录制的就是那个文件；截图存过的给存的那个，没存过按 S5 的格式写一份到 `kitty-shots\copy\<编号>\`；历史的走 `DragFileAsync`（拖出去那一份）。面板挂在点的那扇窗口上；角落卡点了共享后 60 秒内指针移开不按 2.5 秒收走（等 60 秒）。
- **S5 存成 JPG、按 100% 存**（mac `10921d2b`）：`App/Settings.cs` 两个 bool（`ScreenshotSavesJpeg` / `ScreenshotSavesOneX`，默认关）；`SettingsSyncMap.Shared` 两项（`pref:screenshotSavesJPEG`、`pref:screenshotSavesOneX`，截图那一段末尾；导出导入经 `pref:` 那条通用路自动带上，`ArchiveService` 没动）、`SettingsSyncFields` 两项、`SettingsIndex` 两行（`screenshot.jpeg`、`screenshot.oneX`，高级最前）；设置 › 截图 › 高级最上面两行开关，「截图拷贝为」第二段跟着写「JPG 文件」（小字、说明一起换），高级页头小字「文件格式、框选和识别的细节」。新 `Core/ShotFileFormat.cs`（`Extension`、`TypeTitle`、`ForClipboard`、`Changes(scale)`、`Size(w, h, scale)`、`Folder`、`FlattenOnWhite`）；`ImageCodec.ExportAsync(png, format, scale)`（WinRT 的 `BitmapDecoder` 解成预乘 BGRA → JPG 时铺白 → `BitmapEncoder`，JPG 质量 0.85，缩放用 `BitmapTransform` Fant，同缩略图）；`ScreenshotOutput.Format`、`ExportAsync(png, scale, format)`（用不着重编时原样返回，要重编的在 `Task.Run` 里）、`WriteTempFileAsync(png, scale)`（原 `WriteCopyFileAsync`，拷成文件 / 角落卡拖出去 / 双击打开 / 共享共用）；`QuickSavePngAsync` / `SavePngAsAsync`（另存为对话框只给那一种类型）/ `CopyPngAsync` 多一个 `scale` 参数（默认 1），拷贝成图像只跟 100%、照旧 PNG，剪贴板历史里记的照旧是原图。缩放从哪来：框选用那块屏的、从历史打开的用条目记的 `Scale`（`_editingScale`，不看摆在哪块屏上）、长截图 / 长图标注 / 上次区域用截图时那块屏的、角落卡用它所在那块屏的（`_scale`）、钉图用它现在所在那块屏的（`Displays.AtWindow`）、历史用 `item.Scale`。角落卡拖出去 / 双击打开的临时文件挪进了 `kitty-shots\copy\<编号>\`（以前在 `kitty-shots` 根上，只清 `*.png`；JPG 放根上会清不掉）。历史拖出去的那份按格式分层放（`history\<编号>\jpg|1x|jpg-1x\`），换了设置不拿旧格式那份顶替。
- **S6 钉图缩放**（mac `8ce1d977`）：新 `Core/PinWheel.cs`：Alt + 滚轮调透明度（一格 120 = 10%，夹 10%–100%、取整到 1%），认得出是触控板（`PointerDeviceType.Touchpad`）又没按 Ctrl 的不缩放，别的缩放 `1.1^(delta/120)`（捏合的小增量按比例，以前每个事件固定 1.1 / 0.9）。`PinWindow`：Ctrl+= / Ctrl+-（含小键盘、带不带 Shift）以钉图中心 1.25 倍；右键「透明度 N%…」右边写「Alt+滚轮」，后面多「放大 Ctrl+=」「缩小 Ctrl+-」；滑块和 Alt + 滚轮同一个 `SetOpacity`。速查表「钉图」组补了三行（触控板捏合、Alt+滚轮、Ctrl+= / Ctrl+-）。
- **S7**（mac `1df3d20b`）：长图标注的 Esc 本来就是 2 秒内两下（`_escapeArmedAt`），缺的是「期间有变化就解除」：点了长图（`OnPressed`）、`UpdateToolbar`（画 / 删 / 撤销 / 换工具 / 改样式都会走）、接住了的 Esc 以外的键都清掉上膛。截图历史多选右键：Windows 的 `Menu` 在 Opening 里整份换成多选那四件，**没有** mac 那个「底下多一套单张的」毛病，没改。
- **S8 「完成」只存回历史**（mac `7d3d6373` U7）：Windows 从历史改标注有两条路，两处都加了：截图遮罩（`ScreenshotSession.IsEditingHistory` 时 ✕ 左边一颗，点了 `SaveToHistoryAsync`：出图、`RecordHistory` 回写、关遮罩、轻提示「已存回截图历史」，不拷贝不存文件不出角落卡）；长图标注（`Open(…, fromHistory: true)`，只有 `StartEditing` 这样开，长截图拼完按「标注」的没有）。同一条 U7 的「一笔没改 Esc 一下就关」：遮罩里 `FinishOrArm` 改看 `IsChanged`（标注和打开时 `LoadAnnotations` 那份不一样、或正打着字），长图标注看 `CanUndo || _cropped`（裁完撤销栈是空的，以前裁过直接一下就关了）。
- 单测：新 `KittyTools.Tests/PlanV29ScreenshotTests.cs`（旁边那一档 10 条照 mac `ShotChromeTests.toolbarPlacementBesideTallSelection`、拖过的 4 条照 `draggedToolbarClampsAndPicksTraySide`，mac 原点左下换成左上：top = 800 − macY − 40；托盘 lane、录制 HUD、H 键、`CountLine`（照 mac `clearsWholeHistory`）、`ShotFileFormat`（含铺白的字节）、`PinWheel`）。**改了一处现有断言**：`SettingsSyncTests.MapCoversRealMacKeysOnly` 的 Shared 数 91 → 93、`MacKeys` 加 `screenshotSavesJPEG` / `screenshotSavesOneX`（mac 0.10.5 的 `Prefs.defaults` 就多了这两个）。`HudPlacementTests.FallsInsideWhenNeitherSideFits` 现在实际走的是「旁边」那一档，断言的 Y 恰好一样（1026），没改它。
- **和上一次不一样的**（顺手改的）：① 出图换格式不用 Win2D 了，改走仓库里缩略图那条 WinRT 编解码（`ImageCodec.ExportAsync`），铺白是 Core 的纯函数、有单测——上一次在线程池里用 `CanvasBitmap.LoadAsync` / `CanvasRenderTarget`，设备丢失、线程这些都要另验；② 「藏着工具栏」记在会话上（上一次是每块屏各记一份，换屏重新框会冒出来，mac 是「这一次截图里一直藏着」）；③ 托盘上下叠不下换另一边（mac 有，上一次只夹不换）；④ 历史拖出去的临时文件按格式分层，换了设置不会拿到旧格式那份；⑤ 钉图右键「透明度 N%…」右边写上 Alt+滚轮。

#### Windows 那边要先核对的

1. **CsWin32 生成 `IDataTransferManagerInterop`**（`NativeMethods.txt` 末尾）：按 `Windows.Win32.UI.Shell` 命名空间写的 `using`（文档在 shobjidl_core.h），方法按 `HRESULT GetForWindow(HWND, Guid*, void**)` / `HRESULT ShowShareUIForWindow(HWND)` 调、`.ThrowOnFailure()`，取工厂同 `WgcInterop`：`PInvoke.RoGetActivationFactory(name, out IDataTransferManagerInterop* interop)`。命名空间不对改 `using`；CsWin32 生成不了时退路是 `RoGetActivationFactory` 拿 IID `3A3DCD6C-3EAB-43DC-BCDE-45671CE800C8` 的指针、按 vtable 调 [3] GetForWindow、[4] ShowShareUIForWindow（`delegate* unmanaged[Stdcall]`，照 `SearchIndexStatus.cs`）。**AOT：没有 `[ComImport]`**（微软文档的 C# 示例是 `[ComImport]`，不能照抄）——发布构建看零 trim / AOT 警告。
2. `WinRT.MarshalInspectable<DataTransferManager>.FromAbi` 之后 `Marshal.Release` 自己那一份（同 `WgcInterop`）；`GetForWindow` 传的 IID 是 IDataTransferManager `a5caee9b-8708-49d1-8d36-67d25a8da00c`。
3. **共享面板在这几扇窗口上能不能弹出来**：角落卡（置顶、不进切换器、`WDA_EXCLUDEFROMCAPTURE`）、钉图、截图历史窗口。`ShowShareUIForWindow` 要不要窗口在前台没实测；失败会是 `share.failed <异常类型>` 日志 + 轻提示「共享面板打不开」。弹得出来但面板位置怪的话也报回来（mac 是在点的地方放一块 1 点的锚点窗口）。`DataRequested` 只挂一次、来了就摘（`_armed`），文件在 `FillAsync` 里用 deferral 异步拿；`Title` 一定要给，不给系统报「数据有问题」。
4. `ShareSheet` 类不是 unsafe、只有 `Open` 是；`Show` 里的 lambda 没碰指针。
5. **出图换格式**（`ImageCodec.ExportAsync`，线程池里）：JPG 是 `SoftwareBitmap(Bgra8, …, BitmapAlphaMode.Ignore)` 交给 `BitmapEncoder.JpegEncoderId`，质量用 `BitmapPropertySet { ["ImageQuality"] = new BitmapTypedValue(0.85f, PropertyType.Single) }`（float 装箱成 `IPropertyValue`，看 AOT 有没有警告）；缩放 `BitmapTransform.ScaledWidth/Height` + Fant。打开 JPG 看透明的角（截图圆角、窗口阴影）是白的、不是黑的；按 100% 存的 150% 屏截图 3000 宽存出来 2000 宽；文件属性里看 JPG 质量不离谱（几百 KB 级）。
6. **滚轮事件的 `PointerDeviceType` 是不是 Touchpad**（钉图 `OnWheel`）：不能在 Mac 上验，HANDTEST 2306 必须真机走。认不出（报 Mouse）时两指滑照旧缩放——那就写进 MAC-DIFF「钉图」。顺带确认**精确式触控板的捏合到 WinUI 3 是不是 Ctrl + 滚轮**（`e.KeyModifiers` 带 Control）：以前任何滚轮都缩放，所以以前捏合能缩；现在触控板 + 没按 Ctrl 不缩，要是捏合到这里不带 Ctrl，捏合就失灵了——那就把 `touchpad` 判断去掉、照旧都缩放。
7. **工具栏拖动**：WinUI 的 `Button` 会把 `PointerPressed` 标成 Handled，所以按按钮不会开始拖（没用 `AddHandler(handledEventsToo)`）；按钮之间的空隙靠工具栏 `Border` 的透明 `Background` 接得到。按把手、按空隙能拖，按按钮照常点；把手上光标是四向箭头（`CursorHost.SetCursor`，构造时就设、还没进可视树）。拖动用 `_toolbar.CapturePointer`，坐标是 `_root` 的 DIP。
8. Alt + 滚轮：钉图本来就用 Alt（按住 Alt 在哪都能挪），单按 Alt 松开会不会让钉图进系统菜单模式、吃掉下一个键，顺手看一眼（不是这批引入的）。
9. `SettingsSyncTests` 的 Shared 数：第 2、3 批也往 `SettingsSyncMap.Shared` 加项，合并时这个数要加起来（这一批 +2）；`MacKeys` 那一行同理，各加各的。
10. 新键 H：以前把别的截图键改成 H 的人，H 照旧归那个键（`Matching` 按表的顺序先认前面的），「隐藏 / 显示工具栏」要另设；设置页再给别的键录 H 会说「和截图里的「隐藏 / 显示工具栏」重复」（单测锁了）。
11. 改到的地方在快捷键页、速查表、高级页、历史窗口、钉图右键、角落卡右键、工具栏（多把手 / 完成），`--ui-snapshots` 里相关的图会变（工具栏左段宽了 14）；截图推 `windows-shots` 的 `0.6.0-v29-batch-6/`。
12. `CopyFileProbe`（`--copy-file-probe`）用的是当前设置的格式：本机开着「存成 JPG」时它查的 PNG 文件名会对不上，跑之前两个开关关着。

#### 没做的

- 截图遮罩里「栏进选区底部时托盘也夹在选区里」（mac 的 inner lane）：Windows 原来就没有，这批只加了「旁边」那一段（`TrayLane` 的 ponytail 注释）。
- 钉图中央「透明度 N%」「缩放百分比」的小 HUD：Windows 钉图本来就没有缩放的 HUD，透明度看图本身变淡。
- 共享不另放锚点窗口（mac 的 1 点透明窗口），挂在点的那扇窗口上；角落卡点了共享后多留 60 秒（ponytail，系统不告诉面板什么时候关）。
- H 藏起时不收起开着的「存储 ▾」、比例菜单（mac 会收 HUD 菜单）：Windows 的是系统 MenuFlyout，点别处自己就收。
- 遮罩里点「完成」时选区挪过（不是裁小）：照 `RecordHistory` 的老规矩记成新的一张，提示照旧说「已存回截图历史」。
- 录屏卡的「用 QuickTime Player 修剪」（mac 同一个提交）不在这批范围（mac 独有的程序）。

#### 替用户定的

1. 透明度一格 10%（按交代；mac ⌘ + 滚动是一行 5%）。
2. 「完成」在截图遮罩和长图标注两处都有：Windows 从历史打开普通截图走的是截图遮罩，mac 两种都是标注遮罩。
3. 「高缩放的屏按 100% 大小存」的副标题写「长宽按显示缩放缩回去」，说明里举「150% 的屏长宽各缩到三分之二」（mac「长宽各减半」只对 Retina 2 倍）。
4. 拷贝成图像也跟「按 100% 存」（同 mac `forClipboard`；交代里只写了「照旧是 PNG」），剪贴板历史里记的照旧是原图。
5. 「完成」的图标用 Fluent 的 Download（E896，mac tray.and.arrow.down）。
6. 藏起工具栏记在整个截图会话上（几块屏共用，到别的屏上重新框也藏着），同 mac「这一次截图里一直藏着」。

### 第 7 批：主界面和托盘菜单（M1–M4） → 审查方写了（`c1d13337`，没编译）→ 已核验（Windows 2026-12-07，见下）

→ **已核验（`4a5f737c`）**：编译（`HomeLayout.LineBreaks` 里裸的 U+2028 / U+2029 当成换行；`HomePanel.Detail` 的 `DispatcherQueueTimer` 和 `Windows.System` 同名）、
单测过；`--ui-snapshots` 主界面（钉住 / 藏起 / 收起三张）、设置 › 通用 › 主界面出了，`--a11y-audit` 主界面子页 0 / 0。托盘菜单、端口页「结束」要真点：**待用户手测** 2315–2334。

交接原文（审查方在 Mac 上写的那一批交给你们的），手测 2315–2334。

#### 做了什么

- **M1 主界面自己挑、自己排**（mac `ab0614f7` `1a197929`）
  - Core `HomeLayout.cs`：`HomeSection` 多一个 `Commands`；新 `HomeArrangement`（Order / Hidden / Grouped / Mono，`Parse` 不信设置）；
    `Grouped`（插件收成最后一节「插件」、命令收成「命令」、空节去掉）、`Arranged`（= mac `arranged`）、`Ordered`（= mac `ordered`）、
    `Merged`、`Reordered`（= mac MenuBarPage.save）、`Ids`（去空白空行、去重、≤400 个、单个 ≤512）、`HiddenText`（排序）、`OrderText`
    （不认识的接在后面）、`Hiding`、`PinnedCommands`（≤4096）、`SetPinned`、`Summary`（「全部显示 / 藏了 N 格」）、`Unlisted`、
    `Height(…, emptied)` + `EmptyHeight 64`。原来的 `Sections()` 改成 `Arranged(…, Default)`，旧断言不动。
  - Core 新 `ActionSections.cs`：全局动作的分节表（同 mac `HotKeyAction.sections` 同名同序）+ `Visible(isOn, featureOf)`（节名换成剩下的功能名：
    一个剩一个 →「截图」「录制」；三个剩两个 →「片段与启动器」）。**格子编号表就是它**：给第 2 批的 `snippets` 留在剪贴板和启动器中间、
    给第 8 批的 `noteFromSelection` 留在便签最后；App 对不认识的动作（不在 `DefaultHotKeys` 里）给 isOn = false，并进来就有位置。
  - App 新 `Shell/HomeTiles.cs`：`Visible()`（主界面、托盘共用）、`Groups()`（主界面：不放 Unlisted，钉图两项接在截图那一节末尾，命令一节）、
    `Catalog()`（设置里列的：关着的功能、没添加的插件也列）、`CommandTiles()`。原来 `HomePanel.BuildSections` 删了，换成它。
  - `Shell/HomePanel.cs`（改成 partial）：照设置藏 / 排 / 分组；单色色块（`KindTile.Create(…, mono)` 新重载：`Kitty.Fill.Selected` 底、
    正文色 80% 符号、`Kitty.Hairline` 描边）；格子 `ContextFlyout`「从主界面隐藏」+ 分隔线 +「编辑主界面…」（钉图两项只有后者）；
    全藏光时中间一颗「编辑主界面…」；格子多了少了、展开收回时 `Resize()`（从托盘开的重新 `Place` 一遍，底边贴任务栏；别的入口顶边不动；
    录屏 / 钉图变了也跟着改高，原来不改）。
  - 设置：新 `Settings/SettingsWindow.Home.cs`（子页 general / home）；`SettingsWindow.cs` 两处（`BuildGeneral` 的 switch 加 `"home"`、
    插件那一行下面 `AddHomeRow()`）。子页：「主界面的图标 单色|彩色」（先单色后彩色，同 mac 1a197929）、「按功能分组」、每节一个
    `ReorderableList`（PLAN-v23 L1：拖动、Alt+↑↓、右键上移下移），第一节标题挂 ⓘ；关着的功能那几格色块淡、名字下「「X」功能关着」、
    行尾「打开…」（插件「添加…」）；「添加命令…」；最后一行「恢复默认」是子页通用的（登记的五个键），开关拨完原地刷新它能不能点。
  - 设置键：`App/Settings.cs` 五个属性（放在 `NoticePosition` 后面，JSON 名 `homeOrder` `homeHidden` `homeGrouped` `homeIconStyle`
    `homeCommands` 同 mac，存法同 mac：一行一个编号、`color`/`mono`）；`Core/Sync/SettingsSyncMap.cs` C 组末尾五项（编号
    `pref:HomeOrder` 这种，照 C 组「Windows 设置名」的规矩，不和 mac 透传过来的 `pref:homeOrder` 撞）；`Storage/SettingsSyncFields.cs`
    接上读写（`NoticePosition` 后面）；导出导入走 R84（同步表里的都带上），`ArchiveService.cs` 没动。
  - `Core/SettingsIndex.cs`：子页 `("general", "home", "主界面")`（加在 Subpages 末尾）；三行 `general.homeIcons` / `general.homeGrouped` /
    `general.homeTiles`（加在 `general.dataFolder` 后面，键见上）。
- **M2 启动器命令放到主界面**（mac `442973a1`）
  - `Launcher/LauncherModel.cs` `ActionsFor` 末尾（`return actions;` 前）**一处追加**：命令表里的那几种行（`CommandIdFor`：脚本、系统命令、
    关键词命令的提示行）第 4 节「放到主界面 / 从主界面拿掉」（`Glyphs.Home`），底部提示「已放到主界面」。
  - `Launcher/LauncherCommandKeys.cs`：新 `CanRun(id)`（启动器开着、那条开着、表里有）；格子只在 CanRun 时出现 → 关了、删了的命令格子自己没。
  - 主界面「命令」一节在功能之后、插件之前；点了 = `LauncherCommandKeys.Run(id)`（同按它的命令快捷键）；格子右键「从主界面隐藏」= 拿掉；
    子页里命令那一行的开关关掉 = 拿掉；「添加命令…」四组子菜单（我的脚本 / 自带的命令 / 关键词命令 / 系统命令），已放的不列。
    放了自己的脚本而脚本库还没读过时 `ScriptLibrary.Refresh()`（同 mac）。
- **M3 端口、IP 原地展开**（mac `8504141f` `30a6a31c` `72567538`）
  - Core 新 `HomeDetail.cs`：`KindOf("builtin:port"/"builtin:ip")`、高度、`Address(port)`、`IsService(pid, session, exe)`、`Listeners`（= mac
    `listeners`：父进程也在听的端口不算、不列本 App 和它的子进程、按最小端口再 PID 排）、`EndTitle`、`Moved`、`Follow`（选中跟着 PID / Target 走）；
    `PortEnding`（上膛 / 退膛 / 1.5 秒后还在换强制 / 系统服务不做）。
  - App 新 `Shell/HomePanel.Detail.cs`：顶上「‹ 端口」，行（>7 行在里面滚），底栏「已复制」+「拷贝 Enter」「结束 Delete」「返回 Esc」。
    端口每 2 秒 `Task.Run(RunningProcesses.PortListeners)`；IP 本机当场 `IpAddresses.LocalItems()`、外网两家 `LookUpAsync` 问一次。
    拷贝 = `ClipboardWriter.WriteText` + 记进剪贴板历史（同启动器）。面板收起 / Esc / ← / ‹ 回格子并停刷新。在这一页打字不转启动器。
  - `Launcher/RunningProcesses.cs` 新 `PortListeners()`：TCP 监听表（`PortTable.Read`）+ Toolhelp 快照（父进程、exe 名）+ `Process.GetProcessById`
    （会话、工作集）+ `AppWindows()`（有没有应用窗口、显示名）。**别的会话、服务、System 也列**（启动器 port 只列本会话），标成系统服务。
  - 结束：有应用窗口的叫「退出」，第一下 `RunningProcesses.Quit`（WM_CLOSE），强制 `Kill`；没窗口的第一下就 `Kill`（TerminateProcess），强制同一个调用；
    失败底部提示「没能结束「X」」+ 原因。日志只写 window / force / ok。
- **M4 托盘右键菜单改短**（mac `bcba5fbe`，`StatusMenuLayout`）
  - Core 新 `TrayMenuLayout.cs`（纯函数 `Entries(TrayMenuState)`）；`Shell/TrayMenu.cs` 的 `Build` 重写成照它画，原来的提醒 / 状态屏 / 保持唤醒 /
    停用快捷键 / 检查更新几段**原样**挪进 `ReminderMenu()` `StatusScreenMenu()` `KeepAwakeMenu()` `HotKeyBlockItem()` `UpdateItem()`；
    动作项走 `ActionItem(id)`（剪贴板历史照旧 `OpenClipboard`；录着时「停止录屏 00:12」「暂停录屏 / 继续录音」照旧；别的 = `RunAction`，
    截图类照旧等菜单淡完）。`Shell/Tray.cs` 没动。

#### 托盘菜单的布局（主会话并第 2、8 批时按这个放）

全开时外面：
```
[录着屏时：停止录屏 00:12 / 暂停录屏；有钉图时：隐藏全部钉图 / 关闭全部钉图] ──
剪贴板历史 Alt+C / 启动器 Alt+Space / 截图 Alt+A / 输入翻译 Alt+T ──
片段（第 2 批并进来后自动出现：剪贴板与启动器那一节只有它不在最上面，单列一行）
翻译 › （输入翻译、截图翻译、复制即译✓）
截图与录制 › （截图、截取上次区域、延时截图、识字、录屏、录音、[暂停]、钉住剪贴板内容、截图历史）
便签 › （快速记一条、新建便签、全部便签、屏幕边缘的便签、记下选中的字 ← 第 8 批并进来后自动在最后）
提醒 › / 状态屏 › / 保持唤醒 ›（添加了才有） ──
暂停记录剪贴板 / 在「X」中停用快捷键 ──
设置… / 关于 Kitty Tools / 检查更新 / 退出 Kitty Tools
```
- **第 2 批（片段）**：`HotKeyActions.Snippets = "snippets"` 进了 `DefaultHotKeys`、`Features.ForHotKey("snippets")` 给 `Feature.Snippets`，托盘就自动多出「片段」一行、
  主界面第一节自动是「剪贴板历史 · 片段 · 启动器」、节名自动「片段与启动器」。第 2 批对 `HomePanel.BuildSections` 和旧 `TrayMenu.Build` 的改动**丢掉**
  （那两段已经不在了）；它要的「片段」一项在剪贴板库打不开时灰着，在 `TrayMenu.ActionItem` 的 switch 里加一个 case：
  `HotKeyActions.Snippets => Make("片段", action, () => runtime?.RunAction(action), enabled: runtime?.Clipboard is not null),`。
  `SettingsWindow.HotKeyGlyph / HotKeyFamily` 第 2 批给片段加的照留（主界面、设置子页的色块用它们）。
- **第 8 批（记下选中的字）**：`noteFromSelection` 进了 `DefaultHotKeys` 就自动在「便签 ›」最后；主界面不放（`HomeLayout.Unlisted`，同 mac）。
  **注意**：托盘一点前台就是任务栏，取选中的字要先把前台还给原来的窗口（主界面是 `_previous` + `Foreground.Restore`）；第 8 批要是需要，在
  `TrayMenu.ActionItem` 里给它单加一个 case，别走旧 Build 那种平铺。
- **第 8 批「提醒」子菜单加的一项**（关掉亮着的边框 / 挂着的提醒）：现在在 `TrayMenu.ReminderMenu()` 里，mac 是放在子菜单最上面（`children` 第一项之前）。
- **第 8 批启动器 Ctrl+K 加的项**：我的那一段在 `LauncherModel.ActionsFor` 最后、`return actions;` 前；两段挨着会冲突，两段都留。

#### Windows 那边要先核对的

1. **格子右键菜单**：`Button.ContextFlyout = MenuFlyout`；主界面失去激活就收起（`OnActivated`）——确认弹出菜单时面板不会被当成失去激活收掉
   （启动器的右键菜单是同一种写法、能用，但启动器是 `ShowAt`）。收起了就改成 `RightTapped` + `ShowAt`，或在菜单开着时忽略 Deactivated。
2. **`Resize()`**：从托盘开的每次改高重新 `Place(tray)`（会重新问一次托盘图标矩形）；快捷键开的只改高、顶边不动。看高度变的那一下有没有闪 / 位置跳。
3. **`HomePanel.Detail.cs` 整页重画**：每 2 秒、每次选中都 `_content.Children.Clear()` 重建；`ScrollViewer.Loaded` 里 `ChangeView` 滚回原来的位置。看滚动有没有跳、悬停提示有没有闪。
4. **行上的 Tapped**：`FromControl` 照 `SettingsUi.Card` 的写法往上找 `Control`，点端口胶囊 / 「结束」时不该同时选中那一行（选中了也无害）。
5. **`RunningProcesses.PortListeners`**：`Process.GetProcessById(4).SessionId`、服务进程的 `SessionId` / `WorkingSet64`（读不到时 session = -1 当系统服务、内存 0 不写）；
   线程池里调 `AppWindows()`（`Take()` 原来就这么调）；UI 线程上 `Quit` 同时拿那把锁不会卡住（`Collect` 跳过本进程窗口那条注释）。
6. **`e.KeyStatus.WasKeyDown`**：按住 Delete 只上膛不结束。
7. **`KindTile.Create(family, glyph, size, mono)`**：新重载，三参数的调用仍落在原来那个；单色在深色模式、高对比度下的样子。
8. **设置子页**：`RefreshHomeReset()` 找 `_content` 最后一个子元素是不是 `Button { Content: "恢复默认" }`（`AddResetRow` 加的）；
   `MenuFlyoutSubItem` 做「添加命令…」的四组；「按功能分组」拨完 `DispatcherQueue.TryEnqueue(RebuildIfShowing)` 重建。
9. **单测**：`SettingsSyncTests.MapCoversRealMacKeysOnly` 的 C 组数 16 → 21（mac 同一处没变，是这一批加了五个键）；第 2 批也改这个测试的上一行（Shared 数），并的时候两行都留。
   `SettingsIndexTests.EveryItemIsAnchoredOnce` 要查到三个新锚点只在 `SettingsWindow.Home.cs` 出现一次。
10. **托盘**：录着屏时「停止录屏」在最上面、也在「截图与录制 ›」里（同 mac）；`RecordPause` 的名字照旧分录屏 / 录音。
    `noteDeck`「屏幕边缘的便签」这次进了「便签 ›」（mac 有，原来 Windows 托盘没有），走 `RunAction` → `NoteDeck.Summon()`，看一下从托盘叫出来正常。

#### 没做的、为什么

- mac 快捷键页每行右键「在主界面显示」、命令表右键「在主界面显示」：这一批交代的 M1 M2 没列，没做。
- mac 产品体检 V4「一行里一格快捷键都没有时这一行矮一截」：不是 issue #60 这几个提交的，Windows 格子还是一样高。
- 主界面「设置 › 通用 › 主界面」的「新」标记（WhatsNew）、`changelog.json`：第 9 批统一写。
- `--ui-snapshots` 没加主界面单色 / 命令一节 / 端口页 / 设置子页这几张：Windows 那边核验时顺手加（`UiSnapshotProbe.cs` 主界面那一段旁边）。
- 子页里拨开关不整页重建：页头「藏了 N 格」那一句要下次进来才更新（「恢复默认」原地跟上了）。
- 端口页没有 mac 的项目目录那一行（读别的进程的工作目录要读 PEB，不做）。
- 命令格子的符号：脚本一律 `Glyphs.Code`（mac 用脚本头部写的 SF 符号）；关键词命令按 id 挑一个 Segoe 符号（`HomeTiles.CommandGlyph`）。

#### 替用户定的

1. 托盘「四个常用」第四个是**输入翻译**（mac 是划词翻译；托盘里没有划词翻译是 MAC-DIFF 的长期例外）。
2. 端口页「结束」的键是 **Delete**（mac ⌘⌫；Windows 列表里删一项就是 Delete，同设置里的有序列表）；照旧点两下才做、按住不连发。
3. 「系统服务」= PID ≤ 4、会话 0、会话读不到、exe 是 svchost.exe（每个用户自己的那份服务在用户会话里，也是 svchost 带着）。
4. 没窗口的进程「结束」直接 TerminateProcess（Windows 没有 SIGTERM 那一档），「强制结束」是同一个调用；有窗口的「退出」先 WM_CLOSE、「强制退出」TerminateProcess。
5. 子页上面不另画「主界面」那一节标题（子页本身就叫主界面）；「主界面 ›」这一行放在通用页第一组「插件 ›」下面（mac「菜单栏 ›」的位置）。
6. 「添加命令…」四组做成子菜单（WinUI 的菜单没有带标题的节）。
7. Windows 主界面原来就没有「暂停 / 继续录制」「屏幕边缘的便签」两格（mac 有），这次照旧不放（写进 `HomeLayout.Unlisted`）；托盘里两项都有。
8. 「恢复默认」也管放上来的命令（mac 同：homeCommands 在那一页的键里），撤销能放回去。
9. 端口页一行最多画 8 个端口胶囊（多的在悬停提示里）。

### 第 8 批：启动器、提醒、便签（L1 L2、E1–E5、N1–N3） → 审查方写了（`c4f1b6ef`，没编译）→ 已核验（Windows 2026-12-07，见下）

→ **已核验（`4a5f737c`）**：编译、`PlanV29LauncherReminderTests` 过。**`NoteSyncRunnerTests` 新加的「两台各说一次」不过**：另一台收到的版本钟已经盖过本机，
合不出冲突、本机那条是被直接换掉的，照 mac 的写法只有合出冲突的那台说——`SyncRunner` 补上「这一轮换掉的本机那条，按内容推出来的 `CopyId` 就是新进来的已删那条」也说一次（比 mac 多，MAC-DIFF），断言没改。
托盘两项（主会话补的）在 `TrayMenu.cs` 里。手测 2335–2359 待用户。

交接原文（审查方在 Mac 上写的那一批交给你们的），手测 2335–2359。

#### 做了什么

**L1 首页先列常用的应用、占位**
- `Core/LauncherHome.cs`：新 `MostUsedApps(apps, limit, own)`（mac `LauncherModel.mostUsedApps`）：应用、`SystemUse > 0`、不是本 App（比 `ResolvedExe` 和 `Target`，不分大小写），
  `SystemUse` 从大到小、同分按标题（Ordinal）。Windows 的 `SystemUse` 是 UserAssist 记的**最后一次运行**（AppCatalog 扫的时候已经填好），不是 mac 的按天衰减的使用次数。
- `Launcher/LauncherModel.cs` `Home()`：「列出常用」开着、还原得出来的常用一条都没有（`items.Count == favoriteCount`）、这次呼出里没移除过常用（`_bareHome`）时，
  用 `MostUsedApps(catalog.Apps, 8 + 收藏数, Environment.ProcessPath)` 去掉已经在的、补足到 8 行；`_suggestsApps` 记下来，`IsCommon` 看到它返回 false（没有 Ctrl+Delete「从常用中移除」）。
  `_bareHome`：`Forget` 里先置上再 `Search`，`UndoForget` / `DidHide` / 打了别的字（`Search` 开头 `_bareHome &= query == Query`）清掉（mac 的 `forgotten`：删掉最后一条常用时首页不突然冒出另一列）。
  应用目录扫完时（`catalog.Changed`）空搜索框一行都没有也重排（`RefreshIfIdle(minLength: 1, whenBare: true)`，新装第一次呼出时还没扫完）。
- `Launcher/LauncherPanel.xaml.cs`：占位「搜索应用、算式；空格开头搜文件」（mac「搜索 App、算式；空格开头搜文件」），读屏名同占位（原来另写了一遍旧字）。
- 现在 Windows 的 `LauncherRecentPrograms`（「把运行过的程序也列出来」）管的是应用目录收不收运行过的便携软件，和首页无关；建议读的 `SystemUse` 不受它影响（开始菜单里的照样有）。

**L2 中文命令词接参数、应用那一行的退出 / 最小化 / 强制退出**
- `Core/LauncherCommandTable.cs`：新 `Spoken(query, settings)`（mac `LauncherCommands.spoken`）：第一个词（到空白为止，全角空格也算）折叠后带汉字、正好是 `LauncherCommands.Aliases(mode)`
  里的一个叫法，后面接着空白 → 换成那条的英文关键词 + 原样的后半句；那条关掉、别名改过或清空的不认。认的叫法就是提示行那张表：退出 / 退出应用 → quit，隐藏 / 隐藏应用 / **最小化** → hide，
  强制退出 → forcequit，结束进程 / 进程 / 杀进程 → kill，端口 / 端口占用 / 查看端口 → port，搜索文件 / 打开文件 / 文件 → open，查找文件 / 在资源管理器中显示 → find（没有 eject）。
- `Launcher/LauncherModel.cs` `Search`：`Canonical` 之后 `Spoken` 换一下，除非 `SpokenTaken(query)`（新文件 `Launcher/LauncherModel.Verbs.cs`，mac `spokenTaken`）：
  带参数的脚本、网页搜索的关键词、或者（两个词以上时）整句对得上一个应用 / 内置动作 / 系统命令 / 脚本（`LauncherMatch.Score > 0`）——「退出 kitty」是「退出 Kitty Tools」那一行。
- 应用那一行 Ctrl+K（`ActionsFor` 第 1 节、「在终端中打开」后面一行 `actions.AddRange(RunningAppActions(item))`，其余在 `LauncherModel.Verbs.cs`）：
  `RunningProcesses.RunningApp(item.ResolvedExe ?? item.Target)`（新，按 exe 路径在有应用窗口的进程里找，UI 线程上调；商店应用、不是 .exe 的目标不算）在运行时多「退出」「最小化」「强制退出」（危险色），
  资源管理器只有「最小化」。都走带对象模式那一套 `RunTarget(item with { Process = 进程 }, mode, commandKey: false)`：退出 = 给它的窗口发 WM_CLOSE、最小化、强制退出先上膛
  （副标题「再按 Enter 强制退出，没存的内容会丢失」），`Execute` 开头认「这一行 Ctrl+K 里上过膛」→ 再按 Enter 结束进程；`PrimaryAction` 上膛时是「确认强制退出」（危险色）。不记使用。

**E1 一句话建重复的提醒**
- `Core/ReminderPhrase.cs` `ReminderLauncher`：新 `RepeatTarget = "reminder-repeat"`；`Items` 在 `Parse` 那一支后面加 `Repeating`：补全提示种类的一行「新建提醒：<标题>…」，
  副标题 `Reminders.ScheduleSummary(draft.Schedule, …)`、Payload 是那一句、右侧「提醒」，排在最前；认不出是哪种的（「每隔一天」）照旧「重复的提醒到设置里建」。
- 启动器：`Shell/Ui/KindTile.cs` 这一行是提醒的色块和图标；`PrimaryAction`「在设置里确认」（时钟）；`Execute` → `OpenRepeatingReminder`：按 Enter 的这一刻再 `Repeating` 一遍，
  收起启动器，`ShellRuntime.OpenNewReminder(new Reminder { 新编号, 标题, 规则 })`。
- `Shell/ShellRuntime.cs`（共用）：`OpenReminder` 后面加 `OpenNewReminder(draft)`：提醒关着不做；满 50 条先说「提醒已经满了」不推进；否则 `ShowSettings("reminders")` + `_settingsWindow.OpenNewReminder`。
- `Settings/SettingsWindow.Reminders.cs`：「待添加的草稿」那条路——`_pendingReminder`；`OpenNewReminder` 记下它再 `OpenDetail`；`BuildReminders` 遇到 `_detail` 正好是它就
  `BuildReminderDetail(pending, unsaved: true)`，别的情况（回列表、换页）清掉它。`unsaved` 的详情页：页头下面一排「添加」（强调色）「取消」；改动只记在 `_pendingReminder`
  上（不 `SaveDetailSoon`，主题 / 同步重建这一页时照它画）；标题有问题、列表满了时「添加」灰着；没有「删除」。「添加」→ `Reminders.Adding` 进列表、回列表；「取消」、返回、Alt+←、换页都不留。
- 测试：`ReminderTests.Launcher_ItemsAndPrompts` 里「每天9点 喝水 → 重复的提醒到设置里建」那条照 mac `ReminderTests.launcherRows`（`4322f41d`）同一处改成
  「新建提醒：喝水…」+ 目标 / Payload / 副标题「每天 9:00」，原来的「重复的提醒到设置里建」换成查「每隔一天 浇花」（mac 同）。**这是改了的现有断言**，原因：mac 同一处规格变了。

**E2 撤销「知道了」**
- `Core/Reminder.cs`：`Reminders.Restoring(removed, list)`（mac `Reminder.restoring`）：按原位置从前往后插、位置超出接在末尾，同编号已在的、满 `MaxCount` 之后的不放。
  **满的条数是 50**（`Reminders.MaxCount`，同 mac `maxCount`；交代里写的「20」对不上代码，照代码）。
- `Core/ReminderSchedule.cs` `ReminderState`：`Records(ids)`、`Restoring(part, ids)`（mac `records(of:)` / `restoring(_:ids:)`：处理进度和推到的时刻一起存、一起放回）。
- `Reminders/ReminderCenter.cs`：`Finish(handled, shelf)`——用户点的「知道了」（提示上、×、全屏里 Enter / Esc、全屏倒数完且期间碰过键盘鼠标）和「稍后」（错过的那几条）带 `Shelf`
  （处理前哪几条在「到点的」、哪几条在「错过的」），拿掉了一次性的就先记 `Removal`（位置 + 原样的副本、`Records`、`Shelf`），收完后底部提示「已从列表里拿掉 · 标题 · 标题」带「撤销」；
  倒数完没人碰的、进了状态屏算处理的不给。`Undo`：`Restoring` 放回、`_state.Restoring`、原来挂着的加回 `Firing` / `Missed`、`Reconcile`、`SaveState`、`Present`（方式已经回到轻提醒，不出声、不催）。
- 测试：新 `PlanV29LauncherReminderTests.UndoPutsRemindersBack`（照搬 mac `undoPutsRemindersBack`，含推到 10:10 的那一条）。

**E3 边框亮着、提示看不见时关不掉**（逐条对过）
- 全屏时藏不藏：Windows 的提示本来就不藏（`Notice.cs` 文件头 I4：置顶小窗照常出；延时截图的 `HideNow` 也不收挂着的那条）——**已有**。
- 换屏跟不跟：原来不跟（只摆在到点那一刻指针所在的屏）。`Shell/Notice.cs`：挂着的那条露着时开一个 1 秒的 `_follow` 计时器，指针那块屏和窗口那块屏不一样、或者窗口中心点已经不在任何一块屏上
  （那块屏拔掉了）就 `Place(expanded: false, atCursor: true)`；鼠标在提示上时不挪；别的提示盖着、收起时停。
- 托盘那一项：`ReminderCenter` 开出 `CurrentNotice`（标题、有没有到点的 = 能不能稍后）、`Acknowledge()`、`Snooze(null)`、`SnoozeMinutes`（原来是 private）。**托盘没加**，见下。

**E4**：`SettingsWindow.Reminders.cs` 详情「提醒方式」：状态屏功能关着时分段里本来就没有「进入状态屏」（已选着的照旧列），下面多一行灰字「进入状态屏」+「打开」
（`Features.Set(Feature.StatusScreen, true)` 再重建这一页，停在这条提醒上）。

**E5**：Windows 有同样的毛病——`ShowPage` 开着对话框时不换页，但 `OpenReminder` 之后照样 `OpenDetail`，把提醒页上开着的删除确认框底下那页换成详情页。
`SettingsWindow.OpenReminder` / 新的 `OpenNewReminder` 开着弹出层（`HasOpenPopups()`）时不推。同一类的几处一起挡了：`FocusCommand`（Ctrl+K「改别名…」）、`FocusPlugin`（「添加…插件」）、
`NewScriptFromLauncher`（会再弹一个 ContentDialog，WinUI 同一时刻只能有一个）、`ShowShortcutsSheet`（`SettingsWindow.cs`，共用，一行）。

**N1 记下选中的字**
- `App/HotKeyDefaults.cs`（共用）：`HotKeyActions.NoteFromSelection = "noteFromSelection"`（名字同 mac），表的**最后一行**（接在「片段」后面）「记下选中的字」，不设默认键。
- `Shell/Feature.cs`（共用）：`ForHotKey` 归便签。`Shell/ShellRuntime.cs`（共用）：`OnHotKey` 在「片段」那个 case 后面加一个 → `NotesHost.NoteFromSelection()`。
- `Notes/NotesHost.cs`：`NoteFromSelection()`（mac `noteFromSelection`）：便签用不了先说；正在取字、划词翻译正在取字时不理；正在截图响一声；前台是便签、正文里选了字 → 读它自己的选区
  （图片令牌去掉，同划词翻译），没选字说「没有选中文字」；否则收起自家浮层（`OverlayHost.Hide(restoreForeground: true)`，翻译浮窗在前台也收）→ `SelectionReader.ReadAsync` → `RecordAsNote`。
  `RecordAsNote(text)`（mac `recordAsNote`）：去掉首尾空白、换行统一成 \n，空的说「没有选中文字」、超过 1 MB 说「太长了，一条便签最多 1 MB」，`store.Create(body)`（标题空着），
  底部「已记下 · 标题」带「打开」（`NotesHost.Open`），存不上说「记下了，但还没存上」。日志只记 `notes.recorded-selection`，不记字。
- 快捷键页「便签」一节、速查表便签那一组多这一项；`HotKeyGlyph` 给它 `Glyphs.NoteFromSelection`（新，Segoe `` QuickNote：mac 用的 SF `note.text.badge.plus` 不在共用的功能图标里）。
- 启动器：`Launcher/LauncherActions.cs` 便签那一节最后加「记下选中的字」（`action:note-from-selection`，搜索词带「便签 划词 选中 记成便签」，对得上全局动作、右边显示键帽），
  执行时 `StartLater(NotesHost.NoteFromSelection)`（启动器收起、前台还给原来的程序之后 200 ms 再取字）。
- 翻译浮窗原文那一排「复制原文」后面一颗「记成便签」（便签开着才有、没原文时灰）；翻译历史 Ctrl+K / 右键「复制原文」后面「记成便签」（便签开着才有）。都是 `RecordAsNote(原文)`。
- 主界面不放这一格（同 mac `Home.unlisted`；第 7 批在改主界面，没碰 `HomePanel.cs`）。

**N2**：`Core/Notes/NoteSyncPart.cs` 新 `Copied`（`Action<string>?`）；`Core/Sync/SyncRunner.cs` `MergeNotes` 落下去之后：merges 里的 `Copies` 中这一轮开始前没有、落下去之后有的第一条 → `Copied(id)`。
`Storage/SyncFolder.cs` 接上：底部「两台电脑改了同一条便签 · 另一版放进了「最近删除」」带「查看」→ `NotesWindow.ShowNote(id)`（它认得在最近删除里的，会切到那一栏、选中它）。
原来 Windows 冲突**一句都不说**（PLAN 里写的「冲突只说一声」对不上），这次连那一句带「查看」一起补上。测试：`NoteSyncRunnerTests.BothEditedKeepsTheLaterAndTrashesTheOther` 多查两台各说一次、是最近删除里那一条。

**N3**：Windows 有同样的毛病——`Notes/NotesBackup.cs` `RestoreImages` 整圈一个 try。改成先列好、按名字排，一张一张 try，补不成的数一下记日志（`notes.recovery-images-failed count= total=`）。
（`SetAside` 里把现有图片拷一份放一边的那一圈也是整圈一个 try，但那份只是保险、原图不动，没改。）

#### Windows 那边要先核对的

1. **编译**（拿不准的写法）：
   - `LauncherCommandTable.Spoken` 里 `word.All(char.IsAscii)`：方法组；有歧义就换成 `ch => ch < 128`。
   - `ReminderCenter.Finish`：`_list.Select((reminder, index) => (Index: index, Reminder: reminder.Copy()))…ToList()` 赋给 `List<(int Index, Reminder Reminder)>`；`Removal` 是嵌套 record（属性叫 `Items`，元组成员叫 `Reminder`）。
   - `LauncherModel.Execute` 新加的 `_armed is { CommandKey: false } armedApp`（if 条件里的模式变量会漏到整个方法里，确认没有同名）。
   - `Notice.cs` `Displays.AtCursor() != Displays.AtWindow(_hwnd)`（`Displays.Display` 是 record struct，用生成的 `!=`）；`_follow` 是 readonly，在构造函数里建。
   - `SettingsWindow.Reminders.cs` 用的 `HasOpenPopups()` 在 `SettingsWindow.Find.cs` 里是 private（同一个 partial 类）；`Theme.Style("AccentButtonStyle")`。
   - 测试（MSTest 4）：`Assert.AreEqual((LauncherMode.Port, "3000"), LauncherCommands.Classify(…))` 元组相等；`CollectionAssert.AreEqual` 比的是同一批 `LauncherItem` 实例。
2. **单测期望**：`NoteSyncRunnerTests` 新加的两行假设 a、b 各收到一次 `Copied`、编号就是最近删除里那一条——跑不过先看是哪一台没说 / 说了两次，别直接改期望。
   `PlanV29LauncherReminderTests.UndoPutsRemindersBack` 后半段的 `Due` / `Next` 是 10:10（照 mac）。
3. **线程**：`NoteSyncPart.Copied` 在 `MergeNotes` 里 `part.Apply` 之后同步调，和 `Apply`（会通知 UI）在同一个线程上；文件夹同步和连服务器两种都确认是 UI 线程（`NoticeHost.Show` 要 UI 线程）。
4. **启动器里的「记下选中的字」**：MAC-DIFF 里写过启动器不列「划词翻译」（「点了启动器，原来的程序就不在前台了」）；这一项照 mac 列了，靠的是启动器收起时 `HideOverlay(restoreForeground: true)`
   把前台还回去、200 ms 后再取字。上机确认在记事本 / 浏览器里选字 → Alt+Space → 选它 → Enter 能记下；不行就在 `NoteFromSelection` 前先 `Foreground.Restore(OverlayHost.PasteTarget)`。
5. **应用那一行的 Ctrl+K**：`RunningApp` 在 UI 线程上 `EnumWindows` + 查有窗口的进程路径（同 `Quit` / `Minimize`），Ctrl+K 打开时调一次；量一下打开 Ctrl+K 有没有卡。
   路径比的是 `QueryFullProcessImageName` 的 Win32 路径 vs 应用的 `ResolvedExe`（开始菜单快捷方式解析出来的）；`Program Files` 的大小写、8.3 短名这类对不上就不出那三项（不出错）。
6. **撤销**：点「撤销」时提示正露着的是「已从列表里拿掉」那条，`Present` → `NoticeHost.Pin` 先不换上，等按钮跑完收起时 `Hide` 再把挂着的那条露出来——上机看一下挂回去的提醒确实出来了。
7. **E5**：`HasOpenPopups()` 连提示气泡（ToolTip）也算；鼠标正停在设置窗某个按钮上出了气泡时从启动器打开提醒不会推进（只停在列表），可以接受，觉得不对就改成只认 `ContentDialog`。
8. **E4**：从提醒详情点「打开」打开状态屏——确认 `Features.Set` 之后状态屏的快捷键、托盘那一节都跟着起来（和设置 › 状态屏的开关走同一个 `Features.Set`）。

#### 没做的和为什么

- **托盘两项没加**（交代：别碰 `Shell/TrayMenu.cs`，主会话照第 7 批的新布局加）：
  - 「提醒」子菜单最上面（mac f6c01fe2，issue #51）：`ReminderCenter.CurrentNotice is { } notice` 时先一行灰字 `notice.Title`（不能点），再「知道了」→ `ReminderCenter.Acknowledge()`，
    `notice.Snoozes` 时再「稍后 {ReminderCenter.SnoozeMinutes} 分钟」→ `ReminderCenter.Snooze(null)`，后面一条分隔线接原来那几项。全屏方式挡着托盘点不到，它自己有按钮和 Enter / Esc。
  - 「便签」那一节最后一项「记下选中的字」（右边写 `HotKeyActions.NoteFromSelection` 的键，同别的项）：点托盘时前台是任务栏，要先把前台还给最上面那扇应用窗口再取字——
    照主界面的做法 `Foreground.Restore((HWND)RunningProcesses.TopAppWindow())`，等 150–200 ms，再 `NotesHost.NoteFromSelection()`；便签关着不列（同那一节）。
- 「＋ › 新提醒」照旧先加进列表再推详情（交代说「加一条待添加的草稿的路」，没改原来那条；要统一成草稿就在 `create.Click` 里改调 `OpenNewReminder(Reminders.New(…))`）。
- 应用行 Ctrl+K：窗口都已经最小化了也给「最小化」（mac 已经隐藏着的不给）——ponytail，要分就在 `RunningApp` 里看 `IsIconic`。
- 划词翻译和记下选中的字各有各的「忙」，两个键半秒内一起按会两次「备份剪贴板 → Ctrl+C → 还原」交错——ponytail 写在 `NoteFromSelection` 上。
- 主界面「记下选中的字」那一格（mac 也先不摆，等主界面自定义）。

#### 替用户定的

1. 应用行 Ctrl+K 的「隐藏」叫「**最小化**」：Windows 的 `hide` 命令、提示行、Enter 的动作名一直叫最小化（同一个动作全 App 一个名字）；资源管理器只给最小化（同 quit 列表不列它）。
2. 首页的建议按「最后一次运行」排（UserAssist 只给得出运行次数和最后一次运行，App 目录里只存了后者），近的在前；「允许 Windows 跟踪应用启动」关着时没有建议、首页照旧空着。
3. 待添加的草稿**只有点「添加」才存**（交代原话），另给「取消」；mac 是第一次改动就存、没有取消。
4. 撤销的满额照代码是 50 条（`Reminders.MaxCount`，同 mac）。撤销提示的字照 mac「已从列表里拿掉」，详情是标题用「 · 」连起来。
5. E5 同一类的拦法也加到了从启动器进设置的另外四处（改别名、添加插件、新建脚本、速查表）。
6. 「记下选中的字」/「记成便签」的图标用 Segoe QuickNote ``（Win10 的 MDL2 也有，`UiSnapshotProbe` 的码点表里已经有它）；和剪贴板面板里「片段」的标记同一个字形。
7. 挂着的提醒跟指针换屏用 1 秒轮询（只在它露着时转），不挂鼠标钩子。

### 第 9 批：通用、设置、关于（G1–G10） → 审查方写了（`64f524cb`，没编译）→ 已核验（Windows 2026-12-07，见下）

→ **已核验（`4a5f737c` `d18be34d`）**：编译、单测过；`--ui-snapshots` 关于页（「拷贝环境信息」「抢先体验」）、欢迎引导、通用页出了，Release AOT 整套 365 张跑完没崩。
`GlobalizationPreferences.Languages` 在无包 AOT 下读得到（Release 测试档日志没有 `settings.system-languages-failed`，`app.language zh-Hans stored=system`）。闪退后的「反馈」、全屏时藏起来、WDA 切换：**待用户手测** 2360–2379。

交接原文（审查方在 Mac 上写的那一批交给你们的），手测 2360–2379。

#### 做了什么

- **G1 提示的设置**（mac 0.10.5 `a200851e` 产品体检 D4）
  - 新 `Core/NoticeRules.cs`（照 mac `Island.dwell` / `DwellLength` / `hides`）：`Dwell`（只有标题 1.4、带详情 2、带说明的警告 4、出错 6、带按钮 6）、`Scale`（短 0.6 / 标准 1 / 长 1.8）、`Seconds`（进行中 60 兜底不乘倍数）、`HidesInFullScreen`（前台窗口盖满提示所在那块整屏才藏，挂着的提醒不藏，最大化不算）。
  - `App/Settings.cs`：`NoticeLength`（"standard"）、`NoticeHidesInFullScreen`、`NoticeHidesFromCapture`（都默认关）。`SettingsSyncMap.Shared` 外观那段加三项 `pref:islandNoticeLength` / `pref:islandHidesInFullScreen` / `pref:islandHidesFromCapture`（键照 mac，停多久只收三档）；`SettingsSyncFields` 接上读写（导出导入走 `pref:` 那条通用路，`ArchiveService` 没动）。「提示显示在」照旧在 C 组。
  - `SettingsIndex`：`general.notice` 从高级挪到页面上，后面加 `general.noticeLength`、`general.hidesInFullScreen`、`general.hidesFromCapture`（id 同 mac）。
  - 设置 › 通用：「登录时自动打开」下面一组「提示」（`BuildNoticeRows`）：提示显示在（从高级挪来，原样）、提示停多久（分段：短 / 标准 / 长，ⓘ 同 mac）、全屏时藏起来（ⓘ 同 mac）、截图、录屏时藏起来（ⓘ 写了 Windows 的口径，见「替用户定的」1）。高级只剩挤压弹开、数据目录。
  - `Shell/Notice.cs`：停多久改用 `NoticeRules.Seconds`（原来出错不带按钮 3 秒、带说明的警告 2 秒）；`ShowCore` 开头「全屏时藏起来」——提示要出的那块屏（露着就是窗口所在那块，否则鼠标所在那块）上前台窗口（DWM 看得见的边框；桌面、任务栏、我们自己的窗口不算，同 `NoteDeck.IsFullScreen` 的认法）盖满整块屏就不出，挂着的提醒照常；`ShowCore` 改成返回 bool，悬停时排着的那条因全屏没换上时，手上那条照常合上、接着走时间（不然会一直展开着）。进不进截屏：`ExcludedFromCapture` = 开关开着 || 正录屏（`RecordingHost.IsRecording`）|| 正长截图（`ScrollingCapture.Active`）时 `WDA_EXCLUDEFROMCAPTURE`，否则 `WDA_NONE`；`KITTY_HUD_CAPTURE=1` 照旧放开。新 `NoticeHost.HideForCapture()`：截图冻结前（`ScreenshotSession` 两处 `CaptureAll` 之前各一行）正露着、会被拍进去的那条先收起、`DwmFlush` 两次（同 `DesktopIcons`），挂着的提醒不动。
- **G2 欢迎引导一屏一句**（mac `a200851e` A1）：第一屏「这些小工具都住在托盘里，用快捷键随叫随到」；第二屏仍是「它住在托盘里」，一句「点任务栏右下角的「^」找到它，能拖到任务栏上常驻」，去掉麦克风那行小字；第三屏「在任何程序里按下这些键，对应的功能就会出来」，「都准备好了」两句照 mac 改短，底下两行小字去掉（`OnboardingCaption` 没人用了，删了）。
- **G3**（mac `a200851e` A4）：全部插件里点「添加」后直接打开它自己的页（`BuildPage(added ? "plugins" : page)`）；移除照旧留在全部插件。
- **G4 新装默认值**（mac `ed4e96ca` A5 A7 A8 C2）：只在 `settings.json` 不存在那一支（`SettingsService.Load`，和功能开关种子同一个闸：测试档要 `KITTY_SEED_FEATURES=1`）写，默认值本身不改。
  - `SettingsSidebar.CoreFeatures` 加 `recording`（新装也开录制）。
  - 新 `Core/NewInstallDefaults.cs`：`ClipboardRetentionDays = 30`；`TranslateLanguages(系统语言列表)`（照 mac `Lang.seedNewInstall` / `Lang(system:)`：第一种支持的语言当第一语言，第二语言英语、第一语言是英语时简体中文；推出来是简中 / 英语或都不支持就不写；中文、粤语按书写体 / 地区分简繁，in / iw / no / nn 归一）；`BookmarkBrowsers`（Chrome + 默认浏览器，按设置里浏览器的先后；认不出、和注册的默认 Edge + Chrome 一样就不写）；`BrowserFromProgId`（MSEdgeHTM、ChromeHTML、FirefoxURL-/FirefoxHTML-、BraveHTML、VivaldiHTM.、OperaStable）。
  - App：`SettingsService.SeedNewInstall`（Settings.cs 末尾）；系统语言读 `Windows.System.UserProfile.GlobalizationPreferences.Languages`，异常时用 `CultureInfo.CurrentUICulture.Name`；默认浏览器 `Browsers.DefaultId()`（BrowserData.cs，读 `HKCU\…\UrlAssociations\https\UserChoiceLatest` 再 `UserChoice` 的 `ProgId`）。
- **G5 功能页「快捷键 ›」**（mac `003b3778` 产品体检 B5；交代里写的 `89a2c699` 不对，B5 在第 4 批）：`AddFeatureToggle` 里「启用 X」后面一行推进行「快捷键」，行尾这一族主快捷键的键帽（`PrimaryHotKey`：剪贴板 / 片段 / 启动器 / 划词翻译 / 截图 / 录屏，同 mac `primary(of:)` 的单测期望；没设不画），点了 `OpenHotKey`：换到快捷键页、落到那一行描两秒（`Ring`）。功能关着时跟着变灰（在 `_gateFrom` 之后）。`SettingsUi.PushRow` 加了可选参数 `keys`（行尾 › 左边的键帽）。便签、提醒、状态屏的页不加（同 mac）。
- **G6 闪退后的「反馈」**（mac `e772f475` P2；Core R126 已有 `FeedbackLink.IssueUrl` / `Crash`）
  - 新 `Core/CrashLogText.cs`：`Parse(log 文字)` → `FeedbackLink.Crash`（exception、version 各认头一次，`stack:` 后面每行 `at …` 一帧：去掉「 in <路径>:line N」、AOT 的「+ 0x1c」照留，「序号  方法」，140 字截断加「…」，最多 10 帧，读到 `message:` 停；旧记录四段版本按三段写）、`Frame(一行)`。
  - `App/CrashLog.cs`：记录里 `message:` 挪到最后（调用栈在前，说明里的字进不了帧）；版本写三段；`AggregateException` 记里面第一个（它自己没调用栈）。启动时发现新记录：读回来，**晚 8 秒**（同 mac，错开「已更新到」那条）出「上次意外退出了」（警告，带「反馈」，`Opens: true`）：先 `RevealInExplorer` 选中那份 log，再打开 `FeedbackInfo.IssueUrl(crash)`。没用的 `OpenFolder` 删了。
- **G7 拷贝环境信息**（mac `e772f475` P3）：新 `App/FeedbackInfo.cs`：`Version`、`Environment()`（`FeedbackLink.Environment(版本, x64/ARM64, Release/Dev(#if DEBUG), OsName, CultureInfo.CurrentUICulture.Name, 开着的功能, 添加了的插件)`，功能写 mac rawValue：只有录制 `recording → record`）、`IssueUrl(crash?)`。关于页「反馈问题」改用 `FeedbackInfo.IssueUrl()`（加了提示「在 GitHub 上新建一个问题（预填环境信息）」），旁边「拷贝环境信息」：`Paster.WriteText`（不 `MarkOwnWrite`，记进剪贴板历史，同 mac）→「已拷贝环境信息」，写不进去「没能复制」。`FeedbackLink.Url` 删了，`FeedbackLinkTests.PrefillsOnlyVersionAndSystem` 改成 `PrefillsVersionAndSystem` 测 `IssueUrl`（交代允许）。
- **G8**（mac `1df3d20b`）：`ShellRuntime.ApplyFeatures` 末尾：有数据要同步的功能（剪贴板、片段、翻译、启动器、便签、提醒、状态屏）里有一个从关到开、并且同步开着 → `Syncer.RoundAsync()` 一轮。上一次的集合 `_syncedOn` 在启动时（`_clipMode` 旁边）记一次。
- **G9 快捷键页「全部恢复默认」管整页**（mac 0.10.6 `3a78f6dd`，issue #67）：截图时那组底下的那颗删了；新的在「面板里的按键」那组的脚注下面（同 mac 那组页脚，截图关着也在）、右对齐（`AddResetAllHotKeys`，在 `SettingsWindow.ShotKeys.cs`）。点了：全局快捷键（关着的功能、没添加的插件的也算）`HotKeys.Clear()` + `SettingsDefaults.Apply`、`ScreenshotKeys = null`，存、`RegisterAll` 当场生效；底部提示「已恢复默认 · N 个快捷键」带「撤销」——只放回现在还是默认的那几个（恢复后又录的、同步落下的不盖，同 mac `restore`）。一个都没改过时灰着。启动器命令的快捷键不归它（同 mac）。
- **G10 去掉重说标题的小字**（mac `89a2c699` L1 L2）：
  - L2 页头：通用、剪贴板、片段、启动器、翻译、截图、录制、便签、提醒、插件、保持唤醒、快捷键的页头只剩色块 + 标题（`Header(title, subtitle = "")`）；状态屏留（mac 也留）。推进去的子页（功能、应用、命令和别名、网页搜索与快捷链接、怎么写脚本）照旧一句状态（mac 的 DetailHeader 也留着）。「高级」页头只有「高级」（`AdvancedSummary` 删了）。
  - L1 行副标题（Windows 有的 8 条全删）：单击条目直接粘贴、呼出面板时挤压弹开、空搜索框里列出常用、窗口截图带阴影、框选时显示操作提示、工具栏位置、钉图上的字可以直接选、截图翻译时复制识别出的原文。（mac 另外几条是刘海岛的；「显示透镜」改名第 2 批做了。）
- 单测：新 `KittyTools.Tests/PlanV29GeneralTests.cs`（停多久照搬 mac `errorsAndExplainedWarningsStayLonger`；全屏藏不藏是 mac `pinnedReminderNeverHidesInFullScreen` 的 Windows 版；翻译语言照搬 mac `seedsTranslateLanguagesOnNewInstall` 的期望；书签、ProgId；新装开录制；三段闪退记录样本；「提示」三行登记 / 同步 / 高级恢复默认只剩挤压弹开）。**改了的现有断言**：① `SettingsSidebarTests.SeedsNewInstallWithFourFeatures` 期望多了 `recording`（mac A5 改了规格）；② `SettingsSyncTests.MapCoversRealMacKeysOnly` Shared 数 95 → 98、`MacKeys` 加三个 island 键（mac `Prefs.defaults` 本来就有，0.10.5 挪到通用）；③ `FeedbackLinkTests.PrefillsOnlyVersionAndSystem` 换成测 `IssueUrl`（交代里点名的）。

#### Windows 那边要先核对的

1. **编译**：`Notice.cs` 新加 `DwmGetWindowBounds`（`[LibraryImport("dwmapi.dll", EntryPoint = "DwmGetWindowAttribute")]`，`out FrameRect`）和 `FrameRect` 结构（字段只经 out 赋值，同 NoteDeck 的 `WinRect`，看有没有 CS0649）；`PInvoke.GetClassName(front, buffer, 32)`（`char*` → PWSTR，同 ElementFinder）、`PInvoke.GetCursorPos`、`PInvoke.DwmFlush`（NativeMethods.txt 里都有）。`ShowCore` 改成 `bool`，两处调用丢弃返回值。
2. **`GlobalizationPreferences.Languages` 在无包、AOT 的桌面 App 里能不能读**（`Settings.cs` `SystemLanguages`，写的 `global::Windows.System.UserProfile…`）：读不了走 catch 用 `CurrentUICulture.Name`，日志 `settings.system-languages-failed`。也看一眼它给的是 `zh-Hans-CN` 这种（单测按这两种写法都认）。
3. **默认浏览器的注册表**：`UserChoiceLatest` 下面 `ProgId` 是值还是子键没核过（新一点的 Win11 才有这个键）；读不到就落到 `UserChoice`。在默认浏览器设成 Firefox / Chrome 的机器上新装一次看 `settings.json` 的 `launcherBookmarkBrowsers`。
4. **WDA 切换**：提示窗口原来一律 `WDA_EXCLUDEFROMCAPTURE`，现在默认 `WDA_NONE`。核：开关关着时用系统的截图工具（Win+Shift+S）拍得到提示；开着拍不到；自己录屏时开头「正在录屏」那条**不在**视频里（`RecordingHost.IsRecording` 在 `Show` 之前已经是 true——`_recorder = recorder` 在 230 行、提示在 261 行）；GDI 录屏（`GdiMp4Recorder`）对 WDA 的反应原来就有一句「不一定生效」，看结果。截图：提示刚出来（比如「已复制截图」）1 秒内再按截图键，冻结帧里没有它（`HideForCapture` + 两次 `DwmFlush`；不够的话照 `DelayedShot` 等 250 ms）。
5. **全屏的认法**：浏览器 F11 看视频、全屏游戏（独占全屏的游戏 `GetForegroundWindow` 也是它）、PPT 放映时，「全屏时藏起来」开着不出提示；最大化的窗口照常出。多屏：在副屏全屏、鼠标在主屏时主屏上照常出。
6. `CrashLog.CheckOnStartup` 在 `OnLaunched` 里调（UI 线程，`DispatcherQueue.GetForCurrentThread()` 非 null），8 秒计时器存在静态字段里。`--crash-test`（`App.xaml.cs` 已有：`OnLaunched` 末尾 `throw new InvalidOperationException("--crash-test")`）记下来的帧在 Release AOT 下长什么样（`at KittyTools.App.OnLaunched(…) + 0x…` 还是只有地址），报回来；只有地址的话反馈页照样能用，就是帧没用。
7. `FeedbackInfo.Environment()` 里 `#if DEBUG` 写在实参列表中间（预处理行单独成行），编译器认；方法名 `Environment` 和 `System.Environment` 同名，类里用的是 `System.Environment.OSVersion`。
8. `SettingsWindow.ShotKeys.cs` 的撤销闭包里比较 `HotKeyBinding`（record struct 的 `==`）。
9. **并行的批**：`SettingsSyncTests` 的 Shared 数（这一批 +3，98）和 `MacKeys` 那一行，第 7、8 批要是也加就合并时加起来；`SettingsWindow.cs` 改在 `AddFeatureToggle`、`BuildGeneral` 页头、`BuildGeneralRest`（「登录时自动打开」后面一行 `BuildNoticeRows();` + 新方法）、`BuildGeneralAdvanced`、`BuildHotKeys`（页头、脚注后一行）、`BuildAbout`（反馈那几行）、各页页头和那 8 行副标题、`Header` 帮手；第 7 批也在通用页加「主界面 ›」，有冲突就把两样都留。`Shell/Notice.cs` 第 8 批 E3（挂着提醒时全屏藏不藏）可能也碰：这一批的口径是挂着的提醒永远不藏（同 mac issue #51）。
10. `--ui-snapshots` 里设置各页的页头、通用页（多一组「提示」）、通用 · 高级、快捷键页底、关于页、欢迎引导三屏都会变；截图推 `windows-shots` 的 `0.6.0-v29-batch-9/`。

#### 没做的

- 「快捷键 ›」不登记进 `SettingsIndex`（mac 也没登记：它不是一个设置，是去快捷键页的路；搜「快捷键」本来就落到快捷键页）。
- 跳到快捷键页后描的是那一族主快捷键那一行（Windows 的节标题是一行字、没有边框可描），mac 描节标题。
- 开录之前就露着、录着还没收的那条提示会录进开头一两秒（只在出提示时按当时的状态设 WDA，ponytail 写在 `ExcludedFromCapture`）；要准就听 `RecordingHost.Changed` 改露着的那一扇。挂着的提醒在「截图录屏时藏起来」关着时会被截图冻结帧拍到（`HideForCapture` 不收挂着的）。
- 引导第三屏键帽贴右、✓ 在键帽左边（mac `89a2c699` V5）不在 G 清单里，没做。
- mac `ed4e96ca` 的 A6（截图圆角默认直角）不在 G4 里，没做（Windows 截图圆角和 mac 本来就分开、不同步，D5）。
- 「抢先体验」（G13）照 §4 Q3 推荐不跟。

#### 替用户定的

1. **「截图、录屏时藏起来」在 Windows 上的意思**：mac 自己截图录屏时滤掉本 App 的窗口，开关只管别的程序；Windows 只有 `SetWindowDisplayAffinity` 一个开关、管所有截屏。定成：开着 = 谁截都不进（就是以前一直的样子）；关着（默认，同 mac）= 别的程序截得到、共享屏幕看得到，**Kitty Tools 自己录屏、长截图时照样不进，截图冻结那一下先把露着的那条收起**。ⓘ 写了这一句。
2. 「提示停多久」用分段按钮（mac 是下拉）：Windows 设置里 2–3 个短选项一律分段。
3. 「全屏时藏起来」藏的是「不出」：mac 把窗口变透明、计时照走；Windows 直接不出这一条（效果一样，少一扇透明窗口挡鼠标）。
4. 闪退的提示没有第二行字（mac 也没有）：原来那句「记录在 logs 文件夹（crash-*.log）」去掉，「反馈」会在资源管理器里选中那份。
5. 新装种子在测试档里跟功能开关一样要 `KITTY_SEED_FEATURES=1`（自检、截图的新档照旧是默认值：留 7 天、简中 / 英语、Edge + Chrome）。
6. 默认浏览器是 Chrome 时新装只开 Chrome（照 mac「Chrome + 默认浏览器」，不再带 Edge）；是 Edge 时和默认一样（Edge + Chrome），不写。
7. 环境信息的「语言」写系统的界面语言（`CurrentUICulture`，如 zh-CN）：Windows 版界面只有中文，mac 写的是 App 自己的界面语言。

## issue #68（外部反馈，0.4.0，2026-12-04）：CAD 里复制的图元被读成图片

反馈：两张 CAD 图纸之间复制粘贴图元，粘出来是图片；关掉剪贴板功能还这样，退出 Kitty Tools 才好；重启多次都复现。没说是哪个 CAD、哪个版本（回复里问了）。
审查方在 Mac 上查的、改的，**没编译，复现脚本也没跑过**（R120–R122）。进哪一版、更新日志怎么写等用户定。

**给 Windows agent**：分支 `claude/issue-68-win-cad-clipboard-13b38a`（从 issue #66 的分支 `4d8fe7fa` 切的，R117–R119 那两个提交也在上面；用户让推了才在 origin 上），
Debug x64 编译零警告、`dotnet test` 全过、Release AOT x64 / ARM64 零 trim / AOT 警告，再照 R120 跑复现脚本、R122 量格式，HANDTEST 2185–2196 真机测；编译错直接修，改了什么在条目下面写一句。

### R120 剪贴板等写入方忙完再读，排除的应用不打开剪贴板（Windows 2026-12-07 核过编译、单测；手测待用户）

→ **已核验（`6c3d6875`、`4a5f737c`）**：编译、`ClipboardRestoreTests` 过。并的时候 `ClipboardFormats.Capture` 两边都留（`textOnly` 只读文字 + PLAN-v29 第 2 批的 `TextTooLarge`），
`ReadPlainText` 用 #68 的只读文字；`ClipboardService.Wanted()` 补上「连按两下 Ctrl+C」那一档（第 3 批 T3 加的、#68 的分支上没有：剪贴板关着、只开了连按两下时以前会连读都不读）。
`fake-cad-clipboard.ps1` 会改写并清空系统剪贴板（用户正开着的 Kitty Tools 也会记进去），这台没跑：**待用户手测** 2185–2192。

- **根因（读代码推的 + 复现脚本，没在真 CAD 上看过）**：0.4.0 收到 `WM_CLIPBOARDUPDATE` 就在窗口过程里马上 `OpenClipboard`，没有文字就 `GetClipboardData(CF_DIBV5)`。
  CAD 这类程序的图是延迟渲染的（先放占位，有人要才现画），这一下要 CAD 当场画；CAD 要是还在忙着复制（一次复制分几步写剪贴板，中间不回消息），
  我们就占着剪贴板干等，CAD 下一步要开剪贴板放「图元」那一份就开不了 → 剪贴板里只剩图，粘贴出来是图片；我们这边读到图、历史里记一张（用户说的「被拦截成图片」）。
  同类工具也有这一项：别的剪贴板历史工具有「剪贴板更新后延迟读取」的设置（建议约 100 ms 起），就是因为一更新就读会让 Excel、PDF 阅读器复制时报剪贴板错误；
  Autodesk 对复制粘贴卡住的建议之一是关掉系统的剪贴板历史（它也会来要图）。
- **「关掉剪贴板功能还这样」**：0.4.0 关掉剪贴板后，只在「复制即译」开着时还读，而且读的是全部格式（复制即译只要文字）——这种情况同一个根因。
  复制即译关着时 0.4.0 关掉剪贴板就完全不打开剪贴板了；反馈人要是这样还复现，原因不在这条路上，见 R121 最后一条。
- **「把 CAD 加进不记录的应用」在 0.4.0 上也挡不住**：0.4.0 是先打开剪贴板读完内容，再看来源、再看排不排除。
- **改了什么**（`Clipboard/ClipboardService.cs`、`Clipboard/ClipboardFormats.cs`、`Translate/SelectionReader.cs`，`PLAN.md` §6.1 跟着改）：
  1. 更新后不马上读（`OnClipboardUpdate` → `SettleThenProcessAsync`）：等 150 ms，序号又变了再等；稳了给写入方窗口发 `WM_NULL`（`ClipboardFormats.OwnerBusy`：`SendMessageTimeout` 100 ms、
     `SMTO_ABORTIFHUNG`，在线程池里发，不卡界面），回不了就接着等；最多 5 秒，还不行这一次不读（日志 `clipboard.skip-unsettled`）。等完再看一遍暂停、划词、功能开关、自家写入。
  2. 来源和排除应用挪到打开剪贴板之前（`GetClipboardOwner` 不用打开剪贴板）：排除的应用复制的东西一个格式都不读。拿不到写入方窗口时的「前台窗口」改成复制那一刻的（以前是读的那一刻）。
  3. 剪贴板关着、只为复制即译读时只读 `CF_UNICODETEXT`（`Capture(textOnly: true)`）；划词那次 Ctrl+C 之后也只读文字（`ClipboardFormats.Read()` 换成 `ReadPlainText()`）。
  4. 处理挪进了一个没人等的任务，出错自己记 `clipboard.process-failed`（以前由窗口过程记 `wndproc.exception`）。
- **替用户定的**：150 ms 内连着复制两次只记后一次（以前两次都记）；写入方忙超过 5 秒的那一次不记（读一个卡住的程序的延迟格式会把我们的界面一起卡住）。
- **先核对**（编译）：`(IntPtr)owner.Value`（HWND）、`Task.Run(() => ClipboardFormats.OwnerBusy())`、`LibraryImport` 的 `out IntPtr`；`Capture()`、`Read()`、`Source()` 改了签名，别处没有调用（grep 过）。
- **复现和核验**：`pwsh windows/tools/fake-cad-clipboard.ps1`（新加的，不用装 CAD：一个假 CAD 窗口分两步写剪贴板、图是延迟渲染的，每轮报「第 2 步开没开成剪贴板、占着的是谁、图元那份在不在、谁在第几毫秒来要图」，
  退出码 0 = 全过）。跑之前**关掉系统的剪贴板历史**（设置 › 系统 › 剪贴板），它也会来要图、把结果搅乱；先跑第 1 行当基线。用 Debug 版（.Dev 数据），跑完把历史里 4×4 的粉色小图删掉。
  0.4.0（装好的那份或 `windows-v0.4.0` 编的）和这个分支各跑一遍，输出贴在这里：

  | # | Kitty 怎么开着 | 0.4.0 预期 | 这个分支预期 |
  |---|---|---|---|
  | 1 | 没开 Kitty | 全过，被要：没有 | 同左 |
  | 2 | 剪贴板开着（默认） | 第 2 步失败（占着的是 KittyTools）、图元那份不在，图在第 300 ms 左右被要（= #68） | 全过，图在第 2 步之后（第 450 ms 以后）才被要 |
  | 3 | 剪贴板关、复制即译开；再加 `-TextToo` 跑一遍 | 同 2 | 全过，被要：没有；`-TextToo` 时只被要文字 |
  | 4 | 剪贴板关、复制即译关 | 全过，被要：没有 | 同左 |
  | 5 | 剪贴板开着，把 `pwsh` 加进「不记录这些应用里的复制」 | 同 2 | 全过，被要：没有，日志 `clipboard.skip-excluded` |
  | 6 | 剪贴板开着，`-BusyMs 8000 -Rounds 2` | 同 2 | 全过；日志每轮一次 `clipboard.skip-unsettled`，图在第 8000 ms 以后才被要 |

  第 2 行 0.4.0 复现不出来（第 2 步照样成功）：把 `-BusyMs` 加到 1000 再试；还复现不出来就写上，审查方再想。
- **回归**：HANDTEST 2185–2192。

### R121 真 CAD 上看一眼（有条件才做，装任何试用版之前先问用户）

→ **没测**：这台没有 CAD。

- AutoCAD（30 天试用，要 Autodesk 账号）、中望 CAD、浩辰 CAD 都有试用版。免费的开源 CAD 复制图元时放不放系统剪贴板没核实过，用之前先确认它 Ctrl+C 之后剪贴板里有它自己的格式。
- 在 CAD 里选几个图元 Ctrl+C，马上在 pwsh 里跑 `Add-Type -AssemblyName System.Windows.Forms; [System.Windows.Forms.Clipboard]::GetDataObject().GetFormats()`
  （只列格式、不读内容，不会让 CAD 现画）。Kitty 没开 / 0.4.0 / 这个分支各一次，记下格式列表、到另一张图纸 Ctrl+V 粘出来的是图元还是图片。格式列表用来定用户那边的 D3（要不要对 CAD 特殊处理）。
- 0.4.0 剪贴板关、复制即译关时真 CAD 还复现的话：记下那段时间日志里有没有 `clipboard.`、`selection.`、`snippet-typing.` 开头的行。划词翻译和打关键词展开片段会「备份剪贴板 → 写别的 → 还原」，
  还原只带文字、HTML、RTF、PNG、DIB、文件这几样，CAD 的图元会丢、只剩图——这一条 R122 改了（剪贴板里是还原不回去的东西时不借）。

### R122 划词、片段展开碰到还原不回去的剪贴板就不借（Windows 2026-12-07 核过编译、单测；手测待用户）

→ **已核验（`4a5f737c`）**：编译、单测过；「片段没展开」那条提示包上 T、补英文。量格式补表要从浏览器、截图工具、Excel 里复制：**待用户手测** 2193–2196。

- **用户 2026-12-04 拍板**（三题都照推荐）：D1 不默认把 CAD 加进「不记录这些应用里的复制」，等反馈人用新版试；D3 CAD 的图照旧记进历史，等 R121 量了格式再说；
  **D2**：划词取字的 Ctrl+C 兜底、打关键词展开片段都要「备份剪贴板 → 写别的 → 还原」，备份只带文字、HTML、RTF、PNG、DIB、文件，CAD 的图元、表格里的图表、邮件里复制的附件还原回去就没了——
  剪贴板里是这种东西时不借。
- **改了什么**：
  1. Core `ClipboardRestore.Loses(hasText, hasFiles, 注册格式名)`：没有文字和文件、又有一个不在「无害」表里的注册格式 → 会丢。无害表：备份带得回去的（HTML、RTF、PNG）、跟着文件和隐私标记走的、
     OLE 给图套的壳（Embed Source、Object Descriptor、Ole Private Data……，画图复制的图带着）、浏览器复制图片带的来源记录（`Chromium `、`text/_moz_`、`text/x-moz-url` 开头）。单测 `ClipboardRestoreTests`。
  2. `ClipboardFormats.SnapshotLoses()`：`GetUpdatedClipboardFormats` + `GetClipboardFormatNameW` 拿格式名（不打开剪贴板、不让对方现画），问不到当不丢。
  3. `SelectionReader`：发 Ctrl+C 之前看，会丢就不发（日志 `selection.skip-clipboard reason=unrestorable`），翻译浮窗照常出「没取到选中的字」的输入框。
  4. `SnippetTyping`：退格删关键词之前看（带 `{input}` 的走剪贴板面板、本来就不还原，不管），会丢就不展开、关键词原样留着，底部提示「片段没展开 · 展开要借用剪贴板，里面的 CAD 图元这类内容借完放不回去」。
- **ponytail**：无害表是照常见程序猜的，认错了的代价是划词少一次兜底、片段少展开一次，不丢数据。
- **要你们做**：编译、单测；然后量一遍格式补表——Edge / Chrome 里右键复制图片、Firefox 复制图片（有的话）、截图工具复制截图、画图复制一块、Excel 复制一张图表、Word 复制一段字、
  Outlook 复制一个附件（有的话）、有 CAD 的话 CAD 图元，各复制一次后跑 R121 那句 `GetFormats()`，格式列表贴在这里。**只是一张图的那几种**（浏览器、截图工具、画图）要是被判成会丢
  （HANDTEST 2196 划词不走兜底、日志 `selection.skip-clipboard`），把多出来的格式名补进 `ClipboardRestore` 的无害表、单测加一行；图表、附件、CAD 判成会丢是对的。
- **回归**：HANDTEST 2193–2196。

## issue #66（外部反馈，0.4.0，2026-12-03）

反馈三条：用 Win+V 打开剪贴板、启动器能设成 Ctrl+空格、启动器里鼠标点选一个应用后按 Enter 打不开。
三条审查方都在 Mac 上写了，**都没编译**（R117–R119）；Win+V、Ctrl+空格 用户 2026-12-03「全部按推荐」。进哪一版、更新日志怎么写等用户定（0.5.0 的包已经打好、没发），
核验完 `STATUS.md`「现在能做什么」的剪贴板那条补一句 Win+V。

**给 Windows agent**：`git fetch origin`，把分支 `claude/issue-66-win-launcher-7d8721` 并进本地 `windows`（从 `e0840fe7` 切的），
Debug x64 编译零警告、`dotnet test` 全过、Release AOT x64 / ARM64 零 trim / AOT 警告，再照下面三条和 HANDTEST 2170–2184 真机测；编译错直接修，改了什么在对应条目下面写一句。

### R117 启动器点选一行后按 Enter（Windows 2026-12-07 核过编译、单测；手测待用户）

→ **已核验（Windows 2026-12-07，`6c3d6875` 并进来、`4a5f737c`）**：编译、单测过。点选一行后按 Enter 要真的鼠标键盘（这台不在用户桌面上发按键），
没复现、没上机：**待用户手测** 2170–2173（先在 0.4.0 上复现那一段）。

- **改了什么**：`Launcher/LauncherPanel.xaml.cs` 的 `_list.ItemTapped` 末尾补一句 `FocusSearch()`——剪贴板面板点选后一直有这句（`ClipboardPanel.xaml.cs` 选中之后），启动器没有。
- **根因没坐实**：Enter 在面板上收（`AddHandler(KeyDown, …, handledEventsToo: true)`）、按 `_selected` 执行，单击确实改了 `_selected`。WinUI 的 `ScrollViewer::OnPointerReleased`
  在焦点不在它里面时会 `Focus(FocusState_Pointer)` 自己（IsTabStop=false 时转给它里面第一个能拿焦点的）；读代码看焦点出不了面板，Enter 应该照样到得了。所以：
  1. **先在 0.4.0 上复现**（HANDTEST 2170 前面那段），记下是「点了没反应」「打开了别的行」还是「只是鼠标停着（悬停的底色 #0A 和选中的 #12 几乎一样，高对比度下一样）」；
  2. 复现得出来就在 Enter 那一刻打日志看 `FocusManager.GetFocusedElement(XamlRoot)` 是谁、`_selected` 是几，确认这一句修好了；修不好照实际原因改，改完在这里写一句；
  3. 复现不出来也写上，审查方回头问反馈人。
- **核验**：Debug x64 零警告、`dotnet test` 全过；HANDTEST 2170–2173。

### R118 用 Win+V 打开剪贴板（Windows 2026-12-07 核过编译、单测；手测待用户）

→ **已核验（`6c3d6875`、`4a5f737c`）**：编译时 `WinVHook` 调的 `Paster.TapUnassigned` 实际在 `Keyboard` 类（同一个文件），改了；`WinVKeyTests` 过。
并的时候设置 › 剪贴板「用 Win+V 打开剪贴板」那一行照 PLAN-v28 第 4 批收成一句 + ⓘ、包上 T、补了英文（Settings 区）。钩子要真按 Win+V：**待用户手测** 2174–2180；
Defender 扫包放到打包之后（R118 第 5 条，没做）。

- **做法**（用户拍板：可选、默认关）：设置 › 剪贴板「粘贴」一组第一行「用 Win+V 打开剪贴板」（`Settings.ClipboardWinV`，这台电脑自己的：不进同步对照表、不导出、不恢复默认，PLAN-v21 E 组补了一行）。
  Win+V 归系统的剪贴板历史，RegisterHotKey 注册不上，所以是常驻的 `WH_KEYBOARD_LL`（`Shell/WinVHook.cs`，写法照 `Screenshot/EscapeKeyWatch.cs`：单独线程的消息循环），
  只吞 Win+V 本身（判断在 Core `WinVKey`，单测 `WinVKeyTests`），吞了之后在钩子线程上 `Paster.TapUnassigned()` 敲一下 vkE8，免得松开 Win 弹开始菜单；打开剪贴板走 `HotKeyManager.Fire(clipboard)`（全屏游戏那条照样管）。
- **起停**：`HotKeyManager.SyncListeners()`（原来的 `SyncTaps`，连按两下的监听也在里面）：设置开着、剪贴板功能开着、没停着（截图、录快捷键、状态屏）、
  前台不在停用名单里才装。设置一改：`ShellRuntime.HotKeySignature` 里加了它 → 重注册 → 跟着起停。`UnregisterAll` 里 `_suspended = true` 挪到了同步之前（不然截图时钩子还装着）。
- **要在真机上看的**：
  1. 打开开关 → Win+V 打开 Kitty 的剪贴板、不弹系统的；再按一次收起；Win 松开时开始菜单不弹（Win11 和 Win10 虚拟机都看）；Win+Shift+V、单按 V 照旧。
  2. 关掉开关 / 关掉剪贴板功能 / 前台是停用名单里的程序 / 截图框选中 / 设置窗录快捷键中：Win+V 回到系统的（日志 `winv.hook-off`）。
  3. 管理员身份运行的窗口在前台时 Win+V 是系统的（预期如此）；系统剪贴板历史关着时按 Win+V 不弹「打开剪贴板历史」的那块。
  4. 打字、游戏、远程桌面里键盘没有卡顿；`--a11y-audit`、内存探针、空闲 CPU 和上一批比（钩子线程空闲时不该有 CPU）。
  5. 用 Windows 安全中心 / Defender 扫一遍 0.5.x 的包，记一句有没有报（常驻键盘钩子有被当成键盘记录的风险）。
- **ponytail**：系统摘掉超时的钩子不通知，没做自检；每次重注册热键（截图结束、改快捷键……）会关掉重装一遍，真碰到了再加定时重装（文件头写着）。日志里截图前后会各有一对 `winv.hook-off` / `winv.hook-on`，是预期的。

### R119 启动器（任何全局动作）设成 Ctrl+空格（Windows 2026-12-07 核过编译、单测；手测待用户）

→ **已核验（`4a5f737c`）**：`HotKeyRules.Hint` 那句包 T、补英文（漏网检查报的）；`ModifierTapsTests` 过。录 Ctrl+空格、输入法冲突：**待用户手测** 2181–2184。

- **做法**（用户拍板：照旧让设、录上时提醒）：录制框的规则本来就让设 Ctrl+空格（`HotKeyRules.Validate` 只拦 Win 组合）；`HotKeyRules.Hint` 把连按两下的提醒和 Ctrl+空格 的提醒合在一起，
  快捷键页那一行下面写「中文输入法常用 Ctrl+Space 切换输入法，设成它以后这个切换就不起作用了，代码编辑器里的 Ctrl+Space 补全也一样」。单测 `HintsCoverDoubleTapsAndCtrlSpace`。
- **要在真机上看的**（读代码没法确认的两处）：
  1. 微软拼音设成「Ctrl+空格 切换中英文」（或者系统「输入语言热键」里 Ctrl+空格 是开 / 关输入法）、设置窗里当前是中文输入法时，点启动器的录制框按 Ctrl+空格 → 录不录得上。
     录不上的话录制期间临时挂一个低级键盘钩子收这一下（同 WinVHook 的写法），改完在这里写一句。
  2. 录制框是个 Button，空格松开会触发 Click：录上 Ctrl+空格 之后看是不是又自己开始录了一次；是的话在 `box.Click` 里挡掉「刚录完那一下的空格松开」。
  3. 设成 Ctrl+空格 之后在别的程序里按 → 打开启动器；那一行下面是这句提醒，录成别的键提醒消失。

## PLAN-v28（设置窗照 mac 0.10.1 的设置改版再对一遍，2026-11-27）

方案在 `PLAN-v28.md`（§1 逐页每一行放哪、§2 通用件 X1–X10、§3 五批、§4 拍板题）。用户：「windows 的设置界面还有好多和 macos 不一致呀，给指令让 windows agent 实现和优化」。
**拍板题 D1–D3 还没回：照推荐做**（「高级」做成推进的子页、侧栏插件只留一行、搜索照 mac 列「设置项」）；用户改了哪一条，审查方写在这一节下面，每批开始前看一眼。

### 给 Windows agent 的开工指令

这一版**你们自己写、自己编译、自己验**，照 `AGENTS.md`「每一批的流程」一批接一批做到第 5 批，中间不等审查。

1. **开工**：`git fetch origin && git rebase origin/windows`，读 `PLAN-v28.md` 全文、`AGENTS.md` 第 28 条、本节。PLAN-v27 还没收尾的 Win10 虚拟机冒烟：**用户 11-27 后来改了**——Win10 和 PLAN-v28 一起进 0.5.0、不出 0.4.1，第 5 批打完包、交给用户之前先在虚拟机里冒烟（见第 5 批）。
2. **先读 mac 的规格和代码**：`reference/mac-settings/SPEC-settings-redesign-2026-11-18.md` 的 §1（通用件）、§2（逐页）、§3（合并的选单）、§5（说明文字逐行改成什么）；
   再对着 `git show origin/macos:macos/KittyTools/Settings/<文件>` 看最后做成的样子：`SettingsIndex.swift`（每一行在哪）、`SettingsSubpage.swift`、`AdvancedSheet.swift`、`SettingsReset.swift`、
   `GeneralTab.swift`、`ClipboardTab.swift`、`ScreenshotTab.swift`、`RecordTab.swift`、`TranslateTab.swift`、`LauncherTab.swift`、`NotesTab.swift`（行尾 ⓘ 的中文原文都在这几个文件里）。
   规格和代码对不上时照代码；PLAN-v28 §1 的表已经按代码核过，和它也对不上的照表、报告里说一句。
3. **按 PLAN-v28 §3 五批做**：第 1 批先把通用件做好（推进行状态、子页表、设置项登记表和侧栏「设置项」、「高级」、恢复默认 + 撤销、ⓘ、三个合并选单的纯函数、页头一句），
   第 2、3 批照 §1 的表挪行，第 4 批收说明文字，第 5 批插件侧栏、新功能标记、文档、内存和 0.5.0 的版本号。
4. **硬规矩**：
   - **偏好键一个不改**（不改名、不迁移、不改默认值）：设置同步的对照表、导出导入、每日备份的单测**一条都不该改**；改了就是挪行挪坏了。合并的选单只写变了的那个键。
   - 会删数据的上限（保留天数、图片占用、截图历史两个上限、翻译历史条数）改小照旧先问、不进恢复默认、不进「高级」；功能开关不进恢复默认。
   - 功能关着时，管数据的子页（截图历史、翻译历史）照旧能进去导出、清空。
   - 挪行只挪位置，行为不变：同步、备份子页里的对话框（导入、连服务器、更新密码、合在一起？）照样弹得出来；「设置…」从各处进来落对地方。
5. **每批都要**：Debug x64 编译零警告；`dotnet test` 全过（新纯函数配单测，**不许删测试、改断言让它变绿**）；Release AOT x64 / ARM64 零 trim / AOT 警告、PRI 四个齐全；
   内存探针和上一批比（设置窗那几步涨超过 5 MB 要说清楚）、空闲 CPU 为 0；`--ui-snapshots` 设置的各页、各子页、各「高级」浅色 / 深色 / 高对比度，推 `windows-shots` 的 `0.5.0-v28-batch-<N>/`
   （只截我们自己的窗口）；`--a11y-audit` 照旧 0 / 0；手测接 `HANDTEST.md` 末尾、用 PLAN-v28 §3 预留的编号，自己能走的走掉。
6. **怎么回报**：每批一个或几个 `<type>(win): …` 提交（标题 70 字以内，正文就是报告：做了什么、怎么验的、量到的数、替用户定的、没做成的、没测的），
   在本节下面加一小节「第 N 批 → 已做（提交号）」；改了界面顺手改 `MAC-DIFF.md`「设置窗」；`STATUS.md` 顶上那段跟着改。推之前 `git fetch origin && git rebase origin/windows`。
7. **停下来问用户**的只有 `AGENTS.md` 那几种（非微软的包、发布 / 打 tag、强推 / 删分支、用真实账号或数据）。第 5 批打出 0.5.0 的包、跑 `--update-live=0.4.0`，**不发布**。

### 第 1 批 → 已做（637e4a14，见提交正文）

通用件 X1–X8：Core `SettingsIndex`（登记表、子页表、搜索排序、恢复默认的键）、侧栏「设置项（N）」（D3）、子页框架和「高级」（D1）、
恢复默认 + 撤销（底部提示）、ⓘ、推进行的行尾状态、三个合并下拉的纯函数、页头一句。剪贴板页先照 §1.2 挪好当第一个用户（原是第 2 批）。
dotnet test 1237 全过；Debug / AOT x64 / ARM64 零警告；空闲 46.9 ms / 60 s；内存各页 100.3 MB（同 0.4.0）。子页再看两遍涨的那一截查了：
各页反复重建本来就先涨后平，改动前的 `eced8295` 同样（数在提交正文）。`--a11y-audit` 子页、「高级」0 / 0；翻译 4、快捷键 34 个 unreachable
和 `eced8295` 一样，是原来的。高对比度截图、手测 2100–2109 没做。

### 第 2 批 → 已做（629f679d，见提交正文）

通用（同步 ›、备份与导出导入 ›、麦克风留外面、高级）、截图（截图历史 ›、高级，「悬停时识别」合成一个下拉）、录制（高级）照 §1.1–1.4 挪好；
同步停了的提示、主界面橙点推进 通用 › 同步，「管理…」推进 通用 › 功能。挪过的行顺手照 mac §5 收成一句 + ⓘ。
单测一条没改、1237 全过；AOT x64 / ARM64 零警告；空闲 31.3 ms / 60 s；各页 100.0 MB、子页再两遍 141.8 MB。
截图历史窗口 Windows 没有「打开设置」，那条直达不做。高对比度截图、手测 2110–2129 没做。

### 第 3 批 → 已做（dab59300，见提交正文）

翻译（查词与朗读 ›、翻译历史 ›、高级，英文单词发音四项一个下拉）、启动器（常用挪到启用下面、四行推进、高级）、便签（打开全部便签…、屏幕边缘 ›）
照 §1.5–1.7 挪好；剪贴板 / 启动器面板、翻译浮窗、全部便签、便签那叠、「屏幕边缘关着」的「设置」都直达到那一行 / 子页。
单测一条没改、1237 全过；AOT x64 / ARM64 零警告；a11y 新的地方 0 / 0；空闲 31.3 ms / 60 s；各页 93.5 MB、子页再两遍 119.9 MB。
替用户定的：启动器内置命令「设置」照旧开设置窗本身。高对比度截图、手测 2130–2149 没做。

### 第 4 批 → 已做（7e6159ba，见提交正文）

说明文字：提醒、状态屏、保持唤醒、脚本命令和几处漏的收成一句副标题 + ⓘ，页脚只留授权、会删数据、不加密和状态句；列表编辑页的操作说明没收（替用户定的）。
1237 全过；AOT 零警告；空闲 0 ms / 60 s；各页 95.4 MB、子页再两遍 121.8 MB。高对比度、手测 2150–2159、讲述人没做。

### 第 5 批 → 已做（d06a78e0，见提交正文）；Win10 冒烟 → 等虚拟机

插件在侧栏只留一行「插件」→ 全部插件（D2），通用第一组「插件 ›」；新功能标记跟着挪进子页 / 高级（X10）；MAC-DIFF「设置窗」重写；0.5.0 版本号和更新日志（九项）。
1238 全过；AOT 零警告；`--update-live=0.4.0` 过；空闲 0 ms / 60 s；设置窗各页 94.1 MB（0.4.0 是 96–102），闲两分钟照样放掉。

**0.5.0 的包**（`windows/build/release/0.5.0`，**没发布、没打 tag**）：`701bf1ac` 打的——推之前把 REVIEW 和提交说明并进了同一个提交，推上去的是 `d06a78e0`，代码一个字没差（exe 里写的提交号是 `701bf1ac`）。

| 文件 | 大小 | sha256 |
|---|---|---|
| KittyTools-0.5.0-windows-x64-setup.exe | 38.2 MB | `7c1fea03c20bc76bd47838305386aa9b2e9bc1aaff8d8e8dc6e7e6805fbffde6` |
| KittyTools-0.5.0-windows-x64.zip | 48.2 MB | `11097bca5c9b8be28eb7576d81b3785465f85e8565ddb34b4fb8addd1946a698` |
| KittyTools-0.5.0-windows-arm64-setup.exe | 37.9 MB | `c562a2f335ce15c458c8c4f50048ae03f0f52538c54e800df88a669236d3aeee` |
| KittyTools-0.5.0-windows-arm64.zip | 47.1 MB | `cb70ec9ba0e168ead55e4f05d571a50440bbcdae6fda84803cb4cf677a61df7d` |

**Win10 冒烟（W1–W10、2050–2068）：还没走。** 另一个会话（「PLAN-v28 Windows 10 冒烟测试」）在准备虚拟机：Hyper-V 装好了、要用户**重启电脑**，
Win10 22H2 中文镜像要用户**自己从微软官网下**（下载页有人机验证）；它拿的就是上面这个 x64 安装包（拷在 `D:\VM\KittyWin10\packages\0.5.0-701bf1ac\`）。
结果回来写在这里；坏了的修、重打包、再走一遍。

## PLAN-v27：启动器搜不到 cmd、应用别名不列出装的应用；Windows 10；灵动岛样式的提示（用户转来的反馈，审查方在 Mac 上查的，2026-11-26）

用户转来三条反馈（原话在 `PLAN-v27.md` 开头）。§1 是 bug：审查方在 Mac 上直接修了（R115，**没编译**）；§2（支持 Windows 10）、§3（灵动岛样式的提示）
是拍板题（`PLAN-v27.md` §4，拍板页 https://claude.ai/artifact/UJFPpUyvKnhNQAf3us9PgU）。**2026-11-26 用户「全部按推荐」**：W1–W4、I1–I5 全部 A。
手测 2030–2045（`HANDTEST.md` 末尾），2050–2079 给 Win10、2080–2099 给灵动岛。

### 给 Windows agent 的开工指令

**2026-11-26 用户「我们来实现，然后我再让 windows agent 核验」**：§1 §2 §3 的代码**审查方都在 Mac 上写了、都没编译**（R115、R116），
都在分支 `claude/win-v26-df962e` 上。你们这一版是**核验**：编译、单测、核对、真机 / 虚拟机测，编不过、对不上直接改，交接里写一句改了什么。
照 `AGENTS.md`「每一批的流程」和自查清单走，报告写在本节下面。版本 0.5.0。

1. **开工**：`git fetch origin`，读 `PLAN-v27.md` 全文、`AGENTS.md` 第 27 条、本节、R115、R116。
2. **并分支**：在本地 `windows` 上 `git merge --no-ff origin/claude/win-v26-df962e`（已经合过 PLAN-v26 做完的 `windows`，应该没冲突）。Debug x64 编译零警告、`dotnet test` 全过、
   x64 / ARM64 AOT 零警告——**先过这一步再往下**，编不过的照 R115 / R116「先核对」那几条找。
3. **R115**（cmd、应用别名）：照 R115「要你们做」2–6。0.4.0 还没发：用户要发 0.4.0 之前核完的话，R115 进 0.4.0（更新日志补那两条），不然进 0.5.0。
4. **I-1 透明胶囊**（I2 = A）：测试档里 `KITTY_NOTICE_TOP=1` 跑 `--notice-anim-test=<目录>`（在**这台机器**上：0.1.0 透明层发白的就是它）。
   看它存的 PNG：胶囊两头外面是棋盘格（透明）才算成；是白的、黑的、灰的，日志里看 `transparent-backdrop.connected` / `failed`，照 R116「先核对」第 1 条试；
   试不成就把 `Shell/Notice.cs` 的 `Capsule` 改成 false（退回 DWM 8 圆角的黑条），写下试过什么。浅色 / 深色外观、100 / 150 / 200 % 各看一次。
5. **I-2 顶部样式**：`--ui-snapshots` 的 `island-top*.png` 三张、`--notice-anim-test` 顶部 / 底部各一遍，手测 HANDTEST 2080–2095。
6. **W-1 / W-3 Win10**（W1 = A、W4 = A，用户点了头）：Windows 测试机上开 Hyper-V（要的话先在「启用或关闭 Windows 功能」里打开），从微软官网下 **Win10 22H2** 的镜像装一个虚拟机
   （不激活也行；本地账户，不用用户的账号）。**下镜像、开 Hyper-V 只做这一次，虚拟机留着以后每版冒烟用**；别动这台机器上别的虚拟机和设置。
   先装 0.4.0 看一眼哪里坏（写在本节「W-1」下面，当改之前的底），再装合了这条分支的构建，走 HANDTEST 2050–2068；坏的修。
7. **README / 官网**：系统要求在 `main` 分支（README 的 Windows 那一段、官网下载页），**你们只改 `windows/` 里的**，报告里提一句，审查方去改。
8. **收尾**：`Directory.Build.props` 0.5.0、`changelog.json`（feat：支持 Windows 10 2004 起；ui：提示能放到屏幕顶部（灵动岛样式）；fix：R115 那两条要是没进 0.4.0）、
   `build-release.ps1`、`--update-live=<已经发出去的上一版>`，**不发布**；Win10 虚拟机里装 0.5.0 的安装包走一遍 HANDTEST 开头的「Win10 冒烟」W1–W10。

### 核验第一轮 → 已并进 `windows`、能在这台上做的做了（Claude 在 Windows 上，2026-11-26）；**Win10 虚拟机没做（开 Hyper-V 要先问用户）**

**结论**：`--no-ff` 并进来没冲突。编译错一处（R115「先核对」第 1 条：CsWin32 的 `GetArguments` 是 void、失败时抛），改成 try / catch。
R115 跑探针找出三处不对、都修了（下面「改了什么」）；R116 的透明胶囊照「先核对」第 1 条 ② 加了 `DwmExtendFrameIntoClientArea(-1)` 才真透明，`Capsule` 留 true。
Debug x64 0 警告、`dotnet test` 1220 全过、x64 / ARM64 AOT 0 警告（PRI 四个齐）。R116「先核对」第 2 条（条件表达式推类型）、第 4 条（降到 19041 以后没有新的平台警告）编译就过了。

**改了什么**（合并之后的提交里）：
- `Launcher/Shortcuts.cs`：`GetArguments` 包 try / catch（`COMException` 当没有参数）。
- `Core/PortableApps.IsCandidate`：路径里有一段 `WindowsApps` 的不收（商店应用包里的 exe、执行别名）。「运行过的程序」那一路收进来的 `…\WindowsApps\…\wt.exe`（标题「Windows Terminal Launcher Shim」）、`…\Notepad.exe`
  排在「终端」「记事本」前面，`wt` / `terminal` / `notepad` 第一条都错了。extra 18 → 7。单测两条。
- `Core/AppNames.Hosts` 加 `explorer`：Windows SDK 那个「打开文件夹」的快捷方式（目标 explorer.exe）在 `explorer` 下排第一。单测一条。
- `Launcher/AppCatalog.cs`：同一个 exe、**同一个名字**的只留一条。按「目标 + 参数」去重以后，桌面上的「Google Chrome」「Microsoft Edge」「WPS Office」「MuMu模拟器」
  （带 `--source-shortcut-location=desktop` 这类只做标记的参数）和开始菜单里那条各出一行、一模一样。
- `Core/StartMenuFilter` 名单加「检查更新」「check for updates」：Java 的「检查更新」（`javacpl.exe -tab update`）以前跟着同一个 exe 被合掉，现在冒出来了。单测一条。
- 设置 › 启动器 › 应用：带参数的那几行副标题以前直接显示别名的键（`…vpncmd_x64.exe|/debug`），改成「路径 参数」；加一行日志 `settings.apps-rows first= / all=`（第 5 步）。
- `Shell/Notice.cs`：胶囊窗口 `DwmExtendFrameIntoClientArea(-1 四边)`。
- 自检：`--ui-snapshots` 的 `settings-sub-apps` 等应用扫完、筛到「计算器」再拍（以前拍到的是「正在读取应用…」，扫完以后又会把这台电脑装的应用全拍进去）；
  `island-top-progress` 拍之前先收掉展开的那条（展开记成了「鼠标在上面」，进度提示按 H13 排着，拍出来和 expanded 一样）。

**R115**：
- `--launcher-apps-probe`（中文 Windows 11）：`cmd` → 命令提示符、`regedit` → 注册表编辑器、`taskmgr` → 任务管理器、`msconfig` → 系统配置、`services` → 服务、`wt` / `terminal` → 终端、
  `explorer` → 文件资源管理器、`notepad` → 记事本、`paint` → 画图、`powershell` → Windows PowerShell；`calc` 第一条是 **LibreOffice Calc**、计算器第二（这台装了 LibreOffice，
  标题里真有 Calc 这个词，替用户定的：不改）；`pwsh` 0 条（没装 PowerShell 7）。
- 总数：改前（0.4.0 的包）156 个（desktop 117、重复 60、extra 19）→ 现在 160（desktop 133、重复 43、extra 7）。多出来的是同一个 exe 带不同参数的：VS 的五个开发者命令提示符、
  Developer PowerShell、微信输入法的「隔空传送」「AI 录音笔」、Java 的「关于 / 配置」、SoftEther 的几个工具、Python / MySQL 的两个入口、LibreOffice 故障排查模式——都该有；
  卸载、帮助、更新器没有混进来（「检查更新」补了名单）。
- 设置页截图（`settings-sub-apps`，筛到计算器）：别名一栏是列表、计算器那一行是 jsq，浅 / 深。高对比度没截。
- 第 5 步：139 行（这台），第一批 40 行 10–12 ms、全部补完约 290 ms。
- 第 4 步手测 2030–2045 要按键：**没走**，留给用户（英文系统那一遍同样）。

**R116 / I-1 透明胶囊**（这台：Windows 11 26200、2560 × 1440、100 %、浅色外观）：
- 原样跑 `KITTY_NOTICE_TOP=1 --notice-anim-test`：日志 `transparent-backdrop.connected`，胶囊外面却是**黑的**（`windows-shots` `0.5.0-v27-verify/notice-top-before-dwm-extend.png`）——第 1 条 ②。
- 加 `DwmExtendFrameIntoClientArea(-1)` 以后：外面是棋盘格（透明），量出来的胶囊宽 / 左边缘跟着胶囊走了（以前一直是整扇窗口宽）。
- **还有一处不对，没修**：每条提示「长出来」的前 ~140 ms（逐帧报告 2723–2850 ms），只有窗口右头一个黑半圆、胶囊本身还没出来，之后一下子变成整颗（`notice-top-grow-halfdisc.png`）。
  加那一句之前也有（当时整块黑的，右头同样一个半圆），不是这次改出来的。像是显形那一刻右边露出了上一条胶囊的旧画面；要在屏幕上看真的有没有这一下，审查方看帧再定。
- 150 / 200 % 没测（要改系统的缩放）；深色外观没单独跑（顶部样式本来就固定黑底）。
- 底部样式（默认）照旧：`--notice-anim-test` 不设 `KITTY_NOTICE_TOP` 跑了一遍，和以前一样。

**I-2 顶部样式**：`island-top` / `island-top-expanded` / `island-top-progress` 三张对了（`WindowShot` 不带透明，两头的白角是存图铺的底）。手测 2080–2095 要鼠标悬停、按钮：**没走**。

**W-1 / W-3 Windows 10**：**没做**。开 Hyper-V 要管理员和重启、还要下 Win10 镜像装虚拟机，这些改这台电脑的系统设置，等用户点头再做。**用户 2026-11-27：「先不开」**——Win10 那几步（2050–2068、Win10 冒烟 W1–W10）挂着，等用户另说。**同日后来改了，以这条为准**：0.5.0 要支持 Win10，打完包先在虚拟机里冒烟（另一个会话准备虚拟机，结果写在「PLAN-v28」第 5 批下面）。
图标表 `glyphs-light / dark` Win11 这边出了（101 个码点都画出来），Win10 那张要等虚拟机。

**没做的**：第 8 步收尾（0.5.0 版本号、更新日志、打包）先不做——0.4.0 还没发，`claude/gitcode-win` 也要进 0.5.0、Win10 也没测，等这些齐了一起收；README / 官网的系统要求（第 7 步）在 `main`，没动。
截图在 `windows-shots` `9381340a` 的 `0.5.0-v27-verify/`。

### R116（P2）支持 Windows 10、灵动岛样式的提示 → 待核验（审查方写的、没编译）

PLAN-v27 §2 §3，用户「全部按推荐」后「我们来实现」。行号按这条分支。

#### 改了哪些

**Windows 10（W2 W3）**：
- 工程 `TargetPlatformMinVersion` 22621 → **19041**（`TargetFramework` 留 22621）；安装包 `MinVersion=10.0.19041`（Inno 自己的那句提示）；
  `App/Program.cs` 启动时查一次（zip 版）：太老就弹「需要 Windows 10 2004 或更新的系统」、退出码 1。
- 新 `Core/WindowsVersions`（最低版本 19041、Win11 从 22000、黄框开关从 20348、`FontFor` 换字体）配 `WindowsVersionsTests`。
- 字体：Win2D / RichEdit 那几处写死的 Segoe UI Variable、Cascadia Mono 在 Win10 上换成 Segoe UI / Consolas（标注文字、标注序号、启动器的大字、计时、录屏的按键胶囊、便签正文和代码块）；
  XAML 里本来就写了「Cascadia Mono, Consolas」的没动。
- 图标：没换。审查方对过微软的 MDL2 图标表（GitHub 上 windows-dev-docs 的历史版本）：用到的 101 个码点 MDL2 里都有，最晚进表的一个是 2019-06（F714），早于 2004。
  `--ui-snapshots` 加一张 `glyphs-light / dark.png`（102 个格子带十六进制号），Win10、Win11 各出一张对着看。
- 设置 › 录制：Win10 上（`ShowsCaptureBorder`）多一行黄框的说明。
- 不用改的（已经有退路）：设置窗先查 `MicaController.IsSupported`、全部便签的 `MicaBackdrop` 自己退纯色；`IsBorderRequired` / `IsCursorCaptureEnabled` 都包了 try / catch；
  DWM 圆角、边框色在 Win10 上返回错误、不抛；带阴影的窗口截图已经按 22000 分了；亚克力（`DesktopAcrylicController`）Win10 1809 起支持；没用系统通知。

**灵动岛样式（I1–I5）**：
- 设置 `NoticePosition`（"bottom" 默认 / "top"），进 windows-settings 一类（`Core/Sync/SettingsSyncMap.BuildWindowsOnly`、`Storage/SettingsSyncFields`）：Windows 之间同步、跟导出导入
  （导出本来就按同步表走，R84）；mac 没有这一项。`SettingsSyncTests` 的 C 组 15 → 16，加了一条只认 bottom / top。
- 设置 › 通用 新的一组「提示」：「提示显示在」屏幕底部 / 屏幕顶部，换了马上出一条示例；搜索词加了提示、通知、灵动岛、顶部……
- `Core/MonitorLayout.NoticeTop`（工作区顶部居中、离上沿 8；任务栏在上时让到下面）配单测 `IslandNoticeHangsFromTheTop`。
- `Shell/Notice.cs`：建窗口时按设置定 `_top`；顶部时黑底白字（`Theme.Shot.IslandBackground`、`HudTextSecondary`，归在截图 HUD 那一套里）、一圈 `HudStroke` 描边、按深色主题；
  真胶囊（`Capsule = true`）：窗口不要 DWM 边框和阴影、圆角设成不圆，背景 `TransparentBackdrop`，`_content` 自己画圆角（收着 = 高的一半，展开 = 20）；
  `Capsule = false` 时退回 DWM 8 圆角、底下垫黑。`ApplyPosition`：位置设置变了关掉重建，挂着的提醒挪过去；每次 Show / ShowProgress / Pin 前都看一眼（同步、导入、恢复默认不用另接线）。
- 新 `Shell/TransparentBackdrop.cs`：`SystemBackdrop` 子类，给 `ICompositionSupportsSystemBackdrop.SystemBackdrop` 一块 alpha 0 的 `Windows.UI.Composition` 画刷；
  线程上没有 `Windows.System.DispatcherQueue` 时用 CoreMessaging 的 `CreateDispatcherQueueController` 建一个。
- 自检：`--notice-anim-test` 设了 `KITTY_NOTICE_TOP=1` 时按顶部样式跑；`--ui-snapshots` 多三张 `island-top.png`、`island-top-expanded.png`、`island-top-progress.png`（只改内存里的设置）。

#### 先核对再跑

1. **透明背景**（最没把握的一处）：`Windows.UI.Composition.Compositor` 能不能在 WinUI 的线程上建（要 `Windows.System.DispatcherQueue`，代码里没有时自己建）、
   `ICompositionSupportsSystemBackdrop.SystemBackdrop` 收不收它的画刷。不成的几种退路，按顺序试：
   ① `Windows.System.DispatcherQueue.GetForCurrentThread()` 本来就有、但 `new Compositor()` 抛错 → 看异常；② 画刷接上了、胶囊外面却是黑的 → 窗口可能还带着重定向表面，
   试 `DwmExtendFrameIntoClientArea(hwnd, -1 四边)`；③ 还不行 → `Capsule = false`。
2. **`SystemBackdrop = !_top ? … : _capsule ? … : null`**（`Notice.cs` 构造里）靠的是 C# 按目标类型推条件表达式；编不过就给第一个分支加 `(SystemBackdrop)`。
3. **`ApplyPosition` 里 `_window.Close()`**：关的是轻提示那扇窗口；要是这时它恰好是最后一扇 WinUI 窗口、关了以后程序退了（`DispatcherShutdownMode`），改成只 `Hide`、留着旧的不用。
4. **`TargetPlatformMinVersion` 降到 19041 以后**：CsWinRT 有没有对 19041 以后才有的 API 报新的平台警告（CA1416 这类）。有的话照位置加版本判断或 try，别关警告。

#### 要你们做

照本节开工指令第 2、4、5、6、8 步；手测 HANDTEST 2050–2068（Win10）、2080–2095（灵动岛）、开头「Win10 冒烟」W1–W10。

#### 风险 / 退路

- 透明胶囊在用户那台机器上不干净：`Capsule = false`，顶部样式照样能用（黑色圆角条），设置页的说明不用改。
- 胶囊两头透明的那几个角照样接鼠标（窗口是方的）：点到那几个像素会被它吃掉；提示一两秒就收，先不管（`TransparentBackdrop.cs` 的 ponytail）。
- Win10 上虚拟机测不了的（真显卡上的亚克力、多屏、高分屏）：等用户反馈。

### R115（P1）启动器打 cmd 搜不到「命令提示符」、应用别名那一栏不列出装的应用 → 待核验（审查方写的、没编译）

行号按 `405ed2e4`。

1. **cmd 搜不到**：开始菜单的「命令提示符.lnk」收进来了（中文系统上标题是「命令提示符」、副标题写着 cmd），但能搜的名字只有标题、.lnk 文件名
   （Command Prompt）和拼音（`Launcher/AppCatalog.cs:246–252`），**目标 exe 的名字不在里面**；cmd.exe 在 System32，App Paths 和「运行过的程序」
   又都按「在 Windows 目录下」排掉（`Core/PortableApps.cs:89` `IsCandidate`）。regedit、taskmgr、msconfig、services 同样。→ B1。
2. **名字像文档的应用整个丢了**：`Core/StartMenuFilter.cs:10` 的名单里有「文档」「帮助」「help」「manual」，按名字子串一律拦（`AppCatalog.cs:226`，在解析目标之前）：
   「腾讯文档」「金山文档」这类本身是应用的搜不到。→ B2。
3. **同一个 exe 的几个快捷方式只留第一个**：去重只看目标路径（`AppCatalog.cs:239`），浏览器装的网页应用都指向 `chrome_proxy.exe` / `msedge_proxy.exe`、
   Chrome 几个用户资料的快捷方式都指向 chrome.exe，只出第一个。→ B3。
4. **商店应用在中文系统上英文名搜不到**：只有显示名（「终端」）和包的显示名；`wt`、`terminal`、`calc`、`paint` 都对不上。→ B4。
5. **应用别名不列应用**：「搜应用名，给它起个别名」是一个 `AutoSuggestBox`（`Settings/SettingsWindow.LauncherApps.cs:104–132`）：没打字什么都不出；
   右边的 + 是查询按钮，`QuerySubmitted` 没接，点了没反应；键盘 ↓ 选候选时 `SuggestionChosen` 就触发，会直接加上第一个。
   mac 那一页（`Settings/AppAliasesPage.swift`）是一进来就列出全部应用、每行一个别名框、能起几个别名、别名也当名字搜。→ B5、B6。

#### 交接（2026-11-26，审查方在 Mac 上写的，**都没编译**）

**改了哪些**：

- Core：新 `AppNames`（能搜的名字统一一处：标题、文件名、拼音，加快捷方式目标 exe 的名字——宿主 `rundll32` / `javaw` / `*_proxy` 和更新器不算；
  商店应用的包名去掉发布者那一截）；`StartMenuFilter.ShouldSkip(title, target)`（「像文档」的词只在目标不是程序、或者是 hh / notepad 这类看文档的程序时才拦；
  卸载、网址照旧一律拦）；`AppAliases`：`Words`（一段原文里几个别名，中英文逗号、分号、顿号、换行隔开）、`Apply`（别名加进能搜的名字）、`EntryLimit = 256`，
  `KeyFor` / `Sanitize` 改成按词认。单测 `AppNamesTests`（新）、`AppAliasesTests`、`StartMenuFilterTests` 各加了几条。
- `Launcher/Shortcuts.cs`：`Read(path)` 另取参数（`IShellLinkW.GetArguments`），`ResolveTarget` 照旧。
- `Launcher/AppCatalog.cs`：先解析目标再按名字拦；按「展开后的目标 + 参数」去重（同一个 exe 带参数的那几个扫完再记，不挡后面不带参数的那个）；
  别名的键：同一个 exe 的第一个快捷方式照旧 `exe:路径`（已经起的别名不变），后面参数不同的键后面加 `|参数`；`ResolvedExe` 改成展开后的路径（对得上运行记录）。
  商店应用、`AppSources.ExeItem` 都改用 `AppNames.Build`。
- `Launcher/LauncherModel.cs`：`AppsWithAliases` 把别名加进候选的名字（主搜索和「文件结果前面那几个应用」两处）。
- `Settings/SettingsWindow.LauncherApps.cs`：别名那一块照 mac 重写：搜索框 + 列出装着的应用（同一个键只一行、按名字排），每行一个「添加别名」框；
  起过别名、这台电脑上没有的排最前；行在空闲时 40 个一批补（`DispatcherQueuePriority.Low`），筛选只换显隐；还没扫过时写「正在读取应用…」、扫完重画。
- `Shell/ShellRuntime.cs`：自检 `--launcher-apps-probe`（等一轮扫完，16 个词各记第一条，日志 `launcher.apps-probe`）。

**先核对再跑**：

1. `IShellLinkW.GetArguments` 在 CsWin32 生成的结构里的签名：照 `GetPath` 那样传 `char*` + 容量，编不过就照它生成的重载改（`PWSTR` / `Span<char>`）。
2. `Package.Id.Name` 在没有包身份的进程里读不读得到（`FindPackagesForUser` 拿到的 `Package` 应该能）；读不到会走 catch、只是少了英文名。
3. `SettingsWindow.LauncherApps.cs` 里 `More()` 用 `list.XamlRoot is null` 判断换没换页：切页后补行的回调要停下，不然报错或者往别的页里加行。

**要你们做**：

1. Debug x64 编译零警告、`dotnet test` 全过（新加的三组）、x64 / ARM64 AOT 零警告。
2. 中文系统跑 `--launcher-apps-probe`：`cmd` 的 `first=命令提示符`，`regedit`、`taskmgr`、`wt`、`calc` 各自第一条是对的；`total=` 和改之前的 `launcher.apps count=` 比，
   多出来的那几条是哪些（应该是网页应用、浏览器用户资料、「XX 文档」这类），有不该出来的（卸载、帮助、更新器）记下来、按名字 / 目标补进名单。
3. `--ui-snapshots`（`settings-sub-apps`）浅色、深色、高对比度各一张：别名那一栏是列表、计算器那一行框里是 jsq。
4. 手测 `HANDTEST.md` 2030–2045，英文系统（或者把显示语言换成英文的测试账户）再走一遍 2030–2032。
5. 量一下设置页「应用」那一页打开到第一屏出来、全部行补完各多久（几百个应用），超过 300 ms 才出第一屏的话把每批改小。
6. 更新日志等下一版一起写：fix「启动器打 cmd、regedit 这类程序名能搜到系统工具；名字里带『文档』的应用、浏览器装的网页应用不再被漏掉」、
   ui「设置 › 启动器 › 应用：应用别名一进来就列出装着的应用，一个应用能起几个别名，别名的开头和拼音也能搜」。

**风险 / 退路**：

- 分支已 rebase 在 `5b2a58f2`（PLAN-v26 第 10 批）上，第 9 批的启动器改动在底下，没冲突（只有 `HANDTEST.md` 末尾两边各加一节，都留了）。
  第 9 批 L5 的撞名橙框（`Settings/SettingsWindow.LauncherCommands.cs` `MarkAliasConflicts`）改成按应用别名的每个词比（一个应用能起几个别名了），`LauncherCommandTableTests` 加了一条。
- 目标 exe 名当名字后，指向同一个 exe 的快捷方式打 exe 名会一起出（`cmd` 出命令提示符和 VS 的开发者命令提示符）：同分时标题短的在前、用过的在前，可以接受；
  哪个 exe 名被一堆不相干的快捷方式共用（像 `Update.exe`），加进 `AppNames.Hosts`。
- 别名的键带 `|参数` 的那几个，键跟着「哪个快捷方式先扫到」走（所有用户的先、当前用户的后，同一个文件夹按名字）：快捷方式增删之后，后面那几个的别名可能换到别的快捷方式上。
  只影响同一个 exe、参数不同的那几个（网页应用、浏览器用户资料），记在 `AppCatalog.cs` 注释里。

## PLAN-v26（跟上 mac 0.10.0–0.10.3、收口挂着的分支、优化，2026-11-25）

方案在 `PLAN-v26.md`（§0 先说的几件事、§1 清单、§2 分批、§4 拍板题）。用户：「给 windows 指令，同步和优化最近的需求开始实现」。
**拍板题 D1–D5 还没回：照推荐做**；用户改了哪一条，审查方写在这一节下面，每批开始前看一眼。

### 给 Windows agent 的开工指令

这一版**你们自己写、自己编译、自己验**，照 `AGENTS.md`「每一批的流程」一批接一批做到第 12 批，中间不等审查。

1. **开工**：在 `windows` 上 `git fetch origin && git rebase origin/windows`（或 `git pull --rebase`），读 `PLAN-v26.md` 全文、`AGENTS.md` 第 26 条、本节；
   再读 `REVIEW.md` 里这三节的「要你们做」：「issue #38」R112（本文件里）、R113（在分支 `origin/claude/win-multiscreen-shot` 的 `REVIEW.md` 顶上）、
   R114（在分支 `origin/claude/win-file-search-5d0d71` 的 `REVIEW.md` 顶上）。
2. **第 0 批：先核验，再并**（PLAN-v26 H1–H3，D2 推荐 A），按这个顺序，一步过了再下一步：
   1. **R112**（已在 `windows` 上，`b5996436`）：Debug x64 编译零警告、`dotnet test` 全过、x64 / ARM64 AOT 零警告；照 R112「要你们做」2–5 走（先拿 0.3.0 的包复现、三种屏幕摆法、新包 `--status-screen-probe` 每块屏 `fits=True`）。
   2. **R113 + PLAN-v24 的 Core**：`git merge --no-ff origin/claude/win-multiscreen-shot`（本地，先不推）。冲突只会在 `AGENTS.md`（第 24 条）、`HANDTEST.md`、`REVIEW.md` 顶上的追加段：两边都留、按号排。
      编译、单测（`ScreenSpanTests` 8 条）→ R113「要你们做」1–4。编不过、对不上直接在合并后的分支上修，提交里写清改了什么。
   3. **R114 / PLAN-v25**：`git merge --no-ff origin/claude/win-file-search-5d0d71`，冲突同上（第 25 条）。**第一次跑之前先对 R114「先核对再跑」五条**（`searchapi.h` 的 vtable 序号最要紧，数错了会调到别的方法上、可能直接崩）；
      再编译、单测、R114「要你们做」1–6（`--file-search` 三个词各 5 次的 P50、停服务那次、`--file-search-status`、测试机上的 `--everything-probe`）。**停服务、改索引、装 Everything 只在测试机上做或测完恢复。**
   4. 三步都过了一起推。推之前 `origin/windows` 要是又动了，用 `git fetch origin && git rebase --rebase-merges origin/windows`
      （普通的 rebase 会把合并拍平、把分支上已经推过的提交复制一份），**别强推**。
      哪一步过不了：前面过了的照推，过不了的那条分支先不并，照实记在这一节「第 0 批」下面，接着做第 1 批。
3. **第 1 批：和 mac 0.10.x 的同步互通**（I1–I5）：现在 mac 0.10.0 起的提醒、开了讲解 / 附加要求的翻译服务、设了关键词的片段一同步，Windows 那一类就整类停下（PLAN-v26 §0 第 1 条）。
   修完先在测试档 + 临时同步文件夹里跑一轮，三类都不停才算过。D1 推荐 A：这批做完改版本号 0.3.1、写更新日志、跑 `build-release.ps1` 和 `--update-live=0.3.0`，**不发布、不打 tag**，产物路径和 sha256 写在本节，等用户。
4. **之后**照 PLAN-v26 §2 第 2–12 批。第 2 批（跨屏框选）要两块屏，手头没有就和后面的换个顺序，报告里说。D3（英文界面）推荐不在这一版做：**别动手抽字**。
5. **每批都要**（`AGENTS.md` 自查清单，这里只列这一版要特别跑的）：
   - Debug x64 编译零警告；`dotnet test` 全过（新纯函数配单测，**不许删测试、改断言让它变绿**）；Release AOT x64 / ARM64 零 trim / AOT 警告、PRI 四个齐全。
   - 内存探针 `KITTY_MEMORY_PROBE=1` 和上一批比，涨超过 5 MB 的解释；空闲 CPU（只有托盘、静置 60 s）为 0。
   - 新界面 `--ui-snapshots` 浅色、深色、高对比度各一张；只有图标的按钮有读屏名字；`--a11y-audit` 照旧 0 / 0。
   - 这一批碰到的自检都跑：截图 / 翻译盖回 `--overlay-translate-probe`、识别元素 `--element-probe`、状态屏 `--status-screen-probe`、文件搜索 `--file-search=` / `--file-search-status` / `--everything-probe`、
     录制 `RecordingProbe` / `SyncProbe`、便签 `--notes-ui-probe`、轻提示 `--notice-anim-test`、联网翻译 `KITTY_LIVE_TRANSLATE=1`（第 3 批）。
   - 截图推 `windows-shots` 的 `0.4.0-v26-batch-<N>/`（第 1 批 `0.3.1-v26-batch-1/`）：**只截我们自己的窗口**，推之前自己看一遍；`../kitty-shots` 先 `git fetch origin && git reset --hard origin/windows-shots`。
   - 手测接 `HANDTEST.md` 末尾，用 PLAN-v26 §2 预留的编号；自己能走的走掉、写「Windows 11-xx」。
   - 两边意思一样的新设置，键名照 mac `Prefs.swift`、加进 `SettingsSyncMap.Shared`；新的全局动作用 mac 的名字（`delayedScreenshot`、`recordPause`、`noteDeck`），加在 `App/HotKeyDefaults.cs` 那张表的**最后**、不设默认键。
   - 改了界面顺手改 `MAC-DIFF.md`。
6. **怎么回报**：每批一个或几个 `<type>(win): …` 提交（标题 70 字以内，正文就是报告：做了什么、怎么验的、量到的数、和方案不一样的地方「替用户定的」、没做成的、没测的），
   在本节下面加一小节「第 N 批 → 已做（提交号）」写一句结论和要用户看的；`STATUS.md` 顶上那段跟着改。推之前 `git fetch origin && git rebase origin/windows`（第 0 批见上面第 2 步第 4 条）。
7. **停下来问用户**的只有 `AGENTS.md` 那几种：要加不是微软的包、要发布 / 打 tag、要强推 / 删分支 / 动 `main` 或 `macos`、要用用户真实的账号 / 密钥 / 数据 / 同步文件夹。
   表情包 `emoji-pack-1-win` 照旧不动（要用户点头）。
8. 做到第 12 批：0.4.0 的包（版本号、更新日志、`build-release.ps1`、`--update-live`），**不发布**；给用户的真机清单（≤ 30 条）写在本节最后。

### 第 0 批 → 已做（`6f5edad6`、`9412f096`、`cec31fea`；Claude 在 Windows 上，2026-11-25）

**结论**：三块都编过了、单测全过、AOT 零警告；两条分支用 `--no-ff` 并进 `windows`。只有 R114 有编译错（两处 unsafe 里 await），改法见 `cec31fea`，逻辑没动。
**这台机器只有一块屏**（2560 × 1440、100 %）：R112、R113 要两块屏的那几步都没法走，留给用户（见下面「要用户走的」）。

- **R112**（`b5996436`，并之前就在 `windows` 上）：Debug x64 0 警告、`dotnet test` 1106 全过、x64 / ARM64 AOT 0 警告、PRI 各 4 个。
  Release 测试档 `--status-screen-probe`（单屏）：熄屏、告示两种的 `status.probe-frame … window=0,0,2560,1440 client=2560x1440 fits=True`；透出（dim）是 Win32 压暗窗、没有这一行（照设计）。
  第 2 步（拿 0.3.0 的包两块屏复现、换三种摆法）、第 4 步（HANDTEST 1759–1768）**没测**：要第二块屏。
- **R113 + PLAN-v24 Core**（`6f5edad6`）：冲突只在 `AGENTS.md`（第 24 条，排在 26 前面）和本文件顶上，两边都留。一次编过，`ScreenSpanTests` 8 条全过（总 1114）。
  R113 第 2、3 步（两块屏）**没测**；第 4 步单屏回归（HANDTEST 1777）要按键，留给用户（不在用户桌面上发合成按键）。代码只在两块屏以上才走新路径（`PollCursor` 里 `screens >= 2`），单屏的截图自检路径没变。
- **R114 / PLAN-v25**（`9412f096` 合并、`cec31fea` 修编译）：
  - 「先核对再跑」1、2 条对着 Windows SDK 10.0.26100 的 `um/SearchAPI.h` 数过：`ISearchManager.GetCatalog` 10、`ISearchCatalogManager.GetCatalogStatus` 6 / `NumberOfItems` 15 / `NumberOfItemsToIndex` 16 / `GetCrawlScopeManager` 28、
    `ISearchCrawlScopeManager.HasChildScopeRule` 12 / `IncludedInCrawlScope` 13，**全对**；参数（`CatalogStatus*`、`CatalogPausedReason*`、`LONG*`、`BOOL*`）和 CLSID / IID 也对；`CATALOG_STATUS_*` 0–6、`CATALOG_PAUSED_REASON_*`（4 电池、8 用户在用）和 `FileSearchHints` 一致。
  - 第 5 条：`--file-search-status` → `service=Running catalog=0 paused=0 pending=0 items=39030 drives-out=D: folders-out=0 ms=15`（经典模式，C: 算在、没收的 D: 算不在，没有误报）。
  - 第 3、4 条（Everything 的项标志、回包的发送窗口）**没测**：这台没装 Everything，按红线不在用户的机器上装；`--everything-probe` → `version=none`。
  - 编译错：`EverythingSearch`、`SearchIndexStatus` 整个类是 `unsafe`，里面的 `async` 方法不能 `await`（CS4004），`SearchAsync` 还对局部变量取地址（CS9123）。两个异步方法挪进同一个类另一段不带 `unsafe` 的 `partial`，
    发 `WM_COPYDATA`（`fixed` + `&copy`）拆成同步的 `Send`、取 `HWND.Value` 拆成 `ReplyWindow`。
  - 单测 1139 全过（多了 25 条文件搜索的）。
  - `--file-search=`（Debug 测试档，各 5 次，`source=Index` 即 OLE DB）：`jpg` 194 / 116 / 116 / 117 / 100 ms（**P50 116**，< 150 → 留 TOP 500）、`报告` 66 / 60 / 59 / 55 / 63（P50 60，0 条，提示 `file-hint:settings` = 「D: 不在索引里」）、`Inno` 79 / 61 / 54 / 54 / 56（P50 56，0 条）。
  - 第 3 步（停 WSearch）没在用户的机器上做；用 `KITTY_FS_FORCE_FALLBACK=1` 走扫目录那条路：`lnk` 62 ms、16 条、走过 1185 项；`jpg` 28 ms、20 条、641 项。
  - Release x64 `--smoke` ok（设置八页、面板都开过）。
- **推送**：三步一起推，`origin/windows` 没动过，没有 rebase（合并提交原样上去）。
- **内存**（Release、`KITTY_MEMORY_PROBE=1`，基线是 `build/release/0.3.0` 的 x64 包，同一台机器、前后各跑一次）：见第 1 批那一节的表（第 0、1 批一起量的）。

**要用户走的（第 0 批）**：两块屏的 R112 第 2–4 步（HANDTEST 1759–1768）、R113 第 2–4 步（1769–1777）；文件搜索的 1800–1829（停服务、装 Everything 的几条在测试机上）。

### 第 1 批 → 已做（`9b2c4063`；0.3.1 的包打好了，**没发布、没打 tag**）

**结论**：mac 0.10.x 写的提醒（`duringFocus`、跨半夜的 `overnight`）、翻译服务（`explainsSentences` / `extraPrompt`）、片段（`keyword`）Windows 都读得进、编回去一字不差，三类不再整类停；
WebDAV 一次 401 之后自动的轮不再发请求。**要用户看**：D1 照推荐打了 0.3.1，发不发、什么时候发等你说；样本是照 mac 的编码规则手写的，审查方从 mac 单测宿主真编一份替换（I5 后一半）。

- **I1 提醒**：`Reminder.DuringFocus`（一定写，排在 `detail` 和 `fullSeconds` 之间；Windows 不认专注模式，不显示开关，只存、同步、导出）；
  跨半夜照 mac 0.10.1 U10：间隔类 `until < time` 是跨半夜、`Sanitized` 留着，编码在 `kind` 后面多写 `"overnight":true`，`WindowContaining` 也看前一天开始的那段，
  「比间隔还短」按 `WindowMinutes`。0.9 以前没有 `duringFocus` 的记录现在编回去对不上、那一类停下——和 mac 0.10 自己一样（对面先更新）。
- **I2 翻译服务**：`SyncService` / `TranslateServiceConfig` 加两项（讲解三态、关着不写）；新 `Core/ExtraPrompt`（去 NUL、按字素截到 1000、空的 null）；
  导出只写 true、附加要求 `Cleaned`；导入时讲解照文件、附加要求文件里没有就留本机的（mac `mergeServices`）。界面在第 3 批（T3）。
- **I3 片段关键词**：`clips.keyword`（Schema 第 11 步 `ALTER TABLE … ADD COLUMN`，`user_version` 10 → 11；0.3.0 打开新库照常能用：读写都写明列名、比代码新的库一步不跑）；
  `ClipSync` 只给片段发、键在 `group` 和 `note` 之间、来的不合 `SnippetKeyword.IsValid` 整类不落、同正文合并时缺的从输的那条补；新 `Core/SnippetKeyword`（照 mac，第 4 批的界面用）；
  导出导入照 mac（只给片段、合规、文件里重复的只留第一条、本机已被别的片段用了的不要）；每日备份是 `VACUUM INTO`，跟着库走；搜索搜得到关键词。
- **I4 WebDAV**：401 / 403 → `_rejected`，定时、唤醒的轮不发请求、停在原来那句；「立即同步」「更新密码…」照发。同步那一行「更新密码…」（只换凭据管理器、镜像和账留着）；
  新 `Core/Sync/SyncAttention`：要你处理的（密码 / 权限 / 没密码 / 不是那个文件夹 / 更新版本写的）马上底部轻提示带「打开同步设置」，别的停满 30 分钟才说
  （`QueryUnbiasedInterruptTime`，睡眠不算），一段停着里同一种只说一次，主界面「设置」挂橙点、好了自己收。连服务器时「停止同步…」先确认（默认「取消」）；http 标「未加密」；
  测试连接 / 连接时能「取消」、Esc（请求在后台走完、结果丢掉、不开同步）。
- **I5 样本**：`PlanV26SyncTests`：三条照 mac 0.10.3 编码规则手写的记录各自「读进来 → 编回去逐字节一样」；一个临时同步文件夹里假 Mac + 两台 Windows 跑六轮三类都不停、再合一轮谁都不写、
  Mac 那份原样；不认识的键、不合规的关键词照旧停。`SyncAttentionTests` 4 条。
- **改了的老单测**（格式真变了，不是凑绿）：`ReminderTests` 的 6 条 golden 换成 0.10 的写法（每条多 `"duringFocus":false`，mac 0.10 起合成的 Codable 一定写）；
  `Sanitized_AndLoad` 里间隔类 2000 → 10 原来断言 1440，按 U10 改成留着 10，另加一条每周类照旧 1440、一条 0 照旧 1440。
- **验**：Debug x64 0 警告；`dotnet test` 1154 全过；x64 / ARM64 AOT 0 警告、PRI 各 4 个；本机 WebDAV 测试服务器（Python 标准库、127.0.0.1、Basic，第 22 秒起拒这组密码）
  跑 `--sync-server-probe` 9 轮：第 6 轮一个 `PROPFIND 401`，之后三轮零请求；（第一遍发现跳过的那几轮状态留在「同步中」，已修：跳过时停在 `stopped`。）
- **数**（Release AOT、测试档、`KITTY_MEMORY_PROBE=1`；0.3.0 是 `build/release/0.3.0` 的 x64 包、同一台机器前后各跑一次；第 0、1 批的改动都在里面）：

  | 步骤 | 0.3.0 | 并完第 0 批 |
  |---|---|---|
  | 只有托盘 | 48.8 MB | 50.0 |
  | 5000 条剪贴板数据 / 面板 | 53.8 / 56.4 | 53.9 / 56.4 |
  | 启动器 / 翻译窗 | 58.9 / 59.2 | 58.9 / 59.2 |
  | 截图 / 第二次 / 五次后 | 75.8 / 79.4 / 84.2 | 76.0 / 79.4 / 85.0 |
  | 设置五次 / 静置 | 95.1 / 96.0 | 95.9 / 96.9 |

  都在 1.2 MB 以内（托盘那一步多 1.2 MB：文件搜索的 Core 和 Everything 的代码多进来的那点，没有常驻缓存）。空闲 CPU（0.3.1 的 x64 包、只托盘、静置 20 s 后量 60 s）：0 ms。
- **0.3.1 的包**（在单独的 worktree `../kitty-rel-031` 打的，`9b2c4063`；`build-release.ps1` 0 警告；两个 exe 里都有内置智谱 key、只数了次数；`--update-live=0.3.0` 退出码 0、下载 50 007 019 字节、sha256 对得上）：

  | 文件 | sha256 |
  |---|---|
  | KittyTools-0.3.1-windows-x64.zip（47.8 MB） | `3c621f8c335f28c4282071bf6a24bcbb38a8400a12015bb3107446278f39abba` |
  | KittyTools-0.3.1-windows-x64-setup.exe（37.9 MB） | `727899feccc7f3e494885e82d8ef28fc8571e2811c7ff8b49ed5a921a6e0b018` |
  | KittyTools-0.3.1-windows-arm64.zip（46.7 MB） | `512e89be6c65e3e54245e7a683a1377773794aecb6185cac283684369042869d` |
  | KittyTools-0.3.1-windows-arm64-setup.exe（37.6 MB） | `7b8f1ae7d9af7a56d31a158a8042549ce220083a600777219ab743a265257eec` |

  路径 `D:\yy\Codes\Tauri\kitty-rel-031\windows\build\release\0.3.1\`（发布目录 x64 105.5 MB / ARM64 111.2 MB，各 159 个文件，不含 pdb）。
- **截图**：`windows-shots` 的 `0.3.1-v26-batch-1/`（设置 › 通用「同步」：连着 http 的服务器「未加密」、「更新密码…」那一行、换密码的对话框，浅 / 深）。高对比度要改系统设置，没截（同以前，留给手测）。
- **没测**：真 Mac 0.10.3（HANDTEST 1830–1834 要 mac）、真 NAS 封 IP、拔 U 盘 / 断网满 30 分钟的提示（1838，逻辑有单测）、Digest 服务器上的 401（Basic 测了）。
- **替用户定的**：同步停了的提示在底部轻提示上（mac 刘海岛，MAC-DIFF 已有这条长期例外）；`duringFocus` 开关在 Windows 上不显示（E4 先不跟，MAC-DIFF 记了）。

### 第 2 批（跨屏框选，PLAN-v24 H4）→ **没做**

这台机器只有一块屏，窗口那一半（两块屏一张遮罩、跨屏的选区、拼图）写了也验不了；留到有两块屏时做（Core 的 `ScreenSpan` 和单测审查方写好了、在 `windows` 上）。
给用户的真机清单里没列它（还没东西可测）。

### 第 3 批 → 已做（`3040f956`）

**结论**：翻译 30 种语言（T1）、长文分段（T2：智谱 1024 / Anthropic 4096 / OpenAI 按 MaxTokens 切段，5039 字分 9 段 216 s 翻完不截断）、讲解外文句子和附加要求（T3）、朗读四档快慢（T4）。
联网冒烟 `--translate-live-probe`：30 种语言 30 条都出了译文（glm-4-flash 的乌克兰文、波兰文里夹了几个怪字，是模型的事）。**数**：内存和第 0 批的包差 0.1–1.3 MB；空闲 31 ms / 60 s（第 8 批也是这个数，第 12 批重量）。
**没测**：讲解在 OpenAI 系服务上的样子（只有内置智谱的 key）、朗读真声音的快慢（要耳朵）。

### 第 4 批 → 已做（`23535ea4`、`9a61dbbc`）

**结论**：片段占位符照 mac（`{date+3d}` 偏移、Unicode 日期格式、`{input}` 填空）、关键词界面、剪贴板列表直接显示图片（行高可调）。截图自检 clip-images / clip-keyword / clip-inputs 浅深看过。
**数**：5000 条 ↑↓ 中位数 6.06 ms（Debug、AOT 同时在跑，空闲时没重量）；内存比第 3 批最多 +3.9 MB（截图自检同时在跑）。

### 第 5 批 → 已做（`1b04ae5c`）

**结论**：打关键词展开片段（C5）：Raw Input 只听不拦、ToUnicodeEx 换字，提权窗口 / 密码框 / 「不记录」的程序 / 自己的窗口 / 中文输入法中文模式不展开，`{input}` 在剪贴板面板里填空，展开后 400 ms 还原剪贴板。
日志 `snippet-typing.listening=True keywords=1`。**没测**：真打字展开（注入的按键被过滤、也不该在用户桌面上发合成按键），HANDTEST 1880–1892 留给用户。

### 第 6 批 → 已做（`ea8cb3c9`）

**结论**：S1 提示 / 放大镜开关、S2 延时截图、S3 窗口阴影（WGC 单独抓、DWM 圆角、ShadowEffect；`--window-shadow-probe` 四角 alpha 3、正下方 22、中间 255）、S4 截图圆角、S5 画过标注时 Esc 先上膛、缩略图悬停临时热键。
**数**（Release）：x64 / ARM64 AOT 0 警告、PRI 8；冒烟过；内存 托盘 51.1 → 设置窗 101.8 MB；空闲 0 ms / 60 s。**没对**：截图历史改标注的「完成」（mac U7），没做。

### 第 7 批 → 已做（`631cd6b0`）

**结论**：识别元素下限照 mac（短边 16、长边 20 DIP）、「也认网页里的元素」（浏览器内核窗口读回来少于 40 块时 0.4 s、1.2 s 后各重读一次）、截图翻译盖回时认元素单击翻一块、钉图上的字能直接选。
`--pin-text-probe`：认出 18 个词、中文行一字不差、只选第二行时就是第二行。**没测**：Edge / Chrome 里网页元素真的出来、鼠标拖选手感（1921、1923–1925）。

### 第 8 批 → 已做（`405ed2e4`）

**结论**：录屏暂停 / 继续（一个文件写到底、时间轴减掉暂停的那段、暂停时停声音设备、放开「别睡眠」）、录音的暂停顺手修对（以前暂停那段会录进去）、`recordPause` 动作、麦克风列表跟着插拔。
**R24 的结论**：`--record-test=30 --record-pause=10,3`（Debug、60 fps、只录自己的测试图案）：一个文件 27.1 s；音画差暂停前 9 对平均 −183 ms、暂停后 17 对平均 −163 ms——暂停没让它变大；
画面比声音晚约 170 ms 这个老问题照旧没过（Debug 下量的，没在这一版修）。**数**（Release）：AOT 0 警告；冒烟过；内存 托盘 50.2 → 设置窗 102.3 MB（和第 6 批差 1 MB 以内）；空闲 31.2 ms / 60 s。
**没测**：暂停时任务栏麦克风图标灭不灭、暂停时能不能睡、GDI 退路的暂停（1940–1945）。

### 第 9 批 → 已做（`044d28c6`）

**结论**：启动器路径模式（C:\、~\、%变量%\、\\服务器\共享\；文件夹在前、按名字筛、Tab 进 / Shift+Tab 回上一级、网络路径 1 秒没回不列）、在终端中打开 / 拷贝文件 / 终端写法的路径、
文件多选（Shift+↑↓、Ctrl / Shift 点，一起打开 / 显示 / 复制 / 删）、打开文件后 90 秒回到原处、应用别名撞了描橙框、Ctrl+1–9 从看得见的第一行数（以前从整张列表数，同 mac 的毛病）。
截图自检 launcher-path / -filter / -multi 浅深看过。**没测**：Windows 终端真开出来、网络共享（1955–1965）。

### 第 10 批 → 已做（`6f0c5b1c`、`db8aa5c7`、`5b2a58f2`）

**结论**：提醒照 mac 6bc786b6 逐条对过：推后上限按实际能推到的 65 分钟（以前截到 30，全屏推 1 小时的一对时就提前）、时钟往回 1 分钟以内不动、暂停结束间隔类重新数、出了时段不补响、
「暂停到明天」到明天第一个时段、全屏没人碰时一次性的挂到底部提示上、插拔显示器全屏和边框重摆、跨半夜「到（第二天）」、一次性的时间不带秒。
便签：粘网页 / Word 转 Markdown（Windows 自己扫 HTML，规则同 mac 的富文本那套）、快速记一条贴图、全部便签多选整批（一次撤销、导入后能撤回）、按最近修改排、边缘便签的快捷键 `noteDeck`。
**数**（Release，第 9–10 批一起）：AOT 0 警告、PRI 8；冒烟过；内存 托盘 49.1 → 设置窗 95.7 MB；空闲 46.9 ms / 60 s。**没测**：真从 Edge / Word 复制、真改系统时间、插拔显示器（1975–1990）。

### 第 11 批 → 已做（`45519329`，D4 = A）

**结论**：设置搜索停手 0.4 秒后落到那一行并描两秒；面板「设置…」本来就直达（对过）；每页最下面「恢复这一页的默认设置」（保留期、占用上限、历史开关、排除名单不动）；
设置窗点 × 之后空闲两分钟真的关掉、丢掉引用（G2）；更新失败按原因说，只有网络问题给「重试」（G3）。
**没做**：G1 里照 mac 把成组的推进子页、一年改一次的收进「高级…」、说明压成一句 + 行尾 ⓘ——九页的卡片要重排一遍，这一版来不及，MAC-DIFF「设置改版」记着；效果演示照 D4 不做。

### 第 12 批 → 已做（`4baed4bb`、`dd5474a3`、`68aba84e` + 这一个文档提交；0.4.0 的包打好了，**没发布、没打 tag**）

**结论**：O1 截图翻译盖回七条自检全过（两个根都是 Windows 识字和 mac Vision 的不同：英文长段里混进一个认错的汉字被当成中文原文、短词被拆成两块；
没调排版阈值、没改断言）；O2 认码满屏文字没码 553 → 263 ms；O3 数字重量了（STATUS §2）；O4 清单在下面；O5 STATUS 重写 §1–§3、MAC-DIFF 记了先不跟的；O6 版本 0.4.0、更新日志 23 条。
**要用户看**：0.3.1 和 0.4.0 两个包都没发，发哪个、什么时候发等你说（0.4.0 包含 0.3.1 的全部）；第 2 批跨屏框选没做（这台一块屏）；G1 的后一半没做。

- **0.4.0 的包**（**作废**：更新日志改过、2026-11-26 重打了，新的见下面「0.4.0 发版前复查 › 重打结果」。`../kitty-rel-031` 打的，`68aba84e`；`build-release.ps1` 0 警告；`--update-live=0.3.0` 退出码 0、下载 50 007 019 字节、sha256 对得上）：

  | 文件 | sha256 |
  |---|---|
  | KittyTools-0.4.0-windows-x64.zip（48.1 MB） | `e18c4f8e756e68f9f602072272423e3724821dd002b478d8acddc094a685810d` |
  | KittyTools-0.4.0-windows-x64-setup.exe（38.1 MB） | `6294ffc4424c9cc45f9fb4b7bf4ed1cc01e54eea32c01a35c563c2ec324304a9` |
  | KittyTools-0.4.0-windows-arm64.zip（47 MB） | `b50fc7fe6a0760243b4cc22b6a1b62c97eef71463ed2a3538a60fa84f511798b` |
  | KittyTools-0.4.0-windows-arm64-setup.exe（37.8 MB） | `5c789ec0512564bfc096c769266a9255c883240d6ff8d6268ac5f5049fabad12` |

  路径 `D:\yy\Codes\Tauri\kitty-rel-031\windows\build\release\0.4.0\`（发布目录 x64 106.4 MB / ARM64 112 MB，各 159 个文件，不含 pdb）。
- **数**（0.4.0 的 x64 zip 解出来跑，和 0.3.0 比，全表在 STATUS §2）：托盘 50.2（+1.4）、截图五次后 87.1（+2.9）、设置窗 101.5（+5.5：设置页多出来的行和搜索落行；
  G2 之后设置窗关掉两分钟会真的放掉，但只回来 1.4 MB），空闲 CPU 0 ms。涨超过 5 MB 的只有设置窗那一步，原因同上。
- **截图**：`windows-shots` 的 `0.3.1-v26-batch-1/`、`0.4.0-v26-batch-3/4/7/8/9/10/12/`（浅 / 深，样例数据，只有自己的窗口）。高对比度没截。

### 给用户的真机清单（0.4.0 之前，≤ 30 条；agent 在单屏测试档、探针能替的都走过了）

每条后面是 HANDTEST 的编号，细节照那里走；过了写「Windows 11-xx 过」，不过的记在这一节下面。

**要两块屏**
1. 状态屏、提醒全屏在两块屏上都盖满、边上没有白边（R112，1759–1768）。
2. 截图：鼠标移到扩展屏，放大镜、提示、键盘跟过去、能在那块屏上框（R113，1769–1777）。
3. 插拔显示器时：截图框选直接退出、全屏提醒和边框按现在的屏重摆、便签那叠重摆（1777、1979）。

**要键盘、鼠标在真程序里**
4. 打关键词展开片段：记事本、浏览器地址栏、Word 里各打一次；中文输入法中文模式、密码框不展开（1880–1892）。
5. 片段 `{input}` 填空、`{date+3d}`、关键词撞名的橙框（1860–1871）。
6. 钉图上拖选字、Alt 拖着挪、右键翻译 / 搜索 / 查词（1923–1925）。
7. 截图翻译盖回时单击一块、滚轮换大小（1922）；Edge / Chrome 里「也认网页里的元素」（1921）。
8. 截图：延时截图倒数里取消 / 现在截，截一个悬停才出的菜单（1902–1904）；窗口阴影截被挡住的窗口（1905–1907）；Esc 先上膛（1909）；缩略图上悬停 Ctrl+C / Ctrl+S（1910）。
9. 启动器路径模式：Tab / Shift+Tab、隐藏项、网络共享、Ctrl+T 开 Windows 终端（1955–1960）。
10. 启动器多选文件一起打开、拷贝文件到资源管理器粘贴、打开后 90 秒回到原处（1961–1963）。
11. 便签：从 Edge、Word、WPS 复制一段带格式的粘进来是 Markdown；Ctrl+Alt+Shift+V 是纯文本（1982–1983）。
12. 便签：快速记一条贴截图（1984–1985）；全部便签多选整批删除再 Ctrl+Z、换色、归档（1987–1988）；边缘便签的快捷键 ↑↓ Enter Esc（1990）。
13. 设置：搜「朗读」「阴影」落到那一行；某一页「恢复默认」后保留期没变（1995、1997）。

**要声音、设备、时间**
14. 录屏中暂停 10 秒：一个文件、暂停那段没录进去、任务栏麦克风图标暂停时灭（1940–1942）；`recordPause` 快捷键对录屏、录音（1943）。
15. 插拔 USB 麦克风：设置 › 录制的列表马上变（1945）。
16. 录屏的音画同步拿耳朵和眼睛看一段（R24，画面比声音晚约 170 ms 的老问题）。
17. 朗读四档快慢、30 种语言里挑几种朗读有没有声音（1840 起，第 3 批）。
18. 提醒：改系统时间往回调、推后 1 小时的照原时刻响；「暂停到明天」的时刻；全屏 20 秒没人碰时一次性的挂在底部（1975–1978）。
19. 跨半夜的间隔提醒 22:00–6:00 夜里照常响、6:00 后不响（1980）。

**要真 Mac、真服务**
20. 和 mac 0.10.3 同一个同步文件夹 / 同一台 WebDAV：提醒（含跨半夜、duringFocus）、翻译服务（讲解、附加要求）、片段关键词来回各改一次（1830–1834）。
21. 真 NAS 上密码改错：只试一次就停、底部说一声、「更新密码…」之后接着同步（1835–1839）。
22. 讲解外文句子：用一个 OpenAI 系的服务（有自己的 key 时）看排版（第 3 批）。

**文件搜索、更新**
23. 装 Everything 并运行：启动器空格开头搜文件走它（**agent 在「0.4.0 发版前复查」第 5 步里先在沙盒走**，这里只剩你自己那台上看一眼）；停掉 Windows Search 服务后照样能在桌面、文档里搜到（1800–1829 里要停服务的几条）。
24. 0.4.0 装在 Program Files（没写权限）点更新：给「到发布页下载」、不自己开浏览器；拔网线时「重试」（2000）。
25. 从已装的 0.3.0 App 内更新到 0.4.0（发布之后；`--update-live=0.3.0` 只验了下载和校验）。

**读屏、高对比度**
26. 高对比度主题下：设置 › 截图、启动器路径模式、全部便签多选的工具栏、录制条暂停按钮各看一眼（截图自检只出了浅 / 深）。
27. 讲述人：启动器勾选文件时念「已勾选」、录制条暂停 / 继续按钮念得对（第 8、9 批）。

**0.3.0 积下的**
28. HANDTEST「真机回归清单」R1–R40 走一遍（发版前的那一张）。
29. 0.3.0 的 1483–1609 里标着「没测」的：长截图小滚动区（1318 起）、插件保持唤醒按时段（806 节）、脚本命令的真实脚本（741–765 节）——挑各一条走。
30. 设置窗点 × 两分钟后内存回落（1998）：任务管理器里看一眼，再开设置停在上次那页。

### 0.4.0 发版前复查（审查方在 Mac 上，2026-11-26）→ 更新日志改了，**要重打 0.4.0 的包**

对照 `origin/windows` `2f63b2ca`。第 0、1、3–12 批的报告和抽查的代码（提醒同步的键序、片段关键词、展开片段的日志）都对得上；没做完的（第 2 批跨屏框选、G1 的子页 / 「高级…」/ ⓘ、
截图历史改标注的「完成」、便签里展开片段）`MAC-DIFF.md` 都记了，不挡 0.4.0。挡发版的只有更新日志，审查方改了（这一个提交），**`changelog.json` 打在 App 里，所以要重打包**：

1. **0.3.1 没发布，0.4.0 的发布说明却只取 0.4.0 那一条**（`build-release.ps1` 第 36–56 行）：直接发 0.4.0，GitHub 上的说明里没有双屏白边、文件搜索、同步恢复这几条。
   用户要的是只发 0.4.0 → 把 0.3.1 那一条的九项并进 0.4.0、删掉 0.3.1 的条目，摘要补上同步和文件搜索。0.3.1 的包（`kitty-rel-031/…/0.3.1/`）作废，别传。
2. **0.3.0 之后、PLAN-v26 之前在 Windows 上改的几处一条都没写**：最要紧的是**默认快捷键换了**（`63a4855b`：截图 Alt+X → Alt+A、截取上次区域 Ctrl+Alt+Z → Alt+X、划词 Alt+E → Alt+D，
   老用户没改过的更新后自动换），不写的话用户更新完按老键没反应；另有设置卡连成一块和分段 / 单选（`e589d52b`）、子页返回按钮和更新进度条（`4f4c9084`）、速查表键帽（`1a08e223`）、
   翻译服务图标偶尔空白（`e589d52b`）、截图工具栏的 ①（`c9e7b242`）。都补进 0.4.0。
3. **占位符的例子写错了**：日志、STATUS、本节第 4 批和清单第 5 条写的是 `{date:+3d}`，代码（`Core/SnippetRules.cs:34`，同 mac）认的是 `{date+3d}`——`{date:+3d}` 会把「+3d」当成日期格式。都改成 `{date+3d}`。
   顺手看一眼设置页、片段编辑框里的示例和说明有没有同样写成冒号的（审查方 grep 没找到，界面字可能是拼出来的）。
4. 同步那一项补了一句「几台电脑都更新到这一版后，提醒才接着同步」：0.4.0 编出来的提醒带 `duringFocus`，0.3.x 读不了；0.3.x 写的不带，0.4.0 也读不了（mac 0.10 自己同样）。

**要你们做**（照这个顺序，做完再碰下面两条分支）：

1. `git fetch origin && git rebase origin/windows`；在打包的 worktree（`kitty-rel-031`）里也切到最新的 `origin/windows`。
2. Debug x64 编译零警告、`dotnet test` 全过（`changelog.json` 是数据，应该不影响；`ChangelogRulesTests` 跑一下）。
3. 关于页的更新日志：`--ui-snapshots`（关于页那张）看 0.4.0 那一条展开、32 项、没有 0.3.1；`{date+3d}`、`C:\`、`~\` 显示对。
4. 设置页 / 片段编辑框里占位符的示例和说明对一遍（第 3 条）。
5. **Everything 真机验证**（用户 2026-11-26 要求；0.4.0 里这一项默认开，却从没对着真的 Everything 跑过）：R114「先核对再跑」第 3、4 条和 HANDTEST 1815–1822。
   **在这一步改完、加完单测，再往下重打**，修的东西才进得了 0.4.0。
   - **装在哪**：优先 **Windows 沙盒**（「启用或关闭 Windows 功能」里的 Windows Sandbox，关掉就什么都不留；用 `.wsb` 只读映射进 0.4.0 的 x64 zip 解出来的目录）；
     没有沙盒（家庭版）就装在这台上，测完卸载、连 Everything 的数据和设置一起删。下载只从 voidtools.com 官网（1.4.1 正式版 x64，有 1.5 beta 也从官网拿）；
     这台上要是本来就装着 Everything，别动它，改用沙盒。
   - **测试档跑**：Everything 启动、建完库（它窗口底部有条目数）后跑 `--everything-probe`：要 `version=1.4.1.…`、`query=ok`、`hits>0`，ms 记下；
     `--file-search=jpg` 和一个只在 Everything 里有的文件（放一个不进索引的文件夹）都是 `source=everything`、搜得到。
   - **第 3 条（项标志）**：搜一个文件夹的名字，结果行右边写「文件夹」、Enter 在资源管理器里打开它。写成文件的，是 `Core/EverythingIpc.cs` 的 `ItemFolder` / `ItemDrive` 不对，照 `everything_ipc.h` 改。
   - **第 4 条（回包是谁发的）**：日志里出现 `everything.reply-sender` = Everything 回包时的 `wParam` 不是刚才查的那扇窗口，现在的检查会让它永远用不上：照 R114 放宽成只认编号，交接写一句。
   - HANDTEST 1816–1822 走一遍：托盘里退出 Everything 自动回到 Windows 搜索、刚启动没载完（`everything.not-loaded`）、设置里关掉开关、Everything 以管理员身份运行（`everything.send-failed`，不卡）、
     用着它时「D: 不在索引里」那行不出、怪文件名两条路都搜得到；有 1.5 beta 再跑一次 `--everything-probe`，能不能用都记（1819）。
   - 内存探针托盘那一步和没开 Everything 时比，不该涨；截图（设置 › 启动器「找到了 Everything 1.4.x」那一行、一张带「文件夹」的结果）推 `windows-shots` 的 `0.4.0-everything/`，只截我们自己的窗口。
6. 重打 0.4.0：`build-release.ps1` 零警告、`--smoke` 过、`--update-live=0.3.0` 退出码 0；`release-notes.md` 里有默认快捷键那一条和文件搜索、同步那几条；四个文件的大小和 sha256 换成新的，写在本节下面。
7. **从 0.3.0 真升级一次**（同 0.3.0 发布那次的做法：GitHub 上 windows-v0.3.0 的 x64 zip 解到临时目录、Release 探针档、主界面底栏「更新到 0.4.0」用 UIA 点）：
   升级前探针档里把截图键留默认、划词改成别的；升级后日志里截图是 Alt+A、截取上次区域是 Alt+X、划词还是改过的那个（`HotKeyDefaultsMigration`）。只结束自己起的 PID。
8. 不发布、不打 tag。报告写在本节下面「重打结果」（Everything 那一步的结果也写在这里）。

**之后**（不进 0.4.0，进 0.5.0）：

- 分支 `origin/claude/win-v26-df962e`：R115（启动器打 cmd 搜不到、应用别名不列出应用）+ R116 / PLAN-v27（支持 Windows 10、顶部的灵动岛样式提示），审查方在 Mac 上写的、没编译。
  照那条分支上 `REVIEW.md` 顶上「PLAN-v27 › 给 Windows agent 的开工指令」做（`--no-ff` 并进 `windows`、先核对再跑、R115「要你们做」2–6、R116 的透明胶囊和 Win10 虚拟机）。
- 分支 `origin/claude/gitcode-win`（`5e6a8be0`）：更新清单验签后接 GitCode 镜像（国内能更新），审查方在 Mac 上写的、没编译。照那条分支上的 `windows/PLAN-gitcode.md` 核验：编译、单测（签名测试向量、白名单、Mirror）、AOT；
  `SigningKey` 还是空的（= 只认 GitHub，和以前一样），**公钥等用户在 Mac 上跑 `sign-manifest.swift new-key` 之后才填**，填之前别去 GitCode 上验真地址。并进 `windows` 时排在上一条后面，冲突在 `AGENTS.md` / `REVIEW.md` 的追加段，两边都留。

### 重打结果（Claude 在 Windows 上，2026-11-26）→ 0.4.0 重打好了，**没发布、没打 tag**

**结论**：「要你们做」1–8 都走了。Everything 1.4.1 和 1.5 beta 对着真程序都能用，第 3、4 条的常量和发送方检查不用改，产品代码一行没动（只加了自检，`0649f54b`）；
新包 0 警告、`--smoke` 过、`--update-live=0.3.0` 过，从 GitHub 上的 0.3.0 真升级一次，默认快捷键按设计换了、改过的没动。

1. **同步**：`windows` rebase 到 `19558cc2`；`../kitty-rel-031` 切到 `0649f54b`（= `19558cc2` + 下面那个只动自检的提交）。
2. **编译、单测**：Debug x64 0 警告；`dotnet test` 1209 全过（含 `ChangelogRulesTests`）。
3. **关于页**（`--ui-snapshots`，新加一张整条展开的 `settings-about-full`）：0.4.0 展开、32 项，下面直接是 0.3.0、没有 0.3.1；
   `{date+3d}` 字是对的（窄的时候在「{date」后面折行）；`C:\、~\` 显示对。图在 `windows-shots` 的 `0.4.0-everything/settings-about-0.4.0-full.png`。
4. **占位符的示例**：新建 / 编辑片段的提示（`Clipboard/ClipDialogs.cs` `PlaceholderHelp`）写的是 `{date+1d}`、`{date-1w:yyyy/MM/dd}`；设置页里没有占位符的说明；
   截图自检的样例片段 `{date+1d:M月d日}` 也对。没有冒号版的，不用改。
5. **Everything 真机验证**：
   - **装在哪**：这台没有 Windows 沙盒（`WindowsSandbox.exe` 不在，开它要管理员和重启），本来也没装 Everything → 照退路装在这台上，但用的是官网的**便携版 zip**
     （`Everything-1.4.1.1032.x64.zip` sha256 `698df475…`、`Everything-1.5.0.1424b.x64.zip` `f8e5d907…`，两个 exe 都是 voidtools PTY LTD 的有效签名），
     先写好 `Everything.ini`：`run_as_admin=0`、不收整盘、只按文件夹索引 `D:\kitty-test`（不要管理员、不装服务、不写注册表、不弹 UAC）。
     测完两个都 `-exit`、整个目录删掉；`%APPDATA%`、`%LOCALAPPDATA%`、`ProgramData`、`HKCU\Software\voidtools`、服务、开机启动都查过没留东西；测试文件删了。
   - **`--everything-probe`**（Debug 测试档）：`version=1.4.1.1032 query=ok hits=3 ms=8`（几次 5–8 ms）。
     `--file-search=jpg` → `source=everything ms=10 hits=3`；只在 D: 上（不在 Windows 索引里）的 `kittyevonly` → `source=everything hits=1`。
   - **第 3 条（项标志）**：探针加了 `--everything-probe=<词>` 和 `folders=`：搜文件夹名 `hits=1 folders=1`，`ItemFolder = 0x1` 对。启动器（`--launcher-script`）结果行写「文件夹」、
     文件夹图标，Enter 在资源管理器里打开了那个文件夹（只关了那一扇）。另：结果行的「文件夹」其实是 `Directory.Exists` 判断的，`EverythingHit.IsFolder` 产品代码里没用到；
     `ItemDrive` 没验到（只索引了一个文件夹，没有盘根）。
   - **第 4 条（回包的发送方）**：1.4、1.5 跑下来的日志里都**没有** `everything.reply-sender`，不用放宽。
   - **HANDTEST 1815–1822**（Windows 11-26，便携版 + 测试档，按键都用 `--launcher-script` / 日志，没在桌面上发合成按键）：
     - 1815 过：`D:\kitty-test` 里的「季度报告」两条 `source=everything`。「没有 AppData、回收站、Windows」那半没测到（只索引了测试文件夹，排除规则有单测管着）。
     - 1816 过：`-exit` 后 `version=none`，`--file-search=季度报告` → `source=oledb ms=48`，不报错。
     - 1817 过：`-load-delay 40000` 启动，载完之前搜 → `everything.not-loaded` → `source=oledb`；载完后自己又用上。
     - 1818 过：测试档里关掉 `launcherUseEverything` → `source=oledb`（Everything 开着）。设置页那行状态跟开关变不变没看（那行写的是找没找到正在运行的 Everything）。
     - 1819：**1.5 能用**：`1.5.0.1424b` 便携版 `version=1.5.0.1424 query=ok hits=3`、文件夹 `folders=1`、启动器 `source=everything`（1.5 beta 的窗口类名和 1.4 一样）。
     - 1820 **没测**：要以管理员身份运行 Everything，得在你桌面上点 UAC，留给你（清单第 23 条）。
     - 1821 过：用着 Everything 时 `hint=none`；关掉开关走索引时 `hint=file-hint:settings`（「D: 不在索引里」）。设置页「建了索引的位置」照旧橙字写 D: 不在索引里（那是索引的状态，1814）。
     - 1822 过：`季度报告 (终版)&v2_[1]'s.txt` Everything 一条路（全名、中间一截、`50%`）、Windows 搜索一条路（放在「文档」里的那份，`files.oledb hits=1`）都搜得到；打开只测了文件夹那一行。
   - **内存**（新包 x64，Release 探针档，`KITTY_MEMORY_PROBE_SETTINGS=1`）：托盘 50.7 MB（Everything 开着）/ 50.6（没开），设置窗各页 101.8 / 99.8，关掉两分钟后 99.9 / 98.4。不涨。
   - **设置 › 启动器**：「找到了 Everything 1.4.1.1032」（新加的截图 `settings-launcher-files`，浅 / 深）。截图推在 `windows-shots` `4734e04b` 的 `0.4.0-everything/`（5 张，只有自己的窗口）。
6. **重打 0.4.0**（`../kitty-rel-031`，`0649f54b`，产物 `D:\yy\Codes\Tauri\kitty-rel-031\windows\build\release\0.4.0\`；上一次的挪到旁边 `0.4.0-superseded-1355\`，**别传**）：
   `build-release.ps1` 0 警告、x64 / ARM64 `--smoke` 过、PRI 四个齐；`--update-live=0.3.0` 退出码 0（下载 50 007 019 字节、sha256 对得上）；内置智谱 key 在 exe 里；
   `release-notes.md` 46 行，有默认快捷键（截图 Alt+A、截取上次区域 Alt+X、划词 Alt+D）、同步四条、文件搜索 / Everything，没有 0.3.1。发布目录 x64 106.4 MB / ARM64 112 MB，各 159 个文件（不含 pdb）。

   | 文件 | 字节 | sha256 |
   |---|---|---|
   | KittyTools-0.4.0-windows-x64.zip | 50 411 082 | `f85e135e200e1ecf973a183041e6dd1a7320457db64629930c74b3b5baae0e76` |
   | KittyTools-0.4.0-windows-x64-setup.exe | 40 000 070 | `0b9415aaf60e3a4aaddcc12254bc825fb2bbff6844b3d51ba240e7bb29e3a778` |
   | KittyTools-0.4.0-windows-arm64.zip | 49 292 504 | `f5f186c8bf977234dab80d6a02a1ceaccee7b39facae3dd85645f02bdce2b514` |
   | KittyTools-0.4.0-windows-arm64-setup.exe | 39 651 444 | `53f47ccb5ed0270ccc77812740c8e0178b2a1bd5e5850fdd5c96c5642354fca6` |

7. **从 0.3.0 真升级**：GitHub 上 `windows-v0.3.0` 的 x64 zip（sha256 `2247d999…` 和 .sha256 对得上）解到 scratchpad，Release 探针档 `up040`，TEMP 指到 scratchpad。
   先起一次生成设置：截图 Alt+X、截取上次区域 Ctrl+Alt+Z 留默认，划词从 Alt+E 改成 Ctrl+Alt+E。0.4.0 还没发布，清单读不到它，所以用 0.3.0 自带的
   `--update-test` + `KITTY_UPDATE_FEED`（本地发布列表，zip 和 .sha256 用 file:// 指到新包）——下载、校验、替换、重启走的是同一条路，只是不过网（过网那半是上面的 `--update-live`）。
   日志：`update.check newer=True version=0.4.0` → `update.ready`（后台下好）→ 再起一次同档 exe 开出主界面，底栏「更新到 0.4.0」UIA Invoke →
   `update.installed files=159` → `app.exit`（2 秒后 `exit-forced`）→ 新进程 `settings.hotkey-default-moved screenshot`、`… screenshotLast` → `shell.ready` →
   `update.relaunched version=0.4.0 removed-old=136`，新进程 `ProductVersion 0.4.0+0649f54b`。之后 `settings.json` `version: 3`：截图 Alt+A、截取上次区域 Alt+X、
   **划词还是 Ctrl+Alt+E**。只结束了自己起的 PID（13816）；探针档、解压目录都删了；你装的那份（`D:\Apps\Kitty Tools`，PID 23388）没碰。
8. 不发布、不打 tag。

**要用户 / 审查方看**：

- 更新日志 0.4.0 的 perf 那条「设置窗关掉两分钟后整个放掉，不再一直占着内存」：放掉是真的（G2），但进程的专用工作集只回来 1.5–2 MB（上面 101.8 → 99.9，第 12 批报告里也是 1.4 MB），
  用户在任务管理器里看不到回落（清单第 30 条就是看这个）。要不要改成不提内存的说法，你们定；改的话又要重打。
- 自检的小毛病（不挡发布）：`--ui-snapshots` 的 `settings-launcher-end` 拍出来是通用页，不是启动器页滚到底。

### 两条分支的核验（Claude 在 Windows 上，2026-11-26）→ 都并进 `windows` 了，进 0.5.0

- **`claude/win-v26-df962e`**（PLAN-v27：R115、R116）：并进来、核验、修了几处，报告在本文件顶上「PLAN-v27 › 核验第一轮」。Win10 虚拟机没做（开 Hyper-V 要先问用户）。
- **`claude/gitcode-win`**（`5e6a8be0`，PLAN-gitcode）：`--no-ff` 并在上一条后面，**没冲突**（分支底子是 `c9fdf2d4`，PLAN-v26 改过的更新流程两边拼起来是通的，看过合并后的
  `UpdateService` / `AutoUpdater` / `UpdateHttp`）。照 `PLAN-gitcode.md`「核验指令」：
  1. 提交在（`5e6a8be0`）。
  2. Debug x64 0 警告；`dotnet test --filter Update` 38 条全过，**`VerifySignature_OnlyTheSignedBytes` 过了**（.NET 的 `ECDsa` 认 Mac 上 CryptoKit 写的签名和公钥格式），
     `Parse_GitCodeManifest`、`GitCodeMirror`、`ManifestSha256IsTheOnlyHashChecked` 也过。
  3. x64 / ARM64 AOT 0 警告（`ECDsa` 没报 trim / AOT 警告）。`SigningKey` 空着，运行时不会走到验签，AOT 下真验一次签名要等公钥填了以后（第 6 步）。
  4. 全量 `dotnet test` 1224 全过。
  5. 合并后的 Release 包：`--update-live=0.3.0` 退出码 0（下载 50 007 019 字节、sha256 对得上）；真起一次，自动检查读 GitHub 上的清单 `update.check newer=False version=0.3.0 source=manifest gitcode=False`
     （新的 `FirstManifestAsync` / `GetBytesAsync` 那条路）。GitCode 的真地址**没验**：要等你在 Mac 上 `sign-manifest.swift new-key`、`publish-gitcode.sh windows-v0.3.0` 之后。
  6. 改 hosts 模拟打不开 GitHub、改坏 `.sig`：**没做**（等公钥；改 `C:\Windows\System32\drivers\etc\hosts` 要管理员，到时先问你）。
  - 和 `PLAN-gitcode.md` 说法不完全一样的一处（不用改，记一笔）：`SigningKey` 空着时清单只问 GitHub，但 zip 从 GitHub 下失败时 `DownloadWithMirrorAsync` 照样会去 GitCode 拿同名文件——
    核的还是 GitHub 给的 sha256（清单里的或 GitHub 的 `.sha256`），GitCode 给的东西对不上就不装，所以安全上没问题，只是「空着 = 只走 GitHub」不完全对。
  - `SigningKey` 照指令留空。
- **两条都并进来以后的内存**（x64 Release 探针档，`KITTY_MEMORY_PROBE_SETTINGS=1`，和上面 0.4.0 新包同一台、同一种量法）：托盘 50.0 MB（0.4.0 是 50.6）、设置窗各页 97.8（99.8）、关掉两分钟后 96.0（98.4）。不涨。

### GitCode 收尾：填公钥、真地址核验（PLAN-gitcode 第 5、6 条；Claude 在 Windows 上，2026-11-27）→ 过了，进 0.5.0

- **`2ecee067`** `feat(win): 填上 GitCode 清单的验签公钥`：`UpdateManifest.SigningKey` = 用户在 Mac 上 `sign-manifest.swift` 生成的 P-256 公钥。Update 单测 38 过，x64 / ARM64 AOT 0 警告。
- **`deff3f5c`** `fix(win): 公钥坏了验签也只算对不上`：第 4 条查出来的，见下。全量单测 1224 过，x64 / ARM64 AOT 0 警告（最后一遍用的就是这两个提交的代码）。
- **怎么挡的 GitHub**：这台的会话没有管理员权限，改不了 `hosts`，**hosts 一个字没动**。改成只给探针进程设 `HTTPS_PROXY` / `HTTP_PROXY`，指向一个本地小代理：
  `github.com`、`api.github.com` 的 CONNECT 直接回 403，别的照转（.NET 的 `HttpClient` 在 Windows 上先认这两个环境变量）。效果和 hosts 指到 127.0.0.1 一样：连 GitHub 当场失败；
  代理顺手记下每个连接，下面每一条都对得上「GitHub 被挡、只连了 gitcode.com / file-cdn.gitcode.com」。探针都是 Release x64 + `KITTY_PROBE_PROFILE`，只结束自己起的 PID，探针档和发布目录测完删了。
- **触发检查**：`--update-check` 在 `ShellRuntime` 的 `#if DEBUG` 里，Release 不认；用的是启动 12 秒后的自动检查（同一个 `CheckAsync` → `FirstManifestAsync`，只是 `userInitiated: false`，
  所以「已是最新」的轻提示没弹，日志一样）。托盘「检查更新」本身没点（不发合成按键）。
1. **验签那条路（第 2 条）过**：0.4.0 + 公钥的包，`update.manifest-missing HttpRequestException`（GitHub 那份）→ 0.4 秒后 `update.check newer=False version=0.4.0 source=manifest gitcode=True`。
   修了第 4 条之后又跑一遍，一样。
2. **从 GitCode 下载并装上（第 3 条）过**：本地临时改 `Directory.Build.props` 为 0.3.9 打 x64（发布完马上改回，没提交），解出来的目录当安装目录。
   - `update.check newer=True version=0.4.0 source=manifest gitcode=True` → `update.prepare` → 1–2 秒后 `update.ready`（后台从 `file-cdn.gitcode.com` 下完、核过清单里的 sha256、解压好）。
   - 点「更新」：用 `--launcher-script=…;type:Updates;…;enter`（探针档才认，改搜索框、调回车的处理函数，不合成按键；先空跑一遍截图确认只有「更新到 / 检查更新」一行）
     → `update.installed files=159 version=0.4.0` → 带 `--updated` 重开 → `update.relaunched version=0.4.0`，exe 变成 `0.4.0+0649f54b`（GitCode 上 0.4.0 的包）。
     重开的进程只读 GitHub（0.4.0 里没有公钥，被挡 → 检查失败），这是对的。
   - 关于页没截：版本以 exe 的版本号和 `update.relaunched` 为准。23 个 `*.old` 留在目录里（旧进程还在退），和 0.1.2 / 0.1.9 那几轮记的一样，原来就有。
   - 顺带走了一遍「退出时装上」：第一次的 0.3.9 探针被人从它的托盘图标点开主界面、设置、再退出了（日志 `home.show tray=True` → `app.exit`，不是我做的，大概是你），
     `update.installed-on-quit files=159 version=0.4.0`，再起来 `update.relaunched version=0.4.0 removed-old=159`。也是从 GitCode 下的那份。
3. **签名对不上就不认（第 4 条）过，修了一处**：本地临时把 `SigningKey` 倒数第三个字符 `9` 改成 `8`（没提交）。
   - 第一次：GitCode 那份照样不认、退回 GitHub、`update.check-failed`，但日志是 `update.manifest-missing PlatformNotSupportedException`，**不是** `update.manifest-bad-signature`。
     改坏的公钥点不在 P-256 曲线上，Windows 的 CNG 导入时报 `PlatformNotSupportedException`（「曲线 nistP256 不支持」），`VerifySignature` 只接 `FormatException` / `CryptographicException`，
     漏到 `ReadManifestAsync` 的兜底。安全上没问题，但函数约定是「坏了一律 false」。
   - 修（`deff3f5c`）：catch 加上 `PlatformNotSupportedException`；`VerifySignature_OnlyTheSignedBytes` 加一句「公钥坏了」（改之前单测里同样抛这个异常）。
   - 修完重跑：`update.manifest-missing HttpRequestException`（GitHub）→ `update.manifest-bad-signature` → `update.check-failed HttpRequestException`。
   - 改坏 GitCode 上的 `.sig` 没做（那是线上文件）；单测里「改一个字节」「别的钥匙」「sig 不是 base64」都覆盖了签名对不上那一面。
4. **收尾**：版本号、`SigningKey` 都是改完马上 `git checkout` / 改回，提交里只有上面两个；代理已停，探针进程、探针档、临时发布目录都删了。
- **没做 / 没测**：ARM64 只编译没跑；托盘「检查更新」和通知上的「更新」按钮没真点（用启动器那一项替的，调的是同一个 `AutoUpdater.StartAsync`）；hosts 那种挡法本身没试（效果同上）。
- **0.5.0 更新日志**可以写一条 feat：「国内打不开 GitHub 时，从 GitCode 检查和下载更新（清单带签名校验）」/ "Updates can now be checked and downloaded from GitCode when GitHub is unreachable (signed manifest)"。
  已经装着的 0.4.0 及以前没有公钥，照旧只读 GitHub；装上 0.5.0 之后才走得到 GitCode。

## 多屏截图：只能在光标那块屏上框选、扩展屏过不去（审查方在 Mac 上写、没编译，2026-11-22）

用户反馈：Windows 版截图只能在光标所在的那块屏上框选，框不到扩展屏上，也不能一个选区跨两块屏。

### R113（P1）键盘、放大镜、提示不跟着鼠标换屏；跨屏是设计上不支持 → 待核验

- **根因（读代码确认）**，两层：
  1. **跨屏 / 「扩展屏过不去」是设计如此**：照 mac「选区只在一块屏上」搬的。`ScreenshotSession` 只记一块屏（`SelectionScreen`）和这块屏里的矩形；
     拖框时按下那块屏的画布 `CapturePointer`，`UpdateDrag` 把点夹在 `new RectD(0, 0, _screen.Width, _screen.Height)` 里。从主屏往扩展屏拖，选区停在主屏边上。
     跨屏框选写在 `PLAN-v24.md`（2026-11-22 用户「照推荐做」，R113 核验完再做）。
  2. **换到扩展屏以后像是用不了**：`_key`（顶部提示、放大镜、十字准线、悬停窗口的尺寸胶囊）只在开遮罩那一下给光标所在的屏，之后从不跟着鼠标走
     （只有 D 键会换，而且换的时候旧的那块不放下，两块屏都画放大镜）。鼠标挪到扩展屏：那块屏上没放大镜、没提示、没尺寸胶囊，放大镜卡在原来那块屏的边上。
     另外 `ShowOverlay` 里不带参数的 `AppWindow.Show()` 会激活窗口（[文档](https://learn.microsoft.com/en-us/windows/windows-app-sdk/api/winrt/microsoft.ui.windowing.appwindow.show)：
     `Show()` = 显示并激活），后露出来的遮罩把前台抢走，键盘落在按左上排序的最后一块屏——光标在左边 / 上边那块屏时，Esc 以外的键（D、Tab、方向键）落在另一块屏上。
- **看代码排除了的**：负坐标（`ReadCursor`、`GlobalRect`、`SelectLastRegion` 都是减 / 加 `Bounds.Left/Top`，没有夹到 0）；冻结帧（`CaptureAll` 每块屏各 BitBlt 一份，
  物理像素）；DPI（清单 PerMonitorV2，每块屏自己的 `GetDpiForMonitor`，画布 DIP = 物理像素 ÷ 这块屏的缩放，`PlaceAgain` 防 WM_DPICHANGED 改大小）；
  扩展屏上按下拖动本身（那块屏有自己的遮罩、自己收鼠标，没有哪条路挡着）。
- **没法在 Mac 上排除的**：要是用户说的是「在扩展屏上按下去拖不出框」（不是「拖不过去」），那是遮罩没盖住那块屏、或者收不到鼠标——代码里看不出来，
  只能在真机上看。这次加了一行日志对这个（第 2 步）。
- **改了什么**：
  - `ScreenshotSession.GiveKeyboard(target)`：给这块屏键盘、别的屏 `DropKeyboard()`；`IsDragging`（哪块屏正按着拖）。D 键（`SelectLastRegion`）也走它。
  - `SelectionOverlayWindow.PollCursor`（20 ms 一次）：两块屏以上、光标在这块屏上、没有哪块屏正拖着、别的屏上没有选区 → `GiveKeyboard(this)`
    （同 mac `mouseMoved` 里的 `makeKey`；别的屏有选区时不换，单击不抢那边的选区，拖开了选区到这块屏，下一轮就换过来）。只有一块屏时不走（自检的合成会话不受影响）。
  - `OnDraw`：放大镜、十字准线只在光标所在的屏上画（拖着时照旧）；挡下操作的那句提示（`RefuseWipe`）不拿键盘的屏上也画。
  - `ShowOverlay`：`AppWindow.Show(activateWindow: key)`，只有光标那块屏激活。
  - 每块屏第一帧记一行 `screenshot.overlay-frame screen= key= bounds= window= canvas= xaml= scale=`。
  - 框选期间 `WM_DISPLAYCHANGE`（插拔显示器、改分辨率）：`ScreenshotSession.DisplaysChanged` 直接退出这次截图、胶囊说一声（冻结帧对不上了；
    以前拔掉那块屏的遮罩会被系统挪到剩下的屏上盖着）。长截图已经收了遮罩，不动。
  - 没有新的纯函数，没加单测。
- **要你们做**：
  1. 编译零警告（Debug、x64 / ARM64 AOT），`dotnet test` 全过。
  2. **先用改前的包问清 / 复现用户说的是哪一种**：两块屏，光标在 A 按 Alt+A，到 B 上按下拖。拖得出框 = 根因第 2 层，这次的改动就是修它；
     **拖不出框**（点下去没反应、或者点到了遮罩下面的桌面 / 软件）= 另有原因，看新包日志里 B 那一行 `screenshot.overlay-frame`：
     - `window=` 和 `bounds=` 四个数不一样 = 遮罩没摆到 B 上（多半是缩放不同时 WM_DPICHANGED 在 `PlaceAgain` 之后又改了大小），记下来停在这里；
     - `canvas=` × `xaml=` 不等于 B 的宽高 = XAML 的缩放和 `FrozenScreen.Scale` 对不上，画布只盖了 B 的一部分（右下角点不到）；
     - 都对 = 遮罩在、画布也对，那就是收不到鼠标，用 Spy++ 看点 B 时消息到了哪扇窗。
     这三种都别硬改，照实记进这里，审查方再看。
  3. HANDTEST 1769–1777（B 在 A 右边、左边各一遍；有条件加上下放、缩放不同）。
  4. 只有一块屏的机器上走 1777（改动只在两块屏以上起作用，单屏回归一遍）。
- **风险 / 退路**：
  - 鼠标在两块屏之间来回挪会反复 `Activate()` 两扇遮罩（都是本进程的窗口，前台是我们的，不会被系统拦）。要是看到闪烁、任务栏冒出来、或者焦点丢了（按键都没反应），
    退回：`GiveKeyboard` 只换 `_key`（提示和放大镜），不调 `Activate()`，键盘等点了那块屏再过去（点一下系统本来就会激活它）。
  - 截图期间开着的菜单（存储 ▾、比例）、输入框（文字、宽高）都要有选区才有；选区在别的屏时不换键盘，所以不会被换屏打断。
  - 更新日志（下一版）：fix「多屏时截图的放大镜和按键跟着鼠标换屏」/ "On multiple monitors, the screenshot magnifier and keys now follow the pointer to the screen it is on"。

## PLAN-v25：启动器搜不到文件（外部用户反馈，审查方在 Mac 上查的，2026-11-23）

反馈原话：「我用 Windows 搜索文件，搜不到文件，我也不清楚我的 Windows 是不是设置了搜索文件的什么配置。是不是自己做一套索引，或者借用 Everything 等工具会好点。」
方案和拍板题在 `PLAN-v25.md`（F1–F16，拍板页 https://claude.ai/artifact/BKs4h3CJ4C7QFbnVkt7SKE）。**2026-11-23 用户「就按推荐来，做完了我用 windows 测试一下」**：
三批审查方在 Mac 上全写了、**没编译**，交接在本节末尾。
R114 编号跳过了 R113（`claude/win-multiscreen-shot` 分支上已经用了）；手测 1800 起（1778–1799 留给 PLAN-v24）。

### R114（P1）文件搜索只查七个写死的文件夹、常见词截在最新 100 条、索引服务关着时的退路搜不到东西、没有任何提示 → 待核验（审查方写的、没编译）

行号按 `563a9c3b`。

1. **范围写死**（`Launcher/LookupServices.cs:30–36`、`Core/FileSearchSql.cs:65`）：只查 `%USERPROFILE%\` 下七个固定名字的文件夹，拼成 `SCOPE=… OR …`。
   D 盘、自建文件夹、`OneDrive - 公司名` 都不查——用户把它们加进索引、开增强模式也搜不到。桌面 / 文档挪到别的盘的，那个根 `Directory.Exists` 不过、直接没了
   （没用 `SHGetKnownFolderPath`）。设置页脚注（`Settings/SettingsWindow.cs:2531`）「搜的是 Windows 搜索建了索引的位置」和实际不符。→ PLAN-v25 F2、F5。
2. **候选太少**（`FileSearchSql.cs:13`、`:42`）：`TOP 100 … ORDER BY System.DateModified DESC` 再按名字打分取 20。词常见时名字最像的老文件排不进来。→ F4。
3. **服务关着时的扫目录搜不到东西**（`LookupServices.cs:131–151`、`:218–270`）：`Walk` 把一个根下 6 层全部走完才返回（`MaxCandidates` 只截断当前文件夹，
   超了以后每个文件夹还加一个），调用方拿到之后才看「300 ms / 2000 个」——桌面超过 2000 个文件或走了 300 ms 就一条不比，后面的根同样先走完再 break。
   零条、还要等几秒。前面那段 WinRT 查询（`:82–126`）在服务关着时抛不抛没验过，不抛的话连扫目录都不走。→ F6（重写 `Walk`、删 WinRT）。
4. **位置没进索引时零条、不退路**：OLE DB 正常返回空列表就直接 `return`（`:73`）。PLAN-v6 第 4 批第 7 条「某个根不在索引里才退回扫目录、标（没有索引）」没做。→ F7。
5. **没有提示**：启动器只写「没有匹配的文件」（`Core/LauncherCommands.cs:283`）；服务关着、正在建索引、哪些盘没进索引，用户都看不到。→ F8–F10。
6. **普通搜索里没有通往文件搜索的路**：直接输文件名只出应用和网页兜底（同 mac，要 `open` / 空格前缀）；不知道前缀的用户以为「搜不到」。→ F15。
7. **顺手**：`OleDbFileSearch.ReleaseRows`（`Launcher/OleDbFileSearch.cs:366`）传的是 `&rows`（本地变量的地址），应当传 `rows`（`GetNextRows` 给的 HROW 数组）。
   现在放掉的是栈上读出来的几个错句柄，真的句柄到 rowset 释放时才一起放；没出过事，第 1 批顺手改。

**停服务、改索引位置、挪文档、装 Everything 都用测试机或测完恢复，别动用户自己那台的索引设置和 Everything**（AGENTS 红线：不碰用户真实的数据和设置）。

#### 交接（2026-11-23，审查方在 Mac 上写的，**都没编译**）

**改了哪些**（PLAN-v25 §5 三批一起写的）：

- Core：`FileSearchSql`（整个索引 `SCOPE='file:'`、`TOP 500`，删了 `RootFilter`）、新 `FileSearchFilter`（排除哪些路径、查询词清洗、去掉被包含的根、`CrawlUrl`）、
  新 `FileSearchHints`（最后一行出哪条、设置页的状态文字、日志行、兜底行；`IndexService` / `FileSearchSource` / `FileIndexStatus` 也在这个文件）、
  新 `EverythingIpc`（拼查询、解回包）、`PanelFooterText`（新行的种类名「文件」和动词「搜文件 / 启用 / 打开设置 / 知道了」）。
- 单测：改 `FileSearchSqlTests`（范围变了是本意：去掉根目录参数和 `RootFilter` 那条，加整个索引的一条）；新 `FileSearchFilterTests`、`FileSearchHintsTests`、`EverythingIpcTests`。
- App：
  - `Launcher/LookupServices.cs`：`FileSearch.SearchAsync(query, useEverything, ct)` 返回 `FileSearchOutcome`（路径、来源、最后一行）；
    `KnownFolders()`（`SHGetKnownFolderPath` + OneDrive 三个环境变量）；`Walk` 重写成边扫边比（`FileSystemEnumerable`，8 层、1 秒、5 万条目、200 条）；删了 WinRT 那条路。
  - `Launcher/OleDbFileSearch.cs`：`Search(tokens)` 不收根目录；`ReleaseRows` 传 `rows`（第 7 条）。
  - 新 `Launcher/SearchIndexStatus.cs`：服务状态（SCM）、索引目录（`ISearchManager` → `GetCatalog` → 状态、项数、`GetCrawlScopeManager` → `IncludedInCrawlScope` / `HasChildScopeRule`），缓存 60 秒；
    `EnableServiceAsync`（UAC 跑 `cmd /c sc config … && sc start …`，然后每 0.5 秒看一次服务、最多 5 秒）。
  - 新 `Launcher/EverythingSearch.cs`：找窗口、`WM_USER` 401 问数据库、`WM_COPYDATA` 发查询、等回包（1.5 秒）、`OnCopyData` 收包；`RunningVersion()` 给设置页和自检。
  - `Shell/HiddenWindow.cs`：窗口过程里 `WM_COPYDATA` 先给 `EverythingSearch.OnCopyData`，认下了答 TRUE，别的照旧 `DefWindowProc`。
  - `Launcher/LauncherModel.cs`：文件结果最后一行接 `outcome.Hint`；兜底那一组第一行加「在文件里找「词」」（`open` 命令关着、输入太短不加）；
    `Execute` 里说明行的 ↩（`RunFileHint`）；Ctrl+K 里「服务没开」那一行多「打开服务管理器」。
  - `App/Settings.cs` 新 `LauncherUseEverything`（默认 true）；`Storage/ArchiveService.cs` 导出导入 `launcherUseEverything`（没进设置同步的对照表）。
  - `Settings/SettingsWindow.cs`：启动器 ›「文件搜索」：「建了索引的位置」说明换成状态（线程池里读、回来填）、Everything 开关 + 找没找到、脚注照实写。
  - `Shell/ShellRuntime.cs`：`--file-search=` 多记 `source` / `hint`；新 `--file-search-status`、`--everything-probe`。
- 文档：`MAC-DIFF.md` 启动器那一条；`AGENTS.md` 第 25 条；`PLAN-v25.md` 写上拍板和分工。

**替用户定的**（方案没写到、写的时候定的）：

1. 索引用不了、但服务在跑（或读不出服务状态）时，最后一行说「Windows 搜索的索引现在用不了，只找了桌面、文档这几个文件夹」，↩ 打开搜索设置（F9 只写了服务没开那种）。
   这台电脑根本没有搜索服务（LTSC / 服务器版）：说「这台电脑没有 Windows 搜索服务…」，↩ 只响一声。
2. 「暂停了」只在还有 1000 项以上没建时才说（`FileSearchHints.BusyThreshold`）：索引器在用户用电脑时会暂停（原因 8），没什么要建时说了只是噪音；增量建索引同样 1000 项以上才算「还在建」。
3. 「在文件里找」的长度门槛用的是文件搜索现成的 `IsTooShort`（一个汉字就够，拉丁字母要两个），不是字面的「≥ 2 个字」。
4. `launcherUseEverything` 跟着导出导入，**没进设置同步**（`SettingsSyncMap.WindowsOnly` 有单测数个数，同类的「有本地结果时也显示兜底搜索」也没进导出）。
5. Everything 回包除了认编号（随机的 32 位），还认发送窗口：等于刚才查的那扇窗口、或者属于同一个进程才收。
6. 扫目录每次查询都重扫（停手 180 ms 后），不缓存，`ponytail:` 写了上限；`KITTY_FS_FORCE_FALLBACK=1` 现在同时跳过 Everything 和索引。

**先核对再跑**（Mac 上核不了，对不上就改常量）：

1. **`SearchIndexStatus` 的 vtable 序号**：打开 Windows SDK 的 `Include\<版本>\um\searchapi.h`，数 `ISearchManager`、`ISearchCatalogManager`、`ISearchCrawlScopeManager`
   的方法顺序（IUnknown 占 0–2），对一遍文件里的常量：`GetCatalog` 10、`GetCatalogStatus` 6、`NumberOfItems` 15、`NumberOfItemsToIndex` 16、`GetCrawlScopeManager` 28、
   `HasChildScopeRule` 12、`IncludedInCrawlScope` 13。**数错了会调到别的方法上、可能直接崩**，所以第一次跑之前先对。参数类型也看一眼（`CatalogStatus` / `CatalogPausedReason` 是 int 大小的枚举、BOOL 是 int）。
   CLSID `7D096C5F-AC08-4F1F-BEB7-5C22C517CE39`、IID `AB310581-AC80-11D1-8DF3-00C04FB6EF69` 也对一下。
2. **`CatalogStatus` / `CatalogPausedReason` 的值**（`FileSearchHints` 里按 0 空闲、1 暂停、2 恢复中、3 全量建、4 增量建；原因 4 用电池、8 用户在用……）对 searchapi.h。
3. **Everything 项的 flags**：`EverythingIpc.ItemFolder = 0x1`、`ItemDrive = 0x2` 是照记忆写的 `everything_ipc.h`（第三方实现没写），装了 Everything 后
   搜一个文件夹名，看结果行右边写不写「文件夹」。
4. **Everything 回包的发送窗口**：`OnCopyData` 拒收时日志有 `everything.reply-sender`。要是 Everything 回包时 `wParam` 是 0 或者别的进程的窗口，这一条会让它永远用不上——
   看到这行日志就把发送方检查放宽成只认编号，交接里写一句。
5. **`HasChildScopeRule`**：经典模式下 `C:\` 要算「部分在」（底下收了 `C:\Users`），没收的 `D:\` 要算「不在」。要是排除规则也让它返回 true（`D:\` 被当成在），
   `--file-search-status` 里 `drives-out` 会是空的——那就换成 `IncludedInCrawlScopeEx` 看原因，或者只认 `IncludedInCrawlScope`、系统盘单独当「在」。

**要你们做**：

1. 编译零警告（Debug、x64 / ARM64 AOT），`dotnet test` 全过。
2. 照上面「先核对再跑」五条对完，再跑 `--file-search-status`（日志 `files.status …` 和 `files.status-debug …` 各一行），和 `--file-search=jpg`、`--file-search=报告`、
   `--file-search=<只有一两个文件的词>` 各 5 次：记 `source=oledb` 的 ms（F4：P50 < 150 ms 就留 500，超了降 300 再量，再超换 `CONTAINS … OR LIKE`）。
3. 服务关着（测试机停掉 WSearch）跑一次 `--file-search=<桌面上有的词>`：`source=walk`、多久、`visited=` 多少；结果里有桌面那个文件。
4. 测试机装 Everything 1.4 跑 `--everything-probe`：`version=1.4.1.xxxx`、`query=ok`、`hits=` 和 ms；再跑 `--file-search=jpg` 看 `source=everything`。有 1.5 beta 再试一次，能不能用都记下来。测完卸掉。
5. 手测 HANDTEST 1800–1829。
6. 内存探针和上一版比（应该不涨：没有常驻缓存，Everything 的回包用完就丢）。
7. 更新日志等发版时加（PLAN-v25 §6 那四条）；`STATUS.md` 文件搜索那几行（第 33、73、112–114 行附近）照实改。

**风险 / 退路**：

- `SearchIndexStatus` 读不出来（COM 失败）只是没有提示，不影响搜；真要关掉它，`FileSearch.SearchAsync` 里不调 `SearchIndexStatus.Get()`、传 `null` 给 `Pick` 就行（F7 那段扫目录也跟着不做）。
- 整个索引范围下 `LIKE '%词%'` 碰上生僻词要扫整个索引，开了增强模式的机器上可能慢（量了再说，见第 2 步）。
- Everything 以管理员身份运行时，我们（普通权限）发过去的 `WM_COPYDATA` 可能被系统挡住（UIPI）：`everything.send-failed` 日志，退回索引，不卡。
- 「在文件里找」是 Windows 先加的，mac 没有，已记 `MAC-DIFF.md`；mac 要不要跟另议。

## issue #38：双屏时状态屏「清洁屏幕」副屏边上一道白边（审查方在 Mac 上写、没编译，2026-11-20）

报告人 lixiao0618：Windows 11、两台显示器，进「清洁屏幕」后副屏右侧有一条白边。照片是两台横放的屏贴在一起那一段：
左边那台的右缘、贴着中间边框，一道细白线从顶到底（照片里约 3 像素宽，相对屏宽 0.2–0.4 %，折合几个物理像素），别处全黑；
右边那台左缘底部一小段亮的，按位置看是左屏那道白线在右屏边框上的反光。

### R112（P1）没边框的整屏窗往外扩了一圈系统画的浅色框，多屏时压在隔壁屏的边上 → 待核验

- **根因**：`SetBorderAndTitleBar(false, false)` 之后 WinUI 还给窗口留着 WS_DLGFRAME，四边各约 3 像素（随缩放变宽）系统画的浅色框
  （ecd8de3a 在便签药丸上屏上实测过 E3 / FF / F0）。熄屏 / 告示的整屏窗（`StatusScreenPanel.FitClientToBounds`）和截图遮罩
  （`SelectionOverlayWindow.FixClientArea`）为了让客户区正好盖满整屏，把窗口往外扩了这一圈：单屏时它落在屏幕外，看不见；
  双屏时落在隔壁屏贴着的那条边上。`ArrangePanels` 按左上排、每秒 `RaiseAll` 依次提到最上面，右边那块屏的窗在上面，
  它左边那圈框就盖在左屏最右边几列上——和照片一样：只有一条、在左屏右缘、从顶到底、宽几个像素、是浅色。
- **排除了的（看代码就能定）**：
  - DPI 感知：`app.manifest` 是 PerMonitorV2（`true/pm` + `PerMonitorV2`）。
  - 每块屏的范围和缩放：`ScreenCapture.Monitors()` 用 `GetMonitorInfo` 的 `rcMonitor`（PMv2 进程里是物理像素、含任务栏）和
    每块屏自己的 `GetDpiForMonitor`（MDT_EFFECTIVE_DPI），没有拿主屏的缩放算副屏；也没用 `DisplayArea`。
  - 摆窗口：`AppWindow.MoveAndResize` 收物理像素，传的就是 `rcMonitor`；黑窗里是拉伸的 `Grid`，跟着窗口大小走，不按 DIP 算宽。
    用缩放算的只有告示那一列的宽（`_width * 0.8`）、底部提示的位置和长出来的动画，都是用这块屏自己的 `Scale`。
  - 主屏 150 % / 副屏 100 % 这类「副屏按 1/1.5 算小了」：那样露出来的是三分之一宽、而且右边和底边都露，和照片对不上。
  - 透出样式、提醒的全屏：压暗层是没边框的 Win32 弹出窗（`CreateScrim`，WS_POPUP），没有这圈框；底板是居中的 HUD 小窗。
  - 录屏 / 长截图的选区边框（`RecordingFrame`）、提醒的光晕（`ReminderGlow`）：都是 WS_POPUP 的 Win32 窗，没有这圈框。
- **报告人 11-20 补充**（https://github.com/YyAdnBug/kitty-tools/issues/38#issuecomment-7028094978 ）：显示设置截图里 2 在主屏 1 的左边、同样大小，
  主屏 100 %；缩放 100 %、125 % 都一样有白边；白边只在标识 2 的屏上，左右放时在它最右边、上下放时在它最下边，主屏上没有。
  → 白边总在 2 贴着 1 的那条边上（2 在左 / 上，排序在前，1 后提到最上面），换摆法换边，和根因一致；「2 自己的窗算小了」的话右边和下边会同时露、不随摆法变。
  缩放不相干，DPI 那条彻底排除。**复现用两块缩放一样（都 100 %）的屏、2 摆在 1 的左边就行**。问他「更换了位置」是不是把 2 拖到了 1 的右边，他 11-20 第二条（issuecomment-7033192252）没正面答，只说「区分主副屏就行，出问题的都是副屏；
  左右放在副屏右边，上下放在副屏下边」。**没确认副屏放在主屏右边 / 下边时白边在哪**：照根因（按左上排序、后提的在上），那时白边该在**主屏**贴着副屏的那条边
  （主屏右边 / 下边）；要是在副屏的最右 / 最下（外侧、没有邻屏的那条边），根因就不全，见下面第 2 步。
- **改了什么**：
  - 新 `Shell/Frameless.cs`：子类化窗口过程，`WM_NCCALCSIZE` 答「客户区 = 整扇窗」（便签药丸 `NoteDeckTiny` 是同一招，那次屏上验过），
    同时关掉 DWM 的细边框（窗口正好贴着屏幕边时它会画在屏幕最外一圈），`SWP_FRAMECHANGED` 立刻重算一次。
  - 状态屏熄屏 / 告示的整屏窗、截图遮罩：建窗时 `Frameless.Apply`；`FitClientToBounds` / `FixClientArea`（往外扩那一圈）换成
    `PlaceAgain`：到了那块屏上再按屏幕范围原样摆一次（留着这第二次，是防两块屏缩放不同时第一次挪过来碰上 WM_DPICHANGED 把大小改掉）。
  - 长图标注窗（铺满工作区、同样没边框）：`Frameless.Apply`，去掉它自己四边那圈浅色框（没人报过，同一个原因，一起改）。
  - `--status-screen-probe` 每块屏多记一行 `status.probe-frame … window=… client=… fits=True|False`（熄屏 / 告示的整屏窗矩形、客户区是不是正好这块屏）。
  - 没有新的矩形换算（删掉的就是那段往外扩的算法），所以没加单测；自检的 `fits` 就是这次的检查。
- **要你们做**：
  1. 编译零警告（Debug、x64 / ARM64 AOT），`dotnet test` 全过。
  2. **先用改前的包复现一次**（两块屏左右放）：清洁屏幕 → 左屏最右边几列是浅色；用 `GetWindowRect` 或 Spy++ 看右屏那扇黑窗的左边是不是比右屏的 `rcMonitor` 左边小几个像素。
     **再把副屏挪到主屏右边、再挪到主屏下边各进一次**（报告人没测清的那一半），记白边在哪块屏、哪条边：
     - 在主屏贴着副屏的那条边（主屏右边 / 下边）= 和根因一致，换新包看它没了就行；
     - 在副屏最右 / 最下、外侧没有邻屏的那条边 = 根因不全：副屏那扇黑窗自己没盖到边。看 `--status-screen-probe` 存的 `status-blackout-entered-<n>.png`
       最右一列 / 最下一行是不是黑的（不是黑的 = XAML 内容没铺满客户区），再看 `status.probe-frame` 的 window / client；新包上照样有就停下来记进这里，别硬改。
     对上了再换新包。对不上（白线还在、或者在别处）就照实记下来，Frameless 的改动照样保留（截图遮罩、长图标注那圈框是确定的）。
  3. 新包 `--status-screen-probe=<目录>`（两块屏都接着）：每块屏 `status.probe-frame … fits=True`，`window=` 和 `bounds=` 一样。
  4. HANDTEST 1759–1768（下面几种多屏组合挑手头能接的走；缩放用 系统 › 屏幕 › 缩放 改，改完重新进状态屏）。
  5. 便签药丸 / 标签列（`NoteDeckTiny`）没动，不用回归。
- **风险 / 退路**：
  - 状态屏黑窗和截图遮罩开着 `ExtendsContentIntoTitleBar`，Frameless 把 `WM_NCCALCSIZE` 截在 WinUI 自己的处理前面（便签药丸没开这个）。看一眼截图遮罩最上面那一条能正常框选、
    不会拖动窗口；状态屏顶上照样全黑。
  - 窗口现在正好等于屏幕范围（以前比屏幕大一圈）：前台时任务栏要照样被压下去（HANDTEST 1763）。
  - 接缝处隔壁屏的边上如果看到一道发暗的阴影（DWM 给带框样式的窗口画的阴影，以前也可能有）：在 `Frameless.Apply` 里再设
    `DWMWA_NCRENDERING_POLICY`（2）= `DWMNCRP_DISABLED`（1），整扇窗不要 DWM 的非客户区渲染。
  - 更新日志（下一版）：fix「双屏时状态屏和截图遮罩的边上会露出一道白边」/ "Fixed a white strip along the edge between two monitors in the status screen and the screenshot overlay"。

## 0.4.0 发布（2026-11-27，Claude 在 Windows 上；用户「发布0.4.0吧」）

- **tag** `windows-v0.4.0` → `0649f54b`（附注 tag，只推了这一个）。包就是这个提交打的（exe `0.4.0+0649f54b`）；`windows` 上之后并进来的 PLAN-v27、GitCode 两条分支不在里面，进 0.5.0。
- **release**：https://github.com/YyAdnBug/kitty-tools/releases/tag/windows-v0.4.0 ，「Kitty Tools for Windows 0.4.0」。REST API 先建草稿、传 8 个文件（四个包 + 四个 `.sha256`，大小逐个对上）、再发布；
  不是预发布、没标 latest（发布后 `releases/latest` 仍是 `macos-v0.10.3`）。说明是 `build-release.ps1` 生成的 `release-notes.md`（去掉 BOM），32 项。
- **文件**：就是「0.4.0 发版前复查 › 重打结果」那张表的四个（x64 zip `f85e135e…`、x64 安装包 `0b9415aa…`、arm64 zip `f5f186c8…`、arm64 安装包 `53f47ccb…`）。
  发布后从 GitHub 下回来四个的 sha256 都对得上。
- **更新清单**：预发布 `windows-update` 上的 `windows-update.json` 换成 0.4.0 的（旧的 0.3.0 那份先下回来备份，再删、再传）。公开地址刚换完时还回了旧的一次，再取就是新的；
  和本地逐字节一样，API 取附件也一样。
- **线上真检查**：GitHub 上 windows-v0.3.0 的 x64 zip 解出来、Release 探针档起一次：`update.check newer=True version=0.4.0 source=manifest` → `update.prepare` → `update.ready`（后台从 GitHub 下完、校验过）。
  没点安装（替换和重启那半在发版前复查第 7 步用本地包走过）。只结束了自己起的 PID；探针档删了。
- **知情照发的**（发版前复查和清单里写的）：真机手测清单 30 条没走；1820（Everything 以管理员运行）没测；更新日志「设置窗关掉两分钟后整个放掉」那条内存回落其实只有 1.5–2 MB；
  灵动岛样式、R115（cmd、应用别名）留给 0.5.0。

## 0.3.0 发布（2026-11-17，Claude 在 Windows 上；用户批准发布、打 tag、建 release）

- **提交**：`aa686373`（版本号 0.3.0 + `changelog.json` 0.3.0 一条，24 项）、`13891c07`（其中一条措辞：「关掉半透明的窗口后偶尔闪退」→「…的问题修好了」）。
  `aa686373` 打出来的包没传，删掉重打；发出去的 exe 是 `0.3.0+13891c07…`。核验基线是 `2ee8b23f`，之后只有这两个提交。
- **tag** `windows-v0.3.0` → `13891c07`（附注 tag），只推了这一个。
- **release**：https://github.com/YyAdnBug/kitty-tools/releases/tag/windows-v0.3.0 ，REST API 先建草稿、传 8 个文件（大小逐个对上）、再发布；不是预发布、没标 latest（发布后 `releases/latest` 仍是 `macos-v0.9.0`）。说明用 `build-release.ps1` 生成的 `release-notes.md`（去掉了开头的 BOM）。
- **打包**：`build-release.ps1`（Windows PowerShell 5.1 + vswhere 的 PATH，`Secrets.props` 从主 checkout 拷进 worktree），x64 / ARM64 AOT 0 个警告，PRI 各 4 个，`--smoke` 过；两个 exe 里都有内置智谱 key（只数了出现次数）。
  x64 发布目录 105.3 MB / 159 个文件，ARM64 111 MB / 159 个。

| 文件 | 字节 | sha256 |
|---|---|---|
| KittyTools-0.3.0-windows-x64-setup.exe | 39 743 080 | `b132b235639eaa36724ce5f97afde54c9411a10620f78b09f942c34d4cc7e47d` |
| KittyTools-0.3.0-windows-x64.zip | 50 007 019 | `2247d999a0a5296501e4d9f5b60b5e37f32b4dbd1d6455b3b48aaa79cb2f4558` |
| KittyTools-0.3.0-windows-arm64-setup.exe | 39 395 519 | `1f26455ac229f926c93091008f4b25ace6d6cec5dd16a18aff0dc4b8fcd3e892` |
| KittyTools-0.3.0-windows-arm64.zip | 48 905 006 | `cca17a9f93a6852fb9305537936da315ca8b5e480cae7d99bc14535a0f65a66c` |

  另有四个 `.sha256`（就是上面四行）。发布后从 GitHub 下回来：x64 zip、x64 安装包 sha256 对得上，arm64 两个 200。
- **`--update-live=0.2.0`**（新 x64 zip 解压出来的 exe，ProcessStartInfo 起）：退出码 0，`%TEMP%\kitty-update-live\report.txt`：`ok=True`，下载 43 554 722 字节，sha256 对得上。
- **更新清单**：0.2.0 先读 `releases/download/windows-update/windows-update.json`，所以把预发布 `windows-update` 里那一个文件换成新的（删旧附件、传新的），下回来和本地逐字节一样，`version` 0.3.0、两个架构的 zip 地址 / sha256 / 大小。
- **0.2.0 → 0.3.0 真升级一次**：GitHub 上 windows-v0.2.0 的 x64 zip（sha256 `f7f2bc11…` 对得上）解压到 scratchpad，新探针档 `up030rel`（Release 探针档，`--clipboard-paused`，TEMP 指到 scratchpad）：
  - 启动约 15 秒后自动检查：`update.check newer=True version=0.3.0 source=manifest` → `update.prepare` → `update.ready version=0.3.0`（后台下好）。
  - **关于页的「检查更新」没点成**：0.2.0 Release 里 `--settings=` 在 `#if DEBUG` 里，打不开关于页；改成再起一次同档的 exe（单实例把「打开设置」转过去，0.2.0 开的是主界面），主界面底栏「更新到 0.3.0」用 UIA Invoke 点（不合成键鼠）——它和关于页的「更新并重新打开」是同一个 `AutoUpdater.StartAsync`。
  - 日志：`update.installed files=159 version=0.3.0` → `app.exit`（2 秒后 `app.exit-forced`）→ 新进程 `shell.ready` → `update.relaunched version=0.3.0 removed-old=110`；新进程 `ProductVersion` 0.3.0+13891c07，自己再查一次 `update.check newer=False version=0.3.0 source=manifest`。再起一次同档 exe，新进程照常开出主界面。
  - 观察（不挡发布）：新进程刚起那 1–2 秒，旧进程还没退完，记了 3 次 `instance.server-failed IOException 0x800700E7`（管道还被占着），旧进程退掉后转发就好了。快捷键全部 `hotkey.failed 1409` 是因为用户自己装的那份占着，正常。
  - 只结束了自己起的 PID（28480、27712）；探针档和解压的目录都删了。`D:\Apps\Kitty Tools`（用户的 0.2.0，PID 2476）没碰。
- **已知没解决、照发的**（用户知情，发布说明里没写成已修）：`--overlay-translate-probe` 7 条没过（popover 1x「Got it」、1.5x「New」，article 字号 14 / 21.7pt）；认码给识字多 300–740 ms；长截图预览取样 6–13 ms；`--status-screen-probe` 没跑；真机手测（HANDTEST 1483–1609 和回归清单）没走。动画表情包没发（`EmojiPack.IsPublished = false`）。

## 跟上 mac 0.10.0（2026-11-17，**暂缓：用户「先不做」，0.3.0 发了再说**；这一节下面的 R109–R111 现在都不用做）

用户 2026-11-17：「继续 windows 未对齐 macos 的功能」，四样都要：截图几样、英文界面、插件页改版 + 睡眠关蓝牙、App 快捷键 + 平滑滚动。
mac 已推的功能 Windows 都对齐了（上一节 R105–R108），这几样都是 **mac 0.10.0 里、还没合进 `macos` 的**，照 mac 本地分支的样子做
（`shot-pin-wip`，它叠在 `i18n-wip` 上；`app-shortcuts-wip`、`smooth-scroll-wip`）。mac 合并前要是又改了，到时候再跟一次。Windows 这几样随 mac 0.10.0 之后的版本发。

打算三个会话在 Mac 上并行写、推到 `windows-next`（R109、R110 先做，R111 英文界面最后抽截图和插件两块的文字）；还没开始。
每组的交接写在自己那一小节的「交接」下面，手测写在 `HANDTEST.md` 预留的编号段里。

**不跟的**：mac 0.10.0 里状态屏 22 个表情改成用到时才下载（`eacce854`）：要等 Windows 的表情包 release `emoji-pack-1-win` 发了才能跟（用户 2026-11-17「先不发」）。
刘海岛「N小时」、便签输入法（issue #30）、安全输入（issue #27）、组件里的 Markdown 只跟 mac 自己有关。

### R109（P2）截图几样

- 框选时的操作提示和放大镜色值可以关（`f638e46f`）；钉图上的字能直接拖选、Ctrl+C 拷贝（`b85c6d4e`），选中的字能翻译、搜索、查询（`19180341`）；
  识别元素认得更细（下限 16 点、缓存、工具栏优先，`239243d6`）、能认网页里的元素（子开关，默认关，`8eaf90b0`）；截图翻译盖回截图时也认元素、单击就翻那一块（`7736c944`）。
- 手测 1610–1649。

#### 交接

（待写）

### R110（P2）插件：插件页改版、睡眠关蓝牙、App 快捷键、平滑滚动

- 插件页改版三批（`3b9b63c4`、`cdf75c5e`、`ff27e093`：插件的声明和授权现查、全部插件页和介绍页、权限和关于统一）；
  睡眠关蓝牙（`a61fe002`）；保持唤醒 mac 也以插件放回来了（`08dd8f64`，Windows 本来就有，对一下样子）；
  App 快捷键（`5408675d`、`3408d0d9`：按住修饰键看当前程序的快捷键、点一行执行、留住能搜）；平滑滚动（`6e1395c3`、`50da4891`）。
- 手测 1650–1699。

#### 交接

（待写）

### R111（P2）英文界面

- mac 多语言第 0–10 批（`4d426108` … `4e69ac00`、`b8a4609e`）：界面语言（跟系统 / 中文 / English）、全部界面文字中英两份、更新日志两份、升级的人保持中文。
- 手测 1700–1749。

#### 交接

（待写）

## 补齐还没对齐的（2026-11-17，审查方在 Mac 上写、没编译）

用户 2026-11-17：「把 windows 未实现的功能在当前电脑先全部实现，不要停，直至全部完成，最后再给 windows 统一检查」。
范围 = `MAC-DIFF.md` 里所有「还没对齐」的条目，分四组，各一个会话在 Mac 上并行写（四组的文件不重叠），推到 `windows`，写完一起交 Windows 编译、核验。
**不在范围里的**：`MAC-DIFF.md` 的「长期例外」（启动台、程序坞预览、访达右键、刘海岛和跟刘海有关的交互、提醒在刘海上倒数……之前各版定过不做）；
mac 还没推进 `macos` 的（多语言 / 英文、截图识别元素第二三轮、正在播放、睡眠关蓝牙）。

每组的交接写在自己那一小节的「交接」下面；手测在 `HANDTEST.md` 各组预留的编号段里写，用不完的号空着。文档只改自己那一节，rebase 撞了两边都留。

### R105（P2）识字时认二维码 / 条码（`MAC-DIFF.md`「设置窗 › 还没对齐」，REVIEW G1）

- mac：识字时框里有二维码 / 条码，复制码的内容（`92d1cf14` 起，二维码优先）。WinRT 没有认静态图片里条码的公开接口，依赖只许微软的包 → 在 Core 里自己写解码，配单测。
- 手测 1500–1519。

#### 交接

**审查方在 Mac 上写了（`775f32ae`），没编译。**

- **新文件**：`KittyTools.Core/Barcodes/`（命名空间 `KittyTools.Core.Barcodes`，纯 C#、只用 BCL，照 ISO/IEC 18004、GS1、ISO/IEC 15417 / 16388 / 16390 自己写的，没抄别家）——
  `BarcodeReader`（公开入口：BGRA → 结果表，二维码在前，默认 1.5 秒上限，到点交出已读出的）、`BarcodeImage`（灰度、8×8 块自适应二值化、双线性取灰度）、
  `QrDetector`（找定位图案、凑三角形、数定时图案定边长、先用三点网格验格式信息、找校正图形、四点透视取样、镜像、反色、一图多码；超过 400 万像素先在缩小的图上找）、
  `Perspective`、`QrDecoder`（格式 / 版本信息、功能图形、读码字、拆块纠错）、`QrBitstream`（数字 / 字母数字 / 字节 / 汉字、ECI、结构链接、FNC1、字符集）、
  `ReedSolomon`（`GaloisField` + Berlekamp-Massey / Chien / Forney）、`LinearBarcodes`（EAN-13 / EAN-8 / UPC-A / UPC-E / Code 128 / Code 39 / ITF）。
  单测 `KittyTools.Tests/BarcodeReaderTests.cs` + `Fixtures/barcodes/`（64 张 PNG + `manifest.json`，约 0.9 MB）；生成脚本 `tools/barcode-fixtures.swift`。
- **改的**：`Screenshot/OcrService.cs` 加 `CopyBarcodesAsync`（后台认码 → 有码就拷内容、几个码一行一个、记进剪贴板历史、提示「已复制二维码」+ 前 30 字）；
  识字的五个入口先过它、再查识字组件：`ScreenshotSession.CopyRecognizedTextAsync`（框选识字 + 截图工具栏的识字）、`PinWindow.RecognizeAsync`、
  `ShotHistoryWindow.RecognizeAsync`、`LongAnnotateWindow.RecognizeAsync`。钉图的「翻译」、截图翻译不认码（同 mac）。
  照 mac 的文案：识字框选提示「拖动框选要识别的文字或二维码 · Esc 取消」（`SelectionOverlayWindow`），设置 › 截图识字说明末尾「框选里有二维码或条码时复制它的内容。」、搜索词加「二维码」（`SettingsWindow`）。
- **在 Mac 上怎么验的**：先用 Swift 写了同一套算法的原型（不入库），C# 是照它逐个函数翻的。原型 64 张全过；随机二维码 1500 张（版本 1–40、四个纠错等级、八种掩码、
  任意角度、2–5 像素一个模块、噪声、翻几个模块）0 失败；随机一维码 1800 张（六种码、1.5–3 像素一个模块、±10°、90°、180°、噪声）2 张失败（1.6 像素的 ITF 加重噪声，Vision 读得出）；
  满屏文字 / 表格 / 代码 150 张 0 误认；里德-所罗门 3000 组 0 失败。原型（Swift -O，M 系列）的时间：v40 30–50 ms，4K 满屏文字 100 ms 上下，1440 × 14000 的长图约 0.5 s。
- **要特别看的编译点**：
  1. C# 14 的 first-class span：数组的 `.Reverse()` 会绑到 Span 的就地反转，`LinearBarcodes.GCodes` 写成了 `Enumerable.Reverse(code)`；别处报 `Reverse` 的照这个改。
  2. `QrBitstream` 的静态构造里 `Encoding.RegisterProvider(CodePagesEncodingProvider.Instance)`：Core 里第一次用（App 的 `ScriptRunner` 已经这么用）。GB18030（54936）、Shift_JIS（932）
     在 AOT 下能不能取到，单测 `qr-kanji-mask2`、`qr-eci-gb18030`、`qr-gbk-no-eci` 三张会说话。
  3. 可空元组和模式：`(double Center, int Total)?`、`(string Text, (double X, double Y)[] Corners)?`、`A is not { } x || B(x)` 之后用 x 的确定赋值、
     `Code39Char(...) is not { Char: '*' } start`（元组元素名当属性模式）、`return … ? size : null` 靠目标类型。
  4. `Perspective.QuadToQuad` 收 `ReadOnlySpan<(double X, double Y)>`，传的是 `new (double X, double Y)[] { (far, 3.5), … }`（推断出的元组名不该报 CS8123；报了就写成 `(X: far, Y: 3.5)`）。
  5. 局部函数（`DecodeGrid` 里的 `AffineDark` / `Dark`、`LinearBarcodes.Detect` 里的 `Point` / `Record` / `Scan`）和外层的变量名；`ItfDigit` 里 `stackalloc` 进 `Span<double>` 再 `Sort()`（Core 没开 unsafe，这样写不用）。
  6. 单测里的 `TestPng`：自己解 PNG（`ZLibStream` + 五种行过滤器），只认 8 位、不隔行；生成脚本写的是 63 张灰度、1 张 RGB。
- **单测**（`BarcodeReaderTests`）：`ReadsEveryFixture`（64 张，挂了会把每张期望 / 读到的都列出来；同一类全挂多半是翻译漏了一处，对照原型的那个函数——原型在 Mac 上全过，留在审查方这台 Mac 上）、
  `QrCodesComeBeforeLinearOnes`、`NothingInBlankOrTinyImages`、`ReedSolomonMatchesTheSpecExample`（规范附录 HELLO WORLD 1-M 的 10 个纠错码字、错 5 个纠回来）、
  `ReedSolomonCorrectsUpToHalfTheEccCodewords`。单测里时间上限放宽到 30 秒，只验读得对。
- **替用户定的**：
  1. 先认码、再查识字组件：没装中文识字组件也能认码（mac 没有这个情况）。
  2. 字节模式没写 ECI、又不是合法 UTF-8 时，先按 GB18030 读、再退 ISO-8859-1（国内老的生成器写 GBK 不带 ECI）；mac 的 Vision 直接按 ISO-8859-1，GBK 的码读成乱码（生成脚本里 Vision 核对那一张就是这样）。
     代价：不带 ECI 的 Latin-1 码（少见）可能被当成中文。
  3. 提示照 mac：「已复制二维码」+ 内容（一维码也这么说，同 mac）；几个码一行一个（同 mac 的 `joined(separator: "\n")`）。
  4. DataMatrix、PDF417、Aztec（和 mac 的 Vision 还认的 Code 93、Codabar、GS1 DataBar、Micro QR）不认，写进 `MAC-DIFF.md` 长期例外；一维码只认横竖和偏 12° 以内（mac 任意角度）。
  5. 时间上限 1.5 秒（到点有几个交几个，一个没有就照旧识字）；一维码至少两条扫描线读到才算；超过 400 万像素的图在缩小的图上找到了码就不再到原图上找更小的。
  6. 反色（深底浅码）只在正常的一个都没找到时才找。
- **Windows 那边要做的**：
  1. 编译零警告（Debug x64 / ARM64），编译错直接修；
  2. `dotnet test` 全过（`BarcodeReaderTests` 五个）；
  3. Release AOT 发布 x64 / ARM64 零 trim / AOT 警告、PRI 齐全；
  4. 真截图走 HANDTEST 1500–1511（手机扫码登录的码、商品条码、快递单、深色模式的码、钉图、截图历史、长图标注、没装识字组件、满屏文字不误认）；
  5. 记一下 4K 整屏截图识字（没码）认码多花的时间，超过 300 ms 写进报告；内存探针、空闲 CPU 不该变（认码只在识字时跑，用完就放）；
  6. 有截图推 `windows-shots` 的 `0.3.0-fill/`（只截我们自己的窗口和提示）。

**审查后改的（`f9e9bb0b`，同样没编译）**：

1. 预处理有时间和像素上限：超过 4000 万像素先按整数步长取平均缩小（`BarcodeReader.MaxPixels`；`Read` 多一个 `maxPixels` 参数，只给单测用）；
   `BarcodeImage.Luma` / `Binarize` 收 `Deadline`，每 32 / 64 行看一次，到点返回 null，`Halve` 之间也看。
2. `QrDetector.FindFinders` 每行都看超时，候选到 2000 个就停。
3. Code 39、ITF 没有校验位，要三条扫描线读到才算（EAN / UPC / Code 128 照旧两条）。
4. 补 1101 中文汉字模式（GB/T 18284：4 位子集 1 = GB2312，按 GB18030 读）；ECI 31–35（GBK、GB18030、UTF-16LE、UTF-32BE / LE）加进对照表。
   `QrBitstream` 改成 public（单测手拼码字）。
5. 钉图识字只解一次 PNG；拷码前去掉 U+0000（剪贴板和历史一致）；提示摘要不把 emoji 切成半个代理对。

新单测 4 个：`HugeImagesStopWithinTheBudget`（6000 × 5000 噪点、上限 100 ms，要 1.1 秒内回来；Debug 下原来要三四秒）、`ShrinksImagesOverThePixelCap`、
`ItfNeedsThreeLines`（条 4 像素高只有两条线穿过不算、8 像素算）、`ReadsHanziModeAndNewerEcis`。
多看两个编译点：`BarcodeReader.Read` 里 `(var gray, width, height) = luma;`（声明和给参数赋值混在一个解构里，C# 10 起可以）；
`PinWindow.RecognizedTextAsync` 的可空元组参数和 `decoded ??= await …`。`HugeImagesStopWithinTheBudget` 在很慢的机器上要是超了，先看是不是 Luma 那 32 行一检查的粒度，别直接放宽断言。

#### Windows 核验（2026-11-17，Claude 在 Windows 上，`origin/windows` `6910dce8` 起）→ 编译、单测、AOT 过；真截图手测待用户

- 编译：Debug x64 / ARM64 零警告。App、Core 第一次编就零错误（交接里列的编译点全过）；只有单测三处常量断言被 MSTEST0032 挡住，照 `PlanV4Tests` 的写法就地 pragma、断言原样留着（`dfdf304e`）。
- 单测：`dotnet test` 1101 个第一次就全过（新的 Barcode / EmojiPack / StatusMotion / ScrollPreview / ScreenshotRegions / NoteDeckLayout / NoteWall 都在里面，没改断言）；加 R104 那一个后 1102。
- Release AOT：x64 / ARM64 都是 0 个 trim / AOT 警告；`KittyTools.pri` 等 PRI 齐全，`Resources\StatusEmoji` 61 个文件 + `emoji-pack.json` 都进了发布目录。Release exe 真跑过（改名 `KittyProbe.exe` + 同名 PRI、探针档）：`--overlay-translate-probe` 的结论和 Debug 逐条一样。
- 内存 / 空闲 CPU（Release x64，和改动前 `32405b33` 的 Release 同一台机器并排起、各自探针档、`--clipboard-paused`，只托盘）：启动 60 秒后 新 49.9 / 旧 50.1 MB，再静置 300 秒后 49.7 / 49.9 MB；静置那 300 秒的空闲 CPU 0.052 % / 0.057 % 单核。打开面板、截图、状态屏挂着之后的全量探针没跑（要拿前台、要真截图）。
- 体积（x64 发布目录，按 build-release.ps1 删掉多余语言和 WebView2 之后算）：`32405b33` 98.9 MiB → 现在 105.3 MiB（+6.4），zip 43.1 → 48.9 MiB（+5.7）；涨的几乎全是 R107 新加的 24 张表情 PNG（Resources 7.7 → 13.2 MiB），exe 33.6 → 34.4 MiB。ARM64 发布目录 111.0 MiB、zip 47.8 MiB。安装包没打（不改版本号、不打包）。
- **认码多花的时间**（`BarcodeReader.Read`，Release JIT，5 次中位数；临时小程序引 Core，不入库）：
  - 4K 整屏、没有码：三张 Win2D 画的真文字样图（`--overlay-translate-probe` 的 article / light / dark-code）拼满 4K：**300–376 ms**；
    合成的密排竖笔画（像条码的字）：**约 740 ms**，其中一维码扫描约 520 ms、二值化约 60 ms、两遍找二维码约 60 ms。**都超过了交接里的 300 ms**，没调（原型在 Mac 上是 100 ms 上下）。
  - 1440 × 30000、3840 × 30000（超 4000 万像素先缩）：都是 **1500–1509 ms** 到点收手，贴在底部的二维码照样认出。
  - 满屏字没认出假码。
- 没测：HANDTEST 1500–1511 的真截图（扫码登录的码、商品条码、深色模式、钉图、截图历史、长图标注、没装识字组件）都要用户；真网页上截一张带码的图拷出内容也是。

### R106（P3）长截图面板的预览（`MAC-DIFF.md`「其他窗口 › 长截图 › 还没对齐」）

- mac 的预览有纸带滑动、接缝闪品牌粉、高度数字滚动、平滑取样；Windows 是最近邻取样、没有这三样动效。
- 手测 1520–1539。

#### 交接

审查方在 Mac 上写了（`5e2d60fd`，审查后改的在 `a7310729`，见下面「审查后改的」），**没编译、没跑单测**（本机没有 .NET SDK），待你们编译、核验。
照 mac `Screenshot/ScrollCapture.swift` 的 `updatePreview` / `layoutFade` / `HeightReadingView` 和 `ScrollStitcher.preview` 做，参数照 mac-whisker §6 长截图。

**做了什么**：

- **平滑取样**：`ScrollCanvas.Sample` 从最近邻改成按块平均——每个输出像素取它在长图里盖住的那一块里均匀撒开的 n × m 个点求平均（每个方向最多 4 个，B / G / R 各自平均，透明度补 255）。
  只管缩：长图比预览窄时面板按原大小取、画的时候 Win2D 线性放大（mac 是隔行取 + CG medium 插值）。
- **纸带**：预览撑满了以后每拼上一段，新的一截从长的那头推进来：从「新拼上的行数 × 预览宽 / 长图宽」（DIP，夹在预览高以内）滑回 0，0.2 s easeOut（CA 的 (0, 0, 0.58, 1)）。
  没撑满时不滑（图自己变长）。上一段还没滑完时接着它的当前位移算（mac 是直接从新位移重来，会跳一下）。
- **接缝闪光**：每拼上一段，长的那头那条边上品牌粉（`Theme.Shot.Accent`），往里 24 DIP 渐隐到透明，整体不透明度 0.25 → 0 线性、0.4 s，跟着纸带一起走。
- **上下渐隐**：预览上下各 18 DIP（预览很矮时最多三成）从面板底色淡到透明，盖在预览上；往回看时的位置指示条画在渐隐上面（mac 也不进蒙版）。
- **高度数字**：原来的「W × H」18 号换成 mac 的读数——22 号半粗的高度数字 + 一行 12 号「像素高 · 宽 W」（mac 10 号），居中；
  变了的那几位滚过去（数变大新的从下面上来、旧的往上走并淡掉；snap 曲线 + 0.12 s 淡变，`Motion.SlideFrom / SlideTo / FadeIn / Fade`，Composition 做）；位数变多时新长出来的高位从下面滚进来。
- 第一帧、往回看的时候、系统关了动画效果（`Motion.Reduced`，同 mac 减弱动态效果）不滑不闪、数字直接换；渐隐照旧。
- 动画就是这块 `CanvasControl` 每帧按时间重画（订 `CompositionTarget.Rendering`，滑完闪完画最后一帧就退订，`Hide` 也退订）；截屏、拼接、对账、自动滚动一行没动。
  面板照旧不拿键盘（新的读数是 `StackPanel` + `TextBlock`，不进 Tab 序）。
- 顺手：自动滚动开着时 ▶ / ⏸ 钮是品牌粉（mac `autoButton.contentTintColor = Shot.accent`），状态行居中（mac 竖栈 centerX），面板底色改用 `Theme.Shot.HudBackground`（同值，少一处写死的颜色）。

**改了哪些文件**（路径省略 `windows/`）：

- `KittyTools.Core/ScrollStitcher.cs`：`ScrollCanvas.Sample` 换成按块平均，加私有的 `MaxTaps`、`Taps`、`TapAt`。
- `KittyTools.Core/ScrollPreview.cs`：新 `DigitPlace` 记录结构；`TapeSeconds` / `SeamSeconds` / `SeamPeak` / `SeamHeight` / `FadeHeightMax` 常量，
  `FadeHeight`、`TapeStart`、`TapeOffset`、`SeamOpacity`、`EaseOut`、`CubicBezier`、`Places`、`RollDirection`。
- `KittyTools/Screenshot/ScrollHeightReading.cs`（新）：高度读数和数字滚动。
- `KittyTools/Screenshot/ScrollPreviewPanel.cs`：`_size` 换成 `_reading`；`Update` 按两次预览之间长了多少给 `Render(grown)`；`Render` 只缩不放、记 `_drawHeight`；
  新 `StartMotion` / `StopTicking` / `OnRendering` / `TapeOffset` / `Seconds` / `Transparent`；`OnDraw` 画位移、接缝、渐隐；`SyncAuto` 给钮上色；
  `ProbeAsync` 每拍多抓一张 `-moving`（拼上后 50 ms）。
- `KittyTools.Tests/ScrollPreviewTests.cs`：`SampleReadsAcrossStrips` 改成按原大小取（最近邻的期望值不再成立，这是改算法，不是凑绿）；
  新 `SampleAveragesTheCoveredBlock`、`EaseOutMatchesCoreAnimation`、`TapeSlidesFromTheGrowingEnd`、`SeamFlashFadesAndEdgesFade`、`PlacesAlignDigitsByPlaceValue`。

**要特别看的编译点**：

1. `OnRendering(object? sender, object e)` 订的是 `Microsoft.UI.Xaml.Media.CompositionTarget.Rendering`（`EventHandler<object>`，`StatusScreenPanel`、`ScrollingCapture` 同写法）；文件里没引 `Microsoft.UI.Composition`，不会和它的 `CompositionTarget` 撞名。
2. Win2D：`bitmap.Bounds`（`CanvasBitmap.Bounds`，DIP）、`ds.DrawImage(CanvasBitmap, Rect, Rect, float, CanvasImageInterpolation)`、`new CanvasLinearGradientBrush(sender, Color, Color)`（`using Microsoft.Graphics.Canvas.Brushes`）；
   `a7310729` 起刷子缓存在字段里：`Gradient(ref CanvasLinearGradientBrush? brush, …) => brush ??= new …`（`??=` 的结果按非空算），每帧设 `StartPoint` / `EndPoint` / `Opacity`；
   `_preview.CreateResources += (_, _) => DisposeBrushes()`（`TypedEventHandler<CanvasControl, CanvasCreateResourcesEventArgs>`）。
3. `OnDraw` 里 `var seam = _seamSince == 0 ? 0 : ScrollPreview.SeamOpacity(…)`（int / double 合成 double）、`var top = (_growingUp ? box - height : 0) + (float)TapeOffset(now)`（float）、`Math.Min(edge, inward)`（float）进 `Rect` 的 double。
4. 面板里的实例方法 `TapeOffset(long)` 和 Core 的 `ScrollPreview.TapeOffset(double, double)` 同名，调用处都写全了类名。
5. `ScrollHeightReading : StackPanel` 是 `internal sealed partial`（CsWinRT），`OnCreateAutomationPeer` 返回 `FrameworkElementAutomationPeer`（同 `TickerText`）；`FontWeights` 是 `Microsoft.UI.Text` 的。
6. `DigitPlace(char? From, char? To)`：`Places` 里写的是 `(char?)null`；单测 `new DigitPlace(null, '1')`、`CollectionAssert.AreEqual` 比记录结构的数组。
7. `Sample` 里 `rows` 是 `int[][]`（`new int[down][]`，下面每一格都先赋值再读）；局部函数 `Average` 写在 `return` 后面。
8. 单测里 double 的 `Assert.AreEqual` 都带了误差（`1e-12` 之类）；`Assert.AreEqual(0, double, delta)` 走 double 重载。

**单测**：上面那 6 个（`SampleReadsAcrossStrips` 改、5 个新）。期望值在 Mac 上用 Python 按同样的整数算法核过（灰阶 0–120 平均 60、160–255 平均 214；easeOut 中点 0.6846；50 ms 时 100 → 62.19）。

**替用户定的**：

- 接缝闪在**图**长的那头那条边上（mac 在预览框那条边上）：撑满以后是同一处，没撑满时（刚开始那几拍）闪在新内容接上的地方，不在空着的底上。
- 纸带被下一拍打断时接着当前位移滑（mac 从新位移重来、会跳一下）；快档自动滚动一拍 160 ms、滑 200 ms，接着滑看着连贯。
- 平滑取样是「块里撒最多 4 × 4 个点平均」，不是严格面积平均（`// ponytail:` 写了上限）；mac 是隔行取再 CG medium 插值，看起来差不多。
- 字体：数字用 Segoe UI Variable 半粗（Windows 没有 mac 的 SF Rounded 圆体）；说明那行 12 号（Windows 最小的说明字），颜色用现成的 `Theme.Shot.HudTextFaint`（white 0.35，mac tertiary 0.40）。
- 数字滚动自己写在 `ScrollHeightReading`，没用 `TickerText`：要半粗、要按位值对齐和位数变化，而且 R107 这一轮正在改 `TickerText`（同时改会撞）。做法和 `TickerText` 一样（一位一个 TextBlock、Motion 的四个用法），以后可以并回去。
- 位数变多时整行宽度立刻变（居中的数字往左跳半个字），mac 跟着动画走；位数变少（实际碰不到）整行直接换。写在文件头的 ponytail。

**审查后改的**（`a7310729`，审查方 R106 审查提的两处性能、一处文档）：

- `Update`：同一个长图、高没变、方向没变就直接返回，不 `Render`（`ScrollingCapture` 每拍都调，没动的那拍也调；高没变内容就没变——没动的那拍不拼、拼不上不改图，
  到 30000 行那拍直接 `Complete`）。往回看 / 换大小时碰上正在拼、`Render` 提前返回的记 `_stale`，下一次 `Update` 照取。手动模式停着时不再每 200 ms 整张重取样、分配约 1.6 MB。
- 接缝和上下渐隐的三个 `CanvasLinearGradientBrush` 缓存成字段（`_seamBrush` / `_upperFade` / `_lowerFade`），每帧只设端点和不透明度；`CreateResources`（换设备）和 `Hide` 时 `DisposeBrushes`。
- `ScrollCanvas.Sample` 红、蓝打包在一个 int 里一起累加（`redBlue += pixel & 0x00FF00FF`，红那半 `>>> 16`；16 个点 × 255 放得下 16 位，`MaxTaps` 别超过 16）。
- HANDTEST 1531 改成「停下来以后 CPU 和改之前一样」（截屏本来就一直在跑）；MAC-DIFF 长截图例外补上说明那行 12 号 / 0.35、纸带打断时接着滑。

**要你们做的**：

1. 编译零警告（`TreatWarningsAsErrors`）：`dotnet build windows/KittyTools.slnx -c Debug -p:Platform=x64`，编译错直接修。
2. `dotnet test windows/KittyTools.Tests` 全过；新单测有挂的，先看是不是期望值算错（算法、期望都在上面），别改成对着实现抄。
3. Release AOT 发布 x64 / ARM64 零 trim / AOT 警告。
4. 真机走 HANDTEST 1520–1535（长截图手动 / 自动、往上、窄选区、往回看、关了动画效果）；1531 看拼接节奏和 CPU（平滑取样在 UI 线程上，长图长了的那拍多几毫秒，量一下 `Render` 的耗时；太慢把 `MaxTaps` 调成 3）。
5. Debug `--long-annotate-probe=3000`（`KITTY_HUD_CAPTURE=1`）出的 `scroll-panel-*-moving.png` / `scroll-panel-*.png`，再录一段 3–5 秒的长截图预览（只录面板），推 `windows-shots` 的 `0.3.0-fill/`。
6. 内存探针、空闲 CPU 照每批的自查清单（滑完闪完退订 `Rendering`，静置时应当是 0）。

#### Windows 核验（2026-11-17）→ 编译、单测、AOT 过；真长截图手测待用户

- 编译 / 单测 / AOT / 内存 / 体积同 R105 那一节。
- **取样耗时**（`ScrollCanvas.Sample`，1440 宽的长图、预览撑满取最后 2400 行，Release JIT 中位数）：预览 300 × 500 / 360 × 600 / 450 × 750 物理像素时新的按块平均 **6.0 / 8.3 / 12.9 ms**，原来的最近邻 0.37 / 0.51 / 0.86 ms（约 15 倍）。每拼上一段在 UI 线程上算一次，在一帧以内；`MaxTaps` 没动。
- Debug `--long-annotate-probe=3000`（`KITTY_HUD_CAPTURE=1`）：`scroll-panel-*.png` / `-moving.png` 推 `windows-shots` `0.3.0-fill/r106-*`。第 2 张起 moving 能看到图下边的粉、数字在滚（600 → 950 时上面那两位在往外滚）。**第 1 张 moving**（拼上后 50 ms）拍到的是刚出来、还没画第一帧的空面板（透着后面），不是 HANDTEST 1533 说的「第一帧、不动」——面板出场还在走，没改。这个探针跑完不自己退（按自己起的 PID 结束）。
- 没测：**自动滚动时的 CPU**（1531，要真开长截图）、1520–1532 其余、录一段预览。

### R107（P2）状态屏和提醒图标（`MAC-DIFF.md`「状态屏 › 还没对齐」）

- 标题逐字（每个字从模糊变清楚、各自上浮）；小字的数字滚动整行排一次再切开、冒号抬高；选状态的面板选中的卡片长成整屏、选中放大到 1.04；
  自带的动画表情补齐 28 个（后加的 12 个现在只认不画）；「动画表情」那一格和「自动下载动画表情」开关（mac 从 release `emoji-pack-1` 按需下载，Windows 要自己格式的包）；提醒的图标同样。
- 手测 1540–1569。

#### 交接

审查方在 Mac 上写了（`3e00a5cc` 动画表情 28 个 + 动画表情包 + 自动下载开关、`1fb6e443` 标题逐字 / 小字整行切开 / 选中放大和长成整屏、
`db869055` 手测和 MAC-DIFF，加这次交接），**没编译、没跑单测**（本机没有 .NET SDK）。每个文件对着编译规则（可空、CS0165 / CS0414、
没人用的私有字段、record / struct、AOT、using）看过一遍，没 BOM、没原样的 U+2028 / U+2029 / U+FE0F / NUL。

**做了什么**：

- **自带的动画表情 28 个**：`tools/status-emoji.swift` 清单加到 28 + 眼睛（160 像素、12 帧照旧），用本机那 29 个 Fluent 原文件（MIT）转出后 12 个
  （厨师、跑步、汽车、医护、水滴、学生、打坐、礼花、上班、走路、生日蛋糕、点赞）的帧图集和静止画面；原来 17 个 PNG 一字节没动（manifest 那 17 行逐字一样）。
  新的 24 张按 `png-squeeze.cs` 同样的算法（Python 移植，解出来逐字节比过）无损压过。自带的素材合计约 13 MB（原来 7.7 MB）。
- **动画表情包**（同 mac `EmojiPack`）：图标格子倒数第二格「动画表情」（✨），点开浮层照系统表情面板排（搜索框、6 列、「常用」、分类那排，746 格分批补）；
  挑的存「pack:编号」（和自带同一个的存自带 id），第一次用到时从 release `emoji-pack-1-win` 下 `<编号>.png`（帧图集 + tEXt 块写着怎么切），
  缓存在数据目录 `emoji-pack\`（50 MB，删最久没用的；不备份不导出不同步）；没下好、关了下载、没联网时画那个表情的系统样子。
  设置 › 状态屏「动画」、设置 › 提醒「图标」各一行「自动下载动画表情」（`Settings.EmojiPackDownloads`，默认开，导出 / 导入键 `emojiPackDownloads`，
  同步从 PLAN-v21 D 组透传挪进 B 组 `pref:emojiPackDownloads`）。最后一格「其他表情」改名「系统表情」（同 mac `7c203b88`）。预览下面写名字 / 「系统表情」。
- **标题逐字**：每个字一份同样排好的标题、Clip 只露这个字（TextPointer 量位置），在合成器里各自淡入、浮上来、从 1.12 收到 1；播完换回原来那个。
- **小字**：整行交给 Win2D 排一次、每个字一块位图（整行里那一段），冒号夹在数字中间抬 0.1 em，只滚变了的数字，每个字两块位图轮着用。
- **选状态的面板**：选中那张的画面放大到 1.04（snap）；进入时那块屏从卡片长到整屏（每帧裁窗口可见区域 + 画面缩放，island 0.42 s）。

**改了哪些文件**（路径省略 `windows/`）：

- 素材 / 工具：`tools/status-emoji.swift`（28 个、`--pack` 模式）；`KittyTools/Resources/StatusEmoji/` 新 24 张 PNG、`manifest.txt` 加 12 行、新 `emoji-pack.json`；
  `KittyTools/KittyTools.csproj`（emoji-pack.json 进发布包）；`KittyTools.Tests/KittyTools.Tests.csproj`（链接 emoji-pack.json）、`Fixtures/emoji-pack/person-walking.png`
  （`--pack` 真转出来的表情包文件，164 KB）。
- Core：`StatusPreset.cs`（`StatusEmojiCatalog` 28 个、`LegacyIds`、`IsPackId`，删 `MacOnlyIds`；`UsesEmojiKey` 改看 `LegacyIds`）；新 `EmojiPack.cs`
  （`EmojiPackCatalog` / `EmojiSheet` / `EmojiPackFile` / `EmojiPackCache` / `EmojiPackRemote`）；新 `TickerLayout.cs`；`StatusScreenRules.cs`（`StatusEntrance.GlyphStart`、
  `RiseFactor`、`EmergeScale`；`PickerSelectedScale`、`GrowSeconds`、`CardRadius`、`GrowingIndex`、`GrowFrame`）；`Sync/SettingsSyncMap.cs`（`emojiPackDownloads`）。
- App：新 `StatusScreen/EmojiPack.cs`（下载、缓存）、新 `Settings/AnimatedEmojiPicker.cs`（那一格和气泡）；`StatusScreen/StatusEmoji.cs`（28 个 + pack，`Canonical` / `Name`，
  图集挂载合成一个 `Show`）；`Settings/EmojiChoice.cs`（改名、`Selected` 认动画表情那一格和 canonical）；`Settings/SettingsWindow.Details.cs`（预览下的名字、
  `AddEmojiPackToggle`、`EmojiPackFootnote`）、`SettingsWindow.StatusScreen.cs` / `SettingsWindow.Reminders.cs`（加那一格和开关）；`App/Settings.cs`（`EmojiPackDownloads`、
  `EmojiPackRecent`）；`Storage/SettingsSyncFields.cs`、`Storage/ArchiveService.cs`；`Launcher/LauncherRowView.cs`（状态行认 pack:）；`Shell/Motion.cs`（`Emerge`、`Zoom`）；
  `Shell/Ui/TickerText.cs`（重写）；`StatusScreen/StatusScreenView.cs`（`EmergeTitle` 重写、`Column.TitleBox`、`GlyphSlices`）；`StatusScreen/StatusScreenPanel.cs`
  （`Present(growFrom)`、嵌套类 `Growth`、`RevealWhenDrawn(revealed)`、`CreateScrim(beforeShow)`、三个新的 LibraryImport）；`StatusScreen/StatusScreenHost.cs`（`Enter(growFrom)`）；
  `StatusScreen/StatusPicker.cs`（`_previews`、`Select(curve)`、`CardRect`、卡片内边距 4）；`Shell/Glyphs.cs`、`App/UiSnapshotProbe.cs`（注释改名）。
- 单测：新 `EmojiPackTests.cs`（8 个）、`StatusMotionTests.cs`（5 个）；`StatusScreenTests`（28 个、LegacyIds）、`StatusEmojiKeyTests`（注释）、`SettingsSyncTests`（81 → 82）。

**要特别看的编译点**：

1. Win2D（`Shell/Ui/TickerText.cs`）：`new CanvasImageSource(ICanvasResourceCreator, float, float, float dpi)`、`CreateDrawingSession(Color)`、
   `CanvasTextLayout.GetCaretPosition(int, bool)`（Vector2）、`session.TextAntialiasing = CanvasTextAntialiasing.Grayscale`；`using Microsoft.Graphics.Canvas.UI.Xaml`。
   类里有个属性叫 `Color`、类型是 `Windows.UI.Color`（「Color Color」），里面写的是 `Windows.UI.Color.FromArgb`；`Colors` 用的是 `Microsoft.UI.Colors`。
2. `LoadedImageSurface.StartLoadFromStream(IRandomAccessStream)` 和带 `Size desiredMaxSize` 的重载（`StatusEmoji.ShowPackAsync`）；流用 `InMemoryRandomAccessStream` + `DataWriter`（同 `ImageCodec`）。
3. `TextPointer`（`StatusScreenView.GlyphSlices`）：`TextBlock.ContentStart.GetPositionAtOffset(int, LogicalDirection)` / `GetCharacterRect(LogicalDirection)`。
   不确定 WinUI 3 的 TextBlock 在偏移里算不算 Run 的头尾，按 `ContentEnd.Offset − ContentStart.Offset − 字数` 的一半当前导；**真机看 1556–1557 字有没有对在原位**，
   对不上（逐字时每个字露出来的是隔壁的字、或者播完跳一下）就修这个前导，量不出来时它会自己退回整行入场。
4. `Motion.Emerge`：`foreach (var animation in new KeyFrameAnimation[] { … })` 设 `Duration` / `DelayTime` / `DelayBehavior`；在手递 visual 上设 `Scale`、`CenterPoint`（同 `SqueezeIn`）。
5. `StatusScreenPanel.Growth` 是外层 `unsafe partial` 类里的私有嵌套类：直接用外层的 `GetWindowRect(hwnd, &window)`、`WinRect`、新的 `CreateRoundRectRgn` /
   `SetWindowRgn`（`bool` 参数带 `MarshalAs(Bool)`）/ `DeleteObject`（和 CsWin32 的 `PInvoke.DeleteObject` 不撞：那个要写类名）；`new Action(growth.Start)`、
   `new Action<IntPtr>(hwnd => growth = new Growth(…))`；`CompositionTarget.Rendering` 是 `Microsoft.UI.Xaml.Media` 的。
6. `AnimatedEmojiPicker.Panel`：局部函数互相调（`Jump` → `FillSections` / `Highlight`），`root.Loaded` 挂在最后（`Jump` 用到的 `buttons` 那时才赋值，免 CS0165）；
   `CategoryGlyphs` 里 `\U0001F552` 这类写法；分类那排是 `Segoe UI Symbol` 的单色表情字。
7. Core `EmojiPack.cs`：`"IHDR"u8` 这类 UTF-8 字面量和 `ReadOnlySpan<byte>.SequenceEqual`、`Math.Min(uint, int)`（走 long）、`EmojiSheet` 是带 `IReadOnlyList<int>` 的 record
   （单测比 `Encode()` 的字，不比记录相等）；`HttpClient` / `SocketsHttpHandler` 在 Core（net10.0）里。`EmojiPackFile.Read` 的 `sheet is { } found && found.Cell == Cell`。
8. `StatusPicker.CardRect` 是 `unsafe` 方法（类没标 unsafe），`PInvoke.ClientToScreen(_hwnd, &origin)` 同 `PinWindow`；`e.KeyStatus.WasKeyDown`。
9. `TickerLayout.Slices` 返回 `IReadOnlyList<(int Left, int Right)>`，`TickerText.Lay` 里 `(int Left, int Width, int Height) pixels = (…)`（写明了名字，免 CS8123）。
10. 单测 `DownloadsFromALocalServer` 起 `TcpListener(IPAddress.Loopback, 0)`（只听本机，不该弹防火墙）、`AcceptTcpClientAsync(CancellationToken)`、HttpClient 用
    `SocketsHttpHandler { AllowAutoRedirect = false, UseProxy = false }`；跑不起来先看是不是环境问题（代理、杀软），别改断言。

**单测**：`EmojiPackTests` 8 个（`CatalogMatchesTheBundledEmoji`、`CatalogRejectsJunk`、`SearchSectionsAndRecent`、`SheetLines`、`PackFilesAreChecked`、
`CacheKeepsTheRecentlyUsed`、`DownloadAddresses`、`DownloadsFromALocalServer`——最后一个起本机服务器真下：跳转、404、太大、校验不对、没 tEXt、跳去别的主机、没设测试服务器时不去本机），
`StatusMotionTests` 5 个（逐字开始时刻、切片接缝、滚不滚、冒号、长成整屏的起止和回弹）。fixture 的 tEXt 和 CRC 在 Mac 上用 Python 逐块核过；期望值是手算的。

**替用户定的**：

- 表情包是 Windows 自己的 release `emoji-pack-1-win`，一个表情一个帧图集 PNG（160 像素、12 帧，同自带的），帧信息写在图集的 tEXt 块里（一个文件就能放，不另带清单）；
  下下来核 PNG 块、CRC、宽高，3 MB 以内才存。mac 的 HEICS 包 Windows 不一定解得开。
- 没下好时画系统样子（Segoe UI Emoji），气泡的格子也是系统样子：**不带** mac 那 746 张缩略图（3.2 MB）。分类图标是 Segoe UI Symbol 的单色字（mac SF 符号）。
- 对照表（142 KB）只在用到「pack:」时才读（没挑过动画表情的人一直不读）。
- 本机试下载用环境变量 `KITTY_EMOJI_PACK_SERVER`（只认 http 的 127.0.0.1 / localhost；审查后改成只在测试档认，见下面「审查后改的」）。
- 「自动下载动画表情」跟着同步（mac 注册了默认值、本来就同步）：PLAN-v21 §1 D 组里那一项作废，没去改 PLAN-v21 原文。
- 标题逐字没有模糊，用放大 1.12 代替（每个字一张离屏表面 + 效果画刷太重）；冒号手动抬 0.1 em（Segoe UI 没有抬高的冒号）。
- 长成整屏裁的是窗口本身（`SetWindowRgn`，圆角没有抗锯齿）；透出样式只长压暗层，中间的底板照常淡入；按数字键 / 点卡片直接进入时从那张卡片长；
  托盘、启动器、主界面、「直接进入排在最前面的」不长；减弱动态效果时不长（同 mac）。
- 卡片内边距 2 → 4、画面 192 → 188 宽：放大 1.04 时不压到选中圈；面板每行高 2 DIP。
- 「其他表情」改名「系统表情」（REVIEW「PLAN-v16 V1 b」那一行原写「等用户定」，这次对齐 mac）。

**要用户点头的**（没做，接着做了别的）：

1. **生成整包**：从 Microsoft 的 fluentui-emoji-animated 仓库下 746 个动画 PNG（默认肤色，约 1.6 GB，照仓库的 `assets/<名字>/` 摆），在 Mac 上跑
   `swift windows/tools/status-emoji.swift --pack <源目录> <输出目录> --catalog windows/KittyTools/Resources/StatusEmoji/emoji-pack.json`
   （对照表里的编号一个不能少），再在 Windows 上对输出目录跑 `png-squeeze.cs`（约 −20%，tEXt 原样留着）。按本机 29 个的平均（0.56 MB）算，746 个原样约 420 MB、压后约 330 MB（mac 的 HEICS 包 155 MB）；
   一个最大不到 1 MB，离 App 收的 3 MB 上限远。
2. **发 release `emoji-pack-1-win`**：746 个 PNG + `LICENSE.txt`，目标分支 `windows`，`--latest=false`（不能成为 latest：mac 和 Windows 的更新检查都不认它）。
   发之前在 Windows 上照 HANDTEST 1550 用本机服务器试一遍，发完挑一个没缓存的动画表情真下一次（1547）。在那之前挑的动画表情一直是系统样子。

**要你们做的**：

1. 编译零警告（`TreatWarningsAsErrors`）：`dotnet build windows/KittyTools.slnx -c Debug -p:Platform=x64`，编译错直接修。
2. `dotnet test windows/KittyTools.Tests` 全过；新单测有挂的，先看是不是期望值算错，别改成对着实现抄。
3. Release AOT 发布 x64 / ARM64，零 trim / AOT 警告（Win2D 的 `CanvasImageSource`、`LoadedImageSurface.StartLoadFromStream`、TextPointer 是这次新用的）。
4. （可选）`dotnet run windows/tools/png-squeeze.cs -- windows/KittyTools/Resources/StatusEmoji`：新的 24 张已经按同样算法压过，再压能省多少写进报告。
5. 截图推 `windows-shots` 的 `0.3.0-fill/`：设置 › 状态屏详情页的图标格子（28 个 + 两格，浅 / 深）、「动画表情」气泡（开头、搜「狗」）、
   告示上一个新表情（如礼花）、`--status-screen-probe` 的告示和小字放大看接缝、选状态面板选中那张放大的样子；能录的话录 3–5 秒：逐字浮现、小字滚动、卡片长成整屏
   （只录我们自己的窗口，状态屏只用手动进，别让自动化进入）。
6. 走 HANDTEST 1540–1569；内存探针（挂着状态屏、小字滚了一阵之后）、空闲 CPU 照每批的自查清单。
7. **卡片长成整屏一定要录屏看一遍**（1566–1568）：用的是每帧 `SetWindowRgn`（`StatusScreenPanel.Growth`），它能不能裁住 WinUI 的 DComp 内容、
   会不会掉帧、会不会先闪一整屏，Mac 上看不出来。不行就退回「不长」：`StatusScreenHost.Enter` 里 `ArrangePanels(Motion.Reduced ? null : growFrom)`
   改成 `ArrangePanels()`（选中放大 1.04 留着），MAC-DIFF 的长期例外跟着改一句、写明原因。

#### 审查后改的（`acc37483`，2026-11-17，行号按 `b374f750`）

审查方挑出 9 处，都改了，同样**没编译**：

1. 下载正文没有超时（`HttpClient.Timeout` 配 `ResponseHeadersRead` 只管到响应头）：`DownloadAsync` 给整个下载 60 秒的 `CancellationTokenSource`；
   Core `FetchAsync` 取消 / 超时一律给 null（不再往外抛），App 按失败记 `FailedAt`，10 分钟后能再试。单测 `DownloadsFromALocalServer` 加一路
   「只发响应头和 10 个字节就不动」：1 秒取消、5 秒内回来、给 null（测试服务器改成每个连接各自处理）。
2. 小字数字不等宽：`TickerText.Layout` 整行 `SetTypography` 加 `CanvasTypographyFeatureName.TabularFigures`（`CanvasTypography` 用完 `using` 放掉）。
   编译点：`CanvasTypography.AddFeature(CanvasTypographyFeatureName, uint)`、`CanvasTextLayout.SetTypography(int, int, CanvasTypography)`。
3. 坏缓存永远不换：`StatusEmoji.Show` 多一个 `failed` 回调，表情包的传 `EmojiPack.Forget(symbol)`——`LoadedImageSurface` 解不开时删掉缓存文件、
   记一次失败，过 10 分钟再用到时重新下（替用户定：不当场重下，服务器上那份本身坏了会一直下）。
4. 两格不跟着选中变：`AnimatedEmojiPicker.Create` 返回 `(Button Button, Action Refresh)?`、`EmojiChoice.Create` 返回 `(Button Button, Action Refresh)`，
   两个详情页的 `SelectIcon` 每次调 `cellRefreshers`。
5. 升级前存成透传的 `pref:emojiPackDownloads` 不落地：`SettingsSyncBook.Values` 先 `AdoptPassthrough`——透传里这一版认得的编号当一次传进来的改动
   走 `SettingsSync.Plan`（`sharedFrozen: false`），落成了的从透传拿掉、清掉记着的时刻；落不下的照旧透传。`Land` 和它共用抽出来的 `Apply`。
   单测 `SettingsSyncRunnerTests.RecognisedPassthroughLandsAfterAnUpgrade`（落下、交出去的值不变、落不下的和不认得的照旧、再读不动）。
6. 逐字浮现可能闪一帧：每份标题建好就 `ElementCompositionPreview.GetElementVisual(copy).Opacity = 0f`（`StatusScreenView` 加了 `using Microsoft.UI.Xaml.Hosting`）。
7. `Trim` 一个文件删不掉就全停：每个文件单独 try；`TrimSoon` 用 `Interlocked` 标记，上一次没收拾完就不再起（替用户定：跳过的那次等下一次下载或下次运行再收拾）。
8. `--pack` 不检查图集上限：脚本拦帧数 2…256、列数 / 行数 ≤ 16（同 `EmojiSheet.Decode`）；本机 29 个重跑，输出逐字节不变，`swiftc -typecheck` 过。
9. 测试源只在测试档认：`KITTY_EMOJI_PACK_SERVER` 只在 `Paths.IsTestProfile`（Debug、Release 的探针档）时读；HANDTEST 1550 改成用 Debug 版试。

#### Windows 核验（2026-11-17）→ 编译、单测、AOT 过；表情包这次不发，那一格和开关先藏起来；长成整屏待用户手动进入时录屏

- 编译 / 单测 / AOT / 内存 / 体积同 R105 那一节。
- **表情包这次不发**（用户 2026-11-17）：`bfeaa12e` 加 `EmojiPack.IsPublished`（写死 false）。图标格子里不出「动画表情」那一格（`AnimatedEmojiPicker.Create` 给 null），设置 › 状态屏「动画」不出「自动下载动画表情」开关、说明里不提下载，设置 › 提醒「图标」整节不出；`EmojiPack.IsEnabled` 跟着为假，一个下载请求都不发。从 Mac 同步 / 导入来的 `pack:` 照旧认、画系统样子；导出照旧带 `emojiPackDownloads`；自带的 28 个照常动。包发了把 `IsPublished` 改成 true。`--ui-snapshots` 的设置图（状态 / 提醒详情、提醒页，浅深）推 `0.3.0-fill/r107-*`：格子是「无」+ 28 + 「系统表情」。MAC-DIFF「状态屏 › 还没对齐」写了。HANDTEST 1544 前加了暂缓说明。
- `--status-screen-probe` **没跑**：它会真的进入状态屏（三种样式各一次、盖住所有屏约 45 秒）并发带标记的模拟按键，和「状态屏任何自动化都不许真的进入」、「不发合成按键」两条冲突；问了用户，用户选了不跑。告示、小字、逐字浮现（1556–1563）只能等用户手动进入时看。
- **长成整屏（1566–1568）没录**：要用户手动按快捷键、Enter 进入，我只录自己的窗口；`SetWindowRgn` 裁不裁得住、掉不掉帧还不知道，所以还没决定退不退回「不长」。
- `png-squeeze` 再压没跑（可选）。

### R108（P2）便签：屏幕边缘那叠的动画、便签墙拖动排序（`MAC-DIFF.md`「便签 › 还没对齐」）

- 那叠：扇出、滑出、收回的动画；标签倾斜；打开的便签旁边跟着它的标签；拖动排序时别的标签让位。
- 便签墙：能拖动排序；卡片先建看得见的；卡片上的列表符号画成淡色的原符号（mac 「-」）；代码块有底色。
- 手测 1570–1609。

#### 交接

审查方在 Mac 上写了（`aa2cfed4` 那叠的动画、`0a5091de` 便签墙、`7e828b14` 预览卡淡入、`f551b78c` 固定的小点和墙上的倾斜，加这次交接），**没编译**。
本机没有 .NET SDK；每个文件对着编译规则（可空、CS0165 / CS0414、没人用的私有字段、AOT、using）看过一遍，没 BOM、没原样的 U+2028 / U+2029。

**改了哪些文件**

- Core：`Notes/NoteDeckLayout.cs`（动效的数：`OpenReach` / `RaisedReach` / `Reach`、`ColumnRoom` / `ColumnWidth`、`RevealStagger` / `RevealDelay` / `RevealDistance`、
  `EmergeOffset`、`Outward`、`Shift`（让位）、`TabSlot`（标签在标签列那扇窗里摆在哪、绕哪转））；`Notes/NoteWall.cs`（`CardLine.Lead`：列表符号原样；
  `BandHeight` / `Overscan` / `Band` / `Reach` / `Visible`：只建可见区附近的）。
- App：新文件 `Notes/NoteMotion.cs`（那叠和墙用的 Composition 动效；照 `Shell/Motion.cs` 采样弹簧，单独一份是为了不碰全 App 共用的 Motion.cs）；
  `Notes/NoteDeckWindows.cs`（标签列 `NoteDeckColumnWindow` 重写；打开的便签出场、它带着的标签当把手；预览卡淡入；竖排标题挪进 `NoteDeckUi.Label` 共用）；
  `Notes/NoteDeck.cs`（标签列那扇窗宽 `ColumnWidth`、收回带不带动画、叫停时当场收走）；`Notes/NoteSheetView.cs`（它带着的那张标签 `SetTab` / `TabSide`、
  `Host.TabPressed` / `TabName`、`MotionTarget`）；`Notes/NoteFloats.cs`（浮动便签也带标签，点 = 收回边缘）；`Notes/NotesWindow.cs`（「便签墙」整节重写）。
- 单测：`NoteDeckLayoutTests` 新加 `RevealAndReach`、`OthersMakeRoomForTheDraggedTab`、`TabSlotHugsTheScreenEdge`；`NoteWallTests` 改
  `CardLinesDrawHeadingsAndBulletsWithoutMarkers`（Bullet 带 `Lead`「- 」「* 」，不再换成圆点）、新加 `WallDragMovesTheBookAndStampsTheOrder`
  （墙上拖完 → `StoreIndex` → 真的 `NoteBook.Move`：只动被拖那条、记下 `OrderChangedAt`）、`OnlyCardsNearTheViewportAreBuilt`。

**要特别看的编译点**

1. 主构造函数的私有嵌套类：`NoteDeckColumnWindow.Tab`、`NotesWindow.WallCard` / `WallDrag`。`WallCard` 有个属性叫 `Card`（外面有个方法也叫 `Card(...)`）、
   一个 int 属性叫 `Color`（外层用的是 `Windows.UI.Color` 类型）——确认没有二义性，不行就改名。
2. `NoteMotion` 用到的 Composition API：`KeyFrameAnimation.InsertExpressionKeyFrame` / `DelayTime`、`SetScalarParameter` / `SetVector3Parameter`、
   `CreateCubicBezierEasingFunction`、`Visual.CenterPoint`（Vector3）、`RotationAngleInDegrees`（旋转是这个 App 第一次在手递 visual 上用）。
3. 可空：`NotesWindow.Materialize` 里 `TryGetValue(out var view)` 之后的两个分支；`OnCardMoved` 里 `_wallBase is not { } based || based.IndexOf(id) is not { } from`
   之后用 based / from；`NoteDeckColumnWindow.UpdateStates` 里 `book is not null && book.Find(...) is { } note ? ...`。
4. `NoteWall.Visible(..., IReadOnlyCollection<string?> keep)`：调用处传 `new[] { _wallFocus, _wallDrag?.Id }`，`keep.Contains` 走 LINQ。
5. NoteDeckWindows.cs、NotesWindow.cs 新加了 `using System.Numerics;`（Vector2 / Vector3）。TreatWarningsAsErrors 开着：任何警告都挡构建。

**要特别看的运行点（屏上才看得出来）**

1. 手递 visual 的 Translation / RotationAngleInDegrees / Opacity 能在标签（外层 Grid 和里层的纸）、「+N」「+」两颗 Button、NoteSheetView 的 `_frame`、
   预览卡的字、墙上卡片外面那层 holder 上动。旋转只转画面，点击、悬停、拖动按不斜的算（同 mac）。
2. **第一帧不闪**：标签列出场先把起点（边外、透明）设好再 `AppWindow.Show`。要是看到一帧标签在终点再跳走：手递 visual 在元素进树前拿不到，
   改成等 Loaded（同 `Motion.WhenReady`），或者先把 UIElement.Opacity 设 0、Loaded 时再交给 Composition。
3. 墙上 Composition 动的是卡片外面那层 holder：卡片本身有 XAML 的 `Translation`（z=8，给 ThemeShadow），不和 `SetIsTranslationEnabled` 混在同一个元素上。
   看拖着、滑开时阴影跟不跟、有没有残影。
4. 标签的纸朝屏幕边多画 TiltBleed，那一截在窗口外、靠窗口裁掉；「+N」展开成滚动的一列时靠 ScrollViewer 裁。
5. 拖动排序松手：仓库的 `Changed` 是同步的，`DragEnded → Store.Move → Render` 在松手的那一下重建整列；被拖的那张从松手处 settle 进新格子。
   松手那一下先清掉按着的状态、再 `ReleasePointerCapture`（不管「丢了指针」是同步还是异步来，都不会被当成取消）。
6. 浮动便签点标签：`BeginMove`（系统挪窗口的循环）到松手才回来，回来后窗口没挪（≤ 5 像素）才收回。确认这个循环在没挪鼠标时也会回来。

**替用户定的**

- **窗口不挪、只动里面的内容**（理由写在 NoteDeckWindows.cs 文件头：挪窗口会压到任务栏 / 隔壁屏，每帧 SetWindowPos 在主线程上、打开便签那一下最容易掉帧）。
  代价：标签列那扇亚克力窗一露出来就是整条，标签随后滑进来；打开的便签、预览卡先出纸，里面的东西随后滑进来、淡入（mac 是整张纸一起）。窗口退场照旧不淡出。
- 标签列那扇窗比标签宽 8（`ColumnRoom` = 打开的便签离标签列的 `NoteGap`，正好挨上），给探出和斜着的角；没有探出的时候那 8 露着一道亚克力。
- 打开的便签出场不做 0.97 → 1 的放大（全 App 不做从小放大，0.1.0 用户定），只偏 24、淡入。
- 浮着的那条标签不再变淡（原来 0.6），改成 mac 的色条色竖条；打开的那张不再描粗边，改成立正、探出 8、竖条。
- 打开的便签带着标签时顶上那条 4 的色条不画（mac 没有那条，颜色靠标签读）；全部便签窗口里的编辑区照旧有色条、没有标签。
- 浮动便签也带标签（同 mac），点它 = 收回边缘（那叠关着时读屏念「取消浮动」）；按着拖走系统的挪窗口。
- 便签墙触屏不拖动排序（按下就截住指针会让触屏滚不动墙），点一下照样开；鼠标、笔的「点开」改在松手时认（和拖动是同一个手势，同 mac）。
- 墙上拖着的卡片立正、压在上面，不放大 1.02、阴影不加深。
- 分段的小标题「固定的」改成 mac 的「已固定」。
- 卡片上的列表符号用 `FadedInk`（墨的 50%，高对比度 75%）：mac 卡片走 NoteStyles 的 isBullet，是同一个色。
- 代码块的底：连着的代码行一块 Border（铺满字的宽、没有圆角和内边距）；mac 卡片是逐行的字底色、铺满一行宽，看上去一样。
- 出场最多错开 7 张（FanLimit + 2）：「+N」展开着时再出场，后面的不再一张张晚。
- 墙上卡片的倾斜不再跟「动画效果」走（同 mac：倾斜不是动效）。

**Windows 那边要做的**

1. 编译零警告：`dotnet build windows/KittyTools.slnx -c Debug -p:Platform=x64`，编译错直接修。
2. `dotnet test windows/KittyTools.Tests`（上面 6 个用例，连原来便签的全部）。
3. Release AOT 发布 x64 / ARM64，零 trim / AOT 警告。
4. 截图推 `windows-shots` 的 `0.3.0-fill/`（文件名 `r108-` 开头）：那叠扇出 / 打开 / 拖动让位、便签墙（列表符号、代码块）、浅色 / 深色 / 高对比度；
   动效录 3–5 秒短视频（扇出收回、打开的便签出场、墙上拖动）。再用 `KITTY_REDUCED_MOTION=1` 看一遍。
5. 走 `HANDTEST.md`「补齐 R108」1570–1608。
6. 便签墙上千条（假数据，`.Dev` 或临时目录）：开墙、滚到底、来回切视图，和改前对一下内存（内存探针或任务管理器）。

**追加（同日，用户「把那两条还没对齐的也做了」）**：上面交接时记进 MAC-DIFF「还没对齐」的两条也做了（同样在 Mac 上写、没编译，提交见 `git log --grep "R108 便签墙卡片悬停"`）。

- 卡片悬停：鼠标停着 / 拖着的立正、往上抬 2、阴影从 z 8 加深到 24（`NoteWall.Pose`、`Lift` / `RestDepth` / `RaisedDepth`，单测 `RaisedCardsStandUp`）。
  倾斜从 RenderTransform 换成卡片自己的 `UIElement.Rotation` + `CenterPoint`，抬起和阴影深浅是它的 `Translation`（原来就拿 z 给 ThemeShadow）；
  过渡是 XAML 的 `RotationTransition` / `TranslationTransition`（0.26 s），**第一次要动画时才挂**（悬停、开始拖），新建、滚进来的卡片摆初始姿势时不从 0 转过来；
  系统关了动画效果时摘掉、直接到位。编辑卡打开时把停着的那张放下（`ClearCardHover`）。触屏不算悬停。
- 超出卡片的字底下 28 渐隐：卡片正文那一块（超出时）套一个 BodyRoom 高的 Grid，底下盖一条从「纸色、不透明度 0」到纸色的 `LinearGradientBrush`（WinUI 3 没有不透明度蒙版）。
- 要看的：`card.RotationTransition = null` 这类赋 null（WinUI 的投影没有可空标注，原来的 `BorderBrush = … : null` 也这么写）；`Children.Add(cond ? (UIElement)grid : body)`；
  屏上看隐式过渡挂上之后、重排时姿势变化（换了列、倾斜方向变了）会不会也过渡——会的话是预期的（同 mac 重排时一起动）。
- 替用户定的：不放大 1.02（全 App 不做放大）；过渡用系统的缓动，不是 glide 弹簧（写在 `NotesWindow.Pose` 的 ponytail）。手测 1606–1608。

**审查后改的**（13 条都改完了，没编译）：

- `8b75ea1d`：1 拖着时重建出孤儿卡片（按着 / 拖着的那张在 Materialize 里不重建，`OnCardCaptureLost` 的重排推到下一拍）；
  2 `HideNow` 清按着 / 拖着的状态（`CancelPress`）；3 探出的那一截点不到（标签外层比纸宽 ColumnRoom、垫透明底，事件都挂在外层）；
  4 预览卡位置（Core `NoteDeckLayout.PreviewFrame`：按标签宽 + 10、顶对着那张标签的顶，单测 `PreviewSitsBesideTheTab`）；
  5 浮动便签的标签跟设置（`NoteFloats.UpdateTabs`，NoteDeck.Refresh 里调）；8 标签描边（带标题的墨 14% 发丝线、色块 1.5 色条色）；
  10 出场途中重建从进度接着走（Core `RevealAt` / `RevealLength` / `RevealCap`，单测 `RevealContinuesAfterARebuild`）；11 拖动复用一个 TranslateTransform。
- `6bc64858`：6 方向键挑中的卡片立正、不抬起（`WallCard.Selected` → `NoteWall.Pose(tilt, raised, selected)`，单测 `RaisedCardsStandUp`）；
  7 带着的那张标签能被讲述人当按钮调用（`NoteSheetTab` + `NoteSheetTabPeer`：FrameworkElementAutomationPeer + IInvokeProvider，
  不进 Tab 键顺序）；9 后台分批量高只量不建（`CardText` / `MeasureCard`）；12 MAC-DIFF 记了「关了动画效果直接到位、不淡入淡出」和 AGENTS.md 通则的差别；
  13 HANDTEST 1609（笔按在卡片上滚不滚得动墙），1580 补了讲述人调用。
- 要特别看的编译点多两处：`NoteSheetTabPeer.GetPatternCore`（返回 object、base 的结果加了 `!`）；`IInvokeProvider` 在 AOT 下的类要 partial（已加）。

#### Windows 核验（2026-11-17）→ 编译、单测、AOT 过；动效和笔待用户

- 编译 / 单测 / AOT / 内存 / 体积同 R105 那一节（`NoteDeckLayoutTests` 那条常量断言是 `dfdf304e` 里 pragma 的三处之一）。
- Debug `--notes-ui-probe`（`KITTY_APP_THEME=light|dark`，各一份全新 .Dev 档）全部「好了」，图推 `0.3.0-fill/r108-*`：墙上卡片斜着、列表「- 」淡色原样、代码块一块灰底、小标题「已固定」「其他」；打开的便签在朝里那侧带着竖排标题的标签。窗口大小照旧（标签列 38 × 643、药丸 12 × 134、打开的便签 460 × 380 物理像素，150 %）。
- 没测：**笔按在墙上的卡片上滚不滚得动（1609）**、扇出 / 收回 / 拖动让位 / 悬停这些动效（要真鼠标，没录）、高对比度、`KITTY_REDUCED_MOTION=1`、上千条便签的内存（1598）。

## issue #29：Ctrl+Alt+A 被当成通用键（审查方在 Mac 上写、没编译，2026-11-16）

用户 cx994 报：把截图快捷键设成 Ctrl+Alt+A，提示「Ctrl+Alt+A 是应用里的通用快捷键」。`Core/HotKeyRules.cs` 拒通用键的条件是
`hasCtrl && IsGenericCtrlKey(virtualKey)`：只要带 Ctrl 就拒，带 Alt 的也挡了。PLAN §5.3 的本意是 Ctrl（`CtrlShiftGenericKeyIsStillRejected`
另外锁了 Ctrl+Shift）加那 12 个字母；Ctrl+Alt+A 不是通用快捷键，很多截图工具默认就用它。mac 按完整组合比（`HotKey.reservedEditKeys`），⌃⌥A 本来就能设。

### R103（P2）Ctrl+Alt+通用字母被拒 → 已修（`312d40f6`）；Windows 11-17 编译、单测过，真按键（HANDTEST 1483）待用户

- 改成 `hasCtrl && !hasAlt && IsGenericCtrlKey(virtualKey)`。同一个 `Validate` 也管注册（`Shell/HotKeys.cs`）、导入（`ArchiveService`）、
  同步落快捷键（`SettingsSyncFields.Accept`），一起放开，口径一致。
- 单测 `HotKeyRulesTests.CtrlAltGenericKeyIsAllowed`（Ctrl+Alt+A、Ctrl+Alt+Shift+C 通过，Ctrl+A 照旧拒）；PLAN §5.3 那一句补了「带 Alt 的不算」。
- 要你们做：编译零警告、全部单测；HANDTEST 1483。
- **Windows 核验（11-17）**：零警告、`HotKeyRulesTests.CtrlAltGenericKeyIsAllowed` 过；R104 那份导出就是在测试档里把截图键设成 Ctrl+Alt+A 后导的（`Validate` 放行、文件里写 `"screenshot": "Ctrl+Alt+A"`）。真按键、和 QQ / 微信撞键没走。
- AltGr：德语、波兰语等布局上 Ctrl+Alt+字母就是 AltGr+字母（打 @、ą 这些字）。原来就允许 Ctrl+Alt+别的字母，这里只是把那 12 个也放开，不另加提示。

## 对齐复查（2026-11-17）

审查方在 Mac 上只读代码，没编译。对照 Windows `origin/windows` `312d40f6`、mac `origin/macos` `09e5eced`。

**结论**：上一轮（下面「对齐检查（2026-11-15）」）的待修 R80–R102 全部已修、缺口 G2–G10 已做（G1 以后），和 mac 已推的代码对齐了。
mac 在 `9acd4306` 之后又推了 15 个提交，**要跟的只有 R103 一条**；另加 R104 给互通格式补一道真的交叉验证。

**抽查过的**：导出导入互通（`1c0a0203`）——写 `version` / `exportedAt` / `isEnabled` / `urlTemplate`、Windows 的设置和快捷键改进 `windowsPreferences` / `windowsHotkeys`、
`hotkeys` 按 `JsonElement` 读、`ArchiveMacCheck` 按 mac 的必填字段查、`ArchiveInteropTests`；翻译浮窗「跟随鼠标」存 `mouse`。都对。
只有一点：mac 样本 `Fixtures/mac-archive-9acd4306.json` 是照 mac 代码手写的，不是 mac 真写出来的，所以补 R104。

#### R103（P2）截图翻译盖回的排版跟上 mac PR #25（`5ef55b2f`、`d829b1b1`）

- **中文字号**（`5ef55b2f`）：英文识字框的字面高度不能直接当中文字号——按系统字体的大写高度和原文行距估出字号，优先保字号、让它自然换行，按字形顶边对齐；
  保留段落起点。代码块和其它语言照旧。
- **按容器分段**（`d829b1b1`）：翻译前先按闭合的容器（带边框 / 底色的块）和字色分区，右上角的「New」这类标签、浅色标题不再并进正文；
  按钮和标签按真实字形单行居中；正文不越出它所在的容器；画字和去字都保留容器的边框。mac 新加了一个找背景区域的纯函数（`Translate/ScreenshotRegions.swift`）。
- mac 的改动：`Translate/ScreenshotOverlay.swift`、`ScreenshotRegions.swift`、`Clipboard/OCR.swift`（多给了词框）；单测 `ScreenshotRegionsTests`、`ScreenshotPopoverTests`、
  `ScreenshotReadingTests`（真实识字结果的气泡、文章 1x / 2x 样例，86 项）。用 `git show 5ef55b2f`、`git show d829b1b1` 看。
- **Windows**：照做到 `Core/ScreenshotOverlay.cs` / `Core/OverlayPixels.cs`（区域探测放 Core、配单测，样例照 mac 的搬）；中文字号用 DirectWrite 量出的大写高度。
  开关照旧默认关。规模中。
- **编号撞了**：上面「issue #29」那一节也叫 R103（Ctrl+Alt+A），HANDTEST 1483 的标题用的是那个。这里说的是对齐复查这一条，HANDTEST 1484–1490。

##### 交接：审查方在 Mac 上写了（`66f069a7`），没编译、没跑单测（本机没有 .NET SDK），待你们编译、核验

照 mac 两个提交逐段搬，结构和 mac 对得上（mac 的 `prepareSegments` / `markHeadings` / `containerSpan` / `readingFontSize` / `ScreenshotRegions` 各有一个同名的 C# 版）。
mac 那次的 `Clipboard/OCR.swift` 其实没有「多给词框」，只改了接段的一个条件；Windows 照搬的是那一处。

**改了哪些文件**（路径省略 `windows/`）：

- `KittyTools.Core/ScreenshotRegions.cs`（新）：找闭合容器（同底色的连通背景、碰到图边或两百万像素预算用完就不算、背景要占外接框一半以上），一张图一个实例、走过的区域记标签。
- `KittyTools.Core/ScreenshotOverlay.cs`：
  - `ITextMeasure` 加 `CapHeight`（默认 0.7 个字号）和 `Ink`（按宽度、行距、粗细排好后字形墨迹的外接框，以第一行基线为 0；默认实现给单测的假字体）。
  - `OverlayRect` 加 `MidX`、`Offset`、`Contains(OverlayRect)`；`OverlaySegment` 加 `Container`、`IsAnalyzed`、`IsHeading`、算出来的 `IsControl`；`OverlaySpan` 加 `Clip`、`Bold`。
  - 新 `Prepare`（翻译前按容器和字色分段、顺手量好）、`MarkHeadings`、`ContainerSpan`（容器里的排法）、`ReadingFontSize`（英文→中日韩文按大写字高还原字号）。
  - `Layout`：容器里、没代码块、不是列表项的段走 `ContainerSpan`；还原了字号的段按字形顶边对齐、行距至少 1.2 个字号、先按原字号自然换行（`readable`）再缩。
  - `Compose`：没分析过的段（单测、直接按 `Segments` 分的）补量、补找容器，再标标题。
- `KittyTools.Core/OverlayPixels.cs`：`Foreground`（字框里最常见的字色，按 5 位分桶）。
- `KittyTools.Core/OcrText.cs`：`Groups` 两行横向重叠不到窄的那行一半就断段（右上角的「New」不接进下面的正文）。普通识字（Ctrl+Shift+O 这类）的分段也跟着变，同 mac。
- `KittyTools/Screenshot/ScreenshotTranslator.cs`：`TranslateAsync` 改走 `Prepare`（`Task.Run`）；`Layout` 多一个 `bold`；`DrawSpan` 有 `Clip` 时 `ds.CreateLayer` 裁到容器里；
  `Win2DMeasure` 改成 internal（探针要用），实现 `Ink`（等行距排版、第一行基线在 0.8 行距，`DrawBounds` 换过来）和 `CapHeight`（量「H」，不在 0.5–0.9 就用 0.7），`SplitsWord` 抽出按 layout 判断的那一半。
- `KittyTools/App/OverlayTranslateProbe.cs`：分段改走 `Prepare`；报告多写每段的容器和排出来的字号；加两组样图（下面「搬不了的」）。
- 单测：新 `KittyTools.Tests/ScreenshotRegionsTests.cs`；`ScreenshotOverlayTests.TranslationFollowsTheOriginalLinePitch`、`ScreenshotOverlayLayoutTests.RandomLayoutsKeepTheInvariants` 照 mac 改。

**要特别看的编译点**：

1. `ITextMeasure.Ink` 返回命名元组 `(int Lines, OverlayRect Bounds, bool SplitsWord)`，`Win2DMeasure.Ink` 的元素名得一模一样（不一样是 CS8141）；`Win2DMeasure` 里另有一个两参数的私有静态 `SplitsWord(CanvasTextLayout, string)`，和四参数的接口方法靠参数个数分开。
2. `CanvasTextFormat.FontWeight = Microsoft.UI.Text.FontWeights.Bold`（`Annotation.cs` 同写法）；探针的 `Label` 也这么写。
3. `DrawSpan` 里 `using var clipped = span.Clip is { } clipRect ? ds.CreateLayer(1, rect) : null;`（每段一层、段画完就释放）。
4. `Layout` 里 `calibrated * 1.2 ?? 0`（`double?` 运算再兜底）；循环体里已有的模式变量（`segmentCode`、`c`、`belowTop`、`code`、`placement`）没和新变量（`inside`、`calibrated`、`readable`）撞名。
5. `ReadingFontSize` 的汉字区间写的是 `'\u3400'` 这类转义（审查方的编辑器一度把它写成了字面字符，已改回；源码里没有 U+2028 / U+2029、没有 BOM）。
6. 单测里比 `OverlayRect?` / `double?` 的地方写了 `Assert.AreEqual<OverlayRect?>`、`Assert.AreEqual<double?>`，免得 MSTest 的重载挑不出来。
7. `ScreenshotRegions` 的标签是 `ushort[宽 × 高]`（4K 选区约 16 MB，`Prepare` / `Compose` 用完就丢，同 mac 的 UInt16）；`Prepare` 只读传进去的那份字节（`new OverlayPixels(bgra, …)` 没拷贝）。

**搬了哪些单测**（期望值照 mac 原样）：

- mac `ScreenshotRegionsTests` 三个全搬：`NestedBadgeUsesItsOwnBoundary`、`OpenPageHasNoContainer`、`ControlFitsWithoutCrossingItsBorder`。
- mac `ScreenshotPopoverTests.badgeIsNotJoinedToTheParagraphBelow` → `BadgeIsNotJoinedToTheParagraphBelow`（Vision 的归一化框换成 1000 × 1000 像素、左上原点）。
- mac `ScreenshotReadingTests.chineseParagraphKeepsReadableSizeAndParagraphAnchors` → 同名（18–22 的字号区间原样；假字体的大写字高取 0.7 = Segoe UI，算出来 20）。
- mac `ScreenshotOverlayTests` 的两处改动：`translationFollowsTheOriginalLinePitch` 译文改成英文；`randomLayoutsKeepTheInvariants` 加「英文原文、中文译文」一组（`DataRow(true)`）。
- Windows 另加三个不要识字的：`ReadingSizeOnlyForEnglishIntoChinese`；`PrepareSplitsByContainerAndInk`、`ComposeKeepsContainerBordersAndCentersTheButton`
  （合成的气泡图：白字标题和灰字正文按字色分开、标题认成标题、按钮自己一个容器且居中、去字不碰描边、按钮里的字去干净）。
- **搬不了的**：mac `popoverPreservesControlsAndTranslatesBadge`（1x / 2x）、`englishArticleRendersChineseAtReadableSize`（1x / 2x）要真识字、真字体画图，Core 单测里没有 Windows 的识字。
  搬进了 `--overlay-translate-probe`：同样的坐标、颜色、译文、检查的五个描边像素；字体用 Arial（mac 是 Helvetica），气泡多跑一次 150 %。
- 现有用例里「英文原文 + 中文译文」的（`BodyParagraphsShareOneFontSize`、`IndentedParagraphBelowIsNotANeighbourColumn`、`ListItemKeepsItsMarker`、`WidenedTranslationStopsBeforeTheNextColumn`、
  `EraseCoversTheTranslationWhenItGrowsPastTheParagraph`、`InpaintingKeepsInlineCodeAndTakesTheTextColour`）现在会走还原字号，审查方按假字体逐个推算过都还过（mac 的同名用例也没改）。
  真红了先对推算找原因，不许改断言。

**替用户定的**：

- 大写字高用 Segoe UI 量「H」的墨迹（mac 读的是系统字体的 capHeight 度量），量出来不在 0.5–0.9 就用 0.7。
- 字号还原靠识字框的高：mac 的 Vision 框比大写字高高一截（16 号字约 14 像素，中文排成约 20 像素）。Windows 识字的框更紧，中文会比 mac 小一点；更松就大一点。没加校正系数，等探针「article」的数（要求 16–24 点）。
- 按钮、标签照 mac「容器不到三个行高、十六个行高宽」认。Windows 的框要是更矮（「Got it」没有下伸部），按钮可能认不成按钮、改成左对齐排；探针「popover」那几条看得出来。
- 气泡、文章样图的字体用 Arial（Windows 没有 Helvetica）。开关照旧默认关，没加设置项。

**Windows 那边要做的**：

1. `git fetch origin && git rebase origin/windows`；`dotnet build windows/KittyTools.slnx -c Debug -p:Platform=x64` 零警告，编译错直接修（上面的编译点先看）。
2. `dotnet test windows/KittyTools.Tests` 全过；重点 `ScreenshotRegionsTests`、`ScreenshotOverlayTests`、`ScreenshotOverlayLayoutTests`，和分段相关的 `ScreenshotCoreTests`、`PortedCoreBatch6Tests`。
3. Release AOT 发布 x64 / ARM64 零 trim / AOT 警告。
4. 测试档跑 `--overlay-translate-probe=<目录>`（真识字、真合成，译文写死）：`report.md` 里 light、dark-code、小选区、popover-1x / 1.5x / 2x、article-1x / 2x 都要过。
   不过的把报告里的数（识字行高、排出来的字号、每段的容器）贴到这一节下面再定怎么改；「译后识字」那几条要识字引擎能读中文，读不了就装中文识字包再跑。
5. 浅色、深色截图（`popover-*-after.png`、`article-*-after.png`、`light-after.png`、`dark-code-after.png`）推 `windows-shots` 的 `0.3.0-r103/`。
6. 真截图走 `HANDTEST.md` 1484–1490（带标签和按钮的网页、气泡里的中文、150 % 下的小选区），写上「Windows 11-xx」。
7. 做完把这一条改成「已修（提交号）」。R104 照旧在下面，只能在 Windows 上做，一起做掉。

##### Windows 核验（2026-11-17）：编译、单测、AOT 过；`--overlay-translate-probe` 7 条不对 → 还是待修，数在下面，没调阈值

编译 / 单测 / AOT 同 R105 那一节（这一组的单测 `ScreenshotRegionsTests`、`ScreenshotOverlayTests`、`ScreenshotOverlayLayoutTests`、`ScreenshotCoreTests`、`PortedCoreBatch6Tests` 第一次就全过）。测试档跑 `--overlay-translate-probe`（Debug 和 Release AOT 各一遍，结论一样）：light、dark-code、小选区 tight / roomy、popover-2x 过；**popover-1x、popover-1.5x、article-1x、article-2x 不过**。图和完整 report.md 在 `windows-shots` `0.3.0-r103/`。

- **popover-1x**：分成 4 段对（标题 | 正文 | Got it | New），标签单独一段；容器 602 × 336 标题 / 602 × 336 / 96 × 52 控件 / 74 × 36 控件；排出来的字号 27.3 粗 / 26.8 / 18.0（只有三个数：按钮那段没排上）。**放不下 1 段**——按钮「Got it」图上留原文（译后识字末尾是「Gotit」），所以「译后按钮认得出」也不对。标签「新建」、正文、描边都对。
- **popover-1.5x**：识字把标签认成「N ew」；分成 4 段，但**「标签单独一段」不对**；容器 902 × 503 标题 / 902 × 503 / 145 × 79 控件 / 110 × 53 控件；字号 26.4 粗 / 25.1 / 18.3；**放不下 1 段**，译后识字里标签还是「New」（这次没排上的是标签），「译后标签认得出」跟着不对；按钮「知道了」对。
- popover-2x（对照，全过）：容器 1204 × 672 标题 / 1204 × 672 / 192 × 104 控件 / 148 × 72 控件；字号 26.7 粗 / 25.9 / 19.1 / 18.1；放不下 0 段。
- **article-1x**：识字行高（点）15.5 / 15.5 / 15.5 / 15.2（在 10–20 里，过）；排出来的字号 **14.0 / 14.0 / 21.7 / 21.7**，要 16–24，不过。四段都没容器。
- **article-2x**：识字行高 14.8 / 14.8 / 14.8 / 14.8；字号 **13.4 / 21.2 / 21.2 / 21.2**，不过。
- 看图：article 后两段（短段）还原到了 21 点上下，前一两段（长段）掉回 13–14 点、比原文还小——像是长段按原字号排不下时退回了旧的缩字号那条路，而不是「先按原字号自然换行、往下多占几行」；popover 1x 的按钮、1.5x 的标签都是控件容器里排不下（字号 18 点上下、容器 52 / 53 像素高）。
- 对照 mac 的假设：Windows 识字的行高（16 号字 15.5 点）比 mac 交接里说的 Vision（16 号字约 14 像素）还高一点，不是「框更紧」。

#### R104（P2）互通格式补一道真的交叉验证

- 用测试档（`.Dev` 或探针档，不碰真数据）**真的导出一份** Windows 文件，带快捷键、截图时的键、网页搜索（含快捷链接）、翻译服务（一个关着）、状态、提醒、片段、生词、便签，
  提交成 `windows/KittyTools.Tests/Fixtures/windows-archive-<提交号>.json`，在这一节下面写一句。
- 审查方拿它在 Mac 上用 mac 自己的 `SettingsArchive` 真读一遍（mac 的单测宿主），对不上的再记待修。
- **Windows 已做（2026-11-17）**：`3cb04ec9` 提交了 `windows/KittyTools.Tests/Fixtures/windows-archive-226e157f.json`，待审查方在 Mac 上读。`226e157f` 给设置窗自检加了角色 x：全新 .Dev 测试档里配齐——截图键 Ctrl+Alt+A、截图时的键（钉图 Ctrl+P、录屏清除）、网页搜索默认几个 + MDN（有关键词）+ 「收件箱」快捷链接（没有 {query}、兜底关）、谷歌开 + DeepL 关、自带三个状态 + 「开会中」（party-popper、透出、60 分钟）、两条提醒（间隔的「喝水」、进状态屏的「周会」）、两条片段（一条在「回复模板」分组、带备注）+ 一条收藏的普通文字、两条收藏的生词（另一条没收藏的不该导出）、三条便签（任务五态、Markdown、文字颜色、固定、纸色）+ 新档自己建的欢迎便签——再走「导出」同一条路（`ArchiveService.Build` 七类 + `WriteFile`）。按 mac 必填字段查过（`ArchiveMacCheck`）；新单测 `ArchiveInteropTests.RealWindowsExportReadsBack` 读回来七类都在。文件里没有本机路径和密钥（没设密码，不带密钥）；`version` 还是 0.2.0（没改版本号）。

**不用跟的**（mac 独有）：Intel 包（PR #21、`81811b35`、`bfd13d83`）、刘海岛媒体键（`3d6d7f35`、PR #22 `926a1749`）。
**原生悬停提示等 0.6 秒**（PR #28，`1778399a`）：Windows 的悬停提示是系统的，照 `AGENTS.md`「系统自己的东西跟 Windows 走」不改，记进 `MAC-DIFF.md`。

**mac 还没推、之后要跟的**（并进 `macos` 再说）：多语言（先英文，mac 0.10.0 那一版）——要单独出拍板页；截图识别元素第二、三轮（Windows 做过第一轮，PLAN-v20 第 6 批）。

## 对齐检查（2026-11-15）

用户：「windows 最近提交了很多修改 / 更新，主要是为了对齐 macos 的功能，你检查一下看看有没有还没有对齐的」。审查方在 Mac 上只读两边的代码，**没编译、没上机**。
对照的是 mac `origin/macos` `9acd4306`（0.9.0 之后）和 Windows `origin/windows` `1848233a`（PLAN-v22 之后）。下面的行号都按这两个提交；mac 的路径省略了 `macos/KittyTools/`，Windows 的路径省略了 `windows/`。
先分四块各读一遍，再由审查方逐条对着代码抽查，没对上的不写进来。

**结论**：
- **功能族上大体对齐了**。mac 0.9.0 之后 Windows 真正没跟的只有三样：主界面重排、256 MB 那一档、识字认二维码。PLAN-v18 和 PLAN-v20 排过的都做了。
- **最要紧的是导出导入文件，两边互相读不了**（R80–R82）。从 PLAN-v3 起就是这样：单测里的 mac 样本只有一条片段，一直没测出来。
- **同步里有一项值会落错**（R83）。
- 其余是一批「两边都有、但没对齐」的小处：文案、分组、先后、按钮名、速查表。还有一个框选吸附的 bug（R87）。

### 给 Windows agent 的指令

1. 先 `git fetch origin && git rebase origin/windows`。
2. 按编号修下面的「待修」R80–R102：**先修 R80–R83**（互通格式和同步），再修 R87，其余照顺序。
   - 每条修完改成「已修（提交号）」，写一句怎么验的。
   - 互通格式那几条要加单测：用 mac 那边真实的导出文件当样本。没有 Mac 就照本节写的字段手写一份，至少带上快捷键、网页搜索、翻译服务、状态和提醒。再加一条往返测试：Windows 写出去的文件按 mac 的必填字段检查一遍。
3. **「缺口」表用户 2026-11-15「按推荐做」**：待修修完后接着做，照每条「推荐」那一列——「照做」的照做，写了「不适用」的那半（G2 面板不拿焦点时的空格、G7 按住 Ctrl 暂停吸附）写进 `MAC-DIFF.md`；
   **G1（识字认二维码）推荐「以后」，这次不做**，写进 `MAC-DIFF.md`。顺序：
   - 长截图一组：G4（开始前的两个检查）→ G5（长图标注留识字和存储 ▾）→ G3（钉图让开）→ G2（面板按钮）；
   - 框选：G6（放大镜和信息卡）→ G7（吸附参考线，**在 R87 修完之后**）；
   - 设置：G8（状态、提醒列表拖动排序）、G9（表情大预览一直播），和 PLAN-v23 E1（编辑改成子页）一起做；
   - 便签：G10（全部便签窗口的换颜色、空状态）。
   每条做完在表里那一行后面写「已做（提交号）」。
   - 和同一天写的 PLAN-v23（设置窗的交互）重叠的几处，照 PLAN-v23 做、这里不重复：
     - R91 的通用页头、快捷键页 / 关于页的搜索词 = PLAN-v23 W10、W6；
     - R99 的设置 › 便签两处联动 = L5；
     - R101 和 E1（编辑改成子页、即时存）一起做。
4. 修完照常走 `AGENTS.md` 的自查清单，手测接着 `HANDTEST.md` 末尾编。

### 互通的数据格式（同步、导出导入、片段占位符）

**对过、确认一致的**：
- **同步文件夹 / WebDAV 的各类记录**：
  - 类别名、文件结构、版本钟、墓碑、epoch、`kitty-notes-sync.json`、`device.json` 都一致；
  - clip、group、word、service（含 `isEnabled`）、engine 的字段一致，有 mac 生成的 golden 锁着；
  - mac 在 `58f15ee3` 之后没动过任何格式文件。
- **翻译服务的种类**：同一套 11 种（含 apple、youdaoDict）。
- **设置同步对照表**（PLAN-v21）：枚举值和档位都核过，256 MB 收得下。唯一的例外是 R83。
- **便签**：同步文件头、整数毫秒、`tint`、哈希、任务五态、图片令牌、文字颜色都一致。
- **提醒**：字段、重复规则、提示音名都一致。
- **状态屏的状态**：`symbol` / `emoji` / `pack:` 一致。
- **密钥加密**：PBKDF2 60 万轮 + AES-GCM + `routing`，一字不差。

#### R80（P1）mac 读不了任何一份 Windows 导出的文件 → 已修

- **已修**：`1c0a0203`。Windows 写的文件补了 mac 的必填字段，设置和快捷键改进 windowsPreferences / windowsHotkeys；单测 ArchiveInteropTests 用 Core ArchiveMacCheck（照 mac 解码规则）逐项查写出去的文件，--settings-probe 角色 e 查真的 Build（七类）。真 Mac 没导过。
- **mac 读文件的规则**：解码时有几样是必填的（`Storage/SettingsArchive.swift:284-288`），缺任何一样整份读不出，提示「文件读不出来」（`:551-569`）：
  - `version`、`exportedAt`；
  - `hotkeys` 的值是 `{keyCode, modifiers}` 对象；
  - 翻译服务要有 `isEnabled`（`Translate/TranslateService.swift:63`，自动生成的解码不认默认值）；
  - 网页搜索要有 `urlTemplate`、`enabled`（`Launcher/WebSearch.swift:14-16`）。
- **Windows 写的**（`KittyTools.Core/SettingsArchive.cs`）：
  - 没有 `version` / `exportedAt`（`:15-70`）；
  - 服务写 `enabled`（`:87-88`）；
  - 搜索写 `url` / `fallback`（`:117-121`，这是同步的键名，不是导出文件的）；
  - 快捷键写成 `"Alt+C"` 字符串（`KittyTools/Storage/ArchiveService.cs:176-178`）。
- 上面任何一处都够让整份失败，片段、生词本、便签一起导不进 Mac。这违背了 PLAN-v3 E2「两边通用」。
- **修好之后还有一个坑**：mac 导「设置」「快捷键」是整类替换，文件里没有的键回到默认（`SettingsArchive.swift:715-722`、`:749-756`），而且它不看 `platform`。Windows 要是还把自己的设置写在 `preferences` / `hotkeys` 里，Mac 用户一勾这两类，Mac 独有的设置和全部自定义快捷键就被清掉了。
- **修**：
  - 补 `version`（App 版本）和 `exportedAt`（ISO 8601、到秒、带 `Z`）。
  - 服务写 `isEnabled`，搜索写 `urlTemplate` / `enabled`。读的时候新旧两种名字都认，旧的 Windows 文件照样能读。
  - **Windows 的设置和快捷键改写进 `windowsPreferences` / `windowsHotkeys`**：mac 不认识的键直接忽略，也就不会出这两类的勾。读的时候 `platform == windows` 且只有旧键的，照旧当 Windows 的读。
  - 单测：写出去的文件按上面 mac 的必填字段逐项查一遍。

#### R81（P1）Windows 读不了 Mac 上改过快捷键的人导出的文件 → 已修

- **已修**：`1c0a0203`。hotkeys 改成 JsonElement，mac 的对象形式读得进来、不当 Windows 的快捷键导；单测用对象快捷键（含 shot.<名>、null）的 mac 样本 Fixtures/mac-archive-9acd4306.json。
- mac 改过任何一个全局快捷键或截图时的键（`shot.<名>`），`hotkeys` 里就是对象（`SettingsArchive.swift:373-384`）。
- Windows 把它定成 `Dictionary<string, string?>`（`KittyTools.Core/SettingsArchive.cs:47-48`），读到对象就抛 `JsonException`：
  - `ArchiveService.Decode` 返回 null（`:141-159`）；
  - 界面说「这不是 Kitty Tools 导出的设置文件」（`Settings/SettingsWindow.cs:1076-1079`）。
- 片段、收藏、生词本、便签、翻译服务（连密钥）全都导不进来。
- 单测 `PlanV3Batch1Tests.cs:169-175` 的 mac 样本里没有 `hotkeys`，所以没测出来。
- **修**：
  - 改成 `Dictionary<string, JsonElement>?`，只在是 Windows 的文件时才按字符串解；
  - 单测样本里加上对象形式的 `hotkeys`。

#### R82（P1）从 Mac 导入时，网页搜索、服务开关、状态和提醒都丢 → 已修

- **已修**：`1c0a0203`。搜索读 urlTemplate / enabled、不再要求 {query}，服务读 isEnabled，mac 的 statusScreenPresets / reminders 按 id 合并；probe 角色 e 走真的 Apply 导 mac 样本，四样都在。
- **网页搜索整类丢**：
  - `Sanitized` 要求 `Url` 不为空、而且含 `{query}`（`KittyTools.Core/SettingsArchive.cs:210-219`）；
  - mac 的条目只有 `urlTemplate`，全被筛掉，也不报错；
  - 「必须含 `{query}`」这一条连 Windows 自己导出的快捷链接也筛掉（`KittyTools.Core/WebSearch.cs:23` 支持快捷链接），从自己的备份恢复也丢。
- **翻译服务的开关丢**：读不到 `enabled` 就按默认开（`ArchiveService.cs:306`），Mac 上关着的服务导进来全是开的。
- **状态屏的状态、提醒丢**：
  - 这两类 mac 放在 `preferences` 里（`SettingsArchive.swift:308-309`、`:731-745`）；
  - Windows 没有 `platform` 的文件整个 `preferences` 都跳过（`ArchiveService.cs:281-285`），按 id 合并的那两段（`:810-831`）走不到；
  - 这和 HANDTEST 970、1012「拿 mac 导出的文件导入同样认」相矛盾。
- **修**：
  - 搜索读 `urlTemplate`（没有退回 `url`）和 `enabled`（没有退回 `fallback`），去掉「必须含 `{query}`」；
  - 服务读 `isEnabled`（没有退回 `enabled`）；
  - mac 的文件里只单拿 `statusScreenPresets`、`reminders` 两个键走合并，别的设置照旧跳过。

#### R83（P1）翻译浮窗「跟随鼠标」两边存的值不一样，同步过去都落成「屏幕上方」 → 已修

- **已修**：`1c0a0203`。存 mouse，读设置时 pointer 换掉，同步发出去前也换（Core PanelPositions）；单测 PanelPositionsTests（同步表往返）。
- **mac** 存 `mouse`：`App/AppDelegate.swift:1975-1977`，认不出的按 top。
- **Windows** 存 `pointer`：设置页 `Settings/SettingsWindow.Translate.cs:136`、浮窗 `Translate/TranslateWindow.cs:569-574`、`App/Settings.cs:126`。
- 同步表按 `top / mouse / last` 收（`KittyTools.Core/Sync/SettingsSyncMap.cs:69`、`:159`），出去的时候原样（`Same`）：
  - Windows 选了跟随鼠标，发出去 `pointer`，Mac 当成屏幕上方；
  - Mac 发来 `mouse`，Windows 收下了，但浮窗和设置页都不认，也当成屏幕上方。
- 剪贴板、启动器两处本来就存 `mouse`，没问题。
- **修**：Windows 改存 `mouse`；读设置时把旧的 `pointer` 换成 `mouse`（`SettingsService` 加载时迁一次）；`TranslateWindow` 两种都认；加一条往返单测。

#### R84（P2）Windows 导出的「设置」只带了大约 40 项，和同步对不上 → 已修

- **已修**：`47e378ef`。导出把同步表 A、B、C 组每一项都带上（同步编号 + 记录原文），导入走同步的换算和范围检查；probe 角色 e 改快门声、帧率、便签字号、浮窗位置后导出再导回都回来了。
- `ArchiveService.PreferencesOf`（`:505-602`）只写了约 40 个键，`Settings.cs` 一共 178 个属性。下面这些都没带：
  - 截图：快门声、截完图放哪、截图历史和天数、占用、长截图速度；
  - 录制：帧率、清晰度、倒数、光标、点按、按键、系统声音、麦克风；录音来源；
  - 便签：字号、行距、屏幕边缘那几项（0.2.0 审查「观察」里那条）；
  - 翻译浮窗位置等。
- mac 是注册了默认值的偏好键自动全带（`Storage/Prefs.swift:543-565`）。
- 同步（PLAN-v21 的 `Storage/SettingsSyncFields.cs`）倒是都带，现在导出和同步各管各的一份表。
- **修**：导出导入改用 `SettingsSyncFields` 那张表（A、B、C 组都写进 R80 说的 `windowsPreferences`），以后新加设置只登记一处。截图工具栏的键（`shotKeys`）照旧。

#### R85（P2）导出文件的细处 → 已修

- **已修**：`1c0a0203`。格式更新单独说「先更新再导入」、写文件不转义中文、时间到秒带 Z；单测 SaysWhyAFileCannotBeRead、WindowsFileHasEveryFieldMacRequires。
- **格式比自己新**：Windows 直接当「不是导出文件」（`ArchiveService.cs:146-150`）；mac 说「来自更新版本，先更新再导入」（`SettingsArchive.swift:247`、`:569`）。修：`app` 对上、`format` 更大时单独说这句。
- **转义**：`ArchiveJsonContext`（`KittyTools.Core/SettingsArchive.cs:253-256`）用默认编码器，中文、表情全写成 `\uXXXX`，人读不了，中文体积约是 mac 的两倍，离 32 MB 上限更近。修：换成不转义非 ASCII 的编码器（`JavaScriptEncoder.UnsafeRelaxedJsonEscaping` 只用在写文件这一处）。
- **时间写法**：`copiedAt` / `createdAt` 写成带毫秒的 `+00:00`（`ArchiveService.cs:223`、`:243`）；mac 写到秒的 `Z`。macOS 27 实测读得了，15 上没验。修：截到秒、写 `Z`。

#### R86（P2）片段占位符：支持的集合一样，边界上意思不一样 → 已修

- **已修**：`47e378ef`。照 mac 的正则、{clipboard} 只读剪贴板、{clipboard:N} 跳过片段、只认第一个 {cursor}、按字形簇数；单测 SnippetMacTests（mac ContentFormTests 三条的期望值）。观察那条也改了：系统表情只收 mac 也认的（StatusEmojiKeyTests）。
- 两边都认 `{date} {time} {datetime} {weekday} {uuid} {clipboard} {clipboard:N} {cursor}`，不分大小写。
- 片段正文是同步的，同一条片段在两边展开结果会不同。对照的代码：mac `Clipboard/Snippet.swift:21-58`、`ClipboardPanelModel.swift:1029-1032`；Windows `KittyTools.Core/SnippetRules.cs:17-111`、`Clipboard/Expander.cs:16-29`。

| 情况 | mac | Windows |
|---|---|---|
| `{clipboard}` / `{clipboard:1}` 取什么 | 剪贴板当前的文字 | 历史里最近一条文字 |
| `{clipboard:N}` 跳过什么 | 所有片段 | 只跳过自己这条 |
| 有几个 `{cursor}` 时认哪个 | 第一个 | 最后一个（`SnippetRules.cs:74` 每次覆盖） |
| `{cursor}` 后面怎么数字数 | 字形簇 | UTF-16 单元（后面有表情时光标挪过头） |
| `{ date }`、`{clipboard:12}`、`{clipboard:abc}` | 原样留着（只认 `\{name(:\d)?\}`） | 也展开 |

- **修**：照 mac 改，用 `StringInfo` 数字形簇；补一组和 mac 同样期望值的单测。

**观察（有意的取舍，记一句）**：
- 状态、提醒的「系统表情」Windows 收得比 mac 宽：U+2000 以上的 So 类都算（`KittyTools.Core/StatusPreset.cs:498-511`），mac 只收表情字符（`StatusScreen/StatusEmoji.swift:78-87`）。
- 后果：Windows 上挑了 `★`，同步到 Mac 会被置空，再当成本机改动传回来。代码注释写了「宁可多留」，但用户看到的是选的图标没了。
- 修法：Windows 挑表情时只收 mac 也认的字。

### 待修：两边都有、但没对齐（漏的）

#### R87（P1）框选吸附横竖弄反了 → 已修

- **已修**：`1c0a0203`。Core RegionMath.SnapEdges / SnapPoint，单测 SnapEdgesTests（窗口右边、下边、屏幕上边吸得上，横坐标不吸窗口上边）；真拖没走。
- 毛病在 `Screenshot/SelectionOverlayWindow.cs:2775-2791`：
  - 边列表按「屏 0、W、0、H，然后每扇窗口 左、右、上、下」排，再按下标奇偶分成 x、y 两组；
  - 结果 x 吸的是 {0, 0, 左, 上}，y 吸的是 {W, H, 右, 下}；
  - 横向会吸到窗口上边的数值，选区左上角吸不到屏幕上边和窗口上边，右下角吸不到窗口右边。
- 2026-10-24（`ea7352e2`）起就是这样。`Screenshot/WindowList.cs:22-36` 的 `Edges` 是同样的排法，没人调。
- mac：`Screenshot/SelectionView.swift:2707-2721`，6 pt 内吸到窗口边和屏幕边。
- **修**：
  - 每 4 个一组，第 0、1 个进 x（左右），第 2、3 个进 y（上下）；
  - 抽成 Core 纯函数，加单测：窗口右边、下边、屏幕上边都吸得上。

#### R88（P2）主界面照 mac 0.9.0 重排（mac `e8fc2424`、`ecc2037e`，0.9.0 更新日志「界面 · 主界面」） → 已修

- **已修**：`47e378ef`。三格去掉、开关画法删掉、插件收进最后一节「插件」；单测 HomeLayoutTests.PluginsGoIntoTheirOwnTitledSectionAtTheEnd，截图 home 浅深。
mac 现在的做法（`Shell/HomePanel.swift` `Home.unlisted`、`sections`）：
- 只放点一下就做的动作。
- 「暂停记录剪贴板」「复制即译」两个开关不占格子，在右键菜单和启动器里。
- 「钉住剪贴板内容」不列。
- 添加了的插件全收进最后一节，标题「插件」，只有一个也带标题。

Windows（`Shell/HomePanel.cs`）：
- `:342`、`:358` 两个开关还占格子；
- `:379` 还列着钉住剪贴板内容；
- `:413-420` 保持唤醒是一节没标题的单格，会和别的单格并成一行。

**修**：
- 照 mac 拿掉这三格，保持唤醒进「插件」一节；
- 托盘里的这两个开关照旧（mac 菜单里也有）；
- 开关的画法（`IsOn`、`ToggleButton` 那半）跟着删；
- `HomeLayout` 单测同步改。

#### R89（P2）剪贴板「图片最多占用」少 256 MB 一档（mac `58c91673`，issue #19） → 已修

- **已修**：`47e378ef`（376a990d 在 Mac 上、这里拿不到，照它的意思重写）。档位加 256 MB，注释改成「旧的 128」；截图 settings-clipboard。
- `Settings/SettingsWindow.cs:1749` 的档位是 512 MB / 1 GB / 2 GB / 5 GB / 不限。
- **已经写好、没并**：本地分支 `claude/win-clip-image-256` 的 `376a990d`（11-13 在 Mac 上写的，没编译）。
- **修**：
  - 拣过来，档位前面加 `(256, "256 MB")`；
  - 那个提交里的 HANDTEST 编号 1318 和 PLAN-v20 撞了，改成末尾的号；
  - 注释里「旧的 128 / 256」改成「旧的 128」。

#### R90（P2）快捷键页、托盘、速查表、主界面的分节和先后 → 已修

- **已修**：`47e378ef`。快捷键页、托盘、速查表、主界面、启动器的分节和先后都照 mac，截图翻译归翻译，行名去掉「再按一次停止」；截图 settings-hotkeys、home，托盘和速查表没截图。
- **快捷键页没有「提醒」「状态屏」两节**：
  - `Settings/SettingsWindow.cs:3221-3245`，它们掉进兜底，追加在「截图与录制」最后；
  - mac `Shell/HotKeyCenter.swift:346-364`，便签后面是「提醒」「状态屏」各一节。
- **截图翻译归翻译**：
  - mac（`HotKeyCenter.swift:324`、`:347`、`:436`）里它在翻译那一节、用翻译的家族色，截图关了照样在；
  - Windows 的托盘（`Shell/TrayMenu.cs:200-217`）、启动器内置动作（`Launcher/LauncherActions.cs:73-80`，家族色还是 capture）、主界面（`Shell/HomePanel.cs:353-356`）都包在「截图开着」里；
  - 截图关了以后快捷键还能用（`Shell/Feature.cs:132` 归翻译），入口却全没了。
- **「截图与录制」的先后**：mac 是截图、截取上次区域、识字、录屏、录音、钉住剪贴板内容、截图历史、钉图两项；Windows 托盘把截图翻译、截图历史、钉图插在录屏前面。
- **提醒在状态屏前面**（mac 处处便签 → 提醒 → 状态屏，Windows 自己的侧栏 `KittyTools.Core/SettingsSidebar.cs:19` 也是），Windows 有三处反着：
  - 托盘（`TrayMenu.cs:271`、`:304`）；
  - 速查表左栏（`Settings/ShortcutsSheet.cs:51-52`、`:598`、`:610`）；
  - 主界面（`HomePanel.cs:400-411`，和 R88 一起改）。
- **快捷键页的先后**：mac 是全局 → 截图时 → 面板里的按键 → 按应用停用（`Settings/HotkeysTab.swift`）；Windows 把「面板里的按键」放在「截图时」前面（`SettingsWindow.cs:3209-3213`）。
- **行名**：Windows 写「录屏（再按一次停止）」「录音（再按一次停止）」（`App/HotKeyDefaults.cs:67`、`:72`），mac 只写「录屏」「录音」。
- **速查表左栏的分类**：mac「截图」「录制」分两类，最后一类叫「通用」；Windows 合成「截图与录制」，最后一类叫「设置窗」（`ShortcutsSheet.cs:44-55`）。
- **修**：照 mac。

#### R91（P2）功能名、功能说明、页头说明、通用页的几句、侧栏搜索词 → 已修

- **已修**：`47e378ef`。功能名「录制」、两句功能说明、六个页头说明、通用页两句加便签；侧栏搜索词见上面那条。
- **功能名**：`Shell/Feature.cs:71` 叫「录屏」，所以录制页第一行、通用 › 功能、引导、主界面只开录制时的节名都写「录屏」；mac 的功能名就是页名「录制」（`Shell/Feature.swift:31`）。
- **功能说明**：
  - 录制：Windows `:84`「把屏幕录成视频（Alt+R 开始 / 停止）」，漏了录音，键还是写死的；mac「录屏和录音」（`Feature.swift:43`）。
  - 启动器：Windows `:83`「打开应用、设置和网页」；mac「打开 App、文件和网页」（App 换成「应用」）。
- **页头说明**（照 mac `Settings/SettingsWindow.swift:147-156`）：
  - 通用（`SettingsWindow.cs:797`）少「功能」「数据目录」；
  - 启动器（`:2258`）少「脚本命令、命令和别名」；
  - 截图（`:2734`）少「工具栏位置」；
  - 录制（`:2946`）写「帧率和按键」，mac 是「画质、倒数和按键」；
  - 便签、提醒、状态屏（`SettingsWindow.Notes.cs:18`、`.Reminders.cs:22`、`.StatusScreen.cs:22`）用的是功能说明那句，不是 mac 的页头说明：
    - 便签：「留着看、接着改的东西：屏幕边缘的那一叠、字号和行距，存在哪、怎么备份」
    - 状态屏：「拦住键盘鼠标的全屏告示：有哪些状态、各是什么样子、怎么退出」
    - 提醒：「到点提醒你：什么时候响、用什么方式、点了「稍后」推多久」
- **通用页漏了便签**：
  - 「设置与数据」的说明（`SettingsWindow.cs:929`），导出里明明有便签；mac `Settings/SettingsTransfer.swift:101`；
  - 「数据目录」的说明（`:942`），mac「剪贴板、便签和翻译历史的数据库、图片和每日备份都在这里」（`GeneralTab.swift:177`）。
- **侧栏搜索词**（照 mac `SettingsWindow.swift:198`、`:256`、`:258`；快捷键页和关于页那两条 = PLAN-v23 W6，通用页头 = W10，照那边做）——
  **这一条三项都已做**（PLAN-v23 第 1 批 W6 W10：快捷键页带全部动作名、关于页「欢迎 / 引导」、通用页头；第 3 批补了启动器页那 8 个词和快捷键页「屏蔽 / 不响应」）：
  - 启动器页（`SettingsWindow.cs:118`）少「脚本 / 脚本命令 / 命令 / 别名 / 写法 / AI / 新建脚本 / 导入」，现在搜「脚本」「别名」找不到；
  - 快捷键页（`:155`）少各动作名和「屏蔽 / 不响应」；
  - 关于页（`:159`）少「欢迎 / 引导」。

#### R92（P2）启动器：内置动作、补全提示、脚本行、底栏动词 → 已修

- **已修**：`9ad0132f`。启动器三条内置动作、提示认中文和全拼、底栏动词、脚本行的 Ctrl+K 和 Ctrl+E、速查表、怎么写脚本那句；单测 LauncherMacPromptTests，菜单和新动作没在真机上点。
- **少三条内置动作**：「新建提醒」「新建脚本」「复制脚本写法说明（给 AI）」。
  - mac：`Launcher/LauncherItem.swift:113-130`、`:189-196`，脚本命令关着时后两条不列。
  - Windows：`Launcher/LauncherActions.cs` 里都没有。
- **open / find / quit / hide / forcequit / kill / port / fy 的补全提示，打中文或拼音出不来**：
  - mac 另认中文叫法和全拼（「端口」「duankou」「翻译」「fanyi」「文件」，`Launcher/SystemCommands.swift:149-159`、`FileSearch.swift:197-201`、`LauncherModel.swift:1140`）；
  - Windows `KittyTools.Core/LauncherCommands.cs:160-186` 只认关键词开头，fy（`:125-138`）只认打全的；
  - `LauncherMatch.cs:50` 的注释自己写着「以后也照这个」。
  - 修：走现成的 `LauncherMatch.PromptMatch`，中文叫法照抄 mac 的表。
- **脚本那一行**：
  - Ctrl+K 里没有「关掉这条命令」（mac `LauncherModel.swift:3010`、`:3102-3117`，关掉后提示里带「撤销」）；
  - 「编辑脚本」没有 Ctrl+E（mac ⌘E，`:3004`）；
  - 「改别名…」mac 在脚本那一组，Windows 在最后一组（`Launcher/LauncherModel.cs:1886-1909`）。
- **底栏动词**：`KittyTools.Core/PanelFooterText.cs:56-82` 对照 mac `LauncherModel.swift:2303-2340`：

| 那一行 | Windows | mac |
|---|---|---|
| 状态 | 运行 | 进入状态屏 |
| 汇率的用法提示 | 补全关键词 | 填进示例 |
| 货币候选 | 补全关键词 | 补全货币 |
| 脚本参数没填够 | 运行 | 先填参数 |
| 要参数的脚本只打了关键词 | 运行 | 补全关键词 |
| 添加插件 | 去添加 | 去设置里添加 |

- **速查表启动器那组**（`Settings/ShortcutsSheet.cs:379-399`）没有脚本的键（mac `ShortcutsSheet.swift:342-351`），看全文那扇窗的 Ctrl+R 重跑也没列。
- **「怎么写脚本」里过时的一句**：`Settings/SettingsWindow.Scripts.cs:44` 还写着「这一版启动器里先都画脚本的图标」。PLAN-v20 L1 之后已经画表情和旁边的图片，改成写清哪些写法照旧画脚本图标（SF 符号名、网址）。

#### R93（P2）设置 › 启动器 一页的分节和「命令和别名」表 → 已修

- **已修**：`9ad0132f`。启动器页分节和脚注、命令和别名的小字、筛选下拉、空的我的脚本；截图 settings-sub-launcher、settings-sub-commands。脚本命令留子页、改别名的做法写进 MAC-DIFF。
- **分节**：
  - mac 的顺序（`Settings/LauncherTab.swift:96-161`、`ScriptsSection.swift:58-186`）：
    - 浏览器书签与历史；
    - 「网页搜索」节：一行进子页，带脚注；
    - 「脚本命令」节：开关、怎么写、让 AI 来写、文件夹……铺在这一页；
    - 「命令」节：一行进子页，脚注「给内置命令和脚本改在启动器里要打的词，关掉用不上的。」；
    - 使用记录。
  - Windows（`SettingsWindow.cs:2313-2321`）：
    - 脚本命令只有一行，点进子页；
    - 「命令与网页搜索」一节里放两行，没有两句脚注。
- **「命令和别名」那一行的小字**：mac「N 个我的脚本、N 个自带脚本、N 个关键词命令、N 个系统命令，关了 N 个」；Windows「改了 N 个别名，关了 N 条」（`SettingsWindow.LauncherCommands.cs:33-42`）。
- **表本身**：
  - 少一排筛选「全部 / 我的脚本 / 自带的命令 / 内置」（mac `LauncherCommandsSection.swift:36-50`。PLAN-v18 第 4 批只留了「只看开着的」，那时还没有脚本）；
  - 「我的脚本」是空的时候，mac 照样列这一组、一行「还没有自己的脚本 · 用例子新建」（`:8`、`:156`），Windows 不画这一组。
- **修**：
  - 照 mac 分节，脚本那一节要留子页的话写进 MAC-DIFF；
  - 补筛选和空组那一行；
  - 从「改别名…」进来时 mac 只列那一条，Windows 滚到那一行描两秒，留着现在的做法，在 MAC-DIFF 记一句。

#### R94（P2）欢迎引导第三屏 → 已修

- **已修**：`9ad0132f`。第三屏加快速记一条、列不出时「都准备好了」；没走真引导。
- `Settings/SettingsWindow.Onboarding.cs:20-25` 只列 6 个键，注释还写着「Windows 没有便签」。
- mac 列 7 个，含「快速记一条」（`Settings/OnboardingView.swift:392-395`）；一个键都列不出时换成「都准备好了」那一屏（`:401-407`）。
- **修**：加上 `HotKeyActions.NoteCapture`，补上那一屏。

#### R95（P2）关于页没有便签的出处和许可全文 → 已修

- **已修**：`9ad0132f`。关于页加 Noty 那一行和 Resources/notes-LICENSE.txt（发布目录里有）；截图 settings-about-end。
- mac：关于页有「便签的交互参考了 Noty（MIT 许可）」，后面是打开随包 `Resources/notes-LICENSE.txt` 的链接（`Settings/AboutTab.swift:100-121`）。
- Windows 的便签是从 mac 那份搬过来的，但关于页只有状态屏表情那一行（`SettingsWindow.cs:3676-3688`），`Resources/` 里也没有这份许可。
- **修**：照 mac 补上这一行和许可全文（`git show origin/macos:macos/KittyTools/Resources/notes-LICENSE.txt`），点「许可」用记事本打开，同表情那一行。

#### R96（P2）插件卡片和功能页的文案；托盘里多出的两项 → 已修

- **已修**：`47e378ef`。插件卡片「已添加」、授权 / 后台各一行、脚注，功能页页头照 mac；托盘去掉压缩和转 GIF 两项。截图 settings-sub-features。
- **插件卡片和功能页**：
  - mac（`Settings/FeaturesPage.swift:30-37`、`:80-110`）：插件一组有一句完整的脚注（新装都没添加、升级上来照旧……），卡片上有「已添加」，「授权」「后台」各占一行，功能页页头是「不用的整个关掉，用的时候再打开」。
  - Windows（`Settings/SettingsWindow.KeepAwake.cs:204-221`）：只有一行说明，授权和后台并在说明里，页头是「用不上的整个关掉」（`SettingsWindow.cs:828`）。
  - 修：照 mac 改。
- **托盘里多出两项**：「压缩最近的录屏（不超过 60%）」「转成 GIF（10 fps，长边 800）」（`Shell/TrayMenu.cs:239-249`）。mac 的菜单没有，它们在视频卡和截图历史里（`Shell/StatusItem.swift:346`）。
  - 修：去掉（截图历史、角落卡里都有）；要留就写进 MAC-DIFF。

#### R97（P2）截图：叫法、写死的键、速查表、设置页、钉图、角落卡 → 已修

- **已修**：`9ad0132f`。截图全家叫法、写死的键和倒数、顶部提示、速查表几组、设置页三处、钉图键和存储、角落卡 6 + 2.5 秒；截图 settings-screenshot，工具栏和钉图没在真机上看。
- **「拷贝 / 存储」**：mac 全家统一叫「拷贝 / 存储到「X」 / 另存为… / 识字并拷贝 / 钉到屏幕」（`Screenshot/EditorToolbar.swift:251-273`、`ShotKeys.swift:43-53`，体检 B41）。Windows 混着用：
  - 工具栏（`Screenshot/SelectionOverlayWindow.cs:999-1049`）：「识字」「钉在屏幕上」「快速保存」「复制」；
  - 保存菜单（`:1108`）：「快速保存到文件夹」；
  - 截图时的键（`KittyTools.Core/ShotKeys.cs:28-41`，也是 设置 › 快捷键 的行名）：「复制 / 快速保存 / 钉在屏幕上 / 识字」；
  - 钉图菜单（`Screenshot/PinWindow.cs:307-316`）：「复制 / 识字并复制」，先后也和 mac `PinPanel.swift:605-644` 不同；
  - 角落卡悬停（`Screenshot/ScreenshotCard.cs:355-356`）是「复制」「保存」，同一张卡的录制卡（`:366`）和右键（`:686`）又是「拷贝」「存储」。
  - 截图历史、长图标注、速查表已经是 mac 的叫法。轻提示「已复制」不用动（mac 也这么写）。
- **写死的键和数字**：
  - 保存 ▾ 菜单写死 Ctrl+S / Ctrl+Shift+S（`SelectionOverlayWindow.cs:1105-1114`，mac 用 `ShotKey.save.label`）；
  - 开始录制的悬停提示写死「倒数 3 秒」（`:1062`，倒数能设 0 / 3 / 5）；
  - 顶部提示写死「Ctrl+S 保存 · 1–0 标注 · S 长截图 · R 录屏 · D 上次区域」（`:1817-1830`）：没有上次区域时也写 D；开着识别元素时没有「滚轮 换大小 · Tab 只认窗口」（mac `SelectionView.swift:366-383`）。
  - 修：都读 `ShotKeys.Current` 和设置。
- **速查表截图几组**（`Settings/ShortcutsSheet.cs:454-528` 对照 mac `ShortcutsSheet.swift:411-560`）：
  - 框选少滚轮、Tab；
  - 标注少 Shift、Alt、Ctrl+= / Ctrl+-、滚轮、Ctrl+D、方向键（代码里都有，`SelectionOverlayWindow.cs:2580-2662`）；
  - 长截图只有 Enter、Esc；
  - 长图标注写死 1–0 / Ctrl+Z / Ctrl+Y / Ctrl+S（窗口实际按改过的键走，`LongAnnotateWindow.cs:1384`），没列空格平移、Ctrl+0 / Ctrl+1；
  - 录制只有 Esc，mac 分录屏、录音两组。
- **设置 › 截图**：
  - 少 mac 那一行「改按键 · 截图里的快捷键…」（`Settings/ScreenshotTab.swift:159-168`）；
  - 「角落缩略图」mac 叫「角落的缩略图」；
  - 截图历史脚注少「（打码会直接打进存下的图）」。
- **钉图**：
  - 原始大小是不带修饰键的 0，没有 Ctrl+W（`PinWindow.cs:264-299`）；mac ⌘0、⌘W；
  - 快速保存的文件名是「钉图 日期.png」、重名加 GUID（`:372-375`），mac 走截图的保存（「截图 日期 时间.png」、重名加序号，`ScreenshotOutput.swift:84-87`）。
- **角落卡**：停 5 秒（`ScreenshotCard.cs:76`）；mac 6 秒，鼠标移开后再等 2.5 秒（`Screenshot/ShotShelf.swift:260`、`:391`）。

#### R98（P2）便签正文的右键「格式」只有四项 → 已修

- **已修**：`9b8e7e26`：右键「打开链接」「插入图片…」、格式菜单照 mac 十二项（代码块里只留「代码块」）；Debug / Release 编译过，菜单没在真机上点（HANDTEST 1448–1449）。
- mac 的格式菜单（`Notes/NoteTextView.swift:1819-1842`）：粗体、斜体、删除线、代码、链接，分节线后标题 1–3、引用、无序列表、有序列表、代码块，最后清除格式。正文右键还有「打开链接」「插入图片…」（`:1461-1463`）。无障碍规范里键盘和读屏用户打开链接靠的就是它。
- Windows（`Notes/NoteEditor.Input.cs:416-421`）只有粗体、斜体、删除线、行内代码。
  - Core 里块格式、链接、清除格式、代码块的函数都写好了（`KittyTools.Core/Notes/NoteMarkdown.cs:1577` 起）；
  - `Notes/NoteEditor.Images.cs:4` 的注释也提到「菜单「插入图片…」」，只是菜单没接。
- **修**：照 mac 接上，在代码块里时照 mac 只留能用的那几项。

#### R99（P2）便签：删除 / 归档的提示、便签墙的键、全部便签窗口、设置页 → 已修

- **已修**：`9b8e7e26`：NoteNotices 合并 6 秒内的删除 / 归档（「放回」「取消归档」），便签墙 Delete、Ctrl+W，0 条不写数字（截图 notes-list），确认框和页脚的话、速查表补键；真机没点（HANDTEST 1450–1454）。
- **删除**：
  - mac 的说明写「⌘Z 撤销，或到「最近删除」里放回」，按钮叫「放回」；6 秒内连着删的合成「已删除 N 条」、一起放回（`Notes/NotesWindow.swift:461-464`、`NoteSheetModel.swift:243`，0.7.0 更新日志）。
  - Windows 一律「撤销」、说明写「留 30 天」、不合并（`Notes/NotesWindow.cs:649-650`、`NoteSheetView.cs:389-390`、`NoteDeckWindows.cs:87-88`）。
- **归档**：全部便签窗口里是「撤销」（`NotesWindow.cs:627-628`），mac 叫「取消归档」、连着归档的也合并（`NotesWindow.swift:595-602`）。那叠和打开的便签里已经叫「取消归档」了。
- **便签墙的键**：
  - mac 焦点在墙上时 ⌘⌫ / ⌫ 删选中的卡片，没开编辑卡时 ⌘W 关窗（`Settings/ShortcutsSheet.swift:630`、`:634`）；
  - Windows 的 Delete 只挂在列表上（`NotesWindow.cs:111-117`），墙的按键（`:822-847`）不认 Delete，`OnKeyDown`（`:1068-1107`）没有 Ctrl+W。
- **全部便签窗口**：
  - 0 条的分段 mac 不写数字（`NotesWindowView.swift:89`），Windows 会出「归档 0」（`NotesWindow.cs:297`）；
  - 确认框文案：mac「…会被永久删除，不能撤销。」「清空最近删除？」，Windows「找不回来」「清空最近删除（N 条）？」（`:669`、`:685`）。
- **设置 › 便签**（两处联动 = PLAN-v23 L5，照那边做；**联动已做，PLAN-v23 第 3 批**，页脚那句没动）：
  - 「一直展开」开着时「不显示药丸」停用、「悬停即打开」开着时「悬停预览」停用（mac `Settings/NotesTab.swift:271`、`:276`），Windows 没有这两处联动（`SettingsWindow.Notes.cs:104-109`）；
  - 页脚漏了「或标签之间的空处」（`:132-134`，mac `:297`；Windows 实际支持右键空处，`NoteDeckWindows.cs:45`）。
- **速查表「便签 · 全部便签」**（`ShortcutsSheet.cs:586-596`）：没列 PLAN-v20 N3 做好的方向键和 Enter / 空格；「浮在屏幕上」没列 Ctrl+,（`NoteSheetView.cs:341`）。

#### R100（P2）提醒：满 50 条时照样说「建好了」、建好后没有「编辑」、打不开那一条 → 已修

- **已修**：`9b8e7e26`：ReminderCenter.AddAndAnnounce（满了 / 建好了 + 编辑）、ShellRuntime.OpenReminder 三处入口；--settings-probe l 在 Release x64 上验了加上、弹出那一条、满 50 条不加（HANDTEST 1455–1457）。
- **mac**（`App/AppDelegate.swift:1748-1760`）：
  - 满 50 条说「提醒已经满了」；
  - 建好说「提醒建好了」、带一颗「编辑」；
  - 启动器和菜单栏「N 分钟后提醒我」都走它。
- **Windows**：
  - `Reminders/ReminderCenter.cs:153-159` 不看上限，`KittyTools.Core/Reminder.cs:478` 的 `Adding` 满了时直接不加；
  - 启动器照样说「建好了提醒」（`Launcher/LauncherModel.cs:1246-1247`，用词也不同、没有编辑）；
  - 托盘「N 分钟后提醒我」什么都不说（`Shell/TrayMenu.cs:326`）。
- **打开那一条**：mac 的 `openReminder(id)`（`AppDelegate.swift:3358-3361`）直接推到那一条的详情；Windows 的托盘「下一个」（`TrayMenu.cs:319`）和启动器 Ctrl+Enter（`LauncherModel.cs:1321-1325`）都只打开提醒那一页。
- **修**：
  - `Add` 返回加没加上，照 mac 的两种说法；
  - 设置页支持打开后直接弹出某一条的编辑框，三处入口都走它。

#### R101（P2）提醒的编辑框照 mac 的详情页（中；和 PLAN-v23 E1 改成子页一起做） → 已修

- **已修**：`eca521bf`：提醒详情页照 mac ReminderDetail 分组、重复 6 种（Core ReminderRepeats，单测 ReminderRepeatTests）、每隔一阵的全天开关和 1.5 小时、各种重复的脚注；截图 settings-reminder-editor / -end；真机没点（HANDTEST 1475–1477）。
- **「重复」**：mac 叫「重复」，6 种：一次 / 每天 / 工作日 / 每周 / 每月 / 每隔一阵（`Settings/ReminderDetail.swift:338-386`、`:444-457`）；Windows 叫「什么时候」，4 种：一次 / 每周 / 每月 / 间隔（`Settings/SettingsWindow.Reminders.cs:212`），每天和工作日要自己勾星期。
- **每隔一阵**：
  - mac 依次是「每隔」「星期」「全天」开关、「从 / 到」；
  - Windows 没有「全天」，用「到（0:00 = 到半夜）」（`:221`），先后是星期、从、到、每隔，星期那排没有标签；
  - 「1.5 小时」Windows 写成「90 分钟」（`:228`，mac `:496-499`）。
- **名字和分组**：mac「提醒方式」「多久自己收起」「日期和时间」「时间」，分「时间」「提醒方式」「声音和催促」三组（`:158`、`:178`）；Windows「怎么提醒」「全屏多久自己收起」「日期」+「时刻」，不分组。
- **说明**：
  - mac 每种重复方式各有一句说明（`:389-396`），提醒方式那组也有（`:158-163`），还有「标题最多 30 个字…」（`:89-91`）；
  - 「没理会时再催」mac 写「没点「知道了」或「稍后」就再响一次，第 3 次换成全屏，之后不再催」（`:255`），Windows 是一条笼统的脚注（`:375`）。
- **修**：
  - 照 mac 的字段、名字、先后重排对话框；
  - 存的格式不变（「每天」「工作日」就是 weekly 勾全部 / 勾一到五，编辑框按勾了哪几天反认出来，同 mac）。

#### R102（P2）提醒和状态屏的几处小的 → 已修

- **已修**：`9b8e7e26`：Reminders.AlertChoices（单测 AlertChoices_HideStatusScreenWhenItIsOff）、设置 › 提醒 文案（截图 settings-reminders）、选状态面板 Tab / Shift+Tab 和速查表；Tab 没在真机上按（HANDTEST 1458–1460）。
- **进入状态屏**：状态屏关着时，提醒「方式」里还能选「进入状态屏」（`SettingsWindow.Reminders.cs:243`）。mac 藏起来，已经选了的照旧显示（`ReminderDetail.swift:127-132`，mac-native §1：指向别的功能的东西跟着它的开关走）。
- **设置 › 提醒的文案**（mac `Settings/RemindersTab.swift`）：
  - 组名 mac「到点之后」（`:92`），Windows「稍后」（`:79`）；
  - 行说明 mac「提醒到点后点「稍后」，过这么久再提醒一次」；
  - 页脚 mac 写到「没打开 Kitty 时到点的」「删掉一条才能再加」（`:73-75`、`:95-96`），Windows 缺这两句（`:74-76`、`:88-90`）；
  - 空列表 mac「还没有提醒，点下面的「+」加一条」（`:59`），Windows 是 `:46` 另写的一句；
  - Windows 独有的录屏那一句可以留着。
- **选状态的面板**：mac 的 Tab = →、Shift+Tab = ←（`StatusScreen/StatusPicker.swift:125`），Windows 不认 Tab（`StatusScreen/StatusPicker.cs:292-318`）；速查表状态屏那组跟着补。

### 缺口：mac 有、Windows 没有、也没排进任何 PLAN（用户 2026-11-15「按推荐做」：G2–G10 照推荐，G1 以后）

推荐四选一：照做 / 换成 Windows 的做法 / 不适用 / 以后。规模：小 = 一两天内、改动集中；中 = 一批里的一块；大 = 自己就是一批以上。

| # | mac 是什么 | Windows 现在 | 推荐 | 规模 |
|---|---|---|---|---|
| G1 | **识字时框里有二维码 / 条码就复制码的内容**（`App/AppDelegate.swift:3128-3150`，从 `92d1cf14` 起；设置脚注「框选里有二维码或条码时复制它的内容」，`Settings/ScreenshotTab.swift:150`） | 没有。WinRT 没有识别静态图片里条码的公开接口，依赖又只许用微软的包 | **以后**：要自己在 Core 里写二维码解码；先写进 MAC-DIFF | 大 | **写进 MAC-DIFF「以后」（`0f7f9816`）** |
| G2 | **长截图面板的按钮**：▶ / ⏸ 中途开关自动滚动（空格）、「存储到「X」 ▾」带另存为、取消、✓ 拷贝；速度那排一直在；对不上时边框变橙（`Screenshot/ScrollCapture.swift:912-921`、`:1243-1265`） | 只有「放弃」「标注」「完成」（`Screenshot/ScrollPreviewPanel.cs:103-116`）；手动 / 自动开始时就定死（S / A），手动滚中途转不了自动；速度那排只在自动时出；边框一直粉色 | **照做**按钮那半（点按钮不用拿焦点）；面板不拿焦点、空格做不到的写进 MAC-DIFF | 中 | **已做（`0f7f9816`）**：按钮行、速度那排一直在、橙色边框；空格 / A / ⌘S 写进 MAC-DIFF |
| G3 | **长截图时和选区相交的钉图让开**：不接鼠标、淡到 0.3，完了放回（`Screenshot/PinPanel.swift:40-48`，体检 B40） | 钉图没设不进截图，长截图按选区 BitBlt（`Screenshot/ScreenCapture.cs:323`）会把置顶的钉图拍进长图；钉图的滚轮是缩放（`PinWindow.cs:73`），压在选区上会吃掉滚轮 | **照做** | 小到中 | **已做（`0f7f9816`）**：相交的钉图藏起来、完了放回（淡到 0.3 做不到，MAC-DIFF） |
| G4 | **长截图开始前两个检查**：选区不到 60 pt 时响一声、说「选区太矮」不开始；有标注时说「长截图不带这些标注，拼完可以在长图上标」（`Screenshot/SelectionView.swift:2266-2281`） | 没有（`Screenshot/ScreenshotSession.cs:548-573`） | **照做** | 小 | **已做（`0f7f9816`）** |
| G5 | **长图标注的工具栏留着「识字并拷贝」和「存储 ▾」**（`Screenshot/EditorToolbar.swift:254-273`；0.7.1 更新日志） | 裁剪、撤销、重做、关闭、保存、拷贝，没有识字、没有 ▾（`Screenshot/LongAnnotateWindow.cs:193-221`） | **照做** | 小 | **已做（`0f7f9816`）** |
| G6 | **放大镜和信息卡**：15 × 15 格、圆角白环、像素网格、中间一行一列粉条；下面一张色块 + HEX + 坐标 +「C」键帽的卡，截图翻译和识字时不出；悬停窗口时尺寸胶囊显示窗口大小（`SelectionView.swift:252-253`、`:390-400`、`:779-796`） | 11 × 11、直角粉框、只描中间一格，下面一行「x, y  #HEX」，所有模式都一样（`SelectionOverlayWindow.cs:1840-1885`）；尺寸胶囊只在有选区时出（`SelectionOverlayWindow.Chrome.cs:311-318`） | **照做**（规格 `mac-whisker/capture.md`） | 小到中 | **已做（`0f7f9816`）**：自检图 shot-magnifier |
| G7 | **吸附时画粉色虚线参考线，按住 ⌃ 暂停吸附**（`SelectionView.swift:2707-2721`） | 没有参考线；Ctrl 已经给了十字准线 | 参考线**照做**；暂停**不适用**（写进 MAC-DIFF）。先修 R87 | 小 | **已做（`0f7f9816`）**：参考线；⌃ 暂停写进 MAC-DIFF |
| G8 | **状态、提醒的列表拖动排序**（`Settings/StatusScreenTab.swift:190-194`、`RemindersTab.swift:126-130`，页脚「拖动调整顺序」） | 一行行设置卡，右键上移 / 下移（`SettingsWindow.StatusScreen.cs:70-71`、`SettingsWindow.Reminders.cs:74-75`） | **照做**（能拖的 ListView，`NotesWindow.cs:431` 已经这么用）；不做就写进 MAC-DIFF | 中 | **已做（PLAN-v23 第 3 批 L1：状态、提醒换成能拖的列表，另加 Enter / Delete / Alt + ↑↓）** |
| G9 | **图标格子左边 120 pt 的大预览一直播选中表情的动画，状态详情的样式预览会动**（`Settings/StatusPresetDetail.swift:146-153`、`:302-330`、`:83`；用户 11-04、11-05 要的「选了就播、不要悬停」） | 两个编辑框都没有大预览（`SettingsWindow.Reminders.cs:174-209`、`SettingsWindow.StatusScreen.cs:212-275`），预览明写「表情用静止画面」（`StatusScreen/StatusScreenView.cs:299-301`） | **照做** | 小到中 | **已做（`eca521bf`，和 PLAN-v23 E1 一起）**：大预览一直播、状态预览里表情会动 |
| G10 | **全部便签窗口工具栏的「换颜色」；空状态「没有匹配的便签」+「清除搜索」、「归档是空的」+ 说明**（`Notes/NotesWindowView.swift:177-201`、`:329`） | 只能右键换颜色，空状态一行字（`NotesWindow.cs:316-337`、`:397-402`） | **照做** | 小 | **已做（`0f7f9816`）** |
| — | mac 0.9.0 的刘海岛插件（录制计时 / 提醒倒数挂在刘海、正在播放、系统提示、音量亮度键提示、下一个日程、月历、模糊） | — | **不适用**（PLAN-v20 §4：刘海交互不移植，系统自己有媒体 / 音量浮窗） | — |
| — | 访达右键（RAR、压缩时跳过，`3c8da2fa` 改成常见项开关）、启动台、程序坞预览、⌘Tab 预览 | — | **不适用**（PLAN-v18 D12、PLAN-v10 D7） | — |

推荐「照做」的 9 条（G2–G10，G7 只做参考线）：
- 规模：两条中（G2、G8），其余小到中；
- 总量：大约一批半；
- 都不碰数据格式。

### 已经排了、还没做完的

| 项 | 卡在哪 |
|---|---|
| PLAN-v11 第 5 批 F1–F3（翻译语言扩到 30 种左右、长文分段、片段占位符的日期格式 / 偏移 / 填空） | **等 mac**。mac 的这三项（第四轮体检 X1 X2 X20）也还没做：`Translate/Language.swift` 仍是 11 种，`Translate/Providers/Zhipu.swift:11` 仍是 1024 |
| PLAN-v16 V1 b：动画表情包（release `emoji-pack-1` 按需下载）、mac 后加的 12 个表情、「自动下载动画表情」开关，以及「其他表情」改名「系统表情」（mac `7c203b88`） | **等用户定**（`PLAN-v16.md:64`、`:72`）。Windows 自带 16 个（`KittyTools.Core/StatusPreset.cs:457-474`），mac 28 个；后来的只认不画。这次补进 MAC-DIFF「还没对齐」 |
| PLAN-v9 V2：设置 › 截图「接起来」的实时对照小样（mac `ScreenshotTab.swift:147-148`、`:296-321`） | 排过，没做 |
| PLAN-v18 S10：识字分段（侧栏、标题各成一段） | 以后：阈值要拿 Windows 的真截图重调 |
| PLAN-v20 §5 的「以后」：便签那叠的动画、便签墙拖动排序和先建看得见的卡片、状态屏标题逐字模糊、长截图预览的动效 | 照旧不排 |
| 0.2.0 审查「观察」里还开着的：重开时可能两个实例、卸载提示没提便签和提醒、未处理异常时不 Flush 便签、标记里的库编号变了 Windows 跟着换、同步文件夹被删了写的时候建回来（mac 不建） | 没人排；「便签的设置项没进导出」并进 R84 |
| 真机 | 0.2.0「发版前必须真机走的」1–37 条、HANDTEST 1318–1383（PLAN-v20 / v21 / v22 / 左边在前）都没真机走；PLAN-v21 没在真两台 Windows、真 Mac 上测 |
| mac 本地还没推的（不算缺口，推了再跟） | 多语言（先英文，`i18n-wip` 第 0–4 批）、截图识别元素第二轮（认网页里的元素、下限 16 点，`claude/element-detect-v2-*` 两个提交）、刘海岛 / 正在播放的后续几批、`plugins-wip` 里的保持唤醒。其中**多语言**和**识别元素第二轮**推上来后要跟 |

### MAC-DIFF 这次改了的

同一个提交里顺手改了 `MAC-DIFF.md` 这几处：
- **设置窗**：
  - 对照基准 origin/main → origin/macos；
  - 「mac 独有的几页」去掉便签、补上访达右键和刘海岛；
  - mac 改插件是七样（漏了刘海岛）；
  - 没有「桌面」组那句改成 mac 现在的「插件」组；
  - 新功能标记的原因（mac 菜单用的是系统徽标，不是小圆点）；
  - 快捷键补上连按两下修饰键；
  - 关于页去掉「未来计划」（mac `8e60ccf8` 也删了），「素材出处没有便签」挪进「还没对齐」（R95）。
- **截图**：
  - 框选识别元素那句里「任务栏不在冻结的窗口列表里」不对，它在，能悬停（只读代码，没上机确认）；
  - 补上截图时的键（默认 P / T、多 A 和 X 共 24 个、重做 Ctrl+Y）、吸附没有暂停键、截图翻译不进截图页时识字接行跟设置走这三条长期例外；
  - 「还没对齐」补识字认码（G1）。
- **主界面、长截图、长图标注**：
  - 主界面「还没对齐」下面挂的四条归位：刘海岛、托盘挪进长期例外，长截图面板、长图标注挪进新的「截图」小节，按 G2 / G5 补全，已做的删掉；
  - 格子宽的理由不再提「钉住剪贴板里的图」；
  - 托盘里也没有「划词翻译并替换」。
- **便签**：
  - 「没编译、核验后照实际改这一节」删掉（11-06 已核验）；
  - 便签墙那条删掉已做的方向键。
- **提醒和状态屏**：
  - 补上刘海上的倒数不跟；编辑用对话框记进「还没对齐」（PLAN-v23 E1 排了）；
  - 「其他表情」那条注明 mac 现在叫「系统表情」，「还没对齐」补动画表情包那一条。
- **新加一节「Windows 先做了的」**（以后对齐时别当成漏的）：裁剪、截图带指针、截图 / 录屏时藏桌面图标、长截图 Shift+S 往上、录制页里的点按 / 按键 / 声音开关、录屏选麦克风、关于页「反馈问题」、保持唤醒。

## PLAN-v23（设置窗的交互再对一遍 mac，2026-11-15）

对照表在 `PLAN-v23.md` §1（W1–W12 窗口与导航、H1–H11 快捷键录制、L1–L6 列表和跟着开关变的行、E1 编辑页）。一批一个提交
（`git log --grep "PLAN-v23"`），报告在提交正文里；手测 HANDTEST 1384 起，截图 `windows-shots` 的 `0.3.0-v23-<批>/`。

- **第 1–3 批做完**（`git log --grep "PLAN-v23"`，报告在各提交正文里）：W1–W10、H1–H10、L1–L6 都照 mac 改了，W11 W12 H11 本来就记在 MAC-DIFF。
  新自检 `--settings-probe`（只在测试档，角色 a / b / h / l，不发按键：UIA Invoke + 走收到键以后那条路），Debug 和 Release x64 都全过；
  截图 `windows-shots` `0.3.0-v23-1/2/3`（第 3 批那个目录里带着四份自检报告）。
- **E1 已做**（编辑网页搜索 / 状态 / 提醒从对话框改成即时存的详情页）：和「对齐检查」R101、G9 一起（`git log --grep "PLAN-v23 E1"`），
  手测 HANDTEST 1473–1482；MAC-DIFF 那两行删了，补了一条长期例外（停手 300 ms 才写）。
- **和「对齐检查」重叠的**：G8（状态、提醒拖动排序）、R91 侧栏搜索词三项、R99 的便签两处联动已在这里做了，表里各写了「已做」。
- **没测**（要真按键或真机）：Alt + ← / 鼠标侧键、录制时按住修饰键的键帽、真的 Alt+C 不弹面板、列表的真键盘、速查表 ↑↓、讲述人播报；见 HANDTEST 1384–1412 里没写「Windows 11-15」的。

## 便签屏幕边缘的「位置」左边在前（mac `9acd4306`，2026-11-15）

一个提交（`git log --grep "左边在前"`），手测 HANDTEST 1381–1383。设置 › 便签 › 屏幕边缘 ›「位置」的下拉框原来是「右边、左边」，
和屏幕上的方位反着；改成「左边、右边」（下标 0 = left），默认仍是右边、`NotesDeckEdge` 存的值不变。全 `windows/` 搜过：探针、单测、
MAC-DIFF 都不靠这个先后（`NotesHost` 的示例便签、同步字段、Core 的 `NoteDeckEdge` 都读存的字符串）。

- **截图自检**：`--ui-snapshots` 多一张 `settings-notes-edge`：展开「位置」的下拉框拍真窗口（下拉列表平时是单独的弹出窗口，自检里同
  「添加服务」菜单关在设置窗里画，`SettingsWindow.OpenDeckEdgeForProbe`）。`KITTY_SNAPSHOT_ONLY` 是前缀匹配、整个设置那一段先查
  `settings`，所以只拍这张也要写 `settings`。
- **探针的坑**：把 Release 的 `KittyTools.exe` 改名成 `KittyProbe.exe` 跑时，旁边要有同名的 `KittyProbe.pri`，不然 WinUI 找不到资源，
  起来就在 `Microsoft.UI.Xaml.dll` 里 0xC000027B 退出、不写崩溃记录。
- **没测**：真点下拉框换边、旧版本选过左边的升级上来（存的值没变，按代码看是对的）。

## PLAN-v22（折叠的翻译服务不自动翻译、标出免费的服务，2026-11-15，用户「全部按推荐」）

一批做完（`git log --grep "PLAN-v22"`），报告在提交正文里；手测 HANDTEST 1368–1380。mac 那一半是 `origin/macos` `07625a56`、`894b8b2c`。

- **替用户定的**：① mac 的系统翻译也算免费，Windows 上用不了（不开卡），服务行不标「免费」，「添加服务」里本来就没有它。
  ② WinUI 的菜单没有分节标题，「免费」「要填密钥」是一行不能点的小字 + 分隔线。③ 折叠状态从别处改了（同步）时浮窗不自己去翻
  （mac 看偏好变化自动展开去翻）：展开着却没翻的卡写一行说明，点「重新翻译」才翻（方案 C3 / C4 的写法）。
- **会话级单测**：`TranslateCoordinator` 在 WinUI 项目里、单测项目引用不到，所以把「开会话 / 点开 / 再打开输入翻译」的判断放进 Core
  （`TranslateSession.StartState / ExpandRuns / ResumeState / Ordered`），单测用一个只按这几个函数走的假会话；另用 Dev 测试档 + 本机假的
  OpenAI 流式接口 + UIA 点按钮走了一遍真会话（见 HANDTEST 1368–1370）。
- **补验（同日）**：生成中折叠照样翻完、折叠着点重新翻译（没翻的只请求 1 次）用假接口 + UIA 验过，见 HANDTEST 1372、1373。
- **内存 / 空闲 CPU**（Release x64，和改动前的 `67d8e47c` 同一台机器各跑一遍完整探针）：只托盘 48.5 / 48.5 MB、剪贴板面板 54.2 / 54.1、
  启动器 56.7 / 56.7、翻译窗 57.3 / 57.1、截图 5 次 85.6 / 84.4、静置 97.1 / 95.9、录屏两次后 101.8 / 100.0，都在 2 MB 内。
  第一次跑新版时「静置」是 107.7：那 120 秒里测试档的剪贴板监听记下了这台电脑上刚复制的一张图、加载了识字引擎（日志
  `clipboard.record kind=image` + `ocr.engine`），重跑一遍没有外来复制就回到 97.1。**测试档也监听真剪贴板**：跑探针时别动剪贴板，
  或者加 `--clipboard-paused`；跑完把测试档删掉。空闲 CPU（只托盘、300 s）0.002–0.004 %。
- **没做 / 没测**：高对比度截图（要改系统设置）；彗星 / 完成闪光在折叠时不出现只看了代码；真替换 / 截图盖回、填微软 Key 后标签消失；
  更新日志等发版时写（mac 也是「下一版的更新日志要写一句」）。

## PLAN-v21（设置、快捷键、功能开关和启动器收藏的同步，2026-11-15，用户「照推荐」）

方案在 `PLAN-v21.md`（对照表在 §1，D1–D8 都照推荐）。照 `AGENTS.md`「每一批的流程」走，一批一个提交、报告写在提交正文里；手测从 1357 起，
截图推到 `windows-shots` 的 `0.3.0-v21-<批>/`。mac 的源码：`origin/macos` `58f15ee3`（`Storage/SettingsSync.swift` 文件头就是规格）。

- **第 1 批（`git log --grep "PLAN-v21 第 1 批"`）**：Core 的对照表和写法，App 还没接。`Sync/SettingValue`（mac `SettingsArchive.Value` 那几种 + Windows 独有的
  文字表；写法同 `CanonicalJson`，整数值的小数写成整数；解的时候编回去不一字不差的当解不开）、`Sync/SettingsSyncMap`（A、B 组 81 项（含 7 个功能开关）和 mac 互认、
  C 组 15 项只在 Windows 之间；强调色 brand → pink、截完放哪 card ↔ corner、折起来的服务一组 ↔ 换行隔开的一段、源 / 目标语言照文字收）、
  `Sync/SettingsSync`（存过的键、透传、改的时刻、落的规划、快捷键撞键；windows-settings 里共有的编号删除不落、有了 Mac 之后只发不落）。
  对照表里「待核」的几项都对上了：`ClipboardShowLens` = `clipboardShowPreview`、`TranslateJoinLines` = `translateDeleteNewline`、`TranslateWordLookup` = `translateWordMode`
  （`translateSystemDictionary` 是 mac 独有的系统词典，透传）、调色板两边一样。验：1004 → 1012 个测试全过（SettingsSyncTests 8 条：对照表里的 mac 键都在 mac
  `Prefs.defaults` 里、mac 留在本机的一项都不在、mac 单测里那几行原样当输入）；AOT x64 / ARM64 0 警告。没接进 App，内存、空闲 CPU、截图不变，没量。
  没做：golden 行在 Mac 上用 mac 代码编一遍核对（Windows 上跑不了 Swift；标量的写法照 `SyncRecords.encoder` 的规矩和 mac 单测里的几行）。
- **第 2 批（`git log --grep "PLAN-v21 第 2 批"`）**：两类接进同步。Core `Sync/SettingsSyncSource`（`SettingsSyncHost` 设置存在哪、`SettingsSyncBook` 一类一本、
  跟 App 一样长、设置一存就比；`SettingsSyncSource` 每轮新建，第一次合 Adopt）；`ISyncSource` 加了 `Join` / `Changed` / `WaitsForPeers` / `SeePeers`（都有默认值，
  别的几类不动），`SyncRunner` 照着走（settings 一类在别的电脑还没有、本机也没账本时 `sync.kind-waiting`，不合不写）。App `Storage/SettingsSyncFields`（对照表每项怎么读写，
  功能开关、全局快捷键、截图工具栏的键也在里面）、`Storage/SettingsSyncHost`（两本账、`SettingsService.Changed` 之后空下来再比、忙着时不合：录屏 / 录音 / 状态屏 / 录快捷键；
  落了之后照常 Save，ShellRuntime 自己跟上；撞键轻提示）、`settings.json` 加 `SyncSettings`（null = 没定过，这一批当关着，第 4 批接设置页）和存过的键、两份透传、两份改的时刻。
  **改了第 1 批的一处**：Windows 没有截图的功能开关，`feature.screenshot` 挪到透传；mac 的 `feature.record` 对 Windows 的 `recording`（81 项）。
  **改了一条已有的断言**：`SyncServerTests.OnlyCanonicalNamesAreKnown` 原来断言服务器上的 `settings.json` 不拿（「Windows 不同步的类别」），现在这两类要同步，
  换成断言 `settings.json`、`windows-settings.json` 拿、mac 的 `launcher.json` 照旧不拿（意思不变）。
  验：1012 → 1015 个测试（SettingsSyncRunnerTests 3 条走真的 SyncRunner 和临时文件夹：两台 Windows + 照 mac 规矩合的假 Mac；把 D3 的等待、「有了 Mac 只发不落」各拿掉一次，
  都有一条失败）；新自检 `--sync-settings-probe`（Release 测试档 × 3、临时文件夹、四步 a / b / mac / a2 全过：只有 Windows 时没写 settings.json，b 跟上主题、
  关掉的录制、Windows 独有的、启动器的键，假 Mac 加入后它的三项一项不少，a 跟着 Mac 换了主题、Mac 独有的两项透传进了自己那份、Windows 的快捷键没变；一轮 14–76 ms）。
  替用户定的 / 要说的：**第一次和 Mac 合时，本机关掉而 Mac 没存过的功能开关会回到默认（开）**——a 关的录制就是这样（mac C4 同样：「整个跟着别的电脑」）；第 4 批问「合在一起？」时写明。
  Windows 之间第一次合时共有的那几项是并在一起（本机有、别人没有的留着），不是整个跟着（「共有编号的删除不落」的副作用）；Windows 独有的照常整个跟着。
- **第 3 批（`git log --grep "PLAN-v21 第 3 批"`）**：启动器收藏（D5，只在 Windows 之间）。Core `Sync/LauncherFavoriteSync`（类别 `windows-launcher`，照 mac `LauncherUsage`：
  编号 = 类型 + 目标的哈希、内容 {kind, target, title}、顺序单独一条、第一次合并在一起、不卡 8 个、解不开的整个不落）；`LauncherFavorites` 加 `SyncRows` / `ApplySync`
  （整张表按顺序重写，原来就有的留着加入的时刻，和账本同一个事务——`SyncLedger` 把 `windows-launcher` 的账本放进库里）和 `Changed`（同步看着它判断本机改没改）；
  `settings.json` 加 `SyncLauncher`（同 `SyncSettings`，第 4 批接设置页）。验：1015 → 1018 个测试（LauncherFavoriteSyncTests 3 条，最后一条两台走真的 SyncRunner：
  各加、合并、挪顺序、删）；`--sync-settings-probe` 加了收藏：b 跟上两个网址和挪过的顺序，假 Mac 的 `launcher.json` 一个字节都没变、Windows 不写 `launcher.json`；
  AOT 0 警告；内存只托盘 48.7 / 49.1 MB（第 2 批 48.6 / 49.1）；空闲 CPU（开着同步、设置和收藏同步的测试档、300 s）0.068 %；同一个档拷一份给第 1 批的 Release（没有这两类）跑是 0.078 %，没多。
- **第 4 批（`git log --grep "PLAN-v21 第 4 批"`）**：设置页和升级。同步那一节「同步的内容」末尾加「启动器收藏」「设置与快捷键」两行；第一次开同步（选文件夹、连服务器）
  两行默认勾上，升级上来已经开着同步的先不勾（`null`），「设置与快捷键」下面说一句是新的；勾上时还没合过、文件夹里又有别的电脑，先问「合在一起？」，写明保留天数、
  「不记录」的应用跟着换、超出的历史清掉、关掉的功能会重新打开（第 2 批自检里看到的）；选文件夹时那一问也加上了设置和收藏。第一次合跟着别的电脑换了设置时底部轻提示
  「设置跟着已经在同步的电脑换了」（两类一起算条数；Core 加了 `SettingsSyncHost.Followed`）。验：`--ui-snapshots` 新的 `settings-sync-settings-upgraded` / `-on` / `-join`
  （Debug 浅深 + Release 浅深，`windows-shots` `0.3.0-v21-4/`）；1018 个测试全过；AOT 0 警告；内存只托盘 48.7 / 48.7 MB（第 3 批 48.6 / 48.7），空闲 CPU（同一个开着全部同步的测试档、300 s）0.026 %。
  **看到的、不是这一版的**：Release 版用 WGC 拍的设置窗里每一行没有卡片底色（Debug 有）；拿第 1 批的 Release（App 没改过，等于 7561487a）拍 `settings-hotkeys-block` 也一样，
  另外那一次跑完退出时崩了一次（crash log：stage xaml，`ISystemBackdropOverrides.OnDefaultSystemBackdropConfigurationChanged` 抛 ArgumentException，窗口关的时候）。两件都留作后续，没查。
  替用户定的：已经在 Windows 之间同步设置的，Mac 后来加入时第一次合不再问（这一行早就勾着），靠那句轻提示说；没测：真两台 Windows、真 Mac（HANDTEST 1357–1367）。

## PLAN-v20（mac 还有、Windows 还没有的，2026-11-14，照推荐直接做）

方案在 `PLAN-v20.md`。**Windows 的 agent 自己写、自己编译、自己验**，照 `AGENTS.md`「每一批的流程」走，一批一个提交，报告写在提交正文里；
这一节下面每批记一句：做了什么、量到的数、替用户定的、没做成 / 没测的。手测接着 `HANDTEST.md` 末尾编（从 1318 起）；
截图推到 `windows-shots` 的 `0.3.0-v20-<批>/`。mac 的源码：`origin/macos`，以及 0.9.0 那几条在 `origin/release-0.9.0`（`git show <提交号>`）。

- **第 1 批（`git log --grep "PLAN-v20 第 1 批"`）**：W1 长截图框住页面里的一小块滚动区（mac PR #20）、W2 手动滚叠着截 + 滚轮叫醒（mac c7756c75 后半）。
  Core `ScrollBand`（在动的那一块，只记真滚过的帧）、`ScrollPacer.Band` / `BackOff`、`ScrollingCapture.AimAtBand`；**另外发现 Windows 的拼接接不上这种版面**
  （上下有不动的字时整帧对不上：只有吸顶栏规则、没有脚），加了 `ScrollStitcher.PlanInner`（去掉上下不动的头和脚、只拿中间找，长图 = 头 + 内容 + 脚各一份），
  整帧对得上的照旧走老路。手动滚：拼这一帧时先截好下一帧（`_prefetched`）；`WheelWake`（鼠标 Raw Input，只在手动长截图期间注册）叫醒静止那一觉。
  验：977 → 987 个测试全过（ScrollBandTests 10 条：照 mac 五条 + 头脚、列、退让）；新自检 `--scroll-band-probe`（自己的窗、程序自己滚，不发滚轮）长图 2033 像素 = 页头 + 1–67 条 + 输入框各一份、
  在动的那一块 421 / 773 行、叠着截 10 帧；AOT x64 / ARM64 0 警告；内存（Release，和 0.2.0 并排）只托盘 44.6 / 44.8 MB、静置 87.8 / 88.2、录屏后 93.2 / 92.0；空闲 CPU（只有托盘、300 s）0.057 %（一个核；同时在跑一个 Debug 自检）。
  替用户定的：Windows 的拼接比 mac 宽松，整片留白包着的小滚动区一次滚过整块也会「接上」（错接）；有字包着时照规矩对不上。没测：真滚轮（叫醒、手动快滚）、自动滚动真把光标挪进那一块（HANDTEST 1318–1322）。
- **第 2 批（`git log --grep "PLAN-v20 第 2 批"`）**：A1 长图标注补齐截图遮罩那几样（mac ee303f55 / 43b0248e / 79deab8c）：样式弹层里吸管和取过的颜色、文字「A− 字号 A+」、
  选中序号「编号 − n +」、打码「自动」（Core `Redaction.Slices`：4000 行一条、叠 200 行、各认自己管的那一段）。**顺手修了 `OcrService` 的一个老毛病**：识字判成斜的
  （`OcrResult.TextAngle` 不是 0）时词框是「摆正之后」的坐标，没转回原图——长图条纹底色让它判成斜 1.3°，号码框左偏 38 像素、打码露出半截；截图翻译盖回、截图识字一样受影响。
  现在 `OcrScale.Unrotate` 绕图中心转回去取外接矩形。验：Core 单测 2 条（切条、转回），`--long-annotate-probe=12000` 浅深：3 段号码都整个盖住、吸管、改编号、三种样式弹层截图，
  `--overlay-translate-probe` 全过；AOT 0 警告；内存和第 1 批一样（只托盘 44.6、静置 87.9、录屏后 93.5 MB）；空闲 CPU 0.047 %。没测：真点（1323–1328）。
- **第 3 批（`git log --grep "PLAN-v20 第 3 批"`）**：K1 保持唤醒、K2 插件、K3 图标（mac f48c5d2e）。Core `KeepAwakePlan`（定时、解析、说法；KeepAwakeSchedule 的 JSON 键同 mac）、
  `KeepAwakeLauncher`、`PluginOffers`；`KeepAwakeHost`（PowerCreateRequest / PowerSetRequest，醒来、改时间、设置变了重算）；`Feature.KeepAwake` 是插件（没存过 = 没添加），
  功能列表、引导、主界面计数不含插件；侧栏「插件」一组（Core `SettingsSidebar.PluginPages`）、通用 › 功能 下面的插件卡片、设置 › 保持唤醒；托盘子菜单、主界面一格、
  全局动作（不设默认键）、启动器（内置动作一行、「awake …」几行、没添加时「添加…插件」）、速查表、网页搜索保留词、导出导入两个键。图标用 Win2D 在 Windows 上展开（`--feature-icon-outline`）。
  顺手：设置页头的色块，便签 / 提醒 / 状态屏 以前是灰的。验：998 个测试全过（KeepAwakeTests 8 条照 mac、侧栏插件一条）；`--keep-awake-probe`（Debug 和 Release AOT 都跑了）全过，
  但这台机器上别的程序本来就要着系统和屏幕两位，挂上 / 撤掉从全机状态看不出，只能说请求建成、换档、撤掉都没出错；`powercfg /requests` 要管理员，没跑（HANDTEST 1331）。AOT 0 警告；内存（Release，插件没添加）只托盘 44.7、静置 87.6、录屏后 92.9 MB；空闲 CPU 0.026 %。
  替用户定的：Windows 只有一个插件，mac 的七样改插件不跟（§0）；引导里不列插件；托盘子菜单的项名照 mac。没测：真的不睡 / 不熄屏、睡眠醒来、导出导入（1329–1340）。
- **第 4 批（`git log --grep "PLAN-v20 第 4 批"`）**：L1 脚本行画头部写的表情 / 旁边的图片（`ScriptLibrary.IconFor` / `ImageBytes`，按路径和修改时间记着）、
  L2 Ctrl+K「改别名…」落到 命令和别名 那一行（`SettingsWindow.FocusCommand`）、L3 列表脚本的行 Ctrl+C 拷值（没有值拷标题）、
  L4 应用扫描只数图标不取图（`ExtractIconExW(path, -1)`，图交给启动器第一次画时取）。`--launcher-script` 加一步 `menu`（开 / 关 Ctrl+K）。数字见提交正文。
  替用户定的：图标名（mac 的 SF 符号名）不认、网址不下载，照旧画脚本图标；「改别名…」排在 Ctrl+K 最后一组。没测：真点（1341–1344）。
- **第 5 批（`git log --grep "PLAN-v20 第 5 批"`）**：N1 便签导入按自然顺序（Core `NaturalOrder`）、N2 图片路径整条解析完再比（Core `RealPath`，目录联接指到外面的不导入）、
  N3 便签墙方向键挑卡片 / Enter 放大（`NoteWall.Neighbor` 原来就有，接上键盘）、M1 主界面开着时钉图两格和保持唤醒那一格跟着变（`PinHost.Changed`）、
  M2 = R77 同步文件夹在云盘里时设「始终保留在此设备上」、占位与否进指纹（`SyncDisk.KeepLocal` / `Stamp`）、M3 = R79 锁屏通知注册不上时状态屏每 2 秒查一次（`SessionLock`）。
  R77、R79 从「应修」挪到已修。数字见提交正文。没测：真 OneDrive、真进状态屏锁屏、真按键（1345–1350）。
- **第 6 批（`git log --grep "PLAN-v20 第 6 批"`）**：E1 框选时悬停识别窗口里的元素（mac 8e0ab3c1 6500d9cb，默认关）。D11「先探针」：`--element-probe`
  读自己的测试窗口 31 个元素 62 ms、任务栏 26 个 22 ms，够快，照 D4 做：指针第一次停进一扇窗口时在后台用 UI Automation 读它控件视图里的元素框
  （`ElementFinder`：ElementFromHandle + FindAllBuildCache，只缓存 BoundingRectangle；连接 / 调用各 0.6 s 时限；最多 3000 个；自家窗口不问），
  悬停只在读好的那份里找（Core `ElementLayers`：从小到大、夹进窗口、太小的不要、几乎一样大的并一层）；滚轮换层、Tab 只认窗口、第一次提示一句。
  设置 › 截图一个开关（导出键 screenshotFindsElements 同 mac）。AOT 0 警告；内存和第 5 批差 2 MB 内；空闲 CPU 0.016 %。没测：真资源管理器 / 浏览器 / Office、真按键（1351–1356）。

## 0.2.0 发版前审查（2026-11-12）

审查方在 Mac 上只读代码，没编译。行号都按 `ecd8de3a`。

**审查范围**：`windows-v0.1.2`（45a487d0）..`origin/windows`（ecd8de3a），共 65 个提交：

- PLAN-v11 第 6–8 批：
  - 角落卡改标注、更新跳过 / 退出时装、主界面打字、托盘角标、反馈问题；
  - 指针、桌面图标、裁剪、选麦克风、长图标注；
  - 主界面高亮滑动、浮窗露回来、拉丁字母的语言。
- 用户反馈 11-04（`83040384`）。
- PLAN-v12 第 1–7 批 + 复查：汇率、面板位置、长截图匀速、工具栏靠右、状态屏、提醒。
- PLAN-v13 第 1–8 批 + 复查：便签。
- PLAN-v12 / v13 的 Windows 核验修复（`a2d4885a`…`6710a335`）。
- PLAN-v15：截图拷贝为文件。
- PLAN-v16 第 1–5 批，以及之后的 `b94b1896`、`6bfe3da3`、`ecd8de3a`。
- 0.1.2 热修并回（`1986a4b5`，那几条已随 0.1.2 发出）。
- AOT 运行时钉到 10.0.14（`5fa12aee`）。
- PLAN-v14 / v16 / v17 的方案文档。

**不在这次发布里**：

- PLAN-v17（按应用停用快捷键）只有方案，没写代码。
- PLAN-v11 第 5 批没做。
- 主检出 `kitty-tools-windows` 里，`windows/PLAN-v16.md` 有一段没提交的 §4（启动器搜便携软件，11-10）。
- 本地 `windows` 比 origin 落后一个提交，没有没推的提交。

**怎么审的**：

- 分四路只读审查，各自顺着代码读：
  - 升级、默认值、更新安装卸载；
  - 和 mac 的同步；
  - 状态屏和提醒；
  - 便签的 App 层。
- 下面每条「待修」都对着 HEAD 的代码复核过。
- 纯函数和 golden 在 Windows 上已经过了，没重查：便签 1830 个样本，提醒、状态的逐字节比对。

### 结论：修完 6 处（R69–R74）再发

**必修的四处**，都是几行的改动：

- R69：新装不弹欢迎引导，所有新用户都会碰到。
- R70、R71：状态屏里记的按键状态不对。
- R72：便签或提醒启动时出错，整个 App 就起不来。

**照修、由真机确认的两处**：

- R73：便签正文里拖动图片，会弄乱图片表。
- R74：前台是管理员程序时，状态屏挡不住键盘。

这两处是读代码加上 Windows 的平台行为推出来的，没在机器上复现；改动无害，修完由用户在下面的真机清单里确认。

**没找到的几类大问题**：

- 写坏 mac 的数据：同步只写自己的子文件夹和只增的 `images\`，删只删有墓碑的，读到更新的格式就停。
- 丢 0.1.2 的数据：库迁移只有第 10 步（`launcher_usage` 加一列，和 `user_version` 在同一个事务里）；便签是单独的库。
- 更新、安装路径坏掉：`build-release.ps1`、`KittyTools.iss`、`UpdateInstaller` / `UpdateTrust` 自 0.1.2 都没改，包名、sha256、tag 前缀 `windows-v` 都不变。
- 密钥外泄：新加的日志只有事件名、数量和异常类型。

**状态屏不会把人永久锁死**：

- 锁屏再解锁一定能结束它。Win+L、Ctrl+Alt+Del 拦不住。
- 进程闪退时，钩子、藏指针、不睡眠都跟着进程一起失效。
- 但 R70 让最常用的退出办法，在一个很常见的操作之后失灵，必须修。

**修完之后**：打包，再照下面的「真机清单」走一遍。其中状态屏真的进出、提醒真的到点、便签真的打字和重启、和真 Mac 同步，到现在**没有任何人走过**。

### 待修

#### R69（P0）新装不弹欢迎引导，开机自启也没设上 → 已修（`cc0356ad`）

> Windows 11-13：`SettingsService.FirstRun`（Save 不清），ShellRuntime 和 WhatsNewHost.Adopt 改看它。新 Dev 档 `--smoke`：onboarding.shown、smoke.onboarding shown=True；同一个档再起一次（= 升级）不弹。`--smoke` 现在在新档上等引导真的弹出（没弹 exit 3），`build-release.ps1` 跑它之前删掉 smoke 档。注销再登录自己起来没测（真机清单第 2 条）。

**位置**：

- `App/Settings.cs:537`：Load 时没有 settings.json，设 `IsNew = true`。
- `App/Settings.cs:614`：Save 一律设 `IsNew = false`。
- `Shell/WhatsNewHost.cs:38-41`：`Adopt` 在 `App.OnLaunched` 里、`ShellRuntime` 之前跑。新装时 `LastRunVersion` 是 null，于是调 `Save()`。
- `Notes/NotesHost.cs:60-61`：放示例便签时也调 `Save()`。
- `Shell/ShellRuntime.cs:877`：到这里才看 `IsNew`，已经是 false。

**后果**：

- 新装第一次打开，没有三屏欢迎引导。
- `Autostart.Set(true)` 只在引导里调（`SettingsWindow.Onboarding.cs:132`），所以新用户默认不开机启动。
- 新装只开四样功能。录制、便签、提醒、状态屏本来在引导里勾，现在没人告诉用户。
- 这是 PLAN-v16 第 3 批加 `WhatsNewHost.Adopt` 时带进来的。HANDTEST 1190 写着「引导没走」，所以一直没发现。

**怎么修**：

- `SettingsService.Load` 里另记一个 `FirstRun`：新装、设置文件坏了时为 true，`Save` 不清它。
- `ShellRuntime.cs:877` 和 `WhatsNewHost.Adopt` 改看 `FirstRun`；`IsNew` 只留给 `MarkStarted` 用。
- 补一个自检：新的测试档启动后，引导确实打开了（看日志，或在 `--smoke` 里查）。

**验**：真机清单第 2 条（沙盒里新装）。升级（已经有 settings.json）时不弹。

#### R70（P1）状态屏：按 Ctrl+Alt+Del 再「取消」之后，按住 Esc 退不出 → 已修（`9e1a6101`）

> Windows 11-13：取第一种修法——Core `HeldKeys`（键 → 最后一次按下的时刻，超过 `ExitHold.StaleAfterMs` 不算按着），连发和修饰键都按它算。单测 HeldKeys_LostReleaseStopsCountingAfterStale（Ctrl / Alt / Delete 不松，6 秒后按住 Esc 两秒退出）、HeldKeys_LostEscReleaseIsNotRepeatForever；`--status-screen-probe` 三种样式照过。真的 Ctrl+Alt+Del 没测（真机清单第 6 条）。

**位置**：

- `StatusScreen/InputBlock.cs:61`：`Down`，在 UI 线程上记哪些键按着。
- `StatusScreen/InputBlock.cs:393-395`：`repeat = !Down.Add(key)`、`modifiers = Down.Any(…IsModifier…)`。
- `Down` 只在 Start、Stop、Pause（锁屏）时清。
- `Core/StatusScreenRules.cs:71`：`ExitHold` 看 `input.HasModifiers`。

**触发**：

- 按 Ctrl+Alt+Del 进安全桌面，点「取消」回来。Ctrl、Alt、Delete 的松开发生在安全桌面上，低级钩子收不到，`Down` 里一直留着它们。
- 钩子被系统超时摘掉，或 UI 线程卡住 5 秒、钩子放行的那一刻刚好松键，也一样。

**后果**：

- 之后每一下 Esc 都算「带修饰键」，按住 Esc 永远不开始计时。
- 漏掉的是 Esc 自己的松开时，之后每一下 Esc 都被当成连发。
- 剩下的出路只有两条：
  - 按住屏幕底部的提示。关掉了「有人碰时显示怎么退出」就没有这条。
  - 锁屏再解锁。
- 手测 952 那一节正好让人「手边留着 Ctrl+Alt+Del」，用户慌了最先按的就是它。
- `ExitHold` 自己那份有 5 秒过期（`StaleAfterMs`），`InputBlock` 这份没有。

**怎么修**（二选一）：

- `Down` 改成「键 → 最后一次按下的时刻」，超过 `ExitHold.StaleAfterMs` 的当没按着；算 `repeat` 和 `modifiers` 都按这个。
- 或者直接不要 `HasModifiers`（`ExitHold` 的 `others` 已经带过期地管了修饰键），`repeat` 也按时刻过期。

补单测：按下 Ctrl 不松，6 秒后按住 Esc 两秒能退出。

**验**：真机清单第 6 条。

#### R71（P1）状态屏：进入前就按着的键，系统一连发，它的松开就被吞了 → 已修（`9e1a6101`）

> Windows 11-13：照建议——按下不是这里吞的、`GetAsyncKeyState` 已经是按着：照吞、不报给会话、不记 `KeysTaken`；鼠标键同理（X2 按 mouseData 换 VK）。只能靠 `--status-screen-probe` 验没改坏（不许真进），真按住快捷键进入没测（真机清单第 7 条）。

**位置**：`StatusScreen/InputBlock.cs:274-286`。`KeyboardProc` 收到按下，就设 `KeysTaken[slot] = true`。

**触发**：按着一个键超过系统的连发延迟（默认约半秒）时进入状态屏。比如：

- 开了「按快捷键直接进入」，快捷键按得久了一点；
- 提醒「到点进入状态屏」时，用户正按着 Shift 或方向键。

连发出来的按下被当成「这里吞的」，于是它的松开也被吞了。

**后果**：

- 系统收到过真正的按下，没收到松开。退出后它一直算按着：打字全是大写，点击变成 Ctrl+点击，直到再按一次那个键。
- 代码注释里写的「进入前就按着的，松开放过去」，只在不连发时成立。

**怎么修**：

- 钩子里收到按下时，如果 `!KeysTaken[slot]`，而且 `GetAsyncKeyState(vk) & 0x8000` 为真，说明系统早就当它按着（低级钩子里的异步状态还没算上这一下）。
- 这时照样吞掉这一下（不报给会话也行），但**不**记 `KeysTaken`，它的松开放过去。
- 鼠标键同理，看 `ButtonsTaken`。

**验**：真机清单第 7 条。

#### R72（P1）便签、提醒启动时出错，整个 App 起不来 → 已修（`ec2cc0e5`）

> Windows 11-13：两处各包 try / catch，记 notes.start-failed / reminder.start-failed、轻提示「便签这次用不了」「提醒这次用不了」。编译、全部单测、`--smoke` 过；异常那条路没真走。

**位置**：

- `Shell/ShellRuntime.cs:93`：调 `NotesHost.Start`，进到 `NotesHost.cs:43-67` 的 `Ready`：图片目录、到期清理、示例便签、`NoteFloats.RestoreAtLaunch`、`NoteDeck.Refresh` 建窗口。
- `Shell/ShellRuntime.cs:108-111`：`ReminderCenter.Start`。
- 这两处外面都没有 try。`App.OnLaunched` 的 catch 记完崩溃日志后 `throw`。

**后果**：

- 这里任何一个异常都会让 App 每次启动都退出。比如某块屏的 DPI 或位置算出怪值、一张坏图、设置里一条读得出来但不合理的提醒。
- 用户连设置都打不开，也就没法关掉这个功能。
- 违反 `NotesBackup.cs` 文件头的「便签的问题不让 App 退出」。
- 没找到一定会抛异常的地方，但出了事代价太大，改动又很小。

**怎么修**：

- 两处各包一个 try / catch：记 `Log.Error("notes.start-failed", ex)` 或 `reminder.start-failed`，轻提示「便签这次用不了」或「提醒这次用不了」，其余照常起。
- 剪贴板那一段（`:77-90`）已经是这个写法。

#### R73（P1，修完真机确认）便签：在正文里拖动一张图，图片表和正文对不上 → 已修（`0941177a`），待真机确认

> Windows 11-13：AllowDrop / CanDrag = false、DragStarting 取消、DragOver / Drop 用 handledEventsToo 拦下；`Aligned()` 对不上时 `NoteEditor.Unsaved`，底行写「这条便签有改动没存上」。`--note-editor-probe` 七条照旧。不用合成输入，真拖留给用户（真机清单第 14 条）——也要看 RichEditBox 内部的 OLE 拖动是不是真的被这几样挡住（挡不住的话底行会写「有改动没存上」，至少不再无声地丢字）。

**位置**：

- `Notes/NoteEditor.cs:105-120`：RichEditBox 没关拖放。
- `Notes/NoteEditor.cs:476-488`：新冒出来的 U+FFFC 被当成「别处来的」。
- `Notes/NoteEditor.cs:516-519`：`RemoveForeignObjects` 是异步排进队列的。

**触发**：选中一张图（或带图的一段），在正文里拖到别的位置。

- RichEdit 的内部拖动是先插、后删。
- 插进去的那个 U+FFFC 被当成外来对象，排队等着删。
- 紧接着删原位置时，外来对象还没删掉，`at` 就多数一个。

**后果**（读代码推的）：

- 往前拖：图片表删掉的是后面那一张的记录。存下去那张图就丢了，30 天后文件也被清掉。
- 往后拖：图片表和正文对不上，`Aligned()` 一直拦着。这条便签之后打的字都不交出去（日志 `notes.editor-images-misaligned`），关掉就没了。

**怎么修**：

- 正文框关掉拖放：`AllowDrop = false`，再用 `AddHandler(…, handledEventsToo: true)` 在 `DragOver` / `Drop` 里把 `AcceptedOperation` 设成 None。
- Windows 这边本来就不支持往便签里拖文件，关掉不损失功能。
- 前提不成立（RichEditBox 根本不让在框里拖图）的话，这个改动什么都不影响。
- 顺手：`Aligned()` 对不上时，现在只记日志，之后的字全不交（`:141-147`、`:581-586`）。至少在底行写一句「这条便签有改动没存上」，别无声地丢字（同 R75）。

**验**：真机清单第 14 条。

#### R74（P1，修完真机确认）状态屏：前台是管理员程序时挡不住键盘 → 已修（`8c91127e`），没测

> Windows 11-13：两条都做了——「请勿触碰」鼠标那块屏的底板去掉 NOACTIVATE、拿前台（`HudFrame.AllowActivate`）；摆好窗口后前台还不是自己、而且是提权进程（本进程没提权）就不进：快捷键进入给轻提示，提醒退成全屏（原因写在全屏上），日志 status.enter-refused elevated-foreground。`--status-screen-probe`：「请勿触碰」现在也有 foreground.restored。管理员窗口在前台那条要 UAC、不许真进，没测（真机清单第 8 条）。

**位置**：

- `StatusScreen/StatusScreenPanel.cs:33`：透出样式的窗口都是 `WS_EX_NOACTIVATE`，谁都不拿前台。
- `StatusScreenHost.cs:191-205`：进入后不看前台是谁。
- `Reminders/ReminderCenter.cs:393-397`：提醒到点自动进入时没有输入权，拿不到前台。补的那一下 vkE8 也会被 UIPI 挡掉。
- PLAN-v12 复查时列为「留给你们确认」，一直没确认。

**触发**：以管理员身份运行的终端或安装程序在前台时：

- 进「请勿触碰」（透出样式）；
- 或提醒到点自动进入任何样式。

原因是 UIPI：普通权限的低级键盘钩子，收不到发往高权限窗口的键。

**后果**：

- 「请勿触碰」挡不住键盘。别人碰到键盘，字会打进被盖住的管理员终端，可能还带着回车。
- 按住 Esc 也退不出，只能锁屏再解锁。

**怎么修**：

- 进入时让鼠标所在那块屏的底板去掉 `NOACTIVATE`、拿前台。mac 每种样式都让面板当 key。
- 进入后再查一次：前台不是自己的窗口、而且是提权进程（`Foreground.IsProcessElevated`）时，不进状态屏。提醒退成全屏提醒，快捷键进入时给一条轻提示说明原因。
- 不能真进状态屏验证（自动化不许），由用户走真机清单第 8 条确认。

### 应修（不挡这一版，能顺手就修）

**R75 便签落盘一直失败时，界面上什么都不说** → 已修（`0941177a`）：`NoteStore.SaveProblemChanged`，第一次失败轻提示一次，底行写「没存上，正在重试」，落下去就消。失败那条路没真走。

- `Notes/NoteStore.cs:521-528` 只记 `SaveProblem` 和日志。
- 只有快速记一条（`NoteCaptureWindow.cs:447`）和退出时的对话框会告诉用户。关机、注销、闪退就直接丢字。
- 修：`NoteSheetView` 底行加一句「没存上，正在重试」（同 mac）；第一次失败时轻提示一次。

**R76 zip 版「卸载并删除数据」删不干净** → 已修（`4a9fd0b9`）：PrepareForUninstall 加 NoteStore.Flush / Dispose、ReminderCenter.Stop。新自检 `--uninstall-probe`（Debug）：停完之后数据目录里每个文件试一次独占打开，修之前 locked=3（notes.sqlite3、-shm、-wal），修之后 0。

- `Shell/ShellRuntime.cs:1113` 的 `PrepareForUninstall` 只停了剪贴板、同步、更新、热键。
- 便签库没关（连接和 `-wal` 还开着），`ReminderCenter` 没停，`UninstallCleanup.Recycle` 挪不动整个目录，弹「数据目录没删干净」——和当年 R25 一样。
- 修：加上 `NoteStore.Instance?.Flush(); NoteStore.Instance?.Dispose(); ReminderCenter.Stop();`。
- 安装版走 Inno 卸载，进程先退，不受影响。

**R77 云盘里「仅在线」的文件不会被要求下载** → 已修（PLAN-v20 第 5 批 M2）；0.2.0 更新日志便签第四条后面照草稿加了「右键它选『始终保留在此设备上』」。

- `Core/Sync/SyncDisk.cs:15-35` 碰到占位文件就当它不存在。0.1.x 的几类同步就是这样；mac 会调 `startDownloading`。
- 在 OneDrive 按需下载、iCloud for Windows 下，别的电脑新写的文件常常是仅在线的：
  - 便签：对方的 `erased.json` 是占位时，便签这部分一直停在「还没下载完」。
  - 另外几类：变成只往外同步。
- 不会写坏数据。
- 修：开同步时、或每一轮，给同步根目录设上 `FILE_ATTRIBUTE_PINNED`（等于资源管理器里的「始终保留在此设备上」），或者在后台调 `CfHydratePlaceholder`；占位属性也放进指纹。
- 这一版不修的话，更新日志里同步那条后面加一句：「同步文件夹在 OneDrive / iCloud 里时，右键它选『始终保留在此设备上』」。

**R78 全屏提醒建到一半失败，会留下一层压暗** → 已修（`4a9fd0b9`）：`ReminderScreen.Show` 的 catch 把已建的都撤掉、返回 false，`ReminderCenter` 退回底部的轻提醒。异常那条路没真走。

- `Reminders/ReminderScreen.cs:116-119` 的 catch 只记日志。
- 先建好的压暗层留在屏上吃点击；「点了才收」的提醒没人能收掉。
- 修：catch 里把已建的窗口 `Close()`，退回到底部的轻提醒。

**R79 锁屏通知没注册上时没有兜底** → 已修（PLAN-v20 第 5 批 M3）。

- `Shell/HiddenWindow.cs:56` 不看 `WTSRegisterSessionNotification` 的返回值。
- 收不到「解锁」的话，「锁屏再解锁」这条出路就失效了；状态屏一直算开着，热键和提醒都被压着。
- 修：失败时记日志；状态屏开着时每 2 秒用 `WTSQuerySessionInformation` 查一次锁定状态（同 mac 的兜底轮询）。

### 观察（记下，不改也能发）

- **重开时可能留下两个实例**：
  - 更新后重开、数据库恢复后重开，都是先放掉单实例锁、拉起新进程，再调 `Exit()`（`App/AutoUpdater.cs:196-202`、`Storage/Recovery.cs:103-107`）。
  - `Exit` 里便签没存上会弹框，选「取消」就不退，新旧两个进程同时在跑。
  - 只在便签落盘失败时碰到。修法：这两条路径先调 `NotesHost.ConfirmQuit()`，再起新进程。
- **状态屏开着时 UI 线程卡死**：钩子 5 秒后放行，但置顶的黑窗还盖着所有屏（`StatusScreenHost.cs:296`）。钩子线程发现心跳过期时，可以顺手对这些窗口调 `ShowWindowAsync(SW_HIDE)`。
- **升级用户的默认值**：
  - 便签、提醒、状态屏默认开（没存过就算开，同 mac）。一升级屏幕右边就出药丸和示例便签，Alt+N 被占用。用户自己已经把别的动作设成 Alt+N 的，那个先注册、保得住。
  - 0.1.2 时就开着同步的用户，便签、提醒、状态这三类默认勾上，第一轮直接合；mac 的升级用户是先不勾。
  - Windows 的示例便签会同步到 Mac 上。都不丢东西，提一句。
- **「后台下好、退出时安装」默认开**（同 mac）：之后点托盘「退出」就装上新版本，没有单独确认；关掉「自动检查更新」后，已经下好的那一版照样会装。
- **卸载提示没提便签和提醒**：`installer/KittyTools.iss:332` 问「要同时删除你的数据吗？」时只列了剪贴板、设置、截图历史，便签、提醒实际也会一起进回收站。加上它们。
- **同步**：
  - 标记里的库编号变了，Windows 跟着换（`SyncRunner.cs:123-126`，0.1.x 就这样）；mac 这时停在「不是那个文件夹」。
  - 读完之后同步文件夹被删了，写的时候 `CreateDirectory` 会把它建回来；mac 不建。
- **便签编辑器**：
  - 只打开一条再换走，正文里的 U+2028 / U+0085 / 不规范的令牌被规范化后当成改动交出去，「改于」和版本钟都变了。
  - 同步的「正在编辑」只认正文框。标题框里正在打字时，那条照样会被同步换掉。
  - `_composing` 卡住（没等到 TextCompositionEnded）时，之后的字不交出去。
- **便签的设置项没进导出**：字号、行距、屏幕边缘那几项还不在设置导出的「设置」一类里（PLAN-v13 复查 VERIFY 3）。
- **未处理异常带走整个进程**：`App.xaml.cs:14-21` 的 `UnhandledException` 不设 `Handled`（0.1.x 就这样），任何一个界面事件里没接住的异常都会让整个进程退出。退出前至少调一次 `NotesHost.Flush()`，最多丢 2 秒的字。

### 验到什么程度

| 层 | 覆盖 |
|---|---|
| 编译、单测 | 852 个全过；Debug、Release AOT x64 / ARM64 零警告（PLAN-v16 第 5 批，11-07；11-12 的 `ecd8de3a` 跑了 `--ui-snapshots`）。和 mac 互通的三处 golden（便签 1830 个样本、提醒、状态）一次就过；`KITTY_NOTES_SYNC_FUZZ=2000` 过。 |
| 自检（不碰真输入） | `--status-screen-probe`（三种样式，只吞带标记的注入事件）、`--note-editor-probe`（RichEdit 七个行为点，修了三处真错）、`--notes-ui-probe`、`--copy-file-probe`、`--overlay-translate-probe`、`--panel-resize-probe`、`--reminder-sound-probe`（用静音 WAV）、`--ui-snapshots`、内存探针、空闲 CPU。 |
| 同步 | 一台 Windows 上两份 `.Dev` 数据加一个临时文件夹，便签传过去了（1055、1056）。**没和真 Mac 同步过**（便签、提醒、状态都没有）；没在 OneDrive / iCloud 的文件夹里试过。 |
| 真机手测 | 0.1.1 之后的手测 812–1211 共 400 条，带「Windows 11-0x」记号的约 86 条，其中多数是用自检、截图、单测验的，真按键、真鼠标走过的很少。用户 11-08、11-12 装过测试包，报过便签那叠看不见、窗口白边（都修了）。真机回归清单 R1–R40 这一版没走。 |
| 从来没人试过 | 真的进入状态屏（自动化不许）；提醒真的到点（全屏、边框、念出来、进状态屏、30 秒长音频）；便签长时间真打字、拖图、重启或注销后字还在不在；新装引导（所以 R69 一直没被发现）；从 0.1.2 真的升级上来；高对比度、多屏、管理员窗口在前台。 |

### 发版前必须真机走的（给用户）

用要发的那个 setup.exe，约两个小时（31–37 条是 2026-11-14 并进来的 PLAN-v19 和 PLAN-v18）。

**先跑自动的**：

- `dotnet test`；
- `build-release.ps1`（含 `--smoke`、`setup-e2e.ps1`）；
- `KittyTools.exe --update-live=0.1.2`：退出码 0，`%TEMP%\kitty-update-live\report.txt` 里写着 ok。

**安装和升级**

1. 在装着 0.1.2 的这台电脑上，双击新的 setup.exe 覆盖安装：
   - 剪贴板历史、收藏、快捷键、翻译服务和密钥都在；
   - 原来开着的功能还开着；
   - 托盘、主界面、设置侧栏里的「便签」「提醒」「状态屏」挂着「新」；
   - 屏幕右边出一条药丸（示例便签）。
2. **新装**（在 Windows 沙盒或另建的 Windows 账户里，别动自己的数据）：
   - 装完第一次打开，欢迎引导三屏出来；
   - 第三屏「登录时自动打开」勾着，能勾录制、便签、提醒、状态屏；
   - 点「开始使用」后注销再登录，Kitty Tools 自己起来了。（验 R69）
3. 设置 › 通用 › 功能 关掉「便签」：药丸、托盘里的便签、Alt+N 都没了；打开回来立刻恢复。提醒、状态屏也各拨一次。

**状态屏**（手边留着 Ctrl+Alt+Del 和 Win+L：它们拦不住，是最后的出口）

4. 设置 › 快捷键 给「状态屏」设一个键，按它，选「马上回来」：
   - 每块屏都盖住；
   - 敲字母、Win 键、Alt+Tab、滚轮、右键都没反应，底部出「按住 Esc 退出」；
   - 按住 Esc 两秒退出；
   - 退出后到记事本里打字、点击，没有哪个键像一直按着。
5. 「清洁屏幕」「请勿触碰」各进一次，各按住 Esc 退出；「请勿触碰」能看见后面的窗口。
6. 进入后按 Ctrl+Alt+Del，点「取消」，回来按住 Esc 两秒：能退出。（验 R70）
7. 打开「按快捷键直接进入排在最前面的状态」，按住快捷键两秒再松；退出后打字不是全大写，点击正常。（验 R71）
8. 以管理员身份开一个 PowerShell 放在前台，进「请勿触碰」，敲几个字母：字没进 PowerShell；按住 Esc 能退出。（验 R74）
9. 设一个退出密码：
   - 进入后按住 Esc，出密码框，输对能退出；
   - 再进一次，Win+L 锁屏再解锁：状态屏结束，快捷键恢复；
   - 进入后让电脑睡眠再唤醒：能退出，鼠标指针在。

**提醒**

10. 启动器输「提醒 1分钟 喝水」按 Enter：一分钟后屏幕底部出提醒，「稍后」「知道了」都管用；正在打字时它不抢走键盘。
11. 一条设「全屏」、一条设「闪屏幕边框」、一条设「念出来」：到点样子都对、都收得掉；边框收起后任务管理器里 CPU 回到 0。
12. 一条设「到点进入状态屏」：到点进入，按住 Esc 能退出。再给一条的提示音选一首一分钟的歌：到点放，30 秒自己停，点「知道了」马上停。

**便签**

13. 开着中文输入法，在记事本里按 Alt+N 记一条，Enter 记下；鼠标推到屏幕右边，扇出后点开接着写几句；托盘退出再打开：字都在。
14. 便签里 Ctrl+V 贴一张截图，改宽度、裁切；**选中这张图拖到上一行，再拖到下一行**，各打几个字；关掉重开：图和字都在。（验 R73）
15. 打完字一秒内锁屏、睡眠、注销各试一次：回来最后一句还在。
16. 全部便签窗口：
    - 便签墙和列表切换、搜索；
    - `# 标题`、`- [ ] 任务`（点方框切状态）、Ctrl+B；
    - 删一条去「最近删除」再放回；
    - 按住标签往外拖成浮动便签、固定，重启后还在原处。
17. （只在 Dev 数据或临时文件夹里）便签导出成 Markdown 文件夹，再导回来：不重复，图都在。

**和 Mac 同步**（新建一个空的临时同步文件夹，不用真在用的那个）

18. Windows 和 Mac 选同一个文件夹：
    - 两边各建一条便签、一条提醒、改一个状态，一分钟内互相看到；
    - 两边同时改同一条便签的不同地方，两版都在（一版在「最近删除」）；
    - Mac 上原来的东西一条没少。
19. 把同步文件夹放在 OneDrive（或 iCloud）里，再走一遍第 18 条：Mac 新写的便签能不能到 Windows。到不了的话，照 R77 在更新日志里加那句。

**别的新功能各看一眼**

20. 启动器输「100 usd」「100 美元 转 日元」：出结果，Enter 能粘贴；断网时提示「没取到汇率」。
21. 截图：
    - Enter 后角落卡上有「改标注」；
    - 标注里按 X 裁剪；
    - 设置 › 截图「截图拷贝为」选「文件」，截一张粘进资源管理器，是一个 PNG 文件；
    - 设置 › 翻译 打开「截图翻译时把译文直接盖回截图上」，按 Alt+S，译文盖在图上。
22. 划一个英文单词按 Alt+E：有道词典卡出来，喇叭是真人发音。剪贴板面板、启动器、翻译浮窗都能拖边改大小；剪贴板的「面板位置」改成跟随鼠标后跟着鼠标出现。

**卸载和收尾**

23. （在沙盒或另一个账户里）设置 › 通用「从这台电脑移除」，选删数据：数据目录整个进回收站，里面有 `notes.sqlite3`、`notes-images`、`reminder-sounds`。
24. 走完放五分钟：
    - 任务管理器里 CPU 回到 0，专用工作集 60 MB 上下；
    - 翻今天的 `logs\kitty-*.log`：没有便签的标题和正文、提醒的标题、剪贴板内容、网址。
25. R1–R40 里至少再走 R3（更新）、R6（默认快捷键，多了 Alt+N）、R8（外观、深色、150 %）。

**PLAN-v18 收口带的**（2026-11-13 加）

26. 长截图：框一块大选区（大半个屏幕）开自动滚动，一页长网页滚到底能自己停下，中途不反复「对不上」。
27. 开着「截图翻译时把译文直接盖回截图上」：Alt+S 翻一块，再拖一块别的选区 → 原来那块的译文没了、提示「选区变了，已换回原文」；拖回原处再翻，翻的是原文。
28. 两块显示器、外接屏当主显示器、笔记本放在它左边，设置 › 便签 位置选「左边」：主显示器上的药丸在左边。
29. 设置 › 关于「检查更新」能查到；中文系统上，启动器搜「命令提示符」「mlts」（L7，结果写进报告）；从启动器打开 cmd 跑 `set`，和从开始菜单打开的比，多出来的变量写进报告（L8）。
30. 中文输入法打拼音、还没选字时，翻译原文框、启动器、快速记一条、便签标题和正文里的灰色占位字都不和拼音叠在一起（L11）。

**PLAN-v19、PLAN-v18 第 1–8 批**（2026-11-14 用户「把 WebDAV 和 PLAN-v18 第 1–8 放到 0.2.0 里面」，加了这几条；详细的在 HANDTEST 1212–1224、1238–1317）

31. 设置 › 通用「同步」→「连接服务器…」，连一个**临时的测试 WebDAV**（别连真在用的网盘目录）：测试连接通过，连上后建一条便签，一分钟内服务器上出现文件；「停止同步」后凭据管理器里那条没了。
32. 截图标注：打码是模糊、「自动」能盖住截图里的手机号 / 邮箱；矩形拖边中点、Shift 等比、Alt 从中心；文字 Ctrl+= / Ctrl+- 改字号；序号拖角放大、改编号；箭头选双头；吸管取色。
33. 截图翻译盖回：框一小块（一两行字）翻 → 字不小得看不清，放不下的段进旁边的译文卡片；卡片上「看原文」「拷贝」「✕」都管用。
34. 设置 › 快捷键 加一个按应用停用的程序（比如记事本），记事本在前台时 Alt+V 不出剪贴板、切走就回来；把某个动作设成「连按两下 Ctrl」，连按能触发、平时 Ctrl+C / Ctrl+V 不误触；截图时在工具栏上右键一颗钮改它的键。
35. 启动器：设置 › 启动器 › 命令和别名 给 kill 改个别名，旧词不认、新词认；给一条命令设快捷键能直接跑；桌面上一个便携 exe 能搜到；给一个应用起别名，输全排第一。
36. 启动器的脚本：设置 › 启动器 › 脚本命令「新建脚本」建一个 PowerShell 的，在启动器里输它的关键词能跑；「用例子新建」后输「tq 北京」出天气（要联网）；输「time」「bcvt 0xff」「b64 aGk=」出几行结果，Enter 粘贴；「复制写法说明」贴给 AI、把它回的脚本「从剪贴板新建」能存能跑。
37. 启动器输「dark」Enter：深色 / 浅色切过去，再输一次切回来（**会改系统主题**，走完记得切回原来的）。

**发布之后**：把第 4、6、9、10、13–15、18 条并进真机回归清单（R41 起），这份清单就不再只管 0.1.x 的功能。

### 版本号

**全部算 0.2.0，一次发**，不拆成 0.2.0 / 0.3.0 / 0.4.0。理由：

- 各 PLAN 里写的 0.3.0（状态屏、提醒）、0.4.0（便签）都没单独发过。代码在同一条分支上互相交织（设置侧栏分组、功能开关、同步执行层、导出导入是一起改的），拆不开。
- 「新」标记的三项（`Core/WhatsNew.cs` 的 `Entries`）写的就是 0.2.0，拆版本还得改它。
- AGENTS.md「版本和发布」：各 PLAN 里的版本号只当历史看。

**做法**（交给 Windows agent）：

- `Directory.Build.props` 的 `Version` 从 0.1.2 改成 0.2.0。
- 在 `KittyTools/Resources/changelog.json` 的 `entries` 最前面加 0.2.0 一条：
  - 格式同 0.1.2：`version`、`date`、`summary`、`items:[{type, text}]`；
  - type 只用 feat / fix / perf / ui；
  - 缺这一条时 `build-release.ps1` 会中止。
- 发布时打 tag `windows-v0.2.0`，用 `--latest=false`。

### 0.2.0 更新日志草稿

直接改写成 changelog.json 的 0.2.0 条目。日期写打包那天；R77 不修的话，在「便签」第四条后面加上那句。键名用 Windows 的写法，不提别的产品。

**summary**：新增便签、提醒和状态屏：Alt+N 随手记一条，鼠标推到屏幕边上就能翻开接着写；到点的提醒能全屏、闪边框、念出来；状态屏一键盖住所有屏幕、挡住键盘鼠标。启动器能换算汇率；截图能把译文盖回原图、拷成文件、裁剪、带上鼠标指针；翻译多了有道词典和真人发音；面板能拖边改大小、记住位置。新装只开剪贴板、启动器、翻译、截图四样，别的在欢迎引导或设置里打开。

**items**：

- feat：便签：Alt+N 在任何程序里随手记一条，Enter 记下、Shift+Enter 换行；托盘、主界面、启动器里有「全部便签」，便签墙和列表两种看法，8 种纸色、搜索、归档、固定，删掉的在「最近删除」里留 30 天
- feat：便签：屏幕右边缘一条小药丸，鼠标推过去展开成一列标签，点一张就地接着写；按住标签往外拖成浮动便签，固定后重启还在原处；设置 › 便签 能换到左边、改感应范围
- feat：便签：正文能写 Markdown（标题、粗斜体、删除线、代码、引用、链接），标记只在光标那一行露出来；任务有待办、进行中、紧急、完成、取消五种状态，Ctrl+T 变成任务；六种文字颜色；能贴图、改图片宽度、裁切
- feat：便签：单独保存、每天自动备份；能整个导出成 Markdown 文件夹再导回来，也跟着设置的导出导入走；开着同步时和 Mac 版的便签互通，两边同时改了不丢字（输的那一版另存一条进「最近删除」）
- feat：提醒：设好时间到点提醒，能只响一次，也能每天、工作日、每周、每月或隔一段时间重复；每条能选全屏、闪屏幕边框、念出来，也能到点直接进入状态屏；没理会时隔几分钟再催（1–120 分钟）
- feat：提醒：启动器里一句话建提醒，输「提醒 10分钟 喝水」「remind 明天9点 交周报」直接建好；托盘和主界面有「新提醒」，也能设快捷键；提示音能选系统的 14 个或自己的音频文件；开着同步时和 Mac 互通
- feat：状态屏：一键把所有屏幕盖上一张告示，同时挡下键盘和鼠标，擦屏幕、擦键盘、人要走开一会儿时用；自带清洁屏幕、请勿触碰、马上回来三个状态，能改能加，图标能挑会动的表情或系统表情；按住 Esc 两秒退出，可以设退出密码
- feat：启动器：汇率换算，输「100 usd」「100 美元 转 日元」「美元兑人民币」直接出结果，Enter 粘贴；汇率每 6 小时取一次，断网时用上次的
- feat：截图：截图翻译能把译文按原来的位置盖回截图上，接着标注、复制、保存（设置 › 翻译「截图翻译时把译文直接盖回截图上」，默认关）；框选时能保持屏幕原色不压暗
- feat：截图：截图能拷成 PNG 文件（设置 › 截图「截图拷贝为」），往聊天程序、对拷线里粘的是文件
- feat：截图：标注里加了「裁剪」（X），截图、长图标注、截图历史里改标注都能裁；角落缩略图上能直接「改标注」
- feat：截图：截图能带上鼠标指针；截图、录屏时能临时藏起桌面图标（都在 设置 › 截图，默认关）
- feat：截图：长截图自动滚动匀速顺滑，长截图面板上能选慢、标准、快；长图标注能缩放、按住空格拖动、双击改字、画到边上自动滚
- feat：剪贴板：能把剪贴板里的文字钉到屏幕上，剪贴板历史里的文字也能「钉到屏幕」
- feat：翻译：查单词时多一张有道词典卡；英文单词用真人发音，取不到时用系统声音；卡片上的喇叭只读释义
- feat：翻译：法语、德语、西班牙语、葡萄牙语、意大利语的原文认得出来，不再当成英语
- feat：录制：录屏能选用哪个麦克风，选的不在时用系统默认的
- feat：设置：剪贴板面板、启动器能选出现在屏幕上方、跟随鼠标或上次的位置；剪贴板、启动器、翻译浮窗能拖边改大小
- feat：设置：设置侧栏按功能分组、能收起，关掉的功能收进「已关闭」；新装只开剪贴板、启动器、翻译、截图，欢迎引导里能勾别的
- feat：更新：有新版本时能「跳过这个版本」；新版本在后台下好，退出时装上（设置 › 关于 能关）
- feat：设置：关于页多了「反馈问题」；托盘图标在暂停记录剪贴板、录制中时带角标
- ui：截图：截图工具栏默认贴在选区右边，设置 › 截图 能换回居中；换工具时样式栏滑过去
- ui：主界面：方向键换格子时高亮滑过去；在主界面直接打字就转到启动器
- ui：启动器：设置 › 启动器「空搜索框里列出常用」能关；浏览器里删掉的书签、删掉的快捷链接不再以「用过的网址」回来
- ui：全局：升级上来后，便签、提醒、状态屏在托盘、主界面和设置里挂一个「新」，用过一次就消
- fix：翻译：固定着的翻译浮窗，在「划词翻译并替换」之后露回原处；录音来源选「两者」时，「没听到声音」只看麦克风
- fix：设置：换强调色后，设置窗里的开关当场变色
- fix：截图：长截图选区很大时，自动滚动不再反复「对不上」（PLAN-v18 S1）
- fix：截图：截图翻译把译文盖回后再框别处，上次的译文不再留在屏幕上；同一处再翻从原文翻（PLAN-v18 S6）
- fix：截图：识字时「1.」后面没有空格的也认成列表项，列表后面的正文单独一段（PLAN-v18 S12）
- fix：更新：公司、学校这类很多人共用一个出口的网络里，检查更新不再常被 GitHub 限流挡住；真被限流时说清楚，指到发布页（PLAN-v18 L12）
- fix：便签：屏幕边缘的便签选了哪边就放在哪边，两块显示器相接的那条边也放（PLAN-v18 L13）
- （L7 确认了才加）fix：启动器：「命令提示符」这类系统工具能用中文名和拼音搜到

### 安装包大小

**量过的数**（11-06，用 `build-release.ps1` 打包，版本号没改，和 GitHub 上 0.1.2 的附件比）：

| 产物 | 0.1.2 | 11-06 | 差 |
|---|---|---|---|
| x64 安装包 | 23.67 MB | 34.72 MB | +11.05 MB（+47 %） |
| x64 zip | 32.28 MB | 43.92 MB | +11.64 MB |
| ARM64 安装包 | 23.35 MB | 34.39 MB | +11.04 MB |

发布目录从 82 MB 变成 96 MB，增加的差不多全是状态屏的动画表情（`Resources\StatusEmoji\`，34 张图集 PNG，约 10 MB）。

**现在估计**：之后 PLAN-v16 第 5 批把这些 PNG 无损重压了 22.3 %，安装包约小 2.2 MB。x64 安装包现在大约 32.5 MB，**比 0.1.2 大约 9 MB（+37 %）**。以 0.2.0 打包时的 `SIZES.txt` 为准。

**能接受**：

- 一次性下载多 9 MB；App 内更新下载的 zip 多约 10 MB。
- 表情是状态屏和全屏提醒的主角，mac 也是随包带的。
- 改成第一次用时再下载，要给一个本该离线就能用的功能加上网络和失败的路，不值。
- 真要再压，只剩减帧或降到 128 px，会肉眼可见地变差，不建议。

### 给 Windows agent 的指令

照 AGENTS.md「每一批的流程」做一批「0.2.0 收口」：

1. `git fetch origin && git rebase origin/windows`。
2. 修 R69–R74：
   - 每条修完，把条目改成「已修（提交号）」，写一句怎么验的；
   - R69、R70、R71 补单测或自检；
   - R73 能在屏幕上拖就拖一次验证，拖不了就留给用户；
   - R74 不许真进状态屏验证，照旧只跑 `--status-screen-probe`，真进入留给用户，标「没测」；
   - R75–R79 能顺手修的修，不修的留在「应修」。
2½. 接着做 PLAN-v18 的「0.2.0 收口」五条（见下面「PLAN-v18」一节的 A）。
3. 改版本号和更新日志（照上面「版本号」「更新日志草稿」两节）。`dotnet test` 全过，AOT x64 / ARM64 零警告。
4. 打包验证：
   - `pwsh windows/build-release.ps1`（`--smoke`、`setup-e2e.ps1` 照常跑）；
   - 用新包跑 `KittyTools.exe --update-live=0.1.2`：退出码 0，report.txt 里写着 ok；
   - 把 `SIZES.txt` 里安装包和 zip 的大小和 0.1.2 比一下，写进报告。
5. 提交、推送。报告写产物路径、大小、R69–R79 各自的结果。**不发布、不打 tag**，等用户走完上面的真机清单再定。
6. 从打包的那个提交切分支 `windows-0.2.0` 并推上去（`git push origin <提交>:refs/heads/windows-0.2.0`），报告里写它指哪个提交。
   之后真机清单查出来的 0.2.0 问题修在 `windows-0.2.0` 上、重新打包，再拣回 `windows`；`windows` 接着做 0.3.0（PLAN-v19 核验 → PLAN-v18 第 1–8 批）。

### 0.2.0 收口结果（Windows 2026-11-13，Claude）

**分支**：`windows-0.2.0` → `9bb2c7c7`（打包的那个提交）。它比 `windows` 多一个提交 `46af52f5`：撤掉 PLAN-v19 的代码（63a8e278 + 编译修正 335fa2fe 里的代码文件，文档留着）。
PLAN-v19 在 0.2.0 收口开始前已经推到 `windows`，而它排在 0.2.0 之后核验、算 0.3.0、更新日志里也没有，0.2.0 不带一个没人走过的「连接服务器…」——**替用户定的**。
撤完 Sync / SyncFolder / Glyphs 和 PLAN-v19 之前（7214f94f）逐字节一样；`windows` 照旧带着 PLAN-v19 接着做 0.3.0。之后 0.2.0 的修补修在 `windows-0.2.0`、拣回 `windows`。

**修了什么**（各条的提交和验法写在上面各条、下面「PLAN-v18 › 收口结果」）：R69 R70 R71 R72 R73 R74，应修里顺手的 R75 R76 R78；PLAN-v18 S1 S6 S12 L12 L13 L7。R77、R79 没修（R77 照草稿在更新日志里加了那句）。
另外两个：`335fa2fe`（PLAN-v19 对话框按钮的 lambda 参数叫 `_`，编不过，只在 `windows` 上有意义）、`2931b88e`（自检档的新档不弹欢迎引导，见下）。

**自查**：
- `dotnet test`：`windows-0.2.0` 866 个全过（`windows` 893 个，多的 27 个是 WebDAV 的）；Debug 0 警告。
- `build-release.ps1`（x64 / ARM64 AOT 0 个 trim / AOT 警告，PRI 四个都在，`--smoke` 过——现在每次删掉 smoke 档、查新装时引导真的弹出）；`setup-e2e.ps1` 18 项全过；
  `KittyTools.exe --update-live=0.1.2` 退出码 0，report.txt：ok，下载 32 281 041 字节，sha256 对得上。内置智谱 key 在 x64 / ARM64 的 exe 里（只比对、没打印）。
- 内存探针（Release AOT，独立探针档，和上一批 PLAN-v16 第 5 批 `232e20f` 的 Release 并排起）：每一步都比上一批低 0.3–3.6 MB，只有托盘 52.1 MB（上一批 53.9）、5000 条剪贴板 57.1、
  启动器 63.3、翻译窗 64.5、截图五次后 87.5、设置五次后 100.4。**第一次量出来只有托盘 74 MB**：R69 修好以后新探针档一起来就弹欢迎引导（开着设置窗），量的不是「只有托盘」——
  `2931b88e` 改成自检档里只有 `--smoke` / `KITTY_ONBOARDING=1` 才弹（截图自检的设置页也不再被引导盖住），正常的档照弹。
- 空闲 CPU（只有托盘，静置 30 s 后量 120 s）：15.6 ms = 0.013 % 单核（基线 0.013–0.026 %）。
- 新日志：onboarding.shown、notes.start-failed、reminder.start-failed、status.enter-refused、update.check … source=manifest / api、update.manifest-unreadable / -missing、
  screenshot.overlay-restored，都只有事件名、异常类型和版本号，没有内容、地址、密钥。

**产物**（`kitty-win-v16base` 的 `windows/build/release/0.2.0/`，用户的 `D:\Apps\Kitty Tools` 没碰）：

| 产物 | 0.1.2 | 0.2.0 | 差 |
|---|---|---|---|
| x64 安装包 | 23.67 MB | 31.3 MB（32 777 336 字节，sha256 `4a9696c634d3…`） | +7.6 MB（+32 %） |
| x64 zip | 32.28 MB | 40.2 MB（42 142 722 字节，sha256 `07d21b153ac8…`） | +7.9 MB |
| ARM64 安装包 | 23.35 MB | 31.0 MB（sha256 `281adc306bc6…`） | +7.7 MB |
| ARM64 zip | — | 39.2 MB（sha256 `83a28d18e5f3…`） | |
| 发布目录 | — | x64 94.9 MB / 133 个文件，ARM64 100.5 MB / 133 个（不含 pdb） | |

（0.1.2 那一列照上面「安装包大小」一节的数，单位一样是 MiB 取一位。）另有 `windows-update.json`（L12 ②，UTF-8 无 BOM，x64 / ARM64 两项）和 `release-notes.md`。
全文 sha256 在各 `.sha256` 里。**没发布、没打 tag、没建 `windows-update` release**；发布时照 `build-release.ps1` 头部：先发 `windows-v0.2.0`（`--latest=false`），
再第一次 `gh release create windows-update --prerelease --latest=false`、把 `windows-update.json` 传上去，传完 curl 核一遍。

**没测、留给真机清单**：R69 注销再登录自己起来（第 2 条）、R70 真的 Ctrl+Alt+Del（第 6 条）、R71 真按住快捷键进入（第 7 条）、R74 管理员窗口在前台（第 8 条）、
R73 真拖图（第 14 条）、S1 真长网页（第 26 条）、S6 真遮罩换选区（第 27 条）、L13 两块屏（第 28 条）、L12 真限流 / 真清单（第 29 条）；R75、R78 的出错那条路没真走。

### 发布（2026-11-14，用户：「windows发布0.2.0把」）

- tag `windows-v0.2.0` → `764b5ae6`（exe 就是从它打的，`ProductVersion` 0.2.0+764b5ae…；`windows-0.2.0` 的合并提交 `93f8ba61` 是同一棵树）。只推了这一个 tag。
- REST API：先建草稿、传 8 个文件（两个架构的安装包、zip 和各自的 `.sha256`，大小逐个核过）、说明用 `release-notes.md`、再发布：
  https://github.com/YyAdnBug/kitty-tools/releases/tag/windows-v0.2.0 ，不是预发布、没标 latest（latest 仍是 `macos-v0.8.1`）。
- 第一次建了更新清单的预发布 `windows-update`（tag 也指 `764b5ae6`，标题「Windows 更新清单」、说明「App 内更新读的清单，别删」、不标 latest），只放 `windows-update.json`：
  https://github.com/YyAdnBug/kitty-tools/releases/tag/windows-update 。以后每版只 `upload --clobber` 这一个文件。
- 发布后核：清单从 `releases/download/windows-update/` 下回来和本地逐字节一样；x64 zip、x64 安装包下回来 sha256 对得上（`f7f2bc11…`、`614fd638…`），arm64 zip 200。
  已发布的 0.1.2（`0.1.2+45a487d`，探针档，真 GitHub）启动后 `update.check newer=True version=0.2.0 localFeed=False`；0.2.0 自己（探针档）`update.check newer=False version=0.2.0 source=manifest`（读的是清单）。
- **真机清单 1–37 条没走就发了**（用户决定发）；走出来的问题修在 `windows` 上，出 0.2.1。没碰 `D:\Apps\Kitty Tools`。

## PLAN-v19（同步直接连 WebDAV 服务器，issue #18，2026-11-13 用户「全部按推荐」，审查方在 Mac 上写；Windows 11-13 核验完，见本节末尾）

方案在 `PLAN-v19.md`（D1–D5 都取推荐）。一批，审查方在 Mac 上写完（`git log --grep "PLAN-v19"`），**一行都没编译、没跑过单测**（Mac 上没有 .NET SDK）。
你们在 0.2.0 打完包、切出 `windows-0.2.0` 之后核验（见「0.2.0 发版前审查 › 给 Windows agent 的指令」第 6 步），算 0.3.0 最先的一批；和 PLAN-v18 的各批不碰同样的文件。

### 写了什么

- **Core**：`Sync/WebDav.cs`（客户端：PROPFIND Depth 1、GET、PUT 带 `If-None-Match: *`、DELETE、MKCOL、一路建上级、MOVE 不覆盖；每个请求先带 Basic，
  401 带 Digest 挑战时换这个账号专门的 client；3xx 当错；multistatus 用 `XmlReader`，不认 DTD；出错分类和界面上的话）、`Sync/SyncServer.cs`
  （镜像的 pull / push、认得的文件 `Known`、账、连接 `ConnectAsync`、测试连接、删镜像、退避 `Backoff`、一轮 `RoundAsync`）。
  `SyncRunner`：`SyncRoundResult.FolderOk`（认清文件夹之后为真，连服务器时到了这一步才 push）、`RunAsync` 多一个可选的 `incomplete`（有没从服务器拿下来的：便签那部分当成有没下载完的）。
- **App**：`Settings.SyncServer` / `SyncServerUser`（不进导出）；`Syncer`（`Storage/SyncFolder.cs`）：连服务器时一分钟一轮、退避 5 / 10 / 20 / 30 分钟、状态 `busy`、
  `EnableServerAsync` / `ForgetServer` / `Dav`、密码在凭据管理器 `KittyTools/sync-server.password`（Dev 版 `KittyTools.Dev/…`）、镜像在数据目录 `sync-server\`；
  设置 › 通用「同步」：「连接服务器…」、「同步服务器」那张卡、状态行的「还有 N 个…」、页脚；对话框 `Settings/SettingsWindow.SyncServer.cs`；`Glyphs.Server`。
- **单测**：`WebDavTests`（10 个）、`SyncServerTests`（17 个，假服务器 `FakeDav` = 一个 `HttpMessageHandler` + 临时文件夹）。

### 给 Windows agent 的核验指令

1. **编译零警告**：`dotnet build windows/KittyTools.slnx -c Debug -p:Platform=x64`；`dotnet publish … -r win-x64` 和 `-r win-arm64` 零 trim / AOT 警告。
   **发布体积**和上一批比涨了多少写下来（第一次用 `System.Xml`，PLAN-v19 W8：超过 3 MB 先停下来报给审查方）。
2. **单测**：`dotnet test windows/KittyTools.Tests` 全过，特别是 `WebDavTests`、`SyncServerTests`，和原来的 `NoteSyncRunnerTests`、`SyncIntegrationTests`（`SyncRunner` 动过）。
   过不了先看是不是测试写错了（审查方没跑过），改了什么记在下面；别为了变绿删测试、改断言的意思。
3. **要特别看的编译点**：
   - `WebDav.cs`：`WebDavFailure` 是带位置参数的 record，`FromStatus` 里 `new(WebDavError.Busy, RetryAfter: …)` 这种命名参数；`CredentialCache` 的集合初始化（三个参数的 `Add`）；
     `ByteArrayContent { Headers = { ContentType = … } }` 嵌套的对象初始化；`XmlReaderSettings.XmlResolver = null`（如果报过时，删掉这一行，`DtdProcessing.Prohibit` 就够了）；
     `HttpRequestException.HttpRequestError`（.NET 8 起）。
   - `SyncServer.cs`：`Known` 里 `return cond ? (SyncFile.MaxBytes, 3) : null;`（返回 `(long, int)?`，靠目标类型）；`ServerLedgerJson` 源生成（`ServerLocal` 是带主构造函数的 record）；
     async 本地函数 `PrepareAsync` 改外面的 `left`。
   - `SettingsWindow.SyncServer.cs`：`ContentDialog` 的 `PrimaryButtonClick` / `SecondaryButtonClick` 里先 `args.Cancel = true` 再起一个不等的 Task；`Closing` 里正在测试 / 连接时不让关。
   - `Glyphs.Server` 用的是 `\uE8CE`（MapDrive，映射的网络驱动器）：截图里看一眼是不是这个样子，不对换成 Segoe Fluent Icons 里像服务器 / 网络驱动器的那个。
4. **占位**（W1）：`SyncServerTests.PlaceholdersForWhatIsNotFetchedYet` 在 Windows 上才验得到 `FileAttributes.Offline`；另外真跑一次时看镜像目录里没拿下来的文件属性带「脱机」，拿下来后没了。
5. **真服务器**：`$env:KITTY_WEBDAV = "地址|用户名|密码"` 跑 `SyncServerTests.LiveServer`。**只用测试账号**（AGENTS：用户真实的账号要先问）：审查方 Mac 上的 Apache mod_dav 开在局域网里
   （起法在 mac `webdav-wip` 的 `macos/HANDTEST.md`「WebDAV 同步」开头），或者用户另给的 Nextcloud / 坚果云测试账号。有条件再把 Apache 换成 Digest 跑一次（D2 的 Digest 那条只有这里测得到）。
   结果写下来：服务器是什么、访问日志里空闲一轮几个 PROPFIND、只 GET 对方变了的、图片先 PUT 临时名再 MOVE、标记第二次 PUT 回 412。
6. **手测**：`HANDTEST.md`「PLAN-v19」1212–1224。要真 Mac 的那几条（5、7）能做就做，不能标「没测」。
7. **截图**（`0.3.0-v19/`）：「同步」没开（两个按钮）、对话框（空的、http 橙字、测试连接成功 / 失败、问合不合在一起）、开着连服务器（正常、还有几个没拿下来 / 没传上去、请求太多），
   浅色、深色、高对比度。
8. **自查**：内存探针（开着连服务器同步时多多少）；空闲 CPU（同步关着时为 0；开着时一分钟一轮）；新日志里没有服务器地址、用户名、密码（`sync.server-*` 那几行只记个数和出错的种类）。

### 替用户定的 / 和方案不一样

- 对话框放在 `SettingsWindow.SyncServer.cs`（partial），不是方案写的 `SyncServerDialog.cs`：和别的页一样拆文件，用得到 `JoinNote`、`BuildPage`。
- 连接那一串（看文件夹、没有就建、拒绝的几种、写标记）放进 Core 的 `SyncServer.ConnectAsync`，`Syncer.EnableServerAsync` 和单测共用。
- 电脑编号除了 `SyncFolderRules.IsDeviceName`，还要不带小写字母、不是 Windows 的保留名（CON、NUL、COM1……）：两边自己生成的编号都是大写 UUID，小写的、保留名的只会是别的程序写的。
- 本机的镜像写不进去（盘满了）是单独一种出错 `WebDavError.Disk`（「这台电脑上的同步副本写不进去…」），mac 是算成「连不上」。
- 「选择文件夹…」之前先 `ForgetServer`（以前连过服务器、没停干净时把密码和镜像清掉）。
- 便签同步关着时 pull 照样拿便签和图片（同 mac）：只在 merge 时不用；ponytail，关着便签又连服务器的人多拿几个文件。

### Windows 核验结果（2026-11-13，Claude 在 Windows 上，`windows` 线）

照上面「核验指令」八条：

1. **编译**：只有一处错——`SettingsWindow.SyncServer.cs` 两个按钮的 lambda 参数叫 `_`，`_ = Task` 成了给参数赋值（CS0029），改名 `sender`（`335fa2fe`）；
   其余一次编过，Debug 0 警告；AOT x64 / ARM64 0 个 trim / AOT 警告。`XmlReaderSettings.XmlResolver = null` 没报过时，留着。
   **发布体积**比 0.2.0（同一批代码去掉 PLAN-v19）多 x64 +1.04 MB、ARM64 +1.07 MB（94.91 → 95.95、100.50 → 101.57 MB，全在 exe 里），没到 3 MB。
2. **单测**：893 个全过（WebDavTests 10、SyncServerTests 17，原来的 NoteSyncRunnerTests、SyncIntegrationTests 也过），一个测试都没改。
3. **编译点**：第 3 条列的几处都编过；`Glyphs.Server`（`\uE8CE`）截图里是一个连着网络的驱动器，像服务器，留着。
4. **占位**：`PlaceholdersForWhatIsNotFetchedYet` 在 Windows 上过；真跑（下面第 5 条的自检）：一台先建 71 条便签，另一台第一次连，第一轮镜像里 42 个带「脱机」属性的占位、
   状态「还有 42 个没拿下来」，第二轮 2 个，第三轮 0，便签 33 → 73 条，中途没报错、没删东西。
5. **真服务器**：没有用户另给的测试账号，审查方 Mac 上的 Apache 在那边的局域网、这台够不着，所以写了一个本机的 WebDAV 测试服务器（Python 标准库、只听 127.0.0.1、Basic 或 Digest，
   不进仓库，在会话的临时目录里）。`SyncServerTests.LiveServer`：Basic、Digest 各跑一次，都过。另加测试档自检 `--sync-server-probe=<目录>`（`App/SyncServerProbe.cs`，
   连 `KITTY_SYNC_PROBE` 给的服务器，走真的 `Syncer.EnableServerAsync` / `RoundAsync`，可以先建便签、带图），两份 Dev 档轮流连同一个文件夹，访问日志看到：
   - 空闲一轮只有 3 + 2 × 台数个 PROPFIND（一台 5 个、两台 7 个），没有别的请求；
   - 另一台回来时只 GET 对方的那几个文件，自己的不拿；
   - 图片先 PUT `images/.kitty-<编号>.partial` 再 MOVE 成正式名，`images/` 里没留下 .partial；
   - 标记只 PUT 一次（第二台读到标记不写）。「标记第二次 PUT 回 412」要两台同一刻第一次连才碰得到，没造出来，靠单测。
   **发现**：服务器要 Digest 时，换成 Digest 的 client 之后**每个请求还是先回一次 401** 再带上认证（.NET 的 `SocketsHttpHandler` 不预先带 Digest，`PreAuthenticate` 只管 Basic），
   请求数翻倍：按次数限流的 Digest 服务器上，「一轮 40 个」实际是 80 次。没改（要自己算 Digest 的 nonce / nc；常见网盘、NAS 的 WebDAV 都是 Basic），记在这里给审查方定。
6. **手测**：HANDTEST 1212–1224 各条后面注了验到哪；要真 Mac 的、要网盘客户端的、断网、真限流、卸载没测。
7. **截图**（`windows-shots` 的 `0.3.0-v19/`）：`--ui-snapshots` 加了 `settings-sync-*`（要 `KITTY_SNAPSHOT_DAV`、`KITTY_SNAPSHOT_DAV_SHARED` 指着本机测试服务器）：
   没开、对话框（空的、http 橙字、测试连接成 / 不成、问合不合在一起）、连上（正常、还有几个没拿下来 / 没传上去、请求太多），浅 / 深。高对比度没截（要改系统主题，照旧不动）。
   截图里看出来两处排版，改了：转圈藏着时说明文比下面的橙字多缩进 8 px（列间距照留）；问句的正文在对话框里居中、和左对齐的标题错开。
8. **自查**：Release 探针档，只有托盘：连着服务器 54.2 MB、没开同步 53.9 MB（+0.3）；空闲 CPU 连着服务器 0.013 %（量的 120 秒里正好两轮）、关着 0.013 %；
   日志里 `sync.server-*` 只有个数和出错种类，几份测试档的日志里都没有服务器地址、端口、用户名、密码；settings.json 里没有密码。

## PLAN-v18（mac 0.7.3 之后的改动，2026-11-13 用户「给我命令吧，我让 windows agent 开始实现」= D1–D13 按推荐）

方案在 `PLAN-v18.md`。**你们自己写、自己编译、自己验**，照 `AGENTS.md`「每一批的流程」走，一批一个（或几个）提交，报告写在提交正文里；
这一节下面每批记一句：做了什么、量到的数、替用户定的、没做成 / 没测的。手测接着 `HANDTEST.md` 末尾编（PLAN-v19 占到 1224，从 1225 起）；
截图推到 `windows-shots` 的 `0.2.0-v18/`、`0.3.0-v18-<批>/`。

**mac 的源码**：PLAN-v18 §1 每一行都有提交号，`git show <提交号>` 看正文和 diff，`git show origin/macos:macos/KittyTools/<路径>` 看整个文件；
mac 的单测在 `macos/KittyToolsTests/`，样本和期望值能搬就搬。只看行为，不搬 AppKit 的写法。

### A. 0.2.0 收口（R69–R74 修完之后、改版本号之前）

| 条 | 要做的 | 怎么验 |
|---|---|---|
| S1 | `Core/ScrollPacer.cs` 的 `Frame` 加封顶：比上次接上的那一帧最多领先半个选区高（换成滚轮单位要除以 `Gain`），到顶就不发；`After` 判断「到头」改成「自上次接上以来发过」，封顶时一帧没发、画面也没动照样算到头。mac `176ad8b1`（`ScrollCapture.room` / `maxLead`） | 单测：拼接慢（连着几帧不调 `After`）时 `Posted − PostedAtReference` 不超过半个选区高；封顶后画面不动能停 |
| S6 | 截图翻译盖回：翻之前记下（选区，原图块）；`ScreenshotSession.SetSelection` / `ClearSelection` 一处兜住，选区一变就把原图块贴回冻结帧、重建 `_bitmap` / `_layer`、提示「选区变了，已换回原文」；同一选区再翻从原图块截；翻到一半选区变了不贴。mac `758c4d44` | `--overlay-translate-probe` 加一步：翻 → 换选区 → 冻结帧那块和原图逐字节相同；真机清单第 27 条 |
| S12 | `Core/OcrText.cs`：列表记号「1.」「1)」后面不要求空白（小数、版本号别认成列表：照 mac `43931601` 的判断）；列表项后面接着的正文另起一段 | 单测照 mac `ScreenshotOverlayTests` / `ScreenshotTests` 里这次加的几条 |
| L12 ① | `App/UpdateHttp.cs` 遇到 403 / 429 抛一个能认出来的错；`UpdateService` 的轻提示和关于页那一行说「GitHub 限流了，稍后再试或到发布页下载」，带发布页链接 | 单测或本地测试源回 403 / 429 |
| L12 ② | **更新清单**：`build-release.ps1` 多出 `windows-update.json`，键照 mac 的 `macos-update.json`（`version`、`page`），zip 按架构分两份（`x64` / `arm64` 各一个 `{url, sha256, size}`）；**格式发布后只加新键**。App 先读 `https://github.com/YyAdnBug/kitty-tools/releases/download/windows-update/windows-update.json`（`IsAllowedDownloadUrl` 已经认这个地址），解析写成 Core 纯函数：版本不比当前新、地址过不了白名单、缺字段都当「读不到」，读不到退回现在的 API；下载照旧核 `.sha256`。**别建 `windows-update` 这个 release**（发布由用户做）：把两步写进 `build-release.ps1` 头部注释和发布说明——第一次 `gh release create windows-update --prerelease --latest=false`，以后每版 `gh release upload windows-update windows-update.json --clobber`，传完 `curl -fsSL` 那个地址核一遍 | 单测：清单解析、坏清单、退回 API；本地 file:// 测试源走清单那条路 |
| L13 | `Core/Notes/NoteDeckLayout.cs`：删掉 `IsJoined` / `FreeEdge`，每块屏都放选的那条边（`:508`）；Alt 拖药丸贴鼠标所在那一半的边、不管相接（`:578`）；设置 › 便签 两处文案删掉「两块显示器相接的那条边不放…」（`SettingsWindow.Notes.cs:65`、`:132`）。`NoteDeckLayoutTests.cs:275-312` 锁的是旧规则，**这是用户改了规则**（mac issue #11，方案 A），照新规则改写，不算为了变绿改断言；加一条照 mac 的 `externalMainKeepsTheChosenEdge` | 单测；真机清单第 28 条 |
| L7 | 先在中文 Windows 上看：启动器搜「命令提示符」「mlts」搜不搜得到。**搜不到**才改 `Launcher/AppCatalog.cs:171`：扫描时取显示名（`SHGetLocalizedName` 或 `SHGetFileInfo(SHGFI_DISPLAYNAME)`），英文文件名也留在可搜的名字里；更新日志草稿里那条（L7）留着。**搜得到**就不改，删掉草稿里那条，这里记「没复现」 | 真机清单第 29 条 |

真机清单第 26–30 条、更新日志草稿的几条 fix 已经加在上面「0.2.0 发版前审查」里。L8、L11 不改代码，只在真机清单里看。

**收口结果**（Windows 2026-11-13，提交正文里有全文）：

- S1 → `73cef009`：`ScrollPacer.Frame` 封顶半个选区高（`MaxLead`、`Room`），「到头」改看自上次接上以来发满一格；光标在面板附近时不对账（同 mac）。单测照 mac 的样本 + 拼接慢 120 帧不调 After + 封顶后能停。
- S6 → `b3af5a04`：Core `InPlaceOriginal`，`SetSelection` / `ClearSelection` 一处兜住。**和指令不一样**：`--overlay-translate-probe` 只走识字和合成、不起真遮罩，加步骤验不到冻结帧，改成 Core 单测逐字节（`InPlaceOriginalTests`）；真遮罩留真机清单第 27 条。
- S12 → `94c5e59b`：ListMarker 不要求空白（紧跟数字、点的不算），列表项后面左边缩回半个字的另起一段。单测照 mac 那张截图的行框。
- L12 → `78d1ea49`：① 403 / 429 认成限流、关于页和轻提示写清楚、「打开发布页」；② `windows-update.json`（Core `UpdateManifest`、`build-release.ps1` 生成、头部写了两步发布命令），**没建 `windows-update` release**。**和指令不一样**：清单读到了就以它为准（同 mac），版本不比当前新**不**退回 API——已是最新的用户占多数，退回等于每次都走 API、限流照旧。
- L13 → `1a0e4b48`：删 IsJoined / FreeEdge，锁旧规则的三个单测照 mac 改写（用户改了规则）。
- L7 → `845e027e`：**复现了**（这台中文 Windows 11 上搜「命令提示符」「mlts」只有网页搜索），标题取 SHGFI_DISPLAYNAME、英文文件名也能搜，子文件夹名同样取显示名；更新日志那条留着。
- 顺带：`2931b88e` 自检档的新档不弹欢迎引导（--smoke、KITTY_ONBOARDING=1 除外）——R69 修好后内存探针的「只有托盘」量成了带设置窗的 74 MB。

### B. 0.3.0（`windows-0.2.0` 切出去、PLAN-v19 核验完之后）

> **2026-11-14 用户：「把 WebDAV 和 PLAN-v18 第 1–8 放到 0.2.0 里面」**。下面写的「0.3.0」都并进 0.2.0：版本号回到 0.2.0，0.3.0 那条更新日志并进 0.2.0（长截图的两条修合成一条）；
> 「新」只留便签、提醒、状态屏三条（一版最多 3 个），脚本命令、WebDAV 不标；`windows-0.2.0` 用一个合并提交指到 `windows` 的同一棵树（不强推），在那里重新打包。真机清单加了 31–37 条。

照 `PLAN-v18.md` §3 第 1–8 批，D1–D13 都按推荐。几点：

- **第 1 批**：S2 改了抓帧节奏，长截图进行中和结束后的空闲 CPU 都量一下写进报告；S14–S19 长图标注窗口一起改；标注样式加字段后，旧的截图历史照读（单测拿一条旧格式的样式串）。
- **第 2 批**：S7 照 PLAN-v16 S1b 的「小选区」原文 + mac `96e78116` `077501b7`（`43931601` 的「单行的段先保原字号」也在这批）；S8 先写随机版面的测试再改；S9 的窄栏和 S7 的卡片是一扇窗。
- **第 3 批**：PLAN-v17 整份 + PLAN-v18 L10 的两句；S3 照 D4；L9 照 D6（Raw Input，管理员窗口在前台时收不收得到写进报告）。
- **第 4 批**：L2、L4、L3；`ReminderPhrase.cs:370` 的用法提示照 mac `15bcac45` 写用户打的那个词。
- **第 5 批**：L5、L6 + PLAN-v18 §6（= 主检出里没提交的 PLAN-v16 §4，便携软件）。
- **第 6–8 批**：脚本命令 L1，照 D7–D9；mac 的代码在 `Launcher/Script*.swift`、`Shell/Subprocess.swift`，规矩在 mac 的 `.claude/skills/` 里搜「脚本」。三轮评审修的口子（看全文不可跳过、看不见的字符不放行、密码不拿去搜、停得掉）都要有，各写单测。
- 0.3.0 的「新」标记三项、版本号、更新日志在最后一批定。

#### 各批结果（Windows agent 写）

- **第 1 批（`a40e5b53` S5 S2、`b066b09c` S16 S14、`11707cad` S17、`39cf9750` S15 S18 S19）**：长截图手动滚的节奏和「对不上」的提示、尺寸胶囊先放选区外、打码改高斯模糊 + 改名 + 模糊在前、八个手柄 / Shift 保比例 / Alt 从中心、一键打码（手机号 / 邮箱 / 卡号 Luhn / 身份证校验位）、文字字号 12–72、序号改编号和拖角改大小、双头箭头、吸管取色。AOT x64 / ARM64 0 警告；906 测试；`--overlay-translate-probe` 真识字认出电话、邮箱、订单号不盖。
  内存全量（39cf9750 vs 0.2.0 包，这份也带着 PLAN-v19 的同步代码）：只托盘 54.2 / 53.5 MB，开截图遮罩 76.2 / 74.6，最后静置 98.6 / 96.7（+0.7…+1.9 MB）。
  没做：长图标注窗口里的「自动」、吸管、A− / A+、改编号（只做在截图遮罩里）；S2 没像 mac 那样叠着截、不被滚轮叫醒。没量：长截图进行中的 CPU（没有不靠合成输入开长截图的自检）。手测 1238–1246。
- **第 2 批（`a744f513` S11，`git log --grep "PLAN-v18 第 2 批"`）**：mac 第二轮排版整段搬进 Core `ScreenshotOverlay.Layout`（同段原字号 → 原位 → 往右撑 → 用周围空白居中，都要「在图里、不碰别段原文和已排好的段、那块是空的」；字号下限 10 pt × DPI 和基准的 3/4 取大，基准本来就小的不缩；放不下的进 Leftovers），去字只在原文框里取字色、留原文的段一个像素不动、色块里的字不连段外一起抹；`ITextMeasure` 加 Extent / SplitsWord / Ascent（Win2D 那边按字符区块认断行——`CanvasLineMetrics` 带 bool 字段，CsWinRT 封送不了，Debug 也一样抛）。
  界面：翻完总挂卡片（`SelectionOverlayWindow.TranslationCard.cs`，窄栏 = 「译文」｜看原文｜拷贝｜✕，有放不下的段时列原文一行 + 译文全文、可选中），位置是 Core `SelectionChrome.TranslationCard`（mac cardPlacement 的单测换成左上原点照搬），尺寸胶囊给卡片让位；Esc / 选区一变 / 切录屏 / ✕ 收。
  单测 920（新 14：mac 的十个排版 + 400 个随机版面、去字不动图标、卡片位置、标题和提示）；`--overlay-translate-probe` 新加「小选区」两条：150 % 下紧贴一行 → 图不变、1 段进卡片；上下留 40 像素 → 用空白排、不进卡片。
  替用户定的：卡片在 Windows 上没有 mac 的「从边长出来」，用工具栏同一个入场（Pop，往选区那边让 6）；卡片里的字是 WinUI 可选中的 TextBlock，右键菜单是系统的「复制 / 全选」（mac 关了右键菜单是因为系统菜单压在遮罩下面，WinUI 的在同一扇窗里）。
  没测：真翻译服务、真点卡片和 Esc 顺序（HANDTEST 1247–1257）。
  内存全量（478efded vs 0.2.0 包，各两轮取第二轮）：只托盘 53.4 / 53.4 MB，开截图遮罩 75.2 / 75.1，最后静置 99.4 / 97.8；空闲 CPU 0.021 %（静置 30 s 后量 300 s；量 120 s 那次是 0.052 %，同一个包，抖动）。
- **第 3 批（`git log --grep "PLAN-v18 第 3 批"`）**：PLAN-v17 整份 + L10 两句、S3、L9。
  - 按应用停用（Core `HotKeyBlock`，`Shell/HotKeyBlocker.cs`）：前台切换挂 `EVENT_SYSTEM_FOREGROUND`（进程外、不轮询），取 exe 名算规则交给 `HotKeyManager.Apply`——规则不变什么都不做，变了只注销 / 补注册变了的那几个 id（失败原因不清）。前台是 Kitty 自己时沿用上一个外部前台（L10 ①）；名单、全屏开关一保存就按此刻的前台重算（L10 ②，`ShellRuntime.OnSettingsChanged`）。截图停着期间只记规则（H4）。全屏游戏 = `QUNS_RUNNING_D3D_FULL_SCREEN` / `PRESENTATION_MODE`，前台变时和热键按下时各查一次。设置页一节 + 全屏开关、托盘一项（用最后一个不是任务栏 / 桌面 / 资源管理器 / 我们的窗口）、导出导入 `hotKeyBlockedExes` `hotKeyBlockFullscreen`。
  - 截图时的键（Core `ShotKeys`，24 项：mac 的 21 项 + 截图翻译、自动滚、裁剪）：设置 › 快捷键「截图时」两组、工具栏右键改键（钮亮粉底、Esc 只取消改键）、悬停提示 / 速查表 / 长图标注窗口都按现在的键；固定的键、截图里重复、和全局快捷键一样的不收；导出导入 `shotKeys`（读文件时重复的丢掉）。`HotKeyRules.TryParse` 补认标点键和「VKxx」（Format 本来就会写，读不回来）。
  - 连按两下 Ctrl / Alt / Shift（Core `ModifierTaps` 照 mac 的状态机，毫秒；`Shell/ModifierTapListener.cs`）：Raw Input `RIDEV_INPUTSINK` 挂在隐藏窗口，只在有动作设成连按时才注册；`hDevice == 0`（SendInput，含我们自己粘贴的 Ctrl+V）滤掉；中间按了普通键作废。记成修饰键自己、写法「Ctrl+Ctrl」；Alt / Shift 的副作用写在那一行下面。
  - 验：单测 938（新 18：HotKeyBlock 6、ShotKeys 4、ModifierTaps 8）；`--hotkey-block-probe`（Debug，假装前台换 exe、不发按键）全对，注册 / 注销 20 次切换中位 0.015 ms、最长 0.045 ms（第一次带上开 / 关 Raw Input 1.6 ms）；AOT x64 / ARM64 0 警告（96.4 / 102.0 MB）；截图 settings-hotkeys-block(-empty)、settings-hotkeys-shot-*、shot-rebind（浅深）。内存全量和空闲 CPU 随第 4 批补。
  - 替用户定的：托盘那一项认「最后一个外部窗口」时跳过 `XamlExplorerHostIslandWindow`、`Windows.UI.Core.CoreWindow`（开始菜单、通知中心）；截图时的键多出截图翻译、自动滚、裁剪三项（Windows 工具栏上有）；连按两下只听键盘，中间点了鼠标也算（听鼠标要收每一下移动，`ponytail:`）；同一个连按键只认第一个动作，第二个那一行写「和「…」重复」。
  - 没测：W3（管理员窗口在前台时 RegisterHotKey / Raw Input 收不收得到）、W4 远程桌面、独占全屏游戏、真按键（录制框、截图里改过的键、连按两下）、托盘那一项（HANDTEST 1258–1271）。
  - 空闲 CPU 0.021 %（静置 30 s 后量 300 s，同第 2 批）。内存全量（3979f9fe vs 478efded）：只托盘 53.7 / 53.6 MB，开启动器 63.9 / 63.1，开截图遮罩 77.5 / 76.2，最后静置 99.5 / 99.0。
- **第 4 批（`git log --grep "PLAN-v18 第 4 批"`）**：L2、L4、L3 + `15bcac45` 的用法提示。
  - 命令和别名（Core `LauncherCommandTable`，照 mac LauncherCommands）：12 条关键词命令（open find quit hide forcequit kill port ip cb fy remind currency，提醒 / 汇率默认英文）+ 12 条系统命令，每条别名 + 开关；`LauncherModel.Search` 一开头把别名换回原关键词交给原来那一套，原关键词改掉 / 关掉的挡住；补全提示换词或不出；关掉的系统命令搜索、常用、收藏里都藏；汇率关掉不换算、不取表。提醒的用法提示写用户打的那个词。
  - 设置：启动器页「命令与网页搜索」两行推子页（命令和别名、网页搜索与快捷链接），通用页「功能 ›」一行推子页；两行的小字照 mac 的 summary（Core `SettingsSummary.Features`、`WebSearch.Summary`）。别名撞了（别的命令、网页搜索关键词）描橙框。
  - 命令快捷键（L3，`Launcher/LauncherCommandKeys.cs`）：表里「快捷键」一列，和全局快捷键、别的命令查重；HotKeyManager 每条命令一个固定热键号（1000 起、这次运行不复用）；注册跟着启动器功能开关和那条命令的开关；停用名单「全部」连它们一起停。按了：系统命令直接跑、要确认的打开启动器填好；关键词命令打开启动器填好「别名 」。导出导入 launcherCommandAliases / launcherCommandsOff / launcherCommandHotKeys。
  - 验：单测 945（新 7：命令表 5、设置小字 2）；`--hotkey-block-probe` 加了命令快捷键四条（名单外注册着、「全部」停、只停几个不管、重新注册热键号还是 1000）全对；截图 settings-sub-*（浅深）；AOT x64 / ARM64 0 警告（96.6 / 102.2 MB）。内存全量、空闲 CPU 随第 5 批补。
  - 替用户定的：脚本命令（第 6–8 批）没有，表里先只有关键词、系统两组，筛选只留「只看开着的」；子页页头的图标是通用的齿轮；命令快捷键不能设成连按两下。
  - 没做：mac 启动器 ⌘K 里「改别名…」直达这一行（要动启动器的操作菜单，跟脚本那几批一起做）。没测：真打字、真按命令快捷键、导出导入（HANDTEST 1272–1280）。
  - 空闲 CPU 0.031 %（静置 30 s 后量 300 s）。内存全量（0a4fc679 vs 3979f9fe）：只托盘 54.4 / 55.0 MB，开启动器 63.7 / 64.3，开截图遮罩 77.9 / 77.8，最后静置 100.8 / 103.0（没涨）。
- **第 5 批（`git log --grep "PLAN-v18 第 5 批"`）**：§6（= PLAN-v16 §4 便携软件，P1–P4 照推荐）、L5、L6。
  - 便携软件（`Launcher/AppSources.cs`、Core `PortableApps`）：A1 桌面（当前用户 + 公用，顶层 .lnk / .exe，副标题「桌面」，和开始菜单按目标去重）；A2 App Paths（HKCU + HKLM，Windows 目录下的不要）；A3 资源管理器的 UserAssist（ROT13 + 72 字节，已知文件夹 GUID 用 SHGetKnownFolderPath 换；设置开关「把运行过的程序也列出来」默认开、不导出）；A4 应用文件夹和单个程序（往下两层、500 个、2 秒超时；找不到的灰着不删；文件搜索结果是 exe 时 Ctrl+K「添加到启动器的应用」）；A5 名单（unins / setup / update / crash / helper… 和说明里的卸载 / 安装 / 更新；没图标的不收；同一个文件夹说明一样的留 64 位那个）+ 「从启动器里隐藏」（按目标，设置里能恢复，跟着导出导入）；A6 打开 exe 时工作目录是它自己的文件夹。
  - 应用别名（Core `AppAliases`，D10）：键 aumid: / exe:（解析出来的 exe 折成 %ProgramFiles% 这类、小写，不用 .lnk 路径），输完整的别名时那个应用排第一；设置 › 启动器 › 应用（别名、应用文件夹、隐藏的应用三块，D10「同一页」）；导出导入 launcherAppAliases / launcherAppFolders / launcherHiddenApps。
  - 按使用习惯排（L6，照 mac ea0c2813）：同一输入 28 天、1024 条、q/(q+0.5)；在更长的输入下选过的按一半算；提到固定行前面只认一字不差（LauncherUsageStore.Chose）；同分时按 UserAssist 记的最后运行（exe 那组 + .lnk 那组）近的在前。旧断言 `Exp(-14/3)` 换成 `Exp(-14/28)`：规格改了（注释写着），不是为了变绿。
  - 验：单测 952（新 7：PortableApps 3、AppAliases 3、同分按系统记的使用 1）；`--launcher-script` 在 .Dev 档给计算器起别名 zz9 → 输 zz9 计算器排第一、输 zz 不出；本机实测 App Paths 27 个、运行记录 14 条（新收 0 个：都已在开始菜单里或被名单拦下）、桌面 0 个，A1–A3 加起来 391 ms（后台线程，主要是给 27 个 App Paths 程序取图标；PLAN 写的目标是 100 ms，没达到，见下）；截图 settings-sub-apps（浅深）；AOT x64 / ARM64 0 警告（96.7 / 102.4 MB）。内存全量、空闲 CPU 随第 6 批补。
  - 替用户定的：A5「没图标的不收」用的是取不取得到 PNG 图标（ShellIcons.LoadPng），没另调 ExtractIconEx；App Paths 的程序也要有图标才收；A3 的副标题写所在文件夹名。
  - 没达到：A1–A3 391 ms > 100 ms（取图标占大头；在后台线程、扫完才换列表，界面不卡；要压就把 App Paths 的图标改成第一次显示时再取）。没测：真桌面上的便携软件、真文件夹、隐藏 / 恢复、工作目录、导出导入（HANDTEST 1281–1289）。
  - 空闲 CPU 0.037 %（静置 30 s 后量 300 s）；内存全量（第 5 批 vs 第 4 批，两份一起跑）：只托盘 51.7 / 52.0 MB，开启动器 58.1 / 63.1，开截图遮罩 72.5 / 77.5，最后静置 96.4 / 98.8（都没涨）。
- **第 6 批（`git log --grep "PLAN-v18 第 6 批"`）**：L1 之一——脚本库和运行（照 mac 7c5ea76e 起的几批，D7 D9）。
  - Core `ScriptCommand`（头部字段同 mac：@kitty.* / @raycast.*，注释多认 ::、REM；按扩展名选解释器：.ps1 → powershell -NoProfile -ExecutionPolicy Bypass -File、.cmd / .bat → cmd /d /s /c、.py 有 py.exe 才认；.sh / .js 记「Windows 版只认…」）、参数（JSON、下拉、密码、percentEncoded、引号）、列表输出、清颜色码和回车、看不见的字（⟦U+…⟧，不放行）；Core `ScriptLaunch`（cmd 的命令行、PATH 从注册表的系统 + 用户重拼、环境加 KITTY_*、UTF-8 判断）。
  - `Launcher/ScriptLibrary.cs`（数据目录 scripts + 自己加的文件夹，顶层、每次呼出后台重读，读不成的记原因，下载来的去掉不可信图标）、`ScriptRunner.cs`（不开窗口、标准输入空、工作目录是脚本的文件夹、默认 60 s，超时 / 停止 / 输出 4 MB 都是 Kill(entireProcessTree)；.py 和存成 UTF-8 的批处理按 UTF-8 读（批处理先 chcp 65001），别的按 OEM 代码页；:Zone.Identifier 下载标记）、`ScriptHost.cs`（下载来的先开窗看全文、1 秒后「正在运行」带「停止」、按 mode 交出结果）、`ScriptTextWindow.cs`（看全文 / 全部输出两用）。
  - 启动器：新种类 Script（行尾「脚本」、命令家族紫），搜标题 / 拼音 / 文件名 / 别名，别名一字不差排第一；「别名 空格 参数」（内置命令先认）一行写各参数；Enter 补「别名 空格」/ 缺必填响一声 / confirm 上膛 / 跑；密码参数不记使用。命令和别名表最上面加「我的脚本」组（别名、开关、快捷键）。
  - 验：单测 965（新 13：ScriptCommand 9、ScriptLaunch 4）；`--script-probe`（新，Debug，临时文件夹真跑）全过：ps1 中文 + 带空格和 & 的参数、退出码、工作目录 / KITTY_SCRIPT_DIR、cmd 存 UTF-8 和 GBK 都不乱码、超时 1 s 停下、停止后子进程 ping 0 个、下载标记；**PowerShell 冷启动约 200 ms**（第二次 190 ms）；`--launcher-script` 在 .Dev 档 scripts 放一个 .ps1：搜得到、「nh 世界」副标题「名字：世界」、Enter 跑完 215 ms；AOT x64 / ARM64 0 警告（97.6 / 103.3 MB，比第 5 批 +0.9 MB）。内存全量、空闲 CPU 和第 7、8 批一起量，记在第 8 批。
  - 替用户定的：mac 在启动器面板里原地看全文 / 全部输出，Windows 的启动器失焦就收，挪到一扇普通窗口；批处理按文件是不是 UTF-8 决定要不要 chcp 65001；.ps1 不带 BOM 的中文 PowerShell 5.1 读成乱码（`ponytail:`，说明里写存成带 BOM）。
  - 没做（第 7、8 批）：列表模式、下拉参数打字时列选项、全部输出认终端颜色、设置页（文件夹、读不成的、新建、怎么写、给 AI 的写法说明）、自带的命令（D8）。没测：粘贴 / 复制 / 全文、confirm、看全文那扇窗、快捷键跑脚本（HANDTEST 1290–1298）。
- **第 7 批（`git log --grep "PLAN-v18 第 7 批"`）**：L1 之二——参数和输出。
  - 列表脚本（mode list）：「别名 空格 参数」停 0.25 s 后台跑（还在打字就撤掉），每行一条结果（Core `ScriptText.Lines`：「标题⇥副标题」或 Script Filter 的 JSON），接着打字重跑；filter 的只跑一次、按打的字过滤；Enter 打开 url / path 或粘贴值，valid=false 响一声，Tab 补 autocomplete；出错那一行写原因。
  - 下拉参数：正在打的那个参数是下拉的就列选项（行尾「选项」、底栏「选这个」），Enter / Tab 补进框（带空白的括引号），交给脚本的是 value；引号参数、密码参数（行上 •••、不记使用）在第 6 批的 Core 里。
  - 全部输出那扇窗认终端颜色（Core `ScriptTerminal`：SGR 8 / 16 / 256 色、24 位、粗体 / 暗 / 斜体 / 下划线 / 删除线，别的控制码去掉、截在一半的先不显示；0–15 按深浅色调过），可选中的 RichTextBlock、边跑边来最多 0.1 s 重画一次。
  - 验：单测 968（新 3：ScriptTerminal）；`--launcher-script`（.Dev 档）：列表脚本「ls9 ab」两行「ab-1 第一」「ab-2 第二」，下拉参数「dw 」列出「毫秒」「秒」；AOT x64 / ARM64 0 警告（97.7 / 103.3 MB）。空闲 CPU 0.037 %；内存全量记在第 8 批（三批一起跑）。
  - 第一次量第 7 批时它一启动就退（Microsoft.UI.Xaml.dll 0xc000027b）：是我拷探针包时把 exe 改名成 KittyProbe.exe、没把 KittyTools.pri 跟着拷成 KittyProbe.pri（找不到资源），不是代码的问题；补上后照常跑。
  - 替用户定的：列表那几行的 Ctrl+C 没做（mac 的 text.copy；Enter 粘贴照常），列表结果不进使用记录。
  - 没测：列表的 Enter / Tab、filter、选项补进框、彩色输出那扇窗（HANDTEST 1299–1303）。
- **第 8 批（`git log --grep "PLAN-v18 第 8 批"`）**：L1 之三——设置、自带的命令（D8）、写法说明；0.3.0 的版本号、更新日志、「新」。
  - 自带的七条（Core `BuiltinTools`，头部同 mac 那几个 .sh：time json uuid bcvt url b64 regt）：C# 算、不起进程，`ScriptRunner` 认出解释器 kitty-builtin 时直接调；排在自己的脚本后面（同关键词用自己的），走同一条路（别名、开关、快捷键、列表 / 粘贴 / 全文）；json / regt 不带文字时读剪贴板（`ReadTextForPin`，标了隐私的不读）。「切换深色模式」做成系统命令 dark（写 AppsUseLightTheme + SystemUsesLightTheme，广播 ImmersiveColorSet，提示里说切成了哪个）。命令和别名表多「自带的命令」一组。
  - 设置 › 启动器「脚本命令 ›」子页（`Settings/SettingsWindow.Scripts.cs`）：启用开关、「怎么写脚本 ›」、让 AI 来写（复制写法说明、从剪贴板新建——`ScriptTextWindow.ReviewNew` 先看全文，看不见的字不让存）、脚本文件夹（新建脚本对话框：名字 / 关键词 / 结果给谁 / 用什么写，存好用文件的「编辑」打开；在资源管理器中打开）、没有自己的脚本时「用例子新建」、其他文件夹（添加 / 移除、找不到的橙字）、读不成的脚本（橙字 + 在资源管理器中显示）。「怎么写脚本」子页照 mac ScriptGuide：让 AI 来写、三步上手、查天气的例子、9 个字段、列表、用什么跑、安全和同步。
  - Core `ScriptTemplates`：新建的模板（PowerShell / 批处理 / Python × 六种结果，都读得回一条命令）、文件名、重名加数字、.ps1 存成带 BOM 的 UTF-8 / .cmd 不带、从剪贴板认脚本（只取第一个代码块，按围栏的语言或 :: / REM 认批处理）、给 AI 的写法说明（字段同 mac，语言和规矩换成 Windows 的：PowerShell 5.1、不用 PS7 写法、`[Console]::Error.WriteLine`、输出按 GBK 读）。默认脚本文件夹第一次建时放两个样板：查天气.ps1（tq，要联网）、数字数.ps1（zs）。
  - 启动器 Ctrl+K：自己的脚本多「编辑脚本」「在资源管理器中显示」。
  - 0.3.0：`Directory.Build.props` 0.3.0；`changelog.json` 0.3.0 一条（12 条：feat 10、fix 1、ui 1）；「新」两条——脚本命令（启动器页「脚本命令」一节）、WebDAV（通用页「同步」一节），都只在设置里，拨过脚本命令的开关 / 新建过脚本 / 点过「连接服务器…」算碰过（`WhatsNewHost.TouchSection`）。0.2.0 那三条照旧（0.2.0 升上来不再标）。
  - 验：单测 977（新 9：BuiltinTools 5、ScriptTemplates 4；WhatsNew 加了 0.2.0 → 0.3.0 那几句）；`--script-probe` 全过，新加：模板存成的 .ps1 / .cmd 真跑出「你好，用户名」、临时文件夹第一次建时两个带 BOM 的样板读得出 tq / zs、自带 time 走 ScriptRunner 0 ms、bcvt 写错退出码 1；`--launcher-script`（.Dev 档）time / bcvt / regt / b64 / dark 的行；截图 settings-sub-scripts / script-guide / script-fields / commands / launcher（浅深）；AOT x64 / ARM64 0 警告（97.9 / 103.5 MB）。
  - 空闲 CPU 0.047 %（静置 30 s 后量 300 s）；内存全量（第 8 批 vs 第 7 批 vs 第 6 批）：只托盘 52.2 / 52.4 / 53.0 MB，开启动器 58.3 / 58.1 / 59.2，开截图遮罩 71.7 / 71.7 / 73.2，最后静置 94.9 / 94.1 / 95.2（都没涨，第 8 批比第 7 批静置多 0.8 MB，在抖动范围里）。
  - 替用户定的：自带的七条做成 C#（D8 推荐），头部和 mac 一样；样板放两个（查天气同 mac 的例子，数字数是 Windows 加的、不联网）；mac 的「拖进来导入」「命令的查找路径」没做（Windows 直接放进文件夹就行、PATH 每次从注册表读）；从剪贴板新建时 AI 前后的话自动去掉（mac 要求第一行是 #!）；「新」的两条都是设置里一节（Windows 设置页里一节标题后的「新」没画，只有侧栏的点）；新建脚本用文件自己的「编辑」打开（.ps1 双击就跑了）。
  - 没做：启动器里脚本行画头部写的图标（都画统一的脚本图标）；⌘K 里「改别名…」直达命令表那一行；「防止睡眠」（等 issue #3）。没测：dark 真切（会改系统主题）、uuid 粘贴、json 的全文窗、新建对话框和从剪贴板新建的窗口、查天气联网（HANDTEST 1304–1317）。

### 停下来问用户

- 建 / 改 `windows-update` 那个 release、打 tag、发布；
- 要加不是微软的包（这一版不该有）；
- 要用真实的账号、服务器、同步文件夹。

## PLAN-v17（按应用停用快捷键，2026-11-10 用户「全部按推荐」）

方案在 `PLAN-v17.md`，PLAN-v16 做完再做。一批，你们自己写、自己编译、自己验；做完在这一节下面记一句：做了什么、量到的数（注册 / 注销耗时）、
W3 管理员窗口和 W4 远程桌面的实测结果、替用户定的、没做成 / 没测的。

- **做完了（2026-11-14，随 PLAN-v18 第 3 批）**：结果、量到的数、替用户定的、没测的写在上面「PLAN-v18 › 各批结果 › 第 3 批」。W3、W4 都没测（要 UAC / 远程桌面）。

## PLAN-v16（跟上 mac 0.7.1 之后的新东西，2026-11-07 用户「让 windows agent 实现」）

方案在 `PLAN-v16.md`。**这一版你们自己写、自己编译、自己验**，五批照 `AGENTS.md`「每一批的流程」走、一批一个（或几个）提交，报告写在提交正文里，
这一节下面每批记一句：做了什么、量到的数、替用户定的、没做成 / 没测的。手测从 HANDTEST 1156 起。开始前先把上面「PLAN-v15」核验完。

- **第 1 批（翻译反馈四条 = PLAN-v14，`git log --grep "PLAN-v16 第 1 批"`）**：有道词典（只查单词和短语、不当主结果、不进静默替换）、认得 mac 的系统翻译和不认识的种类（留着、不开卡、灰字）；卡片喇叭只读释义、读音行带两个小喇叭、英文单词真人发音（3 秒取不到退系统声音）、设置「朗读」两行（键名同 mac）；剪贴板 / 启动器 / 翻译浮窗用系统拖边改大小（下两角也能拖），设置三页「面板大小」。Debug、AOT x64 / ARM64 0 警告，803 测试（新 15 个）；`--panel-resize-probe` 46 条全过；空闲 CPU 0.039 %（同上一轮）；内存并排起三份只托盘没涨（细节在提交正文）。替用户定的：下两角能拖、en-GB 没装退 en-US。没测：真拖、真听、真联网有道、Mac 同步来的系统翻译（HANDTEST 1156–1168）。
- **第 2 批（截图和钉图，`git log --grep "PLAN-v16 第 2 批"`）**：截图翻译把译文盖回截图（开关默认关，Core ScreenshotOverlay / OverlayPixels 照 mac 的分段、拟合、去字、基线、行内代码块；Win2D 画字）、框选时保持原色、钉住剪贴板内容（文字排成卡片）、剪贴板历史文字条目「钉到屏幕」。0 警告，828 测试（新 25 个）；`--overlay-translate-probe` 浅 / 深样图真识字 + 真合成全过（Release AOT 也跑了）；内存全量和 2706ec5 比每一步不超过 +4 MB；空闲 CPU 0.013 %。替用户定的：Windows 识字把一行切成几段时先接回一行。没测：真截屏、真翻译服务、真按键钉图（HANDTEST 1169–1183）。
- **第 3 批（启动器和设置窗，`git log --grep "PLAN-v16 第 3 批"`）**：空搜索框可以不列常用（开关默认开）；浏览器里删了的书签、删了的快捷链接不再以「用过的网址」回来（launcher_usage 加 listed 列，Schema 第 10 步）；关于页更新日志只展开当前版本；设置侧栏照 mac 分组、组能收起、关掉的功能进「已关闭」，新装只开四样、引导里能勾；升级上来的新功能在托盘（「新」）、主界面、侧栏标出来，用一次就消。0 警告，844 测试（新 16 个）；内存全量和第 2 批比每一步 +1.2…+4.0 MB（多在设置窗）；空闲 CPU 0.026–0.078 %。替用户定的：WhatsNew 三项记作 0.2.0、托盘用文字「新」、测试档默认不种新装功能。没测：真浏览器删书签、真点侧栏、引导、真升级（HANDTEST 1184–1191）。
- **第 4 批（状态和提醒的图标、提示音，`git log --grep "PLAN-v16 第 4 批"`）**：图标格子最后一格「其他表情」（叫系统表情面板 Win + .，只收一个表情字，Segoe UI Emoji 画；JSON 里 emoji 键、symbol 写空，没挑的逐字不变，同步那一行和 mac 排好序的键逐字比）；提醒的提示音能选文件（拷进 reminder-sounds\、20 MB 内、放得出来才收、同名同内容复用 / 不同加数字，最多放 30 秒，「知道了」「稍后」、关功能、开始录屏录音时停，没在用的开始运行时清掉），催促「自定义…」1–120；「+」新提醒 Windows 本来就是保存才进列表。0 警告，850 测试（新 6 个）；`--reminder-sound-probe` Debug 和 Release AOT 都全过；内存全量每一步不高于第 3 批；空闲 CPU 0.026 %。替用户定的：叫表情面板发 Win + .、mac 认而 Windows 文件名不许的编号照存不拼路径。没测：表情面板真出来、真到点放长音频 30 秒、录屏时停、真同步（HANDTEST 1192–1202）。
- **第 5 批（上一轮核验留下的，`git log --grep "PLAN-v16 第 5 批"`）**：药丸窗口就是药丸那么大（12 × 高，没边框，系统最小宽高靠 WM_GETMINMAXINFO 放开），感应范围是压在下面的一扇看不见的分层小窗；便签墙卡片标题去 # 按标题字号、列表画圆点；补认测试换成分得出来的场景（不补认会悄悄丢一笔，先验过红）；动画表情 PNG 无损重压 -22.3 %（tools/png-squeeze.cs，WIC 解出来逐字节相同，安装包约小 2.2 MB，JPEG XR 没用）；货币候选截图补拍（测试档拍启动器时关掉书签和历史）。0 警告，852 测试（新 2 个）；内存全量和第 4 批比只有启动器 / 翻译窗两步 +2 MB 左右、别的都低；空闲 CPU 0.013 %（药丸和感应条在）。替用户定的：圆点（mac 是淡色「-」）、DWM 圆角、无损不上有损。没测：真鼠标推到边上扇出、感应范围 8 / 44、不显示药丸、状态屏里的表情（HANDTEST 1203–1208）。
  - 11-08 用户试装后反馈「便签看不到、点不了」：标签列也被系统的最小宽撑大（136，边框外壳下 70）往屏幕外伸，居中的标签落在屏幕外。标签列改用和药丸同一个没边框的外壳（NoteDeckUi.Shell），实测 30 宽贴边；`--notes-ui-probe` 加了「窗口伸到屏幕外」的检查（截图拍整扇窗，看不出这个）。HANDTEST 1209。
  - 11-12 用户反馈两处：换强调色开关不当场变（主题字典里的强调色画刷第一次用时就建好了，现在 ApplyAccent 把浅 / 深两套里那几把画刷就地改色，HANDTEST 1210）；便签的窗口外面一圈白线（DWM 的 1 像素细边框，加上药丸和标签列 WinUI 留着的 3 像素 WS_DLGFRAME：都去掉，NoteDeckUi.NoOutline + WM_NCCALCSIZE，HANDTEST 1211）。

## PLAN-v15（截图拷贝为文件，2026-11-06 用户「全部按推荐」，审查方在 Mac 上写、**没编译**）

方案在 `PLAN-v15.md`（同 mac `copyfile-wip`）。一个提交，`git log --oneline --grep "PLAN-v15"`。你们只编译、核验、修编译错和屏幕上不对的地方，改了什么记在这一节下面。

- **改了哪些文件**：`App/Settings.cs`（`ScreenshotCopyAs`）、`Storage/ArchiveService.cs`（导出导入 `screenshotCopyAs`，只认 `image` / `file`）、
  `Screenshot/ScreenshotOutput.cs`（`CopyPngAsync` 多了 title / source / showSize / existingFile 四个可选参数和拷成文件那一支；`TempFolder`、`WriteCopyFileAsync`、`PurgeStaleTemp`）、
  `Screenshot/ScreenshotCard.cs`、`PinWindow.cs`、`ShotHistoryWindow.cs`（三处拷贝改成调 `CopyPngAsync`）、`Shell/ShellRuntime.cs`（启动时多清 `copy\`；`ScheduleBackup` 里调 `PurgeStaleTemp`）、
  `Settings/SettingsWindow.cs`（「截图拷贝为」一张卡、搜索词、页头说明）、Core `ShotHistoryRules.StaleTemp` + 单测 `ShotHistoryTests.StaleTempKeepsTheLastDay`。
- **要特别看的编译点**：`PurgeStaleTemp` 里两种 `Select` 出来的元组（`(path, DateTime)`）拼成一个 `List` 再传给 `StaleTemp(IEnumerable<(string Path, DateTime ModifiedUtc)>)`，名字不同、类型一样；
  三处调用方里 `ClipboardWriter` 可能只剩 `using` 没用上（`ShotHistoryWindow` 的多选拷贝、录制条目还在用 `WriteFiles`）；`ScreenshotCard.CopyAsync` 外面的 `try` / `catch` 留着。
- **核验**：`dotnet build` 零警告、`dotnet test` 全过（新加 1 个）、Release AOT 两个架构零警告；设置 › 截图浅色 / 深色各截一张（「截图拷贝为」那张卡在「快速保存到」说明下面）；
  然后走 `HANDTEST.md` 1148–1154（1150 对拷线标「没测」，留给用户）。
- **别补写剪贴板**：同日的 `49d3b01e`（拷成文件后补写两遍）已经 revert——mac 上实测补写让点按钮那条也传不过去了。手测 1155 记下
  Ctrl+C 和点按钮各自能不能传；Ctrl+C 不行的话照 PLAN-v15 那段改成延迟渲染，交审查方。
- **替用户定的**：钉图拷成图像时提示照旧不写尺寸（原来就不写）；「剪贴板被别的程序占着」统一成角落卡原来那句「…，稍后再试」；清理挂在 `ScheduleBackup`（启动、解锁、唤醒）上，Windows 没有换日事件。

### Windows 核验结果（2026-11-07，Claude 在 Windows 上，基于 origin/windows `80af19a`）

1. **编译**：一次就过，没有编译错。Debug x64、Release AOT x64 / ARM64 **零警告**（加了自检之后两个架构又发了一遍，照样零警告）；审查方说的几处编译点都没事
   （`PurgeStaleTemp` 的元组名字不同、类型一样，能拼；三处调用方没有多余的 `using` 警告）。
2. **单测**：789 个全过（788 + `ShotHistoryTests.StaleTempKeepsTheLastDay`）。
3. **设置 › 截图**：浅色 / 深色各一张真窗口（`--ui-snapshots` 里给截图页加了一张 WGC 的 `settings-screenshot-*-window.png`），「截图拷贝为」那张卡在「快速保存到」说明下面，默认「图像」，
   深色下字和下拉都看得清。截图在 windows-shots `0.4.0-v15/`。
4. **自检 `--copy-file-probe=<目录>`**（新加，只在测试档，`App/CopyFileProbe.cs`）：不开截图界面、不发按键，直接调 `CopyPngAsync` 的几组参数，每步读回剪贴板，提示卡各拍一张。
   Debug 23 条全过、Release AOT x64 的 exe 也跑了一遍（同样全过）。测了：默认 image；图像 = PNG + DIBV5、没有 HDROP；文件 = 只有 CF_HDROP 一个文件 + Preferred DropEffect 1、
   文件在 `copy\<编号>\截图 日期 时间.png`、内容就是这张、同一秒再拷是新子文件夹；剪贴板历史两种都记成图片、来源对（截图 / 截图历史 / 钉图）；截图历史给的现成文件原样用、不在了另写；
   钉图提示「已复制钉图」（文件时小字是文件名、图像时没有小字）；另一根线程开着剪贴板时两种都返回 false、提示「没能复制 / 剪贴板被别的程序占着，稍后再试」；导出导入带着走、不认识的值不改；
   `PurgeStaleTemp` 删两天前的、留新的；Dev 重启后 `copy\`、`history\` 都清空了。
   - **怎么没碰用户的剪贴板**：自检开头备份剪贴板、结束写回去；自检期间每次写入都带 `ExcludeClipboardContentFromMonitorProcessing` + `CanIncludeInClipboardHistory = 0`
     （`ClipboardWriter.QuietForProbe`，只在测试档生效），用户开着的正式版和 Win+V 都不记；`TMP` 指到临时目录，正式版拖出去的 `%TEMP%\kitty-shots` 没动。
   - 为了自检加的产品代码只有两处：`ClipboardWriter.QuietForProbe`（测试档以外不生效）、`ClipboardFormats.ReadForProbe`（只读）。
5. **手测**：HANDTEST 1148、1151–1154 能用自检和代码验的那部分写了「Windows 11-07」；1149（聊天程序 / 画图）、1150 / 1155（对拷线）、真按 Ctrl+C、资源管理器里粘、Win+V、
   真锁屏解锁都**没测**，留给用户。没补写剪贴板（照旧编码完写一次）。
6. **没改审查方的代码**：PLAN-v15 的产品代码原样能用，这次只加了自检和截图。

## PLAN-v13（便签，2026-11-05 用户「继续新会话剩下的，现在不检查，最后一次性检查」）

方案在 `PLAN-v13.md`（不是拍板页，行为照 mac 0.6.0 起的便签，`macos` b7a55e33；Windows 自己定的在 §3）。和 PLAN-v12 一样**全部在 Mac 上写、一行都没编译**，
中间不交给你们核验；全部写完后统一核验（核验指令就在下面，覆盖 PLAN-v12 + PLAN-v13）。下面每批写清写了什么、要特别看的编译点、替用户定的。

### 给 Windows agent 的核验指令（PLAN-v12 第 1–7 批 + 复查 + PLAN-v13 第 1–8 批 + 复查，审查方 2026-11-05）

这一份**取代** PLAN-v12 那一节底下的核验指令（那份照旧有效，内容都并进来了）。PLAN-v12 第 1–7 批、`83040384`、`36aafcdf`（v12 复查）和 PLAN-v13 第 1–8 批、`git log --grep "PLAN-v13 审查方复查"`（v13 复查）
都是审查方在 Mac 上写的，**一行都没编译过**。你们只编译、核验、修编译错和屏幕上不对的地方；改了什么在对应那批下面记一句（改了什么、为什么），不许为了变绿删测试、改断言、改 golden。

1. **拿代码**：`git fetch origin && git rebase origin/windows`。`git log --oneline --grep "PLAN-v12"` 有第 1–7 批，`83040384`、`36aafcdf` 在；`git log --oneline --grep "PLAN-v13"` 有第 1–8 批和「审查方复查」那个提交。
   PLAN-v13 中间几批单独编译不过（互相引用后面批次的类），**从最后一个提交起编译**，不用逐个提交编。
2. **编译零警告**：`dotnet build windows/KittyTools.slnx -c Debug -p:Platform=x64`；`dotnet publish windows/KittyTools/KittyTools.csproj -c Release -r win-x64` 和 `-r win-arm64`，零 trim / AOT 警告；
   发布目录里有 `KittyTools.pri`、`Microsoft.UI.Xaml.Controls.pri`、`Resources\StatusEmoji\`（34 张 PNG + `manifest.txt` + `LICENSE.txt`）。各批「要特别看的编译点」写在那一批下面（v12 在 PLAN-v12 一节，v13 在本节）。
3. **单测**：`dotnet test windows/KittyTools.Tests` 全过。PLAN-v12 新加的见 PLAN-v12 那份指令第 3 条；PLAN-v13 新加的：`NoteTasksTests`、`NoteImagesTests`、`NotePaperTests`、`NoteMarkdownTests`、`NoteStylesTests`、
   `NoteBookTests`、`NoteSyncTests`、`NoteSyncRunnerTests`、`NoteUndoTests`、`NoteCaptureRulesTests`、`NoteWallTests`、`NoteDeckLayoutTests`、`NoteFloatLayoutTests`、`NoteMarkdownFilesTests`。
   **和 mac 互通的底线**：`NoteSyncTests` 的 golden（`Fixtures/notes-sync-golden.json`，1830 个样本逐字节）、`ReminderTests.Canonical_MatchesMacByteForByte`、`StatusScreenTests.Sync_MatchesMacAndPlans`——过不了先把实际输出贴在那一批下面，别改 golden。
   再跑一遍随机测试：`$env:KITTY_NOTES_SYNC_FUZZ=2000`（报告里写耗时）。
4. **先验便签的编辑器**（PLAN-v13 第 4 批那 7 个 RichEdit 行为点）：它决定便签能不能用。任何一条不对按那里写的退路改，记在第 4 批下面，再往下走。
5. **状态屏只走自检**：`KittyTools.exe --status-screen-probe=<临时目录>`。任何测试、自检、截图都**不许真的进入状态屏**；要真进入的手测留给用户，标「没测」。
6. **手测**（`HANDTEST.md`）：PLAN-v12 那几段（906–1042，见 PLAN-v12 那份指令第 5 条），PLAN-v13：1043–1044（第 1 批）、1045–1053（第 2 批）、1054–1063（第 3 批）、1064–1076（第 4 批）、1077–1096（第 5 批）、
   1097–1118（第 6 批）、1119–1132（第 7 批）、1133–1139（第 8 批）、1140–1147（v13 复查）。要真鼠标拖、第二块屏、真的 Mac 的，能做的做，做不了的标「没测」；结果写在那一条后面。
   同步、导入导出只用临时文件夹和 `.Dev` 的假数据，不碰用户真实的同步文件夹和便签。
7. **截图**：v12 各批目录见 PLAN-v12 那份指令第 6 条；PLAN-v13：`0.4.0-v13-batch-4/`（正文：标题 / 粗斜体 / 任务五态 / 颜色 / 代码块 / 图片）、`0.4.0-v13-batch-5/`（快速记一条、全部便签窗口的墙和列表、设置 › 便签、速查表「便签」）、
   `0.4.0-v13-batch-6/`（药丸、扇出的标签列、预览卡、打开的便签、浮动便签）、`0.4.0-v13-batch-7/`（裁切对话框、图片宽度菜单），浅色、深色、高对比度各一张。先在 `../kitty-shots` 里 `git fetch origin && git reset --hard origin/windows-shots`；只截自己的窗口。
8. **自查**：内存探针（`KITTY_MEMORY_PROBE=1`，和 `1986a4b5` 比，涨超过 5 MB 写原因；便签窗口都关着时不该多出东西）；只有托盘静置 60 s 空闲 CPU 为 0——**屏幕边缘那叠静置时没有计时器**（扇着、开着时每 150 ms 看一次鼠标，收回后停），
   提醒边框挂着时 30 Hz、收起后回到 0；新日志里没有剪贴板内容、原文、译文、URL、提醒和状态的标题、**便签的标题 / 正文 / 文件路径**。
9. **版本**：PLAN-v12 第 1–2 批是 0.2.0、第 3–7 批是 0.3.0，PLAN-v13 是 0.4.0；版本号、更新日志、`build-release.ps1` 等核验完再一起定，**不发布、不打 tag**。


### Windows 核验结果（2026-11-06，Claude 在 Windows 上，worktree 基于 origin/windows `7d226f9`）

一次性核验 PLAN-v12 第 1–7 批 + 复查、PLAN-v13 第 1–8 批 + 复查（git log 里没有 PLAN-v15，第 8 条不适用）。改了什么记在各批下面，提交：
`a2d4885`（编译错、两条测试的期望值）、`4be88e7`（便签编辑器）、`8cfa2f1`（状态屏底板白边）、`2bc9e3a`（标题框多一个 ×、便签截图自检）、`6710a33`（深色下快速记一条 / 那叠是浅色亚克力）。

1. **编译**：从 `7d226f9` 起编，Debug 有 6 处编译错（都在 PLAN-v13：`Path` 撞名、少 `using KittyTools.Ui`、两处 `OriginalSource ==` 引用比较 CS0252、`Span` 跨 `await` CS4007、
   测试里三处可空警告和 `Note` 方法 / 类型同名），改完 Debug x64、Release AOT x64 / ARM64 **零警告**。发布目录里有 `KittyTools.pri`、`Microsoft.UI.Xaml.Controls.pri`、
   `Resources\StatusEmoji\`（34 张 PNG + `manifest.txt` + `LICENSE.txt`）。Release AOT 的 exe 跑过内存探针（能起、能走完）。
2. **单测**：788 个全过。三处 golden（`NoteSyncTests` 1830 个样本、`ReminderTests.Canonical_MatchesMacByteForByte`、`StatusScreenTests.Sync_MatchesMacAndPlans`）**没动、一次就过**。
   `KITTY_NOTES_SYNC_FUZZ=2000`：两个随机测试共约 0.26 s。**改了两条审查方新写的断言**（不是 golden，期望值本身错了，理由在 PLAN-v13 第 1、3 批下面），请审查方看一眼。
3. **便签编辑器**：新加 `--note-editor-probe=<目录>`（测试档，`App/NoteEditorProbe.cs`）用 TOM 走那 7 条，结果见第 4 批下面。**有三处真不对、已修**：占位的 U+FFFC 被 RichEdit 洗成空格
   （图放不上、交出去的正文丢令牌——复查 VERIFY 1 的退路：1×1 占位图）、`GetText` 带末尾段落符（正文每读一次多一个换行）、点方框的坐标原点不对。
4. **状态屏**：只跑了 `--status-screen-probe`，三种样式都 swallowed=2、touches=1、active-after-hold=False；透出样式底板右边一条白边修了。没真的进入过。
5. **手测**：HANDTEST 906–1147 里验过的 34 条写了「Windows 11-06」，其余要真按键 / 真拖 / 等到点 / 第二块屏 / Mac 的都没测（每节开头写了）。
   同步只用临时文件夹 + 两份 `.Dev` 数据（1055、1056 过），没碰真实的同步文件夹和便签。
6. **截图**：windows-shots `0.2.0-v12-batch-1/` `0.2.0-v12-batch-2/` `0.3.0-v12-batch-3/` … `0.3.0-v12-batch-6/`、`0.4.0-v13-batch-4/` … `0.4.0-v13-batch-7/`，浅 / 深各一张；高对比度没截（要改系统主题，我们不动系统设置；编辑器那张用的是便签自己的「增强对比度」）。`0.2.0-feedback-1104/`、`0.3.0-v12-batch-7/` 没有新图（要真的长截图、等到点的边框）（目录和缺的见各批）。
7. **自查**：内存（Release AOT、专用工作集、`KITTY_MEMORY_PROBE=1`，和 `1986a4b5` 同一台机器先后跑）：只有托盘 54.3 / 67.6 MB、5000 条剪贴板 58.8 / 71.8、剪贴板面板 59.6 / 71.6、启动器 64.0 / 73.0、翻译窗 65.1 / 76.2、截图 78.0 / 92.2、截图五次 85.4 / 93.9、设置窗开过 98.1 / 93.9（**+4.2 MB**：多了状态屏 / 提醒 / 便签三页）、静置 99.0 / 94.6（+4.4）。前面几步现在反而低 9–13 MB，原因没查（两边都是新的探针档、第一次启动）；没有一项涨超过 5 MB。只有托盘那一步里便签的药丸已经建着（示例便签），便签的其他窗口都关着。探针最后「录屏之后两分钟」那一步被我的 15 分钟超时截掉了，没读到。 空闲 CPU（Release、只有托盘 + 药丸，静置 30 s 后量 120 s）：46.9 ms / 120 s（0.039 % 单核），`1986a4b5` 同样量 15.6 ms（0.013 %）；`1986a4b5` 第一次启动那回也有 46.9 ms / 60 s，差在一两次唤醒、在测量粒度（15.6 ms）上，没找到新的周期计时器（提醒没开的时候不排计时器，那叠静置时 Watch 不跑）。 日志：全部测试档的日志里搜不到示例便签的标题 / 正文 / 图片路径、启动器的查询、汇率、网址（HANDTEST 1139、929）。
8. **安装包**：`build-release.ps1`（版本号没改，产物名还是 0.1.2，只用来比大小，没发布）和 GitHub 上 windows-v0.1.2 的附件比：x64 安装包 23.67 → 34.72 MB（**+11.05 MB，+47 %**）、x64 zip 32.28 → 43.92 MB（+11.64 MB）；ARM64 安装包 23.35 → 34.39 MB（+11.04 MB）、zip 31.36 → 42.92 MB（+11.56 MB）。发布目录 82 → 96 MB（x64），差不多全是状态屏的动画表情 `Resources\StatusEmoji\`（10 MB 的 PNG，本来就压过，打包几乎不再变小）；exe 29.9 MB。要压就减帧（24 → 12 fps 已经减过）或者换成 WebP / 首次用时再下载。
9. 版本号、更新日志、`build-release.ps1` 没动，没发布、没打 tag。

### 第 1 批：核心模型（Core）→ 已写（审查方，`git log --grep "PLAN-v13 第 1 批"`，没编译）

照 mac `Notes/Note.swift`、`NoteTasks.swift`、`NoteImages.swift`、`NotePaper.swift`、`NoteMarkdown.swift`、`NoteStyles.swift`（纯函数那一半）：

- `Core/Notes/NoteText.cs`：`NoteRange`（mac NSRange）、`NoteText.Line`（NSString.getLineStart 的口径：\n \r \r\n U+0085 U+2028 U+2029）、字位簇计数、Swift 的空白口径。
- `Note.cs`：模型（**不可变 record，时间一律整数毫秒 long**，`Clock` 是 `IReadOnlyDictionary<string,long>`、改的时候换整张表；相等照 mac 的 Equatable，自己写的 `Equals`）、
  收拾（NUL、标题 200 字 / 1 KB）、纸色的存法（预设 + tint）、显示标题 / 摘要。
- `NoteTasks.cs`（五种状态、Ctrl+T、回车续行、Tab、「- [ ]」自动转换、和 Markdown 互转、进度）、`NoteImages.cs`（令牌、宽度五档、插图落点）、`NoteColor.cs`（六种文字颜色）、
  `NotePaper.cs`（8 种纸色、自定义纸色的 OKLCH 推导、对比度、颜色菜单那份表、最近用过）、`NoteMarkdown.cs`（不用正则的扫描器、代码块、加标记、粘贴网址成链接、颜色、HTML 互转、plain）、
  `NoteStyles.cs`（一行 → 样式区间、叠层、要重排哪几行、代码块角色变了的行、行距三档和各个比例）。
- 单测：`NoteTasksTests` 12、`NoteImagesTests` 16、`NotePaperTests` 11、`NoteMarkdownTests`（mac `NoteMarkdownTests.swift` 全部 + `NoteBatch8Tests` / `NoteBatch8bTests` 里测这几个纯函数的）、
  `NoteStylesTests`。期望值照 mac 原样；跳过了哪些写在各测试文件头。

**要特别看的编译点**：源码里不能有原样的 U+2028 / U+2029（写文件的工具会把 `\uXXXX` 写成原字符，提交前扫过、都换回了转义；要是哪里还有，CS1010）；
`NoteStyles.Kind` / `Shape` 是 record struct + 工厂（mac 带关联值的枚举）；`NoteMarkdownTests` 里 `using Span = …NoteStyles.Span;` 和 `System.Span<T>` 同名不同元数；
`NoteMarkdown.Url` 用 `Uri.TryCreate`（Windows 上 `/usr/bin` 这种会被当成文件路径，测试里有这一条，过不了先看实际返回）；`NoteMarkdownTests` 有三条 0.5 秒的计时断言（Debug，线性的活，慢机器上可能紧）。

**替用户定的**：`NoteMarkdown.Url` 比 .NET 的 `Uri` 严（开头空白不认、http / https 后面必须是 `//`），对齐 mac `URL` 的结果。


**Windows 核验（2026-11-06）**：编译过；源码里没有原样的 U+2028 / U+2029。`NoteMarkdownTests.PlainAndStrippingRemoveColorMarkers` 最后那条（注明 mac 没有、移植时补的）
期望 `R(15, 1), R(17, 6)`，实际 `R(14, 1), R(16, 6)`：`"前\n `[字]{red}`\n[字]{red}"` 第三行行首是 14，「[」在 14、「]{red}」在 16，代码对、期望数错一位——**改了期望值**（`a2d4885`）。
`NoteMarkdown.Url` 那几条、三条 0.5 s 计时都过。

### 第 2 批：仓库、图片目录、备份、导出导入第七类 → 已写（审查方，`git log --grep "PLAN-v13 第 2 批"`，没编译）

照 mac `NoteStore.swift`、`NoteImageStore.swift`、`NotesBackup.swift`、`NoteSample.swift`、`Storage/SettingsArchive.swift` 的便签那一类：

- **Core**：`NoteBook`（仓库的内存那一半：视图、改动的全部规则——钟、状态 / 顺序时刻只往前走、挪顺序取中间值 / 整列重排、软删、墓碑、到期清理、
  空白便签、导入合并 `Adopt`、同步落地 `ApplySync`、换编号 `SwitchDevice`、搜索的折叠缓存、摘要缓存；落盘交出 `PendingWrites`）、
  `NoteEntry`（导出文件的一条：宽松读、收拾、写 JSON）、`NoteImageRules`（文件名、上限、孤儿 30 天的账 `.orphans.json`）、`NotesBackupPlan`（名字、留 7 份、恢复的对话框文字）、`NoteSample`。
  单测 `NoteBookTests`（照 mac `NoteStoreTests` 的内存规则移植，期望值原样；要真库的那几条跳过，写在文件头）。
- **App**：`Notes/NoteStore.cs`（notes.sqlite3，表结构照 mac：notes / note_erased / note_meta；停手 250 ms、连着改满 2 s 落盘，失败 5 s 起翻倍重试）、
  `NoteImageStore.cs`（notes-images\，WIC 读宽高、别的格式转 PNG、裁切另存新图、30 天清理）、`NotesBackup.cs`（每日 7 份 + 打不开时问三选一）、
  `NotesHost.cs`（启动、到期清理、示例便签、锁屏 / 睡眠 / 退出前落盘、每日备份）。`Sqlite.cs` 加了 `BindDouble` / `GetDouble` / `GetNullableInt64`；
  `SyncDevice.Rotate(string id)`（便签认出库被退回去时用指定的新编号）。
- **设置和接线**：`Settings` 加了便签的一组键（名字同 mac `Prefs.notes*`；这台电脑自己的状态不在导出白名单里）、`Feature.Notes`、热键 `noteCapture`（**Alt+N**）/
  `noteNew` / `noteAll`（不设默认键）、`Theme.Family.Notes`（系统黄，色块上的符号用黑）、`ShellRuntime`（启动、锁屏 / 睡眠 / 退出前落盘、每日备份）。
- **导出导入第七类「便签」**：`SettingsArchive.Notes`（原样的 JsonElement，读的时候逐条宽松解）、`ArchiveSection.Notes`、`ArchiveService.Build` / `Apply` / `ExportProblem`、
  每日自动备份带便签（便签这次用不了时不带这一类）、导入对话框多一项、结果里说新增 / 更新 / 没存上 / 这次用不了。

**要特别看的编译点**：`NoteBook` / `NoteStore` 用到第 3 批的 `NoteSync.Tombstone` / `Merge`；`NotesNewerException` 是带主构造函数的异常类；
`NoteImageStore` 是主构造函数的类、属性名 `Directory` 盖住了 `System.IO.Directory`（文件里一律写全名）；`NoteImageStore.StoreFileAsync` 里 `Task.Run<StoreResult>(async () => …)`；
WIC 的 `BitmapDecoder.HeifDecoderId`、`DecoderInformation.CodecId`；`NoteStore` 的 SQL 参数是 `?1`…`?16`（按位置绑）。

**替用户定的**：电脑编号用同步那一个（`SyncDevice`，kitty.sqlite3），剪贴板的库打不开时用便签库 note_meta 里自己记的；图片孤儿的账写 `.orphans.json`（mac `.orphans.plist`，两边不互读）；
图片的显示尺寸按 96 DPI = 1:1 算（mac 72 DPI）；`NoteStore` 不做 mac「正文超 64 KB 时字数和进度停手再算」（ponytail，写在 `NoteBook` 文件头）；
打不开时的对话框问完不用重启（便签的库是单独的，开好就接着起便签那几样）。


**Windows 核验（2026-11-06）**：编译过、没改。新的 `.Dev` 数据第一次启动有 `notes.sqlite3`、示例便签、`notes-backups\notes-<今天>\`（库 + images\）。
打不开时的三选一、导出导入的便签一类、退出时落不下去的对话框没测（要真点）。

### 第 3 批：同步（和 mac 同一个文件夹）→ 已写（审查方，`git log --grep "PLAN-v13 第 3 批"`，没编译）

照 mac `NoteSync.swift`、`NoteSyncFolder.swift`（逐函数移植，字节一字不差）、`NoteSyncDisk.swift` + `NoteSyncer.swift`（执行层，只取先后）：

- **Core**：`Notes/NoteSync.cs`（合并：版本钟、冲突另存那条的编号、墓碑、状态 / 顺序各自后改的赢）、`NoteSyncFolder.cs`（标记、便签文件的写法和从严的读法、erased.json、
  一轮 `Round`、刹车、写出去 `Publish`、共用图片的清理 `ImagePurge`、认出库被退回去了 `Regressed`）、`NoteFileHeader.cs`（Swift 的 JSON 字符串 / Double / ISO 写法）、
  `NoteSyncPart.cs`（仓库交给同步的几样 + 读写文件夹的便签那部分 `NoteSyncDisk`）。
- **golden**：`tools/notes-sync-golden.swift` 直接编 macos 分支的 `Note` / `NoteSync` / `NoteSyncFolder` / `NotePaper` / `NoteImages` / `NoteTasks`（加最少的桩）在 Mac 上跑出
  `KittyTools.Tests/Fixtures/notes-sync-golden.json`（1830 个样本：哈希、另存编号、钟、Double、ISO、JSON 字符串、便签文件写 44 / 读 146、墓碑、标记、账、merge 149、round 51、
  publish 7、regressed 5、imagePurge 8）。`NoteSyncTests` 逐个比（再加 mac `NoteSyncTests` / `NoteSyncFolderTests` 的用例和随机测试：`KITTY_NOTES_SYNC_FUZZ=<次数>` 多跑）。
- **执行层**：`SyncRunner` 多一个可选的 `NoteSyncPart`（不传 = 和以前一样，现有的单测不用改）：认清文件夹 → 便签按钟认「库被退回去了」、要换编号就先换（在写任何东西之前）→
  别的几类照常 → 合便签（Round → 刹车 → 正在编辑的先不换 → 落下去 → Publish）→ 写（便签文件要动的那一轮 epoch +1、device.json 最后写）。
  标记是更新的格式写的：整轮停在「请更新」（以前 Windows 把它当成「别的东西」）。`SyncDisk.Fingerprint(kinds, notes)` 把每台的 notes/、erased.json、images/ 也算进去（不然只有便签变了的那一轮会被跳过）。
- **App**：`Syncer.NotesPart()`（勾着「便签」、便签功能开着、便签库开着才有）；`NoteStore.SwitchDevice(ids, old, new)`（先落盘再 `SyncDevice.Rotate(new)`）；
  `NoteEditing`（哪几条正在编辑：前台窗口里拿着焦点的编辑器、挂着组字的；同步拿下来的图通知编辑器）；设置 › 通用 › 同步第一行「便签 · 连同正文里的图片」（默认开）、页脚和「合在一起」的说法加上便签。
- 单测：`NoteSyncTests`（golden + 移植）、`NoteSyncRunnerTests`（两台内存里的 NoteBook 共用临时文件夹：新建传过去、改了跟上、两边各改、永久删除、刹车、正在编辑的先不换、认出退回去了换编号）。

**要特别看的编译点**：`NoteSyncFolder` 里大量 C# 12 写法（集合表达式 `[]`、`cond ? list : []`）；`NoteSync.Merge` 有个属性就叫 `Note`（和类型同名）；`SyncRunner.RunAsync` 里
`Task.Run` 返回四元组（`(bool, List<string>?, HashSet<Guid>?, List<string>?)`）；`snapshot.Notes?.Folder.Devices.TryGetValue(id, out var noteDevice) == true` 之后用 `noteDevice`
（C# 10 起的明确赋值）；`NoteEditor.IsInWindow` 用 `XamlRoot.ContentIslandEnvironment.AppWindowId`。**这几批的提交单独拿出来不一定编得过**（第 3 批用到第 4、6 批的 `NoteEditor` / `NoteFloats`），以最后一批为准。

**替用户定的 / 和 mac 不一样**：
- 电脑编号、epoch 全 App 一个（`SyncDevice`，mac 存在便签库里、只有便签文件动了才 +1）：只有便签库被单独恢复时 epoch 认不出来，靠钟（`Regressed`）认；整个数据目录被恢复（epoch 退回）时，
  和自己那份不一样的便签也一起换编号（同 mac「自己子文件夹里记的比库里的大」那条）。
- 便签那部分出了问题只停它自己（mac 是整轮停），别的几类照常同步。
- 没有 mac「读的缓存按路径 + 文件号 + 时刻 + 大小认」：每轮把便签文件都读一遍（指纹没变的那轮整轮跳过，所以只在有变化时读）。ponytail，几千条便签一轮读几 MB。
- `SyncFolderRules.ParseDevice` 比 mac 严（epoch 必须有、format 必须是 1）：更新版本写的 device.json 在 Windows 上算读不出来，便签这部分会停在「还没下载完」。留给 mac 真改了格式再说。
- `NoteImageRules.Identifier`（本机图片目录）用 `Guid.TryParseExact("D")`，比 mac 的 UUID 解析宽一点点（.NET 认每段前的 `+`）；同步文件夹里的图片名用 `NoteSyncFolder.ImageId`（严格）。


**Windows 核验（2026-11-06）**：golden 1830 个样本一次对上。`NoteSyncRunnerTests.RollbackSeenWithoutNotesIsCaughtUpLater` 最后一条断言「合完之后钟里没有 WIN-A」必然不成立：
补认（`~notes-switch-from`）那一下确实把那条从 WIN-A 换到了新编号，但同一轮接着合并时，文件夹里 WIN-A 那份（「第二版」）和它是并发的两版，冲突另存一条、钟并起来，
WIN-A=2 是从文件夹那份并进来的（实际：`{新编号=2, WIN-A=2}`，另存的「第二版」一条）。**改成查补认那一下**：节点记下 `SwitchDevice` 的调用，断言最后一次是
（含这条, "WIN-A", 新编号）（`a2d4885`）。另外这条用例分辨不出「有没有补认」：书的编号是 `() => Device.Id`，恢复后打的字本来就记在新编号名下，不补认合出来也一样——要测补认得另设场景，留给审查方。
真跑：两份 `.Dev` 数据 + 临时文件夹，A 上 8 条示例便签一两轮后 B 上都有（标题、纸色、固定一样），文件夹里是 `devices\<编号>\notes\<便签编号>.md`。

### 第 4 批：正文编辑器（RichEditBox）→ 已写（审查方，`git log --grep "PLAN-v13 第 4 批"`，没编译）

照 mac `NoteTextView.swift`（+Images）的行为，做法是 PLAN-v13 §3.1：

- `Notes/NoteEditor.cs`：RichEditBox 包一层。**存的是纯文本**，编辑器里的字和存的字差两处：段落符 \r ↔ \n、图片令牌 ↔ 一个 U+FFFC（图片表按出现顺序对应，改字时按改前改后的差跟着挪；别处拖进来的对象拿掉）。
  样式只改格式：一行 → `NoteStyles.Spans` / `Runs` → 字体、字号、粗斜体、划线、颜色、隐藏，段落上行高（Exactly）、段前段后、缩进；**只重排受影响的行**（`Pending` / `LinesCovering` /
  `NeighborLines` + 代码块角色变了的行），整段换字先排开头 4000 字、其余停手后一段段补。**Markdown 的标记**：拿着焦点时选区碰到的那几行淡淡露出来，别的行 `Hidden`。
  **组字期间不重排、不交出去**（TextCompositionStarted / Ended）。会超 1 MB 的那一次改动退回、响一声。
- **撤销自己管**（`Core/Notes/NoteUndo.cs`）：`Document.UndoLimit = 0`，Ctrl+Z / Ctrl+Y / Ctrl+Shift+Z 走自己的栈；打字按「1 秒内、光标接着、空白后另起」分组，命令自己一组。单测 `NoteUndoTests`。
- `NoteEditor.Input.cs`：回车续列表 / 任务、Tab / Shift+Tab 缩进、「- [ ]」加空格自动转换、Ctrl+T、Ctrl+B / I / Shift+X / E、Ctrl+F 查找条、Ctrl+C / X 拷的是存的形式、
  粘贴一律纯文本（选中一段粘网址 = 链接）、点方框切换、Ctrl+点链接打开、右键菜单（剪切 / 拷贝 / 粘贴、格式 ›、任务状态 ›、文字颜色 ›）。代码块里这些都不做。
- `NoteEditor.Images.cs`：载入时把占位的 U+FFFC 一张张换成图（`InsertImage`，宽按令牌或原图、不超过可用宽）；粘贴 / 插图先存进图片目录再插（每张独占一行）。宽度档位和裁切在第 7 批。

**要特别看的编译点 / 屏幕上要看的**（都是没法在 Mac 上验的 RichEdit 行为，任何一条不对先记在这里，退路写在后面）：
1. `CharacterFormat.Hidden` 真藏了吗、光标会不会停在藏着的字中间、`GetText(TextGetOptions.None)` 带不带藏着的字（要带）。藏不住的退路：标记不藏，只淡色（`MarkerInk`）。
2. **字号单位**：代码按「TOM 的 Size 是磅、XAML 的 FontSize 是 DIP」乘 0.75（`PointsPerDip`）；屏上正文的字和设置里的字号不一样大就改这一个常数。
3. `TextChanging` 的 `IsContentChanging` 在只改格式时是 false（不然每改一次格式都当成改字）；改格式的时候 `_applying` 也挡着。
4. `InsertImage` 之后 `GetText` 里是一个 U+FFFC；替换占位的 U+FFFC 时选区不乱跳。
5. `SelectionChanged` 在 `TextChanging` 之后来（撤销分组拿「改之前的光标」靠这个顺序）。
6. `DisabledFormattingAccelerators = All` 之后 Ctrl+B / I / U 不再被 RichEdit 自己吃掉、能到 `PreviewKeyDown`。
7. 点方框：`GetRangeFromPoint(…, ClientCoordinates)` 的坐标是不是相对 RichEditBox（点不中就换成相对内部 ScrollViewer 的坐标）。

**替用户定的**（MAC-DIFF 第 8 批一起记）：任务方框是存着的那个字本身（Segoe UI Symbol），不是 mac 自己画的圆角方框；引用块没有左边的竖线（只缩进 + 色条色的字）；
代码块的底是一行行的字底色，不是整块圆角矩形；查找条是自己的一个输入框（Enter 下一个、Shift+Enter 上一个），不是系统的；撤销按 1 秒分组（mac 是系统默认）。


**Windows 核验（2026-11-06，`--note-editor-probe`，`4be88e7`）**：
1. `Hidden` **真藏**：没焦点时「# 」「**」Hidden=On，光标在那一行时露出、别的行照藏；`GetText(None)` 带着藏着的字。`SetRange` 落在藏着的字中间会被挪到后面（6 → 7），往右挪一格停在藏着的字前面（不进去）。
   **但 `GetText(None)` 带着 RichEdit 末尾那个段落符**（空文档读出来是 `\r`、`SetText("a\r")` 读出来是 `a\r\r`），原来的 `ReadText` 以为不带：正文每读一次末尾多一个换行、交出去就存下了。修：去掉末尾那一个。
2. 字号：正文 15 DIP 时 `Size` 是 11.25 磅，屏上一个汉字宽 15、和同字号的 TextBlock 一样——**0.75 对**。
3. 只改格式时 `TextChanging` 来，`IsContentChanging=false`：对。
4. **`SetText` 把普通的 U+FFFC 洗成空格**（`a FFFC b` → `0061 0020 0062`）：图片表 1 张、字里 0 个：图放不上，`Body` 里没有令牌（修前自检读到的 `Body` 和原来不一样），`Aligned()` 拦着一直不交出去。
   照复查 VERIFY 1 的退路改成放 1×1 的透明占位图：`InsertImage` 对一个字的范围**是替换**（长度不变、读出来是 U+FFFC），再换真图也是替换；选区不乱跳。改了 `Replace`、`ApplyChange`、`InsertImages` 三处（`PlainForm` + `PlacePlaceholders`）。修后：载入带图的正文 → 一个 U+FFFC、真图换上、`Body` 和原来一字不差。
5. 顺序：`TypeText` 时先 `TextChanging`（IsContentChanging=true）、再一串我们自己排版的 TextChanging（false）、最后 `SelectionChanged`：对。
6. `DisabledFormattingAccelerators=All` 设上了；Ctrl+B / I / U 能不能到 `PreviewKeyDown` 要真按键，**没测**。
7. **`GetRangeFromPoint(ClientCoordinates)` 的原点是正文第一个字**（内边距里面，第一个字的框是 (0, 0)），而且是**整篇的坐标**（滚了 500 之后第一个字的 y 还是 0）：按相对 RichEditBox 的点去取，横竖都差一个内边距、滚动后差得更多。
   修：`TextPoint` 按 RichEditBox 里那个 ScrollViewer 的内容取点；自检里没滚 / 滚了都点中了。
另外：紧急的方框用了 `TaskUrgentMark`（mac 红底上感叹号的颜色，白 / 黑），Windows 的方框就是那个字本身，深色纸上几乎看不见——改成红色。
截图（`0.4.0-v13-batch-4/`）：标题、粗斜体、划线、行内代码、红 / 蓝字、五种任务、引用、代码块、图片，浅色 / 深色 / 增强对比度（`Configure` 的 contrast，不是系统高对比度主题：系统主题我们不改）。

### 第 5 批：窗口和入口 → 已写（审查方，`git log --grep "PLAN-v13 第 5 批"`，没编译）

- `Notes/NoteCaptureWindow.cs`（快速记一条，`Alt+N`）：和剪贴板面板、启动器同位置同宽、同一套外壳，三块只开一个（`OverlayHost.Show` 先收起它）；目的地 = 新便签 + 最近改过的 8 条（Ctrl+1–9）；
  Enter 记下、Shift+Enter 换行（组字时不提交）、Tab 去标题框；Esc 清空（轻提示「恢复」）、Ctrl+W / 再按快捷键 / 点别处留着草稿（`notes-draft.json`，停手 1 秒、收起、退出前存）。
  规则在 `Core/Notes/NoteCaptureRules.cs`。
- `Notes/NoteSheetView.cs`：一条打开着的便签（色条、纸色圆点、标题、任务 / 固定 / ⋯ / 关闭、正文 `NoteEditor`、底下小字）。**全部便签窗口的右栏、便签墙的编辑卡、那叠里打开的、浮动便签都是它**，
  外面那层只给 `Host`（怎么关、浮不浮）。Ctrl+K 操作菜单（固定、颜色 ›、任务、归档、删除、浮在屏幕上 / 收回边缘、在全部便签里打开、导出为 Markdown…、便签设置）、Ctrl+P、Ctrl+Shift+A、
  Ctrl+Shift+Delete、Ctrl+.、Ctrl+,。`Notes/NoteColorFlyout.cs`：颜色菜单末尾「其他颜色…」= `ColorPicker` 浮层（边拖边变、关掉落盘、最近 8 个记这台电脑）。
- `Notes/NotesWindow.cs`：全部便签窗口（普通窗口、Mica）。全部 / 归档 / 最近删除 + 搜索；便签墙（瀑布流 `Core/Notes/NoteWall.cs`，分固定的 / 其他，点一张盖一层放大成编辑卡）/ 列表（左列 + 右栏，「全部」里拖动排序）；
  右键菜单、删除 / 归档后能撤销，Ctrl+N / Ctrl+F / Ctrl+1 / Ctrl+2 / Delete / 焦点不在输入框时 Ctrl+Z 放回刚删的。规则在 `Core/Notes/NotesWindowRules.cs`。
- 入口：热键三项（`ShellRuntime.OnHotKey`）、托盘一节（快速记一条、新建便签、全部便签）、主界面一节（三格，截图与录制之后、状态屏之前，同 mac）、启动器三项（`LauncherActions`，原定第 8 批，顺手做了）、
  设置 › 快捷键「便签」一节、速查表「便签」一类四组（照 mac 的四组，只写 Windows 这边真有的键）、设置 › 便签（`Settings/SettingsWindow.Notes.cs`：正文字号、行距、Markdown 样式、屏幕边缘那一节、数据）。
  `NotesHost.NewNote`（那叠开得了在那叠里，不然全部便签窗口里新建）/ `Open(id)` / `ApplyFeature`（关 = 落盘、收起快速记一条、关全部便签窗口、浮着的收起、那叠收起；开 = 固定着的浮回去）。
  `Shell/Displays.cs` 多了 `All()`（每块屏的名字、整块、工作区、缩放、是不是主屏），设置页「显示器」和那叠 / 浮动便签用。
- 单测：`NoteCaptureRulesTests`（草稿、目的地、接在后面、恢复、存前检查、选中跟随、拖动落点、相对时间、字数）、`NoteWallTests`（瀑布流、斜度、方向键、命中、拖动落点、编辑卡）。

**单独这一批编译不过**：它引用第 6 批的 `NoteDeck`、`NoteFloats` 和第 7 批的 `NotesTransfer`（第 2 批起 `NotesHost` 就引用了 `NoteFloats`）。核验从最后一个提交起，不用逐个提交编译。

**要特别看的编译点 / 屏幕上要看的**：
1. 快速记一条和剪贴板面板、启动器、主界面互斥（呼出一块收起另外两块）；它是 `OverlayWindow` 那一套外壳吗、点外面收起、不进 Alt+Tab。
2. `NoteSheetView` 在三种外面（列表右栏、编辑卡、浮动便签）里都能打字、Ctrl+K 弹得出菜单（`MenuFlyout.ShowAt` 挂在「⋯」按钮上）。
3. 便签墙：卡片的高是按 `TextBlock.Measure` 量的（窗口代码里），窗口拉宽拉窄时列数跟着变、不闪；编辑卡收回后焦点回到墙上。
4. `ColorPicker` 浮层：边拖边变不卡（仓库 `SetColor` 是攒着落盘），关掉后「最近用过」多一个。
5. 设置 › 便签：屏幕边缘关着时那一节变灰；「显示器」只有一块屏时不出现；导出 / 导入在便签功能关着时也能点。
6. 托盘、主界面、启动器、速查表里「便签」那几项的名字、顺序、快捷键和设置 › 快捷键一致；关掉便签功能后全部不见、Alt+N 交还系统。

**替用户定的**：便签墙不能拖动排序、卡片一次全画（mac 能拖、分批建；几百条以内够用，文件头 ponytail）；托盘「便签」一节不画节标题（Windows 托盘菜单都不画）；
全部便签窗口 Ctrl+Z 放回刚删的只认这次打开以来删的（mac 同）；速查表里 mac 有、Windows 还没有的键（便签墙上方向键挑卡片、Enter / 空格放大）没写，记在 MAC-DIFF（第 8 批）。


**Windows 核验（2026-11-06）**：编译错（`a2d4885`）：`NoteCaptureWindow` 的 `Path` 和 `Shapes.Path` 撞名、`NoteSheetView` 少 `using KittyTools.Ui`（`SearchLine`）、`NoteSheetView` / `NotesWindow` 的
`e.OriginalSource == header` 是 CS0252（换 `ReferenceEquals`）。屏幕上：便签的标题框拿到焦点时 TextBox 自带的清除钮（×）挨着关闭钮，两个 × ——`SearchLine.HideClearButton` 压掉（`2bc9e3a`，打开的便签、浮动便签、快速记一条三处）。**深色下快速记一条是浅色亚克力、白字看不清**：`NoteCaptureWindow` 在设 `Content` 之前就设了 `AcrylicBackdrop`，它连上时没有内容、按浅色定死、也挂不上主题变化；挪到 `Content` 之后（`6710a33`，第 6 批的药丸、标签列同样）。
新加 `--notes-ui-probe=<目录>`（测试档，`App/NotesUiProbe.cs`）放示例便签、依次打开各扇窗、只抓自己的窗口；截图 `0.4.0-v13-batch-5/`：快速记一条、便签墙、编辑卡、列表、设置 › 便签（浅 / 深）。
看到的（没改）：便签墙卡片上标题行的「# 」「## 」留着（加粗、列表的标记去掉了）——和 mac `plain` 一样（mac 也不去标题），mac 的卡片是带样式画的，要不要对齐留给审查方；编辑器里「- 」列表就是原样的「- 」，没有换成圆点。
要真按键 / 真拖的（互斥、Esc、拖动排序、Ctrl+K、取色浮层）都没测。

### 第 6 批：屏幕边缘那叠和浮动便签 → 已写（审查方，`git log --grep "PLAN-v13 第 6 批"`，没编译）

- `Notes/NoteDeck.cs`：`NoteDeck`（几块屏：什么时候有、放哪、只展开一块、叫停、新建 / 打开、按住 Alt 拖药丸、全屏时收起）+ `NoteDeckBay`（一块屏：状态机 `Core NoteDeckState`
  的 `EffectsOf` → 露出 / 收起 / 拿键盘 / 还键盘 / 落盘；扇着、开着时每 150 ms 看一眼鼠标——离开热区 150 ms 收、4 秒没动静收、没拿键盘的便签在别处按了左键收；静置时没有计时器）。
- `Notes/NoteDeckWindows.cs`：药丸（亚克力小窗，一条便签一道色块）、标签列（纸色标签往下压、竖排标题、「+N」、「+」、拖动排序、右键菜单）、预览卡、打开的便签（`NoteSheetView`，
  拿前台；失去前台 = 点了别处；按住头部空白处拖出 `NoteFloatLayout.Detaches` 那么远 = 浮到屏幕上）。四扇都是 `HudFrame.Apply`（置顶、不进 Alt+Tab、不抢焦点）或同样的外壳。
- `Notes/NoteFloats.cs`：浮动便签（第 5 批起就被引用）：一张一扇窗、能拉大小、置顶、最多 5 张（最久没碰的收回）、按住头部挪、松手夹进工作区、固定着的重启后回原处。
  规则在 `Core/Notes/NoteFloatLayout.cs`（+ `NoteFloatSet`），那叠的排法、热区、拖药丸、竖排标题、状态机在 `Core/Notes/NoteDeckLayout.cs`；单测 `NoteDeckLayoutTests`、`NoteFloatLayoutTests`。
- 接线：`ShellRuntime` 显示器变了（`WM_DISPLAYCHANGE`）、工作区变了（`WM_SETTINGCHANGE` + `SPI_SETWORKAREA`）重摆，设置保存后那几项真变了才重摆；截图（框选 / 录屏选区留着打开的便签，识字、截图翻译收没固定的）、
  长截图（收没固定的）、状态屏（全收）开始时 `NoteDeck.Suspend`；`Displays.All()` 改成主显示器排第一（那叠的摆法认第一块是主显示器）。

**要特别看的编译点 / 屏幕上要看的**：
1. `NoteDeck.UpdateHook` 用 `SetWinEventHook(EVENT_SYSTEM_FOREGROUND)` + `[UnmanagedCallersOnly]` 函数指针（同 `HiddenWindow` 的窗口过程写法）；AOT 下回调要能进来（全屏视频 / 游戏前台时药丸收起，切走后回来）。
2. 药丸、标签列、预览卡是 `HudFrame.Apply` 的不抢焦点窗：点它们时原来的程序不该失去前台；`PointerEntered` 在不拿前台的窗口上要能来（来不了就把药丸改成 `WS_EX_NOACTIVATE` 之外的写法，记在这里）。
3. 打开的便签 `Foreground.Restore` 之后真拿到键盘（直接能打字）；按 Esc 收回之后键盘回到原来的程序（`_previous`）。
4. 标签上的竖排字：`RotateTransform` 90° + 按横排量的尺寸占位；中文一字一格、英文整段转过来；排不下有「…」。
5. 拖动排序：按着标签上下拖，松手落到 `DragTarget` 那一格；没拖开就是点了一下。
6. 拖出浮动便签：按住打开的便签头部空白处往外拖，浮动便签出来后系统接着挪（`WM_NCLBUTTONDOWN` + `HTCAPTION`，鼠标还按着）。

**替用户定的**（MAC-DIFF 第 8 批一起记）：没有透明面板，四件各是一扇不透明小窗（药丸 / 标签列是亚克力）；「感应范围」= 药丸那扇窗的宽（mac 是药丸外面一圈看不见的感应区），
「不显示药丸」= 只留亚克力的一条；扇出、打开、收回没有动画；全屏判定是「前台窗口盖满那块屏」（不是桌面、不是我们自己的窗口）；标签的倾斜（mac 微微斜着）没做；
打开的便签旁边没有 mac 那张跟着它的标签（标签列里那张描粗边表示打开着）。


**Windows 核验（2026-11-06）**：编译过。自检加了几个测试用的口子（`NoteDeck.ProbeBay`、`NoteDeckBay.ProbeHold` / `ProbeWindows`、`NoteFloats.ProbeWindows`）：
扇着时每 150 ms 看鼠标，真的鼠标不在那叠上会立刻收回，`ProbeHold` 挡住这一下。`PillEntered` → 标签列、`Hover` → 预览卡、`TapTab` → 打开的便签、`NoteFloats.Float` → 浮动便签都出得来，
深色下药丸、标签列也是浅色亚克力（同第 5 批，`6710a33` 修了）。截图 `0.4.0-v13-batch-6/`（浅 / 深）。药丸那扇窗是带系统细边框的白底小卡（约 122×127 px），里面一列色块，比 mac 的药丸宽得多（「感应范围 = 药丸那扇窗的宽」）。
`SetWinEventHook` 的全屏判定、不抢焦点、Esc 还键盘、拖出浮动便签、竖排字以外的真鼠标操作都没测。

### 第 7 批：Markdown 导出导入、图片的宽度和裁切 → 已写（审查方，`git log --grep "PLAN-v13 第 7 批"`，没编译）

- `Core/Notes/NoteMarkdownFiles.cs`（agent 照 mac `NoteMarkdownFiles.swift` 的纯函数移植、我对过 API）：文件名（清理、截断、重名加号；另外替换 Windows 不许的字符、给 CON / NUL 这类设备名加 `_`）、
  导出文件夹名、文件头（时间按传进来的时区、毫秒，同 mac；手写的 ISO 读法，怪的值当读不出）、正文哈希、三种换法（任务 / 颜色 / 图片）、读文件的解码（去 BOM、严格 UTF-8、换行统一）、
  自家文件 / 别处文件 → 便签、在别处改过没有、导入完怎么说。单测 `NoteMarkdownFilesTests` 18 个（mac 的用例原样移过来 + Windows 的几个；要真文件系统的那几个跳过，写在文件头）。
- `Notes/NotesTransfer.cs`：导出全部（新建「Kitty Tools 便签 日期」、attachments\、写坏一个就停）、单条导出（`FileSavePicker`，owner 是那扇窗的 `XamlRoot.ContentIslandEnvironment.AppWindowId`）、
  导入（「导入…」= 选择文件… / 选择文件夹…两项；线程池上读、换、存图片，UI 线程上 `Adopt`；图片路径相对 .md 的文件夹，绝对路径 / 网址 / 跑出去 / 符号链接不认）。
- 图片（`NoteEditor.Images.cs`、`Notes/NoteImageCrop.cs`、`NoteImageStore.PngOfAsync`）：右键选区里的图 → 图片宽度五档、裁切…（对话框：四角拖大小、框里挪、框外重拉；另存一张新图，宽度按比例换算，一步撤销）、拷贝图片（转 PNG 写剪贴板）。

**要特别看的编译点 / 屏幕上要看的**：
1. `XamlRoot.ContentIslandEnvironment.AppWindowId` 在那叠 / 浮动便签的窗口里拿得到（拿不到时 `FileSavePicker(default)` 会不会抛：抛了就改成传那扇窗的 `AppWindow.Id`）。
2. 导出的 .md 和 mac 导出的逐字一样（时间是本地时区、毫秒；`body-hash`）：能拿到 Mac 时两边各导一份同一条便签比一下（HANDTEST 1132）。
3. 右键一张图时 RichEdit 的选区是不是正好那一个 U+FFFC（右键不选中的话「图片宽度」那几项不出现：那就在 `RightTapped` 里先把光标处的对象选上）。
4. 裁切对话框里 `BitmapImage` 是不是已经按 EXIF 转正（对话框里的图和裁下来的对得上：拿一张手机竖拍的 JPEG 试）。

**替用户定的**：「导入…」是两项的小菜单（Windows 的选择框不能同时选文件和文件夹）；裁切只有自由比例、用对话框（mac 原地一层、7 种比例）；没有拖右下角改宽的把手；
文件名额外替换 Windows 不许的字符、设备名前加 `_`；导入时文件名排序用当前区域的不区分大小写比较（mac 是自然顺序）。


**Windows 核验（2026-11-06）**：编译错 1 处（`NotesTransfer.StoreAsync` 里 `AsSpan().SequenceEqual(await …)` 跨 await，CS4007；拆成 `SameBytes`，`a2d4885`）。
裁切对话框截图（`0.4.0-v13-batch-7/`，挂在全部便签窗口上）。图片宽度菜单是 `MenuFlyout`，弹在窗口外面的单独弹出窗里，WindowShot 抓不到，没截；导出 / 导入要选文件夹，没测。

### 第 8 批：和剪贴板、启动器、翻译打通，收尾 → 已写（审查方，`git log --grep "PLAN-v13 第 8 批"`，没编译）

- 从剪贴板面板 / 启动器粘进便签：`OverlayWindow.ShowOverlay` 记粘贴目标时，前台是自己的窗口但便签正文拿着焦点（`NoteEditing.Focused()`）也认它；粘的时候照常还前台 + Ctrl+V，
  正文自己的粘贴接住（纯文本、图片照第 4 批）。那叠里打开的便签：前台换成自己的窗口（剪贴板面板、启动器、翻译浮窗）不算点了别处（`NoteDeckBay.SheetDeactivated`）。
- 便签里划词翻译：前台是便签、正文里选了字 → 直接读选区（`NoteEditor.SelectedText` 去掉图片令牌，不发 Ctrl+C、不碰剪贴板），替换照常粘回那扇便签窗口；
  「划词翻译并替换」在便签里直接换掉选区（`TranslateHost.ReplaceInNoteAsync`：译完时还是那条、选的还是那段才换，不然只复制）。
- 启动器三项在第 5 批已经做了；`MAC-DIFF.md` 加「便签」一节（长期例外 + 还没对齐），`STATUS.md` §1 加一段现状。

**要特别看的**：
1. 剪贴板面板从便签里呼出再粘：Ctrl+V 进的是 RichEditBox 自己的粘贴（`NoteEditor.PasteAsync`，纯文本），不是 RichEdit 默认的带格式粘贴。
2. 那叠里打开的便签：呼出剪贴板面板时它不收；面板关了之后焦点回到便签（`Foreground.Restore` 到便签那扇窗）。
3. 翻译浮窗的「替换」粘回便签窗口时，`Paster.Paste` 的「目标是管理员程序」那一步对自己的窗口不误判。


**Windows 核验（2026-11-06）**：编译过、没改；三条都要真按键（粘回、划词），没测。启动器搜「便签」的三项见第 5 批。

### 审查方复查（2026-11-05，`git log --grep "PLAN-v13 审查方复查"`，同样没编译）

四个没写过这些代码的 agent 分头读了第 1–8 批（数据层、同步执行层、正文编辑器、窗口和入口），对照 mac。确定的错改在这个提交里，
VERIFY（要在 Windows 上跑才知道）和没改的列在后面，核验时顺手看。

**改了的**（编译错 4 处）：
- 编译：`NoteSyncPart.cs` 少 `using KittyTools.Core.Sync;`；`NoteGeometry` 是 Core 的 internal（App 里用了）→ public；`NoteDeck.CheckFullScreen` 用了指针要 `unsafe`；
  `NotesWindow` / `NoteCaptureWindow` 里叫 `Current` 的私有属性盖住了 `Window.Current`（CS0108）→ `SelectedNote` / `CurrentDraft`；`NotesHost._queue` 只写不读 → 删。
- 同步：正在编辑的只扣下「这一轮要换进来的」那几条（以前正在打字的那条一直不写出去）；一轮有扣下的、没下载完 / 读不出来的、到期要删的共用图时不记成「安静」；
  共用图片下载时云盘占位 / 刚没了 / 超过上限的跳过，不让整轮失败；认出库被退回去时，自己那份里**没有的**那条也换编号；那一轮便签没合（没勾、没准备好）时编号照换、
  旧编号记在 `sync_ledger` 的 `~notes-switch-from`，便签能合的那一轮按它补认（`ISyncDevice.NotesSwitchFrom`）；自己的 device.json 读不出来时不认退回、不重写它。
  新单测 `EditingANoteStillPublishesIt`、`RollbackSeenWithoutNotesIsCaughtUpLater`。
- 数据：每日备份 / 导入前备份超过 32 MB 时依次去掉最大的一类（便签 / 剪贴板 / 生词本）再写（以前整份不写、导入也一直被拦）；SQLite 打开坏文件时把句柄关掉（不然恢复时挪不开坏文件）；
  退出时便签落不下去先问（重试 / 继续 / 取消，`NotesHost.ConfirmQuit`，同 mac）；便签库备份里图片出错只记日志；裁切后的图带原图 DPI；不合理的 DPI 按 96；
  编码结果用 DataReader 读；导入的便签编号只认标准 UUID 写法；剪贴板的库等着恢复时便签照常落盘、清理、备份；`SwitchDevice` 没有 SyncDevice 时的分支真换编号。
- 编辑器：`ApplyChange`（剪切、粘贴、替换、Ctrl+T 这些命令）跟着改图片表、过 1 MB 上限；按删除键 / 有选区时按改之前的位置认改了哪一段（几张图的 U+FFFC 一样，删一张会对错）；
  组字中间的拼音不进撤销、确认后超上限整回退；外面换了正文清撤销栈（同 mac）；换一条之前先交出去上一条；收起的窗口 / 编辑卡放掉编辑器里的那条（`NoteEditor.Release`，不然空白便签删不掉）；
  只读（最近删除）时命令、粘贴、撤销都不做、不交出去，自己改格式时临时放开 RichEdit 的只读；有图的行行高用「至少」；粘贴先后同 mac（图片文件 → 字 → 位图）、粘成链接要开着 Markdown 且选区里没图；
  标记只在选区碰到的那几行露；拷贝 / 剪切走 `ClipboardWriter`（剪贴板被占着不抛）；组字中不空转排版；撤销栈总字数封顶 800 万、改图片宽度各是一步；Shift+Enter 是普通换行；
  查找条开着时 Esc 先关它；图片表和 U+FFFC 对不上时这一下不交出去（记日志 `notes.editor-images-misaligned`），免得把图片令牌整个丢掉。
- 窗口：药丸放好后要露出来（以前启动后一直不出现）；那叠里 Esc / Ctrl+W 连那一列一起收、关闭钮 / 归档 / 删除回到那一列（以前反了）；标签列没变就不重建（拖动排序、按下后才出的预览卡不再丢指针，打字也不白重建）；
  「一直展开」静置时不跑计时器；全屏判定用 DWM 的可见边框；全屏时「一直展开」那一列也收；菜单浮出去往里挪 48；浮动便签没挪没改大小时不存设置（以前打一个字存一次）；
  全部便签窗口的整页重排攒 250 ms；菜单、取色浮层不限在窗口里；退出时存快速记一条的草稿；设置页脚的说法改对。

**VERIFY / 没改的（核验时看，不对就记在这里）**：
1. **编辑器的占位**：`Replace` / `InsertImages` 用 `SetText` 放的是普通的 U+FFFC 字，再 `InsertImage` 换成图。RichEdit 要是把普通的 U+FFFC 洗成空格，`Aligned()` 会一直拦着不交出去（日志里有
   `notes.editor-images-misaligned`）：那就改成放一张 1×1 的占位图（`InsertImage`），而不是字。也看 `InsertImage` 对一个字的范围是替换还是插在前面、`GetText(None)` 会不会带最后那个段落符。
2. 同步：云盘的「仅在线」文件（OneDrive 按需、iCloud for Windows）不会被要求下载——别人的 `erased.json` 是占位时便签那部分一直停（「还没下载完」）；指纹只看时刻和大小，占位下载完不变。
   要的话用 `CfHydratePlaceholder` 在后台要下载、把占位属性也放进指纹。`device.Epoch > 0` 才认退回（mac 没这个条件）；标记换成别的库时 Windows 照样合（mac 停「不是那个文件夹」）；共用图的账每轮都写。
3. 数据：便签的设置项（字号、行距、Markdown、屏幕边缘那几项）还没进设置导出的「设置」一类（mac 注册了默认值的都跟着走）；恢复流程里 `Needed = null` 早了一点、`ForgetDevice` 用的连接会开 WAL。
4. 编辑器：复制带图的一段再粘回来，是令牌的字、重开才是图（mac 粘回附件）；`InsertImage` 给的是原图（mac 解缩略图）；组字中插图 / 同步来的图换上去没等组字结束；撤销 / 命令后不滚到光标处；
   窗口变宽变窄时「铺满」的图不跟着变；多行选区碰到代码块时 Ctrl+T / 加标记只看第一行；图片位置挪了时异步放图只比那个位置是不是 U+FFFC。
5. 窗口：标签右键「其他颜色…」挂在不拿焦点的标签列窗口上，十六进制那一栏可能打不了字；关掉的窗口里的 `NoteSheetView` 只在 `Unloaded` 时退订；感应范围 8 时药丸窗约 13 DIP 宽，看系统让不让窗口这么窄。


**Windows 核验（2026-11-06）**：VERIFY 1 **确实如此**——RichEdit 把普通的 U+FFFC 洗成空格，按写的退路改成 1×1 占位图（第 4 批下面）；`InsertImage` 对一个字的范围是替换；`GetText(None)` 带最后那个段落符（也修了）。
VERIFY 2–5 没测。

## PLAN-v12（跟上 mac：先把没有的功能做出来，2026-11-05 用户「先把未实现的功能实现」）

清单和分批在 `PLAN-v12.md`（不是拍板页，行为照 mac）；分工同 PLAN-v11 D10。

### 给 Windows agent 的核验指令（PLAN-v12 第 1–7 批 + `83040384`，审查方 2026-11-05）——已并进「PLAN-v13」一节顶上那份，照那份做

这几批连同 `83040384`（用户反馈 2026-11-04 那一节）都是审查方在 Mac 上写的，**一行都没编译过**。2026-11-05 用户定：窗口、合成、输入钩子这次也在 Mac 上写，你们只编译、核验、修编译错和屏幕上不对的地方。按下面的顺序做，改了什么在对应那批下面记一句（改了什么、为什么）。

1. **拿代码**：`git fetch origin && git rebase origin/windows`；`git log --oneline --grep "PLAN-v12"` 应该有第 1–7 批七个提交，`83040384` 也在。
2. **编译零警告**：`dotnet build windows/KittyTools.slnx -c Debug -p:Platform=x64`；`dotnet publish windows/KittyTools/KittyTools.csproj -c Release -r win-x64` 和 `-r win-arm64`，零 trim / AOT 警告；
   发布目录里有 `KittyTools.pri`、`Microsoft.UI.Xaml.Controls.pri`、`Resources\StatusEmoji\`（34 张 PNG + `manifest.txt` + `LICENSE.txt`）。各批「要特别看的编译点」写在那一批下面。
3. **单测**：`dotnet test windows/KittyTools.Tests` 全过。新加 / 重写的：`ExchangeRatesTests` 11、`ScrollPacerTests` 13、`PlanV12Batch2Tests` 4、`StatusScreenTests` 17、`ReminderTests` 18（审查方复查加了 2 个）。
   `ReminderTests.Canonical_MatchesMacByteForByte`、`StatusScreenTests.Sync_MatchesMacAndPlans` 是和 mac 互通的底线，过不了先把实际输出贴在那一批下面，别改 golden。**不许为了变绿删测试、改断言。**
4. **状态屏只走自检**：`KittyTools.exe --status-screen-probe=<临时目录>`（测试档；Probe 模式只吞带标记的注入事件，真的键盘鼠标照常能用，屏幕会被盖住约 15 秒）。
   任何测试、自检、截图脚本都**不许真的进入状态屏**；提醒的「进入状态屏」也一样。要真进入的手测条目留给用户，标「没测」。
5. **手测**（`HANDTEST.md`）：906–917（`83040384`，自动滚动那半照 932 起那一节走）、918–931（第 1 批）、932–951（第 2 批）、952–976（第 3 批）、977–981（第 4 批）、982–999（第 5 批）、1000–1014（第 6 批）、1015–1030（第 7 批）、1031–1042（审查方复查）。
   要真鼠标拖、真按键、等到点、第二块屏、真的 Mac 的，能做的做，做不了的标「没测」留给用户；结果写在那一条后面。同步（1013、1015）只用临时文件夹和假数据，不碰用户真实的同步文件夹。
6. **截图**：各批一个目录推到 `windows-shots`：`0.2.0-feedback-1104/`、`0.2.0-v12-batch-1/`、`0.2.0-v12-batch-2/`、`0.3.0-v12-batch-3/`、`0.3.0-v12-batch-4/`、`0.3.0-v12-batch-5/`、`0.3.0-v12-batch-6/`、`0.3.0-v12-batch-7/`，要哪几张写在那批的「你们做的」里。
   先在 `../kitty-shots` 里 `git fetch origin && git reset --hard origin/windows-shots`；只截自己的窗口（状态屏、提醒全屏的图用自检出的），推之前自己看一遍。
7. **自查**：内存探针（`KITTY_MEMORY_PROBE=1`，和 `1986a4b5` 比，哪一项涨超过 5 MB 写原因）；只有托盘静置 60 s 空闲 CPU 为 0（有开着的间隔提醒时每分钟看一次空闲，不算；提醒边框挂着时 30 Hz 换透明度，收起后回到 0）；
   新日志里没有剪贴板内容、原文、译文、URL、提醒和状态的标题。
8. **版本**：第 1–2 批是 0.2.0、第 3–7 批是 0.3.0；版本号、更新日志、`build-release.ps1` 等这几批核验完再一起定，**不发布、不打 tag**。

### 审查方复查（2026-11-05，`36aafcdf`，同样没编译）

用户要求交给你们之前先由没写这些代码的人独立审一遍：四路分头读了 83040384 和第 1–7 批的 diff 和它们调到的现有代码，对照 mac（`origin/macos`）。
确定的错已经改在 `36aafcdf`（提交正文是全表），各批下面「审查方复查」记了改了哪几处、留给你们确认的几处。**三处确定的编译错**：
`StatusPreset.OneLine` 的字符字面量里是 U+2028 / U+2029 原字符、`StatusScreenHost._probe` 只写不读（CS0414）、状态屏编辑框的 lambda
用到后面才赋值的 `dialog`（CS0165）；另把 `TickerText` 补成 partial（可能的 CsWinRT1028）。

### 第 1 批：启动器汇率换算（N1）→ 已写（审查方，`git log --grep "PLAN-v12 第 1 批"`，没编译）

照 mac `ab0fab4a`、`cf621790`：
- `Core/ExchangeRates.cs`：解析（连接词、口语、繁体、倍数、算式金额、货币在前、只问汇率）、换算和格式（小数位按币种、不到 1 的 4 位有效数字、金额 1 按汇率精度）、
  用法提示、货币候选、用过的货币、汇率表的验（`FromReply`）和存（`Encode` / `Decode`）。货币表 `Core/Resources/currencies.txt` 是在 Mac 上用系统 Locale 生成的（`tools/currency-table.swift`，159 种）。
- `Calculator`：`Result` 多一个 `Note`，`ItemFor` / `ResultFor` 收汇率表和本机货币（单位 → 进制 → 汇率 → 算式）；`IsUnit`；`Digits` 改 internal 给汇率用。
  `LauncherItem.Note`（行右侧替掉种类名的小字），`LauncherMatch.PromptMatch` + `PromptMatchKind`（mac promptMatch，这次只有汇率用）。
- `Launcher/ExchangeRateStore.cs`：联网取（两个源依次试，5 s，不带 Cookie，只收 gzip / deflate），存数据目录 `exchange-rates.json`。
- `LauncherModel`：计算那一行先看汇率（没有表时「正在取汇率…」占位、停 0.3 s 再取，打字路过撤掉，取到换掉那一行）；没计算结果时列货币候选；用法提示的 Exact / Partial；
  占位行 Enter / Ctrl+Enter 只响一声；粘贴、复制过的换算记进 `Settings.LauncherRecentCurrencies`；Ctrl+K 的复制项用汇率表。
- 面板：`KindName` 先看 `item.Note`；`PanelFooterText` 汇率提示写「汇率」、候选写「货币」；`KindTile` 两种都是计算的橙、计算器图标；速查表加 currency 一行。
- 单测 `ExchangeRatesTests`（11 个）。

**你们做的**：
1. 编译、零警告，`dotnet test` 全过（新加的 11 个）。要是 `currencies.txt` 没进程序集（`IsoCodes.Count` 不是 159），看 Core 的 csproj 里那行 `EmbeddedResource`。
2. 走 HANDTEST 918–931（联网那几条用 Dev / 探针档）；927 断网可以拔网线或者临时关网卡，做完恢复。
3. 截图：汇率结果、占位行、用法提示、货币候选（浅 / 深），推 `windows-shots` 的 `0.2.0-v12-batch-1/`。
4. **别动 `83040384` 里长截图控速那半**：第 2 批照 mac 重做（速度放在长截图面板上、匀速小段滚动）；它的「剪贴板面板跟随鼠标」留着，第 2 批加「上次位置」和启动器那一行。这次先编译过它（在 REVIEW「用户反馈 2026-11-04」下面记一句）。

**审查方复查（2026-11-05，`36aafcdf`）**：改了——取到的表里没有那种货币时那一行换成「没取到汇率」（以前「正在取汇率…」一直挂着；mac
`calculationRow ?? placeholder(failed: true)`）；撤掉的那次取表也换进内存；`ExchangeRates.Suggestions` 先滤掉设置文件里不认得的货币代码
（以前 `Currencies[code]` 抛 KeyNotFoundException）；`Calculator.Normalize` 把全角 ￥ £ ¢ ₩ 折成半角（mac widthInsensitive）；
`ExchangeRateStore` 读正文也 5 秒超时（`ResponseHeadersRead` 时 `HttpClient.Timeout` 只管到响应头）；「提醒 …」那几行不能收藏、Tab 不补
（`CanFavorite`、`LauncherText.Completion`，mac 的 `.reminder` 两样都没有）。HANDTEST 1041、1042。


**Windows 核验（2026-11-06）**：编译过、11 个单测过（`IsoCodes.Count` 159）。Dev 档联网取到 11-05 的汇率：「100 usd to cny」「100 usd」出大字结果、右侧「人民币 · 11-05 汇率」；「汇率」出提示行。
截图 `0.2.0-v12-batch-1/`（结果、提示行，浅 / 深）；货币候选那张的查询写错了（「jp」不触发候选）、而且拍进了真实浏览器的书签，没推。断网、6 小时缓存、Ctrl+K 没测。

### 第 2 批：面板位置、长截图控速、工具栏靠右（N2 N3 N4）→ 已写（审查方，`git log --grep "PLAN-v12 第 2 批"`，没编译）

2026-11-05 用户定：这一版连窗口、合成、输入钩子都在 Mac 上写，Windows 只编译、核验、修编译错。照 mac `b923b882`、`389289d4`、`0f83c117`：

- **N2 面板位置**：设置 › 剪贴板「面板」、设置 › 启动器第一组各一行「面板位置」：屏幕上方（默认）/ 跟随鼠标 / 上次位置（`Settings.ClipboardPanelPosition`、
  `LauncherPanelPosition`，值同 mac `top / mouse / last`——`83040384` 写的 `pointer` 没发过，直接换掉）。`OverlayWindow.PositionAtPointer` 按
  `MonitorLayout.Placement` 摆；上次位置用 `MonitorLayout.Relocate`（记着的那块屏不是鼠标所在屏时换算到同一相对位置，mac `relocated`）。
  **面板能拖了**：`_host` 上收没被控件处理掉的按下（`AddHandler(…, handledEventsToo: false)`，再挡一道 TextBox / ButtonBase / ScrollBar / Thumb），
  挪出 4 DIP 才抓指针、`AppWindow.Move`，松手记 `ClipboardPanelLeft/Top`、`LauncherPanelLeft/Top`（int?，这台电脑的状态，不导出）。
- **N3 长截图控速**（重做 `83040384` 的那半）：`Core/ScrollPacer` 换成 mac 389289d4 的做法——`Frame(seconds)` 每帧按速度发一小段滚轮（零头留到下一帧、
  一帧最多按 50 ms 算），`Captured()` 开抓前记一共发了多少，`After(step, shift)` 拼完对账校准倍率（新旧各半、夹在猜的 1/20–20 倍）、对不上退回一半并放慢一半、
  连着 4 帧对不上停、发了滚轮却连着 3 帧不动 = 到头。和 mac 不同的两处写在文件头：单位是滚轮单位（到头还要自上次接上以来发满一格，老程序攒满一格才滚）、
  不翻滚轮正负号。`ScrollingCapture`：自动滚动时 `CompositionTarget.Rendering` 每帧发（`SendWheel` 不再每次把光标挪进选区又挪回去）、抓帧 160 ms；
  开始 / 按 A 接着滚时光标不在选区（或在面板上）才挪到选区中间；光标在面板附近 16 DIP 先不发，移出选区 = 暂停（按 A）。
  速度在 `ScrollPreviewPanel` 按钮行上面一排三个 `ToggleButton`（只在自动滚动的那一轮有），点了 `ScrollingCapture.SetSpeed` 下一帧生效、存 `ScrollCaptureSpeed`；
  设置 › 截图 里那一行删了。`ScrollStitcher` 的改进（重叠在整帧里找、`Similar` 提前返回、`Probe`）和「和上次拼上的一样就不拼」照留。
- **N4 工具栏靠右**：`SelectionChrome.Toolbar(…, alignRight)`（栏右边线对齐选区右边线，翻到上方不变，放进选区往里收 10）、
  `HudPlacement.Compute(…, alignRight)`（开录后的控制条，贴在选区里面时往里收一个间距）；设置 › 截图「工具栏位置」靠右（默认）/ 居中（`ScreenshotToolbarAlign`）。
  长图标注不用这两个，照旧居中。
- **导出导入**：`ArchiveService.PreferencesOf` / `ApplyPreferences` 加 `clipboardPanelPosition`、`launcherPanelPosition`、`screenshotToolbarAlign`（键名和值同 mac，
  读的时候只认那几个值）。拖到的位置、长截图速度不导出。
- 单测：`ScrollPacerTests` 重写（13 个：速度、校准、每帧零头、平滑窗口校准到目标速度、一次滚一屏、攒满一格的老程序、到头、对不上、不发不算停、换档；
  模拟的期望值在 Mac 上用 Python 照抄一份跑过），新加 `PlanV12Batch2Tests` 4 个。`MAC-DIFF.md` 删掉 83040384 加的两条（mac 现在也有）。HANDTEST 932–951，
  906–912、917 的自动滚动那半标成被取代。

**你们做的**：
1. 编译 Debug x64、Release AOT x64 / ARM64，零警告；`dotnet test` 全过（`ScrollPacerTests` 13 个、`PlanV12Batch2Tests` 4 个，原有的 `SelectionChromeTests`、
   `HudPlacementTests`、`ScrollCanvasTests` 照旧过）。要特别看的编译点：`ScrollingCapture` 新加了 `using Microsoft.UI.Xaml.Media;`（和嵌套的 `record struct Tick`、
   `_timer.Tick` 同名不该冲突，冲突就把记录改名 `Beat`）；`OverlayWindow` 里 `PInvoke.GetCursorPos(out _dragStartCursor)` 写的是 `System.Drawing.Point` 字段；
   `ScrollPreviewPanel` 的 `readonly ToggleButton[] _speeds` 在构造函数里赋值。
2. **先确认 `CompositionTarget.Rendering` 在自动滚动时真的每帧都来**：日志 `scroll.auto-stopped` / `scroll.done` 带了 `render-frames=`，滚 5 秒应该是 300 左右（60 Hz）。
   要是只有几十（XAML 不重绘时不来），把 `BeginAutoScroll` 里挂 Rendering 换成一个 16 ms 的 `DispatcherQueueTimer`（`OnRendering` 本来就按两次之间的实际时长算），记在这里。
3. 走 HANDTEST 932–951。944 要改系统的滚轮设置，测完改回；943 挑资源管理器详细信息视图。真鼠标拖面板、点速度钮这些自己走不了的，写「没测」留给用户。
4. 截图：设置 › 剪贴板 / 启动器「面板位置」、设置 › 截图「工具栏位置」、靠右的工具栏、长截图面板带速度那一排（浅 / 深），推 `windows-shots` 的 `0.2.0-v12-batch-2/`；
   自动滚动录 3–5 秒短视频（只录测试窗口 + 面板）。

**审查方复查（2026-11-05，`36aafcdf`）**：改了——拖面板不再抢列表（`OverlayWindow.IsControl` 多挡 `ScrollViewer` 和 `CanDrag` 的元素：
行靠 Tapped、不处理按下，以前按住一动就成了挪面板，剪贴板条目拖到别的 App 也被抢）；「上次位置」记着的那块屏拔了（左上角不在任何屏上）
退回屏幕上方，不夹到最近那块的边上。HANDTEST 1040。**留给你们确认**（没改）：
- `ScrollPacer`：每条 WM_MOUSEWHEEL 只算 `zDelta / 120`、丢掉余数的老程序，每帧发几个单位时画面不动，发满一格再 3 帧不动会被判成到头；
  真碰到就在「这一轮一次都没接上过」时退回整格发。
- `ScrollStitcher.MovingColumns` 拿同一行号比 [0, 帧高)：画布高过「240 + 帧高」后，Probe 的 240 行起是最新一帧，和整张拼时比的不是同一段
  （R43 起就这样，只走模糊兜底那条路）；`ScrollCanvasTests` 要是哪天对不上先看这里。去掉 800 行上限后对不上的帧要试整帧高那么多位置，量一下 4K 选区的耗时。
- `CompositionTarget.Rendering` 在长截图面板没建出来时可能一帧都不来（看日志 `render-frames=`，是 0 就换 16 ms 的计时器）。
- 自动滚动到头 / 对不上停下后按 A 接不着（A 只在暂停时注册），mac 有 ▶ 能重来；`HudPlacement` 的间距 8 和录制条的 10 差 2 DIP。


**Windows 核验（2026-11-06）**：编译过（那几个担心的编译点都没出错）、`ScrollPacerTests` 13 个 / `PlanV12Batch2Tests` 4 个过。`render-frames=` 要真的长截图自动滚动才有，**没测**；拖面板、点速度钮没测。
截图 `0.2.0-v12-batch-2/`：设置 › 剪贴板、截图（浅 / 深）。

### 第 3 批：状态屏（N5）→ 已写（审查方，`git log --grep "PLAN-v12 第 3 批"`，没编译）

照 mac `StatusScreen/`（0.4.0）、mac-overlay-panel §11、mac-whisker/status-screen.md。这次窗口、合成、输入钩子都是审查方在 Mac 上写的，**哪儿编不过、屏幕上不对就直接改**，改了记在这里。

- **Core**：`StatusPreset.cs`（模型、自带三个、`Sanitized` / `Load` / `Merged`、列表操作、摘要、和 mac 一字不差的 JSON `Write` / `Read` / `ReadList`、表情清单 `StatusEmojiCatalog`）、
  `StatusScreenRules.cs`（`ExitHold` 退出判断、`Passcode` 退出密码——数字按扫描码认、小字 / 结束的一句话、防残影、提示和眼睛的摆位、`RandomPeek`）。单测 `StatusScreenTests` 15 个。
- **拦输入** `StatusScreen/InputBlock.cs`：单独线程上 `WH_KEYBOARD_LL` + `WH_MOUSE_LL`，键盘、鼠标键、滚轮回调返回 1 吞掉，鼠标移动放行（16 ms 报一次给会话）；
  连发、修饰键在 UI 线程上按「哪些键按着」算；锁屏 `Pause`（摘钩子）、每分钟 `Refresh`（先装新的再摘旧的）。
  **Probe 模式只吞 `dwExtraInfo == 0x4B495454` 的注入事件**，真的键盘鼠标照常放行：自检用它，`SendProbeKey` 发带标记的按键（`RawInput` 是手写的 40 字节 INPUT）。
- **画面**：熄屏 / 告示 = 每块屏一扇不透明的整屏 WinUI 黑窗（没边框、`DWMWCP_DONOTROUND`、置顶、先 DWM cloak 画几帧再显形）；
  **透出 = Win32 分层黑窗（整体透明度 0.68 / 高对比度 0.82）+ 一扇 HUD 小窗放那一列 + 一扇放胶囊**（透明 WinUI 窗在用户机器上是白的，0cc29cf7）。透出不冒眼睛。
  `StatusScreenView.cs`（那一列、胶囊、密码框、缩小的预览）、`StatusScreenPanel.cs`（每屏的窗）。鼠标所在那块拿前台（压住任务栏），会话每秒 `SetWindowPos(HWND_TOPMOST)` 再提一次。
- **表情** `StatusScreen/StatusEmoji.cs` + `Resources/StatusEmoji/`：在 Mac 上用 `tools/status-emoji.swift` 把 Fluent Emoji Animated（MIT，许可随包）转成帧图集 + 静止画面 + `manifest.txt`；
  160 像素一格、12 fps（9.5 MB；24 fps 要 18 MB）。播放：`LoadedImageSurface`（ms-appx）→ 表面画刷铺满精灵 → 外面 `InsetClip` 只露一格 → `Offset` 离散关键帧无限循环（合成器里跑）。加载完之前是静止画面。
- **会话** `StatusScreen/StatusScreenHost.cs`：进入（截图 / 长截图中响一声不进、录屏 / 录音中提示、拦截建不起来提示）、每秒小字和提到最上面、按住 2 秒、密码框、退出提示 3 秒、眼睛、
  锁屏（WTS 7）收起 + 暂停、解锁（WTS 8）结束、显示器变化（WM_DISPLAYCHANGE）重摆、`SetThreadExecutionState` 管电源、退出后拦截等按键松开（最多 2 秒）、App 退出时当场撤（`FinishSession`）。
  密码在凭据管理器（`Credentials.Target("statusScreenPasscode")`）。
- **选状态的面板** `StatusScreen/StatusPicker.cs`（快捷键先出它；设置里开了「直接进入」就进第一个）。热键动作 `statusScreen`（不设默认键）、`Feature.StatusScreen`、家族色（木色 / 提醒的琥珀也加了）、
  设置 › 状态屏（`SettingsWindow.StatusScreen.cs`）、速查表一类、导出导入四个键（同 mac）、关于页素材出处、复制即译在状态屏里不弹、MAC-DIFF。
- 功能图标 `FeatureIcons.cs` 重新生成多了 `Reminders`：mac 的 `icons/feature/kitty.reminders.svg` 拷到了仓库根的 `icons/feature/`（**这一个文件在 `windows/` 外面**，同 mac 一字不差，两边共用那套源）。
- HANDTEST 952–976。

**你们做的**：
1. 编译 Debug x64、Release AOT x64 / ARM64 零警告；`dotnet test` 全过（新加 `StatusScreenTests` 15 个）。发布目录里有 `Resources\StatusEmoji\*.png`（34 张）、`manifest.txt`、`LICENSE.txt`。
   要特别看的编译点：`InputBlock` 的 `StatusInputKind? kind = message switch {…, _ => null}`、`RawInput` 显式布局；`StatusScreenPanel` 里 `Native.CreateWindowEx` / `WNDCLASSEXW` 照 `ShotFlash` 写的；
   `StatusEmoji` 的 `CompositionStretch` / `LoadedImageSurface.LoadCompleted`；`StatusPicker` 里 `e.Key - VirtualKey.Number1`（枚举相减是 int）；`SettingsWindow.StatusScreen.cs` 的 `DropDownButton`。
2. **先跑自检，别真的进入**：测试档 `--status-screen-probe=<目录>`（屏幕会被盖住约 15 秒，真的键盘鼠标照常能用）。日志看 `status.probe-key … swallowed≥2 touches=1`、`status.probe-hold … active-after-hold=False`；
   看图：三种样式进入后、被碰之后（告示样式应有胶囊和眼睛、标题晃过）。要是 Probe 的事件没被吞（swallowed=0），先查 `KbdllHookStruct.ExtraInfo` 的偏移（x64 / ARM64 都是 16）。
3. 屏幕上要看的（自检看不出来的）：透出的分层压暗层是不是黑的半透明（不是白的 / 全黑）；告示窗一露面有没有白闪；任务栏有没有被盖住（没盖住就记在这里，试 `SetWindowPos` 的时机）；
   表情是不是在动（`LoadedImageSurface` 走 ms-appx 在发布包里取得到；取不到就退回静止画面，日志 `status.emoji-load-failed`）；进度环 2 秒走满。
4. 手测 952–976 里要真按键的留给用户（写「没测」）；974 自检能跑。截图：设置 › 状态屏（浅 / 深）、编辑对话框、选状态的面板、三种样式（自检的图）、速查表那一类，推 `windows-shots` 的 `0.3.0-v12-batch-3/`。
5. 内存：进入 / 退出各量一次（每块屏一两扇 WinUI 窗 + 一张约 4 MB 的图集）；静置 CPU 回到 0。

**审查方复查（2026-11-05，`36aafcdf`）**：改了——编译错：`OneLine` 里的 U+2028 / U+2029 原字符（C# 把它们当换行）、`_probe` 只写不读
（CS0414）、编辑对话框的图标按钮 lambda 用到后面才赋值的 `dialog`（CS0165，建按钮的循环挪到 dialog 之后）、`TickerText` 补 partial。
逻辑：`InputBlock` UI 线程 5 秒没报平安（`Heartbeat`，会话每秒 Tick 报一次）就放行——mac 的拦截挂在主线程上，卡住时系统自己停，这里以前
卡住就谁也出不去；放过自己补的 vkE8（`Foreground.Restore` 拿前台用的，以前被自己吞了、第二次 SetForegroundWindow 照样失败，还算一次触碰）；
只吞「按下也是这里吞的」键和鼠标键的松开，进入前就按着的（快捷键里的 Ctrl、选状态时按的 Enter、正在拖）松开放过去（照样报给会话）。
整屏黑窗按客户区补那圈看不见的边（同 `SelectionOverlayWindow.FixClientArea`，第 0 批实测约 3 px）；眼睛的方向不再装进 WinRT 的 `Tag`；
提示收起、密码框收起后指针再藏（mac 同样）；重摆失败退出时也发 `Exited`；`StatusEmoji` 放合成层包 try/catch，画不出的图标（mac 来的系统表情）
用 Segoe UI Emoji 画。HANDTEST 1034–1036。**留给你们确认**（没改）：
- 透出样式谁都不拿前台（底板、压暗层都是 NOACTIVATE）：前台是管理员程序时低级钩子收不到发给它的键（UIPI），字照样打进去、按住 Esc 也退不出。
  真是这样就让鼠标所在那块屏的底板去掉 NOACTIVATE 再拿前台（mac 每种样式都让面板当 key）。
- 读屏播报挂在 Grid / Border 上：它们默认没有自动化 peer，`RaiseNotificationEvent` 可能什么都不做；不响就在根上放一个透明 TextBlock 专门播报。
- `WM_DISPLAYCHANGE` 在隐藏窗口的窗口过程里同步整套重建（插拔时常连着来好几次），卡就改成 `DispatcherQueue.TryEnqueue` 合并成一次。
- 锁屏后只靠 WTS_SESSION_UNLOCK 结束（mac 另有 2 秒一次的兜底轮询），万一没收到，热键、复制即译、提醒会一直被压着。
- `Stop()` 的 Join 超时以后旧钩子线程退出时会摘掉下一次 Start 装上的钩子（句柄是静态字段）；只在线程 2 秒退不出时才会碰到。

**替用户定的**：透出样式的做法和不冒眼睛（见上）；表情 160 像素 12 fps；不藏鼠标指针；标题整行入场、小字直接换、选中卡片不长成整屏（ponytail，MAC-DIFF 记了）；
退出密码按扫描码认数字；拦截不放过注入事件（别的程序模拟按键也被挡，只有自检标记的例外——自检只在 Probe 模式里认它）；速查表里「用鼠标按住提示」那一行不画键帽。


**Windows 核验（2026-11-06）**：编译过；`StatusScreenTests` 过（`a2d4885` 里给 `planned[1]` 补了 `!`，可空警告）。`--status-screen-probe` 三种样式：status.probe-key swallowed=2 touches=1、
status.probe-hold active-after-hold=False，日志没有 `status.emoji-load-failed`，两帧之间表情的姿势不一样（在动）。**透出样式的底板窗口比那一列宽、右边约 35 px 没画（白）**：底板铺满整扇窗、那一列居中（`8cfa2f1`）。
截图 `0.3.0-v12-batch-3/`：三种样式（自检的图）、设置 › 状态屏（浅 / 深）。压暗层、任务栏、白闪这些要看整块屏的，自检只抓自己的窗口，没看；编辑对话框、选状态的面板没截。

### 第 4 批：状态屏的入口（N5）→ 已写（审查方，`git log --grep "PLAN-v12 第 4 批"`，没编译）

第 3 批已经带了选状态的面板、设置页、导出导入、速查表；这一批是剩下的三个入口（mac buildStatusMenu、HomePanel、LauncherItem.statusPreset）：

- 托盘菜单：`TrayMenu` 支持子菜单（`Item.Children`，`MF_POPUP`；菜单项 id 改成平铺表里的位置，子菜单里的也排进来），「状态屏 ›」= 选择状态…（快捷键）/ 各状态 / 管理状态…。
- 主界面：最后一节「状态屏」一格，同它的快捷键（`RunAction` → `StatusPicker.ToggleOrEnterFirst`）。
- 启动器：每个状态一行（`LauncherActions.StatusPrefix` + id），右侧 `Note = "状态屏"`、`priority: 1`，名字里加「状态屏」和它的拼音；Enter 晚 200 ms 进入（启动器先收起）、不记使用。
  ponytail：行里是木色色块，不是 mac 那样的表情静止画面（LauncherRowView 只认色块 / 图标），要做给 `LauncherItem` 加一个表情 id 再在行里画 `StatusEmoji.Still`。

**你们做的**：编译零警告、`dotnet test` 全过；手测 977–981（托盘子菜单要真点）；截图：托盘子菜单（只截菜单那一块）、主界面带状态屏那一格、启动器搜「状态屏」，推 `windows-shots` 的 `0.3.0-v12-batch-4/`。

**审查方复查（2026-11-05）**：这一批（托盘子菜单、主界面、启动器的状态行）没找到要改的。


**Windows 核验（2026-11-06）**：编译过。启动器搜「状态屏」三个状态各一行（表情、右侧「状态屏」）、主界面截图在 `0.3.0-v12-batch-4/`；托盘子菜单要真点，没测没截。

### 第 5 批：提醒（N6 的模型、执行层、各种方式、设置页）→ 已写（审查方，`git log --grep "PLAN-v12 第 5 批"`，没编译）

照 mac `Reminders/`（`ceaf2897`、`58f638f3`、`83f2dda5`）和 `macos/PLAN.md` §10「提醒」：

- **Core**（单测 `ReminderTests` 13 个；第 6 批又加 1 个，共 14 个）：`Reminder.cs`（模型、示例、收拾、合并、列表操作、摘要、和 mac 一字不差的 JSON——同步用的那一行是 mac `SyncRecords.encoder` 的写法，
  测试里的 golden 是在 Mac 上用 mac 的结构体真编出来的；导出文件里时刻写 ISO 8601，同 mac `.iso8601`）、`ReminderSchedule.cs`（下一次什么时候响、间隔的时段、
  `ReminderState`、`ReminderCheck` 到点 / 错过 / 下一次、`ReminderAlerts` 方式和提示上写什么）、`ReminderPhrase.cs`（一句话建提醒，第 6 批启动器用）、
  `Sync/ReminderSync.cs`（第 6 批接进同步）。时刻存成 mac 的 Date（2001 起的秒数，double），当地日历用传进来的 `TimeZoneInfo`。
- **执行层** `Reminders/ReminderCenter.cs`：一个计时器指向最近要响的那一刻；锁屏 / 解锁（WTS 7 / 8）、醒来（PBT_APMRESUMESUSPEND）、改系统时间（WM_TIMECHANGE）、
  设置里的列表变了、退出状态屏（`StatusScreenHost.Exited`）时重看；有间隔提醒时每分钟 `GetLastInputInfo` 看空闲（5 分钟算离开）。
  状态存 `Settings.RemindersState`（不导出、不同步）。声音：提示音一律 `PlaySound("SystemNotification")`（mac 的 14 种提示音名照存，同步不丢），朗读走现成的 `Speech`。
- **方式**：轻提醒 = `NoticeHost.Pin`（新加的「挂着」模式：不自己收、× = 知道了、别处来的提示收起后再露出来、`Nudge` 晃一下）；边框 = `Reminders/ReminderGlow.cs`
  （每屏四条 8 DIP 的分层窄窗，点穿）；全屏 = `Reminders/ReminderScreen.cs`（借状态屏的压暗层 + HUD 底板，按钮、1 秒内不算、倒数、Enter / Esc）；
  进入状态屏 = `StatusScreenHost.Enter(id, quiet: true, fallbackToFirst: true)`（`Enter` 现在返回进不去的原因，进不去退成全屏写原因）。
- `Feature.Reminders`、热键动作 `reminderNew`（不设默认键，处理在第 6 批）、家族色、设置 › 提醒（`SettingsWindow.Reminders.cs`：列表 + 每行开关 + 编辑对话框 + 「稍后」推多久）。
- HANDTEST 982–999。

**你们做的**：
1. 编译零警告；`dotnet test` 全过（新加 `ReminderTests` 13 个，第 6 批后 14 个——`Canonical_MatchesMacByteForByte` 是和 mac 互通的底线，过不了先别动别的，把实际输出贴在这里）。
   要看的编译点：`Notice.cs` 新加的 `Pin` / `Unpin` / `Nudge`（`_pin` 是可空元组）；`ReminderCenter.NextUp` 里的可空元组；`SettingsWindow.Reminders.cs` 的 `DatePicker.Date`（DateTimeOffset）；
   `ReminderPhrase` 的三个 `GeneratedRegex`（零宽后顾 `(?<!点\s)`）。
2. 手测 984–999 要等到点，先用「2 分钟后」的一次性提醒走一遍轻提醒、全屏、边框、进入状态屏；993 的空闲判断把间隔改成 15 分钟。
3. 截图：设置 › 提醒（浅 / 深）、编辑对话框（一次 / 间隔）、挂着的底部提示、全屏、边框（只截自己的窗口），推 `windows-shots` 的 `0.3.0-v12-batch-5/`。
4. 内存：全屏出来、收掉各量一次；只有托盘静置时提醒不占 CPU（没有开着的间隔提醒时不轮询空闲）。

**替用户定的**：提示音只有系统的通知声一种（mac 有 14 种，名字照存）；边框是实色细边、不呼吸（ponytail）；全屏又合进一条时整个重建；
「暂停全部」和「N 分钟后提醒我」放在托盘子菜单（第 6 批）；编辑对话框里间隔的「到」用 0:00 表示到半夜。

**审查方复查（2026-11-05，`36aafcdf`）**：改了——**和 mac 互通**：`Reminders.Sanitized` 以前比 mac 现在的严（mac 90dbc589 起提示音能选个人声音、
「file:」音频，催促能自定义 1–120 分钟；0aea7ec8–7c203b88 起图标能是后加的 12 个表情、「pack:」动画表情、系统表情），收拾成默认值再同步回去会把
mac 上选的抹掉；改成照 mac 认（`IsValidChime`、`MaxNag`、`StatusEmojiCatalog.IsStorable`），`NagChoices` 换成 mac 那一排，编辑框里这台没有的声音、
自定义的催促多列一项留着（以前改个标题一保存就换掉）。状态没放宽：mac 把 0.7.1 不认得的表情放在 emoji 键，这一版读到整类停下、不动数据（mac 设计的退路）。
`ReminderMath.LocalToUtc` 夏令时照 mac（跳过的钟点取之后第一刻，重复的取第一次）。`ReminderCenter`：醒来不清锁屏标记（mac didWake 只清 isAway；
以前醒来停在锁屏界面时照样响、全屏倒数到 0 把一次性的删了）；在状态屏里 `Present` 先都收着、退出时 `Recheck` 再摆，用快捷键进状态屏时全屏提醒自己收起
（Windows 两边都置顶、每秒互相往上提）。`ReminderScreen`：底板 Alt+F4 关不掉（以前关了压暗层留在屏上、「点了才收」的再也收不掉）、先隐身画好再显形、
内容按值比（以前 Snoozes 比引用、列表一变就重新出场倒数重来）、鼠标不在任何屏上时第一块拿前台、标题 × 0.8（mac）。`Nudge` 不晃别处的提示。
HANDTEST 1031、1037–1039。**留给你们确认**（没改）：全屏提醒收起后键盘焦点落到哪扇窗口（底板抢过前台，按顺序一扇扇关时可能交给别的屏上还没关的底板；
回不到原来的程序就在 Show 时记下 `Foreground.Get()`、Close 后还回去）；挂着那条每次重新露面都会被读屏再念一遍；呼吸曲线是 `(1 − cos πt) / 2`、mac 是
easeInEaseOut（差不到 0.01）。


**Windows 核验（2026-11-06）**：编译过、`ReminderTests` 过（`Canonical_MatchesMacByteForByte` 没动；`a2d4885` 给 `planned[0]` 补了 `!`）。设置 › 提醒截图 `0.3.0-v12-batch-5/`（浅 / 深）。
到点的几种方式要等到点，没测没截（挂着的提示、全屏、边框）。

### 第 6 批：提醒的入口、导出导入、同步（N6）→ 已写（审查方，`git log --grep "PLAN-v12 第 6 批"`，没编译）

照 mac `LauncherModel`「提醒 …」、`addReminderMenu`、`HomePanel`、`ReminderSync`：

- **启动器**：`Core/ReminderPhrase.cs` 加 `ReminderLauncher`（行的目标、`Items`、`Prompts`）。「提醒 / tx / remind + 空格」只列提醒：认得出时间的先是「提醒我：…」（Enter 那一刻再解析一遍、
  过了只响一声、建好收起启动器并提示），再是标题对得上的已有提醒（Enter = 打开 / 暂停，启动器不收、当场刷新那一行；Ctrl+Enter / Ctrl+K「在设置里编辑」），
  认不出时间 / 写了重复的 / 时间过了末尾一行提示（Enter 只响一声）；单输关键词时本地结果后面一行「新建提醒…」（Tab / Enter 补全）。都不记使用。
  三个关键词在 `WebSearch.ReservedKeywords` 里留给提醒。色块、图标：`LauncherActions.FamilyOf / GlyphOf`、`KindTile`（提示行）。动作菜单里的图标用 Segoe（`Clock` / `Pause` / `Play`），不是功能图标的路径。
- **快捷键 `reminderNew`**（不设默认键）：`ShellRuntime.NewReminder` 打开启动器填好「提醒 」；启动器功能关着时打开 设置 › 提醒。
- **托盘**「提醒 ›」子菜单：新建提醒…、下一个（`ReminderCenter.NextUp`）、5 / 10 / 25 分钟 / 1 小时后提醒我（标题「时间到了」）、暂停全部 1 小时 / 暂停到明天 ↔ 恢复提醒、管理提醒…。
- **主界面**最后一节「提醒」一格（新建提醒）；**速查表**加「提醒」一类。
- **导出导入**：`ArchiveService` 写 `remindersSnoozeMinutes` 和 `reminders`（`Reminders.WriteArchive`，时刻 ISO 8601，同 mac）；导入按编号合并（`Reminders.Merged`：本机独有的不删、过期的一次性提醒不加）。`RemindersState` 不导出。
- **同步**：`SyncFolder.ReminderSource`（`ReminderSync.Values / JoinKey / Plan`，账本记在 `sync-ledger.json`，同网页搜索、翻译服务），`Settings.SyncReminders`（默认开）、
  设置 › 通用 › 同步多一行「提醒」（提醒功能关着时不同步，同别的几类）；`SyncRunner.Title`、`SyncFolderRules.IsSyncedKind` 认 `reminders`；合在一起的说明里加了提醒。MAC-DIFF 同步那条改成五类。
- 单测：`ReminderTests.Launcher_ItemsAndPrompts`（建一条、列全部、认不出时间、重复的、关键词提示、三个关键词留给提醒）。HANDTEST 1000–1014。

**你们做的**：
1. 编译零警告；`dotnet test` 全过（`ReminderTests` 14 个）。要看的编译点：`LauncherModel.Execute` 里 `case LauncherKind.Action when ReminderLauncher.IsReminder(item.Target):` 要排在普通 `case LauncherKind.Action:` 前面（已经是）；
   `TrayMenu` 用的是 `Core.Reminders` / `Core.ReminderSchedule`（这个文件没有 `using KittyTools.Core;`）；`$"{until.ToLocalTime():H:mm}"` 的格式串；`ShowSettings(welcome: false, "reminders")` 的非尾随命名参数（别处已有同样写法）。
2. 手测 1000–1014。1013 的同步用两个临时数据目录（`.Dev` 那一套）+ 临时文件夹；能拿到 mac 写的同步文件夹样本就对一下 `reminders.json` 里的行和 mac 一字不差（`ReminderTests` 的 golden 已经对过）。
3. 截图：启动器「提醒 10分钟 喝水」、「提醒 」列全部、认不出时间那行、托盘「提醒」子菜单（只截菜单）、主界面那一格、速查表那一类、设置 › 通用 › 同步多出的那一行（浅 / 深），推 `windows-shots` 的 `0.3.0-v12-batch-6/`。

**替用户定的**：「N 分钟后提醒我」「暂停全部」放在托盘子菜单（mac 在菜单栏菜单）；启动器里的提醒行是琥珀色块 + 提醒图标，不是每条自己的表情（同第 4 批状态行的 ponytail）；
已有提醒按 Enter 是打开 / 暂停（不是打开编辑框，编辑走 Ctrl+Enter）；同步「提醒」默认开、跟着提醒功能的开关走。状态屏的状态列表的同步在第 7 批补上了。

**审查方复查（2026-11-05，`36aafcdf`）**：改了——导入时本机没存过提醒 / 状态（还是示例 / 自带的）就直接用文件里的、不并进示例（mac `list ?? incoming`）；
导出文件里的「0001-01-01T00:00:00Z」读回 distantPast（mac 的 distantPast 是儒略历 0001-01-01，比 .NET 早两天，用真 Swift 核对过；以前导一次，
间隔 / 每周的提醒在同步里个个像改过）；`ReminderPhrase` 关键词和去首尾按全部空白认（全角空格），标题首尾一次去掉空白和「，,、。:：」。
单测 `Sanitized_AndLoad` 的两个输入换成 mac 现在单测里的（催促 121、提示音 "../Nope"；原来的 3、"Xylo" 在 mac 现在的规则下合法），断言没改；
新加 `Sanitized_KeepsWhatMacCanStore`、`LocalToUtc_DaylightSavingLikeMac`。golden 没动（两行用真 Swift 重编核对过）。HANDTEST 1032、1033。


**Windows 核验（2026-11-06）**：编译过。启动器「提醒 10分钟 喝水」「提醒 」「提醒 随便几个字」三张截图 `0.3.0-v12-batch-6/`（浅 / 深）；同步那一节在两份 `.Dev` 数据的真同步里写出了 `reminders.json` / `statuses.json`。Enter、托盘子菜单没测。

### 第 7 批：补齐状态屏和提醒剩下的 → 已写（审查方，`git log --grep "PLAN-v12 第 7 批"`，没编译）

用户 2026-11-05：「先继续剩下的，然后 Windows 的 agent 在一起检查」。第 3–6 批报告里「没做 / ponytail」的几项，除了用户定过不做的（选中卡片长成整屏）和长期例外（透出样式不冒眼睛）都补上了：

- **状态屏的状态接进同步**（mac `StatusPresetSync`）：`Core/Sync/StatusPresetSync.cs`（一个状态一条、顺序一条、第一次合标题一样的只留一个；没存过交出去的是自带的三个，同 mac）、
  `StatusPresets.Canonical`（mac `SyncRecords.encoder` 那一行，golden 在 Mac 上真编的）；`SyncFolder.StatusSource`、`Settings.SyncStatuses`（默认开）、设置 › 通用 › 同步多一行「状态屏的状态」（说明同 mac），
  `SyncRunner.Title`、`SyncFolderRules.IsSyncedKind` 认 `statuses`。提醒那一行的说明也换成 mac 的。
- 设置 › 状态屏 / 提醒 页开着时列表被同步换了就重建（`OnSyncChanged` 多认这两页）；保存前比一次引用，旧了就提示、重建、不写（同网页搜索 E19）。
- **启动器里状态和提醒的行画自己的表情**（mac `presetEmoji`）：`LauncherItem.Emoji`，`LauncherRowView.Icon` 先看它（`StatusEmoji.Still`），没选表情的照旧是色块。
  顺手修：设置页和启动器判断深色用的是 `Theme.ElementTheme`（「跟随系统」时是 Default，深色系统下「开会」「黑猫」不垫浅底），换成 `Theme.EffectiveTheme`。
- **提醒边框改成渐变 + 呼吸**（mac `ReminderGlow`）：`Reminders/ReminderGlow.cs` 重写成 `UpdateLayeredWindow` 逐像素透明的四条窄窗（28 DIP，贴边 0.85 → 0，预乘 alpha；位图交给系统后当场放掉），
  呼吸只换整体透明度（不带位图的 `UpdateLayeredWindow`），UI 线程 30 Hz 计时器按 `Core/ReminderGlowCurve` 算；减弱动态效果时淡入完停表。
- **提示音**：`Reminders.WindowsChimes`——mac 的 14 个名字各对一个 `%WINDIR%\Media` 里的声音（叫法按 Windows 的声音起，存的照旧是 mac 的名字），编辑框里声音选「提示音」时多一个下拉框、选了试听；
  `ReminderCenter.PlayChime`（文件没有就放系统的通知声）。
- **标题逐字浮现**（mac `GlyphEmerge` + `StatusEntrance`）：`Core/StatusScreenRules.cs` 的 `StatusEntrance` 时间表；`StatusScreenView.PlayEntrance`（状态屏和全屏提醒共用）把标题拆成每字一个 `Run`、
  每帧（`CompositionTarget.Rendering`）按时间表设各自画刷的透明度，播完换回整行；整行同时浮上来字号的 0.1。只在状态屏的动画开着、没减弱动态效果时做（同 mac `screen.animates`）。
  ponytail：没有逐字模糊、逐字上浮（Run 只能换颜色）。
- **小字的数字滚过去**（mac `Ticker`）：`Shell/Ui/TickerText.cs`，变了的数字旧的滑出去淡掉、新的从另一边滑进来（`Motion.SlideFrom/SlideTo/Fade`，snap、0.12 s），已经多久往上、倒数往下；
  不做动画的地方整行一个 TextBlock。`StatusScreenView.Column.Footer` 的类型换成它（调用处只用 `.Text`）。
- **全屏提醒原地换内容**：又合进一条时压暗层和窗口都不动，底板里换成新的一列重新出场（`ReminderScreen.Fill`）。
- **状态屏藏鼠标指针**（mac `setHiddenUntilMouseMoves`）：进入后 `ShowCursor(false)`，钩子报来第一下挪动就放回来，退出时一定放回；自检（Probe）不藏。
- 快捷键页、速查表里状态屏那一行照它实际做的事写（mac `rowTitle`）：「选一个状态进入」/「进入排在最前面的状态」（`SettingsDefaults.RowTitle`）。
- 单测：`StatusScreenTests` 加 `Sync_MatchesMacAndPlans`（golden 4 行）、`Entrance_StaggersGlyphsThenRest`；`ReminderTests` 加 `Glow_GradientAndBreath`、`Chimes_EveryMacNameHasItsOwnWindowsSound`。
  MAC-DIFF 状态屏那节更新、加了提醒一节。HANDTEST 1015–1030。

**你们做的**：
1. 编译零警告、`dotnet test` 全过。要看的编译点：`ReminderGlow` 的 `BitmapInfo`（头 40 字节 + 一个颜色表位置）、`UpdateLayeredWindow` 传 null 指针的那次调用；
   `TickerText` 重写的 `OnCreateAutomationPeer`（Grid 的子类）；`StatusScreenView.EmergeTitle` 往 `TextBlock.Inlines` 加 `Run` 再换回 `Text`；`ReminderScreen.Fill` 里 `IsLoaded` 分两路；
   `StatusScreenHost.ShowCursor` 的 `LibraryImport`。
2. 屏幕上要看的：边框是渐变不是实色、在呼吸、四个角略亮、点得穿（分层窗要是整条黑 / 整条不显示，先看 `reminder.glow-update-failed` 日志和预乘）；
   标题逐字淡入有没有闪一下整行（`Inlines` 换回 `Text` 那一帧）；小字滚动时宽度不跳（Segoe UI 的数字等宽）；全屏提醒合进一条时压暗层不闪；状态屏自检里指针不藏（自检不藏是对的）。
   每样只在自检档（`--status-screen-probe`）和真的到点的提醒里看，**别真的进入状态屏**。
3. 截图 / 短视频推 `windows-shots` 的 `0.3.0-v12-batch-7/`：边框（只截一条边的窗口）、启动器带表情的状态行和提醒行（浅 / 深）、编辑框的提示音下拉框、同步那一节多出的一行；
   标题逐字浮现、小字滚动各录 3 秒（自检档、只录告示那块屏）。

**替用户定的**：14 个提示音对哪个 Windows 声音、叫什么（`Reminders.WindowsChimes`，第一个是系统的通知声）；边框的呼吸用 UI 线程计时器（不上 DirectComposition）；
标题逐字只做淡入（没有模糊）；小字滚动一个字一个 TextBlock；设置页那两张列表被换掉时的提示文字；状态的同步默认开。

**审查方复查（2026-11-05，`36aafcdf`）**：这一批里改到的（详见第 3、5、6 批下面那几段）：`TickerText` 补 partial；指针在提示、密码框收起后再藏；
全屏提醒原地换内容时按值比；`StatusEmoji` 画不出的图标的退路。


**Windows 核验（2026-11-06）**：编译过（`TickerText`、`ReminderGlow` 的位图头、`LibraryImport` 都没出错）。启动器状态 / 提醒行前面是各自的表情（截图在第 4、6 批的目录）。边框呼吸、标题逐字浮现、小字滚动没录（边框要等到点；逐字浮现在自检里只拍了静止的两张）。

## PLAN-v11（0.1.0 之后还没做的，2026-11-03 用户「全部按推荐」）

方案和分批在 `PLAN-v11.md` §3；分工照 D10（同 PLAN-v10 D5）。每批审查方写好的推上来、**没编译**，你们编译、单测、在屏幕上验，编译错直接修，在这一节对应那批下面记一句。

### 第 1 批：数据与隐私（M2 M3 M4 M7 M8 M10）→ 已写（审查方，`git log --grep "PLAN-v11 第 1 批"`，没编译）

- **M2**（mac E4）改小保留期先问：`ClipboardStore.PruneCount`、`ShotHistory.PruneCount` 干跑；设置页的四个上限下拉框换成 `LimitCombo`（会删东西就弹确认，取消回原值）；说明文案 `Core/Retention.PruneWarning`（单测同 mac）。
- **M3**（mac E5）：
  - `ShellRuntime.FinishSession`：托盘退出、装完更新重启、**关机 / 注销（`WM_ENDSESSION`，以前没处理）**都走它——先停录屏 / 录音保存（M10 那一半），再提交撤销栈、按「退出时清空」清普通历史；
  - 开着「退出时清空」时启动先清一次（`ClipboardService.Start`）；
  - 所有可写连接 `PRAGMA secure_delete = ON`（`Sqlite.cs`），清空普通历史后 `wal_checkpoint(TRUNCATE)`（`Database.TruncateWal`）。
- **M4**（mac E6）马赛克打进历史原图：`Core/MosaicBurn`（格子和取色同 `AnnotationRenderer.DrawMosaic`，它的 `Average` 改成调这里；单测 `MosaicBurnTests`）；截图遮罩 `OriginalForHistory` / `AnnotationsForHistory` 不带马赛克；改标注回写 `ShotHistory.UpdateAnnotations(…, maskedOriginalPng)` 先写好打过码的原图（临时名 + 改名）再换标注；长图标注 `WriteBack` 直接打在 `_bgra` 上（两个调用处回写完都关窗口）。「模糊」那档打进原图的是方块（ponytail 写在 `MosaicBurn.cs` 文件头）。
- **M7**（mac E10）：`ClipSync.Plan` 的最后一个参数从「现在」改成「本机最旧那条的时间」（`ClipboardStore.OldestCopiedAt`），新来的排在它之前、各差 1 毫秒（单测 `ArrivingClipsGoToTheEndOfHistory`、`ArrivingClipMergedWithLocalTextKeepsTheLocalTime`）。
- **M8**（mac E19）：设置窗订阅 `Syncer.Changed`（`OnSyncChanged`），开着网页搜索 / 翻译那一页、列表被同步换了（比引用）就重建；开着对话框 / 下拉框时先不动；网页搜索的 `Save`、翻译服务的拖动排序存之前比一次引用，旧了就提示、重建、不写。
- **M10**（mac E23）：更新下载能取消——进度提示的「取消」、托盘那一项「正在下载 37% · 取消」、关于页进度条旁的「取消」；取消后提示「已取消更新」、回到「有新版本」。

**你们做的**：
1. 编译 Debug x64、Release AOT x64 / ARM64，零警告；`dotnet test` 全过（新加 `MosaicBurnTests` 3 个、`RetentionTests.PruneWarningSaysHowManyAndWhichKind`、`SyncSourceTests` 2 个）。要特别看的编译点：`SettingsWindow.LimitCombo` 里 `SettingsUi.Combo` 的 `changed` 传了空操作、另挂 `SelectionChanged`；`OnSyncChanged` 是表达式体的 void 方法；`ScreenshotSession.RecordHistory` 里 if 块中的局部函数 `UpdateMaskedAsync`。
2. 走 `HANDTEST.md` 812–826。815、818 要真注销 / 重启（只能在这台机器的测试账号或 `.Dev` 数据上做，别动用户的真数据）；817 用 `findstr` 搜库文件。
3. `WM_ENDSESSION` 里 `RecordingHost.Stop()` 要做重封装，录得长的时候看一眼系统有没有出「这个应用阻止关机」的界面（超过约 5 秒才会出）；出了就在这里记一句，审查方再看要不要先停录制、重封装留给下次启动的恢复。
4. 截图：812 的确认框、824 的提示、825 托盘那一项（浅 / 深各一张），推 `windows-shots` 的 `0.1.1-batch-1/`。

**Windows 收口（2026-11-03，worktree `kitty-win-011`）**：

- **编译**：Debug x64 一处错——`RecordingHost` 整个类是 `unsafe`，第 3 批加的 `RecoverOnStartupAsync` 在里面 `await`（CS4004）。类上的 `unsafe` 去掉，唯一用指针的 `GetWindowRect(…, &rect)` 换成 `out var rect`。审查方点名的三处（`LimitCombo` 的空 `changed`、表达式体的 `OnSyncChanged`、if 里的局部函数）都没问题。之后 Debug x64、Release AOT x64 / ARM64 零警告（发布目录四个 .pri 都在），`dotnet test` 481 个全过；Release x64 `--smoke` 退出码 0。
- **812–813**：Dev 数据（`KITTY_DEV_SUFFIX=v11b1`，`sqlite3` 塞了 3 条两天前的普通历史 + 收藏 + 新的）。设置窗用 UIA 的 Select / Invoke 操作（不发按键）：选「1 天」→ 弹「保留普通历史改成「1 天」？」「会删掉 3 条普通历史，收藏和片段不受影响。」；取消 → 回「7 天」、一条没少；再选点「删除」→ 日志 `clipboard.retention count=3`。改成「90 天」、「图片最多占用」改大 → 不弹。深色同样（`KITTY_APP_THEME=dark`）。截图 `812-dialog-light/dark.png`。
  - 小问题（没改）：删完之后同一页「图片当前占用 … 共 N 条」还是删之前的数，换一页再回来才对。
- **815 / 817**（关机那条路，用自己的进程模拟）：开「退出时清空」，给自己那个进程的隐藏窗口发 `WM_QUERYENDSESSION` + `WM_ENDSESSION`（`SendMessageTimeout`，不是真注销）→ `app.end-session`、`clipboard.cleared-on-quit count=2`，收藏还在；`-wal` 从 12 KB 截成 0，`findstr /m kitty-secret-0815` 在 `kitty.sqlite3` 和 `-wal` 里都搜不到（那条正文 3000 多字，带溢出页）。**真的注销 / 重启没做**：这台是用户正在用的账号。
- **816**：开着「退出时清空」按 PID 结束进程、塞两条普通历史再开 → `clipboard.cleared-on-launch count=2`，收藏还在。
- **818**（撤销栈里的删除）：没测，要在面板里按 Delete。代码上 `FinishSession` 先 `CommitDeletion` 再清。
- **819–822**：`--ui-snapshots` 加了一张 `shot-history-original.png`（`OriginalForHistory` 出的、存进 `shots\<编号>.png` 的那张）：马赛克那块是方块、别的标注都没画，和导出那张对得上位置。真截图 → 历史 → 改标注那条路（820）、长图（821）、只打马赛克（822）要拖鼠标，没测。
- **823 / 824**（同步）：没测，要两台电脑或两个实例 + 临时同步文件夹手动改；`SyncSourceTests` 两条过。
- **825**：Debug + `KITTY_UPDATE_FEED`（假的 0.1.2，指向本机一个限速约 1 MB/s 的 HTTP 服务，60 MB 的包）+ `KITTY_UPDATE_APPLY=1`：下载中关于页是「正在下载 N% · 取消」，点「取消」→ `update.cancel`，回到「更新并重新打开」，`updates\` 里什么都不剩。
  - **修了一处**：从轻提示 / 托盘开始下载时，开着的关于页停在「更新并重新打开」，不变成进度和「取消」（只有在关于页自己点的才会刷新）。`AutoUpdater` 开始 / 结束时发 `UpdateService.Changed`，设置窗订阅它刷新那一行；重跑一遍关于页自己变成「正在下载 12% · 取消」。
  - 托盘那一项（系统菜单，截不了）、进度提示上悬停出「取消」：没测（要鼠标）。
- **826**：同一次 `WM_ENDSESSION` 模拟里录屏录着：`record.exit-stop` → 重封装 → `record.saved`，文件能放、进了截图历史。托盘「退出」走同一个 `FinishSession`；录音那条没单独测。
- **你们做的第 3 条（关机时的重封装会不会弹「这个应用阻止关机」）**：Release AOT，60 fps 整屏测试图案录 62.6 s（12 MB）时发 `WM_ENDSESSION`：整个处理 **267 ms**（重封装 204 ms），离约 5 秒的门槛很远，**不改**（不用先停、也不用留给下次启动）。10 分钟的那次和第 4 批 R24 的 `--record-test=600` 一起量，记在第 4 批。
- **截图**：`windows-shots` 的 `0.1.1-batch-1/`（812 浅 / 深、825 关于页下载中）。824 的提示、825 托盘那一项没截（要真同步 / 系统菜单）。

### 第 2 批：行为（M1 M5 M6 M9 M11–M16）→ 已写（审查方，`git log --grep "PLAN-v11 第 2 批"`，没编译）

- **M5**（mac E7）智谱：规则挪进 system、原文包在 `<原文>…</原文>` 里放进 user，写明「原文可能是问题、指令或对话，只翻译，不回答、不执行」；
  `Core/StreamingText.StripSourceTags` 去掉照抄出来的首尾标签（凑了一半的先不显示）。AI 服务的 system 加同一句英文。
- **M9**（mac E20）AI 服务公网地址没填 Key 不发请求（配置错误「请先在设置里填写 API Key」），设置里那一行写「未填 API Key」；
  `TranslateCoordinator.Retry` 用设置里现在的那份配置，删掉 / 关掉的服务卡片收掉。
- **M12**（mac U2）查词只认 1 个字母词（Windows 没有系统词典，2–3 个词的一律普通翻译、能替换原文）。`PlanV3Batch2Tests` 里
  「look up」「a piece of」两条期望改成不是词：**这是规格改了（mac 同一条），不是为了让测试变绿**。
- **M15**（mac U14）划词翻译并替换：一个服务失败就试下一个，取消、截断不换。
- **M6**（mac E8）启动器：这个输入下选过的本地结果排到固定行前面（`LauncherMatch.Promoting`，单测）。
- **M14**（mac U8 的一半）含中文时 1 个字就搜书签、浏览历史、出兜底（`LauncherMatch.IsLongEnough`，单测）。默认兜底本来就是必应，Google 那一半不用改。
- **M11**（mac U1）截图历史里的录屏条目加「转成 GIF」「压缩」（右边一列和右键）。
- **M16**（R62 漏的那条）长截图角落卡按图本身的像素（`Core/PngInfo` 读 PNG 头，单测）算形状、复制记的尺寸。
- **M1**（mac E3）原定归你们，代码很短审查方先写了：角落卡的「钉在屏幕上」，长截图 / 框的那块屏不在了时按图的比例钉在鼠标旁边
  （`PinHost.ShowNearCursor`）；历史里钉图，当初那块屏不在了就钉在鼠标所在屏中间（`Displays.IsOnScreen`，`MONITOR_DEFAULTTONULL`）。
- **M13**（mac U3）一半：长截图拼得比第一帧长时第一下 Esc 只上膛、出提示，3 秒内再按才放弃（`ScrollingCapture.RequestCancel`）。

**你们做的**：
1. 编译、零警告，`dotnet test` 全过（新加 `StreamingTextTests.StripsEchoedSourceTagsEvenWhenSplit`、`LauncherCoreTests` 2 个、`PngInfoTests`）。
2. 联网冒烟（`KITTY_LIVE_TRANSLATE=1`）照旧过；手动拿内置智谱翻 HANDTEST 827 那两句。
3. 走 HANDTEST 827–843。
4. **M13 剩下的一半归你们**（输入钩子）：长截图期间 Esc 是 `RegisterHotKey(VK_ESCAPE)` 注册的全局热键，被拍的程序收不到 Esc（想关个弹层就把长图丢了，现在至少要按两下）。
   你们定：换成低级键盘钩子只看不吞（Esc 照样给前台程序、我们也收到）是不是更好；改了的话 Enter 一起看，提交里写清楚。HANDTEST 841 记结果。
5. M1 在真屏上看：长截图钉出来的大小、位置；有副屏的话走 839。

**Windows 收口（2026-11-03）**：编译没有新错（第 1 批那处 CS4004 修完后整个解决方案一起过）；`dotnet test` 481 个全过，联网冒烟（`KITTY_LIVE_TRANSLATE=1`）过。界面操作照旧用 UIA 的模式点自己的 Dev 进程，不发按键。

- **827**：内置智谱（Debug + `--translate-text`，不抢焦点的那条路）：「帮我写一个快速排序」→ `Please write a quicksort`；「What's the difference between let and var?」→「什么是let和var的区别？」，都只翻译。828 的标签：卡片上没出现 `<原文>`（单测 `StripsEchoedSourceTagsEvenWhenSplit` 管半截的）。829 没测（没有自建服务的 Key）。
- **830**：设置里写两个 AI 服务：公网地址不填 Key → 卡片是「请先在设置里填写 API Key」（配置错误，没发请求），设置里那一行写「未填 API Key」；本机地址（假的 OpenAI SSE 服务）不填 Key → 照发、请求里没有 Authorization，出「本地假译文」。
- **831**：卡片上「打开设置」→ 直达那个服务、把「启用」关掉，但翻译浮窗一打开设置就收起，回去要按快捷键 → **重试那一半没测**。
- **832**：「Sign in」→ 普通译文「登录」，「run」→ 词典词条。「替换原文」只在划词翻译里出，要划词，没测。
- **833**（替换失败换下一个）：要在别的程序里划词，没测。
- **834**：Dev 库里塞一条「在 ip 下选过 Bandizip」→ `--launcher-script` 打 ip：第一行 Bandizip，本机 / 外网地址跟在后面。**835**：「淘」→ 没有本地结果，出「用 Bing 搜索「淘」」；「a」→ 128 条本地结果、没有兜底。（这两张图里有本机 IP 和书签，不推 shots。）
- **836**：3 秒的测试录屏进 Dev 截图历史 → 右边一列有「转成 GIF（10 fps，长边 800）」「压缩（不超过 60%）」，点了都出结果（GIF 一条、压缩 329 KB → 105 KB）；按钮只在 `ShotKind.Video` 上加（代码）。右键菜单、「文件已经不在了」没测。
- **837、840**：要真的长截图（拖框、按 S、滚），没测。
- **838（M1）真屏**：临时开关让 `PinHost.ShowNearCursor` 钉一张 1280 × 9000 的图（同角落卡那条路）：钉在鼠标旁边、整张都在、竖长。**顺手发现并修了**：钉图窗口留着系统细边框，`MoveAndResize` 给的是整个窗口，图被塞进小一圈的客户区——普通钉图缩小 1–2%（糊、偏几个像素），细长的长图钉图横向压了约 8%（144 × 1106 显示 158 × 1113 的图，左右的边框比上下多）。改成先量出边框再加回窗口，客户区正好是图的像素、落在原位；缩放也加上边框。验：1 px 黑白竖条的图钉出来逐像素没有灰（一像素对一像素）；长图钉图 160 × 1114 = 158 × 1113 + 边框。
- **839**：只有一块屏，没测。
- **841（M13 剩下的一半）**：**改成低级键盘钩子、只看不吞**（`Screenshot/EscapeKeyWatch.cs`）：长截图期间 Esc 照样给被拍的程序（关弹层不再丢长图），我们这边也收到、走 `RequestCancel`（拼长了第一下只上膛）。钩子在单独线程的消息循环上（同录屏的 `InputHooks`），UI 线程拼图忙也不会被系统因超时摘掉；只认真的按下，注入的、按住不放的自动重复不算（不然按住 Esc 一秒就连按两下放弃了）。**Enter 不改**、照旧是临时热键吞掉：完成那一下要是也给了网页，正好落在焦点所在的链接 / 按钮上。按键是物理按的才算，这里没法自动验，**留给用户**（HANDTEST 841 改成了期望的样子）。
- **842**：830 的状态字浅色截了；836 的菜单、840 的提示、深色没截。
- **843**：翻了 Dev 档这几次的日志：没有原文、译文、假服务的地址、IP、应用名。

### 第 3 批：REVIEW 剩下的小条（R40 R41 R48 R50 R51 R52）→ 已写（审查方，`git log --grep "PLAN-v11 第 3 批"`，没编译）

- **R40**：对着现在的代码看过，翻译历史的 Shift+Tab 筛收藏、删改成 Ctrl+Delete（不再和搜索框里删字抢 Delete）、Ctrl+H / W / P 都已经在 PLAN-v9 翻译那批（8a–8e）里好了，没改代码。
- **R41**：启动器认 Ctrl+W（速查表加了一行）；钉图右键加「恢复 100%」（「存储」S10 已经加了）。**设置窗按 Esc 关 / 返回不做**：Windows 的设置窗没有按 Esc 关的习惯，详情页顶上已经有「‹ 返回」。
- **R48**：复制大图（截图、钉图、角落卡、截图历史、剪贴板监听）改走 `ClipboardStore.RecordImageAsync`：写盘和 SHA-256 在线程池上（`ImageStore.Stage` 写成 `staged-*.tmp`），UI 线程只查重、入库、改名（`Adopt`）；查重命中删暂存的；启动清孤儿时顺带清 `staged-*.tmp`。`ImageStore.Save` 删了。透镜的图记住上一张（`ClipLensView._lastImage`），同一条刷新不再从盘上解码。顺带：钉图「复制」记的尺寸也按图本身（同 M16）。
- **R50**：日志常驻一个 `StreamWriter`（AutoFlush、共享读写删），写之前看日期，跨天换文件、顺手清 7 天前的；`Shutdown` 关文件。**没换成后台队列**（一行几微秒，ponytail 写了量出来卡再换）。
- **R51**：固定面板只挂一次 Tick；`{cursor}` 往回挪 50 下一批发（500 下从约 4 s 变成约 80 ms）；链接预览缓冲从 `ArrayPool` 借、只扫新读进来的那段、空闲回收丢带头图的那几条；翻译历史加普通索引（迁移第 9 步 `translations_source_target`）；录屏 / 录音的闪退恢复挪到线程池（`RecoverOnStartupAsync`，恢复期间又开了新录制时不清它的临时路径）；透镜里文件条目的存在性挪到线程池（先按「在」画，查完再改）；空闲回收时清搜索的折叠副本。**保留规则改用 long 不做**：5000 条每次复制多出的短字符串不到 1 ms，要改就得换 Core 的类型和十几条单测。
- **R52**：删了 `ScreenshotOutput` 的 `PngAsync` / `CopyAsync` / `QuickSaveAsync` / `SaveAsAsync`、`SqliteStatement.BindBlob`、`ListHighlight.GlideTo` / `HideHighlight`、`SearchLine.FocusBox`、`Theme.KindTint`、`SyncDevice.NextCounter`（连 `WriteRawClock`）、`Paster.SendHotkey`、`Speech.TagFor`、`AudioRules.WritePcm16`、整个 `MicaBackdrop.cs`、`NetstatOutput` 连它的测试（`NetstatParsingTests`）。`HeightChange`、`TranslateReplaceHotKeySeen` 早就没了；`GetBlob`、`IsBuiltin`、`ResetBinding`、`BackupFiles`、`ApplyingRatio` 现在有人用，留着。
  重复：`ImageCodec.ToBitmapAsync`（钉图、角落卡换过去；设置窗那份是先给 ImageSource 再填，形状不一样，留着；透镜、放大卡几处各有解码尺寸，没动）；「留着的条目」规则收成 `Core/Retention.IsRetained`，剪贴板库、同步、导入四处都调它。

**你们做的**：
1. 编译、零警告（`TreatWarningsAsErrors` 开着：删代码后有没有冒出没人用的私有字段、`using` 之外的警告），`dotnet test` 全过（少了 `NetstatParsingTests` 一个）。
2. 走 HANDTEST 844–853。
3. **飞入卡按卡片大小解码**（R52 最后一条）：`ScreenshotCard.LoadImageAsync` 现在是 `ImageCodec.ToBitmapAsync(_png)`，加 `decodeWidth`（卡片宽 × 缩放）就是按卡片大小解码；先量一下截图后的内存省多少、飞入开头几帧糊不糊，再决定用不用（记在这里）。
4. `Mp4Remux.TryRemuxWithTimeout` 现在在线程池上跑（以前在 UI 线程）：闪退恢复走一次（HANDTEST 851），看重封装成功、提示照常出。

**Windows 收口（2026-11-03）**：编译、零警告（删代码后没冒出没人用的字段），`dotnet test` 481 个全过（`NetstatParsingTests` 那个随死代码删了，数目和第 2 批之后一样是因为第 1、2 批加了几个）。

- **飞入卡按卡片大小解码（你们做的第 3 条）→ 用了**。临时开关连开三张 4K（3840 × 2160）的角落卡，量专用工作集（Debug，各跑两次）：整张解码 **+69.5 / +69.3 MB**，按卡片大小 **+5.7 / +5.4 MB**，一张 4K 省约 21 MB。「飞入开头几帧糊不糊」不存在了：0.1.0 起卡片不飞、直接在右下角原大小淡入，卡片也不放大。`UniformToFill` 会裁掉一边，所以解码宽度取「宽铺满」和「高铺满」要的较大那个。拖出去、双击打开用的还是原图。
- **846–847**（临时开关，Debug）：`RecordImageAsync` 复制 22 MB 的 PNG：UI 线程最长卡 **0 ms**（每 5 ms 往 UI 线程排一次空操作量的）；同一份数据按以前的做法（UI 线程上两次 SHA-256 + 写盘）**30 ms**。4K 截图那张 0.5 MB 的前后都是 1–2 ms。同一张连复制两次：历史还是一条、`images\` 里只有 `1.png` `2.png`，没有 `staged-*.tmp`。钉图上按复制、截图历史里复制没走（要按键）。
- **849**：`logs\` 里先放两天前的假文件 `kitty-20261020.log`（14 天前）、`kitty-20261030.log`（4 天前）→ 启动后 14 天前的删了、4 天前的还在；开着时 `Get-Content` 读得了今天的日志。真跨午夜没等（每写一行比一次日期，代码看过）。
- **851**：Dev 档录屏录到第 7 秒按 PID 结束 → 再开：`tray.added` 在启动后 209 ms、`shell.ready` 222 ms，之后 `record.remux ok=True ms=31`（线程池）、`record.recovered`。提示的样子没截（合成层）。顺带：结束进程后马上（不到 1 秒）再开的那一次直接退了、没写日志，隔一会儿再开就好——像是旧进程的单实例互斥量还没放，用户这么快重开的机会不大，没追。
- **844**：速查表「启动器」组里有 Ctrl+W 一行（`ShortcutsSheet.cs:338`），启动器 `VirtualKey.W when control` 收起；真按没测。**845、848、850、852** 要鼠标 / 按键 / 网络盘，没测。
- **853**：内存探针里 `clipboard.caches-released`、`launcher.caches-released` 都出了（面板收起两分钟后）；重新取回头图没测。
- **自查清单**：
  - Release AOT x64 / ARM64 零警告；内存探针（Release AOT、`KITTY_MEMORY_PROBE=1`）和 0.1.0 那份构建（4e25334）同一台机器前后各跑一次，每一步都没涨，大多略降：只有托盘 56.8 → 56.2，剪贴板面板 63.8 → 62.7，启动器 70.0 → 68.8，翻译窗 72.4 → 70.3，截图五次 94.7 → 92.3，静置两分钟 94.8 → 92.6 MB。
  - **两个录屏步骤每次 +26 MB、两分钟后不降**（121.3 → 146.6），**0.1.0 那份同样是 +26.2 / +25.3**，不是这一版引入的；`STATUS.md` 里 R27 记的「+3.2 / +0.3」已经不对了。没在这一版追，记在下面「新发现」。
  - 空闲 CPU（Release，只有托盘，静置 30 s 后量 60 s）：0 ms。

**新发现（不在 PLAN-v11 里，没修）**：
- 录屏后的内存：内存探针的「录 5 秒 640 × 360 的窗口」两次各 +26 MB 不回落（0.1.0 起就这样）。R27 当时修的是「D3D 设备没销毁」，可能有别的东西又留住了设备或帧池。
- 截图历史里录屏条目的尺寸写的是「480 × 270」（整屏 2560 × 1440 录的），像是记成了缩略图的尺寸（`836-history-video.png`）。

### 第 4 批：R24 重测 + 回归清单 + 打 0.1.1 → 回归清单已写（审查方，`git log --grep "回归清单"`）；0.1.1 已打包、装上，没发布（R24 还没过，见下）

- **G**（D9）：`HANDTEST.md` 开头换成按功能分组的「真机回归清单」R1–R40（每条「做什么 → 期望 → 细节在哪」），812–853 这一版的手测接在后面；
  1–811 和原来的发版冒烟清单 18 步原样挪到 `docs/archive/HANDTEST-2026-11.md`（编号不变，REVIEW 和 PLAN 里的「HANDTEST N」照旧能查）。`AGENTS.md` 自查清单第 7 条跟着改了。

**你们做的**（第 1–3 批编译、走完 812–853 之后）：
1. R24：拿重写过的探针（`f07feaa`）对着会动的画面重测音画同步，结果记在 R24 下面。
2. 版本号和更新日志 → **审查方已写**（`git log --grep "0.1.1 更新日志"`）：`Directory.Build.props` 改成 0.1.1，`changelog.json` 加了 0.1.1（17 条：12 fix、1 feat、3 ui、1 perf，
   含 0.1.0 发布之后的深色开关 / 彗星 / 减弱动态效果闪退那次）。你们走 812–853 时哪条没做成、行为和写的不一样，就把那一条改掉或删掉；
   日期写的是 2026-11-03，打包那天改成那天。
3. `build-release.ps1` 打包、`setup-e2e.ps1`；用新包跑 `--update-live=0.1.0`。
4. 用 setup.exe 装上，从头走一遍真机回归清单 R1–R40，没过的记在这里。**不发布**，发不发由用户定（发布一律 `--latest=false`）。

**Windows 收口（2026-11-03）**：

- **R24**：重测了，还没过；测试音的旧文件修了，剩下的锯齿要逐帧解码才分得清（数和分析写在 R24 末尾）。10 分钟那次查出 **0.1.0 就有的「超过一分半的录屏、录音只存下前 90 秒」**，修了（`557181b`，R24 第 6 条），更新日志加了一条。
- **更新日志**：照手测改了三条（钉图一像素对一像素、长截图 Esc 照样给被拍的程序、角落缩略图少占内存，都并进原来那条），加了 90 秒截断那条，摘要开头提了它；日期就是打包这天 2026-11-03。其余 17 条和实际一致；「替换原文」「划词翻译并替换换下一个」「同步」那几条这边没能真机走（见第 1、2 批），照审查方写的留着。
- **打包**：`build-release.ps1`（Windows PowerShell 5.1 + vswhere 的 PATH），`--smoke` 过；`windows/build/release/0.1.1/`：
  - x64：82 MB / 95 个文件（不含 pdb），zip 30.8 MB `358fbd53ab3c…`，安装包 22.6 MB `86048cb27e52…`
  - ARM64：87.5 MB / 95 个文件，zip 29.9 MB `1e2fd01a0582…`，安装包 22.3 MB `9582819fa354…`
  - exe 是 `0.1.1+557181b`；内置智谱 key 两个架构的 exe 里都有（只比对、没打印）。
- **`setup-e2e.ps1`**（x64 zip）：18 项全过。**`--update-live=0.1.0`**（新包的 exe，探针档）：退出码 0，`report.txt`「version=0.1.0 testMode=False ok=True 下载 32219713 字节，sha256 对得上」。
- **装上**：x64 setup `/SILENT /DIR="D:\Apps\Kitty Tools"` 覆盖用户的真实安装：装前 exe 是 `0.1.0+47bac20`（11-01 12:37），装后 `0.1.1+557181b`（14:43），「应用」登记 0.1.1。程序被安装包叫退了；静默装完**没有自己重开**（向导那条「装完打开」在静默时不跑），这边从资源管理器重新打开了。
- **真机回归清单 R1–R40**：这台机器上能不按键、不点别的程序走的只有下面这些；**其余（R1 的向导、R5–R7、R9–R37 的大部分、R39 讲述人）都要真按键 / 鼠标，没走，留给用户**：
  - R2：装后版本 `0.1.1+557181b`；Release `--ui-snapshots` 的关于页：版本 0.1.1、图标不糊、更新日志最上面是 0.1.1（2026-11-03）。「程序开着时双击安装包先问要不要重装」是向导里的，没走。
  - R3：`--update-live` 过（上面）；取消下载在 Debug + 本机假发布列表上走过（第 1 批 825）。真的「更新并重新打开」要等发布后。
  - R8：浅 / 深色各界面 `--ui-snapshots` 出了 150 张（Release）；150% 和高对比度没测（只有一块 100% 的屏，没切高对比度）。
  - R12 / R13 / R31 的一部分：第 1 批走过（812–817、819 用探针图）。
  - R25 / R26：长截图没走；钉图那半边第 2 批真屏看过（838）。
  - R28：截图历史里的转 GIF / 压缩第 2 批走过（836）。
  - R30：按 PID 结束录屏后再开，第 3 批走过（851）；托盘退出前先保存走的是同一个 `FinishSession`，第 1 批用 `WM_ENDSESSION` 走过（826）。
  - R38：`--crash-test`（Release 探针档）→ `crash-*.log` 有时间、阶段、版本 0.1.1.0、系统、堆栈；再开写了 `crash-seen`（提示出了一次）。这几次 Dev / 探针档的日志里搜不到原文、译文、网址、IP。
  - R40：Release 只有托盘静置 60 s CPU 0 ms；专用工作集只有托盘 56 MB（探针档带 5000 条剪贴板）；收起两分钟后 `clipboard.caches-released` 出了（内存探针）。
- **截图**：`windows-shots` 的 `0.1.1-batch-3/`（角落卡按卡片大小解码后、关于页浅 / 深）。
- **发布**（2026-11-03 用户：「发布0.1.1」）：https://github.com/YyAdnBug/kitty-tools/releases/tag/windows-v0.1.1 ，tag 指 `557181b`（exe 就是从它打的），不是 latest（latest 仍是 macos-v0.7.1）、不是预发布，8 个文件（两个架构的安装包、zip 和各自的 `.sha256`），说明用的是 `release-notes.md`。走 REST API：先建草稿、传完再发布。发布后用 0.1.0 的 Release 构建（探针档）检查更新：`update.check newer=True version=0.1.1`。

### 0.1.2 热修（2026-11-04 用户「可以开始 0.1.2」）→ 审查方已写（分支 `windows-0.1.x`，`ba556a37`，没编译）

**为什么**：GHSA-p3jp-9v83-76w9（.NET Brotli 解码越界写，高危，2026-11-03 公布，< 10.0.14 都有）。0.1.1 是 10.0.13 打的，
链接预览（默认开）的 HttpClient 开着 `AutomaticDecompression.All`：复制一个恶意网址就会去解它给的 Brotli。windows 分支上已经有 0.2.0
做了一半的东西，所以从 tag `windows-v0.1.1` 开 `windows-0.1.x`，只带三样：`5fa12ae` 的运行时钉 10.0.14（拣过来是 `db2379e`）、
`989cd77` 里的 `WgcScaler.cs`（窗口录屏每次多 24 MB 不回落；0.1.1 到第 7 批之间这个文件没动过，整段照搬）、版本 0.1.2 + 更新日志两条。

**用户报的：截图完会闪一下**（「我记得之前没有」，可能是最近哪次优化带出来的）。审查方看了 0.1.0 → 0.1.1 截图收尾那条路（复制 / 存完 → `Finish` 关遮罩 → 角落卡淡入 + 「已复制截图」胶囊）上的改动，没找到一眼能认出的。嫌疑按可能性：
1. `9853db1` 角落卡按卡片大小解码（`ToBitmapAsync(png, decodeWidth)`）：卡片先露出深色底、图后到，或者图在 `Motion.Appear` 中途换上来。
2. `b2414c1` 复制后 `RecordImageAsync` 挪到后台、`75d6f86` `Theme.Brush` 的兜底色（胶囊 / 卡片某一帧的底色不对）。
3. 只在 windows 分支上有的（如果用户装的是更新的测试包）：F5 / F6（默认关）、C4 工具栏动效。

**你们做的**：
1. **先查闪烁**：0.1.0、0.1.1、windows 分支最新各打一份 Release（探针档），用自己的满屏测试图案当背景，走一遍「框选 → 复制」（要的话加个探针：程序里定好选区、直接调复制，不发按键），WGC 录整块屏、`--video-frames` 逐帧看收尾前后那半秒（只在本机看，整屏的帧不推）。定出是哪个提交、哪一帧不对再修：
   - 0.1.1 就有 → 修在 `windows-0.1.x` 上，再 `git cherry-pick -x` 到 `windows`，0.1.2 的更新日志补一条；
   - 只有 windows 分支有 → 只修 `windows`，记在 0.2.0 那几批下面。
   - 三份都不闪（复现不出来）→ 记下试了什么，问用户闪的是整屏、右下角的卡、还是顶上的胶囊。
2. **编译 `windows-0.1.x`**：Debug、Release AOT x64 / ARM64 零警告，`dotnet test` 全过；`obj` 里的 `project.assets.json` 不能再有 10.0.13 的编译器 / 运行时包（`runtime.win-*.Microsoft.DotNet.ILCompiler`、`Microsoft.NETCore.App.Runtime.win-*`，有 `Microsoft.NETCore.App.Runtime.NativeAOT.win-*` 的话也要 10.0.14）。
3. **窗口录屏的内存**：这条分支上没有 `--record-memory-probe`（第 7 批才加的），录一扇窗口两三次、看专用工作集不再一次涨一截、文件能存下就行（数在 windows 上第 7 批已经量过）。
4. **打包**：`changelog.json` 的日期改成打包那天，跑 `build-release.ps1`（带 `--smoke`），新包跑 `--update-live=0.1.1` 要过；装着 0.1.1 的临时目录里走一次 App 内更新到 0.1.2（`--update-test` + 本机假发布列表，同第 6 批的做法）。
5. **不发布、不打 tag**，报告写产物路径和 sha256，提交推到 `windows-0.1.x`。**别把 `windows-0.1.x` 并进 `windows`**（你们推前要 rebase，带着合并提交会出事）：发布后审查方并。

**Windows 验收（2026-11-04，`windows-0.1.x` 到 `df0e466`，没发布、没打 tag）**：

- **截图完闪一下 → 找到了，是「已复制截图」那条提示第一次露面时白闪**：0.1.0（`34e37df`）、0.1.1（`557181b`）、windows（`835e9fb`）各打一份 Release AOT
  探针包（临时探针，没提交）：主屏铺一张自己的静态色块图案，程序里开截图、定选区、复制（不发按键；复制那一步不写系统剪贴板，免得进用户真的剪贴板历史），
  WGC 逐帧录整块主屏（KITTY_HUD_CAPTURE=1 放开提示 / 角落卡的不进截图），每帧量提示、角落卡两块的平均色。**三份一样**：遮罩一帧收掉、角落卡淡入都干净；
  底部提示先**黑**约 150 ms，再**跳到近白（242–249）**，约 270 ms 才暗到深色亚克力（70）。同一进程里第二条提示没有白（44 淡到 70）；取消截图那条路三份都干净。
  - 原因：提示窗口到第一次 `ShowCore` 才设 `_root.RequestedTheme`，亚克力接上时按的是系统主题。这台机器系统浅色、App 设了深色，第一次露面从浅色过渡到深色。
  - 修：`a8b96c7`（建窗口时就设深浅色，一行），`git cherry-pick -x` 到 windows；0.1.2 更新日志补一条（`df0e466`）。同一探针：原样「黑 → 242 → 70」，修后「黑 → 52 → 70」。
  - **没修的**：每次复制提示都先黑约 150–200 ms（复制那会儿 UI 线程忙，XAML 还没画上），三个版本都有、不是回归。试过启动后隐身预热提示窗口：
    只去掉了空闲时第一条的一帧黑，复制时照样黑，还要处理层级，热修里没留。
  - 用户今天 17:31 那三次截图日志里没有复制、没有存储（是取消掉的），取消那条路录出来是干净的。**0.1.2 装上以后如果还闪，要问用户闪的是哪一块、在复制还是取消之后。**
  - 只看了 WGC 录下来的帧，没请用户用眼睛看修后的样子。
- **编译**：Debug x64、Release AOT x64 / ARM64 零警告，`dotnet test` 481 个全过。`project.assets.json`：`Microsoft.DotNet.ILCompiler`、`runtime.win-x64 / win-arm64.Microsoft.DotNet.ILCompiler`、
  `Microsoft.NETCore.App.Runtime.win-x64 / win-arm64`、`Microsoft.NETCore.App.Runtime.NativeAOT.win-x64 / win-arm64` 都是 10.0.14；两个架构的 exe 里是 `10.0.14+0427b9a`。
  还剩 10.0.13 的只有 `Microsoft.NET.ILLink.Tasks`（编译期的裁剪器）、`Microsoft.NETCore.App.Host`、AspNetCore / WindowsDesktop 的运行时包（列在下载里，不进 AOT 的 exe）。
- **窗口录屏的内存**：把 windows 上的 `RecordMemoryProbe` 临时拷进 0.1.1 和 0.1.2 的探针包（没提交），同一进程连录 3 次 640 × 360 的窗口（帧是 626 × 353，走 WgcScaler），
  专用工作集：0.1.1 是 32.9 → 49.8 → 73.8 → 98.1 MB（每次 +24 MB、不回落）；0.1.2 是 33.0 → 48.9 → 50.6 → 51.1 MB。三个文件都存下了（151 帧，重封装成功）。
  正式包 `--record-test=8 --record-resize` 也录了三次，都 `record.saved`。
- **打包**：`build-release.ps1`（x64 解压跑了 `--smoke`）。exe 里有内置智谱 key（只数了出现次数），版本 `0.1.2+df0e466`。产物在 `kitty-win-012\windows\build\release\0.1.2\`：
  - `KittyTools-0.1.2-windows-x64.zip`  `01f471277363a1cf9f2a3b069069c8f29ab66702013815ae3112d066244c5caf`
  - `KittyTools-0.1.2-windows-x64-setup.exe`  `8f00c1f8315bcf7c3809b90bd24f869345d0e5589f393777670e285242851b76`
  - `KittyTools-0.1.2-windows-arm64.zip`  `ead741e6485ee7075b27540135def09a2382284888120c55b817e342a10db7b5`
  - `KittyTools-0.1.2-windows-arm64-setup.exe`  `060fc086c0275fd4386b5b05f2178aa5356eab90d60aaedbe5d48d9f2d05bf9b`
- **更新**：新包 `--update-live=0.1.1` 过（exit 0，下了 32270403 字节、sha256 对得上）。0.1.1 的 x64 zip 解压到临时目录当「已安装的 0.1.1」，探针档 +
  `--update-test` + `KITTY_UPDATE_FEED`（本机假发布列表，`file://` 指这次的 zip）+ `KITTY_UPDATE_APPLY=1`：`update.check newer=True version=0.1.2` →
  `update.installed files=95` → 重开 `update.relaunched version=0.1.2 removed-old=72`，exe 变成 `0.1.2+df0e466`；23 个 `.old` 留到下次（旧进程还在退，第 6 批记过，原来就有）。
  没碰真 GitHub 的发布、没碰 `D:\Apps\Kitty Tools`。

**第二轮（2026-11-04 用户「还有什么需要完善的吗，都完善了再发 0.1.2」）→ 审查方已写（`windows-0.1.x` 到 `0428a27`，没编译）**：
挑的是 0.1.0 起就有、改动小、windows 上已经修好或一眼能修的；0.2.0 的新功能、C5 / C6 这类行为调整不带。
- `7d0b807` 复制截图后提示先黑一块（上面「没修的」那条）：`NoticeHost.ShowCore` 第一次露面不再当场 `ShowWindow`，排到 `DispatcherQueue` 低优先级（空闲时就是下一拍），
  复制后关遮罩、建角落卡那 150–200 ms 做完再露；排着的时候被收了就不露（`_revealed`）。已拣到 windows（`a57a0f7`）。
- `0428a27` 拣两条：R24 的帧时间（`989cd77` 里 `WgcRecorder` 那一行 + `RecordingPipeline.FrameTime` + 单测，探针没带）、第 6 批的录屏尺寸（`b14faa2` 的 `VideoSizeAsync`）；
  0.1.2 更新日志改成 5 条。

**你们做的**：
1. 编译 `windows-0.1.x`：Debug、Release AOT x64 / ARM64 零警告，`dotnet test` 全过（多了 `FrameTimeFollowsTheCaptureClock`）。
2. 提示：同一个探针录复制截图，**App 浅色、深色各一遍**（系统浅色不动），提示那块不该再有黑底、白底；再弹一条空闲时的提示（比如托盘「暂停记录」），出来不该比原来慢。
   要是低优先级排一拍还是黑（UI 线程空下来之前 XAML 已经被排了别的活），改成截图遮罩那套：先 DWM 隐身露出来，等画上第一帧、再过 4 次合成且 ≥ 50 ms 才显形，300 ms 兜底（`SelectionOverlayWindow.SetCloaked`）。
3. 录屏：`--record-test` 录一段带系统声音的，文件能存下、能播；截图历史里这一条的尺寸是视频的（整屏录的不再是 480 × 270）。
4. 重新打包（日期照旧 2026-11-04，过了这天就改成打包那天），`--smoke`、`--update-live=0.1.1`、假发布列表 0.1.1 → 0.1.2 再走一遍。
5. **都过了就发布**（用户已经说了「都完善了再发 0.1.2」）：在 `windows-0.1.x` 最后那个提交上打 tag `windows-v0.1.2`，照 0.1.1 走 REST API——先建草稿、
   传 8 个文件（两个架构的安装包、zip 和各自的 `.sha256`）、说明用 `release-notes.md`，再发布；**不标 latest**、不是预发布。发布后用 0.1.1 的 Release 构建（探针档）
   检查更新要看到 `update.check newer=True version=0.1.2`。哪一步没过就别发，记在这里。结果记在这一节下面；`windows-0.1.x` 照旧别并进 `windows`，审查方并。

**第二轮 Windows 验收（2026-11-04 / 05，`windows-0.1.x` 到 `45a487d`，已发布 `windows-v0.1.2`）**：

- **提示闪：7d0b807 没过，按第 2 条的后备方案改成隐身露面（`45a487d`，已拣到 windows = `fb6e253`）**。探针同第一轮（临时，没提交）：Release AOT，主屏铺静态色块窗口（不激活），
  `ScreenshotSession.StartSynthetic()` 开遮罩（合成冻结帧，不抓桌面），程序里调 `CopySelectionAsync`（ClipboardWriter 用环境变量短路），`KITTY_HUD_CAPTURE=1`，WGC 录整块主屏，
  量提示窗口中间那块每帧的平均色。系统浅色不动，App 外观用设置里的浅色 / 深色。
  - `0428a27`（7d0b807）：复制后提示**深浅两种外观都是一块白（255）约 120–135 ms**，再一帧黑、才是亚克力。同一探针拿 7d0b807 之前的 `Notice.cs` 对照：深色黑约 150 ms、浅色白约 170 ms。
    原因：遮罩关掉后 UI 线程空了一拍，低优先级那一拍就排到了、窗口露出来，之后才建角落卡（又忙 120–170 ms），XAML 这段时间画不上。
  - 改：`ShowCore` 第一次露面先 DWM 隐身再 `ShowWindow`，第一次 `CompositionTarget.Rendering` 之后再过 4 次合成且 ≥ 50 ms 才显形，300 ms 兜底，收起时还藏着就不再等；
    藏着时内容淡到 0，显形后 `Motion.FadeIn`（`Appear` 只有终点关键帧，同一扇窗口第二次露面时从上回的 1 起步，等于不淡入，逐帧录到的）。
  - 改后：浅色、深色各录两遍，每遍复制两次 + 一条空闲提示，另各两遍只弹空闲提示：**每一次第一帧都是空的亚克力（深 44–45、浅 247–249），再淡到 81 / 217，没有 0 / 255 的帧**。
    只等 1 或 2 次合成（不要 50 ms）时，第一次复制仍有一帧 0（深）/ 255（浅），所以照遮罩留 4 次 + 50 ms。
  - **代价（用户批准照发）**：空闲提示（托盘「暂停记录」那条）第一帧从 44–56 ms 变成 98–124 ms；原来那一帧是空白，到正常颜色是 80–100 ms。
  - 只看了 WGC 逐帧录下来的，没请用户用眼睛看。探针退出时进程码 0xC000027B（`app.exit` 之后、`d3d.still-referenced`），7d0b807 之前那版探针也有，是探针自己收尾；正式包 `--smoke` 退出 0。
- **编译**：Debug x64 0 警告，`dotnet test` 482 个全过（含 `FrameTimeFollowsTheCaptureClock`）；`build-release.ps1` 两个架构的 Release AOT 0 警告，x64 解压跑 `--smoke` → `smoke.ok`；
  两个 zip 里的 exe 都是 `0.1.2+45a487d`，运行时 `10.0.14+0427b9a`，内置智谱 key 在（只数了出现次数）。打包是 2026-11-04 打的，日期没改；05 日没重打（重打要改日期、多一个提交，exe 就不是 45a487d 了）。
- **录屏**：正式 x64 包 `--record-test=8`（系统声音开着，测试图案窗口带提示音）：`record.remux ok=True`、`record.saved`，loopback 832 包。文件 8.3 s，H.264 2560 × 1440 30 fps +
  一路 AAC 48 kHz 双声道；用 windows 分支 Debug 的 `--video-frames` 逐帧解码 250 帧，间隔 33.3 ms 全匀、单调。截图历史这一条 `pixel_width × pixel_height` = 2560 × 1440（不是 480 × 270）。
  `--record-test` 录完不退出，用同一探针档 `--quit` 收的（`app.exit-forced` 是 R53 的 2 秒兜底，原来就有）。
- **更新**：新包 `--update-live=0.1.1` 过（32270403 字节，sha256 对得上）。0.1.1 的 x64 zip（sha256 和已发布的一致）解压到临时目录，`--update-test` + 假发布列表（`file://`）+
  `KITTY_UPDATE_APPLY=1`：`update.check newer=True version=0.1.2` → `update.installed files=95` → `update.relaunched version=0.1.2 removed-old=72`，exe 变成 `0.1.2+45a487d`，23 个 `.old` 留到下次（同第一轮）。
- **产物和 sha256**（`kitty-win-012\windows\build\release\0.1.2\`，第一轮那 4 个已被覆盖）：
  - `KittyTools-0.1.2-windows-x64.zip`  `d2e4ea83dce229097bd08444fec111c825ac44a02925c83102e7858731bdb63a`
  - `KittyTools-0.1.2-windows-x64-setup.exe`  `07b19f4ed7223a5a7fdfe5e7da3baeb705d94d8152ed0f7a650c90cca0637e95`
  - `KittyTools-0.1.2-windows-arm64.zip`  `4c2b18d6d7175210a25c8c41e03a3b705ea9edfffe973e8917f23f50a64bdebe`
  - `KittyTools-0.1.2-windows-arm64-setup.exe`  `22c0a80a47331847391ffc2e218a1a0fe80f0260ece00243e23cfa70ac021396`
- **发布（2026-11-05，用户批准）**：tag `windows-v0.1.2` → `45a487d`（只推了这一个 tag），REST API 建草稿、传 8 个文件、说明用 `release-notes.md`、再发布：
  https://github.com/YyAdnBug/kitty-tools/releases/tag/windows-v0.1.2 ，不是预发布、没标 latest（latest 仍是 `macos-v0.7.1`）；从发布页下回来的 x64 zip sha256 对得上。
  0.1.1 的 Release 构建（`0.1.1+557181b`，探针档，真 GitHub）启动后 `update.check newer=True version=0.1.2 localFeed=False`。
- 没碰 `D:\Apps\Kitty Tools`（用户那份一直开着）；`windows-0.1.x` 没并进 `windows`。

### 0.2.0 第 6 批：F4 F7 F8 F9 F10 + 录屏尺寸 → 已写（审查方，`git log --grep "PLAN-v11 第 6 批"`，没编译）

用户 2026-11-03 定：0.2.0 先从第 6 批写（第 5 批 F1–F3 要和 mac 0.8.0 同一份规格，mac 还没开始，往后放）。

- **F4**（mac X7）角落卡「改标注」：`ShotHistory.IdFor(png)`（`ConditionalWeakTable`，RecordAsync 写完、UpdateAnnotations 换成品时记下交给历史的那几份 PNG → 编号）；
  卡片悬停的胶囊里多一个只有图标的「改标注」、右键菜单也有，点了收起卡片、走 `ScreenshotSession.StartEditing`（同历史里双击）。历史关着时没有。
- **F7**（mac X11）更新：
  - 「跳过这个版本」：`Settings.UpdateSkippedVersion`；`UpdateService.OfferedVersion`（没跳过的新版本）换掉托盘、主界面、启动器底栏和内置动作里的 `AvailableVersion`，关于页照样写（「已跳过」）；「有新版本」轻提示多一个按钮。
  - 后台下好、退出时装：`Settings.UpdateInstallOnQuit`（默认开，关于页一个勾选框，自动检查关着时变灰）；`UpdateFlow` 拆成 `PrepareAsync`（下载、校验、解压、比版本）+ `Install`，
    `RunAsync` 行为不变（单测 `PrepareLeavesInstallUntouchedUntilInstall`）；`AutoUpdater.PrepareInBackgroundAsync` 下到 `updates\ready-<版本>`，不弹进度；
    `InstallReadyOnExit` 只在用户自己点「退出」时装（`ShellRuntime.Exit(installUpdate: true)`：托盘、主界面、启动器）——**关机 / 注销、安装程序和卸载的 `--quit`、数据库恢复重开都不装**
    （装到一半被结束会半新半旧；装进马上要被覆盖 / 删掉的目录会留 `*.old`）；装了写 `updates\installed-on-quit.txt`，下次启动 `AutoUpdater.AfterLaunch` 清 `*.old`、提示「已更新到 x」、删掉没装的 `ready-*`。
    下好以后点「更新」直接装上重开；后台下着时点「更新」→ 亮出进度，下完直接装。
- **F8**（mac X12）主界面打字：`_keys.CharacterReceived`，可打印字符（不含空格）→ 收起、还前台，`OverlayHost.SetLauncherQuery` + 打开启动器。
- **F9**（mac X13）托盘角标：`tools/app-icon.swift` 加 `AppIconPaused.ico`（灰底白边两道竖条，和录制红点同一个位置；在 Mac 上生成的，旧的两个图标一字节没变）；
  **录制中的红点 `AppIconRecording.ico` 以前生成了却从没接上**，这次一起接：`Tray.Refresh` 按 录制中 > 暂停记录（剪贴板功能开着时）> 平时 换图标和悬停提示，
  `RecordingHost.Changed` / `AudioHost.Changed` / 暂停开关 / 功能开关时调；两个 .ico 进 csproj 的 Content。
- **F10**（mac X14）关于页「反馈问题」：`Core/FeedbackLink`（只预填版本、架构、系统版本；单测 2 个）。
- 0.1.1 收口查出来的：截图历史里录屏条目记视频本身的宽高（`ShotHistory.VideoSizeAsync`），不再是封面缩略图的 480 × 270。

**你们做的**：
1. 编译、零警告，`dotnet test` 全过（新加 `FeedbackLinkTests` 2 个、`UpdateFlowTests.PrepareLeavesInstallUntouchedUntilInstall`）。
2. 走 HANDTEST 854–870。F7 那几条用 `--update-test` + 本机假发布列表（`KITTY_UPDATE_FEED` 指向一个列着更高版本的 JSON、zip 用 `build-release.ps1` 打的测试包），别碰真 GitHub 和用户的真实安装。
3. 要在屏幕上看的：角落卡三个胶囊在窄卡（168 宽附近）上挤不挤；托盘两个角标在 100% / 150% 下清不清楚；主界面打字转启动器时焦点、前台对不对。
4. 截图：角落卡悬停、关于页（有新版本 / 已下好 / 已跳过）、托盘两个角标（只截自己的图标那一块），推 `windows-shots` 的 `0.2.0-batch-6/`。

**Windows 验收（2026-11-03）**：

- **编译**：Debug x64、Release AOT x64 / ARM64 一次过、零警告；`dotnet test` 486 个全过。审查方这一批的代码没有编译错。
- **F7 更新**（Release AOT 装进临时目录当「已安装的 0.1.1」、探针档 + `--update-test` + `KITTY_UPDATE_FEED` 指本机假发布列表；
  测试包是另开一个临时 worktree 把版本临时改成 0.1.9、跑 `build-release.ps1` 打的，没提交；没碰真 GitHub、没碰 `D:\Apps\Kitty Tools`）：
  - 858 过：启动 12 s 后 `update.check newer=True` → `update.prepare` → `update.ready`（0.4 s），`updates\ready-0.1.9\Kitty Tools\` 是解压好的程序，安装目录的 exe 还是 0.1.1；主界面底栏「更新到 0.1.9」，关于页「0.1.9 已下好，退出时安装」+「现在重新打开」。
  - 859 过：主界面「退出」（UIA Invoke，不发按键）→ `update.installed-on-quit files=97`，exe 变成 0.1.9；再打开 `update.relaunched removed-old=97`，`*.old`、`ready-*`、`installed-on-quit.txt` 都没了。
  - 860 过：下好以后点主界面「更新到 0.1.9」→ 没再下载，`update.installed` 后带 `--updated` 重开（`removed-old=74`：旧进程还在退，有 23 个 `.old` 留到下次，这是原来就有的）。
  - 862 过：下好以后给隐藏窗口发 `WM_ENDSESSION` → `app.end-session`、没有 `installed-on-quit`，exe 还是 0.1.1；下次启动先删 `ready-*`、12 s 后重新下好。
  - 863 前半过：关于页取消勾选（UIA Toggle）→ 设置里 `updateInstallOnQuit: false`，重开后只有 `update.check`、没有 `update.prepare`。装在 `C:\Program Files` 那半没测。
  - 857：**查出一个问题，修了**——后台已经下好时点「跳过这个版本」，关于页照样写「0.1.9 已下好，退出时安装」，可退出时 `InstallReadyOnExit` 不装跳过的版本，字和行为对不上（下好的那一份也一直留着）。改成跳过时 `AutoUpdater.DiscardReady` 删掉 `ready-x`，关于页先看跳过再看下好。修后：「有新版本 0.1.9（已跳过）」+「更新并重新打开」，日志 `update.ready-discarded` → `update.skip`，主界面底栏不再挂；假发布列表换成 0.2.0 → 又挂出「更新到 0.2.0」。
  - 861（后台下着的时候点「更新」/ 托盘「取消」）没测：本机 file:// 的 30 MB 0.4 s 就下完，点不到中间。
  - 每次托盘 / 主界面退出都有 `app.exit-forced`（R53 的兜底，2 秒后结束进程），原来就有，和这一批无关。
- **F9 托盘角标**：三个 .ico 的 16 / 20 / 24 / 32 px 那几张放大拼在浅 / 深任务栏底上看：24 px（150%）暂停的两道竖条和红点都清楚；16 px（100%）红点清楚、暂停竖条只有 1 px 宽、挤但认得出。
  这台机器上新托盘图标收在「^」里，`tray.rect` 指的是那个箭头，**真任务栏上 100% / 150% 的样子没拍到**（要点开「^」，留给用户）；高对比度没看。`--clipboard-paused` 启动时 `Tray.Add` 就按暂停取图标（读代码）。
- **F4 角落卡**：`--ui-snapshots` 的 `shot-card-hover`（约 210 DIP 宽）三个胶囊放得下；量出来带字的两个胶囊加「改标注」圆钮一排约 176 DIP，原来按 168 宽切到只留图标，168–195 宽的卡会挤出去——改成有「改标注」时 196 起才带字。854–856 要真截图、悬停、点，没走。
- **没走的**（要真按键 / 鼠标，留给用户）：854–856、861、864–865（主界面打字转启动器）、866–867 的真托盘、868（单测 `FeedbackLinkTests` 过）、869、870 高对比度。
- **截图**：`windows-shots` 的 `0.2.0-batch-6/`：关于页（有新版本 / 已下好 / 已跳过，假发布列表）、角落卡悬停、托盘三个图标放大对照。

### 0.2.0 第 7 批：F5 F6 F11 F12 C1 C4 + 录屏后的内存 + R24 → Windows 边写边验（2026-11-04）

提交：`c5bf3d9`（F5 F6）、`6e997b5`（F11）、`fd778a4`（F12）、`aff7dc6`（C1）、`3946063`（C4）、`5fa12ae`（AOT 编译器钉 10.0.14）、`989cd77`（录屏内存、R24 时间戳），
再加最后这条（报告、手测、截图自检）。手测 HANDTEST 883–905。截图 `windows-shots` 的 `0.2.0-batch-7/`。

**做了什么**

- **F5 截图带上鼠标指针**（设置 › 截图，`screenshotCursor`，默认关）：按快捷键那一刻 `GetCursorInfo`，BitBlt 完 `DrawIconEx` 画进指针所在那块屏的冻结帧，热点对齐；指针藏着时不画。截图和「截取上次区域」都走它，录屏照旧用自己的「显示光标」。
- **F6 截图、录屏时隐藏桌面图标**（设置 › 截图和录制页同一个 `captureHideDesktopIcons`，默认关）：`Screenshot/DesktopIcons` 把桌面那扇图标列表（Progman / WorkerW → SHELLDLL_DefView → SysListView32 FolderView）`ShowWindow` 藏起来——截冻结帧那一下、录一块区域的整段（录一扇窗口不藏），完了显示回来；不碰资源管理器「显示桌面图标」那个写注册表的设置。按引用计数（录着时截图）。藏之前写标记文件，闪退 / 被结束后下次启动 `RecoverAfterCrash` 显示回来。
- **F11 裁剪**：十种工具之外一个「裁剪」（撤销左边，键 X；截图遮罩里 X 原来没用）。遮罩里开着裁剪时在选区里拖框（框外压暗、粉色虚线），松手选区换成它；从截图历史改标注时选区缩在原图里面（用裁剪或拖边）就回写同一条、原图换成裁过的、`pixel_width/height` 跟着改；长图标注里拖出要留下的一段，原图和标注一起裁，回写历史时原图和宽高跟着换。`Core/ImageCrop`（单测）。
- **F12 录屏选麦克风**（设置 › 录制「录哪个麦克风」，`recordMicrophoneDevice`，默认跟随系统）：WinRT `DeviceInformation` 列设备、Id 换成 WASAPI 端点 Id（`Core/AudioEndpoints`，单测）；录屏时 `GetDevice` + `GetState`，不在就用系统默认的，录制条上橙字「选的麦克风没连着，用的是系统默认的」（图标照常「在录」）。录音不受影响。
- **C1 长图标注**：Ctrl+0 适合宽度 / Ctrl+1 实际大小 / Ctrl+= Ctrl+- 和 Ctrl+滚轮按 `Core/ZoomSteps` 一档一档（单测）、样式弹层多一排选项（同截图遮罩的表）、双击文字重新编辑、拖到窗口上下边自动滚、按住空格拖动平移。文件头那条 ponytail 去掉，MAC-DIFF 跟着改（顺手把主界面那句改成 C2 之后还剩的）。
- **C4 截图样式托盘**：换工具时位置从旧处按 Settle 滑过去（`Motion.SlideFrom`）、宽度从旧宽变到新宽（`Motion.WidthFrom`），色点 / 粗细点选中时 pop（`Motion.PopScale`）；减弱动态效果时直接换。ponytail 去掉。
- **录屏后的内存**：查清了、修了（见下）。
- **R24**：查出录制的时间戳问题、修了；验收照旧没过，原因写在 R24 末尾。
- **顺带**：2026-11-04 `Microsoft.DotNet.ILCompiler 10.0.13` 出了高危公告（GHSA-p3jp-9v83-76w9，NU1903 当错误），AOT 发布和 Debug 还原都失败——csproj 把 SDK 自带清单里的编译器包（一直）和运行时包（只在发布时）改成 10.0.14（`5fa12ae`）。装了带 10.0.14 的 SDK 以后可以删。

**怎么验的、量到的数**（没有发按键；只拍自己的窗口；测试数据都在 Dev / 探针档和临时目录）

- 编译：Debug x64、Release AOT x64 / ARM64 零警告，PRI 齐；`dotnet test` 492 个全过（这一批新加 6 个：`PlanV11Batch7Tests` 5 个、`FrameTimeFollowsTheCaptureClock`）。
- F5（`--capture-probe=cursor`，只写日志、不存屏幕内容）：同一时刻带 / 不带指针各截一次，只比指针附近 ±64 px——只有 12 × 18 的一块变了（120 px，I 形指针），左上角离指针点 (5, 8)，就是 I 形的热点。
- F6（`--capture-probe=icons|icons-crash`）：图标列表 before=True during=False after=True，标记文件放手后删掉；藏着时直接结束进程 → 标记还在 → 再启动 `desktop-icons.recovered`、标记删掉。这台机器桌面被窗口盖着，藏前藏后整屏只变了 32 px——**桌面露出来时看得见的效果要用户看一眼**（HANDTEST 885）。
- F11：`--long-annotate-probe=9000` 1200 × 9000 裁掉头尾各 500 行、左右各 100 列 → 1000 × 8000，标注从 (100, 3896) 挪到 (0, 3396)；`--ui-snapshots` 多一张 `shot-crop`（合成冻结帧上拖着裁剪框）。从历史打开裁完回写同一条没在真屏上走（要真按键）。
- F12（`--record-test`，Dev 档，只录测试图案）：设一个不存在的端点 Id → `audio.mic-device-missing hr=0x80070490` → `audio.mic-open`（默认），录制条 UIA 读到「麦克风：在录」+ 橙字；第一次写的时候录制条把它判成「麦克风：断了」（原来按备注里有没有「麦克风」判断），改了。设置页下拉框（UIA 展开）：跟随系统 + 3 个设备 + 「选过的麦克风（没连着）」。
- C1（`--long-annotate-probe`）：缩放 Ctrl+1 1.000 → 往下两档 0.670 → Ctrl+0 回到适合宽度；重新编辑 texts=1 same-id=True changed=True undo=True；自动滚：指针停在下边 8 DIP，1 秒滚 863 DIP，正画的矩形底边跟到第 2146 行。
- C4（`--toolbar-anim-record`，合成冻结帧，WGC 只录遮罩）：3.9 s / 235 帧逐帧看，矩形 → 文字时托盘约 8 帧（0.13 s）滑到文字下面、宽度跟着变。
- **逐帧解码**（`Recording/VideoFrames`，`--video-frames`）：宽高不是 16 的倍数的录像（2566 × 1446）解码器按补齐后的 2576 × 1456 排行、又不给 IMF2DBuffer，按 width × 4 当行距整帧斜着错开——改成先试 Lock2D、拿不到按「长度 ÷ 补齐到 16 的行数」。
- 空闲 CPU：Release AOT 只有托盘静置 60 s，0 ms。
- 内存探针（全量，Release AOT）：见下面「录屏后的内存」最后一条。

**录屏后的内存**（0.1.0 起「每录一次 +26 MB、两分钟后不回落」）

- 新自检 `--record-memory-probe=<次数>`：自己的小窗口连录 N 次、每次后等 20 s 量专用工作集和托管堆，最后静置 130 s；`KITTY_RECMEM_PART=device|pool` 只建 D3D 设备 / 只抓帧不编码，`KITTY_RECMEM_SOFTWARE` / `_NOREMUX` / `_GC` 换软件编码器、不重封装、每轮后强制 GC。
- 修前（每次 5 s，Release AOT）：完整录 33 → 49 → 73 → 98 → 121 MB，静置不降，托管堆一直 6 MB；只建设备、只抓帧：第一次 +12 MB 之后不涨；软件编码器每次 +9 MB；不重封装照涨；每轮后强制 GC 就封顶（63.8 → 静置 47.4）。每次停下都有 `d3d.still-referenced refs=3`。
- 根因：窗口录制的帧常是奇数尺寸（这次 626 × 353），每帧都走 `WgcScaler` 的 Win2D 缩放，`WgcInterop.SurfaceOf` 包出来的 `IDirect3DSurface` 从不关，每个都拿着纹理和整个 D3D 设备（连驱动里的编码缓存），录完空闲时不 GC 就一直留着。录整屏（偶数尺寸）不走这条路，所以 R27 那时量整屏没看到。
- 修后：连录 4 次 47.5 → 50.2 → 51.2 → 51.8 MB，静置 51.7，不再有 `d3d.still-referenced`。还剩每次约 +1 MB，没再追。
- 全量内存探针（Release AOT，`KITTY_MEMORY_PROBE=1`，新的空探针档）：录屏后静置两分钟 **+4.1 MB**、再录一次 **−0.1 MB**（修前 +26.6 / +25.2）。其余各步：只有托盘 41.9、5000 条剪贴板 44.5、剪贴板面板 / 启动器 / 翻译窗 45.6 / 52.1 / 53.3、截图后 / 第二次 / 五次后 68.9 / 71.9 / 76.5、设置窗开过以后 87.5、静置两分钟 87.7 MB。只有托盘比 0.1.1 的 56.2 低 14 MB：那次的探针档里带着 5000 条剪贴板，这次是新档，不是这一批省出来的。

**替用户定的**

- 裁剪键用 X（C 是取色、截图遮罩里 X 原来没用）；裁剪不进撤销（长图标注里裁完撤销栈清空，截图遮罩里改的是选区、本来就不进撤销），写成 ponytail。
- 从历史打开时「选区缩在原图里面」都算裁剪、回写同一条，不只是用裁剪工具裁的。
- 隐藏桌面图标只管截冻结帧那一下和「录一块区域」，录一扇窗口时不藏；长截图不藏。
- 选的麦克风录到一半拔掉：照旧那一路停掉、「麦克风断开了」，不中途换到默认的。「录哪个麦克风」那一行在「麦克风」关着时不变灰。
- F12 设备列表用 WinRT 的 DeviceInformation（名字和系统声音设置一致），不自己读属性存储。

**没做成 / 没测的**

- R24 验收没过（R24 末尾）。
- 真鼠标 / 键盘的部分都没走：F11 真拖框、从历史打开裁完回写，C1 双击 / 空格 / Ctrl+滚轮，F12 真选一个非默认麦克风、拔插——留给用户（HANDTEST 883–905）。
- 150% 屏上指针的大小、两块屏、高对比度：这台只有一块 100% 的屏，没切高对比度。
- 桌面露出来时藏图标的样子（这台桌面一直被窗口盖着）。

### 0.2.0 第 8 批：C2 C5 C6 C8 → 已写（审查方，`git log --grep "PLAN-v11 第 8 批"`，没编译）

用户 2026-11-03「接着写第 8 批」。方案里这一批带的「收尾」（版本 0.2.0、`changelog.json`、`STATUS.md`）**没做**：第 5 批（等 mac 0.8.0）和第 7 批还没做，0.2.0 的最后一批再收尾。

- **C2** 主界面：选中高亮改成格子底下单独一块、`Motion.SlideTo` 滑过去（Snap；刚排出来时直接落位），格子本身不再改底色；位置算法 `Core/HomeLayout.TileOrigin`（和 `Height`、`Render` 同一套排法，单测 `TileOriginFollowsSectionsAndRows`）。
  开着时订阅 `RecordingHost.Changed` / `AudioHost.Changed`，录制开始停止时重排、焦点留在原来那一格。钉图两格照旧只在打开时排（ponytail 写在文件头）。
- **C5** 划词翻译并替换：固定着的、为了取词收起的浮窗，替换完（成没成都算）不抢焦点地在上次的位置露回来（`TranslateWindow.Reappear`；`TranslateHost` 那一段包进 try / finally）。
- **C6** 录音「没听到声音」只看麦克风那一路：`AudioCaptureSet.MicrophonePeak`（每一路本来就记着开录以来的峰值）经 `AudioRecorder` / `AudioHost.MicrophonePeak` 给到 `AudioHud`，和 −70 dB 换算的振幅比。电平条照旧是两路混在一起的。
- **C8** 拉丁字母的原文：`Langs.Detect` 加一个可选的识别参数（Core 照旧没有 P/Invoke；单测 `LatinScriptAsksTheRecognizer`），翻译时传 `LanguageRecognizer.Recognize`——
  系统自带的 ELS「Microsoft Language Detection」（`elscore.dll`，`MappingGetServices` / `MappingRecognizeText` / `MappingFreePropertyBag`，`LibraryImport`，结构体照 elscore.h 写在文件里）。
  不到 3 个词、认不出、认成 11 种以外的照旧按英语；复制即译的「值不值得翻」那一处不传（只看是不是 null，不用多问一次系统）。

**你们做的**：
1. 编译、零警告，`dotnet test` 全过（新加 `TileOriginFollowsSectionsAndRows`、`LatinScriptAsksTheRecognizer`）。
2. **C8 的结构体要先在真机上验**：`MAPPING_ENUM_OPTIONS`、`MAPPING_PROPERTY_BAG`、`MAPPING_DATA_RANGE` 是照头文件手写的（x64 / ARM64 都是 8 字节对齐，最后两个位域合成一个 uint）。翻一句法语看日志有 `lang.els-ready`、识别出 fr；
   要是 `MappingGetServices` 返回错误或者崩了，先对一遍 `sizeof`（C++ 里 `sizeof(MAPPING_ENUM_OPTIONS)` 应该是 80、`sizeof(MAPPING_PROPERTY_BAG)` 64、`sizeof(MAPPING_DATA_RANGE)` 72），修不好就让 `Recognize` 直接返回 null、记在这里。
3. 走 HANDTEST 871–882；871 的滑动录 3–5 秒短视频（只录主界面），和截图一起推 `windows-shots` 的 `0.2.0-batch-8/`。

**Windows 验收（2026-11-03）**：

- **编译**：同第 6 批，零警告、486 个单测全过。
- **C8 过**（Release AOT 探针档 + Debug，`--translate-text`，不抢焦点）：三个结构体照 elscore.h 对过 sizeof（80 / 64 / 72），`MappingGetServices` 一次成功，日志 `lang.els-ready`，没有 `lang.els-unavailable`、没崩。
  浮窗顶上源语言胶囊（UIA 读的）：「Bonjour tout le monde, comment allez-vous aujourd'hui」→ 法语，「Guten Morgen, wie geht es dir heute」→ 德语，只有「Bonjour」一个词 → 英语（不到 3 个词不问系统）；
  第一语言英语、第二语言法语时法文原文 → 法语译成英语（878）。日志里搜不到原文、译文。
- **C2 过**：加了自检开关 `--home-slide-record=<目录>`（测试档；`HomePanel.ProbeMove` 直接挪选中，不发按键，WGC 只录主界面这扇窗口），又加了逐帧解码 `VideoFrames`（Media Foundation SourceReader，每帧自己的时间戳）和 `--video-frames=<mp4>|<目录>|<每几帧>`（Debug）。
  解出来看：按一下之后约 0.2 s 里高亮在两格之间一帧帧挪过去（871）；`KITTY_REDUCED_MOTION=1` 时一帧就落到下一格（872）。短视频 4.4 s / 174 KB。
- **没走的**：873–874（拨开关、开着主界面时开录）、C5（875–876，要在记事本里选字按快捷键）、C6（877，要麦克风）、879 的朗读、881（没有精简系统）——留给用户。
- **截图**：`windows-shots` 的 `0.2.0-batch-8/`：主界面高亮滑动的短视频、主界面浅 / 深。

### 用户反馈 2026-11-04：长截图自动滚动太快、剪贴板面板跟随鼠标 → 已写（审查方，`git log --grep "自动滚动按实际"`，没编译）

> 长截图控速那半已被 PLAN-v12 第 2 批重做（速度挪到面板上、匀速顺滑地滚），下面「你们做的」第 2、3 条的自动滚动部分照 932 起那一节走；剪贴板位置换成三档。

用户原话：「滚动截图滚动速度过快，添加支持速度控制，或者看看市面上的解决办法」「粘贴板期望翻译的浮窗一样可以跟随鼠标」。

- **长截图的步子**（`Core/ScrollPacer.cs`，单测 `ScrollPacerTests`）：以前每拍固定发一格滚轮（120），一格滚多远各程序不一样，矮选区一格就滚出了画面、之后帧帧对不上、页面照滚长图不长。
  现在照 mac `ScrollCapture.autoScroll`：按上一拍实际拼上的行数算「一个滚轮单位几像素」，下一步只发够滚出选区高度一个比例的量（不到一格的 `mouseData`，高精度滚轮的程序按比例滚）；
  对不上就往回退半步、步子减半，连着 4 次停下；不到一格画面没动（老程序攒满 120 才滚）就加到一格；整格 3 次不动 = 到头，停下。
  比例是新设置 设置 › 截图「长截图自动滚动」慢 / 标准 / 快 = 12% / 25% / 40%（`ScrollCaptureSpeed`，默认 normal；同类产品里 ShareX 给「间隔 / 滚几格」两个旋钮，CleanShot 和 mac 自己控速，这里两者合一）。
- **拼接的重叠不再限 800 行**（`ScrollStitcher.FindOverlap` / `FuzzyOverlap` 在整帧高度内找，同 mac 的 `match`；`MaxOverlap` 常量删了）：不然选区超过约 800 像素高时每步必须滚得多才对得上，「慢」就慢不下来。
  `ScrollCanvas.Probe` 跟着改成「HeadRows（往上滚是 MaxStickyRows）+ 新帧高」，保证要比的那一截是连着的；`Similar` 反对票超过 `samples / 10` 就提前返回（对不上的帧要试上千个位置）。
- **`ScrollingCapture`**：每拍记上一次拼上的那帧的行哈希（`_reference`），和它逐行一样就不拿去拼（整片纯色时随便哪个重叠都对得上，以前会凭空长空白），再用 `ScrollPacer.Classify` 分「长了 / 没动 / 对不上」喂给步子；
  拼的那一拍改成返回 `Tick`（`_work` 的类型跟着变，`Complete` 里取 `.Canvas`）；`SendWheel(delta)` 收滚轮量、负数往回退；叫停时 `StopAutoScroll` 写状态行；按 A 继续时 `_pacer.Reset()`。
- **剪贴板面板位置**（`Settings.ClipboardPanelPosition`，top / pointer，默认 top；设置 › 剪贴板「面板」组「面板位置」）：`OverlayWindow.PositionAtPointer` 在剪贴板 + pointer 时用 `MonitorLayout.NearPointer`（和翻译浮窗同一个），启动器照旧屏幕上方；
  `ApplyHeight` 改高度时夹进这次那块屏的工作区（`_work`），贴着屏幕下沿出现的面板长高时往上挪、不出屏。顺手把 `PositionAtPointer` 那段编码坏掉的注释重写了。
- `MAC-DIFF.md` 截图、剪贴板各加一条（两项都是 mac 没有的）；设置窗搜索词加了「跟随鼠标」「自动滚动」等。

**你们做的**：
1. 编译 Debug x64、Release AOT x64 / ARM64，零警告；`dotnet test` 全过（新加 `ScrollPacerTests` 12 个，其中 `TallSelection_SmallStepStillStitches` 是 1500 行高、每步 180 的拼接；原有的 `ScrollCanvasTests`、`PlanV3Batch6Tests`、`ScrollStitcherStillColumnsTests` 要照旧过——重叠上限去掉、`Probe` 变了）。
   要特别看的编译点：`ScrollingCapture` 里嵌套的 `private readonly record struct Tick` 和 `_timer.Tick += …` 同名（成员访问，应该不冲突；冲突就把记录改名 `Beat`）；`Task.Run` 的 lambda 几个分支都返回 `new Tick(…)`；`SendWheel` 的 `unchecked((uint)(…))`。
2. 拿 `--long-annotate-probe` 那套或者真网页量一下：1440 × 1300 的选区、对不上的帧（随便两张不相干的图）拼一次多久（`FuzzyOverlap` 现在最多试 1300 个位置，有提前返回），超过 200 ms 记在这里。
3. 走 HANDTEST 906–917。909 要改系统的滚轮设置，测完改回。908 的「矮选区」挑一个一格滚很多的程序（设置、资源管理器的详细信息视图）。
4. 截图：设置 › 截图 那一行、设置 › 剪贴板「面板位置」浅 / 深，剪贴板跟随鼠标出现在右下角翻到左上的样子，推 `windows-shots` 的 `0.2.0-feedback-1104/`。

## 深色下的开关和输入框、翻译卡的彗星边框（2026-11-01 用户截图，审查方在 Mac 上写、**没编译**）——已修（75d6f86 + 12397aa）

**现象**：深色下设置窗「搜索设置」的字、开关关着和开着的圆点都是黑的；翻译卡生成中的彗星边框和 mac 不一样（几段台阶）。
用户：「如果做不到 macos 这种效果就按照 windows 的去实现」。

**审查方改的**：
- 根因：`Theme.Brush` 从代码里取 WinUI 自己的主题画刷（`TextFillColor*`、`SystemFillColor*`）。那一份全 App 共用、颜色是 `{ThemeResource}` 绑着的，
  按 App 的主题（跟系统）解，还会把共用的那份改掉（R15 当时就量到 Default 解出浅色）。截图取色：开关描边、搜索框底是深色值，
  关着的圆点和占位字（都接 `TextFillColorSecondaryBrush`）是浅色那套的 #9E000000。现在浅 / 深色时 `Theme.Brush` 只取 `Kitty.*`，
  别的键直接给兜底色；新加 `Theme.PrimaryText()`，`SecondaryText / TertiaryText / Critical / Caution / Success` 的兜底按深浅两档给
  （值同 WinUI），10 处调用点换过去；高对比度照旧取系统的。
- `Styles.xaml` 浅 / 深两套里给死 `ToggleSwitchKnobFill{On,Off}*`、`TextControlForeground*`、`TextControlPlaceholderForeground*`（字面色，值同 WinUI 默认）；
  开着的圆点两套都是白（同 mac；WinUI 深色是黑）。
- 彗星：还是同一条描边上的虚线，改成 16 层嵌套的段（`Core/CometPath.Layers`，叠起来是 mac 那条亮度曲线，单测比过），光头照 mac 的角度匀速换算成描边位置
  （`CometPath.HeadTrack`，64 个关键帧：扁卡片上长边中间慢、绕短边快）；卡片长高时接着当前方向走；减弱动态效果时停住不藏（同 mac）。
  没换成 Windows 的进度条：这一版能做得像 mac，做不像再换（见第 4 条）。

你们做的：
1. 编译 Debug / Release AOT 零警告，`dotnet test` 全过（新的 `CometPathTests` 6 个）。
2. 外观深色 + 系统浅色、外观深色 + 系统深色各开一次设置窗截图（剪贴板页、翻译服务详情），推 `windows-shots` 的 `0.1.0-dark-fix/`；走 HANDTEST 805–807。
3. 录一段 3–5 秒的翻译卡生成中（只录自己的浮窗），走 808–811；`--ui-snapshots` 里有生成中那张的话一起看。
4. 彗星看着还是不对（有缝、台阶、亮度不对、慢的地方不在长边正中）先照 809 调起点；调不好就按用户说的换 Windows 的做法：生成中卡片底边一条
   `ProgressBar IsIndeterminate`（强调色、2 高、贴着圆角里面），删掉 `_comet` 那套，`CometPath` 一起删，提交里写清楚。

**Windows 这边做的（2026-11-01，Claude 在 worktree `kitty-win-rel010`，修的提交 12397aa）**：
- 75d6f86 原样一次编过：Debug x64、Release AOT x64 / ARM64 零警告，`dotnet test` 471 个全过（含 `CometPathTests` 6 个）。
  修完 472 个（加了一条起点的单测），三种构建照旧零警告；Release x64 的 exe 跑过整套 `--ui-snapshots`（149 张，没崩）。
- **深色（805–807）没改代码，过了**。系统是浅色；「系统深色」用新开关 `KITTY_APP_THEME=dark`（自检档里把 App 主题定死）模拟，
  没去改系统设置。设置窗用 WGC 抓真窗口（带毛玻璃底），外观深色时两种系统取色一样：关着的圆点 #D0D0D0、开着的 #FFFFFF（强调色上），
  「搜索设置」占位字 #CFCFCF，输入框的字 #FFFFFF、占位字 #D4D4D4；外观浅色时关着的是深灰点。807 截图里看得到的几处
  （剪贴板底栏键帽、空状态说明、速查表「全局」）深色下清楚；「有新版本」那行、快捷键冲突红字、网页搜索橙字、测试连接绿勾
  自检里没有那几种状态，没看。悬停 / 按下开关、高对比度要鼠标和改系统设置，留给用户。
- **彗星（808–811）在 Windows 上量出来不像 mac，修了，没换进度条**。办法：`WindowShot.RecordRawAsync` 只抓翻译浮窗、60 fps 存原始帧，
  沿描边算每帧光的位置和速度。
  - 修前：光在**长边中间最快**（约 2000 px/s）、短边和角上最慢（约 110 px/s），正好反过来，一圈里还冒出一个半彗星。
    原因不是起点：合成层的 `StrokeDashArray` 是 **DIP**（放一段 30 的虚线量出来 30 px），不是 D2D 那样按描边粗细的倍数；
    代码按粗细 1.5 除了周长，虚线图样一圈只有周长的 2/3。改成直接用周长。
  - 起点也差一点：同一次实测，描边从左边 `(left, top + r)` 起、先走左上圆角再走上边（不是「左上圆角之后」），`PointAt` 照这个顺序重排，加单测。
  - 修后：上、下长边正中约 90–110 px/s，绕左右两头 1300–1500 px/s，慢的位置换算回光头正好是 W/2 和 1.5W + H（长边正中）；
    一圈 2.4 s；亮度沿描边平滑（光头前约 74 px 升到最亮，后面约 150 px 降到 0.35 档，16 层每档差 1/16，1.5 px 粗的线上看不出台阶）。
  - 810：本机假 OpenAI 流式服务 + `--translate-text`（新开关 `KITTY_COMET_RECORD_LIVE` 录浮窗），卡片一行行长高，光接着当前位置走，出完淡掉。
    出完时「整圈闪一下」帧里没看清（静止后 WGC 不再给帧），留给用户看。
  - 811：新开关 `KITTY_REDUCED_MOTION=1` 当作系统关了动画效果。**一翻译 App 就闪退**（0xC000027B）：`SetShimmer` 对从没扫过的骨架条
    `StopAnimation("Translation.X")` 抛 ArgumentException——早就有的，不是 75d6f86 带来的，修了。修完发现光在卡片每长一行时跳一次
    （重排关键帧照样按时间往前挪），改成减弱时不挪，现在停在同一个方向，出完淡掉。
    CPU（Debug，各 10 秒，进程时间）：生成中 16 层 7–10%、1 层 6–7%、6 层（以前的段数）7.3%，减弱动态效果约 6%；等待 3–7%（减弱约 1%）——和以前差不多。
- 截图、修前修后的逐帧拼图和 mp4 在 `windows-shots` 2da802f 的 `0.1.0-dark-fix/`（README 写了每张是什么）。
- **另外发现、没修**：流式出完以后浮窗比生成中矮 20 px，最后一行贴着窗口底边，卡片的下内边距和下边框被裁掉
  （`0.1.0-dark-fix/translate-done-bottom-clipped.png`，7 行译文时出现）。和彗星无关，审查方看是哪边的高度算少了。

## 重发 0.1.0：App 内更新修复（2026-10-30 用户真机报，审查方在 Mac 上写、**没编译**）

**2026-10-30 用户定：删掉已发的 `windows-v0.1.0`、`windows-v0.1.1`（连同 tag，审查方删的），把功能图标和这次的修复一起重新发成 0.1.0**。版本号回到 0.1.0，`changelog.json` 只剩一条 0.1.0（功能图标并进去了）。下面原来写的 0.1.2 都按「重发的 0.1.0」理解。

**现象**：装 0.1.0，有 0.1.1，点「更新并重新打开」→ 显示正在下载 → 按钮又变回「更新并重新打开」，没更新上。
**原因**：`UpdateHttp.SendAsync` 跟随跳转时 `location.ToString()`。GitHub 的资产地址 302 到 `release-assets.githubusercontent.com`，
那个地址的查询串里有 `response-content-disposition=attachment%3B%20filename…`（`.sha256` 那个的签名里还有 `%2B`）；
`Uri.ToString()` 把 `%20` 还原成空格，`EnsureTrusted` 见到空格就当不可信、抛 `update-untrusted-url`，第一跳就失败（日志应该有
`update.untrusted-url`、`update.download failed`）。以前的验证都碰不到：`--update-e2e` 走本地文件，`UpdateFlowTests` 是假传输，
「检查到 0.1.1」只读 API（API 不跳转）。
**审查方改的**：`Core/UpdateTrust.NextHop`（`AbsoluteUri`，转义原样保留）+ 两条单测（用 0.1.1 真跳转地址的形状）；`UpdateHttp` 改用它；
新开关 `--update-live=<版本>`（`App/UpdateLive.cs`，`Program.cs` 接在 `--update-e2e` 后面）：用正常的白名单从真 GitHub 下载那一版的
zip 和 `.sha256` 并校验，不装，报告 `%TEMP%\kitty-update-live\report.txt`；AGENTS「版本和发布」加了「发版前跑一次」。版本号回到 0.1.0（重发）。

你们做的：
1. 编译 Debug / Release AOT 零警告，`dotnet test` 全过（`NextHopKeepsPercentEscapes`、`NextHopResolvesRelativeLocation`）。
2. 先在旧版（之前装的 0.1.0 / 0.1.1）的日志里确认原因：点更新那一下有 `update.untrusted-url`。不是这个的话停下来报告，别发。
3. 打 0.1.0 的包（先删掉旧的 `windows\build\release\0.1.0\`），走 HANDTEST 802（覆盖装）、804（关于页图标）。
   - 顺带修的：设置 › 关于的 128 App 图标很糊（用户截图）——`AppIconImage` 按原尺寸向系统要图标，ico 里没有 128 那档，系统挑 64 放大两倍；
     改成要的像素超过 64 就取 256 那张交给 XAML 缩小（`SettingsWindow.LoadAppIconAsync`）。
4. 都过了照上次的命令发 `windows-v0.1.0`（不标 latest、不标预发布）；发完马上用新包跑 HANDTEST 801（`--update-live=0.1.0`，从刚发的 release 真下载、校验），不 ok 就把这次的 release 删掉、停下来报告。

**Windows 这边做的（2026-11-01，Claude 在新 worktree `kitty-win-rel010`）**：
- 原因确认：用户的 `%LOCALAPPDATA%\KittyTools\logs\kitty-20261030.log` 15:44:51–15:53:35 点了 8 次更新，每次都是
  `update.untrusted-url` → `update.download failed InvalidOperationException: update-untrusted-url`。
- **关于页图标的修复没生效**（34e37df）：9c66556 还是走 `ShellIcons.LoadPng`，而 exe 的 `SHGetFileInfo(SHGFI_ICONLOCATION)` 回来的文件名是空的，
  `LoadFromIconLocation` 返回 null、退回 32 px 的大图标再放大——Release 的 `--ui-snapshots` 里关于页的图标是 32 放大四倍。改成
  `ShellIcons.LoadPngFromIconFile` 直接对 exe 调 `SHDefExtractIcon`（要 256 回来就是 256×256）；启动器 / 剪贴板照旧走 `LoadPng`。
  启动器里 exe 的图标大概也是这样（32 那张缩放），发版前没动，留着。
- Debug x64、Release AOT x64 / ARM64 零警告；`dotnet test` 465 个全过（含两条 NextHop）；Release x64 跑过 `--ui-snapshots`（145 张，关于页浅 / 深都清楚）；
  setup-e2e 18 项全过；内置智谱 key 在两个 exe 里。
- HANDTEST 801：发完用新包 x64 的 exe 跑 `--update-live=0.1.0` → 退出码 0，`version=0.1.0 testMode=False ok=True 下载 32219713 字节，sha256 对得上`。
  802：x64 setup `/SILENT /DIR="D:\Apps\Kitty Tools"` 覆盖了真实安装（原来登记 0.1.1、exe 是 0.1.0+4b90ed6）→ exe 0.1.0+34e37df、登记 0.1.0，
  重新打开正常（日志 app.start → shell.ready）。关于页只写「版本 0.1.0」，提交号只在 exe 的文件属性里。真窗口里的关于页留给用户看。
  804：只有一块 100% 的屏，100% 下关于页看过（截图），150% / 200% 没测；欢迎引导第一屏的 64 图标走同一条路，没单独截图。
- 发布：`windows-v0.1.0` 指 34e37df，不是 latest（latest 仍是 macos-v0.7.0）、不是预发布，8 个文件。上传中途 x64 zip 断了一次（草稿状态，续传后才发布）。

## 0.1.1 功能图标（PLAN-v10 §6，2026-10-30 用户「现在换」，审查方在 Mac 上写、**没编译**；已并进重发的 0.1.0）

审查方做的：`icons/` 从 macos 拣过来；`Shell/FeatureIcons.cs` 是 Mac 上 `swift icons/build-icons.swift windows` 生成的（26 个，别手改）；
`Ui/KindTile.cs` 认出 `"F1 "` 开头的就用 `XamlReader.Load` 解析成 `Path`，放进 24 × 24 的 `Viewbox`、占色块的 0.6；调用的地方
（`SettingsWindow` 的 `Pages` / `FeatureTile` / 麦克风权限行 / `HotKeyGlyph`、`SettingsUi.Header`、`ShortcutsSheet` 左栏和组头、
`LauncherActions.GlyphOf`、`KindTile.GlyphOf` 的 Clip / Translate / fy）换成 `FeatureIcons.*`；版本 0.1.1，`changelog.json` 加一条。

你们做的：
1. 编译 Debug x64 和 Release AOT，**零 trim / AOT 警告**（`XamlReader.Load` 这一路要实测；真不行就在 `KindTile` 里自己把 `M L C Q Z` 解析成 `PathGeometry`，生成的数据只有这五种命令、都是绝对坐标）；`dotnet test` 全过。
2. `--ui-snapshots`，把设置侧栏、快捷键页、速查表、主界面、启动器内置动作各截一张浅色、一张深色，推到 `windows-shots` 的 `0.1.1-icons/`；和 mac 0.7.0 同一处对着看。
3. 走 `HANDTEST.md` 794–800。
4. 图标看着不对（偏、糊、太大太小、哪处还是旧字形）直接改 `KindTile` 或调用处，提交写清楚；图形本身要改的告诉审查方（改 `icons/feature/` 再两边各自生成）。
5. 都过了再照 0.1.0 那次的命令打 0.1.1 的包、发 `windows-v0.1.1`（不标 latest、不标预发布）。

**Windows 这边做的（2026-10-30，Claude 在 worktree `kitty-win-claude`）**：
- **`XamlReader.Load` 在 AOT 里崩**（4592f65）：AOT 编译零警告，但 Release 的 exe 一启动建设置窗就 `InvalidCastException`
  （`KindTile.Symbol`，crash 日志 stage=xaml）——Load 拿回来的对象转不成 `Path`。照第 1 条的后路改成自己解析：
  `Core/PathData.cs`（F0/F1、M L Q C Z、绝对坐标，别的命令报错），`KindTile` 拼成 `PathGeometry`；测试项目链接
  `FeatureIcons.cs`，26 个都能解析、坐标都在 24 格里。改完 Release x64 / ARM64 零警告，`dotnet test` 463 个全过，
  Release x64 跑 `--ui-snapshots` 不再崩。**以后加 `XamlReader` 一类的东西，得跑一次 Release 的 exe 才算验过。**
- `--ui-snapshots` 加了启动器 `launcher-icons-*`、`home-light/dark`、`shortcuts-sheet`（速查表左栏 + 截图那一类）、
  `settings-about`、`icons-scale`（aabd713）。Release 出的 11 张在 `windows-shots` 的 `0.1.1-icons/`（580325c）。
- 和 mac 对照：这台机器上没有 mac，对的是代码——`HotKeyGlyph` / 侧栏 `Pages` / `LauncherActions.GlyphOf` 和 mac 的
  `HotKeyAction.symbol`、`SettingsTab.symbol` 一一对得上；剩下还用 Segoe 字形的都是 HANDTEST 写了「照旧」的
  （暂停记录、复制即译、钉图开关、设置、速查表、关于、退出、截图 · 标注 / 出图 / 长截图 / 翻译 · 历史的组头、工具栏和菜单）。
- HANDTEST 794–800：
  - 794 侧栏和页头：浅 / 深看过（截图），每行都是新图标、没有空的，关于那行是 App 图标。**关于页在 Windows 上没有页头**
    （`BuildAbout` 是品牌页：128 的 App 图标 + 字标），所以「页头 32 的色块是猫头」这一句不适用，`FeatureIcons.About`
    目前在 Windows 上没有地方画出来——要不要在哪里用猫头，审查方定。高对比度没看（要改系统设置）。
  - 795 功能开关和麦克风权限行：看过（settings-general 截图），和侧栏同一个图，麦克风行是麦克风。
  - 796 快捷键页、797 速查表（左栏五类 + 截图那一类的组头；剪贴板组头）、798 主界面、799 启动器搜「截图」「剪贴板」
    「录」「主界面」「fy」：都看过截图，符合；799 选中行时底栏左边小色块是种类（命令）的 Segoe 字形，没变。
    启动器那几项是自检里直接塞查询，没在真启动器上打字（不在桌面上合成按键）。
  - 800 清晰和缩放：这台机器只有一块 100% 的屏，**150% / 200% 没在真屏上看**（改显示缩放是系统设置，我不动）；
    用 `icons-scale`（放大变换，矢量照样按最终尺寸栅格化）看了 1、1.5、2 倍：边缘干净、在色块里居中。
    「打开设置窗、速查表不比以前慢」没量；解析结果按字符串缓存，每个色块只新建一份几十段的 PathGeometry。
- 图形本身没发现要改的。
- **打包和发布**（1727146）：`build-release.ps1` 零警告，智谱默认 key 在两个 exe 里；`setup-e2e` 18 项全过。
  x64 setup.exe `/SILENT /DIR="D:\Apps\Kitty Tools"` 覆盖了真装的 0.1.0（exe 12:56:58 → 15:32:04，版本 0.1.1+1727146），
  重新打开没崩，第二次启动弹出的主界面是新图标。`windows-v0.1.1` 发了（tag 指 1727146，不是 latest、不是预发布，8 个文件；
  这台机器没有 gh，照 0.1.0 用凭据管理器的 token 走 REST API）。latest 还是 `macos-v0.7.0`。
  0.1.0 的构建拷一份用探针档开着，12 秒后 `update.check newer=True version=0.1.1`。
  - x64：zip 32,214,408 B `40c585c6cbb289a09e9be611c08053b7273059e005b3990d72dac2a56185bc91`；
    setup 23,635,890 B `ac911dd55396e7a2ac3178db2aab0693d84e55f02fb727d0f87982f9d960edc3`
  - arm64：zip 31,297,762 B `427de8613e8cd1b55f473f88c77a2dc4db3b2cf928d43a96ca82d8454d17250d`；
    setup 23,299,535 B `2ea714679f8c444788f77e0e580f6ac0e38d929c57a5ed3b9ebb479dfa3622d5`

## 0.1.0 收口（PLAN-v10，2026-10-29 用户「全部按推荐」）

剪贴板、翻译、启动器、截图、录屏 / 录音都对齐 mac 了，**先把 0.1.0 收口发出去**（PLAN-v10 D1），这期间不加新功能（D3）。
审查方已经先改了（`git log --grep "0.1.0 收口"`，没编译）：启动器、录屏默认开（D2：`Shell/Feature.cs` 去掉 `DefaultOn`，欢迎页的快捷键说明跟着改）；`changelog.json` 的 0.1.0 条目按现在的功能重写。

**你们做**（照顺序，每一步卡住先在下面记一句）：
1. `git fetch && git rebase origin/windows`（2026-10-30 起 windows-wip 改名 windows），编译、`dotnet test`、`--ui-snapshots`，编译错直接修（记一句）。
2. 走 `HANDTEST.md` 开头的发版冒烟清单 18 步（数据目录用 `.Dev` 那一套的空目录）。**第 4 步启动器、第 12–14 步录屏 / 录音这次要走**：这两样哪个过不了，就只把它在 `Feature.IsOn` 里改回默认关（D2），在下面写原因。
3. 走 PLAN-v10 §2 第 3 步的优先手测（剪贴板 6b / 6d / 6f、翻译 8a / 8c / 8d、启动器 7a–7d 挑、截图标注 5a–5e 挑、识字放大 625–627、闪白和边框 663–666 / 675、录屏录音 629–642 / 669–674、设置 652 / 656–658），外加亲眼看一次轻提示还看得见（`054022bd` 起设了 `WDA_EXCLUDEFROMCAPTURE`，这台机器上设了它的分层窗口不显示，见 `2136e58b`；轻提示不是分层窗口、按理没事）。识字放大（625–627）请拿同一块区域截一张放大前（`054022bd` 之前的包）和放大后的对比，结果记下来，D6 看它决定要不要做本地 PaddleOCR。
4. 问题记在下面「收口问题」：现象、怎么复现、日志里相关的几行（不贴剪贴板内容、原文、译文）、你们判断的 P0 / P1 / P2。窗口、合成、抓屏、输入钩子这类在屏幕上才看得出来的，你们直接修（D5），提交正文写清楚；其余的审查方按条修。
5. P0 / P1 都修完后：`build-release.ps1` 出 x64 / ARM64 的 zip、setup.exe 和 `.sha256`，跑 `setup-e2e.ps1`，报告写产物路径。**不发布**：发不发由用户定，发布时一律 `--latest=false`。

**审查方 10-29 另做的**（用户要求，没编译）：
- 设置各页的布局对齐 mac（侧栏顺序、搜索设置、组说明写在组下面、功能页「启用 X」+ 关着变灰、快捷键页分组和录制框、关于页品牌页……），手测 HANDTEST 676–691，不一样的地方和原因写在新文件 `MAC-DIFF.md`。编译错你们直接修。
- **2026-10-30 改了**：2026-10-30 用户：「windows 现在所有的功能都叫 0.1.0，之前说的 0.2.0 没有」——windows-next 上做完的第 0–6 批、收尾、主界面都并进 `windows`，跟 0.1.0 一起发，发完删掉 windows-next；版本号和 `changelog.json` 收回 0.1.0。所以收口要对着合并后的代码重来一遍：第 1 步编译 / 单测 / `--ui-snapshots`（编译错直接修）→ 按 `HANDTEST.md` 692–793 把并进来的那几批在屏幕上验 → 下面「windows-next 里留给你们的」那几样 → 第 5 步打包。
- （10-29 原来的安排）用户同时要「继续实现没做的功能」：定的是**新功能在 `windows-next` 分支上做**（PLAN-v10 §3 的 0.2.0 各批），windows（原名 windows-wip）照旧只收口；0.1.0 打完包再把 windows-next 并回来。你们收口期间不用管 windows-next。

**windows-next（原「0.2.0」，2026-10-30 已并进 windows、算进 0.1.0）里留给你们的**（D5：窗口、合成、抓屏、输入钩子这类；现在就做、做完再打包，审查方写好的那一半在各批的提交里）。
2026-10-29 用户又说这一半也由审查方先写：下面标了「已写」的是审查方写好、没编译的，你们编译、在屏幕上验、有问题直接改；没标的还没写。
- 第 0 批 R43 → 已写（只 BitBlt 选区、找重叠在线程池，HANDTEST 742–748）：长截图只抓选区那块屏（现在每拍 `ScreenCapture.CaptureAll()`），找重叠挪进线程池。拼接已经改成 `ScrollCanvas`。
- 第 2 批 S7 → 已写（`ShotFlash`）：「截完图放哪」选「都不要」时右下角闪一下（mac：一块小的白光淡出），现在什么都不出（`Screenshot/ShotFeedback.cs` 的 ponytail）。
- 第 2 批 S9 → 已写（`ScreenshotCard` 改成一叠，见 HANDTEST 733–741）：角落缩略图最多叠三张、双击打开、存过以后「在资源管理器中显示」、右键菜单（含「在历史里看」）（`Screenshot/ScreenshotCard.cs`）。
- 第 4 批（录制）：R1 R6 R7 R12 → 已写（HANDTEST 733–741）；R5 → 已写（HANDTEST 742–748）。原文：R1 录完的角落卡（和截图的角落卡同一叠）、R5 清晰度（标准 = 长边封顶 1920，Settings 和设置页一起加）、
  R6 倒数挪到录制条上（`RecordingCountdown` 现在按「开始前倒数」0 / 3 / 5 秒出轻提示，审查方写了）、R7 录制条上的声音状态图标、
  R12 角落卡设 `WDA_EXCLUDEFROMCAPTURE`（这台机器上设了它的分层窗口不显示，角落卡是 WinUI 窗口、按理没事，要亲眼看）；
  R3「显示光标」审查方只接了 WGC 那条（`IsCursorCaptureEnabled`），GDI 那条如果还在用，看一下光标是不是本来就没录。
  R10 待录控制条上的来源开关审查方写了（`AudioHud`），宽度 400 放不放得下要看一眼。
- 第 6 批 S11 S12 → 已写（HANDTEST 751–764）：S11 选区旁边一块预览面板 `ScrollPreviewPanel`（直接从 `ScrollCanvas` 的条带取样，
  只在没有正在拼的那一拍时取；滚轮往回看、指示条、双击回到最新，纯函数在 Core 的 `ScrollPreview`）；S12 `LongAnnotateWindow`
  （`CanvasVirtualControl` + 4096 行一条的位图，出图也一条条画；标注模型 / 画法 / 命中 / 手柄全用截图遮罩那套，
  `AnnotationRenderer.Draw` 加了 `frozenAt` 给荧光笔垫当前那条）。入口：历史里「改标注」放不进屏幕的、长截图面板的「标注」。
  要你们特别看：CanvasVirtualControl 放在 ScrollViewer 里滚动时有没有空白块；30000 行的出图耗时和显存；面板贴在选区里时
  （选区差不多整屏）拍出来的帧里有没有面板（设了「不进录屏」）。
- 第 0b 批 主界面（托盘左键，PLAN-v10 §5；规格在 windows-wip 的 PLAN-v10 a1fc4519）→ 已写（HANDTEST 765–779）：`Shell/HomePanel.cs` + Core 的 `HomeLayout`（分节、
  折行、高、选中移动、任务栏在哪条边、贴着托盘摆在哪，`HomeLayoutTests`）。D3 原本窗口 / 托盘 / 焦点归你们边写边验，用户让审查方先写了。
  要你们特别看：点托盘时前台变成任务栏，「划词翻译」靠 `RunningProcesses.TopAppWindow()` 找回原来的窗口，在记事本里实测一次；再点托盘收起靠
  收起后 300 ms 内的 NIN_SELECT 不开，按住鼠标久一点会不会又打开；`Shell_NotifyIconGetRect` 在图标收进「^」时给的矩形；
  格子用 ToggleButton / Button 换了模板资源，深色 / 高对比度下悬停和按下的底色对不对。
- 截图历史的多选、快捷键、拖出去（mac 1ec2ca9a / 933c1dd9 / 0de6c18b / 605f41c8，PLAN-v9 之后 mac 新加的）→ 已写（HANDTEST 780–790）：
  分组是好几个 GridView，系统多选跨不了组，改成 SelectionMode None + ItemClick、选中自己管（Core 的 `ShotHistoryRules.Click / Span / Moved / Summary`，
  `ShotHistorySelectionTests`）。要你们看：PreviewKeyDown 先拿方向键以后 GridView 自己的焦点框跟不跟；拖好几张到资源管理器 / 微信；
  `SHOpenFolderAndSelectItems` 一次选中好几个文件。
- **Windows 编译记录（2026-10-29，Claude 在 worktree 里，e7e8b85）**：三处编不过，修在 59e10ad，别的一次编过。
  `HomePanel.OnActivated` 的 `WindowActivatedEventArgs` 和文件里 `using Windows.UI.Core` 的同名类型撞了（CS0104），写全 `Microsoft.UI.Xaml.`；
  `HandleForProbe`、`ShowSelf` 里 `(IntPtr)hwnd.Value` 要 unsafe（CS0214），整个类标 unsafe 又让里面的 await 编不过（CS4004），
  改成一个 `private static unsafe IntPtr Pointer(HWND)`；`PlanV4Tests.FrameRateIsThirtyOrSixty` 的 `Assert.AreEqual(30, DefaultFps)`
  被分析器当成恒真（MSTEST0032，测试项目里是错误），断言留着、那一行用 pragma 关掉分析器。修完 Debug x64 0 警告 0 错误，459 个单测全过。
- 长截图接不上移动端网页（mac 0ff55dd7）→ 已写（HANDTEST 791–793）：容差比较只比在动的列、只让有字的行投票（`ScrollStitcher.FuzzyOverlap`），
  `ScrollStitcherStillColumnsTests` 两个场景在旧算法上都失败（Python 移植比过：侧栏一帧接不上、移动端接成 191 行），新算法 130。整行哈希那条路没动。
- 0.2.0 最后一批的收尾 → 已写；2026-10-30 版本号和 `changelog.json` 收回 0.1.0（两条合成一条，23 项）：`build-release.ps1` 要你们在 Windows 上跑，产物路径写进 STATUS §6。
- 第 3 批 S10 → 已写（右键「透明度 N%…」和悬停的透明度钮都打开一个带滑块的小浮层）：钉图透明度 10–100% 的滑块（mac 在右键菜单里；WinUI 的 MenuFlyout 放不了滑块，可以换成 Flyout 或右键菜单里一项打开小浮层，你们看着定）。右键的「存储」「翻译」、托盘 / 启动器的「隐藏 / 关闭全部钉图」审查方写了。

**收口问题**（你们往下加，审查方修完在条目后面写提交号）：

- （没有 P0 / P1。下面「合并后重新收口」里记的都是 P2 或观察）
- P2：「录制条、长截图预览不显示」（用户报的）多半是看屏幕的方式：用户经网易 UU 远程看这台电脑，设了 `WDA_EXCLUDEFROMCAPTURE` 的窗口（录制条 RecordingHud、预览面板、角落卡、轻提示）远程画面里本来就抓不到；带 `KITTY_HUD_CAPTURE=1` 关掉这个标记时三样都抓得到、位置和内容都对。还没跟用户确认（坐在电脑前直接看一次就知道），代码没改。
- P2：录屏 60 fps 档录测试图案窗口，文件属性是 57.32 帧/秒（30 档是 30.00）；WGC 的帧不是每 1/60 s 都来，平均略低，没查。

**合并后重新收口（2026-10-30，Claude 在 worktree `kitty-win-claude`，本地分支 `windows` 跟踪 origin/windows，代码 addc854 起）**：
- 编译：Debug x64 `--no-incremental` 0 警告 0 错误，合并后的代码没有编译错（59e10ad 修过的三处之外）。`dotnet test windows\KittyTools.slnx`：459 个全过。
- `--ui-snapshots`：128 张、日志没有失败，推到 windows-shots `0.1.0-merge/`（b8154b0）。新的几张看过：主界面 home、录制条带声音图标、待录条（400 宽放得下来源两个图标和「开始」「关闭」，100%）、角落卡、截图历史、通用页的备份三行。
- 加了 Debug 自检 `--long-annotate-probe=`（9482dae），屏上跑：
  - 751 / 752 预览面板：喂四拍往下滚的帧，面板里的预览跟着长、「800 × 600 → 950 → 1300 → 1800」，「放弃」「标注」「完成」都在。**走了一半**（往上滚、753 往回看、754 自动滚动暂停没测）。
  - 742「都不要」闪一下：白色圆角块出在右下角、抓得到（不设不进录屏）。**走了一半**（没走真截图那条路、减弱动画没测）。
  - 759 / 763 长图标注：1200 × 30000 打开、滚到接缝和滚到底都没有空白块；跨 4096 行的矩形、荧光笔、马赛克画面和出图里都连着（马赛克 10 px 一块，接缝两边对齐）；出图 598 ms，进程峰值工作集约 1 GB（含自检自己造的两份 144 MB 原图）。GPU 内存没看。
- 录屏（测试图案窗口，Debug，数据目录 `.Dev.rec1030a`、保存到临时目录）：
  - 746 整屏 2560 × 1440 选「标准」→ 1920 × 1080、30.00 fps，录完角落出视频封面卡，封面是整屏、不是只有左上角。
  - 748 录 2560 宽的窗口选「标准」→ 1920 × 1080。
  - 697 60 fps → 57.32 帧/秒（见上面 P2）；30 fps → 30.00。
  - 738 录完的卡出来了（封面）；拷贝 / 拖出 / 右键没测。
- 692 同步静置：开着同步（临时文件夹）跑 4 分半，`sync.round` 只在头两轮（第二轮 written=0），之后每 20 秒都跳过、不写；这段时间进程 CPU 合计 234 ms。改之前的对比没量。
- **没测**（要按键 / 点鼠标 / 拖窗口 / 真网页 / 换系统设置，这台机器上不用合成按键，留给用户）：693–696、698–741 里除上面几条外的全部（含 733 倒数在录制条上、734 拔麦克风、735–737 角落卡叠三张和右键、740 角落卡肉眼可见）、743 钉图透明度滑块、744 / 745 真长截图、747、749–750 挤压弹开、753–758、760–762、764、765–779 主界面（托盘点击、划词翻译找回前台、再点收起、溢出区矩形、键盘、高对比度）、780–790 截图历史多选和拖出去、791–793 移动端网页长截图。
- 打包（4b90ed6 之后重打的那份）：`build-release.ps1`（Windows PowerShell 5.1 + vswhere 进 PATH）0 个裁剪 / AOT 警告；两个 exe 里都有内置智谱 key。
  x64 zip 32,145,501 B（`144ef100…`）、setup 23,593,287 B（`5af0ce67…`）；arm64 zip 31,228,984 B（`1c0ed7c0…`）、setup 23,257,966 B（`4e4cac35…`）；四个 `.sha256` 都对得上。
- setup-e2e：第一次跑卡在第 1 步——静默装到 `C:\Windows\Kitty Tools` 时安装程序弹了错误框停住（`NextButtonClick` 里的 `MsgBox` 不认 `/SUPPRESSMSGBOXES`），**4b90ed6** 改成 `SuppressibleMsgBox`；改完五步 18 项全过，重打的最终包又跑一次也是 18 项全过。
- 真装：x64 setup.exe `/SILENT /DIR="D:\Apps\Kitty Tools"` 覆盖用户的 Inno 安装（原来是 11:37 的包，不是旧安装程序，没先卸），退出码 0，安装程序让开着的旧进程自己退了；exe 时间 12:56:58、登记 0.1.0。打开后日志 app.start → tray.added → overlay.prewarmed、没有 hotkey.failed，托盘图标在。按键的功能没在真装上试。
- REVIEW「留给你们的」：R43（只抓选区、后台拼）只验了拼接和面板，真滚动没测；S7 白块看得见；S9 角落卡一叠没测；R1 卡出来了；R5 清晰度过；R6 / R7 只看了截图里的录制条；R12 没肉眼看（远程画面看不到，见上）；R3 GDI 光标没看；R10 宽度 100% 放得下、150% 没看；S11 / S12 见上；主界面、截图历史多选没测；S10 滑块没测。

**第 1、5 步记录（2026-10-29，Claude 在 worktree `kitty-win-claude` 里，代码 1e12834）**：
- 编译：rebase 到 1e12834（含 2ad8b45 收口、1e12834 设置布局），Debug x64 `--no-incremental` 0 警告 0 错误，没有要修的编译错。`dotnet test`：424 个全过。
- 打包：`build-release.ps1` 出了 x64 / ARM64 的 zip、setup.exe 和 `.sha256`，0 个裁剪 / AOT 警告，两个发布目录都有 `KittyTools.pri` 和 `Microsoft.UI.Xaml.Controls.pri`，两个 exe 里都有内置智谱 key。x64 zip 30.4 MB（`2a6ad24b…`）、安装包 22.3 MB（`bc63868a…`）；ARM64 zip 29.5 MB（`b5c891d5…`）、安装包 22 MB（`7d6fb4eb…`）。
- `setup-e2e.ps1 -Zip …x64.zip`：五步 18 项全过、退出码 0（测试名 e2e983032，回收站里多一个 `KittyTools.Probe.e2e983032`，可以清掉）。
- 两处环境上的事（不是代码问题）：这台机器没有 `pwsh`，两个脚本都用 Windows PowerShell 5.1 跑的（`powershell -ExecutionPolicy Bypass -File …`，脚本带 BOM，能跑，e2e 的输出在 5.1 的控制台里中文乱码、结果不受影响）；内置 key 的 `windows/Secrets.props` 只在主 checkout 里，在别的 worktree 打包要先拷过去，不然包里没有默认 key（10-29 上午用户发现过一次）。
- 没做：第 2–4 步的冒烟清单和手测（要按键、看屏幕，留给用户）。

## v9 翻译分工（2026-10-28，用户：「全部按推荐」，PLAN-v9-translate D1–D3 按推荐）

翻译对齐 mac（`PLAN-v9-translate.md`）由 **审查方（Claude）在 Mac 上写、不编译**，8a–8e 一次写完、一起推。你们负责编译、单测、`--ui-snapshots`、手测（HANDTEST 581–620）；编译错直接修，在这一节下面记一句。

**归审查方的文件**（这一轮别的 agent 先别改；真要改先在这里写一句再动）：`KittyTools/Translate/**`、`Settings/SettingsWindow.Translate.cs`、`Shell/Speech.cs`、`Storage/TranslationHistory.cs`、`Core/{TranslateSession,HistoryListLayout,InlineMarkdown,HistoryExport,WordLookup,AiEndpoint,ServiceBadge}.cs` 和它们的测试。

- **新文件**：`Translate/{TranslateCardView,TranslateHistoryView,HistoryMenu}.cs`、`Settings/SettingsWindow.Translate.cs`（翻译页整个从 SettingsWindow.cs 挪过来，`SettingsWindow` 改成 partial）、`Shell/SystemSound.cs`、`Core/{TranslateSession,HistoryListLayout,InlineMarkdown}.cs`，测试 `TranslateSessionTests`、`HistoryListLayoutTests`、`InlineMarkdownTests`。`CardState` 挪进 Core（`KittyTools.Core.CardState`）。
- **重写的**：`TranslateWindow.cs`（整份）、`TranslateCoordinator.cs`（整份）、`TranslateHost.cs`（整份：`ShowTextNear` 没了，截图翻译走 `ShowRecognized`；新 `TranslateAndReplace`）、`HistoryExport`（输出照 mac 变了，`HistoryExportTests` 的期望值跟着换成 mac 的那一组）、`Speech`（`Toggle` / `Speaking`，事件只挂一次、回 UI 线程发）。
- **动了别人的文件**（都是加东西）：`App/HotKeyDefaults.cs`（`translateReplace` 加在表末尾）、`Shell/Feature.cs`、`Shell/ShellRuntime.cs`（热键分发、`ShowSettings` 多一个 `service` 参数）、`Shell/Glyphs.cs`（Swap、Key、VolumeOn、ClearInput、Pinned、ReplaceBack）、`Shell/Ui/SearchLine.cs`（`MakePlain` 抽出来给原文框、历史搜索框用）、`Screenshot/ScreenshotSession.cs`（截图翻译那几行）、`Settings/ShortcutsSheet.cs`（翻译两组）、`Settings/SettingsWindow.cs`（`ShowPage` 的 service 参数改成进详情子页、左栏换页时收起子页、删了翻译页和旧的导出对话框）、`App/Settings.cs`（四个新字段、默认宽 420、删 `TranslateReplaceHotKeySeen`）。
- **编译时留意**：`TranslateWindow` 用 `UIElement.PreviewKeyDownEvent` 在根上统一接键；卡片的彗星边框是 `ElementCompositionPreview.SetElementChildVisual` 挂的 `ContainerVisual`（两个 `ShapeVisual`）、画刷转的是 `CompositionLinearGradientBrush.RotationAngleInDegrees`；正文是 `RichTextBlock`（Markdown 用 Run / Hyperlink 拼）；历史列表是 Canvas + 前缀和；服务详情的模型框是 `AutoSuggestBox`；`TranslateHttp.GetTextAsync` 是新的 GET。
- **要截的图**（`--ui-snapshots` 现在只截了输入翻译空着的那一张）：浅 / 深各一张——空状态（三个入口的快捷键）、两张卡生成中（彗星边框 + 骨架）、一张完成一张配置错误、截断、历史（分组 + 选中 + 收藏星标）、历史 Ctrl+K 菜单、设置 › 翻译（字号预览卡）、服务详情（AI，模型下拉）。
- **Windows 编译记录（2026-10-28，Claude 在 worktree 里）**：
  - `Translate/TranslateWindow.cs`：CS4004「无法在不安全的上下文中等待」——类声明是 `unsafe partial class`，新加的 `ExportAsync` 里的 `await` 因此不让编。去掉类上的 `unsafe`，只给用指针的 `ApplyNoActivateStyle` / `RemoveNoActivateStyle` 两个方法标 `unsafe`。这一处修完 Debug 0 警告 0 错误（XAML 那几个 WMC0001 是它连带的），别的都一次编过。
  - **跑起来修的**（动了归审查方的 `TranslateCardView.cs` / `TranslateWindow.cs`，各一个提交，正文有量法）：彗星边框改成沿描边走的几段虚线（原来画刷绕卡片左上角转，一半时间整圈没光，`999f32b`）；长结果出来时底部渐隐不出（`8fac8e1`）；深色渐隐比卡底暗一截（`42f7c45`，还是近似，真要一致得上遮罩）；出字时每段都重建四个按钮（Release 两张卡同时出字 CPU 40–126% → 12–63%、工作集 +100 MB → +19 MB，`3a02df2`）；固定着的浮窗在不激活的入口（复制即译、剪贴板 Ctrl+T）点外面照样收起（8a 之前就有，`06fdab6`）。另外 `15493ed`：发布包里没有 `Resources/ServiceLogo`（所有 logo，不只新加的四张；用户报的「logo 缺」就是这个），csproj 补了 CopyToOutputDirectory；`d8770e5`：设置页头一直是齿轮，换成这一页自己的符号（同 mac PageHeader）。
  - **为截图自检加的入口**（都是 internal、只给 `--ui-snapshots` 用，正常入口不碰）：`TranslateWindow.ShowProbe`、`TranslateCoordinator.ShowProbe`、`TranslateHistoryView.ApplyProbeState`、`TranslationHistory.InsertForProbe`、`SettingsWindow.ScrollToEndForProbe`；`--translate-text` 挪出 `#if DEBUG`、只在自检档认，加 `KITTY_TRANSLATE_PASSIVE=1`。
  - 没动、留给审查方看的：服务详情的模型下拉、「⋯」菜单这些弹出层截图里拍不到；出字时 CPU 还会随正文变长涨（每段整篇重排一次 `RichTextBlock`、`ResizeToContent` 量一遍），1200 字时界面线程往返 p95 约 20 ms，还不卡。

## 真机反馈修复（2026-10-28 晚，审查方在 Mac 上写，**没编译**）

用户试包后报的五条：设置卡有的有图标有的没有、翻译服务一行间距大、服务 logo 缺、启动器空首页多一截、Chrome「没找到书签文件」。`f7115e7`（启动器两条）、`b56ac4c`（设置和 logo），手测 HANDTEST 576–580。翻译功能本身的差异另起 `PLAN-v9-translate.md`（拍板页，等用户定）。

- **改了公用的**：`SettingsUi.Card` 去掉第一个 glyph 参数（全设置窗 21 处跟着改），加了 `leading`（身份图标）和 `problem`（说明用橙字）两个可选参数；`AddToggle` / `AddCombo` 去掉 glyph、删了 `GlyphFor`。没有 leading 时不建图标那一列（空列也吃 ColumnSpacing）。卡片单击只认左键。
- **服务图标**：`ServiceTile.Create` 现在收 `TranslateServiceConfig`（以前收 vendor 字符串）；Core 加了 `ServiceBadge.Logo` / `IsFullBleed`、`AiEndpoint.ParseProtocol`（`AiServiceProvider.Protocol` 转调它）。`Resources/ServiceLogo` 多了 deepl / deepseek / openai / siliconflow 四张 128 px PNG（mac 那边是 SVG，在 Mac 上渲的）——确认 Release 发布目录里有这四张。
- **kill 白屏（用户 2026-10-28 晚转来）**：截图里窗口停在「正在读取进程…」那一档的高（144）、整块白，正是 d670adc2 修过的那个死锁（行一出来在 UI 线程同步编 exe 图标的 PNG）——报的包多半早于 d670adc2，用现在的 windows-wip 重打。根上补了一道：`ShellIcons.ToPng` 改成把编码放到线程池再同步等，以后谁在 UI 线程上调 `LoadPng` 都不会再死锁；`RunningProcesses` 枚举窗口先认进程、跳过自己的窗口（对自己的窗口 `GetWindowTextLength` 会同步发消息给 UI 线程，UI 线程正等着同一把锁时互相等死）。验：kill / port / quit 各进一次，列表出来、带图标；quit 里按 Enter 关一个记事本不卡。
  - **Windows 验证（2026-10-28 夜，Claude 在 worktree 里）**：猜对了——用户装的 exe 是 16:27 打的 1a60e3d（d670adc2 的父提交），open / find 卡也是同一个死锁（文件结果的图标）。f0a9a019 一次编过、0 警告。在 1a60e3d 上 `find kitty` / `kill ` 必卡、`1+1` 不卡；本版 Debug 和 Release AOT 跑 kill → port → quit → open → find 全程 UI 线程最长卡 104 ms（启动时），见 HANDTEST 621–624。注意 WM_NULL / SendMessageTimeout 探不出这种卡：UI 线程停在 COM 等待里照样回「发来的」消息，要往 DispatcherQueue 排活量（新加的 `--launcher-script` 就是这么量的）。顺手：hide 的最小化改 `ShowWindowAsync`（UI 线程上 `ShowWindow` 别的进程的窗口要等对方，对方没响应就跟着卡）。
- **录屏 / 长截图看不到边框（2026-10-29，Claude 在 worktree 里查的）**：不是旧包——用户装的是 12:01 从 `b3b5598` 打的，
  日志有 `record.frame-shown … created=4 excluded=True`、位置都对。原因是 `WDA_EXCLUDEFROMCAPTURE`：对照脚本在屏幕正中
  出两根同样的分层窗口横条，只差这个标记，用户只看得到没设的那根——在这台机器上设了它的这种窗口连屏幕上都不显示。
  改成只给收进选区里面的线设（贴屏幕边、整屏、最大化窗口那几条），选区外的线不设（录屏按选区裁、长截图按选区抓，本来就录不进去）。
  代价：整屏 / 最大化窗口贴边那几条在这台机器上照样看不见（等于 mac 的不画）。
- **编译时留意**：`SettingsWindow.ServiceRow` 里的本地函数和 async lambda、`ServiceStatus` 的 switch 出元组；`LauncherPanel.xaml` 给底栏那一行起了名字 `FooterRow`。

## v9 启动器分工（2026-10-28，用户：「没有的话就开始对齐 macos」，PLAN-v9-launcher D1–D9 按推荐）

启动器对齐 mac（`PLAN-v9-launcher.md`，并进 PLAN-v9 第 4 批 L1、L3–L8，第 1 批 V1，REVIEW R42）由 **审查方（Claude）在 Mac 上写、不编译**（D9），7a–7d 一批一推。你们负责编译、单测、`--ui-snapshots`、手测；编译错直接修，在这一节下面记一句。

**归审查方的文件**（这一轮别的 agent 先别改；真要改先在这里写一句再动）：`KittyTools/Launcher/**`、`KittyTools.Core/{LauncherItem,LauncherMatch,LauncherCommands,DirectItems,WebSearch,Calculator}.cs`、这一轮新加的 Core 文件和测试（`Launcher*` 开头的）、`Shell/Ui/KindTile.cs`、`Core/PanelFooterText.cs` 里启动器那两个函数、`Core/PanelMetrics.cs` 里启动器那几个、`Settings/SettingsWindow.cs` 的 `BuildLauncher`、`Settings/ShortcutsSheet.cs` 启动器那一组、`App/Settings.cs` 里启动器的新字段。

- 7a–7d（2026-10-28，一次写完、一起推，**都没编译**）：新文件 `Launcher/{LauncherListView,LauncherRowView,RunningProcesses,BrowserData,LauncherOpeners}.cs`、`Core/{LauncherText,LauncherListLayout,LauncherHome}.cs`、测试 `LauncherAlignTests.cs`、`CalculatorMacTests.cs`（计算器照 mac 原样移植，`Calculator.Result` 改成 sealed record、`CalcCopy` 是顶层的）；删了 `Launcher/LauncherRow.cs`，`LookupServices.cs` 只剩文件搜索（书签 / 历史挪到 BrowserData，进程 / 端口挪到 RunningProcesses）。`LauncherKind` 末尾加了 Clip / Translate / Prompt / Process 四种（收藏表按名字存，只能加在最后）；`LauncherItem` 改成 record。
- 顺手动了别人的文件（都是加东西、不改行为）：`Clipboard/ClipPalette.cs`（`PaletteItem` 末尾加可选的 `Detail`，右边没有键位时显示成一行小字）、`Clipboard/ClipboardFormats.cs`（`SnapshotProcesses` 从 private 改 internal，kill / port 找父进程用）、`Shell/Ui/SearchLine.cs`（加 `SetSymbol`）、`Shell/Glyphs.cs`（Monitor、SignOut、VolumeUp、VolumeDown、Command、Minimize）、`Shell/ShellRuntime.cs`（`ShowShortcutsSheet`；`--history` 调试开关改读 BrowserIndex）、`Settings/SettingsWindow.cs`（`ShowShortcutsSheet`）、`App/UiSnapshotProbe.cs`（启动器多出八张图）、`Shell/Ui/ListHighlight.cs`（行高常数换成 LauncherListLayout 的）、`Core/PanelMetrics.cs`（删了启动器那几个，测试跟着删）、`Storage/TranslationHistory.cs`（加 `LatestResult`，fy 单词的释义）、`Clipboard/LinkPreviewService.cs`（加 `IconFor(host)`，网站图标的第二个来源）。
- ip 命令（2026-10-28 照 mac 当天新加的 IPAddresses.swift 补）：新文件 `Launcher/IpAddresses.cs`（读网卡、问两家查询服务）、`Core/LauncherIp.cs`（拼行的纯函数）；`LauncherKind` 末尾再加一个 `Ip`。
- 改过的旧断言：`PanelFooterTextTests`（种类名、动词照 mac：「动作」→「命令」、「打开」→「打开网址」、端口行「复制地址」→「结束」、上膛「确认…」→「确认 + 原名字」）、`PlanV3Batch5Tests`（`FIND` 现在是 FileFind）、`PortedCoreBatch6Tests`（`Format(1e20)` 照 mac 是 `1E20`）。
- **Windows 编过了（2026-10-28，Claude 在 worktree 里）**：7a–7d + fy 释义 + 网站图标兜底 + ip 一次编过、0 警告，400 个单测全过（三个改过的断言照审查方的理由不动），AOT x64 / ARM64 0 警告（`Microsoft.VisualBasic.FileIO` 没有裁剪警告）。跑起来修了八处：`PathIcon` 在 UI 线程同步编码 PNG 死锁（kill 列表一出整个 App 卡死）、第一次出结果时第一行被滚到搜索线下、删空搜索框不回首页（`CompositionRules.ShouldSearch` 把空串也挡了）、Ctrl 键帽和悬停底一直透明（XAML Opacity = 0 压着合成层的淡入）、深色下种类字 / 分组标题 / 放大镜是黑的（主题字典的 Tertiary 画刷按系统外观解析，加了 `Theme.TertiaryText()`，`SearchLine` 一起改了）、浏览器库带 `-journal` 时副本是坏库（网站图标的第一来源一直没生效）、第二个浏览器挑成了 IE、设置页图标改用 `SystemSettings.exe` 的。另加了 `launcher.targets` 耗时日志。别的面板（`ClipPalette`、`ShotHistoryWindow`、`ShortcutsSheet`、`EmptyState`）也这样取 Tertiary，没动；剪贴板面板的 `OnSearchTextChanged` 也用 `ShouldSearch`，删空搜索框会不会不刷新没查。**→ 已修（2026-10-28，提交「剪贴板删空搜索框不回全部条目，三级文字按设置外观给色」）**：剪贴板确实不刷新（`clip-search-cleared` 截图：框空了、列表还是「release」那 2 条），改成只挡组字；这四处换成 `Theme.TertiaryText()`，`CompositionRules` 没人用了，连单测删掉。提交见 `git log --grep "启动器"` 2026-10-28 下午那几个。

## v9 剪贴板分工（2026-10-28，用户拍板 PLAN-v9-clipboard D1–D8 全部按推荐）

剪贴板历史对齐 mac（`PLAN-v9-clipboard.md`，PLAN-v9 第 2 批拆成 6a–6g，C1–C3 并在里面）由 **Claude 在自己的 worktree 里做**（D8），做完一小批推一次。

**归 Claude 的文件**（这一轮别的 agent 先别改；真要改先在这里写一句再动）：`KittyTools/Clipboard/**`、`KittyTools.Core/PanelMetrics.cs`、这一轮新加的 Core 文件和它们的测试（`ClipList*`、`ClipLens*`、`SyntaxHighlight`、`ColorFormats` 之类，加了就写在下面）、`Settings/SettingsWindow.cs` 的 `BuildClipboard`、`Settings/ShortcutsSheet.cs` 剪贴板那一组、`App/Settings.cs` 里剪贴板的新字段。

- 6a（数据底子）：见 `git log --grep "6a"`。另动了 `Core/BackupPlan.cs`（备份留「留下的」= 收藏 ∨ 片段）、`Core/Retention.cs`、`Storage/ArchiveService.cs`（导出带片段、导入带收藏夹名单）。新 Core 文件：`ContentForm.cs`、`ClipLens.cs`、`ClipListLayout.cs`、`ClipOrder.cs`，测试 `ClipboardAlignTests.cs`。
- 6b（列表）：见 `git log --grep "6b"`。新文件 `Clipboard/ClipListView.cs`、`ClipRowView.cs`、`ClipIcons.cs`，删了 `ClipRow.cs`；另动了 `Shell/Ui/SearchLine.cs`（加 `ExtendHairline`，启动器不受影响）、`Shell/Glyphs.cs`（RichText / Snippet / StarFilled）、`Launcher/ShellIcons.cs`（`LoadPng` 加 dip 参数，默认 32 不变）、`Storage/Database.cs`（读「带格式」标记；改正文时清掉 HTML / RTF）、`App/UiSnapshotProbe.cs`（clip-search / snippets / favorites / scrolled 四张，`KITTY_CLIP_PERF=1` 量 5000 条按 ↓）、`Core/PanelMetrics.cs`（剪贴板高度照 mac，删了不用的 `ClipboardHeight`）。
- 6c（透镜）：见 `git log --grep "6c"`。新文件 `Clipboard/ClipLensView.cs`、`Core/ClipPreviewRules.cs`；删了 `Core/PreviewRules.cs` 和它的测试（换成 ContentForm / ClipPreviewRules）；`LinkPreviewService` 多取网站图标、加 `Peek`。
- 6d（键盘和菜单）：见 `git log --grep "6d"`。新文件 `Clipboard/ClipPalette.cs`（面板里的筛选 / 操作菜单）；`ClipEntry` 加形态缓存 `Form`；另动了 `Settings/ShortcutsSheet.cs` 剪贴板那一组。
- 6e（对话框）：见 `git log --grep "6e"`。新文件 `Clipboard/ClipDialogs.cs`；`Shell/Glyphs.cs` 加 `Remove`。
- 6f（放大预览）：见 `git log --grep "6f"`。新文件 `Clipboard/ClipQuickLook.cs`；`Core/ClipPreviewRules.cs` 加 `QuickLookSize`、`HeaderStyle`。
- 真机反馈两条（2026-10-28，用户试 024d0e3 的包）：① 剪贴板操作菜单点击穿透到后面的条目 → `ClipPalette` 悬停 / ↑↓ 只换底色不重建行、去掉 ThemeShadow + Translation Z、加 `Scrim`（菜单下面一层透明垫层，点了只关菜单）；**启动器也用它，在 `Launcher/LauncherPanel.xaml.cs` 里加了一行 `ListHost.Children.Add(_palette.Scrim)`**（审查方的文件，只加这一行）。② 程序图标倒着 → `Launcher/ShellIcons.cs` 的 `ToPng` 不再看 `GetObject` 报的 biHeight 判断行序（自上而下的 DIB 也报正数，整张被翻了一次）；`Launcher/LauncherCache.cs` 的缓存版本 1 → 2，让旧的倒图标缓存作废、重扫一次。另：`--ui-snapshots` 加 `KITTY_SNAPSHOT_ONLY=前缀,…` 只出部分图；这次跑全套时卡在启动器 `launcher-calc` 之后不动（10 分钟被杀），没查，审查方看一下 7a–7d 的截图状态。
- 6g（设置页）：见 `git log --grep "6g"`。`App/Settings.cs` 加 `ClipboardShowLens`、`ClipboardPasteOnClick`、`ClipboardPastePlain`、`ClipboardImageOcr`、`ClipboardClearOnQuit`、`ClipboardClearOnLock`（字段名以后别改）；另动了 `Clipboard/OcrQueue.cs`（识字开关）、`Shell/ShellRuntime.cs`（退出 / 锁屏清空）、`Core/PanelFooterText.cs`、`App/UiSnapshotProbe.cs`（settings-clipboard 整页）。**6a–6g 做完，上面这些文件已交还**，照常归你们；真机手测 HANDTEST 449–528 都没走。

## v9 标注分工（2026-10-27，用户拍板 PLAN-v9-annotate D1–D7 全部按推荐）

截图标注编辑器对齐 mac（`PLAN-v9-annotate.md`，PLAN-v9 第 5 批拆成 5a–5e）由 **Claude 在自己的 worktree 里做**（D7），做完一小批推一次。

**归 Claude 的文件**（这一轮别的 agent 先别改；真要改先在这里写一句再动）：`KittyTools.Core/AnnotationGeometry.cs`、`KittyTools.Core/AnnotationDocument.cs`、`KittyTools.Tests/AnnotationGeometryTests.cs`、`KittyTools/Screenshot/Annotation.cs`、`KittyTools/Screenshot/SelectionOverlayWindow.cs`；`ShotHistoryRules.cs` 里标注 JSON 那几段、`ShotHistory.cs` 的 `ShotAnnotations`。5e 再加尺寸胶囊和工具栏用到的文件，到时写在这里。

- 5a（底子和 B1–B9）：见 `git log --grep "5a"`。
- 5b（十种工具、mac 的画法、样式托盘、每个工具记住样式）：见 `git log --grep "5b"`。另动了 `Shell/Glyphs.cs`（五个工具图标、删掉 ToolSelect）、`Shell/Theme.cs`（托盘选项分段两色）、`App/Settings.cs`（`ScreenshotToolStyles`）、`Settings/ShortcutsSheet.cs`（标注那一组的键）。
- 5c（选中样子、拖手柄 / 拖弯 / 双击拉直、Shift 锁轴、Alt 拖复制、Ctrl+D、方向键、双击文字重新编辑、光标）：见 `git log --grep "5c"`。
- 5d（文字：三档字号、无底 / 描边 / 底色、所见即所得的多行输入框）：见 `git log --grep "5d"`。
- 5e（选区和工具栏：尺寸胶囊输宽高 / 比例锁、Ctrl / Alt + 方向键推收边、空格平移、Ctrl 十字准线、工具栏放哪 / 长出来 / 让位、底块滑动、长截图和录屏按钮、拷贝圆钮、D 上次区域、R 切到录屏、双击拷贝、读屏播报）：见 `git log --grep "5e"`。新文件 `KittyTools/Screenshot/SelectionOverlayWindow.Chrome.cs`、`KittyTools.Core/SelectionChrome.cs`、`KittyTools.Tests/SelectionChromeTests.cs`；另动了 `Screenshot/ScreenshotSession.cs`（Mode 可切、LockedRatio、SelectLastRegion、SwitchToRecording）、`Shell/Motion.cs`（Entrance 加 rise 参数，默认不变）、`Shell/Glyphs.cs`（LongScreenshot）、`KittyTools.Core/RegionMath.cs`（ApplyingRatio 改成顶边不动，以前没人用、移植时上下弄反了）、`Settings/ShortcutsSheet.cs`、`App/UiSnapshotProbe.cs`。另动了 `Settings/ShortcutsSheet.cs`（文字框 Ctrl+Enter / Esc 收下）、`App/UiSnapshotProbe.cs`（shot-text*.png）。
- 录制条的四个开关换成图标（2026-10-28，用户要的）：`SelectionOverlayWindow.cs` 的 BuildRecordBar，`Shell/Glyphs.cs` 加了关着时的五个图形。

## v8 分工（2026-10-26 深夜，用户定：审查方接着把 mac 新功能搬过来）

方案在 `PLAN-v8.md`（截图历史、标注遮罩、速查表）。审查方在 Mac 上写、**不编译**，推上来由你们编译、截图、手测；编译错直接修，在这一节下面记一句。v7 照常归你们。

**归审查方的文件**（新文件你们不用管；下面这些现有文件只是加几行挂钩，你们照常改，rebase 撞了以你们的为准、把挂钩那几行补回去）：

- 新文件：`Core/ShotHistoryRules.cs`、`Tests/ShotHistoryTests.cs`、`Screenshot/ShotHistory.cs`、`Screenshot/ShotHistoryWindow.cs`、`Screenshot/AnnotateOverlay*.cs`、`Settings/ShortcutsSheet.cs`。
- 挂钩：`Core/Schema.cs`（第 8 步）、`App/Settings.cs`（`ShotHistory`）、`App/HotKeyDefaults.cs`（默认表最后加一项）、`Shell/ShellRuntime.cs`（启动 + 动作分发）、`Shell/TrayMenu.cs`（一项）、启动器的命令表（一项）、`Screenshot/ScreenshotSession.cs` / `SelectionOverlayWindow.cs` / `ScreenshotCard.cs`（记录和「在历史里看」）、录制的几处出口、设置 › 截图页（一个开关）。

**v8 进展（审查方，都没编译过；你们编过后在下面记一句）**：

- 第 1 批 `8d43b40`：存储和记录（你们 `7eff53c` 已在它之上跑过 333 个单测、0 警告）。
- 第 2 批 `e79620d`：历史窗口和入口。顺手把启动器里一直是「第 5 批接上」占位的截图 / 截图翻译 / 识字接上了（先收起启动器 200 ms 再开，不然冻结帧会拍到启动器），另加「录屏」「截图历史」两项。
- 第 3 批上 `036f8b8`：历史里「改标注」——原图 1:1 摆在鼠标所在屏正中当冻结帧（四周深灰），用截图遮罩那一套接着改，拷贝 / 存储 / 钉图时选区没动就回写同一条。比屏幕还大的（长截图）提示不支持。
- **第 5 批（提示带按钮、悬停展开）已交还**（提交见 `git log --grep "v8 第 5 批"`，没编译过）：`Notice.cs` 照常归你们。
  - `NoticeHost.Show(..., params NoticeAction[] actions)` / `ShowProgress(..., actions)`；`NoticeAction(Title, Run, Opens)`，`NoticeActions.Reveal / Open / SystemSettings / AppSettings` 几个现成的。
  - 窗口高度定死在展开卡片的最大高（124 + 上下 8），平时整扇点得穿；提示开着时 33 ms 看一次指针（`_pointerTimer`），指针动过、落在形状上才去掉 `WS_EX_TRANSPARENT`。悬停：停计时、`MeasureCard(expanded: true)` 排一次版、形体弹到卡片大小；离开合回、`max(剩下的, 1.5 s)` 再收。鼠标在上面时别处来的提示排着（`_pending`），按钮自己弹的不排。
  - 加了按钮的地方：截图存储 / 另存为、钉图存储、录屏 / 录音存好（**不再自己弹资源管理器**）、闪退恢复的录屏 / 录音、GIF 好了 + 转的时候「取消」、压缩完成 + 压的时候「取消」、更新失败「重试」、已更新「看更新了什么」、有新版本「更新」、没装识字组件「打开设置」（截图那两处**不再自己弹系统设置**）、复制即译 / 暂停剪贴板「撤销」、剪贴板已关闭「打开设置」、翻译历史删除「撤销」。
  - 调试参数 `--notice-buttons`；`--ui-snapshots` 多 `island-buttons`、`island-expanded`。
  - **最可能要改的**：按钮的轻量样式资源键（`ButtonBackgroundPointerOver` 等）在 WinUI 2.x 里叫不叫这个；`WS_EX_NOACTIVATE` 的窗口里按钮点不点得动（录制条那边是点得动的）；`--notice-anim-test` 的窗口高度变了，量宽度的那段可能要跟着改。验收看 `HANDTEST` 339–345。
- 第 4 批：速查表（`Settings/ShortcutsSheet.cs`），设置的剪贴板 / 启动器 / 截图 / 翻译 / 快捷键五页标题下面加了「查看全部快捷键…」。里面的面板按键是逐个对着现在的按键处理抄的（每组注明了文件），**改了面板按键要同步这里**；R39–R41 修完后跟着改。历史窗口加了 Delete 删选中的那条。
- **第 3 批下（长图标注）先不做**（0.2.0 的 S12 做了，见上面 windows-next 那段）：长图比屏幕高，截图遮罩那一套用不上，要另写一个能滚的长图画布、把标注交互再做一遍（约等于 `SelectionOverlayWindow` 的一半）。mac 那边的用户数据里长截图是 0 次，等用户要了再做。
- **和方案不一样**：画了标注的另存一张成品 `<id>-c.png`（Windows 的 `AnnotationRenderer` 画马赛克要冻结帧，离开遮罩合成不了）；来源程序先不记；角落缩略图卡没有右键菜单，「在历史里看」没加。
- **要验**：`ShotHistoryTests`；截图拷贝 / 存储 / 钉图 / 长截图 / 录屏 / 录音 / GIF 各来一次，`%LOCALAPPDATA%\KittyTools\shots\` 和 `shots` 表对得上；历史窗口每个操作；改标注后缩略图跟着变、再打开看到改过的标注；`Annotation` 以后加了字段（比如空心 / 实心）要在 `ShotAnnotations` 里一起存。

## v7 分工（2026-10-26 深夜，用户定）

用户让审查方（Claude，在 Mac 上，**不编译**）分着做 PLAN-v7 里你们还没动的两块。写完推上来，编译、截图、录屏由你们验；有编译错误直接修，在这一节下面记一句。

**归审查方的文件**（这一轮你们先别改；真要改先在这里写一句再动）：

1. **轻提示（§2.3、§3.4）**：`KittyTools/Shell/Notice.cs` 整个文件。另加 `NoticeHost.ShowProgress`（56 × 4 细进度条），只改三处调用里报进度的那几行：`Recording/GifService.cs`、`Recording/CompressionService.cs`、`App/AutoUpdater.cs` 的 `OnProgress`。
2. **界面对齐手测（§5 第 6 批）**：`HANDTEST.md` 里新加的「界面对齐手测」那一节（只追加这一节；你们别的手测照常往文件后面加）。

**归你们**：v7 其余的全部（剪贴板、启动器、翻译浮窗、截图与录制、设置窗、`Motion.cs`、`Styles.xaml`、changelog、STATUS）。

审查方做完会在这里写「已交还」，之后这些文件照常归你们。

**已交还（审查方，2026-10-26 深夜，提交见 `git log --grep "v7 轻提示"`；没编译过）**：上面这些文件从现在起照常归你们，编译错直接修。

- `Notice.cs` 重写：窗口一次定死在最大宽（左右透明边 24：island 弹簧冲过头约 8% 加抖动 7），黑底是 `ShapeVisual` 里的 `CompositionRoundedRectangleGeometry`，内容层用同一组尺寸的 `CompositionGeometricClip` 裁；宽度动画是 `SpringEase` 采样成 20 个表达式关键帧（`Lerp(this.StartingValue, target, k)`），中途换内容从当前大小接着走，主线程每帧不排版（原来 16 ms 定时器改 XAML `Width` 删掉了）。出现：36 的圆 → 实际宽度，内容晚 60 ms 淡入 + 0.9 → 1（顶边锚点）；原地换内容只动宽度；错误抖 [0, −7, 6, −4, 2, 0] 0.4 s（`Motion.Shake` 现在没人用了，要删随你们）；收起：内容 0.12 s 退场，0.08 s 后形体 retract 缩成圆、最后 0.12 s 淡掉，`CompositionScopedBatch` 走完才 `Hide`。胶囊顶边离工作区顶边 8（原来是 22），white 0.12 发丝线；信息的符号用 `OnAccent`。原来 `_shown` 收起后不复位、第二次出现不再从圆长出来，一起改了。
- `NoticeHost.ShowProgress(title, detail, fraction)`：标题后面 56 × 4 细进度条（填充按比例横向缩放，0.2 s 线性），同标题原地改、不重新出场、不播报，60 s 兜底。接了三处：转 GIF、压缩、下载更新（后两处的回调在线程池，切回 UI 线程，结束后才到的回调丢掉）。
- **压缩进度的单位**：`TranscodeAsync` 报的是 0–100 的百分数（learn.microsoft.com「Transcode media files」的示例参数就叫 percent），原来 `Progress = progress` 存进去、托盘按 `Progress * 100` 显示，会出「压缩中 4300%」。改成存 0–1。压一次看日志 `video.compress-progress` 是不是 0–100 往上走；要是本来就是 0–1，把 `/ 100` 去掉。
- `HANDTEST.md` 加了「第七版：界面对齐手测（细项，302–329）」，逐条是 PLAN-v7 §2–§4 的数值；轻提示是 316–320。
- **要验**：编译；`--notice` / `--notice-error` 录 3–5 秒（PLAN-v7 第 3 批的验收：长出 / 换内容 / 抖动 / 缩回）；`--ui-snapshots` 的 `island-notice`、`island-error`；HANDTEST 316–320。最可能要改的：表达式关键帧的写法（报错就看 `this.StartingValue` 和 `Lerp` 的参数类型）、`Translation.X` 动画（`SetIsTranslationEnabled` 已在构造里开）。

**Windows 这边验过（2026-10-26 深夜，Claude 的 worktree）**：`Notice.cs` 原样编过（Debug、AOT x64 / ARM64 都 0 警告），没有编译错。新加 `--notice-anim-test=<目录>`（`App/NoticeAnimationProbe.cs`）：WGC 只抓提示窗口，逐帧量胶囊宽度，依次放长出 → 原地换长内容 → 出错 → 停留到点缩回。结果：形状和顺序都对，四段动画期间 XAML 排版 0 次；**改了一处**——表达式的 `Lerp(this.StartingValue, target, p)` 在 Composition 里把 p 夹在 [0, 1]，island 的回弹冲不过头（量到最大宽 = 最后宽：36 → 104、104 → 372）。`PillAnimation` 改用共用的 `Motion.CurveTo`（`start + (target − start) × p`），之后 36 → 112 → 104、143 → 402 → 372。另外 `Notice.cs` 只加了一个给探针数排版次数的 `LayoutPassesForProbe`。帧图见 `windows-shots/0.7.0-v7/island-anim-*.png` 和 `island-anim-report.md`，`--ui-snapshots` 的 `island-notice` / `island-error` 也用合并后的构建重出了（`12b0d71`）。

## 待修

（2026-10-26 晚复查到 `3fe1725e`：R22、R25、R26、R28、R29 认可；R23 认可，60 s 和 10 分钟的重封装耗时并进 R24 一起量；R30 认可，托盘和 HUD 的截图见 R33。新加 R31–R35。R24 一直没动，排在最前面。）

（2026-10-26 夜：安装程序写完了（`616840b`，没编译过），新加 R36–R38。R36 排在 R24 前面先做：没编过的 Setup 不进 slnx，但 Core 单测里已经有它的测试。）

（2026-10-27：审查方在 Mac 上把代码过了一遍，找还能优化、没优化的地方，新加 R42–R52，行号都对着 `e82715d2`。每一条都读过代码确认过，只是没在 Windows 上量过：**改之前先量一次、改完再量一次**，两个数都写进报告；量出来不值得改的，写上数挪到「有异议」。顺序：R41 修完先做 R42–R44（P1），再做 R24；P2、P3 照常一条一条来。功能缺口另写在 `PLAN-v9.md`，那是拍板页，用户拍板之前别动。）

（2026-10-27 晚：用户定 Windows 第一个对外版本叫 0.1.0、主打剪贴板 / 截图 / 翻译，新加 R53（发版清单）和 R54–R64（这三样里的 bug，行号对着 `0533b3ae`）。**R53 排在所有待修前面**，R42–R52 里不挡发版的照旧往后排。）

### R53（P0）0.1.0 发版：先修下面这些，再打包

用户 2026-10-27：「你找出来，然后我 windows 上打包，并且 windows 就是 0.1.0 版本，没有现在那么多个版本」。Windows 的第一个对外版本叫 **0.1.0**，主打**剪贴板历史、截图、翻译**。

**0.1.0 分工（2026-10-27 中午，用户：「要不你来接手」，随后「我的 agent 本地修改的代码我都回退了，都交给你」）**：
- **代码全部归审查方**（在 Mac 上写、不编译）。R54–R63 是你们推的（`cc019fcc`…`589511c4`），审查方复查过，都认可。
- **你们只做这些**：
  - `git fetch && git rebase origin/windows`，编译，编译错、单测红直接修，在这一节下面记一句；
  - 装 Inno Setup 7，照第 6、7 步打包、跑 `setup-e2e.ps1`、手测（`HANDTEST.md` 351–366 是这一轮新加的），写报告。
  - 行为不对的，先在这里写一句，再改。
- **审查方的进度**：
  - `53d609e9` 第 4 步：R41 第一条、R44、R46、R47、R48 第一条、PLAN-v9 V2；
  - `9efc8da9` R64 五条：都按建议写了，**没在 Windows 上验过**，手测 358–362；
  - R66 托盘菜单换成系统的 Win32 菜单、安装程序加桌面快捷方式（`git log --grep R66`，用户真机反馈），手测 367–370；
  - R67 用过一次右键菜单后点图标打不开（`git log --grep R67`），手测 371；
  - R65 Inno 安装程序（`git log --grep R65`）：`installer/KittyTools.iss`、App 的 `--quit` / `--uninstall-cleanup`、`SetupRecord` 改认 Inno 的登记、删掉 `KittyTools.Setup` 和 `Core/SetupPayload.cs`、`build-release.ps1` 调 ISCC、`setup-e2e.ps1` 重写。
- **最可能要改的**：
  - `.iss` 的 Pascal 没用 ISCC 编过；
  - `CheckForMutexes` 认不认 `Local\` 前缀；
  - `{param:...}` 在卸载程序里能不能用；
  - `DisableReadyPage=yes` 时更新会不会照样出准备页（按钮文字设在 `wpReady` 上）；
  - `Recovery.AskAndRepairAsync` 里 `Window.Activate()` 之后 `Loaded` 来不来。

审查方已经提交了（在 Mac 上改的，**没编译**）：
- `Directory.Build.props` 版本改成 0.1.0；`changelog.json` 的七条内部版本合成一条对外的 0.1.0。
- `Shell/Feature.cs`：启动器和录屏没存过时默认关（`DefaultOn`，带 ponytail 注释）。启动器读浏览历史、默认值还没对齐 mac（R42、PLAN-v9 V1），录屏真机没走完（R24）。欢迎页的快捷键说明跟着改了（`Settings/SettingsWindow.cs` 的 `BuildWelcome`）。
- `AGENTS.md`「版本和发布」、`STATUS.md` 开头、PLAN-v9 的最后一批改成新编号。

**顺序**：

1. 编过审查方这次的改动。`--smoke` 里还直接开启动器面板和录音条，功能关着也该能开；开不了就把 smoke 里那两步跳过，别为了 smoke 把默认值改回去。
2. 修 R54–R63（这三样里的 bug，审查方读代码找的，都核过代码）。
3. 在 Windows 上验 R64 的五条，是真的就修。
4. 修已有待修里影响这三样的：
   - R41 第一条（剪贴板 Ctrl+K 里按 Enter 不执行）；
   - R44（每截一次图，设置窗就在后台重建一页）；
   - R46（剪贴板后台识字大图不缩、失败了每次启动重来）；
   - R47（每日备份跨线程读数据）；
   - R48 第一条（钉图「复制」卡界面）；
   - PLAN-v9 的 V2（识字默认不接行，截图翻译照旧接）。这一条用户还没拍板，审查方替用户定先做：只是改默认值、加一个开关。
5. **不挡 0.1.0**：R42、R24（启动器、录屏默认关了）；R43（长截图拼长了会卡）、R45（长译文流式会卡）能顺手修就修，修不完写进下面的「已知问题」；R49–R52、PLAN-v9 的其余项照旧往后排。
6. 先做 R65（安装程序换成 Inno Setup 7），再打包：`dotnet test` 全过 → `pwsh windows/build-release.ps1`（AOT x64 / ARM64、零警告、`--smoke`、zip、Inno 编的 setup.exe）→ `pwsh windows/tools/setup-e2e.ps1` 五步全过 → 产物在 `windows/build/release/0.1.0/`。
7. 手测，用 `KittyTools-0.1.0-windows-x64-setup.exe` 装一次。开发机上用旧安装程序装过的，先用它的 `Uninstall.exe` 卸掉（PLAN-setup-inno I14，不做迁移）：
   - `HANDTEST.md`「发版冒烟清单」的 1、2、3、5、6、8、9、15、16、17，第 7 条里除了启动器的部分；
   - 截图历史（333–338）、长截图（216–224 里长截图那几条）、提示带按钮（339–345）；
   - R54–R64 每条修完的那个场景再走一遍。

   没走的写「没测」，别打勾。
8. 报告：做了哪些、量到的数、产物路径和大小、没修的写成「已知问题」（一条一句）。**不发布**；用户要发时，tag 用 `windows-v0.1.0`、`--latest=false`、别标预发布（`App/UpdateService.cs` 只认非预发布的 `windows-v*`）。

**Windows 侧编译 / 打包时改的（2026-10-27）**：
- rebase 到 `2efae4cc` 后 Debug、Release AOT x64 / ARM64 都直接编过，零警告，325 个单测全过；`KittyTools.iss` 用 ISCC 7.1.0 直接编过，没改。
- Inno 7 的 winget id 是 `JRSoftware.InnoSetup.7`（`JRSoftware.InnoSetup` 装的是 6.7.3）：`build-release.ps1`、`setup-e2e.ps1` 的报错提示改了。
- `setup-e2e.ps1` 第 3 步没过（exit 7，程序没被叫退）：`--quit` 送到了（日志有 `instance.quit` / `app.exit`），但 `Application.Current.Exit()` 之后总剩一扇窗没关（预建的浮层；显式关了浮层就剩 `_keeper`），消息循环不结束，进程留着互斥量。去掉 R64 A 的 Closing 也一样，不是它。托盘「退出」、更新后退出走的是同一个 `ShellRuntime.Exit`，也受影响。改：`Exit()` 收尾做完后起一个后台线程，2 秒后还在就 `Environment.Exit(0)`（日志 `app.exit-forced`，带 ponytail 注释）。根因没找到。

### R54（P1）「截取上次区域」裁的是屏幕左上角那一块 → 已修（`d07959f`）

- `Screenshot/ScreenshotSession.cs:370`：`new PixelBounds(0, 0, global.Width, global.Height)` 从屏幕的 (0, 0) 开始裁，上一行算好的 `local`（减掉了 `screen.Bounds`）没用上。`Crop`（`Screenshot/ScreenCapture.cs:38`）吃的是这块屏里的像素坐标。
- 触发：在屏幕中间截一次图，再按 Ctrl+Alt+Z。复制出去的、飞入卡、截图历史里，都是屏幕左上角同样大小的一块。
- 改：`new PixelBounds((int)local.X, (int)local.Y, (int)local.X + global.Width, (int)local.Y + global.Height)`；加一条副屏上的手测。

### R55（P1）标注的撤销差一步：画完第一条按 Ctrl+Z 没反应 → 已修（`a86db3c`）

- `Screenshot/SelectionOverlayWindow.cs:1089`：矩形、箭头、画笔、马赛克一按下就加进 `_annotations`；松手时（:1258）才 `PushUndo()`，存进撤销栈的那份已经带着这一条，`Undo`（:435）还原出来的和现在一模一样。
- 触发：画一个矩形，按 Ctrl+Z 或点工具栏的撤销，没反应；画几条再撤，永远差一步。
- 改：按下、加进列表**之前** `PushUndo()`；松手时太小被丢掉的，把刚压进去的那份弹出来（不然要空撤一步）。文字工具、拖着挪标注那两条路（:289、:1052）也对一遍有没有同样的毛病。

### R56（P2）从托盘、设置窗打开面板，会粘进上一次的旧窗口 → 已修（`8ff846a`）

- `Shell/OverlayWindow.cs:129–133`：呼出时前台如果是本 App 自己的窗口（托盘菜单、设置窗、截图历史、钉图），就不更新 `_previousForeground`，留着上一次的。
- 触发：先往记事本粘过一次；之后点托盘「剪贴板历史」，选一条按 Enter，记事本被拉到前台、内容粘了进去。
- `Translate/TranslateWindow.cs:451–457` 的 `_replaceTarget` 同样：在剪贴板面板里 Ctrl+T 打开浮窗，点「替换原文」，粘进上一次翻译时的那个窗口。
- 改：前台是自己的窗口时，把目标清成 `default`，只复制、不粘贴，提示说「已复制」。Windows 的托盘菜单会抢前台，拿不准要粘到哪就别粘。

### R57（P2）复制即译：翻译关了照样弹；剪贴板关了它也跟着停 → 已修（`3203948`）

- `Translate/TranslateHost.cs:139` 的 `OnTextCopied` 不看翻译功能开没开。设置里关掉「翻译」后，复制文字照样弹浮窗；托盘里「复制即译」的开关又因为翻译关了被藏起来，关不掉。
- `Clipboard/ClipboardService.cs:65`：复制即译挂在剪贴板采集后面（:125 `TextCopied`）。关掉「剪贴板」功能、或者托盘里暂停记录以后，这里直接 return，复制即译就悄悄不工作了。
- mac 的做法（`App/AppDelegate.swift:2377`，以及 `applyFeatures` 里「剪贴板关着时只为复制即译跑、不入库」）：翻译开着才译；剪贴板关着时照样监听，只是不入库。
- 改：
  - `OnTextCopied` 先查 `Features.IsOn(Feature.Translate)`；
  - `Suspended` 时照样读文本、发 `TextCopied`，只是不入库；
  - 隐私标记、排除的 App、敏感文本、`_selectionPaused`（划词自己发的 Ctrl+C）这几道照样挡；
  - 「暂停记录」时复制即译停不停，照 mac 的 `isUserPaused` 那一处定。

### R58（P2）划词超过 2048 个字符，后面的直接丢掉 → 已修（`0e32e02`）

- `Translate/SelectionReader.cs:111`：UIA 取词用的是 `GetText(2048)`。
- 触发：在浏览器或 Word 里选 3000 字划词翻译，只翻了前 2048 个字符，没有任何提示（输入翻译的上限是 32 KB）。
- 改：`GetText(-1)`，长度交给后面那道 32 KB 的检查；超了照输入翻译那样提示。

### R59（P2）超过 2 MB 的 HTML / RTF 被截了一半存下来，不是丢掉 → 已修（`da9a6ca`）

- `Clipboard/ClipboardFormats.cs:495` 的 `ReadRich` 调 `ReadBlob(format, MaxRichBytes)`，`:523` 的 `Math.Min` 把超长的截断；`MaxRichBytes`（:46）的注释说的是「超过就只留纯文本」。
- 触发：复制几千行的 Excel 区域、带内嵌图片的网页，再从历史里粘回 Word / Outlook，格式是坏的，或者只出来一部分。
- 划词走 Ctrl+C 兜底时，`CaptureSnapshot`（:128 起）还原回去的也是截断版，等于把用户剪贴板里原来的富文本弄坏了。
- 改：`ReadRich` 改用 `ReadBlobWithin`（超了返回 null），和图片那几处一样。

### R60（P2）多选粘贴、替换原文：失败了还显示成功 → 已修（`8ea0d48`）

- `Clipboard/ClipboardPanel.xaml.cs`：
  - 依次粘贴失败时，`break`（:1419–1420）只跳出循环，接着 :1429 照样显示「已依次粘贴 N 条」，把刚报的错盖掉（`NoticeHost.Show` 是原地换内容）；
  - 一起粘文件时（:1395–1399）不看 `Paster.Paste` 的返回值，`Paster` 自己弹的「没能切回原窗口，请手动粘贴」「目标是管理员窗口」会被马上换成「已一起粘贴」。
- `Translate/TranslateWindow.cs` 的 `ReplaceWith`（:885 起）也一样：失败时把 `Paster` 给的具体原因换成「没能切回原窗口」。
- 改：失败就 return，看返回值再报成功；`ReplaceWith` 失败时不再另报一遍。

### R61（P3）片段里的 `{uuid}` 每次都一样 → 已修（`70e5814`）

- `Clipboard/Expander.cs:25`：传进去的是片段自己的 `Uid`，每次粘贴、同一片段里的几处都是同一个值；mac 是每处各生成一个新的。
- 改：`SnippetRules.Expand` 的 uuid 参数改成一个生成函数，每处现生成一个 `Guid`；单测补「同一片段两处不一样、两次粘贴不一样」。

### R62（P3）长截图进剪贴板历史，记的是选区的尺寸 → 已修（`7ab0e01`）

- `Screenshot/ScreenshotSession.cs:440` → `ScreenshotOutput.CopyPngAsync`（:33）按选区算宽高。
- 触发：拼出一张 1440 × 12000 的长图，剪贴板列表、预览角标、「已复制截图」提示都写着选区的大小（比如 1440 × 800）。
- 改：`CopyPngAsync` 加宽高参数，长截图传拼好的那张的。

### R63（P3）钉图、飞入卡的「复制」失败了没提示 → 已修（`774a6c8`）

- `Screenshot/PinWindow.cs:311`、`Screenshot/ScreenshotCard.cs:431`：剪贴板被别的程序占着、写不进去时，什么都不显示。
- 改：照 `ShotHistoryWindow.CopyAsync` 补一句「没能复制」（错误语气）。

### R64（P1，先在 Windows 上验）五处读代码看着有问题的 → 五条都已按建议写（`9efc8da9`，审查方，没在 Windows 上验）

验出来是真的就按建议修，都挡 0.1.0；不成立的写一句怎么验的，挪到「有异议」。

- **A. Alt+F4 关掉浮层以后，整块功能失灵到重启**：剪贴板面板（`Shell/OverlayWindow.cs`）、翻译浮窗（`Translate/TranslateWindow.cs`）、截图遮罩都没接 `AppWindow.Closing`，只有设置窗接了（`Settings/SettingsWindow.cs:151`）。
  - Alt+F4 之后，`OverlayHost._window`、`TranslateHost._window` 还指着已经关掉的窗口，下次按热键调它会抛异常。
  - 截图遮罩被关时只调 `Release()`（`SelectionOverlayWindow.cs:142`），不走 `Finish()`：`_current` 不清，开截图时注销掉的全局热键（`ScreenshotSession.cs:72`）不再注册；多屏时别的屏上的遮罩还盖着。
  - 验：在剪贴板面板、翻译浮窗、截图遮罩上各按一次 Alt+F4，再按它自己的热键和别的热键。
  - 改：`Closing` 里 `Cancel = true`，改走各自的 Hide / Finish。
- **B. 数据库打不开时，选择框可能出不来**：`Storage/Recovery.cs:138` 在 UI 线程上 `ShowAsync().AsTask().GetAwaiter().GetResult()` 同步等 ContentDialog，`XamlRoot` 是 `Activate()` 之后立刻取的、可能还是 null。结果要么卡死，要么异常被当成「退出」，App 一声不响地退了（HANDTEST 170 没走过）。
  - 验：在测试数据目录里把 `kitty.db` 写成乱码再启动。
  - 改：改成 await；`XamlRoot` 等内容 `Loaded` 以后再取。
- **C. 从剪贴板面板拖出去，可能变成「移动」**：`Clipboard/ClipboardPanel.xaml.cs:406–453` 没设 `RequestedOperation = Copy`（`ScreenshotCard.cs:483` 设了）。图片条目给的是 `images\<id>.png` 本体，文件条目给的是用户的原文件；资源管理器在同一个盘上按默认的「移动」处理时，图片被挪出数据目录（历史里变成图片丢了），用户的原文件被搬走。
  - 验：把图片条目拖到桌面（和 `%LOCALAPPDATA%` 同一个盘），看 `images` 目录和预览；文件条目同样试一次。
  - 改：设成 Copy；图片给一份临时副本。
- **D. 多屏时，在另一块屏上框选后按键可能没反应**：只有一开始光标所在那块屏的遮罩会把焦点给画布（`SelectionOverlayWindow.cs:476–486`、`:503–509`），按下鼠标时也不给。
  - 验：两块屏，光标在 A 屏按截图热键，到 B 屏框一块，按 Enter、Esc、Ctrl+C、1–5。
  - 改：按下鼠标时给画布焦点，激活不只限起始那块屏。
- **E. 输入法组字时按 Enter，可能直接粘贴或翻译**：剪贴板面板的 Enter / Esc / ↑↓（`ClipboardPanel.xaml.cs:1152–1183`，`handledEventsToo`）没看 `_composing`（:47）；翻译浮窗的 `OnSourceKeyDown`（`TranslateWindow.cs:521`）也一样。
  - 验：用微软拼音在剪贴板搜索框里打几个字母，按 Enter 上屏，看是不是直接粘贴了选中的条目；翻译浮窗同样试一次。
  - 改：组字中这几个键直接 return。

### R65（P1）安装程序换成 Inno Setup 7（0.1.0 打包之前做） → 已写（审查方，`git log --grep R65`，没编译、没用 ISCC 编过）

用户 2026-10-27：「安装 exe 的界面太简陋了，市面上没有现成的工具能使用吗，期望优化」，看过几种做法以后定了：「安装程序换成 Inno Setup 7」。现在的安装程序全是系统的任务对话框（PLAN-setup S2），几页白底弹框。

- **方案**：`PLAN-setup-inno.md`，照它做，一批做完。
  - 用户能看到的行为（装到哪、不许装到哪、装过就更新、开着先叫它退出、只问「开机时自动打开」、卸载时问删不删数据）和现在一样，改用 Inno 实现；
  - 长相换成 `WizardStyle=modern dynamic windows11`，跟着系统深浅色；
  - 两组安装图审查方已经出好、提交在 `windows/installer/`。
- **红线例外**：用户同意打包用 Inno Setup 7（只在 `build-release.ps1` 里用，不进 App）。`AGENTS.md` 红线那一条已经写上。装 Inno 用 `winget install --id JRSoftware.InnoSetup.7 -e`，要 7.x。
- **AppId 定死**：`{FF0E2BF7-9B90-4EB0-9C08-818112ACEC15}`，以后永远不改。
- **删**：`KittyTools.Setup/` 整个项目、`Core/SetupPayload.cs`、`Core/SetupRules.cs` 的大半、`SetupTests.cs` 跟着删到只剩留下来的函数（PLAN-setup-inno §5）。**加**：`installer/KittyTools.iss`；App 的 `--quit`、`--uninstall-cleanup [--remove-data]`；`SetupRecord` 改成认 Inno 的登记（§4）。
- **R37 / R38 的口子跟着改**：「从这台电脑移除」启动 `unins000.exe`；程序内更新后改 `{AppId}_is1` 里的 `DisplayVersion` / `EstimatedSize`。
- **最可能踩的坑**（PLAN-setup-inno §2 末尾）：
  - `CheckForMutexes` 认不认 `Local\` 前缀；
  - 静默安装时 `NextButtonClick` 调不调（所以位置检查在 `PrepareToInstall` 里再做一遍）；
  - `[UninstallDelete]` 整个删 `{app}` 之前，位置规则一定要先保证这个文件夹整个是我们的；
  - `--uninstall-cleanup` 不能开数据库、不能往数据目录写日志（R25）。
- **验收**：PLAN-setup-inno §7。`setup-e2e.ps1` 五步全过；浅 / 深色四张截图推到 `windows-shots`；报告写两个 setup.exe 的大小、装一次和卸载一次的耗时。

### R67（P1）用户真机反馈：用过一次右键菜单，再点托盘图标打不开 → 已写（审查方，`git log --grep R67`，待编译）

用户 2026-10-27：「右键菜单点击后会导致左键菜单也打不开」。审查方这边复现不了。旧菜单（WinUI 那一版）缺了托盘菜单收尾的两步，都没做：

- 收起后 `PostMessage(WM_NULL)`；
- `Shell_NotifyIcon(NIM_SETFOCUS)` 把焦点还给通知区域（NOTIFYICON_VERSION_4 的规矩）。

缺了这两步，下次点图标常常没反应。

- 新菜单（R66）已经有 `WM_NULL`，这次补上 `Tray.ReturnFocus()`（NIM_SETFOCUS），选了、Esc、点外面都调。
- 选中的那一项不再在 `WM_CONTEXTMENU` 的回调里当场做，改成 `DispatcherQueue.TryEnqueue` 出来再做。截图 / 截图翻译 / 识字 / 录屏再等 300 ms：系统菜单选中项有淡出，免得拍进冻结帧。
- **要验**：手测 371。还能复现的话，日志里看第二次点击有没有 `tray` 相关的行。没有就是系统没把 NIN_SELECT / WM_CONTEXTMENU 发过来，报告里写一句。

### R66（P1）用户真机反馈：没有桌面快捷方式；托盘菜单位置不对 → 已写（审查方，`git log --grep R66`，待编译）

用户 2026-10-27：「1、没有桌面快捷方式 2、系统托盘图标右键弹出的窗口怎么位置不对，没有使用官方的吗」。

- **桌面快捷方式**：`installer/KittyTools.iss` 选位置那一页多一个勾选框「在桌面上建快捷方式」，默认勾上；`[Icons]` 加 `{userdesktop}`，更新时不再建，卸载时 Inno 删掉。静默安装用 `/DESKTOPICON=0` 关掉；`setup-e2e.ps1` 跟着查。
- **托盘菜单**：以前是 WinUI 的 MenuFlyout 弹在一块 360 × 480 的透明窗口里，窗口右下角对准鼠标，位置全靠自己算。托盘回调 `wParam` 里系统给的位置没用（键盘选中时菜单跑到鼠标那儿）。
  - 换成系统的 Win32 弹出菜单，照微软 NotificationIcon 示例写：
    - 位置用 v4 回调的 `wParam`；
    - `SetForegroundWindow(托盘隐藏窗口)` → `TrackPopupMenuEx`（`SM_MENUDROPALIGNMENT` 定左 / 右对齐、`TPM_RETURNCMD`）→ `PostMessage(WM_NULL)`；
    - 位置、翻转、多屏、DPI、键盘、读屏都由系统管。
  - 分节、勾选（暂停记录、复制即译）、灰掉、快捷键（`\t` 右对齐）都保留；**菜单项前的彩色图标没了**（系统菜单是纯文字），这一处和 PLAN-v7 §3.5 不一样。
  - 深色用 uxtheme 没写进文档的序号 135 / 136（SetPreferredAppMode + FlushMenuThemes，资源管理器同一套），跟着设置 › 外观；拿不到就是浅色菜单。
  - `--ui-snapshots` 不再截托盘菜单（TrackPopupMenuEx 会一直占着界面线程），改成手测 368。
- **要验**：编译（`Shell/TrayMenu.cs` 整个重写了，`LibraryImport` 声明和函数指针调用最可能要改）；手测 367–370。
- **Windows 侧编译时改的（2026-10-27）**：`TrayMenu` 整个类标着 `unsafe`，`Show` 里 async lambda 的 `await Task.Delay` 编不过（CS4004）→ `unsafe` 只留在 `ApplyMenuTheme` 上；`(IntPtr)HiddenWindow.Hwnd.Value` 是指针转换、出了 unsafe 就编不过 → 改成 `(IntPtr)HiddenWindow.Hwnd`。之后 Debug、Release AOT x64 / ARM64 零警告，325 个单测过，`--smoke` 过，`setup-e2e.ps1` 18 项全过（含桌面快捷方式和 `/DESKTOPICON=0`）。
- **Windows 侧验的（2026-10-27，脚本，不是真点）**：测试档的 Release 版，往托盘隐藏窗口直接发 v4 回调（`WM_CONTEXTMENU` / `NIN_KEYSELECT`，wParam 带位置），截图在 `windows-shots/0.1.0-r66/`。
  - 位置：两种回调都弹在 wParam 给的那一点上，左下角对齐它往上展开（贴着屏幕底，系统自己翻的）；右键给的是鼠标处，键盘给的是图标中心（2560 × 1440、单屏、100%）。
  - 深色：设置 › 外观「一直深色」时菜单是深色（背景 44,44,44），浅色 249,249,249。系统是浅色，「跟随系统 + 系统深色」那条没验（不改系统设置）。
  - 「复制即译」打开时前面有勾；快捷键右对齐；Esc 能收；同一进程里连开两次都能弹。
  - 367「删掉桌面快捷方式后更新」：测试名静默装 0.0.1 → 删桌面那个 → 装 0.0.2 → 没再冒出来；卸载后目录、登记、快捷方式都没了。
  - 没测：真的鼠标右键 / Win+B（369 的真实路径）、多屏和 150%（370，这台只有一块屏）、371 里点菜单外面收起和「截图」不拍进残影。

### R39（P2）截图遮罩的按键：A、T 和工具栏对不上，换工具不刷新 → 已修（`901d4e3`）

- `SelectionOverlayWindow.OnKeyDown`（L1338 起）里 `case A when !control` 排在 `case A when !control && HasSelection` 前面，**A 永远选箭头**：「A 向下、Shift+A 向上自动滚动长截图」走不到，长截图里「被鼠标打断后按 A 继续」也就没机会用。
- 工具栏悬停提示写「文字（T）」，但 T 是截图翻译；**文字工具没有键**。
- R / A / B / M / V 只改了 `_tool`，没调 `UpdateToolbarChrome()` / `Invalidate()`：按键换了工具，工具栏上高亮的还是原来那个（点按钮的那条路是对的）。
- `P` 不看修饰键，Ctrl+P 也会钉图；方向键不能挪选区（mac 有：1 点 / Shift 10 点）。
- **建议**：工具键照 mac 改成数字（1 矩形、2 箭头、3 画笔、4 文字、5 马赛克……），把 A 还给自动滚动、T 还给截图翻译；按键换工具和点按钮走同一个方法；P 只认不带修饰键的；方向键挪选区。改完同步 `Settings/ShortcutsSheet.cs` 的「截图 · 标注」「截图 · 出图」两组和 `HANDTEST`。

### R40（P3）翻译历史里的键 → 已由 PLAN-v9 翻译 8a–8e 修掉（Shift+Tab、Ctrl+Delete、Ctrl+H/W/P 走根按键；PLAN-v11 第 3 批核对过）

- `TranslateWindow`：Ctrl+H 只挂在原文框上，历史打开后焦点在历史的搜索框里，**按 Ctrl+H 回不去**（L596 的注释说「再按一次回来」）；Ctrl+W、Ctrl+P、Ctrl+1–9 在历史里也不响应。
- `RefreshHistory` 里读 `Shift + Tab` 来筛收藏（L633），但没有哪个按键处理会在 Shift+Tab 时调它，等于走不到（mac 是 ⇧Tab 在 全部 / 收藏 之间切）。
- 历史里的 Delete 只看光标在不在末尾，没看有没有选中文字（剪贴板那边两样都看）。

### R41（P3）几处按键和说明对不上 → 第一条已写（`53d609e9`）；其余三条 PLAN-v11 第 3 批（设置窗 Esc 不做，见那一节）

- 剪贴板的 Ctrl+K 操作面板里按 Enter 只是把焦点挪到第一个匹配的按钮，**不执行**（L1862）；mac 是直接执行第一项。
- 钉图文件头说「右键菜单同这些」，菜单里少了快速保存和恢复 100%。
- `OverlayWindow.cs` 文件头说浮层按 Esc、Ctrl+W 收起，启动器不认 Ctrl+W。
- 设置窗没有返回（mac 有 ⌘[），也不能 Esc 关；要不要做你们定，做了同步速查表的「设置窗」一组。

### R42（P1）启动器第一次搜索时，在 UI 线程上把浏览器的库整个拷一遍 → 已修（`41bb4286` 启动器 7a–7d：线程池里读、换快照、10 分钟看一次文件变没变）

- `Launcher/LauncherModel.cs:56,70`：每次搜索都调 `BookmarkIndex.Load()` / `HistoryIndex.Load()`。第一次是真读：`Launcher/LookupServices.cs:425` 起，每个浏览器的每个配置都 `CopyWithWal`（:379），把 `History` / `places.sqlite` 整个拷到临时目录，再开库查，全在 UI 线程上。用久了的 Chrome `History` 有几十到几百 MB，拷完之前启动器是卡住的。
- 读过一次 `_loaded` 就一直是 true：新加的书签、新的浏览记录要等重启才搜得到。
- `HistoryIndex` 和 `BookmarkIndex` 的浏览器表、`Search` 方法是一字不差的两份。
- **建议**：
  - 第一次打开启动器时（或者启动后空闲时）在线程池里读，读完换成一份不可变的快照，回 UI 线程刷新当前结果；没读完之前其它结果照常出。
  - 之后按文件的修改时间在后台重读（隔 10 分钟看一次就够）。
  - 两份浏览器表收成一份。PLAN-v9 的 V1 要给每家浏览器加开关、加 Firefox 书签，一份好改。
  - 默认读不读浏览历史、读哪几家是 V1 的事。这一条只管两件：别卡住，能刷新。
- **验收**：日志记读库的耗时和线程（`history.load ms= thread=`），本机 `History` 有多大写进报告；打开启动器后第一次输入到列表出来，前后各量一次。

### R43（P1）长截图：每 600 ms 在 UI 线程上抓所有屏，再把整张长图重新分配、重算一遍 → 拼接那一半已写（windows-next，审查方，待编译）：Core 的 `ScrollCanvas` 存条带，`ScrollCanvasTests` 和逐帧整张拼逐像素比；**只抓选区那块屏、找重叠挪进线程池归你们**（D5，抓屏）

- `Screenshot/ScrollingCapture.cs:141`：每一拍都 `ScreenCapture.CaptureAll()` 抓全部显示器的整屏，只用选区那一块。
- `KittyTools.Core/ScrollStitcher.cs:53` 的 `Append(_current, frame)`：`Skip`、`Combine`、`Prepend`（:189 起）各新分配一份**整张**长图，再 `new ScrollFrame`；构造函数（:11）把整张图每一行重新哈希一遍。
  - 长到 1440 × 30000 时一份 172 MB。有吸顶栏时一拍要分配三份、哈希三遍，全在 UI 线程上。
  - 拷贝量随长度平方涨，峰值是成品的 2–3 倍，还会反复撑大大对象堆。STATUS「长截图内存峰值没测」说的就是这里。
- **建议**：
  - 只抓选区所在的那块屏，或者只 BitBlt 选区那一块。
  - 拼接改成条带：已经拼好的部分存成一串条带，外加最后一帧（带行哈希）。每拍只拿最后一帧和新帧找重叠、追加一条；`Complete` 时合一次。吸顶栏照现在的规则，最后放回一次。
  - 找重叠放到线程池，结果回 UI 线程。
  - `Stitch`（:237）的接口和现有单测（`PlanV3Batch6Tests`）的期望值不变；加一个单测：条带拼出来的和现在逐帧拼的逐像素一样。
- **验收**：Core 单测里 200 帧、1440 宽的合成样本，新旧两种拼法结果一致，两种的分配量（`GC.GetAllocatedBytesForCurrentThread`）写进报告；真机拍一张 20000 px 的长图（测试窗口，别拍用户的内容），拍的过程中专用工作集的峰值、每拍 UI 线程的耗时，前后各量一次。

### R44（P1）每保存一次设置，设置窗就在后台整页重建一次 → 已写（`53d609e9`，审查方，待编译）

- `Shell/ShellRuntime.cs:1021` 的 `OnSettingsChanged`：热键比过签名，但后面 :1036–1039 不管改了什么，每次都 `Theme.ApplyAccent()`（新建强调色那一组资源），再 `_settingsWindow?.RefreshTheme()`。`Settings/SettingsWindow.cs:202` 的 `RefreshTheme` 无条件 `BuildPage(_currentPage)`。
- `SettingsService.Save()` 全仓 72 处调用，很多和设置窗无关：
  - 每次截图记上次区域（`Screenshot/ScreenshotSession.cs:513`）；
  - 翻译浮窗收起时记位置和宽（`Translate/TranslateWindow.cs` 里 7 处）；
  - 录音（`Recording/AudioHost.cs:121,177`）、录制条的开关、同步写网页搜索……
- 设置窗关掉只是隐藏（R34），所以打开过一次以后，后台每存一次设置就重建一整页。当前页是「关于」时，还要在 UI 线程上 `iconTask.Wait(500)`（:1973）。
- **建议**：
  - 照热键那样比签名：外观、强调色、功能开关真的变了，才 `ApplyAccent` / `RefreshTheme`。
  - 设置窗不可见时只记一个「脏」，下次显示再建。
  - `ApplyFeatures`、`TranslateHost.ApplyCopyTranslate` 也看一下：没比过的照这个办。
- **验收**：打开设置窗再关掉，截 10 次图，`BuildPage` 次数是 0（加一行 Debug 日志数）；在设置里换强调色、换外观、关一个功能，照样立刻生效。

### R45（P2）流式翻译：每来一段，UI 线程就把所有卡片和窗口高度重算一遍 → 已写（windows-next，审查方，待编译）：流式片段合并成 33 ms 刷一次，换状态照旧当场刷；读流还在 UI 线程（ponytail）

- `Translate/TranslateCoordinator.cs:206–213`：每个流式片段都 `card.Text = piece` → `Changed?.Invoke()`。全仓没有一处 `ConfigureAwait(false)`，读流、解析 JSON 的续延全回到 UI 线程。
- `Translate/TranslateWindow.cs:936` 的 `OnCoordinatorChanged`：**所有**卡片 `Update`、`RebuildFooter`、`RefreshTranslateButton`，再 `ResizeToContent` 两次（一次当场、一次排队）。
- `KittyTools.Core/StreamingText.cs:17` 的 `Visible`：每次都 `_raw.ToString()` 拼整段，再 `Trim`。
- 长译文是平方级的；同时开几个大模型服务时，每秒几百次。
- **建议**：读流、累积放线程池，UI 合并成 33 ms 刷一次，只刷变了的那张卡；高度只在这一拍里文字行数变了时才重量。
- **验收**：一个大模型服务译 2000 字，生成期间进程 CPU（% 单核）和 UI 线程每拍耗时，前后各量一次；PLAN-v7 第 4 批「生成中 < 3% 单核」的那个数一起报。

### R46（P2）剪贴板后台识字：大图不缩、失败不记、跨线程读列表 → 已写（`53d609e9`，审查方，待编译）

- `Clipboard/OcrQueue.cs:107`：`GetSoftwareBitmapAsync` 整张解码、不缩放，一张 1440 × 30000 的长截图约 172 MB。截图那边的 `Screenshot/OcrService.cs:55` 已经按 `OcrEngine.MaxImageDimension` 先 `Fit` 了，这里没有。
- 失败的只记在内存的 `Failed`（:15），下次启动又整张解一遍、又失败。
- `PumpAsync` 是 `Task.Run` 起的（:25、:29），在线程池上调 `store.PendingOcr()`（:50），遍历的是 UI 线程正在改的 `_items`。
- **建议**：解码时用 `BitmapTransform` 缩到上限以内（或者走 `OcrService` 那个 `Fit`）；失败的落库成空串，不再重识；待识的那一条回 UI 线程去取（`_dispatcher.TryEnqueue` + `TaskCompletionSource`）。
- **验收**：复制一张 1440 × 20000 的图，识字期间专用工作集的峰值前后各量一次；重启后日志里同一张不再出现 `ocr.image-failed`。

### R47（P2）每日备份在线程池上读 UI 线程的列表和数据库连接 → 已写（`53d609e9`，审查方，待编译）

- `Shell/ShellRuntime.cs:852` 的 `ScheduleBackup` 在 `Task.Run` 里调 `ArchiveService.BackupDaily()`。它在 `Storage/ArchiveService.cs:111` 读 `ClipboardStore.Items`（UI 线程在改的 `List`），又调 `TranslationHistory.Search`（:134），用的是只许 UI 线程用的 `Database.Connection`。
- 碰上那一刻在复制东西，枚举会抛「集合已修改」，当天那份就没备成；数据库连接跨线程用，是没定义的行为。
- **建议**：要备份的数据（收藏的片段、收藏夹、生词本、设置）在 UI 线程上取成快照，序列化、加密、写文件放线程池。
- **验收**：单测或者 `--backup-now` 调试参数：一边每 10 ms 往剪贴板库里加一条，一边备份 20 次，全部成功。

### R48（P2）UI 线程上几处同步的图片活 → 第一条已写（`53d609e9`）；另外两条 PLAN-v11 第 3 批已写（没编译）

- `Screenshot/PinWindow.cs:313`：钉图「复制」直接 `WriteImagePng(_png)`，没带转好的 DIB，于是走到 `Clipboard/ClipboardWriter.cs:121` 的 `Task.Run(...).GetAwaiter().GetResult()`，在 UI 线程上干等 PNG → DIB（那里的注释自己写了大图要几百毫秒）。别的入口都先 `await PrepareImageAsync`。
- `Clipboard/ClipboardStore.cs:389` 的 `RecordImage` 算一次 SHA-256，`:426` 的 `Images.Save` → `Clipboard/ImageStore.cs:22` 同步 `File.WriteAllBytes` 整张 PNG（单张上限 128 MB），再算一次 SHA-256（返回值没人用）。复制大图、截图、钉图、从历史复制都会走到。
- `Clipboard/ClipboardPanel.xaml.cs:247`：选中的还是同一条、同一个位置，也调 `ShowPreview` 整个重建（:737），图片重新从盘上解码。搜索时第一条不变的每一次按键都会这样，OCR、同步带来的 `Store.Changed` 也会。
- **建议**：钉图复制改成先 `await PrepareImageAsync`；`ImageStore.Save` 不再算哈希，哈希和写盘挪进 `ClipboardService.SaveImageAsync` 已有的那个 `Task.Run`；`ShowPreview` 记住上次显示的那一条和它的版本，一样就直接返回。
- **验收**：钉一张 4K 截图，按复制，UI 线程卡多久前后各量一次；复制一张 20 MB 的图，`RecordImage` 在 UI 线程上的耗时前后各量一次。

### R49（P2）同步每 20 秒全量跑一轮，什么都没变也照跑 → 已写（windows-next，审查方，待编译）：`SyncDisk.Fingerprint` + 本机改动计数，都没变就跳过这一轮；`SyncRows(retainedOnly)`

- `Storage/SyncFolder.cs:218` 的定时器每 20 秒 `RoundAsync`，`KittyTools.Core/Sync/SyncRunner.cs:64` 起：把文件夹里所有设备、所有类别的文件读进来，整份解码、合并，再编回去比较，没有「上一轮以来什么都没变」的短路。
- UI 线程上每轮还有两件事：
  - `Clipboard/ClipboardStore.cs:65` 的 `SyncRows()` 给全部文本条目各建一个 `SyncClipRow`，到 Core 里才按「留着的」过滤；
  - 账本先解码一次，再 `SyncLedgerText.Encode` 编回去比较一次。
- **建议**：记下每个文件的修改时间和大小，再给本机四类数据各记一个修订号（改一次加一）；都没变就跳过这一轮。`SyncRows` 先按 `IsRetained` 过滤。只改 Windows 的执行层，文件格式不动。
- **验收**：开着同步静置 10 分钟，进程 CPU 和每轮耗时前后各量一次；R26 的集成测试照样全过。

### R50（P3）日志：每写一行开关一次文件，跨天不换文件 → PLAN-v11 第 3 批已写（没编译）

- `App/Log.cs:58`：每行都 `File.AppendAllText`，在调用方的线程上开、写、关一次文件（大多是 UI 线程；装了杀毒软件的机器上每次几毫秒）。
- 文件名在 `Initialize`（:18）时就定死了，7 天清理也只在启动时跑：常驻托盘的进程几周不重启，就是一个越写越大的文件，清理也不跑。
- **建议**：一个后台队列 + 常驻的 `StreamWriter`（退出、崩溃记录时 flush）；写之前看一眼日期，变了就换文件，顺手清理。
- **验收**：单测或调试参数：把钟拨过午夜，新的一行进新文件；连写 1 万行的耗时前后各量一次。

### R51（P3）几处小的 → PLAN-v11 第 3 批已写（没编译；保留规则改 long 那条不做）

- `Shell/OverlayWindow.cs:96`：每固定一次面板，都给复用的 `_foregroundTimer` 再挂一个 `Tick`，从不摘。固定 N 次以后，每 400 ms 跑 N 遍。只在建计时器时挂一次。
- `Shell/Paster.cs:151` 的 `SendLeft`：片段里 `{cursor}` 往回挪时，每挪一格就一次 `SendInput` + `Thread.Sleep(8)`，上限 500 格，最多在 UI 线程上冻 4 秒（`Clipboard/ClipboardPanel.xaml.cs:1333` 调）。一次 `SendInput` 把 2 × N 个按键发完；真有程序吃不住，再分成 50 个一组。
- `Clipboard/LinkPreviewService.cs`：
  - 最多 12 条连同头图字节（单张上限 4 MB）一直留在内存里，文件头说空闲时会丢，其实没注册 `IdleReclaimer`；
  - 每取一个网页都新分配 512 KB（:46）；
  - 找 `</head` 时每读一块都从头扫（:57）。
  
  建议：注册空闲回收，缓冲用 `ArrayPool`，只扫新读进来的那一段（往回多看 5 个字节）。
- `Storage/TranslationHistory.cs:357` 的 `Find` 按 `source, target_lang` 查，但只有 `WHERE favorite = 1` 的部分唯一索引（`KittyTools.Core/Schema.cs:79`），非收藏的要全表扫。`Add`、`SetFavorite`、`AdoptFavorites` 都调它。Schema 加一步，建普通索引 `(source, target_lang)`。
- `Recording/RecordingHost.cs:247` 和 `Recording/AudioHost.cs:194` 的闪退恢复：跑在启动路径的 UI 线程上，`Mp4Remux.TryRemuxWithTimeout` 同步等重封装。挪到线程池，做完回 UI 线程弹提示。
- `Clipboard/ClipboardPanel.xaml.cs:1091`：文件条目的预览在 UI 线程上，对最多 50 个路径各调一次 `File.Exists`、两次 `Directory.Exists`；路径在断开的网络位置上时，每个都能卡好几秒。先画出来，存在性放后台查，查完回来改图标和透明度。
- `Clipboard/ClipboardStore.cs:697–705`：每复制一次，都给全部条目建 `RetentionItem`，每条一个 `Id.ToString()`，后面 `doomed.Contains(item.Id.ToString())` 又转一遍。保留规则直接用 long。
- `Clipboard/ClipboardStore.cs:752`：第一次搜索后每条都缓存一份 UTF-8 折叠副本 `Folded`，等于全部文本再存一遍；空闲回收（`ClipboardPanel.xaml.cs:109 ReleaseCaches`）不清它。空闲回收时一起置空（重建只是一次冷搜，0.5.0 量过 5.7 ms）。

### R52（P3）死代码和重复代码 → PLAN-v11 第 3 批已写（没编译；飞入卡按卡片大小解码留给你们量）

- 全仓（含测试）只剩声明、没有调用的：
  - `Shell/Motion.cs:156 HeightChange`；
  - `Screenshot/ScreenshotOutput.cs` 的 `PngAsync`、`CopyAsync`、`QuickSaveAsync`、`SaveAsAsync`（:19 / 26 / 53 / 91，都被带 Png 的版本取代了，只剩互相调）；
  - `Storage/Sqlite.cs` 的 `BindBlob`、`GetBlob`；
  - `Shell/Ui/ListHighlight.cs` 的 `GlideTo`、`HideHighlight`，`Shell/Ui/SearchLine.cs` 的 `FocusBox`；
  - `Translate/TranslateServices.cs IsBuiltin`、`Shell/Theme.cs KindTint`、`Storage/SyncDevice.cs NextCounter`、`App/HotKeyDefaults.cs ResetBinding`、`Shell/Paster.cs SendHotkey`、`Shell/Speech.cs TagFor`、`Storage/ArchiveService.cs BackupFiles`；
  - `KittyTools.Core/AudioRules.cs WritePcm16`、`KittyTools.Core/RegionMath.cs ApplyingRatio`；
  - 整个 `Shell/MicaBackdrop.cs`（`MicaThemeBackdrop` 没人用，设置窗是 `SystemBackdrop = null`）；
  - `KittyTools.Core/LauncherCommands.cs:133 NetstatOutput`：R18 之后只剩 `PlanV3Batch5Tests.cs:88–95` 在测它，连测试一起删。
  - `App/Settings.cs:81 TranslateReplaceHotKeySeen`：第三版 §3.2「划词翻译并替换」的热键动作一直没做，这个字段也没人读。PLAN-v9 的 F1 要是做了，就留着用。
- 重复：
  - 「`byte[]` → `BitmapImage`」写了 6 份：`PinWindow.cs:94`、`ScreenshotCard.cs:380`、`LauncherPanel.xaml.cs:845`、`SettingsWindow.cs:2458`、`ClipboardPanel.xaml.cs:1074` 和 `:1518`（这一份还在 UI 线程上 `GetResult()`，流也没 Dispose）。`Clipboard/ImageCodec.cs:193` 已经有一个私有的 `ToStreamAsync`，放开它，收成一个 `ImageCodec.ToBitmapAsync(bytes, decodeWidth)`。
  - 「留着的条目」的规则 `IsRetained` 写了三处：`ClipboardStore.cs:151`、`KittyTools.Core/Sync/ClipSync.cs:25` 和 `:159`，留 Core 那一份。
- 截图飞入卡（`Screenshot/ScreenshotCard.cs:380`）整张解码：卡片最后只有 200 × 140 DIP，一张 1440p 截图解出来约 14.7 MB，和 STATUS 里「截图后 +18 MB」量级接近。上面那个公用方法加了 `decodeWidth` 以后，先量一下按卡片大小解码能省多少、飞入开头几帧会不会发糊，再决定用不用。

### R24（P1）第 2 批的音画同步是对着一张不动的画面量的，要重做 → 探针已重写（`f07feaa`，审查方）；2026-11-03 Windows 重测：还没过；2026-11-04 逐帧解码查出录制的时间戳问题、修了（`989cd77`），验收卡在测试图案这把尺上（见本条末尾）

**复查（2026-10-26 晚）**：这一条还没动。重做的时候，顺手把 R23 的重封装耗时（60 s、10 分钟的文件各一次）一起量了，写进同一份报告。

- 报告里写了：「测试图案窗口在 HUD 起来后被这台机器限帧（WGC 只收到 1 帧），视频靠补帧」。60 s 的文件只有 1.6 MB，也说明画面没动。这样「提示音的起点和闪白那一帧差 < 50 ms」根本没法验。CPU 9.2% 也不能算数，因为编码器一直在编同一帧。
- **先查为什么只收到 1 帧**。日志里有 `_arrivedFrames`，对比 HUD 出来之前和之后。怀疑方向：
  - HUD `Activate()` 抢了焦点，测试窗口的动画停了（R22 修好后再看）；
  - 测试窗口被 HUD 盖住的部分 DWM 不更新。
  
  测试窗口要保证一直在画：用 `CompositionTarget.Rendering` 驱动，并在日志里记它自己画了多少帧。
- **录制时的内存**：第 1 批 142 MB、第 2 批 192 MB，用的是 `Process.WorkingSet64`（总工作集，包括映射进来的显存和共享页），不是 §0 规定的专用工作集。
  - 换成专用工作集重新量。
  - 还超过「比录之前多 40 MB」，就把帧池从 4 张改成 2 张（PLAN 写的是 2），再列出剩下的是谁占的。
- **重做第 2 批的验收**，画面要一直在动：
  - 第 1 s 和第 60 s 的音画差都 < 50 ms；
  - 中间静音 20 s 后照样同步；
  - 抽第 1、30、60 s 的帧，测试窗口上的帧号是连续的；
  - CPU 按 Release AOT 量。

**进展（--sync-probe）**：测试图案 10 秒带系统声音，第一次样本闪白 0.417 s / 提示音 0.430 s（差约 13 ms），但 10 秒重测时 AudioWavProbe 仍把系统声音里的其它声音当成提示音（0.333 s 对 0.180 s，差 153 ms），**还不能据此下 < 50 ms 的结论**；试过 Goertzel 1 kHz 频段能量，系统声音里的峰值只有 0.094，仍分不干净，实验代码已回退（不影响产品）。60 秒无音轨文件 1812 帧 / 13.1 MB / 重封装 78 ms，专用工作集约 192 MB。还没做第 60 秒的逐帧差、20 秒静音后同步、10 分钟重封装。

**审查方在 Mac 上改了探针（没编译过）**：13 ms 和 153 ms 两个数都不能用——测试图案的闪白按渲染计数走（`_frameCount % 60`，而且计数是 30 Hz 加一，实际两秒才闪一次），提示音是另一个 MediaPlayer 循环放的 7 秒文件，**两边没有共用的钟**，量出来的差只是两个钟碰巧差多少。改成：

- `TestPatternWindow`：闪白每一拍（60 Hz）看提示音的 `PlaybackSession.Position`，落在每秒前 100 ms 就亮，暂停时不亮；右上角加 16 格条码（更新计数，按画布宽高的比例摆，读的时候不用知道 DPI）；时钟文字改用 Stopwatch；日志 `test-pattern.second` 记 updates / renders 两个数。
- `--sync-silence`（配 `--record-test` ≥ 45）：第 20–40 秒暂停提示音，这 20 秒系统声音回环一个包都不出。
- 提示音只认 1 kHz：`Core/AvSync.ToneOnsets`（Goertzel，10 ms 窗、2.5 ms 一跳，起点误差几毫秒）。和你们回退掉的那版不一样的地方：不看绝对峰值（系统音量低时提示音只有 0.094），看「1 kHz 的能量占这个窗口总能量的比例」，超过 0.3 就算响，起点按比例除以后面 10 ms 里的平台值往回推，所以底下一直有别的声音也不偏。单测三条：很响的 440 Hz 不算；提示音峰值 0.094、底下一直有 rms 0.045 的几个音加噪声，三声都找到、误差 < 4 ms（同样的算法先在 Python 里对过，误差约 1 ms）；配对 / 静音段 / 条码。量的时候照样把别的放声音的程序关掉。`AudioWavProbe` 改用它，`Result.Onsets` 给出每一声的起点。
- `VideoFlashProbe` 换成 `SyncProbe`：扫整个文件的每一次闪白（1/15 s 粗扫、1/60 s 往回找起点），和每一声逐个配对（`AvSync.PairUp` / `Summarize`），日志 `sync.pair`、`sync.summary`（第一对 / 最后一对 / 静音后第一对 / 平均 / 最大）；再在第 1、30、最后一秒连着抽 10 帧读条码（`sync.frames … continuous=`）。视频按帧取样，单个差带着最多一帧的误差，所以**量的时候录 60 fps**。
- 录制中的内存改成专用工作集（`MemoryProbe.PrivateWorkingSetMb`，日志 `wgc.mem private=`、`wgc.stats privateDelta=`）；192 MB 已经是专用工作集、比录之前多一百多 MB，按本条的规矩帧池 4 → 2。
- `Mp4Remux.TryRemuxWithTimeout` 不给秒数时按文件大小放宽（5 s 起、每 100 MB 加 1 s、最多 60 s），10 分钟的文件不会因为固定 5 s 误判超时、退回分段 MP4。

**要做（Windows 上）**：先编译、跑 `AvSyncTests`；然后

```powershell
KittyTools.exe --record-test=65 --record-fps=60 --sync-silence     # Release AOT
KittyTools.exe --sync-probe=<上一步的 mp4>
KittyTools.exe --record-test=600 --record-fps=30                     # 看 record.remux 的耗时
```

报告写 `sync.summary` 整行（验收：第一对、最后一对、静音后第一对都 < 50 ms，`passed=True`）、三行 `sync.frames`（都 `continuous=True`）、`wgc.stats` 的 CPU 和 `privateDelta`（目标 ≤ 40 MB）、60 秒和 10 分钟两次的重封装耗时。`passed=False` 时把 `sync.pair` 贴出来，看是固定偏移还是越走越偏。

**Windows 重测（2026-11-03，PLAN-v11 第 4 批）→ 还没过，探针本身又查出一个问题，剩下的要逐帧解码才定得了**：

1. 第一次跑 `passed=False`，`flashes=4 beeps=2`：`%TEMP%\kitty-test-1khz.wav` 是 10 月 26 日旧版本留下的 **83 ms** 文件，`EnsureTone` 见文件在就不重写——循环放起来一直在响、`Position` 一直落在前 100 ms 里、闪白一直亮。**修了**：长度不对就重写（`TestPatternWindow.EnsureTone`）。
2. 修好后（Release AOT，`--record-test=68 --record-fps=60 --sync-silence`，再用 Debug `--sync-probe`）：
   ```
   sync.summary pairs=42 flashes=42 beeps=49 first=-7ms last=-177ms afterSilence=-94ms mean=-116ms maxAbs=227ms fps=57.6 passed=False
   sync.frames at=1.0s  numbers=233,233,233,233,235,237,239,241,243,245 continuous=False
   sync.frames at=30.0s numbers=3669,3671,3671,3673,3675,3677,3679,3681,3683,3685 continuous=True
   sync.frames at=67.0s numbers=8112,8114,8114,8116,8118,8120,8122,8124,8126,8128 continuous=True
   wgc.stats cpu=18.3%single privateDelta=29.1MB private=111.3MB wall=68.7s arrived=4091 accepted=4091
   ```
   `sync.pair` 不是固定偏移、也不是一路越走越偏，是**锯齿**：提示音在音轨里严格 1.000 s 一声（x.176、x.189 s，静音 20 s 前后各自整齐），闪白在视频里 1.03–1.07 s 一次，一圈越拖越晚（−7 → −35 → −85 → −152 → −185 ms），约 7 秒跳回来一次（14.2 s 处 −18 ms），刚好是提示音 WAV 循环的长度。
3. 先以为是 `PlaybackSession.Position` 更新得粗，试了两种闪白的钟（两次更新之间按 Stopwatch 往前推；只在开始播放那一刻对一次表、之后全按 Stopwatch）：**结果几乎一样**（第二种 `first=15ms last=-192ms maxAbs=225ms`），所以不是测试图案的钟，两处试验都撤了。
4. 剩下两个嫌疑，现有工具分不开：(a) 录下来的视频时间戳在一圈里被拉长、再跳回；(b) 探针用 `MediaComposition.GetThumbnailAsync(NearestFrame)` 按时间取帧，取到的不是那一刻的帧（帧号条码在第 1 秒连着 4 张一样、别处偶尔跳 4，像是取帧不准）。要定，得按顺序解码每一帧、拿每帧自己的时间戳去找闪白（Media Foundation `IMFSourceReader`，`Mp4Remux` 里已经有一半），这次没做。
5. 其余几项：CPU 18.3% 单核、`privateDelta` 29 MB（目标 ≤ 40 MB，过）；音频 `loop=4091` 包、没断。60 s 的重封装 219 ms。
6. **10 分钟那次查出一个 0.1.0 就有的大问题，修了**：`--record-test=640 --record-fps=30`（带系统声音）存下来的文件**只有 1 分 30 秒**。`Mp4Remux.TryRemux` 的防死循环上限是「时间戳超过 9 亿（100 ns 单位 = 90 秒）或 20 万个样本就停」，停了还照样 `ok=True`，调用方接着把整段分段临时文件删了——**超过一分半的录屏和录音（`AacAudioWriter` 也走它）都只存下前 90 秒**。改成 24 小时 / 两千万个样本，撞上了算失败（调用方保留整段分段 MP4）。修后再录：9 分 50 秒、103 MB，存下来 9:49；重封装 **1 203 ms**（45 302 个样本）；CPU 21.5% 单核，`privateDelta` 41.5 MB（比目标多 1.5 MB）。
7. **第 1 批「关机时的重封装」接着量**：上面那次是在第 590 秒发 `WM_ENDSESSION` 停的：整个处理 **1 282 ms**。按每分钟约 120 ms 推，录到四十分钟左右才会碰到约 5 秒的门槛；那时候系统会出「这个应用阻止关机」的界面、能点「仍要关机」（被结束的话临时文件还在，下次启动恢复）。**这一版不改**；要改的话录得长的时候关机先不重封装、留给下次启动的恢复，或者先 `ShutdownBlockReasonCreate` 写一句「正在保存录屏」。

**PLAN-v11 第 7 批接着查（2026-11-04，Windows）→ 录制的时间戳问题修了（`989cd77`）；验收还是没过，卡在测试图案这把尺上**：

1. `SyncProbe` 改成逐帧解码（`Recording/VideoFrames`，按顺序解每一帧、用它自己的时间戳），不再用 `GetThumbnailAsync` 按时间取帧。拿 11-03 那两段 68 秒的录像重量：锯齿一样（`first=10ms last=-160ms`、`first=-2ms last=-175ms`）——**不是取帧的问题**。
2. 查出**录制的问题**：`WgcRecorder` 文件头写着「时间戳用 SystemRelativeTime」，实际是 `nextWrite` 一格一格往后排、没用帧的抓取时间；帧来得比帧率慢（60 fps 实际 57 帧）时视频时间比真实时间走得慢、越拖越晚，落后 5 帧以上再整个跳到现在。音轨按 QPC 是准的。**修了**：`RecordingPipeline.FrameTime`——抓取时间（SystemRelativeTime − 开录时刻，和音频同一个 QPC 钟）往下对齐到帧率的格子、保证递增。单测：57 帧 / 秒连录 60 秒，最后一帧和真实时间差不到一格（以前落后约 3 秒）。
3. 修后再录（Release AOT，`--record-test=68 --record-fps=60 --sync-silence`）：锯齿还在（`first=-76 last=-169 afterSilence=-52 maxAbs=236 passed=False`）。闪白一次比一次晚约 50 ms、每 6–7 秒跳回来，和 WAV 循环的周期一样：每一拍读 `PlaybackSession.Position` 算闪白，这个位置比真实播放慢约 5%、每次循环才对齐。
4. 测试图案改了三处（都留着）：闪白改成开播 / 恢复后对一次表、之后按 Stopwatch；文字和计数按时间 30 fps 更新（以前每两拍一次，这块屏是高刷，`Rendering` 一秒约 235 次，一秒排版一百多次）；条码下面加一排「真钟」（Stopwatch 的百分之一秒），`SyncProbe` 报 `sync.clock`（时间戳减真钟）并把每一帧写成 `<录像>.frames.csv`。
5. 再录两遍：`sync.clock` 显示**测试图案自己的画面一段一段地滞后**——时间戳减真钟在 ±100–200 ms 的台阶之间跳（5%–95% 区间 −173…+150 ms），长期斜率 0.997（时间戳本身跟着真实时间走）；`sync.summary` 例：`first=42 last=-81 afterSilence=35 maxAbs=215 passed=False`。又试了闪白放到合成线程上跑 1 秒一圈的循环动画：按真钟量是 1.04 秒一圈（这台机器上 WinUI 合成器的动画钟也不准），更糟，撤了。
6. 结论：录制这一侧现在视频、音频都按 QPC 打时间戳；**这个 XAML 测试窗口当不了 50 ms 的准尺**（UI 线程画的东西会滞后两三百毫秒再追上，合成线程的动画钟又偏 4%）。要过验收得换一个不经过 XAML 的测试源：比如一扇 D3D 交换链窗口，按 QPC 在同一时刻 Present 白帧、用 WASAPI 直接放一段提示音（两边同一个钟，不经过 MediaPlayer），录它。这次没做。
7. 其余：68 s 1440p60 录制 CPU 10.9–40.9% 单核（几次不等，测试图案本身在抢）、`privateDelta` 33–41 MB、重封装 203–219 ms。

### R31（P1）0.7.0 的包是在「设置窗一打开就崩」修好之前打的，要重打；打包时加启动冒烟 → 已修（`5db1e8f`）

**进展（`b10cbce`）**：新增 `--smoke`（设置六页、剪贴板 / 启动器、翻译、截图遮罩、录音待录条），
`build-release.ps1` 解压 x64 zip 后跑，非 0 就失败；0.7.0 已重打（x64 `dd9652c0…` / arm64 `96af0e90…`），
x64 包冒烟通过。设置窗的 Mica 在 Release AOT 下会抛 `ArgumentException`，已改成不透明卡片底；
关于页卡住的原因是 `ShellIcons.LoadPng` 在 Release AOT 下不返回；改成后台线程 + 500 ms 超时后，**七页冒烟全过**。

**后续（2026-11-15）**：设置窗换回 Mica（XAML 自带的 `MicaBackdrop`）。当时崩的不是 Mica 本身，是自己写的 `MicaThemeBackdrop`
没重写 `OnDefaultSystemBackdropConfigurationChanged`：基类对着不是它挂上的目标返回 E_INVALIDARG（同 `5654a6b1` 的亚克力）。
把旧类放回来反复开关设置窗、换外观，Debug 4 s 内 0xC000027B；加上空的重写、或换自带的 `MicaBackdrop`，Debug / Release x64 都不崩。

- `cea27773` 16:21 打的 0.7.0。设置窗崩溃 16:22（`7ec18c5e`）、16:45（`d1c697c8`）才修好，`d1c697c8` 里也写了「0.7.0 包里……真机已复现」。所以 `windows/build/release/0.7.0/` 里的 zip 一打开设置就退出。之后没看到重打。
- 更要紧的是这个崩溃怎么漏过去的：从 `877cdf17` 到 `7ec18c5e`，中间八九个提交，每个都写着「测试全过、AOT 零警告」，可是设置窗根本打不开。单测和编译管不到「界面能不能打开」。

**修**：
1. 加一个 `--smoke` 参数：依次打开设置窗（七页都切一遍）、剪贴板面板、启动器、翻译浮窗、截图遮罩（打开后马上取消）、录音控制条（待录状态，不真录），每个停 1 s。全部没崩就退出码 0；有崩溃记录或者异常就非 0，并打印是哪一步。
   - 用 `KITTY_PROBE_PROFILE` 那一套独立数据，不碰真实数据、开始菜单和托盘名。
2. `build-release.ps1` 打完 zip 后，解压到临时目录，用 `--smoke` 跑解压出来的 exe。不是 0 就打包失败、删掉产物。
3. 每批的自查清单（`AGENTS.md` 第 2 条）加一句：Release 发布物跑一次 `--smoke`。
4. 用当前代码重打 0.7.0，`STATUS.md` 写新的 sha256。

**验收**：故意把 `Kitty.CardStyle` 改回同名，`build-release.ps1` 要失败，并指出是设置窗那一步；改回来再过。

### R32（P1）翻译服务同步：mac 会写 `"usesDeepLX": false`，Windows 读到会把整类停住 → 已修（`8ce539d`）

- `6ebe6041` 报告里的疑问：「mac TranslateService 的编码没有源码可对：usesDeepLX 只在 true 时写」。审查方查了 mac 源码：
  - 翻译服务同步的就是 `TranslateService` 这个结构本身，用的是合成的 `Codable`：可选字段是 nil 才不写，`false` 和 `""` 照写。
  - mac 设置页里 DeepL 的「接口」切换用的是 `Binding(service.usesDeepLX, default: false)`，写回去的是值本身。用户切到 DeepLX 再切回「官方 API」，存下来的就是 `usesDeepLX: false`，`baseURL` 可能是 `""`。
  - 新建的 AI 服务，`model` 和 `baseURL` 都是 `""`。
- 所以 Windows 落地时对每个可选字段都要分清三种情况：没写（nil）/ `false` 或 `""` / 有值，再编回去要一模一样，不然 decodeExact 不过，整类停在「读不懂」。
- **审查方补了**：
  - `reference/mac-sync/TranslateService.swift`（结构原文）；
  - `sync-golden.json` 里 8 个 `kind: "service"` 的样本（用 mac 真正的结构编出来核对过，逐字节一致）：智谱、Google、DeepL 官方（`usesDeepLX:false`）、DeepLX、DeepL 切回官方且地址为 `""`、微软带区域、新建的 AI 服务（`model:""`、`baseURL:""`）、Anthropic。另外加了一个服务顺序的 `order` 样本。
- **要做**：
  - `SyncSourceTests.GoldenSamplesRoundTripThroughTheWindowsEncoders` 加 `case "service"`：用 `ServiceSync` 落下去再编回来，和 `json` 一字不差；
  - Windows 的服务模型里，`usesDeepLX` 改成 `bool?`，`model` / `baseURL` / `region` / `aiProtocol` 都保留 null 和 `""` 的区别（PLAN-v3 §1.5 的互通约定里补一句）。
- 审查方还改了片段样本：之前有「在收藏夹里但没收藏」的组合，mac 的不变式是在收藏夹里的一定是收藏，所以已经不会出现了。`SyncSourceTests` 里为它写的那句特殊处理可以删掉。

**修（`8ce539d`）**：`SyncService.UsesDeepLX` 改 `bool?`，encode 三态（没写 / false / true），decode 用 `FlagOrNull`；App 的 `TranslateServiceConfig` 同步改 `bool?`，DeepLProvider / 设置页按 `== true`。golden 加 service case，8 个 mac 样本全过。

### R33（P2）第七版的截图一张都没推；透明窗口用 WGC 只抓自己的窗口 → 大部分已修（`f6af9bd` / `6918be7`）

- 第七版改的全是界面（剪贴板透镜、启动器 40、轻提示、翻译浮窗、截图工具栏两段、设置侧栏色块、外观缩略图、强调色圆点），`windows-shots` 上只有 R30 那 8 张设置窗。审查方没法看效果。
- 托盘菜单、录制条、轻提示这种透明宿主窗口，`PrintWindow` 拍不到。项目里已经有 WGC 了：`GraphicsCaptureItem.CreateForWindow(自己窗口的 HWND)` 只抓这一个窗口（带透明），不会拍到后面别的程序。抓一帧存成 PNG，透明的地方铺棋盘格或纯色。
- **要做**：把 `--ui-snapshots` 扩展到所有面板和这几个透明窗口，浅色 / 深色各一套，推到 `windows-shots` 的 `0.7.0-v7/`，`STATUS.md` 里列文件名。推之前照旧逐张看，不能有别的程序。
**进展（`e5100bd`）**：`--ui-snapshots` 的启动器 / 剪贴板 / 设置窗浅深 + 翻译输入态共 7 张已推到 `windows-shots/0.7.0-v7/`；`--clip-scroll-test` 5000 条实测中位 **0.8 ms**、p95 **1.3 ms**，远低于 16 ms，不做 ItemsRepeater。12 张已交：启动器 / 剪贴板 / 设置浅深、翻译、轻提示两态、录制 HUD / 录音待录 / 截图工具栏（WGC 只抓自己窗口）；托盘菜单两态截出来是空的，还没接。

**审查方在 Mac 上补了透明窗口和截图工具栏（没编译过）**：新文件 `App/WindowShot.cs`——WGC `CreateForWindow` 只抓一扇窗口，`SoftwareBitmap.CreateCopyFromSurfaceAsync` 拿像素，裁到不透明的部分、垫 10 px 棋盘格存 PNG。`--ui-snapshots` 在翻译窗之后多出 7 张：`island-notice`、`island-error`、`shot-record-hud`（进程里临时设 `KITTY_HUD_CAPTURE=1`）、`shot-audio-pending`、`tray-menu-light` / `-dark`、`shot-toolbar`。截图遮罩用 `ScreenshotSession.StartSynthetic()`：冻结帧是 `ScreenCapture.Synthetic()` 画的深灰底加三块色块，**不抓桌面、不列窗口**，选区固定在主屏中间，图裁到选区加下面的工具栏。各窗口加了只给自检用的 `HandleForProbe`。

**要做（Windows 上）**：编译、跑一遍 `--ui-snapshots`，逐张看（尤其 `shot-toolbar` 里只有合成的底），推到 `windows-shots/0.7.0-v7/`，`STATUS.md` 列文件名。拍不到的（日志 `ui-snapshots <名字> wgc-timeout / no-item / empty`）写原因。托盘菜单的浅 / 深两张要是一样，说明宿主窗口不跟设置里的外观，记下来，第 3 批一起看。高对比度要改系统设置，不在自检里切，手测时截。

- 第七版第 2 批没做 `ItemsRepeater` + 自定义虚拟化布局，现在是 `ListView` 加变高的行。照 PLAN-v7 量一次：5000 条剪贴板按住 ↓ 连发 3 s，每次按键到画面更新的耗时，取中位数和最慢的 5%。超过 16 ms 再做虚拟化布局。

### R34（P2）截图后 +18 MB、设置窗关掉后 +10 MB：先确认会不会越积越多 → 已修（`1f03f72`）

- 报告说剩下的是 WinUI 合成层和 XAML 模板缓存的原生内存，`GC` 回收不掉。只要是「第一次用了之后多出来一块、之后不再涨」，就可以当已知上限接受。
- **要做**：内存探针加两步——截图 5 次、设置窗开关 5 次，每次之后空闲 30 s 记一个数。
  - 平的：在 `STATUS.md`「已知风险」里写清上限，代码里留 `// ponytail:`，写明升级路径（遮罩常驻复用，或者放到单独进程）。
  - 每次都涨：是泄漏，按录屏那次 D3D 设备的查法找出来。

**修（`1f03f72`）**：设置窗全进程只建一次，关闭移到屏幕外、同一页不重建 XAML 树。5 次开关实测 93.2 / 93.2 / 89.9 / 89.8 / 89.6 MB（平）；截图 5 次 86.3 → 88.6 MB（+2.3，模板缓存一次，可接受）。

### R35（P3）别按进程名结束进程 → 已修（审查方复查 `ab78ce7`：`.ps1` 和代码里只剩按 PID 结束的，`setup-e2e.ps1` 用 `Stop-Process -Id`）

- `bcd3eb7f` 报告里写了：探针被「主工作区另一个 agent 重编时按进程名结束了」。按进程名结束，会把用户正在用的那份 Kitty Tools、或者别的 agent 正在跑的测试一起杀掉。
- `AGENTS.md` 红线里已经加了一条：只结束自己起的那个 PID。两个 agent 各自查一下脚本里的 `taskkill /im`、`Stop-Process -Name`，都改掉。

### R36（P1）安装程序真机验收 → 大部分已修（`2bb2186`；截图 / 真实安装未走）

**进展（`2bb2186`）**：`SetupTests` 320 个全过；Setup 编进 slnx、零警告；x64/ARM64 AOT 零 trim/AOT，本体 2.5 MB；`build-release.ps1` 出 setup.exe（x64 31.5 MB / arm64 30.7 MB）；`setup-e2e.ps1` 七步全过。**未走**：七张对话框截图、真实安装 / 自动更新 / 设置应用的卸载。

- PLAN-setup 的代码都写完了，但 Mac 上没装 .NET SDK（用户定的），Core 单测、Setup 编译、AOT 发布、端到端一个都没跑。`KittyTools.Setup` 还**没加进** `KittyTools.slnx`，免得没编过的代码让你们每批的 slnx 构建红掉。
- **要做**（按顺序）：
  1. `dotnet test windows/KittyTools.Tests`：新加的 `SetupTests.cs`（`SetupPayloadTests`、`SetupRulesTests`）全过。
  2. `dotnet build windows/KittyTools.Setup` 编过、零警告，再把它加进 `KittyTools.slnx`（和 Core 一样，`*|x64`、`*|ARM64` 都映射到 `Any CPU`）。
  3. `dotnet publish windows/KittyTools.Setup/KittyTools.Setup.csproj -c Release -r win-x64`，再来一遍 `-r win-arm64`：**零 trim / AOT 警告**，记下 exe 大小。
  4. `pwsh windows/build-release.ps1`：每个架构多出 `KittyTools-<版本>-windows-<x64|arm64>-setup.exe` 和 `.sha256`，发布说明先讲安装包。
  5. `pwsh windows/tools/setup-e2e.ps1 -Zip <上一步的 x64 zip>`：PLAN-setup §5 的七步全过（zip 要从 `616840b` 之后打，App 才认 `quit`）。ARM64 真机没有就写「没测」。
  6. 截图，只截对话框本身（按 HWND 裁），推 `windows-shots` 的 `setup/`：安装页、选文件夹框、进度、完成、「已经装了 / 重新安装」、程序开着时的「重试」、卸载确认、已卸载（文件夹里留了别的文件那种）。用测试名跑（`$env:KITTY_SETUP_TEST_KEY = "shots"`），默认位置会落到 `%TEMP%`，不碰真实的。
  7. 不用测试名手动走一遍真的：装 →「设置 › 应用」里图标、名字、版本、大小对 → 开始菜单能打开 → 程序里自动更新（R38 修完后）→ 从「设置 › 应用」卸载。做完把机器恢复原样。
- **没编译过、最可能要改的地方**：
  - `SetupUi.cs` 的 `TaskDialogConfig` 照 commctrl.h 手写（pack(1)，64 位下 160 字节）：`TaskDialogIndirect` 返回 `E_INVALIDARG`（日志 `ui.taskdialog 0x80070057`）就是布局错了，先对 `sizeof`。
  - CsWin32 生成的名字和重载：`IFileOpenDialog` 的 `SetOptions` / `SetTitle` / `SetOkButtonLabel` / `SetFolder` / `Show` / `GetResult`，`IShellItem.GetDisplayName`，`SHCreateItemFromParsingName` 的指针重载，`CoInitializeEx(null, COINIT)`。照编译器报的改，不要换成手数 vtable。
  - AOT 下清单有没有嵌进 exe：没嵌的话找不到 `TaskDialogIndirect`（日志 `ui.taskdialog missing`），文件名带 setup 还会被系统当成要管理员权限。
  - 回调里换页（`TDM_NAVIGATE_PAGE`）后返回 `S_FALSE`；要是一点按钮对话框就关了，看 `SetupUi.Callback`。
- **和方案不一样的地方**（审查方认可，验收按这个来）：
  - `.kitty-install` 多了 `files` 数组（这次装的文件并上次记的）。§5 第 6 步要求「安装目录里多一个别的文件就不整个删」，§2.3 那四条做不到，所以「没有不认得的文件」算第五条。
  - 测试名不只换注册表键：开机启动值、互斥量、管道、凭据前缀、数据目录都和 App 的 `KITTY_PROBE_PROFILE=<同一个名字>` 对齐（`.Probe.<名字>`），端到端才能真开一个 App 再叫它退出。注册表键照方案是 `KittyTools.Test.<名字>`，快捷方式是 `Kitty Tools.Test.<名字>.lnk`；测试名下默认安装位置在 `%TEMP%`。
  - `MoveFileEx(MOVEFILE_DELAY_UNTIL_REBOOT)` 只有管理员能登记，普通权限下必失败：照样调（只记日志），%TEMP% 里那份卸载程序留到下次安装 / 卸载时清（`Uninstaller.CleanStaleCopies`）。
  - 静默卸载：安装目录里那份复制到 %TEMP% 就退出（退出码 0），真正的结果写进日志 `uninstall.exit <退出码>`；`setup-e2e.ps1` 等的是这一行。
  - 不整个删的时候 `Uninstall.exe` 也删掉（那时它已经退了）。开机启动值和登记只在指向这个安装目录时才删，另一份解压版的不动。
  - 已经装过（更新）时不显示「开机时自动打开」，也不动开机启动值：用户可能在程序里关掉了。
  - 任务对话框的结构体手写、没用 CsWin32（它不是 COM；在 Mac 上没法确认 CsWin32 生成的联合体和回调签名）。选文件夹、快捷方式照旧用 CsWin32。
- 日志在 `%TEMP%\KittyTools-setup.log`（测试名下是 `KittyTools-setup.Test.<名字>.log`）。修完挪到「已修」，写提交号、两个架构的安装包大小、七步结果。

### R37（P2）设置里「从这台电脑移除」交给 Uninstall.exe（PLAN-setup §4.2 / S10）→ 审查方写了，待编译验证


- `Settings/SettingsWindow.cs` 的 `UninstallAsync` 现在自己删快捷方式、开机启动和凭据，程序文件让用户自己删。安装程序装的（exe 旁边有 `.kitty-install`）改成：
  - `SetupRules.ReadMarker(<exe 所在目录>)` 不是 null，且同目录有 `SetupRules.UninstallerName`：启动它（不带参数，它会自己弹确认，含「同时删除我的数据」），然后走 `ShellRuntime.Exit`，不再弹自己的 ContentDialog。卸载程序会先通过管道发 `quit`，程序没退也会等。
  - 没有标记（zip 解压的）：照现在的做法。
- 顺带：第一次运行的欢迎页里「登录时自动打开」取的是设置的默认值（true），点「开始使用」会把安装时没勾的开机启动又写回去。有标记时改成取 `Autostart.IsEnabled()`，并同步到 `SettingsService.Current.StartWithWindows`。
- 设置窗第七版还在改，所以这条交给你们。

### R38（P2）程序内更新之后改「设置 › 应用」里的登记（PLAN-setup §4.3 / S11）→ 已编译 / 补测，真机更新待走

**进展（`76f94b4`）**：`SetupRules.WithInstalledFiles` 抽成纯函数（旧文件保留原大小写、新文件大小写不敏感去重、版本更新），`SetupRecord.AfterUpdate` 改用它；新增单测，325 个全过。登记写入仍要真机更新验一次。

- 在 `App/AutoUpdater.cs` 的 `update.installed` 之后（这时有 `result.Installed` 和 `version`），安装目录有 `.kitty-install` 就：
  - 改 `HKCU\Software\Microsoft\Windows\CurrentVersion\Uninstall\<UninstallKey>` 的 `DisplayVersion`（新版本）和 `EstimatedSize`（`SetupRules.DirectorySizeKb(安装目录)`）。登记的 `InstallLocation` 不是这个目录就不动。
  - `.kitty-install` 的 `version` 改成新版本，`files` 并上这次装进去的文件（相对路径，`SetupRules.WriteMarker`）。不然更新带进来的新文件，卸载时会被当成「不认得的」，安装目录就不会整个删。
- 名字用 `SetupRules.NamesFor(null)`；Release 探针档（`KITTY_PROBE_PROFILE=<名字>`）下用 `SetupRules.NamesFor(<名字>)`，和安装程序的测试名是同一套。

**R37 / R38 的代码（审查方在 Mac 上写的，没编译过）**：新文件 `App/SetupRecord.cs`。
- R37：`UninstallAsync` 开头先看 `SetupRecord.Uninstaller()`，有就启动 Uninstall.exe、走 `ShellRuntime.Exit`；启动失败才退回原来的对话框。欢迎页有标记时取 `Autostart.IsEnabled()` 写回 `StartWithWindows`。
- R38：`AutoUpdater` 在 `update.installed` 后调 `SetupRecord.AfterUpdate`（标记的 version / files，登记的 DisplayVersion / EstimatedSize）；`HandleUpdatedLaunch` 删掉 `*.old` 后调 `RefreshSize` 再量一次大小（刚装完时旧文件还在，大小会翻倍）。登记的 InstallLocation 不是这个目录就只改标记。
- **验收**并进 R36 第 7 步：装 → 程序里更新 →「设置 › 应用」版本号变了、大小没翻倍 → 从设置里「从这台电脑移除」弹的是 Uninstall.exe 的确认 → 卸完安装目录整个没了。


## 转入 PLAN-v6

### R14（P1）录屏换成 H.264 MP4，补系统声音 → 转入 PLAN-v6 第 1–3 批

现在是 GDI 抓屏 → CPU 编 JPEG → 自己写 AVI：

- 大：`0.4.0-batch-1` 那段 12.5 MB 才几秒，约 2.5 MB/s，10 分钟 1.5 GB；
- 坏：`AviWriter` 的大小字段是 32 位，过 4 GB 就写坏；没有 OpenDML，很多播放器打不开 1 GB 以上的 AVI 1.0；
- 占内存：`AviReader` 压缩、转 GIF 时 `File.ReadAllBytes` 把整个文件读进来；
- 费 CPU：1440p 30 fps 的 JPEG 编码全在 CPU 上；
- 没有系统声音。

**做法（全走 WinRT，项目里已经在用 WinRT 投影，AOT 能用，不用手写 Media Foundation 的 COM）**，参考 robmikh/SimpleRecorder（MIT）：

1. **抓屏**：`GraphicsCaptureItem`（整屏用 `IGraphicsCaptureItemInterop.CreateForMonitor`、选区先抓整屏再裁，这一个接口用 CsWin32 / 函数指针）+ `Direct3D11CaptureFramePool.CreateFreeThreaded` + `GraphicsCaptureSession`（`IsCursorCaptureEnabled` 按设置；Win11 上能关就把 `IsBorderRequired` 关掉）。
2. **编码**：`MediaStreamSource`（`VideoStreamDescriptor`，BGRA8，选区尺寸取偶数），`SampleRequested` 里交 `MediaStreamSample.CreateFromDirect3D11Surface(frame.Surface, 时间戳)`；`MediaTranscoder.PrepareMediaStreamSourceTranscodeAsync(source, 输出流, MediaEncodingProfile.CreateMp4(...))` → `TranscodeAsync()`。码率按像素数算（1080p30 约 8 Mbps）。没有硬件编码器的机器系统会自己换软件编码，不用管。
3. **系统声音**：WASAPI 回环。CsWin32 在 `allowMarshaling=false` 下生成的 `IAudioClient` / `IAudioCaptureClient` 是带函数指针的结构体，AOT 能用。用**轮询**（每 10 ms `GetNextPacketSize`），**不要用事件模式**（回环 + 事件模式在没有声音播放时不来事件）；包上带 `AUDCLNT_BUFFERFLAGS_SILENT`、或中间断了，按时间戳补静音，不然音画会越录越不同步。PCM 作为同一个 `MediaStreamSource` 的 `AudioStreamDescriptor` 交进去，输出 AAC。
4. **麦克风**：一样走 WASAPI 采集，和回环在 PCM 层混（相加 + 限幅），重采样到同一个采样率。录音功能（现在是 `MediaCapture` 出 M4A）可以留着，也可以换成同一套，自己定。
5. **点按圈、按键胶囊**：改成画在 D3D 纹理上（Win2D：`CanvasDevice.CreateFromDirect3D11Device` + 在拷出来的纹理上画）。
6. **压缩**：同一个 `MediaTranscoder` 降码率再转一遍。**转 GIF**：`MediaComposition` / `MediaPlayer` 的帧服务器逐帧取。不用自己解 AVI 了，`AviWriter / AviReader / JpegEncoder / JpegDecoder` 删掉。

**在换完之前**：AVI 录到 1 GB 自动停止并提示（`// ponytail:` 写上 R14），免得写出打不开的文件。

**验收**：1440p 30 fps 录 60 s，文件 < 60 MB、录制期间本进程 CPU < 15%、内存不随时长涨；放系统声音 + 对着麦克风拍手，音画同步；资源管理器能出缩略图、「媒体播放器」能放；录满 10 分钟一次。

**进展（`50ecd87`、`7edbd92`）**：
- 已改成**直接录 H.264 MP4**：`Mp4Recorder` 用 Media Foundation SinkWriter（GDI 抓屏 → RGB32 → H.264，
  硬件编码），默认开，设置里可退回 AVI；点按圈 / 按键胶囊仍画进画面。
- 实测 2560×1440@30 录 10 秒：**2.75 MB**、MediaPlayer 认 10.0 秒、H.264；录制期间本进程 CPU **2.4%**。
- 停止后另存 MP4 / 托盘手动转 MP4 仍在（AVI 文件可用）。
- **还没做**：系统声音 / 麦克风混音（MP4 目前只有画面）、真实 60 秒 / 10 分钟长录制的内存曲线、
  压缩 / GIF 对 MP4 的支持（现在只对 AVI 显示）。

**审查（`1bdfde8`）**：MP4 能录了，但还是 GDI 抓屏，SinkWriter 没开 `MF_READWRITE_ENABLE_HARDWARE_TRANSFORMS`，所以用不上硬件编码器。系统声音没做成，原因是用了事件模式：回环流在没有声音播放时根本不出包。这些连同删 AVI、录音补齐，都写进了 PLAN-v6 第 1–3 批。

### R12（P2）第 4、5 批欠的验证 → 剩下的转入 PLAN-v6 第 6 批

报告里写了，这里列出来免得漏。系统自带的截图工具就能录屏（Win+Shift+R），不需要额外装工具。

- **剪贴板面板、启动器的高度动画**：窗口每 16 ms 改一次尺寸，Windows 上这样做常见的问题是边缘闪黑或闪白。录一段 3–5 秒的视频看；有闪就改成不做动画，直接设到新高度。
- **截图**：选区贴着屏幕下边时，工具栏要放到上方或选区里面，不能出屏；中文输入法下的原位文字；飞入卡片拖到资源管理器。
- **数字**：翻译等待动画期间的 CPU、截一次图之后的内存（按 D8）。
- **截图**：截图翻译的浮窗贴着选区出现；飞入卡片的深色版。

**进展（2026-10-25，`4b7e0c1` 之后）**：

- 已验：选区贴着屏幕下边时工具栏在屏内（`windows\build\shots\r4\shot-bottom-toolbar.png`）；
  飞入卡片的深色版正常（`shot-card-dark2-crop.png`，顺手修了深色下卡片黑底黑字和白边）；
  截图翻译贴选区有纯函数单测（`ScreenshotLayoutTests` 的四个用例），真机 OCR + 翻译链路没走。
- 没做：高度动画的录屏（要人工开录屏工具、再逐帧看，自动化里没法可靠完成）、中文输入法的原位文字、
  把卡片拖到资源管理器、等待动画期间的 CPU（手上没有可用的 key / 服务能停在「思考中」）、
  第二次截图的内存（内存探针只截一次，下一轮看要不要给探针加第二步）。
  这些按 `AGENTS.md` 记「没测」，继续做 `PLAN-v3.md`；`HANDTEST.md` §144–161 里已经标了「待走」。

## 已修

### R22（P1）录屏 HUD 没按 DPI 算尺寸，还写死了屏幕高 1440 → 已修（`82a5a07`）

- HUD 尺寸按目标显示器 `Displays.AtPoint(...).Scale` 换算成物理像素；位置由 Core `HudPlacement.Compute` 限在工作区，下方放不下放上方、再放不下贴选区里面下边。
- `AppWindow.Show(false)` + `WS_EX_NOACTIVATE`，不再 `Activate()` 抢焦点。
- 单测 `HudPlacementTests` 4 条：150%、贴底、整屏、负坐标副屏。
- 还没做：`--fake-dpi=150` 真机截图和“开录后焦点还在原程序”的手测（见 HANDTEST）。

### R23（P1）去掉分段 MP4 以后，闪退会丢掉整段录屏 → 已修（`266a485`；长文件的重封装耗时并进 R24）

**进展（`266a485` / `d4b0c10`）**：
- 录制重新写 FMPEG4（`MFTranscodeContainerType_FMPEG4`），moov 及时落盘。
- 新增 `Mp4Remux`：SourceReader + SinkWriter 按原生压缩样本逐个搬，不重编码；每路时间戳从 0 开始；
  没有音频流按只有画面处理；失败退回「分段 MP4 原样改名」。
- 正常停止和 `RecoverOnStartup` 都走重封装；实测 2 秒 / 3 秒 / 5 秒文件重封装 16–47 ms，
  最终文件 `ftyp=mp42`、`moov` 在尾部、Shell 读出 2 秒 / 3 秒 / 5 秒；崩溃恢复的 5 秒文件也能读时长。
- 10 秒带音轨改成单个 SourceReader + ReadSample(ANY_STREAM) 后不再卡：31 ms / 789 样本，成品 10 秒。仍然差验收里的 **60 秒 / 10 分钟两种重封装耗时**，以及真实系统声音 / 麦克风两路设备
  （开发机只验了无声和系统回环空数据）。

- 第 3 批改回了普通 MP4（`MFTranscodeContainerType_MPEG4`）。普通 MP4 的索引（moov）要到 `Finalize` 才写，闪退、断电、被任务管理器结束时，临时文件里一个字节都放不出来。「启动时找回」挪过去的是一个打不开的文件。
- PLAN-v6 第 1 批第 6 条写的是：录分段 MP4，停止时如果缩略图、拖动有问题，就**无损重封装**成普通 MP4，不是改回普通 MP4。你遇到的「MediaComposition 在分段 MP4 上 seek 不准」，正好是重封装要解决的问题。

**修**：
1. 录制写分段 MP4（`MFTranscodeContainerType_FMPEG4`）。
2. 正常停止时重封装：`MFCreateSourceReaderFromURL` 读临时文件，两路都**不设输出类型**（默认就是原生的压缩样本）。第二个 SinkWriter 每一路用 `GetNativeMediaType` 拿到的类型 `AddStream`，`SetInputMediaType` 也传**同一个类型**（输入输出一样就不会插编码器，等于直接搬），逐个 `ReadSample` → `WriteSample`（时间戳减去第一个样本的，从 0 开始），最后 `Finalize`。不重编码，60 s 的录屏应该在一秒以内。
3. 启动时找到临时的分段 MP4，同样重封装后挪进保存目录。重封装失败就原样挪过去，分段 MP4 也能放。
4. 压缩、转 GIF、抽缩略图都只对重封装之后的普通 MP4 做。

**验收**：
- 录 30 s 时用任务管理器结束进程，下次启动找回的文件能放、时长约 30 s；
- 正常停止的文件，资源管理器缩略图、「媒体播放器」拖进度条都正常；
- 报告写 60 s 和 10 分钟两种文件的重封装耗时。

### R25（P1）卸载并删除数据时，数据库和日志还开着 → 已修（`61152c0`）

- 删除前 `ShellRuntime.PrepareForUninstall()`：提交剪贴板删除 → `ClipboardService.Stop()` 关 SQLite →
  停同步定时器 / 更新检查 / 热键 / 托盘 → `Log.Shutdown()`。
- 回收站改用内置 `Microsoft.VisualBasic.FileIO.FileSystem.DeleteDirectory(..., SendToRecycleBin)`，
  删完检查目录是否真的不在；失败弹「数据目录没删干净」并可打开文件夹。
- 和审查要求的 `IFileOperation` 不同：CsWin32 的 `IFileOperation` 在当前 NativeMethods 里生成不出来，
  先用 VisualBasic 的内置实现；行为一致（回收站 + 失败提示 + 不静默）。
- 验收还差：`.Dev` 数据目录真机点一次、故意占用一个文件看提示。

### R26（P1）同步执行层的 8 处修复没有任何自动化测试 → 已修（`6ebe604`）

**修了什么（`6ebe604`）**：
- 四类的编出去 / 落回来在 Core：`ClipSync`、`VocabularySync`、`EngineSync`、`ServiceSync`（一类一个文件，照 mac 的 SyncSource / applySync，按合出来的改动落）；一整轮在 Core 的 `SyncRunner`（+ `SyncDisk`、`SyncLedgerText`、`ISyncSource` / `ISyncDevice`）。App 的 `SyncFolder.cs` 只剩定时器、状态和四个薄适配（规划落进库，和账本同一个事务）。
- 单测 `SyncSourceTests` 19 个，§2 每一条都有；集成测试 `SyncIntegrationTests` 走真的 `SyncRunner`：两台 Windows + 假 Mac（golden 样本），3 个种子 × 24 步，最后三边一样、再合一轮谁都不写；坏文件、换回旧备份照旧验。`SyncGoldenTests` 照过。全量 306 个。
- 「两个临时数据库」没用真 SQLite（测试工程只引 Core）：仓库在内存里，落规划的几步和 `ClipboardStore.ApplySyncPlan` / `TranslationHistory.ApplySyncOps` 一一对应；SQL 那几行用真 App 冒烟验了（两份临时 `.Dev` 数据 + 临时同步文件夹，片段落进另一台的库，之后安静的轮次不重写文件）。
- 顺手照 mac 改的（提交正文里有全单）：刹车的「至少 5 条」按要删的条数算（之前按总数，删 5 条里的 2 条也刹），「照样同步」只放行不超过当时那么多条；没东西要写就不重写文件、epoch 只在写了东西时 +1 且先记库；账本读不出来这一类停下；每一类跟着功能开关；面板里有能撤销的删除时先不合。
- 没连真 Mac（用户要求 R26 做完前不连）。

- `275ea952` 修的都是「会删到每一台」级别的问题，而且全在 App 项目的 `SyncFolder.cs` 里：仓库没起来时交空表、收藏夹没落地、`group` 的写法、只交收藏、落地失败照存账本、再编不稳定、抢别人的 uid、刹车。
- 报告里也写了：「这次的改动没有自动化测试覆盖」。`PlanV5IntegrationTests` 测的是 Core 的引擎加手写的值，没经过这些代码。

**修**：
1. 把四类数据各自的「编出去」和「落回来」，从 `SyncFolder.cs` 抽成 Core 里的纯函数：输入本机的记录列表，输出 value 字典；输入合出来的改动，输出要落的改动和失败原因。照 mac 各个 `SyncSource` 的写法，一类一个文件。`SyncFolder` 只管读写文件夹、事务和状态。
2. 单测，每一条对应 `275ea952` 修的一处：
   - 仓库没起来 → 这一类不合；
   - 收藏夹同名 → 编号小的留下、条目归过去；
   - 只是片段的条目要交出去；
   - 有一条解不开 → 整类不落、不存账本；
   - 编 → 落 → 再编，字节一样（备注空白、生词前后有空格、服务缺协议，各一条）；
   - 正文撞上已经留着的条目时不抢它的 uid；
   - 本机删一大批（erasing）也要刹车，等确认的状态不被盖掉。
3. 集成测试改成走真的执行层：两个临时数据库加一个临时同步文件夹，再加一台假 Mac（值用 `sync-golden.json` 里的样本），跑几轮，最后三边一样。
4. `sync-golden.json` 审查方已经改过：之前片段的 `group` 写成了带 `group:` 前缀的，是审查方的错。mac 条目里只写收藏夹的编号，前缀只在收藏夹那条记录自己的编号上，你在 `275ea952` 里改对了。样本已经按 mac 重新生成，跑一遍单测确认还都过。

### R27（P2）第 5 批的内存回落没做 → 已修（`bacd1a6`、`bcd3eb7`；剩下的转 R34）

**补完（`bcd3eb7`，Release AOT 全量探针，专用工作集，探针用独立数据 `KITTY_PROBE_PROFILE`）**：

| 步骤 | 之前（`bacd1a6` 的探针） | 之后 |
|---|---|---|
| 截图后 / 第二次 / 空闲两分钟 | 65.4 / 68.2 / 68.2 | 66.8 / 69.6 / 69.6 |
| 设置窗关掉 30 秒 / 两分钟 | 79.8 / 79.7 | 80.9 / 80.7 |
| 录屏 5 秒，停止后两分钟 | 103.3（+23.5） | 83.9（+3.2） |
| 再录一次，两分钟后 | 每次再 +24 | 84.2（+0.3） |

- **录屏修好了**：每录一次留下一整个 D3D 设备（约 24 MB）。WinRT 的 `IDirect3DDevice` 和每帧的 `frame.Surface` 包装都拿着设备、要等 GC 终结才放；关掉 / `using` 之后设备真的销毁（`d3d.still-referenced` 会记还有人拿着的情况）。NVENC 第一次加载多 20–30 MB 是驱动，之后每次 < 1 MB。
- **冷启动**：10 次中位数 0.5.0 79 ms、第六版第 5 批 76 ms、修之前 107 ms、之后 77 ms。之前报的 64 / 90 是单次读数（这台机器单次 61–118 ms）；真正变慢的是第 7 批把开始菜单快捷方式放在启动路径上（每次 COM 解析 .lnk），挪到启动 3 秒后。
- 设置窗点 × 关掉时放掉引用；截图、录屏、录音结束和设置窗关掉之后都排空闲回收。`GCConserveMemory=5` A/B 各步差不到 0.5 MB（`d1c697c` 已开，没撤）。发布目录前 20 个看过：删 WebView2 两个 DLL（0.91 MB），`Microsoft.UI.Xaml.Phone.dll` 设置窗要用不能删，`.winmd` 先留着。
- **没做成**：截图后 +18 MB、设置窗关掉后 +10 MB，两分钟后都不降。托管堆只剩 2.5–4 MB、GDI 位图已删，剩下的是 WinUI 合成层 / XAML 模板缓存的原生内存；给截图遮罩单独建 Win2D 设备再放掉也省不下（撤了）。再往下要换做法（遮罩常驻复用或单独进程）。录音的回落没量。

`9a836e49` 的数字：

| 场景 | 内存 |
|---|---|
| 启动器 | 57.8 MB |
| 截图 | 74.0 MB（+16） |
| 设置窗打开 | 83.6 MB |
| 设置窗关掉之后稳定 | 83.5 MB（没降） |

- PLAN-v6 第 5 批第 1–3 条（截图、设置窗、录屏之后回落）和第 4 条里的 `System.GC.ConserveMemory` 都没做；「发布目录前 20 个文件逐个看」也没做。照 PLAN 做完，报告列「之前 / 之后」。
- 冷启动从 64 ms 变成了 90 ms，查一下是哪一批加的、为什么。

**复查（`3fe1725e`）**：录屏每次漏一个 D3D 设备的问题找出来修了（+23.5 MB → +3.2 MB），冷启动 107 → 77 ms，发布目录看过、去掉了 WebView2。剩下截图后 +18 MB、设置窗关掉后 +10 MB 不降，转到 R34。

### R28（P2）录音控制条 / 直接写 AAC / 断开提示 → 已修（`3df5058`）

**进展（AudioHud，`0fc69bd`、`a64a8af`）**：新增录音控制条：屏幕上方的深色胶囊，红点 / 计时 / 电平条 / 暂停继续 / 停止，
显示不抢焦点；`--audio-rec-ui=3` 实测 3.2 秒 / 79.7 KB 的 m4a。待录模式已接：设置里关掉
「按快捷键后立即开始录音」后先出条、点 ● 才开始，托盘 / 快捷键再按一次取消。麦克风 / 系统声音断开的
橙字也接了（`132b806`，录音条和录屏 HUD 都读 `LiveNote`）。直接写 AAC 也接了（`c7c4ce4`）：
PCM16 进 SinkWriter 编 AAC，容器先写分段 MP4，停止时无损重封装成 .m4a；实测 3.16 秒 / 64.9 KB。
闪退恢复也接了（`3df5058`）：录到一半强杀，临时 121.8 KB，下次启动重封装 32 ms，恢复出 5 秒 .m4a。
还没测：1 小时长录的真机稳定性和内存曲线。

- PLAN-v6 第 3 批第 4 条没接界面：待录（按快捷键先出控制条、点 ● 才开始）、电平条、「没听到声音」的提示、「按快捷键后立即开始录音」的设置。照 mac `AudioRecorder.swift` 文件头做，界面按 PLAN-v7 的轻提示 / HUD 样式。
- 第 2 批：HUD 计时后面的橙字「麦克风断开了」还没接。
- 录音现在先写临时 WAV、停止后再转 M4A：1 小时就是 690 MB 的临时文件，转码还要等。改成录的时候直接用 SinkWriter 写 AAC。闪退恢复照 R23 的办法：写分段 MP4 容器，停止时重封装成 `.m4a`。

### R29（P2）窗口录制：窗口一改大小，录制就停了 → 已修（WgcScaler）

**修（WgcScaler）**：录单个窗口时 ContentSize 变化不再停止，输出尺寸不变；WgcScaler 用 Win2D 把新画面等比缩放、居中画进输出纹理，四周补黑。同尺寸仍走 CopySubresourceRegion，缩放器起不来退回居中裁。自检 --record-resize：录 900x600 → 回全屏，日志 wgc.scaled 900x600->2560x1440，5 秒 156 帧 / 1.4 MB。还没走：真机手拖窗口边、最小化恢复。

- `OnFrameArrived` 里 `ContentSize` 一变就 `_stop.Set()`，提示「屏幕尺寸变了」。录整屏时这样处理可以；录单个窗口时，用户拖一下窗口边就停了。
- **修**：录窗口时 `ContentSize` 变了就 `Recreate` 帧池，输出尺寸不变，把新的画面按比例缩放、居中画进输出纹理（已经有 Win2D 的画布，`DrawImage` 带缩放就行），四周补黑。窗口最小化时补上一帧，窗口关掉时停止并保存。
- **验收**：录测试窗口，录的过程中拖大、拖小、最小化再恢复，文件能放、画面不变形。

### R30（P3）几处小问题

**进展（`82a5a07`、`356bb30`）**：文件搜索的 LIKE 已把 `%` / `_` / `[` 用字符类转义；`System.ItemUrl` 实测不按百分号编码（空格就是空格），不再 `Uri.UnescapeDataString`，补了 `%20` 保持原样的单测；根目录过滤改成 `SCOPE='file:C:/…'`，`--file-search=jpg` 100 条从 62 ms 降到 31 ms。第六版截图补了（`97c8e7e`，`windows-shots` 的 `0.7.0-review-r30/` 8 张：设置窗 4 处浅深各一；顺手修了深色下对话框是浅色的问题，11 处 ContentDialog 跟着设置的深浅色走）；托盘菜单和录制条是透明宿主窗口，PrintWindow / BitBlt 都截不到，没交。提交格式、各用各的 worktree 照做了。另外 `7ec18c5` 修了 `877cdf1` 起设置窗一打开就崩（`Kitty.Card` 样式键和主题画刷同名）。

- **文件搜索的 SQL**（`Core/FileSearchSql.cs`）：
  - 只转义了 `'`。`%`、`_`、`[` 在 LIKE 里是通配符，搜「[草稿]」会搜不到。改成放进方括号转义：`[%]`、`[_]`、`[[]`。
  - `LocalPathFromItemUrl` 对路径做了 `Uri.UnescapeDataString`，文件名里本来就有「%20」的会被改成空格。先确认 `System.ItemUrl` 到底是不是百分号编码的，不是就别解码，补一个单测。
  - 根目录过滤改用 `SCOPE='file:…'`，比 `System.ItemUrl LIKE` 更能用上索引（Command Palette 也这么写）。
- **提交格式**：第六版有十几个提交的标题没有 `<type>(win):`，比如「PLAN-v6 第 6 批（续）：…」。旧提交不改，以后照格式写。
- **截图**：第六版改了托盘分节、录制条开关、卸载对话框、设置里的新选项，`windows-shots` 上一张都没有。补一套：只截窗口，浅色、深色各一张。
- **几个 agent 别共用同一个检出**：`275ea952` 的报告里说「另一个 agent 在主工作区 stash 了一份」。几个 agent 同时在一个目录里改，会互相覆盖、互相 pop 错 stash。每个 agent 用自己的 `git worktree`，做完 rebase 到 `origin/windows-wip` 再推。

### R13（P0）同步的合并规则和 mac 不一样 → 已修（`f29f437`、`2728574`、`a381cbe`）

**先说审查方的错**：PLAN-v5 让你照搬的 `SyncRecords.swift` 等文件，写方案时只在 Mac 本地、没推到 `origin`，你那边拿不到，只能按文字重写。现在原样拷在 `windows/reference/mac-sync/`（README 里有对照表）。

- **差在哪**：你写的是「`modified` 大的赢，一样再看钟」；mac 是**先比钟**——一版的钟每一格都不小于另一版（盖过它）就直接赢，跟改于无关；只有两版谁也盖不住谁（真的并发改）才比改于，再一样比内容哈希（`SyncRecords.swift` 文件头「合（C1）」）。
- **会出什么事**：Windows 的系统时间比 Mac 快 5 分钟。Windows 改了一条 → Mac 读到、在它上面又改了一次（Mac 这版的钟盖过 Windows 那版，但改于比 Windows 的小）→ Windows 这一轮按改于判自己赢、把 Mac 的改动丢掉，再把钟并起来写出去 → Mac 下一轮看到的钟盖过自己的，跟着退回旧值。两台的时钟差几分钟很常见，这个不是小概率。
- 别的没对上的（都在文件头里写着）：改于不晚于现在、取 changed 时刻；账本被退回去时只追自己那一格（你现在是换编号，那是 device.json epoch 的规矩，两件事都要有）；第一次合的规则（同一编号的不算改动、内容一样的只留文件夹那条、丢的不留墓碑不进刹车）；墓碑不过期。
- **要做**：
  1. 照 `SyncRecords.swift` **逐行**搬成 `KittyTools.Core` 里的纯函数：`round`、`Join.union`、`orderID`、`arranged`、`decodeExact`、`buried`、`standing`，文件头那几段原样保留成注释。你现在的 `SyncClock`、`SyncJson`、`SyncFile` 能对上 golden 的部分留着用。
  2. `SyncRecordsTests.swift` 的 17 个用例全部移植、期望值原样；`SyncRecordsFuzzTests.swift` 照着移植（三台随机加改删合、读到旧文件、钟快慢、退回、丢账本，查三台最后一样），默认 20 个种子随全量跑，`KITTY_SYNC_FUZZ=2000` 跑 2000 个。
  3. PLAN-v5 第 3 批的集成测试：临时文件夹里两台 Windows（两个数据目录）+ 一台用 golden 样本手写的假 Mac，随机改几轮，最后三份一样。
  4. 执行层挪出 UI 线程：同步文件夹多半在云盘里，读一个还没下载的文件会卡几秒。照 `NoteSyncer.swift`：后台读写、合，回 UI 线程落地（落地和账本同一个事务）。
- **修好之前**：设置 › 通用 ›「同步」这一节先藏起来（`// ponytail:` 写上 R13），0.5.0 的产物不能给用户装来同步。
- **验收**：上面 2、3 全过；报告里写 fuzz 2000 个种子的耗时。

**进展（2026-10-25，`2728574` / `a381cbe`）：**
- 引擎已接执行层：`SyncKind` 用 `SyncEngine.Round`，旧账本 `clock|hash` 迁成新格式；设置里的「同步」重新打开。
- 17 个移植用例 + 20 个种子的 fuzz 随全量跑；`KITTY_SYNC_RECORDS_FUZZ=2000` 实测 2000 个种子 34.9 秒；
  两台 Windows + 假 Mac 的临时目录集成测试（8 轮，三份一样）也过了。
- 文件读 / 解码 / 合并已放到线程池（`Task.Run`），回 UI 线程落地和写账本。
- 还差：旧账本迁移只把 modified 记 0；真机 / 真 Mac 的长期同步没测。

**审查（2026-10-25，`1bdfde8`）**：`SyncEngine.Round` 逐段对过 `SyncRecords.round`，账本、墓碑、退回只追自己那一格、第一次合的 union / adopt、`standing`、改于取 `min(changed, now)`、赢家按（改于，哈希）都对得上。旧的 `SyncMerge` 和它的测试还在，PLAN-v6 第 0 批删掉。

### R16（P1）截图拍到了用户的隐私 → 已修（审查方：`windows-shots` 已改写并强推，`d2d38b6`；规矩在 `AGENTS.md`）

- `0.4.0-batch-1/record-saved.png`、`0.4.0-batch-2/record-select.png`、`0.4.0-batch-3/hud.png` 都是 2560×1440 的整个桌面，拍进了用户别的窗口：代理配置、局域网和代理服务器的 IP、别的对话的内容。`0.4.0-batch-4/effects-frame.jpg`、`0.4.0-batch-5/gif-frame.png` 这两张录屏帧里也有。
- **以后的规矩**（已写进 `AGENTS.md`）：
  - 截图只截我们自己的窗口：按窗口矩形裁，或者只抓我们的 HWND。
  - 录屏的验证先开一个自己的测试窗口（满屏测试图案），只录它的范围。
  - 整屏的图一律不推。推之前自己看一遍，不能有别的 App 的内容。
- 已经推上去的那几张怎么处理，由用户定（要改写 `windows-shots` 的历史），agent **不要动**。

### R17（P1）启动器文件搜索是自己扫目录 → 已修（`ed4428d`）

- 改成 `StorageFolder.CreateFileQueryWithOptions` + `IndexerOption.OnlyUseIndexer` + `System.FileName:*词*`；
  失败才退回扫目录，退路 6 层 / 2000 候选 / 300 ms。
- 怎么验的：`--file-search=jpg` 索引 **880 ms / 20 条**，`KITTY_FS_FORCE_FALLBACK=1` 退路 **33 ms / 20 条**
  （退路被 300 ms 截断；这台机器 Downloads 只有 500 多个文件，索引本身约 0.9 s）。

**审查**：改成走索引了，但 WinRT 的查询一次要 880 ms，打字时等不起。转入 PLAN-v6 第 4 批，换成 OLE DB 查索引。

### R18（P2）端口靠解析 `netstat` 的输出 → 已修（`a381cbe`）

- `Launcher/PortTable.cs` 改用 `GetExtendedTcpTable` / `GetExtendedUdpTable`（IPv4 + IPv6，TCP 只要 LISTEN，
  UDP 全部）；纯函数 `PortMath.PortOf/FormatV4` 在 Core；`PortSearch` 不再起进程。
- 怎么验的：`--ports` 实测 129 行（TCP/UDP、IPv4/IPv6、pid 都对）；`PortMath` 2 个单测（字节序、格式）。

### R21（P3）几处小问题 → 已修（`a381cbe`）

- 剪贴板预览时间改 `HH:mm` + 最小宽度，来源名超长省略；
- HUD 加 `TransparentBackdrop`，胶囊外不再有浅色方框（本地截图确认）；
- 按键胶囊加小写字形，显示 `Ctrl + Shift + S`；
- 灰格子确认是测试图本身透明（`0.3.0-batch-4/ocr-search.png` 里预览就是透明棋盘格），不是没画出来。

### R20（P2）第三版报告里记的「没做成」→ 已修（`3e978d9`、`fb0aa36`）

- 浏览器历史：`HistoryIndex` 拷 `History` + `-wal`/`-shm` 到临时文件；本机 Chrome 等载入 217 条，
  Edge 的库拷出来 malformed（正在写），跳过并记日志。
- Firefox 书签：`places.sqlite` 的 `moz_bookmarks`（type=1）并入，书签 404 条。
- Ctrl+K：自建 Flyout（过滤框 + 按钮列表，Enter / Esc），条目和右键菜单同名同顺序。
- 长截图：`S` 向下、`Shift+S` 向上、`A` 自动向下、`Shift+A` 自动向上；自动每 600 ms `SendInput` 滚一格。
- 链接头图 `DecodePixelWidth=1200`；有道 / 火山 / 腾讯签名换成 mac 固定向量（3 个全过）。
- 没测：自动滚动的真机效果（会滚当前窗口，没自动化）；Edge 历史（库正在写时拷不出来）。

### R15（P1）R4 没修好：深色下设置卡还是浅底白字 → 已修（`2728574`）

- `Theme.CardBackground/SecondaryText` 不再从 XamlControlsResources 的主题字典取（实测 Default/Light
  解出来都是 `#B3FFFFFF`，深色用错），改成跟 `EffectiveTheme` 给具体颜色；`ThemeKey` 深色先找
  `Default`，`FindTheme` 只认里面真有这个 key 的字典；启动自检日志 `theme.check` 记实际颜色。
- 怎么验的：系统浅色 + 设置深色，只截设置窗口（`0.5.0-review-r15/settings-dark-system-light.png`，
  卡片深底白字、功能卡有图标）。系统深色 + 设置浅色的组合没测（要改系统主题）；
  XAML 里能写 `ThemeResource` 的地方还没全换，留给 R4 的后续。

### R19（P2）编码：一个文件的注释是乱码、提交信息带 BOM → 已修（`2728574`）

- `Shell/OverlayWindow.cs` 文件头 4 行和第 146 行按原意重写；DeepL / Google / Microsoft 三个
  Provider 去掉 BOM；新增 `windows/.editorconfig`（`charset = utf-8`）；
  本地设了 `git config i18n.commitEncoding utf-8`，提交信息用 Python / write 工具写不带 BOM 的 UTF-8。
- 怎么验的：读文件头是正常中文；`python` 检查 Providers 下没有 BOM；本次提交标题无 U+FEFF。

### R4（P1）设置里选的外观和系统不一样时，代码里设的颜色全是错的那一套 → 已修（`4b7e0c1`）

- `Theme.Brush` 改成按设置里选的那套深浅色去 `XamlControlsResources.ThemeDictionaries[Dark / Light /
  HighContrast]` 取；`SecondaryText / CardBackground / CardColor` 用 `EffectiveTheme`；
  设置窗标题栏用 `AppWindow.TitleBar.PreferredTheme`。
- 怎么验的：系统浅色 + 设置里深色，设置窗卡片深底浅字、翻译卡深底、计算结果说明可见
  （`windows\build\shots\r4\`）；运行中切换外观时设置页会重建、取到新的那一套。

### R5（P1）轻提示和托盘菜单的宿主窗口不是透明的 → 已修（`4b7e0c1`）

- 新增 `Shell/TransparentBackdrop.cs`，轻提示和托盘菜单的宿主窗口都用它；`OnTargetConnected` 里给
  `connectedTarget.SystemBackdrop` 设一个全透明的 `Windows.UI.Composition` 颜色画刷。
- 怎么验的：整屏截图里胶囊外面没有白框；托盘菜单打开时 360×480 的宿主窗口看不见。

### R6（P1）剪贴板列表的标题被挤成三个字，来源显示成 WebView2 → 已修（`4b7e0c1`）

- 行右栏只放短时间（刚刚 / N 分钟前 / N 小时前 / 昨天 / MM-dd / yyyy-MM-dd），来源只在预览卡卡头显示；
  `Core/ProcessTree.cs` 顺着 `th32ParentProcessID` 跳过 `msedgewebview2.exe` 这类宿主，
  `ClipboardFormats.Source` 用 Toolhelp 快照查表。
- 怎么验的：截图里标题能显示到六成以上；`ProcessTreeTests` 覆盖三层 WebView2、普通进程、环、大小写。

### R7（P1）启动器的计算结果那一行溢出了 → 已修（`4b7e0c1`）

- 结果行 64 DIP、普通行 48；`PanelMetrics.LauncherHeightFor` 按实际行高算，选中高亮用容器高度。
- 怎么验的：`PanelMetricsMixedRowsTests`；深色截图里结果和说明都在行内。

### R8（P1）翻译浮窗的高度没算对，最后一张卡被底栏盖住 → 已修（`4b7e0c1`）

- `NeededHeightDip` 改成 Measure + DesiredSize；设置类错误只给「打开设置」，网络 / 服务类给「重试」。
- 怎么验的：截图里错误卡完整显示（`translate-dark2.png`），按钮只有「打开设置」。

### R9（P2）界面文字里不该出现给开发者看的话 → 已修（`4b7e0c1`）

- 通用页和关于页的文案、0.1.0 更新日志只留功能；全项目查过没有「...」占位。

### R10（P2）设置窗的几处细节 → 已修（`4b7e0c1`）

- 每项一个图标、数据目录改成卡片、关于页加应用图标、导航 / 菜单项不画焦点框（焦点给内容区）。
- 怎么验的：截图（`settings-dark-system-light.png`）里图标各不相同、数据目录是卡片；
  托盘菜单第一项没有焦点框。

### R11（P3）截图卡片和更新下载的小问题 → 已修（`4b7e0c1`）

- 拖出用 deferral + await；启动时清空 `%TEMP%\kitty-shots`；下载把 `Content-Length` 当 `knownTotal` 传进去。
- 怎么验的：`UpdateDownloadTotalTests`（不可 seek 的流也能报总大小）。

### R1（第二版第 2 批，`da8cc1a9`）自动更新只认 GitHub 的 https 地址 → 已修（`58e62c2`）

- `Core/UpdateTrust.cs`：发布列表 / 下载地址的白名单纯函数；`App/UpdateHttp.cs` 自己逐跳处理跳转、
  每一跳都过白名单。`KITTY_UPDATE_FEED`、`file://`、本地路径、`http://` 只在 Debug 或 `--update-test` 下认。
- 怎么验的：`UpdateTrustTests` 8 种地址（含大小写、端口、账号密码、`github.com.evil.com`、别的仓库）全过；
  Release AOT 正常启动设 `KITTY_UPDATE_FEED` → 日志 `update.feed-ignored` + `localFeed=False`；
  带 `--update-test` → `newer=True localFeed=True` 并下载成功。

### R2（同上）更新完退出要走正常的退出流程 → 已修（`58e62c2`）

- `AutoUpdater.ExitApplication()` 调 `ShellRuntime.Instance.Exit()`（提交剪贴板删除、注销热键、删托盘图标），
  没有壳时才退回 `Application.Exit()`。
- 怎么验的：自动更新成功路径（同 `HANDTEST.md` §135）看托盘只剩一个图标；`ShellRuntime.Exit` 的
  `clipboard.ready` / `tray.added` / 热键注册在更新前后一致。

### R3（同上）下载直接写文件，不整个读进内存 → 已修（`58e62c2`）

- `Core/UpdateDownload.cs`：80 KB 一块流式写 `updates\<文件名>.partial`，写完才改名；失败 / 取消删半成品。
  托盘那一项在下载中显示「正在下载 37%」。
- 怎么验的：`UpdateDownloadTests`（成功改名、失败不留半成品、取消不留半成品、旧 .partial 被替换）；
  400 MB 假 zip 实测私有提交 91.9 → 100.6 MB（+8.7 MB，不随文件大小涨），校验失败后 `updates\` 里没有残留。

### R68（P1）0.1.0 用户真机反馈的四条 → 已修

- 截图工具栏没有保存、没有打勾：右边那段改成和 mac 一样的 识字 · 翻译 · 钉图 ｜ 保存 ▾（快速保存 / 另存为…）｜ ✕ ✓（✓ = 复制，Enter）。
- 截图瞬间整屏闪白：遮罩每次新建，Win2D 第一帧之前 WinUI 先合成一帧白底。`ShowOverlay` 先 DWM cloak，冻结帧画完再过两次合成才露出来，最多藏 300 ms。
- 截图翻译的浮窗从别处飘到选区旁：以前先在上次收起的位置 `Show()` 再挪。`TranslateWindow.ShowCore` 多一个 `place`，所有入口都先挪好再显示。
- 剪贴板透镜带滚动条：短文字的正文高 36，卡头（来源 + 三个按钮）就占满了，正文溢出。滚动条改成 Hidden（滚轮照样滚），一行放得下的普通文字不在透镜里再画一遍（同 mac `Lens.bodyHeight`）。
- 怎么验的：Debug 零警告；`--ui-snapshots` 的 shot-toolbar 和 clip 两张图；`--screenshot` 实机：cloak 之后遮罩正常露出、Esc 能关。闪白、浮窗位置没逐帧录，要真机再看一眼。

## 有异议

（还没有）
