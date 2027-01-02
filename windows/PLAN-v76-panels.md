# Kitty Tools Windows 版：第七十六版方案「panels」块（面板底栏和共用部件、剪贴板、翻译、启动器、主界面）

2027-01-02。照 `PLAN-v76.md` §3 的约定写。分支 `claude/win-v76-panels`（从 `claude/win-v76` 的 `ec7478f8` 切），没推送、没并别的分支。

**状态：在 Mac 上写的，一行没编译、没跑单测、没上机（这台 Mac 没有 .NET）。** 做过的：自己逐行回读一遍，`tools/l10n-mac.py --leaks` 没有输出，静态检查脚本没有新增，`git diff --check` 干净。

- 对照的 mac：`e1117d8a` → `18e6ef90`（下面的行号是 `18e6ef90` 里的，路径相对 `macos/KittyTools/`；Windows 的行号是这一块写完后的，相对 `windows/KittyTools/`）。
- 设置同步表：**Shared +0、C 组 +0**，没加设置键，没有迁移。`NativeMethods.txt` 没动。
- 新文件：Core `ListStep.cs`、`StepTimer.cs`，App `Shell/Ui/BarButton.cs`；单测 `ListStepTests.cs`、`StepTimerTests.cs`，`PlanV48Tests`、`ReminderTests` 各加两条断言。
- 交接 R510–R519，手测 5575–5606。

## 1. 逐条对照

### 1.1 面板底栏的钮（R510）

规格（mac `Shell/Style.swift:870` `BarButtonStyle`）：平时只有字和图标；**悬停**垫 `hoverFill`、**按下**换成 `selectedFill`（按下当场出来、不淡入，松开沿 `Curve.hover` 淡掉）；底高 `min(height, 24)`、圆角 control；能点的是左右各多 `reach`（默认 6）、高 `height`（默认 36）的一整块，多出来的宽用负边距收回去、字的位置不变；灰着时内容淡到 0.5（`dims: false` 不淡）、不出底。

| mac 用在哪 | 参数 | Windows 原来 | 怎么做 |
|---|---|---|---|
| `Clipboard/ClipboardPanelView.swift:411`、`ClipShelfView.swift:215` 剪贴板底栏（列表、卡片） | 默认 | `PanelFooter` 的钮：系统灰底一闪，能点的只有字那么高 | **照做**：`Shell/Ui/PanelFooter.cs:374`（动词 + 键帽）、`:394`（齿轮、图钉）；就地提示里的「撤销」`Shell/Ui/BarNotice.cs:109`；「更新到 x」`Clipboard/ClipboardPanel.xaml.cs:938` |
| `Launcher/LauncherPanelView.swift:485` 启动器底栏 | 默认 | 同上 | **照做**：走 `PanelFooter`；「更新到 x」`Launcher/LauncherPanel.xaml.cs:1446` |
| `Shell/HomePanel.swift:743` 主界面底栏；`:705`「管理…」 | 默认；高 26、reach 4 | 自己写的钮 | **照做**：`Shell/HomePanel.cs:901` `:805` `:762` |
| `Shell/HomeDetail.swift:387` 推进去那一页的底栏；`:285`「‹」 | 默认；高 36、reach 2 | 同上 | **照做**：`Shell/HomePanel.Detail.cs:886` `:569` |
| `Translate/TranslatePanelView.swift:183` 图钉；`:447` 原文那一排图标 | 高 24、reach 0；高 24、不淡 | 无底的图标钮 | **照做**：`Translate/TranslateWindow.cs` `BarIcon`（:2459）、`TextActionButton`；顶栏的「⋯」mac 是菜单、没换，也不换 |
| `Translate/ProviderCardView.swift:565` 卡片右上角那一组 | 高 24、reach 2；0.45 淡在图标上 | 整组 0.45 | **照做**：`Translate/TranslateCardView.cs:799`；音标旁的小喇叭 mac 是 `.borderless`、没换，单独写成原来的样子 |
| `StatusScreen/StatusPicker.swift:236`、`Notes/NoteCaptureView.swift:195` | 默认 | 都走 `PanelFooter` | **跟着有了**，那两个文件没动（§3.9） |
| `Clipboard/ClipboardPanelView.swift:324` 「去授权」条 | 高 = 条高 | Windows 没有辅助功能授权 | 不适用 |

