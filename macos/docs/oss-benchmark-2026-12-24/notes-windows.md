# notes-windows：便签的窗口（边缘那叠、浮动便签、墙、全部便签、快速记一条、导出导入、备份）

> 2026-12-24 对标排查的原始报告，归档只查不改。**修法以同目录 `README.md` 为准**（这里的「最小修法」有的会误伤别处，理由在 `refute.md`）；提到的 `scratchpad/bin/…` 小脚本没进仓库。

覆盖：`macos/KittyTools/Notes/` 本族文件逐个读完（NoteEdge、NoteDeck*、NoteFloat*、NotePanel、NoteSheet*、NoteWall*、NotesWindow*、NoteCapture*、NotePaper、NoteColorPicker、NoteMarkdownFiles、NotesBackup、NoteStore）。编辑器、同步、WebDAV 不在这一路。
对标：noty 61 条标题全看、约 30 条正文、FloatingNote(s) / DeckController / ExportImport 源码；fsnotes 1000 条标题、约 105 条正文；MiaoYan 555 条标题、约 70 条正文、ArchiveNoteImporter 源码；macshot / Snapzy / boring.notch / Rectangle 挑窗口相关约 25 条正文；Ice 300 条标题、6 条正文连评论（gh 共约 18 次）。
没有做到的：macshot、Snapzy、boring.notch、Rectangle 各自没有看满 60 条正文（只挑了浮窗、多屏、边缘窗口的，别的族在看它们）；合并的修复 PR 主要看说明，没有逐个看差异。
小脚本在 `scratchpad/bin/notes-windows/`：`a.swift`（文件名撞名）、`b.swift`（换主显示器后浮动便签在哪）、`c.swift`（系统 List 跟不跟选中滚，窗口从没上屏）。没有实机点过任何界面。

## A. 确认有的问题

### A1｜P2（外接屏当主显示器的人每次插拔都碰到）｜浮动便签在主显示器换了 / 屏幕重新排列后跳到屏边
- 位置：`Notes/NoteFloatLayout.swift:113`（`placed(frame:display:in:)`），`Notes/NoteFloat.swift:281-291`（`update`）、`508-511`（`remember`），重启恢复走同一条。
- 触发：只用笔记本时把一张便签浮在屏幕中间 → 插上外接屏（外接是主显示器）→ 便签跳到笔记本屏的最右边。反过来拔掉外接 → 跳到最左边。系统设置里把主显示器改成另一块，也一样。
- 为什么：记的是全局坐标加屏幕名字，那块屏还在就直接夹进去：
  `if let display, let screen = screens.first(where: { $0.name == display }) { return clamped(frame, in: screen.visibleFrame) }`
  全局坐标的原点跟着主显示器走，主显示器一换，同一块屏的原点就变了，旧坐标不再指同一个地方。E15（HANDTEST 47）只测了「便签在外接屏、拔了再插回」，那种布局没变，不会出错。
- 脚本（同一套算法离线算）：离左 512 → 0；离左 500 → 1052（贴右）；离左 1000 离顶 62 → 476 / 33（内建在外接正下方）；离左 1200 → 2100（把外接改成主显示器）；布局不变的插拔不动。
- 对方：自己发现。noty `FloatingNotes.rememberedFrame` 同样只记全局坐标。系统自己的 `NSWindow.saveFrame` 会把屏幕的 frame 一起写进去，就是为了换算。
- 最小修法：Anchor / Place 连那块屏的 frame 原点一起记（偏好里加一个可选键，没有就照旧），`placed` 先平移「新原点 − 旧原点」再夹。
- 怎么验：`NoteFloatLayout` 纯函数单测照上面五种布局；真机插拔一次。

