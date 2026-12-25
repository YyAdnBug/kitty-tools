# 九份报告「A. 确认有的问题」证伪结果

> 2026-12-24 对标排查：专门找各族报告的错处，结论已并进同目录 `README.md`。

范围：clipboard、translate、recording、launcher、island、dock、input、misc、screenshot 共 52 条 A；后来多出来的 notes.md 两条 A 顺手看了，放在最后。

怎么核的：跟代码、查规则和 PLAN 有没有拍板、翻对方源码 / issue 评论，能用小脚本试的就试。脚本在 `scratchpad/bin/refute/`（dyn、cap、ax、pure、meet、tap、rate.py）。**没构建、没跑单测、没动屏幕，所以没有一条是在 App 里真机复现的**；「成立」指代码路径和触发条件都对得上。

总的结果：没有一条整个不成立；3 条部分成立或判断不了（clipboard-A2、translate-A2、launcher-A2）；修法要改的比问题本身多。

路径省去前缀 `macos/KittyTools/`。

## 先看 P1

| 编号 | 判定 | 关键理由 | 修法有没有问题、更好的改法 | 严重度 |
|---|---|---|---|---|
| recording-A2 = launcher-A1 = island-A1 = input-A1 | 成立（27.3 部分授权没在本机复现） | `Shell/Permissions.swift:90` 只有 `AXIsProcessTrusted()`；Rectangle 已合并的 `AppControlAccess.swift` 和 PR #2015 / #2022 写明允许过一个 App 就答 true、会话级拦截收不到事件。PLAN:5153 只记「验不了」，不是拍板不做。本机完整授权下查 `*` 也是 true，一次约 2 微秒（ax.swift） | **recording / island / input 的「`isAccessibilityTrusted` 只认完整的、一处改」会坏事**：只勾了几个 App 的人，在勾了的 App 里现在能用的粘贴（`Paster.swift:150、165`）、划词（`SelectionReader.swift:67`）、窗口布局会一起停掉。照 launcher 版分两种问法：对着某个 App 做事的，查「能不能控制前台这个 bundle id」；靠会话级拦截的（音量键、平滑滚动、鼠标按键、访达键、片段展开、触控板边缘、状态屏）才查 `*`。另外 `Permissions.requestAccessibility()` 开头「已授权就返回」，部分授权的人点「去授权」会没反应，要一起改成直接打开系统设置 | P1 不变 |
| clipboard-A1 | 成立 | `Shell/Paster.swift:77-86` 把每种类型都读一遍；Maccy #613、#770 有作者复现 | **跳过 `dyn.` 前缀会丢数据**：类型名不是 UTI 的私有数据在 `types` 里全是 `dyn.…`，实测跳过后放不回去（dyn.swift）。改成：只在 `com.microsoft.Link-Source` 和 `com.microsoft.ObjectLink` 两种同时在时不读这两种，另加前缀 `com.microsoft.ole.source.`；不碰 `dyn.` | P1→P2：要在 Word 里复制，再走一次借剪贴板的功能 |
| clipboard-A2 | 部分成立 | `Clipboard/ClipboardWatcher.swift:237-245` 有文件地址就只记路径，属实；iPhone 通用剪贴板那一半没有真机记录 | **两条都会误伤**：① 「remote 且有文字就不走文件分支」会把另一台 Mac 访达里复制的文件（带着文件名文字）记成一段文件名；要排除「文字就是文件名」。③ 「单个图片文件 + png/tiff + 没文字 → 当图片」会把聊天软件的 gif 动图变成静态图；要排除 gif | P1→P2 |
| translate-A1 | 成立 | `Providers/AIService.swift:350、365` 只认 `length` / `max_tokens`；`:204-206` 收尾、`TranslateCoordinator.swift:656-657` 写历史和自动复制 | **「不认识的原因宁可算没翻完」会坏事**：网关发非标准值（`eos`、`STOP`、字符串 `"null"`）时每次都算没翻完——不写历史、不复制、不给替换，`truncated` 又是累加的。改成黑名单：length、max_tokens、sensitive、content_filter、network_error、model_context_window_exceeded、insufficient_system_resource、refusal；不认识的照常完成、记一条日志。`TranslateCoordinator.swift:531、677` 写死 `== .truncated`，新错误要让这两处也认 | P1 不变（少见，但静默、会替换原文） |
| translate-A2 | 部分成立 | `Translate/SelectionReader.swift:30、54-58` 属实；Easydict PR #1467 的实测写明要「启用网页辅助功能树后」才复现。「我们截图把它叫醒是诱因」没有依据：`Screenshot/ElementFinder.swift:205-207` 写那一档只有角色、名字、位置，给不给选中的字没人验过 | **修法管不到它自己举的「网页编辑框里翻译并替换」**：编辑框的焦点元素是 AXTextArea，不是 AXWebArea。只管网页正文是对的，要写明这个残余；`TranslateTests.swift:2234` 一起改 | P1→P2：要辅助功能树开着才有 |
| recording-A1 | 成立 | `Screenshot/ScreenRecorder.swift:1307-1314` 只看 `…ForImportantUsage`；独立复测：启动卷以外的卷（磁盘映像、恢复卷、HFS+）这个值全是 0（cap.swift） | 取两个键的大值没错，补一条：**两个都是 0 当「不知道」、不停**（autofs 实测两个都报 0，有的网络盘可能也是） | P1 不变 |
| launcher-A2 | 代码属实，27.3 上还有没有判断不了 | 全仓库没有挡 `processIdentifier == -1`；证据全是 27.0 / 27.0.1（Rectangle #1860、#1891、#1915） | 注意：0.3 秒超时**不要设在全系统元素上**，那等于改整个进程所有元素的超时（`SelectionReader.swift` 现在设的是 0.5） | 建议按 P2，先真机看 27.3 复不复现 |
| dock-A1 | 成立 | `DockPreview/WindowSwitcher.swift:985-1001` 按 App 排、`DockWindows.swift:470-476` 按编号排，两个触发都走得到；规则 §5⅞ 只是照写了现在的排法，没拍板不改 | **只治一半**：换 App 才有通知。在同一个 App 里从 X 点到 Y、再切去全屏 App，名单里还是 X 在前。要么另听前台 App 的焦点窗口变化，要么在规则里写明这个残余 | P1 不变 |
| dock-A2 | 成立（微信这一半靠 alt-tab #6020 评论区：⌘H 稳定复现，11.9.1 修好，用户确认） | `DockWindows.swift:434-451` 只补 `place == .other` 的；`WindowSwitcher.swift:239` 那一格默认关 | 能用但不好：占位格写着「没有窗口」（`DockPreviewView.swift:365`）、永远排在最后、程序坞预览仍然没有。更好的改在 `merge`：App 隐藏着、辅助功能一扇没报时，用全表里层级 0、不透明、够大、不在屏上的当 `.hidden`，两处一起好，`focus`（`:159-173`）本来就会先 unhide、也不靠辅助功能对象。同名的只留最大那扇（微信另有一扇 280 × 380 的同名小窗口，`DockWindows.swift:489`）。动手前真机看一眼隐藏时 `place` 答什么 | P1 不变 |
| misc-A1 | 成立 | `Launchpad/LaunchpadModel.swift:1460-1478` 没有主网格 1450-1457 那段计时 | 照抄之外补两条：180 毫秒后先看文件夹还开着、`folderPageCount > 1`（关了以后减 1 会算成 -1）；关文件夹时取消那个任务 | P1→P2：文件夹要超过一页，还要自由滚轮或平滑工具 |
| misc-A2 | 成立 | `LaunchpadLayout.swift:314-350` 不在这次扫描里就扔、`Launchpad.swift:564-567` 马上存 | 更小的改法：不逐个记位置，拿掉 App 时存一份合并前的整个布局和时刻；之后新出现的 App 在那份里、期间用户没动过布局，就从那份重新合一遍 | P1→P2：只在打开启动台时扫、约 5 分钟内不重扫（`Launchpad.swift:526-537`），要正好撞上 |
| misc-A3 | 成立 | `Storage/WebDAV.swift:135-144` 只发一次。官方帮助页核过：单次 750 个、支持分页。另有一个报告没写的后果：别的电脑没列出来的便签所引用的图会被当成没人引用，过一天从服务器上删掉、那台再传，来回（按代码推的） | **不用抓包**：坚果云官方的 Obsidian 插件读的是响应头 `Link: <网址>; rel="next"`。要补：下一页的网址必须同主机才带密码。「条数正好 750 就停」只对坚果云的主机用，不然别家正好 750 个的会一直停着 | 用坚果云的人也按 P2：单个文件夹要超过 750 |
| screenshot-A1 | 成立 | macshot #477 有时间线（松手后 104 毫秒来一个合成 ⌘C）；`SelectionView+Keyboard.swift` 的 `.copy` 没分来源 | **松手后 250 毫秒一律吞 ⌘C 会吞掉手快的人**（右手拖完左手马上按），而且没提示。先看事件是谁发的：来源进程不是 0、也不是自己的才吞 250 毫秒；来源是 0 的窗口缩到约 150 毫秒 | P1 不变（只影响开着这类软件的人） |
| screenshot-A2 | 成立 | `SelectionView+Mouse.swift:56-60、116-118`、`PinPanel.swift:710` 双击当场就执行。**引的编号不对**：macshot #467 正文讲的是编辑器每次标注都出缩略图，和拖移无关 | 钉图能更小：工作区里已改成动了才拖窗口，把 `clickCount == 2` 的关闭挪到 `mouseUp`、没拖过才算就行 | P1 不变（只影响用这种拖移的人） |

