# Kitty Tools Windows 版：第五十三版方案（设置窗跟上 mac 0.12.0：换页瞬时、演示删掉、重新归类）

2026-12-23。`PLAN-v47.md` 的「settings」块：mac 更新日志 0.12.0 第 30 32 33 34 36 39 40 44 条，加两条旧账（提示停多久是下拉、「快捷键 ›」描组标题）；
再把整扇设置窗——外壳、共用件、每一页、每一行的先后、控件、说明——对着 `f50c5fbe` 整个过了一遍。欢迎引导、插件页和介绍页、主界面设置归 calm 块，这里只做给它们用的共用件。

**2026-12-25 在 Windows 上编过、单测全过、核过一遍**，改了什么、哪些没测在 `REVIEW.md`「PLAN-v47」的核验结果；下面是当时写的：
**状态：审查方在 Mac 上写的，一行没编译、没跑单测、没上机。** 分支 `claude/win-v47-settings`（从 `claude/win-v47` `d20f762e` 切），代码十六个提交：
`1e73f344` 外壳（换页瞬时、演示删掉、「+ −」挪到标题右边）、`970ce3cc` 通用 / 剪贴板 / 启动器、`73f519d8` 翻译 / 截图 / 提醒 / 便签 / 快捷键等页重排、`53734baf` 恢复默认的撤销和自检、
`cd956c5e` 搜索和单测、`a402aedf` 清掉演示留下的英文、`414ae05a` 各页逐行对、`281a0405` 图标格子和字号、`aa48c04f` 三处小的、`087c81d6` 设置窗真的关掉时退订、
`fc951286` 搜到的那一行描边、`3270a8ff` 「+」的菜单往左展开、`d0f868ed` 授权和登录开关跟着实际的走、`b977cd8e` 系统「启动」里关着时说一声、`decadc5f` 程序名单现读再改、
`c5ce6d51` 设置窗真的关掉时连正看着的那一页挂的计时和监听一起停；规格是 `b344cbb8`，本页另外提交。
`d0f868ed` `b977cd8e` `decadc5f` 是照别的块的复查（共用笔记 `v47-review-calm-others.md`、`v47-review-windows.md`、`v47-review-upload.md` 里归设置窗的那几条，逐条对过 mac）补的；`c5ce6d51` 是照主会话的四封来信再逐条对一遍时补的，来信里每一条做没做写在 §3 最后。
没有 .NET，另写小脚本查过这一版改的 `.cs`：同名变量、缺 `using`、两个命名空间都有的类型名、参数个数和具名参数、类型上有没有这个成员、静态方法里用实例成员、没人读的私有字段、删掉的方法还有没有人叫。
类型转换、可空、XAML 运行时的问题这样查不出来，**照旧先编译**。新的纯函数单测在 `KittyTools.Tests/SettingsPickTests.cs`、`SettingsIndexTests.cs`、`SettingsResetTests.cs`、`SettingsSearchTests.cs`
（注明「照 mac」「期望值照 mac」的别改，对不上改代码）。REVIEW 号 R289–R296，手测 3770–3829。

- **对照的 mac**：`94721df2` `8eedc243` `133df107` `e4cfb782` `3794d005` `dba10978`（换页、分批、留着的页）、`bd0158eb` `af6bd09e`（页头、返回钮）、`5a508ff6`（「+ −」）、`fc02143b`（ⓘ）、`c0f00f8d` `a39c6872` `6fd9206d`（强调色）、
  `28fd0057` `57c840bc`（删演示）、`d277d0d0`（26 个选项）、`ff632755`（恢复默认，0.11.0）、`e73601de`（截图页）、`55c4f8d8`（翻译服务）、`6c7b45d7`（快捷键分类）、`d46bb93a` `19290123`（颜色、字号、说一次），
  现在的样子以 `f50c5fbe` 为准。逐条的数、文案、期望值抄在 `reference/mac-0.12/d-settings.md`（下面简称「规格」）。
- **对照的 Windows**：`claude/win-v47`（0.6.0 + 共用底子）。路径相对 `windows/`。

## 1. 逐条对照

| # | mac（提交） | Windows 原来 | 怎么做 | 规模 | 交接 |
|---|---|---|---|---|---|
| S1 | **点侧栏，选中块先跟手**（`94721df2`，日志 30）：点下去这一帧只挪选中块，16 ms 后才换右边的页；连着点只换最后那一页；「上次停在哪一页」不在换页时写偏好，关窗、失去前台、退出时才写 | 点下去当场建整页，选中块和新页同一帧出来；每次换页都存一遍设置（热键、各功能的开关都要跟着查一遍） | **照做**。规则在 Core `SettingsPick`（照抄 mac 单测），窗口那边一个 16 ms 的计时；↑↓ 走同一条路 | 中 | R289 |
| S2 | **换页、推进、返回瞬时**（`8eedc243` `133df107`，日志 32）：去掉 0.12 s 淡入和从右边滑进来的那段；返回停在原来滚到的地方 | 换页淡入 0.12 s，推进从右边 12 滑入；返回回到顶上 | **照做**，两段动画整个删掉；推进前滚到哪记着，一层一层退回去 | 小 | R289 |
| S3 | **长页先出第一屏，两页切走不重建**（`e4cfb782` `3794d005` `dba10978`，日志 30）：剪贴板、快捷键、访达右键、提醒详情、命令表分批建；剪贴板、快捷键切走留 30 秒，切回来原样、停在原来的位置 | 一次把整页建完，换页必重建、回到顶上 | **照做，做法换成 WinUI 的**：新文件 `SettingsWindow.Pages.cs`，一页连同它登记的东西打成一份；切走的那份从可视树上摘下来放着，**设置存过一次就丢**（控件是照当时的值建的，不是绑定） | 中 | R289 |
| S4 | **页头不重复标题，根页没有返回钮**（`bd0158eb` `af6bd09e`，日志 34）：页名只在工具栏，页头剩一句说明 + 总开关，两样都没有就整个不画；子页、详情页只剩一句状态，只有「这一项自己的图」才画 40 的图标 | 页头 = 40 色块 + 18 号标题 + 13 号一句 + 总开关，页名写两遍；「‹」常驻、根页灰着 | **照做**：`SettingsUi.PageLine`；根页「‹」不占地方，页名和正文同一条左边线（20） | 小 | R290 |
| S5 | **ⓘ 平时藏着**（`fc02143b`，日志 39）：指针停在那一行、或组标题整条宽的任何地方才露，位置照占、不淡入 | 一直露着；功能关着时点不开 | **照做**；mac 靠「键盘导航」总开关露出来的那半，换成焦点走到哪个露哪个，讲述人开着时全露；关着的功能里照样点得开 | 小 | R290 |
| S6 | **「+ −」挪到组标题右边**（`5a508ff6`，日志 33）：点一行就进去的列表没有「−」；空列表时「+」也在 | 列表下面单独一条；四张推进详情的表也有「−」；空着时没有「+」 | **照做**，十张列表：提醒、状态、翻译服务、网页搜索只有「+」（网页搜索整页是列表，「+」在页头行尾）；六张名单「+ −」并排 | 中 | R290 |
| S7 | **分段的选中段是强调色**（`c0f00f8d`，日志 44） | 选中段是中性的浅底（macOS 15 的样子）；开关、单选、主按钮本来就跟着强调色当场变 | **照做**：填充和字都取强调色那一对 | 小 | R290 |
| S8 | **缩略图、整行大卡、图标格子、行距、字号颜色**（`ThumbnailRow.swift`、`d46bb93a` `19290123`） | 状态屏的样式和电源、提醒方式、截图翻译、便签大小是下拉，窗口截图带阴影是开关；图标格子是 40 见方的系统按钮；几处行距和字号写死 | **照做**：前两样换成整行大卡，其余换成小缩略图；格子 28 见方、一行 7 个；字号都走六档 | 中 | R290 |
| S9 | **演示全删**（`28fd0057` `57c840bc`，日志 36）：页头预览、停在行上演、插件页舞台、ⓘ 里的小舞台都删，静态缩略图、声音试听、探头猫留着 | `SettingsPreview.cs` 1261 行（六页的预览 + 挤压弹开那块）、`DemoStage.cs` 1281 行（平滑滚动、App 快捷键、片段的舞台） | **照删**：两个文件整个删，调用、自检、逐帧录像、英文一起清掉。mac 的 `PLAN.md` 写「Windows 不删（本来没有演示）」，和事实不符（Windows 0.6.0 有，PLAN-v44） | 中 | R291 |
| S10 | **截图页重新归类**（`e73601de`，日志 34）：去处 ｜ 拷贝与保存 ｜ 框选与截取 ›、截图历史 › ｜ 按键一行两个入口；「高级…」只剩一年改一次的 | 第一页一整组八行，其余十四行全在「高级…」一长条里 | **照做**：四组 +「框选与截取 ›」子页（10 行）+「高级…」5 行；行尾写「圆角 12 点 · 工具栏靠右」 | 中 | R292 |
| S11 | **翻译服务收成一行**（`55c4f8d8`，日志 34）：行尾写开着的服务名，缺配置时橙字 | 整张列表在页中间，把后面的行都挤到下面 | **照做**：推进子页，服务详情再深一层；行尾那句在 Core `SettingsSummary.Services`（照抄 mac 单测） | 中 | R293 |
| S12 | **其余各页逐行对**：通用、剪贴板、启动器、录制、便签、提醒、状态屏、保持唤醒、睡眠关蓝牙、平滑滚动、App 快捷键、资源管理器右键、关于、其他 App 的提示 | 先后、控件、说明零零碎碎有几十处不一样 | **照 mac 改**，Windows 独有的行留着；逐行在 §7.2，差在哪、为什么都写了 | 中 | R293 |
| S13 | **少 26 个选项**（`d277d0d0`，日志 40）：没改过的人看不到、搜不到，效果是默认值；改过的照旧在 | 这 26 个 Windows 只有 6 个，都在页面上 | **照做**：名单一份在 Core `SettingsIndex.Retired`，页面、设置搜索、启动器搜设置看同一条 | 小 | R294 |
| S14 | **「恢复默认」只恢复真改过的，撤销不盖之后又改的**（`ff632755`） | 恢复的那半已经对；撤销是整份写回，会盖掉恢复之后又改的；按钮亮不亮只在建页时算一次 | **补上**：`SettingsReset.Undoable`；这一页里拨了什么，按钮当场跟着亮、灰 | 小 | R295 |
| S15 | **快捷键页分四类**（`6c7b45d7`）：文字与搜索 / 截图与录制 / 插件 / 通用 | 一页到底十几组 | **照做**：分法和设置侧栏同一份（Core `HotKeyKinds`） | 中 | R295 |
| S16 | **两条旧账**：提示停多久是下拉；从功能页的「快捷键 ›」过去描**组标题** | 分段；描的是主快捷键那一行 | **照做**；那一组没有标题（登记不到）时退回描那一行 | 小 | R295 |
| S17 | **搜索、单测、自检跟上新结构**；搜到的那一行描一圈（往外 6、圆角 10、0.3 s 淡进淡出） | 页的搜索词比 mac 少一半；打一个页的全名不一定先落到它；描的是整张卡的边、直角、一下子出一下子没，边线变粗把行里的字挤动 1 | 页名一字不差排第一；页和行的搜索词照 mac 补齐（mac 独有的不加）；那一圈盖在行里，淡进淡出；`SettingsProbe`、`UiSnapshotProbe`、逐帧录像改到新结构 | 小 | R296 |
| S18 | **设置窗真的关掉时退订**（不是 mac 的，log 块读代码看到的） | 空闲回收时设置窗真的关掉，但它挂在九个一直活着的事件和一个静态委托上，关掉的那扇连同整棵页面一直放不掉，每回收一次多留一扇；正看着的那一页挂的计时、监听也没人停 | **修掉**：构造时订的那几处，旁边写退订；每次建页都挂一份的，都放进换页时停的那张表（`_pageStops`），关窗时也跑一遍 | 小 | R289 |
| S19 | **授权、登录项、名单跟着实际的走**（`GeneralTab.swift` `PluginsPage.swift` `ClipboardTab.swift` `chooseApps`）：回到设置窗就重查；登录开关看系统里实际的登录项，要用户允许时多一行；名单每次现读再改，同步换了就跟上；选 App 的框按钮上写这张名单干什么、能多选；右键「删除」是红的 | 登录开关读记着的那个设置，便携版没设开机启动也显示开着；蓝牙的授权只在重进那一页时查；同步换了名单以后再加、删的会丢；框里的按钮写「打开」，一次选一个；四张列表右键的「删除」不红 | **照做** | 小 | R293 |

**对过、本来就一样的**（不改）：
- 行、推进行、侧栏行指上去不铺底（mac 12-20 加过一层、12-21 又删了，照 `f50c5fbe` 是没有）。
- 窗口 780 × 600、最小 700 × 460（中间加宽到右侧窗格又删了，默认没变）；工具栏一直 48 高，换页不跳。
- 功能页、同步页、备份与导出导入页的行和先后；导出 / 导入表单（mac 删掉的那条示意 Windows 本来没有）。
- 换强调色时开关、单选、复选框、主按钮、开着的「高级…」表单当场跟着变（`Theme.ApplyAccent`）。
- 搜索最多列 12 条、标题先于搜索词、这会儿页面上没有的行不列。
- 关于页的先后（只有更新日志时间线的圆点、「当前版本」那块跟强调色，和字号两样改了）。

**不跟 / 做不到的**（§6 写进 `MAC-DIFF.md`）：
- 26 个选项里另外 20 个：Windows 没有那些功能（刘海岛 12、菜单栏收纳 4、切换窗口 3——windows 块照删掉以后的样子做、搜索快捷指令 1）。
- 触控板触感、程序坞图标、空闲时释放识字模型、系统词典、系统翻译、安全输入那句和「输密码时加按 ⌃」：只在 macOS 上成立。HEVC 编码、触控板手势、键位映射、转文字：用户定过不跟。
- 专注模式「按模式另选」「打开专注模式设置…」：Windows 没有按模式的公开接口，这一组是「开会、通话时」。
- 「键盘导航」总开关、分段的选中段在后台退成灰：WinUI 没有对应的东西（换法见 §2 第 5、6 条）。
- 名单里过长的名字从中间截断：WinUI 的文字只能截尾巴。
- 选程序的框里那句说明（「选择的 App 里复制的内容不进剪贴板历史」）：Windows 的选文件框没有地方写。

## 2. 替用户定的

brief 里没给、mac 也没有现成答案的，选了最稳的一种。用户没点头，核验时他可以改：