### A2｜P2（导出的文件夹静默少一条，App 里的便签还在）｜两个标题只差完整大小写折叠时，后一个文件盖掉前一个
- 位置：`Notes/NoteMarkdownFiles.swift:78-81`（`normalized`）、`55-68`（`fileNames`）、`625-627`（`write`，`.atomic`）。
- 触发：两条便签标题分别是「Straße」「STRASSE」，或「µs」（⌥M 打的微号）「μs」（输入法打的希腊字母），或「ﬁle」「file」→ 设置 › 便签 整批导出 → 文件夹里只剩一个，岛上仍说「已导出 N 条」。
- 为什么：判重用 `precomposedStringWithCanonicalMapping.lowercased()`，不分大小写的 APFS 按完整折叠比；`.atomic` 会替换同名文件。脚本：5 组都是「我们认为不重名，磁盘上剩 1 个」；K（开尔文）、a/A、é 组合字判得对。
- 对方：MiaoYan `ArchiveNoteImporter.uniqueRelativePath`（1183 起）判重用 `folding(options: .caseInsensitive, locale: nil)`，注释写明「Mac 的卷当成同一个文件的名字用同一个键」；noty `ExportImport.writeUniqueFile`（250 起）写文件用 `.withoutOverwriting`，撞了再加序号。
- 最小修法：`normalized` 换成 `folding(options: .caseInsensitive, locale: nil)`（实测这几组都折成一样）；写文件再加 `.withoutOverwriting` 兜底。
- 怎么验：单测加这几组标题；导出后数文件。
- 同一个判重键在 `FinderMenu/FileMoves.swift:310`、`FinderMenu/Archives.swift:312, 503, 523` 也用着，我没查那边会不会丢文件，顺手核一下。

### A3｜P2｜全部便签窗口的列表视图不跟着选中的那条滚
- 位置：`Notes/NotesWindowView.swift:188-213`（`List(selection:)`，没有任何滚动），`Notes/NotesWindow.swift:605`（`create`）、`613`（`reveal`）、`625`（`open`）、`212`（按最近修改排）。便签墙有 `RevealsSelection`（`NotesWallView.swift:272`），列表没有。
- 触发：切到列表视图（⌘2），便签多到要滚：① 滚到下面按 ⌘N，新的一条排在最上面，左边看不见它；② 从屏幕边那叠「在全部便签里打开」一条靠后的，右边打开了、左边还停在原处；③ 排序选「最近修改」，改一条靠后的，它跳到最上面，从左边消失。
- 为什么：系统的 List 在程序改选中时不滚。脚本：400 行，选第 300 行后可见仍是 0–10；停在 323–334 时顶上插一条并选中，不滚；选中的行挪到最前，不滚。
- 对方：fsnotes #1910（「编辑后重排，列表不跟着滚」，已关），报告人建议挪完行之后 `scrollRowToVisible`。
- 最小修法：`ScrollViewReader`，选中变了、或它在列表里的位置变了时 `scrollTo(id)`（不带 anchor，已经看得见就不动；用户自己点的不会跳）。这里是 `List` 不是 `LazyVStack`，不受 `ListReveal.swift` 说的那条限制，做的时候核一下。
- 怎么验：同 `c.swift` 的办法屏外看可见行；真机照三步走一遍。

### A4｜P2｜导入 Markdown 时把「没动」都说成「和现在的一样」
- 位置：`Notes/NoteMarkdownFiles.swift:715-716`；`Notes/NoteStore.swift:1004`。
- 触发：① 导出后在 App 里把一条改坏了，想从导出的文件夹导回旧的那份 → 岛上「没有变化 · 1 条和现在的一样」，其实不一样；② 便签删了（在「最近删除」里），从导出的文件夹导 → 同一句，用户不知道它在最近删除里。
- 为什么：`guard old.deletedAt == nil, !isAhead, modified > old.modifiedAt else { continue }` 跳过了三种（在最近删除里、文件写着未来的时间、文件比本机旧），提示只按 `result.notes.count - added - updated` 算成「一样」。不合进去是定好的规矩（mac-native §2），错的只是说法。
- 对方：自己发现。
- 最小修法：Adoption 多数两个数（比现在的旧、在最近删除里），分别说「N 条比现在的旧，没动」「N 条在「最近删除」里，没动」。
- 怎么验：`importMessage` 单测加两种；导一遍旧的导出文件夹。

### A5｜P2｜导入别处的 Markdown 时，带标题 / 尖括号 / 反斜杠的图片路径找不到图
- 位置：`Notes/NoteMarkdownFiles.swift:342-395`（`markdownImages` 把括号里的整段当路径）、`399`（`imageURL` 只解百分号）。
- 触发：`![图](a.png "说明")`、`![图](<a b.png>)`、`![图](a\ b.png)` → 图不进来，算在「N 张图片没导进来」里，正文留着原文。Obsidian 的 `![[图.png|400]]` 不认，也不计数。
- 为什么：标准 Markdown 的图片目标允许带标题和尖括号，我们没剥；测试 `markdownImagesParseWidthAndPaths` 没有这几种。
- 对方：MiaoYan `ArchiveNoteImporter`（800-826）专门转 Obsidian 的嵌图；fsnotes #1241（编码过的图片路径漏处理）是同一类。
- 最小修法：取出路径后先剥尖括号、去掉末尾 ` "…"` / ` '…'`、去反斜杠转义再查文件。`![[…]]` 见 C3。
- 怎么验：`markdownImages` 单测加这三种。

