# Kitty Tools Windows 版：第四十五版方案（PLAN-v38 块 7：插件、资源管理器右键、提示和其他）

2026-12-11。PLAN-v38 §2 块 7：mac 0.11.0 第 2、3、4、5、21、22、23、25、29、39、45 条，第 26 条里便签墙捏纸 / 快速记一条飞进那叠 / 任务方框弹一下 / 提醒闹钟晃两下，
第 35 条顺手看顶部胶囊接拔显示器，第 47 条里 `5e563b04` 那一批；加上开工后用户追加的「整个样式和布局都要对齐 macOS」（PLAN-v38 §0）里块 7 那一片：
主界面、顶部胶囊、便签各窗口、提醒、状态屏、App 快捷键面板、保持唤醒等插件自己的窗口。

**状态：审查方在 Mac 上写，一行没编译、没跑单测、没上机**（同 PLAN-v29–v37）。分支 `claude/win-v38-misc`（从 `claude/win-v38` 切、并了 `a7afdcdf`），
交接 R240–R247，手测 3220–3289。`REVIEW.md`、`HANDTEST.md`、`MAC-DIFF.md`、`STATUS.md`、`changelog.json`、`Directory.Build.props` 不碰，主会话并的时候照 §3–§6 收。

- 对照的 mac：本地 `refs/heads/macos`（0.11.0），提交号见各条。路径相对 `windows/`。
- 设置同步表：**Shared +14**（finderMenuCopyTo、finderMenuTranslateText、finderMenuPin、十个 finderMenuTop…、finderMenuIcons；`SettingsSyncTests` 116 → 130），**C 组 +0**。
  新加的 ExternalNotices / ExternalSources / ExternalSound / KeepAwakeApps 都是这台电脑自己的（同 mac 不注册默认值 / localKeys），不进同步表。

## 1. 逐条对照

| mac 0.11.0 | mac 提交 | Windows 原来 | 怎么做 | R | 规模 |
|---|---|---|---|---|---|
| 2 别的程序推提示上岛（issue #78） | `b2d2301d` `a1f0d600` `afc26c64` `4d5b5bd5` | 没有 | **换成 Windows 的做法**：kittytools://（Dev kittytools-dev://）登记在 HKCU，只在开关开着时登记；按父进程认发送方。字段、挡法照 mac，见 §2 第 1–6 条 | R241 | 中 |
| 3 日程开始时像提醒那样出 | `6e454d02` N6 | 没有「下一个日程」（日历接口要包标识） | **不跟**（PLAN-v38 已定的前提）：MAC-DIFF 照旧 | — | — |
| 4 开会、通话时提醒按专注那一档 | `6e454d02` N6 | 提醒没有「专注模式开着时」那一档（认不出专注模式，PLAN-v30 §2） | **照做**（复查时主会话定）：别的程序在用麦克风按系统隐私记录认（ConsentStore，`Reminders/MicrophoneUse.cs`，本 App 不算、停下 25 秒内照算）；设置 › 提醒「开会、通话时」一个选单（只挂在顶部胶囊上 / 先不提醒，开完再响 / 照常提醒），详情页「开会、通话时也照常提醒」；Shared +2（`ReminderCenter.Calls.cs`、`SettingsWindow.Reminders.cs:126-155`、Core `ReminderCalls.cs`） | 复查 | 中 |
| 5 保持唤醒「这些 App 开着时」 | `6e454d02` N7 | 没有 | **照做**：exe 名单，名单不空时每 5 秒拍一次进程快照（Windows 没有进程起停的通知），见 §2 第 8 条 | R242 | 小 |
| 21 访达右键收短，每项三选一，设置页是菜单预览 | `9aa606bc` `d3be0f7b` `a9990d62` | 全收在一个「Kitty Tools」级联里，设置页每项一个开关 | **照做**：每项第一层 / 收进 / 不显示（finderMenuTop<名字>，默认同 mac），第一层一项一个静态动词；设置页「右键 [文件 \| 图片 \| 压缩包 \| 空白处] 时：」+ 预览 + 每项一行；解压后移到回收站挪进「高级」 | R240 | 中 |
| 22 移动 / 复制到列外接盘 | `5647cab4` D1 | 点了直接弹选文件夹框（PLAN-v33 §2 第 8 条） | **照做**（复查 C §7.1 #13 #67）：「移动到 ▸」「复制到 ▸」改成级联，列桌面、文档、下载、最近选过的 3 个、插着的 USB 外接盘，最后「选择文件夹…」；插拔时（WM_DEVICECHANGE）重写 | 复查 | 中 |
| 22 图片右键「翻译图中文字」「钉到屏幕」 | `5647cab4` E1 E2 | 没有 | **照做**：只选一张图时出翻译（MultiSelectModel = Single，翻译关着不出）；钉图一次最多 5 张、依次错开 | R240 | 小 |
| 23 能关掉菜单图标（issue #85） | `10d837a8` | 只有「Kitty Tools」那一行带 exe 图标 | **照做**：finderMenuIcons（默认开）；开着时第一层每项和「Kitty Tools」带 exe 图标，关掉一个都不带 | R240 | 小 |
| 25 有新版本时先写一句改了什么 | `75fdf28e` N4 | 只写版本号 | **照做**：清单加 summary / summaryEn，App 按界面语言挑一句（Core UpdateNotes）；「有新版本」提示、关于页露出来 | R243 | 小 |
| 26 便签墙拖着像捏着纸 | `309e3854` `1d07ba73` | 拖着的立正跟手 | **照做**：swing 曲线、按手速和按的位置歪 | R244 | 小 |
| 26 快速记一条飞进屏幕边那叠 | `866e0d26` `1d07ba73` | 存好出「已记下」 | **照做，一半**：Win32 分层小窗当纸条飞进药丸、那一道弹出；纸条上不写字、无阴影，药丸窗口不鼓（§6） | R244 | 中 |
| 26 任务方框弹一下、对勾画出来 | `9686a467` `816fac93` | 直接换字 | **照做**：点方框时盖一块同字的小视图弹一下，☑ 从左往右露出来 | R244 | 小 |
| 26 提醒到点闹钟晃两下 | `7ec614cc` G4 | 挂着的提醒图标是 ⓘ | **照做**：挂着的提醒换成闹钟（同胶囊倒数的 AlarmGlyph），弹出、换内容、催促时绕中心晃两下 | R244 | 小 |
| 29 停在两边的活动上鼓开；展开前先一缩 | `45675a40` | 胶囊停上去只换正在播放的右边 | **照做一半**：停上去两边各鼓 12、往下 5；展开前那 85 ms 的一缩不跟（§2 第 11 条） | R246 | 小 |
| 29 岛上展开的卡片铺满岛的宽度，来源行加细线 | `745898d3` | — | **不适用**：只在刘海屏上（卡片至少铺满刘海 + 64）；顶部胶囊对的是没有刘海的那颗。来源那一行 Windows 写在说明最后一行（§2 第 4 条） | — | — |
| 35 外接屏拔掉再接回岛留在外接屏顶上（issue #84） | `c3572e3d` | 胶囊所在的屏没了才挪（每秒看一次） | **照做**：WM_DISPLAYCHANGE 后 1 秒、3 秒各按现在的屏重摆提示 / 胶囊 | R246 | 小 |
| 39 App 快捷键面板半透明卡在屏上 | `52c83d2e` | 各栏依次淡入（每栏晚 22 ms） | **照做**：mac 用户拍板去掉逐栏浮现，排好后整块淡入 | R247 | 小 |
| 45 停用平滑的程序里鼠标照样反向（issue #89） | `594bb9fc` | 停用 = 不平滑也不反向 | **照做**：停用只是不平滑、反向照旧；我们自己的截图框选 / 长截图照旧整个放过（按物理方向换层） | R245 | 小 |
| 47 第七轮体检第 4 批（外壳、提醒、触控板、设置） | `5e563b04` | — | 24 处逐处对：**6 处照做**（见下表）、4 处已有、13 处不适用（触控板、安全输入、启动台、访达 ⌘X ⌘V、日程、hdiutil、mac 的编译警告）、**1 处不跟**（U5 后一半） | R247 | 小 |
| PLAN-v38 §0 整体对一遍 mac | — | — | 便签各窗口、提醒和状态屏的窗口、主界面 / 顶部胶囊 / App 快捷键面板各一份对照，结果见 §1.2 | R247 | 大 |

### 1.1 `5e563b04` 里照做的六处（R247）

| mac | Windows 改了什么 |
|---|---|
| U2「恢复默认」不清主界面里放的命令 | `SettingsIndex` 的 general.homeTiles 去掉 HomeCommands（`PlanV29HomeTests` 跟着改） |
| E13 延时截图倒数中进了状态屏 | `DelayedShot.CaptureAsync`：数完时状态屏开着就不开框选（状态屏吞了 Esc） |
| U11 状态屏里屏幕边的滚轮 | `ScrollHook` 认屏幕边那一格前看 `StatusScreenHost.Active`，`SmoothScrollHost.EdgeScrolled` 再挡一次 |
| U10「自动下载动画表情」搜得到 | `SettingsIndex` 加 statusScreen.emojiDownloads；`AddEmojiPackToggle` 返回卡片，状态屏页挂锚（提醒页同一个设置不挂） |
| E13 框选中同步落下快捷键 | `HotKeys.RegisterAll` 框选中（`ScreenshotSession.IsActive`）只注销不注册，框选结束照常注册 |
| U5「上次意外退出了」不顶掉手上的提示 | `CrashLog` 的计时器：`NoticeHost.HoldsOutside` 时每秒再看、最多 30 秒 |

不跟：U5 后一半（更新走 GitCode 的人「反馈」换成拷贝崩溃信息）——Windows 没有记住的「站」，出提示（启动 8 秒）时还不知道这次走哪个站（12 秒第一次检查才知道），
改动面大、用的人少；写进 MAC-DIFF。

### 1.2 整体对一遍 mac（PLAN-v38 §0）

三份对照由这一块的子任务做，各自的逐项表、做不到的原因在交接备注里（主会话并的时候照这一节和 §6 收）：

- **便签各窗口**（快速记一条、全部便签 + 便签墙 + 编辑卡、屏幕边那叠、浮动便签）：见本节末尾「便签」。
- **提醒和状态屏的窗口**（到点卡片、边框、全屏；状态屏的全屏面板、选状态的面板）：见「提醒、状态屏」。
- **主界面、顶部胶囊、App 快捷键面板**：见「主界面、顶部胶囊、App 快捷键」。
- 保持唤醒、平滑滚动、睡眠关蓝牙、资源管理器右键这几个插件**没有自己的窗口**（只有设置页，归块 6 的设置窗；提示走顶部胶囊 / 底部提示）。

（三份对照的结果在 §8。）

## 2. 替用户定的

**外部推送（R241）**

1. **认发送方 = 起「KittyTools.exe --link 网址」的父进程**（mac：苹果事件的审计令牌）。系统打开网址时，调用 ShellExecute 的那个进程就是父进程；在 `Program.Main`、单实例之前当场认（它可能马上退出）。
   - 父进程已经退出、或者进程号被别人接着用了（它比我们起得晚）：同 mac「发完就退出的」，算**命令行**；
   - 读不了它的位置（受保护的进程）、系统替别人打开网址的中转进程（svchost、RuntimeBroker、sihost、dllhost…，商店应用、系统界面打开网址时；
     **explorer、rundll32 也算**——Win+R、.url、快捷方式、`explorer.exe <网址>` 都是它们转手，允许一次 = 全放行，复查 A2）：**认不出，不理**；
   - **浏览器一律不认**：exe 名在表里（Edge、Chrome、Firefox、Brave、Opera、Vivaldi、Arc、WebView2 宿主和国内几家），或者登记在 StartMenuInternet、
     https 默认打开方式、RegisteredApplications 里能开 http / https 的（复查 A9）；**认出是浏览器在 `Program.Main` 里直接退出**，不把退出了的 Kitty 拉起来（复查 A8）；
   - **控制台程序**（exe 的 PE 头子系统是 3：cmd、PowerShell、python、node、各种命令行工具和 AI 工具的钩子）都算「命令行」一个来源——mac 是「不在 .app 里的」，Windows 没有 .app，按子系统认最接近；
   - **签名有效的按发行商 + exe 名认**（`pub:<发行商>:<exe 名>`，WinVerifyTrust 验过的那张签名的名字，`PublicLinks.Signer.cs`；同 mac 有团队的按团队 + bundle id）：
     Squirrel 这类每次更新换一个带版本号文件夹的不重问（复查 C §7.2 #54）；没签名、验不过的（含目录签名的系统程序）按 exe 的完整路径认（`app:<路径>`）。名字取文件说明。
   - **带 `--link` 的启动只认「--link 网址」正好两个参数**，`Program.Main` 第一步就认，别的开关（--quit、--uninstall-cleanup、--explorer、更新自检）一律不看
     （复查 A1，高危：登记的命令是 `"exe" --link "%1"`，网址里没转义的引号会进命令行）。
2. **只在开关开着时登记网址协议**（mac 的 Info.plist 一直登记、App 里不理）：关着时 kittytools:// 系统根本不认，网页连「要打开 Kitty Tools 吗」都问不出来，比 mac 多挡一层；卸载、移除时删。
3. **管道那头要是本 exe**：转给在跑的那个时，收的一边用 GetNamedPipeClientProcessId 核对，别的程序直接往管道里写、冒充来源的不认。挡不住的同 mac：本机已经在跑的程序能伪造父进程（它本来也能在屏幕上画任何东西）。
4. **来源那一行照 mac 单独一行**（复查 C §7.2 #98 改回来；原来写在说明第一行）：展开的卡片最下面一条细线，左「来自「X」」（命令行「来自命令行」）、右「不再接收」
   （暗的小字、键盘够不着），Kitty 自己画、不受说明 4 行的限制，说明里写什么都冒充不了它；提示前面画发送方 exe 的图标，警告 / 出错挂角标（同 mac）。
   外来的提示露着时不挡下一条外来的（`NoticeHost.ShowOutside`，同 mac holdsOutside 不算 origin 不空的）；全屏时藏掉的不响（复查 A7）。
5. **问「允许 / 不允许」那条两个按钮一开始都露着、没有 ×**（复查 A3 改回 mac `isPinned`；原来收着只露「允许」，一键就是允许）；30 秒没点 = 这次不允许（同 mac）。
6. **认不出专注模式本身**（PLAN-v30 §2），认得出的几种照 mac 专注模式开着时那样不问、不弹：全屏程序、全屏 D3D、演示模式（`SHQueryUserNotificationState`，复查 C §7.2 #81）。
   没有「最近的提示」：忙着时排着的过期了就丢掉（mac 记进最近的提示）。
7. **bundleId 字段不认**（Windows 没有 bundle id；字段名发布后不改，同一段脚本两边都能用）；**一声最多放 5 秒**（同 mac，`ReminderSound.Play` 的 `limitSeconds`；
   mac 选文件面板上那句「…最多放 5 秒」写进提示音那一行的说明，FileOpenPicker 没有说明）；发送方在 Windows 目录里的 openUrl 只开 https / http（复查 A2）；
   例子写成 cmd 的 `start "" "kittytools://…"`，PowerShell 写在说明里。

**保持唤醒（R242）**

8. **按 exe 名认；新开的每 5 秒看一眼，退出当场知道**：mac 按 bundle id、KVO 盯正在运行的 App；Windows 没有不要管理员的进程启动通知（WMI 的进程事件要管理员或轮询），
   名单不空时每 5 秒拍一次 Toolhelp 快照（一次一两毫秒），空着不拍；命中的那个进程 `Process.Exited` 盯着（复查 C §7.3 1.1），只认本会话的（`ProcessIdToSessionId`，复查 A19）。
   名单的样子同平滑滚动的停用名单（正在运行的程序 / 浏览 exe…）。导出写成 `keepAwakeWinApps`（mac 存 bundle id，键名分开，同 `appShortcutsWinHoldKey`）。

**资源管理器右键（R240）**

9. **第一层每项是三处 shell 下自己的一个静态动词**，键名「<verb>_a…」（按类型才出的）「<verb>_b…」，「Kitty Tools ▸」是「<verb>_z」：资源管理器按键名排，所以按类型才出的在最前、「Kitty Tools」在最后（同 mac）；Dev 版是 `KittyTools.Dev_…`，两版互不认。0.6.0 之前全收在「<verb>」下面的那种照样删。
10. **「压缩为」在压缩包上不出、每项一个分类色图标**（复查改回 mac；原来压缩包上照出、第一层都是 exe 图标）：文件上的「压缩为」AppliesTo 写 `NOT (能解的扩展名)`（AQS，要上机核）；图标是 App 第一次用时用 Win2D 在数据目录画的 12 个 .ico（10 项 + 自定菜单… + 选择文件夹…，`ExplorerMenu/ExplorerIcons.cs`），方块里是 Segoe 字形（SF Symbols 只许用在 Apple 平台），「Kitty Tools ▸」是 App 图标（Segoe 没有爪印）。**0.6.0 没发过，不做旧写法的迁移**（mac 的 migrateLegacy：旧的「收进一个子菜单」、移动到复制到共用一个开关）；只和 0.10.x 的 mac 同步时复制到可能多开着一项（ponytail）。

**顶部胶囊（R246）**

11. **展开前先一缩不跟**：mac 展开前那 85 ms 是 easeIn 缩一点再 bloom，Windows 的卡片形状走 Morph 的弹簧关键帧，插一段 easeIn 要另写一套；85 ms 肉眼几乎看不出。停上去鼓开照做。

**更新摘要（R243）**

12. **托盘菜单「更新到 x」下面一行灰着的摘要**（复查 C §7.3 1.4）：截到 40 个半角宽；Win32 菜单项不能小一号字、没有逐项悬停提示（自绘菜单会丢系统的深色、读屏、键盘），全句在 设置 › 关于。启动器底栏 mac 也没加。

**提示的默认位置（用户 2026-12-11 定）**

13. **提示默认改到屏幕顶部，照 mac**（用户选「改成顶部，照 mac」，推翻 PLAN-v27 I1 的「默认底部」）：新装和没改过位置的默认顶部，改过的不变；**「没存过」的升级用户也算没改过、会变成顶部**（用户要的）。
    settings.json 每项都写，原来的默认「底部」和自己选的「底部」分不开：`SettingsService.Load` 的第 5 版迁移把「底部」换成「顶部」，只有开着同步时记过它改动时刻的（`SyncChangedAtWindows` 里有 `pref:NoticePosition`）认作自己选的、不动（ponytail）。
    同步里没有这一条 = 默认（顶部）；只在 Windows 之间同步，和原来一样。

## 3. 交接（Windows 那边编译后先核对的、要你们做的）

**R240 资源管理器右键（`0ce769d5`）**
- 改了：Core `ExplorerMenuRules`（ExplorerItem 加 CopyTo / TranslateText / Pin，ExplorerPlacement、ExplorerTarget、Preview、Appears、Absence、DefaultTop、IsTypeSpecific、Layout 改成按放哪写、IsOurs、GroupKey），`ExplorerMenuHost`（Placement、SetPlacement、IsTop / PutTop、删菜单逐个看子键、翻译图中文字、钉到屏幕、自定菜单…），`Settings`（三个开关、FinderMenuTop 字典、FinderMenuIcons），同步表、导出导入、`SettingsIndex`、设置页整页重写、`PlatformProbe` 认新键名、`Glyphs` 加三个。
- 先核对：① 资源管理器是不是按键名排静态动词（Win10、Win11「显示更多选项」各看一次：按类型才出的在最前、「Kitty Tools」在最后、我们的几项挨着）；② 级联里 `MultiSelectModel = Single` 管不管用（不管用时选两张图「翻译图中文字」也出、只翻第一张）；③ 第一层的命令动词在文件夹上不会变成双击的默认动作（同 VS Code 的「通过 Code 打开」写法）；④ `SettingsUi.Segmented` 夹在一句话里、预览两栏的样子（浅深色、英文）；⑤ 把一项从第一层改到「收进」再改回来，注册表里没有残留的旧键。
- 要你们做：`--platform-probe` 跑一遍（资源管理器右键那一步按新键名数），截设置页浅深色。

**R241 外部推送（`6cb88ab4`）**
- 改了：Core `NotifyLink`（拆网址、Clean、Opens、Throttle、ExternalSource、PublicLinkRules），`Shell/PublicLinks.cs`（新），`Program.Main` 认 `--link`，`SingleInstance` 加 link 命令和管道那头核对，`NoticeHost.ShowFor` / `HoldsOutside`，设置页 `SettingsWindow.ExternalNotices.cs`（新），`ShellRuntime` 启动时登记、外壳起好交 Pending，卸载删登记，提醒清理声音文件时留着选的。
- 先核对：① 父进程真是调用方：cmd 里 `start "" "kittytools://notify?title=a"`（→ 命令行）、PowerShell `Start-Process`（→ 命令行）、记事本里不行就用 Win+R 粘贴网址（→ 资源管理器）、Edge / Chrome 地址栏（→ 浏览器，不理）、一个 GUI 程序里 ShellExecute（→ 那个程序）；② `ClipboardFormats.SnapshotProcesses` / `ProcessImage` 在 WinUI 起来之前调没问题；③ 管道核对：`Environment.ProcessPath` 和 `QueryFullProcessImageName` 给的写法一致（大小写、8.3 短名）；④ 冷启动（没在跑时点网址）也能出；⑤ 读不到父进程的子系统时（权限不够）当程序问，不崩。
- 要你们做：手测 3230–3241，`powercfg` 不用；日志里 grep `links.` 看认成了什么（只记来源编号和语气，没有提示的字）。

**R242 保持唤醒「这些 App 开着时」（`4fa22c8e`）**
- 先核对：名单不空时空闲 CPU（每 5 秒一次快照不该看得出来）、名单空时不起计时器；KittyTools.exe 自己加进名单不算。

**R243 更新摘要（`1fe28937`）**
- 先核对：`build-release.ps1` 写出来的 windows-update.json 里两个键（中文、英文都在、UTF-8 不带 BOM）；`--update-live` 照旧 ok；英文界面只读 summaryEn。发版时 GitCode 那份由 mac 的 `publish-gitcode.sh` 换地址再签名，两个键原样带过去，不用改脚本。

**R244 手感（`ea0f4c17` 便签三样，`77d0b208` 闹钟晃）**
- 便签三样的核对项多（分层小窗逐帧改大小闪不闪、RichEdit 给的坐标要不要除缩放、InsetClip 挂在手递 visual 上管不管用、Timestamp 的单位），逐条在子任务的交接备注 `block7-notes-feel.md` 的「编译后先核对」，主会话收进 REVIEW。
- 闹钟：`_icon` 的手递 visual 转 RotationAngleInDegrees，CenterPoint 是图标中心；挂着的提醒催促时整张卡片照旧抖（Motion.Shake）、闹钟同时晃。

**R245 平滑滚动 #89（`4fa22c8e`）**
- 先核对：远程桌面（mstsc）在前台、开着「鼠标上下反向」→ 远程那边滚动方向反了、不平滑；截图框选时滚轮换层的方向不跟着反。

**R246 顶部胶囊（`77d0b208`）**
- 先核对：停在胶囊上两边鼓开，离开缩回，鼓开时点击范围跟着变（SetHitArea 用 _cardRect）；接拔外接屏 1 秒、3 秒后各重摆一次（日志 `notice.rehome`）。

**R247 第 4 批修复、App 快捷键面板（`b40d35ad` `77d0b208`），整体对照（§8）**

## 4. 手测（3220–3289）

### 资源管理器右键：每项放哪、预览、图片两项、图标（3220–3229）
3220. 设置 › 插件 › 资源管理器右键：「右键菜单」一组上面一句「右键 [文件 | 图片 | 压缩包 | 空白处] 时：」，下面一块菜单预览（第一层几项 + 「Kitty Tools ›」展开的那一层，最后一项「自定菜单…」）；下面每项一行：色块、名字、ⓘ、选单「第一层 / 收进「Kitty Tools」/ 不显示」，几行的选单对齐。
3221. 切到「图片」→ 预览第一层最前面是「拷贝图中文字」，「Kitty Tools」里有「翻译图中文字」「钉到屏幕」；下面「新建文本文件」那一行色块变淡、写「空白处才有」，「解压到这里、解压到…」写「压缩包才有」。切到「空白处」→ 只有新建、拷贝路径两项，没有「Kitty Tools」。
3222. 在资源管理器里右键一个文件（Win11 点「显示更多选项」）→ 第一层：拷贝路径、移动到…、压缩为 ›，最后一项「Kitty Tools ›」里是拷贝名称、复制到…、自定菜单…；和设置页预览一样。
3223. 把「拷贝名称」改成「第一层」→ 当场（不用重开资源管理器）右键文件，第一层多了它；改成「不显示」→ 哪儿都没了；再改回「收进」→ 回到「Kitty Tools」里。「Kitty Tools」里一项都没有时（全改成第一层）这一项不出。
3224. 右键一张 PNG → 第一层最前面「拷贝图中文字」；「Kitty Tools ›」里「翻译图中文字」：点了出翻译浮窗、原文翻好（原文按设置记进剪贴板历史）。选两张图再右键 → 没有「翻译图中文字」（只选一张才有）。
3225. 选 7 张图右键「钉到屏幕」→ 钉出 5 张、在鼠标所在屏依次错开，提示「一次最多钉 5 张 · 后面的没钉」；夹着一个 txt 的选中 → txt 不算。
3226. 设置 › 功能 关掉「翻译」→ 设置页没有「翻译图中文字」那一行，右键图片也没有；打开回来。
3227. 「菜单里显示图标」关掉 → 预览不画图标，右键里第一层几项和「Kitty Tools」都不带图标；打开 → 都带 Kitty 的图标。
3228. 「Kitty Tools ›」最后「自定菜单…」→ 打开 设置 › 资源管理器右键。
3229. 移除插件 → 三处右键里我们的项（第一层的、「Kitty Tools」）全没了；`reg query HKCU\Software\Classes\*\shell` 里没有 KittyTools 开头的；Dev 版和正式版同时装着时互不删对方的。

### 其他 App 发来的提示（3230–3241）
3230. 设置 › 通用 › 提示 最下面「其他 App 发来的提示 ›」写「关」；推进去打开开关 → 行尾变「开」，`reg query HKCU\Software\Classes\kittytools` 有；关掉 → 删掉。
3231. 开着：cmd 里 `start "" "kittytools://notify?title=Build%20done&level=success&sound=1"` → 提示「命令行程序想显示提示」，「不允许」「允许」一出来就并排露着、没有 ×（复查 A3）；点「允许」→ 补出那条「Build done」，响一声（设置里选的，默认玻璃）；收着时没有按钮，停上去展开：最下面一条细线，左「来自命令行」、右「不再接收」（暗的小字）。
3232. 再发一条不带 sound 的 → 直接出、不响；10 秒内连发 6 条 → 第 6 条变成「命令行程序发得太频繁，先停 1 分钟」，之后一分钟不出。同一句 3 秒内发两次 → 只出一次。
3233. 设置页「来源」里有「命令行」（开着）；关掉它 → 再发不出；「移除」→ 下次发来时再问。
3234. 一个图形界面程序（自己写的测试程序，用 ShellExecute 打开网址）发来 → 问的是「「那个程序的名字」想显示提示」；来源里列着名字和 exe 路径。
   一个签了名的程序（比如 VS Code 的终端以外的扩展宿主、Discord）发来、允许，再把它挪到别的文件夹（或者等它自己更新换了 app-x.y.z 文件夹）再发 → 不再问（按发行商 + exe 名认）。
   记事本里写一个 .url 文件双击、Win+R 里输网址、`explorer.exe "kittytools://notify?title=x"`、`rundll32 url.dll,FileProtocolHandler kittytools://notify?title=x` → 都不问、不出（日志里没有 links.ask；它们是替别人转手的）。
3235. 在 Edge、Chrome 的地址栏里输 kittytools://notify?title=x、在网页里点这样的链接 → 浏览器问要不要打开 Kitty Tools，打开了也什么都不出；Kitty 没在跑时也不会被拉起来。
3235a. **引号注入（复查 A1）**：开着开关，cmd 里 `start "" "kittytools://notify?title=a\" --uninstall-cleanup --remove-data \""`（或者网页里一个 href 带没转义引号的链接）→
   什么都不出，凭据管理器里的密钥还在、数据目录还在；Kitty 没在跑时也没被拉起来。同样塞 `--quit`、`--explorer pin C:\x.png` → 在跑的那个不退、不钉图。
3235b. 开着一个全屏游戏（或者 PowerPoint 放映、设置里打开演示模式）时从 cmd 发一条 → 不问、不出；退出全屏再发 → 照常。
3235c. 一个程序发来带 `openUrl=search-ms:query=x` 的提示 → 提示上没有「打开」按钮；发送方是 C:\Windows 下面的程序（比如用 PowerShell 以外的系统自带程序起的）时 `openUrl=ms-settings:` 也没有按钮。
3235d. 设置里提示音选一个 30 秒的音频，发一条带 sound=1 的 → 放 5 秒就停；设置页提示音那一行写着「…最多放 5 秒」。
3236. `&openUrl=https%3A%2F%2Fgithub.com` → 提示上按钮「打开 github.com」，点了用默认浏览器打开；`&openUrl=file%3A%2F%2F%2FC%3A%2FWindows%2Fnotepad.exe`、`&openUrl=ms-settings%3Aprivacy` → 没有打开的按钮。
3237. 标题里带换行、改方向字符（%E2%80%AE）、零宽空格 → 显示出来的是一行、方向正常、没有怪字；超长的标题截到 80 字加「…」。
3238. 「不再接收」→ 这个来源关掉，设置页里跟着变；之后发来不出。
3239. 录屏中发一条带 sound=1 的 → 出提示、不响。正露着一条带按钮的提示（比如设置里「恢复默认」后的「撤销」）时发来 → 排着，那条收起后再出。
3240. Kitty Tools 没在跑时（托盘退出）发一条 → Kitty Tools 起来、外壳起好后出这条（问或者直接出）。
3241. 卸载（设置 › 通用 › 从这台电脑移除，或 Inno 卸载）→ HKCU\Software\Classes\kittytools 没了。

### 保持唤醒「这些 App 开着时」（3242–3245）
3242. 设置 › 插件 › 保持唤醒 最后一组「这些 App 开着时」：「选择应用… › 正在运行的程序」加记事本 → 5 秒内提示「保持唤醒 · 「记事本」开着」，现在那一行写「「记事本」开着」，`powercfg /requests` 里有 Kitty Tools。
3243. 关掉记事本 → 5 秒内「「记事本」退出了，不再保持唤醒」，`powercfg /requests` 里没了。
3244. 手动开着一段、或在定时的时段里时开关记事本 → 不说话（本来就醒着）；手动那段停了、记事本还开着 → 「已停止保持唤醒 · 「记事本」开着，接着保持唤醒」。
3245. 名单空着时任务管理器里 Kitty Tools 的 CPU 静置为 0；名单不空时也看不出（每 5 秒一次快照）。

### 更新摘要（3246–3248）
3246. 用 `--update-test` 的假清单（带 summary / summaryEn）检查更新 → 「有新版本」提示的说明先是摘要第一句、再接「Kitty Tools x 已发布」；关于页「有新版本 x」下面一行灰字是那一句（最多两行）。
3247. 英文界面（`KITTY_LANGUAGE=en`）→ 用的是 summaryEn；清单里只有 summary → 只写版本，不显示中文。
3248. `build-release.ps1`：changelog.json 那一版缺 summaryEn → 脚本中止；齐了 → windows-update.json 里有两个键。

### 便签手感、闹钟晃（3249–3262）
3249–3261. 照子任务交接备注 `block7-notes-feel.md` §5 的 a1–a13（便签墙拖着摆 a1–a3、快速记一条飞进那叠 a4–a9、任务方框弹一下 a10–a13），编号依次排。
3262. 新建一条 1 分钟后的轻提醒，等它到点 → 挂出的提示前面是闹钟、左右晃两下然后停；不处理等它催促 → 整张卡片抖一下、闹钟再晃两下；关掉系统动画效果 → 不晃。

### 平滑滚动、顶部胶囊、第 4 批修复、App 快捷键（3263–3273）
3263. 平滑滚动开着「鼠标上下反向」，把记事本加进「在这些程序里停用」→ 记事本里滚轮不平滑、方向反了；远程桌面（mstsc）在前台 → 同样反向、不平滑。截图框选时滚轮换层的方向和以前一样（不跟着反）。把一个带反作弊的全屏游戏加进停用名单、开着反向 → 游戏里滚轮照样能用、方向反了（反向是吞掉原来的滚轮、发一个反过来的；
   反作弊不认注入的输入时这里会失灵——行为同 mac，复查 B5，记下哪个游戏）。
3264. 提示显示在屏幕顶部、开始录屏（胶囊挂着计时）→ 指针停到胶囊上两边鼓开一圈、往下长一点，离开缩回；点一下才展开成卡片。
3265. 胶囊挂着时拔掉 / 接回外接屏、改分辨率 → 1–3 秒内胶囊回到屏幕顶部正中（不留在别的屏顶上、不半截在屏外）；日志有 `notice.rehome`。
3266. 设置 › 通用 › 主界面 放进一条启动器命令，改个图标样式，点最后一行「恢复默认」→ 图标样式回去了，放进去的命令还在。
3267. 延时截图（5 秒）倒数中用快捷键进状态屏 → 数完不出框选；退出状态屏一切照常。
3268. 平滑滚动的屏幕边设成「音量」，进不拦鼠标的状态屏，指针顶在那条边上拨滚轮 → 音量不变；退出后照常调。
3269. 设置侧栏搜「下载」「联网」→ 有「自动下载动画表情」，点了落到 设置 › 状态屏 那一行描两秒。
3270. 两台开同步，这台截图框选中，另一台改一个快捷键并同步 → 框选中按那些组合不触发；退出框选后新键照常生效。
3271. 制造一次闪退（`--crash-test` 之类的测试开关）后重开，8 秒内用「恢复默认」弄出一条带「撤销」的提示 → 「上次意外退出了」等它收起后才出，不顶掉它。
3272. 打开一个菜单很多的程序（Edge、Word），按住 Ctrl 叫出 App 快捷键面板 → 整块一起淡入（不是一栏一栏地出），机器忙时也不停在半透明。
3273. 关掉系统动画效果再叫出 → 直接出现。

### 整体对照（3274–3289）
3274–3289 留给 §8 三份对照和 §7 细节核对补上那几处的手测：各份的手测草稿原样收在 §7、§8 里（编号暂写 a / b / H 这类），主会话并的时候在 3274–3289 和后面接着排（放不下就往后顺延，HANDTEST 里写明）。

## 5. 更新日志建议（type 只用 feat / fix / perf / ui，中英两份）

```json
[
  { "type": "feat", "scope": "资源管理器右键", "text": "资源管理器右键的每一项都能选放在第一层、收进「Kitty Tools」或者不显示；设置页是一块菜单预览；图片右键多了「翻译图中文字」「钉到屏幕」，菜单里的图标能关掉",
    "textEn": "Each Explorer Menu item can go at the top level, into “Kitty Tools”, or be hidden, with a menu preview in Settings; images get “Translate Text in Image” and “Pin to Screen”, and menu icons can be turned off" },
  { "type": "feat", "scope": "提示", "text": "脚本、AI 工具能用 kittytools://notify 把提示推到屏幕上（设置 › 通用 › 其他 App 发来的提示，默认关；每个程序第一次发来先问你，浏览器打开的不接收）",
    "textEn": "Scripts and AI tools can push notices to the screen with kittytools://notify (Settings › General › Notices from Other Apps, off by default; each app is asked about the first time, and links opened from browsers are ignored)" },
  { "type": "feat", "scope": "保持唤醒", "text": "保持唤醒能设「这些 App 开着时」：名单里任何一个开着就不睡",
    "textEn": "Keep Awake can stay on while apps you choose are open" },
  { "type": "feat", "scope": "更新", "text": "有新版本时，提示和关于页先写一句这一版改了什么",
    "textEn": "When an update is available, the notice and About show what’s new in a sentence" },
  { "type": "ui", "scope": "便签", "text": "便签墙上拖着的卡片像捏着一张纸；快速记一条记好后一张纸条飞进屏幕边那叠；点任务方框会弹一下、对勾从左往右画出来",
    "textEn": "Cards dragged on the Note Wall swing like paper; a Quick Note flies into the stack at the screen edge; task boxes pop when clicked and the checkmark draws in" },
  { "type": "ui", "scope": "提醒", "text": "轻提醒到点时闹钟晃两下", "textEn": "The alarm clock wiggles when a light reminder goes off" },
  { "type": "ui", "scope": "提示", "text": "顶部胶囊停上去两边鼓开；接拔显示器后胶囊回到屏幕顶上", "textEn": "The top capsule swells when you hover it and returns to the top of the screen after displays change" },
  { "type": "ui", "scope": "提示", "text": "提示默认显示在屏幕顶部（黑色胶囊）；改过位置的不变，设置 › 通用「提示显示在」能换回底部", "textEn": "Notices now appear at the top of the screen by default (a black capsule). If you changed the position before, it stays; switch back in Settings › General › Show notices." },
  { "type": "feat", "scope": "提醒", "text": "开会、通话时（别的程序在用麦克风）到点的提醒能只挂在顶部胶囊上，或等开完再响：设置 › 提醒", "textEn": "Reminders: during meetings and calls (another app using the microphone), due reminders can wait on the top capsule or until the call ends. Choose in Settings › Reminders." },
  { "type": "fix", "scope": "平滑滚动", "text": "在停用了平滑滚动的程序里（远程桌面、虚拟机、游戏）鼠标照样反向", "textEn": "Reversing the mouse now also works in apps where Smooth Scrolling is off (remote desktop, virtual machines, games)" },
  { "type": "fix", "scope": "App 快捷键", "text": "App 快捷键面板不再半透明地卡在屏上", "textEn": "The App Shortcuts panel no longer gets stuck half-transparent" },
  { "type": "fix", "text": "一批修复：恢复默认不再清掉主界面里放的命令；延时截图倒数中进了状态屏不再开框选；状态屏里屏幕边的滚轮不调音量；框选中同步来的快捷键不当场生效；「上次意外退出了」不再顶掉手上的提示",
    "textEn": "Fixes: Restore Defaults keeps commands you added to Home; a delayed screenshot no longer starts after entering Status Screen; edge scrolling no longer changes volume in Status Screen; synced shortcuts no longer take effect mid-capture; the crash notice no longer replaces a notice you’re using" }
]
```

