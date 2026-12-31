# 别人踩过、我们已经挡住的坑

一族一节，族名和 `rule.md` 项目表一致。**动手前读自己那一族**：下面每一条现在都是好的，改的时候别改回去。编号是对方仓库里的，要看原文：`gh issue view <编号> -R <仓库>`（只读）。

```bash
sed -n '/^## `dock`/,/^## `/p' .claude/skills/mac-oss-check/pitfalls.md
```

- 来自 2026-12-24 的全局排查；还没修的、要真机看的、值得考虑的在 `macos/docs/oss-benchmark-2026-12-24/`（先看它的 `README.md`，修法以那份为准，各族报告里的「最小修法」有三十来处会误伤或只治一半）。修掉一条，就在 README 里划掉、在这里补一行。
- 不写行号；文件和符号找不到了就按意思找，顺手改对。
- 多数是读代码对出来的，不是在真机上验过的。

## `clipboard`

还没修的：排查报告 `clipboard.md` 的 A、B 节。已经挡住的：

- Maccy #1610 / #1664、PR #1644：HTML 历史条目在主线程渲染，图片加载不了时卡死 → 我们不渲染 HTML，只存原始数据（`ClipboardWatcher.swift`）；全仓库没有 `NSAttributedString(html:)`。
- Maccy #1520 的「一启动就卡」—— 列表标题是尾部截断（`ClipRowView.swift`）。
- Maccy PR #1671：先读内容再看是不是忽略的 App → 我们先查排除名单再读正文（`ClipboardWatcher.swift`）。
- Maccy #241：只看 item 的类型会漏掉隐私标记 → 用的是 `pasteboard.types`。
- 密码管理器的内容进历史：八种隐私标记+ 默认排除的密码管理器（`ClipboardFilter.swift`）。
- Maccy #78 / #472：BBEdit、Edge 一次放两个 item → `pasteboard.string(forType:)` 由系统合并，只记一条。
- Maccy #1543：网页归档整份存进库 → 只认 rtfd / rtf / html，2 MB 封顶。
- Maccy #1559：超长文字卡界面（#1605 长搜索词让模糊搜索库整数溢出闪退：我们不用那个库，走 memmem） → 标题取前 200 字、透镜 640 字、搜索只索引前 2 万字（`Search.swift`、`LensView.swift`）。
- Maccy #274、#1603：删掉的内容还留在库文件里 → `secure_delete`（`Storage/Database.swift`）+ 清空后截断 WAL（`ClipboardStore.clearOrdinary`）。
- Maccy #1533 / #1535：SwiftData 的历史表无限长、启动时清理卡几分钟 → 直接用 sqlite，没有那几张表。
- Maccy #1506：删掉的最后一条又回来 → 删除走撤销栈，提交后才落库；`record` 遇到同文的从撤销栈里拿回（rule.md）。
- Maccy #788、#1656：忽略下一次复制 → `skipsNextCopy`。
- Maccy #1682 / #1685、espanso #2813 / #2922：27.3 改了权限页的名字 → `Shell/Permissions.swift`。
- 15.4 起的剪贴板隐私（四个项目的 issue 里没搜到，Maccy 源码里也没读 `accessBehavior`）：我们在 `Settings/GeneralTab.swift` 显示状态、计入缺的授权。
- Clipy #636、#223、#321：库坏了打不开 → 每日备份 + 恢复弹框（`Storage/Backup.swift`）。
- Clipy #748、espanso #930 / #950：借用剪贴板的内容被别的工具记下来 → 写入和还原都带临时标记（`Paster.write(_:transient:)`）。
- espanso #1288、#532、#746、#2763、#2833、#2886：粘贴变成一个「v」 → ⌘ 写在 V 自己的事件上（`Paster.swift`），本机 App 不会中；远程桌面里另说（报告 clipboard B2）。
- espanso #1527、#2700：还原太快，粘出原来的内容 → 等 1 秒（`Paster.restoreDelay`；300 ms 时慢的 App 仍会粘出旧的）、还没被别人动过才还原。
- espanso #612、#469：安全输入开着时乱删 → 先查再动。
- espanso #138、#674、#696：睡眠醒来后不再认关键词 → 醒来、回前台、授权变化都重建拦截。
- espanso #1394：靠坐标认自己发的键，开缩放后认错 → 用事件上的记号（`KeywordTap.swift`）。
- espanso #2829、#1496、#2784：⌥⌫、⌘ 组合之后误认 → 这些键清空缓冲（`KeyBuffer.swift` 的 `classify`）。
- EcoPaste #1420、PR #1494：自己写回的图片又记一条 → 自家写入按 changeCount 跳过（`Paster.ownChangeCount`）。
- Clipy #703：纯文本粘贴到 Word 变成图片 → 文字条目不带图片类型（`ClipboardStore.pasteboardItems`）。
- Clipy #258、espanso #628（Dvorak 上 ⌘V 没粘进去）→ 合成的键按当前布局找，`Paster.pasteToFrontmost`、`HotKey.keyCode(typing:command:)`

## `translate`

还没修的：排查报告 `translate.md` 的 A、B 节。已经挡住的：

| 对方 | 我们挡在哪 |
|---|---|
| Easydict #1446 里「到上限被截断」那一半 | `AIService.swift` → `TranslateCoordinator.swift` |
| 关掉浮窗 / 换会话后半截当完成 | `TranslateCoordinator.swift` |
| 旧请求的增量把新会话的卡改回去 | `TranslateCoordinator.swift`（核任务编号） |
| 原文是问句、指令，模型去回答（Bob、Easydict 多条） | `Zhipu.swift` 规则放 system、原文包标签 |
| pot #1165、Easydict #1387：max_tokens / temperature 不被新模型接受 | `AIService.swift` 自动换参数重发；自填的大模型不发 temperature |
| pot #1122：关不掉思考 | `AIService.swift` 按厂商分档 |
| Easydict #1479：流里缺 id、Azure 首块空 choices 解析失败 | `AIService.swift` 只取用到的键 |
| Bob #542：分块截断、中文乱码 | `HTTP.swift` 按整行再解码 |
| Easydict #1237：微软免登录接口 404 | `RESTProviders.swift` 已换新地址 |
| Easydict #709：DeepL 目标语言要带变体 | `RESTProviders.swift` |
| pot #860、#896、#957、#506：没取到就重翻上一次 | `App/AppDelegate+Translate.swift` 当输入翻译打开、写明没取到 |
| pot #507、#994、#1128：更新后授权失效 | 固定证书和 bundle id（mac-native §6） |
| 划词后别的剪贴板工具多记一条 | `Paster.swift` 还原带 TransientType；`ClipboardWatcher.swift` 期间停采集 |
| pot #589、#813：自己写剪贴板又触发复制即译 | `ClipboardWatcher.swift` |
| 前台 App 卡住时取词把界面拖住 | `SelectionReader.swift` 主线程外、0.5 s 超时 |
| Bob #282：输入框里没选中也等 1 秒 | `SelectionReader.swift`（可能误伤 iTerm2 一类，报告 translate B1） |
| Bob #393、#336：中文夹英文判成英文 | `Language.swift` |
| Easydict #131、#1430：简繁当两种语言互翻 | `Language.swift` |
| pot #1067、Easydict #1214：折叠着的服务也发请求 | `TranslateCoordinator.swift` 折叠的建成空闲卡，点开才发 |
| Easydict #1318、#1186、#1054：私有词典接口闪退 / 失效 | `WordLookup.swift` 只用公开接口 |
| Easydict #1369、#889、#1112：系统翻译靠快捷指令 | `FreeProviders.swift` 直接用 Translation，先查语言包 |
| Easydict #1370、PR #1482：识字语言跟着翻译源语言，认错 | `OCR.swift` 总是自动 |
| Easydict #1117：挑到怪声线 | `Speaker.swift` |
| Easydict PR #1395：阿拉伯文加了字距变形 | 译文没有加字距 |
| Bob #191、Easydict #61：PDF 换行 | `OCR.swift`（开关） |
| nextai-translator #1833、#1841、#1937、Easydict #1363：没有自填参数的地方，换个模型就关不掉思考 / 报温度不支持 | `ExtraBody.swift` 用户写什么发什么，撞了听用户的 |
| STranslate #675、#434、Easydict #969：增量翻译里识字空了 / 没取到就把前面的清掉、白发一遍 | `TranslateCoordinator.keepsSource`、`TranslateAppend.swift` |
| 新建的 NSTextView 系统默认开着改拼写、文本替换、联想、弯引号（2026-12-29 实测），写代码的框里会改掉字段名 | `SourceTextView.isMonospaced` 时全关 |
| 自填的 JSON 解开再编：0.3 变成 0.29999999999999999、重复的键悄悄丢一个、末尾逗号被放过 | `ExtraBody.swift` 自己查、原文拼进请求体 |

**2026-12-25 修的**

- Easydict #1446：大模型被审核拦下、出错停下时半截当翻完了 → `AIService.ending` 只认点名的结束原因，不认识的照常当翻完（网关会发非标准值）

**2026-12-30 划词和替换（对照 Seven、SelectedTextKit、VS Code）**

- 发 ⌘C 之前看菜单里「拷贝」灰没灰（SelectedTextKit、Seven 都这么做）：AppKit 只在开菜单、按快捷键时重算，读到的是上一次的，会把有选中的当成没选中 → 只在发过 ⌘C 之后读，`MenuShortcuts.copyIsDisabled`
- VS Code 没选中时 ⌘C 拷整行，访达里拷来的是文件名（Easydict #734、PR #1487）→ `SelectionReader.isNotSelection`；JetBrains 系也拷整行、不留说明，认不出来
- 等译文的几秒里选区换了，译文粘进别处；只读的地方粘不进去还报「已替换」→ `AppDelegate.pasteBack` 粘之前、粘完各核一次
- 前台 App 不一定是选字的那个：飞书的 helper 会抢前台（Easydict #1288），别的软件的悬浮面板也不换前台 → 核对选区问键盘所在的地方（系统级的焦点元素），不按前台 pid 问
- 翻译服务刚重启的约 0.3 秒，下载好的语言也报没下载（Seven 26.3 实测）→ `AppleTranslation.settled` 连着 6 次才信

## `screenshot`

还没修的：排查报告 `screenshot.md` 的 A、B 节。已经挡住的：

**遮罩和多屏**

- macshot #231 #522、Snapzy #467 #499 #561 #888（常驻遮罩池卡住、出在错的屏、旧遮罩截进画面）：每次新建、当场读屏幕列表，自家遮罩不进画面，`Screenshot/RegionSelector.swift`、`Screenshot/ScreenCapture.swift`。
- Snapzy #320（框选中切桌面后键盘失灵）：`RegionSelector.swift` 所有桌面都在 + `SelectionView+Mouse.swift` 鼠标一动拿回键盘。
- Snapzy #597 #695 #701 #705（27.2 上十字不跟手）：显示链每帧补读光标，`SelectionView+Mouse.swift`。
- Snapzy #566（框选用的事件拦截越攒越多，全系统鼠标发涩）：框选不建事件拦截。
- flameshot #2292 #2456 #2886（截图时跳到别的桌面）、Snapzy #495 / PR #967（编辑窗口开在别的桌面）：遮罩和标注遮罩都是不激活的面板，`RegionSelector.swift`。
- Snapzy #830（框完再截，菜单已经收了）：先冻结再框，rule.md。
- Snapzy #943（指针在屏幕最上沿找不到屏）：`Shell/OverlayPanel.swift` 含上边。
- Snapzy PR #697（松手位置不准）：用事件自己的坐标，不现读鼠标。
- flameshot #2945 #3093 #3505（睡醒、拔屏后屏幕列表是旧的）：每次截图现读。
- macshot #437（长截图完了工具栏还留着）：结束只有一条路径，面板在里面收。
- 截屏服务不返回：5 秒超时并提示，`ScreenCapture.swift`（HANDTEST 第 19 条）。

**画面**

- macshot #499 #500（26 上按矩形截会欠画）：用的是按显示器过滤的接口。
- Snapzy #308 #414 PR #452、macshot #291 #294（外接屏上画面错位、黑边、被放大）：每块屏按自己的 `pointPixelScale`，`ScreenCapture.swift`。
- macshot #204 #228 #261（指针进画面）：`ScreenCapture.swift`、`ScrollCapture.swift`。
- Snapzy #371 #374（长截图第一帧和后面的对不上）：首帧和后续同一份配置。
- Snapzy #533 #538 #609 #820（长截图接缝错）：逐段复核，对不上不接，`Screenshot/ScrollStitcher.swift`。
- 自己踩的（2026-12-30）：`sourceRect` 有一边不在整点上，系统把整块画面重新缩放，长截图帧帧对不上、录屏发虚 → 取整到整点，
  `RegionSelector.captureRect`。查「对不上」先比选区和帧，再看拼接。macshot #536 同一个原因（那边只碰到录屏发虚），1x 屏上半点起点也量到了。

**标注**

- macshot PR #583 #590（打码能被还原）：先缩成大格丢掉信息再画，另有涂黑；PR #578（1 倍屏上块大一倍）：块大小按点算。都在 `Screenshot/Annotation.swift`。
- macshot #305（文字标注后 ⌘Z 闪退）：每个输入框自己的撤销栈，`SelectionView+Text.swift`。
- macshot #214 #322（别的键盘布局下快捷键错位）：按打出来的字认，`Shell/HotKeyCenter.swift`。
- flameshot #2490、macshot #308（选中标注时方向键该挪标注、不是选区）：`SelectionView+Keyboard.swift` 的 `nudge` 先看选中的标注；点过的边（`activeHandle`，#126）和选中标注互斥，不会两样抢方向键。
- macshot #218（小键盘 Enter 不认）：`SelectionView+Keyboard.swift`、`AnnotateOverlay.swift`。
- macshot #212（工具拖出选区）、flameshot（整屏随便画、框外只压暗）、Snapzy（指针夹在画布里）：画面裁到选区、画到边停住、手柄不裁，`Screenshot/Annotation.swift`「待在框里」一节。没做：macshot #267、Snapzy #492 要的「画到框外就自动扩大选区」。
- macshot #333（长截图按了 Esc 还是存了）：Esc 两下就是放弃、不出图，`ScrollCapture.swift`。

**出图**

- macshot #117 #309 #393 #398 #402 #415（贴进 Teams、远程桌面失败）：剪贴板只写 PNG。
- macshot #483（拷贝写了好几次剪贴板）：一次拷贝只写一次，`Screenshot/ScreenshotOutput.swift`。
- macshot #584 #586（DPI 不对，贴进文档大一倍）：`ScreenshotOutput.swift`。
- macshot #344（同名覆盖）：`ScreenshotOutput.swift`。
- Snapzy PR #486（佛历、和历的年份进文件名）：公历，`ScreenshotOutput.swift`。
- Snapzy PR #491 #811（S3 自定义端口、对象名编码）：`Screenshot/ShotUpload.swift`；#719（对象名撞）：时间 + 随机。

**2026-12-25 修的**

- macshot #477：划词软件拖完就替用户发 ⌘C，截图自己拷贝收起 → `NSEvent.isStrayCopy`（按来源进程和离松手多久分，手快的人不受影响）
- 触控板「轻点两下拖移」拖不动选区、钉图一拖就关 → 双击等松手、没拖开才算（`Drag.doublePress`、`PinView.mouseUp`、`ScrollCanvas.doubleClick`）

**2026-12-29 钉图去边框（#126）对过的**

- CleanShot X 4.7（更新日志：关了钉图阴影，藏起再露出后又回来）→ 阴影只在 `PinPanel.hidesFrame` 一处开关，`PinCloseTests.hidingTheFrame` 查藏起再露出、关闭后撤销
- 去掉边框以后白底图钉在白底窗口上找不到边：指针停在上面时描一圈中灰（`separatorColor` 深色外观下是白的，没有阴影衬着看不见）

**2026-12-30 切段识字、贴进 App、虚线、历史撤销对过的**

- 27 上识字交回空的、时好时坏（macshot #439 #433 #434 #539）→ 有一种是图大字小：同一页字，图一大就整张 0 行、0.0 秒就回来。一个字都没有时切两半再认（`OCR.read`），别只当成冷启动
- 切段认，切口上的那一行会认出两份、或者两边各半行 → 叠着的那一截要装得下一行字，贴着下沿的丢掉、下一段里重了的丢掉（`OCR.stitching`，`OCRBandTests`）
- 自动贴进聊天软件贴不进、贴出别的格式（macshot #393 Teams、#415 #402 #309）→ 剪贴板里只写一种图；等那个 App 真有接键盘的窗口再按 ⌘V，等不到就不按（`ShotPaste.paste`）
- 27.3 的辅助功能能只勾几个 App（Maccy #1682）→ 贴之前按目标 App 问 `Permissions.canControl(app)`，别问「全部给了没有」
- 虚线用户要的是矩形、椭圆、直线、箭头都有，还要点线（Snapzy #438）→ 都有了
- 荧光笔把黑字盖成灰黄的（macshot #227）→ 正片叠底，字还是黑的；要能贴着字行画（Snapzy #410）→ `TextRow`；预设颜色不够、要透明度（Snapzy #188）→ `StylePanel`
- 识字的结果要能先看、先改再拷（Snapzy PR #925 的浮动文字卡、macshot #7 #45 则要直接拷）→ 照旧直接拷，岛上给「对照着改」；认表格要等的时候说一声（macshot #419 没有等待提示）
- 文件名规则（macshot #422 #505 #481 #136）：`|` 不换掉 SharePoint 不收；日期要钉死公历（Snapzy 同类修复）；撞名用尽时别覆盖（macshot #344）→ `ShotFileName` 都管了；窗口标题会把隐私写进文件名，没给
- 拖滑杆一卡一卡（Snapzy #335）→ 拖着不写偏好、不重排托盘，松手才记
- macshot #438（悬停框得太碎，要一层层滚到想要的那块）：先停在整颗按钮、整行、整段字，`Screenshot/ElementFinder.swift` 的 `home`。
- macshot PR #360（藏着的元素抢在看得见的前面）：读到 `AXHidden` 的不要；没在滚的悬浮式滚动条就是藏着、照样报框，`Screenshot/ElementFinder.swift` 的 `read`。

**2026-12-30 截图里的字（对照 crismakes/Seven）**

- Seven 提交 5ccc31b：完全不透明的冻结画面盖满屏幕，浏览器被系统当成看不见、不交出网页元素 → 认网页元素时 `SelectionOverlay` 用 0.999
- 识字取不到某几个字的框时打码静悄悄漏掉 → 盖整行，`OCR.redactionBoxes`
- 密钥折成几行只盖住第一行、识字认错一个字就对不上准确长度 → `Redaction.matches`
- Vision 认不出单独一个「}」、行末的「{」常认成 f 或 1；实况文本把几行代码接成一行 → `OCR.codeText` 靠行框，缺的那行空着

**2026-12-30 截图翻译盖回原图（对照 crismakes/Seven、Easydict、nextai-translator）**

- 打码只是浮在图上的标注，就地翻译识的是没打码的原图；弱的马赛克、模糊底下的字也还认得出来（flameshot #121、#3289）→ 识字前涂成底色，`ScreenshotOverlay.masked`
- 停掉的翻译还在往下出字、晚到的半截盖掉新的（nextai-translator PR #2020）→ `OverlayPreview.finish`、`SelectionView.translateRun`
- 没翻全的结果进了历史，回头看像漏翻（nextai-translator PR #2041）→ 只记翻成了的那几段原文
- 只能去设置里换目标语言（macshot #290、PR #320）→ 截图页里就能换，`SelectionView.showLanguages`
- 代码送去翻，关键字成了中文、标点成了全角；Easydict #135 要的是只翻注释 → `ScreenshotOverlay.markSourceCode`（注释照翻）
- 小字认错但可信度全是 1.0，不能拿可信度判断要不要再认；放大到 3200 像素以上反而更差 → `OCR.readsBetterEnlarged` 看估出来的字号和图多大

**2026-12-30 截图和录制的操作细节**

- 另存为点了取消，遮罩已经收了，图就没了（没开历史时找不回来）→ 岛上给「拷贝」「继续标注」，`saveAsCancelled`
- 放大镜固定在光标右下，往左上拖时正好盖住选区 → `SelectionView.magnifierSide`
- 滚轮改粗细一格一步撤销，要按好几下 ⌘Z → 连着拨的合成一步，`wheelRestyle`
- 录屏和截图共用「上次区域」，录一次就把截图的盖掉 → `Prefs.recordingLastRegion`

## `recording`

还没修的：排查报告 `recording.md`、`dictation.md` 的 A、B 节。已经挡住的：

行号带「约」的是读代码时记的，用前核一下。没写文件名的都是 `Screenshot/ScreenRecorder.swift`。

**QuickRecorder**

- #122 睡眠 / 锁屏中断 → `observeInterruptions`（停止、暂停那两个时钟还没换，报告 recording A5）
- #155 #216 #235 保存目录、重名 → `savedURL` / `workFile`
- #51 麦克风 / 系统声音配置 → `configure`
- #74 #219 暂停后时间轴 → 分段停流 + `RecordingJoin.layout`
- #198 #184 大屏超编码上限 → `Codec.maxSide`、`outputSize`
- #78 色彩 → sRGB；#10 缩放 → `pointPixelScale`
- #179 磁盘满 → `isLowOnDisk`（外接盘算错，报告 recording A1）
- #287 60 fps 没限住 → `minimumFrameInterval`
- #295 #281 macOS 27 菜单栏点不动 → 自己的 NSStatusItem 按钮（`makeStopItem`）
- #222 #290 系统停流、无提示停录 → `.stopped` 事件照样存并提示

**Azayaka**

- #30 色彩 → 942；#10 菜单开着 → `watchMenus`
- #45 写入异常丢整个文件 → 用系统录制输出；`RecordingJoin` 逐步查返回值

**macshot**

- #367 开录超时后流泄漏 → 超时走 `stopCapture`
- #444 #453 #456 自己写 MP4 的问题 → 用系统录制输出
- #448 #449 #450 声音时间刻度 → `RecordingJoin` 按源采样率重编
- #326 #327 蓝牙 16 kHz → `LiveAudio.resample` 逐块读格式
- #295 #296 GIF 崩溃 → `VideoExport` 逐帧色表、最长 60 s；#340 GIF 速度 → 按时间取帧
- 录着时闲置睡眠 → `beginActivity`
- 录屏时画（2026-12-30）：自己的装饰录不进画面、控制条被画布盖住点不到、macOS 27 菜单栏控件不响应（QuickRecorder #294）→ 画布窗口进过滤器例外，HUD 抬高一层，不靠菜单栏

**Snapzy**

- #322 #401 暂停后音画错位 → 停流再拼段
- #126 临时文件没清 → 路径记进偏好，下次启动找回或删
- #919 超过 2 声道崩溃 → 直接读 ASBD；`RecordingJoin` 拒拼、各段分开存
- #935 写坏的段 → `finalize` 里放不了的单独留

**VoiceInk**

- #1024 连着听写丢剪贴板 → `HoldToTalk.swift`
- #1016 丢了松开事件 → 看门狗 `HoldToTalk.swift`
- #1117 空内容照粘 → `HoldToTalk.swift`
- #944 听写中锁屏 / 睡眠 → `watchInterruptions`
- #955 #956 #997 #903 采样率变了还用旧设备 → 每次新建会话
- #95 粘到错的 App → `HoldToTalk.swift`
- #837 语言没下载 → `TranscribeCenter.installLanguage`；#681 语言名额满 → `Transcriber.install`
- #996 开头几个字丢 → 已知代价，日志记「按下到第一块声音」

**转文字、按住说话**

- 第一次授权弹框时按着键（没找到对应编号）、没有麦克风 OSW #157 → 只在设置里打开开关时问，按着时不弹（`HoldToTalk.swift`）。
- 按住时长算上开麦的时间：Handy #2089 / #2097 / #2343 → 用事件时刻算（`HoldToTalkGesture.swift`）。
- 快的组合键也开麦：Handy #2660、Hex #239 → 先等 0.12 秒（`HoldToTalk.swift`）。
- 左右修饰键分不清：Hex #103 / #212、FluidVoice #688 / #815 → 看设备位（`HoldToTalkGesture.swift`）。
- 松开事件漏了一直录：FluidVoice #965、Handy #2501 → 看门狗 + 90 秒上限（`HoldToTalk.swift`）。
- 安全输入时没反应：Handy #1999、FluidVoice #1539 → 说是谁、给「帮我关掉」（`HoldToTalk.swift`）。
- 锁屏、睡眠还开着麦：FluidVoice #884 / #937 → 当场作废（`HoldToTalk.swift`）。
- 合成 ⌘V 混进按着的 ⌥⇧：Handy #2051 / #595 / #2519、FluidVoice #1212 / #1231、OSW #120 → 显式设 flags、发在会话层（`Paster.swift`）。
- 粘出一个「v」：FluidVoice #1168 / #1219 → ⌘ 写在 V 自己的事件上；虚拟机、远程桌面会成 v 是 PLAN 已接受的（OSW #141）。
- 300 ms 内连粘两次把说的话当原剪贴板放回：Handy paste_tx → 用头一次存下的（`Paster.borrow`，划词、片段展开、按住说话共用）。
- 还原时丢图片、富文本：Handy #2651 / #1231、Hex #20 → 每种表示都存（`Paster.snapshot`，Word 的链接类型除外）。
- 还原盖掉用户刚复制的 → 比 changeCount（`HoldToTalk.swift`）。
- 松开后切走了还粘 → 只复制、岛上说（`HoldToTalk.swift`）；输入法组字同样。
- 取消以后还粘出来（四家都有专门的取消检查）→ `cancelTake` 不走 `deliver`，出字中关掉也查 `isRunning`。
- 静音时粘出「[BLANK_AUDIO]」、只有标点：OSW #159 / #160、Handy #2433 / #2434 → 系统识别器英文底噪实测真会出「.」，`Transcript.clean` 去掉了。
- 设备列表过期录错麦：OSW #176–#179、Hex #234 / #288 → 每次按 uniqueID 现查（`ScreenRecorder.swift`）。
- AVAudioEngine 换路由后没声 / 闪退：Hex #204 / #226 / #245、FluidVoice #634 / #640 / #644 / #665 → 不用它。
- 常开麦的橙点、耗电：Hex #137 / #209 / #246、FluidVoice #752 → 按下才开。
- 换采样率认不出 → 实测 8k / 16k / 24k / 44.1k / 48k / 96k 都对。
- 立体声只取左声道：FluidVoice #623 / #626 → 各声道都算（`LiveTranscriber.swift`）。
- 相邻两块声音重叠让识别器整个停掉（SFSpeechErrorDomain 17，已复现） → `startSample` / `fill` 对齐。
- 语言名额满 → 放一种再登记（`Transcriber.swift`）。
- 大模型改错字超时、改飞了：Handy #2155 / #2268 / #2290 / #2407 → 10 秒粘原文，改太多不收。
- 屏保、熄屏打断长录音：FluidVoice #1392 → 只有系统睡眠才停，录音时防系统闲置睡眠（`AudioRecorder.swift`）。
- 事件拦截残留卡死键盘：Handy #1281、OSW #232 → 只听不拦。
- 录音中闪退 m4a 打不开：已知并接受（归档 HANDTEST 第 43 条），闪退后岛上说、给路径。

**2026-12-25 修的**

- 外接盘的「能腾出来的空间」一律报 0，录 5 秒就误停 → `ScreenRecorder.isLowOnDisk` 两种剩余空间取大的
- Handy #2089 / #1228：一块声音都没来就收尾，系统识别器的结果流永远不结束 → `LiveInputs` 补 10 ms 静音，收尾另看「多久没动静」（`giveUpWhenStalled`）
- 文字稿 .md 里用户自己加的行再存时丢 → `Transcript` 把没被认走的行挂在前一段后面、照写回去；别处改过的那份先进废纸篓

## `launcher`

还没修的：排查报告 `launcher.md`、`scripts.md` 的 A、B 节。已经挡住的：

**启动器**

- sol #96 / #229 系统 App 在 Cryptexes、CoreServices 里漏掉 → `AppCatalog.swift`
- sol #195 / #206 / #239 符号链接、死链接 → `AppCatalog.swift`
- sol #22、#161 的 `~/Applications` 和它的一层子文件夹 → 同上（更深的扫不到，报告 launcher A6）
- sol #315 / PR #316 用过一次就压过更像的结果 → 先分档，使用加成有上限，`LauncherMatch.swift` 文件头
- sol #332 读偏好文件崩溃 → 用 `PropertyListSerialization`
- sol #351 / #305 网页搜索里的 `&`、`+`、`#` 没转义 → `WebSearch.url`
- sol #303 脚本没按第一行的解释器跑 → `ScriptRunner.run`
- sol #230 小数显示一长串 → 最多 12 位有效数字，`Calculator.format`
- sol #346 面板压住程序坞 → 按 `visibleFrame` 摆
- ueli #515 窗口的帧被系统取整，和自己记的对不上，每打一个字挪 1 px → 要的高度先往上取整再记，`OverlayPanel.setContentHeight`（2026-12-27 自家日志：翻译浮窗 837.25 被当成「被别人改了」）
- sol #350 一类 浏览器库被锁 → 连 `-wal` 一起克隆到临时目录再读，`Browsers.clone`
- ueli #728 重建目录时整机卡 → 后台扫，先比修改时间，`AppCatalog.scanInBackground`
- Wox #4560 / #4482 / #4667 文件搜索卡住输入 → Spotlight 查询在自己的串行队列上，`FileSearch.swift`
- 子进程输出多了互相等死、留下僵尸 → 输出写临时文件，停不掉的 1 秒后强制结束，`Shell/Subprocess.swift`