小的（可顺手，不单列）：选中的文件夹里 .md 是替身时，`NoteMarkdownFiles.swift:748` 的 4 MB 上限和时间按链接自己的算（脚本：117 字节过关，实际读 5 MB）；`NoteFloats.restore` 一块屏都没有时不恢复，之后随便一次记位置会把记着的几张删掉，和注释「记着的留着」不符。

## B. 需真机确认

### B1｜可能 P1｜边缘药丸和浮动便签没有「掉出所有桌面」「位置和系统对不上」的自愈
- 位置：`Notes/NoteDeckPill.swift:53-75`（建一次一直用，`.canJoinAllSpaces`），`Notes/NoteDeck.swift:188-198`（只在新建时 `orderFrontRegardless`），`Notes/NoteFloatPanel.swift`；`Notes/NoteEdge.swift:104` 只听屏幕参数变化，不听换桌面。
- 可能的结果：切过外接屏之后，某些桌面上鼠标靠边没反应，直到改设置、换主屏或重启；或者药丸停在屏幕中间。
- 依据：刘海岛已经中过两次（issue #55 窗口只剩在一个桌面上，#84 AppKit 的位置和系统那边对不上），岛有 `verifyOnScreen` / `rebuildWindow` / `resyncWindowServer`。mac-overlay-panel rule.md:163 自己写了「以后加别的建一次一直用的 `.canJoinAllSpaces` 窗口同样会碰到」，药丸就是，但没接。
- 对方：Ice #517 #445 #609 #576（一块屏进全屏后，贴边的窗口出现在另一块屏中间，不少人报、仍开着；它用的是 `.moveToActiveSpace`，成因不一定相同）、Ice #53（睡着时换显示器，醒来窗口没了）、boring.notch #336（45 条评论）#370（睡醒后不见）、#363（拔一块屏后留一个在中间）。
- 最小修法：屏幕参数变了时把药丸窗口换新的（静置时没有状态，最便宜）；换桌面时借 `IslandFullScreen.isOnScreen` 查一次，不在就换。
- 怎么验：多桌面 + 台前调度，插拔外接屏、合盖睡眠再开，逐个桌面靠边；内建屏放全屏视频时看外接屏中间有没有药丸。同时用 `CGWindowListCopyWindowInfo` 只读看药丸窗口在不在、在哪。

### B2｜P2｜自动隐藏的程序坞和那叠在同一条边：程序坞滑出来盖住标签
- 位置：`Notes/NoteDeckPanel.swift:37`（`level = .floating`，3；程序坞 20，药丸 25）。
- 触发：程序坞放右边（或左边）并自动隐藏，便签也在这条边 → 鼠标顶到边：标签扇出来，程序坞也滑出来压在上面，标签点不到。
- 依据：层级是确定的，程序坞会不会同时出来要真机看。2026-12-21「面板层级与截菜单」把别的面板抬到程序坞之上，便签那叠留在 `.floating`（「常驻在屏幕上的，不该压住别家对话框」），没提这种情形；HANDTEST:4516 只测了剪贴板卡片。
- 对方：没找到便签类的同款 issue；Rectangle #467（没算到程序坞）沾边。
- 最小修法：那一列扇着的时候（临时的）抬到 `OverlayPanel.windowLevel`，便签打开后、「一直展开」时回到 `.floating`。
- 怎么验：照触发走一遍，左右各一次。

### B3｜P2｜「显示桌面」/ 调度中心开着时鼠标靠边
- 位置：药丸带 `.stationary`（`NoteDeckPill.swift:72`），那叠面板没有，展开时才建、当场排上去。
- 可能的结果：显示桌面时药丸还在，悬停后新建的面板在系统的动画里出现，被放大、甩一下或留在错的位置。
- 对方：noty #43（点桌面空白处显示桌面后悬停，边条放大铺满大半屏再弹回去）。它是把同一块窗口放大，我们是两块窗口，不一定中。
- 最小修法：确认有再说；可以在「显示桌面」/ 调度中心开着时不扇出（`canFan` 加一问，启动台已有认调度中心的办法）。
- 怎么验：点桌面空白处显示桌面、三指上滑进调度中心，各靠边一次。