## P2

| 编号 | 判定 | 关键理由 | 修法有没有问题、更好的改法 | 严重度 |
|---|---|---|---|---|
| clipboard-A3 | 成立 | 实测 `clearContents` 之后再写，changeCount 不变，中间那一刻 `types` 是空的（dyn.swift） | 判据用「什么都没读到」，别用「types 是空」：先声明类型、后给字的 App 中间那一刻 types 不空。退回 `lastChangeCount` 会影响连按两下 ⌘C 的判定，注意别重复报 | 不变 |
| clipboard-A4 | 成立（韩文对方复现，拼音是推的） | 认的是按键给的字（`KeywordTap.swift:175`），删的是屏幕上的字（`SnippetExpander.swift:245、264`） | 有代价要写明：读不到插入点前面文字的 App（Chrome、Electron 常见）里，开着中文输入法时「字母 + 符号」的关键词以后都不展开 | 不变 |
| clipboard-A5 | 成立 | `ClipboardWatcher.swift:163-168` 暂停时不收尾 | **直接 `poll()` 会走 `onText`**：开着复制即译时，取词还没完就弹出翻译浮窗，破坏 SelectionReader 文件头的规矩。只补记历史，不触发 onText | 不变 |
| translate-A3 | 成立 | `Translate/SSE.swift:14-24` 只剥开头的 `<think>` | 可以。闭标签一到卡片会缩回去一次，是预期的 | 不变 |
| translate-A4 | 成立 | 五种响应逐个对过：`HTTP.swift:70、83` 只认字典、`:115-122` 只认 `error`、`:88-94` 非 `data:` 行全跳过；全仓库没有 456。火山 401 / 403 已归配置错误，漏的是 400 | **按响应类型 `application/json` 判会误伤**类型写错、正文其实是 `data:` 流的网关。改成看正文：照旧逐行读，整条流一行 `data:` 都没有时，再把攒下的（有上限）当 JSON 解。FastAPI 422 的 `detail` 是数组，别只认字符串 | 不变 |
| translate-A5 | 成立 | 和 clipboard-A3 同一件事，`SelectionReader.swift:82-85` | 可以 | 不变 |
| translate-A6 | 成立 | 实测带 `\r\n` 的 43 / 45 / 45（字形簇 / UTF-16 / 码点）、印地文 22 / 33 / 33，两种官方数法都和我们不同；原文没有别处统一换行 | 可以；截在代理对中间怎么编码要真密钥试 | 不变 |
| translate-A7 | 成立 | 实测 `a\r\n\r\nb`、`a\r\rb` 都只认出 1 段，换掉后 2 段（pure.swift） | 可以 | 不变 |
| translate-A8 | 成立 | `SSE.swift:54-62` 只看译文 | 可以 | 不变 |
| recording-A3 | 成立 | 输出取偶、`sourceRect` 没跟 | 可以 | 不变 |
| recording-A4 | 成立（没有上限是真的，没有卡住的实例） | `LiveTranscriber.finish()`、`HoldToTalk.deliver` | 补两条：等待那一头要不等识别器就能返回（别用会等子任务的 `withTaskGroup`，`cancelAndFinishNow` 自己也可能卡）；上限按录音时长放宽，慢机器上积压的字不能被截掉 | 不变 |
| recording-A5 | 成立，窗口很小 | `ScreenRecorder.swift:823、1093` 用的钟睡着也走 | 可以 | 不变 |
| recording-A6 | 成立 | `Transcribe/HoldToTalk.swift:547` | **要和 A4 一起做**：粘贴排队之后，前一句识别卡死，后面每一句都粘不出来 | 不变 |
| launcher-A3 | 成立 | `WindowLayout/WindowLayout.swift:47` 没判断，唯一入口 `AppDelegate+Entry.swift:354` 也没有；Rectangle PR #1935 正文说明了原因 | 可以；走现成的 `fail(…)`（响一声、记日志），别悄悄返回 | 不变 |
| launcher-A4 | 成立 | 实测现在 `1,5*2` 变成 `15*2` | **修法会造出反过来的同一个错**：德语地区 `1.5*2` 变 `15*2`、`3.14*2` 变 `314*2`（实测），而计算器自己复制出去的结果就是用点的。点只在同一个数里还有逗号、且每三位一组时才当千分位（`1.234,5`） | 不变 |
| launcher-A5 | 成立 | 实测「캘린더」「한글」「が」两种写法折叠后字节不同，先合成再折叠就一样 | 可以；2.2 万字一条约多 1 毫秒，折叠结果有缓存 | 不变 |
| launcher-A6 | 成立 | `Launcher/AppCatalog.swift:60、69` 只进一层 | 用 `depth: 2` 就够它举的厂商目录和 Creative Cloud（「实用工具」本身是一个起点）；3 会扫进更多卸载器、引擎目录，启动台也会多出图标。它举的 Unity 各版编辑器按常识在第四层，3 也扫不到 | 不变 |
| island-A2 | 成立 | 照抄函数跑：8% 时连着给出 10、20 两次 | 可以；修后 20→10 各响一次、8% 只响一次 | 不变 |
| island-A3 | 成立 | 照抄挑法跑：录像、频道排在前面时挑中它们 | **「不会让现在能用的变成不能用」不对**：Google Meet、腾讯会议、Whereby 的网址不在它的路径表里，前面是 Meet、备注里另有一条备用 Zoom 时，会从 Meet 改成打开 Zoom（meet.swift）。反过来做：跳过已知不是入会的（`/rec/`、`/hc/`、`/l/channel/`、`support.`、`help.`），取剩下的第一个，全跳过了再用原来的第一个 | 不变 |
| island-A4 | 成立 | `Shell/NextEvent.swift:358、520` 都拿 `end` 收 | **不够**：`:246` 的查询从此刻开始，开始就结束的日程过了那一刻多半读不回来，刘海上的「已开始」照样挂不住；查询起点要往前挪 5 分钟（后面本来就按这个筛）。时长用一个属性「挂到几点」，`pick`、`plan`、`alertEnds` 三处共用，`end` 不改、第二行的时间就不会变 | 不变 |
| dock-A3 | 成立 | alt-tab 现在的 `WindowFocusEvent.swift` 和说明都对得上；我们 `WindowServer.swift:82-106` 只发按下 | 可以，三处（松开、两个坐标、0xC4）都写全了 | 不变 |
| dock-A4 | 成立，少见 | `DockPreview.swift:296-307` 按路径取第一个 | 预览同时挂几个进程改得偏大；可以先只做「同一路径有几个进程时，点图标收起不管」 | 不变 |
| dock-A5 | 成立（按代码，没有真机证据） | `DockWindows.swift:435-441` | 可以，和 alt-tab 现在的规则一样 | 不变 |
| dock-A6 | 成立 | `DockWindows.swift:438-447` 没查层级和透明度 | 可以，和 alt-tab 现在的规则一样。代价写明：多窗口 App 里用户自己置顶的那扇，不是主窗口时会从切换器里消失 | 不变 |
| dock-A7 | 成立 | 同上 `:443-446` | 可以 | 不变 |
| input-A2 | 成立 | `TrackpadGestures/EdgePointer.swift:334-347` 建好就一直开；同文件接点按的已经改成平时关 | 可以，补一条：触控板断开时收不到最后一帧，`moved()` 里「0.35 秒没来帧就松开」那条路也要把拦截关上，不然会一直开着（现成注释说别在它自己的回调里关） | 不变 |
| input-A3 | 成立 | `BluetoothSnooze.swift:109、111` 先清账、`:153` 才写 pending | **两处要补**：① 「不看 isOn 就关」不能连外接显示器、只在合盖时关这两个条件也跳过，不然合盖外接屏时蓝牙键盘叫不醒电脑；② 两次都没打开、已经提示用户自己开之后，要把 `held` 清掉，不然以后醒来或重启会违背用户自己关掉的选择 | 不变 |
| input-A4 | 成立 | 实测：建三个拦截、只放手不作废，系统名单里三个都还在（tap.swift） | 可以 | 不变 |
| misc-A4 | 成立 | 官方帮助页核过：免费版每 30 分钟 600 次；三台空闲是 810 次 | **它给的公式过不了自己的验收**：间隔乘电脑数的一半，4 台 660、5 台 780、6 台 900 次；「3 台起 2 分钟」4 台也是 660。间隔（分钟）取 max(1, N × (3 + 2N) ÷ 15)，合起来最多 450 次左右。「只看 `devices/` 的时间戳」也不行：改里面的文件不一定改上一层文件夹的时间 | 不变 |
| misc-A5 | 成立 | `KittyToolsFinder/FinderMenu.swift:349-353` | 可以 | 不变 |
| misc-A6 | 成立 | 同文件 `:650`，全文件只有这一处漏 | 可以 | 不变 |
| screenshot-A3 | 成立 | 截图历史删行和删文件之间没有兜底清理 | **两处会误删**：① 按 `items` 认孤儿不行，`reload()` 会丢掉种类不认识的行，退回旧版本时会把那些图删掉，要直接 `SELECT id FROM shots`；② 「重新开始 / 用备份」之后，挪进 `damaged-…/` 的坏库还指着这些原图，清了就再也找不回。先让 `Backup.setAside` 把 `shots/` 也带走，再加启动清理 | 不变 |
| screenshot-A4 | 成立 | `Screenshot/FlyCard.swift:317-329` 同步播放；macshot #418 有采样 | 可以；AudioToolbox 已经在用（`Shell/OutputVolume.swift:11`），PLAN §2 补一句。音量会改成跟系统提示音 | 不变 |
| screenshot-A5 | 成立 | 悬停选窗口没有认透明窗口 | **只按「盖满整屏、不是前台、后面有窗口」跳过会误伤**第二块屏上无边框全屏的播放器和放映。以真截一次是不是几乎全透明为准（现成的 `WindowShot.fits`） | 不变 |
| screenshot-A6 | 成立 | 遮罩层级写死 | 取最高层级时要排除光标窗口、全透明的和自家窗口，不然每次都抬到顶；`RecordCamera`、`InputOverlay` 写死的 `popUpMenu + 2` 要跟着抬 | 不变 |