1. **快捷键页记住上次选的那一类**，直到设置窗关掉（mac 每次进来回到「文字与搜索」）：Windows 这一页切走会重建，回来跳回第一类会找不到刚才看的那一行。
2. **「截图里的快捷键…」落到「截图与录制」那一类**的头上，不滚到「截图时」两组：那一类头两组就是截图和录制的全局键，「截图时」紧跟在下面，一屏看得到。
3. **切走放着的页，设置存过一次就丢**：mac 的页是绑定，切回来自己就是新值；Windows 的控件是照当时的值建的，原样挂回来会显示旧值。代价是在别的页拨过开关再回来要重建一次。
4. **分批的批比 mac 小**（剪贴板往下分两批、右键菜单 4 项 / 其余 / 页尾）：WinUI 建控件比 SwiftUI 慢，一批太大那一下还是会卡。同一处重建、返回、搜索落到某一行、开着讲述人、窗口不在前台时一次建全。
5. **ⓘ 靠键盘走到哪个露哪个**，讲述人开着时全露：Windows 没有「键盘导航」那种总开关，Tab 本来就走得到按钮。
6. **分段的选中段在后台不退成灰**：WinUI 的 ToggleButton 不分窗口在不在前台，要做得给每个分段挂窗口的监听，不值。
7. **根页的标题左边距是 20**，和正文的框对齐；有返回钮时「‹」占 12 起、名字跟在后面（跟 mac 一样会挪一下，工具栏高度不变）。
8. **试听钮点一下只换强调色、不放大**：Windows 全 App 原来不做「从小放到大」；calm 块把那条规矩改了（`Motion.Zoom`），并完以后补上（§3「并的时候」）。
9. **提醒的说明不再写死「底部」**：提示能放在屏幕顶部或底部，写成「和其他提示一样」这种两边都对的说法。
10. **举的例子换成 Windows 有的**：通用页「插件 ›」没添加时举的例子写「便签、提醒、保持唤醒」（mac 写刘海岛）。
11. **窗口截图带阴影的 ⓘ 重写了一句**：从开关换成两张缩略图以后，原来「开着时……」的说法对不上，写成「单独抓那一扇窗口，被别的窗口挡住的部分也截得到；选区拖动过、选了不带阴影时按「截图圆角」裁。」
12. **麦克风在系统里关着算「缺 1 项」**（mac 不算麦克风：它是用到时才问，新装的人没问过）：Windows 没有「还没问过」这一档，关着就是用户在系统里关的，录屏、录音带不上声音。
13. **「抢先体验」那句照旧**「先收到还没正式发布的版本」：Windows 有没有测试版频道是 log 块定的，它改成了「先收到测试版，一天可能有好几版」，并的时候取它的。
14. **mac 独有的搜索词不加**（触控板触感、完全磁盘访问、Safari、⌘ 这些）：搜到了也没有那一行。
15. **名单的「+」菜单里「正在运行的程序」照旧在建这张名单的那一刻查**（要枚举进程，几十毫秒）：剪贴板页上它在最后一批，第一屏已经出来了；改成点开菜单时才查要另写一条异步的路，等真机的 `settings.build-later` 说它慢再改。
16. **两行字的列表行还是 46 高、放不下时换行**（mac 36、截断）：Windows 的 14 / 12 号字两行要 40 上下，压到 36 会切字。
17. **图标格子指上去不变样**（mac 也没有悬停），选中圈只淡入。
18. **退订分两处写**：整扇窗口只订一次的，写在订的那一处旁边（`Closed += …`，input 块的鼠标按键已经是这个写法）；每次建页都挂一份的，放进原来就有的 `_pageStops`，换页、关窗都跑一遍。主会话提的「窗口里放一张关窗时要做的事的表」就用它，没有再加一张。
19. **「启动」里关没关，读的是没有公开文档的那一串字节**（注册表 `Explorer\StartupApproved\Run`，头一个字节是奇数就是关着，任务管理器写的也是它）：公开接口只管打包的应用。只读不写，认不出就当没关、那一行不出。
20. **详情页页头那一句变了，读屏不主动念**（mac 也不念，走到它才念）：原来挂着的 `LiveSetting` 从来没生效过，去掉了。要念的话在三处换字的地方（服务、提醒、状态的详情）调 `HudParts.Announce`，但边打字边念会很吵。

## 3. 交接（REVIEW「PLAN-v53」，审查方在 Mac 上写的，没编译）

**核验顺序**：R289 → R290 → R291 → R292 → R293 → R294 → R295 → R296。每条照 `AGENTS.md`「每一批的流程」和自查清单。
**设置项**：Shared +0、C 组 +0（这一版一个设置都没加、没改名）。**没有迁移**（`Settings.Version`、库都没动），没有新的 P/Invoke、热键号、依赖。
**先编译**：`SettingsWindow.cs` 改了一千多行、两个大文件整个删了，编译器报的多半是漏删的引用或可空；报「没有这个成员」时先查是不是别的块刚加的行还在用旧写法（本节最后「并的时候」第三段）。

### R289（S1 S2 S3 S18）点了就跟手，换页瞬时，长页先出第一屏
- 改了什么：新文件 `Settings/SettingsWindow.Pages.cs`（一页打成一份 `PageForm`、`SelectPage` `CommitPick` `BuildPage` `Later` `BuildLater` `LeavePage` `RestorePage` `RememberLastPage`）、`Core/SettingsPick.cs`、`Core/SettingsBatches.cs`；
  `SettingsWindow.cs`（失去前台、藏起来时记页；构造函数里订的几处旁边写退订）、`.Sidebar.cs`（选中块看 `_pick.Shown`）、`.Motion.cs`（两段换页动画删掉）、`Shell/ShellRuntime.cs`（退出时记页、存过设置调 `MarkStale`）；
  分批的调用在剪贴板、快捷键（`SettingsWindow.cs`）、`.ShotKeys.cs`、`.ExplorerMenu.cs`、`.LauncherCommands.cs`、`.Reminders.cs`；退订另有 `.ExplorerMenu.cs` `.KeepAwake.cs` `.SmoothScroll.cs` `.Scripts.cs`；
  `.Motion.cs` 的 `_pageStops`（换页时停的那张表）窗口真的关掉时也跑一遍，录制页看麦克风插拔的、`.LauncherApps.cs` 等扫描结果的、`.Reminders.cs` 和 `.KeepAwake.cs` 的计时都放在里面。
- 先核对：① 按住 ↑↓ 走过七八页，日志里只有最后停的那页有 `settings.build`；选中块一直跟手；
  ② 补后面几组时，前面那几个框的圆角、边线闪不闪（每补一批 `GroupCards` 重连一次），滚动条会短一下再变长，mac 也这样；
  ③ 放着的页摘下来再挂回去：同一个元素任何时候只有一个父级（挂两处会抛异常）——在剪贴板、快捷键、关于之间来回换二十遍；回到原来滚到的地方那一下看不看得见先在顶上再跳下去（`ChangeView` 要等排好，在 `ScrollTarget` 里等一次布局）；
  ④ 看三条日志的毫秒：`settings.build <页> ms= later=`、`settings.build-later <页> ms= left=`、`settings.restore <页>`。有哪一批超过 50 ms 就再拆一刀（`Later` 里挪一行就行），报给我一张表；
  ⑤ 设置窗只在真的关掉（空闲回收，`settings.released`）时退订：停在录制、提醒、保持唤醒各关一次，回收之后切一次保持唤醒、插拔一次蓝牙和麦克风、按一个全局热键，日志里没有「对象已释放」一类的错。
- 要你们做：编译、单测（`SettingsPickTests` 两条、`SettingsIndexTests.BatchesSpreadTheRest`）；`--settings-probe` 跑角色 a、b（换页、停在哪页、三级返回）；手测 3770–3779、3829。

### R290（S4–S8）页头、返回钮、ⓘ、「+ −」、分段、缩略图和图标格子
- 改了什么：`Settings/SettingsUi.cs`（`PageLine` `PageLineView` `InfoButton` `RevealsInfo` `Section` 的行尾、`Segmented` `SegmentLook` `EmptyList`）、`Thumbnails.cs`（`LargeRow` `Cells` `WrapWhenNarrow` 和六种新图：窗口阴影、截图翻译、便签大小、状态屏的样式和电源、提醒方式）、`EmojiChoice.cs` `AnimatedEmojiPicker.cs`（28 的格子）；
  `SettingsWindow.cs` 的 `PageHeader` `ListEditBar` `AddAppList` `ApplyGate`、`.Subpages.cs` `.Details.cs` `.Sidebar.cs`。
- 先核对：① 根页没有「‹」时标题栏左上角那一块拖得动窗口（藏起来那一下要把可点区域清掉，`UpdateTitleBarPassthrough`）；有「‹」时点得到；
  ② ⓘ 露出来时右边的控件不挪一像素；指针从行里移到 ⓘ 上、点开、再移走，不闪；功能关着（整页变灰）时照样点得开，别的控件点不动；
  ③ 讲述人：开着时 ⓘ 全露，念「「行名」的说明」；推进页的页头整块念成一个标题「名字，那一句」；
  ④ 分段换选中项时字色和底色一起换；换强调色以后还在这一页的分段跟着变（整页重建，不是监听）；
  ⑤ 缩略图、大图：Tab 走得到每一张，←→ 直接换，选中圈不和焦点框叠在一起糊掉；窗口收到最小宽时整排换到下一行仍靠右。
- 要你们做：编译；`KITTY_SNAPSHOT_ONLY=settings` 跑 `--ui-snapshots=<目录>` 全拍一遍，和 0.6.0 比：该少的是页头色块和标题、预览、列表下面那条，ⓘ 都不见了，别的不该挪；手测 3780–3789。

### R291（S9）演示全删
- 改了什么：删 `Settings/DemoStage.cs`、`Settings/SettingsPreview.cs`，各页的 `AddPreview` / `AddDemo` / `PreviewHover`、`App/UiSnapshotProbe.cs` `App/SettingsProbe.cs` `App/MotionScreenProbe.Settings.cs` 里拍它们的几段、只有它们用的英文；声音的「试听」换成行尾的喇叭钮（`SettingsUi.Audition`）。
- 先核对：① 全仓搜 `DemoStage` `SettingsPreview` `AddPreview` 没有残留；② 裁剪后的包小了多少（两个文件两千五百行，记一个数）；③ 静态的四样还在：译文字号卡、识字接换行的示例（四行字，跟着开关换）、状态屏的预览、右键菜单的预览。
- 要你们做：编译；手测 3790–3792。

### R292（S10）截图页重新归类
- 改了什么：`SettingsWindow.cs` 的 `BuildScreenshot` `BuildScreenshotCapture`（新）`BuildScreenshotAdvanced`；`Core/SettingsIndex.cs` 里截图那一段的位置和先后、`Core/SettingsSummary.cs` 的 `Capture`；`Thumbnails.WindowShadow`。
- 先核对：① 「框选与截取」和「高级…」两处「恢复默认」各管各的行（按 `SettingsIndex` 里放在哪算），圆角在前一处；② 圆角滑块一格 2 点、走一格存一次（同 mac），拖着时读数和页头那句跟着变；带不带阴影换了，圆角那句副标题当场换；
  ③ 选了晾衣绳而截图历史关着时那句橙字和「去打开」；④ 搜索、WhatsNew、`--settings-probe` 里写着 `screenshot.advanced` 的地方都跟着新位置。
- 要你们做：编译、单测（`SettingsIndexTests` 的 `Locations` `PushRowValues` `EveryItemIsAnchoredOnce`）；快照 `settings-screenshot` `settings-v28-screenshot-capture`；手测 3793–3799。

### R293（S11 S12 S19）翻译服务收成一行，其余各页逐行对
- 改了什么：`.Translate.cs`（`BuildTranslateServices` 子页、详情再深一层、`ServicesValue`）、`Core/SettingsSummary.cs` 的 `Services`；通用、启动器、录制、关于（`SettingsWindow.cs`），`.Reminders.cs` `.StatusScreen.cs` `.Notes.cs` `.KeepAwake.cs` `.SmoothScroll.cs` `.BluetoothSnooze.cs` `.AppShortcuts.cs` `.ExplorerMenu.cs` `.ExternalNotices.cs` `.Snippets.cs` `.LauncherApps.cs` `.LauncherCommands.cs` `.Scripts.cs` `.SyncServer.cs`；
  `Core/Reminder.cs`（两句说明不再写死「底部」）、`StatusScreen/StatusEmoji.cs`（格子里的静态图按 28 的格子画）；
  S19：`App/Autostart.cs`（`IsBlocked`）、`BluetoothSnooze/BluetoothSnoozeHost.cs`（真变了才通知）、`SettingsWindow.cs`（`LoginState` `PermissionMark` `AddAppList` `AddAppButton` `OnSyncChanged`）、`.BluetoothSnooze.cs`（`RecheckRadio` `RefreshRadioPage`）、`.HotKeyBlock.cs`、`.Pages.cs`（`ListReplaced`）、`SettingsUi.AddRowAction`。
- 先核对：① 服务详情里按「‹」、Alt + ←、鼠标后退键：详情 → 翻译服务 → 翻译 → 插件页或停住，一次一层；停在翻译服务子页时关窗再打开，还在那一页；
  ② 翻译服务「+」菜单里「AI 服务」是二级菜单，加完推进它的详情；拖动排序、右键删除、Delete 删完，行尾那句（回到翻译页）跟着变；
  ③ 状态屏、提醒的大卡上画的是这一条自己的图标（字都是横条，同 mac）：换图标时卡上当场换；提醒把说明清空，卡上那条提示少一道；「进入状态屏」那张一直是自带的「马上回来」（闹钟）；
  ④ 「开会、通话时」那一组的「现在」每 5 秒现读，换页、关窗以后停（`_pageStops`）；
  ⑤ `StartupApproved` 那一串字节在这台机器上是不是「关着 = 头一个字节是奇数」（`reg query` 看一眼，开、关各一次）；不是就把 `IsBlocked` 改对，读不准时让它一直返回 false（那一行不出）；
  ⑥ `FileOpenPicker.CommitButtonText` 写上以后框里按钮的字真的变了；多选几个 exe，名单一次全加上，页面只是接连重建几遍、不报错。
- 要你们做：编译、单测（`SettingsIndexTests.PushRowValues`）；快照 `settings-translate-services` `settings-translate-service` `settings-status-editor` `settings-reminder-editor`；手测 3800–3811。

### R294（S13）少的选项
- 改了什么：`Core/SettingsIndex.cs`（`Retired` `IsListed` `PageWordsById`）、`.Pages.cs`（`RetiredRow` `RecheckRetired` `IsChanged`）、`.Find.cs` 和 `Launcher/LauncherModel.cs`（搜设置看同一条）；六处调用在通用、翻译历史、屏幕边缘、状态屏。
- 先核对：① 拿一份 0.6.0 的 `settings.json`，六项各改成非默认值再升级：六行都在、都能改；② 刚改回默认的那一下不从手底下消失，换页回来才没有；③ 导出、同步、恢复默认里这六个键照旧。
- 要你们做：编译、单测（`RetiredRowsShowOnlyWhenChanged`）；手测 3812–3815。

### R295（S14 S15 S16）恢复默认的撤销，快捷键四类，两条旧账
- 改了什么：`Core/Sync/SettingsReset.cs`（`Undoable`）、`.Subpages.cs` 的 `ResetButton`、`.SmoothScroll.cs` 的那颗；`Core/HotKeyKinds.cs`、`SettingsWindow.cs` 的 `BuildHotKeys` `BuildHotKeyOptions` `ShowHotKeyKind` `OpenHotKey`、`.ShotKeys.cs`；`BuildNoticeRows` 的下拉。
- 先核对：① 撤销跨设置同步：恢复之后另一台改了同一项、同步过来，再点撤销不盖；② 正录着一个键时换不了类（先停下录制）；③ 四类里空的那一类不出（把便签、提醒这些插件全移除）；④ 从剪贴板、片段、启动器、翻译、截图、录制六页各点一次「快捷键 ›」：换到对的那一类，描的都是组标题。
- 要你们做：编译、单测（`SettingsResetTests.ResetRemovesOnlyChangedAndUndoSkipsLaterEdits`、`SettingsIndexTests.HotKeyKindsFollowTheSidebar`）；快照 `settings-hotkeys` 和 `settings-hotkeys-` 开头的四类；手测 3816–3822。

### R296（S17）搜索、单测、自检；和别的块合起来
- 改了什么：`Core/SettingsSearch.cs`（`PageFor` 页名一字不差的在前）、`Core/SettingsIndex.cs` 的搜索词、`L10nTable.Settings.cs`；`.Find.cs` 的 `Ring` `FadeRing`（描的那一圈盖在行里、淡进淡出）；五个单测文件；`App/SettingsProbe.cs`（一次建全、三级返回、新结构的几步）、`App/UiSnapshotProbe.cs`（`settings` 开头的都会开窗；新增 `settings-translate-services`、快捷键四类、`settings-v28-screenshot-capture`）、`MotionScreenProbe.Settings.cs`（换页、推进改成查「瞬时」，settings-03 到 06 四步删了）。
- 先核对：① 全量单测里 `L10nTests`（漏翻、多出来的）、`FontScaleTests`（`claude/win-v47` 上新加的：不许写死字号）、log 块的 `LogContentTests`（前缀都要登记过，我的都是 `settings.`）、`SettingsSyncTests` 的条数（我 +0，按别的块加起来的数）；② 英文界面把每一页拍一遍，看有没有断行、截字的；③ 描的那一圈是盖在行的 `Grid` 里的一块 `Border`（边距 −6）：看得见、不挤行里的东西，两秒后真的拿掉（连着搜两行、描着的时候换页，都不留下一圈）。
- 要你们做：全量单测、`--settings-probe` 六个角色（`KITTY_SETTINGS_PROBE_ROLE` = a b h l e x）、快照里 `settings` 开头的全部（中英、浅深各一遍）；手测 3823–3828。

### 并的时候（主会话）

我的分支最后并。下面是 2026-12-23 拿各块当时的分支头一块一块试并（`git merge-tree`，没真并）看到的；试的头：log `266a27cd`、clip `67059fc0`、launch `d0139db5`、shot `22a7f0c1`、upload `eea831ee`、camera `780b9b8a`、island `d2b62adf`、input `007224cf`、windows `5971c10e`、calm `3d5702e4`。底子 `claude/win-v47` 和 camera 没有冲突。

**一、别的块的新行挂在哪一页哪一组**（先后照 mac；「自己进」= 合并后就在那儿，不用动手）