**面板焦点**

- sol #5 / #156，ueli、Wox 同类 收起后焦点没还给原 App → 面板从不激活本 App；慢启动的 App 抢键盘由 `Shell/LaunchSteal.swift` 处理
- ueli #278 / #640、#300 / #303 全屏空间里不出来、每个桌面不跟 → 面板能进所有桌面和全屏空间，`OverlayPanel` 初始化
- sol #67 系统授权框、文件选择框被面板压住 → 面板层级低于菜单栏，`FilePanel` 更高
- Loop #1230 / PR #1234 两份同时启动互相关掉 → 单实例检查在 `Main`（这条只看了规则说明，没逐行核）

## `window`

还没修的：排查报告 `launcher.md` 的 A、B 节。已经挡住的：

**窗口布局**

- Rectangle #1852 / #1853 差一点点就反复重摆 → 允许差 1 点，`WindowPlacement.swift`
- Rectangle #1821 / #1064、Loop #1148 换屏后大小没对上（刚挪过去系统还按旧屏限制大小）→ 马上再摆一遍，25 ms 后再核一次，`WindowLayout.recheck`
- Rectangle #1778 / #1789 最小尺寸的窗口伸出屏幕 → 照贴边对齐再挪回屏里，`WindowPlacement.swift`
- Rectangle #1961 三分之一取整留缝 → 往下取整前加 0.0001（PLAN E3），单测锁住
- Rectangle #1272 / #1583 / #1960 / #192 屏幕先后不对 → 按上下分排、每排从左到右，单测锁住
- Rectangle #1788 / #640 同一扇窗口认错、还原错 → 按辅助功能对象相等认，`WindowRestores`
- Rectangle #1988 目标 App 卡住拖住自己 → 每次读写都设超时，写超时就停，`WindowLayout.swift` 一带
- Rectangle #54 / #1080 / #1264 压菜单栏、程序坞 → 用 `visibleFrame`
- Rectangle 全屏窗口被乱动 → 直接不摆，`WindowLayout.swift`
- 屏拔掉后「还原」：照旧坐标写，系统把窗口拦在屏幕边只露 40 点、还返回成功（27.3 实测，Rectangle 自己也没挡）→ 标题栏够不着就在当前屏居中，写成了才忘掉记账，`WindowPlacement.restored`
- Rectangle #120 / #255 换到正开着全屏 App 的屏，窗口落在后面的桌面上像是不见了 → 换屏后拿到最前，`WindowLayout.bringForward`
- Rectangle #1739 / #1935 调度中心开着时摆到后面的窗口 → `LaunchpadMissionControl.isActive`（只认 27）
- Rectangle #2005 窗口跨着两块屏时算错屏 → 先看标题栏在哪块，再看面积，`WindowPlacement.screen(containing:)`
- Rectangle #1899 / #2019 大小没变也写，多闪一下 → 按上次要的大小认，不能只看差不多大（会留缝），`WindowRestores.needsResize`
- Rectangle #1922 程序坞自动隐藏时底下留空 → **别照 #1823 校正**：旧的可用区域连 App 的大小一起限制，校正后空隙变成上下两条
- Loop #349 / #292 换屏后再摆又跳回主屏 → 每次现读窗口在哪块屏，不缓存目标屏
- Loop #1131 / PR #1132、AltTab 782f1fe 让窗口当 key 的合成事件坐标是非数字，网页 App 直接退出 → 坐标写有限值、缓冲区开大，`DockPreview/WindowServer.swift`
- Loop PR #1240 27.3 上查桌面的桥接调用被拒 → 我们用的是普通的 `CGSCopySpacesForWindows`，不是那一个，`WindowServer.swift`

