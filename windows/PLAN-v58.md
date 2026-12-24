# Kitty Tools Windows 版：第五十八版方案（PLAN-v47「log」块：日志、诊断包、测试版频道、更新检查、关于页、外部推送例子）

2026-12-22。PLAN-v47 §2 的 log 一块：mac 0.12.0 更新日志第 18 条（日志窗口和诊断包）、第 21 条（测试版频道）、第 48 条（两个下载站取版本大的）、第 31 条（表情缩略图，要往 GitHub 另传一份包，先不做），
0.11.0 之后补的外部推送「更多例子」，旧账「跳过了的版本」。日志照 PLAN-v46 的 L1–L11「推荐」做，那一版到这里落地，以后看这一份。

**2026-12-25 在 Windows 上编过、单测全过、核过一遍**，改了什么、哪些没测在 `REVIEW.md`「PLAN-v47」的核验结果；下面是当时写的：
**状态：在 Mac 上写的，一行没编译、没跑单测、没上机；两个 PowerShell 脚本也没跑过（这台 Mac 没有 .NET、没有 PowerShell）。** 分支 `claude/win-v47-log`（从 `claude/win-v47` 的 `d20f762e` 切），交接 R329–R336，手测 4070–4129。
规格 `reference/mac-0.12/i-log-update.md`（I1–I11，先写的规格后写的代码）。
**2026-12-23 照独立复查改了一轮**（`c83c549e`，36 条），下面写的都是改完以后的样子。
`REVIEW.md`、`STATUS.md`、`AGENTS.md`、`changelog.json`、`Directory.Build.props` 没碰；`MAC-DIFF.md`、`HANDTEST.md` 只改了复查点名的几处（关于页、退出时装更新、动画表情；第 861、2358 条）。别的要改的写在 §3–§6。

- 对照的 mac：日志 `c9ad87b9` `37912b21` `8598600b` `e3de61a8` `4329292c` `80b25a65`；测试版 `4c62bfb9` `2bb0a0ef` `ce68b525` `638bbfa0` `efab3de3`；`d1c4865f`（两个站）、`57896472`（例子）、`e5ce7c66`（缩略图）、`0e419dc9`（致谢）。样子以 `f50c5fbe` 为准。
- 设置同步表：**Shared +0，C 组 +0**，`SettingsSyncTests` 的条数不变，`Settings.Version` 还是 5、没有迁移。日志窗口的位置大小（`LogWindowBounds`，`App/Settings.Log.cs`）只存在本机，不进表。
- `NativeMethods.txt` 没加东西；没用临时热键号。
- 新文件：Core `LogLine.cs`（一行、留多久、一天写多少、窗口怎么读）、`LogAreas.cs`（前缀 → 功能）、`SettingLog.cs`（设置的值写成什么）、`DiagnosticsPackage.cs`、`NotifyExamples.cs`、`L10n/L10nTable.Log.cs`；
  App `App/ShellLog.cs`（环境、屏幕、系统事件、设置改动）、`App/LogWindow.cs`、`App/Diagnostics.cs`、`App/Settings.Log.cs`、`App/UiSnapshotProbe.Log.cs`、`Settings/SettingsWindow.About.cs`；
  单测 `LogLineTests`、`LogContentTests`、`SettingLogTests`、`DiagnosticsPackageTests`；脚本 `build-beta.ps1`。

## 1. 逐条对照

| mac | 提交 | Windows 原来 | 怎么做 | R | 规模 |
|---|---|---|---|---|---|
| 日志一行四列；留 7 天、加起来 50 MB、一天 20 MB | `c9ad87b9` | `时刻 [INFO] 话`；留 8 天，没有上限；崩溃记录从来不删 | **照做**，纯逻辑在 Core `LogLine.cs`。「功能」那一列按话的前缀查一张表（`LogAreas`），一千多处 `Log.Info` 一处不改写；崩溃记录留 30 天 | R329 | 中 |
| 日志不记内容，单测扫源码守着 | `c9ad87b9` `4329292c` | 只有 AGENTS 里一句红线，没有单测；PLAN-v46 找到 7 处违规 | **照做**：`LogContentTests` 三条；7 处改掉，扫描另外抓出的也改了（下面列） | R329 | 中 |
| 外壳：启动环境、屏幕、睡醒锁屏、按了哪个快捷键、菜单选了什么、设置改动、每条提示 | `37912b21` | 启动只有 `app.start` 一个词，别的都不记 | **照做**：`App/ShellLog.cs` 一处，提示在 `NoticeHost` 一处；设置写成什么在 Core `SettingLog` | R330 | 中 |
| 每个功能的每个动作一行 | `37912b21` `8598600b` `e3de61a8` `80b25a65` | 各处都有，大半只在「没做成」时写 | **照做**：对着 mac 的 289 处补缺的，别的块在改的文件里只加单独的日志行。启动器执行、翻译两样由 launch 块写 | R330 | 中 |
| 日志窗口：选日子、选功能、只看问题、搜索、每秒接着读 | `4329292c` | 没有，只能自己翻 `%LOCALAPPDATA%` | **照做**：`App/LogWindow.cs` | R331 | 中 |
| 诊断包：桌面上一个 zip，日志、环境、闪退摘要 | `4329292c` | 没有 | **照做**：Core `DiagnosticsPackage` + `App/Diagnostics.cs`；闪退摘要另从系统事件日志里取原生崩溃 | R332 | 中 |
| 「反馈问题」、闪退后的「反馈」先导出一份 | `4329292c` | 直接开新建问题页，让人自己去 `logs\` 里拖崩溃记录 | **照做**，三处都先导出 | R332 | 小 |
| 测试版频道：固定标签、一份清单、构建号、4 小时查一次、没有「转正」 | `4c62bfb9` | 每一版测试版单独一个预发布 release，读 API 列表，一天查一次 | **照做**，换掉原来那一套；标签 `windows-beta` | R333 | 大 |
| 一条命令发测试版，「改了什么」从提交标题拼 | `4c62bfb9` `2bb0a0ef` `ce68b525` `638bbfa0` `efab3de3` | 没有 | **照做**：`build-beta.ps1`，默认只看不传 | R334 | 中 |
| 两个下载站：先回的之后再等 2 秒，取版本大的 | `d1c4865f` | 只有「不比这一版新」时才等另一个站，等 5 秒 | **换成 mac 的规则和 2 秒**（少一个参数，原来补的那种情形也包住了） | R333 | 小 |
| 更新的流程：后台下着时界面照旧、点了就转前台；没成写原因、给该有的按钮；检查的状态全 App 一份；「已更新到 x」说改了什么 | `App/Updater.swift` 的终态 | 后台下着时各处的更新入口点了没反应；校验解压在界面线程上；断网、磁盘满分不清；关于页只认在这一页点的那次 | **照做**（复查提的）：`AutoUpdater` 前台后台一条路，检查的状态在 `UpdateService.State` | R333 | 大 |
| 关于页：胶囊带构建号、抢先体验的副标题、第二排链接、录着时不更新 | `4c62bfb9` `4329292c` | 都没有；录着时点更新会把正在录的收掉 | **照做** | R335 | 小 |
| 致谢：只借思路的 KeepingYouAwake、Mos | `0e419dc9` | 只有 Fluent Emoji、Noty 两条 | **照做**；Rectangle 那条由 windows 块带许可文件加了；触控板手势、菜单栏收纳没有 | R335 | 小 |
| 旧账：跳过了的版本只给「取消跳过」「更新内容」 | — | **代码里早就是这样了**，只是 `MAC-DIFF.md` 那句没删 | 删那句（§6） | — | — |
| 外部推送的「更多例子」 | `57896472` | 「怎么发」只有一条 | **照做**，换成 PowerShell、命令提示符、Claude Code、Codex、别的程序五段 | R336 | 小 |
| 动画表情的缩略图挪到线上，第一次用到时下 | `e5ce7c66` | 格子里一直是系统表情，没有缩略图 | **先不做**：Windows 要另做一份 PNG 的包、往 release `emoji-pack-1-win` 再传一个文件，得用户点头（主会话问）。差别写在 `MAC-DIFF.md` | — | — |

日志里原来带了内容、这次改掉的：异常原话 4 处（`App.xaml.cs`、`Shell/HiddenWindow.cs`、`Storage/BackupRunner.cs`、`Core/UpdateFlow.cs` 和 `UpdateInstaller.cs`，换成类型 + 错误码）；
文件名 4 处（备份、录屏、录音、`media.check`）；外部推送的来源从完整路径换成 exe 名；`Storage/Recovery.cs` 的文件夹名、`launcher.icon-dump` 的路径。音画同步自检的前缀和便签同步撞名，改成 `avsync.`。
复查又找到一处：`translate.history` 带着用户给翻译服务起的名字，去掉了，单测扫的词里加了 `service`。

## 2. 替用户定的（mac 没有答案，或者 Windows 只能换个做法）

日志

1. **话照旧是英文事件名**（`screenshot.begin mode=…`），mac 是中文句子：两边对着查靠「功能」那一列。改写一千多处没有新信息。
2. **不写 Windows 事件日志**：没有代码签名，也没登记事件源，写进去是「来源未知」；日志窗口和诊断包够用。
3. **列表改了记一行 `<changed>`**：mac 按「写出来的字」比，列表改了不记；这里按原值比，知道动过就行，仍然不写内容。拖滑块停手半秒再记最后那个数；退出前最后半秒改的不记。
4. **`clipboard.record` 在存进库的那一处记**：来自哪个程序、新的还是挪到最前，那里才知道。
5. **工具栏被拖着走时只记一次**「拖过」，别的摆法变了才再记；**同步停下**只在原因变了时记（连不上时每一轮都会来）。
6. **自检开关下跑的探针照样写日志**，归到「自检」这一类（mac 的截图自检不写）：Windows 的自检靠看日志。

日志窗口和诊断包

7. **日志窗口开着时不丢最前面的行**：打开一天只读最后 20,000 行，之后一直往后加。一行里的话**先点一下选中这一行，再拖着选一段**（mac 直接拖就行）：一直能选字的 `TextBlock` 多半会吃掉「点一下选中这一行」。
8. **`environment.txt`** 前六行同「拷贝环境信息」（跟界面语言）；mac 的 `Permissions:` 那一段 Windows 没有对应，换成 `State:`：是不是管理员、远程桌面、开机自启、安装版还是便携版、麦克风开没开、Windows 搜索在不在跑。
9. **`crashes.txt` 只列真让进程退了的**（被接住的异常不算），另加系统「应用程序」日志里 `KittyTools.exe` 的 1000 号事件（时间、版本、出错的模块、异常代码、偏移；路径两栏不要），一共最多 5 条、7 天内。查事件日志限 5 秒，查不成就没有那一段。
10. **没导成时不说「已存到桌面」**：新建问题页退回原来那句「崩溃记录在 logs 文件夹」；mac 总是说已存到桌面。
11. **桌面写不进去**（重定向到断开的网络盘、被「受控文件夹访问」挡着）**存到临时文件夹**，照样在资源管理器里选中；这时新建问题页里仍写「桌面」，提示和选中的文件是对的。
12. 更新走 GitCode 的电脑，闪退提示是「拷贝崩溃信息」：同样先导出，再拷。
13. 打 zip 的核对做成单测（临时文件夹里真的打一个、解开看），没另做 PLAN-v46 写的 `--diagnostics-test`。

测试版频道和更新

14. **两个架构都发**：mac 只发 arm64，Windows 以 x64 为主、ARM64 也有人用。`.sha256` 也传；pdb 只留最近一版的。
15. **`build-beta.ps1` 默认只看不传**，带 `-Publish` 才传（mac 默认传、`DRY_RUN=1` 只看）。标题末尾写给自己看的括号（没编译、哪一版方案）去掉再给用户看。
16. **测试版校验对不上时自己重查一次**：测试版每版是同一个地址，读完清单又发了一版就会对不上；重查以后点「重试」就是新的那版。mac 只给「重试」，不重查。
17. **从 0.6.0 过来的人**：0.6.0 只认 `windows-v*` 的预发布，看不见新频道；等 0.7.0 正式版更新上来就在频道里（开关留着）。想让他们更早试上，另发一次老式的预发布 `windows-v0.7.0-beta.1` 把人接过来，步骤在 `build-beta.ps1` 文件头。**默认不发。**
18. **测试时能换地址**：`KITTY_UPDATE_MANIFEST`、`KITTY_UPDATE_BETA` 指到本地清单，同原来的 `KITTY_UPDATE_FEED`，只在 Debug 或 `--update-test` 下认。
19. **每次打包后核 exe 的「产品版本」**：构建号没写进去就停，不出包（没有它，测试版用户会反复收到同一版）。

关于页、例子、表情

20. 致谢用次要色（mac 是更淡的一档）：浅色下那一档对比度不够。抢先体验的勾选框给讲述人念名字和说明两句。
21. **例子五段**：前四段按任务点名的来；最后一段「别的程序」光一个网址，填进「打开网址」这类动作（mac 叫「快捷指令和别的 App」，Windows 没有快捷指令）。Claude Code 写明 `"shell": "powershell"`（不写的话默认交给 Git Bash）；从 `$input` 用正则取它说的话，不解析整段 JSON（Windows PowerShell 按系统代码页读，中文路径会让整段解不开）；
    Codex 那段结尾有一个 ` #`，它接在后面的 JSON 就成了注释。不用 `cmd /c start`：JSON 里有 AI 回的话，会变成要跑的命令。
