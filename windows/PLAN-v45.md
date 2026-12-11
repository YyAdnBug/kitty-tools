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
| 4 开会、通话时提醒按专注那一档 | `6e454d02` N6 | 提醒没有「专注模式开着时」那一档（认不出专注模式，PLAN-v30 §2） | **不跟**：「别的程序在用麦克风」单独认得出（WASAPI 捕获端点的会话状态，公开接口），但 Windows 没有可以降到的那一档；要做得先给提醒加「开会、通话时：照常 / 不出声 / 开完再响」，单独立项（§6） | — | — |
| 5 保持唤醒「这些 App 开着时」 | `6e454d02` N7 | 没有 | **照做**：exe 名单，名单不空时每 5 秒拍一次进程快照（Windows 没有进程起停的通知），见 §2 第 8 条 | R242 | 小 |
| 21 访达右键收短，每项三选一，设置页是菜单预览 | `9aa606bc` `d3be0f7b` `a9990d62` | 全收在一个「Kitty Tools」级联里，设置页每项一个开关 | **照做**：每项第一层 / 收进 / 不显示（finderMenuTop<名字>，默认同 mac），第一层一项一个静态动词；设置页「右键 [文件 \| 图片 \| 压缩包 \| 空白处] 时：」+ 预览 + 每项一行；解压后移到回收站挪进「高级」 | R240 | 中 |
| 22 移动 / 复制到列外接盘 | `5647cab4` D1 | 点了直接弹选文件夹框（PLAN-v33 §2 第 8 条） | **不跟**：静态菜单列不出动态的盘；选文件夹框里「此电脑」下面就是 U 盘、移动硬盘（ⓘ 里写了） | — | — |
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

（三份对照的结果写在 §7，做完一份补一份。）

## 2. 替用户定的

**外部推送（R241）**

1. **认发送方 = 起「KittyTools.exe --link 网址」的父进程**（mac：苹果事件的审计令牌）。系统打开网址时，调用 ShellExecute 的那个进程就是父进程；在 `Program.Main`、单实例之前当场认（它可能马上退出）。
   - 父进程已经退出、或者进程号被别人接着用了（它比我们起得晚）：同 mac「发完就退出的」，算**命令行**；
   - 读不了它的位置（受保护的进程）、系统替别人打开网址的中转进程（svchost、RuntimeBroker、sihost、dllhost…，商店应用、系统界面打开网址时）：**认不出，不理**（不当成「Windows 服务主进程」去问一遍）；
   - **浏览器一律不认**：exe 名在表里（Edge、Chrome、Firefox、Brave、Opera、Vivaldi、Arc、WebView2 宿主和国内几家），或者登记在 StartMenuInternet、https 默认打开方式的那个；
   - **控制台程序**（exe 的 PE 头子系统是 3：cmd、PowerShell、python、node、各种命令行工具和 AI 工具的钩子）都算「命令行」一个来源——mac 是「不在 .app 里的」，Windows 没有 .app，按子系统认最接近；
   - 别的按 exe 的完整路径认（`app:<路径>`），名字取文件说明。**不验 Authenticode、不按发行商认**（mac 按团队认）：程序换了带版本号的安装文件夹会当成新来源再问一次（ponytail）。
2. **只在开关开着时登记网址协议**（mac 的 Info.plist 一直登记、App 里不理）：关着时 kittytools:// 系统根本不认，网页连「要打开 Kitty Tools 吗」都问不出来，比 mac 多挡一层；卸载、移除时删。
3. **管道那头要是本 exe**：转给在跑的那个时，收的一边用 GetNamedPipeClientProcessId 核对，别的程序直接往管道里写、冒充来源的不认。挡不住的同 mac：本机已经在跑的程序能伪造父进程（它本来也能在屏幕上画任何东西）。
4. **来源那一行写在说明的最后一行**「来自「X」」，按钮里加「不再接收」：Windows 的提示没有 mac 卡片最下面那一行（和细线），也不画来源的图标（提示前面是语气的符号）。
5. **问「允许 / 不允许」那条收着时只露「允许」**：Windows 的提示收着时只露第一个按钮，停上去才露「不允许」和 ×；30 秒没点 = 这次不允许（同 mac）。
6. **认不出专注模式**（PLAN-v30 §2）：mac 专注模式开着时只记不弹、不问；这里照常弹、照常问。没有「最近的提示」：忙着时排着的过期了就丢掉（mac 记进最近的提示）。
7. **bundleId 字段不认**（Windows 没有 bundle id；字段名发布后不改，同一段脚本两边都能用）；**sound 里自己选的长文件按提醒的上限放**（30 秒，mac 5 秒，ponytail）；例子写成 cmd 的 `start "" "kittytools://…"`，PowerShell 写在说明里。