## C. 他们做得更好、值得考虑的
1. **搜索时标题命中的排前面**：fsnotes #1656 #1661 #1769（三个人分别报「搜 postgres，排第一的是正文里提了一句的旧便签」，都已关，没核实改成了什么样）。我们 `NoteStore.swift:902-907` 只筛、保持原来的顺序；PLAN 没有定过。
2. **导出成 PDF / 图片**：MiaoYan #31 #141 #192 #230 #326 #449，fsnotes #927 #1265。我们只有 Markdown；PLAN:586 定过不做的是 txt、合成一个文档、noty 归档格式，没说 PDF 和图片。便签的纸色卡片存成一张图发出去，比 PDF 更像这个 App。
3. **导入认 Obsidian 的 `![[图.png|400]]`**，图可以在库里任何地方：MiaoYan 整个做了一个导入器（zip 也收）。我们只收 .md 文件夹，建议只加嵌图这一条，不做 zip。
4. **从列表 / 标签把一条便签拖出去成 .md 文件**：fsnotes #1360。我们拖标签是浮出来，列表里拖是排序；放到窗口外当文件可以并存。PLAN 只定过「便签里的图片不拖出去」。
5. **一键把便签内容贴进正在打字的地方**：noty #21（仍开着，1 个人要）。我们有 `Paster`，操作菜单加一项就行；人少，排最后。

## D. 他们踩过、我们已经挡住的
- noty #14 / #15 打第一行字时便签上下跳 → 打开那一刻定住顶（`NoteDeckModel.swift:58-59`）
- noty #11 / #13 / #27 药丸放大成那叠时闪到角上 → 药丸和那叠是两块窗口（rule.md §12）
- noty #48 浮着的那张叫不到那叠上面 → `NoteFloat.beginMove` / focus 都 `orderFrontRegardless`，同层级
- noty #27 没勾也盖在全屏上 → 药丸按 `overFullScreen` 加全屏标志（`NoteDeckPill.swift:73`）
- noty #54 左右边、#19 不想看见药丸、#6 一直展开 → 都有设置（`NoteDeckOptions.swift:75` 等）
- noty #58 重开后密钥丢、便签全空 → 正文不加密（PLAN 拍板 D②）
- noty #44 编辑器拆掉后 ⌘Z 崩 → 每条便签自己的撤销栈，换一条换新的（`NotesWindow.selectionChanged`）
- Snapzy #544 / #584 macOS 27 上 SwiftUI 窗口按背景拖不动 → 浮动便签自己跟鼠标挪，`isMovable = false`（`NoteFloatPanel.swift:39`）
- fsnotes #1268 在查找框按 ⌘⌫ 删了整条便签 → 焦点在输入框时让给输入框（`NotesWindow.swift:854, 1367`）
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
- 导入路径逃逸（`../`、替身指到外面）→ 解析符号链接后核前缀（`NoteMarkdownFiles.swift:397-410`）；图片大小、像素上限（`NoteImageStore.swift:148-173`）
- 拖文件经过边缘误扇出（boring.notch #875 同类）→ 不扇出；那叠开着时从别的 App 拖图也不收（`NoteDeck.watchRelease`）
- 备份恢复中途退出 → 先挪旧库、再改名换上，没换完下次重新问（`NotesBackup`）
- 确认框开着时别处放回的不会被永久删除（`NotesWindow.eraseBatch`）

## E. 好用的搜索词
- noty：deck jump、pill hover flash、floating level、full screen、show desktop、docked titles、note.key
- fsnotes：notes list blank、scroll re-sort、cursor position sleep、cmd+delete、pinned lost、auto rename title、search title first、attachments trash、separate window
- MiaoYan：标题 回车 输入法、文件名 已存在、笔记 错乱、置顶、导出 空白、外部修改、单独模式
- Ice：middle of screen、external monitor asleep、fullscreen second monitor
- boring.notch：sleep disappear、display disconnected、specific display
- Snapzy / macshot：pinned window drag、invisible overlay wake、active space、capture position

## F. 对第一轮的更正
没有发现要更正的。
