# 翻译 + 划词取词 + 识字：对标 Easydict / Bob / pot-desktop

> 2026-12-24 对标排查的原始报告，归档只查不改。**修法以同目录 `README.md` 为准**（这里的「最小修法」有的会误伤别处，理由在 `refute.md`）；提到的 `scratchpad/bin/…` 小脚本没进仓库。

- 我们的代码：`仓库根目录/macos/KittyTools/`（下面的路径都从这里起；行号是 2026-12-24 读到的）。
- 看了约 80 条 issue / PR 的正文和讨论（Easydict 为主，含未合并的 PR #1467、#1476、#1478 和已合并的 #1301），另读了 Easydict 的取词流程源码和它的取词包 `tisfeng/SelectedTextKit`。
- 全部靠读代码和官方文档推断，**没有构建、没跑单测、没做实机探针**。标「文档核过」的是当天查过对方官方文档的。
- 严重度：P0 崩溃 / 丢数据 / 泄露隐私，P1 常用功能会失效，P2 边角。没找到 P0。

## A. 确认有的问题（从代码就能推出来）

### A1｜P1｜大模型中途停下（不是「到上限」）时，半截译文当成翻完了
- 位置：`Translate/Providers/AIService.swift:350`（OpenAI 兼容）、`:365`（Anthropic）、`:204–206`（收尾）；`Translate/TranslateCoordinator.swift:656–657`。
- 触发：智谱（内置免费的那家也走这条）翻到一半被安全审核拦下，或推理出错；别家的内容过滤、上下文超长、服务端资源不足同理 → 卡片显示半截、没有任何说明，照常写历史、进短时缓存、自动复制；「划词翻译并替换」把原文换成半截。
- 为什么：只认一种结束原因，其余一律当正常结束：
  `isTruncated: choice?["finish_reason"] as? String == "length"`、`stop_reason … == "max_tokens"`。
  智谱文档列的取值是 `stop / tool_calls / length / sensitive / network_error / model_context_window_exceeded`（文档核过）；另外常见的有 `content_filter`、DeepSeek 的 `insufficient_system_resource`、Anthropic 的 `refusal` / `model_context_window_exceeded`。
- 反驳过：规则 mac-translate 的「截断」一条只写了 length / max_tokens，没有说别的原因故意不管；流里带 `error` 的已经在 `:191` 拦住，这里说的是不带 `error`、只有 finish_reason 的。
- 对方：Easydict #1446、PR #1478（还没合：把没翻完的单独标出来、保留半截）。
- 最小修法：`StreamDelta.isTruncated` 改成「没翻完的原因」：`length` / `max_tokens` 照旧；`stop`、`end_turn`、`stop_sequence`、`tool_calls`、空、null 算正常；其余都走现成的「半截照常显示、不写历史、不复制、不给替换」那条路，说明写「服务中途停下了（内容审核 / 服务出错）」。不认识的原因宁可算没翻完。
- 怎么验：`openAIDelta` / `anthropicDelta` 各喂一段 `finish_reason: sensitive`、`refusal`，看结果不是完成；协调器单测看历史和缓存没写。