22. **表情缩略图先不做**：mac 0.12.0 起缩略图合成一个约 2.4 MB 的包，第一次用到时下；Windows 用不了 HEIC，要另做一份 PNG 的包、往 release `emoji-pack-1-win` 再传一个文件，等用户点头。格子里照旧是系统表情。

复查以后补的

23. **诊断包只收这一版写的行**：0.6.0 写的旧行里有带账户名的路径和异常原话，而包是要贴到公开的问题里的；升级那天新旧两种行在同一个文件里，所以一行一行筛。日志窗口照旧能看旧行。mac 没有这一批旧文件。
24. **「已更新到 x」是普通语气**：mac 是绿色的「成功」，Windows 的提示没有这一档。
25. **检查没成的原因按种类写一句**（网络不通、连接超时、限流、GitHub 返回几、列表读不出来）；mac 写系统给的原话，Windows 的异常原话只有英文，还可能带网址。
26. **装到一半时退出**：等它装完（最多 30 秒）再退，不再拉起新的；进程这时候走掉会留下半新半旧的文件。

## 3. 交接（Windows 那边编译后先核对的）

- **R329 日志底座**（Core `LogLine.cs`、`LogAreas.cs`，`App/Log.cs`，单测 `LogLineTests`、`LogContentTests`）。先核：
  1. 编译、单测。`LogContentTests` 扫的是整个 `KittyTools\` 的源码：**每并一块进来跑一次**——`LogsCarryNoContent` 报的是「这一行可能记了内容」，确实不是内容的在那个文件里写一行 `// 日志可记 <名字>：<为什么>`；
     `EveryPrefixIsRegistered` 报的是新前缀没登记，加进 `LogAreas` 的表。另外十块用到的前缀已经登记好（`window-layout` `switcher` `windows` `shadow` `island` `capsule` `shelf` `upload` `camera` `mouse-buttons`）。拿它们 12-23 12:40 的提交试合过，前缀都登记了，会报「可能记了内容」的有两处：shot 块的 `audio.saved`、`record.saved` 带文件名（合的时候取我的就没了，见下面「会撞上的」）；
     input 块 `Shell/MouseHook.cs` 的 `smooth-scroll.touchpad-failed … error={error}`，那是 Win32 错误码，在那个文件里加一行 `// 日志可记 error：Win32 的错误码` 就行（`Shell/HotKeys.cs` 同样的写法）。
  2. 同时开着日志窗口、又在写日志，不报共享冲突；用记事本打开今天那份也行。
  3. 启动耗时：第一行之前多了读自己的「产品版本」，记一个数。
- **R330 记到哪些地方**（`App/ShellLog.cs`、Core `SettingLog.cs`、`L10n.SourceOf`、`Shell/Notice.cs` 一处、各功能宿主）。先核：
  1. `app.environment` 里几项对不对（管理员、远程桌面、装法）；睡眠再醒、锁屏解锁、接拔屏幕各一行（4078）。
  2. 英文界面下提示的 `key=` 仍是中文原句、带 `{0}` 的不带填进去的字（4077）。
  3. **合并时留着的行**：`Shell/TrayMenu.cs` 两处 `tray.menu`（calm 块在改这个文件）；`Shell/Notice.cs` `ShowCore` 里那一段（island、shot 块在改）。
  4. 只存在本机、不进同步表的新设置，在 `ShellLog.Local` 里加一行，改了它日志才记得到。
- **R331 日志窗口**（`App/LogWindow.cs`、`App/UiSnapshotProbe.Log.cs`）。先核：
  1. **一行三列画不画得出来**：列表的行在 `ContainerContentChanging` 里现画，这个仓库里第一次这么写。AOT 下画不出时会看到一整行原文字（带 Tab），那就换成 `ItemTemplate` + `x:Bind` 的写法。
  2. `--ui-snapshots` 的 `log`、`log-problems` 两张（浅、深、英文）。
  3. 20,000 行时打开和切「只看问题」各多久；关掉以后内存回不回得来。
