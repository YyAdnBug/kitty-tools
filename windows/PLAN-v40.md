# Kitty Tools Windows 版：第四十版方案（块 2：剪贴板的转换、粘贴队列、暂停记录 ▸、第七轮体检第 1 批；托盘菜单、片段编辑和填空整体对 mac）

2026-12-11，PLAN-v38 §2 的块 2。用户：「windows 的功能也要开始对齐 macos……样式布局 windows 都要对齐」；开工后又说「注意整个样式和布局都要对齐 macOS。如果实在有不能对齐的就标注出来」
（PLAN-v38 §0：块 2 另外整体对一遍**托盘菜单**和**片段的编辑、填空**）。

**状态：审查方在 Mac 上写的，一行没编译、没跑单测、没上机。** 分支 `claude/win-v38-clip`（从 `claude/win-v38` 切），交接在 §3（R200–R207），手测在 §4（2870–2939），
更新日志建议在 §5，`MAC-DIFF.md` 要改的在 §6——这几样主会话并的时候收进 `REVIEW.md`、`HANDTEST.md`、`changelog.json`、`MAC-DIFF.md`。

- **对照的 mac**：本地 `refs/heads/macos`（0.11.0）。`a57ba750`（转换那一半，时区日期归块 3）、`b6e5cc9a`（粘贴队列，第七轮体检 N9）、`8dc4b540`（第七轮体检第 1 批：剪贴板与设置数据，
  菜单栏「暂停记录剪贴板 ▸」U6 也在这一个提交里）；托盘菜单对 `Shell/StatusMenuLayout.swift`、`App/AppDelegate+StatusMenu.swift`；片段编辑和填空对 `Clipboard/Dialogs.swift`。
- **对照的 Windows**：`claude/win-v38`（= `origin/windows` `f569358e` + PLAN-v38）。路径相对 `windows/`。
- **设置项**：这一块没有新的设置键（暂停一段、忽略下一次复制、粘贴队列都不存盘，同 mac）。`SettingsSyncTests` 的两个条数**不变**（Shared +0、C 组 +0）；
  新的全局动作 `pasteNext` 的快捷键照已有的规矩自动进 `hotkey:pasteNext`（C 组外的快捷键那一类，按 `DefaultHotKeys` 生成）。
- **英文**：这一块的英文都写在新的一张表 `KittyTools.Core/L10n/L10nTable.Clip.cs`（`L10nTable.cs` 的 `Parts()` 加了一行 `("Clip", Clip())`），并行的几块不撞同一个文件；
  译文照 mac 0.11.0 的 `Localizable.xcstrings`，⌘ 换成 Ctrl、「App」换成「程序」。

## 1. 逐条对照

| # | mac | Windows 原来 | 怎么做 | 规模 | R |
|---|---|---|---|---|---|
| 1 | **0.11.0 第 7 条：剪贴板 ⌘K「转换 ›」**（`a57ba750` N1，`Clipboard/TextTransform.swift`）：大写、小写、首字母大写、去空白、合成一行、繁简、URL / Base64 编解码、JSON 排版 / 压成一行；只列用得上的；结果粘回原 App、记进历史，原条目不动；64 KB 上限；带占位符的片段不给 | 没有 | **照做**。纯逻辑 Core `TextTransform`（期望值照 mac 的单测）；繁简换成系统的 `LCMapStringEx`（`Clipboard/ChineseScript.cs`，Core 里传进去）；Ctrl+K 第一节「转换 ›」、右键同一份；选了走粘贴同一条路、`RecordOwnText` 记进历史（暂停记录、剪贴板关着时不记） | 中 | R200 |
| 2 | **0.11.0 第 8 条：粘贴队列**（`b6e5cc9a` N9）：多选、⌘K「排成队列」，之后每按一次 ⌘V 粘一条、自动换下一条；刘海岛「粘贴队列 2 / 5」带「停止」、菜单栏角标剩几条；没辅助功能时用全局动作「粘贴下一条」 | 没有 | **换成 Windows 的做法**：认 Ctrl+V 用已有的键盘 Raw Input（`ModifierTapListener.RawKey`，只听不拦、程序自己发的键滤掉），不新建钩子；顶部提示「粘贴队列 2 / 5」带「停止」；托盘图标右下角剩几条的数字角标、悬停提示加一行「粘贴队列 2 / 5」（运行时画，`Shell/MenuBitmaps.cs`）；全局动作「粘贴下一条」（不设默认键）、托盘和启动器里排着时才列「粘贴下一条」「停止粘贴队列」、主界面排着时多一格「停止粘贴队列」 | 中 | R201 |
| 3 | **0.11.0 第 11 条：「暂停记录剪贴板 ▸」**（`8dc4b540` U6）：忽略下一次复制 ｜ 15 分钟、1 小时、直到我恢复；到点自己恢复（睡着的时间也算）；手动恢复后「撤销」接着暂停到原来那一刻；隐私标记的复制也算用掉「忽略下一次」；启动器里也有「忽略下一次复制」 | 托盘「暂停记录剪贴板」一个打勾项 | **照做**。托盘没暂停时是子菜单、暂停着时打勾点了恢复；到点按墙上时间、每分钟最多看一次（Windows 的计时器睡眠时不走，§2）；提示的字照 mac | 小 | R202 |
| 4 | **`8dc4b540` E1**：清空普通历史的确认卡，按住 ↩ 的连发不算确认；卡开着时一打字就收起 | 连发不算**已有**（`WasKeyDown`）；打字不收卡 | 搜索框一变（不是程序改的）就收卡 | 小 | R203 |
| 5 | **`8dc4b540` E2**：主界面命令 / 顺序 / 隐藏、转文字词表、启动台隐藏的 App 按长文字（64 KB）收，导入、恢复、同步不再把超过 4096 字的清空 | Windows 的主界面那几项本来就是 C 组的长文字（64 KB）、只在 Windows 之间同步；导出导入不按 4096 截；转文字、启动台没有 | **已有 / 不适用** | — | — |
| 6 | **`8dc4b540` E8**：剪贴板的文件缩略图不在主线程上按路径读（网络盘断了卷还挂着时打开面板会卡几十秒） | 透镜里**已有**（R51 挪到线程池）；**行首图标**（`ClipRowView.KindOf`）和**放大预览**（`ClipQuickLook` 的文件网格、单个文件的缩略图）还在界面线程上 `Directory.Exists` | 界面线程上只按名字猜（没有扩展名的当文件夹，Core `ClipPreviewRules.LooksLikeFolder`，同 mac `typeIcon`），放大预览取缩略图前的「在不在」挪到线程池。动手时（粘贴、打开）的 `File.Exists` 留着（同 mac ponytail） | 小 | R203 |
| 7 | **`8dc4b540` E10**：参数里有密码的脚本不出兜底网页搜索、网页搜索关键词、在文件里搜 | 「别名 空格 参数」认出脚本时只列脚本那几行（`LauncherModel` 里 `ScriptRows` 直接返回），本来就没有这几行 | **已有** | — | — |
| 8 | **`8dc4b540` U7**：太大、读不出的图片也计进没记下来的；底栏改成「上次以来 N 条没记录：疑似密钥、超长文字、太大的图片」 | 只计疑似密钥、超过 5 MB 的文字，说「刚才有 N 条…」 | **照做**：超过 128 MB 读不出的图、解不开的图、存不下的图也计；`PanelFooterText.ClipSkipped` 换成 mac 的说法（单测期望值跟着 mac 改） | 小 | R203 |
| 9 | **`8dc4b540` H1**（测试时限） | — | **不适用**（mac 的 Xcode 测试） | — | — |
| 10 | **托盘菜单整体对 mac 的菜单栏菜单**（PLAN-v38 §0；`StatusMenuLayout` + `buildStatusMenu`） | PLAN-v29 M4 照 mac 0.10.5 排过，留着几处「Windows 习惯 / 原来就这样」的不一样 | 见下表 | 小 | R204 |
| 11 | **片段的编辑和填空整体对 mac**（PLAN-v38 §0；`Dialogs.swift` 的 TextDialog、KeywordDialog、FillDialog） | 填空是几个框一起摆；编辑片段的标题、关键词框的说明和 mac 不一样 | 见下表 | 小 | R205 |

**第 10 条，托盘菜单逐项**（左 mac、右 Windows 原来，「→」后是这一版）：

| mac | Windows 原来 | 这一版 |
|---|---|---|
| ② 四个常用：剪贴板历史、启动器、截图、**划词翻译** | 第四个是输入翻译；划词翻译、划词翻译并替换整个不在托盘里（「一点托盘原来的程序就不在前台了」） | **照 mac**：点托盘里的划词翻译 / 划词翻译并替换，先把前台还给最上面那扇程序窗口、等 180 ms 再取字（同托盘「记下选中的字」早就这么做），「翻译 ›」里整节四项都在 |
| 有新版本时**最上面**一行「更新到 x…」，最后一组是「检查更新…」 | 最后一组那一行变成「更新到 x」 | **照 mac**：最上面一行「更新到 x…」（下载中是「正在下载 37% · 取消」），最后一组一直是「检查更新…」 |
| ① 排着粘贴队列时「粘贴下一条」「停止粘贴队列」 | — | 照 mac（R201） |
| ④「暂停记录剪贴板」没暂停时是子菜单 | 打勾项 | 照 mac（R202） |
| 保持唤醒：开着时「保持唤醒 · 还剩…」；定时的时段里**最上面一行灰字** | 「保持唤醒（…）」；定时那一行在下面、点了去设置 | 照 mac |
| 提醒：暂停到明天时「恢复提醒（暂停到明天 8:00）」 | 只写钟点 | 照 mac |
| 每一项前面家族色的符号、右边快捷键（`⌘,` `⌘Q` 也写着、按得动）、「新」是系统的徽标 | 纯文字、右边快捷键（设置、退出没有）、「新」写在名字后面 | 符号、Ctrl+, / Ctrl+Q 照 mac（复查 C3 C5）；「新」做不到，§6 |

**第 11 条，片段的编辑和填空逐项**：

