# Kitty Tools Windows 版：第四十九版方案（launch 块：启动器与翻译，跟上 mac 0.12.0）

2026-12-23。PLAN-v47 §2 分给 launch 块的：mac 0.12.0 更新日志第 13、17、27、43、88、89 条，第 90 条（空状态的猫）里翻译那几处，
第 91、92 条（六种颜色、六档字号）在启动器和翻译里的落实，打字性能那几个提交，再加几笔旧账。
规格在 `reference/mac-0.12/a2-launcher-translate.md`，下面写的 L1.1、T3.5 这种编号就是它的。

**状态：在 Mac 上写的，没编译、没跑单测、没上机。** 跑过的只有静态检查：漏翻检查（`tools/l10n-mac.py --leaks`）没有输出，变量作用域、参数个数、写死的字号各查了一遍；
阿里云的签名另外用 Python 按同一套规则算过，两组测试向量一字不差。

分支 `claude/win-v47-launch`（从 `claude/win-v47` 的 `d20f762e` 切）：`88fe1bfb` `dbb5f9f5`（规格）、`be043b80`（启动器：种类、打字、旧账）、`8c2db1d2`（搜索范围）、`7d299eca`（阿里云、色块）、
`a6b91e2c`（盖回字号）、`d013a692`（在浮窗里看、单词走浮窗、新装默认）、`f263bc01`（原文框）、`76dd8409`（翻译日志）、`3a83ebab`（猫、字号、截图自检）、`a5bfb5a3` `9d56ff37`（再过一遍的收尾）、`9a59d7be`（启动器 Ctrl+K 的图标、色块、列表脚本行）、`9ae43c6f` `4545f0fa`（启动器的「更新到 x」）、`ed43afc4`（复查转来的六条），最后一个提交是这份方案。

交接 R257–R264（§3），手测 3530–3589（§4）。设置同步：**Shared +0、C 组 +0**（只多一个 `launcherFileFolders`，留在这台电脑、不导出不同步）；没有迁移（`Settings.Version`、`Schema.Steps` 没动），没有用临时热键号。
mac 对照一律用提交 `f50c5fbe`（0.12.0）；mac 路径省略 `macos/KittyTools/`，Windows 路径相对 `windows/KittyTools/`，`Core/` 指 `windows/KittyTools.Core/`。

## 1. 逐条对照

| # | mac（提交） | Windows 原来 | 怎么做 | 规模 | 交接 |
|---|---|---|---|---|---|
| 88 | 启动器里的应用不再逐行写「应用」，底栏左边平时空着（`19290123` A4） | 每一行右边都写种类，底栏左边一直画着色块和种类名 | **照做**：应用那几行右边空着，读屏照旧念「计算器，应用」；底栏左边只在有就地提示、多选、「更新到 x」和脚本那两页时才有东西 | 小 | R257 |
| — | 启动器打字变慢的几处根因（`c0771178` `af032137`，`4de580a6` 里的一部分） | 同样的毛病有四处：搜的词对几百项各折叠、切词一遍；设置项的搜索词每打一个字现算；内置动作那张表每打一个字整张重建；慢慢打字时面板高度一段接一段做动画。另有两处是 Windows 自己的：每打一个字都在界面线程上看用过的路径还在不在（外接盘休眠、网络盘断了要卡几秒）；脚本旁边的图片每次都看修改时间 | **照做**，自己的两处一起修。「整张英文表重读」和「按字节比」不适用：英文表是进程里的字典，字符串本来就按码元比 | 中 | R257 |
| 17 | 文件搜索能另加文件夹和外接盘（`fee00e1d`，issue #107） | 本来就搜整个 Windows 搜索索引，开着 Everything 时搜全部本地盘；搜不到的是没进索引的盘（外接盘、网络盘），和被当成系统位置挡掉的文件夹 | **照做**：设置 › 启动器「文件搜索」多一行「搜索范围 ›」；`open`、`find`、空格开头的搜索都搜另加的文件夹，不在索引里的现扫（限时、限量、能取消），盘没接上自动跳过 | 大 | R258 |
| — | `port` 的行写项目文件夹（旧账） | 只写「node · PID 4321」，几个 node 分不清 | **照做**，主界面端口那一页的读法直接用 | 小 | R259 |
| — | 「在文件里搜「x」」只在上面一行都没有时才出（旧账，mac `head.isEmpty`） | 只看应用、书签有没有，上面有时区、计算那一行时照样出 | **照做** | 小 | R259 |
| 27 | 翻译服务加阿里云翻译（`dede4f33`） | 没有 | **照做**：请求、签名、语言码、错误码是 Core 的纯函数，测试向量照抄 mac；两格密钥只进凭据管理器；设置、导出、同步、图标、搜索词都接上 | 大 | R260 |
| — | 服务色块的颜色和首字（旧账，mac `ServiceTile`） | 几家的颜色不一样；自己加的 AI 首字写成「Gpt」「Az」「An」 | **照做**，改成和 mac 同一张表 | 小 | R260 |
| 13 | 译文卡片上一键「在浮窗里看」；只截到一个词时自动走浮窗；新装默认盖回原图（`f1cd7768`） | 都没有；新装默认是「在浮窗里看」 | **照做**；两三个词的词组不自动走（§2 第 5 条） | 中 | R261 |
| 43 | 盖回原图时多行段的字号按像素量（`c8e486a1`） | **有同样的毛病**：多行段不量字的高，字号按识字给的行框乘 0.95 还原，行框忽高忽低时一段大一段小 | **照做** | 小 | R261 |
| 89 | 原文框跟着字数长，按钮有字才出现（`19290123` A5） | 定高 76，按钮一直在 | **照做** | 中 | R262 |
| 90 | 空状态换成探头猫（`19290123` C2） | 符号加两行字 | **照做**：翻译浮窗、「还没有翻译历史」「还没有收藏」三处；搜不到、出错、没有服务照旧是符号 | 小 | R263 |
| 91 | 功能颜色收成六种（`d46bb93a`） | 底子已经接好（`Theme.Family`） | 启动器和翻译逐处核过，都从那里取，没有要改的 | — | — |
| 92 | 字号收成六档（`d46bb93a` A6） | 启动器行标题 14（mac 15 对应 16），翻译各处 11–14 混着写 | **照做**：启动器、翻译浮窗、结果卡、翻译历史都从 `Theme.Size` 取 | 小 | R263 |
| — | 启动器面板、翻译浮窗、翻译历史对着 `f50c5fbe` 整个再过一遍 | — | 又找到二十来处，都改了：启动器的列在 R257 后半（内置命令按 Ctrl+K，第一行的图标画成了一串字；五个内置动作是灰底齿轮；列表脚本的行动词写错），翻译的列在 R263 | 中 | R257 R263 |
| — | 启动器每次执行、每次翻译各记一行日志（`8598600b`） | 启动器没有；翻译成功和失败都不记 | **照做**，只记种类和数字 | 小 | R264 |
| 16 | 启动器搜得到开着的窗口（`4de580a6`） | — | windows 块做（`LauncherModel.Windows.cs`），合并办法在 R264 | — | R264 |
| 34 40 | 设置里翻译服务收成一行（`55c4f8d8`）；少 26 个选项（`d277d0d0`，含「搜索快捷指令」「历史最多保留」） | — | settings 块做 | — | — |
| — | 系统翻译写明离线（`9f27f97a`） | Windows 没有系统自带的翻译接口，没有这个服务 | **不适用** | — | — |
| — | 翻译浮窗静止时不重画（`dba10978`）、启动器行的身份（`cc797303`） | 列表和卡片是自己建的元素，没有 SwiftUI 那一层重画 | **不适用** | — | — |

## 2. 替用户定的

1. **「搜索范围」在 Windows 上只补搜不到的那两种。** mac 平常只搜主目录，Windows 平常搜整个索引，所以另加的文件夹只在两种情况下有用：不在索引里（外接盘、网络盘、没让系统索引的盘），或者在平常不要的系统位置里（Program Files、AppData 里的某个文件夹）。行尾和页头因此写「没有另加的文件夹」/「另加了 N 个文件夹」，不写 mac 的「只搜主目录」。
2. **不在索引里的文件夹现扫，不建自己的索引。** 每个文件夹一条线，最多 4 秒、20 万个条目、32 层；别处搜到的先列出来，扫完再补进去；接着打字就取消。断了的网络盘只卡住它自己那条线，那条线没回来之前不再起第二条。代价是文件特别多的盘列不全，ⓘ 里写明了；代码里留了 `ponytail:` 注释，嫌慢时改成一次呼出里记住扫过的名字。
3. **加整块盘时，盘上的 Program Files 这类系统目录照旧不要；点名加的文件夹在里面就算。** 加「D:\」的人要的是盘上自己的文件；专门点进 `C:\Program Files\某程序` 去加的人就是要搜它。node_modules、build 这类目录两种情况都不要（同 mac）。
4. **「＋」打开的窗口没有说明文字。** mac 的打开面板上有一句「选中的文件夹连同子文件夹都会被搜到」，Windows 的系统窗口没有放这句话的地方，写在 ⓘ 里。mac 那条「系统可能会问一次能不能访问」是 macOS 的授权，不要了。
5. **自动走浮窗只认单个词。** mac 还认系统词典里有的两三个词的词组（ice cream）；Windows 没有系统词典，要认就得每次先问一遍有道词典、多等一次网络，不值得。词组照旧盖回，卡片上一键能换到浮窗。条件和 mac 一样：查单词时按词典回答开着，或者启用着有道词典。
6. **火山引擎和腾讯云原来多半签名对不上，顺手修了。** 发请求时 Content-Type 设了两遍，发出去是「a, a」，这两家把它签进了签名。现在只写一次、和签的那份一字不差。我没有它们的密钥，没法证实原来真的坏着，要有密钥的人测一次（R260）。
7. **百度、有道超过长度上限的说法改成和 mac 一样**（「原文超过这个服务的长度上限（N 字）」，算服务的问题、给「重试」）；原来各写各的。
8. **阿里云只用华东 1（杭州）的接入点**（同 mac）；「时间不准」那句写「这台电脑」。
9. **服务色块的字用最粗一档的界面字体，下半截按 0.85 压暗。** mac 是圆体字、按感知色彩混 15% 的黑，Windows 没有这两样。
10. **原文框和 mac 差这几处**：框比 mac 高 2（自己留一圈透明的边画焦点环）；占位回来时直接出来、不淡入（系统自带的占位）；窄了末尾省略、不折行，英文占位只写「Type or paste text, Enter to translate」，换行那半句不提。
11. **卡片标题行高 20**（mac 18）：14 号字的一行要 19，18 会裁掉下伸的笔画。
12. **用缓存的长译文停在开头。** mac 卡片刚出来时也停在开头；卡片已经在、下一段又正好用缓存时，会一下滚到最底下。Windows 两种都停在开头：整段一下子出来的，从头看更顺。大模型边写边出的照旧跟到底。
13. **「从小放大」一处都没做**：calm 块统一定，它做完以后这一块的按钮自动跟上。
14. **「重新翻译」转一圈用 0.6 秒、不回弹。** mac 是系统符号自带的旋转，没写时长；Windows 现成的曲线里不回弹的最长 0.34 秒，转一整圈太快、看不清。