- 悬停提示（mac 补了 `.help`）：朗读原文、复制原文、记成便签 Windows **已有**；「清空」改成「清空（Ctrl+Z 找回原文）」。`allowsToolTipsWhenApplicationIsInactive`（`OverlayPanel.swift:156`）：Windows 呼出面板就是激活的窗口，提示照常出，**不适用**。
- 间距：按钮自己大了一圈、多出来的用负外边距收着，所以底栏各组从「按钮内边距 4 + 间距 4」改成**直接排 12**，和 mac 同一个写法（`PanelFooter.BarSpacing`）；状态字后面那一格、多选动词、按住 Ctrl 的提示、主界面两条底栏的右边距（12 → 16）跟着改，**字的位置不变**。Ctrl+K 菜单、收藏夹菜单的锚点改成量 `BarButton.Label(...)`（里面那排字），不量变大了的按钮。

### 1.2 面板自己的快捷键做不了时响一声（R512）

规格：键是这块面板的、对现在选中的做不了 → 响一声、算处理过；**按住连发只响头一下**（`SystemSound.Beep(KeyRoutedEventArgs)`）。

| mac | 情况 | Windows 原来 | 怎么做 |
|---|---|---|---|
| `ClipboardPanelModel.swift:700–703` 列表空着按 ⌘↩、⌘C、⌘⌫ | 不出声 | 不出声 | **照做** `ClipboardPanel.xaml.cs:1956` `:2047` `:2095` |
| `:672–677` ⌘K 列表空着 | 开出空菜单 / 不出声 | 同 | **照做** `:2032` |
| `:711–713` ⌘D 没有条目 | | 只有片段模式响 | **照做** `:2104` |
| `:716–718` ⌘E 不是单条文字 | 吞掉不出声 | 同 | **照做** `:2022` |
| `:743–745` ⌘数字超出 | 不出声 | 同 | **照做** `:2163` |
| `:662–664` ⌥⌘C 不全是文件 | 漏给输入框 | Ctrl+Shift+C 本来就响 | 已有 |
| `LauncherModel+Keyboard.swift:238–241` ⌘↩ 没选中 | | 不出声 | **照做** `LauncherPanel.xaml.cs:1822` |
| `:202–213` ⇧⌘C、⌥⌘C 这一行没有 | 漏给输入框 | 同 | **照做** `:1965`（右 Alt 另说，§2） |
| `:251` ⌘C 没得拷；`:258` ⌘D 不能收藏；`:263` ⌘T 不是文件；`:266` ⌘E 不是脚本 | | 同 | **照做** `:1941`–`:2003`、`:1883`、`:1918` |
| `:272–279` ⌘数字超出 | | 同 | **照做** `:2030` |
| `HistoryView.swift:311–313` 历史里 ⌘K 没选中 | | 不出声 | **照做** `TranslateHistoryView.cs:288` |
| `TranslateCoordinator.swift:934–942` 历史盖着卡片时 ⌘1–9、⌘R、⌘D | 会动看不见的卡 | **Windows 也有**：`OnRootPreviewKeyDown` 不看历史开没开 | **照做** `TranslateWindow.cs:1003` |

原来就响的几处（启动器、历史、翻译浮窗、动作菜单没搜到）一并换成连发不响的那个写法。

### 1.3 按住 ↑ ↓ 到头就停、单按绕回去（R511）

规格（`Style.swift:55` `listStep`）：单按 `(next + count) % count`；连发夹在 0…count−1，**停在头上时什么都不动**（多选不清、上膛不撤）。

