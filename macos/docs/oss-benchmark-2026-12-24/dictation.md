# dictation（按住说话 / 转文字 / 录音）同类项目对照

> 2026-12-24 对标排查的原始报告，归档只查不改。**修法以同目录 `README.md` 为准**（这里的「最小修法」有的会误伤别处，理由在 `refute.md`）；提到的 `scratchpad/bin/…` 小脚本没进仓库。

对标：altic-dev/FluidVoice、kitlangton/Hex、Starmel/OpenSuperWhisper（下称 OSW）、cjpais/Handy。四家标题全过，正文各看了 60 条以上，关键实现读了源码。
我方代码：`仓库根目录/macos/KittyTools/`（下面路径都从这里起）。

**怎么证的**：探针在 `scratchpad/bin/dictation/`，直接编我方的 `LiveTranscriber.swift`、`Transcriber.swift`、`Transcript.swift`、`TranscriptFiles.swift`、`HoldToTalkGesture.swift`（没改动；日志、大模型那几样换成桩），喂 `say` 合成音和造出来的静音。
没开麦克风、没碰屏幕 / 剪贴板 / 偏好、没发按键。开发机 27.3。标「读代码」的没有跑过。

---

## A. 确认有的问题

### A1｜P1｜一块声音都没来就收尾，`finish()` 永远不返回（第一轮 A4 的真实根因）
- **位置**：`Transcribe/LiveTranscriber.swift:409`（`for reader in readers { await reader.value }`）；受害处 `Transcribe/HoldToTalk.swift:575`、`App/AppDelegate+Recording.swift:171-174`、`App/AppDelegate+Entry.swift:686-690`、`App/AppDelegate+Lifecycle.swift:830`。
- **触发一（按住说话）**：按住键、麦克风第一块声音还没到就松开 → 岛「正在出字…」，3 秒后缩成耳朵，60 秒兜底收掉；不粘、不说原因，识别器和那个任务一直留在内存里。蓝牙耳机切通话模式第一包要 1–2 秒（FluidVoice #592），一两个字的短句容易碰上。`startRunning` 又在主线程上等，松开事件排在它后面，设备一开好马上就关。内置麦按 0.3–0.5 秒会不会也碰上没量过。
- **触发二（边录边出字）**：两路里有一路到停为止没来过一块（例：麦克风那一路没出过声音包）→ 这次的 .md 不存。`liveFinishing` 一直不结束，于是**到退出 App 为止**：点任何文件「转文字」都没反应也没提示；后面每次录制的 .md 都排在它后面、存不上；退出时每次卡满 30 秒。
- **原因**：输入流一块都没有时，`finalizeAndFinishThroughEndOfInput()` 正常返回，但 `module.results` 不结束。
- **实测**（我方源码，`real/`）：一路没喂，15 秒没回；两路只喂麦克风，15 秒没回；对照只喂 21 ms 静音，0.09–0.16 秒就回。
- **对方**：Handy #2089，协调器注释写明同一个触发（开麦占住几百毫秒、松开排在后面，「stops with zero samples」），`actions.rs` 有 `samples.is_empty()` 单独收尾；Handy #1228（18 条评论，一直 transcribing，根因不一定相同）。
- **最小修法**：`LiveInputs.AsyncIterator.next()` 在流结束、`end == nil` 时补交 160 个零样本再返回 nil。草稿目录里打了这个补丁，四种情况全部 0.06–0.22 秒返回（`patched/`）。另给 `finish()` 加总上限（到点 `reader.cancel()`，实测这样能放行），防识别服务真卡住。
- **顺带**：这种情况别说「没听清」，说「麦克风还没准备好，再按一次」。
- **怎么验**：单测建 `LiveTranscriber`、`start`、不喂直接 `finish`，要在 2 秒内回来（要装好的语言，放进按需那组）；真机用 AirPods 快速按住半秒松开。

