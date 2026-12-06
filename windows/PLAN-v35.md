# Kitty Tools Windows 版：第三十五版方案（晾衣绳、抢先体验）

2026-12-06。用户：「继续查找，继续对齐 macOS，直至全部完成。你可以开启多个会话」；之前又说过「所有的功能都在当前电脑实现，然后我让 Windows 的 Agent 去核对」。
同日用户在拍板页（https://claude.ai/artifact/DD9ngF2bzEQUBYPwsSm542）选了「全部按推荐」，其中：

- **D4 晾衣绳**：「做：截完的图在屏幕边排成一串，拖走、点开、一起存」（PLAN-v9 S7 当时定了 Windows 只做角落缩略图、都不要两档）；
- **D5 抢先体验**：「跟：关于页加开关；以后想先给一部分人试的版本发成预发布」（PLAN-v29 Q3 原来推荐先不跟）。

**状态：审查方在 Mac 上写完了，一行没编译、没跑单测、没上机**；Windows 这边核验（编译、单测、手测 2610–2639）。交接在 `REVIEW.md`「PLAN-v35」（R160–R165），
进 0.6.0（还没发布；版本号不改，更新日志在本页末尾，主会话收进 `changelog.json`）。起点是 `claude/win-align-fc540b`（PLAN-v29 第 1–9 批、PLAN-v30、PLAN-v31 已并）。

## 0. 对照的 mac

- 晾衣绳：第一版四批 `758ba482`（屏幕顶上那根绳子）、`56a5c487`（挂上去的那张卡）、`ae4f6346`（入口、速查表、文档）、`a6d3bdf1` / `f1616ca3`（绳子物理、弧度）；
  `08d64efc`（选了角落的缩略图，晾衣绳整个不开）、`e9a4e2a8`（先出图后记历史、拖出改标注后的成品）、`0de6c18b`（拖到别的 App）、`7d3d6373`（缩略图能用键盘）、
  `10921d2b`（产品体检第 5 批：右键「共享…」、拖出去 / 共享按「存成 JPG」「Retina 按 1 倍」出那一份）、`89a2c699`（少写字）。
  最终样子：`origin/macos` 的 `Screenshot/Clothesline.swift`、`ClotheslineLayout.swift`、`ClotheslineView.swift`，设置 `Settings/ScreenshotTab.swift`「截完图放哪」，
  `Storage/Prefs.swift` 的 `ShotPlacement`，`Shell/HotKeyCenter.swift` 的 `clothesline`，速查表 `Settings/ShortcutsSheet.swift`「晾衣绳」组，单测 `KittyToolsTests/ClotheslineTests.swift`。
- 抢先体验：0.10.5 `e772f475`（产品体检第 8 批 P1）：`App/Updater.swift`（`latest(earlyAccess:)`、`settledLatest`、`withPrereleases`、`release(from:prereleases:)`、
  `isNewer`、`counts`、`installsPrepared`、`defaultsChanged`、`dropPrereleases`）、`Settings/AboutTab.swift`、`Prefs.updateEarlyAccess`（注册默认值、跟着同步和导出走）、
  `Storage/SettingsArchive.swift` 的 `privacyLosses`「会打开抢先体验」；单测 `KittyToolsTests/UpdaterTests.swift` 的 isNewer、`earlyAccessAlsoPicksPrereleases`、`prereleasesDontCountWhenEarlyAccessIsOff`。

## 1. 清单

规模：小 = 一两天以内；中 = 一批里的一块。

### 晾衣绳（C）

