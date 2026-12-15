# Kitty Tools Windows 版：第四十六版方案（日志：每个动作一行，设置里能看、能导出）

2026-12-15，**拍板页，等用户拍板；拍板之前别动**。

起因：有用户在 mac 0.10.5 截图不出工具栏，日志里查不到任何东西（截图框选那一路一行日志都没有，只能让用户跑 `log show`）。
用户 2026-12-14 要求「所有的操作都加一个日志」「设置里能看、能导出」「像业界标准的产品一样可以随时排查得到」。
mac 的拍板页 https://claude.ai/artifact/JMykYdao98ReAbAQLPcqze 用户「全部按推荐」（A1–E3），其中 **E3 = Windows 之后另起一版 PLAN 跟上查看、导出和覆盖面**，就是这一页。

- 对照的 mac：本机分支 `claude/logging` 五个提交（**还没推、没并进 macos**）——`c9ad87b9` 底座、`37912b21` 外壳 / 截图 / 录制、`8598600b` 剪贴板 / 翻译 / 启动器 / 启动台、
  `e3de61a8` 便签同步 / 更新 / 提醒 / 状态屏 / 插件、`4329292c` 查看窗口 / 诊断包 / 反馈。规矩在 mac-native §9，五批摘要在 `macos/PLAN.md` §10「日志」。
  要照做的（格式、上限、诊断包里有什么、设置改动怎么写、单测怎么扫）这一页都写全了，**不拷 mac 代码进 `reference/`**；mac 推上去之后看
  `origin/macos` 的 `macos/KittyTools/App/{Log,LogFile,AppDelegate+Logging,Diagnostics}.swift`、`Shell/LogWindow.swift`、`KittyToolsTests/LogTests.swift`。
- Windows 基线：`windows` = `a90b2f0c`（0.6.0 打好包、没发布，真机反馈在修）。路径相对 `windows/`。
- 拍板：§3 的 L1–L11（外加 L9b）每条都有推荐；回「全部按推荐」或者逐条改。

## 1. 现状（`windows` = `a90b2f0c`）

### 1.1 写法

- `KittyTools/App/Log.cs`：`%LOCALAPPDATA%\KittyTools\logs\kitty-yyyyMMdd.log`（Dev `KittyTools.Dev`，自检 `.Probe.<名字>`），一行
  `2026-12-15 10:01:02.345 [INFO] screenshot.begin mode=region screens=2 capture=38ms …`。
- 三个方法 `Info` / `Warn` / `Error`（另有 `Error(msg, ex)` = 消息 + 异常类型 + HResult）。**没有按功能分频道**：话的第一个词（`screenshot.`、`clipboard.`）是事实上的功能名。
- 调用方线程上同步写，一个锁、常驻的 `StreamWriter`（AutoFlush，闪退不丢；`FileShare.ReadWrite | Delete` 开着，REVIEW R50）。跨天换文件、顺手删 7 天前的。
  **没有总量上限、没有单日上限**（哪里在循环里记日志，盘会一直涨）。只写这一个文件，不写事件日志。
- `KittyTools/App/CrashLog.cs`：托管异常的三个入口（XAML、AppDomain、TaskScheduler）写 `logs\crash-yyyyMMdd-HHmmss.log`（时间、stage、版本、系统、异常、调用栈，
  **最后一行 `message:` 是异常原话，可能带路径和用户的字**）；下次启动有新的、而且真让进程退了的（`CrashLogText.EndedProcess`），晚 8 秒问「上次意外退出了」+「反馈」
  （资源管理器里选中那份记录 + 开预填好的 GitHub 新建问题页；更新走 GitCode 的换成「拷贝崩溃信息」）。
  **原生崩溃接不到**：AOT 下的 fail-fast、互操作里的访问违例、栈溢出直接被系统结束，不写 crash 记录、下次也不问。

### 1.2 覆盖面

全 App 1167 行日志（mac 改造前是 114 行），Info 532 / Warn 522 / Error 113；约 130 个不同的前缀，其中约 120 行是只在自检开关下跑的探针（`ui-snapshots`、`memprobe`、`*-probe`……）。
**没有一个功能目录是零行**：

| 目录 | .cs | 代码行 | 日志 | Info | Warn | Error |
|---|---:|---:|---:|---:|---:|---:|
| App（含探针） | 54 | 13454 | 186 | 103 | 63 | 20 |
| Shell | 52 | 18670 | 164 | 95 | 57 | 12 |
| Recording | 35 | 10111 | 179 | 82 | 88 | 9 |
| Screenshot | 36 | 24146 | 153 | 68 | 60 | 25 |
| Launcher | 34 | 13264 | 92 | 23 | 66 | 3 |
| Clipboard | 24 | 13621 | 84 | 34 | 38 | 12 |
| Notes | 23 | 14984 | 57 | 12 | 40 | 5 |
| Settings | 36 | 22940 | 46 | 20 | 14 | 12 |
| StatusScreen | 7 | 4500 | 43 | 15 | 25 | 3 |
| Storage | 11 | 4954 | 38 | 18 | 14 | 6 |
| Translate | 22 | 9318 | 31 | 13 | 15 | 3 |
| ExplorerMenu | 6 | 2469 | 30 | 10 | 18 | 2 |
| Reminders | 7 | 2556 | 17 | 8 | 8 | 1 |
| AppShortcuts | 3 | 2449 | 15 | 11 | 4 | 0 |
| SmoothScroll | 3 | 1359 | 10 | 4 | 6 | 0 |
| KeepAwake | 1 | 471 | 8 | 6 | 2 | 0 |
| BluetoothSnooze | 1 | 306 | 8 | 6 | 2 | 0 |
| 根目录（App.xaml.cs） | | | 6 | 4 | 2 | 0 |