### A2｜P1（丢数据）｜在编辑器里往文字稿 .md 加的笔记，下次纠错 / 总结 / 翻译时整个没了（自己发现）
- **位置**：`Transcribe/Transcript.swift:222-224`（不是时间行的一律 `continue`）；`Transcribe/TranscriptAI.swift:495-503`；`Transcribe/TranscribeCenter.swift:478-486`；`Transcribe/TranscriptFiles.swift:56`。
- **三条路都丢**：
  1. 标记行留着，用户加了「补充：…」「### 我的笔记」，或把一段拆成两行 → 点总结 → 读回来只剩时间行 → 原地覆盖。
  2. 用户删了第一行 `<!-- kitty-transcript …` → `reload` 是 nil，`reloadIfChanged` 直接 return → 照样用内存里的旧稿盖掉。`url != replacing` 让「不是自己的不覆盖」对它不生效。
  3. 纠错 / 翻译要跑几分钟，这期间改的 .md 存盘前不再比修改时间（读代码）。
- **实测**（`md/`，1、2 两条）：加的 3 行再存一次剩 0 行；删标记后整篇重写的那行没了；对照不传 `replacing` 时会让到数据目录、用户的还在。
- **不是拍板**：注释写着「用户在编辑器里改的字不被旧的盖掉」，「重新转」也专门问一句（第七轮体检 E3），这几条是漏的。撤回、收下纠错、删译文走同一条路。
- **最小修法**：只改 `TranscribeCenter.write` 一处。写之前看磁盘上那份：修改时间和 `savedModified` 不同，或者解析后再编回去和原文不一样，就先把旧的移到废纸篓（或另存「… 旧.md」）再写，岛上说一声。
- **怎么验**：单测照上面 1、2 两步；真机在文本编辑里加一行笔记再点总结。

### A3｜P2｜重新打开的文字稿导出字幕，有的一闪都不闪，有的挤到错的时间（自己发现）
- **位置**：`Transcribe/Transcript.swift:107-115、163`（时间只存到秒）、`:225`（上一段结束 = 下一段开始）、`:369`（按这个时长均分）。
- **触发**：边录边出字的稿子（它总是从 .md 打开）或关窗后重新打开的稿子 → 导出 .srt / .vtt。同一秒里开始两段（开会一人一句常见），前一段时长是 0；对方插一声「嗯嗯」，前面那句长话被压进插话之前。
- **实测**（`srt/`）：10.2–18.0 秒的一句，读回来压成 10.0–12.0 秒两条；「那我们下周三再对一次进度」变成 `00:00:20,000 --> 00:00:20,000`；两个字的「嗯嗯」占了 8 秒。
- **和已写明的不是一回事**：ponytail 写的是「会差一两秒」，没说会零时长。
- **最小修法**：段后加一行看不见的精确起止（同 `kitty-original` 的写法，如 `<!-- kitty-time 20.12 23.04 -->`），老文件没有就照旧；`cues` 再保证每条至少 0.5 秒。
- **怎么验**：单测往返后查没有 `end <= start`。

### A4｜P2｜识别中途出错只记日志：按住说话说成「没听清」，会议文字稿少半截也不说（读代码）
- **位置**：`Transcribe/LiveTranscriber.swift:356-358`、`:405-410`；`Transcribe/HoldToTalk.swift:577-579`。
- **触发**：读结果的循环抛错 → 只记日志，已经显示在岛上的草稿被 `drafts = [:]` 丢掉 → 按住说话说「没听清」，用户以为是自己没说清楚。边录边出字时后半段没有字，.md 照样存成完整的样子，之后点「转文字」直接打开这半份、不重转。
- **说明**：没有真机出错记录，能确认的是「出了错没人知道」。
- **对方**：FluidVoice #1304（出错时把整段丢了，应留部分结果）；OSW #117（4 赞）、PR #132（失败没提示）。
- **最小修法**：`LiveTranscriber` 记下第一个错误。按住说话有草稿就粘草稿并说「可能不全」，没有就说出错原因；录制的 .md 不存，或岛上说「文字稿只到 mm:ss」并给「重新转」。
- **怎么验**：单测注入一个抛错的结果流。