| 块 | 行 | 挂在哪 | 怎么进 |
|---|---|---|---|
| log | 更多例子（折叠的四段） | 通用 › 其他 App 发来的提示 ›「怎么发」，例子下面 | 自己进 |
| log | 查看日志、导出诊断包… | 关于：四个链接下面一行（`LogLinks()`） | 自己进 |
| log | 出处小字 | 关于：更新日志时间线下面（`BuildIdeaCredits()`） | 自己进 |
| clip | 搜索框右边显示收藏和收藏夹 `clipboard.listTabs` | 剪贴板第一组，「面板位置」下面 | 自己进 |
| clip | 片段整页 | 变成插件的设置页：侧栏去掉，页底加「关于这个插件」 | 自己进 |
| launch | 搜索范围 › `launcher.fileScope` | 启动器「文件搜索」最后一行，推进 | 自己进；子页里「+ −」要挪（第三段第 1 条） |
| launch | 阿里云 | 翻译 › 翻译服务 ›「+」菜单「要填密钥」和它的详情 | 自己进 |
| shot | 识字 `screenshot.picksText` | 截图「拷贝与保存」，「截图拷贝为」下面 | 手摆：`AddPicksTextRow()` |
| shot | 叫出晾衣绳 `screenshot.clotheslineReveal` | 截图第一组，「截完图放哪」和那句橙字下面，选了晾衣绳才露 | 自己进；「截完图放哪」的回调要补两句（第二段第 3 条） |
| shot | 叫出晾衣绳前停多久 `screenshot.clotheslineDelay` | 截图 › 高级「计时」，「延时截图倒数」下面 | 自己进 |
| upload | 上传 › 和子页三行 | 截图「框选与截取 ›、截图历史 ›」那一组的最后一行 | 手摆：`AddUploadRow()` |
| camera | 没有设置行 | — | — |
| island | 文件暂存 `general.capsuleShelf` | 通用「顶部胶囊」最后一行 | 手摆：`BuildShelfRow()` |
| input | 自动停：锁屏后停、电量低时停 | 保持唤醒，「这些 App 开着时」后面、「关于」前面 | 自己进 |
| input | 快速拨时滚得更远、左右滚动也平滑 | 平滑滚动「滚动」组，「滚动距离」下面 | 手摆（取它的那半） |
| input | 修饰键：按住 Alt 时、按住 Win 时 | 平滑滚动，「恢复默认」和「方向」之间 | 自己进 |
| input | 鼠标按键 › | 平滑滚动，「方向」下面单独一行 | 自己进 |
| input | 鼠标按键 `hotkeys.mouse` | 快捷键「通用」那一类，「面板里的按键」和「在这些应用里停用」之间 | 自己进 |
| windows | 窗口切换器、窗口布局两页（插件）和「外观与窗口 ›」 | 设置 › 插件「桌面」一组；两节快捷键在快捷键页「插件」那一类 | 自己进；名单和大卡要改（第三段第 2 条） |
| calm | 托盘 ›（原「主界面 ›」）：图标样式、左键点图标、按功能分组、常用 | 通用第一组，「插件 ›」下面 | 自己进 |
| calm | 插件页、介绍页、欢迎引导 | 归它，页头用 `PageHeader` / `SettingsUi.Header` | 自己进 |

**二、冲突怎么取**（按文件；没写的一律两边都留）

1. `Core/L10n/L10nTable.Kept.cs`（log、island、input、calm）：**两边删过的都删**，最后只剩还在用的；「普通鼠标的滚轮…」那句 input 换了新的（英文在 `L10nTable.Input.cs`），calm、我这边的都删。合完跑 `python3 windows/tools/l10n-mac.py --leaks`。
2. `Core/SettingsIndex.cs`：先后和位置取我的，把它们新加的行插进去，**它们那边老位置上的同名行删掉**（同一个 id 出两次，`IdsAreUniqueAndPagesKnown` 会红）。
   - log：`general.externalFormat` 的词取并集「网址,格式,例子,notify,url scheme,start,PowerShell,Claude Code,Codex,hooks,脚本,命令行」。
   - launch：`translate.services` 留 `"services"` 这个子页，词取它那串更长的（多了阿里云、阿里翻译、AccessKey…）；我的 `Retired` `IsListed` `PageWordsById` 要留下。
   - shot：`picksText` 在 `copyAs` 后面，`clotheslineReveal` 在 `placement` 后面，`clotheslineDelay` 在 `delay` 后面（位置写高级）；放大镜、工具栏位置、圆角、操作提示、保持原色、只冻结鼠标那块、悬停识别、钉图选字这八行它还留着老位置的，删掉。
   - upload：「传到哪」「截完自动上传」「链接拷贝成」三行接在 `screenshot.historyClear` 后面；它那半里跟着的 `screenshot.keys` `screenshot.editKeys` 是老位置，删掉。
   - input：四行接在 `smoothScroll.distance` 后面、`reverseVertical` 前面；`hotkeys.mouse`、`keepAwake.stopOnLock`、`keepAwake.lowBattery` 自己进。
3. `Settings/SettingsWindow.cs`
   - log，构造函数：我的三行都留（退订 `UpdateService.Changed`，订、退 `BluetoothSnoozeHost.Changed`）；它新订的两处（`RecordingHost.Changed`、`AudioHost.Changed`）是匿名函数、退不掉，换成一个局部函数再各订一次、在同一个 `Closed` 里各退一次：
     `void UpdateRowLater() => DispatcherQueue.TryEnqueue(RefreshUpdateRow);`。
   - log，关于页「抢先体验」：取它的「先收到测试版，一天可能有好几版」。
   - shot，截图页三处：取我的，再补四样：前面声明 `Border? clotheslineReveal = null;`（橙字那一行后面建它、收它的两句自己合得上）；「截完图放哪」的回调里存之前加 `settings.ClotheslineHintShown = true;`，存之后加 `if (clotheslineReveal is not null) { ShowClotheslineReveal(clotheslineReveal, placements[index]); Reveal(clotheslineReveal); }`；`AddPicksTextRow();` 加在「截图拷贝为」后面；「截完图放哪」的 ⓘ 取它的说法（「…它就出来（停在哪一段在下一行选）…」）。它那半里的 `PreviewHover` `RefreshPreview` 我这边删了，不要带回来。
   - upload：取我的，`AddUploadRow();` 加在「截图历史 ›」后面。
   - island：两边都留，先我的 `if (delayCard is not null) { … }`，再 `BuildShelfRow();`。
   - calm，`HideInsteadOfClosing`：先它的 `_closeOnboarding?.Invoke(false);`，再我那一整段。
   - windows，`BuildHotKeys`：取我的；它那半里只有听 `hotKeys.Reregistered` 的那一段要留（放大镜开了、关了，窗口布局那几行下面的话当场换），接在我的 `switch (_hotKeyKind) { … }` 后面。
     条件前面加 `_hotKeyKind == HotKeyKind.Plugins &&`（这一节在「插件」那一类），`Yielded()` 原样，最后订和退的两句换成下面这样——这一页切走后先放着 30 秒，走的时候停听，回来要补读一遍、接着听：

     ```csharp
     void Listen()
     {
         Yielded();
         hotKeys.Reregistered += Yielded;
         _pageStops.Add(() => hotKeys.Reregistered -= Yielded);
     }

     Listen();
     _page.Returns.Add(Listen);
     ```

     跟着的 `BuildShotKeys();` 往下是老结构（我这边在 `BuildHotKeyOptions` 里），不要。它改的 `HotKeyRow` `RestoreHotKey` `SetHotKeyMessage` 和少一个参数的 `RebuildKeepingRecorder` 自己合得上。
4. `Settings/SettingsWindow.Subpages.cs`（launch、windows）：取我的，`SubpageLook` 里加两行：`("launcher", FileScopeSub) => Glyphs.Drive,`、`("windowSwitcher", "windows") => Glyphs.WindowStack,`；它们改过的旧 `AddSubpageTitle` 不要（我这边删了）。
5. `Settings/SettingsWindow.SmoothScroll.cs`（input，三处）：第一处取它的（两个开关）；第二处取它的（「方向」的 ⓘ 和「打开后滚轮的方向反过来…」）；第三处留我的 `AddAppList("smoothScroll.excluded", …)`（它方案里抄的是旧写法，少两个参数，以我这边的为准），ⓘ 换成它的「指针在列表里的程序上时不平滑…」那段。
6. `Settings/SettingsWindow.Snippets.cs`（clip）：只撞一行注释，取我的前半句（名单的「+ −」在标题右边），「片段关着时变灰」它删了，照它的。
7. `Settings/ShortcutsSheet.cs`（clip、input、windows）：我把 `Family(page)` 删了、色块走 `KindTile.Create(tag, glyph, 20)`，三块都还留着旧的 `Family`，删掉；取 clip 的 `TitleShown(title)` 和 `Groups()`，取 input 的 `GlobalPresses`。
8. `Settings/Thumbnails.cs`（windows）：`Row` 和 `LargeRow` 取我的（它自己加的 `fill`、`LargeHeight` 不要），别的都留。
9. `Shell/ShellRuntime.cs`（island）：`_finished = true;` 后面两边都留：我的 `RememberLastPage()` 那几行，它的 `ReminderCenter.RememberCounting();`。
10. `App/UiSnapshotProbe.cs`（input、windows、shot）：`await ShootInputPagesAsync(…)`、`await ShootWindowPagesAsync(…)` 都留，注释取我的（没有舞台了）；shot 撞的是开头那句「要不要开设置窗」，取我的（`settings` 开头的都开，它的 `settings-shot` 也算），它拍截图页的那一句自己合得上。
11. `KittyTools.Tests`：`SettingsIndexTests` 的子页名单取我的、加上 `("windowSwitcher", "windows")`；launch、upload 没往里加，顺手补 `("launcher", "fileScope")` `("screenshot", "upload")`；`SettingsDiscoverabilityTests` 两边都留。

**三、文本合得上、还要改的**

1. launch `Settings/SettingsWindow.FileScope.cs`：编得过，但「+ −」还在名单下面。把建 `add` 的那几行挪到 `Section` 前面，`ListEditBar(listName, add, T("移除所选的文件夹"))` 传给 `Section` 的第四个参数，删掉后面那句 `_content.Children.Add(ListEditBar(…))`；行里那块选中底换成 `AddPickedMark(row)`。
2. windows `Settings/SettingsWindow.WindowSwitcher.cs`：**编不过**（`BuildExcludedApps`、`Thumbnails.Row` 的 `fill` 我这边没有）。「不列这些程序」那两句换成
   `AddAppList("windowSwitcher.excluded", T("不列这些程序"), T("比如虚拟机、远程桌面：它们的窗口不出现在切换器里。"), () => settings.SwitcherExcludedApps, "windowSwitcher", T("没有不列的程序"), T("不列"));`，原来页脚那句就进了 ⓘ（同步换了名单会丢、框里没有按钮字这两条复查，换成它就都好了）；「样式」那一行换成 `Thumbnails.LargeRow(…, (index, _) => SwitcherSketch.Look((SwitcherLook)index), …, out _)`，`Pictures` 去掉 `fill`。`Retitle()` 可以不要，页头改用收 `Func` 的那个 `AddSubpageHeader`，设置一存自己换。
3. upload `Settings/SettingsWindow.Upload.cs`：编得过。页头那一句现在是找到那行字直接改，读屏名不跟着；换成收 `Func` 的 `AddSubpageHeader("screenshot", "upload", () => SettingsSummary.ShotUpload(…))` 就都跟着，`Refresh()` 里找 `_pinned` 那几行可以删。
4. calm：`SettingsUi.Audition` 点一下除了换强调色再放大一下（`Motion.Zoom(symbol, 1.12f, MotionCurve.Pop)`，收的时候回 1），权限页的 ✓、强调色圆点选中同样从小放到大——都是它的 `Motion.Zoom`，我这边没有。
   `RefreshHomeReset()` 和我的「恢复默认」自己会亮灰重复了，可以删；`SettingsWindow.Plugins.cs` 插件行的 `›` 换成 `SettingsUi.Chevron()`（和别处的推进行一样大）。我这边 `FontScaleTests` 还会报的四处写死的字号都在引导和主界面设置里，并完 calm 就没有了（照它的规则另写脚本查过）。
   另外三处小的：它 `PluginPermissionRow` 里已授权的那个勾换成我的 `PermissionMark(true)`（字形、大小、读屏名都一样，少一层壳；不换也行）；我这边 `.Subpages.cs` 的 `("notes", "deck") => "\uE90D"` 换成它的 `Glyphs.DockRight`；`Settings.StartWithWindows` 已经没有人读了（开关看注册表），`App/Settings.cs` 那一项和三处写它的（通用的开关、引导两处）可以一起删。
5. clip：快捷键页归哪一类看的是整节打头那个动作的页（`HotKeyKinds.Of`），没用它的 `ActionSections.Lead`；`HomeTiles.cs` 取了 calm 的以后就没人用了，连同 `PlanV48Tests.SectionsAreJudgedByTheirLead` 删掉（它的方案 §3 第 5 条问的就是这个）。
6. input：`App/UiSnapshotProbe.Input.cs` 拍快捷键页那处的 `settings.RebuildForProbe();`（`ShowPage(…, "hotkeys")` 后面那句）换成 `settings.ShowHotKeyKindForProbe(HotKeyKind.General);`，不然拍到的是别的一类、滚不到「鼠标按键」。它的 `StoreMouseKeys` 另要跟着 windows 改一个参数，见它的笔记。
7. log：它把没人用的 `Card(UIElement)` 小件删了，我这边唯一一处用它的地方也被它换掉了，合完两边都干净。以后设置窗里新加日志，前缀都用 `settings.`（`Core/LogAreas.cs` 里已经有）。

**四、合完再跑一遍**：`SettingsIndexTests`（每个 id 恰好挂一次、恢复默认的键都有默认值）、`SettingsSyncTests` 的条数（我 +0，按各块方案加起来的数改，以跑出来的为准）、`FontScaleTests`、`L10nTests`、`--settings-probe` 六个角色；然后把上表的行一页一页看一眼（手测 3827）。

### 主会话来信的几条做没做

2026-12-23 的四封来信，写完以后又逐条对着代码看了一遍。

| 来信 | 要改的 | 做没做 |
|---|---|---|
| 一 | `.LauncherCommands.cs` 里 `var emptyMine` 写了两遍 | 做了（`414ae05a`），现在只有一处 |
| 一 | 「截图时的按键能自己改」英文表里没有 | 这句话没有了（`73f519d8`）：那一行照 mac 换成「截图里的快捷键…」，中英都有 |
| 一 | 读 clip、calm、log、launch 四份笔记，收尾前跑一遍 clip 的 `run.sh` | 读了；跑过，只剩三处看过的误报 |
| 二 | 窗口订的一直活着的事件，关窗时全部退掉，「全进程只建一次，不用退订」的注释改准 | 做了（`087c81d6`）；再对一遍时补上每次建页都挂一份的那些（`c5ce6d51`） |
| 二 | log 新订的 `RecordingHost.Changed`、`AudioHost.Changed` | **等合并时收**：代码在它的分支上，改法在上面「二」第 3 条 |
| 二 | windows、input、upload 几块的新页 | 不用另外收：input 的鼠标按键自己在 `Closed` 里退；windows 的窗口布局、launch 的搜索范围放在 `_pageStops` 里，关窗时一起停；calm 的引导自己退；clip、shot、upload、camera、island 没订 |
| 三 | 31 登录开关照系统里实际的 | 做了（`d0f868ed`、`b977cd8e`） |
| 三 | 35 从系统设置回来，插件页的「要授权」重查 | 做了（`d0f868ed`） |
| 三 | 45 四张列表右键的「删除」用危险色 | 做了（`d0f868ed`） |
| 三 | 睡眠关蓝牙授权行的勾和叹号同「通用 › 权限」 | 做了（`d0f868ed`，`PermissionMark`） |
| 四 | 窗口 25：名单每次现读，同步换了就重建 | 做了（`decadc5f`），快捷键的停用名单一起 |
| 四 | 窗口 26：选程序的框写明干什么，「＋」叫「添加程序」 | 做了（`decadc5f`） |

## 4. 手测（`HANDTEST.md` 新一节「PLAN-v53：设置窗跟上 mac 0.12.0」，3770–3829）

审查方在 Mac 上写代码时一起写的（没编译、没上机）。3770–3779 换页和分批，3780–3789 页头、ⓘ、「+ −」、分段、缩略图，3790–3792 演示删干净，3793–3799 截图页，3800–3811 翻译和其余各页，3812–3815 少的选项，3816–3822 恢复默认和快捷键，3823–3829 搜索、自检、合起来以后。
日志在数据目录的 `logs`，下面写到的几条只有页名和毫秒。

