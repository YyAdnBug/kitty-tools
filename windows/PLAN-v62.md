# Kitty Tools Windows 版：第六十二版方案（跟上 mac 0.12.1，动画和交互逐处对齐，总表与分工）

2026-12-31。用户：「macOS这几天又有很多改动，再次开启多个会话让 Windows 的版本对齐 macOS，就在当前电脑实现。然后再给我检查的指令，我让Windows的Agent去检验。
我还发现一个问题，Windows 的很多动画效果并没有和 macOS 对齐，还有其他一些交互也没有对齐。我建议这次也一次性全部对齐掉。」
之前定的照旧：整个样式和布局都要对齐 macOS、做不到的标注出来；多注意每一个功能的细节；编译和验证交给 Windows 那边。

**状态：审查方在 Mac 上写，一行不编译、不跑单测、不上机**。分十二块（§2），每块一个会话、一条分支、一份自己的方案（PLAN-v63–v74），主会话并到 `claude/win-v62`，
最后收 `REVIEW.md`、`HANDTEST.md`、`MAC-DIFF.md`、`STATUS.md`、`changelog.json`。版本：**0.8.0**。

- **每块两件事，一样重要**：① mac 新改动跟上（§1）；② **这一片界面的动画和交互，拿 mac 源码一处一处对，不一样的全改掉**（§3 第 3 条），不只看这几天改了的。
- **mac 的参照**：`41cd47d1`（分支 `claude/v0120`，0.12.1 写完）。上一轮对齐到 `9405a9fe`。写的当天中午 mac 又进了三处（`09fd4633` 钉图缩放滑条、`0eed7e1c` 启动器地址行固定、`dd4e9b07` 工具栏悬停底和便签多选条），也在这一轮里，参照 `e1117d8a`。同一件事常常先加后改再删：**以 `41cd47d1` 现在的样子为准**。
  读法：`git show 41cd47d1:macos/KittyTools/<路径>`、`git log --no-merges 9405a9fe..41cd47d1 -- macos/KittyTools/<目录>`、`git diff 9405a9fe 41cd47d1 -- <路径>`。
  整棵树也能直接读 `/Users/yy/Desktop/yy/Codes/Tauri/kitty-tools-v0120`（别的会话在用，**只读**；它可能往前走，对不上时以 `41cd47d1` 为准）。
- **对照的 Windows**：`claude/win-v62` = `origin/windows` `21550c23`（0.7.5 已发布）+ 底子（§4）。路径相对 `windows/`。
- **怎么读**：「照做」= 行为、默认值、文案、样子、动效照 mac；「换成 Windows 的做法」= 功能跟、做法写在那一块的方案里；「已有」= 核一遍细节；「不适用」= 只在 macOS 上成立；「不跟」= 用户拍过不跟的，或做不到（理由进 `MAC-DIFF.md`）。

## 1. 逐条去向

mac 更新日志在 `41cd47d1:macos/KittyTools/Resources/changelog.json`。「新 N」= 0.12.1 第 N 条（共 98 条），「旧 N」= 0.12.0 第 N 条（共 142 条，上一轮只对到 96 条的那一版，之后补的在这里）。
**没列在日志里的小改动也算**：各块自己从头读一遍 `git log` 里的提交。

