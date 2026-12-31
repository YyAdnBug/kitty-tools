# Kitty Tools Windows 版：第六十九版方案（PLAN-v62「launch」块：启动器、App 快捷键面板、资源管理器右键）

2026-12-31。PLAN-v62 §2 的 launch 一块：mac 0.12.1 新 39（右键跑自己的脚本）、40（选中时也能新建）、49（路径面包屑、隐藏项、200 项）、74（书签读不到分清原因）、98（快捷方式给原身）；
旧 19（文件直接拖出去）、32（就地设快捷键）、36（识别二维码）、95 139（解压、移动那几条）、105 110 123 124 125、142（收起再打开不留底色）；另把这三个界面的动画和操作逐处对了一遍 mac 源码。

**状态：在 Mac 上写的，一行没编译、没跑单测、没上机（这台 Mac 没有 .NET）。** 分支 `claude/win-v62-launch-cc5fac`（从 `claude/win-v62` 的 `ba5a83d3` 切），交接 R417–R426，手测 4780–4859。
第二轮（同日，接在 `babefbde` 后面）：另一份独立复查的 20 条改了 18 条，第 14 条在 settings 那边改，第 17 条不改（§8），接上别的块留的话（§3.10），再加 mac 当天中午的 `0eed7e1c`（列文件夹时地址行固定、⌘↑ 和 ⌫ 回上一级）。
第三轮（同日，接在 `6ad474e1` 后面）：主会话的查漏清单（gap-2、gap-4、gap-5、gap-6 归 launch 的，和动画清单 19 处），逐条结果在 §3.11；共用的「出错说人话」`ErrorText.For` 也在那里。
规格 `reference/mac-0.12.1/launch.md`（先写的规格后写的代码），样子以 `41cd47d1` 为准，路径模式以 `0eed7e1c` 为准。`REVIEW.md`、`HANDTEST.md`、`MAC-DIFF.md`、`STATUS.md`、`AGENTS.md`、`changelog.json`、`Directory.Build.props` 没碰，要改的写在 §3–§6。

- 对照的 mac：路径 `06eba2ab` `0eed7e1c`；拖出去 `11555c43`；就地设快捷键 `4a16eba2`；书签 `36e492d1`；脚本 `9507f7b9` `cabaef73`；右键脚本、选中时新建 `ac4e9f05`；识别二维码 `69df0553`；替身 `d6194883` `e2560c6a`；收尾 `265e4fae`。
- 设置同步表：**Shared +7，C 组 +0**（168 → 175）：`launcherPathHidden`（默认 true）、`finderMenuScanCode`（默认 false）、`finderMenuNewBeside`、`finderMenuScripts`（默认 true）和这三项的 `finderMenuTop…`。`Settings.Version` 没动、没有迁移。
  第三轮另加四个只在 Windows 之间同步的（WindowsOnly 29 → 33）：`finderMenuCopyShellPath`、`finderMenuCopyStem`（默认都不显示）和它们的 `finderMenuTop…`。
  就地设的快捷键存在原来的 `LauncherCommandHotKeys`（C 组，Windows 之间同步），编号多三种前缀：`app:` `web:` `action:`。旧版本读到不认识的编号不注册、原样留着。
- `NativeMethods.txt` 没加东西、没用热键号、没加任何包。
- 新文件：Core `ScriptScope.cs` `LauncherHotKeys.cs` `ErrorText.cs`；`Launcher/` 的 `LauncherModel.HotKeys.cs` `CommandKeyRecorder.cs` `LauncherHotKeyPage.cs` `LauncherPathViews.cs` `LauncherDrag.cs` `ScriptWaits.cs`；
  `Shell/Motion.Launch.cs`、`App/MotionScreenProbe.Launch.cs`、`Settings/SettingsWindow.NewLaunch.cs`；单测 `PlanV69LauncherTests.cs` `ErrorTextTests.cs`。

## 1. 逐条对照