**热键**

- KeyboardShortcuts #176 / #195、Rectangle #1592 macOS 15 起只带 ⌥ 的键注册不上 / 收不到 → 录制框单独说明，安全输入时临时加挂带 ⌃ 的替身（`secureInputFallbacks`）
- KeyboardShortcuts #235、Loop #1128 安全输入时快捷键不响 → 同上，另有「帮我关掉」`Shell/SecureInputRelease.swift`
- KeyboardShortcuts #120 系统保留键 → 录制框拦下
- KeyboardShortcuts #144 / #41 录到一半关窗、清空后不能再录 → `HotKeyRecorder` 失去 key、消失时停录并重新注册
- KeyboardShortcuts #241 本地监听没存住就失效 → 强引用存着
- KeyboardShortcuts #243 / #244 菜单开着时不响、响两次 → `HotKeyCenter.watch(menu)` 只取队列里那一个事件
- Rectangle #1801、Mos / Karabiner 同类 事件拦截没作废，残留在系统里 → 停的时候都 `CFMachPortInvalidate`：ScrollTap、InputBlock、KeywordTap、EdgePointer、MediaKeys、MenuBarMover、MouseButtons、FinderKeys 各一处
- Rectangle #1935 的同类：App 快捷键在调度中心里不弹 → `AppShortcuts.swift`

## `scripts`

还没修的：排查报告 `scripts.md` 的 A、B 节。已经挡住的：

**脚本**