**保持唤醒（R242）**

8. **按 exe 名认、每 5 秒看一眼**：mac 按 bundle id、KVO 盯正在运行的 App；Windows 没有进程起停的通知（WMI 的进程事件要管理员或轮询），名单不空时每 5 秒拍一次 Toolhelp 快照（一次一两毫秒），空着不拍。
   名单的样子同平滑滚动的停用名单（正在运行的程序 / 浏览 exe…）。导出写成 `keepAwakeWinApps`（mac 存 bundle id，键名分开，同 `appShortcutsWinHoldKey`）。

**资源管理器右键（R240）**

9. **第一层每项是三处 shell 下自己的一个静态动词**，键名「<verb>_a…」（按类型才出的）「<verb>_b…」，「Kitty Tools ▸」是「<verb>_z」：资源管理器按键名排，所以按类型才出的在最前、「Kitty Tools」在最后（同 mac）；Dev 版是 `KittyTools.Dev_…`，两版互不认。0.6.0 之前全收在「<verb>」下面的那种照样删。
10. **选中压缩包时「压缩为」照样出**（mac 不出）：静态菜单按扩展名只能写「只在这些上出」，写不出「这些上不出」；预览也照这个画。**图标是 exe 的图标**（mac 每项一个彩色方块）：静态动词只能指一个图标文件，十个彩色方块要另带一组 .ico；开着「菜单里显示图标」时第一层每项都是 Kitty 的图标。**0.6.0 没发过，不做旧写法的迁移**（mac 的 migrateLegacy：旧的「收进一个子菜单」、移动到复制到共用一个开关）；只和 0.10.x 的 mac 同步时复制到可能多开着一项（ponytail）。

**顶部胶囊（R246）**

11. **展开前先一缩不跟**：mac 展开前那 85 ms 是 easeIn 缩一点再 bloom，Windows 的卡片形状走 Morph 的弹簧关键帧，插一段 easeIn 要另写一套；85 ms 肉眼几乎看不出。停上去鼓开照做。

**更新摘要（R243）**

12. **托盘菜单、启动器底栏不加摘要那一行**（mac 菜单「更新到 x…」下面一行小字）：托盘菜单项一行放不下两行字。提示、关于页照做。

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

