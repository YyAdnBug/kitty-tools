# AGENTS.md

`macos` 分支（mac 原生版主线；2026-09-27 由 `macos-native` 改名 main，2026-10-30 再改名 macos，`main` 从此只放 README 和截图）的 agent 项目指引（Codex 直接读；Claude Code 经 `CLAUDE.md` 导入）。常驻红线在 `.claude/rules/mac-native.md`。

## 项目概述

**kitty-tools 原生 macOS 版**：Swift 6 + SwiftUI / AppKit 写的纯原生菜单栏工具，替代 Tauri 版的 macOS 端；基本自用，发布包以 Apple 芯片（arm64）为主，Intel 能自己编、能出 `_x86_64` 包（2026-11-16 收 PR #21，mac-native §2），最低 macOS 15.0。

- **入口**：左键点菜单栏图标是主界面（`Shell/HomePanel.swift`，全部功能一格一格摆着），右键 / ⌃点是菜单（0.7.0，PLAN §10「主界面」）。
- **功能**（括号里是加进来的版本；每个都能在 设置 › 通用 › 功能 里整个关掉或移除，`Shell/Feature.swift`；新装开剪贴板、启动器、翻译、截图、录制（录制是 2026-11-27 产品体检 A5 并进来的），插件都不添加，侧栏分组、关着的标「已关闭」，PLAN §10「功能管理」；2026-11-13 起只有剪贴板、启动器、翻译、截图、录制是功能，便签、提醒、状态屏、启动台、程序坞预览、访达右键、保持唤醒、刘海岛（点刘海那一张、两边的活动、系统提示；岛上的提示不算）、触控板手势（三到五指的轻点、双击、长按，四个角的轻点、双击，能发快捷键、系统动作、只在某个 App 里做，四条边的滑动调亮度 / 音量、切换 App、快进快退，滑着时指针钉住（第六处事件拦截，2026-11-30），issue #59，`TrackpadGestures/`）是插件，PLAN §10「插件与保持唤醒」）：
  - 剪贴板历史 `Clipboard/`（0.1.0）
  - 翻译 `Translate/`：划词 / 输入 / 复制即译 / 截图翻译（0.1.0）
  - 启动器 `Launcher/`：⌥Space 的搜索框（0.1.0）；脚本命令（0.8.0，2026-11-07：一个脚本一条命令、9 个自带脚本（下一版起 awake 换成保持唤醒插件，剩 8 个）、设置里「命令」表改别名和开关，PLAN §10「脚本命令」，单测 `ScriptCommandTests`、截图自检 `SnapshotProbeTests/launcherScripts()`）
  - 截图 `Screenshot/`：框选、标注、识字、钉图、长截图（0.1.0）；录屏、录音（0.3.0）；截图历史、长图标注（0.7.0）
  - 状态屏 `StatusScreen/`：盖住所有屏幕显示告示、拦住键盘鼠标（0.4.0）
  - 便签 `Notes/`：屏幕边缘的便签，⌥N 快速记一条（0.5.0）
  - 启动台 `Launchpad/`：复刻 macOS 15 的全屏图标网格，只在 macOS 26 起出现（0.6.0）
  - 程序坞预览 `DockPreview/`：停在程序坞图标上弹出它所有窗口的缩略图，默认关（0.7.0）
  - 晾衣绳 `Screenshot/Clothesline*.swift`：截完图挂到屏幕顶上的绳子，和右下角的缩略图二选一（0.7.0）
  - 提醒 `Reminders/`：一次 / 每天 / 每周 / 每月 / 每隔一阵的定时提醒，刘海岛、边框、全屏或直接进入状态屏，启动器里一句话建（2026-11-04 立项，三批在 `reminder-wip` 做完，PLAN §10「提醒」）
  - 保持唤醒 `KeepAwake/`（**第一个插件**，2026-11-12 做好；0.9.0 发布前拆出去，2026-11-16 回到下一版，自带的 awake 脚本随之删掉）：手动开一段（无限期 / 30 分钟–5 小时 / 到某一刻）或按时段自动开，`ProcessInfo.beginActivity`；菜单栏、主界面、启动器「awake 2小时」、全局快捷键。**以后新的大模块都做成内置插件**：新装升级都默认不添加，在 设置 › 通用 › 功能 下面的插件卡片里添加（规矩在 mac-native §1「插件」，PLAN §10「插件与保持唤醒」）
  - 全局同步（设置 › 通用「同步」）：同步文件夹，便签（0.6.0）之外设置、快捷键、片段和收藏等也能同步（0.7.0）；能直接连 WebDAV 服务器（0.9.0，issue #18：本机一份镜像、pull → 照文件夹同步合 → push，`Notes/NoteSyncServer.swift`，PLAN §10「WebDAV 同步」）
  - 刘海岛交互：提示能悬停展开、带按钮，点刘海叫出最近的提示（0.7.0）；刘海岛扩展（下一版，2026-11-12 立项照 Atoll 拍板、11-13 开工，`island-atoll-wip`，PLAN §10「刘海岛扩展」）：录制计时、长任务、提醒倒数这类「活动」收起时挂在刘海两侧的耳朵上（`Shell/IslandActivity.swift`），没刘海时挂菜单栏，设置 › 刘海岛（PR #17）能调快捷动作、关掉点刘海、开系统提示；新 MacBook Pro 的系统灵动岛上让位
  - 访达右键 `FinderMenu/` + 扩展 target `macos/KittyToolsFinder/`：访达右键第一层的「拷贝路径」「在“X”中打开」「新建文件 ▸」，加上右键扩充的拷贝名称、移动到 / 复制到、剪切 / 粘贴、压缩 / 解压到这里、修复乱码文件名（这几项默认开）和替身到桌面、显示隐藏文件、隐藏 / 扩展名、拷贝哈希、彻底删除、识别二维码（issue #109）（默认关）；另有「在访达里用 ⌘X 剪切、⌘V 移动」（第四处事件拦截，开关默认关，2026-11-18 issue #33，`FinderMenu/FinderKeys.swift`）。2026-12-09「访达右键下一版」起每一项三选一「第一层 / 收进「Kitty Tools ▸」/ 不显示」（`FinderMenuItem`；默认第一层是按类型才出的那一项 + 新建文件、拷贝路径、移动到、压缩为），设置页是菜单预览 + 每项一行，图片右键多「翻译图中文字」「钉到屏幕」，移动 / 复制到列插着的外接盘；2026-12-31 起能按快捷键在鼠标旁边弹出同样的几项（iCloud、网盘的文件夹里系统不给右键菜单）、选中时也能新建文件、列自己的脚本（脚本开头写 `@kitty.finder`，issue #126）；整个功能默认关（下一版，2026-11-08 立项，`finder-wip` 分批做；扩展只画菜单、开沙盒、Swift 5 语言模式，规矩在 mac-native §2 §3 §6，PLAN §10「访达右键」）
- **版本**：已发布到 0.10.0（latest，2026-11-18：英文界面、四个新插件、刘海岛认系统的专注模式和一批新开关、翻译 30 种语言等，PLAN §12；0.9.0 是 2026-11-14、0.8.1 是 2026-11-10）。各版真机手测都没走完。
- 现状、待手测、下一步看 PLAN §12（各族立项日期、批次进度的原文在 §12「各族进度摘要（原 AGENTS 项目概述）」）；发版前走的「真机回归清单」和正在验收的那一轮手测看 `macos/HANDTEST.md`（到 2026-10-30 的发版冒烟清单和各批手测原样归档在 `macos/docs/archive/HANDTEST-2026-10.md`，编号不变，代码注释、规则里「HANDTEST X 第 N 条」都指那里）；拍板和每族的规矩看 PLAN §10 和对应的 `mac-*` 规则。
- Bundle ID `com.yy.kitty-tools.native`（Debug `com.yy.kitty-tools.native.dev`），不再改（改了会丢偏好、钥匙串和授权）；产品名 / .app 名 `Kitty Tools`（Debug `Kitty Tools Dev`）。和 Tauri 旧版同名：安装前先删掉 /Applications 里旧版的 `Kitty Tools.app`。
- **规格**：各 `mac-*` 规则（界面与动效按 `mac-whisker`）+ 对标产品（启动器 Alfred / Raycast、翻译 Bob、截图 iShot / CleanShot、录屏 CleanShot / ⌘⇧5、录音 QuickTime / iShot、剪贴板 Paste）。`macos/PLAN.md` 只留仍有效的（§2 技术栈、§4 架构与文件表、§8 打包、§10 约束与决定、§11 实现原则与旧逻辑问题、§12 现状），历史在 `macos/docs/archive/`。
- **Windows 原生版**在 `windows` 分支的 `windows/`（C# + WinUI 3；本分支里的 `windows/` 是 0.6.0 时的旧快照，别在这里改）：规矩和方案在那边的 `windows/AGENTS.md`、`windows/PLAN.md`。本文件其余部分和 `.claude/` 里的规则只管 `macos/`；Windows 的提交写成 `<type>(win): …`，release 不标 latest。