### A2｜P1（浏览器开着辅助功能时）｜浏览器里划词几段并成一段、词粘在一起
- 位置：`Translate/SelectionReader.swift:54–58`（`if !text.trimming….isEmpty { return .text(text) }`），`:30` 同。
- 触发：Chromium 系浏览器的辅助功能树开着（旁白、别的辅助功能工具，或我们自己截图时认网页元素把它叫醒，见下）→ 选中三段英文按 ⌥D → 原文框里是 `dawn.At sunrise`，段落全并了；有的网页空格也没了（每个词一个行内块）。译文糊成一段；在网页编辑框里「翻译并替换」会把几段接成一段。
- 为什么：AX 给了非空就直接用，不看它和 ⌘C 拿到的是不是一回事。辅助功能树没开时 Chrome 读不到、走 ⌘C，段落是好的——所以同一个浏览器时好时坏，很难排查。
- 我们自己可能是诱因：`Screenshot/ElementFinder.swift:205–215` 框选时读一次浏览器的角色，把最轻一档的辅助功能打开，「一直开到它退出」。最轻一档里 AXSelectedText 给不给字没核过（见怎么验）。
- 对方：Easydict #1450、PR #1467（没合；Brave 实测 AX 给 `dawn.At sunrise`、复制给 `dawn.\n\nAt sunrise`，做法是取到后再用「拷贝」菜单比一遍）、#1156（Chrome 丢空格）。
- 最小修法：焦点元素是 `AXWebArea`、前台是 Chromium / Firefox 系时，AX 有字也走 ⌘C，⌘C 没拿到才用 AX 的那份（平时这些浏览器本来就走 ⌘C，不多花时间）。注意现有单测 `TranslateTests.swift:2234` 锁的是「AXWebArea 有字就用」，要一起改；Safari 先量再定。
- 怎么验：Chrome 开着，先用截图框选在网页上停一下，再选三段划词，看原文框有没有空行；没有我们参与的对照组是重启 Chrome 后直接划词。

### A3｜P2｜自建服务只吐 `</think>` 时，整段思考当译文显示
- 位置：`Translate/SSE.swift:14–24`（只有以 `<think>` 开头才剥）。
- 触发：vLLM / SGLang 没开推理解析器跑 DeepSeek-R1、QwQ 这类（模板把 `<think>` 写在提示词里，输出只有闭标签）→ 卡片先滚一大段思考、`</think>`、再是译文，三段一起进历史、被复制、被拿去替换原文。
- 反驳过：规则里写明「只有闭标签的 StreamingText 去不掉」，但只给哔哩哔哩绕开了（关思考），自建 / 自填地址没管；局域网地址带的 `enable_thinking: false` 对 R1、QwQ 没用。
- 对方：Easydict #806（9 条评论），pot #1028（至今没修，靠用户自己写插件）、#1122。
- 最小修法：正文里出现 `</think>`、而原文里没有这几个字时，取最后一个 `</think>` 之后的（出现之前照常显示，闭标签一到就换掉）。要把原文有没有它传进 `StreamingText`。
- 怎么验：`StreamingText` 喂 `先想一想…</think>译文`，`final` 应是「译文」；原文本身带 `</think>` 的不动。

### A4｜P2｜服务说清楚了为什么失败，卡片上只剩「请求失败（456）」或说错原因
- 位置：`Translate/HTTP.swift:70`、`:83`（只认字典）、`:115–122`（只认 `error`）、`:88–94`（非 SSE 的行全跳过）；`Providers/CloudProviders.swift:28–38`；`AIService.swift:204`。
- 触发 → 结果：
  - DeepL 额度用完回 456 + `{"message": …}`（顶层 message，文档核过）→「请求失败（456）」，看不出是额度。
  - `{"code":…,"message":…}`、`{"detail":…}`（硅基流动、FastAPI 一类自建服务）→ 只有状态码。
  - Gemini 的 OpenAI 兼容接口错误体最外层是数组 `[{"error":{…}}]`（Google 论坛有人报）→ `as? [String: Any]` 转不了，说明丢掉。
  - 火山 4xx：`HTTP.send` 先抛了，下面读 `ResponseMetadata.Error`、把签名错分成「去设置」的那几行走不到。
  - 状态码 200 但不是 SSE（网关不理 `stream`、回了一整个 JSON 或错误 JSON / 网页）→ 一行 `data:` 都没有 →「服务没有返回译文（输出额度可能被思考过程占满，可换非推理模型）」，把用户指到错的方向。