| # | mac 做了什么 | Windows 现在 | 怎么做 | 规模 |
|---|---|---|---|---|
| C1 | 设置 › 截图「截完图放哪」三选一：角落的缩略图 / 挂到晾衣绳上 / 都不要；选了晾衣绳、截图历史关着时橙字「先打开截图历史」+「去打开」 | 两档（PLAN-v9 S7） | 加中间那一档，值 `clothesline`（同 mac rawValue，`ShotPlacement`）；同步表两边同名互认；橙字一行 + 「去打开」推进 截图 › 截图历史 | 小 |
| C2 | 截完的图（截图、长截图、录屏、录音、GIF、转出来的 GIF / 压缩版）挂到屏幕顶上的绳子上；挂的是截图历史里的那条（等记好了再挂），不另存、不跨重启；最多 8 张、屏幕窄按宽度减，超了最旧的取下（还在历史里）；历史关着挂不上时当「都不要」 | 没有 | `Screenshot/Clothesline.cs`：`ShotFeedback.Delivered` 和 `ScreenshotCard.ShowFile` 在这一档时交给它；按 `ShotHistory.IdFor(png)` / 文件路径等历史的 `Changed`（15 秒没有就算了）；排法 Core `ClotheslineLayout.Plan`（照 mac：第 1 张最左、第 2 张最右、往中间挂，中间留 220 给顶部的提示胶囊） | 中 |
| C3 | 什么时候出来：挂上去出来亮 2.5 秒；鼠标停在菜单栏那一条 0.3 秒滑下来、离开 0.4 秒收起；鼠标所在的屏、换屏跟过去；全局快捷键「晾衣绳」（默认不设键）；截图遮罩、长截图、状态屏开着、别的 App 全屏时不出来 | 没有 | 同 mac，**触发换成屏幕最上沿 2 个像素**（Windows 没有菜单栏）；挂着东西时每 150 ms 看一眼指针（出来时 100 ms），什么都没挂时不跑；全屏认法同轻提示的「全屏时藏起来」（`NoticeHost.ForegroundBounds`） | 中 |
| C4 | 每张卡：缩略图、顶上一枚品牌粉的木夹子、不是截图的左下角种类角标；悬停蒙层 + 右上 ✕（取下）；单击拷贝、双击改标注（录制的是打开）、拖出去发一份（拖出去的那一份，同截图历史）；右键「改标注 / 拷贝 / 存储 / 共享… / 钉图 /（存过的）在访达中显示 / 在历史里看 ｜ 取下 ｜ 从历史里删掉」，录制的「拷贝 / 共享… /（录屏）转成 GIF、压缩 / 打开 / 在访达中显示 / 在历史里看」；指针停够时 ⌘C / ⌘S / Esc | 没有 | `Screenshot/ClotheslineCard.cs`：一扇不透明的 DWM 小窗（同角落缩略图），动作和截图历史窗口用同一套（`ShotHistoryWindow` 的 Copy / Pin / Open / Reveal / DragFile / SaveMany 改成 `internal static`）；菜单是 Core `ClotheslineLayout.Menu`（纯函数，单测照 mac `cardMenu`）；Ctrl+C / Ctrl+S / Esc 临时热键（同角落缩略图，编号 960–962） | 中 |
| C5 | 「从历史里删掉」打开历史窗口、在那里照规矩问；历史里删掉的跟着取下；改了标注的重画 | 没有 | `ShotHistoryWindow.ShowWindow(forgetId)`（新重载，窗口载入了再问）；`Clothesline` 听 `ShotHistory.Changed` / `ThumbnailChanged` | 小 |
| C6 | 全局动作 `clothesline`（截图与录制那一节最后）：快捷键页、菜单栏、启动器、主界面、速查表都有 | 没有 | `HotKeyDefaults` 表最后加 `clothesline`「晾衣绳」不设键（归截图）；`Core/ActionSections` 那一节最后；设置窗快捷键页、图标 `FeatureIcons.Clothesline`（已经生成过）；启动器内置动作 `action:clothesline`；速查表「晾衣绳」组 | 小 |
| C7 | 拍板 D4「一起存」 | — | **Windows 先做了的**：挂着两张以上截图时右键多一节「全部存储（N 张）」，一张张存进截图文件夹、最后说一句（同截图历史多选的「存储 N 项」，`SaveManyAsync`） | 小 |