summary 里可以加一句：「资源管理器右键每项能选放哪，别的程序能把提示推上来」。

## 6. MAC-DIFF 要加 / 要删

（复查之后重写，2026-12-11 晚；照这一节改 MAC-DIFF，§8 三份报告里「MAC-DIFF 去留」和这里冲突的以这里为准。）

**要加（长期例外，写明为什么做不到 / 不跟）**
- 外部推送：认发送方按父进程（Windows 没有审计令牌）；控制台程序都算「命令行」；签名有效的按发行商 + exe 名认、没签名的按路径（换安装文件夹再问一次）；
  explorer、rundll32 和系统的中转进程不认（分不出真正是谁）；只在开关开着时登记网址；认不出专注模式本身，只认全屏程序 / 全屏 D3D / 演示模式；
  没有「最近的提示」，忙着时排着的过期就丢；bundleId 不认；两指上滑只认触控板的零碎滚轮、攒够一格就收（mac 跟手缩回、推过一半松手才收）。
- 日程开始时像提醒那样出：不跟（没有「下一个日程」）。
- 提醒「开会、通话时」：认的是系统麦克风隐私记录（ConsentStore；商店应用崩了会一直算在开会），mac 的「专注模式开着时」+「开会也算」两行合成一个选单（Windows 没有专注模式）。
- 保持唤醒「这些 App 开着时」按 exe 名；新开的每 5 秒看一次（没有不要管理员的进程启动通知），退出当场知道。
- 资源管理器右键：常用文件夹固定桌面 / 文档 / 下载（mac 能在设置里改那一组）；「Kitty Tools ▸」是 App 图标（Segoe 没有爪印）；方块里是 Segoe 字形（SF Symbols 只许用在 Apple 平台）；
  雷电接的 NVMe 外接盘认不出、不列；PNG 不看 EXIF 方向；子菜单里这次用不上的不变灰（静态菜单做不到，点了说原因）。
- 托盘「更新到 x」下面的摘要同字号、没有悬停全句（Win32 菜单只有自绘才行，会丢系统的深色、读屏、键盘）。
- 顶部胶囊：展开前那一缩不跟；内容进出没有模糊（每次换内容要把内容抓成表面再套模糊，做坏了提示全空白，没法在 Mac 上验）；卡片铺满岛宽是刘海屏的事，不适用。
- 便签：屏幕边缘那叠打开的便签、预览卡整张不淡入淡出（透明窗口没有 DWM 阴影，阴影和淡只能留一样，留了阴影）；墙卡片的立正 / 抬起是 XAML 隐式过渡不是 glide；
  固定钮没有符号替换动画；有便签 ↔ 空状态只淡入新的不交叉；左栏宽度不跨重启；图片改宽是松手才换（mac 拖着实时变）；纸条、药丸：鼓的是药丸里的色条（药丸是亚克力小窗）。
- 状态屏：动画表情 160 像素 12 帧（用户没定、先不换：换 256 / 24 包 +50 MB、每屏 +16 MB 显存）；选状态面板的滚动是 ScrollViewer 自己的缓动，不是 snap 弹簧。

**要删 / 改**
- 「资源管理器右键」那条开头改成「经典右键菜单里，每一项能放第一层、收进级联「Kitty Tools」或不显示（同 mac 0.11.0）」；删「设置行首是家族色块」「读屏逐行读预览」
  「OneDrive 占位照读」「移动到不列常用文件夹 / 外接盘」「压缩包上照出压缩为」「菜单只有 App 图标」。
- 外部推送：删「不按发行商认」「专注时照常弹」「提示前面不画来源图标、来源写在说明第一行（不另起一行加细线）」「问的那条收着只露「允许」」。
- 顶部胶囊的活动：删「右边的数字不滚、不等宽」「展开时没有阴影」「详情在尾巴截断」「收起用 0.14 s 缓入」；「点了展开（同 mac，停上去不展开）」改成
  「停上去默认不展开；设置 › 通用「停在胶囊上自动展开」开着时停够展开（同 mac）」，后面补「停上去两边鼓开一圈（同 mac 0.11.0）」。
- 便签：删「工具栏在标题栏下面一行」「分段选中强调色底」「引用没竖线、代码块不是整块圆角底、图片拿不到把手」「方框是字」「纸条不写字没阴影、x / y 不回弹」
  「读屏开着时不飞」「swing 是 SpringEase 近似、换目标不带速度」「打开的便签不从 0.97 放大、墙上不放大 1.02」「全部便签多选的整批按钮在工具栏上」。
- 提醒：「不认专注模式」改成上面「开会、通话时」那条；边框那条「只熄屏没锁的照旧亮」删。
- 状态屏：删「标题逐字浮现没有模糊」「标题放不下直接截」「全屏提醒小字不是 medium」「没选表情画色块」「不遮屏收着 56 × 41」（改成要上机核）。
- 主界面：删「端口页没有项目目录、行 52」和「单色图标」相关的；App 快捷键「按住别的修饰键直接换透明度」删。
- 「上次意外退出了」的按钮不分站：删（走 GitCode 的是「拷贝崩溃信息」，同 mac）。
- 提示「默认在屏幕底部（0.1.0 / PLAN-v27 I1）」那条删掉，改成「默认在屏幕顶部（同 mac，用户 2026-12-11）；设置 › 通用「提示显示在」能换到底部（mac 没有这个选项）」。
- 平滑滚动那条不用改；设置页的说明已经是「照样反向」。

## 7. 细节核对表

用户 2026-12-11「多注意每一个功能的细节」：每一条块 7 负责的 mac 提交，从头读完 `git show <hash> -- macos/ .claude/` 的 diff（含 mac HANDTEST、mac-whisker 对应的段），
把用户碰得到的每一个细节（默认值、中英文字、出现 / 不出现的条件、键盘、空状态、出错、提示的话和按钮、撤销、动效、读屏、设置项和搜索词、同步导出、
和别的功能的联动、边界情况；外部推送的每一道挡法单独一行）对到 Windows 的代码。行号是核对那一刻的（之后的提交会让行号挪几行，按文件里的注释找）。
五张表一共 471 行（资源管理器右键 75、外部推送 157、保持唤醒等 114、便签手感 72、顶部胶囊 53）；补了 50 处（子任务在自己的文件里补 32 处、
共用文件主会话补 18 处），不跟 53 处（每处写了原因），另有 1 处要上机核验（胶囊在缩放不同的两块屏之间重摆时的大小）。
表里写「要你改」的共用文件，主会话都已经改了（`f99fe2b6` `2d438062` `71dd843d`），状态改成「本次补上（共用文件，主会话改）」。两处主会话另定：
钉到屏幕钉在鼠标所在屏的正中但只在资源管理器右键这条路上（`PinHost.ShowNearCursor` 归块 4，没动）；外部推送的来源写在说明第一行、不另起一行加细线（§2 第 4 条）。

**独立复查之后（2026-12-11 晚，§9）**：表里被复查判「站不住」的「不跟」都改了，状态写成「**复查补上**」（行里写现在的文件:行）；表过时的几行改成现在的位置。
外部推送的来源改回 mac 那样单独一行（§2 第 4 条已改）。各小节末尾「不跟 N 行」那几句是复查前的数，复查后的数在 §9.1。

### 7.1 资源管理器右键（mac 9aa606bc d3be0f7b a9990d62 10d837a8 5647cab4）

对照的 mac 提交（按时间）：`9aa606bc`（每项三选一）→ `d3be0f7b`（设置页预览）→ `5647cab4`（外接盘、翻译图中文字、钉到屏幕）→ `a9990d62`（「右键 … 时」、行跟着变灰）→ `10d837a8`（关菜单图标，issue #85）。
每个都 `git show <hash> -- macos/ .claude/` 读完（含 HANDTEST「访达右键冒烟」25 条、mac-whisker settings.md「设置 › 访达右键」那一段）。
Windows 起点 `0ce769d5`。没编译、没跑单测。

文件简写（行号是改完后的）：
- **R** = `windows/KittyTools.Core/ExplorerMenuRules.cs`
- **H** = `windows/KittyTools/ExplorerMenu/ExplorerMenuHost.cs`
- **S** = `windows/KittyTools/Settings/SettingsWindow.ExplorerMenu.cs`
- **T** = `windows/KittyTools.Tests/ExplorerMenuTests.cs`
- mac：**FMI** = `FinderMenu/FinderMenuItem.swift`，**FM** = `KittyToolsFinder/FinderMenu.swift`，**FL** = `FinderMenu/FinderLink.swift`，**FMT** = `Settings/FinderMenuTab.swift`，**FMP** = `Settings/FinderMenuPreview.swift`
- 共用文件写全路径（相对 `windows/`）。

#### 1. 核对表

| # | 细节 | mac（提交 / 文件） | Windows（文件:行，或「不跟：原因」） | 状态 |
|---|---|---|---|---|
| 1 | 每一项三选一：第一层 / 收进「Kitty Tools ▸」/ 不显示 | 9aa606bc FMI `Placement` | R:35-41 `ExplorerPlacement`、R:180 `Placement(on, top)` | 已有 |
| 2 | 两个键各管一半：`finderMenu<名字>` 显示不显示、`finderMenuTop<名字>` 放不放第一层 | 9aa606bc FMI `prefsKey` / `topKey` | R:163 `MacKey`、R:166 `TopKey`；`KittyTools/App/Settings.cs:652` `FinderMenuTop` 字典 | 已有 |
| 3 | 没存过时都显示（Windows 有的几项 mac `defaultOn` 都是 true，含复制到、翻译图中文字、钉到屏幕） | 9aa606bc / 5647cab4 FMI `defaultOn` | `KittyTools/App/Settings.cs:642-646`（=true） | 已有 |
| 4 | 没存过时放第一层：新建文件、拷贝路径、拷贝图中文字、移动到、压缩为、解压；拷贝名称、复制到、翻译图中文字、钉到屏幕收进去 | 9aa606bc / 5647cab4 FMI `defaultTop` | R:172-173 `DefaultTop` | 已有 |
| 5 | 第一层里按类型才出的排最前（解压、拷贝图中文字、翻译图中文字、钉到屏幕），其余照菜单顺序 | 9aa606bc FM `build` typed；5647cab4 FMI `isTypeSpecific` | R:176-177；R:310 键名 `_a…` / `_b…`（资源管理器按键名排，待 R240 ① 上机核） | 已有 |
| 6 | 收进去的放进最后一项「Kitty Tools ▸」；一项都没收进去就没有这一项 | 9aa606bc FM `build` | R:313-316、R:345 `GroupKey`（`_z` 排最后） | 已有 |
| 7 | 「Kitty Tools ▸」末尾「自定菜单…」（英 Customize Menu…） | 9aa606bc FM `build`、`do=settings` | R:337-338（`99settings`，命令 `--explorer settings`） | 已有 |
| 8 | 点「自定菜单…」：App 到前面，落到 设置 › 访达右键「右键菜单」那一组、描一圈 | d3be0f7b AppDelegate+Lifecycle `showSettings(SettingsItem.finderItems)` | H:397 `ShowSettingsItem("finderMenu.items")`（原来只 `ShowSettings(page)`，打开页面不落到那一组）；到前面靠 `KittyTools/App/SingleInstance.cs:104` `AllowSetForegroundWindow` | **本次补上** |
| 9 | 「自定菜单…」带灰方块 `slider.horizontal.3` 图标 | 9aa606bc FM | I `ExplorerIcons.cs` 画的灰齿轮 .ico（`自定菜单…`），级联里每项也带自己的图标（R:585-593） | **复查补上** |
| 10 | 不加分隔线（macOS 26 上会画成空行） | 9aa606bc FM `build` 注释 | 注册表里「自定菜单…」前没有分隔（R:337）；预览原来在它前面画了一道分隔线，和真菜单对不上，去掉（S:234） | **本次补上** |
| 11 | 选中的全是压缩包时不出「压缩为」 | 9aa606bc FM `build` | R:661-666 文件上的「压缩为」AppliesTo = `NOT (System.FileExtension:=".zip" OR …)`（能解的扩展名，`NoneOf` R:461），文件夹上不写；R:301 `Appears` 压缩包上 false，预览、设置页跟着 | **复查补上**（AQS 的 NOT 要上机核） |
| 12 | 「复制到」从「移动到」拆成自己一项 | 9aa606bc FMI `copyTo` | R:30、R:425 `08copyTo`；`KittyTools/App/Settings.cs:642` | 已有 |
| 13 | 叫法「移动到 ▸」「复制到 ▸」（子菜单列常用文件夹） | 9aa606bc FM | R:653-654「移动到 ▸」「复制到 ▸」级联，子项 R:623-628 `TransferChildren`：桌面、文档、下载、最近选过的 3 个（`FinderRecentFolders`，不同步）、插着的 USB 外接盘、最后「选择文件夹…」（照旧弹框） | **复查补上** |
| 14 | 旧写法迁移（「收进一个子菜单」→ 每项收进；移动到关着 → 复制到也关），设置页改移动到时明写复制到 | 9aa606bc FMI `migrateLegacy`、FMT `ItemToggle` | 不跟：Windows 0.6.0 没发过，没有旧写法（PLAN-v45 §2 第 10 条） | 不跟 |
| 15 | 选单只写变了的那个键；关掉时不动放哪，再打开回到原来那一层 | 9aa606bc / d3be0f7b FMT `ItemToggle.placement` | H:194-209 `SetPlacement` | 已有 |
| 16 | 改了设置不用重启访达，下次右键就是新的 | 9aa606bc（扩展每次右键现读偏好） | H:52-57 `SettingsService.Changed → Apply`、H:326 `SHChangeNotify` | 已有 |
| 17 | 新键注册默认值、跟着导出、同步 | 9aa606bc `Prefs.defaults` | `KittyTools.Core/Sync/SettingsSyncMap.cs:266,269`；`KittyTools/Storage/SettingsSyncFields.cs:239-248`；`KittyTools/Storage/ArchiveService.cs:651-659`（导出）、`:927-940`（导入） | 已有 |
| 18 | 菜单里的字跟 App 选的界面语言 | 9aa606bc / 5647cab4 扩展的 Localizable | H:4-5（换语言重开后整个重写） | 已有 |
| 19 | 「右键菜单」组标题 + ⓘ（预览、三选一、「自定菜单…」回到这里） | d3be0f7b FMT InfoHeader | S:73-74（Windows 那段去掉了按住 ⌥ 的几句：静态菜单看不了修饰键，「解压到…」单独一项） | 已有 |
| 20 | 菜单预览：切换右键文件 / 图片 / 压缩包 / 空白处（分段控件，读屏名「右键的是」，←→ 切） | d3be0f7b FMP | S:114-126；`KittyTools/Settings/SettingsUi.cs:400` `Segmented`（←→、读屏「右键的是：文件」） | 已有 |
| 21 | 分段控件夹在一句「右键 [ … ] 时：」里（显式 key `finderMenu.preview.lead` / `.trail`） | a9990d62 FMP | S:118、S:124（`L10n.Id` 同 key，英文 Right-click / :） | 已有 |
| 22 | 预览画第一层 + 高亮的「Kitty Tools ▸」，展开的子菜单第一行和那一行对齐 | d3be0f7b FMP | S:195-238（S:237 对齐） | 已有 |
| 23 | 预览排法就是扩展 build 的排法（单测锁两边一致） | d3be0f7b / a9990d62 FMI `layout` + `appears`，FinderLinkTests | R:242 `Preview` 与 R:294 `Layout` 同顺序；T:309-327 新加断言：每种右键、全第一层 / 全收进时，预览的每一行在注册表那一处都写了同名的一项 | **本次补上**（单测） |
| 24 | 预览全空时一行「右键里没有我们的项」 | d3be0f7b FMP | S:213-219 | 已有 |
| 25 | 预览样子：宽 216、行高 22、毛玻璃、圆角 8、高亮用选中色 | d3be0f7b FMP | S:244-290：宽 220、行高 30、Acrylic 底、圆角 8、高亮用 `SubtleFillColorSecondary`（Windows 菜单的样子） | 已有 |
| 26 | 预览里的图标：每项彩色方块、「在“X”中打开」App 图标 | d3be0f7b FMP | S 预览每项画同色同符号的方块（R:256-270 `Tint`），「自定菜单…」灰齿轮；「Kitty Tools ▸」仍是 App 图标（Segoe 没有爪印） | **复查补上**（Kitty Tools 那一项是 App 图标） |
| 27 | 预览读屏合成一块「右键菜单预览」 | d3be0f7b FMP `.accessibilityElement(children: .combine)` | S:439-446 `ExplorerPreviewBox : Grid` 自己的自动化节点，名字「右键菜单预览」；里面每一行 Raw | **复查补上** |
| 28 | 每项一行：图标 + 名字、行尾 ⓘ、三选一 | d3be0f7b FMT `ItemToggle` | S:133-149 | 已有 |
| 29 | 行首图标就是菜单里那个按类别上色的方块（拷贝蓝、整理橙、压缩棕…，翻译图中文字蓝、钉到屏幕靛） | d3be0f7b FMP `tint` / `symbol`；5647cab4 | 设置页行首是菜单里那个分类色方块（拷贝蓝、新建绿、移动复制橙、压缩解压棕、钉到屏幕靛；R `Tint`），菜单里每个静态动词指自己的 .ico（I：Win2D 运行时在数据目录画 12 个，6 档尺寸） | **复查补上** |
| 30 | 三选一定宽 200、靠右，几行的 ⓘ 对齐；选单读屏名是项名 | d3be0f7b FMT | S:136-143 | 已有 |
| 31 | 选单三项的字「第一层 / 收进「Kitty Tools」/ 不显示」（英 Top Level / In “Kitty Tools” / Don’t Show） | 9aa606bc FMT | S:136；`KittyTools.Core/L10n/L10nTable.Notes.cs` 都有 | 已有 |
| 32 | ⓘ 里每项的做法、规则（原来每行「在哪右键」的小字去掉） | d3be0f7b / 5647cab4 FMI `info` | R:203-214（换成 Windows 的做法：底部提示、「 (2)」、回收站、tar）；S:145 说明位空着 | 已有 |
| 33 | 「压缩时跳过 ›」缩进跟在「压缩为」下面 | d3be0f7b FMT | S:99-105（左缩 32 = 色块 24 + 间距） | 已有 |
| 34 | 「压缩时跳过 ›」行尾写跳了哪几个名字（多了「等 N 个」、写错的条数） | d3be0f7b 引用 `CompressSkipPage.summary`（11-15 就有） | S:102-103 行尾写「没有 / N 个」（PLAN-v33 起就这样，不在这五个提交里改） | 已有 |
| 35 | 归别的功能的几项那个功能开着才列：翻译图中文字归「翻译」、**钉到屏幕归「截图」**（右键、设置页那一行、预览三处） | 5647cab4 FM `featureOn("feature.screenshot")`、FMT `featureOn` | H:175-181 新的 `Listed`，菜单（H:184 `Placement`）、预览（S:195）、设置行（S:92）都走它。原来钉到屏幕没看开关，注释写「截图在 Windows 上不能关」——其实 设置 › 截图 能关（`KittyTools/Settings/SettingsWindow.cs:3448`） | **本次补上**（钉到屏幕；翻译那项已有） |
| 36 | 菜单弹出来之后才关「截图」：点了说「这一项没做成 · 「截图」在 Kitty Tools 里关着」 | 5647cab4 FL `perform` `.pinImages` | H:712-716 | **本次补上** |
| 37 | 同上，翻译关着：「这一项没做成 · 「翻译」在 Kitty Tools 里关着」 | 5647cab4 FL `perform` | H:662-666 | 已有 |
| 38 | 菜单没跟上设置（刚关掉这一项）：「这一项没做成 · 设置刚改过的话，再右键一次」 | 5647cab4 FL `perform`（`item?.isOn`） | H:401-407 | 已有 |
| 39 | 页脚只说要授权的、删了找不回的（切换隐藏文件、新建后改名、彻底删除） | d3be0f7b FMT footer | 不适用：这几项 Windows 没有，新建文本文件进改名不要授权 | 不适用 |
| 40 | 「解压后把压缩包移到废纸篓」挪进页底「高级…」 | d3be0f7b FMT `advanced` | S:40-49（回收站）；`KittyTools.Core/SettingsIndex.cs:462`（A） | 已有 |
| 41 | 「高级…」里这一行在「压缩和解压」组标题下 | d3be0f7b FMT `Section("压缩和解压")` | S:46 先放组标题「压缩和解压」再放那一行 | **复查补上** |
| 42 | 同步、导入改了放哪，页面上的预览跟上 | d3be0f7b FMT `.task` 听偏好 | `KittyTools/Settings/SettingsWindow.cs:580-589`（同步落下重建当前页）；没在前台时 `MarkStale` 回来重建 | 已有 |
| 43 | 设置搜索：右键菜单（第一层、子菜单、拷贝路径…）、菜单里显示图标、压缩时跳过（node_modules、.git、忽略）、解压后移到废纸篓（高级） | d3be0f7b / 10d837a8 `SettingsIndex.swift` | `KittyTools.Core/SettingsIndex.cs:453-462`（压缩时跳过是子页 id `finderMenu.skip`） | 已有 |
| 44 | 「菜单里显示图标」的搜索词还有 彩色、原生、系统菜单 | 10d837a8 `search.finderMenu.icons` | `KittyTools.Core/SettingsIndex.cs:462` 已有「图标,关闭图标,彩色,样式,统一,原生,系统菜单,对齐」 | 已有（表过时） |
| 45 | 搜「关闭图标」落到「菜单里显示图标」 | 10d837a8 SettingsIndexTests | `KittyTools.Core/SettingsIndex.cs:460` 有这个词；T:329-330 新加断言 | **本次补上**（单测） |
| 46 | 「菜单里显示图标」一行紧跟预览下面：开关 + ⓘ，默认开 | 10d837a8 FMT | S:80-86；`KittyTools/App/Settings.cs:655` | 已有 |
| 47 | 关掉：整棵菜单一个图标都不带（第一层、「Kitty Tools」、子菜单） | 10d837a8 FM `withoutIcons` | R:325-328、R:380-383（级联里本来就不带） | 已有 |
| 48 | 关掉后预览也不画图标，下面每一行的色块照旧 | 10d837a8 FMP `icons` | S:194/208/265（预览），S:144 色块不动 | 已有 |
| 49 | 拨了当场生效，不用重启访达 | 10d837a8 HANDTEST 2 | H:252 读 `FinderMenuIcons`，写完 `SHChangeNotify` | 已有 |
| 50 | 跟着导出、同步 | 10d837a8 Prefs | `KittyTools/Storage/ArchiveService.cs:656`、`:938-939`；`KittyTools.Core/Sync/SettingsSyncMap.cs:269` | 已有 |
| 51 | ⓘ 里的话（macOS 15 访达自己的项没图标，关掉字就齐了） | 10d837a8 FMT | S:86 换成「和资源管理器自己那些没有图标的项排齐」 | 已有 |
| 52 | 切到某种右键时下面每一行跟着变：这种右键里没有的那一项色块淡到 0.4 | a9990d62 FMT `ItemToggle` | S:174 | 已有 |
| 53 | ……名字变浅（secondary） | a9990d62 FMT `.foregroundStyle(.secondary)` | S:176-183（原来名字颜色不变） | **本次补上** |
| 54 | ……写它什么时候才有：「空白处才有」「图片才有」「压缩包才有」「选中东西时才有」（英 Empty space only / Images only / Archives only / Selected items only） | a9990d62 FMI `absence` | R:230-236；S:175（mac 写在名字后面同一行，Windows 写在名字下面的说明位） | 已有 |
| 55 | 读屏连那一句一起读（「拷贝图中文字，图片才有」） | a9990d62（那句是 label 里的 Text） | S:185-186（原来卡的读屏名一直只有项名，`SetDescription` 不改它） | **本次补上** |
| 56 | 「压缩包不出」「名字乱码时才有」「音频、视频才有」 | a9990d62 FMI `absence` | R:311 `Absence`「压缩包不出」（同 mac）；另两项 Windows 没有 | **复查补上**（另两项不适用） |
| 57 | 变灰的行选单照样能改 | a9990d62 | S:136 选单不禁用 | 已有 |
| 58 | 「翻译图中文字」只在选中一张图时出，交过来几张也只翻第一张 | 5647cab4 FM `selected.count == 1`、FL `files[0]` | R:420 `MultiSelectModel = Single` + 图片的 `AppliesTo`；H:447 `paths[0]`（Single 在级联里管不管用待 R240 ② 核） | 已有 |
| 59 | 翻译图中文字：认字、原文记进剪贴板历史、翻译浮窗出译文 | 5647cab4 AppDelegate+ShotText `translateText(inImage:)` | H:687-696 → `TranslateHost.ShowRecognized`（记历史；开着「复制识别出的原文」时也写剪贴板） | 已有 |
| 60 | 翻译图中文字不激活 App（前台留在访达） | 5647cab4 FM `hand("translate")` activates = false | 不跟：Windows 的翻译浮窗从截图翻译、钉图的「翻译」打开时都拿焦点（输入框能直接改），这里同它们 | 不跟 |
| 61 | 读不了：「没能读这张图 · 读不了，或者还没从 iCloud 下载」 | 5647cab4 | H:681-684「读不了，或者文件太大」；没装识字组件另说（H:674-679） | 已有 |
| 62 | iCloud 里没下载的图不读（一读就整个下载、主线程等着） | 5647cab4 `notDownloaded` | H:851 看 `FILE_ATTRIBUTE_RECALL_ON_DATA_ACCESS`（0x400000）和 `OFFLINE` 就不读（不触发下载），说「读不了、文件太大，或者还没从云盘下载」 | **复查补上** |
| 63 | 「钉到屏幕」选中的都是图片时出；先挑出图片再数，一次最多 5 张 | 5647cab4 FM、`pinImages`、FMI `maxPins` | R:421 图片的 `AppliesTo`、R:144 `MaxPins`；H:718-720 | 已有 |
| 64 | 钉在鼠标所在屏的**中央**，几张往右下依次错开 24，让开已有的钉图 | 5647cab4 `PinBoard.clipboardFrame` → `pinFrame`（屏幕可见区正中） | H:960-970 `PinCentered` → R:504-534 `PinFrame`：鼠标所在屏工作区正中，那一格有钉图就往右下错开 24 × 缩放（复查 A17，用 `PinHost.Centers`） | **复查补上**（只在资源管理器这条路） |
| 65 | 钉上时不激活，前台还是访达 | 5647cab4 FM `hand("pin")` | 不跟：Windows 钉图钉上就拿焦点（能直接按键缩放、Esc 关），同截图钉图（`KittyTools/Screenshot/PinWindow.cs:119-123`，共用） | 不跟 |
| 66 | 钉图的提示：全没钉上「没能钉到屏幕」；有没钉上的「有 N 张没钉上」（超了另说一次最多 N 张）；超了「一次最多钉 N 张 · 后面的没钉」 | 5647cab4 `pinImages` | H:733-746（读不了的说法换成「文件太大」；选中的没有图片说「选中的不是图片」） | 已有 |
| 67 | 「移动到」「复制到」列插着的 U 盘、外接盘（盘图标；磁盘映像不列；常用里有的不重复；推出了就没了） | 5647cab4 D1 FM `externalVolumes` | 级联里列插着的 U 盘、USB 移动硬盘（按总线类型认，VHD、网络盘不列），隐藏窗口收到 WM_DEVICECHANGE 时重读；点的时候还要在当前名单里 | **复查补上**（WM_DEVICECHANGE 要上机核） |
| 68 | 移动到 / 复制到的 ⓘ 写「插着的 U 盘和外接盘」 | 5647cab4 FMI `info` | ⓘ「送到桌面、文档、下载、最近选过的文件夹、插着的 U 盘和移动硬盘，或者另选一个。不会覆盖：…」 | 已有；**复查改** |
| 69 | 网址的 `to` 带「.」「..」不认 | 5647cab4 FL `parse` | 不适用：没有 `to`，目标是选文件夹框给的 | 不适用 |
| 70 | 冒烟 3：右键文件 → 第一层 拷贝路径 / 移动到 / 压缩为 + 「Kitty Tools」（拷贝名称、复制到、在“终端”中打开、自定菜单…） | 5647cab4 HANDTEST | Windows 手测 3222（没有「在“终端”中打开」） | 已有 |
| 71 | 冒烟 4：zip 上解压排第一；图片上拷贝图中文字排第一、Kitty Tools 里翻译和钉图；选两张图没有翻译 | 5647cab4 HANDTEST | 手测 3221、3224（zip 上照出「压缩为」，第 11 行） | 已有 |
| 72 | 冒烟 5：空白处第一层 新建、拷贝路径 | 5647cab4 HANDTEST | 手测 3221（空白处没有收进去的项，所以没有「Kitty Tools」） | 已有 |
| 73 | 冒烟 7：全收进去 → 第一层只剩「Kitty Tools」；全不显示 → 一项都没有 | 5647cab4 HANDTEST | T:257-260、T:271；手测 3223 | 已有 |
| 74 | 冒烟 19 / 20：关掉翻译 / 截图 → 右键和设置里都没有那一项 | 5647cab4 HANDTEST | 翻译：手测 3226；截图：新手测 C（§4） | **本次补上**（截图那一半，同第 35 行） |
| 75 | mac 独有、Windows 没有的项：剪切 / 粘贴（和「粘贴」总在第一层）、⌘X ⌘V、发送替身到桌面、修复乱码文件名、拷贝哈希、隐藏 / 扩展名、切换隐藏文件、彻底删除、在 App 中打开（`openWith` 成一项）、转文字、工具栏按钮（不套子菜单、全关时一行灰字）、模板文件夹、常用文件夹、「重新启动访达…」、App 另出一份访达菜单图标 | 9aa606bc–5647cab4 | PLAN-v33 §2 第 7、8、12 条 | 不适用 |

合计 75 行：已有 48、本次补上 9 行（第 8、10、23、35、36、45、53、55、74 行；第 74 行和第 35 行是同一处改动，实际 8 处）、不跟 15、不适用 3（第 75 行一行汇总了 mac 独有的十几项）。

#### 2. 本次补上的改动

1. **H**
   - H:171-184 新加 `Listed(item)`：翻译图中文字看「翻译」、**钉到屏幕看「截图」**、压缩解压看有没有 tar；`Placement` 改成 `Listed ? SettingPlacement : Off`。菜单（注册表）、预览、设置页的行三处都走它（原来条件在 H 和 S 各写一份，钉到屏幕两处都漏了）。
   - H:397「自定菜单…」改成 `ShellRuntime.Instance?.ShowSettingsItem("finderMenu.items")`：落到「右键菜单」那一组、描一圈（同 mac `SettingsItem.finderItems`）。
   - H:712-716 `PinImagesAsync` 开头：截图关着说「这一项没做成 · 「截图」在 Kitty Tools 里关着」；删掉「截图在 Windows 上不能关」那句错的注释。
   - 文件头 H:6-7 补一句截图关着时的钉到屏幕。
2. **S**
   - S:92 行的过滤改成 `ExplorerMenuHost.Listed(item)`（钉到屏幕截图关着时不列）。
   - S:28、S:146-148 每一行多记名字的 TextBlock（从 Card 里文字那一列取，不改 `SettingsUi`）。
   - S:170-187 切换右键时：没有的那一项名字变 secondary（有了就 `ClearValue` 回原色），卡的读屏名改成「名字，图片才有」。
   - S:234 预览里「自定菜单…」前那道分隔线去掉（注册表里没有，mac 也不加）。
   - 文件头、`AddExplorerItem` 注释照新样子改。
3. **T**（`PreviewLikeTheMac`）
   - T:309-327：全第一层、全收进两种放法 × 四种右键，预览出的每一行（解压是两行）在注册表对应那一处（文件 / 空白处的 shell、或「Kitty Tools」级联里）都有同名的一项（同 mac 锁 `appears` 和扩展 `build` 一致）。
   - T:329-330：`SettingsIndex.Matching("关闭图标")` 搜得到 `finderMenu.icons`（同 mac #85 的那条单测）。

R、`TarArchives.cs`、`ExplorerFiles` 等没改。

#### 3. 要你改的共用文件

1. **必须**（不加的话 L10n 单测会报漏翻）：`windows/KittyTools.Core/L10n/L10nTable.Notes.cs:357`（`「翻译」在 Kitty Tools 里关着` 那一行）后面加一行：
   ```csharp
   ("「截图」在 Kitty Tools 里关着", "Screenshot is turned off in Kitty Tools"),
   ```
   英文照 mac `Localizable.xcstrings`。这次只新加了这一条界面字；别的（「这一项没做成」「{0}，{1}」…）表里都有。
2. **钉在哪（第 64 行，二选一）**：
   - **A（推荐，对齐 mac）** `windows/KittyTools/Screenshot/PinWindow.cs:882-883` 把以鼠标为中心改成鼠标所在屏工作区的正中（mac `pinFrame`：`visible.midX/midY` + 序号 × 24 往右下）：
     ```csharp
     var left = Math.Clamp(area.X + (area.Width - width) / 2 + offset, area.X, area.X + area.Width - width);
     var top = Math.Clamp(area.Y + (area.Height - height) / 2 + offset, area.Y, area.Y + area.Height - height);
     ```
     `:868-871` 的注释「以鼠标为中心」改成「鼠标所在屏的正中」。注意：剪贴板面板的钉图、「钉住剪贴板内容」也走这个函数，mac 那两处也是屏幕正中（`clipboardFrame`），一起对齐了；方法名 `ShowNearCursor` 想改的话顺手改。
   - **B（不动共用文件）**：告诉我，我把 R:210 的 ⓘ 改成「以鼠标为中心钉在屏幕上」，`L10nTable.Notes.cs` 里那一条的中英两份跟着换（英文：`Shown only when images are selected: pins them centered on the pointer, offset one after another, up to {0} at a time.`），并在 MAC-DIFF 记一条。
3. **可选**：`windows/KittyTools.Core/SettingsIndex.cs:460` 搜索词 `"图标,关闭图标,样式,统一,对齐"` 改成 `"图标,关闭图标,彩色,样式,统一,原生,系统菜单,对齐"`（mac `search.finderMenu.icons`）。
4. **文档**（`windows/` 下但不在我能改的列表里）：
   - `PLAN-v45.md` §1「22 图片右键」那一行「翻译关着不出」后加「；截图关着不出钉到屏幕」；§4 3228 改成「→ 打开 设置 › 资源管理器右键，落到「右键菜单」那一组、描一圈」；§4 末尾并进下面 §4 的手测。
   - `MAC-DIFF.md`「资源管理器右键」那条再加：翻译图中文字的浮窗、钉上的图都拿焦点（mac 前台留在访达）；读屏逐行读预览（mac 合成一块）；设置行首是家族色块（mac 是菜单里那个分类色方块）；OneDrive 占位的图照读（mac iCloud 没下载的跳过）。第 2 条选 B 时再加「钉图以鼠标为中心」。

**新界面字中英对照**：只有一条，`「截图」在 Kitty Tools 里关着` → `Screenshot is turned off in Kitty Tools`。

#### 4. 手测草稿（接在 3229 后面，编号你排）

A. **「自定菜单…」落点**：右键一个文件（Win11 点「显示更多选项」）›「Kitty Tools」›「自定菜单…」→ Kitty Tools 的设置窗到最前，打开 设置 › 插件 › 资源管理器右键，滚到「右键菜单」那一组、描一圈两秒；设置窗原来关着、原来开在别的页上各试一次。

B. **预览里没有分隔线**：设置 › 资源管理器右键，预览切到「文件」→ 右边展开的「Kitty Tools」那一列里，「复制到…」下面直接是「自定菜单…」，中间没有横线；再到资源管理器里右键文件看「Kitty Tools」，两边一样。

C. **截图关着时没有「钉到屏幕」**：设置 › 截图 关掉「启用截图」→ 设置 › 资源管理器右键 里没有「钉到屏幕」那一行，预览切到「图片」时「Kitty Tools」里也没有它；右键一张 PNG → 没有「钉到屏幕」。先右键把菜单开着、再去设置里关掉截图、回来点「钉到屏幕」→ 底部提示「这一项没做成 · 「截图」在 Kitty Tools 里关着」，什么都没钉。打开截图回来 → 三处都回来。