| 列表 | 怎么做 |
|---|---|
| 剪贴板（`ClipboardPanelModel.swift:763–767`） | **照做** `ClipboardPanel.xaml.cs:2341`；卡片样式、Shift 扩选本来就不绕，走同一个函数 |
| 启动器（`LauncherModel+Keyboard.swift:396–409`） | **照做** `LauncherPanel.xaml.cs:1181`；清多选挪到「真的动了」之后 |
| 翻译历史（`HistoryView.swift:114–130`） | **照做** `TranslateHistoryView.cs:922` |
| Ctrl+K 菜单、管理收藏夹（`ClipGroupList.cs:87`）、窗口切换器、便签那叠、主界面推进去那一页 | mac 这几处没改、仍一直绕，**不改** |

### 1.4 Ctrl+K 菜单的选中不被静止的鼠标抢走

mac `Shell/ActionMenu.swift:103–136` `:161`（`restingMouse`）。**已有**：`Clipboard/ClipPalette.cs:573` `PointAt` 只认「指针坐标和上次不一样」，行从停着的鼠标底下滚过去不算；启动器、翻译历史用的是同一个 `ClipPalette`。没改。

### 1.5 剪贴板

| mac | 是什么 | Windows 原来 | 怎么做 | R |
|---|---|---|---|---|
| `Dialogs.swift:27–38` `:143–162`，`ClipboardPanelModel.swift:220–225`，`App/AppDelegate.swift:1097` `:1129` | 备注、编辑内容、新建片段、关键词、填空里的字和刚打开时不一样 = 有没存的字：点面板外不收、点压暗层响一声不关；Esc、取消照旧放弃 | 点外面面板收起，字丢了（`OverlayWindow.OnActivated` 只看固定） | **照做**：`ClipDialogHost.HasDraft`（`ClipDialogs.cs:49`）、`OverlayWindow.Stays`（`Shell/OverlayWindow.cs:138`）；留着时照固定那样跟着记最近的前台程序，写完还粘得进去。新建 / 管理收藏夹、清空确认不算（mac 同） | R515 |
| `ClipboardStore.swift:368–405`，`ClipboardPanelModel.swift:1435–1438` `:1459–1501` | 取消收藏、移出片段都能撤（收藏夹、置顶、备注都在）；当场从列表里没了的出「已取消收藏 / 已移出片段 · 撤销」，超期的照旧「超过 N 天…」；撤回来选中它、筛掉了看不见就说一声 | 只有超过保留天数的进撤销栈 | **照做**：`ClipboardStore.ChangeRetention`、`ClipboardPanel.ChangeRetained`（:2884）、`UndoDelete` 合成一条路；期间收藏夹被删掉的留在默认收藏（mac 同） | R514 |
| `ClipboardPanelModel.swift:870–878` | Shift 点选：还没多选时从现在停着的那条起 | 从上一次点的那条起；那条被筛掉就没反应——**Windows 也有** | **照做** `ClipboardPanel.xaml.cs:743` | R513 |
| `ClipboardWatcher.swift:246–259` `:388` | 一轮读超过 50 ms 记一行：总共多久、最慢的一步、几种类型、来源 | 不记 | **照做**：`clipboard.slow-read ms= step= step-ms= kinds= from=`（`ClipboardService.cs`，Core `StepTimer`）。步名 source / open / files / text / format / image / record / translate；来源只记 exe 名，不记内容。图片解码、存盘在后台，不算在里面 | R519 |
| `ClipBar.swift:4` | 只改注释 | — | 不用 | — |

### 1.6 翻译

| mac | 是什么 | Windows 原来 | 怎么做 | R |
|---|---|---|---|---|
| `SourceTextView.swift:33` `:100–107` `:131–150` | 「清空」进撤销栈，⌘Z 找回原文；外面换了正文清掉撤销栈（不清会越界抛异常） | WinUI 的 `TextBox.Text =` 不进它自己的撤销栈，清空找不回来；**没有**越界那个毛病（它自己管） | **换成 Windows 的做法**：`TranslateWindow` 记着清掉的那一份，框空着、输入框自己没得撤时 Ctrl+Z 放回（`RestoreClearedSource`）；换了别的原文就作废 | R516 |
| `HistoryView.swift:583–595` | 搜索没结果时加「清除搜索和筛选」 | 只有一句「没有匹配的记录」 | **照做** `TranslateHistoryView.cs:1033` | R516 |
| `Speaker.swift:159–178` | 挑好的声线按语言记着（列全部声音要跨进程问），系统里装了、删了就清 | 每次朗读都 `SpeechSynthesizer.AllVoices`；「有没有这种语音」记着但装了新的要重开 | **换成 Windows 的做法**：整张声音表记着；Windows 没有「语音变了」的通知，翻译浮窗每次呼出时后台重列一遍（`Speech.RefreshVoices`），顺带去掉了「要重开才认」 | R517 |
| `TranslatePanelView.swift:381–399` `:431` | 提示、字色 | 见 1.1 | 见 1.1 | R510 |