| mac | Windows 原来 | 这一版 |
|---|---|---|
| 填空（FillDialog）：**一个空一个空问**，标题「填写「称呼」」（没名字的「填写片段里的空」）、右上角「2/3」，↩ / ⇥ 下一个、最后一个 ↩ 粘贴、⇧⇥ 上一个；提示「下一个 ↩ · 上一个 ⇧⇥」；主按钮「下一个」/「粘贴」 | 几个框一起摆，标题「填一下再粘贴」 | **照 mac**（同一个输入框换字和标题，Tab / Shift+Tab 不让焦点跑出对话框） |
| 编辑片段的标题也是「编辑内容」；占位符说明一字不差（`Snippet.placeholderHelp`） | 「编辑片段」；说明换了个先后 | 照 mac |
| 新建片段只在「打关键词展开片段」开着时问关键词；⌘K「关键词…」也只在那时有、名字不带现在的关键词 | 一直问、一直有，名字是「关键词（;addr）…」 | 照 mac |
| 关键词框的占位：新建片段「关键词（可选，如 ;mail：在任何 App 里打出它就换成这段）」、关键词对话框「如 ;mail：…」；关键词对话框下面「保存 ↩ · 打完最后一个字就展开；空着保存就是不要关键词」；存不了的一行红字、每条提醒一行橙字 | 一种占位；没有那行提示；红字和橙字挤在一行 | 照 mac（「App」写「程序」） |

## 2. 替用户定的

1. **转换的子列表进去了才算**（复查 C8 起同 mac）：`PaletteItem` 加了现取的子列表 `LoadSubmenu`（有没有子列表问 `HasSubmenu`），Ctrl+K 里进「转换 ›」、
   右键菜单建这个子菜单时才算，按条目连正文缓存、收起面板清掉（mac `transformCache`）。Windows 的右键菜单（MenuFlyout）是右键那一下整份建好的，所以右键时就算一次。
2. **繁简用系统的 `LCMapStringEx`**：一个字一个字地换（mac 的 ICU 也是字表），一对多的字取系统默认那个，「软件 → 軟體」这种词级说法不换。不带词库、不加包。
3. **粘贴队列认的键**：Ctrl+V（带 Shift 的「粘贴为纯文本」也算，带 Alt 的不算——Ctrl+Alt 是 AltGr；带 Win 的不算）**和 Shift+Insert**（Windows 的另一种粘贴，终端里常用；mac 没有对应的键）。
   修饰键照 Raw Input 这一路的按下 / 松开自己记（复查 B4：原来事后问 `GetAsyncKeyState`，界面线程忙、Ctrl 松得快时会读成没按；mac 用事件自带的修饰键），
   按住不放的连发不算；和「粘贴下一条」绑的组合一样的不算（复查 B3：那一下由热键发 Ctrl+V）。在我们自己的窗口里（面板、启动器的搜索框、便签）按的不算（同 mac）。
4. **「粘贴下一条」从托盘、启动器点**：前台是我们自己时先把前台还给最上面那扇程序窗口、等 180 ms 再发 Ctrl+V（mac 点菜单栏时前台本来就是原来的 App）。
5. **听不到 Ctrl+V 的情况**：Windows 不用授权，Raw Input 一般都在；只在登记失败（`ModifierTapListener.IsListening` 是 false）时按 mac「没给辅助功能」那一路走（只换、到最后一条就结束），
   提示说「现在听不到 Ctrl+V，用「粘贴下一条」换下一条」，不带 mac 的「打开系统设置」。前台是管理员窗口时 Raw Input 可能收不到键（UIPI，没核过）：写成 ponytail。
6. **Kitty 自己借剪贴板又放回**（划词取字的 Ctrl+C 兜底、片段展开）：`ClipboardFormats.CaptureSnapshot` / `RestoreSnapshot` 记下借之前和放回之后的序号（`Restored`），借着的时候（`Borrowing`，
   3 秒没放回就不算了）剪贴板变了不停队列；放回的那个序号认成还是队列这一条（mac `Paster.restored` / `adopt`）。只在真的写回去了才记（复查 B5，同 mac）。
7. **暂停一段的计时**：mac 用连续时钟（睡着也算）；Windows 的 `Task.Delay` 睡眠时不走，改成按墙上时间、每分钟最多看一次，醒来（`WM_POWERBROADCAST`）时当场再看一次（复查 C6）。
8. **转换的结果记进历史**：同 mac（`Paster.recordText`），暂停记录、剪贴板关着（只剩片段）时不记，疑似密钥不记（`RecordOwnText` 自己滤）。没有可粘的窗口时只复制（同粘贴）。
9. **主界面「停止粘贴队列」那一格**：同钉图那两格，排着时接在剪贴板那一节末尾、不让藏；队列开始 / 停了面板开着也跟着重排（`PasteQueueHost.Changed`，复查 C7）。
10. **托盘里的划词翻译**：取的是「最上面那扇程序窗口」的选中，不一定是点托盘前在前台的那扇（同托盘「记下选中的字」已有的做法）。
11. **填空排队时最后一个空的动词是「粘贴」**（mac 排队时 `copies` 是 false）。
12. **E8 里按名字猜文件夹**：没有扩展名的当文件夹（同 mac `typeIcon`）；猜错了只是行首图标不对，透镜和放大预览查到了会换成真的缩略图。
13. **托盘菜单的符号、托盘图标的角标**（复查 C2 C3）：Win32 菜单和托盘图标只认位图，自己画——功能图标的路径数据、圆点由 Core `IconRaster` 算覆盖度（每像素 4×4 采样抗锯齿），
    Segoe 字形和数字用 GDI 画在黑底上取亮度（`Shell/MenuBitmaps.cs`）。菜单项大小是系统小图标（`SM_CXSMICON`），颜色跟当下的深浅色；打勾的项不挂符号（挂了系统就不画勾）。
    角标照 mac：剪贴板蓝底白字、一位数 0.8 / 两位数 0.62 的字号、超过 99 写 99，压在应用图标右下角（直径 0.6）；先后 录制 > 状态屏 > 粘贴队列 > 暂停。
14. **托盘「设置…」「退出」的 Ctrl+, / Ctrl+Q**（复查 C5）：菜单自己的消息循环里只有消息过滤钩子看得到按键（`WH_MSGFILTER`，只在菜单开着时挂），按了收起菜单再做；
    Ctrl+Alt 不算（AltGr）。
15. **大写的一变多**（复查 A2）：.NET 的 `ToUpperInvariant` 只做一对一，补了 ß → SS 和拉丁连字（ﬁ → FI 等）；亚美尼亚连字、希腊带下标 iota 的没补（`TextTransform.Uppercased` 的 ponytail）。

## 3. 交接（`REVIEW.md`「PLAN-v40」，Windows 那边核验）

**R200 剪贴板 Ctrl+K「转换 ›」**（`KittyTools.Core/TextTransform.cs`、`KittyTools/Clipboard/ChineseScript.cs`、`Clipboard/ClipboardPanel.xaml.cs` 的 `ActionItems` / `OffersTransforms` / `PasteTransformed`、单测 `PlanV40Tests` 前六条）
- 先核对：`ChineseScript` 的 `LibraryImport`（`kernel32!LCMapStringEx`，`char*` 进出，AOT 零警告）；`zh-CN` 这个区域名下 `LCMAP_TRADITIONAL_CHINESE` 换不换得了（换不了会返回 0 → 不给繁简两项）。
  `JsonDocument.Parse` 收不收重复的键（.NET 9 起默认收，单测 `Json` 那条 `"a":1,"a":2` 会抓到）。`Uri.EscapeDataString` 遇到落单的代理项抛什么（`Apply` 只接 `UriFormatException` / `ArgumentException`）。
- 要你们做：`dotnet test --filter PlanV40Tests`；手测 2870–2879；英文界面截 Ctrl+K「Transform ›」的子列表看截断。

**R201 粘贴队列**（`KittyTools.Core/PasteQueue.cs`、`KittyTools/Clipboard/PasteQueueHost.cs`、`ClipboardPanel.xaml.cs` 的 `QueueAsync`、`ClipboardFormats.Restored` / `Borrowing`、`ClipboardService.OnClipboardUpdate` 最前面那一行、
`Shell/ModifierTapListener.IsListening`、全局动作 `pasteNext`（`App/HotKeyDefaults.cs` 表尾、`Core/ActionSections.cs`、`Shell/Feature.cs`、`Shell/ShellRuntime.OnHotKey`、`Settings/SettingsWindow.cs` 快捷键分节 / 图标 / 那一行的说明、
`Settings/ShortcutsSheet.cs`）、托盘（`Core/TrayMenuLayout.cs`、`Shell/TrayMenu.cs`、`Shell/Tray.cs` 悬停提示）、启动器（`Launcher/LauncherActions.cs`）、主界面（`Shell/HomeTiles.cs`、`Shell/HomePanel.cs`、`Core/HomeLayout.Unlisted`）、`Glyphs.Queue`）
- 先核对：Raw Input 按下 V 的那一刻 `GetAsyncKeyState(Ctrl)` 读得到按着（`OnRawKey` 在 UI 线程上处理 `WM_INPUT`，应当已经是按下之后）；`await Task.Delay(300)` 之后回到 UI 线程（`PasteQueueHost.SettleLaterAsync`）；
  `ClipboardWriter.WriteEntry` 写完 `GetClipboardSequenceNumber` 只变这一次（要是有延迟渲染、别人读的时候序号又变，队列会当成「被换了」停下——日志 `paste-queue.stop reason=Replaced`）；
  管理员窗口在前台时 Raw Input 收不收得到键。
- 要你们做：单测；手测 2880–2909（2896 要一扇管理员身份的记事本）。

**R202 暂停记录剪贴板 ▸、忽略下一次复制**（`Shell/ShellRuntime.cs` 的 `TogglePauseClipboard` / `PauseClipboard` / `SetClipboardPaused` / `ResumeClipboardAtAsync` / `ToggleSkipNextCopy`、`Clipboard/ClipboardService.cs` 的 `SkipsNextCopy` / `SkippedNext`、
`Shell/TrayMenu.PauseClipboardItem`、`Launcher/LauncherActions.cs` 的 `SkipNextCopy`、`NativeMethods.txt` 加了 `CountClipboardFormats`）
- 先核对：`PInvoke.CountClipboardFormats()` 生成出来的签名（`int`）；`ResumeClipboardAtAsync` 在 UI 线程上接着跑（`SetClipboardPaused` 改 `Tray`）。
- 要你们做：手测 2910–2919。

**R203 第七轮体检第 1 批**（`ClipboardPanel.OnSearchTextChanged`（E1）、`Core/ClipPreviewRules.LooksLikeFolder` + `ClipRowView.KindOf` + `ClipQuickLook`（E8）、`ClipboardFormats.ClipboardCapture.ImageTooLarge` + `ClipboardService` 的 `_skippedImages` + `Core/PanelFooterText.ClipSkipped`（U7））
- 先核对：`PlanV29SnippetsTests.SkippedCopiesNotice` 的期望值是照 mac 8dc4b540 改的（mac 自己的单测同一个提交里改了），不是为了变绿改的。
- 要你们做：手测 2920–2925。

