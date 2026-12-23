# Kitty Tools Windows 版：第五十四版方案（PLAN-v47「calm」块：主界面、第一次打开、插件介绍页、托盘、从小放大、右键菜单）

2026-12-22。PLAN-v47 §2 的 calm 一块：mac 0.12.0 更新日志第 29、80、93、94、95 条，核对 84、91，加两笔旧账（「从小放大」逐处定、右键菜单的图标和键位去掉）。
另外照 mac 补了更新日志里没写、PLAN-v47 也没单列的两样：托盘图标默认换成单色剪影（mac `d5c75b53`），新装时剪贴板里现有的那一条先记进历史（94 的另一半）。

**状态：在 Mac 上写的，一行没编译、没跑单测、没上机。** 分支 `claude/win-v47-calm`（从 `claude/win-v47` 的 `d20f762e` 切），交接 R297–R304，手测 3830–3889。
2026-12-23 照独立复查（共享笔记 `v47-review-calm.md`，59 条 + 单子外 3 条）又改了一轮，是 `5e7c56b2` 后面那几个提交；逐条怎么处理的在 §8。
规格 `reference/mac-0.12/e-calm-ui.md`（E1–E17，先写的规格后写的代码）。
`REVIEW.md`、`HANDTEST.md`、`MAC-DIFF.md`、`STATUS.md`、`AGENTS.md`、`changelog.json`、`Directory.Build.props` 没碰。

- 对照的 mac：`91eb61b7`（主界面、常用、引导、介绍页）、`bcbe4523`（左键弹菜单）、`d5c75b53`（图标样式）、`423c4191` `61d1b588`（菜单栏图标高亮、菜单顶，只在 macOS）、`d46bb93a`（颜色）、`def3eec1`（文件面板的层级）；从小放大、右键菜单和一切样子以 `f50c5fbe` 为准。
  路径相对 `windows/`，App 工程省掉 `KittyTools/`。
- 设置同步表：**Shared +2**（`homeOnLeftClick`、`statusItemStyle`，`SettingsSyncTests` 137 → 139），**C 组 +1**（`HomeFavorites`，26 → 27）。这台电脑自己的一个：`OnboardingScreen`（不导出、不同步）。
- 迁移：`Settings.Version` 5 → 6 一步（`App/Settings.cs:1037`，只跑一次）。别的块 2026-12-22 都还停在 5，不撞；以后撞了按并的先后重新排号。`Schema.Steps` 不动。
- `SettingsIndex` +2 行（`general.iconStyle`、`general.homeClick`），通用页的子页「主界面」改名「托盘」（键还是 `home`）。没用热键号。`NativeMethods.txt` 没加东西（复查那一轮用到的 `GetWindowLongW`、`IsIconic` 各写了一行 `LibraryImport`）。
- 新文件：`Shell/TrayGlyph.cs`（剪影的路径）、`Shell/Ui/SpokenGroup.cs`（整块合成一个念的 Grid）、`Settings/BigKey.cs`（大键帽）、`Settings/PluginPicture.cs`（介绍页的图）、`App/Settings.Calm.cs`、`App/UiSnapshotProbe.Calm.cs`、
  `KittyTools.Core/OnboardingRules.cs`、`KittyTools.Core/L10n/L10nTable.Calm.cs`、`KittyTools.Tests/OnboardingRulesTests.cs`、`tools/tray-icon.swift`。
  **删掉的**：`Resources/AppIconRecording.ico`、`AppIconPaused.ico` 和 csproj 里那两行（角标改成运行时画）。

## 1. 逐条对照

| mac（更新日志第几条） | 提交 | Windows 原来 | 怎么做 | R | 规模 |
|---|---|---|---|---|---|
| 主界面分主次：最上面一排最多 5 个大图标，其余按颜色那几组收成一行行小字，组前一颗小方块（93） | `91eb61b7` | 92 × 76 的格子一行五个，每组有节标题，插件单占一节 | **照做**：Core `HomeLayout` 重写（分组、折行、上下键落在哪、高度），`HomePanel` 照新的画 | R297 | 大 |
| 「常用」只存一份，主界面和右键菜单读同一个（93） | `91eb61b7` | 托盘菜单第一组写死四个 | **照做**：`Settings.HomeFavorites`；升级上来、排过主界面的按排法换一次 | R297 | 中 |
| 设置 › 通用 › 菜单栏：图标样式、左键点图标、按组排的列表、图钉（93、29） | `91eb61b7` `bcbe4523` `d5c75b53` | 子页叫「主界面」，没有前两行，没有图钉 | **照做**，子页改名「托盘」 | R297 | 中 |
| 左键点图标：打开主界面 / 弹出菜单；主界面一个都没有时也弹菜单（29、80） | `bcbe4523` | 一律开主界面，全藏光了开一块空面板 | **照做** | R298 | 小 |
| 菜单栏图标：单色剪影（默认）/ 彩色，角标跟着 | `d5c75b53` | 一律彩色；录制中、暂停记录各一张带角标的 `.ico` | **照做**：剪影的路径从 mac 的几何算（`tools/tray-icon.swift`），图标和角标都在运行时画 | R298 | 中 |
| 右键菜单第二组换成常用，已经在第一组里的不重复（93） | `91eb61b7` | 写死四个 | **照做**；顺带状态屏的每个状态前面画它自己的表情（mac 一直是这样） | R298 | 小 |
| 第一次打开：先请按一次快捷键，再列「还有这几个」（94） | `91eb61b7` | 三屏：挑功能和插件 → 它住在托盘里 → 按一下试试 | **照做**两屏，没走完的下次接着开 | R299 | 中 |
| 剪贴板里现有的那一条先记进历史（94 的另一半） | `91eb61b7` | 启动时跳过现有的内容，第一次按 Alt+C 是空的 | **照做**：`ClipboardService.RecordCurrent` | R299 | 小 |
| 插件介绍页：说明三句以内，剩下的收进「更多」（95） | `91eb61b7` | 「能做什么」「怎么用」「要用到的」「后台」四组全列 | **照做** | R300 | 中 |
| 介绍页顶上一张图（95） | `91eb61b7` | 只有状态屏有一张小预览 | **照做**：Windows 有的 11 个插件各一张 | R300 | 大 |
| 功能的颜色一组一种（91，核对） | `d46bb93a` | 底子已做；快捷键、设置页、启动器几处还各写各的 | 收尾：都去问 `Theme.Family` | R301 | 小 |
| 面板不被「另存为」盖住（84，核对） | `def3eec1` | 面板本来就置顶，别的程序的对话框盖不住；反过来，本程序自己的两处文件框会被固定着的面板盖住 | 归它所有的那个隐藏窗口建成置顶的，文件框跟着置顶；便签导出、插入图片的框原来归普通窗口，也改归它（§2 第 19 条） | R301 | 小 |
| 旧账：「从小放大」逐处定 | `f50c5fbe` | 只有剪贴板的几份菜单放大 | **照做**，共用 `Motion.Grow` 一处；做不到的在 §2 第 17 条 | R302 | 中 |
| 旧账：右键菜单的图标和键位（REVIEW Q4） | `f50c5fbe` | 每项带图标、右边写键 | **照 mac 逐处**：大多去掉；钉图、便签「格式」里四项写着键，屏幕边缘那份带图标。便签正文按点的地方分三种 | R303 | 中 |

复查时顺手修的（不在 mac 那几个提交里）：

- **读屏**（R304）：主界面的组名（画面上不写，「常用」「文字与搜索」…）、引导第一屏的大键帽、第二屏每一行、介绍页「已授权」那个勾都有名字；引导的一行合成一个念，用 `SpokenGroup.Combine`（里面的不再单独念）。
  只要一个名字的不用换成它：Grid、Border、FontIcon 设了 `AutomationProperties.Name` 就念得到，WinUI 会补一个读屏对象。
  趴着的猫外面标了不念，里面几张图各自还念「图像」，改成每一层都标。
- **便签正文在方框上点右键**改的是点的那一行（原来改光标所在的那一行）；**启动器勾着几行时右键点其中一行**给整批那一份；**全部便签勾着几条时右键**有整批的那一份，最近删除里多「清空最近删除…」（R303，都是 mac 一直有的）。
- **托盘图标多两样**：在状态屏里右下角一只手，有新版本时右上角一个强调色小圆点（mac 一直有）（R298）。
- 状态屏的介绍页补回「离开电脑时盖住所有屏幕…」那一条；两句英文说的是 macOS / Mac 的改正，一句 trackpad 改成 touchpad（别处都这么写）。

不跟（只在 macOS 成立）：菜单栏图标高亮时变白、菜单顶不插进菜单栏；「在菜单栏显示图标」（Windows 的托盘图标归系统的 个性化 › 任务栏 管，程序藏不了自己的）；主界面的安全输入橙字、从图标长出来的位置；
刘海岛那一张和它的快捷动作、主界面开着时它让位；介绍页的图里启动台、程序坞预览、键位映射、触控板手势、转文字、菜单栏收纳、刘海岛七张。

## 2. 替用户定的（mac 没有答案，或者 Windows 只能换个做法）

1. **「常用」只在 Windows 之间同步**：里面存的是动作名，两边的名字不一样（同 `HomeOrder`）。没有这一条 = 默认五个（剪贴板、启动器、截图、划词翻译、快速记一条），存的是空 = 一个都没有。
   「左键点图标」「图标样式」和 mac 互认（mac 用同样两个值）。
2. **升级时换一次「常用」**：照 mac，不分组、整片排过主界面的人，最前面看得见的五个就是他的常用；别人都是默认五个。mac 另存一个「做过了」的标记，Windows 用 `Settings.Version`，天生只跑一次。
3. **托盘菜单、主界面动手之前先把前台还给原来的窗口**：Windows 点托盘会把前台换成任务栏，主界面自己也拿着前台（mac 两样都不换），不还的话「粘贴下一条」的 Ctrl+V 发给了任务栏、划词翻译取不到字、剪贴板只能复制。
   原来的窗口 = 切到任务栏之前最后在用的那扇，跟着系统的前台切换记（`HotKeyBlocker.FrontBefore`）；关了、最小化了、在别的桌面上时才退回叠在最上面的那扇程序窗口。不直接取最上面的：别的程序有置顶小窗时会认错。
   Kitty 自己的设置、全部便签、截图历史也算「原来的窗口」（面板、钉图、提示不算）；还给它们时剪贴板照旧只复制，便签正文有光标时粘进便签。
   还完等多久只写在一处（`ShellRuntime.Settled`）：要拍屏幕的 300 毫秒，要读、要粘那扇窗口的 180 毫秒，别的当场做。
4. **窗口布局、窗口切换器的动作先写进「主界面不列」**：十九个加两个，名字照 mac，等 windows 块合进来就对上（对过，一个不差）。
5. **左键弹菜单时，再点一下是收起**：Windows 的菜单在点图标的那一刻自己先收，紧跟着又来一次左键，不挡就会马上再弹。300 毫秒内的那一下不算。
6. **剪影跟任务栏的深浅，不跟程序的深浅**（系统里这是两个开关）。黑的那一种用 #1A1A1A（系统自己的托盘图标也不是纯黑）；高对比度用系统的窗口字色。角标周围挖一圈缝，不然小图标上角标和剪影糊成一团。
   右下角一次只露一个：录制中 > 状态屏 > 粘贴队列 > 暂停记录（mac 录制中是另一个图标，所以没有这一档）。