- **R332 诊断包、反馈、闪退**（Core `DiagnosticsPackage.cs`、`FeedbackLink.cs`，`App/Diagnostics.cs`、`App/CrashLog.cs`、`App/FeedbackInfo.cs`）。先核：
  1. `KittyTools.exe --crash-test=native` 造一次原生崩溃，看系统写的 1000 号事件的字段顺序和名字，和 `SystemCrashes` 取的对不对得上（单测里的样子是照文档写的）；`wevtutil` 普通权限读得到、几秒。
  2. 桌面在 OneDrive 里、文件夹名是中文时 zip 落在哪。
  3. `SettingsWindow.MicrophoneAllowed()` 从私有改成了 `internal`（camera、settings 块也动这附近）。
- **R333 测试版频道、更新检查、更新流程**（Core `UpdateReleases.cs`、`UpdateManifest.cs`、`UpdateFlow.cs`、`UpdateDownload.cs`、`UpdateFailure.cs`，`App/UpdateService.cs`、`App/AutoUpdater.cs`、`App/UpdateHttp.cs`）。先核：
  1. `build-release.ps1` 出的包里 `KittyTools.exe` 的「产品版本」是 `0.7.0+20261222.1530`（测试版末尾多 `.beta`）；平时编的没有构建号，按「同号就是一样新」。
  2. 用本地假清单把 4103–4113 走一遍；真发之前 `--update-live=beta` 对着线上清单核一遍。
  3. 还没发过测试版时线上没有 `windows-beta.json`：日志一行 `update.manifest-missing beta=True`，不报错、照常查正式版。
  4. `REVIEW.md` / `HANDTEST.md` 里抢先体验的旧条目作废：2636 的副标题、2637–2638 的 `-beta.1` 列表、2639 的橙字（现在是「会打开抢先体验」）、2750 的「(Early Access)」；PLAN-v35 §3 最后一条同样。别的旧条目在 §6。
  5. **`AutoUpdater.IsBusy` 的意思是「正在装，装好会自己重新打开」**，后台悄悄下着的不算。托盘、主界面、启动器、剪贴板底栏、关于页靠它换成进度，录制靠它挡着（camera 块的 `RecordingHost.RefusesWhileUpdating`）。
     检查到哪一步看 `UpdateService.State`，全 App 一份。
  6. 校验、解压、覆盖在线程池上：装的时候界面、热键不卡，这一两秒里从托盘退出不会卡死，下次打开是新版本（4110）。
  7. 下载 60 秒没来数据就断、换另一个站；清单、校验文件 15 秒（4114）。
- **R334 两个脚本**（`build-beta.ps1`、`build-release.ps1` 的 `-Beta`）。先核：
  1. Windows PowerShell 5.1 和 PowerShell 7 各跑一遍不带 `-Publish` 的，中文不乱（两个文件都是 UTF-8 带 BOM，改的时候别丢）。
  2. Inno Setup 认不认 `/F`（测试版的安装程序换个文件名）。
  3. **`-Publish` 要用户点头**，要装好 `gh` 并登录过。
  4. 正式版的说明也是中英两份了：`changelog.json` 那一版有哪条缺 `textEn`、`scopeEn` 就停。
- **R335 关于页**（`Settings/SettingsWindow.cs` 的 `BuildAbout` / `UpdateRow`、`Settings/SettingsWindow.About.cs`）。先核：
  1. 录着屏看关于页，按钮灰着、录完马上放开（4121）。
  2. 名字 28（`Theme.Size.Figure`）、胶囊 14（`Theme.Size.Body`），和 settings 块改的一样，合并时取哪边都行。
  3. 出处那几条在 `BuildIdeaCredits` 里收成一组：它认「前两块是页头和更新日志，后面全是出处」。以后往关于页中间加东西要改那里。
  4. 正在更新时不开录：camera 块写了（`RecordingHost.RefusesWhileUpdating`、`AudioHost` 走 `RefusesAudio`）。
- **R336 更多例子**（Core `NotifyExamples.cs`、`Settings/SettingsWindow.ExternalNotices.cs`）。先核：五段各复制出去真跑一遍（4122–4126），特别是 Claude Code 和 Codex 在 Windows 上收到的东西和 §2 第 21 条写的一样。

合并时顺手的（都不急）：

- `L10n/L10nTable.Kept.cs` 里「在 GitHub 上新建一个问题（预填环境信息）」没人用了，和 calm、island 删的几行挨着，怕冲突先留着，并完再删。
- 设置窗的 `Card(UIElement)` 删了（没人用），`SettingsWindow` 的别处要用再加回来。
- 剪贴板底栏那颗「更新到 x」的 `if (!AutoUpdater.IsBusy)` 可以去掉（`ClipboardPanel.xaml.cs`）：正在装时再点，`StartAsync()` 自己会把进度再亮一次（同 mac）。启动器两处 launch 块、托盘那一处 calm 块已经改了。
- 设置窗订的静态事件（`UpdateService.Changed`、`Syncer.Changed`、`HotKeys.Pressed`，和我加的 `RecordingHost.Changed`、`AudioHost.Changed`）关窗时没退订：settings 块统一改。我只在 `RefreshUpdateRow` 里加了「关了就不动」。
- camera 块开录前先看系统的开关，不让用就把麦克风关掉（`RecordingAccess.TurnMicrophoneOff`），这条路不写日志。合并后把我在 `RecordingHost` 里的 `Log.Warn("record.mic-denied")` 挪进那个函数，两条路一行就够。
- 看到、没动的：`Relaunch` 先让出单实例、拉起新版本，再走退出流程；退出时便签没存上、用户在那个框里点了「取消」，旧的会接着开着，两份一起跑（mac 有 `quitCancelled`）。很少碰到，要改就把「先问完再拉起」挪到前面。

合并时会撞上的（12-23 12:40 拿十个分支的提交试合；launch、upload、island、input、windows、calm 没有冲突）：

- `Recording/AudioHost.cs`、`Recording/RecordingHost.cs`（shot）：日志取我的（`audio.saved clock=…`、`record.saved clock=…`；shot 那两行带文件名，`LogContentTests` 会报），下面取 shot 的（`LandAsync`、`var flew = …`），我这边的 `RecordFileAsync`、`ShowCardAsync`、`ShowFile` 不要。
- 同两个文件（camera）：`if (path is null)` 里先留我的 `Log.Error("audio.no-file")` / `Log.Error("record.no-file")`，再接 camera 的 `NotSaved(…)`（它自己不写日志），我的那句提示不要。
- `Screenshot/SelectionOverlayWindow.cs`（shot）：`if (wasDraw)` 里两句都留。
- `Clipboard/ClipboardPanel.xaml.cs`（clip）：三处都取 clip 的，它把粘一条、粘几条合成了一条路，`clipboard.paste`、`clipboard.copy` 两行它都带着。
- `Settings/SettingsWindow.cs`（settings）三处：构造函数里两边都留（我那两行 `RecordingHost.Changed`、`AudioHost.Changed` 也要在 `Closed` 里退订）；抢先体验的副标题、摘要的字号取我的。
- `Core/SettingsIndex.cs`（settings）：取我的（「怎么发」多了几个搜索词）。`L10n/L10nTable.Kept.cs`（settings）：两边删的都删。

新单测 35 条，去掉 6 条（旧的预发布规则、旧的两站规则）：`LogLineTests`、`SettingLogTests`、`UpdateEarlyAccessTests`、`RealDeviceLogTests`、`NotifyLinkTests.SettingsExamplesWork` 的期望值照 mac `LogTests`、`UpdaterTests`、`NotifyLinkTests`；`LogContentTests` 的扫描在 Mac 上用 Python 照同一套规则跑过（一千两百多处，没有报的）。
复查以后加的五条：`UpdateFlowTests.OnlyTheUserCancels`、`UpdateDownloadTests.StalledDownloadGivesUp`、`UpdateFailureTests` 的 `LooksThroughTheLayers` 和 `SaysWhyTheCheckFailed`、`ChangelogRulesTests.SummaryOfTheVersion`。

## 4. 手测（4070–4129，写法照 `HANDTEST.md`）

日志文件夹是 `%LOCALAPPDATA%\KittyTools\logs`（开发版 `KittyTools.Dev`）。

**日志文件**