## 技术栈

- Swift 6.2，Swift 6 语言模式，默认 `MainActor` 隔离 + approachable concurrency。
- SwiftUI（`MenuBarExtra`、`Form`、`@Observable`）+ AppKit（`NSPanel` 浮层、设置窗）。
- 系统 libsqlite3、钥匙串、Carbon 热键、AX、Vision、NaturalLanguage 等 Apple 框架，完整清单见 PLAN §2。
- 界面文字：String Catalog（`Resources/Localizable.xcstrings`，开发语言 zh-Hans、中文原文当 key），先支持英文（2026-11-15 立项，分支 `i18n-wip` 第 0–9 批做完，随 0.10.0；做法和术语表 `macos/TRANSLATION.md`）。
- 第三方依赖：运行时 0 个，开发期 0 个。
- Xcode 26.3 工程，构建设置全在 xcconfig；`hdiutil` 打 DMG；Apple Development 签名（Team `HTX9F4KG39`），不公证。

## 目录结构

```
macos/                       # 本分支唯一开发区
├── KittyTools.xcodeproj/    # 共享 scheme：KittyTools
├── KittyTools/              # 同步文件夹：App/ Shell/ Storage/ Clipboard/ Translate/ Launcher/ Launchpad/ Screenshot/ StatusScreen/ Notes/ DockPreview/ Reminders/ FinderMenu/ Settings/ Resources/
├── KittyToolsFinder/        # 访达扩展 target（2026-11-08，第十一族「访达右键」）：只画菜单，动作用 App 的网址交给 App
├── KittyToolsAsk/           # 命令行小工具 target（2026-12-28，#113「外部的提问」）：嵌在 Contents/Helpers/kittytools，别的程序运行它、等岛上点了哪个按钮
├── KittyToolsLaunchpad/     # 启动台的程序坞入口 target（2026-12-14，#93）：嵌在 Contents/Helpers/ 的 Kitty Launchpad.app，只把 <App id>://launchpad 交给包着它的 App
├── KittyToolsNowPlaying/    # 正在播放的 XPC 服务 target（2026-11-13，刘海岛扩展第 2 期）：bundle id com.apple.kittytools.nowplaying，只读 MediaRemote、替 App 发播放命令
├── KittyToolsTests/         # 纯函数单测（Swift Testing），M2 起建
├── Config/                  # Base/Debug/Release.xcconfig、Info.plist（局部）、Secrets.xcconfig（不入库）
├── build-dmg.sh             # 打包：archive → 自检 → DMG + App 内更新用的 zip → notes
├── publish-gitcode.sh       # 发版后把 GitHub 上的 release 原样搬到 GitCode 镜像（国内用户）、换上那边的更新清单
├── publish-homebrew.sh      # 正式版发完后把 tap 仓库 YyAdnBug/homebrew-kitty-tools 的 Cask 升到这一版（默认只预览，--publish 才写）
├── sign-manifest.swift      # Windows 更新清单的签名（P-256，私钥只在钥匙串）：new-key / public-key / sign，publish-gitcode.sh 调
├── sync-strings.sh          # 构建一遍、把代码里能本地化的字面量并进 String Catalog（xcstringstool sync）
├── TRANSLATION.md           # 多语言：代码怎么写、每批的流程、英文口径、术语表、不翻的清单
├── status-emoji.swift       # 状态屏打进包里的那几个动画表情（自带的状态和示例提醒用的 + 眼睛）：下载好的动画 PNG → Resources/status-emoji-*.heics（只用 ImageIO）；别的在 release emoji-pack-1，用到时下载
├── emoji-pack.swift         # 动画表情包：Fluent 动画全部 746 个 → 上传到 release emoji-pack-<版本> 的 HEICS + Resources/emoji-pack.json 对照表（中文名用 CLDR）+ 同一个 release 上的缩略图包 emoji-thumbs.pack
├── brand-icons.swift        # 品牌图标：角色「探头」的 App 图标 AppIcon.icon（分层）+ 平面 AppIcon 10 张（给 Windows）+ ColorIcon16 / 20 + 菜单栏剪影 StatusIcon + DMG 背景（CoreGraphics 生成）
├── .swift-format
├── PLAN.md                  # 仍有效的方案：§2 技术栈、§4 架构与文件表、§8 打包、§10 约束与决定、§11 实现原则、§12 现状与下一步
├── HANDTEST.md              # 真机回归清单（约 40 条，发版前走）+ 正在验收的那一轮手测（新的手测加在这里；旧条目在 docs/archive/HANDTEST-2026-10.md）
└── docs/archive/            # PLAN 挪出去的迁移期历史和已完成批次的实现记录、HANDTEST-2026-10.md（旧的冒烟清单和各批手测）（原样，只查不改）
icons/                       # 功能图标：mac 和 Windows 共用的 27 个 SVG（2026-11-04 加的 kitty.reminders 还没在 windows 分支上生成）（feature/kitty.*.svg）+ 生成脚本 build-icons.swift
.claude/rules/mac-native.md  # 常驻红线（Claude 每次会话自动加载）
.claude/skills/mac-*/        # 按需技能：SKILL.md（触发描述 + 红线速查）+ rule.md（正文）；mac-whisker 另有各界面的 <界面>.md
```

新文件放哪、叫什么，照 PLAN §4 的文件表；一个概念一个文件，不预建空目录。

## 常用命令（仓库根目录执行）

