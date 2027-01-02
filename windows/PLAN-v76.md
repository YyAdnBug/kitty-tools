# Kitty Tools Windows 版：第七十六版方案（跟上 mac 0.12.1 发布之后的改动，总表与分工）

2027-01-02。用户：「mac又有修改，开始同步吧」。之前定的照旧：整个样式、布局、动画、交互都对齐 macOS，做不到的标注出来；多注意每一个功能的细节，仔细比对、别漏；编译和真机验证交给 Windows 那边。

**状态：审查方在 Mac 上写，一行不编译、不跑单测、不上机**。分七块（§2），每块一条分支、一份自己的 `PLAN-v76-<块>.md`，主会话并到 `claude/win-v76`，最后收 `REVIEW.md`、`HANDTEST.md`、`MAC-DIFF.md`、`STATUS.md`、`AGENTS.md`、`changelog.json`。版本 **0.9.0**。

- **mac 的参照**：`18e6ef90`（分支 `claude/polish-fixes` 并了 `beta`）。上一轮对齐到 `e1117d8a`。同一件事先加后改的，以 `18e6ef90` 现在的样子为准。
  2027-01-03 又看过之后的一个提交 `2ddaa260`（便签打字、设置推进少重算）：只动 SwiftUI 怎么重算，样子和行为没变，Windows 不用跟。
  看改了什么：`git diff e1117d8a 18e6ef90 -- macos/KittyTools/<路径>`；提交正文：`git log --no-merges e1117d8a..18e6ef90 -- macos/KittyTools/<目录>`；
  为什么这么做：`git show 18e6ef90:macos/PLAN.md` 里「截图和录制补四样」「程序坞预览对标补十一条」「交互与卡顿修整」三节，`18e6ef90:macos/HANDTEST.md` 末尾同名三节，`18e6ef90:.claude/skills/mac-whisker/` 各界面文件的改动。
- **对照的 Windows**：`origin/windows` `fae06f43`（0.8.1 已发布）+ 底子（§4）。路径相对 `windows/`。

## 1. 逐条去向

mac 更新日志 0.12.1 比上一轮多 31 条。**没列在日志里的小改动也算**：各块把自己名下文件的差异从头到尾读一遍，一段一段写去向。

| 块 | mac 改了什么 |
|---|---|
| shot 截图、标注、历史 | 第十一种标注「局部放大」（M）；框选提示「Tab 认元素」、按了只管这一次；放弃标注前的「再按一次 Esc」看得见；开着菜单时点右键只收菜单、选区还在；选中标注时 Esc 先取消选中；按住方向键挪标注只算一步撤销；裁图四角的光标；历史里存的标注一条一条解（不认识的只丢那一条）；历史换筛选后右边变空；长图标注的那几处；历史、晾衣绳看外接盘上的文件不在界面线程 |
| rec 录制、上传 | 转 GIF 小 / 中 / 大三档（设置和右键共用、记住上次）；录屏、录音、GIF「上传并拷贝链接」（边读边传、索引在文件末尾的先挪到开头、不自动传、能取消）；放弃的录制进回收站、提示上「放回」、双击 ✕ 不误删；录制页的麦克风列表不在界面线程读、插拔跟着变；录音、录屏控制条的说明文字 |
| explorer 资源管理器右键、诊断包 | 逐项动文件的挪出界面线程（移动、改名、回收站、快捷方式……）、一次很多时能停、停下写明移了几项几项没动、能撤销放回；后面还排着几批；几个带密码的包一起解压时一个密码挨个试、打不开的再问、没解成的写出名字；剪切的粘贴没搬成的留着；右键菜单两遍 / 消失后自己恢复（macOS 独有，看 Windows 有没有对应的毛病）；诊断包带上右键菜单登记的情况 |
| panels 面板底栏、剪贴板、启动器、翻译、主界面 | 面板底栏的钮有悬停、按下、停一会儿出提示（`BarButtonStyle`）；面板自己的快捷键做不了时响一声；按住 ↑↓ 到头就停、单按绕回去（`Style.listStep`）；⌘K 菜单长到能滚时键盘选中不被静止的鼠标抢走；剪贴板对话框里有没存的字时点外面不收；取消收藏、移出片段能撤销；翻译原文「清空」能撤销；启动器列盘符 / 断开的网络盘不卡输入框、先写「正在读取…」；读剪贴板慢了记一行日志 |
| calm 提醒、便签、状态屏、保持唤醒、睡眠关蓝牙 | 汉字数字的时间（「下午三点半」「两个半小时后」「每天九点」）；提醒全暂停时新建的说清到点不响、带「恢复提醒」；到点进状态屏时写着是哪条提醒；锁屏停掉的保持唤醒解锁后能接着开；蓝牙没能重新打开带「再试一次」；便签搜索框 ↓ 进列表、Enter 打开第一条、Esc 清掉搜索，边打字左栏跟着变，便签墙搜着时 Delete 删的是便签 |
| settings 设置窗、关于页 | 能点的行、文字按下当场有底、松开淡掉；返回列表停在原来的位置；点侧栏当前那一页回到最上层；长列表分批建；录快捷键时点别处就停、原来的还在；新建什么都没填就返回不留空条；翻译服务测通后改密钥收掉旧结果、详情底下的「删除」；插件页、浏览器书签不在界面线程读；关于页底下的出处收成一个「开源许可」链接（随包一份许可全文） |
| island 刘海岛、窗口切换器、窗口布局 | 长活的进度被别的提示盖住后自己回来（`Island.hold` / `release`）；从耳朵点开的卡片移开约 1.5 秒收起；文件暂存里外接盘上的文件推出变淡、插回亮起来、不卡界面线程；改过名的 AirPods 也认得出；切换器一按快捷键就拿键盘、紧接着按的键不漏给前台程序；切过去还被压着就再抬一次；「只列这块屏幕上的窗口」单独设快捷键；排不下时写「还有 N 扇没列出来」；未读数字；不回话的程序只等一次超时；不列的应用那一组；窗口布局做不了时说清原因 |

