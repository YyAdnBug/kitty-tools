# Kitty Tools Windows 版：第三十七版方案（英文界面）

2026-12-06。用户让 Windows 全部对齐 mac，在拍板页 https://claude.ai/artifact/DD9ngF2bzEQUBYPwsSm542 选了「全部按推荐」；其中 **D1 = 英文界面**：
「界面字抽进一张生成的字典表（中文当键），设置 › 通用『语言』跟随系统 / 简体中文 / English；新装跟系统，升级上来保持中文」。
（PLAN-v29 §4 Q1 原来推荐「先不做」，这次用户拍板做了。）

**状态：分五个会话做。A（基础设施、导入 mac 的译文、语言设置、外壳样板）审查方在 Mac 上写完了，没编译**；B–E 四块按区域并行抽字，
都在 A 之后、各自的分支上（起点 A 的分支），各写各的表文件和文件区，不改同一个文件里的同一段。版本进 **0.6.0**（更新日志的几行在 §7）。

| 部分 | 管什么 | 英文写进 | REVIEW | 手测 |
|---|---|---|---|---|
| **A** | 查表、导入、语言设置、托盘菜单、底部提示的固定字、设置窗外框（侧栏、页头、共用部件、子页页头、恢复默认）、通用页主页和「功能」子页 | `L10nTable.Shell.cs` | R168–R171 | 2650–2669 |
| **B** | 设置窗各页（`Settings/SettingsWindow*.cs` 里 A 没做的；通用的同步 / 备份 / 高级 / 主界面子页，各功能页，快捷键页）、速查表 `ShortcutsSheet`、`HotKeyManager` 的键名和「未设置」、`Storage/`（导出导入、备份、同步、数据库打不开的弹框）、Core 里设置用的（`SettingsSummary` 余下的、`SettingsChoices`、`ImportReview`、`SettingsArchive` 给人看的） | `L10nTable.Settings.cs` | R172–R175 | 2670–2689 |
| **C** | 剪贴板、启动器、翻译、主界面（`HomePanel*`、`HomeTiles`、`HomeLayout` 余下的）、托盘图标的提示（`Tray.cs`）、共用面板部件（`Shell/Ui/`：ActionMenu、EmptyState、PanelFooter、SearchLine…）、两个 XAML 里的字；**启动器和设置搜索认英文**（mac D7：当前语言 + 中文原文 + 拼音 + 英文都进可匹配的名字，`L10n.InEnglish`） | `L10nTable.Panels.cs` | R176–R179 | 2690–2709 |
| **D** | 截图、录制（录屏、录音、HUD）、钉图、长截图、截图历史、标注、识字、截图翻译的盖回 | `L10nTable.Capture.cs` | R180–R183 | 2710–2729 |
| **E** | 便签、提醒、状态屏（自带状态按 id 翻）、插件（保持唤醒、睡眠关蓝牙、平滑滚动、App 快捷键、资源管理器右键：功能本身和它们的设置页）、关于页（`SettingsWindow.cs` 的 `BuildAbout`）、欢迎引导（`SettingsWindow.Onboarding.cs`）、更新日志（`changelog.json` 带英文那一份，mac 第 9 批）、启动前的提示（`Program.cs` 系统太老、`CrashLog`） | `L10nTable.Notes.cs` | R184–R189 | 2730–2749 |

没写到的文件：归它服务的那个功能；拿不准的写进自己的报告，主会话并的时候分。

## 1. mac 是怎么做的

- 拍板页 https://claude.ai/artifact/6AKf54goosrR568Gs1smAj（2026-11-15，「全部按推荐」），十批：`4d426108` 第 0 批（String Catalog、界面语言、升级保持中文）→
  `fda39308` 第 1 批（菜单栏、主界面、刘海岛和共用组件）→ `bcb064a8` 第 2 批（设置外框、搜索、快捷键、速查表、引导、关于）→ 第 3–8b 批各族 → `580370be` / `b8a4609e` 第 9 批
  （目录补齐、漏抽检查、英文统一、更新日志中英两份）→ `4e69ac00` 第 10 批（插件），随 0.10.0 发布。