| 块 | 条目 |
|---|---|
| shot 框选、标注 | 新 1 贴进 App、2 更多样式、3 按住修饰键点几扇窗口截成一张、8 荧光笔贴字、13 点边 / 角后方向键只动它、41 悬停先框整块、58 标注待在框里、88 另存为取消不丢、89 放大镜让开、90 录屏和截图各记上次区域、91 滚轮连换一次撤销；旧 24 长截图和取色单设快捷键、107 划词软件代发的复制、108 轻点两下拖移、122 透明悬浮窗不挡、快门声不卡 |
| ocr 识字、打码、盖回、长截图 | 新 5 对照原图改字、6 表格还原、26 盖回后当场换语言 / 服务、27 点一段看原文译文、28 挪选区自动重翻、29 打码认密钥、43 默认盖回原图、44 默认图上选字、54 翻好几段先显示几段、55 放不下再缩一轮、57 长图切段识字、59 代码保留换行缩进、60 网址邮箱照原样、61 代码命令原样、62 小字认得准、83 长截图半点选区、94 打码的字不拿去识、95 部分没翻成 |
| pin 钉图、历史、卡片、晾衣绳 | 新 7 文件名规则、9 钉图接着标注、10 历史删掉能撤销、22 隐藏边框和阴影、30 方向键微调；旧 23 关闭 / 隐藏全部钉图能设快捷键和撤销、25 拖边拖角改大小、98 平滑滚轮下缩放、109 拖缩略图不闪退、122 后半 删掉的原图不占空间；上传 `ShotUpload` |
| rec 录制 | 新 4 录屏时在画面上画、42 卡片上「修剪…」、50 GIF 最后 10 秒预告；旧 104 外接盘剩余空间、119 奇数像素 / 合盖 |
| island 刘海岛、提示、公开网址 | 新 14 别的程序挂活动、15 带按钮等你点、16 打开 App 自己的链接、32 两边同时露两件事、33 所有显示器、34 跳动条跟着声音跳、35 歌词、36 批准 Claude Code 命令、37 暂存压缩成 ZIP、78 全屏判断、79 进度不闪回；旧 80 歌词写进歌名 / 分屏全屏 / 拖文件暂存、82 打开节奏、126 低电量不重复 / 会议网址、127 同名 U 盘 |
| clip 剪贴板、片段 | 新 86 别的键盘布局下粘贴、87 没装的 App 写名字、96 撤销恢复被筛选挡住；旧 115 116 117 |
| launch 启动器、App 快捷键、资源管理器右键 | 新 39 右键跑自己的脚本、40 选中时也能新建、49 路径面包屑 / 隐藏项 / 200 项、74 书签读不到分清原因、98 快捷方式的原身；旧 19 文件直接拖出去、32 ⌘K 就地设快捷键、36 识别二维码、95 139 移动解压那几条、105 110 123 124 125、142 收起再打开不留底色 |
| trans 翻译浮窗、划词 | 新 11 12（已有，核细节：Windows 先做的，mac 后来做的那一版以谁为准看 PLAN-v60 的拍板）、85 有道没有的词、92 划词更快不误翻、93 替换前核对；旧 106 118 |
| notes 便签、同步 | 新 45 「平时显示」看图选（行归 settings，值和行为归 notes）、76 新建图标；旧 111 134 135 136 137 |
| calm 提醒、状态屏、保持唤醒、睡眠关蓝牙 | 新 81 锁屏后停默认关；旧 131 138 |
| settings 设置窗、引导、速查表、更新 | 新 47 少两行、51 用图代替说明文字、52 说明里的按钮、80 侧栏选中块四角、97 更新完自己打开；旧 52 「改给这个」、140 键名、141 换一段时颜色跟上；各块新行的摆放 |
| input 滚动、窗口、鼠标、主界面、共用外壳 | 新 23 连着快拨、24 按住 ⌘（Windows 是 Ctrl）平滑缩放、25 经典 / 柔和、53 切换器更快、63 各屏刷新率、75 别的桌面；旧 3 窗口布局、78 79 平滑滚动、112 113 128 切换器、130 没用时不拦鼠标 |

**不跟**：新 17–21、46、64–69、73 启动台；31、70–72、菜单栏收纳全部；56、82 触控板手势；转文字、键位映射（Windows 没有这几个功能）；48 TrustedRouter 预设（mac 自己撤了，Windows 没加过）；
84 系统翻译的语言包；38 网盘里弹菜单（macOS 的右键扩展在网盘里不出，Windows 没有这回事；launch 核一遍 OneDrive 里右键菜单在不在，在就不做）；旧 57 129 程序坞预览的面板（切换器那一半归 input）；
旧 62–69 87 88 菜单栏收纳、89 114 132 macOS 授权、90 102 103、100 101 120 121 转文字、133 启动台。块里自己发现还有只在 macOS 上成立的，写进 §1「不跟」。

mac 撤回过的照旧不要：来源说一次、不逐行写「应用」、原文框跟着字数长、空状态的猫、颜色 19→6、字号六档、主界面分主次、介绍页的图、角落叠满介绍晾衣绳。

## 2. 分块

「mac 文件」就是 `reference/mac-0.12.1/points/<块>.txt` 里列的那些（分法在 `points.py`）；「Windows 文件」是归你写的，别人不写。R 号每块 10 个、手测每块 80 条，用不完空着。