### 1.7 启动器

| mac | 是什么 | Windows 原来 | 怎么做 | R |
|---|---|---|---|---|
| `SystemCommands.swift:319–351`，`SystemControl.swift:36–41` `:90–97` `:168–180`，`LauncherModel+Search.swift:624–646` | `eject`、`ejectall` 列可推出的盘挪出主线程，先写「正在读取…」 | **没有 eject**（`PLAN-v9-launcher.md` D4 定的不做，`MAC-DIFF.md:371`） | 不适用。同类的毛病另查了一遍：路径模式读目录、盘符表、路径图标、`PathFacts`、拖出去、Windows 搜索状态都已经不在界面线程，「正在读取…」已有（`LauncherModel.cs:1238`） | — |
| — | — | 唯一一处：Ctrl+T 在界面线程 `Directory.Exists`，断了的网络盘会卡住输入框 | **改掉**：用列出来时就知道的 `item.IsFolder` 和 `PathFacts`（`LauncherModel.cs:1375`） | R518 |
| `LauncherModel+Search.swift:335–338` `:1090–1111`，`LauncherModel.swift:291` | 「提醒我：…」到点时提醒还暂停着：副标题加「· 提醒暂停着，恢复后才响」 | 没说 | **照做**：`ReminderLauncher.Items` 多一个 `pausedUntilUtc`（Core `ReminderPhrase.cs`） | R518 |
| `LauncherItem.swift:154` | 「只列这块屏幕上的窗口」不进启动器 | 动作还没有 | 归 island（§3.9） | — |

### 1.8 主界面、托盘菜单、别的共用件

| mac | 是什么 | 去向 |
|---|---|---|
| `HomePanel.swift:110` 默认不摆「只列这块屏幕上的窗口」 | 动作由 island 加，名单也在 `HomeLayout.Unlisted` 里跟着加（§3.9） |
| `AppDelegate+StatusMenu.swift:119–131` `:151–169` | 只是把「提醒暂停到…」「恢复提醒」抽出来给岛上的按钮共用；Windows 的托盘菜单（`Shell/TrayMenu.cs:607–640`）文字、动作已经一样，要共用由 calm 抽。**没改** |
| `CopyButton.swift`（新） | 设置页「其他 App 发来的提示」、日志窗口用，归 settings |
| `OverlayPanel.swift:379–446` `present(concealed:)` / `unveil()` | 给窗口切换器用，归 island；Windows 的面板本来就是先隐身拿键盘、画好再露面（`WindowReveal.WhenDrawn`） |
| mac-whisker 的 `rule.md` `launcher.md` `clipboard.md` `translate.md`、mac-clipboard / mac-translate 的 `rule.md` | 只是把上面这些写进规则，没有另外的东西 |

**没改的**：启动器「移到回收站」仍在界面线程（系统可能要弹自己的错误框；mac 这次也没动这一处）。

## 2. 替用户定的

1. 启动器 Ctrl+K 没有选中项时也响一声（mac 启动器那处仍不出声）：同一条规矩，剪贴板、历史都响。
2. 连发一律不响：mac 的 `NSSound.beep` 按住时会连响，Windows 的提示音更长，按住会叠成一片。
3. 启动器里右 Alt（AltGr）+ C / E 交还输入框：有的键盘布局上是打「€」这类字，左 Alt 才算快捷键。
4. Ctrl+Y 按住不来回开关放大预览。
5. 「清空」只记最近一次；清空后自己又打了字的，先由输入框一步步撤掉自己的，撤空了才轮到它。
6. 剪贴板和启动器在 Windows 上是同一扇窗：写着没存的字时按启动器快捷键，启动器照常换上来；再按剪贴板快捷键换回去，字还在，中间把启动器收了也在（合并时改的：`OnHidden(keepsDraft:)`，mac 是两扇窗，各留各的）。没为它改成两扇窗。

