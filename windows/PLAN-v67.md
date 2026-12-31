# Kitty Tools Windows 版：第六十七版方案（PLAN-v62「island」块：屏幕顶上的刘海岛、提示、正在播放、文件暂存、别的程序发来的提示）

2026-12-31。规格 `reference/mac-0.12.1/island.md`，动画和操作的清单 `reference/mac-0.12.1/points/island.txt`（146 行，§7 每行都有着落）。
分支 `claude/win-v62-island-7826e3`，从 `claude/win-v62` 切的。R 号 397–406，手测 4620–4699，临时热键号 996–997 没用上。**全是在 Mac 上写的：没编译、没跑单测、没上机。** 第二轮（独立复查之后）改的写在 §8。

## 1. 逐条对照

| mac（提交） | Windows 原来 | 怎么做 |
|---|---|---|
| 别的程序把一件事挂在刘海两边、带进度（`688ac0c9` `fe43df7b`） | 只有 `notify` 提示 | `kittytools://activity?id=&title=&body=&progress=&state=`。拆网址 Core `NotifyActivity`，账本（多久没更新当它停了、一个来源最多几件、同一件换字）`NotifyActivity.Ledger`；挂、更新、收 `Shell/PublicLinks.Activity.cs`。R397 |
| 带按钮的卡片等你点、批准 Claude Code 的命令（`373be1dc` `9f51efbe`） | 没有 | 旁边一个命令行小工具 `kitty-ask.exe`（`KittyTools.Ask/`），和 App 走命名管道（`PublicLinks.AskPipe.cs`）；问不问、排队、交回去 `PublicLinks.Ask.cs`；卡片 `Shell/NoticeQuestion.cs`；格式和参数 Core `NotifyAsk`、`NotifyAskTool`。R398 |
| 命令行发来的提示能打开 App 自己的链接（`7d451498`） | 只能开网页 | Core `NotifyLink.Opens`：默认打开方式是它自己、或者命令行发的而打开方式装在程序文件夹里；`file:`、我们自己的、系统的协议不行。R397 |
| 打开、收起的节奏换回最早那版，内容在原地亮起来（`91cbfa6e` 起） | 曲线、延迟和 mac 差得多，内容跟着滑 | 形体、内容、阴影、按下全部重做：`Shell/Motion.Island.cs` + `NoticeNotch.cs`；提示换内容、一行 ↔ 卡片都用两套控件轮着来（`NoticeFace.cs`），旧的留在原地淡掉；内容进出带一层模糊（`IslandHazeLayer`、Core `IslandHaze`）。R399 |
| 刘海两边同时露两件事（`9f51efbe`） | 只露最要紧的 | 第二件在左边外面另占 30，右边空着（只有记号的录制）就放右边；`CapsuleActivities.Second / PlaceSecond`、`NoticeMark.cs`。R400 |
| 播放卡片：±15 秒、随机、循环、点封面切过去、没封面画程序图标 | 上一首 / 播放 / 下一首，尺寸也小 | `Shell/NoticeMedia.cs`、`MediaCover.cs`、`NowPlayingApp.cs`。R401 |
| 暂停时进度不闪回、歌词写进歌名不一句弹一次（`762f4418` `8ce1c372`） | 会闪、会一句弹一次 | Core `MediaRules.Track / Stopped`，`NowPlayingHost` 按第几首认。R401 |
| 跳动条跟着声音跳，假动画删掉（`87b488d6` `8ce1c372`） | 三根条循环假动画 | WASAPI 进程回环只听放歌的那个程序，`Shell/NoticeAudio.cs` + `NoticeBars.cs`，算法 Core `IslandBars.cs`。R402 |
| 歌词（`9f51efbe` `c793aa30`） | 没有 | `Shell/NoticeLyrics.cs` 去 lrclib.net 查、Core `IslandLyrics.cs`；卡片两行、垂在刘海下面一句换一句。默认不显示。R403 |
| 显示在「所有显示器」（`87b488d6`） | 只在主显示器 | 每块屏一座副本，能展开的只有一座、跟着指针换屏（`Shell/NoticeEcho.cs`）。R404 |
| 全屏判断（`a632c395` `03707b8a`） | 只看前台那一扇 | 按每块屏从上往下数窗口（`Shell/NoticeFullScreen.cs`、Core `NoticeRules.IsFullScreen`）。R404 |
| 暂存压成一个 ZIP；同名 U 盘分得清（`9f51efbe` `cabaef73`） | 没有；会把别的 U 盘上没有的文件当成删了 | 行尾一颗钮、右键一条；记卷序列号。R405 |
| 拖文件偶尔没反应（`762f4418`） | — | **不跟**：mac 是全局监听拖动粘贴板那一套里漏了一种情况；Windows 靠系统的拖放窗口认，机制不同，读代码没找到同类 |
| 分屏全屏算全屏 | — | **不跟**：Windows 没有「两个窗口拼成一个全屏」，贴靠的窗口都带边框 |
| 同一次低电量不提醒两遍、会议网址跳过录像 / 频道、零长日程（`cabaef73`） | — | **不跟**：Windows 版没有低电量提醒，也没有日程 |
| 音量 / 亮度、充电、耳机、专注模式画在刘海上 | — | **不跟**：Windows 版没有这几样（PLAN-v61 定的），相关动画在 §7 写「没有这个功能」 |

## 2. 替用户定的