- 连带：`serverMessage` 是 nil 时 `AIService.retry`（`:233–252`）按说明里的 `max_tokens` / `reasoning` 换参数重发那一手也不起作用。
- 对方：Easydict PR #1476（没合：把方舟的错误码和状态码一起显示）；pot 有一串只写「请求失败」没法排查的。
- 最小修法：`message(in:)` 改收 `Any`：数组取第一个；非 2xx 时再认顶层 `message` / `detail` / `ResponseMetadata.Error.Message`（2xx 照旧只认 `error`，免得误伤）；`describe` 加 456 = 额度用完；`events` 发现响应的类型是 `application/json` 时整个读完：有 `choices[0].message.content` 就用，有错误就报错误。
- 怎么验：上面五种响应体各一条单测（`HTTP.message`、`check` 是纯函数）。

### A5｜P2｜⌘C 兜底：来源 App 刚清空剪贴板、还没写进去的那一瞬被读到，划词落空
- 位置：`Translate/SelectionReader.swift:82–85`。
- 触发：App 拷贝是「先清空、再写入」两步，第一步 changeCount 就变了 → 我们一看到变了就读一次字，读到空就放弃 → 偶发「没取到选中的文字」，再按一次又好了。剪贴板管理器、PopClip 这类同时在动剪贴板时更容易碰到。
- 为什么：`for … where pasteboard.changeCount == cleared { sleep }` 之后只读一次 `string(forType:)`，没字也不再等剩下的时间。
- 对方：SelectedTextKit 的 `fetchPasteboardText`：变了但没有字就接着等到超时；并且核过「最后一次变化是不是这次拷贝」才还原，免得把别人刚写进去的盖掉。相关 Easydict #930（24 条评论）、#968、#1240。
- 最小修法：循环条件改成「还没变，或变了但读不到字」，读到非空才出来，总上限照旧。
- 怎么验：把「等到有字」抽成收闭包的函数，单测喂「第一次变了没字、第三次有字」。

### A6｜P2｜有道：原文里有某些字符时签名必错，卡片却说「应用 ID 或应用密钥不对」
- 位置：`Translate/Providers/RESTProviders.swift:120–125`、`:112`。
- 触发：用自己密钥的有道，原文超过 20 字，里面有 Windows 换行 `\r\n`（Swift 算一个字）、分解写法的重音、印地文 / 泰文组合字、带变体的 emoji → 服务端算出的 input 和我们的不一样 → 202 → 橙色「应用 ID 或应用密钥不对」，用户去重填密钥也没用。
- 为什么：`text.count <= 20 ? text : "\(text.prefix(10))\(text.count)\(text.suffix(10))"` 按 Swift 的字形簇数；官方 JS 示例用的是 `q.length`（UTF-16 单元，文档核过）。官方 Python 示例按码点数，普通 emoji 该按哪种要拿真密钥试；`\r\n` 和组合字符两种数法都和我们不同。
- 对方：三家 issue 里没直接报的，是看「签名失败」类时对照出来的。
- 最小修法：按 `Array(text.utf16)` 数和截（截断处落在代理对中间时照 Java / JS 的做法处理）。单测 `ProviderSigningTests.youdaoTruncatesLongInput` 现在只有纯中文，补一条带 `\r\n` 和一条带组合重音的。
- 怎么验：真密钥发一段 30 字、中间带 `\r\n` 的，看回不回 202；再发一段带 😀 的。

### A7｜P2｜「翻译前把同一段里的换行接起来」：Windows 换行的空行认不出，几段并成一段
- 位置：`Clipboard/OCR.swift:504`（`/\n[ \t\r]*\n\s*/`）。
- 触发：开着这个开关（默认关），原文是 `第一段\r\n\r\n第二段`（远程桌面、Windows 传来的文件、部分网页），或只用 `\r\r` 分段的 → 整篇接成一行送去翻。
- 为什么：Swift 正则默认按字形簇匹配，`\r\n` 是一个字、不等于 `\n`；后面 `split(whereSeparator: \.isNewline)` 又认它是换行，于是段全接上了。项目里 `HistoryStore.swift:247` 已经为同一个坑写过注释。现有单测（`ScreenshotTests.swift:1097`）只有段内的一个 `\r\n`。
- 对方：Bob #191、Easydict #61 是同一类「PDF / 复制来的换行」诉求。
- 最小修法：函数开头先把 `\r\n`、`\r` 换成 `\n`。
- 怎么验：`joiningLines("a\r\n\r\nb", paragraphSeparator: "\n\n") == "a\n\nb"`，再加 `\r\r`。

