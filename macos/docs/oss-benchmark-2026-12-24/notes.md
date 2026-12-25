# 便签编辑器 + WebDAV 同步（第二轮）

> 2026-12-24 对标排查的原始报告，归档只查不改。**修法以同目录 `README.md` 为准**（这里的「最小修法」有的会误伤别处，理由在 `refute.md`）；提到的 `scratchpad/bin/…` 小脚本没进仓库。

路径省去前缀 `仓库根目录/macos/KittyTools/`。没改仓库、没构建 App、没跑单测。

## 覆盖范围（先看这个）

**第二段（编辑器）**
- 我们的代码逐个文件读完：NoteMarkdown、NoteTasks、NoteStyles、NoteTaskBox、NoteTaskPop、NoteFields（和它用的 CommandTextField）、NoteRichPaste、NoteImages、NoteImageStore、NoteImageAttachment、NoteImageCrop、NoteTextView、NoteTextView+Images。NoteMarkdownFiles 归 notes-windows 那一路，没读。
- 对方：CotEditor 83 条、FSNotes 93 条、妙言 83 条、noty 12 条的正文；看了差异的修复 PR：CotEditor #2208 #2086，FSNotes #1988 #2064 #2038，妙言 #570 #574 #478；源码：CotEditor 的 EditorTextView（大半）、FSNotes 的 EditTextView 和 TextFormatter（主要部分）、妙言的 ClipboardManager 和测试清单、noty 的 NoteEditor（主要部分）。CotEditor 多数修复直接提交、没有 PR，差异看得少。
- 小脚本都在 `scratchpad/bin/notes/md/`：把上面这些源文件原样编进去、在屏幕外跑真的 NoteTextView。没经过真输入法、没看过屏幕。

**第一段（同步 / WebDAV）**

- 我们的代码读完 12 个文件（去掉注释读的，注释只挑着看）：`Notes/` 里的 NoteTextView、NoteTextView+Images、NoteFields、Note、NoteImages、NoteStore、NoteSync、NoteSyncer、NoteSyncDisk、NoteSyncFolder、NoteSyncServer，和 `Storage/WebDAV.swift`。
- 第一段没读的编辑器文件第二段读了；NotesBackup 一直没读，其余（那叠、浮动、墙、全部便签窗口、快速记一条）归另一路。
- 对标只看了 remotely-save：扫了 WebDAV 相关标题约 150 条，看了 20 条正文、#141 的讨论末尾、PR #958 #1034 #1177 差异的开头，通读 `src/fsWebdav.ts`。
- **没看**：Joplin 的补漏。
- 小脚本两个，在 `scratchpad/bin/notes/`：`dav/`（WebDAV.swift 的副本对着 127.0.0.1 的假服务器）、`tv/`（屏幕外的普通 TextKit 1 文本视图，不是 NoteTextView 本身，组字是程序设的，没经过真输入法）。

## A. 确认有的问题

A1、A2 从代码推到底、没端到端复现；A3–A7 都在屏幕外跑过我们自己的源码，错的结果是实际打印出来的。

### A1｜P1（便签里有图、服务器拒绝 MOVE 的人）｜图片传不上去，每分钟在服务器上多留一个临时文件，后面的数据也传不了
- **我们**：`Notes/NoteSyncServer.swift:380–393`（upload）、`:284–290` 和 `:325–356`（先后、出错就停）、`Notes/NoteSyncer.swift:121`、`:959–972`
- **触发**：MOVE 回的不是 2xx / 412 / 405 / 501，例如 400、409、502。
- **结果**：
  1. 临时文件 `.kitty-<UUID>.partial` 已经 PUT 上去，MOVE 抛错后没有删；
  2. `default: halt(.failed(…))` 不退避，60 秒后下一轮换一个新 UUID 再传整张图，又留一个，没有清理；
  3. 图片排在第 2 位，出错就 `break`，排在后面的各类数据（设置、片段等）和 device.json 一直传不上去。便签正文和墓碑排在前面，能传。
  4. 回 403 时走 `rejected`，自动同步整个停下。