- 输出超过 64 KB 就卡死，或后台进程不退就一直等（SwiftBar #313、hammerspoon #3106、xbar #523）→ 输出写临时文件，`Shell/Subprocess.swift`
- 中文被切成半个字（SwiftBar PR #502）→ `Subprocess.swift`
- 输出太多，内存涨到几 GB（SwiftBar #605、xbar #629、SuperCmd #560）→ 1 MB 上限、4 倍就停，`ScriptRunner.swift`、`Subprocess.swift`
- 停不掉不理 SIGTERM 的脚本（SwiftBar #604）→ `Subprocess.swift`
- 停了脚本，它起的命令还在跑（SwiftBar PR #629）→ 按进程组停、退出 App 时也停，`Subprocess.signal` / `stopOnQuit`；发之前核对它自成一组，不然会停到自己
- 找不到 Homebrew 的命令（SwiftBar #77、#79、#307，xbar #36、#207、#531，hammerspoon #3599）→ 读登录 shell 的 PATH，再补 `/opt/homebrew/bin` 和 `/usr/local/bin`，`ScriptCommand.swift`
- `.zshrc` 里打印的东西混进 PATH（SwiftBar #176、#269、#407）→ `ScriptCommand.swift`
- 没有 LANG，中文乱码（xbar #141、#146、#369）→ `ScriptCommand.swift`
- 参数里有空格、引号、$ 就坏（SwiftBar #53、#366、#426，xbar #165、#399、#407、#786，hammerspoon #3701）→ 参数直接交给程序、不拼命令行，`ScriptRunner.swift`
- 没有可执行权限、不认第一行的解释器（SwiftBar #163，xbar #694、#721，sol #303）→ `ScriptRunner.swift`
- 文件夹、说明文件被当成脚本跑（xbar #189、#651，SwiftBar #115、#141）→ `ScriptLibrary.swift`
- 相对路径找不到旁边的文件（SwiftBar #378、xbar #280）→ 工作目录是脚本所在文件夹，`ScriptRunner.swift`
- 同一个脚本连按跑好几份（xbar #456）→ `LauncherModel+Scripts.swift`
- 重新打开（更新）后手势、鼠标键跑不了脚本，开一次设置才好（自家用户 2026-12-25）→ 列表里没有就先读再跑，`LauncherModel.runHotKey`；**呼出面板时才读的东西，不经过面板的入口也要想到**
- 跑完结果一闪就没（SuperCmd #436）→ 岛上带「看输出」，`LauncherModel+Scripts.swift` 的 `deliver`
- 脚本往自己的窗口里发键（SuperCmd PR #450）→ 先收起再跑，`LauncherModel+Scripts.swift`

**启动器其余**

- 文件搜索进去出不来（sol #154、#233）→ Esc 先清空、再收起；90 秒后不留
- 搜索词里的 # 没转码（Wox #4360、hammerspoon #2398）→ `WebSearch.swift`
- 关掉 Spotlight 就没有 App（Pearcleaner #628）→ 直接读应用程序文件夹，`AppCatalog`
- 找不到时一两秒才返回（hammerspoon #3450、#3654）→ 按路径认 App，不按名字找
- 「WeChat」对上别的同名前缀 App（hammerspoon #3447）→ 同上
- 呼出时切英文输入（SuperCmd #662）→ 已有，设置 › 启动器「呼出时切到英文输入法」，`Shell/CommandTextField.swift`
- 时区换算（SuperCmd #632）→ `TimeQuery.swift`；推出全部磁盘（#624）→ `ejectall`；最近的文件（#299）→ 单打「open」
- 列主文件夹时隐藏的一百多项把桌面、下载淹掉（ueli #1214）→ 面包屑行尾的眼睛 / ⇧⌘. 一下收起，记住，`LauncherModel.togglePathHidden`
- 收藏里的文件看一眼会不会弹授权框 → 不会：只看在不在（stat）不触发，归档 PLAN-batches-2026-10:48 实测过

**删 App**

- 连带删了别的 App 的文件（Pearcleaner #8、#144、#170、#199、#280、#571、#616、#618）→ 只动 App 本身
- 删没删成都从列表里拿掉（Pearcleaner #48、#91、#179）→ 成了才改布局，`Launchpad.swift` 的 `delete`
- 系统 App 也能点删（Pearcleaner #37）→ `LaunchpadCatalog.swift`
- 撤销时盖掉同名的（Pearcleaner PR #634）→ `FileMoves.rename`，原处有同名就报错

**2026-12-25 修的**

- 一行很长的输出里有回车符时卡住几秒（正则按行长平方涨）→ `ScriptCommand.carriageReturns` 按字节扫

## `island`

还没修的：排查报告 `island.md`、`plugins.md` 的 A、B 节。已经挡住的：

**多块屏**

- 提示、按钮残在另一块屏上（Atoll #877）→ 能展开的岛只有一座，别的屏是不接鼠标的副本，`Shell/Island+Echo.swift`
- 拔掉显示器后岛还留着（boring.notch #363）→ `syncEchoes` 每次屏幕变了都对一遍，对不上的关掉
- 一块屏只剩黑底、内容没了（Atoll #931：拿另一块屏的坐标算）→ 每份副本照自己那块屏的几何摆
- 上下摆的两块屏，黑边露到另一块上（Atoll #1022）→ 窗口顶边就是屏幕顶边，`StyleTests` 里查

**音量亮度键**

- 按下吞了、抬起没吞，键卡住（boring.notch #1825 / #1754）→ `Shell/MediaKeys.swift`
- 只响左声道、左右平衡乱（boring.notch #1390 / #961，Atoll #70 / #73）→ `Shell/OutputVolume.swift`
- 拦截超时、醒来、授权变了以后失效（Atoll #751，boring.notch #898，MonitorControl #872 / #1868）→ `Shell/MediaKeys.swift` 和 `refresh`
- 运行中关掉授权后键盘事件全丢（Thaw #1930）→ 已补听授权变化，`macos/PLAN.md`
- 音量自己一直往下掉（Atoll #892）→ 没有自己的连发定时器，只跟系统的连发
- 最大音量时按 + 不解除静音（MonitorControl #1936 / #1937）→ `Shell/MediaKeys.swift`
- 一格一格不匀（MonitorControl #1898）→ `Shell/MediaKeys.swift`
- 系统提示和自己的一起出（Atoll #87 / #419 / #668 / #908）→ 只吞键，不去停系统的提示进程
- 自动亮度后数不对（Atoll #852）→ `Shell/DisplayBrightness.swift` 每次现读
- ⌘ + 亮度减是系统开关镜像显示的键，被吞（DynamicNotch #219）→ `Shell/MediaKeys.swift` `takes`，带 ⌥ ⇧ ⌃ ⌘ 的都交回系统

**正在播放**

- 服务进程残留（boring.notch #1560 / #1728）→ `macos/KittyToolsNowPlaying/main.swift` 的 `detach`
- 拖进度条后跳回去（boring.notch #1737，Atoll #965 / #553 / #957）→ `Shell/NowPlaying.swift`
- 时长、进度是怪数时闪退（Atoll #762）→ `Shell/NowPlaying.swift`
- 进度漂移（boring.notch #332）→ `Shell/NowPlaying.swift`，按时间戳算、不累加
- 按暂停时进度闪回上次报的位置（「停了」先到、进度后到）→ `NowPlaying.stopped`
- 随机 / 循环按钮不跟手（boring.notch #1807）→ 换档 300 ms 后再读
- 封面太大（Atoll #866）→ 缩到 256 的 JPEG
- 没封面时空着（boring.notch #1404）→ 用 App 图标
- 播放器把歌词逐句写进歌名，一句当一首新歌（lyrimuse #17）→ `NowPlaying.track(after:…)`；时长要和认出这一首时的比，网页播放器换歌分几步报，和上一份比会漏
- 歌词没打开也照样去查（Atoll #694）→ `Lyrics.query` 前先看 `lyricsPlace`
- 歌词配错歌：没标签的曲目、别的版本（Atoll #765 / #809）→ `Lyrics.query` / `Lyrics.pick`：要有艺人，歌名对得上、时长差 3 秒以内
- 换了歌，晚到的歌词盖到新歌上（Atoll #572 / #755，boring.notch #1459）→ `LyricsLoader` 换歌先清空、取消上一次
- LRC 的小数是一位时当成百分秒（boring.notch #1771）→ `Lyrics.parse` 按小数读
- 歌词的空行让刘海下面那一条收起又弹出来（Atoll #828）→ `Lyrics.parse` 去掉 5 秒以内的空行
- 歌词挡住刘海下面的浏览器标签 → `Island.makeWay`：指针碰到就让开
- 听声音（跳动条）时的坑都在 `Shell/AudioLevels.swift` 文件头：授权框卡在建 IOProc 那一步；没授权只给零、查不了（静音看视频也全是零：以前听到过的别停手，不然再出声条不动）；出声的是辅助进程、放起来才有（boring.notch #1526）；聚合设备没就绪就开会哑（Atoll #833）；换输出设备要重建（Sapphire #259 / #289）；蓝牙上听 Spotify 捏一下变成叫 Siri（Atoll #661）；放着不看也一直听着费电（boring.notch #1171）；用缩放改条的高会把圆头压扁（boring.notch #1789）→ `IslandBarsView.height`
- 服务连着崩就再也不连（cyclop #127）→ 还没修：一分钟 3 次后要关掉再打开，可以在醒来时再试一次

**岛的位置和窗口**

- 接拔屏、改分辨率、合盖、唤醒后跑位或不见（boring.notch #336 / #370 / #352 / #283 / #219 / #174 / #456 / #363，Atoll #327 / #836 / #696）→ `Shell/Island+Notch.swift`
- 全屏时认错（boring.notch #706 / #1630 / #1763，Atoll #757 / #531）→ `Shell/Island.swift`；分屏全屏没有一扇和屏一样宽的窗口 → `IslandFullScreen.isFullScreen` 看拼起来铺没铺满
- 窗口列表里的 owner 名是本地化名字，简体中文上程序坞叫「程序坞」（我们的 issue #120）→ 认系统的 App 一律按 bundle id 查进程号，不比名字；`Window Server`、`WindowManager` 不翻译，可以比
- 程序坞自动隐藏时放大到底的窗口被当成全屏（issue #120）→ 先问桌面是哪一种（`WindowServer.isFullScreenDesktop`）；「显示器具有单独的空间」关着时几块屏共用一项「Main」（DynamicNotch PR #316 / #317），全屏的说不出是哪一块，退回看窗口
- 挡住菜单栏点击（boring.notch #1788 / #926）→ `Shell/Island.swift`
- 换内容时约束绕圈崩（Atoll #1003）→ `Shell/Island.swift`
- 拖标签页误开、占位卡住、临时文件不清（boring.notch #875 / #1530 / #1127 / #1744，Atoll #682）→ `Shell/Island+Shelf.swift`
- 来源 App 先清空拖放剪贴板、后写文件，中间问到的是空（Sapphire #278）→ `Island.hasFiles`：只记「是文件」，不记「不是」
- 清掉旧活动误伤新的（Atoll #644 / #584）→ 活动按编号、任务可取消
- 倒数在合盖时停住（Atoll #271 / #381）→ 按绝对时刻算
- 空转耗电（boring.notch #1260 / #1607，Atoll #641 / #853）→ 图层动画，锁屏熄屏停（`ScreenWake`）

**系统提示**

- 日志流断了以后空转占满一个核（Atoll #891）→ `Shell/Subprocess.swift`
- 专注模式卡住、认错（Atoll #1014 / #332 / #249 / #992）→ `Shell/SystemFocus.swift`；#1014 是 27.3 上的，它读的日志和我们不同，升级后顺手核一遍开和关
- 麦克风误报（Atoll #884 / #967 / #858 / #973）→ `Shell/OutputVolume.swift`
- 蓝牙一直轮询（Atoll #1025）→ `Shell/Headphones.swift` 只在连上时读一次