## 3. 交接（要 Windows 那边做的）

### R257 启动器：种类、底栏、打字性能
- **改了什么**：`Launcher/LauncherRowView.cs`（应用的种类给空串，读屏名照旧带）；`Launcher/LauncherPanel.xaml.cs`（`UpdateFooter` 左边平时空着；`AnimatesHeight` 换成「离上一个字不到 0.2 s 就直接到位」）；`Shell/Ui/PanelFooter.cs`（状态字空着时连间距一起收，「更新到 x」贴着左边线）。
  打字：`Core/LauncherMatch.cs`（`LauncherQuery`：搜的词一次按键只折叠、切词一遍）；`Core/SettingsIndex.cs`（标题、搜索词折好存着，`Prepare` 开机闲下来在后台先算）；`Core/MenuSearch.cs`；`Launcher/LauncherActions.cs`（`Terms`：每条动作的搜索名只算一次）；`Launcher/SettingsPages.cs`；`Launcher/LauncherUsage.cs`；`Launcher/ScriptLibrary.cs`（图片的修改时间一次呼出看一遍）；
  新 `Launcher/PathFacts.cs`（用过的路径还在不在、是不是文件夹，在线程池里看，界面线程只读上一次看到的）；`Launcher/LauncherModel.cs` 的 `Prewarm`、`CheckPaths`，由 `Shell/ShellRuntime.cs` 开机闲下来时调。
- **再过一遍找到的**（`9a59d7be`）：
  - **Ctrl+K 和右键菜单第一行的图标画成了一串字**（`41bb4286` 起就有，内置动作、cb、fy、菜单项、保持唤醒、「添加…插件」、状态屏都中）：菜单里是字体图标，给的却是色块用的功能图标（一串「F1 M…」路径数据）。`Launcher/LauncherModel.cs` 另给一张「做什么」的图标表 `ActionGlyph`，都是 Segoe 的码点。
  - 内置动作的色块（`Launcher/LauncherActions.cs`）：延时截图、暂停录制、新建提醒、新建脚本、复制脚本写法说明以前漏在表外，是灰底齿轮；复制即译、关闭全部钉图、退出和托盘菜单里换成同一个图标。**以后加内置动作，`GlyphOf`、`FamilyOf` 两张表都要写。**
  - 色块（`Shell/Ui/KindTile.cs`）：计算是「=」，进程和脚本是终端，「打开 Windows 搜索设置」是齿轮、右边写「设置」（`Core/PanelFooterText.cs`）；主界面上脚本的格子跟着变成终端（`Launcher/LauncherCommandKeys.cs`）。
  - 列表脚本的行：底栏写「打开」「粘贴」（以前写「运行」），行右边写「网址」「文件」；Ctrl+Enter 复制网址 / 在资源管理器中显示 / 只复制；Ctrl+C 认脚本给的 `text.copy`（以前解析了没用）。自己的脚本 Ctrl+Enter 在资源管理器中显示，Ctrl+C 复制路径。
  - Ctrl+K 的顺序和图标：「在终端中打开」归第一组；脚本的编辑、改别名、关掉接在打开后面；取消收藏、改别名、关掉这条命令、补全到搜索框、打开方式各用自己的图标。
  - 底栏的「更新到 x」和「检查更新」那一行（`9ae43c6f`，mac `UpdateBarHint`；log 块复查第 1、11、33 条里启动器这几处）：安装目录写不进去时写「到发布页下载 x」，点了开发布页，底栏那一枚悬停写原因，那一行写在副标题里（行上没有悬停说明，mac 也没有）；能换的悬停写「有新版本：下载并安装 x，装好自动重新打开」。
    点的时候不看 `AutoUpdater.IsBusy`：后台正下着时以前点了没反应，`StartAsync` 自己认得这种。log 块把 `IsBusy` 的意思改掉以后也不用再动。
- **复查主界面那一块时转来的六条，都做了**（编号是那份复查里的）：
  - 27 动作菜单的顺序：「在终端中打开」归第一组、脚本的编辑和改别名接在打开后面，上一段已经改了；这次 `ActionsFor` 末尾再按节稳定排一遍，以后加一项放错了先后，也不会把一节拆成两段。
  - 28 勾着几个时（`Launcher/LauncherModel.cs` 的 `RunMany`、`ManyTitle`、`ActionsForMany`）：Enter 和单个一个分法——「find」里一起在资源管理器中显示、Ctrl+Enter 才是打开，别处反过来；底栏和 Ctrl+K 的字跟着对调，写成「打开 N 个」「在资源管理器中显示 N 个」「移到回收站」。
    右键点在勾着的行上，出来的也是对这几个的动作（mac 一样），点别的行还是那一行的。
  - 6 「延时截图」是时钟，「暂停录制 / 继续录制」是暂停。设置 › 快捷键里的这两个由 calm 块换了（`80f2689f`），两边是同一对图标。
  - 26 「打开主界面」认「全部功能」「main window」。同一张表里比 mac 少的搜索词一起补了：延时截图（定时、倒计时）、暂停录制（暂停录屏、暂停录音…）、快速记一条和屏幕边缘的便签（便签、侧边）、保持唤醒（屏幕常亮、caffeine）、识字（QR）、暂停记录剪贴板（recording）。
    单测 `L10nTests` 的白名单跟着加了五个词。
  - 23 按住 Ctrl 滚动后马上松开，新露出来的行不再留着键帽（`Launcher/LauncherListView.cs`，先放进列表再露键帽）。
  - 30 翻译卡片的「重新翻译」点一下图标转一圈（`Translate/TranslateCardView.cs`；共用的 `Shell/Motion.cs` 的 `RotateTo` 多一个可以不给的参数）。
- **先核对**：`PlanV49LauncherTests` 和原有的 `LauncherMatchTests`、`AppNamesTests`、`SettingsIndexTests`、`SettingsDiscoverabilityTests`、`AppShortcutsTests`（里面有搜菜单项）全过——排序和命中的规则一条没改，只是少算几遍，挂了就是改坏了，别改期望值。
  `PanelFooter` 剪贴板、便签快速记一条、选状态的面板也在用，看一眼它们左边的字和按键提示有没有挪位。新起的 `PathFacts` 第一次还没看完时把路径都当成在着的文件，看完有变才重排一次。
  截图自检的 `glyphs` 那张里新用到的十个图标（E700 E751 E7AC E7FD E8D9 E94E EA86 EC32 ECE4 EDA2）都画得出来，不是方框、不是空白；Windows 10 上也看一遍（那边退到 Segoe MDL2 Assets，九个查过两套字体的表都有，EDA2 早就在用）。
- **要你们做**：手测 3530–3537。旧手测要跟着改的：**1961** 补一句「「find」里勾着几个时反过来：Enter 一起在资源管理器中显示，Ctrl+Enter 一起打开」；**1962** 里 Ctrl+K 的字改成「打开 N 个 / 在资源管理器中显示 N 个 / 复制路径 / 拷贝文件 / 复制终端写法的路径 / 移到回收站」；
  **2395**、**2398** 里「把这 3 项移到回收站」「把这 N 项移到回收站」都改成「移到回收站」；**2994a** 补一句「「find」里右边是「在资源管理器中显示 1 个 ↩」」。

### R258 启动器：搜索范围
- **改了什么**：名单 `App/Settings.Launch.cs` 的 `LauncherFileFolders`；规矩 `Core/FileScope.cs`（新）、`Core/FileSearchFilter.cs`（`IsExcluded` 多收一份名单）、`Core/FileSearchHints.cs`（一个都没搜到时说搜了哪些地方；整块加进来的盘不再说「不在索引里」）；
  搜 `Launcher/LookupServices.cs`（`UncoveredAsync` 挑出没收着的、`WalkScopesAsync` 现扫）、`Launcher/EverythingSearch.cs`（`CoversAsync`）、`Core/EverythingIpc.cs`（`InsideText`）、`Launcher/SearchIndexStatus.cs`；
  界面 `Settings/SettingsWindow.FileScope.cs`（新）；搜索词在 `Core/SettingsIndex.cs`。单测 `FileScopeTests`、`FileSearchHintsTests`、`EverythingIpcTests`，`SettingsSyncTests` 里登记成只留本机的。
- **先核对**：
  - 编译：`FolderPicker.PickMultipleFoldersAsync` 是 Windows App SDK 2.0 起才有的接口（按公开的接口定义核过，仓库引用的是 2.3.12）。真编不过就换成 `PickSingleFolderAsync`，一次加一个。
  - 日志 `files.search … scopes=a/b`：b 是名单里一共几个，a 是这次要现扫的。加一个 Windows 搜索已经索引的文件夹，a 应该是 0；开着 Everything 时加一个它收了的，也应该是 0（靠 `parent:"路径"` 问它里面有没有东西，这个写法没在真的 Everything 上试过）。
  - 映射成盘符的网络盘断开时，`DriveInfo.GetDrives()` 里还有没有它。还有的话，它会显示成接着的，搜的时候靠 4 秒封顶兜着。
  - USB 移动硬盘多半报成固定盘，加它里面的文件夹时画的是文件夹符号（加整块盘时画盘的符号）。
- **要你们做**：手测 3540–3549。手边没有外接盘的，用 U 盘或者虚拟磁盘（VHD）代替，写明用的是哪种。

### R259 启动器：旧账
- **改了什么**：`Launcher/RunningProcesses.cs` 的 `PortTargets`、`Core/LauncherCommands.cs` 的 `PortItems`（副标题接上项目文件夹，也搜得到）；`Launcher/LauncherModel.cs` 的 `Assemble`（「在文件里搜」只在上面一行都没有时才出）；`Launcher/LauncherRowView.cs`（端口、IP 用界面字体的等宽数字，原来整个换成了等宽字体）。
- **先核对**：`PortRowsCarryTheProjectDirectory` 过；没有权限读别的用户的进程时那一行不写文件夹、不出错。
- **要你们做**：手测 3538–3539。旧手测要跟着改的：**3440** 里「下面网页搜索、「在文件里搜」（这一行 mac 没有，见 MAC-DIFF）」改成「下面网页搜索，没有「在文件里搜」」；**2955** 里设置行「排在应用、动作、网页搜索、「在文件里搜」后面」去掉「在文件里搜」；**2690**、**2986** 里说启动器底栏左边有色块和种类名的那几句改成「左边平时空着」，2690 列的种类里去掉 App（R257）；**1813** 整条已经被 2992 取代，可以删；
  **1343** 里「已复制这一行」「复制这一行」改成「已复制结果」「复制结果」，并写上：写了 `url` / `path` 的拷网址、路径（「复制网址」「复制路径」），写了 `text.copy` 的拷它；**1436** 里脚本那一组去掉「在资源管理器中显示」（它现在是第二行，键位 Ctrl+Enter）；**1342** 里「最下面「改别名…」」改成「「改别名…」（脚本的接在打开后面，别的在最下面一组）」（R257）。

