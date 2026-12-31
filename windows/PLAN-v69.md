# Kitty Tools Windows 版：第六十九版方案（PLAN-v62「launch」块：启动器、App 快捷键面板、资源管理器右键）

2026-12-31。PLAN-v62 §2 的 launch 一块：mac 0.12.1 新 39（右键跑自己的脚本）、40（选中时也能新建）、49（路径面包屑、隐藏项、200 项）、74（书签读不到分清原因）、98（快捷方式给原身）；
旧 19（文件直接拖出去）、32（就地设快捷键）、36（识别二维码）、95 139（解压、移动那几条）、105 110 123 124 125、142（收起再打开不留底色）；另把这三个界面的动画和操作逐处对了一遍 mac 源码。

**状态：在 Mac 上写的，一行没编译、没跑单测、没上机（这台 Mac 没有 .NET）。** 分支 `claude/win-v62-launch-cc5fac`（从 `claude/win-v62` 的 `ba5a83d3` 切），交接 R417–R426，手测 4780–4852。
规格 `reference/mac-0.12.1/launch.md`（先写的规格后写的代码），样子以 `41cd47d1` 为准。`REVIEW.md`、`HANDTEST.md`、`MAC-DIFF.md`、`STATUS.md`、`AGENTS.md`、`changelog.json`、`Directory.Build.props` 没碰，要改的写在 §3–§6。

- 对照的 mac：路径 `06eba2ab`；拖出去 `11555c43`；就地设快捷键 `4a16eba2`；书签 `36e492d1`；脚本 `9507f7b9` `cabaef73`；右键脚本、选中时新建 `ac4e9f05`；识别二维码 `69df0553`；替身 `d6194883` `e2560c6a`；收尾 `265e4fae`。
- 设置同步表：**Shared +7，C 组 +0**（168 → 175）：`launcherPathHidden`（默认 true）、`finderMenuScanCode`（默认 false）、`finderMenuNewBeside`、`finderMenuScripts`（默认 true）和这三项的 `finderMenuTop…`。`Settings.Version` 没动、没有迁移。
  就地设的快捷键存在原来的 `LauncherCommandHotKeys`（C 组，Windows 之间同步），编号多三种前缀：`app:` `web:` `action:`。旧版本读到不认识的编号不注册、原样留着。
- `NativeMethods.txt` 没加东西、没用热键号、没加任何包。
- 新文件：Core `ScriptScope.cs` `LauncherHotKeys.cs`；`Launcher/` 的 `LauncherModel.HotKeys.cs` `CommandKeyRecorder.cs` `LauncherHotKeyPage.cs` `LauncherPathViews.cs` `LauncherDrag.cs` `ScriptWaits.cs`；
  `Shell/Motion.Launch.cs`、`App/MotionScreenProbe.Launch.cs`、`Settings/SettingsWindow.NewLaunch.cs`；单测 `PlanV69LauncherTests.cs`。

## 1. 逐条对照