### 换页和分批（R289）（3770–3779）

3770. 点侧栏「快捷键」→ 选中块按下去就到，右边随后换成快捷键页，没有淡入、没有滑动。
3771. 飞快地连着点「剪贴板」「翻译」「关于」→ 选中块每一下都跟，右边只出「关于」；日志里这几下只有一条 `settings.build about`。
3772. 点一下侧栏，按住 ↓ 走过七八页再松手 → 选中块一路跟手，停下来右边才换页；再按 ↑ 同样。正在录一个快捷键时点别的页 → 不换，录完再点才换。
3773. 设置 › 翻译往下滚，点「翻译服务」，再点「‹」→ 进去、出来都是一下子，没有淡入滑入；回来停在原来滚到的地方。三层的（启动器 › 脚本命令 › 怎么写脚本）一层一层退，每层都停在原处。
3774. 第一次点「剪贴板」→ 第一组和「历史」先出，「粘贴」「隐私」和名单紧跟着补上，看不出闪；日志一条 `settings.build clipboard ms=… later=2`，后面两条 `settings.build-later clipboard`。把三个毫秒数抄给我。
3775. 快捷键页点「截图与录制」→ 前两组先出，「截图时：标注工具」「截图时：出图和操作」随后补上；补的那一下已经出来的几组不跳、圆角和边线不闪。
3776. 剪贴板滚到最底下 → 点「关于」→ 半分钟内点回剪贴板 → 还停在底下，一下子就出来（日志 `settings.restore clipboard`，没有新的 `settings.build clipboard`）；「图片当前占用」是现在的数。快捷键页同样，还停在刚才那一类。
3777. 同上，等 40 秒再点回来 → 重新建、在最顶上。或者在「关于」拨一下「自动检查更新」再回来 → 也重新建，每个开关都是现在的值。
3778. 第一次打开 资源管理器右键 的设置页、一条提醒、启动器 ›「命令和别名」→ 都先出第一屏。马上往下滚、点一个别名输入框打字 → 不跳、不丢焦点。
3779. 停在「录制」关掉设置窗再打开 → 还是录制；停在 翻译 › 翻译服务 关窗、一分钟内再打开 → 还在那个子页；从托盘退出 Kitty 再打开（或者关窗两分多钟、设置窗已经回收了）→ 停在上次那一页（子页不记，停在它的上一级）。

### 页头、返回钮、ⓘ、「+ −」、分段、缩略图（R290）（3780–3789）

3780. 每一页走一遍 → 页名只在最上面写一次，下面没有大色块和标题。剪贴板、片段、启动器、翻译、截图、录制六页是一句说明 + 右边的总开关；状态屏写「拦住键盘鼠标的全屏告示」，App 快捷键写「按住一个键，看当前程序的全部快捷键」；插件页写「添加了 N 个，共 M 个」；通用、关于和别的插件自己的页没有这一行，直接从第一组开始。
3781. 没有上一级的页左上角没有「‹」，页名和下面的框左边对齐，那一块能拖着窗口走。点进「功能」→「‹」出来、名字往右让一下，下面的内容上下不跳；点「‹」、Alt + ←、鼠标后退键都能回去。
3782. 打开一条提醒，改标题 → 最上面的名字边打边变，窗口标题（任务栏上悬停看）也跟着；改状态的标题、网页搜索的名字同样。详情页左边有 40 大的图标（提醒、状态的表情，服务的标志，网站图标），子页没有。
3783. ⓘ 平时看不见；指针移到那一行的任何地方（空白处也算）、或者组标题那一整条上 → 出来，右边的控件一动不动；移开就没。按 Tab 走到它 → 出来。开着讲述人 → 每一行的都在，念「「语言」的说明」。
3784. 点 ⓘ → 弹出一块说明，字能选、能拷；点开着的时候指针移走，ⓘ 还在。关掉翻译的总开关（整页变灰）→ ⓘ 照样露、照样点得开，别的控件点不动。
3785. 提醒、状态屏、翻译服务的「+」在组标题右边、没有「−」；网页搜索的「+」在最上面那一行右边。剪贴板「不记录这些应用里的复制」、片段「在这些应用里不展开片段」、保持唤醒「这些 App 开着时」、平滑滚动「在这些程序里停用」、快捷键「在这些应用里停用」、资源管理器右键「压缩时跳过」→ 「+ −」并排在标题右边，没选中时「−」是灰的，点一行再点「−」就去掉。所有列表下面都没有那一条了。前五张名单的「+」停上去写「添加程序」；「浏览 exe…」的框里按钮写这张名单干什么（不记录、不展开片段、添加、停用平滑滚动、停用快捷键），按住 Ctrl 选几个 → 一次全加上。
3786. 把提醒删光 → 探头猫趴在框上，中间「新建提醒」「恢复示例提醒」；标题右边的「+」也还在。网页搜索删光同样。点标题右边的「+」→ 菜单贴着按钮的右边展开，不出窗口。
3787. 分段（例如 录制 ›「清晰度」）选中的那一段是强调色的底；在 通用 里把 8 个强调色各选一遍回来看 → 都跟着换，黄色、石墨上的字看得清。Tab 走到分段上按 ←→ 换段。Windows 开着高对比度时是系统的高亮色。
3788. 状态屏打开一个状态 → 「样式」是一整排四张大图，图上是这个状态自己的图标；选中的外面一圈强调色，按下去暗一下。一条提醒的「提醒方式」同样。Tab 走得到每一张，←→ 直接换。把设置窗拉到最窄 → 小缩略图整排换到下一行、仍靠右，大图变窄，都不重叠、不出框。
3789. 状态、提醒里挑图标 → 一格一格是小方块，一行 7 个，最后两格是「动画表情」「系统表情」。点一个 → 页头的图标、上面大图里的图标当场换；选中的外面一圈强调色，指上去不变样。

### 没有演示了（R291）（3790–3792）

3790. 截图、剪贴板、启动器、翻译、录制、便签 › 屏幕边缘 → 页名下面没有那块会动的小桌面。平滑滚动、App 快捷键、片段 → 没有小舞台。通用 › 高级 的「呼出面板时挤压弹开」停上去什么都不演。
3791. 指针停在任何一行上，除了 ⓘ 什么都不动。小喇叭（快门声、单词发音、朗读速度、提醒的声音和提示音、其他 App 的提示音）点一下真的响，图标亮一下强调色；一条提醒的「朗读标题」正念着时换到别的页 → 停。
3792. 拨页头右边的总开关 → 整页一下子变灰、再拨亮回来，焦点还在开关上。管数据的几行一直能点：剪贴板的历史和清空、翻译历史、截图历史、「快速保存到」「保存到」、启动器「清空使用记录…」。

### 截图页（R292）（3793–3799）

3793. 设置 › 截图从上到下：「快捷键」「截完图放哪」｜「拷贝与保存」：截图拷贝为、快速保存到、截图时播放快门声 ｜「框选与截取」「截图历史」｜「框选、标注、长截图和录屏的按键」一行，右边「截图里的快捷键…」「查看全部快捷键…」｜「高级…」。
3794. 没改过设置时「框选与截取」行尾写「直角 · 工具栏靠右」；点进去最上面是同一句。里面两组：「框选时」六行（框选时的放大镜、工具栏位置、悬停时识别、框选时保持屏幕原色、只冻结鼠标所在的屏幕、框选时显示操作提示），「截下来的图」四行（截图圆角、窗口截图带阴影、截图带上鼠标指针、截图、录屏时隐藏桌面图标）。
3795. 拖「截图圆角」→ 右边的数跟着变，最上面那句也跟着变成「圆角 12 点 · 工具栏靠右」。「窗口截图带阴影」点成「不带阴影」→ 圆角那一行下面的小字当场换成「框选的框和截出来的图都是这个圆角」。真截一扇窗口、一块选区看看圆角和阴影对不对。
3796. 「高级…」里只有五行：两行存出去的文件（JPG、按 100% 大小存）、延时截图倒数、识字后接换行（下面四行字的示例跟着开关换）、钉图上的字可以直接选。
3797. 「截完图放哪」选「挂到晾衣绳上」，再去把截图历史关掉 → 回来多一行橙字「晾衣绳挂的是截图历史，先打开截图历史」，点「去打开」到截图历史；打开后回来橙字没了。
3798. 「框选与截取」和「高级…」底下各有一颗「恢复默认」：在前一处改两样再点 → 提示「截图 › 框选与截取改回了 2 项」，高级里的不动；反过来也是。
3799. 设置左上角搜「放大镜」「圆角」「快门」→ 都落到那一行、描一圈强调色两秒：淡进来、淡出去，圈在框里面，行里的字和控件一动不动（减弱动态效果时直接出、直接没）。侧栏结果第二行写的位置是对的（截图 › 框选与截取）。

### 翻译和其余各页（R293）（3800–3811）

3800. 设置 › 翻译「翻译服务」一行的行尾：开着三个以内写全名字，再多写前三个加「等 5 个」；把一个要填密钥的服务打开、密钥清空 → 橙字「DeepL 缺配置」，两个这样的写「2 个服务缺配置」；全关掉 → 橙字「一个都没开」。
3801. 点进去：最上面是同一句，「已添加的服务」右边「+」→ 菜单分「免费」「要填密钥」和「AI 服务」二级菜单。加一个 AI 服务 → 直接进它的详情、光标在 API Key 里。
3802. 详情里点「‹」→ 翻译服务，再点 → 翻译；Alt + ←、鼠标后退键一次也只退一层。在列表里拖动换位置、右键上移下移删除（「删除」是红字，网页搜索、提醒、状态的右键同样）、选中按 Delete、按 Enter 进详情 → 都行；回到翻译页，行尾那句跟着变。
3803. 「截图翻译」是两张图「在浮窗里看」「盖回原图」，下面那句小字跟着选的换；各选一次真翻一张。它下面「截图翻译时复制识别出的原文」照旧。
3804. 设置 › 剪贴板把「面板样式」选成「卡片」→ 面板位置、选中时原地展开预览、列表里直接显示图片、高级里的拖面板的边改大小 四样变灰，选回「列表」又亮。「用 Win + V 打开剪贴板」紧跟在「快捷键」下面。
3805. 设置 › 启动器：「浏览器书签与历史」的 ⓘ 在组标题上，每家浏览器一行、开着时下面缩进一行「也搜浏览历史」；应用别名、网页搜索与快捷链接、脚本命令、命令和别名四行推进在同一个框里；高级里「清空使用记录…」是红的、下面有一句页脚，启动器关着也能点。「命令和别名」搜索框里打字、只看开着的 → 照旧筛得对。
3806. 设置 › 录制：「录屏」一组的 ⓘ 在 Windows 10 上说的是黄框；「来源」三张图；「保存到」在录制关着时也能改；「录哪个麦克风」列得出这台电脑的麦克风。
3807. 设置 › 便签 › 屏幕边缘：「便签大小」是四张图，选一张 → 屏幕边上打开的便签跟着变大变小；小字写着这一档的尺寸。
3808. 设置 › 提醒：标题右边「+」→「新提醒」「恢复示例提醒」；加满 50 条 →「+」是灰的，停上去写「最多 50 条提醒」。打开一条，把「重复」换成每天 / 每周 / 每月 / 每隔一阵 → 下面的行跟着换。「开会、通话时」那一组的「现在：…」：打开会议软件用上麦克风，5 秒内跟上。
3809. 设置 › 状态屏，打开一个状态：选「不遮屏」多一行「鼠标和触控板也拦」，选「告示」「透出」多一行「显示时间」；「电源」三张小图；下面的预览照旧会动。删到只剩一个 → 「删除」是灰的，写着「至少留一个状态。」。
3810. 保持唤醒、睡眠关蓝牙、平滑滚动、App 快捷键、资源管理器右键 → 照 §7.2 的表一行一行看：先后、名字、说明、谁变灰。资源管理器右键里「压缩时跳过」缩进在「压缩为」下面。睡眠关蓝牙用过一次以后，去 Windows 的 设置 › 隐私和安全性 › 无线电 里把 Kitty 关掉再切回设置窗 → 它自己那一页、插件页那一行当场变成要授权；打开再回来又好了，滚到的地方不动。
3811. 设置 › 通用 › 其他 App 发来的提示：来源那几行只有开关，右键才有「移除」，下面写「关掉的不再显示；右键移除，下次发来时再问。」；一个来源都没有时那一组写「还没有程序发来过提示」。关于页的版本胶囊、更新日志时间线的圆点跟着强调色换，最上面那句「这一版改了什么」是正文大小。
　　　通用「登录时自动打开」开着时，去 Windows 的 设置 › 应用 › 启动 里把 Kitty Tools 关掉再切回来 → 下面多一行「需要在 设置 › 应用 › 启动 里打开 Kitty Tools」和「打开启动设置」，点它到那一页，打开后回来这一行没了。便携版没设过开机启动 → 这个开关是关的，不是开的。

### 少的选项（R294）（3812–3815）

3812. 全新的数据目录（或者这几项从没改过）→ 这六行哪都没有：通用「跳动条和进度条的颜色」「停多久展开」、翻译历史「历史最多保留」、便签 › 屏幕边缘「悬停预览」、状态屏「告示上的动画」「有人碰键盘或鼠标时显示怎么退出」。设置左上角、启动器里搜它们的名字 → 都没有。
3813. 拿一份 0.6.0 的 `settings.json`，把 `capsuleMediaColor` 改成 `"accent"`、`islandHoverDelay` 改成 0.6、`translateHistoryLimit` 改成 1000、`notesDeckPreview` `statusScreenAnimations` `statusScreenExitHint` 改成 false，再用新版打开 → 六行都在，都改得了，也都搜得到。
3814. 把其中一行改回默认 → 它不从手底下消失；换到别的页再回来（或者关窗再打开）→ 没有了。
3815. 导出设置 → 文件里这六个键照旧跟着走（改过的才写）；另一台电脑把其中一个改掉、同步过来 → 再进那一页就有那一行。另外：开着 设置 › 剪贴板，在另一台的「不记录」名单里加一个 → 同步过来这边的名单自己多一行；接着在这边点「−」去掉另一个 → 两台上两处改动都在。快捷键的停用名单、片段、平滑滚动同样。

### 恢复默认、快捷键（R295）（3816–3822）

3816. 任一处「高级…」没改过时「恢复默认」是灰的；拨一行 → 当场亮；拨回去 → 又灰。
3817. 在 截图 › 框选与截取 里改三项再点「恢复默认」→ 提示「已恢复默认」「截图 › 框选与截取改回了 3 项」，带「撤销」；点「撤销」→ 三项都回来。
3818. 恢复以后、点「撤销」之前，把其中一项改成第三种值 → 再点「撤销」：这一项不动，另外两项回来。
3819. 设置 › 快捷键 顶上四段「文字与搜索」「截图与录制」「插件」「通用」；点哪段看哪类，从顶上看起；Tab 走到这一排按 ←→ → 换类，焦点还在这一排。把带快捷键的插件全移除 →「插件」那一段没了。正在录键时先按 Esc 停下来再换类。
3820. 从剪贴板、片段、启动器、翻译、截图、录制六页各点一次「快捷键」→ 换到对的那一类，滚到那一组，**组标题**描一圈强调色两秒。
3821. 截图页「截图里的快捷键…」→ 直接是「截图与录制」那一类、在最顶上，「截图时」两组就在下面。「全部恢复默认」在「通用」里，管四类全部的键，点了有「撤销」。
3822. 通用 ›「提示停多久」是下拉（短 / 标准 / 长）；换一档，随便引出一条提示 → 停的时间变了。

### 搜索、自检、合起来以后（R296）（3823–3829）

3823. 设置左上角打一个页的全名（「截图」「录制」「便签」）→ 右边停在那一页，不会停到只是搜索词里带这个字的别的页。
3824. 照用户的说法搜：「盖回原图」「搜文件」「工作流」「滚轮反向」「定时清空」「机器翻译」「改按键」→ 依次能找到截图翻译、建了索引的位置（启动器「文件搜索」那一组）、脚本命令、鼠标上下反向、自动清空普通历史、翻译服务、截图里的快捷键…。
3825. 界面换成 English：每一页看一遍，没有中文、没有截断和断成两行的按钮；搜 dark、shutter、corner → 找得到。中文界面里打英文同样认。
3826. `KITTY_SNAPSHOT_ONLY=settings` 跑一遍 `--ui-snapshots=<目录>`，浅色深色、中文英文各一遍 → 没有断行、截字、重叠；和 0.6.0 的比，少的只有页头色块和标题、那几块预览、列表下面那条和 ⓘ。
3827. 全部并完以后，照 §3「别的块的新行挂在哪」那张表一行一行看：在写的那个位置、搜得到、该管的「恢复默认」管得到、功能关着时跟着变灰。
3828. 全量单测过；`--settings-probe` 六个角色都过。日志里 `settings.` 开头的行没有内容、文件名、网址、密钥。把每一页第一次打开的毫秒抄一张表给我。
3829. 睡眠关蓝牙、资源管理器右键、保持唤醒、平滑滚动、脚本命令五页各看一眼，最后停在录制页，关掉设置窗等两分多钟 → 日志出 `settings.released`；接着从托盘切一次保持唤醒、按一个全局快捷键、插拔一次麦克风和蓝牙设备 → 没有报错。这样重复五遍，最后停的那一页每遍换一个（录制、提醒、保持唤醒、快捷键、启动器 ›「应用」），任务管理器里 Kitty 的内存不一路往上涨。

