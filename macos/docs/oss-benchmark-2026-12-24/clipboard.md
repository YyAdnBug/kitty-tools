# 剪贴板 + 片段展开 + 粘贴：对标 Maccy / Clipy / EcoPaste / espanso

> 2026-12-24 对标排查的原始报告，归档只查不改。**修法以同目录 `README.md` 为准**（这里的「最小修法」有的会误伤别处，理由在 `refute.md`）；提到的 `scratchpad/bin/…` 小脚本没进仓库。

我们的代码：`仓库根目录`（下面的路径都省略 `macos/KittyTools/`）。
看过的范围：四个项目的 issue / PR 标题扫了一遍（espanso 只筛 mac 相关），正文和讨论认真看了 40 条以上；代码通读了 Maccy 的 `Clipboard.swift`、`HistoryItem.swift`，Clipy 的 `ClipService`、`PasteService`，EcoPaste 的 `internal/native/macos/pasteboard.go`，espanso 的 mac 注入 / 剪贴板 / 检测三个原生文件。
没有构建、没有跑探针，所以「触发步骤」都是照代码推的，再配上对方已经复现的证据；哪些没在本机复现写在每条里。别的会话正在改这份代码，行号以 2026-12-24 晚上的为准。

## A. 确认有的问题

### A1｜P1｜借用剪贴板时把来源 App 的所有类型都要一遍，会改动用户的 Word 文档
- 位置：`Shell/Paster.swift:77-86`（`snapshot()`）。调用处：`SnippetExpand/SnippetExpander.swift:255`（片段展开）、`Translate/SelectionReader.swift:71`（划词 ⌘C 兜底）、`Transcribe/HoldToTalk.swift:662`、`:687`（按住说话，每说一次都走）。
- 触发：在 Word 里复制一段字 → 到别的 App 里打片段关键词、按住说话，或在读不到选区的 App 里划词翻译 → 原来那份 Word 文档被加上隐藏书签（文档变成「已修改」），复制的是标题 / 编号时粘贴交叉引用会坏。来源 App 供数据慢时（远程桌面那边复制的大段内容），这一下还在主线程上等。
- 原因：
  ```swift
  for type in item.types {
    if let data = item.data(forType: type) { copy.setData(data, forType: type) }
  }
  ```
  `com.microsoft.Link-Source`、`com.microsoft.ObjectLink` 是承诺类型，有人来要，Word 才现场建一个书签当链接目标。现有的 ponytail 注释只想到「会慢」，没想到要数据本身有副作用。
- 对方：Maccy #613（Word 里冒出书签）、#770（交叉引用粘贴报错），两条都已修：两种链接类型同时出现时，连同 pdf 一起不读；`dyn.*`、`com.microsoft.ole.source.*` 开头的也不读。Maccy #1670（没关）：InDesign 2026 被要某种承诺类型时直接崩，对应 PR #1671；Clipy #65 是同一个 InDesign 症状。
- 最小修法：`snapshot()` 的循环里跳过一张小名单：`com.microsoft.Link-Source`、`com.microsoft.ObjectLink`、前缀 `com.microsoft.ole.source.`、前缀 `dyn.`。只改这一处，四个调用处都好。不要改成「只存常见的几种」：那样 Figma、Excel 这类私有类型就还原不回来了。
- 怎么验：把「哪些类型要跳过」写成纯函数加单测；真机：Word 新建文档、保存、复制一段 → 备忘录里打关键词展开 → 回 Word 看 插入 › 书签（勾「隐藏书签」）有没有多一条、标题栏有没有变成已编辑。
- 没在本机复现（没装 Word 就验不了），证据是 Maccy 两条已修的 issue。

