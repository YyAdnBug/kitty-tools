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
| 2 | **0.11.0 第 8 条：粘贴队列**（`b6e5cc9a` N9）：多选、⌘K「排成队列」，之后每按一次 ⌘V 粘一条、自动换下一条；刘海岛「粘贴队列 2 / 5」带「停止」、菜单栏角标剩几条；没辅助功能时用全局动作「粘贴下一条」 | 没有 | **换成 Windows 的做法**：认 Ctrl+V 用已有的键盘 Raw Input（`ModifierTapListener.RawKey`，只听不拦、程序自己发的键滤掉），不新建钩子；顶部提示「粘贴队列 2 / 5」带「停止」；托盘悬停提示加一行「粘贴队列 2 / 5」（**没有数字角标**，§6）；全局动作「粘贴下一条」（不设默认键）、托盘和启动器里排着时才列「粘贴下一条」「停止粘贴队列」、主界面排着时多一格「停止粘贴队列」 | 中 | R201 |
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
| 每一项前面家族色的符号、右边快捷键（`⌘,` `⌘Q` 也写着）、「新」是系统的徽标 | 纯文字、右边快捷键（设置、退出没有）、「新」写在名字后面 | **做不到 / 没做**，§6 |

**第 11 条，片段的编辑和填空逐项**：

| mac | Windows 原来 | 这一版 |
|---|---|---|
| 填空（FillDialog）：**一个空一个空问**，标题「填写「称呼」」（没名字的「填写片段里的空」）、右上角「2/3」，↩ / ⇥ 下一个、最后一个 ↩ 粘贴、⇧⇥ 上一个；提示「下一个 ↩ · 上一个 ⇧⇥」；主按钮「下一个」/「粘贴」 | 几个框一起摆，标题「填一下再粘贴」 | **照 mac**（同一个输入框换字和标题，Tab / Shift+Tab 不让焦点跑出对话框） |
| 编辑片段的标题也是「编辑内容」；占位符说明一字不差（`Snippet.placeholderHelp`） | 「编辑片段」；说明换了个先后 | 照 mac |
| 新建片段只在「打关键词展开片段」开着时问关键词；⌘K「关键词…」也只在那时有、名字不带现在的关键词 | 一直问、一直有，名字是「关键词（;addr）…」 | 照 mac |
| 关键词框的占位：新建片段「关键词（可选，如 ;mail：在任何 App 里打出它就换成这段）」、关键词对话框「如 ;mail：…」；关键词对话框下面「保存 ↩ · 打完最后一个字就展开；空着保存就是不要关键词」；存不了的一行红字、每条提醒一行橙字 | 一种占位；没有那行提示；红字和橙字挤在一行 | 照 mac（「App」写「程序」） |

## 2. 替用户定的

1. **转换的子列表开 Ctrl+K、右键时就算好**（mac 进子列表才算）：Windows 的 `PaletteItem` 子列表是现成的表，要「进去才算」得给菜单和右键菜单都加一个现取的口子；
   64 KB 上限里每一项都是一遍扫、繁简是系统查表，几毫秒。写成 `ponytail:`（`TextTransform.MaxBytes`），真要放开上限再改成进去才算。
2. **繁简用系统的 `LCMapStringEx`**：一个字一个字地换（mac 的 ICU 也是字表），一对多的字取系统默认那个，「软件 → 軟體」这种词级说法不换。不带词库、不加包。
3. **粘贴队列认的键**：Ctrl+V（带 Shift 的「粘贴为纯文本」也算，带 Alt 的不算——Ctrl+Alt 是 AltGr；带 Win 的不算）**和 Shift+Insert**（Windows 的另一种粘贴，终端里常用；mac 没有对应的键）。
   修饰键在按下 V 的那一刻读（`GetAsyncKeyState`），按住不放的连发不算。在我们自己的窗口里（面板、启动器的搜索框、便签）按的不算（同 mac）。
4. **「粘贴下一条」从托盘、启动器点**：前台是我们自己时先把前台还给最上面那扇程序窗口、等 180 ms 再发 Ctrl+V（mac 点菜单栏时前台本来就是原来的 App）。
5. **听不到 Ctrl+V 的情况**：Windows 不用授权，Raw Input 一般都在；只在登记失败（`ModifierTapListener.IsListening` 是 false）时按 mac「没给辅助功能」那一路走（只换、到最后一条就结束），
   提示说「现在听不到 Ctrl+V，用「粘贴下一条」换下一条」，不带 mac 的「打开系统设置」。前台是管理员窗口时 Raw Input 可能收不到键（UIPI，没核过）：写成 ponytail。
