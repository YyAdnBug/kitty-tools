# Kitty Tools Windows 版：第四十七版方案（跟上 mac 0.12.0，总表与分工）

2026-12-22。用户：「windows开启多会话。对齐macos最近所有的功能」。之前定的照旧：整个样式和布局都要对齐 macOS，做不到的标注出来；多注意每一个功能的细节；
写完由 Windows 那边编译、验证（编译检查不在 Mac 上另做）。

**状态：审查方在 Mac 上写，一行不编译、不跑单测、不上机**（同 PLAN-v29–v45 的分工）。分十一块（§2），每块一个会话、一条分支、一份自己的方案（PLAN-v48–v58），
主会话并到 `claude/win-v47`，最后收 `REVIEW.md`、`HANDTEST.md`、`MAC-DIFF.md`、`STATUS.md`、`changelog.json`。版本：**0.7.0**（0.6.0 已发布，`windows-v0.6.0`）。

- **2026-12-23 改：mac 撤回了「界面做减法」前三批，Windows 跟着撤。** 测试版的用户说新排版不好看，用户定的「还是改回之前的」（mac 12-22 晚）。
  参照从 `f50c5fbe` 换成 **`9405a9fe`**，两个版本之间 `macos/` 只差三个撤回提交：`83b13a1f`（剪贴板来源只说一次、启动器不逐行写「应用」、原文框跟着字数长、空状态的猫）、
  `fde79931`（六种颜色、六档字号）、`2398d754`（主界面分主次、第一次打开先按 Alt+C、介绍页的图、介绍一次晾衣绳）。
  所以 §1 里的 87–96 条不做了，那几处回到 0.6.0 的样子；同一批里没撤的（只淡入、从小放大、右键菜单、少 26 个选项、删演示、左键点图标、图标样式）照旧。
  下面写 `f50c5fbe` 的地方，读的时候都换成 `9405a9fe`；各块的规格是照 `f50c5fbe` 抄的，这几处以撤回后的为准。
- **对照范围**：mac `2f411010`（0.6.0 对齐到的那一刻）..`f50c5fbe`（0.12.0 写完，分支 `claude/v0120`）。0.11.1 没单独发，并进了 0.12.0。
  用户看得到的改动以 mac `changelog.json` 0.12.0 的 96 条为准（§1），另加 0.11.0 在 `2f411010` 之后补的 9 条。
- **读 mac 只读 `f50c5fbe`**：在 `/Users/yy/Desktop/yy/Codes/Tauri/kitty-tools-macos` 里 `git show f50c5fbe:macos/KittyTools/<路径>`、`git show <提交> -- macos/ .claude`、
  `git diff 2f411010 f50c5fbe -- macos/KittyTools/<路径>`。同一件事常常先加后改再删（设置里的演示先做满、后来整个删掉）：**以 `f50c5fbe` 现在的样子为准**。
- **对照的 Windows**：`claude/win-v47` = `origin/windows` `8595ac5f`（0.6.0）+ R248「只冻结鼠标所在的屏幕」+ 底子两个提交（§4）。路径相对 `windows/`。
- **怎么读**：「照做」= 行为、默认值、文案、样子照 mac；「换成 Windows 的做法」= 功能跟、做法写在那一块的方案里；「已有」；「不适用」= 只在 macOS 上成立；「不跟」= 用户拍过不跟的，或做不到（理由进 `MAC-DIFF.md`）。

## 1. 逐条去向

### 1.1 mac 0.12.0 的 96 条