**R247 第 4 批修复、App 快捷键面板（`b40d35ad` `77d0b208`），整体对照（§7）**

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
3231. 开着：cmd 里 `start "" "kittytools://notify?title=Build%20done&level=success&sound=1"` → 提示「命令行程序想显示提示」，收着露「允许」，停上去露「不允许」；点「允许」→ 补出那条「Build done」、最后一行「来自命令行程序」，响一声（设置里选的，默认玻璃）。
3232. 再发一条不带 sound 的 → 直接出、不响；10 秒内连发 6 条 → 第 6 条变成「命令行程序发得太频繁，先停 1 分钟」，之后一分钟不出。同一句 3 秒内发两次 → 只出一次。
3233. 设置页「来源」里有「命令行」（开着）；关掉它 → 再发不出；「移除」→ 下次发来时再问。
3234. 一个图形界面程序（比如自己写的测试程序、或者在记事本里写一个 .url 文件双击）发来 → 问的是「「那个程序的名字」想显示提示」；来源里列着名字和 exe 路径。
3235. 在 Edge、Chrome 的地址栏里输 kittytools://notify?title=x、在网页里点这样的链接 → 浏览器问要不要打开 Kitty Tools，打开了也什么都不出（日志 `links.browser-ignored`）。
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
3263. 平滑滚动开着「鼠标上下反向」，把记事本加进「在这些程序里停用」→ 记事本里滚轮不平滑、方向反了；远程桌面（mstsc）在前台 → 同样反向、不平滑。截图框选时滚轮换层的方向和以前一样（不跟着反）。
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
3274–3289 留给 §7 三份对照的手测（主会话并的时候照各自的交接备注排）。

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
  { "type": "fix", "scope": "平滑滚动", "text": "在停用了平滑滚动的程序里（远程桌面、虚拟机、游戏）鼠标照样反向", "textEn": "Reversing the mouse now also works in apps where Smooth Scrolling is off (remote desktop, virtual machines, games)" },
  { "type": "fix", "scope": "App 快捷键", "text": "App 快捷键面板不再半透明地卡在屏上", "textEn": "The App Shortcuts panel no longer gets stuck half-transparent" },
  { "type": "fix", "text": "一批修复：恢复默认不再清掉主界面里放的命令；延时截图倒数中进了状态屏不再开框选；状态屏里屏幕边的滚轮不调音量；框选中同步来的快捷键不当场生效；「上次意外退出了」不再顶掉手上的提示",
    "textEn": "Fixes: Restore Defaults keeps commands you added to Home; a delayed screenshot no longer starts after entering Status Screen; edge scrolling no longer changes volume in Status Screen; synced shortcuts no longer take effect mid-capture; the crash notice no longer replaces a notice you’re using" }
]
```

summary 里可以加一句：「资源管理器右键每项能选放哪，别的程序能把提示推上来」。

## 6. MAC-DIFF 要加 / 要删

**要加（长期例外，写明为什么做不到 / 不跟）**
- 外部推送：认发送方按父进程（Windows 没有审计令牌）；控制台程序都算「命令行」；不按发行商认，换了安装文件夹再问一次；只在开关开着时登记网址；认不出专注模式，专注时照常弹；没有「最近的提示」，忙着时排着的过期就丢；提示前面不画来源图标、来源写在说明最后一行；问的那条收着只露「允许」；bundleId 不认。
- 日程开始时像提醒那样出：不跟（没有「下一个日程」）。
- 开会、通话时提醒降一档：不跟（提醒没有「专注模式开着时」那一档；要做得先给提醒加「开会、通话时」一项，「别的程序在用麦克风」能用 WASAPI 捕获端点的会话状态认）。
- 保持唤醒「这些 App 开着时」按 exe 名、每 5 秒看一次（mac 按 bundle id、系统通知）。
- 资源管理器右键：移动到 / 复制到不列外接盘（选文件夹框里「此电脑」下有）；选中压缩包时「压缩为」照样出；图标是 exe 的图标（mac 每项一个彩色方块）。
- 更新摘要：托盘菜单、启动器底栏不写那一句。
- 顶部胶囊：展开前那一缩不跟；卡片铺满岛宽、来源行细线是刘海屏的事，不适用。
- 快速记一条的纸条：不带字和阴影的纯色小窗；药丸窗口不鼓、鼓的是色条；读屏开着时不飞。任务方框：盖一块同字的小视图弹、☑ 从左往右露出来（mac 自己画方框、描对勾）。便签墙的 swing 是 SpringEase 近似。
- 「上次意外退出了」的按钮不分站（mac 走 GitCode 的人是「拷贝崩溃信息」）。

**要删 / 改**
- 「资源管理器右键」那条开头「经典右键菜单里一个级联「Kitty Tools」」改成「经典右键菜单里，每一项能放第一层、收进级联「Kitty Tools」或不显示（同 mac 0.11.0）」。
- 「顶部胶囊的活动」那条「点了展开（同 mac，停上去不展开）」后面补「停上去两边鼓开一圈（同 mac 0.11.0）」。
- 平滑滚动那条不用改（原来就没写「停用的程序里也不反向」）；设置页的说明已经改成「照样反向」。
- §7 三份对照里改掉的长期例外，照各自的交接备注删。

## 7. 整体对照的结果

（三份子任务做完后补；每份：改了什么、做不到的、MAC-DIFF 的去留、手测。）