D. **切右键时名字变浅、读屏读得到**：预览切到「图片」→「新建文本文件」那一行色块变淡、名字变成灰的、下面「空白处才有」；切回「空白处」→ 名字回到黑字（深色模式下是白字）、那一句没了。开着讲述人，Tab 到选单、再往上到那一行 → 读「新建文本文件，空白处才有」；切到能出的那种右键后只读「新建文本文件」。

E.（第 64 行选 A 之后）**钉在屏幕正中**：两块屏，鼠标在副屏上右键三张图 ›「钉到屏幕」→ 三张钉在副屏工作区正中、往右下依次错开，不是钉在鼠标那里；剪贴板面板的钉图、「钉住剪贴板内容」同样在屏幕正中。

### 7.2 外部推送（mac b2d2301d a1f0d600 afc26c64 4d5b5bd5，745898d3 卡片那一部分）

worktree `kitty-win-v38-misc`，只动了自己能改的 6 个文件。没编译（没有 .NET）。行号是改完后的工作副本；`Shell/Notice.cs` 另有会话在改，那边的行号以 2026-12-11 这一刻的工作副本为准、下面同时给了能搜的原文。

缩写：NL = `windows/KittyTools.Core/NotifyLink.cs`，PL = `windows/KittyTools/Shell/PublicLinks.cs`，EN = `windows/KittyTools/Settings/SettingsWindow.ExternalNotices.cs`，SW = `windows/KittyTools/Settings/SettingsWindow.cs`，SI = `windows/KittyTools/App/SingleInstance.cs`，PG = `windows/KittyTools/App/Program.cs`，IDX = `windows/KittyTools.Core/SettingsIndex.cs`，L10N = `windows/KittyTools.Core/L10n/L10nTable.Shell.cs`。mac 那一栏：NotifyLink / PublicLinks / Page = `macos/KittyTools/Shell/NotifyLink.swift`、`Shell/PublicLinks.swift`、`Settings/ExternalNoticesPage.swift`，Island = `Shell/Island.swift` / `IslandView.swift`。

#### 1. 核对表

| 细节 | mac（提交 / 文件） | Windows（文件:行，或「不跟：原因」） | 状态 |
|---|---|---|---|
| **A. 网址与字段** | | | |
| 1. 方案 kittytools，Dev 版 kittytools-dev；发布后只加不改 | b2d2301d Base / Debug.xcconfig `PUBLIC_URL_SCHEME` | PL:43-47 | 已有 |
| 2. 网址什么时候登记 | b2d2301d Info.plist 一直登记，App 里按开关理 | PL:298-346 只在开关开着时写 HKCU\Software\Classes\<方案>（命令 `exe --link "%1"`），关掉删、exe 换地方重写；关着时网页连「要打开吗」都问不出 | 换成 Windows 的做法（§2.2） |
| 3. 卸载、移除时删登记 | （mac 随 .app 删） | UninstallCleanup.cs:40、SW:5216 | 换成 Windows 的做法 |
| 4. 主机名只认 notify，大小写不论，后面的路径不管 | b2d2301d NotifyLink `url.host()` | NL:57-64（原来 `notify/x?title=` 不认） | **本次补上** |
| 5. 别的动词（run/…）不认 | b2d2301d NotifyLink | NL:61 | 已有 |
| 6. 整条最长 8 KB | NotifyLink `maxLength` | NL:32、:45；PL:84 | 已有 |
| 7. title 必填，收拾完是空的不认 | NotifyLink | NL:104-108 | 已有 |
| 8. 同名字段取第一个 | NotifyLink | NL:80 | 已有 |
| 9. 「+」当空格，openUrl 里的不换 | NotifyLink `plusIsSpace` | NL:96、:121 | 已有 |
| 10. 认不出的字段不管 | NotifyLink | NL:76-85 | 已有 |
| 11. level：info / success / warning / error，大小写不论，不认识的当 info | NotifyLink `Level` | NL:111-117 | 已有 |
| 12. duration 夹进 2–30 秒，不是数、不是有限数当没写 | NotifyLink `durationRange` | NL:118-120 | 已有 |
| 13. 没写 duration：按语气、有没有说明、有没有按钮 × 「提示停多久」；来源那一行、「不再接收」不算说明不算按钮 | b2d2301d Island.dwell（origin 不是 Action） | PL:502-505 用 NoticeRules.Seconds 自己算（原来说明里总有来源那一行、按钮里总有「不再接收」，每条都按「带按钮」停 6 秒） | **本次补上** |
| 14. 写了 duration：照它停，不乘「提示停多久」 | b2d2301d `Content.dwell` | PL:504 → Notice ShowCore 的 seconds | 已有 |
| 15. body 最多 400 字、留换行；只有空白当没写 | NotifyLink | NL:110、:122 | 已有 |
| 16. openUrl 按网址解析 | NotifyLink | NL:121 | 已有 |
| 17. bundleId（点一下切到那个 App） | b2d2301d NotifyLink / PublicLinks.actions | 不跟：Windows 没有 bundle id（§2.7），字段照收不报错 | 不跟 |
| 18. sound = 1 / true / yes / default → 响设置里那一声 | a1f0d600 NotifyLink.sound | NL:131 | 已有 |
| 19. sound 不写 / 空 / 0 / false / no / none → 不响 | a1f0d600 | NL:133 | 已有 |
| 20. sound 写声音名 → 响那一声；名字只认一段字，file: 和路径不认 | a1f0d600 `ReminderSound.isValid` | NL:138（`Reminders.IsValidChime`、`ChimeFilePrefix`） | 已有 |
| **B. 外来的字怎么收拾** | | | |
| 21. 控制字符去掉（\r、BEL…），\r\n 只留 \n | NotifyLink.clean | NL:152-163 | 已有 |
| 22. tab 变空格 | NotifyLink.clean | NL:158 | 已有 |
| 23. 换行：标题里变空格，说明里留着 | NotifyLink.clean `keepsLines` | NL:154-157 | 已有 |
| 24. 行分隔符 / 段分隔符（U+2028 / 2029）当换行 | NotifyLink.clean | NL:171-173 | 已有 |
| 25. 格式字符去掉（改方向 U+202E、零宽 U+200B…），留连 emoji 的 U+200D | NotifyLink.clean | NL:164-170 | 已有 |
| 26. 首尾空白去掉 | NotifyLink.clean | NL:183 | 已有 |
| 27. 超长按用户看到的字（字素）截、加「…」 | NotifyLink.clean | NL:184-190 | 已有 |
| 28. 标题 80、说明 400 | NotifyLink `titleLimit` / `bodyLimit` | NL:34-35 | 已有 |
| 29. 来源的名字收拾（40 字、单行）；管道收到的再收拾一遍 | PublicLinks.sender | PL:138、:277 | 已有 |
| 30. 域名照网址里的写法（国际化域名是 xn--），再收拾（60 字） | PublicLinks.actions `host(percentEncoded:)` | PL:527 `IdnHost` | 已有 |
| **C. openUrl 只开哪些** | | | |
| 31. https / http，有主机才开 | NotifyLink.opens | NL:205-208 | 已有 |
| 32. file: 一律不开 | NotifyLink.opens | NL:200 | 已有 |
| 33. 本 App 自己的网址不开（绕一圈） | NotifyLink.opens `ownSchemes`（还有 bundle id 那个） | NL:200、PL:72（kittytools、kittytools-dev；Windows 没有 bundle id 方案） | 已有 |
| 34. 别的方案只在默认打开方式就是发送方时开（它自己的链接）；命令行没有自己的链接 | NotifyLink.opens | NL:210-215、PL:546（AssocQueryString）；发送方在 Windows 目录里的只开 https / http（复查 A2：search-ms、ms-settings 的打开方式就是系统程序自己） | 已有；Windows 目录那条**复查补上** |
| 35. 交给别的程序的（ms-settings、ssh、smb）不开 | NotifyLink.opens | NL:210 | 已有 |
| 36. 按钮「打开 <域名>」 | PublicLinks.actions | PL:527 | 已有 |
| 37. 发送方自己的链接：按钮「打开「X」」（显式 key links.openApp） | PublicLinks.openTitle | PL:528 | 已有 |
| 38. 点提示本身 = 打开那个（opens 类） | PublicLinks.actions `opens: true` | PL:529 `Opens: true` | 已有 |
| 39. 开不了的不出按钮，日志只记方案 | PublicLinks.actions | PL:533 | 已有 |
| **D. 限频** | | | |
| 40. 每个来源 10 秒最多 5 条 | NotifyLink.Throttle | NL:243-244 | 已有 |
| 41. 超了停 1 分钟，那一下说一次「「X」 / 命令行程序发得太频繁，先停 1 分钟」（警告） | PublicLinks.show `.mute` | NL:245、PL:484-488 | 已有 |
| 42. 停着时来的直接丢 | Throttle `.drop` | NL:254-257 | 已有 |
| 43. 同一来源同样的字（标题 + 说明）3 秒内只出一次 | Throttle `echo` | NL:246、PL:480 | 已有 |
| 44. 来源之间互不影响 | Throttle | NL:248-252（按来源记） | 已有 |
| 45. 限频在允许之后、出提示之前算（问的那条不算） | PublicLinks.show | PL:478-489 | 已有 |
| **E. 认发送方** | | | |
| 46. 从哪认 | b2d2301d 苹果事件审计令牌 | PL:97 起 `KittyTools.exe --link` 的父进程（Identify） | 换成 Windows 的做法（§2.1） |
| 47. 什么时候认 | 收到网址那一刻 | PG:18-21 第一步认出是网址起的 → PG:81-95 `Link`，单实例之前认（父进程可能马上退出）；只认「--link 网址」正好两个参数，别的开关一律不看（复查 A1：网址里没转义的引号会进命令行；NL:322 LinkArgument，单测 LinkLaunchTakesExactlyTwoArguments） | 换成 Windows 的做法；参数那条**复查补上**（高危） |
| 48. 发完就退出的 → 命令行 | afc26c64 `hasExited` | PL:102-107 | 已有 |
| 49. 进程号被别人接着用（比我们起得晚）→ 命令行 | —（mac 没有这一层） | PL:147-162 StartedBefore | 换成 Windows 的做法 |
| 50. 发送方退出途中 / 退出了只剩僵尸：每 20 ms 再认、最多 0.5 s，退出了算命令行 | 4d5b5bd5 `identify` 重试 + sysctl SZOMB | PL:109-121、:164-180（读不了位置时看 HasExited；Windows 已退出的进程 QueryFullProcessImageName 读不出，原来直接当「认不出」丢掉） | **本次补上** |
| 51. 一直认不出（受保护的进程读不了位置） → 不理 | b2d2301d「认不出是谁打开的网址，没理」 | PL:123-126 → PG:83-87 不起来、不转；这个进程里不写日志（Log 在 Main 里还没开） | 已有（日志不跟） |
| 52. 不在 .app 里的（终端、脚本、钩子）都算「命令行」一个来源 | b2d2301d outermostApp | PL:133-136 控制台程序（PE 子系统 3）算命令行；NL:323-342 | 换成 Windows 的做法（§2.1） |
| 53. 来源编号：团队签名的按「团队 + bundle id」，别的按「bundle id + 位置」 | b2d2301d PublicLinks.key | 签名有效的 NL:360 `pub:<发行商>:<exe 名>`（PL:126 → PublicLinks.Signer.cs），别的 `app:<exe 路径小写>` | 换成 Windows 的做法；**复查补上**按发行商认 |
| 54. 团队只认证书链到 Apple、叶子 OU 对得上的；团队号只认大写字母数字 | b2d2301d verifiedTeam / isTeamID | PublicLinks.Signer.cs：WinVerifyTrust（不弹界面、不查吊销、只用缓存）验过，名字取同一份验证状态里签名者的证书（不另读文件里没验过的签名块）；系统程序是目录签名，这里验不过，按路径认 | **复查补上** |
| 55. 辅助程序（Helper.app）算最外层那个 App | b2d2301d outermostApp | 不跟：Windows 没有包，父进程就是起网址的那个 exe；浏览器的子进程 exe 名同主程序，浏览器表认得 | 不跟 |
| 56. 系统替别人打开网址的中转进程（svchost、RuntimeBroker…）→ 不理 | — | NL:411-416（explorer、rundll32 也算：Win+R、.url、快捷方式都是它们转手，复查 A2）、PL:128 | 换成 Windows 的做法（§2.1）；explorer / rundll32 **复查补上** |
| 57. 名字：App 的显示名 | b2d2301d AppCatalog.systemName（跟系统语言） | PL:138 文件说明（FileDescription），没有就文件名 | 换成 Windows 的做法 |
| 58. 浏览器一律不认（分不出是哪个网站） | b2d2301d isBrowser | PL:128-131 认出 → PG:83 `Link` 里直接退出，不转给在跑的那个、也不把退出了的 Kitty 拉起来（复查 A8；原来起来只为记一句 browser-ignored） | 已有；**复查改** |
| 59. 怎么认浏览器 | b2d2301d 登记能开 https 的 App，按 bundle id 比（Safari 是替身） | NL exe 名表（含 WebView2 宿主、国内几家）+ PL:187-236 StartMenuInternet、https 默认打开方式、RegisteredApplications 里登记了 http / https 的全部程序（复查 A9） | 换成 Windows 的做法（§2.1）；RegisteredApplications **复查补上** |
| 60. 本 App 自己发的不理 | b2d2301d 比 bundle id | PL:390-393 比 exe 路径 | 已有 |
| 61. 转给在跑的那个：只认管道那头是本 exe | — | SI:144、:170；PL:284-292 | 换成 Windows 的做法（§2.3） |
| 62. 管道是按行的：网址里不许有换行、NUL | — | PL:85 | 换成 Windows 的做法 |
| 63. 冷启动：岛和偏好起来后再过一遍 | b2d2301d `ready()` | PG:75、ShellRuntime.cs:232 ReceivePending | 已有 |
| 64. 认不出的网址（太长、带换行）不当回事 | b2d2301d「认不出的网址，没理」 | PG:83-87：参数不是正好两个、拆不出网址也直接退（原来往下走成普通启动，在跑的那个收到「打开设置」弹设置窗） | 本次补上 |
| 65. 资源管理器右键那条网址（--explorer）不受影响 | b2d2301d 访达扩展的网址按 scheme 分开 | PG:56、:68 | 已有 |
| **F. 开关、问一次、名单** | | | |
| 66. 总开关默认关 | b2d2301d `Prefs.externalNotices` 没存过 = 关 | App/Settings.cs:676 | 已有 |
| 67. 关着时什么都不做 | PublicLinks.handle | PL:395-399（关着时网址也不登记，见 2） | 已有 |
| 68. 每个来源第一次问「「X」想显示提示」/「命令行程序想显示提示」 | PublicLinks.ask | PL:446 | 已有 |
| 69. 问的那条不带说明（标题要放得下） | PublicLinks.ask | PL:455-456 | 已有 |
| 70. 问的那条挂 30 秒 | PublicLinks `askTime` | NL:307、PL:456 | 已有 |
| 71. 两个按钮一开始都露着 | PublicLinks.ask `isPinned` | `NoticeHost.ShowAsk`（Notice.cs:966）：「不允许」「允许」一出来就并排露着（「允许」是主按钮、在最右），没有 ×，停上去不变宽（同挂着的提醒那种排法 `_buttonsOut`，复查 A3） | **复查补上**（原来收着只露「允许」，一键就是允许） |
| 72. 问的那条前面是来源的图标、铃铛 | PublicLinks.ask `.source(icon)` | ShowAsk 前导画发送方 exe 的图标（`ShellIcons.LoadPng`，按路径缓存），命令行是灰底的命令提示符（Notice.cs:1744-1800） | **复查补上** |
| 73. 没点 = 这次不允许、下次再问 | PublicLinks.ask | PL:427（过了 30 秒同一来源再来就重新问） | 已有 |
| 74. 允许 → 记名单、补出等着的那条（这时开关还开着才补） | PublicLinks.answer | PL:463-476 | 已有 |
| 75. 不允许 → 记名单，以后不显示、不再问，设置里能改 | PublicLinks.handle `false?` | PL:409-413 | 已有 |
| 76. 一次只问一个来源：问着时别的来源来的这次不问、也不显示 | PublicLinks.ask | PL:429-433 | 已有 |
| 77. 问着时同一来源又来：换掉等着的那条，不另问 | PublicLinks.ask `prompt?.notice = notice` | PL:438-442 | 已有 |
| 78. 问的那条被别的提示换走、点了 × 后同一来源再来：再问一次 | b2d2301d `island?.content == open.shown` | PL:435-442（露着的问题带按钮、一定算 HoldsOutside，不算 = 它不在了；被自家另一条带按钮的换走时认不出，ponytail） | **本次补上** |
| 79. 问的那条还排着时同一来源再来：不另问 | `open.shown == nil` | PL:439（Shown 标记） | 已有 |
| 80. 问的那条也排在忙着的提示后面 | PublicLinks.ask → whenFree | PL:447 | 已有 |
| 81. 专注模式开着时不问、只记不弹；开关开着时一直读专注模式 | b2d2301d SystemFocus.wanted `external` | PL:423-427 全屏程序、全屏 D3D、演示模式（SHQueryUserNotificationState 2 / 3 / 4，NL:367）时不问、不弹，只记一句 links.quiet；专注模式本身认不出（PLAN-v30 §2） | **复查补上**（认得出的那几种） |
| 82. 被挡下的也刷新「上次发来」，不被新来的挤出名单 | PublicLinks.handle `touch` | PL:411 | 已有 |
| 83. 「上次发来」一分钟内只写一次，名字位置变了照写 | PublicLinks.touch | NL:383-395 | 已有 |
| 84. 名单最多 50 个，按上次发来先后、旧的挤掉 | PublicLinks `maxSources` / encode | NL:304、:398 | 已有 |
| 85. 「不再接收」→ 这个来源记成不允许、这条收起；名单里已经没有就照最近发来的补上 | Island.muteOrigin → setAllowed、`seen` | PL:537、:638-652、:401-406 | 已有 |
| 86. 设置里移除 = 下次发来时再问 | Page 右键「移除」 | PL:655-660 | 已有 |
| **G. 忙着时排着** | | | |
| 87. 自家进行中的、带按钮的、挂着的提醒露着时，外来的排着 | b2d2301d Island.holdsOutside | Notice.cs HoldsOutside；PL:557-595 | 已有 |
| 88. 外来的不挡外来的：下一条外来的直接换上 | b2d2301d holdsOutside `content.origin == nil` | PL:510 `NoticeHost.ShowOutside`（原来「不再接收」让每条外来的都带按钮、都算 HoldsOutside，连发时一条等上一条收了才出）。**要 Notice.cs 加 ShowOutside，见 §3 第 1 条** | **本次补上**（要你加 Notice.cs） |
| 89. 最多排 5 条，挤掉最早的 | `holdLimit` | NL:310、PL:566-569 | 已有 |
| 90. 排 60 秒，每半秒看一次，空了按先后出 | `holdTime` | NL:312、PL:574、:583-588 | 已有 |
| 91. 排过期的 | mac 记进最近的提示 | 丢掉 | 不跟（§2.6 没有最近的提示） |
| 92. 「太频繁」那句、问的那条也排 | whenFree | PL:487、:447 | 已有 |
| 93. 鼠标停在提示上时外来的也排 | （mac 不算） | Notice.cs HoldsOutside 含 `_hovered` | 换成 Windows 的做法（提示悬停时新来的本来就排） |
| **H. 提示长什么样** | | | |
| 94. 语气：成功绿勾、警告橙三角、出错红圆 | Island.symbol(for:) | PL:492-497 只有普通 / 警告 / 出错，success 当普通 | 换成 Windows 的做法（NoticeTone 没有成功，Kitty 自己的成功提示也一样） |
| 95. 出错时岛左右抖一下 | Island（error） | 77d0b208 起顶部胶囊出错时左右抖一下（mac IslandView shake）；底部样式不抖 | 有（表过时） |
| 96. 前面是来源的图标，成功 / 警告 / 出错挂在右下角 | b2d2301d `Leading.source` | 外来提示前导是来源图标，警告 / 出错右下角挂 13 的语气色小圆「!」、一圈卡片底色隔开（Notice.cs:407-438、:1744）；信息、成功不挂 | **复查补上** |
| 97. 「来自「X」」/「来自命令行」 | b2d2301d IslandView.originRow（展开卡片最下面一行） | 展开卡片最下面一行左边（Notice.cs:516-563、:1839 `FillOrigin`），不在说明里 | 已有；位置**复查改**成 mac 那一行 |
| 98. 来源那一行上面一条细线、左右撑开 | 745898d3 IslandRule | 来源那一行上面一条 1 DIP 白 0.14 的发丝线、左右撑满（Notice.cs `_originRow`） | **复查补上** |
| 99. 「不再接收」：展开卡片最下面一行右边，小字、暗、键盘够不着 | b2d2301d originRow | 来源那一行右边：12 号 Medium white 0.75、透明底、`IsTabStop = false`（键盘够不着），按下缩 0.96 淡 0.8，点了收起、这个来源不再接收（`ShowOutside` 的 mute）；不再是按钮，没有 openUrl 的外来提示收着时没有按钮 | **复查补上** |
| 100. 来源一行冒充不了（Kitty 自己写，不是发送方写的） | b2d2301d originRow 注释 | 最后一行；说明写满 4 行（展开的详情 MaxLines 4）时来源那行被挤出去，发送方能在说明里自己写一行「来自「别的」」，见 §3 第 4 条 | 待定（要 Notice.cs 或改排法） |
| 101. 收着那一行里的说明 | mac 收着时一行 | 说明带换行（每条有 body 的外来提示都带：body + \n + 来源）时收着那一行排成两三行、顶出行高，见 §3 第 2 条 | 待定（要 Notice.cs 一行） |
| 102. 展开的卡片在刘海屏上至少铺满岛宽、× 在右上角 | 745898d3 IslandView.card `openExtra` | 不跟：Windows 卡片自己排（顶部胶囊归 Notice.cs 那一块） | 不跟 |
| **I. 提示音** | | | |
| 103. 网址里没要不响 | a1f0d600 chime | PL:603 | 已有 |
| 104. 设置里选「不响」时谁都不响（写了声音名也不响） | chime `chosen.isEmpty` | PL:608-612 | 已有 |
| 105. 录屏、录音时不响 | chime `Chime.isRecording` | PL:603 | 已有 |
| 106. 全局 5 秒最多一声 | `soundGap` | NL:315、PL:603、:614 | 已有 |
| 107. 网址里的声音名这台电脑上没有 → 设置里那一声 → 都没有放默认（玻璃） | chime | PL:615 | 已有 |
| 108. 只在提示真的出来那一刻响（排着、过期不响） | show → whenFree run | PL:507-512 | 已有 |
| 109. 问的那条不响 | ask 不 chime | PL:447-460 | 已有 |
| 110. 新的一声换掉正在放的 | `playing?.stop()` | ReminderSound.Play | 已有 |
| 111. 一声最多放 5 秒 | `soundLimit` | PL:639-640 `ReminderSound.Play(…, limitSeconds: 5)`（NL:351 SoundSeconds）；设置页试听也是 5 秒（EN:165、:213） | **复查补上** |
| **J. 前台、日志** | | | |
| 112. 系统因为打开网址把本 App 拉到前台时还回去（0.5 s 内） | b2d2301d giveBackFront | 提示窗口本来不激活；本次转发 link 时不再 AllowSetForegroundWindow(ASFW_ANY)（SI:103-108），别的程序发一条不给任何进程抢前台的机会 | 换成 Windows 的做法；**本次补上**转发那一处 |
| 113. 提示的字不进日志，只记来源、语气 | Log.links | PL:506、:412、:431、:533 | 已有 |
| 114. 认不出的网址记一句 | mac 记主机名 | PL:380 `links.unknown-url` | 已有 |
| **K. 设置页** | | | |
| 115. 通用 ›「提示」最下面一行「其他 App 发来的提示 ›」，行尾「关 / 开 / 允许了 N 个」 | b2d2301d GeneralTab、Page.value | SW:1367-1369、EN:18-28 | 已有 |
| 116. 这一行的副标题 | （mac 没有） | SW:1368「脚本、AI 工具推来的提示」 | 换成 Windows 的做法 |
| 117. 这一行的「新」 | GeneralTab `isNew(.generalExternal)` | 不跟：WhatsNew 等发版时挑（mac 这一版更新日志也还没写） | 不跟 |
| 118. 子页标题「其他 App 发来的提示」 | SettingsSubpage `.generalExternal` | IDX:72 | 已有 |
| 119. 页头一句同行尾；拨了来源的开关跟着变 | Page `status:`（AppStorage 现读） | EN:37；EN:70-75 拨来源开关后重建这一页（原来页头不变） | 已有；跟着变**本次补上** |
| 120. 开关行标题「接收其他 App 发来的提示」 | Page | EN:38 | 已有 |
| 121. 开关行副标题 | mac「…能把提示推到屏幕顶上」 | EN:38「…推到屏幕上」（提示可能在底部） | 换成 Windows 的做法 |
| 122. 开关行 ⓘ | mac「每个 App 第一次发来时先问你；浏览器打开的不接收；专注模式开着时只记下、不弹出。」 | EN:44 去掉专注那句、加「只在开着时登记 kittytools:// 网址，关掉就删掉」 | 换成 Windows 的做法 |
| 123. 「提示音」行：副标题「网址里带 sound=1 的提示才响」 | a1f0d600 Page.soundPicker | EN:215 | 已有 |
| 124. 选单：不响 ｜ 系统的 ｜ 个人「声音」文件夹 + 选过的文件 ｜（这台 Mac 上没有的那个）｜ 选择文件… | a1f0d600 | EN:138-147（Windows 没有个人「声音」文件夹，只有选过的文件；没有的那个用 ChimeTitle 标出来） | 已有 |
| 125. 没存过 = 玻璃（提醒的默认），空串 = 不响 | Prefs.externalSound | EN:141、App/Settings.cs:682 | 已有 |
| 126. 选了就试听一声 | soundPicker | EN:165、:213 | 已有 |
| 127. 「选择文件…」取消了选单回到原来那项 | `pickerReset` | EN:172 | 已有 |
| 128. 选的文件拷进数据目录（20 MB 以内、放得出来才收） | ReminderSound.importFile | EN:188（ImportAsync） | 已有 |
| 129. 选文件出错的说法 | mac 橙字写在这一行下面 | EN:191-200 出一条提示 | 换成 Windows 的做法 |
| 130. 选文件面板上一句「…最多放 5 秒」 | panel.message | EN:217 写进提示音那一行的说明「…自己选的音频（20 MB 以内）提示出来时最多放 5 秒」（FileOpenPicker 没有说明一栏） | **复查补上**（写在行说明里） |
| 131. 离开这一页停试听 | `.onDisappear stopPreview` | SW:618 BuildPage 时 StopPreview | 已有 |
| 132. 小节「来源」（显式 key external.sources） | Page | EN:47 | 已有 |
| 133. 空状态「还没有程序发来过提示」 | Page | EN:49-52 | 已有 |
| 134. 每行前面的图标：程序的图标 / 命令行符号 | Page row `icon(forFile:)` / `apple.terminal.fill` | EN:77-94（原来程序那行没有图标） | **本次补上** |
| 135. 每行名字 /「命令行」 | Page row | EN:58 | 已有 |
| 136. 每行「上次：刚刚」 | Page row `.relative` | EN:59 | 已有 |
| 137. 每行位置：在「上次」下面；mac 只列没团队签名的、~ 缩写、中间截断 | Page row `isUnsigned` | EN:61 都按路径认所以都列；顺序原来是位置在前，本次改成「上次」在前 | 换成 Windows 的做法；顺序**本次补上** |
| 138. 每行的开关 = 允不允许，读屏名是来源名 | Page row Toggle | EN:70-75 | 已有 |
| 139. 移除 | mac 右键菜单 | EN:62-68 按钮，读屏名「移除「X」」 | 换成 Windows 的做法 |
| 140. 页脚（有来源时才有） | mac「关掉的不再显示；右键移除，下次发来时再问。」 | EN:99-102「关掉的不再显示；移除的下次发来时再问。」 | 换成 Windows 的做法 |
| 141. 「怎么发」小节，搜索落在这里 | Page header `.settingsAnchor(.generalExternalFormat)` | EN:104 | 已有 |
| 142. 例子 | a1f0d600 `open -g "…notify?title=Build%20done&level=success&sound=1"` | EN:31-32 `start "" "…同一个网址"` | 换成 Windows 的做法（§2.7） |
| 143. 例子等宽、能选中 | Page | EN:114-121 | 已有 |
| 144. 「拷贝」写剪贴板并记进剪贴板历史 | `Paster.write(record: true)` | EN:105-113 | 已有 |
| 145. 字段说明 | mac 有 bundleId | EN:129 去掉 bundleId、加 PowerShell 的写法 | 换成 Windows 的做法 |
| 146. 开关关着时下面几行不变灰 | Page | EN 同 | 已有 |
| **L. 搜索、默认值、同步** | | | |
| 147. 登记三行 externalNotices / externalSound / externalFormat，id 同 mac，不登记设置键 | b2d2301d a1f0d600 SettingsIndex | IDX:274-276 | 已有 |
| 148. 开关行的搜索词 | mac「刘海岛,通知,推送,外部,脚本,AI,钩子,hooks,网址,kittytools」 | IDX:274 少「钩子,hooks」（「外部」被「外部推送」包住、搜得到）；「刘海岛」Windows 不用 | 要你改（§3 第 6 条） |
| 149. 搜索词的英文 | mac 每行一份英文 | 推送 / 通知 / 脚本 / 铃声 / 例子 / 外部推送 / 钩子在表里没有英文，英文界面搜 push、script、hook 落不到 | 要你改（§3 第 6 条） |
| 150. 「怎么发」的搜索词 open → start | mac open | IDX:276 start | 换成 Windows 的做法 |
| 151. 默认值：开关关、名单空、提示音 null（= 玻璃） | Prefs 三个键不注册默认值 | App/Settings.cs:676-682 | 已有 |
| 152. 不导出、不同步 | 不注册默认值 | ArchiveService、SettingsSyncMap 都没列这三个 | 已有 |
| 153. 不归「恢复默认」管 | 不注册默认值 | 三行不登记设置键（ResetKeys 碰不到） | 已有 |
| 154. 提醒清理没人用的声音文件时留着这里选的 | a1f0d600 ReminderCenter | Reminders/ReminderCenter.cs:76 | 已有 |
| **M. 读屏、英文** | | | |
| 155. 来源的图标不念 | `accessibilityHidden` | EN:81-89 图标是 Border 背景图 / 字形，KindTile 同 | 已有 |
| 156. 提示音选单的读屏名「提示音」 | Picker label | EN:149 | 已有 |
| 157. 英文：问的那条、Allow / Don’t Allow、太频繁那两句、From “X”、Block、Open “X”、页面各句 | b2d2301d a1f0d600 xcstrings | L10N:159-187（逐句对过 mac 的 en，一致）；「来自命令行」→ From the command line 要你改表 | 已有；一处**本次补上**（要你改表） |

#### 2. 本次补上的改动

1. **NL:57-64** 主机名只取 `/` 或 `?` 之前那段（同 mac `host()`：`notify/x?title=` 也认）；NotifyLinkTests 加两条（`notify/x?` 认、`notifyx?` 不认）。
2. **PL:109-121、:164-180** 父进程读不了位置时：每 20 ms 看一次它退没退、最多 0.5 s，退出了（只剩没被收走的进程对象也算）按命令行，读出来了照常认（mac 4d5b5bd5 僵尸那一条）。`HasExited`：GetProcessById 抛 ArgumentException = 没了，问不到 = 当没退。
3. **PG:61-66** 带了 `--link` 却拆不出网址（太长、带换行 / NUL、方案不对）也直接退：原来往下走成普通启动，有一个在跑时转过去的是「打开设置」（网页造一条超长网址就能弹设置窗）；`PublicLinks.CommandFlag` 改成 public（PL:52-53）。
4. **PL:435-442** 问着时同一来源又来：问的那条已经出来过、现在不算 HoldsOutside（= 它不在了：被别的提示换走、点了 ×）就再问一次（同 mac）；`_prompt` 多一个 Shown（PL:63-64、:445、:454）。
5. **PL:502-505** 没写 duration 时停多久自己算：NoticeRules.Seconds，说明 = 有没有 body，按钮 = 有没有「打开」类（同 mac，原来每条都按「带按钮」停 6 秒）。
6. **PL:507-512** 出提示改用 `NoticeHost.ShowOutside`（外来的不挡外来的）。**要 Notice.cs 先加上它（§3 第 1 条），不然编不过。**
7. **PL:499** 「来自命令行程序」→「来自命令行」（同 mac；英文表要改，§3 第 5 条）。
8. **SI:103-108** 公开网址转过去时不调 `AllowSetForegroundWindow(ASFW_ANY)`（mac 把前台还回去；提示不激活，用不着）。
9. **EN:61** 来源行的「上次」在前、位置在后（同 mac）；**EN:70-75** 拨来源开关后重建这一页，页头「允许了 N 个」跟上；**EN:77-94** 程序来源前面画它的图标（`LoadAppIconAsync`，取到前是 Glyphs.App 字形），命令行照旧是命令提示符色块。
10. PL 文件头补了这几条（PL:9-10、:20-22）。

#### 3. 要你改的共用文件

**第 1 条（必须，PL:510 已经在调）`Shell/Notice.cs` 加 `ShowOutside`**——外来的提示露着时不算 HoldsOutside（mac `holdsOutside` 里 `content.origin == nil` 才挡）：
- 字段（`private IReadOnlyList<NoticeAction> _actions` 那一行，现在 :274 下面）加：`private bool _outside;`
- `ShowFor`（现在 :745-754）后面加：
  ```csharp
  /// <summary>
  /// 外来的提示（PublicLinks，PLAN-v45 R241）：同 ShowFor，只是露着时不算 HoldsOutside——下一条外来的直接换上（mac Island.holdsOutside
  /// 不算 origin 不空的）；自家的进行中 / 带按钮 / 挂着的照旧挡外来的。ponytail: 悬停时排着的那条出来时不记这个（同 seconds）。
  /// </summary>
  public static void ShowOutside(double seconds, string title, string detail, NoticeTone tone, params NoticeAction[] actions)
  {
      ApplyPosition();
      _current ??= new NoticeHost();
      _current.ShowCore(title, detail, tone, null, actions, seconds, outside: true);
  }
  ```
- `private bool ShowCore(string title, string detail, NoticeTone tone, double? fraction, NoticeAction[] actions, double? seconds = null)`（现在 :775）参数末尾加 `, bool outside = false`；`_actions = actions;`（现在 :795）下面加 `_outside = outside;`
- `HoldsOutside`（现在 :760-761）改成：
  `(host._progress || host._showingPin || host._hovered || (host._actions.Count > 0 && !host._outside));`
  注释里补一句「外来的（ShowOutside）带的按钮不算」。

**第 2 条（建议必须，一行）收着那一行的说明不排成多行**：`_detail.Text = detail;`（现在 :800）→ `_detail.Text = detail.ReplaceLineEndings(" ");`。原因：外来的提示有 body 时 detail 是「body\n来自「X」」（body 自己也可能带换行），收着的 `_detail` 不折行也没 MaxLines，会按 \n 排成两三行，顶出行高（底部 46 / 顶部 36）；RowRoom 量的也是 `_detail.Text`，换完一起对。OcrService.cs:139 自己先把换行换掉，说明这里一直没管。展开的 `_detailFull` 不动（照旧分行）。

**第 3 条（建议）「不再接收」收着时不露、展开时不当主按钮**（mac 是卡片最下面暗的小字）：现在没有 openUrl 时它是唯一的按钮 = 收着时露的那一个（BuildButtons 第 0 个）、展开时是强调色的主按钮，最显眼的是「屏蔽」。做法：
- `internal sealed record NoticeAction(string Title, Action Run, bool Opens = false);`（现在 :67）→ 加 `bool Tucked = false`（收着时不露、不当主按钮）。
- `BuildButtons`（现在 :1060 起）：`var main = _actions.FirstOrDefault(action => !action.Tucked);` 第 0 个放 `main`（没有就放一个空的 `new Border()` 占位，保持「第 0 个是收着时露的」），其余按原顺序放（跳过 main），最后 main 不空才放强调色的那个。
- RowRoom 里收着时量的 `_actions.Take(1)` → 只量 main；底部样式 `var narrow = (!expanded || pinned) && _actions.Count > 0;`（现在 :1011）→ `… && _actions.Any(action => !action.Tucked)`。
- 加了之后 PL:537 的「不再接收」加 `Tucked: true`。

**第 4 条（待你拍）来源那一行会被挤出去 / 能冒充**：展开的详情 MaxLines 4，body 写满 4 行时最后一行「来自「X」」看不见，发送方（已经被允许的）可以在 body 第 4 行自己写「来自「微信」」。两种改法：① Notice.cs 给 ShowOutside 多一个 `origin` 参数，在 `_detailFull` 下面另起一行小字（展开才露、不受 4 行限制）——就是 mac 那一行，也顺带能把第 3 条的「不再接收」放进去；② 不改 Notice.cs，PL:500 把来源放说明第一行（`origin + "\n" + body`）——永远看得见、冒充不了，但收着那一行（配第 2 条）先看到的是来源。§2.4 定的是「最后一行」，我没动。