**R204 托盘菜单对 mac**（`Core/TrayMenuLayout.cs`：`Top` 第四个换成 `selectionTranslate`、`Unlisted` 只剩 `home`、排着队那两项；`Shell/TrayMenu.cs`：最上面的更新、划词翻译先还前台、保持唤醒和提醒子菜单的字；
单测 `PlanV29HomeTests` 的托盘那几条照 mac 改了期望值）
- 先核对：托盘里点「划词翻译」时 `RunningProcesses.TopAppWindow()` 拿到的是不是点托盘前那扇（多开几扇窗口试）。
- 要你们做：手测 2926–2931；浅色、深色各截一张托盘菜单（只截菜单本身）。

**§7 逐行核对后补的**（第二个提交）：「转换 ›」里的占位「搜索转换」和空结果「没有匹配的转换」（`ClipPalette.SubmenuTitle` / `EmptyTextFor`，
`ClipboardPanel.UpdatePalettePlaceholder`）、子列表行的读屏提示「打开子列表」、启动器「粘贴下一条」的副标题和剪贴板一节的先后、关键词框长度上限、
托盘快捷提醒算用过提醒、暂停提醒到明天的提示——都归在下面各自的 R 里核。

**R205 片段的编辑和填空对 mac**（`Clipboard/ClipDialogs.cs`：`ShowInputs` 重写、`ShowKeyword` 多一行提示、`ShowNewSnippet` 多一个 `asksKeyword`、`KeywordField` 分两行、`Open` 多一个 `header`、`PlaceholderHelp` 换成 mac 那句；
`ClipboardPanel.xaml.cs`：`KeywordsOn`、编辑内容的标题、「关键词…」那一项）
- 先核对：填空框上 `PreviewKeyDown` 吃掉 Tab / Shift+Tab 以后焦点确实不跳出对话框；换一格时 `box.Text` 换掉、插入点在末尾。
- 要你们做：手测 2932–2939。

**R206 英文**（`KittyTools.Core/L10n/L10nTable.Clip.cs`、`L10nTable.cs` 的 `Parts()`、`L10nTests` 的 `NotTranslated` 给 `LauncherActions.cs` 加了「粘贴队列」「下一条」两个只进搜索的词）
- 要你们做：`L10nTests` 全过（尤其 `WindowsTablesDoNotRepeat`：并的时候别的块要是也写了同一个键，留一边）；`KITTY_LANGUAGE=en` 看托盘菜单、Ctrl+K、填空、提示。

**R207 独立复查（2026-12-11，20 条）退回来补的**（第三个提交；§7 里标「复查 Xn」的行）：
- 编不过 / 会错：`TextTransform.Newlines` 的 U+2028 / U+2029 改成转义（B1）；图片排队那一刻就读进内存、DIB 转好（B2）；「粘贴下一条」绑的组合本身像粘贴时不先算一次（B3）；
  修饰键照 Raw Input 自己记、不事后问 `GetAsyncKeyState`（B4，`Core/PasteQueue.cs` 的 `PasteKeys.Key`）；`RestoreSnapshot` 真写回去了才记 `Restored`（B5）；摘要按字素截（B6）。
- 细节：首字母大写照 mac 的规则（A1）；大写补 ß、拉丁连字（A2）；JSON 认到 1000 层（A3）；托盘保持唤醒那一行只写 `Status()`（A4）；「没能排成队列」按种类说原因、出错的样子（A5）；§6 补全（A6）。
- 照 mac 做：关键词框半角字母数字的输入范围（C1）；托盘图标剩几条的数字角标（C2，新文件 `Shell/MenuBitmaps.cs`、`KittyTools.Core/IconRaster.cs`）；
  托盘菜单项前面家族色的符号（C3）；底栏「N 条没记录」前的橙色三角（C4，`BarNotice` / `PanelFooter.ShowNotice` 多一个 `warning`）；托盘 Ctrl+, / Ctrl+Q（C5）；
  醒来当场看一眼定时暂停（C6）；主界面「停止粘贴队列」那一格跟着队列（C7，`PasteQueueHost.Changed`）；「转换 ›」进去才算（C8，`PaletteItem.LoadSubmenu`）。
- **先核对**：`MenuBitmaps` 的 GDI 声明（自己写的 `LibraryImport`，没用 CsWin32）、`CreateDIBSection` 32 位从上往下、`DrawTextW` 在 DIB 上 `ANTIALIASED_QUALITY` 出来是灰度（要是成了 ClearType 彩边，覆盖度取的是三通道最大值，照样能用但边会粗一点）；
  菜单项位图是预乘 alpha（`MIIM_BITMAP` 在主题菜单里按 `AC_SRC_ALPHA` 贴，透明处不发黑）；托盘图标的颜色位图当直通 alpha 读写（`GetIconInfo` / `GetDIBits` / `CreateIconIndirect`），
  角标边上要是有黑边，就是系统要的是预乘——把 `MenuBitmaps.Badge` 里两处 `premultiplied: false` 改成 true、`IconPixels` 读出来先预乘；`WH_MSGFILTER` 的 `MSGF_MENU` 里 Ctrl+, 收得到；
  `TrayMenu` 改成了 `unsafe` 类（函数指针、`sizeof`）。单测 `PlanV40Tests` 的 `RastersPathsAndDiscs` / `ComposesColors` / `RecognizesPasteKeys`。
- **要你们做**：手测 2876、2885、2887、2889、2892、2913、2925、2931a、2938；托盘图标和菜单在 100% / 150% / 200% 缩放、浅色 / 深色各截一张。

## 4. 手测（`HANDTEST.md`「PLAN-v40：剪贴板的转换、粘贴队列、暂停记录 ▸，托盘和片段对 mac（2870–2939）」）

2870. **转换的子列表**：复制一句英文（如「Hello kitty Tools」），Alt+C → Ctrl+K → 第一节有「转换 ›」；→ 进去：大写、小写、首字母大写、URL 编码、Base64 编码（没有繁简、JSON、解码这些用不上的）；
      选「首字母大写」→ 面板收起，前台程序里粘出「Hello Kitty Tools」；再 Alt+C → 最前面多了一条「Hello Kitty Tools」，原来那条还在、没被挪到最前。
2871. **JSON**：复制 `{"b":1,"a":[1.10,0.1,1e3],"b":2}` →「转换 ›」里有「JSON 排版」、没有「JSON 压成一行」；选排版 → 粘出两格缩进的多行 JSON：b 在 a 前面、两个 b 都在、数字还是 1.10、0.1、1e3；
      对这条新的再开「转换 ›」→ 有「JSON 压成一行」、没有「JSON 排版」，压出来和原来那条一字不差。
2872. **繁简**：复制「這是繁體中文」→ 有「繁体转简体」、没有「简体转繁体」，选了粘出「这是繁体中文」；复制「这是简体中文」→ 反过来。
2873. **Base64**：复制 `S2l0dHkg5bel5YW3` → 有「Base64 解码」，粘出「Kitty 工具」；复制 acme、academy、12345 → 没有「Base64 解码」（只有编码）；JWT 中间那段
      （`eyJzdWIiOiIxMjM0NTY3ODkwIiwibmFtZSI6IkpvaG4gRG9lIiwiaWF0IjoxNTE2MjM5MDIyfQ`）→ 有「Base64 解码」。
2874. **URL**：复制 `a b&c=中` → 「URL 编码」粘出 `a%20b%26c%3D%E4%B8%AD`；对它再「URL 解码」还原；复制 `100%` → 没有「URL 解码」。
2875. **哪些条目有**：进「转换 ›」后搜索框的占位是「搜索转换」，打一个对不上的词 → 「没有匹配的转换」；讲述人念「转换」那一行时带「打开子列表」；
      「转换 ›」里打字过滤只过滤这一级，← / Esc 回第一级、选中「转换」那一行；右键一条文字 → 同样有「转换」子菜单。多选、图片、文件、带 `{cursor}` 的片段、超过 64 KB 的一大段 → 没有「转换」；不带占位符的片段有。
2876. **大段不卡**：复制一段 60 KB 左右的中文，Ctrl+K、右键都马上出来；进「转换 ›」那一下也不卡。**首字母大写**：复制 `hello-world o'neil 1st place 中文abc`
      →「首字母大写」粘出 `Hello-World O'neil 1St Place 中文Abc`；复制 `straße` →「大写」粘出 `STRASSE`。
2877. **暂停记录时**：托盘暂停记录剪贴板，用「转换」粘贴 → 照常粘出来，历史里不多一条。
2878. **疑似密钥**：开着「不记录疑似密钥和银行卡号」（默认开），复制 `c2stYWJjZGVmZ2hpamtsbW5vcHFyc3R1dnd4eXoxMjM0NTY=`，「转换 › Base64 解码」→ 粘出 `sk-abc…`，历史里不多一条。
2879. **英文界面**：Ctrl+K 是「Transform ›」，子列表「Uppercase」「Capitalize Words」「Clean Up Whitespace」「To Simplified Chinese」「Pretty-Print JSON」「Base64 Decode」…，一行放得下。
2880. **排成队列**：剪贴板历史里 Shift+↓ 勾三条文字 → Ctrl+K 第一节粘贴、复制那几项下面有「排成队列」；只选中一条（不勾）时没有。选它 → 面板收起，
      顶部「粘贴队列 1 / 3 · 每按一次 Ctrl+V 粘一条，粘完自动换下一条」带「停止」；托盘图标悬停多一行「粘贴队列 1 / 3」。
2881. **一条条粘**：接上一条，点进记事本 → Ctrl+V 粘出勾的三条里最早复制的那一条；约 0.3 秒后顶部「粘贴队列 2 / 3」+ 第二条的开头、悬停提示变「2 / 3」；
      再 Ctrl+V 粘第二条、再 Ctrl+V 粘第三条 → 顶部「粘贴队列已粘完 · 3 条」、悬停提示那一行没了；再 Ctrl+V 还是第三条。剪贴板历史里这三条的先后不变、没多出新条目。
2882. **连按、连发**：排一个五条的队列，Ctrl+V 连着飞快按两下 → 两下粘的都是第一条、只往后挪一条（2 / 5）。按住 Ctrl+V 不放（连发）→ 只算一次。
      Ctrl+Shift+V（浏览器里粘贴为纯文本）、Shift+Insert 也算一次；Ctrl+Alt+V 不算。在启动器、剪贴板面板的搜索框里 Ctrl+V → 不往后挪。