| 块 | 更新日志第几条 |
|---|---|
| clip 剪贴板、片段 | 14 搜索框右边的范围标签；37 片段挪进插件；87 每行右边只写时间 |
| launch 启动器、翻译 | 13 盖回原图：卡片上「在浮窗里看」、只有一个词改走浮窗、新装默认盖回；17 文件搜索另加文件夹；27 阿里云翻译；88 不逐行写「应用」；89 原文框跟着字数长；43 盖回字号按实际字高（核） |
| shot 截图 | 12 图上选字 + 两个 ▾；19 涂黑；20 不透明；45 晾衣绳从哪里叫出来；46 绳上转 GIF / 压缩 / 修剪出来的也挂上；49 拍得到自己的面板和胶囊（核）；85 菜单开着时也能截（核）；96 角落叠满时介绍一次晾衣绳 |
| upload 上传、长截图 | 3 截图上传并拷贝链接；61 长截图拼接的新算法 |
| camera 摄像头小窗 | 4 录屏叠加摄像头 |
| settings 设置窗 | 30 侧栏跟手、先出第一屏；32 换页不淡入滑入；33 「+」挪到标题右边；34 翻译服务收成一行、截图页重新归类、页头不重复页名、根页没有返回；36 演示全部删掉；39 ⓘ 平时不显示；40 少 26 个选项；44 强调色覆盖开关、分段（核） |
| calm 主界面、引导、插件页 | 29 左键点图标；80 一格都没有时弹菜单；93 主界面分主次；94 第一次打开先按一次 Alt+C；95 插件介绍页的图、说明精简；84 面板不被对话框盖住（核）；91 功能颜色收尾 |
| windows 窗口布局、切换器 | 1 2 窗口布局；7 8 15 窗口切换器；16 启动器搜开着的窗口 |
| input 鼠标、滚动、睡眠 | 22 保持唤醒自动停；23 睡眠关蓝牙连回键鼠；26 鼠标按键发快捷键 / 系统动作；38 平滑滚动页的「鼠标按键」一行；52 55 59 81 82 平滑滚动 |
| island 顶部胶囊、提醒、便签 | 6 文件暂存；25 有序列表自动重编号；56 挂着的提醒换屏错位；57 「每隔一阵」不再被悄悄从头数；60 减弱动态效果时符号不弹跳 |
| log 日志、更新 | 18 日志窗口和诊断包；21 测试版频道；31 表情缩略图（核）；48 两个下载站取版本大的（核） |
| 底子（已做，§4） | 42 面板出来只淡入；90–92 空状态的猫、六种颜色、六档字号：做了又跟着 mac 撤回 |
| 用户拍过不跟 | 5 按住说话（转文字）；24 键位映射 |
| 只在 macOS 上成立 | 9 10 启动台；11 空闲时也留一块刘海；28 吸附到网格并整理（资源管理器自带「自动排列图标」「将图标与网格对齐」）；35 50 51 53 54 64–79 菜单栏收纳；41 月历和日程；47 程序坞；58 面板圆角白边；62 63 中文系统上图标画成字；83 磁盘图标；86 最小化后从程序坞消失 |

### 1.2 mac 0.11.0 在 `2f411010` 之后补的 9 条

外部推送「更多例子」→ log；晾衣绳的图钉、钉图放大缩小两颗钮能连点、停在钉图上就能捏合不漂、尺寸贴选区左边、尺寸 / 译文卡片 / 录制条能拖开 → shot
（开录后控制条接在录制条那里是现成的：`RecordingHud.Anchor` 读 `RecordBarBounds()`，拖过以后它给的就是拖到的位置，shot 核一下）；
鼠标中键侧键设快捷键 → input；恢复默认只恢复真改过的、撤销不盖之后改的 → settings。

### 1.3 `MAC-DIFF.md` 里 Windows 自己「还没对齐」的旧账（这次顺手清掉）