6. **Kitty 自己借剪贴板又放回**（划词取字的 Ctrl+C 兜底、片段展开）：`ClipboardFormats.CaptureSnapshot` / `RestoreSnapshot` 记下借之前和放回之后的序号（`Restored`），借着的时候（`Borrowing`，
   3 秒没放回就不算了）剪贴板变了不停队列；放回的那个序号认成还是队列这一条（mac `Paster.restored` / `adopt`）。
7. **暂停一段的计时**：mac 用连续时钟（睡着也算）；Windows 的 `Task.Delay` 睡眠时不走，改成按墙上时间、每分钟最多看一次——合上盖子一小时，醒来一分钟之内恢复。
8. **转换的结果记进历史**：同 mac（`Paster.recordText`），暂停记录、剪贴板关着（只剩片段）时不记，疑似密钥不记（`RecordOwnText` 自己滤）。没有可粘的窗口时只复制（同粘贴）。
9. **主界面「停止粘贴队列」那一格**：同钉图那两格，排着时接在剪贴板那一节末尾、不让藏；面板开着时队列停了这一格不跟着收（主界面一般点一下就收起，ponytail）。
10. **托盘里的划词翻译**：取的是「最上面那扇程序窗口」的选中，不一定是点托盘前在前台的那扇（同托盘「记下选中的字」已有的做法）。
11. **填空排队时最后一个空的动词是「粘贴」**（mac 排队时 `copies` 是 false）。
12. **E8 里按名字猜文件夹**：没有扩展名的当文件夹（同 mac `typeIcon`）；猜错了只是行首图标不对，透镜和放大预览查到了会换成真的缩略图。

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

**R205 片段的编辑和填空对 mac**（`Clipboard/ClipDialogs.cs`：`ShowInputs` 重写、`ShowKeyword` 多一行提示、`ShowNewSnippet` 多一个 `asksKeyword`、`KeywordField` 分两行、`Open` 多一个 `header`、`PlaceholderHelp` 换成 mac 那句；
`ClipboardPanel.xaml.cs`：`KeywordsOn`、编辑内容的标题、「关键词…」那一项）
- 先核对：填空框上 `PreviewKeyDown` 吃掉 Tab / Shift+Tab 以后焦点确实不跳出对话框；换一格时 `box.Text` 换掉、插入点在末尾。
- 要你们做：手测 2932–2939。

**R206 英文**（`KittyTools.Core/L10n/L10nTable.Clip.cs`、`L10nTable.cs` 的 `Parts()`、`L10nTests` 的 `NotTranslated` 给 `LauncherActions.cs` 加了「粘贴队列」「下一条」两个只进搜索的词）
- 要你们做：`L10nTests` 全过（尤其 `WindowsTablesDoNotRepeat`：并的时候别的块要是也写了同一个键，留一边）；`KITTY_LANGUAGE=en` 看托盘菜单、Ctrl+K、填空、提示。

**R207 留给 Windows 那边判断的**：托盘菜单项前面画家族色的符号（Win32 菜单的 `hbmpItem` 位图，要按 DPI、深浅色把 Segoe 字形画成 32 位位图）——能做，这一版没做（在 Mac 上不编译写 GDI 画字风险大）；
做的话 `TrayMenu.Append` 给每一项挂位图，`Item` 多一个字形和家族色。

## 4. 手测（`HANDTEST.md`「PLAN-v40：剪贴板的转换、粘贴队列、暂停记录 ▸，托盘和片段对 mac（2870–2939）」）

2870. **转换的子列表**：复制一句英文（如「Hello kitty Tools」），Alt+C → Ctrl+K → 第一节有「转换 ›」；→ 进去：大写、小写、首字母大写、URL 编码、Base64 编码（没有繁简、JSON、解码这些用不上的）；
      选「首字母大写」→ 面板收起，前台程序里粘出「Hello Kitty Tools」；再 Alt+C → 最前面多了一条「Hello Kitty Tools」，原来那条还在、没被挪到最前。
2871. **JSON**：复制 `{"b":1,"a":[1.10,0.1,1e3],"b":2}` →「转换 ›」里有「JSON 排版」、没有「JSON 压成一行」；选排版 → 粘出两格缩进的多行 JSON：b 在 a 前面、两个 b 都在、数字还是 1.10、0.1、1e3；
      对这条新的再开「转换 ›」→ 有「JSON 压成一行」、没有「JSON 排版」，压出来和原来那条一字不差。
2872. **繁简**：复制「這是繁體中文」→ 有「繁体转简体」、没有「简体转繁体」，选了粘出「这是繁体中文」；复制「这是简体中文」→ 反过来。
2873. **Base64**：复制 `S2l0dHkg5bel5YW3` → 有「Base64 解码」，粘出「Kitty 工具」；复制 acme、academy、12345 → 没有「Base64 解码」（只有编码）；JWT 中间那段
      （`eyJzdWIiOiIxMjM0NTY3ODkwIiwibmFtZSI6IkpvaG4gRG9lIiwiaWF0IjoxNTE2MjM5MDIyfQ`）→ 有「Base64 解码」。