## 3. 交接

- **R510 底栏的钮**（新 `Shell/Ui/BarButton.cs`，改了 `PanelFooter` `BarNotice` `HomePanel` `HomePanel.Detail` `LauncherPanel` `ClipboardPanel` `ClipboardPanel.Cards` `TranslateWindow` `TranslateCardView`）。先核对：底栏的字和键帽位置跟 0.8.1 一样（逐像素比一张）；悬停、按下的底是 24 高的圆角块、不是系统那块整高灰底。最可能断：`HyperlinkButton` / `Button` 的资源键名（系统底没清掉就会叠两层）；`RegisterPropertyChangedCallback(ButtonBase.IsPointerOverProperty …)` 不触发（没有底）；左右相邻两颗的负外边距（点到旁边那颗）；Ctrl+K 菜单的右缘没对上键帽（`ActionsRightInset`）；图钉弹一下、启动器「参数没填够」的淡字（都改成从 `BarButton.Label` 里取）。
- **R511 到头就停**（Core `ListStep`）。先核对：三张列表按住 ↓ 停在最后一条、松开再按一下绕到第一条。最可能断：翻译历史还有下一页时按住 ↓，应该接着取下一页，不是停在第 200 条。
- **R512 响一声**（`SystemSound.Beep(KeyRoutedEventArgs)`）。先核对：空列表按 Ctrl+C 只响一下；搜索框里选着字时 Ctrl+C 还是拷选中的字、不响。最可能断：`KeyStatus.WasKeyDown` 在预览事件里的值。
- **R513 Shift 点选的起点**（`ClipboardPanel.OnItemTapped` 的 `ClipClick.Range` 那一支）。最可能断：Shift 点之后再 Shift+↓，起点要是这一次的。
- **R514 取消收藏、移出片段能撤**（`ClipboardStore.ChangeRetention` / `Undo`，`ClipboardPanel.ChangeRetained`）。先核对：撤回来以后库里的 `group_id`、`top_at` 都在（重开 App 再看）。最可能断：在「收藏」里一次取消很多条再撤（一条一次落盘，500 条看快不快）；`EnforceLimits` 现在会跳过这些条目直到面板收起。
- **R515 没存的字**（`ClipDialogs.HasDraft`、`OverlayWindow.Stays`）。先核对：写了字点别的程序，面板还在、回来点一下能接着写；存了之后 Enter 粘进刚才点的那个程序。最可能断：多行框打开后 WinUI 把换行换成 `\r`（比较时不算，`ClipEdit.IsChanged`）；截图框选、翻译浮窗出来时有草稿的面板现在也留着（`HideUnlessPinned` 看 `Stays`）。
- **R516 翻译**：清空找回（`TranslateWindow.ClearSource` / `RestoreClearedSource`）、历史盖着时只响、历史搜不到时的「清除搜索和筛选」。换原文、清空时顺手 `TextBox.ClearUndoRedoHistory()`（mac 也清撤销栈），不然 `CanUndo` 可能还是 true、第一下 Ctrl+Z 归了输入框。最可能断：清完之后 `CanUndo` 仍是 true（那样要改成「清空后没打过字就直接放回」）。
- **R517 朗读的声音表**（`Shell/Speech.cs`）。先核对：浮窗开着时到系统设置里加一个语音包，收起再呼出，喇叭亮了。最可能断：`AllVoices` 在后台线程取出来的 `VoiceInformation` 给 `SpeechSynthesizer.Voice` 用（WinRT 敏捷对象，应该没事）。
- **R518 启动器**：Ctrl+T 不问盘；「提醒我」暂停着的那句。最可能断：收藏里的文件夹第一次按 Ctrl+T 时 `PathFacts` 还没问到，会在上一级打开终端。
- **R519 慢读日志**（Core `StepTimer`，`ClipboardFormats.Capture(textOnly, timer)`）。先核对：从 Excel、Photoshop、远程桌面里复制大东西，日志里有一行、数字对得上。这一行只有毫秒、步名、类型个数、exe 名。