| 块 | 旧账 |
|---|---|
| shot | 截图遮罩三条（框选时保持原色、放大镜、样式托盘位置）；几条提示还没带缩略图（`NoticeHost.ShowWithImage` 现成） |
| clip | 列表高亮圆角 4 → 10（启动器已经是 10） |
| launch | `Theme.ServiceBadge` 品牌色和 mac `ServiceTile.color` 不一样的几家；`port` 的行带项目目录；「在文件里搜」那一行在上面有固定行时不出（`LauncherModel.Assemble` 的 `wantsFallback`，mac 是 `head.isEmpty`） |
| settings | 提示停多久换成下拉；「快捷键 ›」跳过去描那一节的标题 |
| camera | 角落视频卡里压缩过的不再出「压缩」 |
| log | 跳过了的版本，关于页只给「取消跳过」「更新内容」 |
| calm | 「从小放大」全 App 不一致（剪贴板的菜单放大、别处不放大）：照 mac `f50c5fbe` 逐处定；右键菜单的图标和键位照 mac 去掉（全 App 一起，REVIEW Q4） |

全 App 正文 13、卡片圆角 10、发丝线 1 物理像素仍按 PLAN-v7 §2 换算，不算没对齐。

## 2. 分块

| 块 | 内容 | 方案 | REVIEW | 手测 | 规格 `reference/mac-0.12/` |
|---|---|---|---|---|---|
| clip | 剪贴板面板、片段改插件 | PLAN-v48 | R249–R256 | 3470–3529 | `a1-clipboard.md` |
| launch | 启动器、翻译 | PLAN-v49 | R257–R264 | 3530–3589 | `a2-launcher-translate.md` |
| shot | 框选、标注、图上选字、钉图、晾衣绳、截图历史 | PLAN-v50 | R265–R272 | 3590–3649 | `b-screenshot.md` |
| upload | 截图上传、长截图拼接 | PLAN-v51 | R273–R280 | 3650–3709 | `c1-upload-scroll.md` |
| camera | 录屏摄像头小窗、录制条 | PLAN-v52 | R281–R288 | 3710–3769 | `c2-camera.md` |
| settings | 设置窗 | PLAN-v53 | R289–R296 | 3770–3829 | `d-settings.md`（写了一半，接着写） |
| calm | 主界面、第一次打开、插件页、托盘菜单 | PLAN-v54 | R297–R304 | 3830–3889 | `e-calm-ui.md` |
| windows | 插件「窗口布局」「窗口切换器」、启动器搜窗口 | PLAN-v55 | R305–R312 | 3890–3949 | `h-windows.md` |
| input | 鼠标按键、平滑滚动、保持唤醒、睡眠关蓝牙 | PLAN-v56 | R313–R320 | 3950–4009 | `f-input.md` |
| island | 顶部胶囊的文件暂存、提醒、便签 | PLAN-v57 | R321–R328 | 4010–4069 | `g-island-notes.md` |
| log | 日志、诊断包、测试版频道、更新 | PLAN-v58 | R329–R336 | 4070–4129 | `i-log-update.md` |

和系统自带重叠的两样（窗口布局、窗口切换器）按「所有的功能」照做，做成**默认不添加的插件**；用户看完说不要，整个文件夹删掉就行，别处不受影响。

**谁拥有哪个文件**（别人要动，只加最少的几行）：

- `Settings/` 的外壳、共用件和每一页的排法归 **settings**。别的块要加设置：新行、新页写在自己的分部文件 `Settings/SettingsWindow.<名>.cs` 里，在原来那一页插一行调用；不重排页、不改共用件。`settings` 最后并，由它把各块的新行摆进新的结构里。
- `Shell/HomePanel*`、`Onboarding*`、插件页 / 介绍页、`TrayMenu.cs` 的排法归 **calm**；别的块只在表里加自己的一项。
- `Notice*.cs`（顶部胶囊）归 **island**；`Log.cs`、`App/Update*` 归 **log**；鼠标低级钩子归 **input**，谁要鼠标的全局动静先看能不能用轮询或自己的窗口，别再装一个。
- `SelectionOverlayWindow.*`、`ScreenshotCard`、`PinWindow`、`Clothesline*`、`ShotHistoryWindow` 归 **shot**；upload 往右键菜单里各加一项、camera 只在 `BuildRecordBar()` 加一颗钮、动录屏管线。
- `LauncherModel*`、`LauncherPanel*`、`Translate/` 归 **launch**；windows 的「搜开着的窗口」写成 `LauncherModel.Windows.cs`，`LauncherActions.cs` 谁要加内置动作就加一行。
- 插件介绍页的图归 **calm**，按插件的键（字符串）画，新插件 `windowLayout`、`windowSwitcher` 和改成插件的 `snippets` 也由它画；介绍页的字（`PluginCatalog` 那一条）由做那个插件的块写。
- 截图自检（`App/UiSnapshotProbe.cs`）：自己的新画面写在 `UiSnapshotProbe.<块名>.cs` 分部文件里（已经改成 partial），主文件只加一行调用。