### A8｜P2｜原文自己带引号时，译文的引号被去掉
- 位置：`Translate/SSE.swift:54–62`、`AIService.swift:205`。
- 触发：选中 `"Hello, world."`（连引号）做「翻译并替换」→ 模型给 `“你好，世界。”` → 外层引号被当成模型多加的去掉 → 原文的引号没了。
- 为什么：`final` 只看译文首尾，不看原文。规则写了「完成后去整段外层引号」，没提原文有引号的情况。
- 最小修法：原文去掉空白后首尾也是一对引号的，不去。
- 怎么验：`StreamingText` 两条单测（原文有 / 没有引号）。

## B. 需真机确认

### B1｜P1｜#81 的「AX 报空 = 没选中」可能误伤 iTerm2、VS Code、IntelliJ、福昕、图书
- 位置：`Translate/SelectionReader.swift:23–32`、`:59–61`（文本框 / 文本区 / 组合框报空就判没选中，不发 ⌘C，不分 App）。
- 触发：在这些 App 里选中一段按 ⌥D → 直接「没取到选中的文字」（以前会 ⌘C 兜底拿到）。
- 依据：Easydict 的 `SelectionWorkflow.swift:264–275` 有一份「AX 成功但给空、要强制取词」的名单，正是 VS Code、IntelliJ CE、福昕阅读器 / 编辑器、图书、iTerm2，其中 iTerm2 写明「AXTextArea 读取偶发返回空文本（macOS 26.x 实测）」；快捷键触发时它一律兜底。VS Code 平时辅助功能没开、读不到，走 ⌘C 没事；我们截图时把 Electron 的辅助功能叫醒之后（`ElementFinder.swift:205–215`）才可能变成「文本区报空」。
- 手测里没有：HANDTEST「快捷键叫出翻译浮窗（issue #81）」第 4、6、7 条测的是系统终端、Chrome / VS Code 刚开、JetBrains 不选字。
- 建议修法：报空时再读 `AXSelectedTextRange`，长度大于 0 就当读不到、走 ⌘C；iTerm2 这类范围也不准的，加一份 bundle id 名单照旧 ⌘C。
- 怎么验：iTerm2 里选中一段，⌥D 连试 20 次；VS Code 先用截图框选在它上面停一下，再选中一行代码 ⌥D；IntelliJ、福昕、图书各选一段。日志看走的哪条路。

### B2｜P1｜远程桌面 / 虚拟机里划词，可能往对面打进一个「c」，盖掉选中的字
- 位置：`Translate/SelectionReader.swift:76–81`（只在 C 的事件上带 ⌘ 标志，没有 ⌘ 键自己的按下 / 抬起）。
- 触发：前台是 Windows App、RustDesk、CrossOver 一类，里面选中一段按 ⌥D → AX 读不到 → 发 ⌘C → 只转发键码、不看标志的客户端把它当成单独的 C → 对面选中的字被替换成 c。
- 依据：Easydict #1056（8 条评论，日志证实远端收到没带修饰键的 C，RustDesk 上后来版本仍有）、#986（11 条，CrossOver 游戏里触发快捷键）、PR #1255（把 iPhone 镜像、AndroMeld 加进不自动取词的名单，是它的自动取词才有的情况）；Bob #194、#262。我们 PLAN 3517 一段已经写过「虚拟机、远程桌面理论上会收成 v」，但那是片段展开，划词没有处理。
- 建议修法：前台在 `SmoothScroll/ScrollSmoothing.swift:251` 那份虚拟机 / 远程桌面名单里（补上 RustDesk、CrossOver 自己的 bundle id）就不发 ⌘C，直接按没取到处理。Parallels 会把 ⌘C 换成 Ctrl+C、有人靠它取词，要单独试。
- 怎么验：Windows App 连一台 Windows，记事本里选中一个词按 ⌥D，看字还在不在；Parallels、RustDesk 同。