4070. 装上重开一次，用记事本打开今天的 `kitty-*.log` → 最后几行里有 `app.start version=0.7.0 build=… channel=Release …`、`app.environment …`、`app.screens …`；一行四列、Tab 隔开：时刻（到毫秒）、I / W / E、功能、话。升级前写的旧行原样留着。
4071. 往里放一个日期是 8 天前的 `kitty-<日期>.log`、一个 40 天前的 `crash-<日期>-120000.log`、一个 `note.txt`，重开 → 前两个没了，`note.txt` 还在。
4072. 退出，在 PowerShell 里把今天那份拉到差一点满：`$f = [IO.File]::Open('<那个文件>', 'Open'); $f.SetLength(20MB - 2KB); $f.Close()`，再开 App 用几下 → 末尾是一行 `log.full limitKB=20480…`，之后不再长。测完删掉那份。

**记了什么**

4073. 按截图快捷键、框一块、Enter 拷贝 → 依次有 `hotkey.pressed screenshot keys=…`、`screenshot.begin`、`screenshot.selected 宽x高 screen=…`、`screenshot.toolbar place=…`、`screenshot.end result=…`。
4074. 选区拉满一整块屏 → 工具栏那一行是 `place=Inside … off-screen=False`；按两次 H → `screenshot.bars hidden=True`、`hidden=False`。
4075. 托盘菜单点一项 → `tray.menu …`；从主界面、启动器打开同一个功能 → `app.action …`。
4076. 设置里换一个选项 → 约半秒后 `settings.changed <键> = <值>`；拖一根滑块 → 只记最后那个数；剪贴板里多加一个不记录的程序 → `<changed>`，不写是哪个；改一个快捷键 → 写新的组合。
4077. 出几条提示（没选中字时按划词翻译、存一张截图……）→ 各一行 `notice.show tone=… buttons=… key=<中文原句>`，填进去的名字、数字是 `{0}`；换成英文界面再来 → `key` 仍是中文。
4078. 锁屏再解锁、睡眠再醒、拔插一次外接屏 → `system.session`、`system.power`、`app.screens-changed` 各有。
4079. 复制一段带自己名字的字、翻译一句话、启动器搜一个词、记一条便签、把截图另存到一个起了名字的文件夹 → 在日志文件里搜这些字：**都没有**。
4080. 从浏览器复制一段字，再复制一次同样的 → `clipboard.record … from=chrome.exe new=True`、`new=False`；从密码管理器复制 → `clipboard.skip-private`；多选两条粘贴到记事本 → `clipboard.paste count=2 …`、`paste.sent ok=True to=Notepad.exe`。
4081. 录屏几秒停下 → `record.prepare …`、`record.begin`、`record.saved clock=… reason=… `，没有文件名。录音同样。
4082. 便签新建、归档、删、清空最近删除；提醒到点、知道了、稍后、暂停；状态屏进、出；保持唤醒开、停 → 各一行。

**日志窗口**

4083. 设置 › 关于，点第二排「查看日志」→ 开一扇「日志」，选着最新那天、停在最后一行；再点一次还是同一扇，拿到前面。
4084. 一行三列：时刻、功能、话，长的折行；W 橙、E 红；浅色、深色、高对比度都看得清。
4085. 开着它去按几下快捷键 → 一秒内底下多出几行、跟着滚到底；选中一行后再多出来 → 不滚了。
4086. 换到前一天、换到升级前写的那几天 → 都能看，旧格式的行也有「功能」。
4087. 功能选「截图」→ 只剩截图的；勾「只看问题」→ 只剩橙和红的；搜 `toolbar` → 只剩带这个词的；都没有 → 「没有符合的行」。左下角的行数跟着变。
4088. Shift 选几行，Ctrl+C 或「拷贝」→ 粘到记事本是原样的四列；剪贴板历史里多一条。没选中时「拷贝」是灰的。点一下选中一行，再在它的话里拖着选几个字、Ctrl+C → 只拷那几个字；两行内容一模一样时只选一行 → 只拷出一行。
4089. 「在资源管理器中显示」→ 选中那天的文件。
4090. 第一次打开 → 在屏幕正中，860 × 560。拉大、挪到副屏，关掉重开 → 还在那里、那么大；拔掉副屏再开 → 回到主屏正中、默认大小。
4091. 把几份日志拼成一份、改成昨天的名字（十几万行）→ 打开不卡，只有最后 20,000 行。
4092. 开着窗口过零点（或者临时把系统时间调到 23:59:50，测完调回来）→ 日期选单多一天，自己跟到新的一天；旧的那天还选得到。

**诊断包、反馈**