7. **剪贴板现有的那一条**走平时那条路：等剪贴板稳下来、过一遍「不记录」的规矩（密码、排除的程序）再存。来源写空——那一刻的前台多半是安装程序。不触发复制即译。只有新装第一次开引导时做，接着开的那次、`--smoke` 都不做。
8. **引导做到哪一屏是这台电脑自己的**：不导出、不同步。关掉设置窗算走完（同 mac），直接退出 Kitty Tools 的下次接着开。
   mac 登录项「要批准」那一档、「没拖进应用程序文件夹」那句，Windows 没有。
9. **设置里的子页改名「托盘」**（mac 叫「菜单栏」）。mac 那一页的「在菜单栏显示图标」没有，见 §1「不跟」。
10. **右键菜单照 mac 的真实样子，不是一刀切**：派活时写的是「mac 的右键菜单没有图标和键位」，逐处看过有例外——钉图、便签「格式」里粗体 / 斜体 / 删除线 / 代码写着键；便签屏幕边缘的药丸、空白处、「+」那一份带家族色图标；纸色和字色的圆点是图，都留。
    另外几处：
    - mac 用系统菜单画的那几份，删除不染红；Windows 照全 App 的规矩给危险色。
    - 便签正文的「粘贴为纯文本」mac 右键里没有，留着（Windows 上从网页粘贴常要用），不写键；键写进速查表。
    - 只读的便签（最近删除里的）右键只有「拷贝」。
    - 图片那份小菜单的标题「宽度」用一行点不了的灰字（系统的菜单没有分节标题）。
    - 选着几张图时「拷贝」拷的是存的那一段（再粘贴回便签还是那几张），只有一张时是图片。
11. **主界面底栏补了三样 mac 有的**：「设置」上的新功能圆点、同步停了时悬停说明去哪看、有新版本时那句前面的符号和「到发布页下载」。
12. **引导的 ✓ 多一个兜底**：照 mac 等引导重新拿到键盘才弹（面板盖着时看不见）；按了什么都没盖上来的（比如没选中字时按划词翻译），0.8 秒后自己弹。
13. **介绍页的图换成 Windows 的样子**：桌面底边一条任务栏（mac 是顶上的菜单栏）；提醒用没有刘海的那种画法；键帽写 Ctrl；窗口的三颗按钮在右上角；资源管理器右键第一行是「Kitty Tools ▸」的猫；窗口切换器在 mac 上没有自己的介绍页，借它「程序坞预览」那张里的小样子放大 2.2 倍。
    设置窗拉得很窄时图整个缩小，不裁掉两头。
14. **「要的授权」不提前问系统**：只有睡眠关蓝牙要一项（无线电）。没问过的写「用到时系统会问」，允许了是一个绿勾（读屏念「已授权」），没允许写「还没允许」；是打开这一页那一刻的样子，从系统设置回来要重进这一页。
    「更多」的箭头换个字形、不带动画（mac 是转 90°，也不带动画）。
15. **颜色**：动作归哪个功能就用哪个功能的颜色，不另列一张表。片段从蓝换成黄（它现在是插件，在「记录与提醒」那一组）；启动器里「截图翻译」归翻译（蓝）；看下载来的脚本那一页的盾牌用系统橙；剪贴板里「文件」那一种、授权行用通用的灰。
16. **层级只补一处**：Windows 的面板都是置顶窗口，系统菜单、输入法候选窗照旧在它们上面，别的程序的对话框盖不住。只把那个隐藏窗口改成置顶。
17. **从小放大：推翻 0.1.0「Windows 版全 App 不做从小放大」**（用户 2026-12-22「整个样式和布局都要对齐 macOS」），照 mac 逐处。没照做的几处和原因：
    - **转好的 GIF 卡（0.85）、Ctrl+Y 放大预览（从透镜长出来）**：都是真窗口，逐帧改大小跟不上；里面的东西单独放大又会露出四边的底。照旧淡入。
    - **钉图**：只缩里面的图（1.04 → 1），窗口的边和阴影不动，也不回弹；超过半个屏幕的只淡入（同 mac）。关掉时直接没（不透明的窗口淡不了，mac 是缩到 0.92 淡出）。
    - **截图工具栏、样式托盘收起时**还是当场没（mac 淡出 0.10 秒）：那几行归 shot 块，合并后主会话挂。
    - **选区手柄、放大镜**归 shot 块，那边已经照 mac 弹了（`b732dba5`），这一块不碰。
18. **托盘菜单**：录着时「停止录屏 0:12」带时长（mac 没有，一直留着）；更新说明是单独一行灰字（系统菜单没有副标题）。
    状态屏每个状态前面现在是它自己的表情：原来写着「系统菜单画不出彩色表情」，改用 Win2D 先画成图就行。表情包里的那些画的是系统的样子（mac 是包里的缩略图），画不出时退回状态屏的符号。高亮那一行图标不变白（系统画的，做不到）。
19. **自己的文件框总在最上面，开在原窗口旁边**：文件框跟它的主人同一层。便签导出、插入图片原来归便签窗口，会被固定着的面板盖住；现在主人换成那扇看不见的置顶窗口（`HiddenWindow.PickerOwner`），它先挪到原窗口那块地方
    （不然框总开在主屏的左上角），关掉以后放回去、把前台还给原窗口（`AfterPicker`）。原窗口自己就置顶的（浮动便签、翻译浮窗）照旧归它；设置里的文件框归设置窗（mac 是挂在窗口上的表单）。截图历史、标注窗的「另存为」等合并后接（§3）。
20. **两处小差别**：常用的名字放不放得下按「缩到 0.85 以后」算，所以比 mac 少折行；悬停的过渡用系统按钮自带的约 0.08 秒（mac 0.10）。
21. **猫、介绍页的图读屏一律跳过；整行合成一个念**：新加 `SpokenGroup`，一个能把里面合成一个念的 Grid。
22. **主界面里直接打字**：mac 把那一下按键原样交给启动器的输入框。这里等搜索框真的拿到焦点，再把那一下键按扫描码发一遍，开着拼音时第一个字母就进组字。大写、按着 Shift 打的符号、不是英文键盘上的字、扩展键不用经过输入法，直接填；
    半秒还没拿到焦点也直接填。只在启动器是前台、搜索框拿着焦点时才发，不会打进别的程序。
23. **托盘图标多大按主显示器现在的缩放算**，不问系统的「小图标尺寸」（那是程序起来那一刻的，改了缩放不跟着变）。改主显示器缩放时系统也会让程序重新登记图标，那时旧的还在，先删再加。
24. **筛选标签拿掉时**自己从右往左收拢、不占地方，输入框和留着的标签同时滑过来（同 mac）；面板收起时先清掉，免得下次呼出时放一遍。「复制即译」胶囊、「翻译 ↩」缩着的时候就让出地方。

## 3. 交接（Windows 那边编译后先核对的）

- **R297 主界面、常用、设置 › 通用 › 托盘**（`KittyTools.Core/HomeLayout.cs`、`Shell/HomePanel.cs`、`HomeTiles.cs`、`Settings/SettingsWindow.Home.cs`、`App/Settings.Calm.cs`、`App/Settings.cs`）。先核：
  1. 编译；`HomeLayoutTests`、`PlanV29HomeTests`、`SettingsSyncTests`（139 / 27）、`SettingsIndexTests`。
  2. `--ui-snapshots` 加 `KITTY_SNAPSHOT_ONLY=calm-home-`：选中一个小字、不分组、常用只剩两个、全藏光、关着两个功能，各浅深一张；英文再跑一遍（`KITTY_LANGUAGE=en`）看名字有没有被截断。
  3. 小字的宽是先量好再摆的（`HomePanel.MeasureText`）：100% / 125% / 150% / 200% 各看一眼，字不能被截、一行不能伸出面板。
  4. 选中块在大格子和小字之间滑的时候大小跟着变，按住方向键连发时不拖尾。
  5. 拿一份 0.6.x 的 `settings.json`（`HomeGrouped` 为 false、`HomeOrder` 有字）升上来：常用是排在最前面看得见的五个，日志一行 `settings.home-favorites-migrated`；再开一次不再变。
  6. 开着时变高 0.18 秒、变矮 0.14 秒，是逐帧挪窗口（`StepHeight`，同 `OverlayWindow`）：贴着任务栏的那条边不能抖；端口、IP 那一页来回快速切，垫在底下淡出的旧一面不留下来（`SwapSide`）。
  7. 主界面里直接打字（`TypeIntoLauncher` → `Keyboard.SendScanCode`）：微软拼音中文模式打 weixin，第一个 w 就在组字里；启动器第一次打开（窗口还没建）时也成。
  8. 主界面开着时按剪贴板、划词翻译、截图的快捷键（`ShellRuntime.LeavesOpener`）：主界面先收，后面那一步对着原来的程序。
- **R298 托盘**（`Shell/Tray.cs`、`TrayGlyph.cs`、`MenuBitmaps.cs`、`TrayMenu.cs`、`KittyTools.Core/TrayMenuLayout.cs`、`StatusScreen/StatusEmoji.cs`）。先核：
  1. `CanvasBitmap.LoadAsync(device, 路径)`、`CanvasDrawTextOptions.EnableColorFont` 仓库里以前没用过，编译和 AOT 下各看一眼。
  2. `KITTY_SNAPSHOT_ONLY=calm-tray`：`calm-tray-icons.png`（黑剪影 / 白剪影 / 彩色 × 16、20、24、32 × 七种角标）、`calm-tray-emoji.png`。看 16 像素时还认得出是猫、角标不糊。
  3. 真的托盘上：换系统的「Windows 模式」深浅，图标当场变；资源管理器重启后图标回来还是对的；日志 `tray.look` 只在样子真变了时一行，没有 `tray.draw-failed`。
  4. 图标是运行时画的 `HICON`：连着换几十次角标，任务管理器里 GDI 对象数不涨。
  5. 键盘选中托盘图标按 Enter 只当一次左键（设成弹菜单时不闪一下又收）。
  6. 托盘菜单里点一行（`TrayMenu.Make`）：日志先一行 `foreground.restored`，再是那个动作自己的；从托盘「粘贴下一条」真的粘进原来的程序。
  7. 改主显示器的缩放、重启资源管理器各一次（`Tray.ReAdd`）：图标还在、大小对、之后还会变；退出后通知区里不留。