**NotchDrop**

- #60 #58 暂存把文件整份拷走、占空间 → 我们只记路径。#32 #48 拖出去变成文本 → 拖的是文件 URL。
- #33 #37 #64 放不进去 → 只在暂存那一格开着时收。#23 #61 #8 挡住菜单栏点击 → 平时点穿。
- 临时目录里的文件过一会儿就没 → `isTemporary` 不收。

## `calendar`

还没修的：排查报告 `island.md`、`plugins.md` 的 A、B 节。已经挡住的：

**日程**

- 重复日程编号一样，第二天不响（MeetingBar #946）→ `NextEvent.occurrence`
- 下一个会挑错（MeetingBar #967 / #351）→ `Shell/NextEvent.swift`
- 别人拒绝被当成我拒绝（MeetingBar #224）→ `Shell/NextEvent.swift`
- 全屏卡接拔屏后错位（MeetingBar #941 / #1041 / #892 / #859）→ `Reminders/ReminderScreen.swift` 的 `screensChanged`
- 倒数停住（MeetingBar #181 / #243 / #6）→ 连续时钟，醒来、改时间、换时区都重算
- 备注转富文本泄漏（MeetingBar #953 / #984）→ 不转，只认链接、最多看 8000 字
- 入会链接尾巴多一个「>」（MeetingBar #727）→ NSDataDetector 认得对，核对过
- 启动就弹旧的（MeetingBar #695）→ 只在挂着的那一条刚开始时出

**提醒**

- 每月 31 号取月末、夏令时跳过的时刻往后取、回拨不响两遍、换时区照当地钟点、睡过头合成「错过了」→ `Reminders/ReminderSchedule.swift`、`ReminderCenter.swift`（这几条是照任务单逐项读代码核的，四个对标项目没有对应的提醒功能）

**状态屏的退出路径（逐条走过）**

- 按住 Esc / 按住提示 2 秒：拦截和 key 面板两条路都喂同一个判断（`StatusScreen.swift`、`StatusScreenView.swift`）；安全输入开着、拦截被停时靠面板那条。
- 锁屏、切用户：拦截暂停、面板收掉；解锁就退出，通知没来有 2 秒一次的兜底。
- 插拔显示器：`arrangePanels` 重摆，还在的挪过去、没了的收掉、再把 key 拿回来。系统弹窗、来电抢走 key：0.3 秒后拿回来。
- 忘了退出密码：锁屏再解锁即结束；钥匙串读不到就当没设（`StatusScreen.swift`）。
- App 退出 / 闪退：拦截随进程没了。主线程卡死：系统停掉拦截、按键放行，醒过来再开（`InputBlock.swift`）。
- 退出后键还按着：拦截最多再留 2 秒（`lingerLimit`）。

**stretchly**

- #743 #1585 #919 换屏后遮罩错位 → `ReminderScreen.screensChanged`、`StatusScreen.arrangePanels`。
- #1800 #1904 #1806 #1919 PR #1909 全屏遮罩掉出当前桌面、藏程序坞出毛病 → 我们不藏程序坞菜单栏，用不激活的面板 + `canJoinAllSpaces`（`StatusScreenView.swift`）。
- PR #1908（27 上勿扰认不出来）→ `Shell/SystemFocus.swift` 读系统日志。
- PR #1052（勿扰结束时正锁着，休息不恢复）→ 解锁时 `check()` 里 `releaseHeld`（`ReminderCenter.swift`）。
- PR #1783（每次醒来多挂一份监听）→ `observe()` 只在起动时挂一次。
- #1724 #1310 离开回来该重新数 → `awayAfter` 5 分钟。#969 #1479 开会时别弹 → 开会算专注模式。
- 夏令时、改时区、合盖几天、时间往回拨：`ReminderCheck` 按日历推下一次，错过的合成一条；往回拨听 `NSSystemClockDidChange`（`ReminderCenter.swift`）。推演过，没发现重复响。

## `dock`

还没修的：排查报告 `dock.md` 的 A、B 节。已经挡住的：

- 事件记录要 0x100、清零（paneru #123），坐标不能贴着窗口边（alt-tab #5381、#5900）：`WindowServer.swift`
- 微信关掉的聊天窗口不在任何桌面，不列：`DockWindows.swift`
- 别的桌面上全屏 Chrome 多出的扁条、贴在文稿上的表单（alt-tab #6094 同类）：`DockWindows.swift`
- 程序坞重启、换进程、列表换一份后预览失效：`DockWatcher.swift`，5 秒体检
- 卡住的 App 拖住主线程：每个对象 0.3 秒超时 `DockWatcher.swift`，慢的 30 秒内跳过 `WindowSwitcher.swift`
- 程序坞选中项读两次、中途变了就崩：`DockWatcher.swift`
- 27 上切换器的项没有网址：按标题配，`DockPreview.swift`
- 台前调度下截到变形的小图：`WindowServer.swift`
- 拖着东西经过程序坞、等的时候点了图标还弹：`DockPreview.swift`
- 鼠标离开了预览不收 / 从图标移到卡片时收了（DockDoor #374、#472、#485）：按鼠标位置判断，`DockPreview.swift`
- 换桌面后预览还挂着：`DockPreview.swift`
- 自动隐藏的程序坞还在滑就摆了面板，偏低、压住图标（DockDoor #483、#506、PR #1765）：等图标停稳再摆，`DockPreviewLayout.Settling`
- 往预览上挪时程序坞收走、预览跟着没了或挂在空地上（DockDoor #200、#348、#364）：按图标现在的位置判断，`DockPreviewLayout.keepsOpen`。DockDoor #354 那种「预览开着就不让程序坞收走」没做，要多一处拦截
- 退出后系统 ⌘Tab 没还回来、还了又被重入关上：`AppDelegate.swift`
- 切到别的桌面上的窗口没跟过去（alt-tab #265、#2435、#3223、#3715、#6064，DockDoor PR #1658）：「App 到前台 + 当 key」不切桌面，要让那扇排到最前（AXRaise），没到再排一次：`WindowFollow.swift`。有人用终端命令关了程序坞的 `workspaces-auto-swoosh` 时谁都切不动，说一声、给恢复命令。没照搬的：alt-tab #5985（26.6.2 上切过去那扇没当上 key，27 上复现不出）、#4507（原来那个桌面记住的前台 App 被换掉）、用私有的 `_AXUIElementCreateWithRemoteToken` 找别的桌面上的窗口（新私有接口，没问过用户）
- 安全输入时修饰键松开收不到（alt-tab #157、#3117）：2026-12-17 查过，结论在 mac-dock-preview 规则里
- 没有屏幕录制授权时退成图标 + 标题，不反复弹授权（DockDoor #893）：`WindowSwitcher.swift`
- DockDoor #1655 / #1589（点击全部失灵）：起因是它一直开着会吞点击的事件拦截，更新后系统不认它的授权。这一族没有事件拦截。**但 Kitty 别处有**（平滑滚动、音量键、鼠标按键……），同一个原因值得那几族看一眼

**2026-12-25 修的**

- DockDoor #625 / #363、alt-tab #5346：切换器回到的不是刚才那扇 → `WindowRecency` 一扇扇窗口记先后，不看屏上谁压着谁
- alt-tab #6020：微信 ⌘H 后切换器里没有它 → `DockWindows.merge` 从窗口服务器全表里认，切过去走 `DockWindows.unhide`

**2026-12-28 修的**（收 PR #119：切换器按 App 记着上次读到的窗口）

- alt-tab #6164（跑一阵后几扇窗口只列一扇，电脑忙时更容易）、#6031（睡醒后挂监听被拒、一直没恢复）、#3589、DockDoor #1054 / #1736（关掉的窗口还列着）：都是记下来的和真的对不上 → 不靠监听，每次拿窗口服务器的全表核对，没读全的、和屏上对不上的不存：`SwitcherWindowCache`
- DockDoor #1638（一个 App 回话慢，整个切换器卡住）：记着上次的、没变就不问它；要问的照旧在主线程等

## `input`

还没修的：排查报告 `input.md` 的 A、B 节。已经挡住的：

**拦截的死活**

- 被系统停用后没重开（Mos、linearmouse、MMF 多条）：`ScrollTap.swift`、`EdgePointer.swift`、`MouseButtons.swift`、`FinderKeys.swift`、`InputBlock.swift`、`MediaKeys` / `KeywordTap` 的 `handle`。
- 自己关上拦截也会来「被停用」的通知，通知里再关一次就停不下来、空闲占半个核（我们自己的 PR #124）：收到通知不许关，`EdgePointer.isSystemStop`。
- 授权运行中被关、整机输入卡死（Thaw #1930、MiddleClick #63 / PR #121）：各处都听 `com.apple.accessibility.api`，一秒后重建。
- 拦截越攒越多、越用越卡（MiddleClick #77 #105 #111 / PR #133、Karabiner #4498）：每次停都 `CFMachPortInvalidate`（菜单栏收纳那一处除外，报告 input A4）。
- 停拦截时等线程退出、死锁（Karabiner #4649、#4655）：停只排一个唤醒，`waitUntilDone: false`，主线程从不等。
- 拦截建不起来就崩（MMF #2122、#2129）：都先判空、记成失败。
- 从别的线程开关拦截崩（Mos #1092）：`ClickTapPort` 的开关、作废在同一把锁里（`EdgePointer.swift`）。
- 后台用户收到手势照做动作（MiddleClick #75）：`AppDelegate+Entry.swift`、`AppDelegate+Lifecycle.swift`。
- 睡醒后不管用（linearmouse #1204、Karabiner #4567）：醒来整条重建；刷新率 2、4、8 秒各再看一次（`SmoothScroll.swift`）。

**滚动**