- **什么服务器会这样**：反向代理卸掉 HTTPS、后面的 nginx / Apache 按 http 核对 Destination 头；或者地址填 http、服务器跳到 https。2026-12-25 用源码查实（两边主干，没实测）：nginx 自带的 DAV 模块（`ngx_http_dav_module.c` 的 copy_move_handler）协议不同、或 Destination 的主机名和 Host 头不同，都回 **400**；Apache（`modules/dav/main/util.c` 的 `dav_lookup_uri`）协议不同回 **502**，不是 400，主机名默认不查。回环实测到的是：跳转之后 MOVE 到了新地址，Destination 头仍是跳转前的旧地址。
- **对方**：remotely-save 里没找到同一根因的 issue。最接近的 #604（Apache 回 400，原因是 Digest 的网址不一致）和 #190（502，只有文件夹没有文件）都不是同一回事。
- **PLAN**：3071 行只记了「不支持 MOVE 时直接 PUT」和「App 退了留下临时文件」，没提这种情况；3069 行写着坚果云、群晖、Nextcloud 没实测。
- **修法**：MOVE 失败（除 412）一律先尽力删掉临时文件，再走现成的「PUT 正式名、已有就不写」；连不上、429 / 503 只删临时文件，照旧往外抛。
- **验**：假服务器对 MOVE 回 400，断言图片到位、没有 `.partial`、device.json 传了。

### A2｜P2｜服务器用 200 回了错误页，坏内容被记成「拿好了」，之后不再重拿
- **我们**：`Notes/NoteSyncServer.swift:244–249`（不比大小就存盘、记账）、`:205–207`（ETag 一样就跳过）、`Notes/NoteSyncDisk.swift:449–456`（图片不核对就拷进本机）
- **触发**：列目录正常，紧接着某个 GET 回了 200 + 错误页或残缺内容。
- **结果**：账上记的是列目录给的正确 ETag，服务器上那个文件不变就一直不重拿。
  - 便签：内容哈希对不上，不会盖掉本机的字，但那一版一直读不出来；
  - 别的电脑的 erased.json：整轮停下，提示「多半是还没下载完」，等不好；
  - 图片：坏图进了本机图片目录，同名已存在，以后也不再下载。
- **对方**：#141，服务的错误页替换了原笔记（评论里是 OneDrive 的 “Our services aren't available right now”），没有修。
- **修法**：列目录给了大小（> 0）且和 `data.count` 不等，就不存、不记账，下一轮再拿。
- **验**：假服务器第一次 GET 回 HTML、第二次回正文，断言第二轮拿到正文。

### A3｜P2（常用，自己发现）｜「清除格式」经常只响一声、什么都不做
- **我们**：`Notes/NoteMarkdown.swift:1400–1525`（clearLine），`:1494–1497`（插入的排序）、`:1471–1476`（空白的格式没清掉）
- **触发 → 结果**（把 App 的源码原样编进小脚本跑的）：
  - `**hello world**` 里只选 world（或 hello、`**周报 第三版**` 里选「第三版」）→ 响一声，没变。斜体、删除线、颜色一样。**一段格式里有空格、只清其中一个词就中**，这是最常见的用法。
  - `**~~甲乙~~**` 里选「甲」→ 响一声。粗体套删除线、颜色套粗体等，先后怎么套都一样。
  - 同一行别处有套着的格式也中：`**~~甲~~** 普通 **丙丁**` 里选「丙丁」，照样清不掉。
  - 选了几行时，清不掉的那几行静默跳过。
- **为什么**：① 重建时两头空白留在标记外面，那个空格却还记着「该是粗的」，复验拿它一比就判失败；② 同一个位置要插几个标记时，开头和结尾用同一个先后，写出来是 `**~~乙**~~`，复验不认。复验失败就返回 nil。
- **单测为什么没抓到**：`NoteBatch8bTests.clearingFormat` 只有不带空格的单一格式。
- **修法**：见 A4，一起改。
- **验**：上面几条加进 `clearingFormat`。

