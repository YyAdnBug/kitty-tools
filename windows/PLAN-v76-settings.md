# Kitty Tools Windows 版：第七十六版方案 · settings 块（设置窗的交互、录快捷键、关于页）

2027-01-03。总方案 `PLAN-v76.md`；对照的 mac 是 `18e6ef90`，上一轮 `e1117d8a`。
**状态：在 Mac 上写的，一行没编译、没跑单测、没上机。** 分支 `claude/win-v76-settings`（从 `ec7478f8` 开），交接 R530–R539，手测 5695–5721。

- 路径相对 `windows/`；没写目录的 `.cs` 在 `KittyTools/Settings/`，`Core/` 指 `KittyTools.Core/`。没写目录的 `.swift` 在 `macos/KittyTools/Settings/`。
- **设置同步表：Shared +0、C 组 +0**。没加设置键，`Settings.Version`、`NativeMethods.txt` 没动。
- 英文表：只删（`Kept` 6 句、`WindowTools` 1 句、`Settings` 2 句、`Notes` 2 句，都是关于页那几行出处），新用到的句子 mac 表里都有。`--leaks` 没有输出。
- 新文件：`SettingsUi.Press.cs`、`KittyTools/Resources/open-source-licenses.txt`。删掉：`Resources/notes-LICENSE.txt`、`Resources/rectangle-LICENSE.txt`、`Resources/Ocr/LICENSE.txt`。
- 自己这一块以外只动了：`KittyTools.csproj`（随包的许可、发布自检）、`Core/WindowPlacement.cs` 和 `StatusScreen/StatusEmoji.cs`（注释里许可文件的名字）、`tools/fetch-ocr-models.ps1`（同）、`Core/WebSearch.cs`（加 `IsBlank`）。

## 1. 逐条对照

### 1.1 按下的样子

| mac | 是什么 | Windows 原来 | 怎么做 | R |
|---|---|---|---|---|
| `SettingsPress.swift:13-54` | 整行按钮、行里的蓝字：按下那块底当场变深，松开 0.12 s 淡掉；指针停着不变色；整块都能点 | 按下只有字淡一点，底不动 | **照做**：`PressRow` / `PressText` | R530 |
| `SettingsPress.swift:56-116` | 列表里点一下就推进的行同样变深，按在行里的开关上不算 | 没有 | **照做**：`PressList`，`Card` 给了 `onClick` 就带上 | R530 |
| `AboutTab:128 137 268 404 502` | 关于页两排链接、更新那一行、「显示全部」 | 系统链接的样子 | **照做** | R530 |
| `AboutTab:555` `ExternalNoticesPage:181` `PluginsPage:213` `ScriptsSection:336` `SnippetExpandSection:98` | 更新日志一版的标题、「更多例子」、插件行、推进行、片段行 | 同上 | **照做** | R530 |
| `HotkeysTab:270` `MouseButtonsSection:80 207` `HotKeyRecorder:91` | 全部恢复默认、添加别的键…、改给这个 | 同上 | **照做** | R530 |
| `ScreenshotTab:144 249 823` `SettingsTransfer:666` `SyncSection:273` `ShortcutsSheet:19` `MenuBarPage:292` | 去打开、截图里的快捷键…、恢复默认、不再另存、停止同步、查看全部快捷键…、主界面的添加… / 打开… | 同上 | **照做**，连服务器时的「停止同步…」一起 | R530 |
| `RemindersTab:250` `StatusScreenTab:332` `TranslateTab:726` `WebSearchPage:272` | 提醒、状态、翻译服务、网页搜索的行 | 同上 | **照做**（都走 `Card` 的 `onClick`） | R530 |
| `PluginsPage:177-235` | 插件行整行一颗按钮，「添加」盖在上面 | 按钮只到字那一段，› 另接点按 | **照做** | R530 |
| `HotkeysTab:414` `TrackpadGesturesTab:296 355` | 去授权、触控板手势 | — | **不适用** | — |

### 1.2 滚动位置、回到最上层

