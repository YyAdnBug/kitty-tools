# 录屏 + 录音 + 转文字（按住说话、实时字幕）对标排查

> 2026-12-24 对标排查的原始报告，归档只查不改。**修法以同目录 `README.md` 为准**（这里的「最小修法」有的会误伤别处，理由在 `refute.md`）；提到的 `scratchpad/bin/…` 小脚本没进仓库。

代码基准：`仓库根目录`，下面的路径都相对 `macos/KittyTools/`。只读排查，没构建、没跑单测、没录过一次。

**覆盖**：QuickRecorder、Azayaka、macshot、Snapzy、VoiceInk 的标题全扫，正文认真看了约 60 条；Kap 扫了约 150 条标题；argmax-oss-swift 只看了筛出来的约 50 条标题（多是 WhisperKit 内部问题，和系统识别无关）。源码读了 VoiceInk 的粘贴 / 授权 / 系统识别四个文件、macshot `RecordingEngine` 的一段、Snapzy `ScreenRecordingManager` 的收尾和限尺寸部分。
**没读的**：我们的 `RecordingHUD`、`VideoTrimWindow`、`TranscriptFiles` / `TranscriptAI` / `TranscriptView` / `TranscriptDocument`，`VideoExport` 330 行以后、`InputOverlay` 250 行以后、`RecordCamera` 130 行以后。这几块没有结论，不等于没问题。

## A. 代码里能确认的

### A1｜P1｜保存到外接盘 / 网络盘时，录 5 秒就自动停
- **位置**：`Screenshot/ScreenRecorder.swift:1307-1314`（`isLowOnDisk`）；调用在 `ScreenRecorder.swift:1252`、`Screenshot/AudioRecorder.swift:565`。
- **触发**：保存目录选在非启动卷（那时临时文件也写在那个卷，`workFile` 1789-1802）→ 录屏或录音 → 第一次查磁盘（5 s）就按「磁盘剩余不到 1 GB」停掉。实际还剩多少都一样。
- **原因**：读的是 `.volumeAvailableCapacityForImportantUsageKey`，返回 0 时 `free < minimumFreeBytes` 成立。我用只读小程序在本机（27.3）核对：启动卷 / 数据卷返回真值（约 90.5 GB），其余已挂载的卷（HFS+ 磁盘映像、别的 APFS 卷、autofs）一律返回 0；`.volumeAvailableCapacityKey` 都是真值。
- **没核对的**：本机当时没插 U 盘、没挂 SMB，exFAT / SMB 是按同样结果推的。
- **对方**：macshot `RecordingEngine.swift` 的磁盘监视用普通键，阈值 256 MB。我们自己的 `App/Updater.swift:728`、`App/AppDelegate+ShotText.swift:421` 用的也是普通键，只有这一处不同。
- **最小修法**：两个键都读，取大的那个；抽成收两个数的纯函数配一条单测。
- **怎么验**：保存目录设到 U 盘或一个 5 GB 的磁盘映像，录屏、录音各录 10 秒以上。

### A2｜P1（跨功能）｜27.3 只给了「选取 App」的部分授权时，我们以为有授权，字悄悄没了
- **位置**：`Shell/Permissions.swift:90` `isAccessibilityTrusted { AXIsProcessTrusted() }`；后果在 `Transcribe/HoldToTalk.swift:690-701`。
- **触发**：27.3 的「系统与App保护覆盖」里给 Kitty 选了「选取 App」而不是「覆盖系统保护」→ 按住说话 → `pasteToFrontmost()` 返回 true、合成的 ⌘V 被系统丢掉、300 ms 后原剪贴板放回 → 屏幕上什么也没有，也没有提示（字只在剪贴板历史里）。同一个判断还管着剪贴板粘贴、显示按键、片段展开和各处事件拦截。
- **依据分两半**：我们只查 `AXIsProcessTrusted()`、全仓库没处理部分授权——代码确认。「部分授权时它仍返回 true、合成键被丢」来自 VoiceInk #1089 的报告和已合并的 PR #1096，**我没在本机切授权复现**；只读核对到 27.3 的 HIServices 确实导出了 `kAXTrustedCheckOptionTargetBundleIdentifier` 和代表全部 App 的 `"*"`，系统设置扩展的文案里也有这两档。
- **对方修法**：27.3 起用 `AXIsProcessTrustedWithOptions(["AXTrustedCheckOptionTargetBundleIdentifier": "*"])` 查「对全部 App」，分成没有 / 部分 / 完整三态，部分时单独写一句怎么改。
- **最小修法**：`isAccessibilityTrusted` 在 27.3 起改查全部 App；部分授权时提示「只给了选中的 App，请选『覆盖系统保护』」。
- **怎么验**：27.3 上给 Dev 版只选一两个 App，试按住说话、剪贴板粘贴、显示按键。