### A4｜P2（自己发现）｜斜体里选后半截按 ⌘B（或粗体里按 ⌘I）只响一声
- **我们**：`Notes/NoteMarkdown.swift:964`（formatLine）和 `:360`（emphasis 的配对）
- **触发 → 结果**（同一个小脚本）：`*己庚辛好*` 选「辛好」或中间的「庚辛」按 ⌘B → 响一声；选开头「己庚」、选全部都行。`**己庚辛好**` 按 ⌘I 一样。`***己庚辛好***` 选开头按 ⌘B 想去掉粗体，也不行。
- **为什么**：写成 `*己庚**辛好***`，我们的配对是「就近配」（文件头 `ponytail:` 记着没做 CommonMark 的「3 的倍数」），读回来成了两段斜体，复验不过。这个简化是有意的，「快捷键因此失灵」没记过。
- **修法（A3、A4 一起，不动扫描器）**：重建一行时统一用一种写法：颜色包最外面，删除线在中间，粗斜按「粗斜一样的一小段」各包各的（`*己庚****辛好***`）；不进标记的首尾空白把格式清掉。小脚本把 1–4 个字的全部组合 69,904 种都写出来再读回去，**一种都没错**。
- 别改 emphasis 去照「3 的倍数」：试了，⌘B 好了，删除线反而多出 3% 不行的，`*a**b*` 这类已有便签的样子也会变（`NoteMarkdownTests` 308 行锁着现在的样子）。
- **验**：加一条「随机给几个字加减格式，永远不返回 nil」的单测。

### A5｜P2（自己发现）｜从网页粘有序列表，编号全是 1
- **我们**：`Notes/NoteRichPaste.swift:91`
- **触发 → 结果**：剪贴板里有 HTML 的有序列表，⌘V → `1. 买菜 / 1. 洗菜 / 1. 做饭`；`<ol start=5>` 也是 1、1。真的 NoteTextView + 自己建的剪贴板跑出来的。我们的正文不画有序列表的样式，用户看到的就是三个 1。
- **为什么**：只要是数字列表一律写 `"1. "`；粘进来的编号按规矩照用（`NoteTasks.renumber`「这次打的序号照用」），不会补。
- **同一处还有**：字母、罗马数字的列表变成「- 」；`<b>第一行<br>第二行</b>` 变成 `**第一行 / 第二行**`，跨了行，两边都露出星号。
- **修法**：每层自己数，从 `NSTextList.startingItemNumber` 起；一段粗体里有换行时，换行两边各包一次。
- **验**：`NoteBacklogTests` 加三项列表、start=5、`<br>` 三条。

### A6｜P2（系统还在用 26.2 前后及更早 Safari 的人，27.3 上没有）｜Safari 里「拷贝图像」，粘进便签的是网址
- **我们**：`Notes/NoteTextView+Images.swift:620–621`（有纯文字就不当图）；快速记一条同样（`Notes/NoteCapture.swift:294`），剪贴板历史也同样只记成文字（`Clipboard/ClipboardWatcher.swift:247`，剪贴板那一族）
- **触发 → 结果**：照旧 Safari 的样子往自己建的剪贴板放 TIFF + 网址 + RTFD，⌘V → 正文多一行 `https://a.b/logo.png`；选着字时粘 → 变成链接。
- **为什么**：WebKit 源码：7618–7623 分支（Safari 17.4 到 26.2 前后，版本对应是估的）拷贝图像时另写一份纯文字的网址；7624 分支起不写了。我们最低支持 15，那上面的 Safari 会中。
- **对方**：FSNotes #1917 同一现象（作者没复现，没改）。
- **修法**：纯文字整个就是一个网址、和 `public.url` 一样、又带图片数据时，当图片；别的照旧先认字。
- **验**：上面那个假剪贴板的例子加进单测。