2874. **URL**：复制 `a b&c=中` → 「URL 编码」粘出 `a%20b%26c%3D%E4%B8%AD`；对它再「URL 解码」还原；复制 `100%` → 没有「URL 解码」。
2875. **哪些条目有**：「转换 ›」里打字过滤只过滤这一级，← / Esc 回第一级；右键一条文字 → 同样有「转换」子菜单。多选、图片、文件、带 `{cursor}` 的片段、超过 64 KB 的一大段 → 没有「转换」；不带占位符的片段有。
2876. **大段不卡**：复制一段 60 KB 左右的中文，Ctrl+K、右键都马上出来。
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
2885. **关掉剪贴板**：排着时 设置 › 通用 › 功能 关掉剪贴板 → 队列停（顶部不说），托盘悬停提示那一行没了。
2886. **托盘**：排着时右键托盘 → 最上面一组「粘贴下一条」「停止粘贴队列」，下面剪贴板那一族照旧只单列「片段」（没多出「剪贴板与启动器 ›」）；不排时这两项都没有。
      启动器搜「粘贴下一条」「队列」只在排着时找得到；主界面里没有「粘贴下一条」那一格。
2887. **暂停记录时排队**：托盘暂停记录剪贴板，再排一个队列 → 照样一条条粘，粘的东西都不进历史；托盘图标照旧是暂停的样子，悬停提示两行都在。
2888. **快捷键页**：设置 › 快捷键 剪贴板那一节「剪贴板历史」下面一行「粘贴下一条」，说明「剪贴板 Ctrl+K「排成队列」后按它粘下一条；平时直接按 Ctrl+V 就会自动换下一条」；没有默认键。
2889. **粘贴下一条（快捷键）**：给它设 Ctrl+Alt+Shift+V。排一个三条的队列，在记事本里按它 → 粘出第一条、顶部换成 2 / 3；再按 → 第二条。没排队时按 → 顶部「没有排着的粘贴队列 · 在剪贴板历史里多选几条，Ctrl+K「排成队列」」。
2890. **粘贴下一条（托盘、启动器）**：排着时右键托盘点「粘贴下一条」→ 粘进最上面那扇程序窗口、往后挪一条；启动器里 Enter「粘贴下一条」→ 粘回原来的窗口。
2891. **{input} 片段一起排**：带 `{input:称呼}` 的片段和两条文字一起勾 →「排成队列」先在面板里问称呼（最后一个空的按钮是「粘贴」），填完才排，Ctrl+V 粘出的是填好的字。
2892. **图片、文件**：含一张图片、一个文件的多选也能排，图片粘进画图 / Word 是图，文件粘进资源管理器是文件。图片文件被删了的条目一起勾 →「没能排成队列 · 有文件已经不在原处」。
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
2913. **睡着也算**：「1 小时」后让电脑睡眠一个多小时 → 醒来一分钟之内恢复、顶部说一声。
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
2925. **U7 说法**：开着「不记录疑似密钥」复制一个 `sk-…` 的密钥 → 下次 Alt+C 底栏「上次以来 1 条没记录：疑似密钥 · 设置…」。
2926. **托盘四个常用**：右键托盘 → 第二组是剪贴板历史、启动器、截图、**划词翻译**；在记事本里选中一段字，点托盘里的「划词翻译」→ 翻的是记事本里选中的那段。
2927. **托盘「翻译 ›」**：里面是划词翻译、输入翻译、划词翻译并替换、截图翻译、复制即译（打勾）；在记事本里选中一个词，点「划词翻译并替换」→ 记事本里那个词换成译文。
2928. **托盘更新**：有新版本时右键托盘 → 最上面一行「更新到 x…」，最后一组是「检查更新…」；下载中最上面一行是「正在下载 37% · 取消」，点了就取消。
2929. **托盘保持唤醒**：添加保持唤醒插件、开 30 分钟 → 托盘「保持唤醒 · 还剩 30 分钟」这样；设了定时、在时段里 → 子菜单最上面一行灰字「按定时保持唤醒中 · …」点不了。
2930. **托盘提醒**：「暂停到明天 8:00」之后再右键 →「恢复提醒（暂停到明天 8:00）」；「暂停全部提醒 1 小时」之后 →「恢复提醒（暂停到 16:30）」。
2931. **托盘英文**：英文界面右键托盘，各项英文、没有截断（「Resume Reminders (Paused Until Tomorrow 8:00 AM)」）。
2932. **填空一个一个问**：建一条片段 `您好 {input:称呼}，{input:事由}`，在记事本里粘它 → 面板里一张卡「填写「称呼」」右上角「1/2」，下面「下一个 Enter」；填完 Enter →「填写「事由」 2/2」，
      下面「粘贴 Enter · 上一个 Shift+Tab」，按钮是「粘贴」；Shift+Tab 回到称呼、填的字还在；Enter、Enter 粘出填好的整句。