- **R299 第一次打开**（`Settings/SettingsWindow.Onboarding.cs`、`BigKey.cs`、`KittyTools.Core/OnboardingRules.cs`、`Clipboard/ClipboardService.cs`、`Shell/ShellRuntime.cs`）。先核：
  1. `KITTY_SNAPSHOT_ONLY=calm-onboarding-`；`--smoke` 在新档上照旧能过（它自己关引导，`CloseOnboardingForSmoke`）。
  2. 换屏那一下两屏左右滑，表单边上不露出来；设置窗拉得很矮时能滚、主按钮点得到。
  3. ✓ 等设置窗回到前台才弹（`Activated`），0.8 秒兜底只在没有东西盖上来时走。
  4. `RecordCurrent` 把 `_ownSequence` 拨成 −1 再走平时那条路：装好先在别处复制一段字，再第一次打开，历史里要有它、只有一条；复制的是密码管理器标了「不记录」的，不能进来。
- **R300 介绍页和图**（`Settings/SettingsWindow.Plugins.cs`、`PluginPicture.cs`、`KittyTools.Core/PluginCatalog.cs`）。先核：
  1. `KITTY_SNAPSHOT_ONLY=calm-plugin-`：每个没添加的插件一张介绍页，浅深都看；窗口布局、窗口切换器、片段三张要等那几块合进来才有。
  2. 「更多」展开、收起时那几行接在同一个框里，不多出空隙。
  3. 睡眠关蓝牙那一行的三种状态（没问过 / 已授权 / 还没允许）。
- **R301 颜色和层级**（`Shell/Theme.cs`、`Settings/SettingsWindow.cs`、`Launcher/LauncherActions.cs`、`Shell/HiddenWindow.cs`）。先核：
  1. 隐藏窗口建成置顶以后，托盘、全局快捷键、单实例唤醒都照旧；它自己不会出现在 Alt+Tab、任务视图里。
  2. `PickerOwner` / `AfterPicker`：便签导出、插入图片的文件框开在便签窗口旁边（两块屏、缩放不同时也是），关掉后键盘回到便签。
  3. 危险色只剩一个（`Theme.Critical()` = `Kitty.Danger`）：深色下出错的字从偏粉变成和「删除」一样的红。
- **R302 从小放大**（`Shell/Motion.cs` 的 `Grow` / `ShrinkOut` / `Toggle` / `SwapGlyph`，24 个文件里挂上）。先核：
  1. 编译。`Grow` 会动元素的 `Opacity`（合成层那一份）：同一个元素又用了 XAML 的 `OpacityTransition` 会不动或闪，我查过没有这样的，合并后再查一遍。
  2. 列表的行会反复用：剪贴板滚得飞快、边滚边收藏，行尾的星、图标块不能停在半大不小。
  3. 关掉系统的「动画效果」：都只剩淡入。
  4. 截图工具栏贴着选区上边、下边、里面三种位置，长出来的方向对（从靠选区那条边）。
  5. `SearchLine` 拿掉标签：先全挪到叠着的一层（`_leaving`）开始收拢，`AddChip` 摆回来的再从那边拿掉，剩下的才是真少掉的。看有没有标签闪一下、位置跳一下。
- **R303 右键菜单**（`Clipboard/ClipboardPanel.xaml.cs`、`Launcher/LauncherPanel.xaml.cs`、`Screenshot/ShotHistoryWindow.cs`、`PinWindow.cs`、`Notes/NoteDeckWindows.cs`、`NotesWindow.cs`、`NoteEditor.Input.cs`、`NoteEditor.Images.cs`）。先核：
  1. 便签正文三种点法（方框、图片、别处）认得准：图片的右半边、方框前后几像素、最后一行下面的空白。
  2. 键盘的菜单键（Shift+F10）叫出来时，选区正好是一张图的给图片那一份。
- **R304 读屏、截图自检、登记**（`Shell/Ui/SpokenGroup.cs`、`Settings/PeekingCat.cs`、`App/UiSnapshotProbe.Calm.cs`、`L10nTable.Calm.cs`）。先核：`SpokenGroupPeer` 照 `NoteSheetTabPeer` 写的，编译；讲述人实际走一遍 §4 3882–3885。
  用 Inspect 看一个只设了名字的 Grid / Border（比如设置里卡片行的状态点），ClassName 是 `NamedContainerAutomationPeer` 就坐实了「设了名字就念得到」（现在的依据是 WinUI 源码 `framework.cpp` 444–457，没上机验过）。

新单测：`HomeLayoutTests`、`PlanV29HomeTests`（托盘菜单）、`OnboardingRulesTests`、`PluginCatalogTests`、`SelectionChromeTests.ToolbarGrowsFromTheCornerItHangsOn`、`NoteMarkdownTests.ColorOfSelection`、`SettingsIndexTests.UsersWordsFindTheTrayRows`、`SettingsSyncTests` 的条数。
期望值照 mac `HomeTests`、`StatusMenuLayoutTests`、`OnboardingTests`、`PluginTests`、`ShotChromeTests`。mac `HomeTests` 里读 App 状态的几条（关着几个、键怎么分、写偏好、只迁移一次、目录列全）和左键的三种情况在 App 层，测试工程只引 Core，靠手测。

**截图自检**：`--ui-snapshots`，`KITTY_SNAPSHOT_ONLY=calm-` 只出这一块的（主界面、引导、介绍页只在测试档里拍）。`home-*`、`settings-v44-onboarding`、`settings-v28-*` 几张旧图的样子也变了，重拍。「更多」展开、右键菜单、托盘菜单、从小放大的动画没有截图，靠手测。

**新功能标记**：mac 0.12.0 只给窗口布局、窗口切换器挂「新」，这一块照做，一个都没加（`KittyTools.Core/WhatsNew.cs` 没动）。窗口两族由 windows 块定。

**并的时候（主会话）**（2026-12-23 用 `git merge-tree` 和十块当时的最后一个提交各试过一遍、没真并：log 没有冲突；upload、input 只有条数和英文表。下面写的是冲突怎么取，和合得上但要跟着改的。
试的是 log `266a27cd`、clip `1dd7b12b`、launch `d0139db5`、shot `9c240289`、upload `491e9a04`、camera `780b9b8a`、island `cf554e56`、input `007224cf`、windows `374a4dac`、settings `b977cd8e`；哪一块后来又提交过，冲突可能多出来。
2026-12-22 那一遍还照这些取法拼好、拿共享笔记里的 `v47-clip-scripts/run.sh` 查过，没有新的重名、缺 `using`、参数对不上；23 日只查了这一块自己的）

- **条数**（`SettingsSyncTests`）：这一块是 Shared 137 → 139、C 组 26 → 27；合完按实际数出来的写（主会话算的是 155 / 29），那句说明把几段接上，`MacKeys` 里新加的几个都留。
- **英文表的先后**（`L10nTable.cs` 的 `Parts()`，shot、launch、island、input、windows 都冲突）：各块的都留，`Calm` 排最后。`L10nTable.Kept.cs`（settings、input）：「改按键」「怎么用」「按一下试试」「插件 · 用得上再勾…」合起来没人用的删。
- **clip**（和它 `PLAN-v48.md` §3「并的时候」一致）
  - `ClipRowView.cs` 两处。第一处留 clip 的 `SetKeyHint` / `ApplyKeyHint` / `RefreshIcon`，把 `ApplyKeyHint` 里显隐键帽那句换成 `Motion.Toggle(_keyCap, _keyHinted && !_multi && Index < 9, 0.9f, spring: Motion.KeyCap, delayMs: Index * 15)`；
    第二处两边都留：`Marker` 用 clip 那个四参数、带默认值的，我的 `Star`、`Starred`、`PopIcon`、`FlipStar`、`StarRoom` 原样。
  - `SettingsWindow.cs` 的 `HotKeyFamily`、`HomeTiles.cs` 整个取我的（之后 `ActionSections.Lead` 没人用，settings 块也没用；连 `PlanV48Tests.SectionsAreJudgedByTheirLead` 一起删）。
  - `SearchLine.cs` 两处：`Chips.SizeChanged` 取我那段，里面两个 `6` 换成 `Chips.Spacing`（局部函数 `Taken` 就不能是 `static`）；`_oldChips`、`_leaving`、`ClearChips()`、`DropChips()` 留我的，标签的字用 clip 的正文档 medium、注释取它那一行。
  - 合得上但要改：`ClipLensView.FlashCopied` 里换图标的两行改用 `Motion.SwapGlyph`；`ClipQuickLook.cs` 第 3 行「Windows 版不做从小放大」改成「真窗口，不从透镜长出来」。`ClipGroupList.cs` 用的 `Shell/Ui/ActionMenu.cs` 我留着没删。
- **shot**
  - `SelectionOverlayWindow.Chrome.cs` 两处：文件头注释取它的两行，去掉「Windows 版全 App 不做「从小放大」…」那一句；`OnToolbarTimer` 末尾留它的 `open` 那三行，最后两行 `Motion.Entrance(_toolbar…)`、`Motion.FadeIn(_styleTray…)` 换成我的 `GrowToolbar(); GrowTray();`。
    它在这两行后面新加的 `_canvas.Invalidate();`（影子在画布上）留着。
  - `PinWindow.cs` 右键菜单「透明度 {0}%…」那一行：取它的 `at`，去掉末尾的 `T("Alt+滚轮")`（mac 那一项不写键）。`CloseAllByUser` 不撞。
  - `ScreenshotCard.cs` 一处整段取它的（`_cardWidth` / `_cardHeight`）；我那边只是改了句注释。
  - 合得上：`_toolbarOrigin` 挪到了 `SelectionOverlayWindow.Drag.cs`，`GrowToolbar` 照旧读得到；译文卡片、样式托盘我改的那几行都还在。
  - **另存为的文件框**（log、shot 都改着 `ScreenshotOutput.cs`，等合完再接）：`SavePngAsAsync(WindowId owner, …)` 里 `new FileSavePicker(HiddenWindow.PickerOwner(owner))`，`await picker.PickSaveFileAsync()` 回来以后 `HiddenWindow.AfterPicker(owner);`。
    `owner` 本来就置顶（钉图、标注窗、隐藏窗口自己）时等于没换。
  - 工具栏、样式托盘收起先 `Motion.Fade(元素, 0f, 0.10)`、走完再 `Collapsed`（mac `EditorToolbar` 的 removal）。
- **launch**
  - `LauncherPanel.xaml.cs` 第 5 行注释取它那两行，「系统菜单」后面加「（不带图标、不写键位，同 mac）」；另一处两边只是注释说法不一样，取它的。脚本那一页的盾牌用 `Theme.Family` 的 `"warning"`。
  - `Theme.cs`：它删掉的 `ServiceBadge` 照删，`Critical()` 留我的（`Kitty.Danger`）。
  - `TranslateCardView.cs` 的 `BuildActions` 末尾取它的（带服务名的读屏名），里面 `_copyIcon.Opacity`、`_checkIcon.Opacity` 两行换成 `Motion.SwapGlyph(_copyIcon, copied ? Glyphs.Check : Glyphs.Copy)`（`_checkIcon` 已经删了）。
  - `LauncherActions` 里 `NoteDeck` 的图标换 `Glyphs.DockRight`。