- 规矩在 `macos/TRANSLATION.md`（`git show origin/macos:macos/TRANSLATION.md`）：**二**（代码怎么写，表）、**存下来的字**（存原文、显示时翻）、**搜索中英都认**、**四**（英文口径）、**五**（术语表）、**六**（不翻的）。
  Windows 照它的口径和术语表，写法换成 C#（§3）。
- 译文：`macos/KittyTools/Resources/Localizable.xcstrings`，4790 条（中文原文当键，388 条是显式键）；Windows 的 7181 处中文字面量里 3611 处原样对得上（`--scan` 量的，2026-12-06）。
- 界面语言：`Shell/InterfaceLanguage.swift`（跟随系统 / 简体中文 / English，写本 App 自己的 `AppleLanguages`，不导出、不同步，重新打开生效；繁体系统落回简体；
  `keepChineseOnUpgrade`：带英文的版本第一次打开、是升级、没选过、按系统会落到英文 → 定成中文，「已更新到」那座岛说一声）。
- 新装时翻译的第一 / 第二语言跟系统（`Lang.seedNewInstall`，0.10.5 产品体检 A8 改成「系统语言列表里第一个支持的」）：**Windows PLAN-v29 G4 已经做了**（`Core/NewInstallDefaults.TranslateLanguages`），这一版不用动。

## 2. 做法（拍板 D1 的推荐展开）

- **一张生成的字典表，中文当键**：代码里写 `T("剪贴板")`，读起来和以前一样；中文界面就是那个字面量，英文界面查表，查不到显示中文（测试档记一次 `l10n.missing` 日志）。
  不用 `.resw` + `x:Uid`：界面几乎全是代码建的（`{Binding}` 都没有），资源键要另起一套名字、和 mac 的目录对不上；表是 C# 源文件，AOT 能用、不反射、不读资源文件，中文界面一次都不建表。
- **表按区拆成几个 partial 文件**（`KittyTools.Core/L10n/`）：`L10nTable.Mac.cs` 从 mac 导入（生成的，别手改），`Shell` / `Settings` / `Panels` / `Capture` / `Notes` 五区各写各的；
  后叠的盖先叠的（Windows 自己的说法盖 mac 的），**五区之间同一个键只许写一次**（单测管）。
- **语言启动时定一次**，改了要重新打开（同 mac：系统第一次取字时定下）。设置项 `Settings.InterfaceLanguage`（system / zh-Hans / en，同 mac 的值），这台电脑自己的：**不导出、不同步**（同 mac 不注册默认值）。
  Windows 之间也不同步：语言跟着机器（mac 同理）。
- **跟随系统**：Windows 首选语言列表（`GlobalizationPreferences.Languages`）从前往后第一个认得的——en 开头英文、zh 开头（含繁体）中文；一个都不认得（德语、日语……）中文（mac 落回开发语言 zh-Hans，同）。
- **升级保持中文**：`Settings.Version` 3 → 4 的迁移里做（settings.json 在 = 升级）；新装 `Version` 直接是 4、跟系统。替用户定了中文的，「已更新到」那条提示后面接一句「现在也有英文界面了，在 设置 › 通用「语言」里换」；
  用安装包装上来的（没有「已更新到」）单独提示一次。
- **重新打开**：`ShellRuntime.Exit(relaunch: true)`——便签那一问过了、收尾做完才起新进程（带 `--restarted` 等单实例放掉，同数据库恢复后重开）。

## 3. 约定（B–E 照这个抽）