2933. **Tab 不跑**：在第一个空上 Shift+Tab、最后一个空上 Tab → 什么都不做，焦点还在框里；Esc → 不粘。
2934. **没名字的空**：`{input}` → 标题「填写片段里的空」，占位「要填进去的字」。复制（Ctrl+Enter）走同一张卡，最后一个空的按钮是「复制」。
2935. **打关键词展开的填空**：给上面那条设关键词，在记事本里打出来 → 面板弹出、同样一个一个问，粘回记事本。
2936. **编辑片段**：Ctrl+E 编辑一条片段 → 标题「编辑内容」，下面「保存 Ctrl+Enter · 占位符：{date} 日期、…」（同 mac 那一句）。
2937. **关键词跟开关走**：设置 › 片段 关掉「打关键词展开片段」→ Ctrl+N 新建片段只有名称和正文两格；Ctrl+K 里没有「关键词…」。打开以后 → 新建片段多一格「关键词（可选，如 ;mail：在任何程序里打出它就换成这段）」，Ctrl+K 有「关键词…」（名字不带现在的关键词）。
2938. **关键词对话框**：Ctrl+K「关键词…」→ 占位「如 ;mail：在任何程序里打出它就换成这段」，下面「保存 Enter · 打完最后一个字就展开；空着保存就是不要关键词」；打一个和别的片段一样的 → 一行红字、保存置灰；
      打一个全是字母的 → 一行橙字、照样能存；两样都有时红字一行、橙字一行。
2939. **英文界面**：填空「Fill In “Name”」「Next」「Previous」，关键词「Like ;mail: type it in any app to replace it with this」，没有截断。

## 5. 更新日志建议（0.6.0，type 只用 feat / fix / perf / ui）

```json
{ "type": "feat", "scope": "剪贴板", "text": "Ctrl+K「转换 ›」：大写、小写、首字母大写、去空白、合成一行、繁简互转、URL / Base64 编解码、JSON 排版或压成一行，只列用得上的，结果粘回去并记进历史",
  "textEn": "Clipboard Ctrl+K › Transform: uppercase, lowercase, capitalize words, clean up whitespace, join lines, convert between Traditional and Simplified Chinese, encode or decode URL and Base64, and pretty-print or minify JSON; only the ones that apply are listed, and the result is pasted and saved to history" },
{ "type": "feat", "scope": "剪贴板", "text": "粘贴队列：在剪贴板历史里勾几条，Ctrl+K「排成队列」，之后在别的程序里每按一次 Ctrl+V 粘一条、自动换下一条；顶部和托盘图标的悬停提示里看得到排到第几条，随时能停。另有全局动作「粘贴下一条」",
  "textEn": "Paste Queue: select several items in Clipboard History and choose Ctrl+K › Queue for Pasting, then each Ctrl+V in another program pastes the next one. The top notice and the tray icon’s tooltip show where you are, and you can stop at any time. There’s also a new Paste Next action" },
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

**加上**（做不到、或者 Windows 多出来的，写明原因）：
- **托盘菜单的样子**（PLAN-v40 R204）：项、顺序、分组、子菜单、打勾、文字照 mac；做不到的三处——①菜单项前面没有家族色的符号（系统的 Win32 菜单只认位图，要自己按 DPI、深浅色把字形画成位图，这一版没做，R207）；
  ②「设置…」「退出」右边不写 Ctrl+, / Ctrl+Q（mac 的 ⌘, ⌘Q 是菜单开着时按得动的键；Win32 菜单里 `\t` 后面只是字，写了按不灵）；③「新」写在名字后面（系统菜单画不了 mac 那种徽标，原有的「新功能标记」那条）。
- **粘贴队列**（PLAN-v40 R201）：托盘图标没有剩几条的数字角标（托盘图标是现成的 .ico，画不了会变的数字），排到第几条写在托盘的悬停提示里；Shift+Insert 也算一次粘贴（Windows 的另一种粘贴键）；
  「粘贴下一条」从托盘、启动器点时先把前台还给最上面那扇程序窗口（mac 点菜单栏时前台没变）；前台是管理员窗口时可能听不到 Ctrl+V（UIPI，待核），用「粘贴下一条」换。
- **剪贴板「转换」的繁简**（PLAN-v40 R200）：用系统的字对字转换（`LCMapStringEx`），和 mac 的 ICU 一样不做词级的说法；一对多的字取系统默认那个，可能和 mac 换出来的不一样。
- **暂停记录一段时间**（PLAN-v40 R202）：电脑睡着的时间也算，但醒来以后最多晚一分钟恢复（Windows 的计时器睡眠时不走，按墙上时间每分钟看一次；mac 醒来当场恢复）。