## 5. 更新日志建议（0.7.0，主会话收进 `changelog.json`）

照 mac 0.12.0 第 30 32 33 34 36 39 40 44 条和 0.11.x 里跟设置窗有关的几条写的，数改成 Windows 的。

```json
{ "type": "perf", "scope": "设置", "scopeEn": "Settings", "text": "设置窗点侧栏，选中块按下去就跟过去，连点只换到最后点的那页；快捷键、剪贴板页先出第一屏，往下的几组随后补上；这两页切走再回来不用重建、停在原来的位置；资源管理器右键、提醒详情、启动器「命令和别名」第一次打开也先出第一屏", "textEn": "In Settings, the sidebar selection follows your click right away and rapid clicks only load the last page; the Shortcuts and Clipboard pages show their first screen sooner and fill in the rest right after; switching back to either no longer rebuilds it and keeps your scroll position, and Explorer Menu, reminder details and the Launcher’s Commands & Aliases also show their first screen sooner" }
{ "type": "ui", "scope": "设置", "scopeEn": "Settings", "text": "换页、点进子页和详情页不再淡入、滑入，一下子就出来，出来马上能点", "textEn": "Pages, subpages and detail pages appear instantly instead of fading or sliding in, and respond to clicks right away" }
{ "type": "ui", "scope": "设置", "scopeEn": "Settings", "text": "设置里列表的「+」挪到了标题右边，点一行就进去的列表不再有「−」", "textEn": "In Settings, the + for lists moved to the right of the section title, and lists you open by clicking a row no longer show a −" }
{ "type": "ui", "scope": "设置", "scopeEn": "Settings", "text": "设置 › 翻译的服务列表收进「翻译服务」一行；设置 › 截图重新归类，框选相关的设置在「框选与截取」里；设置页顶上不再重复页名，没有上一级的页不显示返回按钮", "textEn": "Settings › Translate now keeps its services list behind a Translation Services row; Settings › Screenshot is reorganized, with selection settings under Selecting & Capturing; page headers no longer repeat the page name, and pages without a parent hide the back button" }
{ "type": "perf", "scope": "设置", "scopeEn": "Settings", "text": "设置窗去掉了演示：页名下面那块会动的预览、平滑滚动等几页的小舞台都删了，切页、滚动更顺；选样式的小图照旧在，声音类照旧能试听", "textEn": "Settings no longer plays demos: the animated preview under each page title and the little stages on pages like Smooth Scrolling are gone, so switching pages and scrolling are smoother. Style choices still show small pictures, and sounds can still be previewed" }
{ "type": "ui", "scope": "设置", "scopeEn": "Settings", "text": "设置里每一行的 ⓘ 平时不显示，指针移到那一行上才出来，页面清爽些；用键盘走到它上面、开着讲述人时照旧显示", "textEn": "The ⓘ on each Settings row stays hidden until you point at that row, so pages look cleaner; it still appears when you reach it with the keyboard or have Narrator on" }
{ "type": "ui", "scope": "设置", "scopeEn": "Settings", "text": "设置里少了 6 个很少有人改的选项，页面更短；你改成和默认不一样的那几项照旧在、照旧能改", "textEn": "Settings is shorter: 6 options that few people change are gone. Any you have set differently from the default are still there and still editable" }
{ "type": "ui", "scope": "设置", "scopeEn": "Settings", "text": "设置里的分段选择器，选中的那一段换成强调色，换了强调色也跟着变", "textEn": "In Settings, the selected segment in segmented controls now uses your accent color and follows it when you change it" }
{ "type": "ui", "scope": "设置", "scopeEn": "Settings", "text": "设置 › 快捷键 分成四类：文字与搜索、截图与录制、插件、通用，不用再一页滚到底；从别处点「快捷键」直接到那一类、那一组", "textEn": "Settings › Shortcuts is now split into Text & Search, Screenshot & Recording, Plugins and General, so there’s no more scrolling through one long page; the Shortcuts row on other pages takes you straight to the right group" }
{ "type": "ui", "scope": "设置", "scopeEn": "Settings", "text": "状态屏的样式、提醒的提醒方式换成一排大图；截图翻译、窗口截图带阴影、便签大小、状态的电源换成小图，不用先点开下拉再选", "textEn": "Status Screen styles and reminder alert types are now a row of large pictures; screenshot translation, window shadow, note size and Status Screen power are small pictures, so there’s no dropdown to open first" }
{ "type": "fix", "scope": "设置", "scopeEn": "Settings", "text": "设置里点了「恢复默认」再点「撤销」，不会再盖掉之后又改的那几项", "textEn": "Undoing Restore Default in Settings no longer overwrites changes you made after restoring" }
```

手测 3829 在 0.6.0 上量得出内存一路涨才加这一条：

```json
{ "type": "fix", "scope": "设置", "scopeEn": "Settings", "text": "打开过设置窗之后，空闲时它占的内存现在真的放掉了", "textEn": "Memory used by the Settings window is now actually released when the app is idle" }
```

Windows 自己的两条小修（mac 没有，要不要写看主会话）：

```json
{ "type": "fix", "scope": "设置", "scopeEn": "Settings", "text": "「登录时自动打开」照系统里实际的样子显示；你在 Windows 设置的「启动」里把它关掉时，下面会说一声，点一下就到那一页", "textEn": "Open at Login now reflects what Windows actually has; if you turned Kitty Tools off under Startup in Windows Settings, a line says so and takes you there" }
{ "type": "fix", "scope": "设置", "scopeEn": "Settings", "text": "设置开着时别的电脑同步来了新的程序名单，接着添加、移除不会再丢；添加程序时一次能选几个", "textEn": "With Settings open, adding or removing apps right after an app list syncs from another computer is no longer lost; you can also pick several apps at once" }
```

字号、功能颜色、说一次、探头猫（mac 第 90 91 92 条）是全 App 的，主会话写一条就行，不按块分。

## 6. `MAC-DIFF.md` 要改的

行号按 `d20f762e` 的那一份。

**删掉**（照 mac 改掉了，或者说的东西没了）：
- 第 27 行「**功能关着的页的预览**：一下子变灰……」：没有预览了。
- 第 30–32 行「**实时预览、停在行上演**……」整条（calm 块也改第 30–31 行里「从小放到大」那半句，整条删掉就不用了）。
- 第 33 行「**演示舞台**（mac 0.11.0 第 28 条）：三块……」：mac 0.12.0 全删了，Windows 也删了。
- 第 175 行「**设置里的提示停多久**是分段按钮……；**功能页「快捷键 ›」**跳过去描的是主快捷键那一行……」：两样都照 mac 改了。

**改**：
- 第 17 行：「页头（色块 + 名字 + 一句 + 总开关）和它下面的实时预览」改成「页头（一句 + 总开关；页名只在工具栏，PLAN-v53）」。
- 第 18 行：「有序列表的「+ −」」改成「列表的「+ −」（在组标题右边，PLAN-v53）」。
- 第 34 行：「照 mac 连成一个框、下面一条「+ −」」改成「照 mac 连成一个框，「+ −」在组标题右边；点一行就进去的四张（提醒、状态、翻译服务、网页搜索）只有「+」（PLAN-v53）」。
- 第 46 行：去掉最后一句「「登录时自动打开」写注册表的 Run 项，没有 mac「要到登录项里允许」那一行。」（有了：系统「启动」里关着时出）。
- 第 61 行：「截图「高级」里窗口阴影、放大镜、保持原色、悬停识别、钉图选字几处 ⓘ」改成「截图「框选与截取」里窗口阴影、放大镜、保持原色、悬停识别和「高级」里钉图选字几处 ⓘ」。
- 第 81 行「介绍页不现查」：calm 改成「状态是打开那一页那一刻查的…」，后面再接「；设置窗回到前台时再查一次（没问过的不问），同 mac」。
- 第 111 行：去掉「「脚本命令」是一行、点进子页（mac 铺在启动器页上：……）。」这半条（mac 0.12.0 也是推进一行），留「自带的叫「自带的命令」……」。
- 第 172 行：括号里那一串去掉「设置预览里的面板」。
- 第 315 行：去掉「关键词那几行不是等宽字」（代码里早就是等宽）、「页头留着一句说明……」（六页都照 mac 留一句）、「「快捷键 ›」那一行等第 9 批 G5」（早就有了）；第 314 行「没有「去授权」那一行……」留着（clip 块也改这一行，把「设置 › 片段」换成「设置 › 插件 › 片段」）。
- 第 444 行「（收尾）**搜索词**」整条换成：「**搜索词**：每一行的英文搜索词照 mac 的 `search.<id>` 那一串（Windows 独有的行另写，PLAN-v44 复查），页的搜索词逐个查英文表（PLAN-v53 补了新加的）；中文界面里打英文同样认；mac 独有的词（触控板触感、完全磁盘访问、Safari、⌘ 这些）没加。」
- 第 491 行「**设置页拨页头总开关**」：只留「整页的行变灰一下子到位（mac 带过渡）」。

**加上**（「设置」那一节后面，新的长期例外）：
- **ⓘ 什么时候露出来**（PLAN-v53）：指针停在行上、说明开着时同 mac；mac 开着「键盘导航」就全露，Windows 没有这个总开关，换成键盘焦点走到哪个露哪个；讲述人开着时全露（同 mac 的旁白）。说明浮层是系统的，内边距是系统的数（mac 12）。
- **分段的选中段**（PLAN-v53）：窗口在后台时还是强调色（macOS 26 起会退成灰），WinUI 的按钮不分窗口在不在前台。
- **切走放着的页**（PLAN-v53）：剪贴板、快捷键两页切走留 30 秒、切回来原样，同 mac；但设置存过一次就丢掉重建（mac 的页是绑定，值自己会变）。
- **快捷键页记住上次选的那一类**，直到设置窗关掉（mac 每次回到「文字与搜索」）：Windows 切走会重建，跳回第一类就找不到刚才那一行了。
- **少的选项**（PLAN-v53）：mac 0.12.0 删的 26 个里 Windows 有 6 个，照删、改过的人照旧在；另外 20 个是 Windows 没有的功能（刘海岛 12、菜单栏收纳 4、切换窗口 3、搜索快捷指令 1）。
- **名单里选程序**（PLAN-v53）：mac 的框直接到「应用程序」、上面写一句说明（「选择的 App 里复制的内容不进剪贴板历史」）；Windows 没有放全部程序的一个文件夹，「浏览 exe…」打开系统的选文件框，按钮上的字同 mac，那句说明没有地方写。
- **列表的行**（PLAN-v53）：两行字的行 46 高（mac 36：14 / 12 号字压到 36 会切字）；行里的字放不下时换行（mac 从中间截断，WinUI 没有）。
- **试听的小喇叭**点一下只换强调色、不放大（calm 块的 `Motion.Zoom` 并进来、补上以后删掉这一条）。

第 23 24 26 29 35–38 44 52 54 68 176 293 324 行还对，不用动；第 355 行（主界面设置的位置）归 calm，第 79 116 177 316 460 461 行归 clip。

## 7. 细节核对表

规格 `reference/mac-0.12/d-settings.md` 里每一条 → 代码在哪。§7.1 是外壳、共用件，和各页里不属于某一行的事（谁跟着谁变灰、分几批、哪些不跟功能开关）；§7.2 逐页逐行，由脚本从两边的登记表和代码生成。行号是写完那一刻的。
状态：**已做**（这一版做的）/ **补**（原来漏的，这次补上）/ **已有** / **换做法** / **归别的块** / **不跟**。
文件写短名：`cs` = `Settings/SettingsWindow.cs`，`.X` = `Settings/SettingsWindow.X.cs`（`.Pages` `.Subpages` `.Sidebar` `.Find`……），`Ui` = `Settings/SettingsUi.cs`，`Thumb` = `Settings/Thumbnails.cs`，`Emoji` = `Settings/EmojiChoice.cs`；
`Core/…` = `KittyTools.Core/…`，`Tests/…` = `KittyTools.Tests/…`，别的从 `KittyTools/` 起。

### 7.1 外壳、共用件、各页的规矩

**D1 页头不重复标题（日志 34；`bd0158eb`）**

| # | mac | Windows | 状态 |
|---|---|---|---|
| 1 | 页名只在工具栏，窗口标题也是它；页头不画标题、不画 40 的色块 | `.Sidebar:683`、`cs:6235` | 已做 |
| 2 | 页头剩一行：一句说明（不限行数）+ 右边这个功能的总开关（剪贴板、启动器、翻译、截图、录制五页） | `Ui:1282`（`maxLines` 0）、`cs:813`；片段这会儿还是功能，是六页，clip 块并进来以后五页 | 已做 |
| 3 | 一句说明和总开关都没有的页，整个页头不画，表单从第一组开始 | `.Pages:249` | 已做 |
| 4 | 那一句：页自己的（状态屏、App 快捷键）→ 功能的一句说明 → 没有；插件页「添加了 N 个，共 M 个」 | `cs:6249`、`.Plugins:41` | 已做 |
| 5 | 左右 20、上 14、下 2；说明和开关之间 12 | `cs:247`、`Ui:1298` | 已做 |
| 6 | 推进去的页：一句现在的状态（最多两行、截尾，缺配置橙字）+ 行尾按钮 | `.Subpages:61`、`.Details:94`（`maxLines` 2） | 已做 |
| 7 | 名字只给读屏：整块当标题念，名字 = 页名、值 = 那一句 | `Ui:1318`、`Ui:1347`（念「名字，那一句」：WinUI 的标题没有「值」） | 换做法 |
| 8 | 只有这一项自己的图才画 40 的图标：服务的标志、提醒和状态的表情、网站图标、插件色块 | `.Translate:640`、`.Reminders:274`、`.StatusScreen:201`、`cs:3720`、`.Plugins:183`（插件介绍页归 calm） | 已做 |
| 9 | 「高级…」、导出、导入这些表单照旧是 40 色块 + 标题 | `Ui:1354`，用在 `.Sidebar:796`、`cs:1451`、`cs:1795` | 已有 |
| 10 | 单测：详情页的图标在 (20, 14, 40, 40) | 没有离屏排版的单测，看手测 3780–3782 和快照 | 换做法 |

**D2 没有上一级的页不显示返回钮（日志 34；`bd0158eb` `af6bd09e`）**