### A2｜P1｜剪贴板里同时有文件地址和正文 / 图片时，只记了文件路径
- 位置：`Clipboard/ClipboardWatcher.swift:237-245`。
- 触发一（通用剪贴板）：iPhone 的 Safari 里复制一段网页文字，或者在照片里复制一张图 → Mac 这边的历史里是「1 个文件」，路径指向系统的临时目录；系统清掉临时文件后再粘 → 「文件已被移走或删除」（`Clipboard/ClipboardPanelModel.swift:1091`），那段字、那张图就没了。
- 触发二（截图工具）：CleanShot X 复制截图时同时放 `public.png` 和 `public.file-url`，继续标注会覆盖同一个文件 → 历史里只有路径，从旧的那条粘出来是新图；它清理媒体文件后就什么都粘不出来。
- 原因：先 `readObjects(NSURL, urlReadingFileURLsOnly)`，有文件就 `store.record(item); return`，`remote` 早就算好了却没用上，后面的文字、图片分支走不到。
- 对方：Maccy #397（时有时无：维护者复现过一次，后来在 12.5 上又复现不了；用户在 13.4 + iOS 16.5 上说「iPhone 的 Safari 里复制网页文字」能稳定复现），修在提交 89ee245d：带 `com.apple.is-remote-clipboard` 又有文字 / 图片时忽略文件地址；只有一个 jpeg 文件地址时当场把图读进来。这套规则和三条单测到 2026-12 的主干还在。CleanShot 那种是 Maccy #1676 / PR #1678（没合）。iTerm2 也为同一件事改过（e20198a7）。
- 最小修法：进文件分支前加一个判断。① `remote` 而且有非空文字或 png / tiff → 不走文件分支；② `remote`、只有一个图片文件地址、没有内嵌图片 → 在主线程外读这个文件，走 `images.save`；③ 不是 remote、只有一个文件地址、扩展名是图片、有 png / tiff、**没有** `.string`（访达复制文件一定带文件名的文字和图标 tiff，要排除掉）→ 按图片记。
- 怎么验：判断写成纯函数（类型列表 + 文件地址 → 走哪一支）加单测；真机走 HANDTEST 剪贴板第 14 条（iPhone 照片，现在没勾），另加一条「iPhone Safari 复制一段网页文字」。
- 通用剪贴板那一半没有本机真机记录，27.3 上还带不带文件地址不知道；「有文件地址就一定丢正文」是代码里确定的，CleanShot 那一半照这个必中（本机没装，没试）。

### A3｜P2｜轮询正好落在「清空」和「写入」之间时，这次复制永久漏掉；读到一半换了内容也不查
- 位置：`Clipboard/ClipboardWatcher.swift:201-206`（先记 `lastChangeCount` 再读）；`Translate/SelectionReader.swift:82-85`（changeCount 一变就马上读字）。
- 触发：来源 App 先 `clearContents()`、过一会儿才写数据（清空之后才现编图片，或者一种类型一种类型地放）。changeCount 只在清空那一下加，之后写数据不再加。0.3 s 的轮询落进这条缝 → 读到空的，什么都不记，下一轮 changeCount 没变 → 再也不看。缝越宽越容易中：约等于「缝宽 ÷ 300 ms」。划词那边每 12 ms 看一次，比例更高，结果是「没有选中文字」，而且接着就把原剪贴板写回去。
- 另一头：先读 `types` 查隐私标记，后面才读正文。中间剪贴板被换成带「隐藏」标记的密码时，会拿旧的类型表放行新的内容。平时这段时间极短，但来源供数据慢的时候会拉长。
- 对方：mac 上的「偶尔漏记」一直没人找到原因（Maccy #1680 没关、#921、#280、#528）；EcoPaste PR #1367（已合，Windows）是同类竞态，读失败后隔 15 / 35 / 75 ms 重试就好了；Clipy `ClipService.create` 读完再核一遍 changeCount，对不上就不存；Maccy PR #1671 在私有剪贴板上验证过「清空之后再写，changeCount 不变」。
- 最小修法：① `types` 是空的时候不急着认账，把 `lastChangeCount` 退回去，最多再等两轮（真的只是清空剪贴板的，两轮后认账；`onChange` 别重复报）；② 读完正文、入库前加一句 `guard pasteboard.changeCount == changeCount`；③ 划词那边 changeCount 变了但字是 nil 时，再等一两个 12 ms。
- 怎么验：在自己起名的剪贴板上写单测（清空 → 轮询一次 → 写入 → 轮询一次，应该记到一条）。
- 出现的频率没量过，所以只给 P2。