### A3｜P2｜框选的像素宽或高是奇数时，整段录屏发糊
- **位置**：`Screenshot/ScreenRecorder.swift:2039`（输出取偶）对 `:938`（`sourceRect = source` 没跟着取偶）；`RegionSelector.captureRect` 344-360 只对齐到整像素。
- **触发**：1x 外接屏上框 801 px 宽，或单击录一扇奇数尺寸的窗口 → 801 px 的源缩进 800 px 的画布 → 每一帧都被重新采样，字边发虚。
- **对方**：macshot PR #536（还没合并）量到同一画面 22.5 dB，源取偶后 56.3 dB。我们这边的画质没实录量过。
- **最小修法**：没有因为超过最大边长或「标准」清晰度而缩小时，在录屏这边把 `source` 的右边、下边裁到偶数像素（左上角不动），输出尺寸跟着它算。别改 `captureRect`，长截图也用它。
- **怎么验**：1x 屏框奇数宽的一段文字录 3 秒，抽一帧和截图逐像素比。

### A4｜P2（真碰上是 P1）｜等识别收尾没有上限，会一直「正在出字…」
- **位置**：`Transcribe/HoldToTalk.swift:559、575`；`Transcribe/LiveTranscriber.swift:399-409`；`App/AppDelegate+Recording.swift` 的 `liveFinishing` 排在上一次后面等。
- **触发**：系统识别服务卡住 → `finalizeAndFinishThroughEndOfInput()` 或读结果的循环不返回 → 岛停在进行中、那句话拿不到；边录边转的文字稿不存，后面几次录制的收尾也跟着排队。同函数里改错字那一步有 15 s 上限，这两步没有。
- **对方**：VoiceInk #338（10 条评论）、#321、#1054；PR #681 给系统识别加了 max(20 s, 时长 × 4 + 10 s) 的上限，到点取消。Snapzy PR #935 同样给收尾设限。
- **说明**：我们没有卡住的实例记录，能确认的只是「没有上限」。
- **最小修法**：到点调 `analyzer.cancelAndFinishNow()`，把已定稿的加当前草稿照常交出去，提示「可能不全」。
- **怎么验**：注入一个不返回的收尾做单测；真机上看不到触发条件。

### A5｜P2｜停止或暂停的那一下合盖，醒来误报「文件没有按时写完」
- **位置**：`Screenshot/ScreenRecorder.swift:1093`（写完超时）、`:823`（开始超时）。
- **触发**：点停止 / 暂停后马上合盖 → 睡过去的时间算进 10 s → 醒来超时和 `.finished` 抢先后。暂停时抢输了整次录制就结束，和「暂停中睡眠回来接着录」的拍板相反。
- **原因**：`Task.sleep(for:)` 默认用 continuous clock，睡眠也走。同样的问题在录音那边已经修过并写了注释：`MicrophoneCapture.swift:206`、`AudioRecorder.swift:394` 都是 `clock: .suspending`。
- **后果不重**：文件都留着，错的是结果提示和被结束的会话。
- **最小修法**：这两处补 `clock: .suspending`。
- **怎么验**：点暂停立刻合盖，半分钟后打开，看还能不能继续。对方同类：QuickRecorder #122。

### A6｜P2｜开着「说完让大模型改错字」时，连说两句可能粘反
- **位置**：`Transcribe/HoldToTalk.swift:547`，每次松开各起一个 `Task { await deliver(...) }`，互不排队。
- **触发**：说完长的一句马上说短的一句 → 第一句改错字最多要 10 s、第二句先回来 → 先粘第二句。HANDTEST 按住说话第 32 条只测了没开改错字的连说。
- **对方**：VoiceInk PR #1009 让每次粘贴排在上一次粘贴和放回剪贴板之后。它治的是互相踩剪贴板；先说先粘还得由我们自己保证。
- **最小修法**：识别、改错字照旧并行，只让粘贴那一步等上一句的 `deliver` 结束。
- **怎么验**：开改错字，连着说一长一短。

## B. 需真机确认