```bash
# 构建 / 单测（联网冒烟：前面加 TEST_RUNNER_KITTY_LIVE_TRANSLATE=1，会真请求内置智谱；
# 菜单开着时热键自检：TEST_RUNNER_KITTY_LIVE_HOTKEY=1 跑 HotKeyMenuTests，会弹真菜单、发合成按键（还有录屏倒数的临时 Esc：屏外面板短暂当 key；
# 录屏显示按键靠的两条系统行为：热键 keyDown 监听收不到、本进程发的合成按键不进胶囊，会向前台 App 发一次没人用的 ⌃⌥⇧⌘F19）；
# 应用内更新整条链路：TEST_RUNNER_KITTY_UPDATE_ZIP=<build-dmg.sh 出的 _arm64.zip 绝对路径> 跑 UpdaterTests，只替换临时目录里的假 App）
xcodebuild -project macos/KittyTools.xcodeproj -scheme KittyTools build
xcodebuild -project macos/KittyTools.xcodeproj -scheme KittyTools test

# 录屏 / 录音实录自检（要「屏幕录制」授权；会录下当前屏幕、闪色块窗口、铺一块滚动大面板约 30 秒、放几声提示音；目录写绝对路径，
# 整屏原始视频留在里面，看完删；报告在 <目录>/report.md）。麦克风几项另加 TEST_RUNNER_KITTY_LIVE_RECORD_MIC=1，闪退两步走 _KILL=1 / _INSPECT=1。
# 只验某块产品代码就 -only-testing 到单个函数，如 'KittyToolsTests/RecordingProbeTests/screenRecorderTake()'：各函数验什么、要不要 _MIC
# 见 RecordingProbeTests.swift 文件头；文件头没写的 formatTake(_:)（清晰度 / 编码各录约 2 s、再各压缩一遍，第二轮体检第 5 批）不用 _MIC
TEST_RUNNER_KITTY_LIVE_RECORD_DIR=/tmp/kitty-record xcodebuild -project macos/KittyTools.xcodeproj -scheme KittyTools \
  test -only-testing:KittyToolsTests/RecordingProbeTests

# 多语言：把新写的界面文字并进 String Catalog（构建一遍再 xcstringstool sync；Xcode 打开工程时自己做）。填完英文再跑一次收拾格式
macos/sync-strings.sh macos/build/dd-strings
# 英文界面的截图自检：任意截图自检函数加 -testLanguage en -testRegion US（单测宿主平时固定简体中文）
TEST_RUNNER_KITTY_SNAPSHOT_DIR=/tmp/kitty-shots-en xcodebuild -project macos/KittyTools.xcodeproj -scheme KittyTools \
  test -testLanguage en -testRegion US -only-testing:'KittyToolsTests/SnapshotProbeTests/home()'

# 核对关键构建设置（期望 6.0 / 15.0 / NO / MainActor）
xcodebuild -project macos/KittyTools.xcodeproj -scheme KittyTools -configuration Release -showBuildSettings \
  | grep -E '^ *(SWIFT_VERSION|MACOSX_DEPLOYMENT_TARGET|ENABLE_APP_SANDBOX|SWIFT_DEFAULT_ACTOR_ISOLATION) ='

# 格式：lint 无输出才算通过；format 就地改写
xcrun swift-format lint --strict -r macos/KittyTools
xcrun swift-format format -i -r macos/KittyTools

# 界面截图自检：屏幕外渲染各状态（含深色）为 PNG，不弹窗、不抢键盘（整套约 8 分钟、CPU 占用高，用户在用电脑时别反复跑；
# 只改了一族界面就再加 TEST_RUNNER_KITTY_SNAPSHOT_ONLY=clip-,launcher-（只出文件名以这些前缀开头的图，一两分钟）；
# 只改了状态屏就只跑它那一个函数，几秒钟：-only-testing:'KittyToolsTests/SnapshotProbeTests/statusScreen()'；
# 设置 › 状态屏、快捷键页和速查表页头是 statusScreenSettings()，十几秒；选状态的面板是 statusPicker()；
# 便签（快速记一条、全部便签窗口连工具栏（列表视图 notes-window-*、便签墙 notes-wall-*）、正文里的任务和 Markdown、行距三档和代码块、纸色表、设置 › 便签、快捷键页 / 速查表 / 启动器里的三项）是 notes()，
# 不到一分钟，图都以 notes- 开头：-only-testing:'KittyToolsTests/SnapshotProbeTests/notes()'；
# 便签屏幕边缘那叠（药丸、标签列、预览卡、打开的便签、设置 › 便签「屏幕边缘」）是 notesDeck()，约一分钟，图以 notes-deck- 开头：-only-testing:'KittyToolsTests/SnapshotProbeTests/notesDeck()'；
# 浮动便签（浅深、固定 / 没固定、8 种纸色、最小尺寸、操作菜单、那叠里浮着那条的标签）是 notesFloat()，约半分钟，图以 notes-float- 开头：-only-testing:'KittyToolsTests/SnapshotProbeTests/notesFloat()'；
# 设置 › 通用「同步」那一节（没开、第一轮、好了、等确认、停了、升级上来的、便签关着、它在通用页里的位置）是 sync()，几秒，图以 sync- 开头；
# 提醒（设置 › 提醒的列表和详情、刘海岛上挂着的提醒、全屏提醒）是 reminders()，几秒，图以 reminders- 开头；
# 刘海岛显示在主显示器（没有刘海时画出来的刘海：耳朵、鼓起、提示、卡片、那一张、音量、「空闲时也显示」，垫一条假的菜单栏，浅 / 深）是 islandDisplay()，
# 几秒，图以 island-drawn- 开头：-only-testing:'KittyToolsTests/SnapshotProbeTests/islandDisplay()'；
# 程序坞预览（面板：程序坞在下 / 左、悬停、换行、没有屏幕录制授权、没标题；设置 › 程序坞预览）是 dockPreview()，十几秒，
# 图以 dock-preview- / settings-dock-preview 开头：-only-testing:'KittyToolsTests/SnapshotProbeTests/dockPreview()'）
TEST_RUNNER_KITTY_SNAPSHOT_DIR=/tmp/kitty-shots xcodebuild -project macos/KittyTools.xcodeproj -scheme KittyTools \
  test -only-testing:KittyToolsTests/SnapshotProbeTests

# 状态屏的事件拦截实机自检（按需，要「辅助功能」授权；**拦截是全吞的：建着的那约半秒里真实的键盘鼠标也会被吞**，跑之前
# 手离开键鼠，别反复跑。状态屏本身任何自动化都不许真的进入，见 mac-overlay-panel §11）
TEST_RUNNER_KITTY_LIVE_INPUT_BLOCK=1 xcodebuild -project macos/KittyTools.xcodeproj -scheme KittyTools \
  test '-only-testing:KittyToolsTests/StatusScreenTests/liveBlockSwallowsKeys()'

# 面板关闭淡出的屏上实录自检（按需，要「屏幕录制」授权；屏幕右下角闪两次小面板，逐帧看关闭时亮度不冒尖——改了 OverlayPanel.dismiss、
# 面板材质，或上 macOS 26 的玻璃分支后跑）
TEST_RUNNER_KITTY_LIVE_PANEL_FADE=1 xcodebuild -project macos/KittyTools.xcodeproj -scheme KittyTools \
  test -only-testing:'KittyToolsTests/PanelFadeTests/closingNeverBrightens(appearance:)'

# 启动台（第八族）：屏外渲染各状态，图以 launchpad- 开头（第一页、第二页、搜索、文件夹打开、抖动、拖动、设置页），
# 不到一分钟：-only-testing:'KittyToolsTests/SnapshotProbeTests/launchpad()'
# 启动台动画的屏上实录自检（按需，要「屏幕录制」授权；**屏幕左下角会出现一块 640 × 400 的窗口约 5 秒**，放在所有窗口后面、不当 key，
# 跑之前先跟用户说一声）：录文件夹开 / 关、进出抖动、让位的每一帧（PNG + report.md），查开关有中间帧、进出抖动不闪。
# 屏外截图画不出动画中途和离场视图的层次，改了启动台的动画后跑它
TEST_RUNNER_KITTY_LIVE_LAUNCHPAD_ANIM=/tmp/kitty-launchpad-anim xcodebuild -project macos/KittyTools.xcodeproj -scheme KittyTools \
  test -only-testing:'KittyToolsTests/LaunchpadAnimationLiveTests/recordAnimations()'

# 晾衣绳动作的屏上实录自检（按需，要「屏幕录制」授权；**真的晾衣绳会在主屏菜单栏下面出来约 15 秒、两张卡从下面飞上去**，
# 跑之前先跟用户说一声、期间别把鼠标挪到屏幕顶上）：飞两张、挂满 8 张、拷贝、取下、静下来、收起，逐帧 PNG + report.md，
# 量交接差、摆幅、停没停（验收数在 mac-overlay-panel §14）。改了 ClotheslineMotion / FlyCard 的弹道 / 绳子出来收起后跑它
TEST_RUNNER_KITTY_LIVE_CLOTHESLINE=/tmp/kitty-clothesline-live xcodebuild -project macos/KittyTools.xcodeproj -scheme KittyTools \
  test -only-testing:'KittyToolsTests/ClotheslineLiveTests/recordMotion()'
# 晾衣绳每帧主线程开销的探针（按需，屏外，几秒；grep「clothesline-probe」）
TEST_RUNNER_KITTY_CLOTHESLINE_PROBE=1 xcodebuild -project macos/KittyTools.xcodeproj -scheme KittyTools \
  test -only-testing:'KittyToolsTests/ClotheslineProbeTests/measure()'
# 大图飞上晾衣绳时主线程卡多久（按需，grep「clothesline-hitch」）：值 costs 只跑屏外那一半（几秒，单项耗时、飞行卡片第一帧）；
# 值 1 是屏上那一半——**主屏菜单栏下面出来一根真的晾衣绳约 25 秒、几张大图从屏幕中间飞上去，跑之前先问用户**，有「屏幕录制」授权时
# 另在内存里截一张主屏飞一遍（不存盘）。前后对比各用一个 -derivedDataPath（改前那份要用改前的源码编）
TEST_RUNNER_KITTY_LIVE_CLOTHESLINE_HITCH=1 xcodebuild -project macos/KittyTools.xcodeproj -scheme KittyTools \
  test -only-testing:'KittyToolsTests/ClotheslineHitchProbeTests/measure()'

# 卡顿实录（按需，2026-12-09 设置焕新 B5；苹果的口径：每秒卡住的毫秒数，< 5 好、5–10 要查、> 10 立即修）：用 xctrace 的
# Animation Hitches 模板挂到测试宿主录，**屏幕右下角会依次出现启动器、翻译浮窗、放大预览、钉图、设置窗，有刘海时长出岛，约 40 秒**，
# 不动鼠标键盘、不抢键盘焦点——跑之前先跟用户说一声；报告在 <目录>/report.md，trace 留着用 Instruments 看卡在哪
TEST_RUNNER_KITTY_LIVE_HITCH=/tmp/kitty-hitch xcodebuild -project macos/KittyTools.xcodeproj -scheme KittyTools \
  test -only-testing:'KittyToolsTests/HitchProbeTests/record()'

# 内存探针（按需，约 7 分钟，屏外量缓存 / 识字 / 各面板 / 回收接口各占多少；报告追加在 <目录>/report.md，用法和四个坑见测试文件头；
# 量面板的图层要再加 TEST_RUNNER_KITTY_MEMORY_PROBE_ONSCREEN=1：屏外的窗口系统不画图层，开了之后屏幕右上角有一块几乎透明的面板；
# 只量设置窗各页看两遍、关窗、放掉（约 3 分钟，-O 加 SWIFT_OPTIMIZATION_LEVEL=-O 和单独的 -derivedDataPath）：TEST_RUNNER_KITTY_MEMORY_PROBE_ONLY=settings）
TEST_RUNNER_KITTY_MEMORY_PROBE_DIR=/tmp/kitty-memory xcodebuild -project macos/KittyTools.xcodeproj -scheme KittyTools \
  test -only-testing:'KittyToolsTests/MemoryProbeTests/measure()'

# 识字速度探针（按需，几秒；grep「ocr-speed」：冷识 / 热识 / 放掉后再识 / 实况文本，和每步前后系统编好的模型缓存里几个文件。
# 值换成 purge 会中途照磁盘快满时系统的紧急清理删掉 Dev 版编好的模型，之后要现场重编半分钟，用法见文件头）
TEST_RUNNER_KITTY_OCR_SPEED_PROBE=1 xcodebuild -project macos/KittyTools.xcodeproj -scheme KittyTools \
  test SWIFT_OPTIMIZATION_LEVEL=-O -only-testing:'KittyToolsTests/OCRSpeedProbeTests/measure()'

# 剪贴板采集读大图的探针（按需，几秒；第四轮体检 F4②）：在一块自己起名的剪贴板上（不碰系统剪贴板、不进历史）放一张约 40 MP
# 的 PNG + TIFF，量主线程 data(forType:) 读 .png / .tiff 各多久（本进程写、另一个进程写、只有 TIFF 三种），grep「clipboard-probe」；
# 2026-10-30 本机：另一个进程写的 87 MB PNG 第一次 10 ms、114 MB TIFF 18 ms。iPhone 传来的通用剪贴板量不到，看 HANDTEST
TEST_RUNNER_KITTY_CLIPBOARD_PROBE=1 xcodebuild -project macos/KittyTools.xcodeproj -scheme KittyTools \
  test -only-testing:'KittyToolsTests/ClipboardProbeTests/measure()'

# 便签「点另一条」的屏外量测（按需，约两分钟；300 条便签在屏外的全部便签窗口和屏幕边缘那叠里来回切，量到正文框排好的时间和
# 主线程 CPU，结果 grep「notes-probe」；用法和拿 sample 看主线程的循环模式见测试文件头。前后对比用同一种构建）
TEST_RUNNER_KITTY_NOTES_PROBE=1 xcodebuild -project macos/KittyTools.xcodeproj -scheme KittyTools \
  test -only-testing:'KittyToolsTests/NotesProbeTests/switching()'

# 便签第 8 批的量测（按需；1 MB 每行带颜色的正文 vs 没颜色，打一个字 / 挪光标；300 条便签 50 张图导出再导回；
# 结果 grep「notes-probe batch8」；和上面那个探针分开开关）
TEST_RUNNER_KITTY_NOTES_COLOR_PROBE=1 xcodebuild -project macos/KittyTools.xcodeproj -scheme KittyTools \
  test -only-testing:'KittyToolsTests/NoteBatch8ProbeTests/measure()'

# 便签正文编辑器的随机探针（按需；改了正文的排法——NoteStyles.apply、NoteTextView.restyleEdited / syncMarkers、roleChanges、
# 加跨行的语法——先跑：屏外一个真的 NoteTextView 随机打字、加标记、改围栏、撤销重做、组字、换设置、外面换正文，每步和整篇排一遍
# 逐字比；步数随便给，2 万步 Debug 约半分钟，差异写在失败信息里；另可加 TEST_RUNNER_KITTY_NOTES_FUZZ_SEED=<起始种子> 换一批）
TEST_RUNNER_KITTY_NOTES_FUZZ=20000 xcodebuild -project macos/KittyTools.xcodeproj -scheme KittyTools \
  test -only-testing:'KittyToolsTests/NoteEditorFuzzTests/randomEditsMatchWholeText()'

# 全局同步里一条一条的数据的随机测试（三台随机加改删合、读到旧文件、钟快慢、退回、丢账本；默认 20 个种子约 9 秒随全量跑，
# 按需加大，2000 个种子约 15 分钟；另可加 TEST_RUNNER_KITTY_SYNC_RECORDS_FUZZ_SEED=<起始种子>）
TEST_RUNNER_KITTY_SYNC_RECORDS_FUZZ=2000 xcodebuild -project macos/KittyTools.xcodeproj -scheme KittyTools \
  test -only-testing:'KittyToolsTests/SyncRecordsFuzzTests/randomOperationsConverge()'
# 全局同步一轮的主线程耗时探针（按需，Debug 约 3 分钟，临时目录里三台、便签 1000 / 5000 条、片段几千条，grep「sync-probe」：
# 没变的一轮、新的一台加入的第一轮、拆开的各步；改设置的那一下是 settingsChanges()，几秒）。-O 的数加
# SWIFT_OPTIMIZATION_LEVEL=-O SWIFT_COMPILATION_MODE=wholemodule 跑（换一个 -derivedDataPath，免得来回全量重编）；数在测试文件头
TEST_RUNNER_KITTY_SYNC_PROBE=1 xcodebuild -project macos/KittyTools.xcodeproj -scheme KittyTools \
  test -only-testing:'KittyToolsTests/SyncProbeTests/measure()'
# 程序坞预览的本机探针（按需，几秒；只读：不动屏幕、不切 / 关窗口，会把开着的窗口截进内存、不存盘；测试宿主 = Dev 版，
# 有辅助功能 / 屏幕录制授权才量得全；grep「dock-probe」：私有接口在不在、程序坞结构、列窗口 / 截缩略图耗时、全透明的几扇）
# 面板占多少内存（同一个开关，屏上量：**屏幕右上角有一块透明度 0.02 的面板约两秒**，不接鼠标；grep「dock-probe memory」）：
# -only-testing:'KittyToolsTests/DockPreviewMemoryProbeTests/memory()'
TEST_RUNNER_KITTY_DOCK_PROBE=1 xcodebuild -project macos/KittyTools.xcodeproj -scheme KittyTools \
  test -only-testing:'KittyToolsTests/DockPreviewProbeTests/measure()'

# 切到别的桌面上的窗口跟没跟过去的屏上自检（按需，约 30 秒，要测试宿主有「辅助功能」授权；**跑之前先问用户**、手离开键鼠）：现编一个小程序在
# 屏幕左下开两扇小窗口、其中一扇进全屏，**真的在两个桌面之间来回切约 8 次**，每种情况先按原来的做法切、再走产品里的 focus；grep「window-follow」。
# 改了 DockPreview/WindowFollow.swift、WindowServer.bringToFront 后、每个 macOS 大版本跑一遍
TEST_RUNNER_KITTY_LIVE_OTHER_DESKTOP=1 xcodebuild -project macos/KittyTools.xcodeproj -scheme KittyTools \
  test -only-testing:'KittyToolsTests/WindowFollowTests/liveReachesOtherDesktops()'

# 刘海岛的正在播放：经包里真的 XPC 服务读回来的实机自检（按需，不到一秒；不出声：测试宿主用 MPNowPlayingInfoCenter 把自己挂成
# 「正在播放」，系统控制中心里会短暂出现「Kitty 探针曲目」；读、封面、发「切换」、跳到某一秒、暂停都过一遍）。改了 KittyToolsNowPlaying/ 或
# Shell/NowPlaying.swift 后跑；每个 macOS 大版本也跑一遍（27 上封面的拿法已经变过一次），探针报告在 macos/build/research/now-playing-2026-11-13/
TEST_RUNNER_KITTY_LIVE_NOW_PLAYING=1 xcodebuild -project macos/KittyTools.xcodeproj -scheme KittyTools \
  test -only-testing:'KittyToolsTests/NowPlayingTests/liveRoundTrip()'

# 刘海岛跳动条听声音的实机自检（按需，约 10 秒，要测试宿主有「系统录音」授权，第一次会弹框、最多等 60 秒；**跑之前先问用户**）：
# 小声放一段系统自带的铃声、屏幕左下角一块 18 × 14 的小窗口、屏幕角上出现系统的录音标记，看五根条动没动、放手后关没关掉；
# grep「live-bars」。改了 Shell/AudioLevels.swift、AudioBands.swift 后、每个 macOS 大版本跑一遍
TEST_RUNNER_KITTY_LIVE_BARS=1 xcodebuild -project macos/KittyTools.xcodeproj -scheme KittyTools \
  test -only-testing:'KittyToolsTests/AudioLevelsTests/liveListens()'
# 静了一阵再出声条接不接着跳（同一个开关，约 45 秒，放一段现做的、几乎听不见的声音）：
# -only-testing:'KittyToolsTests/AudioLevelsTests/liveComesBackAfterSilence(startsSilent:)'

# 音量 / 亮度键换成刘海岛提示的实机自检（按需，不到一秒，要测试宿主有「辅助功能」授权；不出声）：真的建事件拦截，发一个
# **合成**的「音量+」，看它被吞掉、只走了我们自己的一格、岛上有那一行；**系统音量会临时变一格，测完恢复**。改了
# Shell/MediaKeys.swift、OutputVolume、DisplayBrightness 后跑。自检里只发会被吞掉的键（发带 ⌥ 的，系统会真的打开系统设置）
TEST_RUNNER_KITTY_LIVE_MEDIA_KEYS=1 xcodebuild -project macos/KittyTools.xcodeproj -scheme KittyTools \
  test -only-testing:'KittyToolsTests/MediaKeysTests/liveSwallowsVolumeKey()'

# 访达里 ⌘X / ⌘V 靠的那条系统行为的实机自检（按需，不到一秒，要测试宿主有「辅助功能」授权；测试宿主别在前台）：在会话层加了注解的
# 那一点建拦截，发两次带记号的合成 ⌃⌥⇧⌘F19（自己吞掉，到不了任何 App），看事件上「要送去的进程」——平常是前台 App，
# **一块屏幕外的不激活面板当 key 的约半秒里**是本进程（这半秒里真的按键会落到它上面，手离开键盘）；最后只读地问一次访达的焦点元素
# （grep「finder-keys」）。改了 FinderMenu/FinderKeys.swift 后、每个 macOS 大版本跑一遍。别的 App 的不激活面板正当着 key 时第一步对不上
TEST_RUNNER_KITTY_LIVE_FINDER_KEYS=1 xcodebuild -project macos/KittyTools.xcodeproj -scheme KittyTools \
  test -only-testing:'KittyToolsTests/FinderKeysTests/liveTargetsKeyWindowOwner()'

# 平滑滚动插件的实机自检（按需，约 3 秒，要测试宿主有「辅助功能」授权；**跑之前先问用户**）：真的起滚动线程、建事件拦截（探针模式：
# 真的滚轮原样放过），发几个带记号的合成滚轮，量第一帧多快、一共滑多远、帧在不在那一格的位置、注解的那一点上有没有目标进程（issue #50）、主线程卡半秒时帧还出不出、停了线程退没退；帧也吞掉，
# 到不了别的 App。改了 SmoothScroll/ 后跑。另有只听不改的 record()：TEST_RUNNER_KITTY_SMOOTH_SCROLL_RECORD=<秒>，这几秒里
# 用真鼠标拨滚轮，打印系统给的行数 / 像素 / 定点（定「每行 40 点、一格至少一行」那两个数用）
TEST_RUNNER_KITTY_LIVE_SMOOTH_SCROLL=1 xcodebuild -project macos/KittyTools.xcodeproj -scheme KittyTools \
  test -only-testing:'KittyToolsTests/SmoothScrollTests/liveProbe()'

# 快捷键页「鼠标按键」的实机自检（按需，约两秒，要测试宿主有「辅助功能」授权；**跑之前先问用户**、手离开鼠标，issue #92）：真的建拦截
# （绑定在临时偏好域里），**屏幕左上角出现一块 40 × 40 的粉色小窗口**，往它上面发带记号的合成第 9 颗鼠标键：设了的吞掉、做一次，
# 修饰键对不上的、停着的、进程在停用名单里的放过去、由排在后面的探针拦截吞掉（一个都到不了窗口）。改了 Shell/MouseButtons.swift 后、
# 每个 macOS 大版本跑一遍
TEST_RUNNER_KITTY_LIVE_MOUSE_BUTTONS=1 xcodebuild -project macos/KittyTools.xcodeproj -scheme KittyTools \
  test -only-testing:'KittyToolsTests/MouseButtonsLiveTests/liveSwallowsBoundButton()'

# 剪贴板的片段展开：测试宿主（= Dev 版的授权）建得起哪一种事件拦截（只听的 / 不吞键的），建了马上撤、不发键，打印辅助功能和输入监控
# 给没给（按需，不到 1 秒）。真的打字展开在 macos/build/research/snippet-expand-2026-11-22/run.sh（探针自己的窗口，约 40 秒，
# 会临时切 ABC / 系统拼音再切回；跑之前先跟用户说）
TEST_RUNNER_KITTY_LIVE_SNIPPET_TAP=1 xcodebuild -project macos/KittyTools.xcodeproj -scheme KittyTools \
  test -only-testing:'KittyToolsTests/SnippetExpanderTests/liveTapKind()'

# 安全输入「帮我关掉」的实机自检（按需，每个浏览器约 10 秒，要测试宿主有「辅助功能」授权；**跑之前先问用户、手离开键鼠**）：在本机装了的
# 浏览器里各开一张临时本地测试页（一个空密码框，不输字）、按回车、切到访达，卡住了就走产品里的 SecureInputRelease.run，看关没关掉、
# 前台回没回来，最后核对是测试页才 ⌘W 关那一页；grep「secure-input-live」。值换成 safari / chrome 只测那一个
TEST_RUNNER_KITTY_LIVE_SECURE_INPUT=1 xcodebuild -project macos/KittyTools.xcodeproj -scheme KittyTools \
  test -only-testing:'KittyToolsTests/SecureInputReleaseLiveTests/releasesStuckBrowsers()'

# 刘海岛动画的掉帧探针（按需；**屏幕顶部正中会出现岛约 8 秒**，不动鼠标、不抢键盘）：measure() 挂显示链量主线程每拍的间隔，
# 分阶段（出现、悬停展开、收起、开 / 收那一张、进行中换成结果）报掉了几帧，grep「island-frames」；recording() 要 Dev 版有
# 「屏幕录制」授权，岛背后垫一块浅灰窗口逐帧抓刘海那一块，量形体的宽高（收起前停没停、换内容有没有先宽后窄、中途卡没卡），
# grep「island-shape」。改了岛的动画后前后各跑一遍
TEST_RUNNER_KITTY_ISLAND_FRAMES=1 xcodebuild -project macos/KittyTools.xcodeproj -scheme KittyTools \
  test -only-testing:'KittyToolsTests/IslandFrameProbeTests/measure()'

# 接拔显示器时刘海岛窗口的探针（按需，默认 90 秒，issue #84；**要用户在场插拔外接屏，跑之前先问**，指针别碰岛）：真的岛挂着耳朵，
# 只看不动，记每次屏幕参数通知、岛窗口每次挪动（AppKit 的 frame 和窗口服务器那边的位置）、最后在不在家；grep「island-screens」
TEST_RUNNER_KITTY_LIVE_ISLAND_SCREENS=/tmp/kitty-island-screens xcodebuild -project macos/KittyTools.xcodeproj -scheme KittyTools \
  test -only-testing:'KittyToolsTests/IslandScreensLiveTests/recordReconnect()'

# 边框提醒和刘海上那张卡的屏上探针（按需，约 50 秒，issue #51；**跑之前先问用户**、手离开键鼠）：真的岛 + 真的边框，
# 岛上几种状态 × 进出全屏空间（一扇测试窗口全屏六次）的动画中途到点 / 收起，报岛窗口在不在屏上、卡画没画出来（要「屏幕录制」授权）、
# 边框收没收干净；grep「reminder-glow」。改了 Island 的 pin / 窗口、ReminderGlow 后跑
TEST_RUNNER_KITTY_LIVE_REMINDER_GLOW=/tmp/kitty-glow xcodebuild -project macos/KittyTools.xcodeproj -scheme KittyTools \
  test -only-testing:'KittyToolsTests/ReminderGlowLiveTests/cardShowsWithGlow()'

# 访达右键新建文件后进入改名的是不是新文件的实机自检（按需，约 20 秒，要测试宿主有「辅助功能」授权；issue #34；**跑之前先问用户**、
# 跑的时候手离开键鼠；开始前就开着的访达窗口收尾时不关）：访达到前台，在临时文件夹里
# 分栏（两种位置）/ 列表 / 图标 / 画廊各新建一个，看进入改名的是新文件、别的没被改名，Esc 退出、关掉新开的窗口。改了
# NewFile.revealForRename / finderSelects、每个 macOS 大版本跑一遍（读的是访达的辅助功能结构）
TEST_RUNNER_KITTY_LIVE_FINDER_RENAME=1 xcodebuild -project macos/KittyTools.xcodeproj -scheme KittyTools \
  test -only-testing:'KittyToolsTests/NewFileTests/liveRenameLandsOnNewFile()'

# 截图框选里「在图上选字」的屏上探针（按需，约 5 秒；**跑之前先问用户**、手离开键盘）：真的遮罩窗口缩成屏幕左下角 1000 × 500 的一块、
# 当 key，事件用 NSApp.postEvent 走真的分发路径：字上拖选、空白处按下、⌘A、字上右键 / ⌃ 点、工具栏钮上右键、Esc 两下；grep「pick-text-live」
TEST_RUNNER_KITTY_LIVE_PICK_TEXT=1 xcodebuild -project macos/KittyTools.xcodeproj -scheme KittyTools \
  test -only-testing:'KittyToolsTests/ShotPickTextTests/liveRouting()'

# 框选遮罩「鼠标动一下」的探针（按需，屏外，几秒；grep「selection-probe」：放大镜采样、待选 / 框好 / 拖框时
# 设一次 mouse 各要多久。量的只是主线程的那一下——跟不跟手得真机看，鼠标移动事件是合并的，靠
# SelectionView.followPointer 那条显示链每帧补读光标位置）
TEST_RUNNER_KITTY_SELECTION_PROBE=1 xcodebuild -project macos/KittyTools.xcodeproj -scheme KittyTools \
  test -only-testing:'KittyToolsTests/SelectionProbeTests/measure()'

# 启动器路径模式的真机实测（按需，几秒，只读：Dev 版身份读本机真实的 ~、/、/Applications、/usr/bin、桌面 / 文稿（按开关挡住）等，
# 每个输入列了什么、读了多久写进 <目录>/report.md）
TEST_RUNNER_KITTY_LIVE_PATH=/tmp/kitty-path xcodebuild -project macos/KittyTools.xcodeproj -scheme KittyTools \
  test -only-testing:'KittyToolsTests/PathBrowserTests/liveRealFolders()'

# 流式翻译时每来一段字的主线程耗时探针（按需，屏外，不到一秒、不联网；grep「favorite-probe」：收藏状态那一查、浮窗更新一遍。
# 第五轮体检 P3 量的：4 张生成中的卡、32 KB 原文时那一查 0.1 ms，浮窗更新一遍中位 4.1 ms，收藏状态记下来以后 3.6 ms；
# 短原文都是 3.1 ms，大头是画卡片。探针的环境变量给一个绝对路径时另存一张浮窗的图）
TEST_RUNNER_KITTY_TRANSLATE_PROBE=1 xcodebuild -project macos/KittyTools.xcodeproj -scheme KittyTools \
  test -only-testing:'KittyToolsTests/TranslateFavoriteProbeTests/streamingCost()'

# 增量翻译和附加请求参数对着本机的假服务真跑一遍（按需，几秒，不用密钥、不连外网）：真的 URLSession、三种协议、翻着又接、503 重试、
# 截断。假服务在 windows 分支上（Python 标准库，只听 127.0.0.1），先起起来：
#   git show origin/windows:windows/tools/fake-ai-server.py > <临时目录>/fake-ai-server.py && python3 <那个文件> 18923
TEST_RUNNER_KITTY_LIVE_APPEND=http://127.0.0.1:18923 xcodebuild -project macos/KittyTools.xcodeproj -scheme KittyTools \
  test -only-testing:'KittyToolsTests/TranslateAppendLiveTests'

# 快捷键叫出翻译浮窗各段多久（按需，issue #81；每组要一个新进程，单独跑，几秒；grep「hotkey-probe」）：第一次呼出 / 再呼出 / 空闲回收之后、
# 语言检测第一次、划词后三张卡首帧；_PREWARM=1 先屏外预排再量，_ONSCREEN=1 面板摆在屏幕右上角（透明度 0.05）。另有 axRead()（AX 读
# 当前前台 App 选区多久，只记时间不记字）、copyWait()（⌘C 兜底剪贴板不变时白等多久，不发 ⌘C）。2026-12-09 的数在 PLAN §10 同名一节
TEST_RUNNER_KITTY_TRANSLATE_HOTKEY_PROBE=1 xcodebuild -project macos/KittyTools.xcodeproj -scheme KittyTools \
  test SWIFT_OPTIMIZATION_LEVEL=-O -only-testing:'KittyToolsTests/TranslateHotkeyProbeTests/measure()'

# 钉图边拖边缩放、拖边拖角改大小的屏上探针（按需，约 30 秒，要测试宿主有「辅助功能」授权；**跑之前先问用户**、手离开鼠标）：真的钉图依次摆在主屏中间，
# 从单独的线程发合成的按下 / 拖动 / 滚轮 / 抬起（光标会跟着走，跑完放回原处）：只拨、拖完再拨、边拖边拨、按住不动拨、带手势阶段的滚轮
# （鼠标工具的写法）、改大小（拖边、拖角、拖过头、按着 ⌥、带阴影的窗口截图）、有字的钉图空白处 / 字上 / 按着 ⌥ 拖；grep「pin-drag」。
# 值换成场景名里的字（逗号隔开，如「改大小」）只跑那几个。改了 PinPanel 的拖动、缩放、选字层后跑
TEST_RUNNER_KITTY_LIVE_PIN_DRAG=1 xcodebuild -project macos/KittyTools.xcodeproj -scheme KittyTools \
  test -only-testing:'KittyToolsTests/PinDragLiveTests/dragAndZoom()'
# 钉图边上换光标的屏上探针（按需，约 6 秒，另要「屏幕录制」授权；同样**先问用户**）：别的 App 在前台、钉图没点过时指针停在边上、角上、
# 中间、图外，和停在边上时关掉钉图，各拍一张只有钉图和光标的图放进 <目录>。靠私有属性，每个 macOS 大版本跑一遍
TEST_RUNNER_KITTY_LIVE_PIN_CURSOR=/tmp/kitty-pin-cursor xcodebuild -project macos/KittyTools.xcodeproj -scheme KittyTools \
  test -only-testing:'KittyToolsTests/PinDragLiveTests/cursorInBackground()'

# 长截图对着真 App 录帧再离线回放（按需，issue #57；要「屏幕录制」授权）：record() 用那个 App（默认 WPS，另加
# TEST_RUNNER_KITTY_LIVE_SCROLL_APP_BUNDLE=<bundle id>）打开自己生成的测试文档和表格，**会把光标挪到它的窗口中间、发合成滚轮约 2 分钟，
# 跑之前先问用户、手离开键鼠**；用户的聊天、文档一律不拍。帧是裸 BGRA（几 GB），看完删目录。replay() 用当前的 ScrollStitcher
# 把存下的帧拼一遍，报每帧接没接上、对不上时每一步的最高票、算帧 / 拼接耗时（量耗时加 SWIFT_OPTIMIZATION_LEVEL=-O 和单独的 -derivedDataPath；
# 加 _VERBOSE=<到第几帧> 打印每帧每一步的票和复核）。watch() 只录不滚、用户自己走一遍长截图（_WATCH=<最多几秒>，_WATCH_TITLE=<标题里的字>
# 只录那一扇窗口：微信测试会话的独立窗口这类只在用户同意时录）；判断真帧接得对不对拿那个 App 的滚动条位置当真值（见文件头）
TEST_RUNNER_KITTY_LIVE_SCROLL_APP=/tmp/kitty-scroll xcodebuild -project macos/KittyTools.xcodeproj -scheme KittyTools \
  test -only-testing:'KittyToolsTests/ScrollAppProbeTests/record()'

# 触控板手势的真机探针（按需，约 90 秒，issue #59；**跑之前先问用户、要他在场**）：真的订触控板、只听不拦（不建事件拦截、不发合成输入，
# 鼠标按下 / 抬起只用全局监听看），记插件认出的每一下、单指在四个角的落下 / 抬起、系统发给别的 App 的点按（压力、连点数），
# 写进 <目录>/report.md；开头是要照着做的单子（多指轻点 / 双击 / 长按、捏合、横扫、角落轻点和按下去、四条边滑动、多指按下去——边缘滑动只记步数，不发键、不钉指针；按下去只记认不认领，不吞点按）。它自己转事件循环，
# 这一分半里 Dev 版的启动活照跑（每日备份、「新」标记的起始时刻写进 Dev 版偏好），同打开一次 Dev 版
TEST_RUNNER_KITTY_LIVE_GESTURES=/tmp/kitty-gestures xcodebuild -project macos/KittyTools.xcodeproj -scheme KittyTools \
  test -only-testing:'KittyToolsTests/TrackpadGesturesLiveTests/recordGestures()'

# 触控板手势第六处事件拦截的实机只读核对（按需，约 1 秒，要测试宿主有「辅助功能」授权；不发合成事件、不碰触控板）：真的建两个拦截、
# 读系统的拦截列表，看一直开着的那个没有鼠标键、接点按的那个平时关着、开关跟着走。改了 TrackpadGestures/EdgePointer.swift 的起停、开关后跑
TEST_RUNNER_KITTY_LIVE_EDGE_POINTER=1 xcodebuild -project macos/KittyTools.xcodeproj -scheme KittyTools \
  test -only-testing:'KittyToolsTests/EdgePointerLiveTests/clickTapIdlesOff()'

# 启动台的性能 / 内存探针（按需，屏外，几秒；grep「launchpad-probe」：扫目录、第一帧、翻页布局、footprint）
TEST_RUNNER_KITTY_LAUNCHPAD_PROBE=1 xcodebuild -project macos/KittyTools.xcodeproj -scheme KittyTools \
  test -only-testing:'KittyToolsTests/LaunchpadProbeTests/measure()'

# 截图 / 录屏 / 长截图拍不拍得到本 App 自己的窗口（按需，要「屏幕录制」授权，几秒；**屏幕左下角会出现一扇红窗口和一块绿面板约 2 秒**，
# 不当 key；另把正在跑的正式版 Kitty 在屏上的窗口用系统 screencapture 各截一张）。图和 report.md 在目录里，看完删
TEST_RUNNER_KITTY_LIVE_SELF_CAPTURE=/tmp/kitty-self xcodebuild -project macos/KittyTools.xcodeproj -scheme KittyTools \
  test -only-testing:'KittyToolsTests/SelfCaptureLiveTests/ownWindowInEveryPath()'

# 界面卡顿与玻璃观感的量测探针（按需；2026-11-23 美化与提速，用法和开关在文件头）：-O 构建、面板真上屏（右上角透明度 0.05）
# 量启动器 / 剪贴板 / 翻译浮窗 / 设置窗主线程忙多久，报告在 <目录>/report.md；_ONLY 只量几块、_LOOP 来回做给 sample 用；
# glass() 是屏上真玻璃（屏幕左下角出现两扇窗口，跑之前先说一声），_GLASS_TINT=0 / 1 临时覆盖「透明」「着色」
TEST_RUNNER_KITTY_POLISH_PROBE=/tmp/kitty-polish TEST_RUNNER_KITTY_POLISH_PROBE_ONSCREEN=1 xcodebuild -project macos/KittyTools.xcodeproj \
  -scheme KittyTools test SWIFT_OPTIMIZATION_LEVEL=-O -only-testing:'KittyToolsTests/PolishProbeTests/measure()'

# 启动台布局的随机操作测试：随机挪 / 建文件夹 / 拖出 / 删 / 装新 App / 卸 App / 改行列数，每步查不变式；
# 步数随手给（默认 1500，2 万步几秒钟），换种子加 TEST_RUNNER_KITTY_LAUNCHPAD_FUZZ_SEED=<种子>
TEST_RUNNER_KITTY_LAUNCHPAD_FUZZ=20000 xcodebuild -project macos/KittyTools.xcodeproj -scheme KittyTools \
  test -only-testing:'KittyToolsTests/LaunchpadFuzzTests/randomOperationsKeepInvariants()'

# 日志（2026-12-14 日志方案，mac-native §9）：每个操作一行，在 ~/Library/Logs/Kitty Tools Dev/<日期>.log（正式版 Kitty Tools）；
# 设置 › 关于「查看日志」「导出诊断包…」。日志窗口的截图自检是 logs()，几秒，图以 logs- 开头：
# -only-testing:'KittyToolsTests/SnapshotProbeTests/logs()'

# 打 Release DMG + App 内更新用的 zip + 更新清单 macos-update.json（产物在 macos/build/）
macos/build-dmg.sh
# Intel 包（Apple 芯片上交叉编；出 _x86_64.dmg / .zip，不写清单）
ARCH=x86_64 macos/build-dmg.sh
# GitHub 上的 release 发完、核过之后：原样搬到 GitCode 镜像（国内下载和 App 内更新），换上那边的清单；重跑就是补发。
# 令牌用户自己存进钥匙串（security add-generic-password -a "$USER" -s kitty-tools-gitcode -w）；DRY_RUN=1 只读不写
macos/publish-gitcode.sh macos-v<版本>
# 正式版标了 latest 之后：把 Homebrew Cask 升到这一版（两份 DMG 的 SHA256 读 GitHub 附件）。先预览，
# 核过差异再加 --publish 写进 tap 仓库（写之前先问用户）
macos/publish-homebrew.sh macos-v<版本>

# 重新生成 App 图标（Resources/AppIcon.icon + 平面 PNG）、菜单栏剪影 / 彩色小图和 DMG 背景（改角色或产品名只改这个脚本；
# 加一个目录参数另存放大预览，含 ictool 渲的六种图标风格；--layers <目录> 只出分层图标的各层）
swift macos/brand-icons.swift

# 功能图标（色块里那 26 个，mac 和 Windows 共用）：改了 icons/feature/*.svg 之后重新生成 mac 的自定义符号；
# 每个图标合成后和逐元素直接画的逐像素比，对不上就报错。Windows 那份 FeatureIcons.cs 在 windows 分支上跑 `… windows`
swift icons/build-icons.swift mac

# 状态屏的动画表情：把下载好的 Microsoft Fluent Emoji Animated 动画 PNG 转成包里用的 HEICS（要加表情时才跑；
# 原文件不进仓库，本机留在 macos/build/status-emoji/src/；清单在脚本和 StatusScreen/StatusEmoji.swift 的 bundled 两处；2026-11-17 起只转打进包里的 7 个）
swift macos/status-emoji.swift macos/build/status-emoji/src

# 签名自检；辅助功能授权卡住时重置（按 bundle id，.app 改名不影响）
codesign -d -r- <App 路径>
tccutil reset Accessibility com.yy.kitty-tools.native.dev
# 要重测第一次开麦克风的授权流程时（实录自检会给 Dev 版要到麦克风授权）
tccutil reset Microphone com.yy.kitty-tools.native.dev
# 重置了文件夹授权（SystemPolicyDownloadsFolder 等）时，把「问过」的标记也清掉，免得启动器文件搜索按旧状态读目录弹框
defaults delete com.yy.kitty-tools.native.dev folderAccessRequested
```