但大半是「没做成」才写的（`*-failed` 一类），**用户的动作很多没记**。对着 mac 第 2–4 批的清单逐项看：

| 哪一块 | 已经记的 | 缺的（mac 记了） |
|---|---|---|
| 外壳 | `app.start`（光秃秃一个词）、`app.end-session` / `exit`、`overlay.show kind= / hide`、`settings.show / closed`、`tray.state`、更新、单实例 | 启动环境（版本、系统、架构、界面语言、开着的功能、屏幕和缩放）；**按了哪个快捷键**（`ShellRuntime.OnHotKey` 不记）、重新注册的汇总（只记注册失败的）；托盘菜单点了哪项；锁屏 / 解锁、睡眠 / 醒来、接拔屏幕只在各功能自己的副作用里出现（`clipboard.cleared-on-lock`、`screenshot.displays-changed`），外壳不记；**设置改动不记**（只记几处迁移）；**提示一条都不记**（`NoticeHost.Show` 465 处调用，全 App 的成败差不多都从这里告诉用户） |
| 截图 | `screenshot.begin`、`overlays-built`、`overlay-shown`、拷贝、各种出错、长截图每一步、钉图、截图历史、晾衣绳 | **选区确定**（多大、第几块屏）、**工具栏每次露出来 / 挪了**（在下面 / 上面 / 选区里 / 拖过、矩形、出没出屏幕）——就是 mac 那次查不到的那一行；按 H 藏起；**框选怎么结束的**（取消 / 拷贝 / 保存 / 钉 / 识字 / 翻译 / 录屏 / 长截图）；保存成功（只记失败）、快速保存 |
| 录制 | `record.begin gif=`、暂停 / 继续 / 中断 / 恢复、存好、转 GIF、录音 | 开始时的准备（区域种类、几路声音、点按、按键、倒数）；结束的原因和时长、多大；`record.saved` / `audio.saved` 记了**文件名**（要去掉） |
| 剪贴板、片段 | `clipboard.record kind= count=`、各种没记的原因（`skip-*`）、`paste.sent ok= ms`、置顶、片段展开 | 记一条时的来源程序（exe 名）、带不带格式、新的还是挪到最前；粘贴了几条、各是什么、纯文本没有、贴给谁 |
| 翻译 | `translate.show / hide`、取选中的字、`use-free`、`replace-next` | **每次翻译一行**（字数、语言方向、几个服务、折叠几个、查词）、**每个服务一行**（缓存 / 多少毫秒 / 没成的种类和状态码） |
| 启动器 | 应用目录、浏览器、文件搜索每次（`files.search source= ms hits`）、脚本、汇率、回收站 | **每次执行一行**（哪一类、第几条、共几条、打了几个字、带不带命令前缀） |
| 便签 | 快速记一条露出、那叠叫出、导入导出、备份、恢复、同步、清理 | 新建 / 归档 / 删 / 清空最近删除（条数） |
| 提醒、状态屏、插件 | 提醒新加 / 到点 / 撤销 / 无人值守；状态屏进出、拦截；资源管理器右键每次（`explorer.run`）、保持唤醒、睡眠关蓝牙、平滑滚动、App 快捷键 | 提醒的推迟、知道了、稍后（没看到）；其余基本齐 |

### 1.3 内容红线现状

`windows/AGENTS.md` 红线已有「日志和错误信息里不出现剪贴板内容、原文、译文、URL、请求头、密钥」，每批自查清单第 6 条人工看；**没有单测守**。
多语言漏网检查（`L10nTests`）已经跳过 `Log.Info / Warn / Error` 那条语句，日志的话不要求翻译。扫了一遍，自检探针之外**现在就违规的 7 处**：

| 位置 | 记了什么 | 为什么不行 |
|---|---|---|
| `App.xaml.cs:18` `xaml.unhandled " + e.Message` | 异常原话 | 可能带路径、用户的字 |
| `Shell/HiddenWindow.cs:103` `wndproc.exception {ex}` | 整个异常（原话 + 调用栈） | 同上 |
| `Storage/BackupRunner.cs:99` `backup.failed … {ex.Message}` | IO 异常原话 | 带完整路径（里面有用户名） |
| `Storage/BackupRunner.cs:94` `backup.made {文件名}` | 备份文件名 | 文件名（mac 第 1 批去掉了） |
| `Recording/RecordingHost.cs:470` `record.saved {文件名}`、`Recording/AudioHost.cs:419` `audio.saved {文件名}` | 录屏 / 录音文件名 | 同上 |
| `Shell/ShellRuntime.cs:702` `media.check {文件名}` | 文件名 | 同上 |