- **island**：`ShellRuntime.cs` 收 `WM_SETTINGCHANGE` 的那一支外层取我的（通用的 `else if (msg == 0x001A)`），它那句 `wParam` 是 0x1043 时 `Motion.Refresh()` 放进里面。
- **windows**
  - `HomeLayout.cs` 两处：`Groups` 和上面的注释取我的；末尾十九个动作名换成它的 `.Concat(WindowLayoutActions.Ids).ToHashSet(StringComparer.Ordinal)`，`windowSwitcher`、`windowSwitcherApp` 两个留着。
  - `TrayMenuLayout.cs`：不要它的 `Top`（写死的四个），「不列的」里留它加的 `windowSwitcher`、`windowSwitcherApp`。
  - `SettingsWindow.cs`：`HotKeyFamily`、`FamilyForPage` 都取我的（新插件不用再加一行）。
  - **合得上但位置不对**：窗口布局介绍页那句橙字（别的摆窗口工具也开着，`WindowLayoutHost.OtherManagerRunning()`）会自动落在动作行后面。挪到 `BuildPluginIntro` 里 `foreach (var id in main)` 前面（mac 在怎么用那一句之后、动作行之前），外面包一层 `SettingsUi.Row(…)`。
- **字形表**（`UiSnapshotProbe.cs`，camera、launch 都冲突）取并集、个数重数：我加的是 E72A、E7F6、E896、E8BB、E90D、E922（108 个），camera 加 EA0C，launch 加十个、去掉 E9F5；再补上 clip、upload、island、windows 新用到、自己没往表里加的。
- **settings**：`SettingsWindow.cs` 的 `HideInsteadOfClosing`：我的 `_closeOnboarding?.Invoke(false);` 放最前面，后面整段用它的（`DropParked(); RecheckRetired(); if (_boundsChanged || _pick.ShouldRemember(…))`）。它删掉的 `DemoStage.cs`、`SettingsPreview.cs` 我没碰。
  它的 `SettingsUi.Audition`（试听的喇叭）注释写着「mac 同时放大一点，Windows 全 App 不做从小放到大」，这条已经推翻：变色那两行旁边各加一句 `Motion.Zoom(symbol, 1.12f, MotionCurve.Pop)`、`Motion.Zoom(symbol, 1f, MotionCurve.Pop)`（mac `AuditionButton`）。
  `SettingsWindow.Subpages.cs` 里屏幕边缘的便签那一行写死的 `"\uE90D"` 换成 `Glyphs.DockRight`。
- **还没挂的小动效**（那几个文件别的块在改，合完一起挂，方法都在 `Motion.cs`）：剪贴板的勾选圆、面板图钉（固定着换 `Glyphs.Pinned`）、透镜和放大预览里拷贝换对勾、录音来源的图标 → `SwapGlyph`；`BarNotice` 的勾出来时 `Zoom` 1.2 → 1（Pop）；翻译卡「重新翻译」点一下 `RotateTo` 转一圈。
- 从小放大以后再撞上冲突：照规格 E13 的表重挂一行 `Motion.Grow` / `Toggle` / `SwapGlyph` 就行，参数都在表里。
- `AGENTS.md:251` 还写着 `AppIconRecording.ico`，改成「角标运行时画；单色的托盘图标 `swift windows/tools/tray-icon.swift` 出路径」。

## 4. 手测（3830–3889，写法照 `HANDTEST.md`）

`HANDTEST.md` 里已有的几条要跟着改（合并时改）：

- 864：启动器功能关着时打字 → 响一声（原来写「没反应」）。865：第一个字母也进拼音的组字（原来写它直接进启动器）。
- 1944、2333：托盘里录屏、录音都叫「暂停录制 / 继续录制」（原来分「暂停录屏」「暂停录音」）。
- 2117：同步停了时点主界面的「设置」→ 普通的设置窗（原来直接推进 通用 › 同步）；底部提示的「打开同步设置」照旧推进去。
- 2752：提示换成「Translate on Copy is on」+「Copying text shows its translation」，再点 →「Translate on Copy is off」、没有第二行。
- 2754：前半句改成「从托盘打开剪贴板面板，选一条按 Enter → 粘进点托盘之前在用的那个程序」；「There’s no window to paste into」改成在设置窗前面打开剪贴板面板时看。

**主界面**

3830. 左键点托盘图标 → 面板从图标上方出来，只淡入。最上面一排五个大图标（剪贴板历史、启动器、截图、划词翻译、快速记一条；便签没添加时是四个），名字下面写快捷键；下面几行小字，每组最左边一颗小方块，颜色是蓝、橙、黄、灰蓝、靛这几种。没有节标题。
3831. 把指针停在小字上 → 铺一层浅底，提示写全称加快捷键。点一下 → 面板收起、执行。用 → 选中一个再把指针停上去 → 颜色不变深（只有选中的那层底），挪到别的上再挪回来也一样。
3832. 键盘：打开主界面（没有选中）按 → → 选中第一个大图标；一直按 → 走完一排接着走小字，走到最后一个再按回到第一个；Tab、Shift+Tab 一样。
3833. 选中第一排中间那个，按 ↓ → 落在下面一行**横向离得最近**的那个；再按 ↑ 回来。第一行按 ↑、最后一行按 ↓ 不动。选中块在大格子和小字之间滑，大小跟着变。
3834. 直接打字（比如 w）→ 主界面收起，启动器打开、里面是 w。Enter、空格执行；Esc、Ctrl+W 收起；Ctrl+, 开设置；Ctrl+Q 退出。
      开着微软拼音（中文）直接打 weixin → 第一个 w 就在组字里，候选里有「微信」；按着 Shift 打一个大写字母、切到英文模式打「/」→ 原样进搜索框。启动器功能关着时打字 → 响一声，主界面不收。Win10 自带拼音、搜狗各试一次。
3835. 右键一个大图标 → 「移出常用」「从主界面隐藏」「编辑主界面…」。点「移出常用」→ 它落到下面自己那一组的小字里。右键一个小字 → 「放进常用」；已经有五个时这一项是灰的。
3836. 右键一个小字 → 「从主界面隐藏」→ 当场没了，面板带动画变矮（约 0.14 秒）。把所有的都藏掉 → 中间只有「编辑主界面…」，点了到 设置 › 通用 › 托盘。
3837. 设置 › 通用 › 功能 里关掉两个功能 → 主界面底下一行「2 个功能关着 · 管理…」，点「管理…」到那一页。
3838. 开着录屏时打开主界面 → 录屏那个叫「停止录屏」，多一个「暂停录制」；停掉录屏（主界面开着，从控制条停）→ 当场变回来，选中的还在。钉一张图 → 「截图与录制」最后多两个「隐藏全部钉图」「关闭全部钉图」，右键它们只有「编辑主界面…」。点「关闭全部钉图」→ 提示「已关闭全部钉图 · 1 张」（托盘、启动器里点也一样）。
3839. 剪贴板里选几条「按顺序粘贴」，再开主界面 → 「截图与录制」最后多一个「停止粘贴队列」（蓝色的停止图标）。
3840. 设置 › 启动器 › 命令和别名 里放一条命令到主界面 → 主界面多出「命令」那一组。放「查看端口占用」，点它 → 主界面里原地展开：面板带动画变高、格子和端口表交叉淡变；点一行右边的「结束」→ 胶囊从小弹出来变成「再点一次结束」；按 Enter 拷贝 → 底栏左边一枚绿圆白勾「已复制」淡进来、约 2 秒后没。
      「返回」和格子页的「设置」「退出」右边对齐。连着快速进出几次 → 没有两面叠在一起。
3841. 英文界面打开一次主界面：「划词翻译并替换」写成 Translate & Replace，停着的提示是全称；大图标的名字放不下时整排都折两行。
3842. 任务栏放在上面、左边、右边各开一次；两块屏缩放不同时从另一块屏的托盘开 → 离任务栏约 12，不伸出屏幕。每种位置都进出一次端口页 → 贴着任务栏的那条边不动、不抖。

**设置 › 通用 › 托盘**

3843. 设置 › 通用 → 有一行「托盘」，右边写「全部显示」或「藏了 N 个」。进去从上到下：「托盘图标」（图标样式）、「主界面」（左键点图标、按功能分组）、「常用」、各组、「添加命令…」、「恢复默认」。
3844. 图标样式：点「彩色」→ 任务栏上的图标当场变成彩色猫脸，下面「左键点图标」两张小图里的图标也跟着变；点「单色」变回来。左边那句说明跟着换。
3845. 「常用」里点一行的图钉 → 它移到自己那一组，图钉变空心；点别的行的空心图钉 → 进常用、排最后。满五个时别的图钉是灰的，停着写「常用最多 5 个，先移出一个」。
3846. 「常用」里拖动换先后，或者选中一行按 Alt+↑ / Alt+↓，或者右键「上移」「下移」→ 主界面第一排、托盘右键菜单的先后一起变。
3847. 关着的功能那几行颜色淡、下面写「「X」功能关着」，右边「打开…」→ 到功能那一页；没添加的插件写「插件没添加」，右边「添加…」→ 到插件页。
3848. 拨几个开关、改了先后、换了图标样式，再点最下面「恢复默认」→ 六样都回来（常用、先后、藏掉的、分组、左键、图标样式）；放上来的命令还在。
3849. 设置左上角搜「一键关闭」「左键菜单」→ 落到「左键点图标」；搜「剪影」「黑白」→ 落到「图标样式」。
3850. 用 0.6.0 设好「不分组」、把几个动作拖到最前面、藏掉一个，再升到这一版 → 常用正好是最前面看得见的五个。用 0.6.0 默认设置升上来 → 常用是默认五个。重启一次，不再变。
3851. 两台 Windows 开着同步：一台改常用 → 另一台跟上。和 Mac 同步：左键点图标、图标样式跟着变，Mac 的常用不受影响。英文界面关掉「按功能分组」→ 剩下那一组的标题是 Other（便签墙上那一组是 Others）。

**左键和托盘图标**

3852. 左键点图标选「弹出菜单」→ 左键弹的和右键是同一份菜单；菜单开着时再点一下图标 → 收起，不会马上又弹。快捷键「打开主界面」、启动器里打「主界面」、再打开一次 Kitty Tools → 照旧开主界面。
3853. 选回「打开主界面」，把主界面里的全藏掉 → 左键弹菜单；快捷键照旧开主界面（空的那一页）。
3854. Win+B 选中托盘图标，按 Enter / 空格 → 开主界面，一个都没选中，按 → 才选中第一个（或弹菜单）；按菜单键 → 弹菜单。
3855. 单色图标：任务栏深色时是白的、浅色时是黑的；在 设置 › 个性化 › 颜色 里只换「Windows 模式」→ 当场跟着变，只换「应用模式」不变。开高对比度 → 看得清。
3856. 角标：开始录屏 → 右下角红点；暂停记录剪贴板 → 灰底两竖；粘贴队列 → 蓝底数字、跟着减；进状态屏 → 靛色一只手。几样同时有时按 录制 > 状态屏 > 队列 > 暂停 只露一个。有新版本时右上角另有一颗强调色小圆点。单色、彩色两种样子都看。录着屏又暂停着记录时，悬停提示里两行都有。
3857. 在状态屏里点托盘图标（左键、右键都行）→ 直接退出状态屏。
3858. 屏幕缩放 100% / 150% / 200% → 图标清楚，猫认得出，角标和猫之间有一圈缝。