## 3. 各块共同的约定

1. **分支**：从 `claude/win-v47` 切：
   `git -C /Users/yy/Desktop/yy/Codes/Tauri/kitty-win-v47 worktree add /Users/yy/Desktop/yy/Codes/Tauri/kitty-win-v47-<块名> -b claude/win-v47-<块名> claude/win-v47`。
   只在自己的 worktree 里改、提交；**不推送、不并别的分支、不动别的 worktree 和主检出**（`kitty-tools-macos` 是用户在用的 mac 检出，只读）。
2. **先写规格再写代码**：把自己那一片的 mac 提交从头读完（不光看标题），边读边写进 §2 表里那份规格——每个细节：默认值、中英文案、什么时候出、键盘和焦点、颜色尺寸间距字号圆角、动效曲线和时长、
   空的 / 出错 / 没授权、提示和按钮、撤销、读屏名字、设置项（键名、默认值、在哪、搜索词、同步导出）、和别的功能的联动、边界；算法把公式、常数、单测期望值抄全。写一段提交一段：会话断了能接着写。
3. **只改 `windows/` 里的文件**。红线、和 mac 统一什么、提交格式照 `AGENTS.md`；刻度和共用部件照 `PLAN-v7.md` §2 和本页 §4；设置的三层结构照 `PLAN-v28.md`；
   英文照 `PLAN-v37.md` §3（界面字一律 `T("中文")`，译文照 mac `Localizable.xcstrings`）。
4. **没有编译器**（这台 Mac 没装 .NET，也不装）：照仓库里已有的写法写，别发明新的模式；P/Invoke 走 CsWin32（`NativeMethods.txt` 加名字，加在最后、一块一段）；Native AOT、零反射、只用微软的包；
   新的纯逻辑放 `KittyTools.Core` 并配单测，期望值照 mac 的单测、注明「期望值照 mac」。§5 的坑先看一遍。
5. **设置项**：新键名照 mac `Storage/Prefs.swift`；两边意思一样的进 `Core/Sync/SettingsSyncMap.cs` 的 `Shared`，Windows 独有的进 C 组；每一行在 `Core/SettingsIndex.cs` 登记并挂锚点。
   `SettingsSyncTests` 的两个条数（现在 Shared 137、C 组 26）照自己加的改，交接里写「Shared +N、C 组 +N」。默认值照 mac，已有的键不改名。
   新属性写在自己的分部文件 `App/Settings.<块名>.cs`（`Settings` 已经改成 partial），同一处不要都往 `Settings.cs` 末尾加。
   **要迁移的**：`Settings.Version`（现在 5）和 `Schema.Steps`（剪贴板库、便签库）各写一步**幂等**的、自己占下一个号，方案 §3 写明；主会话并的时候按先后重新排号。
6. **英文表**：自己那一区的 `L10nTable.<区>.cs`，新开一个文件也行（登记进 `Parts()`）。`L10nTable.Kept.cs` 里是 mac 删了、Windows 还在用的句子：自己写的键和它重了就把 Kept 那条删掉。
   写完跑 `python3 windows/tools/l10n-mac.py --leaks`，要没有输出。