| 块 | 方案 | R 号 | 手测 | 热键号 | Windows 文件（`KittyTools/` 下；对应的 `KittyTools.Core/` 文件和单测跟着走） |
|---|---|---|---|---|---|
| shot | `PLAN-v63.md` | 357–366 | 4300–4379 | 983–986 | `Screenshot/`：`SelectionOverlayWindow.cs` `.Chrome` `.Drag` `.Frame` `.Menu` `.Style` `.ShotKeys` `.Camera`、`StyleTray`、`Annotation*`、`ElementFinder`、`CoveringWindows`、`WindowList`、`WindowShadowShot`、`ScreenCapture`、`HdrCapture`、`ScreenshotSession*`、`DelayedShot`、`HudMenu`、`ShotFeedback`、`DesktopIcons`、`EscapeKeyWatch` |
| ocr | `PLAN-v64.md` | 367–376 | 4380–4459 | 987–989 | `OcrService`、`ScreenshotTranslator`、`SelectionOverlayWindow.PickText` `.Redact` `.Translate` `.TranslationCard`、`ScrollingCapture`、`ScrollPreviewPanel`、`ScrollHeightReading`、`LongAnnotateWindow*`；新窗口「对照原图改字」；Core 的 `Ocr*` `ScreenshotOverlay` `ScreenshotRegions` `InPlaceOriginal` `Overlay*` `Redaction` `Scroll*`（不含 `ScrollPacer` `ScrollSmoothing`） |
| pin | `PLAN-v65.md` | 377–386 | 4460–4539 | 990–992 | `PinWindow`、`PinTextCard`、`ShotHistory*`、`ScreenshotCard`、`Clothesline*`、`ShotToss`、`ScreenshotOutput`、`ShareSheet`、`ShotUploader`；Core 的 `Pin*` `Clothesline*` `Shot*`（不含 `ShotKeys`） |
| rec | `PLAN-v66.md` | 387–396 | 4540–4619 | 993–995 | `Recording/` 全部；Core 的 `Record*` `Gif*` `Trim*` `Audio*` |
| island | `PLAN-v67.md` | 397–406 | 4620–4699 | 996–997 | `Shell/Notice*`、`NowPlayingHost`、`MediaCover`、`MediaTrack`、`MarqueeText`、`Shelf*`、`PublicLinks*`、`Displays`；Core 的 `Notice*` `Notify*` `Island*` `Capsule*` `Shelf*` |
| clip | `PLAN-v68.md` | 407–416 | 4700–4779 | — | `Clipboard/` 全部、`Shell/Paster`；Core 的 `Clip*` `Snippet*` `Paste*` `MultiPaste` |
| launch | `PLAN-v69.md` | 417–426 | 4780–4859 | — | `Launcher/`、`AppShortcuts/`、`ExplorerMenu/`；Core 的 `Launcher*` `Script*` `PathBrowse` `Explorer*` `AppShortcuts*` `MenuSearch` |
| trans | `PLAN-v70.md` | 427–436 | 4860–4939 | — | `Translate/` 全部、`Shell/Speech`；Core 里翻译那些 |
| notes | `PLAN-v71.md` | 437–446 | 4940–5019 | — | `Notes/` 全部；Core 的 `Notes/` `Sync/`（`SettingsSyncMap.cs` 大家都加，见 §3 第 6 条） |
| calm | `PLAN-v72.md` | 447–456 | 5020–5099 | — | `Reminders/`、`StatusScreen/`、`KeepAwake/`、`BluetoothSnooze/`；Core 对应的 |
| settings | `PLAN-v73.md` | 457–466 | 5100–5179 | — | `Settings/` 全部（别块的 `SettingsWindow.New<块>.cs` 除外）、`App/LogWindow`、`App/AutoUpdater` `UpdateService`、`Shell/WhatsNewHost`、`Shell/Feature`；Core 的 `Settings*` `Update*` `Onboarding*` `PluginCatalog` |
| input | `PLAN-v74.md` | 467–476 | 5180–5259 | 998–999 | `SmoothScroll/`、`WindowLayout/`、`WindowSwitcher/`、`Shell/` 里别人没认的全部（`OverlayWindow`、`HomePanel*`、`HomeTiles`、`Tray*`、`MouseHook`、`MouseButtonsHost`、`HotKeys`、`Styles.xaml`、`Theme`、`ShellRuntime`、`Ui/` 全部共用件）；Core 对应的 |