## 规则与技能

| 名称 | 类型 | 状态 | 何时加载 / 触发范围 |
|---|---|---|---|
| `mac-native` | 常驻规则 `.claude/rules/mac-native.md` | 已有 | 始终加载 |
| `mac-overlay-panel` | 技能 | 已有（M1，M9 补截图与钉图，2026-10-10 补状态屏，2026-10-13 补便签的边缘那叠、便签编辑器和撤销 / 重做、正文里的 Markdown，2026-10-14 补浮动便签，2026-10-16 补便签墙和行内图片，2026-10-17 补导出导入、任务五态、文字颜色，2026-10-18 补快速记一条和全部便签窗口、整包覆盖，2026-10-22 补图片的宽度档位和裁切、取色面板、同时浮几张，2026-10-26 补长图标注窗口和晾衣绳） | `Shell/**`、`Screenshot/**`、`StatusScreen/**`、`DockPreview/**`、`Translate/SelectionReader.swift`、`Translate/SourceTextView.swift`、`Notes/` 里除 `Note.swift`、`NoteStore.swift`、`NotesBackup.swift`、`NoteSample.swift` 之外的全部（`NoteCapture*`、`NotesWindow*`、`NoteWall*`、`NoteEdge`、`NoteDeck*`、`NoteFloat*`、`NoteSheet*`、`NotePanel`、`NoteFields`、`NoteTextView*`、`NoteStyles`、`NoteMarkdown*`、`NoteTasks`、`NoteTaskBox`、`NotePaper`、`NoteImages`、`NoteImageStore`、`NoteImageAttachment`、`NoteImageCrop`、`NoteColorPicker`）；NSPanel、热键、前台快照、粘贴回原 App、划词时序、设置窗激活、截图框选遮罩、钉图、状态屏的全屏面板和事件拦截、便签屏幕边缘的药丸和那叠、浮动便签、便签正文的编辑器（TextKit 1、Markdown、行距 / 代码块、行内图片和裁切、五种任务状态、文字颜色）、Markdown 导出导入、从剪贴板 / 启动器粘贴落进便签、输入框里的撤销 / 重做 |
| `mac-launchpad` | 技能 | 已有（2026-10-18，第八族） | `Launchpad/**`、`Settings/LaunchpadTab.swift`；启动台的模型与不变式、App 目录、布局存法、全屏面板、入口与互斥、触控板捏合、触发角、旧库导入、删 App、测试口径 |
| `mac-dock-preview` | 技能 | 已有（2026-10-23，第九族） | `DockPreview/**`、`Settings/DockPreviewTab.swift`；私有接口和退路、听程序坞、列窗口、缩略图、切 / 关窗口、面板和时机（按鼠标位置收、不用滚动）、默认关和授权、内存、测试口径 |
| `mac-clipboard` | 技能 | 已有（M3） | `Clipboard/**`、`Storage/Database.swift`、`Storage/Backup.swift`（每日备份、打不开时的恢复）、`Notes/NotesBackup.swift`（便签库平行的那一份，2026-10-12） |
| `mac-translate` | 技能 | 已有（M4） | `Translate/**` |
| `mac-whisker` | 技能 | 已有（2026-09-25；2026-10-03 拆成核心 + 5 个界面文件，2026-10-10 加状态屏一个，2026-10-12 加便签一个，2026-10-18 加启动台一个，2026-10-23 加程序坞预览一个，2026-11-04 加提醒一个） | 任何界面、动效、图标改动：先读核心 `rule.md`（三种皮肤、刻度、七条弹簧曲线、五个招牌时刻、无障碍、验收），再读那个界面的文件（`launcher` / `clipboard` / `translate` / `capture` / `settings` / `status-screen` / `notes` / `launchpad` / `dock-preview` / `reminders`.md）；**用户要求以后都按它执行**；提醒的执行层、面板规矩在 mac-overlay-panel §1（全屏面板）和 PLAN §10「提醒」 |
| `mac-oss-check` | 技能 | 已有（2026-12-24） | 加功能、改行为、修 bug 的动手前和做完后：查同类高星开源项目里用户报过的 bug、要过的功能和修法，对照自己的改动；有项目表、搜索脚本 `issues.sh` 和查清的坑 `pitfalls.md` |