### A4｜P2｜用输入法打以符号结尾的关键词，会多删用户前面的字
- 位置：`SnippetExpand/SnippetExpander.swift:238`、`:245`、`:264`（⌫ 的次数固定是 `match.keyword.count`）。
- 触发：关键词是「字母 + 符号」（`cap/`、`:mail:`、`sig;`），输入法在韩文 2-set 或拼音模式下打它：字母先进组字，最后那个符号让它上屏 → 屏幕上的字比按键少（`cap/` 变成 `ㅊ메/`，拼音里字母变成一两个汉字）。这时 `isComposing` 已经是 false，照关键词的长度删 → 把前面用户自己的字也删掉几个，再贴上片段。
- 原因：拦截认的是按键给的字，删的是屏幕上的字，两边的个数只在「没上屏」时对得上。2026-11-22 的探针只试了 `;` 开头、字母结尾的（PLAN §10「片段展开」），字母结尾时还在组字，会被挡住，所以没碰到。
- 对方：espanso PR #2835（没合，mac 上复现，例子就是 `cap/`、`dls/`），做法是按 2-set 规则模拟出屏幕上有几个字。
- 最小修法：不用模拟。当前输入源是输入法、关键词里有字母、又不是字母结尾时，先用辅助功能读插入点前面那一段（现成的 `SnippetExpander.typedRange(of:in:selection:)`，:321，便签里已经这么核对），正好是关键词才展开，读不到或对不上就不展开。
- 怎么验：「要不要先核对」写成纯函数加单测；真机：系统拼音下在备忘录里先打「你好」，再打 `cap/`，「你好」要还在。
- 韩文是对方复现的；拼音是照同一段代码推的，没试。

### A5｜P2｜刚按完 ⌘C 马上划词翻译，刚才那次复制不进历史
- 位置：`Clipboard/ClipboardWatcher.swift:163-168`。
- 触发：⌘C 之后 0.3 s 内（轮询还没看到）按划词快捷键，前台又是辅助功能读不到选区的 App（走 ⌘C 兜底）→ `pause()` 只是置个标记，`resume()` 把 `lastChangeCount` 对齐到最新 → 刚复制的那一条没有记录，剪贴板本身会还原，所以只有回头翻历史时才发现。
- 最小修法：`pause()` 里先 `poll()` 一次再置标记，一行。
- 来源：对照 Maccy 的时序时顺手看到的，没有对应的 issue。
- 怎么验：注入剪贴板的单测，或真机在 VS Code 里连着按 ⌘C、⌥D。

## B. 需真机确认

### B1｜成立的话是 P0（整个 App 卡死）｜刘海岛的详情用中间截断，碰到特定文字 CoreText 会死循环
- 位置：`Shell/IslandView.swift:542-551`（`inlineDetail`，一行 + `.truncationMode(.middle)`）、`Shell/IslandBoard.swift:195-200`（最近的提示）；文字从 `Shell/Island.swift:569` 的 `Island.excerpt` 来，它只取第一行前 24 个字，不滤特殊字符。同样写法、外来文字的还有 `Launcher/LauncherPanelView.swift:661`、`:819`（脚本输出的副标题）、`DockPreview/WindowSwitcherView.swift:106`（窗口标题）。
- 触发：从聊天软件、邮件、备忘录复制一句带两个以上小图 / 表情图的中文（每个图在纯文本里是一个 U+FFFC），或者从网页复制到「U+200C 中文 U+200C U+200C」→ 在剪贴板面板里 ⌘Y 放大后 ⌘C、把它排进粘贴队列、或在翻译浮窗里复制原文 → 岛上显示这句摘录 → 主线程 100%，快捷键、菜单、面板全没反应，只能强制退出。外部推送也能触发：`Shell/NotifyLink.swift:87` 的 `clean` 会去掉 U+200C，但 U+FFFC 属于「其他符号」类，放过去了。
- 对方：Maccy #1520（macOS 26.6.2，附最小复现，5 次 5 次卡死，已修 #1524）、#1658（**macOS 27.0**，U+200C + 中文，没关，修复 PR #1662 没合）、PR #1382（同一个栈 `__NSCoreTypesetterTruncateLine`）。三条都说只有中间截断会卡，尾部截断没事。
- 为什么放 B：对方在 27.0 上复现，用户的机器是 27.3，系统可能修了；而且要求特定的视图结构，我们的 `if let detail { … }` + `frame(maxWidth:)` 像，但没试。
- 我们没有「一打开就卡」的风险：剪贴板列表是尾部截断（`Clipboard/ClipRowView.swift:88`、`:99`、`:109`、`Clipboard/ClipCard.swift:279`），岛上的提示不存盘，重新打开就好。
- 怎么验（不用跑我们的 App，几秒）：单文件 Swift 程序，`NSHostingView` 里放 `HStack { if let d { Text(d).lineLimit(1).truncationMode(.middle).frame(maxWidth: 200, alignment: .leading) } }`，文字取 `"\u{FFFC}复制粘贴测试\u{FFFC}"` 和 `"\u{200C}中\u{200C}\u{200C}"`，取 `fittingSize`，另起一个线程 5 秒没回来就打印并退出；再用 Maccy #1520 正文里那个视图结构跑一遍当对照。
- 最小修法（成立时，不成立也值得顺手做，27.0–27.2 和 26 的用户还在）：`Island.excerpt` 和 `NotifyLink.clean` 里按 **Unicode 标量**去掉 U+FFFC、U+200C（按 Character 滤会漏掉后面跟着组合符号的），再把脚本副标题、窗口标题两处也过一遍。只改显示用的字，不动剪贴板里存的。