1. **小工具是单独一个 exe**，叫 `kitty-ask.exe`：主程序是图形程序，终端不等它；文件名不分大小写，不能照 mac 叫 `kittytools`；旧版主程序碰到不认识的参数会退 0，装着旧版的人一运行就等于「允许」。
2. **两头怎么互相认**：mac 查签名，Windows 版没签名——管道只许同一个用户连，两头各核对对方的 exe 就在自己旁边。上限写在 `PublicLinks.AskPipe.cs` 的注释里：能往安装文件夹里写东西的程序骗得过它（那时它已经能换掉整个 App）。
3. **批准 Claude Code 的命令**那段例子用 Git Bash 跑（`"shell": "bash"`）：PowerShell 会自己把标准输入读掉、按系统代码页拆，中文命令到岛上就成了乱码。`matcher` 认 `Bash` 和 `PowerShell` 两样。
4. **「所有显示器」什么时候换屏**：每秒看一次、要出提示时、指针进了别的屏的刘海时。mac 听全局鼠标移动，Windows 上那要挂低级鼠标钩子，不值得。
5. **「显示在」只有两档**：没有带刘海的屏，mac 的「有刘海的屏」那一档不列。
6. **跳动条不要授权，也没有录音标记**：Windows 没有 mac 的「系统录音」那一关。一直没声音时不停手、改成一秒看 4 次（mac 在没给过授权时 5 秒停手）；`islandBarsHeard` 因此不需要。
7. **后退 / 前进 15 秒**的图标：系统图标字体只有退 10、进 30 的，画成一圈箭头里写 15。
8. **模糊是盖上去的一层**：mac 旧的、新的各糊各的；这里在上面盖一个精灵把身后的一起糊，每一刻糊多少按两份各自看得见多少摊（Core `IslandHaze`，中间最多糊到 4.5 左右）。内容自己不动，盖坏了最多是没有模糊。
9. **滚轮**：胶囊上往下滚打开、卡片上滚轮换下一张（PLAN-v61 定的，mac 只有触控板两指），留着。
10. 做成了的对勾弹一下（`Motion.Cheer`）留着，对应 mac `.symbolEffect(.bounce)`。

**要用户定的**（都没做，做了要多一块界面）：

- 播放卡片上的**输出音量滑杆**（mac 卡片右上角一颗扬声器，点了进度那一行换成音量）：Windows 音量键自己就有浮层，要不要？
- **「正在用放歌的程序时不显示」**开关（mac 有，默认关）：要不要跟？
- 收藏按钮只对苹果的「音乐」有用，Windows 没有，不列。

## 3. 交接（Windows 那边编译后先核对的）

- **先看一眼模糊**（R399）：`Shell/Motion.Island.cs` 的 `IslandHazeLayer` 在透明窗口里取自己身后的东西再糊，**没在真机上看过**。随便弹一条提示、换一条、收掉，录屏慢放：有没有闪一帧、有没有露出一个方框、刘海外弯的角有没有跟着糊。
  有的话先把 `Build()` 改成直接 `return false`（退回只缩放加淡变），别的都不受影响，再来改它。日志 `island.blur-failed` = 建不起来，已经自己退回了。
- **R397 挂活动、开链接**：`Start-Process "kittytools://activity?id=a&title=Backup&progress=0.4"`。先看三件：同一个 id 再发只换字和圈、不重新出场；太久不更新时自己收掉；发 `state=done` 换成提示。`NotifyActivityTests`、`NotifyLinkTests` 期望值照 mac。
- **R398 带按钮问**：`kitty-ask ask --title "Run?" --button yes=Yes --button no=No`。先核对管道连得上（`island` / `links` 日志）、退出码（第一个 0、别的 1、没选 3、参数错 64）、提升权限的终端里是 `unavailable`、App 没开时当场退 3（先问一句管道在不在，不等）。
  `kitty-ask.exe` 必须和 `KittyTools.exe` 在同一个文件夹：Debug 由 `KittyTools.Ask.csproj` 的 `CopyNextToApp` 拷过去（主程序先编过才有地方拷），发布由 `build-release.ps1` 编进去（安装包、zip 都带）。
- **R399 形体和内容**：`--notice-screen-test=<目录>`，逐帧看 1–10、N1–N18、V13–V20（换回挂着的提醒、合回一行、退到一半来新的）。重点：展开成大面时**先往里缩 85 毫秒**再弹开（只在自己展开、点两边时；点刘海、两指推开的不缩）；收起时内容当场退、形体晚 30 毫秒；阴影一直贴着形体。
- **R400 两件事**：同一个自检的 V1、V2。第二件在左边外面多一格时，刘海正中不挪；录屏（没有读数）时第二件放右边。
  `CapsuleActivityKind` 后来加了两档给 calm 块：`Awake`（保持唤醒，没有开关、一直挂得出来）和 `HeldReminder`（开会、通话时压着的提醒，跟「一小时内的提醒倒数」的开关）；先后同 mac，单测 `KindsRankLikeTheMac`。
- **R401 播放卡片**：`IsShuffleActive`、`AutoRepeatMode`、`TryChange…Async` 各个播放器支持得不一样，不支持的那颗不出来。`SourceAppUserModelId` 认程序的规矩在 Core `MediaPlayers`（单测 `MediaPlayersTests`），认错了的把编号的样子补进单测。
- **R402 跳动条**：`Shell/NoticeAudio.cs` 开头写了怎么开。先核对：`ActivateAudioInterfaceAsync` 在 Win10 19045 和 Win11 上都能开、`Initialize` 的参数（照微软 ApplicationLoopback 例子：44.1 kHz / 16 位 / 双声道，LOOPBACK + EVENTCALLBACK）；只有正在播放的程序被听（同时放两个程序的声音，条跟着媒体会话那个）；暂停、收进全屏、锁屏后线程停（日志 `island.bars-listening` 之后没有新的）。
- **R403 歌词**：真的查一首；断网、查不到、浏览器里放的都不显示。`IslandLyricsTests` 期望值照 mac。日志里没有歌名。
- **熄屏**（R398、R402、R403 共用）：`Shell/ScreenWake.cs` 用 `PowerSettingRegisterNotification` 的回调登记 `GUID_CONSOLE_DISPLAY_STATE`，不用窗口。先核对登记那一刻会不会当场来一次；登记不上（日志 `notice.display-state-failed`）就只看锁没锁。
- **R404 所有显示器、全屏**：要两块屏（最好缩放不同）。副本是整个 `NoticeHost`：`_echo` 时不展开、不出提示；真的那座在的屏上副本用 DWM cloak 藏着。
- **R405 暂存**：`ShelfStore` 多记 `IslandShelfVolumes`（路径 → 卷序列号）。`ExplorerArchives.CompressAsync` 多了一个可不给的参数 `done`。
- **R406 设置、同步、打包**：`SettingsSyncTests` **Shared +1**（168 → 169，`islandLyrics`）、**C 组 +0**；`islandDisplay`、`islandLiveBars` 只导出、不同步（同 mac）；导入把歌词打开时先说一声（`ImportReview`）。没有新的 `Settings.Version` / `Schema.Steps`。`Parts()` 没加新表（写在 `L10nTable.Island.cs`）。`NativeMethods.txt` 没加行。