**共用的文件**：`Shell/Ui/`、`Shell/OverlayWindow`、`Theme`、`Styles.xaml` 归 input，`Settings/SettingsUi` 归 settings，`Shell/Motion.cs` 和 Core 的 `MotionCurves` / `SpringEase` 归主会话。
别的块发现共用件本身和 mac 不一样（右键菜单、键帽、搜索行、选中底、面板出入场），**不自己改**，写进自己方案的「§3.9 给别的块」，写清 mac 是什么样、在哪一行；自己这一块要的新动画助手写在自己的 `Shell/Motion.<块>.cs`（`Motion` 是 partial）。
`ShellRuntime.cs`、`App/Settings.cs`、`HotKeys` 这类接线的地方，各块都能加自己那几行，加得越少越好、不顺手整理。
设置行：**新行的控件由功能块写**成 `Settings/SettingsWindow.New<块>.cs` 里的方法（一行一个，注释写「放在：哪一页 › 哪一组 › 哪一行后面」），**不去改已有的页**；已有页的改版、把新行摆进去是 settings 的事。

## 3. 各块共同的约定

1. **分支**：你的 worktree 已经从 `claude/win-v62` 切好了。只在自己的里改、提交；**不推送、不并别的分支、不动别的 worktree 和检出**（`kitty-tools-macos`、`kitty-tools-v0120`、`kitty-win-v62`、别的 `kitty-*` 都只读）。
   开工先核对 `git log --oneline -3` 里有「PLAN-v62」那个提交；没有就先 `git merge --ff-only claude/win-v62`。只停自己起的进程。
2. **先写规格再写代码**：mac 新改动从头读完提交（不光看标题），边读边写进 `reference/mac-0.12.1/<块>.md`：默认值、中英文案、什么时候出、键盘和焦点、颜色尺寸间距字号圆角、动效曲线和时长、空的 / 出错 / 没授权、提示和按钮、撤销、读屏名字、
   设置项（键名、默认值、在哪、搜索词、同步导出）、和别的功能的联动、边界；算法把公式、常数、单测期望值抄全。写一段提交一段：会话断了能接着写。
3. **动画和交互对照表**（这一轮的重点，写进自己方案的 §7）：`reference/mac-0.12.1/points/<块>.txt` 是脚本抽的 mac 上每一处动画（M）和操作（I），**一行不落地过**：
   - 顺着那一行读完它所在的视图，弄清「什么时候动 / 按了什么 → 什么东西从哪到哪、哪条曲线、多久、有没有先后和错开、打断时怎样、减弱动态效果时怎样」，再看 Windows 对应那一处；
   - 表里一处一行：`mac 文件:行 | 是什么（从哪到哪、曲线、时长）| Windows 现在 | 一样 / 不一样 / 缺 / 做不到 | 改在哪`。同一件事的几行可以并成一行、列全行号；只是曲线定义、注释、和这一块无关的写「略」；
   - 不一样的和缺的**都改**。**透明度从 0 淡进来的那一下、停留时的底色、按下的缩放、换图标、数字滚动、列表增删和重排的让位、展开收起的高度、选中底滑过去、光标形状、双击 / 中键 / 右键 / 拖出去 / 拖进来 / 滚轮 / 长按 / 悬停预览 / 快捷键 / Esc 一层一层退 / 右键菜单里有什么**，这些最容易漏；
   - 反过来也看一眼：Windows 有、mac 没有的动画（多半是以前自己加的）删掉或改成 mac 的；mac 写着「没有动画」的地方 Windows 也别动；
   - mac 设计规范（曲线、时长、每个界面怎么动）在 `41cd47d1:.claude/skills/mac-whisker/rule.md` 和同目录的 `<界面>.md`，数值以 `Shell/Style.swift` 的 `Motion` / `Beat` / `Curve` 为准；
   - MAC-DIFF.md 里已经写着「长期例外」的动画和交互也重新看一遍理由还站不站得住：当时嫌麻烦的这次做掉，真做不到的留着。
4. **只改 `windows/` 里的文件**。红线、和 mac 统一什么、提交格式照 `AGENTS.md`；刻度和共用部件照 `PLAN-v7.md` §2；字号 = mac 的数 +1（20 以下；20 以上和等宽不加）；设置的三层结构照 `PLAN-v28.md`；键位对应照现有的（⌘ → Ctrl、⌥ → Alt、↩ → Enter、⌫ → Backspace / Delete）。
5. **没有编译器**（这台 Mac 没装 .NET，也不装）：照仓库里已有的写法写，别发明新的模式；P/Invoke 走 CsWin32（`NativeMethods.txt` 加名字，加在最后、一块一段）；Native AOT、零反射、只用微软的包；
   新的纯逻辑放 `KittyTools.Core` 并配单测，期望值照 mac 的单测、注明「期望值照 mac」。`PLAN-v47.md` §5「上一轮在真机上踩过的坑」先看一遍，那 11 条这次照样成立。**不另做「读代码查编译」那一步**，只跑静态检查脚本（第 11 条）。