| # | mac | Windows | 状态 |
|---|---|---|---|
| 11 | 有上一级时最左边一个「‹」，提示「返回」，⌘[ | `.Sidebar:418`（提示「返回翻译（Alt + ←）」）；Alt + ←、后退键 `cs:748`，鼠标后退键 `cs:757` | 已做 |
| 12 | 根页左边什么都不放，页名和正文同一条左边线；工具栏一样高 | `.Sidebar:429`（根页左边距 20，有「‹」时 12） | 已做 |
| 13 | 根页那一块拖得动窗口 | `.Sidebar:380`（藏起来时把挖给「‹」的那块清掉） | 已做 |
| 14 | 先退详情、子页，再从插件的页退回插件页 | `cs:713` | 已有 |

**D3 换页瞬时，选中块先跟手（日志 30 32；`94721df2` `8eedc243` `133df107`）**

| # | mac | Windows | 状态 |
|---|---|---|---|
| 15 | 点侧栏一行，这一帧只挪选中块 | `.Pages:101` → `.Sidebar:671`；画在哪一行看 `.Sidebar:494`（`SettingsPick.Shown`） | 已做 |
| 16 | 16 ms 后才换右边的页；等着的时候又点了别的，只建最后那一页 | `.Pages:96`、`.Pages:125`；规则 `Core/SettingsPick:23` | 已做 |
| 17 | 别处直接换页（搜索、托盘、「‹」、直达一行）以它为准，等着的那一下作废 | `.Pages:151` 开头停计时、`Core/SettingsPick:49` | 已做 |
| 18 | ↑↓ 换行走同一条路 | `.Sidebar:718` | 已做 |
| 19 | 换页、推进、返回都瞬时，没有淡入、滑入 | `.Motion` 里两段动画删掉；逐帧录像的那几步改成查「瞬时」（`App/MotionScreenProbe.Settings.cs`） | 已做 |
| 20 | 推进去从顶上开始，返回停在原来滚到的地方 | `.Pages:282`（一层一层记） | 补 |
| 21 | 「上次停在哪一页」不在换页时写：关窗、设置窗失去焦点、退出时才写 | `.Pages:469`；失去前台 `cs:362`、关窗 `cs:420`、退出 `Shell/ShellRuntime:1750` | 已做 |
| 22 | 单测 `sidebarPickMovesHighlightFirst`、`searchCancelsPendingPickOnCurrentPage` | `Tests/SettingsPickTests:11`、`Tests/SettingsPickTests:37`（期望值照抄） | 已做 |

**D4 长页先出第一屏，两页切走不重建（日志 30；`e4cfb782` `3794d005` `dba10978`）**

| # | mac | Windows | 状态 |
|---|---|---|---|
| 23 | 第 0 批随页出来，之后一批等一轮排版再过 16 ms；等着时侧栏又点了别的就先不建 | `.Pages:326`、`.Pages:338`、`.Pages:351` | 已做 |
| 24 | 一次建全：不在前台、开着旁白、有要直达的一行、快捷键页要滚到某一组 | `.Pages:214`；Windows 多两种：同一处重建、返回（控件是照当时的值建的，分批会看到旧的一闪） | 换做法 |
| 25 | 剪贴板两批 | 第一组和「历史」当场｜`cs:2508` 粘贴、隐私｜`cs:2512` 名单和「高级…」 | 已做 |
| 26 | 快捷键三批 | 前两组当场｜`cs:4704` 其余；「截图与录制」再加两批 `.ShotKeys:29` `.ShotKeys:38`，「通用」再加一批 `cs:4721` | 已做 |
| 27 | 访达右键五批 | tar 和预览当场｜`.ExplorerMenu:91` 图标开关和头 4 项｜`.ExplorerMenu:102` 其余｜`.ExplorerMenu:103` 页底 | 换做法（四批） |
| 28 | 提醒详情三批 | 标题、说明、图标当场｜`.Reminders:549`｜`.Reminders:557`｜`.Reminders:558` 声音、催促、删除 | 换做法（四批） |
| 29 | 「命令和别名」表按行分批（第一批 8 行，每批 5 行） | `.LauncherCommands:286`（「我的脚本」空着时第一批 7 行，留一行给提示）；规则 `Core/SettingsBatches:10` | 已做 |
| 30 | 剪贴板、快捷键切走后留着，最多一张、30 秒；窗口藏起来、最小化就放掉 | `.Pages:382`、`.Pages:388`、`.Pages:437` | 已做 |
| 31 | 切回来停在原来滚到的位置 | `.Pages:416` | 已做 |
| 32 | 功能、插件的开关变了，放着的那张也不要了 | `cs:580`：设置存过一次就丢（§2 第 3 条）；换外观 `cs:596` | 换做法 |
| 33 | 藏着的那张里正在录快捷键的，切走就停 | 正录着时换不了页 `.Pages:101`；别处直接换页的先停 `.Pages:393` | 已做 |
| 34 | 切回来时活的数要是现在的 | 「图片当前占用」`cs:2507` | 已做 |
| 35 | （Windows 自己的）三条日志，只写页名和毫秒 | `.Pages:239`、`.Pages:365`、`.Pages:196` | 已做 |
| 36 | 单测 `settingsBatches`、`commandBatchEditors` | `Tests/SettingsIndexTests:165`；`cachedSettingsPages` 要真的窗口，看手测 3776 3777 | 已做 |

**D5 ⓘ 平时藏着（日志 39；`fc02143b`）**

| # | mac | Windows | 状态 |
|---|---|---|---|
| 37 | 平时不可见、位置照占，露出来不淡入 | `Ui:989`（只动 `Opacity`） | 已做 |
| 38 | 指针在那一行的任何地方、组标题整条宽的任何地方上就露 | 行 `Ui:131`、组标题 `Ui:904`（透明底，整条宽都收指针）、大卡 `Thumb:168`、「清空使用记录…」`Ui:405` | 已做 |
| 39 | 说明开着、开着旁白时一直露 | `Ui:994` | 已做 |
| 40 | 系统开着「键盘导航」时一直露 | 键盘焦点走到哪个露哪个（同一处 `focused`） | 换做法 |
| 41 | 13 号、次要字色、没有底；读屏「“行名”的说明」，提示是全文 | `Ui:955`（14 号：Segoe 的字形比 SF 小一圈） | 已做 |
| 42 | 功能关着、上一级开关关着时照样点得开 | `cs:911` 跳过它、`Ui:602` | 已做 |
| 43 | 点开：宽 280、内边距 12、正文字号、能选字、从按钮下沿出来 | `Ui:962`、`Ui:965`；内边距是系统浮层的 | 补 |

**D6 行指上去不铺底**

| # | mac | Windows | 状态 |
|---|---|---|---|
| 44 | 行、推进行、侧栏行指上去都没有底 | `Ui:1093` | 已有 |

**D7 列表的「+ −」（日志 33；`5a508ff6`）**

| # | mac | Windows | 状态 |
|---|---|---|---|
| 45 | 在组标题那一行右边，中间最少空 8；列表下面不再有一条 | `Ui:893` 的 `trailing` | 已做 |
| 46 | 每格 24 × 20、没有底，「+」「−」之间一条 14 高的竖线；只有「+」时没有竖线 | `cs:3348` | 已做 |
| 47 | 只有「+」：提醒、状态、翻译服务、网页搜索（整页是列表，在页头行尾） | `.Reminders:99`、`.StatusScreen:80`、`.Translate:166`、`cs:2972` | 已做 |
| 48 | 删除在详情页底部、右键、键盘落到那一行按 ⌫ | `.Details:113`、`cs:3396`（Delete） | 已有 |
| 49 | 「+ −」并排：不记录、不展开、这些 App 开着时、平滑滚动停用、快捷键停用、压缩时跳过 | `cs:2722`（`cs:2512` `.Snippets:163` `.KeepAwake:171` `.SmoothScroll:171`）、`.HotKeyBlock:27`、`.ExplorerMenu:441` | 已做 |
| 50 | 启动器「另外搜这些文件夹」、访达右键的「在“X”中打开」「新建文件模板」两张表 | 前一张归 launch 块（`SettingsWindow.FileScope.cs`，§3「并的时候」第三段）；后两张 Windows 没有这两项 | 归别的块 / 不跟 |
| 51 | 没选中时「−」灰着 | `cs:3360` | 已有 |
| 52 | 压缩时跳过的「+」弹一个小框加名字 | `.ExplorerMenu:408` | 已有 |
| 53 | 读屏和 Tab 先到标题右边的「+」，再进列表 | 标题先加进页面、列表后加（同 47 49 各处） | 已做 |
| 54 | 空列表：猫和正中的按钮照旧，标题右边的「+」也在 | `.Reminders:107`、`cs:3005` | 已做 |
| 55 | 「+」贴着右边，菜单往左展开 | `.Reminders:87`、`.StatusScreen:61`、`.Translate:484`、六张名单 `cs:2802`、网页搜索 `cs:2951` | 已做 |

**D8 强调色（日志 44；`c0f00f8d`）**

| # | mac | Windows | 状态 |
|---|---|---|---|
| 56 | 开关、单选、复选框、主按钮、表单里的控件都是选的那个颜色，换了当场变 | `Theme:642` | 已有 |
| 57 | 分段的选中段：强调色填充 + 强调色上的字 | `Ui:785`、`.Sidebar:518`、`.Sidebar:522`（高对比度时是系统高亮色） | 已做 |
| 58 | 窗口在后台时选中段退成灰 | 不做（§2 第 6 条） | 不跟 |
| 59 | ←→ 换段 | `Ui:705` | 已有 |

**D9 演示全部删掉（日志 36；`28fd0057` `57c840bc`）**

| # | mac | Windows | 状态 |
|---|---|---|---|
| 60 | 页头下面的预览、停在行上演 | `Settings/SettingsPreview.cs` 整个删（截图、剪贴板、启动器、翻译、录制、便签屏幕边缘），通用「高级…」挤压弹开那块同一个文件 | 已做 |
| 61 | 插件页的演示舞台 | `Settings/DemoStage.cs` 整个删（平滑滚动、App 快捷键、片段） | 已做 |
| 62 | ⓘ 里先演一段的小舞台、导出表单顶上的示意、新建脚本表单里的那块、「显示演示」开关 | Windows 本来没有 | 已有 |
| 63 | 留着静态的样子：译文字号卡、接换行示例、状态屏预览、右键菜单预览 | `.Translate:341`、`cs:4339`、`.StatusScreen:209`、`.ExplorerMenu:82` | 已有 |
| 64 | 声音的试听按钮留着 | `Ui:1122`：快门声 `cs:3994`、单词发音和朗读速度 `.Translate:225` `.Translate:234`、提醒 `.Reminders:399` `.Reminders:428`、外来提示 `.ExternalNotices:216` | 补（快门声那颗原来就有） |
| 65 | 离开这一页时停掉正念着的 | `.Pages:267` | 补（念着的也停） |
| 66 | 自检、英文一起清 | `App/UiSnapshotProbe.cs` `App/SettingsProbe.cs` `App/MotionScreenProbe.Settings.cs`，`L10nTable.Settings` `Notes` `Kept` `Shell` 四张表 | 已做 |

**D10 少 26 个选项（日志 40；`d277d0d0`）**

| # | mac | Windows | 状态 |
|---|---|---|---|
| 67 | 没改过的人：页面上、设置搜索、启动器搜设置里都没有 | 名单 `Core/SettingsIndex:106`；页面 `.Pages:505`，两处搜索 `.Find:38` `Launcher/LauncherModel:620` | 已做 |
| 68 | 改过 = 这一项的键里有一个和默认值不一样 | `Core/SettingsIndex:114`、`.Pages:532` | 已做 |
| 69 | 列出来以后就一直在，换页回来、关窗再开才没有 | `.Pages:499`、`.Pages:521`、`.Subpages:43` | 已做 |
| 70 | 键、导出、同步、恢复默认都不动 | 设置、对照表一行没改（`git diff` 里没有 `App/Settings.cs`、`Core/Sync/SettingsSyncMap.cs`） | 已做 |
| 71 | 页的搜索词里属于这几项的词也去掉 | `Core/SettingsIndex:151` | 已做 |
| 72 | 六项：跳动条和进度条的颜色、停多久展开、历史最多保留、悬停预览、告示上的动画、有人碰键盘或鼠标时显示怎么退出 | `cs:1296`、`cs:1325`、`.Translate:260`、`.Notes:191`、`.StatusScreen:106`、`.StatusScreen:121` | 已做 |
| 73 | 另外 20 项 | Windows 没有那些功能（规格 D10 的表） | 不跟 |
| 74 | 单测 `retiredRowsShowOnlyWhenChanged` | `Tests/SettingsIndexTests:115` | 已做 |

**D11 恢复默认（`ff632755`）**

| # | mac | Windows | 状态 |
|---|---|---|---|
| 75 | 子页、「高级…」底部的「恢复默认」：一个都没改过时灰着，这一页里拨了什么当场跟着亮、灰 | `.Subpages:170`、`.Subpages:183` | 补 |
| 76 | 只动改过的；提示「已恢复默认 / <哪儿>改回了 N 项」，N 只数真改回去的，带「撤销」 | `Core/Sync/SettingsReset:45`、`.Subpages:200` | 已有 |
| 77 | 撤销只写回现在还是默认值的那几项 | `Core/Sync/SettingsReset:63`；平滑滚动那颗自己一段，同一个规矩 `.SmoothScroll:108` | 已做 |
| 78 | 不管功能开关、会删历史的上限、这台电脑自己的 | `Core/SettingsIndex:95`、`Core/SettingsIndex:204`、`.Subpages:148` | 已有 |
| 79 | 整处没有能恢复的键时不放按钮 | `.Subpages:173` | 已有 |
| 80 | 单测 `resetRemovesOnlyChangedAndRestores`、`everyResetPlaceRestoresItsKeys` | `Tests/SettingsResetTests:29`、`Tests/SettingsIndexTests:296`、`Tests/SettingsIndexTests:80` | 已做 |

**D12 设置搜索**

| # | mac | Windows | 状态 |
|---|---|---|---|
| 81 | 先比标题（开头 > 包含），再比搜索词；同分按登记的先后；最多 12 条 | `Core/SettingsIndex:220`、`Core/SettingsIndex:381`、`Core/SettingsIndex:27` | 已有 |
| 82 | 打一个页的全名就停在那一页 | `Core/SettingsSearch:93` | 补 |
| 83 | 没添加的插件搜得到，点了到它的介绍页 | `cs:782`、`.Plugins:259`：现在落到插件页那一行、描一圈；介绍页归 calm 块 | 换做法 |
| 84 | 页面上这会儿没有的行不列 | `.Find:38`：只有一块屏时的「显示器」、没单独选过录屏文件夹时的「另存在」原来就管，这次加上删掉了又没改过的那几项 | 已做 |
| 85 | 点了落到那一行，描一圈：2 粗、往外 6、圆角 10、0.3 s 淡进淡出、2.2 s 后收 | `.Find:143`、`.Find:187`、`.Find:260` | 补 |
| 86 | 快捷键页里的行先换到它在的那一类 | `.Find:158` | 已做 |
| 87 | 页和行的搜索词 | `Core/SettingsIndex.cs` 逐行补过 mac 有的词；mac 独有的不加（§2 第 14 条） | 补 |
| 88 | 单测 `usersWordsFindTheRow`、每一行恰好登记一次 | `Tests/SettingsDiscoverabilityTests:23`、`Tests/SettingsIndexTests:182`、`Tests/SettingsSearchTests:24` | 已做 |

**D13 说明文字、字号、颜色（日志 90 91；`d46bb93a`）**

| # | mac | Windows | 状态 |
|---|---|---|---|
| 89 | 字号只走六档 | 设置窗里都用 `Theme.Size` 的那几档；写死的四处都在引导和主界面设置（calm 块在改） | 已做 |
| 90 | 色块颜色只有六种 + 通用灰 | `cs:6210` → `Theme.Family` | 已有（共用底子） |
| 91 | 说明只一句副标题，长的进 ⓘ，页脚只留安全提醒、上限、恢复默认 | 逐句对过，差的写在 §7.2 | 补 |

**D14 两条旧账**

| # | mac | Windows | 状态 |
|---|---|---|---|
| 92 | 提示停多久是下拉 | `cs:1250` | 已做 |
| 93 | 「快捷键 ›」过去先换到那一类，滚到那一组、描组标题 | `cs:858`、`cs:4774`、`cs:4727` | 已做 |

**D15 缩略图、大卡、图标格子（`ThumbnailRow.swift`）**

| # | mac | Windows | 状态 |
|---|---|---|---|
| 94 | 小缩略图 72 × 46、圆角 6、隔 6，下面的名字 11、选中的半粗 | `Thumb:35`、`Thumb:175`（名字 12 号） | 已有 |
| 95 | 选中圈 2.5、隔 1.5 的缝；按下暗到 0.75、不缩放；换选中只让圈淡入 | `Thumb:185` | 已有 |
| 96 | 左边标题 + 随选项换的一句，换的时候淡一下 | `Thumb:46` | 已有 |
| 97 | 放不下时整排换到下一行、仍靠右 | `Thumb:275` | 已有 |
| 98 | 整行大卡：高 74、等宽、隔 10 | `Thumb:92`；状态屏的样式 `.StatusScreen:211`、提醒方式 `.Reminders:361` | 已做 |
| 99 | 大卡上的图标是这一条自己的，换了图标当场重画 | `Thumb:777`、`Thumb:871` | 已做 |
| 100 | 从下拉、开关换成缩略图的：截图翻译、窗口截图带阴影、便签大小、状态的电源 | `Thumb:656`、`Thumb:637`、`Thumb:741`、`Thumb:842` | 已做 |
| 101 | ←→ 换、读屏念「行名，选项」 | `Thumb:224`、`Thumb:217` | 已有 |
| 102 | 图标格子：28 见方、浅灰底、圆角 6、隔 4、一行 7 个，选中一圈 2 的强调色 | `Emoji:35`（连那一圈 32）、`.Details:162` | 已做 |
| 103 | 识字的两张 | 归 shot 块（`SettingsWindow.Shot.cs` 的 `PicksTextThumbnail`） | 归别的块 |

**D16 D17 通用和它的子页**

| # | mac | Windows | 状态 |
|---|---|---|---|
| 104 | 缺授权时权限、同步、备份那一组排到最前面 | `cs:1032` | 已有 |
| 105 | 权限的页头「都已允许」/「缺 N 项」（橙） | `cs:1191`；麦克风在系统里关着算缺（§2 第 12 条） | 换做法 |
| 106 | 其他 App 的提示：来源那几行只有开关，右键移除，页脚写着 | `.ExternalNotices:69`、`.ExternalNotices:101` | 已做 |
| 107 | 推进行行首 24 的色块：颜色是这一页的（通用的几页都是灰），各自换符号 | `.Subpages:112`、`.Subpages:140` | 已做 |

**D18 剪贴板**

| # | mac | Windows | 状态 |
|---|---|---|---|
| 108 | 选「卡片」时面板位置、展开预览、列表里显示图片、面板大小变灰，当场变 | `cs:2630`、`cs:2697` | 已有 |
| 109 | 历史、自动清空、立即清空不跟功能开关变灰 | `cs:2455`、`cs:2549`、`cs:2603` | 已有 |

**D19 片段**

| # | mac | Windows | 状态 |
|---|---|---|---|
| 110 | 设了关键词的片段一条一行：等宽的关键词靠左，标题靠右；不带「›」 | `.Snippets:111` | 已有 |
| 111 | 整页是插件（侧栏去掉、页底「关于这个插件」） | 归 clip 块 | 归别的块 |

**D20 启动器**

| # | mac | Windows | 状态 |
|---|---|---|---|
| 112 | 开着书签时缩进一行「也搜浏览历史」 | `cs:3429` | 已有 |
| 113 | 使用记录：「清空使用记录…」（危险色）+ 行尾 ⓘ + 页脚，不跟功能开关 | `cs:3193`、`cs:3194` | 补 |
| 114 | 命令和别名：页头「改在启动器里要打的词，关掉用不上的」+ ⓘ「在主界面显示」 | `.LauncherCommands:138` | 补（ⓘ） |
| 115 | 别名撞了，读屏也念 | `.LauncherCommands:682` | 补 |

**D21 翻译（日志 34；`55c4f8d8`）**

| # | mac | Windows | 状态 |
|---|---|---|---|
| 116 | 服务收成一行，行尾写开着的（最多 3 个、再多「A、B、C 等 5 个」），缺配置、一个都没开写橙字 | `Core/SettingsSummary:119`、`.Translate:90` | 已做 |
| 117 | 单测 `translateServicesValue` | `Tests/SettingsIndexTests:409`（期望值照抄） | 已做 |
| 118 | 子页「已添加的服务」，「+」菜单 免费 ｜ 要填密钥 ｜ AI 服务 ▸ | `.Translate:158` | 已做 |
| 119 | 服务详情再深一层，「‹」回到列表 | `.Translate:637`、`cs:727` | 已做 |
| 120 | 翻译历史、导出和清空不跟功能开关 | `.Translate:133`、`.Translate:292` | 已有 |

**D22 截图（日志 34；`e73601de`）**

| # | mac | Windows | 状态 |
|---|---|---|---|
| 121 | 四组：去处 ｜ 拷贝与保存 ｜ 框选与截取 ›、截图历史 › ｜ 按键一行两个入口、「高级…」 | `cs:3911` | 已做 |
| 122 | 行尾「圆角 12 点 · 工具栏靠右」/「直角 · 工具栏居中」 | `Core/SettingsSummary:130` | 已做 |
| 123 | 框选与截取：框选时六行、截下来的图四行 | `cs:4029` | 已做 |
| 124 | 圆角的副标题跟着带不带阴影换 | `cs:4139` 起那一段 | 已做 |
| 125 | 选了晾衣绳而截图历史关着：橙字 +「去打开」 | `cs:3938` | 已有 |
| 126 | 快速保存到、截图历史不跟功能开关 | `cs:3988`、`cs:4009` | 已有 |
| 127 | 「截图里的快捷键…」换到截图与录制那一类 | `cs:4017` | 已做 |
| 128 | 「高级…」七行 | `cs:4267`：Windows 五行，另两行是 shot 块的「叫出晾衣绳前停多久」和不跟的「空闲时释放识字模型」 | 已做 |

**D23–D26 录制、便签、提醒、状态屏、插件的页**

| # | mac | Windows | 状态 |
|---|---|---|---|
| 129 | 录制：保存到不跟功能开关 | `cs:4451` | 已有 |
| 130 | 便签屏幕边缘：开关关着时下面全灰，悬停即打开开着时「悬停预览」灰 | `.Notes:209`、`.Notes:226` | 已有 |
| 131 | 提醒满 50 条：「+」灰着、提示写上限，页脚写满了 | `.Reminders:86`、`.Reminders:120` | 已有 |
| 132 | 重复换了，下面的行跟着换；提醒方式换了，多久收起、进入哪个状态跟着露 | `.Reminders:721` | 已有 |
| 133 | 状态：不遮屏才有「鼠标和触控板也拦」，告示、透出才有「显示时间」 | `.StatusScreen:222`、`.StatusScreen:224` | 已有 |
| 134 | 只剩一个状态时「删除」灰着，写「至少留一个状态。」 | `.StatusScreen:255` | 已有 |
| 135 | 每个插件的设置页最后一组：后台、同步、移除 | `.Plugins:241` | 已有 |
| 136 | 平滑滚动的「恢复默认」只管两条滑杆 | `.SmoothScroll:103` | 已有 |
| 137 | 右键菜单：预览跟着「右键的是什么」换，用不上的行变浅 | `.ExplorerMenu:133`、`.ExplorerMenu:191` | 已有 |

**D27 快捷键（`6c7b45d7`）**

| # | mac | Windows | 状态 |
|---|---|---|---|
| 138 | 顶上四类，只有这一类里有东西的才出 | `cs:4685`、`Core/HotKeyKinds:39` | 已做 |
| 139 | 一组归哪一类，看它打头那个动作的功能在侧栏哪一组 | `Core/HotKeyKinds:25`、`cs:4797` | 已做 |
| 140 | 换一类从顶上看起；键盘换的焦点留在那一排 | `cs:4761` | 已做 |
| 141 | 通用：打开主界面 ｜ 面板里的按键 +「全部恢复默认」｜ 停用名单 | `cs:4742`（「面板里的按键」前面多一行 Windows 自己的「全屏游戏时停用快捷键」） | 已做 |
| 142 | 单测 `hotkeysKinds` | `Tests/SettingsIndexTests:144` | 已做 |
| 143 | 速查表：关着的功能不列 | `Settings/ShortcutsSheet.cs`，这一版只换了色块和字号 | 已有 |

**D28 D29 关于、欢迎引导**

| # | mac | Windows | 状态 |
|---|---|---|---|
| 144 | 版本胶囊、更新日志时间线的圆点和「当前版本」是强调色 | 胶囊 `cs:5316` 本来就是；圆点、「当前版本」原来是品牌粉 `cs:5847` | 补 |
| 145 | 引导不在这一条里，页头照旧是色块 + 标题 | `Ui:1354` 没改 | 归别的块 |

**S18 设置窗真的关掉时退订（Windows 自己的）**

| # | 原来 | 现在 | 状态 |
|---|---|---|---|
| 146 | 空闲回收时窗口真的关掉，挂在一直活着的事件上的没退，关掉的那扇放不掉 | 订的那一处旁边写 `Closed += …`：`cs:330`、`cs:336`、`cs:345`、`cs:338`、`.ExplorerMenu:70`、`.KeepAwake:62`、`.SmoothScroll:33`、`.Scripts:78`；`PeekingCat.Active` `cs:389` | 已做 |
| 147 | 每次建页都挂一份的计时、监听只在换页时停，窗口真的关掉时没人停 | 都放进换页时停的那张表，关窗时也跑一遍：`cs:384`、`.Motion:30`；麦克风插拔 `cs:3863`、应用扫描 `.LauncherApps:239`、「开会、通话时」`.Reminders:159`、保持唤醒 `.KeepAwake:50` | 已做 |

**S19 复查转来的（授权、登录项、名单跟着实际的走）**

| # | mac | Windows | 状态 |
|---|---|---|---|
| 148 | 「登录时自动打开」看系统里实际的登录项，拨完现读一遍；没写成时回到实际的样子 | `cs:1182`、`cs:1122`、`cs:1125` | 补 |
| 149 | 登录项要用户允许时，下面多一行：一句话 + 「打开登录项设置」，没有标题 | `cs:1119`、`App/Autostart:30`（系统「启动」里关着时；§2 第 19 条） | 换做法 |
| 150 | 设置窗拿回键盘就重查：登录项、权限、插件页「要授权」、介绍页「要的授权」 | `cs:370`（通用页）、`.BluetoothSnooze:110`（蓝牙的授权：没问过的不问）、`.BluetoothSnooze:119`（真变了才重建那一页） | 补 |
| 151 | 授权行右边的标记：已授权绿色实心勾，没授权橙色「!」 | `cs:1218`（通用 › 权限、睡眠关蓝牙同一个） | 补 |
| 152 | 四张列表右键的「删除」是 `role: .destructive` | `Ui:491`（`danger`）：网页搜索、翻译服务、提醒、状态 | 补 |
| 153 | 名单的「+」提示「添加 App」；选 App 的框能多选，按钮写 不记录 / 不展开片段 / 停用快捷键 / 添加 / 停用平滑滚动 | `cs:2802`、`cs:2825`、`cs:2827`；字在各处的调用上（49） | 补 |
| 154 | 名单每次从偏好现读再改；同步、导入换了名单，页面跟上 | `cs:2738`、`cs:2753`；`.Pages:66`、`cs:557`、`.HotKeyBlock:23` | 补 |
| 155 | 关于页「这一版改了什么」是正文字号 | `cs:5652` | 补 |
| 156 | 详情页页头那一句变了，旁白不主动念 | `.Details:94` 去掉没生效过的 `LiveSetting`（§2 第 20 条） | 已有 |

### 7.2 逐页：每一行放哪、代码在哪

脚本从两边的登记表和代码生成；「同」= 放的地方和 mac 一样。

**通用**

| mac 的行 | mac 放哪 | Windows | 代码 / 为什么不一样 |
|---|---|---|---|
| 功能 | 页上 | 同 | `cs:1041` |
| 插件 | 页上 | 同 | `cs:1046` |
| 语言 | 页上 | 同 | `.Language:18` |
| 外观 | 页上 | 同 | `cs:1108` |
| 强调色 | 页上 | 同 | `cs:1110` |
| 呼出面板时挤压弹开 | 高级 | 同 | `cs:1389` |
| 触控板触感 | 高级 | — | 不跟：Windows 精确式触控板没有给程序用的触感 |
| 在菜单栏显示图标 | 主界面 | — | 不跟：托盘图标显不显示归系统（设置 › 个性化 › 任务栏），程序藏不了 |
| 图标样式 | 主界面 | — | calm 块（子页改名「托盘」，`SettingsWindow.Home.cs`） |
| 左键点图标 | 主界面 | — | calm 块（同一个子页） |
| 按功能分组 | 主界面 | 同 | `.Home:38` |
| 主界面显示哪些、怎么排 | 主界面 | 同 | `.Home:60`；写作「主界面里的格子」；calm 块把子页改名「托盘」、这一行改名「常用」 |
| 在程序坞显示图标 | 页上 | — | 不跟：只有 macOS 有程序坞 |
| 登录时自动打开 | 页上 | 同 | `cs:1121` |
| 提示停多久 | 页上 | 同 | `cs:1250`；分段 → 下拉 |
| 全屏时藏起来 | 页上 | 同 | `cs:1258` |
| 截图、录屏时藏起来 | 页上 | 同 | `cs:1263` |
| 接收其他 App 发来的提示 | 其他 App 的提示 | 同 | `.ExternalNotices:38` |
| 提示音 | 其他 App 的提示 | 同 | `.ExternalNotices:45` |
| 怎么发 | 其他 App 的提示 | 同 | `.ExternalNotices:104` |
| 辅助功能 | 权限 | — | 不跟：Windows 不用这项授权 |
| 屏幕录制 | 权限 | — | 不跟：Windows 不用这项授权 |
| 麦克风 | 权限 | 同 | `cs:1207` |
| 剪贴板访问 | 权限 | — | 不跟：Windows 不用这项授权 |
| 同步 | 同步 | 同 | `cs:2022`；写作「在几台电脑之间同步」 |
| 其他电脑 | 同步 | 同 | `cs:2176` |
| 设置与数据 | 备份 | 同 | `cs:1376` |
| 每天自动备份 | 备份 | 同 | `cs:1852` |
| 已有的备份 | 备份 | 同 | `cs:1916` |
| 另存一份到 | 备份 | 同 | `cs:1990` |
| 数据目录 | 高级 | 同 | `cs:1401` |
| （Windows 独有）提示显示在 | — | 页上 | `cs:1240`；「提示」第一行：Windows 的提示能放顶部或底部 |
| （Windows 独有）录屏、录音的计时 | — | 页上 | `cs:1274`；「顶部胶囊」组，「提示」后面 |
| （Windows 独有）一小时内的提醒倒数 | — | 页上 | `cs:1279`；同一组 |
| （Windows 独有）正在播放 | — | 页上 | `cs:1285`；同一组 |
| （Windows 独有）跳动条和进度条的颜色 | — | 页上 | `cs:1296`；同一组（mac 在刘海岛页）；**删掉的名单** |
| （Windows 独有）停在胶囊上自动展开 | — | 页上 | `cs:1314`；同一组（mac 在刘海岛页） |
| （Windows 独有）停多久展开 | — | 页上 | `cs:1325`；同一组（mac 在刘海岛页）；**删掉的名单** |
| （Windows 独有）设置与快捷键 | — | 同步 | `cs:2237`；同步子页第一类（mac 有同样的一行，没登记） |
| （Windows 独有）从这台电脑移除 Kitty Tools | — | 页上 | `cs:1157`；「高级…」上面单独一行 |

**剪贴板**

| mac 的行 | mac 放哪 | Windows | 代码 / 为什么不一样 |
|---|---|---|---|
| 保留普通历史 | 页上 | 同 | `cs:2460` |
| 图片最多占用 | 页上 | 同 | `cs:2484` |
| 选中时原地展开预览 | 页上 | 同 | `cs:2635` |
| 列表里直接显示图片 | 页上 | 同 | `cs:2642` |
| 链接显示网页标题和图片 | 页上 | 同 | `cs:2650` |
| 单击条目直接粘贴 | 页上 | 同 | `cs:2524` |
| 面板样式 | 页上 | 同 | `cs:2618` |
| 面板位置 | 页上 | 同 | `cs:2633` |
| 搜索框右边显示收藏和收藏夹 | 页上 | — | clip 块（`SettingsWindow.ClipTabs.cs`，「面板位置」下面） |
| 面板大小 | 高级 | 同 | `cs:2688` |
| 默认粘贴为纯文本 | 页上 | 同 | `cs:2531` |
| 识别图片中的文字，用于搜索 | 高级 | 同 | `cs:2701` |
| 不记录疑似密钥和银行卡号 | 页上 | 同 | `cs:2541` |
| 自动清空普通历史 | 页上 | 同 | `cs:2549` |
| 立即清空普通历史… | 页上 | 同 | `cs:2603` |
| 不记录这些 App 里的复制 | 页上 | 同 | `cs:2512`；写作「不记录这些应用里的复制」；「+ −」到标题右边 |
| （Windows 独有）用 Win+V 打开剪贴板 | — | 页上 | `cs:2432`；「快捷键 ›」下面 |
| （Windows 独有）图片当前占用 | — | 页上 | `cs:2505`；「历史」组第三行（mac 有同样的一行，没登记） |

**片段**

| mac 的行 | mac 放哪 | Windows | 代码 / 为什么不一样 |
|---|---|---|---|
| 打关键词展开片段 | 页上 | 同 | `.Snippets:74` |
| 在这些 App 里不展开片段 | 高级 | 同 | `.Snippets:163`；写作「在这些应用里不展开片段」 |

**启动器**

| mac 的行 | mac 放哪 | Windows | 代码 / 为什么不一样 |
|---|---|---|---|
| 呼出时切到英文输入法 | 高级 | 同 | `cs:3156` |
| 面板位置 | 页上 | 同 | `cs:3093` |
| 面板大小 | 高级 | 同 | `cs:3163` |
| 启动器里的按键 | 页上 | 同 | `cs:3146` |
| 应用别名 | 页上 | 同 | `cs:3139`；写作「应用」 |
| 桌面、文稿、下载、iCloud 云盘 | 页上 | 同 | `cs:3126`；写作「建了索引的位置」 |
| 搜索范围 | 页上 | — | launch 块（`SettingsWindow.FileScope.cs`，「文件搜索」最后一行） |
| 另外搜这些文件夹 | 搜索范围 | — | launch 块（同一个子页里） |
| 浏览器书签与历史 | 页上 | 同 | `cs:3105` |
| 网页搜索与快捷链接 | 页上 | 同 | `cs:3140` |
| 脚本命令 | 页上 | 同 | `.Scripts:56` |
| 启用脚本命令 | 脚本命令 | 同 | `.Scripts:97` |
| 怎么写脚本 | 脚本命令 | 同 | `.Scripts:127` |
| 让 AI 来写 | 脚本命令 | 同 | `.Scripts:128` |
| 脚本文件夹 | 脚本命令 | 同 | `.Scripts:131` |
| 其他文件夹 | 脚本命令 | 同 | `.Scripts:170` |
| 把脚本文件拖到这里导入 | 脚本命令 | 同 | `.Scripts:172` |
| 命令和别名 | 页上 | 同 | `.LauncherCommands:58` |
| 搜索快捷指令 | 页上 | — | 不跟：快捷指令是 macOS 的；mac 也放进了删掉的名单 |
| 空搜索框里列出常用 | 页上 | 同 | `cs:3097` |
| 清空使用记录… | 高级 | 同 | `cs:3193` |
| （Windows 独有）装了 Everything 并且它在运行时用它搜 | — | 页上 | `cs:3127`；「文件搜索」组，在「Windows 建了索引的位置」下面 |

**翻译**

| mac 的行 | mac 放哪 | Windows | 代码 / 为什么不一样 |
|---|---|---|---|
| 第一语言 | 页上 | 同 | `.Translate:85` |
| 第二语言 | 页上 | 同 | `.Translate:86` |
| 译文字号 | 高级 | 同 | `.Translate:342` |
| 查单个词时显示系统词典的释义 | 查词与朗读 | — | 不跟：Windows 没有系统词典的接口 |
| 查单个词时大模型按词典回答（读音、词性、例句） | 查词与朗读 | 同 | `.Translate:201` |
| 系统词典的中文释义 | 查词与朗读 | — | 不跟：同上 |
| 英文单词发音 | 查词与朗读 | 同 | `.Translate:224` |
| 朗读速度 | 查词与朗读 | 同 | `.Translate:239` |
| 浮窗位置 | 页上 | 同 | `.Translate:76` |
| 面板大小 | 高级 | 同 | `.Translate:345` |
| 翻译前把同一段里的换行接起来（适合 PDF 复制的文字） | 高级 | 同 | `.Translate:352` |
| 复制即译 | 页上 | 同 | `.Translate:96` |
| 自动复制译文 | 页上 | 同 | `.Translate:104` |
| 截图翻译 | 页上 | 同 | `.Translate:110`；下拉 → 两张缩略图 |
| 截图翻译时复制识别出的原文 | 页上 | 同 | `.Translate:118` |
| 记录翻译历史 | 历史 | 同 | `.Translate:250` |
| 历史最多保留 | 历史 | 同 | `.Translate:260`；**删掉的名单**：没改过不出 |
| 导出和清空 | 历史 | 同 | `.Translate:292` |
| 翻译浮窗里的按键 | 页上 | 同 | `.Translate:138` |
| 翻译服务 | 翻译服务 | 同 | `.Translate:164`；原来在页上；一行推进子页 |

**截图**

| mac 的行 | mac 放哪 | Windows | 代码 / 为什么不一样 |
|---|---|---|---|
| 快速保存到 | 页上 | 同 | `cs:3988` |
| 截图拷贝为 | 页上 | 同 | `cs:3978` |
| 识字 | 页上 | — | shot 块（`SettingsWindow.Shot.cs`，「截图拷贝为」下面） |
| 截图圆角 | 框选与截取 | 同 | `cs:4139`；原来在页上 |
| 截图时播放快门声 | 页上 | 同 | `cs:3996` |
| 截图带上鼠标指针 | 框选与截取 | 同 | `cs:4155`；原来在高级 |
| 截图、录屏时隐藏桌面图标 | 框选与截取 | 同 | `cs:4162`；原来在高级 |
| 存成 JPG | 高级 | 同 | `cs:4273` |
| Retina 屏按 1 倍大小存 | 高级 | 同 | `cs:4279`；写作「高缩放的屏按 100% 大小存」 |
| 窗口截图带阴影 | 框选与截取 | 同 | `cs:4143`；原来在高级；开关 → 两张缩略图 |
| 延时截图倒数 | 高级 | 同 | `cs:4288` |
| 保留截图历史 | 历史 | 同 | `cs:4175` |
| 保留 | 历史 | 同 | `cs:4203` |
| 最多占用 | 历史 | 同 | `cs:4219` |
| 打开截图历史… | 历史 | 同 | `cs:4261` |
| 现在清空… | 历史 | 同 | `cs:4261` |
| 传到哪 | 上传 | — | upload 块（`SettingsWindow.Upload.cs`，「上传 ›」在「截图历史 ›」下面） |
| 截完自动上传 | 上传 | — | upload 块（同一个子页里） |
| 链接拷贝成 | 上传 | — | upload 块（同一个子页里） |
| 框选时显示操作提示 | 框选与截取 | 同 | `cs:4090`；原来在高级 |
| 框选时的放大镜 | 框选与截取 | 同 | `cs:4038`；原来在高级 |
| 工具栏位置 | 框选与截取 | 同 | `cs:4049`；原来在高级 |
| 框选时保持屏幕原色 | 框选与截取 | 同 | `cs:4077`；原来在高级 |
| 只冻结鼠标所在的屏幕 | 框选与截取 | 同 | `cs:4084`；原来在高级 |
| 悬停时识别 | 框选与截取 | 同 | `cs:4060`；原来在高级 |
| 截完图放哪 | 页上 | 同 | `cs:3951` |
| 叫出晾衣绳 | 页上 | — | shot 块（「截完图放哪」下面） |
| 叫出晾衣绳前停多久 | 高级 | — | shot 块（高级 ›「计时」） |
| 钉图上的字可以直接选 | 高级 | 同 | `cs:4327` |
| 识字后把同一段里的换行接起来 | 高级 | 同 | `cs:4316` |
| 空闲时释放识字模型 | 高级 | — | 不跟：识字是系统自带的组件，没有要放掉的模型（`PLAN-v44` 定过） |
| 框选、标注、长截图和录屏的按键 | 页上 | 同 | `cs:4020` |
| 截图里的快捷键… | 页上 | 同 | `cs:4020`；和上一行并成一行，右边两个按钮 |

**录制**

| mac 的行 | mac 放哪 | Windows | 代码 / 为什么不一样 |
|---|---|---|---|
| 保存到 | 页上 | 同 | `cs:4451` |
| 帧率 | 高级 | 同 | `cs:4488` |
| 清晰度 | 页上 | 同 | `cs:4372` |
| 编码 | 高级 | — | 不跟：HEVC 是用户定过不跟的，只剩一种编码就没有这一行 |
| 开始前倒数 | 页上 | 同 | `cs:4384` |
| 显示光标 | 页上 | 同 | `cs:4391` |
| 麦克风 | 页上 | 同 | `cs:3844`；写作「录哪个麦克风」；Windows 另有一个「麦克风」开关，这一行叫「录哪个麦克风」 |
| 显示按键时 | 页上 | 同 | `cs:4412` |
| 来源 | 页上 | 同 | `cs:4438` |
| 按快捷键后立即开始录音 | 高级 | 同 | `cs:4505` |
| 录屏和录音的按键 | 页上 | 同 | `cs:4477` |
| （Windows 独有）显示按键 | — | 页上 | `cs:4401`；「录屏」组，「显示光标」下面（mac 只在录制条上） |
| （Windows 独有）系统声音 | — | 页上 | `cs:4420`；mac 只在录制条上 |
| （Windows 独有）麦克风 | — | 页上 | `cs:4427`；开不开麦克风，「录屏」组最后一行（mac 只在录制条上） |
| （Windows 独有）录屏、录音另存在 | — | 页上 | `cs:4471`；只有升级上来、以前分开存的才出 |
| （Windows 独有）显示点按 | — | 高级 | `cs:4496`；mac 只在录制条上 |
| （Windows 独有）截图、录屏时隐藏桌面图标 | — | 高级 | `cs:4503`；和截图「框选与截取」里那一行同一个设置 |

**便签**

| mac 的行 | mac 放哪 | Windows | 代码 / 为什么不一样 |
|---|---|---|---|
| 正文字号 | 页上 | 同 | `.Notes:42` |
| 行距 | 页上 | 同 | `.Notes:46` |
| Markdown 样式 | 页上 | 同 | `.Notes:49` |
| 在屏幕边缘显示便签 | 屏幕边缘 | 同 | `.Notes:95` |
| 位置 | 屏幕边缘 | 同 | `.Notes:133` |
| 显示器 | 屏幕边缘 | 同 | `.Notes:148` |
| 样式 | 屏幕边缘 | 同 | `.Notes:163` |
| 大小 | 屏幕边缘 | 同 | `.Notes:169` |
| 感应范围 | 屏幕边缘 | 同 | `.Notes:173` |
| 一直展开 | 屏幕边缘 | 同 | `.Notes:179` |
| 不显示药丸 | 屏幕边缘 | 同 | `.Notes:188` |
| 悬停预览 | 屏幕边缘 | 同 | `.Notes:191`；**删掉的名单**：没改过不出 |
| 悬停即打开 | 屏幕边缘 | 同 | `.Notes:193` |
| 盖在全屏 App 上 | 屏幕边缘 | 同 | `.Notes:212`；写作「盖在全屏程序上」 |
| 便签大小 | 屏幕边缘 | 同 | `.Notes:215`；下拉 → 四张缩略图 |
| 全部便签 | 页上 | 同 | `.Notes:56` |
| 便签的按键 | 页上 | 同 | `.Notes:72` |
| 导出为 Markdown | 页上 | 同 | `.Notes:66` |
| 从 Markdown 导入 | 页上 | 同 | `.Notes:69` |

**提醒**

| mac 的行 | mac 放哪 | Windows | 代码 / 为什么不一样 |
|---|---|---|---|
| 提醒 | 页上 | 同 | `.Reminders:97`；「+」到标题右边，没有「−」 |
| 「稍后」推多久 | 页上 | 同 | `.Reminders:130` |
| 专注模式开着时，到点的提醒 | 页上 | — | 换成下面「开会、通话时」：Windows 没有公开接口读「请勿打扰」（`MAC-DIFF.md`） |
| 开会、通话时也算专注模式 | 页上 | 同 | `.Reminders:153`；写作「开会、通话时，到点的提醒」；Windows 上这一组只有它和「现在是不是在开会」 |

**状态屏**

| mac 的行 | mac 放哪 | Windows | 代码 / 为什么不一样 |
|---|---|---|---|
| 状态 | 页上 | 同 | `.StatusScreen:76`；「+」到标题右边，没有「−」 |
| 按快捷键直接进入排在最前面的状态 | 页上 | 同 | `.StatusScreen:95` |
| 告示上的动画 | 页上 | 同 | `.StatusScreen:106`；**删掉的名单**：没改过不出 |
| 自动下载动画表情 | 页上 | 同 | `.Details:283` |
| 怎么退出 | 页上 | 同 | `.StatusScreen:119` |
| 有人碰键盘或鼠标时显示怎么退出 | 页上 | 同 | `.StatusScreen:121`；**删掉的名单**：没改过不出 |

**保持唤醒**

| mac 的行 | mac 放哪 | Windows | 代码 / 为什么不一样 |
|---|---|---|---|
| 现在 | 页上 | 同 | `.KeepAwake:38` |
| 屏幕也不熄 | 页上 | 同 | `.KeepAwake:67` |
| 按时段自动保持唤醒 | 页上 | 同 | `.KeepAwake:86` |
| 这些 App 开着时 | 页上 | 同 | `.KeepAwake:171` |
| 锁屏后停 | 页上 | — | input 块（「自动停」，在「这些 App 开着时」后面） |
| 电量低时停 | 页上 | — | input 块（同一组） |

**睡眠关蓝牙**

| mac 的行 | mac 放哪 | Windows | 代码 / 为什么不一样 |
|---|---|---|---|
| 只在合上盖子时关 | 页上 | 同 | `.BluetoothSnooze:32` |
| 醒来时重新打开蓝牙 | 页上 | 同 | `.BluetoothSnooze:40` |

**平滑滚动**

| mac 的行 | mac 放哪 | Windows | 代码 / 为什么不一样 |
|---|---|---|---|
| 平滑程度 | 页上 | 同 | `.SmoothScroll:61` |
| 滚动距离 | 页上 | 同 | `.SmoothScroll:70` |
| 快速拨时滚得更远 | 页上 | — | input 块（「滚动」组） |
| 左右滚动也平滑 | 页上 | — | input 块（「滚动」组） |
| 按住 ⌥ 时 | 页上 | — | input 块（「修饰键」组，Windows 上是 Alt） |
| 按住 ⌃ 时 | 页上 | — | input 块（同一组，Windows 上是 Win：Ctrl + 滚轮是缩放，固定交给程序） |
| 鼠标上下反向 | 页上 | 同 | `.SmoothScroll:118` |
| 鼠标左右反向 | 页上 | 同 | `.SmoothScroll:124` |
| 在这些 App 里停用 | 页上 | 同 | `.SmoothScroll:171`；写作「在这些程序里停用」 |
| 屏幕边上的滚轮 | 页上 | 同 | `.SmoothScroll:132` |

**App 快捷键**

| mac 的行 | mac 放哪 | Windows | 代码 / 为什么不一样 |
|---|---|---|---|
| 按住一个键叫出来 | 页上 | 同 | `.AppShortcuts:23` |
| 按哪个键 | 页上 | 同 | `.AppShortcuts:42` |
| 按住多久 | 页上 | 同 | `.AppShortcuts:55` |

**资源管理器右键**

| mac 的行 | mac 放哪 | Windows | 代码 / 为什么不一样 |
|---|---|---|---|
| 访达右键 | 页上 | 同 | `.ExplorerMenu:74`；写作「资源管理器右键」 |
| 右键菜单 | 页上 | 同 | `.ExplorerMenu:79` |
| 菜单里显示图标 | 页上 | 同 | `.ExplorerMenu:94` |
| 压缩时跳过 | 页上 | 同 | `.ExplorerMenu:120` |
| 「移动到」「复制到」的常用文件夹 | 页上 | — | 不跟：右键菜单放哪些项照 `ExplorerMenuRules` 定过的，没有「移动到」「复制到」 |
| 在 App 中打开 | 页上 | — | 不跟：同上，资源管理器自己有「打开方式」 |
| 模板文件夹 | 高级 | — | 不跟：同上，资源管理器自己有「新建」 |
| 在访达里用 ⌘X 剪切、⌘V 移动 | 高级 | — | 不跟：资源管理器本来就能 Ctrl+X 剪切、Ctrl+V 移动 |
| 解压后把压缩包移到废纸篓 | 高级 | 同 | `.ExplorerMenu:47`；写作「解压后把压缩包移到回收站」 |

**快捷键**

| mac 的行 | mac 放哪 | Windows | 代码 / 为什么不一样 |
|---|---|---|---|
| 截图时：标注工具 | 页上 | 同 | `.ShotKeys:32` |
| 截图时：出图和操作 | 页上 | 同 | `.ShotKeys:40` |
| 面板里的按键 | 页上 | 同 | `cs:4754` |
| 在这些 App 里停用 | 页上 | 同 | `.HotKeyBlock:26`；写作「在这些应用里停用」 |
| 输密码时加按 ⌃ | 页上 | — | 不跟：安全输入只有 macOS 有 |
| 鼠标按键 | 页上 | — | input 块（「面板里的按键」和停用名单之间） |
| （Windows 独有）全屏游戏时停用快捷键 | — | 页上 | `cs:4746`；在 mac「输密码时加按 ⌃」那个位置 |

**关于**

| mac 的行 | mac 放哪 | Windows | 代码 / 为什么不一样 |
|---|---|---|---|
| 自动检查更新 | 页上 | 同 | `cs:5381` |
| 在后台下载新版本，退出时安装 | 页上 | 同 | `cs:5382` |
| 抢先体验 | 页上 | 同 | `cs:5405`；副标题现在是「先收到还没正式发布的版本」，log 块合进来换成 mac 那句「先收到测试版，一天可能有好几版」 |