| mac | 提交 | Windows 原来 | 怎么做 | R |
|---|---|---|---|---|
| 路径模式第一行是能点的面包屑；文件夹行尾箭头点进去；放不下从前面省成「…」 | `06eba2ab` | 第一行是文件夹名 +「上一级 · 这个文件夹」，行尾写种类 | **照做**；盘符那一截写「C:」（§2 第 1 条） | R417 |
| 隐藏的项照原位排、淡一点，行尾眼睛 / ⇧⌘. 收起并记住；`.DS_Store` 这类平时不列 | `06eba2ab` | 都列着，看不出是隐藏的 | **照做**，Ctrl+Shift+.；「平时不列的」是系统保护的（隐藏 + 系统属性） | R417 |
| 顺序同访达、最多 200 项；面包屑下面一条线；没打完的那段正好是个文件夹就当进到它里面 | `06eba2ab` | 50 项；最后一段要打 `\` 才进去 | **照做** | R417 |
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

- 改了：`PathBrowse`（面包屑、隐藏、200 项、`FolderNamed`）、`LauncherListLayout`（没有标题的分组 9 高；滚动离顶不到 12 时回到 0）、`LauncherModel.BrowsePath`（读过的文件夹存成一张表，不再只记一个）、`LauncherRowView`、`LauncherPathViews`。
- 先核对：`LauncherCrumbs` 是自己写的 `Panel`，量的时候从前面一截一截省；省掉的摆到 −10000，靠列表裁掉。面板拖窄、拖宽时省的截数跟着变。
- 点小块不能选中那一行、不能让搜索框失焦（`AllowFocusOnInteraction = false` + 拦下 `Tapped` / `DoubleTapped`）。

### R418 启动器里拖出去、双击、多选

- `LauncherDrag`：取 `StorageItem` 在线程池里，照剪贴板那边同一个写法画卡。只请求「复制」。
- `CanMark` 放宽到所有文件、文件夹行（收藏和常用里的也能勾，同 mac），`IsFileRow` 不再碰盘。
- 双击改成认「两下都点在同一项上」（`LauncherListView._lastTapped` 存的是编号）：先单击再滚动、第二下落在别的行上，打开的还是第一下那一项。
- 先核对：拖着的时候启动器不能收起（同剪贴板面板，靠放下之后才收）。

### R419 就地设快捷键

- `LauncherCommandKeys` 认三种新编号；`AppCatalog.Changed` 也接了 `ReregisterIfCommandsChanged`。应用目录第一次扫完之前先注册着。
- `CommandKeyRecorder` 是新的录制框（164 × 26），录着时 `HotKeys.Hold(true)`，`SettingsSyncHost.IsBusy` 多看一个 `CommandKeyRecorder.AnyRecording`。
- 先核对：Ctrl+K 菜单收起时会把键盘还给搜索框，录制排在它后一拍才开始（`OnHotKeyEditChanged` 里的 `TryEnqueue`）；录制框接过的按键还会冒泡到面板（`handledEventsToo`），`FromHotKeyPage` 拦掉——不拦的话 Esc 停录会接着清掉搜索词。
- 收起面板、点别处、面板让出键盘都要停录：`hotkeys.released` 要出现在日志里，全局热键照常响应。

### R420 脚本

- `ScriptLibrary` 每个文件夹一个读的任务；`IsLoaded` = 默认文件夹读过，`IsComplete` = 都读过。
- `ScriptWaits.AfterReading`：快捷键、鼠标键、主界面格子、右键菜单都走它。
- `ScriptHost.Begin / End`：同一条还在跑时不再起一份；`StopAll` 在 `ShellRuntime.Exit` 里。
- 出错、全部输出跑完的提示多一个「看输出」（`LauncherModel.ShowOutput`），只留最近一次的。结果提示照 mac 换了：标题是输出的最后一行，脚本名在下面；没有输出说「已运行「X」」。

### R421 启动器的几处小修

- 书签：`BrowserReadState` 多了 `Unreadable`、`Busy`；设置页那一行的字我在 `SettingsWindow.StatusText` 里加了一行。
- `Calculator.Normalize(query, decimalComma)`、`LauncherStale`、`AppTargets` 的 `PID n`、`RunningApp` 几份时给 null。

### R422 启动器的动画

- 新助手在 `Motion.Launch.cs`：`Hover`、`EaseOut`、`KeyHint`、`SpringFade`、`ScrollBy`。逐处见 §7。
- 自检：`KITTY_MOTION_ONLY=launch- KittyTools.exe --motion-screen-test=<目录>`，期望值在 `MotionScreenProbe.Launch.cs` 文件头。

### R423 App 快捷键面板

- 悬停底单独一块、进出都是 easeOut 0.10；按住别的修饰键时的亮、暗都是 easeOut 0.12。别的逐处核过，本来就一样。

### R424 右键跑自己的脚本

- 一个脚本一个静态动词，扩展名写进 `AppliesTo`，命令行最后带脚本路径。收到之后**只认脚本文件夹里读到、开着的那几条**（`LauncherModel.RunFromExplorer`），别人拼的命令行带别的路径不跑。
- 第一次写菜单之前先等脚本读到（最多 5 秒）；读到、改了、开关了都重写。图标：表情画成 `.ico`，别的是命令提示符。
- 先核对：`AppliesTo` 的写法在 Win10、Win11 上都认；脚本路径里有空格、中文、`&` 时命令行没走样；路径里带 `%` 的脚本不列（静态动词会把它当变量展开）。
- 设置页没接上（见 §3.9 settings）：接上之前，脚本能在菜单里用，只是没有地方管理。

### R425 右键的其余几项

- 选中时新建、识别二维码、快捷方式给原身、外接盘改名、解压后合回名字、重名说清楚。
- 先核对：`ExplorerIcons` 只补画缺的那几个，旧的 `.ico` 不重画；`Recompose` 不进链接（联接点、符号链接）。

### R426 接线和表

- `SettingsIndex` 登记了 `finderMenu.scripts`、`hotkeys.custom` 和子页 `finderMenu › scripts`；这两行的控件在 `SettingsWindow.NewLaunch.cs`，**要 settings 摆上去才看得到**。
- 英文表：Windows 自己的话在 `L10nTable.Launch.cs`；`Kept`、`Panels`、`Notes` 里各删掉了不再用的旧句子。`l10n-mac.py --leaks` 没有输出。
- 我动过的别人的接线文件：`ShellRuntime.cs`（退出时停脚本、应用目录变了重注册）、`SettingsSyncHost.cs`、`SettingsSyncFields.cs`、`ArchiveService.cs`、`SettingsSyncMap.cs`、`SettingsWindow.cs`（书签那一行字）、`MotionScreenProbe.cs`（多跑一段），各加几行。

### 3.9 给别的块

- **settings**
  1. 摆行：`AddCustomHotKeys()` 放在 快捷键 › 通用 ›「主界面」那一节后面；`AddExplorerScriptsRow()` 放在 资源管理器右键 ›「自己的脚本」那一行后面；`BuildExplorerMenu` 里加 `if (_subpage == "scripts") { BuildExplorerScripts(); return; }`。
  2. `SubpageLook` 给 `("finderMenu", "scripts")` 一个图标（mac 是 `terminal.fill`，用 `Glyphs.CommandPrompt`）；`SettingsIndex` 的 `hotkeys.custom` 只在启动器开着时列。
  3. `CommandOwners()` 换成 `LauncherCommandKeys.Owners()`：不然在设置里录的全局快捷键查不出和「应用、网页搜索」撞了。那句话 mac 是「和启动器里的「X」重复」，录制框也要有「改给这个」（可以直接用 `CommandKeyRecorder`）。
  4. 右键菜单预览：`ExplorerMenuRules.Preview(target, placement, scripts: …)` 多了一个参数，脚本那一项写脚本的真名（`ExplorerMenuHost.MenuScripts()`）。「自己的脚本」那一行（`ExplorerItem.Scripts`）在脚本命令关着时不列。
  5. 「怎么写脚本」的字段表加一行 `@kitty.finder`；「新建脚本」加「用在哪：启动器 / 资源管理器右键」（`ScriptTemplates.Template(…, finder: true)`，选右键时没有关键词、没有粘贴和列表）。
- **pin**：钉图两项（藏起 / 关闭全部）成了全局动作以后，在 `LauncherActions.Items()` 那两行补上 `HotKey:`，启动器里就能就地设快捷键；现在先不给设。
- **input**
  1. 底栏就地提示：mac 是模糊 + 淡变（`blurReplace`）配 `settle`，种类、「已选 N 个」让位时也是；Windows 是提示淡入 0.12 / 淡出 0.10、别的当场收。模糊做不到，淡变的曲线可以换成 `settle`、让位的也一起淡（`Ui/PanelFooter.cs` `ShowNotice` / `HideNotice`）。
  2. 启动器面板里有「没有标题的分组」了，拖下边换算行数时那条 9 高的线没算进去（差不到四分之一行）。
- **主会话**：`Motion.Fade` 淡出用 easeIn，mac 的 `Curve.hover`、`Curve.fadeIn` 来回都是 easeOut。悬停底用 `Motion.Fade` 的别的界面可以换成 `Motion.Hover`；`Motion.KeyCap` 是 `SpringSpec(0.12, 0)`，停稳要 0.16 s，mac 是 easeOut 0.12，剪贴板的数字键帽可以换成 `Motion.KeyHint`。
- **clip**：剪贴板的行按下变暗（`ClipListView.DimWhilePressed`）启动器也用了，改签名时留意。

## 4. 手测（4780–4852）

前面写了「慢放」的：录屏后逐帧看，或者跑 R422 的自检。

**路径模式**
4780. 启动器打 `C:\Windows\` → 第一行是面包屑「C: › Windows」，最后一截粗体；下面一条细线，再是里面的东西，文件夹在前。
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
4796. 勾着几个时 Ctrl 点一个应用行 → 响一声，勾还在。
4797. Ctrl+K「移到回收站」→ **慢放看**：那一行在原处淡掉，下面的一起顶上来（约 0.3 秒停稳），选中停在原来的位置；提示上「撤销」能放回来。
4798. 右键一个没选中的行 → 菜单对着它，高亮不挪。
4799. 双击一行打开；第一下点在底部露出半截的行上、列表滚了一点，第二下照样打开第一下那个。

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
4809.（settings 接上后）设置 › 快捷键 › 通用「自己加的」列着上面几个，能改能清；不在了的写橙字。

**脚本**
4810. 给一个脚本设快捷键，退出再打开 App，马上按 → 跑了。
4811. 「其他文件夹」加一个网络盘上的，断网后重新打开 App → 默认文件夹里的脚本照常能搜到、能跑；按那个网络盘脚本的快捷键 → 1 秒后「正在读取脚本…」，5 秒后说没有反应。
4812. 删掉设了快捷键的脚本文件再按 → 响一声，「「X」不在了」。
4813. 跑一个 `Start-Sleep 30` 的脚本，再跑一次 →「还在运行」，能点「停止」；跑着时退出 App → 任务管理器里 powershell 没了。
4814. 出错的脚本 → 提示上「看输出」→ 启动器打开，列着全部输出。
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
4824. 按住 Ctrl → 前九行的种类依次换成键帽，松开换回；**慢放看**：从 0.9 长到 1，来回一样快，每行晚 15 毫秒。
4825. 关掉系统「动画效果」→ 上面几处只淡不挪；滚动、选中当场到位。
4826. 打一个地址不成样子的快捷链接 → 搜索线下面红字一行淡入，下面的让开；再打字当场没。
4827. 搜一个最小化的窗口，Enter → 还原并切过去。

**App 快捷键面板**
4828. 按住 Ctrl 出面板，鼠标在行间移 → 灰底淡入淡出一样快；再按住 Shift → 不带 Shift 的淡下去，松开淡回来。
4829. 搜索时选中第一条，鼠标停在它上面 → 只有选中底，不叠两层。

**资源管理器右键**
4830. 脚本文件夹里放一个开头写 `# @kitty.finder` 的 `.ps1` → 一会儿右键「Kitty Tools ▸」里有它；启动器里搜不到它。
4831. 选中三个文件跑它 → 三个完整路径按顺序到脚本里，路径带空格、中文、方括号都对；工作目录是它们所在的文件夹。
4832. 写 `@kitty.finder png jpg` → 只在图片上出；写 `folders` → 只在文件夹上；写 `blank` → 只在空白处，在那个文件夹里跑、没有参数。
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
4844.（settings 接上后）设置 › 资源管理器右键 › 管理脚本：开关、编辑、显示、新建、打开文件夹、复制写法说明。