另外 `Recording/SyncProbe.cs`（音画同步自检）用的前缀也叫 `sync.`，和便签同步撞名。

### 1.4 查看、导出、反馈现状

- 设置 › 关于 品牌区一排链接：打开发布页 / 重看欢迎引导 / **反馈问题**（开 GitHub 新建问题页，预填 `FeedbackInfo.Environment()` 那五行：版本、架构、Release / Dev、系统、语言、功能、插件）/ 拷贝环境信息。
- 设置 › 通用 ›「高级」里的「数据目录」能在资源管理器里打开（日志在里面的 `logs\`）。
- `crash-*.log` **从来不删**（`Log` 只清 `kitty-*.log`，`CrashLog` 不清）。设置搜索「日志」已经落到关于页（`SettingsWindow.cs:203`，现在指的是「更新日志」）。
- **没有查看日志的地方、没有导出**。REVIEW「0.6.0 真机反馈」那次是用户把 `logs\` 整个拷给审查方看的（查出了 `crash.recorded task` × 37 的误报，`7005ea90`）。

## 2. mac 怎么做的（`claude/logging`）

| | mac |
|---|---|
| 写法 | `Log.<频道>.info / warning / error("…")`，频道按功能分（`Feature` 的 rawValue 一个一条，外壳 `app` / `hotkeys` / `storage` / `sync` / `update` / `links`，刘海岛 `island`）；同时写系统日志和自己的文件 |
| 文件 | `~/Library/Logs/<产品名>/<日期>.log`，一行「`2026-12-14 14:02:11.204<Tab>I<Tab>screenshot<Tab>选区确定 812×430 pt`」（级别 I / W / E）；换行、Tab 换成空格 |
| 上限 | 留 7 天；整个目录超 50 MB 先删日期比今天晚的（系统时钟调到过未来时写的）、再删最旧的，今天的不删；一天写满 20 MB 记一句后当天不再写 |
| 写的时机 | 调用方线程同步追加一行（闪退不丢），后台线程也能调（`Mutex`）；只有正常启动的 App 写（识字子进程、单测宿主不写） |
| 记什么 | 每个用户动作、每个后台活、所有出错；高频的（鼠标移动、轮询、每帧、每次按键）只记开始、结束和汇总；平时就全记，不设详细开关 |
| 不记什么 | 剪贴板内容、原文译文、搜索词、便签正文、片段、文件名和路径、窗口标题、网址、请求头、密钥、设备或人的名字；别的 App 记 bundle id；错误只记 `Log.reason`（域和代码） |
| 外壳 | 启动一行环境 + 每块屏 + 三项授权；睡眠 / 醒来 / 锁屏 / 解锁 / 屏幕变化；设置改动按注册过默认值的键逐个比（开关 on / off、数字、短选项照写，自己写的字 `<text>`，列表 `<changed>`）；快捷键；每块浮层开关；**刘海岛每条提示记格式串**（插进去的名字是 `%@`） |
| 查看 | 设置 › 关于品牌区第二排「查看日志」「导出诊断包…」；启动器「查看日志」「导出诊断包」（不进菜单栏菜单）；一扇普通窗口：日期、功能、只看问题、搜索，W 橙 E 红，今天那份每秒接着读，选中拷贝，一天最多读后 2 万行 |
| 诊断包 | 桌面上「Kitty Tools 诊断 日期 时分.zip」，访达里选中，不上传：`logs/` + `environment.txt`（环境、屏幕、授权、改过的设置）+ `crashes.txt`（最近 7 天最多 5 次闪退的摘要，不带 .ips 原文） |
| 反馈 | 「反馈问题」和闪退后的「反馈」先导出诊断包再开新建问题页，正文多一句「诊断包已存到桌面…拖进来就行」 |
| 守着 | mac-native §9 + `LogTests.sourceLogsCarryNoContent` 扫源码（插值里带 text / url / path / name 这类字眼的要写「日志可记：理由」） |

## 3. 拍板

### L1 一行的格式：和 mac 对齐吗？

- 现状：`2026-12-15 10:01:02.345 [INFO] screenshot.begin mode=region …`。mac：`时刻<Tab>I<Tab>screenshot<Tab>开始框选 …`（话是中文句子）。
- 依据：两边同一个问题对着查时，同一列放同一个词最省事；查看窗口「按功能筛」要有功能那一列；Windows 现有的话是英文事件名 + `键=值`，grep 友好、不用翻，1167 行没理由重写。
- **推荐 A**：文件里改成 mac 的四列——`2026-12-15 10:01:02.345<Tab>I<Tab>screenshot<Tab>screenshot.begin mode=region …`：级别 I / W / E，**功能列用 mac 的频道名**（§4），
  话保持 Windows 现在的英文事件名不动（事件名前缀留着，搜 `screenshot.begin` 照样搜得到）；换行、Tab 换成空格。
  文件名和位置不变（`%LOCALAPPDATA%\KittyTools\logs\kitty-yyyyMMdd.log`）：这是 Windows 程序放日志的惯常位置，HANDTEST / REVIEW 和用户都认这个地方，`crash-*.log` 也在这里；
  诊断包里只看内容，文件名两边不同不碍事。升级前写的旧格式那几天：查看窗口两种都读（旧行按前缀补上功能列）。
- B：格式不动，查看窗口按前缀猜功能。C：话也改成 mac 的中文句子（重写 1167 行，不推荐）。

### L2 功能那一列从哪来：每个调用点写频道，还是按事件名前缀查表？

- 现状：没有频道；前缀就是功能名，但有别名（`shots.` `pin.` `scroll.` `clothesline.` 都是截图，`wgc.` `mp4.` `audio.` 都是录制）。
- 依据：mac 是每个调用点写 `Log.screenshot.info`；Windows 改成那样要动 1167 处，没有新信息。
- **推荐 A**：Core 一张「前缀 → 功能」表（`LogAreas.Of("scroll.begin")` = `screenshot`，初稿 §4），`Log` 写的时候查；**现有调用一个不动**。
  单测扫源码：每个 `Log.Info / Warn / Error` 话的前缀都要在表里（新加前缀忘了登记就红），表里的功能名只能是 §4 那几个。
  第一个参数不是字面量的 5 处（`SettingsWindow.ShotKeys.cs:183`、`SearchIndexStatus.cs:96`、`SelectionReader.cs:33`、`WasaCapture.cs:169`、`SyncFolder.cs:533` 把同步的话透传进来）
  单测要么认得出、要么在那一行写 `// 日志可记：…` 说清楚。`SyncProbe.cs` 的 `sync.` 改成 `avsync.`。