2883. **复制了别的就停**：排着时在别处 Ctrl+C 复制一段别的字 → 顶部「粘贴队列已停止 · 剪贴板换成了别的内容」；接着 Ctrl+V 粘的是刚复制的那段（没被队列冲掉）。
2884. **几种停法**：另排一个，分别点顶部的「停止」、托盘最上面的「停止粘贴队列」、启动器搜「停止粘贴队列」、主界面剪贴板那一节末尾的「停止粘贴队列」→ 都停下，剪贴板里留着停下时那一条。
2885. **关掉剪贴板**：排着时 设置 › 通用 › 功能 关掉剪贴板 → 队列停（顶部不说），托盘图标的数字角标、悬停提示那一行都没了。
      **角标**：排一个三条的队列 → 托盘图标右下角蓝底白字「3」，粘一条变「2」；浅色、深色任务栏，100% / 150% / 200% 缩放各看一眼字清不清楚。
2886. **启动器的先后**：排着时打「剪」→ 剪贴板历史、粘贴下一条、片段、暂停记录剪贴板、忽略下一次复制、停止粘贴队列这个先后（「粘贴下一条」副标题是 Kitty Tools）。
      **托盘**：排着时右键托盘 → 最上面一组「粘贴下一条」「停止粘贴队列」，下面剪贴板那一族照旧只单列「片段」（没多出「剪贴板与启动器 ›」）；不排时这两项都没有。
      启动器搜「粘贴下一条」「队列」只在排着时找得到；主界面里没有「粘贴下一条」那一格。
2887. **暂停记录时排队**：托盘暂停记录剪贴板，再排一个队列 → 照样一条条粘，粘的东西都不进历史；托盘图标右下角是队列的数字（灰色暂停角标让给它），悬停提示两行都在；队列停了又回到暂停角标。
2888. **快捷键页**：设置 › 快捷键 剪贴板那一节「剪贴板历史」下面一行「粘贴下一条」，说明「剪贴板 Ctrl+K「排成队列」后按它粘下一条；平时直接按 Ctrl+V 就会自动换下一条」；没有默认键。
2889. **粘贴下一条（快捷键）**：给它设 Ctrl+Alt+Shift+V（再试一次设成 Ctrl+Shift+V：每按一下照样粘出这一条再换，不跳过）。排一个三条的队列，在记事本里按它 → 粘出第一条、顶部换成 2 / 3；再按 → 第二条。没排队时按 → 顶部「没有排着的粘贴队列 · 在剪贴板历史里多选几条，Ctrl+K「排成队列」」。
2890. **粘贴下一条（托盘、启动器）**：排着时右键托盘点「粘贴下一条」→ 粘进最上面那扇程序窗口、往后挪一条；启动器里 Enter「粘贴下一条」→ 粘回原来的窗口。
2891. **{input} 片段一起排**：带 `{input:称呼}` 的片段和两条文字一起勾 →「排成队列」先在面板里问称呼（最后一个空的按钮是「粘贴」），填完才排，Ctrl+V 粘出的是填好的字。
2892. **图片、文件**：含一张图片、一个文件的多选也能排，图片粘进画图 / Word 是图，文件粘进资源管理器是文件。图片文件被删了的条目一起勾 →「没能排成队列 · 这张图片的文件已丢失」（红色）；
      文件都被移走了的 →「文件已被移走或删除」。排好以后到 %LOCALAPPDATA% 的 images 里删掉那张图 → 照样粘得出来（排队那一刻读进内存了）。
2893. **借剪贴板再放回不停**：排一个三条的队列：在一个读不到选区的程序里（走 Ctrl+C 兜底的那种）划词 Alt+D 翻译一次，回来 Ctrl+V → 粘的是第一条、顶部照常换成 2 / 3（不说「剪贴板换成了别的内容」）；
      打一个片段关键词展开，再 Ctrl+V → 粘的是第二条、照常换成 3 / 3。
2894. **面板里粘别的就停**：排着时从剪贴板面板 Enter 粘了别的一条 → 队列当场停。
2895. **日志**：排一次、粘完，logs 里 `paste-queue.start count=3 listening=True` 和 `paste-queue.stop reason=Finished`；不写剪贴板的内容。
2896. **管理员窗口**（没核过）：以管理员身份开一扇记事本，排着队在里面 Ctrl+V → 粘的是这一条；看会不会自动往后挪（不会就按「粘贴下一条」换，结果写进 REVIEW）。
2897. **英文界面**：Ctrl+K「Queue for Pasting」、顶部「Paste Queue 2 / 5」+「Stop」、托盘「Paste Next」「Stop Paste Queue」、快捷键页那一行和下面的说明都是英文，没有截断。
2898–2909. （留空）
2910. **暂停 ▸ 子菜单**：右键托盘 →「暂停记录剪贴板 ▸」：忽略下一次复制 ｜ 15 分钟、1 小时、直到我恢复。
2911. **忽略下一次复制**：点它 → 顶部「下一次复制不记录 · 复制一次之后照常记录」带「撤销」；去密码管理器（或者任意程序）复制一次 → 顶部「这一次复制没有记录 · 之后照常记录」，历史里没有；
      再复制一段普通文字 → 照常进历史。再右键托盘 →「暂停记录剪贴板 ▸」里「忽略下一次复制」等着时打勾、再点一次是「照常记录剪贴板」。
2912. **定时暂停**：「暂停记录剪贴板 ▸ 15 分钟」→ 顶部「已暂停记录剪贴板 · 复制的内容不进历史，15:30 自动恢复」（写几点），托盘图标挂暂停角标、悬停提示「已暂停记录剪贴板」；
      15 分钟后 → 顶部「已恢复记录剪贴板 · 暂停的时间到了」，角标没了。
2913. **睡着也算**：「15 分钟」后让电脑睡眠半小时 → 醒来当场恢复、顶部「已恢复记录剪贴板 · 暂停的时间到了」。
2914. **手动恢复再撤销**：定时暂停中右键托盘点「暂停记录剪贴板」（打着勾）→ 恢复、顶部「已恢复记录剪贴板」带「撤销」；点「撤销」→ 接着暂停到原来那一刻（顶部写的还是原来那个钟点）。
2915. **直到我恢复**：选它 → 「复制的内容不进历史，再点一次恢复」；启动器 Enter「暂停记录剪贴板」同样是暂停到手动恢复。
2916. **启动器**：没暂停时搜「忽略」→ 有「忽略下一次复制」，Enter 后再搜，副标题「等着下一次复制」；暂停着时搜不到它。
2917. **暂停时清掉忽略**：点了「忽略下一次复制」再暂停记录 → 恢复后复制一次照常进历史（「忽略」已经清掉）。
2918. **英文界面**：「Pause Clipboard Recording ▸」里「Ignore Next Copy」「15 Minutes」「1 Hour」「Until I Resume」；顶部「Paused clipboard recording · What you copy isn’t saved to history. Resumes at 3:30 PM.」。
2919. （留空）
2920. **E1 打字收卡**：Alt+C → Ctrl+K 选「清空普通历史…」，按 Enter 不松手停一秒 → 只开了确认卡，历史还在；松开再按一次 Enter → 清空。
2921. **E1**：再打开确认卡，不理它直接打几个字 → 卡收起、照常搜索；接着按 Enter → 粘贴选中的那条，不清空。
2922. **E8 网络盘**：从共享文件夹（NAS / 另一台电脑的共享）拷一个文件，拔掉网线（映射的盘还在），Alt+C → 面板马上出来、不转圈；那条文件是类型图标；Ctrl+Y 放大预览也马上出来。连着网时选中它 → 透镜里换成真的缩略图。
2923. **E8 文件夹**：复制一个没有扩展名的文件夹 → 行首是文件夹图标；复制一个 `报告.docx` → 文件图标。
2924. **U7**：在画图里画一张很大的图（或从别的程序拷一张超过 128 MB 的位图）复制，Alt+C → 底栏「上次以来 1 条没记录：太大的图片」，历史里没有它；英文界面「Skipped 1 copy: large images」，右边的提示没被挤掉。
2925. **U7 说法**：开着「不记录疑似密钥」复制一个 `sk-…` 的密钥 → 下次 Alt+C 底栏前面一个橙色三角「上次以来 1 条没记录：疑似密钥 · 设置…」。
2926. **托盘四个常用**：右键托盘 → 第二组是剪贴板历史、启动器、截图、**划词翻译**；在记事本里选中一段字，点托盘里的「划词翻译」→ 翻的是记事本里选中的那段。
2927. **托盘「翻译 ›」**：里面是划词翻译、输入翻译、划词翻译并替换、截图翻译、复制即译（打勾）；在记事本里选中一个词，点「划词翻译并替换」→ 记事本里那个词换成译文。
2928. **托盘更新**：有新版本时右键托盘 → 最上面一行「更新到 x…」，最后一组是「检查更新…」；下载中最上面一行是「正在下载 37% · 取消」，点了就取消。
2929. **托盘保持唤醒**：添加保持唤醒插件、开 30 分钟 → 托盘「保持唤醒 · 还剩 30 分钟」这样；设了定时、在时段里 → 子菜单最上面一行灰字「定时 · 到 18:00」（不重复「按定时」）点不了。
2930. **托盘提醒**：点「暂停到明天 8:00」→ 顶部「提醒暂停到明天 8:00」；之后再右键 →「恢复提醒（暂停到明天 8:00）」；「暂停全部提醒 1 小时」之后 →「恢复提醒（暂停到 16:30）」。
2931a. **托盘的符号和快捷键**：右键托盘 → 每一项前面一个家族色的符号（剪贴板蓝、截图、翻译各自的色，设置那一组灰），子菜单的父项用那一节第一项的符号；
      打勾的项（复制即译开着时）照常画勾；浅色、深色、150% 缩放下符号不糊、不错位。「设置…」右边「Ctrl+,」、「退出 Kitty Tools」右边「Ctrl+Q」：菜单开着时按 Ctrl+, → 菜单收起、打开设置；Ctrl+Q → 退出。
2931. **托盘英文**：英文界面右键托盘，各项英文、没有截断（「Resume Reminders (Paused Until Tomorrow 8:00 AM)」）。
2932. **填空一个一个问**：建一条片段 `您好 {input:称呼}，{input:事由}`，在记事本里粘它 → 面板里一张卡「填写「称呼」」右上角「1/2」，下面「下一个 Enter」；填完 Enter →「填写「事由」 2/2」，
      下面「粘贴 Enter · 上一个 Shift+Tab」，按钮是「粘贴」；Shift+Tab 回到称呼、填的字还在；Enter、Enter 粘出填好的整句。