- 点击也要等拦截（Mos #870 #882 #885 #890）：鼠标按下走只听的那一个（`ScrollTap.swift`）。
- 合成帧的记号写不进去（Mos #1077 #1087 / PR #1078）：换自己的事件源再写（`ScrollTap.swift` `frame`）。
- iOS / Catalyst 类 App 第二次滚不动（Mos #384 #438 #539 #641 #668）：帧不带阶段。
- 目标进程编号被复用（linearmouse PR #1298）：App 退出就从表里去掉（`SmoothScroll.swift`）。
- 远程控制二次平滑（Mos #879 #899 #1016）：`ScrollSmoothing.swift`。虚拟机 / 远程桌面 / Moonlight（Mos #677）：。
- iPhone 镜像（Mos #655 #662 #762，MMF #1015 #1886）：`ScrollSmoothing.swift` + `ScrollTap.swift` `rawFields`。
- 通用控制、数位板被当成滚轮（MMF #1233）：`ScrollSmoothing.swift`。
- 高分辨率滚轮（Mos、MMF #226 一类）：按发送设备认，`ScrollTap.swift` `device(sender:)`。
- 两块屏刷新率不同，慢的那块按快的出帧、一快一慢（MMF #1036、PR #2148）：`ScrollClock.swift` `select`，跟滚轮所在那块的刷新信号。
- 刷新信号跨休眠留着：唤醒后闪退（Mos #1019）、一直按旧的刷新率（Mos #958 #1021、MMF #2112）：每段滑动新建一个 `CADisplayLink`、滑完就撤，`ScrollTap.swift` `ScrollPulse`；刷新率醒来后再读几次。
- 触控板和妙控鼠标分不清（MMF #12、linearmouse #79）：同上。
- 横滚变成网页前进后退（MMF #372）：帧不带手势阶段。
- 去不掉加速（MMF #1512 #533，呼声最高）：`Prefs.smoothScrollAccelerates`，连着快拨越滚越远（`Flicks`）也归它关。
- ⌘ / ⌃ 滚轮缩放（MMF #235 #397、linearmouse #684）：⌘ 默认交给 App，⌃ 默认原样；⌘ 能选平滑缩放（双指捏合，`zoomStep`）。
- 换成捏合缩放会踩的：Firefox 按着修饰键不认捏合（MMF #235 #1525）→ 原样给它；Chromium 系开头一段不理 → 先补一截（`Pinch.primed`）；松了键还在缩（MMF #270、linearmouse #999）→ 松开后滑完就结束；往会话层补发 flagsChanged 让 Illustrator 卡死（linearmouse #970）→ 只清捏合事件自己的修饰键；方向跟着反向变（linearmouse #1023）→ 往前拨一律放大；缩放完马上滚、滚动卡住（MMF #1335）→ 先发结束再滚；Fusion 360、Adobe PDF 不认（MMF #868、linearmouse #1459）→ 没修，加进停用名单。
- 按住 ⌘Tab 时滚不动切换器（Mos #1033）：默认按着 ⌘ 一律放过；选了平滑缩放时，按下 ⌘ 之后又按过键的放过（`keyPressedSinceModifier`）。
- 上下滑到一半改拨左右、按下 ⇧，画面斜着走（Mos PR #1112）：只拨了一个轴就把另一个轴剩下的扔掉（`ScrollSmoothing.swift` `Motion.add`）。
- 一格拆成几十帧，读整数行数的程序滚几十行：行数攒够 10 个像素才写一行（`Motion.step` 的 `lines`）。每个事件至少算一行的程序不看它：下拉菜单开着时不平滑（`SmoothScroll.menuBegan`），iTerm2 的帧定点也写整行（`wantsWholeLines`）；Java 的界面还没修。
- 帧是原滚轮的拷贝，没公开的 175–178 留着整整一格：每帧换成这一帧的像素（`ScrollTap.swift` `frame`；LinearMouse、Mos 发帧时也重写它们）。
- 远程桌面控制端每收到一个滚动事件就让对面滚一整格（RustDesk 的源码）：自带的停用名单（`ScrollSmoothing.swift` `builtInExcluded`）。
- 截图工具自动滚动、键盘滚动发的滚轮又被平滑、反向一遍，长图拼错：按发送进程认，整个放过（`ScrollSmoothing.swift` `scrollSenderNames`、`ScrollTap.swift` `sender(of:in:)`）。
- 按 App 停用（MMF #933 #973 #1084）：有名单，按指针下面的 App 判。

**手势、键**

- 27 上发快捷键叫不出调度中心（MMF #2123）：直接打开系统的「调度中心」App（`TrackpadGestures.swift`）。
- 27 上「按住拖动切桌面」全坏（MMF #1871 等二十多条）：没走那条私有手势事件。
- 手掌误触（MiddleClick #11）：打字后一秒不认长按，角和边另挡。三指拖移冲突（MiddleClick #48 #125）：`TrackpadGestures.swift`。
- 键位映射重连后丢（Karabiner 多条）：键盘连上后 0.5、2 秒各核一次，醒来再核；退出时撤掉（`AppDelegate+Lifecycle.swift`）。
- HID 对象越积越多（Karabiner #4591）：每次现建、用完即放，在主线程的释放池里。

**查过、不用管**

- MMF #2053「27 上拉不动窗口边」：后来有没装它的人也遇到，是系统的问题。
- linearmouse #1331「用久了点击失灵」：它会吞点击再重发；我们不重发点击。

**Jitouch**

- #40 #28 #46、PR #4 #49 拔插、醒来后失灵 → `Shell/Touchpad.swift` 听设备进出和醒来，整份重新列。
- PR #50 没碰到的手指被算进去 → 只认按着的状态。#31 PR #33 点按和手势各来一下 → `ClickCapture`。
- #20 PR #22 界面冻住 → 拦截在自己的线程上，接点按的那个平时关着。#99 设置和识别抢同一份数据 → 识别器只读不可变的一份。

**2026-12-25 修的**

- VoiceInk #1089、linearmouse #1571、Rectangle #1974、Mos #1107：27.3 只勾几个 App 时 AXIsProcessTrusted 照样答有、拦截收不到事件 → `Permissions.isAccessibilityTrusted`（全部）/ `canControl`（某一个）

## `awake`

还没修的：排查报告 `input.md`、`plugins.md` 的 A、B 节。已经挡住的：

**保持唤醒**

- 睡过头剩余时间变负数、到点不停（KYA #68 #157 #267）：存结束时刻、连续时钟，醒来和改系统时间都重算（`KeepAwake.swift` `evaluate`）。
- 起一堆 caffeinate（KYA #203）：不起子进程。锁屏时停（KYA #98，16 个赞，默认关）、低电量停（#24）、定时（#189）、到某一刻（#161）：都有。
- 合着盖子照样睡：系统限制（接着电源和外接屏时除外），设置页写明了。KYA 对 #262、PR #269、#270（要管理员权限改系统设置）都关掉没收。
- **锁屏停不能默认开**（自己踩的，0.12.0 → 0.12.1）：锁着屏让它跑活、接外接屏合盖用的人，升级后一锁屏就停、闲置就睡。

**bluesnooze / KeepingYouAwake**

- bluesnooze #26（18 个赞，醒来重连设备）、#45（9 个赞，只在合盖时关）、#14 #39 睡前关着的别打开、PR #61 缺用途说明闪退、PR #62 接着外接屏别关 → 都做了（`BluetoothSnooze.swift`、`Config/Info.plist`）。
- KYA #98 #108 锁屏时停（默认关）→ `KeepAwake.swift`。#157 #68 #267 过点不停 → 保持唤醒用时刻算（状态屏没有，报告 plugins A1）。断言没有漏放。

## `keys`

还没修的：排查报告 `plugins.md` 的 A、B 节。已经挡住的：

**keycastr**

- #245 #238 #115 全屏里看不见 → 面板能进全屏空间。#171 #278 长按刷屏 → 「×n」。
- #242 中文输入法下取不到字 → 取 ASCII 布局。#128 #323 密码进画面 → 本 App 的密码框不显示、系统安全输入收不到；终端里的 `sudo` 不一定挡得住，规则里写明了不承诺（mac-overlay-panel）。

**KeyCluCask**

- #39 读菜单时把 Firefox 一起卡住 → 主线程外读、整次 1 秒封顶、按了别的键就不要了（`MenuShortcuts.swift`）。
- #82 #103 #60 松手后前台换了 App → 面板不激活、不拿键盘。#110 切桌面时弹出来 → 听桌面切换作废。#111 灰着的不准 → 不信「能不能点」。#10 非 ASCII 键名 → 按键码还原。

## `menubar`

2026-12-24 单独对过一遍，结论和坑在 PLAN §10「菜单栏收纳」，这里不重抄。

**2026-12-30 新图标放哪段（15–26）对过的**

- 旧图标被认错主人、当成新的挪出去，顺序还存坏了（Thaw #2047）：按进程问辅助功能，记过位置的、这次运行里见过的都不算新（`MenuBarTidy.newcomers`、`seenApps`）
- 设了新图标放哪却没生效（Thaw #1069、#1370）：先记下归哪段再挪，挪不成的下次打开再挪（`welcome` → `returnStrays`）
- 「没记过」不等于「新的」：升级后才第一次打开、早就收着的也没记过 → 排在最左的才算（`MenuBarSections.isNew`）
- 登录时一堆一起起来的都被当成新的（Thaw #1531 一类）：刚启动半分钟、刚登录两分钟里不算

**2026-12-30 收起 / 展开的判断拆成 `MenuBarFlow` 时对过的**

- 上一次露出来排的倒计时没停，把后来露的提前收走（Thaw #1571、#1591）：只有一个倒计时，换一步就重排或停掉（`MenuBarFlow.move`、`MenuBarTidy.startTimer`）
- 露过以后再也收不回去（Thaw #1916 / PR #1924、Ice #653）：Kitty 临时露的一律记着回到哪一步，`MenuBarFlowTests` 把先后走全了查

## `launchpad`

还没修的：排查报告 `misc.md`、`scripts.md` 的 A、B 节。已经挡住的：

**启动台（LaunchNext）**

- #282 主网格滚轮没阶段：`LaunchpadModel.swift`（文件夹里漏了，报告 misc A1）
- #275 搜索没结果时 Esc 出不去：`LaunchpadModel.swift`
- #263 拖动中格子被拆、收不到松手：`LaunchpadView.swift` 最外层另收一份
- #239 #285 把妙控鼠标当触控板：`Shell/Touchpad.swift` 按尺寸认
- #267 #280 触发角反复触发：`LaunchpadCorner.swift`
- #277 和系统的启动台一起出：`PinchRecognizer.swift`
- #181 #220 空文件夹、剩一个的文件夹：`LaunchpadLayout.swift`
- #282 PR #283、Liftoff #11、PR #249 没有阶段的**精确**滚轮（高分辨率滚轮、平滑滚动工具）翻不了页：`LaunchpadPager.swift` 的 `LaunchpadWheel` 按格翻，不跟手
- PR #273 方向键带「小键盘」「功能键」标志，⌘← ⌘→ 比不上：`LaunchpadPanel.swift` 只比 ⌘⌃⌥⇧
- #293 更新后换了 bundle id 就丢位置：`LaunchpadLayout.swift` 的 `rekeyed` 按路径认
- #15 「应用程序」里的访达替身不列：`AppCatalog.swift` 的 `aliasTarget`
- #297 不是 App 的「.app」文件夹也列：`LaunchpadCatalog.swift` 的 `isBareFolder`
- #123 卸掉一个后面整页往前补：`merged` 保住页边界
- #87 #246 新装的不出现：`Launchpad.swift` 目录签名 + 5 分钟重扫
- #188 第一次打开慢：`LaunchpadCatalog.swift` 提前画图标
- #271 #268 一个子目录读不了、整次扫描中断：`AppCatalog.swift` 起逐目录 `try?`
- #130 搜到了却不知道它在哪一页：右键「显示它在哪儿」（`LaunchpadMenu.swift`）
- #133 #183 拖不进程序坞、PR #291 改程序坞的 plist 再 killall（会把程序坞整个重启）：`LaunchpadDockDrop.swift` 换成系统拖拽，只给 `.link`、拖完才拆窗口
- #157 F4 录不进来、绑了键码 118 没反应（Apple 键盘的 F4 是媒体键 177 / 131）：`AppDelegate.applyLaunchpadKey`；关过的系统动作退出时要还
- macos-launchy #13「移到第 N 页」的菜单页数一多没法用：不做
- #54 #122 #284 检查更新被 GitHub 限流：`Updater.swift` 先读静态清单 说清是限流

## `finder`

还没修的：排查报告 `misc.md`、`plugins.md` 的 A、B 节。

还没定原因的：