- 规则正文都在 `.claude/`：常驻的 `mac-native` 是 `.claude/rules/mac-native.md`（Claude 每次会话自动加载，`CLAUDE.md` 不用再导入）；其余每个规则一个技能目录 `.claude/skills/mac-<name>/`，`SKILL.md` 只写触发描述和红线速查，正文在同目录 `rule.md`；mac-whisker 按界面拆出的 `<界面>.md` 也在它的技能目录里。2026-11-04 起不再用 Cursor，原来的 `.cursor/rules/mac-*.mdc` 原样搬到这里（`mac-<name>.mdc` → `mac-<name>/rule.md`，`mac-whisker-<界面>.mdc` → `mac-whisker/<界面>.md`，去掉了 Cursor 的文件头），归档文档里的旧路径照这个找。
- 动手前先读对应技能的 `rule.md` 全文。没有对应技能的地方按 `mac-native.md` 和 `mac-whisker` 执行，文件归属看 PLAN §4。
- 不另建 `mac-ui`、`mac-release`：视觉与动效在 `mac-whisker`，其余 UI 约定在 `mac-native.md`，发布约束在 `build-dmg.sh` 头部注释。

## Tauri 版不作参考

- 分支：mac 原生版在 `macos`（2026-09-27 由 `macos-native` 改名 main，2026-10-30 改名 macos），Windows 版在 `windows`，`main` 只放介绍（README 的功能说明有变化时到 main 上改）；`master` 仍是 Tauri 版，两条线互不合并。
- Tauri 快照（`src/`、`src-tauri/` 等）2026-09-27 按用户要求从本分支删除，仓库里只剩原生工程；要翻旧代码去 master `ee615b3` 或 git 历史。本分支不 merge master，也不以合回 master 为目标。
- **不作行为、界面、默认值、文案的参考**（用户 2026-09-26）：原生版有自己的样式和逻辑，不兼容 Tauri 版的数据和设置（它已不再运行）；以各 `mac-*` 规则、Whisker 和对标产品为准。
- PLAN §5 / §6（已归档到 `macos/docs/archive/PLAN-migration.md`）的 path:line 指的是 master 上的文件，只是迁移期的历史记录，不再是规格。