### 3.9 给别的块

- **settings**：四行新控件在 `Settings/SettingsWindow.NewIsland.cs`，每个方法上写着放在哪：`AddIslandDisplay()`、`AddIslandMediaRows()`（两三行，返回的交给「正在播放」的开关一起变灰）、`AddExternalAsks(source)`。摆好后「空闲时也显示」的副标题「一直留在主显示器顶上正中」在选了所有显示器时不对，改成「一直留在屏幕顶上正中」。
  「怎么发」那行里 `openUrl（点一下打开的网页）` 换成 mac 的「点一下打开的网页，或已安装 App 自己的链接」（英文表里有整句）。
- **calm**：保持唤醒用 `CapsuleActivityKind.Awake` 挂；`ReminderCenter.Calls.cs` 压着的那一件换成 `HeldReminder`（现在用的 `Reminder` 会排在别的程序的后面）。
- **launch**：`ExplorerMenu/ExplorerArchives.cs` 的 `CompressAsync` 加了可不给的参数 `done`（暂存压缩用），别的调用不变。
- **pin**：你要的两样有了——`NoticeHost.ShowWith(标题, 说明, 语气, 图标, 收了叫谁, 按钮…)`：图标能指定（删除用垃圾桶、关闭全部用划掉的图钉，圆底还是语气色）；`gone` 在这一条不再露着时叫一次（到点、点 ×、点按钮、被别的换掉、排着没轮到就被顶掉都算）。
  点「撤销」时先跑按钮的动作、后叫 `gone`，所以 `gone` 里别把刚撤销回来的又删掉。
- **pin**：晾衣绳 `Clothesline.cs` 的 `Suppressed` 还在用 `NoticeHost.ForegroundBounds()` + `NoticeRules.HidesInFullScreen`：任务栏自动隐藏时放大到底的普通窗口会被当成全屏，前台在别的屏上时认不出这块屏。换成 `NoticeFullScreen.Covers(monitor)` 就一样了，换完那两个旧方法可以删。
- **shot（主界面动作）**：长截图、取色**不进**岛上的快捷动作：mac 那一排就是截图、识字、截图翻译、录屏、录音、快速记一条六样（`HotKeyCenter.swift` `islandShortcuts`），`IslandRules.Actions` 不动。
- **input**：托盘图标接好了——进行中的提示露面呼吸、换成别的或收起停下、做成了弹一下（`Notice.cs` 的 `ShowCore`、`Hide`）。
- **input**：`App/SingleInstance.cs` 把转发的行数上限换成 `PublicLinks.PipeLines`（多带进程号和时刻两行），一处。
- **主会话**：`KittyTools.slnx` 多一个工程、`build-release.ps1` 多一段发布；`MotionScreenProbe` 没有新分部，岛的逐帧自检本来就在 `App/NoticeScreenProbe.cs`，加了 V1–V12。

## 4. 手测（4620–4699，写法照 `HANDTEST.md`；带「慢放」的录 60 帧以上一帧帧看）

**形体和内容（R399）**

- 4620 空着的刘海停上去：左右各鼓 8、往下 5，带一点弹；离开缩回不过冲。慢放看：两边外弯的角跟着形体走、没有接缝。
- 4621 点刘海打开快捷动作：形体冲过头一点再落回，**没有先缩一下**；里面的字在原地亮起来、不从左上角滑。
- 4622 放着歌时点左边的封面：形体**先往里缩一小下**再弹开成卡片。
- 4623 打开「停在刘海上自动展开」，停在两边：同 4622。
- 4624 出一条带两个按钮的提示，指针停上去：一行淡掉、卡片淡进来，两份叠着过去；离开后**照旧开着**，到点才收。
- 4625 进行中的（转 GIF）、挂着的提醒，停上去再离开：形体缩回一行，说明、多出来的按钮**淡掉**，中间没有一块空黑。挂着的提醒第一行（闹钟、标题、按钮）从头到尾一动不动。
- 4626 连着来两条提示：旧的那条在原地缩小淡掉（0.18 秒），新的晚 60 毫秒放大着来，形体从旧大小弹到新大小。慢放看：换的那一下字是糊着过去的（最糊大约在第 0.13 秒），没有闪一帧、没有露出方框，两边的封面和跳动条不跟着糊。
- 4627 提示收起：字先开始淡，约 30 毫秒后形体才缩；缩完露出空着的刘海或两边挂着的东西。
- 4628 出错的提示：整座左右抖一下；挂着的提醒弹出来时闹钟晃两下。
- 4629 点提示本身：整座缩到 0.96 再弹回，顶边不动。
- 4630 触控板两指在刘海上慢慢往下拉：形体跟手长，过一半松手弹开、没过一半缩回；快速一甩也算。往上推回同理。停住 0.1 秒再松手不算甩。
- 4631 两指左右滑切歌：形体往那边伸出 24 再弹回，伸出去那截正中一个箭头；只有第二件是放歌时也认。
- 4632 系统设置关掉「动画效果」：以上都只剩淡入淡出，不缩、不弹、不抖。
- 4633 设置 › 外形 换成胶囊，4620–4628 再走一遍：从 0.6 放大着出来、收起时缩回 0.6 淡掉。
- 4634 阴影：展开时有、收着没有；慢放看它一直贴着形体的边，没有方形的影子。