7. **日志**：新功能照 mac 每个动作记一行，写法照现有的 `Log.Info("<前缀>.<事件> 键=值")`（前缀照 PLAN-v46 §4），只记发生了什么和数字，不记内容、文件名、路径、窗口标题、网址、密钥。底座和窗口是 log 块的事。
8. **文档只写自己那份方案**（`PLAN-v<NN>.md`）：§1 逐条对照（mac 提交 / Windows 原来 / 怎么做 / 规模）；§2 替用户定的；§3 交接（每条一个 R 号：改了什么、Windows 那边先核对什么、要你们做什么）；
   §4 手测（用自己那一段编号，写法照 `HANDTEST.md`）；§5 更新日志建议（type 只用 feat / fix / perf / ui，中英两份）；§6 `MAC-DIFF.md` 要加 / 要删的；§7 细节核对表（规格里每一条细节 → 代码在哪 / 为什么不一样）。
   **`REVIEW.md`、`HANDTEST.md`、`MAC-DIFF.md`、`STATUS.md`、`AGENTS.md`、`changelog.json`、`Directory.Build.props` 不碰**，主会话并的时候照 §3–§6 收进去。
9. **做不了的不硬做**：没有对应的系统能力、或者要放弃系统材质 / 无障碍的，写进 §1「不跟」和 §6，继续下一条。「Windows 用户的习惯」不是样式布局不一样的理由。
10. **提交**：`<type>(win): <描述>`，标题一行 70 字以内，正文写改了什么、结尾写「没编译」。最后一个提交的正文是这一块的报告。
11. **收尾前自查**：拿 §7 的表逐条对一遍代码；`git diff claude/win-v47 --stat` 里只有自己该动的文件；`--leaks` 没有输出；每个新类型、新方法都有人用。
12. 做完回一句：分支名、最后的提交号、没做成的、要用户定的。

**临时热键号**（`RegisterHotKey` 的 id，常规动作从 1 往上数）：已用 920、929、932、933、935、960、961、963–966、970–982。新的只用自己那一段：shot 940–944，upload 945–947，camera 948–950，windows 951–957，island 958–959。

## 4. 底子（已提交，各块直接用）

- **功能颜色**（`Shell/Theme.cs` 的 `Theme.Family`）：一个功能一种，和 0.6.0 一样（六种颜色那一版跟着 mac 撤回了）。新加两种：窗口布局陶土色 `WindowLayout`、窗口切换器系统青 `WindowSwitcher`
  （mac 程序坞预览那一色）。哪个键用哪种颜色只在 `Theme.Family.For(key)` 一处：片段 = 剪贴板的蓝，鼠标按键 = 快捷键的橙，顶部胶囊、插件页 = 通用的灰，`warning` = 系统橙。便签的黄底上符号用黑，别的用白。
- **字号**：没有「六档」了，`Theme.Size` 和拦写死字号的单测都删了，字号照旧写数字。0.6.0 里就有的字用 0.6.0 的数字；新写的字照 mac 同一处的字号，20 以下加 1，20 以上和等宽的不加。
  mac 的系统字号：caption / footnote 10、subheadline 11、callout 12、body / headline 13、title3 15、title2 17、title 22。
- **空状态**：都带符号（`EmptyState.Create`），没有猫了（`WithCat` 和 `PeekingCat` 的 still 删了）。
- **面板入场**：都换成 `Motion.Appear`（只淡入，mac 42 条）；`Motion.Entrance` 只留给从某一边出来的东西。新面板用 `Appear`。
- **英文表**：重新从 `9405a9fe` 导入 5925 条（`L10nTable.Mac.cs`，生成的、不手改）。
- **新功能的键**：`windowLayout`（同 mac）、`windowSwitcher`（mac 是程序坞预览插件里的一半，Windows 单独一个插件）、`snippets`（改成插件，键不变）。插件在 `Shell/Feature.cs` 和 `KittyTools.Core/PluginCatalog.cs` 两处登记，`PluginCatalogTests` 查齐全。
- **功能图标**：mac 这段时间 `icons/` 没变，不用重新生成。新插件的图标看 mac 用的是不是 `icons/feature/` 里的；是 SF 符号的换 Segoe 里最接近的（SF 符号只许用在 Apple 平台）。