**动画自检**（`KITTY_MOTION_ONLY=launch-`）
4845. `launch-02-hotkey-open` / `03-close`：中间帧两边都看得见，外框一路变矮 / 变高，没有一帧全空。
4846. `launch-05-hidden`：差异只在眼睛那一小块。
4847. `launch-07-remove`：下面的行 dy 从 40 走到 0，没有跳回。
4848. `launch-08-error`：红字那一行从 0 长到 28，列表同时往下。
4849. 深色、高对比度下再跑一遍：面包屑、录制框的焦点环、分隔线都看得见。
4850. 英文界面：上面每一处都是英文，录快捷键那一页的字不折到第四行。
4851. 读屏：面包屑每一截念路径，眼睛念「不列隐藏的项目」；录制被拒时念出那句橙字。
4852. 内存：打开过路径模式、录过快捷键后空闲，和上一版比涨不超过 5 MB。

## 5. 更新日志建议

| type | 中文 | 英文 |
|---|---|---|
| feat | 启动器里浏览文件夹更顺手：第一行是能点的路径，点哪一级就去哪一级，文件夹右边的箭头点了就进；隐藏的文件淡一点，点眼睛或按 Ctrl+Shift+. 收起 | Browsing folders in the Launcher is easier: the first row is a clickable path, and the arrow on a folder takes you inside. Hidden items are dimmed; click the eye or press Ctrl+Shift+. to hide them |
| feat | 启动器搜到的文件能直接拖到别的程序里，勾几个一起拖 | Drag files from the Launcher straight into other apps, several at once if you check them |
| feat | 在启动器里选中应用、命令、网页搜索，按 Ctrl+K 就能给它设快捷键；和别的键撞了能直接改过来 | Select an app, command, or web search in the Launcher and press Ctrl+K to give it a shortcut; if it’s taken, you can reassign it right there |
| feat | 资源管理器右键能跑自己的脚本：选中的文件交给脚本，可以只在某几种文件、文件夹或空白处出现 | Run your own scripts from File Explorer’s context menu on the selected files; choose which file types, folders, or empty space they appear on |
| feat | 右键：选中文件时也能在旁边新建文本文件；图片能只识别二维码（默认不显示，在设置里打开） | Context menu: create a text file next to what you selected, and scan images for QR codes (off by default) |
| feat | 右键「拷贝路径」对快捷方式给的是它指向的文件 | Copy Path on a shortcut now gives the path of the file it points to |
| fix | 重新打开后，给脚本设的快捷键第一下就管用；一个脚本文件夹在断开的网络盘上，不再影响别的 | Script shortcuts work on the first press after a restart, and a script folder on a disconnected drive no longer affects the others |
| fix | 文件还没搜出来就按 Enter，不再打开上一次搜的 | Pressing Enter before file results arrive no longer opens a result from your previous search |
| fix | 同一个程序开着几份时，退出、强制退出只管你选的那一份 | Quit and Force Quit now act only on the copy you chose when an app is running more than once |
| fix | 小数点用逗号的地区，启动器里能算 1,5*2 | The Launcher now handles 1,5*2 in regions that use a decimal comma |
| fix | 浏览器书签读不到时说清楚原因，好了以后下次打开启动器就有 | When browser bookmarks can’t be read, Settings says why, and they come back the next time you open the Launcher |
| fix | 解压 Mac 上打的压缩包，日文、韩文文件名不再散开；包里有重名的会说一声 | Japanese and Korean file names from archives made on a Mac are no longer split apart, and you’re told when files in an archive share a name |
| ui | 启动器、App 快捷键面板的动画逐处对齐：换页交叉淡变、删掉一行时下面的顶上来、悬停和键帽进出一样快 | Launcher and App Shortcuts animations polished: pages cross-fade, rows slide up when one is removed, and hover and key hints fade evenly |