### 抢先体验（E）

| # | mac 做了什么 | Windows 现在 | 怎么做 | 规模 |
|---|---|---|---|---|
| E1 | 设置 › 关于「抢先体验」（默认关）：「先收到还没正式发布的版本」 | 没有 | 关于页「在后台下载新版本，退出时安装」下面一个勾选框，副标题同 mac；`Settings.UpdateEarlyAccess`，键 `updateEarlyAccess`；设置索引 `about.earlyAccess`（id、关键词同 mac） | 小 |
| E2 | 开着时清单之外再读 releases 列表、连预发布一起挑版本号最大的，和清单那份取新的；列表没读成用清单那份；关着时和以前逐字一样 | 只认正式版（API 那条路跳过预发布） | Core `UpdateReleases.LatestAsync` / `Pick`（纯函数，单测照 mac `earlyAccessAlsoPicksPrereleases`）；**只认 `windows-v*`**（mac 的预发布、挂清单的 `windows-update` 都不算）；`UpdateService.CheckAsync` 换成调它 | 小 |
| E3 | 查的途中拨了开关按新口径重查；关着时显示、下载、退出时安装都把预发布当没有；关掉时扔掉发现的、下好的预发布，再查一次 | — | `UpdateReleases.SettledAsync`；`OfferedVersion` / `AutoUpdater.StartAsync` / `InstallReadyOnExit` 按 `Counts` / `InstallsPrepared`；`ShellRuntime` 存设置后看到它变了调 `UpdateService.EarlyAccessChanged`（设置页、同步、导入都走这里）→ `AutoUpdater.DropPrerelease`（正在后台下的预发布取消、下好的删掉） | 小 |
| E4 | `isNewer` 认「-」后缀（同号正式版 > 预发布，后缀按数字比） | 按 `System.Version` 比，带后缀的 tag 认不出 | `UpdateReleases.IsNewer`（单测照 mac 的 12 条）；正在跑的版本读 exe 的 ProductVersion（去掉「+提交号」，留「-beta.1」）；解压出来的包按「-」前面那段核版本（程序集版本只有这一段）；关于页的版本胶囊、「已更新到」写带后缀的 | 小 |
| E5 | 只有清单那份胜出才记住站点（国内记着的 GitCode 别被换掉） | — | Windows 不记站点（`_fromGitCode` 只管限流时「打开发布页」去哪）：清单没读到时去 GitHub、读到 GitCode 那份时去 GitCode，列表胜出不改它 | — |
| E6 | 跟着同步和导出走；导入会把它打开时，导入前橙字说「会打开抢先体验」 | — | 同步表 Shared 加 `updateEarlyAccess`（导出自动带上，R84）；`ImportReview.Warnings` 加一条（文件里 `pref:updateEarlyAccess` 是 `"true"`、本机关着时） | 小 |
| E7 | 预发布怎么发（build-dmg.sh、AGENTS 写了） | — | `build-release.ps1` 文件头：Version 写 `0.7.0-beta.1`、`gh release create windows-v0.7.0-beta.1 --prerelease --latest=false`、**不传** `windows-update.json`、不搬 GitCode；`AGENTS.md`「版本和发布」一句 | 小 |

## 2. 替用户定的

1. **没有绳子和物理，一张卡一扇不透明的小窗，排成一条直线**（mac 是整块透明的面板上一根会晃的绳子）：透明的大窗在用户的机器上是白的（MAC-DIFF、PLAN-v27 的轻提示改小窗就是因为这个），
   挡在屏幕顶上的一整条白会盖住别的程序；所以每张卡自己是一扇 DWM 圆角 + 系统阴影的小窗（同角落缩略图），绳子画不出来，卡片也就不跟着绳子垂、不歪。夹子画在卡片里面那一截。