## 另外：notes.md（不在九份里，顺手看的）

| 编号 | 判定 | 关键理由 | 修法 | 严重度 |
|---|---|---|---|---|
| notes-A1 | 成立（按代码；哪家服务器会这样没实测） | `Notes/NoteSyncServer.swift` 的 `upload` 只接住 412、405、501；抛出后 `push` 停下，`.partial` 没人删 | 可以 | 不变 |
| notes-A2 | 成立（按代码） | 同文件 `pull` 第 4 步不比大小就存盘、记上正确的 ETag | 补一条：大小不对时要按「没拿下来」算（计入 waiting、没有旧的就放占位），不然这一轮会当成读清楚了 | 不变 |

---

# 第二轮

代码基准 kitty-tools-v0120 HEAD `bac841c2`。新脚本在 `scratchpad/bin/refute/`（括号里写的就是）。没有整个不成立的条目；「修法」一栏写了「要改」的才要动。

## scripts.md

| 编号 | 判定 | 关键理由 | 修法有没有问题、更好的改法 | 严重度 |
|---|---|---|---|---|
| scripts-A1 | 成立 | 实测 1 万字没有换行时旧写法 2.3 秒 | **要改**。随机串 30 万例：不含 `\r\r\n` 的逐例一致，含的有 6,357 例不同（报告说「更对」不准，两种写法都还留着「1%」和一个 `\r`）。但它**让多帧进度条慢约 24 倍**：2 千帧 8.5 → 123 ms，2 万帧 85 ms → 2.0 秒，而 `show` 一次要过三遍、`showLive` 一秒四次（每一小段跑一次正则）。更好的写法：`\r`、`\n`、ESC 都是 ASCII，直接按字节扫一遍——`\r+\n` 归成 `\n`；整段没有别的换行时 `\r` 当换行；一行里最后一段「写出字来的」丢掉它前面全部（现在只看相邻一段，`50%\r\e[0m\r100%` 会得到「50%100%」）。实测 100 万字 2.6 ms、2 万帧 1.5 ms，不含 `\r\r\n` 时和旧的只差 361 / 30 万，都是颜色码后面紧跟组合符号、旧的按字形簇认错的（cr3、cr4）。跳过控制码时连 A11 的 `ESC ( B` 一起跳 | 不变（P1） |
| scripts-A2 | 成立 | `launchctl getenv SSH_AUTH_SOCK` 有值，从程序坞启动的正式版 Kitty 环境里也有 | 可以，没有安全上的坏处：同一个用户的任何程序自己 `launchctl getenv` 就拿得到；下载来的脚本第一次照样先看全文。PLAN 2095 只是列了给哪几样，代码注释的理由是「不把 Kitty 自己的整个传下去（测试宿主里有注入的库）」，没拍板不给它；改时同步那一行。只加这一个键，不要改成整个继承。附带好处：读登录 PATH 时 .zshrc 里「没有就起 ssh-agent」的不再每次多起一个 | 不变 |
| scripts-A3 | 成立 | 错误输出并进了结果 | **要改**。「退出码非 0 才接错误输出」会让结果全写在错误输出里、退出码 0 的脚本（git push、ffmpeg 这类）跑完那一页变空，退掉第三轮体检 A1（PLAN 约 2199）。应当：页面 = 标准输出，有错误输出就一直接在后面；粘贴 / 拷贝用标准输出，标准输出空时才用合并的那份 | 不变 |
| scripts-A4 | 成立（按代码） | 签名含所有浏览器，任何一家变了整表重建、重转拼音 | 可以，补一条：副标题里有浏览器名，复用旧行的键要带上浏览器 | 不变 |
| scripts-A5 | 成立 | 睡着时也走的钟 | 可以。`Subprocess` 和 `ScriptRunner` 55、71 行要一起换，不然「超时」会被认成出错。不改变谁被停 | 不变 |
| scripts-A6 | 成立 | 退出时没人停正在跑的脚本 | **要改**两处。① `runningScripts` 只存 Task，退出时 `cancel()` 走的是另起的 `Task { @MainActor … }`，来不及跑，要能同步拿到 Process；② **会误伤**：实测 `Process.terminate()` 停的是整个进程组，脚本还在跑时它用 `&`、`nohup … &` 起的后台进程会一起没（grp）；脚本已经跑完、留下的后台进程不受影响。只想停脚本本身用 `kill(pid, SIGTERM)`。现有的「停止」「超时」本来就是整组停，不算新问题 | 不变 |
| scripts-A7 | 成立 | 一个读不回来的文件夹拖住全部 | 可以，补三条：并进来要保持「默认 → 另加的按顺序 → 自带」和去重；同一个文件夹同时只留一次读；没到的要留上一次的，不然 `approvedScripts.formIntersection(downloaded)` 会把「看过全文了」忘掉。「要重开 Kitty」说重了：SMB 一般过一阵报错返回 | 不变 |
| scripts-A8 | 成立 | `LauncherModel+Search.swift:135` 没看 `isShown`，`LauncherModel.swift:387` 不看选中 / 上膛 | 可以更小：不用写「留着这留着那」的 `searchAgain()`，这几处后台触发在「正在用列表脚本」时直接不重搜 | 不变 |
| scripts-A9 | 成立 | ↩ 落在换了的结果上 | **要改**。`shownFileRequest` 每次 `search()` 都清成 nil，且 90 秒内再呼出、结果没多时 `showFiles` 提前返回、不写它 → 拿 `request != shownFileRequest` 判断，再呼出后 ↩ 会一直被挡。要另记「眼前这些行属于哪个请求」，不随 `search()` 清；记下的 ↩ 在继续打字、收起时要清 | 不变 |
| scripts-A10 | 成立，很少见 | 同一个包两个进程只列一个 | 补一条：`LauncherItem.id` 是种类 + 包路径，两行会同 id，被 `targets()` 去重、上膛也按 id 认，id 里要带 PID | 不变 |
| scripts-A11 | 成立 | 实测 `tput sgr0` 出的是 `ESC ( B ESC [ m` | 可以更小：两处的 `[@-_]` 换成 `[ -\/]*[0-~]`（仍排在 CSI 之后），顺带收掉 ESC 7 / 8 / = / > / c。还有第三处：`carriageReturns` 的向前看不认它，跟 A1 一起改 | 不变 |
| scripts-A12 | 成立 | 显示 xn-- | 只管得住新打的那一行：存下来的是 `absoluteString`（`https://xn--fiq228c.com`），从它再建 URL 或书签里本来就是 xn-- 的照旧（idn2） | 不变 |