2933. **Tab 不跑**：在第一个空上 Shift+Tab、最后一个空上 Tab → 什么都不做，焦点还在框里；Esc → 不粘。
2934. **没名字的空**：`{input}` → 标题「填写片段里的空」，占位「要填进去的字」。复制（Ctrl+Enter）走同一张卡，最后一个空的按钮是「复制」。
2935. **打关键词展开的填空**：给上面那条设关键词，在记事本里打出来 → 面板弹出、同样一个一个问，粘回记事本。
2936. **编辑片段**：Ctrl+E 编辑一条片段 → 标题「编辑内容」，下面「保存 Ctrl+Enter · 占位符：{date} 日期、…」（同 mac 那一句）。
2937. **关键词跟开关走**：设置 › 片段 关掉「打关键词展开片段」→ Ctrl+N 新建片段只有名称和正文两格；Ctrl+K 里没有「关键词…」。打开以后 → 新建片段多一格「关键词（可选，如 ;mail：在任何程序里打出它就换成这段）」，Ctrl+K 有「关键词…」（名字不带现在的关键词）。
2938. **关键词对话框**：Ctrl+K「关键词…」→ 占位「如 ;mail：在任何程序里打出它就换成这段」，最多打得进 32 个字；中文输入法开着时点进这个框，输入法是英文模式，下面「保存 Enter · 打完最后一个字就展开；空着保存就是不要关键词」；打一个和别的片段一样的 → 一行红字、保存置灰；
      打一个全是字母的 → 一行橙字、照样能存；两样都有时红字一行、橙字一行。
2939. **英文界面**：填空「Fill In “Name”」「Next」「Previous」，关键词「Like ;mail: type it in any app to replace it with this」，没有截断。

## 5. 更新日志建议（0.6.0，type 只用 feat / fix / perf / ui）

```json
{ "type": "feat", "scope": "剪贴板", "text": "Ctrl+K「转换 ›」：大写、小写、首字母大写、去空白、合成一行、繁简互转、URL / Base64 编解码、JSON 排版或压成一行，只列用得上的，结果粘回去并记进历史",
  "textEn": "Clipboard Ctrl+K › Transform: uppercase, lowercase, capitalize words, clean up whitespace, join lines, convert between Traditional and Simplified Chinese, encode or decode URL and Base64, and pretty-print or minify JSON; only the ones that apply are listed, and the result is pasted and saved to history" },
{ "type": "feat", "scope": "剪贴板", "text": "粘贴队列：在剪贴板历史里勾几条，Ctrl+K「排成队列」，之后在别的程序里每按一次 Ctrl+V 粘一条、自动换下一条；顶部和托盘图标上看得到排到第几条，随时能停。另有全局动作「粘贴下一条」",
  "textEn": "Paste Queue: select several items in Clipboard History and choose Ctrl+K › Queue for Pasting, then each Ctrl+V in another program pastes the next one. The top notice and the tray icon show where you are, and you can stop at any time. There’s also a new Paste Next action" },
{ "type": "feat", "scope": "剪贴板", "text": "托盘「暂停记录剪贴板 ▸」能只忽略下一次复制，或暂停 15 分钟这样一段时间、到点自动恢复",
  "textEn": "Pause Clipboard Recording ▸ in the tray can skip just the next copy, or pause for a while such as 15 minutes and resume on its own" },
{ "type": "ui", "scope": "全局", "text": "托盘菜单照 Mac 版又对了一遍：四个常用里换回划词翻译，有新版本时「更新到 x…」在最上面；片段的填空一个空一个空地问",
  "textEn": "The tray menu matches the Mac version more closely: Translate Selection is back among the four common items, and “Update to x…” sits at the top when there’s a new version. Snippet fill-ins now ask for one blank at a time" },
{ "type": "fix", "scope": "剪贴板", "text": "清空普通历史的确认卡开着时打字会收起卡，接着按 Enter 不会误清空；网络盘断开时打开剪贴板面板不再卡；太大、读不出的图片也算进「上次以来 N 条没记录」",
  "textEn": "Typing while the Clear History confirmation is open now dismisses it, so pressing Enter afterward won’t clear your history by mistake; the clipboard panel no longer hangs when a network drive is disconnected; images too large or unreadable now count toward “Skipped N copies”" }
```

## 6. `MAC-DIFF.md` 要改的

**删掉 / 改掉**（这一版照 mac 了）：
- 「主界面」那一节「托盘菜单和启动器的内置动作里没有「划词翻译」「划词翻译并替换」……」：**删掉托盘那半句**（启动器那半归块 3 定）。
- 「第 7 批：主界面和托盘菜单」里「**托盘右键「四个常用」第四个是输入翻译**……」整条删掉；下一条「托盘菜单没有 mac 状态屏里的「退出「X」」一项……；「更新到 x」照旧在最后一组的「检查更新」那一行」
  **删掉「更新到 x」那半句**（状态屏那半句留着：在状态屏里点托盘图标直接退出，见下面）。
- 「第 2 批：片段和剪贴板」里「**片段的入口**：托盘「片段」一项在第一节「剪贴板历史」下面（mac 右键菜单单列）」：PLAN-v29 M4 以后托盘和 mac 一样单列「片段」，**删掉托盘那半句**（启动器、速查表那半归块 3 / 块 6）。
- 「便签」那一节「托盘「便签」一节不画节标题」：PLAN-v29 M4 以后是「便签 ›」子菜单（同 mac），**删掉**。
- 「打关键词展开片段」那一条里「带 {input} 的在剪贴板面板里填空（mac 是自己的小面板）」：mac 也是呼出剪贴板面板在里面问（`AppDelegate+Lifecycle` 的 `snippetExpander.fill`），**删掉这半句**。

**加上**（做不到、或者 Windows 多出来的，写明原因；复查之后照 mac 补上的不再列）：
- **托盘菜单的样子**（PLAN-v40 R204）：项、顺序、分组、子菜单、打勾、文字、家族色的符号、「设置…」「退出」的 Ctrl+, / Ctrl+Q 都照 mac 了。做不到的：
  ①「新」写在名字后面（系统菜单画不了 mac 那种徽标，原有的「新功能标记」那条）；②状态屏各状态前面是状态屏的符号、不是它的表情（GDI 画字只有单色，彩色表情画不出来）；
  ③「更新到 x…」下面没有 mac 那一行「这一版改了什么」的小字（Win32 菜单项没有副标题；更新摘要本身归块 7）；④打勾的项不挂符号（Win32 菜单挂了位图就不画勾，mac 两样都有）；
  ⑤符号是 Segoe 字形和功能图标，和 mac 的 SF 符号长得不一样（timer、eye.slash、square.grid 这类换成意思最近的 Segoe 字形）。
- **剪贴板「转换」子列表的符号**（PLAN-v40 R200）：Segoe 字形近似 mac 的 SF 符号；Base64 和 JSON 两节都用 Code 字形（Segoe 没有 # 和 {} 的现成字形）。
- **粘贴队列**（PLAN-v40 R201）：Shift+Insert 也算一次粘贴（Windows 的另一种粘贴键，mac 没有）；「粘贴下一条」从托盘、启动器点时先把前台还给最上面那扇程序窗口（mac 点菜单栏时前台没变）；
  前台是管理员窗口时可能听不到 Ctrl+V（UIPI，待核），用「粘贴下一条」换；托盘图标的数字角标是运行时画在应用图标上的（mac 菜单栏图标是系统画的视图）。
- **剪贴板「转换」的繁简**（PLAN-v40 R200）：用系统的字对字转换（`LCMapStringEx`），和 mac 的 ICU 一样不做词级的说法；一对多的字取系统默认那个，可能和 mac 换出来的不一样。
- **剪贴板「转换」的大写**（PLAN-v40 R200）：补了 ß 和拉丁连字的一变多，别的特殊大小写（亚美尼亚连字、希腊带下标 iota）没补。
- **片段关键词框**（PLAN-v40 R205）：mac 只收英文类输入法（`romanOnly`）；Windows 设成半角字母数字的输入范围，输入法在这个框里默认英文，但用户还能手动切回中文模式打（WinUI 没有「只收英文」的硬开关），打出来的汉字照旧红字拦着。

## 7. 细节核对表（2026-12-11 主会话要求「多注意每一个功能的细节」后加的；照 mac 提交的 diff 逐行对，行号按本分支最后一个提交）

状态：**已做** = 第一个提交里就照 mac 写了；**补** = 逐行对出来补上的、或者独立复查（2026-12-11，20 条）退回来补的；**已有** = Windows 原来就是这样；**不跟 / 不适用** = 后面写原因。
mac 路径省略 `macos/KittyTools/`；Windows 路径省略 `windows/`，App 的写文件名，Core 的写 `Core/`。

### 7.1 剪贴板「转换 ›」（mac `a57ba750`，`Clipboard/TextTransform.swift`、`ClipboardPanelModel.swift`、`ClipboardPanelView.swift`、`ClipBar.swift`、`Shell/ActionMenu.swift`）