### B2｜P1（用微软远程桌面的人）｜面板里粘贴，远程那边只打出一个 v
- 位置：`Shell/Paster.swift:173-181`（⌘V 的 flags 只有 `.maskCommand`）。
- 触发：微软 Windows App（以前的 Microsoft Remote Desktop）在前台、键盘模式是 Scancode → 从剪贴板面板 ↩ 粘贴 → Windows 里出来一个「v」。
- 原因：真键盘的 ⌘ 事件带着「左边那个 ⌘」的设备位（0x000008），这类 App 看的是设备位，我们没给。
- 对方：Maccy #365（26 条讨论，发版前维护者自己复现过）、#970、Flycut PR #18，修法都是 flags 上再或一个 `0x000008`；espanso #123、#463 同一症状。Unicode 键盘模式下这个修法不管用（Maccy #365 里说明了）。
- 和 PLAN 的关系：PLAN §10「照别家的坑查一遍」（`macos/PLAN.md:3517`）想到了「只看全局修饰键的 App 会收成 v」，结论是放进片段的「不展开」名单。但剪贴板面板的粘贴、粘贴队列、按住说话、划词替换也走这一处，它们没有名单可放。
- 最小修法：一行，`CGEventFlags(rawValue: CGEventFlags.maskCommand.rawValue | 0x8)`；划词的 ⌘C（`Translate/SelectionReader.swift:79`）同样。
- 怎么验：装 Windows App 连一台 Windows，Scancode 模式下各粘一次；再看 Electron、终端、WPS 里照常。

### B3｜P2｜输入框有灰色自动补全时，关键词的第一个字删不掉
- 位置：`SnippetExpand/KeywordTap.swift:126`、`SnippetExpander.swift:264`。
- 触发：浏览器地址栏、系统聚焦搜索、VS Code 的行内补全：打完关键词的那一刻后面自动补了一段选中的字 → 第一下 ⌫ 只删掉补全 → 剩一个字母，结果是「m你的邮箱」这样。`;` 开头的关键词一般没有补全，全字母的容易中。
- 对方：espanso #1747（聚焦搜索，没关）、#914（24 条，没关）、#675（VS Code 的 Markdown，21 条，没关），一直没修。
- 怎么验：Chrome 地址栏里打一个访问过的网址开头那几个字母当关键词；聚焦搜索里再打一次。
- 可能的修法：展开前已经在问焦点元素的组字范围，顺便问 `AXSelectedTextRange`，长度大于 0 时多发一下 ⌫。能稳定复现再做。

## C. 他们做得更好、值得考虑的