### A5｜P2｜触控板惯性还没停时按住说话，没有任何反应（读代码）
- **位置**：`Transcribe/HoldToTalk.swift:378-394`，监听含 `.scrollWheel`，`broke(_:)` 不看 `momentumPhase`。
- **触发**：甩一下网页、手指已离开，马上按住右 ⌘ 说话 → 惯性滚动事件进来 → 当场作废，不出岛；全松开再按才行。
- **不是拍板**：V2 和 HANDTEST 30 定的是「滚轮滚一下」作废，惯性不是用户此刻的动作；全仓库另外四处都认惯性（`SelectionView+Toolbar:510`、`SelectionView+Output:483`、`PinPanel:743`、`LaunchpadPanel:92`）。
- **对方**：同类症状 Handy #2398、#1995（鼠标动作打断一段）。
- **最小修法**：`broke` 开头加 `if event.type == .scrollWheel, !event.momentumPhase.isEmpty { return }`。
- **怎么验**：真机甩一下 Safari 立刻按住。

### A6｜P2｜连说两句时，第一句的岛把第二句的实时字盖掉（读代码）
- **位置**：`Transcribe/HoldToTalk.swift:578、582-585`（第一句的 `island.show`）；`:499-501`（第二句只用 `progress(Self.listening…)`，标题对不上就不更新）。
- **触发**：第一句还在出字 / 改错字时按住说第二句 → 第一句的「正在改错字…」「没听清」换掉「正在听…」→ 第二句说完之前看不到任何字，像没在听。
- **最小修法**：有新的 `take` 且它的岛已经出着时，上一句的进行中、「没听清」不再出岛；`textChanged` 发现岛不是自己的就重新 `show`。
- **怎么验**：开着改错字连说两句。和第一轮 A6（粘反）一起修。

---

## B. 需真机确认

### B1｜可能 P2｜⌘V 没带「左 ⌘」设备位，Flutter 写的 App 粘不进去（影响全 App 的粘贴）
- **位置**：`Shell/Paster.swift:179`；同样写法 `Translate/SelectionReader.swift:79`（⌘C）、`FinderMenu/FinderKeys.swift:236、255`。
- **已核到的**：Flutter 引擎的 `FlutterEmbedderKeyResponder.synchronizeModifiers` 只按设备位认修饰键（`kModifierFlagMetaLeft = 0x8`）；进程内建一个和我们一样的事件，`modifierFlags` 是 `0x100000`，没有 `0x8`。
- **没核到的**：发出去以后系统会不会补上这一位。
- **对方**：FluidVoice #1191 → 合并 PR #1267（⌘ 加 `0x8`）。
- **修法**：`flags = [.maskCommand, CGEventFlags(rawValue: 0x8)]`。
- **怎么验**：LocalSend 或 AppFlowy 的输入框，用剪贴板面板粘一次。

### B2｜可能 P2｜选右 ⌥ / ⌃ / ⇧ 或录的组合时，第二句被第一句的 ⌘V 截断
- **位置**：看门狗 `Transcribe/HoldToTalk.swift:466-476` 读 `flagsState(.combinedSessionState)`（`Shell/HotKeyCenter.swift:1806`）；`Shell/Paster.swift:173-181` 往同一个状态表发带 ⌘ 的键。
- **为什么怀疑**：状态要是被这一下改成只有 ⌘，`stillHeld` 就当成松开，第二句提前收尾。默认的右 ⌘ 不受影响（⌘ 还在）。HANDTEST 32 只会测默认键。
- **对方**：Handy #2501（单修饰键按着时粘上一段，按下 / 松开认反）。
- **怎么验**：选右 ⌥，长句松开后马上再按住说，看第二句是不是在第一句粘出时断掉、日志有没有「没收到松开，按松开算」。