### R260 翻译：阿里云、签名头、服务色块
- **改了什么**：`Core/AliyunTranslate.cs`（新：正文、签名、语言码、读回包、错误分类）、`Translate/Providers/CloudProviders.cs`（`AliyunProvider`）、`Translate/TranslateServices.cs`（种类、密钥两格）、`Translate/TranslateHttp.cs`（`PostRawAsync`：状态码和正文原样交回，Content-Type 只写一次）；
  `Settings/SettingsWindow.Translate.cs`（「开通和密钥」一行、脚注、「＋」菜单）、`Core/ServiceIconRules.cs`（官网图标）、`Core/ArchiveMacCheck.cs`（导出认得这一种）；
  `Core/ServiceBadge.cs`（`Color`、`Letter`）、`Shell/Ui/ServiceTile.cs`，`Shell/Theme.cs` 里原来那张颜色表删了。单测 `PlanV49TranslateTests`、`PanelBatch4Tests`。
- **先核对**：`AliyunMatchesOfficialExample`、`AliyunSignsWhatIsSent` 过（期望值是官方示例和独立实现算的，挂了是代码不对）。`PostRawAsync` 是所有翻译服务共用的发请求那一段，智谱、DeepL、百度各翻一次确认没碰坏。
  **有火山引擎或腾讯云密钥的人各测一次连接**，再用上一版测一次：报告里写清上一版是不是真的报签名不对——更新日志写不写那一条看它。
  密钥只由有账号的人自己在设置里填；agent 不问、不读，截图和日志里不出现。
- **要你们做**：手测 3550–3559。

### R261 截图翻译：在浮窗里看、单词走浮窗、新装默认、字号
- **改了什么**：`Screenshot/SelectionOverlayWindow.TranslationCard.cs`（卡片上多一颗按钮）、`SelectionOverlayWindow.Translate.cs`（`TranslateInPanelOnce`：图换回没贴译文的那张再交给浮窗，标注照旧叠上）、`ScreenshotSession.cs`（`TranslateInPanelAsync`）、`ScreenshotTranslator.cs`（认出来是一个词就先不翻）；
  `Core/WordLookup.cs` 和 `Translate/TranslateCoordinator.cs` 的 `PrefersPanel`；`Core/NewInstallDefaults.cs`、`App/Settings.cs`（新装第一次启动写成盖回原图，注册的默认值没动）。
  字号：`Core/OverlayPixels.cs` 的 `TextRows`、`Core/ScreenshotOverlay.cs` 的 `Measure`。单测 `SingleWordsGoToThePanel`、`MultiLineInkComesFromPixels`、`BaselinesAreMeasuredFromPixels`。
- **先核对**：盖回的单测全过；拿同一张英文长文截图，上一版和这一版各盖回一次并排看，存进 `windows-shots`。
  点「在浮窗里看」时图要马上换回原文再识字：代码里当场重建了一次位图（平时等下一次画），翻出来的原文应该是英文，不是刚贴上去的译文。
- **要你们做**：手测 3560–3567。旧手测 **2952** 里「（新装在浮窗里看）」改成「（新装是盖回原图，升级上来的不变）」。

### R262 翻译浮窗：原文框跟着字数长
- **改了什么**：`Translate/TranslateWindow.cs`（`FitSource` 量高和滑动、`ShowSourceBar` 按钮淡入淡出、`SetFontScale`、`RefreshSourceArea`、`MeasureHeights`）、`Core/TranslateSession.cs`（`SourceHeights`：一行到四行的上下限）。单测 `SourceBoxIsOneToFourLines`。
- **先核对**（都只能在真机上看）：
  - 中文输入法打拼音打到折行时框跟不跟着长高；没确认时点「清空」能不能一起没掉。
  - 正好四行时有没有滚动条冒出来；第五行起才该有。
  - 折行那一下，框的下沿、按钮那一排、下面的卡片是不是一起走；框用的是高度动画，按钮用的是位移动画，曲线相同，错开了就看得出来。
  - 划一大段字第一次呼出，一出来就是四行高（靠开机时的预排，日志 `translate.prewarmed`）。
  - 占位窄了末尾有没有省略号：靠找系统输入框模板里叫 `PlaceholderTextContentPresenter` 的那块字，找不到就照旧折行。
- **要你们做**：手测 3568–3578。

### R263 翻译浮窗、历史：猫、字号，和再过一遍找到的
- **改了什么**：
  - 猫：`TranslateWindow.EmptyContent`、`Translate/TranslateHistoryView.cs`，用的是共用的 `EmptyState.WithCat`。
  - 字号：启动器和翻译的字都从 `Theme.Size` 取；启动器行标题 14 → 16、出错那一行 12 → 14。
  - 历史：浮窗拖矮过或屏幕小时跟着矮（原来最后几行落在窗口外面）；一直铺到窗口底边；「全部 / 收藏」有悬停提示；一行里连着的空白并成一个；搜索框点进去有焦点环（`Translate/InputRing.cs`，和原文框共用）。
  - 卡片：四颗按钮的读屏名带上服务名；大模型最后一段和「完成」一起到时也跟到底，一次整段出来的不再往下跳；「讲解外文句子」的卡片点喇叭只读译文那一行。
  - 顶栏：语言名用短说法（`Lang.ShortTitle`），英文界面不把浮窗撑满；放不放得下按窗口里面的宽算。
  - 识字时按 Esc 收起了截图，浮窗不再弹出来。
- **先核对**：`EmptyState.WithCat` 的猫趴在浮窗底边的位置和它的爪子被裁掉多少，和 mac 的截图比；浅色、深色、高对比度各一张。底子分支上的 `FontScaleTests` 扫 `Launcher/`、`Translate/` 时不该报（截图遮罩里的字不归它管）。
- **要你们做**：手测 3579–3587；截图推 `windows-shots` 的 `0.7.0-v49/`。

### R264 日志、截图自检、和别的块合并
- **日志**：`launcher.execute`（种类、第几条、打了几个字）、`translate.start` / `translate.cached` / `translate.done` / `translate.failed`、`files.search` 多了 `scopes=`、`files.scope-busy`、`screenshot.overlay-word-to-panel`。前缀都是原来就有的，内容只有种类和数字。
- **截图自检**：测试档里 `--ui-snapshots=<目录>`，只出这一块的设 `KITTY_SNAPSHOT_ONLY=launcher-,translate-,shot-translate,settings-launcher-files,settings-translate-add,glyphs`。新加的是 `launcher-actions-builtin`（内置命令按 Ctrl+K）、`settings-launcher-files-scope(-empty)`、`settings-translate-add-aliyun`、`translate-history-none`、`translate-history-nofavorites`、`translate-source-1/-2/-4/-9`（原文框 1、2、4、9 行）。
- **合并**：2026-12-23 拿 `ed43afc4` 和十个分支当时的头各模拟合并过一遍（calm `57f04f9d`、camera `c0a2d21a`、clip `97ffd88c`、input `007224cf`、island `72d1f199`、log `bca81f97`、settings `087c81d6`、shot `f70f92e3`、upload `491e9a04`、windows `1bdb4006`，底子 `64421181`），
  `clip` `log` `upload` 和底子没有冲突，其余的这样取（照下面的取法解完，又用静态检查把合好的源码各查了一遍：变量重名、参数个数、命名空间、重名的成员、被另一块删掉却还在用的名字，都没有合完才冒出来的；`log` `settings` `upload` `windows` 上次查过以后没有新提交，这次只重看了冲突）：
  - `Core/L10n/L10nTable.cs`（`calm` `shot` `windows` `input` `island`）：`Parts()` 里各块加的行都留；`calm` 那行排最后（它自己的注释这么要求）。
  - `KittyTools.Tests/SettingsSyncTests.cs`（`island`）：只留本机的名单各加了一行，都留。
  - `App/UiSnapshotProbe.cs`（`calm` `camera`）：图标码点表里各自加的都留，去掉 E9F5（`Glyphs.Process`，这一块改完没人用，常量也删了）；这一块、`calm`、`camera` 并完是 118 个，注释里的数写它。
    别的块新用的图标（`clip` `shot` 的 E71C、`windows` 的窗口、`island` 的架子、`upload` 的上传）没加进这张表，合完顺手补上、个数重数。
  - `Shell/Glyphs.cs` 没有冲突，但 **`clip` 和 `shot` 都加了 `Filter`**（同一个 E71C），两块都合进来就编不过，留一个。`clip` 的 `Return`、`Unfavorite` 和这一块的 `ReturnKey`、`StarOff` 是同一个码点，不撞名，想并就并。
  - `Launcher/LauncherPanel.xaml.cs` 文件头（`calm`）：用这一块的两行，「系统菜单」后面补上它的「（不带图标、不写键位，同 mac）」。右键勾着的行那一处两块改得一样，只有注释不同，留哪句都行。
  - `Translate/TranslateCardView.cs` 按钮那一段（`calm`）：读屏名、悬停提示用这一块的；两行图标透明度换成它的 `Motion.SwapGlyph(_copyIcon, copied ? Glyphs.Check : Glyphs.Copy);`。构造函数里「重新翻译」转圈的那几行自动合得上。
  - `Screenshot/SelectionOverlayWindow.Translate.cs`（`shot`）：取它的（翻的时候只扫光、不写翻到第几段），最后的参数补成 `…, static (_, _) => { }, cts.Token, prefersPanel: TranslateCoordinator.PrefersPanel);`。漏了这个参数，单词就不会自动走浮窗。
  - `Core/SettingsIndex.cs` 的 `translate.services`（`settings`）：取它的（挪进「翻译服务」子页），搜索词补上「阿里云,阿里翻译,AccessKey」。
  - `Settings/SettingsWindow.Subpages.cs`（`settings`）：取它的，里面补一行 `("launcher", FileScopeSub) => Glyphs.Drive,`。
    `SettingsIndexTests` 里它列的子页名单补上 `("launcher", "fileScope")`。「＋ −」要挪到组标题右边（mac 是那样）的话，把 `ListEditBar(…)` 交给它给 `SettingsUi.Section` 新加的 `trailing`，下面那一行删掉。
  - `Launcher/LauncherActions.cs`（`island`）：它在「打开主界面」上面加的「文件暂存」那一段留着，「打开主界面」那一行用这一块的（搜索词多了几个）。`calm` 并进来以后，`GlyphOf` 里的 `NoteDeck` 换成它新加的 `Glyphs.DockRight`，和快捷键页一样。
  - `Launcher/LauncherModel.cs` 两处（`windows`，它的方案 §3 写了同样的办法）：算脚本那一段取它的；留着这一块的 `var head = …`；最后一句写 `SwitcherRules.PlaceInLauncher(head, windows, menus, tail)`。「在文件里搜」照旧只看 `head`，不算窗口（mac 也是）。
  - `App/ShellLog.cs`（`log`，没有冲突、但要补）：只留本机的设置里加一行 `launcherFileFolders`，**只记个数、不记路径**。
  - `Shell/Ui/InputBox.cs`（`clip`）和这一块的 `Translate/InputRing.cs` 是同一圈焦点环的两份，合完让前者调后者，不急。