- B：改成显式频道 `Log.Screenshot.Info(…)`（和 mac 写法一样，改 1167 处）。

### L3 存法和上限

- 现状：留 7 天，没有总量、单日上限；只写文件。
- 依据：mac B2；常驻托盘几周不重启，哪处循环里记日志就会把盘写满。
- **推荐**：照 mac——留 7 天；`logs\` 里的 `kitty-*.log` 加起来超过 50 MB 先删日期比今天晚的、再删最旧的，今天的不删；一天写到 20 MB 记一句 `log.full` 后当天不再写。
  删的逻辑挪到 Core 纯函数（`LogRetention.Expired(文件和大小, 今天)`，照 mac `LogFile.expired`）+ 单测；别的名字的文件不认、不删。
  `crash-*.log` 现在从来不删：跟着清，**留 30 天**（闪退少、一份几 KB，多留些对排查有用；不算进 50 MB；诊断包只带最近 7 天的摘要），`crash-seen` 不动。
  写法不变（调用方线程同步写，E1 同 mac）。**不写 Windows 事件日志**：要管理员登记事件源，用户也不会去事件查看器翻；mac 写系统日志是为了照旧能 `log stream`，Windows 没有对应的习惯。

### L4 覆盖面：每个动作一行，只记事件和数字

- 现状：§1.2。
- 依据：mac A1–A3（用户已拍）。
- **推荐**：照 mac——外壳 + 每个功能和插件「每个用户动作一行、每个后台活一行、所有出错都记」；高频的（鼠标移动、剪贴板每次轮询、长截图每帧、拖动的每一步、每次按键）只记开始、结束和汇总；
  平时就全记，不设「详细日志」开关。要补的按 §5 分批，Windows 特有的几处：
  - **启动环境**：`app.start version= arch= build=Release|Dev os=10.0.26100 install=setup|zip ui=zh-CN features=… plugins=… admin=yes|no remote=yes|no`
    （`admin` = 自己是不是以管理员身份运行，影响钩子能不能碰到提权窗口；`remote` = 是不是远程桌面会话，`GetSystemMetrics(SM_REMOTESESSION)`；Windows 没有 mac 那种授权，这两项最常解释「为什么不灵」），
    接一行 `app.screens count=2 #0 main 2560x1440 150% · #1 1920x1080 100%`（显示器名字不记）。
  - **系统事件**：外壳的窗口消息里各记一行原名——`WM_POWERBROADCAST` 睡眠 / 醒来、`WM_WTSSESSION_CHANGE` 锁屏 / 解锁 / 远程连上断开、`WM_DISPLAYCHANGE`（再记一遍 `app.screens`）。
  - **快捷键**：`hotkey.pressed <动作 id>`（`HotKeyActions` 的常量，在 `ShellRuntime.OnHotKey` 一处）；每次重新注册记一行汇总 `hotkey.registered count= failed=`。
  - **设置改动**（`SettingsService.Save`）：按**设置同步对照表**（Core `SettingsSyncMap`，就是 mac「注册过默认值的那些键」的同一批）逐个比，一项一行 `settings.changed <键> = <值>`：
    Shared 组用 mac 的偏好键名和 mac 的写法（两边日志里同一项设置是同一个词），C 组用 Windows 的键名；开关 on / off、数字照写，选项（默认值是非空短串的）的短值（字母数字和 `._-`，最多 32 个）照写，
    别的（自己写的名字、地址、文件夹、列表）记 `<text>` / `<changed>`（同 mac `loggedValue`）。比较是 Core 纯函数 + 单测。
  - **提示**：见 L5。
  - **别的程序**记 exe 名（不带路径，同 mac 记 bundle id）。