## 开发约定

- 用中文回答用户；文档写中文，代码注释可以写中文。
- **多语言**：界面文字照样写中文，但要用能本地化的写法、英文同一个提交补上；存下来要读回来比对的字不翻。动手前读 `macos/TRANSLATION.md`，红线在 mac-native §2「多语言」。
- 每个入口文件头部写注释说明用途。
- 禁止新增任何第三方依赖（SPM 包、构建 / 格式化工具都算）。
- 刻意的简化写 `ponytail:` 注释，写明上限和升级路径。
- commit 格式 `<type>: <description>`，type 取 feat / fix / ui / refactor / docs / perf / build / chore。**标题一行、70 字以内，空一行再写正文**：为什么改、改了什么、怎么验的都写进正文（会话开头会自动带上最近几条提交的标题，写长了每个会话都白读一遍）。旧提交不改。
- **更新日志（必遵）**：改 `MARKETING_VERSION` 必须在 `macos/KittyTools/Resources/changelog.json` 追加该版本条目，`type` 只允许 feat / fix / perf / ui（refactor / build / chore 不进用户日志）；缺条目时 `build-dmg.sh` 直接中止。0.10.0 起中英两份（`summaryEn`、`textEn`，mac-native §7）。
- 发布：本仓库 github.com/YyAdnBug/kitty-tools（不碰 Tauri 版的仓库），tag `macos-v*`，正式 release、标 latest，附 DMG、`_arm64.zip` 和更新清单 `macos-update.json`（App 内更新先读 latest 上的清单、读不到再走 API，mac-native §7）；不公证，发布说明固定附「系统设置 › 隐私与安全 › 仍要打开」步骤（只有第一次安装要，之后 App 内更新）。发完再跑 `macos/publish-gitcode.sh <tag>` 搬到 GitCode 镜像 gitcode.com/yyandbug/kitty-tools（国内用户，2026-11-25；往 GitCode 写之前先问用户），跑 `macos/publish-homebrew.sh <tag> --publish` 把单独的 tap 仓库 github.com/YyAdnBug/homebrew-kitty-tools 里的 Cask 升到这一版（2026-12-14 收 PR #95 / #96；先不带 --publish 看差异，写之前先问用户）。
- **回复「其实已经有了」的 issue**（2026-12-08 可发现性 O1）：写路径（设置 › 翻译 › …）+ 一个保证在设置左上角搜得到的词（「设置里搜『盖回』」）+ 截图；同时把用户的原话补进 `Settings/SettingsIndex.swift` 那一行的搜索词（中英两份）、`SettingsIndexTests.usersWordsFindTheRow` 加一条。被问到的设置在「高级…」里的，挪出来（mac-native §1「让已有的功能找得到」）。往 GitHub 发回复前照旧先问用户。
- **测试版**（抢先体验，2026-12-17 起是 Sparkle 那种频道：一天能发好几版，设置 › 关于 开着「抢先体验」的人 4 小时内收到）：`macos/build-beta.sh` 一条命令——工作区要干净，版本号就用 `MARKETING_VERSION`、不写 changelog.json，构建号自动是打包时的 UTC 时刻，岛上那句取上一版测试版以来 feat / ui / perf / fix 的提交标题（新功能在前）；DMG、更新包、测试版清单 `macos-beta.json` 覆盖到固定标签 `macos-beta` 的 release（预发布、不标 latest）。`DRY_RUN=1` 只打包不传。测试版没有「转正」：照常发同号的正式版，测试版用户自动回到正式版；不跑 `publish-gitcode.sh`、`publish-homebrew.sh`。发测试版同样要用户点头。原来「发 macos-v* 预发布再转正」的做法不用了。