**包什么**：界面上看得到的字——窗口标题、页名、行名、说明、ⓘ、按钮、菜单、下拉的选项、提示（`NoticeHost.Show`、`BarNotice`）、空状态、对话框、出错时给人看的那句；
**读屏的名字也包**（`AutomationProperties.SetName` / `SetHelpText` / `SetItemStatus`、`ToolTipService.SetToolTip`、UIA 播报）。Core 里交给界面显示的字同样包（`SettingsSummary`、`HomeLayout.Summary` 那样）。

**不包**（同 mac TRANSLATION.md「存下来的字」「六」）：
- 日志（`Log.*`）、`Debug.Assert`、异常里给开发者看的；
- 存进设置、数据库、同步文件夹、导出文件、文件名之后还要认回来的字：自动备份「Kitty Tools 自动备份 …」、导入前备份、WebDAV 默认文件夹、录屏的「压缩版」这些**永远不翻**；侧栏收起的组（`SettingsCollapsedGroups` 存的是中文组名）、新功能标记、主界面格子，按 id 认、显示时才翻；
- 用户自己写的东西（便签、片段、提醒标题、状态的标题、服务的名字、文件名）原样；
- **自带的东西**（状态屏自带的几个状态、提醒的示例、网页搜索的预设、翻译服务的预设名）：存的还是中文，按 id 认出「没改过的自带项」、显示时翻（mac 第 6、8a 批）；
- 给大模型的提示词、解析中文输入的词（提醒的一句话、计算器单位、汇率、启动器的中文命令词）照旧认中文，**另补英文关键词**（C、E）；
- 语言名（简体中文、English）、App 名 Kitty Tools、别的产品和服务的名字、按键名（Ctrl、Alt、Win）。

**写法**（`KittyTools.Core/L10n/L10n.cs` 文件头）：

| 情况 | 写法 |
|---|---|
| 一句固定的字 | `T("剪贴板")`。两个工程 csproj 里 `using static KittyTools.Core.Loc`，只进来 `T` 这一个名字 |
| 带数字、名字的句子 | **整句带参数**：`T("已拷贝 {0} 条", n)`、`T("在「{0}」中停用快捷键", app.Name)`；**不拼接**（`"设置，" + x` 改成 `T("设置，{0}", x)`）；**不写 `T($"…")`**（插值出来的字永远查不到表，单测拦）；不写 `T("a" + b)` |
| 带参数的键里本来就有 `{ }` | 写成 `{{ }}`（`string.Format` 的转义）；不带参数的 `T("…{query}…")` 原样 |
| 英文分单复数 | 表里写 `{k|一个时|别的}`：`("共 {0} 条", "{0|{0} item|{0} items}")`；两边可以再有 `{0}`；一句里几个数各写各的（`L10n.Pick`） |
| 同一个中文、英文不一样 | 显式键：`L10n.Id("action.screenshot", "截图")`，id 照 mac（`<族>.<名>`，mac 已有的见 `L10nTable.Mac.cs` 开头那几十条 ASCII 的键），mac 没有的新起。**写全 `L10n.Id`**（很多类有自己的 `Id` 属性） |
| 并列的几个名字 / 几句并一句 | `L10n.List(names)`（「、」/「, 」）、`L10n.Clauses(parts)`（「；」/「; 」），别写死 `string.Join("、", …)` |
| 日期、时间 | 写成格式项：`T("{0:M月d日}", date)`，英文表 `"{0:MMM d}"`；时间用 `{0:t}`（英文按当地 12 / 24 小时）。不手拼「年月日」「星期」；在 T 外面格式化用 `L10n.Culture`（中文 zh-CN、英文是用户的英文区域或 en-US）。中文界面的样子不变 |
| 数字 | `{0}` 不加千分位（和现在一样）；不是数量的数（宽高、端口、版本号）照样 `{0}` |
| 参数默认值里的中文（`string title = "打开设置"`） | 默认值只能是常量：改成 `string? title = null` + `title ?? T("打开设置")`（`NoticeActions.AppSettings` 那样） |
| `const string X = "中文"` 拿来显示 | 改成属性 `public static string X => T("…");`（`WhatsNew.Label` 那样）；拿来认东西的留着中文常量，显示时 T |
| `static readonly` 的表（页名、色名、预设名） | 存中文、**显示时 T**（静态字段可能在 `L10n.Start` 之前就初始化了，会定成中文）：`PageTitle(tag)`、`T(accent.Name)` 那样 |
| 拿显示出来的字比来比去的 | 改成按数据 / id 比（例：`BuildGeneralBackup` 以前 `value.Text == "自动备份关着"`，改成看 `Settings.DailyBackup`）。抽之前 grep 一遍 `== "` 带中文的 |
| 泛型方法里有类型参数 `T` | 写 `Loc.T("…")` |
| 两个 XAML 里的字（`ClipboardPanel.xaml` 的「清除搜索和筛选」…） | 在代码里设：`button.Content = T("…")`（C） |
| 固定宽的地方英文放不下 | 先换短说法（mac 术语表的括号里），再考虑两行、缩字；短说法写显式键，读屏和悬停提示照旧全称 |