### L5 提示（顶部胶囊 / 轻提示）怎么记？

- 现状：`NoticeHost.Show / ShowWithImage / ShowAsk / ShowProgress` 465 处调用，一条都不记。标题是 `T("…")` 出来的 App 自己的字；带 `{0}` 的会插文件名、App 名、条数。
  `params NoticeAction[]` 在最后，加不了 `[CallerFilePath]` 这类调用方信息。
- 依据：mac「刘海岛的每条提示记格式串」——全 App 的成败差不多都从这里告诉用户，一处接上就全有了。
- **推荐 A**：在 `NoticeHost` 里记 `notice.show tone=warning buttons=1 key=上次意外退出了`：`key` 是标题在多语言表里的**中文原句**（中文界面原样、英文界面按表反查），
  带 `{0}` 的按模板认出来记模板（`key=已移到回收站：{0}`，插进去的东西不记），认不出的记 `key=<other>`；正文不记。别的程序推来的（`ShowOutside`）不走这里（`links.*` 已经记了来源）。
  反查是 Core 纯函数（`L10n.SourceOf(显示的字)`）+ 单测（每条带 `{0}` 的模板都能认回来、插进去的字不出现在结果里）；带进度的只记开头一条。
- B：只记语气和按钮数（省掉反查，但看不出是哪条提示）。

### L6 内容红线怎么守？

- 现状：§1.3，只有人工自查。
- 依据：mac E2（规矩 + 单测扫源码）。
- **推荐**：
  - `windows/AGENTS.md` 红线那条扩成 mac §9 的样子：不记剪贴板内容、原文译文、搜索词、便签正文、片段、**文件名和路径、窗口标题**、网址、请求头、密钥、设备或人的名字；
    别的程序记 exe 名；搜索只记几个字、几条结果；错误只记异常类型 + HResult（`Log.Error(msg, ex)` 就是），**不记 `ex.Message`、`ex.ToString()`、`{ex}`**。
  - 加 `KittyTools.Tests/LogContentTests.cs` 扫 `KittyTools\**\*.cs` 里每条 `Log.Info / Warn / Error` 语句（跨行的到「;」为止）：插值洞里出现
    text / query / url / uri / path / title / body / content / string / name / description / message / folder / file 字眼、`.Message`、裸的 `{ex}` / `{e}`，
    或者 `+` 接了这些的，报出来；`.Count`、`.Length`、`GetType().Name`、`HResult`、`nameof(…)` 放行；确实能记的在同一行或上一行写 `// 日志可记：理由`（同 mac 的「日志可记：」）。
    只在自检开关下跑的探针文件（`App\*Probe*.cs`、`UiSnapshotProbe.cs`、`WindowShot.cs`、`AccessibilityAudit.cs`、`VideoFrameDump.cs`……）整文件放行，名单写在测试里、每个写一句为什么。
    单测自己要有一条「扫描器认得出」的用例（喂几行假代码）。
  - §1.3 那 7 处第 1 批改掉（原话 → 类型 + HResult，文件名 → 大小 / 种类）。

### L7 入口放哪？

- 现状：§1.4。
- 依据：mac C1。
- **推荐**：照 mac——设置 › 关于 品牌区链接下面**第二排**「查看日志」「导出诊断包…」（同 mac 的样子：品牌色链接、各带一句提示：
  「每个操作一行：只有发生了什么和数字，不含你的内容」「日志、环境信息和闪退摘要打成一个 zip，存到桌面」）；启动器内置动作「查看日志」「导出诊断包」（`LauncherActions` 的 general 那一节，
  别名带「日志 / logs / 诊断 / diagnostics」）；**托盘菜单不加**（同 mac 不进菜单栏菜单）。设置搜索「日志」本来就落到关于页。英文照 mac 的译文（View Logs / Export Diagnostics…）。

### L8 查看窗口