**两件事（R400）**

- 4635 放着歌开始录屏：录屏在左、封面在右边空着的那一截；停上去点封面打开的是播放卡片。
- 4636 放着歌，一小时内有提醒：提醒的倒数占右边，封面在左边外面多一格；刘海正中不挪。
- 4637 指针停在第二件上、开着自动展开：展开的是它。
- 4638 第二件结束：多出来的那一格收回，别的不闪。
- 4639 读屏走到刘海两边：念出在做什么；「按下」左边打开卡片、右边播放 / 暂停。

**正在播放（R401）**

- 4640 播放卡片：封面 52，点了切到放歌的程序；程序关到托盘里时会把它叫出来。
- 4641 没有封面的歌：画放歌那个程序的图标；商店应用也有图标。
- 4642 Spotify：随机、循环两颗在两头，开着时染封面的颜色、底下一个小点；点了等它报回来才变。
- 4643 浏览器里放一个单独的视频：两边两颗变成后退 / 前进 15 秒。
- 4644 暂停：进度停在原处，不跳回几秒前；再放接着走。
- 4645 拖着进度条时换歌：手一松不会跳到新歌中间。讲述人停在进度条上念「播放进度，1:13，共 3:20」（英文「1:13 of 3:20」），不念秒数；放着歌不每秒念一遍；
  按左右键一次挪 5%（至少 5 秒），从画出来的那个位置算起，念新的位置。
- 4646 开了「歌词写进标题」的播放器：封面不一句翻一次，不一句垂一次歌名。
- 4647 换歌：两边底下垂一行「♪ 歌名 · 艺人」，约两秒收；停上去展开成卡片。指针在另一块屏上时不垂。

**跳动条（R402）**

- 4648 放歌：五根条跟着鼓点、人声跳，以中线上下对称；暂停落回静止的样子（滑过去，不跳一下）。
- 4649 同时开着另一个有声音的程序：条只跟放歌的那个。
- 4650 播放器静音：条落到底、一直等着；取消静音马上接着跳。
- 4651 全屏看视频、锁屏、把开关关掉：任务管理器里 Kitty Tools 的 CPU 回到 0。
- 4652 拔插耳机、换输出设备：接着跳。
- 4653 Windows 10 2004–22H2：能跳；开不了的话条摆着不动、设置里一行橙字，不报错。
- 4654 边放歌边看 Kitty Tools 的 CPU：没有每秒几十次的界面重排（比 0.7.x 不高）。

**歌词（R403）**

- 4655 选「在卡片里」：卡片多两行，正在唱的白、下一句暗；换句淡变，卡片不跳。
- 4656 选「在刘海下面」：一句换一句垂着；间奏收起；暂停收起。
- 4657 指针碰到垂着的那一句：收起让开，底下的浏览器标签点得到；指针离开后下一句再垂。
- 4658 浏览器里放歌、播客、没有艺人的本地文件：不查（日志没有 `nowplaying.lyrics`）。
- 4659 「不显示」时抓包：没有发往 lrclib.net 的请求。
- 4660 从别的电脑导入一份歌词开着的设置：导入前橙字说会打开歌词。

**所有显示器、全屏（R404）**

- 4661 两块屏、选「所有显示器」：两块屏顶上都有，挂着的东西一起露着、一起更新。
- 4662 指针移到另一块屏：最多一秒那边就能鼓起、展开；原来那块屏的刘海没有闪一下、空一拍。
- 4663 指针直接戳到另一块屏的刘海上点一下：就在那块屏打开。
- 4664 正开着卡片时指针去另一块屏：卡片不跟过去，点别处收起。
- 4665 拔掉一块屏：那座当场没了；插回来又有。
- 4666 两块屏缩放不同（100% / 150%）：大小各自对，挪过去后点得准。
- 4667 一块屏全屏放视频：只有那块屏的藏起来，另一块照常。
- 4668 任务栏自动隐藏、浏览器放大到底：刘海还在；按 F11 才藏。
- 4669 全屏播放器上弹一个右键菜单：刘海不闪出来。

**暂存（R405）**

- 4670 行尾「全部压缩成一个 ZIP」：包放在第一个文件旁边，也进了架子；提示上能在资源管理器中显示、共享。
- 4671 一个大文件压缩：有进度、能停止；停了什么都不留下。
- 4672 右键一个「压缩」；键盘菜单键、读屏「显示菜单」弹同一份。
- 4673 U 盘 A 上的文件放进暂存，拔掉换插 U 盘 B（同一个盘符）：那几个画淡、不消失；换回 A 又好了。
- 4674 拖着文件进那一格：亮起来、离开暗下去，图标都弹一下。

**别的程序（R397、R398）**