## os27.md

| 编号 | 判定 | 关键理由 | 修法有没有问题、更好的改法 | 严重度 |
|---|---|---|---|---|
| os27-A1 | 成立 | 27 SDK 起 NSMenuItem 的图默认不画 | `NSMenu.of` 和状态屏表情两处**没有副作用**（menuvis）：先设后设都行，`highlight` 换图后还在，拷贝、归档再解开都留着，没图的项设了不变宽；`highlight` 认不出的不换图，照旧。**要补两处**：① SwiftUI 的菜单是同一个毛病（hostmenu 实测：27 SDK 上 `Label` 带图也不画，加 `.labelStyle(.titleAndIcon)` 才画）→ 设置 › 翻译「+」菜单的服务图标 `Settings/TranslateTab.swift:551、571、603`，`TranslateServiceDetail.swift:145` 看一眼；② 状态屏子菜单整个子菜单都要设，只设表情的话「选择状态…」「管理状态…」会错开一截。访达扩展：归档带得过去，访达画不画没法离线证实，仍要真机 | 不变 |
| os27-A2 | 成立 | 重跑它的脚本，先目录后类型 → 选不了文件夹 | 可以 | 不变 |
| os27-A3 | 成立 | 27.3 发布说明 System Settings 弃用一节有原文 | 可以；`LauncherModel+Execute.swift:54` 那一行收起后也没说去哪，说明要一起补。新网址能不能落到那一页没证实 | 不变 |
| os27-A4 | 成立 | QuickRecorder #294、stats #3337 都写了 27 上位置恒为正中 | **要改**：不能「15–26 上一起删」。① 26 起每块屏的菜单栏上各有一份图标，`button.window.frame` 只报得出一块屏上的（PLAN 5092 我们自己记过），改用 `mouseLocation` 后在另一块屏上右键箭头会被 `window.frame.contains` 挡掉、变成猫的菜单（现在按事件坐标算，不受影响；没有两块屏的 26 可验）；② `mouseLocation` 是「此刻」的指针，点完马上甩开就不在框里了。**只在 27 上跳过事件坐标**（`if #unavailable(macOS 27)` 包住那一支）。27 上有几块屏时，非那一块上的箭头仍认不出，和左键现状一样 | 不变 |
| os27-A5 | 成立 | `Settings/MenuBarTidyTab.swift:628` | 可以，英文目录跟着改 | 不变 |