4093. 关于页「导出诊断包…」→ 提示「正在导出诊断包…」再「已导出诊断包」，桌面上多一个「Kitty Tools 诊断 日期 时分.zip」，资源管理器里选中了。同一分钟再导一次 → 名字后面多「 2」。
4094. 解开 → 一个同名文件夹，里面 `logs\`（没有 `crash-*.log`）、`environment.txt`、`crashes.txt`。从 0.6.0 升上来的：升级前写的旧行（时刻后面是空格、`[INFO]`）一行都不在包里，日志窗口里照旧看得到。
4095. 看 `environment.txt` → 六行环境，`Screens:`、`State:`、`Changed settings (N):`；自己写的字、文件夹、同步服务器地址都不在，只有 `<text>`、`<changed>`。
4096. 打开「受控文件夹访问」，把桌面加进受保护的文件夹、不放行 Kitty，再导出 → 存进了临时文件夹，照样选中。测完关掉。
4097. `KittyTools.exe --crash-test` 崩一次、重开 → 约 8 秒后「上次意外退出了」；点「反馈」→ 先导出，再打开 GitHub 新建问题页，正文有「诊断包已存到桌面（资源管理器里选中了），拖进来就行」；zip 拖进网页传得上去；`crashes.txt` 里有这一次，没有异常原话。
4098. `KittyTools.exe --crash-test=native`、重开 → 不问；导出诊断包 → `crashes.txt` 里有系统记下的那一条（时间、版本、模块、异常代码、偏移），没有路径。
4099. 关于页「反馈问题」→ 先导出，再打开新建问题页。更新走 GitCode 的电脑崩过一次 → 提示上是「拷贝崩溃信息」，点了也先导出，粘出来的字里没有路径。
4100. 启动器打「日志」「诊断」「logs」→ 有「查看日志」「导出诊断包」，Enter 各做各的。托盘菜单里**没有**这两条。

**测试版频道**（4103–4110 用假清单：拿打包脚本出的包跑——平时编的没有构建号，同号一律算一样新——带 `--update-test`，环境变量 `KITTY_UPDATE_MANIFEST` 指一份正式版清单、`KITTY_UPDATE_BETA` 指一份测试版清单，照 `build\beta\windows-beta.json` 改）

4101. 设置 › 关于：「抢先体验」下面一行小字「先收到测试版，一天可能有好几版」。勾上 → 马上查一次。
4102. 还没发过测试版时勾着 → 查更新不报错，照常说「已是最新版本」。
4103. 假清单里测试版同号、构建号比手上的大 → 提示标题「有新版本 0.7.0 (20261222.1530)」，下面先是这一版改了什么、再是「右键托盘图标，选「更新到 0.7.0 (20261222.1530)」」；关于页、托盘同一个写法。装在 Program Files 这种写不进的地方 → 提示的按钮是「打开发布页」，下面只写为什么换不了。
4104. 点「跳过这个版本」→ 只剩「已跳过新版本 0.7.0 (…)」「取消跳过」「更新内容」，没有更新按钮、没有摘要；屏上那条「有新版本」也收起了。开着「在后台下载新版本，退出时安装」、下到一半或者下好了再跳过 → 不下了，数据目录 `updates\` 里没有 `ready-*`。把构建号改大一分钟再查 → 又提示新的那版。
4105. 发现了测试版，取消勾「抢先体验」→ 那一行回到「检查更新」，托盘那一项没了，数据目录 `updates\` 里没有 `ready-*`。
4106. 后台下到一半取消勾「抢先体验」，再来一次取消勾「在后台下载新版本，退出时安装」→ 都不下了，不报错，`updates\` 里没有 `ready-*`。
4107. 正式版清单是同号、构建号更大 → 开不开抢先体验都提示「有新版本 0.7.0」，装上以后胶囊是「版本 0.7.0」。
4108. 正式版清单是同号、构建号比手上的小 → 「已是最新版本」。
4109. 测试版清单里 `build` 改错一位 → 下完说「更新包的版本对不上，已放弃（旧版本没动）」，带「到发布页下载」；`sha256` 改错 → 「更新包下载得不完整（校验值对不上），请重试」，带「重试」，日志里紧跟着又查了一次。两种在关于页「有新版本」下面都有同一句红字，再点一次更新就没了。
4110. 开着「在后台下载新版本，退出时安装」：后台下着时托盘、关于页照旧能点「更新」，点了 → 接着下、下好直接装上重开；不点的话下好以后从托盘退出 → 再开就是新版本。换了版本号的说「已更新到 x」，下面是这一版改了什么，带「看更新了什么」（用安装程序装上来的也说；同号的测试版不说）。正写着「正在安装，装好会自动重新打开」的那一两秒里从托盘退出 → 等它装完才退，下次打开是新版本。下好以后自己用安装程序装了同一版再退出 → 不重复装（`update.quit-install-skipped`）。
4111. 装上 `build-beta.ps1` 出的包 → 胶囊「版本 0.7.0 (构建号)」，「拷贝环境信息」第一行括号里是「构建号，Beta」。
4112. 开着抢先体验睡 5 小时再醒 → 醒来十几秒内查一次；关着、离上次查成不到一天 → 不查。
4113. 导入一份打开了抢先体验的设置 → 确认框里橙字「会打开抢先体验」，导入后勾上了。

**两个下载站**

4114. 连得上 GitHub 时点「检查更新」→ 最多比第一个站回来晚两秒出结果。`hosts` 里把 `github.com` 指到 `127.0.0.1` 再查 → 从 GitCode 查到，不报错；开着抢先体验也一样。测完改回来。下更新包时把网线拔了 → 约 60 秒后换另一个站，还不行就说「更新没下载完」、带「重试」；下到一半点「取消」→ 提示收掉、不另说一声，再点更新时先试另一个站。

**脚本**

4115. 工作区干净时 `pwsh windows/build-beta.ps1` → 编完停下说「只看不传」，`windows\build\beta\` 里 x64、arm64 各一个 zip、一个安装程序，各带 `.sha256`，还有 `windows-beta.json`、`notes.md`。用 Windows PowerShell 5.1 再跑一遍，中文不乱。
4116. 工作区有改动 → 一开头就停；提交没推送 → 只提醒，照样往下走。
4117. 看 `notes.md` → 先 feat、再 ui、perf、fix，同类里新的在前，没有「（没编译）」这种括号，中英两段；清单里的 `summary` 是用「；」连成的一句。
4118. 右键 zip 里的 `KittyTools.exe` › 属性 › 详细信息 → 产品版本 `0.7.0+<构建号>.beta`；`build-release.ps1` 出的没有 `.beta`。
4119. （**用户点头以后**）带 `-Publish` → GitHub 上 `windows-beta` 标着预发布，`releases/latest` 仍是 mac 版；再发一版 → 附件还是那几个，都换成新的。

**关于页**

4120. 从上到下对着 mac 看一遍：图标、名字、胶囊、更新那一行、三个勾选框、两排链接、更新日志、致谢。更新那一行、摘要、勾选框之间都隔 8，链接的字和字之间隔 16，致谢行距 4、「许可全文」和旁边的字一样大；更新日志里这一版的圆点、「当前版本」跟着强调色走（设置 › 通用换一个看）。「检查更新」没成 → 红字写着原因，后面「重试」；已是最新 → 灰的实心圆勾。致谢里 KeepingYouAwake、Mos 两条没有「许可全文」，别的有，点开是记事本。
4121. 有新版本时录着屏 → 「更新并重新打开」是灰的，旁边「录制结束后再更新」；从托盘、提示上点更新 → 说同一句，录屏不断；停下录制 → 按钮马上能点。录音同样；录音条开着、还没开始不算。

**外部推送的例子**

4122. 设置 › 通用 › 其他 App 发来的提示 ›「怎么发」：第一条下面一行「更多例子」，点整行展开，行尾的 › 转 90°，五条都有标题、说明、「拷贝」、代码。讲述人念得出展开没展开。最后一条「别的程序」是光一个网址：填进能「打开网址」的程序（AutoHotkey 的 `Run`、Stream Deck 的「网站」）里跑 → 第一次问要不要接收，允许后出一条「Hello」；Win+R 和浏览器里开的照旧不认。
4123. PowerShell 那段拷出来跑 → 第一次问要不要接收，允许后出提示。
4124. 命令提示符那段同样；写进 `.bat`、`%` 写成 `%%` 也行。
4125. Claude Code 那段并进 `%USERPROFILE%\.claude\settings.json` → 它等你确认时出一条，带它说的那句英文；一轮跑完再出一条。项目在中文文件夹里也一样。
4126. Codex 那一行加在 `config.toml` 最前面 → 一轮跑完出一条。
4127. 设置里搜「Codex」「hooks」「PowerShell」→ 落到「怎么发」那一节。

**英文、无障碍**

4128. 界面换成 English 重开 → 关于页「View Logs」「Export Diagnostics…」、日志窗口的标题、选单、勾选框、空状态、诊断包的名字都是英文，放得下；日志里的话照旧。
4129. 讲述人走一遍日志窗口：每个控件念得到，一行念「时刻、功能、（警告 / 错误）、话」；只用键盘也走得完。Windows 10 上再开一遍。

## 5. 更新日志建议（主会话收进 `changelog.json` 的 0.7.0）

- feat · 关于（About）：设置 › 关于能「查看日志」「导出诊断包…」：按天、按功能记下每一步操作，不记内容；诊断包打成 zip 放到桌面，「反馈问题」会先导出一份
  / Settings › About adds View Logs and Export Diagnostics…: each step is logged by day and feature, never the content, and the diagnostics are saved to the desktop as a zip; Report a Problem exports them first
- feat · 更新（Updates）：「抢先体验」改成测试版：打开后收到测试版，一天可能有好几版，4 小时查一次；关于页的版本写着是哪一版测试版
  / Early Access now delivers beta builds: once it’s on, you get betas, possibly several a day, checked every 4 hours; the About page shows which beta you’re on
- feat · 提示（Notices）：设置 › 通用 › 其他 App 发来的提示 里多了「更多例子」：PowerShell、命令提示符、Claude Code、Codex、别的程序各一段，点一下拷贝
  / Settings › General › Notices from Other Apps adds More Examples: ready-to-copy snippets for PowerShell, Command Prompt, Claude Code, Codex, and other apps
- fix · 更新（Updates）：检查更新时一个下载站还停在旧版本，不再直接说已是最新：先回的那个站之后再等另一个站一会儿，取版本号大的
  / Checking for updates no longer reports You’re up to date when one download site still lists an older version: after the first site answers, it waits briefly for the other and uses the newer version
- fix · 更新（Updates）：录屏、录音时点更新不再把正在录的停掉，录完再更新
  / Updating no longer cuts off a recording in progress: finish recording first, then update
- fix · 更新（Updates）：更新下载卡住时会换另一个站；没更新成、没查成会写明是断网、磁盘满还是别的，能重试的带「重试」，关于页也留着原因
  / Stalled update downloads now switch to the other site, and when an update or a check fails you’re told why (no connection, a full disk, or something else), with Retry where it helps; the About page keeps the reason

括号里是 `scopeEn`；0.7.0 起每条写 `scope` 和 `scopeEn`，关于页和发布说明会显示。

## 6. `MAC-DIFF.md` 要加 / 要删，`AGENTS.md`、`PLAN.md` 要改

`MAC-DIFF.md` 删：

- 「关于页跳过了的版本照旧有「更新并重新打开」（mac 只给…）」：早就一样了。
- 「**抢先体验**（D5）：「有新版本」提示在预发布时多「（抢先体验）」几个字…」整条：现在两边都写「版本号 (构建号)」，也都记上次用的是哪个站。

`MAC-DIFF.md` 改：「**闪退记录**…「反馈」先选中它再开网页，同 mac」→「「反馈」先导出诊断包（里面是闪退摘要，不带原话）再开网页，同 mac；系统记下的原生崩溃也在摘要里」。

`MAC-DIFF.md` 加：

- **日志**：话是英文事件名（mac 是中文句子），「功能」那一列两边同名；文件在 `%LOCALAPPDATA%\KittyTools\logs`，不另进系统日志；崩溃记录在同一个文件夹，留 30 天。
- **诊断包**：mac 的 `Permissions:` 那一段换成 `State:`；桌面写不进去时存到临时文件夹。
- **测试版**：x64、ARM64 都发（mac 只发 Apple 芯片）；校验对不上时自己重查一次（mac 让用户重试）。
- **「已更新到 x」**：普通语气，mac 是绿色的「成功」（Windows 的提示没有这一档）。
- **检查更新没成的原因**：按种类写一句中文 / 英文，mac 写系统给的原话。
- **外部推送的例子**：五段是 PowerShell、命令提示符、Claude Code、Codex、别的程序（mac 是终端、Claude Code、Codex、快捷指令和别的 App）。

已经直接改在 `MAC-DIFF.md` 里的：关于页那两句、退出时和关机时装更新、动画表情的格子两处。

`MAC-DIFF.md` 改：「**升级保持中文**…没走 App 内更新的（安装包装的）单独提示一次，mac 只在「已更新到」那座岛里说」→ 最后这半句删掉：那句话接在「已更新到 x」后面，安装包升上来的也出，同 mac。

`HANDTEST.md` 里跟不上的旧条目（我没动，合并后一起改）：

- 825：取消以后不再提示「已取消更新」，进度收掉就完。
- 857：跳过以后 设置 › 关于 写「已跳过新版本 x」，后面「取消跳过」「更新内容」，没有「更新并重新打开」。
- 858、860：后台下着时托盘照旧是「更新到 x…」，不写「正在下载」；下完关于页写「新版本 x 已下载好」，按钮是「更新并重新打开」（没有「现在重新打开」）。
- 2638：同样，后台下着时托盘不写「正在下载 37%」。
- 2654：「现在也有英文界面了……」接在「已更新到 x」的第二行（这一版改了什么；现在也有英文界面了……），安装包升上来的也是这一条，按钮是「看更新了什么」，不另弹一条。

改了名的日志事件（别处提到时跟着改）：`notes.backup-*` → `backup.notes-*`，`notes.recovery-*`、`notes.newer` → `recovery.notes-*`，剪贴板识字的 `ocr.*` → `clipboard.ocr-*`（截图识字还是 `ocr.*`）。

`AGENTS.md`：

- 红线「日志和错误信息里不出现剪贴板内容、原文、译文、URL、请求头、密钥」换成：「**日志只记发生了什么、多少、多久、哪一种**，不记剪贴板内容、原文译文、搜的词、便签、片段、**文件名和路径、窗口标题**、网址、请求头、密钥。别的程序写 exe 名（`Log.Exe`）；错误写 `Log.Error("…", ex)`（只有类型和错误码），不写 `ex.Message`；给用户看的错误信息里同样不出现网址、请求头、密钥。
  一行是 `Log.Info("<前缀>.<事件> 键=值")`，前缀登记在 Core `LogAreas`。单测 `LogContentTests` 扫源码守着；名字像内容、其实不是的，写一行 `// 日志可记 <名字>：<为什么>`。每个用户动作、后台活、出错各一行，高频的只记开始、结束和汇总。」