- 4675 设置里「带进度的任务」那段脚本整个跑一遍：两边挂着图标 + 一圈进度，走完换成「完成」的提示。
- 4676 挂着的那件点开：标题、百分比、细条、最下面「来自「X」· 不再接收」；进度每走一步按钮不闪、点得中。
- 4677 没添加「刘海岛」插件时发 activity：不出错，不弹提示。
- 4678 「等你点一下」那段：脚本停着等；点第一个退 0、第二个退 1、× 和到点退 3。
- 4679 第一次问：先问能不能带按钮问你；选不允许后脚本马上得到「没有选择」。
- 4680 卡片刚出来 1 秒内按钮是淡的、点了不算。
- 4681 锁屏、显示器熄着（没锁）、全屏玩游戏时来一问：不弹，当场算没有选择；正挂着一问时熄屏，那一问当场收。
- 4682 连着来三问：一张一张来；最多排几个，多的当场回掉。
- 4683 提醒到点时正挂着一问：提醒先出，处理完那一问再回来。
- 4684 装好「批准 Claude Code 的命令」：命令整条写出来、中文不乱；点允许才跑；在终端里先选了，卡片自己收。
- 4685 命令超过 300 个字：只在终端里问。
- 4686 设置里把某个来源的「能带按钮问你」关掉：它再问当场没有选择，普通提示照收。
- 4687 命令行发来 `openUrl=vscode://…`：按钮写「打开「Visual Studio Code」」；`file:///`、`ms-settings:` 不给按钮。
- 4688 以管理员身份运行的终端里跑 `kitty-ask`：退 3，不卡住。
- 4689 退出 Kitty Tools 时正有一问：脚本马上得到「没有选择」。
- 4690 更新 / 卸载时有个 `kitty-ask` 在等：App 一退它就退，文件换得掉。

**设置**

- 4691 导出再导入：「显示在」「跳动条跟着声音跳」「歌词」都回来；前两样在另一台电脑上不跟着同步变。
- 4692 搜索设置：波形、桌面歌词、多屏 找得到对应的行。
- 4693 英文界面过一遍 4620–4692 碰到的字：没有漏翻。

**复查以后加的（§8）**

- 4694 鼠标停在一条提示上时再来一条：点 ×、点它的按钮、按 Esc、两指往上推，四种都会换上第二条；第二条在「最近的提示」里只有一份。
- 4695 提醒挂着时冒一条「已复制」：到点后**原地**换回提醒，岛没有消失一下再长出来。撤下提醒后 0.2 秒内再弹一条：从缩到一半的样子接着弹开。
- 4696 露着一条带按钮的普通提示、鼠标不在上面时提醒到点：当场换成提醒；鼠标在上面时等它离开。
- 4697 播放卡片、快捷动作那一张开着时，用触控板**轻点**别处：每次都收得起来。两块屏、选「所有显示器」：A 屏露着「撤销」，点 B 屏的刘海，A 屏那条还在。
- 4698 浏览器连着放两个视频：封面和颜色跟着换（标题先变、图后到时也会换过来）；关掉播放器，刘海上不会一直挂着它。
- 4699 触控板有触感的机器（Win11 24H2）：切歌、展开卡片、推过一半、进度拖到头、拖着文件靠近各轻轻一下；设置里关掉就没有。

## 5. 更新日志建议

- feat 刘海岛：两件事能同时露在刘海两边，比如边放歌边录屏 / Notch: two activities can now show at once, such as music and a recording
- feat 刘海岛：能显示在所有显示器上，指针到哪块屏就在哪块屏展开 / Notch: can show on every display, and opens on the one with your pointer
- feat 正在播放：跳动条真的跟着声音跳了，只听正在放歌的那个程序，不保存 / Now Playing: the bars really move with the music. Only the app that’s playing is listened to, and nothing is saved
- feat 正在播放：能显示歌词，在卡片里或者垂在刘海下面（默认不显示，打开后歌名和艺人会发给 lrclib.net）/ Now Playing: lyrics on the card or under the notch (off by default; titles and artists are sent to lrclib.net when on)
- feat 正在播放：卡片上能随机、循环、后退前进 15 秒，点封面切到放歌的程序 / Now Playing: shuffle, repeat, and 15-second skips on the card; click the cover to switch to the app
- feat 其他 App 发来的提示：能把带进度的任务挂在刘海两边，也能带按钮问你、等你点；还能在屏幕顶上批准 Claude Code 的命令 / Notices from other apps: tasks with progress beside the notch, and questions with buttons that wait for your click, including approving Claude Code commands
- feat 文件暂存：能压成一个 ZIP / File shelf: compress everything into one ZIP
- ui 刘海岛：展开、收起、换内容的动画重做了，内容在原地亮起来、不再跟着滑 / Notch: reworked animations for opening, closing, and switching; content now fades in place instead of sliding
- fix 正在播放：暂停时进度不再跳回去；把歌词写进歌名的播放器不再一句弹一次 / Now Playing: progress no longer jumps back when you pause, and players that put lyrics in the title no longer pop up on every line
- fix 刘海岛：一块屏全屏时只藏那块屏上的；任务栏自动隐藏时放大的窗口不再被当成全屏 / Notch: hides only on the display that’s full screen, and maximized windows with an auto-hidden taskbar no longer count as full screen
- fix 文件暂存：换了一块盘符相同的 U 盘，原来那块上的文件不再消失 / File shelf: files on a USB drive no longer disappear when another drive takes the same letter

## 6. `MAC-DIFF.md` 要加 / 要改

**长期例外（加）**

- 岛展开时四周没有渐进模糊（mac `IslandBackdrop`）：要取窗口后面的桌面。
- 岛上内容进出的模糊是盖在上面的一层，旧的新的一起糊（mac 各糊各的）；换挂着的那一件时旧的那件不留一份（mac 糊着退）。
- 「所有显示器」最多晚一秒换屏（mac 跟着鼠标移动立刻换）：不挂低级鼠标钩子。
- 小工具叫 `kitty-ask.exe`、两头按位置互认（mac `kittytools`、按签名互认）：Windows 文件名不分大小写、安装包没签名。
- 「显示在」没有「有刘海的屏」一档；播放卡片没有输出音量和收藏。

**要删 / 改掉的**：「刘海岛内容进出没有模糊」；原来写着「跳动条是循环动画」「只在主显示器」「没有随机 / 循环 / ±15 秒 / 换歌垂歌名」的几条，都做了。