| mac | 是什么 | Windows 原来 | 怎么做 | R |
|---|---|---|---|---|
| `SettingsIndex:2452-2480` `SettingsWindow:454` | 推进子页、详情再返回，停在原来的位置（提醒页） | `_leftAt` 每一层都记着 | **已有** | — |
| `SettingsWindow:464` `PluginsPage:119` | 从插件自己的页回插件列表，停在原来的位置 | 回到最顶上 | **照做** | R531 |
| `SettingsWindow:396-401 967-975` | 点侧栏当前那一页，回到它的最上层 | `CommitPick` 已经会收起子页和详情 | **已有**；List 的选中给 nil 那个绕法不适用 | — |
| `SettingsWindow:603` | 从托盘「管理提醒…」进来落到列表，不落在上次开着的详情里 | 落在上次的详情里 | **照做**：指明了页就回最上层 | R531 |
| `SettingsWindow:821` | 推进着子页时侧栏那一行读「已选中」 | 侧栏是自绘的，按当前页报 | **已有** | — |

### 1.3 录快捷键

| mac | 是什么 | Windows 原来 | 怎么做 | R |
|---|---|---|---|---|
| `HotKeyRecorder:221-253` | 录着时点了别处就停，原来的键还在 | 点在说明、空白、别的行上时焦点不离开录制框，接着录，打的字全被吞掉 | **照做**：`StopRecordingAt` | R532 |
| 同上 `afterClick` | 等松了手再停，不然那一下点不成 | 停录收橙字会让下面的行往上跳，同一个毛病 | **换成 Windows 的做法**：当场停录，只有收橙字等松手 | R532 |
| `HotKeyRecorder:316` | 点「改给这个」还撞着下一个：接着录 | 「改给这个」不算点别处 | **已有**，核过 | — |
| `MouseButtonsSection:231-246` | 「添加别的键…」等着时点了左键就不等了 | 左键算「按了别的」，已经停 | **已有** | — |
| — | 换页：mac 先停再换 | 录着时点侧栏没反应 | **照做**：先停再换 | R532 |
| — | 切到别的程序、关窗 | 切走已停；关窗没停 | 关窗也停 | R532 |

### 1.4 空条、翻译服务详情

| mac | 是什么 | Windows 原来 | 怎么做 | R |
|---|---|---|---|---|
| `SearchEngineDetail:71-78 137-149` | 新建的网页搜索 / 快捷链接什么都没填就走，不留 | 列表里留一条「未命名」 | **照做**：`WebSearch.IsBlank` + 单测 | R533 |
| `StatusPresetDetail:36-45` `StatusScreenTab:262` | 新状态一样都没改就走，不留 | 留一条「新状态」 | **照做** | R533 |
| `TranslateServiceDetail:47 326-331` | 测过之后改了设置或密钥，上一次的结果收掉 | 一直写着 | **照做**：启用开关不算改 | R534 |
| `TranslateServiceDetail:356-384` | 测的时候又改了，结果不写 | 照写，还会打开启用 | **照做** | R534 |
| `TranslateServiceDetail:156-166` | 内置的服务在详情底下也能删 | 只有自建的有 | **照做**：内置直接删、密钥留着，自建先问 | R534 |
| 删东西先问 | — | 逐处对过（网页搜索、状态、提醒、翻译服务、清空历史、截图历史、使用记录、翻译历史、停止和服务器同步、调小上限） | **已有** | — |

### 1.5 长列表、读盘

| mac | 是什么 | Windows 原来 | 怎么做 | R |
|---|---|---|---|---|
| `LaterSections:22-45` `AppAliasesPage:60` | 一个应用一行的表：首屏 12 行，之后每批 8 行 | 已分批，每批 40 行 | **照做**：数改成 mac 的；`LaterRows` 这套机制不适用 | R535 |
| `AppAliasesPage:98-110` | 排好再存，不每个字重排 | 只在建页时排一遍，筛选只换显隐 | **已有** | — |
| `LauncherTab:44 97-105 359` | 浏览器书签在后台读，没读完写「正在读取…」 | 就是这样 | **已有** | — |
| `LauncherTab:309` | 浏览器图标走启动器的缓存 | 只看本机几个安装目录 | **不用改** | — |
| `ReminderDetail:138-205` | 详情分四批建 | 首屏之外分三批，一批一组 | **已有** | — |
| —（顺着这条查出来的） | 应用文件夹、脚本文件夹在不在 | 在界面线程上问；断开的网络盘要卡十几秒 | **改了**：放到后台 | R535 |