## 6. MAC-DIFF 要加 / 要删

**删 / 改**
- 「启动器路径模式」那条：删掉「列表第一行是「打开这个文件夹」」「最多列 500 项」；留「认 C:\、~\、%变量%\、\\服务器\共享\ 开头」「网络路径 1 秒没读完就不列」，加「盘符写 C:，不画磁盘符号；文件夹总在前；系统保护的文件平时不列」。
- 「启动器与翻译（PLAN-v41）」的「没有对应的」：整条删掉（读不出来有一行能打开、「看输出」有了）。
- 「列表脚本什么时候跑」整条删掉。
- 「资源管理器右键」那条不变，下面「加」里的两条并进去。

**加**
- 就地设的快捷键和 mac 不互通：应用的编号不一样；没有快捷指令那一种。
- 右键脚本：静态动词，名字、什么时候出写在注册表里，改了脚本要等重读（几秒）；路径里有 `%` 的脚本不列；选几样时最多 100 样。
- 解压出来的名字合成一个字的写法（mac 保持包里的写法）；重名只数 zip、只说一声，不另存一份「 2」。
- 启动器拖出去：起拖的距离、放下的样子由系统定（mac 拖开 6 pt）；几个时的个数是自己画在卡上的。
- 启动器的行没有读屏的自定动作（UI Automation 没有对应的），同样的动作在 Ctrl+K 和右键菜单里。