**托盘右键菜单**

3859. 右键 → 有新版本时最上面「更新到 x…」（下载图标）和一行灰字；装在写不进去的文件夹时是「到发布页下载 x」，灰字是短的「没有权限替换程序文件」，菜单没有被撑宽；正在更新时点「检查更新…」→ 进度再亮出来；下面一组是常用（先后同主界面），再下面是各组的子菜单。把启动器移出常用 → 菜单第一组没有它，「剪贴板与启动器」那一族变成单独一行或子菜单。
3860. 把录屏放进常用，开始录屏，再右键 → 最上面「停止录屏 0:12」「暂停录制」，常用那一组里不再有录屏。
3861. 常用一个都没有 → 菜单里没有空出来的一道分隔线。
3862. 「状态屏 ›」→ 每个状态前面是它自己的表情（彩色），浅色、深色系统各看一眼；自己加一个用系统表情的、一个用表情包里的，也都画得出来。150% 缩放下不糊。

**第一次打开**（测试档，或者先备份再删掉数据目录里的 `settings.json`）

3863. 先在别的程序里复制一段字，再打开 Kitty Tools → 设置窗上盖着一张奶油色的表单：「欢迎使用 Kitty Tools」、两个大键帽 Alt 和 C、趴着一只猫、「按一下，看看你复制过什么」、一个「继续」按钮。
3864. 按 Alt+C → 剪贴板面板出来，里面第一条就是刚才那段字。Esc 收起 → 引导上弹出一个 ✓，猫换成开心的、点一下头，那句换成「就是这样。以后选一条按回车，就粘贴到正在打字的地方」。
3865. 「继续」→ 第二屏从右边滑进来：「还有这几个」，一张白卡列着七个快捷键（关着的、没设键的不列），剪贴板那一行已经打着 ✓。按一下 Alt+Space 再收起 → 那一行打上 ✓，猫点头。没选中字时按「划词翻译」→ 不到一秒后也打上 ✓。
      把设置窗拉到最矮、最高各看一眼 → 表单跟着变，主按钮一直够得着。引导开着时右键托盘 › 设置…、关于 → 设置窗到前面，引导还在、底下的页没换。
3866. 有一个快捷键被别的程序占着 → 那一行下面一句橙字写原因。
3867. 「登录时自动打开」默认勾着 → 点「开始使用」→ 任务管理器的启动应用里有 Kitty Tools，设置停在「通用」。去掉勾再点 → 没有。
3868. 第二屏时直接从任务管理器结束 Kitty Tools，再打开 → 从第二屏接着开；这时剪贴板里现有的那一条不再另记。按 Esc 或关掉设置窗 → 算走完，下次不再出来。
3869. 设置 › 关于「重看欢迎引导」→ 从第一屏开始，✓ 都清空；勾选框是现在的状态。先把剪贴板功能关掉再重看 → 第一屏换成「按一下试试：启动器」。
3870. 复制一个密码（密码管理器里点「复制」）后第一次打开 → 历史里没有它。

**插件介绍页**

3871. 设置 › 插件 里点每一个没添加的插件 → 名字下面一张图：浅色、深色各看一遍，图里没有字被截、没有东西伸出圆角。下面「这个插件还没添加」+「添加」，再下面三句话以内、设了键的动作（最多四个）、「更多」。
3872. 点「更多」→ 箭头朝下，露出第三句、剩下的动作（没设键的写「未设置」）、「后台」「同步」；再点收起。Tab 能走到它，空格能按。
3873. 睡眠关蓝牙（有盖子的电脑上才有）→「要的授权」写「用到时系统会问」；添加、允许之后移除再看 → 一个绿勾；在系统里关掉「无线电」再重进 → 「还没允许」。
3874. 点「添加」→ 换到它自己的设置页；最下面「移除」→ 回到插件页，那一行描一圈强调色。把设置窗拉到最窄再看一张介绍页 → 图整个缩小，两头没被裁掉。

**颜色、文件框**

3875. 设置侧栏、快捷键页、启动器、主界面、托盘菜单里同一个功能是同一种颜色：文字与搜索蓝、截图与录制橙、便签提醒片段黄、平滑滚动和 App 快捷键灰蓝、保持唤醒和状态屏靛；没有红色、粉色的功能图标。
3876. 把剪贴板面板固定住、挪到屏幕中间，截一张长图点「另存为」→ 保存框在面板**上面**；资源管理器右键「移动到 › 选择文件夹…」弹的框也在上面。关掉以后面板还在原处。

**从小放大**（都做一遍，再把 设置 › 辅助功能 › 视觉效果 › 动画效果 关掉做一遍：只剩淡入）

3877. 剪贴板：Ctrl+K、筛选、收藏夹菜单从靠近它的那个角长出来；加一个筛选标签 → 从左边弹出来；去掉一个（点 ×、按 Backspace）→ 它从右往左收拢，输入框和右边的标签同时滑过来；按 Ctrl+D 收藏 → 星从小弹出来，左边的字让开；按住 Ctrl → 数字键帽一行接一行弹出来；新复制一条 → 它的图标块弹一下。飞快滚动列表，没有哪一行停在半大不小。
3878. 翻译：在原文框打字 → 「翻译 ↩」弹出来、左边的图标同时滑开，翻译完它缩回去、图标同时滑回来；打开复制即译 → 胶囊弹出来，点它关掉 → 缩回去的同时「自动」小字就回来了（浮窗不太宽时）；快速开关几次 → 不闪；历史里加星、拷贝变对勾、图钉换样子都弹一下。启动器按住 Ctrl、勾选几行同样。
3879. 截图：框好松手 → 工具栏从靠选区的那条边长出来（在选区下面往下、在上面往上）；选一个工具 → 它的底块弹出来，样式托盘从这颗按钮那儿长出来；换工具时底块滑过去。盖回原图后「看原文」的卡片同样长出来。
3880. 钉一张小图 → 图从稍大收回原大；钉一张超过半个屏幕的 → 只淡入。角落缩略图、晾衣绳上点拷贝 → 「✓」弹出来。

**右键菜单**

3881. 逐个看右键菜单，都没有图标、不写快捷键：剪贴板一条、启动器一行、截图历史一张、全部便签的列表和便签墙、便签正文、便签里的图、屏幕边缘的标签。例外：钉图写着键；便签正文「格式 ›」里粗体、斜体、删除线、代码写着键；屏幕边缘的药丸和「+」带黄色 / 灰色图标。删除一律是红的，打勾的项用系统的勾。
     - 剪贴板勾着三条，右键其中一条、启动器勾着几行右键其中一行 → 是整批的动作；右键没勾的那条 → 只对它。
     - 全部便签勾着三条右键其中一条 → 固定、归档 3 条、颜色、删除 3 条；最近删除里 → 放回 3 条、永久删除 3 条…；没勾时最下面有「清空最近删除…」。
     - 便签正文：右键一个任务方框 → 只有五种状态，选一种改的是**点的那一行**；右键一张图 → 宽度五档、裁切…、拷贝；右键别处 → 任务、任务状态、格式、文字颜色、插入图片…｜剪切、拷贝、粘贴。选着粗体字时「格式 › 粗体」打着勾；没选字时「文字颜色」是灰的。
     - 选中一张图按菜单键（或 Shift+F10）→ 是图片那一份。
     - 「颜色 ›」里每种纸色的圆点外面有一圈深一点的边（浅色、深色系统都看，白纸在浅色菜单上也看得见）。在 PowerShell 里运行 `Set-Clipboard $null` 清空剪贴板 → 便签正文右键「粘贴」「粘贴为纯文本」是灰的；复制一张图 → 只有「粘贴」能点。

**讲述人**

3882. 打开讲述人，主界面里按 → 一路走：念「剪贴板历史，快捷键 Alt+C，已选中」；进到一组时念得到组名（「常用」「文字与搜索」…），新的功能念「新功能」。
3883. 引导第一屏念得到键帽「Alt+C」；第二屏每一行合成一个念：名字、快捷键、「已试过 / 还没按过」，被占用的念得到原因；趴着的猫不念。
3884. 设置 › 通用 › 托盘：图钉念「把「截图」移出常用」；开关念「在主界面显示「X」」；一行念得到「拖动或 Alt + 上下箭头排序」。
3885. 插件介绍页：图不念；「更多」念「已折叠 / 已展开」；绿勾念「已授权」。

**前台、缩放、文件框**（2026-12-23 复查后加的）

3886. 在记事本里放好光标：右键托盘 › 剪贴板历史，选一条按 Enter → 粘进记事本。剪贴板里选三条「按顺序粘贴」，从托盘点三次「粘贴下一条」→ 三条都粘进记事本。右键托盘 › 启动器，打 `cb` 选一条、打一个算式按 Enter → 都粘进记事本。选中一个词，托盘 › 翻译 › 划词翻译 → 翻的是这个词。
      旁边开着一个置顶的小窗（任务管理器「置于顶层」）再做一遍 → 还是粘进记事本。托盘 › 识字、截图 → 画面里没有菜单。
3887. 主界面开着（从托盘打开，记事本在后面）按 Alt+C → 主界面收起、剪贴板出来，选一条粘进记事本；按划词翻译的键 → 翻的是记事本里选中的字；按截图的键 → 图里没有主界面；给一条启动器命令设的快捷键也一样。
3888. 系统设置 › 显示：把主显示器的缩放从 100% 改成 150%，再改回来，每次改完都暂停、恢复一次记录 → 托盘图标还在、清楚、角标跟着变；退出 Kitty Tools → 通知区里不留图标。任务管理器里重启「Windows 资源管理器」再看一遍。
3889. 固定剪贴板面板、挪到全部便签窗口上面：便签「导出为 Markdown…」（选一条）、正文右键「插入图片…」→ 文件框在面板上面、开在便签窗口旁边（两块屏时在便签那块）；取消或存好之后键盘还在便签里，接着打字能进去。浮动便签上插入图片同样。

## 5. 更新日志建议

- feat · 托盘：设置 › 通用 › 托盘 新增「左键点图标」：可选「打开主界面」或「弹出菜单」
  / New Left-click icon setting in Settings › General › Tray: choose Open Home or Show Menu
- feat · 托盘：托盘图标默认换成单色的小猫剪影，跟着任务栏的深浅变色；想要原来彩色的，在 设置 › 通用 › 托盘 的「图标样式」里选。录制中、暂停记录、粘贴队列、状态屏和有新版本都看得出来
  / The tray icon is now a single-color cat silhouette that follows a light or dark taskbar; pick Color under Settings › General › Tray › Icon style to get the old look back. It also shows when you’re recording, clipboard history is paused, a paste queue is running, the status screen is on, or an update is available