### 1.6 关于页

| mac | 是什么 | Windows 原来 | 怎么做 | R |
|---|---|---|---|---|
| `AboutTab:155 262-273` | 七行出处收成「开源许可」一个链接 | 六行出处，三行带「许可」 | **照做** | R536 |
| `Resources/open-source-licenses.txt` | 随包一份，真用了的几家和许可原文 | 四份分开的文件 | **照做**，内容是 Windows 自己用到的 | R536 |
| `AboutTab:467-522` | 更新日志一版先出 10 条，「显示全部 N 条」再一批批补；收起再打开从头 | 展开时全建 | **照做** | R537 |

### 1.7 别的小改动

| mac | 是什么 | Windows 原来 | 怎么做 | R |
|---|---|---|---|---|
| `SettingsWindow:880-888` | 搜索框按 Enter 打开最上面那一条 | 只去第一个对上的页 | **照做**：先设置项，再页 | R538 |
| `MenuBarPage:211` | 主界面没添加的插件「添加…」直接到它的介绍页 | 停在插件列表 | **照做** | R538 |
| `ScreenshotTab:247` | 「截图里的快捷键…」落到那一组 | 只到快捷键页顶上 | **照做** | R538 |
| `PluginsPage:112` | 页底「脚本命令」直接到脚本命令那一页 | 到启动器页 | **照做** | R538 |
| `SettingsIndex:978 2083` | 「录屏上传、视频链接」「放大镜标注、局部放大、聚光灯、打码」搜得到 | 没有 | **照做** | R538 |
| `ExternalNoticesPage` `Shell/LogWindow:196` | 「拷贝」点了换成「已拷贝」 | 没有反应 | **照做** | R539 |
| `SettingsIndex:1324-1346` `SettingsSubpage` `DockPreviewTab` `DockPreviewWindowsPage` | 程序坞预览的四行和子页 | — | **不适用** | — |
| `MenuBarTidyTab` `TrackpadGesturesTab` `LaunchpadHiddenPage` | 整页 | — | **不适用** | — |
| `RecordTab` `SettingsIndex:1077`、`ScreenshotTab` 的说明、`ShortcutsSheet:331 573 771`、`WindowSwitcherPage` `ExcludedAppsSection`、`FinderMenuTab` `FinderMenuPreview` | 新行和说明 | — | **归别的块**，见 §3.9 | — |

## 2. 替用户定的

1. **录着快捷键时点侧栏，先停录再换页**（原来点了没反应）。
2. **手指按列表行时只闪一下**：松没松开看的是鼠标键，触屏上一碰就开始淡。点得到，只是不会一直深到抬手。
3. **新状态、空的网页搜索在关窗时也算离开**，再打开是列表。
4. **翻译服务改回原来的值，收掉的结果不会回来**，要再测一次（mac 同）。
5. **应用文件夹先按扩展名猜着写「单个程序 / 文件夹」**，后台看完再改成「找不到」，不写「正在检查」。
6. **许可文件里只列有原文的和 VC++ 运行库那一段说明**；没有原文的不凭记忆写，见 §3.9 第 1 条。

## 3. 交接

**先编译。** 没有编译器，最可能断的地方：`SettingsUi.Press.cs`（`RegisterPropertyChangedCallback(ButtonBase.IsPressedProperty, …)`、`CreateCubicBezierEasingFunction` 的 `Vector2`）、
`.Details.cs` 的 `left == _detail`（元组和可空元组比）、`.LauncherApps.cs` `.Scripts.cs` 里的静态局部函数（参数和外面的变量同名，C# 8 起允许）。