## notes-windows.md

| 编号 | 判定 | 关键理由 | 修法有没有问题、更好的改法 | 严重度 |
|---|---|---|---|---|
| notes-windows-A1 | 成立 | `placed` 拿全局坐标直接夹 | 可以，和 E15 不打架：`update()` 每次都从不变的 `anchor` 算，同一种布局平移量是 0。前提是**平移后的位置不写回 anchor**；`Place`、`restored`、`remember()` 要一起带上原点，那块屏不在时照旧 `settled`。按左下角原点平移，「同一块屏变小了夹回来」那条单测不变 | 不变 |
| notes-windows-A2 | 成立 | `.atomic` 会盖掉同名的 | **修法照写会闪退**：`Data.write` 同时给 `.atomic` 和 `.withoutOverwriting` 直接 `Fatal error: withoutOverwriting is not supported with atomic`（wr，27.3 实测）。要兜底就只用 `.withoutOverwriting`（撞名报 516，加序号再写），或者不加。换成 `folding` 是对的，穷举了 8,667 对：现在的写法漏判 216 对，folding 漏判 18 对（全是教会斯拉夫文 U+1C80–1C88），一对都没有多判；NFC / NFD、ß / ẞ / SS、ﬁ、µ、ς、K 都和 APFS 一致；İ 和 i、ı 和 i、全角和半角、ｶﾞ 和 ガ，APFS 当成不同的名字，folding 也是（apfs）。还更快：10 万条 354 → 192 ms。**`FinderMenu` 四处同样会丢**：`Archives.swift:503、523` 漏判就不另存、照说解好了，开着「移到废纸篓」时包也没了；`FileMoves.swift:310` 从分大小写的盘拷过来时 ditto 悄悄盖掉一个；`Archives.swift:312` 只是少提醒。一起换 | 不变 |
| notes-windows-A3 | 成立 | 系统 List 不跟程序改的选中滚 | **要改**两处（listscroll、listinit，屏外窗口）。① `ScrollViewReader.scrollTo(id)` 对 List 管用、看得见的不动，不受 `ListReveal` 那条限制；但**「它在列表里的位置变了就滚」会乱拽**：选着一条、自己滚到别处看，同步来了一条插在最前，列表就被拽回去。只在选中变了、或者按「最近修改」排时选中那条的 `modifiedAt` 变了才滚。② 窗口还没开、从边缘那叠「在全部便签里打开」时选中早就定了，`onChange` 不触发，仍停在顶上；要 `onChange(…, initial: true)`（实测管用） | 不变 |
| notes-windows-A4 | 成立 | `NoteStore.swift:1004` 一个 guard 跳过三种 | 补两条：① 要**先比内容、再分旧不旧**。原样再导一遍时时间相等，也落在 `modified > old.modifiedAt` 不成立那边，照它的分法会把「没变化」说成「N 条比现在的旧」；② 「文件写着未来的时间」是第四种，别并进「旧」 | 不变 |
| notes-windows-A5 | 成立 | 括号里整段当路径 | **要改**：先拿原样去找，找不到再剥（名字里真带反斜杠、尖括号的文件现在导得进来，直接剥会弄坏）；顺序是尖括号 → 末尾的标题 → 反斜杠 → 百分号；反斜杠只去掉后面跟着 ASCII 标点或空格的，别处的是 Windows 写的 `images\a.png`，换成 `/` 再找 | 不变 |