- 右键里我们的整组项连着出现两遍（issue #130，macOS 15.8.3，App 内更新从 0.12.0 升到测试版以后）。`build` 一次只出一份，是访达拿到了两份完整的菜单。
  换包的代码（`Updater.replace`）0.12.0 和现在逐字一样，没找到会留下第二份登记的地方；设置里把访达右键关掉再打开只改偏好，不会重起扩展。
  苹果开发者论坛 126701（2019，FB7611511，没有结论）报过一样的：升级、重装时菜单重复，同时有两个扩展进程，launchd 启动了两次；苹果工程师说像系统的 bug。
  27.3 上看系统日志（2026-12-31，App 内更新一次）：换好以后 75 秒里系统把 App 重新登记了三次（重开时一次，后两次是系统的 `siriknowledged`），
  每次扩展都换新的 UUID，访达拆掉旧的、起新的，两者只差几毫秒，那次都拆干净了。同一天再更新一次就没这么好：0.14 秒里登记了三次，
  访达同时在起新旧两份，系统又把两份一起停掉，之后**一个扩展进程都没有**（右键里也就出不来我们的项，没真点过；系统设置里照旧是打开的）。
  15 上两份都活下来就会是两遍——推断，没有机器看。
  再有人报先看诊断包 environment.txt 的「Finder extension」一节（登记几份、几个进程、各自的启动时刻）；没有这一节的旧版本要这两行的输出（**重启访达之前**）：`pluginkit -mADvvv -i com.yy.kitty-tools.native.finder`（登记了几份、在哪）、
  `ps -axo pid,lstart,command | grep '[K]ittyToolsFinder'`（几个进程、什么时候起的；开着「打开」「存储」面板时多一个是正常的）。
  别按「有几个进程」就让其中一个退出：面板里的那个也是同一个 id。

已经挡住的：

**访达右键（RClick）**

- #61 没选中却把所在文件夹删了、#47 #81 删除没确认：彻底删除必问、默认关
- #160 桌面上新建会弹出访达窗口：`NewFile.swift`
- #44 #68 新建的 xlsx / docx 打不开：用打进包里的真模板（`NewFile.swift`）
- #42 #146 重启后文件夹授权失效：主 App 不开沙盒，动作都在 App 里做
- #126 探测完全磁盘访问时弹框：我们没有这种探测（grep 过）
- #110 扩展不在跑：`FinderMenuTab.swift`；#26 #95 系统设置里没有入口： 给命令
- #37 #55 #86 #90 #104 #105 iCloud、网盘文件夹里没菜单（系统限制）：设置页第一行说明 + 橙字 + 工具栏按钮；2026-12-31 起按快捷键在鼠标旁边弹出同样的几项（`FinderMenuPopup.swift`）
- #124 发布包里扩展没带沙盒：`build-dmg.sh` 自检
- #179 两份同时跑：`AppDelegate+Startup.swift`
- 撞名覆盖：`FileMoves.swift` 不覆盖地改名；跨盘拷完数一遍再删
- OpenInTerminal #156 碰到访达替身时用的是替身自己、不是原身：「拷贝路径」「在“X”中打开」都换成原身（`FinderLink.originals`，issue #129）。
  按类型判断「会不会被运行」「App 认不认得」之前先解开替身和符号链接：系统交过去时会自己解开，照壳子的类型看会漏掉脚本

**Keka**

- #1801 #1502（反斜杠当文件名）→ 系统 tar 自己转成层级，5 种「哪个系统打的」标记都试过（实测）。
- #1705 只差大小写 → `caseClashes` + `recover`（两种 Unicode 写法那一半还没修，报告 plugins A2）。
- #1409 解到一半停掉的残留 → `FileMoves.discard`、下次启动清 `.kitty-<UUID>`。
- #885 压完先核对再删原件 → `Archives.verify`。#1631 覆盖同名 → 在临时名里做、`land` 不覆盖。
- #758 密码不对也留一堆空文件 → 退出码不是 0 整个扔掉、再问一次密码。
- #488 #1236 路径里有 `*` → `./名字` + `-C`，排除名单和解压写法都转义（`escapedForTar`）。
- #176 #285 #571 #1046 .app 解出来签名坏了、属性丢了 → 用我们的参数实测签名还在。
- #1747 超过 4 GB 的单个文件、6 万多个文件的 zip → 实测正常。
- 恶意包（`../`、绝对路径、先放符号链接再往里写、硬链接指到外面）→ 实测外面一个文件都没写到，退出码 1，我们整个扔掉。
- 跳过名单碰到韩文、带重音字母的文件夹名（两种写法）→ 实测照样跳过。

## `updater`

还没修的：排查报告 `misc.md` 的 A、B 节。已经挡住的：

**更新（Sparkle）**

- #936 #1012 从 DMG 或被系统挪到临时位置运行：`Updater.swift`
- #1476 隔离属性跟过去：`ditto --noextattr`
- #441 替换不完整：换之前、换之后各验一次签，不过就换回来
- #2946 关机途中装更新：原子替换 + 启动时清备份
- #870 #2928 等着装时又出了更新的： 重查
- #31 #1228 降级： 版本号再比构建号
- 更新完没有自己打开（自家用户 2026-12-31）→ 旧进程没了，LaunchServices 晚 10–210 毫秒才注销它，这中间 `open` 去叫那个死掉的实例、报 -609 / -600，什么都没打开：`open` 要看退出码、没成再试（`Updater.relaunchScript`）。Sparkle 先等旧的退出再换包，中间隔着安装，碰不上；它的 #525 是换包后马上登记、`openFile` 打不开，#1116 是退出的通知会漏、2 秒后再看一眼
- #1283 换证书后不认：只认团队（`Updater.requirement`）

**登录项、状态栏**

- RClick #176 登录时启动会弹窗口：我们登录启动不弹
- 从 DMG 里打开就登记了登录项：`Settings/GeneralTab.swift` `LaunchAtLogin.isInstalled`
- 拔外接屏后浮动便签跑到屏外 / 回不去：`NoteFloat.swift` 记着原来那块屏

## `notes`

还没修的：排查报告 `notes.md`、`notes-windows.md` 的 A、B 节。已经挡住的：

**边缘那叠、浮动便签、全部便签窗口**

- noty #14 / #15 打第一行字时便签上下跳 → 打开那一刻定住顶（`NoteDeckModel.swift`）
- noty #11 / #13 / #27 药丸放大成那叠时闪到角上 → 药丸和那叠是两块窗口（rule.md §12）
- noty #48 浮着的那张叫不到那叠上面 → `NoteFloat.beginMove` / focus 都 `orderFrontRegardless`，同层级
- noty #27 没勾也盖在全屏上 → 药丸按 `overFullScreen` 加全屏标志（`NoteDeckPill.swift`）
- noty #54 左右边、#19 不想看见药丸、#6 一直展开 → 都有设置（`NoteDeckOptions.swift` 等）
- noty #58 重开后密钥丢、便签全空 → 正文不加密（PLAN 拍板 D②）
- noty #44 编辑器拆掉后 ⌘Z 崩 → 每条便签自己的撤销栈，换一条换新的（`NotesWindow.selectionChanged`）
- Snapzy #544 / #584 macOS 27 上 SwiftUI 窗口按背景拖不动 → 浮动便签自己跟鼠标挪，`isMovable = false`（`NoteFloatPanel.swift`）
- fsnotes #1268 在查找框按 ⌘⌫ 删了整条便签 → 焦点在输入框时让给输入框（`NotesWindow.swift`）
- fsnotes #1486 / MiaoYan #293 右键 / 点的是一条、动的是另一条 → 全部按编号，不按行号（`NoteSheetModel` 的 `target(_:)`）
- fsnotes #1663 同步后选中丢了 → 按编号选中，还在就不动（`NotesWindow.selection(keeping:)`）
- fsnotes #527 / #1394 快打搜索词时焦点跳进正文 → 搜索只换选中，不给正文焦点（`revealSearchHit`）
- fsnotes #1911 / MiaoYan #29 #154 编辑后乱重排 → 排序是稳定的纯函数，手动排序时不动（`NotesWindow.byModified`）
- fsnotes #1242 / #2059 删一条把别人还在用的图也删了 → 图片满 30 天没人引用才删（`NoteImageStore.orphanPlan`）
- fsnotes #1967 非 ASCII 正文搜索极慢 → 先折成字节再比、按便签缓存（`NoteStore.foldedKey`）
- fsnotes #1903 / #1128 / MiaoYan #575 固定状态丢 → 固定存在库里，和文件属性无关
- fsnotes #1421 快速记一条没拿到焦点 → `OverlayPanel` 当 key 后聚焦
- MiaoYan #137 / fsnotes #1096 #1432 文件名里的 `/`、感叹号、日期被改 → 只换 `/ : \` 和控制字符（`NoteMarkdownFiles.fileName`）
- MiaoYan #360 只改大小写说已存在 → 导出总是写进新文件夹（`makeFolder`）
- MiaoYan #545 置顶的窗口盖住设置 → 那叠打开设置前先收起；浮动便签留着是定好的取舍（rule.md §12）
- 导入路径逃逸（`../`、替身指到外面）→ 解析符号链接后核前缀（`NoteMarkdownFiles.swift`）；图片大小、像素上限（`NoteImageStore.swift`）
- 拖文件经过边缘误扇出（boring.notch #875 同类）→ 不扇出；那叠开着时从别的 App 拖图也不收（`NoteDeck.watchRelease`）
- 备份恢复中途退出 → 先挪旧库、再改名换上，没换完下次重新问（`NotesBackup`）
- 确认框开着时别处放回的不会被永久删除（`NotesWindow.eraseBatch`）

**编辑器（CotEditor、FSNotes、妙言、noty）**

- 妙言 #489、noty #2（重画打断中文输入、组着的字丢了）：`Notes/NoteTextView.swift` 的 settle、setText 组字中都不动
- 妙言 #569 / PR #570、#343、FSNotes #1447、妙言 #431（组字中回车跳走、Esc 退出）：他们是在按键监听里抢在输入法前面；我们走 `doCommand(by:)`（NoteTextView）和 `doCommandBy`（`CommandTextField`），组字时这些键到不了这里
- 妙言 #418（标题按 Tab 丢字）：标题每打一个字就交出去（CommandTextField 的 textChanged）
- 妙言 #101 #301 / PR #574、FSNotes #772（代码里的下划线、星号把正文染斜）：`Notes/NoteMarkdown.swift` 先认代码；词中间的 `_` 不算
- 妙言 #599（一个 `~` 也当删除线）：只认正好两个
- 妙言 #552 #553、FSNotes #1944 #1558 #1759（中文里紧挨着的粗体、删除线不生效）：标记两边不要求空格
- CotEditor #822 #1490（代码块里的 `#` 当标题）：块里的行按原文
- CotEditor #1631 #2020（引号被改）：`NoteTextView` 建的时候关了
- FSNotes #1323 #1310、妙言 #94（代码块里的中文看不见、打不进）：等宽字的行也走同一套排法，没有把字染成底色的路
- FSNotes #1721 #1701 #1586、妙言 #142 #140 #117（回车后光标跳回、滚动位置乱跳）：没找到同样的根因，我们不在打字时整篇换字
- FSNotes #1445 #1815、妙言（整篇改写没进撤销栈）：每处改字都走 shouldChangeText，换正文时清栈
- FSNotes #1987 / PR #1988（搬行之后样式留在旧样子）：换字一律带基础样式再重排
- FSNotes #2060 #2059 #1242（删便签把别人还在用的图也删了）：图没人引用满 30 天才删
- FSNotes #1211（Windows 换行）、CotEditor FB25382354（删 `\r\n` 只删一半）：真的 NoteTextView 上粘 CRLF 再退格、往前删，都整对删；加粗、上色、任务在 CRLF、单个 CR 的行上都对
- FSNotes #2067（服务菜单报「没给有效数据」）：真的 NoteTextView 按服务的类型写出、收回都对，和系统文本视图一致
- CotEditor #2086（零宽字符堆里移光标闪退）：120 个零宽字符里左移、退格没事
- 妙言 #232（行首很多空格卡死）：一行 20 万个空格再打一个 0.16 秒；FSNotes #1283 #1855、妙言 #451 #170 #227（长文打反引号卡）：445 KB、4000 个代码块的正文，打一个字或反引号约 30 ms（-O，屏外）
- CotEditor #2153（撤销后旧颜色回来）、#2208（粘贴多出空格）：我们的粘贴不走系统的智能空格，每次改字后按行重排样式
- noty PR #44（撤销已关掉的编辑器闪退）：离开窗口清撤销栈
- noty #14 / PR #15、#60 #64（打字时便签跳、编号跟上）：编号已有 `NoteTasks.renumber`；前者在那叠，另一路看
- CotEditor #2169（27 上系统听写，文字重复一遍）：**他们没有修法**。作者没复现，怀疑是系统的（VS Code #213149、Typora #4051 同样），时有时无，只见过日语听写 + 实时转换，唯一的建议是关掉实时转换。我们这边：组字期间不碰正文（`Notes/NoteTextView.swift` 的 settle、setText 都先看 hasMarkedText）。小脚本拿真的 NoteTextView 和系统原样的文本视图，喂一样的随机「改写未确认的字 / 带替换区间确认 / 回头改刚确认的字」，5600 步，正文、组字区间、光标没有一处不同。系统自己重复的话我们也会跟着重复，但不会多添乱