**第 5 条 `L10nTable.Shell.cs:167`**：`("来自命令行程序", "From a command-line tool"),` → `("来自命令行", "From the command line"),`（同 mac `来自命令行`；PL:499 已经改成 `T("来自命令行")`，不改表 L10nTests 会报缺英文）。PLAN-v45 手测 3231「最后一行「来自命令行程序」」跟着改成「来自命令行」。

**第 6 条（建议）搜索词**：
- `IDX:274` 关键词末尾加 `,钩子,hooks`（mac 有；「外部」已经被「外部推送」包住）。
- 英文（任一 L10nTable，搜索词按词查表）：`("外部推送", "external notices")`、`("推送", "push")`、`("通知", "notification")`、`("脚本", "script")`、`("钩子", "hook")`、`("铃声", "chime")`、`("例子", "example")`。这几个字表里现在都没有，不会和已有的说法打架；不加的话英文界面搜 push / script / hook 落不到这一页（mac 的英文搜索词是 `Notch,notification,notice,push,external,script,AI,hook,hooks,URL,kittytools`、`URL,format,example,notify,url scheme,open`、`sound,chime,alert,external notices`）。

**新界面字中英对照**：只有一条，`来自命令行` → `From the command line`（第 5 条）。EN 里用到的 `移除「{0}」`（Notes 表）、`打开 {0}`（Panels 表）、`提示音`、`拷贝`、`选择文件…`、`关` / `开`（Mac 表）原来就有。

**顺手看到、没改的**：
- EN:44 的 ⓘ 写死 `kittytools://`，Dev 版登记的是 `kittytools-dev://`（只 Dev 版看得到，没动）。
- 例子写进 .bat 文件时 `%20` 要写成 `%%20`（批处理里 `%2` 是第二个参数）；交互的 cmd、`cmd /c`、PowerShell 都没事。要的话页脚补一句。
- PG 里认不出 / 拆不出时不写日志：那个进程里 Log 还没 Initialize（Log.cs:24），写了也是空的。

#### 4. 手测草稿（补上的几处，接在 3241 后面）

3242. 路径：cmd 里 `start "" "kittytools://notify/x?title=Path"` → 照常出「Path」（同 mac，主机名后面的路径不管）。
3243. 连发、父进程马上退出：cmd 里 `for /l %i in (1,1,5) do cmd /c start "" "kittytools://notify?title=n%i"` → 5 条都出（都认成命令行，日志 5 个 `links.show cli`），不是一半没反应；PowerShell 里 `1..5 | % { Start-Process cmd -ArgumentList '/c','start','""',"kittytools://notify?title=p$_" -WindowStyle Hidden }` 同样 5 条。
3244. 拆不出的网址：PowerShell 里 `& "<安装目录>\KittyTools.exe" --link ("kittytools://notify?title=" + "a" * 9000)` → 在跑的 Kitty Tools 什么都不出、设置窗不弹；托盘退出后再跑一次 → Kitty Tools 也不起来。
3245. 重问：设置里移除「命令行」→ 发一条，问的那条出来后停上去点 × → 30 秒内再发 → 又问一次；问的那条还露着时再发一条不同的 → 不出第二个问题，点「允许」后出的是后发的那条。
3246. 停多久（「提示停多久」标准）：`title=Short` → 约 1.4 秒收；加 `&body=x` → 约 2 秒；加 `&openUrl=https%3A%2F%2Fgithub.com` → 约 6 秒；`&level=error` → 6 秒；`&duration=12` → 12 秒（原来前三种都是 6 秒）。
3247. 外来的不挡外来的：3 秒内连发 3 条不同标题 → 每条一来就换上，不是一条等上一条收了才出。剪贴板里删一条、露着「撤销」时发一条 → 照旧等「撤销」那条收起才出（3239 后一半）。
3248. 不抢前台：记事本在前台，PowerShell 里 `Start-Sleep 3; Start-Process "kittytools://notify?title=fg"` 后马上点回记事本 → 提示出来时记事本仍有焦点、能接着打字。
3249. 设置页：有一个程序来源时那行前面是它的图标（取到前是一个通用程序字形），下面先「上次：…」再 exe 路径；拨它的开关 → 页头和通用页那一行的「允许了 N 个」马上变。
3250. 文案：外来的提示（命令行发的）展开后最后一行「来自命令行」；英文界面「From the command line」。

### 7.3 保持唤醒、平滑滚动 #89、更新摘要、App 快捷键面板、第七轮体检第 4 批（mac 6e454d02 594bb9fc 75fdf28e 52c83d2e 5e563b04）

mac 以本地 `refs/heads/macos` 为准，每个提交 `git show <hash> -- macos/ .claude/` 从头读到尾（含 HANDTEST、xcstrings）。Windows 读的是
worktree `kitty-win-v38-misc/windows/`（分支 `claude/win-v38-misc`，含工作区里别人没提交的改动）。路径：mac 省略 `macos/KittyTools/`，Windows 省略 `windows/`。
行号按我改完后的文件；别人正在改的文件（`Shell/Notice*`、`Reminders/`、`AppShortcuts/`、L10n 表…）行号是写报告这一刻的，会漂。

状态：**已有** = Windows 已经是这样；**本次补上** = 这次在我能改的文件里改了；**要你改** = 在共用 / 别人在改的文件里，改法见 §3；
**不跟** = 定过不做（写了原因）；**不适用** = Windows 没有这个东西。

#### 1. 核对表

##### 1.1 `6e454d02` 保持唤醒「这些 App 开着时」（N7，逐项）

| 细节 | mac（提交 / 文件） | Windows（文件:行，或「不跟：原因」） | 状态 |
|---|---|---|---|
| 设置 › 保持唤醒：「定时」下面、页底「关于这个插件 / 移除」上面一组「这些 App 开着时」 | `Settings/KeepAwakeTab.swift` appsSection | `Settings/SettingsWindow.KeepAwake.cs:158-168`（在定时的页脚之后、`AddPluginRemove` 之前） | 已有 |
| 组标题 ⓘ：「列表里的任何一个开着就保持唤醒，都退出了电脑照常睡；屏幕熄不熄照上面的「屏幕也不熄」。名单跟着这台 Mac，不同步。」/ “Keep Awake stays on while any app in the list is open…” | KeepAwakeTab InfoHeader | `SettingsWindow.KeepAwake.cs:159-160`（Mac → 这台电脑）；**英文表里没有**（`SourceStringsHaveEnglish` 会挂） | 要你改（§3 A） |
| 组标题英文「While These Apps Are Open」 | xcstrings | 同上，英文表里没有（`SettingsRowTitlesHaveEnglish` 也查它） | 要你改（§3 A） |
| 空着时一行灰字「还没有添加 App」/「No apps added」 | KeepAwakeTab | `SettingsWindow.KeepAwake.cs:168` → `SettingsWindow.cs:2528-2531` 灰字；英文表里没有 | 要你改（§3 A） |
| 一行一个：图标 + 名字 | `AppListRow` | `SettingsWindow.cs:2533-2562`：图标 + 文件说明 + 灰色 exe 名 + 「移除」（同平滑滚动停用名单，PLAN-v45 §2 第 8 条） | 已有 |
| 加：「＋」›「正在运行的 App ▸」/「选择 App…」（面板说明「选择的 App 开着时保持唤醒」，按钮「添加」） | KeepAwakeTab | `SettingsWindow.cs:2585-2614`：「选择应用…」›「正在运行的程序」（有窗口的、最多 40 个）/「浏览 exe…」（系统打开文件框，没有说明） | 已有（换成 Windows 名单的样子，§2 第 8 条） |
| 「正在运行的 App」里已在名单里的置灰 | KeepAwakeTab `.disabled(apps.contains…)` | 不置灰，点了不重复加（`SettingsWindow.cs:2572-2583`） | 要你改（§3 H，可选） |
| 删：选中一行按「−」或 ⌫ | KeepAwakeTab `ListEditBar` / `onDeleteCommand` | 每行一个「移除」（`SettingsWindow.cs:2552-2558`） | 已有（Windows 样子） |
| 本 App 自己不进名单（「选择 App…」选 Kitty Tools → 不加进去，HANDTEST 91） | KeepAwakeTab `addApp` | **原来「浏览 exe…」能把 KittyTools.exe 加进去**（判断时 `KeepAwakePlan.Trigger` 的 own 不算它，但列表里挂着一行）。现在 `SettingsWindow.KeepAwake.cs:161-166`：加完重建这一页时拿掉、存一次；「正在运行的程序」本来就不列自己（`SettingsWindow.cs:2625`） | 本次补上 |
| 名单里任何一个开着就保持唤醒，都退出了照常；和手动、定时任一要开就开 | `KeepAwake/KeepAwake.swift` isActive / evaluate | `KeepAwake/KeepAwakeHost.cs:58` IsActive、`:194-279` Evaluate | 已有 |
| 按名单顺序取第一个；同一个程序开几份取第一份；不分大小写；本 App 自己不算 | `KeepAwakePlan.trigger` | `KittyTools.Core/KeepAwakePlan.cs:379-402` Trigger（exe 名），`KeepAwakeHost.cs:285-309` 传 own = 本 exe 名；单测 `KeepAwakeTests.AppTrigger`（期望值照 mac appTrigger） | 已有 |
| 显示的名字 | `localizedName` | 文件说明（`ClipboardFormats.DisplayName`），同一个程序一直开着不重取（`KeepAwakeHost.cs:301-308`） | 已有 |
| 怎么盯：KVO 盯正在运行的 App、不轮询 | KeepAwake.observe | 退出当场知道：命中的那个进程 `Process.Exited`（底层 RegisterWaitForSingleObject，回 UI 线程重算，`KeepAwakeHost.cs:327-373`）；新开的程序名单不空时每 5 秒拍一次 Toolhelp 快照、空着不拍；命中的按 `ProcessIdToSessionId` 只认本会话（复查 A19，`:298-325`） | 退出那一半、别的用户那条**复查补上**；新开的不跟（Windows 没有不要管理员的进程启动通知） |
| 菜单栏 App（没有程序坞图标的）也认（HANDTEST 97） | 评审 4 | 快照认所有进程（托盘程序、后台进程都在）；托盘程序没有窗口、不在「正在运行的程序」里，从「浏览 exe…」加 | 已有 |
| 每 5 秒那一下什么都没变时不重画（mac「变了才写」：`if enteredOrLeft {…}`、`if app != byApp {…}`） | KeepAwake.evaluate | **原来每 5 秒 `Changed` 一次**：开着的设置页「开始」下拉每 5 秒重建（打开的菜单被关掉）、开着的主界面每 5 秒 `Rebuild + Resize + RefocusSelection`（`Shell/HomePanel.cs:795-805`）。现在 `KeepAwakeHost.cs:194/201/246/275`：计时器那一下 `quiet`，状态（手动那段、在不在时段、哪个程序）没变就不发 | 本次补上 |
| 「现在」那一行（状态那句）：手动 > 定时 > 「「X」开着」 | KeepAwake.status | `KeepAwakeHost.cs:70-84` | 已有 |
| 「「X」开着」英文「“X” is open」 | xcstrings `「%@」开着` | **原来 `T("「{0}」开着")` 会查到提醒页同一个中文的英文「“X” on」**（`L10nTable.Settings.cs:657`，`SettingsWindow.Reminders.cs:169` 用的）。现在换成显式 id `L10n.Id("keepAwake.appOpen", …)`（`KeepAwakeHost.cs:86-89`），英文条目要加 | 本次补上 + 要你改（§3 A） |
| 设置页「现在」：保持唤醒中 +「「X」开着」 | KeepAwakeTab | `SettingsWindow.KeepAwake.cs:180-184`「正在保持唤醒 · 「X」开着」 | 已有 |
| 打开名单里的程序：「保持唤醒 · 「X」开着」/「退出它之后电脑照常睡」（Keep Awake · “X” is open / Your Mac sleeps as usual after it quits） | KeepAwake.evaluate | `KeepAwakeHost.cs:232-237`（底部提示，mac 在刘海岛）；「退出它之后电脑照常睡」英文表里没有 | 已有 + 要你改（§3 A） |
| 退出它：「「X」退出了，不再保持唤醒」/「电脑会照常睡」（“X” quit; Keep Awake is off） | 同上 | 同上；第一句英文表里没有 | 已有 + 要你改（§3 A） |
| 手动开着、在时段里时开 / 关那个程序不说话 | 同上 `sessionEnd == nil, !inside` | `KeepAwakeHost.cs:232` | 已有 |
| 改名单引起的开始 / 结束不说（在设置页加一个正开着的 → 马上醒、不说） | `lastApps` | `KeepAwakeHost.cs:209-212` appsEdited；名单一改 `ShellRuntime.cs:1886-1892` 当场 Evaluate | 已有 |
| 有程序开着时进出定时时段不说 | `app == nil` | `KeepAwakeHost.cs:228` | 已有 |
| 手动那段停了：「已停止保持唤醒」+「「X」开着，接着保持唤醒」 | afterSession | `KeepAwakeHost.cs:92-95`、`:160-171` End；英文表里没有 | 已有 + 要你改（§3 A） |
| 手动那段到点：「保持唤醒到点了」+ 同上 | evaluate expired | `KeepAwakeHost.cs:224-227` | 已有 |
| 托盘（菜单栏）那一项名字：「保持唤醒 · 「X」开着」 | `AppDelegate+StatusMenu.swift` | `Shell/TrayMenu.cs:475`「保持唤醒（「X」开着）」（IsActive 已含程序） | 已有 |
| 托盘子菜单一行灰字「「X」开着」（app 符号，定时的是时钟） | StatusMenu `inSchedule \|\| byApp != nil` | `TrayMenu.cs:467-471` 只有定时那一行 | 要你改（§3 C） |
| 主界面那一格、启动器「awake」只看手动那段 | `AppDelegate+Entry.swift:250`、`AppDelegate.swift:769` | `Shell/HomeTiles.cs:68`、`Launcher/LauncherModel.cs:447` 看 HasSession；`LauncherActions.cs:197-199` 副标题按 IsActive 多写「保持唤醒中 · 「X」开着」 | 已有 |
| 不上刘海的耳朵（同定时） | KeepAwake 文件头 | Windows 保持唤醒没有顶部胶囊活动 | 不适用 |
| 「屏幕也不熄」关掉 → 只防系统睡 | apply | `KeepAwakeHost.cs:320-345` Apply | 已有 |
| 插件移除 → 开 / 关那个程序都没反应 | stop | `KeepAwakeHost.cs:115-140`（停计时器、ByApp 清掉） | 已有 |
| 偏好：默认空；跟导出；不同步（localKeys） | `Prefs.keepAwakeApps`、`SettingsSync.localKeys` | `App/Settings.cs:563-566`；`Storage/ArchiveService.cs:617-624` 导出成 `keepAwakeWinApps`、`:947-956` 导入按不可信收拾（.exe、一段文件名、≤260、去重、≤100 个）；同步表里没有 | 已有 |
| 设置搜索：「这些 App 开着时」，词 App,应用,自动,开着（英 app,application,automatic,open,running）；不登记键（恢复默认不清名单） | `SettingsIndex.swift` keepAwakeApps | `KittyTools.Core/SettingsIndex.cs:436-437`（App,应用,程序,自动,开着）；英文搜 open / running / application 搜不到（开着 → On、自动 → Auto） | 要你改（§3 E，可选） |
| 插件介绍第二条「…也能在指定的 App 开着时自动开」 | `Shell/Plugin.swift` pluginPoints | Windows 插件卡片只有一句话（`Shell/Feature.cs:138` Blurb），没有「能做什么」那几条；mac 的一句话没改 | 不适用 |
| 插件「后台」那句「设了 App 时另看正在运行的 App」 | Plugin.swift pluginBackground | `Shell/Feature.cs:87` 还是「开着时让系统别睡；没开时什么都不跑」 | 要你改（§3 B） |
| `powercfg /requests` 看得到（mac `pmset -g assertions`） | HANDTEST 91 | 原因串「Kitty Tools：保持唤醒」（`KeepAwakeHost.cs:349`，电源请求 `:320-373`） | 已有 |

##### 1.2 `6e454d02` 日程开始时、开会降级（日程那组不跟；开会那几行复查时照 mac 做了）

| 细节 | mac（提交 / 文件） | Windows | 状态 |
|---|---|---|---|
| 设置 › 刘海岛 › 日程与月历「日程开始时：照常 / 边框 / 全屏」（默认照常；下一个日程关着时灰；副标题「边框、全屏上能直接加入会议；开着专注模式、开会、录屏时照常」；搜索词 日程,会议,边框,全屏,加入会议；跟导出和同步） | `Settings/IslandPages.swift`、`Prefs.islandEventAlert` | 不跟：Windows 没有「下一个日程」（日历接口要包标识，PLAN-v45 §1 第 3 条） | 不跟 |
| 全屏卡：每块屏一张深色卡「已开始：…」、「14:30–15:00 · 会议室 A」、现在几点，「加入会议」「知道了」，没有「稍后」、没有自己收起的倒数，1 秒内按钮不出、↩ / Esc 收 | `Reminders/ReminderScreen.swift`、`Shell/NextEvent.swift` | 同上 | 不跟 |
| 边框：四边呼吸的光 + 刘海上的卡（「知道了」白底在最右）、× / 双指上滑一起收、跟指针换屏、接拔显示器重摆 | `ReminderGlow.swift`、`Island.swift` pin owner | 同上 | 不跟 |
| 5 分钟自己收（短日程结束就收）；只认会议主机的链接；已拒绝的不出；同一日程只出一次、每天重复的第二天照出 | NextEvent | 同上 | 不跟 |
| 专注模式、开会、录屏录音、状态屏、锁屏时降成照常；和提醒同一刻时提醒优先、挂着的卡各收各的；同一刻几个「A 等 2 个」 | NextEvent、Island | 同上 | 不跟 |
| 设置 › 提醒「开会、通话时也算专注模式」（默认开，副标题「别的 App 正在用麦克风时，到点的提醒照上面这一档出」，搜索词 开会,通话,会议,麦克风,勿扰，跟导出和同步） | `RemindersTab.swift`、`Prefs.remindersDuringCalls` | 设置 › 提醒「开会、通话时」一节，一个选单「开会、通话时，到点的提醒：只挂在顶部胶囊上 / 先不提醒，开完再响 / 照常提醒」（`SettingsWindow.Reminders.cs:126-155`；mac 两行合成一个：Windows 没有专注模式可「也算」，选「照常」只关 remindersDuringCalls、不动 remindersDuringFocus）；详情页「开会、通话时也照常提醒」（DuringFocus）；搜索 `reminders.calls`（词同 mac + meeting,call,microphone）；导出、同步（Shared +2） | **复查补上**（合成一个选单） |
| 开会时那一节第一行「现在：正在开会，到点的提醒只挂在刘海上 / 不出声 / 等开完再响」；挂断后连着 25 秒才算开完；本 App 自己录音、嘿 Siri、耳麦只放歌不算开会 | `ReminderFocus.swift`、`OutputVolume.swift` | 副标题「现在：正在开会，到点的提醒只挂在顶部胶囊上 / 不出声 / 等开完再响」或「现在照常提醒」（`ReminderCenter.CallStatus`，页面开着时每 5 秒现读）；认开会读系统麦克风隐私记录（ConsentStore，`Reminders/MicrophoneUse.cs`，本 exe 不算、桌面程序还要在运行），停下 25 秒内照算（Core `ReminderCalls.InCall`）；档位、压着 / 放出来 / 间隔歇着 / 撤销挂回照 mac（`ReminderCenter.Calls.cs`、`ReminderCenter.cs:478-565`） | **复查补上**（认法换成 ConsentStore） |
| 整点报时、日程提示音开会时不响（副标题加「开会」） | `Shell/Chime.swift`、IslandPages | Windows 没有这两声 | 不适用 |
| 提醒、刘海岛插件「后台」那句加「看别的 App 有没有在用麦克风（不听声音）」 | Plugin.swift | Windows 的提醒是功能、不是插件，没有插件卡片上「后台」那一句 | 不适用 |

##### 1.3 `594bb9fc` 停用平滑的程序里照样反向（issue #89）

| 细节 | mac（提交 / 文件） | Windows（文件:行） | 状态 |
|---|---|---|---|
| 停用 = 不平滑、照开关反向（名单、自带的远程桌面 / 虚拟机、游戏），和按着 ⌥ 走同一行 | `SmoothScroll/ScrollSmoothing.swift` decide | `KittyTools.Core/ScrollSmoothing.cs:89-103`（`excluded` 并进 Alt / Ctrl 那一行） | 已有 |
| 没开反向时停用的程序里照系统原样（HANDTEST 4） | 同上 | 同上 | 已有 |
| 停用的一格反过来时正在滑的那一段停下 | `halts` | `ScrollSmoothing.cs:110-111`（Flip 也停） | 已有 |
| ⇧ 拨的跟着上下反向 | decide | Windows Shift 仍是竖着的滚轮、跟着上下反向（`ScrollSmoothing.cs` 文件头） | 已有 |
| 远程桌面在前台、指针在它后面别的窗口上拨也反（HANDTEST 3） | 停用按前台认、反向不再看停用 | 同上（反向不看停用了） | 已有 |
| 屏幕边上的滚轮在停用的程序里照旧不调档 | ScrollTap | `ScrollSmoothing.cs:164-167` EdgeStep(excluded) | 已有 |
| 截图框选换层按物理方向、不跟着反（HANDTEST 5） | 字段 137 | `SmoothScroll/ScrollHook.cs:248-265`：截图框选、长截图在跑时整个放过（`ours`） | 已有 |
| Kitty 自己的启动台翻页跟着反 | SmoothScroll.swift | Windows 没有启动台 | 不适用 |
| 妙控鼠标同样照反 | decide | Windows 认不出设备：精确式触控板、高分辨率滚轮原样放过、不反（`ScrollSmoothing.cs` 文件头的 ponytail） | 不适用 |
| 设置「方向」ⓘ「…下面停用的程序里照样反向。」中英 | `Settings/SmoothScrollTab.swift` | `Settings/SettingsWindow.SmoothScroll.cs:87`；英文 `L10nTable.Notes.cs`（「It still applies in the apps listed below.」） | 已有 |
| 「在这些程序里停用」ⓘ「…在前台时不平滑，上面的反向照旧。常见的…自动不平滑…」中英（Windows 多一句管理员程序照系统原样、也不反向） | SmoothScrollTab | `SettingsWindow.SmoothScroll.cs:133-135`；英文 `L10nTable.Notes.cs` | 已有 |
| 选 App 面板的说明「选择的 App 在前台时不平滑，反向照旧」 | SmoothScrollTab chooseApps | 「浏览 exe…」是系统打开文件框，没有说明 | 不适用 |
| 插件介绍第三条「…自动不平滑（反向照旧）…」 | Plugin.swift pluginPoints | Windows 插件卡片一句话「…鼠标单独反向，按程序停用」（`Feature.cs:140`），没有「能做什么」几条 | 不适用 |
| 单测：新 excludedAppsStillReverse，改三处原来锁「停用不反」的 | `SmoothScrollTests.swift` | 4fa22c8e 只改了 `OnlyNotchedWheelsAreSmoothed`（`KittyTools.Tests/SmoothScrollTests.cs:33-36`）；**`ModifiersAndReverse` 末尾还锁着「停用的程序里也不反」= Pass，代码改了之后它会挂**。现在 `:70-71` 改成 Flip(120)，加 `ExcludedAppsStillReverse`（`:73-98`，期望值照 mac） | 本次补上 |

##### 1.4 `75fdf28e` 更新前看摘要（N4；截图历史搜字那一半不看）

| 细节 | mac（提交 / 文件） | Windows（文件:行） | 状态 |
|---|---|---|---|
| 清单加 changelog 这一版的 summary / summaryEn 两个新键（只加新键，旧版本照读） | `build-dmg.sh` | `build-release.ps1:212-214` | 已有 |
| changelog 缺英文摘要时打包中止 | build-dmg.sh（多语言第 9 批起） | `build-release.ps1:51-54` | 已有 |
| 解析：没有、类型不对、空的都只是没有摘要，那一版照认 | `App/Updater.swift` release(fromManifest:) | `KittyTools.Core/UpdateManifest.cs:125`、`:136-137`；单测 `UpdateManifestTests.ManifestCarriesSummary` | 已有 |
| 英文界面只用 summaryEn，没有就不显示（不退回中文） | 同上 | `App/UpdateService.cs:235-236`（english: L10n.IsEnglish） | 已有 |
| 发布列表（API）那条路没有摘要 | 同上 | `KittyTools.Core/UpdateReleases.cs` UpdateFound.From | 已有 |
| 按不可信输入收拾：控制字符 / 行段分隔换空格、看不见的格式字符去掉（零宽连接符留）、组合附加符号最多 3 个、空白并一个、只要第一句（「15.0」不算句末）、最多 160 字补「…」、只看前 4096 字 | Updater.notes | `KittyTools.Core/UpdateNotes.cs:23-84`；单测 NotesAreSanitized | 已有 |
| 「有新版本」提示：摘要截到约两行（100 个半角字宽，中文算两个）、后面接原来那句；有句号接成两句（中文直接接、英文隔空格），截短了的用分号 | Updater.availableDetail / brief | `UpdateNotes.cs:87-124`；`UpdateService.cs:299-304`（后半句是「Kitty Tools x 已发布」：Windows 提示上带「更新」按钮，不写「怎么更新」）；单测 DetailLeadsWithNotes | 已有 |
| 跳过了的版本不加摘要 | availableDetail | 跳过的版本本来就不定时提示（`UpdateService.cs:293-295`） | 已有 |
| 换不了原地（E10）的只说原因、不加摘要 | availableDetail obstacle | Windows 提示时不知道换不了（`AutoUpdater` 点了「更新」才发现、打开发布页说原因） | 不适用 |
| 自己点「检查更新」、这一版已经提示过：同样先写摘要（mac 菜单里检查更新走同一个 availableDetail） | Updater toMenu | `UpdateService.cs:347-366` 定时和自己点走同一段：带「更新」（没跳过的另带「跳过这个版本」），后半句「Kitty Tools x 已发布」；跳过了的说「已跳过这个版本，到 设置 › 关于 里能取消跳过」（复查 A18；关于页补了「取消跳过」，`UpdateService.Unskip`、`SettingsWindow.cs:4797-4806`） | 本次补上；三处差别**复查补上** |
| 悬停展开两句都看得全 | 岛展开 | 提示展开后详情最多 4 行（`Shell/Notice.cs` _detailFull） | 已有 |
| 关于页「有新版本 x」下面一行灰字（最多两行） | `Settings/AboutTab.swift` | `Settings/SettingsWindow.cs:4794-4809` | 已有 |
| 关于页那一句悬停看全句（`.help(notes)`） | AboutTab | 没有悬停提示 | 要你改（§3 D） |
| 关于页：跳过了的版本不写摘要（`release.version != updater.skipped`） | AboutTab | Windows「有新版本 x（已跳过）」下面照样写 | 要你改（§3 D） |
| 菜单栏「更新到 x…」下面一行小字（40 个半角宽）+ 悬停全句 | `AppDelegate+StatusMenu.swift` | `TrayMenu.cs:200-203`、`:331-339`：「更新到 x」下面一行 MF_GRAYED 的灰字，摘要截到 40 个半角宽（`UpdateNotes.Brief`）；小一号字、悬停全句做不到（Win32 菜单只有自绘才行，会丢系统的深色、读屏、键盘），全句在 设置 › 关于 | **复查补上**（同字号、没悬停记长期例外） |
| 启动器、主界面底栏 | mac 也没加 | — | 不适用 |
| GitCode 那份清单原样带两个键 | `publish-gitcode.sh` | 由 mac 的 publish-gitcode.sh 换地址再签名（`UpdateManifest.cs` 文件头） | 已有 |

##### 1.5 `52c83d2e` App 快捷键面板不再卡在半透明

| 细节 | mac（提交 / 文件） | Windows（文件:行） | 状态 |
|---|---|---|---|
| 各栏不再依次浮现，整块一起出来 | `AppShortcuts/AppShortcutsView.swift` ColumnView | `AppShortcuts/AppShortcutsWindow.cs:256-259`（工作区里别人刚改的：`Motion.Entrance(_root)`） | 已有 |
| 整块淡入 + 内容下落 6、顶上那一行也跟着 | OverlayPanel 入场 | 同上（Entrance = 淡入 + 下落 6；77d0b208 原来只淡入各栏那一块，别人已改成整个 _root） | 已有 |
| 搜索、展开时的重排不动画 | AppShortcutsModel.relayout | `AppShortcutsWindow.cs` Relayout → `Render()` 不带入场 | 已有 |
| 减弱动态效果 → 直接出现（不淡入、不下落） | HANDTEST「App 快捷键弹出卡住」6 | `Shell/Motion.cs` `Entrance`：减弱动态效果时 snap / glide 直接出现，pop / settle / island 只留 0.2 s 淡入（29 处调用核过）；App 快捷键面板走 snap，直接出现 | **复查补上** |
| 到点前 0.3 秒在屏外排好、到点只显示（大菜单排版不挤着淡入） | AppShortcuts.prepare / prewarm | `AppShortcutsHost.cs:225-268` 读回来后在没露面的窗口里排好（`AppShortcutsWindow.Prepare`，`:220-344`），到点只 `Present`；看外面点击的钩子等头一帧画出去才挂（复查 B2，`:337-382`；排版那一下摘掉按住期间的钩子，ponytail：那几十到几百毫秒里的点击看不到） | **复查补上**（窗口藏着排，效果同屏外） |
| 排好了没弹（到点前松开）→ 两秒后放掉、排一轮空闲回收 | TransientPanel.releaseSoon | `AppShortcutsHost.Cancel` → `AppShortcutsWindow.Discard`：放掉、排空闲回收 | **复查补上** |
| 被作废的那次按住醒来后不再作废新的一次（mac 原来醒来调 cancelPending，把新的一次也取消了） | AppShortcuts.began | **Windows 有同样的毛病**：`AppShortcutsHost.cs:207-232` 三处 `Cancel()` 不看 `_pending` 还是不是自己；读菜单被取消时 `MenuReader.ReadAsync` 给 null（不抛），旧的那次走到 `:228` 就 `Cancel()` 掉刚开始的新一次——松开后马上又按住时这一下不弹 | 要你改（§3 F） |
| 弹出前先挂上看按键、点按的监听 | AppShortcuts.show | 键盘 Raw Input 一直听；点外面的钩子 `:235` 摘掉、到 `:319` ShowPanel 之后才重挂，中间同步建面板时点外面会漏掉（松开修饰键照样收） | 要你改（§3 G，可选） |
| 松开那个键马上收；按别的键（⌘Tab / Alt+Tab）、点外面收，不留在屏上（HANDTEST 1–3） | AppShortcuts | `AppShortcutsHost.cs:119-175`（OnRawKey、ModifiersChanged）、`:319` MouseWatch | 已有 |
| 按住不到时长松开、按了别的键不弹；过一会儿再按住照常弹（HANDTEST 4） | AppShortcuts | Holding / Interrupt（`AppShortcutsHost.cs:253-272`、`:147`）；「马上又按住」那种见上面第 7 行 | 已有 |
| 点搜索框留住、Esc 收；快捷键直接弹出拿键盘（HANDTEST 5） | AppShortcuts | `AppShortcutsWindow.cs:287` Stay、`AppShortcutsHost.cs:353-385` Toggle | 已有 |
| 读屏「App 名，N 个快捷键」 | Island.announce | `AppShortcutsWindow.cs:280` | 已有 |
| 规矩：以后别给这块面板加逐栏 / 逐行入场动画 | `mac-whisker/app-shortcuts.md` | `AppShortcutsWindow.cs` 文件头 :10-12 | 已有 |

##### 1.6 `5e563b04` 第七轮体检第 4 批（24 处，在 `block7-5e563b04.md` 基础上核到代码行）

| 细节 | mac（提交 / 文件） | Windows（文件:行，或原因） | 状态 |
|---|---|---|---|
| E9 打字时手掌搭在触控板上不开边缘滑动和角落、鼠标键按着不认滑动（HANDTEST 34–36、58） | `TrackpadGestures/FingerGesture.swift`、`TrackpadGestures.swift` | Windows 没有触控板手势插件 | 不适用 |
| E9 评审：自家发的键（粘贴、片段 ⌫、划词 ⌘C…）不算「在打字」（OwnKeys） | `Shell/Paster.swift` 等 | 只给上一条用 | 不适用 |
| E13 评审：热键几方叠着停时最后一方结束才恢复（HANDTEST 59 后半） | `Shell/HotKeyCenter.swift` HotKeyHolds | 只有截图 UnregisterAll、录快捷键走 `_held`（`Shell/HotKeys.cs:68-81`），状态屏不停热键（InputBlock 吞键），没有两方叠着停 | 不适用 |
| E13 框选中同步 / 导入落下的快捷键、功能开关、命令键不当场注册回来，退出框选后按新设置注册（HANDTEST 37） | HotKeyCenter.reloadUnlessSuspended / resume | `Shell/HotKeys.cs:85-93`：框选中（含长截图）`RegisterAll` 只注销不注册；`Screenshot/ScreenshotSession.cs:1181-1198` Finish 先清 `_current` 再注册；开框选失败的两条退路（`:140`、`:146`）那时 `_current` 还没设、照常注册 | 已有（b40d35ad） |
| E13 评审：延时截图数完时状态屏开着不开框选；退出状态屏后快捷键照常（HANDTEST 59 前半） | `AppDelegate+Screenshot.swift:63` | `Screenshot/DelayedShot.cs:84-90`（「现在截」也走这里），日志 `screenshot.delayed-skipped` | 已有（b40d35ad） |
| E15 提醒判断人不在也看会话切走，切回来同解锁（HANDTEST 38） | `Reminders/ReminderCenter.swift` isAbsent | 切换用户先锁会话：`Shell/ShellRuntime.cs:1668-1669`、`:1684-1685` WTS 锁 / 解锁 → `Reminders/ReminderCenter.cs:195-205`；`:380`、`:578`、`:615` 都看 `_locked` | 已有 |
| E16「输密码时加按 ⌃」终端开着安全输入时不加、按 App 停用的组合不占回（HANDTEST 39–40） | HotKeyCenter、HotkeysTab | Windows 没有安全输入挡全局热键这回事 | 不适用 |
| U1 设置 › 片段「去授权」走 Permissions.grant（HANDTEST 41） | `Settings/SnippetExpandSection.swift` | 片段展开用 Raw Input，不要授权 | 不适用 |
| U2 主界面「恢复默认」只管顺序和隐藏，不拿掉放进去的启动器命令（HANDTEST 42） | `Settings/SettingsIndex.swift` generalHomeTiles | `KittyTools.Core/SettingsIndex.cs:296-297` 去掉 HomeCommands；`KittyTools.Tests/PlanV29HomeTests.cs:268-269` 期望四个键 | 已有（b40d35ad） |
| U3 日程开始后再挂 5 分钟「已开始：…」、提前量 1 / 5 / 10 / 15（英文「Show before start」，导入夹到最近一档）、每天重复的按「编号@开始时刻」记响声（HANDTEST 43–45、60–61） | `Shell/NextEvent.swift`、IslandPages、Prefs、SettingsArchive | Windows 没有日程 | 不适用 |
| U4 整点报时、日程提示音锁屏 / 会话切走时不响，睡眠那声照响（HANDTEST 46） | `Shell/Chime.swift` | Windows 没有这几声 | 不适用 |
| U5「上次意外退出了」等手上带按钮的提示走了再出（每秒看一次、最多 30 秒）（HANDTEST 47） | `AppDelegate+Startup.swift`、`Island.showsActions` | `App/CrashLog.cs:86-101`：`NoticeHost.HoldsOutside`（`Shell/Notice.cs:759-760`）时 1 秒后再看、最多 30 次。Windows 多等几种：进行中的、挂着的提醒、鼠标停在上面的（mac 只看带按钮的） | 已有（b40d35ad） |
| U5 更新走 GitCode 的按钮换成「拷贝崩溃信息」（Copy Crash Info）：剪贴板里标题 + 正文（帧不砍），访达里选中报告，岛上「已拷贝崩溃信息 · 完整的崩溃报告在访达里选中了」（HANDTEST 48） | Startup、`AboutTab.crashText` | 上次先回来的更新站存在数据目录的 `update-site`（不进设置、不导出不同步，同 mac 不注册默认值；`UpdateService.cs:87-137`）；走 GitCode 时 `CrashLog.cs:111-142` 按钮是「拷贝崩溃信息」：资源管理器里选中那份记录、标题 + 正文（帧不砍，Core `FeedbackLink.CrashText`）写进剪贴板并记进历史，底部「已拷贝崩溃信息 · 完整的崩溃记录在资源管理器里选中了」；等 `NoticeHost.HoldsAny`（外来的带按钮的也等，复查 A10，`:95`） | **复查补上** |
| U10 只开片段时齿轮写「片段设置（⌘,）」（HANDTEST 49） | `Clipboard/ClipboardPanelView.swift` | `Clipboard/ClipboardPanel.xaml.cs:607`：读屏名分「打开剪贴板设置 / 打开片段设置」，悬停是中性的「设置」 | 已有 |
| U10 启动台「隐藏的 App」只数还装着的（HANDTEST 50） | `Settings/LaunchpadTab.swift` | Windows 没有启动台 | 不适用 |
| U10 截图历史搜索框「搜来源、种类、文件名」（HANDTEST 51） | `Screenshot/ShotHistoryView.swift` | `Screenshot/ShotHistoryWindow.cs:100` 占位「搜索」、`:104` 读屏「搜索截图历史」，文件名本来就搜（不误导；「图里的字」归别的块） | 已有 |
| U10「自动下载动画表情」登记进设置搜索，落到 设置 › 状态屏「动画」那一行（HANDTEST 52） | SettingsIndex statusEmojiDownloads、StatusScreenTab | `KittyTools.Core/SettingsIndex.cs:430-431`；`Settings/SettingsWindow.Details.cs:179-182` 返回卡片；`SettingsWindow.StatusScreen.cs:109` 挂锚、`SettingsWindow.Reminders.cs:110` 不挂 | 已有（b40d35ad） |
| U10 同上，英文搜索词 Emoji,Download,Network,Animation,Thumbnail | xcstrings search.statusScreen.emojiDownloads | 中文词逐个查表：下载 → Downloads、动画 → Animations、标题里有 emoji；**联网、缩略图表里没有 → 英文搜 network / thumbnail 搜不到** | 要你改（§3 E） |
| U10 访达右键压 DMG / 单个 .app 勾「压完移走原件」时误报（HANDTEST 53） | `FinderMenu/Archives.swift` | 没有 DMG、没有不走跳过名单的整包打法（`ExplorerMenu/ExplorerArchives.cs`、`Core/TarArchives.cs`），提示是准的 | 不适用 |
| U11 触控板手势边缘滑动拦截建不起来时设置页当场橙字（HANDTEST 54） | `TrackpadGestures/EdgePointer.swift` | 没有触控板手势 | 不适用 |
| U11 访达 ⌘X / ⌘V 拦截建不起来时设置页当场说（HANDTEST 54） | `FinderMenu/FinderKeys.swift` | 资源管理器没做 Ctrl+X / Ctrl+V 移动 | 不适用 |
| U11 评审：状态屏开着时屏幕边上的滚轮不发亮度 / 音量、那一格照常滚（HANDTEST 55） | `SmoothScroll/SmoothScroll.swift` allowsEdges、`ScrollTap.swift` edgesAllowed | `SmoothScroll/ScrollHook.cs:257-262`（钩子线程上挡，那一格往下照常平滑）、`SmoothScroll/SmoothScrollHost.cs:191-197`（投回 UI 线程再挡一次）；锁屏、切换用户时低级钩子收不到 | 已有（b40d35ad） |
| H2 编译器警告清零 | FinderMenu.swift 等 | mac 的 Swift 并发警告 | 不适用 |
| H2 访达右键设置页不再每次重建都跨进程问（HANDTEST 56 前半） | `Settings/FinderMenuTab.swift` | `Settings/SettingsWindow.ExplorerMenu.cs:70`、`:293-305` 读 ExplorerMenuHost 问过一次存着的 Probed / Caps | 已有 |
| H2 启动时只在有挂载记录时查 hdiutil（HANDTEST 56 后半） | `FinderMenu/FileMoves.swift`、Archives | Windows 不挂载映像 | 不适用 |