## plugins.md（A1–A5）

| 编号 | 判定 | 关键理由 | 修法有没有问题、更好的改法 | 严重度 |
|---|---|---|---|---|
| plugins-A1 | 成立（按代码） | `tick()` 只更新、不看到没到点 | 可以，**不会重复收尾**：`exit` 开头 `guard isActive`，第二次什么都不做；先自动结束的话 `watcher.stop()` 已经摘了监听，随后的锁屏 / 解锁通知收不到。补一条：醒来那一下要 `guard !isLocked`。锁着屏时别自动结束——不会把拦截打开（`ensureEnabled` 看 `isPaused`），但「状态屏已结束」会在锁屏后面出完、用户看不到；留给「解锁就结束」正好。顺带：`locked()` 没停 `autoEndTimer`，锁着屏到点今天就会这样，一起停掉 | 不变 |
| plugins-A2 | 成立 | 重跑：tar -v 把两种写法打成一模一样的两行（tq） | 建议只做「一半」：中央目录里字节不同、规整并折叠后相同的数出来，加进 `unsaved`——岛上照实说、`.done(_, _, 0)` 那道现成的检查自然不扔原包，十行以内。另存那一半要小心：`recover` 现在的 tar 不带 `-q`，照走会把**后一个**再存一份（实测取到的是 two），加 `-q` 只取得到第一个，三种写法时中间那个还是没了。中央目录里名字字节一样的重复条目不算 | 不变 |
| plugins-A3 | 成立 | 122 个系统自带的 ASCII 布局里 25 个「按着 ⌘」和平时不一样（越南语数字行、立陶宛语、罗马尼亚语等），不只 Dvorak（keys） | 可以，补一条：Kabyle、Samoan、Wolastoqey 等几个布局的 ⌘ 那一层有的键取出来是 nil（键码 10、65），直接换会从「§」「.」退成「#10」「#65」；顺序写成「⌘ 那层 → 平时那层 → #键码」，每步都跳过控制字符。菜单里的快捷键（`keyEquivalent`）读同一处，跟着变对 | 不变 |
| plugins-A4 | 成立 | 系统 tar 一律拆开，换 `LC_ALL`、`hdrcharset` 都没用（实测） | **照写多半不管用，要改**（nfc、land、land2）。① **落名那一步又会拆开**：`URL.appending(path:)`、`URL(filePath:)`、`withUnsafeFileSystemRepresentation`、`FileManager.moveItem`、`Process` 的参数，在 27.3 上全都把名字拆开；`settle` 里只有一样东西时（最常见）走 `FileMoves.land`，刚合好的又拆回去。所以要在**落名之后**，用字符串路径直接调 `rename(2)`，不经 URL。② 各种盘：普通 APFS 上 `rename`、`renamex_np(RENAME_EXCL)` 都成；**分大小写的 APFS** 上 `rename` 报成功但名字没变、`RENAME_EXCL` 报「已存在」，要先改成临时名再改回来（实测管用）；HFS+、exFAT、FAT32 列出来永远是拆开的，改了没变化也没坏处，直接跳过。③ 和「不覆盖」不冲突：不分合成形式的盘上目标就是它自己；中间那个临时名用 `FileMoves.temporary` 记账。④ 改名会动所在文件夹的修改时间（包里带的旧时间变成现在），改完要设回去；包里带的只读文件夹改不动，要像 `landOpening` 那样先开写权限。「只对 zip 且中央目录里原本是合起来的才做」是对的。**同一个根因它没提到**：访达右键「移动到 / 复制到 / 粘贴」走 `FileMoves.rename`，把韩文、日文文件挪一下名字也会被拆开（照抄那段代码实测），要修一起修 | 不变 |
| plugins-A5 | 成立（按代码） | `fileExists("/Volumes/名字")` 当成「盘在」 | 可以，边界补全（vol）：exFAT、FAT32 有 UUID（系统按卷序列号算的），两块同名盘不一样；**序列号是 0 的 FAT32 盘是 nil**，整盘克隆的两块一样；拿没挂盘的空文件夹去问，给的是启动盘的 UUID，也对不上，正好算没接上。没有 UUID 的（网络盘、序列号 0）别照旧只看 `fileExists`，改看「这个路径的 `volumeURLKey` 是不是它自己」，空文件夹那种就挡住了。**存法**：另加一个「路径 → UUID」的键，别把 `islandShelfItems` 改成字典数组——旧版本按字符串数组读，读到的是 nil，退回去架子就空了。两块都插着时后插的那块挂在「NO NAME 1」，A 会画淡，不丢，可以不管 | 不变 |