## 7. 动画和交互对照表

「mac 文件」省掉 `macos/KittyTools/`，行号是 `41cd47d1`；Windows 省掉 `KittyTools/`。

### 7.1 动画（points 里的 M）

| mac | 是什么 | Windows 原来 | 结果 | 改在哪 |
|---|---|---|---|---|
| `Launcher/LauncherPanelView.swift:79` `:127` `:128` | 「打不开」那一行：淡入 + 下面让位，settle；清掉瞬时 | 只淡入 0.24，下面当场跳 | 改了 | `Launcher/LauncherPanel.xaml.cs` `ApplyError` |
| 同 `:125` | 列表 ↔ 看全文 / 输出 / 录快捷键：两边同时交叉淡变，settle；输出变长不动 | 走的那一块当场没，来的淡入 | 改了 | `Present` |
| 同 `:412` `:413`、`Launcher/LauncherModel.swift:89` | 选中高亮滑过去：键盘 snap、点选 glide、连发和换结果瞬时；高度同一条曲线 | 同 | 一样 | — |
| 同 `:446` `:447` | ⌘K 菜单从右下角 0.92 → 1 + 淡入 snap，减弱时淡入 0.12；收 0.10 淡出 | 同（`Clipboard/ClipPalette.cs:185`） | 一样 | — |
| 同 `:466` `:590` `:609` `:618` | 底栏的提示、「已选 N 个」、种类互换：模糊替换 + settle，减弱时淡变 | 提示淡入 0.12 / 淡出 0.10，别的当场换 | 做不到（模糊）；曲线归 input | §3.9 input |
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
| 同，退场 | 淡出 0.10 easeIn | 当场收 | 做不到：要放弃系统亚克力（MAC-DIFF 已有，启动器和 App 快捷键面板都是） |
| 面板改高 | 变高 (0.18, 0)、变矮 (0.14, 0)；打字引起的、⌘K 开着时瞬时 | `MotionCurves.PanelHeight` 同 | 一样 |
| 换结果、行出现 | 瞬时，不逐行出现 | 同 | 一样 |
| `Shell/RowPress.swift` | 按着一行变暗 0.75，瞬时 | 没有 | 新加（`DimWhilePressed`） |
| 空状态那一行字 | 没有动画 | 同 | 一样 |
| App 快捷键面板出现 | 整块淡入；搜索、↑↓ 瞬时 | `Motion.Appear`，搜索瞬时 | 一样 |