**英文**：口吻照 mac TRANSLATION.md 四（菜单项、按钮、页名 Title Case，行名、说明句首大写；还要再问一步的带「…」；「」写成 “ ”；撇号用弯的 ’；路径 Settings › General；
不道歉、不用感叹号），术语照五。Windows 的说法：托盘 tray、资源管理器 File Explorer、Windows 的设置 Settings（路径照 Windows 英文界面写：Settings › Privacy & security › Microphone）、
任务栏 taskbar、开始菜单 Start menu、凭据管理器 Credential Manager、讲述人 Narrator、「资源管理器右键」Explorer Menu、顶部胶囊 Top Capsule、这台电脑 this PC。
**mac 的英文说的是 mac 的东西**（Mac、⌘、Finder、menu bar、System Settings、Notch……）的，在自己区的表里写一条同键的 Windows 说法盖过去（`--scan --list` 会标出来）。

**单测**：测试宿主没调 `L10n.Start`，就是中文，**现有的中文断言一条都不用改**（同 mac 测试宿主钉 zh-Hans）。要测英文的：`L10n.Start(L10n.English, Array.Empty<string>())`，
`[TestCleanup]` 里切回中文（`L10nTests` 那样；这个工程不并行跑测试）。`L10nTests` 管：包了的字都有英文、占位符对得上、英文里没有汉字、没有直撇号、五区不重复写同一个键。

**工具**：`python3 windows/tools/l10n-mac.py --scan windows/KittyTools/Clipboard windows/KittyTools.Core/ClipLens.cs --list`——逐文件数：几处中文、包了几处、有英文几处、没英文的列出来、
英文是 mac 说法的标出来。日志、正则里的中文也会被数进去，自己跳过。mac 的目录更新了想重新导入：`python3 windows/tools/l10n-mac.py`（读 `origin/macos`），只改 `L10nTable.Mac.cs`。

**截图自检**：测试档里 `KITTY_LANGUAGE=en`（或 `zh-Hans`）临时指定语言启动，不改设置（`App.StartLanguage`，同 mac `-testLanguage en`）。每一区抽完：中文截一遍和改之前逐张比（中文界面不该变），英文截一遍逐张看截断、换行、对齐。

## 4. A 部分清单（这一版审查方在 Mac 上写的，没编译）