### B3｜可能 P1｜没有任何输入设备的 Mac（mini / Studio）开着麦克风录屏 + 边录边出字
- **位置**：`Screenshot/ScreenRecorder.swift:638-642`，那一路开不开只看授权，不看有没有设备；`microphoneID` 会是 nil。
- **为什么要看**：系统要是照常开录、只是麦克风没样本，就百分之百踩中 A1 触发二。系统也可能直接开录失败，那就没事。修了 A1 之后最坏只是少一路。
- **怎么验**：台式 Mac 拔掉所有输入，开着麦克风开关录 5 秒，再点「转文字」。

### B4｜P2｜蓝牙麦还没出声就说「正在听…」，头几个字丢掉
- **位置**：`Transcribe/HoldToTalk.swift:446-452`，满 0.3 秒就出岛，不看第一块声音到没到（`:756-760` 只写日志）。
- **对方**：FluidVoice #592、PR #478（声音真的开始来了才提示开始说）；OSW 有「连接中」状态；Handy #2388。
- **旁证**：合成音截掉开头 150 ms，9 句里 7 句丢了或认错开头的字（「把第三段」→「第三段」，「Send it to Bob」→「to Bob」）。
- **修法**：第一块到之前岛上写「麦克风准备中…」，到了再换「正在听…」。
- **怎么验**：HANDTEST 5 那个 N，用 AirPods 量几次。

---

## C. 他们做得更好、值得考虑的（PLAN「按住说话」「转文字」两节都 grep 过，没有拍板不做）

1. **麦克风给的全是零时说清楚**。Handy #1899 → 合并 #2486（「麦克风只送来静音」）；合盖内置麦 FluidVoice #797 / #844（7 评）、Hex #282 / #287、Handy #2653；AirPods 被 iPhone 占着 Handy #1990、#2472。我们一律「没听清，按住键说话」。样本已经过我们的手，记一个「有没有非零」就够；录音里「响过之后变成全零」（#2472）现在也不提示（`AudioRecorder` 只看「从没听到」）。
2. **作废的那段留一份能找回**。FluidVoice #1038 → 合并 #1043（11 评）、#1464（合盖丢一整段）、OSW #140、Handy #1995、#2398、PR #2195、Hex #216 / PR #217。我们说到 80 秒时碰一下鼠标就整段没了，也没提示。「作废」是 V2 拍板，不改它，只是说够几秒的作废时岛上给个「还是出字」。
3. **连着说两句之间补空格（英文）**。Hex #68（9 赞 7 评）、OSW #107 → 合并 #115、FluidVoice #466、Handy #2019。我们 `join` 只管一次之内，第二句会贴着上一句的句号。做法可以是：同一个目标、几十秒内又说一句，且两头都不是中日韩文字时，前面补一个空格。
4. **中文里的数字只有一边有空格**。实测系统给的是「今天下午 3:00我们开会」「价格是 128块」。`Transcript.clean` 里顺手补齐右边（或两边都去掉），一行正则。
5. **按 AirPods 耳机柄弹「无法控制麦克风」**。Handy #2045 / #2046。我们录音时同样可能，要做得先调研系统的静音手势接口。

**试过没用、别再提的**：把「词表」直接交给系统识别器（`AnalysisContext.contextualStrings`）。实测 `SpeechTranscriber` 带不带结果一字不差（`ctx/`，3 句），现在交给大模型改是对的。

---

## D. 他们踩过、我们已挡住的