- 每批自查第 6 条「新加的日志里没有…」后面加「（`LogContentTests` 过了）」。
- 「**预发布**（抢先体验，PLAN-v35 D5）…」整条换成：「**测试版**（抢先体验，PLAN-v58 §2、`build-beta.ps1` 文件头）：只在固定标签 `windows-beta` 的 release 上，跑 `windows/build-beta.ps1` 看过、**用户点头**以后带 `-Publish` 发；版本号不动、不写 `changelog.json`、不上 GitCode。提交标题会给用户看，写成用户看得懂的话。没有「转正」：照常发同号的正式版。不再发 `windows-v*-beta.N`。」
- 常用命令加一行 `pwsh windows/build-beta.ps1   # 测试版：编、打包、拼清单和说明，不传`。

`PLAN.md`：「**日志**：…留 7 天…」后面加「四列（时刻、级别、功能、话），加起来 50 MB、一天 20 MB，规矩见 `AGENTS.md`」；§「更新检查」里「读 releases?per_page=20…」那条过时了：先读 GitHub 和 GitCode 上的清单，都不行才读列表。

## 7. 细节核对表（规格逐条 → 代码在哪 / 为什么不一样）

行号是 `c83c549e`（照复查改的那次提交，之后没再动代码）的。`✓` = 和 mac 一样。

### I1 日志文件和一行的样子

| 规格 | 代码 | 对没对上 |
|---|---|---|
| 一天一个文件 `kitty-yyyyMMdd.log`，在 `logs\` | `LogLine.cs:130`、`Log.cs:107` | ✓ |
| 四列、Tab 隔开；时刻是本地时间、23 个字符 | `LogLine.cs:24`、`:55`、`:58` | ✓ |
| 话里的换行和 Tab 换成空格 | `LogLine.cs:27`、`:98` | ✓，U+2028 这几种也算换行 |
| 读回来：最多切三刀、四段、时刻 23 个字符、级别认得 | `LogLine.cs:64` | ✓；另认升级前的旧行（`:78`） |
| 「功能」是哪些 | `LogAreas.cs:14`、`:50` | 名字同 mac；mac 在调用处写，这里按前缀查表 |
| 留 7 天，今天算一天 | `LogLine.cs:117`、`:140` | ✓ |
| 加起来 50 MB：先删日期比今天晚的，再删最旧的，今天的不删 | `LogLine.cs:119`、`:140` | ✓ |
| 一天 20 MB，写满补一行、当天不再写 | `LogLine.cs:122`、`:196` | ✓；那一行叫 `log.full` |
| 不是 `kitty-<8 位日期>.log` 的不碰 | `LogLine.cs:133` | ✓；`crash-*.log` 另按 30 天清（`:168`） |
| 换日时换文件、清一次；写失败关掉、下一行再开 | `Log.cs:81`、`:92`、`:130` | ✓ |
| 只有正常启动的 App 写 | `Log.cs:35` | 换个做法：自检开关下也写，归「自检」（§2 第 6 条）；单测不写 |
| 同时进系统日志 | — | 不做（§2 第 2 条） |

### I2 不记内容

| 规格 | 代码 | 对没对上 |
|---|---|---|
| 别的 App 记 bundle id | `Log.cs:46` | 换成 exe 名 |
| 出错只记域和错误码 | `Log.cs:64` | ✓，异常类型 + HResult |
| 单测扫每条日志，可疑的词 | `LogContentTests.cs:18`、`:52` | ✓，另加 uri、message、folder、file、exception；单独一个 `error` 同样算 |
| `.count` 结尾这类放过 | `LogContentTests.cs:28` | ✓，换成 `Count`、`Length`、`HResult`、`nameof`、`LogName`、`SourceOf` |
| 真要记的写「日志可记：理由」 | `LogContentTests.cs:32` | 写法多一个名字：`// 日志可记 <名字>：<理由>`，管整个文件 |
| 自检：假源码扫得出来 | `LogContentTests.cs:87` | ✓ |
| `Log.caseName`：枚举不带关联值 | — | 用不着：C# 的枚举没有关联值 |
| （Windows 加）每个前缀都登记过 | `LogContentTests.cs:59` | mac 靠编译器 |

### I3 记到哪些地方