- 现状：没有。
- 依据：mac C2；用户要「在设置里能看」。
- **推荐 A**：一扇普通窗口（外壳同截图历史窗口 `ShotHistoryWindow`），标题「日志」：
  - 顶上：日期下拉（有日志的日子，最新在前）、功能下拉（「全部功能」+ 这一天出现过的；功能和插件用设置侧栏的页名，外壳几块叫 通用 / 快捷键 / 数据与备份 / 同步 / 应用内更新 / 外部调用 / 顶部胶囊 / 自检）、
    「只看问题」、搜索框（不分大小写，查功能和话）。
  - 中间一行一条：时刻、功能、话；W 橙、E 红（报错的语义色，不是危险色）；没有符合的行时写「没有符合的行」。
  - 今天那份**每秒接着读**（`DispatcherQueueTimer`，用 `FileShare.ReadWrite | Delete` 打开、从上次读到的位置往后读——Log 自己的写句柄开着，`File.ReadAllText` 默认的共享方式会报共享冲突）；
    没选中东西时跟着滚到底。一天最多读最后 2 万行（`// ponytail:` 同 mac，真有人一天写满了再改成按页往前读）。
  - 选中几行 Ctrl+C 或「拷贝」：原样的几行（Tab 隔开）；写剪贴板走 `Paster.WriteText`，再像「拷贝崩溃信息」那样 `MarkOwnWrite` + `RecordOwnText` 记进剪贴板历史（同 mac `record: true`）。底下「在资源管理器中显示」（选中那一天的文件）、「导出诊断包…」。
  - 列表用代码建的虚拟化 `ListView`（不用 `{Binding}`，AOT）；读行、两种格式的解析、筛选是 Core 纯函数（`LogLine.Parse`、`LogView.Filter`）+ 单测。键盘：Tab 走得到每个控件，读屏念「时刻、功能、级别、话」。