### B1｜最后一个字被切掉（要用户拍板，和 PLAN V4 有出入）
- **位置**：`Transcribe/HoldToTalk.swift:546`，松开那一刻就关麦。
- **为什么怀疑**：VoiceInk #1025 统计 783 次里 351 次（45%）松开时还在出声，建议松开后再听 300 ms、作废时不等。PLAN V4 定的是「松开 / 作废立刻关」，所以这不是漏做，是建议重看。
- **怎么验**：正常语速边说完边松，20 句，数句末缺字的。缺得多就改成松开后再听 200–300 ms，作废仍立刻关。

### B2｜剪贴板 300 ms 后就放回，慢的 App 粘到旧内容
- **位置**：`Transcribe/HoldToTalk.swift:696`；片段展开同一个数。
- **为什么怀疑**：VoiceInk 默认等 2 s，PR #1100 改成等对方真的读了再放回。我们的 300 ms 只在快的 App 上测过。
- **怎么验**：远程桌面里、CPU 吃满时的 Electron 编辑器里各说 10 句，看有没有粘出旧剪贴板。

### B3｜多声道声卡只有一路接了麦，听写声音太小
- **位置**：`Transcribe/LiveTranscriber.swift:30-36`，各声道取平均；8 路里 1 路有声就只剩 1/8。
- **对方**：VoiceInk PR #1013、QuickRecorder #133、Snapzy #918。
- **怎么验**：多路声卡（或虚拟多声道设备）只给一路说话，看是不是「没听清」。成立的话改成取最响的那一路。

### B4｜合盖外接屏、输入还是内置麦时，只会说「没听清」
- **位置**：`Screenshot/ScreenRecorder.swift:359-369` 选麦克风时不看盖子。
- **对方**：VoiceInk #142（6 条评论）、#566、PR #871。
- **怎么验**：合盖接外屏、不接别的麦，按住说话，看声音是不是全零。

### B5｜录屏中途系统默认输入换了（接上 AirPods），没指定麦克风时跟不跟
- **位置**：`Screenshot/ScreenRecorder.swift:957-960`，`microphoneID` 在开流时定死；不知道系统的流会不会自己跟过去。跟了的话，旧设备拔掉会误报断开；不跟的话后半段可能没声。
- **对方**：QuickRecorder #100、#118、#134，VoiceInk #766。
- **怎么验**：用默认输入开录，中途连 AirPods，再关掉，听回放和看提示。

### B6｜音频会话运行中出错没人听
- **位置**：`Screenshot/MicrophoneCapture.swift` 没有监听 `AVCaptureSession.runtimeErrorNotification`，`RecordCamera.swift:183` 有。按住说话时会话死了只会表现为没字；开不起来只说「麦克风打不开」，不指向 coreaudiod。
- **对方**：VoiceInk #1018 / PR #1020、#1086。
- **怎么验**：这个监听可以直接补；要看实际表现得在录音中重启 coreaudiod（会断全机声音，先问用户）。

### B7｜5K / 6K 屏整屏录出来的 H.264 在浏览器里可能黑屏
- **位置**：`Screenshot/ScreenRecorder.swift:162`、`2028-2041` 只限边长 4096，没限宏块数。
- **为什么怀疑**：Snapzy PR #601 实测：H.264 Level 超过 5.2（每帧 36,864 个宏块、每秒 2,073,600 个）时浏览器只有声音。按这个算，4096 × 2304 在 30 fps 刚好压线，60 fps 就超；4096 × 2560（16:10）在 30 fps 也超。MacBook 自带屏都没超。
- **没核对的**：系统录制输出实际写的 Level。
- **怎么验**：「看起来像 2560 × 1440」的外接屏整屏 60 fps 录 5 秒，`ffprobe` 看 level，再拖进 Chrome。

### B8｜几小时的长录制，10 秒写不完文件
- **位置**：`Screenshot/ScreenRecorder.swift:1088-1098`、`799`。到点就挪文件，同卷改名没事，但会报没写完，暂停过的还要接着拼段。
- **对方**：QuickRecorder #265（录 4 小时只剩 2 分钟）、#104、#111 都是长录制不完整，没写明根因，不能当成同一个问题；Snapzy 的收尾上限按文件大小放宽。
- **怎么验**：录 2–4 小时，看停止到「已保存」用了多久、时长对不对。

## C. 他们做得更好、值得考虑的