| 规格 | 代码 | 对没对上 |
|---|---|---|
| app：启动 | `Log.cs:42`、`ShellLog.cs:68` | ✓；多带管理员、远程桌面、装法、开机自启 |
| app：授权给了哪些 | `ShellLog.cs:123` | Windows 没有这几项授权，只有麦克风：启动那一行和诊断包都写 |
| app：屏幕，变了再记 | `ShellLog.cs:69`、`:110` | ✓ |
| app：睡、醒、锁屏、解锁、切走切回 | `ShellLog.cs:101`、`:104` | ✓；多一行改时间（`:107`） |
| app：菜单选了哪一项 | `TrayMenu.cs:483`、`:513` | ✓ |
| app：快捷键 → 动作；从别处来的动作 | `ShellRuntime.cs:1955`、`:1959` | ✓ |
| app：设置 键 = 值 | `ShellLog.cs:148` | ✓；mac 的键名，Windows 自己的写自己的名字；网页搜索、翻译服务、状态、提醒这几张列表不记 |
| app：每条提示记模板原句 | `Notice.cs:1088`、`:1092`、`:1096` | ✓；外面推来的不在这里记 |
| app：面板出现、收起 | `OverlayWindow.cs:293`、`:337`、`HomePanel.cs:229`、`:332` | ✓，带是哪个面板；`restore=False` 是点了别处、失焦 |
| app：粘贴到哪个 App | `Paster.cs:81` | ✓ |
| app：导出诊断包、没导出 | `Diagnostics.cs:28`、`:34` | ✓ |
| app：退出 | `ShellRuntime.cs:1698`、`:1728` | ✓ |
| hotkeys：重新注册、没注册上、停用 | `HotKeys.cs:113`、`:269`、`:200` | ✓ |
| clipboard：记下 | `ClipboardStore.cs:521`、`:537` | ✓；图片没存成是 E |
| clipboard：跳过的原因 | `ClipboardService.cs:203`、`:212`、`:225`、`:235`、`:240`、`:261` | ✓；太大的不写多大 |
| clipboard：粘贴 N 条 | `ClipboardPanel.xaml.cs:1959`、`:2013` | ✓；拷贝也记（`:2212`） |
| clipboard：后台识字 | `OcrQueue.cs:68`、`:74` | ✓；事件叫 `clipboard.ocr-*`，截图识字还是 `ocr.*` |
| snippets：展开到哪、有没有光标；没展开的原因 | `SnippetTyping.cs:141`、`:169`、`:105`、`:112`、`:118`、`:125` | ✓ |
| launcher：执行；translate：一次翻译、每个服务的结果 | — | **launch 块写**（说好的，它的分支里已经有 `launcher.execute`） |
| screenshot：开始、选区、工具栏、H、结束 | `ScreenshotSession.cs:186`、`:605`、`:1312`、`SelectionOverlayWindow.Chrome.cs:472`、`:811` | ✓；拷贝色值是 `result=color` |
| screenshot：拷进剪贴板（文件 / 图像） | `ScreenshotOutput.cs:79`、`:65` | ✓；写尺寸，不写 KB（图是谁来读才编码） |
| screenshot：快速保存、另存为 | `ScreenshotOutput.cs:216`、`:254`、`:264`、`:272` | ✓ |
| screenshot：识字、扫码的个数 | `ScreenshotSession.cs:1397`、`OcrService.cs:139` | ✓ |
| screenshot：钉图 | `PinWindow.cs:1359`、`:1400`、`:1403` | ✓ |
| screenshot：延时、历史、晾衣绳 | `DelayedShot.cs:50`、`ShotHistoryWindow.cs:354`、`Clothesline.cs:755` | ✓ |
| screenshot：上传 N 字节 | — | upload 块写（前缀 `upload` 登记好了） |
| record：准备、开始、暂停、继续、结束 | `RecordingHost.cs:211`、`:305`、`:126`、`:117`、`:479` | ✓；带倒数几秒，麦克风没授权另记一行（`:255`）；流自己停了的走「没开起来 / 没有文件」两行（`:235`、`:425`） |
| 录音同 | `AudioHost.cs:222`、`:274`、`:288`、`:421` | ✓ |
| notes：新建、归档、删、清空 | `NoteStore.cs:270`、`:330`、`:342`、`:384` | ✓ |
| reminders：到点、推迟、离开时压着的、暂停 | `ReminderCenter.cs:536`、`:824`、`:144`、`ReminderCenter.Calls.cs:107` | ✓；离开、回来那两行 island 块写（它重写了那个函数） |
| statusScreen：进不去、退出 | `StatusScreenHost.cs:222`、`:816` | ✓ |
| keepAwake、bluetoothSnooze、appShortcuts、右键、links | `KeepAwakeHost.cs:162`、`:145`、`BluetoothSnoozeHost.cs:175`、`:235`、`MenuReader.cs:180`、`ExplorerMenuHost.cs:585`、`:728`、`PublicLinks.cs:536`、`:402`、`:419` | ✓；自动停、连回几个外设是 input 块的新功能，由它记 |
| storage：备份、导出、导入 | `BackupRunner.cs:94`、`:99`、`ArchiveService.cs:517`、`:386`、`:392`、`NotesBackup.cs:171`、`:326` | ✓；便签库的备份和恢复也归这里（`backup.notes-*`、`recovery.notes-*`） |
| sync：开、一轮、停下 | `SyncFolder.cs:119`、`:543`、`:545`、`:514`、`SyncRunner.cs:392`、`:532` | ✓；刹车原来就有 |
| update：检查（谁触发）、没成、安装、换好重开、没装成、换站 | `UpdateService.cs:253`、`:260`、`AutoUpdater.cs:277`、`:347`、`:453`、`:578`、`UpdateHttp.cs:95` | ✓ |
| 没做成的是 E，兜住了的是 W | `NoteStore.cs`、`NotesBackup.cs`、`BackupRunner.cs`、`EmojiPack.cs` 等 | ✓ |
| 高频的不逐个记，没有「详细日志」开关 | — | ✓ |
| 设置的值写成什么 | `SettingLog.cs:18` | ✓；列表改了记 `<changed>`（§2 第 3 条） |
| 启动台、程序坞、触控板、菜单栏收纳、键位映射、转文字 | — | Windows 没有这些功能 |

### I4 日志窗口

| 规格 | 代码 | 对没对上 |
|---|---|---|
| 标题「日志」，860 × 560，最小 640 × 360 | `LogWindow.cs:61`、`:154`、`:156` | ✓ |
| 记住位置大小，没记过摆在正中；只有一扇；关掉就放掉 | `LogWindow.cs:535`、`:553`、`:164`、`:203`、`:175` | ✓ |
| 顶上一条：间距 10，左右 12、上下 10 | `LogWindow.cs:96` | ✓ |
| 日期选单，新的在前，一天都没有时不出 | `LogWindow.cs:65`、`:259`、`:288` | ✓ |
| 功能选单：「全部功能」+ 那天有的，按 id 排 | `LogWindow.cs:75`、`:332` | ✓ |
| 「只看问题」；搜索框最宽 220 | `LogWindow.cs:86`、`:88`、`:104` | ✓ |
| 上下各一条细线 | `LogWindow.cs:117` | ✓ |
| 一行三列、间距 10：时刻等宽、功能宽 76、话 | `LogWindow.cs:419` | ✓ |
| W 橙、E 红 | `LogWindow.cs:445` | ✓ |
| 读屏一行一句 | `LogWindow.cs:414` | ✓；多念「警告」「错误」 |
| 没选中时跟着滚，选中了不跟 | `LogWindow.cs:378` | ✓ |
| 两种空状态，图标是文档 + 放大镜 | `LogWindow.cs:377` | 图标是普通的文档，没有放大镜 |
| 底下一条高 36：N 行、拷贝、显示、导出 | `LogWindow.cs:121`、`:122`、`:126`、`:127` | ✓；「在资源管理器中显示」 |
| 每秒接着读，只读到最后一个换行 | `LogWindow.cs:196`、`LogLine.cs:229` | ✓ |
| 过零点多出来的那天插到最前、跟过去 | `LogWindow.cs:243`、`:259` | ✓ |
| 最多最后 20,000 行；大文件先读最后 20,000 × 200 字节 | `LogLine.cs:223`、`:226` | ✓；开着时不再往前丢（§2 第 7 条） |
| 筛选：话和功能都找，不分大小写 | `LogLine.cs:260` | ✓ |
| 拷贝原样几行、记进剪贴板历史 | `LogWindow.cs:499`、`:502`、`:518` | ✓；按第几行取，内容一样的不会一起拷走 |
| 话能选一段拷走 | `LogWindow.cs:462`、`:468` | 先点一下选中那一行，再拖着选（§2 第 7 条） |
| 显示那天的文件，没有就开文件夹 | `LogWindow.cs:522` | ✓ |
| 功能的标题用设置里那一页的名字 | `LogAreas.cs:72` | ✓；多「顶部胶囊」「自检」 |

### I5 诊断包和「反馈」

| 规格 | 代码 | 对没对上 |
|---|---|---|
| 名字、重名接「 2」、里面一个同名文件夹 | `DiagnosticsPackage.cs:22`、`:104`、`:107` | ✓ |
| 存到桌面、选中、不上传 | `Diagnostics.cs:29`、`:50` | ✓；桌面写不进去放临时文件夹 |
| `logs/` 全部日志原样 | `DiagnosticsPackage.cs:118`、`:154` | 只收四列的新行，0.6.0 写的旧行不进包（§2 第 23 条）；`crash-*.log` 不进包（里面有异常原话） |
| `crashes.txt` 七天内，没有写一句 | `DiagnosticsPackage.cs:17`、`:35`、`:56` | ✓；自家记的 + 系统记的，最多 5 条 |
| `environment.txt` 四段 | `DiagnosticsPackage.cs:25` | `Permissions:` 换成 `State:` |
| 三句提示 | `Diagnostics.cs:18`、`:30`、`:35` | ✓ |
| 入口：关于页第二排、启动器两条（「关于」后面）、日志窗口；不进菜单 | `SettingsWindow.About.cs:11`、`LauncherActions.cs:253`、`:254`、`LogWindow.cs:127` | ✓ |
| 三句悬停说明 | `SettingsWindow.About.cs:15`、`:19`、`SettingsWindow.cs:5412` | ✓ |
| 三处「反馈」先导出，成没成都往下走 | `SettingsWindow.cs:5411`、`CrashLog.cs:121`、`Diagnostics.cs:38` | ✓ |
| 正文多一句诊断包在哪 | `FeedbackLink.cs:87`、`:93` | ✓；没导成时不说（§2 第 10 条） |