| # | 做什么 | 文件 | 交接 |
|---|---|---|---|
| A1 | **查表**：`L10n`（语言、跟随系统、升级保持中文、查表、格式化、单复数 `Pick`、`List` / `Clauses`、`InEnglish` 给 C 的搜索用）、`Loc.T`；两个 csproj 加 `using static KittyTools.Core.Loc` | `KittyTools.Core/L10n/L10n.cs`、`L10nTable.cs`、两个 csproj | R168 |
| A2 | **从 mac 导入**：`windows/tools/l10n-mac.py` 读 `origin/macos` 的 `Localizable.xcstrings` 生成 `L10nTable.Mac.cs`（4760 条，mac `5af12c37`）：`%@ %lld %1$@` → `{0} {1}`、`%%` → `%`、整句复数和一句里几个数各自的复数 → `{k|…|…}`、显式键照搬；不翻的、没英文的不进；`--scan` 给 B–E 看进度 | `tools/l10n-mac.py`、`L10nTable.Mac.cs`、五个区的空表 | R168 |
| A3 | **语言设置**：`Settings.InterfaceLanguage`（不导出不同步）、`Version` 4 的升级保持中文、`App.StartLanguage`（`Settings.Load` 之后、第一次取字之前；测试档 `KITTY_LANGUAGE`；测试档 `l10n.missing` 日志）、设置 › 通用「语言」一行（跟随系统 / 简体中文 / English、「重新打开 Kitty Tools 后换成新的语言」+「现在重新打开」）、`ShellRuntime.Exit(relaunch:)`、「已更新到」那条和单独的那条提示、`SettingsIndex` 加 `general.language`（id 和搜索词同 mac，不登记设置键） | `App/Settings.cs`、`App.xaml.cs`、`Settings/SettingsWindow.Language.cs`、`Shell/ShellRuntime.cs`、`App/AutoUpdater.cs`、`Core/SettingsIndex.cs` | R169 |
| A4 | **外壳样板**：托盘菜单全部；底部提示的固定字（按钮、读屏名、播报的接法）；设置窗外框——窗口标题、搜索框、侧栏（页名、组名、读屏名）、页头（`PageHeader(tag)` 按 tag 取页名、符号和家族色）、子页页头和返回、「高级」、恢复默认、`SettingsUi` 共用部件的读屏名和提示；通用页主页（功能、插件、主界面三行，语言、外观、强调色、登录时打开，提示和顶部胶囊两组，同步、备份、麦克风、移除）和「功能」子页；Core 里跟着显示的（`Features.Title` / `Blurb`、`SettingsSummary` 的功能 / 同步 / 备份、`WhatsNew.Label`、`ActionSections.Visible` 的节名、`HomeLayout.Summary`、`SettingsIndex.PageTitle` / `SubpageTitle` / `Location`）；Windows 自己的英文 80 条 | `Shell/TrayMenu.cs`、`Shell/Notice.cs`、`Shell/Feature.cs`、`Settings/SettingsWindow.cs`（外框、通用页）、`.Subpages.cs`、`SettingsUi.cs`、各页一行 `PageHeader`、`Core/SettingsSummary.cs` 等 | R170 |
| A5 | **单测** `L10nTests`（12 个）；文档 | `KittyTools.Tests/L10nTests.cs` | R171 |

## 4E. E 部分清单（2026-12-07，审查方在 Mac 上写的，没编译）

分支 `claude/win-v37e-notes-c08d3a`（起点 A 的 `4d884dcf`），7 个提交、推了。英文写在 `L10nTable.Notes.cs`（298 条），交接 REVIEW R184–R189，手测 2730–2749。