- B：不做窗口，「查看日志」只是用记事本打开今天那份 / 打开 `logs\` 文件夹（最省，但没筛选、看不到实时，和 mac 不一样）。

### L9 诊断包

- 现状：没有；反馈全靠用户自己找 `logs\`。
- 依据：mac D1；Windows 上的先例：PowerToys 的「报告错误」（BugReportTool，MIT）也是把日志、设置、事件查看器里的相关条目打成一个 zip 放桌面。
- **推荐**：
  - 一个 zip 存到桌面（`Environment.SpecialFolder.DesktopDirectory`，挪到 OneDrive / D 盘的桌面也对），资源管理器里选中（`NoticeActions.RevealInExplorer`），**不自动上传**。
    名字「Kitty Tools 诊断 2026-12-15 1530.zip」（英文界面照 mac 的译文），同名加「 2」；桌面写不进去就放 `%TEMP%`，照样选中。
    提示：「正在导出诊断包…」→「已导出诊断包」+「在资源管理器中显示」按钮；没成「没能导出诊断包」（原因只给界面，日志记类型 + HResult）。
  - 里面三样：
    - `logs/`：最近 7 天的 `kitty-*.log` 原样（今天那份同样要 `FileShare.ReadWrite | Delete` 打开再拷）。**不带 `crash-*.log`**（最后一行 `message:` 可能有路径和用户的字）和 `crash-seen`。
    - `environment.txt`：`FeedbackInfo.Environment()` 那五行 + 每块屏（序号、主屏、分辨率、缩放）+ Windows 这边的状态（管理员、远程桌面、开机自启、装法、麦克风隐私开关、Windows Search 服务在不在跑）
      + 改过的设置（和默认值不一样的那些，写法同 L4 的设置改动：自己写的字 `<text>`，地址、文件夹、同步服务器一律不出现）。标题写英文（给开发者看的，同 mac）。
    - `crashes.txt`：最近 7 天、最多 5 次闪退的摘要——`CrashLogText.Parse` 出的 stage、异常类型、那一版、调用栈前几帧（同「反馈」预填的那份，不带 message）。
  - 用 `System.IO.Compression.ZipArchive` 直接写 zip（BCL，AOT 能用，`UpdateFlow` 已经在用），不另建临时目录；拷文件、压缩在线程池上做，界面线程只拼两个小文本。
  - 纯函数（包名、设置那几行、crash 摘要那几段）放 Core + 单测；写 zip 的那一下做一个自检开关（同别的 `--*` 自检）在临时目录里真打一个、解开核对三样都在、没有 `crash-*.log`。

**L9b 系统记下的崩溃要不要也放进去？**

- 现状：原生崩溃（§1.1）不写 crash 记录。Windows 错误报告会在「应用程序」事件日志写一条 1000 号「Application Error」（出错模块、异常代码、偏移）——和 mac 的 .ips 是同一类东西。
- **推荐 A**：`crashes.txt` 另列最近 7 天 `KittyTools.exe` 的 1000 号事件：时间、那一版、出错模块和它的版本、异常代码、偏移；**程序路径、模块路径两个字段丢掉**（带用户名）。
  用系统自带的 `wevtutil qe Application /q:"…" /f:xml /rd:true /c:50`（进程外、普通权限能读，不加包）读，XML 只取那几个字段。`--crash-test` 现在抛的是托管异常，加一种原生的（`--crash-test=native`，`Environment.FailFast`），
  核验时造一次看事件长什么样、字段名对不对。启动时的「上次意外退出了」**这一版不跟着认**（要另想认法和误报，另说）。
- B：不做，只放 crash 记录的摘要。

### L10 「反馈问题」和闪退后的「反馈」先导出吗？

- 现状：关于「反馈问题」直接开页面；闪退后「反馈」选中 `crash-*.log` 再开页面；GitCode 那条「拷贝崩溃信息」拷一段字。
- 依据：mac D2：用户点「反馈」的时候就是最需要日志的时候。
- **推荐**：三处都**先导出诊断包**（成没成都接着往下），再开页面 / 拷贝；`FeedbackLink.IssueUrl` / `CrashText` 加一个参数，正文多一句
  「诊断包已存到桌面（资源管理器里选中了），拖进来就行」，闪退那条不再说「完整的崩溃记录在 logs 文件夹」、也不再选中 `crash-*.log`（摘要已经在包里）；单测跟着改。
  「拷贝环境信息」不变。不为普通出错弹提示（mac C3）。

### L11 分工、版本、分支

- **推荐**：**Windows 那边自己写、自己编译、自己验**（窗口、真打 zip、`wevtutil` 的输出、真跨天、20 MB 封顶都要在机器上看），审查方逐批审，审出的写进 `REVIEW.md` 待修。
  **不进 0.6.0**（已经打好包在真机测，日志要动的文件多）；从 `windows` 切 `windows-logging` 分批做，0.6.0 发了之后并回、进下一版（版本号到时候定），更新日志写一条 feat。
  B：审查方在 Mac 上写、不编译（PLAN-v29–v45 那样），Windows 核验。

## 4. 前缀 → 功能（L2 的表，初稿）

功能名用 mac 的频道名（`Feature` 的 rawValue；Windows 录制的键是 `recording`，这里写 mac 的 `record`），外壳几块同 mac，另加 `probe`（只在自检开关下跑的）：

| 功能列 | 前缀 |
|---|---|
| `app` | app、settings、tray、overlay、home、notice、notice-buttons、theme、motion、acrylic、transparent-backdrop、footer、ticker、hidden、wndproc、xaml、l10n、crash、instance、autostart、shortcut、setup、uninstall、idle、foreground、elev、escape、keys、screen-reader、onboarding、whats-new、changelog、demo、peekcat、dpi、comet、cred、history、shell、ports、clip（外壳那处） |
| `hotkeys` | hotkey、hotkeys |
| `storage` | backup、archive、recovery、db |
| `sync` | sync（便签 / 设置同步）、settings-sync |
| `update` | update |
| `links` | links |
| `island` | nowplaying（顶部胶囊的活动） |
| `clipboard` | clipboard、paste、paste-queue、palette、linkpreview、winv |
| `snippets` | snippet-typing |
| `launcher` | launcher、files、everything、script |
| `translate` | translate、selection、lang、speech、serviceicon |
| `screenshot` | screenshot、shots、shot、pin、scroll、clothesline、long-annotate、share、desktop-icons、ocr |
| `record` | record、audio、wgc、d3d、mp4、video、video-frames（录制那处） |
| `notes` | notes |
| `reminders` | reminder |
| `statusScreen` | status |
| `finderMenu` | explorer |
| `keepAwake` / `bluetoothSnooze` / `smoothScroll` / `appShortcuts` | keep-awake / bluetooth-snooze / smooth-scroll、brightness / app-shortcuts |
| `probe` | 以 `-probe` 结尾的、ui-snapshots、snapshot、probe、memprobe、recmem、a11y、test-pattern、translate-live、update-e2e、smoke、icon-outline、screen-strip、height-anim、hud-close、notice-anim、notice-screen、toolbar-anim、clothesline-screen、avsync（原 `SyncProbe` 的 `sync.`）、media（`media.check`） |

前缀同时在自检和正式代码里出现的（`clip`、`video-frames`）按正式代码那处归；拿不准的归 `app`，单测只管「都登记了」。

## 5. 分批（L11 推荐的分工；每批照 `windows/AGENTS.md`「每一批的流程」和自查清单）

**第 1 批 底座**：`Log` 改四列 + I / W / E + 查 `LogAreas`；`LogRetention`（50 MB、一天 20 MB、`crash-*.log` 30 天）；`LogLine.Parse` 认新旧两种格式；§1.3 的 7 处改掉、`SyncProbe` 改 `avsync.`；
`LogContentTests`（扫源码不记内容 + 扫描器自测）、`LogAreasTests`（每个前缀都登记了、功能名都合法）、`LogLineTests`、`LogRetentionTests`；`windows/AGENTS.md` 红线扩写；`PLAN.md` 里「日志」那一行跟着改。

**第 2 批 外壳、截图、录制**：启动环境 + 屏幕；系统事件；快捷键按下 + 注册汇总；托盘菜单点了哪项（项的 id）；设置改动（Core 比较 + 单测）；提示（`L10n.SourceOf` + 单测）。
截图：选区确定（像素、第几块屏、缩放）、**工具栏每次露出来 / 挪了**（位置种类、矩形、出没出屏幕、藏没藏）、按 H、框选结束（结果种类、多大）、保存 / 快速保存成功（文件夹种类，不记路径）。
录制：开始的准备（区域种类、几路声音、点按、按键、倒数、GIF）、结束（原因、时长、大小、几个文件），录音同样；`record.saved` / `audio.saved` 去掉文件名。

**第 3 批 剪贴板、片段、翻译、启动器**：记一条补来源 exe、带不带格式、新的还是挪到最前；粘贴几条、各是什么、纯文本、贴给谁（exe）；
翻译每次一行 + 每个服务一行（缓存 / 毫秒 / 字数 / 没成的种类和状态码 / 截断）；启动器每次执行一行（哪一类、第几条、共几条、打了几个字、带不带命令前缀）。

**第 4 批 便签、提醒、状态屏、插件、存储**：便签新建 / 归档 / 删 / 清空最近删除（条数）；提醒推迟 / 知道了 / 稍后；设置导出（哪几类、多大、带不带密钥）、导入 / 从备份恢复（哪几类、跳过的）；
同步、更新、状态屏、各插件按 mac 第 4 批的清单逐项对一遍，缺的补。

**第 5 批 查看、导出、反馈**：`LogWindow`（L8）、诊断包（L9、L9b）、关于页第二排 + 启动器两条（L7）、反馈先导出（L10）；`--ui-snapshots` 加日志窗口（浅、深、英文）和关于页；
STATUS、MAC-DIFF（长期例外：话是英文事件名不是中文句子、文件位置和名字、不写系统日志、诊断包多了系统记下的崩溃）、更新日志、HANDTEST。

## 6. 手测草稿（编号实现时接着 `HANDTEST.md` 末尾排）

1. 装好重开一次：`%LOCALAPPDATA%\KittyTools\logs` 里今天的 `kitty-*.log` 用记事本打开，最后几行是 `app.start …`、`app.screens …`，四列用 Tab 隔开。
2. 设置 › 关于，点「查看日志」→ 开一扇「日志」窗口，最新一天在日期下拉里，最底下是最近的几行。
3. 窗口开着按截图快捷键截一张、Enter 拷贝 → 一秒内底下多出快捷键、开始框选、选区确定、工具栏露出、框选结束、拷进剪贴板几行。
4. 再截一次把选区拉满一整块屏 → 工具栏那一行写的是放在选区里；按 H 藏起再按 H → 两行。
5. 功能下拉选「截图」→ 只剩截图的行；勾「只看问题」→ 只剩橙 / 红的（没有就写「没有符合的行」）；搜索框打 `toolbar` → 只剩带这个词的。
6. Ctrl 点选几行，Ctrl+C → 粘到记事本是那几行原样（Tab 隔开）。
7. 复制一段带自己名字的字、翻译一句话、在启动器里搜一个词、记一条便签、截图存到一个起了名字的文件夹 → 日志里**找不到**那段字、译文、搜的词、便签内容、文件夹名和文件名。
8. 「导出诊断包…」→ 提示「正在导出…」再「已导出诊断包」，桌面上多一个「Kitty Tools 诊断 日期 时分.zip」、资源管理器里选中了；解开有 `logs/`（没有 `crash-*.log`）、`environment.txt`、`crashes.txt`；
   environment 里有版本、屏幕、管理员 / 远程桌面那几项、改过的设置（自己写的字是 `<text>`）。
9. 关于「反馈问题」→ 先导出（同上），再开 GitHub 新建问题页，正文里多一句「诊断包已存到桌面…拖进来就行」；把 zip 拖进去能传上去。
10. 启动器打「日志」→ 有「查看日志」「导出诊断包」两条，Enter 各做各的；托盘菜单里**没有**这两条。
11. 设置 › 截图 换一个选项 → 日志里多一行 `settings.changed <键> = <值>`；改一个自己写的名字 → 值是 `<text>`。
12. 锁屏再解锁、合盖睡一下再打开、拔插一次外接屏 → 各一行。
13. （不用等 7 天）把一个 8 天前日期的假文件 `kitty-20260101.log` 和一个别的名字的文件放进 `logs\`，重开 → 假的 kitty 那份删了，别的名字的不动。
14. 界面换成 English 重开：关于页「View Logs」「Export Diagnostics…」，窗口标题、下拉、勾选框都是英文；日志里的话照旧。
15. （L9b）`--crash-test=native` 造一次原生崩溃后导出诊断包 → `crashes.txt` 里有那一条，没有程序路径。

## 7. 不做 / 以后

- 写 Windows 事件日志、ETW（L3）；自动上传；「详细日志」开关（A3）；按小时分文件（一天 20 MB 写满了再说）。
- 启动时认原生崩溃、也问「上次意外退出了」（L9b 只放进诊断包）。