#### 2. 本次补上的改动

1. **保持唤醒每 5 秒不再白白重画**（`KittyTools/KeepAwake/KeepAwakeHost.cs:186-279`）：`Evaluate` 加 `quiet`，名单计时器那一下用它；
   手动那段、在不在时段、哪个程序开着三样都没变就不发 `Changed`（mac「变了才写」）。原来名单不空时每 5 秒 `Changed`：设置页「开始」
   下拉每 5 秒重建（开着的菜单会被关掉）、开着的主界面每 5 秒整个重排。
2. **「「X」开着」用显式 id**（`KeepAwakeHost.cs:86-89`）：`Core.L10n.Id("keepAwake.appOpen", "「{0}」开着", name)`。原来 `T("「{0}」开着")`
   在英文界面查到的是提醒页同一个中文的「“X” on」。英文条目见 §3 A。
3. **本 App 自己不进名单**（`KittyTools/Settings/SettingsWindow.KeepAwake.cs:161-166`）：「浏览 exe…」选了 KittyTools.exe，加完重建这一页时拿掉、存一次
   （没碰共用的 `BuildExcludedApps`）。顺手把页头注释补上这一组（`:2-3`）。
4. **平滑滚动单测**（`KittyTools.Tests/SmoothScrollTests.cs:70-71`、`:73-98`）：`ModifiersAndReverse` 末尾那条原来锁着「停用的程序里也不反」
   （4fa22c8e 漏改，编译后会挂），改成照样反；加 `ExcludedAppsStillReverse`（期望值照 mac excludedAppsStillReverse：自带的远程桌面、没开反向原样放过、
   反向时 Flip 且正在滑的停下、左右反向、Shift、平滑程度 0、触控板 / 注入的照旧放过、边上的滚轮停用时不调档）。
   注释：`SmoothScroll/ScrollHook.cs:13-17` 文件头「停用一概原样放过」改成「不平滑、反向照旧；截图框选 / 长截图整个放过」、补状态屏时不认边；
   `Settings/SettingsWindow.SmoothScroll.cs:5-6` 同。
5. **自己点「检查更新」也带摘要**（`KittyTools/App/UpdateService.cs:306-313`）：这一版已经提示过、用户再点检查更新时，说明走 `UpdateNotes.Detail`
   （摘要 + 「Kitty Tools x」），跳过了的版本不写摘要（同 mac 菜单里检查更新走 availableDetail）。

没改：`CrashLog.cs`、`DelayedShot.cs`、`HotKeys.cs`、`build-release.ps1`、`UpdateNotes.cs`、`UpdateManifest.cs`、`UpdateReleases.cs`、`AutoUpdater.cs`、`KeepAwakePlan.cs`
（核过，和 mac 对得上）。

#### 3. 要你改的共用文件 + 新界面字的中英对照

**A. L10n（`SourceStringsHaveEnglish`、`SettingsRowTitlesHaveEnglish` 现在会挂）**——建议加在 `L10nTable.Notes.cs`「---- 保持唤醒 ----」那一节末尾（「电脑会照常睡」那一行后面）：

```csharp
        // PLAN-v45 R242 这些 App 开着时
        ("这些 App 开着时", "While These Apps Are Open"),
        ("列表里的任何一个开着就保持唤醒，都退出了电脑照常睡；屏幕熄不熄照上面的「屏幕也不熄」。名单跟着这台电脑，不同步。",
            "Keep Awake stays on while any app in the list is open; when they all quit, your PC sleeps as usual. Whether the display stays on follows “Display stays on” above. The list belongs to this PC and doesn’t sync."),
        ("还没有添加 App", "No apps added"),
        ("keepAwake.appOpen", "“{0}” is open"),
        ("「{0}」开着，接着保持唤醒", "“{0}” is open, Keep Awake stays on"),
        ("「{0}」退出了，不再保持唤醒", "“{0}” quit; Keep Awake is off"),
        ("退出它之后电脑照常睡", "Your PC sleeps as usual after it quits"),
        ("开着时让系统别睡；设了 App 时每 5 秒看一眼正在运行的程序，没开时别的什么都不跑",
            "Prevents sleep while on; with apps set, checks running apps every 5 seconds; otherwise runs nothing while off"),
```

（英文照 mac 的那几条，Mac → PC；最后一条配 B。）

**B. `KittyTools/Shell/Feature.cs:87`**（插件卡片「后台」那句，mac pluginBackground）：
`_ => (T("不要"), T("开着时让系统别睡；没开时什么都不跑")),` → `_ => (T("不要"), T("开着时让系统别睡；设了 App 时每 5 秒看一眼正在运行的程序，没开时别的什么都不跑")),`

**C. `KittyTools/Shell/TrayMenu.cs:467-471`**（托盘子菜单那行说明，mac StatusMenu `inSchedule || byApp != nil`）：

```csharp
        if ((KeepAwakeHost.InSchedule || KeepAwakeHost.ByApp is not null) && !KeepAwakeHost.HasSession)
        {
            children.Add(new Item(null, null, static () => { }));
            children.Add(new Item(KeepAwakeHost.InSchedule ? T("按定时保持唤醒中 · {0}", KeepAwakeHost.Status()) : T("保持唤醒中 · {0}", KeepAwakeHost.Status()),
                null, () => runtime?.ShowSettings(welcome: false, "keepAwake")));
        }
```

（两句英文表里都有，不用加。）

**D. `KittyTools/Settings/SettingsWindow.cs:4794-4809`**（关于页摘要，mac AboutTab）：`if (UpdateService.AvailableNotes is { } notes)` → `if (!skipped && UpdateService.AvailableNotes is { } notes)`；
那个 TextBlock 建好后加 `ToolTipService.SetToolTip(text, notes);`（先 `var text = new TextBlock { … };` 再 `stack.Children.Add(text);`）。没有新字。

**E. `KittyTools.Core/SettingsIndex.cs`**（英文搜索词，可选；英文单词直接写进词里，同 keepAwake.now 的 awake）：
- `:437` `"App,应用,程序,自动,开着"` → `"App,应用,程序,自动,开着,application,open,running"`
- `:431` `"表情,下载,联网,动画,缩略图"` → `"表情,下载,联网,动画,缩略图,network,thumbnail"`

**F. `KittyTools/AppShortcuts/AppShortcutsHost.cs:203-232`**（mac 52c83d2e「被取消的那次按住醒来后不再 cancelPending」；别人在改 AppShortcuts/，交给你）：
旧的那次按住醒来时只在自己还是 `_pending` 时才 `Cancel()`。
- `:208` `if (!Holding(hold))` 和 `:221` `if (!Holding(hold))` 前各加一行 `if (_pending != cts) { return; }`；
- `:228-232` 换成
  ```csharp
            if (cts.IsCancellationRequested || _pending != cts)
            {
                // 这一次已经被作废了（作废的那一方收拾过）；别再 Cancel：_pending 可能已经是新的一次按住（mac 52c83d2e）
                return;
            }

            if (result is null || !Holding(hold))
            {
                Cancel();
                return;
            }
  ```

**G.（可选）`AppShortcutsHost.cs:235` / `:319`**（mac「弹出前先挂上看按键、点按的监听」）：`:235` 的 `MouseWatch.Stop()` 和 `Show` 里 `:319` 的 `MouseWatch.Start(…)` 之间
UI 线程同步建面板，这时点外面会漏掉（松开修饰键照样收，所以不会卡在屏上）。要跟的话把 `:319` 那个 `Start` 挪到 `_window.ShowPanel(…)` 之前（`_window.Contains`
是点的那一刻才问，提前挂没问题）。

**H.（可选）`SettingsWindow.cs:2590`**（mac「正在运行的 App」里已在名单里的置灰）：`var item = new MenuFlyoutItem { Text = name };` 后加
`item.IsEnabled = !apps.Any(value => string.Equals(value, Path.GetFileName(path), StringComparison.OrdinalIgnoreCase));`（四张名单都受益）。

新界面字：只有 A 里那 8 条（其中 1 条是显式 id）。

#### 4. 手测草稿（补上的那几处）

1. 保持唤醒「这些 App 开着时」加上记事本、开着记事本：打开 设置 › 保持唤醒，点「开始」下拉、停 15 秒不选 → 菜单一直开着（原来 5 秒内被关掉）；打开主界面停 15 秒
   → 不闪、选中的格子不跳。关掉记事本 → 5 秒内「「记事本」退出了，不再保持唤醒」，设置页「现在」那一行跟着变。
2. 英文界面（`KITTY_LANGUAGE=en`）同上：打开记事本 → 提示「Keep Awake · “Notepad” is open」/「Your PC sleeps as usual after it quits」；设置页「Keep Awake is on · “Notepad” is open」
   （不是「“Notepad” on」）；手动开一段再停 →「“Notepad” is open, Keep Awake stays on」；关掉记事本 →「“Notepad” quit; Keep Awake is off」。
3. 「选择应用… › 浏览 exe…」选 Kitty Tools 安装目录里的 KittyTools.exe → 列表里不出现它；导入一个手写了 `"keepAwakeWinApps": ["KittyTools.exe"]` 的设置文件后打开这一页 → 同样没有。
4. 有新版本、定时检查已经提示过之后（`--update-test` 的假清单带 summary / summaryEn），托盘「检查更新」→ 提示说明先是摘要那一句、再接「Kitty Tools x」；
   「跳过这个版本」后再点检查更新 → 只有「Kitty Tools x」。
5. 单测：`SmoothScrollTests.ModifiersAndReverse`、`ExcludedAppsStillReverse` 过。
6.（§3 C 改了之后）记事本在名单里、开着，没手动开、不在时段里 → 托盘「保持唤醒（「记事本」开着）」子菜单里最后一组上面一行「保持唤醒中 · 「记事本」开着」，点了到 设置 › 保持唤醒。
7.（§3 D 改了之后）关于页「有新版本 x」下面那句停上去 → 悬停提示是整句；「跳过这个版本」后 → 那一行变「有新版本 x（已跳过）」，下面不再写摘要。
8.（§3 F 改了之后）在一个菜单多、读得慢的程序里按住 Ctrl 约 1 秒松开、马上（半秒内）再按住 Ctrl 1 秒 → 第二次照常弹出来（原来偶尔不弹）。

---

表一共 114 行：已有 58、本次补上 5（「「X」开着」那一行同时要你加英文）、要你改 15（其中 6 行只是补英文：「已有 + 要你改」按要你改算）、不跟 13、不适用 23。

### 7.4 便签手感（mac 309e3854 866e0d26 9686a467 816fac93 1d07ba73）

对照的 mac 提交（`git -C kitty-tools-macos show <hash> -- macos/ .claude/` 从头读完）：`309e3854`（F4 便签墙捏纸 + R0 swing 曲线）、`866e0d26`（F3 快速记一条飞进那叠）、`9686a467` + `816fac93`（G3 任务方框弹一下）、`1d07ba73` 里 F3 / F4 的评审修正（全屏不飞、不跨屏、兜底按次数、0.65 s、各认各的支点）。
Windows 路径相对 `windows/`，行号是这次改完以后的。**没编译**、没提交。L10n 表没改。

#### 核对表

##### R0 · swing 曲线（`309e3854` Style.swift / mac-whisker rule.md / SKILL.md）

| 细节 | mac（提交 / 文件） | Windows（文件:行，或「不跟：原因」） | 状态 |
|---|---|---|---|
| 第八条曲线 swing = spring(0.5, 0.55)：周期 0.5 s、阻尼比 0.45 | 309e3854 `Shell/Style.swift` Motion.swing | `KittyTools.Core/MotionCurves.cs:58`；单测 `KittyTools.Tests/Batch1CoreTests.cs` `ParametersMatchTheMacTable` | 已有（上一轮） |
| 减弱动态效果时 swing 不动（同 snap / glide → instant，不退成淡入淡出） | 309e3854 Style.swift `animation(reduced:)` / rule.md §7 | `MotionCurves.cs:63`（RunsWhenReduced）、`Effective` 给 null；单测 `ReducedMotionKeepsOnlyFades` | 已有 |
| 只给纸、卡片这类物件；只在用户动它时摆；不循环 | rule.md §4 swing 那一行 | 只有便签墙拖着的那张用（`KittyTools/Notes/NotesWindow.cs:2024` SwingTo），没有别的调用 | 已有 |
| 1.5 s 内停、「冲过头再回来两三下」 | rule.md §4 | 松手 / 停手摆正改用真弹簧：`MotionCurves.cs:75` SwingProgress、`:91` SwingSeconds（约 0.94 s）、`KittyTools/Notes/NoteMotion.cs:121` SwingBack；单测 `SwingSettlesWithAnOvershoot` | **本次补上**（上一轮用的 SpringEase 近似 0.5 s 里只冲过一次、最后一截直接跳到位） |
| 换目标时带着速度（SwiftUI 弹簧接着上一段的速度） | 309e3854 NotesWallView `lean` 注释 | Core `MotionCurves.cs:75` `SpringState`（SwiftUI Spring 的解析解：位置 + 速度）；`NoteMotion.cs:136` Swing 用 `SpringScalarNaturalMotionAnimation`，`InitialVelocity` 接上一段的速度（单测 `SpringStateCarriesVelocity`） | **复查补上**（Period 要上机核） |

##### F4 · 便签墙拖着像捏着一张纸（`309e3854`、`1d07ba73`；HANDTEST「手感第一批」28–33、31a）

| 细节 | mac（提交 / 文件） | Windows（文件:行，或「不跟：原因」） | 状态 |
|---|---|---|---|
| 歪多少：横向手速 × 6° / 1000 点/秒 × 力臂，最多 8° | 309e3854 `Notes/NoteWall.swift` swing / swingPerSpeed / maxSwing | `KittyTools.Core/Notes/NoteWall.cs:213–225`；单测 `NoteWallTests.DragSwingFollowsSpeedAndGrab`（期望值照 mac） | 已有 |
| 力臂：按在上半截正、下半截负，正中附近也至少 ±0.35 | 309e3854 NoteWall.lever | `NoteWall.cs:217`；同上单测 | 已有 |
| 方向：往右拖、按上半截顺时针（下半截往左甩）；按下半截反过来（HANDTEST 28、30） | 309e3854 NoteWall.swing 注释 | 同 mac 的正负号；Composition 的 RotationAngleInDegrees 正数顺时针（同 XAML Rotation，卡片的倾斜也是这么用的） | 已有 |
| 支点 = 按下的那一点（卡片里的比例） | 309e3854 NotesWallView `WallSwing.anchor` | 外层 holder 的 CenterPoint = 按下点离卡片左上角的距离：`NotesWindow.cs:1880`（`_swingCenter = grab`） | 已有 |
| 拖着的那张一直贴着指针（转的是绕按下点、不偏离指针，HANDTEST 31） | 309e3854 rotationEffect(anchor:) | 同上（绕按下点转，holder 的位置照旧跟指针 `NotesWindow.cs:1893`） | 已有 |
| 手速取拖动的横向速度 | 309e3854 `value.velocity.width` | `NotesWindow.cs:1981` Lean：两次 PointerMoved 之间算（PointerPoint.Timestamp 微秒，不到 8 ms 攒着，`:1996`），角度变化不到 0.2° 不重起动画（`:2026`） | 已有 |
| 停手 60 ms 回 0（冲过一点再摆正，HANDTEST 29） | 309e3854 `lean` 里 sleep 60 ms | `NotesWindow.cs:2008`（60 ms 的计时）→ SwingTo(0) → 真弹簧 SwingBack（`:2035`） | 已有 + **本次补上**（摆正的样子） |
| 松手同一根弹簧摆停、落到新位置 | 309e3854 settleSwing | `NotesWindow.cs:1964`（OnCardReleased）→ SettleSwing `:2018` → SwingBack | 已有 + 本次补上（同上） |
| 拖着时这一下被取消（删了它、别处改了顺序）→ 当没拖、摆回 0 | 309e3854 `.onChange(of: model.notes.map(\.id))` | `NotesWindow.cs:1528–1533`（墙变了：drag 置空 + SettleSwing）；系统收回指针：`:2056` | 已有 |
| 拖着时拖不了了（打了搜索词、换了视图）→ 当没拖、摆回 0 | 309e3854 `.onChange(of: canReorder)` | `NotesWindow.cs:1528` 多判一条 `!CanReorderWall` | **本次补上** |
| 点一下卡片（不拖）不歪、照常开编辑卡（HANDTEST 32） | 309e3854：只在拖动的 onChanged 里歪 | 挪过 DragSlop 才算拖、才建 WallDrag 和支点（`NotesWindow.cs:1868–1880`）；没挪开松手是点开（`:1949`） | 已有 |
| 拖着时别的卡片照常让位（glide）、松手顺序照常换（HANDTEST 31） | 309e3854（不变） | `NotesWindow.cs:1903`、`:1926` | 已有 |
| 减弱动态效果：立正跟手、一点不歪（HANDTEST 33） | 309e3854 `lean` 的 `guard !reduceMotion` | `NotesWindow.cs:1983`（Motion.Reduced 时 Lean 直接返回）；SwingBack / RotateTo 减弱时直接设值 | 已有 |
| 这一层转动自带动画，外面拿掉跟手、让位动画的不影响它 | 309e3854 注释 | 转的是 holder 的手递 visual（合成器里跑），跟手是 Canvas.Left/Top、让位是 holder 的 Translation，互不相干 | 已有 |
| 支点各认各的：上一张还在摆时去拖另一张，上一张原地摆回、不横着滑（HANDTEST 31a） | 1d07ba73 `previousSwing` | 每张卡片的支点在它自己 holder 的 visual 上；新拖一张只换 `_swingHolder` / `_swingCenter`（`NotesWindow.cs:1870–1880`），不碰上一张的 CenterPoint | 已有 |
| 松手后指针还在卡片上就是正的，移开后斜回它原来那 1–2° | 309e3854 HANDTEST 29 | 卡片本身的立正 / 倾斜是 Pose（R108，`NotesWindow.cs` Pose / HoverCard），和 holder 上的摆叠着、互不影响 | 已有 |
| 触屏 | mac 没有 | 触屏不拖动排序（R108），所以也不摆 | 已有（不适用） |

##### F3 · 快速记一条飞进屏幕边那叠（`866e0d26`、`1d07ba73`；HANDTEST「手感第一批」19–27a）

| 细节 | mac（提交 / 文件） | Windows（文件:行，或「不跟：原因」） | 状态 |
|---|---|---|---|
| 存好面板当场收起（没有退场动画）、键盘当场还回去，可以马上接着打字（HANDTEST 19） | 866e0d26 NoteCapture.swift「面板仍是 hide()」 | `KittyTools/Notes/NoteCaptureWindow.cs:538`（Hide 还前台）；先记下面板的框 `:537` | 已有 |
| 纸条从面板的正文那一块起飞（去掉顶上「记到哪」和底栏） | 866e0d26 AppDelegate+Notes `flyNote` | `NoteCaptureWindow.cs:565`（去掉顶上 44、底栏 36，至少 40） | 已有 |
| 走弧线：x 0.42 s、y 0.50 s（两轴时长不同）；尺寸 0.45 s 缩成一道色条那么大 | 866e0d26 NoteFly.swift | `KittyTools.Core/Notes/NoteDeckLayout.cs:573` Flight；单测 `QuickNoteFliesInAnArc` | 已有 |
| x、y 是 bounce 0.10 的弹簧 | 866e0d26 NoteFly | Core `NoteDeckLayout.cs:573` `Flight`：x spring(0.42, 0.10)、y spring(0.50, 0.10)、尺寸 spring(0.45, 0)（同 mac flySlide / flyRise / flyFrame） | **复查补上** |
| 纸色 0.4 s 缓入换成色条色 | 866e0d26 NoteFly | `NoteDeckLayout.cs:573`（Tint）→ `KittyTools/Notes/NoteFly.cs:81` | 已有 |
| 圆角从卡片的圆角收到色条的半高 | 866e0d26 NoteFly | `NoteFly.cs` 重写成 Notice 那种透明舞台、自己画纸，圆角逐帧收到色条的半高 | **复查补上** |
| 纸条上的标题（15 半粗）、一行摘要（13）、顶上 4 的色带、阴影，头 0.2 s 淡掉 | 866e0d26 NoteFlyView | `NoteFly.cs`：纸条上标题、一行摘要、顶上色带、阴影，头 0.2 s 淡掉（透明舞台，同 Notice） | **复查补上**（第一次露面闪不闪要上机看） |
| 0.65 s 落进去（y 那根弹簧这时才停稳） | 1d07ba73 NoteFly.duration | `NoteDeckLayout.cs:553` FlightSeconds、`NoteFly.cs:125` | 已有 |
| 纸条不接鼠标、不抢焦点、在最上面 | 866e0d26 NoteFly.makePanel | `NoteFly.cs:28`（TOPMOST、NOACTIVATE、LAYERED + TRANSPARENT 点穿、TOOLWINDOW 不进 Alt+Tab） | 已有 |
| 不出声、没有角标 | 866e0d26 | 没有声音、没有角标 | 已有 |
| 落点：这条便签在药丸里的那一道（新建的在最上面） | 866e0d26 NoteEdge.landing | `KittyTools/Notes/NoteDeck.cs:640`（按 Book.Active 的下标）、`NoteDeckLayout.cs:557` DashFrame；单测 `QuickNoteLandsOnItsDash`（期望值照 mac） | 已有 |
| 记到已有的一条（Ctrl+2）→ 飞到那一条的那道、条数不变（HANDTEST 21） | 866e0d26 landing(for: id) | 同上（按那条的编号找下标） | 已有 |
| 超过 14 条落在最后那道灰的上（HANDTEST 22） | 866e0d26 dashFrame | `NoteDeckLayout.cs:557`（夹到最后一道）；单测同上 | 已有 |
| 第一条便签：那一道这时才在（先摆好再找落点） | 866e0d26 landing 先 refresh() | 仓库的 Changed 是同步发的，Create 里条数 / 颜色一变当场 Refresh、药丸当场露出来（`NoteDeck.cs:76` 挂上、StoreChanged 里比颜色）；第一次出现时照旧先说一句「便签在屏幕右边缘」（`NoteDeck.cs:150`） | 已有 |
| 拿到落点时那一道先藏起来（让出位置），中途重画也藏着 | 866e0d26 NoteDeckPill `awaited` | `KittyTools/Notes/NoteDeckWindows.cs:366`（藏）、`:346`（Update 重画时照藏） | 已有 |
| 落进去：那一道从 0.3 倍弹出来（pop） | 866e0d26 PillView.arrive | `NoteDeckWindows.cs:408`（PopFrom 0.3 → 1，pop 曲线） | 已有 |
| 药丸顺着长边鼓到 1.12 → 0.98 → 1（0.3 / 0.65 / 1 处，easeOut / easeInOut / easeInOut，0.4 s） | 866e0d26 PillView.arrive swell | `NoteDeckWindows.cs:409` → `NoteMotion.cs:183` Swell；`NoteDeckLayout.cs:549–550` | 已有（鼓的是那排色条，见下一行） |
| 鼓的是药丸本身（底和色条一起） | 866e0d26 `body.add(swell)` | 药丸是一扇亚克力小窗，窗口本身鼓不了，鼓的是里面那排色条 | 不跟（复查认可） |
| 2 秒还没落进来也弹出；兜底只认自己那一次（连记两条落进同一道时不在后一张半路上弹出） | 866e0d26 / 1d07ba73 `awaits` 计数 | `NoteDeckWindows.cs:371`：一个 2 秒的计时，每次 AwaitArrival 重新起（只认最后那一次）；纸条窗口建不成时当场落（`NoteFly.cs:67`） | 已有 |
| 飞了就不出「已记下」（HANDTEST 20） | 866e0d26 NoteCapture save | `NoteCaptureWindow.cs:543` | 已有 |
| 飞了给读屏说「已记下，在屏幕边缘的便签里」（HANDTEST 26） | 866e0d26 `Island.announce` | `NoteCaptureWindow.cs:592` FlyAway 读屏开着照样飞；落进去时药丸念「已记下，在屏幕边缘的便签里」（`NoteDeck.cs:660` → `NoteDeckWindows.cs:415`） | **复查补上**（主会话定） |
| 一直展开（没有药丸）→ 不飞、照旧出提示（HANDTEST 23） | 866e0d26 awaitArrival 看 pill | AlwaysFanned 时没有药丸窗：`NoteDeck.cs:575`；Landing 拿不到 `_pill` → null | 已有 |
| 不显示药丸 → 不飞、出提示（HANDTEST 24） | 866e0d26 `hidesPill` | `NoteDeckWindows.cs:357`（`_hides`） | 已有 |
| 关掉「屏幕边缘」→ 不飞、出提示，「打开」在全部便签窗口里打开（HANDTEST 24） | 866e0d26 | 关着时一叠都不放 → `NoteDeck.cs:183` 找不到；提示照旧（`NoteCaptureWindow.cs:543` 之后那段） | 已有 |
| 那叠正扇出着 / 开着便签 → 药丸不画 → 不飞 | 866e0d26 `isShown` | `NoteDeck.cs:814`（扇着、开着时药丸收起）→ `NoteDeckWindows.cs:357`（`!_shown`） | 已有 |
| 别的程序全屏、没开「盖在全屏程序上」→ 药丸不在屏上 → 不飞、出提示（HANDTEST 27a） | 1d07ba73 occlusionState | `NoteDeck.cs:347`（前台盖满那块屏时 SetCovered → 药丸收起）→ `NoteDeckWindows.cs:357`（`!AppWindow.IsVisible`） | 已有 |
| 面板所在的屏上没放那叠 → 不跨屏飞、出提示（HANDTEST 27） | 1d07ba73 landing 不回落到第一块 | `NoteDeck.cs:183`：只找面板正中所在那块屏的那叠 | 已有 |
| 减弱动态效果 → 不飞、出提示（HANDTEST 25） | 866e0d26 flyNote guard | `NoteCaptureWindow.cs:558` | 已有 |
| 这条便签归档了 / 不在那叠里 → 不飞 | 866e0d26 landing | `NoteDeck.cs:640`（Active 里找不到 → null） | 已有 |
| 没落下盘 → 警告「记下了，但还没存上」、不飞 | 866e0d26 save | `NoteCaptureWindow.cs:541` | 已有 |
| 高 DPI：起点、落点都按物理像素算，缩放跟那块屏 | — | 起点 `AppWindow.Position/Size`（物理像素）、落点 = 药丸窗口的物理像素位置 + DashFrame × 那叠的缩放（`NoteDeckWindows.cs:355` 起）；圆角换档按面板那块屏的缩放 | 已有（要在 125% / 150% 屏上看，见报告「编译后先核对」） |
| 纸条读屏不进 | 866e0d26 `accessibilityHidden` | Win32 小窗没有标题、TOOLWINDOW、点穿，不在 UIA 的焦点链里 | 已有 |

##### G3 · 点任务方框时方框弹一下、对勾画出来（`9686a467` + `816fac93`；HANDTEST「手感第二轮」8–12）

| 细节 | mac（提交 / 文件） | Windows（文件:行，或「不跟：原因」） | 状态 |
|---|---|---|---|
| 新状态的方框从 0.85 倍弹回原大（pop 曲线） | 9686a467 `Notes/NoteTaskPop.swift` play | `KittyTools/Notes/NoteEditor.TaskPop.cs:90` | 已有 |
| 换到「完成」时对勾晚 0.05 s、用 0.2 s 从左往右画出来（easeOut） | 9686a467 NoteTaskPop `strokeEnd` | `NoteEditor.TaskPop.cs:93`：把 ☑ 叠在空方框 ☐ 上、用裁切从左往右露出来（`NoteMotion.cs:206` RevealFromLeft，0.05 s 后 0.2 s 缓出） | 已有（做法不同：方框是字，见下一行） |
| 方框是自己画的圆角方框、对勾是描出来的线 | 9686a467 NoteTaskBox | `NoteEditor.Decor.cs:397` `TaskBoxView` 照 mac NoteTaskBox 自己画五种状态（Core `NoteStyles` TaskBoxGeometry，单测 `TaskBoxGeometryMatchesTheMac`），弹一下按 RichEdit 给的格子和基线定位（复查 B4 不再读 BaselineOffset） | **复查补上**（主会话定） |
| 只动方框：删除线、变淡照旧当场换 | 9686a467 | 盖的那一块只有方框那一格；删除线、变淡走正常的排样式（`NoteEditor.cs:1049` 一带） | 已有 |
| 播的时候底下那个真方框不画 | 9686a467 `poppingBox` | 盖一块纸色挡住（`NoteEditor.TaskPop.cs:80`） | 已有（做法不同） |
| 颜色按当时的外观（深色下对，HANDTEST 11） | 9686a467 render(appearance:) | `NoteEditor.TaskPop.cs:33` BoxColor（和排样式同一份，`NoteEditor.cs:1049`） | 已有 |
| 播完拆掉、真方框画回来 | 9686a467 play completion | `NoteEditor.TaskPop.cs:100`（pop 曲线 0.32 s + 40 ms 后拆） | 已有 |
| 正文一改动当场拆掉：打字、撤销（HANDTEST 10） | 9686a467 didChangeText | `NoteEditor.cs:486`（OnTextChanging）、`:394`（撤销 / 重做走 Replace） | 已有 |
| 换了一条、同步或外面换了正文当场拆掉 | 816fac93 replaceAll | `NoteEditor.cs:394`（Replace） | 已有 |
| 连着快点同一个方框：每下都弹、不会不见或叠出两个（HANDTEST 9） | 9686a467 popTaskBox 先 endTaskPop | 每次点先经 ApplyChange 拆掉上一下（`NoteEditor.cs:661`），再 PopTaskBox 重盖（`NoteEditor.Input.cs:513`；PopTaskBox 自己开头也拆一次） | 已有 |
| 只在鼠标点方框时有；Ctrl+T、右键「任务状态」不弹 | 9686a467 只在 flipBox 里调 | 只有 OnPointerPressed 点方框调（`NoteEditor.Input.cs:513`）；ToggleTask `:175`、SetTaskState `:189` 不调 | 已有 |
| 减弱动态效果：不弹不画、状态当场换（HANDTEST 12） | 9686a467 popTaskBox guard | `NoteEditor.TaskPop.cs:44` | 已有 |
| 只读（最近删除里）不换也不弹 | 9686a467（isEditable 才 flip） | ApplyChange 只读时不改；PopTaskBox 只读时返回（`NoteEditor.TaskPop.cs:44`） | 已有 |
| 代码块里的「☐」只是字，不弹 | 9686a467（flipBox 只认任务行） | `NoteEditor.Input.cs:498`（代码块里不认方框） | 已有 |
| 那叠里打开的、浮动便签、全部便签窗口的编辑区都一样（HANDTEST 11） | 9686a467 | 三处都是同一个 NoteEditor | 已有 |
| 盖的那一块不接鼠标、读屏不进 | 9686a467（NSView 子视图） | `NoteEditor.TaskPop.cs:150–152` | 已有 |
| 点方框之后读屏念新的状态（「完成」「待办」） | 9686a467 flipBox 里 `announceTask(at:)` | `NoteEditor.TaskPop.cs:118` AnnounceTask → `ScreenReader.AnnounceSettled`；`NoteEditor.Input.cs:514` | **本次补上** |
| Ctrl+T 之后读屏念这一行现在是什么（不是任务了念「不是任务了」） | mac `toggleTask` 里 `announceTask`（G3 改的同一个文件） | `NoteEditor.Input.cs:185` | **本次补上** |

#### 汇总

- 表一共 **72 行**（R0 5 行、F4 17 行、F3 32 行、G3 18 行）。
- **本次补上 4 处**（表里标了「本次补上」的 6 行）：① 松手 / 停手后摆正改用真弹簧（冲过头、再摆一两下，约 0.94 s 停稳；占「1.5 s 内停」和 F4 停手、松手 3 行）；② 拖着时打了搜索词 / 换了视图等「拖不了了」当没拖、摆回 0；③ 点方框后读屏念新的状态；④ Ctrl+T 后读屏念这一行现在是什么。
- **不跟 7 行**：swing 换目标不带速度；纸条 x / y 的 0.10 回弹（用不回弹的缓出）；纸条圆角不能逐帧收（DWM 只有大小两档）；纸条上的字、色带、阴影；鼓的是色条不是药丸窗口；读屏开着时不飞（替用户定）；方框是字不是自己画的（对勾是露出来不是描出来）。

#### 补上的改动

| 文件 | 改了什么 |
|---|---|
| `KittyTools.Core/MotionCurves.cs` | 加 `SwingProgress(seconds)`（SwiftUI Spring(0.5, 0.55) 从静止出发的真弹簧）和 `SwingSeconds`（约 0.94 s 停稳） |
| `KittyTools.Tests/Batch1CoreTests.cs` | `MotionCurveTests.SwingSettlesWithAnOvershoot`：0.28 s 冲到约 1.205、再退回 1 以下、停稳时间在 0.9–1.5 s、停稳时离 1 不到 1%（mac 没有这条单测，期望值按 SwiftUI 弹簧的公式算） |
| `KittyTools/Notes/NoteMotion.cs` | 加 `SwingBack(element, degrees, center)`：40 帧采样真弹簧、从现在的角度接着走；减弱动态效果时直接设 |
| `KittyTools/Notes/NotesWindow.cs` | `SwingTo(0)`（停手 60 ms、松手、被取消）改走 SwingBack；拖着追手速照旧 RotateTo；ArrangeWall 里拖着时 `!CanReorderWall` 也当没拖、摆回 0 |
| `KittyTools/Notes/NoteEditor.TaskPop.cs` | 加 `AnnounceTask(position)`：读屏开着时念这一行的状态或「不是任务了」（ScreenReader.AnnounceSettled，连按只念最后一下） |
| `KittyTools/Notes/NoteEditor.Input.cs` | 点方框之后、ToggleTask 之后各调一次 AnnounceTask |

#### 新界面字

没有新的：「不是任务了」（Not a task）、「待办」「进行中」「紧急」「完成」「取消」都是表里已有的键（`L10nTable.Mac.cs`）。

#### 补上那几处的手测（编号由主会话排）