## 5. 上一轮在真机上踩过的坑

1. 同一个元素不能又设 XAML `OpacityTransition`（或门面 `Translation`）又拿 `ElementCompositionPreview.GetElementVisual` 做动画：抛「拒绝访问」，整个进程退（0xC000027B）。外层管透明度、里层做缩放位移。
2. 透明的 WinUI 窗口在用户机器上是白的。分层窗口（`UpdateLayeredWindow`）能用，但再设「不进截图」会整个看不见。圆的、异形的小窗：不透明窗口 + `SetWindowRgn`，或者分层窗口自己画。
3. 透明舞台窗口里 `LayerVisual` + `DropShadow` 画出来是黑块 → 用 `NoticeRules.ShadowRings` 叠圈。
4. 构造函数里异步取色、取图的放在最后：缓存命中会同步走完，字段还是空的。
5. 新窗口露面用 `WindowReveal.WhenDrawn`、收起用 `WindowReveal.HideNow`，不然闪白闪黑。
6. 小窗口有系统最小宽和一圈细边框：`SetBorderAndTitleBar(false, false)` + `NoteDeckTiny.Allow(frameless)`；`SetWindowRgn` 裁不掉 DWM 的外框。
7. 拿 WinRT 托管包装当键的表会被 GC 换掉 → 用 `SettingsUi.Keep` 留住。
8. 列表「换之前」要拷一份再比。窗口给自己截图看不出透明处是黑的，要加屏上逐帧自检（照 `--notice-screen-test`、`--overlay-screen-test`、`--motion-screen-test`）。自检里不真装钩子。
9. 编译常断的：`TreatWarningsAsErrors` + Nullable；`System.IO.Path` 和 `Shapes.Path`、两个 `DispatcherQueueTimer` 撞名写全名；`default` 传重载写明类型；指针判空用 `== null`；unsafe 类 / 方法里不能 await；
   元组字段别叫 `Rest`；缺 `using KittyTools.Infrastructure`；局部变量和参数重名（CS0136）；`out` 没赋值（CS0165）；字面量里的 U+2028 / U+2029 要转义；单测的 MSTEST0017（期望值在前）、MSTEST0032（恒真断言）也断编；XAML 报「Unknown type」多半是 C# 没过带出来的。
10. 网址协议启动的参数按「正好两个」认（防引号注入）。拿自己的窗口试过不算，跨进程的事（读别的程序、发键、切窗口）要在真程序上验，手测里写明用哪个程序。
11. 低级钩子的回调里只做判断，活儿投回界面线程；超过系统时限会被静默摘掉，要有「还装着没有」的检查。

## 6. 合并和核验

- **复查**：每块做完，主会话另起独立的复查（细节漏没漏、会不会错、「不跟」站不站得住），问题退回那个会话补。
- **合并顺序**：log → clip → launch → shot → camera → island → upload → input → windows → calm → settings（设置窗最后，由它的会话把 `claude/win-v47` 并进自己的分支、把各块的新行摆好）。
  每并一块核一遍 `SettingsSyncTests` 的条数、`Settings.Version` / `Schema.Steps` 的号、`Parts()`、`NativeMethods.txt` 没有重复。
- 全部并完：各块里剩下的 `Theme.Size.*` 换回数字（`git grep -n "Theme.Size\|WithCat"` 要没有结果）；收共用文档；0.7.0 的更新日志（中英）。
- **推送和给 Windows 的开工指令要用户点头**；发布、打 tag 由用户决定。