- fix · 托盘：主界面里一个都没有时，左键点图标弹出菜单，不再打开一块空面板
  / When Home has nothing on it, left-clicking the icon shows the menu instead of an empty panel
- fix · 面板：另存为截图、导出便签、往便签里插入图片、资源管理器右键选文件夹时弹出的窗口不再被固定着的面板盖住
  / Windows for saving a screenshot, exporting a note, inserting an image into a note, or choosing a folder from the File Explorer menu no longer hide behind a pinned panel
- fix · 托盘：从托盘菜单点「粘贴下一条」，或者打开剪贴板、片段、启动器再粘贴，内容会粘进原来在用的程序，不再没有反应
  / Choosing Paste Next from the tray menu, or pasting from Clipboard History, Snippets or the launcher opened from it, now pastes into the app you were using instead of doing nothing
- fix · 主界面：主界面开着时按别的功能的快捷键，会先收起主界面：能粘贴、能翻译选中的字，截图里也不再带着它
  / Pressing another feature’s shortcut while Home is open now closes Home first, so pasting and translating the selection work and Home no longer shows up in screenshots
- fix · 主界面：开着拼音时在主界面直接打字，第一个字母也进输入法
  / Typing in Home with a Chinese input method on now sends the first letter to the input method too
- fix · 托盘：改过主显示器的缩放之后，托盘图标照常更新，退出后也不会留在通知区
  / The tray icon keeps updating after you change your main display’s scale, and no longer lingers after you quit
- ui · 主界面：主界面分出主次：最上面一排放最多 5 个常用的大图标，其余按组收成一行行小字。常用只排一次，右键菜单里也是它们，在 设置 › 通用 › 托盘 里拖动排序、点图钉放进或移出
  / Home now has a clear order: up to 5 pinned items sit in a row of large icons, and everything else is grouped into compact lines of text. You arrange the pinned items once, and the right-click menu shows the same ones; drag to reorder or click the pin under Settings › General › Tray
- ui · 通用：第一次打开时先请你按一次 Alt+C 看看复制过什么，不再一上来就勾一屏功能
  / On first launch you’re asked to press Alt+C once and see what you’ve copied, instead of ticking a screen full of features
- ui · 插件：插件的介绍页顶上多了一张图，一眼看出它是做什么的；说明精简到三句以内，后台和同步收进「更多」
  / Each plugin’s introduction page now opens with a picture that shows what it does, the text is down to three sentences, and background and sync details are tucked under More
- ui · 全局：功能的颜色收成一组一种：文字与搜索蓝、截图与录制橙、记录与提醒黄、桌面青、键盘与鼠标灰蓝、睡眠与屏幕靛，在设置、启动器、主界面和菜单里都一样；功能图标不再用红色和粉色
  / Features now share one color per group — text and search blue, capture and recording orange, notes and reminders yellow, desktop teal, keyboard and mouse slate, sleep and screen indigo — the same in Settings, the launcher, Home and menus; feature icons no longer use red or pink
- ui · 全局：菜单、筛选标签、✓、收藏的星和截图工具栏这些小东西从它们出来的地方弹出来；系统关掉动画效果时照旧只淡入
  / Menus, filter tags, checkmarks, favorite stars and the screenshot toolbar now pop out from where they belong; with animation effects turned off in Windows they simply fade in
- ui · 全局：右键菜单更干净：不再带图标和快捷键。便签正文里在任务方框、图片和文字上点右键，给的是不同的菜单；勾着几条时右键其中一条，是整批的动作
  / Right-click menus are cleaner, without icons or shortcuts. In a note, right-clicking a task checkbox, an image or text gives you a menu for that; right-clicking one of several selected items acts on all of them
- ui · 托盘：右键菜单里状态屏的每个状态前面是它自己的表情
  / In the tray menu, each status screen now shows its own emoji

## 6. `MAC-DIFF.md` 要加 / 要删（行号是 `d20f762e` 的）

**删**：

- 第 171–172 行「「从小放大」、全 App 刻度」：逐处照 mac 做了。同一条第三行（全 App 正文、卡片圆角、发丝线按 PLAN-v7 §2 换算）留着，改成自己一条。
- 第 174 行「右键菜单的图标和键位」：照 mac 逐处改了。
- 第 360 行「主界面改高没有 mac 的高度动画」：现在逐帧挪窗口，变高 0.18 秒、变矮 0.14 秒，换面交叉淡变。
- 第 380 行「欢迎引导第二屏仍是「它住在托盘里」」：引导换成 mac 的两屏。

**改**：

- 第 30–31 行：「Windows 这几处没做「从小放到大」，`Motion.cs`；全 App 放不放大还等用户一句话…」这两句去掉（设置的演示整个删了，归 settings 块；真面板两边现在都只淡入）。
- 第 71 行（没有「菜单栏」一组）：补一句「设置 › 通用 › 托盘 里有「图标样式」「左键点图标」，同 mac 菜单栏页的后两行」。
- 第 73 行：字不用改。主界面「设置」带橙点时点下去，原来直达同步那一页，现在才真的「同 mac」（普通的设置，去哪看写在悬停说明里）。
- 第 80–81 行：去掉「介绍页没有状态屏的小预览」；「介绍页不现查」改成「状态是打开那一页那一刻查的，没问过的写「用到时系统会问」」。
- 第 105 行：引导两屏照 mac；不列功能和插件，也不提「它住在托盘里」。
- 第 194 行：「从任务栏那边滑进来」→「在原地淡入」（mac 2026-12-21 起面板也不滑了）。
- 第 197 行：左键开主界面，能在设置里改成弹菜单（同 mac）。
- 第 232 行：「选中放大到 1.04 和长成整屏是 Windows 版「不做从小放到大」的例外」那一句去掉。
- 第 255 行：「托盘的状态子菜单只有标题，本来就不画图标」→「前面画这个状态的表情；表情包里的画系统的样子（mac 是包里的缩略图）」。
- 第 355 行：子页改名「托盘」，「图标样式」有了；只剩「在菜单栏显示图标」没有（托盘图标归系统管）。
- 第 356 行：五个 → 六个（加常用 `pref:HomeFavorites`）；「左键点图标」「图标样式」和 mac 互认。
- 第 464 行：去掉「状态屏各状态前面是状态屏的符号、不是它的表情（GDI 画字只有单色）」。
- 第 469 行：粘贴队列的数字角标画在剪影或应用图标上（看「图标样式」）。
- 第 490 行：去掉括号里「mac 还有图标块 0.85 → 1 的 pop，没做」（做了，`ClipRowView.PopIcon`）。
- 第 507 行：「钉上不从 1.04 弹回」→「钉上时只有窗口里的图从 1.04 收回来，窗口的边和阴影不动、不回弹；关掉直接没（mac 缩到 0.92 淡出）」。

**加**：

- **从小放大没照做的几处**：转好的 GIF 卡、Ctrl+Y 放大预览（都是真窗口，逐帧改大小跟不上）。截图工具栏、样式托盘收起时当场没（mac 淡出 0.10 秒）——合并后挂上了就不写这一句。
- **介绍页的图**：桌面底边一条任务栏（mac 顶上一条菜单栏），键帽写 Ctrl，提醒是没有刘海的画法，窗口的按钮在右上角，窗口很窄时图整个缩小；窗口切换器单独一张（mac 没有）。
- **主界面**：常用的名字先缩到 0.85 再看要不要折行（mac 先看原大小）；直接打字时大写、按着 Shift 打的符号直接填进启动器，不经过输入法（mac 把那一下按键原样交过去）。
- **托盘图标**：右下角的角标多「录制中」一档（mac 录制中另有一个菜单栏图标）；高亮那一行的图标不变白（系统菜单画的）。
  主动做完一件事时不「弹一下」：托盘图标只能用 `NIM_MODIFY` 整张换，画不出自己那一格。长任务时也不忽明忽暗（mac 1 ↔ 0.45、1.2 秒一来回）：要用定时器轮换几张图，没做，进行中的提示上看得见。
- **右键菜单**：便签正文多一项「粘贴为纯文本」（mac 只有快捷键）；删除一律危险色（mac 用系统菜单的那几份不染）；图片那份的「宽度」是一行点不了的灰字（mac 是系统的分节标题）。
- **引导的 ✓**：按了什么都没盖上来时 0.8 秒后自己弹（mac 一直等到窗口重新拿到键盘）。

## 7. 细节核对表（规格逐条 → 代码在哪 / 为什么不一样）

行号是本分支最后一个提交的。
`HL` = `KittyTools.Core/HomeLayout.cs`，`TL` = `KittyTools.Core/TrayMenuLayout.cs`，`PC` = `KittyTools.Core/PluginCatalog.cs`，`HP` = `Shell/HomePanel.cs`，`HT` = `Shell/HomeTiles.cs`，
`TR` = `Shell/Tray.cs`，`TM` = `Shell/TrayMenu.cs`，`MB` = `Shell/MenuBitmaps.cs`，`MO` = `Shell/Motion.cs`，
`SH` = `Settings/SettingsWindow.Home.cs`，`SO` = `Settings/SettingsWindow.Onboarding.cs`，`SP` = `Settings/SettingsWindow.Plugins.cs`，`PP` = `Settings/PluginPicture.cs`。

### E1 主界面分主次