### A7｜P2（少见，自己发现）｜同一张图用在两条便签里，便签墙上有一张卡片的图一直是空的
- **我们**：`Notes/NoteImageAttachment.swift` 的 `NoteImageThumbnails.load`（`.decoding` 那一支直接给 nil）、`image(for:ready:)`（同一支不记下 `ready`）；用在 `Notes/NotesWallView.swift:752–761`
- **触发 → 结果**：把带图的一段从便签甲复制到便签乙（图引用同一个文件），两条的第一张图相同，打开便签墙 → 两张卡片同时要这张图，先到的去解，后到的拿到 nil、它的 `.task` 就此结束，卡片上那块一直是纸色，滚走再回来才有图。
- **小脚本**（原样编进去跑）：两边同时要，一边有图、一边是 nil；两扇窗口同时画同一张，解好后只有先来的那个被叫去重画。
- **修法**：「正在解」记成「键 → 在等的回调」，解好了全叫一遍。
- **验**：单测用现成的 `setDecoder`，两个 `load` 同时来，都要拿到图。

## B. 需真机确认

### B1｜P1 → **P2**｜拼音没确认时按 ⌘V，拼音字母留在正文里
- **按键先到谁（反汇编 27.3 的 AppKit 查的）**：`sendEvent:` → `_handleKeyEquivalent:` → key 窗口的 `performKeyEquivalent:` → 菜单，这条路上没有输入法；输入法只在后面的 keyDown 里拿键。NSTextView 自己不重写 performKeyEquivalent。所以 ⌘V 先到我们的面板（`Shell/OverlayPanel.swift`、`Notes/NotePanel.swift` 的 performKeyEquivalent → `paste(_:)`），处理了输入法就拿不到。
- **降级的理由**：系统原样的 NSTextView 同样操作，结果一字不差（`abcniXYZ`，再确认得 `abcniXYZ你`）。这是系统文本框的通病，不是我们弄坏的。
- **还是值得改**：同一个文件的 ⌥⇧⌘V（`Notes/NoteTextView.swift:1908`）组字中不做，⌘V（`:2106`）却做，两个键不一致。
- **没证实**：粘完以后真输入法的候选窗收不收。
- **修法**：`paste` 开头和 ⌥⇧⌘V 一样，`hasMarkedText()` 就不做。
- **验**：系统拼音打 ni 不选字，按 ⌘V。

### B2｜P2｜拼音没确认时按 ⌘Z，前面打好的字跟着没了
- **影响哪几处**：全走 `Shell/OverlayPanel.swift:1405–1412` 的 `undoFocusedText`——所有浮层（启动器搜索框、剪贴板面板的输入框、翻译原文框、快速记一条；`:794`、`:820–825`），那叠和浮动便签的标题、正文（`Notes/NotePanel.swift:33`），全部便签窗口的正文、标题、搜索（`Notes/NotesWindow.swift:863`、`:870`、`:1248–1255`），截图标注的文字（`Screenshot/SelectionView+Keyboard.swift:166`、`Screenshot/AnnotateOverlay.swift:477`）。
- **小脚本**：打好「你好」「世界」，再组着 ni，⌘Z 一下全没，接着确认得到「你」。系统自己的 `undo:` 在 TextKit 1、2 上结果都一样，所以也是系统通病。
- **修法**：`undoFocusedText` 一处加「组字中返回 true、什么都不做」，上面这些一起好。
- **没证实**：真输入法自己的状态会不会错位。
- **验**：打「你好」，再打 ni 不选字，按 ⌘Z，然后选字。