6. **设置项**：新键名照 mac `Storage/Prefs.swift`；两边意思一样的进 `Core/Sync/SettingsSyncMap.cs` 的 `Shared`，Windows 独有的进 C 组；在 `Core/SettingsIndex.cs` 登记并给锚点。
   `SettingsSyncTests` 的两个条数（现在 Shared 168、C 组 29）照自己加的改，交接里写「Shared +N、C 组 +N」。默认值照 mac，已有的键不改名；mac 改了默认值的跟着改，用户自己动过的不变（mac 怎么认「动过」照着做）。
   新属性写在自己的 `App/Settings.<名字>.cs`（`Settings` 是 partial，已有哪个分部归你就写哪个）。
   **要迁移的**：`Settings.Version`（现在 5）和 `Schema.Steps`（剪贴板库、便签库）各写一步**幂等**的、自己占下一个号，方案 §3 写明；主会话并的时候重新排号。
7. **英文表**：界面字一律 `T("中文")`，不许 `T($"…")`。mac 的英文已经从 `41cd47d1` 导进 `L10nTable.Mac.cs`（不手改、不重导）；Windows 自己的话写进自己那一区的 `L10nTable.<区>.cs`（没有就新开一个，登记进 `Parts()`）。英文里不许有汉字和直撇号（用 ’），界面文案不出现其他产品的名字。
   `L10nTable.Kept.cs` 里是 mac 删了、Windows 还在用的旧句子：**自己这一片换掉说法时把那条删掉**。写完在 `windows/` 下跑 `python3 tools/l10n-mac.py --leaks`，要没有输出（不带参数会重写 Mac 表，别那么跑）。
8. **日志**：新功能照 mac 每个动作记一行 `Log.Info("<前缀>.<事件> 键=值")`，前缀在 `Core/LogAreas.cs` 登记；只记发生了什么和数字，不记内容、文件名、路径、窗口标题、网址、密钥、歌名、对方 App 发来的字。
9. **文档只写自己那份方案**：§1 逐条对照（mac 提交 / Windows 原来 / 怎么做）；§2 替用户定的；§3 交接（每条一个 R 号：改了什么、Windows 那边先核对什么、要你们做什么；§3.9 给别的块）；
   §4 手测（自己那一段编号，写法照 `HANDTEST.md`；动画的手测写清「慢放看什么」）；§5 更新日志建议（type 只用 feat / fix / perf / ui，中英两份，写给用户看的话，动画那些合成几条，不一处一条）；§6 `MAC-DIFF.md` 要加 / 要删的；§7 动画和交互对照表 + 新功能细节核对。
   **`REVIEW.md`、`HANDTEST.md`、`MAC-DIFF.md`、`STATUS.md`、`AGENTS.md`、`changelog.json`、`Directory.Build.props` 不碰**，主会话并的时候照 §3–§6 收进去。
10. **做不了的不硬做**：没有对应的系统能力、或者要放弃系统材质 / 无障碍的，写进 §1「不跟」和 §6，继续下一条。「Windows 用户的习惯」不是样式、动画、交互不一样的理由；系统层面的真习惯（窗口按钮在右、Alt 打开菜单、任务栏在下面）除外。
    要用户拍板的先照 mac 做，写进 §2「替用户定的」，别停下来等。
11. **提交**：`<type>(win): <描述>`，标题一行 70 字以内，正文写原因、改动、怎么验的（写「没编译」），结尾 `Co-Authored-By: Claude Opus 5.6 <noreply@anthropic.com>`。最后一个提交的正文是这一块的报告。
    收尾跑静态检查：`zsh "/Users/yy/Library/Application Support/Claude/side-session-notes/local_f4b36c6b-c3d2-45ce-9208-ebb09d492ae6/v47-clip-scripts/run.sh" "$(git rev-parse --show-toplevel)" claude/win-v62`（新文件先 `git add -N .`；约半分钟，十二个会话一起跑会挤，一块跑两三次就够）。
    已知误报：`Path.Combine` 5 个参数、`SetIcon` 1 个、`Sliding called with 0`、返回元组的方法。