| mac | Windows | 状态 |
|---|---|---|
| 「转换 ›」只对一条文字；多选、图片、文件不给（`actions(for:targets:)`） | `ClipboardPanel.xaml.cs:2302`（`single is not null && OffersTransforms`）、`:2410` | 已做 |
| 带占位符的片段不给（`Snippet.expand(text, clipboard: { nil }).text == text`），不带的照给 | `ClipboardPanel.xaml.cs:2410`（`SnippetRules.Expand` 不读剪贴板、填空当空的比一遍） | 已做 |
| 空的、超过 64 KB（UTF-8）的不给（`offers`、`maxBytes`） | `Core/TextTransform.cs:34`、`:41` | 已做 |
| 位置：第一节（粘贴、复制那一节）末尾，在「排成队列」后面、「复制图中文字」前面；只剩片段时照样有 | `ClipboardPanel.xaml.cs:2298`–`2309` | 已做 |
| 名字「转换」、子列表是一级子列表（同「移到收藏夹 ›」），符号 `arrow.left.arrow.right` | `ClipboardPanel.xaml.cs:2304`，`Glyphs.Swap`（Segoe 的 Switch） | 已做（符号是 Segoe 近似） |
| 子列表的项、先后、名字：大写｜小写｜首字母大写 ‖ 去掉首尾空白和空行｜合成一行 ‖ 繁体转简体｜简体转繁体 ‖ URL 编码｜URL 解码 ‖ Base64 编码｜Base64 解码 ‖ JSON 排版｜JSON 压成一行；节之间发丝线 | `Core/TextTransform.cs:43`（名字）、`:61`（分节），枚举顺序同 `allCases` | 已做 |
| 每一项的符号（capslock、eraser、percent、curlybraces……） | `ClipboardPanel.xaml.cs:2435` | 已做（Segoe 近似：Base64 和 JSON 两节都是 Code 字形，Windows 没有 # 和 {} 的现成字形） |
| 只列用得上的：解不出来的、换完和原文一样的不列（mac 按字节比） | `Core/TextTransform.cs:122`（按字比，Ordinal） | 已做 |
| 大写 / 小写不随系统语言（`uppercased()`）；ß → SS、ﬁ → FI 这类一变多 | `Core/TextTransform.cs:129`（`Uppercased`：`ToUpperInvariant` 再补 ß 和拉丁连字） | **补**（复查 A2；别的特殊大小写没补，ponytail、§6） |
| 首字母大写（mac `capitalized`）：前一个字不是有大小写的字母就大写，撇号不算断开（hello-world → Hello-World、中文abc → 中文Abc、1st → 1St、o'neil → O'neil） | `Core/TextTransform.cs:145` | **补**（复查 A1：原来只在空白后大写；单测加了这几个） |
| 去空白、合成一行认的换行：\n \r \v \f U+0085 U+2028 U+2029（Swift `isNewline`） | `Core/TextTransform.cs:38`（复查 B1：原来 U+2028 / U+2029 直接写成了字，编不过） | **补** |
| 去空白：每行去首尾空白、去掉空行、缩进也去 | `Core/TextTransform.cs:169` | 已做 |
| 合成一行：和识字、翻译接行同一个规则；只有一行（空行不算）的不给 | `Core/TextTransform.cs:175` 调 `OcrText.JoinLine` | 已做 |
| 繁简：没有汉字的不跑；系统转写 | `Core/TextTransform.cs:182`；`ChineseScript.cs:14`（`LCMapStringEx`） | 已做（系统字对字，§2 第 2 条） |
| URL 编码只留 RFC 3986 不保留字符 | `Core/TextTransform.cs:107`（`Uri.EscapeDataString`） | 已做 |
| URL 解码：% 后面不是两位十六进制、不是 UTF-8 的整个不给；加号不当空格 | `Core/TextTransform.cs:199` | 已做 |
| Base64 编码 UTF-8 | `Core/TextTransform.cs:92` | 已做 |
| Base64 解码：换行折开、网址安全、没补 =；中间有空格不认；没补 = 的至少 8 个字、第一个字后面有大写；解出来是 UTF-8、每个字像人写的 | `Core/TextTransform.cs:243`、`:300` | 已做（.NET 的 Base64 会跳过空格，另外先拦了） |
| JSON：顶层对象 / 数组；只验合法、照原文重排，数字、重复键、键序、转义原样；缩进两格、冒号后一个空格、空的 {} [] 不拆；很深的也认 | `Core/TextTransform.cs:312` 起，`:323`（`MaxDepth = 1000`） | 已做 / **补**（复查 A3：.NET 默认只认 64 层） |
| 选了一项：换出来的字当新文字粘回原 App（和粘贴同一条路：收起面板、粘回），纯文本 | `ClipboardPanel.xaml.cs:2451`（`Paster.Paste` + `WriteText`） | 已做 |
| 记进历史（暂停记录、剪贴板关着、疑似密钥不记），原来那条不动、不挪到最前 | `ClipboardPanel.xaml.cs:2458`、`:2465`（`RecordOwnText` 自己滤疑似密钥） | 已做 |
| 没有可粘的窗口时（Windows 才有这种：从托盘打开） | `ClipboardPanel.xaml.cs:2458` 只复制、收起时记（同粘贴） | 已做（Windows 多出来的情况） |
| → 进子列表（插入点在过滤词末尾时）；← 在过滤词空时回上一级、选中进去的那一行；Esc 先回第一级 | `ClipPalette.cs:218`、`:230`（原有的子列表规矩） | 已有 |
| 子列表里打字只过滤这一级（拼音首字母也认） | `ClipPalette.cs` `Render`（`Search.MatchesTitle`） | 已有 |
| 进了「转换 ›」搜索框的占位换成「搜索转换」 | `ClipboardPanel.xaml.cs:2141`（`UpdatePalettePlaceholder`，进出子列表时 `FilterReset` 调它） | **补** |
| 「转换 ›」里过滤后一行不剩时「没有匹配的转换」（第一级、收藏夹各自一句） | `ClipPalette.cs:111`、`:325`，`ClipboardPanel.xaml.cs:125` | **补**（第一级、收藏夹那两句归块 1：Windows 原来是一句「没有匹配的条目」） |
| 读屏：带子列表的行念「子菜单」 | `ClipPalette.cs:189`（`SelectionAnnouncement.MenuDetail`） | 已有 |
| 读屏：带子列表的行有提示「打开子列表」（`accessibilityHint`） | `ClipPalette.cs:415` | **补** |
| 右键菜单同一份：「转换」是子菜单、项一样 | `ClipboardPanel.xaml.cs` `ContextMenu`（`Fill` 把 `Submenu` 画成 `MenuFlyoutSubItem`） | 已有 |
| 子列表进去了才算、按条目连正文缓存、收起面板清缓存（250 KB 中文 65 ms） | `ClipPalette.cs:32`、`:34`（`LoadSubmenu` / `HasSubmenu`）；`ClipboardPanel.xaml.cs:2304`、`:2419`（`TransformItems` + `_transformCache`）、`:359`（收起清掉）；右键菜单建的时候算（`:2640`） | **补**（复查 C8） |
| 英文：Transform、Uppercase、Capitalize Words、Clean Up Whitespace、To Simplified Chinese、Pretty-Print JSON、Minify JSON、Search transforms、No matching transforms…… | `Core/L10n/L10nTable.Clip.cs` | 已做 / **补**（后两句） |
| 速查表：mac 这个提交只加了启动器算时区那一行 | — | 不适用（归块 3） |

### 7.2 粘贴队列（mac `b6e5cc9a`，`Clipboard/PasteQueue.swift`、`App/AppDelegate+PasteQueue.swift`、`SnippetExpand/KeywordTap.swift`、`Shell/StatusItem.swift`、`StatusMenuLayout.swift`、`HotKeyCenter.swift`、`LauncherItem.swift`、`HomePanel.swift`、`HotkeysTab.swift`、`ShortcutsSheet.swift`、`Paster.swift`）