### I6 测试版频道

| 规格 | 代码 | 对没对上 |
|---|---|---|
| 固定标签、一份清单、附件名不带版本号，只在 GitHub | `UpdateManifest.cs:51`、`:53`、`:156` | ✓；两个架构 |
| 构建号 = 打包时的 UTC「年月日.时分」，正式版也写 | `build-release.ps1:33`、`UpdateReleases.cs:71` | ✓；写在 exe 的「产品版本」里 |
| 清单的 `build` 不对就当没有；测试版清单必须有 | `UpdateManifest.cs:79`、`:137` | ✓ |
| 先比版本号，一样比构建号，哪边没有就当一样 | `UpdateReleases.cs:52` | ✓，期望值照 `UpdaterTests` |
| 开着时两份一起问、取新的，一样新取正式版；正式版没问到用测试版 | `UpdateReleases.cs:124` | ✓ |
| 关着时不问测试版清单；列表里跳过草稿、预发布 | `UpdateReleases.cs:124`、`:95` | ✓ |
| 一天一次 / 4 小时一次；启动后 10 秒、每半小时看一眼；睡醒马上看 | `UpdateReleases.cs:46`、`UpdateService.cs:34`、`:183`、`:180` | ✓ |
| 写成「版本号 (构建号)」；跳过、提示过按它记 | `UpdateReleases.cs:35`、`UpdateService.cs:61`、`:393` | ✓ |
| 查到一半拨了开关：不算，再查 | `UpdateReleases.cs:208` | ✓ |
| 关掉：发现的、下好的、正在后台下的都扔掉，再查一次；装上的不降级 | `UpdateService.cs:443`、`AutoUpdater.cs:177` | ✓；跳过这个版本、取消勾「退出时安装」、又出了更新的一版、这一版撤了也走同一处 |
| 用到「发现的那一版」都按此刻的开关过一遍 | `UpdateReleases.cs:223`、`:229`、`UpdateService.cs:51`、`:381` | ✓ |
| 测试版胜出时不记从哪个站来的 | `UpdateService.cs:315` | ✓ |
| 装之前连构建号一起核；退出时装先看磁盘上那份 | `UpdateFlow.cs:133`、`AutoUpdater.cs:396` | ✓ |
| 导入打开它时橙字说 | `ImportReview.cs:58` | ✓ |
| 脚本：工作区干净、没推送只提醒、构建号要比线上的大 | `build-beta.ps1:44`、`:54`、`:67` | ✓ |
| 脚本：「改了什么」从上一版测试版的提交算起，没有就最近的正式版标签；去掉起点里同名的 | `build-beta.ps1:74`、`:83`、`:95` | ✓ |
| 脚本：feat、ui、perf、fix 的顺序，用「；」接成 `summary`，全部列在说明里 | `build-beta.ps1:103`、`:108`、`:125` | ✓ |
| 脚本：说明中英两份；版本号不动、不查更新日志 | `build-beta.ps1:129`、`build-release.ps1:65` | ✓ |
| 脚本：核地址 = 要传的文件；包先传、清单最后；传完核线上的 | `build-beta.ps1:118`、`:171`、`:176` | ✓ |
| 脚本：只看不传的模式 | `build-beta.ps1:152` | 反过来：默认只看（§2 第 15 条） |

### I7 两个下载站

| 规格 | 代码 | 对没对上 |
|---|---|---|
| 一起问；头一份到了再等 2 秒；取大的，一样新用先到的 | `UpdateReleases.cs:156`、`UpdateService.cs:314` | ✓ |
| 先回来的认不出、404、出错就等另一个，不用等满 | `UpdateReleases.cs:156` | ✓ |
| 都不行读 API 列表 | `UpdateReleases.cs:84` | ✓ |
| 一个请求最多 15 秒 | `UpdateHttp.cs:24` | ✓ |
| 下更新包：60 秒没来数据就断、换另一个站；自己取消的，下次先试另一个站 | `UpdateDownload.cs:11`、`:71`、`UpdateHttp.cs:88`、`AutoUpdater.cs:235` | ✓ |

### I8 关于页

| 规格 | 代码 | 对没对上 |
|---|---|---|
| 图标 128、名字 28 粗 | `SettingsWindow.cs:5308`、`:5315` | ✓；字体不是圆的，Windows 没有 |
| 胶囊「版本 x」，测试版带构建号 | `SettingsWindow.cs:5329` | ✓ |
| 更新那一行最矮 24 | `SettingsWindow.cs:5336` | ✓ |
| 三个勾选框，抢先体验的副标题 | `SettingsWindow.cs:5340`、`:5377` | ✓；和更新那一行一组、隔 8（`:5338`），勾选框之间是系统自己的 |
| 两排链接、间距 16 | `SettingsWindow.cs:5401`、`:5432` | ✓；链接没有内边距（`SettingsWindow.About.cs:27`） |
| 更新那一行的几种样子 | `SettingsWindow.cs:5555` | ✓；没有「已装好，现在重新打开」（Windows 装完直接重开）；检查没成写原因、带「重试」（`:5696`） |
| 检查的状态全 App 一份；正查着时再点不另起一次 | `UpdateService.cs:152`、`:210` | ✓ |
| 从关于页点的，进度写在页上；别处点的出提示；下完了不能取消 | `SettingsWindow.cs:5582`、`AutoUpdater.cs:635` | ✓ |
| 摘要最多两行；换不了原地的写原因，上次没装上的写红字 | `SettingsWindow.cs:5657`、`:5646`、`:5672` | ✓ |
| 录着时不更新 | `SettingsWindow.cs:5613`、`:5632`、`AutoUpdater.cs:71`、`:113` | ✓；反过来那一半（正在更新时不开录）camera 块写了 |
| 跳过了的版本 | `SettingsWindow.cs:5602` | ✓ |
| 换了版本号以后说「已更新到 x」：这一版改了什么 +「看更新了什么」，安装包升上来的也说 | `AutoUpdater.cs:456`、`:464` | 语气是普通的（§2 第 24 条） |
| 更新日志：这一版的圆点和「当前版本」跟着强调色；条目的「范围」字重中等 | `SettingsWindow.cs:5853`、`:5882`、`:5979` | ✓；0.6.0 及以前的没有范围 |
| 更新那一行切换时淡入；更新日志的 › 转 90° | `SettingsWindow.cs:5724`、`:6010` | ✓ |
| 环境信息的渠道 Dev / Beta / Release | `FeedbackInfo.cs:22` | ✓ |

### I9 外部推送的「更多例子」

| 规格 | 代码 | 对没对上 |
|---|---|---|
| 默认收起、整行能点、› 转 90° | `SettingsWindow.ExternalNotices.cs:128`、`:161` | ✓ |
| 每条：标题、说明、「拷贝」、等宽代码；上下 4、间距 6、代码内边距 8 | `SettingsWindow.ExternalNotices.cs:172`、`:178`、`:179`、`:183` | ✓ |
| 拷贝记进剪贴板历史 | `SettingsWindow.ExternalNotices.cs:196` | ✓ |
| 网址方案跟着装的这一份走 | `SettingsWindow.ExternalNotices.cs:151` | ✓ |
| 每一条的内容 | `NotifyExamples.cs:21`、`:23`、`:25`、`:36`、`:38` | 换成 Windows 的，五条（§2 第 21 条） |
| 搜索词 | `SettingsIndex.cs:427` | ✓；「快捷指令」不加 |
| 单测：网址都拆得开、那段 JSON 合法 | `NotifyLinkTests.cs` `SettingsExamplesWork` | ✓ |

### I10 动画表情的缩略图

| 规格 | 代码 | 对没对上 |
|---|---|---|
| 缩略图挪到线上、第一次用到时下；没下好时垫系统表情 | `AnimatedEmojiPicker.cs:67`、`:342` | 先不做（§2 第 22 条）：格子里一直是系统表情 |

### I11 致谢

| 规格 | 代码 | 对没对上 |
|---|---|---|
| Fluent Emoji、Noty + 「许可全文」 | `SettingsWindow.cs:5446`、`:5460` | ✓；几条一组、行距 4，「许可全文」和旁边的字一样大（`SettingsWindow.About.cs:58`） |
| KeepingYouAwake、Mos：只借思路，没有「许可全文」 | `SettingsWindow.About.cs:40` | ✓ |
| Rectangle | — | windows 块带许可文件加了 |
| 触控板手势、Ice、Thaw | — | Windows 没有这两个功能 |