- **以后可以补的**（这几处本来就缺，不在这一轮的单子里，没动）：列表脚本每一行自己的图标（解析了没画，mac 画）；自己过滤的列表脚本只看包不包含（mac 认拼音、按匹配分排）；主界面「关闭全部钉图」那一格和托盘、启动器的图标不一样（`Shell/HomeTiles.cs`，calm 块的文件）。
- **要你们做**：手测 3588–3589。

## 4. 手测（3530–3589，写法照 `HANDTEST.md`，进 `HANDTEST.md` 时放在「PLAN-v49」一节）

**启动器：种类、底栏、打字（R257）**
- [ ] 3530. Alt+Space 呼出：「常用」里应用那几行右边空着；命令、网址、文件、脚本照旧写种类。搜一个应用名 → 应用行右边空着，网页搜索那几行写「搜索」。打「延时」「新建提醒」「新建脚本」→ 行首是各自的彩色图标，不是灰底齿轮；「延时截图」是时钟，录着屏时打「暂停」，「暂停录制」是暂停，和截图、录屏分得开；「退出 Kitty Tools」是电源图标。
- [ ] 3531. ↑↓ 上下移动 → 底栏左边一直空着，右边「打开 ↩」「操作 Ctrl+K」跟着变。Ctrl+K › 收藏 → 左边冒出「✓ 已加入收藏」，过一会儿自己收掉。文件搜索里 Shift+↓ 勾两行 → 左边「已选 2 个 · 取消 Esc」。有新版本时左边是「更新到 x」，贴着和行图标同一条左边线，悬停写「有新版本：下载并安装 x，装好自动重新打开」；后台正下着时点它 → 出来下载进度。便携版放在 `C:\Program Files` 下面（没写权限）→ 写「到发布页下载 x」，悬停是原因，点了打开发布页；启动器打「检查更新」，那一行也写「到发布页下载 x」、后面跟着原因，Enter 打开发布页。
  在「剪贴板历史」「截图」这样的内置命令上按 Ctrl+K → 第一行前面是个正常的图标，不是「F1 M…」一串字；「添加…插件」、`cb`、`fy`、菜单项那几行也一样。再点右键 → 同一份动作，前面没有图标（calm 块照 mac 去掉的，没并它之前是正常的图标）。
  打「find 某个词」，Shift+↓ 勾三个 → 底栏右边「在资源管理器中显示 3 个 ↩」，Ctrl+K 头两行是「在资源管理器中显示 3 个 Enter」「打开 3 个 Ctrl+Enter」，按键和写的一样；空格开头搜的反过来。右键点勾着的行 → 同一份动作，点没勾的行 → 只对那一行。
- [ ] 3532. 按住 Ctrl 不放 → 看得见的前九行（应用也算）右边都换成「Ctrl+1」…「Ctrl+9」，从上往下一行晚一点；松开 → 应用行回到空着，别的回到种类。按着 Ctrl 滚滚轮，新的行一露出来就松开，来回十几次 → 没有哪一行还留着键帽。
- [ ] 3533. 开着讲述人 ↑↓ → 照旧念「计算器，应用」这样带种类的。再把下面四行存成「我的脚本」文件夹里的 `lst.ps1`（记事本里选「带有 BOM 的 UTF-8」，不然中文是乱码），启动器打「lst 空格」：
  ```powershell
  # @kitty.title 列表测试
  # @kitty.keyword lst
  # @kitty.mode list
  '{"items":[{"title":"只有值","arg":"abc"},{"title":"网址","url":"https://example.com"},{"title":"文件","path":"C:\\Windows\\notepad.exe"},{"title":"另给拷贝","arg":"abc","text":{"copy":"xyz"}}]}'
  ```
  底栏依次是「粘贴」「打开」「打开」「粘贴」，第二、三行右边写「网址」「文件」；Ctrl+Enter 依次是只复制 abc、复制网址、在资源管理器中显示、只复制 abc；
  Ctrl+C 依次拷 abc、网址、路径、xyz，提示「已复制结果」「已复制网址」「已复制路径」「已复制结果」。Ctrl+K 里「复制…」那一行只在第三、四行有（前两行和 Ctrl+Enter 是同一件事，不列两遍）。
- [ ] 3534. 退出 Kitty Tools 再打开，放一分钟，呼出后连着快打「se」「set」「设置」→ 每个字马上出来，第一次搜到设置项时也不顿。录着屏或者 CPU 忙的时候再打一遍。
- [ ] 3535. 慢慢打（一秒一个字）、慢慢删、用中文输入法一个词一个词上字 → 面板直接到新的高度，没有伸缩动画。停下来以后才到的行（前台程序的菜单项、汇率、外网地址）出来时，面板照常带动画长高。
- [ ] 3536. 在启动器里打开过一个外接盘上的文件夹，拔掉盘，再呼出打字 → 不卡；那一行过几秒从「常用」里没了。插回来再呼出一次 → 回来了，图标是文件夹。
- [ ] 3537. 设置窗左上角搜「原图」「jtfy」「an」→ 结果和 2948–2951 写的一样；英文界面搜「theme」「startup」也搜得到。启动器搜「全部功能」「main window」→ 有「打开主界面」；「定时」→「延时截图」；「便签」→ 有「快速记一条」「屏幕边缘的便签」。

**启动器：旧账（R259）**
- [ ] 3538. 开两个不同项目的 node（各占一个端口），启动器打「port」→ 两行副标题写着各自的项目文件夹（「node · PID 1234 · ~\code\site」）；打「port site」→ 只剩那一个。有窗口的程序占着端口时不写文件夹。行首是终端图标。端口号和「ip」查出来的地址，数字一样宽、字体和别的行一样。
- [ ] 3539. 打「东京时间」「12*3」→ 下面有网页搜索，没有「在文件里搜」；「12*3」那一行行首是「=」。打一个什么都对不上的词（「季度报告」）→ 网页搜索下面有「在文件里搜「季度报告」」。