| 规格 | 代码 | 对没对上 |
|---|---|---|
| 从上到下：常用一排、小字几组、全藏光那一块、关着的功能、底栏 | `HP:451` | 同；安全输入那行橙字只在 macOS |
| 最多 5 个；一格 92 × 86；内容 468、面板 488 | `HL:76`、`HL:79`、`HL:127` | 同 |
| 名字第二行 13 | `HL:83` | 16：Windows 的字大一号，一行 16 |
| 快捷键那行 14；整排都没有就不留 | `HL:86`、`HP:510` | 同 |
| 内缩 10、上下 8、小字一行 28（高亮 24）、常用下 6、组间 2、小字左右 8 | `HL:96`、`HL:101`、`HL:105`、`HL:109` | 同 |
| 小方块 10、离边 6、圆角 ×0.225、让出 18；不分组时没有、顶到左边 | `HL:112`、`HP:533`、`HL:405` | 同 |
| 全藏光 64、关着的 26、底栏 36 | `HL:117`、`HL:121` | 同 |
| 高怎么算 | `HL:508`、`HL:502`、`HL:485` | 同（`HomeLayoutTests`） |
| 一项的宽、怎么折行 | `HL:408`、`HL:416` | 同；字宽现量（`HP:440`） |
| 常用平均铺开、格子居中 | `HP:504` | 同 |
| 色块 40 顶 9、名字上 6、快捷键上 1 | `HP:561` | 同；快捷键 12 号 medium，没有圆体（Segoe UI 没有圆体，全 App 一样） |
| 名字先缩到 0.85，有一个放不下整排折两行、居中、顶对齐 | `HL:496`、`HP:579`、`HP:593` | 按缩到 0.85 以后算（§2 第 20 条） |
| 「新」的圆点在名字前、间距 3 | `HP:650` | 同 |
| 小字一行、截断、没有图标和快捷键 | `HP:632` | 同 |
| 组名不写、读屏念；方块取第一项的颜色 | `HP:525`、`Shell/Ui/SpokenGroup.cs:12` | 同 |
| 组的先后；片段在「记录与提醒」；不归功能的归「命令」 | `HL:142`、`HL:164` | 同；「停止粘贴队列」也归「截图与录制」（`HT:63`） |
| 不分组：并成一整片，没挪过的跟在它那组最后一个后面 | `HL:265` | 同（`HomeLayoutTests`） |
| 不列的 | `HL:150` | 同；转文字、菜单栏收纳的几项 Windows 没有 |
| 有才有的：暂停录制、钉图两项、停止粘贴队列 | `HL:159`、`HT:56`、`HT:63` | 同 |
| ←→ Tab 挨个走、回绕；↑↓ 落在横向最近的 | `HL:532`、`HP:1140` | 同 |
| 选中块在大格子和小字之间滑，连发不动画 | `HP:1012`、`HP:1046`、`HP:1142` | 同；圆角 8 / 4 |
| 悬停铺底 0.10 秒、按下 0.97；选中的那格悬停不再叠一层 | `HP:796`、`HP:672`、`HP:1021` | 同；过渡是系统按钮自带的约 0.08 秒（§2 第 20 条） |
| Enter、空格、Esc、Ctrl+W、Ctrl+,、Ctrl+Q；打字交给启动器 | `HP:1088`、`HP:1109`、`HP:1201` | 同（mac 是 ⌘）；那一下键按扫描码再发一遍（§2 第 22 条） |
| 右键一项；满了灰着；钉图那两项只有「编辑主界面…」 | `HP:713` | 同 |
| 悬停提示 = 全称 + 快捷键；读屏名、快捷键、已选中 | `HP:697` | 同；「已选中」是按钮拿着焦点，讲述人自己念 |
| 开着时录屏 / 钉图变了重排、选中留着 | `HP:1079`、`HP:782` | 同；改高 0.18 / 0.14 秒（`HP:308`），换面交叉淡变（`HP:351`） |
| 全藏光用默认排法判断；一颗 14 号文字按钮 | `HT:74`、`HP:748` | 同 |
| 英文短说法 Translate & Replace，读屏用全称 | `HL:26`、`HT:124` | 同 |

### E2 「常用」只存一份

| 规格 | 代码 | 对没对上 |
|---|---|---|
| 默认那五个；空 = 一个都没有 | `HL:134`、`App/Settings.Calm.cs:11` | 同 |
| 不认识的、重复的、藏掉的不算，最多 5 个；功能关着的留着 | `HL:185` | 同 |
| 哪些能放进来 | `HL:178` | 同 |
| 放进 / 移出；满了先挤掉看不见的 | `HL:192`、`HL:216` | 同 |
| 放进去的顺带不再藏着 | `HT:85` | 同 |
| 升级时换一次：前五个看得见的 | `HL:223`、`App/Settings.cs:1037` | 做法不同：版本号只走一次，不另存标记 |
| 导出、同步按长文字收 | `KittyTools.Core/Sync/SettingsSyncMap.cs:343`、`HL:131` | 同；最多认 400 个编号 |
| 刘海岛自己那份排法删掉 | — | Windows 没有那一张 |

### E3 设置 › 通用 › 托盘

| 规格 | 代码 | 对没对上 |
|---|---|---|
| 页头「全部显示 / 藏了 N 个」 | `SH:34`、`HL:396` | 同 |
| 两组：图标样式；左键点图标、按功能分组 | `SH:36`、`SH:51` | 同；没有「在菜单栏显示图标」（托盘图标归系统管） |
| 常用一组 + ⓘ；没有常用时 ⓘ 挂在第一组上 | `SH:72` | 同；「刘海岛和右键菜单」写成「托盘的右键菜单」，多一句「Alt + 上下箭头或右键」（Windows 的列表能用键盘挪） |
| 其余一组一节，不分组时「其他」 | `SH:84` | 同 |
| 「添加命令…」四组分节 | `SH:339` | 同；分节标题是点不了的小字行（系统菜单没有分节标题） |
| 恢复默认管哪几样 | `Settings/SettingsWindow.Subpages.cs:134` | 六样（mac 七样，少「在菜单栏显示图标」） |
| 一行：24 色块、名字、关着时那句小字 | `SH:126`、`SH:163` | 同 |
| 图钉：什么时候有、实心 / 空心、满了灰着、三句提示 | `SH:134`、`SH:222`、`SH:249` | 同；灰着的提示挂在外面那层上（停用的按钮自己不出提示） |
| 行尾：开关 / 「打开…」「添加…」/ 什么都没有 | `SH:139`、`SH:163` | 同 |
| 上移、下移、拖动 | `SH:212` | 同 |
| 存先后：常用、不分组、分组三种 | `SH:106`、`HL:315`、`HL:304` | 同（`HomeLayoutTests`） |
| 搜得到 | `KittyTools.Core/SettingsIndex.cs:455` | 同，另加「托盘」这类说法 |

### E4 左键点图标

| 规格 | 代码 | 对没对上 |
|---|---|---|
| 默认开主界面；跟着导出、同步 | `App/Settings.Calm.cs:14`、`KittyTools.Core/Sync/SettingsSyncMap.cs:138` | 同，和 mac 互认 |
| 偏好关着、主界面一格都没有：弹右键那份 | `TR:357` | 同；再点一下是收起（§2 第 5 条） |
| 状态屏里：弹菜单 | `TR:329` | 不一样，早就这样：直接退出（键盘被拦着，菜单里的截图这些用不了） |
| 快捷键、启动器、再打开一次照旧开主界面 | `HP:183` | 同 |
| 那一行：两张小图、左边那句跟着换、ⓘ | `SH:53`、`SH:276` | 同；小图里菜单栏换成底边的任务栏、面板从下往上 |
| 登记和搜索词 | `KittyTools.Core/SettingsIndex.cs:452` | 同（`UsersWordsFindTheTrayRows`） |

### E5 右键菜单

| 规格 | 代码 | 对没对上 |
|---|---|---|
| 更新那一项和说明 | `TM:375`、`TM:540` | 说明是单独一行灰字（系统菜单没有副标题）；换不了时写短的原因，整句在主界面底栏和关于页 |
| 正在进行的 | `TL:99` | 同；停止录屏那一项带时长（mac 没有，一直留着） |
| 第二组 = 常用；第一组里有的不再列；没有常用时不多一道分隔线 | `TL:123` | 同（`PlanV29HomeTests` 四条） |
| 每一族一行、子菜单、复制即译 | `TL:128`、`TM:347` | 同 |
| 暂停记录、停用快捷键、设置、关于、更新、退出 | `TM:509`、`TM:709` | 同；停用快捷键认的是最后一个外面的程序（点托盘时前台已经是任务栏了） |
| 状态屏每个状态前面是它的表情 | `TM:638`、`StatusScreen/StatusEmoji.cs:149` | 同；表情包里的画系统的样子 |
| 高亮时图标变白、菜单顶不插进菜单栏 | — | 只在 macOS |

### E6 托盘图标

| 规格 | 代码 | 对没对上 |
|---|---|---|
| 单色（默认）/ 彩色，换了当场生效 | `App/Settings.Calm.cs:17`、`TR:106`、`SH:39` | 同，和 mac 互认 |
| 单色：角色剪影，跟着深浅反色 | `Shell/TrayGlyph.cs:17`、`Shell/TrayGlyph.cs:35` | 跟任务栏的深浅（§2 第 6 条）；剪影的几何和 mac 同一份 |
| 彩色：App 图标的主体 | `TR:252` | 整个应用图标（Windows 的应用图标就是带底的那张） |
| 那一行的两张小图；登记 | `SH:256`、`SH:327`、`KittyTools.Core/SettingsIndex.cs:451` | 同；画的是任务栏右下角 |
| 右上角「有新版本」 | `MB:140` | 同 |
| 右下角只露一个 | `TR:55`、`MB:16` | 没有小锁；多「录制中」一档（红点） |

### E7 第一次打开

| 规格 | 代码 | 对没对上 |
|---|---|---|
| 580 宽、至少 520 高、奶油底、一个主按钮 | `SO:33`、`SO:81` | 同，窗口拉矮了跟着变（`SO:322`）；主按钮最窄 192（mac 160 起） |
| 标题 28 粗、大键帽、猫趴在上面 | `SO:355`、`SO:396`、`Settings/BigKey.cs:15` | 同；没有圆体 |
| 大键帽 28 号、最小 72 × 72、圆角 16、底下厚 3 | `Settings/BigKey.cs:15`、`Settings/BigKey.cs:45` | 同 |
| 请他按哪个：剪贴板 → 启动器 → 截图 | `KittyTools.Core/OnboardingRules.cs:13`、`SO:349` | 同（`AsksForOneKey`） |
| 按之前、按过之后的两句，✓ 弹出来，猫点头 | `SO:396`、`SO:386` | 同；「App」写成「程序」 |
| 第二屏列哪七个；关着的、没设键的不列 | `SO:26`、`SO:447` | 同 |
| 白卡圆角 10、左右 36、离标题 18 | `SO:35`、`SO:447` | 圆角 8（全 App 的卡片都是 8），别的同 |
| 一行：24 色块、名字、橙字原因、✓ 在键帽左边、至少高 40；行间发丝线从 46 起 | `SO:530`、`SO:447` | 同 |
| 64 宽的猫趴在右上角 | `SO:447` | 同 |
| 一行都列不出时的两句 | `SO:476` | 同；「菜单栏图标」→「托盘图标」 |
| 登录时自动打开：默认勾、动过才照它改 | `SO:330`、`KittyTools.Core/OnboardingRules.cs:22` | 同（`ChangesAutostartOnlyWhenTouched`） |
| ✓ 等引导重新拿到键盘才弹 | `SO:371`、`SO:386` | 同，多 0.8 秒兜底（§2 第 12 条） |
| 换屏左右滑、带淡 | `SO:81` | 同 |
| 没走完下次接着开；走完停在通用 | `KittyTools.Core/OnboardingRules.cs:16`、`App/Settings.Calm.cs:23`、`SO:110` | 同（`ResumesWhereItStopped`） |
| 重看：从第一屏、✓ 清空、勾选框照现在 | `SO:61`、`Settings/SettingsWindow.cs:5395` | 同 |
| 不要授权、不列功能和插件 | `SO:396` | 同 |

### E8 剪贴板里现有的那一条

| 规格 | 代码 | 对没对上 |
|---|---|---|
| 只在新装第一次开引导时；接着开的不做 | `Shell/ShellRuntime.cs:1141` | 同 |
| 走平时那条路，过滤都在 | `Clipboard/ClipboardService.cs:119` | 同；来源写空、不触发复制即译 |
| 不被后面的「起监听」冲掉 | `Clipboard/ClipboardService.cs:119` | Windows 是系统来通知的，没有这个坑；换成把「自己写的那一次」拨开 |
| 每次读都要问的不读 | — | 只在 macOS |