### B3｜P2｜系统的文字替换和自动更正可能改到代码
- **有没有拍板过**：没有。规则、PLAN、归档、HANDTEST、单测、AGENTS 搜「文字替换 / 自动更正 / 拼写 / 智能引号 / isAutomatic / 预测 / 听写」，只有 PLAN 3480 行在讲片段展开时顺带提到系统的文本替换。代码只关了引号和破折号（`Notes/NoteTextView.swift:200–201`、`Translate/SourceTextView.swift:52–53`）。
- **真的 NoteTextView 上读到的**：文字替换、拼写自动更正、智能增删空格都是开的；这台 Mac 的系统替换表里有 7 条，系统的「双击空格加句点」「自动大写」也开着。
- **没证实**：代码块里真被改。用 `handleTextCheckingResults` 直接喂结果，系统原样的文本视图也不换，屏外测不出来。
- **对方**：CotEditor 按「代码 / 普通」两种模式分开存这几个开关（#1782、#1516、#1631、#2020）；双击空格变句点没有单个视图的开关（它报了 FB13669125）。
- noty 干脆整个关掉文字替换，代码块里不画拼写红线。
- **修法**：光标在代码块、行内代码里时关掉替换和更正，出来再开。
- **验**：系统设置里加一条文字替换，在代码块里打它。

### B4｜P2（只可能在 15–26 上）｜从照片、邮件、浏览器把图拖进便签可能没反应
- **对方**：妙言 #578，4.10.0 修。他们说系统文本视图不收「文件承诺」（先报文件名、放下时才写文件），得自己登记 `NSFilePromiseReceiver` 的类型、自己收（`Helpers/ClipboardManager.swift:276–321`）。
- **我们**：一行都没写（`Notes/NoteTextView.swift:2194` 的 acceptableDragTypes、`Notes/NoteTextView+Images.swift:640` 起的 readImageSelection）。
- **27.3 上没事**：小脚本用假的拖放信息放一个承诺，系统的文本视图自己把文件要来、变成文件地址，再走到我们「图片文件」那一支，图正常插进来（照片 App 本身没试）。
- **没证实**：15、26 的系统文本视图做不做这一步，手上没有这两个系统。
- **验**：15 或 26 上从照片、邮件附件、Chrome、Safari 各拖一张图进便签。

## C. 值得考虑

1. **坚果云上请求之间留一点空**：#932 说每次间隔 400 ms 就不再 503，#894、PR #958（未合并）是同一个问题。我们一次一个地连着发、中间不停，碰到 503 至少停 5 分钟（`NoteSyncer.swift:961–966`）。PLAN 3043 行只写了退避，没提每次请求之间要不要隔开。
2. **选了几行按 Tab / ⇧Tab，整批缩进**：现在选两行按 Tab，两行被换成一个制表符（⌘Z 能回来），⇧Tab 没反应。FSNotes #1433、妙言（#477 / PR #478）、CotEditor 都是整批缩进。我们是第一批时自己定的「照系统的」（`docs/archive/PLAN-notes.md` 第 21 行 ⑥），不是用户拍板的，建议改：现成的 `NoteTasks.indent` 逐行跑一遍。
3. **列表折行对齐到字下面**：noty #62（已做）、妙言（ListHangingIndent）、FSNotes #1166 #1747 都做了。我们的规范写明「没有悬挂缩进」（`mac-whisker/notes.md` 第 96 行），要改得先问用户。
4. **⌥⌘↑ / ↓ 搬动选中的行**：FSNotes #1186、CotEditor #1500 都有。便签里理清单常用，没查到我们拍过板。

## D. 已经挡住的

- CotEditor #2169（27 上系统听写，文字重复一遍）：**他们没有修法**。作者没复现，怀疑是系统的（VS Code #213149、Typora #4051 同样），时有时无，只见过日语听写 + 实时转换，唯一的建议是关掉实时转换。我们这边：组字期间不碰正文（`Notes/NoteTextView.swift` 的 settle、setText 都先看 hasMarkedText）。小脚本拿真的 NoteTextView 和系统原样的文本视图，喂一样的随机「改写未确认的字 / 带替换区间确认 / 回头改刚确认的字」，5600 步，正文、组字区间、光标没有一处不同。系统自己重复的话我们也会跟着重复，但不会多添乱
- 密码跟着跳转泄露：`Storage/WebDAV.swift:391–398` 去掉请求头，`:410–413` 别的主机来要密码不给（读代码）
- 跳转后方法变成 GET：回环实测 301 / 302 / 307 / 308 下 PROPFIND、PUT、DELETE、MKCOL、MOVE 都保持原方法
- #537 中文路径转码、NFC / NFD：`WebDAV.swift:312–332` 解码并统一后再比
- #345 奇怪的 href：按最后一段取名字
- #987 #1038 密码带特殊字符：按 UTF-8 编 Basic（`:223`）
- #1177 删除失败被吞掉、文件复活：`WebDAV.swift:173–178` 失败会抛，`NoteSyncServer.swift:342–344` 删成了才销账
- #344 子文件夹没建就写、409：`NoteSyncServer.swift:311–322`
- href 写成 CDATA：回环实测能解
- 同步时正在打字：`NoteSyncer.swift:667–668`、`:988` 正在编辑的先不换