## dictation.md（A1–A6 和 F 节）

| 编号 | 判定 | 关键理由 | 修法有没有问题、更好的改法 | 严重度 |
|---|---|---|---|---|
| dictation-A1 | 成立 | 代码和它的实测对得上；`startRunning` 在主线程上等，松开排在后面，设备一开好就关 | **补 160 个零、时刻填 0 不会重叠报错**：每一路各有自己的 `SpeechAnalyzer`，另一路在不在录、录到哪都不相干；只在这一路一块都没来过（`end == nil`）、流已经收掉时补，前后都没有别的块；`startSample` 本来就以 0 打底。它的两路实测也过了。**总上限要改成「连着 N 秒没有新结果才放行」**：实测把 11 / 44 / 95 秒的声音一次塞进去再收尾，要 0.6 / 1.2 / 2.2 秒，中间结果一直在出、最长隔 0.2 秒（lag）；固定总上限在慢机器上会截掉积压的字（边录边出字最多积压约 40 秒），看「多久没动静」就不会，5 秒足够宽。到点放行后要对分析器调 `cancelAndFinishNow()`，并算进 A4 的「可能不全」 | P1 对；第二种触发（有一路从头到尾没声音包）少见，但后果重 |
| dictation-A2 | 成立 | 三条路都走通 | **要改**。① 正常情况不会次次误触发：Kitty 自己写的（总结、纠错、译文、说话人都有）读回再写一字不差（rt）。会误触发的：换了界面语言、系统换了语言的叫法、录音改过名、总结或段里有 `\r\n` / U+2028、编辑器换行符改成 `\r\n`、去掉结尾换行——每份只触发一次，但会莫名其妙多一份进废纸篓。不要整篇比，改成**数没被认走的行**：第一段以后，除空行外没被当成段、「纠错前」、译文、总结认走的就是用户加的，和语言、标题无关。② 更好的是**原样带着走**：这些行挂在前一段后面，写的时候照写回去（十来行），「补充：…」和拆成两行的都留得住，根本不用进废纸篓。③ 标记被删掉那条更小：`TranscriptFiles.write` 里去掉 `url != replacing` 这个例外，就会照现成的规矩让到数据目录、用户的那份不动。④ 只剩「大模型跑的几分钟里别处又存过」用修改时间认、先移到废纸篓；**移不进废纸篓（网络盘）时要让到数据目录**，不能接着盖 | P1 里排最前（丢用户写的字，按定义够 P0，只是要先在别处改过才碰得到） |
| dictation-A3 | 成立 | 时间只存到秒 | 补两条：① `kitty-time` 那一行要写在「纠错前」「译文」**后面**：旧版本读到不认识的行就不再认后面挨着的两行，写在前面会让 0.11 的机器把纠错标记和译文弄丢；② 老文件「每条至少 0.5 秒」会和下一条重叠，几段在同一秒的按字数分到下一个不同的时刻为止 | 不变 |
| dictation-A4 | 成立（按代码） | 循环抛错只记日志，`finish()` 里 `drafts = [:]` | 可以。两个选项里取后一个：.md 照存、岛上说「只到 mm:ss」并给「重新转」，别「不存」（边录边改好的字会白丢）。按住说话粘的是「已定稿的 + 草稿」 | 不变 |
| dictation-A5 | 成立（按代码） | `broke(_:)` 不看惯性 | **只改 `broke` 多半不够**：默认的右 ⌘ 是修饰键模式，`HoldToTalk.swift:122` 的 `breaking` 里也有 `.scrollWheel`，0.12 秒、0.3 秒和之后每 0.25 秒 `quiet` 都查系统记的「上一次滚轮多久前」，那里分不出惯性，照样作废（系统把不把惯性记进去没法离线证实，两处要一起改）。做法：`broke` 见到惯性就在这一次的 `Take` 上记一笔，`quiet` 这一次不查滚轮。**不会漏掉真的想打断的滚动**：手指重新滑，头一个事件带 `phase`、惯性是空的；妙控鼠标一样；普通滚轮两样都空，都照旧作废。别直接把滚轮从 `breaking` 拿掉：开着平滑滚动插件时原来那一格被吞了，监听多半看不到，靠的就是 `quiet` | 不变 |
| dictation-A6 | 成立（按代码） | 第一句的 `show` 会换掉第二句的 | **要改**：「发现岛不是自己的就重新 `show`」会把第一句的要紧话在下一个字出来时（零点几秒）冲掉——「已复制，回到原处按 ⌘V」「输入法正在打字，已复制」「没能改错字」都是告诉用户字在哪的。只压住第一句的「正在出字」「正在改错字」「没听清」；要紧的那几条等第二句收尾再出。和第一轮 A6 一起：第二句的 `deliver` 先等第一句的做完 | 不变 |