**不跟**（Windows 没有这个功能，或只在 macOS 上成立）：启动台、菜单栏收纳（连同声音 / 电池图标跟着菜单栏变）、程序坞预览面板本身（卡片全屏钮、右键菜单、全部最小化、看整扇、拖着文件停在程序坞图标上、⌘Tab 上方按 ⌘1–9、双开的 App、睡醒重挂）、转文字、触控板手势、访达扩展自己重新登记。
各块在这些文件里看到 Windows 切换器、任务栏也会遇到的同类毛病，照样要修。

## 2. 分块

| 块 | R 号 | 手测 | Windows 文件（`KittyTools/` 下；对应的 `KittyTools.Core/` 文件和单测跟着走） | mac 文件（`macos/KittyTools/` 下） |
|---|---|---|---|---|
| shot | 480–489 | 5405–5459 | `Screenshot/`（不含 `ShotUploader`、`ScreenshotCard` 里的录制菜单）；Core 的 `Annotation*` `Shot*`（不含 `ShotUpload`）`SelectionChrome` `ElementLayers` `EscapeStack` `Clothesline*` | `Screenshot/` 里 `AnnotateOverlay` `Annotation` `EditorToolbar` `PinPanel` `RegionSelector` `ScrollCanvas` `SelectionView*` `ShotHistory*` `ShotKeys` `TextProofView` `Clothesline*`（样子），`App/AppDelegate+Screenshot`，`Settings/ScreenshotTab` `ShortcutsSheet` 里截图那几行 |
| rec | 490–499 | 5460–5519 | `Recording/`、`Screenshot/ShotUploader`、`ScreenshotCard` / `Clothesline` / `ShotHistory` 里录屏录音的菜单项（只加自己那几行）；Core 的 `Gif*` `Record*` `ShotUpload` `SigV4` `Audio*` | `Screenshot/` 里 `AudioRecorder` `RecordingHUD` `ScreenRecorder` `VideoExport` `ShotUpload` `ShotShelf` `ShotHistoryView`（菜单），`App/AppDelegate+Recording`，`Settings/RecordTab` |
| explorer | 500–509 | 5520–5574 | `ExplorerMenu/`、诊断包（`App/` 里导出诊断的那几个）；Core 的 `Explorer*` `Archive*` `TarArchives` `RecycleRecord` `DiagnosticsPackage` | `FinderMenu/`、`App/Diagnostics`、`Settings/FinderMenuTab` `FinderMenuPreview` |
| panels | 510–519 | 5575–5634 | `Clipboard/`、`Translate/`、`Launcher/`、`Shell/Ui/`、`Shell/Home*`、`Shell/OverlayWindow*`、`Shell/Paster`；Core 对应的 | `Clipboard/`、`Translate/`、`Launcher/`、`Shell/` 里 `ActionMenu` `CopyButton` `Style` `OverlayPanel` `HomePanel` `HomeDetail`，`App/AppDelegate+StatusMenu` |
| calm | 520–529 | 5635–5694 | `Reminders/`、`Notes/`、`StatusScreen/`、`KeepAwake/`、`BluetoothSnooze/`；Core 对应的 | `Reminders/`、`Notes/`、`StatusScreen/`、`KeepAwake/`、`BluetoothSnooze/`，`Settings/ReminderDetail` `RemindersTab` 里跟行为有关的 |
| settings | 530–539 | 5695–5754 | `Settings/` 全部、`App/LogWindow`、`Shell/HotKeyRecorder` 那一类录制控件、关于页和随包的许可；Core 的 `Settings*` `PluginCatalog` | `Settings/` 全部（上面各块认走的行为除外）、`Shell/HotKeyRecorder` `LogWindow`、`Resources/*LICENSE*` `open-source-licenses.txt` |
| island | 540–549 | 5755–5814 | `Shell/Notice*` `NowPlayingHost` `Shelf*` `Displays`、耳机图标和连接提示那几个、`WindowSwitcher/`、`WindowLayout/`、`Shell/HotKeys` 里新动作；Core 的 `Notice*` `Island*` `Capsule*` `Shelf*` `Switcher*` `Window*` | `Shell/Island*` `Headphones` `OutputVolume` `NextEvent` `SystemNotices` `HotKeyCenter`，`DockPreview/`，`WindowLayout/`，`Settings/DockPreviewTab` `DockPreviewWindowsPage` `ExcludedAppsSection` `WindowSwitcherPage`，`App/AppDelegate+Entry` `AppDelegate.swift` |