**启动器：搜索范围（R258）**
- [ ] 3540. 设置 › 启动器「文件搜索」一组最下面有「搜索范围 ›」，行尾「没有另加的文件夹」。点进去：列表框里一行灰字「没有另加的文件夹」，「−」是灰的。设置窗左上角搜「外接盘」「NAS」「自定义目录」→ 第一行都是「另外搜这些文件夹」，点了落到这一页。
- [ ] 3541. 接一个没进系统索引的外接盘，启动器「open 盘上某个文件名」→ 搜不到，最后一行是「打开 Windows 搜索设置」（底下说搜了哪些地方），或者「「E:」不在 Windows 搜索的索引里，里面的文件搜不到」，两种底下都提到「搜索范围」；「打开 Windows 搜索设置」那一行行首是齿轮、右边写「设置」。
- [ ] 3542. 点「＋」→ 选文件夹的窗口停在「此电脑」，按钮写「添加」，能一次选两个。选外接盘的盘根 → 列表多一行（盘的符号、「E:\」），退回去行尾变成「另加了 1 个文件夹」。同一个再加一次 → 不重复。
- [ ] 3543. 「open」「find」、空格开头各搜一遍盘上的文件 → 都搜得到，Enter 打开 / 在资源管理器里显示。盘上 node_modules、build 里的文件搜不到。
- [ ] 3544. 搜一个主目录和盘上都有的名字 → 主目录里的先出来，盘上的过一会儿补进来，选中的那一行不跳；还没补完就接着打字 → 不卡。
- [ ] 3545. 停在「搜索范围」这一页拔掉盘 → 两秒内那一行路径后面出现「（未连接）」；启动器里再搜 → 不卡，没有盘上的结果。插回来 → 「（未连接）」没了，又搜得到。
- [ ] 3546. 选中一行按 Delete，或者点「−」→ 移除，行尾的数字跟着变。加两个，退出重新打开 → 名单还在。
- [ ] 3547. 加 `C:\Program Files\` 里某个程序的文件夹 → 它里面的文件搜得到，别的 Program Files 里的照旧搜不到。
- [ ] 3548. 加一个网络共享（`\\电脑名\共享`）→ 搜得到。让那台电脑断网，再连着打字 → 输入框不卡，本机的结果照常出。日志里有 `files.scope-busy` 或 `files.walk-failed`，没有路径。
- [ ] 3549. Everything 开着：加一个它收了的文件夹和一个网络盘 → 都搜得到，日志 `files.search source=everything … scopes=1/2`。导出设置 → 文件里没有 `launcherFileFolders`；开着同步的另一台电脑上名单不变。

**翻译：阿里云、色块（R260）**
- [ ] 3550. 设置 › 翻译，翻译服务的「＋」→「要填密钥」那一节有「阿里云翻译」。加上以后是关着的，写着「未填密钥」；色块先是橙底白字「阿」，过一会儿换成官网图标。
- [ ] 3551. 点进它的详情：「AccessKey ID」「AccessKey Secret」两格、「开通和密钥」一行两颗按钮（各打开一个阿里云控制台）、底下写着文字发到哪和超出免费额度会收费。英文界面看一遍，字没有被截断。
- [ ] 3552. 密钥空着把它打开，翻一段 → 橙色卡片「请先在设置里填写阿里云的 AccessKey ID 和 AccessKey Secret」，只有「打开设置」一颗按钮，点了落到它的详情。
- [ ] 3553. （有阿里云账号的人自己填密钥；密钥不告诉别人、不截进图里）测试连接通过；英译中、日译中、中译繁体、中译挪威语、中译印尼语各翻一次，都对。
- [ ] 3554. （同上）Secret 改错一位 → 橙卡「阿里云的 AccessKey Secret 不对」；ID 改错 →「阿里云的 AccessKey ID 不对或已停用」；摘掉 RAM 用户的权限 →「这个 AccessKey 没有机器翻译的权限……」；断网 → 红卡，有「重试」。
- [ ] 3555. 原文超过 5000 字 → 「原文超过这个服务的长度上限（5000 字）」，有「重试」；有道（5000）、百度（6000）同一个说法。
- [ ] 3556. （有火山引擎或腾讯云密钥的人）各测试连接、翻一段 → 能翻。再用 0.6.0 测一次，记下是不是报签名不对。
- [ ] 3557. 勾上密钥导出设置，在测试档里导入 → 阿里云的两格都在。同步到另一台 → 服务过去了，密钥没过去，那边写「未填密钥」。
- [ ] 3558. 自己加几个 AI 服务：名字「我的模型」→ 色块写「我」；「my model」→「M」；名字里有 gpt 的是绿底。同一个名字删了再加，颜色一样。
- [ ] 3559. 智谱、DeepL、百度、Google 各翻一次 → 和以前一样能用。

**截图翻译：盖回原图（R261）**
- [ ] 3560. 新的测试档第一次启动 → 设置 › 翻译「截图翻译」停在「盖回原图」。从 0.6.0 升级上来、没动过这一项的 → 还是「在浮窗里看」。
- [ ] 3561. 盖回之后，选区旁边那条「译文」右上角从右往左是：关闭、拷贝、在浮窗里看、看原文。点「在浮窗里看」→ 截图收起，翻译浮窗出来，原文是图上原来的外文；设置没变，下一次照旧盖回。先画一个箭头再翻、再点它，也一样。
- [ ] 3562. 框住一个英文单词（serendipity）→ 图上不贴译文，直接出翻译浮窗、带词典释义；框住一个四个字以内的中文词也是。打开剪贴板历史 → 这个词只多了一条。
- [ ] 3563. 框住「Sign in」「ice cream」这种两个词的 → 照旧盖回原图。
- [ ] 3564. 关掉「查单个词时大模型按词典回答」，也不启用有道词典，框一个单词 → 照旧盖回。浮窗上点「盖回原图」→ 只有一个词也照盖。
- [ ] 3565. 「截图翻译」选「在浮窗里看」，框一大块字，识字还没完就按 Esc → 截图收起，浮窗不再弹出来。
- [ ] 3566. 框一页英文文档（几段正文，每段三行以上）盖回 → 各段中文一样大，和原文差不多大；标题、按钮这种一行的照旧。100 %、150 %、200 % 缩放各一次，和 0.6.0 盖同一张图并排看。
- [ ] 3567. 行距很紧的几行英文（表格、列表）盖回 → 译文盖得上，字不比原文大。

**翻译浮窗：原文框（R262）**
- [ ] 3568. 打开输入翻译 → 原文框一行高，底下没有按钮，占位只占一行；打第一个字 → 占位当场没，按钮那一排淡出来。
- [ ] 3569. 接着打到折行 → 框一行一行长高，按钮和下面的卡片一起平滑让开；到四行不再长，框里能滚。四行以内没有滚动条。删字 → 一行一行矮回去。
- [ ] 3570. 用中文输入法打一长串拼音、不确认，打到折行 → 框也长高；按 Esc 取消 → 矮回去。
- [ ] 3571. 拼音没确认时点「清空」→ 字、拼音、卡片、按钮一起没，框回到一行。
- [ ] 3572. 翻译完，把原文删光 → 卡片还在，收藏、替换原文、盖回原图那一排也还在；再点「清空」→ 一起收起。
- [ ] 3573. Shift+Enter 连按三下 → 空行也算，框跟着长高。
- [ ] 3574. 划一个单词按划词翻译 → 一出来就是一行高，释义比以前多露出两行；划一大段 → 一出来就是四行高，看不到先矮后高。
- [ ] 3575. Ctrl+= / Ctrl+- 换字号，拖宽拖窄浮窗 → 框的高跟着重新算，不出现半行字。
- [ ] 3576. 英文界面 → 占位「Type or paste text, Enter to translate」一行放得下。划词没取到字时换成那句说明，窄了末尾是「…」。
- [ ] 3577. 关掉系统的动画效果 → 框直接到位，按钮直接出来，没有错位。
- [ ] 3578. 翻一段和目标语言相同的字 → 框和按钮之间淡入一行「原文已是英语，改译成简体中文」这样的说明；换一段 → 收回去。

**翻译浮窗、历史：猫、字号、读屏（R263）**
- [ ] 3579. 还没翻译过时打开浮窗 → 「划词、截图或输入后开始翻译」和三行快捷键，猫趴在浮窗底边，点它没反应；浅色、深色都看得清。翻译出来 → 猫和卡片互相淡过去，没有缺一角、没有闪。
- [ ] 3580. 新的测试档按 Ctrl+H 打开翻译历史 → 「还没有翻译历史」和猫；切到「收藏」→「还没有收藏」和猫；搜一个没有的词 → 还是放大镜「没有匹配的记录」。
- [ ] 3581. 把浮窗拖矮，再打开历史 → 滚到底，最后一行完整；空着时猫也完整。列表一直铺到窗口底边。
- [ ] 3582. 点进历史的搜索框 → 一圈强调色的细线和淡淡的光，点别处淡掉。指针停在「全部」上 → 提示「范围（Shift+Tab 切换）」。
- [ ] 3583. 翻译一段带换行和缩进的字，看历史里那一行 → 中间是一个空格，没有大段空白。
- [ ] 3584. 讲述人停在卡片右上角的按钮上 → 念「复制 XX 的译文」「朗读 XX 的译文」「收起 XX」，几张卡分得清。点「重新翻译」→ 图标顺时针转一整圈，看得清、不来回晃；没转完又点就接着转。关掉系统的动画效果 → 不转，照样重新翻译。
- [ ] 3585. 自己加的 AI 服务打开「讲解外文句子」，翻一句外文，点喇叭 → 只读译文，不读下面的讲解。
- [ ] 3586. 用大模型翻一篇长文，一直停在最底下 → 最后一段出来也跟到底。用百度这种一次出来的翻长文 → 停在开头，不往下跳。
- [ ] 3587. 英文界面：顶栏两个语言写「Chinese」「Trad. Chinese」，点开的菜单里是全称。启动器、翻译浮窗、历史的字号和 mac 0.12.0 的截图并排看一遍。

**日志、自检（R264）**
- [ ] 3588. 启动器执行几条（应用、命令、文件），翻译几次（正常的、断网的、同一句再翻一次）→ 日志里有 `launcher.execute`、`translate.start`、`translate.done`、`translate.failed`、`translate.cached`；在整份日志里搜刚才打的词、原文、译文、文件夹名，都搜不到。
- [ ] 3589. 按 R264 的命令出一遍截图自检 → 没有 `failed`，新加的十种画面浅深都有，图推到 `windows-shots`。

## 5. 更新日志建议（0.7.0，主会话收进 `changelog.json`）

```json
{ "type": "feat", "scope": "翻译", "scopeEn": "Translate", "text": "截图翻译盖回原图时，译文卡片上能一键改在浮窗里看；只截到一个词时自动改走浮窗、带词典释义；新装默认就是盖回原图", "textEn": "When Translate Screenshot puts the translation on the image, the translation card can switch to the panel in one click; if you capture just a word, it opens in the panel with its dictionary definition; new installs put translations on the image by default" },
{ "type": "feat", "scope": "启动器", "scopeEn": "Launcher", "text": "文件搜索能另加文件夹：设置 › 启动器 ›「搜索范围」里加上外接盘、网络盘或别的文件夹，「open」「find」和空格开头的搜索也会搜它们；盘没连接时自动跳过", "textEn": "Search files in more places: add external drives, network drives or other folders under Settings › Launcher › Search Scope, and “open”, “find” or a leading space searches them too; disconnected drives are skipped" },
{ "type": "feat", "scope": "翻译", "scopeEn": "Translate", "text": "翻译服务可以加阿里云翻译：在 设置 › 翻译 › 翻译服务「+」里添加，填阿里云的 AccessKey ID 和 AccessKey Secret；每月前 100 万字符免费，超出按量计费", "textEn": "Add Alibaba Cloud Translate as a translation service from the + menu in Settings › Translate › Translation Services. Enter your Alibaba Cloud AccessKey ID and AccessKey Secret. The first 1 million characters each month are free; after that, usage is billed." },
{ "type": "feat", "scope": "启动器", "scopeEn": "Launcher", "text": "「port」的每一行写上项目文件夹，几个 node 分得清，也能按文件夹名搜", "textEn": "Each row in “port” now shows the project folder, so you can tell several node processes apart and search by folder name" },
{ "type": "perf", "scope": "启动器", "scopeEn": "Launcher", "text": "打字更快：第一次搜到设置项不再顿一下，慢慢打字时面板不再一伸一缩，用过的文件夹在休眠的外接盘或断开的网络盘上时也不卡", "textEn": "Typing in the Launcher is faster: no more pause the first time settings appear in results, the panel no longer stretches with every slow keystroke, and recently used folders on sleeping or disconnected drives no longer hold it up" },
{ "type": "fix", "scope": "翻译", "scopeEn": "Translate", "text": "截图翻译盖回原图：英文多行段翻成中文不再比原文大一号、段与段忽大忽小，字号按图里实际的字高还原", "textEn": "Screenshot translation On the Image: multi-line English paragraphs translated into Chinese no longer come out a size too large or vary from paragraph to paragraph; the size now follows the actual text height in the image" },
{ "type": "fix", "scope": "启动器", "scopeEn": "Launcher", "text": "在内置命令上按 Ctrl+K 或右键，第一行前面不再是一串乱字；脚本列出来的网址和文件写明是「打开」，Ctrl+Enter 能复制网址、在资源管理器中显示文件", "textEn": "Pressing Ctrl+K or right-clicking a built-in command in the Launcher no longer shows garbled text before the first action; links and files listed by scripts are now labeled “Open”, and Ctrl+Enter copies the link or shows the file in File Explorer" },
{ "type": "fix", "scope": "翻译", "scopeEn": "Translate", "text": "翻译浮窗拖矮以后打开历史，最后几条不再落在窗口外面", "textEn": "Opening history after making the translation panel shorter no longer pushes the last rows outside the window" },
{ "type": "ui", "scope": "启动器", "scopeEn": "Launcher", "text": "启动器里的应用不再逐行写「应用」，底栏左边也不再重复种类，只有命令、网址、文件这些才标类型", "textEn": "The Launcher no longer labels every app row “App” or repeats the type in the bottom bar; only commands, links, files and the like are labeled" },
{ "type": "ui", "scope": "翻译", "scopeEn": "Translate", "text": "翻译浮窗的原文框跟着字数长：一行起步，最多四行，查一个词时释义能多露出两行；底下那排按钮有了文字才出现", "textEn": "The source box in the translation panel grows with your text, from one line up to four, so looking up a word shows more of the definition; the buttons below appear once there is text" }
```

- 空状态的猫（mac 第 90 条）几块都有，合成一条由主会话写。
- 核出来 0.6.0 的火山引擎、腾讯云确实一直报签名不对（手测 3556），再加一条：`{ "type": "fix", "scope": "翻译", "scopeEn": "Translate", "text": "火山引擎和腾讯云翻译不再一直报签名不对", "textEn": "Volcano Engine and Tencent Cloud Translate no longer fail with a signature error" }`。没证实就不写。

## 6. `MAC-DIFF.md` 要改的

**删掉**（照 mac 改了）：
- 「列表高亮的圆角」那一条末尾「`Theme.ServiceBadge` 色块字的品牌色有几种和 mac `ServiceTile.color` 不一样（智谱等，PLAN-v41 §6）。」这一句；圆角那半句留着。
- 「启动器 `port` 的行没带项目目录……」这半句；同一条里关于页那半句留着。
- 「启动器与翻译（PLAN-v41）」一节里「还没对齐：「在文件里搜」那一行什么时候出」整条。

**改**：
- 「启动器：文件搜索走 Windows 搜索的整个索引……」那一条接上：「设置里的「搜索范围」（PLAN-v49）另加的是不在索引里、或者平常不要的系统位置里的文件夹；不在索引里的每次现扫，最多 4 秒、20 万个条目，文件特别多时列不全。行尾写「没有另加的文件夹」/「另加了 N 个文件夹」（mac「只搜主目录」/「主目录和另加的 N 个文件夹」）；「＋」的窗口上没有说明文字（系统的窗口没有这一格）。名单里 USB 移动硬盘的文件夹多半画成文件夹符号（系统把它报成固定盘）」。

- 「第 7 批：主界面和托盘菜单」里「脚本命令的格子一律是代码符号」改成「一律是终端符号」（mac 没写图标的脚本也是终端）。
- 「文件的 Ctrl+K」（PLAN-v26 L2、L3）末尾「多选时在资源管理器里显示是一项开一个窗口」后面补一句「「find」里勾着几个按 Enter 也是」。几个一起打开的先后按列表里的（mac 按勾的先后）。

**加上**（「长期例外」一节，新开「启动器与翻译（PLAN-v49）」）：
- **只截到一个词时自动走浮窗**：只认单个词；mac 还认系统词典里有的两三个词的词组（ice cream），Windows 没有系统词典（**做不到**）。
- **原文框**：占位回来时直接出来（系统输入框自带的占位，mac 淡入）；窄了末尾省略、不折行；框比 mac 高 2（外圈留给焦点环）。
- **服务色块**：首字是 Segoe UI Variable 最粗一档（mac 圆体，SF Pro Rounded 不能用），下半截按 0.85 压暗（mac 按感知色彩混 15% 的黑）。
- **顶栏的语言名**放不下时末尾省略（mac 从中间省略，WinUI 的文字只能省略末尾）。
- **卡片标题行高 20**（mac 18）：Segoe UI 14 号的一行要 19。
- **用缓存的长译文停在开头**：mac 卡片已经在、下一段正好用缓存时会滚到最底下。大模型边写边出的两边都跟到底。
- **启动器的图标**：货币候选那几行用计算器（mac 是钞票，Segoe 没有）；Ctrl+K 里「补全关键词」「选这个」这类往搜索框里填字的用铅笔（mac 是文字光标，Windows 10 的字体里没有），状态屏用显示器（菜单里是字体图标，画不了功能图标）。
- **列表脚本**（还没对齐，能做）：每一行自己的图标解析了、没画，都是终端符号（mac 画）；自己过滤的（`filter`）只看标题、说明里包不包含，mac 还认拼音、按匹配分排。

## 7. 细节核对表

规格里每一条细节对到代码。编号是规格的编号；Windows 一格写「文件 `名字`」，2026-12-23 逐个在 `ed43afc4` 上核过名字都在。
状态：**有**（Windows 原来就有）、**补了**（这一块写的）、**不跟**（写原因）、**不适用**。

### 19290123 A4 启动器不逐行写「应用」（mac `Launcher/LauncherPanelView.swift`）

| 细节 | mac | Windows | 状态 |
|---|---|---|---|
| L1.1 应用行右边不写种类，命令、网址、文件等照旧写 | `kind` | `Launcher/LauncherRowView.cs` `LauncherKind.App ? string.Empty` | 补了 |
| L1.2 读屏照旧念「标题，应用」；换选中时的播报也带种类 | `accessibilityLabel`、`kindTitle` | `Launcher/LauncherRowView.cs` `SetName`、`Launcher/LauncherPanel.xaml.cs` `AnnounceSettled` | 有 |
| L1.3 按住 Ctrl 150 ms，应用行也换成「Ctrl+1–9」键帽，每行晚 15 ms | `showsShortcut` | `Launcher/LauncherRowView.cs` `SetShortcutShown` | 有 |
| L1.3 键帽从 0.9 放大出来 | `scaleEffect(showsShortcut ? 1 : 0.9)` | calm 块做，合并后就有 | 不跟（这一块） |
| L1.4 底栏左边平时空着；就地提示、多选、新版本、脚本两页才有 | `resultBar`、`reviewBar`、`outputBar` | `Launcher/LauncherPanel.xaml.cs` `UpdateFooter` `UpdatePageFooter` | 补了 |
| L1.4 有就地提示时「更新到 x」让开；空着时它贴左边线 | `model.notice == nil` | `Shell/Ui/PanelFooter.cs` `ShowStatus` | 补了 |
| L1.4 就地提示换进换出 | `blurReplace` | 淡入淡出：WinUI 没有带模糊的替换过渡 | 不跟（做不到） |
| L1.5 主动作 ↩ 的键帽是强调色，危险时红，参数没填够时字和键帽都是次要色 | `resultBar` | `Launcher/LauncherPanel.xaml.cs` `IsMissingArguments`、`AddVerb` | 补了（次要色那一半） |
| L1.6 空搜索框一行都没有时底栏一起收 | `isBare` | `Launcher/LauncherPanel.xaml.cs` `FooterRow.Height` | 有 |

### fee00e1d 搜索范围（mac `Launcher/FileSearch.swift`、`Settings/FileScopePage.swift`、`Settings/SettingsIndex.swift`）

| 细节 | mac | Windows | 状态 |
|---|---|---|---|
| L2.1 名单是绝对路径、按加的先后；不导出、不同步；清空时删掉这个键 | `Prefs.launcherFileFolders` | `App/Settings.Launch.cs` `LauncherFileFolders`（空的存成 null）；`SettingsSyncTests` 登记只留本机 | 补了 |
| L2.2 没接上的跳过，只看盘符表、不碰盘 | `isConnected` | `Core/FileScope.cs` `IsConnected`、`Launcher/LookupServices.cs` `ConnectedDrives` | 补了 |
| L2.2 套在一起的只搜外面那个 | `scopes` | `Core/FileScope.cs` `Scopes`；外面那个平常不要它的（加了主目录又加了 AppData 里的）单独留着 | 补了 |
| L2.3 按最深的那个范围滤；另加的里面只滤 node_modules、build 这些，最后一段不算；范围自己不算结果 | `isExcluded` | `Core/FileScope.cs` `Root`、`Core/FileSearchFilter.cs` `IsExcluded`；加整块盘时照原来的规矩（§2 第 3 条） | 补了 |
| L2.4 `open`、`find`、空格开头都用它 | `start` | `Launcher/LauncherModel.cs` `SearchFiles` → `Launcher/LookupServices.cs` `SearchAsync` | 补了 |
| L2.4 只打关键词时的「最近打开和下载的文件」也含另加的文件夹 | `recentQuery` | `Launcher/LookupServices.cs` `Recent`：系统的「最近」记录，本来就不分盘 | 有 |
| L2.5 「文件搜索」一组多一行「搜索范围 ›」，行尾写状态 | `LauncherTab` | `Settings/SettingsWindow.FileScope.cs` `AddFileScopeRow` `FileScopeStatus`；字按 Windows 的实情写（§2 第 1 条） | 补了 |
| L2.6 子页：组标题、ⓘ、「＋ −」、Delete 删选中的，「−」没选中时灰 | `FileScopePage` | `Settings/SettingsWindow.FileScope.cs` `BuildFileScope` `ListEditBar`；「＋ −」在列表下面，settings 块合并后能挪到标题右边 | 补了 |
| L2.7 空着时一行灰字 | `body` | `Settings/SettingsWindow.FileScope.cs` `BuildFileScope` | 补了 |
| L2.8 每行：盘 / 文件夹符号、名字、灰的路径中间截断、「（未连接）」、悬停全路径、合成一个读屏元素 | `ScopeRow` | `Settings/SettingsWindow.FileScope.cs` `FileScopeRow` | 补了 |
| L2.9 「＋」只能选文件夹、能多选、从外接盘那一层开始、按钮「添加」、不重复加 | `choose` | `Settings/SettingsWindow.FileScope.cs` `PickMultipleFoldersAsync`（停在「此电脑」）；没有说明文字（§2 第 4 条） | 补了 |
| L2.10 脚注「系统可能会问一次能不能访问」 | 页脚 | macOS 的授权，Windows 没有 | 不适用 |
| L2.11 插上、拔掉盘时「（未连接）」当场变 | `refreshMounted` | `Settings/SettingsWindow.FileScope.cs` `_pageStops`：开着这一页时两秒看一眼盘符表 | 补了 |
| L2.12 ⓘ 的说明 | `FileScopePage` | `Core/L10n/L10nTable.Launch.cs`：多写了网络盘、现扫有封顶、名单只留本机 | 补了 |
| L2.13 一个都没搜到时那一行说搜了哪些地方 | `spotlightItem` | `Core/FileSearchHints.cs` `Pick` | 补了 |
| L2.14 设置搜索两行：「搜索范围」和「另外搜这些文件夹」，搜「外接盘」「自定义目录」落到后一行 | `SettingsIndex` | `Core/SettingsIndex.cs` `launcher.fileScope` `launcher.fileFolders`；`/Volumes` 换成网络盘、NAS、D 盘；单测 `SettingsSearchFindsTheUsersWords` | 补了 |
| L2.15 单测的例子 | `FileSearchTests` | `FileScopeTests` 三条，路径换成 Windows 的 | 补了 |

### c0771178 af032137 4de580a6 打字性能（mac `Launcher/LauncherMatch.swift`、`LauncherModel+Search.swift`、`Settings/SettingsIndex.swift`）

| 细节 | mac | Windows | 状态 |
|---|---|---|---|
| L3.1 设置项的搜索词开机闲下来先算好 | `prepareSearch` | `Core/SettingsIndex.cs` `Prepare`，`Launcher/LauncherModel.cs` `Prewarm` 调 | 补了 |
| L3.2 整张英文表每次重读 | `LocalizedStringResource.english` | 英文表是进程里的字典 | 不适用 |
| L3.3 标题、搜索词折好存着，每打一个字直接比 | `prepared` | `Core/SettingsIndex.cs` `FormsOf` `Prepared`；单测 `SettingsSearchComparesFoldedWords` | 补了 |
| L3.4 搜的词一次按键只折叠、切词一遍 | `LauncherMatch.Query` | `Core/LauncherMatch.cs` `LauncherQuery`、`Core/MenuSearch.cs` `Matched`、`Launcher/LauncherUsage.cs` `Normalize`；单测 `QueryIsFoldedAndSplitOnce` | 补了 |
| L3.5 先看名字里有没有，有了再切词看是不是词首 | `tier` | `Core/LauncherMatch.cs` `Tier`；单测 `TierStillFollowsContains` | 补了 |
| L3.5 L3.7 找子串按字节比 | `contains` | .NET 的字符串按码元存，`StringComparison.Ordinal` 直接比 | 不适用 |
| L3.6 打字引起的高度变化直接到位（第一个字、慢慢打、输入法上字都算），后到的结果照常动画 | `isTyping` | `Core/LauncherListLayout.cs` `IsTyping`、`Launcher/LauncherPanel.xaml.cs` `AnimatesHeight`；单测 `TypingSettlesTheHeightAtOnce` | 补了 |
| 内置动作、系统设置页的表每打一个字整张重建 | —（Windows 自己的） | `Launcher/LauncherActions.cs` `Terms`、`Launcher/SettingsPages.cs` `_cached` | 补了 |
| 用过的路径还在不在，不在界面线程上看 | `PathBrowser.missing` | `Launcher/PathFacts.cs` `Refresh`、`Launcher/LauncherModel.cs` `CheckPaths` | 补了 |
| 脚本旁边图片的修改时间 | —（Windows 自己的） | `Launcher/ScriptLibrary.cs` `CheckedImages` | 补了 |

### d46bb93a 启动器的字号和颜色

| 细节 | mac | Windows | 状态 |
|---|---|---|---|
| L4.1 行标题 title、副标题和算式 body、种类 / 分组 / 底栏 caption、计算结果 figure、出错和空结果 body | `Style.FontSize` | `Launcher/LauncherRowView.cs`、`Launcher/LauncherListView.cs`、`Shell/Ui/PanelFooter.cs` `Theme.Size`；`Launcher/LauncherPanel.xaml` `Kitty.FontSize.Body` | 补了 |
| L4.1 脚本页：标题 title、小字 caption、正文等宽 12 | 同上 | `Launcher/ScriptPageView.cs` `Theme.Size.Code` | 补了 |
| L4.2 行里的箭头 11、勾选圆 15、色块 24 是符号，不归六档管 | 写死的数 | `Launcher/LauncherRowView.cs` | 有 |
| L4.3 种类、分组标题的灰；macOS 26 玻璃上换深一点的灰 | `metaText` | `Theme.TertiaryText`；玻璃那一半不适用 | 有 |
| L4.4 色块颜色按功能走六种 | `Style.Family` | `Shell/Ui/KindTile.cs` `Theme.Family.For` | 有（底子） |
| 色块符号：计算「=」，进程、脚本是终端，去系统设置的那条说明是齿轮 | `tileSymbol` | `Shell/Ui/KindTile.cs` `EqualTo` `CommandPrompt` `SettingsTarget` | 补了 |
| 色块符号：货币候选是钞票 | `banknote` | 计算器：Segoe 没有钞票（写进 `MAC-DIFF.md`） | 不跟（做不到） |
| 内置动作的色块：每个动作自己的图标，和菜单里那一项同一个 | `HotKeyAction.symbol`、`MenuExtra.symbol` | `Launcher/LauncherActions.cs` `GlyphOf` `FamilyOf`；漏了的五个补上，三个和托盘对齐 | 补了 |

### 启动器的旧账和日志（mac `Launcher/Processes.swift`、`LauncherModel+Search.swift`，`8598600b`）

| 细节 | mac | Windows | 状态 |
|---|---|---|---|
| L5.1 `port` 副标题带项目文件夹，也搜得到；有窗口的程序、根目录、读不出来的不写 | `portItems` | `Launcher/RunningProcesses.cs` `PortTargets`、`Core/LauncherCommands.cs` `PortItems`；单测 `PortRowsCarryTheProjectDirectory` | 补了 |
| 端口、IP 的数字等宽、字体不换 | `monospacedDigit` | `Launcher/LauncherRowView.cs` `FontNumeralAlignment.Tabular` | 补了 |
| L5.2 「在文件里搜」只在上面一行都没有、不是明写的网址、参数里没有密码、`open` 没关时出 | `head.isEmpty` | `Launcher/LauncherModel.cs` `head.Count == 0` | 补了 |
| L6.1 每次执行一行：种类、第几条 / 共几条、几个字、哪种模式 | `Log.launcher.info` | `Launcher/LauncherModel.cs` `launcher.execute` | 补了 |

### dede4f33 阿里云翻译（mac `Translate/Providers/CloudProviders.swift`、`Settings/TranslateServiceDetail.swift`）

| 细节 | mac | Windows | 状态 |
|---|---|---|---|
| T1.1 排在哔哩哔哩后面；默认名；「＋」菜单「要填密钥」那一节；加上是关着的 | `TranslateService.Kind` | `Translate/TranslateServices.cs` `TranslateKinds.Aliyun`、`Settings/SettingsWindow.Translate.cs` `TranslateKinds.Aliyun` | 补了 |
| T1.2 两格密钥；没填齐是橙卡、只给「打开设置」 | `secretFields` | `Translate/TranslateServices.cs` `accessKeySecret`、`Translate/Providers/CloudProviders.cs` `AliyunProvider` | 补了 |
| T1.3 表单正文、源语言没定写 auto、30 秒超时、超过 5000 字不发 | `Aliyun.stream` | `Core/AliyunTranslate.cs` `Body` `Limit`、`Translate/TranslateHttp.cs` `PostRawAsync` | 补了 |
| T1.4 签进去的头和写法 | `headers` | `Core/AliyunTranslate.cs` `Headers`；单测 `AliyunSignsWhatIsSent` | 补了 |
| T1.5 ACS3-HMAC-SHA256 签名 | `authorization` | `Core/AliyunTranslate.cs` `Authorization`；单测 `AliyunMatchesOfficialExample` | 补了 |
| T1.6 语言码：简体 zh、繁体 zh-tw、挪威语 no，其余原样 | `code` | `Core/AliyunTranslate.cs` `Code`；单测 `AliyunLanguageCodes` | 补了 |
| T1.7 Code 是字符串或数字；4xx 也读正文；没有 Code 用状态码 | `translation(status:_:)` | `Core/AliyunTranslate.cs` `Read` | 补了 |
| T1.8 哪些算配置问题、哪些算服务问题，各自的说法 | `failure` | `Core/AliyunTranslate.cs` `Describe`；「时间不准」写「这台电脑」 | 补了 |
| T1.9 T1.10 测试向量和错误的例子 | `ProviderSigningTests` | `PlanV49TranslateTests` `AliyunResponses`，期望值照抄 | 补了 |
| T1.11 「开通和密钥」一行、两颗按钮、ⓘ | `TranslateServiceDetail` | `Settings/SettingsWindow.Translate.cs` `AliyunMTFullAccess` | 补了 |
| T1.12 脚注：文字发到哪、超出收费 | 同上 | `Settings/SettingsWindow.Translate.cs` `SettingsUi.Footnote` | 补了 |
| T1.13 官网图标，取到之前橙底「阿」 | `ServiceIcons.site`、`ServiceTile.color` | `Core/ServiceIconRules.cs` `aliyun.com`、`Core/ServiceBadge.cs` `0xFF6A00` | 补了 |
| T1.14 设置搜「阿里云」「AccessKey」找得到 | `SettingsIndex` | `Core/SettingsIndex.cs` `translate.services` | 补了 |
| T1.15 导出只带那两格、同步不带密钥、来回一字不差 | `aliyunServiceTravels` | `Core/ArchiveMacCheck.cs` `ServiceKinds`；单测 `AliyunServiceTravels` | 补了 |
| 传统接口超长的统一说法 | `TranslateError` | `Translate/Providers/CloudProviders.cs` 百度、有道、阿里云同一句 | 补了 |

### f1cd7768 盖回原图（mac `Screenshot/TranslationCard.swift`、`App/AppDelegate+ShotText.swift`、`Storage/Prefs.swift`）

| 细节 | mac | Windows | 状态 |
|---|---|---|---|
| T2.1 卡片右上角从右往左：关闭、拷贝、在浮窗里看、看原文；24 见方、间隔 2、图标 12 | `barButton` | `Screenshot/SelectionOverlayWindow.TranslationCard.cs` `CardButton` `OpenInNewWindow` | 补了 |
| T2.2 点了：卡片收起、图换回没贴译文的，走浮窗那条路；标注照旧；不改设置 | `translateInPanelOnce` | `Screenshot/SelectionOverlayWindow.Translate.cs` `TranslateInPanelOnceAsync`、`Screenshot/ScreenshotSession.cs` `TranslateInPanelAsync` | 补了 |
| T2.3 只认出一个词 → 走浮窗、带查词，扫光先收 | `looksUp` | `Core/WordLookup.cs` `PrefersPanel`、`Screenshot/ScreenshotTranslator.cs` `PrefersPanel` | 补了 |
| T2.3 系统词典里有的两三个词的词组也走浮窗 | 同上 | 没有系统词典（§2 第 5 条） | 不跟（做不到） |
| T2.4 浮窗上点「盖回原图」照盖 | `looksUp` 不传 | `Translate/TranslateHost.cs` `OverlayInPlace` 不传这个判断 | 有 |
| T2.5 两样查词都关着就照旧盖回 | `looksUp` | `Core/WordLookup.cs` `wordMode || dictionary` | 补了 |
| T2.6 新装第一次启动写成盖回原图；默认值不动、升级的不碰 | `Prefs.seedNewInstall` | `Core/NewInstallDefaults.cs` `TranslateScreenshotOverlay` | 补了 |
| T2.7 单测的例子 | `singleWordsGoToThePanel` | `SingleWordsGoToThePanel` | 补了 |

### c8e486a1 盖回的字号（mac `Translate/ScreenshotOverlay.swift`）

| 细节 | mac | Windows | 状态 |
|---|---|---|---|
| T4.1 起因：macOS 27.3 的识字行框忽高忽低 | — | Windows 识字的行框也不稳，多行段同样没量过字高：同一个毛病 | 补了 |
| T4.2 切行时一并数出每行有字的高；每行都量到时取最高的一行 | `textRows`、`measure` | `Core/OverlayPixels.cs` `TextRows`、`Core/ScreenshotOverlay.cs` `tallest`；单测 `MultiLineInkComesFromPixels` | 补了 |
| T4.2 行数对不上照旧退回行框 × 0.95 | `measure` | `Core/ScreenshotOverlay.cs` `rows.Count == segment.LineCount` | 补了 |
| T4.3 单行段、正文判定、去字范围不动 | — | 没动 | 有 |
| T4.4 基线照旧对得上 | `ScreenshotOverlayTests` | `BaselinesAreMeasuredFromPixels` | 补了 |

### 19290123 A5 原文框（mac `Translate/TranslatePanelView.swift` `sourceArea`、`SourceTextView.swift` `fit`）

| 细节 | mac | Windows | 状态 |
|---|---|---|---|
| T3.1 一行起步、最多四行，再多在框里滚；一行按中文字量；上下各 6 | `fit` | `Core/TranslateSession.cs` `SourceHeights` `SourceInset`；单测 `SourceBoxIsOneToFourLines` | 补了 |
| T3.1 只量前 2000 字 | `prefix(2000)` | WinUI 的输入框自己量，不用另量 | 不适用 |
| T3.2 浮窗拖宽、字号变了重新量 | `SourceMeasure` | `Translate/TranslateWindow.cs` `SizeChanged` `SetFontScale` | 补了 |
| T3.3 组字时连拼音一起量 | `onDraft` | WinUI 组字的拼音已经在框里 | 有（真机核，手测 3570） |
| T3.4 按钮那排：有字、组着字、或还有译文时才在，淡入；清空一起收；定高 24 | `showsSourceBar` | `Translate/TranslateWindow.cs` `ShowSourceBar` `SourceBarHeight` | 补了 |
| T3.5 占位一打字当场没；位置就是第一个字的位置 | `hasSource` | 系统输入框自带的占位 | 有 |
| T3.5 占位回来时淡入 | `.transition` | 直接出来（§2 第 10 条） | 不跟 |
| T3.5 划词没取到字换成那句说明 | `missedSelection` | `Translate/TranslateWindow.cs` `MissedPlaceholder` | 有 |
| T3.6 折行、按钮出现时框和下面的卡片平滑让开，浮窗的高跟着 | `settle` | `Translate/TranslateWindow.cs` `FitSource` `SlideFrom` `StepHeight` | 补了 |
| T3.7 划一大段呼出，一出来就是四行高 | `initial: true` | `Translate/TranslateWindow.cs` `FitSource` 浮窗收着时直接到位 | 补了 |
| T3.8 放得下时没有滚动条 | `overflows` | `Core/TranslateSession.cs` `SourceHeights` 上限多给 1 | 补了 |
| T3.9 方向说明在框和按钮之间，caption、次要色、左右 12、淡入 | `directionNote` | `Translate/TranslateWindow.cs` `_note` | 补了 |
| T3.10 上下 8、之间 6；按钮排左 10、右 12 | `sourceArea` | `Translate/TranslateWindow.cs` `SourcePadding` `SourceSpacing` | 补了 |
| T3.11 浮窗最矮 220 不变 | `minHeight` | `Core/TranslateSession.cs` `MinHeight` | 有 |

### 19290123 C2 空状态的猫（mac `TranslatePanelView.results`、`Translate/HistoryView.swift`）

| 细节 | mac | Windows | 状态 |
|---|---|---|---|
| T5.1 还没翻译：标题、三行快捷键（各宽 200）、猫趴在浮窗底边 | `EmptyState(title:)` | `Translate/TranslateWindow.cs` `EmptyContent` → `EmptyState.WithCat` | 补了 |
| T5.2 「还没有收藏」「还没有翻译历史」 | `HistoryView` | `Translate/TranslateHistoryView.cs` `WithCat` | 补了 |
| T5.3 搜不到、出错、没有服务、只能查单词照旧是符号，四周 20 | `emptyStateInset` | `Translate/TranslateHistoryView.cs` `EmptyState.Create`、`Translate/TranslateWindow.cs` `EmptyInset` | 有 |

### 服务色块（mac `Translate/ProviderCardView.swift` `ServiceTile`）

| 细节 | mac | Windows | 状态 |
|---|---|---|---|
| T6.1 十一家的颜色；自己加的 AI 按协议和名字认，认不出的按名字算色相 | `color` | `Core/ServiceBadge.cs` `Color`；单测 `ColorFollowsMacServiceTile` | 补了 |
| T6.2 首字：第一个中文字，或第一个字母的大写；一个字母都没有用第一个字符，空的「?」 | `monogram` | `Core/ServiceBadge.cs` `Letter`；单测 `LetterFollowsMacMonogram` | 补了 |
| T6.3 竖向渐变、白字、边长 × 0.55 | `monogramTile` | `Shell/Ui/ServiceTile.cs`；字体和混色近似（§2 第 9 条） | 有 |

### d46bb93a 翻译的字号

| 细节 | mac | Windows | 状态 |
|---|---|---|---|
| T7.1 原文、占位、译文、读音 title × 字号倍数 | `Style.FontSize.title * fontScale` | `Translate/TranslateWindow.cs` `ApplyFontScale`、`Translate/TranslateCardView.cs` `Theme.Size.Title * _fontScale` | 补了 |
| T7.2 语言名 body、「自动」caption；复制即译 caption；原文那一排和「翻译 ↩」body | `languageMenu`、`header` | `Translate/TranslateWindow.cs` `Theme.Size.Body` `Theme.Size.Caption` | 补了 |
| T7.3 服务名 body、模型和说明 caption、出错那一行 body | `ProviderCardView` | `Translate/TranslateCardView.cs` `Theme.Size.Body` `Theme.Size.Caption` | 补了 |
| T7.4 历史：搜索框和原文 body，范围、分组、译文、时间 caption | `HistoryView` | `Translate/TranslateHistoryView.cs` `Theme.Size.Body` `Theme.Size.Caption` | 补了 |
| T7.5 空状态：标题 title、说明 body | `EmptyState` | `Shell/Ui/EmptyState.cs` | 有（底子） |
| 顶栏语言名用短说法 | `shortTitle` | `Core/Lang.cs` `ShortTitle`；单测 `LanguagePillsUseShortNames` | 补了 |

### 8598600b 翻译的日志

| 细节 | mac | Windows | 状态 |
|---|---|---|---|
| T8.1 每次翻译一行：字数、检测到的语言和目标语言、几个服务、折叠几个、查不查词、用不用缓存 | `Log.translate.info` | `Translate/TranslateCoordinator.cs` `translate.start` | 补了 |
| T8.2 每个服务一行：用缓存 / 好了（毫秒、字数）/ 没成（种类、状态码、截断）；不记服务自己起的名字 | 同上 | `Translate/TranslateCoordinator.cs` `translate.cached` `translate.done` `translate.failed` | 补了 |

### 对着 f50c5fbe 再过一遍找到的（启动器面板、翻译浮窗、翻译历史）

| 细节 | mac | Windows | 状态 |
|---|---|---|---|
| 面板尺寸：搜索线 56、行 40、计算 64、分组 28、底栏 36、四周 6、8.5 行、能拖到 6.5–14.5 行、脚本页 320 | `LauncherPanelView` 开头那几个数 | `Core/LauncherListLayout.cs` `VisibleRows` | 有 |
| Ctrl+K、右键第一行的图标画「做什么」，不是那一行的色块 | `primaryAction` | `Launcher/LauncherModel.cs` `ActionGlyph` | 补了 |
| 列表脚本的行：动词「打开」「粘贴」；右边「网址」「文件」；⌘↩ 和 ⌘C 各做什么 | `primaryAction`、`kindTitle`、`commandReturnAction`、`copyTitle` | `Launcher/LauncherModel.cs` `ListLine` | 补了 |
| 自己的脚本：⌘↩ 显示它那个文件，⌘C 复制路径 | `commandReturnAction`、`copyTitle` | `Launcher/LauncherModel.cs` `OwnScript` | 补了 |
| 动作菜单的分组：「在终端中打开」第一组；脚本的编辑、改别名、关掉接在打开后面；同一件事不列两遍 | `actions(for:)` | `Launcher/LauncherModel.cs` `ActionsFor` | 补了 |
| 同一节的动作连在一起，只有节与节之间有分隔线 | `actions(for:)` 按 0 到 4 的先后加 | `Launcher/LauncherModel.cs` `OrderBy(action => action.Section)` | 补了 |
| 勾着几个时：↩ 看第一个，find 一起显示、⌘↩ 一起打开，别处反过来 | `runChecked` | `Launcher/LauncherModel.cs` `RunMany` `RevealsMany` | 补了 |
| 勾着几个时底栏和 ⌘K 的字：「打开 N 个」「在访达中显示 N 个」「移到废纸篓」 | `checkedPrimaryTitle`、`checkedActions` | `Launcher/LauncherModel.cs` `ManyTitle` `ActionsForMany`、`Launcher/LauncherPanel.xaml.cs` `UpdateFooter` | 补了 |
| 右键点在勾着的行上是对那几个的动作 | `contextActions(for:)` | `Launcher/LauncherPanel.xaml.cs` `OnItemRightTapped` | 补了 |
| 延时截图是计时器、暂停录制是暂停 | `HotKeyAction.symbol` | `Launcher/LauncherActions.cs` `GlyphOf` | 补了 |
| 内置动作的中文搜索词：全部功能、定时、便签、屏幕常亮… | `LauncherItem.aliases` | `Launcher/LauncherActions.cs` `Items` | 补了 |
| 松开修饰键，⌘1…⌘9 的键帽都收掉 | 跟着状态走 | `Launcher/LauncherListView.cs` `Realize` | 补了 |
| 「重新翻译」点一下图标转一圈 | `symbolEffect(.rotate)` | `Translate/TranslateCardView.cs` `turns`、`Shell/Motion.cs` `RotateTo` | 补了 |
| 底栏的「更新到 x」：原地换不了时「到发布页下载 x」、悬停写原因；能换的也有悬停说明 | `UpdateBarHint` | `Launcher/LauncherActions.cs` `UpdateTitle` `RunUpdate`、`Launcher/LauncherPanel.xaml.cs` `UpdateLink` | 补了 |
| 「打开 Windows 搜索设置」那一行右边写「设置」 | `kindTitle` | `Core/PanelFooterText.cs` `SettingsTarget`；单测 `FooterNamesTheNewRows` | 补了 |
| 列表脚本每一行自己的图标；自己过滤时认拼音、按匹配分排 | `resultRows`、`filtered` | 老缺口，不在这一轮的单子里（写进 `MAC-DIFF.md`） | 不跟（这一块） |
| 翻译历史 ⌘K：「复制原文」是文字符号，「取消收藏」是划掉的星 | `HistoryView` | `Translate/TranslateHistoryView.cs` `StarOff` | 补了 |
| 历史开着时一直铺到窗口底边；浮窗矮了跟着矮 | `HistoryView` 占满剩下的高 | `Translate/TranslateWindow.cs` `ResultsBottom` `PanelHeight` | 补了 |
| 「全部 / 收藏」的悬停提示 | `help` | `Translate/TranslateHistoryView.cs` `范围（Shift+Tab 切换）` | 补了 |
| 历史一行里连着的空白并成一个，只取前 200 字 | `HistoryRow.oneLine` | `Translate/TranslateHistoryView.cs` `OneLine` | 补了 |
| 历史搜索框拿着焦点时有焦点环 | `InputBox` | `Translate/InputRing.cs` `Wrap` | 补了 |
| 卡片四颗按钮的读屏名带服务名，收起那颗另有一句说明 | `accessibilityLabel` | `Translate/TranslateCardView.cs` `SetHelpText` | 补了 |
| 朗读中读屏名不变 | 固定「朗读……的译文」 | 说「停止朗读」：听不见图标在动，念出来更清楚 | 不跟 |
| 讲解卡的喇叭只读译文第一行 | `speechText` | `Core/SpeechText.cs` `ForCard`；单测 `ExplanationCardsReadOnlyTheTranslation` | 补了 |
| 大模型最后一段和「完成」同时到也跟到底 | `follow` `followsEnd` | `Translate/TranslateCardView.cs` `IsStreaming` | 补了 |
| 卡片已经在、下一段用缓存的长结果时滚到最底下 | 同上 | 停在开头（§2 第 12 条） | 不跟 |
| 顶栏语言名放不下时从中间省略 | `truncationMode(.middle)` | 末尾省略：WinUI 的文字只能省略末尾 | 不跟（做不到） |
| 卡片标题行高 18 | `frame(height: 18)` | 20（§2 第 11 条） | 不跟 |
| 历史的快捷键 | ⌘Y | Ctrl+H，两边各按自己系统的习惯，早就定了 | 不跟 |