12. **收尾前自查**：拿 §7 的表逐条对一遍代码；`git diff claude/win-v62 --stat` 里只有自己该动的文件；`--leaks` 没有输出；每个新类型、新方法都有人用；没有留着没接线的开关。
13. **机器在忙**（别的会话在编译 Swift）：不起编译、不并行跑重活，子代理同时最多两个，只读代码用。
14. 做完回一句：分支名、最后的提交号、§7 里「做不到」几条、没做成的、要用户定的。

## 4. 底子（已提交，各块直接用；交接 R356）

- **弹簧换成和 mac 同一根**（`Core/SpringEase.cs`）：原来那条不是弹簧，走到 90% 只用了 mac 一半不到的时间、冲过头是 mac 的 3–10 倍，全 App 的位移、缩放、改高都跟着又急又抖。现在是 SwiftUI `.spring(duration:bounce:)` 的解析解。
  所以**以前为了「看着像」而调过的数（时长、延迟、手写缓动）多半不对了**，过到的时候换回 mac 的数。
- `MotionCurve` 九条（Instant、Track、Snap、Glide、Settle、Pop、Island、Retract、Swing）= mac `Style.Motion`；mac 就地写的 `.spring(duration: d, bounce: b)` 写成 `new SpringSpec(d, b)`。**mac 的 duration 是感知时长，不是动画的长度**：真停下来看 `SpringSpec.SettleSeconds`（glide 0.36 s、pop 0.50 s、swing 1.24 s）。
- 位移 / 缩放（Composition）：`Motion.CurveTo(compositor, 目标, spec[, 初速度])`；现成的 `Entrance`、`SqueezeIn`、`Emerge`、`Zoom`、`Exit`、`Grow`、`Toggle`、`SwapGlyph`、`Trade`、`Cheer`、`SlideTo` / `SlideFrom`、`PressScale`、`RotateTo`、`Reveal`、`SettleIn`、`ShrinkOut`、`Shake`、`Wiggle`、`Swing`、`Bounce`。
- 宽高（要排版的）：`Motion.WidthFrom` / `HeightFrom`，自己写故事板的用 `Motion.SpringFrames(from, to, spec)`；窗口本身改高用 `Shell/FrameSpring.cs`（跟着刷新走，半路换目标带速度）；自己逐帧画的用 `SpringRun` / `SpringEase.Lerp`。
- 淡变：`Motion.Fade` / `FadeIn` / `Crossfade`，缓动写好了（淡入 easeOut 0.12、淡出 easeIn 0.10、换内容 easeInOut 0.18、减弱动画 easeInOut 0.2）。mac `Curve` 里别的时长（iconSwap .25、tab .2、rowFlash 1.2 …）照 mac 的数传。
- 同一个元素上 `OpacityTransition` / 门面 `Translation` 和 `GetElementVisual` 的动画不能一起用（会闪退）：外层管透明度、里层做位移缩放。
- 逐帧自检：`App/MotionScreenProbe*.cs`（`--motion-screen-test`）、`NoticeAnimationProbe`、`OverlayScreenProbe`。改了哪段动画，就在自己的 `App/MotionScreenProbe.<块>.cs`（partial）里加一段，Windows 那边靠它量；期望值写进 §7。

**底子里没改、要那一块接着看的**：`Clipboard/ClipboardPanel.Tabs.cs:190/194`、`ClipCardView.cs:294/298` 的淡变时长用的是 `curve.Duration`（clip）；`Notes/NotesWindow.cs` 便签墙的位置用隐式过渡不是 glide 弹簧、`NoteCaptureWindow.cs` 圆环的 `OpacityTransition`（notes）；
`Shell/Notice.cs` 收起和入场的几处时长（island）；`Motion.PopScale` 的三段缩放（shot）。

## 5. 合并和核验

- **顺序**：calm → trans → clip → launch → notes → rec → pin → ocr → shot → island → input → settings（设置窗最后，由它的会话把 `claude/win-v62` 并进自己的分支、把各块的新行摆好）。
  每并一块核一遍 `SettingsSyncTests` 的条数、`Settings.Version` / `Schema.Steps` 的号、`Parts()`、`NativeMethods.txt` 没有重复，路由 §3.9「给别的块」。
- **复查**：每块做完，主会话另起独立的复查（points 有没有漏行、「一样」「做不到」站不站得住、会不会错），问题退回那个会话补。
- 全部并完：收共用文档、0.8.0 的更新日志（中英）、版本号。
- **推送和给 Windows 的检查指令要用户点头**；发布、打 tag 由用户决定。