## 7. 动画和交互对照表（`points/island.txt` 146 行）

「原来」= 第一轮之前（`ba5a83d3`）。**做不到 1 处**（四周的渐进模糊），「没有这个功能」不算在内。「现在」一栏是第二轮改完的样子。

### 7.1 展开、收起、形体

| mac 文件:行 | 是什么 | 原来 | 现在 | 改在哪 |
|---|---|---|---|---|
| Island.swift:651、850；Island+Activity:83；Island+Board:24；Island.swift:926 | 展开成大面 bloom（.38 / .39） | 不一样（Pop） | 一样 | `Motion.IslandBloom`、`NoticeNotch.SpringFor` |
| Island.swift:656、1545；Island+Activity:94、114；Island+Echo:40 | 长开 grow（.42 / .12）；两边挂上 / 取下 mac 写着 grow，形体自己的曲线是 retract | 不一样 | 一样（按形体实际走的那条） | `IslandGrow`、`SpringFor` |
| Island.swift:789、879；Island+Board:139；Island+Shelf:134、158、250 | 开着时改大小（resize）：形体自己的曲线管，大面 bloom、一行 grow；进度只走一格不带动画 | 不一样 | 一样 | `SpringFor`、`Place(snap:)` |
| Island.swift:948；Island+Board:76 | 离开后合回一行、那一张收起：retract；多出来的淡掉 | 不一样（多出来的当场没） | 一样（形体走 grow，同 mac 实际） | `Collapse`、`CrossFade`、`Hide` |
| Island.swift:1424、1467 | 收起：内容 easeIn .18 当场退，形体晚 30 毫秒走 retract；有排着的、挂着的就原地换上，不收；收到一半来新的从眼下接着弹 | 不一样（同时、整块缩；换回挂着的会先消失一下） | 一样 | `Hide`、`ShowPinned`、`Resume`、`TuckIn` |
| Island.swift:1322、1459；IslandView:177、178、180、334、336、352、355、360 | 音量 / 亮度提示先捏回刘海再长开 | — | 没有这个功能 | — |
| IslandView.swift:55、58、238 | 形体、裁内容的形状、阴影挂同一条曲线 | 不一样（阴影另走） | 一样 | `Morph`、`SetShadow` |
| IslandView.swift:183、383、384；Island+Pull:133、144 | 点刘海、两指推开：形体和内容同一条弹簧（island .42 / .22），内容推到 55% 才看得见 | 缺 | 一样 | `_openWith`、`Motion.IslandPullIn`、`EndPull` |
| IslandView.swift:188 | 鼓起 pop、缩回 retract | 一样 | 一样 | — |
| IslandView.swift:214 附近（anticipation） | 自己展开先往里缩 4 / 3，85 毫秒 easeIn | 缺 | 一样 | `Dip`、`Motion.IslandDip` |
| IslandView.swift:753、758 | 点到岛本身：.96（.08 秒）再弹回（.26 秒） | 不一样 | 一样 | `Motion.IslandPress` |
| IslandView.swift:62 | 点岛：执行第一个「打开」类按钮、点一瞥展开 | 一样 | 一样 | `OnTapped`、`TapActivity` |
| IslandView.swift:76 | 减弱动态效果时去掉符号动画 | 一样 | 一样 | 各处看 `Motion.Reduced` |
| Island+Notch.swift:376、396 | 全局鼠标移动、按下 | 不一样 | 换了做法：岛的窗口自己接指针；换屏一秒看一次（§2 第 4 条） | `PointAt`、`FollowHome` |
| Island.swift:1819、1826、1827 | 拿着键盘时接按键（选按钮、Esc） | 一样；没选中时按 ← 选到最后一个 | 一样（没选中时一律第一个） | `IslandRules.Move` |
| Island.swift:1872、1913、1917 | 触控板两指在岛上、刘海上 | 手速按整段算 | 一样（最近 80 毫秒） | `OnTouchpad`、`_pullSamples` |

### 7.2 内容进出

| mac 文件:行 | 是什么 | 原来 | 现在 | 改在哪 |
|---|---|---|---|---|
| IslandView.swift:248、254、260、269、292、375、381、386、387 | 内容来：晚 60 毫秒，.9 → 1、模糊 8 → 0、顶边正中不动、smooth .28 | 不一样（跟着形体滑） | 一样（模糊是盖上去的一层，§2 第 8 条） | `Motion.IslandEmerge`、`IslandHazeLayer` |
| IslandView.swift:377、379 | 内容走：缩到 .9、糊到 8、淡掉，easeIn .18 | 不一样（.12 只淡） | 一样 | `Motion.IslandLeave`、`LeaveContent` |
| IslandView.swift:278、280 | 一行 ↔ 卡片：交叉淡变；挂着的那条第一行不动，只有说明淡进淡出（IslandView:561） | 同一套控件滑过去，合回时多出来的当场没 | 一样 | `CrossFade`、`CopyOf` |
| IslandView.swift:315、329、394、396、398 | 刘海那一行里的小东西 melt：整排 .85 绕刘海正中、模糊 6 → 0、settle | 缺 | 一样 | `Motion.IslandMelt`、`IslandMeltAway` |
| IslandView.swift:626 | 进度细条往前走 linear .2 | 一样 | 一样（换成合成器里拉长，不排版） | `Motion.IslandFill` |
| IslandView.swift:711 | 挂着的提醒：闹钟晃两下 | 一样 | 一样 | `Motion.Wiggle` |
| IslandView.swift:722 | 前导图标原地换 | 直接换 | 一样（弹着换） | `SetLeading` → `Motion.SwapGlyph` |
| IslandView.swift:723 | 进行中的前导呼吸 | 只淡 | 一样（淡 + 放大） | `Motion.IslandBreathe` |
| IslandView.swift:724 | 做成了：对勾弹一下 | 一样 | 一样 | `Motion.Cheer` |
| IslandQuestion.swift:80 | 带按钮的卡片：按钮头 1 秒淡着，之后 .12 秒亮 | 缺 | 一样 | `BuildQuestion` |
| IslandBackdrop.swift:121、124、142、144 | 展开时四周渐进模糊 | 缺 | **做不到**（§6） | — |
| Island.swift 各处 `haptic`（1041 切歌、1112 轮到那一张、Activity:78 展开、Pull:109 推过一半、Shelf:138 拖着文件靠近、Media:812 进度到头） | 触控板触感 | 缺 | 一样（shot 会话接的，Win11 24H2 起；时机逐处核过） | `Shell/Haptics.cs` |