1. **⌘V / ⌘C 按当前键盘布局查键码（Dvorak、Bépo）**
   - 多少人要：Maccy #482（74 条讨论、6 个反应）、#170（17 条）、#520；Clipy #258，已合 PR #298；espanso #628（没关）、#367（22 条）。
   - 我们现状：按物理键位发，PLAN:613、:4530 记成「真有人用再改」，不是拍板不做。Dvorak 用户在面板里 ↩ 会粘不出来，这个功能对他等于坏的。
   - 做法现成：`HotKey.keyCode(typing: "v", command: true)`（`Shell/HotKeyCenter.swift:284`，长截图已经在用，「Dvorak - QWERTY ⌘」这种按 ⌘ 换布局的也管了）。`Paster.swift:177`、`SelectionReader.swift:78` 各换一处；`KeywordTap.isPaste`（:191）认队列的 ⌘V 要跟着换，但它在拦截线程上，键码要在主线程算好传进去。
2. **只有富文本、没有纯文本的复制也记**
   - 多少人要：Maccy #474（已修：用富文本转出一段字当标题）、#605（Teams 复制图片只给 HTML）。
   - 我们现状：`ClipboardWatcher.swift:247` 要有 `.string`，只有 RTF / HTML 时什么都不记，也不计入「没记下来」的提示。网页上「复制为富文本」按钮、`textutil | pbcopy` 这类会中。
   - 做的时候注意：从 HTML 转字**不要**用 `NSAttributedString(html:)`，它会去加载网页里的图片，主线程能卡一分钟（Maccy #1610、#1664，没关）。
3. **JPEG / HEIC 的图也认**
   - 多少人要：Clipy #579（系统截图格式改成 JPG 后不进历史）、PR #584；Maccy 2024-12 加了 heic（987231a4），后来加了 jpeg。
   - 我们现状：只读 png、tiff（`ClipboardWatcher.swift:282`）。系统会不会现场转一份 tiff 出来没量过，先用 `ClipboardProbeTests` 那套在自己起名的剪贴板上放一张只有 `public.jpeg` 的看看。`ImageStore.save` 本来就用 ImageIO 解，多认两种类型就行。
4. **「不记录从其他设备传来的」开关**
   - 多少人要：Clipy #376，已合 PR #727（2026-09-20，默认关）；Maccy 在常见问题里教人加忽略类型。
   - 我们现状：一律记（issue #32 拍板的是「要记」，没说过不给开关）。需求不大，优先级最低。

不推荐学的：Maccy 对 NetBeans 和 Chrome 远程桌面「把自己激活一下再藏起来」让对方重新读剪贴板（#879、#948）。我们的面板不激活自己是刻意的，为两个 App 破例不值；有人报了再说。

## D. 他们踩过、我们已经挡住的