| # | 做什么 | 文件 | 交接 |
|---|---|---|---|
| E1 | **便签**：快速记一条、屏幕边缘那叠、浮动便签、编辑器右键菜单、图片、全部便签窗口、导出导入、备份恢复的对话框；Core 里显示用的 const 改成属性（`NotesWindowRules` 的操作名、`Note.Untitled`、`NoteImages.Placeholder`…）；纸色预设存中文、显示时 T；相对时间、日期写成格式项；示例便签按放的那一刻的语言写一份（同 mac） | `Notes/`、`Core/Notes/` | R184 |
| E2 | **提醒**：底部提示、全屏提醒、倒数胶囊、启动器条目、摘要（mac 的 `reminders.*` 显式键）、钟点跟界面语言；**示例提醒按 id 认出没改过的、显示时翻**（`Reminders.DisplayTitle`）；提示音叫法用 `reminders.chime.<名>`。一句话建提醒的英文关键词 Windows 已经跟到 mac 最后一次改动（R124），没缺的；保持唤醒补了 mac 有的 indefinitely / always / for | `Reminders/`、`Core/Reminder*.cs`、`ReminderPhrase.cs`、`KeepAwakePlan.cs` | R185 |
| E3 | **状态屏**：进入失败的原因、选状态的面板、退出提示、结束时的摘要（mac 的 `statusScreen.*` 显式键）；**自带的四个状态按 id 认出没改过的、显示时翻**（`StatusPresets.DisplayTitle` / `Displayed`，进入时、面板、预览、托盘）；图标选择器（动画表情、系统表情），动画表情包的名字英文从编号推（同 mac） | `StatusScreen/`、`Core/StatusPreset.cs`、`StatusScreenRules.cs`、`EmojiPack.cs`、`Settings/AnimatedEmojiPicker.cs`、`EmojiChoice.cs` | R186 |
| E4 | **插件**：保持唤醒、睡眠关蓝牙、平滑滚动、App 快捷键的功能和设置页，全部插件页、移除插件那一行，`Feature.PluginFacts` 的授权 / 后台两句 | `KeepAwake/`、`BluetoothSnooze/`、`SmoothScroll/`、`AppShortcuts/`、对应的 `SettingsWindow.*.cs`、`Shell/Feature.cs`（一个函数） | R187 |
| E5 | **资源管理器右键**：右键菜单里的项名写注册表时用当前语言（换语言重新打开后第一次 Apply 整个重写）、新建的「文本文件.txt」跟建的那一刻的语言、做的时候的提示、设置页和「压缩时跳过」子页 | `ExplorerMenu/`、`Core/ExplorerMenuRules.cs`、`TarArchives.cs`、`SettingsWindow.ExplorerMenu.cs` | R188 |
| E6 | **关于、欢迎引导、启动前、更新日志**：关于页（版本、更新那一行、抢先体验、许可）、欢迎引导三屏、「系统太老」（按 Windows 首选语言）、「上次意外退出了」；**changelog.json 中英两份**（每版 `summaryEn`、每条 `textEn`，0.1.0 起 8 版 181 条，关于页英文界面读它们）；文档 | `SettingsWindow.cs`（BuildAbout 那一段）、`SettingsWindow.Onboarding.cs`、`App/Program.cs`、`App/CrashLog.cs`、`Core/ChangelogRules.cs`、`Resources/changelog.json` | R189 |

**E 动了的共用大文件**（并的时候看）：`Shell/TrayMenu.cs` 三行（下一个提醒、状态的名字用 `DisplayTitle`；保持唤醒那一档的提示用翻过的字——A 在那里留了注释说归 E）、
`Shell/Feature.cs` 的 `PluginFacts`（十个字面量包 T）、`Settings/SettingsWindow.cs` 只动了 `BuildAbout` / `UpdateRow` / `ChangelogBlock` 那一段。`SettingsIndex`、`Settings.cs`、同步的表都没动。

**E 替用户定的**：
1. 自带的状态、示例提醒「中英两种写法都算没改过」只在英文界面认英文写法（中文界面不为它建英文表；mac 两边都认）。英文界面改成 Clean Screen、再换回中文界面的，显示存的 Clean Screen。
2. 提示音的英文名照 Windows 的声音起（Notification (Default)、Ding、Chimes…），不用 mac 的 Glass / Ping（存的照旧是 mac 的名字，同步不变）。
3. 「系统太老」那句按 Windows 的首选语言挑（这时设置还没读，选过的语言认不出来）。
4. 更新日志的旧条目里，当时只认中文的例子（「提醒 10分钟 喝水」「awake 2小时」「100 美元 转 日元」）英文版照原样留着中文，不改成当时还不认的英文写法。
5. 新建文本文件、导出的文件夹名、新提醒 / 新状态的标题、「时间到了」跟建的那一刻的语言（同 mac「存进去就是用户的」）。
6. `NoteDeckEdge.Title()`（「左」「右」）现在只有单测用，没包 T；`ExplorerMenuRules.CopiedDetail` 的 unit 只认「路径」「名称」两种整句。