2. **出来的触发是屏幕最上沿 2 个像素停 0.3 秒**（mac 是菜单栏那一条）：Windows 没有菜单栏。只认最上沿两行，最大化窗口的标题栏、标签页照常用；鼠标往上甩到顶点标签页时停够 0.3 秒会出来，
   离开 0.4 秒收；卡片从工作区顶上往下 8 开始，不挡最上面那一行，点标签页不受影响。
3. **看指针靠轮询**（mac 是全局的鼠标移动监听，不轮询）：Windows 没有只听移动、不吞点击的办法（贴顶边的感应条会吃掉最大化窗口顶上那一行的点击，低级鼠标钩子要单独的线程）；
   挂着东西时每 150 ms 一次（出来时 100 ms），什么都没挂时不跑，「空闲 CPU 为 0」照旧成立（`ponytail:`，要省就换成钩子线程）。
4. **中间那一段固定留 220**（mac 按刘海宽，没刘海也至少 220）：给「提示显示在：屏幕顶部」的胶囊让位；提示在底部时这段也空着（排法简单、和 mac 一个样子）。
5. **收着时小窗留着不关**（mac 空闲回收时放掉面板）：再出来不用重建 8 扇窗口；取下、换了落点、关了截图时才关（`ponytail:`）。
6. **拖到回收站不取下**（mac 拖到废纸篓 = 取下，只许拖临时那份）：WinUI 的拖放结束时给不出「扔进回收站」，而且拖的有时就是用户存的那个文件；点 ✕ 取下。
7. **「全部存储」**是 Windows 多出来的（C7），照拍板的「一起存」。
8. **压缩出来的那段照样有「压缩」**（mac 没有）：同 Windows 截图历史的右键（原来就这样）。
9. **卡片上没有 mac 的「修剪」「转文字」**：Windows 没有（转文字 PLAN-v29 W1 不跟；修剪 mac 用的是 QuickTime Player）。
10. **Windows 的预发布版本号**写成 `0.7.0-beta.1`（同 mac），程序集版本是 `0.7.0`：解压出来的包只核「-」前面那段（同一个核心号的两个预发布分不出，包和 release 的对应靠 sha256，`ponytail:`）。
11. **预发布只从 GitHub 来**（同 mac 的 ponytail）：清单只给正式版、GitCode 镜像没有预发布，国内打不开 GitHub 的人开着也只收到正式版。
12. **「有新版本」提示在预发布时多「（抢先体验）」几个字**（mac 的岛上没区分）：一眼看出这一版还没正式发布。
13. 截图自检（`--ui-snapshots`）**没加晾衣绳**：要截先把落点改成晾衣绳、截几张图，手动截那一排（同 PLAN-v31 的插件页）。

## 3. 没做的

- mac 的绳子物理（verlet 的绳子、落下来咬住、取下回弹、卡片跟着摆）：见 §2 第 1 条。
- 新功能标记（WhatsNew）：没挂，主会话发版时挑。
- 抢先体验只是开关和更新检查：**Windows 还没发过预发布**，第一次发的时候照 `build-release.ps1` 文件头那一段走，先在测试档里用 `KITTY_UPDATE_FEED` 指一个带 `"prerelease": true` 的本地列表试一遍（HANDTEST 2630）。

## 4. 更新日志（主会话收进 `changelog.json` 的 0.6.0）

```json
{ "type": "feat", "text": "截完图放哪多了一档「挂到晾衣绳上」：截完的图、录完的视频挂在屏幕顶上排成一排，鼠标停到屏幕最上沿就出来；单击拷贝、双击改标注、拖出去发一份，右键还能存储、共享、钉图、全部存储；取下不删历史，最多 8 张" },
{ "type": "feat", "text": "设置 › 关于加了「抢先体验」：打开后也会收到还没正式发布的测试版本；关掉时已经发现、下好的测试版本不再装" }
```

summary 里可以加一句：「截图多了晾衣绳，关于页加了抢先体验」。