### 3.9 给别的块

- **island**：加「只列这块屏幕上的窗口」（mac `windowSwitcherScreen`）时，把它放进 `HomeLayout.Unlisted`（主界面默认不摆）和启动器不列的那一组（mac `LauncherItem.swift:154`，同 `windowSwitcher`、`windowSwitcherApp`）。
- **calm**：① 我动了你们的 `KittyTools.Core/ReminderPhrase.cs`（`ReminderLauncher.Items` 末尾加了可选参数 `pausedUntilUtc`）和 `ReminderTests.cs`（两条断言），合并时留意。② 「提醒暂停到…」「提醒恢复了」两段在 `TrayMenu.cs:607–640`，你们的「恢复提醒」按钮要用同一句时抽成一个函数，别再写一份。③ 选状态的面板、快速记一条用的是 `PanelFooter`，新样子自动有了；「记下」灰着时是 0.35 × 0.5（mac 同样乘两次），觉得太淡再说。
- **settings**：`CopyButton`（点了换成「已拷贝」、1 秒多换回来）是你们那边两处用，我没建。要「悬停 / 按下有底」的小钮可以直接用 `Ui.BarButton.Dress`。
- **别的块**：`PanelFooter` 各组之间的间距由 4 改成 12（按钮不再自带内边距），往 `Footer.Left` / `Right` 里自己塞东西、带了补偿边距的要看一眼；要拿底栏钮里的字或图标用 `BarButton.Label(button)`，`button.Content` 现在是一层 `Grid`。

## 4. 手测