## 5. 收尾（B–E 都并完以后，主会话）

- **漏网检查**（mac `sourceStringsAreInCatalog`，第 9 批）：`KittyTools` / `KittyTools.Core` 里带汉字的字面量要么在 `T(` / `L10n.Id(` 里，要么在一张「不翻的」白名单上（每条写理由），日志自己跳过；
  抽完之前开它会满屏红，所以 A 只做了「包了的都有英文」那一半。用 `--scan` 看各区剩多少。
- 英文界面整套截图过一遍；`--ui-snapshots` 中英各一份；HANDTEST 2650 起走一遍。
- 更新日志写进 `changelog.json`（§7，E 的英文那一份一起）。

## 6. 替用户定的

1. **重新打开才生效**，不做当场换（同 mac；界面几百处是建的时候取字，当场换要每扇窗重建）。
2. **跟随系统看 Windows 的首选语言列表**（设置 › 时间和语言 › 语言和区域），不看「区域格式」：英语排在中文前面才是英文。只有中文、英文两种字，第一个是德语、日语的按后面的认，都不认得是中文（同 mac）。
3. **英文界面的日期按用户自己的英文区域格式**（en-GB 的人照旧日 / 月），系统区域不是英文时 en-US；中文界面一律 zh-CN（以前跟系统区域格式，中文界面里看不出差别）。
4. **语言不导出、不同步、Windows 之间也不互认**（同 mac 不注册默认值：跟着机器）。
5. **「片段」页名、功能名用 mac 的显式键 `settings.page.snippets`（Snippets）**，种类「片段」是单数 Snippet；外观 / 强调色 / 语言三个「跟随系统」各用 mac 的显式键（Auto / Multicolor / System Language）。
6. 「资源管理器右键」英文叫 **Explorer Menu**（对着 mac 的 Finder Menu）；「顶部胶囊」Top Capsule；托盘菜单的「截图」用 mac 的 Take Screenshot。
7. 语言那一行的 ⓘ 是 Windows 自己写的一句（跟随系统怎么认），mac 那句「也可以在 系统设置 … 应用程序 里选」Windows 没有对应的地方。
8. 托盘里录着时「停止录屏 00:12」、提醒菜单的时刻这几处原来是拼接的，改成整句带参数（`T("停止录屏 {0}", elapsed)`），英文表里另写。
9. `Pick`（复数）只有英文的 one / other：别的语言要的更多复数形式等真加语言时再换 CLDR 规则（`// ponytail:`）。

## 7. 更新日志（0.6.0，主会话收进 `changelog.json`；英文那一份 E 写）

```json
{ "type": "feat", "text": "有英文界面了：设置 › 通用 › 语言 里选跟随系统、简体中文或 English，重新打开后生效。新装的跟着 Windows 的语言；从旧版本升级上来的照旧是中文", "textEn": "Kitty Tools now speaks English: choose System Language, 简体中文, or English in Settings › General › Language; it takes effect after relaunching. New installs follow Windows’ language, and updates from earlier versions stay in Chinese" }
```

E 已经给 `changelog.json` 每一版加了 `summaryEn`、每一条加了 `textEn`（R189）。主会话收这一条进 0.6.0 时连 `textEn` 一起收；0.6.0 的 `summary` 要是改了（比如加一句英文界面），`summaryEn` 同样改，
可以在开头加一句：「Kitty Tools now has an English interface (Settings › General › Language).」。以后每加一条都要带 `textEn`，没带的那条英文界面显示中文。