- c1. 便签墙「全部」里按住一张卡片快速往右拖、突然停住不动 → 卡片冲过竖直一点、再往回摆一下、再轻轻过一点，大约 1 秒内停正（以前是冲过一次就停）；松手时同样摆停，落到新位置。系统关了「动画效果」→ 一点不歪、不摆。
- c2. 按住一张卡片拖着不松手，另一只手按 Ctrl+F 往搜索框里打一个字（或者用键盘切到「归档」）→ 拖着的那张当场回到原位、摆正，别的卡片回原位；松手不改顺序、也不打开编辑卡。
- c3. 打开讲述人，在一条便签里用鼠标点任务方框 → 念「完成」；再点 → 念「待办」。连着快点几下 → 只念停下来的那一下。
- c4. 讲述人开着，光标放在一行普通字上按 Ctrl+T → 念「待办」；再按 Ctrl+T → 念「不是任务了」。右键「任务状态」改 → 不念（mac 同）。讲述人关着时什么都不念。

### 7.5 顶部胶囊、挂着的提醒（mac 7ec614cc 45675a40 c3572e3d 745898d3）

2026-12-11。四个提交都用 `git show <hash> -- macos/ .claude/` 读完了（45675a40 只看刘海岛和它的单测、HANDTEST，启动台不看），
另对了 `mac-whisker/reminders.md`「轻提醒」「耳朵上的倒数」两段、`Island.nudge`、`Style.Shake`。Windows 行号是改完以后的，
基于 `claude/win-v38-misc` 当前工作区（92c7f5e7、2d438062 之上）。**没编译、没提交。**

状态：**有** = 原来就对上了；**补** = 这次补的；**不适用** = 刘海屏 / 菜单栏 / AppKit 才有的；**不跟** = 能做但这次不做（写了原因）。

#### 核对表

##### 7ec614cc 提醒到点，闹钟晃两下

| 细节 | mac（提交 / 文件） | Windows（文件:行，或原因） | 状态 |
|---|---|---|---|
| 只在挂着的那张卡上晃（行、别的提示、活动卡片不晃） | 7ec614cc `IslandView.pinnedCard` 给 `rings: island.shakes`，别处 nil | `Notice.cs:839-843` 只在 `_showingPin` 时换闹钟，`:859-862` 只对它 Wiggle | 有 |
| 弹出来那一下晃 | `IslandLeading.onChange(of: title, initial: true)` | `Notice.cs:821` `samePin` 为假（原来没露着）→ `:861` | 有 |
| 换了内容（标题或说明变了）再晃；同标题同说明再挂一次不晃 | `.id(title + detail)` 换了才是新视图、`initial` 才再触发 | 原来每次 `ShowCore` 都晃（`ReminderCenter.Present` 重挂一次同样的也晃）→ `Notice.cs:819-821` 先记「正露着的就是同一条」，`:859` 只在不是同一条时晃 | **补** |
| 别的提示收起、挂着的那条再露出来时晃 | 视图重建，`initial` | `Hide` 把 `_visible` 清掉 → `ShowPin` → `samePin` 假 → 晃 | 有 |
| 停上去展开不晃 | 同一个视图，展开只往下长 | `HoverStart`（`Notice.cs:1282`）不走 `ShowCore` | 有 |
| 催促时晃 | `onChange(of: rings)`（shakes +1） | 原来靠 `Nudge → ShowPin → ShowCore` 晃；现在 `ShowCore` 认出是同一条不晃了 → `Notice.cs:1660-1664` 在 `Nudge` 里直接晃 | **补** |
| 指针在岛上时催促不抖、闹钟也不晃 | `Island.nudge`：`if !isHovered { shakes += 1 }`（2026-11-18 用户点错过） | 原来悬停着也抖（按钮从指针底下跑开）→ `Notice.cs:1660` `if (!host._hovered)` | **补** |
| 催促时再播报一遍（悬停着也播） | `Island.nudge` 的 `Self.post` 不看悬停 | 原来悬停着时 `ShowCore` 进了 H13 的队，移开才念 → `Notice.cs:1659` 直接 `Announce` | **补** |
| 只晃符号、圆底不动 | `.symbolEffect(.wiggle)` 挂在圆里的符号上 | 顶部：`_icon` 在 `_plate` 里（`Notice.cs:293-309`），转的是 `_icon`；底部样式没有圆底，转符号 | 有 |
| 晃两下、只播一次、不循环 | `.wiggle, options: .repeat(2)` | `Motion.cs:342` 0 / −14 / 12 / −12 / 10 / 0°，0.6 s，一次 | 有（幅度是估的：SF 的 wiggle 没公开角度） |
| 绕符号中心转 | 系统动效 | `Motion.Wiggle` 取 `ActualWidth / 2`：原来在 `SetLeading` 刚改了字号（20 → 11）、还没排版时就晃，中心是旧的那一格（偏 4–5 px）→ 挪到 `Place` 之后（`Notice.cs:859`，Place 里 `UpdateLayout` 过） | **补** |
| 减弱动态效果不晃 | `value: reduceMotion ? 0 : ring` | `Motion.cs:344` `Reduced` 就 return | 有 |
| 圆底、颜色：强调色底、闹钟用强调色上的那个颜色 | reminders.md「语气 info（强调色圆底 + alarm.fill）」 | `Notice.cs:843` `SetLeading(AlarmGlyph, AccentColor, OnAccentColor)` | 有 |
| mac HANDTEST 手感第二轮 1–3 | — | 手测 D1–D3 | — |

##### 45675a40 停在耳朵上鼓开、展开前先一缩（岛那一半）

| 细节 | mac | Windows | 状态 |
|---|---|---|---|
| 停在耳朵上每侧鼓出 12（比空刘海的 8 宽）、往下 5 | `Island.wingPeekGrow = 12`、`peekGrow.height 5` | `NoticeActivities.cs:77/79`，`Notice.cs:945-950` | 有 |
| 鼓开那一圈也算「停在上面」（移进那一圈不缩回） | `hoverExpands` 用 `wingPeekGrow` 量耳朵 | `Place` 把 `_content`（透明底、接指针）当场设成鼓开后的大小，点击范围收成这一块（`Notice.cs:992`）；离开要出这一圈 | 有 |
| 鼓开走 pop（带一点弹），缩回走 retract（不过冲） | `IslandView.curve`：`isPeeking ? pop : retract` | 原来两头都走 island → `NoticeActivities.cs:714` `peeking ? Pop : Retract` | **补** |
| 鼓开时形状照旧两头半圆 | 刘海屏的耳朵另有底角；胶囊 `min(18, h/2)` | 原来半径一直是收着时的 16、鼓开高 37 时不是半圆 → `Notice.cs:981` 用这一刻的高 / 2 | **补** |
| 正在播放：停上去右边换成播放 / 暂停，点它直接切、不展开 | 右耳是按钮，`hoverExpands(onMedia:)` 右耳不算 | `NoticeActivities.cs:374`（点右边切换）、`FillWings` 停着时换 `_wingPlay` | 有 |
| 停在耳朵上自动展开（设置「停在刘海上自动展开」打开时） | `hoverExpands` | `NoticeActivities.cs:722` `ArmHoverExpand` / `:746` `HoverExpand`：停够 `IslandHoverDelay` 展开最要紧的活动，停在正在播放右边的播放钮上不展开；设置 › 通用「顶部胶囊」最后两行「停在胶囊上自动展开」（默认关，同 mac）「停多久展开 0.3 / 0.6 / 1 秒」（关着时停用）；键照 mac `islandHoverExpands` / `islandHoverDelay`（Shared，读进来夹 0.1–3 秒） | **复查补上**（开关用户点头后接上） |
| 展开成卡片前先往里缩一下（85 ms，每侧 4、上 3，easeIn） | `Island.anticipation`、`anticipates(from:)`：**没刘海的胶囊不缩**；2026-12-10 起点开 / 往下推开也不缩，只留给停着自动展开 | 顶部提示是 mac 的胶囊那一支（不缩）；活动胶囊是点开（mac 点开也不缩） | 不适用（同 mac 不缩） |
| 减弱动态效果：没有那一缩、鼓开直接到位 | `curve` 为 nil | `Notice.cs:982` `MotionCurves.Effective(curve, Reduced)` 为空时直接到位 | 有 |
| 滑动切歌时伸出去那一截的箭头位置跟着鼓起的宽 | `wings()` 的 `stretch` | Windows 胶囊上没有两指滑切歌（滚轮在卡片上是换活动） | 不适用 |
| 高 DPI | — | 鼓开的量是 DIP，`Place` 按那块屏的缩放换像素（`MonitorLayout.NoticeTop`） | 有 |
| mac HANDTEST「刘海岛和启动台的两处补齐」1–5 | 刘海屏 | 1 对应手测 D4；2–4 那一缩不适用；5 外接屏照旧 | — |

##### c3572e3d 接拔显示器后岛回家（issue #84）

| 细节 | mac | Windows | 状态 |
|---|---|---|---|
| 最后一次屏幕变化后 1 秒、3 秒各对一遍，中间再变就从头数 | `settleAfterScreenChange`、`screenSettleDelays [1 s, 2 s]`，`screenSettle?.cancel()` | `NoticeActivities.cs:740-765`：WM_DISPLAYCHANGE（`ShellRuntime.cs:1699`）→ 1 s、再 2 s；再来一次先 `Stop` 重数 | 有 |
| 1 秒那次重摆（rehome） | `index == 0 { rehome() }` | 两次都 `Rehome`（`:722-736`，多摆一次无害） | 有 |
| 问窗口服务器岛在哪、和 AppKit 记的对不上就挪 1 pt 再挪回 | `IslandFullScreen.serverFrame` / `displaced`、`resyncWindowServer` | Windows 没有「AppKit 记的」和「窗口服务器摆的」两份：`AppWindow.Position` 读的就是窗口真的位置，`MoveAndResize` 每次都下到系统 | 不适用 |
| 那块屏没了挪到指针那块屏；还在就在它现在那块屏顶上正中重摆 | 回「家」（有刘海那块） | `:731` 中心不在任何屏上算丢了、挪到指针那块；Windows 没有「家」，胶囊放在出现时指针那块屏（MAC-DIFF 原有） | 有（家：不适用） |
| 展开着（卡片）时接拔：卡片照样摆对，收起后缩回胶囊 | HANDTEST 5 | `:732` 卡片开着按展开的样子摆 | 有 |
| 挂着的那条跟着指针换屏（那块屏拔了也找得回） | `followPointer`（issue #51） | `Notice.cs:1529-1543` 每秒看一眼 | 有 |
| 写日志 | `Log.island`「重摆一次」 | `notice.rehome lost=…` | 有 |
| 任务栏挪位置、自动隐藏开关（工作区变了，没换屏） | mac 菜单栏变化也走 `didChangeScreenParameters` | `ShellRuntime.cs:1705` SPI_SETWORKAREA 分支已经调 `NoticeHost.DisplaysChanged()`（71dd843d），复查时核过 | 有 |
| 跨缩放不同的屏重摆 | Retina / 非 Retina 由 AppKit 管 | `Place` 用目标屏的缩放算像素；WinUI 换屏时还会按 WM_DPICHANGED 的建议框改一次大小，两者谁后到要上机看 | 待核验 |
| 合盖只用外接屏时耳朵进菜单栏那一项；「显示在：主显示器」画出来的刘海 | HANDTEST 6、7 | Windows 没有菜单栏、没有刘海 | 不适用 |

##### 745898d3 卡片铺满岛宽、来源行细线

| 细节 | mac | Windows | 状态 |
|---|---|---|---|
| 刘海屏上展开的卡片至少「刘海宽 + 64」 | `Island.openExtra`、`card()` 的 `floor` | 没有刘海（mac 胶囊那一支 floor 是 0） | 不适用 |
| 卡片至少和收着那一行一样宽 | `CardLayout(minWidth: rowWidth − 36)` | `Notice.cs:955-959` `Math.Max(收着的宽, 展开的宽)` | 有 |
| 图标、标题靠左，按钮和 × 在右上角 | `Spacer(minLength: 12)` | `Notice.cs:369` 第一行是 Grid、字那一列占剩下的宽（92c7f5e7） | 有 |
| 收着那一行照旧居中 | — | `_cardRect` 居中 | 有 |
| 外部推送卡片最下面一行「来自「X」」+「不再接收」，上面一条白 0.14 的发丝线、左右撑满，下留 12；左 11 号 white 0.45、右 11 medium white 0.75 | `originRow` / `IslandRule` | `Notice.cs:516-563` `_originRow`：说明下面 1 DIP 发丝线（white 0.14）、间距 10、左「来自「X」」12 号 white 0.45（放不下中间截）、右「不再接收」12 号 Medium white 0.75，底下 12；只在展开的卡片里露。来源不再写进说明（`PublicLinks.Show` 只交 body + `NoticeSource`），说明写满 4 行也冒充不了（复查 C §7.2 #98） | **复查补上** |

##### 协调方补的两条

| 细节 | mac | Windows | 状态 |
|---|---|---|---|
| 挂着的提醒一弹出来就并排露着「稍后 N 分钟」和最右边的主按钮「知道了」 | reminders.md「轻提醒」、`pinnedCard` | `Notice.cs:1056` 挂着时露 index > 0：「稍后」+ 主按钮在最右（92c7f5e7） | 有 |
| 只有错过的只有「知道了」，同样主按钮的样子 | 同上 | 只有一个动作时 index 1 就是主按钮 | 有 |
| 「稍后」white 0.16、「知道了」白底黑字（顶部）；底部样式是系统按钮 / 强调色 | `IslandButton` | `Notice.cs` `IslandButton`（顶部）；底部照旧 | 有 |
| 没有 × | 「它就是主按钮『知道了』」 | `Notice.cs:1036` | 有 |
| 停上去只往下长出完整说明；行里的说明原地透明、位置留着 | `inlineDetail.opacity(expanded ? 0 : 1)` | `Notice.cs:1033-1034` | 有 |
| 卡片不变宽、第一行一点不挪，说明在这个宽里折行 | `CardLayout(firstRowOnly: true)` | `Notice.cs:955-959` 只按第一行定宽、按这个宽量高 | 有 |
| 停上去时其余按钮、× 不再淡入一遍 | 同一个视图 | `Notice.cs:1300-1305` 挂着的只淡入说明 | 有 |
| 标题、说明放不下时两个按钮都算进去截 | `rowRoom(buttons: 全部)` | `Notice.cs:1065-1081` 挂着的算全部按钮 | 有 |
| 双指往上滑 = 知道了 | reminders.md | `NoticeActivities.cs:1045` 顶部样式、竖直往上、是触控板（`PointerDeviceType.Touchpad` 或不是 120 的整数倍，复用 Core `WheelInput.Notched`）攒够 120 就 `Dismiss()`：挂着的提醒 = 知道了、问的那条 = 这次不允许、活动卡片合回胶囊；鼠标滚轮往上照旧换活动；底部样式不认。没有 mac 跟手缩回、推过一半松手才收的过程（长期例外） | **复查补上**（没有跟手那一段） |
| 倒数：设了图标的左边画它的表情（静止的那一帧，15） | 拍板 C5、`IslandActivity.leading` | `NoticeActivities.cs:625-634` `StatusEmoji.Still(id, 15, dark: true)`；Countdown 那一行协调方已经加了 | 有 |
| 深色上要垫浅底的那两个表情照垫 | `StatusPresetIcon` | `StatusEmoji.Still(dark: true)` 按 `NeedsPlate` 垫 | 有 |
| 换了表情才重建，倒数每秒刷新时不重建 | — | `_wingEmojiSymbol`（`:628-632`） | 有 |
| 没设图标是强调色闹钟 | 同上 | `FillWings` `_wingGlyph` 用 `activity.Tint ?? Accent` | 有 |
| 点开的卡片前导照旧是闹钟（不是表情） | 「卡片前导照旧用 symbol」 | `NoticeActivities.cs:841` 用 `Glyph` | 有 |
| 右边：10 分钟以上「42分」（往上取整、每分钟换），10 分钟以内「9:42」，最后 1 分钟强调色、不闪 | reminders.md「耳朵上的倒数」 | Core `CapsuleActivities.WingReading` / `IsClosing`（单测在 `CapsuleActivityTests`），`NoticeActivities.cs:657-659` | 有 |
| 右边的字白 85% | 同上 | 原来白 90%（`HudTextMuted`）→ `NoticeActivities.cs:659` 217/255 | **补** |
| 字 11 中粗 / 往下滚 | 同上 | `NoticeActivities.cs:715` `TickerText` 12 号 SemiBold（刻度最小 12，PLAN-v7 §2.1 换算，不算不对齐）、等宽数字、变的那几位滚（计时往上、倒数往下） | **复查补上** |
| 读屏：胶囊念标题、读数 | `accessibilityLabel` | `NoticeActivities.cs:647` | 有 |

##### 顺带查出来的

| 细节 | mac | Windows | 状态 |
|---|---|---|---|
| 出错的那条整座左右抖一下（−7 / 6 / −4 / 2 / 0，0.4 s；进度原地换不抖；减弱动态效果不抖） | `Island.show`：`if next.tone == .error, !quiet { shakes += 1 }`；`Style.Shake` | 原来只有催促抖 → `Notice.cs:864-868` 出错就 `ShakeStage`；`:1505-1516` 露着当场抖、还隐身着记下来，出场时再抖：顶部和放大一起（`:1468-1474`），底部等升上来落定（`:1480-1500`，出场和抖都是 Translation，一起放会互相顶掉）；收起时清掉（`:1595-1596`） | **补** |

#### 补上的改动（只动了 `Shell/Notice.cs`、`Shell/NoticeActivities.cs`）

1. **闹钟什么时候晃**（`Notice.cs` ShowCore）：同标题同说明、正露着的那条再挂一次不晃；晃挪到 `Place` 之后（中心对）。
2. **催促**（`Notice.cs` Nudge）：正露着时直接再播报一遍（悬停着也播），指针不在上面才整座抖、闹钟晃；没露着才 `ShowPin`。
3. **出错整座抖一下**（`Notice.cs` ShakeStage / `_shakeOnReveal` / `_shakeLater`）。
4. **胶囊半径跟着这一刻的高**（`Notice.cs` Place）：停上去鼓开时照旧两头半圆。
5. **鼓开 pop、缩回 retract**（`NoticeActivities.cs` SetPeeking）。
6. **耳朵上读数白 85%**（`NoticeActivities.cs` FillWingReading）。

没有新的纯逻辑（都是什么时候调动效），没加单测。`Motion.cs` 的 Wiggle 没改（中心的问题在调用处改了）。

#### 新界面字

没有。

#### 要别处改的

- `ShellRuntime.cs:1701`（SPI_SETWORKAREA 那个分支）加一行 `NoticeHost.DisplaysChanged();`：任务栏挪了、自动隐藏开关了，顶部胶囊 / 底部提示按新工作区重摆。
- 外部推送的来源行：要照 mac 单独一行 + 细线（745898d3），归外部推送那份（`PublicLinks.cs` 和 `Notice.cs` 一起改），要不要改请拍板。

#### 不跟 / 不适用（数）

- 不适用 6：展开前那一缩（胶囊那一支 mac 也不缩）、滑动切歌的箭头、窗口服务器摆错后挪 1 pt、刘海「家」、合盖进菜单栏 / 画出来的刘海、刘海宽 + 64。
- 不跟 5：停上去自动展开（设置页）、工作区变了重摆（ShellRuntime）、来源行细线（外部推送那份）、双指上滑 = 知道了、读数 11 号 / 滚字（原有例外）。
- 待核验 1：跨缩放不同的屏重摆。

#### 手测（编号主会话收齐时定，暂写 D1–D8；顶部样式：设置 › 通用「提示显示在：屏幕顶部」）

D1. **到点晃**：新建一条 1 分钟后的轻提醒 → 到点挂出来时，强调色圆底里的闹钟左右晃两下（圆底不动），然后停住。底部样式再走一遍（没有圆底，闹钟自己晃）。
D2. **催促**：不处理，等它催 → 整座卡片左右抖一下、闹钟同时晃两下、读屏再念一遍。再等下一次催时把指针停在卡片上 → 不抖、闹钟不晃，读屏照样念（讲述人开着听）。
D3. **不乱晃**：挂着的提醒露着时复制一段字（出一条别的提示）→ 那条收起后提醒再露出来，闹钟晃一次；指针停上去展开、移开，不晃。打开「动画效果」关掉（系统设置 › 辅助功能 › 视觉效果）→ 到点、催促都不晃、不抖。
D4. **鼓开**：开始录音（顶上挂计时胶囊）→ 指针移到胶囊上，两边各鼓出去一圈、往下长一点、带一点弹，仍是两头半圆；指针在鼓出来的那一圈里移动不缩回；移开缩回、不过冲。放歌时停在右边那一截 → 跳动条换成播放 / 暂停，点它切换、不展开。
D5. **出错抖**：断网后划词翻译（或者别的会报错的操作）→ 出错那条红圆底「!」出来的同时整座左右抖一下（顶部：边放大边抖；底部：升上来落定后抖）；进度条那种原地更新的不抖。
D6. **接拔显示器**：顶部胶囊挂着录音计时，把外接屏拔掉 → 1–3 秒内胶囊摆在剩下那块屏顶上正中；接回 → 1–3 秒内摆正（在它所在那块屏顶上正中，不半截在屏外）。点开卡片时拔、接一次 → 卡片照样摆对，收起后缩回胶囊。两块屏缩放不一样（100% / 150%）时各试一次，胶囊大小对。
D7. **倒数的表情**：给一条一次性提醒挑一个表情、设在 30 分钟后 → 顶上胶囊左边是那个表情（不动）、右边「30分」白色略灰；最后 1 分钟右边变强调色走秒、不闪；点开卡片左边是闹钟。挑「开会」「黑猫」那种深色表情 → 胶囊上垫一块浅底看得见。
D8. **挂着的按钮**：轻提醒到点 → 一出来就并排「稍后 N 分钟」「知道了」（「知道了」在最右，顶部是白底黑字），没有 ×；停上去只往下长出说明，标题和两个按钮一点不挪、卡片不变宽；只有错过的提醒时只有「知道了」。

## 8. 整体对一遍 mac（PLAN-v38 §0）

三份子任务的报告原样收在这里（提交 `9a3a7943` `eea8ed9f` `92c7f5e7`）。每份：逐处对照、做不到的原因、没做的、MAC-DIFF 去留、编译后先核对的、手测草稿。
原来要用户定的三件，复查时主会话按 12-11 的规矩定了：① 便签打开时从 0.97 放大、便签墙悬停 / 拖着 1.02 **照 mac 做了**（`fdf1c56b`）；
② 提示默认位置：PLAN-v27 I1 是那一页「全部按推荐」时定的「默认底部」，复查后问了用户，**用户 2026-12-11 选「改成顶部，照 mac」**：默认顶部，改过的不变（§2 第 13 条）；
③ 主界面 12 号字、胶囊读数 12 号是 PLAN-v7 §2.1 的换算（13→14、11→12、最小 12），**不算不对齐**。
下面三份报告是复查前原样收的；它们「做不到 / 没做」里复查后改掉的，见 §9.1「另外 14 条」和各行状态，报告正文不动。
「归 `Shell/Notice.cs` 的」那几条主会话已经做了（挂着的提醒按钮一开始就并排露着、倒数胶囊画提醒的表情，`92c7f5e7`）；新界面字已经加进英文表、不再用的删了。

### 8.1 便签各窗口

worktree `kitty-win-v38-misc`，只改了 `windows/KittyTools/Notes/` 下的 5 个文件，**没编译**、没提交、**没动 L10n 表**。对照的是 `refs/heads/macos` 的 `Notes/NoteCaptureView.swift`、`NotesWindowView.swift`、`NoteSheet.swift`、`NoteDeckPill.swift`，以及 `.claude/skills/mac-whisker/notes.md`。先做的是看得出差别最大的几处：全部便签窗口的整体布局、打开的便签的头部、快速记一条的顶上一行和目的地、药丸和「+N」「+」的皮肤、预览卡。

改了的文件（相对 `windows/`）：`KittyTools/Notes/NotesWindow.cs`、`KittyTools/Notes/NoteSheetView.cs`、`KittyTools/Notes/NoteEditor.cs`、`KittyTools/Notes/NoteCaptureWindow.cs`、`KittyTools/Notes/NoteDeckWindows.cs`。

#### 1. 逐处对照

##### 全部便签窗口（`NotesWindow.cs`）

| 地方 | mac | Windows 原来 | 现在 |
|---|---|---|---|
| 窗口大小 | 约 940 × 580，最小 720 × 420 | 1000 × 680，不限最小 | **改了**：940 × 580，`PreferredMinimumWidth/Height` 720 × 420 |
| 工具栏 | 窗口的统一工具栏，右边一组：显示方式（分段、只放符号）、排序｜固定、归档、任务、颜色、浮在屏幕上、删除（图标危险色）｜新建、便签设置；最近删除里：放回、永久删除…（危险色）｜新建、便签设置 | 一行里依次是分段、搜索框、操作（新建、任务、固定、归档、颜色、浮、删除、排序、一个「换成列表 / 便签墙」钮、设置）；最近删除里有「清空最近删除…」 | **改了**：顺序和分组照 mac；显示方式换成两段的分段（便签墙 / 列表符号，悬停「便签墙（Ctrl+1）」「列表（Ctrl+2）」）；删除、永久删除的图标是危险色；「清空最近删除…」挪到列表 / 墙下面那一行。排序在「全部」以外置灰（mac 同） |
| 工具栏在哪 | 在标题栏里 | 标题栏下面一行 | **没改**，见 §2「做不到 / 没做」 |
| 分段「全部 N / 归档 N / 最近删除 N」 | 系统分段；列表时在左栏顶上（左右 10、上 4、下 8，铺满栏宽），便签墙时在墙顶上那一条的左边（按字宽） | 工具栏上一排三个 ToggleButton | **改了**：一个分段控件（浅底圆角槽里一排 ToggleButton，同设置窗的分段），列表时铺满左栏、三段一样宽，便签墙时按字宽；放的位置照 mac（`PlaceChrome` 搬） |
| 搜索框 | 高 28、输入框的底、12 的放大镜 tertiary、占位「搜索便签」；列表时在左栏（左右 10），便签墙时在顶上那一条右边、宽 240 | 工具栏上一个系统 TextBox（带边框），占位「搜索标题和正文」 | **改了**：同翻译历史的搜索框（高 28、Kitty.Input 底、放大镜），占位「搜索便签」，位置照 mac |
| 便签墙顶上那一条 | 左分段、右搜索框，左右 20（= 墙的边距）、上下 8，下面一条发丝线 | 没有（在工具栏里） | **改了**：`_wallHeader` |
| 列表左栏 | 260–380，默认 300；右边一条分隔线 | 320 | **改了**：300、右边一条发丝线（不能拖宽，见没做） |
| 列表的行 | 12 的纸色圆点对着标题行；标题 13 medium 单行，右边固定的 10 的实心图钉 secondary + 相对时间 11 tertiary；下面一行预览 12 secondary 单行（没有时「没有更多内容」tertiary），有任务的右边写进度（勾选框 + 「2 / 5」）；上下各 4 | 标题默认字号半粗、预览两行、右边一列竖着摆时间 / 进度 / 图钉 | **改了**：照 mac 排；进度抽成 `NotesWindow.Progress`（预览卡也用） |
| 列表选中 | 中性的高亮，不用强调色 | 系统 ListView：Windows 11 左边一道强调色竖条 | **改了**：`ListViewItemSelectionIndicatorVisualEnabled = false`，只剩系统的中性底 |
| 最近删除那一行 | 列表 / 墙下面：发丝线 + 高 36，「留 30 天后自动删除」11 secondary + 危险色的「清空最近删除…」（列表左右 10、墙左右 20） | 没有（清空在工具栏上） | **改了**：`_trashBar` |
| 空状态 | `EmptyState`（符号、标题、说明），四周 20；「还没有便签」下面两行是字 + 键帽；列表时在左栏列表的位置，便签墙时在墙的位置 | 盖在整个内容区正中；符号 32 secondary；键位写成一句话「… · Ctrl+N」 | **改了**：符号 28 tertiary、标题 14 半粗、间距 8、四周 20；两行键位换成字 + 键帽（`KeyHint`）；位置照 mac |
| 右栏 / 编辑卡 | `NoteEditor`：整块纸色、顶上 3 的色条，标题框 20 半粗（左右 20、上 14、下 4）、正文左右 20、底下小字那行高 28；**没有头部那一排钮**（操作在工具栏上）；列表右栏铺满不圆角，编辑卡是卡片圆角 + 墨 14% 的发丝线 + 浮层阴影 | 用的是那叠里打开的便签那一套（头部带圆点、任务、固定、⋯、关闭），右栏四周留边、圆角 | **改了**：`NoteSheetView.Host.Chrome = false`（不带头部、20 的边线、3 的色条、28 高的小字），列表右栏 `MakeFlush()` 铺满、不圆角不描边；编辑卡加 `ThemeShadow` + Translation z 32、描边；没有关闭钮（Esc / 点暗处收回，同 mac）。全部便签窗口里 Ctrl+K 不再弹操作菜单（mac 的窗口里也没有） |
| 右栏没选中 | 「没有选中的便签」callout secondary；列表是空的时右边留白 | 什么都没有 | **改了**：`_noSelection` |
| 便签墙卡片 | `card` 圆角、墨 14% 的发丝线；固定的右上角 10 的实心图钉；选中（方向键挑中、点开过的）= 后面垫一块中性的选中底（比卡片四周大 6、圆角 card + 6，增强对比度加强调色 0.6 的 1 像素描边），**不用强调色** | 圆角 6、没有描边、图钉 12 空心；挑中 / 勾上的描一圈 2 / 3 的强调色 | **改了**：圆角取 Kitty.Corner.Card（8）、描边、实心图钉 10；挑中 / 勾上的换成中性的选中底（holder 里垫在卡片下面的 `plate`） |

##### 打开的便签 / 浮动便签的头部（`NoteSheetView.cs`、`NoteEditor.cs`）

| 地方 | mac（NoteSheet） | Windows 原来 | 现在 |
|---|---|---|---|
| 头部 | 高 36、左 14 右 6，钮之间 2 | 内边距 10 / 6 / 6，高随内容 | **改了** |
| 圆点 | 12 的纸色圆点（1.5 的色条色圈），那一格 12 × 24，左边和正文的字同一条线 | 30 × 30 的按钮里一个 12 的点（2 的圈） | **改了**：12 × 24、圈 1.5 |
| 标题 | 14 半粗、墨色，离圆点 8 | 15 半粗，TextBox 自带内边距 | **改了**：14，输入框内边距清零、离圆点 8 |
| 四个钮 | 24 × 24、13 的墨色符号，停着垫墨 10% 的底（control 圆角）；固定着是实心的图钉 | 30 × 30、14 的符号，停着是系统的灰底和主题字色；固定着是划掉的图钉 | **改了**：24 × 24、13、停着墨 10% / 按着 16% 的底（每扇便签一份画刷，换纸色时改颜色）、实心图钉 |
| 正文、小字 | 正文和小字左右 14；小字那行高 26、11 次要的墨 | 正文左右 16，小字左右 16、下 8 | **改了**：`NoteEditor.SetMargin(14)`，小字那行高 26 |
| 纸的描边 | 墨 14%（增强对比度 45%）的发丝线 | 没有（DWM 的细边框也关了） | **改了**：纸的 1 像素描边（列表右栏除外） |
| 顶上的色条 | 3 | 4 | **改了**：3 |

##### 快速记一条（`NoteCaptureWindow.cs`）

| 地方 | mac | Windows 原来 | 现在 |
|---|---|---|---|
| 顶上一行的线头 | 搜索线的线头：17 的符号（`square.and.pencil`）tertiary，后面的东西从 50 起 | 20 的家族色块（黄底） | **改了**：17 的 Edit 符号 tertiary、22 宽，「记到」落在 50 |
| 「记到」、标题 | 13，标题框的字和「记到已有的」那行标题同一条左边线 | 14；标题框带默认内边距 | **改了**：13，输入框内边距清零 |
| 三段之间 | 两条通栏的发丝线 | 只有底栏顶上一条 | **改了**：顶上一行下面加一条通栏发丝线 |
| 目的地 | 新便签 = 18 的圆（控件底 + 发丝线）里 10 半粗的加号 secondary；已有的 = 18 的纸色圆点（2 的圈）；各自外面留 4，选中的外面隔 2 一圈 2 的强调色；间隔 8；整排往右让 4；停着不垫底 | 22 的按钮里 12 的点 / 10 的加号，选中描 2 的强调色，间隔 6，停着有系统灰底 | **改了**：26 的按钮（18 + 四周 4）、间隔 8、往右让 4，停着 / 按着不垫底、选中圈不变色 |
| 正文 | 15，字左缘 18，上下框外 4 + 框内 6 | TextBox 默认内边距（字在 28 左右） | **改了**：内边距清零、上下 4 + 6 |
| 底栏 | 左右 18；键位之间 12、字和键帽之间 6 | 左右 16；10 / 4 | **改了** |

##### 屏幕边缘那叠（`NoteDeckWindows.cs`）

| 地方 | mac | Windows 原来 | 现在 |
|---|---|---|---|
| 药丸的皮肤 | HUD 皮肤，永远深色 | 亚克力，跟着浅深色 | **改了**：药丸那扇窗的内容定成深色（亚克力跟着内容的深浅走）；增强对比度时跟系统 |
| 药丸的色条 | 这条便签**深色那套**的色条（深底上要亮）；多的合成一道 HUD tertiary 灰 | 跟着当前浅深色取色条；灰的分浅深 | **改了**：`NotePaper.BrightStrip`、灰 #8A8A8A |
| 「+N」「+」 | HUD 皮肤（深底白字，不染纸色）；「+N」朝里的两个角 control 圆角、11 半粗数字；「+」26 的圆、12 半粗加号 | 系统按钮（跟浅深色） | **改了**：`NoteDeckUi.HudSkin`（深底、白字、发丝线描边、停着 / 按着深一档；增强对比度时照旧系统按钮） |
| 标签的圆角 | 带标题的朝里两个角 `card`，只有色块的 `control` | 都是 6 | **改了**：取 Kitty.Corner.Card（8）/ Kitty.Corner.Control（4） |
| 预览卡 | 左右 10 上下 8；标题 12 半粗墨色，右边有任务的写进度、固定的 10 实心图钉（次要的墨）；摘要 11、次要的墨、最多 4 行；没有正文写「没有更多内容」（墨 35%）；只有一行字的便签只写标题、折到三行；纸有墨 14% 的描边 | 12 / 10；标题 13；摘要 12、5 行；没有进度和图钉；没有描边 | **改了** |

#### 2. 做不到 / 没做

**做不到（原因）**——都要写进 MAC-DIFF：

1. **全部便签的工具栏在标题栏下面一行**（mac 在标题栏里）：标题栏是系统画的。要把钮放进标题栏得 `ExtendsContentIntoTitleBar` 自己画标题栏、给每个钮划可点区（`InputNonClientPointerSource`）——能做，但没编译没法验拖动区和三个系统钮的位置，这次没动。**主会话可以考虑归到块 6 设置窗外壳一起做**（同一套标题栏）。
2. **分段控件**：WinUI 没有系统的分段控件，是一排 ToggleButton 放在浅底圆角槽里（同设置窗的分段），选中的是强调色底（mac 系统分段选中是浅色凸起）。
3. **药丸两头全圆**：药丸是一扇 12 宽的不透明小窗（透明窗在用户机器上是白的），圆角只能用 DWM 的小圆角；要两头全圆得 `SetWindowRgn` 裁形状，没有抗锯齿，12 宽的小窗一圈锯齿更难看。
4. **药丸、打开的便签、预览卡出现 / 消失不淡**：WinUI 的窗口不能整扇调透明度（亚克力 / 系统底会先于内容出现、晚于内容消失）；里面的内容照旧淡入、滑进来。
5. **标签没有阴影**：标签列那扇窗只有标签那么宽，阴影出不了窗口。
6. **正文编辑器是 RichEditBox**：任务方框是那个字本身（RichEdit 不能把一个字换成自己画的东西）；引用块左边的竖线、代码块整块的圆角底画不了（RichEdit 只有字的底色和段落缩进）；查找是正文顶上一个输入框（WinUI 没有系统的查找条）；图片拿不到把手（改宽度用右键五档）。
7. **打开的便签不从 0.97 放大、便签墙悬停不放大到 1.02**：原因是 0.1.0 用户定的「Windows 版全 App 不做从小放大」——这一条和这次的新规矩冲突，**要用户再定**；这次没动。

**没做（能做，时间不够，按看得出的大小排）**：

1. 全部便签多选：mac 是窗口底部一条整批的操作（`NotesBatchBar`）、右栏写「已选 N 条便签」；Windows 仍在工具栏上（MAC-DIFF 已记那条可以改成「没做」）。
2. 编辑卡的出场：mac 是一块纸从那张卡片的位置长到中央、编辑区再淡入，收回时缩回卡片现在的位置；Windows 只有整张入场（淡入 + 下落）。最近删除里编辑卡右下角的「放回」「永久删除…」两个小钮也没做（工具栏上有）。
3. 便签墙 ↔ 列表切换的交叉淡变；列表 ↔ 空状态的交叉淡变。
4. 列表左栏不能拖宽（mac 260–380）。
5. 快速记一条：鼠标停在别的目的地上时先在标题那里写它的名字（secondary）；贴的图 56 的方缩略图、悬停才出 ×（Windows 图那一排是原来的样子，× 一直在）。
6. 浮动便签的关闭钮读「收回边缘（Esc）」/「取消浮动（Esc）」（现在读「关闭（Esc）」；那张标签已经读对了）。
7. 便签墙卡片的立正 / 抬起走的是 XAML 的隐式过渡（系统缓动），不是 glide 那条弹簧（MAC-DIFF 已记）。
8. 那叠里打开的便签头部钮在 Windows 上没有「符号替换」的动画（mac 固定 ↔ 取消固定是 `.symbolEffect(.replace)`）。