### B3｜P2｜慢 App 的拷贝晚到，盖掉用户剪贴板、还记进历史
- 位置：`SelectionReader.swift:70`、`:82–86`（约 0.5–0.7 s 没等到就还原，同时恢复采集）。
- 触发：Word / Excel 大文档、卡住的 App 过了时限才处理 ⌘C → 我们已经放回原内容 → 它再把选中的字写进剪贴板：用户原来复制的没了，历史里多一条。
- 对方：Easydict #930、#968（复制 A、划词 B 之后贴不出 A）、#608（29 条）、#734；Bob #36；pot #896、#507。
- 建议修法：没等到时采集多停一两秒，期间剪贴板又变了、前台还是同一个 App，就再还原一次。
- 怎么验：Excel 选中几万格划词；或用 `kill -STOP` 停住文本编辑、划词、1 秒后 `kill -CONT`，再看剪贴板和历史。

### B4｜P2｜连接半路断掉报「网络不可用」，也不给「换一个免费服务」
- 位置：`Translate/HTTP.swift:150`（`-1005` 和真断网同一句）、`TranslateCoordinator.swift:574–576`（等于 `.offline` 就不给）。
- 触发：切代理、睡眠唤醒后第一次翻译、服务端或网关中途断开 → 明明有网却说「网络不可用」；内置免费的那家连不上时也看不到换一家的按钮。
- 对方：pot #909（合盖再开翻译不动）、#127（12 条）、#1154；Bob #39。
- 建议修法：`-1005` 单独一句「连接断了」；还没出字时自动重发一次。
- 怎么验：翻译出字中途关掉代理；合盖 10 分钟打开后马上 ⌥D，看日志第一次成不成。

### B5｜P2｜远程大模型 30 秒没动静就超时
- 位置：`Translate/HTTP.swift:58`（规则写着「其余 30 s」）。
- 触发：关不掉思考、又不把思考流出来的模型，或排队的网关，30 秒内没有第一个字节 → 超时。
- 对方：Easydict PR #1301（已合并：大模型请求单独放宽，原来统一的 15 秒会杀掉慢模型）。
- 建议修法：只给大模型的流式请求放到 90 秒，传统接口照旧 30。
- 怎么验：用一个会思考的远程模型翻一段长文，看 30 秒内有没有数据来。

### B6｜P2｜没选中字时 ⌘C 让前台 App 响一声「咚」
- 位置：`SelectionReader.swift:75–81`。
- 触发：AX 读不到、又没选中字，App 的「拷贝」是灰的 → 收到 ⌘C 响系统提示音。
- 对方：Easydict #111（27 条评论）、#41（15 条）、#83；它现在先按菜单里的「拷贝」，灰的就直接算没选中，真要发快捷键时临时把提示音调没。PLAN、规则里没找到我们处理过或拍过板。
- 建议修法：见 C1。
- 怎么验：Word、微信、Chrome 里不选字按 ⌥D，听有没有声。

### B7｜P2｜译文里有 U+2028 时丢一截
- 位置：`Translate/HTTP.swift:88`（`bytes.lines`）、`AIService.swift:187–190`（解析不了就 `continue`）。
- 触发：模型把原文里的行分隔符 U+2028 / U+2029 / U+0085 原样写进 JSON（合法）→ 若 `lines` 把它当换行，这一条 `data:` 被切成两半、解析失败被静默跳过。
- 没核：`AsyncLineSequence` 切哪些换行，Apple 文档和 SDK 接口里都没写；SSE 标准只认 CR / LF / CRLF。
- 建议修法：确认后按字节自己切 `\n`（顺手去掉行尾 `\r`）；另外解析失败记一条日志，别静默。
- 怎么验：单测里 `Data("a\u{2028}b\n".utf8)` 过一遍 `lines` 看出几行。