- 第一次授权弹框时按着键（没找到对应编号）、没有麦克风 OSW #157 → 只在设置里打开开关时问，按着时不弹（`HoldToTalk.swift:80-83、719-727`）。
- 按住时长算上开麦的时间：Handy #2089 / #2097 / #2343 → 用事件时刻算（`HoldToTalkGesture.swift:149-153`）。
- 快的组合键也开麦：Handy #2660、Hex #239 → 先等 0.12 秒（`HoldToTalk.swift:46`）。
- 左右修饰键分不清：Hex #103 / #212、FluidVoice #688 / #815 → 看设备位（`HoldToTalkGesture.swift:107`）。
- 松开事件漏了一直录：FluidVoice #965、Handy #2501 → 看门狗 + 90 秒上限（`HoldToTalk.swift:456-476`）。
- 安全输入时没反应：Handy #1999、FluidVoice #1539 → 说是谁、给「帮我关掉」（`HoldToTalk.swift:711-720`）。
- 锁屏、睡眠还开着麦：FluidVoice #884 / #937 → 当场作废（`HoldToTalk.swift:302-330`）。
- 合成 ⌘V 混进按着的 ⌥⇧：Handy #2051 / #595 / #2519、FluidVoice #1212 / #1231、OSW #120 → 显式设 flags、发在会话层（`Paster.swift:178-180`）。
- 粘出一个「v」：FluidVoice #1168 / #1219 → ⌘ 写在 V 自己的事件上；虚拟机、远程桌面会成 v 是 PLAN 已接受的（OSW #141）。
- 300 ms 内连粘两次把说的话当原剪贴板放回：Handy paste_tx → 用头一次存下的（`HoldToTalk.swift:683-690`）。
- 还原时丢图片、富文本：Handy #2651 / #1231、Hex #20 → 每种表示都存（`Paster.snapshot`）。
- 还原盖掉用户刚复制的：→ 比 changeCount（`HoldToTalk.swift:699`）。
- 松开后切走了还粘：→ 只复制、岛上说（`HoldToTalk.swift:598、646-651`）；输入法组字同样（`:675-682`）。
- 取消以后还粘出来（四家都有专门的取消检查）→ `cancelTake` 不走 `deliver`，出字中关掉也查 `isRunning`。
- 静音时粘出「[BLANK_AUDIO]」、只有标点：OSW #159 / #160、Handy #2433 / #2434 → 系统识别器英文底噪实测真会出「.」，`Transcript.clean` 去掉了。
- 设备列表过期录错麦：OSW #176–#179、Hex #234 / #288 → 每次按 uniqueID 现查（`ScreenRecorder.swift:359-369`）。
- AVAudioEngine 换路由后没声 / 闪退：Hex #204 / #226 / #245、FluidVoice #634 / #640 / #644 / #665 → 不用它。
- 常开麦的橙点、耗电：Hex #137 / #209 / #246、FluidVoice #752 → 按下才开。
- 换采样率认不出：→ 实测 8k / 16k / 24k / 44.1k / 48k / 96k 都对。
- 立体声只取左声道：FluidVoice #623 / #626 → 各声道都算（`LiveTranscriber.swift:30-36`）。
- 相邻两块声音重叠让识别器整个停掉（SFSpeechErrorDomain 17，已复现）：→ `startSample` / `fill` 对齐。
- 语言名额满：→ 放一种再登记（`Transcriber.swift:93-100`）。
- 大模型改错字超时、改飞了：Handy #2155 / #2268 / #2290 / #2407 → 10 秒粘原文，改太多不收。
- 屏保、熄屏打断长录音：FluidVoice #1392 → 只有系统睡眠才停，录音时防系统闲置睡眠（`AudioRecorder.swift:533`）。
- 事件拦截残留卡死键盘：Handy #1281、OSW #232 → 只听不拦。
- 录音中闪退 m4a 打不开：已知并接受（归档 HANDTEST 第 43 条），闪退后岛上说、给路径。

---

## E. 以后改这一族前该查的关键词