#### 3. 新的界面字（请加进 L10n 表）

| 中文 | 英文 |
|---|---|
| 便签墙（Ctrl+1） | Note Wall (Ctrl+1) |
| 列表（Ctrl+2） | List (Ctrl+2) |

其余用到的都是表里已有的键：「搜索便签」「显示方式」「没有选中的便签」「留 {0} 天后自动删除」「在这里新建一条」「在任何地方{0}」「快速记一条」「没有更多内容」「{0}：{1}」。
**不再用到的**（`L10nTable.Notes.cs` 里可以删）：「搜索标题和正文」「换成列表」「换成便签墙」「在这里新建一条 · Ctrl+N」「在任何地方快速记一条 · {0}」。

#### 4. MAC-DIFF 里便签那几条的去留（「便签（PLAN-v13…）的长期例外」一节）

- **正文编辑器是 RichEditBox**（方框是字、引用没竖线、代码块不是整块圆角底、查找是输入框、撤销按 1 秒分组）：**留**，补原因「RichEdit 不能把一个字换成自己画的东西，画不了段落旁的竖线和整块圆角底；WinUI 没有系统查找条」。撤销分组那一句是行为，不是样式，照留。
- **行内图片**（没把手、裁切是对话框、只有自由比例）：没把手**留**（RichEdit 里的图拿不到把手）；「只有自由比例」改成**没做**（7 种比例对话框里也能加）。
- **屏幕边缘那叠是几扇不透明的小窗**：**留**（透明窗在用户机器上是白的）。其中「药丸和标签列是亚克力」改成「**药丸是深色亚克力（HUD，同 mac 永远深色）**、标签列是亚克力」；「药丸的圆角是 DWM 的小圆角」**留**、补原因（SetWindowRgn 没有抗锯齿）；「出现、消失不淡入淡出」**留**、补原因（窗口不能整扇调透明度）；贴工作区的边、拿前台（要打字：不激活的窗口拿不到键盘）、全屏判定、按住 Alt 拖：**留**。
- **那叠的动效**（窗口不挪、动里面的内容；标签列那扇窗一露就是整条；不从 0.97 放大；退场不淡出；标签没阴影；关了动画效果不淡）：窗口不挪、标签没阴影、退场不淡**留**（原因同上）；「不从 0.97 放大（全 App 不做从小放大）」**改成待用户定**（原因是 0.1.0 用户的决定，不是做不到）。
- **便签墙**：「悬停、拖着不放大 1.02」同上**待用户定**；「XAML 的隐式过渡不是 glide」改成**没做**；「渐隐是盖一条渐变」**留**（WinUI 3 没有不透明度蒙版）；「触屏不拖」**留**（mac 没有触屏，不算样式差）。
- **导入是两项的小菜单**：**留**（系统文件对话框不能同时选文件和文件夹）。
- **快捷键 Ctrl / 删除键**：**留**（键盘写法，不是样式）。
- **托盘「便签」一节不画节标题**：归块 2（托盘菜单），这里不动。
- PLAN-v29 那一节的「**全部便签多选**：整批的按钮在工具栏上（mac 在窗口底部一条）」改成**没做**（见 §2 没做 1）。
- **要新加的**：① 全部便签的工具栏在标题栏下面一行（§2 做不到 1）；② 分段控件是一排 ToggleButton、选中强调色底（§2 做不到 2）；③ 列表的行用系统 ListView（悬停、选中的底、圆角是系统的，左边那道强调色竖条关掉了）；④ 快速记一条飞进那叠的纸条上不写字、没阴影（上一轮 F3 那条）。

#### 5. 手测草稿（编号由主会话在块 7 的段里排）

**全部便签窗口**

- b1. 托盘 › 全部便签 → 窗口约 940 × 580；拉小到底 → 停在约 720 × 420。标题栏下面一行，右边一组从左到右：两段的「便签墙 / 列表」切换、排序、固定、归档、任务、颜色、浮在屏幕上、删除（红色的垃圾桶）、新建、便签设置。左边「最近删除」里换成：放回、永久删除（红）、新建、便签设置。
- b2. 便签墙：顶上一条左边是「全部 N / 归档 N / 最近删除 N」的分段，右边 240 宽的搜索框（放大镜、占位「搜索便签」），下面一条细线；墙在下面。点「列表」→ 分段和搜索框挪到左栏顶上（分段铺满栏宽），左栏 300 宽、右边一条细线；Ctrl+1 / Ctrl+2 同。
- b3. 列表的行：左边纸色圆点对着标题；标题一行（13，略粗）、右边固定的有实心小图钉 + 浅灰的「3分钟前」；下面一行灰色预览，有任务的右边是勾选框 +「2 / 5」。选中的一行是中性的灰底，左边**没有**蓝色竖条。
- b4. 右栏：整块纸色、顶上一道细色条，大标题（20）和正文、底下小字同一条左边线，**没有**圆点 / 任务 / 固定 / ⋯ / 关闭那一排；操作都在工具栏上能做。列表有东西但没选中时右边写「没有选中的便签」。
- b5. 便签墙上点一张 → 编辑卡在中央，同右栏那一套（没有头部那一排、没有关闭钮），有一圈细描边和阴影；Esc / 点暗处收回。卡片本身：圆角 8、一圈淡淡的描边、固定的右上角是实心小图钉；方向键挑中的那张后面垫一块灰色的选中底（不是蓝圈），Ctrl 点勾上的同样。
- b6. 左边点「最近删除」（里面有东西）→ 列表 / 墙下面一行「留 30 天后自动删除」+ 红字「清空最近删除…」，点了先确认。空的「最近删除」/「归档」/ 没有便签 / 搜不到：空状态在列表的位置（便签墙时在墙的位置），「还没有便签」下面两行是字 + 键帽（Ctrl+N、快速记一条的键）。
- b7. 深色、浅色、高对比度各看一遍：分段、搜索框、描边、选中底都看得清。英文界面看分段、搜索占位、空状态、「留 30 天…」不截断。

**打开的便签 / 浮动便签**

- b8. 屏幕边缘那叠里点开一条：头部一行（高约 36）：12 的纸色圆点、标题（14 半粗）、任务、固定、⋯、关闭四个小钮（24）；鼠标停在钮上垫一块淡淡的墨色底（不是系统的灰），固定着是实心图钉；圆点的左边和正文的字、底下小字同一条线；纸一圈淡描边。换一种纸色 → 钮的颜色和停着的底跟着换。
- b9. 把它拖出来成浮动便签 → 头部、正文、小字同上。

**快速记一条**

- b10. Alt+N：顶上一行最左是一个灰色的铅笔符号（不是黄色色块），「记到」小一号；顶上一行和正文之间、正文和底栏之间各一条通栏细线；正文的字左边和「记到」上面的符号那条线对齐（约 18）。
- b11. 右边目的地：新便签是一个带加号的小圆，已有的是 18 的纸色圆点，间隔均匀；选中的外面隔一点一圈强调色；鼠标停在上面不出灰底。最后一个圆点的右边和底栏「记下」的右边对齐。
- b12. 底栏：「换行 Shift+Enter」「标题 Tab」… 之间间距比以前宽一点，字和键帽之间也宽一点。

**屏幕边缘那叠**

- b13. 浅色外观下看药丸 → 深色的药丸、色条是亮的那套颜色；超过 14 条那一道是灰的。扇出 → 「+N」「+」是深色的小钮（白字），停着深一档。
- b14. 停在一张标签上出预览卡：标题 12 半粗、有任务的右边写进度、固定的右边有实心小图钉；摘要 11、最多 4 行；只有一行字的便签只写标题（能折到三行）；自己起了标题、没有正文的写「没有更多内容」（淡）；卡片一圈淡描边。
- b15. 标签朝屏幕里面的两个角是圆的（比以前圆一点）；「只有色块」样式的圆角小一些。

#### 6. 编译后先核对

- `NotesWindow`：`PlaceChrome` 在两个父容器之间搬 `_scopes` / `_searchField` / `_empty` / `_trashBar`（`Panel.Children.Remove` 再 `Add`），切换显示方式时看有没有「元素已经有父元素」的异常；编辑卡 `Canvas.SetZIndex(_editCard, 10)` 压在空状态、最近删除那一行上面；`ListViewItemSelectionIndicatorVisualEnabled` 这个资源键在当前 WinAppSDK 版本里认不认（不认就还会有那道竖条，不报错）；`OverlappedPresenter.PreferredMinimumWidth/Height`（设置窗同样的写法）。
- `NoteSheetView`：头部钮停着的底是往钮的 `Resources` 里塞 `ButtonBackgroundPointerOver` 等画刷（轻量样式），换纸色时改同一个画刷的颜色——看停着的底是不是墨 10%、换色后跟不跟；`TextBox.Padding = 0` 后标题框的光标、占位位置。
- `NoteCaptureWindow`：目的地按钮的 `ButtonBorderBrushPointerOver` 设成和选中圈同一个画刷，停着时圈不该变色、不该出灰底。
- `NoteDeckWindows`：药丸 `_root.RequestedTheme = Dark` 之后亚克力是不是深的（`AcrylicBackdrop` 按内容的 ActualTheme 定深浅，文件里的注释这么说）；`HudSkin` 的深底白字在「+N」「+」上；预览卡 `NotesWindow.Progress` 的勾选框符号（E739 / E73A）。
- 拿不准的颜色：工具栏的危险色图标（`Kitty.Danger`）、选中底 `Kitty.Fill.Selected` 在深色下够不够看得见。

#### 7. 更新日志建议（ui）

- 「便签：全部便签窗口照 macOS 版重排——分段和搜索框在左栏顶上（便签墙时在墙顶上那一条），右栏和编辑卡只留标题、正文和小字，操作都在工具栏上；屏幕边缘的药丸和「+N」「+」改成深色，打开的便签头部更紧凑，快速记一条的目的地圆点更大」
  / "Notes: the All Notes window now follows the macOS layout—the view switcher and search sit at the top of the sidebar (or above the Note Wall), the detail pane and edit card show just the title, text and footnote, and actions live in the toolbar; the pill and the “+N” and “+” buttons at the screen edge are dark, open notes have a tighter header, and Quick Note destinations are larger"

### 8.2 提醒、状态屏

2026-12-11。worktree `kitty-win-v38-misc`（分支 `claude/win-v38-misc`），没提交、没编译（这台 Mac 没有 .NET）。
对照的 mac：`refs/heads/macos`（0.11.0）的 `Reminders/ReminderScreen.swift`、`ReminderGlow.swift`、`StatusScreen/StatusScreenView.swift`、
`StatusPicker.swift`、`Shell/Style.swift`（HUD 刻度），规格 `mac-whisker/reminders.md`、`status-screen.md`。

#### 改了的文件

| 文件 | 改了什么 |
|---|---|
| `windows/KittyTools/Reminders/ReminderScreen.cs` | 全屏提醒底板里的排法、按钮、读屏照 mac（见下表 1–8） |
| `windows/KittyTools/Reminders/ReminderCenter.cs` | 锁屏时收起边框、解锁再亮（表 10） |
| `windows/KittyTools/StatusScreen/StatusPicker.cs` | 选状态的面板的尺寸、卡片、底栏、方向键照 mac（表 11–18） |
| `windows/KittyTools/StatusScreen/StatusScreenView.cs` | HUD 字色、高对比度、退出提示的环、缩小的预览照 mac；`BuildColumn` 多两个可选参数（表 19–24） |
| `windows/KittyTools/StatusScreen/StatusScreenPanel.cs` | 透出底板的最宽（表 25） |
| `windows/KittyTools.Core/StatusScreenRules.cs` | 新纯逻辑：`PickerLayout` / `PickerGridWidth` / `PickerCell` / `PickerMoved` / `PickerDigitsCap` 和 Picker* 常量 |
| `windows/KittyTools.Tests/StatusScreenTests.cs` | 新单测 `PickerLayout_MatchesMac`、`PickerMoves_MatchMac`（期望值照 mac `StatusScreenTests.pickerLayout` / `pickerMoves` / `digitsCap`） |

没碰：`Shell/Notice*.cs`、`Shell/HomePanel*.cs`、`Notes/`、`Settings/`、L10n 表、MAC-DIFF / HANDTEST / REVIEW。

#### 逐处对照

| # | 地方 | mac 0.11.0 | Windows 原来 | 现在 |
|---|---|---|---|---|
| 1 | 全屏提醒 · 按钮那一排 | 次要色「稍后」+ HUD 胶囊「5 分钟」「15 分钟」「1 小时」（white 0.16、白字、高 30、左右 14，按下 0.24 + 缩到 0.96）+ 空 12 + 品牌色胶囊「知道了」（large 高 30、左右 16+10）；14 号 medium、间距 10 | 系统默认按钮「稍后 5 分钟」…「稍后 1 小时」+ 方角强调色按钮，间距 8 | **照 mac**：`CapsuleButton`（轻量样式改掉悬停 / 按下的底，同 `ScreenshotCard.ApplyHudSkin` 的写法）、`PressScale`（按下缩、松开回原样，`AddHandler(handledEventsToo)`）；「知道了」= `AccentButtonStyle` + 圆角 15、高 30、左右 26 |
| 2 | 全屏提醒 · 橙字（进不去状态屏） | 小字下面、按钮上面，max(13, 标题 × 0.2)，离上面 标题 × 0.25；缺授权时带「去授权」 | 按钮下面、13 号、离上面 12 | **照 mac** 挪到按钮上面、字号间距照 mac；「去授权」**不适用**（Windows 进状态屏不要授权，`StatusScreenHost.Enter` 的失败没有缺授权这一种） |
| 3 | 全屏提醒 · 小字 | max(13, 标题 × 0.22) medium，离说明 标题 × 0.4 | 同状态屏：max(13, 标题 × 0.2) regular，离 0.5 | **字号、间距照 mac**（`BuildColumn` 的 `footerScale` / `footerGap`）；medium **没做**（见「没做」2） |
| 4 | 全屏提醒 · 按钮间距 | 离上面 标题 × 0.55 | × 0.5 | **照 mac** |
| 5 | 全屏提醒 · 底板最宽 | 屏宽 80%（左右各留 10%），连内边距 | 那一列 70%、量的时候 80% | **照 mac**：那一列 = 屏宽 × 0.8 − 标题 × 1.4 |
| 6 | 全屏提醒 · 那 1 秒 | 按钮藏着（透明、点不了），到 1 秒 easeOut 淡入 0.12 s | 0.8 秒起淡入 0.2 s | **照 mac**：`Motion.FadeIn(buttons, FadeInSeconds, SettleMs)` |
| 7 | 全屏提醒 · 读屏 | 播报「标题，说明。回车表示知道了」；「稍后」各颗读「稍后 N 分钟」；「知道了」提示「回车或 Esc 也是知道了」 | 播报「提醒：标题，说明」；「知道了」读「知道了（Enter）」 | **照 mac**（`SetHelpText`） |
| 8 | 全屏提醒 · `6e454d02` | 日程的全屏卡：没有「稍后」那一组、多一颗「加入会议」；提醒和日程两组同时出时 key 交接 | — | **不适用**：Windows 没有「下一个日程」（PLAN-v38 第 3 条不跟）。「稍后」那一组空着就整组不画照做了（`Snoozes.Count > 0`），以后有日程时直接能用 |
| 9 | 边框 | 每屏四条 28 宽、强调色 0.85 → 0、1 ↔ 0.35 呼吸 1.2 s、淡入 | 同（R107 已对齐） | 不用改 |
| 10 | 边框 · 锁屏 / 熄屏（0.11.0 设置焕新 5b E2） | 锁屏、熄屏时收起，醒了照现在的屏再出 | 锁着屏照旧 30 Hz 呼吸一整夜 | **照 mac 一半**：锁屏（WTS_SESSION_LOCK）收起、解锁再亮；只熄屏没锁的照旧亮着（Windows 熄屏要另听 `GUID_CONSOLE_DISPLAY_STATE`，没加） |
| 11 | 选状态的面板 · 格子 | 卡片 200 × 125，四周 4 给选中圈（圈 2 + 空 2），格子横距 8、行间 12，面板内缩 16 | 卡片 188 × 117.5（圈和画面之间空 4），横竖都 12，下边 12 | **照 mac**（`StatusScreenRules.Picker*`） |
| 12 | 选状态的面板 · 面板宽 | 至少两格宽（1 张也是 456），卡片那一块在面板里居中 | 按张数，1 张就一格宽 | **照 mac**（`PickerLayout`） |
| 13 | 选状态的面板 · 选中圈 | 只圈画面（不圈下面那行字），圈连画面一起放大 1.04，圆角 = 卡片 + 4 | 圈把画面和那行字一起围起来，只放大画面，圆角 10 | **照 mac** |
| 14 | 选状态的面板 · 那行字 | 键帽 + 标题，200 宽、18 高、居中，13 号；选中的主文字色，别的次要色 | 左对齐、14 号、都是主文字色 | **照 mac**（13 号见「替用户定的」1） |
| 15 | 选状态的面板 · 悬停 | 没选中的整格（圈 + 字）铺淡底 | 选中的也铺 | **照 mac** |
| 16 | 选状态的面板 · 底栏 | 左边三条「选择 ←→」「直接进入 1–N」「取消 Esc」（次要色字 + 键帽，组间距 12，N = 张数、最多 9），右边「进入 ↩」；左右 20（= 16 + 圈 4） | 左边一句纯文字「选择 ←→ · 直接进入 1–9 · 取消 Esc」，左右 16 | **照 mac**（`footer.SetLeading` 放三条；左右各多缩 4） |
| 17 | 选状态的面板 · 方向键 | ←→ 到头回绕；↓ 正下方没卡片时落到最后一张，最后一行不动 | 到头停住，↓ 越界停在原处 | **照 mac**（`PickerMoved`） |
| 18 | 选状态的面板 · 窗口大小 | — | 外框按客户区算，少了边框那一两个像素 | 用 `HudFrame.WithFrame` 让客户区正好是排出来的大小（不然 1–4 张时可能冒滚动条） |
| 19 | HUD 字色 | `HUD.text` white 0.95、`secondaryText` 0.60 | 1.0 / 0.65 | **照 mac** |
| 20 | 说明、小字 · 高对比度 | 增强对比度时提到主文字色 | 一直次要色 | **照 mac**（`StatusScreenPanel.HighContrast()`） |
| 21 | 退出提示 · 环 | 20、轨道 `HUD.separator`（0.14，增强对比度 0.35），环到「按住」8 | 轨道 0.18，间距 6 | **照 mac** |
| 22 | 缩小的预览 · 假屏幕 | 1200 × 750；透出 / 不遮屏垫上浅蓝→浅紫渐变壁纸 + 两扇白窗（640 × 440、520 × 340，14 圆角，几行 12 高的胶囊当字） | 1440 × 900；灰蓝纯色 + 两块浅灰空板 | **照 mac**（`DesktopWindow`） |
| 23 | 缩小的预览 · 小字 / 边 | 摆成「14:02 开始 · 已 1 分 23 秒」；卡片圆角 + 一圈发丝线；透出底板 16 圆角（Radius.panel） | 现在的时刻、0 秒；没有发丝线；底板 24 圆角 | **照 mac**（圆角 8 = Windows 的卡片档） |
| 24 | 缩小的预览 · 不遮屏 | 一条示意的菜单栏（24）+ 下面 8 一枚胶囊 | 顶边往下 8 一枚胶囊 | **不画菜单栏**（Windows 顶上没有系统栏，真胶囊就贴工作区顶边往下 8） |
| 25 | 状态屏透出 · 底板最宽 | 底板连内边距不超过屏宽 80% | 那一列 80%、底板再加内边距 | **照 mac** |

#### 做不到的（原因）

1. **底板 / 胶囊 / 不遮屏胶囊的圆角**：mac 底板 16、胶囊两头全圆；Windows 这几块都是单独一扇窗，圆角由 DWM 画、只有 8 / 4 两档。全圆要 `SetWindowRgn`——没有抗锯齿、系统阴影也没了（要放弃系统阴影）。收着的不遮屏胶囊因此是 40 × 40 的圆角方块（mac 圆）。
2. **标题字体**：mac SF Pro Rounded Bold；Windows Segoe UI Variable Bold（mac 字体不能用）。
3. **不遮屏胶囊没选表情时的图标**：mac `hand.raised.fill`（白色举手）；Segoe Fluent Icons 没有举手，照旧画功能色块（SF 符号不能用）。
4. **「去授权」**：Windows 进状态屏不要任何授权，没有这一种失败。
5. **选状态面板的外壳**：亚克力 + DWM 8 圆角阴影（mac Panel 玻璃 16）——系统材质。
6. **「知道了」**用系统的强调色按钮（`AccentButtonStyle`）：悬停 / 按下的颜色、底边那道细描边由系统模板画；自画的胶囊要自己接高对比度主题（系统按钮自己会换），所以留系统的。

#### 没做（做得到，这次没做）

1. **标题放不下先缩到一半再截**（mac `minimumScaleFactor(0.5)`）：WinUI 没有这个；要量 `IsTextTrimmed` 再逐步缩字号，而标题逐字浮现是按排好的字切片的，缩字号得在切片之前定。状态屏、全屏提醒两处一起改，留给能编译的那边。
2. **全屏提醒那行小字 medium**：`TickerText` 用 Win2D 排整行、只有一种字重，要给它加一个字重参数（`Shell/Ui/TickerText.cs` 是共用件，没动）。
3. **标题逐字浮现的模糊**（MAC-DIFF 原有）：能做（每个字一张离屏表面 + `GaussianBlurEffect` 画刷），30 个字就是 30 份效果、出场 1 秒，没法在 Mac 上验，没写。
4. **动画表情 160 像素 12 帧**（mac 256 / 24，MAC-DIFF 原有）：要在 Mac 上重出素材、包里约 13 MB 翻倍，等用户定。
5. **熄屏（没锁）时收起边框**：要另听显示器开关（`RegisterPowerSettingNotification(GUID_CONSOLE_DISPLAY_STATE)`），没加。
6. **选状态面板 1 秒内选中滚动**（mac `RevealsSelection` 的 snap 滚动、刚呼出时先滚到选中那一行）：Windows 照旧 `StartBringIntoView` 不带动画，20 张、矮屏时才看得出。
7. 不遮屏收着「56 × 41」（MAC-DIFF PLAN-v29 第 1 批核验时量的）：Mac 上查不了是哪道最小宽，没动；可以先试 `NoteDeckTiny.Allow(hwnd, frameless: true)` 再看 DWM 圆角还在不在。

#### 归 `Shell/Notice.cs` 的（我没改，交给你）

- **闹钟晃两下**（`7ec614cc`）：你已经在 `77d0b208` 做了（挂着的提醒图标换 `AlarmGlyph`，弹出 / 换内容 / 催促时 `Motion.Wiggle` 绕中心晃两下，关了动画效果不晃），和 mac 一致，不用再改。mac 只晃符号、圆底不动；Windows 的图标本来就没有圆底。
- **挂着的提醒的按钮**（mac reminders.md「轻提醒」，2026-11-18 用户反馈改的）：mac 一弹出来就并排露着「稍后 N 分钟」（white 0.16）+「知道了」（主按钮、白底黑字、在最右），只有错过的只有「知道了」；悬停只往下长出完整说明，第一行一点不挪、不变宽、**没有 ×**。Windows（`ApplyLayout` / `BuildButtons`）收着只露第一个（「知道了」普通样式），悬停才露「稍后」+ 强调色「知道了」+ ×——**还没对齐**。`ReminderCenter.Present` 传的顺序是 `[知道了, 稍后]`（第一个是主按钮），Notice 这边要给挂着的那条一种「按钮一直露着、主按钮在最右、不出 ×」的排法。
- **胶囊上的倒数左边**（mac reminders.md「耳朵上的倒数」）：设了图标的提醒画它的表情静止画面，没设才是强调色闹钟；Windows `CapsuleActivity` 只收字形，`ReminderCenter.Countdown` 一律传 `NoticeHost.AlarmGlyph`。要跟得让活动能带一个表情 id。

#### 界面字

**没有新加的字**，用到的都已经在表里（英文和 mac `Localizable.xcstrings` 一致）：

| 中文 | 英文（表里已有） |
|---|---|
| 选择 | Select |
| 直接进入 | Enter Directly |
| 取消 | Cancel |
| 进入 | Enter |
| 稍后 | Snooze |
| {0} 分钟 | {0\|{0} minute\|{0} minutes} |
| {0} 小时 | {0\|{0} hour\|{0} hours} |
| 稍后 {0} 分钟 | {0\|Snooze {0} Minute\|Snooze {0} Minutes} |
| 知道了 | Got It |
| 回车或 Esc 也是知道了 | Return or Esc also means Got It |
| {0}。回车表示知道了 | {0}. Press Return for Got It. |

代码里**不再用**、表里可以删的四条（`L10nTable.Notes.cs` 114–124 一带）：「选择 ←→ · 直接进入 1–9 · 取消 Esc」「知道了（Enter）」「稍后 1 小时」「提醒：{0}，{1}」（「提醒：{0}」还在用）。

#### MAC-DIFF 里这两块的去留（MAC-DIFF 没改，照这里收）

**状态屏的长期例外**

| 条目 | 去留 |
|---|---|
| 透出是分层压暗窗 + HUD 小窗、透出不冒眼睛 | **留**，补一句：底板圆角 DWM 8（mac 16）、做不到的原因同「做不到」1 |
| 拦不住的（Ctrl+Alt+Del 等） | 留（系统） |
| 退出密码在凭据管理器、按扫描码认 | 留（平台，不是样子） |
| 动画表情 160 像素 12 帧 | 留，改写成「没做：要重出素材、包翻倍，等用户定」（「没做」4） |
| 标题逐字浮现没有模糊 | 留，原因改成「能做但每个字一份效果画刷，没在真机上验」（「没做」3） |
| 小字数字滚动、冒号抬高 | 留（字体） |
| 卡片长成整屏用 SetWindowRgn、圆角没抗锯齿 | 留（透明 WinUI 窗是白的） |
| 动画表情包用自己的 release、格子是系统样子 | 留（格式） |
| 表情用到时才下载（还没对齐） | 留（不是样子） |
| 详情页停手 300 ms 才写 | 归设置窗那一块 |
| PLAN-v29 第 1 批「不遮屏的胶囊」 | **留**，改写：圆角方块是 DWM 的限制（「做不到」1）；没选表情画色块（「做不到」3）；56 × 41 还没对齐（「没做」7） |
| 从托盘退出、只拦键盘的漏洞、计时器每秒一拍 | 留（平台 / 不是样子） |
| **新加**：选状态的面板外壳亚克力 + 8 圆角；预览里不画菜单栏；标题放不下直接截（mac 先缩到一半）；全屏提醒小字不是 medium | 加（「做不到」5、表 24、「没做」1–2） |

**提醒的长期例外**

| 条目 | 去留 |
|---|---|
| 到点挂在底部 / 顶部提示上、全屏借状态屏透出的做法 | 留；**补一句**挂着的那条按钮还没照 mac（见上「归 Notice.cs」） |
| 提示音按 Windows 自带的声音 | 留（系统声音） |
| 系统表情走 Win + . | 留（系统） |
| 边框呼吸靠 30 Hz 计时器 | 留（看上去一样）；补：锁屏时收起同 mac，只熄屏没锁的照旧亮（「没做」5） |
| 「N 分钟后提醒我」在托盘子菜单 | 留（托盘） |
| 一小时以内倒数挂顶部胶囊 | 留；补：左边一律闹钟，没画提醒的表情（归 Notice） |
| 不认专注模式 | 留（没有公开接口） |
| **新加**：全屏的「知道了」是系统强调色按钮（「做不到」6）；没有「去授权」（「做不到」4） | 加 |

#### Windows 编译后要先核对的

1. `StatusScreenTests` 新加的两条：`PickerLayout_MatchesMac`、`PickerMoves_MatchMac`（元组比较用的是 `Assert.AreEqual<T>`）。
2. `ReminderScreen.CapsuleButton`：轻量样式的几个 `Button*` 资源在构造时就设了，核对悬停时底色不变、按下变亮、字一直是白的；`PressScale` 的 `AddHandler(..., true)` 按下真的缩（Button 自己吃掉 `PointerPressed`）。
3. 「知道了」：`AccentButtonStyle` 上本地设的 `CornerRadius = 15`、`Height = 30` 生效（是胶囊，不是 4 圆角的方块）。
4. 全屏提醒的按钮那 1 秒完全看不见、点了不算；1 秒后 0.12 s 淡入。
5. 选状态的面板：1–4 张时没有滚动条（`HudFrame.WithFrame` 量的是隐藏着的窗口的边框，第一次打开时也要对）；标题那一行 18 高放得下 13 号字；第 10 张起没有键帽的标题居中；长标题截成「…」。
6. 选中圈连画面一起放大，进入时画面从「放大后的卡片」长出来（`CardRect` 仍按画面中心 × 1.04 算，圈和画面同心）。
7. 预览：`Border` 的 8 圆角把 `Viewbox` 裁住（以前就这么写）；发丝线压在上面；浅深两种外观下熄屏卡片都看得到边。
8. `StatusScreenView.BuildColumn` 加了两个带默认值的参数，三处调用（状态屏两处、全屏提醒一处）照编。
9. 截图自检（`--ui-snapshots` 里状态屏、选状态面板、全屏提醒那几张）和 mac 的 `status-screen-*`、`reminders-*` 并排看一遍。

#### 手测草稿（编号由主会话在 3274–3289 里排；写法照 HANDTEST.md）

##### 提醒的全屏、状态屏的面板对齐 mac（PLAN-v45 §7）

1. 设一条「全屏、20 秒」的提醒到点 → 底板中间：表情、标题、说明、「14:30 · 20 秒后自己收起」；下面一排：灰字「稍后」、三颗半透明白胶囊「5 分钟」「15 分钟」「1 小时」、隔开一截、强调色胶囊「知道了」，五样一样高；头 1 秒按钮看不见、点那个位置没反应，1 秒后很快淡出来。
2. 指针停在「5 分钟」上 → 底色不变；按下 → 变亮一点、缩一点，松开回原样；点了 → 全屏收起、5 分钟后再响。
3. 一条「进入状态屏」的提醒，状态屏功能关着（或进不去）→ 退成全屏，橙字在倒数那行下面、按钮上面。
4. 讲述人开着到点 → 念「标题，说明。回车表示知道了」；Tab 到「5 分钟」念「稍后 5 分钟」；到「知道了」念「知道了」并提示「回车或 Esc 也是知道了」。
5. 很长的标题和说明、窄屏（1366 宽）→ 底板不超过屏宽八成，标题两行后截掉。
6. 「边框」的提醒到点 → 四边亮着呼吸；Win + L 锁屏、过一会儿解锁 → 锁着时边框收着，解锁后照现在的屏再亮，提示照旧挂着。
7. 按状态屏的快捷键叫出选状态的面板（自带三个状态）→ 面板宽是三张卡片那么宽、卡片之间横着比竖着窄；卡片下面的「1 清洁屏幕」居中、灰字，选中那张的字是黑 / 白的主文字色。
8. 选中圈只围着画面（不围下面那行字），圈和画面一起放大一点；指针停在没选中的卡片上整格（连那行字）铺一层淡底，停在选中的那张上不铺。
9. 底栏左边「选择 [←→]  直接进入 [1–3]  取消 [Esc]」三组、灰字带键帽，右边「进入 [↩]」；左右两头和卡片的选中圈对齐。
10. 在第三张按 → → 回到第一张；在第一张按 ← → 到最后一张。加到 7 个状态：第 4 张按 ↓ → 落到第 7 张；第 6 张按 ↓ 不动；第 5 张按 ↑ → 第 1 张。只有 1 个状态时面板仍是两格宽、底栏写「直接进入 [1]」。
11. 设置 › 状态屏 里点开「请勿触碰」（透出）→ 预览是浅蓝到浅紫的壁纸、两扇有几行「字」的白窗、整屏压暗、中间深色底板，小字「14:02 开始 · 已 1 分 23 秒」；「不遮屏」→ 不压暗、顶上一枚胶囊；「熄屏」→ 纯黑，深色外观下也看得到一圈细边。
12. 状态屏（告示 / 透出）进去后碰一下键盘 → 底部退出提示：环的轨道是很淡的灰，环和「按住」之间比字之间稍宽；系统高对比度主题打开时，说明和小字是白的（不再灰）。
13. 透出样式、很长的说明 → 底板连内边距不超过屏宽八成。

### 8.3 主界面、顶部胶囊、App 快捷键面板

worktree `kitty-win-v38-misc`（分支 `claude/win-v38-misc`），**没编译、没跑单测、没提交**。mac 以 `refs/heads/macos` 的代码为准：
`Shell/HomePanel.swift`、`Shell/HomeDetail.swift`、`Shell/IslandView.swift`（capsule 那一支）、`Shell/Island.swift`、`Shell/IslandActivity.swift`、
`Shell/IslandMedia.swift`、`AppShortcuts/AppShortcutsView.swift`、`mac-whisker/app-shortcuts.md`。

#### 改了的文件

| 文件 | 改了什么 |
|---|---|
| `windows/KittyTools.Core/HomeLayout.cs` | 格子 92 × 76（原 104 × 78）、面板 488；`SecondLine` `KeyLine` `MinTitleScale` `NewDotRoom` `TitleIndent`；`TitleRoom` `FitsOneLine` `TileHeightFor` `RowHeight` `Chunks` `Lists`；`TileOrigin` 多返回这一行的高、`Height` 收 `tileHeight`、按行算没快捷键的矮一截；`NoteHeight` 26；`Unlisted` 去掉 recordPause、noteDeck |
| `windows/KittyTools.Core/HomeDetail.cs` | IP 那一页一行 42（原 44） |
| `windows/KittyTools.Core/NoticeRules.cs` | 新 `RowRoom`（mac `Island.rowRoom`）和 `RowMaxWidth` `RowDetailMax` `RowDetailMin` |
| `windows/KittyTools.Core/AppShortcutsLayout.cs` | 行 22、顶上 46、主键格 18、空的 380 × 210、最窄 440、栏最窄 210（最宽照旧 320，见下） |
| `windows/KittyTools/Shell/HomePanel.cs` | 格子、名字缩放 / 折两行、快捷键小字行、没快捷键的行矮、节标题 16、高亮 8 圆角跟行高、按下 0.97、底栏「退出 Ctrl+Q」和 Ctrl+Q、底栏间距；`PressScale` 改成 internal 给胶囊用 |
| `windows/KittyTools/Shell/HomePanel.Detail.cs` | 返回钮 22、行的选中底 8 圆角 |
| `windows/KittyTools/Shell/HomeTiles.cs` | 「暂停 / 继续录制」录着时列、跟着暂停换名字；「屏幕边缘的便签」放回 |
| `windows/KittyTools/Shell/Notice.cs` | 顶部胶囊照 mac 没刘海的屏那颗岛改（见下）；挂着的提醒的按钮（两种样式都改） |
| `windows/KittyTools/Shell/NoticeActivities.cs` | `CapsuleActivity.Emoji`、胶囊左边画表情；活动卡片前导换圆底；第一行改 Grid 后「下一个」的列；正在播放卡片 360 宽、内边距、间距、字色 |
| `windows/KittyTools/AppShortcuts/AppShortcutsWindow.cs` | 入场整块 `Motion.Entrance(_root)`（淡入 + 下落 6，原来只淡入各栏）、组名的上边距跟新行高 |
| 单测 | `HomeLayoutTests`（TileOrigin 三元组、新加 `RowsWithoutKeysAreShorter` `LongNamesWrapTheWholePanel`，格子带快捷键）、`PlanV29HomeTests`（没快捷键那一行、Unlisted 和 `Lists`、noteDeck 在）、`CapsuleActivityTests.IslandRowFits` |

`NowPlayingHost.cs`、`CapsuleActivity.cs`（Core）、`HomeDetail` 的逻辑没动。

#### 逐项：mac / Windows 原来 / 现在

##### 主界面