### B8｜P2｜百度：上限按字数算，官方是字节；段间空行没了
- 位置：`RESTProviders.swift:7`、`:15`（`text.count <= 6000`）、`:30`。
- 触发：2000–6000 个汉字 → 我们放行，官方说「限定为 6000 字节以内（汉字约 2000 个）」（官方 FAQ 的镜像页，原站没读到）→ 超时或出错，说明却是「请求超时，请重试」。另外返回按非空行给，`joined("\n")` 后段落之间的空行没了（没核实际返回）。
- 建议修法：按 `utf8.count` 比；空行按原文的样子补回去。
- 怎么验：真密钥发 3000 个汉字；再发两段带空行的。

### B9｜P2（隐私）｜有道查词用共享会话：追踪 Cookie 和查过的词可能留在磁盘上
- 位置：`Translate/HTTP.swift:45–47`（`URLSession.shared`），用在 `FreeProviders.swift` 的有道词典 GET 和 `Speaker.swift:141–158` 的真人发音。
- 依据：当天实测这两个地址的响应：都下发 `OUTFOX_SEARCH_USER_ID`（有效期约 30 年、值里带出口 IP），都没有禁止缓存的头。共享会话默认收 Cookie、落盘，之后每次查词都带上；查的词在网址里，若进了磁盘缓存，「清空翻译历史」清不掉。项目别处（WebDAV、链接预览、上传、表情包）都已经用不落盘的会话，只有翻译没有。
- 建议修法：`HTTP.session` 换成一个自己的 `URLSessionConfiguration.ephemeral`（不收 Cookie、不设缓存），局域网那个同。
- 怎么验：查几个单词后看 `~/Library/Caches/<bundle id>/Cache.db` 和 `~/Library/HTTPStorages/<bundle id>` 里有没有有道的条目。

### B10｜P2｜PDF 里的断词和合字
- 位置：`Clipboard/OCR.swift:519`（行尾只认 ASCII `-`）；合字 ﬁ ﬂ（U+FB01…）没有还原。
- 触发：LaTeX 出的 PDF 复制出来行尾是 U+2010 或软连字符 U+00AD → 接成 `exam‐ ple`；`ﬁnd` 查系统词典对不上词头。
- 对方：Bob #364（14 条）、#261。
- 建议修法：行尾连字符认上 U+2010、U+00AD；U+FB00–FB06 换成对应的字母。
- 怎么验：预览打开一篇 LaTeX 论文，选跨行的断词和带 fi 的词各划一次。

## C. 他们做得更好、值得考虑的

1. **取词兜底先看前台 App 的「拷贝」菜单项，再决定发不发 ⌘C**。灰的 = 没选中，马上返回（不等 0.5 秒、不响提示音）；能用就按它（不受 Dvorak 键位影响，也不会往远程桌面打字）；找不到才发 ⌘C。要的人：Easydict #111（27 条评论）、#41（15）、#83（6），Bob #282（没选中时要等 1 秒多）。我们现在：一律 ⌘C、等约半秒；读菜单的代码已经有（`AppShortcuts/MenuShortcuts.swift`，主线程外、限时），PLAN 里没有拍板不做。要留意：Chrome 第一次读整条菜单约 0.3 秒，只读「编辑」那一栏、并设短上限。
2. **划一个词时带上它所在的那句话，解释它在句子里的意思**。Easydict #787（6 条评论，还没做）。我们现在：单词出词典卡、整句能讲解（issue #35），两样没有连起来。PLAN 里没有这一项的拍板。
3. **错误卡把服务商自己的错误码一起写出来**（Easydict PR #1476）。用户截图过来就能查；A4 修好后顺手带上。

## D. 他们踩过、我们已经挡住的