- Maccy #1610 / #1664、PR #1644：HTML 历史条目在主线程渲染，图片加载不了时卡死 —— 我们不渲染 HTML，只存原始数据（`ClipboardWatcher.swift:65-82`）；全仓库没有 `NSAttributedString(html:)`。
- Maccy #1520 的「一启动就卡」—— 列表标题是尾部截断（`ClipRowView.swift:88`）。
- Maccy PR #1671：先读内容再看是不是忽略的 App —— 我们先查排除名单再读正文（`ClipboardWatcher.swift:229-235`）。
- Maccy #241：只看 item 的类型会漏掉隐私标记 —— 用的是 `pasteboard.types`（:205）。
- 密码管理器的内容进历史：八种隐私标记（:19-28）+ 默认排除的密码管理器（`ClipboardFilter.swift:20`）。
- Maccy #78 / #472：BBEdit、Edge 一次放两个 item —— `pasteboard.string(forType:)` 由系统合并，只记一条。
- Maccy #1543：网页归档整份存进库 —— 只认 rtfd / rtf / html，2 MB 封顶（:59）。
- Maccy #1559：超长文字卡界面（#1605 长搜索词让模糊搜索库整数溢出闪退：我们不用那个库，走 memmem） —— 标题取前 200 字、透镜 640 字、搜索只索引前 2 万字（`Search.swift:21`、`LensView.swift:161`）。
- Maccy #274、#1603：删掉的内容还留在库文件里 —— `secure_delete`（`Storage/Database.swift:61`）+ 清空后截断 WAL（`ClipboardStore.clearOrdinary`）。
- Maccy #1533 / #1535：SwiftData 的历史表无限长、启动时清理卡几分钟 —— 直接用 sqlite，没有那几张表。
- Maccy #1506：删掉的最后一条又回来 —— 删除走撤销栈，提交后才落库；`record` 遇到同文的从撤销栈里拿回（rule.md:14）。
- Maccy #788、#1656：忽略下一次复制 —— `skipsNextCopy`（:209）。
- Maccy #1682 / #1685、espanso #2813 / #2922：27.3 改了权限页的名字 —— `Shell/Permissions.swift:82-110`。
- 15.4 起的剪贴板隐私（四个项目的 issue 里没搜到，Maccy 源码里也没读 `accessBehavior`）：我们在 `Settings/GeneralTab.swift:402`、`:518` 显示状态、计入缺的授权。
- Clipy #636、#223、#321：库坏了打不开 —— 每日备份 + 恢复弹框（`Storage/Backup.swift`）。
- Clipy #748、espanso #930 / #950：借用剪贴板的内容被别的工具记下来 —— 写入和还原都带临时标记（`Paster.write(_:transient:)`）。
- espanso #1288、#532、#746、#2763、#2833、#2886：粘贴变成一个「v」 —— ⌘ 写在 V 自己的事件上（`Paster.swift:179`），本机 App 不会中；远程桌面见 B2。
- espanso #1527、#2700：还原太快，粘出原来的内容 —— 等 300 ms、还没被别人动过才还原（`SnippetExpander.swift:279`）。
- espanso #612、#469：安全输入开着时乱删 —— 先查再动（:219）。
- espanso #138、#674、#696：睡眠醒来后不再认关键词 —— 醒来、回前台、授权变化都重建拦截（:98-99）。
- espanso #1394：靠坐标认自己发的键，开缩放后认错 —— 用事件上的记号（`KeywordTap.swift:126`）。
- espanso #2829、#1496、#2784：⌥⌫、⌘ 组合之后误认 —— 这些键清空缓冲（`KeyBuffer.swift` 的 `classify`）。
- EcoPaste #1420、PR #1494：自己写回的图片又记一条 —— 自家写入按 changeCount 跳过（`Paster.ownChangeCount`）。
- Clipy #703：纯文本粘贴到 Word 变成图片 —— 文字条目不带图片类型（`ClipboardStore.pasteboardItems`）。

## E. 这一族以后改动前该查哪些关键词

- Maccy（p0deje/Maccy）：`universal clipboard`、`Word bookmark`、`truncation hang`、`CoreText`、`Remote Desktop`、`Dvorak`、`not showing copy`、`InDesign`、`ConcealedType`、`HTML img hang`
- Clipy（Clipy/Clipy）：`Screen Sharing`、`Sauce keyboard layout`、`Universal Clipboard`、`InDesign`、`TIFF PNG`、`paste image`、`Word plain text`、`accessibility paste`
- EcoPaste（EcoPasteHub/EcoPaste）：`macOS 粘贴`、`重复记录`、`颜色异常`、`丢数据`、`Excel 图片`、`竞态`、`多屏 窗口位置`、`纯文本`
- espanso（espanso/espanso）：`macOS backspace`、`first character`、`SecureInput`、`RDP`、`Dvorak`、`input method Hangul`、`restore_clipboard_delay`、`VSCode macOS`、`event tap sleep`
- Apple 侧：`changeCount writeObjects`、`accessBehavior`、`com.apple.is-remote-clipboard`、`NSPasteboardItemDataProvider`

## 补：A6｜P2｜搜索框里只有一个印地语符号时，⌘Y 大卡死循环（便签那一路顺手看到，已核）
- 位置：`Clipboard/PreviewView.swift` 标搜索词的 `while true`。
- 触发：历史里有「हिंदी」、搜索框只打「ं」（U+0902）、开着 ⌘Y 大卡 → `NSString.range(of:)` 带 `Search.options` 返回长度为 0 的区间 → 不往前走，主线程 100%。
- 确认：27.3 上照抄循环和选项跑，U+0900–0903、U+093C 都给空区间。
- 对方：CotEditor 踩过同一个系统问题。修：长度是 0 就停。别处同样的循环用的是 Swift 的 `String.range(of:)`，没事。