| 项 | mac | Windows 原来 | 现在 |
|---|---|---|---|
| 格子 | 92 × 76，面板 488 | 104 × 78，面板 548 | **改**：92 × 76、488（HomeLayout） |
| 名字 | 11 号，放不下 `minimumScaleFactor(0.85)`；有一格一行放不下（英文）整块面板的格子高一行（13）、名字折两行居中、顶对齐 | 12 号一行、放不下省略号 | **改**：12 号（刻度），一行时套 `Viewbox(DownOnly)` 先缩、最多 0.85、再放不下截断；有一格缩到 0.85 还放不下 → 整块面板高 16、名字两行居中顶对齐（`FitsOneLine` 量 12 号字宽 × 0.85 比；mac 按原大小比——Windows 字大一号，原样比的话「划词翻译并替换」带「新」点、「显示 App 快捷键」会让整块中文面板变高） |
| 快捷键小字 | 10 号圆体 tertiary，13 高 + 上 1；一行里一格都没有快捷键时不留这一行（V4） | 11 号、高 15、每行都留 | **改**：11 号（键帽刻度）、行高定死 13 + 上 1、截断；没快捷键的行矮 14（`RowHeight`），高亮跟着这一行的高 |
| 节标题 | 左 6（+ 内缩 10 = 16） | 左 10（20） | **改** |
| 选中高亮 / 格子圆角 | card 10（和面板 16 同心） | 4 | **改**：8（刻度的 card；窗口 8 圆角、内缩 10） |
| 按下 | 缩到 0.97，底不换 | 换成选中底 | **改**：PressScale 0.97，按下的底同悬停 |
| 「N 个功能关着」那一行 | 高 26、11 号 | 28、12 号 | **改**高 26；字照刻度 12 |
| 底栏 | 「设置 ⌘,」「退出 ⌘Q」，间距 12，键帽离右边 16 | 「退出」没键帽、按钮内边距 6 间距 12 | **改**：「退出 Ctrl+Q」+ 面板里 Ctrl+Q 退出；按钮内边距 4、间距 4、右 12（同 PanelFooter.AddVerb，字隔 12、键帽离右边 16） |
| 暂停 / 继续录制、屏幕边缘的便签两格 | 有（暂停 / 继续只在录着时） | 没有（MAC-DIFF 第 7 批「原来就没有」） | **改**：放回，`HomeLayout.Lists`；名字录着时跟着暂停换「暂停录制 / 继续录制」 |
| 端口 / IP 页 | 返回钮 22；行选中 card 圆角、一块高亮在行间滑；IP 行 42；端口行 62（多一行项目目录） | 26；4 圆角、每行自己换底；44；52 | **改**返回钮、圆角、IP 行高；端口行 52 照旧（做不到：没有项目目录那一行）；行间滑的高亮**没做**（见「没做」） |
| 入口位置、入场 | 挂在菜单栏图标下、往下落 | 贴着任务栏、靠通知区、从任务栏那边滑进来 | 照旧（做不到，见 MAC-DIFF 去留） |
| 单色图标 | 2026-12-08 去掉了（「图标一律是家族色的色块」） | 设置里还有「图标样式：单色」 | **没改**：那一行在设置页（块 6 的文件）；块 6 删掉那一行时，顺手把 `HomeArrangement.Mono`、`HomeLayout.MonoStyle`、HomePanel 里 `_arrangement.Mono` 一起删 |

##### 顶部胶囊（提示在屏幕顶部时；对的是 mac 没刘海的屏上那颗岛）

| 项 | mac | Windows 原来 | 现在（Notice.cs） |
|---|---|---|---|
| 底 | black 0.92 + white 0.12 发丝线 | 纯黑 + white 0.14 | **改** |
| 位置 | 菜单栏下 10（窗口 8 + 画布 2） | 工作区下 8 | **改** 10 |
| 一行 | 高 36、左右 18、最窄 120；前导 22 + 间距 10；**标题和详情同一行**（详情 white 0.55、最宽 280，放不下按 rowRoom 压详情到 120、再截标题） | 高 46、左 16 右 12；标题上、详情下一行小字；标题 / 详情 230 / 400 | **改**：36、18、最窄 120、间距 10；详情和标题同一行同字号（Body）；`NoticeRules.RowRoom` 照 mac 算（量字宽在 App 里）；字色 white 0.95 / 0.55 |
| 前导 | 语气色圆底 + 白符号（信息是强调色底、符号用强调色上的颜色；活动是自己的颜色底） | 上了色的 16 号符号，没有底 | **改**：20 的圆（22 的框）；符号用 WinUI InfoBar 那一组圆底符号（资源键 `InfoBarInformationalIconGlyph` / `InfoBarWarningIconGlyph`，取不到退回原来的符号 11 号）；活动卡片的底是活动的颜色 |
| 按钮 | 胶囊：12 semibold、左右 10 上下 4；主按钮白 0.92 底黑字在最右，其余 white 0.16；按下 0.96、没有悬停底 | 系统按钮 + AccentButtonStyle | **改**（`IslandButton`） |
| × | 20 的圆钮 white 0.16、9 号 white 0.8 | 28 透明钮 10 号 | **改** |
| 展开的卡片 | 圆角 18；按钮和 × 靠右上角（Spacer）；完整详情左 32、下 12 | 圆角 20；第一行是 StackPanel，卡片比这一行宽时按钮挨着标题、× 不在角上；详情左 28 下 10 | **改**：18；第一行换成 Grid（前导 / 字占剩下的宽 / 按钮 / 「下一个」/ ×），列间距改各自的外边距；详情 32 / 12 |
| 出现 / 收起 | 从 0.6 放大 + 淡入（顶边正中不动）；收起缩到 0.6 淡掉 | 往下落 8 淡入；往上退 8 淡出 | **改**：`Motion.Emerge` 0.6 → 1（island 的时长、三次缓出）；收起 0.14 s 缓入缩到 0.6 + 淡出；关了动画效果只淡 |
| 挂着的提醒（协调方第 1 条） | 一弹出来「稍后」和最右边的主按钮「知道了」并排露着，没有 ×；停上去只往下长出完整说明，第一行不挪、卡片不变宽（只按第一行定宽） | 收着只露「知道了」，悬停才出「稍后」和 × | **改**，**两种样式都改**（ApplyLayout 的 pinned、Place 里挂着的按第一行定宽、在这个宽里折说明，HoverStart 不再淡入按钮和 ×；行里的详情展开时原地透明、位置留着） |
| 活动胶囊左边（协调方第 2 条） | 设了图标的提醒画它的表情（静止一帧、15） | 一律闹钟 | **能画了、还差一行**：`CapsuleActivity.Emoji`（新 init 属性），胶囊左边用 `StatusEmoji.Still(id, 15, dark: true)`；**`Reminders/ReminderCenter.Countdown.cs` 不归我**，请提醒那个会话在 `new CapsuleActivity(...)` 里加 `Emoji = reminder.Symbol.Length > 0 ? reminder.Symbol : null,`（mac ReminderCenter.updateCountdown 同样只在左耳画，卡片前导照旧闹钟） |
| 正在播放卡片 | 360 宽、左右 20 上 12 下 14、三段间距 12；歌名 white 0.95、第二行 0.55 | 320、14/12/10、间距 8；第二行 0.70 | **改**（封面、跑马灯、音量、收藏这些 MAC-DIFF 里早写了的不动） |
| 阴影 | 开着时 black 0.45 / 模糊 14 / 往下 6 | 没有 | **没做**（见「没做」） |
| 底部样式 | — | 浅 / 深色卡片、46 高、标题下一行详情 | 照旧，**待拍板**（见下） |

##### App 快捷键面板

| 项 | mac | Windows 原来 | 现在 |
|---|---|---|---|
| 行高 / 顶上一行 / 主键格 / 空的大小 / 最窄 | 22 / 46 / 18 / 380 × 210 / 440 | 24 / 48 / 20 / 400 × 220 / 460 | **改**（Core 常量，单测按常量写的，不用改） |
| 栏宽 | 210…300 | 220…320 | 最窄**改** 210；最宽**留** 320：Windows 的快捷键写成「Ctrl+Shift+」（键上印的是字），比 ⌃⇧ 符号宽得多，夹到 300 长标题全被截 |
| 入场 | OverlayPanel：整块淡入 + 内容下落 6 | 只有各栏淡入，顶上一行直接出来 | **改**：`Motion.Entrance(_root)`，各栏照旧不依次浮现（今天 R247 那条没动） |
| 按住别的修饰键时淡 | 0.12 s easeOut 淡到 0.35 | 直接换透明度 | **没做**（XAML Opacity 和合成层透明度会相乘，要把行的初始透明度也换成合成层的，留给核验后一起改） |

#### 新加的界面字

没有新的字。主界面「暂停录制」「继续录制」是表里已有的（`L10nTable.Mac.cs`：Pause Recording / Resume Recording）；底栏的「Ctrl+Q」是键名不翻。

#### MAC-DIFF 里这三块的去留（MAC-DIFF 本身没改，请主会话照这里改）

「其他窗口 › 主界面」那几条：
- 从托盘打开贴着任务栏、靠通知区那一侧、从任务栏那边滑进来 → **留，做不到**：常驻入口在任务栏（没有菜单栏），mac「挂在菜单栏图标下面、往下落」在 Windows 上对应的就是贴着托盘图标、从任务栏那边出来。
- 格子宽 104 → **删**，改成：「名字 12 号（mac 11，PLAN-v7 §2 刻度最小 12，这是全 App 的刻度、单改主界面会和别的面板不一致——要改得整张表一起改）；放不下同 mac 先缩到 0.85，因为字大一号，中文七八个字会缩一点；整块折两行按『缩到 0.85 还放不下』判断（mac 按原大小）」。快捷键小字 11 号（mac 10 号圆体）同理。
- 底栏「退出」没有键帽 → **删**（现在 Ctrl+Q）。
- 托盘菜单、启动器里没有划词翻译 → 不归这三块，照旧（做不到：点托盘、开启动器时原来的程序已经不在前台）。
- 常驻入口是托盘 → **留，做不到**。
- 「刘海岛默认在底部」→ 见下「待拍板」。

「PLAN-v29 第 7 批」：
- 主界面没有「暂停 / 继续录制」「屏幕边缘的便签」两格 → **删**（放回了）。
- 主界面改高没有高度动画 → **留，做不到**（DWM 画的外框跟不上逐帧改尺寸，同「挤压弹开」那条）。
- 端口页没有项目目录 → **留，做不到**（读别的进程的工作目录要读 PEB）；行因此 52（mac 62）。
- 端口页「结束」是 Delete → **留**：Windows 没有 ⌘，⌘⌫ 对应的就是 Delete。
- 「添加命令…」四组子菜单、Ctrl+K 图标 → 不归这三块（设置、启动器）。脚本命令格子一律代码符号 → **留，做不到**（脚本头部写的是 SF 符号名，Windows 画不了）。
- 新加一条：**格子的高亮是 8 圆角**（mac card 10，刻度里 card 是 8）。

「顶部胶囊的活动（PLAN-v34）」：
- 收成一颗矮胶囊、不是两只耳朵 → **留，做不到**：没有刘海，也没有菜单栏；mac 0.11.0 在没刘海的主显示器上画出来的刘海占的是菜单栏那一条，Windows 屏幕顶边是程序自己的标题栏 / 标签页，画上去会挡住最大化窗口的标题栏。
- 卡片间换着看靠滚轮 / 「下一个」、轮完回到第一个 → **留**：mac 两指下滑、轮完到「那一张」，Windows 没有「那一张」（见没做）。
- 录制、提醒倒数两个开关 → Windows 多的，留。
- 一律不进截图录屏 → **留，做不到**（WDA 只有一个开关）。放在指针那块屏 → **留，做不到**（没有刘海屏可认）。
- 右边数字不滚、不等宽 → **留**（WinUI TextBlock 没有等宽数字开关；滚字没做）。
- 正在播放缺的那些（换歌垂下的歌名、±15 秒、随机循环、收藏、没封面画音符）→ 照旧留。
- 新加几条：**警告也是圆底**（mac 三角底：Segoe 没有实心三角底的符号，用 InfoBar 那组圆底符号，警告和出错同一个「!」靠颜色分）；**展开时没有阴影**（见没做）；**内容进出没有模糊**（mac blur 8 → 0：WinUI 要每块一张离屏表面 + 效果画刷）；**详情在尾巴截断**（mac 中间截断：TextBlock 只有尾部省略）；收起用 0.14 s 缓入（mac retract 弹簧）。
- 挂着的提醒那条原文「不自己收，等点按钮或 ×（× = dismiss）」→ 改成「等点按钮（没有 ×，主按钮『知道了』就是它，同 mac pinnedCard）」（Notice.cs 文件头那句已改）。

「PLAN-v32 的长期例外（App 快捷键）」：按住哪个键、读得到哪些程序、执行、没有权限组、不收「移动与调整大小」、跳过任务栏桌面、读屏用 UIA → 都**留，做不到**（系统机制不同，原文的理由成立）。「面板：快捷键写成 Ctrl+Shift+S」→ **留，做不到**：Windows 键盘上印的是字、没有 ⌃⌥⇧ 符号（AGENTS「快捷键」那条）。新加一条：**栏最宽 320（mac 300）**，理由同上。

#### 待拍板（替用户定不了的）

1. **提示默认在底部**：0.1.0 用户定过「不学 mac 的刘海岛，用 Windows 自己的样子」；12-11 的新规矩下「Windows 习惯」不再是理由。建议二选一：新装默认「屏幕顶部」（老用户不动），或者底部样式也换成岛的样子（黑底、36 高、同一行详情、胶囊按钮，只是位置在任务栏上方）。没动。
2. **主界面字号 12 vs mac 11**：刻度（PLAN-v7 §2）的事，要改就整张表一起改。

#### 没做

- 顶部胶囊展开时的**阴影**：要 `LayerVisual` + `DropShadow` 包住卡片的形状（仓库里没有这种写法，没法编译验证），舞台左右只留 8、模糊 14 会被窗口切掉，得一起把舞台放宽。
- 端口 / IP 页**选中的高亮在行间滑**（mac 5b C1）：现在每选一次整页重画，没有上一块高亮可滑，要把行和高亮拆开、只挪高亮。
- App 快捷键按住别的修饰键时 0.12 s 的淡变（见上表）。
- mac 用快捷键「打开刘海岛」在没刘海的屏上也叫得出「那一张」（快捷动作 + 最近的提示）：是功能，不在这次样式对齐里。
- `PressScale` 现在三处同一段（ReminderScreen、HomePanel，Notice 借 HomePanel 的），该挪进 `Motion`（不归这一块的文件）。
- mac Home.unlisted 里的「粘贴下一条」：Windows 还没有这个动作，等块 2 加了再放进 `Unlisted`（mac：排着队时右键菜单最上面就是它，主界面不放）。

#### Windows 编译后先核对的

1. `HomeLayout.TileOrigin` 改成返回三元组 `(X, Y, Height)`；`HomeLayout.Height` 多一个 `tileHeight` 参数——别处（设置页的主界面预览）要是也调了这两个，跟着改（我 grep 只有 HomePanel）。
2. 主界面名字的 `Viewbox`（`StretchDirection.DownOnly`、`MaxWidth = room`、`Height = 16`）里 TextBlock 的 `MaxWidth = room / 0.85` + 省略号：中文七个字是不是缩一点、英文长名字是不是整块高一行折两行；`_measure` 这个没进可视树的 TextBlock 量得出宽（量不出是 0 = 不折，同 AppShortcutsWindow 的退路）。
3. 快捷键小字 `LineHeight = 13 + BlockLineHeight + Height 13`：11 号字下沿有没有被切。
4. Notice.cs 第一行从 StackPanel 换成 Grid：收着时卡片宽 = 这一行的自然宽（Grid 的星号列量的时候按内容，排的时候才撑满）；展开的卡片比第一行宽时按钮和 × 靠右上角；底部样式的间距和原来一样（图标后 12、按钮前 18、× 前 12）。
5. InfoBar 的两个资源键 `InfoBarInformationalIconGlyph` / `InfoBarWarningIconGlyph` 从 `Application.Current.Resources` 取不取得到（取不到就是原来的 E946 / E7BA 画在圆底上、11 号）；取到时字号 20 正好压在 20 的圆里。
6. `PlateSymbol` 里 `Application.Current?.Resources.TryGetValue(key, out var value) == true && value is string glyph`（C# 10 的明确赋值，同 Theme.Style 的写法）。
7. 顶部胶囊出现 `Motion.Emerge(_stage, 0, 0.42, 0, 0.6f, 卡片顶边正中)`、收起缩到 0.6：再出现时先 `Scale = One`（关了动画效果时也放回原大）；连着来两条提示、收起动画半路来新提示不留在 0.6。
8. 挂着的提醒：收着两个按钮都在、没有 ×；停上去卡片不变宽、第一行不挪、说明在这个宽里折行、高度量对（`Measure(width, ∞)`）。
9. `CapsuleActivity.Emoji` 是新 init 属性，现有的 `new CapsuleActivity(...)`（UiSnapshotProbe、NoticeScreenProbe、NowPlayingHost、ReminderCenter.Countdown）不用改也编得过。
10. 主界面 Ctrl+Q：在主界面里按退出；端口页里按也退出（mac 端口页 ⌘Q 同样是 App 的退出）。
11. 单测：`HomeLayoutTests`、`PlanV29HomeTests`、`CapsuleActivityTests.IslandRowFits`、`AppShortcutsTests`（按常量写的）。

#### 手测草稿（编号主会话收齐时定，暂写 H1–H13）

#### PLAN-v45 块 7：主界面、顶部胶囊、App 快捷键对齐 mac（H1–H13）

（审查方在 Mac 上照 mac 0.11.0 的代码改的，没编译。截图自检：`--ui-snapshots` 出 `home-*`、`island-*`、`app-shortcuts-*`，和 `windows-shots/mac-reference/` 里同名的并排看。）

H1. **主界面的大小**：托盘左键打开 → 面板宽 488（原来 548），一行 5 格、格子窄了；中文名字都在一行（「划词翻译并替换」可能比别的小一点点），没有省略号。
H2. **英文界面**：设置 › 通用 › 语言选 English、重开 → 主界面所有格子一样高、比中文高一行，「Screenshot Translate」这类长名字折成两行居中，快捷键那行小字在同一高度。
H3. **没快捷键的那一行矮一截**：把截图那一节里某一行的快捷键都清掉（或者看插件那一节）→ 那一行比别的行矮，键盘 ↑↓ 选到那一行时灰色高亮也跟着矮。
H4. **节标题和高亮**：节标题左边和底栏「更新到」「设置」那条线对齐（离面板左边 16）；方向键选格子，高亮是 8 圆角；鼠标按住一格不放 → 格子缩一点，松开回来。
H5. **底栏**：右边「设置 Ctrl+,」「退出 Ctrl+Q」两个字隔得和剪贴板面板底栏一样；在主界面里按 Ctrl+Q → 退出（有下好的更新先装）；Ctrl+Shift+Q 不退。
H6. **两格放回来了**：便签开着 → 主界面「便签」那一节有「屏幕边缘的便签」，点了叫出屏幕边缘那叠；开始录屏 → 截图与录制那一节多一格「暂停录制」，点了暂停、名字变「继续录制」；停止录屏后这一格没了；设置 › 通用 › 主界面 里这两格都列着、能藏。
H7. **端口 / IP 页**：主界面放上「查看端口占用」「IP 地址」，点开 → 左上「‹」小一点；选中一行是 8 圆角的灰底；IP 那一页一行稍矮。
H8. **顶部胶囊的样子**：设置 › 通用「提示显示在：屏幕顶部」→ 复制一段字：胶囊离屏幕顶边（任务栏在顶上时离任务栏）约 10，高 36，左边一个强调色的圆、上面白（或深色）的 i，标题和详情在同一行、详情是灰的；胶囊从小放大出来，收起时缩回去淡掉。出错（比如断网翻译）是红圆白「!」，警告橙圆。
H9. **按钮和 ×**：截一张图保存（带「在资源管理器中显示」的那条）→ 胶囊上的按钮是半透明白底的胶囊，不是系统按钮；停上去展开 → 主按钮白底黑字在最右，右上角一个小圆 ×；完整说明在下面，卡片宽的时候按钮和 × 还在右上角，不挤在标题旁边。很长的英文标题加详情时整行不超出、标题截短。
H10. **挂着的提醒**（顶部、底部各走一遍）：建一条 1 分钟后的提醒（轻提醒）→ 到点那条一出来就并排露着「稍后 N 分钟」和最右边的「知道了」，没有 ×；指针停上去只往下长出完整说明，标题、两个按钮一点不挪、卡片不变宽；点「知道了」收掉；闹钟照旧晃两下。
H11. **提醒倒数的表情**（要提醒那边加上 `Emoji` 那一行后）：给一条一次性提醒挑一个表情、设在半小时后 → 顶部胶囊左边是那个表情（不动），没挑表情的是闹钟；点开卡片，卡片左边照旧是强调色圆底上的闹钟。
H12. **正在播放的卡片**：放歌、点胶囊展开 → 卡片比原来宽一点（360）、四周留得多一点，歌名白、第二行灰；录屏计时的卡片左边是红圆白录制记号。
H13. **App 快捷键面板**：按住 Ctrl 弹出 → 整块（连顶上一行）淡入、往下落一点，行距比原来紧一点（22）；没有能读的菜单的程序 → 中间那句话那块小一点；栏宽照旧按最长一行量。

## 9. 独立复查之后的修补（2026-12-11 晚）

复查给了 A 21 条、B 5 条、C 53 条（「不跟」逐条下结论，站不住 33）、另 14 条；主会话的决定见 §8 开头和下面。**都没编译、没跑单测**（这台 Mac 没有 .NET）。
子任务的逐条报告（文件:行、编译后先核对、要上机看的、手测草稿全文）在共享笔记夹 `side-session-notes/local_f4b36c6b…/block7-review-{explorer,notes,capsule,misc,reminders}.md`。

提交：`0fcf7df0`（A1）、`ca550875`（外部推送认发送方）、`e8c0d35a`（资源管理器右键）、`5322e120`（顶部胶囊、外部推送的提示）、
`ba01a991`（更新、崩溃提示、保持唤醒、主界面、快捷键面板）、`5cc30a6c`（提醒「开会、通话时」、状态屏，连同共用件）、`fdf1c56b`（便签），PLAN 这一节随最后一个提交。

### 9.1 逐条结论

**A（21 条，全做了）**

| # | 怎么改的 | 提交 |
|---|---|---|
| A1 高危 | `Program.Main` 第一步看参数里有没有 `--link`（不管位置、大小写），有就只走 `Link`：参数必须正好「--link 网址」两个（Core `PublicLinkRules.LinkArgument`），别的开关一律不看；单测 `LinkLaunchTakesExactlyTwoArguments` 锁住引号注入的拆法 | 0fcf7df0 |
| A2 | explorer.exe、rundll32.exe 进中转名单；发送方在 Windows 目录里的 openUrl 只开 https / http（`NotifyLink.Opens` 的 windowsDirectory） | ca550875 |
| A3 | `NoticeHost.ShowAsk`：两个按钮一开始并排露着、没有 × | 5322e120 |
| A4 | 「Kitty Tools ›」根键写收进去的项 OR 起来的 AppliesTo（全是只选一张才出的写 Single） | e8c0d35a |
| A5 | `ImageCodec.AnyToPngAsync(upright: true)` 按 EXIF 转正；翻译 / 钉图 / 拷贝图中文字都走它（要上机核） | e8c0d35a |
| A6 | 一行 / 胶囊 islandGrow（0.42 / 0.12）、展开 islandBloom（0.38 / 0.39） | 5322e120 |
| A7 | `ShowOutside` 返回出没出来，出来了才响 | 5322e120 |
| A8 | 浏览器发来的在 `Program.Link` 里直接退出 | 0fcf7df0 |
| A9 | 浏览器另认 RegisteredApplications 里登记了 http / https 的全部程序 | ca550875 |
| A10 | 崩溃提示等 `NoticeHost.HoldsAny`（外来的带按钮的也等） | ba01a991 |
| A11–A16 | 勾上的卡片立正；多选时工具栏不变、底部浮整批胶囊；工具栏三组；删除类图标禁用时灰；浮动便签固定钮提示带后半句；快速记一条发丝线通栏 | fdf1c56b |
| A17 | `ExplorerMenuRules.PinFrame`：让开已有钉图、错开 24 × 缩放 | e8c0d35a |
| A18 | 自己点检查更新：带「更新」、后半句「已发布」、跳过的说怎么取消；关于页补「取消跳过」 | ba01a991 |
| A19 | 保持唤醒命中的进程 `ProcessIdToSessionId` 比本会话 | ba01a991 |
| A20 | 岛上按钮按下缩 0.96 淡 0.8，点胶囊整座缩一下再弹 | 5322e120 |
| A21 | 照 mac d59f21eb 删主界面单色图标（设置行、属性、搜索、同步 C 组 −1） | ba01a991 |

**B（5 条）**：B1 编辑卡拆三层（阴影和 z 在垫底的纸上，入场只动编辑区的合成层；全仓库 grep 过只有这一处混用）`fdf1c56b`；B2 快捷键面板看外面点击的钩子等头一帧画完再挂、按住时先在藏着的窗口里排好 `ba01a991`；
B3 没按钮的外来提示不再多宽 10 `5322e120`；B4 方框自己画了、不再读 BaselineOffset，不用核了 `fdf1c56b`；B5 行为同 mac 不改，手测 3263 加了全屏反作弊游戏那一句。

**C（53 条）**：站不住的 33 条都改了，状态在 §7 各行写成「复查补上」（§7.5「停上去自动展开」的开关和同步是用户点头后接上的，`9de689a9` 之后那个提交）。
站得住的 20 条照旧不跟（§7.1 #14 #60 #65；§7.2 #17 #55 #91 #102 #117；§7.3 1.2 日程 5 条、1.1 新开的程序 5 秒看一次那一半；§7.4 鼓的是色条；以及表里原来就写清的几条）。
§7.3 1.2「后台那句」改成不适用（Windows 的提醒是功能、不是插件，没有插件卡片那一句）。

**另外 14 条**

| 条 | 结论 |
|---|---|
| §2.5 收着只露「允许」 | 改了（A3） |
| §2.4 来源写在说明第一行 | 改了：单独一行 + 细线，提示前面画来源图标、语气做角标 |
| §8.1 工具栏在标题栏下一行 | 改了：ExtendsContentIntoTitleBar + SetTitleBar，给系统三个钮让位（要上机核拖动区） |
| §8.1 分段选中强调色底 | 改了：中性的浅色凸起 |
| §8.1 打开的便签和预览卡不淡 | **做不到**：要淡窗口就得透明，透明窗口没有 DWM 的阴影、自己画的阴影那圈要么接鼠标要么被裁，分层窗口调透明度在 WinUI 上会闪；留了阴影 |
| §8.1 引用竖线 / 代码块圆角底 / 图片把手 | 改了：正文上下各叠一层画（`NoteEditor.Decor.cs`），把手能拖改宽、松手才换 |
| §8.1 0.97 / 1.02 | 改了（主会话定） |
| §8.2 不遮屏胶囊没有举手符号 | 改了：照 hand.raised.fill 画的路径 |
| §8.2「没做」7 条 | 做了 6 条；表情素材 256 / 24 没换（量了：自带 29 个 13 → 64 MB、每张图集显存 4–5 → 21 MB，表情包也得重出重发，等用户定） |
| §8.3 端口页没项目目录 | 改了：读 PEB 的 CurrentDirectory，行高 62；选中高亮在行间滑也做了 |
| §8.3 详情只在尾巴截断 | 改了：收着那一行中间截断 |
| §8.3 收起 0.14 s 缓入 | 改了：retract 弹簧 |
| §8.3 展开时没阴影、内容进出没模糊 | 阴影做了（LayerVisual + DropShadow，舞台放宽 24）；模糊**没做**（每次换内容要把内容抓成表面再套 Win2D 模糊，抓的那帧不同步会闪、做坏了提示全空白，Mac 上验不了） |
| §8.3 主界面字号、提示默认位置 | 字号是 PLAN-v7 换算，不算不对齐；提示默认位置用户定了改成顶部（§2 第 13 条） |

主会话另加的几件：开会、通话时那一档照 mac 做了（`5cc30a6c`，§1 第 4 行）；外部推送签名者认发行商、全屏 / D3D / 演示模式不问不弹、一声最多 5 秒（`ca550875`）。

### 9.2 共用件和同步键

- 同步：**Shared +4**（remindersDuringFocus、remindersDuringCalls、islandHoverExpands、islandHoverDelay → 134），**C 组 −1**（HomeIconStyle → 26）。`SettingsSyncTests` 跟着改了。
- `App/Settings.cs` 新属性：`FinderRecentFolders`（这台电脑自己的，不导出不同步）、`RemindersDuringFocus` / `RemindersDuringCalls`、`IslandHoverExpands` / `IslandHoverDelay`（键照 mac，Shared）；`NoticePosition` 默认改成 top，`Version` 5（迁移见 §2 第 13 条）；删 `HomeIconStyle`。
- 碰了别的块的文件（最小改动）：`Screenshot/PinWindow.cs`（块 4：只读的 `ImageCenter`、`PinHost.Centers`）、`Settings/SettingsWindow.cs`（块 6：关于页「取消跳过」）、
  `Settings/SettingsWindow.Home.cs`（块 6：删单色那一行）、`Shell/Ui/KindTile.cs`（删单色重载；`Geometry` 改 internal）、`Shell/Ui/TickerText.cs`（加可选字重）、
  `Reminders/ReminderSound.cs`（`Play` 加可选 `limitSeconds`）、`Shell/Motion.cs`（减弱动态效果时 snap / glide 直接出现）。
- L10n：五个区之间 grep 过没有重复的 key；删掉的都是没人再用的。

### 9.3 编译后先核对（各报告里最要紧的几条，全文见报告）

1. `Program.Link` 的 `is not { } url || … is not { Browser: false } sender` 写法；`PublicLinks.Signer.cs` 的 WinTrust 结构体、`CRYPT_PROVIDER_SGNR` 第 16 字节读证书链（x64 / ARM64）；
   单测 `NotifyLinkTests`（参数、Opens、PublisherKey、IsQuiet）。
2. `NoticeHost.ShowOutside` / `ShowAsk` / `HoldsAny` 新签名，`ShowFor` 删了、`NoticeAction.Tucked` 删了；`LayerVisual` + `DropShadow` 的阴影被不被窗口切成直边。
3. `ExplorerIcons.cs`（Win2D 线程池里画、SaveAsync）、几个新 LibraryImport（CreateFileW、DeviceIoControl、SHGetStockIconInfo）、`ExplorerPreviewBox : Grid`。
4. `RunningProcesses.WorkingDirectory` 读 PEB 的偏移；`KeepAwakeHost` 的 `Process.EnableRaisingEvents` 在 AOT 下零警告；`AppShortcutsWindow.Prepare` 藏着的窗口 `UpdateLayout` 真排好了。
5. `StatusScreenView.BlurGlyphs`（GaussianBlurEffect + 背景画刷）、`ReminderCenter` 的 `RegisterPowerSettingNotification`、`MicrophoneUse` 读 ConsentStore。
6. 便签：标题栏拖动区和工具栏钮能点；`SpringScalarNaturalMotionAnimation.Period` 的含义（摆的快慢）；正文叠层跟滚动的正负号；`GetRect(AllowOffClient)`；透明舞台第一次露面闪不闪。
7. 全量单测：新加 `ReminderCallsTests`、`ExplorerMenuTests` 四个、`StatusScreenTests` 两个、`SpringStateCarriesVelocity`、`TaskBoxGeometryMatchesTheMac`、`PortRowsShowProjectDirectory`；`SettingsSyncTests`、`SettingsIndexTests`、`L10nTests`。

### 9.4 等用户定 / 没做

1. ~~「停在胶囊上自动展开」的开关没接~~ → 用户 2026-12-11 让接上：两个同步键（Shared +2）、设置 › 通用「顶部胶囊」最后两行「停在胶囊上自动展开」「停多久展开 0.3 / 0.6 / 1 秒」（关着时下一行停用）、SettingsIndex 两行。
2. 状态屏动画表情换 256 像素 / 24 帧：**用户没定、先不换**（包 +50 MB、每屏 +16 MB 显存，表情包要重出重发 release）。
3. ~~提示默认位置~~ → 用户定了改成顶部（§2 第 13 条）。
4. 关于页跳过了的版本 mac 只给「取消跳过」「更新内容」，Windows「更新并重新打开」按钮照旧在（没动）。
5. 启动器 `port` 的行也带项目目录（mac 带）这次没做，`RunningProcesses.WorkingDirectory` 能直接复用。
6. HANDTEST 2315、2319、2321 写着主界面「单色图标」，要改（2319 整条作废）。

### 9.5 手测（编号主会话排，暂写 V1 起；外部推送的接在 §4 3235a–d）

- V1 资源管理器：右键 txt，「Kitty Tools ›」里每项前面是分类色方块（拷贝蓝、移动复制橙、压缩棕、自定菜单灰齿轮），第一层同样；关掉「菜单里显示图标」整棵菜单没有图标。
- V2 设置页每一行行首是同色方块，预览也画；把收进去的项只留翻译图中文字和钉到屏幕 → 右键 txt 没有「Kitty Tools ›」，右键 PNG 有。
- V3 右键 zip 第一层没有「压缩为」；预览切到「压缩包」那一行写「压缩包不出」。选 zip + txt 分别右键各试一次，记下有没有。
- V4 「移动到 ›」：桌面、文档、下载、最近选过的、插着的 U 盘、最后「选择文件夹…」；插拔 U 盘一两秒内跟上；VHD、网络盘不列。
- V5 手机竖拍的 JPEG 钉到屏幕是竖的、翻译认得出；OneDrive 仅联机的图说「还没从云盘下载」、没被下载；200% 屏连钉三张错开 48 像素、让开已有的钉图。
- V6 讲述人 Tab 到预览只读「右键菜单预览」一次；设置 › 资源管理器右键 › 高级 那一行上面有「压缩和解压」。
- V7 外部推送问的那条：左边是程序图标（命令行是灰底命令提示符），「不允许」「允许」一出来就并排、没有 ×；30 秒不点自己收。
- V8 外来提示展开：说明下面一条细线，左「来自命令行」、右「不再接收」；body 第四行写「来自「微信」」冒充不了；warning / error 图标右下角挂小圆「!」；没有 openUrl 时不多宽。
- V9 全屏时藏起来开着、全屏视频时推一条带 sound 的 → 不出不响。
- V10 顶部胶囊：按钮按下缩一点淡一点；点录音计时胶囊整座缩一下再展开；触控板两指往上滑收提示 / 挂着的提醒算「知道了」；读数等宽、只滚变的那位；展开有阴影；长路径中间截断；收起是弹簧。
- V11 「上次意外退出了」等着正露着的带按钮的外来提示走了才出；走 GitCode 的机器上按钮是「拷贝崩溃信息」，剪贴板里有全部帧、资源管理器选中记录。
- V12 有新版本时托盘「检查更新」→ 摘要 +「Kitty Tools x 已发布」，带「更新」「跳过这个版本」；跳过后再点 → 「已跳过这个版本，到 设置 › 关于 里能取消跳过」；关于页「取消跳过」管用；托盘「更新到 x」下面一行灰字摘要。
- V13 保持唤醒：关掉名单里的程序 1 秒内说退出了；另一个登录用户开着名单里的程序，这边不保持唤醒。
- V14 主界面设置没有「主界面的图标」；旧导出文件带 HomeIconStyle 导入不报错。
- V15 App 快捷键：菜单很多的程序里按住 Ctrl 到点，面板出来那一下鼠标不卡；开着时点外面能收；按住 Ctrl 再按 Shift，不带 Shift 的行 0.12 s 淡下去。
- V16 端口页：`python -m http.server` 那一行名字下面是它的目录（家目录写 ~）；↑↓ 时高亮在行间滑。
- V17 提醒「开会、通话时」：开着通话软件说话 5 秒内副标题变「现在：正在开会…」；到点只挂在顶部胶囊上、不响，挂断约半分钟后弹出来；选「先不提醒，开完再响」开会时什么都不出；提示在底部时照弹不响；详情「开会、通话时也照常提醒」的那条照常；Kitty 自己录音不算。
- V18 Mac 同步：Windows 选「照常提醒」→ Mac 的「开会、通话时也算专注模式」关掉、专注那一档不变。
- V19 状态屏：没选表情的不遮屏胶囊是白色举手；30 字的标题先缩、缩到一半才截；全屏提醒那行小字粗一档；标题每个字从模糊里浮出来；熄屏（没锁）时边框收起；20 个状态时呼出面板选中那一行露着、↑↓ 跟着滚；不遮屏收着是 40 × 40。
- V20 便签：工具栏在标题栏那一行、能拖窗口；分段选中是浅色凸起；墙上 Ctrl 点两张都立正、底部浮出整批胶囊、工具栏不变；删除钮没选中时灰。
- V21 便签：点墙上一张，一块纸从卡片长到中央；悬停卡片放大 1.02；甩着停下冲过竖直再摆一两下、换向顺；Ctrl+1 / 2 交叉淡变；左栏能拖宽。
- V22 便签：Alt+N 记一条，纸条带标题、摘要、色带、阴影沿弧线飞进药丸；讲述人开着照飞、落下念「已记下，在屏幕边缘的便签里」。
- V23 便签正文：五种任务方框自己画的、点了弹一下；引用左边一条竖线；代码块整块圆角底；点图出把手、拖宽松手生效、Ctrl+Z 回来。
- V24 系统关了动画效果：提示、主界面、翻译浮窗、快捷键面板直接出现（不淡入）。
- V25 提示默认位置：新装（删掉数据目录）→ 第一条提示出在屏幕顶部（黑色胶囊），设置 › 通用「提示显示在」选的是「屏幕顶部」。从旧版本升上来、从没改过位置的 → 也变成顶部（日志 `settings.notice-moved-top`）；
  原来改成顶部的照旧顶部；开着同步时自己改回过「屏幕底部」的 → 照旧底部。再换回底部、重启 → 不会又变回顶部。
- V26 设置 › 通用「顶部胶囊」最后两行：「停在胶囊上自动展开」默认关、「停多久展开」灰着；打开后放歌时停在胶囊左边约 0.3 秒展开成卡片，停在右边播放 / 暂停那一截不展开；
  换成「1 秒」要停一秒；关着时停多久都不展开、只鼓一下。设置里搜「悬停」「自动展开」找得到这两行；和 Mac 同步时这两项跟 mac 刘海岛那两项一起变。