1. **粘贴等对方读了再放回剪贴板，没人读就把字留在剪贴板并说一声**（VoiceInk PR #1100，相关 #435、#1088、#159）。我们固定 300 ms，粘没粘上不知道。`Paster.write(promising:)` 已经有现成的承诺写法，能同时解决 B2 和 A2 的「悄悄没了」。这一族里最值得做的一条。
2. **按住说话时压低或静音系统声音**（VoiceInk 早有静音开关，#460、#979 是在修它的恢复时机；#683、PR #1125 要的是压低而不是全静音）。我们不动音量，外放时会串进麦克风。
3. **按满 90 s 时照常出字**。我们现在整段作废，这是 PLAN 独立评审定的，要改得重新拍板。
4. **粘贴认键盘布局，或改用菜单里的「粘贴」**（VoiceInk #552、#597 / PR #541、#1000）。`Shell/Paster.swift:172` 的 `ponytail:` 已写明 Dvorak 会错。
5. **原始录屏的 MP4 把索引放前面**（macshot #452），传到网页上能边下边播。我们只有压缩那条路设了（`VideoExport.swift:205`），原片和修剪没有。要多写一遍文件，建议只加在修剪和压缩上。

## D. 他们踩过、我们已经挡住的（回归清单）

行号带「约」的是读代码时记的，用前核一下。没写文件名的都是 `Screenshot/ScreenRecorder.swift`。

**QuickRecorder**
- #122 睡眠 / 锁屏中断 → `observeInterruptions` 1317（A5 的时钟除外）
- #155 #216 #235 保存目录、重名 → `savedURL` / `workFile` 1789
- #51 麦克风 / 系统声音配置 → `configure` 约 2065
- #74 #219 暂停后时间轴 → 分段停流 + `RecordingJoin.layout`
- #198 #184 大屏超编码上限 → `Codec.maxSide` 162、`outputSize` 2028
- #78 色彩 → sRGB 约 942；#10 缩放 → `pointPixelScale` 935
- #179 磁盘满 → `isLowOnDisk` 1307（A1 除外）
- #287 60 fps 没限住 → `minimumFrameInterval` 939
- #295 #281 macOS 27 菜单栏点不动 → 自己的 NSStatusItem 按钮（`makeStopItem`）
- #222 #290 系统停流、无提示停录 → `.stopped` 事件照样存并提示

**Azayaka**
- #30 色彩 → 942；#10 菜单开着 → `watchMenus` 1344
- #45 写入异常丢整个文件 → 用系统录制输出；`RecordingJoin` 逐步查返回值

**macshot**
- #367 开录超时后流泄漏 → 超时走 `stopCapture` 约 770
- #444 #453 #456 自己写 MP4 的问题 → 用系统录制输出
- #448 #449 #450 声音时间刻度 → `RecordingJoin` 按源采样率重编
- #326 #327 蓝牙 16 kHz → `LiveAudio.resample` 逐块读格式
- #295 #296 GIF 崩溃 → `VideoExport` 逐帧色表、最长 60 s；#340 GIF 速度 → 按时间取帧
- 录着时闲置睡眠 → `beginActivity` 约 1172

**Snapzy**
- #322 #401 暂停后音画错位 → 停流再拼段
- #126 临时文件没清 → 路径记进偏好，下次启动找回或删
- #919 超过 2 声道崩溃 → 直接读 ASBD；`RecordingJoin` 拒拼、各段分开存
- #935 写坏的段 → `finalize` 约 1637 放不了的单独留

**VoiceInk**
- #1024 连着听写丢剪贴板 → `HoldToTalk.swift:684-689`
- #1016 丢了松开事件 → 看门狗 `HoldToTalk.swift` 454-476
- #1117 空内容照粘 → `HoldToTalk.swift:577`
- #944 听写中锁屏 / 睡眠 → `watchInterruptions` 约 302
- #955 #956 #997 #903 采样率变了还用旧设备 → 每次新建会话
- #95 粘到错的 App → `HoldToTalk.swift:598`
- #837 语言没下载 → `TranscribeCenter.installLanguage`；#681 语言名额满 → `Transcriber.install`
- #996 开头几个字丢 → 已知代价，日志记「按下到第一块声音」

## E. 以后改这一族前先搜这些词

- **QuickRecorder**：自动停止、麦克风、无声、不同步、暂停、macOS 27、打不开、menu bar、AirPods、HEVC
- **Azayaka**：writer、AirPods、black bars、menus、color、microphone、sleep
- **macshot**：recording、audio encoding、timescale、blurry、odd、GIF、mic、pause、fast start
- **Snapzy**：recording、pause sync、finalization、multi-channel、temp file、microphone、max resolution、macroblock
- **VoiceInk**：paste、clipboard、Transcribing、last word、Accessibility 27.3、coreaudiod、Bluetooth、clamshell、push-to-talk、Dvorak
- **argmax-oss-swift**：AudioStreamTranscriber、memory、input device、resample、hang、download
- **Kap**：unable to stop、crash、gain、audio、microphone、export