### 7.2 操作（points 里的 I）

| mac | 是什么 | Windows 原来 | 结果 | 改在哪 |
|---|---|---|---|---|
| `Launcher/LauncherModel+Keyboard.swift:49` | Esc 一层层退：撤移除常用 → 撤上膛 → 清勾 → 清搜索 → 收起 | 同 | 一样 | — |
| 同 `:86` | 看全文：Esc 返回、↩ 运行（1 秒内不算） | 同；但 Ctrl+1–9、Ctrl+D 还对着藏着的行 | 改了 | `HandlePageKey` |
| 同 `:100` | 录快捷键页：Esc / ↩ 回列表（连发不算），↑↓ Tab 不做事，打字回结果 | 没有 | 新加 | `HandleHotKeyPageKey` |
| 同 `:118` | 输出页：Esc 停 / 返回，⌘R 连发不算，打字回结果 | Ctrl+R 按住会连着起；打字不回结果 | 改了 | `HandlePageKey`、`OnSearchTextChanged` |
| 同 `:145` | ⌘K 菜单里 Esc 只关菜单 | 同 | 一样 | — |
| `Launcher/LauncherModel+Execute.swift:564` | 连点第三下、按住 ↩ 的连发不算确认 | 连发不算；第三下点击不算双击 | 一样 | — |
| `Launcher/LauncherPanelView.swift:311` | 单击选中，双击执行（两下同一项） | 第二下落在哪都执行第一下那个行号 | 改了 | `LauncherListView.Hook` |
| 同 `:322` | 右键：和 ⌘K 同一份、对着被点的行、不改选中 | 会改选中 | 改了 | `OnItemRightTapped` |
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

**做不到 5 处**：面板退场淡出；底栏提示的模糊；读屏的自定动作；拖出去的起步距离和放下的样子；⌘Y 快速查看。

### 7.3 新功能细节核对

| 规格 | 代码 | 对没对上 |
|---|---|---|
| 每一截 13 号次要色、左右 5、高 24、圆角 control，悬停变主色；最后一截 14 semibold；整条左 −5 | `LauncherPathViews.cs` | 字号照刻度 +1 |
| 箭头 9（截之间）/ 11（行尾），小块宽 28、右 −6 | 同、`LauncherRowView` | ✓ |
| 按住修饰键时面包屑后面接替代动作 | `LauncherRowView.PathLine` | ✓ |
| 分隔线 9 高、左右 10；高亮、滚动、面板高都算它 | `LauncherListLayout`、`Divider` | ✓ |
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