| 对方 | 我们挡在哪 |
|---|---|
| Easydict #1446 里「到上限被截断」那一半 | `AIService.swift:350`、`:365` → `TranslateCoordinator.swift:675` |
| 关掉浮窗 / 换会话后半截当完成 | `TranslateCoordinator.swift:651–652` |
| 旧请求的增量把新会话的卡改回去 | `TranslateCoordinator.swift:643`（核任务编号） |
| 原文是问句、指令，模型去回答（Bob、Easydict 多条） | `Zhipu.swift:97–101` 规则放 system、原文包标签 |
| pot #1165、Easydict #1387：max_tokens / temperature 不被新模型接受 | `AIService.swift:281–288`、`:233–252` 自动换参数重发；自填的大模型不发 temperature |
| pot #1122：关不掉思考 | `AIService.swift:310–338` 按厂商分档 |
| Easydict #1479：流里缺 id、Azure 首块空 choices 解析失败 | `AIService.swift:342–351` 只取用到的键 |
| Bob #542：分块截断、中文乱码 | `HTTP.swift:88` 按整行再解码 |
| Easydict #1237：微软免登录接口 404 | `RESTProviders.swift:241–243` 已换新地址 |
| Easydict #709：DeepL 目标语言要带变体 | `RESTProviders.swift:214–222` |
| pot #860、#896、#957、#506：没取到就重翻上一次 | `App/AppDelegate+Translate.swift:141` 当输入翻译打开、写明没取到 |
| pot #507、#994、#1128：更新后授权失效 | 固定证书和 bundle id（mac-native §6） |
| 划词后别的剪贴板工具多记一条 | `Paster.swift:89–95` 还原带 TransientType；`ClipboardWatcher.swift:163–168` 期间停采集 |
| pot #589、#813：自己写剪贴板又触发复制即译 | `ClipboardWatcher.swift:205` |
| 前台 App 卡住时取词把界面拖住 | `SelectionReader.swift:43–46` 主线程外、0.5 s 超时 |
| Bob #282：输入框里没选中也等 1 秒 | `SelectionReader.swift:23–32`（副作用见 B1） |
| Bob #393、#336：中文夹英文判成英文 | `Language.swift:187–192` |
| Easydict #131、#1430：简繁当两种语言互翻 | `Language.swift:143–145`、`:219` |
| pot #1067、Easydict #1214：折叠着的服务也发请求 | `TranslateCoordinator.swift:393–395` 折叠的建成空闲卡，点开才发 |
| Easydict #1318、#1186、#1054：私有词典接口闪退 / 失效 | `WordLookup.swift:120` 只用公开接口 |
| Easydict #1369、#889、#1112：系统翻译靠快捷指令 | `FreeProviders.swift:35–47` 直接用 Translation，先查语言包 |
| Easydict #1370、PR #1482：识字语言跟着翻译源语言，认错 | `OCR.swift:248` 总是自动 |
| Easydict #1117：挑到怪声线 | `Speaker.swift:161–171` |
| Easydict PR #1395：阿拉伯文加了字距变形 | 译文没有加字距 |
| Bob #191、Easydict #61：PDF 换行 | `OCR.swift:503–526`（开关） |

## E. 以后改这一族之前，先搜这些词

- **Easydict**（tisfeng/Easydict）：`强制取词`、`AXSelectedText`、`剪贴板`、`提示音`、`Safari 取词`、`finish_reason`、`thinking`、`超时`、`Word 取词`、`系统翻译`。改取词还要看 `tisfeng/SelectedTextKit` 的提交记录和 `SelectionWorkflow.swift` 里那份按 App 的名单（它就是踩坑清单）。
- **Bob**（ripperhe/Bob）：`划词`、`剪切板`、`Parallels`、`换行`、`连字符`、`streamHandler`、`代理`、`语种识别`、`OCR 段落`、`竖排`。
- **pot-desktop**（pot-app/pot-desktop）：`划词 mac`、`读取剪切板`、`上一次`、`休眠`、`Network Error`、`</think>`、`max_tokens`、`accessibility`。