### 7.3 刘海两边

| mac 文件:行 | 是什么 | 原来 | 现在 | 改在哪 |
|---|---|---|---|---|
| IslandActivity.swift:278、283、287；IslandMedia:513、542 | 两边的东西贴着形体的边走，不另加动画（后两行是音量，没有这个功能） | 差一截时不对 | 一样 | `RideWings`、`IslandRules.Ride` |
| IslandActivity.swift:294 | 读屏的动作：第二件、播放 / 暂停 | 缺 | 一样（左边、右边、第二件各是一颗能按下的按钮） | `NoticeSpot` |
| IslandActivity.swift:308 | 暂停时封面暗一半，.2 秒 | 直接变 | 一样 | `NoticeMark.Show`、`Motion.IslandDim` |
| IslandActivity.swift:326 | 第二件进出：淡 | 缺 | 一样 | `ShowWings` |
| IslandActivity.swift:363 | 停上去跳动条换成播放钮，snap | 一样 | 一样；按下缩 .96 补上 | `ShowPlay`、`IslandPress` |
| IslandActivity.swift:366、490 | 读数每秒走；变的那几位滚，倒数往下、别的往上；压着的提醒那个「几条」用活动的颜色 | 百分比不滚、只有最后 1 分钟换色 | 一样（字重也改 medium） | `FillWingReading` |
| IslandActivity.swift:477、480、522 | 进度圈出现 / 没了淡 .2；往前走 linear .2 | 缺 | 一样 | `NoticeRing` |

### 7.4 正在播放

| mac 文件:行 | 是什么 | 原来 | 现在 | 改在哪 |
|---|---|---|---|---|
| IslandMedia.swift:61、74 | 换歌封面翻面：.14 easeIn 到侧立，.32 / .3 转回 | 一样 | 一样 | `MediaCover` |
| IslandMedia.swift:244 | 收藏的心换图标 | — | 没有这个功能（只有苹果的「音乐」有） | — |
| IslandMedia.swift:295 | 读屏「退出」收起卡片 | 一样（Esc） | 一样 | `OnIslandKey` |
| IslandMedia.swift:318、337、338 | 歌词到点换句，settle 淡变 | 缺 | 一样 | `ShowCardLyrics`、`NoticeLyricRow` |
| IslandMedia.swift:363、377、800、841 | 进度每秒推一格，1 秒匀速；拖着跟手 | 一样 | 一样 | `MediaTrack` |
| IslandMedia.swift:368、375、842 | 细条变粗、圆点露出来，snap | 一样 | 一样 | `MediaTrack.Lift` |
| IslandMedia.swift:397、411、412、440、451、453、468、469、525、526、586、590、735、741 | 音量 / 亮度 / 电量的条、播放卡片的音量滑杆 | — | 没有这个功能（音量滑杆等用户定） | — |
| IslandMedia.swift:861、863 | 读屏停在进度条上念「1:13，共 3:20」，不每秒念一遍 | 念秒数 | 一样；放着时隔一步（5%、至少 5 秒）才通知读屏一次 | `MediaSeek`、`MediaSeekPeer` |
| IslandMedia.swift:870 | 拖进度条，松手才跳；换了歌作废 | 换歌不作废 | 一样 | `FillMediaCard`、`EndScrub` |
| IslandMedia.swift:991、992 | 随机 / 循环换图标，snap | 缺 | 一样 | `ShowMode` |
| IslandMedia.swift:1030、1032 | 播放 ↔ 暂停换图标，snap | 一样 | 一样 | `Motion.SwapGlyph` |
| IslandMedia.swift:1096 | 放不下的歌名来回滚 | 一样 | 一样 | `MarqueeText` |
| IslandMedia.swift:1143 | 切歌的箭头闪在封面上 | 一样 | 一样 | `MediaCover.Flash` |

### 7.5 那一张、暂存

| mac 文件:行 | 是什么 | 原来 | 现在 | 改在哪 |
|---|---|---|---|---|
| IslandBoard.swift:71 | 收起的菜单栏图标 | — | 没有这个功能 | — |
| IslandBoard.swift:215 | 点最近的提示那一行 = 第一个按钮 | 一样 | 一样 | `NoticeBoard` |
| IslandShelf.swift:254 | 那一格 ↔ 那一排：settle 淡变 | .12 秒 | 一样（第二遍复查补：旧的那块原来当场没了，现在一起淡掉） | `FillShelfCard` → `SwitchShelf` |
| IslandShelf.swift:265、284 | 亮起来、暗下去：.1 秒换色，图标都弹；一开出来是暗的 | .12 秒、只有亮起来弹、一开出来就是亮的 | 一样 | `LightSlot`、`ReceiveShelf` |
| IslandShelf.swift:313、319 | 格子增减：.9 缩放 + 淡，让位走 settle | 一样 | 一样 | `FillTiles` |
| IslandShelf.swift:342 | 行尾三颗钮的悬停提示 | 两颗 | 一样（多「全部压缩成一个 ZIP」） | `BuildShelfPanel` |
| IslandShelf.swift:374–378 | 读屏：打开、显示、共享、压缩、移除 | 只有打开 | 换了做法：「按下」打开，其余在「显示菜单」里（UIA 没有自定义动作） | `ContextRequested` |
| IslandShelf.swift:407、410、414、426 | 点一下打开、双击的第二下不算、拖出去 | 一样 | 一样 | `ShelfTile`、`ShelfCatcher.Shield` |
| IslandShelf.swift:432 | 右键菜单 | 少「压缩」 | 一样 | `ShowShelfMenu` |