- **R530 按下的样子**（`SettingsUi.Press.cs`）。底是行里 Grid 最底下的一块 `Border`，第一次按下才建，所以平时和原来一模一样。
  **核对**：① 按下的底比行里的东西大一圈（四周 6，列表行上下 4，蓝字 4），没有被分组框裁掉；② `PressText` 把 4 的内边距用负外边距收回去，看每处蓝字的位置和原来差没差一个像素；③ 高对比度下蓝字还有下划线；
  ④ 关着的行（变灰）按下不变深。**最可能不对的**：插件行的「添加」盖在整行按钮上，按钮右内边距跟着它的宽度走，名字长时看字有没有钻到「添加」下面。
- **R531 滚动位置、回最上层**（`.Pages.cs` `PopToRoot` `ScrollTarget`，`SettingsWindow.cs` `ShowPage`）。从插件的页回来那一次不分批，一次建全再滚。
  **核对**：插件页一次建全要多久（日志 `settings.build plugins ms=`）；别的入口（通知上的「打开设置」、托盘、公开网址）指明页时都落在最上层，指明某一行的照旧落到那一行。
- **R532 录快捷键点别处**（`SettingsWindow.cs` `WireRecorder` `StopRecordingAt` `ClearMessageAfterClick`）。三处录制框（快捷键页、鼠标按键、启动器命令表）现在是同一段代码。
  **核对**：录着、下面有橙字时，点再下面一行的开关，那一下要点成（橙字等松手才收）；点 ⓧ、「改给这个」不算点别处。
- **R533 空条**（`.Details.cs` `LeaveDetail`）。在 `BuildPage` 开头和关窗时看「右边摆着的是哪一条、现在还是不是它」。**核对**：新建后打一个字立刻按返回，那一条要留着（打的字先写掉再看空不空）。
- **R534 翻译服务详情**（`.Translate.cs` `Configuration` `AddDelete`）。配置带着密钥拼成一串，只在内存里比，不进日志。**核对**：测着的时候改密钥，转圈停了以后不出结果、也不打开启用。
- **R535 长列表、读盘**（`.LauncherApps.cs` `.Scripts.cs`）。**核对**：日志 `settings.apps-rows first=` 比原来小；加一个断开的网络盘上的文件夹再打开这两页，不卡。
- **R536 开源许可**（`Resources/open-source-licenses.txt`、`.About.cs` `LicensesLink`、`KittyTools.csproj`）。五段：Fluent Emoji（MIT）、Rectangle（MIT）、PP-OCRv6（Apache-2.0）、ONNX Runtime（MIT）、VC++ 运行库（说明）。
  四段许可原文是从仓库里原来的文件逐字搬的，用脚本断言过旧文件里的许可正文是新文件的子串；`Ocr\onnxruntime-ThirdPartyNotices.txt` 原样留着。`Resources/StatusEmoji/LICENSE.txt` 还在仓库里（表情包的脚本要拷它），不再进发布包。
  删掉的：Noty（便签只借了思路，同 mac）、KeepingYouAwake、Mos（同）。**核对**：发布目录里有这个文件（缺了 `VerifyOcrInPublish` 会报错），点链接用记事本打开、中文不乱。
- **R537 更新日志分批**（`SettingsWindow.cs` `ChangelogBatch`）。**核对**：点「显示全部」时焦点和滚动位置不跳。
- **R538 直达和搜索**（`.Home.cs` `.Plugins.cs` `SettingsWindow.cs`、`Core/SettingsIndex.cs`）。搜索词只补了两行，英文 mac 表里已经是新的。
- **R539 「已拷贝」**（`SettingsUi.CopyButton`，日志窗口、外部提示页在用）。1.2 秒换回；没拷成（没选中行、剪贴板被占）不换。

### 3.9 给别的块