## `sync`

还没修的：排查报告 `notes.md`、`misc.md` 的 A、B 节。已经挡住的：

**便签与同步（noty、Joplin）**

- noty #2 输入法组字时正文被换掉：`NoteSyncer.swift` 正在编辑的不换
- noty #60 #64 有序列表重新编号：`NoteTasks.swift`
- noty #33 云盘没下载完当成删除：`NoteSyncDisk.swift`，只删有墓碑的
- noty #48 浮动便签再点不回到最前：一律浮动层级
- noty #58 密钥丢了库打不开：我们不加密，另有每日备份和恢复
- Joplin #883 #3861 #5553 换了位置 / 目录变空就把本机删光：标记核对 + 刹车（`NoteSyncFolder.swift`）
- Joplin #5738 #13611 电脑时钟不准引起覆盖和冲突泛滥：看版本钟、不看时间；同一个冲突各台另存的是同一条（`NoteSync.swift`）
- Joplin #12272 服务器恢复成旧快照：`NoteSyncFolder.swift`
- Joplin #6517 时间戳旧的文件被忽略：按 ETag 比

**WebDAV**

- 密码跟着跳转泄露：`Storage/WebDAV.swift` 去掉请求头，别的主机来要密码不给（读代码）
- 跳转后方法变成 GET：回环实测 301 / 302 / 307 / 308 下 PROPFIND、PUT、DELETE、MKCOL、MOVE 都保持原方法
- #537 中文路径转码、NFC / NFD：`WebDAV.swift` 解码并统一后再比
- #345 奇怪的 href：按最后一段取名字
- #987 #1038 密码带特殊字符：按 UTF-8 编 Basic
- #1177 删除失败被吞掉、文件复活：`WebDAV.swift` 失败会抛，`NoteSyncServer.swift` 删成了才销账
- #344 子文件夹没建就写、409：`NoteSyncServer.swift`
- href 写成 CDATA：回环实测能解
- 同步时正在打字：`NoteSyncer.swift` 正在编辑的先不换

**2026-12-25 修的**

- 反向代理卸掉 https 时 MOVE 被拒（nginx 400、Apache 502），图片一直传不上、临时文件越攒越多 → `NoteSyncServer.upload` 删掉临时的、直接 PUT，临时名定死

## `os27`

还没修的：排查报告 `os27.md` 的 A、B 节。已经挡住的：

**截图、窗口**

- macshot #499 主路径：`Screenshot/ScreenCapture.swift` 用 content filter，不按区域截（例外：盖菜单栏的那张图，报告 os27 B8）。
- Snapzy #595（窗口截图倍率不对）：取冻结的那一帧、按 `pointPixelScale` 算。
- Snapzy #596：不是系统问题，是他们把滤掉的窗口贴回去时上下翻了；我们不贴回。
- Snapzy #696 / #701 → PR #707（27.2 起 `onContinuousHover` 只报第一个位置，准星不动）：框选是 AppKit 视图，`SelectionView+Mouse.swift` 每帧自己读指针。我们只有 `Settings/AboutTab.swift`（图标跟着歪）、`Settings/Illustration.swift`（猫眼跟随）两处装饰用它，27.2 上可能不跟，无碍。
- Snapzy #690 / PR #692（框选时全系统输入锁死）：我们框选不建拦截；状态屏见报告 os27 C4。
- Snapzy #943（屏幕最顶一排像素不算在矩形里，第一下拖丢）：事件走 AppKit 不丢；放大镜在顶沿那一排不跟（`SelectionView+Mouse.swift`），看不出来。
- alt-tab #6215 / PR #6116 / #6217（查授权时弹框或误判）：只用 `CGPreflightScreenCaptureAccess`。
- alt-tab #6216、#6219（27.2.1、27.4 截缩略图时整机一顿）：我们只在预览、切换器开着时截，不常驻；有人报卡顿时先想到它。
- alt-tab #6076 / PR #6077、yabai #2851、hammerspoon #3897（调度中心换了进程）：`Launchpad/LaunchpadMissionControl` 认 WindowManager 的整屏窗口。
- DockDoor #1661（「用 Siri 写作」的小窗混进切换器）：`DockPreview/DockWindows.swift` 只收标准窗口和对话框、要够大。
- macshot #479、flameshot #5039 / #5040（主目录在外接盘上就截不了）：系统的问题，留作客服答案。

**识字**

- macshot #439 / #482 / #508 / #539、Snapzy #842 / #847 / #688、Easydict #1376：用新的 `RecognizeTextRequest`（`Clipboard/OCR.swift`）；按系统版本 + 构建号记「编好了」，系统一更新就重编，在子进程里先编；识别失败和「没有字」分开。

**拖放、菜单栏**

- Atoll #996 / #997 / #1023（27 上拖放目标黏在一开始那个视图）：`Shell/Island.swift` 一个 AppKit 视图接全部。取到的是文件引用网址那半条：`Island+Shelf.swift` 用 `readObjects`，不拿字符串拼网址。
- QuickRecorder #281 / #285 / #294 / #297（一个图标上几个按钮认不出点的哪个）：录屏停止项、岛上的菜单栏项整个按钮一个动作。例外是小箭头（报告 os27 A4）。
- SwiftBar #559 / PR #568、nextai-translator #1951：不走那条路。

**快捷键**

- KeyboardShortcuts #241、Maccy #1571 / #1572、MonitorControl #1899、MeetingBar PR #1054（录制框录不进）：都是同一个库的监听器被提前放掉；我们自己的 `Shell/HotKeyRecorder.swift` 强引用着，录的时候停全局热键。

**授权、窗口激活**

- MeetingBar #1053 / #1060 / PR #1076（开关开着却没问过日历）：`Settings/IslandPages.swift`、`MenuBarTidyTab.withCalendar` 按「问没问过」分。
- MonitorControl #1923（设置窗打不到前台）：`Settings/SettingsWindow.swift` 没到前台就换另一种激活。
- 27 起别的 App 的数据默认读不到（161835690、178668601；挡哪些在系统的 XProtect 数据里，27.3 上有 Chrome、Edge、Brave、Firefox，随时会加）：
  - 列目录失败别用 `try?` 当成空的——会说成「没找到文件」（用户 2026-12-28 报的；同样的错 Firefox 2078922、chatgpt-cli PR #44、wazuh #42718）。`Launcher/Browsers.swift` 的 `missing` / `failure`。
  - 只有 EPERM 是系统挡的；EACCES 是权限位，去系统设置里开什么都没用。连 `stat` 都被拒时，按路径列目录报的是「没有这个文件夹」，要用带 URL 的 `contentsOfDirectory(at:includingPropertiesForKeys:)`。
  - 要的授权是 隐私与安全 › 文件与文件夹 里那一家的开关，不是完全磁盘访问权限（ssoxy #325、Firefox 2068462）；用 27 SDK 编的 App 被挡时系统不弹框也不通知，得自己说。
- MMF #2122 / PR #2129：八处拦截都先看建没建起来。DockDoor #1772、27.3「选取 App」部分授权：还没修（报告 recording A2）。
- stats #3716 / #3658 / #3774（更新后开出两个）：`App/AppDelegate+Startup.swift` 单实例，重开等旧进程退完（`Updater.relaunch`）。Loop PR #1234（两份几乎同时启动时留下的是旧的）只在 50 ms 内连开两份时有别。
- stretchly #1889 / PR #1908、Atoll #1014（专注模式认不出、关了还亮着）：`Shell/SystemFocus.swift` 读日志，27.3 上只读地查了一天的日志：5 行里 3 行开、2 行关，格式都对得上我们的解析。
- alt-tab #6051 / #6049：`KeepAwake.swift` 不无限重试；#6049、#6160 是公司设备策略。

**发布说明里对过、没用到的**：文件承诺接收（176048351）、手势识别器（173551081）、`NSAlert` 按钮颜色（132024038，我们用 `hasDestructiveAction`）。27.3 起发合成输入的 App 会有「正在控制」的系统指示（192728601、192585326），用户问起时知道是它。macOS 28 不再支持 Intel App。

**没有根因 / 无关**：alt-tab #6183、DockDoor #1637、linearmouse #1580（指针加速）、Karabiner #4617、Mos #1099（快滚回弹，维护者在要数据）、Mos #1110（几小时闪退，没结论）、EcoPaste #1438（网页壳的点击判定，2.0 换原生修好）、CotEditor #2169（听写重复，没复现）。

**2026-12-25 修的**

- Clipy PR #797、Snapzy PR #773、macshot #313：27 上菜单项的图默认不画 → `NSMenuItem.showsImage()`；SwiftUI 菜单加 `.labelStyle(.titleAndIcon)`
- 27 上先开 `canChooseDirectories`、后设 `allowedContentTypes` 会被改回去 → `NotesTab.importPanel` 的先后

**2026-12-25 第三批修的时候自己踩的**（修法照抄同类项目时容易漏的那一半）

- 借剪贴板发 ⌘V：发完不等对方读就写下一份，对方读到的是下一份 → `Paster.restoreDelay`、`PasteQueue.readDelay`；连着粘、粘贴队列、退出 App 三处都要想
- 「停下来等人」的保护要想那个条件自己会不会变：坚果云列目录正好满一页就停，不同步个数就不变，永远停着
- 停掉一个定时器之前看它还管着什么：状态屏锁屏时停了自动结束，防睡眠也跟着没人放
- 清「没有记录的文件」前先问库是不是空的：库丢了重建成空的，也是「全都没有记录」→ `ShotHistory.removeOrphans`
- `Process` 的参数会把文件名拆成分解写法（合着的「한글」进了 zip 就散架），`tar -T` 的名单文件不会；名单里回车符也算换行

**2026-12-28 自己踩的**

- 自画的 SF 符号只放了中号：SwiftUI 按名字取时小号、大号什么都不画，26 起窗口工具栏给的是大号，按钮成了空圆 → `icons/build-icons.swift` 三档都出，`SymbolImageTests.drawsAtEveryScale`。`NSImage` 会退回中号，拿它验看不出来

**2026-12-29 修的**

- List 的行自己画选中、把系统的关掉：`selectionHighlightStyle` 表格一份、每个 `NSTableRowView` 自己还有一份，画不画看行的。只关表格会漏行，漏了一行时表格的属性照样是 `.none`，单测只看表格查不出来；自绘用了别的强调色时四角露出两种颜色 → `NativeHighlightOff` 连自己那一行一起关、KVO 守着（SnapshotKit 22e08155 改成只关行，orbit 8e06674e 表和行都用 KVO 守，bloom 3df9d88b 是同一个现象）。别在 KVO 回调里动表格：行正往里放时改表格会让某一行没量高（pointman 7ce195a5）