**编辑器（CotEditor、FSNotes、妙言、noty）**

- 妙言 #489、noty #2（重画打断中文输入、组着的字丢了）：`Notes/NoteTextView.swift` 的 settle、setText 组字中都不动
- 妙言 #569 / PR #570、#343、FSNotes #1447、妙言 #431（组字中回车跳走、Esc 退出）：他们是在按键监听里抢在输入法前面；我们走 `doCommand(by:)`（NoteTextView）和 `doCommandBy`（`CommandTextField`），组字时这些键到不了这里
- 妙言 #418（标题按 Tab 丢字）：标题每打一个字就交出去（CommandTextField 的 textChanged）
- 妙言 #101 #301 / PR #574、FSNotes #772（代码里的下划线、星号把正文染斜）：`Notes/NoteMarkdown.swift` 先认代码；词中间的 `_` 不算
- 妙言 #599（一个 `~` 也当删除线）：只认正好两个
- 妙言 #552 #553、FSNotes #1944 #1558 #1759（中文里紧挨着的粗体、删除线不生效）：标记两边不要求空格
- CotEditor #822 #1490（代码块里的 `#` 当标题）：块里的行按原文
- CotEditor #1631 #2020（引号被改）：NoteTextView:200–201 关了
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

## E. 以后先查的关键词

- remotely-save：`429`、`503 坚果云`、`分页`、`409`、`405`、`digest`、`403`、`Invalid response`、`deleted files come back`、`reverse proxy`
- CotEditor：`marked text`、`dictation`、`input method`、`CRLF`、`smart`（引号 / 粘贴）、`undo`、`range(of:)`、`Writing Tools`、`macOS 27`
- FSNotes：`cursor jumps`、`undo corrupt`、`disappear`、`code block`、`paste`、`ordered list`、`attachments`、`CJK`
- 妙言：`输入法`、`回车`、`esc`、`Tab`、`代码块 卡`、`拖`、`粘贴`、`图片`
- noty：`IME`、`renumber`、`undo`、`crop`、`font`

## F. 对第一轮的更正

- misc.md A3（坚果云 750 个）：保底判断别写「正好 750」。remotely-save 用的是 `>= 749`（`src/fsWebdav.ts` 的 walk）；我们的 `children` 会去掉文件夹自己那一项，一页 750 条剩 749。#284 是同样的现象（约 1000 个文件，每次重传一百多个）。
- os27.md 第 150 行说 CotEditor #2169「没复现」，对；我们这边的对照结果见上面 D 的第一条。
- **顺手看到的，归剪贴板族（P2，极少见，但会整个卡死）**：`Clipboard/PreviewView.swift:702–711` 标搜索词的循环，找到的是空区间时不往前走。27.3 上 `NSString.range(of:)` 找单独一个印地语 / 孟加拉语元音符号（如 U+0902，试到 38 个）会返回 {0, 0}。历史里有「हिंदी」、搜索框里只打一个「ं」、⌘Y 开着大卡就中。CotEditor 踩过同一个系统问题（FB25611882）。修法：`found.length == 0` 就停。别处同样的循环用的是 Swift 的 `String.range(of:)`，没事。
- translate.md 如果动 `Translate/SourceTextView.swift:52–53`：那里同样只关了引号和破折号，见 B3（noty 连文字替换一起关了，`NoteEditor.swift:1005–1007`；代码块里也不画拼写红线）。