- 5575 ★ 剪贴板、启动器底栏各颗钮：指上去 → 字后面垫一块浅圆角底；按下 → 当场变深；松开 → 淡掉。没有系统那块整高的灰底。
- 5576 ★ 点字上方、下方、键帽右边一点（底栏范围内）→ 也算点到。相邻两颗中间点 → 只中一颗。
- 5577 底栏的字、键帽、齿轮、图钉的位置和 0.8.1 比 → 没挪。深色、浅色、125% / 150% 缩放各看一次。
- 5578 Ctrl+K → 菜单右缘对着「操作 Ctrl+K」的键帽；多选时点「收藏夹…」→ 菜单左缘对着它。列表、卡片两种样式都看。
- 5579 主界面：底栏「设置」「退出」「更新到 x」、「N 个功能关着 · 管理…」、推进去那一页的「‹」和底栏 → 悬停、按下同上，停一会儿出提示。
- 5580 ★ 翻译浮窗：图钉、原文那一排图标、卡片右上角那几颗 → 悬停、按下有底；那一排的位置没挪、图标之间不叠；「翻译 Enter」弹出来时图标让开、不压着。
- 5581 翻译卡：重试图标照旧转一圈；朗读中的喇叭照旧动；指上去那块底完整、上下没被裁。
- 5582 选状态的面板、快速记一条的底栏 → 同上；「记下」灰着时看得出灰、不出底。
- 5583 ★ 剪贴板搜一个没有的词，按 Ctrl+Enter、Ctrl+C、Delete、Ctrl+K、Ctrl+D → 各响一声；按住 Ctrl+D 不放 → 只响一下。
- 5584 剪贴板选中一张图按 Ctrl+E、列表只有 3 条时按 Ctrl+5 → 响一声，什么都没发生。
- 5585 启动器选中一个程序，按 Ctrl+T、Ctrl+E、Ctrl+Shift+C、Ctrl+Alt+C（左 Alt）→ 各响一声，搜索框里没多出字。选中网页链接按 Ctrl+Shift+C → 照旧拷成 Markdown 链接。
- 5586 搜索框里选着几个字按 Ctrl+C → 拷的是这几个字、不响（剪贴板、启动器都试）。
- 5587 键盘布局换成德语（AltGr 打 €），启动器里按右 Alt+E → 照常打出「€」。
- 5588 ★ 剪贴板、启动器、翻译历史按住 ↓ → 停在最后一条；松开再按一下 ↓ → 到第一条；按住 ↑ → 停在第一条。
- 5589 翻译历史超过一页时按住 ↓ → 一页一页接着取，到真的最后一条才停。
- 5590 启动器勾了几个文件，停在第一条按住 ↑ → 勾的还在；按一下 ↓ → 勾清掉、往下走（原来的规矩）。
- 5591 Ctrl+K 菜单长到能滚，鼠标停在菜单上不动、连按 ↓ → 选中一路往下，不被鼠标拉回去；动一下鼠标 → 跟鼠标。
- 5592 ★ 剪贴板新建片段写几个字，点桌面上别的程序 → 面板和字都在；点回来接着写、存好 → 存上了。一个字没写时点外面 → 面板照旧收起。
- 5593 5592 写着字时点对话框外面压暗的地方 → 响一声、不关；按 Esc → 关掉（放弃）。备注、编辑内容、关键词、填空（带 {input} 的片段）各试一次。
- 5594 编辑内容：改两个字再改回原样，点外面 → 照旧收起（和原来一样就不算没存）。正文有换行的也试一条。
- 5595 写着字时框选截图 → 面板还在；写着字时按启动器快捷键再按剪贴板快捷键 → 字还在。
- 5596 ★ 「收藏」里选中收藏夹里一条置顶的，按 Ctrl+D → 从列表里没了，底栏「已取消收藏 · 撤销」；Ctrl+Z → 回来、选中它，收藏夹、置顶、备注都在。退出重开再看一眼。
- 5597 「全部」里按 Ctrl+D 取消收藏 → 星标灭、没有提示；Ctrl+Z → 星标回来。
- 5598 「片段」里移出一条 → 「已移出片段 · 撤销」；切到「收藏」再按 Ctrl+Z → 底栏说「已恢复 1 条，现在的筛选里看不到」。
- 5599 取消收藏一条比保留天数还早的 → 「超过 N 天，稍后会被清理 · 撤销」，面板开着时它还在。
- 5600 ★ 点一条、按两下 ↓、Shift 点更下面一条 → 从停着的那条起选。
- 5601 ★ 翻译原文点「清空」→ Ctrl+Z → 原文回来、Enter 能翻。清空后打两个字再连按 Ctrl+Z → 先撤自己打的，撤空了再按一下原文回来。
- 5602 翻译历史开着、焦点在原文框里按 Ctrl+1、Ctrl+R、Ctrl+D → 各响一声，底下的卡没动（关掉历史看）。
- 5603 翻译历史开着「只看收藏」搜一个没有的词 → 有「清除搜索和筛选」，点了 → 两样都清掉、焦点回搜索框。
- 5604 第一次朗读、连着朗读不同语言 → 声音对；系统设置里加一个语音包，收起浮窗再呼出 → 那种语言的喇叭当场亮、能点（上次的结果卡还在时也是）。
- 5605 提醒暂停 1 小时，启动器打「10分钟 喝水」→ 副标题带「提醒暂停着，恢复后才响」；打「2小时 喝水」→ 没有。断开一块映射的网络盘，选中它上面的收藏按 Ctrl+T → 输入框不卡。
- 5606 从正忙着的程序（大表格、远程桌面）里复制一大块 → 日志里一行 `clipboard.slow-read`，只有毫秒、步名、类型个数、程序的 exe 名。
- 5607 ★ 翻译浮窗翻过一次，收起；系统换成深色（或设置里换外观），再呼出 → 原文框、语言胶囊、各颗图标、结果卡都是新的颜色，指针停上去的底看得见；上次的原文和结果还在。换回浅色再看一遍，翻译历史也打开看一眼。
- 5608 剪贴板里正写备注时按片段的快捷键 → 焦点留在备注框里，接着打的字不进搜索框。
- 5609 剪贴板搜一个没有的词，打开 Ctrl+K 菜单按 Del → 菜单收起、响一声，什么都没删。
- 5610 键盘布局换成波兰语（程序员）或德语，启动器、剪贴板里按右 Alt + 字母、数字 → 打出那个字（ą、@ 这类），不触发 Ctrl 的那几个操作。