1. **给主会话**：原来就没列、仓库里也没有许可原文的随包组件——.NET 运行时（Native AOT 编进 exe）、Windows App SDK、Win2D、CsWin32 生成的代码。要补就在 Windows 上从 NuGet 包里拿原文加进 `open-source-licenses.txt`，别凭记忆写。
   `EverythingIpc.cs` 只照它 SDK 的结构和常量，没抄代码，没列。
2. **给 panels**：「拷贝」→「已拷贝」放在 `SettingsUi.CopyButton`（mac 在 `Shell/CopyButton.swift`）。面板里也要的话挪进 `Shell/Ui/`，两处调用改个名字就行；两块都写了一份时留一份。
3. **给 shot**：速查表截图那几行（局部放大、「标注工具」不再写「十种」）没动，`L10nTable.Kept.cs` 里「十种标注工具…」两句跟着你们删；截图页「悬停时识别」的说明也没动。
4. **给 rec**：`record.gifSize` 那一行和它的搜索词、上传说明里「录屏也能传」两句没加；`screenshot.uploadService` 的搜索词我补了。
5. **给 island**：速查表切换窗口那一组的新动作、`WindowSwitcherPage`、`ExcludedAppsSection` 没动。
6. **给 explorer**：`FinderMenuTab` `FinderMenuPreview` 没动；它们的行要能点进去就用 `SettingsUi.Card(onClick:)` 或 `PushRow`，按下的样子自动带上，蓝字用 `SettingsUi.PressText`。
7. **给新加设置行的各块**：`HyperlinkButton` 建好、放进界面之前调一次 `SettingsUi.PressText`，别自己给 `Padding`；录制框用 `WireRecorder`。

## 4. 手测（5695–5722，都**没测**）

按下的样子

5695. ★ 设置里按住一条推进行（「权限」「高级…」）不放 → 整行的底当场变深；松开淡掉并推进。指针只停着不变色。
5696. ★ 按住提醒、翻译服务、网页搜索、状态屏列表里的一行 → 同样变深；按在行里的开关上，行不变深。
5697. 按住行里的蓝字（「去打开」「恢复默认」「停止同步」）→ 字底下深一块；每处蓝字的位置和 0.8.1 一样。
5698. 按住一行拖出去再松开 → 底淡掉，不推进。键盘按住空格 → 也变深。
5699. 插件页：没添加的一行，点名字、说明、›、贴着卡片边的空白都进介绍页；上下两行之间没有点了没反应的缝；点「添加」只添加。名字长的那几行（英文界面）字不钻到「添加」下面。
5700. 深色、高对比度各看一遍 5695 和 5697。

位置

5701. ★ 插件页往下滚到一半，点进一个已添加的插件，按 ‹ → 停在原来的位置。
5702. 提醒多到要滚，点进下面一条再返回 → 停在原来的位置。
5703. ★ 推进着子页或详情时，点侧栏里当前这一页 → 回到它的最上层。
5704. ★ 打开一条提醒的详情，关掉设置，托盘「管理提醒…」→ 落在提醒列表，不是那条的详情。

录快捷键

5705. ★ 快捷键页点一个录制框，再点说明文字或空白 → 不录了，原来的键还在；接着在搜索框里打字，字进得去。
5706. ★ 录着时按一个用不了的组合（出橙字），再点下面一行的开关 → 一下就拨动，橙字随后收起。
5707. 录着时点侧栏别的页 → 换过去，回来键没变。切到别的程序、关掉设置窗 → 同样不录了。
5708. 录着时撞了键，点「改给这个」→ 换过来；录着时再点一下录制框 → 不录了。启动器命令表、鼠标按键各试一遍。

新建、翻译服务

5709. ★ 网页搜索「+」新建一条，什么都不填就返回 → 列表里没有它；填了名称再返回 → 留着。
5710. ★ 状态屏「+」› 新状态，什么都不改就返回 → 没有它；改了标题 → 留着。新建后直接关窗再打开 → 也没有。
5711. ★ 翻译服务测试通过后改密钥或地址 → 结果收掉；只拨「启用」→ 结果还在。
5712. 点「测试」后马上改密钥 → 转圈停了不出结果，也不打开启用。
5713. 内置的服务（如 Google）详情最底下「删除」→ 回到列表、没有了，「+」里能加回来、密钥还在；自建的先问。