## 给 agent 的工具

- **Apple API 文档**：任意 `https://developer.apple.com/documentation/<path>` 后面加 `.md` 就能拿到 Markdown，直接 WebFetch（HIG 没有 `.md` 版）。
- **Xcode 自带的 Apple agent 文档**：路径和篇目见 `mac-native.md` 文末，只按绝对路径读，不拷进仓库。
- **sosumi MCP**（已接入）：查 Apple 文档、HIG、WWDC 字幕。配置在 `.mcp.json`（`https://sosumi.ai/mcp`）。
- **swiftui-expert-skill**（avdlee，已装在用户级 `~/.agents/skills/`，不进仓库）：写 / 审 SwiftUI 代码时加载；macOS 相关看它的 `references/macos-*.md`。它偏 iOS，和本仓库规则冲突时以 `mac-native.md` 为准。重装：`npx skills add avdlee/swiftui-agent-skill -s swiftui-expert-skill -g -a claude-code`。
- 不用：XcodeBuildMCP、swift-lsp、社区 concurrency 技能。编译诊断以 `xcodebuild` 为准，并发以 Xcode 自带的 `Swift-Concurrency-Updates.md` 为准。
- Claude 的自动记忆按路径隔离，本 worktree 从空记忆开始；仍适用的旧结论已写进 `mac-native.md`。