F 节的更正：

- **A4 升 P1**：同意，理由见上。
- **A6、B4、B5、B6、B7、B8**：同意。
- **B1**：同意机制。另有一个更小的先手：`MicrophoneCapture.received(.finished)` 现在先摘委托、再 `stopRunning()`，换成先停再摘，在路上的那一块就不丢（只听时后面的流还没收，收得进去）。再等约 50 ms 只能用在「说完了」那条路，作废、锁屏仍要当场关。
- **B2 当 A 处理**：同意放长。**紧接着的 ⌘C 不会被盖掉**：放回之前比 `changeCount`，用户复制过就不放回，比和写在主线程上挨着。真正的代价是另外两样：① 窗口里用户自己按 ⌘V 粘出来的是刚说的话；② **窗口里 Kitty 自己又借剪贴板**（片段展开、划词翻译的 ⌘C 兜底）会把「刚说的话」当成原来的存下、再放回去，用户原来的内容就没了。300 ms 时碰不上，放到 1 秒以上就容易；`pendingRestore` 现在各管各的，要提到 `Paster` 里共用（剪贴板还是上一次借的那份时，用头一次存下的）。取固定 1 秒就够，「等对方真读了」会被别的剪贴板工具先读掉，要做就再加一个 300 ms 的下限。片段展开的 300 ms 是同一个数，一起改。
- **B3 不成立**：同意撤掉。