## 5. 更新日志

```json
[
  ["界面", "ui", "剪贴板、启动器、翻译、主界面的底栏按钮：指上去、按下去都有反应，点在字旁边一点也算", "Buttons along the bottom of the Clipboard, Launcher, Translate and home panels now react when you point at or press them, and a click just beside the label counts"],
  ["界面", "ui", "剪贴板、启动器、翻译里按了做不了的快捷键会响一声，不再像没按到", "In the Clipboard, Launcher and Translate panels, a shortcut that can’t do anything right now plays a sound instead of seeming ignored"],
  ["界面", "fix", "剪贴板、启动器、翻译历史里按住上下键，到头就停；单按一下照旧绕到另一头", "Holding the Up or Down key in the Clipboard, Launcher and translation history now stops at the end; a single press still wraps around"],
  ["剪贴板", "fix", "片段、备注写到一半点了别处，面板和写的字都留着；没写东西时照旧收起", "Click away while writing a snippet or note and the panel stays open with your text; if you haven’t typed anything, it closes as before"],
  ["剪贴板", "feat", "取消收藏、移出片段能按 Ctrl+Z 撤销，收藏夹、置顶、备注都还在", "Removing a favorite or a snippet can be undone with Ctrl+Z, with its collection, pin and note intact"],
  ["剪贴板", "fix", "按住 Shift 点选一段时，从现在停着的那条起，不再从更早点过的那条起", "Shift-clicking to select a range now starts from the current item, not from one you clicked earlier"],
  ["翻译", "feat", "原文点了「清空」，按 Ctrl+Z 能找回来", "After clearing the source text, press Ctrl+Z to bring it back"],
  ["翻译", "fix", "翻译历史开着时，复制、重新翻译、收藏的快捷键不再动到底下看不见的结果；搜不到时能一键清除搜索和筛选", "With translation history open, the copy, retranslate and favorite shortcuts no longer act on the hidden results behind it; when nothing matches, one click clears the search and filters"],
  ["翻译", "fix", "新装的语音包不用重开程序就能朗读", "Newly installed voices can be used for reading aloud without restarting the app"],
  ["启动器", "fix", "提醒暂停着时，用启动器新建会写明到点不响；断开的网络盘上按 Ctrl+T 不再卡住", "Creating a reminder from the Launcher while reminders are paused now says it won’t go off on time; Ctrl+T on a disconnected network drive no longer freezes"]
]
```

## 6. `MAC-DIFF.md`

要加：

- **底栏的钮**（PLAN-v76）：能点的高 35（底栏 36、顶上发丝线占 1，主界面那两条）；悬停底淡进 0.10 秒、按下当场，同 mac。
- **翻译原文「清空」后 Ctrl+Z**：只记最近一次清空的（mac 进系统的撤销栈，能一路撤回去）。清空后自己打过字的先撤自己的。
- **写着没存的字时开启动器**：剪贴板和启动器是同一扇窗，启动器会换上来；直接换回剪贴板字还在，先收掉启动器就没了（mac 是两扇窗）。
- **朗读的声音表**：Windows 没有「语音装了 / 删了」的通知，翻译浮窗每次呼出时在后台重列。
- **做不了的快捷键响一声**：按住连发只响头一下（mac 会连响）；启动器里右 Alt + C / E 不算快捷键（有的布局上是打字）。

要删 / 要改：没有要删的。第 371 行「没有 eject」照旧，mac 这次把它的列盘挪出主线程，Windows 不涉及。

`L10nTable.Kept.cs` 删了「已撤销，{0} 条不会被清理」（Windows 也不用了）；`L10nTable.Translate.cs` 加了「清空（Ctrl+Z 找回原文）」。