- **Handy**：stuck transcribing、zero samples、tail audio、digital silence、paste_tx、secure input、single modifier、clamshell、AirPods iPhone
- **FluidVoice**：PasteDeliveryCoordinator、left Command / Flutter、stale stream format、closed lid、clipboard restore、tail recording、cancel recovery、outputTruncated
- **OpenSuperWhisper**：ClipboardUtil restore、stopTailDuration、multi-channel、bluetooth connecting、space after sentence、silent failure
- **Hex**：late frames、stopGracePeriod、super fast mode、clamshell fallback、multichannel Scarlett、space after recording、modifier only hotkey

---

## F. 对第一轮（`findings/recording.md`）的更正

- **A4（收尾没有上限）**：成立，而且有实例了，根因是「一块声音都没来」，见本报告 A1，升 P1。它写的「识别服务卡住」没有复现；喂过至少 10 ms 之后，静音、底噪、大噪声都在 0.4 秒内收尾。「真机上看不到触发条件」不对：蓝牙麦按短一点就是。退出最多等 30 秒（`AppDelegate+Lifecycle.swift:835`），不会永远退不掉。
- **A6（连说两句粘反）**：代码上成立，`HoldToTalk.swift:547` 各起各的任务、互不排队。没开改错字时第一句先开始收尾、一次 0.1–0.4 秒，很难反；开了才容易。同一处还有岛互相盖，见 A6。
- **B1（切掉最后一个字）**：机制坐实。中文 5 句，说完的那一刻再少 100 ms，2 句丢末字（「删掉吧」→「删掉」，「10点见」→「10:00」）；英文 4 句，少 200–300 ms 时 3 句丢或认错末词。我们还会丢掉在路上的那一块：`MicrophoneCapture.received(.finished)` 先摘委托、再停会话。对方：Handy 合并 #1958（停的那一块也送完）、Hex 停之前等一个回调周期（20–80 ms，`SuperFastCaptureController`）、OSW 多录 250 ms、FluidVoice PR #426。建议：松开后等一个回调周期（约 50 ms）不违背 V4「立刻关」的本意，可以直接做；等 200–300 ms 再让用户拍板。
- **B2（300 ms 放回）**：没法在这台上证，但四家全都放长了：Handy #502（94 评 9 赞，粘出旧剪贴板）、PR #2514 改 1 秒；OSW 100 ms → 1.5 秒（#153 5 赞、#129）；Hex 500 ms；FluidVoice #1267 改成等对方真的读了再等 500 ms、1 秒没人读就不放回，并用延迟 800 ms 的网页复现过粘出旧内容。值得当 A 处理。
- **B3（多声道取平均会太小声）**：**不成立**，建议撤掉。用我方 `listen` 整条路实测：4 / 8 / 18 声道里只有 1 路人声、别的路带底噪，结果和单声道只差「3:00」「3点」的写法；人声压低 60 dB 照样认得出。对方那些 issue 是他们用的识别模型或静音门槛挡掉的。
- **B4（合盖内置麦）**：这台没法合盖验；旁证很多（C 第 1 条），按「全零就说清楚」做，不用专门判断盖子。
- **B5（录屏中途换默认输入）**：代码确认：没选麦克风时 `microphoneCaptureDeviceID` 是 nil，头文件只写「用系统默认麦克风」，没写中途跟不跟；`microphoneID` 却记死开录那一刻的设备（`ScreenRecorder.swift:957-959`）。要真机验，结论不变。
- **B6（会话出错没人听）**：代码确认没有 `runtimeErrorNotification`。会话在第一块声音之前就死掉的话会走到 A1 那条卡死。
- **B7（5K 屏 H.264 Level）**：前半句坐实：系统编码器（AVAssetWriter 实测，录屏管线用的是另一个入口、没量）4096 × 2304 在 60 fps、4096 × 2560 在 30 / 60 fps 写出来都是 Level 6.0；4096 × 2304 在 30 fps 是 5.2。浏览器黑不黑屏仍要真机拖进 Chrome 看。
- **B8**：没有新证据。