- **mac 的差异每个文件都要有块认**：表里没点到的（`App/AppDelegate+Lifecycle` `+Startup`、`Shell/Plugin`、`StatusScreen/StatusEmoji` 这类只动一两行的）归改动意思最近的那一块，两块都可能漏的写进自己方案的「§3.9 给别的块」。
- **设置里的新行**：功能块自己写、自己摆（放在 mac 摆的那个位置），只加自己那几行，不顺手整理；settings 块只管行的样子和页面行为。共用件（`Shell/Ui/`、`Settings/SettingsUi`、`Shell/Motion*`）本身的改动归 panels / settings，别的块要的写进 §3.9。

## 3. 各块共同的约定

照 `PLAN-v62.md` §3（分支、文件归属、设置项、英文表、日志、提交格式、静态检查），改的几条：

1. **先读再写**：自己名下 mac 文件的差异从头读完；每一段在 `18e6ef90` 里读到它所在的函数和视图，弄清什么时候出、默认值、中英文案、键盘和焦点、颜色尺寸间距、动画曲线和时长、空的 / 出错、撤销、读屏名字、设置项。再去读 Windows 对应的代码，**把要改的那条路从入口到落盘走通**再动手。
2. **mac 修的毛病先看 Windows 有没有**：走通触发步骤再说「有」或「没有」，写出依据（文件:行）。没有的不改。mac 为 SwiftUI / AppKit 绕的弯（分批建行、`unveil`、`LaterRows` 这类）Windows 上未必需要，写明为什么。
3. **方案只写 `PLAN-v76-<块>.md` 一个文件**：§1 逐条对照（mac 文件:行 / 是什么 / Windows 原来 / 怎么做：照做、换成 Windows 的做法、已有、不适用、不跟 + 理由）；§2 替用户定的；§3 交接（每条一个 R 号：改了什么、先核对什么、哪里最可能断；§3.9 给别的块）；§4 手测（自己那段编号，「做什么 → 期望」，★ 标重要的）；§5 更新日志（一段 JSON：`[[scope, type, 中文, 英文], …]`，scope 用 `changelog.json` 里已有的，写给用户看的话，几件小事并成一条）；§6 `MAC-DIFF.md` 要加 / 要删的。规格抄进 §1，不另建 `reference/` 文件。
   **`REVIEW.md` `HANDTEST.md` `MAC-DIFF.md` `STATUS.md` `AGENTS.md` `changelog.json` `Directory.Build.props` 不碰。**
4. **英文**：mac 的英文已经从 `18e6ef90` 导进 `L10nTable.Mac.cs`（不手改、不重导）；mac 删了、Windows 还在用的 14 句在 `L10nTable.Kept.cs` 末尾那一段，自己这一片换掉说法时把那条删掉。写完 `python3 tools/l10n-mac.py --leaks` 要没有输出。
5. **图标**：Windows 现在用自己画的字体（`PLAN-v75.md`），**不许用 Segoe 的码点**。先看 `Shell/Glyphs.cs` 里有没有能用的；真要新图标写进 §3.9 说明要什么样子，先用最接近的顶着。
6. 没有编译器，照仓库里已有的写法写。**「过一会儿再做」的计时器要有人拿着**（`8be98738` 修过十三处被回收的），面板、窗口变大走 `WindowStage`，问话框用 `AskWindow`。0.8.0 核验时修掉的毛病在 `REVIEW.md`「Windows 上的核验结果」那张表，别再犯。
7. **`SettingsSyncTests` 两个条数现在是 Shared 182、C 组 33**：只在方案里写「Shared +N、C 组 +N」和自己加的键，测试里的数主会话并的时候改。`Settings.Version` 现在 7，要迁移的先写进方案。
8. 静态检查的底子是 `claude/win-v76`：`zsh "<v47-clip-scripts>/run.sh" "$(git rev-parse --show-toplevel)" claude/win-v76`，要没有新增。
9. 提交：几个小提交或一个都行，标题一行 70 字以内；**不推送、不并别的分支**。

## 4. 底子

- 分支 `claude/win-v76` = `origin/windows` `fae06f43`；英文表重新从 `18e6ef90` 导（6279 条），mac 删掉、Windows 还在用的 14 句挪进 `L10nTable.Kept.cs`。

## 5. 合并和核验

- 并的顺序：explorer → calm → rec → shot → panels → island → settings。每并一块核一遍 `SettingsSyncTests` 条数、`Parts()`、`NativeMethods.txt`、`--leaks`、静态检查。
- 并完另起独立的复查：拿 mac 的差异逐段对 Windows，再照平常用的步骤走一遍；查出来的修完再收共用文档。
- **推送和给 Windows 的检查指令要用户点头**；发布、打 tag 由用户决定。