### E9 插件介绍页

| 规格 | 代码 | 对没对上 |
|---|---|---|
| 页头、图、「还没添加 / 已添加」那一行 | `SP:179` | 同；「菜单栏」→「托盘」 |
| 前两条能做什么 + 一句怎么用，不写小标题 | `SP:179`、`PC:46`、`PC:91` | 同（`PluginCatalogTests`） |
| 设了键的动作最多 4 个 | `SP:242` | 同 |
| 窗口布局的橙字 | — | 归 windows 块（§3） |
| 要的授权：没有就没有这一组 | `SP:255` | 只有睡眠关蓝牙；没问过的写「用到时系统会问」（§2 第 14 条） |
| 「更多」：第三条、剩下的动作、后台、同步 | `SP:292`、`SP:328`、`PC:105`、`PC:127` | 同；读屏念「已展开 / 已折叠」，mac 的箭头转 90°，这里换字形 |
| 添加完去它的设置页、移除后回来描一圈 | `SP:169`、`SP:360` | 同 |

### E10 介绍页的图

| 规格 | 代码 | 对没对上 |
|---|---|---|
| 高 168、圆角 6、桌面 + 一条 6 高的栏 | `PP:21`、`PP:24`、`PP:65` | 栏在底边（任务栏） |
| 不带要翻译的字、不动、读屏跳过 | `PP:30` | 同 |
| 片段、便签 | `PP:84`、`PP:102` | 同 |
| 提醒 | `PP:140` | 用没有刘海的那种画法 |
| 状态屏 | `PP:175` | 同 |
| 保持唤醒、睡眠关蓝牙 | `PP:205`、`PP:237` | 同 |
| 资源管理器右键 | `PP:254`、`PP:276` | 第一行是猫剪影（菜单里就是它） |
| 窗口布局 | `PP:315`、`PP:318` | 窗口的三颗按钮在右上角 |
| 窗口切换器 | `PP:342` | mac 没有这一张（§2 第 13 条） |
| 平滑滚动 | `PP:383` | 同 |
| App 快捷键 | `PP:414`、`PP:439` | 大键帽写 Ctrl；左边的线短一点（34 + 0–24），给右边「Ctrl+N」让地方 |

### E11、E12 颜色、层级

| 规格 | 代码 | 对没对上 |
|---|---|---|
| 颜色只在一处定 | `Shell/Theme.cs:115`、`Settings/SettingsWindow.cs:6147`、`Settings/SettingsWindow.cs:6189` | 同 |
| 要当心的（下载来的脚本）用橙 | `Shell/Theme.cs:148`、`Launcher/LauncherPanel.xaml.cs:1167` | 同 |
| 启动器的动作跟着功能 | `Launcher/LauncherActions.cs:261` | 同 |
| 黄、橙块上的符号是黑 0.85 | `Shell/Theme.cs:153` | 同（底子已做） |
| 自己的文件框在面板上面 | `Shell/HiddenWindow.cs:49`、`Shell/HiddenWindow.cs:82` | 做法不同：主人窗口置顶，它的文件框跟着置顶；归便签窗口的改归它（§2 第 19 条） |

### E13 从小放大

| 规格 | 代码 | 对没对上 |
|---|---|---|
| 菜单 0.92，锚在触发它的那个角 | `Clipboard/ClipPalette.cs:190` | 同 |
| 筛选标签 0.85，左；拿掉时从右往左收拢 | `Shell/Ui/SearchLine.cs:270`、`Shell/Ui/SearchLine.cs:190` | 同 |
| 星 0.4；左边的字让开 / 合拢 | `Clipboard/ClipRowView.cs:211` | 同 |
| 新条目的图标 0.85 | `Clipboard/ClipRowView.cs:208` | 同 |
| 数字键帽 0.9，每行错 15 毫秒 | `Clipboard/ClipRowView.cs:182`、`Launcher/LauncherRowView.cs:232` | 同 |
| 复制即译 0.85、「翻译 ↩」0.6 靠右 | `Translate/TranslateWindow.cs:980`、`Translate/TranslateWindow.cs:1287` | 同，边缩边让 |
| 翻译历史的星从 0 | `Translate/TranslateHistoryView.cs:766` | 同 |
| 图标换样子：图钉、星、对勾、勾选圆、搜索框的线头、播放 / 暂停 | `MO:355` | 新字形从 0.6 弹出来（系统的符号替换只在 macOS）；挂了 8 处：启动器的勾选圆、翻译浮窗的图钉和星、翻译卡的拷贝、播放 / 暂停两处、搜索框的线头、便签的图钉。剪贴板的勾选圆、图钉、拷贝和录音来源合并后挂（§3） |
| 「再点一次结束」0.8 | `Shell/HomePanel.Detail.cs:676` | 同 |
| 引导的 ✓ 0.3 | `SO:386` | 同 |
| 截图工具栏 0.94 偏 8、样式托盘 0.9 偏 6，晚 40 毫秒 | `Screenshot/SelectionOverlayWindow.Chrome.cs:476`、`Screenshot/SelectionOverlayWindow.Chrome.cs:486` | 同（`ToolbarGrowsFromTheCornerItHangsOn`） |
| 选中工具的底块 0.6 | `Screenshot/SelectionOverlayWindow.Chrome.cs:545` | 同 |
| 译文卡片、录制条 | `Screenshot/SelectionOverlayWindow.TranslationCard.cs:165`、`Screenshot/SelectionOverlayWindow.Chrome.cs:837` | 同 |
| 手柄、放大镜 | — | 归 shot 块（已照 mac 做） |
| 角标 0.4 | `Screenshot/ScreenshotCard.cs:987`、`Screenshot/ClotheslineCard.cs:458` | 同 |
| 钉图 1.04 | `Screenshot/PinWindow.cs:218` | 只缩里面的图、不回弹（§2 第 17 条） |
| GIF 卡、放大预览 | — | 没做（§2 第 17 条） |
| 晾衣绳那排按钮 0.6；录制红点 0.3、倒数 0.85；便签打开 0.97、纸条 0.3、任务方框 0.85 | `Screenshot/ClotheslineCard.cs:546`、`Recording/HudParts.cs:228`、`Notes/NoteEditor.TaskPop.cs:74` | 原来就有，数没动 |
| 设置里的权限 ✓、强调色圆点、试听喇叭 | — | 归 settings 块的页 |
| 录屏的点按圈 0.5、按键胶囊 0.9 | — | 归 camera 块（`Recording/RecordingEffects.cs`） |
| 减弱动态效果只淡入 0.2 秒 | `MO:220` | 同 |

### E14 右键菜单

| 规格 | 代码 | 对没对上 |
|---|---|---|
| 剪贴板一条 | `Clipboard/ClipboardPanel.xaml.cs:2968` | 同 |
| 启动器一行；勾着几行给整批 | `Launcher/LauncherPanel.xaml.cs:1767` | 同 |
| 便签屏幕边缘那份带家族色图标；一张标签没有 | `Notes/NoteDeckWindows.cs:129`、`Notes/NoteDeckWindows.cs:147` | 同 |
| 全部便签：单条、勾着几条、最近删除 | `Notes/NotesWindow.cs:1752` | 同 |
| 便签正文：方框、图片、别处三份 | `Notes/NoteEditor.Input.cs:549`、`Notes/NoteEditor.Images.cs:331` | 同；多一项「粘贴为纯文本」（§2 第 10 条） |
| 格式四项写着键；打勾、停用的规矩 | `Notes/NoteEditor.Input.cs:593` | 同 |
| 文字颜色：全是同一种才打勾；没选字停用 | `Notes/NoteEditor.Input.cs:627`、`KittyTools.Core/Notes/NoteMarkdown.cs:1164` | 同（`ColorOfSelection`） |
| 钉图写着键 | `Screenshot/PinWindow.cs:1015` | 同 |
| 截图历史 | `Screenshot/ShotHistoryWindow.cs:956` | 同；窗口右边那一列照旧带图标和键 |
| 翻译历史、截图卡、晾衣绳、主界面、设置里的列表 | — | 原来就没有，没动 |
| Ctrl+K、「⋯」「▾」「+」点开的菜单 | — | 不是右键菜单，照旧带图标和键 |
| 删除不染红 | — | Windows 一律危险色（§2 第 10 条） |

### E15、E16、E17

| 规格 | 代码 | 对没对上 |
|---|---|---|
| 只用六档字号；图里大键帽 28 是引导那一枚 | `Shell/Theme.cs:386` | 同；图里的小键帽 10.5（全 App 键帽的字） |
| 单测期望值 | §3「新单测」 | 同；左键的三种情况在 App 层，没有单测（mac 也没有） |
| 不适用的 | — | §1「不跟」 |

## 8. 独立复查（2026-12-23）逐条

清单是共享笔记 `v47-review-calm.md`，编号照它；提交都在 `5e7c56b2` 后面。

| 条目 | 改在哪 |
|---|---|
| 1 从托盘粘贴粘给了任务栏；2 主界面开着按别的快捷键不收；4 录着时托盘的叫法 | `f329611a`，再由 `83fd6187` 收成一处 |
| 3 打字的第一个字母绕过输入法；5 三个图标和旁边那项一样；13 启动器关着时响一声；20 变高直接跳；41 换缩放后托盘图标卡住 | `80f2689f` |
| 8、9、10、11、12（`HomeTiles` 那一半）、14、15、16、17、18、19、21、22；30 里端口页的「已复制」 | `57f04f9d` |
| 24 ①② | `6b79d3ab` |
| 32、33、34、37、39、40、42、43、46、49、50（便签导出、插入图片）、51、54；E2 介绍页的勾；E3 的两处注释 | `b13f7bc7` |
| 单子外三条：「片段」的英文、「检查更新…」再亮一次进度、下载图标 | `b42b709e` |
| 59；E3 写在方案里的 | 这份方案、`reference/mac-0.12/e-calm-ui.md` |

**没改的**

- 归别的块：6、26、27、28、29 和 12 的启动器那一半（launch）；23、47、48（clip）；25（shot）；31、35、45 和 E2 睡眠关蓝牙那一行（settings）；36、38（windows）；44（别的分支已经改好）；52、53（camera）。
- 等合并后接：5 里 `SettingsWindow.Subpages.cs` 写死的那个图标、24 ③、30 其余几处、50 的截图「另存为」（写法在 §3）；57、E4（主会话的合并笔记里有）。
- 7：长任务时忽明忽暗不做（主会话定的），和「弹一下」一起写进给 `MAC-DIFF.md` 的那一条（§6）。
- E1：主会话已经记进合并笔记；这里的 §3 也按各块现在的提交重写了一遍。
- 55、56、58：清单自己写明查过不用改。

**和清单说的不一样的两处**

- 51：用键盘叫菜单时本来就会清掉上一次右键的位置。漏的是「按了右键、菜单却没出来」的那一次，现在也清。
- 54：那排按钮的缩放本来就绕正中（`Motion.Zoom` 自己设中心），前面写右上角的那一行不起作用。删掉了，画面不变。