列表、关于页

5714. 启动器 › 应用：几百个应用，打开这一页不卡，行一批批补满；马上打字筛选，后补的行也筛得对。
5715. 应用文件夹、脚本文件夹里加一个断开的网络盘上的 → 打开页面不卡，过一会儿写「找不到」。
5716. ★ 关于页底下只有「开源许可」一个链接，点了打开文本文件：五段都在，中文不乱。
5717. 更新日志展开一版：先出 10 条和「显示全部 N 条」，点了补全；收起再打开又是 10 条。

别的

5718. 设置里搜「录屏上传」「局部放大」→ 搜得到；按 Enter 打开最上面那一条并描一圈。
5719. 主界面设置里没添加的插件点「添加…」→ 到它的介绍页。截图页「截图里的快捷键…」→ 落到那一组。
5720. 插件页底下「脚本命令」→ 到启动器的脚本命令那一页，‹ 能回启动器页。
5721. 日志窗口选几行点「拷贝」→ 变成「已拷贝」，一秒多后换回；外部提示页的「拷贝」同样。
5722. 网页搜索「+」新建一条，只填标题，关掉设置窗再打开 → 还停在这一条；把标题删掉、按 ‹ → 空的那条没留下。

## 5. 更新日志

```json
[
  ["设置", "ui", "设置里能点的行和文字，按下时当场变深，看得出点到了", "Rows and links in Settings now darken the moment you press them"],
  ["设置", "fix", "从插件的设置返回时停在原来的位置；点侧栏里当前那一页，回到这一页的最上层；从托盘打开提醒列表，不再落在上次看的那一条里", "Going back from a plugin’s settings keeps your place, clicking the current page in the sidebar returns to its top level, and opening reminders from the tray shows the list instead of the last one you viewed"],
  ["快捷键", "fix", "录快捷键时点了别处就不录了，原来的键还在，不会再把接着打的字吞掉", "Clicking elsewhere while recording a shortcut now cancels it and keeps the old one, so what you type next is no longer swallowed"],
  ["设置", "fix", "新建了网页搜索、快捷链接或状态，什么都没填就返回，不再留下一条空的", "Creating a web search, quick link, or status and leaving it untouched no longer leaves an empty item behind"],
  ["翻译", "fix", "翻译服务测试过后又改了地址或密钥，旧的测试结果会收掉；内置的服务也能在详情里删除了", "Changing a translation service’s address or key now clears the old test result, and built-in services can be removed from their detail page"],
  ["设置", "perf", "应用多、更新日志长时，打开设置页更快；加过的文件夹在断开的网络盘上时不再卡住", "Settings pages with many apps or long release notes open faster, and folders on a disconnected network drive no longer freeze them"],
  ["关于", "ui", "页底的几行出处收成一个「开源许可」链接，点开是用到的开源代码和许可全文", "The credits at the bottom of About are now a single Open Source Licenses link with the full license texts"],
  ["设置", "ui", "设置里搜索时按 Enter 打开最上面那一条；「拷贝」点了会变成「已拷贝」", "Press Enter in Settings search to open the top result, and Copy buttons now show “Copied”"]
]
```

## 6. `MAC-DIFF.md` 要加 / 要删的

要加（「设置窗 › 外壳和共用件的长期例外」）：

- **「开源许可」里列的不一样**：Windows 多了识字用的 PP-OCRv6、ONNX Runtime 和 VC++ 运行库，没有触控板手势改写自的那一家（没有这个功能）。
- **手指按列表行时底只闪一下**（mac 没有触屏）：松没松开看的是鼠标键。
- **录快捷键点了别处当场就停**，只有下面那句橙字等松手才收（mac 是整个等松手再停）：看着一样。

要删：没有（原来没写过关于页的出处）。