### 7.6 Windows 有、mac 没有的

- 三根条的循环假动画：删了。
- 滚轮开、滚轮换下一张、胶囊形态卡片上的「下一个」箭头：留着（§2 第 9 条；胶囊没有刘海可点）。

### 7.7 新功能细节核对（对 `island.md`）

| 规格 | 代码 |
|---|---|
| §2 谁是第二件、放哪、点哪归哪 | `CapsuleActivities.Second / PlaceSecond`、`IslandRules.OnSecond / HoverExpands`；`IslandV67Tests` |
| §3 activity 的字段、上限、过期、换成提示 | `NotifyActivity`、`PublicLinks.Activity.cs`；`NotifyActivityTests` |
| §4 ask 的格式、上限、限频、第一次问、锁屏 / 全屏不问、1 秒挡手 | `NotifyAsk`、`PublicLinks.Ask.cs`、`NoticeQuestion.cs`；`NotifyAskTests` |
| §5 打开 App 自己的链接 | `NotifyLink.Opens`；`NotifyLinkTests.CommandLineOpensInstalledApps` |
| §6 所有显示器 | `NoticeEcho.cs`、`IslandRules.PickHome` |
| §7 五段滤波、映射、静音 | `IslandBars.cs`；`IslandBarsTests`。静音那条 Windows 不停手（§2 第 6 条） |
| §8 该不该问、挑哪条、解析、提前 .25 秒换句、让开 | `IslandLyrics.cs`、`NoticeLyrics.cs`、`NowPlayingHost.Sing`、`NoticeHost.MakeWay`；`IslandLyricsTests` |
| §9 这一首、暂停不闪回、±15 秒 | `MediaRules.Track / Stopped / UsesJumps`；`IslandV67Tests` |
| §10 压缩、认 U 盘 | `CompressShelf`、`IslandShelf.Check`；`IslandV67Tests` |
| §11 全屏 | `NoticeRules.IsFullScreen`、`NoticeFullScreen.cs`；`IslandV67Tests` |

## 8. 复查（`v62-review-island.md`：必修 3、该修 9、可不修 8）

**20 条都改了**，没有不认的。同类的行也顺着又过了一遍：一行 ↔ 卡片、挂着的那条、两边挂的进出，都是这样找出来一起改的。

| 条 | 怎么改 |
|---|---|
| 1 封面认错 | 不按第几首记「读过了」：会话每报一次「歌名、封面有变化」就把图读一遍，字节和上次一样的不重解、不翻面；没有在播的了连封面一起清。先报标题、后报图的程序也对了 |
| 2 排着的没掉 | `Hide` 一上来先换上排着的；`Run` 把它拿在手里，按钮没出新的就换上，出了就等那条收起；进最近的提示挪到排队之前。那一张开着时来的也排着（同 mac） |
| 3 换回挂着的闪一下 | `Hide` 里有挂着的就原地换回，不退场；退到一半来新的 `Resume`：窗口接着用，形体从眼下的样子接着弹 |
| 4 合回时当场没 | 一行 ↔ 卡片改成两套控件交叉淡变；挂着的那条第一行不动，收走的说明抄一份留在原地淡掉 |
| 5 模糊 | 做了，见 §2 第 8 条、§3 最前面那条。触感用户已经定了要做，shot 会话接好了 |
| 6 点外面收不起来 | 连「上次看过以后按过」一起看（低位） |
| 7 提醒要等普通提示走完 | 只有那一张开着、指针或键盘正在别的那条上才等，别的当场换 |
| 8 熄屏照问 | `Shell/ScreenWake.cs`：锁屏、切走、熄屏合成一个，提问、跳动条、歌词三处一起用 |
| 9 点别的屏的刘海顶掉提示 | `TapEcho`：真的那座收着才开；开着卡片就收起；露着提示、提问不管 |
| 10 换了 U 盘马上「没接上」 | 重新放进来的先忘掉旧的序列号 |
| 11 读失败撞上程序关掉 | `try` 挪进循环里，排着的那一遍照样读 |
| 12 「发得太频繁」没有图标 | `NoticeHost.ShowFrom`：前面画发送方的图标、右下角橙色角标 |
| 13 推了没推够也收掉 | 挂着的不计时，进行中的照 60 秒 |
| 14 键盘在按钮上时被挪走 | `FollowPointer` 多看一眼 `_keyboard` |
| 15 只发提问的程序不再盯 | 换一个进程接着盯，不管有没有挂东西 |
| 16 管道警告一直记 | 只记第一次；隔多久再试从半秒翻倍到 5 秒 |
| 17 App 没开时等 1 秒 | 先 `WaitNamedPipe` 问一句管道在不在，不在当场退 |
| 18 那一格一开出来就是亮的 | 先暗着，下一拍再亮、弹一下 |
| 19 点进度条跳两次 | 照 WinUI「控件自己先处理按下、我们后听到」改：晚一拍再看是不是拖着。还是要上机看一眼 |
| 20 橙字不会自己没 | 跟着 `NoticeAudio.HearingChanged` 出和收 |

设置三个方法（`AddIslandDisplay`、`AddIslandMediaRows`、`AddExternalAsks`）签名没变，能直接调；`AddIslandMediaRows` 返回的行里那条橙字平时是收着的（`Collapsed`），一起交给「正在播放」的开关变灰就行。