| mac | Windows | 状态 |
|---|---|---|
| 「排成队列」：勾了不止一条、剪贴板这个功能开着才有；只剩片段时没有；在第一节；符号 `list.number` | `ClipboardPanel.xaml.cs:2298`，`Glyphs.Queue`（Segoe BulletedList） | 已做 |
| 右键一条时没有（mac 右键永远对着那一条） | Windows 右键点在勾选项上是对着全部勾选项（原有的做法），那时也有「排成队列」 | 已有的不一样（右键的对象归块 1） |
| 按复制先后排（同依次粘贴） | `ClipboardPanel.xaml.cs` `SelectedEntries`（`OrderBy(CopiedAt)`） | 已有 |
| 有用不了的条目（图片文件丢了、文件都被移走）整个不排，按种类说原因（「这张图片的文件已丢失」「文件已被移走或删除」）、出错的样子 | `ClipboardPanel.xaml.cs:2486` | **补**（复查 A5：原来一律「有文件已经不在原处」、Warning） |
| 带 {input} 的先问，填完接着排；最后一个空的动词是「粘贴」 | `ClipboardPanel.xaml.cs:2493` | 已做 |
| 每条按排队这一刻备好：片段展开、{clipboard} 是排队前的剪贴板、带不带格式看「默认粘贴为纯文本」、条与条之间不补换行；图片的 PNG 整份读进内存、DIB 也转好；之后不再读历史和图片目录 | `ClipboardPanel.xaml.cs:2506`（`PrepareImageAsync` → `WriteImagePng`）；文件条目写不进去时说「文件已被移走或删除」（`PasteQueueHost.cs:239`） | **补**（复查 B2：原来真写时才读图片文件，图删了提示说成剪贴板被占着） |
| 收起面板再交出去；面板里「仅复制」过的那条收起时不再挪 | `ClipboardPanel.xaml.cs:2532`（清 `_copiedOnHide` / `_recordOnHide`） | 已做 |
| 开始：第一条写进剪贴板（不记新历史、不带 transient）；已经排着的换掉 | `PasteQueueHost.cs:57`、`:64`、`:255`（`MarkOwnWrite`） | 已做 |
| 提示「粘贴队列 1 / 5」+ 怎么用：听得到时「每按一次 ⌘V 粘一条，粘完自动换下一条」；带「停止」 | `PasteQueueHost.cs:322`、`:333`、`:335`（Ctrl+V） | 已做 |
| 听不到时「现在听不到 ⌘V，用「粘贴下一条」换下一条」；没给辅助功能时另一句 + 「打开系统设置」 | `PasteQueueHost.cs:334` | 已做（Windows 不用授权，没有后一种，§2 第 5 条） |
| 拦截中途失效时岛上重说一遍（`onPasteLost`） | — | 不适用：Raw Input 登记了就不会中途被系统摘掉（低级钩子才会） |
| 听 ⌘V 不新建拦截，借片段展开那一处；没关键词时打的字不读不攒 | `PasteQueueHost.cs:174`（订 `ModifierTapListener.RawKey`，只在排着时订）；片段展开那边原样 | 已做 |
| 认哪一下：V 键、按着 ⌘、没按 ⌃（⇧⌘V、⌥⇧⌘V 也算）；不是连发；不是本 App 发的；收键的不是本 App；修饰键用事件自带的 | `Core/PasteQueue.cs:130`、`:156`（修饰键照 Raw Input 这一路自己记；Ctrl+V 带 Shift 算，带 Alt / Win 不算；Shift+Insert 也算）；`PasteQueueHost.cs:185`（和「粘贴下一条」绑的组合一样的不算）；前台是我们自己的不算 | 已做 / **补**（复查 B3 B4） |
| 认出来等目标 App 读完（300 ms）再写下一条；这期间再按的不算第二次 | `Core/PasteQueue.cs:30`、`:56`；`PasteQueueHost.cs:220` | 已做 |
| 换下一条：提示「粘贴队列 2 / 5」+ 这一条的摘要（第一行前 24 个字，按字素数，多了加「…」） | `PasteQueueHost.cs:322`；`Core/PasteQueue.cs:96`（`StringInfo`） | **补**（复查 B6：原来按 UTF-16 截，会切坏 emoji） |
| 粘完最后一条：剪贴板留着它、提示「粘贴队列已粘完 · N 条」、角标收 | `PasteQueueHost.cs:304`；`Tray.cs:76` | 已做 |
| 剪贴板换成了不是队列写的那一份（自己复制了别的、面板里粘了别的）→ 停、「粘贴队列已停止 · 剪贴板换成了别的内容」，不冲掉；换之前再看一遍 | `ClipboardService.cs:118` → `PasteQueueHost.cs:94`；`PasteQueueHost.cs:220`、`:310` | 已做 |
| Kitty 自己借剪贴板又放回的（划词 ⌘C 兜底、片段展开）不算被换；放回后的序号认成这一条（`adopt`）；只在真写回去了才记 | `ClipboardFormats.cs:178`、`:181`、`:271`；`Core/PasteQueue.cs`（`Adopt`） | 已做 / **补**（复查 B5：原来没还原成也记） |
| 暂停记录不影响队列 | `ClipboardService.cs:118`（在 `Wanted()` 之前问） | 已做 |
| 剪贴板这个功能关掉 → 停（不说） | `ShellRuntime.cs:1460` | 已做 |
| 不注册全局 Esc | — | 已做（没注册） |
| 岛上「停止」、右键菜单「停止粘贴队列」、启动器「停止粘贴队列」→「粘贴队列已停止」（没有第二行） | `PasteQueueHost.cs:313`；`TrayMenu.cs:436`；`LauncherActions.cs:124` | 已做 |
| 全局动作「粘贴下一条」：枚举末尾、归剪贴板、不设默认键、家族色剪贴板、符号 `list.number` | `HotKeyDefaults.cs:73`、`:117`；`Feature.cs:190`；`SettingsWindow.cs:5320` | 已做 |
| 快捷键页紧跟「剪贴板历史」；名字下面一句灰字（`rowNote`） | `SettingsWindow.cs:4069`、`:4179`（字改成 Windows 的：没有辅助功能这回事） | 已做 |
| 分节：剪贴板与启动器 = 剪贴板、粘贴下一条、片段、启动器 | `Core/ActionSections.cs:18` | 已做 |
| 速查表剪贴板那一组的全局动作多「粘贴下一条」 | `ShortcutsSheet.cs:378` | 已做 |
| 「粘贴下一条」听得到时 = 粘出这一条再换（自己发的 ⌘V 自己记一次）；上一下还在等时不发 | `PasteQueueHost.cs:120`、`:134`–`150` | 已做 |
| 听不到时只换、换到最后一条结束，「粘贴队列到最后一条了 · 摘要」 | `PasteQueueHost.cs:167`、`:307` | 已做 |
| 「粘贴下一条」时剪贴板已经被换了 → 停、不粘 | `PasteQueueHost.cs:111` 起 | 已做 |
| 没在排队时按 →「没有排着的粘贴队列 · 在剪贴板历史里多选几条，⌘K「排成队列」」 | `PasteQueueHost.cs:115`（Ctrl+K） | 已做 |
| 托盘 / 菜单栏、启动器点「粘贴下一条」 | `PasteQueueHost.cs:141`（前台是我们自己时先还给最上面那扇程序窗口） | 已做（Windows 才要，§2 第 4 条） |
| 菜单栏：排着时最上面一组「粘贴下一条」「停止粘贴队列」；剪贴板那一节照旧只单列片段，不为它开子菜单 | `Core/TrayMenuLayout.cs:99`、`:116`、`:153` | 已做 |
| 菜单栏图标右下角剪贴板蓝底白字剩几条（一位数 0.8、两位数 0.62 的字号，超过 99 写 99）；悬停「粘贴队列 2 / 5」；同时只露一个（小锁 > 状态屏 > 队列 > 暂停） | `Tray.cs:57`（`TrayState.Queue`，录制 > 状态屏 > 队列 > 暂停）、`:224`；`MenuBitmaps.cs:64`；`Core/IconRaster.cs` | **补**（复查 C2） |
| 启动器：「粘贴下一条」紧跟剪贴板历史、只在排着时列；搜「队列」「下一条」都找得到；副标题照常是 Kitty Tools | `LauncherActions.cs:98`（第一个提交写了副标题「粘贴队列 2 / 5」，这一轮去掉、同 mac） | **补** |
| 启动器：剪贴板这一节的先后 = 剪贴板历史、粘贴下一条、片段、暂停记录剪贴板、忽略下一次复制、停止粘贴队列 | `LauncherActions.cs:98`–`124`（原来片段在暂停记录后面） | **补** |
| 主界面不摆「粘贴下一条」；排着时多一格「停止粘贴队列」（同钉图那两格、不让藏），开始 / 停了跟着出现 / 收起 | `Core/HomeLayout.cs:91`；`HomeTiles.cs:56`；`HomePanel.cs:99`（`PasteQueueHost.Changed`）、`:935` 一带 | 已做 / **补**（复查 C7） |
| ⌘K 里「排成队列」带 {input} 片段的填空 | 见 7.5 | 已做 |
| 图片排队时整份读进内存（ponytail） | `ClipboardPanel.xaml.cs:2506` 一带的 ponytail 注释 | **补**（复查 B2，现在真的同 mac） |
| {cursor} 不挪光标 | 队列不 `SendLeft` | 已做（同 mac） |
| 安全输入时收不到键（mac） | 管理员窗口在前台时可能收不到（UIPI，待核） | 不适用 / 待核（R201） |
| 日志：不记剪贴板内容 | `PasteQueueHost.cs` 只记 `paste-queue.start count / listening`、`stop reason` | 已做 |
| 触控板手势能绑「粘贴下一条」 | — | 不适用（Windows 没有触控板手势插件） |
| 英文：Queue for Pasting、Paste Queue 2 / 5、Stop、Paste Next、Stop Paste Queue、Paste queue finished…… | `Core/L10n/L10nTable.Clip.cs` | 已做 |

### 7.3 暂停记录剪贴板 ▸、忽略下一次复制（mac `8dc4b540` U6，`App/AppDelegate+Entry.swift`、`+StatusMenu.swift`、`+Lifecycle.swift`、`Clipboard/ClipboardWatcher.swift`、`Shell/StatusItem.swift`、`Launcher/LauncherItem.swift`）

| mac | Windows | 状态 |
|---|---|---|
| 没暂停时「暂停记录剪贴板」是子菜单：忽略下一次复制 ｜ 15 分钟、1 小时、直到我恢复 | `TrayMenu.cs:454`–`343` | 已做 |
| 「忽略下一次复制」等着时打勾；暂停着时没有它 | `TrayMenu.cs:465`；`LauncherActions.cs:118` | 已做 |
| 暂停着时「暂停记录剪贴板」打勾、点它就是恢复 | `TrayMenu.cs:454` | 已做 |
| 「忽略下一次复制」不在菜单外面另加一行 | `Core/TrayMenuLayout.cs`（只有 `PauseClipboard` 一项） | 已做 |
| 暂停：「已暂停记录剪贴板 · 复制的内容不进历史，再点一次恢复 / …，15:30 自动恢复」+「撤销」 | `ShellRuntime.cs:1306`、`:1331`、`:1332` | 已做 |
| 恢复：「已恢复记录剪贴板」+「撤销」= 接着暂停到原来那一刻（没到点的话；没定时 = 直到恢复） | `ShellRuntime.cs:1281`、`:1298` | 已做 |
| 到点：「已恢复记录剪贴板 · 暂停的时间到了」，睡着的时间也算 | `ShellRuntime.cs:1369`（每分钟最多看一次）、`:1394`（醒来时当场看，`:1857` 从电源通知调） | **补**（复查 C6：原来醒来最多晚一分钟） |
| 从启动器暂停是「直到恢复」 | `LauncherActions.cs` → `TogglePauseClipboard` → `PauseClipboard(null)` | 已做 |
| 暂停时清掉「忽略下一次」；恢复时取消到点的计时 | `ShellRuntime.cs:1343`、`:1353` | 已做 |
| 剪贴板关掉时清掉「忽略下一次」 | `ShellRuntime.cs:1451` | 已做 |
| 点「忽略下一次复制」：「下一次复制不记录 · 复制一次之后照常记录」+「撤销」；再点一次「照常记录剪贴板」 | `ShellRuntime.cs:1404`、`:1414`、`:1418` | 已做 |
| 用掉了：「这一次复制没有记录 · 之后照常记录」 | `ShellRuntime.cs:85` | 已做 |
| 在隐私标记之前看（密码管理器的复制也算用掉）；别的程序清空剪贴板不算一次复制；也不触发复制即译 | `ClipboardService.cs:200`（在排除的应用、隐私标记之前，`CountClipboardFormats() > 0`，早于 `TextCopied`） | 已做 |
| 启动器「忽略下一次复制」：英文别名 Ignore Next Copy Skip，等着时副标题「等着下一次复制」 | `LauncherActions.cs:118` | 已做 |
| 菜单栏图标暂停角标、悬停「已暂停记录剪贴板」 | `Tray.cs`（原有的暂停图标和提示） | 已有 |
| 菜单项符号（eye.slash、timer、clock、pause.circle） | `TrayMenu.cs` `PauseClipboardItem`（Hide、Clock、Pause 字形，剪贴板蓝） | **补**（复查 C3；Segoe 近似，§6） |
| 英文：Ignore Next Copy、15 Minutes、1 Hour、Until I Resume、Paused clipboard recording、Resumes at 3:30 PM…… | `Core/L10n/L10nTable.Clip.cs`、`L10nTable.Shell.cs`（1 Hour 原有） | 已做 |

### 7.4 第七轮体检第 1 批其余几条（mac `8dc4b540`）

| mac | Windows | 状态 |
|---|---|---|
| E1 按住 ↩ 的连发不算确认 | `ClipboardPanel.xaml.cs:1197`（`WasKeyDown`） | 已有 |
| E1 确认卡开着时一打字就收起 | `ClipboardPanel.xaml.cs:1001` | 已做 |
| E2 主界面的命令 / 顺序 / 隐藏按长文字收 | `Core/Sync/SettingsSyncMap.cs:325` 一带（C 组 `Text`，64 KB）；导出导入整份 JSON 不截 | 已有 |
| E2 转文字词表、启动台隐藏的 App | — | 不适用（Windows 没有这两样） |
| E8 打开面板、选中时显示的图标不碰文件 | `ClipRowView.cs:488`；`ClipQuickLook.cs:421`、`:459`；透镜原来就在线程池（R51） | 已做 |
| E8 Quick Look 进程外取缩略图或图标 | 透镜、放大预览用 `GetThumbnailAsync`（系统的缩略图服务） | 已有 |
| E8 动手时的「在不在」留在主线程（ponytail） | `ClipboardPanel.xaml.cs` `EntryUsable` | 已有（同 mac） |
| E10 参数里有密码的脚本不出兜底网页搜索、关键词、在文件里搜 | `LauncherModel.cs:418`（认出脚本参数就只列脚本那几行） | 已有 |
| U7 太大、读不出、存不下的图片计进没记下来的 | `ClipboardFormats.cs:372`；`ClipboardService.cs:239`（太大读不出）、`:343`（解不开）、`:350`（存不下） | 已做 |
| U7 底栏「上次以来 N 条没记录：疑似密钥、超长文字、太大的图片」（原因短说法、用「、」连） | `Core/PanelFooterText.cs:28` | 已做 |
| U7 有疑似密钥时后面带「设置…」 | `ClipboardPanel.xaml.cs` `ShowSkipped`（原有） | 已有 |
| U7 英文「Skipped 1 copy: large images」，右边的提示不被挤掉 | `L10nTable.Clip.cs`；底栏的排版归块 1 | 已做 / 块 1 核 |
| U7 前面的橙色三角（只染三角，字照旧 secondary） | `BarNotice.cs:22`、`PanelFooter.ShowNotice` 的 `warning`；`ClipboardPanel.xaml.cs:260` | **补**（复查 C4；底栏别的 warning 提示归块 1） |
| H1 测试时限 | — | 不适用 |