| mac | 提交 | Windows 原来 | 怎么做 | R |
|---|---|---|---|---|
| 路径模式第一行是能点的面包屑；文件夹行尾箭头点进去；放不下从前面省成「…」 | `06eba2ab` | 第一行是文件夹名 +「上一级 · 这个文件夹」，行尾写种类 | **照做**；盘符那一截写「C:」（§2 第 1 条） | R417 |
| 隐藏的项照原位排、淡一点，行尾眼睛 / ⇧⌘. 收起并记住；`.DS_Store` 这类平时不列 | `06eba2ab` | 都列着，看不出是隐藏的 | **照做**，Ctrl+Shift+.；「平时不列的」是系统保护的（隐藏 + 系统属性） | R417 |
| 顺序同访达、最多 200 项；没打完的那段正好是个文件夹就当进到它里面 | `06eba2ab` | 50 项；最后一段要打 `\` 才进去 | **照做** | R417 |
| 面包屑那一行固定在搜索框下面，只有下面的行滚；⌘1–9 从下面第一条看得见的行编起 | `0eed7e1c` | 跟着滚走 | **照做** | R417 |
| 回上一级：⇧Tab、⌘↑、路径末尾按 ⌫；回去后选中来的那个文件夹；上一级那一截的提示写「返回」和键 | `0eed7e1c` | 只有 Shift+Tab，回去停在第一行 | **照做**，⌘↑ = Ctrl+↑，另加资源管理器习惯的 Alt+↑ | R417 |
| 输的是路径时没有 ⌥↩ 访达搜索、⌃↩ 网页搜索 | `0eed7e1c` | 有 | **照做**：提示、Ctrl+K 两项、键都没有，按了响一声 | R417 |
| 读不出来的写在一行里、能在访达中打开 | `06eba2ab` | 只有一行灰字 | **照做**：没有权限、没反应的给「在资源管理器中打开」那一行（资源管理器会问要不要用管理员权限继续） | R417 |
| 文件、文件夹直接拖出去，勾几个一起拖，只拷贝 | `11555c43` | 没有 | **照做** | R418 |
| 按着的那一行变暗；拖起来、收起后不留悬停底 | `11555c43` | 收起时行整个重建，本来不留；按着没有变化 | **补上**按下变暗、拖起来去掉底色 | R418 |
| ⌘K「设置快捷键…」就地录；快捷键页「自己加的」 | `4a16eba2` | 只能到设置里给命令设 | **照做**：应用、命令、脚本、网页搜索、快捷链接、内置动作、状态都能设 | R419 |
| 撞了键「改给这个」 | `4a16eba2` | 只说撞了 | **照做**（就地录的那一页和「自己加的」；设置窗原来的录制框归 settings，§3.9） | R419 |
| 书签读不到分清：没权限 / 没文件 / 读不了，下次呼出就再读 | `36e492d1` | 都算「没找到书签文件」，10 分钟内不再读 | **照做**，另分出「浏览器占着」（Windows 才有的独占打开） | R421 |
| 读书签、解析、转拼音都不在主线程 | `36e492d1` | 早就在线程池里 | **已有** | — |
| 脚本文件夹各读各的，断开的网络盘不拖累别的 | `cabaef73` | 一起读，一个卡住全都不更新 | **照做** | R420 |
| 重新打开后快捷键 / 鼠标键第一下就能跑脚本 | `cabaef73` | 启动器没开过时按了没反应 | **照做**：先注册着，按了先读再跑，最多等 5 秒，读不到说清楚 | R420 |
| 很长的一行输出不卡；`ESC ( B` 这类不漏出来 | `cabaef73` | 正则按长度的平方涨；漏「(B」 | **照做** | R420 |
| 网址里的中文域名照原样 | `cabaef73` | `Uri.Host` 本来给的就是中文 | **已有** | — |
| 睡过之后不误报超时 | `cabaef73` | .NET 的计时器不算睡着的时间 | **已有**（注释写明） | — |
| 停脚本时连它起的一起停，退出 App 时也停 | `cabaef73` | 停的时候是；退出时不停 | **补上**退出时停 | R420 |
| port 退出带进程号；搜窗口选最小化 / 隐藏的能切过去 | `265e4fae` | 早就按 PID 认；切换器那条路会还原 | **已有**，手测里核 | — |
| 「1,5*2」小数逗号（按地区） | `265e4fae` | 一律当千分位 | **照做** | R421 |
| 文件还没查到就按 ↩，不打开上一个词的 | `265e4fae` | 打开了上一个词的第一条 | **照做**：先记下，查到了执行第一条；列表脚本同样 | R421 |
| 同一个 App 开着两份时强制退出关对那一份 | `265e4fae` | quit 列表一份一行但看不出哪份；应用行的 Ctrl+K 只管第一份 | **照做**：副标题写 `PID n`；应用行上几份时不给退出那几项 | R421 |
| 右键跑自己的脚本 | `ac4e9f05` | 没有 | **照做**：开头写 `@kitty.finder` | R424 |
| 选中时也能新建文件 | `ac4e9f05` | 只有空白处 | **照做**；Windows 只有「文本文件」一种，所以是一个直接的动词 | R425 |
| 图片右键「识别二维码」，默认不显示 | `69df0553` | 只有「拷贝图中文字」顺带认 | **照做** | R425 |
| 「拷贝路径」替身给原身的 | `d6194883` | 给 .lnk 自己的路径 | **照做**，替身 = 快捷方式 | R425 |
| 「在“X”中打开」替身打开原身 | `e2560c6a` | 没有「用 App 打开」这一项 | **不适用** | — |
| 外接盘改名，「移动到」里跟着换 | `265e4fae` | 只认插上、拔掉 | **照做**：切到资源管理器时再问一遍盘（最多 5 秒一次） | R425 |
| 解压、移动后名字保持包里的写法 | `265e4fae` | Mac 打的包里「が」「한」解出来是拆开的 | **反过来做**：合回一个字（§2 第 4 条）；移动、复制不改名，本来就一样 | R425 |
| 包里两个名字在这块盘上重名，说清楚、原包不移走 | `265e4fae` | 悄悄少一个 | **照做**，只差大小写的那种；只数 zip | R425 |

**不跟**：
- 网盘里弹出右键菜单（`finderPopup`）：那是 macOS 在 iCloud、网盘里不给扩展菜单才做的。我们的菜单是 `HKCU` 的静态动词，OneDrive 的同步文件夹就是普通 NTFS 文件夹，照样出；手测 4839 核一遍，不出再做。
- 快捷指令、宗卷推出、SSH_AUTH_SOCK、恢复「文件和文件夹」授权：Windows 没有对应的东西。
- App 快捷键面板里收起的「移动与调整大小」：那是 macOS 15 系统菜单自带的一组，Windows 程序的菜单里没有。

## 2. 替用户定的

1. **盘符写「C:」**，不画成磁盘符号：Windows 不止一块盘，画成一样的符号看不出是哪块。
2. **文件夹总排在前面**：资源管理器按名称排就是这样（mac 跟访达里那个开关）。
3. **隐藏的项 = 点开头，或者带隐藏 / 系统属性**；隐藏 + 系统两个都带的（`desktop.ini`、`$RECYCLE.BIN`）没打字时不列，打字找得到，等于 mac 的 `.DS_Store`。
4. **解压出来的名字合回一个字**：mac 是「保持包里的写法」，因为 mac 上两种写法是同一个文件。NTFS 上它们是两个文件，拆开的在资源管理器里看着散架、按正常打法搜不到，所以反过来合起来。只动带组合符号、韩文字母的名字。
5. **就地设的快捷键和命令的快捷键存在一起**（C 组），不进和 mac 同步的那几类：应用的编号两边对不上（mac 是 bundle id，Windows 是 exe 路径 / AUMID）。
6. **「自己加的」里东西不在了的写「这台电脑上没有它，按了不会响应」**，不删：别的电脑同步来的、快捷方式还没扫到的，过一会儿可能就有了。
7. **撞键的话照 mac**：「和启动器里的「X」重复」；设置窗里原来那句「和启动器命令「X」重复」没动（归 settings）。
8. **等脚本读完时的提示用普通提示**（不带转圈）：顶部提示的「进行中」样式要进度数，这里没有。
9. **右键脚本的确认框**用小窗口 + ContentDialog（同解压问密码），不用启动器：右键的时候启动器没开着。
10. **右键不改选中**（mac 的右键菜单对着被点的那一行、不挪高亮）：以前 Windows 会把选中挪过去。
11. **浏览器占着**单独一句话：Chrome、Edge 有时把书签文件独占着，关掉浏览器就好了，说成「检查读取权限」会让人白折腾。
12. **列表脚本停 0.15 秒再跑**（原来 0.25 秒，同一组参数不等）：和 mac 一样。PowerShell 起得慢，多跑一次只是多撤一个进程。
13. **「识别二维码」一次最多 50 张**（同 mac），「拷贝图中文字」照旧 20 张没动（识字比认码慢得多）。

## 3. 交接

**先编译、跑单测**：`SettingsSyncTests` 期望 175 / 29；`PlanV69LauncherTests`（新）、`PathBrowseTests`、`ExplorerMenuTests`、`L10nTests` 改过。

### R417 启动器路径模式

- 改了：`PathBrowse`（面包屑、隐藏、200 项、`FolderNamed`、`Branch`、`GoesUpOnDelete`）、`LauncherListLayout`（固定行 `pinned`；滚动离顶不到 12 时回到 0）、`LauncherModel.BrowsePath`（读过的文件夹存成一张表，不再只记一个）、`LauncherRowView`、`LauncherPathViews`。
- 先核对：`LauncherCrumbs` 是自己写的 `Panel`，量的时候从前面一截一截省；省掉的摆到 −10000，靠列表裁掉。面板拖窄、拖宽时省的截数跟着变。
- 固定的那一行（`LauncherListView._pinned`、`_pinnedLine`）和下面的列表是两块：它照旧是结果的第 0 行、能选中，有自己的选中底；选中在两块之间换时高亮当场到位、不滑过那条线（mac 同）。最多几行连它一起算。
- 往上走都走 `LauncherPanel.GoUp` → `GoToPath`：当场搜、当场画，选中来的那一支；要的文件夹还没读到时由 `LauncherModel._pathBranch` 记着，读到了再选。先核对：晚到的 `TextChanged` 看见框里的字和查询一样就返回，选中没被冲回第一行。
- Backspace 走 `PreviewKeyDown`（冒泡上来时搜索框已经删掉一个字了）。只在列着一个文件夹、路径以 `\` 结尾、光标在末尾、没选着字、拼音没上屏时退一级；`~\` 和盘的根照常删字。
- 点小块不能选中那一行、不能让搜索框失焦（`AllowFocusOnInteraction = false` + 拦下 `Tapped` / `DoubleTapped`）。

### R418 启动器里拖出去、双击、多选

- `LauncherDrag`：取 `StorageItem` 在线程池里，照剪贴板那边同一个写法画卡。只请求「复制」。
- `CanMark` 放宽到所有文件、文件夹行（收藏和常用里的也能勾，同 mac），`IsFileRow` 不再碰盘。
- 双击照 mac：两下都点在同一项上才打开，第二下落在别的行上只是选中它（第一轮写的是「打开第一下那一项」，改了）。
- 先核对：拖着的时候启动器不能收起（同剪贴板面板，靠放下之后才收）。

### R419 就地设快捷键

- `LauncherCommandKeys` 认三种新编号；`AppCatalog.Changed` 也接了 `ReregisterIfCommandsChanged`。应用目录第一次扫完之前先注册着。
- `CommandKeyRecorder` 是新的录制框（164 × 26），录着时 `HotKeys.Hold(true)`，`SettingsSyncHost.IsBusy` 多看一个 `CommandKeyRecorder.AnyRecording`。
- 先核对：Ctrl+K 菜单收起时会把键盘还给搜索框，录制排在它后一拍才开始（`OnHotKeyEditChanged` 里的 `TryEnqueue`）；录制框接过的按键还会冒泡到面板（`handledEventsToo`），`FromHotKeyPage` 拦掉——不拦的话 Esc 停录会接着清掉搜索词。
- 撞键查的是设置窗那一份（`HotKeyConflicts.ForGlobal` / `ForCommand`），第一轮自己写的 `LauncherHotKeyClash` 删了。
- 收起面板、点别处、面板让出键盘都要停录：`hotkeys.released` 要出现在日志里，全局热键照常响应。

### R420 脚本

- `ScriptLibrary` 每个文件夹一个读的任务；`IsLoaded` = 默认文件夹读过，`IsComplete` = 都读过。
- `ScriptWaits.AfterReading`：快捷键、鼠标键、主界面格子、右键菜单都走它。
- `ScriptHost.Begin / End`：同一条还在跑时不再起一份；`StopAll` 在 `ShellRuntime.Exit` 里。
- 看全文、输出那两页的 Enter 只认单独按下的那一次：连发、带着修饰键的都吞掉、不响（不然按住 Enter 满 1 秒就放行了下载来的脚本，跑得快的脚本跑完直接把输出粘贴出去）。
- 去不掉下载标记的脚本（只读的文件、只读的共享）：这次运行里看过一遍就记着，不再来回要求看；改过内容的重新看。
- 出错、全部输出跑完的提示多一个「看输出」（`LauncherModel.ShowOutput`），只留最近一次的。结果提示照 mac 换了：标题是输出的最后一行，脚本名在下面；没有输出说「已运行「X」」。

### R421 启动器的几处小修

- 书签：`BrowserReadState` 多了 `Unreadable`、`Busy`；设置页那一行的字我在 `SettingsWindow.StatusText` 里加了一行。
- `Calculator.Normalize(query, decimalComma)`、`LauncherStale`、`AppTargets` 的 `PID n`、`RunningApp` 几份时给 null。

### R422 启动器的动画

- 新助手在 `Motion.Launch.cs`：`Hover`、`EaseOut`、`KeyHint`、`SpringFade`、`ScrollBy`。逐处见 §7。
- 自检：`KITTY_MOTION_ONLY=launch- KittyTools.exe --motion-screen-test=<目录>`，期望值在 `MotionScreenProbe.Launch.cs` 文件头。

### R423 App 快捷键面板

- 悬停底单独一块、进出都是 easeOut 0.10；按住别的修饰键时的亮、暗都是 easeOut 0.12。
- 出现、收起走共用的 `WindowReveal.WhenDrawn(…, fades: true)` 和 `PanelStandIn.Hide`：整扇（连亚克力、阴影）淡入 0.12、淡出 0.10，同 mac。点了一条命令收起时不淡、当场没（前台要马上还回去）。
- 别的逐处核过，本来就一样。

### R424 右键跑自己的脚本

- 一个脚本一个静态动词，扩展名写进 `AppliesTo`，命令行里带脚本路径。收到之后**只认脚本文件夹里读到、开着的那几条**（`LauncherModel.RunFromExplorer`），别人拼的命令行带别的路径不跑。
- 第一次写菜单之前先等脚本读到（最多 5 秒）；读到、改了、开关了都重写。图标：表情画成 `.ico`，别的是命令提示符。
- 先核对：`AppliesTo` 的写法在 Win10、Win11 上都认；脚本路径里有空格、中文、`&` 时命令行没走样；路径里带 `%` 的脚本不列（静态动词会把它当变量展开）。
- 空白处的命令行脚本路径在前、`"%V"` 在最后：盘根的 `%V` 是 `D:\`，后面还跟着参数的话 `\"` 会把引号转义掉。单测 `CommandLinesSurviveSplitting` 照系统的拆法拆一遍。
- 批处理的参数里 `%` 写成 `%%cd:~,%`、命令行加 `/v:off`，名字里有 `%TEMP%` 这种也原样到脚本手里；网络路径里的批处理不跑、说明白（cmd 不认 `\\` 开头的当前目录，会换到 Windows 目录里跑）。
- 命令行太长（cmd 8191、别的 32767）先算好，说「选的太多，一次交不过去：分几次选」；一次选的分两批到时，后到的排着，跑完接着跑一次。
- 设置页在 settings 那边（§3.9）：没并进来之前，脚本能在菜单里用，只是没有地方管理。

### R425 右键的其余几项

- 跨盘「移动到」：拷完再把两边各数一遍（`ExplorerFiles.Walk`，不进链接；mac 也是数个数）；有链接没拷、数得少了、有读不到的都**不删原件**，提示写「N 项没拷全，原件还在原处」，撤销把拷过去的那份移到回收站。
- 选中时新建、识别二维码、快捷方式给原身、外接盘改名、解压后合回名字、重名说清楚。
- 先核对：`ExplorerIcons` 只补画缺的那几个，旧的 `.ico` 不重画；`Recompose` 不进链接（联接点、符号链接）。

### R426 接线和表

- `SettingsIndex` 登记了 `finderMenu.scripts`、`hotkeys.custom` 和子页 `finderMenu › scripts`；这两行的控件在 `SettingsWindow.NewLaunch.cs`，settings 摆上了（§3.9），我这条分支单看还没有这两行。
- 启动器里多了「长截图」「取色」（`action:scroll-screenshot`、`action:pick-color`，先后和搜索词同 mac）；钉图两项接上全局动作，能就地设快捷键；「钉住剪贴板内容」改名「钉住剪贴板里的图或文字」。
- 英文表：Windows 自己的话在 `L10nTable.Launch.cs`；`Kept`、`Panels`、`Notes` 里各删掉了不再用的旧句子。`l10n-mac.py --leaks` 没有输出。
- 我动过的别人的接线文件：`ShellRuntime.cs`（退出时停脚本、应用目录变了重注册）、`SettingsSyncHost.cs`、`SettingsSyncFields.cs`、`ArchiveService.cs`、`SettingsSyncMap.cs`、`SettingsWindow.cs`（书签那一行字）、`MotionScreenProbe.cs`（多跑一段），各加几行。

### 3.9 给别的块，对方接了没有（2026-12-31 看的各块工作树）

| 给谁 | 什么 | 接了没有 |
|---|---|---|
| settings | 摆上 `AddCustomHotKeys`、`AddExplorerScriptsRow`、`BuildExplorerScripts`；子页图标 | 接了（它的 `8cb562c4`）：`SettingsWindow.NewLaunch.cs` 整个改写成用设置窗自己的录制框，清掉、换走、扫完都会重列，复查第 14 条和 19 条的前半句也在里面。这个文件我第二轮没动，试并没有冲突 |
| settings | `CommandOwners()` 换成 `LauncherCommandKeys.Owners()`；录制框「改给这个」 | 接了（`8cb562c4`） |
| settings | `@kitty.finder` 写进「怎么写脚本」；新建脚本能选右键用 | 接了（`8cb562c4`） |
| settings | 快捷键页「长截图」「取色」、钉图两项的图标；速查表截图组补这几项；速查表启动器一节补「回到上一级」「显示 / 不显示隐藏的项目」 | 接了（`8cb562c4`） |
| pin | 钉图两项成了全局动作以后接上 | 成了，我这边接上了 |
| input | 底栏提示换上换下的曲线，种类、「已选 N 个」一起淡 | 接了（它后来改成一出一进同一下：旧的叠在原处淡掉，新的同时淡进来；`BarNotice.Arrive` / `Leave`）。模糊做不到 |
| input | 路径模式多出来的那条线算进拖下边的行数 | 接了：`HeightRange` / `RowsFor` 多一个参数、面板多一个 `DividerCount`。我后来把那条线改成固定行（多 13，不是 9），**签名照它的写**，`OverlayWindow.cs` 不用改；`LauncherListLayout.cs`、`LauncherPanel.xaml.cs` 并的时候会撞（试并过），冲突里都取我这边的；**`LauncherPanel.xaml.cs` 冲突下面还留着它那个 `DividerCount`（数 `Title is null` 的），要一起删掉**，不然重名 |
| 主会话 | 别的界面的悬停底用 `Motion.Hover`、数字键帽用 `Motion.KeyHint` | 没接（只有启动器和 App 快捷键面板在用） |

### 3.10 别的块写给这一块的，接了没有

| 谁写的 | 什么 | 结果 |
|---|---|---|
| v63 | 启动器里「长截图」「取色」 | 接了 |
| v65 | 「钉住剪贴板里的图或文字」、钉图两项的全局动作 | 接了；`L10nTable.Kept.cs` 那一条删了 |
| v67 | `CompressAsync` 多一个可不给的参数 | 核过，不用改 |
| v68 | `ClipPalette` 改签名时留意 | 核过，不用改 |
| v70 | 动作菜单里一条都没搜到时按 Enter 要响一声 | 改了 |
| v73 | `HotKeyConflicts` 的返回换成 `HotKeyConflict?` | 启动器改用它，自己那份删了 |
| v74 | 面板整扇淡入淡出 | 启动器在共用的 `OverlayWindow` 里，input 接好了；App 快捷键面板我接了 |
| v74 | 底栏「更新到 x」手形光标 | 改了（`HyperlinkButton`，读屏照旧说按钮） |
| v74 | 右键弹出菜单那一项的动作编号 `explorerPopup` | 没有这一项：网盘里弹菜单不做（§1「不跟」），主界面、托盘照它写的「没登记就不出」 |

### 3.11 查漏那一批（第三轮）

清单在会话共享的笔记夹 `v62-audit/`。每条先照着代码走通再改；行号是那份清单的。

**共用：`ErrorText.For(Exception)`（`KittyTools.Core/ErrorText.cs`）**，给用户看的那半句原因，不露类型名、系统原文、路径：

```csharp
Log.Error("export.failed", ex);                                                   // 类型和错误码照旧进日志
NoticeHost.Show(T("没能导出"), ErrorText.For(ex), NoticeTone.Error);              // 界面上只有人话
```

- 按错误码认（占用、没权限、磁盘满、只读、找不到、网络断了、路径太长、云盘没下载、剪贴板被占着），没有码的按类型，套着几层的往里找；认不出的说「没查出原因，可以过一会儿再试」。
- 返回的句子结尾没有句号、跟界面语言，可以直接当小字，也可以拼进「起不来：{0}」。
- **自己写给用户看的 Message 不要过它**（`TranslateError`、`SyncException` 这类），会把具体原因盖成笼统的那句。
- 启动器、右键这两块都换完了；**别的块还有的归主会话合并后统一换**（名单在 `gap-5.md` 第 6 条）。写 `namespace KittyTools;` 又没 `using KittyTools.Core;` 的文件里要写 `Core.ErrorText`。

| 清单 | 是什么 | 结果 |
|---|---|---|
| gap-6 第 1 条 | 解压时密码连着输错三次，最后说「已解压」 | 改了：一直问到对或者取消，取消说「没有解压」；问密码时不占着那条队。循环在 Core `TarArchives.UntilPasswordAsync`，有单测 |
| 第 9 条 | 清空回收站 | 改了：先数一下，空的说「回收站是空的」；在线程池里清，做完说清了几个，没成说原因 |
| 第 10 条 | 看全文按 UTF-8 读，GBK 的 `.bat` 是乱码、照样能点运行；还在界面线程上读 | 改了：和读脚本头用同一套认法（BOM、UTF-8、系统代码页，`ScriptLibrary.Decode`）；先出「正在读取…」，线程池里读完换上，1 秒从看得见起算；读不出来写原因；超过 256 KB、有认不出的字节的不给在这里运行（同 mac）；看的时候文件又改了，重新给看一遍 |
| 第 11 条 | 列表脚本超时、输出太多时写「退出码 0」 | 改了：和别的模式共用 `ScriptHost.Failure`（超时、停了、输出太多都说得清） |
| 第 12、22 条 | 下拉参数 | 改了：选项认拼音、按匹配分排，下面留着脚本那一行「从下面选一个「城市」」；没填够说「输入「tq 空格 城市」」；填了没有的选项说能选哪几个；这两种列表脚本都不跑 |
| （顺着找到的） | 只有一个参数时，选带空格的选项会连引号一起交给脚本，对不上选项 | 改了：同 mac，只有一个参数的不括引号，有单测 |
| 第 13 条 | 复制脚本写法说明 | 改了：说清 AI 给的脚本放哪，带「打开设置」 |
| 第 14 条 | 压缩到写不了的位置，只有一句话、没有出路 | 改了：动手前先试每个目标文件夹，写不了的说一声，能「放到下载」或者「选择位置…」整批重做 |
| 第 15 条 | 撤销移动时，原件没删掉的那几样撤不掉 | 改了：原件还在、一样不少的，把拷过去的移到回收站就算放回；原件只剩一部分的两边都不动。整个撤销是一个活、一条提示，能停 |
| 第 17 条 | 移动、复制做完那一句 | 改了：标题写到了哪个文件夹；有没成的写几项、头一样为什么 |
| 第 18 条 | 整块盘、系统文件夹、桌面这些能被移走 | 改了：不给移动、可以复制（和「移到回收站」同一道拦，`LauncherOpeners.CanMove`） |
| 第 19 条 | 分卷 RAR 说成「可能坏了，或者加了密码」 | 改了：看文件头认出来，直接说这里解不开 |
| 第 20 条 | 压缩、解压停了或有没成的，不说做好的那几样原件去哪了 | 改了：接一句移到了回收站 |
| 第 21 条、gap-5 第 6 条 | 界面上露出「IOException」、系统原文 | 写了 `ErrorText.For`（上面） |
| 第 23 条 | 脚本超时那一句 | 改了：带上 `@kitty.timeout` 怎么改 |
| 第 24 条 | 脚本的网址图标取不到不说原因 | 改了：下不下来、不是图片、太大，写在设置里那一行下面；本地图标不是图片的也说 |
| gap-5 第 4 条 | 「拷贝图中文字」和「识别二维码」各写一套 | 合成一个：排队、带进度、能停；没能读的、超过一次最多几张的都写在结果里 |
| gap-4 第 7 条 | 列表脚本还在重跑时 Ctrl+Enter、Ctrl+C、Ctrl+1–9 用上旧结果 | 改了：只响一声；Enter 照旧记下来等结果。判断在 Core `ScriptText.IsListPending`，有单测 |
| gap-4 第 8 条 | 钉图三项 | 第二轮就做了（改名、两项全局动作），又核了一遍 |
| gap-4 第 19 条 | 「拷贝路径（终端写法）」「拷贝名称（不带扩展名）」没有 | 加了：静态的右键菜单看不了 Alt，做成单独两项，默认不显示，在设置里打开 |
| gap-2 | 启动器搜「长截图」「取色」；别的程序的对话框里也出「新建文本文件」 | 前一条第二轮就做了。后一条藏不掉（静态动词认不出在哪右键），改成在对话框里只建、说一声，不再弹资源管理器盖住对话框 |
| 动画清单 19 处 | `LauncherPanelView.swift` | **没有真漏的动画**：18 处 §7.1 早有（表里写的是「同 `:412`」，按文件名加行号搜不到）；`:440` 是操作，行为本来就一样，只是漏写进表，补在 §7.2 |

**不改的**：没有。**不在这里改的**：设置里「浏览器书签、历史」没找到时那句（`SettingsWindow.cs`）和 `SettingsWindow.Scripts.cs` 里复制写法说明那一句，文件归 settings。

## 4. 手测（4780–4859，第三轮的接着编 4859a–4859n：号段用完了，后面是 trans 的）

前面写了「慢放」的：录屏后逐帧看，或者跑 R422 的自检。

**路径模式**
4780. 启动器打 `C:\Windows\` → 第一行是面包屑「C: › Windows」，最后一截粗体；下面一条通栏的细线，再是里面的东西，文件夹在前。滚到底，第一行一直在（4853）。
4781. 点「C:」→ 列 C 盘；搜索框变成 `C:\`，光标在末尾，接着能打字。
4782. 文件夹行尾的箭头：停上去出灰底、提示「进入（Tab）」；点了进去。文件的行尾空着，都不写种类和所在位置。
4783. 打 `%USERPROFILE%\` → `AppData` 这类隐藏的淡一点，照字母排在原位；面包屑行尾有只眼睛。点它 → 隐藏的收起、眼睛划掉；**慢放看**：只有眼睛弹一下，列表当场换好。
4784. Ctrl+Shift+. 同眼睛；收起、再呼出、重开 App 都记得。没有隐藏项的文件夹没有眼睛，按了响一声。
4785. 选中一个隐藏的文件再收起隐藏项 → 选中回到第一行；选中不隐藏的 → 选中不动。
4786. 打 `C:\Windows`（不带 `\`）→ 直接列 Windows 里面的；再打一个字 → 照常筛。
4787. 打开一个 200 项以上的文件夹 → 最后一行「还有 N 项」，Enter 在资源管理器中打开。
4788. 层级很深的路径、把面板拖窄 → 前面几截变成「…」，点它去省掉的最后一级；拖宽了又出来。
4789. `C:\System Volume Information\` → 面包屑 +「没有权限查看…」一行，Enter 在资源管理器里打开；打一个不存在的文件夹 → 一行「找不到…」。
4790. 断开的网络盘 `\\nas\share\` → 0.15 秒后「正在读取…」，1 秒后说没有回应；期间打字不卡，按 Enter 只响一声。
4791. 快速连点两下箭头 → 只进一层，不会把新列表里的那一行打开。

**拖出去、多选、删**
4792. 文件搜索、路径模式、收藏里的文件按住拖到桌面 → 多一份拷贝，原件还在；启动器收起，90 秒内再呼出搜索词还在。
4793. Ctrl 点勾三个，拖其中一个 → 三个一起，卡上写 3；拖没勾的那个 → 只它自己，勾不变。
4794. 拖起来再按 Esc、拖回启动器上松手 → 面板不收，行上不留灰底。
4795. 应用、网址、命令的行拖不动；按住时变暗一点，松手复原。
4796. 勾着几个时 Ctrl 点一个应用行 → 响一声，勾还在；这时搜索框里选着字，Ctrl+C 拷的也是勾着的。从应用那一行起按 Shift+↓ → 经过的文件都勾上；列表里一个文件都没有时按 Shift+↑ → 归搜索框（从光标选到开头），列表不动。
4797. Ctrl+K「移到回收站」→ **慢放看**：那一行在原处淡掉，下面的一起顶上来（约 0.3 秒停稳），选中停在原来的位置；提示上「撤销」能放回来。
4798. 右键一个没选中的行 → 菜单对着它，高亮不挪。
4799. 双击一行打开；第一下点在底部露出半截的行上、列表滚了一点，第二下落在别的行上 → 只选中它，不打开。

**就地设快捷键**
4800. 搜「记事本」，Ctrl+K →「设置快捷键…」→ 列表换成一小页，录制框已经在录；**慢放看**：两边交叉淡变，面板同时变矮。
4801. 按 Ctrl+Alt+J → 框里变成键帽，停在这一页；Esc 回列表。再 Ctrl+K，那一项右边写着 Ctrl + Alt + J。在别的程序里按它 → 记事本打开。
4802. 只按 J → 橙字说要带 Ctrl 或 Alt，接着录；按住 Ctrl 时框里实时出键帽。
4803. 录成已经给「识字」的键 →「和「识字」重复」，底栏多「改给这个 ↩」；按 Enter → 存上，「识字」那边清掉了。
4804. 录成启动器自己的键 → 只说重复，没有「改给这个」。
4805. Backspace 清掉；录着时点别处、切走 → 停录，原来的全局快捷键照常响应。
4806. 网页搜索「g」那一行、一条快捷链接、「暂停记录剪贴板」、一个状态各设一个 → 分别是打开启动器填好「g 」、直接打开、直接做、进状态屏。
4807. 文件、窗口、剪贴板那一行、书签的 Ctrl+K 里没有「设置快捷键…」。
4808. 卸掉一个设了快捷键的应用、重新打开 App → 过半分钟按它不响应，那个组合别的程序能用了。
4809.（settings 并进来后）设置 › 快捷键 › 通用「自己加的」列着上面几个，能改能清；清掉、被「改给这个」换走 → 那一行当场没；不在了的写橙字「…可以清掉」。

**脚本**
4810. 给一个脚本设快捷键，退出再打开 App，马上按 → 跑了。
4811. 「其他文件夹」加一个网络盘上的，断网后重新打开 App → 默认文件夹里的脚本照常能搜到、能跑；按那个网络盘脚本的快捷键 → 1 秒后「正在读取脚本…」，5 秒后说没有反应。
4812. 删掉设了快捷键的脚本文件再按 → 响一声，「「X」不在了」。
4813. 跑一个 `Start-Sleep 30` 的脚本，再跑一次 →「还在运行」，能点「停止」；跑着时退出 App → 任务管理器里 powershell 没了。
4814. 右键跑一个正在跑的脚本 → 提示后面排着几项，跑完接着跑。出错的脚本 → 提示上「看输出」→ 启动器打开，列着全部输出。
4815. 输出一行 20 万字的脚本（mode full）→ 不卡。
4816. 全部输出那一页按 ↑↓、PageDown → **慢放看**：0.15 秒滚过去；列表 ↔ 输出页交叉淡变。那一页开着时 Ctrl+1、Ctrl+D 没反应，打字回到结果。
4817. 列表脚本刚打完字就按 Enter → 等结果到了执行第一条。

**启动器其余**
4818. 空格开头搜文件，换一个词马上按 Enter → 打开的是新词的第一条；Ctrl+Enter 只响一声。
4819. 开两个记事本，`quit 记事本` → 两行，各写 PID；强制退出一个，另一个还在。应用行的 Ctrl+K 里没有「退出」。
4820. 系统地区改成德国，`1,5*2` = 3；中国、美国地区 `1,299.5*2` 照旧。
4821. 开着 Chrome 时书签搜得到；把 Bookmarks 文件去掉读取权限 → 设置里说「读不了它的数据…」，改回来再呼出一次就有了。
4822. 停在一行上收起、再打开 → 没有灰底。
4823. 打 `12*3` 再改成 `12*34` → 大字交叉淡变，不闪。
4824. 按住 Ctrl → 前九行的种类依次换成键帽，松开换回；**慢放看**：从 0.9 长到 1，来回一样快，每行晚 15 毫秒。按住 Ctrl 再按 ↓ 走到列表滚起来 → 键帽的数字跟着第一条看得见的行重编；Ctrl+2 打开东西、面板收起后松开 Ctrl，下次呼出没有残留的键帽。
4825. 关掉系统「动画效果」→ 上面几处只淡不挪；滚动、选中当场到位。
4826. 打一个地址不成样子的快捷链接 → 搜索线下面红字一行淡入，下面的让开；再打字当场没。
4827. 搜一个最小化的窗口，Enter → 还原并切过去。

**App 快捷键面板**
4828. 按住 Ctrl 出面板 → **慢放看**：整块（连底板、阴影）淡入 0.12 秒；按 Esc、点别处 → 整块淡出 0.10 秒；点一条命令 → 当场没。鼠标在行间移 → 灰底淡入淡出一样快；再按住 Shift → 不带 Shift 的淡下去，松开淡回来。
4829. 搜索时选中第一条，鼠标停在它上面 → 只有选中底，不叠两层。

**资源管理器右键**
4830. 脚本文件夹里放一个开头写 `# @kitty.finder` 的 `.ps1` → 一会儿右键「Kitty Tools ▸」里有它；启动器里搜不到它。
4831. 选中三个文件跑它 → 三个完整路径按顺序到脚本里，路径带空格、中文、方括号都对；工作目录是它们所在的文件夹。
4832. 写 `@kitty.finder png jpg` → 只在图片上出；写 `folders` → 只在文件夹上；写 `blank` → 只在空白处，在那个文件夹里跑、没有参数；**D 盘、U 盘的根目录空白处也能跑**。
4833. 图片和文本一起选、点只认图片的那条 →「不处理选中的东西」。
4834. 图标写表情 → 菜单里是那个表情；没写是灰方块。
4835. 写 `@kitty.confirm` → 先弹框问，取消不跑；从网上下载的 → 启动器打开先看全文。
4836. 设置里关掉「脚本命令」→ 右键里没有了；重新打开 App 第一次右键就有（没先消失再出来）。
4837. 选中一个文件 →「Kitty Tools ▸ 在旁边新建文本文件」建在旁边并进改名；选中一个文件夹 →「新建文本文件到这个文件夹」。
4838. 设置里打开「识别二维码」→ 图片上有它；一个网址的码 →「打开 域名」，不自动打开；没有码、读不了的各有说法。
4839. **OneDrive 文件夹里右键** → 我们的菜单在（在就不做「网盘弹菜单」）；没下载的占位图片不触发下载。
4840. 对一个快捷方式「拷贝路径」→ 拷的是目标，提示「已拷贝原身的路径」；目标没了 → 拷快捷方式自己的，说「找不到原身」。
4841. U 盘改名，切到资源管理器窗口再右键 →「移动到 ▸」里是新名字。
4842. Mac 上打的含「が」「한글」文件名的 zip 解压 → 名字是合好的，按正常打法搜得到。
4843. zip 里有 `Readme.md` 和 `README.md` → 解压后橙色说有 1 个重名，开着「解压后移到回收站」时原包还在。
4844.（settings 并进来后）设置 › 资源管理器右键 › 管理脚本：开关、编辑、显示、新建、打开文件夹、复制写法说明。

**动画自检**（`KITTY_MOTION_ONLY=launch-`）
4845. `launch-02-hotkey-open` / `03-close`：中间帧两边都看得见，外框一路变矮 / 变高，没有一帧全空。
4846. `launch-05-hidden`：差异只在眼睛那一小块。
4847. `launch-07-remove`：下面的行 dy 从 40 走到 0，没有跳回。
   `launch-06-pinned`：从第一行按 ↑ 绕到最后一行，面包屑一个像素不动，只有下面的在滚。
4848. `launch-08-error`：红字那一行从 0 长到 28，列表同时往下。
4849. 深色、高对比度下再跑一遍：面包屑、录制框的焦点环、分隔线都看得见。
4850. 英文界面：上面每一处都是英文，录快捷键那一页的字不折到第四行。
4851. 读屏：面包屑每一截念路径，眼睛念「不列隐藏的项目」；录制被拒时念出那句橙字。
4852. 内存：打开过路径模式、录过快捷键后空闲，和上一版比涨不超过 5 MB。

**第二轮加的**
4853. 打 `C:\Windows\System32\` 用触控板滚到底 → 第一行一直在搜索框下面，面包屑、眼睛点得到，行从那条线下面过去；点一下第一行的空白处 → 选中它、列表回到顶上。按住 Ctrl → 数字从下面第一条看得见的行编起，第一行没有数字。
4854. 选中一个文件夹按 Tab 进去 → Shift+Tab、Ctrl+↑、Alt+↑、在末尾的 `\` 后面按 Backspace 都回上一级，选中的是刚才那个文件夹，再按 Tab 又进去；一路能回到 `C:\`，再按响一声。按住 Backspace → 退到 `C:\` 后接着清空。光标挪到路径中间按 Backspace 只删一个字；拼音没上屏时只删拼音。Ctrl+Alt+↑ 照旧是挪收藏。
4855. 鼠标停在粗体前面那一截 → 提示「返回「X」（Ctrl+↑）」，再前面的写路径。列着文件夹时按住 Alt、Shift → 选中的行不冒出「在资源管理器中搜索」「用 … 搜索」，Ctrl+K 里也没有，按了响一声；普通搜索里照旧有。只打一个 `~` → 列用户文件夹，Shift+Tab 到 `C:\Users\`。
4856. **从网上下载的脚本**：选中后按住 Enter 不放 3 秒 → 停在看全文那一页，**没有跑**；松开再按一下才跑。一条马上跑完的「输出」脚本：按住 Enter 起它 → 输出页出来后**没有粘贴**到原来的程序里。
4857. 右键脚本：文件名里有 `%TEMP%`、`100%`、`&` 的都原样到 `.cmd` 手里；在 `\\服务器\共享\` 里跑 `.cmd` → 说「批处理不能在网络路径里跑」，没跑；`.ps1` 照跑。选 500 个文件跑 `.cmd` →「选的太多，一次交不过去」。
4858. **跨盘「移动到」**：文件夹里用 `mklink /J` 放一个联接点，移到另一块盘 →「1 项没拷全，原件还在原处」，原来的文件夹还在；点「撤销」→ 拷过去那份进回收站。没有链接的文件夹 → 照常移走，东西一样不少。
4859. 启动器搜「长截图」「取色」「滚动截图」「吸管」→ 都有，Enter 直接进；有钉图时「隐藏全部钉图」能 Ctrl+K 设快捷键。Ctrl+K 菜单里打一个搜不到的词按 Enter → 响一声。

**第三轮加的**
4859a. 带密码的 7z / zip 解压，故意输错五次 → 每次都说密码不对、再问；输对 → 解出来；取消 →「没有解压」，盘上没有多出文件夹。
4859b. 分卷 RAR 的 `.part1.rar` 解压 → 直接说这里解不开，不问密码。
4859c. 在只读的 U 盘、`C:\Windows` 里选文件压缩 →「没有压缩」，点「放到下载」→ 压到下载文件夹；点「选择位置…」→ 选哪放哪。
4859d. 压缩、解压几样，做到一半点「停止」→ 说停了，做好的那几样原件在回收站。
4859e. 移动三个文件到 E 盘 → 标题写「已移到「E 盘的名字」」；点「撤销」→ 一条提示，三个都回原处。其中一个先用别的程序占着 → 说几项没成、为什么。右键 `D:\` 选移动 → 说整块盘不能移动。
4859f. 选 12 张截图「拷贝图中文字」→ 过 1 秒出「正在识别图里的文字…」带「3/12」，点「停止」→ 剪贴板没变。夹一张坏图 → 说有 1 张没能读，别的照拷。
4859g. 记事本 › 打开，在对话框空白处右键「新建文本文件」→ 文件建好、说一声，**没有弹出资源管理器窗口**；在资源管理器里右键的照旧选中、进改名。
4859h. 设置 › 资源管理器右键 打开「拷贝路径（终端写法）」「拷贝名称（不带扩展名）」→ 右键里有；选两个带空格的文件，粘进 PowerShell 和命令提示符都是两个参数；`报告 v2.0 最终版` 这种名字一个字不少。
4859i. 启动器里清空回收站：里面有几千个文件时界面不卡，做完写清了几个；再来一次 →「回收站是空的」。
4859j. 列表脚本里加 `Start-Sleep 2`：第二次打字后马上按 Ctrl+C、Ctrl+Enter、Ctrl+1 → 各响一声，什么都没做；按 Enter → 等结果到了执行第一条。
4859k. 下载来的脚本在断开的网络盘上 → 先出「正在读取…」，界面不卡，读不到写原因、「运行」点不动。看着全文时用编辑器改掉它再按 Enter → 重新给看新的。300 KB 的脚本 → 说只显示了开头、不能运行。
4859l. 下拉参数的脚本：打拼音首字母能筛到选项；只有一个参数、选「New York」→ 直接能跑，搜索框里没有引号；打一个没有的 → 小字列出能选哪几个。
4859m. 脚本的 `icon` 写一个 404 的网址、一个网页的网址 → 设置 › 启动器 › 脚本命令 那一行下面分别说下载不下来、不是图片。
4859n. 英文界面把上面出错的几种各看一眼：没有中文、没有「IOException」这类字。

## 5. 更新日志建议

| type | 中文 | 英文 |
|---|---|---|
| feat | 启动器里浏览文件夹更顺手：第一行是能点的路径，点哪一级就去哪一级，文件夹右边的箭头点了就进；隐藏的文件淡一点，点眼睛或按 Ctrl+Shift+. 收起。第一行一直固定在顶上；Ctrl+↑、Shift+Tab 或在路径末尾按 Backspace 回到上一级，并选中刚才的文件夹 | Browsing folders in the Launcher is easier: the first row is a clickable path, and the arrow on a folder takes you inside. Hidden items are dimmed; click the eye or press Ctrl+Shift+. to hide them. The path stays at the top while you scroll, and Ctrl+↑, Shift+Tab, or Backspace at the end of the path goes back up a level with the folder you came from selected |
| feat | 启动器里能搜到「长截图」「取色」 | Find Scrolling Screenshot and Pick Color in the Launcher |
| feat | 启动器搜到的文件能直接拖到别的程序里，勾几个一起拖 | Drag files from the Launcher straight into other apps, several at once if you check them |
| feat | 在启动器里选中应用、命令、网页搜索，按 Ctrl+K 就能给它设快捷键；和别的键撞了能直接改过来 | Select an app, command, or web search in the Launcher and press Ctrl+K to give it a shortcut; if it’s taken, you can reassign it right there |
| feat | 资源管理器右键能跑自己的脚本：选中的文件交给脚本，可以只在某几种文件、文件夹或空白处出现 | Run your own scripts from File Explorer’s context menu on the selected files; choose which file types, folders, or empty space they appear on |
| feat | 右键：选中文件时也能在旁边新建文本文件；图片能只识别二维码（默认不显示，在设置里打开） | Context menu: create a text file next to what you selected, and scan images for QR codes (off by default) |
| feat | 右键「拷贝路径」对快捷方式给的是它指向的文件 | Copy Path on a shortcut now gives the path of the file it points to |
| fix | 重新打开后，给脚本设的快捷键第一下就管用；一个脚本文件夹在断开的网络盘上，不再影响别的 | Script shortcuts work on the first press after a restart, and a script folder on a disconnected drive no longer affects the others |
| fix | 文件还没搜出来就按 Enter，不再打开上一次搜的 | Pressing Enter before file results arrive no longer opens a result from your previous search |
| fix | 同一个程序开着几份时，退出、强制退出只管你选的那一份 | Quit and Force Quit now act only on the copy you chose when an app is running more than once |
| fix | 右键把文件夹移到另一块盘时先核对再删原件：里面有链接、没拷全的，原件留着并说明 | Moving a folder to another drive from the context menu now checks the copy first: if it contains links or anything wasn’t copied, the original is kept and you’re told |
| fix | 小数点用逗号的地区，启动器里能算 1,5*2 | The Launcher now handles 1,5*2 in regions that use a decimal comma |
| fix | 浏览器书签读不到时说清楚原因，好了以后下次打开启动器就有 | When browser bookmarks can’t be read, Settings says why, and they come back the next time you open the Launcher |
| fix | 解压 Mac 上打的压缩包，日文、韩文文件名不再散开；包里有重名的会说一声 | Japanese and Korean file names from archives made on a Mac are no longer split apart, and you’re told when files in an archive share a name |
| fix | 解压带密码的压缩包，密码输错几次后不再误报「已解压」：一直问到对或者取消；分卷的 RAR 直接说明解不开 | Extracting a password-protected archive no longer reports success after several wrong passwords. It keeps asking until the password is right or you cancel, and multi-volume RARs are reported as unsupported right away |
| fix | 右键压缩时那个位置写不了，可以放到下载或者另选；移动、复制没成的会说为什么 | If you can’t compress in a folder because it’s read-only, you can save to Downloads or pick another place, and moves or copies that fail now say why |
| fix | 启动器里脚本还在重跑时，按 Ctrl+C、Ctrl+Enter、Ctrl+1–9 不再用上一次的结果 | While a Launcher script is running again, Ctrl+C, Ctrl+Enter, and Ctrl+1–9 no longer act on its previous results |
| feat | 右键能拷贝终端写法的路径、不带扩展名的名称（默认不显示，在设置里打开）；拷贝图中文字能看到进度、能停 | Copy paths ready for a terminal and names without extensions from the context menu (off by default), and see progress or stop while copying text from images |
| ui | 启动器清空回收站后说清了几个；脚本的下拉参数认拼音，填错了会列出能选的 | Emptying the Recycle Bin from the Launcher tells you how many items were removed, and script options show the valid choices if you type something else |
| ui | 启动器、App 快捷键面板的动画逐处对齐：换页交叉淡变、删掉一行时下面的顶上来、悬停和键帽进出一样快 | Launcher and App Shortcuts animations polished: pages cross-fade, rows slide up when one is removed, and hover and key hints fade evenly |

## 6. MAC-DIFF 要加 / 要删

**删 / 改**
- 「启动器路径模式」那条：删掉「列表第一行是「打开这个文件夹」」「最多列 500 项」；留「认 C:\、~\、%变量%\、\\服务器\共享\ 开头」「网络路径 1 秒没读完就不列」，加「回上一级另外认 Alt+↑」「盘符写 C:，不画磁盘符号；文件夹总在前；系统保护的文件平时不列」。
- 「启动器与翻译（PLAN-v41）」的「没有对应的」：整条删掉（读不出来有一行能打开、「看输出」有了）。
- 「列表脚本什么时候跑」整条删掉。
- 「资源管理器右键」那条不变，下面「加」里的两条并进去。

**加**
- 就地设的快捷键和 mac 不互通：应用的编号不一样；没有快捷指令那一种。
- 右键脚本：静态动词，名字、什么时候出写在注册表里，改了脚本要等重读（几秒）；路径里有 `%` 的脚本不列；选几样时最多 100 样。
- 批处理脚本不在网络路径里跑（cmd 不认 `\\` 开头的当前目录）；一次交给脚本的文件受命令行长度限制，超了说明白、不跑。
- 「拷贝路径（终端写法）」「拷贝名称（不带扩展名）」：mac 是右键时按住 ⌥ 换出来，这里是单独两项、默认不显示（静态的右键菜单看不了修饰键）；终端写法用双引号，PowerShell 里名字带 `$` 的还会被展开。
- 别的程序的「打开」「另存为」对话框里右键也有「新建文本文件」（静态菜单认不出在哪右键）：只建、说一声，不去选中它。
- 解压出来的名字合成一个字的写法（mac 保持包里的写法）；重名只数 zip、只说一声，不另存一份「 2」。
- 面板退场「当场收」那条：启动器、App 快捷键面板现在整扇淡出了（input、launch 两块接的），从长期例外里删掉。
- 启动器拖出去：起拖的距离、放下的样子由系统定（mac 拖开 6 pt）；几个时的个数是自己画在卡上的。
- 启动器的行没有读屏的自定动作（UI Automation 没有对应的），同样的动作在 Ctrl+K 和右键菜单里。

## 7. 动画和交互对照表

「mac 文件」省掉 `macos/KittyTools/`，行号是 `41cd47d1`（写了 `0eed7e1c` 的除外）；Windows 省掉 `KittyTools/`。

### 7.1 动画（points 里的 M）

| mac | 是什么 | Windows 原来 | 结果 | 改在哪 |
|---|---|---|---|---|
| `Launcher/LauncherPanelView.swift:79` `:127` `:128` | 「打不开」那一行：淡入 + 下面让位，settle；清掉瞬时 | 只淡入 0.24，下面当场跳 | 改了 | `Launcher/LauncherPanel.xaml.cs` `ApplyError` |
| 同 `:125` | 列表 ↔ 看全文 / 输出 / 录快捷键：两边同时交叉淡变，settle；输出变长不动 | 走的那一块当场没，来的淡入 | 改了 | `Present` |
| 同 `:412` `:413`、`Launcher/LauncherModel.swift:89` | 选中高亮滑过去：键盘 snap、点选 glide、连发和换结果瞬时；高度同一条曲线 | 同 | 一样 | — |
| 同 `:446` `:447` | ⌘K 菜单从右下角 0.92 → 1 + 淡入 snap，减弱时淡入 0.12；收 0.10 淡出 | 同（`Clipboard/ClipPalette.cs:185`） | 一样 | — |
| 同 `:466` `:590` `:609` `:618` | 底栏的提示、「已选 N 个」、种类互换：模糊替换 + settle，减弱时淡变 | 提示淡入 0.12 / 淡出 0.10，别的当场换 | 做不到（模糊）；一出一进叠着淡，input 接的 | §3.9 input |
| 同 `:704` | 「正在运行… 已 N 秒」一秒一换、看不见时停 | 计时器一秒一次，收起时停 | 一样 | — |
| 同 `:776` | 脚本页 ↑↓ / PageUp / PageDown：easeOut 0.15，减弱时瞬时 | 系统自己的滚动动画（曲线、时长都不同） | 改了 | `Motion.ScrollBy` |
| 同 `:878` | 勾选圆换图 symbolEffect(.replace) | 0.6 → 1 弹出（`Motion.SwapGlyph`） | 一样（近似） | — |
| 同 `:902` `:905` | 计算结果换字：交叉淡变，snap | 淡入 easeOut、淡出 easeIn，各 0.16；减弱时不淡 | 改了 | `Motion.SpringFade`、`FadeResultFrom` |
| 同 `:947` | 行的悬停底：easeOut 0.10，进出一样 | 淡出是 easeIn；减弱时瞬时 | 改了 | `Motion.Hover` |
| 同 `:1011` | 眼睛换图 symbolEffect(.replace) | 没有 | 新加 | `SwapEyeFrom` |
| 同 `:1040` `:1042` | 按住 ⌘：种类 1→0、键帽 0→1 + 0.9→1，easeOut 0.12，每行错开 15 ms（减弱时不错开、照样缩放） | 弹簧、停稳 0.16 s，淡出 easeIn，减弱时不缩放 | 改了 | `Motion.KeyHint` |
| 同 `:1110` | 面包屑、箭头、眼睛的悬停底 easeOut 0.10 | 没有 | 新加 | `LauncherPathButton` |
| `Launcher/LauncherModel+QuickLook.swift:79`、`LauncherModel+MultiSelect.swift:170` | 移到废纸篓：那几行淡掉、下面的顶上来，settle；选中停在原来的位置 | 整个列表重画，选中跳回第一行 | 改了 | `LauncherListView.BeginRemoving / EndRemoving` |
| `AppShortcuts/AppShortcutsView.swift:793` | 行的悬停底 easeOut 0.10 | 当场换底色 | 改了 | `AppShortcuts/AppShortcutsWindow.cs` `RowView` |
| 同 `:804` | 按住别的修饰键：1 ↔ 0.35，easeOut 0.12 | 淡出是 easeIn | 改了 | `SetHeldModifiers` |
| 同 `:851` `:856` | 收起的系统子菜单那一行的悬停、亮暗 | — | 不适用（§1） | — |

不在 points 里、另外核的：

| mac | 是什么 | Windows | 结果 |
|---|---|---|---|
| `Shell/OverlayPanel` 入场 | 只淡入 0.12 easeOut，或挤压弹开 | `Motion.Appear` / `SqueezeIn` | 一样（外壳归 input） |
| 同，退场 | 淡出 0.10 easeIn，执行了什么时当场没 | 当场收 | 改了：盖一扇照着它拍的替身，整扇淡出（`Shell/PanelStandIn.cs`，input 写的；启动器走 `OverlayWindow`，App 快捷键面板在 `AppShortcutsHost`） |
| 面板改高 | 变高 (0.18, 0)、变矮 (0.14, 0)；打字引起的、⌘K 开着时瞬时 | `MotionCurves.PanelHeight` 同 | 一样 |
| 换结果、行出现 | 瞬时，不逐行出现 | 同 | 一样 |
| `Shell/RowPress.swift` | 按着一行变暗 0.75，瞬时 | 没有 | 新加（`DimWhilePressed`） |
| 空状态那一行字 | 没有动画 | 同 | 一样 |
| App 快捷键面板出现 | 整块淡入；搜索、↑↓ 瞬时 | 只有内容淡入，亚克力底板和阴影当场出；搜索瞬时 | 改了：`WindowReveal.WhenDrawn(…, fades: true)` 整扇淡入 |
| 固定的面包屑那一行（`0eed7e1c`） | 选中在它和下面的列表之间换时，高亮当场到位；列表照旧 snap 滚 | 没有 | 新加（`LauncherListView.Highlight`） |

### 7.2 操作（points 里的 I）

| mac | 是什么 | Windows 原来 | 结果 | 改在哪 |
|---|---|---|---|---|
| `Launcher/LauncherModel+Keyboard.swift:49` | Esc 一层层退：撤移除常用 → 撤上膛 → 清勾 → 清搜索 → 收起 | 同 | 一样 | — |
| 同 `:86` | 看全文：Esc 返回、↩ 运行（1 秒内不算） | Ctrl+1–9、Ctrl+D 还对着藏着的行；Enter 不看连发和修饰键 | 改了：第一轮只改了前一半，连发的 Enter 第二轮才拦掉（§8 第 1 条） | `HandlePageKey` |
| 同 `:100` | 录快捷键页：Esc / ↩ 回列表（连发不算），↑↓ Tab 不做事，打字回结果 | 没有 | 新加 | `HandleHotKeyPageKey` |
| 同 `:118` | 输出页：Esc 停 / 返回，⌘R 连发不算，打字回结果 | Ctrl+R 按住会连着起；打字不回结果；Enter 连发会粘贴出去 | 改了：同上，Enter 第二轮才拦掉；Ctrl+C、Ctrl+R 只认单独的 Ctrl | `HandlePageKey`、`OnSearchTextChanged` |
| 同 `:145` | ⌘K 菜单里 Esc 只关菜单 | 同 | 一样 | — |
| `Launcher/LauncherModel+Execute.swift:564` | 连点第三下、按住 ↩ 的连发不算确认 | 连发不算；第三下点击不算双击 | 一样 | — |
| `Launcher/LauncherPanelView.swift:311` | 单击选中，双击执行（两下同一项） | 第二下落在哪都执行第一下那个行号 | 改了：第二下落在别的行上只选中它 | `LauncherListView.Hook` |
| `Launcher/LauncherModel+Keyboard.swift:39`、`+MultiSelect.swift:23` | ⇧↑↓：列表里有能勾的就扩选，一个都没勾上响一声；没有能勾的交给输入框 | 从不能勾的行起按会清掉勾；没有文件时也吞掉 | 改了 | `OnKeyDown` |
| 同 `:196` `:237` | ⌘C / ⇧⌘C：勾着时对着勾的，不看搜索框里选没选字 | 要搜索框没选字 | 改了 | `OnKeyDown` |
| `Launcher/LauncherPanelView.swift:140` `:152` | 按住 ⌘ 的数字：收起就没了；列表滚了跟着重编 | 下次呼出还画着；滚了出现重号 | 改了 | `OnHidden`、`LauncherListView.Realize` |
| `LauncherModel+Keyboard.swift`（`0eed7e1c`） | 路径模式：⇧Tab、⌘↑、末尾的 / 后面 ⌫ 回上一级，到了根响一声 | 只有 Shift+Tab | 改了，另加 Alt+↑ | `GoUp`、`OnPreviewKeyDown` |
| `LauncherModel+Search.swift` `goToPath`（`0eed7e1c`） | 往上走后选中来的那一支，没读到等读到再选 | 停在第一行 | 改了 | `LauncherModel.GoToPath` |
| `LauncherModel+Execute.swift` `searchText`（`0eed7e1c`） | 路径模式没有 ⌥↩、⌃↩ | 有 | 改了 | `SearchText` |
| `Launcher/LauncherModel+ActionMenu.swift:248` | ⌘K 菜单里一条都没搜到时 ↩ 响一声 | 不响 | 改了 | `HandlePaletteKey` |
| `Launcher/LauncherModel+Search.swift:96` | 正在用列表脚本时，后台读完别的不重搜 | 会重搜：先按下的 Enter 丢了、脚本多跑一遍 | 改了 | `LauncherModel.UsesListScript` |
| `Shell/BarNotice.swift:72` | 「更新到 x」手形光标 | 箭头 | 改了 | `UpdateLink` |
| `Launcher/LauncherPanelView.swift:322` | 右键：和 ⌘K 同一份、对着被点的行、不改选中 | 会改选中 | 改了 | `OnItemRightTapped` |
| 同 `:440` | ⌘K 菜单：鼠标动过才跟着选（停着不动不抢），点一下就执行 | 同（`ClipPalette.PointAt`） | 一样 | — |
| 同 `:323` `:385` | 读屏的自定动作 | 没有 | 做不到：UI Automation 没有自定动作 | §6 |
| 同 `:1112` | 小块的悬停提示 | 没有 | 新加 | `LauncherPathButton` |
| `Launcher/ScriptCommand.swift:675`、`SystemControl.swift:116` `:118` | 字符分类、锁屏的按键 | — | 略 | — |
| `AppShortcuts/AppShortcuts.swift:35` `:221` `:225` | 按住期间按键、点击、滚轮、挪开 30 就作废 | 同（PLAN-v32） | 一样 | — |
| 同 `:447` | 露着时按别的键就收 | 同 | 一样 | — |
| `AppShortcuts/AppShortcutsView.swift:180` | Esc 先清搜索再收 | 同 | 一样 | — |
| 同 `:806` `:809` | 点一行执行 | 同 | 一样 | — |
| 同 `:858` `:862` | 点开收起的子菜单 | — | 不适用 | — |
| `FinderMenu/FinderKeys.swift:191` `:266` `:269` `:287` | 访达里 ⌘X 剪切文件 | 资源管理器自己有 | 不适用 | — |
| 拖出去（`Launcher/LauncherModel+MultiSelect.swift`） | 拖开 6 pt 起拖、一张卡、只给拷贝、放成了才收 | 没有 | 新加；起拖距离、放下的样子做不到（系统定） | `LauncherDrag` |
| ⌘Y 快速查看从选中行长出来（`LauncherPanelView.swift:417`） | 系统的快速查看面板 | 没有 | 做不到：Windows 没有系统级的快速查看 | — |

**做不到 4 处**：底栏提示的模糊；读屏的自定动作；拖出去的起步距离和放下的样子；⌘Y 快速查看。

### 7.3 新功能细节核对

| 规格 | 代码 | 对没对上 |
|---|---|---|
| 每一截 13 号次要色、左右 5、高 24、圆角 control，悬停变主色；最后一截 14 semibold；整条左 −5 | `LauncherPathViews.cs` | 字号照刻度 +1 |
| 箭头 9（截之间）/ 11（行尾），小块宽 28、右 −6 | 同、`LauncherRowView` | ✓ |
| 按住修饰键时面包屑后面接替代动作 | `LauncherRowView.PathLine` | ✓ |
| 面包屑固定在列表上面（`0eed7e1c`）：上下各缩 6、下面一条 1 高的通栏线，一共多 13；最多几行连它一起算；它不编号 | `LauncherListLayout.PinnedChrome`、`LauncherListView` | ✓，期望值照 mac |
| 筛选：开头对上的在前（带隐藏的），中间对上的至少两个字、不带隐藏的 | `PathBrowse.Pick` | ✓，期望值照 mac |
| 点小块先收 ⌘K 菜单 | `GoToPath`、`TogglePathHidden` | ✓ |
| 要的文件夹没读到时 ↩ 响一声 | `_pathPending` | ✓ |
| 拖的卡：24 图标 + 13 号字、间距 10、最宽 320、底色 0.92 | `LauncherDrag.SetCardAsync` | ✓ |
| 录制页高 104，字 12 最多三行，录制框 164 × 26，间距 12 | `LauncherHotKeyPage` | ✓ |
| ⌘K 里排在「从常用中移除」后面、「放到主界面」前面，右边写现在的键 | `ActionsFor` | ✓ |
| 编号 `app:` `web:` `action:`，发布后不改 | `LauncherHotKeyItem` | ✓ |
| 等脚本：1 秒出提示、最多 5 秒、同一条不重复 | `ScriptWaits` | ✓；没有转圈（§2 第 8 条） |
| 右键脚本：参数清空、paste → copy、list → full；一个文件夹在它里面跑；空白处没有参数 | `ScriptCommand.Parse`、`ScriptScope`、`RunFromExplorer` | ✓ |
| 确认框「运行「X」？」，没写哪一句的说「选中的 N 项会交给它。」 | `ExplorerDialogs.AskRunAsync` | ✓ |
| 识别二维码默认关、排在图片那几项里；正好一个网址带「打开 域名」（xn-- 写法、30 字） | `ExplorerMenuRules`、`ScanCodesAsync` | ✓ |
| 拷贝路径五种说法 | `CopiedPathTitle` | ✓ |
| 菜单里的先后 | `ExplorerMenuRules.Rows` | ✓，只有 Windows 有的那几项 |

## 8. 复查（另一份独立复查，2026-12-31，20 条）

报告在会话共享的笔记夹 `v62-review-launch.md`。**改了 19 条，1 条不改；其中第 14 条和第 19 条的前半句是 settings 那边改的。**

| 条 | 是什么 | 结果 |
|---|---|---|
| 必修 1 | 看全文、输出页按住 Enter 会自动放行下载来的脚本 / 粘贴输出 | 改了：只认单独按下的那一次，连发和带修饰键的吞掉、不响；「改给这个」的 Enter 同样 |
| 必修 2 | 盘根空白处跑脚本，反斜杠把引号转义了 | 改了：脚本路径在前、`"%V"` 在最后，单测照系统的拆法拆 |
| 必修 3 | 跨盘移动丢链接、不核对就删原件 | 改了：拷完两边各数一遍，有链接没拷、数得少了、读不到的都不删原件；撤销挪回来时同样数 |
| 4 | 网络路径里跑 `.cmd` 实际在 `C:\Windows` 里跑 | 改了：不跑、说明白。没用 `pushd`：跑完 `popd` 会盖掉脚本的退出码，中途停掉还会留下那个盘符 |
| 5 | 参数里的 `%变量%` 被展开 | 改了 |
| 6 | 选太多起不来、原因说不清 | 改了：先算长度 |
| 7 | 右键一次选的分两批到，后一批丢了 | 改了：排着，跑完接着跑一次；等脚本读完时同样合到一起 |
| 8 | 下次呼出还画着数字键帽 | 改了 |
| 9 | 列表滚了键帽不重编 | 改了 |
| 10 | 勾着时 Ctrl+C 受搜索框选区影响 | 改了 |
| 11 | Shift+↑↓ 的条件 | 改了 |
| 12 | 后台重搜丢掉先按下的 Enter | 改了 |
| 13 | 单独的 `~`、`~\` 往上走 | 改了 |
| 14 | 「自己加的」清掉后那一行还在 | settings 接手改写了这个文件，清掉、换走都会重列（`8cb562c4`） |
| 15 | 去不掉下载标记的脚本来回要求看 | 改了：这次运行里看过就记着，内容改过的重新看 |
| 16 | 后台跑的全部输出，点「停止」没有回话 | 改了：说「停了」 |
| 17 | 重名只数 zip | **不改**：别的格式要先让系统的 tar 把清单列一遍，大包要多等好几秒，只为一种少见的包；原包在回收站里找得回来 |
| 18 | 双击落在别的行上 | 改了：照 mac 只选中 |
| 19 | 两处小文案 | 改了：「…可以清掉」在 settings 那边，`ScriptScope.Describe` 的顿号在这边 |
| 20 | 量大小、补标记时跟进目录链接 | 改了：都走 `ExplorerFiles.Walk`，不进链接 |

顺着同类又找到、一起改的：Ctrl+C / Ctrl+R 在输出页只认单独的 Ctrl；撤销移动也先核对；跑脚本那几处的 Enter 都看过一遍，列表里连发的 Enter 照旧不算确认（同 mac）。