### 7.5 片段的编辑和填空（mac `Clipboard/Dialogs.swift`：TextDialog、KeywordDialog、KeywordCheckLines、FillDialog；`ClipboardPanelModel.swift` 的 `keywordsOn`、「关键词…」）

| mac | Windows | 状态 |
|---|---|---|
| 填空一个空一个空问、同一个输入框换字和标题 | `ClipDialogs.cs:148` | 已做 |
| 标题「填写「称呼」」，没名字的「填写片段里的空」 | `ClipDialogs.cs:173` | 已做 |
| 两个以上空时右上角「2/3」（等宽数字、11、secondary） | `ClipDialogs.cs:174` | 已做（没设等宽数字：Segoe UI Variable 的数字本来等宽） |
| 占位：有名字的是名字，没名字的「要填进去的字」 | `ClipDialogs.cs:175` | 已做 |
| ↩ 下一个、最后一个 ↩ 粘贴 / 复制；⇥ 只往下一个走（最后一个上不粘）；⇧⇥ 回上一个，第一个上什么都不做；Esc 不粘 | `ClipDialogs.cs:208`（`PreviewKeyDown` 吃掉 Tab）；Enter 走 `Open` 的单行保存；Esc 走对话框的 `OnKeyDown` | 已做 |
| 回上一个时填过的字还在 | `ClipDialogs.cs:148` 起（`values`） | 已做 |
| 提示「下一个 ↩」，从第二个起「· 上一个 ⇧⇥」 | `ClipDialogs.cs:184` | 已做 |
| 按钮「取消」+ 主按钮「下一个」/「粘贴」/「复制」 | `ClipDialogs.cs:169`（`Verb`，换格时改主按钮的字） | 已做 |
| 编辑片段的标题也是「编辑内容」 | `ClipboardPanel.xaml.cs:2999` | 已做 |
| 编辑：片段的说明是占位符那一句，带格式的「保存后不再保留原来的格式」，别的不写 | `ClipboardPanel.xaml.cs:2996` | 已做 / 已有 |
| 占位符说明一字不差（weekday 后面括号写偏移和格式） | `ClipDialogs.cs:23` | 已做 |
| 正文去掉空白为空、或和原文一样时「保存」置灰、⌘↩ 不生效 | `ClipDialogs.cs:134` | 已有 |
| 「保存 ⌘↩ · 说明」那一行 | `ClipDialogs.cs` `Open`（Ctrl+Enter） | 已有 |
| 新建片段：名称（可选，用于搜索）→ 关键词 → 正文，↩ / ⇥ 往下走 | `ClipDialogs.cs:260` | 已有 |
| 新建片段只在「打关键词展开片段」开着时问关键词 | `ClipDialogs.cs:260`；`ClipboardPanel.xaml.cs:2966` | 已做 |
| ⌘K「关键词…」只在打关键词展开片段开着时有，名字不带现在的关键词，符号 keyboard | `ClipboardPanel.xaml.cs:2386`、`:2388` | 已做 |
| 关键词框占位：新建片段「关键词（可选，如 ;mail：在任何 App 里打出它就换成这段）」、关键词对话框「如 ;mail：…」 | `ClipDialogs.cs:263`、`:240` 起（「App」写「程序」） | 已做 |
| 关键词框只收英文类输入法（`romanOnly`） | `ClipDialogs.cs:307`（`InputScope` 半角字母数字：输入法在这个框里默认英文） | **补**（复查 C1；还能手动切回中文模式打，打出来的汉字照旧红字拦着，§6） |
| 关键词框最多 `SnippetKeyword.maxLength` 个字 | `ClipDialogs.cs:304` | **补**（原来 64、多出来报「太长」） |
| 关键词对话框下面「保存 ↩ · 打完最后一个字就展开；空着保存就是不要关键词」 | `ClipDialogs.cs:247` | 已做 |
| 存不了的一行红字、每条提醒一行橙字，没有就不占地方 | `ClipDialogs.cs:299` | 已做 |
| 关键词对话框 ↩ 保存（存不了时不保存）、空着保存 = 去掉 | `ClipDialogs.cs:240`（`Open` 的单行保存先看 `canSave`） | 已有 |
| 打关键词展开带 {input} 的片段：呼出剪贴板面板、选中这一条、走粘贴的填空 | `ClipboardPanel.xaml.cs` `AskInputsFor`（原有） | 已有 |
| 卡片外壳（宽 708、圆角、材质、阴影、落下的动效、压暗） | — | 归块 1（对话框外壳） |
| 英文：Fill In “Name”、Fill In the Snippet、Text to fill in、Next、Previous、Keyword (optional, like ;mail: …) | `L10nTable.Mac.cs`（mac 原有）、`L10nTable.Clip.cs` | 已做 |

### 7.6 托盘菜单（mac `Shell/StatusMenuLayout.swift`、`App/AppDelegate+StatusMenu.swift`）

| mac | Windows | 状态 |
|---|---|---|
| 有新版本时最上面「更新到 x…」+ 分隔线 | `TrayMenu.cs:325` | 已做 |
| 「更新到 x…」下面一行小字写这一版改了什么、悬停整句 | — | 不跟：Win32 菜单项没有副标题（更新摘要本身归块 7） |
| 原地换不了时「到发布页下载 x」+ 原因 | — | 不适用：Windows 用安装包 / zip 更新，没有「原地换不了」这种 |
| 下载中能取消 | `TrayMenu.cs:320`（Windows 原有的 E23，挪到最上面） | 已做 |
| 安全输入那一行 | — | 不适用（macOS 的安全输入） |
| ① 录着时「停止录屏 / 录音 00:12」「暂停 / 继续」、有钉图时两项、排着队时两项 | `Core/TrayMenuLayout.cs:116` 一带 | 已有 / 已做 |
| ② 四个常用：剪贴板历史、启动器、截图、划词翻译；关着的功能不列 | `Core/TrayMenuLayout.cs:69` | 已做 |
| 托盘里点划词翻译 / 划词翻译并替换能取到字 | `TrayMenu.cs:397` | 已做（§2 第 10 条） |
| ③ 每一族一行：多于一项的是子菜单（同快捷键页那一节、同名同序，最上面有的也在里面）；只有一项的直接一行；剪贴板与启动器只单列片段 | `Core/TrayMenuLayout.cs:153` 一带；`Unlisted` 只剩 `home`（`:74`） | 已做 |
| 「复制即译」在「翻译 ›」里打勾 | `TrayMenu.cs` `ExtraItem` | 已有 |
| 提醒：挂着的那条（灰字标题、知道了、稍后 N 分钟）、新建提醒…（快捷键）、下一个：…（…）、5 / 10 / 25 / 60、暂停 / 恢复、管理提醒… | `TrayMenu.cs` `ReminderMenu` | 已有 |
| 提醒：快捷提醒也算用过提醒（新功能标记） | `TrayMenu.cs:509` | **补** |
| 提醒：恢复那一项到明天的写「明天」 | `TrayMenu.cs:544` | 已做 |
| 提醒：暂停之后的提示到明天的说「提醒暂停到明天 8:00」 | `TrayMenu.cs:567` | **补** |
| 状态屏：选择状态…（快捷键）、每个状态一行、管理状态…；直接进入时没有「选择状态…」、键位写在第一个状态右边 | `TrayMenu.cs:582` | 已有 |
| 状态屏各行的图标是它的表情 | `TrayMenu.cs:609`（状态屏的符号） | 不跟：GDI 画字只有单色，彩色表情画不出来（§6） |
| 保持唤醒：开着时「保持唤醒 · 还剩…」；有会话时「停止保持唤醒」（快捷键）；没有时定时那一行灰字在最上面、只写 `status()`；开始（无限期）带快捷键、几档；保持唤醒设置… | `TrayMenu.cs:635`（复查 A4：原来写成「按定时保持唤醒中 · 定时 · 到 18:00」） | 已做 / **补**（「这些 App 开着时」那一行归块 7） |
| ④ 暂停记录剪贴板 ▸、在「X」中停用 / 恢复快捷键 | `TrayMenu.cs:454`、`:655` | 已做 / 已有 |
| 停用快捷键：前台是本 App、访达（桌面）、不是普通 App 时没有 | `TrayMenu.cs:655`（资源管理器、我们自己、关掉了的不出） | 已有 |
| ⑤ 设置…、关于 Kitty Tools、检查更新…、退出 Kitty Tools；速查表只在启动器里 | `TrayMenu.cs:475`（「检查更新…」带省略号了） | 已做 |
| 「设置…」右边 ⌘,、「退出」右边 ⌘Q，菜单开着时按得动 | `TrayMenu.cs:442` 一带（「Ctrl+,」「Ctrl+Q」）、`:217`（`MenuFilter`，WH_MSGFILTER） | **补**（复查 C5） |
| 每一项前面家族色的符号；子菜单父项用那一节第一项的符号和颜色 | `TrayMenu.cs:181`（`AttachSymbol`，MIIM_BITMAP）、`:286`（`Sym`）；`MenuBitmaps.cs:31`；`Core/IconRaster.cs:16` | **补**（复查 C3；打勾的项不挂，§6） |
| 「新」是系统的菜单徽标；子菜单的父项跟着挂；只在设置里有入口的挂在「设置…」上 | `TrayMenu.cs` `Append`（写在名字后面）、`IsNew` | 已有（徽标画不了，§6） |
| 分组之间分隔线，停用快捷键那一项画不出来时不留连着的两条、最后不留 | `TrayMenu.cs` `AddSeparator` / `Build` 末尾 | 已有 |
| 在状态屏里菜单只有「退出「X」」 | 在状态屏里点托盘图标直接退出，不弹菜单 | 已有的不一样（MAC-DIFF 原有） |
| 每次打开时重建 | `TrayMenu.Show` 每次 `Build` | 已有 |
