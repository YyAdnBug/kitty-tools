# kitty-tools 原生 macOS 分支迁移方案（Phase 1：剪贴板历史 + 翻译）

> 2026-10-28（第三轮体检第 7 批）：再归档一次——§10 各块的批次记录、实测、评审、「做的时候定的」和 §12 里 2026-10-22 及更早的进度原样挪到 `docs/archive/PLAN-batches-2026-10.md`，原位置留一行去处；AGENTS.md「项目概述」原来的长段挪进 §12 末尾。
> 2026-10-03（第二轮体检第 8 批）：本文只留仍有效的部分——§2 技术栈白名单、§4 架构与文件表、§8 打包、§10 约束 / 已拍板决定的结论 / 不做清单、§11 实现原则与语言规则、§12 现状与下一步。迁移期历史（开头的基线、§0 §1 §3 §5–§7 §9、两个附录）和已完成批次的实现记录（§10 原文、§11½、§12 的进度记录）原样挪到 `docs/archive/`，手测清单挪到 `HANDTEST.md`（条目和编号不变）。挪走的章节在原位置留着标题和去处，「PLAN §N…」这类旧引用按编号照样找得到。
> 2026-09-27：Tauri 快照已从本分支删除，下文的 `src/`、`src-tauri/` 路径指 master `ee615b3` 上的文件。
> 2026-09-26 起：本文是迁移期的历史方案。原生版不再参考 Tauri：§5 的「照搬 / 一致」只代表当时的实现；行为、界面、默认值、文案以各 mac-* 规则、Whisker 和对标产品为准。旧版导入（§6）已删除，强调色改为品牌粉（D13 作废）。

开头的「基线」（2026-09-24 的 master、Tauri 版、开发机、本机旧配置）和「一句话方案」已归档到 `docs/archive/PLAN-migration.md`。

---

## 0. 需要你拍板的决策点

已归档到 `docs/archive/PLAN-migration.md` §0（D1–D15 全表：推荐、理由、备选）。仍有效的结论：D5 Bundle ID 以后不再改；D7 长期不公证，只走路径 B（§8.3）；D8 应用内更新（`App/Updater.swift`，读本仓库的 latest release）；D10 只支持 Apple 芯片（2026-11-16 放宽：Intel 能编、能出包，见 §10「Intel 编译」）；D15 不设「默认服务」，翻译历史和自动复制取列表里第一个启用的服务。

---

## 1. 分支与仓库布局

已归档到 `docs/archive/PLAN-migration.md` §1（建 worktree、`.gitignore` 放行规则的由来）。现状：分支 `main`，开发区 `macos/`，目录见 AGENTS.md「目录结构」。

---

## 2. Apple 官方技术栈

| 框架 / API | 最低 macOS | 用途 |
|---|---|---|
| Swift 6.2，Swift 6 语言模式；`SWIFT_DEFAULT_ACTOR_ISOLATION=MainActor`、`SWIFT_APPROACHABLE_CONCURRENCY=YES`（写在 xcconfig，M0 用 `-showBuildSettings` 验证生效） | 工具链 | 严格并发检查，默认跑在主线程 |
| SwiftUI：`App`、`MenuBarExtra(.menu)`、`Form`、`ContentUnavailableView` | 13 / 14 | 菜单栏和全部视图 |
| Observation `@Observable` | 14 | store 和 view model |
| AppKit：`NSPanel`、`NSHostingView`、`NSWindow` + `NSHostingController`（设置窗装 SwiftUI `NavigationSplitView`）、`NSStatusItem`（菜单栏图标与菜单）、`NSTextField`/`NSTextView`、`NSEvent` 监听、`NSWorkspace`、`NSRunningApplication` | 10.x | 不激活前台的浮层、设置窗、兼容输入法的输入框、来源 App、单实例检查 |
| CoreText（`CTFontCreateWithName`、`CTFontGetBoundingRectsForGlyphs`、`CTFontGetAdvancesForGlyphs`） | 10.x | 便签正文里的任务方框：按 ☐ 量前进宽，让五种方框字一样宽（2026-10-13 第 5 批起，`Notes/NoteStyles.swift`；2026-10-18 起方框自己画，只用它占宽度） |
| Carbon HIToolbox `RegisterEventHotKey`；`TISCopyCurrentKeyboardLayoutInputSource` + `UCKeyTranslate` | 10.0（26.2 SDK 中未废弃） | 全局热键；录制快捷键时显示键名 |
| 安全输入挡快捷键（issue #27，2026-11-16 起，只在 `Shell/HotKeyCenter.swift`）：Carbon `IsSecureEventInputEnabled`；是哪个 App：CoreGraphics `CGSessionCopyCurrentDictionary` 和 IOKit `IORegistryGetRootEntry` / `IORegistryEntryCreateCFProperty`（根上的 `IOConsoleUsers`）各读一份 `kCGSSessionSecureInputPID`，认 IORegistry 那份、两份对不上写「多半是」（2026-12-11；PR #82 曾要求两份对上）；「帮我关掉」用辅助功能把浏览器 / 1Password 8 / Bitwarden 的网页设成焦点（`Shell/SecureInputRelease.swift`） | 10.x / 12（`kIOMainPortDefault`） | 主界面、菜单栏小锁说安全输入开着、是哪个 App 和怎么关；挡着时挂「加 ⌃」的备用键 |
| ApplicationServices：`AXIsProcessTrustedWithOptions`、`AXUIElement`、`AXUIElementSetMessagingTimeout`、`AXObserver` | 10.x | 辅助功能授权、读取选中文本；程序坞预览（第九族，2026-10-22）听程序坞图标列表的选中变化、读别的 App 的 `kAXWindows`、还原 / 抬起 / 按关闭钮 |
| CoreGraphics `CGEvent` | 10.x | 模拟 ⌘V / ⌘C；长截图自动滚动发像素级滚轮事件（`CGWarpMouseCursorPosition` 先把光标挪进选区） |
| CoreGraphics `CGEvent.tapCreate`（会话层、会吞事件的事件拦截）、`CGShieldingWindowLevel`、`CGSessionCopyCurrentDictionary` | 10.4 | 状态屏（2026-10-10，§10「状态屏」）：拦住键盘鼠标和媒体键（只要辅助功能授权，实测）、全屏面板的层级、解锁通知没到时的兜底；事件拦截只许在 `StatusScreen/InputBlock.swift` |
| `NSPasteboard`（`changeCount`、`accessBehavior`） | 10.0 / 15.4 | 剪贴板采集、剪贴板隐私状态 |
| Core Image `CIImage.applyingGaussianBlur`、`CIContext` | 10.4 | 启动台的壁纸模糊；截图打码的「模糊」（缩小后的小图上做高斯，2026-11-12） |
| ImageIO + UniformTypeIdentifiers | 10.x / 11 | PNG 编码、读取尺寸、按需生成缩略图；录屏转 GIF（`CGImageDestination` 逐帧写 GIF，录屏录音第 7 批 `Screenshot/VideoExport.swift`）；状态屏的动画表情：读 HEICS（HEVC 图像序列，带透明通道）的每一帧和时长，转换脚本用它把动画 PNG 写成 HEICS（2026-10-10） |
| QuickLookThumbnailing `QLThumbnailGenerator` | 10.15 | 剪贴板检查器里文件的真实缩略图（PDF 首页、图片、视频帧） |
| QuickLookUI `QLPreviewView` | 10.6 | 剪贴板 ⌘Y 放大预览里的文件（嵌在自己的浮层里；不用 `QLPreviewPanel`，见 D3） |
| VisionKit `ImageAnalyzer`、`ImageAnalysisOverlayView`（系统的实况文本） | 13 / 14（`selectedRanges`、`text`） | 钉图上直接选字（2026-11-17，§10「截图提示、放大镜开关和钉图选字」）、截图框选里的在图上选字（2026-12-16，`Screenshot/SelectionView+PickText.swift`）：识别在系统服务 `mediaanalysisd` 里跑（本进程只多十来 MB），选区、跨行、双击选词用系统那一套；选字在 `Screenshot/PinPanel.swift`；识别器在 `Screenshot/LiveText.swift`，拷贝图中文字也用它（PR #45：「接起来」开着、或 Vision 还没准备好时） |
| Vision `RecognizeTextRequest` | 15.0 | 剪贴板图片 OCR、截图翻译识字；空闲时放掉识字模型（设置里能关，PR #39）用它的私有 `VNSession.globalSession.releaseCachedResources`（2026-10-07 用户同意，接口不在就不放，mac-clipboard §1） |
| ScreenCaptureKit `SCShareableContent` + `SCScreenshotManager` | 14.0 | 截图翻译的冻结帧（逐屏截图）；长截图用 `SCStreamConfiguration.sourceRect`（12.3+）反复截选区 |
| NaturalLanguage `NLLanguageRecognizer` | 10.14 | 语种检测（替代 Lingua，能识别繁体） |
| ScreenCaptureKit `SCStream` + `SCRecordingOutput`；AVFoundation `AVAudioRecorder`、`AVCaptureDevice`（麦克风授权与设备）、`AVURLAsset` / `AVAssetImageGenerator` / `AVAssetExportSession` / `AVMutableComposition`；Synchronization `Mutex` | 15.0 | 录屏与录音（2026-09-30 立项，PLAN §10「录屏与录音」）：系统录制管线直接写文件、录音、闪退恢复读文件、最后一帧、音轨导出；录制委托的可变状态（`Mutex` 翻译服务已在用）。第 1 批起在用：`SCStream` + `SCRecordingOutput`（`Screenshot/ScreenRecorder.swift` 录屏）、`AVURLAsset`（启动时读上次闪退留下的文件 `isPlayable`）；第 3 批起 `AVAssetImageGenerator`（停止后取最后一帧，飞入和视频卡用）；第 4 批起 `AVCaptureDevice`（麦克风授权、默认输入的设备名 / 蓝牙、断开通知）；第 5 批起 `AVAudioRecorder`（`Screenshot/AudioRecorder.swift` 录音：m4a、暂停续写、`updateMeters` / `averagePower` 电平，主线程直接用、不挂委托；第七轮体检 N8 换成 `AVCaptureSession` + `AVCaptureAudioFileOutput`（`Screenshot/MicrophoneCapture.swift`，能选麦克风），要边录边转时同一个会话另挂 `AVCaptureAudioDataOutput`）；第 6 批起 `AVMutableComposition` + `AVAssetExportSession`（录系统声音：录屏管线的 mp4 只取音轨无损导出成 m4a，`ScreenRecorder.extractAudio`）和 `CMSampleBuffer` 的格式描述 / 数据块（样本回调里读 Float32 声音样本算电平）；第 7 批 `AVAssetImageGenerator` 还用来逐帧取 GIF 的帧（`VideoExport`） |
| AVFoundation `AVSpeechSynthesizer` | 10.14 | 朗读 |
| AVKit `AVPlayerView`（`beginTrimming`、`canBeginTrimming`）+ AVFoundation `AVAssetExportSession`（`AVAssetExportPresetPassthrough`、`timeRange`） | 10.9 | 录屏在 App 里修剪首尾（2026-12-08，第七轮体检 N5，`Screenshot/VideoTrimWindow.swift`）：系统自带的修剪条选留下的一段，原样拷贝导出成「… 修剪版」 |
| Foundation `URLSession.bytes(for:)`、`AttributedString(markdown:)` | 12 | SSE 流式输出、结果卡片的 Markdown（逐行认块级 + 行内） |
| CryptoKit：`Insecure.MD5`、`SHA256`、`AES.GCM` | 10.15 | 百度 / 有道签名、图片去重 hash；设置导出里加密翻译服务的密钥（2026-10-07，`Storage/SettingsArchive.swift`）；便签同步的内容哈希和冲突另存那条的编号（2026-10-22，`Notes/NoteSync.swift`） |
| Darwin `gethostuuid` | 10.5 | 便签同步认「这台 Mac」：电脑编号跟着库走，硬件编号对不上（库被搬到了另一台）就换新的（2026-10-22，`NoteStore.hostID`） |
| CommonCrypto `CCKeyDerivationPBKDF` | 10.7 | 设置导出：按用户设的密码算加密密钥（PBKDF2-HMAC-SHA256；CryptoKit 没有按密码算密钥的函数） |
| Security `SecItem*` | — | API Key 存钥匙串 |
| Foundation `URLSession.download`、`Process`（调系统的 `/usr/bin/ditto`、`/usr/bin/codesign`、`/bin/chmod`；启动器 kill / port 列进程的 `/bin/ps`、`/usr/sbin/lsof`；浏览历史 / Firefox 书签的 `/usr/bin/sqlite3 -readonly -json -init /dev/null`；共用 `Shell/Subprocess.swift`，要的输出写临时文件） | — | 应用内更新：下载更新包、解包、验签（D8）；kill 列后台进程和监听端口（体检 D12）、port 列在监听的端口和进程的工作目录（2026-10-08）；导出各家浏览器的浏览历史和 Firefox 书签（体检 D8、第 12 批） |
| 启动台触控板捏合（第八族，2026-10-18）：运行时 `dlopen` / `dlsym` 系统私有 `MultitouchSupport.framework`（不链接、不写进工程设置；找不到符号 / 设备就退回，别的入口照常），只用 `MTDeviceCreateList` / `MTRegisterContactFrameCallback` / `MTUnregisterContactFrameCallback` / `MTDeviceStart` / `MTDeviceStop` / `MTDeviceGetSensorSurfaceDimensions`（没有就不按尺寸筛），插拔听 IOKit 的 `AppleMultitouchDevice` 服务通知（2026-11-28 起在 `Shell/Touchpad.swift`）；触控板手势边缘滑动的「强劲」触感另取 `MTDeviceGetDeviceID` / `MTActuatorCreateFromDeviceID` / `MTActuatorOpen` / `MTActuatorClose` / `MTActuatorActuate`（2026-11-30，用户同意；缺一个就退回系统的触感）；**不是依赖**，跑起来才加载 | 10.x | 触控板捏合打开 / 收起启动台；触控板手势的强触感 |
| 程序坞预览（第九族，2026-10-22，§10「程序坞预览」）：运行时 `dlopen` / `dlsym` 系统私有 `SkyLight.framework` 的 `_SLPSSetFrontProcessWithOptions` / `SLPSPostEventRecordTo`、CoreGraphics 没公开的 `CGSMainConnectionID` / `CGSHWCaptureWindowList` / `CGSCopySpacesForWindows`、ApplicationServices 的 `_AXUIElementGetWindow` 和已废弃的 `GetProcessForPID`、SkyLight 的 `CGSSetSymbolicHotKeyEnabled`（窗口切换器换掉系统 ⌘Tab，2026-12-14）、CoreGraphics 的 `CGSSetConnectionProperty`（钉图边上换光标，2026-12-25）、`CGSCopyManagedDisplaySpaces`（认全屏，2026-12-28，issue #120）（不链接、不写进工程设置；取不到就退回公开做法，全在 `DockPreview/WindowServer.swift`）；**不是依赖**，跑起来才加载 | 10.x | 窗口编号、截别的桌面上的窗口、查窗口在哪个桌面、按编号切窗口并当 key |
| 睡眠关蓝牙（插件，2026-11-17，§10「睡眠关蓝牙」，只在 `BluetoothSnooze/BluetoothSnooze.swift`）：运行时 `dlopen` / `dlsym` 系统私有 `IOBluetooth.framework` 的 `IOBluetoothPreferenceGetControllerPowerState` / `IOBluetoothPreferenceSetControllerPowerState`（Bluesnooze、blueutil 用的同一对；不链接，取不到就没有这个插件）；公开的 IOBluetooth `IOBluetoothDevice.pairedDevices()` / `isConnected()` / `openConnection(_:)`（醒来把睡前连着的设备连回来，2026-12-17 C2；要先有蓝牙授权）；CoreBluetooth `CBManager.authorization`、`CBCentralManager`（只为看 / 弹蓝牙授权，不扫设备）；IOKit `IORegistryEntryCreateCFProperty`（IOPMrootDomain 的 `AppleClamshellState`）；CoreGraphics `CGGetOnlineDisplayList` / `CGDisplayIsBuiltin` | 10.x / 10.15 / 10.x / 10.x | 睡眠时关蓝牙、醒来打开；有没有盖子、合没合、接没接外接显示器 |
| FinderSync：`FIFinderSync`、`FIFinderSyncController`（访达扩展 target `KittyToolsFinder`；App 里只用 `isExtensionEnabled` / `showExtensionManagementInterface()`） | 10.10 / 10.14 | 访达右键（第十一族，2026-11-08，§10「访达右键」）：访达右键菜单第一层的「新建文件」「拷贝路径」「在“X”中打开」 |
| 启动器「ip」（2026-10-28）：Darwin `getifaddrs`；SystemConfiguration `SCDynamicStoreCopyValue`（`State:/Network/Global/IPv4` 的 PrimaryInterface）、`SCNetworkInterfaceCopyAll` / `SCNetworkInterfaceGetLocalizedDisplayName`；`URLSession` 问两家外网地址查询服务（`myip.ipip.net/s`、`api.ipify.org`，只在输了 ip 停 0.3 s 后问） | 10.x | 本机的局域网 / 内网地址和网卡名，外网地址（开着代理时国内、国外看到的常不一样，两家都问） |
| 启动器系统命令（D2，2026-09-27）：`Process` 调 `/usr/bin/pmset`（睡眠、关闭显示器）和 `/usr/bin/osascript`（访达清倒废纸篓、loginwindow 的退出登录 / 重新启动 / 关机 Apple Event、`set volume`）；`NSRunningApplication` 的 `terminate` / `forceTerminate` / `hide`；`FileManager.unmountVolume`；`dlopen` / `dlsym` 系统私有 `login.framework` 的 `SACLockScreenImmediate`（锁屏，用户拍板的私有 API，找不到退回 `CGEvent` 模拟 ⌃⌘Q）；entitlement `com.apple.security.automation.apple-events` + `NSAppleEventsUsageDescription`；`kill(2)` 给 kill 列的进程发 SIGTERM / SIGKILL（体检 D12） | 10.x | 锁屏、睡眠、屏保、废纸篓、退出登录 / 重启 / 关机、退出 / 隐藏 / 强制退出 App、推出磁盘、音量、结束进程 |
| 系统 libsqlite3（`import SQLite3`；本机 3.43.2，带 FTS5） | — | 剪贴板历史和翻译历史 |
| ServiceManagement `SMAppService.mainApp` | 13 | 开机自启 |
| 正在播放（2026-11-13，§10「刘海岛扩展」第 2 期）：**私有框架** MediaRemote（`MRMediaRemoteGetNowPlayingInfo` / `…Client` / `…ApplicationIsPlaying` / `…RegisterForNowPlayingNotifications` / `…SendCommand`、`MRNowPlayingClientGet*`、`MRMediaRemoteCommandInfoGet*`、私有类 `MRNowPlayingRequest`），`dlopen` / `dlsym`，只在 XPC 服务 `KittyToolsNowPlaying/MediaRemote.swift`；App 这边 `NSXPCConnection`（`Shell/NowPlaying.swift`）；单测的实机自检另用公开的 `MPNowPlayingInfoCenter` / `MPRemoteCommandCenter` 把测试宿主挂成正在播放 | — / 10.8 / 10.12.2 | 刘海岛上的封面、歌名、进度、播放控制；mediaremoted 只把别的 App 的播放信息给 bundle id 以 `com.apple.` 开头的进程（15.4 起），所以服务的 bundle id 是 `com.apple.kittytools.nowplaying`（mac-native §2）；读不到时 Music / Spotify 退回 AppleScript（第 2-3 批） |
| 刘海岛的音量 / 亮度提示（2026-11-14，§10「刘海岛完善」D2）：CoreGraphics `CGEvent.tapCreate`（只在 `Shell/MediaKeys.swift`，第二处事件拦截）；**私有框架** DisplayServices `DisplayServicesGetBrightness` / `SetBrightness` / `CanChangeBrightness`（`dlopen` / `dlsym`，只在 `Shell/DisplayBrightness.swift`）；CoreAudio `kAudioDevicePropertyMute`（`Shell/OutputVolume.swift`） | 10.4 / 私有 / 10.x | 吞掉音量 ±、静音、亮度 ± 五个键自己调、在岛上画一行；要「辅助功能」授权，开关开着才建拦截 |
| 刘海岛的下一个日程（2026-11-14，§10「刘海岛完善」D3，只在 `Shell/NextEvent.swift`）：EventKit `EKEventStore`（`requestFullAccessToEvents`、`predicateForEvents`、`events(matching:)`、`EKEventStoreChanged`） | 14 | 读之后 24 小时的日程；要「日历」完整访问授权（只在设置里打开开关时问），开关开着才读 |
| 刘海岛的系统一瞬提示（2026-11-13，§10「刘海岛扩展」D1，只在 `Shell/SystemNotices.swift`）：IOKit `IOPSNotificationCreateRunLoopSource` / `IOPSCopyPowerSourcesInfo` / `IOPSCopyPowerSourcesList` / `IOPSGetPowerSourceDescription`（电源通知包成 `PowerWatch`，保持唤醒的「电量低时停」也用它，2026-12-17 C1）；CoreAudio `AudioObjectAddPropertyListenerBlock`（默认输出设备）/ `AudioObjectGetPropertyData`（设备名、传输类型）；Network `NWPathMonitor` | 10.x / 10.x / 10.14 | 接上 / 拔掉电源和电量、耳机连上、断网 / 恢复；都是有变化才通知，开关开着才监听、不要授权 |
| 刘海岛的跳动条跟着声音跳（2026-12-30，§10 同名一节，只在 `Shell/AudioLevels.swift`）：CoreAudio `CATapDescription`、`AudioHardwareCreateProcessTap` / `DestroyProcessTap`、`AudioHardwareCreateAggregateDevice` / `DestroyAggregateDevice`、`AudioDeviceCreateIOProcIDWithBlock` / `AudioDeviceStart` / `Stop`；Synchronization `Mutex`（声音线程和主线程之间） | 14.2 / 15 | 只听正在放歌的那个 App、算五根条的高低；要「系统录音」授权（`NSAudioCaptureUsageDescription`，第一次放歌时系统问），听着时系统一直挂着录音标记 |
| 平滑滚动插件（2026-11-17，§10「平滑滚动」）：CoreGraphics `CGEvent.tapCreate`（只在 `SmoothScroll/ScrollTap.swift`，第三处事件拦截）、`CGEvent(scrollWheelEvent2Source:)` + `post`（合成的像素滚动）；Synchronization `Mutex` / `Atomic`（主线程和滚动线程之间）；libproc `proc_pidpath`（一格滚轮投给的是不是程序坞，issue #72） | 10.4 / 10.5 / 15 | 接住鼠标滚轮、在单独的线程上滑出去；要「辅助功能」授权，插件添加着才建拦截 |
| 剪贴板的片段展开（2026-11-22，§10「片段展开」）：CoreGraphics `CGEvent.tapCreate`（只在 `SnippetExpand/KeywordTap.swift`，第五处事件拦截，先只听）、Carbon TIS（当前输入源是不是输入法，只在主线程）、辅助功能 `AXTextInputMarkedRange`（正在组字的范围）、`CGWindowListCopyWindowInfo`（输入法候选窗，只读属主和层级）；Synchronization `Mutex` / `Atomic` | 10.4 / 10.5 / 15 | 认出打的关键词、换成片段；要「辅助功能」授权，设置 › 片段「打关键词展开片段」开着（默认开；2026-12-05 起跟着片段这个功能，不看剪贴板）、有片段设了关键词才建拦截 |
| 触控板手势的边缘滑动（2026-11-30，§10「触控板手势」「边缘滑动」）：CoreGraphics `CGEvent.tapCreate`（只在 `TrackpadGestures/EdgePointer.swift`，第六处事件拦截，同一条线程上两个，都平时关着、要用时才 `CGEvent.tapEnable`：一个只收指针移动（钉指针，手指落在设了动作的边上时开），左右键在另一个里、能认领的手指搭着时开（三到五指按下去的点按算轻点））、`CGWarpMouseCursorPosition`（把指针挪回原处）、`CGEvent(source: nil).location`；AppKit `NSEvent.otherEvent(.systemDefined)` + `CGEvent.post(.cghidEventTap)`（亮度 / 音量媒体键；快进快退的 ← / → 是 `CGEvent(keyboardEventSource:)`）、`NSRunningApplication.activate`（切换 App）、`NSHapticFeedbackManager`；Synchronization `Mutex` / `Atomic` | 10.4 / 10.5 / 15 | 滑着时指针钉在原处、发亮度 / 音量键、切换 App、快进快退、触感；要「辅助功能」授权，至少一条边设了动作才建拦截 |
| 提醒的专注模式滤镜（2026-11-17，§10「提醒」B1，只在 `Reminders/ReminderFocus.swift`）：AppIntents `SetFocusFilterIntent`、`AppEnum`（`current`、`suggestedFocusFilters`） | 13 | 用户在 系统设置 › 专注模式 里给某个模式加「提醒」滤镜，那个模式开着时到点的提醒先压着；不要授权，构建时 Xcode 自动抽 `Metadata.appintents`（没做 App Intents 扩展） |
| 系统专注模式（2026-11-17，§10「专注模式」，只在 `Shell/SystemFocus.swift`）：系统自带的 `/usr/bin/log`（`stream` 常驻、`show --last 2d` 起来时查一次（issue #79 前是 7d），都只放 donotdisturbd 的「Did receive state update」那一行进来；`Subprocess.lines` / `run`） | — | 认出现在开着哪个专注模式（编号、名字、SF 符号名、颜色名，自定义的也有）：刘海上提示、提醒按它压着；不要授权、不用私有接口。日志的写法不是接口，读不到退回滤镜 |
| `os.Logger`、Swift Testing | 11 / Xcode 16 | 日志、单元测试 |
| 本地化：不建 String Catalog；开发语言设为 zh-Hans，Info.plist 声明 `CFBundleLocalizations = [zh-Hans]`，SwiftUI 里直接写中文字面量 | — | 让系统自带的菜单、弹窗、关于面板显示中文 |
| `xcodebuild`、`hdiutil`、`codesign`、`spctl`、`swift-format`、`jq`（macOS 15 自带）；拿到证书后加 `notarytool`、`stapler` | — | 构建、打包、签名、格式化、changelog 校验 |
| Translation：系统翻译服务（2026-11-05，`Providers/FreeProviders.swift`；只用 26 起的 `TranslationSession(installedSource:target:)`，15 上不出现） | 26 | 离线翻译 |
| 以后可选：FoundationModels（26）、`glassEffect`/`NSGlassEffectView`（26，届时就地写 `#available`） | 26 | 不在 Phase 1 范围 |

**非 Apple 依赖：运行时 0 个，开发期 0 个。**
- nspasteboard.org 的 `ConcealedType` / `TransientType` / `AutoGeneratedType` 只是几个字符串常量，不是依赖。
- changelog 校验和发布说明用系统自带的 `jq`，不依赖 Node，也不改 `scripts/release-notes.mjs`。
- 明确不用：Sparkle（见 D8）、GRDB、KeyboardShortcuts、swift-markdown-ui、XcodeGen、Tuist、create-dmg、SwiftLint、nicklockwood/SwiftFormat。

**持久化选 libsqlite3，不选 SwiftData**：
- 旧库本来就是 SQLite，导入不用做格式转换。
- SwiftData 在 Swift 6 下跨隔离使用 `ModelContext` 很麻烦，而且没有全文索引。
- 搜索在内存里做（保留上限最多 5000 条）。
- 一个约 150 行的 `Database` 封装就够用。

---

## 3. 规范 rules 与 skills

已归档到 `docs/archive/PLAN-migration.md` §3（M0 时的规则与技能计划）。现行的规则、技能和触发范围见 AGENTS.md「规则与技能」。

---

## 4. 原生架构

**工程划分**
- 1 个 App target `KittyTools`，加 1 个测试 target `KittyToolsTests`（只测纯函数）。
- 加 1 个访达扩展 target `KittyToolsFinder`（2026-11-08 拍板 A1，§10「访达右键」）：嵌在 App 的 `Contents/PlugIns/`，开沙盒、
  Swift 5 语言模式（mac-native §3 的例外），只画菜单，活交给 App。
- 加 1 个 XPC 服务 target `KittyToolsNowPlaying`（2026-11-13，§10「刘海岛扩展」第 2 期）：嵌在 App 的 `Contents/XPCServices/`，
  bundle id `com.apple.kittytools.nowplaying`（读系统的正在播放要这个前缀），只读 MediaRemote、替 App 发播放命令；App 打开
  「正在播放」时 launchd 按需拉起，App 退出就收掉。
- 加 1 个命令行小工具 target `KittyToolsAsk`（2026-12-28，#113，§10「外部的提问」），产物 `Contents/Helpers/kittytools`：别的程序运行它、等岛上点了哪个按钮。
- 加 1 个程序坞入口 target `KittyToolsLaunchpad`（2026-12-14，#93，§10「启动台」），嵌在 App 的 `Contents/Helpers/`，点图标时启动，交给主程序后退出。
- 不建 SPM 包、framework，没有别的扩展。主程序自身另有识字子进程。

**文件结构**（一个概念一个文件，不预先建空目录）

| 目录 | 文件 |
|---|---|
| `App/` | `KittyToolsApp.swift`（入口 `@main enum Main`：带 `--ocr <图片路径>` 起的是剪贴板后台识字的子进程，`--prepare-ocr` 在子进程用合成图准备模型；两者都不启动 App。否则启动 `KittyToolsApp`，唯一的 scene 是不插入菜单栏的 MenuBarExtra，菜单栏图标在 `Shell/StatusItem.swift`）、`AppDelegate.swift`（单实例检查、组装对象、生命周期、退出和锁屏清理；第五轮体检 H1 起主文件只留存储属性和建它们的那几段，方法按概念拆在同目录的 `AppDelegate+Lifecycle.swift`（启动接线、按功能开关起停、退出收尾）、`+Entry.swift`（各面板的开关、全局动作 / 菜单栏 / 启动器内置动作的分发、打开设置）、`+Notes.swift`（便签的入口）、`+Translate.swift`（输入 / 划词 / 替换 / 复制即译）、`+Screenshot.swift`（截图框选、长截图、出图、截图历史和标注遮罩、截图类共用的冻结与框选）、`+ShotText.swift`（截图翻译、识字）、`+Recording.swift`（录屏、录音）、`+StatusMenu.swift`（菜单栏菜单）、`+PasteQueue.swift`（剪贴板的粘贴队列：开始、听到 ⌘V 换下一条、「粘贴下一条」、停，岛和菜单栏角标，第七轮体检 N9）、`+Startup.swift`（欢迎引导、单实例让位、备份时机、开库））、`Updater.swift`（应用内更新，D8；产品体检 P1 起开着「抢先体验」也认预发布）、`CrashReport.swift`（闪退之后：启动后找本 App 的新崩溃报告、解析出异常和崩溃线程的前几帧，产品体检 P2）、`Log.swift`（统一日志：按功能分频道，每条同时写系统日志和日志文件，只记事件和数字，2026-12-14 日志方案）、`LogFile.swift`（日志文件：`~/Library/Logs/<产品名>/<日期>.log`，一行的格式、按天换、7 天 / 50 MB 清理）、`AppDelegate+Logging.swift`（外壳的日志：启动环境、系统事件、屏幕、设置改动；日志窗口和导出诊断包的入口）、`Diagnostics.swift`（诊断包：日志 + 环境信息 + 改过的设置 + 闪退摘要打成 zip 放桌面） |
| `Shell/` | `OverlayPanel.swift`、`LaunchSteal.swift`（呼出面板前点开的慢 App 启动完抢走键盘时拿回来、前台还给原 App，OverlayPanel 和启动台各一次呼出一份，2026-12-08 §10「面板焦点」）、`Plugin.swift`（插件的声明：分组、要的授权和现查、添加状态跟不跟同步、介绍页的几行，2026-11-17 §10「插件页改版」）、`HomePanel.swift`（主界面：左键点菜单栏图标打开的那块面板，全部功能一格一格排，分节和菜单同一份；纯函数 `enum Home` + 模型 + 视图，2026-10-29，§10「主界面」）、`WhatsNew.swift`（新功能标记：这一版新加的功能在菜单、主界面、设置侧栏和设置页里那一节挂「新」，清单 + 本机记账 + 规则的纯函数，`NewDot` / `NewTag` 两个小视图；2026-11-05，§10「新功能标记」）、`Feature.swift`（功能开关：十个功能各自能整个关掉（2026-11-04 加了提醒），和设置侧栏的页同名；程序坞预览默认关，`defaultOn`；新装第一次启动只开四个，`seedNewInstall`；2026-10-21，§10「功能开关」「功能管理」）、`FilePanel.swift`（从不激活本 App 的地方开系统的存储 / 打开面板：请求激活 + 面板提到浮层之上一层拿到最前（2026-12-21 前是 `.modalPanel`），关掉后还前台；2026-10-18 macOS 27 上激活被驳回、面板开在后面「点了没反应」后加）、`TransientPanel.swift`（用时再建、收起后放掉的浮层：两张 ⌘Y 大卡由它拿着，第二轮体检 M3）、`Memory.swift`（让分配器把空页还给系统，M4；空闲回收的计时 `Memory.IdleTimer`，2026-10-07）、`HotKeyCenter.swift`、`SecureInputRelease.swift`（安全输入「帮我关掉」：后台用辅助功能把被留着的浏览器、开着的 1Password 8 / Bitwarden 那张网页设成焦点、切过去等它放掉、切回来，2026-12-11）、`HotKeyRecorder.swift`、`ModifierTaps.swift`（连按两下修饰键的状态机，2026-11-06）、`HotKeyBlock.swift`（在哪些 App 里停用快捷键：名单的存法和「此刻停哪些」的纯函数，2026-11-10，§10「按 App 停用快捷键」）、`MouseButtons.swift`（中键、侧键当快捷键：键和绑定的写法、按下抬起成对的纯状态、第八处事件拦截，单独的线程；2026-12-13，§10「鼠标按键」）、`Permissions.swift`（辅助功能、屏幕录制、文件和文件夹授权、麦克风（录屏第 4 批）；自动化被拒时打开系统设置）、`Paster.swift`（自家写剪贴板的唯一出口；`write(string:record:)` 把本 App 生成的新文字同时记进剪贴板历史）、`Subprocess.swift`（进程外跑系统命令行工具：更新的 ditto / codesign、系统命令的 pmset / osascript、kill 的 ps / lsof、浏览历史的 sqlite3，还有剪贴板后台识字的子进程（本 App 带 `--ocr`）；要的输出写临时文件，不受 64 KB 管道缓冲限制；可给环境变量、超时、优先级；一直跑着的按行交输出 `lines`，2026-11-17 专注模式的 log stream）、`Style.swift`（Whisker 刻度：圆角、七条弹簧曲线、中性色 / 家族色、输入框 `InputBox`、复制对勾停留、卡片表面 `CardSurface`、增强对比度的选中描边 `contrastSelectionBorder`、发丝线 `Hairline` / `hairlineBorder`、主按钮 `BrandButtonStyle`、种类色块、键帽、面板描边、面板内浮层的阴影 `floatingShadow`、空状态 `EmptyState`（剪贴板、翻译浮窗、翻译历史共用，2026-10-12 视觉对齐））、`RowPress.swift`（一行 / 一张卡的按下手势：点按、拖开 6 pt 拖出去、按着变暗；剪贴板的条目和启动器的文件行共用，issue #114）、`HoverTracker.swift`（列表行悬停：`.activeAlways` 追踪区，非激活浮层里代替 `onHover`；翻译历史、启动器行共用；剪贴板列表用同文件的 `ListHoverTracker`：整块列表一块追踪区，2026-11-23）、`ListReveal.swift`（列表选中跟随滚动：`ListReveal.target` 纯函数按前缀和给目标 y，`RevealsSelection` 接管 `.scrollPosition`、按上次滚动的终点判断、停下没到补滚一次；剪贴板、启动器、翻译历史共用，第 10 批）、`CommandTextField.swift`（单行输入框：方向键 / 回车 / Tab / Esc 走 doCommandBy，对话框输入框、`maxLength`）、`BarNotice.swift`（剪贴板面板、启动器底栏左边的就地提示）、`SearchLine.swift`（剪贴板面板、启动器顶上的搜索线：线头符号定宽、左右内边距，两块面板同一个，2026-10-12 视觉对齐）、`Accent.swift`（强调色：跟随系统 + 8 色、配色计算、根视图的 `.appAccent()`、开关和分段的 `.accentSwitch` / `.accentSegmented()`、分段先画选中的那段再换内容的 `Binding.nextFrame`）、`InterfaceLanguage.swift`（界面语言：跟随系统 / 简体中文 / English 的存法、升级上来的保持中文，2026-11-15，§10「多语言」）、`Island.swift`（刘海岛：全局轻提示，替换原来的 Toast；2026-10-26 起能悬停展开、带按钮，点刘海 / 快捷键能叫出来，§10「刘海岛交互」；`Island.announce` 是 VoiceOver 主动播报的唯一入口；第五轮体检 H1 拆出 `Island+Activity.swift`（活动、慢的进行中缩进耳朵）、`Island+Board.swift`（那一张和键盘）、`Island+Notch.swift`（听刘海和鼠标、岛的家：显示在哪块屏、画出来的刘海）、`Island+Echo.swift`（「所有显示器」时别的屏上的副本、岛跟着指针换屏，2026-12-30）、`AudioLevels.swift` / `AudioBands.swift`（跳动条跟着声音跳：听放歌的那个 App / 五段高低的纯函数，2026-12-30）、`IslandView.swift`（岛的画面和它用的几件））、`IslandBoard.swift`（刘海岛的「那一张」：一排快捷动作 + 最近 10 条提示，2026-10-26；2026-11-13 起最上面列着正在进行的活动、2026-11-14 第 7 批起又不列了）、`IslandShelf.swift`（刘海岛的文件暂存：架子（只记路径、新的在前、去重、最多 30 个、核在不在、存偏好）+ 那一张上那一块 / 拖着时那一格 / 一个文件的格子（点开、拖走、右键），2026-12-19，§10「刘海岛的文件暂存」）、`Island+Shelf.swift`（认「拖着文件靠近刘海」的监听、接住拖放、那一排上的操作）、`IslandActivity.swift`（刘海岛的活动：一直挂着的状态，刘海屏上收起时挂在两侧耳朵上；模型、先后和读数的纯函数、耳朵的画法，2026-11-13，§10「刘海岛扩展」）、`IslandMenuItem.swift`（没有刘海屏时活动挂在菜单栏右边的那一项，2026-11-13）、`SystemNotices.swift`（刘海岛上的系统一瞬提示：电源、电量、耳机、网络，开着才监听，2026-11-13）、`PublicLinks.swift`（公开网址 `kittytools://` 的入口：认发送方、问一次、限频、把别的程序推来的提示放上岛；来源名单，2026-12-09 issue #78，§10「外部推送上岛」）、`NotifyLink.swift`（`kittytools://notify` 拆网址、收拾字、能打开什么、限频的纯函数）、`ActivityLink.swift`（`kittytools://activity` 拆网址，和挂着哪些的账：上限、让位、过期、移除过的，2026-12-24 issue #112，§10「外部的实时活动」）、`PublicLinks+Ask.swift`（别的程序带按钮问你：单独授权、排队、上岛、交回，2026-12-28 issue #113，§10「外部的提问」）、`AskWire.swift`（和包里小工具之间的约定、上限，两头编同一个文件）、`AskSocket.swift`（听的那个套接字、认是谁起的小工具）、`LocalPeer.swift`（套接字另一头是谁：审计令牌、核签名，两头编同一个文件）、`IslandQuestion.swift`（岛上「在问你」的那张卡）、`Chime.swift`（刘海岛的几声提示音：整点报时、日程开始、睡眠模式打开；录着时不响、专注模式时只有睡眠那一声响，锁着屏 / 会话切走时也只有睡眠那一声响（第七轮体检 U4），2026-11-17，§10「专注模式」第 3 批）、`SystemFocus.swift`（系统现在开着哪个专注模式：常驻 `log stream` 读系统日志、起来时往回查一次；刘海两边的开 / 关提示，告诉提醒；读日志的几个纯函数，2026-11-17，§10「专注模式」）、`Lyrics.swift`（正在播放的歌词：lrclib.net 查词、解析、挑哪一条，2026-12-30 §10「刘海岛对标成熟产品后做的几项」）、`NowPlaying.swift`（刘海岛的正在播放：连包里的 XPC 服务 `KittyToolsNowPlaying`、把它推来的快照变成岛上的活动、替按钮发命令；进度、上不上耳朵、收拾快照的纯函数，2026-11-13，§10「刘海岛扩展」第 2 期）、`MediaKeys.swift`（音量 / 亮度键换成刘海岛上的提示：第二处事件拦截，单独的线程）、`DisplayBrightness.swift`（内建屏亮度的读写，私有 DisplayServices）、`NextEvent.swift`（刘海岛上的下一个日程：EventKit 读日历、开始前 10 分钟（可选 1 / 5 / 10 / 15）挂成活动、开始后再挂 5 分钟、会议链接）、`OutputVolume.swift`（系统输出音量的读写和输出设备的图标：公开的 CoreAudio，播放卡片的音量滑杆用）、`NowPlayingWire.swift`（App 和服务之间的约定：协议、命令号、快照，和服务那份逐字一样）、`StatusItem.swift`（菜单栏图标与菜单，NSStatusItem，Whisker D 的呼吸 / 弹一下；`MenuExtra`：菜单栏和启动器内置动作共用的非热键项）、`ActionMenu.swift`（剪贴板 ⌘K、剪贴板筛选面板、剪贴板多选的收藏夹列表、启动器 ⌘K、翻译历史 ⌘K 共用的动作菜单：分节、一级子列表、共用过滤 `filter`（子串 + 拼音前缀），体检 C3 C4）、`SymbolImage.swift`（符号名 → 图：`kitty.` 开头的取资源目录 `FeatureIcons/` 里自画的功能图标，其余 SF Symbols；SwiftUI `Image(symbol:)`、AppKit `NSImage.symbol(_:)`，2026-10-30，§10「功能图标」）、`FirstNonNil.swift`（`Sequence.firstNonNil`：代替会转两次的 `lazy.compactMap(…).first`，2026-11-06 闪退）、`DistributedObserver.swift`（听一条分布式通知、注册成 deliverImmediately：本 App 不在前台时默认的会被系统攒着；锁屏 / 解锁、辅助功能授权名单变了，2026-11-27）、`ScreenWake.swift`（屏幕醒没醒着：锁屏、熄屏、切走用户时停常驻动画，2026-12-09 设置焕新 B6）、`WindowVisibility.swift`（所在窗口看不看得见：收起、被挡住时停 TimelineView，5b E6）、`Touchpad.swift`（触控板触点的私有框架桥，2026-11-28 从启动台拆出来：96 字节触点、几个识别器各订一份（框架线程上按不可变快照交）、按传感器尺寸只认触控板、醒来和插拔时重新枚举）、`Ticker.swift`（每秒在变的一行读数的图层画法，代替 numericText：整行排一次、按字切成一块块图层，每秒只滚变了的数字；状态屏告示上的小字和录制 HUD 的计时共用，2026-10-11 从 `StatusScreen/StatusTicker.swift` 挪过来） |
| `Storage/` | `Database.swift`、`Backup.swift`（数据库的每日备份 `Backup` + 打不开时的恢复 `Recovery`，第二轮体检 S2）、`Keychain.swift`、`Prefs.swift`、`SettingsArchive.swift`（设置与数据的导出与导入：文件格式、读文件时的校验、整类替换 / 按 id 合并、密钥的加解密，片段 / 文字收藏 / 生词本的导出，2026-10-07；2026-10-12 加第七类「便签」`NoteEntry`、格式 2：逐条宽松解码、按编号并进便签库）、`SettingsBackup.swift`（设置与数据的每日自动备份：导出文件每天存一份、导入前存一份，起名、列出、写、轮换，2026-10-08）、`SyncRecords.swift`（全局同步里一条一条的数据的合并规则和文件写法：账本比出本机改动、版本钟、墓碑、后改的赢，纯函数；2026-10-23）、`SyncLedger.swift`（`SyncSource` 协议：仓库交出该同步的那份、落合并结果；账本存法，2026-10-24）、`SettingsSync.swift`（设置、全局快捷键、功能开关接进全局同步：一项一条、留在本机的键、透传，2026-10-24）、`WebDAV.swift`（WebDAV 客户端：PROPFIND / GET / PUT / DELETE / MKCOL / MOVE、multistatus 解析、出错分类，issue #18，2026-11-13）（~~`LegacyImport.swift`~~ 2026-09-26 随旧版导入删掉） |
| `Clipboard/` | `ClipboardWatcher.swift`、`ClipboardStore.swift`、`ClipItem.swift`、`ClipboardFilter.swift`、`ContentForm.swift`、`TextTransform.swift`（⌘K「转换 ›」：大小写、空白、繁简、URL、Base64、JSON 的纯函数，第七轮体检 N1）、`PasteQueue.swift`（⌘K「排成队列」之后每按一次 ⌘V 粘下一条：条目、第几条、前进、粘完、被别人换了就停的纯状态，第七轮体检 N9）、`Search.swift`、`ImageStore.swift`、`OCR.swift`、`OCRPreparationMarkerWatcher.swift`（识字标记和缓存目录被清掉时在后台重新准备，PR #42）、`ClipboardPanelModel.swift`（面板状态与操作：筛选标签、选中 / 多选、键盘命令、粘贴 / 复制 / 删除撤销栈、⌘K）、`ClipboardPanelView.swift`、`ClipRowView.swift`、`LensView.swift`（透镜：选中行原地展开的预览）、`PreviewView.swift`、`Dialogs.swift`、`Snippet.swift`（片段占位符展开）、`LinkPreview.swift`（链接富预览：按块读网页 og 标签、isFetchable、内存缓存；头图的缩略图空闲时丢掉、照留着的字节重解）、`QuickLookView.swift`（⌘Y 放大预览）、`ClipDrag.swift`（行拖到别的 App：AppKit 拖放会话 + 行首图标块和标题的预览，体检 D3）、`ClipPress.swift`（行和卡的点按、拖出去接什么，issue #88；手势在 `Shell/RowPress.swift`）、`ClipBar.swift`（状态栏两半和空态：列表的底栏、卡片样式的顶栏共用，issue #88）、`ClipShelfView.swift`（卡片样式的根视图：顶栏 + 一排卡，屏幕底部横跨，issue #88）、`ClipCard.swift`（卡片样式的一张卡，issue #88） |
| `Translate/` | `TranslateCoordinator.swift`、`TranslateAppend.swift`（增量翻译的纯规则：接不接、翻好以前摆哪一份，2026-12-28）、`OverlayPreview.swift`（盖回原图边翻边贴，2026-12-30）、`TranslateService.swift`（服务列表与配置：内置 8 家可删可加回、自建 AI 实例、厂商预设）、`Language.swift`（应用内语言（30 种，第四轮体检 X1）、语种检测、源 / 目标解析）、`LongText.swift`（长文分段翻译：大模型原文太长时按段切开、依次翻，X2）、`SelectionReader.swift`、`SourceTextView.swift`（多行输入框：翻译原文、剪贴板编辑正文 / 新建片段、便签的快速记一条；便签的正文不用它，用 `Notes/NoteTextView.swift`）、`HTTP.swift`（JSON POST、SSE 读取、中文错误信息）、`SSE.swift`、`Providers/`（`FreeProviders.swift`（不用 key 的系统翻译、有道词典，2026-11-05；公开免费的哔哩哔哩 Index，2026-11-27）、`Zhipu.swift`、`AIService.swift`（OpenAI 兼容 / Azure / Anthropic，也给智谱复用流式请求；按地址认厂商的表 `AIVendor`，第 13 批）、`ExtraBody.swift`（AI 服务的附加请求参数：检查用户写的 JSON、并进请求体，2026-12-28）、`RESTProviders.swift`（百度、有道、Google、DeepL / DeepLX、微软）、`CloudProviders.swift`（火山、腾讯，请求签名）、`Signing.swift`（摘要工具、非流式请求包装））、`TranslatePanelView.swift`、`ProviderCardView.swift`（含服务身份 `ServiceTile`：官方 logo、官网图标或品牌色块，彗星边框、骨架扫光）、`ServiceIcons.swift`（自建 AI 服务的官网图标：推官网、经 `LinkPreview.siteIcon` 取、磁盘缓存，第 13 批）、`ResultText.swift`（结果卡片的正文：普通 Text + 生成中的光标；原 RevealText 的显影第二轮体检第 1c 批拿掉）、`HistoryStore.swift`、`HistoryView.swift`（含历史 ⌘K 的动作和 `HistoryMenu`：导出、清空，浮窗「⋯」菜单 / 历史 ⌘K / 设置 › 翻译共用）、`Speaker.swift`（朗读：收起即停、挑高音质声线；英文单词放有道真人发音、卡片读哪段字、单词卡的读音行，2026-11-05）、`WordLookup.swift`（查词：是不是一个词、系统词典查询与解析（英英、汉语、牛津英汉汉英三种格式）、单词模式示例，D4）、`SentenceExplain.swift`（句子讲解：这句讲不讲、给模型照着写的示例，issue #35）、`DictionaryCardView.swift`（系统词典卡）、`TranslateServiceSync.swift`（翻译服务列表接进全局同步，密钥不同步；2026-10-24）、`ScreenshotRegions.swift`（闭合气泡、按钮、标签的范围探测）、`ScreenshotOverlay.swift`（截图翻译「把译文直接盖回截图上」：按段抹底色、排译文、贴回冻结帧，2026-11-05 PR #5）、`KeptText.swift`（盖回时不翻的网址、邮箱、@账号，2026-12-30） |
| `Settings/` | `AppShortcutsTab.swift`（设置 › App 快捷键：按住 ⌘、按多久、授权，2026-11-17）、`TrackpadGesturesTab.swift`（设置 › 触控板手势：三指 / 四指 / 五指三组 + 角落一组、每行一个弹出菜单，系统的三指手势占着时橙字，2026-11-28；边缘滑动一组四个选单 + 「高级…」，2026-11-30）、`SmoothScrollTab.swift`（设置 › 平滑滚动：两条滑块、鼠标单独反向、停用的 App、辅助功能，2026-11-17）、`PluginSections.swift`（插件页统一的「权限」组和页底「关于这个插件」，2026-11-17）、`PluginsPage.swift`（设置 › 插件：侧栏里插件只有这一行，「已添加」一节在最上、没添加的按用途分组，一行一个，各插件的设置页从这里换过去；2026-11-17 §10「插件页改版」，2026-11-23「插件侧栏改版」）、`PluginIntroPage.swift`（没添加的插件的介绍页）、`PluginPermissionRow.swift`（插件要的一项授权一行，每种授权的名字和色块）、`KeepAwakeTab.swift`（设置 › 保持唤醒：现在、屏幕、定时、移除插件，2026-11-12）、`BluetoothSnoozeTab.swift`（设置 › 睡眠关蓝牙：什么时候关、上次关 / 开的时刻、蓝牙授权，2026-11-17）、`HotKeyBlockSection.swift`（设置 › 快捷键 最下面「在这些 App 里停用」，2026-11-10）、`MouseButtonsSection.swift`（设置 › 快捷键「鼠标按键」一节：中键、侧键各做什么，2026-12-13）、`IslandTab.swift`（设置 › 刘海岛外面：点刘海一组、活动五个推进行、「高级…」，2026-11-12 PR #17；2026-11-18 设置改版拆出子页）、`IslandPages.swift`（刘海岛的六个子页：快捷动作、正在播放、日程与月历、音量与亮度、专注模式、系统提示，2026-11-18）、`FinderMenuTab.swift`（设置 › 访达右键：扩展开没开、右键菜单每项放哪、常用文件夹、「用 App 打开」的列表，2026-11-08；2026-12-09 改版）、`FinderMenuPreview.swift`（访达右键的菜单预览和菜单里那种彩色方块图标，2026-12-09）、`CompressSkipPage.swift`（访达右键 › 压缩时跳过推进去的那一页：常见的开关、另外跳过的列表和添加的小框，2026-11-15）、`RemindersTab.swift`、`ReminderDetail.swift`（设置 › 提醒的列表和详情，2026-11-04）、`GeneralTab.swift`、`FeaturesPage.swift`（通用 › 功能推进去的那一页，2026-11-07）、`ExternalNoticesPage.swift`（通用 ›「提示」推进去的「其他 App 发来的提示」：开关、来源名单、怎么发，2026-12-09 issue #78）、`WebSearchPage.swift`（启动器 › 网页搜索与快捷链接推进去的那张列表，2026-11-07）、`HotkeysTab.swift`、`ClipboardTab.swift`、`SnippetsTab.swift`（设置 › 片段：快捷键、「关键词」一组、「高级…」里不展开的 App、「关于这个插件」；2026-12-05 片段成了单独的功能，2026-12-21 改成插件、从插件页推进）、`TranslateTab.swift`、`AboutTab.swift`（关于页：更新日志读 `Resources/changelog.json`——随包的 JSON、一条一行，`ChangelogTests` 锁格式；2026-10-18 加的「未来计划」一节 2026-11-13 按用户要求删了）、`LauncherTab.swift`、`FileScopePage.swift`（启动器 › 搜索范围：文件搜索另外搜的文件夹，issue #107，2026-12-22）、`AppAliasesPage.swift`（启动器 › 应用别名：按应用名 / 别名筛选、编辑多个别名，2026-11-09）、`ScreenshotTab.swift`（另有截图页、录制页共用的快速保存一行 `SaveDirectoryRow`）、`RecordTab.swift`（录制页：录屏、录音，2026-10-03 从截图页拆出来）、`SettingsTransfer.swift`（通用页最后一组「导出与导入」和两张表单，2026-10-07）、`SyncSection.swift`（通用页「同步」一节：选文件夹 / 连服务器、状态、停止 / 立即同步、其他电脑；2026-10-23 从便签页挪来）、`SyncServerForm.swift`（「连接服务器…」的表单：地址、文件夹、用户名、密码、测试连接，issue #18，2026-11-13；服务器不认密码时「更新密码…」的小表单 `SyncPasswordForm` 也在这里，第五轮体检 E1）、`ShotUploadForm.swift`（设置 › 截图 › 上传「设置…」的表单：S3 / WebDAV 的连接信息、测试连接，2026-12-19）、`SettingsWindow.swift`（D 阶段从 Shell 搬来：NavigationSplitView 侧栏 + 搜索 + 页头）、`SettingsPageCache.swift`（剪贴板、快捷键的独立宿主与切页清理）、`OnboardingView.swift`（首次安装的欢迎引导：欢迎 + 按一下试试）、`ShortcutsSheet.swift`（快捷键速查表 + `ShortcutsButton`）、`OrderedList.swift`（可拖动排序列表共用的「+ −」按钮条、行高、详情页页头）、`TranslateServiceDetail.swift`（翻译服务详情页）、`ExtraBodySection.swift`（同一页的「附加请求参数」，2026-12-28）、`SearchEngineDetail.swift`（网页搜索 / 快捷链接详情页）；`StatusScreenTab.swift`（设置 › 状态屏：状态列表的加、删、排序、恢复自带的，退出提示的开关）、`StatusPresetDetail.swift`（改一个状态的详情页：六项 + 图标格子 + 缩小的预览）；`LaunchpadHiddenPage.swift`（设置 › 启动台 › 隐藏的 App，issue #44）、`LaunchpadTab.swift`（设置 › 启动台，2026-10-18：总开关、触控板捏合（开关 / 灵敏度 / 系统手势提示）、触发角（带系统冲突提示）、行列数（显示当前值）、从系统启动台导入 / 恢复默认排列 / 撤销、排列数据说明）、`NotesTab.swift`（设置 › 便签，2026-10-12 第 2 批的骨架：正文字号、打开全部便签、数据怎么存的说明）、`ScriptsSection.swift`（设置 › 启动器「脚本命令」「命令」两节：开关、怎么写脚本、文件夹、新建、拖进来导入先看全文、读不成的原因、「命令和别名」那一行，2026-11-07）、`LauncherCommandsSection.swift`（推进去的「命令和别名」页 `LauncherCommandsPage`：名称 / 别名 / 启用的表）、`ScriptGuide.swift`（推进去的「怎么写脚本」说明页 `ScriptGuidePage`，含命令的查找路径）、`NewScriptSheet.swift`（「新建脚本」的小表单：名字、关键词、结果给谁、用什么写，2026-11-08 第三轮 D2）。`SettingsWindow.swift` 里另有两个普通窗口共用的 `NSApplication.leaveDockIfNoWindows`（关掉一个时别的普通窗口都不开着了才切回 accessory）、`DockPreviewTab.swift`（程序坞预览：启用、两项授权，私有接口缺了时橙字说后果；2026-10-22）。设置改版（2026-11-18，§10「设置改版」）加的：`SettingsIndex.swift`（设置项登记表：每一行的页、标题、中英搜索词、读写的偏好键、放在外面 / 哪个子页 / 高级；侧栏「设置项」那一组的搜索和排序；`.settingsAnchor` 滚到那一行、描边）、`SettingsSubpage.swift`（推进去的子页：路由 `sub:<页>.<名>`、`SubpageForm` 骨架）、`AdvancedSheet.swift`（页底「高级…」按钮和表单）、`SettingsReset.swift`（「恢复默认」：只删改过的、登记的键，岛上给撤销）（悬停预览 `SettingsPreview.swift` 2026-12-21 删了）。设置焕新（2026-12-09，§10「设置焕新」）加的：`ThumbnailRow.swift`（选项本身是图的一行：左名字 + 随选项换的小字、右一排缩略图，和各个设置的缩略图画法；三处面板位置共用的 `PanelPositionRow`）（钉在页头的预览 `PagePreviews.swift` 2026-12-18 删了）、`Illustration.swift`（会动的探头猫 `PeekingCat` 和挂法 `catOnBox`、空列表的 `EmptyIllustration`、淡粉按钮 `TintButtonStyle`）、`SettingsMotion.swift`（开关带出子行；换页淡入、推进滑入 2026-12-15 去掉了）、`LaterSections.swift`（页里第一屏以下的几组晚一帧建，2026-12-15） |
| `Settings/`（用图代替说明文字） | `PlaceMap.swift`（在画出来的触控板 / 屏幕上选边、选角）、`ChoiceThumbnails.swift`（截图、剪贴板那六行的缩略图）、`SettingsPaths.swift`（说明里写到的路径认成按钮），2026-12-30，§10「用图代替说明文字」 |
| `Settings/`（设置的演示） | （2026-12-16「设置的演示」起，§10「设置的演示」）设置里的演示 2026-12-21 全删了（§10「设置删演示、片段改插件」）：右侧演示窗格（`SettingsDemoPane`、`PaneParts`、各页 `*Pane.swift`，第 1 批）；「高级…」和详情页 ⓘ 里的小舞台（`InfoDemoPopover`）、通用 ›「高级…」挤压弹开的悬停预览（`SettingsPreview.swift`）、导出导入表单顶上那条示意（`TransferPreview`）、各页的 `*Demos.swift` / `*Demo.swift`、`DemoPrimitives.swift`、`DemoStage.swift`、`PreviewSketches.swift`（第 2 批）。留下的：行右缩略图和大卡画在 `ThumbnailRow.swift` 后半（从各演示文件挪来的截图翻译、识字、窗口阴影、刘海岛三张、边缘滑动一排几个、状态屏样式 / 电源、提醒方式、切换窗口那一页的几张和它们借的 `StatusNoticeSketch`、`EmojiSketch`、`SwitcherSketch` 也在这里），`MenuBarTidyThumbnails.swift` 单独；行尾试听 `AuditionButton` 在 `SettingsWindow.swift`；截图自检 `KittyToolsTests/SettingsDemoSnapshots<页>.swift`（只剩缩略图和整页）。原来钉在页头下面的舞台、各插件的 `*Demo.swift`、介绍页顶上的小舞台 2026-12-18 就删了 |
| `Launcher/` | `LauncherItem.swift`（结果项与内置动作）、`AppCatalog.swift`（App 目录 + 中文名 + 拼音 + bundle id）、`PathBrowser.swift`（路径模式：以 / 或 ~/ 开头时列文件夹里的东西，纯函数 + 主线程外读目录，2026-11-18 §10「启动器浏览文件夹」）、`AppAliases.swift`（应用别名：稳定身份、存储、搜索词扩充，2026-11-09）、`LauncherMatch.swift`（匹配与排序纯函数）、`LauncherUsage.swift`（使用记录表 + 收藏表 launcher_favorites，体检 D13）、`LauncherModel.swift`（状态和存储属性；第五轮体检 H1 拆出同目录的 `LauncherModel+CommandHotKeys.swift`、`+Search.swift`、`+Execute.swift`、`+Scripts.swift`、`+Favorites.swift`、`+QuickLook.swift`、`+Keyboard.swift`、`+ActionMenu.swift`，按原来的 MARK 分；2026-11-24 多一个 `+MultiSelect.swift`：文件行多选、一起打开）、`LauncherPanelView.swift`、`FileSearch.swift`（文件搜索：open / find / 空格开头，NSMetadataQuery 查询、排除、排序、最近的文件、授权提示，M13）、`SystemCommands.swift`（系统命令目录、quit / hide / forcequit / eject / kill / port 解析与只读列举，D2）、`SystemControl.swift`（系统命令的执行：锁屏、pmset、osascript、退出 App、推出、给进程发信号）、`Processes.swift`（kill 列的后台进程：ps / lsof 输出解析与排序，体检 D12；port 的端口行也在这里，2026-10-08）、`IPAddresses.swift`（「ip」：本机网卡地址、两家外网地址查询、拼行，2026-10-28）、`ExchangeRates.swift`（计算器的汇率换算：「100 usd」解析、按表换算、取汇率表和存进偏好，2026-11-04）、`TimeQuery.swift`（计算器的时区和日期：「东京时间」「伦敦 3pm 是北京几点」「今天 + 30 天」「12月25日 星期几」，纯函数，第七轮体检 N3）、`SiteIcons.swift`（网址行的网站图标：读本机 Chromium 系浏览器的 Favicons 库 + 链接预览，按主机缓存，体检 D6）、`BrowserHistory.swift`（各家浏览历史 + Firefox 书签：克隆后 sqlite3 导出、解析、行，体检 D8、第 12 批）、`Bookmarks.swift`（浏览器书签：Chromium 系 JSON、Safari plist，Firefox 取 BrowserHistory 读好的）、`Browsers.swift`（第 12 批：浏览器表、装没装、数据目录与多配置、偏好里开着的、克隆别人的库、读失败分「没授权 / 没有文件」）、`DirectItems.swift`（网址 / 路径直达，纯函数）、`WebSearch.swift`（网页搜索与快捷链接列表）；`AppCatalog.swift` 顺带扫系统设置面板（体检 D9），`Calculator.swift` 含单位换算表和进制（体检 D11）、`WebSearchSync.swift`（网页搜索与快捷链接接进全局同步；2026-10-24）；脚本命令（2026-11-07，§10「脚本命令」）：`ScriptCommand.swift`（一个脚本 = 一条命令：开头注释的两种写法、参数切分、列表输出解析、输出收拾、给脚本的环境，纯函数）、`ScriptLibrary.swift`（从哪读：默认文件夹 / 另加的 / 包里的自带脚本，主线程外读、看下载标记；设置页用的新建 / 导入 / 复制自带的）、`ScriptIcons.swift`（图片 / https 网址图标：主线程外读、下载一次存进缓存，出错原因；启动器和设置的表共用的 `ScriptIconView`，2026-11-07 第二轮 B1 B2）、`ScriptAIGuide.swift`（给 AI 的脚本写法说明，第二轮 A1）、`ScriptRunner.swift`（怎么跑：按 #! 调解释器、登录 shell 的 PATH、超时和停止、去下载标记）、`ScriptTerminal.swift`（全文输出那一页认终端颜色：SGR → AttributedString，纯函数；2026-11-08 第三轮 A2）、`LauncherCommands.swift`（「命令」表：内置关键词命令 / 系统命令 / 脚本的别名和开关、别名换回原关键词）、`SystemShortcuts.swift`（「快捷指令」：系统的 shortcuts 命令在进程外列出、运行，缓存 60 秒，第四轮体检 X10）、`MenuSearch.swift`（搜前台 App 的菜单项：读到的菜单变成行、按标题和路径配，归 App 快捷键插件；第五轮体检 N3，2026-11-19） |
| `Launchpad/` | （启动台，第八族，0.6.0，2026-10-18 第 1 批起；拍板和做法在 §10「启动台」，规矩在 `mac-launchpad`）`LaunchpadLayout.swift`（模型和全部纯函数：页 / 格子 / 文件夹、合并本机 App、默认排法、挪格子、建 / 加 / 拖出 / 解散文件夹、按行列数重新分页、存偏好；不变式由 `LaunchpadFuzzTests` 锁住）、`LaunchpadCatalog.swift`（App 目录：复用 `AppCatalog.scan()`，只留 .app、不要访达和系统设置面板；bundle id、分类、App Store 收据；`LaunchpadIcons` 后台画、常驻的图标位图）、`LaunchpadWallpaper.swift`（背景：那块屏的壁纸在后台裁好、模糊，缓存一张）、`LaunchpadModel.swift`（一块屏的状态：当前页、搜索、选中、拖动 / 落点 / 停留合成 / 跨页让位、文件夹页、Esc 取消、抖动、滚轮）、`LaunchpadMetrics.swift`（按屏幕大小和行列数算的网格尺寸，界面和拖动判定共用）、`LaunchpadPager.swift`（翻页的纯状态机）、`LaunchpadDrag.swift`（拖动的时长、正在拖的那一格、滑进落点的那一份，落点 / 第几格的纯函数）、`LaunchpadPanel.swift`（全屏面板 `LaunchpadPanel`，第七个自建窗口例外；深色外观、滚轮 / 两指滑、⌘← / ⌘→ / ⌘W、方向键入口、失去 key 的判断、窗口簿记）、`LaunchpadView.swift`（模糊的壁纸、照 macOS 15 比例的 7 × 5 网格、居中占位的搜索框、页点、各层的层次和文件夹开关的时机、按下 / 选中、VoiceOver）、`LaunchpadFolderView.swift`（打开的文件夹：后面糊掉的那层、从方块长出来 / 缩回去的纸、名字 / 图标 / 页点、改名）、`LaunchpadIconView.swift`（图层抖动的 App 图标、文件夹面板里的图标、文件夹方块）、`Launchpad.swift`（总控：开关、后台 App 目录、布局读写 / 读不出来时保护、打开 App、回收、导入 / 恢复 / 撤销、捏合和触发角的起停、收起后放掉）、`LaunchpadMenu.swift`（右键菜单：点到谁、有哪几项、移到 / 移出文件夹、解散、显示它在哪儿，2026-12-30）、`LaunchpadDockDrop.swift`（拖到程序坞那一条就换成系统的拖拽，同日）、`LaunchpadRecycle.swift`（抖动模式删 App 的确认，`NSWorkspace.recycle` 可注入）、`LaunchpadImport.swift`（系统旧库只读拷贝 + `mode=ro` 读 WAL）、`PinchRecognizer.swift`（纯状态机：开始 / 每帧进度 / 松手（进度 + 速度）/ 取消，松手走完还是退回）、`TouchpadWatcher.swift`（`Shell/Touchpad` 上捏合的那个订阅者：每个设备一个识别器、每帧的进度，都在 Mutex 里；重新枚举后换识别器、报取消；另有 `LaunchpadFingers`：启动台开着时数手指，三指拖移抬手就松手，2026-12-11）、`LaunchpadMissionControl.swift`（打开前认调度中心、开着就让它退：只认 macOS 27 的 WindowManager 整屏 19 层窗口）、`LaunchpadZoom.swift`（开 / 收那一个数：窗口透明度 + 上面那层的缩放，跟手时屏幕刷新回调每帧取进度，松手和按键入口走同一条临界阻尼弹簧）、`LaunchpadCorner.swift`（每屏一个状态栏层级的透明 `NSPanel`、重新武装、系统触发角只读） |
| `DockPreview/` | （程序坞预览，第九族，0.7.0，2026-10-22 第 1 批起；拍板和做法在 §10「程序坞预览」）`WindowFollow.swift`（切到别的桌面上的窗口时跟过去：排到最前、核对到没到、切不动时说一声，2026-12-28）、`WindowServer.swift`（窗口服务器的私有接口：窗口编号、截窗口、在哪个桌面、按编号切过去；运行时取，取不到退回公开做法）、`DockWatcher.swift`、`WindowRecency.swift`（一扇扇窗口最近用过的先后，切换器排序用，2026-12-25）、`SwitcherWatcher.swift`（⌘Tab 时读系统切换器的选中，2026-11-06）（听程序坞：图标列表的选中变化 → 停在哪个 App 图标上；辅助功能坐标换算；读属性的小函数）、`DockWindows.swift`（一个 App 的窗口：辅助功能表 + 别的桌面上的，并表的纯函数 `merge` / `resolveIDs`；切过去、关掉；点图标收起要的在屏窗口、全屏、隐藏、最小化 / 还原那几扇）、`DockClick.swift`（点前台 App 的程序坞图标就收起它（隐藏或最小化）、再点回来，issue #75，2026-12-08：全局鼠标监听只听不吞、做什么的纯函数）、`WindowShots.swift`（缩略图：当场截、主线程外缩小、最多留 20 张，切换器那份 40 张）、`DockPreview.swift`（控制器：什么时候弹、换、收，点了切过去 / 关掉；面板是普通 NSPanel + `PreviewHost`）、`DockPreviewView.swift`（面板内容和 `DockPreviewModel`）、`WindowSwitcher.swift`（窗口切换器，2026-12-14：⌥Tab 列所有窗口、按住挑、松开切，§10「程序坞预览」）、`WindowSwitcherView.swift`（它的面板内容和 `WindowSwitcherModel`）、`SwitcherWindowCache.swift`（每个 App 上次读到的窗口，拿窗口服务器的全表核对，没变不再问，2026-12-28，PR #119）、`DockPreviewLayout.swift`（纯函数：缩略图多大、一排放不下就缩再换行、面板摆哪、选哪块屏、鼠标还算不算在附近 `keepsOpen`、离开后的倒计时 `Linger`） |
| `FinderMenu/` | （访达右键，第十一族，2026-11-08；拍板和做法在 §10「访达右键」）`FinderLink.swift`（扩展交过来的网址：解析和凭证、拷贝的字、交给 App 打开哪些都是纯函数，`perform` 做那一步）、`NewFile.swift`（新建文件：自带五种模板在 `Resources/new-file/`、数据目录「新建文件模板」文件夹、重名让开、自定义后缀的框）、`FinderMenuItem.swift`（每一项放哪：显示不显示、放不放第一层、默认值、旧写法迁移、设置页预览的排法）、`FinderKeys.swift`（访达里的 ⌘X 剪切、⌘V 移动：第四处事件拦截，issue #33）、`FileMoves.swift`（移动到 / 复制到、剪切 / 粘贴、替身、彻底删除；动文件的一条队 `enqueue`、不覆盖的改名 `land`、记账的临时名 `temporary`）、`Archives.swift`（压缩、解压到这里，系统 tar / ditto / gunzip / compression_tool / aa / unzip / hdiutil）、`CompressOptions.swift`（「其他格式和选项…」的小面板：格式、级别、分别压缩）、`ZipNames.swift`（读 zip 的中央目录：名字的编码、加没加密）、`NameRepair.swift`（修复乱码文件名，扩展里有一份逐字一样的）、`FileFlags.swift`（显示 / 隐藏 隐藏文件、隐藏所选项、扩展名）、`FileHash.swift`（拷贝哈希）、`IconCleanup.swift`（吸附到网格并整理：认窗口 / 桌面、访达脚本、撤销，2026-12-18）、`FinderMenuPopup.swift`（按快捷键在鼠标旁边弹出同样的几项，网盘里也能用，2026-12-31）、`FinderScripts.swift`（右键里的脚本：什么时候出、给扩展的名单、点了怎么跑，2026-12-31；设置页是 `Settings/FinderScriptsPage.swift`） |
| `BluetoothSnooze/` | （睡眠关蓝牙，插件，2026-11-17；做法在 §10「睡眠关蓝牙」）`BluetoothSnooze.swift`（睡前关、醒来只打开自己关掉的、授权；私有接口 `Bluetooth`、盖子和外接屏 `Machine`；什么时候关的纯函数 `shouldTurnOff`）。设置页是 `Settings/BluetoothSnoozeTab.swift` |
| `SmoothScroll/` | （平滑滚动插件，2026-11-17，issue #14；拍板和做法在 §10「平滑滚动」，规矩在 mac-overlay-panel §11 第三处）`ScrollSmoothing.swift`（纯函数：哪些滚轮归它管、修饰键和反向、滚多远、指数逼近的 `Motion`、去抖 `Bounce`、停用的 App 和游戏、别的改滚轮的工具）、`ScrollTap.swift`（滚动线程：事件拦截、按屏幕刷新出帧、合成事件的记号；`ScrollShared` 是主线程和它之间唯一的共享）、`SmoothScroll.swift`（主线程：跟着插件和授权起停、设置和前台 App 写给滚动线程、醒来和回到前台时重建） |

| `AppShortcuts/` | （App 快捷键，插件，2026-11-17；拍板和做法在 §10「App 快捷键」）`AppShortcuts.swift`（控制器：看着 ⌘ 单独按住、到点再确认、读菜单、弹 / 收面板）、`CommandHold.swift`（单独按住 ⌘ 的状态机，纯函数）、`MenuShortcuts.swift`（主线程外读前台 App 菜单栏里的快捷键，还原成符号的纯函数 `keys`）、`AppShortcutsView.swift`（面板内容、`AppShortcutsModel`、排版的纯函数 `AppShortcutsLayout`）。设置页是 `Settings/AppShortcutsTab.swift` |
| `KeyRemapping/` | （键位映射插件，PR #43，2026-11-22；做法在 §10「键位映射」）`HIDKey.swift`（源键 / 目标键的 HID 用法目录：键帽名、🌐、F1–F24、媒体键）、`HIDKeyMapping.swift`（读写一个键盘服务的 `UserKeyMapping`，纯函数 `plan`：只撤自己写的、和规则一模一样的已有条目算自己的）、`KeyRemapping.swift`（插件的起停、每把键盘的规则、键盘连上 / 断开的 IOKit 通知、移除和退出时撤销）；设置页 `Settings/KeyRemappingTab.swift` |
| `TrackpadGestures/` | （触控板手势插件，issue #59，2026-11-28；拍板和做法在 §10「触控板手势」）`FingerGesture.swift`（识别的纯函数：一个设备上三到五指的轻点 / 长按、单指在四个角的轻点 `FingerGesture`、同一种连着两下算双击 `TapSequence`；改写自 Trackpad Edges（MIT），许可全文 `Resources/trackpad-gestures-LICENSE.txt`）、`TrackpadGestureBindings.swift`（十七种手势各绑了什么：全局动作或启动器命令，偏好里一行一种、认不出的行原样留着；系统的三指手势占没占着 `TrackpadSystemConflicts`）、`TrackpadGestures.swift`（`Shell/Touchpad` 的订阅者：框架线程上的识别器 `GestureTracker`、主线程上轻点 / 双击怎么分 `TapDispatch`、角落的一下让给系统的点按 `ClickYield`、边缘滑动发键打触感、跟着插件和绑定订 / 退订）、`EdgeSlides.swift`（边缘滑动每条边做什么、每步距离、触感、细调 `EdgeSlide`，触感节奏 `HapticCadence`，发媒体键 / 方向键 `EdgeEffect.perform`；2026-11-30 E1、E2）、`EdgePointer.swift`（边缘滑动时钉住指针：第六处事件拦截，`PointerPin` 纯状态 + 拦截线程）、`AppSwitcher.swift`（边缘滑动的切换 App：最近用过的先后 `RecentApps`、一轮 `AppSwitch`（纯的）、面板；E2）；设置页 `Settings/TrackpadGesturesTab.swift`（另有「高级…」：每步距离、触感、细调、切换 App 一排几个） |
| `SnippetExpand/` | （片段展开，2026-11-22；11-24 起不是插件，2026-12-05 起归功能「片段」；拍板和做法在 §10「片段展开」「片段开关」，规矩在 mac-overlay-panel §11 第五处）`SnippetKeyword.swift`（关键词的规矩：能打出来的字、长度、重名 / 撞前缀 / 全是字母的提醒，纯函数）、`KeyBuffer.swift`（拦截线程上攒的那几个字：哪些键清空、词首、取最长，纯状态）、`KeywordTap.swift`（拦截线程：只听的事件拦截、认出关键词投回主线程、删关键词的 ⌫ 带记号）、`SnippetExpander.swift`（主线程：跟着「打关键词展开片段」、片段这个功能、授权和关键词起停；展不展开、输入法组字、删再粘贴并还原剪贴板、便签正文里就地换、带填空的交给剪贴板面板）。设置在 设置 › 片段 `Settings/SnippetsTab.swift` + `Settings/SnippetExpandSection.swift`（「关键词」一组 + 「高级…」里不展开的 App）；关键词存在片段上（`ClipItem.keyword`，clips.keyword 列） |
| `macos/KittyToolsAsk/` | 命令行小工具 `kittytools`（#113）。只有 `main.swift`：认参数、连 App、把点了哪个打出来；另编进 `Shell/AskWire.swift`、`Shell/LocalPeer.swift`。构建设置在 `Config/Ask.xcconfig`。 |
| `macos/KittyToolsLaunchpad/` | 启动台的独立程序坞入口（#93）。`Entry.swift` 只向包住自己的 App 发固定网址，`Launchpad.icon` 是薄荷色网格图标。构建设置在 `Config/Launchpad.xcconfig`。 |
| `macos/KittyToolsNowPlaying/` | 正在播放服务 target（XPC，不在 `KittyTools/` 里，2026-11-13 刘海岛扩展第 2 期）：`main.swift`（入口、`NSXPCListener`、合并通知再读、推给 App、替 App 发命令）、`MediaRemote.swift`（全仓库唯一碰私有框架 MediaRemote 的文件：读、通知、封面、支持的命令）、`NowPlayingWire.swift`（和 App 那份逐字一样的约定）；设置在 `Config/NowPlaying.xcconfig`、`NowPlaying-Info.plist` |
| `macos/KittyToolsFinder/` | 访达扩展 target（不在 `KittyTools/` 里）：`FinderMenu.swift`（只画菜单，点了用 App 的网址交过去）；设置在 `Config/Finder.xcconfig`、`Finder-Info.plist`、`Finder.entitlements` |
| `Screenshot/` | `ScreenCapture.swift`（逐屏冻结帧 + 同一刻的窗口 Z 序快照）、`RegionSelector.swift`（框选会话、每屏一个遮罩、选区几何纯函数）、`SelectionView.swift`（遮罩画面与交互：图层绘制、窗口悬停、手柄、放大镜、工具栏；第五轮体检 H1 按原来的 MARK 拆出同目录的 `SelectionView+Accessibility.swift`（旁白）、`+Drawing.swift`（画面）、`+Toolbar.swift`、`+Annotations.swift`、`+Text.swift`、`+Output.swift`、`+Mouse.swift`（鼠标、跟手）、`+Keyboard.swift`；2026-12-16 加 `+PickText.swift`（在图上选字：识字时用实况文本把选区里的字标出来、拖选、拷贝））、`Redaction.swift`（一键打码：认手机号、邮箱、卡号、身份证号和密钥，识字框换成打码框，2026-11-12；密钥 2026-12-30）、`ElementFinder.swift`（悬停认窗口里的元素：问指针下那扇窗口的主人这一点上是什么、往上取框；裁剪 / 过滤 / 去重、换层是纯函数，2026-11-08）、`ScreenshotOutput.swift`（PNG、快速保存、另存为）、`PinPanel.swift`（钉图；第二轮体检 F1 起还有「钉住剪贴板里的图」的取图、解码、找位置）、`PinPinch.swift`（钉图的触控板捏合：Kitty 不在前台时系统的捏合到不了钉图，指针停在钉图上时订 `Shell/Touchpad` 的触点、自己认两指张合，2026-12-12）、`LiveText.swift`（实况文本的识别器：钉图选字、截图框选里的在图上选字和拷贝图中文字共用，PR #45）、`Annotation.swift`（标注模型，显示与导出共用 draw，M10）、`EditorToolbar.swift`（HUD 主工具栏 + 样式托盘，M10，Whisker 重做）、`TranslationCard.swift`（截图翻译盖回截图上时选区外的译文卡片：放不下的段、点开的那一段，2026-11-08）、`FlyCard.swift`（截图飞入右下角 + 快门声，Whisker S1；录屏第 3 批起录屏的最后一帧也从这里飞，落地多播放符号和时长 `VideoMarks`）、`ScrollCapture.swift`（长截图会话：边框、侧边面板、抓帧循环、自动滚动）、`ScrollStitcher.swift`（长截图拼接，纯逻辑）、`ShotKeys.swift`（截图时能改的 21 个键，2026-11-06）、`AnnotateOverlay.swift`（标注遮罩：整屏压暗、图居中、滚动与缩放、工具栏和样式托盘、出图；长截图按 A 和截图历史里双击都用它，2026-10-26）、`ScrollCanvas.swift`（长图画布：只画看得见的那一段 + 标注交互，标注层复用 `AnnotationCanvas`）、`ShotHistory.swift`（截图历史：原图 + 标注 + 缩略图存 <数据目录>/shots/，记录在主库的 shots 表，按天数和总量清理，2026-10-26）、`ShotHistoryWindow.swift`（历史窗口和模型：筛选、按天分组、每条的操作、缩略图缓存）、`ShotHistoryView.swift`（历史窗口的界面：网格 + 预览 + 操作）、`Clothesline.swift`（晾衣绳：面板、什么时候滑下来 / 收起、挂上 / 取下、卡片上的动作，第十族 2026-10-26）、`ClotheslineLayout.swift`（晾衣绳的几何与时机：排法、垂度、菜单栏那一条、收不收，纯函数）、`ClotheslineMotion.swift`（晾衣绳的动作：卡片绕夹子的弹簧摆、绳子被砸 / 被拉的起伏、滑下来的重力，纯值类型；2026-12-09 替掉原来的 verlet 质点绳子 `ClotheslineRope.swift`）、`ClotheslineView.swift`（晾衣绳的内容：绳子、卡片、夹子、悬停和鼠标 `CardMouse`）、`ShotShelf.swift`（CleanShot 式常驻缩略图，Whisker D；录屏第 3 批加视频卡 `ShelfCard.Kind.video`，右键菜单 / 旁白动作同一份 `ShelfCard.menu`）、`SharePicker.swift`（右键「共享…」弹系统的共享面板，挂在另放的 1 点锚点窗口上：常驻缩略图、晾衣绳、截图历史、钉图共用，产品体检 C5 2026-11-27）、`TextRow.swift`（荧光笔贴着字行，2026-12-30）、`ShotFileName.swift`（截图文件名规则，同日）、`RecordPen.swift`（录屏时在画面上画，同日）、`TextProofWindow.swift` + `TextProofView.swift`（对照原图改字，同日）、`OCRTable.swift`（识字还原成表格，同日）、`SelectionView+WindowGroup.swift`（按住 ⌘ 一起截几扇窗口，同日）、`StylePanel.swift`（「更多样式」的五条滑杆，同日）、`ShotPaste.swift`（截完一键贴进 App：菜单的顺序、记住贴过的、切过去等它接得了键盘再按 ⌘V，2026-12-30 §10「截图四件」）、`ShotUpload.swift`（截图「上传并拷贝链接」：S3 兼容存储（SigV4 自己签）/ WebDAV（复用 `Storage/WebDAV.swift`）的配置、对象名、链接、拷贝格式、上传和刘海岛进度，2026-12-19 §10「截图上传」）、`HoverKeyPanel.swift`（常驻缩略图和晾衣绳共用的面板：指针在卡片上停够、指针下面真是它、最近没在别处打字时临时当 key 接 ⌘C / ⌘S / Esc，移开就还；划词取词前 `releaseAll`，第五轮体检 A3 2026-11-18）、`SizeField.swift`（遮罩里的尺寸胶囊：就地输入宽高、比例菜单）、`WindowShot.swift`（单击窗口截下时的透明圆角 + 两层阴影：画面用冻结帧，单独截的那扇窗口只借形状、补别的 App 挡住的地方；第五轮体检 N1，2026-11-19）、`ShotCountdown.swift`（延时截图的倒数：录制 HUD 的倒数态 + 临时 Esc；第五轮体检 N2）、`VideoTrimWindow.swift`（录屏的修剪窗口：系统的修剪条选首尾，交给 `VideoJob.trim` 存成「… 修剪版」，第七轮体检 N5）、`ScreenRecorder.swift`（录屏会话：SCRecordingOutput 先写到同卷、系统不清理的地方再挪进快速保存目录、白名单面板的例外过滤器、选区边框、菜单栏停止项、中断与闪退恢复，录屏第 1 批；第 2 批加倒数、放弃、帧率 / 倒数 / 光标设置；第 3 批挪好后取最后一帧 `poster`；第 4 批按录制条开关配声音 / 麦克风 / 点按（`Options`、`configure`）、开录前问麦克风授权、麦克风断开；录制条（四个开关：系统声音、麦克风、显示点按、显示按键） `RecordBar` 在 `EditorToolbar.swift`、框选是 `SelectionView` 的 `.record` 模式；手测反馈第 1 批起点按圈由 `InputOverlay` 画，`configure` 只管声音，过滤器例外多并一个它的窗口号 `exceptedOwnWindows`）、`RecordingJoin.swift`（录制分段拼接，issue #48：暂停过的录屏是几段系统录制管线写的 mp4，停止时 / 闪退后恢复时拼成一个——视频逐样本原样拷贝、时间戳按源轨道编辑表换算后加上前几段总长（画面不动的那截停在上一帧，不留空编辑段），声音几段排进 composition 解码再编一条连续 AAC；`@concurrent`；起点和时间戳换算是纯函数）、`InputOverlay.swift`（录屏里显示用户的输入，手测反馈第 1 批 2026-10-01：显示点按开着时盖在被录区域上的透明 NSPanel（普通实例、不接鼠标、层级 popUpMenu + 2），global / local 鼠标监听，按下圆盘 / 右键空心环 / 拖动跟随 / 松开涟漪都是 CALayer 动画；坐标换算、形状、哪些自家窗口上不画是纯函数；手测反馈第 2 批加按键提示：录制条「显示按键」开着时同一块窗口底部居中的 HUD 胶囊，global / local 的 keyDown 监听（global 要辅助功能授权），键名复用 `HotKey.display`，内容和停手清空是纯状态 `Keys`，位置是纯函数；显示点按 / 显示按键任一开着就建窗口）、`RecordingHUD.swift`（录制 HUD：倒数 / 录制中两态、红点呼吸、计时、放弃两下、停止，普通 NSPanel 状态栏层级、能拖，录屏第 2 批；第 4 批录制态加只读声音状态（系统声音 / 麦克风，开录时的麦克风断开变橙）；录音第 5 批加录音形态 `medium = .audio`：电平 `LevelMeter`、暂停 / 继续、「没听到声音」、底部居中从底边长出来；手测反馈第 3 批加录音的待录态 `State.ready`：[系统声音][麦克风] ｜ [✕][●]，来源开关读写 `Prefs.audioRecordSource`，开始后原地换成录制态；第七轮体检 N8 录音计时下面写这次用的麦克风）、`MicrophoneCapture.swift`（只录麦克风的录法，第七轮体检 N8：AVCaptureSession + 选的那个麦克风 + AVCaptureAudioFileOutput 写 m4a，暂停续写、连接上的电平、出错自己收好文件；要边录边转时同一个会话另挂一路 Float32 样本交给 `LiveHooks.listen`）、`RecordCamera.swift`（录屏叠加摄像头，2026-12-19 拍板 R1–R2：屏幕上能拖的圆形摄像头小窗（普通 NSPanel、层级 popUpMenu + 2、`AVCaptureVideoPreviewLayer` 镜像）+ 悬停时下面的 [小][中][大] ｜ [✕] 控件窗口（不进画面）；框选时跟着选区右下角、开录后交给 `ScreenRecorder`（窗口号并进过滤器的例外）；默认位置、拖出屏夹回、换大小、控件放哪是纯函数）、`VideoExport.swift`（录屏转成 GIF，录屏录音第 7 批：15 fps、宽 ≤ 960、最长前 60 s，`AVAssetImageGenerator` 逐帧取、`CGImageDestination` 逐帧编（关全局调色板）、`@concurrent`；帧时刻 / 输出尺寸 / 存盘名是纯函数；常驻缩略图的 GIF 卡是 `ShelfCard.Kind.gif`，入口是视频卡的「转成 GIF」`ShelfCard.convertToGIF`）、`AudioRecorder.swift`（录音会话，录音第 5 批：AVAudioRecorder 录 m4a（第七轮体检 N8 起换成 `MicrophoneCapture`）、授权、暂停续写、20 Hz 电平与 `Levels` 历史、「没听到声音」、中断（系统睡眠 / 输入设备断开 / 磁盘）、停止后画波形 poster；收尾挪文件、闪退恢复、结果岛、菜单栏停止项和录屏共用 `ScreenRecorder` 的 `settle` / `recover` / `summary` / `makeStopItem`（`ScreenRecorder.Medium`），常驻缩略图的录音卡是 `ShelfCard.Kind.audio`；第 6 批加来源 `Source`（麦克风 / 系统声音 / 两者），后两种用 `ScreenRecorder` 的只录声音模式 `audioOnly` 当引擎，电平由它的样本回调算好投过来；手测反馈第 3 批分成两个阶段：`open()` 待录只出控制条，`start()` 才读来源、问 `allowsStart`、开录） |
| `StatusScreen/` | `StatusPreset.swift`（一个状态：标题、说明、图标、样式、电源、自动结束；自带的三个；偏好里的 JSON 和 `sanitized`）、`InputBlock.swift`（事件拦截，全仓库唯一碰 `CGEvent.tapCreate` 的地方；会话是不是锁着 `isSessionAway`）、`ExitHold.swift`（退出判断：按住 esc / 按住退出提示 2 秒，纯状态）、`Passcode.swift`（退出密码：4–8 位数字、钥匙串里的条目、密码框的输入状态，纯状态）、`StatusScreen.swift`（一次会话：进入、触碰、锁屏时让开、退出、退出后拦截的留守）、`StatusScreenView.swift`（每屏一张全屏面板 `StatusScreenPanel` 和画面）、`StatusEmoji.swift`（动画表情：16 个可选 + 眼睛的清单、静止画面、解帧、按帧换图层内容的播放；素材 `Resources/status-emoji-<id>.heics` 由 `macos/status-emoji.swift` 从 Microsoft Fluent Emoji Animated 转来）、`StatusPicker.swift`（按全局快捷键时先出的选状态面板：一排预览卡片、键盘选择、把选中卡片的位置交给会话让画面从它长到整屏）；规矩见 mac-overlay-panel §11、`StatusPresetSync.swift`（状态屏的状态接进全局同步：一个一条 + 顺序一条；2026-10-24） |
| `StatusScreen/`（2026-11-05 补） | `EmojiPack.swift`（动画表情包：挑的系统表情有 Fluent 动画版时按对照表 `Resources/emoji-pack.json` 从本仓库 release `emoji-pack-<版本>` 下载、缓存在数据目录 `emoji-pack/`（上限 50 MB，删最久没用的），开关 `Prefs.emojiPackDownloads`；表情包由 `macos/emoji-pack.swift` 生成；2026-11-17 起图标格子那 28 个里除了自带默认项用的六个也从这里下，包里只带 `StatusEmoji.bundled` 和眼睛） |
| `KeepAwake/` | （保持唤醒，第一个插件，2026-11-12；拍板和做法在 §10「插件与保持唤醒」）`KeepAwakePlan.swift`（纯函数：定时的时段、跨午夜、下一次要变的时刻、启动器「awake …」的解析、剩多久的说法）、`KeepAwake.swift`（执行层：手动的一段和定时，`ProcessInfo.beginActivity`、到点 / 醒来 / 改时间重新算、岛上说一声） |
| `MenuBarTidy/` | （菜单栏收纳，插件，2026-12-09；拍板和做法在 §10「菜单栏收纳」）`MenuBarSections.swift`（纯函数：三段名单的存法、新出现的 App 归哪段、这一刻该放行哪些、什么时候收回）、`MenuBarFlow.swift`（什么时候收、什么时候展开：纯值类型，`MenuBarTidy` 只经 `act` 走，2026-12-30）、`MenuBarAllowList.swift`（27 的考试模式白名单：私有框架 MenuBarClientCore，按名字取、取不到就没有这个插件）、`MenuBarDividers.swift`（15–26 的两条分隔线：收着时撑开把左边的图标推出屏幕，公开接口）、`MenuBarItems.swift`（辅助功能读谁在菜单栏上有图标，主线程外；读系统菜单栏画着的图标、按某个图标，主线程）、`MenuBarPanel.swift`（收起图标的面板：模型、格子、键盘）、`MenuBarLiveIcons.swift`（会变样子的系统图标此刻画什么：声音、电池、专注模式，2026-12-31）、`MenuBarMover.swift`（15–26 上从面板点开放不下的图标时照 Ice 临时 ⌘-拖过去再挪回来，第七处事件拦截）、`MenuBarCurtain.swift`（15–26 上换排时盖住菜单栏的静止图，看不见露出来又收回去那几下）、`CaptureActivity.swift`（麦克风 / 摄像头在不在用：CoreAudio、CoreMediaIO 的监听）、`MenuBarTidy.swift`（执行层：收起 / 展开、小箭头、自动收回、跟着 App 起停和系统进程重启重新上）；设置页在 `Settings/MenuBarTidyTab.swift`，第一块三排布局在 `Settings/MenuBarTidyLayout.swift`（2026-12-17 A2：拖到哪排就在哪排，点 / 右键一格出它的菜单） |
| `WindowLayout/` | （窗口布局，插件，2026-12-19；拍板和做法在 §10「窗口布局」）`WindowPlacement.swift`（纯函数：按动作和目标屏的可用区域算目标框——半屏、四分之一、三分之一 / 三分之二（竖屏换成上中下）、最大化、几乎最大化、居中，换屏按比例换算，辅助功能 ↔ Cocoa 坐标互换，几块屏排先后、窗口算在哪块屏，设不进去的大小照贴边对齐；改写自 Rectangle，MIT，`Resources/rectangle-LICENSE.txt`）、`WindowLayout.swift`（执行：辅助功能读前台 App 的当前窗口、大小 → 位置 → 大小地摆、临时关掉 AXEnhancedUserInterface、按窗口记摆之前的框好还原；mac-native §3 的 C 接口名单里）；设置页 `Settings/WindowLayoutTab.swift`（页头下面的演示 `Settings/WindowLayoutDemo.swift`） |
| `Transcribe/` | （转文字，插件，2026-12-03 立项；拍板和做法在 §10「转文字」）`Transcript.swift`（纯函数：文字稿模型、清理格式、长段拆开、.md 存取（第一行看不见的标记）、SRT / VTT 字幕切法、「听起来是英文」）、`TranscriptFiles.swift`（存哪：录音旁边同名 .md，写不进落到数据目录 transcripts/；读写 `@concurrent`）、`Transcriber.swift`（识别引擎：macOS 26 起 SpeechAnalyzer + SpeechTranscriber，语言模型登记 / 下载、选音轨、进度、取消）、`TranscribeCenter.swift`（调度：各入口交到这里，一次转一个、排队、刘海岛进度、下载语言模型、存盘）、`TranscriptDocument.swift`（一个文件的文字稿：状态、播放、查找、导出、纠错前的原文、大模型那一步的状态）、`TranscriptView.swift` / `TranscriptWindow.swift`（文字稿窗口：「文字稿 / 总结」两页、工具栏、导出）、`TranscriptAI.swift`（大模型那几步：纠错、总结、翻译的提示词和纯函数，加 TranscribeCenter 的扩展发请求、对回去）、`LiveTranscriber.swift`（边录边转：样本换 16 kHz、按采样点对齐的输入、时间换算、两路识别器、回声去重、边录边改）、`LiveCaptions.swift`（一次录制的边录边转：字幕窗、录完存 .md）、`HoldToTalkGesture.swift`（按住说话的纯函数：按哪个键、分左右的状态机、几段识别结果怎么拼、岛上露哪一截）、`HoldToTalk.swift`（按住说话：认键、按下开麦和识别、刘海岛「正在听…」、改错字、粘回光标处，2026-12-19）；设置页 `Settings/TranscribeTab.swift` |
| `Reminders/` | `ReminderSound.swift`（提示音：系统的、个人「声音」文件夹里的、自己选的文件（拷进数据目录 `reminder-sounds/`），播放最多 30 秒、处理了就停；编号的校验，2026-11-04 用户反馈）、`ReminderPhrase.swift`（启动器一句话建提醒的解析，纯函数）、`ReminderSync.swift`（提醒列表接进全局同步）、`ReminderScreen.swift`（全屏提醒，面板 `ReminderScreenPanel`）、`ReminderGlow.swift`（边框：每屏四条贴边窄窗口）、`Reminder.swift`（一条提醒：标题、说明、表情、开关、时间规则 `Schedule`、提醒方式、全屏多久、声音、催促；三条示例；偏好里的 JSON、逐字段兜底的解码和 `sanitized`；设置页的列表纯函数和摘要）、`ReminderSchedule.swift`（纯函数：一次 / 每周 / 每月的下一次、间隔按锚点和时段、`ReminderCheck.check` 此刻哪几条响 / 算错过 / 下次几点看、`reconciled`；这台电脑的状态 `ReminderState`）、`ReminderCenter.swift`（执行层：一个睡到下一刻的计时任务、锁屏 / 解锁 / 醒来 / 改时钟的监听、间隔提醒的空闲检查、挂在刘海岛上的那一条、知道了 / 稍后；专注模式里先压着的那几条）、`ReminderFocus.swift`（专注模式滤镜 `ReminderFocusFilter` 和它现在说的 `ReminderFocus`，2026-11-17）；2026-11-04，§10「提醒」 |
| `Notes/` | （便签，§10「便签」；2026-10-12 立项、2026-10-18 八批全部做完）**数据**：`Note.swift`（模型、标题 / 摘要、清洗和上限）、`NoteStore.swift`（单独的库、排序搜索、最近删除 30 天、落盘重试）、`NotesBackup.swift`（每日备份留 7 份、打不开时的恢复，和剪贴板的平行）、`NoteSample.swift`（空库首次放一条示例）。**入口和窗口**：`NoteCapture.swift` + `NoteCaptureView.swift`（⌥N 快速记一条）、`NotesWindow.swift` + `NotesWindowView.swift`（全部便签窗口的列表 / 搜索 / 工具栏 / 右键）、`NoteWall.swift` + `NotesWallView.swift`（便签墙的纯函数和视图）。**屏幕边缘**：`NoteEdge.swift`（开关、叫停、面板生命周期）、`NoteDeck.swift` / `NoteDeckModel.swift` / `NoteDeckState.swift` / `NoteDeckOptions.swift` / `NoteDeckLayout.swift` / `NoteDeckPill.swift` / `NoteDeckPanel.swift` / `NoteDeckView.swift`（药丸、标签列、状态机、几何、设置、面板）。**打开的便签**：`NoteSheet.swift` + `NoteSheetModel.swift` + `NotePanel.swift`（那叠和浮动共用）、`NoteFloat.swift` / `NoteFloatModel.swift` / `NoteFloatState.swift` / `NoteFloatLayout.swift` / `NoteFloatPanel.swift`（拖出来、拉大小、固定后回原位；一张一个）、`NoteFloats.swift`（同时浮几张：上限、最久没碰、几张一起记位置，2026-10-22）、`NoteFields.swift`（标题 / 正文输入框）、`NoteColorPicker.swift`（颜色菜单的「其他颜色…」：系统取色面板、最近用过，2026-10-22）。**正文**：`NoteTextView.swift` + `NoteTextView+Images.swift`（显式搭的 TextKit 1；样式只改属性；组字期间不重排不落盘）、`NoteStyles.swift`（行距、五种任务方框、代码块、文字颜色）、`NoteMarkdown.swift`（不用正则的扫描器、标记藏 / 露）、`NoteTasks.swift`（任务和列表的纯函数）、`NoteTaskBox.swift`（任务方框自己画的圆角方框：几何、五种画法、记号取色；2026-10-18）、`NotePaper.swift`（8 种纸色、6 种文字颜色）、`NoteImages.swift` + `NoteImageStore.swift` + `NoteImageAttachment.swift`（令牌、图片目录、附件字符）、`NoteImageCrop.swift`（图片的裁切层：几何纯函数 + 盖在正文滚动区上的视图，2026-10-22）、`NoteMarkdownFiles.swift`（整个 / 单条的导出导入）、`NoteRichPaste.swift`（往正文里粘网页、文稿：RTF / HTML 转成 Markdown，第四轮体检 X4）、`NoteSync.swift`（同步的合并规则：版本钟、状态后改的赢、墓碑，纯函数；2026-10-22）、`NoteSyncFolder.swift`（同步文件夹的写法、一轮该合什么、刹车、该写出去什么，纯函数；2026-10-22）、`NoteSyncDisk.swift`（读写同步文件夹：协调读写、没下载完的文件、缓存，主线程外；2026-10-23）、`NoteSyncer.swift`（同步的执行层：什么时候合、一轮怎么走、刹车、正在编辑的先不换、认出库被退回去了；2026-10-23）、`NoteSyncServer.swift`（连 WebDAV 服务器时本机镜像和服务器之间搬文件：pull / push、账、每轮请求数，主线程外；issue #18，2026-11-13）。规矩：编辑器、Markdown、任务、颜色、图片、导出导入在 mac-overlay-panel §3 §5，那叠和浮动在 §12，长相在 `mac-whisker/notes.md`，备份在 mac-clipboard §1，划词在 mac-translate §5。 |
| `Resources/` | （只记图标；别的资源记在用到它的那一格）`AppIcon.icon`（App 图标，Icon Composer 文档：icon.json + `Assets/` 每层一张 1024 px PNG，2026-11-24 美化 V6 起；Xcode 编成 26 起的分层图标、另压平一份给 15，`Base.xcconfig` 的 `ASSETCATALOG_COMPILER_STANDALONE_ICON_BEHAVIOR = all` 让那份 icns 带齐各档）、`Assets.xcassets` 里的 `AppIcon.appiconset`（平面图标 10 张，App 不用——同名的 `.icon` 在时被无声忽略——留着给 `windows/tools/app-icon.swift` 出 .ico）、`ColorIcon16` / `ColorIcon20`（平面图标的主体，菜单栏彩色图标和设置侧栏「关于」那一行，固定样子、不跟系统图标风格）、`StatusIcon`（菜单栏剪影模板图）。这些都由 `swift macos/brand-icons.swift` 生成，别手改 |

各 provider 函数签名统一，由 coordinator 里的一个 `switch` 分发。不建 registry 或 factory。

**文档**（`macos/` 下，2026-10-03 第二轮体检第 8 批）：`PLAN.md`（本文，仍有效的方案）、`HANDTEST.md`（发版前走的「真机回归清单」约 40 条 + 正在验收的那一轮的手测，新的手测往里加；2026-11-01 第四轮体检 W1 起，原来的发版冒烟清单和到 2026-10-30 的各批手测原样归档在 `docs/archive/HANDTEST-2026-10.md`）、`docs/archive/`（PLAN 挪出去的迁移期历史和已完成批次的实现记录，原样、只查不改：`PLAN-migration.md`、`PLAN-10.md`、`PLAN-12.md`、`HANDTEST-2026-10.md`）。

**并发模型（Swift 6 strict concurrency）**
- **默认全部跑在 `@MainActor`**，包括：UI、各个 store、`Database`（单连接，每次写一行小于 1ms）、watcher 的 0.3s `Timer`、热键、所有 `NSPasteboard` 读写、剪贴板搜索、旧数据导入。剪贴板访问因此天然串行，替代了 `R/mac_access.rs` 里的锁。
- **只有下面 3 类工作用 `@concurrent`**，参数和返回值都是 `Sendable` 值类型：
  1. 图片编码、hash、缩略图；
  2. Vision OCR；
  3. AX 读选中文本（先设 `AXUIElementSetMessagingTimeout(0.5)`，防止目标 App 卡死时拖住主线程）。
- 搜索留在主线程：M2 用 5000 条压测，测出卡顿再挪出去（`ponytail:` 注释写明上限）。
- **网络**：provider 写成 `nonisolated` async 函数。开启 `NonisolatedNonsendingByDefault`（approachable concurrency 自带）后，它在调用方所在的 actor 上执行；`URLSession` 本身是异步的，不需要额外的 actor。
- **会话取消**：`TranslateCoordinator` 持有 `currentTask`，新会话开始时 `cancel()` 旧的；各服务在 `withTaskGroup` 里并行执行，每张卡片可以单独重试。这一套替代了 Tauri 版的会话代数、fanOutKey、pending 重放和前端超时计时器。
- **C 回调**：Carbon 热键的回调本来就在主线程投递，回调里用 `MainActor.assumeIsolated {}`。

**单实例**：`applicationDidFinishLaunching` 最开始检查 `NSRunningApplication.runningApplications(withBundleIdentifier:)`。如果有更早启动的实例，就对它所在的包再 `NSWorkspace.open` 一次（LaunchServices 给它发 reopen → 进设置；只 activate 的话没窗口的菜单栏 App 什么也不显示，第 9 批评审改），然后自己 `NSApp.terminate(nil)`。LaunchServices 不保证同一 bundle id 只跑一份，比如从挂载的 DMG 里运行一份、/Applications 里又启动一份。约 5 行。

**窗口体系**
- **App 入口与菜单栏**：
  - `@main enum Main` 先分流 OCR 子进程，普通 GUI 再进入 `KittyToolsApp: App`，用 `@NSApplicationDelegateAdaptor` 挂 AppDelegate，~~唯一的 scene 是 `MenuBarExtra(.menu)`~~（D 阶段：菜单栏图标和菜单改成 AppKit `NSStatusItem`（`Shell/StatusItem.swift`，图标要做动效），这里只留一个不插入菜单栏的 MenuBarExtra 当 scene）。
  - **原生悬停提示**（2026-11-16，PR #28 SeyoZhou）：GUI 入口在创建 `NSApplication` 前单独注册 `NSInitialToolTipDelay = 600`（毫秒，`Prefs.toolTipDelay`），截图工具栏和其它原生提示仍由 AppKit 显示，等待从系统默认的 1.5 秒降到约 0.6 秒、整个 App 一样。只注册进程内默认值（注册域），不写持久偏好、不进 `Prefs.defaults`（不导出、不同步），OCR 子进程不注册；用户自己 `defaults write` 的应用级或全局值仍优先。此键不是公开 API，系统不认时退回系统默认。本机 macOS 27.0.1 探针（不弹窗、不动鼠标，读 AppKit 私有的 `NSToolTipManager._toolTipDelay`）：不注册 1.5、注册 600 后 0.6；**提示管理器建好之后再注册不生效**（仍是 1.5），所以只能放在 `Main` 里、不能并进 AppDelegate 注册的 `Prefs.defaults`。PR 作者屏上实测首次悬停到提示出现 0.637 / 0.622 秒，默认 1.544 秒；完整 App 的截图工具栏和别的系统版本按 HANDTEST 验。没加开关：系统默认延迟本身不是我们的功能，嫌快的用户可以 `defaults write` 覆盖。
  - `LSUIElement=YES` 保留：macOS 26 的普通 GUI 入口在 `KittyToolsApp.main()` 前设为 `.regular`，程序坞 / ⌘⇥ 图标从启动起显示并保留到退出；其他系统启动时仍不显示图标。OCR 子进程不走 GUI 入口，不创建 `NSApplication`。
  - ~~菜单项：剪贴板历史 / 划词翻译 / 输入翻译 / 复制即译（Toggle）/ 设置… / 退出。快捷键用 `.keyboardShortcut` 显示；热键为空时显示「未设置」。~~ 现状（N15、体检 A26）：按 `HotKeyAction.sections` 分三节，和快捷键页同名同序，每节末尾接那一节的 `MenuExtra`（暂停记录剪贴板、复制即译、有钉图时的两项）；右边是当前生效的快捷键，没设 / 注册失败的留空；最后 设置… / 关于 / 检查更新…（正式版）/ 退出，启动器的内置动作读同一份。
  - 菜单栏图标默认用单色模板图（2026-09-29 第 9 批起设置 › 通用可改成彩色 App 图标或隐藏，见 §12「菜单栏图标手测」）。左键点击直接弹菜单（HIG 做法），去掉 Tauri 版「左键打开主界面」。
- **`OverlayPanel: NSPanel`**，~~建两个实例~~（现在 5 个：剪贴板面板、剪贴板 ⌘Y 大卡、启动器、启动器 ⌘Y 快速查看、翻译浮窗；细节见 mac-overlay-panel §1）：
  - 剪贴板面板：~~680×520，固定大小~~（透镜指令条：720 宽，和启动器同位置、顶边锚定在可见区 20%，高度按条数伸缩，见 mac-whisker §6）。
  - 翻译浮窗：420×560，最小 360×400，~~用 `setFrameAutosaveName` 记住位置~~（2026-09-28 体检 A13：默认跟随鼠标出现在光标右下，只记用户拖过的位置，`present(anchor:)` + `frameName`，见 mac-overlay-panel §1）。
  - `styleMask` 在 `init` 里一次写全，包含 `.nonactivatingPanel`（初始化后再改不会生效，这正是 Tauri 版不得不 swizzle 的原因）。`canBecomeKey=true`，`canBecomeMain=false`，`isFloatingPanel`，`level=OverlayPanel.windowLevel`（2026-12-21 起程序坞之上、菜单栏之下；原来 `.floating`，§10「面板层级与截菜单」），`hidesOnDeactivate=false`，`becomesKeyOnlyIfNeeded=false`，`collectionBehavior=[.canJoinAllSpaces, .fullScreenAuxiliary]`，`isMovableByWindowBackground=true`。
  - 显示只调 `orderFrontRegardless()` + `makeKey()`，**永远不调** `NSApp.activate`。
  - **点外关闭**（剪贴板面板）：显示时装一个 global 和一个 local 的左右键按下监听，隐藏时在主线程成对卸载。点中的窗口如果是任意一个 `OverlayPanel`，不关闭（点击时实时判断）；固定（pin）状态下也不关闭。
  - **翻译浮窗失焦隐藏**：`windowDidResignKey`，未固定才隐藏。
  - **固定只管「点别处 / 失焦不收起」**（2026-09-28 体检 A9 用户拍板，推翻下面原来照搬 Tauri 的「翻译浮窗固定时 Esc 不关」）：Esc、⌘W（`OverlayPanel.performKeyEquivalent` 统一处理，三块浮层都认）、再按热键一律收起；剪贴板面板 ⌘P / 底栏图钉切换固定，设置页不再有「点击面板外部时关闭」。
  - **Esc**：通过响应链的 `cancelOperation(_:)` 交给 SwiftUI 状态逐层处理。
    - 剪贴板面板：对话框 > 多选 > 关闭（固定时也关闭）。
    - 翻译浮窗：对话框 > 历史面板 > 关闭（固定时也关闭，2026-09-28 起）。
    - 顺带修掉 Tauri 版原生 Esc 监听抢先关闭面板的问题（`src-tauri/src/plugins/mac_overlay_panel.rs:365-370`）。
- **设置窗**：`SettingsWindow` 用 `NSWindow` + ~~`NSTabViewController(tabStyle: .toolbar)`，每个 Tab 一个 `NSHostingController`~~ 一个 `NSHostingController` 装 SwiftUI `NavigationSplitView`（侧栏 + 搜索 + 页头，D 阶段，见 mac-whisker §6 设置）。
  - 不用 SwiftUI `Settings` scene：在 LSUIElement 应用里它会被压到其它 App 后面，而且 `openSettings` 只能在 SwiftUI scene 环境里调用，浮层上的齿轮按钮调不到。
  - `show()` 的顺序：先把三块浮层（剪贴板、启动器、翻译浮窗）按正常隐藏路径收起（包括作废翻译会话，对应 `src-tauri/src/windows/mod.rs:3683-3685`），再 `setActivationPolicy(.regular)`、`makeKeyAndOrderFront`，随后 `NSApp.activate()`；关闭时共用 `leaveDockIfNoWindows`：macOS 26 沿用普通 GUI 启动时的 `.regular`，不再切换策略，程序坞 / ⌘⇥ 图标保留到退出；其他系统在最后一扇普通窗口关闭后切回 `.accessory`。
  - macOS 14 起 `activate()` 是协作式的，不保证一定成功。M3 实测三个入口，到不了最前面就退回 `NSApp.activate(ignoringOtherApps: true)`（已废弃但可用），并写进 `mac-overlay-panel` 技能。
  - 首次安装打开通用页并盖欢迎引导（N14）；~~版本更新后自动打开关于页~~（2026-09-28 体检 A29：更新后不开设置窗、不抢前台，刘海岛「已更新到 x」+ 本版摘要，全文在「关于」）。
- **依赖注入**：
  - 在 `AppDelegate.applicationDidFinishLaunching` 里按顺序创建：`Database` → `ClipboardStore`、`HistoryStore` → `ClipboardWatcher` → `TranslateCoordinator` → 两个面板 → `HotKeyCenter`，通过 init 传递。
  - 根视图用 `.environment(store)` 注入。
  - 偏好用 `@AppStorage`，键名集中写在 `Prefs.swift`，**沿用旧的 camelCase 键名**，默认值用 `UserDefaults.register(defaults:)` 注册；旧偏好换语义时在 `Prefs.migrate()`（启动时紧跟 registerDefaults，幂等）里升级一次，比如 2026-09-28 的排除 App 关键词 → bundle ID 列表。
  - （2026-09-26：默认值以 `Prefs.swift` 为准，不再对齐 Tauri）默认值基本照搬 Tauri，只有一处不同：`translateServiceEnabled` 默认只开 builtin。Tauri 默认还开了有道，全新安装没有密钥，浮窗里会一直挂着一张有道的错误卡。
  - 热键在模型里用 Optional 表示，nil 就是不注册。
  - 不用 DI 容器，也不为了测试去抽 protocol。

---

## 5. 功能迁移映射

已归档到 `docs/archive/PLAN-migration.md` §5（5.1 剪贴板历史、5.2 翻译、5.3 共享外壳：Tauri 行为到原生实现的逐项映射，path:line 指 master `ee615b3`）。只是迁移期的记录，不是规格；§11 里「PLAN §5.x …行」这类引用去那里找。

---

## 6. 数据与配置迁移

已归档到 `docs/archive/PLAN-migration.md` §6（新存储位置、钥匙串条目、旧数据导入；旧版导入 2026-09-26 已删）。现在的库和每日备份见 `Storage/Database.swift`、`Storage/Backup.swift` 和 mac-clipboard 规则。

---

## 7. 里程碑

已归档到 `docs/archive/PLAN-migration.md` §7（M0–M6 的交付物和验收标准；`HANDTEST.md` 里「M1 #1–#5、M2 #2…」指这里的验收条目）。M7 起的里程碑见 §10。

---

## 8. DMG 打包、签名、发布流水线

### 8.1 配置文件

下面是 M0 时的骨架，完整的值以 `macos/Config/*.xcconfig` 为准。

**`macos/Config/Base.xcconfig`**
```
// 版本号唯一数据源；build-dmg.sh 从产物的 Info.plist 读回
MARKETING_VERSION = 0.0.1
CURRENT_PROJECT_VERSION = 1
APP_BUNDLE_ID = com.yy.kitty-tools.native
PRODUCT_BUNDLE_IDENTIFIER = $(APP_BUNDLE_ID)$(BUNDLE_ID_SUFFIX)
// .app 名、可执行文件名和显示名（N16，之前叫 Kitty Tools Native）；Tests.xcconfig 的 TEST_HOST 也读它
APP_PRODUCT_NAME = Kitty Tools
PRODUCT_NAME = $(APP_PRODUCT_NAME)
PRODUCT_MODULE_NAME = KittyTools
MACOSX_DEPLOYMENT_TARGET = 15.0
ARCHS = $(NATIVE_ARCH_ACTUAL)
SWIFT_VERSION = 6.0
SWIFT_DEFAULT_ACTOR_ISOLATION = MainActor
SWIFT_APPROACHABLE_CONCURRENCY = YES
CODE_SIGN_STYLE = Automatic
DEVELOPMENT_TEAM = HTX9F4KG39
ENABLE_APP_SANDBOX = NO
ENABLE_HARDENED_RUNTIME = YES
GENERATE_INFOPLIST_FILE = YES
INFOPLIST_FILE = Config/Info.plist
INFOPLIST_KEY_LSUIElement = YES
INFOPLIST_KEY_LSApplicationCategoryType = public.app-category.productivity
// 下面是从模板 target 层搬来的其余设置（ASSETCATALOG_*、LD_RUNPATH_SEARCH_PATHS、ENABLE_PREVIEWS 等），值照抄
#include? "Secrets.xcconfig"
```

**`Debug.xcconfig`**
```
#include "Base.xcconfig"
BUNDLE_ID_SUFFIX = .dev
APP_PRODUCT_NAME = Kitty Tools Dev
```

**`Release.xcconfig`**
```
#include "Base.xcconfig"
BUNDLE_ID_SUFFIX =
CODE_SIGN_INJECT_BASE_ENTITLEMENTS = NO
```
最后一行的作用：不让 `get-task-allow` 进入发布包，否则以后公证会被拒。

**`Config/Info.plist`**（局部文件，会和自动生成的 Info.plist 合并）
- `NSAppTransportSecurity` › `NSAllowsArbitraryLoads = YES`：AI 服务端点由用户填写（可能是 http 的自建服务），和 Tauri 版（reqwest）的行为一致。
- `NSLocalNetworkUsageDescription`：「用于连接局域网内的大模型翻译服务」。
- `CFBundleLocalizations = [zh-Hans]`：让系统菜单、弹窗、关于面板显示中文。
- `KittyBuiltinZhipuKey = $(ZHIPU_BUILTIN_KEY)`：值来自不入库的 `Secrets.xcconfig`（把 `.env` 里 `KITTY_BUILTIN_ZHIPU_API_KEY` 的值抄过去）。
  - 安全性和 Tauri 版把 key 编进二进制相同：两种都能被提取出来，接受。
  - 仓库是公开的，但这个值不会进 git。

### 8.2 `macos/build-dmg.sh`（只有路径 B）

以脚本本身为准（发布约束写在它头部注释里），这里不再贴全文。流程：archive → 校验 changelog 有本版条目 → `codesign --verify` → 查 `get-task-allow` → `lipo -archs` → 拷进暂存目录并放 Applications 链接 → 出 DMG（产物名跟 `PRODUCT_NAME` 走：`Kitty Tools_<版本>_arm64.dmg`，卷名 `Kitty Tools`）→ `hdiutil verify` → `ditto -c -k --sequesterRsrc --keepParent` 出 App 内更新用的 `<名字>_<版本>_arm64.zip`，当场解开按 `Updater.requirement` 验签 → 写更新清单 `macos-update.json`（版本号、zip 的下载地址、sha256、大小、发布页；2026-11-09 issue #12）→ 生成 `notes.txt`。

几个选择：
- DMG 格式用 ULMO（LZMA，2026-12-09 由 UDZO 改）：同一个 0.10.6 的包 17.35 MB → 13.49 MB（−22%），`hdiutil verify` 2.5 → 3.0 s。Apple 文档「Packaging Mac software for distribution」要 UDZO，说的是签名、公证的 Developer ID 映像；路径 B 不签 DMG、不公证，ULMO 在 macOS 10.15 起都能开，最低版本 15 用得上。同时量过 Release 改 `-Osize`：二进制 22.06 → 18.44 MB，但 ULMO 的 DMG 只再小 0.44 MB、更新 zip 小 0.87 MB，没量过速度，不改。
- 默认带窗口背景和访达摆位：背景 `Config/dmg-background.tiff`（设计区 600×400 在左上角、整张 2560×1600 pt 防窗口拉大露白，@1x + @2x，由 `swift macos/brand-icons.swift` 生成，改产品名或文案时改脚本重跑），先做可写映像、AppleScript 让访达摆好图标再压成只读；摆位是尽力而为，没有控制访达的权限或 `DMG_LAYOUT=0` 时照样出包，只是没有背景。
- 路径 B 的 DMG 不签名。用 Apple Development 签 DMG 也过不了 Gatekeeper，只会多一次评估。
- entitlements 检查先存进变量再判断，避免 `pipefail` 下 `grep -q` 提前退出导致漏报。
- 如果 archive 时报 `No Account for Team`，加 `-allowProvisioningUpdates`。
- `changelog.json` 格式和 Tauri 版相同（`[{version, date, summary, changes:[{type, scope, text}]}]`），校验和生成 notes 都用系统自带的 `jq`。

### 8.3 路径 B：没有 Developer ID（D7：长期采用）

- 签名：Apple Development，开 Hardened Runtime，不公证。
- 用户安装步骤：
  1. 打开 DMG，把 App 拖进 Applications。和 Tauri 旧版同名：先删掉（或让访达替换）/Applications 里旧版的 `Kitty Tools.app`；从 Kitty Tools Native 升上来的，把旧的 `Kitty Tools Native.app` 也删掉，开机自启可能要在 设置 › 通用 重新打开一次。
  2. 双击时被系统拦下，提示「未打开」。签名是有效的，所以提示不是「已损坏」。
  3. 到「系统设置 › 隐私与安全性」点「仍要打开」（尝试打开后约 1 小时内有效），然后输入密码。也可以直接执行 `xattr -dr com.apple.quarantine "/Applications/Kitty Tools.app"`。
- **只有第一次安装要做上面的步骤**；之后走 App 内更新（D8），下载的包不带隔离标记，不用再放行。
- 比现在的 adhoc 签名好的一点：签名要求绑定在证书上，所以更新后辅助功能授权不会丢。

### 8.4 路径 A：有 Developer ID（D7 已定不做；仅留作将来入会时的步骤备忘，不写任何文件）

1. Account Holder 在 developer.apple.com 的 Certificates 页面，或 Xcode › Settings › Accounts › Manage Certificates 里，创建 Developer ID Application 证书。
2. 执行 `xcrun notarytool store-credentials kitty-notary --apple-id <Apple ID> --team-id <TEAM_ID>`，交互输入 App 专用密码。凭据存在钥匙串里，不进仓库。
3. 新建 `macos/ExportOptions.plist`（`method = developer-id`，`teamID = <TEAM_ID>`）。
4. 在 `build-dmg.sh` 里做两处改动：
   - 把取 `APP` 的那一行换成 `xcodebuild -exportArchive -exportOptionsPlist … -exportPath "$OUT/export"`，再从导出目录取 App。
   - 在 `hdiutil verify` 之后追加：`codesign --sign "Developer ID Application" --timestamp "$DMG"` → `xcrun notarytool submit "$DMG" --keychain-profile kitty-notary --wait` → `xcrun stapler staple "$DMG" && xcrun stapler validate "$DMG"` → `spctl -a -vvv -t open --context context:primary-signature "$DMG"`（期望输出 `source=Notarized Developer ID`）。
5. 当场跑通并验证。公证失败时用 `xcrun notarytool log <submission-id> --keychain-profile kitty-notary` 查原因。
6. 只公证 DMG 这一层。极端情况下（用户把 App 拷出来、卸载 DMG、再离线首次打开）会找不到公证票据，暂不处理。
7. 从路径 B 切到 A 时签名要求会变：用户需要重新授权一次辅助功能，钥匙串条目也会弹一次访问确认。

### 8.5 发布

1. 版本和 tag：Phase 1 发布版为 `0.1.0`，tag 是 `macos-v0.1.0`（打在 `main` 分支上，原名 `macos-native`）。原生版的版本号与 Tauri 版的 0.1.x 各自独立。
2. （2026-09-27 起）在本仓库 github.com/YyAdnBug/kitty-tools 的网页上发**正式 Release**（标 latest，本机没装 `gh`）：tag `macos-v<版本>`，附 `build-dmg.sh` 出的 DMG（首次安装）、`_arm64.zip`（App 内更新下载它）和 `macos-update.json`（App 内更新先读 latest 上的它，不走 API；2026-11-09 起，见 mac-native §7）。和 Tauri 版的仓库无关。~~旧：勾选 pre-release，不要勾 Set as latest release。~~Tauri 的 updater 读的是 `releases/latest/.../latest.json`，一旦被原生版顶成 latest，Tauri 全平台的更新都会 404。
3. ~~GitCode：在确认它的 `releases/latest` 会排除预发布版本之前，不在 GitCode 上发布。~~（2026-09-27 废止，同下）（2026-11-25 起）GitHub 发完、核过之后跑 `macos/publish-gitcode.sh macos-v<版本>`，把这个 release 原样搬到 GitCode 镜像、换上那边的清单，给国内用户（§10「GitCode 国内分发」）。
4. ~~发布后，在 master 工作区执行 `pnpm release:verify`。不修改 `releases/latest.json`。~~（2026-09-27 废止：那是 Tauri 仓库的约束，原生版发在本仓库）
5. CI：Phase 1 不做。以后需要时用 `macos-15` runner，并 `xcode-select` 到 `Xcode_26.3`，保持和本机同一版本。

---

## 9. 风险与已知坑

已归档到 `docs/archive/PLAN-migration.md` §9（迁移期的风险表）。还有效的坑大多写进了规则：TCC 授权跟着签名走（mac-native §6）；浮层焦点、中文输入法、粘贴时序、热键非独占（mac-overlay-panel）；macOS 26 没实测（mac-whisker §2「26 分支」）。15.4 起的剪贴板访问隐私（`accessBehavior`）由设置 › 通用「权限」里「剪贴板访问」一行处理。

---

## 10. 以后迁移启动器和截图时要提前知道的约束

这里只列约束，现在不写任何脚手架。

> 2026-10-03 瘦身：每块只留约束、已拍板决定的结论和不做清单；各批的实现要点、实测数字、评审记录原样挪到 `docs/archive/PLAN-10.md`，按下面同名的粗体小节找。现行的实现约束在各 `mac-*` 规则里，界面规格在 `mac-whisker/<界面>.md`。以后的新批次照这个写法：这里只补一两行结论，实现要点和实测数字写进提交说明的正文。

> 2026-10-28 第二次瘦身（第三轮体检第 7 批）：各块的批次记录、实测、评审、「做的时候定的」和已经做完的进度原样挪到 `docs/archive/PLAN-batches-2026-10.md`，按同名小节找（原位置留了一行去处）；这里留拍板、约束、不做、ponytail、留给执行层的要求和还没做的。

**启动器与截图工具的迁移计划（2026-09-24 定，按用户真实使用数据排优先级）**

用户数据：启动器 3 个月 834 次，网址 82%（书签 / 手输）、App 次之，文件 8 次、kill 7 次、系统命令 0 次；截图历史 24 条里 5 条有标注、全是矩形，美化 / 水印 / 长截图 / 整屏 0 次，钉图 24 次（至 09-17），08-13 后没存过文件；热键 ⌥Space / ⌥A。

- 里程碑：M7 启动器核心、M8 启动器补全、M9 截图框选 + 输出、M10 标注 + 识字、M11 启动器网址线 + 键盘（对标 Alfred）、M12 翻译补强（对标 Bob）已完成；长截图（2026-09-25 插入）、M13 动作面板 + 文件 + 进程（文件搜索、→ / ⌘K 动作面板、⌘Y、kill）代码完成待手测，M13 没有剩下的。各里程碑的内容表原文在归档。

**已拍板（2026-09-24，对标调研后用户选定）**：
- D1 长截图、录屏：都做了。长截图 2026-09-25 改为做（按 macOS 原生方式、不参考旧版），录屏和录音 2026-09-30 立项（见下方「录屏与录音」）。框完收起遮罩、在实时画面上截：用 14.0 的 `captureImage(contentFilter:configuration:)` + `sourceRect`，不用 15.2 的 `captureImage(in:)`。
- D2 系统命令：2026-09-27 改为做——Alfred 的 18 个全做；锁屏用系统私有函数 `SACLockScreenImmediate`（找不到退回模拟 ⌃⌘Q）；只确认不可撤销的（清倒废纸篓、全部退出、强制退出再按一次 ↩，退出登录 / 重启 / 关机弹系统的确认框）；标题用中文、Alfred 关键词做副标题。unlock 做不了，切深浅色不做；kill 在 2026-09-28 体检 D12 做了。见下方「系统命令（D2）」。
- D3 文件动作面板与 Quick Look：动作面板只放零授权动作；⌘Y 嵌 `QLPreviewView`（`QLPreviewPanel` 会激活本 App）；不做目录导航和多文件缓冲。2026-09-28 体检 C7 已做。
- D4 查词 / 生词本：只用系统能力（`DCSCopyTextDefinition` + 单词模式提示词），生词本 = 收藏筛选 + CSV / TSV 导出，不引入 ECDICT；已完成，规则见 mac-translate §5.2。
- D5 系统翻译（离线、免费；2026-09-28 体检 D16「先验证」）：文档不足以确认可行，**先不做，不加 `Kind.apple`**——macOS 15 上会话只能经 SwiftUI 的 `.translationTask` 拿到，视图藏着时跑不跑、下载语言包的许可框在不激活本 App 的浮层里弹不弹得出，文档都没写；26 的 `init(installedSource:target:)` 可行但只能用已装的语言。等有 26 测试机再排期，验证清单在归档。

**开源参考（只借鉴思路，不拷代码）**：
- macshot（github.com/sw33tLie/macshot）：**GPL-3.0**，任何代码 / 文案 / 逐行改写都不能进仓库。约 6 万行 AppKit，截图 / 标注 / 钉图 / 识字 / 长截图 / 录屏都有，可看交互细节。
- Snapzy（github.com/duongductrong/Snapzy）：BSD-3-Clause，同样只借鉴思路。
- 可借鉴：多屏冻结帧用 TaskGroup 并发截（我们已排除自家窗口，比它们先藏窗口更稳）；`CGWindowListCreateImage` 在 15 SDK 已标废弃、不能用；标注用值类型 + 显示与导出共用一个 draw；文字工具叠一个 NSTextView 编辑完再提交；钉图用不激活的 NSPanel、以鼠标为锚点缩放。
- 本机调研原始记录（不入库）：`macos/build/research/`（对标路线 benchmark-roadmap.md、Alfred / iShot / Bob 明细、macshot / Snapzy 源码研究、旧版启动器 / 截图行为清单）。

**不迁**：ts / b64 / url / case / uuid / ip 小工具（2026-10-28 做了 ip；2026-11-07 时间戳、b64、url、uuid、进制、JSON、正则做成自带的脚本命令，§10「脚本命令」）、~~网站图标~~（2026-09-28 体检 D6 改为做：不联网，只读本机 Chrome 的库 + 剪贴板链接预览取到的，旧版联网抓取仍不迁）、~~Safari / Firefox 书签~~（2026-09-29 第 12 批改为做：用户「浏览器书签与历史缺少 Safari」，拍板加 Safari + 只列装了的，顺带 Firefox 和其它 Chromium 系，见下方「浏览器书签与历史（第 12 批）」）、~~汇率换算~~（体检 D11 因为要联网没做；2026-11-04 用户要，做进计算器，`Launcher/ExchangeRates.swift`）；延时、美化 / 水印、比例条、Enter 全屏、焦点窗口截图、窗口置顶、屏幕清洁、WebP；截图历史与钉图历史（复制的截图进剪贴板历史，作为唯一的历史；要再钉出来，剪贴板里的图片 ⌘K / 右键 / ⌘Y「钉到屏幕」，2026-09-28 体检 D1）。
- 热键：启动器 ⌥Space、截图 ⌥A（用户实际用的键）；编辑器工具键不带修饰的 1–4、钉图 T（沿用用户改键），不做编辑器内改键。⌥Space 只在 15.0–15.1 上注册失败，录制器已提示。

**启动器网址线（M11，2026-09-25）**
- 网页搜索和快捷链接是**同一张列表**（`SearchEngine`）：网址里有 `{query}` 的是搜索（「关键词 空格 内容」直达，勾「兜底」的按列表顺序兜底），没有的是快捷链接；cb、fy、open、find 和 quit / hide / forcequit / eject / kill 是保留关键词（`WebSearch.reservedKeywords`）。预置 13 个，新装只有第 1 个（Google）兜底（体检 A24）；兜底默认只在没有本地结果时出现（`launcherFallbackAlways` 可改成总附在最后）。
- 键盘：↩ 计算结果粘贴回原 App（没有辅助功能授权时只复制并提示），cb ↩ 交给剪贴板面板搜；⌘↩ 在访达中显示 / 只复制；⌥↩ 访达搜索、⌃↩ 用第一个兜底搜索，按住修饰键时选中行的副标题换成替代动作；Tab 补全。↩ / ⌥↩ / ⌃↩ 先确认是回车键（别的键绑定也会发这几个选择器）。
- 「常用」（体检 A22 由「最近使用」改名）里 ⌘⌫ 忘掉一项、⌘Z 放回；收藏 ⌘D（体检 D13，`launcher_favorites`，最多 8 个，空查询先列收藏、再用常用补足到 8 行）；呼出时切英文输入法（`launcherRomanInput`）默认关。
- 空搜索框列不列「常用」做成开关（issue #2，2026-11-05，lqy007700 提「隐藏常用，简洁一些」；用户定「有的人希望列出常用」，做成开关）：`launcherShowsFrequent` 默认开、注册默认值（跟着导出 / 同步走），关掉只列收藏、使用记录照记；空搜索框里一行都没有时面板只剩搜索框（`LauncherPanelView.isBare`，有错误 / 就地提示 / 动作菜单 / 新版本时照旧带底栏）。
- 2026-11-27 产品体检 A2：还原得出来的常用一条都没有时（新装、清空过、记的都还原不出来）「常用」先列系统记的最常用的 8 个 App
  （`LauncherModel.mostUsedApps`，扫目录时读的 `systemUse`；没用过的、本 App 自己不列，和收藏不重复，这几行没有 ⌘⌫），用过一次
  换成自己的记录；这次呼出里 ⌘⌫ 删掉了最后一条常用时不换（`forgotten`，评审：首页突然冒出另一列会吓人）；关了「列出常用」不出。占位文字改成
  「搜索 App、算式；空格开头搜文件」（原来「…命令或文件」，普通搜索并不查文件）。不加说明行。
- 从书签、快捷链接打开过的网址跟着源头走（issue #10，2026-11-06，0.7.3）：使用记录多记一列 `listed`（最后一次是从这两份列表打开的），这种不当「用过的网址」自己找回来、「常用」里只从现在的列表里取——浏览器里删了书签就搜不到，加回来照旧；手输打开的网址、浏览历史行打开的照旧靠使用记录搜到。修之前记下的（`listed` = 0）照旧会冒出来，⌘⌫ 或「清空使用记录」清掉。

**文件搜索（M13，2026-09-26）**
- `open 词` 打开、`find 词` 在访达中选中（⌘↩ 互换），空格开头 = open；普通搜索不混排文件（打开过的文件靠使用记录搜到）；不做 in（内容）/ tags、自定义关键词、可编辑排除目录（目录导航 2026-11-18 改为做，见下面「启动器浏览文件夹」）。
- 查询（`Launcher/FileSearch.swift`）：每个词一个 `kMDItemFSName == "词*"cdw`（拼音也能命中），范围只用主目录，路径在客户端滤（~/Library、node_modules、build 这类）；子串写法要几秒，所以 1 个拉丁字母不查。
- **授权（实测，用户选「按需申请」）**：Spotlight 按调用方的「文件和文件夹」授权过滤结果、也不弹框，所以文件结果最后一行是授权提示（↩ 逐个 `opendir` 让系统弹框）；问过之前一律不碰这些目录（`Prefs.folderAccessRequested`）。
- 2026-11-27 产品体检 B1（issue #58「启动器无法搜索文件？」）：「普通搜索不混排文件」不变；没有本地结果时，网页兜底后面一行「在文件里搜「x」」（`FileSearch.searchItem`），↩ / Tab 才把输入换成空格开头的文件搜索，之前不查 Spotlight（打字时的延迟不变）；拍板写的是「兜底前面」，实现时改到后面（主会话 2026-11-30）：前面就成了默认选中，没有本地结果时 ↩ 不再是网页搜索，拿启动器当搜索框用的人天天撞上；默认只有一个兜底，它在第 2 行照样看得见，↓↩ 就到；1 个字母、明写 http(s):// 的、「命令」表里关掉了 open 的不出。占位文字是第 1 批改的「搜索 App、算式；空格开头搜文件」，功能介绍「打开 App、文件和网页」和实际对得上，不动。
- 2026-11-27 产品体检 B2：授权提示还没问过时排在文件结果第一行（原来接在最多 50 条后面，面板只露 8 行半，等于看不见），问过、有被拒的照旧排最后（`FileSearch.rows`；最近的文件那一组的分组标题接在它下面）；带词一个文件都没找到时，「没有匹配的文件」换成一行「打开 Spotlight 设置」（↩ 打开 系统设置 › Spotlight），副标题写搜了哪些地方：主目录里 Spotlight 收录的文件，不含外接盘和 build、dist 这类目录（照查询范围 `NSMetadataQueryUserHomeScope` 和 `isExcluded`）；不另写一段说明。
- **同一次搜索打开好几个（2026-11-24，同一个反馈：「打开一个之后就丢失了，得重新输入、再卡一次」）**：拍板页 https://claude.ai/artifact/PArvDJga5L1NdPFoaTgMSE 用户「全部按推荐」。1A：文件结果（文件搜索、路径模式里的行）执行过收起也保留查询，回来时列表先照旧、重查到的没多出新文件就不换（mac-overlay-panel「启动器收起后保留查询」）；2B：保留时限 60 → 90 秒（没执行就收起的一起改，不加设置）；3A：文件行多选一起打开（`LauncherModel+MultiSelect.swift`，键位和样子照剪贴板面板，规格在 mac-whisker/launcher.md「多选」）；4A：⇧↩ 打开但面板不收不做；5A：Windows 等 mac 版手测过再排。对标：Raycast 的 Pop to Root Search（0–180 秒，连页面一起留）、Alfred 的 File Buffer、LaunchBar 的暂存区；系统聚焦没有多选。
- **文件拖出去（issue #114，2026-12-24，评估后用户「按推荐做」）**：用户常把搜到的文件直接拖进微信。剪贴板的行早就能拖（体检 D3），照搬：
  按下手势从 `ClipPress` 抽成两边共用的 `Shell/RowPress.swift`，会话、预览用 `ClipDrag`，启动器只多 `LauncherModel.dragged` / `didDrop` 两个小函数。
  规格在 mac-whisker/launcher.md「拖出去」。没做的：拖着时按 ⌥ 收起面板（面板只盖住屏幕中间上方一块，先看有没有人要）、拖 App 行（拖进文件夹会
  把整个 App 复制一份）、脚本输出的文件结果。对标：Alfred 1.2 起、Raycast 都能拖出去。已知没验的：macOS 27 上没授权的文件夹里的文件也搜得到，
  拖进开了沙盒的 App 可能读不出来（⇧⌘C 拷贝同样）。评估、出处在共享笔记 `issue-114-launcher-drag.md`，手测在 HANDTEST 同名一节。
- **搜索范围（issue #107，2026-12-22，评估后用户「做 A，搜索范围列表」）**：资料放在常驻的外接固态盘上的用户，open / find 搜不到盘上的文件。
  设置 › 启动器「文件搜索」一组多一行「搜索范围 ›」，推进子页（`Settings/FileScopePage.swift`）：主目录固定在搜，另外加的文件夹（外接盘的根、
  盘里的子文件夹、主目录外的资料夹）一行一个，「＋ −」、⌫ 删除，打开面板从 /Volumes 开始。存在 `Prefs.launcherFileFolders`（绝对路径，
  **不注册默认值**：跟着这台 Mac 插的盘走，不导出、不同步）；默认一个都没有，没加的人查询和以前一字不差（`NSMetadataQueryUserHomeScope`）。
  查询的范围 = 主目录 + 另加的里眼下连着的（`FileSearch.scopes`：/Volumes 下那块盘按挂载表看挂没挂，不碰盘；在主目录、别的范围里的不重复加），
  挂载表在 Spotlight 的队列上读；结果过滤按落在哪个范围里、取最深的那个（`isExcluded(_:home:folders:)`）：主目录照旧（~/Library 那条只管主目录），
  另加的文件夹里只滤 `excludedFolders`。搜不到时那一行的副标题改成「搜的是主目录和设置里另加的文件夹，不含 build、dist 这类目录」。
  加文件夹的那一刻在主线程外读一下它（`PathBrowser.read`），外接盘上的让系统这时候问「可移除的宗卷」（Info.plist 补了
  `NSRemovableVolumesUsageDescription`）。macOS 27.3 真盘实测（2026-12-24）：Spotlight 不按这项授权滤结果，没授权的程序也查得到，重新打开
  App 后照样搜得到。15 上可能会滤（桌面 / 文稿那几项 2026-09-26 实测会），没机器验；有人报搜不到再加一行「允许访问」读盘根。
  **Spotlight 的一个范围只管它那块盘**（同日实测：查「/」「/Volumes」，外接盘上的一个都不出）：名单里的「/Volumes」查之前换成眼下插着的
  每块盘（`FileSearch.expandVolumes`；磁盘映像、备份盘、网络盘也算在内），「/」不算盖住了盘、两个都加时都查。已经在搜的文件夹又加一遍，
  它自己照旧是结果（范围自己不算在它里面，但算在外面那个范围里）。
  不做「包含所有外接盘」开关：要自己筛掉系统盘、安装用的磁盘映像、时间机器备份盘、网络盘，插新盘时弹的授权框也不是用户这一刻点出来的；
  把盘的根加进列表就是整块盘，加「/Volumes」就是插着的每一块。对标：Alfred 的文件搜索范围列表（默认应用程序和主目录，外接盘单独加、要 Spotlight 建了索引）、Raycast 的
  Search Scopes（自建索引，另有「索引网络盘和可移除盘」开关）。`NSMetadataQueryLocalComputerScope` 会把整个系统盘带进来，不用。
  评估、对标出处在共享笔记 `issue-107-file-scope.md`。
- **查询不在主线程（2026-11-24，用户反馈打「.xl」、删「sx」都卡）**：原来 `NSMetadataQuery` 在主线程起、每到一批进度在主线程把全部结果读一遍（读一条的路径是一次进程间调用，13–110 µs）、再全部做成行排序。改成查询、读结果都在 `FileSearch` 里 `Spotlight` 自己的串行队列上（mac-native §3），读完先在队列上挑一遍（`FileSearch.shortlist`：按匹配分 → 时间 → 深浅取前 50 条，再带上使用记录里的文件——没用过的加成是 0，排不过这 50 条，结果和全部交给主线程排一样，单测 `shortlistKeepsRanking`），和上一批一样的不再交；`isTooShort` 只数字母和数字（「.x」和「x」一样宽：本机 6177 条）。量法：`PolishProbeTests` 的 `launcherFiles`（`_POLISH_ONLY=files`，-O、屏外、真查本机 Spotlight，宿主 Dev 版的授权；逐字打再逐字删，每字等 1.5 s，另按 0.1 s 一字连打；`_LOOP=files-type` 给 sample）。每个字之后（等 1.5 s）主线程最长一下，改前 → 改后：「open .xlsx」逐字 690 → 37 ms（690 是打到「.x」时，现在不查）；「␣.xlsx」169 → 32 ms；「␣report」418 → 24 ms（「␣rep」3182 条那一下 456 → 13 ms）；0.1 s 一字连打，整段最长一下「␣.xlsx」335 → 38 ms、「open .xlsx」358 → 44 ms。剩下的 25–45 ms 是结果换上时 SwiftUI 第一次排出 50 行和改高度的动画（sample 里已经没有文件搜索自己的代码）；不带前缀的普通搜索每个字同步 24–31 ms，同「美化与提速」。评审补的：过期查询那批读到一半就停（每 256 条看一次是不是最新），不拖住排在后面的新查询；同一次查询各批之间按路径记住名字和拼音；观察者再排一次队，不靠「通知不会在锁里同步发」。

**启动器浏览文件夹（路径模式，2026-11-18）**（论坛两次反馈：输 `~/.local` 只出一行，想看到下面的子目录和文件；11-09 拍板页
https://claude.ai/artifact/NQLWKFVipMqoqDabJ2ZQTf 当时没回，11-18 拍板页 https://claude.ai/artifact/BMbwNiPSrhLinB5W1JhAyQ「全部按推荐，除了 1B」
= 只做单栏、右栏预览先不做；材料在主检出 `macos/build/research/launcher-path-browse-2026-11-09/`、`launcher-file-browser-2026-11-18/`）
- 以 `/` 或 `~/` 开头（单独一个 `~` 当 `~/`；`~foo`、相对路径、空格开头不算）就只出路径的行（`Launcher/PathBrowser.swift`）。输入正好是一个
  存在的文件夹（末尾有没有 `/` 都算；包不算）就列它里面的东西，第一行是这个文件夹本身（↩ 打开它，和以前一样）；最后一段没打完就在上一级里
  先按名字开头、再按名字中间筛（名字中间至少两个字、不带隐藏项；点开头的只比开头：真机实测 `~/L` 带出一串点文件后改的）。顺序同访达按名称排，最多 200 行（2026-12-30 前是文件夹在前、50 行），多的最后一行「还有 N 项」（↩ 在访达中打开）。
- **当前文件夹和隐藏项（2026-12-30，用户「区分一下当前文件夹和下级文件夹，隐藏的目录没有展示出来」；先做了三个带标题的分组，用户嫌简陋、
  文字太多：「用 UI 交互代替文字性描述」「直接按照访达的顺序展示就行」）**：第一行是面包屑，点哪一截去哪一级（放不下从前面省成「…」），粗体的是现在这个
  文件夹；里面的文件夹行尾一个箭头，点了进去（同 Tab）；不写种类、所在位置、修改时间。隐藏的（点开头、带隐藏标记的 `/usr`、`~/Library`）
  原来没打字时不列，现在照访达按名称排在原位、淡一点；文件夹在不在前跟着访达的设置（`_FXSortFoldersFirst`，没勾过是混排）。主文件夹的点文件一百多项
  排在最前会淹掉桌面、下载（ueli #1214），所以面包屑行尾有一只眼睛（⇧⌘.，同访达），关了就不列、记住（`Prefs.launcherPathHidden`，默认开；里面没有
  隐藏的就不出眼睛）。`.DS_Store`、`.localized`、`Icon\r` 几乎每个文件夹都有，没打字时不列；根目录下的 `.nofollow`、`.resolve`、`.vol` 是系统的特殊
  入口，走进去位置判断认不出受保护的文件夹，同样不列。行数上限 50 → 200：本机主文件夹看得见的 19 项、隐藏的 107 项，50 行列不全。
- **回上一级、面包屑固定（2026-12-31，用户「怎么快速返回上一级」「地址是否要固定在顶部，滚动到底下会消失」，对标后「三处一起改」）**：
  - 原来只有 ⇧Tab，哪里都没写。对标（官方文档）：⌫（Alfred）、⇧Tab（Raycast）、←（LaunchBar）、⌘↑（访达）。现在 ⇧Tab、⌘↑、⌫ 都行，写进速查表，
    面包屑的上一级悬停提示「返回「X」（⌘↑）」。⌫ 只在列着一个文件夹、路径以 / 结尾、光标在最后时退一级（`goesUpOnDelete`；原来只删掉 /、列表不变）；
    `~/`、`/` 照常删字（按住不放能清空），文件夹不存在时也照常（在改错字）。← 不用：要移光标。
  - 往上走（键、点面包屑）后选中来的那一支（`PathBrowser.branch`，`goToPath`），Tab 就能回去；目录没读到时等读到了再选。
  - 面包屑那一行固定在列表上面（`LauncherModel.pinnedRows`、`LauncherPanelView.pinnedRow`），还是 results 的第 0 行、照旧能选中；最多几行连它一起算。
    ⌘1–9 从下面第一条看得见的行起编，它不编号（↩ 就是打开它）。筛选时没有这一行。
  - 路径模式里没有 ⌥↩ 访达搜索、⌃↩ 网页搜索（拿一条路径去搜没用）：提示、⌘K、键都没有，按了响提示音。
- 键：Tab 进文件夹（行上带好补全「输入的目录 + 名字/」，保留 `~` 和符号链接的写法）、回上一级见上一条（`PathBrowser.parentQuery`）、↩ 打开、
  ⌘↩ 在访达中显示、→ 照旧开动作菜单。文件搜索（open / find）结果里的文件夹按 Tab 也进来。
- 读目录在主线程外（mac-native §3），按目录缓存到面板收起，打字只在内存里筛；没读到先留着上一次的结果，过 0.15 秒还没到写「正在读取…」。
  读之前先看位置（解开符号链接后）：桌面 / 文稿 / 下载 / iCloud 云盘没问过授权不读（↩ 允许访问，同文件搜索的开关）；别的 App 的容器、
  第三方云盘里面不读（↩ 在访达中打开）；`/Volumes` 下的外接盘、网络盘先点一次「允许读取」（`Prefs.launcherVolumesAllowed`，这台电脑自己的、
  不注册默认值）；读不了的（系统直接拒绝）说没有权限。实测：~ 约 120 项 0.16 ms，/usr/bin 932 项 4.8 ms + 排序 3.2 ms，10 万项约 0.7 s。
  评审补的（独立审查，读代码得出、没实测弹框）：先按输入的样子判断位置、再解开链接判断（解开要 stat 路径上每一段）；按小写比（盘不分大小写，
  `~/documents/`）、去掉 `/System/Volumes/Data`；日历、通讯录、照片图库里面也不读；列目录时链接指到受保护位置的不跟过去 stat；
  提示行的名字不读磁盘；目录还没读到时 ↩、⌘1–9 只响提示音（不打开上一次的行）。ponytail：卡住的网络盘上的读、图标、在不在的检查都占着
  并发线程池（每个目录同时只读一次），真碰到卡死再给它们单开线程。
- 顺手修掉主线程 stat：直达项不再出路径（以前每敲一个字 `fileExists`）；路径行的图标按类型取，App 和不知道类型的按路径在主线程外取
  （`LauncherIcons.load`）；Tab 补全不 stat；收藏、常用里的文件和目录外的 App 在不在，呼出时在主线程外查（`checkPresence`）。
- 路径的行的 ⌘K（文件搜索的结果、常用里的文件同样）：在终端中打开 ⌘T（设置 › 访达右键「用 App 打开」里排第一的终端，没有就是系统「终端」；
  选中文件开它所在的文件夹）、拷贝文件 ⇧⌘C、复制终端写法的路径 ⌥⌘C（`FinderLink.shellText`）。移到废纸篓只在主文件夹里面给（主文件夹本身、
  它下面的系统文件夹、资源库第一层不给），仍不二次确认，岛上多一个「放回」（`FileMoves.land`，不覆盖）。（并进 0.10.1 时和第五轮体检 U5① 合成一个：岛上的按钮是「撤销」，用 `LauncherModel.putBack`——原处有同名的报错、不覆盖，设置里脚本的「移到废纸篓」同用它）
- 真机实测（按需，`TEST_RUNNER_KITTY_LIVE_PATH=<报告目录>` 跑 `PathBrowserTests/liveRealFolders()`：Dev 版身份读本机真实文件夹，
  只读、不改偏好）：2026-11-18 本机 20 个输入都在 25 ms 内（/usr/bin 第一次 24.6 ms，别的 0.4–4.5 ms），没问过授权时文稿 / 桌面 / 下载、
  日历、别的 App 的容器都只出提示行、没弹框；报告在主检出 `macos/build/research/launcher-path-live-2026-11-18/`。
- 不加开关（跟着「启动器」）。右栏预览、底部一排图标按钮不做（拍板 1B、8A）；Windows 等 mac 真机试过再跟（拍板 16A）。

**系统命令（D2，2026-09-27）**
- 关键词照抄 Alfred、默认全开，不做改关键词 / 逐个开关 / 排除名单；规格在 `mac-whisker/launcher.md`「系统命令」。带对象的 quit / hide / forcequit / eject 是「关键词 空格」模式（同文件搜索：列一次对象、打字只过滤、不记使用）。
- 执行在 `SystemControl`（面板先收起；单测、截图自检从不真执行）。要 apple-events entitlement + `NSAppleEventsUsageDescription`（强化运行时下没有它，发给别的 App 的 Apple Event 会被静默拒绝），被拒时刘海岛说明并打开 系统设置 › 自动化；其余命令不要新授权。
- 确认：清倒废纸篓、全部退出、强制退出第一下只上膛，同一行同一个键再按一次才执行。
- 2026-11-27 产品体检 B3：quit / hide / forcequit / eject / kill / port / open / find 带汉字的中文叫法（提示行原来就认的那几个，`SystemCommands.Verb.aliases`、`FileSearch.aliases`）后面接空格也当关键词——「退出 微信」「文件 报告」「进程 node」，同「提醒 10分钟 喝水」一套规矩（`LauncherCommands.spoken`，搜索一开头在别名换回原关键词之后换）。全拼不算（tuichu 是退出也是推出）。让给：带参数的脚本、网页搜索关键词、后面有词时整句对得上的 App / 内置动作 / 系统命令（「端口 扫描」是那个 App，「退出 kitty」是退出 Kitty Tools，「推出 全」是推出全部磁盘）；只打了「退出 」照样进模式（「退出」两个字本身就对得上退出 Kitty Tools）。「命令」表里那条关掉了、别名改过或清空了的不认（改了以后旧词不再认），别的命令的别名改成这个词时听用户的（别名先换）。
- 2026-11-27 产品体检 C1：普通搜索里 App 那一行在运行时，⌘K（右键同一份）在打开那一节后面多「退出」「隐藏」「强制退出」，执行同带对象模式（`SystemControl`，不记使用、面板先收起），能做哪几样同 `SystemCommands.lists`（`SystemCommands.running(at:)`：按包路径找正在运行的 App，经符号链接装的连解开链接后的路径一起比，退出时用它自己报的路径；隐藏着的不给隐藏）。强制退出照「确认」那一条：第一下只上膛，再按 ↩ 才放行（⌘K 里没有它的键位，确认放在 ↩ 上）。没在运行的不出；带对象模式里不另加。

**启动器新功能（体检第 6 批，2026-09-28，D6 D8 D9 D11 D12）**
- 读浏览器的库一律先克隆到临时目录再读、读完删（Chrome 开着时库被它锁着）；小查询在主线程，整表这类大读交给 `/usr/bin/sqlite3` 进程外（mac-native §3）。
- 网站图标（D6）只用本机浏览器里已有的图标，不联网；浏览历史（D8）默认关，排在本地结果后面、最多 5 行，不算本地结果；系统设置面板（D9）按 .appex 的 Info.plist 认，**还没在真机上逐个核对 45 个能跳到**（`HANDTEST.md`「体检第 6 批」第 3 条）；计算器加单位换算 / 进制（D11）；汇率 D11 时因为要联网没做，2026-11-04 补上（`ExchangeRates`：汇率表联网取、存进偏好，过 6 小时再取）；kill（D12）↩ SIGTERM、⌘↩ SIGKILL（上膛），挡掉 loginwindow 和本 App。

**浏览器书签与历史（第 12 批，2026-09-29，用户「浏览器书签与历史缺少 Safari……还没安装」，拍板加 Safari + 只列装了的）**
- 浏览器表一处定义（`Launcher/Browsers.swift`），设置里只列装了的；偏好两个键 `launcherBrowserBookmarks` / `launcherBrowserHistory`，默认书签只开 Chrome、历史都关。
- Safari 受完全磁盘访问权限保护，又没有请求授权的 API：读失败按 `Browsers.failure` 分「需要授权 / 没有文件」，不弹框、不缓存，设置里给「去授权」。
- **别家也会被系统挡**（2026-12-28，用户反馈「之前我直接打开 Chrome 就会提示找不到书签」）：macOS 27 起 Chrome、Edge、Brave、Firefox 的数据目录默认不让别的 App 读（发布说明 161835690、178668601），名单在系统的安全数据里、随时会加，所以不按浏览器写死。目录列不了时原来当成「没有文件」，页面说「没找到书签文件」。现在每家一样：一个文件都没找到就再列一次数据目录（`Browsers.missing`），EPERM = 系统不让读，EACCES = 文件夹自己的权限不让读（系统设置里没有开关管它，另说一句、不给「去授权」），别的才是没找到、写怎么才有。**要的授权不是一项**（`Browser.access` / `accessPath`）：Safari 是完全磁盘访问权限；别家在「文件与文件夹」里展开 Kitty Tools、打开那一家，不用给完全磁盘访问权限。没读成的一律不缓存，授权后切回来就重读。
  - 2026-11-27 产品体检 C2：新装时书签开 Chrome + 系统默认浏览器那一家（`Browsers.defaultBrowser`：`NSWorkspace.urlForApplication(toOpen:)` 对 https、按 bundle id 对表；认不出、就是 Chrome 的不写，注册的默认 Chrome 不动）。Chrome 留着（评审）：Arc 的 Bookmarks 常常是空的，只开它什么都搜不到；这台先开同步、老 Mac 后加入时也不会把老 Mac 的 Chrome 书签关掉。书签开着、系统却不让读时（2026-12-28 起不只 Safari：Chrome 默认开着，被挡了系统不弹框，不提示没人知道），启动器打够两个字的搜索结果第 2 行「允许读取 X 书签」（↩ 打开系统设置那一页；第 1 行之后：↩ 按不到、又一定看得见；别的结果一行都没有时不加），只提示一次：这次打开里一直留着、收起后记下（`Prefs.launcherAccessHinted`，按要去的那一项记：Safari 一个、别家合用一个；这台自己的，不注册默认值）。看的是上次重读书签的结果（`Bookmarks.denied`），打字时不碰文件。Safari、Firefox 的库是 WAL，克隆要连 -wal。Arc 侧栏里的书签、Safari / Firefox 的图标库不读（ponytail）。

**翻译服务 logo（第 13 批，2026-09-30，用户 2026-09-29「期望内置一些常用的 logo icon……我的 DeepSeek，OpenCode」，拍板「内置常见厂商 + 自动取官网图标」）**
- 不用 logo.dev 或任何第三方图标聚合站（要注册拿 token，运行时取图还会把用户用了哪些服务透露出去）；内置图只取各家官网 / 官方站点自己声明的图标（来源表在归档）。厂商按可注册域名认（`AIVendor`，关思考分档也读它），认不出的取官网图标存在本地，都没有就是品牌色块首字母。

**录屏与录音（2026-09-30 立项，用户「需要开始实现录屏和录音功能……风格要保持和我们系统风格一致」）**
- 拍板：方案页 https://claude.ai/artifact/5zCumGF6N4SwNMBBgwyn3k 的 27 项（R1–R12 录屏、A1–A6 录音、C1–C9 共用）+ 13 条默认细节，用户「全部按推荐」；原文和调研出处在归档。
- 定下的要点：录制管线用系统的 `SCRecordingOutput`（不能暂停、不能调码率，录制中改配置会停录；ponytail，升级路径是自己用 AVAssetWriter 写）；录屏复用截图框选；**本 App 的窗口**：过滤器排除整个本 App，再把剪贴板面板、启动器、翻译浮窗、设置窗、钉图这几类窗口列进例外，刘海岛、飞行卡片、常驻缩略图、遮罩、录制边框 / HUD / 停止项永远不进；系统声音默认开、麦克风默认关、混成一条音轨；mp4 + H.264（第二轮体检起可选 HEVC），超过编码上限的等比缩；录音先麦克风（`AVAudioRecorder`，m4a，能暂停），系统声音复用录屏管线、导出 m4a；新增授权只有麦克风；中断统一收尾、保住已录的部分（C6）；录制不占截图的忙碌标记，录屏和录音互斥。
- 第 0 批实测结论、分批、手测反馈三批的摘要已归档到 `docs/archive/PLAN-batches-2026-10.md`（§10「录屏与录音」）；现行约束在 mac-overlay-panel §8–§10，界面在 `mac-whisker/capture.md`，手测 `HANDTEST.md`「录屏 / 录音手测」1–67。

**录制暂停（issue #48，2026-11-23，kemezeto 提「临时有事想先暂停、忙完接着录，最后一个文件」）**
- 拍板：方案页 https://claude.ai/artifact/VTDuHoPgFhX3Q4sCqrgaCH 的 Q1–Q8，用户「全部按推荐」；探针、实测数字和对标在 `macos/build/research/issue-48-record-pause/report.md`（不进提交）。对标：⌘⇧5 / QuickTime 录屏不能暂停，QuickTime 录音 / 录影 ⌥点录制钮暂停，CleanShot 3.8 起录屏能暂停（控制菜单 + 快捷键）。
- 现状：录音来源是麦克风（默认）时 0.3.0 起就能暂停（`AVAudioRecorder` 续写同一个文件）；录屏和录音的系统声音 / 两者走 `SCRecordingOutput`，它（15–27 SDK）没有暂停。
- 定下的（Q1 录屏 + 录音系统声音 / 两者一起做；Q2 暂停时停流）：暂停 = 停流、这一段写完落盘（不录屏幕、不占麦克风、菜单栏的录制指示灭、不防睡眠），继续 = 写到新的工作文件、新开一条流（同一条流停了不能再开，实录 -3812；新建到开始录 0.09 s），不倒数（Q7）。暂停中锁屏、睡眠、显示器睡眠不结束，回来接着录；被录的屏变了、再按快捷键、放弃照常收尾；不自动结束（Q6）。计时和时长不算暂停的时间。停止时几段由 `RecordingJoin` 拼成一个 mp4（只录声音的直接导出成一个 m4a），约 1.2 GB/s（探针），超过 1 s 出「正在存储…」岛；拼不成各段分开存、打不开的段（继续时没开起来、停止时最后一段没按时写完）不拼、单独存，结果岛说「存成了 N 个文件」；拼到一半退出（退出只等 5 s）的半截记在 `Prefs.compressingFiles`、下次启动删，各段还在、recover 重新拼。「进行中」另记所有段（`Prefs.screenRecordingParts` / `audioRecordingParts`，不注册默认值），闪退后下次启动先拼再挪（第七轮体检 E12：记录等拼好、挪完才删，打不开的段也挪进保存目录、岛上标出来）。从没暂停过的录制只有一段，走原来的路。
- 拼法（实测，探针第一到四版）：composition + Passthrough 最快（1.1–2.3 GB/s），但系统录制只在画面变化时写帧，暂停前画面不动的那截视频轨比音轨短，拼完成空编辑段、解码出黑帧；`scaleTimeRange` 拉长最后一帧 Passthrough 导不出（-11800 / -16364）。所以视频逐样本拷贝、按源轨道第一个有内容的编辑段换算时间（H.264 重排 0.067 s），前一段最后一帧显示到下一段第一帧；声音 composition 解码（系统去掉每段的 AAC 预热）再编一条：成品视频、声音都只有一个编辑段，不靠播放器认中间的编辑表。
- 入口（Q3）：录屏 HUD 的 ⏸（录音 HUD 原来就有，三种来源都能点了）、刘海岛耳朵「暂停 / 继续」、全局动作「暂停 / 继续录制」（`HotKeyAction.recordPause`，加在枚举末尾、不设默认键、归「录制」）：快捷键页、速查表「录屏」组照常列；菜单栏、启动器、主界面只在录屏 / 录音录着时列，叫「暂停录制」/「继续录制」（`ActionState.lists` / `isRunning`）。菜单栏停止项不改（左键照样停止）。
- 现行约束在 mac-overlay-panel「录屏 / 录音的暂停」、mac-native §3（`RecordingJoin` 的 `@concurrent`），手测 `HANDTEST.md`「录制暂停」。

**录屏叠加摄像头（2026-12-19，拍板 R1–R2「全部按推荐」，进 0.12.0）**
- 拍板：R1 屏幕上一个能拖的圆形摄像头小窗，录屏照常把它录进去（所见即所得，不另外合成进视频）；R2 录制条 [系统声音][麦克风][显示点按][显示按键] 那一段加「摄像头」开关（`Prefs.screenRecordCamera`，默认关、记住上次、设置页不重复），圆形、小 / 中 / 大三档（直径 120 / 180 / 260，默认中，`Prefs.screenRecordCameraSize`），默认放在录制区域里的右下角（整屏放可见区右下角）、离边 24，左右镜像，能拖到任何地方；只录声音没有。对标：Loom 的气泡、CleanShot X 的摄像头叠加（录屏时画面上一个圆窗，悬停出大小和关闭）。
- 做法（`Screenshot/RecordCamera.swift`）：小窗是普通 NSPanel（层级 popUpMenu + 2，同点按圈：框选时高过截图遮罩才看得见、拖得动），画面是 `AVCaptureVideoPreviewLayer`（连接的 `isVideoMirrored`，不支持时翻图层）；录屏过滤器排除整个本 App，`ScreenRecorder.exceptedOwnWindows` 把小窗的窗口号并进例外，录制中途开 / 关、拖动由每秒的 `refreshFilterIfNeeded`（`SCStream.updateContentFilter`，不停录）跟上。大小在悬停时小窗下面那条 HUD 控件里换（[小][中][大] ｜ [✕]，另一扇窗口、不在例外里，不进画面）；✕ = 关掉摄像头（偏好写回关）。框选时（`SelectionView.syncCamera` → `SelectionSession.showCamera`）跟着选区右下角走（0 ms），拖过就留在原地（这一次框选 + 录制里，不记偏好）；交回 `.record` 留给录屏，别的结果收掉——只收这次框选自己摆出来的（录屏中截图的框选不碰），而且在遮罩收起、结果交回之后才收（停摄像头在主线程等设备关好）。默认位置压着录制条（框选时，整屏录制程序坞藏着时录制条进了选区底部）、录制 HUD 待的那块和按键胶囊最宽时的那条（录制时）就抬到它们上面 24（`defaultFrame` 的 `avoid`）。
- 授权（`NSCameraUsageDescription` + entitlements `com.apple.security.device.camera`，Hardened Runtime 下缺了系统静默拒绝）：同麦克风（mac-overlay-panel §8），框选时只记偏好、有授权就当场开摄像头，没问过的遮罩收起后、倒数前问（麦克风之后、显示按键之前）；被拒照样开录、小窗收掉、开关弹回，警告岛和麦克风 / 辅助功能的并成一条（`ScreenRecorder.deniedNotice`，七种组合各一句），拒绝过的收尾时打开系统设置的摄像头页（`Result.cameraDenied`，麦克风页优先）；找不到摄像头同样收掉，岛说「找不到摄像头」。
- 我替用户定的（拍板页没写到）：录制 HUD 在 ⏸ 前面也加一颗摄像头开关（录制中途开 / 关；中途打开时没问过授权当场问——系统框会录进画面，用户自己点的；拒绝过的岛上给「打开系统设置」，不自己打开；授权框开着时录制已收尾的，允许了也不开回来）；暂停时小窗不收、摄像头不停（还看得到自己、继续时不用重开），**暂停中锁屏 / 睡眠才停摄像头**（小窗画占位，继续或解锁回来再开）；录完 / 放弃 / 取消（含倒数中取消）时边框、HUD 那一刻收，**小窗等文件写完（`tearDown`）才收**（先收的话视频结尾几帧没有它、GIF 每圈结尾闪一下）；摄像头断开 / 会话出错自己收，录制中出岛「摄像头断开了」；开不起来分两种：这台 Mac 没有摄像头（「找不到摄像头」、开关弹回）和有摄像头但这会儿开不了（被占着、出错：「摄像头这会儿开不了」、开关不动），原因记日志；录屏中截图时小窗框选期间不接鼠标（`isPassive`）；小窗上挂了旁白的自定义动作（小号 / 中号 / 大号 / 关掉摄像头）；拖过的小窗换到另一块屏框选时回到新选区的右下角；拖过的位置只管这一次（下次回右下角）；没拖过时换大小按右下角重摆，拖过的按中心换；松手出了屏夹回中心所在（或最近）的那块屏；同步不带摄像头开关（跟着这台 Mac 的摄像头和授权，`SettingsSync.localKeys`），导出照带；设置 › 通用 › 权限页不加摄像头一行（只在录屏里用到，被拒时岛上有入口）；录屏中截图时小窗仍浮在截图遮罩上面（不接鼠标）、冻结帧里没有它（同点按圈：层级在状态栏以上）。2026-12-19 独立审查后修了 14 条（停录时小窗晚收、让开录制条 / 胶囊、主线程阻塞的先后、暂停锁屏停摄像头、授权等待中的几种收尾、开关动画两遍、录屏中截图抢鼠标、多屏、开不起来的原因、先开再露、旁白、提示文案）。
- `ponytail:` `startRunning` / `stopRunning` 在主线程直接调（同 `MicrophoneCapture`），耗时没实测（每次记在日志「摄像头开了 / 停了：N ms」）；录制中从 HUD 打开时卡的那一下点按圈、按键胶囊会停住、录进画面。真机日志超过约 150 ms 再挪：会话放进以 `DispatchSerialQueue` 作执行器的 actor（要在 mac-native §3 补一类，用户拍板）。手测 `HANDTEST.md`「录屏叠加摄像头」；截图自检 `ScreenshotSnapshotTests.renderRecordCamera()`，单测 `RecordCameraTests`。

**录成 GIF（issue #73，2026-12-08，wenruoa 提「录制前加一个选项，可以选择录制为 GIF」）**
- 拍板：方案页 https://claude.ai/artifact/FrLBPS1LxvoiQ2y1hcKKr9 的 8 项，用户「全部按推荐」。对标：CleanShot X 框选后在录制条上选视频还是 GIF；⌘⇧5 没有 GIF；Kap 录完导出；Gifox、LICEcap 只录 GIF；GIF 都不带声音。原来已经能出 GIF（视频卡 / 截图历史 / 晾衣绳的「转成 GIF」），要先录成视频再多点一下。
- 定下的：录制条最前面一个「GIF」开关（后面一条分隔线，`Prefs.screenRecordGIF`，默认关、记住上次、设置页不重复、不加单独的动作）；开着时系统声音、麦克风、边录边出字变灰（`ScreenRecorder.Options` 这次不录声音、不问麦克风授权，它们自己记的值不动），显示点按、显示按键照常画进画面；录制 HUD 声音图标的位置换成只读的「GIF」小标；录满 1 分钟自动停（`Reason.gifLimit`，= `VideoExport.maxSeconds`，暂停的时间不算）。
- 还是先录成视频、停下再转（不边录边编：要另接一路画面输出，暂停、闪退恢复都得另写）：正常停或录满 1 分钟、要存的正好一个文件时 `finalize` 不挪那段录像（`Result.gif`，「进行中」留着），AppDelegate 走 `VideoJob.gif`（进度岛带「取消」、结果岛）转进快速保存目录「录屏 <开录时刻>.gif」，转好删掉录像、记进截图历史、按「截完图放哪」出 GIF 卡 / 挂绳子（不飞最后一帧）；转不成或取消了把录像照常挪进去、出视频卡。中断、失败、暂停过的几段没拼成一个照常存成录屏（视频卡上还能转）。代价是停下后要等：每秒录像约 0.4 s（录屏第 7 批实录，2560 × 1440 → 960 × 540 每帧约 25 ms），1 分钟约 23 s，内存约 5 MB。
- 现行约束在 mac-overlay-panel「录屏」那一条和「转成 GIF」，界面在 `mac-whisker/capture.md`「录屏」「声音与点按」，手测 `HANDTEST.md`「录成 GIF」。

**面板焦点：慢启动的 App 抢走面板的键盘（2026-12-08，用户报「打开某个应用还没打开，再呼出剪贴板 / 启动台，那个应用打开了，input 失去焦点」）**
- 拍板：方案页 https://claude.ai/artifact/Qisjq3QGScsAkyjh3VdeKR 的 D1–D6，用户「全部按推荐」。对标：Maccy（源码）、Alfred 默认、Raycast 紧凑模式都是不激活的面板、丢焦点就收起，LaunchBar 激活自己、默认自动隐藏；没有一家抢回焦点。
- 根因：面板不激活本 App，系统看不出你已经转去做别的事，访达 / 程序坞启动的 App 启动时那次激活照样批下来（Apple：用户激活了别的 App 它才安静地留在后面；协作式激活只有活跃的 App 管得到）。本机 27.0.1 探针（独立小程序，不进仓库）：它还没启动完就被激活（`isFinishedLaunching` false），面板 5–10 ms 后 `resignKey`，`didLaunch` 再晚约 70 ms；光 `makeKey` 就当场拿回、稳住（1 秒后它出窗口也没再抢）；从后台调原 App 的 `activate()` 前台回得去；面板自己激活本 App 也挡不住（那一轮启动是探针发起的，不完全代表程序坞）。面板当 key 时 `NSApp.isActive` 报 true，前台其实没变（看 `frontmostApplication`）。
- 定下的：判据和拿回的做法在 `Shell/LaunchSteal.swift` 文件头（①呼出前就开始启动 ②启动时那一下：还没启动完或启动完不到 2 秒 ③呼出以后没有落到别处的按键 / 点击、没切桌面；同一次呼出对同一个 App 最多 3 次；丢 key 后 50 ms 判）。拿回时前台先还给它之前的那个 App（D3：粘贴照旧粘到当时的前台，也就是原 App），`makeKey` 前再核一遍（等的时候点了别处、⌘Tab 走了就不拿），被它清掉的粘贴目标（便签）放回去。翻译浮窗、启动台丢 key 就收的照旧收，只是被认出的这一下不算失焦（D4；因此它们失焦收起晚 50 ms）。已经开着的 App 自己跳出来不管（D5）；范围是拿键盘呼出的 OverlayPanel 和启动台（D6），不含不拿键盘的面板、便签那叠和浮动便签。
- 现行约束在 mac-overlay-panel §2「慢启动的 App 抢走键盘」、mac-launchpad「失去 key」，单测 `LaunchStealTests`，手测 `HANDTEST.md`「面板焦点」。

**面板层级与截菜单（2026-12-21，0.12.0，分支 `claude/panel-level`；用户两张截图：卡片样式的剪贴板面板被 WPS 的「另存为」盖住；设置 › 翻译服务「+」的菜单开着时截图还是拍不到）**
- 面板被盖住的根因：所有 `OverlayPanel` 都在 `.floating`（3），别的 App 的模态对话框在 `.modalPanel`（8），同在浮动层的别家面板谁后排上谁在上。改成 `OverlayPanel.windowLevel` = `mainMenu - 2`（22）：程序坞、对话框之上，菜单栏、状态栏、菜单、截图遮罩之下；本机被动列窗口层级（`CGWindowListCopyWindowInfo`）看到微信输入法的候选窗在 `cursor - 1` 那几层、它在 3 层的只是工具条和提示，工具提示 `NSToolTipPanel` 自己摆到挂的窗口上面一层。`FilePanel` 跟着摆到它上面一层；截图悬停列表原来只收程序坞以下的层，加 `ScreenCapture.raisedOwnWindows`。便签那叠、浮动便签、钉图照旧 `.floating`（常驻在屏幕上的，不该压住别家对话框）。
- 截不到菜单的根因：12-11 那轮（`2b023154`）热键在菜单开着时当场触发、冻结完才收菜单，这条路在用户机器上是通的——系统日志里 18:08:03 菜单窗口 102229 出现、04.448 热键触发、04.519 冻结时 SCK 列着这扇窗口、04.616 才被收掉；但 macOS 27.3 上菜单画在 AppKit 包的玻璃窗口 `AppKit._NSGlassEffectWindow` 里（同一时刻 AppKit 对 0x18f55 报 makeKeyWindow 的警告，类名对上；屏上只有它，原来的 `NSMenuWindowManagerWindow` 不在 SCK 列表里），`OwnWindow.isMenu` 要「类名带 Menu」，于是被当成装饰从冻结帧里排除。改成只看弹出菜单层级（WindowManager 日志里我们的、别家的菜单同一档，截图遮罩 popUpMenu+1 在它上一档）；`freeze` 另把窗口服务器说在弹出菜单层级的自家窗口并进来（不指望它在 `NSApp.windows` 里），记一行日志带类名和层级；录屏白名单同一个 `isMenu`。顺带工具提示看得见就截进去（原来按类名一律排除；录屏照旧不列）。
- 没在本机实测的：菜单开着的真机截图、录屏（不在用户用电脑时弹菜单、发合成按键）、表情与符号面板的层级——都在 `HANDTEST.md`「呼出的面板在最上面、截图拍得到菜单」，第 13 条看日志里那一行。

**剪贴板手测反馈（2026-10-01，0.3.0 发布前）**
- 行标题已原样显示全的短文本，透镜不再画第二遍（`ClipRowView.showsWholeText`，纯函数、只看条目自己的数据：透镜高度在两处各算一遍，读当前时间、修饰键、系统设置就会对不上）；⌘Y 大卡的图片居中，屏幕放不下时窗口按图片比例缩（`QuickLookView.idealSize`）。不改版本号，更新日志 0.3.0 加了两条；代码完成待手测（`HANDTEST.md`「剪贴板手测反馈」1–8）。业界做法的调研、布局实测和已知上限在归档。

- 2026-11-27 产品体检 D8：超过 5 MB、被当成疑似密钥 / 卡号而没记下来的复制，watcher 只记条数（`ClipboardWatcher.Skipped`，这次运行的内存里、不进偏好、不记内容；剪贴板关着、暂停记录、排除的 App、本 App 自己写的、带隐私标记的不算），下次呼出剪贴板面板时底栏说一句（`BarNotice.notice`，两种原因合成一句、停 5 秒），有疑似密钥的带「设置…」落到 设置 › 剪贴板「不记录疑似密钥和银行卡号」。

**截图（体检第 7 批，2026-09-28，A28 B40–B43 B45–B47 C9 D17 D18）**
- 「另存为」不改 ⌘S 快速保存的目录（A28，§11 #96）；长截图时和选区相交的钉图变淡让开、常驻缩略图收走（B40）；截图家族叫法统一「拷贝（↩）/ 存储到「桌面」（⌘S，访达显示名）/ 另存为…（⇧⌘S）」（B41）；长截图状态行分正常 / 警告 / 对不上（B42）；选区太矮不进长截图（B43）；钉图的按键同截图出图、能识字和翻译（C9 D17）；多屏冻结帧同时截（B47）；常驻缩略图可关（D18）。
- 钉住剪贴板里的文字（issue #4，2026-11-05，airk 提，对标贴图工具「剪贴板是图钉图、是文字钉文字」）：动作改名「钉住剪贴板内容」（rawValue 不变），没有图片、没有文件、不是 ConcealedType 时把文字排成卡片图（`PinBoard.textCard`）交给同一套钉图；剪贴板面板里文字条目同日也加了「钉到屏幕」（用户要的；只在 ⌘K 和右键，⌘Y 页脚那颗胶囊不动）。
- 截图拷贝为 PNG 文件（2026-11-06，用户转来：用 USB 对拷线在两台电脑间共用剪贴板时截图粘不过去，对拷线的软件只搬文字和文件；对标贴图工具的「复制图像为文件」）：拍板页 https://claude.ai/artifact/Fbr36YjckBeUPs1UcxKPhJ Q1–Q8「全部按推荐」。设置 › 截图「截图拷贝为　图像｜PNG 文件」，默认图像；选文件时截图里每一种拷贝都只放一个 PNG 文件（拖出目录里新的子文件夹，启动时清空、换日时删一天以前的），剪贴板历史照旧记图片；只做 PNG。Windows 同一套写进 `windows/PLAN-v15.md`。现行约束在 mac-native §5、mac-overlay-panel「截图拷贝为 PNG 文件」，手测 `HANDTEST.md`「截图拷贝为文件」1–7。
- 2026-11-27 产品体检 C6：设置 › 截图 › 高级 最上面一节「存成 JPG」「Retina 屏按 1 倍大小存」，默认都关（注册的默认值 false，跟着导出导入；`Prefs.screenshotSavesJPEG` / `screenshotSavesOneX`，读它用 `ScreenshotOutput.Format.current`）。截图那条路上照旧先编一份原样的 PNG（历史的原图、角落缩略图手上那份、钉图 / 改标注要它），**落到盘上的那一刻**才按 Format 换（`ScreenshotOutput.exported` / `encode(_:scale:as:)`，主线程外）：快速保存、另存为（面板只给那一种类型）、拷贝成文件（`FileOffer` 记着按下时的格式）、角落缩略图拖出去的那份、截图历史 / 晾衣绳拖出去和共享的那份（不是原样的 PNG 时不克隆原图，照成品重编；做好的那份连同格式记着，换了格式重做）、钉图共享的那份。**拷贝成图像只跟 1 倍**，剪贴板里照旧放 PNG（收图像的程序认 PNG / TIFF，JPG 不是都认；用户要小多半是发出去，1 倍已经小四分之三），剪贴板历史记的就是放进去的那张。JPG 质量 0.85（`jpegQuality`），透明处（窗口截图的阴影、圆角）**铺白**，不改存 PNG（选了 JPG 就给 JPG，后缀和内容对得上）；1 倍用高质量插值缩到点的大小、DPI 写 72。借存过的文件名时扩展名换成现在的格式（`Format.named`）。「截图拷贝为」那一档跟着叫「JPG 文件」。截图历史里存的原图不跟（要清晰）。
- 2026-11-27 产品体检 C5：角落缩略图、晾衣绳、截图历史（右键和右边那一列）、钉图的右键加「共享…」（录屏 / 录音 / GIF 卡也有），和拷贝、存储同一组。用的是系统的共享面板（`Screenshot/SharePicker.swift`，`NSSharingServicePicker`，服务由系统按文件列，不自己列）；给的一律是文件：存过的给存的那个、没存过的给拖出去的那份（缩略图那份标成拖出去过，卡片走时不删）、录制的给文件本身（历史里给克隆）、钉图先按 Format 写一份进拖出目录。**和拍板的「共享 ▸」子菜单不一样**：macOS 13 起系统的标准共享菜单项就是「共享…」+ 弹出面板（`standardShareMenuItem` 实测是一项「Share…」、没有子菜单，SwiftUI 的 `ShareLink` 放进右键也一样），所以全照系统写成「共享…」。面板挂在点的地方另放的一块 1 点透明小窗口上（层级 popUpMenu、不接鼠标、不当 key），不挂在卡片 / 绳子上：卡片到点滑走、绳子收起时面板会跟着没了；关掉面板或选的服务做完（didShare / didFail）收走，服务一直不回话的最多留 10 分钟（ponytail）。实测（屏外、不当 key 的面板）：右键菜单里那一项建得出来、能用，按文件列出的服务有隔空投送、邮件、信息、备忘录、照片等；把面板挂在屏幕外的视图上会当场收起（didChoose nil），所以真弹出来、点了隔空投送 / 信息能不能起来只能真机看（HANDTEST「产品体检手测」40–44）。
- 2026-11-27 产品体检 D5：问过屏幕录制授权之后（`Prefs.screenRecordingRequested`，多半是系统设置里打开了、系统让重开时点了「稍后」），截图家族 / 录系统声音被挡下时的岛只给一颗「重新打开本 App」（`Island.Action.relaunch`，同 设置 › 通用 换语言后的 `Updater.relaunch`；不算打开类，点岛本身不退出），系统设置那一页 `Permissions.grant` 已经打开了；没问过时照旧「打开系统设置」（这时是系统框）。两个按钮时展开的卡片放不下标题，所以只给一颗；按钮叫「重新打开本 App」不叫「重新打开 Kitty Tools」，同样是放不下。开录时报没授权（`Reason.denied`）的结果岛同样给它。详情去掉「授权后可能要重新打开本 App」（按钮说清了）；设置 › 通用 授权那一行的说明没按钮，照旧。
- 2026-11-27 产品体检 N2（前一半；2026-12-08 第七轮体检 N5 换成 App 里的修剪窗口，`trimInQuickTime` 删了，见下面「第七轮体检新功能」）：视频卡、截图历史、晾衣绳里录屏的菜单加「用 QuickTime Player 修剪」（`VideoExport.trimInQuickTime`：按 bundle id `com.apple.QuickTimePlayerX` 找、`NSWorkspace.open(_:withApplicationAt:)`，找不到照默认 App 打开）——默认播放器换成别的的人照样有修剪；打开后不自动进修剪（在 编辑 › 修剪）。系统自带 App 的名字照写（不算对标）。录音、GIF 没有；应用内选起止点是以后的事。
- 2026-11-27 产品体检 D6（录屏不录通知横幅）：**不用做**。2026-11-30 实测（macOS 27.0.1，临时探针两路 SCStream 录右上角、中途 osascript 发一条通知）：
  本 App 一开流，通知中心就记「Display sharing state changed to: true」，之后到的通知一律「muted by display state (displayShared)」——不出横幅、
  不响、直接进通知中心的历史；两路（排除通知中心 / 不排除）逐帧都没有横幅。这是系统设置 › 通知「镜像或共享显示器时允许通知」（默认关）管的：
  默认用户录屏本来录不进横幅，打开了那个开关的是自己要看横幅。所以不加开关、不加提示。顺带：通知中心这个进程还画着桌面小组件（层
  -2147483601），以后真要排除它得把这些窗口列进例外；Dev 版换了路径的新构建开流时系统会再弹一次「绕过系统私有窗口选择器」的确认框。
- 框选时保持屏幕原色（用户 2026-11-06：截图时像蒙了一层粉色滤镜，取色不友好，要能关）：设置 › 截图「工具栏位置」下面加开关「框选时保持屏幕原色」（`Prefs.screenshotKeepsColors`，默认关、跟着导出走），打开后不压暗、悬停窗口只描边、放大镜十字带只描线。替用户定的：默认保持现在的样子，只给开关。随 0.7.3 发布。手测 `HANDTEST.md`「框选时保持屏幕原色」1–2。
- 程序坞预览偶尔闪退（用户 2026-11-06 转来 0.7.1、0.7.2 两份崩溃报告）：`DockWatcher.selectionChanged` 的 `lists.lazy.compactMap { … }.first` 把选中读了两次、第二次是 nil 强解包就闪退；全仓库同样写法的五处换成 `Sequence.firstNonNil`（`Shell/FirstNonNil.swift`，每个元素只转一次），mac-native §4 记一条红线。随 0.7.3 发布。手测 `HANDTEST.md`「程序坞预览偶尔闪退」1。

**翻译补强（M12，2026-09-25）**
- 浮窗快捷键在 `TranslateCoordinator.handleKeyEquivalent`：⌘R 重新翻译、⌘D 收藏（体检 A31 前是 ⌘S）、⌘W、⌘P、⌘+ / ⌘- / ⌘0 字号、⌘1–9 复制第 N 张卡；收藏 = 生词本，能导出 CSV / Anki TSV；替换原文：**前台已不是取词的 App、或自家浮层成了 key 时只复制不粘**；浮窗高度随内容、只让拖宽度，卡片折叠按服务存。

- 2026-11-27 产品体检 D2：只有一家启用、它这次出了服务 / 网络类的错（限流、额度、服务出错、连不上那家；密钥 / 地址这类配置类、断网 `TranslateError.offline`、被中断的不算）时，错误卡多一个「换一个免费服务」：加上（已在列表里关着就打开）微软（没填 Key 走 Edge 接口），微软不行换哔哩哔哩 Index，排在列表末尾、当场翻这次的原文；出错的那家照旧启用（`TranslateCoordinator.freeFallback` / `useFreeService`）。系统翻译要先下载语言、有道词典只查单词，不当候选；挑不出来不出按钮。代码里翻译服务没有按地区的口径、这两家也没实测过哪里连不上，所以先不分地区（ponytail 写在 `freeFallback` 上）。从这里加的 Index 不推进它的详情页（隐私说明在那一页；「翻译服务」的 ⓘ 有总的一句）。
- 2026-11-27 产品体检 D3：智谱的详情页第一组页脚加隐私说明（同哔哩哔哩 Index 的口径：文字发到智谱的服务器，开着复制即译时复制的也发过去）；设置 › 翻译「翻译服务」的 ⓘ 开头补「除了系统翻译，原文都要联网发给所选的服务」。
- 2026-11-27 产品体检 N1（对标 DeepL 桌面版）：复制即译变成三档选单「关 / 每次复制 / 连按两下 ⌘C」——「每次复制」就是原来的开关（`Prefs.translateCopyToTranslate`，菜单栏、启动器、浮窗上的勾还是它，语义不变），「连按两下 ⌘C」是新的 `Prefs.translateCopyTwice`（默认关、跟着导出；复制即译开着时它不起作用）。判定在 `ClipboardWatcher` 的 `CopyTwice`（纯函数）：两下落在两轮轮询里 = 同一段字、0.8 s 内、中间按过键；落在同一轮里 = changeCount 跳了这个 App 单按一下的两倍、这一轮按了至少两个键（按键数是 `CGEventSource.counterForEventType(.keyDown)`：不要授权——本机用一个没有任何授权的临时 App 读到和有授权的进程一样的数——只是个计数，不知道是哪个键）；各 App 单按跳几从「这一轮只按了一个键」的那次学（取最小，没见过当 1，只在内存里）。本机屏外量的：AppKit 文本框 / 文本视图单按跳 1，先 clearContents 再 declareTypes 的写法跳 2；Safari、Chrome、VS Code、备忘录、访达、终端要在真机上按 ⌘C，没量（会盖掉用户的剪贴板、驱动用户的 App），所以按 App 学。没建事件拦截、没注册 ⌘C 热键。是用户特意按的，刚翻过的同一段也照翻（网址、路径、纯数字照旧不翻）；引导里不提（默认关）。

**长截图（2026-09-25）**
- 截图框选后按 S 进入（选区至少 60 点高）；遮罩收起、在实时画面上截（过滤器滤掉本 App，设置窗、全部便签、截图历史这类普通窗口照拍：2026-11-20 `ScreenCapture.scrolledOwnWindows`）。拼接只用逐行哈希投票（`ScrollStitcher`，单测锁住；整行对不上时按 128 像素一段分段投票，见下方「聊天窗口、Office 类一直对不上」），**不用 Vision 配准**（有吸顶栏时 50%–90% 算错、置信度却恒为 1）；页脚宁大勿小。自动滚动要辅助功能授权，先把光标挪进选区，移出选区即停。

**截图（Phase 3）**
- 屏幕录制权限（TCC）：用 `CGPreflightScreenCaptureAccess` / `CGRequestScreenCaptureAccess` 检查和申请，同样绑定签名。授权提示由系统提供，App 不能自定义文案（没有对应的 Info.plist 键）。macOS 15 会周期性地再次询问屏幕录制授权。
- 保留冻结底图的铁律：按下热键后先截整屏（ScreenCaptureKit `SCScreenshotManager`，macOS 14+），框选、取色、裁剪都只读这一帧；禁止改回「框选之后再截屏」。
- 遮罩窗口：每块屏幕一个无边框窗口，层级要高于菜单栏；注意 AppKit（原点在左下）和 CG（原点在左上）的坐标换算，以及多屏拼接。全屏透明窗口的 backing store 是内存大头，不要让它常驻。
- 热键：截图 ⌥A、截取上次区域 ⌥X（iShot 的默认键，可连按）、截图翻译 ⌥S（都是只带 ⌥ 的组合，15.0–15.1 注册不了时快捷键页会提示）。
- 截图翻译（2026-09-24 提前到 Phase 1：只用 Vision、原文写剪贴板历史、默认 ⌥S）、截图（M9）、标注与识字（M10）、钉图都已实现，实现要点在归档。
- **截图重设计（2026-09-26）**：方案页 https://claude.ai/artifact/WQFQonH4urad3hmnceBiko 的 D1–D15 全部按推荐，控件换品牌粉（`Style.Shot.accent`）；M9 / M10 里的「8 手柄」「1–4 四种工具」「6 色」已被取代。规格只看 `mac-whisker/capture.md`「截图」，实现约束在 mac-overlay-panel §8–§10。

**第二轮体检（2026-10-02）**
- 背景：0.3.0 打包后的第二轮体检，拍板页 https://claude.ai/artifact/YVtyGn4aKb61AFNHjpbFp8 ，20 项全部按推荐，8 批串行、每批一个提交；改动进 0.3.1（0.3.0 等手测后单独发，不往里加）。手测见 `HANDTEST.md`「第二轮体检手测」。
- 第 1–8 批和之后用户追加的几条（钉图透明度滑块、录制页、翻译浮窗放下三张卡、动作菜单滚动区）的实现记录已归档到 `docs/archive/PLAN-batches-2026-10.md`（§10「第二轮体检」）；规矩在 mac-whisker §8、mac-clipboard §1、mac-native「测量与诊断」，手测 `HANDTEST.md`「第二轮体检手测」。

**常驻内存（2026-10-07）**
- 背景：用户让查正式版（0.3.2 本地包，跑了 3 天）`footprint` 342 MB、峰值 510 的构成。只读活进程（两份 memgraph，各停约 3 秒）+ 独立小程序 + 仓库拷贝里跑探针，给了 5 项改法，用户回「全部按推荐」，分批提交。**不是漏**（`leaks` 20 个 / 3 KB；窗口 10 个、面板 3 个、带位图的图层 32 个都对得上）：用过一次就不还的台阶 + 填到上限的缓存 + 堆里空着没还的页。
- 构成、量法、分批，描边换画法、空闲回收、空闲时放掉识字模型、链接预览的头图，以及便签接进空闲回收（调优 T2）的实现记录和实测数已归档到 `docs/archive/PLAN-batches-2026-10.md`（§10「常驻内存」）；规矩在 mac-whisker §8、mac-clipboard §5「链接预览」、mac-native「测量与诊断」。
- **PR #39（2026-11-20，外部 PR，作者 DCDYSMRZ）**：设置 › 截图 › 高级 加「空闲时释放识字模型」，**默认开 = 原来的行为**；关掉的模型不放，开着截图或翻译时启动（和刚打开时）就在进程内预热（作者原提交默认关，修正提交改回默认开、只在关掉时预热）。实测（27.0.1）：省第一次识字 0.1–0.3 s；27 上模型在 footprint 的 neural 一类、不计入 phys_footprint，放掉对 phys_footprint 基本没影响（mac-clipboard §1）。下一版更新日志写一句：「设置 › 截图 › 高级 新增「空闲时释放识字模型」，关掉后识字模型一直留着、第一次识字更快」。
- **下一版更新日志（修复）**：清理 Kitty Tools 的缓存目录后，开着识字相关功能时会在后台重新准备模型，不必重启或等下一次截图识字。 / After Kitty Tools’ cache folder is cleared, the app prepares the model in the background when a text recognition feature is enabled, without waiting for a restart or the next capture.
- **PR #45（2026-11-23，外部 PR，作者 DCDYSMRZ）**：拷贝图中文字（⌥O、钉图的 O、截图历史、访达右键）先扫码，不再先等 Vision 准备；没码时按 `AppDelegate.usesLiveText` 用系统的实况文本（`Screenshot/LiveText.swift`，和钉图选字共用识别器）——「识字后把同一段里的换行接起来」开着，或 Vision 还没准备好（新装、系统更新后、缓存刚被清的那一分钟）。作者原提交是关着（默认）用实况文本、开着用 Vision，**修正提交反过来**：实况文本的 transcript 自己就按段接好了（同一段的折行接起来，标题、标签、时间各占一行），关着时用它就不是设置说的「一行一行原样」，而一行一行只有 Vision 给得出。实测（macOS 27，13 张图：官网截图中英各 5 张、钉图选字那两张、一张 8 种文字的合成图；探针和逐图输出在会话笔记 `pr-45-probe/`）：实况文本的分段比 Vision 按行框接的好（Vision 接行常把标题、正文、时间粘成一行，一张整页接成了一行），粗体中文标题、「智谱」「Google 翻译」认得对（Vision 认成「EMit」「Zil」「Google is」）；速度相当（中小图快 10–80 ms、整屏慢 100–160 ms），主线程最多卡 13 ms（重活在 `mediaanalysisd`），本进程只多几 MB。实况文本成功但没字就是没字，不为可能的漏字再跑 Vision（第七轮体检 E7 改了：系统的实况文本服务坏了时对任何图都交回空，没字也再用 Vision 认一遍）；机器不支持、报错才退回 Vision；取消不退回、不写剪贴板。结果首尾 trim。访达一批开始时定一次走哪条（中途 Vision 准备好了也不换）。截图翻译、一键打码、剪贴板后台识字照旧只走 Vision（要行框）；#39 的预热、空闲释放和 #42 的标记、缓存恢复不变。ponytail：实况文本没有超时，系统服务一直不答时一直挂着「识别中…」，碰上了再加「几秒没回就退回 Vision」。
- **下一版更新日志（性能）**：拷贝图中文字时先认二维码 / 条码，不再先等识字模型准备好；打开「识字后把同一段里的换行接起来」时改用系统的实况文本，段落接得更好、字认得更准；识字模型还没准备好时也先用它，不用干等一分钟。 / Capture Text now reads barcodes first without waiting for the text recognition model. With “Join lines in the same paragraph after Capture Text” on, it uses the system’s Live Text, which keeps paragraphs better and reads text more accurately; while the model is still being prepared, it uses Live Text too instead of waiting about a minute.
- **识字变慢（2026-11-26，用户报「截图翻译识字变得很慢」）**：不是代码改的——开发机磁盘 98% 满，系统每 6 分钟左右做一次紧急清理，编好的识字模型跟着被删，每次清理后的第一次识字现场重编 23–44 s（实测和结论在 mac-clipboard §1「磁盘快满时系统会清掉编好的模型」，探针 `OCRSpeedProbeTests`；0.10.2 同条件一样慢）。修了剪贴板后台识字子进程的超时（60 → 300 s：编到一半被杀、退回主进程又编一遍）；用户拍板「加上说明」：识字过 5 s 还没好、磁盘可用不到 20 GB 时岛上说是系统清掉了模型，带「打开储存空间」。**下一版更新日志（修复）**：磁盘快满、系统清掉了识字模型时，剪贴板图片的后台识字不再半途放弃、在 App 里重来一遍。 / When the disk is nearly full and macOS clears the text recognition model, background text recognition of clipboard images no longer gives up halfway and starts over inside the app. **（新功能）**：磁盘快满、系统清掉了识字模型时，截图翻译和识字等得久会在刘海岛上说明原因，能直接打开储存空间。 / When the disk is nearly full and macOS has cleared the text recognition model, Screenshot Translate and Capture Text now explain the wait in the island, with a button to open Storage Settings.
- **设置窗关掉后闲下来放掉（2026-11-24）**：美化与提速那一轮量到「各页看两遍后 +110–160 MB、关窗不回落」（改之前就有）。内存探针第 7 节（`TEST_RUNNER_KITTY_MEMORY_PROBE_ONLY=settings`，-O、屏上，17 页各看两遍，跑了 7 次；memgraph 对比）拆开：关窗后比打开前多约 85 MB，其中 ① 留着的窗口（停着的那一页 + 侧栏 + 分栏视图）约 15 MB 堆、3 MB 属性图——`settingsWindow` 原来是 lazy、关了也一直留着；② 第一次打开时系统框架一次性的东西约 20 MB 堆（Swift / ObjC 的类型元数据、SwiftUI 的类型缓存、SF 符号的 CoreSVG、CoreUI），放掉窗口也不还、第二次打开不再涨；③ 默认 malloc zone 里空着没还的页约 30 MB（vmmap 里碎片 40–43%；macOS 27 用的是 xzone，`malloc_zone_pressure_relief` 在这里还不出东西，关窗后、放掉后调都是 0.0 MB）。放掉窗口时那一大块碰巧整页空出来才回落得多，所以同样的操作有时还 8 MB、有时还 39 MB。改：关窗时排一次空闲回收（`SettingsWindow.onClose`），闲下来同全部便签窗口把关着的设置窗整个放掉（`releaseClosedSettingsWindow`，最小化的不放），再打开时重建、导航状态在 `settingsNavigation` 里，还停在原来那页 / 子页。修前修后（同一次跑里「关窗后」→「放掉窗口后」）：第一次 −9.8 / −38.7 / −34.8 / −35.3 / −7.8 / −32.9 / −33.2 MB（中位 −33），之后每次 −3 到 −8 MB。代价：再打开要重建（`NSWindow(contentViewController:)` 那一下把分栏视图、侧栏、整页排一遍），-O 测试宿主（带主线程检查器）约 0.5 s，留着时 1–3 ms——所以等闲下来再放，刚关又开的不用重建。②③ 不改：是系统框架和分配器自己的，App 这边没有接口；③ 那部分以后再分配时会接着用（第二次打开各页看两遍只涨 3–24 MB）。手测 `HANDTEST.md`「设置窗关掉后放掉」。
- 等用户定（原「链接预览的头图」那条末尾）：头图分档（透镜只要 320 × 180 像素，按它解一张画过才约 0.5 MB，12 条都看过从约 70 MB 降到约 6 MB；代价是 ⌘Y 大卡要另解一张 1200 的，从透镜长出来的头几帧先糊后清）；把 12 条调小。
- **泄漏体检（2026-12-09，用户「这么多功能千万别存在内存泄露」）**：① 正在跑 2 小时的 0.10.6 拍 memgraph：本 App 的对象一个没漏、没有成环没人引用的，系统容器漏了 62 KB；监听 / 定时器 / 通知的个数和开了 9 分钟的 Dev 版同一量级（静态通读 add / remove 两头也都配对，只有便签图片拖宽度丢了松手时按键监听会被覆盖，已修：`beginWidthDrag` 先 `cancelWidthDrag`）。② 新探针 `LeakProbeTests`（按需；`cycles()` 三块主面板照 App 的做法开关、每 10 轮数一遍本 App 的对象 + footprint 分类，`families()` 截图自检各族渲染一遍后数对象、跑 leaks，用法在文件头）：对象不随开关涨，**footprint 却每 10 轮 +26–30 MB、60 轮 +162 MB 不封顶**，全在 Malloc Small；开 MallocStackLogging 看是 `CGGlyphBuilderLockBitmaps` 的字形位图，调用栈是 SwiftUI 的插值渲染（`RBInterpolatedDisplayListContents`）——剪贴板底栏条数的 `.contentTransition(.numericText())`：每变一次逐帧重画带模糊的字，每帧的字形位图都是新的，进系统字形缓存不还（上面「字形缓存系统封顶」是独立小程序画普通字时的结论，这条路没封顶）。条数、启动器计算结果、长截图高度、设置里的字号百分比、翻译头部的语言名（`.interpolate`）都换成 `.opacity`，三块面板 20 轮 98.3 → 97.2 → 99.0 MB；刘海岛连出 40 条提示（符号动效）+1.9 MB，不改。规矩写进 mac-whisker §8。③ **识字模型在 macOS 27 上放不掉**（没改，待定）：进程内 Vision 识一次常驻 +42–50 MB，`VNSession.releaseCachedResources` 在 27 上一点不还（15.7 上还 56 MB）；认码 `DetectBarcodesRequest` +63 MB、放掉后剩 +18 MB。要还得把进程内识字也挪到子进程（常驻一会儿、闲了退出）。
- 不做：字形缓存（系统封顶，公开接口清不了）；进程内 Metal（符号动效就会带起来，单把棋盘格 Canvas 换成形状实测省不到 1 MB）；主面板用完放掉（描边改完后三块加起来只再还约 10 MB，每次呼出却要重建）；设置窗的一次性开销（系统控件的堆）；缩略图上限不改（改成空闲时清）；识字全走子进程（现成的 `--ocr` 子进程每次 0.51–0.70 s，进程内热的是 0.22 s，每次都过 0.3 s、都会闪「识别中」）。

**设置的导出与导入（2026-10-07）**
- 背景和对标、第二批（片段、收藏、生词本放进同一个文件）、两轮独立审查改了什么已归档到 `docs/archive/PLAN-batches-2026-10.md`（§10「设置的导出与导入」）；规矩在 mac-native §2、mac-clipboard §1。
- 范围（按推荐先做出来，用户 2026-10-07 看过截图和说明后同意、提交）：设置 › 通用最后一组「导出与导入」。一个 JSON 文件四类——设置（各页改过的选项，含剪贴板排除的 App）、快捷键、翻译服务（含 AI 服务的地址和模型）、网页搜索与快捷链接；导出、导入都能按类别勾选。**用户点名的三样之外补充的**：网页搜索与快捷链接；翻译服务的密钥（可选，密码加密）；导入（没有它导出没用）和导入时的校验；会让历史保留得更少时的提醒。
- 取舍：密钥默认不带，带就必须设密码加密（文件可能发给别人、放网盘；明文违反「密钥只进钥匙串」）；偏好只导出改过的 + 导入时整类替换（结果和导出那台一样，没改过的继续跟默认值走）；两张列表合并不删（删 AI 服务会丢密钥）；导入后现场生效，不重启；格式用 JSON（人看得懂、能比较），不注册自己的扩展名。
- 不做：图片 / 文件类的收藏（体积大，要换成文件夹式的备份；本机损坏有每日自动备份）、启动器收藏（⌘D 几秒能重加，目标路径换台电脑不一定在）、普通剪贴板历史（有保留天数、退出 / 锁屏清空这些隐私控制，不该靠导出留下来；每日备份同样的取舍）；~~定时自动导出、导入前自动留一份~~（2026-10-08 做了，见下面「设置与数据的每日自动备份」）；恢复默认设置的按钮；登录时打开（系统的登录项，要装在「应用程序」里才能开）；截图的存储文件夹（这台电脑上的路径，而且别人给的文件不该能改截图存到哪）。导入框里把文件里的翻译服务会连到的自己填的地址列出来（`customHosts`）：名字叫 OpenAI 的服务连的不一定是 OpenAI。

**设置与数据的每日自动备份（2026-10-08）**
- 背景和对标、评审后改的 14 条已归档到 `docs/archive/PLAN-batches-2026-10.md`（§10「设置与数据的每日自动备份」）；规矩在 mac-native §2、mac-clipboard §1。
- 范围（给了推荐范围和三项待定，用户回「按推荐」）：每天自动存一份导出文件（六类）在数据目录的 `backups/`；可以另选一个文件夹每天再存一份；设置 › 通用「导出与导入」里显示已有的备份、「从备份恢复」；导入前先自动存一份。三项：**默认开、可关**；**留最近 7 份**（导入前那种留 3 份）；**不带密钥**。
- 取舍：时机跟数据库的备份走（启动、换日、锁屏），不加定时器、不给「每周 / 每月」的档位；恢复不另写一套，就是导入（设置、快捷键整类换回那天的样子；两张列表和数据是合并——没有的加回来、同一条改回去，不删后来多出来的）；开关、另存的文件夹和它的名字、电脑编号、没备成的原因不注册默认值、不跟着导出 / 导入走；另选的文件夹不在了不建、只记原因，那里的文件名带这台电脑的编号、只动自己写的；哪一类多到导出上限就不带哪一类、别的照备；本机那份和另存的那份各走各的，碰另选的文件夹的（看在不在、写）都在主线程外，设置页那一行也不碰它（可能在卡住的网络盘上），读设置、编 JSON 在主线程（上限 32 MB 约 0.6 s，常见的几十 KB 是毫秒级）；数据库当次备份发现库有问题时不做。
- 代价（拍板前说给用户了）：片段、收藏、生词在备份文件里是明文（本机那份和数据库放在一起，没有新增暴露；选了云盘文件夹会同步上去；服务地址里自己写进去的令牌也在里面）；删掉的片段在备份里留到被后面的顶掉为止（7 份，每天都开着就是 7 天；关掉开关后已有的不删、也不再轮换）。
- 已知的边角：系统时钟调到过未来、那时份数又还没满，那几份会留到真到了那天，被当成「今天备过了」（数据库的备份同样）；数据库打不开选「重新开始」后「从备份恢复」是空的——那些 JSON 跟着 `backups/` 挪进了 `damaged-…/`，要用得走「导入…」选里面的文件（弹框里有一段说怎么导回来，用户 2026-10-08 同意加；没做成「重新开始之后设置里还能直接选到」，要的话是重新开始时把那几份拷一份回新的 `backups/`）；上一次另存还卡着时换了文件夹，新文件夹要等下一次触发才有今天那份；重装、清了偏好后电脑编号会换，另存的文件夹里旧编号的那几份不再轮换（还能导入，要手动删）。
- 不做（要的话另说）：备份带密钥（要把一个密码存进钥匙串）；每周 / 每月的档位；「立即备份」按钮（打开开关、选了文件夹时会当场备一次）；另选的文件夹里也放「导入前」那种；从另选的文件夹里直接恢复（走「导入…」选文件）；删备份的按钮；图片 / 文件类的收藏（仍只有数据库的每日备份管着）；内容没变就不新写。
- 没验的：真机流程（`HANDTEST.md`「0.3.2 手测」18）；往桌面 / 文稿 / iCloud 云盘这类受保护的文件夹写时系统的授权框弹不弹、什么时候弹（在面板里选过的文件夹可能直接就有权限；被拒时是那一行的橙字，说去哪开——只在单测里拿只读文件夹验过这句话）；网络盘卡住时的表现（只按「主线程不碰它」写了，手头没有卡住的盘可试）；AppDelegate 里只剩「什么时候调、两份别叠着调、库有问题时跳过」（`backupSettingsIfDue`），这几句单测跑不到——每一份该不该写、写、把结果记进偏好的整条路在 `SettingsBackup.backUpLocal` / `mirror` / `snapshot`，有单测。

**启动器 port（2026-10-08）**
- 背景、做的时候定的、实测过的已归档到 `docs/archive/PLAN-batches-2026-10.md`（§10「启动器 port」）；细则在 mac-whisker-launcher「系统命令」。
- 范围（给了推荐，用户回「按这个做」）：加 `port`，但只做成 kill 同一份数据的另一个视图——ps / lsof、`.process` 行、结束 / 强制结束、上膛确认全部复用，`kill :3000` 不动。不同的只有：只列在监听的、一个端口一行按端口号排、标题是端口、副标题带工作目录、数字按端口号开头筛、含程序坞里的 App（↩ 正常退出，⌘↩ 强制退出）。细则在 mac-whisker-launcher「系统命令」。
- 已知的边角：进程自己改过标题的（`process.title`、nginx）名字是它改成的那个的最后一段（「vite.js」「nginx -g daemon off;」），kill 一直也是这样；别的用户、系统的进程在监听时看不到（lsof 不用 root 只看得到自己的），所以空结果写「没有找到」；同一个 App 开了两个实例时退出的是先找到的那个（quit 一直也是）。
- 不做（要的话另说）：显示绑定地址（仅本机 / 局域网可访问）、在浏览器里打开、给端口起名、UDP、复制端口 / PID。
- 没验的：真机流程（`HANDTEST.md`「0.3.2 手测」19）。

**状态屏（2026-10-10 立项，0.4.0）**
- 背景和对标、做法、第 0 批实测、没验的、已知的边角、各批「做的时候定的」、表情怎么播（实测）、分批已归档到 `docs/archive/PLAN-batches-2026-10.md`（§10「状态屏」）；写代码的规矩（做法、实测、没验的、已知拦不住）在 mac-overlay-panel §11，样子在 `mac-whisker/status-screen.md`，手测 `HANDTEST.md`「状态屏手测」。
- 拍板（Z1–Z12）：① 名字「状态屏」。② 定位是告示加防误触，**不是安全锁**，不做退出验证（验证出问题时键盘鼠标都被拦着，只能强制关机）；界面和更新日志里不要写成「锁」。③ 自带三个状态：清洁屏幕（熄屏、电源照常、5 分钟自动结束）、请勿触碰（透出、屏幕常亮、说明「电脑正在跑任务，别动键盘和鼠标」）、马上回来（告示、不睡眠）；都能改、删、拖动排序，能再加。④ 每个状态六项：标题、说明（可空）、图标（一组符号里选，可不要）、样式、电源（照常 / 不睡眠 / 屏幕常亮；第三项 2026-10-12 前叫「不睡眠且屏幕常亮」）、自动结束（不 / 5 / 15 / 30 / 60 分钟）；告示和透出样式底部固定一行小字「几点开始 · 已经多久」，按分钟更新。⑤ 三种样式：熄屏（纯黑，什么都不显示）、告示（深色底 + 大字）、透出（屏幕压暗 + 大字）。⑥ 键盘、鼠标点按和滚动、媒体键全拦。⑦ 退出：按住 esc 2 秒，或用鼠标按住屏幕上的退出提示 2 秒；按住 esc 期间碰到别的键就重来。⑧ 退出提示平时不显示，有人碰了键盘鼠标才浮出 3 秒，同时标题晃一下；设置里可以关（关了只剩按住 esc）。⑨ 锁屏期间不拦输入、电源设置照旧生效，**解锁回来自动结束**（想真防人：进入状态屏后再锁屏）。⑩ 入口：启动器（每个状态一条）、菜单栏「状态屏」子菜单、一个全局快捷键（不设默认键，进入列表第一个状态）。⑪ 设置新加一页「状态屏」，排在「录制」后面。⑫ 单独发 0.4.0。
- 2026-11-28 **不遮屏**（issue #60，拍板页 https://claude.ai/artifact/FvRu14zBBJzBvuATUdknG4 B1–B9「全部按推荐」）：第四种样式 `clear`——屏幕照常显示，键盘一直拦，每个状态一个「鼠标和触控板也拦」（`blocksPointer`，新建的默认开；关着时 `InputBlock(pointer: false)` 只收键盘那几类，不加第六处拦截）；每块屏顶部正中一枚 HUD 胶囊（表情 + 标题 + 按住 Esc 退出），进入、挡下触碰时展开 3 秒、平时缩成小圆，它就是当 key 的面板；不藏指针、不冒眼睛；菜单栏图标挂状态屏家族色的角标（悬停写怎么退出），在状态屏里左键、右键都出菜单、里面只有「退出「X」」（设了退出密码的照样要输；拍板页写的是「最上面一项」，实现时改成只有这一项：拦截被系统短暂停用、读屏打开菜单时别露出截图这些用不了键盘的动作，鼠标拦着时也是它）；只拦键盘时别的窗口拿走 key 不抢回来，只在安全输入开着（拦截看不到按键）时 0.3 秒内抢回。退出、锁屏、录制中不让进、解锁结束都同别的样式。存法：写成透出 + `clear` / `pointer` 两个键（旧版本读成透出，导入、列表照样解得出；和旧版本混用同步时旧版本那台的状态这一类先停——`decodeExact` 编回去不一样，不落、不把新键删掉再发回来）。第四个自带状态「清洁键盘」（`keys`：不遮屏、只拦键盘、5 分钟自动结束；没改过列表的直接看到，改过的在「恢复自带的状态」里补）。名字不叫「锁」。拍板时排在实现前面的「第 0 批真机探针」改成实现后和用户一起真机试（HANDTEST「主界面自己挑、自己排」29–38），探针要看的手势、触发角、外接键鼠只影响说明和手测；2026-11-28 用户在本机走完 29–32，都正常，33–38 待测。
- 2026-11-30 **不显示时间**（issue #61，pengyushuaier：想放表情又不想让人看出离开了多久；会话里列了 7 条推荐，用户「全部按推荐」）：每个状态一个「显示时间」（`StatusPreset.showsTime`，默认开），只在告示、透出里有（`Look.hasClock`；熄屏、不遮屏收拾回默认，同 `blocksPointer`），关掉时整行「几点开始 · 已经多久 / 还剩多久」都不画（只藏读秒的话「几点开始」加上钟照样算得出），表情、标题、说明照样在正中；读秒的定时器换成每分钟一下（同熄屏）；自动结束照常到点结束，结束时岛上的「持续 X」照旧；列表摘要多一段「不显示时间」；自带的四个都显示。存法：只在关掉时写 `time: false`，显示的编出来和以前一个字节不差；旧版本读到照样显示时间，混用同步时旧版本那台的状态这一类先停（同不遮屏）。Windows 版不同步状态列表，没跟。
- 不做（要的话另说）：退出要触控 ID（退出密码 2026-10-11 做了，见下面「第三轮」）、拍下动手的人、进入时暂停音乐、空闲多久自动进入 / 定时进入、命令跑完自动结束 / 显示任务进度、自选图片和表情、回来时间倒数、模糊样式、每个状态单独设快捷键、退出键可改。
- **第二张拍板页（2026-10-10 傍晚，用户装上 0.4.0 测试包后提的两件事；https://claude.ai/artifact/W9SHBbMgvbHnJEy7x9Mv3Z ，回「全部按推荐」）**：⑬ 按全局快捷键时先出一排预览卡片，选一个再进（←→ / 数字键 / ↩ / Esc；默认选中上次用的；设置里一个开关可改回「直接进入排在最前面的」，默认关）。⑭ 选中的卡片放大成整屏。⑮ 告示的图标改用现成的动画表情——用户嫌我手画的动画「太粗糙」，要我去网上找现成的：选了 **Microsoft Fluent Emoji Animated**（github.com/microsoft/fluentui-emoji-animated，MIT，746 个，动画 PNG 256 像素；Google Noto 那套许可没从官方核实到、缺 Zzz 和黑猫，LottieFiles 要加播放库、和零依赖冲突）；清单 16 个（用户确认过）：举手、挥手、发光的星、闹钟、沙漏、热饮、Zzz、睡觉脸、嘘、人影、电话、火箭、机器人、火、闪电、黑猫，另加被碰时用的眼睛。⑯ 进场：表情落下弹一下、标题逐字浮现。⑰ 有人碰键盘鼠标时：标题晃、表情甩一下、屏幕底边冒出一双眼睛看一眼（熄屏样式不冒）。⑱ 设置里一个总开关「告示上的动画」，默认开；系统的「减弱动态效果」打开时一律静止。
- **第三轮（2026-10-11，用户装上测试包后又要的两件事，原话：「倒计时时间改成加入秒，然后期望时间过度有动画效果」「期望还可以加入密码，设置了密码就必须输入密码才能解锁」；没出拍板页，直接做的）**：⑲ 告示上的小字精确到秒、变了的数字滚过去。**滚动不用 SwiftUI 的 `numericText`**：独立小程序实测（19 pt 的这一行、每秒换一次、只算本进程）它占 9–15% CPU（13 pt 约 7%，每 5 秒一次 1.6%），逐字 `.transition(.push)` 1.6–2.4%，`.contentTransition(.opacity)` 0.9%，`.interpolate` 3.3%，只换字不做动画 0.2–0.3%；自己排的图层版（当时在 `StatusScreen/StatusTicker.swift`，现在是 `Shell/Ticker.swift`：一字一块 CoreText 位图，只给变了的数字加滑动和淡入淡出的图层动画）0.5%，用它。录制 HUD 的计时（13 pt、numericText）按这个数录制时一直占着约 7%，没在这一轮改，同一天另改了（下面「录制 HUD 的计时」）。⑳ **退出密码**——推翻 ② 的「不做退出验证」。当初不做的理由是「验证出问题时键盘鼠标都被拦着，只能强制关机」，现在的出路：解锁即结束（⑨）不变，忘了密码、输不进去都可以锁定屏幕再解锁出来；钥匙串读不到就当没设。规矩在 mac-overlay-panel §11「退出密码」，样子在 `mac-whisker/status-screen.md`。
- **第四轮（2026-10-12，用户原话：「期望这个效果不是点击鼠标或者按下按键才触发，期望能随机出现在屏幕的四个任何区域」）**：眼睛改成从屏幕四条边里随机的一处探出来（顶边倒着、左右横着），没人碰的时候隔 15–45 秒自己冒一次、露 3 秒；有人碰键盘鼠标时照旧也冒（现在也是随机的一处，不再固定在退出提示右边）。用户同一天补了一句「四个边出现的位置也要随机，有可能在中间，有可能在最边上」：沿着边整条都随机，正中、贴着角都可能。做的时候定的：「四个区域」按四条边做（不是四个角）；只有两种时候让开正中——退出提示正要浮出来的那一次让开底边正中、有带刘海的屏时让开顶边正中（被摄像头挡着）；眼睛垫在退出提示下面；不连着两次同一条边；多块屏同一处；间隔和露多久没做成设置项。样子在 `mac-whisker/status-screen.md`「眼睛」，待手测 31。

**录制 HUD 的计时（2026-10-11）**
- 起因：计时（13 pt 圆体 semibold + 等宽数字）原来每秒 `.contentTransition(.numericText)` 滚一次，录屏 / 录音期间一直占着 CPU，还可能影响录制本身。
- 实测、改法、图层视图挪到 `Shell/Ticker.swift` 和画法的两处改动、验过的已归档到 `docs/archive/PLAN-batches-2026-10.md`（§10「录制 HUD 的计时」）；规矩在 mac-whisker §8。
- 没动的：菜单栏停止项的计时是状态栏按钮的标题，直接换、本来就不滚；长截图的高度、设置里的字号、列表条数这些偶尔才变的数字还是 numericText（mac-whisker §8）。
- 没验的：真机上滚动的样子、录制期间活动监视器里的 CPU（`HANDTEST.md`「录屏 / 录音手测」68）。

**视觉对齐（2026-10-12，0.4.0）**
- 背景：用户原话「目前系统所有的界面都需要做一个视觉对其」。理解成全 App 的对齐和一致性走查：该在一条线上的有没有对上、同一种东西长得一不一样、值在不在刻度上。
- 走查、五批提交、顺带查清的、做的时候定的、截图自检的前缀开关已归档到 `docs/archive/PLAN-batches-2026-10.md`（§10「视觉对齐」）；改过的值都在各份 `mac-whisker*` 规则里。
- 定下来的（真要选的五项）：同一个 ⌘K 菜单全 App 叫「操作」（速查表里指菜单本身时叫「操作菜单」；代码和规则里的部件名「动作菜单」不改，已发布的更新日志不改）；主按钮 `BrandButtonStyle` 常规档高 20、和系统按钮等高；键帽 10.5 pt / 左右 5、键帽之间 3 是刻度的例外，不动；录屏和录音的控制条各状态按**右边线**对齐（✕ 和主圆钮不动、只往左长）；计时按当前位数留宽。
- 看过、定了不动的：快捷键页色块 20（别处 24）；截图工具栏悬停底圆角 6 对当前工具底块 12；启动器空结果一行字；剪贴板的中性种类图标；卡片右上角按钮没有悬停效果（新交互，另说）；菜单栏菜单里实心 / 线框图标混用（没有截图，先补截图再定）；状态屏整屏量过没有要改的。
- 没验的：全部是屏外截图和单测，真机一次没看；录屏 / 录音的实录自检没跑。手测在 `HANDTEST.md`「视觉对齐手测」1–20。

**便签（2026-10-12 立项，0.5.0）**
- 背景：用户给了 github.com/aimen08/noty（屏幕边缘的便签，原生 macOS，Swift + SwiftUI + AppKit，MIT），要把完整功能迁进来，定了放进 Kitty 当第七族。源码读过（`2a1a81d`：38 个文件 12,523 行，测试 2,218；编辑器与图片 3,389、边缘那叠与浮动便签 2,384、数据 978、同步 907、设置与快捷键 1,212）。同类只看了通行做法：系统「便笺」（置顶、半透明、折叠、第一行当标题）、SideNotes（贴边，热边 / 快捷键 / 菜单栏唤出，隐藏 Markdown 标记，全屏里也能用）、Raycast Notes（浮动窗口、快捷键、Markdown、删掉的留 60 天）。拍板页 https://claude.ai/artifact/VHHy2dsV5L3KjyYunQTNg6 （25 项 A1–F2，另有逐项对照表），用户回「便签：全部按推荐。开始前先发布 0.4.0」。调研材料在 `macos/build/research/noty/`（不进仓库）：`report-editor.md`、`report-data-sync.md` 两份深读报告（带 文件:行号，接手先读）、`probe/edge-probe.swift` 测量小程序、`src/` Noty 源码（只读；**别跑它的脚本和测试**——它的测试会把真实的图片目录当孤儿清空）、拍板页的生成脚本。Noty 是 MIT：只借思路和数值自己重写，许可声明随包、关于页写一行出处（mac-whisker §11）。
- 拍板（A 定位）：① 叫「便签」。② 管「留着看、接着改」的东西（待办、备忘、草稿）；和片段（反复粘贴的文字）、收藏（留下的剪贴板条目）、钉图（临时对照的图）各存各的、不合并，靠操作互转。③ 0.4.0 发布后开工，作为 0.5.0。
- 拍板（B 边缘那叠）：① **有了第一条便签才出现**（第一次出现时刘海岛说一句在哪），设置里有总开关，**关掉不建窗口**，便签照样能用快捷键、启动器、全部便签窗口。② 默认右边、只在主显示器；左 / 右、全部 / 主屏 / 指定屏、按住 ⌥ 拖药丸换边换高度换屏都有；~~两块屏相接的那条边不放、自动换到外侧~~（2026-11-09 issue #11 用户改：选了哪边就放哪边，相接的边也放——外接屏当主屏、笔记本在左边时选「左边」那叠却在主屏右边，像设置没生效）。③ 默认不盖在全屏 App 上，设置里可开；快速记一条同别的面板，全屏里也能呼出。④ 扇出的标签 4 秒不碰收回；**打开的便签不按时间自己收**（Noty 是 1 分钟），点别处才收，固定后点别处也不收。⑤ 新增两个自建窗口的例外（边缘那叠、浮动便签），都不激活本 App；快速记一条用 `OverlayPanel`；全部便签是普通窗口、和设置窗同一套打开方式。⑥ 药丸算装饰（截图、录屏都不收），打开着的便签和浮动便签算内容（截图冻结帧里有、能悬停选中，录屏白名单里有，同钉图）；框选、长截图、选录屏区域时边缘不响应鼠标；进状态屏前先落盘、收起那叠。
- 拍板（C 便签本身）：① 编辑器三步都做、分三批，每步做完都能用：纯文本 + 任务 → Markdown 边打边变样 → 行内图片（先不带裁切、宽度预设、工具条）；图片可以晚一个小版本。② 浮动便签一次一张（同 Noty），固定着的那张重启后回到原处；同时浮多张以后再说。③ 8 种纸色照搬、深色外观另调一套；默认系统字体、设置里可换；形状、阴影、动效按 Whisker 重画，另写 `mac-whisker/notes.md`；家族色黄。④ 文字方向菜单不做。
- 拍板（D 数据）：① **单独的库和图片目录**，剪贴板的清理、保留天数、锁屏清空、「重新开始」都碰不到；便签库打不开时单独处理。② **正文不加密**（同剪贴板，靠系统的磁盘加密；Noty 的密钥是库旁边的文件，防不了能读到库的人，放钥匙串则换签名 / 换机 / 从备份恢复时一丢全丢）。③ 归档照搬；**删除进「最近删除」留 30 天**，刚删时刘海岛给「撤销」。④ 便签库每天备份（连图片，留 7 份）；便签文字并进导出文件和每日 JSON 备份当第七类；设置 › 便签另有「导出为 Markdown 文件夹」和「导入」（文件头带编号、颜色、日期，原样导回不重复）。⑤ **iCloud 同步这一版不做**，以后单独立项；模型先留好稳定编号、修订号、删除记录。
- 拍板（E 打通）：① 三个动作进启动器；关键词 `note`：空着列最近的，带关键词搜标题和正文，↩ 打开，⌘↩ 把后面那段话存成新便签；不进默认搜索结果。**2026-10-17 用户去掉**（第 8 批不做）。② 开着便签时从剪贴板面板 / 启动器粘贴要落进便签；点 Kitty 自己的面板不算点别处；剪贴板 ⌘K 加「存成便签」——**粘贴落进便签 2026-10-17 做了（第 8 批 R12），剪贴板 ⌘K「存成便签」用户去掉**。③ 常驻缩略图的菜单加「存成便签」，跟图片那一批——**2026-10-17 用户去掉**。④ 焦点在便签里时划词翻译读便签自己的选区——**2026-10-17 做了（第 8 批 R13）**。⑤ 给别的工具调用的链接（URL scheme）不做。
- 拍板（F 入口）：① 全局键只有「快速记一条」有默认键 ⌥N；「新建便签」「全部便签」不设默认键；归档并进全部便签窗口。② 设置加一页「便签」；快捷键页、速查表、菜单栏、启动器各加「便签」一节，三项同名同序；便签里的按键固定（⌘K 操作、⌘P 固定、⌘T 任务、⌘F 查找、⌘⌫ 删除、Esc / ⌘W 关），不做成可改。
- 不做 / 以后再说：Sparkle、Homebrew、多语言不做（Intel 版 2026-11-16 起能编，见「Intel 编译」）；txt 导出、合成一个文档、Noty 的归档格式不做。以后再说：自定义纸色和「常用」颜色（2026-10-13 用户提了又说「暂时不做，后面再说」；当时的设想：`color` 整数里另编一段表示 sRGB 色值、由选的颜色推出纸 / 色条 / 墨、系统取色面板、最近选过的 8 个记成常用）、iCloud 同步、同时浮多张、图片裁切和宽度预设、表格 / 有序列表的样式（Noty 也没有）、分隔线、裸网址自动成链接、引用嵌套（代码块和 ⌘B / ⌘I 这类加标记的快捷键第 6 批定成不做，2026-10-15 手测反馈第 4 批做了）、斜杠菜单、自动补全成对的符号、代码的语法高亮、⌘K 当链接键（⌘K 是操作菜单；后四样是手测反馈第 4 批定成不做的）、翻译和识字结果「存成便签」、便签选中文字「存成片段」、「只待在一个桌面」、从 Noty 导入它的归档；把便签里的图片拖到别的 App 成文件、在便签里按住图片挪位置、点开看大图、动图播放（只显示第一帧）、图片说明文字（第 7 批定成不做，图片的工具条 / 裁切 / 宽度预设见上面「图片裁切和宽度预设」）；启动器 `note` 关键词、剪贴板 ⌘K「存成便签」、常驻缩略图「存成便签」（2026-10-17 用户在第 8 批去掉）、文字颜色的快捷键和 ⌘K 入口、任意颜色（取色板）、高亮底色、字号 / 字体、任务状态的快捷键 / 截止日期 / 按状态筛选和排序、导出成一个合起来的文档 / txt / PDF、导入时进子文件夹 / wiki 式 `![[图]]` / 联网下载图片、导出时自动打开访达（第 8 批）；标题 4–6 级的菜单项（能手打）、多选几条一起导出、拷贝为 Markdown、脚注、下划线、任务以外的勾选框（第 8 批之后的一轮）。
- Noty 怎么做的、立项时的实测、做法（数据，第 1 批照它写的库、备份和导出格式）、分批和各批一行摘要（提交号、`HANDTEST.md`「便签手测」编号）已归档到 `docs/archive/PLAN-batches-2026-10.md`（§10「便签」）；各批的详细实现、量到的数和评审记录在 `docs/archive/PLAN-notes.md`。
- 已知取舍（便签的备份，2026-10-12 评审时记下）：① 便签全删光之后不再备份（空表不备），旧备份不再轮换、一直留着。② 永久删除的便签在 `notes-backups/` 里最多还留 7 份（不是每天都开就更久），在每日 JSON 备份里同理。③ 便签连续 7 天不可用（每次都选「这次先不用」、或者一直是更新版本写的库）时，带便签的每日 JSON 会被不带的顶光——这期间 `notes-backups/` 不动，数据还在。

- 仍然生效的约定（不在这一节重复）：便签库、图片、备份和剪贴板互不相干在 mac-clipboard §1；那叠和浮动的窗口、焦点、键盘、截图 / 录屏里各算什么在 mac-overlay-panel §12；正文编辑器、Markdown、任务、颜色、行内图片、导出导入在 mac-overlay-panel §3 §5；长相和交互在 `mac-whisker/notes.md`；划词读便签选区在 mac-translate §5。

**ponytail（便签这一族里刻意留下的简化和上限，升级路径都写在原注释里）**

| 位置 | 简化 / 上限 |
|---|---|
| `Notes/Note.swift` | 正文上限由编辑器 / 快速记一条 / 导入各自先拦，仓库自己不拦；标题和摘要认代码块只看开头 `blockScanLimit` 个字 |
| `Notes/NoteStyles.swift` | 露着标记的那一行每次整篇过一遍属性（1.2 MB 量过，每挪一次光标约 31 ms） |
| `Notes/NoteTextView.swift` | 连续排版（不开 non-contiguous）；组字中超出上限整段退回、撤销栈清空；软换行 U+2028 / U+0085 不处理；查找条聚焦时正文标记全藏，搜到藏在标记里的字可能看不见高亮 |
| `Notes/NoteTextView+Images.swift` | 复制图片时转 PNG 在主线程做（用户主动复制一张，几十毫秒） |
| `Notes/NoteImageAttachment.swift` | 动图只显示第一帧；代码块里的图片令牌也显示成图，不能按原文 |
| `Notes/NoteImageStore.swift` | 清理时在主线程列一遍目录、逐个解 UUID（几千张以内） |
| `Notes/NoteMarkdown.swift` | 强调的定界没照 CommonMark（紧挨着的标记按就近配对）；链接地址长度封顶；找收尾围栏是线性扫 |
| `Notes/NoteMarkdownFiles.swift` | 导出文件名截到 80 个字 / 200 字节，不按文件系统的 255 字节；代码块里的图片令牌导出时不带文件 |
| `Notes/NoteCapture.swift` | 面板高度是估的（系统一直显示滚动条时文本框窄 15 pt，可能早折一行） |
| `Notes/NoteDeckView.swift` / `NoteDeckModel.swift` | 一次画全部标签，拖到视口外不自动滚；「+N」展开滚过之后卡片按没滚时的位置摆 |
| `Notes/NoteDeckOptions.swift` | 显示器用 `localizedName`，同型号第二块起加序号 |
| `Notes/NoteDeck.swift` | 只认输入法组字；表情与符号面板不算，点了会把没固定的便签收掉 |
| `Notes/NoteSheetModel.swift` | 操作菜单不能打字过滤（7 项 + 8 种颜色，方向键够用） |
| `Notes/NoteStore.swift` | 视图每次访问都现筛现排、搜索每次把正文现折叠一遍（几百条毫秒级） |
| `Notes/NotesBackup.swift` | 和 `Storage/Backup.swift` 是平行的两份；图片靠 APFS 克隆，数据目录在别的文件系统上就是真拷贝、七份备份占七倍 |
| `Notes/NoteWall.swift` | 墙卡片上不画引用的竖线和代码块的圆角底，只一眼看个大概 |
| `Shell/OverlayPanel.swift` | 关闭淡出用窗口帧动画；浮层里的「拷贝」不经 `Paster`；`saveFrame` 只存当前帧 |
| `Shell/Paster.swift` | 按物理键位发 V，Dvorak 这类布局下会变成别的键 |

**便签的四个新功能（2026-10-22 开工，进 0.6.0）**
- 来由：设置 › 关于「未来计划」里的四条新功能（iCloud 同步、自定义纸色、同时浮几张、图片裁切和宽度档位）。调研在主检出 `macos/build/research/notes-roadmap-2026-10-19/`（`icloud.md`、`three-features.md`、纸色推导的原型 `three-features-proto/`），拍板页 https://claude.ai/artifact/7GJvFLf6Q5UBxQaxJL45JM（19 项，生成脚本 `build-decisions.py`），交接 `HANDOFF-features.md`。用户 2026-10-22：**19 项全部按推荐，唯一的改动是 E1——直接进 0.6.0**（推荐写的是 0.7.0；0.6.0 还没发布，版本号不改）。在检出 `kitty-tools-macos-roadmap`（分支 `roadmap-wip`）里一批一个提交，评审过 rebase main、ff 并回 main。
- 拍板（A 同步）：① **同步文件夹**，不走 CloudKit（团队没付费会员；CloudKit 要入会、换 Developer ID 签名、公证，所有用户要重给一遍授权）；数据准备（状态改动时间、同步账本、完整的电脑编号、永久删除的记录、三方合并的纯函数）两条路共用，以后入会只换执行层。② 默认关，设置 › 便签 加一节「同步」：选文件夹、看状态（上次同步、为什么没同步）、立即同步、关掉。③ 只有两边都改过才算冲突：后改的赢，输的那版另存进「最近删除」，刘海岛说一句；只有一边改过直接换、不留旧版。④ 一边删一边改：留后改的内容、照旧在「最近删除」里；永久删除也传（墓碑），对面那条要在「最近删除」里、之后没再改过才真删。⑤ 一轮要放进「最近删除」的超过 20 条或三成就停下来问；文件夹里放标记文件，读到才算「是那个文件夹、列表是真的」，列目录出错整轮放弃。
- 拍板（B 自定义纸色）：① **分开存**：`color` 写「最接近的预设」，另记一个色值（库加一列、导出文件加一个可选字段），表结构版本和导出格式都不升——0.5.0 看到的是最接近的那种，改正文不碰新的那一列。② 挑的颜色就是浅色外观的纸，太深才提亮到刚好合格；色条、墨、深色那套按感知亮度（OKLCH）推，增强对比度那一档自动跟上。③ 颜色菜单末尾「其他颜色…」打开系统取色面板，边拖边变。④ 最近用过记 8 个（这台电脑的偏好，不跟导出走），颜色菜单里预设后面一节；⌘. 和新建便签的轮换只在 8 种预设里。
- 拍板（C 同时浮几张）：① 最多 5 张，再浮一张时最久没碰的那张收回边缘（刘海岛说是哪张）。② 按菜单浮出来的和已经浮着的错开 24 点往右下，出了屏幕回到第一行再往下一行；拖出来的不动。③ Esc / ⌘W 只收当前那张，键盘还给原来的 App、不跳到另一张。④ 固定着的每一张重启后都回原处（都不当键盘焦点）；「全部收回」先不做。
- 拍板（D 图片）：① 裁切**另存一张新图**（新编号；令牌写法一个字不改，0.5.0、导出、复制、备份都不用动，⌘Z 回原图，原图按老规矩没人用 30 天才删）。② 裁切在这条便签上盖一层裁切视图（同一扇窗口，不另开、不碰激活）。③ 宽度五档：小 120 / 中 240 / 大 360 / 铺满（存上限 4000）/ 原始大小（不记宽度），现在是哪档打勾，选中几张一起改、一步撤销。④ 右键点在图片上弹图片自己的小菜单：宽度五档、裁切…、拷贝。
- 拍板（E）：① 都进 0.6.0。② 顺序 图片宽度档位 → 自定义纸色 → 同时浮几张 → 图片裁切 → 同步，一批一个提交。
- 不做 / 以后再说：CloudKit；几张浮动便签之间轮换的快捷键；「全部收回边缘」；新插的图默认用哪档宽度；裁成圆形、滤镜、旋转；iPhone / iPad 版。
- 各批摘要（1 图片宽度档位、2–3 自定义纸色、4–5 同时浮几张、6 图片裁切、7–10 同步的数据准备 / 文件夹写法 / 执行层 / 设置页；手测 270–295）已归档到 `docs/archive/PLAN-batches-2026-10.md`（§10「便签的四个新功能」）；规矩在 mac-native §2「便签同步」、mac-overlay-panel §3 §5 §12、`mac-whisker/notes.md`。
- 留给执行层的（原第 7 批，第 9 批已照做，规矩在 mac-native §2「便签同步」）：正在编辑（尤其输入法组字中）的那条，合并结果换进来之后编辑器会拿旧底 + 新字整段写回、钟又 +1，把同步来的改动盖掉——执行层要等那条不在编辑时再换；自己子文件夹里某条的 `clock[本机]` 比库里大（时间机器恢复）要换编号；文件写出去之前先落盘。
- 没改的（原第 9 批）：换编号后本机旧的子文件夹在「别的电脑」里显示成同名的一台；网络盘卡住时一轮不结束（ponytail）。
- 2026-11-27 产品体检 D7：冲突另存了的那一句（「两台电脑改了同一条便签」）带「查看」（打开类，那一张的列表里也点得到）：打开全部便签窗口、
  在「最近删除」里选中另存的那一版（`NoteSyncer.reveal` → `showNotes(revealing:)`；一轮里存了几条的选第一条）。同步数据格式、另存那条的编号和
  标题一个字没动（标题加「另一台 Mac 的版本」要几台一起升级，没选）。
- 2026-11-27 产品体检 C7：全局动作「记下选中的字」（`HotKeyAction.noteFromSelection`，加在枚举末尾、不设默认键，归便签；名字取短的是为了主界面
  格子一行放得下——「把选中的字记成便签」放不下，整块面板的格子会跟着高一行）。读选区同划词翻译（`AppDelegate.yieldKeyForSelection` 共用：
  自家浮层是 key 的先收起；便签正文里选的读便签自己的选区，不走 AX、不发 ⌘C；没给辅助功能授权先说），读到了按快速记一条的口径记成一条新便签
  （`AppDelegate.recordAsNote`：去首尾空白、标题空着、超过 1 MB 不存），岛上「已记下」+「打开」（同快速记一条的「打开」，`AppDelegate.openNote`）。
  菜单栏、启动器、快捷键页、速查表都按分节自己跟上；主界面先不摆（`Home.unlisted`：插件那一节会多出只有一格的一行，等主界面自定义 #60
  并进来再定）。翻译浮窗原文那一排多一个「记成便签」图标、翻译历史 ⌘K 多「记成便签」（记原文；便签关着时都不出现）——卡片本身没有 ⌘K，放在原文那一排。
- **有序列表跟上编号**（2026-12-17 全局优化 C6，思路参考 Noty 1.10（MIT），代码自己写）：纯函数 `NoteTasks.renumber`（改之前的正文 + 这次改动 →
  后面同组的编号换成什么），编辑器在 `shouldChangeText` 里照改之前的正文算好、`didChangeText` 里落下（`applyRenumber`：同一个事件里改，撤销跟这次改字是一步；
  算到要改时先断开连打的合并，落完再断一次）。只在改动动了列表结构时算（跨行，或碰到的那一行序号变了；只在内容里打字不算）；同一缩进一组（同右键
  「格式 › 有序列表」），缩进更深的行不断开，空行、缩进不比它深的别的行断开；这次打的序号（改动碰到了「数字. 」）照用，后面的接着它；删掉开头那项时
  下面的接着它的编号；只换改动后面的数字（光标不错位）；看到的几行里有围栏、改在代码块里、组字中、撤销重做、多段改动都不算。单测
  `NoteTasksTests.renumber*`、`NoteTextViewTests.orderedListsRenumber`；随机探针 2 万步过了。手测 HANDTEST「全局优化插件手测」第 12–13 条。
  - **评审后（2026-12-18）**：① 删掉的项的编号（hint）碰到改动后面原样留下的更浅的有序项、不比它深的别的行就作废——不再漏到别的大项底下的
    子列表（「1. a /    1. x / 2. b /    3. p」删掉 x，p 不变成 1）；⇧Tab 退出来的那一项不算（它底下原来的兄弟照旧从 1 起）。② 只重编这次改动碰到
    的那几个缩进层（改之前碰到的行、改之后碰到的行里有序项的缩进；只删了几整行时，删的那一处后面那一行比删掉的还深的不算），没碰过的子列表原样
    留着；原来带前导零的按原来的位数补零（回车续行也补：「01.」续出「02.」）。③ Tab / ⇧Tab 挪到另一层、前面没有同组的项的从 1 起。单测
    `NoteTasksTests.renumberOnlyTouchedLevels`、`NoteTextViewTests.orderedListsRenumber`（Tab 那一段）；手测第 24–26 条。

**全局同步（2026-10-23 拍板；0.6.0 只挪位置，其余进 0.7.0）**
- 来由：用户 2026-10-23「便签这个同步功能是不是可以移动到通用里面，直接全局同步就可以了」。拍板页 https://claude.ai/artifact/HPqLM8wzRHx9eF5dpFBfQv（20 项，生成脚本在主检出 `macos/build/research/global-sync-2026-10-23/build-decisions.py`；对标 Raycast Cloud Sync、Alfred 同步偏好文件夹、Paste 的 iCloud 同步，查的官方说明），用户「全部按推荐」。
- 拍板（A 入口）：设置 › 通用 里一节「同步」，便签页那一节拿掉；一个文件夹管全部；每类一个勾，默认勾上推荐的几类，取消一类只是不再同步、文件夹里的不删。**升级例外**（第三轮体检 R1，2026-10-27）：0.6.0 时就开着便签同步、升上来的那台（同步文件夹有、设置这一类没有账本、勾从没存过，`NoteSyncer.isUpgrade`），便签之外的几类第一轮之前先不勾、存下来——不然设置第一次合是 adopt，不问就把这台的设置、快捷键、功能开关整个换成别的 Mac 的、再按对面的保留天数清历史；刘海岛（并进「已更新到」那座）和设置页各说一声。**勾上时先问**：勾上一类会是它第一次合（没有这个库的账本）而文件夹里有别的 Mac 时，先弹「『某类』和已经在同步的 Mac 合在一起？」，说明和选文件夹时那段一样（`NoteSyncer.joins`）；0.7.0 里第一次选文件夹的照旧走选文件夹时那一问，开同步时把勾存一份。
- 拍板（B 同步哪些）：同步设置（**留在本机**：启动台整页、录屏 / 录音选的麦克风、便签放在哪块显示器，加上导出已经排除的窗口位置、文件夹路径、授权状态这些）、全局快捷键、功能开关、片段和文字收藏和收藏夹、生词本、网页搜索与快捷链接、翻译服务列表（**密钥不同步**，别的 Mac 上显示「还没填密钥」、自己填一次）、启动器收藏（另一台没装的 App 不显示）；图片收藏以后再说，文件收藏不同步；**不同步**剪贴板普通历史、翻译历史、启动器使用记录、启动台排法。
- 拍板（C 怎么合）：一条一条的数据（片段、收藏、生词、搜索与链接、翻译服务、启动器收藏）后改的赢、不留旧版；删除也同步（留记录），一轮删太多先停下来问（和便签同一个刹车）；设置一项一项比、后改的赢（要开始给每一项记改动时刻）；新加入的 Mac 设置和快捷键跟着文件夹里已有的，数据合在一起（同样的正文不重复），开之前的「合在一起？」写清楚。
- 拍板（D）：0.6.0 只把便签同步挪到「通用」（说法改成全局的，暂时只有便签一类），其余几类进 0.7.0；顺序 挪位置 → 框架和按类开关 → 片段、收藏、生词 → 搜索与链接、翻译服务、启动器收藏 → 设置、快捷键、功能开关。**0.7.0 那几批不进 main**（main 是 0.6.0 的发布线）：在 roadmap 检出另开分支 `sync-wip` 做、审查后各一个提交，0.6.0 发布后再 rebase 并回 main、改版本号（2026-10-24 0.6.0 发布后以合并提交 `c2dca076` 并进 main，版本号升到 0.7.0）。
- 各批摘要（1 挪位置、2 引擎、3 片段收藏生词本、4 搜索翻译服务启动器收藏、5 设置快捷键功能开关和状态屏的状态、第三轮体检第 6 批提速）和并回 main 时的更新日志草稿已归档到 `docs/archive/PLAN-batches-2026-10.md`（§10「全局同步」）；现行规矩在 mac-native §2「便签同步」里的「全局同步」，执行层要守的写在 `Storage/SyncRecords.swift` 文件头。
- 留给执行层（原第 2 批，写在文件头）：账本和数据同一个事务提交、从备份恢复时账本跟着退回、关掉一类不清账本、交进来的是落下的全部、编码稳定、值里不带只属于这台电脑的东西。
- **用户 2026-10-24 定**（原第 5 批）：保留天数、「不记录」的 App、剪贴板功能、复制即译这几项**继续跟着别的 Mac 同步**、不进 localKeys（评审 H1；第一次合时「合在一起？」里写明，之后别处把保留天数改短本机也跟着清，清掉了刘海岛说几条）。
- 没改的 / ponytail（原第 3、5 批和第三轮体检第 6 批）：别人一份文件一直读不出来（不用了的电脑留下的坏文件）这一类一直停（ponytail，要忽略再加）；便签库打不开时整个同步都没有（电脑编号在便签库里）；「不记录」的 App 列表整张一条（两台同时各加一个丢一个，ponytail）；改回默认和别处同时改值时改值的赢（墓碑压不住同时的改动，写在文件头）；跨版本收拾规则变了（表情清单、保留档位）可能把新版本的值收拾掉再发回去；指纹只在内存、重启后第一轮全合；没变的一轮仍随文件数线性涨（5000 条 13–19 ms），升级路径 FSEvents。

### 启动台（第八族，0.6.0，2026-10-18 立项）

需求、做法和验收标准在 `macos/build/research/launchpad/SPEC.md`（用户交给 agent 的规格；R1–R11 是验收标准）。这里只记仍有效的约束和已定的事。
- **是什么**：复刻 macOS 15 的全屏图标网格（macOS 26 起系统那个换成了「应用程序」视图）。**只在 macOS 26 起出现**（2026-10-19 用户定）：15 上系统自带启动台，我们的整个藏起来（`Launchpad.isAvailable`，各入口怎么藏见 mac-launchpad §4）。**和现有的「启动器」（`Launcher/`，⌥Space 的搜索框）是两个东西**：名字、设置、快捷键都分开。家族色是桌面那组的青 `Style.Family.desktop`。
- **在哪**：`KittyTools/Launchpad/`（§4 文件表），设置页 `Settings/LaunchpadTab.swift`；规矩 `mac-launchpad` + `mac-whisker/launchpad.md`；手测 `HANDTEST.md`「启动台手测」。
- **窗口**：自建窗口的新例外 `LaunchpadPanel`（mac-overlay-panel §1）：盖满鼠标所在那块屏、`.statusBar`、`.nonactivatingPanel` + `canBecomeKey`、不激活本 App、每次打开新建、收起放掉。常规入口盖住菜单栏和程序坞。独立图标打开时面板在程序坞下一层，菜单栏和程序坞都能点，壁纸铺满屏幕，网格按 `visibleFrame` 排。
- **布局**：一份 JSON 存 `Prefs.launchpadLayout`（注册空串默认值，SettingsArchive 的「设置」一类跟着导出 / 导入和每日备份走；不另开库）。App 按 bundle id 认（没有的按解开链接后的路径）。第一次打开、还没存过布局时：有系统旧启动台库就自动导入（SPEC §5.4），读不到用默认排法（系统 App 在前、`Utilities` 进「其他」文件夹、其余按显示名）。
- **入口**：独立程序坞图标（按需添加）、菜单栏一项、现有启动器里一条「启动台」、全局快捷键（默认不设）、触控板捏合（第 3 批，主入口）、触发角（第 3 批，默认关）。总开关 `Prefs.launchpadEnabled`（2026-10-21 并进功能开关 `Feature.launchpad`，见下面「功能开关」）。截图 / 录屏 / 状态屏 / 正在录快捷键时不响应；打开别的功能先收起。
- **独立程序坞图标**（#93，2026-12-14，用户选新增签名入口，放在应用区）。设置 › 启动台 › 添加到程序坞…，确认后 `LaunchpadDock.swift` 只追加一项到 `com.apple.dock` 的 `persistent-apps`，读回核对后才重启当前会话的程序坞。按地址和 bundle id 防重，图标直接拖出即可移除。不随设置同步，不改变主程序的图标。入口是 `Contents/Helpers/Kitty Launchpad.app`，id 为主程序 id 加 `.launchpad`，同团队签名，按原有审计令牌校验逻辑只收它发来的 `<主程序 id>://launchpad`，收到回执入口就退出。冷启动等偏好就绪；插件移除后程序坞那一项还在（只有用户能拖掉），点它打开启动台插件的介绍页，不直接添加。`launchpadSmoothPaging` 同启动台别的键留在本机（`SettingsSync.localKeys`）。
- **右键菜单、拖进程序坞、F4 打开**（2026-12-30，对着同类工具列的差距清单，用户「先做这三样」；做法和红线在 mac-launchpad §1 §3 §4，手测 HANDTEST 同名一节）。
  右键菜单从面板的 `sendEvent` 进、按模型的格子认，不做「移到第 N 页」。拖进程序坞是把我们自己的拖动换成系统的拖拽，程序坞在左右两边又被启动台盖着时不做
  （那条边留给拖着翻页）。F4 默认关：关掉系统登记在那个键上的动作（放大镜键本来打开系统搜索），自己注册，退出时还；私有接口还是「换掉系统的 ⌘Tab」
  已经同意的那一个，扩了用途。没做的：程序坞在左右两边时从快捷键打开的启动台里拖进去、菜单里「移到第 N 页」。
- **滚轮平滑翻页**（同上）。`Prefs.launchpadSmoothPaging` 默认关。开着时主网格和文件夹每格改一页目标，连续拨动用 `Style.Curve.launchpadWheel` 接着滑。触控板、键盘照旧，减弱动态效果时直接换页。反向沿用 #89，启动台当 key 时不把一格拆成像素，`ScrollTap` 那边的反向只处理一次。
- **滚轮翻页方向**（#93 第二条回复，2026-12-28 用户「做」）：报告人浏览器、访达的方向合适，只想让启动台反过来，「鼠标上下反向」是所有 App 一起反、
  帮不上。设置 › 启动台「滚轮翻页方向」两项：和别的 App 一样（默认）/ 和别的 App 相反，存 `Prefs.launchpadWheelReversed`（留在本机）。
  写成「一样 / 相反」、不写成「往下拨 = 下一页」：后一种要知道滚轮真正往哪边拨，得信事件上「已按自然滚动翻过」的标记，别的反向工具改了
  距离不改标记时选项就说反了；相反的那一项总能换到另一边。只在 `LaunchpadModel.scroll` 里反：上下拨、不带阶段的才算（一格一格的，和
  MX Anywhere 这类高分辨率滚轮发的连续滚动），触控板、妙控鼠标带阶段不动；按着 ⇧ 拨的还是上下那个滚轮，跟着反（同平滑滚动插件），横着的滚轮不反（往右 = 下一页）。
  ponytail：没阶段的一律当鼠标滚轮，没去问发送设备（`ScrollTap.device`）；哪天有触控板的滚动不带阶段也跟着反，再按设备分。
- **对标开源项目修的八条**（0.12.1，2026-12-28，用户「一起修掉」；规矩写进 mac-launchpad §1–§5，坑在 mac-oss-check `pitfalls.md`）：⌘← / ⌘→ 真键盘不生效、没有阶段的精确滚轮翻不了页、更新后换了 bundle id 丢位置、访达替身不列、从文件夹拖出来的不能直接合成、删 App 时先收起了不报结果、没有 Info.plist 的「.app」文件夹也列、锁屏时捏合会打开。**没动、等定的**：触控板两指**竖着**滑的翻页方向和滚轮相反（原来就这样）；指向 `/System/Library/CoreServices/Applications` 的替身仍不列。
- **不做**（这一版）：下载中的 App 进度图标、往程序坞拖、iCloud 同步布局、小组件、按分类自动整理、多块屏同时显示、自定义图标、给文件夹换颜色。（隐藏 App、常用的一排 2026-11-22 issue #44 加了，见下一条）
- **隐藏 App、常用的一排**（issue #44，2026-11-22；拍板页 https://claude.ai/artifact/L36y2Kgb2BuY8pcnc4pBPz ，用户「全部按推荐」）：
  报告人要隐藏 / 显示、调顺序、顶上一块按使用次数变的「热门」、文件夹——调顺序和文件夹 0.6.0 就有（回复里教了怎么用）。
  **隐藏**：设置 › 启动台 推进去「隐藏的 App」（`LaunchpadHiddenPage`，能搜的列表、开关 = 显示着），存 `Prefs.launchpadHiddenApps`（id 一行一个）；
  排布时当成没装（`Launchpad.layoutApps`：打开时合并、默认排法、导入后合并都用它，导入读旧库仍给整个目录，免得被说成「已经卸掉」），
  不变式不用改；搜索照样搜得到；再显示的接在最后一页末尾。系统旧启动台没有隐藏（只能塞进文件夹），对标 LaunchNext / Launchie 都有。
  **常用的一排**（`Prefs.launchpadFrequentRow`，**默认关** = 照 macOS 15 原样；26 的「应用程序」视图和 iOS 资源库顶上都有「建议」，算苹果自己的做法）：
  网格上面固定一排（列数个），按 `LauncherItem.systemUse`（Spotlight 按天、28 天衰减，程序坞 / 访达打开的也算）+ `LauncherUsage` 全局分（启动器 / 启动台里打开的，14 天衰减）排，
  0 分的不上，隐藏的不上；打开那一刻排好、这次开着时不变；占原来网格区域最上面一格高，网格往下让、格子跟着矮（`LaunchpadMetrics.frequentRow`，页点不动）；
  搜索、开文件夹、抖动时淡掉、地方留着；只能点开，不能拖，方向键不进这一排。两个偏好跟启动台别的设置一样只在这台 Mac（`SettingsSync.localKeys`），跟着导出走。
  - 下一版更新日志（启动台）：设置 › 启动台 里能隐藏不想在网格里看到的 App（搜索照样搜得到）；打开「顶上一排常用的 App」后，网格上面多一排最近用得多的 App。 /
    In Settings › Launchpad you can hide apps from the grid (they still show up when you search), and turn on a row of your most-used apps above the grid.
- **留空位 / 自由摆放**（issue #76，2026-12-09；拍板页 https://claude.ai/artifact/KD5FJmN1tRpAUbsixjnMGp ，用户「全部按推荐」）：当时定的是先不做（产品方向页推荐外圈冻结，启动台在外圈）；
  **2026-12-28 做了**：报告人 12-14 确认就是要留空，用户拍板「做」，分支 `claude/issue-76-launchpad-gaps`（从 0.12.0 之后的 macos 切）。系统的启动台和 26 / 27 的「应用程序」视图都不能留空位（手机主屏幕 iOS 18 起能），同类里只有 Launchy（AGPL）明确支持。
  报告人原话「自定义拖放位置，不自动排列」：拖动没坏，是现在拖到这一页最后一个图标后面的空格子会落在末尾（`LaunchpadModel.dropTarget`）。回复先问清楚是不是要留空；速查表「启动台」那组补了拖动、拖到正中建文件夹、按住 / ⌥ 抖动三行，「启动台的按键」那一行加了「拖动、拖放、拖放位置、拖动位置、排列、移动、文件夹、抖动、删除」搜索词（可发现性，同 PLAN §10「可发现性」）。
  **做法（照当时定的 4A–10A）**：设置 › 启动台「排列」里一个开关「允许留空位」，**默认关**（关着和现在一样）；开着时拖到空格 = 落在那一格，落在图标的左 / 右边上照旧插进去、后面的往后挤到这一页第一个空格为止（这一页没有空格才顺到下一页开头）；拿走、卸掉、隐藏、文件夹解散后留下的留成空格，整页都空了才去掉这一页；新装的、再显示的照旧接在最后一页末尾、不填中间的空格；改行列数时空格当一格一起顺（撤销照旧）；关掉开关当场挤紧、岛上带「撤销」；存法是每页的格子里加一种「空格」格子、**格式号不升**（0.10.x 的 `LossyTile` 跳过不认识的格子 → 自动挤紧、App 一个不丢）。
  做的时候补定的三条：① 落在图标上、后面没有空格又放不下时，往前补掉最近的空格（满页里换个位置不会把最后一个挤到下一页）；② 改行列数放不下时先补掉这一页的空格，补完还放不下才顺到下一页；③ 指针在空格上落点马上换、不等让位的 0.15 s。规矩在 `mac-launchpad` §1「留空位」，单测 `LaunchpadGapTests` + `LaunchpadFuzzTests` 的 …WithGaps，手测 `HANDTEST.md`「启动台留空位」。
  没做：旁白本来就不能挪图标，放进孤立的空格也一样没有。
  顺带修了原来就有的：把一页的最后一个图标拖到后面的页，松手后屏上跳到再后面一页、刚放下的不见了（留空位开着、关着都一样）。
  更新日志在 0.12.1。
- 四批进度、两轮评审（FIXES F1–F46、FIXES-2 G1–G29）、七轮真机反馈、捏合跟手、调度中心里打开、四指捏合两处修复和 R11 量出来的数已归档到 `docs/archive/PLAN-batches-2026-10.md`（§10「启动台」）；规矩在 `mac-launchpad` + `mac-whisker/launchpad.md`，手测 `HANDTEST.md`「启动台手测」。
- 还没做 / 没量的（原文在归档各轮里）：系统手势开着也能用（B）等用户在场时跑探针（`build/research/launchpad/probe/`），过了做第 2 批；没做「系统手势开着时拦下系统的捏合给自己用」（要事件拦截 + 私有事件类型，另议）；PR #1（2026-11-06）只收了 macOS 26 读 `showSpotlightGestureEnabled` 和「复制命令」，没收的两块：26 上「显示桌面」和四指张开 / 捏合撞车（作者的会话层吞事件拦截 + AX 观察程序坞；用户 2026-11-06 定先不做）；26 上关掉设置窗后启动台没法打字：2026-11-12 收了作者后推的 fc87e37c（26 上从启动起 `.regular`、程序坞图标常驻、运行中不降策略），按外部 PR 的规矩做成设置 › 通用「在程序坞显示图标」（只在 26 上出现、默认开，`NSApplication.keepsDockIcon`）；开发机是 27，没在 26 真机上验；没做：面板常驻（A8 的 ②，开头那约 0.1 s 真机觉得慢再做）；逐渐加模糊 2026-12-08 做了（不走 A6 说的私有模糊半径：多做一张轻糊的壁纸垫底、全糊的跟着开 / 收进度淡上来，`LaunchpadBlurFade`，分支 `alcove-blur-wip`；下一版更新日志（启动台）：捏合打开 / 张开收起时背景渐渐糊上去，不再是清楚和糊的两层叠在一起。 / The Launchpad background now blurs in gradually as you pinch it open or closed, instead of a sharp and a blurred layer crossfading）；拖动 / 跟手的每帧时间、真机第一帧、静置 CPU **都还没量**（单测里不注册触控板回调，HANDTEST 10 / 16）；Release 单测构建在这个仓库里本来就编不过（和这一族无关），量的是 Debug / `-O` 覆盖。

---

### 功能开关（2026-10-21 立项，0.6.0）

- 用户 2026-10-21：「不用的功能模块可以有一个关闭的按钮，或者就不加载这个模块」。方案 `build/research/features-2026-10-21/SPEC.md`（D1–D8 都按推荐；
  原想交用户的 agent 做，2026-10-22 用户改成主会话直接做，在单独的检出 `kitty-tools-macos-features`、分支 `features-wip`）。
- 对标、实现（`Shell/Feature.swift` 和各处怎么接）、评审后一轮、验证已归档到 `docs/archive/PLAN-batches-2026-10.md`（§10「功能开关」）；规矩在 mac-native §1「功能开关」，手测 `HANDTEST.md`「功能开关手测」1–14。
- 原理：代码不拆插件（`Bundle.unload` 要保证没人引用、`dlclose` 不卸含 Objective-C 类的库）；没执行过的代码页本来不进常驻内存，
  省的是运行时的东西——全局快捷键（交还系统）、剪贴板 0.3 s 轮询和复制图片后的识字、启动器 / 启动台启动时扫目录、启动台常驻图标（约 15 MB）、
  触控板回调、触发角、便签屏幕边缘的药丸。
- 拍板：八个功能（= 设置侧栏的八页，`Feature` 与 `SettingsPage` 同名）各一个开关；两处同一个偏好（通用页最上面「功能」一组 + 各页第一行「启用…」，
  关着的页其余设置变淡点不了、管数据的不变）；立即生效；关掉 = 入口全藏 + 快捷键不注册 + 后台停，**数据层照常**（库照开、每日备份、保留天数和
  「最近删除」到期照删）；默认全开、引导不加；启动台原来的总开关并进来；开关跟着导出的「设置」走，导入会让剪贴板从关变开、让复制即译实际跑起来时
  橙字提醒；不做一键全关。
- 2026-10-22 第九族程序坞预览加进来：九个，它**默认关**（`Feature.defaultOn`，拍板页 A3）、没有全局动作（`FeatureTests` 的例外），见下面「程序坞预览」。

### 程序坞预览（第九族，0.7.0，2026-10-22 立项）

- 用户 2026-10-22：要 wins.cool（付费闭源）里的 Dock Preview——鼠标停在程序坞的 App 图标上，弹出它所有窗口的缩略图。
  调研和拍板页在 `build/research/dock-preview-2026-10-22/`（`decisions.html`，17 项**全部按推荐**；探针源码在 `probe/`）。
  集成进 Kitty 当第九族、不新开项目（授权、浮层、截窗口、设置、更新都现成）；进 0.7.0（0.6.0 照原计划先发）；主会话在单独的检出
  `kitty-tools-macos-dock`（分支 `dock-wip`）分批做。
- 对标：DockDoor（6.4k 星，GPL-3.0，最像）、AltTab（16.4k 星，⌥Tab 切换器，列窗口 / 切窗口的做法）、DockPeek（只用公开接口）；
  **都是 GPL 系，只借做法、不拷代码**。
- **私有接口**（用户 2026-10-22 拍板 A1「四个都用」，同日又同意加查桌面的那个；全在 `DockPreview/WindowServer.swift`，跑起来时
  `dlopen` / `dlsym`，取不到就退回公开做法）：`_AXUIElementGetWindow`（辅助功能的窗口 → 编号；退回按标题 + 位置大小配）、
  `CGSHWCaptureWindowList`（截窗口；退回 ScreenCaptureKit，只截得到当前桌面上的）、`CGSCopySpacesForWindows`（在哪个桌面；
  取不到就不列别的桌面上的）、`_SLPSSetFrontProcessWithOptions` + `SLPSPostEventRecordTo`（按编号切过去、当 key；退回
  `NSRunningApplication.activate`）；配套 `CGSMainConnectionID`、`GetProcessForPID`（废弃的公开函数，直接调有警告）。
- 本机实测、做法、面板和时机、两次手测反馈（快速划过程序坞、压住程序坞的名字提示）、三批进度已归档到 `docs/archive/PLAN-batches-2026-10.md`（§10「程序坞预览」）；现行规矩在 `mac-dock-preview`（私有接口、听程序坞、列窗口、缩略图、面板和时机、内存、测试口径）+ `mac-whisker/dock-preview.md`，手测 `HANDTEST.md`「程序坞预览手测」。
- **默认关**（拍板 A3）：`Feature.defaultOn`，程序坞预览注册成 false（导出只带存过的值，导入旧文件会回到关）；运行中打开时缺
  辅助功能就弹系统的授权框，有了再要屏幕录制（`AppDelegate.applyFeatures`；启动时不问）。导入会不会打开它不进
  `SettingsArchive.privacyLosses`：缩略图只在内存里、不往外发。
- 2026-10-29 体检（用户「说不上来哪里不对劲」，对照 DockDoor 和系统菜单查出 7 条，用户选改 1–4）：等着弹时按过鼠标不弹、
  收着时停稳一半就列窗口截图、面板直接出现不淡入、✕ 挪到左上角；没改的 5–7（悬停改强调色描边、换图标不滑改成跳、长标题中间截断）
  先搁着。规矩在 mac-dock-preview §5、mac-whisker-dock-preview §1–3，手测 HANDTEST「程序坞预览手测」18、19。
- **点图标收起前台 App**（issue #75，2026-12-08，外部建议「像 Windows 任务栏那样点一下收起、再点恢复」，作者另提「能选隐藏还是最小化更好」）：
  对标 DockDoor（GPL，只看思路）、WinDock / Dockimizer（MIT）、Windows 任务栏。产品方向页（外圈只修不扩，还没回）之外用户拍板「不等，现在做」，
  先「只做隐藏」，12-09 真机试过后说隐藏没动画、要「加最小化选项」。设置 › 程序坞预览 一个开关（`Prefs.dockPreviewClickHide`，默认关）+
  「收起方式」隐藏 / 最小化（`Prefs.dockPreviewClickStyle`，默认隐藏：一下子收、再点全部回来、别的桌面上的也一起；最小化有缩进程序坞的
  动画、只收当前桌面上的，记下收了哪几扇、再点时全还原——系统只还原一扇）。同日用户又要「单击只收最前面那一扇、双击才收全部」做成开关
  （`Prefs.dockPreviewClickFrontOnly`，默认关，只管最小化）；为了「再点一下放回那一扇」，还原改成「记录里还有最小化着的就还原」、不再看
  屏上有没有窗口。又转来一条需求「多扇窗口时点一下没反应、只有一扇时点一下收 / 回来」：和「只收最前面」合成一个选单「有多扇窗口时」
  全部收起（默认）/ 只收最前面的 / 不收（`Prefs.dockPreviewClickMultiple`，替掉没发布过的 `dockPreviewClickFrontOnly`；「几扇」按屏上看得见的
  算）。用户又报「没获得焦点时要点两下」（Chrome 最小化后还占着前台，露在最上面的 Claude 第一下只切过去），拍板「第一下就收」：
  窗口露在最上面、没被别的 App 的窗口挡住也算在前面，等程序坞切过去再收；被挡住时第一下照系统先切过来。同时用户要「也做」：最小化
  收完、这个 App 不剩窗口时把前台交给屏上最上面那扇别的窗口（同 Windows 最小化后焦点落到下一扇），菜单栏和键盘跟着走。用户随后报「收起后双击只回来一扇」：双击的第二下把第一下还没动手的还原取消了，改成第二下接着第一下做（还原 → 还原
  全部，收起 → 收剩下的，第一下已经收完、程序坞又放回来的再收一次）。全局鼠标监听只听不吞，松开后 0.15 秒再动手；别的双击、按住、拖开、全屏、Kitty 自己照系统原样。0.11.0 隐藏时跳过了访达（当成会连桌面图标一起藏，没验过），用户报「访达点了不收、最小化可以」；
  2026-12-14 本机实测访达隐藏着时桌面那一层仍在屏上，改成两种方式都收访达。
  规矩在 mac-dock-preview §5¾，手测 HANDTEST「点图标收起前台 App」。

- 2026-12-09 停在程序坞右边**最小化的窗口那一格**上也弹（用户测 issue #75 时发现不弹、问是不是系统限制；拍板「只弹那一扇」，
  另两个选项是弹它所属 App 的全部窗口、不做——产品方向页推荐外圈插件只修不扩，这条算补缺口）。探针 `DockPreviewProbeTests/minimized()`
  （本机 27）：停上去程序坞照样报选中（同一条通知，子角色 `AXMinimizedWindowDockItem`）；那一格只有标题、位置、大小，没有 AXURL、
  没有子元素，标题是窗口服务器全表里的名字（Chrome 那格「New Tab」，辅助功能里是「New Tab - Google Chrome」）；最小化的窗口问桌面答
  「当前桌面」、不在屏上，私有接口截得到有内容的图。做法：全表里名字一样、不在屏上、在当前桌面的，几扇同名时按 App 列出来只留真最小化的
  （同日用户报微信不弹：全表里除了最小化的主窗口还有一扇同名「WeChat」、没上屏、辅助功能里没有的 280 × 380 小窗口，探针 `apps()`），
  剩唯一一扇才弹、只列它（点了还原并切过去，✕ 不还原直接关）；真最小化的同名几扇、没有屏幕录制授权（全表里没有名字）时不弹。规矩在 mac-dock-preview §2，
  手测 HANDTEST「停在最小化的窗口上也弹预览」。

- **切到别的桌面上的窗口跟过去**（2026-12-28，用户反馈「切换窗口在别的桌面的好像无法跳过去」，问是设置还是我们的问题；`switch-space-wip`）：
  **主要是我们的问题**。原来对别的桌面上的窗口只做「App 到前台 + 那扇当 key」，拿不到它的辅助功能对象就没让它排到最前，切不切桌面全靠系统的
  App 级行为：那个 App 在当前桌面也有窗口、或者本来就在前台时不切；一扇都没有时还要看系统设置 › 桌面与程序坞 › 调度中心「切换到某个应用程序时，
  会切换到包含该应用程序的打开窗口的空间」（偏好 `AppleSpacesSwitchOnActivate`，默认开）。读 27.3 的系统代码认出来的：窗口服务器在「前台 App 的
  窗口排到最前、而它不在当前桌面」时切桌面，不看这项设置；真正切的是程序坞，有人用终端命令关掉 `com.apple.dock` 的 `workspaces-auto-swoosh`
  时这一步没人做，谁都切不动。改法：`WindowFollow`，那扇当上 key 后让它排到最前、核对到没到屏上、没到再来一次；仍没到记一行日志（只有窗口编号和
  原因），能认出是上面哪一项就在岛上说一次。没用新的私有接口、不改系统设置。全屏（自己占一个桌面）、别的显示器上看不见的桌面、指定到某个桌面的 App
  是同一条路；「所有桌面」的窗口一直在屏上，不用跟；⌥ 松开时面板先收、它又是不激活的面板，不会把前台抢回去；换掉系统 ⌘Tab 时走的是同一个
  `commit`。触控板手势的「切换 App」照系统 ⌘Tab 只切 App，不变。手测 HANDTEST「切到别的桌面上的窗口」。
- **窗口切换器**（2026-12-14 用户「程序坞预览可以加一个直接显示缩略图的吗，类似于 AltTab……现在是切换到哪一个才展示哪一个的 preview」；
  拍板页 https://claude.ai/artifact/YEzdTa8RzyWqXvjLyveC7o「B」全部按推荐）：系统切换器按 App 选、画什么改不了，所以做 Kitty 自己的
  切换器（对标 AltTab，GPL 只借做法），归这一族、跟着它的功能开关。⌥Tab 在鼠标所在屏正中弹一块 `OverlayPanel`，所有 App 的普通窗口
  （连别的桌面、最小化、隐藏的）摆成缩略图，按最近用过排、选中第二张；按住修饰键连按 Tab 挑、松开就切；按一下马上松开 = 切回上一扇；
  ⌥` 只列前台 App 的；W 关、M 最小化、Esc 不切。列窗口：全表只读一次、各 App 的辅助功能照旧在主线程读，本机 7 个 App 冷启动第一遍
  160 ms、之后每遍 15–18 ms（`DockPreviewProbeTests/switcherList()`）；卡住的 App（一次超过 0.25 秒）30 秒内不列。卡片、排法复用程序坞
  预览；选中是中性选中高亮、跟键盘走。两个动作在菜单栏 / 启动器 / 主界面不列（ActionState.lists），清掉快捷键就是不用；另加「停在图标上
  时弹出」开关（默认开），只用切换器的人关掉它。第 3 批：可选「换掉系统的 ⌘Tab」（默认关；私有 `CGSSetSymbolicHotKeyEnabled` 关掉系统的
  ⌘Tab / ⇧⌘Tab、HotKeyCenter 多挂一个 ⌘Tab；退出、关掉功能时还回去，闪退后下次启动按 `Prefs.dockPreviewCmdTabTaken` 认出来还）。
  规矩在 mac-dock-preview §5⅞，手测 HANDTEST「窗口切换器」。
  **加强**（2026-12-15 用户「像 AltTab 那样可以有多种形式、可以调整大小，再丰富一下」，拍板页
  https://claude.ai/artifact/CH6mvPSgZDrQa9mTbeXpFz 全部按推荐，原定放 0.12.0，用户 2026-12-16「没放进来的都放进来」改为随 0.11.1；打开时一道白光是缩略图逐张淡入，修法进了 0.11.1）：
  第 1 批 = 设置 › 程序坞预览 › 切换窗口 ›「外观与窗口」子页（`Settings/WindowSwitcherPage.swift`，偏好在 `DockPreview/SwitcherOptions.swift`）：
  大小（自动 / 小 / 中 / 大）、显示在（鼠标所在 / 前台窗口所在 / 主屏幕）、松开修饰键后（切过去 / 保持开着）、排序（最近用过 / 按 App 分组）、
  列哪些（别的桌面、别的屏幕、最小化和隐藏的：列出来 / 排在最后（默认）/ 不列、没有窗口的 App）、不列的 App 名单；面板里加 Q 退出 App、
  H 隐藏 / 显示 App、F 进出全屏、1–9 直接切。第 2 批 = App 图标 / 标题列表两种样式（不截图、不要屏幕录制授权）、App 图标里同一 App
  合成一格（` / ↓ 挑它的窗口）、更多（缩略图下面写标题、角标、出现前等多久）、悬停全屏钮、滚轮翻排。第 3 批 = 预览所选窗口
  （`WindowPreviewOverlay`，默认关）、按 / 打字搜索（拼音同启动器）、缩略图样式下选中那张每 0.5 秒重截。第 4 批 = 启动器里
  搜窗口（结果多一组「窗口」，`LauncherItem.Kind.window`，↩ 切过去）。四批都在 `switcher-plus-wip`，待手测 HANDTEST「窗口切换器」18–31。
  **2026-12-22 用户「command+tab 切换的时候，别的软件都能显示，但 kitty tools 打开了页面反而没有」**（分支 `cmd-tab-wip`）：开着「换掉系统的
  ⌘Tab」时按出来的是我们的切换器，它不列本 App 自己的窗口。改成列（⌥Tab、⌥`、启动器搜窗口、停在自己的程序坞图标上同一处）；顺带把
  普通窗口的打开收成 `NSApp.bringForward` 一处、「开着没有」收成 `NSWindow.isOpenOrdinary` 一处（最小化的、⌘H 藏起来的也算）。浮层面板照旧不进。
  手测 HANDTEST「⌘Tab 里切回 Kitty Tools」。
  **2026-12-28 出来得更快**（0.12.1，收 https://github.com/YyAdnBug/kitty-tools/pull/119 ，用户「合进来再修」）：按 App 记着上次读到的窗口，
  拿窗口服务器的全表核对，没变就不再问辅助功能。量下来慢的根子是个别 App 不回话（开着没用的「系统设置」一次 32–1324 毫秒），和 App 个数
  关系不大，所以记着最管用。本机 27.3、隔几秒按一次，列窗口要多久：后台有一个慢吞吞回话的 App 时 426–441 → 12–16 毫秒，也不再因为慢被 30 秒不列；开着「系统设置」时中位 286 → 约 19 毫秒（评审时用同样做法的原型量的）；
  6 个 App 都回得快时 28 → 23 毫秒（大头是读全表 10–14 毫秒，省不掉）。PR 原来还有两半，合进来时去掉：给每个 App 常驻挂
  7 种辅助功能监听 + 后台提前读（只核对就一样快；监听挂不上会一直旧着，换一次桌面主线程最长停 28–311 毫秒、不开时 6–9，拖窗口时 CPU
  0.28% → 1.7%）；去掉截图前 80 毫秒的等待（截图约每 20 毫秒到一张，5 扇要 104–172 毫秒，会回到 12-15 报过的「白光从左扫到右」）。
  补上：没读全、和屏上对不上、有置顶窗口的不存（原来会少一扇一直少）。没做：一扇窗口的属性一次问完
  （`AXUIElementCopyMultipleAttributeValues`，不回话的照样等）、挪出主线程。日志每次一行：列出几格、多久、现读几个 App。
  规矩在 mac-dock-preview §5⅞「记着上次读到的窗口」，手测 HANDTEST「窗口切换器」33–36。
- **程序坞平时藏着时**（2026-12-25 用户「我是 dock 平时隐藏，在唤起和隐藏的过程中会有点问题」，截图：面板压在图标上；分支
  `dock-autohide-wip`）：滑出来的约 0.3 秒里辅助功能给的是走到一半的位置，「停多久再弹出」0.2 秒时正好读在半路，之后也不再摆。
  改成停够了再等程序坞停稳（`DockPreviewLayout.Settling`，滑完才弹；0.2 秒那一档第一次叫出时晚约 0.1 秒，0.4 秒几乎不变，程序坞不藏时
  一点不变），位置只算一处；顺带修了三件：鼠标顶在屏幕最边上时弹出 0.3 秒就收、程序坞滑走后面板还挂在空地上、鼠标已经走了还弹。
  鼠标挪进面板后程序坞自己收走是系统的样子，没拦（要拦得多一处事件拦截）。规矩在 mac-dock-preview §5「程序坞滑出、滑回」，
  手测 HANDTEST「程序坞预览：程序坞平时藏着」。
- **照别家的坑查一遍（2026-12-17 全局优化 C7 ①，没问题、没改代码）**：AltTab 点赞最多的那个 bug（安全输入开着时像 Tab 一直按着、松开修饰键
  关不掉）在我们这里不会有：它是靠事件拦截收 Tab 的按下 / 抬起和修饰键松开，安全输入开着时拦截收不到键盘事件、漏了松开。我们的窗口切换器不建拦截——
  打开靠 Carbon 热键（⌥Tab 的 Tab 不出字、⌘Tab 带 ⌘，安全输入开着时系统照样交出来，HotKey.yieldsToSecureInput 的实测），面板当 key 之后键是送到
  面板上的（本地监听，安全输入只挡全局监听和拦截、不挡送给 key 窗口的键）；修饰键松开另挂全局监听，安全输入开着时修饰键的变化照样收得到
  （HotKeyCenter.watchOption 2026-11-20 实测），面板出来后还现读一次 NSEvent.modifierFlags 补漏；也没有「Tab 按着」的状态（只认按下，连发的按下照
  系统 ⌘Tab 的样子往后挑）。真机看一眼：HANDTEST「全局优化插件手测」第 17 条。

### 刘海岛交互（0.7.0，2026-10-26 立项）

- 用户 2026-10-26：「灵动岛的通知非常鸡肋，又不能交互」。只改通知本身，不重启 10 月那套常驻刘海（2026-10-03 定了先不做，
  调研和拍板页在 `build/research/notch-*`）。拍板页 `build/research/island-interactive-2026-10-26/decisions.html`，10 项
  **全部按推荐**：A1 只改通知（改 Whisker S2 的「窗口不接鼠标」）；B1 悬停停住并展开成卡片；B2 平时露最主要的一个按钮；
  B3 点岛 = 打开类动作（撤销这类只能点按钮）；B4 × + 双指上滑；B5 悬停时新提示排队；B6 动过才算悬停 + 0.3 s 防误点；
  C1 按场景表加按钮；D1 提示历史先不做；D2 不加「只在出错时弹出」的开关。
- 对标、做法、两批提交、修了的崩溃、动画卡顿的几轮已归档到 `docs/archive/PLAN-batches-2026-10.md`（§10「刘海岛交互」）；规矩在 mac-whisker S2、mac-overlay-panel §1 §8「轻提示」，手测 `HANDTEST.md`「刘海岛交互手测」。
- **主动叫出来**（`c8595f5b`；同日用户试了测试包：「不能手动交互吗，现在只能被动交互」；问了三项都按推荐）：没有提示时点刘海（指针停在
  刘海上先鼓起一点），或者按全局快捷键「打开刘海岛」（默认不设键；没有刘海的屏只能用它），长出「那一张」：一排快捷动作 +
  本次启动以来最近 10 条提示（只留打开类的按钮）。`HotKeyAction.feature` 改成可选：「打开刘海岛」不属于任何功能、一直在，
  一节「刘海岛」排在最后（菜单栏、启动器、快捷键页、速查表都有）。不做：最近复制的几条（和 ⌥C 面板重复、隐私）、录屏计时
  这类常驻的「活动」、悬停就展开（划过刘海去点菜单栏会误开）。
- **给系统灵动岛让位**（2026-11-12，用户提醒「不是所有机型都有刘海，最新的 MacBook Pro 变成了挖孔」）：2026-10-28 发布的
  MacBook Pro（PROLED XDR 显示屏）开孔周围是系统自己的灵动岛。系统没有「这块屏有灵动岛」的接口，用 macOS 27 的
  `NSScreen.touchCapabilities` 含多点触控来认（目前只有这一款 Mac 是触屏；开发机 M3 Air 实测是空的），认出来就当没有刘海：
  提示是菜单栏下方的胶囊，不听点刘海 / 停留，晾衣绳不留缺口。没有真机：每块屏的几何写进日志（category `island`），
  拿到数再看胶囊要不要挪。扩展刘海岛的拍板页（H 组）里有后续：没刘海的屏把活动放菜单栏、macOS 27.3 起接系统的实时活动。
- **设置 › 刘海岛**（2026-11-12，外部 PR #17 SeyoZhou，收进来时改过）：那一张上六个快捷动作各自能关、能拖动排先后（右键和
  读屏有上移 / 下移），能不列最近的提示（提示照常弹、照常记）；都是默认值时和原来一样。偏好 `Prefs.islandActionOrder` /
  `islandActionsOff`（一行一个 rawValue，读时过 `HotKeyAction.islandOrder` / `islandOff`：不认识的丢掉、新动作补在最后）、
  `islandShowsHistory`，注册了默认值，跟着导出、同步；打开那一张时现读，不另接线。功能关着的动作在页里变灰、照旧记着选择。
  页在侧栏第一组、通用下面（不是功能）。PR 原来还有：岛的总开关（关掉连提示都不弹，和「岛是全 App 的轻提示，关不掉」
  冲突，读屏的播报、能停的进度、撤销都会跟着没了；挂着的提醒绕过它弹出来，岛却不接鼠标、点不掉）、「快捷动作」整组的开关（和六个开关重复）、
  运行中实时改开着的那一张，**都没收**；页名「灵动岛」改成「刘海岛」，关键词里拿掉了动作名（搜「录屏」会先停在这一页）。
- **岛的窗口掉出所有桌面**（issue #55，2026-11-26，0.10.3 用户报 P0：15.7.4、台前调度、6 个桌面，切过外接屏之后某些桌面上停在刘海上、
  点刘海都没反应）：报告人查到窗口服务器里岛的窗口只属于一个 Space（设着 `.canJoinAllSpaces`），`orderFrontRegardless` 只是在那个桌面里
  拿到前面。GitHub 上几个项目记过同样的事（有一家说退出全屏空间的那一刻窗口正被排下去就会这样），起因没有公开说法；重设
  collectionBehavior、排下去再排上来都救不回，只有新窗口能救；`isOnActiveSpace` 认不出（没排上去、排下去了也说 true，本机 27.0.1 探针）。
  岛的窗口整个进程只建一次、每次收起都排下去，坏了就一直坏到重启——issue #51「边框亮着、刘海上的卡没出来，重启就好」应该也是它（边框
  是到点新建的窗口）。改成自愈：排上去之后、换了桌面、屏幕变了时过 0.3 s 问窗口服务器的在屏列表，隔 0.3 s 两次都不在就换一扇新窗口
  （`Island.verifyOnScreen` / `rebuildWindow`，10 秒内只换一次，键盘在它上面时不换）；屏幕变了时没显示的窗口直接换新的（同 NotchDrop
  屏幕一变就重建）。没走的路：别家用私有 CGS 接口建一个最高层的 Space 把窗口放进去（要另拍板）；收起时不排下去、透明度 0 留着
  （要重新量常驻内存、点穿和截图）。没在屏上复现（要报告人那种切外接屏、台前调度）。手测 `HANDTEST.md`「岛的窗口掉出桌面」。

### 刘海岛扩展（2026-11-12 立项，2026-11-13 开工）

- 用户 2026-11-12：「有意扩展灵动岛的功能，Atoll 的功能就很好用」，又提醒「不是所有机型都有刘海，最新的 MacBook Pro 变成了挖孔」。
  对照 Atoll（GPL-3.0，只借功能、不抄代码）出拍板页 https://claude.ai/artifact/VxUnXHYQaEkqCzAjcKuReR （源文件在评估用的
  工作树 `macos/build/research/island-atoll-2026-11-12/decisions.html`），18 项 A–H，2026-11-13 用户「按推荐开始」。重新打开了
  10-03「常驻刘海先不做」和 10-26「不做录屏计时这类常驻的活动」两条。
- 推荐的范围：分三期。第 1 期 = 活动的框架（B1–B3）+ 我们自己的活动（C1 录屏 / 录音计时、C2 一小时以内的提醒倒数、
  C3 保持唤醒跟 issue #3 走、C4 挂满 3 秒的长任务缩进耳朵）+ 系统的一瞬提示（D1：电源、低电量、耳机连上、断网 / 恢复，
  新装默认关）+ 没有刘海屏时活动进菜单栏（H1：录屏的停止项改成通用的「活动」那一项）+ 两指下滑打开（G1）+
  「点刘海叫出那一张」开关（G2，代替 PR #17 没收的岛总开关）。第 1.5 批：macOS 27.3 起接系统的实时活动（H3，等正式版和
  Xcode 27.3）。第 2 期正在播放（E1：带一个 com.apple. 前缀的 helper，Music / Spotify 退回 AppleScript；E2 第一版只有封面、
  进度和控制）。第 3 期音量亮度（F1，先探针）。不做：锁屏小组件、系统读数（归 Kitty Clear）、剪贴板上岛、摄像头 / 麦克风
  在用、视差和空闲动画、终端 / AI 助手 / 大模型用量；以后再说：日历、文件暂存架、歌词频谱（文件暂存架 2026-12-19 做了，见「刘海岛的文件暂存」）。新东西（系统提示、正在播放、
  音量亮度）做成内置插件（插件页 2026-11-12 也是「全部按推荐」，还没开工）。
- 已做：H2 给系统灵动岛让位（632e5c4e，已进 macos）。在分支 `island-atoll-wip` 上：PR #17 重新合进来（27e12b25 + 7806b585）；
  第 1-1 批活动的框架（e4e7ecaa，`Shell/IslandActivity.swift`：`Island.Activity`、`setActivity` / `endActivity`、耳朵、点耳朵展开的
  卡片、那一张里的活动行）；第 1-2 批我们自己的活动：录屏 / 录音计时（C1，录音能暂停 / 继续）、一小时以内的一次性提醒倒数（C2，
  「提前结束」= 同「知道了」删掉不响、「推后 5 分钟」）、进行中提示挂满 3 秒缩进耳朵（C4）（40895f7e）。保持唤醒（C3）等 issue #3 的插件。
  第 1-3a 批（7e2344fb）：没有刘海屏时活动挂在菜单栏（H1，`Shell/IslandMenuItem.swift`，录制不另挂）、两指在刘海上往下滑打开（G1）、
  设置 › 刘海岛「点刘海叫出那一张」（G2，`Prefs.islandNotchClicks`，默认开）。第 1-3b 批系统的一瞬提示（D1）要加电源、
  音频设备、网络三样系统接口进 §2 白名单和 mac-native §3 的 C 接口名单。第 1-3b 批（ffa2b679）：`Shell/SystemNotices.swift`，设置 › 刘海岛「系统提示」
  四个开关（默认都关；拍板 A2 说新东西做成内置插件，插件页还没开工，先放在刘海岛页里，插件做出来再挪）。
  第 1 期剩下的：保持唤醒上岛（C3，等 issue #3 的插件）、真机手测（HANDTEST「刘海岛的活动」1–16）、发版时的更新日志和「新」标记。
  之后：第 1.5 批接系统的实时活动（H3，等 macOS 27.3 正式版和 Xcode 27.3）、第 2 期正在播放（先做第 0 批探针）、第 3 期音量亮度。
- **第 2 期正在播放**（2026-11-13 开工，分支 `now-playing-wip`，从 0.9.0 试合分支 `claude/release-0-9-0-3adad5` 切）：
  - 第 0 批探针（不进仓库，报告 `macos/build/research/now-playing-2026-11-13/report.md`）：macOS 27.0.1 上门槛还在；bundle id
    以 `com.apple.` 开头、本团队证书签的 XPC 服务读得到（XPC 服务认 Info.plist 的 bundle id），Music、Safari、Chrome 都读到了
    封面、歌名、进度、是哪个 App；27 上封面要另外向 `MRNowPlayingRequest` 要；通知 15–32 ms 内到、一次操作 1–9 条、稳定播放
    0 条；空闲 0 CPU、服务约 4 MB；不公证的包「仍要打开」后服务不另外弹框；perl 那条路也通但不用。
  - **归属（用户 2026-11-13 拍板）**：放在刘海岛插件里，设置 › 刘海岛 单独一组「正在播放」，开关默认关（`Prefs.islandNowPlaying`），
    不做单独插件；刘海岛卡片的说明加半句、「要什么授权」写明读不到 Music / Spotify 时要「自动化」（第 2-2 批）。
  - 第 2-1 批：XPC 服务 target（`KittyToolsNowPlaying/`：合并 100 ms 再读、和上一次不一样才推、替 App 发命令；**注册通知要传别的
    队列**，主线程上传 `.main` 会死锁）、App 这边 `Shell/NowPlaying.swift`（连服务、快照变成岛上的活动 `.media`：类别最低、在播时上
    耳朵、从在播变成暂停后耳朵上再留 30 秒、那一张里一直列着，不进菜单栏那一项）、`build-dmg.sh` 自检、mac-native §2 §3 §6；
    单测 `NowPlayingTests`（约定逐字一样、进度外推、上不上耳朵、收拾快照、先后）+ 按需的实机自检 `liveRoundTrip()`
    （`TEST_RUNNER_KITTY_LIVE_NOW_PLAYING=1`：测试宿主用 `MPNowPlayingInfoCenter` 不出声地挂成正在播放，经真的服务读回来、
    发「切换」收得到）。
  - 第 2-2 批：`Shell/IslandMedia.swift`——耳朵上的封面（没有封面放 App 图标）+ 跳动条（`CABasicAnimation`，本进程不逐帧算；
    只在在播且速率 > 0 时动，减弱动态效果时停在在播的静止样子）、点耳朵的播放卡片（封面点了切到那个 App：走
    `NSWorkspace.openApplication`，岛不激活本 App、后台的 `activate()` 系统可以不理；进度只在卡片开着时每秒推一次；
    不支持的上一首 / 下一首灰掉）、那一张里的一行；设置 › 刘海岛 最上面「正在播放」一组；刘海岛插件卡片的说明。
    快照在收的时候把时长 / 进度夹到 1000 万秒以内、速率夹到 100 以内，显示的时间再夹到 99:59:59——网页用 Media Session
    能报 1e20 这种时长，`Int(Double)` 越界会闪退（评审 1）。截图自检 island-wings-media（-paused）、island-media-card（-bare）、
    island-board-media。
  - 第 2-3 批：退路（`Shell/NowPlayingFallback.swift`）。拍板 E1 写的是「读不到时 Music / Spotify 退回 AppleScript」，做的时候
    改成先用它们状态一变就发的分布式通知（`com.apple.Music.playerInfo`、`com.spotify.client.PlaybackStateChanged`：歌名、
    艺人、专辑、在不在播、时长，Spotify 还有播到哪，**不要任何授权**），AppleScript 只用在两处：音乐的进度（只在已经允许过
    控制「音乐」时读，`Permissions.canAutomate` 不弹框地查）、服务整个不能用时的播放控制（osascript，授权框是用户点按钮才弹）。
    什么时候用退路：服务说取不到 MediaRemote、连不上服务（找不到、拉不起来），或者播放器说在播、服务 2 秒都报不出（服务又报得出来就换回去）；
    分布式通知要 `.deliverImmediately`（默认的在本 App 不在前台时被系统压着）；播放器崩了 / 强制退出不发「停了」，另听 App 退出；按钮能交给服务
    就交给服务（发命令不设门槛）。退路里没有封面（放 App 图标）。`NSAppleEventsUsageDescription` 补了一句。HANDTEST
    「刘海岛的正在播放」1–14（13、14 要挪走 Dev 版包里的服务模拟读不到）。
  - **进度条能拖**（2026-11-13，用户「音乐交互太简陋，不能控制进度条」；分支 `claude/island-polish-31f708`）：播放卡片的细条
    能拖、能点着跳（`IslandScrubber`）。命令照旧只经服务发：约定加 `seek(to:)` 和快照的 `canSeek`（服务查这个 App 支持的命令里
    有没有 24 = SeekToPlaybackPosition；直播、不支持的源细条照旧只读）；服务里是
    `MRMediaRemoteSendCommand(24, [kMRMediaRemoteOptionPlaybackPosition: 秒])`（macOS 27.0.1 实机自检：宿主的
    `changePlaybackPositionCommand` 收到同一个秒数）。拖的时候位置放在手势状态里（跟手、不被每秒的刷新拽走，路上不发命令），
    松手发一次；发完 `NowPlaying` 当场把岛上那一份改成跳到的位置（`Hold`：播放器报的位置还不在跳到的位置附近（差 1.5 秒
    以上）时顶着，报到了附近、换了歌或者过了 2 秒就撤——不闪回旧位置，播放器不理这条命令时也不一直骗人；「进度变了就撤」
    不行：一次操作来好几条通知，先到的可能是旧位置配新时间戳。退路里的那一份直接改，音乐跳了不发通知：走 AppleScript 的
    等脚本跑成了才改，音乐另外过 0.3 秒读一遍真的位置盖上去）。按暂停时也会闪回（2026-12-30 接外接屏时看到：0:48 → 0:21 → 0:49）：
    「停了」和「播到哪」是两样分开报的，后一样晚到时读到的还是在播时那一份——`NowPlaying.stopped` 认出进度没换过，就停在停下那一刻播到的地方，
    报了新的再照它的（网页视频两样只差 2 毫秒，不会碰上；实机自检 `liveRoundTrip` 里复现过、改完再过）。按住时 `Island.holdPointer(true)`：岛不按指针位置算进出
    （拖过头、拖出卡片时不收卡片、窗口照接鼠标），松手再算；松手没送到窗口时（拖着时锁屏）`track()` 照按键的实际状态放开。
    接鼠标的那一条按歌名认（拖到一半换歌，手势当场作废）；往前推和变粗两条动画各管各的属性。AppleScript 只对退路认识的
    两个播放器跑（脚本里拼的是常量）。
    服务整个不能用时音乐 / Spotify 走 AppleScript 的 `set player position`。读屏里是可调的元素（一步 5%、至少 5 秒）；岛不接
    键盘，没有键盘操作。单测 `NowPlayingTests.seeking` / `holdAfterSeek`、`NowPlayingFallbackTests.scripts`，实机自检
    `liveRoundTrip()` 加了跳转；截图自检 island-media-card-scrub；HANDTEST「正在播放的进度条能拖」1–12。

- **刘海岛完善（以 Alcove 为准，2026-11-13）**：用户「刘海岛的功能目前还太简陋了」「不只是歌曲的播放，还有其他功能，一起做」
  「我之前就用过 Alcove，特别喜欢它的交互和功能」。拍板页 https://claude.ai/artifact/NmcJTRhvVMgPLnscJgZQCE（源文件
  `macos/build/research/island-polish-2026-11-13/decisions.html`，16 项 A–E，分 5 批；**还没回复**）。不要授权、不碰红线的
  （第 1–3 批）不等回复直接做，页上改了哪项撤哪项；日历（D3，新授权）和音量亮度提示（D2：事件拦截的第二个使用者 + 私有
  亮度接口，先探针、要用户在场）等点头。依据：10 月的 Alcove 全貌（`kitty-tools-macos` 检出的
  `macos/build/research/notch-alcove-product.md`：功能表、交互模型、手势、官网演示的弹簧）+ 这次补查的各家做法和坑
  （随机 / 循环状态不同步是通病；收藏各家都走 AppleScript，所以推荐以后；按 App 调音量、真波形要系统音频录制授权；
  macOS 26 起冻住系统提示进程的老办法不管用）。分支 `claude/island-polish-31f708`，不 push、不并。
  - 第 0 批：进度条能拖（上面那条，1122d4d1）。
  - 第 1 批：
    - A1 取色：`ArtworkTint`（`Shell/IslandMedia.swift`）——封面画成 24 × 24，按色相分 12 桶、按鲜艳程度加权，最重的一桶取
      平均，饱和度夹到 0.5…0.8、亮度至少 0.9；太灰是 nil（用强调色）。换封面时在 `NowPlaying.render` 里算一次，随
      `Island.Media.tint` 给跳动条和进度条。
    - A3 双指左右滑切歌：`IslandHost.scrollWheel` 另记横向的位移，够 `Island.slideDistance`（36 pt）且比竖向多才算
      （`Island.sideways`），一次手势只触发一次；`Island.swipeTrack`：正在播放露在耳朵上、它的卡片开着、那一张开着时发
      下一首 / 上一首（手指往左是下一首），不支持的方向不动；封面上闪一下箭头（`IslandSkipArrow`，看 `Island.skip` 的次数）。
    - A4 耳朵上播放 / 暂停：正在播放的右耳整块是按钮，指针在岛上（`isPeeking`）时跳动条换成播放 / 暂停符号，点了直接
      切换；左耳和刘海照旧。
    - B4 ±15 秒：上一首 / 下一首都不支持、又能跳的源（`IslandTransport.usesJumps`），两个按钮换成后退 / 前进 15 秒
      （就是 `media.seek(此刻 ± 15)`）。
    - D1 保持唤醒挂上刘海（11-12 拍板 C3）：手动开的那一段是活动 `.awake`（`KeepAwake.activity`：左耳杯子、右耳倒数、
      无限期不写数、卡片上「停止」），每次重新算完跟一次（`syncIsland`）；定时那一段不上。
    （第 1 批到此，c6af22d6；下面「已知的取舍」和单测也是第 1 批的。）
    已知的取舍（评审提的，等手测反馈）：保持唤醒比正在播放要紧（11-12 拍板 B2 的先后），开着无限期时耳朵一直是杯子，
    耳朵上切歌、播放 / 暂停用不了（卡片、那一张里照常）；在右耳点了暂停，30 秒后耳朵收走，接着放要点刘海开那一张；
    右耳误点的后果从「展开卡片」变成「音乐停了」。蓝到紫的主色本身暗，饱和度压到 0.55、亮度提满。
    单测 `NowPlayingTests.artworkTint` / `jumpsReplaceMissingSkips` / `swipeSkipsTrack`、`KeepAwakeTests.islandActivity` /
    `islandFollowsSession`；
    截图自检 island-wings-media-peek、island-media-card-jumps（原来的几张现在跟封面取色）；HANDTEST「刘海岛完善第 1 批」1–14。
  - 第 2 批（岛的节奏；三个新开关都默认开：`Prefs.islandTrackPeek` / `islandHoverExpands` / `islandHaptics`，设置 › 刘海岛）：
    - A2 换歌的一瞥：`Island.glance`——活动有新情况时从耳朵垂下一行（封面 + 歌名 + 艺人，约 2 秒，同普通提示那一行的画法），
      不进最近的提示、不播报、菜单栏图标不动；只在它露在耳朵上、岛上没别的东西、指针不在岛上时出；指针移上去、点它
      都展开成它的卡片。`NowPlaying.changedTrack`：原来有一首、现在在播、歌名或艺人变了才算。
    - C1 停在耳朵上 0.3 秒自动展开最要紧的活动（`armHoverExpand`，`track()` 里排）：只在有活动露着、指针在耳朵上时——
      刘海正中照旧只鼓起、点了开那一张（评审：不然放着歌时那一张只剩快捷键开得了）；正在播放的右耳是播放 / 暂停钮，
      停在它上面也不展开（`Island.hoverExpands(pointerX:shape:onMedia:)`）。展开后当场 `hover(true)`：指针就停在那儿、
      没有鼠标移动来报，不然窗口不接鼠标、卡片 2 秒自己收。到点时在框选（`isSuppressed`）不展开。
      一瞥只在指针在刘海屏上时出（提示跟指针所在的屏走，跟过去就成了外接屏上冒胶囊）；出着时再换歌、封面晚到原地换。
    - C2 点耳朵、点刘海时整座岛缩到 0.96 再弹回（`Press`，看 `Island.presses`；不接手势，只在点击生效的地方加一）。
    - A5 触感：`Island.haptic`（`NSHapticFeedbackManager`，公开接口）——滑动切歌、展开活动的卡片、进度条拖到头 / 尾
      （`IslandScrubber.hitEnd`）；摆出来的岛不给。
    - B5 长歌名滚动：`IslandMarquee`（播放卡片的歌名、艺人）——放不下时停 1.5 秒、每秒 30 pt 滚到尾、停、滚回，往返；
      SwiftUI 的动画，只在卡片开着时有（指针停在卡片上时会一直滚，开销等手测 12 量）；减弱动态效果、放得下时是普通的一行。
    单测 `NowPlayingTests.glanceOnTrackChange` / `hoverExpandAndFeel`；截图自检 island-media-glance、settings-island*；
    HANDTEST「刘海岛完善第 2 批」1–12。悬停展开、点击缩一下、触感、滚动都没法屏外验，靠手测。（第 2 批 e8cc2910。）
  - 第 3 批：
    - B1 随机 / 循环：约定加 `setShuffle` / `setRepeat` 和快照的 `shuffle` / `repeatMode`（nil = 这个 App 此刻不支持；
      MediaRemote 的数：随机 1 关 / 2 按专辑 / 3 按歌曲，循环 1 关 / 2 单曲 / 3 列表）。服务里读：这个 App 支持的命令里
      26 / 25 开着时，`MRMediaRemoteCommandInfoCopyOptions` 的 `kMRMediaRemoteCommandInfoShuffleMode` / `RepeatMode`；
      发：`MRMediaRemoteSetShuffleMode` / `SetRepeatMode`；**换档不动播放信息、只动「支持的命令」**，所以另开
      `MRMediaRemoteSetWantsSupportedCommandsChangedNotifications(true)` 听 `kMRMediaRemoteSupportedCommandsDidChangeNotification`
      （各家「按了图标不变」的通病就在这）。按了不自己变，等播放器报回来。macOS 27.0.1 实机自检（假播放器）：读到 1 / 1，
      发 3 宿主收到 `MPShuffleType.items` / `MPRepeatType.all`，宿主改档后读回 3。**真播放器（音乐、Spotify）没验**，等手测。
      卡片按钮行两头各一个小符号（`IslandTransport(modes: true)`），开着的染封面色；那一张里的一行不加。
    - B3 输出音量：`Shell/OutputVolume.swift`（公开的 CoreAudio：默认输出设备的「虚拟主音量」读写、按连接方式给图标；
      不挂监听）。卡片右上角一个设备图标，点了进度那一行换成 `IslandVolume`（和进度条共用 `IslandTrack`），拖着就改，
      开着时每秒读一次跟上音量键，再点一下图标或者卡片收起才换回进度（不自己到点换回：那一行在指针底下换成进度条，
      下一下点击就成了误跳进度）；调不了音量的设备不出图标。摆出来的岛不读本机的设备。这个进程第一次碰 CoreAudio 要
      50–60 ms，打开「正在播放」时先读一次，不卡在卡片出场里。
      评审后补的：快照的 `shuffle` / `repeatMode` 在 `NowPlaying.decode` 里只认 1…3；换档后服务过 0.3 秒补读一遍（播放器
      不发通知时按钮也跟得上）；实机自检量了服务稳定后 2 秒的 CPU 时间（「读支持的命令」不会自己触发通知空转）。
    单测 `NowPlayingTests.modesAndOutput`、实机自检 `liveRoundTrip()` 加了随机 / 循环；截图自检 island-media-card-modes、
    island-media-card-volume；HANDTEST「刘海岛完善第 3 批」1–11。（第 3 批 f441f713 + 评审后的补丁。）
  - 第 4 批 D3 日历「下一个日程」（2026-11-14）：`Shell/NextEvent.swift`——EventKit 读之后 24 小时的日程，挑还没开始的里面
    最早的（全天、拒绝、取消的不算），开始前 10 分钟挂成活动（新的一档 `.event`：比保持唤醒、提醒的倒数要紧——它们一挂
    几个小时，会议马上就到——让给录制和长任务；左耳日历、右耳倒数到开始），开始那一刻
    收掉（第七轮体检 U3 起：开始后再挂 5 分钟（先结束的挂到结束）、标题写「已开始：…」、右耳往上数，下一个到了该倒数时先让给它；
    提前量 1 / 5 / 10 / 15 分钟可选，`Prefs.islandNextEventLead`，注册默认值 10、跟着导出和同步，导入时夹到最近的一档；开始时响一声按
    「编号@开始时刻」记，每天重复的日程第二天照响）；卡片上「加入会议」（日程的网址、地点、备注里有 https 的、主机是认得的那几家会议服务时）和「打开日历」。
    不轮询：听 `EKEventStoreChanged`（同步日历时一连来很多条，合并 0.4 秒再读）、醒来、改时间 / 时区，另一个等到下一次
    要变的 Task（最远 6 小时再看一遍）。归刘海岛插件，设置 › 刘海岛「日程」一节，`Prefs.islandNextEvent` 没存过 = 关、
    **不注册默认值**（跟着这台 Mac 的授权：不导出、不同步）。
    **授权只在设置里打开开关的那一刻问**（`NextEvent.requestAccess`，给了才把偏好打开；回调写 `@Sendable`：它在 EventKit
    自己的队列上来，继承主线程隔离会闪退）；`apply()` 只查不弹，没授权就什么都不做；本 App 回到前台、问完授权时重查
    （从系统设置里打开授权回来就跟上）。会议链接一律换成 https 再开。新增 Info.plist 的 `NSCalendarsFullAccessUsageDescription` 和权利
    `com.apple.security.personal-information.calendars`（强化运行时下缺它系统静默拒绝）。日程内容不进日志、不进最近的提示。
    单测 `NextEventTests`（只测纯函数，不碰 EventKit）；截图自检 island-wings-event、island-event-card、settings-island*；
    HANDTEST「刘海岛完善第 4 批」1–12。没做：进行中的日程、月历和当天列表（拍板：以后）。
  - 第 5 批 D2 音量和亮度提示（2026-11-14）：
    - **探针**（不进仓库，`macos/build/research/island-polish-2026-11-13/hud-probe/README.md`；测试宿主里跑、用户在场按键）：
      macOS 27.0.1 上会话层和硬件层的事件拦截都看得见实体的音量 / 亮度键（`NX_SYSDEFINED` 子类型 8，`data1` 高 16 位是键
      0 / 1 / 2 / 3 / 7，`0xA00` 按下、`0xB00` 抬起、最低位连发）；会话层吞掉后**系统自己的提示不出现**（用户看着屏幕确认）；
      按住 0.25 秒后约每 33 ms 连发一条；拦截放在单独的线程上 30 秒没被系统停过；CoreAudio 调音量、私有的
      `DisplayServicesSetBrightness` 调亮度都管用。
    - 实现：`Shell/MediaKeys.swift`——**全仓库第二处事件拦截**（规矩改在 mac-overlay-panel §11、mac-native §3）：只收系统
      定义事件、只吞音量 ±、静音、亮度 ± 五个键；拦截在单独的线程上，音量（`OutputVolume`）和亮度
      （`Shell/DisplayBrightness.swift`，私有 DisplayServices）就在那条线程上改，主线程卡住时键照样管用；按着 ⌥ ⇧ ⌃ ⌘ 任一个（⌘ 是 2026-12-25 补的）、锁屏着、
      设备调不了、写不进去（写完读回来没动）时交回系统；按下和抬起成对（连发、抬起跟第一下走）；连发时两格之间至少
      60 ms（全程约 1 秒）；一格 1/16、先吸到格上；亮度只管内建屏；醒来、回到前台时整条重建。岛上 `Island.showLevel` →
      `IslandLevelRow`（符号 · 细条 · 百分比，原地换数，1.2 秒收回，不播报、不进最近的提示；第 6 批起刘海屏上改成挂在刘海两边）。归刘海岛插件，设置 › 刘海岛
      「音量和亮度」，`Prefs.islandKeyLevels` 没存过 = 关、不注册默认值（不导出、不同步）；要「辅助功能」授权（只查不弹，回到前台重查）。
    - 单测 `MediaKeysTests`（解按键、走一格、哪些时候接、岛上那一行）+ 按需的实机自检 `liveSwallowsVolumeKey()`
      （`TEST_RUNNER_KITTY_LIVE_MEDIA_KEYS=1`：发**合成**的音量键，被吞掉、只走我们自己的一格、岛上有那一行，音量测完恢复；
      **只发会被吞掉的键**——发过一个带 ⌥ 的，系统真的打开了系统设置）；截图自检 island-level-*、settings-island*；
      HANDTEST「刘海岛完善第 5 批」1–14。没做：调音量的提示音、到头再按的回弹、耳机柄 / 系统设置里调音量时也显示、
      外接显示器的亮度、键盘背光。
  - **2026-11-14 晚用户改定：刘海岛完善第 1–17 批全部进 0.9.0**（「合并到 0.9.0 的分支里面去……准备发布 0.9.0 了」；`claude/island-polish-31f708` 以合并提交并进 `claude/release-0-9-0-3adad5`，没有冲突，0.9.0 的更新日志补了音量 / 亮度键、下一个日程、同一张卡片和动画三条，改了设置、系统提示、正在播放三条）。下面这一条是当天早些时候定的，已被它取代。
  - **2026-11-14 用户「全部按推荐」**：E1 只有进度条能拖（1122d4d1）进 0.9.0，其余进下一版；B2 收藏以后；D3 日历做
    「下一个日程」（第 4 批）；D2 音量亮度提示先探针、要用户在场（第 5 批）。
  - 第 6 批 照 Alcove 的截图对样子（2026-11-14；用户装了 Alcove 1.7.9、关掉我们的岛、发来它的截图：「icon 没那么精细」
    「非常喜欢它的动画和交互」）。只看、量尺寸，图标用系统符号、不拿它的素材。静态的三处：
    - 播放卡片重排（`IslandMediaCard`，宽 340 → 360）：封面 48 → 52、歌名 14 / 艺人 12；进度条 4 → 5 pt（悬停 7）、右边的
      时间从总长换成还剩多久（「-0:55」）；播放控制一行放大（播放 / 暂停 26、上下首 21，原来 18 / 15），随机 / 循环 14 pt
      靠卡片两头、开着时底下一个小圆点；去掉 ×（指针离开、上滑、点卡片外面都收——`Island.click` 里活动的卡片开着时点外面 = 收，读屏有「退出」动作），右上角换成跳动条，输出设备的图标从圆底
      小按钮换成跳动条左边的一个裸符号；播放 ↔ 暂停、循环 ↔ 单曲循环用符号的原地替换。
    - 跳动条（`IslandBars`）：4 根从底边往上长的均衡器 → 5 根细条以中线为轴对称的波形。
    - 音量 / 亮度的提示：刘海屏上不再往下掉一行，改成只在刘海两边各伸出 84 pt（`IslandLevelWings`，
      `Island.isShowingLevel`）：左边符号 + 「音量」/「亮度」/「静音」，右边一根细条，不写百分比（读屏里有）；符号用可变值，
      喇叭的波纹跟着格数亮（太阳的符号没有可变的层）。没有刘海的屏上还是一行（带百分比）。提示上没有能点的东西：不算
      悬停、窗口不接鼠标；收回的那一拍形体还按提示的样子算（`Island.levelShaped`，评审抓到：不然按上一份内容的大小
      往下鼓出一块空的再缩回）。
    - 没做（Alcove 有、等看了它的动画再定）：展开时四周的渐进模糊、对比描边、月历卡片、封面翻转、电量 / 耳机 / 专注
      模式的提示、锁屏上的小组件；它包里只有少数几个自己画的矢量符号（循环的上下两半、锁、链接、Spotify），其余是系统符号。
    - 截图自检 island-media-card*、island-wings-media*、island-level-*；HANDTEST「刘海岛完善第 6 批」。
  - 第 7 批 一个刘海只有一张面（2026-11-14，用户试了第 6 批的包：「悬浮一会儿才出现音乐的整个播放，但是点击的话就会出现
    音乐播放和通知历史」「通知历史还有保留的必要吗」；给了方案，用户「照这个改」）。
    - 业界：苹果的灵动岛（轻点进 App、长按展开，多个活动一个占主位）、Alcove（悬停或下滑展开，再下滑 / 中键轮换活动）、
      boring.notch / Atoll / NotchNook（悬停或点展开同一张面，别的东西是里面的标签页）——没有一家「悬停出 A、点出 B」，
      也没有一家在刘海里列提示历史。
    - 改法：`Island.openTop`——有活动时点刘海、双指往下滑开的是最要紧那个活动的卡片（同点耳朵、悬停），没有活动才是
      那一张；`Island.rotate`——卡片开着时再往下滑 / 再点一下刘海轮到下一个活动（从要紧到不要紧），轮完是那一张，
      那一张上往下滑回到第一个活动（点刘海照旧是收起那一张）；点在刘海上该做什么是纯函数 `Island.notchClick`。
      悬停展开从「只认两只耳朵」改成刘海正中也算（正在播放的右耳照旧除外）。**那一张不再列正在进行的活动**（原 B3：
      小播放器、录制计时那几行，`ActivityRow` / `IslandMediaRow` 删了）。快捷键「打开刘海岛」照旧直接开那一张。
    - 通知历史默认不列：`Prefs.islandShowsHistory` 的默认值 true → false（设置 › 刘海岛「列出最近的提示」留着；0.9.0
      发布时是默认列，没拨过这个开关的人升上来就不列了——提示照常弹、照常记着，打开开关就有）。
    - 设置文案：「点刘海叫出那一张」→「点刘海打开」，「停在刘海两边自动展开」→「停在刘海上自动展开」（偏好键不变）。
    - 评审后补的：刚换过面的 0.8 秒里不轮（`Island.turnGuard`：停满 0.3 秒卡片自己展开了、那一下点击 / 下滑才到，
      不然 0.3 秒内点是卡片、0.3 秒后点成了那一张）；那一张由鼠标 / 触控板打开后当指针在岛上（不动指针接着往下滑也收得到）；
      双击的第二下在卡片开着时吞掉（不落到卡片上当成点它的打开类按钮）；点耳朵展开同样当指针在岛上；不列最近的提示时
      开那一张不丢排着的提示（收起后照出）；那一张开着时左右滑不再切歌（上面没有播放那一行了）。没有刘海的屏上，
      从菜单栏那一项展开的卡片上往下滑现在也轮。
    - 单测 `IslandActivityTests.openingAndRotating`、`NowPlayingTests.hoverExpandAndFeel` / `swipeSkipsTrack`；截图自检去掉
      island-board-activities / island-board-media；HANDTEST「刘海岛完善第 7 批」。
  - 第 8 批 照 Alcove 的逐帧实录对动画（2026-11-14）。
    - **实录**（不进仓库，`macos/build/research/island-polish-2026-11-13/alcove/README.md`）：用户在场操作 Alcove 90 秒，测试宿主
      把屏幕顶上正中一条录成 60 fps 的视频，离线逐帧量黑色形体的宽高。量到的：展开约 250 ms 到顶、冲过头约 7%、480 ms 落定
      （折成 spring 0.38 / 0.35；我们 0.42 / 0.22 是 336 ms 到顶、过冲约 2%）；收起一开始就动、400 ms 走完、不过冲，内容边模糊
      边退（我们是内容先淡出、等 0.2 s 形体才缩）；内容进出一律模糊 + 缩放；滑动切歌时岛往一侧伸 24 pt、里面出箭头、弹回，
      随后封面翻面；换不同种类的内容时形体先缩回刘海再长出来（耳朵 → 音量提示共约 0.9 s）；展开的卡片四周一圈渐进模糊。
      鼓起（每侧 +8.5、往下 +6）、耳朵宽（37）和我们基本一样。
    - 给了五项推荐，用户「全部按推荐」：① 展开成卡片 / 那一张的弹簧换成 `Island.bloom` = spring(0.38, 0.35)，只给岛的大面
      （Whisker「bounce ≤ 0.25」写明的例外；一行的提示、耳朵出现照旧 `island`）；② 收起改成内容和形体一起走，内容用
      模糊退场（形体只晚 30 ms）——10 月试过同时走、用户嫌不如两拍，那次内容是纯淡出；③ 耳朵上的内容、音量提示也用
      模糊进出（`melt`）；④ 滑动切歌时岛往一侧伸 24 pt（下一首往右、上一首往左；减弱动态效果时不伸；`Island.stretch` → `IslandGeometry.shift`，形体多一个可动画的
      横向偏移）、伸出的那一截里出箭头，换封面时翻面（`IslandMediaArt`）；⑤ 音量提示**不**照搬「先缩回刘海」（0.9 s，
      按键要跟手），只换内容的进出。**没做**：渐进模糊（要私有的可变模糊或者另垫一层模糊窗口，单独一批先量开销）、
      展开前微微缩一下的预备动作（2026-12-08 做了，见第 12 批末尾）。
    - 掉帧探针 `IslandFrameProbeTests.measure()` 改后跑过一遍（屏上，Alcove 开着不影响主线程的拍子）：出现、悬停展开、收起、
      开 / 收那一张、进行中换成结果、收起结果，合计掉 1 帧、最长一拍 33.3 ms。`recording()`（逐帧量形体）没跑：Alcove 的窗口
      盖在刘海上，量不准，等用户退出 Alcove 后再跑。评审后补的：指针在卡片上按音量键时形体不走 bloom、翻面被打断不闪
      中间那张、窗口底下多留 14 pt 给过冲时的阴影。
    - 单测 `NowPlayingTests.swipeSkipsTrack`（伸缩、翻面的判断）；截图自检 island-wings-media-skip；HANDTEST「刘海岛完善第 8 批」。
  - 第 9 批 自查后补的三处（2026-11-14，用户「再检查一下还有没有没做到位的」；把刘海岛全部状态的截图过了一遍、对着 Alcove 的
    截图和实录逐项核）：
    - **换歌的一瞥**照实录改：耳朵上的封面和波形不动，下面只垂一行居中的「♪ 歌名 · 艺人」（`IslandView.glanceRow`，
      `Island.isGlance`；形体和耳朵一样宽）。原来整条换成带缩略图的一行，耳朵跟着没了，封面还被画成 26 × 18 的长方形。
    - 暂停时耳朵上的封面暗一半（Alcove 同）。
    - **正在播放服务断开后自己退出**（`KittyToolsNowPlaying/main.swift` 的 `detach` 里 `exit(0)`）：录 Alcove 时看到正式版里
      刘海岛插件关着、服务却还挂着（launchd 不收，0% CPU、15 MB、挂了近 4 小时）。
    - **收起时闪出一条普通样式的行**（用户报：「音乐回收后会出现短暂的别的东西，应该是主题色」；上午的包和新包都有）。
      探针（不进仓库，`macos/build/research/island-polish-2026-11-13/collapse/`：测试宿主里真的岛挂一个蓝色封面的假播放器，
      展开 → 自己收起 → 一瞥 → 再开 → dismiss，录成 60 fps 视频，离线数粉色像素）抓到：收起的头 5 帧里卡片上叠着
      「强调色圆底的音符 + 歌名 + 歌手」。原因：`dismiss()` 先单独把 `expandedActivity` 清掉、再 `withAnimation` 清 `content`，
      SwiftUI 按事务排了两遍——第一遍是「内容还在、已经不是活动的卡片」，按普通提示不带动画地插进一行，第二遍带着动画退场。
      改法：决定画哪一种内容的那几样（`expandedActivity`、`level`、`glancing`、`isExpanded`、`actions`）一律和 `content` 在
      同一个事务里改（`apply` 的 settle、`dismiss`、`openBoard`；`endActivity` 先收再拿走活动；`expand` 先认定再换内容；
      `showLevel` 把 level 交给 `apply`）。同一类还会闪的几处一并没了：卡片开着时来提示、按音量键、轮到那一张、播放器退出。
      修后重录：粉色像素 0 帧。顺带量到我们自己的形体：展开 284×37 → 362×190 约 400 ms、冲到 365×196（约 4%，比按参数算的
      7% 小——内容量好尺寸后形体的目标变了一次）；收起约 480 ms、不过冲；一瞥出 250 ms、收 250 ms。
    - 核过、决定不动的：系统提示（电源、耳机、网络）还是往下掉的一行——字多（「已连上 AirPods Pro」），放不进刘海两边；
      耳朵上的读数（「0:42」）离右边只有 3 pt、封面离左边 8 pt，是耳朵只有 36 宽的结果（拍板 B1）；音量提示每侧 84
      （Alcove 108）、播放卡片 360 宽（Alcove 384）。
    - 还没做的（都要单独一批）：展开时卡片四周的渐进模糊；专注模式的提示；锁屏上的小组件（月历见第 10 批）。
  - 第 10 批 那一张上的月历（2026-11-14，用户「把没做的也做了」；四样里只有它用公开接口就能做）。
    - 放在哪：Alcove 是空闲时停在刘海上出月历；我们空闲时点刘海 / 往下滑开的是快捷动作那一张，月历就放在它下面
      （一张面，不另加一页、不另加手势）。`Shell/IslandCalendar.swift`：`MonthGrid`（纯函数：一周一行、从系统设的那天起、
      头尾补满整周）+ `IslandCalendar`（左边星期、几号、今天的日程，右边月份和日期网格；点它打开「日历」）。
    - 今天的日程：`NextEvent.agenda()`（EventKit 仍只在那个文件里；只在已经有「日历」授权时读、从不弹框，没授权是 nil，
      月历照画、左边只有日期）→ `Island.agendaProvider`，那一张打开时读一次；排法是纯函数 `NextEvent.today`（全天的在前、
      结束了的和拒绝的不列、最多 3 条另记还有几条）。
    - 设置 › 刘海岛「日程」多一个「点刘海打开时显示月历」，`Prefs.islandCalendar` 默认关（日期网格不要授权，这个键照常
      导出、同步；同刘海岛别的新东西一样默认关）。同时列最近的提示时列表只列 5 条（窗口一次定高）。
    - 单测 `NextEventTests.monthGrid` / `todaysAgenda`；截图自检 island-board-calendar*、settings-island；HANDTEST「第 10 批」。
  - 第 11 批 展开时四周的渐进模糊（2026-11-14；用户同意用非公开接口：「照这个来」——模糊做、专注模式只做开 / 关、
    锁屏上显示不做）。
    - 探针（不进仓库，`macos/build/research/island-polish-2026-11-13/blur/`，测试宿主里屏上跑）：macOS 27.0.1 上 `CAFilter`
      的 variableBlur 还在；`NSVisualEffectView`（behindWindow）里有一层 `CABackdropLayer`，滤镜是
      sdrNormalize + gaussianBlur + colorSaturate，把它换成 variableBlur + 蒙版图就是渐进模糊，系统不会自己换回去，换一次约
      15 ms。**坑**：那一层的 `scale` 是 0.125（只按 1/8 的分辨率取背景），不调回 1 的话蒙版说「不糊」的地方也是糊的、
      外沿是一道硬边（试过换渐变的指数、开 `inputDither` 都没用）；蒙版用阴影晕开也会在外沿留尾巴，改成沿形体的边
      从粗到细一圈圈描、到 spread 正好是 0。
    - 实现 `Shell/IslandBackdrop.swift`：岛的窗口里、SwiftUI 宿主下面垫一层；`Island.syncBackdrop`（形体的目标位置变了、
      收起、设置变了时调）在展开成大面时照形体的目标位置出一圈（半径 12、晕开 36），别的时候收掉；蒙版按目标大小画
      一次、不逐帧跟弹簧——形体长到位（0.18 s）之后才出，形体一收就先收。只盖形体外面那一圈，藏着时不占窗口服务器。
      设置 › 刘海岛「展开时模糊四周」，`Prefs.islandBlur` 默认开；系统「降低透明度」时不出。规矩登记在 mac-native §3。
    - 屏上验证：条纹背景上重录展开 / 收起（collapse 探针加 `KITTY_COLLAPSE_STRIPES`），展开途中没有悬空的模糊、落定后一圈
      渐变、收起时先消失；强调色像素仍是 0 帧。**没量**：窗口服务器那边的开销（按原分辨率取背景；展开时背后放视频
      要是掉帧就把 scale 降到 0.5）。
    - 评审后修的：收起后那层毛玻璃其实没藏（排着出的、收尾的原来合用一个任务，连着两次 hide 第二次把收尾的取消了——
      背景层一直挂着占窗口服务器），拆成两个任务；形体大小碰巧没变时没人调（没有刘海的屏上第二次开同一张起没有
      模糊），`IslandView` 另看着 `Island.wantsBackdrop`；没有刘海的屏上那一圈在顶上被窗口上沿硬切，蒙版顶上 16 pt
      往上渐隐；`isAvailable` 多查一步系统的滤镜种类里有没有 variableBlur（`filterWithType:` 给不认识的名字也返回空滤镜）；
      蒙版按 1x 画（2–3 ms，2x 要 6–10 ms）。
    - 掉帧探针 `IslandFrameProbeTests.measure()`：加模糊之前合计掉 1 帧、之后 2 帧，最长一拍都是 33.3 ms。
    - 单测 `IslandActivityTests.backdropMask`；HANDTEST「刘海岛完善第 11 批」。
  - 第 12 批 用户装上后对着 Alcove 指出的两处（2026-11-14）。
    - 「模糊效果和 Alcove 不太一样」：在同样的深色文字背景上录了我们的，对着它的实录看——我们是半径 12、晕开 36、
      二次曲线，又压着一层阴影：离卡片 25 pt 以内的字一下子被抹成一团暗的；它是字渐渐变软、只有紧贴卡片的才糊成一片，
      没有阴影。改成半径 7、晕开 56、三次曲线，有模糊时不要阴影（`Island.blursNow`）。
    - 「音量 / 亮度展开的动画不一致」：它的实录是耳朵先退、岛缩回刘海（约 0.3 s）再往两边长开（约 0.4 s，不过冲），
      音量换亮度、收回耳朵同样先缩一下；形体 425 × 43。第 8 批时我有意没照搬（嫌按键跟手慢），用户要一致：加
      `Island.pinched`（形体捏到刘海每侧只多 8、里面不画东西）——`showLevel` 从耳朵过来或换了种类时先捏 0.24 s 再
      `presentLevel`（捏的时候又按键就换成最新的那个），`dismiss` 回耳朵时先捏再放开；曲线 smooth 0.24 / 0.4；
      `levelWing` 84 → 108、高出刘海 5、细条 68。岛上空着时直接长开，开着卡片 / 提示时当场顶掉，减弱动态效果不捏。
      逐帧量过：耳朵 284 → 229（233 ms）→ 428 × 42（共 750 ms）；音量换亮度 428 → 232 → 428（833 ms）；收回 428 → 231
      → 284（767 ms）。Alcove：306 → 228 → 425 × 43（900 ms）、425 → 268 → 425（784 ms）、425 → 228 → 305（833 ms）。
    - 用户「不会还有其他不匹配的吧，我没有测试」：把 Alcove 实录里的每种状态和我们同样方式录的逐项对了一遍数。
      **又找到一处：形体的圆角**（同一种量法：它的卡片底角约 32、顶上两侧的弧高 15 往外 18；我们 15 / 6 / 6）——大面的
      底角 24 → 44、顶上的弧 10 → 24（`Island.largeCorner` / `largeEar`），一行的提示 22 → 24 / 10 → 12，耳朵、音量提示
      顶上的弧 6 → 10；改后量到 32 / 17 / 16。展开的过冲：弹性 0.35 实测只有 4%（内容量好尺寸后目标变一次），0.45 是
      10% 还回落过头，定 0.39。**对过数、一致的**：耳朵出现（它 0.42 s / 我们 0.37 s）、一瞥出和收（约 0.2–0.25 s）、
      卡片收起（0.4 s / 0.32–0.48 s）、切歌伸缩（它伸 24 用 0.23 s、回 0.25 s / 我们伸 22 用 0.22 s、回 0.23 s）、
      空刘海悬停鼓起（+8.5 × +6 / +8 × +5）、音量提示（见上）。**没对的**：指针在耳朵上时它每侧再多 12、我们多 8；
      展开前它有 85 ms 微微缩一下的预备动作（这两处 2026-12-08 补了：耳朵上鼓起每侧 12 `Island.wingPeekGrow`；从露在刘海外面的形体长成大面前
      先缩 85 ms、每侧 4、底边上缩 3 `Island.anticipation`，缩多少没量过、先取鼓起的一半，ponytail 写了怎么对数；分支 `alcove-blur-wip`，
      HANDTEST「刘海岛和启动台的两处补齐」；下一版更新日志（刘海岛）：指针停在刘海两边时鼓得更开一点，展开成卡片前先轻轻一缩再弹开。 /
      The notch's sides swell a bit more when you point at them, and cards dip slightly before springing open）；专注模式、电量、耳机的提示样式；锁屏（不做）。
    - 评审后修的：没有刘海的屏上不捏（那里是一行，捏了只是白等 240 ms）；捏着时开那一张、收起都清掉「等会儿要出的
      提示」；捏着时不让悬停展开、一瞥抢在前面。
    - 单测 `MediaKeysTests.islandShowsLevelInPlace`（`Island.squeezes`）；HANDTEST「刘海岛完善第 12 批」。
  - 第 13 批 模糊的四周是尖的（2026-11-14，用户装上第 12 批后对着 Alcove 的截图指出）。
    - 量法：两边截图里都有一条横的色带边，逐列量它被糊开多宽（10–90%）。我们：贴着卡片 39 px、往外 35 pt 掉到
      1.4 px——强度在短距离里变得太快，横线被拉成一个个指着卡片的尖角；Alcove：贴着卡片 10–13 px、20 pt 处约九成、
      32 pt 处七成、56 pt 处一半、66 pt 外不糊——比我们轻三四倍、整圈差不多一样。另外它**有**一圈又宽又淡的压暗
      （6 pt 处 −20%、16 pt −13%、26 pt −8%、36 pt −5%、46 pt −3%），第 12 批说「它没有阴影」是看错了。
    - 改：`IslandBackdrop` 半径 7 → 1.25、晕开 56 → 68、三次曲线 → 平方根（屏上量过：滤镜糊多宽和蒙版、和半径都是
      线性的，1 个单位约 10 px）；有模糊时阴影不再关掉，换成 black 0.6 / 半径 32 / 下移 2（`islandShadow(soft:)`）；
      窗口加大（宽 520 → 600、底下留 40 → 72，没有刘海的屏 34 → 80）：晕开 68 之后原来的窗口会在边上把那一圈切出
      一道口子。
    - 屏上验证（collapse 探针加 `KITTY_COLLAPSE_CALIB`：一条色带 + 半边字的校准页，真的岛）：色带的边被糊开
      2 pt 处 11.5 px、12 pt 11.1、22 pt 10.3、32 pt 9.2、42 pt 7.2、52 pt 5.4、62 pt 4.5、72 pt 0.8（没糊）；压暗
      12 pt −13%、22 pt −9%、32 pt −6%、42 pt −3%。暗背景上的压暗在不经视频压缩的截图里是一级一级平滑下来的
      （HEVC 录像里看着有一圈圈带绿的色阶，是压缩出来的——**看暗背景上的渐变别用录像**）。
    - 评审后改的：没有刘海的屏上有模糊时仍不画阴影（形体离窗口上沿只有 2 pt，宽的那一圈会在卡片上方被切成
      平顶；要补得把那块屏上的窗口往上加高）。掉帧探针合计掉 1 帧（同改之前）。**没量**：半径 32 的阴影跟着形体
      逐帧重算、模糊区变大之后渲染那边的开销（主线程的掉帧探针量不到）。
    - HANDTEST「刘海岛完善第 13 批」。
  - 第 14 批 音量 / 亮度往两边展开时里面的东西贴着边走（2026-11-14，用户：「亮度声音往两边展开的动画和 Alcove
    不一致」——第 12 批只对了形体的尺寸和时间）。
    - 逐帧并排看（每 50 ms 一帧）：Alcove 的图标 + 字、细条离各自那一侧的边一直是差不多的距离（往外长时从 26 pt
      收到 14 pt），跟着边一起出去、一起回来；我们的是照最终位置排好、被形体裁着——长开时图标被边切着一点点露出来，
      缩回时被边切掉。耳朵上的封面、波形同样。
    - 改：`Island.ride`（纯函数：形体每侧还差多少没长到位）+ `EdgeRide`（Animatable 的修饰器，跟着形体的那条曲线
      逐帧把这个数放进环境）；`IslandWings`、`IslandLevelWings` 两半各往中间挪这么多。形体捏回刘海时耳朵、音量提示
      不再拆掉，原地淡掉（`Melt(scales: false)`）；刚收起的音量提示多留 0.3 秒（`Island.departingLevel`）。音量提示
      进来慢半拍（0.3 s、晚 0.08 s：形体长到一半才看得清）。
    - 两个坑（屏上录到的）：`.animation(curve) { $0.modifier(EdgeRide(…)) }` 这种写法环境里的数传不下去，要用
      `.modifier(…).animation(curve, value:)`；过渡里带缩放（朝整条的中心缩）会让东西看着像在跟边走——**查位置
      先把缩放关掉**。
    - 屏上验证（collapse 探针 `KITTY_COLLAPSE_LEVEL`）：耳朵 → 音量、音量 → 亮度、收回耳朵三段，逐帧看图标离边的
      距离：往外长 30 → 22 → 18 → 16 pt（Alcove 26 → 21 → 17 → 14），缩回时一直约 15 pt，没有一帧被边切到。
    - 评审后改的：`EdgeRide` 标 nonisolated（动画的中间值不保证在主线程上设）；减弱动态效果时不挂那条动画；
      来了别的提示时不留刚收起的那个。**没覆盖的**：音量提示出着时被别的提示 / 卡片 / 那一张顶掉，照旧原位退
      （新形体比它窄时还会被边切到）；活动结束时耳朵同理。全量 2252 过；强调色帧 0；掉帧探针合计 1 帧（同改之前；
      两个屏上探针别放在一次里跑，会并行、互相干扰）。
    - 单测 `MediaKeysTests.wingsRideTheEdge`；HANDTEST「刘海岛完善第 14 批」。
  - 第 15 批 音量 / 亮度提示的尺寸、停留、收回（2026-11-14，用户装上第 14 批后：「两边展开的动画还是不对，你演示的
    时候是对的，装上就不对」）。
    - 先查装上的：是新包、进程是新起的；发合成的音量 / 亮度键把**装着的正式版**录下来（AlcoveRecordTests 加
      `KITTY_ALCOVE_KEYS`：键会被装着的 App 吞掉、各走一格，随后各发一下 − 恢复）——第 14 批的「贴着边走」在真机上是
      生效的。差别不在那儿：我手里 Alcove 的录像全程放着歌、**指针停在岛上**（它鼓起着），没有「空刘海、指针不在上面」
      这种最常见的情况。
    - 用户同意后我退出 Kitty Tools、打开 Alcove，同样发合成键录了一遍（`alcove/take2-bare`），录完切回。它的提示：
      **394 × 37.5（和刘海一样高，只往两边长）**，我们 429 × 42.5 还从收着的样子（比刘海矮 6）一路长下来；它最后一下
      按键后约 2.5 秒才收，我们 1.6 秒；收回 0.09 s 走一半、0.27 s 走九成、高度不变，我们更快、还边缩边变矮；换种类
      时捏到 220（我们 232）。
    - 改：`levelWing` 108 → 90、`levelDrop` 5 → 0，图标 / 细条离边 14 / 16 → 11 / 12；`levelDwell` 1.2 → 2.2 s；
      `Island.seated`（形体坐在刘海里：收着那么窄、刘海那么高）——空刘海上出提示前不带动画换成它，收回时当场
      （不等那两帧）缩到它为止（0.42 s smooth），缩完再不带动画换回收着的样子；捏回刘海每侧只多 4。
    - 屏上复录（collapse 探针 `KITTY_COLLAPSE_BARE` / `_LEVEL`）：394.5 × 37.5，高度全程不变；空刘海长开九成
      0.24 s（Alcove 0.24）、收回九成 0.26 s（0.27）；按键到开始收 2.5 s（2.46）；放着歌时捏到 224。
    - 评审后改的：鼓起着 / 上一条正在缩回时按键不「坐下」（不然形体一帧切进刘海再长出来）；收回空刘海时当场标
      「正在缩回」（指针碰到刘海不鼓起）；岛上换成别的东西时清掉 seated。全量 2252 过。
    - **教训**：① 量别家的尺寸、节奏，先确认录的是哪种状态（指针在不在它上面、放没放歌），每种常见状态各录一遍；
      ② 用户说「装上不对、演示是对的」时，直接发合成按键把**装着的那个**录下来，别在探针里猜。
  - 第 16 批 停在刘海上默认不展开（2026-11-14，用户：「播放歌曲时 Alcove 是点击才会展开吧，我们是 hover 就会
    展开，期望和 Alcove 保持一致」）。查 Alcove 的实录：指针停上去（鼓起）到展开隔了 2.0、2.3、0.4、2.1、4.7、0.6、
    4.6 秒——长短不一，是点出来的，不是到点自动开；第 2 批（C1）以为它是悬停展开，做成了默认开。改：
    `Prefs.islandHoverExpands` 默认 true → false（这一项没发布过，改默认值不牵连导出 / 同步），开关和打开后的行为
    不变；带按钮的提示悬停展开不归它管。HANDTEST「刘海岛完善第 16 批」。
    - 同一条消息里用户还问了两件，没动代码：**Alcove 的图标能不能用**——它绝大多数是系统符号（SF Symbols：
      `play.fill`、`backward.end.fill`、`airpods.pro.left` 这类，看的是它二进制里的符号名），同一个符号我们可以直接用；
      它自己画的那几个（名字像 `menu.media.forward`、`notification.battery.charging`）和图片素材不能拿，要就照风格
      自己画。等用户说是哪几个。**耳机连接**——有（`SystemNotices`：蓝牙 / USB 耳机连上时一行「已连上 AirPods」，
      默认关、用户开着），没有电量（要蓝牙授权 + 私有键，拍板 D1 定了不做）、样式是往下掉一行，不是 Alcove 那种
      贴在刘海两边的。要不要照 Alcove 做（两边贴着 + 电量）等用户定。
  - 第 17 批 耳机连上的提示贴在刘海两边、带电量（2026-11-14，用户：「做，带电量」）。
    - 电量怎么读：拍板 D1 当时说「要蓝牙授权和私有键」是按 IOBluetooth 的私有键想的。实测用不着——系统自带的
      `system_profiler SPBluetoothDataType -json` 里连着的设备有 `device_batteryLevelLeft / Right / Case / Main`；从
      我们自己的进程（强化运行时、没有蓝牙用途说明）起它：拿得到设备表、约 60 ms、不弹授权框（探针
      `headphones/BTProbeTests.swift`，不进仓库）。**没实测到的**：本机当时没有连着的蓝牙耳机，带电量的那几个键是
      照这个命令一贯的输出写的，要用户真连一副耳机验。
    - 实现：`Shell/Headphones.swift`（纯函数：从报告里按蓝牙地址 → 名字找电量，两只耳朵取低的那只、充电盒不算；
      音频设备编号里取蓝牙地址；照名字挑系统符号 airpods / airpodspro / airpodsmax / beats.headphones /
      headphones；外加一个起子进程读的入口）；`Island.Level` 加一种 `.device`（左边耳机图标 + 「已连接」，右边
      百分比 + 13 pt 的环，两成以下红、别的绿；没有刘海的屏上是一行「已连上 名字」+ 电量）——和音量提示同一套
      形体、捏回刘海、贴着边走、2.2 秒收；`SystemNotices` 连上时先出、电量读到了原地补上（读不到 1.2 秒后再读一次，
      再没有就不显示），读屏照旧播报「已连上 名字」。USB 耳机没有电量。不进最近的提示（原来那一行是进的）。
    - 评审后改的：晚到的电量走 `Island.updateLevel`（同种提示出着 / 正捏着等着出才原地换——只看 `level` 的话，
      捏着的 0.24 秒里会漏掉电量或者把刚按的音量提示顶回耳机）；那一张开着、指针停在带按钮的提示上时不顶掉它，
      退回成一条普通的提示排着（`Island.showNotice`）；USB 耳机不去读电量（没有地址，按名字会认成同名的蓝牙设备）。
      **只在 macOS 27 上试过不弹蓝牙授权**，15 / 26 没验。
    - 同日用户发来 Alcove 电池设置页和「Charging　99% 🔋」的截图：「电池好像没保持一致」——我们接上 / 拔掉电源、
      电量低还是往下掉一行。改：这三条也走 `.device`（`SystemNotices.powerLevel`，纯函数）：左边只有一句话
      （充电中 / 已充满 / 电池供电 / 电量低）、右边百分比 + 电池的系统符号、同一个颜色（绿 / 白 / 红），出 5 秒
      （它设置页上 Duration 是 5.0 s）；耳机右边那一截也从圆环换成同一种电池；`Level` 加 `caption` / `tone` /
      `stay` / `identity`（不是同一条的两个 device 提示换的时候糊着进出，晚到的耳机电量不会补到电源那条上）。
      它设置页上还有、我们没做的：低电量模式的提示、低电量时响一声、门槛可调（我们固定 20% / 10%）、隐藏文字 /
      百分比。
    - **耳机那一条的样子没有 Alcove 的参照**（它的官网图没加载出来；要参照得在 Alcove 开着时真连
      一次耳机录下来）。
    - 屏上演示（collapse 探针 `KITTY_COLLAPSE_DEVICE`，假数据）；单测 `HeadphonesTests`；截图
      `island-level-device*`；HANDTEST「刘海岛完善第 17 批」。
    - **专注模式提示还没做**：两轮探针（点名听分布式通知 / Darwin 通知 + 系统日志流）都没等到用户开关专注模式，要用户
      在场再跑一次（`…/focus/listen2.swift`）；「全部通知都听」这条路不通（一条都收不到）。锁屏上显示：不做。
    - 三样非公开接口的技术路线（10 月的拆解调研 notch-alcove-teardown / notch-oss-data）和用户的决定：渐进模糊 = 私有的
      `CAFilter variableBlur`，**做了**（本批）；专注模式 = 私有名字的分布式通知（只知道开 / 关；名字和图标要「完全磁盘
      访问」或者读系统日志流，公开的 `INFocusStatusCenter` 要受限的权利），**只做开 / 关，等探针**；锁屏上显示 = 窗口
      服务器的私有 Space（绝对层级 400），**不做**。
- **第五轮体检（2026-11-18，拍板页 https://claude.ai/artifact/5S1NM4U7MNwxcHKGmVPW6d「全部按推荐」，第 3 批：刘海岛、状态屏、插件）**：
  - **E4 日程卡片**：「加入会议」不再是打开类（点岛本身不执行它，只能点按钮：会拉起会议 App、可能开麦开摄像头，停在刘海上
    自动展开时卡片冒到指针下面那一下也会落上去）；点卡片本身是「打开日历」。只打开「日历」、不跳到那个日程（能跳的只有没公开的
    `ical://ekevent/` 网址，没验过；ponytail）。
  - **E11 状态屏里醒来**：`MediaKeys` 醒来 / 回到前台的重建在状态屏开着时不做（新建的拦截是头插、会排到状态屏那一处前面，
    音量键、亮度键穿过去），记下欠一次，`StatusScreen.onExit` 时 `resume()` 补；偏好变了要新建时同样等。
  - **E12 换屏**：屏幕参数一变，耳朵露着、没展开时按现在的刘海屏重摆一次（`place`：位置、刘海宽高都跟上）；展开着的不动，
    ponytail：展开期间换的屏，收起缩回耳朵时不补摆。
  - **U6 接不住时说一声**：`MediaKeys` 变成 `@Observable`、有 `status`（关 / 没授权 / 字段核对没过 / 建不起来 / 在跑，
    纯函数 `MediaKeys.status`）；线程自己退了经回调记成 failed（同 `SmoothScroll`）。设置 › 刘海岛「音量和亮度」在后两种
    时一行橙字（`IslandTab.keyWarning`）。
  - **U13 到头再按的回弹**：`Level.pushed`（按住连发只有第一下）→ `Island.levelBumps` +1 → 细条整条往那一头顶出 6 pt、
    snap 弹回（`IslandLevelBar`，keyframe + 渲染变换，减弱动态效果时不动）。
  - **U14 调音量的提示音**：跟系统「调节音量时播放反馈」（`com.apple.sound.beep.feedback`，没存过 = 关——10.12 起的默认；
    开发机 27.0.1 上读不到这个键），开着就在调完音量后回主线程放 BezelServices 的 `volume.aiff`；连按 / 按住时停下 0.15 秒
    才放、先停上一声；静音、亮度不放；设置页不加开关。
  - **A2 键盘够得着岛上的按钮**：按「打开刘海岛」时岛上正挂着带按钮的提示 / 活动卡片 → 展开成卡片、键盘交给它的按钮
    （`Island.focusButtons`：↩ 执行选中的、←→ 换、Esc 同 ×，选中的外面一圈强调色焦点环、读屏念按钮名），再按一次才是
    那一张；拿着键盘时新提示先排着。评审另修：全屏时藏着的岛不交键盘；岛失去 key 当场还键盘；挂着的提醒拿着键盘时指针离开不 arm；按钮换了夹选中（`Island.reselected`）；回弹的触发改成细条自己的计数，岛上原本没有这一条时出现后补弹一次。
  - 单测 `MediaKeysTests.bumpsAtTheEnds` / `reportsWhyKeysAreNotTaken`、`IslandExcerptTests.buttonsTakeTheKeyboard`、
    `NextEventTests.activityOnIsland`（改）；截图 `island-keyboard-*`、`settings-island-keys-*`。手测 `HANDTEST.md`
    「第五轮体检手测」35–50。
- **照别家的坑查一遍（2026-12-17 全局优化 C7 ⑤）**：boring.notch 四条点赞多的 issue 要「关掉弹跳动画」，我们跟系统的「减弱动态效果」走（mac-whisker §7，
  不另加开关）：形体的弹簧换成不带动画、内容进出只淡入淡出、按下 / 摇头 / 双指推都不做，这些早就有。查出来一处漏的：岛是自己的窗口，没套上设置窗、
  浮层那一层的 `.symbolEffectsRemoved(reduceMotion)`，成功时对勾的弹跳、换符号的过渡在减弱动态效果下照样动——`IslandView` 根上补上了。手测 HANDTEST
  「全局优化插件手测」第 16 条。


### 晾衣绳（第十族，0.7.0，2026-10-26 立项）

- 用户 2026-10-26 看了开源项目 tendedero（MIT，把截图挂在屏幕顶部一根绳子上）后要求集成进来，当作截图的第三种展示方式。
  **只借做法、不抄代码**；它的名字和图标不在 MIT 范围内，所以中文名叫「晾衣绳」、图标自己画，界面里不提任何别家产品。
  拍板页 `build/research/clothesline-2026-10-26/decisions.html` 和 SPEC.md，**全部按推荐**：A1 名字 / A2 归截图家族（不新增功能开关）；
  B1 和右下角的常驻缩略图二选一（设置 › 截图「截完图放哪」三选一）、B2 绳子是截图历史的一个视图（挂着的打个标记，取下只改标记）、
  B3 最多 8 张、屏幕窄时按宽度减、不自动消失、不跨重启；C1 停菜单栏 0.3 s 滑下来 / 离开 0.4 s 收 + 一个可设的全局快捷键、
  C2 中间断开给刘海岛让位、C3 单击拷贝 / 双击改标注 / 拖出去 / 右键一整套（不做用力点按、不做系统「标记」）；
  D1 保留常驻缩略图那张卡的做法、换上夹子和摇摆、D2 取下不问（东西还在历史里）、D3 只在鼠标所在的那块屏、全屏时不出来。
- 四批提交、线 / 夹子 / 动画重做的一轮、同日两条（弧度、空绳时别让卡片等）已归档到 `docs/archive/PLAN-batches-2026-10.md`（§10「晾衣绳」）。
- 做法和红线在 `.claude/skills/mac-overlay-panel/rule.md` §14，长相在 `mac-whisker/capture.md`「晾衣绳」，手测在
  `HANDTEST.md`「晾衣绳手测」1–22（真机都还没走）。
- **自动验不了、只能真机看的**：停菜单栏多久滑下来的手感、挡不挡菜单、点不点得穿、全屏时出不出来、拖到废纸篓 / 文件夹 /
  别的 App 的落点、刘海屏中间让位看着对不对——屏外渲染只锁得住排法和长相；动作本身（交接、摆、掉下来、收起）第 4 批起由
  屏上实录自检 `ClotheslineLiveTests` 量（mac-overlay-panel §14）。
- **重做（2026-12-09）**：用户报「不对劲、动画不丝滑、图片上去的状态不对、夹子好假」。量出来交接那一刻卡片横跳约 9 点、一下歪 9°，
  挂上去摆幅不到 1°（verlet 质点绳子绷得太紧）；每帧 0.5 ms 不是主因。拍板页 https://claude.ai/artifact/3XbxGtxoRiK412iwTMkm5U
  **全部按推荐**（本地 `build/research/clothesline-redo-2026-12-09/`，在主检出）：删质点绳子、卡片自己摆、弹道交接、新夹子、悬停交互、
  D4 的固定 / 拖进文件夹取下 / 空格 ⌫ ⌘Z。四批在 `claude/clothesline-redo`（工作树 `kitty-tools-macos-clothesline`）：第 1 批动作
  b489ebd7、第 2 批弹簧夹与悬停 c5d7a93b、第 3 批固定与三个键 5c6a4d5a、第 4 批屏上实录与收尾。没并、没 push、真机没测，
  手测 `HANDTEST.md`「晾衣绳重做」1–24。之后照这一版给 Windows 的晾衣绳另出方案。
  - 下一版更新日志（ui，截图）：晾衣绳的动作重做了：截图沿弧线飞上去、落到哪儿就挂在哪儿，绳子被砸得一沉、卡片晃几下就停；绳子从菜单栏后面掉下来，取下一张时别的沿着绳子滑过去补位。 /
    The Clothesline moves anew: screenshots arc up and hang right where they land, the line dips and the card swings a few times before it settles; the line drops from behind the menu bar, and when you take one down the others slide along to fill the gap.
  - 下一版更新日志（ui，截图）：晾衣绳换了弹簧夹，每张夹的位置和高低都不一样，一排错落着挂；鼠标停在卡片上它微微抬起、右上角出 ✕。 /
    The Clothesline has new spring clothespins, each clipped at a slightly different spot and height so the row hangs unevenly; hovering a card lifts it slightly and shows ✕.
  - 下一版更新日志（feat，截图）：晾衣绳右键「固定」：固定的挂在最左、新截图挤不掉；拖进文件夹就从绳子上取下；鼠标停在卡片上按空格看大图、⌫ 取下、⌘Z 挂回刚取下的。 /
    Keep on Line in the Clothesline’s right-click menu holds a screenshot at the left so new ones don’t push it off; dragging a card into a folder takes it down; with the pointer on a card, Space shows it large, Delete takes it down and ⌘Z puts back the one you just took down.
- **大图飞上去卡（2026-12-10 手测反馈）**：用户报「图片过大截图后飞到晾衣绳的过程中会卡，不是次次都卡」。新弹道是主线程显示链逐帧算的，
  主线程上的活都会掉帧。探针 `ClotheslineHitchProbeTests`（屏外 `costs()`、屏上 `measure()`，照 `output(.copy)` 的先后走一遍、
  显示链记主线程每一拍）量出三样：① 起飞那一下在主线程上把原图高质量缩成卡片图（整屏 9–14 ms、5K 15–25 ms），连同建视图同步 21–46 ms；
  ② 历史记好、占位换掉时马上备拖出去那份，有标注的要在主线程上合成整张图——5K 带标注接住后摆着时卡 129–259 ms；
  ③ 飞行卡片用选区原图，**图不在屏幕的色彩空间时第一帧提交那一下 Core Animation 在主线程上逐像素换色**（P3 的合成图整屏约
  90 ms、5K 约 165 ms；图在屏幕的色彩空间时 5K 也只要 1 ms）。真截屏和屏幕是同一个色彩空间（实测），③ 碰不上；
  给窗口设图的色彩空间只在屏外有用、屏上没用，没留。改：① 挪到主线程外（`FlyCard.cardImageInBackground`，接住 / 落地时早做好了，
  没好就等它）；② 等绳子的表停了再备（`Clothesline.prepareDragFile`，摆停之前就拖的当场做）。屏上前后（Debug，主屏 3420 × 2224、
  60 Hz、机器空着）：起飞同步 21–41 ms → 4 ms；整屏 / 5K / 5K 带标注 / 真截屏飞行中最长一拍 50 / 50 / 49 / 33 ms → 17 / 17 / 21 / 21 ms，
  5K 带标注接住后最长 129 ms → 17 ms，掉帧的拍数都到 0；长截图 39 → 33 ms（开头一拍）。
  **没改的**：「截图拷贝为 PNG 文件」时剪贴板里是文件承诺，后台编完之前有别的程序来读，主线程当场编一遍 PNG（整屏 127–195 ms、
  5K 246–382 ms、长截图 0.6–1 s，屏外量的）——是 2026-11-06 定的做法（按 ⌘C 那一刻就得写好），碰不碰得上看有没有程序马上来读，
  像「不是次次都卡」；还卡的话先换成「图像」对比，再决定要不要让被读时等后台那一遍。手测 `HANDTEST.md`「晾衣绳重做」26。
- **跨重启、单击拷贝不等（2026-12-11 手测反馈）**：① 用户「重新安装或者更新会导致晾衣绳上的截图丢失」，选「全部保留」：**推翻 B3 的
  「退出即清」**（那时还没有「固定」；App 内更新自己重启，用户没想退出也清空了）。挂着的、固定的编号记在这台 Mac 的偏好里
  （`Prefs.clotheslinePegged` / `clotheslineKept`，不注册默认值、不导出不同步），第一次 `start` 时挂回历史里还在的那几张；
  关掉截图、「截完图放哪」换成别的才清。截图本身一直在截图历史里，原来也没丢。② 「点击复制后刘海岛的提示延迟约 500ms」：
  单击原来先等一个系统双击间隔（默认 0.5 s）才拷，改成当场拷（双击的第一下也拷了，剪贴板里多这张图不碍事）；另外从历史拷一条
  没画标注的原来要读盘解码再编一遍 PNG（屏外量的：整屏 240 ms、5K 0.46–0.54 s、长截图 1.4 s），改成原图的 PNG 原样放进剪贴板
  （`ShotHistory.originalPNG`，0.8 / 1.4–2.9 / 5.5 ms；存的时候就是同样的 DPI 编的）。截图历史窗口里的「拷贝」同一条路，一起快了。
  手测 `HANDTEST.md`「晾衣绳重做」27、28。
  - 更新日志：并进 0.11.0「晾衣绳重做」那一条的末尾（「挂着的重新打开、更新 App 后还在，单击马上拷贝」/ 英文同）。
- **触发范围（2026-12-14 用户反馈「触发范围太大，整个顶部菜单栏都是触发器」）**：拍板页 https://claude.ai/artifact/KKEQPSoHpkBR98FcbEaHUv
  「全部按推荐」。查出来：热区是整条菜单栏（只空出刘海）、「停 0.3 秒」其实是进来 0.3 秒后还在就出，去点菜单 / 菜单栏图标、往上甩过头、
  沿菜单栏划过、自动隐藏时叫菜单栏都会出来，停在岛的耳朵上岛和绳子一起出；12-11 起挂着的跨重启，热区几乎一直开着。对标：借做法的那个开源项目
  后来也改成默认菜单栏正中三分之一、要停住（还有角落、只认图标、自己画一段，不做）；菜单栏管理工具的「悬停展开」只认空白处（要辅助功能读
  App 菜单和图标，不做）。D1 热区默认正中三分之一（新装、升级都是），可换整条 / 不用悬停，设置 › 截图「截完图放哪」下面一行（只在选了晾衣绳时有）；
  D2 停多久 0.3 / 0.6 / 1 秒放「高级…」；直接修的四处：停住才算（6 点内）、菜单栏里按下鼠标这一趟不出 / 出着就收、菜单开着不出、岛占着的整块
  （耳朵）归岛。做法在 mac-overlay-panel §14，手测 `HANDTEST.md`「晾衣绳的触发范围」1–9。
  - **2026-12-17 第二轮**：用户「现在好像不是很好触发了」「是在中间靠左一点触发、有时候触发不了」「最好整个刘海的左侧都可以触发，右侧菜单栏图标
    用得多、太容易触发」。本机量的：屏宽 1710、刘海 751–959，正中三分之一 570–1140 里刘海占 208、岛挂着耳朵 / 鼓起时让得更多，剩两条窄缝，
    右边那条压着菜单栏图标——只有刘海左边那一小截好用。「正中」换成「刘海左边那一整段」（默认）/「刘海右边」，整条、不用悬停照旧；
    存着 `middle` 的按左边读。左边包括 App 的菜单：在菜单标题上停够了再点会先掉下来、点下去就收（`pressed`），不另外认菜单标题（要辅助功能）。
    手测 `HANDTEST.md`「晾衣绳的触发范围第二轮」。
- **悬停出图钉（2026-12-11 用户「关闭按钮左侧加一个固定的快捷 icon」）**：悬停时 ✕ 左边隔 4 点再一个同样的 22 pt 圆钮，
  没固定是 `pin`、固定着是 `pin.fill`，点一下固定 / 取消固定（同右键那一项，`.keep` / `.unkeep`）。点击照旧在 `CardMouse` 里按位置认
  （`buttonRect`：从右数第 0 个是 ✕、第 1 个是图钉）；最窄的卡 64 点放得下两个钮（60 点，单测守着）。截图自检 `clothesline-hover`、
  `clothesline-kept-hover`。手测 `HANDTEST.md`「晾衣绳重做」29。
  - 同日手测反馈「点固定挪到最前之后，停上去不出图钉和 ✕」：卡片在静止的光标下滑走 / 滑过来时追踪区不报进出，`CardMouse`
    原来自己记「在不在里面」，滑走的那张一直以为还在，再移回来的那次「进来」被当成重复吞掉。改成进出、移动、按下每次照报
    （模型那边一样的不写），卡片停稳（`advance` 到静止）时按指针实际在哪张上重认一遍（`syncHover`），固定的那一下先把它的钮收掉；
    点图钉时按当下固没固定决定。屏外实验核过点击区：SwiftUI 把卡片的转角给了承载视图的 `frameRotation`，画出来的图钉中心
    落在点击区中心（差不到 0.01 点），点击走的路对。
- **绳子上转出来的也挂上去**（2026-12-20 用户「mp4 可以挂到晾衣绳上，gif 咋没放上去」）：绳子上的录屏卡右键「转成 GIF」「压缩」「修剪…」
  走的是和历史窗口共用的 `ShotActions.convert`，原来做好只记进历史，绳子上什么都没多（角落的视频卡做好会叠一张新卡）。`convert` 多一个
  `onLine`：从绳子上点的（`Clothesline.perform`、`ShotHistory.trim(onLine:)`）记好后照录制那样 `pegger` 挂上，挂在指针所在的那块屏、
  静止位置上摆一下出现；历史窗口里点的照旧只进历史。录制条开着「GIF」直接录的本来就挂（`landGIF`）。手测 `HANDTEST.md`「晾衣绳挂上转出来的 GIF」。

### 主界面（0.7.0，2026-10-29 立项）

- 用户 2026-10-29：「点击系统托盘的左键和右键都是打开菜单，需要改成左键可以有一个窗口可以看到所有功能，就是类似一个主界面的功能，
  windows 也需要一起同步这个功能」。拍板页 https://claude.ai/artifact/QFAprVTYcWsbWpRWGbMwS6（本地 `build/research/home-panel-2026-10-29/decisions.html`），
  17 项**全部按推荐**：A1 挂在图标下的面板（不是普通窗口）、A2 右键照旧弹菜单、A3 不加「左键也弹菜单」的设置、A4 macOS 27 先样机、
  A5 叫「主界面」；B1 和菜单同一份、只放功能（不放最近的内容）、B2 色块格子一行 5 格、B3 点功能先收再做 / 开关原地切、
  B4 方向键 + ↩ + Esc、B5 状态屏那格同它的快捷键、B6 点图标挂在图标下面、别的入口在屏幕上方正中；C1 关着的功能藏起来 + 一行
  「N 个功能关着 · 管理…」、C2 加全局动作「打开主界面」（默认不设键、不归功能）+ 启动器 + 再打开一次 App、C3 更新日志 + 引导半句；
  D1 Windows 内容同 mac、外壳跟 Windows、D2 Windows 等 0.1.0 打完包作为 0.2.0 第一批、D3 照 PLAN-v10 D5 混合分工。
- 做法：面板是 `OverlayPanel` 实例（`Shell/HomePanel.swift`，AppDelegate `homePanel`，第一次用时建、留着）；内容按
  `HotKeyAction.sections` + 每节的 `MenuExtra` 现算（`Home.sections`），菜单栏菜单不列「打开主界面」。菜单栏图标不再挂
  `item.menu`：按钮的动作收左右键（右键、⌃点从按钮上 `popUp` 菜单），macOS 27 起左键走 `expandedInterfaceDelegate`。
  **27.0.1 样机实测**（`build/research/home-panel-2026-10-29/probe/`，用户在本机点的）：右键照样到得了按钮的动作；挂 `item.menu`
  再 `performClick` 会被当成左键、开出展开界面（所以菜单从按钮上直接弹）；展开开着时再点图标系统什么都不说（靠面板的「点了外面」
  收起，15–26 上由按钮的动作收，`StatusItem.ownsClick`）；⌃点系统当左键开展开、按钮同时还收到右键（带 ⌃ 的展开当场取消）。
  另外：测试程序别叫 `probe` 这类通用名——偏好域按可执行文件名，别的同名程序留下的 `NSStatusItem VisibleCC Item-0 = 0` 会把第一个图标藏掉。
- 手测 `HANDTEST.md`「主界面手测」；15 / 26 上没真机，左键靠按钮动作那条路只按代码推过。
- 2026-11-13（0.9.0）：主界面不再列「钉住剪贴板内容」（用户：剪贴板历史面板里就能钉；`Home.unlisted`）。只拿掉这一格：
  动作本身、右键菜单、启动器、快捷键页、速查表照旧。
- 2026-11-13（0.9.0）**重排**（用户：「便签、提醒等功能变成了插件，布局是不是也优化一下」「暂停记录剪贴板和复制即译还有存在的必要吗」；
  拍板页 https://claude.ai/artifact/6MdaM5zg5GRVZGxeiCszcQ ，六项「按照你的建议来」）：① 添加了的插件全收进最后一节「插件」
  （原来便签单占一节、别的插件挤在没标题的一行，只添加一个时孤零零一格；`Home.sections` 里按 `Feature.isPlugin` 收）；
  ② **主界面只放点一下就做的动作**，两个开关（暂停记录剪贴板、复制即译）不占格子——功能都留着，在右键菜单（打勾）和启动器里，
  复制即译另在 设置 › 翻译 和翻译浮窗上；暂停着时剪贴板面板底栏照旧写「已暂停记录」。推翻 2026-10-29 的 B3「开关原地切」。
  对标：系统托盘 / 菜单栏的快捷面板通行做法是面板放动作、开关放菜单并标明状态（HIG「菜单项切换状态时标出现在的状态」）；
  剪贴板工具的暂停都在菜单里（Paste 菜单栏里暂停、可选时长，Maccy ⌥点图标），不占主要界面；翻译工具里监听剪贴板是少数（Bob 没有）。
  「暂停记录」没按用户的倾向整个删：关掉剪贴板功能是另一回事（快捷键和面板都没了、不会自己恢复、开着同步时别的 Mac 也跟着关）。
  ③ 「钉住剪贴板内容」的其它入口不删。Windows 版有同样的格子和关于页的「未来计划」，要跟，记进它的下一份 PLAN（这次没动 windows 分支）。
- 2026-11-28 **自己挑、自己排**（issue #60，dptdptdpt1；拍板页 https://claude.ai/artifact/FvRu14zBBJzBvuATUdknG4「全部按推荐」，26 项分 A 线四批 + B 线；
  取代右键菜单瘦身页 CL5LA2DCDZM1VP8hpVukDV 的 M1（E → A：右键改短、固定）和 H1（主界面不自定义），S1 的子页改放主界面的设置，S5 作废）。
  第 1 批（A1–A8 + 产品体检 V4）：`Home.Layout`——挪过的先后（`Prefs.homeOrder`）、藏掉的格子（`homeHidden`，都是一行一个 `Tile.id`）、
  按功能分组（`homeGrouped`，默认开）、图标颜色（`homeIconStyle`：彩色 / 单色；2026-12-08 删了，只有彩色），注册默认值、跟导出和全局同步走；解析不信偏好（去重、限 400 个），
  这一版不认识的编号留着不画、设置里拖完写回去时接在后面（新版本加的格子在旧版本上不丢）。藏 = 只少一个入口（快捷键、右键菜单、启动器、速查表照旧），
  格子右键「从主界面隐藏」「编辑主界面…」，不放「关掉这个功能」；只记「藏了哪些」，新功能、刚添加的插件自动出现在它那一节末尾。设置 › 通用 › 菜单栏
  （`Settings/MenuBarPage.swift`）：菜单栏图标两项（从「高级…」挪来；「图标样式」2026-12-08 删过，没发布，12-12 恢复、默认单色）、主界面的图标（同日删了）、按功能分组、格子列表（同刘海岛快捷动作那页，关着的功能那几格灰着、
  行尾「打开…」）；快捷键页每行右键「在主界面显示」（#59 的「拷贝网址」以后并排放）。列表视图、统一强调色不做（A4 A5）。V4：节标题左边 16、
  一行里没有快捷键时不留那行小字。
  第 2 批（X1：右键菜单照瘦身页方案 A、R1–R5 改短、固定，`Shell/StatusMenuLayout.swift` 纯函数 + 单测）：正在进行的在最上面（录着时停止 / 暂停、
  有钉图时两项钉图），四个常用（剪贴板历史、启动器、截图、划词翻译），每一族一行（多于一项的二级菜单 = 快捷键页那一节，只有一项的直接一行，
  提醒 / 状态屏 / 保持唤醒照旧自己的子菜单，剪贴板与启动器那一节不另列），复制即译进「翻译 ›」，暂停记录剪贴板和停用快捷键一组，设置组。
  全开从约 32 项变成外面 20 行上下；新装默认四个功能时 11 行上下。不做自定义（瘦身页 S5 作废）。
  第 3 批（C1–C3）：启动器「命令和别名」表里的每一条都能放到主界面（`Prefs.homeCommands`，一行一个命令表编号，跟导出、同步走；
  `Home.Tile.Target.command`），单独一节「命令」在功能之后、插件之前；点格子 = 按它的快捷键（`LauncherModel.runHotKey`：不用输东西的直接做，
  要参数 / 出列表的打开启动器填好关键词，要确认的照旧上膛等 ↩），所以会删东西、结束进程的不另外挡。放的地方：启动器 ⌘K「放到主界面」、
  命令表和快捷键页的右键「在主界面显示」、菜单栏子页「添加命令…」；拿掉 = 格子右键「从主界面隐藏」或那几处再点一次。脚本头部写的是系统符号就用它当格子的符号。
  第 4 批（C4–C6，`Shell/HomeDetail.swift`）：放到主界面的「查看端口占用」「IP 地址」两格点了原地展开（主界面换成一页列表，‹ / Esc / ← 回来；
  不做悬停展开）。端口那一页按进程分组（`Processes.listeners`：父进程也在听的端口不算，同 port），点端口胶囊拷贝 localhost:端口，
  行尾「结束」两下（平时中性色、强制是危险色文字 → 上膛危险色底「再点一次结束」，3 秒退膛；按住 ⌘⌫ 的连发不算第二下，选中按 PID 跟着进程走），先 SIGTERM、1.5 秒后刷新时还在换成「强制结束」，程序坞 App 是退出 / 强制退出；
  只在这一页开着时每 2 秒 ps + lsof（`Processes.portSnapshot`，port 的行也改用它），回到格子、面板收起就停。IP 那一页本机的当场列、外网打开时问一次。
  键盘 ↑↓ 选行、↩ 拷贝、⌘⌫ 结束（同样两下）。
- 2026-12-19（0.11.1，`home-empty-wip`）**左键也能弹菜单**（用户把格子全关了、左键还开出一块只剩「编辑主界面…」和底栏的空面板：
  「左键菜单没有开启功能的时候是否可以关闭呢，不应该打开。设置里面是否添加一个一键关闭的按钮」；推翻 2026-10-29 的 A3「不加左键也弹菜单的设置」）：
  ① 主界面一格都没有（格子全藏了，或功能全关、插件没添加、没放命令；`AppDelegate.homeIsEmpty` = `Home.sections` 空）时左键弹菜单，
  同状态屏里的 `StatusItem.prefersMenu`，15–26 的按钮动作和 27 的展开界面两条路都认；快捷键、启动器、再打开一次 App 照旧开主界面（专门要它，
  空着时那颗「编辑主界面…」留着）。② 设置 › 通用 › 菜单栏「主界面」一组第一行「左键点图标：打开主界面 / 弹出菜单」（两种结果做成两项的选单，
  mac-native §1「让已有的功能找得到」②），`Prefs.homeOnLeftClick`（默认 true，注册默认值、跟导出和同步：跟这台 Mac 无关，同 homeGrouped），
  图标藏着时整行变淡；选「弹出菜单」不动格子的藏和排。没做「主界面里的格子」的「全部关闭 / 全部打开」：要的是左键别开空面板，①② 都做到了，
  一下全藏还会丢掉挑过的格子。

### 功能图标（0.7.0，2026-10-30）

- 用户 2026-10-30：两边的图标没保持一致，「考虑要不要引入一套 icon 给他们共同使用」「每个功能的 icon 帮我重新设计一下，然后统一到
  windows 和 macos」。拍板页 https://claude.ai/artifact/H9NqNwEMZgFmvdkKRnbvRJ（本地 `build/research/icons-2026-10-30/`），**全部按推荐**：
  D1 自己画一套、一份 SVG 源脚本生成两边（不引入图标库）；D2 只换色块里的功能图标，通用操作照旧用各自系统的；D3 实心 + 镂空；
  D4 mac 进 0.7.0，Windows 在 0.1.0 发布后换（PLAN-v10 §6）；D5 Windows 长截图的预览面板（PLAN-v9 S11）提前做——
  其实 10-29 已经在 windows-next 上做完了（6026ed60，连同 S12 长图标注）；用户 10-30 定 Windows 不分 0.2.0，windows-next 并进 windows、随 windows-v0.1.0 发布，分支已删。
- 做法：源 `icons/feature/kitty.*.svg`（26 个），`icons/build-icons.swift` 把填充、线条、虚线都描成面并合成一条路径（CGPath 的并集），
  出 mac 的自定义符号模板（Template v.3.0，常规粗细的小、中、大三档，中号 24 格 × 5 = 120 宽，格子中心对着大写高的中线）和 Windows 的
  `FeatureIcons.cs`（24 格坐标的 XAML 路径数据）。App 里 `HotKeyAction.symbol`、`SettingsPage.symbol` 改成 `kitty.*`，
  符号名照旧一路是字符串，`Shell/SymbolImage.swift` 一个入口按前缀取。`SymbolImageTests` 守着源文件 / 资源目录 / 代码三边对得上。
- **坑**：模板里缺了哪一档，SwiftUI 按名字取的（`Image("kitty.…")`）在那一档就什么都不画（AppKit 会退回中号，菜单里看不出来）。
  原来只放了中号：设置侧栏的 `List` 给图标配大号，画不出来（2026-10-30 当时没找到原因，`KindTile` 改走配好字号的 NSImage
  `SymbolImage.sized`，大小不跟着外面走，照旧这样画）；macOS 26 起窗口工具栏也是大号，全部便签窗口的「新建便签」一直是空的
  （2026-12-28 补齐小、中、大三档，`SymbolImageTests.drawsAtEveryScale` 守着）。
- 手测 `HANDTEST.md`「功能图标手测」。

### 提醒（2026-11-04 立项）

- 用户 2026-11-04：「想添加一个定时提醒的功能，提醒的方式有轻提醒和全屏提醒，你也可以再加几种」，问放新模块还是状态屏。
  拍板页 https://claude.ai/artifact/Wgahjd1V2kbhN8BriU5fCm（40 项，A 定位 / B 时间 / C 方式 / D 入口 / E 数据 / F 示例），
  用户说「先做提醒」（模块化总路线往后放），**按推荐开工**。对标 Due（没点完成就催）、Time Out / Stretchly（全屏休息、推迟、
  空闲算休息过、严格模式）、LookAway（录屏 / 开会时暂停、离开重置）；对标只写在这里和注释里。
- 定位（A1–A6）：**新开一族「提醒」，第十个功能开关（默认开）**，状态屏不动——状态屏的根是拦键鼠，全屏提醒要能点按钮；
  全屏借状态屏的画面，强制休息用「进入状态屏」。家族色是自定义的琥珀（系统色用完了、红是危险色）。只做 mac，在检出
  `kitty-tools-macos-reminder`（分支 `reminder-wip`，从 macos `c4c0b7d4`）分三批做，评审后并回 macos。
- 时间（B1–B5）：一次 / 每周（每天、工作日 = 周一到周五不认调休、自己勾）/ 每月（没有这天在最后一天）/ 间隔（勾的日子、时段里每隔
  N 分钟）；按当地钟表时间；间隔碰上锁屏、醒来、5 分钟没碰键鼠算休息过、回来重新数；晚 5 分钟以内照常响，更晚的合成一条「错过了
  N 个提醒」，间隔类不补；几条同时到点合成一条。改了每周 / 每月的时间从改的那一刻重新算（`ReminderState.Mark` 连着记规则）。
- 方式（C1–C13）：轻提醒（刘海岛挂着直到「知道了」「稍后」/ × / 上滑，`Island.pin`）、边框、全屏（不拦键鼠、可设 20 秒自己收、
  出现后 1 秒内的按键点击不算）、进入状态屏（进不去退成全屏）；声音（无 / 提示音 / 朗读标题，只响一声）、催促（默认关，第 3 次换全屏）；
  录屏录音时全屏和边框降成轻提醒、状态屏里排着。
- 入口和数据（D1–E3）：设置 › 提醒（列表 + 详情，同状态屏）；启动器一句话建、列表；「新建提醒」快捷键（打开启动器填好「提醒 」）；
  菜单栏子菜单和主界面一格；一次性的点了「知道了」就删。列表存偏好 JSON（`Prefs.reminders`，不注册默认值），跟「设置」一类
  导出导入、按 id 合并；这台电脑的状态 `Prefs.remindersState` 不导出；同步一条一条合。
- **第 1 批（能响起来，2026-11-04）**：模型和收拾、时间计算和单测（`ReminderTests`）、执行层、刘海岛 `pin`、设置 › 提醒、功能开关、
  导出导入。所有方式先按轻提醒出、只放提示音（ponytail，第 2 批换）；侧栏图标先用系统的 `alarm.fill`（第 3 批画 `kitty.reminders`）；
  列表暂不进同步（`SettingsSync.localKeys`，第 3 批）。截图自检 `SnapshotProbeTests/reminders()`，图以 `reminders-` 开头。
- **第 2 批（各种方式，2026-11-04）**：全屏 `Reminders/ReminderScreen.swift`（借状态屏的透出底色、字号、表情和 HUD 底板；
  面板是新的 `ReminderScreenPanel`——状态屏的面板吞掉所有点击，这里按钮要能点，所以是第九个 NSPanel 子类例外；底板上的
  「稍后」是自画的 HUD 胶囊：系统带边框按钮跟着窗口外观画，屏外出图是白的）、边框 `ReminderGlow.swift`（每屏四条贴边窄窗口，
  不开整屏透明窗）、朗读（翻译那边的 `Speaker`）、催促（`Island.nudge` 抖一下 + 再响，第 3 次换全屏）、录屏录音时降级且不出声、
  状态屏里排着（`StatusScreen.onExit` → `ReminderCenter.recheck`）、进入状态屏（`AppDelegate.enterStatus(forReminder:)` 先挑出
  进不去的情况，进不去退成全屏、底板上写原因 + 「去授权」）。全屏统一用透出样式（ponytail：不给每条选告示 / 透出，要了再加字段）。
- **第 3 批（入口和收尾，2026-11-04）**：一句话建提醒的解析 `Reminders/ReminderPhrase.swift`（纯函数：多久之后 / 哪天几点、
  「9点」取最近的将来时刻，「3点15分」不当成 15 分钟后）；启动器「提醒 …」（`LauncherItem.Kind.reminder`：能认出时间的先是
  「建一条」、再是已有的，↩ 打开 / 暂停、⌘↩ 到设置里编辑；单输关键词出补全提示）；全局动作「新建提醒」（`HotKeyAction.reminderNew`，
  加在枚举末尾、不设默认键：打开启动器填好「提醒 」，启动器关着时打开 设置 › 提醒——拍板 D5 原是「不出现」，退一步更有用）；
  菜单栏「提醒」子菜单（下一个、几分钟后提醒我、暂停全部 / 恢复 `ReminderState.pausedUntil`、管理）；主界面和速查表各一处；
  同步 `Reminders/ReminderSync.swift`（`SyncRecords.Kind.reminders`，照状态屏的状态一条一条合）；自画图标 `kitty.reminders`
  （27 个了；Windows 那份 `FeatureIcons.cs` 要在 windows 分支上重新生成）；界面规范 `mac-whisker/reminders.md`。
  手测 `HANDTEST.md`「提醒手测」。
- **2026-11-05 修**：用户报「没开任何提醒，刘海却提示新提醒」——是「+」›「新提醒」点开看了一眼就退回的那条：一点就存进去、开着、
  定在下一个整点，整点真的响了，点了「知道了」又按 D7 自己删掉，列表里找不到。改成先不存，详情页第一次改动才加进列表
  （`Reminder.saving`），没改就离开（退回、换页、关窗）的不留，同系统提醒事项里空着的那行。调度本身没问题（关着的不排不响）。
- **2026-11-17 三条反馈**（拍板页 https://claude.ai/artifact/84shNCU3oAamwMtvWBX8Eg，用户「全部按推荐」；分支 `claude/reminder-seconds`，
  工作树 `.claude/worktrees/reminder-seconds`，从 macos `9acd4306`）：
  - **秒数**（03f584f0）：「现在 + 1 分钟」的倒数从 58 起。详情页「日期和时间」的下限是带秒的「现在」，系统的日期选择器把比下限早的值
    夹成下限本身、连秒带毫秒（屏外实测）；改成下限 = 下一个整分（`Reminder.earliestPick`）、存的值去秒（`Reminder.picked`）。
    启动器 / 菜单的「多久之后」照旧精确到秒；「提醒建好了」带「编辑」停 6 秒盖住耳朵是有意的。
  - **倒数的样子**（第 1 批，C1–C6）：右耳读数还剩 10 分钟以上只写分钟（「42分」，往上取整），10 分钟以内走秒，最后 1 分钟强调色
    （`Island.Activity.wingReading` / `isClosing`，只管耳朵；一小时以上照旧「4小时」；卡片、菜单栏那一项、读屏是精确倒数）；右耳的字全部活动统一 11 pt 中粗、白 85%
    （原来 12 pt 粗体，录屏计时一起改）；设了图标的提醒左耳画它的静止画面（`Activity.emoji`，画法同设置里的图标、深色表情垫浅底）；离响超过 1 小时照旧不挂；耳朵上不写标题。
    截图自检 `island-wings-reminder-*`。
  - **专注模式**（第 2 批，B1–B8）：系统的专注模式滤镜（`Reminders/ReminderFocus.swift`，AppIntents `SetFocusFilterIntent`，不要授权）：
    用户在 系统设置 › 专注模式 › 某个模式 › 专注模式滤镜 里加 Kitty Tools 的「提醒」，选「只在刘海上挂图标」（推荐配置）/「先不提醒，
    结束后再响」/「照常提醒」。**模式关掉时系统再调一次 `perform()`、参数是声明的默认值**（WWDC22「Meet Focus filters」），所以默认值是
    照常。开着时到点的（没开「专注模式时也照常提醒」`Reminder.duringFocus` 的）先压着（`ReminderCenter.heldFired / heldMissed`、
    `ReminderCheck.heldBack`）：不弹、不响、不升方式、不催；挂图标时耳朵上一个活动（`Kind.heldReminder`：左耳闹钟、右耳几条，强调色），
    点开是卡片（知道了 / 稍后）；间隔类不攒（`check(focus:)`，同离开电脑），结束后从那一刻重新数。回到照常时压着的照轻提醒的样子弹一次、
    响一声——**补弹在 `check()` 里做**（`releaseHeld`：锁着屏、在状态屏里、暂停着时等回来那一下再弹；评审：定时的睡眠专注 7:00
    结束时还锁着屏，原来当场在锁屏上响）。设置 › 提醒 最下面「专注模式」一节（现在生没生效 + 打开系统设置那一页），详情页「专注模式时
    也照常提醒」（给压着的那条打开它就放出来照常挂）。没做 App Intents 扩展：App 没开着时系统会不会叫起它没实测，启动、醒来时都读
    `current`（**问不到当照常**：记着的「安静」不能一直卡着），读到之前按偏好里记的上一次（`Prefs.remindersFocus`，本机的、不注册默认值）。
    刘海岛插件没添加时耳朵挂不上，「挂图标」实际等于「先不提醒」，插件加上时重挂（`AppDelegate.applyFeatures` → `recheck`）——
    2026-11-27 产品体检 D1 起没添加时改成照弹轻提醒、不出声（见下面「产品体检 第 6 批」）。
    **没实测**：滤镜在自签不上架的 App 上出不出现在系统设置里、`current` 和关掉时那一次回调（HANDTEST 提醒手测 44–49）；
    构建产物里的 `Metadata.appintents` 已确认登记成 `FocusConfiguration`。
- **2026-11-18 修**：用户报刘海上的提醒「鼠标一移上去，提醒内容和『知道了』之间多出『延后 5 分钟』，把位置顶走，
  好几次点错」。原因：收着那一行只露第一个按钮，悬停换成通用卡片——第一行重排（说明挪到下面、「稍后」插在「知道了」
  左边、× 插在右边），卡片按内容重新定宽、以刘海为中线左右长，「知道了」跟着挪（截图自检里约 11 pt，没说明的更多），
  原来的左半边正好被「稍后」占了。改成挂着的那条（`Island.Content.isPinned`，`pin` 设）用自己的视图
  `IslandView.pinnedCard`：一弹出来两个按钮就并排露着（「稍后」灰底、「知道了」白底在最右，主次分开），收着、展开是
  同一个视图，展开只往下长出完整说明（行内的说明原地淡掉、位置空着），宽度只按第一行定（`CardLayout.firstRowOnly`），
  没有 ×（它就是「知道了」）；展开时不再记「刚展开 0.3 s 内的点击不算」（按钮不挪了，留着只会吞掉快点的那一下）；
  催促时指针在岛上不抖。`rowRoom` 改收按钮列表。别的带按钮的提示（存成文件的「在访达中显示 / 打开」等）没动：
  收着照旧只露第一个，悬停展开时那个按钮仍可能挪几到几十 pt（× 插在右边、卡片变宽）。截图自检 `reminders()`
  多了胶囊 / 刘海屏没说明的两对，并逐像素比刚弹出和悬停两张图里穿过按钮的那一行。手测「提醒手测」56、57。
- **第五轮体检（2026-11-18，拍板页 https://claude.ai/artifact/5S1NM4U7MNwxcHKGmVPW6d「全部按推荐」，第 2 批）**：
  - **E5 时钟变了**：`NSSystemClockDidChange` 只收明显往回调过的——记在将来超过 1 分钟的处理时刻收回到现在（差几十秒的对时不动），
    推到的时刻超过实际能推到的最远（`ReminderCenter.farthestSnooze` 65 分钟 = 一小时以内的倒数 + 推后 5 分钟）才截回，暂停最多 2 天
    （`ReminderState.pulledBack`）。原来一律截到 30 分钟，推后 1 小时的一对时就提前响。
  - **E6 暂停**：暂停期间间隔类同离开电脑（不响不攒），暂停到点（`ReminderState.endPause`）、手动恢复时从那一刻重新数；暂停着时菜单「下一个」
    不列间隔类。「暂停到明天」= 明天第一个时段开始（`ReminderCheck.pauseUntilTomorrow`：开着的、那天勾了的、设了时段的间隔提醒里最早的开始，
    只有一部分设了时段时取设了的里最早的，没有就 8:00；半夜之后、今天的还没到时是今天的），菜单上写到几点（「暂停到明天 9:00」，今天的只写钟点），
    岛上「提醒暂停到明天 9:00」（英文 tomorrow 小写，单独一句）。原来到 0:00 就结束、周六零点弹出工作日的提醒。
  - **E7 全屏自己收起**：倒数期间没人碰过键盘鼠标（系统空闲时间 ≥ 出来的秒数）、或会话切走 / 锁着屏（`InputBlock.isSessionAway`）时不算知道了：
    不是间隔类的收起全屏、挂到刘海岛上等处理（不再催）；间隔类照旧算处理了、重新数（`ReminderCenter.unattended`；评审：「休息眼睛」照做的人
    正好 20 秒不碰键鼠，挂到岛上会让锚点空着、之后不再数）。原来一次性的会就这样被删掉。
  - **第七轮体检 E15 快速切换用户**（2026-12-07）：原来只听锁屏 / 解锁，切到别的用户时照常响、状态屏在看不见的会话里进出。
    到点、催的时候「人不在」= 锁着屏或会话切走（`ReminderCenter.isAbsent`：`isLocked || InputBlock.isSessionAway`，现读），压着；
    另听 `NSWorkspace.sessionDidResignActive` / `sessionDidBecomeActive`，切回来同解锁（间隔类算休息过、重新数，压着的这会儿再看）。
  - **E13 换屏**：全屏和边框听 `didChangeScreenParametersNotification`，显示着就按现在的屏重摆（已有的挪过去、新屏补、没了的收），倒数、按钮
    状态、边框的呼吸都接着；换屏补的边框窄窗口排在已有的那几条后面（`order(.below, relativeTo:)`），不盖住刘海岛。
  - **U10**：全屏的说明改准（点不到后面的窗口、打不了字，↩ / Esc 收起）；间隔的时段能跨过半夜（结束早于开始 = 算到第二天，归开始的那一天；
    `Schedule.windowMinutes`，页头「比间隔还短」按它算；「到」下面一行「第二天」）。**各台都升级才能设跨半夜的时段**：编码只在跨半夜时多写
    `overnight`（别的提醒字节不变），0.8.0–0.10.0 同步时解了再编对不上、提醒这一类停下说先更新这台 Mac，不会把它收拾成 22:00–24:00 再推回来；
    没升级的那台导入设置文件、从备份恢复时，那一条在它自己那里退成到半夜（不传回来，同步那时已经停了）。非间隔类没有时段，照旧收拾成到半夜。
  - **评审另修**：过了点、此刻已经出了时段的间隔类不补响、从现在数交给下一个时段（`ReminderCheck.Result.rested`：从状态屏出来、时钟往前跳、
    醒得晚都走这里；推过的照响）。
  - 手测 `HANDTEST.md`「第五轮体检手测」19–34。
- **边框提醒关不掉**（issue #51，2026-11-24，0.10.2 用户报：边框亮着、刘海上没有那张卡，两次都在左右切屏时）：边框亮在每块屏上，能关它的
  却只有岛上那张卡（按钮、↩ / Esc、双指上滑），卡片看不见时就没路可走。没复现出切桌面本身把卡弄丢（岛和边框的窗口是同一套
  `collectionBehavior`），代码里找到的三条看不见的路一起修：① 刘海岛「全屏时藏起来」连挂着的提醒一起藏（`Island.hides` 纯函数，挂着提醒时
  整座岛不藏；设置里那一行 ⓘ 补「到点的提醒照常出现」）；② 卡片只摆在到点那一刻指针所在的屏上，人在另一块屏、那块屏被拔掉就找不到
  （`Island.followPointer`：指针换屏、屏幕变了时挪到指针那块屏，指针在岛上、键盘在它的按钮上时不挪）；③ 兜底：菜单栏「提醒」子菜单
  最上面列挂着的那条（灰字标题 + 知道了 / 稍后，`ReminderCenter.currentNotice`），不靠岛也关得掉。全屏方式盖在屏蔽层上，菜单栏点不到，
  它自己有按钮和 ↩ / Esc，不用这条。手测 `HANDTEST.md`「边框提醒关不掉」1–8。

- **2026-11-27 产品体检 第 6 批**（D1 C3 C4 P6）：
  - **D1 专注模式 + 没添加刘海岛**：「只在刘海上挂图标」时耳朵挂不上，原来到点的一直压到专注结束（「挂图标」实际等于「先不提醒」）。
    改成这一档没添加刘海岛时不压着、照弹轻提醒，**不出声、不升边框 / 全屏 / 状态屏、不催**（同录屏时，C11）——只对没开「专注模式时也照常
    提醒」的（`ReminderCenter.audible`），开了的照常响、照常升方式、照常催（评审）。只在一处认：`ReminderCenter.focusOutcome(_:islandAdded:)`
    （纯函数，岛是 `Island.hasExtras`）：holds 压着到点的、silent 静音、rests 间隔类歇着——**歇着照旧按专注模式开没开**（B6：没添加刘海岛时
    间隔类也不每 N 分钟静音弹一次，评审），专注结束时从那一刻重新数；刘海岛被移除时压着的照轻提醒的样子放出来（这时也不出声），
    `applyFeatures` 也调 `recheck`。设置 › 提醒「专注模式开着时」：没添加时这一档在菜单里灰着、菜单旁边一颗「添加刘海岛」
    （`PluginsPage.add(_, navigation: nil)`：添加了留在提醒页），「现在」那一行换成「到点的提醒不出声」，不再说「只挂在刘海上」。
  - **C3 知道了可撤销**：D7（知道了 = 删）不变。用户点的处理（岛上的「知道了」/ × / 上滑、全屏的 ↩ / Esc、耳朵卡片的知道了、倒数的
    「提前结束」、「稍后」时一起拿掉的错过的）拿掉了一次性提醒时，岛上「已从列表里拿掉」+ 标题 +「撤销」（带按钮的提示停 6 秒 ×「提示停多久」，
    不是打开类、不进那一张的列表）。撤销 = 原样放回（`Reminder.restoring`：原来的位置、同一个编号，已经有同号的、满 50 条之后的不放），
    处理到哪一刻、推到几点的记录一起放回（`ReminderState.records(of:)` / `restoring`：倒数上推后过再提前结束的，撤销后照旧推后的那个时刻响，评审），原样挂回去（到点的 / 错过的回到岛上，压着的回到耳朵上；这一下不出声、不升方式）。几条一起拿掉的一次全回来。
    进入状态屏算处理了的、全屏自己收起时只处理掉的间隔类不给。
  - **C4 启动器一句话建重复的**：「每天 / 每晚 / 工作日 / 周末 / 每周五 / 每周一三五 / 每月1号 / 每隔45分钟 / 每小时」和英文的 every day / daily /
    weekdays / every monday / weekly / monthly / every 30 min / hourly 认成详情页的草稿（`ReminderPhrase.repeating`：几点照写的、不挑上午下午，
    没写的 9:00、「每晚」20:00，只写了时段的（「每周五下午」）取那段的钟点、同一次性的 `periodHours`（评审）；间隔取详情页有的最近一档、时段用默认的 9:00–18:00；「每周」没写星期几是今天那一天）。启动器那一行
    「新建提醒：吃药…」+ 副标题是时间规则的摘要，↩（「在设置里确认」）推进 设置 › 提醒 的详情页，预填好、**还没存**（`SettingsNavigation.freshReminder`，
    「+」›「新提醒」也改走它），页头右边「添加」存进列表并退回，改一处也存（同原来）。认不出是哪种的（每隔一天、every other day）照旧提示去设置里建；
    `isRepeating` 补了「天天、每45分钟、weekdays、every monday、monthly…」，免得这几句被当成一次性的建出来；评审后收窄：「每」后面要跟着
    时间单位（「检查每一项」「把每一份合同签了」不算），天天 / 工作日只在开头，英文 daily / weekly / weekdays… 只在开头或紧挨着钟点
    （「send the weekly report」「in 30 min weekly sync」不算），`repeating` 先过它。列表满 50 条时启动器不推进、岛上说满了，详情页的「添加」
    也禁用；还没存的那一页不画「删除」。英文补「哪天几点」
    （`englishMoment`，规矩写在 `ReminderPhrase` 文件头：today / tonight / tomorrow、星期几、next，at 3、3pm、9:30、10:30am，tonight 8 = 20:00；
    光写一个数不算几点；sat / sun 不当缩写），和中文那条分开认、取先出现的。
  - **P6**：靠插件的几档没添加时灰着、行尾「添加」，不写说明：专注模式那一档（上面 D1）；详情页「提醒方式」分段里没有「进入状态屏」时（分段控件的
    一段灰不了），下面一行灰字「进入状态屏」+「添加状态屏」。倒数没有设置项，不动。合并插件不做。
  - 手测 `HANDTEST.md`「产品体检手测」49–54、58。
- **间隔提醒「有时候没响」（0.11.1，2026-12-17，`reminder-missed-wip`）**：用户「设置了 45 分钟，但是好像有时候没提醒」。计时本身没坏
  （挂钟算下一刻、`Task.sleep` 走连续时钟，醒来 / 改时钟 / 换日都再看一遍），漏掉的是被悄悄从头数了：锁屏、合盖、睡眠、切走用户不论多短都算
  休息过（屏幕 2 分钟自动熄灭加锁也算），点了「稍后」再锁一下屏「稍后」也作废；专注模式和开会（任何 App 开着麦克风，语音输入、发语音消息
  都算）期间间隔类歇着不数、结束那一刻从头数；锚点只在内存里，App 内更新、退出再开就从头数。用户三项都选推荐：
  - **离开满 5 分钟才算休息**：锁屏、睡眠（`willSleepNotification`）、切走用户时记下人从哪一刻离开（那时最后一次碰键鼠，`leftAt`），
    解锁、切回来、醒来时没锁着那一下（`cameBack`）离开满 `awayAfter` 才重新数（推到的时刻作废）；不到的接着原来的数，期间到点的回来就响，
    「稍后」留着。醒来还锁着屏的等解锁再算（自己醒的不算回来）。不碰键鼠 5 分钟照旧。
  - **专注模式 / 开会照常往下数**：`ReminderCheck.check` 不再管专注模式，间隔类到点照样给出来，压不压着由 `heldBack(holds:rests:)` 定
    （间隔类看 rests、别的看 holds）——到了点的进 `heldFired`（「只在刘海上挂图标」时同样挂在耳朵上），结束时照轻提醒的样子补一次、
    响一声（`releaseHeld` → `ReminderCheck.released`），之后从处理的那一刻数；结束时已经出了时段的不补、交给下一个时段；期间没到点的
    照原来的时刻响。没添加刘海岛（D1 silent）时间隔类照旧压着、不每 N 分钟静音弹一次，一次 / 每周的照旧静音弹出来。B6 的「结束时从头数」作废。
  - **重启接着数**：退出时（`applicationWillTerminate` → `rememberCounting`）把每条的锚点连规则记进 `ReminderState.counting`
    （这台电脑的状态，只在退出时写、打开时读一次就清；可选字段，旧版本读得了）；不到 5 分钟又打开的接着数（`resumed`：规则没变的、退出时
    在数的），推到的时刻也留着；关得更久、闪退没记下、时钟往回调过、退出时人已经离开的照旧从打开那一刻数。
  - 另修两个小 bug：17:59 该响的计时器 18:00 过一点才醒时被当成「出了时段」悄悄跳到第二天（晚 `lateLimit` 以内照响）；时钟往回调时
    间隔的锚点没跟着收回（往回调一小时，下一次晚一小时）。
  - 日志（`reminders`）记离开 / 回来几分钟、接着数还是重新数、专注模式里压着 / 补了几条，下次「没响」能对着查。设置 › 提醒、详情页的说明
    改成「离开电脑满 5 分钟（锁屏、睡眠、没碰键盘鼠标都算）算休息过了」。单测 `quietPeriodKeepsCountingAndMakesUpOnce`、
    `resumesCountingAfterQuickRelaunch`、`lateIntervalOutsideWindowWaitsForNextWindow` 加了一段。手测 `HANDTEST.md`「间隔提醒有时候没响」。
### 专注模式（0.10.0，2026-11-17）

- 用户 2026-11-17：「系统的专注模式也要自动认出来，像 Alcove 那样在刘海上显示，提醒在任何专注模式下都自动只挂图标」，中途加「alcove 的功能
  尽量对齐」「不只是专注模式，其他功能也看一下」。拍板页 https://claude.ai/artifact/7XAhtx3TEY8AJkJyiHcVE2（源文件 `macos/build/research/focus-2026-11-17/page/`），
  **用户回「全部按推荐」**。
- **怎么读（A1）**：系统日志。donotdisturbd 每次切换写一行 `Did receive state update, will handle; stateUpdate=<DNDStateUpdate …; state: <DNDState …;
  activeModeConfiguration: <… mode: <DNDMode …; name: 午睡; modeIdentifier: …; symbolImageName: headphones; tintColorName: systemIndigoColor; …>;
  activeModeIdentifier: …>; previousState: …`（关掉时编号是 (null)；整行在 1062 字处截断，新状态完整、previousState 常缺后半截）。
  `Shell/SystemFocus.swift` 常驻 `/usr/bin/log stream --style ndjson --predicate 'subsystem == "com.apple.donotdisturb" AND category == "ServiceProvider"
  AND eventMessage BEGINSWITH "Did receive state update"'`，起来时 `log show --last 7d`（issue #79 起改 2d，见下）同谓词拿最后一条当「现在」。实测（本机 27.0）：常驻 90 秒
  CPU 0.01 秒、约 4 MB，logd 量不出差别；往回查 7 天空闲时 2 秒、CPU 1.2 秒（评审时机器忙，9 秒）；自定义模式有名字、图标、颜色，系统自带的名字是英文（按编号翻）。
  - 没选的：② 同 Alcove 在进程内用私有的 LoggingSupport（它的公开字串里有 `OSLogEventStream`、`activeModeIdentifierRegex`）——私有接口；
    ③ 完全磁盘访问读 `~/Library/DoNotDisturb/DB` 的两个 JSON；④ 只用滤镜。公开的 `INFocusStatusCenter` 走不通：要 Communication Notifications
    这个写在描述文件里的 entitlement，Apple Development 签名带描述文件的 App 只能在登记过的 Mac 上打开（推断，没注册 App ID 去试），而且只给开 / 关。
  - **读不到**（log stream 起来不到 10 秒就退出、连着三次：不是管理员账户 log 不让读之类；它一起来就先写一行「Filtering…」，
    所以只看活了多久）：`isReadable = false`，刘海上不出、提醒只剩滤镜，设置两页各一行橙字。往回查失败只记日志。苹果改了写法时
    stream 照样跑、一行都认不出：等于一直没开专注模式。日志里没见过的符号名（「工作」写的 `person.lanyardcard.fill` 在 macOS 上没有）换成意思相近的 / 月亮。
    往回查只有 7 天：查不到切换时留着偏好里记着的那个；偏好里也没记着的（更早开的、头一次用）认不出来，下一次切换才知道（ponytail）。
    每次起 stream（包括断了重起）都往回查一次，按「第几次」（`round`）认，stop 之后、上一次的结果和缓冲着的行都不算（评审）。
    App 退出时 `terminate` 当场停掉 log（任务取消来不及走到停子进程，评审：原来会留给 launchd）；闪退时留给 launchd、下一次切换写日志时
    管道断了才退。只认 ndjson 里 `userID` 是自己的（快速切换用户时别的用户的 donotdisturbd 也看得见；`getuid()` 登进 mac-native §3）。
  - **谁要它才跑**（`SystemFocus.apply`，同 SystemNotices）：刘海岛插件添加着且「在刘海上显示专注模式」开着，或者提醒开着且「专注模式开着时」不是照常。
    现在的模式记在 `Prefs.focusMode`（本机的，不注册默认值）：刚启动、往回查的两秒里先按它，提醒别在这一下把压着的弹出来。
- **刘海上（B1，默认开）**：开、关、换模式时贴着刘海两边出 2 秒（`Island.Level` 的 `.focus`，同耳机、电源那种提示）：左边模式的符号（模式的颜色）+ 名字，
  右边「开 / 关」（关掉时都是暗白）；每侧照名字量多宽（`Level.wing`，最窄同音量提示 90、最宽 160 截尾；形体和跟边走的 `EdgeRide` 都按它算）。
  起来时读到的「现在」不提示；锁着屏时切换的不补。没刘海的屏上是一行胶囊。VoiceOver 念「专注模式「…」已打开」。
- **提醒（B2）**：设置 › 提醒「专注模式开着时，到点的提醒」（`Prefs.remindersDuringFocus`，默认只在刘海上挂图标，跟着设置导出、同步）对任何专注模式都算；
  滤镜的默认值改成「跟着 Kitty 的设置」（`ReminderFocusStyle.follow`，= 这个模式没另选，关掉时系统送来的也是它），另选了的以滤镜为准
  （`ReminderFocus.effective`，单测锁住）。单条的「专注模式时也照常提醒」照旧最优先。
- **2026-11-18 装上测试包后用户：「刘海上出来了，但是会消失，alcove 好像是一直展示的」**：加「开着时一直挂在刘海上」（默认开）——开着专注模式时
  一个活动（`Activity.Kind.focus`，最不要紧，放歌、倒数、录制时让给它们；没刘海的屏上不进菜单栏那一项，系统自己有专注模式的图标）：左耳模式的
  符号（模式的颜色），点开是卡片「勿扰模式 · 专注模式开着」+「专注模式设置…」。卡片圆底用活动自己的颜色（`Content.tint`，日程的日历颜色同）。
  Alcove 的字串里有 `focusStatusSymbolContainer`、`isFocusStatusSymbolVisible`，对得上「一直显示」（推断）。
- **第 2 批：Alcove 另外几项专注模式的设置**（设置 › 刘海岛「专注模式」那一节，都默认关，「在刘海上显示专注模式」关着时变灰、也不起作用）：
  睡眠模式刚打开时响一声（系统的「Purr」，录屏 / 录音时不响；`Mode.isSleep` 认编号里的 sleep、`bed.double` 符号、英文名 Sleep）；
  正在播放的右耳跳动条换成模式的符号和颜色（`Island.focusMark`，SystemFocus 在变了、偏好变了时更新；任何专注模式都换，Alcove 能只选一个
  模式——日志里只见过切换到的那几个，列不全，ponytail）；专注模式开着时不弹电源 / 电量低 / 耳机 / 网络的提示（`SystemFocus.quietsNotices`，
  SystemNotices 四处看它；低电量的门槛照样记下，不在结束后补弹）。音量、亮度键的提示照常（键是用户自己按的）。
- **第 3 批：拍板页 C 节「这次做」的四样**（都默认关）：
  - 整点报时（C8，「日程」一节；`Shell/Chime.swift` 的 `HourlyChime`：一个任务睡到下一个整点，连续时钟，醒来时晚了 1 分钟以上的不响）；
  - 日程开始时响一声（C9，「下一个日程」开着才能开；`NextEvent` 记着挂在刘海上的那一条，到开始那一刻 refresh 时响，`isStarting` 只认 1 分钟以内）；
  - 提示音都走 `Chime.play`：系统自带的 Tink / Glass / Purr，录屏 / 录音时不响，开着专注模式时只有睡眠那一声响（整点、日程算打扰；
    这两样开着时 SystemFocus 也读，`wanted(chimes:)`）；
  - 低电量模式打开 / 关掉（C14，「系统提示」一节；`NSProcessInfoPowerStateDidChange` 交主队列，样子同专注模式的开 / 关：
    `Island.Level` 的 `.focus` 改名 `.toggle`，黄色电池 +「低电量模式」+「开 / 关」，3 秒）；
  - 截图、录屏时不显示刘海岛（C17，`Island.hidesFromCapture` → 窗口 `sharingType = .none`，同触发角的面板；**没实测**系统截图 / 录屏、
    本 App 的截图里是不是真没有——开发机的命令行没有屏幕录制授权，HANDTEST 里人看）。
- **第 4 批：拍板页 C 节「以后」里不要授权的几样**（用户 2026-11-17「其他功能麻烦也看一下」；默认都和原来一样）：
  - 提示停多久（C20）：短 0.6 / 标准 1 / 长 1.8 倍（`Island.DwellLength`、`dwellScale`；进行中的不算）；停在刘海上多久展开 0.3 / 0.6 / 1 秒
    （`Island.hoverDelay`，「停在刘海上自动展开」开着才能选）；
  - 音量 / 亮度提示（C13）：停多久 1 / 2.2 / 3.5 秒（`levelStay`）、细条用强调色、细条旁边写百分比（细条从 68 缩到 40、右边 30 宽的 11 pt
    百分比，每侧仍 90）。Alcove 另有的「速度」（即时 / 快 / 平滑）、「三种进度条样式」没做：我们的提示只有一种出场动画，细条两种颜色够了；
  - 电量低时写还能用多久（C15）：`IOPSGetTimeRemainingEstimate`，算出来了才写「还能用约 25 分钟」，两边照这句话加宽（`SystemFocus.wing(extra:)`）；
    拔掉电源那一下系统多半还在算，不写；
  - 正在用放歌的 App 时刘海两边不显示正在播放（C5）：`NowPlaying` 看着前台 App 换了重画一次，前台是放歌的那个（浏览器里的视频按上级 App 认，
    `isSource`）时 `onWings` 为假；卡片照样轮得到。
  - 2026-11-27 产品体检 D4：「提示停多久」「全屏时藏起来」「截图录屏时不显示」挪到 设置 › 通用「提示」一组，不随刘海岛插件（插件没添加
    时也生效：`applyIslandFeel` 去掉 `Feature.island.isOn` 的限制；偏好键照旧 `island…`，不迁移；登记换成 `generalNoticeLength` 这三项；
    第三行改名「截图、录屏时藏起来」，行名不提刘海岛）。全屏时藏起来原来只认刘海屏，改成每块屏都认、看岛的窗口在哪块屏
    （`Island.fullScreens`、`hides(screen:fullScreens:…)`），没刘海的 Mac 也起作用（程序坞在别的屏上时认不了，同原来）。
    出错默认停 6 秒（原来 3）、带说明的警告 4 秒（原来 2），`Island.dwell`；指针停在岛上照旧不走。
- **第 5 批：日历（C10，「日程」一节，都默认关）**：用日历的颜色（`Entry.color` = `EKCalendar.cgColor`：耳朵、卡片上日历符号的颜色
  `Activity.color`，那一张月历旁今天的日程行首一个小圆点）；显示已拒绝的日程（`pick` / `today` / `busyDays` 的 `declined`）；月历上标出有日程的
  日子（`Agenda.busy`：那一张打开时多读这一个月，跨天的每天都算、结束在零点整的不算第二天）；选择日历（有「日历」授权时列这台 Mac 的日历，
  关掉的编号存 `Prefs.islandHiddenCalendars`——编号只在这台 Mac 上有意义，不注册默认值、不导出不同步；都关掉了就不读）。偏好变了 `NextEvent.apply`
  比一下 `filterKey` 重读。
- **第 7 批（一部分）：描一圈细边**（Alcove 1.7 的对比描边，默认关）：刘海屏上形体的发丝线从 0 改成白 22%（`Island.outlined`），
  收着时形体藏在真刘海后面、看不见。
- **2026-11-18 用户在场跑了探针**（`build/research/focus-2026-11-17/probe/`；装着的还是旧的 0.10.0，没看到刘海提示，后来装了测试包、看到了）：
  - 勿扰开关四次，log stream 都在 4–15 ms 内收到；老的分布式广播 `_NSDoNotDisturbEnabledNotification` 一条都没有。专注模式滤镜在系统设置里**出现了**
    （Kitty Tools「Due reminders」三个选项，预选「Only show an icon on the Notch」）——那时装的是旧包，没有「跟着 Kitty 的设置」那一项。
  - 正在播放（npdump，签成 com.apple. 才读得到）：「音乐」31 个字段、32 个命令；Chrome 视频 14 个字段、5 个命令。**倍速**：音乐的 #19 关着、Chrome
    没有，**不做**；**音质标签、Explicit**：字段里没有，**不做**；**拷贝链接**：音乐只给商店编号，链接要带账号的地区（cn 能开、us / jp 404），读不到地区；
    浏览器 / Spotify 要新的自动化授权、还得按标题猜是哪个标签，**不做**；**收藏**：音乐的「Like」命令关着，但它的 AppleScript 有 track 的 `favorited`，做。
  - 全屏（fullscreen）：Safari 全屏 26 秒——前台窗口从刘海下沿到底、和屏一样宽（1710 × 1074），程序坞那扇窗口不在；放大的窗口到程序坞上沿、程序坞在；
    菜单栏那层窗口全屏时照样在；`currentSystemPresentationOptions` 只管本 App；换桌面的通知探针里没收到（不是完整的 App）。
- **最后一批（2026-11-18）**：全屏时藏起来（C18，默认关；`Shell/IslandFullScreen.swift`：`CGWindowListCopyWindowInfo` 按上面的认法，换桌面、换前台 App
  时看，0.8 / 1.6 秒后再看两次；藏起 = 窗口透明 + `isSuppressed`；**程序坞自动隐藏时放大到底的窗口可能被当成全屏，没实测**）；正在播放的颜色（C4 的一部分：
  封面的颜色 / 强调色 / 白色，`Island.MediaColor`、`NowPlaying.tint`；Alcove 的渐变没做）；播放卡片上的收藏（C7，默认开、只在放「音乐」时出：
  `NowPlayingFallback.musicFavorited` / `toggleMusicFavorite`，AppleScript `favorited of current track`，读之前看 `canAutomate` 不弹框，点了才可能弹授权）。
  游戏时藏起没单独做（游戏多半全屏）。
- **issue #79（2026-12-09）「刘海一直显示专注模式开着，其实已经关了」**（报告人：手机睡眠专注早上自动结束、Mac 也同步关了，刘海上还挂着；
  退出 Kitty 消失、重开又出来；用户自己也碰到过多次）。本机系统日志找到的根因：① 系统只给 donotdisturbd 的日志留 2 天
  （`/System/Library/Preferences/Logging/Subsystems/com.apple.donotdisturb.plist` 的 `TTL Default = 2`，`log show` 的 TTL 列也是 2），
  再早的是东一段西一段删的——本机 12-01 22:00 定时勿扰的「开」还在、第二天 08:20 的「关」已经没了；原来起来时往回查 7 天拿最后一条，
  会拿到一条早就结束了的「开」。② 往回查在机器忙时超过 60 秒（本机 2026-12-09 11:26 启动时实测超时，记「focus: log show failed」），
  查不成就沿用偏好里记着的那个，重开多少次都一样。③ 常驻的 log stream 一旦漏了「关」（同步来的那一下具体怎么漏的没抓到样本），
  之后没有任何东西纠正，要等下一次切换。修法（`SystemFocus`）：每条「开」的新状态里有系统排好的结束时刻 `userVisibleTransitionDate`
  （定时的有，本机实测；「1 小时」、手机睡眠时间表推断也有，「直到关闭」推断是 (null)；NSDate 描述、一律 UTC），记成 `until`（偏好 `Prefs.focusUntil`，本机的、不注册默认值）；
  起来时、往回查完、到点复查都走纯函数 `SystemFocus.resolve`：查到了按最后一条，没查到 / 查不成按记着的，开着的过了 `until` + 60 秒
  （`grace`：donotdisturbd 到点几秒内写那一行，醒来补写也晚几秒）就算关了；开着的模式到了 `until` + 60 秒（连续时钟，睡着时也走）还没听到下一条，
  就再往回查一次（`expire`）。往回查只查 2 天、查不成隔 30 秒和 2 分钟各再试一次；读 `log show` 输出挑最后一条的 `latest(in:)` 拆成纯函数。
  单测用本机原样的日志行（`SystemFocusTests` 的 issue #79 一节）。ponytail：「直到关闭」的没有结束时刻，漏了它的「关」、往回查又查不到时
  还是会挂着到下一次切换；没拿到「手机同步来的关」的原样日志（本机留着的 2 天里手机没切过），HANDTEST「issue #79」第 1 条真机看。
- **issue #120（2026-12-28，0.12.1）「全屏时藏起来」开着，普通桌面点刘海没反应**（报告人：27.3.1、简体中文、程序坞自动隐藏、窗口放大到底）。
  两件事：① `IslandFullScreen` 按窗口列表里的名字 `Dock` 认程序坞，而那个名字是 App 的本地化名字（27.3 的 `Dock.app` 译名表：
  简体中文「程序坞」，阿拉伯语、希伯来语也不是 `Dock`，别的语言都是），「程序坞在就不算全屏」整条失效。改成按 `com.apple.dock`
  此刻的进程号认，每次现查，一个都查不到（正在重新打开）不算全屏；从窗口列表原样到判定抽成纯函数 `isFullScreen(info:dock:…)`，
  单测 `dockIsKnownByProcessNotName` 用报告人的数。便签窗口、菜单栏收纳那张静止图用同一个函数，一起变对。
  ② 程序坞自动隐藏、这会儿藏着时，它那扇窗口不在屏上的列表里（报告人的另一次采样；苹果开发者论坛 860305 也有人这么说，只看到搜索摘要），
  放大到底的窗口和全屏一个样子。Apple 没有公开接口认别的 App 全屏没有（论坛 792917 里苹果的人说只能按位置估）。用户 2026-12-28 同意加
  私有的 `CGSCopyManagedDisplaySpaces`（只读、不要授权，DynamicNotch 同一个做法；`WindowServer.isFullScreenDesktop`），`IslandFullScreen` 改成：
  - 这块屏是全屏的桌面（type 4；左右分屏照 DynamicNotch 也是 4，没在本机量过，报的是别的就按认不出走）→ 就是全屏，不看窗口。程序坞在别的屏上、前台 App 在另一块屏上时也认得了
    （原来都不算）：外接屏放着全屏视频、人在笔记本屏上干活，外接屏上的提示照样藏。
  - 普通桌面（type 0）→ App 自己铺满整块屏、不进系统全屏的（一部分游戏、播放器）仍按窗口认，但要连菜单栏 / 刘海那一条也盖住。
    让开刘海那一条的认不出，和放大到底的窗口一个样子。
  - 认不出（接口没了、格式变了、找不到这块屏；「显示器具有单独的空间」关着时几块屏共用一项「Main」、又是全屏的，说不出是哪一块）→ 退回只看窗口。
  - 切桌面过渡中（2026-12-28 本机 27.3 量的，用户自己动手全屏）：普通桌面报 0、全屏报 4，进出各有约半秒对不齐——进去时先报 0，
    但前台已有一扇盖满整屏的窗口、程序坞不在，算全屏；出来时 4 多留半秒，变回 0 时程序坞已经在了。中间只翻一次，不来回闪；
    换桌面时看一次、0.8 / 2.4 秒后再各看一次，最后一次在过渡之后。
  - 便签窗口（叠在那块屏的全屏上还是自己能全屏）跟着「那块屏」走，前台在另一块屏上也不会把人切出全屏；菜单栏收纳的静止图本来就要菜单栏露着才盖。
  单测 `desktopKindDecidesFirst`、`managedDesktopsAreReadDefensively`、`enteringAndLeavingFullScreenFlipsOnce`（量到的五帧）。
  同类写法查过：`Window Server`（没有 App 包，不翻译）、`WindowManager`（各语言的译名都是它自己）按名字认没问题。
- **第 2 批到最后一批的独立评审（2026-11-18）**，修了：全屏时藏起原来整扇窗口透明——摆到外接屏上的提示、快捷键叫出来的那一张（看不见却拿着键盘）、
  音量 / 亮度提示都看不见了：改成只在窗口摆在刘海屏上、不是那一张、不是音量 / 亮度提示时才透明（`Island.hidesNow` / `syncFullScreenAlpha`），
  藏着时 `track` 不接鼠标；刘海岛插件移除后这两样（全屏时藏起、截图时不显示）不再生效；程序坞那扇窗口在别的屏上时一律不算全屏（认不了）；
  整点报时醒早了几十毫秒会把同一个整点响两遍（从上一个整点之后算下一个）；一直挂着的专注模式活动只在模式变了时设（原来偏好一变就重设、卡片
  反复重画）；专注时不弹系统提示也不再丢 10% 的电量提醒；自己颜色的圆底上亮色（黄、薄荷绿）换深色符号（`IslandLeading.ink`）；设置页给了
  「日历」授权后「选择日历」当场出来。
  不做：选在哪块屏显示、刘海宽高微调（C19）——我们只在刘海屏上画岛、别的屏用菜单栏那一项（定过不画药丸），宽高直接取系统给的刘海区域，
  没有要微调的模拟刘海。

### 刘海岛显示在主显示器（2026-12-08）

- 用户 2026-12-08：「刘海岛增加一个在主屏幕启用的设置吗，这样外接显示器也可以显示刘海岛，类似 alcove」。拍板页
  https://claude.ai/artifact/EnChJxeo1yP6LLoGKeuwgR（源文件在会话共享笔记 `island-display-2026-12-08/decisions.html`），13 项 A1–C6，
  用户「全部按推荐」。**重开了 11-18 的 C19**（「不做选在哪块屏显示、定过不画药丸」）；和 11-12 H1 的顾虑（常驻的胶囊盖住窗口）不冲突的
  前提：画出来的刘海只在菜单栏那一条里、和菜单栏一样高，空闲时不画。调研：Alcove 的问题仓库已经关了，只读得到更新日志（1.7.9），
  它和 boring.notch、Atoll、NotchNook 都在往「平时不显眼、悬停才出来」走，一直挂着的假刘海被抱怨挡内容、挡菜单字。
- **设置**（A1–A3）：设置 › 刘海岛 最上面「显示在」：有刘海的屏（默认，原来的样子，升级、新装都不变）/ 主显示器（`NSScreen.screens.first`，
  系统设置 › 显示器里「用作主显示器」的那块）。`Prefs.islandDisplay`（`Island.Display` 的 rawValue），注册默认值、照常导出，进
  `SettingsSync.localKeys`（跟着这台 Mac 接的显示器）；归刘海岛插件，没添加时不算数。没有家时这一组里还有「打开刘海岛」的快捷键。
- **家**（`Island+Notch.swift`，`Island.home(display:screens:fullScreens:)` 纯函数 + `rehome()`）：耳朵挂哪、点 / 停 / 下滑认哪一块。
  有刘海的屏 = 第一块有硬件刘海的；主显示器有硬件刘海就用它，是系统灵动岛（C1）、菜单栏不到 20 高（自动隐藏，C3）、前台全屏（C2）时没有家，
  活动照旧进菜单栏右边那一项（B4），否则画一个。主显示器模式下内建屏的真刘海不认点和停（C4）。屏幕变了、「显示在」变了、插件添加 / 移除、
  主显示器进出全屏（主显示器模式下一直看 `fullScreens`；「全屏时藏起来」关着时提示照常）时重算，耳朵露着就挪过去（C5）。
- **画出来的刘海**（B1–B3）：几何照旧是 `.notch(width: 180, height: 菜单栏高)`，`Island.drawnNotch` 标着；耳朵、鼓起、提示、卡片、那一张、
  音量提示都同刘海屏，收起缩成顶边上的一条线（`IslandGeometry.tucked(drawn:)` 高 0）；「坐在刘海里」只在硬件刘海上做。提示照旧跟着指针，
  在家那块屏上照家的样子摆（`place`），弹在别的屏上的收起后挪回家（`placedAtHome`；原来是「几何是刘海就不挪」，提示弹在内建屏的真刘海上时
  会把耳朵留在那里）。设置的悬停预览、插件介绍和引导里「点刘海」的说法跟着有没有家走（`Island.hasHome`）。
- **晾衣绳**（C6）：问 `Island.notchZone(on:)` 要刘海那一块——家那块屏照家的（画出来的也算），别的屏只认硬件刘海；绳子中间照它留空，
  指针停在那一块上归岛、绳子不滑下来。主显示器全屏时没有家，绳子中间回到至少 220。
- 单测 `IslandExcerptTests.homeFollowsDisplaySetting` / `drawnNotchTucksIntoTheTopEdge`；截图自检 `islandDisplay()`（垫一条假的菜单栏，
  图以 island-drawn- 开头）、settings-island-*；手测 HANDTEST「刘海岛显示在主显示器」。开发机只有内建屏，外接屏上的真样子靠手测。
- **空闲时也显示**（2026-12-14，用户手测：选了主显示器后「主显示器不会展示，需要鼠标 hover 才会出现」，问过之后要一个开关）：
  设置 › 刘海岛「显示在」下面一行（`Prefs.islandIdleNotch`，默认关 = B1 不变；同「显示在」不同步、照常导出；只在选了主显示器时能拨）。
  打开后家是画出来的刘海时窗口一直留在家里，收着是刘海那么大的一块黑（`Island.isShowingIdleNotch`、`refreshIdleNotch()` 同
  `refreshWings` 的写法；`IslandGeometry.tucked(solid:)` 给 180 × 菜单栏高），鼓起、耳朵、提示从它长出来，收起回到它；主显示器全屏、
  菜单栏自动隐藏时没有家，照旧不画。截图自检 island-drawn-idle*、settings-island-main*，手测 HANDTEST「刘海岛显示在主显示器」16–18。
- 不做（拍板页「这次不做」）：所有显示器都显示（2026-12-30 做了，见「刘海岛在所有显示器上显示」）、指定某一块显示器、鼠标所在的屏、假刘海宽高微调、外接屏的亮度键。

### 刘海岛在所有显示器上显示（2026-12-30，0.12.1）

- 用户 2026-12-30「先做多块屏」，方案说完「开始」。设置 › 刘海岛「显示在」第三张缩略图「所有显示器」（`Island.Display.all`），默认不变；同「显示在」
  不同步、照常导出。每块屏的规矩同「主显示器」：有真刘海用真的，没有就画一个，系统灵动岛、菜单栏藏着、全屏的那块不算；哪块都不行时活动回菜单栏那一项。
- **能鼓起、能展开的岛还是只有一座**（`Shell/Island+Echo.swift`），指针到哪块屏它就挪到哪块屏（`followHome`，鼠标移动、拖着文件时查）；开着提示、
  卡片、鼓起、正在缩回时不挪，刘海下面垂着的歌词、歌名跟着走。别的屏上各一份**副本**：一个摆出来的岛（`isStaged`）+ 自己的窗口，只画收着的样子
  （刘海两边的活动、「空闲时也显示」），不接鼠标、不出提示、不让读屏念。真的岛盖着的那块屏上副本透明、内容照样跟着更新；换屏时先亮出留下的那份、再挪走真的。
  没选每屏一座完整的岛：提示、卡片、键盘、拖放都只该有一份，别家那样做踩过提示、按钮残在另一块屏上（Atoll #877）、拔掉显示器窗口还留着
  （boring.notch #363）、一块屏的坐标用到另一块上把内容挤没（Atoll #931）。
- `Island.homes(display:screens:fullScreens:)`（纯函数，原来的 `home(…)` 只交一块）给出算家的几块屏，`pickHome` 挑岛这会儿归哪块：开着就不动，否则
  指针那块、原来那块、主显示器。
- 单测 `IslandExcerptTests.everyDisplayGetsAHome`、`IslandActivityTests.echoesMirrorTheRestingIsland`；截图 settings-demo-island-*；
  手测 HANDTEST「刘海岛在所有显示器上显示」。
- 2026-12-30 接上 Mi Monitor（1920 × 1080，在右边）看过本地包：两块屏同时画、条一起跳；来回换屏十几次，每块屏上一直有一份亮着；在哪块屏就在
  哪块屏展开，按暂停另一块屏的封面跟着变暗；拔掉 0.2 秒内收干净，插回来 0.1 秒又有。合盖、全屏、上下摆、拖文件没试。

### 刘海岛的跳动条跟着声音跳（2026-12-30，0.12.1）

- 用户 2026-12-30「音乐波形这个也做」，看过实机试验的结果（下一条）后定「音乐波形默认就开启，之前的动画就不要了」：设置 › 刘海岛 › 正在播放
  「跳动条跟着声音跳」（`Prefs.islandLiveBars`，默认开；跟着这台 Mac 的授权，不同步、照常导出）。原来一直来回弹的假动画删了——听不了的时候条就摆着不动，不拿假的顶上。
- **代价，用户知道**：听着的时候系统在屏幕角上一直挂着录音标记，停了约 2 秒才消失，没有公开的办法去掉。所以只在真放着歌、屏上真有条在画时听：暂停、
  锁屏、熄屏、减弱动态效果、全屏藏着、没上耳朵时都停（`IslandBarsView` 自己登记，`AudioLevels.settle` 对一遍；换卡片、换屏那一下多等一秒，不关了又开）。
- **怎么听**（`Shell/AudioLevels.swift`）：系统的 process tap（`AudioHardwareCreateProcessTap` + 只装着它的私有聚合设备），只听放歌的那个 App——报上来的
  进程、App 自己、和住在它包里的辅助进程（`pick`，浏览器、Electron 出声的是它们），连着音频的进程一变重新对。**授权框在建 IOProc 那一步弹，不点那一步
  不回来**（本机实测 3.5 秒）：开、关都是 `@concurrent`，一次只做一件。
- **授权查不了**：没给时系统不报错，照样每秒回调 94 次、全是零。认法是「连着 5 秒全是零」（`AudioLevels.Silence`）：听着听着哑了的重建一次；
  还是静的，看这台 Mac 上以前听到过没有（`Prefs.islandBarsHeard`，不注册默认值）——听到过就是给过授权，慢下来（一秒看 4 次）接着听、一出声条就跳；
  从来没有的停手、换歌再试。原来一律停手，静音看视频、中途打开声音时条要等换歌才动（同日用户「修掉它」）。这次打开 App 以来一声都没听到过时，
  设置里那一行下面出橙字和去系统设置的按钮（`hearsNothing`）；放歌的 App 静着音也是全零，所以橙字不写死是没授权。
- **怎么画**（`Shell/AudioBands.swift`，纯函数）：五个带通滤波器在声音的线程上一个样本算五段（SIMD，不分配；一秒的声音约 1 ms），主线程一秒取 20 次；每一段
  只和自己最近最响的时候比（轻的歌一样跳），低音在正中、越高越靠边；两拍之间由图层动画补。不用 FFT：条只有五根。几个数是拿系统自带的铃声离线调的。
- **蓝牙耳机上放 Spotify 时不听**：别家踩过，开着 tap 捏一下耳机会变成叫 Siri（Atoll #661，只有 Spotify 这样；它的 #841 想改成蓝牙一律不听，没合）。
- 单测 `AudioLevelsTests`；实机自检 `AudioLevelsTests/liveListens()`、`liveComesBackAfterSilence(startsSilent:)`（`TEST_RUNNER_KITTY_LIVE_BARS=1`）；手测 HANDTEST「跳动条跟着声音跳」。
- 实测（2026-12-30，27.3，Dev 版身份、内建扬声器放系统铃声）：授过权以后 0.5 秒出第一拍；听着时整个进程占一个核的 2.5%（-O；调试版约 10%）；不听了
  录音标记两秒内消失。真的歌、耳机、浏览器还没试，在 HANDTEST 里。

### 刘海岛的文件暂存（2026-12-19，0.12.0）

- 拍板 S1–S3、E3 用户「全部按推荐」（原来写着暂存架「以后再说」，见「刘海岛扩展」）。对标 NotchDrop（MIT，只借「怎么认拖着文件靠近刘海」
  的思路，没拷代码）。代码 `Shell/IslandShelf.swift`（架子、画面）+ `Shell/Island+Shelf.swift`（监听、接拖放、那一排上的操作），
  单测 `IslandShelfTests`，截图自检 `islandShelf()`（图以 island-shelf- 开头），手测 HANDTEST「刘海岛的文件暂存」。
- **放进来**（S1）：拖着文件靠近刘海（家那块屏的刘海——硬件的、画出来的；没有家时是主显示器菜单栏正中一块 200 宽；两边各放宽 32、
  往下 24，`IslandShelf.isNear`），岛开出只有暂存那一格的那一张（`openBoard(dropping:)`、`shelfOnly`），虚线框「松手放进暂存」，
  拖到岛上亮成强调色；松手放进去后那一格原地换成架子那一排，指针离开 1.5 秒收（同那一张；指针从没进过那一格、又不在刘海附近
  也是 1.5 秒收，不然一直挡着菜单栏）；松开没放进来就收。那一张本来开着时
  它的暂存那一块变成那一格，放进去照旧开着。岛上挂着带按钮的提示、挂着的提醒、活动的卡片、键盘在岛上、框选 / 启动台 / 状态屏 / 全屏藏着
  时不顶上来；只是告诉你一声的提示照样顶掉。**认法**：本 App + 全局监听只看按下 / 拖动 / 松开；按下时记拖放剪贴板的 changeCount，
  指针进了刘海附近才去问它（变过、里面有文件地址才算；拖窗口划过时最多每 0.1 秒问一次）。窗口照 hover 那一套只在指针落在形体上时接鼠标
  （接住拖放），平时点穿；宿主 `IslandHost` 登记 `.fileURL`、自己接 draggingEntered / performDragOperation（岛不用 SwiftUI 的 onDrop）。
  只收文件地址：邮件附件、照片这类「文件承诺」不收（要拷进来，违反 S3）；临时目录（`NSTemporaryDirectory`，含晾衣绳 / 截图
  缩略图拖出来的 `ShotShelf.dragDirectory`）里的一次性副本也不收。本 App 自己的窗口拖出来的大概率认不出（拖放会话在嵌套的
  跟踪循环里，本地监听收不到拖动），认不出就算了。监听只在刘海岛插件添加着、「文件暂存」开着时装；插件介绍的「后台」那句写明了。
- **那一张上那一排**（S1）：快捷动作下面一块（空着是一句「把文件拖到刘海上暂存」，没刘海的屏是「菜单栏正中」）：32 pt 图标 + 文件名
  的格子（宽 56），放不下横着滚（系统的滚动视图，截图自检里数过不经过岛宿主的滚动拦截）；行尾共享全部、清空（中性的 ×：只是从架子上
  拿掉、文件不动，不算危险，mac-whisker §3；收起那一张、岛上说一声带「撤销」放回去；放进来之后 0.3 秒内不算，× 正好在指针下）。
  格子上盖一块真视图（`ShelfGrip`）：点一下收起那一张、用默认 App 打开（没选快速查看：岛不当 key，快速查看面板要响应链）；右键 /
  ⌃ 点按：打开、在访达中显示、共享…、移除（中性）。从那一排上点了东西收起那一张之后，窗口再接住一个双击间隔的点击（双击格子的
  第二下别落到岛下面最大化窗口的标题栏上——一双击就缩放），格子自己也吞掉双击的第二下。那一块占掉两行提示的高（窗口一次定高）。键盘叫出的那一张 ←→ 只选快捷动作，
  那一排靠鼠标和读屏的自定义动作。
- **拖出去**（S1）：拖的是文件本身（NSURL），访达照它自己的规矩挪 / 拷（同一块盘上挪、⌥ 拷、别的盘拷），别的 App 拷；本 App 里只拷。
  **放成了就从架子上拿掉，按住 ⌥ 放下留着**（`IslandShelf.keeps`）；没放成留着；文件被挪走了顺手拿掉。拖着时岛不按指针算进出
  （`holdPointer`），自己的格子拖回岛上不收。
- **共享**（S2）：`SharePicker`（截图那一份）把文件交给系统共享面板，隔空投送在里面；行尾按钮是全部，右键菜单里是那一个。
- **只记位置**（S3）：存路径（标准化、不带末尾斜杠），不存书签——书签会跟着文件挪走，拍板是挪走了就消失。显示前（开那一张）、点开 / 拖 / 共享前
  核一下在不在：只有系统明说「没有这个文件」才拿掉，桌面 / 文稿 / 下载没给授权、看不了的照旧留着（不然授权框点了不允许，架子就无声空了）；
  **还没问过文件夹授权时（`Prefs.folderAccessRequested`）开那一张不碰这几个文件夹里的**（一碰系统就弹授权框，同 `Permissions.deniedFolders`
  「问之前不碰」；图标也按扩展名取），点开、拖出、共享时才核；三条文件夹授权说明补了「放在刘海岛暂存里的」。**外接盘、网络盘推出了**
  （`/Volumes/<名>` 不在）的不拿掉，画淡、算暂时用不了，点开说一声「所在的盘没接上」。在主线程上看（ponytail：卡住的网络盘会跟着卡）。`Prefs.islandShelfItems` 不注册默认值（不导出、不同步），
  重启还在；手动清空、拖走才没。**最多 30 个**（ponytail：再放挤掉最旧的；要成百上千得换能翻页能搜的列表）。
- **开关**：设置 › 刘海岛「点刘海」一节「文件暂存」（`Prefs.islandShelf`，默认开，跟着导出 / 同步；关着不装监听、那一张上没有那一块，
  架子上的东西留着）。默认开的理由：监听只在插件添加着时装、平时每次拖动只算一下几何，拖放剪贴板只在靠近刘海时才问；关着的话发现不了。
  插件介绍那句话补了「文件拖到刘海上暂存」。
- 日志（`Log.island`，「暂存：」开头）：监听装卸、那一格开出来 / 没放进来收了、放进来几个（新加几个、临时目录里不收几个）、打开 /
  在访达中显示 / 共享 / 移除 / 清空 / 撤销、拖出去的操作和留没留、核对时拿掉几个；只记个数和操作，不记文件名、路径。
- 评审后一轮（同日）：上面的双击兜底、中性色和撤销、受保护文件夹、外接盘、临时目录、从没进过那一格也收、日志、插件说明；往外拖的那次
  收不到结束回调（拖着时那一张被换掉）时，下一次按下清掉「正往外拖」，不让之后拖进来全失效。`takesShelfDrop` / `shelfDropOperation`
  抽成纯函数配单测。
- 没验（要真机）：真拖进来（访达、桌面、别的 App）、真拖出去（挪 / 拷 / ⌥、拖到废纸篓）、右键菜单、共享面板、窗口在拖着时切换接不接鼠标
  能不能接住拖放、双击格子第二下被接住、授权框、外接盘推出、没有刘海的屏、本 App 自己的窗口拖过来认不认。

### 刘海岛对标排查后修的四条（2026-12-25，0.12.0）

用户「刘海岛也去寻找 github 热门高星项目……对比代码」→「修这 4 条」。对照 18 个刘海 / 灵动岛项目的 issue、PR 和源码，只看做法不拷代码；
分支 `claude/island-oss`（从 `claude/v0120` 切）。

- ① **歌词写进歌名的播放器，一句弹一次歌名**（lyrimuse #17）：原来歌名或艺人变了就算换歌。现在记着「这一首」（`NowPlaying.Track`）：
  同一个 App、时长和认出它时一样、进度接着走，歌名变了也还是它。时长和**认出它时**的比、不和上一份比——网页播放器换歌分几步报
  （先换时长后换歌名，或者反过来），和上一份比会漏掉真的换歌。没有时长的（电台）照旧看歌名。进度条也按第几首认（原来按歌名，
  拖到一半歌词换了一句，手势就作废）。没跟着改的：跳到某一秒之后先顶着的那个位置（`Hold`）还按歌名认，那两秒里歌词换了句，进度条
  可能闪一下旧位置。
- ② **⌘ + 亮度减被吞**（DynamicNotch #219）：那是系统开关镜像显示的键（Apple 支持文档 102650）。带 ⌘ 的一律交回系统。
- ③ **分屏全屏认不出**：`IslandFullScreen.isFullScreen` 原来要前台有一扇和屏一样宽的窗口。现在一扇都没有时，看几扇顶天立地的横着
  拼起来铺没铺满。便签窗口、菜单栏收纳用的是同一个函数，一起跟着准了。
- ④ **拖文件靠近刘海偶尔整次没反应**（Sapphire #278）：第一次问剪贴板正好在来源 App 清空了、还没写进去的那一下，就把「不是文件」记到松手。
  现在只记「是文件」，没认出来的每 0.1 秒再问（`Island.hasFiles`，一次约 12 微秒，只在指针靠近刘海时问）。
- 没修、少见的：正在播放服务一分钟崩 3 次后不再连，要关掉再打开（cyclop #127：醒来时可以再试一次）。总排查 `island.md` 的 A2–A4 在 `claude/oss-benchmark` 上另修。
- 要真机看的：分屏的窗口位置是按常理推的；macOS 26 上播放命令可能不送达（cyclop #39）；醒来后鼠标监听没有重建（ping-island #106，
  对方也没证实根因）；别的菜单栏工具的横条和岛同一层，后出来的在上面（SuperIsland #101）。
- 单测 `lyricsInTitleAreNotNewTracks`、`splitViewIsFullScreen`、`fileDragIsSeenAfterLateWrite`、`leavesModifiersAndLockScreenToSystem`；
  手测 HANDTEST「刘海岛对标排查后修的四条」。

### 刘海岛对标成熟产品后做的几项（2026-12-30，0.12.1）

用户 2026-12-30「对标一下成熟刘海岛的功能，然后找出我们和他们的优缺点」，答复里排了五项，用户「逐个开始直至全部完成，然后继续调研」。分支
`claude/island-five`（从 `claude/v0120` 8ee7b0b2）。对方的代码只看做法，没拷。

- ① **在岛上批准 Claude Code 的命令**：小工具多一个子命令 `kittytools hook`（`KittyToolsAsk/main.swift`），填进 Claude Code 的 `PermissionRequest` 钩子。
  2026-12-09 拍板不做的是「App 听它的 http 钩子」（要开本机端口）；这条是命令行，走「外部的提问」那条通道，来源、授权、限频、锁屏全同它。
  - 只认「要跑一条命令」（`Bash`）；改文件这类在卡片上写不全，不管。整条命令写出来，超过 300 字 / 6 行、带看不见的字符的**不问**（不截短）。
    这一次不进沙盒跑的，标题里写出来。
  - 点「允许 / 拒绝」回一段它认的 JSON；**别的一律不出声、退出码 0** = 照旧在终端里问：没点、关掉、到点、锁屏、连不上，都不是允许也不是拒绝。
  - 终端里先点了的，卡片自己收：盯着它的会话记录，看到这条命令开始跑就走。子代理跑的命令在另一份记录里，认不出，卡片挂到到点。
  - 正问着时，同一个来源又发来的普通提示只记进最近的提示（Claude Code 等几秒就发一条「需要你确认」，点完再弹就是过时的话）。
  - Codex 的钩子没有「照旧在终端问」这一种回答，不做。
- ② **刘海两边同时露两件事**（改掉 2026-11-12 拍板的 B2「只露最要紧的一个」：一录屏，音乐就从刘海边上没了）：第二件只露它的记号。右耳空着就在
  右耳；不然在左耳外面另占 30 pt 一格（`Island.slot`；放左边：右边离刘海最近的几个菜单栏图标差不多总在）。停在它上面、点它展开的是它自己的
  卡片（`Island.activity(at:in:)`）；双指左右滑切歌，歌是第二件时也认。开着的专注模式不当第二件（一挂一整天）。第三件起照旧不露。
- ③ **暂存架压缩**：行尾「全部压缩成一个 ZIP」、右键单个「压缩」，走访达右键那一套（`Archives`，ZIP 落在原文件旁边、不覆盖），压好的放进暂存。
- ④ **正在播放的歌词**（`Shell/Lyrics.swift`）：设置 › 刘海岛 › 正在播放「歌词」三张缩略图（`Prefs.islandLyrics`，默认不显示）：在卡片里（正在唱的
  一句 + 下一句）、在刘海下面（一直垂着，同换歌的一瞥那一条，唱到哪句垂哪句）。
  - **只有 lrclib.net 一家**（免费、不用注册，请求头写程序名和版本）；发出去的是歌名、艺人、专辑、时长。没打开、浏览器里放的、没有艺人、
    认不出是哪首（Track 7）、30 秒以内和 15 分钟以上的不问；连着切歌只问停下来的那首；一首只问一次（内存里记 100 首，不落盘）；
    它说忙（429 / 503）就照它说的歇着。导入的设置会把它从不显示变成显示时橙字说。
  - 先按四样精确要，没有再搜；搜到的只要歌名对得上、时长差 3 秒以内、逐句有时间的。繁简当同一个字。宁可没有，不放别的版本的词。
  - 垂着的那一条挡着刘海下面（多半是浏览器的标签）：指针碰到就收起让开，指针还在那一块时后面几句也不出；不展开卡片。暂停、间奏收起；短的空行不算
    间奏。它固定在刘海那块屏；人在别的屏上时来了提示，窗口先挪到指针那块屏（`Island.leaveGlance`）。
  - 没做：苹果「音乐」自带的词（要自动化授权，AppleScript 读到的没有时间）、网易云等没有公开接口的来源、逐字高亮、离线缓存、手动调快慢。
- ⑤ **系统的实时活动没做成**：ActivityKit 从 macOS 27.3 起对 Mac 开放，开发机是 Xcode 27.1 / SDK 27.0，里面 `Activity` 标着 macOS 不可用，编不过，
  要先升到 Xcode 27.3。升了以后要弄清的三件事：文档写「只能在前台时开始」，Kitty 是菜单栏 App，录屏、保持唤醒开始时都不在前台（退路是
  `LiveActivityIntent`，它在 Mac 上管不管用没写）；要一个小组件扩展 target（全仓库第五个附加 target，画面在另一个进程里、4 KB 以内的数据）；
  我们没有带灵动岛的机器，别的 Mac 上它出在菜单栏里，和我们自己的菜单栏那一项重复。
- **做完后接着调研的**（同日，还没拍板，都没做）：
  - 这一类里长得最快的是「盯着 AI 编程工具」：Louis-CFM/coucou 三个月 7.8k 星、wxtsky/CodeIsland 2.7k 星，NotchNook Pro 2.0 和 Droppy 也加了。和它们比我们还缺
    三样：在岛上答 Claude Code 的选择题（`AskUserQuestion`，官方钩子收 `updatedInput.answers`）、「以后都允许」（钩子给的 `permission_suggestions`
    原样回去）、点一下跳到那个终端窗口。吉祥物、用量统计、手机端、岛里聊天不建议跟。
  - 它们踩过、这次核对过我们没有的：并行几条要批准的被自己拒掉（CodeIsland #169：我们排队、排满回「没有选择」）、别的问题把等着的那张顶没了
    （coucou #851 / #852）、装钩子改坏用户的设置文件（CodeIsland #89 / #105：我们只给例子，不替用户写）。
  - macOS 27.3 起，没有灵动岛的 Mac 也在菜单栏显示系统自己的实时活动（「音乐」、时钟、语音备忘录、录屏）：和刘海上的正在播放、录制会各出一份。系统设置 ›
    菜单栏 › 实时活动 能按 App 关（苹果支持文档 120684）。只查了资料，没在本机上看。
  - 提词器有人要：f/textream 4.6k 星，boring.notch #351 是票数第二的功能请求，NotchNook、Droppy 都有。要做的话是单独一个插件。
- 单测 `LyricsTests`、`IslandActivityTests`、`AskToolTests`、`IslandShelfTests.compressesOntoTheShelf`、`AskTests.ownNoticesWhileAskingStayQuiet`；截图
  `lyrics()`（lyrics- 开头）、`island-two-*`、`island-drawn-wings-two`；手测 HANDTEST「刘海岛对标成熟产品后做的几项」。

### 功能管理（2026-11-04 立项）

- 用户 2026-11-04：功能多了「看起来很乱」，「不应该安装应用就有这么多功能，只有几个，用户需要就开启」；又要求「先评估、看业界标准，
  按成熟产品来，不要乱实现」。调研后推翻 2026-10-28 模块化总路线 A 组（藏页面、加 / 移除功能、删数据、启动器里发现）：PowerToys
  0.99（2026-04）新装默认关 7 个小众工具、侧栏分组、老用户设置不动；Raycast 设置里分组、每条命令一个开关、关掉的不进搜索；
  Alfred 剪贴板历史默认关；系统设置侧栏分组留空不写组名。拍板页 https://claude.ai/artifact/YCCBUZtyF9Uc4KsWmc6B21（M1–M9），
  用户「全部按推荐」。在检出 `kitty-tools-macos-modules`（分支 `modules-wip`，从 macos `83f2dda5`）分两批做。
- 第 1 批（M1–M5）：**页面不藏**——关着的功能那一页照样在侧栏，色块变淡、行尾「已关闭」，点进去第一行就是开关（M1）；侧栏分六组、
  组之间留空不写组名（M2，`SettingsPage.groups`）：通用 ｜ 剪贴板、启动器、翻译 ｜ 截图、录制 ｜ 便签、提醒、状态屏 ｜ 启动台、
  程序坞预览 ｜ 快捷键、关于；**顺序全 App 一套**（M3）：侧栏、通用页「功能」、菜单栏、主界面、启动器内置动作、快捷键页、速查表都按
  这个（`HotKeyAction.allSections` 只调节的先后，枚举顺序不动——注册 id 是下标）；**新装只开剪贴板、启动器、翻译、截图**（M4；2026-11-27 产品体检 A5
  把录制也并进来，`Feature.core` = 不是插件的五个），**升级上来的不变**（M5；新装时被写成关的录制也不动）。做法：`Feature.defaultOn` 全 App 只有一套（程序坞预览之外开），新装（`Prefs.lastSeenVersion` 空）第一次启动在
  注册默认值之前把十个开关明写进偏好（`Feature.seedNewInstall`，只补没存过的）。**不做成「各台默认值不同」**：导出、设置同步里「没有这一项
  = 默认值」，默认值各台不一样的话，导入老电脑的文件、加入同步（第一次合 adopt）时没动过的开关会被悄悄换成这台的默认（评估时推出来的）。
- 2026-11-27 产品体检第 2 批（新装默认值，A5 A7 A8 C2）：同一个写法，新装第一次启动、注册默认值之前明写进偏好，注册的默认值都不动、
  升级上来的不碰——录制并进新装开的功能（`Feature.core`）；剪贴板普通历史留 30 天（注册的 7 天不动，`Prefs.seedNewInstall`）；
  翻译第一语言跟系统（`Lang.seedNewInstall`）；书签开 Chrome + 默认浏览器那一家（`Prefs.seedNewInstall`）。写进去的是「改过的」：跟着导出走，
  导入没有这一项的旧文件 = 回到注册的默认（7 天、Chrome、简体中文 / 英语）；加入已有的同步跟着别的 Mac（adopt），这台先开同步、
  别的 Mac 后加入则它们跟着这台。A6 不一样：截图圆角改的是注册的默认值本身（动过滑块的不变），见「截图圆角」。
- 2026-11-05 真机试用后用户提议、对标 VS Code（扩展栏底下折叠着的「已停用」）：关着的功能挪进侧栏最底下默认收起的「已关闭（N）」组，行尾不再写「已关闭」；右边内容区本来就变灰（第一行开关 + `gated(by:)`，同 PowerToys）。
- 第 2 批（M6；M7–M9 是「照现在的」：关掉只停用不删数据、总开关留在通用页那一组、启动器不搜关着的功能）：欢迎引导第一屏
  每个功能一个勾选框（就是功能开关、立即生效；新装只勾着那四个），第二屏只列勾上的功能用得着的授权（`OnboardingView.permissions`，
  一项都不要就跳过），第三屏本来就只列开着的功能的键（一行都没有时说去 设置 › 快捷键 设）。
- 2026-11-27 产品体检 A1 L3 A3（欢迎引导）：每屏标题下只留一句，第三屏底下两行小字去掉（「有刘海时点一下刘海能看最近几条」那句新装照做
  没反应：刘海岛插件没添加、「列出最近的提示」默认关）；插件那组和功能一样两列带一句话、最高 132 自己滚；授权屏改读插件的声明
  （`Feature.pluginPermissions` 里添加了就要的），访达扩展、蓝牙和辅助功能、屏幕录制同一种行，蓝牙「去授权」由 AppDelegate 的
  `BluetoothSnooze` 弹框；辅助功能、屏幕录制每秒查，蓝牙、访达扩展只在出现、窗口当 key、App 回到前台时查；授权屏底下那行「麦克风、
  文件夹…」也删了。插件那块藏滚动条、底边渐隐（两列和功能两列逐像素对齐）。通用页「权限 ›」的缺几项照旧只数辅助功能和屏幕录制。
- 不做：藏页面 / 加减功能（侧栏少一页找不回来）、关掉时删数据（数据层不跟开关走，mac-native §1）、一键全开 / 全关、按用途给预设包。

- 2026-11-04 真机反馈（试功能管理测试包时）三条，查了成熟产品后「全部按推荐」：
  - 提示音（对标 Time Out）：系统的 + 个人「声音」文件夹（~/Library/Sounds、/Library/Sounds）里的自动列出 + 菜单末尾「选择文件…」，
    选的文件拷进数据目录 `reminder-sounds/`（20 MB 以内、放得出来才收，同名不同内容加数字），最多放 30 秒、「知道了」「稍后」当场停；
    `Reminder.chime` 存编号（声音名或「file:文件名」），编号跟着提醒导出、同步，文件不跟——别的 Mac 上没有时响「玻璃」、详情页说一句；
    编号是不可信输入，只认一段文件名（`ReminderSound.isValid`）；没提醒用的文件在提醒开始运行时清掉。不从「音乐」资料库选歌。
    长提示音只在用户处理（「知道了」「稍后」、关掉功能）和开始录屏 / 录音时停——进入状态屏、只剩错过的收面板时不停（评审抓到的：
    原来写在收面板里，进入状态屏的提醒到点刚响就被停了）。选文件的面板挂成设置窗上的表单，选好时从现在的那一份改。
  - 没理会时再催：菜单照 Due 的一排 1 / 5 / 10 / 15 / 30 / 60 分钟（原来 5 / 10 / 15）+「自定义…」填 1–120 分钟
    （我原来推荐不加自己填，用户定要加：输入框 + 步进器，存的不是菜单里的数时详情页自然显示自定义）。
  - 侧栏：功能那四组带小标题（文字与搜索、截图与录制、便签与提醒、桌面）、点标题收起 / 展开、记在这台电脑（`Prefs.settingsCollapsedGroups`），
    搜索时全展开、跳到收起的组里的页时自己展开；关着的功能仍不藏（PowerToys 0.86 起导航分组带标题、能折叠；Raycast 关掉的只是不进搜索）。

- 2026-11-04 用户问状态屏、提醒的图标要不要多加、包大小怎么办（量过：16 个动画表情平均 0.36 MB、共 5.9 MB，占 19 MB 的 App 三成；
  HEICS 打进 DMG 几乎压不小）。对标 Apple 提醒事项的清单图标（自带图标 + 任意表情）、Slack 状态（任意表情），用户「按推荐做」：
  ① 图标格子最后一格「其他表情」，挑任意系统表情（静态、0 字节，`StatusEmoji.isCustom`；状态的 JSON 里放在 `emoji` 键，见 mac-whisker
  status-screen.md「动画表情」）；② 动画表情补约 12 个缺的场景（吃饭、运动、通勤、吃药、喝水、学习、专注、庆祝……），约 +4.5 MB，
  下载 Fluent 原文件前先把清单和大小给用户确认；③ 加之前先试抽帧 / 降画质能省多少、顺不顺，量完再定。
  评审后补的：0.7.x 导入新版的导出文件、自动备份时，挑了系统表情的状态 symbol 是空、图标静默丢掉（同便签纸色 tint 的降级，可以接受）；
  系统旧的 Mac 的 Unicode 表没收的新表情，落在 U+1F000–1FAFF 也认，不置空。
  ② ③ 做完（用户同意下载）：Fluent 动画那套只有 700 多个、没有药丸 / 书 / 耳机 / 房子 / 对勾 / 碗，取最接近的 12 个——厨师、跑步、
  汽车、医护、水滴、学生、打坐、礼花、上班、走路、生日蛋糕、点赞（原文件共 21.6 MB，留在 `macos/build/status-emoji/src/`、不进仓库）；
  全部表情改用画质 0.65 重新编码（`status-emoji.swift` 的 `quality`），29 个共 5.5 MB，比原来 17 个的 5.9 MB 小。
- 2026-11-05 用户想「所有图标按 URL 加载、缓存在本地」，用户「按推荐做」：Fluent 动画那套 746 个每个都标着表情字，所以不另做选择器——
  「其他表情」挑到的字有动画版就自动下载、缓存，之后和自带的一样动；没下好、没联网先画系统表情字。对标 Teams、Telegram（动画表情用到时
  从自己的服务器下、存本机）。放在本仓库单独的 release `emoji-pack-1`（2026-11-05 已发：746 个 + LICENSE.txt，目标分支 macos，不标 latest——App 内更新只认 macos-v*，不受影响；发完跑过联网自检 `KITTY_LIVE_EMOJI_PACK`；不从微软的大文件托管直接下：那不是给 App 实时下载用的、
  流量算在他们头上）；746 个原文件 1.6 GB（发布后已删，要重新生成从素材仓库再下，照仓库的 assets/<名字>/ 摆进 src/），转好 155 MB（平均 213 KB）在 `out/`，对照表 18.6 KB 打进包里。
  缓存上限 50 MB、不备份不导出不同步；开关「自动下载动画表情」默认开（设置 › 状态屏「动画」、设置 › 提醒「图标」）；下载时只带表情编号。
  有肤色的只做了默认肤色（挑了别的肤色保持静态，全肤色包要大三倍）。
  2026-11-05 真机试用后用户：系统表情和动画版要分开、两个选择入口（原来挑系统表情时自动换成动画版，想用系统样子的用不了）——
  改成图标格子最后两格「动画表情」（自己的气泡，照系统表情面板排——用户又要求和系统的一致：搜索框 + 6 列大格子从头滚到尾 + 底下一排分类图标 + 「常用」；格子不动，用户「选择后就自动播放动画，不要 hover」：挑上之后详情页的大预览一直放选中的那个，悬停不预览）和「系统表情」（系统面板，
  永远系统样子、不动）；动画表情存「pack:编号」。缩略图 96 × 96 HEIC 共约 3.2 MB 打进包里（Resources/emoji-thumbs/），中文名和搜索
  关键词用 Unicode CLDR 的中文注释（cldr-json 46.0.0 annotations + annotationsDerived 的 zh，约 1 MB，只在生成时用，放 build/emoji-pack/cldr/）。
  发表情包之前在本机试：`defaults write <bundle id> emojiPackTestServer http://127.0.0.1:<端口>`，在 `macos/build/emoji-pack/out/` 起一个静态文件服务器（只认 http 的 127.0.0.1 / localhost），用完 `defaults delete`。
- 2026-11-17 瘦身（「插件代码要不要放 GitHub 按需下载」评估的结论：代码不拆，体积大头是这批表情；用户「挪表情到线上」）：图标格子那 28 个的动画
  原来全打进包里（5.7 MB），改成包里只带自带的默认项用到的——三个状态的举手、发光的星、闹钟，三条示例提醒的热饮、睡觉、挥手——和眼睛
  （`StatusEmoji.bundled`，约 1.3 MB；评审时补上提醒那三个：不然一打开设置 › 提醒就为没选过的示例下载、断网时全屏提醒不动），另外 22 个和
  「动画表情」一样第一次用到时从 `emoji-pack-1` 下（release 上本来就有、和原来包里的是同一份，不用另发；编号不同的四个见
  `EmojiPack.choiceAliases`），没下好、没联网时垫包里的缩略图（格子里本来就小，看不出；告示上放大了略软）。存的 id 不变（导出、同步、0.7.x
  都不受影响）。图标格子里没选的不下，选上了（详情页大预览、列表行、进入状态屏、全屏提醒）才下；「自动下载动画表情」关着时这 22 个一直是缩略图
  （老用户关着它、又用着这 22 个之一的，升级后那个表情不动了：发版时更新日志写一句）。下载因为没联网失败的不再记「10 分钟内不重试」
  （`EmojiPack.isOffline`），联网后下次用到就下。缩略图（746 个 2.5 MB）留在包里：它是离线时的退路，挪走就只剩系统表情字。
  包里的表情动画 5.73 → 1.28 MB（−4.45 MB），zip 的量法见提交说明。
- 2026-12-18 缩略图也挪到线上（0.11.1 包体积体检：DMG 0.11.0 14.4 → 17.2 MB，746 张缩略图占 2.4 MB 压不动；用户「改成下载」，
  推翻上一条「留在包里当离线退路」）：746 张按对照表的顺序原样拼成一个 `emoji-thumbs.pack`（每张前 4 字节大端长度，2.4 MB；
  `emoji-pack.swift` 末尾出它），传到 `emoji-pack-1`。哪里第一次要缩略图（「动画表情」气泡、图标格子里没带的 22 个、没下好动画时
  垫着的）本机又没有，就下这一个文件（`EmojiPack.fetchThumbs`，同动画：两个站、开关、10 分钟重试、没联网不记），按不可信输入查
  （整个 ≤ 8 MB、一张 ≤ 64 KB、张数和对照表一样、每张是 96 × 96 的一张图）才存成 `emoji-pack/emoji-thumbs-<tag>.pack`（按 tag 认，
  不算 50 MB 上限）。没下好、没联网、开关关着时垫系统表情的字（`EmojiPack.glyphImage`，CoreText 画成 96 × 96）。选拼接不选多图
  HEIC：一张多图 HEIC 2.1 MB 但每次开要 55 ms、一张解 4.6 ms；拼接拆开就是原来的文件，一张照旧约 4 ms、整包校验约 0.2 s（主线程外）。

### 新功能标记（2026-11-05 立项）

- 用户 2026-11-05：新版本加了功能，用户可能不知道，能不能在菜单、tab 上加个小圆点提示「这是这个版本的新功能」，参考业界标准。
  调研：Chrome 菜单里新功能后面一个「New」（同一个最多出现 10 次、用过 2 次或 60 天后不再出，Chromium `user_education_features.cc`
  的默认值）；macOS 14 起系统菜单有 `NSMenuItemBadge`，SwiftUI 列表行有 `.badge()`；iOS 主屏新装的 App 名字前一个小圆点、打开一次就没；
  JetBrains、Raycast、Notion、Figma 都是行尾「New」字；macOS 菜单里行首的圆点是「选中 / 混合状态」的记号。拍板页
  https://claude.ai/artifact/PhbiAHxNHBqk4cr9NymKxH（本地 `macos/build/research/new-badge-2026-11-05/decisions.html`，A1–D1 共 13 项），
  用户「全部按推荐」。在 `modules-wip` 上两批做（第 1 批 `1fe82fed` 清单、记账和规则，第 2 批画出来）。
- 样子（A1–A4、C1–C2）：列表写「新」、格子和收起处用小圆点——右键菜单是系统的菜单徽标（`WhatsNew.menuBadge`；子菜单的父项跟着挂，
  只在设置里才有入口的挂在「设置…」上）；主界面格子名字前一个 6 pt 强调色圆点（`NewDot`），底栏「设置」前同样一个；设置侧栏行尾是系统列表的
  `.badge`，字用强调色 `brandInk`（2026-11-06 用户嫌系统的灰不显眼；强调色的选中行上换成 `onBrand`），收起的功能组标题后一个圆点；设置页里新的那一节标题后是强调色描边的小胶囊「新」（`NewTag`）。
  菜单栏图标不挂（那个点是「有新版本」）。颜色只用强调色（红是危险色）。读屏：自己画的读「新功能」，系统徽标系统读。
- 规则（B1–B6，`Shell/WhatsNew.swift` 的纯函数）：清单 `WhatsNew.entries` 每版最多 3 个、只挑有入口的（新的一族、新动作、设置页里新的一节），
  修问题、改样子、没有入口的（启动器汇率）不标；只有升级上来的标（`adopt`：上次打开的版本之后、这一版及以前的都算，跳着升级的中间几版一起），
  新装不标；真用过一次就各处一起没（`run(action)` 一个口子：菜单、主界面、快捷键、启动器；提醒子菜单的快捷提醒也算；拨过它那一节 / 那一行的开关
  `WhatsNew.touch(section:of:)`——看着的时候不闪掉、换页才没，`SettingsNavigation.fresh` + `WhatsNew.shown`；**光打开设置页不算**，2026-11-06
  用户看 0.7.2 测试包后改的）；**升到下一版时上一版和更早的一起没**（`adopting` 里记成 `distantPast`，不删：退回旧版本再升上来不重新挂，同日）；
  一直没碰也没升级的，从这台 Mac 第一次打开那一版起最多挂 30 天；功能关着不标、「已关闭」组
  不汇总；没有开关、没有「全部标为已看」。记账（`Prefs.whatsNewStarted` / `whatsNewTouched`）是这台 Mac 自己的：不注册默认值、不导出不同步。
- 0.8.0 的清单：提醒（菜单「提醒」和「新建提醒…」、主界面「新建提醒」、侧栏「提醒」）、设置 › 通用「功能」那一节（侧栏「通用」、页里那一节、
  菜单「设置…」和主界面「设置」）。发版时挑这一版的写进 `entries`（mac-native §7）；id 发布后别改。
- 和拍板页不一样的一处：A4 说菜单的「设置…」前面一个小圆点，系统菜单里画不了圆点（只能塞进图片），改成同样挂系统徽标「新」。
- 不做：「这一版有什么新」弹窗（更新后不弹窗、不抢前台，A29）、数出现了几次、启动器 / 快捷键页 / 速查表里标、同步「碰过没有」、出现消失的动画、
  TipKit（气泡卡片，挂不到系统菜单上）、Windows 版。截图自检 `SnapshotProbeTests/whatsNew()`（图以 whatsnew- 开头），手测 `HANDTEST.md`「新功能标记手测」。

### 翻译反馈四条（2026-11-05）

- 用户转来四条反馈（截图是 mac 版）：系统词典卡没排版、能不能加更多免费词典（举了 DeepL 的 api-free）、两个喇叭一个读原文一个把整张卡都念了 +
  想要更好的朗读、启动器 / 剪贴板 / 翻译浮窗想改大小。拍板页 https://claude.ai/artifact/QtfothdcHqttF413ZaZJbD（D1–D5 / S1–S6 / R1–R6 /
  W1–W4 / X1），用户「全部按推荐」。在检出 `kitty-tools-macos-translate`（分支 `translate-wip`，从 `b7a55e33`）四批各一个提交。
- 第 1 批词典排版（`13b67633`）：「词典」App 里牛津英汉汉英排在最前时返回的是另一种格式（A. B. 分词性、①② 义项、▸ 例句、中文后带拼音、
  汉译英「词 拼音 英文词性」、繁体跟在词后），`WordLookup.parse` 认出来另走 `bilingualGroups`：词性显示中文名，语域标签和括号说明收成义项后面
  一句淡色小字的注，拼音去掉（D2），‹…› 搭配词、PHRASAL VERB 小节不要（D4）；读音分英 / 美；收起时每条一个例句（D3）。D5 设置里本来就写了
  「把牛津英汉拖到最前」，没再加。单测样本是本机词典的真实返回（探针用私有 `DCSDictionaryCreate` 指定那本词典取原文，只在探针里用）。
- 第 2 批朗读（`8d581e5f`）：卡片右上角的喇叭只读译文（单词卡读第一行释义，`Speaker.speechText`）；单词卡第一行「美 /…/ 英 /…/」换成带小喇叭的
  一行（`Speaker.phoneticLine` + `PronounceButton`，词典卡的读音也有）；英文单词放有道词典的真人录音（`dict.youdao.com/dictvoice`，美 / 英，
  3 秒超时，取不到用系统的美式 / 英式声音），设置 › 翻译「朗读」两行（`Prefs.translateWordRecording` / `translateWordAccent`）。
  **R4（句子用微软在线神经网络语音）没做**：那个接口要冒充 Edge 浏览器的扩展（伪造扩展来源和浏览器标识）才回，违反「只如实标明自己」，
  实测时也被权限拦下；有道的发音接口读长句返回 500。句子照旧系统声音，设置里提示去系统设置下载音质更好的声音。要在线朗读句子可以以后接用户
  自己 AI 服务的语音接口（OpenAI 兼容的 /audio/speech，要 key、按量收费）。
- 第 3 批免费服务（`318a5282`）：DeepL 的 api-free 本来就支持（Auth Key 以 :fx 结尾），没改。新加 `Kind.apple`（系统翻译，26 起；语言没下载时
  配置类错误指去 系统设置 › 通用 › 语言与地区 › 翻译语言）和 `Kind.youdaoDict`（有道词典网页版 `jsonapi`，不签名，只查单词和短语、写成单词卡的样子；
  `Kind.isDictionary`：不是单词不开卡、不当主结果、不进静默替换）。新种类只能加在 `ai` 前面的末尾。导出格式没升（见 `SettingsArchive.currentFormat`
  的注释）。**S3（Google 留空走免费接口）没做**：本机直接请求返回 429 反机器人页。本机没下载翻译语言，系统翻译只验到「提示去下载」。
- 第 4 批面板大小：启动器、剪贴板也能拖左右边改宽（560–1200），三块都能拖下边（`ResizeEdge(.bottom)`，`OverlayPanel.heightRange` /
  `heightDragged`）：启动器、剪贴板定最多几行（6.5–14.5，按半行吸附），翻译浮窗定最高多高（拖过就照它，前三张卡也在卡片区里滚）。宽度记在
  `OverlayPanel.widthKey` 指的偏好里（没写过不动，翻译浮窗以前拖过的宽度照旧在 frameName 里）。六个键都是这台电脑自己的、不注册默认值。
  设置三页「面板大小」一行「恢复默认大小」（`PanelSizeRow`）。剪贴板标题「是否整条显示全」仍按 720 宽算（ponytail：拖窄后个别标题会截断、
  透镜不补，真碰到再把宽度传进去）。
- 不做：选声线、朗读速度、DeepL / 必应 / 火山的免费网页接口、快速记一条和主界面改大小、Windows 版（X1：下一轮写进 windows 的 PLAN）。
  手测 `HANDTEST.md`「翻译反馈手测」。

### 用户四条 + ⌘Tab 预览（2026-11-06）

- 用户提了四条：截图工具条自定义快捷键、快捷键支持连按两下修饰键、程序坞预览悬停一下再弹、长截图选区大了反复「对不上」；做的过程中又加
  第 6 条：⌘Tab 切换时也弹窗口预览、和程序坞预览一致。在检出 `kitty-tools-macos-four`（分支 `four-wip`，从 macos `3d2e04e7`）做。
- **长截图大选区反复对不上**（bug，直接修）：根因不在拼接——离线拿无头 Chrome 渲染的 2880 × 1800 帧和裁成 1400 × 900 的同一串帧比，
  两种大小都接得上八成高的位移、耗时 Release 30 ms 一帧（材料在 `build/research/scroll-large-2026-11-06/`）。是 11-05 改成匀速之后的
  自动滚动不等拼接：速度按「每秒几个选区高」算，两帧之间滚多远 = 速度 × 一轮抓帧、算帧、拼接的时间，而后者跟着选区面积涨（截一张只要
  21–27 ms，算帧 Debug 构建 600 × 400 点 89 ms、整屏 740 ms，整屏的容差拼接 Debug 1.4 s），选区越大两帧之间越容易滚过一整屏 →
  退回、接上、再全速又滚过头。原来一帧一步是闭环的，改匀速后丢了。修法：比上次接上的那一帧最多领先半个选区高（`ScrollCapture.room` /
  `maxLead`），到顶就停发、接上了再滚；领先到顶时一帧没发、画面也没动照样算「到头」（不然滚到底停不下来）。Release 下普通大小的选区
  碰不到这个顶，滚动照旧匀速。手动滚动在 Debug 构建下整屏一轮要两秒多，照样容易对不上，这个只有把算帧、拼接再提速才行（没做）。
- **程序坞预览悬停一下再弹**（直接做）：原来定死 0.2 秒（拍板 B1，同 DockDoor 的默认；DockDoor 设置里能拉 0–2 秒，另有「只有第一次
  弹才等」）。替用户定的：做成设置项（设置 › 程序坞预览「停多久再弹出」，0.2 / 0.4 / 0.7 / 1 秒四档，`Prefs.dockPreviewDelay`，
  注册了默认值、跟着导出走），**默认 0.4 秒**（系统任务栏缩略图的默认也是 0.4 秒；0.2 秒往程序坞点 App 时一路冒预览），只管收着时
  第一次弹，弹着时换图标照旧 80 毫秒就换（同 DockDoor 那个选项打开的样子，不另给开关）；收着时照旧停到一半就列窗口、开始截图。
- **截图工具条快捷键、连按两下修饰键、⌘Tab 预览**（新功能，先拍板）：拍板页 https://claude.ai/artifact/7C2hwjcrdqm3ChjJcN1jor
  （A1–A5 / B1–B8 / C1–C5，源文件在 `build/research/four-2026-11-06-decisions.html`），等用户回复。要点：A 工具栏上的键都能改、
  放在设置 › 快捷键「截图时」一组、标注遮罩跟着改；B 只听不拦的全局修饰键监听（要辅助功能）、每下 ≤ 0.3 秒、两下间隔 ≤ 0.3 秒、
  第二下松开时触发、不分左右、同一个录制框录；C 保留系统切换器、读程序坞进程里切换器的选中（同 DockDoor 的做法，本机 27 上没探过）、
  在它上方弹程序坞预览那块面板，归程序坞预览、默认开。拍板后三批：B → A → C。
- 2026-11-06 用户「全部按推荐」。**第 1 批 连按两下修饰键（B）**：`Shell/ModifierTaps.swift`（纯状态机）+ `HotKeyCenter` 的全局 / 本地
  `flagsChanged` 监听（只听不拦、要辅助功能、授权变了跟着重来）+ 录制框里连按两下就录上；存法是修饰键自己的键位 + 修饰键位 0（不升任何
  格式，旧版本导入 / 同步时丢掉）。规矩在 mac-overlay-panel §4，手测 HANDTEST「用户四条」6–9。
- **第 2 批 截图时的快捷键（A）**：`Screenshot/ShotKeys.swift`（21 个键、默认、固定不改的、查重）；截图框选、标注遮罩都经
  `ShotKey.matching` 认键；设置 › 快捷键「截图时」两组（录制框同一个，`KeyTarget`）+「全部恢复默认」（issue #67 起管整页、挪到「面板里的按键」那组页脚，`HotKeyAction.resetAll`），设置 › 截图 一行跳过去；
  导出文件里记 `shot.<名字>`、同步 `shotkey:<名字>`（不升格式，旧版本忽略）；工具栏悬停提示、HUD 菜单、速查表现写。⇧T 不再等于 T
  （按键比 ⇧，原来单字母键带 ⇧ 也算）。规矩在 mac-overlay-panel §8，手测「用户四条」10–14。
  用户随后问「放在截图时去修改是不是更友好」，我建议设置页留着做总表、截图里加右键改键，用户「做右键改键」：工具栏有快捷键的钮右键 →
  「改「X」的快捷键…」→ 等下一下按键（规矩同设置页），收下就生效；标注遮罩没接。手测「用户四条」22–24。
- **长截图面板四周的黑边**（用户 2026-11-06 看测试包，说「之前其窗口也有这个问题」）：就是 10-19 修过的 macOS 27 玻璃当 key 时圆角外
  画一层淡黑（e0c05c8f），那次只修了 `OverlayPanel`；长截图面板（当 key 收按键）、截图工具栏和尺寸胶囊（在当 key 的截图遮罩里）各自建玻璃、
  漏了。四处都改走 `NSGlassEffectView.clipped(cornerRadius:)`。手测「用户四条」27。
- **⌘Tab 预览在 27 上没生效**（用户 2026-11-06 看测试包）：本机探针（用户按了 ⌘Tab）——切换器列表照旧在程序坞里、选中变化也收得到，
  但**项没有 AXURL**，只有标题（DingTalk、WeChat、WPS Office），第一版只按 URL 配 App 就一直配不上。改成没有 URL 时按标题配（显示名、
  包名、.app 文件名）。探针 `DockPreviewProbeTests/switcher()` 加了打顶层结构、选中项的全部属性名、按着 ⌘ 时谁的窗口在哪一层。
- **截图翻译完再框别处，上次的译文留在「屏幕」上**（用户 2026-11-06，开着「把译文盖回截图上」）：就地翻译把整屏冻结帧换成了贴了
  译文的那张，选区一换，那块译文就像上一张截图贴在屏幕里。改成译文只属于翻的那个选区：选区一变就换回原图、提示一句。手测「用户四条」28。
- **第 3 批 ⌘Tab 预览（C）**：`DockPreview/SwitcherWatcher.swift`（按着 ⌘ 才找系统切换器 `AXProcessSwitcherList`、听它的选中）+
  `DockPreview` 的 `fromSwitcher` 模式（切换器上方居中、不按鼠标收、点一张先发 Esc 收起系统切换器）；设置 › 程序坞预览「按 ⌘Tab 时也显示」
  （`Prefs.dockPreviewCmdTab`，默认开）。**本机 macOS 27 上切换器的辅助功能结构没探过**：要人在场跑 `DockPreviewProbeTests/switcher()`
  （`TEST_RUNNER_KITTY_SWITCHER_PROBE=1`，15 秒内按 ⌘Tab）。规矩在 mac-dock-preview §5½，手测「用户四条」15–19。
- **别的桌面上全屏的 Chrome 多出两张扁卡片**（用户 2026-11-06，带截图和窗口信息）：全表里主窗口 1760 × 868 之外还有两扇没标题的
  1508 × 178、1760 × 166，伸出主窗口上沿、只部分重叠，「整个套在里面才算表单」漏掉了。`DockWindows.merge` 加一条：没标题、宽 ≥ 高 × 4、
  搭在同一 App 一扇更高的窗口上（相交或贴边）的不列。是 Chrome 的哪个控件没认（按形状认）。

### 长截图大选区手动滚常对不上、录屏一开始鼠标延迟（2026-11-12，用户转来的两条反馈）

- 在检出 `kitty-tools-macos-recscroll`（分支 `recscroll-wip`，从 macos `17b7a7e3`）做，没并回、没 push。探针 `KittyToolsTests/FeedbackProbeTests.swift`（按需，`TEST_RUNNER_KITTY_LIVE_FEEDBACK_DIR`）。
- **长截图**：11-06 那次只修了自动滚动（领先封顶），手动滚没管。实录（真 Chrome 窗口铺满屏 3420 × 1982 像素，DevTools 协议发滚轮模拟触控板一甩带惯性，
  每 34 ms 截一帧存下来）再按 Release 的真耗时离线回放长截图的循环：本机 Release 一轮 = 截 35 ms + 算帧 22 ms + 拼接 13 ms + 固定睡 40 ms，
  一甩 5000 点每秒时两帧之间已经滚了 74% 帧高；机器慢一倍（老机器、15.x 上截得慢）就滚过一整屏，之后往前怎么滚都「对不上」（只和上次接上的那帧比），
  要往回滚。修法：手动滚、画面在动时不睡、截下一帧和算这一帧叠着做；静止 200 ms 那一觉滚轮一来就醒；行哈希换成 8 字节一吃的快哈希（算帧 22 → 10 ms）。
  回放：原来 ×2 就断（整窗口 10 帧、1600 × 800 小块 68 帧对不上），现在 ×5 还 0 帧对不上。只在快动时才加速的版本 ×3 就断，没用。
  已知：Chrome 这类小数位置滚动的界面，每道容差接缝约差零点几像素，接缝越多长图越短一点（同一串帧 ×1：15702 → 15648 像素，0.3%），原来就有，跟着接缝数变多。
- **录屏鼠标延迟**：本机 macOS 27 上复现不出来——整屏录制前后、开录和停录那一刻，合成鼠标事件的分发延迟 p50 都在 1 ms 以内、最大十几毫秒，
  WindowServer CPU 不变；本 App 录屏时没有会挡事件的拦截（显示点按 / 按键是被动监听，默认关），每秒换过滤器的猜测也排除了（藏着的白名单窗口都在
  SCShareableContent 里，录制中 0 次）。唯一的变化：`showsCursor` 开着时系统换成软件光标（`CGCursorIsDrawnInFramebuffer` 0 → 1），关掉不换；
  系统自带的 `screencapture -v` 也一样换。推断 15.7 上的延迟是那台机器软件光标这条路慢，没在 15.7 上验证；没改代码。请用户对比 ⌘⇧5 录屏、
  关掉 设置 › 录制「录光标」各试一次。

### 长截图：页面里嵌着的小滚动区一直「对不上」（2026-11-13，用户反馈）

- 用户：在页面里某个小的滚动区域长截图，一直提示「对不上」；整个页面只有一个滚动区域时没事。
- 根因（外部 PR #20 的作者离线复现）：拼接和自动滚动的阈值都拿「选区高」当
  「画面里真正在动的那一段有多高」。选区 600 行、中间一块 200 行的小滚动区在滚、其余留白：每帧滚 100 行（这块的一半）
  5/5 接上，滚 150 行（七成半）5/5 对不上、长图停在 600 行不再长；同样步长下整帧都在滚（只有一个滚动区）5/5 接上。
  断掉之后参照帧不前进，只有往回滚才恢复——所以一直卡在橙字上。
- 另一头：自动滚动把光标挪到「选区中心」（`ScrollCapture.toggleAutoScroll`），那块滚动区不在中心时滚的是外层页面。
- 修法（外部 PR #20，Leeero）：① `ScrollStitcher` 累计真滚过（`.moved`）的那些帧里变过的行 / 列，
  报出「在动的那一块」（`movingRows` / `movingColumns`：变过的行里最长的连续一段，块里留白隔 32 行以内连起来，不然量小一半；列只在自动滚动时统计 `tracksColumns`；还没量出来时是空，
  会话按整个选区算）；② `ScrollCapture` 的领先上限 `room`、`.lost` 的退让量、光标落点（`aimAtBand` / 纯函数 `bandRect`）
  全按这一块算；③ 单测 `ScrollStitcherTests.reportsTheBlockThatActuallyMoves` / `bandIgnoresIsolatedChangedRows`、
  `ScrollSpeedTests.leadIsCappedAtHalfTheMovingBlock` / `bandRectFollowsTheMovingBlock`。
- 合并时补的（2026-11-13 审查）：PR 原来每一帧只要有行变了就记进「在动的那一块」，没滚时原地变的也算——选区里有
  动画、视频、闪烁的输入光标，框好不滚直接按空格，`aimAtBand` 会把用户特意停在小滚动区上的光标挪到动画上。改成只记
  对上了的帧（`noteMoved`，在 `add` 换参照帧之前），单测 `bandIgnoresChangesWithoutScrolling`。没量出来时（这次会话
  还没滚过那块）光标在哪滚哪，和以前一样：自动滚动认得那块的前提是它先被滚过一次（HANDTEST 第 2 条按这个写）。
- 验证（2026-11-13，本机 Xcode 27.1）：编译零警告、全量单测过、Dev 版偏好 md5 前后一样、lint 无输出。自动滚动的
  实际行为（`aimAtBand` 真把光标挪进那块、`.lost` 的退让量）要真机手测。
- 已知：选区里静止的部分有字时，一次滚出这块会被 `stillShare` 先当成「画面没动」（手动模式下什么都不发生、自动模式
  3 帧后报「已经滚到底了」），不硬接；节奏改成按这一块之后基本碰不到，没另外改（离线验证里锁着「不硬接」）。
  量出来的这块只短不长（留白行不算变过），短一点只是滚得更稳。手测 HANDTEST「长截图页面里的小滚动区」。

### 长截图：聊天窗口、Office 类一直「对不上」（issue #57，2026-11-26）

- 反馈：0.10.3、macOS 27.2.1，在电脑版微信里长截图，手动、自动滚动（调到「快」也一样）都「对不上」，附图里长图停在
  1079 像素高（宽 1035，就是第一帧）、状态「对不上，已停止自动滚动」；用户补充 Office 类 App 也有。
- 查到的（本机只读查二进制 + 调研）：微信 Mac 4.1.13 是 Qt5 Widgets + 自研组件（mmui / XUI），滚动条浮在内容上、
  滚动时出现停下淡出，带惯性；WPS 12.1 同样是 Qt Widgets。Qt 按整数点滚，Retina 上每帧位移是整像素——不是小数像素那条路。
- 实测（用户同意只拍自己生成的测试文档，微信不拍）：按需探针 `ScrollAppProbeTests`（用 WPS 打开生成的长文档和表格，
  整窗口 / 正文两种选区 × 像素滚、甩、鼠标滚轮一格一格，帧存盘离线回放）——8 组 700 多帧旧代码全接上（文档逐行一模一样）；
  另查出 Qt 程序不理投给进程的合成滚轮，要像自动滚动那样从 HID 层发给光标下的窗口。
- 根因（离线合成复现，`ScrollStitcherChatTests`）：**选区里只要有一条不跟着滚、又有内容的竖条**——多框进去的一点会话列表 /
  桌面、导航窗格、冻结的列、离选区右边超过 16 点的浮动滚动条——每一行的整行哈希都对不上，整行投票、画布里找位置全失效，
  只剩容差投票；容差投票在聊天这种大片纯色底上分辨力弱（往上翻 113 行那一步第二名 25 票、最高 46 票，不够两倍，之后一直断），
  整像素时还每道接缝接歪一行。另两处容差投票的毛病：上一帧停在小数位置（字糊开）、这一帧停在整像素（字是实的）时新帧的行
  不在上一帧任何两行之间，只认一个方向时往上翻一半对不上；整像素时 dy - 1 和 dy 票一样多，取了前一个。
- 修法（`ScrollStitcher`）：① 整行对不上时**按 128 像素一段分段投票**（`stripeMatch`，规矩同整行：原地没变、纯色、常见的段
  不投），不动的竖条原地没变不投票、滚动条那一段只少它的票；画布每行存各段的哈希，滚太快后找位置（`relocate`）也按段。
  算比例时去掉在这个位移下整条几乎没票的段（混着一截桌面的那一段，`living`），留下的为空就不认；重叠部分里落在上一帧原地不动
  的行 / 段（页脚）不算进分母（一下滚过大半屏时对的位移也凑不够比例）。② 逐字节比时离最高票两行以内的位移不算第二名
  （同容差投票）：WPS 表格的字和网格线在小数位置各自取整，内容分别走了 dy - 1 / dy / dy + 1，315 对 312 票永远不够两倍。
  ③ 容差投票「落在两行之间」两个方向都认；相邻两个位移票差不多时取后一个。④ 诊断日志 `Log.scroll`（只有数）：
  对不上的那一帧每一步的最高票（步骤、位移、票数 / 第二名 / 参与的）、会话结束时接上 / 没动 / 对不上各几帧和长图高度，
  `log stream --predicate 'subsystem BEGINSWITH "com.yy.kitty-tools.native" AND category == "scroll"'`。
- 验证：新单测（三种选区 × 往下 / 往上 / 惯性的整像素逐像素核对、半像素、滚太快后找回位置）在旧代码上 25 处失败、新代码全过，
  原有长截图单测全过；随机抽查约 290 对帧（重叠一半以内的必须接上且位移对、不重叠的不许接）0 误接 0 漏接；WPS 真帧 8 组
  新代码照样全接上，表格那组接缝看不出错位；算帧耗时不变（Release 整窗口 3420 × 1982 约 10 ms、正文一块约 4.5 ms），接上的一帧拼接 1–2 ms（原来约 1 ms），滚太快后在画布里找回位置约 18 ms（原来 2 ms）；一帧彻底对不上时整屏要约 360 ms（原来约 190 ms，容差投票两个方向都比；1035 × 1079 的选区约 30 ms），`ponytail:` 写在 `fuzzyMatch`。
- WPS 的 PDF（2026-11-26 用户又报「Office 的 PDF 好像永远对不上」，探针加了生成的 A4 多页 PDF）：WPS 打开 PDF 时左边默认开着「缩略图」一栏，
  框整个窗口像素滚动，旧代码 85 帧里 75 帧对不上，新代码 0 帧；只框页面那一块新旧都能接上。录帧时 WPS 弹过一个把整扇窗口压暗的框
  （大概是删了它开着的测试文档），压暗那段画面原地不动、亮度一跳就对不上，和拼接无关。
- **WPS 的 PDF 永远对不上（同日第二轮，用户装上新包后报）**：新包的 `Log.scroll` 显示每次都是「从第一帧起就对不上、还没滚时后面的帧
  彼此一样、三步的票全是 0」。录 WPS 窗口（`ScrollAppProbeTests.watch()`，用户在生成的 PDF 上走一遍长截图）对时间：WPS 把**失焦的
  窗口整扇压暗**（亮度 97.6 → 76）；按 S 后框选遮罩收起、WPS 拿回焦点的那一下 Kitty 截了第一帧（亮），长截图面板一 makeKey、
  WPS 失焦变暗，之后每一帧都暗，一张都接不上；鼠标移回面板又 makeKey、点 WPS 又亮，亮暗来回切。拍板「面板不抢焦点」：
  ① `ScrollCapturePanel` 永不当 key，键盘留在被截的 App（WPS 不暗、别的 App 的选中高亮和光标也不变灰，长图和屏上一样）；
  ② 面板上的 Esc、↩、小键盘 Enter、空格、A、⌘C、⌘S、⇧⌘S 在会话开始时挂成临时快捷键（`HotKeyCenter.registerSessionKeys`，
  Carbon，同录屏倒数的临时 Esc；`finish` 第一件事摘掉），字母按当前布局打出来的字找键位（`HotKey.keyCode(typing:command:)`）；
  ③ 保险：开始滚动之前（选区外的滚轮、拖动、开自动滚动都算）、也没拼上过东西时，对不上的那一帧拿来重新当第一帧
  （`ScrollCapture.restarts` + `ScrollStitcher.restart(from:)`），开始滚了以后照旧报对不上。单测：会话键表、法语 / Dvorak – QWERTY ⌘
  布局反查键位、`restarts` 规则、压暗后重取第一帧接着拼。临时快捷键不在单测里注册（会吞掉开发机的键）；真机手测 HANDTEST 9–12。
- **微信「能拼上，但频繁提示对不上」（第三轮，2026-11-27，用户装上前两轮的包后报）**：用户同意录微信「文件传输助手」双击开成的
  独立窗口（`ScrollAppProbeTests.watch()` 加 `_WATCH_TITLE`，只录那一扇、帧只离线回放、修完删），他在里面发了几十条一个字一条的
  消息、自己走一遍长截图（手滑、快甩、往回翻）：364 帧，前两轮的代码报对不上 222 帧。根因：**一条条消息长得一样**（同一个头像、
  同样大的气泡，一条 112 像素），错开整数条消息的几个位移在逐字节投票里票数差不多（496 对 288、362 对 357），够不上两倍就报
  对不上，还常常是错开一条的那个票多（重叠多）；能分出来的只有每条里那个字。修法（`ScrollStitcher.verify`）：票数接近时投票
  只挑候选（到最高票一半、隔开 3 行以上，最多 6 个，每个连上下各一行一起比——容差投票里对的位移和旁边一行票差不多），在重叠
  部分里按分段亮度和逐段比实际差多少，差得最少的是第二少的 3/4 以下、每段平均至少少 16 才认；只比从「这两帧之间至少两段变了的
  第一行到最后一行」里来、落在它里面的行（落到输入框、吸顶栏上的本来就对不上，位移越大压上去越多，对的反而吃亏——快甩时实测把
  对的 114 判成 2；会话累计的 `movingRows` 不能用：滚动时输入框的光标闪一下就被连进去，160..<978 → 160..<1053）。几个候选
  一模一样（每段平均差不到 16：一屏全是同一个字的消息、空表格的格子）时分不出滚了几条，**改成取其中票数最多的**（原来不接，
  单测 refusesAmbiguousRepeatingContent 改成 repeatingContentTakesTheLargestOverlap）：一模一样才取，重叠那一截逐段对得上，
  长图看着是接上的，只是那一段可能多几条、少几条一样的；自动滚动时只在它滚的方向里取（`add(_:heading:)`，它按对上的位移校准
  滚轮方向，猜反了会把滚轮翻过来）。整行、分段、容差投票三步都走它，画布里找位置不走。同日加过一条「第一名独有的票」，回放里
  照样被骗，删了。
  **验证**：拿微信那条浮动滚动条的位置当真值（中位误差 4 像素）：364 帧对 280、错 26、该对上没对上 2（原来对不上 222）；错的
  全是一屏同一个字（多几条少几条）或两帧根本没重叠的快甩（一张图里本来就分不出）。一模一样时另试过：不接——这段录像大半是一屏
  同一个字，还剩 180 帧对不上；挑和上一帧滚的最接近的 / 方向一致的——用户在一屏同样的消息里换方向、一甩速度突变时挑错，后面一串
  跟着错（26 帧一路反向），画布一路错位。WPS 触控板那组 48 帧照旧（只有最后一帧压暗对不上），长截图单测全过；新单测
  `stitchesRepeatedMessages`（同头像同气泡、每条一个字、字每帧差一两级）去掉复核就第一步对不上。
- 已知：一屏全是一模一样的消息时分不出滚了几条，长图里那一段可能多出、少掉几条一样的消息；框进去的不动竖条在
  长图里是各帧那一截拼起来的（同别家）；取整不齐的界面接缝最多差一两行；没装微软 Office，只测了 WPS。
  手测 HANDTEST「长截图：聊天窗口和 Office 类」。

### 截图翻译盖回的小字（0.8.0，2026-11-08）

- 用户 2026-11-08 报：开着「截图翻译时把译文直接盖回截图上」，选区小的时候贴回去的译文特别小、看不清（一行中文翻成英文，挤成一行
  3 pt 左右的小字），「你看看市面上成熟的产品是怎么实现优化的」。根因：译文只画在选区那张图里，排不下先缩到 3/4、再往下借空白，
  还放不下就一路缩到 6.5 **像素**（没按屏幕倍率，Retina 上 3.25 pt）；第一行压在原文的基线上，原文上方的空白、右边多出来的空白都不用。
- 调研（只看网页）：Google 镜头 / 翻译（重分行选字号；卡片拖上看全文；显示原文、复制文字）、苹果「翻译」App 相机（放大看；点一块看详情）、
  DeepL（手机盖回 + 一键关盖层 + 原文译文分开看 + 拷贝；桌面版不盖回）、PixPin（图到图 / 图到文字两种模式）、沉浸式翻译（区域翻译把译文
  放在旁边的卡片）、HIG（macOS 最小 10 pt）。都是「图上尽量排，排不下给一个看全文的地方」，没有一家只靠一直缩小。拍板页 9 项
  https://claude.ai/artifact/FzAKP28tPx2xusoQ7ofJuM （源文件 `build/research/overlay-small-text-2026-11-08/decisions.html`），用户「全部按推荐」。
- 做法：A1 字号下限按点算（3/4、不小于 10 pt，原文不到 10 pt 的不缩）；A2 照原文基线排不下时用周围空白（右到邻栏、上下到别的段和已排好的段），
  整块居中、行距 1.25 倍字号；B1 还放不下的段图上留原文，原文和译文交给选区外的译文卡片（B2 只列放不下的段、每段一行原文 + 能选中的译文、
  拷贝译文和 ✕；B3 挂在工具栏另一侧，选区一变 / ✕ / Esc 收；B4 不进出图）；C1 字色不改、C2 不做看原文开关（记进未来计划）。
  规矩在 mac-translate「截图翻译」、mac-whisker capture.md「译文卡片」，手测 HANDTEST「截图翻译盖回的小字」1–23。
- 在检出 `kitty-tools-macos-overlay`（分支 `overlay-wip`，从 macos `15bcac45`）两批各一个提交：第 1 批排版（`ScreenshotOverlay.layout`
  交回 leftovers、`render` 交回 `Outcome`，截图页传每点几个像素），第 2 批卡片和文档。更新日志 0.8.0 发版时一起写（截图翻译一条 fix）。
- 用户随后「多检查几遍，看看还有没有能优化的地方，统一对标成熟产品」：第三个提交是复查修正。一是真截图探针
  （测试工程里临时的 `OverlayProbeTests`，留档在 `build/research/overlay-small-text-2026-11-08/`，用官网的应用截图 + 离线假译文），
  看出往外借空白会排到图标、色点、开关上去字擦花（识字框看不见它们）、字色取到旁边图标的颜色、窄栏里英文词按字母拆开；
  二是不看前面思路的独立复查（随机 3000 个版面叠字 14 次：排好的段按去字外接框、按方向筛障碍会漏掉跨边的；留原文的段会被
  邻段去字擦掉一条）。改成：每个排法都查「译文实际占的地方」（`Span.area`）和别的段原文、已排好译文逐个相交，伸出原文的地方
  原图里得是空的（`isBlank`）；词被拆开算放不下；用空白排的段译文那块另外去字（`Span.cover`）；留原文的段去字时一个像素都不动；
  字色只在原文框里取。单测加了复查复现的两种叠字、400 个随机版面的不变式、图标不被擦、留原文的段不被擦（改坏实测会失败）。
- 第二轮拍板（同一页第 2 版）6 项「全部按推荐」：E1 翻完总挂窄栏（看原文开关、拷全部译文；只有窄栏时不拦 Esc、看着原文
  关窄栏换回译文——这两处是我定的）；F1–F3 识字分段；G1 同时 3 段；H1 随 0.8.0。做的时候评审用真 Vision 实测推翻了 F1–F3
  的原始写法，改成：F1 只去「整行一个字、方、比正文高出三成」的（「Q 搜索设置」这种行首图标字分不出来，没做；单个大写字母
  的框也近乎方，按方不方删会删掉表格列标）；F3 按「宽 ÷ 加权字数」估字号、差三成且字号大的那行框也高才断（行框高度单独
  能差 1.45 倍）；F2 改成看整段（≥3 行、都短、对齐至多一行例外、宽窄差一半以上、没有接着往下说的），两两比分不开行距宽的
  窄栏正文。E1 评审另修了：重翻同一个选区从原图截（以前读的是译文）、失败时旧卡片照旧、马赛克缓存按图认。
- 第二轮做完又用真 Vision 复查了一遍（官网 1x / 2x 设置截图、合成的中英文对）：2 倍图侧栏三行粘着图标字（「合状态屏」「0程序坞预览」
  「8关于」）超出「至多一行例外」拆不开 → 放宽到四分之一的行，并把左对齐一列里往左歪出一个字的行首字去掉、框收回对齐线
  （截图翻译不再把这几个图标擦掉，识字结果里也没有乱字）；「8关于」宽出一截、字号估大四成被当成标题切开（框只高 8%，和设置页
  标题「通用」一样，靠高度分不开）→ 字号大的那行往左多出一个字以上的不拆；i、l 多的英文行接中文行被误拆（28 对里 4 对）→
  字宽按字估、只比同一种字的两行；大号单字（「序」「A」）在截图识字里被删 → 去图标只在截图翻译盖回时做。探针图上另看出
  选中的粉色按钮里的字译文排到按钮外、字色取成粉的（底色按去字范围外面那圈取，那圈已经出了按钮）→ 贴身那一圈八成同色时用它。
- Windows 的盖回（PLAN-v16 S1 / S1b）还没做，windows 分支的 PLAN-v16 补了一句照这次的规则。

### 截图翻译盖回：外部 PR #69（2026-12-04）

- PR #69（作者 sleepinginsummer，+2646 / −74）：PaddleOCR 检测模型（ch_PP-OCRv4_det 转的 CoreML，2.4 MB）+ 一批分段 / 图标保护 /
  字号启发式 + 合批并发翻译。审查和量测在共享笔记 `pr-69-review.md`；拍板页 https://claude.ai/artifact/AdYY5n7XUsteASMwJfJofT
  七条用户「全部按推荐」：
  1. **不收模型**：拿掉模型后官网 8 张英文截图的分段、出图和 PR 自带的两个 GitHub 场景测试几乎一样（只差一个「›」）；带上它每张识字
     慢 0.07–0.21 s、测试宿主常驻多 32–36 MB 且空闲回收放不回、更新包多 2.2 MB，CoreML 不在 §2 白名单、没带 Apache-2.0 许可，
     来路没和官方权重比对。以后真遇到 Vision 分不开的版面，带样本截图再评估。
  2. 本地收：作者的改动去掉模型文件后照作者署名提交（模型不进仓库历史），再加修正提交，PR 回复后关闭。
  3. 字号下限照 A1（3/4、不小于 10 pt），PR 的 4.5 / 6 pt 兜底去掉，放不下照旧进卡片（B1）。
  4. 方向按段：目标自动时非第一语言的段译成第一语言、第一语言的段留原文，整张都是第一语言照旧译第二语言（规则 mac-translate「截图翻译」）。
  5. 合批收（每批 ≤ 6 段 / 1500 字节），同时请求照 G1 不超过 3 个（批和逐段补的都算）；内置智谱 6 段一批 1.8 s、逐行对得上。
  6. 全 App 识字共用的 `mergingRows`（高度差不接）和 `splittingLabelColumn`（行距宽就拆）的改动去掉：「•」接不回去、中文窄栏碎成一行一段。
  7. 中文字号按墨迹高度还原（收），不乘 0.92 / 0.90（13 pt 的界面正文原来翻成 11.7 pt）。
- 另修了 PR 里的丢字：「We will…」的 We、「40% faster」的 40%（行首图标只在颜色和彩度都不同时才剥）；「macOS 15」「instead of 3」
  「Top 10」的数字（行尾数字要有填色胶囊才算角标，`Snapshot.isCapsule`）——1 倍小字的抗锯齿会让同一种黑字量出深浅不同的灰、把字框
  整个染上，所以按彩度和形状判断，不按占比。纯符号行照旧当段保护着。
- 已知：Vision 偶尔把一行副标题和下面的标签认成跨两行的一行（官网 1 倍设置页「…Multicolor is Multicolor」），这段按行距封顶排成
  5.8 pt（PR 原样也是）；智谱、谷歌这类服务图标和卡片标题被接成一段时连图标一起擦掉（原来就有）。
- 手测 HANDTEST「截图翻译盖回：PR #69」1–8。

### 截图翻译盖回：macOS 27.3 的行框（2026-12-16，进 0.11.1）

- 开发机 2026-12-15 升到 macOS 27.3 后，`ScreenshotReadingTests.englishArticleRendersChineseAtReadableSize` 1 倍、2 倍每次都挂（升级前的代码也挂）。
  实测同一张 16 pt Helvetica、行距 26 的四段英文：27.3 的 Vision 给每行的行框高 14–20.8 pt，同一段里忽高忽低（原来约 16）。
  多行段原来不量墨迹（`measure` 只量单行段），字号退回「行框的 95%」，于是 1 倍图最后一段排成 21.7 pt、其余 17.2 pt，2 倍图整张
  19.7 pt——是真回归，不只是测试门槛。
- 改法：`Snapshot.textRows`（原 `baselines`）切行时一并交回每行有字的排数，多行段每行都量到时取最高的一行当 `inkHeight`
  （没有降部的行矮一截：`customers.` 只有 9 px，满行 16 px）；行距紧、上下行连在一起、行数对不上时照旧退回行框。修后行框原样和
  统一成 16 pt 出的字号一样：1 倍 18.1 pt（最后一段 17.8：正文判定还看行框，它被算成非正文、按自己的字形还原）、2 倍 17.5 pt。
  行框正常的系统上多行正文的中文也从「行框 × 0.95」估的 17.2 pt 变成按墨迹的 17.5–18.1 pt（大 2–5%）。
- 测试不再断言 Vision 的行框高度，改成断言墨迹高度（14–17 pt）和排出来的四段字号（16–19 pt、相差不到 0.5 pt）；改之前的代码在 27.3 上
  照样挂这几条。量数用的离屏探针（不开窗口）：`ScreenshotOverlay`、`ScreenshotRegions`、`OCR`、`Shell/Subprocess.swift` 加一个画图的 main、
  `Log` / `Redaction` 写个空壳，`swiftc -swift-version 5 -enable-bare-slash-regex -parse-as-library -Onone` 几秒编好，在沙盒外跑
  （沙盒里 Vision 报 e5rt 错）。
- 没动：正文判定（`bodyLineHeight`）、非中日韩译文的基准字号（行高 × 0.9）、去字范围这些仍按 Vision 行框；27.3 上中文原文的行框
  会不会也虚高、中译英会不会跟着变大没量过，遇到再看。

### 翻译短时缓存（issue #70，2026-12-05）

- 来历：issue #70（lqy007700）查单词时同一个词短时间内反复翻、每次都重新请求。拍板页 https://claude.ai/artifact/5nWf1kffsgsuqBYDwxiZaW
  「全部按推荐」（用户 2026-12-05）。对标：OpenAI Translator 有（内存 LRU 500、不过期，↻ 换键绕过、命中不加标记）；Bob 作者明确不做
  （句子很少完全一样、单词太短）；Easydict #281、Pot #902 有人提了没做。
- 原来已经不重复请求的：输入翻译热键再打开（保留上次的）、复制即译复制同一段（不弹）、折叠的服务点开再折叠再点开。翻译历史当不了缓存
  （落盘、只存主结果一个服务、可以关）。
- 做法（规矩在 mac-translate §4「短时缓存」）：内存、5 分钟、50 条、不加设置项；只给翻译浮窗；键 = 服务整份配置 + 请求；只存完整翻完的；
  卡片「重新翻译」和 ⌘R 绕过；命中直接出完整结果、不加标记；锁屏、退出、清空翻译历史时清。静默替换、截图盖回不用。
- Windows：下一份 Windows PLAN 照同一套规则跟上（A9），这次没动。

### 应用别名（2026-11-09）

- 目标：和 Raycast 的应用别名一样，用自己选的词快速找到应用。入口在 设置 › 启动器 › 应用别名；独立于内置命令和脚本的「命令和别名」页。
- 一个应用可以有多个别名，中英文逗号、分号、换行分隔，保留词内空格。原名、中文名和原来的拼音匹配继续有效；别名也支持大小写 / 全半角折叠、拼音和首字母。完整输入别名时对应应用排在普通结果和无参数脚本前面；同别名的多个应用保持使用习惯排序。带参数的内置命令、脚本仍走原来的模式；文件模式保留「整句匹配应用」的已有行为。
- `Prefs.launcherAppAliases` 保存 JSON（稳定标识 → 输入原文），默认空，随设置导出 / 导入、全局同步。标识优先 bundle id；没有标识才用标准化路径（用户目录缩成 `~`）。同一 bundle id 的副本共享别名，缺席的应用不清配置，重新安装继续用。结果 id / target 不变，收藏、使用记录、打开动作不受影响。
- 每个应用的输入最多 256 字，总 JSON 最多 65,536 字（和设置归档 `.text` 一致）；编辑不自动改写原文，匹配时再解析。搜索索引只在偏好原文或应用目录变化时重建，清空后旧别名不会留在缓存里。应用目录沿用后台扫描，不在每次输入时扫磁盘。
- 验证入口：`AppAliasTests`；屏外截图 `SnapshotProbeTests/appAliases()`（`settings-app-aliases*` / `launcher-app-aliases*`）；真机清单见 HANDTEST「应用别名」。本次开发机只有 Swift 6.0.3 命令行工具，完整 Xcode 构建、单测和界面截图待补。

### 脚本命令（0.8.0，2026-11-07）

- 用户 2026-10-28 问能不能自己写脚本加启动器的命令，当时出了两份拍板页（脚本命令 13 项、模块化总路线 19 项）说先不做；
  2026-11-07「启动器的自定义脚本可以开始做了，随 0.8.0 一起发布……主要看看市面上热门的工具是怎么实现的」，附了一张
  「名称 / 别名 / 启用」三列表的截图。调研八家（Raycast 脚本命令、Alfred Workflow / Script Filter、LaunchBar 动作、macOS 26
  聚焦和快捷指令、uTools、HapiGo、PowerToys Run / 命令面板、Quicker），截图是 HapiGo 设置里的「扩展」页（它没有插件平台）。
  拍板页在原链接上改成 17 项 https://claude.ai/artifact/XXkottuFbfgdudz9UsANFb（源文件在主检出
  `macos/build/research/script-commands-2026-11-07/decisions.html`），用户「全部按推荐」。总路线「脚本命令 → 脚本列表 →
  JS 扩展」这次做前两层，JS 扩展照总路线以后另出拍板页。在检出 `kitty-tools-macos-scripts`（分支 `scripts-wip`，从 macos
  `29c2d080`）分四批做，各一个提交。对标只写在这里和注释里。
- 写法（A1–A3）：一个文件一条命令，开头注释 `@kitty.title`（不写用文件名）/ keyword / icon（emoji、SF 符号、同文件夹的
  图片）/ mode / description / package / argument1–3（占位文字或 JSON）/ confirm / timeout，也认 `@raycast.` 的同名字段
  （fullOutput 是全文，compact / silent / inline 都当岛上一行），注释 `#` `//` `--` 都行；第一行 #! 决定解释器，Kitty 自己
  调（不要可执行权限）；`.template.` 不列，扩展名像脚本却没有 #! 的记原因。默认文件夹在数据目录 `scripts/`，另加的文件夹
  只读、不扫子文件夹（`Prefs.scriptFolders`，不注册默认值）；每次呼出启动器在主线程外重读（ponytail：几百个脚本时改按修改时间）。
- 运行（B3 B4）：工作目录是脚本所在文件夹，标准输入是空的，环境只给 HOME / USER / LOGNAME / SHELL / TMPDIR / LANG / SSH_AUTH_SOCK（2026-12-25：没有它 git、ssh 用不了钥匙）+ PATH +
  KITTY_SCRIPT_DIR / KITTY_DATA_DIR / KITTY_VERSION；PATH 第一次用时 `$SHELL -l -i` 读一遍记进偏好（`Prefs.scriptShellPath`，
  不注册默认值），3 秒没读到用 /opt/homebrew/bin:/usr/local/bin + 系统目录、这次运行不再试；默认 60 秒超时、岛上「停止」
  （`Subprocess` 的 stopsOnCancel，只停脚本本身，ponytail：它起的子进程可能留着）；输出去颜色码、最多读 1 MB。
- 输出（B1 C2）：island 最后一行 / paste / copy / full（启动器里原地的输出页，↩ 粘贴、⌘C 复制、Esc 返回）/ list（一行
  「标题⇥副标题」或 Script Filter 的 JSON，停手 0.15 s 重跑、杀掉上一次、每次最多 10 s，结果行 Kind `scriptResult`）/ none；
  出错一律岛上红字最后一行。参数（B2）：「别名 / 标题 空格 文字」，必填没填时副标题「输入「tq 空格 城市」」。
- 安全（B5）：拖进设置导入先看全文；带下载标记的脚本第一次跑之前启动器里先给全文（↩ 运行就去掉标记，去不掉的这次运行里记着）；
  写了 confirm 的上膛（危险色）；自己写的、改过的不问。界面上写明「以你的身份运行，能用 Kitty Tools 已有的授权」。
- 「命令」表（C3 C4）：内置 12 个关键词命令 + 14 个系统命令 + 自带脚本 + 我的脚本，每条别名和开关；别名改了旧词不再认，
  只存改过的（`launcherCommandAliases` / `launcherCommandsOff`，注册默认值 ""，跟着设置导出、同步——E1）；内置命令不改各自的
  解析，搜索一开头把别名换回原关键词、原关键词改掉 / 关掉的挡掉（`LauncherCommands.canonical`）；撞词（含网页搜索关键词）描橙框。
- 自带 9 个（D1 D2）：Unix 时间戳 time、JSON 格式化 json、UUID 生成器 uuid、进制转换 bcvt、URL 编码 & 解码 url、Base64 编码 &
  解码 b64、正则表达式测试 regt、切换深色模式 dark、防止睡眠 awake（2026-11-12 删掉，换成保持唤醒插件），`Resources/scripts/script-*.sh`（打进包里平铺），只用 zsh 和
  osascript（JavaScript）——python3 / swift 在没装开发者工具的 Mac 上一跑就弹安装框，jq 在 15.0 上有没有没核实。随 App 只读、
  跟着更新，「命令」表里右键「复制一份到我的脚本」（同时关掉自带那条）。flomo、简悦要账号，不自带。搜索菜单栏（D3）另立一项。
- 不做：每个脚本的全局快捷键、定时刷新的 inline、按内容自动出现、只跑一次的本地过滤列表、选中文字交给脚本、脚本商店、
  Windows 版。脚本文件不同步、不进设置导出（E1）；归启动器功能，「脚本命令」开关默认开（E2）。
- **第 1 批**（`7c5ea76e`）：脚本库、运行、启动器里的行、下载脚本先看全文、四种输出；**第 2 批**（`85f478cb`）：参数、全文、
  列表；**第 3 批**（`bda29731`）：「命令」表和脚本设置；**第 4 批**：自带 9 个脚本和收尾。单测 `ScriptCommandTests.swift`
  （解析、真跑临时脚本、读文件夹、启动器、命令表、自带脚本真跑）；截图自检 `SnapshotProbeTests/launcherScripts()`
  （图以 launcher-scripts 和 settings-launcher-scripts / -commands / -script-guide 开头）。待手测 HANDTEST「启动器脚本命令」。
- 2026-11-07 真机反馈三条（测试包「脚本命令」），直接改：① 启动器设置页太长 → 那张表挪进推进去的「命令和别名」页
  （`LauncherCommandsPage`，同网页搜索的详情页），「脚本命令」一节收成几行、查找路径挪进说明页；② 不知道脚本怎么写 →
  加「怎么写脚本」说明页（`Settings/ScriptGuide.swift`：三步、查天气的例子能复制 / 直接新建、字段表、列表格式、运行环境、
  安全和同步），「新建脚本」后岛上说在启动器里输 hello；③ 表里没有汇率换算 → 关键词命令加「汇率换算 汇率」：别名出用法提示，
  关掉后计算器不换算货币、不取汇率表、不出货币候选（算式、单位、进制照算）。
- 2026-11-07 独立评审（一个没看过我结论的 agent 从头审 6 个提交，15 条 + 3 条待确认）后修：「先看一眼」最多显示 256 KB，
  比这还长的写明没显示全、不让在启动器里运行 / 导入（原来只读 64 KB、不说截断）；看全文那一页按住 ↩ 的连发不放行、
  全文没读到不放行、⌘1–9 / ⌘Y 这些不对着后面的行；列表脚本的结果排在普通结果**前面**、不再吞掉普通结果（「time machine」
  照样搜得到时间机器；跑失败了、下面又有真结果时不留错误那行），结果到之前按 ↩ 等到了再执行第一条（原来粘的是上一次的）；
  LANG 拼出系统里没有的（en_CN）退回 en_US.UTF-8；Subprocess 停不掉的 1 秒后补 SIGKILL（交互 zsh 不理 SIGTERM，读 PATH 的
  3 秒超时原来不管用）、输出写到上限 4 倍就停；登录 shell 读 PATH 几个脚本共用一次、不跟着列表撤掉；别名 / 关掉的偏好改成
  64 KB 的 text 类（原来超过 4096 字导入、同步会被删掉），别名存原样（输入框光标不跳）、改成另一条开着的命令自己的关键词时
  原来那条优先；符号链接的脚本也读；读的时候又要读的读完再读一遍；确认过的去掉下载标记后不再记着；复制自带脚本去掉下载标记；
  自带脚本：进制超过 2^63−1 报错、时间戳超过 13 位报错、认 Z 和 +08:00 时区、JSON 有系统 jq 时用它（大整数不丢精度）。
  没改（ponytail）：改了别名后 tx、remind、「本机ip」这类同义词照旧认；关掉 open 连带关掉空格开头的文件搜索。
- **第二轮**（2026-11-07，用户四问：给 AI 的开发规范、图标能不能用图片地址 / 网址、我的脚本要排最前、对照业界标准）：
  拍板页 https://claude.ai/artifact/MQm71TJZzcANmCNniBoa8i（源文件在主检出
  `macos/build/research/script-commands-round2-2026-11-07/decisions.html`），用户「全部按推荐。在 Kitty 里直接让 AI 写我的意思
  就是一份给 AI 的写法说明，不是让 AI 写」——所以 A1 从「启动器里原地让 AI 写」改成**只给一份写法说明**（Kitty 不调模型），
  D2 的「用 AI 写脚本」换成「复制脚本写法说明（给 AI）」。三批各一个提交：
  - 第 1 批（`7b3198f9`，A1 A2 D2）：`Launcher/ScriptAIGuide.swift`（中文 Markdown：格式、字段、六种结果方式、列表、环境、硬规矩、
    例子，最后一段留给用户写想做什么）；设置「脚本命令」加「让 AI 来写」（复制写法说明、从剪贴板新建——去 ``` 围栏、要 #! 开头、
    按关键词起名、先看全文再存）；启动器两条内置动作「新建脚本」「复制脚本写法说明（给 AI）」。
  - 第 2 批（`f8519ba7`，B1 B2 C1）：`@kitty.icon` 能写 https 网址（下载一次、10 秒、≤1 MB、必须是图片，按网址 SHA-256 存进
    数据目录 `script-icons/`，以后只读缓存；http 不认；ponytail：缓存不清理）、`@kitty.iconDark`；读不出来 / 下不下来的原因在
    「命令和别名」那一行橙字（`Launcher/ScriptIcons.swift`）。「命令和别名」我的脚本 → 自带脚本 → 关键词命令 → 系统命令、
    组里按名字排，上面「全部 / 我的脚本 / 自带脚本 / 内置」和「只看开着的」。
  - 第 3 批（D1 D3 D4）：脚本行 ⌘K 接在「打开」后面加「编辑脚本 ⌘E」「改别名…」（打开设置的「命令和别名」只列这一条、别名框
    拿焦点，`SettingsNavigation.focusedCommand`）、「关掉这条命令」（启动器留着重搜，岛上「撤销」）；自带的没有「编辑脚本」，
    ⌘E 是「复制一份到我的脚本」（同时关掉自带那条；包里那份不在原地改）；出错的岛上带「看输出」（叫出启动器原地显示这次的
    输出 + 错误输出，同全文页；只留最近一次，自己停的、没输出的不带；启动器功能关着不叫）；编辑用脚本文件的默认 App，但它
    得在「能开纯文本」的 App 名单里（白名单：终端、Python Launcher 这类一开就跑的都不在），否则退回纯文本编辑器，说明页写了怎么换。
  - 第二轮独立评审（一个没看过我结论的 agent 审三批，12 条）后修：「看输出」先叫出启动器再换上输出页（收起超过 60 秒呼出会清查询、
    顺手关掉输出页）、换之前停掉正在跑的全文脚本；**下载来、没看过的脚本不碰网址图标和脚本文件夹外的图**（扫描时去掉，
    `ScriptCommand.dropUntrustedIcons`：网址能当信标，别处的图会弹文件夹授权框）；网址图标改成 ephemeral 会话、整次 10 秒
    （`timeoutIntervalForResource`）、`bytes(from:)` 边收边数超过 1 MB 就停、跳到 http 的不要；读到的图在主线程外解成 96 像素的
    小图再画（1 MB 的 PNG 可以是几万像素见方）；本地图标跟着符号链接看真文件、只读普通文件、最多读上限 + 1 字节；编辑器从
    终端黑名单改成白名单；「撤销」在启动器收起时不重搜；「改别名…」按 id 只列那一行（原来按名字搜，复制出来同名的也跟着出来）；
    速查表补 ⌘E。
  - 空状态（用户问要不要在脚本文件夹里放示例脚本；推荐不放——放进去就是一条真命令，新用户还得自己删，同类产品也只给模板
    和例子库）：一个自己的脚本都没有时，「脚本命令」和「命令和别名」的「我的脚本」组各一行「还没有自己的脚本」带「用例子新建」
    （查天气，`ScriptLibrary.newExample`，说明页的「用它新建」同一个）。
  - 设置收紧（用户：网页搜索与快捷链接也做成进入详情编辑、通用的「功能」占满了右边，「两个都改」）：启动器页「网页搜索」一节
    只留一行，列表进 `Settings/WebSearchPage.swift`（编辑页从它再推进一层）；通用页「功能」只留一行，开关进
    `Settings/FeaturesPage.swift`，通用页的页头挪进自己的 NavigationStack。规矩写进 mac-whisker settings「一页里列不完的一组
    东西收成一行推进去」。
  - 默认别名统一英文（2026-11-08 用户：「为什么这两个是中文，不应该统一英文吗」）：「命令」表里新建提醒的默认别名 提醒 → remind、
    汇率换算 汇率 → currency（都是原来就认的词，不用切输入法）；中文和 tx、huilv 照旧认。提醒的用法提示写打的那个词，表里改了
    别名时例子里的关键词也跟着换（`LauncherCommands.relabel` 换「「关键词 」」）。
- **第三轮评审**（2026-11-08，用户「多检查几遍，然后看看有没有还能优化的地方，统一对标成熟产品」）：三路独立审查（正确性 /
  安全 / 界面，各一个没看过我结论的 agent）合起来 37 处，全部修了，三个提交：
  - 安全（`42b2244e`）：双向文字控制符（U+202A–202E、2066–2069、200E、200F、061C）能把一段命令显示成注释——看全文那一页
    和导入表单把它们标成「⟦U+2067⟧」、有就不放行（`ScriptCommand.revealed`、`ScriptReading`）；读下载标记跟着符号链接看
    两头、去标记两头都去；导入存的是看的时候读到的字节（`ScriptLibrary.save(Data)`，删掉 `importScript`：原来会把链接原样
    复制、预览开着时文件能被换掉）；没看过的下载脚本不靠别名抢第一行、全文显示出来 1 秒内的 ↩ 不算（`reviewDwell`）；没看过
    的下载脚本子文件夹里的、本身是链接的图标也不用；扫描之后才换成下载来的，跑之前（主线程外）再看一眼标记、不跑。
  - 正确性（`39201035`）：列表脚本写 confirm 解析成读不成的原因（打字就跑，确认不了）；已经在传参数的行 ⇥ 不补全；列表重跑时
    ⌘C / ⌘↩ / ⌘N 不对着旧结果；列表超时说真用的秒数；自带进制、时间戳加 `setopt extended_glob`（非交互 zsh 默认不开）；
    折叠后变长的标题（ß）按原样输入切参数；输出页 ↩ 挡连发；启动器关着时「看输出」不留过期页；读 PATH 时被撤掉的列表不起进程；
    **全文脚本跑着时启动器收起了接着跑**（岛上「正在运行」带「停止」，跑完说一声带「看输出」；`lastFailure` 改名 `lastOutput`）；
    「还在运行」那座岛也带「停止」；去颜色码前先看有没有 ESC / 回车。对标时补上参数 JSON 的 `percentEncoded`
    （社区库 110 个脚本这么写；`ScriptCommand.passed`，RFC 3986 unreserved 以外都编码）。
  - 界面：报错用红字（systemRed，不取 `Style.danger`）、看不全 / 藏着字符 / 输出截断是橙字；看全文 / 输出那一页 ↑↓ 滚一小段、
    PageUp / PageDown 滚一屏（`LauncherModel.PageScroll`），读屏名「脚本全文」「脚本输出」；「运行」在不能放行时禁用、
    「先填参数」不画成主按钮；Esc 键帽大写；「命令和别名」页脚写实际的优先级、开关 mini、
    名字悬停提示「在访达中显示」并给读屏动作；`SettingsPushRow` 的 › 同可排序列表（`chevron.forward` tertiary）；设置侧栏
    搜脚本 / 别名 / AI 能到启动器页；导入表单主按钮 `BrandButtonStyle`、第一行不是 #! 的不让导入、加「选择文件…」；两处
    「查天气」例子合成一份（`ScriptLibrary.example`，写法说明直接引用；`curl -sS --max-time 10`、出错写 stderr）；速查表补
    全文 / 输出页的 ↩ ↑↓ Esc；Base64 换不带字的符号；功能全关时「N 个功能都关着」。
  - 复查（一个没看过改法的 agent 审这三个提交，修在第四个提交里）：只拦双向控制符不够——零宽字（200B、2060、FEFF、00AD、标签字符）、
    单独的回车、换行类字符（2028、2029、0085、\v、\f）、NUL 放在 # 前面，# 就不在词首、不算注释，显示出来却像注释（zsh、bash
    实跑过）：改成 `ScriptCommand.hidden` 按类别判断（默认可忽略、控制、格式、换行类拦；\r\n、emoji 里的 ZWJ 和变体选择符不拦；
    不换行空格、全角空格只标出来不拦），不是 UTF-8 的字节也不放行；下载来没看过的「关键词 空格 参数」那一行也不排最前；
    导入 `.template.` 的模板说清楚要填值改名才列出来、点开头的去掉点；「命令和别名」页脚写准（只打这个词时脚本排第一，接了空格
    和文字时内置命令先认）；看全文那 1 秒里「运行」画成禁用（`ScriptReview.isSettled`）；导入后岛上那句按能不能跑说。
  - 没改（设计层面，记在这里）：信任只认下载标记——git clone、curl、Homebrew 拿到的脚本没有标记、不先看全文；同一个用户下的
    别的程序能往脚本文件夹放脚本、借 Kitty 的授权（「以你的身份运行」这个拍板本身的代价）；看全文只覆盖这一个文件，`source`
    进来的同目录文件看不到。符号链接的脚本工作目录、相对图标按链接所在的文件夹算（不按真文件）。
  - 对标（Raycast 脚本命令官方说明、Alfred Script Filter、社区脚本库计数）后的差距出了第三轮拍板页 https://claude.ai/artifact/3JNjBqx61xWRT4nrwoWA3S（源文件在主检出
    `macos/build/research/script-commands-round3-2026-11-08/decisions.html`）：全文边跑边显示 / 颜色 / ⌘R，列表 url、path、
    icon、autocomplete、text.copy、只跑一次自己过滤，下拉 / 引号 / 密码参数，每条命令的快捷键，新建表单。
- **第三轮对标**（2026-11-08，用户「全部按推荐」：11 项按推荐答案做，四批各一个提交，在 `scripts-wip`）：
  - 第 1 批 全文那一页（A1–A3）：**边跑边显示**——`Subprocess.run(live:)` 给了就把错误输出并进标准输出（同一个句柄，先后
    同终端；结果的 error 是空的，出错那一句从输出的最后一行取），每 0.25 秒（和看输出大小的那一轮一起）交一次写到现在的，
    末尾写到一半的 UTF-8 字先不交（不闪「�」）；页上正文原来停在底部就跟到新的底部、往上翻了不跟（`ScriptPageView.follows`），
    小字「正在运行… 已 12 秒」（`TimelineView` 一秒一次的普通文字）。**认终端颜色**——`Launcher/ScriptTerminal.swift`（纯函数）：
    SGR 的 16 色用系统色（黑白换成文字主次色、浅色里黄压暗）、256 色、24 位、背景（淡 0.25）、粗体 / 斜体（`inlinePresentationIntent`）、
    暗、下划线、删除线；冒号子参数的写法整段去掉不认。单独的回车同终端回到行首、后面写的盖掉这一行（`ScriptCommand.carriageReturns`，
    `clean` 也改成这样：进度条只留最后一帧，岛上一行、列表行、粘贴的都跟着）。页上只排前 10 万字（`LauncherModel.outputDisplayLimit`
    挪到模型里，`ScriptOutput.show` 一次算好纯文字和带颜色的）。**⌘R 重跑**——全文那一页和「看输出」打开的那一页都能，用同样的
    参数（`ScriptOutput.arguments`）、按脚本现在的样子（改完再跑一次），结果都在这一页上看（不是全文模式的也一样）；还在跑、写了
    confirm 的（重跑不该绕过「按两次」）不跑，脚本不在了岛上说一声；底栏「重跑 ⌘R」，速查表补一行。`runScript` 多一个 live 参数。
    ponytail：边跑边看每次从头读临时文件（最多 1 MB，一秒 4 遍），慢了再只读新增的。
    评审（一个没看过改法的 agent，7 处，修在单独一个提交）：⌘R 重跑的粘贴 / 复制脚本跑着时启动器收起了，按它自己的模式交、会把
    结果粘进前台 App——收起后一律按全文交（岛上「看输出」）；`clean` 改成回车盖行后，只拿 \r 分行的输出（AppleScript 的
    `return`、这样分行的 JSON）只剩最后一行——没有别的换行时 \r 当换行，\r 后面只跟着颜色码的不盖（\r\e[K 清行再写照盖）；
    显示截断按收拾前的字数算、提示按收拾后的算——先收回车再截、`ScriptOutput.isCut` 记截没截；截在控制码中间显示出参数——
    `ScriptTerminal.droppingPartialEscape`；**每 0.25 秒把 1 MB 全收拾一遍、排 10 万字，主线程跟不上**——跑着时只排最后
    2 万字（`showLive`、`liveDisplayLimit`，从一行开头起）、纯文字跑完再算；进程结束后还交出一个空的——睡醒先看撤没撤；
    按住 ⌘R 连发——不算连发。没改：错误输出并进来后和标准输出共用 1 MB（写在错误输出里的进度条也占），ponytail。
  - 第 2 批 列表结果（B1–B3）：JSON 每条多认 `url`（有协议的；`file:` 当文件）、`path`（~ 展开、相对的按脚本文件夹算；社区写法
    `type: file` 的 arg 也当路径）→ ↩ 打开（不记使用），网址行 ⌘↩ / ⌘C 复制网址，文件行 ⌘↩ 在访达中显示、⌘Y 快速查看、⌘C 复制路径、
    ⌘K 多「快速查看」；行右侧写「网址」「文件」（拍板写的是「打开」，做出来和底栏左边的种类名重复成两个「打开」，改成种类、↩ 打开写在
    底栏主动作上）。`icon`（字符串同 `@kitty.icon` 但不认网址：一列几十条各下载一次、还能当信标；对象 `{"type": "fileicon", "path"}`
    取那个文件在访达里的图标——新的 `ScriptCommand.Icon.file`，`ScriptIcons.fileIcon` 主线程外取 `effectiveIcon` 画成 96 像素，
    超过 300 张整批忘掉重取；`{"path"}` 是图片），文件结果没写图标时用它自己的图标；`autocomplete`（⇥ 填成「打的关键词 空格 它」，
    普通列表接着重跑）；`text.copy`（⌘C 复制它；⌘↩ 仍复制 ↩ 会用的那个，所以 ⌘K 另列「复制结果」）。**`@kitty.filter`**（只认列表，
    写了就不收参数）：这次呼出里第一次打到「关键词 空格」跑一次（`filterTask`，打字不撤它），结果按标题、说明、拼音全拼和首字母过滤
    （`LauncherModel.filtered`：`LauncherMatch.score` 大于 0 的按分排、同分按脚本给的顺序），收起时清掉；没跑成的那一行不过滤。
    两份写法说明（给 AI 的、设置里的）补上这些字段。
    评审（一个没看过改法的 agent，9 处，修在单独一个提交）：**自己过滤的脚本结果晚到时一律重搜**——眼前已经换成别的查询时选中
    跳回第一行、上膛被撤、另一条列表脚本被重跑：现在只在还在打这条脚本时才重搜（并留住手动选的那一行）；**「还在等结果」不分
    脚本**——一条在跑时别的脚本的行 ↩ / ⌘C / ⌘N 都不认：按脚本分（`isPending`，`listPath`）、⌘↩ 也看；**没跑成的那行一直挡在
    前面**——下面有别的结果时不留它（同普通列表），不再打这条脚本时忘掉、再打到它重跑一次；文件图标并排取，断了的网络盘会
    占满共用线程——排队一张一张取（`fileQueue`）；图标缓存在画图标时清、会清掉正在显示的、图片图标不限——改成在读完时清最早的
    （`settle`，最近 300 张）、读完时已被挤掉的不放；`file:` 网址不展开 ~ 和相对路径、`/` 或 ~ 开头的网址不认、`"path": ""`
    挡住 arg、不能选的行也写「网址」——都修了。没改：网址什么协议都交给系统（同在访达里点链接，要 ↩），评审建议只放 http(s)，
    `raycast://`、`obsidian://` 这类要能开，没收紧。
  - 第 3 批 参数和新建（C1–C3、D2）：**下拉**——参数 JSON 的 `"type": "dropdown"` 带 `data`（title 给人看、value 交给脚本；
    一个选项都没有的当普通文字）：正在打的是它、还没对上某个选项时（`Invocation.typing`，最后一个字是空白算下一个），选项按打的字
    过滤（认拼音）排在脚本那一行前面（`.prompt` 行，目标前缀 `LauncherModel.choicePrefix`，右侧「选项」，主动作「选这个」），
    ↩ / ⇥ 填进搜索框（带空白的括上引号，后面还有参数的接空格）；填的不是选项时那一行写能选什么、↩ 只响提示音
    （`ScriptCommand.invalidChoice`）；交给脚本前换成 value（`passed`，先换再做网址编码）。**引号**——不止一个参数时
    `"…"`、`“…”` 括起来的算一段，最后一段整个括着的去掉引号；一个参数的照旧整段（`split`）。**密码**——`"type": "password"`：
    行上写「•••」、跑之前清空搜索框（全文输出时启动器留着，不清一直看得见）、使用记录按关键词记不按打的字（`record`）、
    打着没跑就收起的也不留到下次呼出；说明页写明打的时候搜索框里看得见。没做真遮挡（拍板的推荐）。**新建表单**——
    `Settings/NewScriptSheet.swift`：名字、关键词、结果给谁（六种）、用什么写（zsh、JavaScript、AppleScript、Python），
    `ScriptLibrary.template` 生成开头几行 + 一段能直接跑的示例（各语言 × 各模式单测里都能读成命令，zsh / JavaScript /
    AppleScript 真跑过），文件名按关键词（没有按名字）、扩展名按语言；设置里的按钮和启动器里的「新建脚本」
    （`SettingsNavigation.showsNewScript`，打开 设置 › 启动器 再盖上）是同一张。删掉原来的固定模板和 `newScriptAndEdit`。
    评审（一个没看过改法的 agent，9 处，修在单独一个提交）：**只有一个参数的下拉，选了带空格的选项填进去括着引号**，一个参数的
    不去引号，对不上选项、↩ 只响——一个参数的不括引号；列表脚本的下拉没对上选项也每打一个字跑一次——不跑；表单挂在启动器页
    那一节上，那一节不在屏上就出不来、标记一直留着——挂到设置窗根上（同速查表），速查表 / 欢迎引导盖着时启动器那条不叠；
    一个选项的标题正好是另一个的 value 时认错——先认一字不差的标题、再不分大小写、最后 value；没配上的引号里打空格就算到下一个
    参数、最后一个参数里有空格就出界——没配上的引号拿走剩下的全部、打到最后一个就一直是它；`""` 填回去变成空的——`quoted("")`
    是 `""`；按住 ⌃ / ⌥ 时的说明连密码一起显示、⌃↩ / ⌥↩ 拿密码去网页 / 访达里搜——打着密码时这两样都没有；看全文后下拉不对
    不响——响；列表模板的提示教人写 confirm（列表写了读不成）——列表的提示换成 `@kitty.filter`。没改：`"a"b` 这种引号在词中间的
    切成两段（和 shell 不一样，少见）。
  - 第 4 批 每条命令的快捷键（D1）：「命令和别名」表多一列「快捷键」（同快捷键页的 `HotKeyRecorder`，`KeyTarget.command`，
    宽 116；规矩同全局动作——要带修饰键、不收通用编辑键、不认连按两下；和全局动作、别的命令两边一起查重；录错 / 注册不上的
    原因写在那一行下面）。存在 `Prefs.launcherCommandHotKeys`（编号 → 组合的 JSON，注册默认值 ""，`.text`，跟着设置导出、同步；
    读的时候 `LauncherModel.commandHotKeys(fromText:)` 按录制框的规矩过一遍、最多 200 条——文件和同步来的是不可信输入）。
    注册在 `HotKeyCenter`（各动作之后注册：撞了的是命令这边失败；热键 id 从 `commandBase` 起；`commandFailures`），
    只注册此刻能做事的（`LauncherModel.canRunHotKey`：启动器功能开着、那条开着、脚本这台 Mac 上有且脚本命令开着、关键词命令
    的功能开着且还有别名、系统命令都在）——别的 Mac 上没有那条脚本就不注册；脚本加了 / 删了（`ScriptLibrary.onChange`）、
    表里开关 / 别名 / 脚本命令总开关变了时 `reloadCommandsIfChanged`。按下（`LauncherModel.runHotKey`）：不要参数、不用确认、
    看过全文的脚本直接跑（不打开启动器，粘贴的粘进眼前的 App；全文输出的打开启动器看）；要参数的、列表的、写了 confirm 的、
    下载来没看过的打开启动器做按 ↩ 的那一步（填好「关键词 空格」/ 上膛 / 先看全文）；关键词命令打开启动器填好「关键词 空格」；
    系统命令要确认的上膛、别的直接做；使用只记总数。设了命令快捷键时启动器的面板在启动时就建好（模型在建面板时接线），没设的不建。
    没做：速查表里不列这些（表本身就是它们的清单）；快捷键不认连按两下修饰键。
    评审（一个没看过改法的 agent，8 处，修在单独一个提交）：**注册会过时**——只有那一页的 onChange 跟，⌘K「关掉这条命令」、
    「启用脚本命令」改了不注销（关掉的脚本的组合还在所有 App 里吞键）：改成 AppDelegate 看着偏好变化调 `reloadCommandsIfChanged`；
    **删掉的脚本、别的 Mac 同步来的组合留在偏好里一直挡着查重**（没有那一行、清不掉）：查重只算这台 Mac 上有的命令
    （`HotKeyCenter.knowsCommand` → `LauncherModel.hasCommand`；偏好里的不删，那台 Mac 还要用）；截图框选、状态屏停热键前只看
    动作的热键，只设了命令快捷键的人截一次图就全没了：看 `HotKeyCenter.isActive`；有一条注册不上时每次都当变了、整个重注册：
    和上次要注册的比（`commandAttempts`）；**热键 id 按排在第几**，重新注册后排着队的事件会落到别的命令上：每条命令这次运行里
    一个固定的号、不复用，只认此刻注册着的；全文脚本的快捷键会停掉眼前在跑的那一页：它自己在跑就交给「还在运行」，别的在跑
    就交给岛；⌘K 菜单开着时按，上膛的那句压在菜单下面、菜单第一项一按就跑：先收起菜单；录屏「显示按键」不显示命令的快捷键：
    补上。没改：超过 200 条时多出来的读不进（按编号排前 200 条，ponytail）。
  不做（拍板页「不做的」）：外部 AI 直接读写脚本（要开本地接口）、官网 llms.txt、AI 写完直接运行、自动加执行权限、调试日志页。
- 真机反馈（2026-12-25）「每次更新后脚本命令就失效了，只有重新点击插件页面就又好了」：App 重新打开后 `ScriptLibrary` 是空的，只有
  呼出启动器、打开触控板手势 / 鼠标按键的设置才读；手势、鼠标键、主界面格子直接走 `runHotKey`，列表里没有就只响一声。和更新本身
  无关（脚本编号、下载标记不随换包变），菜单栏 App 平时不退出，更新是最常见的重开；设过命令快捷键的启动时就读了，碰不到。
  修在 `LauncherModel.runHotKey` 一处：**列表里没有这条脚本就先读一遍、读完接着跑**（`rereadScripts` → `ScriptLibrary.refresh(within:)`；
  条件是「没有」不是「没读过」，启动时那块盘没接上、读成没有的也管），等着时再按不多跑，1 秒后岛上说在读，5 秒没读完说脚本文件夹
  没有反应、这次不跑（过后不会突然跑起来），读完还是没有说它不在了。**以后新加的入口也走 `runHotKey`，不自己读。** 命令快捷键在
  读完前先都注册着（`holdsHotKey`），第一遍读完按真有的收；主界面开着时读完当场补上脚本格子。启动后闲下来（`prewarmPanels`，3 秒）
  另读一遍，为的是主界面格子第一次打开就在；代价是主线程外 3–6 毫秒（自带 8 个加自己 10 个；自己 100 个约 30 毫秒），所以
  不分用没用到，启动器和脚本命令开着就读。单测 `CommandHotKeyTests`，手测 HANDTEST「重新打开后脚本命令」。
- **右键脚本**（2026-12-31，issue #126）：开头写 `@kitty.finder` 的列在访达右键里、不进启动器，停脚本连它起的命令一起停——见「访达右键」最后一条。

### 访达右键（第十一族，2026-11-08 立项）

- 有人想把「超级右键」（访达右键增强）加进来；11-04 定过留在 Kitty Box（7zz 破零依赖、菜单画在访达里看不出是哪个 App）。
  11-08 重新评估：Kitty Box 一直没发布（同日用户说不开发了），新建文件 / 拷贝路径 / 用 App 打开本来就不需要 7zz。拍板页
  https://claude.ai/artifact/QdgogaSGLrWapmF9BErhaH（源文件在主检出 `macos/build/research/finder-menu-2026-11-08/decisions.html`），
  对标超级右键（iRightMouse）、ToMenu、OpenInTerminal、Menuist、Raycast / Alfred 的文件动作，用户「全部按推荐」。对标只写在这里和注释里。
- 拍板：做子集——访达右键第一层「新建文件 ▸」「拷贝路径」「用 X 打开」（默认只有终端，设置里加），新的一族「访达右键」（默认关，
  引导里能勾，开关是这台电脑自己的、不同步）；不做移到 / 拷到常用文件夹、压缩解压（访达自带 zip；7z / RAR 要 7zz）、显示隐藏文件、
  哈希、文件夹图标，也不做启动器里对访达选中的文件做事（要自动化授权，和启动器「动作面板只放零授权动作」冲突）。菜单平铺在第一层、
  不套子菜单、不加分隔线（macOS 26 上会画成空白行）、不放工具栏按钮。0.8.0 之后的下一版。
- 做法：扩展只画菜单，点了用 App 自己的网址把动作交给常驻的 App（`FinderLink`；带偏好里的凭证，网页打开这个网址什么都不做），
  扩展的沙盒例外只有读 App 偏好一条；App 不在沙盒里，写文件不用一个个文件夹授权。设置页（`Settings/FinderMenuTab.swift`）第一组
  是开关 + 系统里扩展开没开（「去打开…」直接到 系统设置 › 通用 › 登录项与扩展；15.0 / 15.1 系统设置里没有入口，给一条 pluginkit
  命令），第二组是「用 App 打开」的列表。运行中打开开关、系统里还没开扩展时直接弹出系统设置那一页。家族色自定义的石板蓝，
  图标 `kitty.finder.menu`（`icons/feature/`，菜单 + 光标）。
- 实测（11-08，本机临时打开 Gatekeeper，用同样签法的 Kitty Box 扩展）：从网上下载的、不公证的 App 被拦 →「仍要打开」放行 →
  登录项与扩展里打开 → 访达加载扩展，不会再单独弹框。**没验**：App 内更新换掉整个 App 后，系统设置里的开关还在不在。
- 分批（检出 `kitty-tools-macos-finder`，分支 `finder-wip`，从 macos `8bbc2f8d`；0.8.0 发布后 rebase）：
  - 第 1 批：扩展 target、App 收动作（拷贝路径、用 App 打开）、开关和设置页、文档。
  - 第 1 批 `1407f417`：扩展 target、App 收动作（拷贝路径、用 App 打开）、开关和设置页、文档；独立评审后改了：脚本 / 可执行文件 /
    终端配置「用 X 打开」只交给编辑器（终端登记了 .command、.tool、可执行文件和 .terminal，给它就跑）、引导里勾上的走完刘海岛说
    「还要在系统设置里打开」、扩展直接把网址投给包着它的 App（不按 scheme 找：别的 App 能声明同一个 scheme）、空白处 / 选中的
    按菜单种类记在 tag 里分开、网址把 App 冷启动时先存着等起来再做。
  - 第 2 批：新建文件——空白处右键最前面「新建文件 ▸」：自带五种（文本、Markdown、Word、Excel、PPT，模板从 Kitty Box 拿来的，
    自己做的、元数据是空的，`Resources/new-file/`）、数据目录「新建文件模板」文件夹里放的每个文件（扩展为列菜单多一条只读例外）、
    「自定义后缀…」（App 弹框，`Prefs.finderLastSuffix` 记上次的，「以后列在「新建文件」里」默认勾着，已有这个后缀的模板就不放）、
    「打开模板文件夹」；App 拷一份进去、重名加「 2」、日期改成现在。模板文件夹不放例子。独立评审后改了：数据目录、模板文件夹、
    模板本身有一层是替身（符号链接）就不建（不然别的程序读到凭证、把模板文件夹换成指向 ~/Documents 的替身，就能借本 App 的
    文件夹授权 / 完全磁盘访问把受保护的文件拷走）、不往 ~/Library 里建、问后缀的框照 FilePanel 提到 .modalPanel 层（27 上激活常
    被驳回，框会开在访达后面）、扩展点模板时标题对上才建、扩展不再退回按 scheme 投网址（沙盒里直接投给登记了 scheme 的 App
    能行，小程序实测过；退回会被别的 App 截走、还可能做两遍）。没做：建好后选中它并进入改名
    （要控制访达的自动化授权）。Info.plist 里桌面 / 文稿 / 下载的授权说明加了「在访达右键里新建文件」。
  - 真机反馈（11-08，用户装了测试包、菜单出来了）：「拷贝路径」的图标要设计一下 → 自己画了「拷贝路径」「新建文件」两个
    （`icons/finder/`，`build-icons.swift` 加了 finder 出口），子菜单里两项补上系统符号——没图标的项文字会错开一截。
  - 用户：「访达右键的操作功能都要和业界的标准对齐」→ 查了访达和终端自己的做法、Windows、RClick（开源，读源码）、
    OpenInTerminal（读源码）、Raycast Copy Path（读源码）、超级右键、Menuist、New File Menu、Easy New File Creator，
    几家一致而我们不一样的照着改：建好新文件后在访达里选中、按回车进入改名（同访达「新建文件夹」、Windows；做法同 RClick：
    等访达到前台再按，要辅助功能授权，没有就只选中）；「用 X 打开」改叫访达自己的「在“X”中打开」；多选时终端只开第一个、
    编辑器全给（同 OpenInTerminal）；拷贝路径后刘海岛说「已拷贝路径」（同 Raycast、Menuist 拷完有提示）；「新建文件」
    「拷贝路径」在设置里各能单独关（四五家都有）。各家不一致的不动：默认文件名、重名加「 2」、路径不加引号 / 不转义、
    文件夹路径不带结尾的「/」。没做（几家有、算不上必须）：访达工具栏按钮、平铺 / 子菜单切换、关掉菜单图标、建好后打开。
  - **issue #34（2026-11-18，0.10.0 上报的，26.6）：建好后进入改名的是父文件夹，⌘⌫ 把整个文件夹扔进了废纸篓**。分栏视图里
    选着左边一栏的文件夹、在右边那一栏新建：`activateFileViewerSelecting` 之后访达过一会儿才把选中和焦点挪到新文件上（27.0.1
    实测：访达已在前台时 0.3 秒左右，图标 / 列表 / 画廊 0.1–0.35 秒），原来「到前台再等 0.1 秒就按回车」按早了，回车落在焦点那一栏
    原来选中的父文件夹上；用户以为在改新文件，接着 ⌘⌫ 删的也是它（东西在废纸篓里，「放回原处」能找回）。别的视图按早了也会让原来
    选中的那个进入改名。原来的注释以为「只是进入改名、不会改掉名字」，没想到后面那一下删除。改法：按回车前读访达的辅助功能
    （`NewFile.finderSelects`，主线程外）：有焦点的那个视图（四种视图一样：焦点是 AXList / AXOutline，选中的项往下一两层有 AXURL）
    里选中的正好是新文件、访达还在前台才按，每 50 ms 问一次、最多 4 秒（访达刚被叫醒时实测有 2 秒多才对上的），对不上只选中不改名。新建文件的三条路（模板、从剪贴板、
    自定义后缀）都走这一处；别处的「在访达中显示」只选中、不按键。单测 `NewFileTests.renamesOnlyWhenNewFileIsTheSelection`；
    实机自检 `liveRenameLandsOnNewFile`（AGENTS.md 常用命令）五种情况都过，换回旧做法跑它，分栏里进入改名的正是父文件夹。
    HANDTEST「访达右键新建文件后的改名」。
  - 右键扩充（11-08 用户「右键功能丰富一点，参考 GitHub / 业界」）：调研 8 个开源项目（RClick、finder-menu、FinderRight、
    SuperRight 等，大多读了源码）和超级右键、Menuist 等，拍板页 https://claude.ai/artifact/DgkYJzZGMKZkK9NUrxBEy3（源文件主检出
    `macos/build/research/finder-menu-more-2026-11-08/decisions.html`），用户「全部按推荐」：加 11 项、5 项默认开，分三批。
    - 第 1 批：扩展到 App 核对发送方签名（A1；冷启动 / 已在运行时苹果事件里的发送方都是扩展本身，沙盒小程序实测）；每项一个
      开关（`FinderMenu/FinderMenuItem.swift`，A2）；拷贝名称（B1）；移动到 / 复制到 + 常用文件夹（C1，`FileMoves`，系统 mv /
      ditto 另起进程、不覆盖、重名加「 2」、刘海岛进度和停止）；剪切 / 粘贴（C2：记下剪切的、同时放进剪贴板让 ⌥⌘V 也能用，
      剪贴板换过就作废）；发送替身到桌面（C3，默认关）。独立评审后重写了搬文件（会丢数据的两处）：不用 mv（跨卷搬文件夹它另起
      cp、rm 子进程，「停止」停不住，停在 rm 那一步原件和新的都会没）——同一个卷上移动直接改名；跨卷和复制先 ditto 到目标里的
      隐藏临时名，拷完用「已存在就报错」的改名落到正式名字，移动的这时才删原件，停了 / 失败只删临时名；名字在真正动手时才算
      （不分大小写）；「停止」停自己那一批；复制符号链接拷链接本身；剪切的清单只在内存里（偏好只给扩展留几项和 changeCount，
      App 启动时清掉）；常用文件夹不注册默认值、不跟着导出 / 导入走（同截图的存储文件夹）。跨卷移动有按需跑的实测
      （`TEST_RUNNER_KITTY_LIVE_VOLUME=1`，挂一个 20 MB 的磁盘映像）。
    - 第 2 批 `dbf48b7e`：压缩 ▸ ZIP、7Z（D1，`Archives`：系统 tar；zip 名字标 UTF-8（`zip:hdrcharset=UTF-8`，访达和 ditto 打的
      不标）、不带 __MACOSX / ._* / .DS_Store；只选一个包时走 ditto，带着扩展属性；不同文件夹里的同名东西不打；名字太长截短）；
      解压到这里（D2：zip、7z、tar 一族；`ZipNames` 从 Kitty Box 搬来，没标 UTF-8、又不是合法 UTF-8 的名字按 GB18030 解，
      有加密的条目先问密码；先解进隐藏临时文件夹，一样东西放到包旁边、几样改成包的名字；系统 tar 自己会带上隔离标记、
      不解绝对路径和 ..，实测）；修复乱码文件名（D3，`NameRepair`：GBK 被读成 CP437 / MacRoman / CP1252 / Latin-1、UTF-8 被读成
      后三种；扩展里一份逐字一样的判断决定出不出这一项；刘海岛带「撤销」）。共用的几件收进 `FileMoves`（`enqueue` 一条队、
      `land` 不覆盖地改名、`temporary` 临时名记进偏好 `Prefs.finderTemporaries`，退出时没收尾的下次启动删掉）和
      `FinderLink.ask`（弹框）。独立评审后修了：认不出的加密包（前面多一截）无限重解、把队堵死；葡萄牙语 / 法语 / 芬兰语的名字
      被当成乱码（要求至少两个字连着、GBK 这一路字节本身是合法 UTF-8 的不走）；重问密码的框堵住队列；坏包让主线程把整个文件
      读进内存（中央目录最多读 64 MB）；权限 000 的临时文件夹删不掉（先 chmod）；压缩失败报成解压的原因。
    - 第 3 批：显示 / 隐藏 隐藏文件（E1，`FileFlags`：替用户在访达里按 ⇧⌘.，要辅助功能授权，不重启访达；没查实 ⇧⌘. 会不会写进
      `AppleShowAllFiles`，菜单里只有一项切换）；隐藏 / 取消隐藏、隐藏 / 显示扩展名（E2，扩展看选中的现在是什么样决定叫哪个，
      点开头的不出「取消隐藏」）；拷贝哈希 ▸ SHA-256、MD5、SHA-1（E3，`FileHash`：CryptoKit 一块块读，主线程外算——hash 类，
      几个文件按 shasum 的格式一行一个）；彻底删除…（E4：一定先问，列前 5 个名字和总数、写明不进废纸篓，默认按钮是取消，
      根目录 / 第一层系统文件夹 / 主目录 / 卷的根不让删；`rm` 的路径去掉结尾的「/」，免得顺着指向文件夹的替身删到那边）。
      这四项默认关。
    - 真机反馈（11-08）：① 右键菜单出来有延迟——菜单项跨进程交给访达时，`NSWorkspace` 给的文件 / App 图标带着 32 种尺寸整个编过去
      （「终端」图标 72 MB、编一次 40–90 ms，文件夹图标 36 MB，本机实测），一次右键几百 MB；改成先画成 16 pt 小位图（约 10 KB）
      并缓存，App 偏好只开一次、App 位置记着，扩展一起来先把菜单搭一遍（符号字体第一次要 30–60 ms），`47bf9474`。
      ② 图标要彩色：出了三种样子（彩色方块 + 白符号 / 彩色线条 / 彩色实心），用户选 A——每一项是按类上色的方块里一个白色符号
      （mac-whisker settings.md 有规格）。③ 菜单可能太长：设置里加「收进一个子菜单」（`Prefs.finderMenuGrouped`，默认关、照旧平铺），
      打开后第一层只多一项「Kitty Tools ▸」（品牌粉方块里一个白色爪印），我们的项都在它里面。
    - 用户「超级右键多检查几遍、看看还能优化什么」「基础统一对标成熟产品」（11-08）：分三路独立检查（文件操作安全、扩展和交接、
      和成熟产品逐项对照，对照读了 RClick、FinderRight、OpenInTerminal 等的源码）。扩展和交接那一路的修正 `a066b445`
      （投给正在运行的那份 App、问密码先点刘海岛、外接盘也出菜单、退出时清剪切……）。基础对齐一批：做不成时刘海岛说原因
      （原来只响一声）、常用文件夹不在了不替它建回来、桌面上新建不另开窗口、「移动到」里用不上的变灰并接最近选过的 3 个
      （`Prefs.finderRecentFolders`）、设置里两张列表能拖动排序、加 App 时列出装着的常用终端和编辑器（`FinderLink.knownTools`）、
      按住 ⌥ 换「拷贝路径（终端写法）」「拷贝名称（不带扩展名）」、侧边栏右键当空白处、「压缩」改叫「压缩为」（访达自己有一项
      「压缩“X”」）、「显示 / 隐藏 隐藏文件」改叫「切换隐藏文件」。
      文件操作安全那一路实测出来的修了：从分大小写的盘跨卷移动 / 复制时只差大小写的同名会被 ditto 悄悄吞掉一个、原件随后被删
      （拷前查、拷完数，少了不删原件）；`FileManager.moveItem` 不是原子的、跨卷还在主线程上整份拷贝（改用 `renamex_np(RENAME_EXCL)`）；
      锁定文件、带「不许删」ACL 的文件夹（文稿、桌面）拷完落不下、留下删不掉的隐藏垃圾（ditto `--noacl`、先解锁再落、扔临时名
      先清锁和 ACL、删掉了才销账）；文件夹里有命名管道时 ditto 卡死、整条队堵住（拷前查）；进行中的提示 60 秒后收起就停不了
      （每 50 秒再挂）；移动一块盘的根会把它清空（整块盘、系统文件夹、主目录只能复制）；跨卷移动原件没删掉也报「已移到」；
      没下载的 iCloud 包读一下就整个下载、主线程卡住（不读）；启动时清临时名和还在写的 ditto 抢（等半分钟、盘没接上留账）。
      没改、写了 ponytail：tar 打的包不带访达的标签和替身（设置页写明）、解区分大小写的 tar 包会少文件、7z 在启动盘暂存。
      第四轮独立评审（看上面两批新改的）又修了：exFAT 的 U 盘不支持 RENAME_EXCL（报 ENOTSUP，复制、移动、压缩、修复乱码全失败）
      → 这类盘退回「先看在不在再改名」；从 U 盘拷文件夹时 `._` 文件被 ditto 并回扩展属性、两边数不上必报「少了」→ 两边都不数
      `._`；进度提示每 50 秒重挂会盖掉别的提示（只在岛上空着或正挂着它时重挂）；根目录「/」能复制进自己下面；拷完数的那一步
      按停止不管用；粘贴到原文件夹被拒时剪切也作废了；排队时目标文件夹被删会被 ditto 建回来；「不带扩展名」把「Release v1.2」
      截成「Release v1」（只去系统认得的扩展名）；名字长度按字符算（不按字节）。扩展判断变灰改成只比路径字面、不碰文件，
      常用 / 最近文件夹只有主目录第一层的取访达里的名字和图标——扩展在沙盒里看文稿、桌面里面的东西可能让系统替它要授权。
      U 盘有按需跑的实测（`exFATVolume`、`caseClashAcrossVolumes`，`TEST_RUNNER_KITTY_LIVE_VOLUME=1`）。
      之后用户从对照报告里「按推荐」挑了 4 个新功能：解压只压了一个文件的 .gz / .bz2（系统的 gunzip / bunzip2，带上隔离标记；
      RAR 要下载样本来验，先没做）、右键一个文件夹「粘贴 N 项到这个文件夹」、「新建文件 ▸ 从剪贴板新建」（图存 PNG、文字存 .txt，
      App 看剪贴板，扩展不读）、拷贝哈希时剪贴板里原来是同样长的校验值就顺带比一下。没做：子菜单分层、移动后撤销（下一批）、
      登记成系统服务（关不掉，和「功能关掉入口全藏」冲突）。
      第五轮评审修了：连着算几个文件的哈希第二个起误报「不一致」（剪贴板里是本 App 刚写的不比）；末尾补零的 .gz 解好了被当失败删掉；
      废纸篓里的文件夹也出「粘贴到这个文件夹」；大段剪贴板文字比哈希卡主线程；剪贴板 TIFF 转 PNG 丢了 DPI；剪切后「从剪贴板新建」
      说成按 ⌘V（那是复制）；gunzip / bunzip2 的出错原因。顺手：剪贴板里是密码这类标了隐私的不存成文件；图和文字都有时按来源 App
      给的顺序取。
    - 真机反馈（11-08）「打包和解压时没有窗口和进度条，太不友好」：刘海岛那一条加进度条和「42% · 1.2 GB / 2.9 GB」
      （`ByteMeter`；同 App 内更新、转 GIF 的进度条，原地更新、不重新出场）。系统的 tar / ditto / gunzip 不报百分比：压缩、复制
      按读过的字节算（tar -v / ditto -V 报做完的文件，加上正读着的那个大文件读到哪了——libproc 看子进程开着的只读文件的位置），
      解压按压缩包读到第几个字节（zip / 7z 一开始先读包尾的目录，读到过前九成之前比九成大的不算）；一共多大用 find 加 stat 把普通
      文件的大小加起来（du 每个文件往上取整到 512 字节、还算文件夹，小文件多时多算几十倍）。`Subprocess.run` 加了 watch（跑着的
      时候每 0.25 秒给进程号和标准错误新写完的几行）。实测：tar -v 开始一个文件时先写「a 名字」、做完才补换行；同一个卷上 ditto
      是克隆、只报「hardlinked 名字」；du、tar -v 在没有 UTF-8 locale 时把中文名打成「?」「\345…」，要给它们设 LC_ALL；内核报的
      打开方式 FREAD = 1、FWRITE = 2；出错原因只看「tar:」「ditto:」开头的行（-v 的行里有文件名）。第六轮评审查出了这几处。
    - 最早拍板里「不做」的压缩解压、显示隐藏文件、哈希，由这次扩充改成了做；文件夹图标、启动器里对访达选中的文件做事仍不做。- **压缩时跳过**（2026-11-13，拍板页 https://claude.ai/artifact/DEKeRvQeZR3VxkVA9Bx2Fr Z1–Z5，用户「全部按推荐」）：设置 › 访达右键
  「压缩和解压」一行「压缩时跳过」（`Prefs.finderCompressSkip`，默认空，注册了默认值、跟着导出和同步）。逗号隔开（全角半角），
  只认名字、只有 * ? 是通配，zip / 7z 都管；带「/」的不收、橙字列出来（`Archives.skipNames` / `rejectedSkipNames`，最多 50 条）。
  **不能直接交给 tar 的 `--exclude`**（独立评审实测 bsdtar 3.5.3：匹配能从路径任意一层开头、任意一层结尾，* ? 跨「/」——
  「Screenshot*.png」扔掉 Screenshots/2024/a.png；[ ] \ 也当通配）：先在每个文件夹里跑一次 find（`skipFindArguments`：-name 只看名字、
  [ ] \ 转义，最外层 `-depth +0` 不算——选中的那一样自己照压、它里面同名的照跳，.app / .framework 这类包 `-prune` 不进去）
  找出确切路径，转义后写进临时文件交给 `tar -X`（`skipped` / `escapedForTar`）；进度的总大小 = 全部 − 跳掉的那几样。只压一个包走
  ditto 时不用名单；解压不受影响。不做：压成 RAR（系统的 libarchive 只读不写 RAR，要装 WinRAR 的命令行）、「这一次不跳过」。
  单测 `ArchivesTests.skipNames` / `skipWhileCompressing`（真压 zip、7z：跨层通配、[old]、.app 里面、选中的 node_modules）。
  **2026-11-15 设置改成推进去的一页**（用户：那一行文本框「对用户体验不友好」——220 宽一行写逗号列表，长了看不全、要懂通配、
  写错了只有带「/」的有反馈、说明两行挤在标签里、常见的几项都得自己打）：「压缩和解压」里留一行「压缩时跳过 ›」（`SettingsPushRow`，
  小字 `CompressSkipPage.summary`：跳哪几个、几条写错了），推进 `Settings/CompressSkipPage.swift`：两组常见的开关（项目文件夹里的：
  node_modules、.git、.venv、__pycache__、*.log；别的系统、软件留下的：~$*、Thumbs.db、desktop.ini——默认都关，默认值还是空的；
  Mac 自己的杂文件本来就跳，只写在页脚、不列成开关）+「另外跳过的」一行一个的列表（写错的那条下面橙字说为什么不算，
  `Archives.skipProblem`）+ 系统样式的「+ −」：「+」弹小框，打字时就说哪里不对（带「/」、超长、重复、只写「*」、超过 50 个），
  逗号隔开一次加几个、结尾的「/」去掉（`CompressSkipPage.additions`）。**存法没变**：还是那一行逗号隔开的字，开关和列表都是拆出来
  （`Archives.skipEntries`，写错的也留着）、改完拼回去（`joined`，「, 」隔开），导出、同步、0.9.0 照认；`skipNames` 改成
  skipEntries 里过得了 skipProblem 的前 50 条，结果和原来一样。对标：BetterZip 是命名过滤器库（规则编辑器）+ 预设里一个「去掉 Mac
  的杂文件」勾选，Keka 只有那一个勾选，同步盘客户端多是一行一条的忽略列表、内置的规则只读列出；没选：多行文本框（还是要懂语法、
  没法逐条标错）、标记输入框（NSTokenField，一条一个胶囊，标不了错也放不下说明）、整套规则编辑器（为一行设置太重）。
  单测 `ArchivesTests.skipEditing`，截图自检 `SnapshotProbeTests/finderMenuSettings()`。
- **压缩成 TAR.GZ**（2026-11-17，0.10.0；用户问能不能加 tar 包）：「压缩为 ▸」多一项 TAR.GZ（`Archives.Format.tarGz`，网址动作 `tgz`），
  只加这一种。本机实测系统 tar（bsdtar 3.5.3 / libarchive 3.7.4，38 MB 源码 + App）：不压缩的 .tar 38.5 MB / 0.5 s、.tar.gz
  19.3 MB / 1.7 s（同 zip 20.5 MB / 1.9 s）、.tar.bz2 17.8 MB / 4.3 s、.tar.xz 16.0 MB / 22 s（同 7z）；.tar.zst 做不了（系统 tar
  没带 zstd、要外面的 zstd 程序，App 的 PATH 里没有，报错）。gz 是 Linux、macOS、Windows 11 资源管理器、Windows 10 起的 tar.exe、
  7-Zip 都认的那一种；xz 慢十几倍只小两成、Windows 10 的 tar.exe 不带；.tar、.tar.bz2 用的人少，菜单不加长，有人要再加。
  **要另加 `--no-xattrs --no-acls --no-fflags`**：`--no-mac-metadata` 只管 ._ 那份，扩展属性（每个文件都有的 com.apple.provenance、
  下载来的隔离标记）、隐藏 / 上锁标志照样写进 pax 头（`LIBARCHIVE.xattr.*`、`SCHILY.xattr.*`、`SCHILY.fflags`，实测），Linux 的
  GNU tar 解的时候每个文件报一句「Ignoring unknown extended header keyword」；加了之后头里只剩 path / mtime。格式用 tar 默认的
  （用得着才写 pax 头），名字是 UTF-8。App 打成 tar.gz 再解出来签名照样过（`codesign --verify --deep --strict`，实测）。重名的
  「 2」加在整个扩展名前面（`Archives.freeName`：「资料 2.tar.gz」；移动、复制照旧只认最后一段、同访达）——「资料.tar 2.gz」再
  解压会被当成只压了一个文件的 .gz。解压本来就认 .tar.gz / .tgz。单测 `ArchivesTests.tarGzRoundTrip`。
- **整体优化**（2026-11-17，用户「超级右键的功能尽可能优化完善」「尽量做成完善的功能，能对标业界最高标准」）：拍板页
  https://claude.ai/artifact/Tzdz5U58nvctiZQ58vh1Qm（源文件 `macos/build/research/finder-menu-polish-2026-11-17/decisions.html`），
  用户「全部按推荐」：修 3（A1 工具栏按钮、A2 只差大小写、A3 读不到点名）、改 4（B1 放不下换地方、B2 解压后移到废纸篓、B3 ⌥ 解压到…、
  B4 移动后撤销）、加 1（C1 拷贝图中文字），不做 8（图片转换、更多 tar 格式、带密码的压缩、默认收进子菜单、拖动排序、右键跑脚本、
  文件夹图标 / 二维码 / 谁在占用 / SHA-512 / 管理描述文件拦扩展的提示）。分 4 批，在 `tar-wip` 上提交。
  - 第 1 批（A2 A3 B1，`Archives`）：解压加 -v、跑在 UTF-8 的 locale 里（GBK zip、RAR、7z 照过），`caseClashes` 找出被盖掉的
    （路径不分大小写、不分合成形式对得上、写法不一样；最后解的留下；2026-12-25：只差合成形式的在普通 APFS 上本来就是同一个名字，另记进「在这块盘上重名」、不扔原包、不再单独解一份），每个单独再解到旁边的临时文件夹（tar 的匹配分大小写，
    `--` 后面跟转义过的写法），名字加「 2」放回原来那一层；出错原因先去掉 -v 报的名字（`extractErrors`）。压缩失败按 tar 的
    「Can't open `x'」「x: Couldn't visit directory」「x: Cannot stat」点名（`unreadable` / `packFailure`），写不了包本身时 tar 只说
    「Failed to open」。动手前 `unwritable` 看文件夹写不写得了（只读的卷 / 没权限），刘海岛带「放到下载」「选择位置…」再做一遍
    （`compress` / `extract` 多了 `into`）。实测：「\」分隔的 zip 系统 tar 自己转成层级；加密的 7z 说法对。
    独立评审后改了：分大小写的盘上不做（两个本来都在，另存会多一份）；文件被只差大小写的文件夹顶掉（BUILD 之后 build/，tar 照样
    退出 0）也认——文件夹参与比、只报文件，同一个写法后面又来一次不算丢，另存出来是文件夹的跳过；被顶掉的一轮一次解完
    （`rounds`：同一组丢了不止一个才分轮，原来一个文件读一遍包，内核源码要读十几遍），进度条照走；名字里有「\」的
    （-v 打成「\\」）、包里是绝对路径的、落不下的算没能另存，刘海岛照实说几个；包里带的只读文件夹先临时加上写权限再放；
    `escapedForTar` 多转义 ^ $（开头的 ^ 被当成锚点：「^Readme」解出了「Readme」）；-v 的输出按「\n」拆（名字里的 U+2028）。
  - 第 3 批（B2 B3 B4）：解压成功后、设置开着时压缩包 `trashItem` 进废纸篓，刘海岛带「放回压缩包」（挪回原处，不覆盖）
    （`Prefs.finderTrashAfterExtract`，注册默认值 false、跟着导出）；按住 ⌥ 时扩展把「解压到这里」换成「解压到…」
    （`do=extract&to=choose`，`FinderLink.Action.extract(choose:)`，别的 to 不认），App 弹选文件夹的面板再走 `into`；
    移动 / 复制做完的刘海岛带「撤销」（`FileMoves.undoMove` / `undoCopy`）：移动的挪回原来的文件夹、原来的名字，原处已经有同名的、
    挪过去的又被挪走的不动、照实说，走同一个 `move`（不覆盖、跨卷先拷完再删），排进同一条队能停；跨卷移动有原件没删掉时也是
    这一条（原件还在的跳过，不把已经挪走的那几样连着复制品扔进废纸篓）；复制的把复制出来的移到废纸篓（同访达撤销复制）。
    第二轮评审后改了：有只差大小写、没能另存的文件时不把压缩包扔进废纸篓（那几个只剩包里这一份）；扔不进去（只读的盘、没有
    废纸篓的盘）照实说；「放回压缩包」分清「废纸篓里没有它了」和「原来的文件夹不在了」；另存时写法后面加「$」只认这一条
    （tar 的写法按前缀认，「a」会把 a/ 下面的都解出来；zip、7z、tar 的文件夹 -v 都带「/」，实测），类型用 lstat 看
    （解出来是文件夹、指向文件夹的替身都不当成文件），丢的文件 a 和丢的 A/b 分到两轮；跨卷移动原件没删掉的那几样，撤销时原件
    还在就把复制品移到废纸篓、原件后来被删了就照常挪回去，挪回去时那边没删掉也照实说。解压后在主线程上拆 -v 输出写了 ponytail。
  - 第 4 批（C1）：右键图片「拷贝图中文字」（`FinderMenuItem.copyText`，默认开；扩展只在选中的都是图片时出：按扩展名
    `UTType` 认图片、不算 SVG），网址 `do=ocr`，App 经 `FinderLink.copyImageText` 交给 AppDelegate（识字要等模型、做完排空闲回收）：
    `OCR.image(at:)` 在主线程外按照片里记的方向转正、长边缩到 4096（8192 一张要解成约 268 MB，评审），每张同截图识字——有二维码 /
    条码拷它的内容，没有就识字、按设置接不接行，几张之间空一行，`Paster.write(record: true)`；排进访达右键那条队
    （`FileMoves.enqueue`：超过 1 秒挂进度条「3/20」和「停止」，停了什么都不拷），一次最多 50 张；还没从 iCloud 下载的不读。
    AppDelegate 里等模型那一段拆成 `prepareRecognition`，截图识字照旧走 `recognizing`。第 2 批（A1 工具栏按钮）先问了用户要不要
    「控制访达」的授权：苹果文档写明扩展管不到的位置点工具栏按钮时 selectedItemURLs / targetedURL 都是 nil，iCloud 文件夹多半就是。
  - 第 2 批（A1，2026-11-18 用户选「要授权」）：访达工具栏按钮「Kitty Tools」（`toolbarItemName` / `ToolTip` / `Image`：`pawprint`
    模板图；系统不让替用户放，设置页脚写怎么拖上去）。有选中的同右键选中的、没选中同右键空白处；两样都拿不到（iCloud 云盘、
    网盘）时菜单照全的列（`FinderMenu.blind`：空白处的项、按类型才出的项都列上），点了交的网址不带文件、带 `finder=items /
    folder / auto`（拷贝路径、在“X”中打开是 auto：选中的，没选中就是这个文件夹）。App 先核对凭证（`FinderLink.finderScope`：
    别人借它让 App 去读访达不行），再跑 osascript 问访达（`finderScript`：`insertion location` + `selection as alias list`，POSIX
    路径、NUL 隔开；进程外，第一次时系统问要不要让 Kitty Tools 控制访达），换上文件（`withFiles`）照常走 `parse`。没授权（−1743 /
    −1744）刘海岛带「打开系统设置」，用户点了取消（−128）不说。设置 › 访达右键第一组多一行「控制访达」（`Permissions.automation`：
    允许 / 没问过 / 拒绝过，没问过点了跑一句问访达名字的 AppleScript 让系统问）；桌面或文稿同步在 iCloud（`isUbiquitousItem`，本机
    没开这项，没真机验过）时页脚下面多一行橙字。Info.plist 的 NSAppleEventsUsageDescription 加了这一条（中英）。功能关着时点按钮
    一行灰字；废纸篓里不选东西点按钮一行灰字。单测 `FinderLinkTests.toolbarAsksFinder`，截图自检 `finderMenuSettings()`。
    独立评审后改了：iCloud 云盘（~/Library/Mobile Documents/…）、网盘（~/Library/CloudStorage/…）在资源库里，新建文件原来一律拒绝
    （`NewFile.allowsNewFiles` 放开这两处、它们的根不算）；设置页「授权…」原来跑 `return name`（AppleScript 自己答、不发事件，
    系统不问）→ 改数访达窗口；问文件夹不用 `insertion location`（「最近使用」、搜索窗口给的是桌面，新建、粘贴会悄悄落到桌面上）→
    `target of Finder window 1`，不是文件夹就说「最前面的窗口不是一个文件夹」；路径结尾的「/」去掉（同右键）；选中的超过 2000 个
    脚本里先回一句、拼字用 text item delimiters；超时（授权框一直没人点）单独说；授权框开着时再点不问第二遍；工具栏图也先画成
    小位图；全关了点开说一声；桌面同步在 iCloud 另看访达自己的 FXICloudDriveDesktop / Documents（两路都没在开着的机器上验过）。
  - **访达里 ⌘X 剪切、⌘V 移动**（issue #33，2026-11-18 用户「按推荐做」；参考 guyue55/MacRightClick 745f5f9b，Apache-2.0，
    只看思路）。访达的「剪切」对文件是灰的，要 ⌘X / ⌘V 只能接管按键。三条路：A 不做、教 ⌥⌘V；B 事件拦截（推荐、做了）；C 访达
    在前台时才注册 ⌘X / ⌘V 的系统热键（分不出键是给访达还是给浮在上面的面板，改名框里要自己转发，不要）。参考实现的两个坑我们没
    跟：拦截在主线程（主线程一卡全系统打字跟着卡）；只看前台 App 是不是访达（启动器、别家搜索框这类不激活的面板浮在访达上时，
    ⌘V 会被劫成「移动文件」）。做法（`FinderMenu/FinderKeys.swift`，第四处事件拦截，mac-overlay-panel §11）：访达右键里一个开关
    「在访达里用 ⌘X 剪切、⌘V 移动」（`Prefs.finderMenuKeys`，默认关，不注册默认值、不导出不同步，同 `islandKeyLevels`；设置 ›
    访达右键「整理文件」，开着又没辅助功能授权时下面一行橙字）；会话层加了注解的那一点建拦截、单独的线程，只管事件上「要送去的
    进程」是访达的（实机自检 `FinderKeysTests.liveTargetsKeyWindowOwner`：平常是前台 App，不激活的面板当 key 时是面板的进程）；
    访达里焦点在输入框（辅助功能，0.1 s 超时）放行。⌘X → 替访达按 ⌘C、等剪贴板换了读文件 → `FileMoves.cut`（和右键「剪切」
    同一个剪切，岛上改说「按 ⌘V」）；⌘V 且剪切有效 → 改发 ⌥⌘V 让访达自己移动（撤销、同名的提示、进度都是访达的；右键「粘贴」
    仍是我们自己的 `FileMoves.paste`），之后忘掉剪切；拦截线程只看 `FinderKeys.armed`（剪切 / 忘掉时设），主线程按剪贴板再核，
    作废了原样补发 ⌘V。只要辅助功能，不用自动化授权。没验的：访达里的真按键（改名框、搜索框、前往文件夹、显示简介、桌面、分栏
    视图、Quick Look 开着时），HANDTEST「访达 ⌘X / ⌘V 手测」。
  - **格式扩充**（2026-11-25，用户转来「打包和解压的格式太少，能不能参考 GitHub 开源项目」，拿一张十几种格式的下拉菜单作参考）。
    拍板页 https://claude.ai/artifact/XR3uDu7zwSdjc5DWfF49QG（源文件、实测全表、对标调研、脚本在 `kitty-tools-windows` 检出的
    `macos/build/research/archive-formats-2026-11-25/`），14 项用户「全部按推荐」。结论：开源项目的格式表、选项、交互可以参考，
    程序和代码不进 App（零依赖；7-Zip / unRAR / XADMaster / wimlib / lrzip 的许可；Keka 1.0 起闭源），自己写压缩算法不值得；
    用系统自带的工具。实测（macOS 27.0.1，别重测）：系统 tar 是 bsdtar 3.5.3 / libarchive 3.7.4（15.0–15.3 是 3.5.3，15.4 起 3.7.4，
    都没编 zstd / lz4），**写 7z 时 `--passphrase` 退出 0 却不加密**（不能给 7z 做密码），能写 AES-256 的 zip；读不了加了密的 7z、
    分卷、WIM、Deflate64 的 zip（系统 unzip 能）、tar.zst / lz4；**纯 UDF 的 ISO 系统 tar 退出 0 却少文件**（ISO 走 hdiutil 挂载）；
    Apple gzip 487 认 gz / bz2 / Z / xz / lz；compression_tool 认 .xz / .lzma；Compression 框架能编解 brotli（2 级）、它的 LZ4 是苹果
    自己的封装；hdiutil 的 `-puppetstrings` 对 `-srcfolder` 一直给 -1（没进度）；aa 短密码报 Invalid password。27 的「归档实用工具」
    登记了 7z、tar.xz、aar，没有 RAR、ISO。截图里的 ZSTD、LZ4、LRZIP、SNAPPY、WIM 要第三方，RAR 压缩是专有的，都不做。分三批（`archive-wip`，
    检出 `kitty-tools-macos-archive`，从 origin/macos de6c3bff）：
    - 第 1 批（F3 解压扩充）：tar 一族的 .tar.lzma / .tlz、.tar.lz、.tar.Z / .taz，.cpio、.cpgz、.xar 交给 tar；只压了一个文件的
      .xz、.Z、.lz 交给 gunzip，.lzma 交给 compression_tool（`Archives.tool(for:)` / `singleFileCommand`）；.aar 交给 `aa extract`；
      Deflate64 的 zip（tar 报「deflation-64-bit」）清掉临时文件夹换 `/usr/bin/unzip` 再解（不加 -q：密码不对时它在标准错误上说
      「skipping: x  incorrect password」、退出 1，-q 连这句也不说；退出 1 也算没成；密码和 -P 连写、没有也给一个假的；包名的最后一段
      它当通配符认、会去解同一个文件夹里别的包，所以交给它的是临时目录里一个名字干净的符号链接——这三条是独立评审实测出来的）。
      cpio、xar 在 tar -v 里列文件夹不带「/」：撞名检查把下面还有条目的也算文件夹（评审）。unzip、aa 和 tar 一样会给解出来的带上包的隔离标记，
      也都挡得住包里的符号链接往外写、「..」（实测）。只差大小写的另存只认 tar 的清单（unzip 退路、aa 没有，ponytail）。
      扩展里那份后缀表跟着改。单测 `ArchivesTests.moreSingleFileStreams` / `appleArchive` / `deflate64FallsBackToUnzip`
      （手搓的 Deflate64 包：方法 9、数据是一个不压缩的 deflate 块）。
    - 第 2 批（U1 U2 U4 U7、F1 的格式）：「压缩为 ▸」里 ZIP / 7Z / TAR.GZ 照旧一键（级别标准），后面加「其他格式和选项…」
      （扩展 `compressmore`，激活 App），弹 `FinderMenu/CompressOptions.swift` 的小面板（系统确认框 + 格式下拉、一句说明、压缩级别、
      「分别压缩每一项」，经 `FinderLink.ask` 弹；上次选的记在 `Prefs.finderCompressFormat` / `finderCompressLevel` /
      `finderCompressSeparately`，这台电脑自己的界面状态、不注册默认值）。新格式：TAR.BZ2、TAR.XZ、不压缩的 TAR（同 tar.gz 不带扩展属性）、
      ISO（tar 的 iso9660，卷名 = 包名，tar 只收 32 字节以内、逗号会被当成选项的分隔，`volumeName` 截短去逗号）、DMG（`hdiutil create
      -fs APFS -srcfolder …`，一个文件夹时它的内容是卷的根、几样各占一层；级别：标准 ULFO、更小 ULMO）。级别
      `Archives.Level`：更快 1、标准不写（工具默认）、更小 9；几个 tar 选项只能写成一个 `--options`、逗号隔开（实测）；每种格式能选的
      `Format.levels`：TAR、ISO 没有，TAR.BZ2 没有「更小」（bzip2 默认就是 9），DMG 没有「更快」（zlib 一级不比 lzfse 快、包还大 6%，
      评审 200 MB 实测），面板里那几项变灰；只压一个 App 走 ditto 时级别给 `--zlibCompressionLevel`。ISO 加 `iso-level=3`（2 级单个文件
      最多 4 GB，大的 tar 只说「Ignore over … bytes file」就跳过、照样退出 0，评审实测；兜底认这句当失败）；ISO 和 7z 一样先在启动盘
      暂存一份。分别压缩每一项排成一批（`compressEach`：一个「停止」停下后面所有的，有放不下的位置整批先说、换地方整批重做——一样
      一批时停不住、只重做得了最后一样，评审）。面板的高度按最长那句小字量（换格式时框不跟着变高，评审）。两段扩展名重名时
      「 2」加在整个扩展名前面（`freeName`，原来只管 tar.gz）。DMG：hdiutil 会给输出补「.dmg」，临时名做成文件夹、映像写在里面；不用
      「压缩时跳过」名单、不去 .DS_Store（ponytail）；没有进度（-puppetstrings 对 -srcfolder 一直 -1）。**停止 / 出错时**：hdiutil
      收到 SIGTERM 约 1.5 秒退出、自己卸掉挂着的临时映像，被 SIGKILL 时 diskimages-helper 也会卸；但卸完之前删了临时文件夹，映像会一直
      挂着、`hdiutil detach` 报「Bad file descriptor」（实测，要 `diskutil eject` 整块）——所以删之前先 `hdiutil info -plist` 找路径里
      带着这次临时文件夹名字的映像、`detach -force`（`attachedDevices` / `detachImages`；取名字最短的整块设备，第一个实体有时是
      分区）；启动时清上次没收尾的临时文件夹前也先卸一遍。27 上 hdiutil 每次都说一句「过时了，用 diskutil image」（15 上没有那个命令），
      出错原因里滤掉。单测 `formatsAndLevels`、
      `moreFormatsRoundTrip`、`diskImage`、`compressEachMakesOnePerItem`。
    - 第 3 批（U3 U5 U6、F3 的 ISO / DMG）：**密码**只给 ZIP（tar 的 `zip:encryption=aes256`，密码照解压那边放在命令行上）和 DMG
      （`-encryption AES-256 -stdinpass`；`Subprocess.run` 加了 `input`：起来后写进标准输入、写完就关，DMG 的密码不上命令行）；面板里
      两个密码框，不一样就带着别的选择再问一遍；ZIP 下面说明对方可能要另装解压软件。7Z 不给（系统 tar 收了密码却悄悄不加密）。有密码的
      只压一个 App 也走 tar（ditto 不会加密）。**压完把原件移到废纸篓**（面板里勾，危险色，不记住）：`packChecked` 先 `verify`（tar
      解到 /dev/null，DMG 用 `hdiutil verify`），过了才一样一样 `trashItem`，刘海岛「放回原件」；没过、移不了的照实说、原件不动。单测在
      测试自己建的可写映像上做（移进的是那块卷自己的 .Trashes，不碰用户的废纸篓）。**ISO / DMG / CDR 解压**：不交给 tar，
      `copyOutOfImage`：`hdiutil attach -readonly -nobrowse -noautoopen -noverify -plist -stdinpass -mountrandom <临时>`，把第一个卷最上层
      看得见的（不是隐藏的、不是替身——装 App 的映像里指向「应用程序」的替身不要）一样一样 `ditto -V` 拷进临时文件夹、`chmod -R u+w`
      （ISO 里全是只读的，只读的文件夹落不到包旁边：改名要写它自己的「..」，实测），卸掉（卸不掉再 -force），挂载点只 rmdir。带密码的
      DMG 没给、给错 hdiutil 都说 Authentication error → 走 zip 那套问密码。拷出来的自动带隔离标记（挂上的卷标着 quarantine）。
      ponytail：带许可协议的映像挂不上（没样本）。单测 `encryptedZipRoundTrip`、`diskImagesExtract`、
      `trashOriginalsAfterCheck`、`compressPanelPasswords`。
      第 3 批独立评审后改了：映像里**除了系统放的杂东西**（.background、.DS_Store、.VolumeIcon.icns、.fseventsd、.Trashes、
      .Spotlight-V100 这类，`volumeJunk`）**和指到卷外面的绝对替身**，隐藏的、相对的替身都照拷（原来一律跳过隐藏的，会丢 .git、.env）；
      几个卷各拷进一个用卷名命名的文件夹；什么都没有是失败（空映像）；只认挂在自己临时文件夹下面的挂载点（映像早被用户挂着时
      27 上说 Resource busy → 「映像正打开着，先推出再解压」，不碰那份）；卸的时候按挂载点里这次的名字在 `hdiutil info` 里找
      （`detachMounts`：被停时 hdiutil 被杀、挂载在后台才做完、结果读不出来的都找得到），名字带 bundle id，启动时扫一遍上次没卸的
      （跳过这次正在用的 `activeMounts`）。移原件前另外拦两种：包落在要移走的文件夹里面、原件之间互相包含（`tangled`；列表视图里同时选了
      文件夹和它里面的东西时 tar 照样退出 0），「压缩时跳过」真跳过了东西；检查中途停了说「停了，原件没动」。两次密码不一样时就在这一个
      框里拦（「压缩」变灰），不关了再弹——关了前台先还给访达，第二个框不一定拿得到键盘。`Subprocess` 写标准输入前给那一端设
      `F_SETNOSIGPIPE`（子进程先退出时不 SIGPIPE 把 App 带走）。
  - **扩展打开了却没在跑**（issue #54，2026-11-26，0.10.3、macOS 27.2.1 用户报：第一次被安全软件拦了，之后设置页两行都是绿勾、
    右键空白处一项都没有，也没有重新发起的地方）：`FIFinderSyncController.isExtensionEnabled` 只是系统记着「打开了」，扩展进程
    被安全软件拦着不让跑时照样是 true；访达扩展不走 TCC，系统那边没有「拒绝过」的记录，「重新授权」就是在系统设置里关掉再打开。
    改成设置 › 访达右键 现看扩展进程在不在（`NSRunningApplication.runningApplications(withBundleIdentifier: <App id>.finder)`，
    公开接口；本机 27.0.1 看过访达开着、扩展打开着时它一直跑着）：系统记着打开、访达开着、扩展却没在跑（隔 3 秒再看一次）时
    那一行换成橙色 !、「打开了，但访达没有把它跑起来」、按钮「去重新打开…」，页脚说去安全软件里放行「KittyToolsFinder」、
    「拷贝位置」给出包里扩展的路径（`FinderMenuTab.extensionState`）。不替用户跑 pluginkit（同 15.0、15.1 那条只给命令）。
    「控制访达」拒绝过时页脚另说去 自动化 里打开、列表里没有时用「tccutil reset AppleEvents <App id>」清掉再问（能拷贝）。
    同一类顺手补的两处（用户「注意一下其他的权限会不会也存在同样的问题」）：「⌘X 剪切、⌘V 移动」授权显示有、拦截却建不起来
    时那一行橙字换成「关掉再打开」（`FinderKeys.hasFailed`，同媒体键、平滑滚动、片段展开早有的）；设置 › 通用 › 权限 里辅助功能 /
    屏幕录制点过「去授权」（系统不会再弹框）还没授权时，页脚说在系统设置里「−」删掉再「+」加回来。别的授权查过不缺：麦克风、日历、
    蓝牙、文件夹拒绝后都带去系统设置那一页；登录项「需要批准」有按钮；正在播放服务被拦有分布式通知的退路。手测 `HANDTEST.md`
    「访达扩展没在跑」。
  - **诊断包带上访达扩展的情况**（issue #130，2026-12-31：App 内更新后右键里整组项出现两遍，诊断包里看不出系统登记了几份、几个进程
    在跑，只能请人跑命令）：访达右键开着时 environment.txt 多一节「Finder extension」（`Diagnostics.finderExtensionLines`）——开没开
    （`FinderSystemReader`）、登记了几份（只读的 `pluginkit -mADv`：标记、版本、在哪一类地方）、几个扩展进程（`ps`：在哪一类地方、
    什么时候起的）、访达和本 App 什么时候起的。路径里有用户名，只写哪一类地方；哪一样查不到写 unknown 和原因，诊断包照样导出。
    #130 的原因还没坐实，线索在 `mac-oss-check/pitfalls.md` 的 `finder` 一节。
  - **访达右键下一版：收敛**（2026-12-09，用户「访达右键也需要开始优化了，朝着好的方向优化一个版本」）。拍板页
    https://claude.ai/artifact/HGHY78HdP81WmwhVdXPwkM（源文件在 `kitty-tools-windows` 检出的
    `macos/build/research/finder-menu-v2-2026-12-09/decisions.html`），12 项用户「全部按推荐」。判断：一个月 7 轮做到 15 项，功能已经
    比几家对标的全；问题是菜单太长（右键一个文件第一层默认多 7 项）、设置页 15 个开关各一行小字、HANDTEST 8 节 138 条一条没勾。
    这一版不加大功能。对标：苹果 HIG「Context menus」（项少、按相关性排、用不上的藏起来、子菜单最好一层）、Windows 11 2026-10 的
    「自定菜单」、MouseBoost Pro（最常用的钉在第一层）、ClickShelf（第一层或子菜单）、OpenInTerminal（收进子菜单）、iMenuX。
    不做：拖动排序（11-17 定过）、改菜单项的名字、图片转换（7 家里 5 家有，访达「快速操作 › 转换图像」就是）、批量改名、隔空投送、
    拷贝路径的更多写法、给菜单项设快捷键、改图标样式、「已经能用了」的确认。Windows 这一版不跟（资源管理器右键本来就是一项
    「Kitty Tools ▸」），外接盘、翻译图中文字、钉到屏幕等 Windows 0.6.0 核验完再评估。三批在 `claude/finder-v2`（工作树
    `kitty-tools/.claude/worktrees/finder-v2`，从 origin/macos 834b2e99）：
    - 第 1 批（A1–A4）：每一项三选一「第一层 / 收进「Kitty Tools ▸」/ 不显示」（`FinderMenuItem`：原来的显示开关
      `finderMenu<名字>` 照旧，另加 `finderMenuTop<名字>`，都注册默认值、跟着导出和同步）。默认第一层：按类型才出的那一项排最前
      （解压到这里、拷贝图中文字、转文字、修复乱码文件名），然后新建文件、拷贝路径、移动到、压缩为；其余收进最后一项
      「Kitty Tools ▸」，末尾「自定菜单…」（网址 `do=settings`，落到 设置 › 访达右键「右键菜单」那一组）；选中的全是压缩包时不出
      「压缩为」；剪切过的「粘贴」总在第一层；工具栏按钮的菜单不套子菜单。「在“X”中打开」成了一项 `openWith`（默认收进去），
      「复制到」从「移动到」拆出 `copyTo`。旧写法迁移（`FinderMenuItem.migrateLegacy`，`Prefs.migrate` 和同步落下后）：开着
      「收进一个子菜单」且放哪一项都没存过 → 每项收进去，**旧键不删**（评审：删了和旧版本的电脑同步会来回打架；不删也不会反复迁移）；
      「移动到」关着、「复制到」没存过 → 复制到也关（新的设置页关「移动到」时总把复制到的开关明写下来）。设置页改「移动到」时
      只写变了的键。和旧版本的电脑同步时，旧版本那边关了又开「移动到 / 复制到」，这边只有移动到跟着开（ponytail，都升级了就没有）。
    - 第 2 批（B1 B2 C1）：设置 › 访达右键「右键菜单」一组 = 菜单预览（`Settings/FinderMenuPreview.swift`：切换右键文件 / 图片 /
      压缩包 / 空白处，画第一层和展开的「Kitty Tools ▸」；排法 `FinderMenuItem.layout`，和扩展的 build 一个排法、符号单测比对；
      图标照扩展的彩色方块，App 另出一份访达菜单图标 `Assets.xcassets/FinderIcons`，`build-icons.swift finder` 两边一起出）+ 每项
      一行（图标、名字、ⓘ、定宽的三选一）；原来每行「在哪右键」的小字去掉、做法挪进 ⓘ（`FinderMenuItem.info`）；「压缩时跳过 ›」
      缩进跟在「压缩为」下面；归别的功能的几项那个功能开着才列。模板文件夹、⌘X 剪切 ⌘V 移动、解压后移到废纸篓挪进「高级…」。
      扩展没在跑时多「重新启动访达…」（先问、危险色，`killall Finder`，等访达起来再给 3 秒重查）。
      真机反馈（12-09，用户装了测试包）：光一排「文件 / 图片 / 压缩包 / 空白处」看不出切的是什么，切了下面的行也不变，更像没切成。
      用户想留着预览，改成：分段控件夹在一句「右键 [ … ] 时：」里，下面每一行跟着切换变——这种右键里没有的变灰、名字后面写什么时候才有
      （`FinderMenuItem.appears` / `absence`，`layout` 也改成按 `appears` 过滤，单测锁两边一致）。另一个方案（不要预览、行按出现在哪分三组）
      用户没选。
    - 第 3 批（D1 E1 E2 F1）：「移动到」「复制到」接上插着的外接盘（扩展在挂上 / 推出时算好；判断 `FileMoves.isExternalVolume`：
      能推出、本地、写得了、看得见，且 `volumeIsInternal` 不是 nil——**磁盘映像是 nil，真外接盘是 false**，2026-12-09 本机挂映像实测，
      读卡器里的卡没实测；App 只问点的那一块盘，不挨个问别的卷）。图片右键「翻译图中文字」（只选一张、「翻译」开着；`translateInPanel`
      同钉图的翻译）、「钉到屏幕」（选中的都是图片、「截图」开着；`PinBoard.clipboardFrame` 让开已有的，一次最多 5 张），默认都收进
      「Kitty Tools ▸」。手测 138 条并成一张「访达右键冒烟」（HANDTEST），旧的 8 节原样挪到 `docs/archive/HANDTEST-finder-2026-11.md`。
  - **关掉菜单图标**（issue #85，2026-12-10，拍板页 https://claude.ai/artifact/MEfHZda11fNSafJkSUjw1x 用户「#85 #86 按推荐」）：macOS 15 上
    访达自己的右键项没有图标，我们的项带着彩色方块，字往右错开一截。设置 › 访达右键「右键菜单」预览下面一行「菜单里显示图标」
    （`Prefs.finderMenuIcons`，默认开、各系统一样——11-08 用户选的彩色方块不变；注册了默认值，跟着导出和同步）。关掉时扩展在交给访达
    之前把整棵菜单的图标去掉（`FinderMenu.withoutIcons`：第一层、「Kitty Tools ▸」、子菜单里的文件夹 / App / 文件类型都去掉——同一个
    菜单里有的带有的不带，字照样错开），右键和工具栏按钮的菜单都是，工具栏按钮自己的图不动；设置页预览跟着不画图标，下面每一项那一行
    的图标照旧（认项用）。11-08「关掉菜单图标」、12-09「改图标样式」两次列过不做，理由是「算不上必须」；这次有人要、只是外观上的修，
    产品方向页「外圈只修不扩」里算修。没做：15 上默认关（拍板页 b）、只去掉彩色方块留 App / 文件夹图标（拍板页 b）。
- **全局优化核对（2026-12-17，拍板页 C5 / C7 ④）**：「在终端 / 编辑器里打开」早就有了（`openWith`：设置里「在 App 中打开」那张表，没存过只有
  系统「终端」；扩展只列这台装了的；「添加」时先列装了的常用终端和编辑器 `FinderLink.knownTools`，系统「终端」、iTerm2、Warp、Ghostty、VS Code、
  Cursor 都在里面）。打开的方式和 OpenInTerminal（MIT）对过：它对这六个都是 `open -a <App> <路径>`（终端给所在文件夹、编辑器给全部），
  我们用 `NSWorkspace.open(_:withApplicationAt:)` + `FinderLink.targets` 是同一回事，所以没改代码，补了单测 `FinderLinkTests.openWithPresetsCoverCommonTools`。
  ④ 「访达扩展的偏好 27 上重启就丢」（OpenInTerminal 的坑）我们没有：扩展一个偏好都不存，只读 App 自己的偏好文件（只读的共享偏好例外），
  单测 `extensionNeverWritesPreferences` 锁住「扩展源码里没有写偏好的调用、权利里没有读写例外和 App Group」；真机重启后看一遍写在 HANDTEST
  「全局优化插件手测」第 14 条。
- **吸附到网格并整理**（2026-12-18，用户问「访达右键有一键：吸附到网格 + 整理的功能吗」——没有；拍板材料在会话笔记
  `finder-cleanup-2026-12-18.md`，用户「全部按推荐做」）：空白处右键一项「吸附到网格并整理」（`FinderMenuItem.cleanUp`，默认开、收进
  「Kitty Tools ▸」；按住 ⌥ 是「吸附到网格并按修改日期整理」，最新的在前），活在 `FinderMenu/IconCleanup.swift`。走访达的苹果事件
  （osascript，「控制访达」授权，同工具栏按钮；第一次用时系统问）：`set arrangement of icon view options to snap to grid` +
  `clean up … by name`。不走辅助功能点「显示」菜单（只对最前面那扇窗口、桌面做不了、菜单名按语言变），不改 .DS_Store（访达缓存着、
  自己回写，改了要重启访达）。**临时文件夹自检**（27.3，新开一扇窗口看临时文件夹，不碰已有窗口）改了原来的推荐：脚本里的
  `clean up` 不带参数也是按名称排满，做不到菜单里「整理」那种就近对齐；开着吸附到网格时用脚本挪图标也不会自动对齐；`by` 只认
  name / kind / modification date / label index（size、index 报 −1703）。所以这一项是「吸附到网格 + 按名称排满」（用户选）。
  访达不告诉扩展窗口是什么视图，列表 / 分栏 / 画廊视图里也出，App 发现不是图标视图时刘海岛说；侧边栏右键不出。扩展分不清右键的是
  桌面还是一扇显示「桌面」文件夹的窗口：把右键那一刻的鼠标位置（主屏左上角原点）一起交过去，App 列访达的窗口、按前后取第一扇包含
  这个点而文件夹对得上的，没有而文件夹是桌面就整理桌面（`IconCleanup.pick`）。桌面开着「使用叠放」时不动、岛上说（读访达偏好
  DesktopViewSettings 的 GroupBy，只读）。**撤销**：访达的整理撤不了，做之前一次读回原来的排列方式和每一项的位置，岛上「撤销」放回去
  （原来保持按某种方式排列的改回那种方式）；超过 500 项不给撤销，桌面上的磁盘图标位置不放回。桌面同步在 iCloud 时访达不给扩展菜单，
  桌面上没有这一项。没在 15 / 26 上验（脚本字典从 10.x 起没变）；桌面那一半没跑自动自检（会重排用户的桌面），靠撤销 + 手测。

- **侧边栏里的盘成了 Kitty 的图标**（2026-12-21，用户截图：挂着的 DMG 在侧边栏是猫头）：0.10.0 起扩展把每个挂着的卷的根放进 `directoryURLs`（`a066b445`，「只看根目录的话外接盘上可能没菜单」，评审推测、没实测），访达把扩展看着的根文件夹在侧边栏画成扩展所属 App 的图标（Apple 的 Finder Sync 指南；系统文件夹、被看着的文件夹里面的子文件夹不换）。改成只看 `/` 和 `/Volumes`（`FinderMenu.watchVolumes`），卷成了被看着的文件夹里面的子文件夹；外接盘列表照旧跟着挂上 / 推出换。**2026-12-25 改回看每个卷的根**，见下一条。
- **访达右键对标开源项目修的五条**（2026-12-25，用户「超级右键也去寻找 github 热门高星项目」→「修 1–5 条」；对照 MacPacker、RClick、finder-menu 等的
  issue / PR 和代码，只看做法）：
  ① **外接盘、DMG、网络盘上没有右键菜单**：上一条只看 `/` 和 `/Volumes` 带来的——访达不跨卷往下认（finder-menu #14 实测登记 `/Volumes` 盖不到盘，Manila #1 同样）。放回每个
  挂着的卷的根；侧边栏图标改由 App 的 Info.plist 声明 `CFBundleIcons › CFBundlePrimaryIcon › CFBundleSymbolName = externaldrive`
  （MacPacker #346、RClick #175 实测有用；只写顶层的 `CFBundleSymbolName` 不管用），侧边栏里画外接盘的符号，App 自己的图标不变。
  推出时按通知里的那块主动去掉（系统那一刻可能还列着它，不去掉的话再插回来没有菜单）；**改名时不重新交** `directoryURLs`
  （访达自己跟着走，那一刻系统列的还是旧名字，27.3 实测；重新交反而丢菜单）。DMG、U 盘、第二块内置盘在侧边栏里都画同一个符号；
  别家访达扩展也看着这块盘、又没声明符号时，访达可能挑它的图标，这个我们管不了。
  ② **别的 App 的「打开」「存储」面板里不出「新建文件」「切换隐藏文件」「吸附到网格并整理」**（`FinderMenu.isInPanel`）：系统在面板里也出访达扩展的菜单，
  做完要把访达叫到前面，面板里看着「桌面」时整理的是真的桌面。认法是指针点得到的那扇窗口归谁
  （`NSWindow.windowNumber(at:belowWindowWithWindowNumber:)` + `CGWindowListCopyWindowInfo` 只读属主和层级，沙盒里能用、不要授权）；
  键盘叫出来的菜单（⌃↩）指针不在那里，当访达。
  ③ **新建的文件不再带着模板的「已锁定」和「网上下载的」标记**（`NewFile.clean`）：从 DMG 装的 App 包里每个文件都带下载标记，自带模板建出来也算下载来的。
  能运行的（脚本、App、带可执行位的、带宏的 Office 文档）和认不出类型的留着标记，系统照旧拦一下。
  ④ **压缩时跳过 `Icon\r`**（换过图标的文件夹里访达放的隐藏文件，进了包只剩一个 0 字节的怪名字）；解压不跳，别家的包可能带着资源叉。
  ⑤ 外接盘改名后「移动到」「复制到」里是新名字（听 `didRenameVolumeNotification`，只换那一项）；「其他格式和选项…」跟 App 里选的语言走。
  **没实测**：真的外接盘 / DMG 里出不出菜单、侧边栏的图标、面板里那三项（都要装上新扩展在访达里看，HANDTEST 同名一节）。
- **识别二维码**（issue #109，2026-12-24，用户「109的右键识别二维码做吧，默认不打开」）：图片右键单独一项「识别二维码」（`FinderMenuItem.scanCode`，网址
  `do=qr`；**默认不显示**，在 设置 › 访达右键「右键菜单」里打开、选放哪；打开后放第一层时跟在「拷贝图中文字」后面）。只认二维码、条码，不识字：
  走 `AppDelegate.copyRecognizedText(inFiles:onlyCodes:)`（和「拷贝图中文字」同一条队、进度、停止、50 张上限），一个码一行，拷进剪贴板、记进历史；
  没有码时说「没有识别到二维码」。认出的码里正好一个 http / https 网址（`onlyWebLink`；旁边另有商品条码也算）时岛上给「打开 <域名>」，
  **不自动打开，点岛本身也不打开**（`opens: false`：码是别人给的）；域名太长时留后半截（真正是谁家的在最后面），国际化域名写成 xn--
  （`host(percentEncoded: false)`，给 true 是 %E4…）；域名里混进「/」、看不见的字符的不给按钮。
  直接认是 0 个、图又带透明时垫白底再认一次（`OCR.onWhite`：透明底的二维码 PNG 直接认不出）——只有这一项这样做，「拷贝图中文字」的规矩
  （有码只拷码）和别处图片的右键这次都没动。没做：issue 里另外要的剪贴板、钉图、截图历史、缩略图、晾衣绳、便签的右键，和 Windows。
- **「拷贝路径」碰到替身**（issue #129，2026-12-31）：访达替身给**原身**的路径（普通、终端写法都是；替身的替身一路解到底，`FinderLink.originals` →
  `AppCatalog.aliasTarget`）——替身文件自己的路径在终端、编辑器里用不了；真要它时用访达自带的「拷贝为路径名称」（按住 ⌥，资料上说给的是选中那一项自己的）。**符号链接照原样**：
  它自己的路径哪儿都能用，要链接路径的人要的就是链接。原身没了、替身读不了：拷替身自己的，岛上橙字说原因，不算静默成功；
  没给文件夹授权时带「去授权」。不加菜单项、不加开关。看是不是替身只读元数据、不弹框；解开要读替身的内容，它在桌面 / 文稿 / 下载里时系统会问一次，
  所以在主线程外做。
  - **「在“X”中打开」**（同日，用户「一起改」，`FinderLink.open`）：替身、符号链接都先换成指着的那个，再看交什么（`targets`）。系统交给 App 时本来就会
    解开这两样（27.3 用探针 App 量的），原来却照替身、链接自己的类型看，看错两种：编辑器不认领替身，打开的成了替身所在的文件夹；
    「终端」认领它们、类型又不是脚本，**指着脚本的会绕过 `runs` 那道「会被运行的只给所在文件夹」直接去跑**。找不到原身的不打开，说「没能打开」和原因。
  - 同类入口查过、没动的：「拷贝哈希」算的是替身文件自己，启动器 ⌥⌘C 给替身自己的路径；「拷贝名称」、移动、复制、彻底删除、压缩管的本来就是替身自己。
- **网盘里弹菜单、选中时新建、自己的脚本**（2026-12-31，用户「访达右键的所有功能，交互，用户体验对标一下」→ 从差距里挑了前三项，又说「脚本也一起做」；
  脚本是 issue #126，2026-11-08、11-17 拍板过不做，这次改成做。替身那一项原来想单独加「拷贝原件路径」，#129 直接改了「拷贝路径」，就不加了）：
  - **弹出访达右键菜单**（`HotKeyAction.finderPopup`，不设默认键，快捷键 / 鼠标键 / 手势都能用；`FinderMenu/FinderMenuPopup.swift`）：iCloud 云盘、
    OneDrive 这类文件夹里系统不让访达扩展出右键菜单，同类工具的用户问得最多的就是它。App 问访达选中了什么、前面是哪个文件夹
    （`FinderLink.askFinder`，和工具栏按钮同一段，要「控制访达」），在鼠标旁边弹出一样的几项，点了走 `FinderLink.run`，和右键同一段代码。
    第一行灰字写着对着什么（看不见右键那圈高亮）；没选中时对着打开的文件夹，指针在桌面上或一个窗口都没开时是桌面。访达不在前台只说一声。
    只给快捷键这类入口：菜单栏、启动器、主界面不列（从那里点，指针不在访达里）。
    ponytail：「移动到」「复制到」里不列插着的外接盘，走「选择文件夹…」。
  - **选中时也能新建文件**（`FinderMenuItem.newBeside`，默认收在「Kitty Tools ▸」）：选中一个文件夹建在它里面，别的建在第一个旁边。
    「新建文件」和它各有各的开关，网址里不分是从哪一项点的，开着一个就认。
  - **自己的脚本**（`FinderMenuItem.scripts` + `FinderMenu/FinderScripts.swift` + `Settings/FinderScriptsPage.swift`）：不另做一套，就是启动器的脚本命令
    开头加一行 `@kitty.finder`：列在右键里、不进启动器；后面能写什么时候出（files、folders、blank、扩展名，`ScriptScope`）。
    选中的东西按顺序当参数（不经过 shell，空格、引号不用转），工作目录是它们所在的文件夹，只选中一个文件夹时是它里面，空白处没有参数。
    下载来的先看全文、`@kitty.confirm` 先问、「停止」、结果给谁，都是原来那一套。扩展在沙盒里读不了脚本文件夹：App 把开着的那几个写成名单放进偏好
    （`Prefs.finderScripts`，不注册默认值、不导出不同步），扩展照着画；点了只交回路径，**App 只认脚本文件夹里读到的、写了 @kitty.finder 的**。
    归启动器：启动器或「脚本命令」关着时不出。替身交给脚本的是替身自己的路径（脚本可能就是要改它）。
  - **停脚本连它起的命令一起停**（`Subprocess.signal`：Process 起的子进程自成一组，按组发信号；不是自成一组的只停它自己）：原来停掉
    「在这里起个服务」这种脚本，python3 会留下来占着端口。脚本另加 `stopsOnQuit`，退出 App 时停掉（没有时限的不停就没处停了）。
  - 对标时查过、没做的：每一项单独设快捷键、菜单里拖着排序、「在终端里跑」的开关（脚本里自己开终端就行）、图片转换、批量改名、系统的「服务」。
  - **没实测**（HANDTEST「访达右键：网盘弹菜单、选中时新建、脚本」）：真的 iCloud / OneDrive 文件夹、桌面上弹出，27 上菜单里的图标，右键跑脚本。

### 截图识别元素（下一版，2026-11-08）

- 用户转来的需求：截图框选时鼠标移到侧栏、工具栏、列表、卡片、按钮上就框出那一块，单击截下；问能不能做、能不能对齐市面上的。
  拍板页 https://claude.ai/artifact/2W5EqQuQohfGTvVdk3fEKz （源文件和探针在主检出 `macos/build/research/shot-element-detect/`），
  15 项，用户「全部按推荐」（同日另问过性能、要不要开关，答复在拍板页 D1 / E1 的思路里）。在检出 `kitty-tools-macos-element`
  （分支 `element-wip`，从 macos `15bcac45`）分两批做；原定 **0.8.0 发布之后**才并回 macos（A2），11-08 用户说「都合并到 macos 并推送」，以合并提交并回。对标只写在这里和注释里。
- 对标（只读网页）：做元素识别的只有 Snipaste、PixPin，都靠系统辅助功能接口，交互一样——Tab 切「只认窗口 / 认元素」、
  滚轮往上大一层；都没有图像兜底，浏览器网页要用户自己打开无障碍。PixPin 默认开、Snipaste 的 Mac 版默认关。iShot（沙盒）、
  CleanShot、Shottr（按像素自动收边）、系统截图都只认到窗口。
- 实测（macOS 27.0.1，探针只读）：App 级按位置查一次中位 0.0–0.3 ms、最慢 13 ms，往上读一串 0.3–2 ms；访达、微信、
  Safari 网页一个点上 4–6 层；Chrome 网页、Electron（Claude、VS Code）、Tauri 网页视图、系统设置右边那页都只有一整块。
  被别的窗口盖着的点上，系统级查询返回的是盖在上面的 App（会查到自家遮罩），App 级查得到被盖着的那个。替 Electron 设
  `AXManualAccessibility` 要几秒才建好、一直开到它退出（VS Code 870 个元素、一个点上 8–10 层），不做（B2）。拍整棵树一扇窗口
  4–188 ms，不拍（B1）。Vision 矩形检测对界面基本全错；自写的分界线检测平的界面能用、复杂背景乱框，不做图像兜底（B3）。
  第 1 批用产品代码再量：第一次问某个 App 27–37 ms（Kitty Tools 自己的 SwiftUI 设置窗 107 ms），同一个进程里之后 0.1–9 ms。
- 做法：冻结时窗口列表多记归哪个进程（`ScreenCapture.Window`、`Shot.owners`）；悬停时 `ElementFinder.query`（App 级命中测试 +
  `AXUIElementCopyMultipleAttributeValues` 一次读种类名 / 位置 / 大小 / 父级，最多 48 层）→ `layers`（裁进窗口和包住指针的
  上层、宽高 < 24 点不算、和窗口差不到 4 点的去掉、相邻差不到 4 点的并成一层留外面的）+ 窗口那层。悬停停在最小那层（C1），
  滚轮 / 双指物理方向往上大一层（C2，`ElementFinder.step`），Tab 切只认窗口（这一次框选），单击选中停着的那层；截图和录屏的
  框选都有，截图翻译 / 识字和 ⌥S 截图翻译没有（C3）；拖框吸附照旧只吸窗口边（C4）。主线程问、一次查询总时限 0.1 s、超了的 App 这次不再问（E1；起初是每个对象 0.1 s，评审指出几十层慢一点就能卡几秒），
  指针还在同一个元素上时只做命中测试（`ElementFinder.Cache`）；不问本 App 自己的窗口（B5）。设置 › 截图「悬停时识别窗口里的
  元素」（`Prefs.screenshotFindsElements`，注册默认值、跟着导出走）拍板 D1 是默认开，同日用户改成**默认关**（「框选时保持屏幕原色和悬停时识别窗口里的元素默认都不打开」；保持原色本来就默认关），没有辅助功能授权时那一行下面出授权行、照旧只认
  窗口、不弹框（D2）。
- 不做：图像兜底、替网页 / Electron 打开辅助功能、元素检测边距、W/A/S/D 挪光标、右键自动标注元素、「不检测」一档、拖框吸到
  元素边。Windows 版用 UI Automation 能做（拍板页最后一节），没出方案。
- 第二轮（同日用户：「识别窗口再优化一下，对照业界的标准，或者 github 开源类似项目」「截图移动到 dock 和顶部菜单的整个区域无法截图」）：
  调研了 ShareX（截图开始时建好整张矩形表，只认 HWND 子窗口）、Greenshot（指针在窗口边上 = 整扇窗口）、macshot（原生 Swift，
  App 级命中后按框往下钻、取面积最小，35 ms / 8 层 / 48 个上限，后台线程只留最新的点）、cindy（核对 AXWindow 和 CG 窗口一致）、
  Thaw（27 上菜单栏图标只能走 AX：各 App 的 `AXExtrasMenuBar`，每个 App 最多 400 ms）、axe-windows（指针停住才查）。做了：
  ① 往下钻（照 macshot，见 mac-overlay-panel §8「往下钻」）：访达列表视图从「滚动区」变成能认到每一行和格，一次 1–8 ms；
  ② 程序坞和菜单栏能整块悬停、单击选中（⌘⇧4 + 空格同样），认元素时程序坞是每个图标、菜单栏是各个菜单和系统图标
  （`ScreenCapture.hoverWindows`、`ElementFinder.dockBar`；第一次读程序坞 42 ms、之后 0.6 ms）；③ 一层的下限 24 → 20 点
  （菜单栏图标高 22）。评审后又改：缓存按进程分开、钻过的只在指针还在最里面那块时用（不然同一个大容器里换一行还给旧的）、往下钻的超时封在一半里、主菜单层级只认 WindowServer 的那一条、菜单栏看不见时不收。没做：AX 挪出主线程（现在有总时限和命中缓存，够用）、第三方菜单栏图标（要挨个问所有 App，第一次几百毫秒）、
  核对 AXWindow、窗口边上 = 整扇窗口、替 Chromium / Electron 临时打开辅助功能（拍板 B2；macshot 是开、结束时只撤自己开的那次）。
- 第三轮（2026-11-15，用户：「希望更精细一点，现在还是有很多识别不到」；拍板页 https://claude.ai/artifact/Nxzsp9Nssftomsw8FVjn96 （标题叫「第二轮」），
  8 项「全部按推荐」；探针、原始数据、别家调研在工作树 element-detect-v2-f18765 的 `macos/build/research/element-detect-v2/`）：
  用只读探针（和产品的 `ElementFinder.swift` 一起编译）在 8 个 App 上每 30–40 点问一次，拿整棵树对照归因。认不到的大多是我们没去拿：
  ① 从不读 App 对象本身，Chromium / Electron 一直不打开无障碍（读一次 App 的 AXRole、不设任何属性，约 0.3 s 后 Obsidian 认出的点 0% → 95%；
  本机有别的程序给不少 App 设了 AXEnhancedUserInterface，所以本机的 Chrome / VS Code 本来就能认）；② 下限 20 点筛掉文件名框（18）、链接（19）、
  开关（16）（访达 32% 的点）；③ 缓存只看指针在不在钻到的那块里，没看进没进它的子元素（系统设置 5% 的点停在大一层）；④ macOS 26 起内容铺到
  玻璃工具栏底下，指针在工具栏按钮上时访达的命中测试给的是底下被盖住的那一行（4–15% 的点）。往下钻读更多个、钻更久、先读 AXVisibleRows 都
  不改变结果；Safari 网页被盖住 62 秒后照样答（遮罩不会让它不答）；Xcode 编辑区空着、终端内容区一整块是对的。图像兜底试了多尺度 XY 切分：
  一扇窗口 12–25 ms，网页这类有留白的版面切得像样，原生 App 里和 AX 的块对得上的 13–30%（侧栏列表、淡底色卡片、整行切不开），别家也都不拿
  图像做悬停识别，C1 先不做。做了：A1 下限（短边 16、长边 20 点）、A2 缓存看子元素和工具栏、A3 工具栏优先（第 1 批，`5fb82400`）；
  B1 叫醒网页（第 2 批：设置 › 截图子开关「也认网页里的元素」默认关，每个进程一次框选读一次 App 的角色，指针停着、还很粗时 0.4 s、1.2 s 各再问一次，刚叫醒 1.5 s 里超时的不拉黑；
  端到端实测新开的 Obsidian 叫醒那一次 1.2 ms、0.4 s 后从「整扇窗口」变成一行字 ⊂ … 7 层）。
  不做：B2 设 AXManualAccessibility / AXEnhancedUserInterface、C1 图像兜底、D1 修饰键只认最小那层、D2 挪出主线程（改完 p95 2–14 ms）。
- 第四轮（2026-11-16，用户手测 0.10.0：两个开关都开着，截图翻译里悬停不框元素、单击不翻，只能拖框）：⌥S 开着「盖回截图上」时走截图
  同一个编辑页（`autoTranslate`），本来就有窗口悬停，只是照 C3 类推关了元素识别、单击选中后也没接自动翻译。C3「截图翻译不加，加了反而多一步」
  说的是没有悬停的那条（`select`，翻译浮窗、识字），对这条不成立。改了：这条认元素照两个开关、单击选中那一块（元素 / 窗口 / 整屏）就直接翻、
  顶部提示「拖动框选要翻译的文字 · 单击翻译 · 滚轮 换大小 · Tab 只认窗口 · Esc 取消」（不提双击拷贝）。没改：默认那条（不盖回、出翻译浮窗）和识字，
  照 C3 仍只拖框（同日问过用户，定了保持）。
- 第五轮（2026-12-30，0.12.1，分支 `claude/shot-seven-next`；用户问和一个开源截图工具比谁认得更强，看完对比说「做进去」）：对比的结论是
  认整扇窗口我们更全（弹出菜单、菜单栏、程序坞、26 起的玻璃工具栏），认窗口里的东西差在**先框哪一块**——我们停在最小那层，常常只是
  按钮上的字。做了：① 每层记下种类（`Layer.role`），悬停先停在整颗控件 / 整行，没有就停最近的格子 / 整段字，都没有才停最小那层
  （`ElementFinder.home`，规矩在 mac-overlay-panel §8「先停在哪一层」），滚轮照旧能换小；② 网页里一段字被链接、粗体拆成几截时合成一段
  （`paragraph`）；③ 叫醒网页后的补问从 0.4 / 1.2 s 加到 2.5、5 s；④ 顺带修：没在滚的悬浮式滚动条是藏着的、照样报框，停在列表右边那
  一条会框出一条看不见的滚动条（对标 macshot PR #360 挡掉 `AXHidden` 的，本机一个 App 上复现、改后没了）。只读探针在访达、Chrome、
  Claude、微信上按网格各问几百到一千多点：访达侧栏「字 → 整行」、网页侧栏「字 → 整条链接」、带粗体和代码的正文「→ 整段」，一次中位
  0.1–0.2 ms、p95 1–4 ms，和改前一个量级。不做：打开完整的辅助功能（B2 照旧）、挪到后台线程、认自家窗口里的控件（B5）。

**启动器 / 启动台按使用习惯排 App（2026-11-10）**（论坛反馈：「唤出启动台之后输入 s 然后回车，结果启动了 Safari」，想要
Shadowrocket；用户看了建议回「按推荐改」；调研笔记和探针在主检出 `macos/build/research/launcher-app-ranking-2026-11-09/`）
- 原因：启动台搜索不看也不记使用记录；启动器只认一字不差的输入、同一输入的记忆 3 天衰减、选过一次压不过平时用得多的。
- 对标：Alfred 4 周滚动窗口、输入和选中绑定（latching），没记录时看系统的使用日期；Raycast 按次数 + 最近程度，「打过的输入或它的开头」都算。
- 改了五处：① 启动台搜索接 `LauncherUsage.boost`、打开成功记一次（搜着时带输入）；② 输入的开头也算：查询以这次输入开头的记录按一半
  （`LauncherUsage.prefixWeight`，E8「提到固定行前面」仍只认一字不差的 `chose`）；③ 同一输入的时间常数 3 → 28 天，条数上限 512 → 1024；
  ④ 公式里同查询那项 a/(a+2) → a/(a+0.5)（`LauncherMatch.weighted`，文件搜索同一个）：选过一次 +0.67，压过全局最多的 +0.5；
  ⑤ 同分时按系统记的使用（`AppCatalog.systemUse`：Spotlight 的 kMDItemUsedDates 按 28 天衰减求和，扫 App 时顺带读，105 个约 50–90 ms、
  不要授权）再标题短的在前。不做：导入别家启动器学过的记录（界面不能出现别家名字）。Windows 的 2–4 条可原样跟上，⑤ 换 Windows 的来源。

**按 App 停用快捷键（2026-11-10）**（用户转来的反馈：全局快捷键和某些 App 自己的快捷键撞了，想「在这些 App 里不响应、把键让给它」，
mac 和 Windows 都要）。拍板页 https://claude.ai/artifact/FKGz6fNopMTW97NsqeFMqS（7 题，用户「全部按推荐」；对标 PixPin 两级忽略表、
Alfred 的 Related Apps、BetterTouchTool 按 App 停用，调研和测开销的小程序在会话笔记 `hotkey-block/`）。
- 拍板：① 一份 App 名单，每个 App 默认停全部（含启动器命令的快捷键和连按两下），那一行的弹出菜单能改成只停勾的几个全局动作；
  ② 设置 › 快捷键 最下面一节；③ 菜单栏菜单一项「在「某 App」中停用 / 恢复快捷键」（前台是本 App、访达、不是普通 App 时没有）；
  ④ 默认空着，不预置；⑤ Windows 另有「全屏游戏时停用快捷键」（默认开），mac 不做；⑥ 名单跟着设置导出、备份、全局同步走；
  ⑦ mac 一批进 0.8.1，Windows 写成 `windows/PLAN-v17.md`。
- 做法：Carbon 热键把键吞掉、前台 App 收不到（以前实测过），所以名单 App 在前台时**不注册**它停用的那几个（`HotKeyCenter.reload`
  按 `HotKeyBlock.rule` 跳过），按键原样到那个 App；`HotKeyCenter` 看着 `didActivateApplicationNotification`，对新前台的规则和
  上次注册时不同才 `reload`（8 个热键注销 + 注册一轮约 0.27 ms，2026-11-10 本机量）。否掉的：触发时判断再把键合成发回去（要辅助功能授权，
  发出去的键又撞上自己的热键）。连按两下本来就不拦键，`reload` 不给停用的动作挂上就行；录屏倒数的临时 Esc、截图时的键不受名单管。
- 存法：`Prefs.hotKeyBlockedApps`（字符串数组、注册了默认值 []），一条「bundle id」或「bundle id|动作,动作」；不认识的动作名原样留着。
  `HotKeyCenter.isActive` 把「因为停用才没注册」也算上（截图框选、状态屏结束时据此 `reload`）。
- 没做 / ponytail：本 App 的浮层开在名单 App 上面时前台还是它，按快捷键收不回浮层（Esc、点外面照常）；整张名单在同步里算一项，
  两台同时各加一个 App 会丢一个（同剪贴板「不记录」的 App）；切到名单 App 到收到通知之间那几毫秒按下的还归本 App（推断，没测）。

**鼠标按键（issue #92，2026-12-13）**（Yezh1i 想在平滑滚动里加一整套鼠标按键映射和手势：侧键、中键触发 Kitty 动作，双击 / 长按 /
按住拖动 / 按键加滚轮，按 App 覆盖；用户「快捷键页能设就好，不用往平滑滚动里加」）。拍板页
https://claude.ai/artifact/XoVR1NbXnrG1Venc4op9ZM（9 题，用户「全部按推荐」；对标 BTT 的普通鼠标触发器、Mac Mouse Fix 的「设了就整颗接管」
（MMF License 要求衍生作品带上它的收费系统：代码一行不看不抄）；Raycast、Alfred 只认键盘，Keyboard Maestro 的 USB 设备键拦不住原来的动作）。
- 拍板：① 快捷键页一节「鼠标按键」（在「面板里的按键」之后、停用名单之前），一行一颗键 → 弹出菜单，键盘组合不动，一颗键只做一件事；
  ② 中键和第 4 颗起的键，可带 ⌘⌥⌃⇧（完全对上才算），左右键不能设，不带修饰键的中键设了东西时那一行提醒一句；③ 只做全局动作 + 启动器
  命令（触控板手势那份菜单不列「系统」；2026-12-18 推翻，见本节最后一条）；④ 第八处事件拦截 `Shell/MouseButtons.swift`，只收中键和侧键，左右键、指针移动、滚轮一概不收
  （mac-overlay-panel §11）；⑤ 按下就做，这次按下连同拖动、抬起一起吞，别的整次放行；⑥ 按 App 让出用「在这些 App 里停用」，按这一下送去的
  进程判（键盘照旧按前台），虚拟机 / 远程桌面 / 游戏全让出（平滑滚动那份）；⑦ 新偏好 `Prefs.mouseButtonBindings`，跟着导出、备份，不同步
  （localKeys），格式不升；⑧ 快捷键页 + 速查表 + 设置搜索，菜单栏不写；⑨ 0.11 之后。默认一颗都不设。
- 不做（回复里推荐专门的鼠标工具）：双击、长按、按住拖动、按住拨滚轮、模拟中键点击、按 App 各绑各的、多只鼠标分开设
  （「发快捷键给前台 App」原来也在这里，2026-12-18 做了）。
  调度中心系统自己能设（系统设置 › 桌面与程序坞 › 快捷键…）。
- 做法：拦截线程只读 `MouseShared`（`Mutex` 的路由：设了哪些键、哪个进程让出哪几颗、停没停；`Atomic` 的锁屏），主线程照偏好、停用名单、
  正在运行的 App（启动 / 退出通知，分类读一次）整份算好换上；吞下的那颗投回主线程走 `AppDelegate.performTarget`（`performGesture` 拆出来的，
  手势按前台算好规则再调它）。热键停着（`HotKeyCenter.suspend`）时 `setPaused(true)` 整条放行，`reload` 恢复；`isActive` 把它没停着也算上（评审：看「建着」的话录快捷键中途截图会把热键提前恢复，没建拦截时停过一次就一直停着）。
  按着的那颗键记在共用的 `MouseShared.capture` 里（评审：动作把本 App 带到前台会整条重建，记在线程自己那里的话抬起会漏给 App）。
  录鼠标键借 `KeyTarget.mouse`（同录制框：同一时刻只录一个、录的时候热键停着）。别的改鼠标按键的工具在运行时那一节橙字（`MouseButtons.otherTools`，
  只列 bundle id 确定的几个）。
- 单测 `MouseButtonsTests`（键的写法、偏好那一段、成对吞、路由、拦截只收中键侧键、让出、设置页的行和橙字、速查表）；截图自检
  `SnapshotProbeTests/mouseButtons()`（图以 mouse-buttons- 开头）；按需实机自检 `MouseButtonsLiveTests/liveSwallowsBoundButton()`（跑之前先问用户）。
- 没验的（HANDTEST「鼠标按键」）：真鼠标按下 / 抬起 / 按着拖；吞了按下指针照常动（推断）；安全输入期间鼠标键照样到拦截（推断：TN2150 只说键盘）；
  系统给调度中心设的鼠标键、厂商驱动、别的鼠标工具抢同一颗键时谁先拿到；Windows 不跟（方向页 E3，等 mac 用一阵再排）。
- **2026-12-18 发送快捷键和系统动作**（用户转来的反馈：「要是能把对标产品的按键映射搬过来就好了」，那位用户在键位映射插件里找鼠标键的
  HID 编号卡住；用户「鼠标按键加上发送快捷键和系统动作」，推翻拍板 ③）：菜单和触控板手势同一份（`TargetMenuItems` 去掉了 `system`
  参数），多「系统」一组：发送快捷键（发给前台 App，`TrackpadGestures.send`）、静音、系统截图三种、切换全屏、调度中心；选了发送快捷键
  菜单左边出录制框（`KeyTarget.mouseKeys`，什么键都行、不查重，同触控板手势；录的时候热键停着、鼠标键的拦截跟着整条放行）。偏好写法
  不变（`keys:` / `system:`），0.11.0 读到当认不出的行原样留着；让出同命令只跟「全部」（`isBlocked(by:)`）。舞台借触控板手势那块
  （`TrackpadGesturesDemo.result` / `resultName`）。拦截线程一行没动。快捷键发给前台 App、不是指针下的那扇窗口（让出照旧按指针下的
  进程判）；带修饰键的鼠标键（⌥侧键 4）按着的修饰键会不会叠到发出去的组合上没验（事件上的修饰键是写死的，推断不叠）。
  同日可发现性：平滑滚动、键位映射两页各一行「鼠标按键 ›」（`MouseButtonsLink`，跳到快捷键页这一节），搜索词补「按键映射」「侧键映射」等。

### 插件与保持唤醒（2026-11-12 立项）

- 用户 2026-11-12：「#3 和 #14 的功能如果做进来就考虑做成插件化的功能了，后续大模块的新功能基本都会以插件的形式存在了」。
  拍板页 https://claude.ai/artifact/UDBE97XGLMnZT9HobHz1mk （源文件在工作树 `issues-plugins-463c97` 的
  `macos/build/research/plugins-2026-11-12/decisions.html`，同目录 `demo.html` 是网页模拟的演示），10 项，用户「全部按推荐」。
  在分支 `plugins-wip`（从 macos `632e5c4e`）做。对标只写在这里和注释里。
- **插件 = 内置插件**（A1）：代码编进 App，就是一个 `Feature`（`Feature.plugins`，`isPlugin`），同样一个开关——「添加」= 打开、
  「移除」= 关掉（设置和数据留着）。和功能的区别只在露不露面：**新装、升级都默认不添加**（`defaultOn` false）；没添加的不进设置侧栏
  （也不进「已关闭」那组，`SettingsPage.absentPlugins`、`SettingsRoot.absent`）、设置里的搜索（落到通用页，「功能 ›」下面就是它）、
  欢迎引导、「功能」列表和主界面的「N 个功能关着」（`Feature.listed` 不含插件）；添加了才进侧栏「插件」一组（排在功能后面）、菜单栏、
  主界面、快捷键页、速查表、启动器。正看着的插件页被移除时回到「功能」页。不做：能下载的进程内插件包（同团队签名载得进来，但没有
  稳定的模块接口、卸不掉、崩了一起崩）、别人写的原生插件（要关库验证）、独立插件 App（等第一个真要隔离的模块再搭）。
- **在哪添加**（A2；2026-11-17 起改成侧栏的「全部插件」，§10「插件页改版」）：设置 › 通用 › 功能 下面一组「插件」，每个一张卡（40 pt 色块、名字、一句话、要的授权、后台做什么，
  `Feature.pluginFacts`）+「添加」/「移除」（`FeaturesPage.PluginCard`）。已有的十个功能不挪（A3）。
- **启动器里的「添加…插件」**（A4，`LauncherModel.pluginOffers`）：没添加的插件，打到它的名字或关键词（`Feature.pluginWords`；整个词打全、
  英文至少 4 个字母、中文至少 2 个字）时，本地结果后面、兜底前面一行，↩ 打开 设置 › 通用 › 功能、滚到那张卡、描一圈强调色两秒
  （`SettingsNavigation.focusedPlugin`）——不直接添加，先看清要什么授权。这是「关着的功能入口全藏」（mac-native §1）的唯一例外。
- **保持唤醒**（#3，B1–B4；照 2026-11-08 那份的 A2）：`KeepAwake/`，设置页 `Settings/KeepAwakeTab.swift`，家族色靛紫
  （`Style.Family.keepAwake`），图标 `kitty.keep.awake`（咖啡杯，`icons/feature/`，mac 已生成；Windows 那份在 windows 分支上跑）。
  - 手动开一段：无限期 / 30 分钟 / 1 / 2 / 5 小时 / 到某一刻；默认屏幕也不熄（`Prefs.keepAwakeDisplay`，能改成只防系统睡眠）。
    做法同状态屏的「电源」：`ProcessInfo.beginActivity`（`StatusScreen.activityOptions`），不起 caffeinate、不要授权，退出时系统收回；
    不跨重启。到点、醒来、改系统时间、换时区、偏好变了重新算（一个等到「下一次要变」的 Task，没开时什么都不跑）。
  - 定时一条（`Prefs.keepAwakeSchedule`，`KeepAwakePlan.Schedule` 的 JSON，默认关、工作日 9:00–18:00）：结束早于开始 = 跨午夜、
    算在开始那天，「全天」单独一个开关（开始等于结束不当全天：拨时间时两边会短暂相等）；下一次要变只算真的进出（连着的两天全天之间的半夜不算）；手动开的优先。跟着设置导出，**不同步**（`SettingsSync.localKeys`，B4）。
  - 入口：全局动作 `HotKeyAction.keepAwake`（加在末尾、不设默认键：按一下开无限期、再按停，开着时叫「停止保持唤醒」，
    `ActionState.awake` / `isRunning`）；菜单栏「保持唤醒」带子菜单（开着时项名后写还剩多久、「停止保持唤醒」；没开时「开始（无限期）」
    和几档；定时的时段里一行灰字；「保持唤醒设置…」，`AppDelegate.addKeepAwakeMenu`）；主界面一格；启动器「awake 2小时」
    「保持唤醒 到18点」「防息屏 无限期」（`KeepAwakePlan.query` / `parse`，借提醒的 `ReminderPhrase.duration` / `moment`，时间以外只许
    剩连接词；`LauncherModel.keepAwakeItems`，行是 `.prompt` + `awake-` 前缀；只打关键词的是内置动作那一行，搜得到 awake）；
    开始 / 停止 / 到点 / 进出时段刘海岛说一声。关键词进网页搜索保留词；**不进「命令和别名」表**（插件自己能移除，没添加时表里不该有它）。
  - 0.8.0 自带的「防止睡眠 awake」脚本删掉（B3），awake 这个词给插件，插件没添加时打 awake 出「添加…插件」那一行。
  - **0.9.0 里没有它**：发布前按用户「拿掉」拆出去（`07da6ad3`，awake 脚本放回来）；2026-11-16 用户要合回来，`git revert 07da6ad3`
    原样加回（含刘海岛完善第 1 批的「手动那段挂上刘海」），awake 脚本再删掉，更新日志写在下一版（0.10.0）。
  - 做不到写进设置页：合上盖子照样睡（接着电源和外接显示器时除外）。
- 独立评审（一个没看过改法的 agent，9 处，都修了）：时段里手动那段到点时岛上说成「照常睡」、和「时段结束」连弹两条（并成一句）；
  偏好变化碰巧赶上到点时不提示（到点总要说，只有定时被改引起的进出不说）；每天全天写成「到 明天 0:00」（只算真的进出）；
  开始等于结束自动当全天（改成单独的开关）；添加了插件搜 awake 落到通用页（`SettingsPage.matching`：只有没添加的插件的词才算
  通用页对上）；卡片滚动太早；读屏听不到授权 / 后台两行；移除插件时手动那段悄悄停（说一声）；中文关键词不带空格不认。
- 单测 `KeepAwakeTests`（时段、跨午夜、全天、读写、解析、启动器那几行、添加插件那一行）；截图自检 `SnapshotProbeTests/plugins()`
  （图以 plugins- 开头）。待手测 HANDTEST「插件与保持唤醒」。
- **七样改插件**（2026-11-13，拍板页 https://claude.ai/artifact/DEKeRvQeZR3VxkVA9Bx2Fr 第 2 版，用户「全部按推荐」）：功能只剩剪贴板、
  启动器、翻译、截图、录制（P1），便签、提醒、状态屏、启动台、程序坞预览、访达右键进 `Feature.plugins`，另加 `Feature.island`。
  - 升级不动（P2）：偏好键、默认值都照旧（`defaultOn` 只有程序坞预览、访达右键、保持唤醒是 false），开着的就是添加着；
    刘海岛没人存过、按添加着算，升级上来点刘海照旧能用。新装由 `seedNewInstall` 写成全没添加。
  - 刘海岛只做「多出来的」那一半（P1b）：`Island.hasExtras`（AppDelegate.applyFeatures 跟着给）挡 `setActivity`、进行中缩进耳朵、
    常驻的刘海监听；点刘海 / 停留 / 下滑看 `respondsToNotch`（插件添加着且「点刘海打开」——原来叫「点刘海叫出那一张」——开着）；「打开刘海岛」动作归
    `.island`；`SystemNotices.apply` 没添加时一样都不听。提示本身不动。
  - 侧栏五组（P3）：通用 ｜ 文字与搜索 ｜ 截图与录制 ｜ 插件 ｜ 快捷键、关于；插件页顶上的「启用」去掉，页底统一
    `PluginRemoveSection`；卡片补 `pluginFacts`（P4）、`pluginWords`（P6），按 `isAvailable` 过滤（macOS 15 没有启动台）；
    欢迎引导第一屏下面一组紧凑三列列插件、默认不勾（P5）；同步那一节、刘海岛页、提醒进状态屏的「功能关着」改说「插件没添加」（P7）。
  - Windows 这次不动（P8）。单测：FeatureTests（转过来的默认添加着、新装全没添加、功能剩五个）、SettingsListTests、HomeTests、
    ShortcutsTests、IslandActivityTests.extrasFollowPlugin、KeepAwakeTests.pluginOffers；待手测 HANDTEST「七样改插件」。
- **#14 平滑滚动**排在后面另发（C1 C2）：第一版只做鼠标平滑 + 鼠标单独反向 + 按 App 停用 + 修饰键；拦截放在 Kitty 里单独一条线程
  （要改 mac-native §3、mac-overlay-panel §11 两条红线），先做探针。Mos 是 CC BY-NC 4.0，不拷代码。2026-11-17 开做，见下一节。
- **自动停**（2026-12-17 全局优化，拍板页 https://claude.ai/artifact/NtvftgBS9sVzBbVpLaFrmj C1「全部按推荐」；思路参考 KeepingYouAwake（MIT），
  一行代码没拷）：锁屏后停（`Prefs.keepAwakeStopOnLock`，0.12.0 默认开、0.12.1 起默认关，见下面 12-29）、开着低电量模式或没接电源且电量低于阈值时停（`keepAwakeStopOnLowBattery`
  默认开、`keepAwakeBatteryThreshold` 10 / 20 / 30 / 50%，默认 20；三个都注册默认值、跟着导出和同步）。判断是纯函数 `KeepAwake.pause`（锁屏排最前）。
  手动开的那一段停了就不回来；定时、「这些 App 开着时」只是先停着（`paused`，状态写「暂停 · 电量低于 20%」），原因没了接着来。停的时候岛上说为什么；
  锁屏时岛看不见，解锁时说「锁屏时停了保持唤醒」；赶上电量低 / 低电量模式时手动开一段不开、岛上说为什么。电源走新抽出来的 `SystemNotices.PowerWatch`
  （IOKit 电源通知，刘海岛的电源提示也改用它，C 接口仍只在那个文件），低电量模式听 `NSProcessInfoPowerStateDidChange`，锁屏听分布式通知；都不轮询。
  设置页加一组「自动停」，合上盖子系统照样睡写在这一组的 ⓘ 里（原来在「定时」的 ⓘ 里）。单测 `KeepAwakeTests.pauseReasons` /
  `beginIgnoresPauseWhenSwitchedOff`；截图自检 `SnapshotProbeTests/plugins()`、`keepAwakeApps()`；手测 HANDTEST「全局优化插件手测」第 1–6 条。
  - **评审后（2026-12-18）**：锁屏只在「屏幕也不熄」那一档算（屏幕照常熄的那一档熄屏就可能自己锁屏，一锁就停等于白开；设置页那一行的小字写着）；
    低电量模式只在有电池、没接电源时算（台式机不因为它停，和设置页「没接电源时」一致）；电量有 2 个百分点的回差（停在低于阈值，回到阈值 + 2 或
    接上电源才接着来，`batteryHysteresis`）；锁没锁每次重算都现读会话（`InputBlock.isSessionAway`，锁屏 / 解锁的通知来的那一下直接给），另听会话
    切走 / 切回——快速切换用户切回来时不一定发「解锁」。单测 `KeepAwakeTests.pauseReasons` 跟着补；手测「全局优化插件手测」第 19–22 条。
  - **「锁屏后停」改成默认关**（2026-12-29，0.12.1，分支 `keep-awake-lid-wip`；用户转来的反馈「今天更新之后，保持唤醒不生效了……插电状态下盒盖」，
    用户定「改成默认关」）：0.11.0 没有任何锁屏判断，0.12.0 默认开，升级上来的人一锁屏手动那段就停、解锁不回来。只改注册的默认值：没碰过的
    （偏好里没有这一项）变成关，自己拨过的存着 true / false、不变；导出和同步只带存过的，格式不升。规矩：**改变已有功能行为的开关，新加时默认按老样子**。
    查清的：**没接外接屏时合盖必睡，哪一版都拦不住**——`IOPMLib.h` 写明 `PreventUserIdleSystemSleep` 挡不住合盖，macOS 15.6 的
    xnu / PowerManagement 源码同（内核只在「外接屏 + 接着电源」时合盖不睡），27.3 本机日志插着电、别的 App 开着同类断言照样
    「Clamshell Sleep … Using AC」；那时是先决定睡、约 0.3 秒后才来锁屏通知。接着外接屏（合盖不睡）时才轮到这个开关：锁屏一停、闲置就睡。
    没证实：反馈用户接没接外接屏。没接外接屏也不睡要管理员权限改系统的睡眠开关，连电量低、过热时的睡眠一起关掉，不做。
    单测 `KeepAwakeTests.lockWhileSessionRuns` / `pluggedInOnlyLockPauses`；手测 HANDTEST「保持唤醒：锁屏后停默认关」。
- **借鉴开源项目的规矩**（同一张拍板页 L1）：MIT / Apache / BSD / Unlicense 的代码能拿，带上它的 LICENSE 放进 `Resources/`、设置 › 关于
  最底下的致谢加一行（`AboutTab.credits`）；GPL、AGPL、CC BY-NC 的一行代码都不拷、只借思路，致谢里写「只借思路」、不带许可全文的链接。
  这一批加了三行：保持唤醒参考的 KeepingYouAwake、平滑滚动参考的 Mos（CC BY-NC 4.0）、菜单栏收纳参考的 Ice 和 Thaw（GPL-3.0）；
  这一批没有拷任何人的代码，所以没有新的许可文件。

### 平滑滚动（插件，issue #14，2026-11-17）

- **滚动模式和跟屏幕刷新**（外部 PR #128，hesier；2026-12-30，0.12.1，用户「收下并修正」）：
  ① **柔和**（`Prefs.smoothScrollMode`，默认「经典」= 原来的曲线，一点没动）：只管一格一格的滚轮。大的位移多过一道滤波（48 ms），减速按
  剩多少收尾，快停下时每帧都有 1 个像素，不再停一下又挪一点；一格不到 35 点的（「滚动距离」调到约 87% 以下的单格）和经典一样。
  代价是中段平均晚 50–90 ms。手感是作者拿 G304、60 Hz 屏调的，75 Hz 上改善不稳定，120 / 144 Hz 只回放过。
  ② **出帧跟滚轮所在那块屏的刷新信号**（`ScrollClock`、`ScrollPulse`）：柔和一直跟；经典只在几块屏刷新率不一样时跟（合并时加的）——原来
  按最快那块出帧，100 Hz 旁边的 60 Hz 屏上相邻两帧的位移差四成多，跟了以后约 12%（用这份曲线算的）；只把定时器换成 60 Hz 不够，
  和刷新错开得不巧的那几段反而更抖。同类工具修过一样的（Mac Mouse Fix 3.0.3、它的 PR #2148）。刷新信号断了定时器接管。
  回调后错开 0.3 帧再发，躲开窗口服务器收事件的那条线。
  ⌘ 平滑缩放固定用经典曲线。本机 60 / 100 Hz 两块屏上 `NSScreen.displayLink` 挂在后台线程都准（60.0 / 99.6 次每秒）。
  手感要一只滚轮鼠标才看得出，没人手测过合并后的样子：HANDTEST「平滑滚动手测」2a–2c。

- 来历：issue #14「希望把 Mos 也加进来」；插件化拍板页（上一节）C1「做，第一版三样」、C2「Kitty 里单独一条线程」，用户 2026-11-12
  「全部按推荐」。11-13 在 `plugins-wip` 上起了个头没提交（只拷出来用，那个工作树没动）；2026-11-17 从 origin/macos `09e5eced`
  另开分支 `smooth-scroll-wip`（检出 `kitty-tools-macos-smoothscroll`）接着做。对标 Mos 的行为（CC BY-NC 4.0，**不拷代码**），
  做法是通用的「目标 + 指数逼近」。插件，默认不添加（A1）。
- **只管鼠标滚轮**：不连续的滚轮事件（`scrollWheelEventIsContinuous` = 0）且没有滚动 / 惯性阶段的才接；触控板、妙控鼠标不平滑。
  **妙控鼠标只反向**（2026-11-18，用户装了 0.10.0 反馈「怎么设都不对、鼠标没反向」：用户接的是妙控鼠标，原来连续的一律放过，
  平滑和反向对它都不起作用）：只听的探针实测它和触控板发的事件一模一样（连续，开始 / 变化 / 结束 + 惯性，开始那个行数是 0、像素 1），
  只有发送设备不同——没公开的字段 87 是设备在 IORegistry 里的编号（惯性那段也带着），挂在 `AppleMultitouchMouseHIDEventDriver` 下
  就是妙控鼠标（触控板挂 `AppleMultitouchTrackpadHIDEventDriver`；两台的 `DeviceUsagePairs` 一样，分不开）。开着反向时同一下的
  每个事件都就地反（不看距离是不是 0）；不平滑（它本来就滑着滚）。对标的 Mos 按「有阶段就是触控板」认、同样分不出妙控鼠标
  （它源码注释写明分不出，caldis/Mos #471 #753「妙控鼠标反向不起作用」至今开着），按发送设备认是这里自己的做法。修复在分支 `claude/smooth-scroll-magic-mouse`，没并。
- **滚多远**：系统给的行数（定点的 `FixedPtDeltaAxis`，带系统设置里「滚动速度」的加速；一格至少按一行算）× 每行 40 点（浏览器内核
  给滚轮定的换算，100% 时在网页里和不平滑差不多远）×「滚动距离」（50%–300%，默认 100%）。**这两个数没拿真鼠标量过**：
  `SmoothScrollTests/record()` 只听不改，跑的时候拨滚轮就打印系统给的值，量出来不对就改 `pointsPerLine` / `lines(_:)`。
- **怎么滑**：每格加进「还没滚完的」，每帧放剩下的 1 − e^(−dt/τ)，τ 由「平滑程度」0…100 定（40–200 ms，默认 50 → 120 ms，
  约 0.36 秒滑完九成五）；剩不到一个点一次放完；像素整数地发、零头攒着，加起来一点不差；两帧之间最多按 50 ms 算。往回拨一格把
  没滚完的扔掉、马上往回走；**去抖**：离上一格不到 50 ms、方向相反的单独一格当成滚轮抖了一下，吞掉不理，连着两格反向才认。
  滑着时鼠标按下（左 / 右 / 其他键）就停（同触控板手指一碰惯性就停）。
- **修饰键**（C1「一个修饰键临时不平滑或改横向」）：⌥ 按着不平滑；⇧ 按着上下换成左右、照样平滑（系统已经换成左右的不再换）；
  ⌘ / ⌃ 按着不平滑（缩放交给 App 和系统）。反向不看修饰键；⇧ 拨的还是上下那个滚轮，跟着「上下反向」。合成的帧把修饰键清空：
  滑到一半按下 ⌘ 不会变成缩放。**平滑程度拉到 0 = 不平滑、只反向**（评审建议：单独反向鼠标是这类工具的主要用途之一，不另加开关）。
- **滚轮缩放**（issue #37「开了平滑滚动后无法用滚轮放大缩小图片」，2026-11-19，报告里没说哪个 App、怎么缩放）：按着 ⌘ ⌃ ⌥
  的一格本来就原样放过（单测从真的 CGEvent 取修饰键锁住），这次补上**这一格把正在滑的那一段停掉**（`ScrollSmoothing.halts`：
  原来剩下那截接着往下滚，和缩放搅在一起）；Kitty 自己的钉图是不按修饰键、滚轮直接缩放的，平滑后收到的是没有手势阶段的
  像素增量（一行 40 点），原来按触控板算、一格放大约 50%，改成按一行 8 点折回来（`PinPanel.zoomDelta`，同不开插件的约 8%）。
  **别的 App 里不按修饰键、滚轮直接缩放的看图**（聊天软件的看图窗口、网页看图层这类）在事件这一层认不出来：平滑把一格换成一串
  触控板式的像素增量，它们有的当成两指拖动、有的按 `deltaY` 取整成 0，所以不缩放——没加自带名单（拍板要求不靠名单），也没用
  辅助功能问光标下是不是滚动区（每下滚动问一次别的 App，Chromium 系会因此整个打开无障碍树、变慢）；用户的办法是把那个 App
  加进「在这些 App 里停用」或按住 ⌥ 拨。等报告人说是哪个 App 再定要不要例外（先问用户）。
- **余量不跟着鼠标走**（issue #50「右边窗口滑着时鼠标挪到左边窗口，左边接着滑」，0.10.2 / macOS 26.7 报的，2026-11-24）：
  根因是合成的帧原来 `post` 到会话层，系统按**发出那一刻**的光标重新找窗口（帧的位置也是新建时的光标），滑着时鼠标挪到哪、
  剩下那截就滚到哪。对标的 Mos 2026-03 起同样这么改的（它的提交说明「动量阶段光标移动不会将滚动事件带到其他应用」）：拦截挪到
  会话层**加了注解**的那一点（这里的滚轮带着系统定好的目标进程 `eventTargetUnixProcessID`），帧是最近那一格的**拷贝**改成像素距离，
  `postToPid` 直接投给那一格的目标进程，进程里 AppKit 按拷过来的位置找到原来的窗口和视图——同触控板甩出去以后鼠标挪走、惯性还在
  原来的窗口里滑完。拷而不新建：系统给原事件记的东西都带着（光标下的窗口那两个字段 91 / 92 新建的事件写不进去、在这一点上的
  滚轮上读出来也是 0，进程里怎么认窗口从外面看不到，Mos 同样拷原事件）。拷贝上的距离照新建的像素滚动按 行 → 像素 → 定点 写
  （同就地反向：写行数时系统重算另外两个），实测三个字段、`NSEvent` 的 `scrollingDelta` / `deltaY` 和原来发的帧一模一样（Mos 只写
  像素那个，`deltaY` 留着原来的行数），时刻换成现在（新建的帧是 0，拷贝带着原滚轮的；`DispatchTime.uptimeNanoseconds` 和事件时钟
  同一个），滚动次数清零。**记号要写在事件源上**：拷贝带着原滚轮的事件源，发出去时 `eventSourceUserData` 按源上的算（真滚轮的 0、
  探针的探针记号），字段上写的留不住、`setSource(nil)` 也不行（liveProbe 第一次跑一帧都没记下：帧回来带着探针记号、被当成触控板把
  这一段停了）——帧换上这条线程自己的 `CGEventSource(stateID: .privateState)`，记号写在它上面（Mos 也是写字段，它的帧走 postToPid、
  不回自己的拦截，碰不到）。再拨一格**换了地方**（别的进程，或离上一格远过 40 点：认不出窗口，只能按距离；手晃几个点不算）先把
  原来没滚完的扔掉、新地方只滚新拨的（`Motion.add(dx:dy:to:)`）；同一个地方接着叠、位置跟最近那一格。探针的帧、读不到目标进程的
  （是 0）照旧 `post` 到会话层（探针的要回到拦截里吞掉）。没选「鼠标挪出窗口就停」：要每帧认光标下的窗口，剩下那截也白丢了。
  单测 `motionDropsRemainderOnNewTarget`、`frameFollowsLastWheel`（只建不发，含事件源上的记号）；`liveProbe` 多查帧在那一格的位置、
  注解的那一点上有目标进程，2026-11-24 用户点头后跑了两遍：第一帧 8–10 ms，28 帧正好 120 点、帧都在那一格的位置，主线程卡住的
  半秒里出了 26 帧。帧投进别的进程以后落没落到原来的视图要真鼠标看：待手测 HANDTEST「平滑滚动余量不跟着鼠标走」。
- **点击不等拦截**（2026-11-30，用户转来的反馈「开着平滑滚动，企业微信里点聊天卡片会卡顿，Mos 以前也有过」）：鼠标按下原来和滚轮
  在同一个会吞事件的拦截里（只用来停掉正在滑的那一段、一律放行），可就算原样放行，系统也要等这条线程回话才把点击往下送——线程那一下
  慢了，每一下点击都跟着晚、App 收到按下时键可能已经松开。Mos 4.0 把左右键收进会吞事件的拦截后出了同一类问题（Caldis/Mos #870
  #882 #885 #890：企业微信点会话卡住、滚动条不消失、滚轮像在拖选），4.2.0 把左右键挪进只听的拦截修好（3.5 本来就是只听的，没这个问题）。
  改成：会吞的只收滚轮，三种鼠标按下在同一条线程上另建只听的（`.listenOnly`、尾插，系统不等它；`ScrollTap.swallowedTypes` /
  `listenedTypes`，单测 `clicksAreOnlyListened`，liveProbe 读系统的拦截列表核对：会吞 0x400000、只听 0x200000a）；只听的建不起来照样
  平滑、只是点一下不停。片段展开的 `KeywordTap` 没有「输入监控」、换成不吞键的那种时也把鼠标按下收进去了，同样拆开。
  实测（scratchpad 里的独立探针：照两种写法建拦截，从 HID 层往自己的小窗点 90 下，后台跑着全量单测）：拦截线程闲着时改前改后都是
  2–4 ms（同没有拦截）；线程那一下耽搁 20 ms 时，改前点击晚到 26–28 ms、按住 3 ms 的快点 6/6 到 App 时键已经松开，改后 2–3 ms、0/6。
  排除了的：`postToPid` 往卡住的进程发帧不堵线程（480 次中位 0.014 ms）。企业微信本身没复现（要登录；5.0.13 是原生 + Qt + CEF +
  Flutter 混合的），根因按 Mos 的经过和探针推断，真机待手测 HANDTEST「平滑滚动点击不等拦截」。「在这些 App 里停用」对这个没用：停用只管
  滚轮，点击照样过那个拦截（0.10.0–0.10.4 上的临时绕法是先移除插件）。
- **反向只反鼠标**（滚轮鼠标和妙控鼠标）：上下、左右各一个开关（默认关）；系统设置里的「自然滚动」鼠标和触控板是同一个开关，这里在它的结果上再反一次，
  设置页副标题照系统现在开没开写。停用的 App 里照样反（issue #89 起，见下一条）。合成的帧照抄原滚轮的「方向已经按自然滚动翻过」（没公开的字段 137，
  `NSEvent.isDirectionInvertedFromDevice`，反向开关反过的再翻一次）：按物理方向算的地方（截图框选里滚轮换层）不会反。
- **停用的 App**：按前台 App 认（光标下的后台窗口不另认，ponytail）。用户的名单（默认空）+ 自带的虚拟机 / 远程桌面（一格会变成
  几十个小滚动传过去，`ScrollSmoothing.builtInExcluded`，不在名单里显示）+ App 自己写了游戏分类的（`LSApplicationCategoryType`
  …games）。**Kitty 自己的启动台、截图框选当 key 时也不平滑**（评审发现：启动台一格一页、框选一格换一层要的是一格一格；这两块
  面板不激活本 App，前台还是别的 App），`SmoothScroll.pausesSmoothing`。
  **停用 = 不平滑、反向照旧**（issue #89「鼠标反向失效」，0.10.6 / macOS 15.8.3 报的，2026-12-10：远程桌面 App 里反向不起作用，
  App 自己的设置页、连上的 Windows 里都是；开着它时在 macOS 里也偶尔失效几秒后恢复）。根因：停用原来是整个不管（`decide` 一进来
  `excluded` 就 `.pass`），自带名单里的远程桌面、虚拟机、游戏和用户名单里的 App 在前台时连反向也没了；又是按前台 App 认，远程桌面
  在前台、指针在它后面别的窗口上拨也不反（报告里「偶尔失效几秒」最可能是这个，切过去就好了）。自带名单本来只为平滑（一格变成
  几十个小滚动传过去），反向是这只鼠标的方向、一格还是一格，哪个 App 里都该一样。改成停用和按着 ⌥、投给程序坞（#72）走同一条：
  不平滑、照开关就地反（`decide` 里 `excluded` 并进那一行；妙控鼠标同样照反）。屏幕边上的滚轮（#71）在停用的 App 里照旧不换成
  调一档。Kitty 自己的启动台、截图框选（`pausesSmoothing`）也走这条：截图框选换层按物理方向算（字段 137 跟着翻），不变；启动台
  按 `scrollingDeltaY` 翻页，开着反向时翻页方向跟着反（同 #72 的系统启动台），照样一格一页。设置页「方向」
  「在这些 App 里停用」的 ⓘ、选 App 面板的说明、插件介绍第三条跟着改。报告人没说是哪个远程桌面 App：自带名单里没有的（国内的
  几个）只有他自己加进名单时才是这个原因；App 按字段 137 自己换回物理方向再发给远端的话，远端那边看不到反向，要他装上新版看
  （HANDTEST「停用的 App 里照样反向」）。单测 `excludedAppsStillReverse`。没做：停用改按这一格的目标进程认（注解的那一点上读得到，
  #72 已经在用；要在主线程维护进程 → bundle id / 分类的表），反向不跟着停用走以后只剩平滑受前台影响。
- **一格一页的系统界面**（issue #72「开启鼠标平滑后，启动台翻页需要滑动多下才能切屏」，0.10.6 / macOS 15.8.3 报的，2026-12-07；
  插件列表里没有 Kitty 的启动台，15 上它也不出现，说的是系统启动台）：15 及以前的系统启动台是程序坞（`com.apple.dock`）画的。
  根因：平滑把一格（不连续的滚轮，启动台照「一格一页」翻）换成一串连续的像素滚动（没有手势阶段），启动台把这种当成手指拖着页面走、
  停下时按拖了多远多快决定翻不翻——Kitty 自己照 15 复刻的启动台就是这么写的（`LaunchpadModel.scroll`：precise 且没有阶段的
  跟手、停 180 ms 后按页宽和速度定），一格平滑后只拖 40 点上下、越滑越慢，弹回去，连拨好几格攒够了才翻。系统启动台的内部看不到，
  按它在 15 上的这个表现和 Kitty 复刻的同一套推断；2026-12-08 作者在 15.8.3（普通滚轮鼠标、系统启动台）上印证：
  按住 ⌃ / ⌥ / ⌘ 拨（平滑原样放过那一格）就一格一页；把「启动台」加进「在这些 App 里停用」没用（停用名单按前台 App 认）。
  这一格投给的是不是程序坞（修法靠它认）要装上新版看（HANDTEST「系统启动台翻页」）。
  修法：投给程序坞的那一格不平滑、照样反向（`ScrollSmoothing.decide` 的 `paged`，同按着 ⌥ 的那一路）。按**这一格的目标进程**认
  （会话层加了注解的那一点上本来就读它，issue #50）：一格一格的滚轮才用 libproc 的 `proc_pidpath` 看它的可执行文件，在
  `ScrollSmoothing.pagedProcesses` 里就是（只认程序坞；不缓存，程序坞重启换编号也认得；触控板、妙控鼠标的事件不查）。
  没按前台 App 认：程序坞是 LSUIElement，启动台开着时前台是不是它没准，「在这些 App 里停用」也是按前台认的，所以用户自己把
  程序坞加进名单不一定绕得过去（也不用加了）；没读窗口列表认启动台（`CGWindowListCopyWindowInfo` 一次几毫秒，不能放在每格滚轮上）。
  滚轮在程序坞本身、叠放、15 上的调度中心里原样给它们，和没装插件时一样。屏幕边上的滚轮（issue #71）不看这个（程序坞贴着屏幕下沿，
  看了的话下边设了音量就几乎用不了）。26 起没有系统启动台；滚轮不切桌面、
  不切全屏 App（那是触控板的横扫），这类没有要放过的。别的 App 里一格一页的视图（幻灯片、相册翻页）从事件上认不出，照旧靠停用名单。
  单测 `pagedTargetsGetWholeNotches`、`dockIsPaged`（本机程序坞的路径对得上，只读）。
- **高分辨率滚轮**（issue #103「平滑滚动插件对罗技 MX Master 系列完全无效」，0.11.0 / macOS 27.2.1 报的，2026-12-16；报告人自己查到
  罗技的滚轮事件 isContinuous = 1、scrollPhase = 0）：根因是 `decide` 一进来按「连续的或带阶段的」整个放过（只给妙控鼠标反向），
  高分辨率滚轮自由滚动时发的连续、不带阶段的像素滚动和触控板走了同一条。LaunchNext #282 在 MX Master 3S（蓝牙、没开罗技的软件）上
  实测过：自由滚动发连续、没有阶段的，切回棘轮发一格一格的（行）——所以 0.11.0 上棘轮模式本来就平滑，自由滚动不管。对标的 Mos
  （CC BY-NC 4.0，只看行为）按「有阶段或有滚动次数才是触控板」认，不看连续不连续，所以管得到。**修法按发送设备认**（同妙控鼠标）：
  字段 87 是真的设备、不是 `AppleMultitouchDevice`（触控板、妙控鼠标发滚动的都是它，挂在各自的驱动下，本机 ioreg 核过）的就是
  滚轮鼠标（`ScrollTap.device`，按编号记下只查一次），它发的连续、不带阶段的照一格一格的那套走（反向、修饰键、停用的 App #89、
  一格一页 #72、平滑程度 0）。**合成的事件字段 87 是 0，照旧放过**：别的平滑工具新建了发出来的、
  长截图自己发的、远程桌面转的都不会再平滑一遍；没只按字段猜就是为这个（拷原事件再发的工具带着原设备的编号，认不出，两边都开着
  照旧靠下一条的提醒）；本 App 自己发的（长截图自动滚动发到 HID 层，发出去后会不会被记上设备编号没实测）按发送进程认出来、不问设备。**距离按像素**（`PointDeltaAxis`，App 不平滑时按它滚，
  `NSEvent.scrollingDeltaY`），只乘「滚动距离」、不放大：连续的事件行数是像素 / 10（只建事件实测），按「一格至少一行 × 40 点」算
  一下 3 个像素会变成 40 点；像素里已经带着系统的加速（OpenLogi #1141 实测），不再另加。不到一个像素的那下放过、也不停正在滑的那一段
  （`halts`）。屏幕边上的滚轮（#71）只认一格一格的：自由滚动一下只是一格的几分之一（ponytail：要的话按像素攒够一格再调一档）。
  装着罗技 Options+ 时它自己转发的滚动带手势阶段（OpenLogi #1141 里逆向它的说法），照旧当触控板放过（Options+ 自己也平滑）。
  单测 `hiResWheelIsSmoothedByPixels`、`hiResWheelFromEvent`、`devicesFromRegistry`（本机 IORegistry 只读：触控板 / 妙控鼠标认得对）；
  `record()` 多打印发送设备认成哪种。2026-12-16 用户在场跑了 90 秒 `record()`（只听）：触控板 761 个（含惯性 234 个）、妙控鼠标 72 个，全都认对，没有一个认成滚轮鼠标、没有字段 87 是 0 的；当时没接普通滚轮鼠标，**普通鼠标的字段 87 是不是非 0 还没核**。本机没有罗技鼠标，真机待手测 HANDTEST「高分辨率滚轮」，要报告人装上新版看。
- **别的改滚轮的工具**开着（认得出的几个 bundle id，`ScrollSmoothing.otherTools`）：运行中添加插件时刘海岛橙字说一声，设置页
  「权限」下面橙字；界面上只显示它们自己的名字（读运行中 App 的名字），文案里不写产品名。拍板说的是「插件卡上橙字」，插件页改版
  之后没有卡片了（「全部插件」一行一个、介绍页），改成了添加时刘海岛 + 设置页。
- **偏好**：`smoothScrollStrength` / `Speed` / `ReverseVertical` / `ReverseHorizontal` / `Excluded`；添没添加（`Feature.syncsAddition`：
  一添加就要这台给辅助功能、跟这台接没接鼠标有关）和两个反向（`SettingsSync.localKeys`）不同步，平滑程度、距离、名单跟着同步和导出。
- **插件页改版之后**（0.10.0）：`Shell/Plugin.swift` 里登记（新建的「键盘与鼠标」一组、要「辅助功能」和为什么、介绍页三条、怎么用、后台），
  设置页用统一的 `PluginPermissionSection`（缺授权时排到最上面）和 `PluginAboutSection`。英文照 TRANSLATION.md（功能名 Smooth Scrolling）。
- **拦截**：第三处事件拦截（mac-overlay-panel §11 写了红线，mac-native §3 C 接口名单），照刘海岛 `MediaKeys` 的写法单独一条线程
  （`Thread` + 自己的 run loop、`perform(_:on:)` 停）：会话层（issue #50 起是会话层加了注解的那一点）、头插、会吞事件，只收滚轮（三种鼠标按下在同一条线程上另一个只听的拦截里，见下「点击不等拦截」）；出帧是这条线程 run loop 上的
  `Timer`（间隔 = 最快那块屏的一帧，60–240 Hz），拨下去当场先放一帧。合成事件是像素单位、标成连续的、带记号
  `eventSourceUserData` = 'KTSC'（Dev 版和正式版同一个，两个都开着只平滑一遍）、发到会话层，回到拦截里认出记号放行。被系统停用当场
  重开；醒来、本 App 回到前台、设置窗当 key、系统设置里辅助功能的名单变了（等一秒）时整条重建；没授权不建，授权显示有却建不起来、
  端口自己失效记 `failed`。滑着时鼠标按下、触控板来了都停。`SmoothScroll.apply` 是唯一的
  起停口子（启动时、偏好一变都调），插件移除 = 线程退出、拦截作废。
- **测试**：单测 `SmoothScrollTests`（decide、距离、修饰键和反向、平滑程度 0、τ、就地反向的三个字段和「方向已经翻过」、
  Motion 守恒 / 叠加 / 反向 / dt 夹取、去抖、停用和游戏、别的工具、设置页橙字、读偏好）；实机自检 `liveProbe()`（探针模式：真的滚轮放过，只认带探针记号的合成滚轮，帧也吞掉；量第一帧延迟、
  总距离、主线程卡半秒时还出不出帧、停了线程退没退；2026-11-17 用户点头后在开发机（M3 Air 内建屏 60 Hz、macOS 27）跑过：
  第一帧 8 ms，3 行滑出 120 点、28 帧、约 0.58 秒，主线程卡住的半秒里照样出了 26 帧，停了线程退出、拦截撤掉）；截图自检 `SnapshotProbeTests/smoothScrollSettings()`（图以 smooth- 开头）。
  待手测 HANDTEST「平滑滚动手测」1–21（要接真鼠标）。
- 独立评审（第 1 批，没看过思路的 agent，9 条 + 7 条建议）：修了就地反向反了两遍（写行数时系统重算另外两个，只建事件的小程序
  实测）、启动台一格一页被平滑弄坏、帧丢了字段 137、端口失效卡在「在跑」、⇧ 跟哪个反向、NonCoalesced 位、探针会漏到窗口 / 吞另一个
  Kitty 的帧、测试里的 `SmoothScroll` 带着真监听、滑块没用强调色、页脚说满了；建议里采纳了「平滑程度 0 = 只反向」「触控板一碰就停」
  「授权后自动接上」。没采纳：按光标下的 App 认停用（`eventTargetUnixProcessID` 在会话层有没有值没把握，要实测）、点击不经过这条线程。
- ponytail / 没做的：出帧没跟屏幕刷新对齐（手测看出顿挫再换成挂在滚动线程 run loop 上的 `CADisplayLink`）；按住哪个键临时不平滑
  不能改（固定 ⌥）；没有「只反向、不平滑」的开关；按键映射、罗技专有按键、模拟触控板手势（C1 不做）；停用按前台 App 认。

- **屏幕边上的滚轮**（issue #71，2026-12-05，拍板页 https://claude.ai/artifact/5nWf1kffsgsuqBYDwxiZaW「全部按推荐」）：pengyushuaier 想要
  「鼠标在屏幕边缘上下滚动调音量」。对标：mac 上没有专门做这个的（原来的 Volume Scroll 停了，BetterTouchTool 能用「滚轮 + 指针在
  菜单栏上」自己配，Mos 没有）；Windows 上 Volume² 是任务栏 / 屏幕边缘 + 滚轮（边缘宽度可调、全屏时可停），TbVolScroll 只认任务栏。
  做法：设置 › 平滑滚动「屏幕边上的滚轮」四条边各选关 / 亮度 / 音量（`SmoothScroll.wheelEffects`，默认全关；偏好 `smoothScrollEdgeLeft`…
  留在本机不同步）。指针离某块屏的外沿 2 点以内、外面紧挨着不是别的屏（两块屏相接的那段照常滚）时，一格一格的鼠标滚轮换成一档
  （发系统的亮度 / 音量键，同触控板手势的边缘滑动；刘海岛插件开着「音量和亮度」时岛上显示，没开是系统的提示；亮度只管内建屏），
  往前拨是调高（按手上的方向，不管自然滚动和插件的反向开关）；角上先看离得近的那条边。按着 ⌘ ⌥ ⌃ ⇧、停用的 App（含自带的虚拟机、
  远程桌面、游戏）、启动台 / 截图框选当 key 时、触控板两指、妙控鼠标照常。用的是第三处拦截（`ScrollTap`）：不加第七处，但这一处
  多吞一种（B2，用户同意；平滑程度 0 时边上那一格也吞），规矩见 mac-overlay-panel §11。没做：细调（⌥ 四分之一档）、妙控鼠标、
  边缘宽度设置。Windows 不跟（没有平滑滚动插件）。
- **全局优化第 2 批**（2026-12-17，拍板页 https://claude.ai/artifact/NtvftgBS9sVzBbVpLaFrmj B2–B5、B7、B10「全部按推荐」；对照 Mos 4.4.1
  的源码和 issue 区约 400 条，CC BY-NC 只借思路不拷代码）：
  - **停用按这一格去的 App 判**（B2，推翻上面「停用按前台 App 认」）：滚动线程按目标进程（会话层加了注解的那一点有，#50 起就在读）
    查 `ScrollShared.State.targets`（pid → 停用 / 不停用 / 认不出）；表里没有就投回主线程 `SmoothScroll.resolveTarget`：
    `NSRunningApplication` 认的 bundle id + Info.plist 的分类算好写回（`ScrollSmoothing.targetExclusion`），这一格先照前台。
    **拦截回调里不读盘**（审查：原来第一版在回调里读 Info.plist，App 在睡着的外置盘、受保护的文件夹里时能把全系统的滚轮卡住；
    读不出时还当「没停用」缓存住）。系统认不出是哪个 App 的（没有 bundle id 也没有分类：Wine 包着的游戏、Java 游戏、命令行程序）
    记 unknown、一直照前台判。名单变了整张清、App 退出时去掉它。ponytail：浏览器装成 App 的网页（PWA）窗口属于浏览器主进程，
    把外壳 App 加进停用名单不生效。`ScrollShared.State` 另拆出 `paused`（启动台、截图框选当 key）。#89 的「偶尔失效几秒」就是前台判的。
  - **一帧多久跟屏幕**（B3）：原来只在起线程时算一次；改成每次 `push` 算（接显示器、换前台都会调），醒来后 2、4、8 秒各再 push 一次
    （同类工具 issue 区有人实测醒来先报 60 Hz）。出帧还是运行环的定时器，ponytail 照旧。
  - **通用控制、数位板不当成滚轮**（B4，#103 之后）：`ScrollTap.device(sender:)` 在多点触控之后、滚轮之前看 HID 属性（从这一项往上找
    `Transport` / `VendorID` / `PrimaryUsagePage`）：Transport UniversalControl、厂商号 0xff00（接收端那台「V-UC Automouse」虚拟鼠标，
    同类工具 issue 区的 hidutil 实录）、主用途页 0x0D（数字化仪）→ nil，照旧放过。
  - **iPhone 镜像**（B5）：`com.apple.ScreenContinuity` 进自带的停用名单（只反向）；就地反向时把没公开的字段 175–178（加速过的 X / Y、
    原始的 X / Y，小数）跟着本轴一起反——镜像读的是它们（同类工具实验出来的，单测只锁住读写）。
  - **远程控制被控端注入的滚轮只反向**（B7）：发出这一格的进程（`eventSourceUnixProcessID`）的可执行文件路径里有
    `ScrollSmoothing.remoteControlNames`（系统屏幕共享、TeamViewer、AnyDesk、ToDesk、向日葵、UU 远程、RustDesk、Parsec、Splashtop、
    Chrome 远程桌面）就当停用；按名字认是 ponytail，有人报了再加。
  - B10：单测锁住原来那一格带着别人的记号时帧上照样是我们的。B1（默认手感）、B6（尾插）、B8（访达分栏横向）进 0.12.0（B6、B8 用户 2026-12-17 改成随 0.11.1）。
  真机项在 HANDTEST「平滑滚动按指针下面的 App 停用」。

- **全局优化第 3 批**（2026-12-17，0.11.1（原定 0.12.0，用户 2026-12-17 改成全部并进 0.11.1），拍板页 B6、B8）：会吞事件的那个拦截从头插改成尾插（`ScrollTap.run`），同一点上别的工具
  （BetterTouchTool、Hammerspoon 这类）先看到原来那一格，它们「在菜单栏上拨滚轮调音量」这类设置不再失效；同类工具一直是尾插。
  风险在屏幕边上的滚轮（#71）和罗技 Options+ 一起开时谁先谁后，要真机看。B8（27 上访达分栏视图开着平滑左右滚不动，同类工具 issue）
  开发机只能靠真鼠标试，写进手测；真坏了就让横向只反向、不平滑。B1（默认手感）要先用普通滚轮鼠标跑 `record()` 量，等用户在场。
  真机项在 HANDTEST「平滑滚动尾插、访达分栏」。

- **对标优化**（2026-12-21，用户「平滑滚动页对标 GitHub 高星热门项目全部做一次优化」，`claude/smooth-scroll-opt` 从 claude/v0120 切；
  12-17 那一轮只对照了 Mos，这次补上 Mac Mouse Fix（约 1.1 万星）、LinearMouse（约 7 千）、SmoothScroll 的开源引擎
  smoothscroll-for-websites、Lenis 和几个 Windows 上的小项目，只借思路不拷代码）。几家多数都有、我们没有的，做了五样：
  ① **快速拨时滚得更远**可以关（`Prefs.smoothScrollAccelerates`，默认开 = 原来那样按系统给的加速；关掉一格一行，`ScrollSmoothing.notch`；
  Mac Mouse Fix issue 区呼声最高的就是「让我关掉加速」，LinearMouse 的加速能调到 0）；高分辨率滚轮的像素不管它。
  ② **⌥ / ⌃ 各选原样、滚快 4 倍、滚慢 4 倍**（`ModifierAction`，`Prefs.smoothScrollOptionAction` / `ControlAction`，默认原样 = 原来的行为；
  Mos 的加速键、Mac Mouse Fix 的快速 / 精细、LinearMouse 按修饰键改速）：`Wheel` 里 ⌘、⌃ 拆开认，⌘ 照旧固定交给 App，⇧ 照旧换成左右；
  两个一起按有一个是原样就原样；平滑程度 0 时按着滚快 / 滚慢的照样放大缩小、一帧放完（`Settings.tau` 在 0 时是 0）。
  ③ **左右滚动也平滑**（`Prefs.smoothScrollHorizontal`，默认开；Mos、LinearMouse 都按轴分开）：关着时滚出来只是左右的那一下（横向滚轮、
  ⇧ 换过来的、系统已经换好的）照原样、只反向；上下左右都有的那一下照样平滑。也是 B8（27 上访达分栏左右滚不动）给用户的退路。
  ④ **起步软一点**（B1 不用量真鼠标的那一半）：`Motion` 改成两级低通，第一级照 τ 放、第二级 `easeIn` 12 ms（约一帧半）再发，第一帧
  是原来的一半、两三帧内到最快，滑完九成五多约 12 ms；加起来照样一点不差（同类工具：Mos 的低通、LinearMouse 默认 easeInOut、
  SmoothScroll 的 pulse 缓动都是软起步）。默认每格的距离（我们 40 点、Mac Mouse Fix 约 40–60、Mos 约 90、SmoothScroll 100）仍等真鼠标量。
  ⑤ 平滑程度那一行写出**拨一格约滑几秒**（`Settings.glideSeconds` = 3τ + easeIn；LinearMouse、Mos 的滑块都有数值）。
  查过不做的：每个 App 单独一套参数 / 只对名单里的 App 生效（Mos、LinearMouse 有；12-17 拍板 B9 不做，照旧）；按设备分（LinearMouse，
  我们只区分滚轮鼠标和妙控鼠标）；十几个预设和曲线缩略图（LinearMouse；滑块 + 秒数够用，设置窗正要删演示）；出帧跟屏幕刷新对齐
  （Mos、Mac Mouse Fix 用显示链接 / 对齐刷新相位；我们按最快那块屏的帧间隔、用真实 dt 算，没看到顿挫，ponytail 照旧）；
  照顾系统「减弱动态效果」（Lenis 默认照顾，它是网站强加给访客的；插件是用户自己加的，不照顾）。
  单测 `accelerationCanBeTurnedOff`、`horizontalSmoothingCanBeTurnedOff`、`modifierActions`、`motionStartsSoftly`、`newPreferences`；
  四个新偏好注册了默认值（跟着导出、同步，旧版本透传）、四行进设置搜索（`smoothScroll.acceleration` / `horizontal` / `optionKey` /
  `controlKey`）。真机项在 HANDTEST「平滑滚动对标优化」。

- **对标排查后修的三条**（2026-12-25，0.12.0；用户「平滑滚动也去寻找 github 热门高星项目……对比代码」之后「先改这三条」；对照 Mos、
  Mac Mouse Fix、LinearMouse 的 issue、PR 和源码，只借思路不拷代码）：
  ① **自带的停用名单补四家远程桌面控制端**（`builtInExcluded`：RustDesk、ToDesk、向日葵、UU 远程；RustDesk 在 mac 上每收到一个滚动事件
  就让对面滚一整格，一格变二三十格；「鼠标按键」用同一份名单，在它们里也让出中键、侧键），被控端的 `remoteControlNames` 补 CrossDesk。
  ② **换轴时扔掉另一个轴没滚完的**（`Motion.add`：来的只有一个轴才扔；原来往下拨几格再改拨左右，十几帧里两个方向一起动）。
  ③ **帧上的数**：整数行数攒够 10 个像素才写一行（原来每帧至少 1，一格加起来二十到三十几行；现在和定点那份一样是 4 行），没公开的
  175–178 换成这一帧的像素（原来每帧都带着原滚轮的整整一格、反向也没翻）。
  没做、等定方案或真机看的：每个事件至少算一行的 Java 界面一格滚几十行；滑着时移动鼠标，用帧上坐标的 App（Zed 这类）悬停高亮可能来回跳
  （帧带着拨那一格时的位置，issue #50 的做法）。下拉菜单、iTerm2、别的工具发的滚轮见下一条。
  单测 `motionDropsOtherAxis`、`linesAddUp`、`remoteControlSenders`，`frameFollowsLastWheel`、`excludedApps` 各补几句。真机项在
  HANDTEST「平滑滚动对标排查后修的三条」。

- **对标排查后再修的三处**（2026-12-25，0.12.0，`claude/scroll-fix`；用户看过方案后「先改这三处」）：
  ① **有菜单开着时不平滑**（网页的下拉框、弹出按钮、右键菜单收到几个滚动就走几项，一格拆成几十帧就跳过几十项）：听系统的菜单开合通知
  （`SmoothScroll.menuBegan` / `menuEnded`），反向照旧；合上那一声漏了靠拨滚轮时每秒复查一次（`recheckMenu`）。
  ② **iTerm2 一格滚二三十行**：它默认设置下把 deltaY 往外取整、一帧至少一行（3.7 的源码；普通翻屏和开着鼠标的 vim / tmux 都是），
  加滚动阶段没用。投给它的帧定点那份写成攒够的整行（`wantsWholeLines`），一格 4 行。
  ③ **别的工具替用户发的滚轮整个放过**（截图工具自动滚动、键盘滚动：`scrollSenderNames` 三家，加上用户停用名单里的程序）。
  没走「给所有帧加滚动阶段」：LinearMouse、Mos、Mac Mouse Fix 加了以后都出过边缘回弹、急停的问题。
  实测（同日 27.3，真的滚动线程 + 另一个进程发的合成滚轮，改前 → 改后）：300 项的菜单里拨一格，高亮走 40 项 → 1 项，合上马上又平滑，
  滑着时用程序打开菜单当场停住；iTerm2 3.7.10 默认设置一格翻 20 行 → 4 行，鼠标上报 20 次 → 4 次；名字是截图工具的程序发一格，
  「上下反向」开着也原样到窗口。单测 `senders`、`wholeLinesForTerminals`、`menusPauseSmoothing`。真机项在 HANDTEST「平滑滚动对标排查后再修的三处」。
- **连着快拨越滚越远、⌘ 滚轮平滑缩放**（2026-12-30，0.12.1，`claude/scroll-flick-zoom`；用户看过优缺点对照后「先做这两条」，都是
  Mac Mouse Fix 有、我们没有的）：
  ① **连着快拨**（`ScrollSmoothing.Flicks`）：拨一下、手指抬回来再拨一下，第三下起每下是上一下的 1.5 倍，最多 8 倍；一下至少 3 格、
  每秒 16 格以上才算，两下之间停 0.4 秒、反向、换轴、换地方就从头算。只管一格一格的滚轮，按着 ⌥ / ⌃ 的不加。**不另加开关**，归
  「快速拨时滚得更远」（默认开，所以升级上来就有）：同类工具呼声最高的是「让我关掉加速」，一个开关要全关得掉。
  ② **按住 ⌘ 平滑缩放**（`Prefs.smoothScrollCommandZooms`，默认关 = 照旧交给 App，issue #37 的约定不变）：换成双指捏合事件
  （`ScrollTap.magnify`，没公开的字段，单测 `magnifyEvents` 锁住 AppKit 认得出来），和滚动共用 `Motion`。一格固定约一成，往前拨一律
  放大，不看反向、不乘加速和「滚动距离」。按着 ⌘ 一直算同一次捏合，松开、点鼠标、碰触控板就结束。
  照旧交给 App 的：停用的 App、远程桌面、远程控制注入的、菜单开着、程序坞、Kitty 自己的窗口（钉图 ⌘ 滚轮是透明度）、Firefox 系
  （按着修饰键不认捏合）、按下 ⌘ 之后又按过键的（⌘Tab 切换器）。
  Chromium 系对捏合开头攒不到 1.5 / 0.667 倍的不理（它的源码 `render_widget_host_view_mac.mm`），开头先补一截刚好不到线的；代价是自己
  处理缩放的网页（地图、设计工具）按下 ⌘ 的第一格会多缩放约一半。
  没做：缩放快慢单独一档、按 App 分开设、用 ⌘+ / ⌘- 代替捏合（LinearMouse 那样做在 Final Cut、Word 里出过错）。
  几个数都没拿真鼠标量过。单测 `flicksReachFurther`、`commandZooms`、`pinchTargets`、`zoomFramesMultiplyToOneNotch`。真机项在
  HANDTEST「平滑滚动：连着快拨和 ⌘ 滚轮缩放」。

### WebDAV 同步（issue #18，2026-11-13，0.9.0）

- 外部 issue #18：Mac 和 Windows 不在一个网络里，想不装网盘客户端、直接用 WebDAV（NAS、网盘的 WebDAV）同步。评估时推荐做成插件，
  用户改定「本身就是同步的功能，在这里加个 WebDAV 就行」——直接加进 设置 › 通用「同步」，不做插件；同日要求放进 0.9.0（分支
  `webdav-wip`，从 0.9.0 候选 `claude/release-0-9-0-3adad5` 的 ac910a3d 切出，做完并进候选）。对标：Joplin 内置 WebDAV 等多种同步
  目标、加密是另一个开关；Alfred 只有同步文件夹；Raycast 用自家的云、不同步剪贴板历史。
- **范围：只换传输层**。服务器上那个文件夹和同步文件夹的写法一模一样（NoteSyncFolder），一台连服务器、一台用同步盘指到同一个
  文件夹也合得到一起，格式不升。**不做**：端到端加密（两边一起改格式、密码丢了就打不开，以后单独定）、普通剪贴板历史、两台之间
  实时互传剪贴板、自签证书。**Windows 版这次不动**（要在 windows 分支另做一份，用同一个镜像做法）。
- **做法：镜像**（`Notes/NoteSyncServer.swift`）：数据目录 `sync-server/<UUID>/` 是服务器上那个文件夹在本机的一份，偏好
  `notesSyncFolder` 指着它；一轮 = pull → 照文件夹同步合（NoteSyncDisk 读写镜像：合并、刹车、退回、图片清理一行没改）→ push。
  账（每个文件的 ETag / 改动时间 / 大小 + 镜像里那份的文件号 / 时刻 / 大小）在镜像根上 `.server.json`；镜像就像同步盘在本机的
  那一份：本机写了没传上去的留着下一轮接着传，服务器上变了的才 GET。没拿下来的放旧式 iCloud 占位 `.名字.icloud`（NoteSyncDisk
  当成没下载完）、有没拿下来的那一轮整个当成没读清楚；超上限的放同样大小的空洞文件。只写自己的子文件夹和共用 images/（临时名
  + MOVE、不覆盖）；device.json 最后传；服务器上有、本机图片目录里也有的同名图从本机克隆进镜像。每连一次服务器换一个新的镜像
  目录。不用了的镜像（停止同步、换服务器）在主线程外删（第五轮体检 E14）：停止同步时先取消正在跑的那一轮（只在网络请求上
  停得下来，停下来后看到文件夹换了就收手），等它走完再删；留哪个**删的时候再看**（停止后马上又连上，新镜像不能删）；只删
  `sync-server/` 下名字是 UUID 的子文件夹；上次没删完就退了的，启动时清掉（`NoteSyncer.removeStaleMirrors`，没连服务器时全清）。
- **请求数**：每轮最多 40 个 GET / PUT / DELETE / MKCOL / MOVE（`NoteSyncServer.budget`），列目录每轮 3 + 2 × 电脑数个
  PROPFIND（Depth 1：有的服务只认 1）；连服务器时最快一分钟一轮、电脑多了按台数拉长（`NoteSyncer.serverInterval(devices:)`，2026-12-25：max(1, 台数 × (3 + 2 × 台数) ÷ 15) 分钟，每半小时不超过 450 次）；429 / 503 退避 5、10、20、30 分钟
  （Retry-After 更长按它），这期间的一轮直接停在「请求太多」。坚果云的限额不公开（网上说每半小时 600–1500 次），两台空闲时每半小时
  约 210 次 PROPFIND。
- **认证与密码**：每个请求先带 Basic，Digest 走 URLSession 的认证回调；密码只在钥匙串（`NoteSyncer.passwordKey`），偏好里只有网址和
  用户名（`Prefs.syncServer` / `syncServerUser`，不注册默认值，不跟着导出、不跟着设置同步）。http 地址照连（局域网 NAS），表单上橙字说
  明文。证书照系统的判断（自签的在钥匙串访问里设成始终信任就能连；过期 / 还没生效、加密连接没建成各说各的）。
- **密码不对不硬试**（第五轮体检 E1，2026-11-18）：认证回调**不递第二次同一组**——请求头里带过 Basic 的 401、被拒过的 Digest 都
  cancel，拒的那一下记在回调上，`send` 认成「用户名或密码不对」（不凭「已取消」认）。macOS 27 回环服务器实测：密码不对时一个请求
  Basic 1 次失败登录，只认 Digest / 两种都声明的 Basic 1 次 + Digest 1 次（不答走默认处理的话系统会带着原头再发一遍：2 次、3 次）。
  401 / 403 之后**自动的轮（定时、醒来、打开便签窗口、勾一类）不发请求**，停在「密码不对」/「不让读写」；设置里「立即同步」照发
  一次；同步那一行给「更新密码…」（`SyncPasswordForm`：只换钥匙串里的密码，镜像和账留着，换完接着同步）；钥匙串里没有密码
  （`noPassword`）同样给它。拒过的记号只在内存里：每次重新打开 App 会再试一次。连服务器时「停止同步…」先确认（删钥匙串里的密码
  和本机镜像、服务器上的不动，危险色）；http 连着时服务器名后面一个橙色的「未加密」（前面一个开着的锁）。连接表单测试 / 连接时「取消」和 Esc 能用、
  收起就取消在跑的请求，「连接」看过的那一眼交给 `enable(server:seen:)` 不再列一遍；落盘前看到取消就什么都不记。
- **停了要让人知道**（第五轮体检 U1）：要你处理的（不是那个文件夹、更新版本写的、密码不对 / 不让读写 / 没有密码）马上在刘海岛说
  一次，带「打开同步设置」（设置 › 通用，滚到「同步」那一节）；别的（文件夹不在、还没下载完、连不上、请求太多……）一直停满 30 分钟
  才说（睡着的那段不算：按开机后醒着的时间算，`systemUptime` 睡眠时不走）；一段停着里同一种只说一次（别的那几种合起来算一种）。说过的同时主界面底栏
  「设置」前面一个橙色小圆点（直接读 `NoteSyncer.needsAttention`，主界面开着时也跟着变），好好走完一轮、停在等确认、停止同步就收掉。
  刹车照旧自己上岛。
- **设置**：「同步」没开时「连接服务器…」+「选择文件夹…」，表单 `Settings/SyncServerForm.swift`（地址、文件夹（默认「Kitty Tools
  同步」，服务器上没有就建）、用户名、密码，「测试连接」写一个点开头的小文件再删）；有别的电脑在用先问合不合在一起（同选文件夹）。
  开着时那一行是服务器图标 + 文件夹名（悬停看网址和用户名），状态行另说还有几个没拿下来 / 没传上去，请求太多时「HH:mm 后接着同步」。
  这一节的「Mac」改成「电脑」（Windows 版也指同一个文件夹）。0.9.0 的第三个「新」（点过「连接服务器…」算看过）。
- **测试**：`WebDAVTests`（地址拼法、multistatus 几种写法、HTTP 日期、状态码）、`NoteSyncServerTests`（FakeDAV：URLProtocol 拦请求、
  临时文件夹当服务器真读真写：来回传、和同步文件夹混用、图片、永久删除、没变不 GET、请求数分几轮、退避、断网、密码不对、不往放着
  东西的文件夹里撒、测试连接、停止同步清干净）；真服务器 `TEST_RUNNER_KITTY_WEBDAV="地址|用户名|密码"` 跑 `liveServer()`。
  2026-11-13 本机 Apache 2.4 的 mod_dav（`/usr/sbin/httpd` + 临时配置，`htpasswd` 建账号）过了，访问日志核对过：只 GET 对方变了的、
  空闲一轮两台各 7 个 PROPFIND、图片 PUT 临时名再 MOVE、标记第二次 PUT 回 412。坚果云、群晖、Nextcloud 没实测，待手测 HANDTEST
  「WebDAV 同步」。
- ponytail：请求数按轮限、不按时间窗；服务器不支持 MOVE 时图片直接 PUT 正式名（传一半断了会留半张）；传了临时名后 App 退了，
  临时文件留在 images/；刹车、不是那个文件夹这类停在合之前的一轮不 push（上一轮没送完的等下一轮）。

### 多语言（2026-11-15 立项，随 0.10.0）

- 用户「需要开始支持多语言了，先支持英语」。盘点 + Xcode 27.1 原型后出拍板页 https://claude.ai/artifact/6AKf54goosrR568Gs1smAj ，
  用户「全部按推荐」。盘点：Swift 里 5,218 处中文字面量（去重 3,799 条、约 3.4 万字，201 个文件），不改代码 SwiftUI 字面量能抽出约
  900 条；访达扩展 26 处、权限说明 7 条、更新日志 15 版 335 条；Windows 约 5,000 处。数据和脚本在当时的工作树
  `macos/build/research/i18n/`（不进仓库）。做法、流程、口径、术语表在 `macos/TRANSLATION.md`，红线在 mac-native §2「多语言」。
- **定了的**：D1 String Catalog、中文原文当 key，同字不同义显式 key；D2 跟系统 + 设置 › 通用「语言」，升级上来的保持中文（第一次打开
  带英文的版本、按系统会变英文的定成中文，刘海岛说一声），繁体系统落回简体（Info.plist 列 zh-Hant、不建 lproj），其他语言落到英文；
  D3 英文照 macOS 自带 App 的写法；D4 每批 agent 改写法 + 翻英文，`LocalizationTests` + 中文截图逐像素不变 + 英文截图逐张看 + 最后
  一批的漏网检查 + HANDTEST 英文手测；D5 更新日志中英两份、旧的 15 版补英文，发布说明中文在前英文在后，DMG 背景中英两行；D6 存下来要
  读回来比对的字存原文、显示时翻；D7 搜索中英都认，解析中文输入的这一轮只补英文关键词；D8 在 `i18n-wip` 上分批做、做完一次并进
  macos，英文随 0.10.0；D9 看英文截图修长度，不为英文另做布局；D10 Windows 等 mac 英文版发了再跟（WinUI `.resw`，共用术语表）；
  D11 规则在第 0 批改。刘海岛叫 Notch、插件叫 Plugins；官网 / README 英文版单独一项，收尾后再定。
- **实测**（Xcode 27.1、macOS 27.0.1，别重测）：sync 时目录文件名必须是表名；switch 里返回 `LocalizedStringResource` 的字面量会被抽出；
  显式 key 在中文界面没有 zh-Hans 表时用代码里的默认值；构建不看 knownRegions；Main 里第一次取字之前写 `AppleLanguages` 当次生效；
  **`Locale.current` 跟着界面语言**（定成中文 zh_CN、跟英文系统 en_CN）；开发机系统语言英文在前（en-CN、zh-Hans-CN）——单测宿主
  不钉中文会大面积红。包体积：装好的 App 约多 0.5 MB、下载约多 0.2 MB。
- **批次**：0 基建（xcconfig、两份目录、`sync-strings.sh`、`InterfaceLanguage`、通用页「语言」、升级保持中文、测试钉中文、
  `LocalizationTests`、`TRANSLATION.md`、规则）→ 1 外壳 A（菜单栏、主界面、刘海岛、AppDelegate）→ 2 外壳 B（设置外框、侧栏搜索、
  通用页、功能 / 插件、快捷键页、速查表、引导、关于）→ 3 剪贴板 → 4 翻译 → 5 截图与录制 → 6 启动器 → 7 便签与同步 → 8 插件（提醒、
  状态屏、启动台、程序坞预览、访达右键含扩展）→ 9 收尾（更新日志补英文、发布说明、DMG 背景、漏网检查、`requiresEnglish` 打开、英文全套
  截图、HANDTEST 英文手测，升 0.10.0）。
- **第 9 批的更新日志和发版**（2026-11-16）：`changelog.json` 每版多 `summaryEn`、每条多 `textEn`（一条仍是一行），`scope` 是
  功能名、走目录（`ChangelogTests.everyEntryHasEnglish` 查每版每条有英文、scope 在目录里有英文）；关于页和「已更新到 x」读界面语言那份
  （`AboutTab.localized`，英文缺了退回中文）。`build-dmg.sh` 这一版缺英文（或 scope 没英文）中止，`notes.txt` 中文在前、英文在后，
  各带「安装」（「仍要打开」两份）；「从旧版升级」「感谢」照旧发布时手写。DMG 背景说明中英各一行（`brand-icons.swift`，顺手把
  「隐私与安全」改成系统里的「隐私与安全性」）。

### 插件页改版（2026-11-17）

- 用户「插件越来越多了，插件页要不要优化」。插件 9 个（便签、提醒、状态屏、启动台、程序坞预览、访达右键、保持唤醒、睡眠关蓝牙、
  刘海岛；长按 ⌘ 在另一个会话拍板），原来全挤在 设置 › 通用 ›「功能 ›」推进去之后、核心五个开关下面的大卡里。拍板页
  https://claude.ai/artifact/FddFbxDbUETWmu2x7asZQv （16 项，源文件和截图在共享笔记 `plugins-page-2026-11-17/`），用户「全部按推荐」。
  对标只写在这里：PowerToys / iStat Menus（总表 + 每个模块一页）、系统设置「登录项与扩展」（按类别）、Alfred（缺配置时按钮变橙）。
- 定了的：D0 从 `i18n-wip` 尖切 `plugin-page-wip`，睡眠关蓝牙拣进来；A1 侧栏「插件」组第一行固定一页「全部插件」，下面照旧只列添加了的；
  A2 按用途分组（记录与提醒｜桌面｜睡眠与屏幕，组内按 Feature 的先后；拍板页上的「键盘与鼠标」2026-11-17 平滑滚动先来、建了这一组，长按 ⌘ 那个插件来了也放进去）；A3 一行一个（28 pt 色块、名字、一句话；
  没添加的「添加」、添加了的打勾 + ›）；A4 页里不加搜索框，侧栏搜索搜到没添加的插件落到「全部插件」描出那一行；A5 没添加的点进去是
  介绍页（能做什么、怎么用、要的授权和现状、后台、同步），不放截图；B1 插件的设置照旧各占侧栏一页，页底「关于这个插件」；C1 授权写成
  结构化的几项、现查；C2 加了却缺授权的那一行橙色「要授权」，插件页「权限」组排到最上面；C3 添加时能弹框的当场弹，只能去系统设置的
  跳到它自己的页；D1 通用 › 功能只留核心五个，两页互链，通用页加一行「插件 ›」；D2 脚本命令不合并、只互链；E1 新插件没添加也标「新」，
  添加了算碰过；F1 导入前的「后果」加「会添加的插件」；F2 同步改成插件自己声明（结果不变）；G1 启动器「添加…插件」去介绍页。
- 第 1 批（底子，界面不变）：`Shell/Plugin.swift` 的声明；`Permissions.Kind` 加 `finderExtension` 和 `isGranted`（不弹框，自动化
  等查不了的是 nil、不算缺）；`SettingsSync.localKeys` 读 `syncsAddition`（启动台、程序坞预览、访达右键、睡眠关蓝牙，和原来点名的一样）；
  `WhatsNew.Entry.plugin`（没添加时标、添加着不标，`AppDelegate.applyFeatures` 里添加的那一刻 `touch(plugin:)`；同一版几个新插件算一个）。
  单测 `PluginTests`。
- 第 2 批（全部插件页）：`SettingsPage.plugins`（侧栏插件组第一行，`Settings/PluginsPage.swift`）、介绍页 `PluginIntroPage.swift`、
  授权一行 `PluginPermissionRow.swift`（每种授权的名字、色块也在那里）；`SettingsPage.matching` 没添加的插件对上了算「全部插件」对上
  （原来落到通用页），`hiddenPlugin` 描出那一行；启动器「添加…插件」去介绍页；正看着的插件页被移除时回「全部插件」描出它；
  通用 › 功能 只剩核心五个，底下一行「插件 ›」，通用页「功能 ›」下面加一行「插件 ›」；`PluginCard`、`Feature.pluginFacts` 删掉；
  `WhatsNew` 加 0.10.0 两个新插件（保持唤醒、睡眠关蓝牙）。截图自检 `plugins()`（图以 plugins- 开头：列表、描边、三种介绍页）。
- 第 3 批（各插件页收口）：`Settings/PluginSections.swift`——「权限」组 `PluginPermissionSection`（按声明画，缺授权时排到页面最上面；
  程序坞预览、睡眠关蓝牙换成它，状态屏补上）和页底「关于这个插件」`PluginAboutSection`（后台、同步、移除，替掉 `PluginRemoveSection`）；
  访达右键那一行原来就在第一组第一行、刘海岛的几项挂在各自的开关下面，不动。导入 / 恢复前列出会添加的插件
  （`SettingsArchive.addedPlugins`，要授权的橙字）；脚本命令那一节的说明提一句插件在哪；更新日志 0.10.0 加睡眠关蓝牙、插件页两条。
  待手测 HANDTEST「插件页改版手测」1–14。
- 2026-11-27 产品体检 A4：点「添加」（插件页那一行、介绍页）直接换到它自己的设置页（C3 原来只在缺只能去系统设置打开的授权时才跳，
  `grantsInSettings` 删了）。启动台第一组 =「快捷键」录制框（`HotKeyRow(label:)`，没有默认键）+ 触发角（原来单独一组）+ 按键速查；
  没有刘海屏时刘海岛页最上面一组「快捷键」（打开刘海岛），介绍页、插件页那一行、引导里的一句话、启动器「添加…插件」的副标题、
  刘海岛页页头那一句换一套不说「点刘海」的（`Feature.blurb(notch:)` 这几个，`Island.notchScreen == nil` 时）。不在岛上另说一句。

### 插件侧栏改版（2026-11-23）

- 用户「随着插件越来越多，布局方式是不是需要改变；全部添加会导致左侧菜单很臃肿」。origin/macos 全添加 13 个（键位映射、片段展开新来），
  设置侧栏 22 行 + 3 个小标题，默认 780 × 600 的窗口要滚。拍板页 https://claude.ai/artifact/Rq4GQz9jMdPrVK18HmxLAY （10 项，
  源文件、四种布局的中英屏外截图在共享笔记 `plugins-sidebar-2026-11-23/`），用户「全部按推荐」。推翻的是「插件页改版」B1 的
  「插件的设置各占侧栏一页」。对标只写在这里：系统设置（侧栏放大类；通知、隐私与安全性是总表页，点进去推进、左上角返回）、Safari
  扩展和 Alfred 功能页（页里列表 + 详情）；Raycast 2026-08 的新设置反过来每个扩展侧栏一行（配 ⌘F 和快捷键总表），PowerToys 分组收起后
  有人嫌藏功能（#35769），Obsidian 有人装插件收侧栏。
- 定了的：L1 侧栏里插件只留一行「插件」，点进去是插件页，再点一行换到它的设置页（`navigation.page`，侧栏仍亮「插件」），
  工具栏「‹」、⌘[、主菜单「返回」回插件页；L2 插件少的时候也一样，不按个数切换；L3 插件页里添加了的一节「已添加」在最上面
  （Feature 的先后 = 原来侧栏的先后），没添加的照用途分组（A2）；L4 侧栏和页头都叫「插件」（原「全部插件」），侧栏不写个数；
  N1 菜单、刘海岛、面板「设置…」、启动器的深链照旧直达插件的页（调用一处不改）；N2 设置搜索照旧停在插件的页、「设置项」照旧落到行，
  侧栏亮「插件」；N3 侧栏「插件」那一行汇总各插件页的「新」（`WhatsNew.marksPlugins`），插件页那一行也认它页里的新东西；
  F1 功能五个照旧各占侧栏一行；F2 快捷键不挪；V1 跟键位映射、片段展开同一版。
- 做法：`SettingsPage.groups` 插件那组只剩 `.plugins`、没标题（`SidebarSection` 去掉 `plugins`，偏好里旧的那一项认不出、不管）；
  `SettingsPage.sidebarPage`（插件的页 → `.plugins`）——`sidebar()` 列页、侧栏选中块、「新」都按它；List 的选中照旧是当前页
  （插件的页不在列表里，点「插件」那一行才会换页回去），「插件」那一行这时自己报「已选中」给读屏。`SettingsNavigation.isInPlugin`、
  `canGoBack` / `goBack` 先退推进的子页、再退回插件页。插件页的分节是纯函数 `PluginsPage.groups(added:)`，行尾不再写「已添加」；分节按页面出现时添加着哪些来排，开着这一页时点「添加」那一行留在原处（评审：挪到最上面的话下一行的「添加」滑到鼠标底下）。换页时留不留搜索词按侧栏那一行比（`SettingsPage.keepsQuery`，评审：搜到便签页、点「插件」回插件页时不清搜索词）；停在插件的页上时侧栏表格没有选中行，↑↓ 从头 / 尾走（ponytail）。
  `allCases` 的先后不动（菜单栏、快捷键页、速查表读它）。文案里「设置 › 全部插件」改成「设置 › 插件」，「出现在侧栏」去掉。
  单测 `SettingsListTests`、`PluginTests`；待手测 HANDTEST「插件侧栏改版手测」1–10。

### 睡眠关蓝牙（插件，2026-11-17）

- 有用户问能不能做「MacBook 休眠时自动关蓝牙、唤醒时打开」（放在包里被蓝牙鼠标 / 键盘误触唤醒），参考 Bluesnooze。2026-11-16 评估
  （共享笔记 `bluesnooze-eval-2026-11-16.md`）：脚本命令做不了（没有睡前触发、系统没有开关蓝牙的命令）；用户 11-17 定「都做成插件，
  暂时还是由我们来实现」「对标 Bluesnooze，主要是要对标业界的标准」——「脚本插件」拍板页（给脚本加自动运行）搁置。
- 对标（只看行为，不拷代码）：Bluesnooze 原版（`NSWorkspace` 睡前通知关、醒来通知开，私有 `IOBluetoothPreferenceSetControllerPowerState`；
  每次睡眠都关、醒来一律开、关机也关）；它最常用的 fork stefansundin/bluesnooze（醒来恢复睡前的状态，本来关着的不开）；原版没合的
  PR #61（macOS 26 起要 `NSBluetoothAlwaysUsageDescription`，不然一调就被系统杀掉）、PR #62（接着外接显示器和电源时不关，合盖模式下
  蓝牙键鼠才叫得醒）；Vorssaint 的「睡眠时的蓝牙」（两个开关：睡眠时关闭、唤醒时重新打开——只打开它自己关掉的；用户 11-17 发来截图）；issue #11 #45（只想合盖时关）、#21 #35 #39（记住原来的状态）、#43 #52（醒来后 20–30 秒才回来、偶尔不回来）。
- 做法（`BluetoothSnooze/BluetoothSnooze.swift`）：插件、默认不添加、只在有盖子且私有接口在的 Mac 上出现（`isSupported`）；开关不同步
  （要这台的蓝牙授权，同程序坞预览）。设置页两个开关（跟着导出 / 同步；添加插件就是 Vorssaint 的「睡眠时关闭蓝牙」）：
  「只在合上盖子时关」（`Prefs.bluetoothSnoozeLidOnly`，默认开，关掉 = 每次睡眠都关）、「醒来时重新打开蓝牙」（`bluetoothSnoozeReopen`，
  默认开，关掉 = 醒来后蓝牙一直关着等你自己开）；都是接着外接显示器时不关。关之前先在偏好里记一笔（`bluetoothSnoozeHeld`，这台的状态、不注册默认值），醒来、启动（睡着时闪退、
  没电重启）、移除插件时只打开记了的那一次（开着「醒来时重新打开」时）；关机不管（原版关机也关，下次开机登录界面上蓝牙键盘打不了字）。醒来打开后 5 秒还没开
  再试一次，再 5 秒还没开刘海岛说一声。没有蓝牙授权时一个私有接口都不调；运行中添加时用公开的 `CBCentralManager` 弹授权框。
  不做：Wi‑Fi 一起关（fork 有，默认关）、只断开某几个设备（原版 FAQ 说不做）、菜单栏图标。
- ponytail：开着盖子先睡着、之后才合上的，那一次没有睡前通知，开着「只在合上盖子时关」时不关（要每次都关就关掉它）；睡前用的是 `NSWorkspace`
  的通知，系统不等我们——真机上关不及时再换 IOKit 的 `IORegisterForSystemPower`（能拖住休眠）。
- 验证：单测 `BluetoothSnoozeTests`（什么时候关、偏好认不出、「上次」那一行、登记和 Info.plist）；截图自检
  `SnapshotProbeTests/bluetoothSnoozeSettings()`（图以 bt- 开头）。真的开关蓝牙只在真机：HANDTEST「睡眠关蓝牙手测」，**都还没走**。
- **醒来把睡前连着的设备连回来**（2026-12-17 全局优化 C2）：关蓝牙之前记下连着的设备的地址（`Prefs.bluetoothSnoozeDevices`，这台的状态、
  不注册默认值，先记再关），蓝牙开起来后等 2 秒（键鼠多半自己回来），还没连上的用公开的 `IOBluetoothDevice.openConnection(_:)`（异步那个，
  回调对象 `ConnectWaiter` 无状态、只 yield 结果）一个个连，每个最多等 10 秒，**连不上的不再试第二轮**，最多 8 个；日志只记几个。
  做法对照的是 blueutil（MIT）的 connect，只是调同一个公开接口，代码没拷。原来醒来后的核对从「5 秒后看一眼」改成每半秒看一次（最多 5 秒、
  照旧再试一次）。这是本 App 第一次链接 IOBluetooth（公开的那部分；私有的开关照旧按名字找）。单测 `BluetoothSnoozeTests.reconnectList`；
  真的连只在真机，手测 HANDTEST「全局优化插件手测」第 7–9 条。
  - **评审后（2026-12-18）**：不连回音频设备（设备大类 audio 0x04；`Bluetooth.reconnects`：一开始只认外设 0x05，主会话复查时改了——低功耗的键鼠有的大类报 0，会被漏掉），耳机、音箱这类
    音频设备交给系统自己切——合盖后在手机上用着的耳机醒来不该被 Mac 主动抢回来（插件的初衷之一；设置页组标题的 ⓘ 写着）。回调对象 `ConnectWaiter`
    在回调到来之前由 `ConnectWaiter.alive`（Mutex 里的表）拿着，回调到了自己拿掉，一直不回调 5 分钟后放手（原来只活到我们这边等完，超时后系统再回调会
    落在放掉的对象上）。连回到一半又合盖：记下的 = 此刻连着的 + 还没轮到的（`pending`、纯函数 `toRemember`）。单测 `rememberAndPeripheralsOnly`；
    手测第 7、8、23 条。

### Intel 编译（PR #21，2026-11-16）
- 用户：「#21 也做」，之前已经在本机交叉编过 0.8.1 的 x86_64 包（`build/dsym-0.8.1-x86_64`）发给用户测，没收到反馈。
- 收了 yml2213 的 PR #21：`ARCHS = $(NATIVE_ARCH_ACTUAL)`；macOS 27 才有的接口包 `#if compiler(>=6.4)`（Intel 最高 Xcode 26.x）；
  Swift 6.2.4 在 x86_64 上的推断 / 优化器问题改了几处写法（行为不变）。Xcode 27.1 下 arm64 编译零警告，`ARCHS=x86_64` 交叉编也过
  （原来的 macos 在 27.1 下加 `ARCHS=x86_64` 本来就能编，PR 的代码改动是给 Xcode 26.3 的）。
- 补的：App 内更新按架构挑包（`Updater.archiveSuffix`，Intel 上只认 `_x86_64.zip`；清单只写 arm64 的包，Intel 上认不出就退回 API
  按后缀挑，release 里没有就当没更新；装前用 `Bundle.executableArchitectures` 再核一遍）；`build-dmg.sh` 加 `ARCH`（默认 arm64），
  每个可执行文件 lipo 核对、产物名带架构、只给 arm64 写清单。
- 已经发出去的 0.8.1 x86_64 测试包是旧的更新逻辑：它会下 0.9.0 的 `_arm64.zip` 换上去，换完打不开。拿到测试包的人要手动重装 Intel 包。
- 用户 2026-11-16 定「两个包」，不做通用包（Apple 文档、Sparkle 的惯例是通用包；本机实测通用包的 DMG 约是 arm64 的 1.6 倍，
  0.9.0 的 15 MB 会到约 24 MB）：arm64 照旧是主包和清单，Intel 每版另传 `_x86_64.zip`（和 DMG）到同一个 release，不传就不提示更新。
- ponytail：Intel 只靠交叉编和 PR 作者的 Intel 本机验过，没有 Intel 真机手测；Intel 上 App 内更新走 API（没登录每个 IP 每小时 60 次）。
  要省掉这一点，清单加一个 x86_64 的键（只加新键，老版本不受影响）。

### 截图提示、放大镜开关和钉图选字（2026-11-17）
- 用户转来三条：框选时的快捷键提示能关、放大镜旁的色值能关、钉图上能像 QQ / PixPin 那样直接拖选文字。拍板页
  https://claude.ai/artifact/67856ZhHfWmLgz2hfmanfs （D0 A1–A2 B1–B3 C1–C5），同日用户「全部按推荐」。调研、探针和实测数在
  `macos/build/research/pin-text-2026-11-17/`（README）。在 `i18n-wip` 尖上切的 `shot-pin-wip`（工作树 kitty-tools-macos-shotpin）分三批做；
  同日用户「放到 0.10.0 里面去」：变基到当时的 i18n-wip 尖、补 0.10.0 更新日志（两条），快进进 i18n-wip（没推）。
- 第 1 批（两个开关）：设置 › 截图「工具栏位置」那一节最前面加 **「框选时显示操作提示」**（`Prefs.screenshotShowsHint`，默认开）和
  **「框选时的放大镜」**（`Prefs.screenshotLoupe` / `Prefs.Loupe`：放大镜和色值（默认）/ 只显示放大镜 / 不显示），都注册默认值、跟设置导出走；
  截图、截图翻译 / 识字、录屏的框选同一套，每次框选新建遮罩时读一次（同「保持屏幕原色」，单测和截图自检直接给）。
  提示关掉只关开场那条 3 秒的，被挡下时临时说的一句（`flashHint`）、Tab 换认法时的那一下照出。色值卡和格子本来就是两层：
  不显示色值时 C 不取色、不结束截图（看不见要拷的是什么；同类里有一家明写「放大镜可见时才复制色值」），托盘的吸管照常——
  点了吸管放大镜和色值照常出来，取完回到设置的样子（`SelectionView.showsColorCard`）；按住 ⌘ 的十字准线不再跟着放大镜开关
  （`magnifierMoment`）。录屏本来就没有色值卡，C 只在「放大镜和色值」时照旧取色。
- 第 2 批（钉图选字）：设置 › 截图「钉图上的字可以直接选」（`Prefs.pinSelectsText`，默认开，照用户点名的那家）。用系统的实况文本
  （VisionKit，§2 加了一行）：鼠标第一次停到钉图上（和圆钮出现同一刻，0.3 s）才认字（`PinView.startText`，所有钉图共用一个
  `ImageAnalyzer`，一张只认一次，关钉图取消），认出字才叠一层 `ImageAnalysisOverlayView`（压在圆钮和缩放百分比下面，藏掉系统角上
  的「实况文本」钮）。代理 `shouldBeginAt`：按在字上、没按 ⌥ 才归选字层（顺手 `makeKey`），别的都落回钉图——空白处的拖动、
  双击（关）、滚轮（缩放）选字层本来就不接（探针实测），字上双击是选词、不关钉图；按键一律归钉图（`shouldHandleKeyDownEvent`
  false），右键换成钉图自己的菜单（`updatedMenuFor`：系统那份的拷贝绕过 Paster、动作是私有方法）。命令表加两项（第 0 组，只在
  用得上时出现：`Command.available`）：选中了字时「拷贝」⌘C 拷贝字（交给 `PinBoard.textOutput`，AppDelegate 接 `Paster.write(string:
  record: true)` + 岛「已复制」），整张图那项改叫「拷贝图像」、不带键；认出字后「全选文字」⌘A。Esc 先清选区、再按才关。
  ponytail：语种跟系统首选语言（探针：只给中英会整行丢韩文，不给时粗体中文标题偶尔认成拉丁字母），认错的用 O 识字；
  按住 ⌥ 时字上的光标仍是 I 形（系统选字层管光标）。
- 第 3 批（选中后的菜单）：选中了字时右键第一组是「拷贝 ⌘C / 翻译「…」/ 用 X 搜索 / 查询「…」/ 全选文字 ⌘A」（「…」是选中的字的
  开头 12 个字，同系统菜单；翻译功能关着时没有翻译，启动器关着、没有搜索引擎时没有搜索，查询只在选了一行、40 个字以内时有——
  一大段交给词典会画成伸出钉图的一长行、什么也查不到），读屏的自定义动作同一份。翻译 = `coordinator.translate`
  + 翻译浮窗（同钉图的「翻译」，只是不用再识一遍字），搜索 = 启动器的兜底搜索（`WebSearch.primary`，同启动器的 ⌃↩；空白并成
  一个空格；同启动器在后台打开，打不开时岛说），查询 = 系统词典的小窗（`showDefinition(for:at:)`，挂在右键按下的地方；探针：不激活的钉图当 key 时弹得出来，
  App 不在前台时会不会把它拉到前台没测出来，见 HANDTEST）。三样都只在钉图上选着字时有，不加按键。

### 键位映射（插件，PR #43，2026-11-22）

- 来历：外部 PR #43（作者 Jiao77）：第三方键盘没有 🌐 键，把 F24 映射成 🌐 / Fn。用系统自带的 `UserKeyMapping`（`hidutil` 那一套，
  `IOHIDServiceClientSetProperty`），不装驱动；每把键盘按「厂商:产品:连接方式:序列号」各存一组规则。评估和拍板页
  https://claude.ai/artifact/L36y2Kgb2BuY8pcnc4pBPz ，2026-11-22 用户「全部按推荐」= 收下、缩小范围。
- **不要 Fn 补齐**：作者的 `FnEditingKeys` 在主线程 run loop 上建了会话层的事件拦截（看得见每一次按键）补 Fn + 退格 / 回车 / 方向键，
  是第五处拦截、没拍板，修正提交删掉了。HID 那边补不了：`FnKeyboardUsageMap` / `FnFunctionUsageMap` 只在系统给苹果键盘建服务时读一次，
  运行时设不进去（IOHIDFamily 源码 `IOHIDKeyboardFilter.mm`）。所以第三方键盘映射成 🌐 后单按能用，Fn + 退格这类没有；真要做另议拦截。
- **不轮询**：作者每 2 秒重建一次 HID 客户端列全部服务；改成 IOKit 的 `IOHIDEventService` 出现 / 消失通知（主线程 run loop，0.5 s、2 s 各核一次）
  + 醒来 + 设置页打开时核一遍。别的工具运行中把 `UserKeyMapping` 清掉，要到下一次这几件事之一才补回。
- **服务句柄要连着建它的 HID 客户端一起拿着**（PR #46，2026-11-23）：`IOHIDServiceClient` 只记着客户端的裸指针、不持有它，客户端放掉以后
  再读写属性是野指针（本机只读探针复现：段错误）。所以 `HIDKeyMapping.Service` 自己存一份客户端，调用方不用另外延长它的生命周期。
- **只撤自己写的**：系统里别的来源写的条目原样留着；和规则一模一样的已有条目算自己的（闪退、被强退后重开，上一次写的留在系统里，
  不认的话移除插件撤不掉、改规则报「已有其他映射」）。ponytail：别的工具恰好写了同一条时会连它一起撤。映射只活到键盘断开或重启，
  App 没跑的时候不生效。
- 规则 `Prefs.keyRemappingRules` **不注册默认值**：不导出、不导入、不同步（别人给的文件不该能改你的键；键盘也跟着这台 Mac）。插件添加状态不同步（`syncsAddition`）。
- 授权：映射功能键、🌐 不要授权；macOS 14.2 起改字母、数字这类要「输入监听」，系统不收时页面上说并给按钮（`CGPreflightListenEventAccess`，不弹框）。
- **演示**（2026-12-09，用户手测 0.11.0「键位映射不是做了动画演示吗」；「更多演示」拍板页 N6 原定「以后再说」，照它的小样补上）：页头下面钉一块
  同样的舞台（`Settings/KeyRemappingDemo.swift`，共用 `DemoStage` / `DemoFocus` / `DemoKey`）：左边「源键 → 目标键」两个键帽，源键按下去、目标键亮；
  右边小屏幕上出 Mac 收到的那个键——亮度 ± / 音量 ± 出亮度音量条涨或跌一格，别的键在屏幕下沿出一个按键胶囊。跟着这一页选的键盘：有规则一条条演
  （「按 X → 当成 Y」），没选键盘、没有规则时演摆出来的例子 Caps Lock → Esc（灰字「· 还没设」），选好还没添加的那一对也照它演、灰字；打开页、换键盘
  演一遍，停在一条规则上一直演，添加 / 更新了演那一对；只在设置窗在前面时演，减弱动态效果只摆静止帧，读屏跳过舞台、源键 / 目标键选单带提示。
  舞台只摆样子，不调 `HIDKeyMapping`。手测 HANDTEST「键位映射的演示」。
- 没做：自家的功能图标（先用 SF 符号 `keyboard`）；真机映射没测（会改评审那台 Mac 的键位），手测 HANDTEST「键位映射」。
- **目标键加「系统功能」一组**（2026-12-17 全局优化 C3）：调度中心 `0xFF01_0000_0010`、聚焦 `0xC_0000_0221`、听写 `0xC_0000_00CF`、
  勿扰模式 `0x1_0000_009B`（`HIDKey.system`，只在目标键的选单里）。依据：本机内建键盘的 `FnFunctionUsageMap`（`ioreg -l`）就是 F3–F6 → 这四个，
  而它和 `UserKeyMapping` 在 IOHIDFamily 开源的 `IOHIDKeyboardFilter::remapKey` 里是同一条改写，所以映射成它们 Mac 收到的和按 Apple 键盘的那个键
  一样；Karabiner（Unlicense）的按键表里也是这四个，对照过、没拷。启动台（`0xFF01_0000_0004`）不加：新键盘那一格已经是聚焦，26 起系统也没有启动台。
  真机没映射过（会改评审那台的键位）：手测 HANDTEST「全局优化插件手测」第 10–11 条。单测 `KeyRemappingTests.systemTargetsMatchAppleFunctionRow`。

### 触控板手势（插件，issue #59，2026-11-28）

- 来历：issue #59 提到触控板手势（作者 Jiao77 的 Trackpad Edges：边缘滑动、角落、多指轻点 / 长按 / 双击）。拍板页
  https://claude.ai/artifact/YZGddAG3tNeKwEHBQwaLhg ，用户「全部按推荐」，这里只记手势插件这一块；三批：第 1 批触控板触点挪到
  `Shell/Touchpad`、几个识别器共用一路（58f0949c），第 2 批插件本身，第 3 批手测。
- 范围：三指 / 四指 / 五指 × 轻点 / 双击 / 长按九种，加上四个角 × 轻点 / 双击八种（下面「角落」），各绑一个 Kitty 的动作；
  2026-11-30 起另有四条边的滑动（下面「边缘滑动」）和他的那几样目标、只在某个 App 里做（下面「E3」）。不做：角落的长按、
  角落拦物理点按（角落照旧让给系统的点按）、按 App 各绑各的（一种手势只能限定一个 App，同他的）、网址协议。
- B1 阈值照 Trackpad Edges：轻点 = 第一根手指落下后 0.34 s 内全抬起来；双击 = 同样手指数的第二下在 0.29 s 内；长按 = 按着 0.55 s；
  任何一根手指离起点横向超过 0.035、纵向超过 0.05（归一化坐标）就不算轻点和长按。某种手指数绑了轻点、没绑双击时抬起来当场做，
  不等 0.29 s。识别（`TrackpadGestures/FingerGesture.swift`）是他 `Gesture.swift` / `TapSequence` 多指那部分的改写（MIT，Copyright 2026
  Jiao77）：阈值和判断的先后照他的，长按改成看帧的时间（手指停着帧照样来）、双击不按前台 App 分开；他的自检搬进了单测。
  许可全文随包（`Resources/trackpad-gestures-LICENSE.txt`），关于页、README 的致谢各一行。
- B4 能绑的：快捷键页的全局动作（`HotKeyAction`，只列开着的功能）+ 启动器命令（「命令和别名」里此刻能做事的，`LauncherModel.canRun`，
  按下去走 `runHotKey`，同命令的快捷键）。~~不做「给前台 App 发一个按键」~~（2026-11-30 E3 加了，见下）。绑着的东西用不了了
  （功能关了、脚本没了）照样存着、不响应，菜单最上面写「现在用不了」。
- B5 添加插件时四指轻点已经是剪贴板历史：就是偏好 `Prefs.trackpadGestureBindings` 注册的默认值（一行一种「4.tap=action:clipboard」，
  命令写 `command:<编号>`；认不出的行原样留着）。绑定跟着导出、同步走；插件添加没添加只在这台（`syncsAddition`，跟这台有没有触控板、
  系统的三指手势有关）。
- B6 只读系统的触控板设置（`com.apple.AppleMultitouchTrackpad`、`com.apple.driver.AppleBluetoothMultitouch.trackpad` 两个域，有一个开着就算）：
  `TrackpadThreeFingerTapGesture == 2`（三指轻点查询）时三指轻点那一行橙字 +「打开触控板设置」；开着 `TrackpadThreeFingerDrag` 时
  三指三行都橙字。照样能选，系统也会响应。
- B7 按 App 停用跟着快捷键页「在这些 App 里停用」（`HotKeyBlock.rule`）：动作看那一条停没停它，启动器命令只跟「全部」；状态屏开着、
  正在录快捷键时不做（`AppDelegate.performGesture`）。
- 运行：插件添加着、至少有一种绑了此刻用得上的东西才订 `Touchpad`（key `trackpadGestures`），不然退订；框架线程上只在认出一下、
  这种手指数要听时才派回主线程（G1：闭包在 nonisolated 的静态函数里建）；醒来、插拔重新枚举后换新的识别器。macOS 15 上也能用。
- 没做：真机没试（三指查询 / 拖移开着时到底两边怎么响应、妙控板、长按时帧是不是真一直来），手测在第 3 批。
- 真机探针（2026-11-28，开发机 MacBook 内置触控板，`TrackpadGesturesLiveTests`）：三 / 四 / 五指的轻点、双击、长按都认对；四指捏合、
  三指横扫一次都没被认成轻点。**两手掌搭在触控板边上打字被认成了一次四指长按** → 最近 1 秒按过键就不认长按
  （`TrackpadGestures.isTyping`；只挡长按：复制完马上四指轻点开剪贴板是常见用法）。第七轮体检 E9（2026-12-07）：打字时手掌搭在边上、
  角上还会开出边缘滑动（钉住指针，外接鼠标也动不了）和角落轻点 → 一根手指落下时最近 1 秒按过键、或者鼠标键按着，这一下不开角落、
  不开滑动；认出滑动的那一刻鼠标键按着（按下去拖着沿边走）候选作废（`FingerGesture.update` 的 `busy`，识别器在框架线程上只在这两个
  时刻问 `TrackpadGestures.systemBusy`：CGEventSource 的按键 / 按钮状态，不碰 AppKit）。多指轻点照旧不挡。系统记的「上一次按下」
  也算本 App 自己发的键：自家发键的地方（手势绑的键、快进快退的 ← / →、粘贴的 ⌘V、片段的 ⌫、划词的 ⌘C、访达的 ⌘C / ⌘V）发之前记进
  `OwnKeys`（`Shell/Paster.swift`，Mutex），最后一次按下和它差不到 50 ms 的不算打字（评审：不然快进快退 1 秒内再划一下不开、角落
  连点第二下被吞）。另见：有人把「长按」理解成按下去，三指真按下去时
  系统照样点一下指针下面的东西（压力 1.0），我们不拦点按。角落（B2）的数：最角上（x、y 都在 1% 以内）的单指轻点 0.1–0.44 s，这台开着
  「轻点来点按」却没看到系统发出点按；真按下去的点按压力 1.0、能和轻点分开。只录到一次真按下去；角落后来直接加了（下面「角落」），轻点的时限照旧 0.34 s（探针里慢的那几下 0.44 s 不算）。
- 测试宿主里等的时候别用 `Task.sleep`：主线程不处理窗口服务器的事件，全局鼠标监听收不到、MultitouchSupport 的帧也一帧都没有
  （第一次实录 0 帧）；探针自己转 `NSApp.nextEvent` 才收得到。
- **角落**（2026-11-28，用户「直接加进来」；issue 里的例子就是「左下角双击开始区域截图」）：一根手指在触控板的某个角轻点、双击，
  四个角 × 两种八格，设置页第四组「角落」（排在五指后面，左上、右上、左下、右下），默认都没设；偏好里写「bottomLeft.doubleTap=…」
  （角名是 `FingerGesture.Corner` 的原始值，别改），手指那九种的写法和默认值不变。认法照他的 `Contact.corner` / `Gesture.update`：
  落点两个方向都在边上 9% 以内（y = 1 是上沿，探针里左下角的轻点在 x≈0.004 y≈0.008），一共只碰过一根手指、那根手指一直没出那个角、
  没挪过 slop（0.035 / 0.05），0.34 s 内抬起来；双击、「只绑了轻点就当场做」同手指（`TapDispatch` 按设备 + 角分开）。**角落不认长按**：
  拇指搭在角上一会儿就算了。
- **角落的一下让给系统的点按**：开着「轻点来点按」时系统可能把角上的轻点当成一次点按，拇指在下面两个角快快按下去一下也像轻点；
  那次点按我们吞不掉——要吞就得第六处事件拦截 + 辅助功能授权，拍板时都否了——所以**这一下不做**，只让系统的点按生效。绑了角落时
  挂鼠标按下（左 / 右 / 其他键）的全局 + 本地监听（不要授权，只记 `event.timestamp`，本地的原样放过；没绑角落、插件移除就摘掉）；
  主线程在 t 收到角落的一下后等 0.15 s，`[t − 0.5, t + 0.15]` 里有鼠标按下就扔掉（`ClickYield.coincides`；前 0.5 s 盖住真按下去的
  那一下——按下在抬起之前，后 0.15 s 等「轻点来点按」那次点按送到），这个角在等的第一下一起作废（双击里有一下是点按就都不算），
  没有才照手指的轻点走（两下都晚 0.15 s，双击的间隔不变）。`NSEvent.timestamp` 和 `systemUptime` 是同一个钟；MultitouchSupport 的帧时间
  是另一个钟，不拿来比。代价：在角上轻点前后半秒里点过鼠标的那一下也不做。手测「触控板手势」15–20。
- **角落的真机探针（2026-11-28 第三次，开着「轻点来点按」）**：最角上（离上沿不到 1%）的轻点系统不当点按，手势认得出；离边 1–2% 的
  轻点（左下、右下、右上）系统都发了点按、有的还是双击，手势让开（`ClickYield` 照设计扔掉了那一下）。**「轻点来点按」造出来的点按压力
  也是 1.0**，和真按下去分不开——第二次探针以为压力能分，错了，让给点按只能看时刻。所以开着轻点来点按时只有点在最边上才认得出：
  设置页「角落」那组最上面一行橙字说这件事、带「打开触控板设置」（`TrackpadSystemConflicts.tapToClick`，读两个触控板域的 `Clicking`）。
  另一处：快快点两下时，前一根还在「正在离开」、后一根已经碰上，中间没有一帧是空的，原来被认成一下 0.35 s 的按着、双击认不出；
  改成单指时换了一根手指就算前一下抬起来了（`FingerGesture.update` 开头），上游 Trackpad Edges 也有这个问题。
- **E3：他的那几样目标和只在某个 App 里**（2026-11-30，用户「按照提供的 App 来，他有的功能都放进来」，照他的 `PressEffect` /
  `PressBinding` / `AppScope`）：
  - 弹出菜单里 Kitty 的动作后面一节「系统」：「发送快捷键」（他的 shortcut；选了以后菜单左边一个录制框——`HotKeyRecorder` 的
    `KeyTarget.gesture`，录什么键都行、不注册、不查重，录的时候全局热键照样停着；偏好写 `keys:<键码>.<Carbon 修饰键位>`，没录的是
    `keys:`，没录时不听不做）、静音 / 取消静音（媒体键 7，刘海岛插件开着「音量和亮度」时 MediaKeys 接住）、系统截图：选区 / 整个
    屏幕、截图和录屏选项（发 ⇧⌘4 / ⇧⌘3 / ⇧⌘5）、切换全屏（⌃⌘F）、调度中心（他发 ⌃↑；我们打开 /System/Applications/Mission
    Control.app，系统设置里改过、关了这个键照样能开）；偏好写 `system:<原始值>`（`TrackpadSystemAction`，原始值别改）。发的按键照他的
    `sendKey`：按下 + 抬起、带修饰键、发到 HID 层（`TrackpadGestures.send`），方向键另带小键盘、Fn 两位（真键盘就带，不带系统的 ⌃↑ 这类认
    不出；F 键、Home 这些没补，ponytail）。系统设置里改过截图快捷键的，发的还是默认的（同他的）。
  - 发按键的要「辅助功能」：插件的授权声明还是那一条（option `Prefs.trackpadEdge`，`PluginPermission.isOn` 认成「有边设了动作，或者有手势
    发快捷键、系统动作」）。按 App 停用：快捷键、系统动作同命令，只跟「全部」。
  - **只在某个 App 里做**（他的 AppScope：一种手势一个 App，不是按 App 各绑各的）：设了东西的行在弹出菜单左边多一个小菜单（图标是
    限定的那个 App，没限定是空的 App 轮廓）：所有 App / 正在运行的 App / 选择 App…；限定了的行名字下面写「只在「X」里」。偏好写在
    目标前面 `app:<bundle id>;`（bundle id 只认字母数字点连字符，坏的整行当认不出的留着）；清掉目标连 App 一起清。主线程上
    `TrackpadGestureBindings.applies(_:front:)` 看前台：不是那个 App 时这一种当没设——轻点 / 双击怎么分也看它（双击只在别的 App 里
    设了时这里的轻点不等），他也是这样。
  - **三到五指按下去的点按算轻点**（他的 capturedClick / consumePress；扩大第六处拦截，用户 2026-11-30「吞掉，算轻点」）：原来真按下去时系统照样点一下指针下面的东西、手势也算一下；
    现在第六处拦截（`EdgePointer`）在有手指数绑了轻点或双击、有辅助功能授权时另收左右键：鼠标按下的那一刻，哪个触控板上正按着
    三到五根没挪过的手指（长按的候选）、这种手指数的轻点或双击在前台这个 App 里做，识别器就把那一下记成用掉了
    （`FingerGesture.consumePress`：抬手不再算轻点、按久了不再算长按），这次点按的按下、拖动、抬起都吞掉，抬起时交一次轻点
    （`GestureTracker.deliverTap`，主线程照样分轻点 / 双击）。手指不离开连按两下，两下都认领（评审：第二下漏出去会带着连击数 2，在
    访达里就是双击打开；`FingerGesture.pressCandidate`）；按下去以后手指挪过（按着拖）的，抬起照样吞、不交轻点。不认领的照常。角落不认领（照旧让给点按，上面「角落」）；系统的三指
    拖移开着时三指不认领（三指一放上去系统就发按下、拖动，认领了三指拖移就整个没了；开关只在 apply 时读，ponytail）。
    **收鼠标键的拦截平时关着**（2026-12-13，用户「按推荐改」：原来左右键和指针移动收在一个一直开着、会吞事件的拦截里，默认的
    四指轻点就让全系统每一下点击、拖动都等这条线程回话，和 §11「会吞事件的拦截都不收鼠标按下 / 抬起」对不上）：同一条线程上拆成
    两个，指针移动那个照旧；左右键那个建好就关上，识别器每帧看有没有能认领的手指搭着（三到五根、没挪过、要接、App 对得上）才打开，
    吞着一次点按时开到它的抬起（`PointerPinShared.settleClicks`）。没被认领的手指搭到 0.55 s 就算长按，所以每次最多开约半秒。
    代价：要先看到那一帧、打开拦截，按下才吞得到；赶不上的那一下照常点按、抬手也算轻点。实机只读核对 `EdgePointerLiveTests`。
    没有辅助功能授权时不接（不为它要授权：默认的四指轻点不该一添加就要授权），按下去照旧两边都响应。
- **边缘滑动**（2026-11-30，issue #59 后续，用户：「按照提供的 App 来，他有的功能都放进来」；E1 = 识别 + 钉指针 + 亮度 / 音量，
  E2 = 切换 App、快进快退）：
  - 四条边（左边 / 右边 / 上边 / 下边）各选一种：关 / 亮度 / 音量 / 切换 App / 快进快退（方向键）。
    **添加插件后四条边都是「关」**（偏好 `trackpadEdgeLeft` 这四个注册的默认值是 off）。设置页第五组「边缘滑动」（排在角落后面）
    四行选单；每步距离、触感、细调一年改一次，收进页底「高级…」（按这三样各一组、每组四条边各一行，那条边关着时变灰），另一组
    「切换 App 一排几个」（他的切换栏宽度，默认 9、能调 1–20，不是切换 App 的边变灰）。
  - 认法照 Trackpad Edges 的 `Edge` / `Gesture.update`（阈值和先后不改，他的边缘自检搬进了 `TrackpadEdgeTests`）：一根手指刚落下就在
    某条边上（离边 6.5% 以内、不在 9% 的角上——角先认）、这条边设了动作，就开一段候选；顺着边挪够 min(0.022, 每步距离) 且顺着的
    比横着的多才认成滑动（从此这一下不算轻点、角落）；认出来之前横着挪过 0.038 且比顺着的多就作废（当普通挪指针）；认出来后
    每走满一步距离交一次「走了几步」（往上、往右是加），离开这条边（离边超过 14%）、落下第二根手指 = 停、不算数，抬起来 = 停。
    每步距离默认 5.5%（他的亮度、音量默认 0.055；按这条边的长度），能调 1%–20%（他的 0.01…0.2，读到超出的夹进去）。
  - **滑着时指针钉在原处**（用户拍板）：全仓库第六处事件拦截 `TrackpadGestures/EdgePointer.swift`（mac-overlay-panel §11），只收
    「指针移动」、只在钉着时吞，单独的线程（`Thread` + `perform(_:on:)`）。识别器在框架线程上每帧把这个设备的滑动走到哪了交给
    `PointerPinShared`（Mutex）：落在边上时记下指针在哪，认出滑动那一帧 `CGWarpMouseCursorPosition` 挪回去，之后每次指针移动都吞掉、
    再挪回去；停了松开，0.35 秒没收到那个触控板的帧也松开（他的做法：触控板断开时可能收不到抬手那一帧）；拦截被系统停一下就
    松开、当成关着，下一帧还在滑再钉上、打开。至少一条边设了动作、有辅助功能授权才建，不然撤掉；回到前台、醒来、辅助功能名单变了时整条重建。
    **2026-12-29 没在滑也占半个核**（0.12.1，收 https://github.com/YyAdnBug/kitty-tools/pull/124 ，作者 Pinocchiocc 在 15.7 上定位）：12-25 改成平时关着时，
    收到「被停用」的通知会顺手再关一次，而关一个已经关着的拦截系统又来一条通知，停不下来——0.12.0 上只要有一条边设了动作，从启动起就占着。
    本机 27.3 把那两个类原样抽出来、只对着自己进程跑：原来 3 秒 5.5 万条通知、52.6% CPU，改后 0 条、0%。合进来以后另改一处：PR 里通知晚到、
    这中间又打开过时会补关一次、打断正在滑的这一段，改成只认系统停的，自己关上来的通知一概不管（规矩在 mac-overlay-panel §11）。
  - 发键照他的 `sendMediaKey`：亮度 ± = NX 键 2 / 3、音量 ± = 0 / 1，系统定义事件按下 + 抬起发到 HID 层，系统照真按了一下那样调、出
    自己的提示；**刘海岛插件开着「音量和亮度」时 MediaKeys 在会话层接住这一条、吞掉、自己调一格、画在岛上，一下只调一次**（它的
    实机自检发的就是同样一条；单测 `mediaKeysTakeOurKeysExactlyOnce` 核对认得出、按下 / 抬起成对）。**细调**（默认关）加 ⇧⌥：系统
    走四分之一格；MediaKeys 见到 ⇧ ⌥ 交回系统，所以细调的那一格是系统的提示（也只调一次）。发键在主线程（识别器每走满一步才派
    一次回来，不是每帧）；状态屏开着、锁屏时不发（`allowsEdges`）。发键、钉指针都要辅助功能：没有授权时边缘不开滑动（照旧挪指针），
    设置页那组里橙字 +「去授权」；插件的授权声明 `option: Prefs.trackpadEdge`（不是一个开关：`PluginPermission.isOn` 认成「四条边里
    有一条设了动作」）。授权有、拦截却建不起来时另一句橙字。
  - 触感照他的 `HapticCadence`（照搬）：关 / 轻柔（每步一下 `.alignment`）/ 层次（默认，每四步重一下 `.levelChange`）/ 强劲（每步都用
    触控板自己的执行器打波形 6——**私有接口** MultitouchSupport 的 `MTDeviceGetDeviceID` / `MTActuatorCreateFromDeviceID` /
    `MTActuatorOpen` / `MTActuatorClose` / `MTActuatorActuate`，用户 2026-11-30 同意用；`dlsym` 取，第一次要打时才给那个设备开执行器，
    停设备、重新枚举时关；取不到、设备不认、打失败退回系统的 `.levelChange`，`Touchpad.actuate`）。两下至少隔 35 ms（强劲 54 ms），
    派回主线程已经晚过 55 ms 的那一步不打（照他的）。
  - **切换 App**（E2，`TrackpadGestures/AppSwitcher.swift`，照他的 `AppSwitcher`）：顺着这条边滑，在正在跑的普通 App
    （activationPolicy .regular）里挪选中，每步默认 12%（他的 0.12），走过头从另一头接上；先后按最近用过的（有边设了切换 App、快进快退
    时听 NSWorkspace 的激活通知记，开一轮时前台先记一次，没记过的按名字排后面）。第一步弹出面板（`OverlayPanel`，Panel 皮肤、
    不拿键盘、不接鼠标，居中在指针所在的屏）：一排图标 + 选中那个的名字，选中是一块中性高亮、滑过去（snap）；App 多了只摆选中的
    那一段，屏幕摆不下时按屏宽少摆（他的 fittingSlots）。**抬起来才换过去**（`NSRunningApplication.activate`，隐藏着的先取消隐藏；
    选中的还是原来那个不换），滑出边、落下第二根手指、点了别处收起都不换。每一步都重重打一下触感（他的 emphasis）。不到两个 App 不开。
  - **快进快退**（E2）：一步一个 ← / →（键码 123 / 124，不带修饰键，他的 `sendKey`）发到 HID 层、落到前台 App；往上、往右是快进。
    每步默认 2%（他没有：他的下边默认是视频预览 0.017）。**只在前台是浏览器、视频播放器时开**（`EdgeEffect.seekApps`：启动器认的
    那些浏览器 `Browsers.all` + 另几个浏览器 + QuickTime、TV、VLC、IINA、mpv、Infuse、Movist；写死的名单，ponytail）：识别器
    （`GestureTracker`）记着前台（主线程在激活通知里写进去），前台不在名单里时这条边不开滑动、照常挪指针；开了以后前台换了 App
    这一段就停、不算数（`FingerGesture.update(allowed:)`，他的 permitsSlide / slideTargets），主线程发键前再看一眼。
  - 偏好：每条边五个键 `trackpadEdge<边>`（做什么）、`…Step`（0 = 跟着动作的默认）、`…Haptics`、`…Fine`、`…Slots`（切换 App
    一排几个），都注册默认值、跟着导出；
    「做什么」那四个留在本机不同步（`SettingsSync.localKeys`：要这台的辅助功能授权、跟这台有没有触控板有关，同平滑滚动的反向），
    每步、触感、细调照常同步；认不出的值（更新版本加的动作、触感）当默认，存着的不动。
  - 不做：他的「实时视频预览」（要装他的浏览器扩展，用户定）——下边改成快进快退。按 App 停用不管边缘滑动（亮度、音量是
    系统级的）。没做的：锁屏时滑边缘照样钉住指针（发键挡住了，ponytail）；真机没试，手测「触控板手势」21–43，探针
    `TrackpadGesturesLiveTests` 加了四条边（只记、不发键、不弹切换面板、不钉指针；下边照规矩只在浏览器、播放器在前台时开）。
- **演示**（2026-12-09，用户「触控板辅助插件非常需要动画效果做展示演示」；拍板页 https://claude.ai/artifact/XLCHCdxqGgpdwTLaQzbaGZ
  「全部按推荐」，分支 `claude/gesture-demo-6928ea`）：系统设置 › 触控板用一支视频、停在哪一行播哪一段；我们不放视频，用 SwiftUI 画同样的
  左右两半——页头下面钉一块 120 高的舞台（`Settings/TrackpadGesturesDemo.swift`），左边缩小的触控板 + 手指圆点演怎么做，下面一行
  「四指轻点 → 剪贴板历史」，右边一小块屏幕演会做什么。打开这一页先自动演一轮（四指轻点、三指双击、五指长按、左上角轻点、左边滑动），
  演完停在四指轻点、右下角「演示一遍」；停在哪一行演哪一行，改了演一遍。时长照识别用的同一组数（轻点 0.15 s、双击隔 0.17 s、长按的环
  走满 0.55 s = `FingerGesture.holdDuration`、角落和边缘先亮出认得到的那一块）；手指中性灰，起作用的那一下用强调色。结果按种类画
  （功能 / 命令一块小面板、快捷键键帽、系统动作、边缘四种），没设的屏幕不动；有辅助功能授权时多指轻点那几行停着时一轮轻点、一轮「按下去」
  （ClickCapture），限定了 App 的行窗口上画那个 App 的图标、字后面写「只在「X」里」，切换 App 抬手那一下选中的窗口跳到前面。
  介绍页放同一块、照一组例子一直轮着演；每行选单带读屏提示说
  怎么做；减弱动态效果时每种一张静止图。同一套部件（`Settings/DemoStage.swift`：外框、触控板、手指、小屏幕、亮度条、`DemoFocus`）
  另用在启动台页头下面（`LaunchpadDemo`：捏合、屏幕角）；「更多演示」拍板页 https://claude.ai/artifact/GRNL5yZVeeSVgzHZDJZ36R「全部按推荐」
  又接了平滑滚动页头下面（`SmoothScrollDemo`：一格一跳 vs 平滑，屏幕边拨滚轮也挪到这块上）、App 快捷键页头下面（`AppShortcutsDemo`）、
  片段「关键词」那一组最上面（`SnippetExpandDemo`，例子是摆出来的）。拍板页另列了以后
  也值得演示的：刘海岛两指下滑（等设置焕新合进来再加到刘海岛页那块舞台）、便签拖出来浮着（作为设置焕新那块便签预览的一幕，交给那边）、
  键位映射（以后再说；2026-12-09 用户手测时问起，照小样补上了，见 §10「键位映射」演示）。手测「触控板手势的演示」1–16 和
  「启动台和屏幕边滚轮的演示」1–8、「平滑滚动、App 快捷键、片段的演示」1–7。
- **照别家的坑查一遍（2026-12-17 全局优化 C7 ②，没问题、没改代码）**：MiddleClick 的「醒来后失效、跑久了滚动发涩」——① 醒来：`Touchpad` 听醒来和
  AppleMultitouchDevice 的插拔、0.3 s 后整套重新枚举注册，起来的设备比之前少再 2 s 补一次；`TrackpadGestures.refresh` 醒来时把钉指针 / 接点按的两处
  拦截整条重建；拦截被系统停掉（超时、用户输入）当场重新打开。② 发涩：两处拦截都不收滚轮（钉指针的只收「指针移动」、只在钉着时吞；接点按的平时关着），
  在单独的线程上，回调里只读写 Mutex 里的几个值、钉的时候调一次 CGWarpMouseCursorPosition，不碰主线程；触点回调只拷一帧、交给识别器，换设备时识别器整份
  换掉（按设备编号存的状态不会越攒越多）。所以滚动不经过这个插件的任何一处。

### App 快捷键（插件，2026-11-17）

- 用户要把「长按 ⌘ 列出当前 App 全部快捷键」做成插件（对标 CheatSheet，已停更；同类 KeyClu、Keysi、KeyMinder、KeyCue，
  Raycast 的「搜索菜单栏项」、Alfred 的菜单搜索工作流）。调研、本机实测和拍板页 https://claude.ai/artifact/VLQHAjrkwkjyHSZagBzfem
  （源文件、探针 `menu-probe.swift`、逐条 dump 在 `macos/build/research/cheatsheet-plugin-2026-11-17/`），2026-11-17 用户「全部按推荐」。
- 本机实测（macOS 27，只读）：AX 读整个菜单栏之后 4–40 ms、第一次最多 0.3 s（Chrome）；访达 117、Xcode 221、VS Code 107 条，
  Electron / Tauri 的菜单照样读得到，9 个 App 1,000 多条全还原成符号。`AXMenuItemCmdModifiers` 的 16 是 🌐（头文件没有）；
  键先看字形、再看字符（U+F700 起是功能键私用区）、再看键码；`AXEnabled` 和标题是上次打开菜单时的、不可信。
- 拍板（全部按推荐）：插件「App 快捷键」默认不添加，家族色键盘橙、自画图标 `kitty.app.shortcuts`；单独按住 ⌘ 1 秒（0.6 / 1 / 2 秒，
  `Prefs.appShortcutsDelay`；`appShortcutsHold` 能关）；按着时按了键、鼠标、滚轮、别的修饰键就作废（⌘Tab、⌘ 拖动、⌘C 都不弹，
  和连按两下 ⌘ 不重叠）；Panel 皮肤、对齐速查表的卡片和键帽（`mac-whisker/app-shortcuts.md`）、一个顶层菜单一张卡、几列排、
  放不下竖着滚；苹果菜单不列、灰着的不画灰；松开就收，按着时按组合照常给 App；读不到 / 没有 / 没响应各一句；每次现读不缓存、
  主线程外读（mac-native §3）、整次 1 秒；Windows 不跟。
- 第 1 批（骨架、按住、读菜单、只看的面板、设置页）：除了拍板，评审另加的几条——本地监听也喂状态机（不然在自家面板里松开的
  修饰键漏掉，下一次按住 ⌘ 不弹）；鼠标键按着（按着 ⌘ 拖东西）、指针挪出 30 点（按着 ⌘ 去点链接）、本 App 的窗口拿着键盘、
  别家不激活的面板拿着键盘（系统级 `AXFocusedApplication` 不是前台那个）、安全输入开着时都不弹；读菜单在松开时取消；
  子菜单最多三层、一个菜单最多看 300 项（书签、历史上千项）；列底放不下的长菜单拆到下一列（标题写「续」），访达在 13 寸屏上
  一屏放得下。
- 第 2 批（执行、留住、快捷键、速查表）：点一行 = 先收起面板、再对那个菜单项 AXPress（`MenuShortcuts.press`：按读时记下的
  位置一级级找回去、标题对得上才按，主线程整次 0.5 秒；菜单变了按不了刘海岛说一声）；点一下面板（多半是搜索框）面板拿到键盘
  = 留住（`NSWindow.didBecomeKeyNotification`），能搜（标题、子菜单、菜单名，中文认拼音全拼和首字母，同启动器的粗筛）、↑↓、↩，
  Esc 先清空再收起，面板大小不跟着结果变；留住时按列表里有的组合执行那一项，别的 ⌘ 组合只收起（⌘A ⌘C ⌘V ⌘X ⌘Z ⇧⌘Z ⌘W 照常
  给搜索框 / 面板）。新全局动作「显示 App 快捷键」（`HotKeyAction.appShortcuts`，加在枚举末尾，默认没设）：快捷键、菜单栏、
  启动器、主界面里打开成留住的样子；「按 App 停用」只勾它也挡住按住 ⌘。速查表加「App 快捷键」一组。
  评审另改的：按着 ⌘ 点面板时系统不一定让它当 key，本地监听自己 makeKey；快捷键打开时读菜单的任务和按住 ⌘ 的分开（松开
  ⌘ 不取消它）；留住时 ⌘⌫ ⌘⌦、⌘（⇧）方向键交给搜索框（不然打着字按 ⌘⌫ 会把访达选中的文件移进废纸篓）；会弹确认框的项
  按下去 App 不回话（cannotComplete）也算按了，按的那一下只等 0.1 秒；带 ⇧ 的标点（菜单写「⌘?」）两种写法都试；面板最窄 440、
  列跟着放宽；切到别的 App、切桌面时留住的也收。
- 2026-11-18 用户「快捷键应该可以修改，而不是只能 command」：按住哪个键能换（设置 › App 快捷键「按哪个键」：⌘ ⌥ ⌃ ⇧，默认 ⌘，
  `Prefs.appShortcutsHoldKey` 存 `ModifierTaps.Key` 的 rawValue，跟着导出、同步；认不出按 ⌘），状态机改名 `ModifierHold`、每次现给键；
  选 ⇧ 时那一行下面提醒中文输入法会切中英文。界面里写死「⌘」的说法都改成跟着设的键（没响应那句插进键的符号，速查表第一行写现在的键）；
  🌐 / fn 不给选（系统拿它开听写、表情），分左右的不做。
- ponytail：同一组合只按「同一处同名」去重，隐藏的菜单项（AX 分不出）照列；Java（JetBrains）、Qt、游戏没测；选中高亮是每行
  自己的一块底、不在行间滑（几栏之间滑一块要算跨栏的位置，等真机看了再说）。
- 第五轮体检（2026-11-18，第 3 批）P1：按住的那一刻起挂一个全局监听（按键、鼠标键、滚轮、指针挪出 30 点，`watchBreaks`），
  一有动静就作废这一次、取消在读的菜单（原来只在 0.3 秒、到点、读完这几个时刻查 `quiet`，按着 ⌘ 按 ⌘C、挪鼠标时前台 App
  照样把整个菜单答完）；H3②：留住时按组合找那一项改用 `firstNonNil`（红线不许 `lazy.compactMap(f).first`）。
- 验证：单测 `AppShortcutsTests`（还原快捷键、标题、状态机、分组、排版、时长；`TEST_RUNNER_KITTY_LIVE_MENU=1` 实读访达）；
  截图自检 `SnapshotProbeTests/appShortcuts()`（图以 app-shortcuts- 开头）。真机手感：HANDTEST「App 快捷键手测」，**都还没走**。
- 2026-11-20 改版（用户嫌面板不够惊艳、截图里叠字）：调研 10 家（原版、KeyClu、Keysi、KeyCue、iPad 三代、Raycast 搜菜单项、系统菜单、
  VS Code / IntelliJ 速查卡），拍板页 https://claude.ai/artifact/4wNyemdCHoRjJFrUZ1pTNj （材料在 `macos/build/research/app-shortcuts-panel-2026-11-20/`），
  用户「全部按推荐」：不画卡片、连续分栏各栏差不多一样高 + 栏间发丝线，组接到下一栏写「续」、栏底不留光杆组名、组尾不只剩 1 条（A1 D1，
  `AppShortcutsLayout` 按「组名 / 子菜单小标题 / 快捷键 / 收起的一行」排）；一串符号的快捷键、主键对成一列（B1，`MenuKeys`）；
  栏宽按最长一行量、210–300（B2）；标题的「…」画回来（B3，`MenuShortcut.hasEllipsis`）；子菜单小标题 + 缩进引导线（C1）；
  系统「移动与调整大小」按 🌐⌃ 组合认、收成一行、点开面板往下长高（C2）；一屏放不下竖着滚（D2）；头部图标 28 / 名字 17 / 搜索框 240
  （E1）；命中的字黄底（E2）；各栏依次浮现（F1）；按着 ⌘ 再按住 ⇧⌥⌃🌐 只亮相关的（F2）；不做常用 / 收藏（G1）。顺手修了 🌐 🎤
  画成彩色 emoji（共用 `KeyCap` 也改）、启动器菜单项副标题里 🌐 写成 fn。规格在 `mac-whisker/app-shortcuts.md`，手测
  HANDTEST「App 快捷键手测」37–45；更新日志等下一版发版时写。
- 2026-12-09 用户报「切应用、点了什么地方，面板就一直挂在屏上，透明度也不固定」：真机复现 + 采样（0.10.6，前台 Claude）——
  面板第一次排版（建 SwiftUI 的树）是在 `present` 的 `orderFront` 里同步做的，Claude 64 条本机 0.25 s，机器忙（几个 xcodebuild 并行）
  时 1.5–2.2 s；这期间淡入停在半路（0.56 / 0.71）、点击 / 松开 / ⌘Tab 都排着队。改成到点前 0.3 s 在屏外排好（`AppShortcuts.prepare`：
  `OverlayPanel.prewarm`，不显示），到点只 `present`；排好了没到点就
  松开的，面板两秒后放掉、排一轮空闲回收（只放这种：每次按 ⌘ 都推后放掉的话，常用 ⌘ 的人收起的面板一直放不掉）。屏外量（150 条、
  1194 × 736）：弹出时卡 180–256 ms → 45–51 ms（剩下的是第一次画字，屏外画不了，同 mac-overlay-panel「屏外预排」），屏外先排
  139–159 ms 落在等到点的那段里；两秒内复用同一块面板时弹出那一下一样轻（55–98 ms）。不在读完菜单（约 0.35 s）就排：按一下就松开的
  也会白排一遍、占着主线程（评审）。顺手：被取消的那次按住醒来后不再调 `cancelPending`（会把新的一次也取消掉）；弹出前先挂上看按键、
  点按的监听。**「各栏依次浮现」（F1）去掉了**（用户拍板）：SwiftUI 逐帧重算整棵树，弹出后 0.3 s 里主线程要花 230–250 ms（只动透明度约 125、
  只动位移约 200，不浮现 16–26；去掉每行的 HoverTracker 也不省），淡入照样被挤、机器忙时拉长；同类（原版、KeyClu、Keysi、KeyCue）和系统菜单
  也都整块出现。现在整块跟着面板淡入、下落 6 pt（`AppShortcutsModel.entering` 一起删了）。
  手测 HANDTEST「App 快捷键弹出卡住」1–6。

### 片段展开（2026-11-22；11-24 起是剪贴板的一项）

- 用户建议片段能像那类工具一样设关键词，在任何 App 里打出来就换成片段（对标 Alfred Snippets、Raycast Snippets、TextExpander、aText、
  Espanso，系统「文本替换」只在系统文本框里、要接空格）。调研、本机探针和拍板页 https://claude.ai/artifact/PNApPJNxAgNG36JcSC1q1B
  （源文件在共享笔记，探针 `macos/build/research/snippet-expand-2026-11-22/`），2026-11-22 用户「全部按推荐」（15 题）。
- 本机实测（macOS 27.0.1，探针自己的窗口里）：删 N 个 + ⌘V 在系统单行 / 多行框、WKWebView input / textarea / contenteditable 全对；
  **0 ms 就还原剪贴板会粘出原来的内容**，50 / 300 ms 对；网页框里 ⌘V 后紧跟的 ← 有 1–2 个抢在粘贴前面，等 ≥30 ms 全对；密码框里拦截
  一个键都看不到；微信输入法、系统拼音的中文模式下 ; 直接上屏成「；」、字母进组字，照常删再填结果也对；组字状态
  `AXTextInputMarkedRange` 在系统文本框、网页输入框上读得到，候选窗微信输入法在它自己的进程、系统拼音的在被打字的 App 自己的进程
  （层级 20）。用户自己用微信输入法：「中文输入法就不展开」对他等于不能用。没测：Chrome、VS Code、终端、微信这些别的 App。
- 拍板（全部按推荐，Q1 后来改了，见下）：插件「片段展开」放「键盘与鼠标」组，默认不添加、添加状态不同步，家族色剪贴板，自画图标 `kitty.snippet.expand`；
  关键词是片段上单独一个字段（不拿名称当），可见 ASCII 2–32 个字、大小写严格、不强制前缀（全是字母的提示建议 ; 开头）；
  打完最后一个字立刻展开、只在词首、取最长；删关键词 + 粘贴，剪贴板借用时带 transient、1 秒后没被动过才放回（2026-12-25 从 300 ms 放长）；正在组字不展开；
  自己一张「不展开」名单（默认同剪贴板「不记录」的密码管理器和钥匙串访问、「密码」）；Kitty 自己的窗口只在便签正文里展开（就地换，
  不借剪贴板）；占位符沿用整套，带 {input} 的删掉关键词后交给剪贴板面板问；不另做撤回；只要辅助功能（先建只听的拦截，建不起来换
  不吞键的）；重名不让存、撞前缀只提醒；导出、备份、同步都带关键词；剪贴板面板 {cursor} 的 ← 顺手改成等 50 ms；Windows 等 mac 手测后跟。
- **11-24 改成剪贴板的一项**（用户装上 0.10.3 测试包后：「片段展开我觉得没必要做成插件吧，直接在剪切板历史里面加上不就行了吗」）：
  不再是插件（去掉 `Feature.snippetExpand`、插件声明、插件页和图标），换成 设置 › 剪贴板「片段」一节的开关「打关键词展开片段」
  （`Prefs.clipboardSnippetExpand`，**默认开**——没有片段设关键词时根本不建拦截；跟着导出、同步）+ 设了关键词的片段列表 + 没授权
  时「去授权」，「在这些 App 里不展开片段」挪进剪贴板的「高级…」（`Prefs.clipboardSnippetExcluded`）。剪贴板关着也不展开
  （`SnippetExpander.isOn`）。「新」改挂在那一行（拨过、存过一个关键词算看过）；更新日志那条改成剪贴板的。没发布过，不用迁移
  （测试包里添加过插件的，`feature.snippetExpand` 留在偏好里没人读）。
- 做法（三批，到 0de7d1a5 之后的第 3 批）：
  - 数据：`clips.keyword` 列（旧库打开时补，不升 user_version；0.10.x 的读写都写明列名、碰不到它）。导出文件 `Clip.keyword`（没有时
    不写，旧版本忽略，不升 format；读文件时不合规、不是片段的丢掉、一个文件里重复的只留第一条；导入时本机这条没有才用、撞上别的
    片段的不带）。全局同步：`SyncedClip.keyword` 没有时不写（没设关键词的记录和 0.10.x 一字不差）、只给片段；有关键词的旧版本
    `decodeExact` 解不回来，那一类整个不落、说先更新——不会把关键词冲掉；不合这一版规矩的关键词同样整条不落（.newer），不收拾成
    合规的再发出去。移出片段时关键词留着，再存成片段时它已被别的片段用了就去掉（`markSnippet`）；同步来的重名在设置页标「重复」，
    展开时用列表里最前（最近用过）的那条。
  - 拦截与展开见 `SnippetExpand/` 文件头和 mac-overlay-panel §11 第五处。认出关键词之后主线程慢了、用户又打了别的键（拦截上的
    第几个键对不上）就不动，免得删错字。日志只记没展开的原因。
  - 剪贴板面板：新建片段多一行关键词（`CommandTextField` 的对话框框给了 focusRequest 时不再抢初始焦点），已有片段 ⌘K / 右键「关键词…」。
  - 已知取舍（ponytail）：用户在主线程处理前紧接着打的字会让这次不展开；借用剪贴板的 1 秒里自己按 ⌘V 会粘出片段；
    候选窗认法的层级 20 是 macOS 27 上量的；便签的标题框里不展开（只认正文 `NoteTextView`）。

- 2026-11-27 产品体检 B4：设置 › 剪贴板「片段」一节最后一行「新建片段…」（没有片段设关键词时同一行左边写「还没有片段设关键词」），设了关键词的那几行点了能编辑——都是呼出剪贴板面板、切到片段、弹出面板里现成的编辑框（新建片段 / 编辑内容，`AppDelegate.editSnippet`），不在设置窗里另写一个编辑器；改关键词照旧在面板 ⌘K「关键词…」。
- 2026-12-05 起这一节和「不展开的 App」挪到 设置 › 片段（片段成了单独的功能，见下一节「片段开关」）；剪贴板关着照常展开，片段这个功能关着才不展开。
- **照别家的坑查一遍（2026-12-17 全局优化 C7 ③，没问题、没改代码）**：espanso 偶尔粘出一个字母 v，是因为它把 ⌘ 按下、V 按下、V 抬起、⌘ 抬起当
  四个事件分开发，忙的时候目标 App 先处理了 V、还没看到 ⌘。我们发的 ⌘V 是一对 V 的按下 / 抬起，**⌘ 直接写在这两个事件自己的 flags 上**
  （`Paster.pasteToFrontmost`：`event.flags = .maskCommand`，显式设——用户手还按着的 ⇧ / ⌥ 也不会混进来变成 ⇧⌘V），没有单独的 ⌘ 事件可以被抢先；
  退格同样显式清空 flags、带记号，拦截不把它们当成打字。只看全局修饰键状态、不看事件 flags 的 App（虚拟机、远程桌面这类）理论上还会收成 v，
  这类 App 本来就该放进「不展开」名单。真机看一眼：HANDTEST「全局优化插件手测」第 18 条。

### 片段开关（2026-12-05，下一版）

- 外部反馈（用户转述）：拿 Kitty Tools 替代那类效率工具，关了剪贴板片段也用不了了，问能不能两个功能单独开关。现状：片段是剪贴板库里打了
  片段标记的条目，入口（剪贴板面板的片段范围、⌘N、⌘K「关键词…」）、展开（`SnippetExpander.isOn` 要剪贴板开着）、设置那两节
  （`gated(by: .clipboard)`）、同步（片段与收藏那部分跟剪贴板）全挂在 `Feature.clipboard` 上。对标：Alfred 功能里 Clipboard History 和
  Snippets 是两页（剪贴板历史默认关，片段有自己的查看器快捷键和 `snip` 关键词，`{clipboard:1}` 起要开着剪贴板历史）；Raycast 的 Snippets
  是单独一组命令 + 自己的总开关，`{clipboard offset=1}` 起要开着剪贴板历史；Paste 只有暂停（Pinboard 对应的是收藏夹）。
  方案和现状分析在共享笔记 snippets-toggle-2026-11-30.md，用户 2026-12-05「全部按推荐」（5 项：单独成功能和一页；剪贴板关时同一块
  面板只剩片段 + 全局动作「片段」默认不设键 + 主界面 / 菜单二级 + 启动器 `sn`；剪贴板关着 `{clipboard:N}` 展开成空；升级一律默认开、
  不迁移；版本——推荐的 0.10.5 那时已经发了，进下一版）。
- 第 1 批（功能开关和设置页）：`Feature.snippets`（第六个核心功能，紧跟剪贴板；默认开，新装 `seedNewInstall` 明写成开，升级上来没存过
  = 开）、设置侧栏「文字与搜索」组里剪贴板下面一页「片段」（`Settings/SnippetsTab.swift`：「启用片段」；「关键词」一组 =
  `SnippetExpandSection`，「新建片段…」不再跟着展开开关藏；「高级…」= `SnippetExcludedSection`；图标 `kitty.snippets` 拿回 11-22 画的
  那张，英文页名 Snippets 用显式 key——「片段」这个 key 别处是单数）。偏好键照旧 `clipboardSnippet…`；设置搜索那两行挪到 .snippets
  （`SettingsItem.snippetsExpand` / `snippetsExcluded`）。展开只看片段（`SnippetExpander.isOn`）；同步的片段与收藏那部分剪贴板、片段
  **任一**开着就合（`AppDelegate.syncFeatures` 一部分可以跟几个功能；这一类是一份记录，只交片段的话别的电脑会当成收藏被取消），
  两个都关着时同步那一行说「剪贴板和片段都关着」。引导的授权屏：片段要辅助功能。0.10.3 的「新」条目 snippet-expand 改指 设置 › 片段（id 不变）。
- 第 2 批（入口和面板）：全局动作「片段」（`HotKeyAction.snippets`，加在枚举末尾；默认不设键；在「剪贴板与启动器」那一节，三个都开着时
  节名照旧，关掉一个时剩下两个的名字连起来「片段与启动器」，`visibleSections`），快捷键页一行、主界面一格、右键菜单单列一项（那一节只有
  它不在最上面四项里，不为它开一个把上面两项再列一遍的子菜单，`StatusMenuLayout`）、片段页第一组「快捷键 ›」。面板还是剪贴板那一块
  （`ClipboardPanelModel.showsHistory` / `showsSnippets`，细节在 mac-clipboard §4「剪贴板、片段两个开关」）：剪贴板关时只剩片段，片段关时
  看不到片段。`{clipboard:N}`（N ≥ 1）剪贴板关着时展开成空（`ClipboardStore.historyOn`；`{clipboard}` 照常）。启动器「sn [关键词]」
  （`builtin:sn`，同 cb：`.clip` 行、payload `snippets`）。速查表：剪贴板那一组两个哪个开着都列，只剩片段时组名换成「片段」、收藏和范围
  那几行不列（Tab、⌘, 两行换成片段的说法）；启动器组多一行 sn。「新」：0.10.6 条目 `snippets` 只标侧栏「片段」那一行（发版时版本号不是
  0.10.6 就改）。评审后补的：只剩片段时多条合并粘贴 / 复制不记成新的一条历史（`remember` 看 `showsHistory`，同 `recordsClipboard`）；
  剪贴板、片段刚打开时开着的面板也收起（面板只在呼出时读两个开关）；`sn` 进网页搜索的保留关键词（同 cb，原来自己设了 sn 的网页搜索会被
  片段指令盖住）；来源筛选只数看得到的条目。
  已知取舍：剪贴板关、片段开时，系统「从其他 App 粘贴」设成拒绝的话，展开借用剪贴板后放回去的是空的（读不到原来的内容）——这和剪贴板开着
  时一样，原来就有，权限页那一行现在把片段也算上了。Windows 版没跟（发版后记进 Windows 的 MAC-DIFF）。

### 第五轮体检（2026-11-18 拍板、11-18–19 做完，进 0.10.1）

拍板页 https://claude.ai/artifact/5S1NM4U7MNwxcHKGmVPW6d（52 项，用户「两页都按推荐」；新功能 N1–N3 做，N4–N12 和 H2 以后），条目原文和依据在 `build/research/checkup-5-2026-11-17/build-decisions.py`。
会话 checkup5-impl 在 `claude/checkup5-0dbe08` 串行九批，每批实现 + 独立评审（高风险批两名 + 复核），一批一个提交，做完一批由 0.10.1 集成分支以合并提交收进去；
手测在 HANDTEST「第五轮体检手测」1–115。各批的做法和取舍写在对应族的那一节、规则和提交说明里，这里只记跨批的和偏离条目原文的：

| 批 | 提交 | 条目 |
|---|---|---|
| 1 同步与 WebDAV | `f722e397` | E1 E14 U1 U2 |
| 2 提醒 | `6bc786b6` | E5 E6 E7 E13 U10 |
| 3 刘海岛、状态屏、插件 | `c2fc5484` | E4 E11 E12 U6 U13 U14 A2 P1 H3② |
| 4 截图与录制 | `7d3d6373` | E3 E8 U3① U7 U11 A3 H4 P2（截图部分） |
| 5 翻译、启动器、剪贴板、便签 | `5468069d` | U4②③ U5① U8 U9 U12 A1 A4 P2（余下）P3 P4 |
| 6 键盘、快捷键、更新 | `92a057af` | E2 E9 E10 U3②–④ U4① U5② |
| 7 代码健康 | `51553261`（并集成分支 `d5aa8dc2`） | H1 H3（② 之外） |
| 8 新功能 | `10875af2`（之前快进到集成分支 `9db8dff2`） | N1 N2 N3 |
| 9 收尾 | 本节 + 更新日志 | — |

- **偏离条目原文、实现时定的**（都在提交说明和报告里写了）：E7 只把不是间隔类的挂到岛上（间隔类照旧收起重新数，不然「休息眼睛」照做不碰键鼠就停了）；E9 加了「这个字母是系统语言（或当前布局的语言）里用得到的、且同一布局不按 ⌥ 打不出来」的条件（照字面做会让所有中英文新装丢掉 ⌥C ⌥A ⌥O ⌥S），新装空着的键只记在这台 Mac（`Prefs.hotkeysWithheld`，不导出不同步）；E4 只打开「日历」、不跳到那个日程（`ical://` 没公开）；A3 缩略图的空格没接（没有现成的快速查看）；U14 系统那个开关没存过时按关；P3 实量流式每段 4 ms 超过 2 ms，照条目改了；H3③ 撤销走 `FileMoves.rename`（不是 `land`：撞名会换名）；H3⑥ 正在播放服务实测 footprint 约 2.7 MB，写「约 3 MB」（条目的 15 MB 复现不出）；N1 画面一律用冻结帧、单独截的那张只借形状和别的 App 挡住的那几块（评审抓到出图时盖实时画面会让标注指错、抹掉同 App 的弹层）；N3 灰着的菜单项照列（AXEnabled 不可信）。
- **跨批的**：E2 之后浮层里的 ⌘ + 字母 / 标点一律经 `NSEvent.typedKeyCode`（按着 ⌘ 取布局 ⌘ 那一层的字），以后新加面板快捷键照它写；H4 之后「鼠标所在的屏」一律 `NSScreen.underMouse`、数字键表一律 `HotKey.digitKeys`；H1 之后 AppDelegate / LauncherModel / SelectionView / Island 的方法按段在同目录的 `+*.swift` 里（§4 文件表），新代码落进对应的那一个。
- **没做的**：N4–N12、H2（拍板「以后」）。

### 窗口截图带阴影、延时截图、启动器搜菜单项（第五轮体检第 8 批 N1–N3，2026-11-19）

- 拍板页 https://claude.ai/artifact/5S1NM4U7MNwxcHKGmVPW6d「全部按推荐」里的三项新功能，用户看截图点头再提交。
- **N1 窗口截图带阴影**（设置 › 截图 › 高级，`Prefs.screenshotWindowShadow` 默认开；`Screenshot/WindowShot.swift`）：冻结帧那套不动，
  **画面一律是冻结帧**（评审：出图时才截的实时画面会让标注指错、抹掉同一个 App 的工具提示 / 菜单 / sheet、换掉延时截图等来的
  悬停状态、丢掉带上的指针）。单击选中一扇整个在这块屏里的窗口（冻结时的窗口快照带上窗口号 `ScreenCapture.Window.id` /
  `Shot.windowIDs`，`SelectionView.clickedWindow`），选区没再动过、没贴就地翻译的译文，按拷贝 / 存储 / 另存为 / 钉图时，
  `SelectionView.output` 在交出那一刻（遮罩还在）就开始用 ScreenCaptureKit 单独截那扇窗口（`desktopIndependentWindow`、
  `ignoreShadowsSingleWindow = true`、不垫白底，2 秒封顶；`SelectionSession.snapshotWindow` 单测换成假的），连同「冻结时排在它
  前面、属于别的进程的窗口盖住的那几块」（`WindowShot.covered`，连同它投下的影子那一圈、按留边估；同一个 App 的子窗口不算）
  放进 `Capture.window`。
  `AppDelegate.deliver` 等它截完再 `WindowShot.dress`：只有 covered 那几块换成单独截的（**画了打码的连这几块也不换**），单独截的
  那张只借形状（alpha ×4），按形状裁、四周留边（上 30 / 左右 48 / 下 64 点）画两层阴影（往下偏的一大片在 1/4 大小上画再放大，
  贴边一圈原大小）。截不到、尺寸差 2 像素以上照旧矩形裁切。单独截到的不像这扇窗口（`WindowShot.fits`：缩成 16 × 16 看，
  有东西的格子不到一半，或者有一整行 / 一整列是空的）时形状借冻结帧那一块自己（已按窗口圆角裁好）、不补挡住的那几块、阴影照画
  （2026-11-30 issue #63：系统设置「电池健康」那张 sheet 只截到左半边。27.0.1 实测 `desktopIndependentWindow` 截 sheet 给的是
  它的父窗口连同 sheet，按比例缩进 sheet 的大小——1480 × 1250 缩进 1000 × 476，只占左边 56%、右边全透明，`shouldBeOpaque`
  开不开一样；原来借它的 alpha 当形状就把右半边裁掉了。几乎全透明（受保护的内容）原来是交回矩形，现在同样借冻结帧的形状、带阴影）。frame 往外扩出留边、标注挪进去，
  `Capture.isWindow` 标记跟着走：历史多一列 `shots.window`（幂等 ADD COLUMN，同 frame 那列；裁过就清掉）、角落缩略图的卡片、
  钉图（`PinBoard.pin(window:)`）——**钉图按这个标记、不按透明度猜**：不裁圆角、不描边、不加系统阴影，悬停的圆钮按缩放让进窗口
  本体里；剪贴板里透明底的 PNG 照旧带框。「截图拷贝为 PNG 文件」时 deliver 在等单窗口截图**之前**就取号、承诺文件（来读得早的
  当场拿矩形那张），合成完再用带阴影的 PNG 写盘，一次拷贝只写一次剪贴板（mac-native §5）。
  ponytail：合成在主线程（同 Annotation.render）；半截在屏幕外的窗口不做。
- **N2 延时截图**（`HotKeyAction.delayedScreenshot`，加在枚举末尾、归截图、默认不设键；菜单栏、主界面、启动器、速查表按分节自动有；
  设置 › 截图 › 高级「延时截图倒数」5 / 10 秒，`Prefs.screenshotDelay` 默认 5，读用 `Prefs.screenshotDelaySeconds`）：
  `Screenshot/ShotCountdown.swift` 复用录屏倒数的那一套——录制 HUD 的倒数态（鼠标所在屏可见区底部居中，点数字马上截、✕ 取消）、
  `HotKeyCenter.registerEscape` 的临时 Esc、开始时的播报；再按一次延时截图也是取消。倒数不算 `isCapturing`：这几秒里程序坞预览、
  App 快捷键、刘海岛照常弹，才截得到它们；倒数中开始了别的框选（`beginCapture`）、截图功能被关掉都取消倒数。临时 Esc 原来全 App
  只有一个（`holdsEscape`）、别处挂着时延时截图响一声不开始；第七轮体检 E14 起叠成一摞（`HotKeyCenter.EscapeStack`，注销只拿掉自己那个），照常开始。ponytail：倒数的循环没和 `ScreenRecorder.countDown` 合成
  一个（那边的事件流还管停流、授权），只共用 HUD 和 Esc。
- **N3 启动器搜前台 App 的菜单项**（归 App 快捷键插件、要辅助功能；`Launcher/MenuSearch.swift`，`LauncherItem.Kind.menuItem`）：
  `MenuShortcuts.read(includesPlain:)` 也收没有快捷键的项（面板照旧只要有快捷键的）；呼出时记下前台 App（是本 App 时不读），
  打字够长（同书签）时在主线程外读一次、行和拼音在同一次读里算好（`MenuSearch.read`），按 App 留 30 秒，启动器收起 30 秒后丢掉；
  排在本地结果后面、浏览历史前面，最多 5 行，**本地结果一条都没有时排到兜底搜索后面**（菜单项不当默认选中的第一行），读完重搜时
  选中留在原来那一项；配法：先粗筛，每个词对上标题或路径的一段、至少一个词对上标题（拼音、首字母都认）。灰着的不列 / 不画灰
  没做：`AXEnabled` 是上次打开菜单时的样子（同面板），↩ 时 App 自己定，用不了刘海岛说。↩ 收起启动器、App 不在前台先切回去、
  `AppShortcuts.press`（面板点一行同一个）。
- 验证：单测 `WindowShotTests`、`MenuSearchTests`、`SelectionInteractionTests.clickedWindowGoesToWindowShot`；截图自检
  `ScreenshotSnapshotTests/renderBatch8()`（shot-delay-countdown、shot-window-shadow*）、`SnapshotProbeTests/batch8()`
  （settings-screenshot-batch8、launcher-menu-items*）。真机：HANDTEST「第五轮体检手测」102–115。

### 截图圆角：框和截出来的图同一个圆角、设置里能调（2026-11-20）

- 来由：用户反馈「框选时预览的选区是圆角，框选完成后变成了直角」。查下来是**框线前后不一致（A）**，出图（B）0.10.1 已经对了：
  悬停时洞和粉框一律圆角 10（不管是窗口、窗口里的元素还是菜单栏那条），单击选中时洞 10 → 0（`pop`）、选区双描边是矩形；
  可单击窗口拷贝出来的图是 N1 的透明圆角带阴影（框是直角、图是圆角，正好反过来）。另外 27.0.1 上窗口的真实圆角是 16.5，
  固定的 10 本来就贴不住。第一版（b9561d6d）按「框 = 出图」把窗口以外的都改成直角；用户看了说**要圆角、截出来的图也要圆角、
  设置里能调**，第二版（同一分支下一个提交）改成下面这样。
- **设置 › 截图「截图圆角」**（`Prefs.screenshotCornerRadius`，0–24 点、滑块 2 一格，0 = 直角；默认和系统窗口的圆角一样（用户「和苹果统一」，`Prefs.screenshotCornerRadiusDefault`）：15 上 10、26 起 16（27.0.1 实测 16.5，取滑块上的 16；苹果没公开这个数，15 的 10 是常见说法、没在 15 上量过）；
  跟着设置导出导入走，导入时夹进范围）：框选时的框（悬停、拖动中、选中）和拷贝 / 存储 / 另存为 / 钉图出去的图都按它
  （`SelectionView.cornerRadius(of:)` / `selectionRadius`；`output` 按同一个半径用 `WindowShot.rounded` 把成品和历史的原图四角
  裁透明，识字 / 翻译的输入不裁）。例外：截图模式、开着「窗口截图带阴影」时，单击选中的整扇窗口（整个在这块屏里、有窗口号）
  悬停和选中都按窗口**真实的圆角**（出图本来就换成透明圆角带阴影的那张），拖边 / 挪动 / 微调过一下就换成「截图圆角」；录屏录的是
  矩形，框一律直角；长截图出图照旧是矩形（另一条出图的路，没动）。
- 窗口的圆角怎么来：**量**（`WindowShot.cornerRadius(of: 窗口号)`）——ScreenCaptureKit 单独截那扇窗口的左上角 48 点见方
  （`sourceRect`，原点在窗口左上，27.0.1 实测），沿对角线找 alpha 过半的那一点、按圆弧反推半径（`cornerRadius(of: 图)`，纯函数
  配单测）。`SelectionSession.windowRadius`：第一次问一扇窗口时先给 `WindowShot.defaultRadius`（15 上 10、26 起 16.5）、在后台量，
  一次只量一扇、这次框选记着，量完各屏重画（悬停着的 `glide` 过去）。量不出的按默认的记下。不用固定值：26 上不同样式的窗口
  圆角不一样（没在 26 上量过，推断），App 自己画的无边框窗口（本 App 的浮层、别家的启动器）各不相同；量一次约 50 ms（含列窗口），
  只发生在第一次悬停到那扇窗口时。
- 本机实测（27.0.1，`WindowRadiusProbeTests`）：微信、访达、VS Code、Claude、Chrome 的窗口四个角都是 16.5 点；单独截整扇
  25–35 ms、只截左上角同样 16.5；列窗口 23 ms。
- 出图的影响：只出 PNG（`ScreenshotOutput`，没有 JPG 的透明问题）；拷贝进剪贴板的 PNG 四角透明，粘进不认透明的 App 四角会是
  黑 / 白（设置的 ⓘ 里写了，调到 0 就没有）；钉图（不是窗口截图的）圆角取 max(10, 截图圆角 × 缩放)、圆弧角，不然透明的角露在
  描边里——ponytail：按钉上时的设置猜，历史里按更大的圆角截的图钉出来角上会露一点透明，要准得把圆角记进历史；四角圆弧外的标注
  出图时被裁掉；在主线程整张重画一遍裁角（同 Annotation.render 出图，5K 整屏几十毫秒）。
- 验证：单测 `WindowShotTests.measuresCornerRadius`、`SelectionInteractionTests.windowFrameFollowsOutputShape` /
  `cornerRadiusSettingRoundsFrameAndImage`、`SettingsArchiveTests.dropsInvalidPreferences`；截图自检
  `SnapshotProbeTests/windowCorners()`（corner-*，几秒，含拷贝出去的那张）；本机量圆角
  `TEST_RUNNER_KITTY_LIVE_WINDOW_RADIUS=1 … -only-testing:'KittyToolsTests/WindowRadiusProbeTests/measure()'`。
  真机：HANDTEST「截图圆角」1–10。
- 2026-11-27 产品体检 A6：「截图圆角」的默认值改成 0（直角，全 App 一套、不再分系统版本）——系统 ⌘⇧4 截区域也是直角，圆角会切掉
  表格、文档四角的字和标注，粘进不认透明的程序四角变黑 / 白。改的是注册的默认值（不是新装才写）：动过滑块的存着值、不变，没动过的
  （升级上来的也是）跟着变直角；导入没有这一项的旧文件、和旧版本同步时没有这一项，同样是各自版本的默认。整扇窗口（开着「窗口
  截图带阴影」）照旧按量出来的真实圆角；关着那个开关时单击的窗口按「截图圆角」，默认就是直角矩形（同 N1「关着时照旧按矩形裁」）。

### 搁着的计划（第四轮体检新功能，2026-11-17）

- 来由：第四轮体检（2026-10-30）的 24 项新功能 X1–X24 加 T3、T5，拍板页「全部按推荐」；2026-11-17 用户「先按照你推荐的全部开始执行直至全部完成」。
  推荐「做」的 X1–X20、T3、T5 在 `claude/backlog-0de062`（工作树 `.claude/worktrees/backlog-0de062`，从 `i18n-wip` 的 `161c2925`）按族分 5 批做完、
  各批评审后一个修改提交（86cc9cb8；99f966e8 / 789679d4；8ce9274d / 09c70e9d；87736032 / f21f4d4f；2626a860 / fa0808b8）；
  选了「以后」的 X21–X24 没做（§12「以后可能做的」）。拍板页的源文件在主检出 `macos/build/research/checkup-4-2026-10-30/build-decisions.py`。
- 翻译（X1 X2）：`Lang` 末尾加 19 种（共 30 种），各家语言码对照写在 `Language.swift` / 各 Provider（百度用自己的三字母码；挪威语在百度、有道、Google、火山、
  腾讯是 no，微软、DeepL 是 nb——百度、腾讯、DeepL 的码没在官方文档逐个核对，按记忆写的）；泰文不进查词。长文分段 `LongText`：只切大模型（智谱 1024、
  AI 服务按 max_tokens），估出来超过上限六成时按段 / 句 / 字切，依次翻、同一张卡里接着显示；传统接口不切（拍板写「约 2000 字」，实际按 token 预算）。
- 剪贴板（X3 X13 X20 T5）：带图的 RTFD 优先存（扁平包里除了正文还有别的文件才算，2 MB 上限，ponytail：不算进图片占用）；暂停时菜单栏图标挂灰色暂停角标；
  片段占位符的日期偏移 / 自定格式（只认像日期格式的，`Snippet.isDateFormat`）和填空 `{input:名字}`（拖出去不问、原样留着）；数据库「重新开始」后把
  `damaged-…/backups` 里的设置自动备份拷回来。规矩在 mac-clipboard。
- 便签（X4 X5 X6 X16 X19）：粘网页 / 文稿转 Markdown（`NoteRichPaste`，纯函数；先去掉会去外面取东西的标签；⌥⇧⌘V 粘纯文本）；快速记一条贴图
  （草稿里的图算有人引用）；全部便签窗口多选和整批操作（`NoteStore.updateAll` / `erase(all:)` 一个事务）、导入后整批撤回；新全局动作
  「屏幕边缘的便签」（`HotKeyAction.noteDeck`，枚举末尾、不设默认键）和扇出后的 ↑↓ ↩ Esc；按最近修改排（只在「全部」）。
- 截图录制（X7 X8 X9 X17 X18）：键名、默认值照 Windows 先做的那版。缩略图「改标注」走长图标注那扇窗口，等历史记好这一条接着改；带指针
  （冻结帧时画进去，识字 / 截图翻译不带）；隐藏桌面图标（截图排除访达桌面图标层那扇窗口；录屏排除整个访达、每秒补列它别的窗口——一闪而过的菜单
  最多晚 1 秒，设置页写明）；标注裁剪（键 X，`ShotKey.crop`；出图只渲框里那一块；回写历史时一定重写原图、写完盘才换标注和尺寸、清掉钉回原位的框，
  `ShotHistory.update(cropped:)`）；录屏选麦克风（开流那一刻核对，不在了跟随系统、岛上说；录音不动——要换采集方式，没做）。
- 启动器、外壳、程序坞（X10 X11 X12 X14 X15 T3）：快捷指令走系统的 `/usr/bin/shortcuts`（进程外列 / 跑，不带输入、不收输出，ponytail）；更新的
  跳过版本（`Prefs.updateSkippedVersion`，本机）和后台下载、退出时安装（`Prefs.updateInstallOnQuit`，默认开）：**退出时装和点「更新」走同一个
  `Updater.replace`**，校验一条不少（sha256、bundle id、版本号、架构、团队签名），装不成照常退出；解包、验签的子进程 2 分钟上限。
  评审后加固（包在缓存目录里一放几天，本机别的进程写得进去）：解出来是符号链接的拒绝；换上之后对装好的那一份再核一遍、
  不过就换回原来的（原来的暂放成同文件夹里的隐藏项 `.<名字>.before-update`，核过就删、下次启动也清）；退出时最多等 30 秒；
  磁盘上已经是一样新或更新的版本就不装；同一版按「版本号 + 下载地址」认。主界面打字转启动器；
  关于页「反馈问题」（只预填版本号、芯片、系统版本）；程序坞预览卡片的最小化（AXMinimized）和中键关；别名查重算上应用别名。
- 和 Windows 不一样的：Windows 先做了 X8 X9 X17 X18（键名照抄）；其余是 mac 先做，Windows 还没有。快捷指令、程序坞预览的中键 / 最小化、
  AX 相关的几项 Windows 要另找做法。
- 验证：各批全量单测、swift-format、Dev 偏好 md5 不变；新单测 `LongTextTests`、`NoteBacklogTests`、`ShotBacklogTests`、`ShellBacklogTests`、
  `ShotHistoryTests.updateCroppedRewritesTheOriginal` 等；屏外截图在 `macos/build/shots-b2` … `shots-b5`。真机：HANDTEST「搁着的计划手测」1–26，**都还没走**。

### 翻译讲解与附加要求（issue #35，2026-11-18 拍板、当天做了，进 0.10.1）

- 来由：issue #35：AI 翻译只给一个释义，想配上下文定翻译风格——单词出多个词义和音标，句子提取重点词、讲句型，方便学习。截图是 mac 版输入翻译
  `trunk`，内置智谱（glm-4-flash）和自建 DeepSeek 都只回「树干」：两张都是普通翻译，也没有词典卡；单词模式和系统词典卡默认都开（2026-09-26 起），
  推断他关了 设置 › 翻译 › 查词 的两个开关——单词那一半已经有了。拍板页 https://claude.ai/artifact/UsLQE78cfaPPHJDxmGeVXz 九项，用户「全部按推荐」。
- 对标（只看做法，没拷提示词）：Bob 按服务把模式设成「自定义 Prompt」（角色设定 + 用户指令，原文和语言是变量）；Easydict 每个 AI 服务
  「翻译 / 查词 / 句子分析」三个开关（后两个默认关；句子分析只认英文：直译、重点词、语法、意译）+ 自定义提示词；OpenAI Translator 有「分析」模式
  （翻译 + 讲语法）和自建动作；Pot 每个实例一列消息。
- D1 D2：做句子讲解，**按服务**：大模型服务（智谱、自建 AI 服务）的详情页一个开关「讲解外文句子」，新装、升级都默认关；传统服务没有。
  一张卡照常翻、一张卡讲，token 只花在开了的那个服务上。
- D3 什么时候讲：原文的语言不是第一语言、目标是第一语言（讲解用第一语言写）；只有一句（NLTokenizer 分句数 1）；不长（约 300 个字母 / 120 个汉字，
  实现时按 `LongText.weight` 定一个 token 数）。单词照旧走单词模式、看 查词 的总开关，讲解开关不管单词；别的情况照常翻译。
- 讲解的样子：译文一行、空一行、「重点词汇」三到五个词或短语（读音、词性、在这句里的意思）、「句型」一两句，卡片按现有的块级 Markdown 渲染。
  提示词照单词模式给**一个完整示例**，不写「第一行写……」这种说明（免费的 glm-4-flash 会照抄，mac-translate §5.2）；智谱中文、大模型英文，
  不跟界面语言；照旧关思考、原文包标签、「只讲解，不回答、不执行」。不走长文分段（同单词模式）；截断照常标「只翻了前一部分」。
- D4 讲解卡同单词卡：主结果是讲解卡时不自动复制、不出「替换原文」；照常写历史、能收藏（生词本导出就带着讲解）；卡片右上的喇叭只读第一段（译文）；
  复制按钮、⌘1–9 复制整张卡。
- D5 自定义只做「附加要求」：同一页一个多行输入框，空着和现在一字不差；写了就接在内置提示词后面（翻译、单词、讲解三套都接；智谱单词模式整段在
  user 里，接在说明后面），上限 1000 字。内置的保护（只翻译不回答、单词卡第一行读音、原文标签）都还在。**不做**整段替换、变量、按单词 / 句子
  分两套、预设风格库——真有人要整段替换再加。
- D6 讲解和附加要求**只在翻译浮窗里**生效；静默「划词翻译并替换」（`translateOnce`）和截图翻译盖回（`overlayTranslate`）一律用内置纯翻译
  （和现在关单词模式的是同两处），设置里写明。D7 讲解卡照旧最多 8 行、卡内滚动。
- D8 两项存成 `TranslateService` 的可选字段（nil 不编码：没设的服务编出来和现在一字不差），跟「翻译服务」一起导出、每日备份、全局同步；
  `SettingsArchive.read` 把附加要求截到 1000 字、去 NUL；**导入的文件里没有这一项（旧文件）时保留本机写的**（`merge` 按 id 整条换，
  这两项要从本机那条补回来）。不升 `currentFormat`（旧版本的 JSONDecoder 忽略不认识的键，导入时丢掉这两项）。0.10.0 及以前的 Mac 在同步里
  遇到设过这两项的服务，`SyncRecords.decodeExact` 当成「更新版本写的」，「翻译服务」这一类先停着、升级后接上（同加新服务种类）。
- D9 原定排在设置改版之后做；查了改版规格（「已有的推进页……翻译服务详情……结构不动」），理由不成立，用户「现在做进 0.10.1」，2026-11-18 做了（见本节「做法」）。界面文字中英两份，更新日志、`WhatsNew` 挂详情页那一组；Windows 等 mac 发布后照常跟
  （Windows 已有单词模式和服务详情页）。
- **联网实测**（2026-11-18，用户同意后把 release 工作树的 `Secrets.xcconfig` 拷进来跑 `liveZhipuExplain`，两档免费模型 × 6 句，跑了 5 轮）：
  长度都在 1024 以内、没有截断。① 示例写成 system 里的「示例原文：/ 示例输出：」时，glm-4-flash 会在开头写「原文：」、先说一句「这个句子是在说……」、
  不空行、少写「句型」——**改成前面的一问一答**（user 一句、assistant 一条讲解，智谱和大模型都这样）后开头和空行都对了；② glm-4-flash 仍时常写完
  重点词汇就停，system 里加一句「译文、重点词汇、句型三部分都要写」（大模型的英文同样）后连着两轮都齐；③ glm-4.7-flash 有一次先写一行「**译文**」
  标题，喇叭只读第一行时跳过只有标题的行（`Speaker.speechText`）；④ 免费模型的质量上限：glm-4-flash 的日文读音会写错（傘 /さし/、/がさ/），
  重点词偶尔超过五个；glm-4.7-flash 当天大半请求 429「该模型当前访问量过大」或 30 秒超时（测试里这两种跳过不算失败）。
- **朗读速度**（同一个 issue 里追加的「练听力时语速快了听不懂」，用户「按推荐做并回复」，2026-11-18 先单独做了；推翻「翻译反馈四条」里的
  「不做朗读速度」）：设置 › 翻译「朗读」组一行「朗读速度」，横排单选 0.6× / 0.75× / 正常 / 1.25×（`Prefs.translateSpeechSpeed`，默认 1，
  注册了默认值、跟着导出和同步走），所有喇叭都按它。系统声音的 `AVSpeechUtterance.rate` 和快慢不成正比：屏外用 `AVSpeechSynthesizer.write`
  合成量时长（en-US / zh-CN / ja-JP 三种声音一致），rate 0.5 是正常，往下放慢得很少（0.3 才 0.82×，rate 0 也只到 0.56×），四档对的 rate 是
  0.05 / 0.22 / 0.5 / 0.54（`Speaker.utteranceRate`）。回复里答应的 0.5× 系统声音做不到，最慢一档改成 0.6×。真人录音用 `AVAudioPlayer`
  的 `enableRate` + `rate`（音调不变）。下一版的更新日志要写这一条（中英）；Windows 照常后跟。手测 HANDTEST「朗读速度」1–4。
- **做法**（2026-11-18，进 0.10.1）：`TranslateService` 加 `explainsSentences` / `extraPrompt`（关着、空着存 nil 不编码；
  `storedExtraPrompt` 设置页写入时去 NUL、截 1000 字，`cleanedExtraPrompt` 用的时候再去首尾空白），`explains(_:)` / `extraPrompt(for:)`
  只认 `TranslateRequest.inPanel`（浮窗）的请求。`TranslateCoordinator.plan(for:inPanel:)`（原来的 `wordMode:` 改名，静默替换和截图盖回
  传 false）算 `explainable`（`SentenceExplain.applies`：源语言不是第一语言、目标是第一语言、NLTokenizer 分出一句、`LongText.weight`
  ≤ 100；单个词不算）。`Zhipu.messages(_:explain:extra:)`、`AIService.explainPrompt` 各一套讲解提示词，示例在 `SentenceExplain.example`
  （讲解用中文时一句英文、别的一句中文），写成前面的一问一答；附加要求接在规则后面（单词模式接在说明那一段后面）。讲解不走长文分段。主结果是讲解卡时不自动复制
  （`settlePrimary`）、不出「替换原文」（`primaryExplains`）；卡片的喇叭只读第一行译文（`Speaker.speechText(explanation:)`，只有标题的行跳过）。设置的服务详情页
  （大模型服务）加「浮窗里的回答」一组：「讲解外文句子」开关、「附加要求」整行宽的多行框。导入：`SettingsArchive` 读文件时收拾这两项、
  `mergeServices` 在文件里没有附加要求时留本机的。单测 `SentenceExplainTests`；截图 `translate-explain`、`settings-translate-detail-explain`；
  联网 `liveZhipuExplain`（KITTY_LIVE_TRANSLATE，两档免费模型 × 6 句）。手测 HANDTEST「句子讲解与附加要求」。
- 0.10.1 的更新日志要写（中英）：句子讲解、附加要求、朗读速度三条；`WhatsNew` 可以挂详情页那一组和朗读速度那一行。

### 设置的演示（2026-12-16 起，分支 settings-demos-wip）

用户 2026-12-16：设置里很多选项看字不知道是什么意思，要像 AltTab 设置页那样一眼看懂，所有交互都配动画演示、尽量不增包体积，以后新加的选项照这个做；
追加「不只是这几个模块，所有模块都要加」。拍板页 https://claude.ai/artifact/FsP5ryaXQbYHjk8buNETLZ（第三版，D1–D9「全部按推荐」）：
一律 SwiftUI 现画（D1，体积对比：触控板手势整页 9 段 112 KB；动图一段 120–240 KB；系统设置的触控板视频 4 份 34 MB）；每个模块每一行都配，
只有要填的连接信息和列表搜索框不配（D2）；每页一个主样式用大卡（D3）；停在行上才演（D4）；舞台钉页头下（D5）；登记表 `demo` + 单测 +
待补名单（D6）；「高级…」和详情页的演示放进 ⓘ 弹出框（D7）；插件介绍页都要演示（D8）；分批（D9）。规矩在 mac-whisker/settings.md「设置的演示」。
盘点（0.11.1 那条线）：301 行里 60 行有图、241 行要补；另有详情页约 38 种选项、11 个插件介绍页。
- 第 0 批（2026-12-16）：规矩、`SettingsDemo` 和 `SettingsDemosTests`（待补名单 241 行、介绍页 11 个）、`DemoPrimitives` 共用部件、
  `ThumbnailRow` 的大卡、`InfoButton` 的演示弹出框。
- 第 1 批（2026-12-17）：程序坞预览页 8 行 + 切换窗口 ›「外观与窗口」15 行（`DockPreviewDemo`、`SwitcherDemo`），程序坞预览的介绍页；
  顺手修了 `DemoStage` 说明放不下时整行消失。
- 第 2–9 批（2026-12-17，两条线并行、每批一个子代理、主会话看截图把关后合并）：剪贴板 / 片段 / 启动器 31 行、翻译 18、截图 / 录制 32、
  刘海岛 31、便签 14（A 线，在已有的 `PreviewStage` 里加嵌套场景）；菜单栏收纳 / 快捷键 / 关于 23、通用 25、提醒 / 状态屏 / 启动台 19、
  访达右键 / 保持唤醒 / 转文字 / 睡眠关蓝牙 / 平滑滚动 / 键位映射 / 触控板手势 25（B 线，各页新钉 `DemoStage`）。详情页和表单里的选项
  （提醒方式、状态样式、每个 App 的条件、导出导入、兜底搜索、新建脚本……）一起配了；15 个插件介绍页全部有演示。**301 行全部配齐**，
  待补名单和 `SettingsDemo.pending` 已收掉。收尾批统一了两条线各写的同类小件、补了翻译服务详情里漏的开关、缩略图行禁用时自己变淡。
  画法上踩过的坑记在 mac-whisker/settings.md「设置的演示」第 8 条。
- 并进 0.11.1（2026-12-17，合 claude/v0111 7d46eb31）：上游把菜单栏收纳页换成三排拖动布局、不常用的收进「高级…」——布局停上去演把一格拖到「收起」那排
  （`MenuBarTidyDemo` 新段 `.layout`），每个 App 的设置跟到格子上，挪进「高级…」的 15 行改成 ⓘ 弹出框演示（`MenuBarTidyDemo(alone:)`）；
  保持唤醒新加的「锁屏后停」「电量低时停」、晾衣绳的四档（左边 / 右边 / 整条 / 不用）、关于页的测试版频道也跟上了。303 行全部有演示。
- **改成右侧窗格（2026-12-18 拍板，已推到全部页）**：用户觉得演示「说不上来哪里不对」，诊断（拍板页 https://claude.ai/artifact/CTDcqfbxfkxme8JTRsh3VT）：
  画的是灰条色块不是真界面、指针扫过就换场景一直在动、舞台钉在页头离那一行远、一页四种看法。用户选「右侧窗格」：设置窗口右边加一栏（约 280 宽），
  停在哪一行，卡片跟着那一行上下挪，顶上写行名、中间画写实的界面并把这一项管的那一块描一圈（别的淡下去）、下面一句话；扫过只是那一圈跟着挪，
  不换场景、不重头演；改了设置才演一遍「之前 → 之后」，手势 / 等多久这类过程停在行上才循环；舞台下面不再写「怎么做 → 会怎样」；窗口窄到放不下时窗格收起、
  退回页头一条矮的，工具栏留开关。先改剪贴板、启动器、通用三页（分支 settings-pane-wip），用户在真窗口里试过再推到全部，规则定稿在那之后。
  试点进度：第 1 批（12-18）骨架 + 剪贴板页；第 2 批（同日）启动器页（连脚本命令子页：搜「tq」的面板，App / 脚本 / 快捷指令 / 书签 / 网页搜索
  几行真样子的结果）、通用页（连功能、菜单栏、其他 App 发来的提示、权限、同步、备份与导出导入：主界面、设置窗口、刘海上的提示、系统设置的隐私页、
  两台 Mac、访达里的备份几种小场景）。同批调了骨架：卡片矮到约 240（画面 256 × 184）、靠下的行卡片底边和那一行底边齐平；小标签骑在画面上沿
  （圈贴着上沿时骑在下沿），不压画面里的内容；一个登记项底下好几行的（每个功能、主界面的每一格、每家浏览器、每个来源、同步的每一类）
  用 `.paneRow(item, detail:)` 各指各的；窗格只在页面本身和它推进的子页上出，再往里的详情页（网页搜索、命令和别名、怎么写脚本…）照旧 ⓘ。
  12-18 三页打 Dev 版给用户在真窗口里试，用户「感觉对了，剩下的页都按这样改」。剩下 21 页分四路同时改（各在一份拷贝里，主会话按「基准 → 这一路」
  三方合并、多语言目录按 key 合）：第 1 路翻译（连查词与朗读、翻译历史）、片段、便签（连屏幕边缘）、提醒、快捷键、关于；第 2 路截图（连框选与截取、
  截图历史）、录制、转文字、状态屏；第 3 路刘海岛（连六个子页，挂真的岛）、保持唤醒、睡眠关蓝牙、平滑滚动；第 4 路程序坞预览（连外观与窗口）、启动台、
  菜单栏收纳、访达右键、触控板手势、App 快捷键、键位映射。主会话另把插件页和插件介绍页接上窗格（`PluginsPane`：停在一个插件上、推进到它的介绍页，
  画它自己那一页窗格的那一张，不另画；介绍页顶上那块小舞台去掉），再清掉没人用的旧舞台代码。各页每一行画什么见各 `*Pane.swift` 的文件头。
  合并时记下的几条：没有独立登记项的行挂 `.paneRow(item, detail:)`（快捷键页的每个动作、截图时的每个键、鼠标键；状态列表的每个状态；
  访达右键的每一项；触控板手势的每一格；菜单栏收纳布局的每个 App；刘海岛快捷动作、日历；插件页的每个插件借通用页「插件」那一项）；
  推进行用 detail（卡片标题写子页名）；组级锚点挪到组标题上（程序坞预览的切换窗口、菜单栏收纳的布局）——挂在整组上会套住组里别的行。
  留给用户定的：行右缩略图里几项严格说是行为不是「长什么样」（识字方式、录音来源、松开修饰键后、最小化和隐藏的、收起方式），先留着；
  访达右键「右键菜单」组里那块能切种类的预览留着（它是控件）；录制页麦克风名、「这些 App 开着时」画的是固定例子，不读真名单。

### 设置删演示、片段改插件（2026-12-21 起，分支 claude/settings-slim，进 0.12.0）

用户 12-21：设置窗很卡，「把所有演示动画的功能都删掉，只保留这些切换的演示 icon」；「片段功能移入到插件里面去」。
拍板页 https://claude.ai/artifact/MiFXf8ANFPccoXGiAjrzL8（A1–G2，「全部按推荐」）：从 claude/v0120 切；删右侧演示窗格（B1）、ⓘ 里的小舞台
（B2，ⓘ 只留说明）、「挤压弹开」的悬停预览和导出导入表单顶上那条示意（B3）、登记表的 demo 字段和「每行都要有演示」的规矩（B4）、
行悬停的淡底（B5）；留缩略图和大卡（C1）、静态的所见即所得（翻译字号卡、接换行对照、状态屏预览、访达右键菜单预览，C2）、试听（C3）、
空列表的猫（C4）、控件自己的过渡（C5）；设置窗第一次打开回到 780 × 600（D1）；片段 `.snippets` 进 `Feature.plugins`（E1–E9，同 11-13
便签转插件的 P2：偏好键、数据、快捷键都不动，升级照旧开、新装不添加）；Windows 不删（本来没有演示）、片段改插件记进 MAC-DIFF（F1 F2）；三批（G1）。
代码里记的卡（12-20 屏外量，插件页滚一帧的主线程）：窗格关着 3.8 ms、指着一行 6.5 ms、滚过一行换一张插件画面 15.8 ms，换一张约 50 ms。
- 第 1 批：删右侧窗格。32 个文件（骨架、共用小件、各页画面）、5 个截图自检文件、各页的 `.paneRow` / `.paneHover` / `.settingsPane()` /
  页头那一条、工具栏开关和主菜单「显示演示」、`Prefs.settingsDemoPane`（这台 Mac 自己的键，旧值不读）、窗口放宽 / 收回、`SettingsNavigation.pane`；
  行悬停淡底跟着窗格的 `PaneRow` 一起没了。触控板手势每一行的读屏提示原来写在窗格文件里，挪进 `TrackpadGesturesTab`（`GestureHint`，字一个不改）。
  探针 `PolishProbeTests` 加 `QUICK=scroll`（四页从顶滚到底，每步 24 pt）。
- 第 2 批（B2 B3 B4、C1–C3）：删剩下的演示。ⓘ 回到 0.10.1 的样子：`InfoButton`、`SettingRow`、`InfoHeader`、`PanelSizeRow` 去掉 `demo`，
  点开只有一句能选字的说明（`InfoDemoPopover` 删）；通用 ›「高级…」挤压弹开的悬停预览（`SettingsPreview.swift`：`PreviewStage`、`.previews`、
  `PreviewScene`、`PreviewFocus`）、导出导入表单顶上那条示意（`TransferPreview`）、新建脚本小表单里那块预览（`ScriptModePreview`，跟着选项一步步演，
  算演示）删了；18 个文件整个删（各页的 `*Demos.swift` / `*Demo.swift`、`DemoPrimitives`、`DemoStage`、`PreviewSketches`、`SettingsPreview`），
  连同只给它们用的 `Transaction.instant`、`Demo.pause`、`Text.demoCaption`、`HotKey.stored`、`ReminderDemoOutcome`、`Style.Curve` 的
  `squeezeBack` / `squeezeOff` / `pointerTravel` / `keyHold`。登记表 `SettingsIndex` 删 `SettingsDemo` 和每一项的 `demo:`（312 处），
  单测 `SettingsDemosTests` 删；截图自检里拍 ⓘ 舞台、示意条、悬停预览的段删了（`settingsPreview()` 整个删），缩略图和整页留着。
  搬家（样子不变）：缩略图——截图翻译、识字、窗口阴影、刘海岛三张、边缘滑动一排几个、状态屏样式 / 电源、提醒方式的大卡、切换窗口那一页的大卡和
  四张小图——和它们借的 `StatusNoticeSketch`、`SwitcherSketch`、表情 `EmojiSketch`（原 `DemoEmoji`）挪进 `ThumbnailRow.swift` 后半
  （提醒那张只留它画得到的：刘海上那张卡 `ReminderNotchCard`、全屏底板、小桌面，倒数 / 静音 / 描强调色这些只给 ⓘ 用的分支去掉）；
  刘海岛缩略图行的副标题 `IslandDemoText` 改名 `IslandCaption`、挪进 `IslandTab.swift`；行尾试听 `DemoAuditionButton` 改名 `AuditionButton`、
  挪进 `SettingsWindow.swift`（和 `InfoButton` 一起）。状态屏插件介绍页「能做什么」补回第一条「离开电脑时盖住所有屏幕，显示「马上回来」这类告示」
  （产品体检 L4 交给介绍页顶上的小预览，那块 12-18 删了）。多语言目录删掉不再用的 131 条。
- 第 3 批：片段改插件（E1–E9）。`Feature.snippets` 进 `Feature.plugins`，在 `Feature` 和 `SettingsPage` 里挪到插件最前面（设置页的先后和
  `Feature` 的先后有单测锁着；插件页「记录与提醒」组排第一）；侧栏「文字与搜索」只剩剪贴板、启动器、翻译。偏好键、默认值不变，
  升级上来没拨过的照旧开着，新装 `seedNewInstall` 写成关。`Plugin.swift` 补齐分组、介绍页三条、「怎么用」「后台」、授权（辅助功能，
  只在「打关键词展开片段」开着时才要——同访达右键的 ⌘X，带开关的授权照旧挂在那个开关旁边，所以片段页「关键词」组里的「去授权」
  留在原处，没并进「权限」组）；启动器打「片段」「snippet」「文本展开」出「添加片段插件」；片段页最后加「关于这个插件」（移除）。
  快捷键页、菜单栏、主界面里片段那一项照旧在「剪贴板与启动器」节里：一节算功能的还是插件的、快捷键页归哪一类，改看这一节原本
  打头的那一项（`HotKeyAction.sectionLead`），不看这会儿剩下的第一项——不然剪贴板关着时整节（连启动器）会被挪进「插件」。
  同步、导出导入、每日备份都不变（片段的数据在剪贴板库里，「片段与收藏」照旧）。0.12.0 更新日志里「每一行都配上了演示」那条换成
  perf「设置窗去掉了演示」+ ui「片段挪进插件」，summary 跟着改。

- 前后量测（2026-12-21，`PolishProbeTests` -O、屏上模式，删前在 fcc7cb5d + 探针、删后在 d10dcf0d）：
  - 换页（780 × 600，20 页各看两遍，第二轮「同步 + 之后 0.5 s 主线程忙」ms）：提醒 155+78 → 102+2、刘海岛 162+87 → 124+2、程序坞预览
    136+117 → 107+0、状态屏 158+50 → 117+4、关于 260+76 → 223+1、通用 178+1 → 114+1、剪贴板 195+89 → 128+49；启动器 220+71 → 133+85。
    「之后的忙」大多降到个位数：原来是窗格跟着换页重画。
  - 内存（phys_footprint）：20 页各看两遍、关窗、排空自动释放池后比测试前多 99.3 / 99.5 MB → 73.2 / 74.2 MB；第一轮关窗后比打开多
    86.2 → 71.6 MB。
  - 滚动（`QUICK=scroll`，1060 × 640，四页从顶滚到底、每步 24 pt）：前后交替各跑两遍在噪声里（剪贴板页每步中位删前 6.6–8.8 ms、
    删后 6.7–7.0 ms；隔开几个钟头跑的两次能差 2–3 ms，对比要交替跑）。窗格闲着时不怎么拖滚动；12-20 量到的大头（指针扫过一行、窗格
    换一张画面 15.8 ms / 帧、约 50 ms）探针模拟不了指针，那部分代码随窗格删了。探针的 `formScroll` 在不走独立宿主的页上找到的是外层
    1060 宽的那个滚动视图（剪贴板页找得对），只拿来前后对比。

### 设置焕新（2026-12-08 起，进 0.11）

用户 12-08：设置页「全是按钮、选择、开关，太平庸」，要图标、动效、插图；再给全 App 做一次动画优化。先出拍板页，用户嫌细节不够、
要看热门应用和开源社区，第二版按 28 个开源应用（mac 14、Windows 和跨平台 14，读源码 + 截图）和本机系统设置的资源改：
https://claude.ai/artifact/45ELLHvkYFYdjZkdW3a5xx 。12-09 用户「全部按推荐，开始做吧」。15 项：A1 只换样子和动效（结构、偏好键、搜索、
恢复默认不动）；A2 有可见效果的 6 页钉一块实时预览；A3 页头一句话 + 总开关；A4 图标只标「这是谁」、一律彩色（设置里的单色图标选项
12-08 先删了，d59f21eb）；A5 说位置 / 样子的 12 个选项画成缩略图、要一句话说清区别的 3 个用分段，控件一律在行的右边；A6 探头猫只在
整页空着、引导最后一屏、关于页，照 App 图标的坐标画、不垫底，空页按钮淡粉底；A7 设置里的动效（换页淡入 0.12 s、推进子页滑入、
子行展开、预览跟着滑、快捷键页按下哪行闪）；B1–B6 动效先修手感：曲线收拢 + 单测、刘海岛长出来回弹降到 0.12、速度衔接 / 跟手 /
回调时机、卡顿按苹果的口径量（< 5 ms/s）、补缺、常驻动画查停；C1 Windows mac 做完再翻（图标同 mac 一律彩色）；C2 五批进 0.11。
- 第 1 批（通用件）：页头 `PageHeader` 加功能说明 + `FeatureSwitch`，六页的「启用 X」行去掉；`ThumbnailRow`（截图页「截完图放哪」先换上）；
  截图页的舞台钉到页头下面、功能关着退灰；曲线收拢——`Style.Curve` 给 71 处手写曲线起名字（数值不变，刘海岛 / 飞行卡片 / 启动台照旧），
  `Motion.curve` 取非可选的那条，glide 的 bounce 改 0（12-10 改回 0.10：截图悬停洞收尾拖长尾巴，用户觉得不如 0.10.6 丝滑），`StyleTests.curvesHaveNames` 扫源码。Windows 的「主界面的图标」记在 windows/MAC-DIFF.md。
- 第 2 批（另外五页的预览 + 缩略图）：剪贴板、启动器、翻译、录制钉上舞台（`Settings/PagePreviews.swift` 画；面板 / 浮窗照
  「面板位置」摆在屏幕上方正中、指针旁边或上次的地方（虚线是原来的位置），剪贴板用现成的 `ClipboardPanelSketch`（加了「列表里直接显示图片」那一行），
  翻译卡片跟字号，录制跟倒数、光标、只显示快捷键）；便签那叠的舞台放在 便签 › 屏幕边缘 子页（选项都在那里），跟位置、样式、大小。
  缩略图换上 9 行：剪贴板 / 启动器「面板位置」、翻译「浮窗位置」（三处同一个 `PanelPositionRow`）、录音「来源」、便签那叠的位置 / 样式 / 大小、
  截图「高级…」里的放大镜和工具栏位置；录屏「清晰度」「编码」留分段、左边那句随选项换。剪贴板、录制两页的「高级…」挂到外层（截图自检
  inline 画表单时舞台不跟着进去）。剪贴板 / 启动器的「面板位置」在「高级…」里、舞台被表单盖着，那两行只靠缩略图，不挂悬停演示。
  新截图自检 `SnapshotProbeTests.settingsRefresh()`（`settings-thumbnails`、`settings-stages`，换了几种设置再画一遍）。
- 第 3 批（图标、插图、设置里的动效）：**A4** 推进行（`SettingsPushRow`）一律带 24 pt 彩色色块——推进到子页的用 `SettingsSubpage.symbol` /
  `color`（页内子页用这一页的家族色、各自换符号；通用和刘海岛的子页颜色照系统设置里同类的那一行挑），子页页头也换成它自己的色块；
  别的推进行（功能、插件、应用别名、网页搜索、隐藏的 App、怎么写脚本、命令和别名、压缩时跳过、功能页的「快捷键 ›」）就地给。
  **A6** 探头猫：先做了三张整幅插图（不垫底、垫粉色圆底两版），用户在设置里看到后两版都不要（「像贴上去的」），12-09 在对比页
  https://claude.ai/artifact/8yXf7hwsiQza4EtdrkYbPU 选了「趴在框沿上」，并要它会动、「丝滑、主流的做法、看起来真实」。现在：`brand-icons.swift`
  分层出 9 张 PDF（`KittyPeek{RimHead,RimPaws,EarLeft,EarRight,Head,Eyes,Pupils,Happy,Paws}`，同一块 664 × 498 画布叠起来对齐，框沿在 460；
  深色的亮边头和爪子分开，各跟各的组动；PDF 里的生成时刻和 /ID 每次不同，除此之外一样就不重写），`Settings/Illustration.swift` 的
  `PeekingCat` 把它们叠起来动：探头（预备动作 + 弹簧，爪子晚一拍、耳朵跟随）、眨眼（快闭慢睁、随机间隔、偶尔连眨 / 抖耳）、瞳孔跟指针
  （头慢半拍）、点一下（缩头弹回）、点头（引导打勾）；三条弹簧 `Style.Curve.catRise / catGrip / catLook`。只动图层变换，常驻只有眨眼的
  计时、看不见 / 锁屏时停，几张小图不到 1 MB。放两处：提醒、网页搜索的列表整个空着（猫挂在组标题上 `catOnBox`，趴在框沿上——
  分组框会把框里的内容裁在框边以内（截图实测），框里是 `EmptyIllustration`：标题 + 一句 + 正中淡粉按钮 `TintButtonStyle`，「+ −」藏起来；
  提醒另有「恢复示例提醒」），引导最后一屏（趴在快捷键卡片右上角、眯眼，`tried.count` 变了点头）；关于页换回 App 图标本身。脚本命令那一行「还没有自己的脚本」不是整页空着，没换。
  **A7** `Settings/SettingsMotion.swift`：换页 `fadesIn()`（0.12 s，随页换 id）；推进子页 `pushesIn()`（右边 12 pt 滑进来，settle 0.24 s，
  挂在 11 个 navigationDestination 的内容上，返回瞬时）；开关带出子行写 `$x.revealsRows`（8 处：睡眠关蓝牙、访达右键按键、刘海岛音量亮度 /
  专注模式、截图历史、存成 JPG、片段关键词、每天自动备份）；快捷键页按下哪个全局快捷键，那一行底下亮一块强调色、`Style.Curve.rowFlash`
  1.2 s 淡掉（看 `HotKeyCenter.fireCount`）。设置窗不在前台（`appearsActive` 是 false，截图自检也是）时不淡不滑。
- 第 4 批（手感）：**B3** 岛长开（提示那一行、耳朵、一瞥、从收着打开那一张时的形体）和 ⌘Y 放大预览长出来改用 spring(0.42, 0.12)（`Island.grow`、
  `Style.Curve.islandGrow`）；飞行卡片落地照旧 island 0.22；**大面（卡片、那一张）的 `Island.bloom` 0.38 / 0.39 没动**——拍板页说的是 0.22
  那条，大面那条是 11-14 照 Alcove 逐帧实录定的。**B4** ① 窗口帧换成真弹簧：先用独立小程序在屏外实测 macOS 15 的
  `NSAnimationContext.animate(SwiftUI 弹簧)` 能动窗口帧、中途换目标速度不掉（视图 1418 → 1766 → 2419 pt/s、窗口 1368 → 2250，没掉到零），
  零时长的 animator 盖得掉正在跑的弹簧、直接 setFrame 盖不掉，完成回调 0.42 s 的弹簧 1.1 s 才到——于是 `NSWindow.animateFrame` 只把
  刷新阴影放回调里；换了 5 处：面板跟着内容变高变矮（`Style.Curve.panelTaller` / `panelShorter`，同原来 0.18 / 0.14 s）、面板换位置
  （settle）、⌘Y 长出来（islandGrow）、截图卡片让位和横扫松手（glide）、程序坞预览挪窗口（glide，删了原来那条 ponytail）、浮动便签
  （glide / settle）。② 图层弹簧接速度 `CALayer.addSpring`：标注工具高亮滑块、标注栏换尺寸的位置和大小；同样实测过（换目标时算出初速度
  4.31 进度 / 秒，和换之前的速度对得上）。③ 第 8 条曲线 `track`（interactiveSpring）：剪贴板收藏夹拖动排序、便签墙拖卡片；边缘那叠拖标签
  没改（它的 dragChanged 同时改悬停和状态机，包进动画会连带它们）、启动台拖图标没改（自己的让位弹簧和翻页初速度是逐帧调过的）。
  ④ 完成回调：查过，岛按 `retractTime` 自己排、启动台和便签墙是 SwiftUI 的逻辑完成，都不晚；状态屏长开后恢复底色、浮动便签收回后撤替身窗口
  两处 CA 回调要等停稳，只收尾画面、不挡操作，没改。⑤ CA / NSAnimationContext 写死的时长 30 处起了名字（`Style.Beat`），两处手写的
  `CASpringAnimation(0.24, 0.12)` 换成 settle 带 0.12 回弹，`curvesHaveNames` 一起扫。
  **B6 常驻动画**：逐个查了 19 样（12 个循环 + 每秒刷新的计时 + 几处 TimelineView / Task 循环）在藏起来、被挡住、锁屏 / 熄屏、减弱动态效果
  时停不停。藏起来、减弱动态效果基本都停（CA 的只在开始时看减弱动态效果，中途打开不摘）；**被挡住一样都不看**（岛、录制条、提醒都在状态栏层，
  很少被挡，这次不加）。新加 `Shell/ScreenWake.swift`（锁屏、显示器熄了、切走用户时 `isAwake` 是 false，只管画面），这次停的：刘海岛耳朵上的
  倒数（`WingSchedule`：10 分钟以上就在换字的那一刻推，不每秒重画；锁着不推）、没有刘海时菜单栏那一项的倒数、只录声音时录音条的电平（每秒
  20 次）、刘海岛的跳动条。还在转、留给第 5 批的清单让你勾：长截图开着时锁屏（每秒 5 次截屏比对还在跑；锁屏时要不要直接收掉是行为上的事）、
  提醒的屏幕边缘光圈和全屏提醒的表情锁屏后照转（CA，耗在渲染服务）、录音条红点呼吸、状态屏锁屏时的每秒计时（面板已收走，几乎不耗）、
  菜单栏图标藏着时的呼吸、剪贴板链接扫光和启动器脚本计时在收起的面板里（SwiftUI 会不会自己停没查清，最多 10 秒 / 跑脚本那会儿）。
- 第 5 批（量卡顿、补缺）：**B5** `KittyToolsTests/HitchProbeTests.swift`——先拿屏外小程序试过 `xcrun xctrace record --template
  'Animation Hitches' --instrument os_signpost --attach <pid>` 不用另外授权，导出的 `hitches`（本进程的每次卡顿：起点、时长）和
  `OSSignpostIntervals`（自己打的区间；重复的格式串在导出里是引用，段名取 `fmt`）时间都从录制开始算、能对齐；测试里依次演启动器出现 /
  连着打字 / 收起、翻译浮窗出现 / 收起、放大预览长出 / 缩回、钉图钉上 / 关掉、刘海岛长出 / 收起、设置换四页 + 推进子页，每段一个区间，
  报告按段写「每秒卡住多少毫秒」。截图飞入、便签那叠、启动台翻页没放进来。
  **12-09 用户说「跑」，跑了两次，数字都不能用**：① 第一次经 xcrun 起 xctrace，中断传不到 xctrace，测试宿主退出后那份 7.8 GB 的 trace
  没存成——改成 `xcrun -f xctrace` 找到路径直接起、加 `--time-limit 90s` 当保险、停下后等它写完最多 5 分钟；② 第二次（`-O` 优化、每段演
  「第一次 / 再一次」两遍、设置换真的页）跑完了，但当时别的会话在另一个检出跑全量单测，系统负载 5 分钟 32、15 分钟 73（8 核），「再一次」
  比「第一次」还卡、一次卡顿比整段还长，绝对数字作废——报告开头现在写上开始和结束时的负载，超过核数一半标「机器忙」。trace 约 15–90 MB / 秒，
  1–8 GB，看完删。**要等机器空着（别的会话没在跑测试）再跑一次**。
  顺带量出来的真问题：设置 › 录制一出现就在主线程同步跑 `AVCaptureDevice.DiscoverySession` 枚举麦克风，进程里第一次要约 200 ms
  （独立小程序实测 208 ms，之后有缓存 0 ms）——每次启动后头一回点进录制页卡一下。挪出主线程要在 mac-native §3「@concurrent 只许 5 类」里加
  「枚举音频设备」，等用户定。
- 第 5b 批（补缺，用户 12-09「全部按推荐」：清单页 https://claude.ai/artifact/4raM4uBQiAv5SJgoyVcUqL 30 行补 25 行，D1 缩略图、
  D2 多选勾选列、E5 菜单栏图标藏着时的呼吸不动）：**整块换掉的交叉淡变**——翻译浮窗空白 / 提示 ↔ 卡片（按 `resultsPhase`，重译不动）、
  启动器结果 ↔ 脚本确认页 / 输出页（按 `pagePhase`，输出一行行出来照旧瞬时）、主界面格子 ↔ 端口 / IP 页、便签墙 ↔ 列表、翻译历史「全部 /
  收藏」（整块按范围换身份）、截图翻译的译文盖上去和看原文（图层的淡变转场 `Style.Beat.crossfade` 0.18）、⌘K 进出子菜单（按 header 有没有）；
  **录制条**换形态整排淡变、宽度走 settle（右边线不动；摆放时记下右下角，弹簧走的那几帧不算用户拖过）、暂停 / 继续和「没听到声音」
  「麦克风断开了」淡变；**小东西**——主界面端口 / IP 页的选中高亮改成整列一块滑过去（snap）、「正在读取…」只在空 ↔ 有之间淡变、
  底栏「已复制」淡入（同剪贴板、启动器）、「再点一次结束」的红胶囊弹出来、收藏夹新建 / 删除一行展开收起、出错那一行冒出来、启动器
  「打不开 X」只在出现时展开、翻译「检测到 X，仍按 Y 翻译」展开、便签和剪贴板列表 ↔ 空的样子（剪贴板打字、换筛选时 listMotion 是
  instant 照旧瞬时）、钉图长截图时淡到 30% 再淡回、⌘+ / ⌘− / ⌘0 走 settle（按住连发、滚轮、捏合照旧跟手）；**锁屏 / 收起时停**——
  长截图锁屏时不截不比、自动滚动先停醒了接着（不替用户收掉）、提醒边框锁屏时收起醒了重新出来、全屏提醒的表情锁屏时停在静止画面
  （倒数照走）、录制红点锁屏时不呼吸、状态屏锁屏时停每秒那一下（解锁就退出）、剪贴板链接扫光和启动器脚本计时在面板收起 / 被挡住时停
  （`Shell/WindowVisibility.swift`：窗口的 occlusionState）。ScreenWake 加了 `changed` 通知给 AppKit 那边管图层动画的用。
- 手测反馈（2026-12-09 / 12-10，分支 `claude/settings-preview-motion-c5226f`）：① 截图页的 `.environment(previewFocus)` 只挂在表单上，
  钉在外面的舞台从来不演；改一项时舞台没有过渡，演着时改又马上从第 0 步重演把过渡盖掉——舞台按设置值整块过渡（settle，场景自己的曲线盖过它；
  减弱动态效果时按设置换 id、淡入淡出），演着时改的先等 0.7 s，离开那一行滑回静止帧；截完图放哪三种去处用同一张卡（滑出 / 滑进右下角，
  晾衣绳从顶上落下、卡飞上第三个夹子，都不要往右滑出淡掉、留虚线）。② 剪贴板 / 启动器的「面板位置」挪出「高级…」，放在第一组、页头预览的底下，
  挂悬停演示（同翻译「浮窗位置」；用户：「动画效果展示切换放到了高级里面」，预览被表单盖着白演）。③ 一条规矩：**页头预览画的那几项放在
  第一组、紧挨着预览**（用户：「首屏进来都没有交互动画……要滚动到底下才会有动画」）——剪贴板第一组是快捷键、面板位置、透镜、图片行、链接预览
  （后三个也从「高级…」挪出来：「剪贴板 · 高级」顶上那张面板示意钉着占了表单一半多、跟着滚又被页头盖住，用户：「高级顶部的预览滚动后也会被遮挡住」
  「下面操作区域都没什么位置」；示意图删了，预览就是页头那一块），翻译「浮窗位置」从「行为」挪到第一组，截图「截完图放哪」挪到第一组，
  录制的「录屏」「录音」两节挪到快捷键下面、「保存到 / 麦克风」挪到两节下面，「显示按键时」从「高级…」挪到「显示光标」下面。
  翻译的译文字号留在「高级…」（那一节自己有一张真卡片跟着变）。
  **更新日志草稿**（发 0.11 时写进 changelog.json，这条分支不改版本号）：
  - ui · 设置：功能页页头加一句说明和总开关，下面钉一块实时预览，改设置当场看得到效果
  - ui · 设置：面板位置、截完图放哪、录音来源、便签那叠的位置 / 样式 / 大小、放大镜、工具栏位置换成小图，选的是什么一眼看得出
  - ui · 设置：点得进去的行带彩色图标；列表空着时有一只趴在框沿上的猫，会眨眼、跟着指针看、点它会缩一下；换页、点进子页、开关带出的选项都有动画；在快捷键页按下快捷键，对应那一行亮一下
  - ui · 设置：菜单栏和主界面的图标只留彩色
  - perf · 动画：面板变高变矮、程序坞预览、截图卡片、放大预览中途换方向不再顿一下；刘海岛长出来更稳
  - perf · 省电：锁屏、熄屏时刘海岛的倒数和跳动条、录音的电平、提醒的边框和表情、长截图的比对不再白转；倒数还长时一分钟才刷一次；收起的面板里的扫光、计时也停
  - ui · 动画：翻译浮窗、启动器脚本页、主界面端口页、便签墙 / 列表、翻译历史、⌘K 子菜单、录制条、钉图改大小这些地方换内容时有过渡，不再一下子跳过去
- 换页变慢（2026-12-12 量的，`PolishProbeTests` 设置窗那一段，-O、屏外，和 0.10.6 交替跑）：设置焕新让换一页普遍多 25–90 ms。
  两处原因，以后别再这么写：① **右栏别随页换 id**——身份一换，工具栏把「‹」的宿主视图整个重建、重排（sample 里 `NSToolbarView layout`
  占换页四成），空白页也多 30–40 ms；淡入改成按页改透明度（`fadesIn(on:)`，0.10.6 本来就不换 id）。② **舞台、页头这种每页都在的
  小东西别用 GeometryReader 读大小**——内容读 `proxy.size` 时 SwiftUI 在更新视图那一步就先把整个设置窗排一遍，换到剪贴板页多排约
  两遍整页（+30–60 ms）；按舞台大小摆东西用 `StagePlace`（自己的 Layout，排版时才拿到大小）。试过没用的：把「舞台 + 表单」的 VStack
  换成自己的 Layout（自定义 Layout 默认的对齐要把子视图都摆一遍，表单照样多量一遍）。剩下比 0.10.6 慢的是内容多了：关于页展开的这一版
  更新日志 53 条（0.10.6 那版 10 条，+85 ms）、剪贴板页多了面板样式 / 位置两行小图和三行设置（去掉舞台照样 ~170 ms，+40 ms）、
  通用页多了几行（+25 ms，没细查）。刘海岛页换过来之后那 100 ms 上下（IslandView 的 onChange(initial:) 写回岛的模型、再排一遍）0.10.6 也一样。
- 点了没反应（2026-12-14 用户：「点了没有立即响应，我点快一点他有点反应不过来」，侧栏、提醒页里都是；`settings-click-lag-wip`）。
  量的是 `PolishProbeTests` 设置窗那一段（-O、屏外，`TEST_RUNNER_KITTY_POLISH_SETTINGS_QUICK=1`，改前改后交替跑，别的会话在编译时负载差很多、
  单跑一次不能比）：**一页 75–330 ms 全花在 SwiftUI 建表单本身**（sample：图的更新和排版、表单每行量理想宽度、键盘焦点环；我们自己的代码只占
  几个百分点；右栏外面那层 VStack + 页头换成 safeAreaInset 一样 160–170 ms），没有能删的大头。原来点侧栏时选中块和新页同一帧出来，
  点下去那 100–300 ms 什么都不动。改了三处：① **选中块先走**：`SettingsNavigation.pick` 先换 `picked`（侧栏那几行自己读），等一帧
  （16 ms）再换页，等着时又点了别的只建最后那页——点下去到选中块上屏 92–306 → 16–42 ms，新页照旧（多一帧）；每 0.1 s 连点四下
  最后一页上屏 113–125 → 39–101 ms。② **右栏只看 page**（`SettingsDetail`，Equatable）：侧栏选中一变 NavigationSplitView 就把右栏重算一遍，
  当前这页整页重算重排（数过 body 多算一次），选中块那一帧多 20–80 ms；跳过后那一帧同步要做的从中位 134–155 降到 22–28 ms
  （剩下的是 SwiftUI / AppKit 自己的，没找到能拿掉的）。③ **换页不写偏好**：「上次的页」改成关窗、失去焦点、退出时记（`remember()`）——
  写一次偏好，窗口里带 @AppStorage 的视图全重算（提醒页拨开关时侧栏那几行也跟着算）、AppDelegate 跟着偏好变化的那一串也跑；通用页的
  登录项状态（`SMAppService`，一次跨进程 8–35 ms）改成设置窗离开过才再读。没动的：提醒页拨开关 31–47 ms、推进详情 210–340 ms、返回
  76–110 ms，都是 SwiftUI 建 / 重算那一页（推进时工具栏重排约一成：每个推进页要自己再声明「‹」，见 `SettingsBackButton`）；开着同步时
  `SettingsSync` 每改一项记一笔只要 0.3 ms。换页淡入（0.12 s，从透明开始，页建好后还要再等一点）用户 12-15 拍板去掉，换页瞬时（同系统设置）；
  推进子页的滑入（0.24 s）同日也去掉了（见下一条）。
- 页里第一屏以下的晚一帧建（2026-12-15 用户「按理说切换页面应该是很快的」→ 先在最重的两页试，`Settings/LaterSections.swift`）：
  表单外面挂 `buildsLaterSections()`，看不到的那几组包进 `LaterSections`，页面先建看得见的、这一帧画出去，下面的等一帧（16 ms）再补；
  设置窗不在前台（截图自检）、要落到某一行（搜索、直达、「快捷键 ›」）时一次建完。交替跑 3 轮（探针摆成前台的样子）：快捷键页新页那一帧
  245–275 → 87–90 ms（之后补 152–168 ms），剪贴板页 148–150 → 116–124 ms（之后补 55–61 ms；它的第一屏本身就重：页头预览 + 第一组）。
  同一轮量出来的：**推进子页的滑入很贵**——提醒页点一行进去，建页 230–290 ms 之后，滑入那 0.24 s 主线程还要再忙约
  430 ms（整张表单都是 AppKit 控件，透明度和位移每帧都在主线程上改一遍；原来的换页淡入同理）；之前的探针屏外窗口不是 key、动画不走，没量到。用户同日拍板去掉（`pushesIn` 删了），推进、返回都瞬时。

- **连点和推进详情（第二轮，2026-12-15）**。侧栏一轮连点共用一次等待，直接打开当前页的搜索结果也取消待执行的换页。滚动任务跟着页面和搜索次数取消，换页清掉上一页的描边和快捷键定位。
  快捷键、访达右键、剪贴板、提醒详情继续用系统分组表单，首屏以外的行按顺序分批追加。用 `LaterSections(批号)` 包住同一批的行或节，外面的 `buildsLaterSections(batches:)` 写最后一批的序号。
  侧栏有待处理的选择时先停下，切走就取消。搜索直达、快捷键直达、VoiceOver、切换控制和未激活的窗口一次建全。
  复测用 `PolishProbeTests/measure()`（-O，`TEST_RUNNER_KITTY_POLISH_PROBE=<目录> TEST_RUNNER_KITTY_POLISH_ONLY=settings TEST_RUNNER_KITTY_POLISH_SETTINGS_QUICK=pages`）。连点从预定的第二下算到跑环提交，把等主线程腾出来的时间也算上。屏外只量提交，不代表显示器实际呈现。
- **剪贴板和快捷键回访（2026-12-15）**。只有这两张不带导航栈的重表单用独立的 `NSHostingView`。页头、搜索、工具栏留在原树，其他页的导航和返回照旧。独立宿主显式传导航、热键中心、岛、偏好域和窗口激活状态。
  保留当前表单和最近隐藏的一张，回访保留滚动位置。切到普通页只留最近一张。隐藏 30 秒、关窗、最小化、功能开关或插件列表变化时淘汰隐藏页。窗口缩放只排当前页。
  隐藏不会可靠触发 `onDisappear`。录制键盘和鼠标按键时登记退出动作，切走同步移除监听、恢复热键。只清页面自己的焦点，保留侧栏和搜索框焦点。列表的偏好通知、预览、分批补组跟着可见性，回访补读偏好。系统管理的 `@AppStorage` 仍可能更新。
  复测同上，开关换成 `cache`，在完整设置窗里比较首次、强制淘汰和命中，记录主线程用时和进程物理内存。换成 `hosts` 单测不带侧栏和工具栏的两张完整表单，未激活。
- **访达右键首次进入和提醒详情（第三轮，2026-12-15）**。`LaterSections` 到该批才调用内容闭包。访达的扩展开关、自动化授权和 iCloud 状态在后台串行读，窗口重新激活时刷新，切走后丢弃过期结果。没读到状态时显示进度，不主动请求授权。添加 App 菜单的候选项另在后台查询，只把名称和标识符交回主线程。
  提醒只有一层详情，按 `path.last` 切换列表和详情，按提醒 ID 隔离草稿。沿用窗口工具栏的返回按钮，先退详情再退插件。首帧可编辑标题、说明，随后依次补时间、提醒方式、声音和删除。搜索和辅助功能仍一次建全。
  用 `pages` 对比首帧、之后最长一轮和总忙碌时间。换成 `routes` 让当前系统可见的每个设置页各打开两遍，再逐个进入并退出子页、插件介绍和代表性详情，核对路径与窗口标题。屏外测试使用临时偏好和示例数据，不启用插件。
- **访达右键的后续排版、命令和别名、连续切页的内存（第四轮，2026-12-15）**。SwiftUI 能在布局中启动任务，单靠 `Task.yield()` 仍会把两批挤到一起。补组前先等主跑环本轮进入 `beforeWaiting`，再等 16 ms。访达读到系统状态时先只补少量菜单项，两个可排序列表各自一批。
  命令表沿用系统分组表单，按固定的行 ID 追加编辑框、快捷键和开关。筛选、别名查重始终覆盖整张表。⌘K「改别名」直接建目标行，读屏和未激活时全部建好。
  上述 `PolishProbeTests` 开关换成 `interactions`，传未注册的热键中心和 8 条示例脚本，分开看首次和再次提交、后续 1.2 秒内每轮的开销。不要和没有录制框、空脚本库的 `routes` 直接比。
  连续切页的测试在一个长调用里跑嵌套跑环。默认长测按次排空自动释放池，避免临时对象堆到整场结束。用 `memory`（共用池）和 `pooled`（每次切页排空）对照，各在独立进程跑两轮，每轮重新建窗、20 页各看两遍、关窗并检查窗口和内容视图的弱引用。进程物理内存包括框架缓存和分配器留存，不能按单页或隐藏宿主归因。
- **命令表整页就绪和补齐时的停顿（第五轮，2026-12-16）**。首屏仍建 7 行，余下均分，每批最多 8 行。36 行的表按 7、8、7、7、7 出现，省去为最后一行单独重排。命令页每批之间分两次等跑环进入 `beforeWaiting`，每次再等 3 ms，给原生输入框留一轮处理后续排版。其他页仍等一次、16 ms。整页补齐后解除行数限制，脚本库晚到也能看到末行。
  单行按快捷键录制框的高度预留空间，有自定义图标或没有录制框时按内容测量。脚本图标失败提示和快捷键报错保留，内置命令省去脚本专用的交互。
  `interactions` 同时记录从推进到所有示例别名输入框都出现的时间（含批间等待）。与首帧同步提交、随后最长一轮和主线程总忙碌分开看。改前改后用同一个探针交替跑。`SettingsListTests.commandBatchEditors` 验首批、编辑焦点、脚本库刷新和 ⌘K 直达。
- **启动器命令页首帧和后续补行（第六轮，2026-12-16）**。命令表仍在 `SettingsNavigation.path` 里，由启动器栈的根视图直接切换主表和命令表，复用设置窗的返回项。其他路径仍由原栈推进。主表的滚动位置在切换前记下，返回时恢复，有搜索目标就让搜索定位。用 `SettingsListTests.launcherCommandRoutes` 验工具栏、位置、⌘[、直达改别名和从脚本指南逐层返回。
  命令页给表单预留页头以下全部空间，让栈按外框量尺寸。首屏仍为 7 行，余下每批最多 6 行，36 行的表按 7、6、6、6、6、5 建好。两次等跑环结束后各让出 2 ms，其他页仍等一次、16 ms。用第五轮同一份 `interactions` 探针交替测，逐轮核对 36 个编辑框全部就绪的时间，避免只靠多分批次降低单次停顿。
- **命令表补行和侧栏布局警告（第七轮，2026-12-16）**。首屏和补行的数量、等待时间沿用第六轮。每张分批表单各有一份可观察的进度，分组只读它的值，正常补行时不再逐次替换整个表单的环境值。直达、辅助功能和未激活时首帧仍显示完整内容。命令行由 `CommandColumns` 按右侧固定列宽给名称分配剩余空间，脚本错误说明按内容定高。别名和开关各读各自的偏好，没设置时直接用默认值。
  `SettingsListTests` 里两项侧栏测试原本直接把 `NSHostingView` 挂成窗口的 `contentView`，首次显示会报布局重入。单关尺寸协商仍复现。换成正式窗口的 `NSViewController.windowContent` 后消失，标题栏样式、起始页有无独立缓存都不影响结果。侧栏的高亮和选中时序照旧测试，单独复查日志有无 `laid out reentrantly`（这条警告不会使测试失败）。
- **命令表补行和动画表情解码排查（第八轮，2026-12-16）**。继续用系统分组表单、原来的行 ID 和快捷键录制框。别名和启用列用 `NSViewRepresentable` 直接托管圆角 `NSTextField` 和 `NSSwitch`，沿用焦点绑定、偏好和冲突提示。开关在 SwiftUI 环境给 `.mini`，只在 AppKit 里设尺寸会被覆盖。显示「我的脚本」空组和新建提示时，首批建 6 行，其他情况仍建 7 行。其余每批至多 5 行。8 条自带脚本加 28 条内置命令时，首批 6 行，随后六批各 5 行。列布局直接给出别名宽度，输入框高度和开关大小取原生控件的固有尺寸。批间仍等两轮、每轮让出 1 ms。只缩小批量会多排一次，验收同时看 `interactions` 的首帧、最长一轮、随后累计忙碌和 36 行就绪。用 `commandBatchEditors` 核对默认高度下空组后的第 7 条在屏外、直达后真实编辑器焦点、开关尺寸、读屏标签和偏好写回。
  macOS 27.3 的设置路由测试里，状态屏、提醒的 HEICS 动画表情会报 `CMPhoto -16990`。独立进程只用 ImageIO 创建后续帧图像也能复现，7 个内置文件共 403 帧都能画出来。保留原有可取消的后台解码和系统日志。`StatusScreenTests.emojiResourcesDecode` 对照源文件帧数并检查每一帧有可见像素。

### 设置改版（2026-11-18，进 0.10.1）

用户 11-18：系统设置停在鼠标 / 触控板设置上有动画演示；设置越来越乱（0.10.0 设置 20 页、约 210 个控件，刘海岛一页 36 项，
说明文字比控件多）。拍板页 https://claude.ai/artifact/D9c7Nf6kq2vk7TLexR61iU（S1–S11 + 每页附表）用户「两页都按推荐」；规格
`build/research/settings-redesign-2026-11-18/SPEC.md`（逐行去哪、通用件、说明文字表、悬停预览、6 批）。规格里留的三个问题用户定了：
英文单词发音合成**四项**（真人 / 系统声音 × 美音 / 英音：原来的美音 / 英音也管系统声音）、启动器「脚本命令」推进子页、恢复默认不碰会删数据的上限。

- **S1 三层**：每页外面只放常用的；一组 4 项以上或本身是一组状态的推进子页（`SettingsSubpage`）；一年改一次的进页底「高级…」表单。
  子页：通用 › 权限 / 同步 / 备份与导出导入，截图 › 截图历史，翻译 › 查词与朗读 / 翻译历史，启动器 › 脚本命令，便签 › 屏幕边缘，
  刘海岛 › 快捷动作 / 正在播放 / 日程与月历 / 音量与亮度 / 专注模式 / 系统提示。「高级…」：通用、剪贴板、截图、录制、翻译、启动器、刘海岛。
- **S2–S4**：通用、截图、便签、刘海岛改成自己的 `NavigationStack`（页头画在栈里）；各页按附表挪行（截图历史、翻译历史这类管数据的子页功能关着也能进）。
- **S5 说明文字**：行副标题一句、细节进行尾 ⓘ（`InfoButton` / `SettingRow`）、一组的说明进组标题 ⓘ（`InfoHeader`）；页脚只留要授权、
  会删数据 / 不能撤销、文件不加密（mac-whisker/settings.md「设置页的说明文字」）。
- **S6 合并三对开关**（「自动清空普通历史」「悬停时识别」「英文单词发音」）：读写原来两个键、只写变了的那个；偏好键一个都没改名。
- **S7 S8 搜索落到行、面板直达**：`SettingsIndex` 登记每一行；侧栏「设置项」一组；`showSettings(_ item:)` 推子页 / 开表单、滚过去、描边两秒。
- **S9 恢复默认 + 撤销**：子页、「高级…」各一个；不碰功能开关和保留天数、图片占用、截图历史的两个上限、翻译历史条数。
- **S10 悬停预览**：`SettingsPreview.swift`，首批三个场景（截完图放哪、挤压弹开、刘海岛五样），只在停着、设置窗在前台时演；
  ponytail：只认指针，键盘焦点落在那一行的控件上不演（要给每种控件挂 @FocusState，等有人要再加）；停着时的 CPU 没在真机上量。
- **S11 页头那一句**：`SettingsPage.summary` 每页一句说这页管什么。
- 抽字的两个坑（这次碰到的）：可选的 `LocalizedStringResource?` 参数里写三元式，第二个分支抽不进目录；`switch` 当表达式用时里面的字面量也抽不进——
  都先算成不可选的属性 / 写 `return`；`macos/sync-strings.sh` 之后看有没有 stale。
- 新功能标记（`WhatsNew`）这次没挑：搜索落到行、悬停预览都没有单独的入口（同多语言 0.10.0 的取舍），发版时再定。
- 分 6 批做，每批一个提交、一名独立评审、全量单测（Dev 偏好 md5 前后一样）、中英浅深截图；第 2 批做完停下来给用户看截图，点头再往下。

- 2026-11-27 产品体检 B5：剪贴板、启动器、翻译、截图、录制五个功能页第一组（「启用…」下面）加一行「快捷键 ›」，行尾是这一族主快捷键的键帽（只读，`HotKeyAction.primary(of:)`：快捷键页里这一族排最前的那一项；没设就不画），点了换到快捷键页、滚到那一族那一节、节标题描一圈强调色两秒（`SettingsNavigation.focusedHotKeys`，同「全部插件」的 focusedPlugin）。录制框只在快捷键页（不在两处各放一个）；功能关着时这一行变灰（快捷键页上没有那一节）。插件页没加：启动台、没刘海时的刘海岛第一组已经是录制框（A4），别的插件以后再看。翻译页页头「怎么弹出来」没删：说的还有复制即译和浮窗位置。
- **2026-11-27 产品体检 第 7 批 少写字与视觉对齐**（L1 L2 V1 V2 V3 V5 V6 V7 L4；用户的两条界面原则「少写字，让界面自己说话」「视觉对齐」）：
  - **L1**：拍板时列的 21 条重说标题的行副标题，对着现在的代码还剩 18 条（复制即译第 4 批改成三档选单、提示停多久 / 全屏时藏起来第 1 批挪到
    通用「提示」时已经没有了），全删；「显示透镜」改名「选中时原地展开预览」（搜索索引、英文跟着改）。mac-whisker/settings.md 补「标题说清了就不写副标题」。
  - **L2**：页头那一句（`SettingsPage.summary`，变成可选）只留刘海岛、状态屏、程序坞预览、App 快捷键、键位映射；别的页页头只有色块 + 标题、
    竖向居中（页头高还是色块的 40，上下边距不用动）。「高级…」表单的页头不再配一句话（`advancedSheet` 去掉 summary 参数）。
  - **V1 V2 V3**：`Style.opticalOffset(符号, size:)` 一处给出不对称符号该挪多少（播放 +三角宽 0.1、上下首 ±双三角宽 0.055、实心喇叭约 +0.5、
    存储往上 0.5，取到 0.5 点）；SwiftUI 用 `.offset`，AppKit 栏按钮用 `barButton(shifted: true)` 建的 `ShiftedBarButton` + `imageShift`（`BarButtonCell` 画图时挪，分层、着色不变；
    只给要挪的那几颗——格子一换，不挪的钮也会差 1 级灰，截图自检里整排标注工具栏都差过）。
    用在视频卡播放钮、刘海岛播放卡三颗和换歌方块、耳朵悬停的播放、录制条暂停后的「继续」、长截图「自动滚动」和它的存储钮、缩略图矮卡的存储、
    翻译的三个朗读按钮（`SpeakerLabel`）和读音小喇叭。屏外量（墨迹重心离容器中心）：翻译浮窗的星 +0.46、翻译历史的收藏标记 +0.50 都不超过 0.5，不挪；
    矮卡存储 +1.58、长截图存储 +1.62，往上 0.5。
  - **V5**：引导第三屏键帽贴齐行右边，✓ 出在键帽左边、不再预留 20 宽的空列。
  - **V6 没做成**：拍板的做法是文字列挂 `.alignmentGuide(.listRowSeparatorLeading)`。屏外实测（macOS 27）：有序列表（List）本来就从文字列
    画起；分组表单（Form .grouped）不认这条对齐线——挂在文字列、整行（+ 偏移）、Label、LabeledContent 上，线都从行首（图标左边）画起，
    插件页、权限、快捷键页逐像素没变。要做只能 `.listRowSeparator(.hidden)` 再自己画发丝线（行的上下内边距由表单给，线的位置得对着量）。
    2026-11-30 用户看过对比图（`build/V6-分隔线对比-*.png`，差的只是每条线左边约 38 点）后定**不改**：自己画要接管十来类列表的首尾行、展开、
    悬停，以后新行都得记得套，还丢掉系统表单样式的更新。以后升 Xcode 时再试一次系统认不认这条对齐线，认了就一行改过去。
  - **V7**：启动器底栏的种类色块放进 24 宽的格子、间距 10（中心 28、字从 50 起，对上结果行）；搜索线的线头定宽 22 + 4 → 20 + 6，
    符号中心 29 → 28，输入框位置不变——剪贴板的行图标列也在 28，一起挪。
  - **L4**：插件介绍页最上面一块现成的小预览（都是 120 高）：刘海岛 = 悬停舞台「点刘海打开」一幕（进页就一直演）、状态屏 = 缩小的「马上回来」告示（表情会动）；
    「能做什么」里预览演了的那条删掉。程序坞预览、便签那一叠没有摆出来的预览件，不放。
  - 手测 `HANDTEST.md`「产品体检手测」。

### 剪贴板图片行（2026-11-20，下一版）

用户转来的建议：剪贴板面板里的图片只有 24 pt 的小缩略图、太难认，能不能默认展示出来。先只评估（对照、两种尺寸的内存实测、
可交互示例 https://claude.ai/artifact/2U4gjzompxzB14rQgDdEVM），用户「按推荐做，再加个是否直接预览图片的开关」。

- **图片行**：图片条目 64 高，图标块换成来源 App，标题那一格是 48 高、按比例（宽 0.75–5 倍高）从顶上裁的图 + 宽×高；
  选中时同一张在原地长到 108 高（同原来透镜里的图），透镜只剩元信息行（146 = 8 + 108 + 22 + 8）。文字条目不变。
  规格在 mac-whisker/clipboard.md「列表」「透镜」，缓存在 mac-clipboard §1「缩略图缓存」。
- **开关**：设置 › 剪贴板 › 高级「列表里直接显示图片」（`Prefs.clipboardImageRows`，默认开，注册了默认值、跟着设置导出）；
  关掉 = 原来的 24 pt 小方块 + 透镜里的图。
- **内存**（独立探针，100 张常见比例的 PNG 屏外画过一遍，两遍一样）：行图标 +18.4 MB、图片行 +27.5 MB，多约 9 MB；
  行里的缓存加了 16 MB 的 cost 上限（按张数 300 的话最坏约 34 MB）。生成用时不变（慢的是解码原图）。
- **不做**：「图片」筛选下的网格（键盘、透镜、多选、拖动都要另一套，收益只在先筛到图片时）、图片显示大小的档位
  （一个开关够了，有人要再加）。Windows 版同样是 24 的小方块 + 108 的透镜，跟着做进下一版 Windows PLAN。

### 剪贴板置顶和卡片样式（issue #88，2026-12-10，0.11 之后那一版）

外部用户要两样：底部横排卡片（「类似 Paste」）、条目置顶。增量拍板页 https://claude.ai/artifact/WGhL73FjnSfRDSeKi68Bwh
（卡片沿用 11-24 那张页 https://claude.ai/artifact/1y5nW2ivtvUzz1Aaf2enS2 的 19 项，只问这两周变了的 K1–K4、和 Paste 对照 S1–S3；
置顶 P1–P4；W1–W2），用户「全部按推荐」。五批：置顶 → 面板和卡片 → 键盘多选顶栏 → 往上长的菜单和对话框 → 收尾。

- **置顶 = 收藏的一种排法**（P1–P4）：⌘K / 右键「收藏」那一节「置顶」「取消置顶」，不设快捷键（⌘P 是固定面板）、不加设置。
  库里 `clips.top_at`（置顶的时刻，空 = 没置顶；同 `keyword` 不升 `user_version`）。**置顶的一定是收藏**：置顶时顺手收藏，
  取消收藏（⌘D、同步那边不再留着、同正文合并）就清掉 `top_at`（守在 `ClipboardStore.update` 和 `applySync` 里；迁移里清掉
  旧版本取消过收藏的），取消置顶仍是收藏。保留天数、清空、每日备份都不用改（收藏本来就留下）。列表里（全部、收藏、收藏夹筛选、
  搜索结果都一样）命中的置顶条目在最上面一组「置顶 · N」（`ClipboardPanelModel.toppedFirst`、`daySections(topped:)`），
  先置顶的在上；⌘1–9、打开时的选中照看到的顺序。只剩片段时不排。**只在这台 Mac**：不同步（同步记录多一个字段会让还在旧版本的
  电脑把剪贴板这一类整个停下来）、不导出；库的每日备份里有。启动器 cb、`{clipboard:N}` 照旧按时间。不设上限。
- **卡片样式**（K1–K4、S1–S3，沿用 11-24 那张页的 19 项）：设置 › 剪贴板「面板样式」（列表 / 卡片，缩略图选项，默认列表；
  选卡片时「面板位置」「面板大小」变灰、页头预览画底部一排卡）。另一块 `OverlayPanel(bottomSpanning:)`：鼠标所在屏可见区底部横跨、
  从底边升起、不能拖；和列表共用一个模型。卡 236 × 248，色带是来源 App 的颜色压低饱和度（S2），置顶的在最前、隔一道竖线（K3）；
  收藏夹做成顶栏标签（S1，放不下收进「更多 ▾」）；键位 ←→ 换卡、⌘←→ / ⇧Tab 换标签、⌘↑↓ 到头。⌘K / 筛选 / 收藏夹列表往下落在卡上，
  对话框让面板一下子往上长、关了缩回（K2：不要 11-24 的常驻透明点穿区）；⌘Y 大卡从卡长出来、摆在上面。
  Windows 先不跟（K4），MAC-DIFF 等 Windows 那边补。规矩在 mac-clipboard §4「卡片样式」、mac-whisker clipboard.md「卡片样式」；
  11-24 的调研和量测在 `build/research/clip-shelf-2026-11-24/`（用户 Xcode 检出里，只读）。
  内存（2026-12-10，第 5 批，-O、屏上透明度 0.05、4951 条里 150 张 1200 × 800 的图、链接预览关着，同 11-25 的量法；
  临时探针没进仓库，在会话共享笔记 issue-88-probe/）：卡片呼出后 155–157 MB（11-25 原型 149–153，同一批数据的列表今天 149–151），
  快翻过前 600 张 199–207，收起后空闲回收那几下 103–110（列表 115–117）——比列表多几 MB，回收后不比列表多留。

### 美化与提速（外部反馈，2026-11-23）

外部用户只说「UI 可以更美化一些，还有些卡顿」。先自己体检（-O 构建、面板真上屏量主线程，`sample` 拍原因；27 上屏上抓真玻璃的
「透明」「着色」两档），拍板页 https://claude.ai/artifact/QVaU65sZ6qmawDLtsLwey8（P1–P8 卡顿、V1–V8 美化），用户「全部按推荐」，
P8、V8 以后。材料（追问稿、实测报告、sample、对标、图标样稿）在 `build/research/polish-2026-11-23/`。在 polish-wip 上串行五批（图标挑定后另一批进包），
一批一个提交；量测探针 `KittyToolsTests/PolishProbeTests.swift`（用法在文件头）前后各跑一遍、基线和改后交替两轮。
手测在 HANDTEST「美化与提速手测」1–56。更新日志等发版时写（没改版本号）。

| 批 | 提交 | 条目 | 结果（M3 Air 60 Hz、-O、屏上） |
|---|---|---|---|
| 探针 | `0ae5c297` | — | measure / capture / glass，loop 模式给 sample |
| 1 玻璃与对比度 | `400126ea` | V1–V5 | 26 起面板玻璃垫底（`Style.panelUnderlay`）、⌘K 菜单 / 对话框 `floatingSurface`、`metaText` / `noteText`、吸顶标题；「透明」档选中行标题 2.3 → 5.1:1，次要文字 1.6–2.6 → ≥ 3.2:1 |
| 2 三个小提速 | `30bed0e8` | P4 P6 P7 | 启动器搜索本身 12–15 → 5–7 ms（每字同步仍 22–33 ms）；开机闲 3 秒预排，第一次呼出启动器 155 → 39–53 ms、剪贴板 5000 条 102–156 → 48–56 ms（+13 MB）；设置「看过的页留着」量过不划算、没做，通用页再换回 224–243 → 182 ms |
| 3 剪贴板列表 | `98621c58` | P1–P3 | ↓ 14.8 → 8.3 ms；滚动 600 步里超过 16.7 ms 的 100–129 → 26–40；打字每字 55–94 → 32–61 ms；三项目标（6 / 8 / 16 ms）都没到 |
| 4 翻译流式 | `686d2bf7` | P5 | 等结果时 16.5–18.9% → 0.0%（动效换 CALayer）；三卡出字 49% → 44%，目标 15% 没到 |
| 5 翻译减粉 + 图标样稿 | `5a937500` | V7（V6 样稿） | 原文框点进去才亮焦点环、「自动」灰字；`.icon` 三个变体的样稿（挑图页 https://claude.ai/artifact/U119QQwH4VFx8A69JqGhJc），用户 2026-11-24 选 A（品牌粉 + 奶油卡片） |
| 6 图标进包 | `1a801cfc` | V6 | A 进包：`brand-icons.swift` 直接写 `Resources/AppIcon.icon`，`Base.xcconfig` 加 `ASSETCATALOG_COMPILER_STANDALONE_ICON_BEHAVIOR = all`；菜单栏彩色图标和设置「关于」那一行改读固定的 `ColorIcon16` / `ColorIcon20`（不再取 `NSApp.applicationIconImage`）；平面 PNG、StatusIcon、DMG 背景逐字节不变 |

跨批的结论（别重查）：
- **剩下的卡在 SwiftUI 本身**：剪贴板 ↑↓ / 滚动剩的是焦点链（`FocusBridge`）、新行的手势 / 右键菜单 / 无障碍修饰和排字画字；翻译出字剩的是每次把三张卡的正文整段重排重画（每张 5–6 ms、跟着字数涨）。再往下要换渲染方式（剪贴板换 NSTableView、翻译生成中用 TextKit 追加），另议。剪贴板打完字偶尔一下 80–150 ms，改前改后都有，原因没找到。
- **设置「看过的页留着」试过四种都不比重建快**（时间在露出来那页的排版和 NSTableView 行重建），别再试；细节在 mac-whisker settings.md。设置窗看过各页两遍后 +110–160 MB、关窗不回落（改前就有）：2026-11-24 查了，关掉的设置窗闲下来整个放掉，剩下的是框架一次性的开销和分配器的碎片，见 §10「常驻内存」。
- **剪贴板的行不再是 Button**（每行一个按钮会让 SwiftUI 每次重排整条焦点链）：整行一个 `DragGesture(minimumDistance: 0)` + `allowsWindowActivationEvents`，例外和代价在 mac-clipboard §5。
- 玻璃上系统「次要」层级色的字（启动器副标题、底栏条数）仍只有约 2.4–3.1:1，不在 V3 范围，没改。
- **V6 已进包**（第 6 批，样稿和进包前的说明在 `build/research/polish-2026-11-23/icon/`）：`.icon` 一加，15 上也只能用 Xcode 从它压平的那份（同名 appiconset 被无声忽略，手调的 16 / 32 px 没了；Apple 文档和 actool 实测都是）；appiconset 照旧生成、留给 Windows 的 .ico；26 起 `NSApp.applicationIconImage` 跟着系统图标风格变色，所以菜单栏彩色图标、设置侧栏「关于」那一行和 `StatusItemTests.colorIconIsTheWholeAppIcon` 改读 brand-icons 出的 `ColorIcon16` / `ColorIcon20`（设置 › 关于页的大图仍是 `applicationIconImage`，跟着风格变是对的）。
- **设置窗右栏的 NavigationStack 会把根页多建一份**（2026-12-20 屏外探针 `ZZDupProbe`，没留）：`NavigationSplitView` 的右栏里放 `NavigationStack`，根视图建两份、各自的 `@State` 和 `.task` / `.onAppear` 都跑（多的那份压成约 4 pt 高藏着）；单独的 `NavigationStack`、换成 `HSplitView` 都只有一份。实测藏着那份演示循环时几乎不吃 CPU，只是根上的一次性检查（访达右键页查扩展开没开）多跑一遍，**不值得为它改骨架**；单测在窗口里找表单时要跳过它（`SettingsListTests.launcherCommandRoutes` 的 `form` 只认高 50 以上的）。
- **折叠过的字找子串用 `LauncherMatch.contains`**（2026-12-20）：Foundation 的 `StringProtocol.contains` 逐个字素比、走 `range(of:)`，启动器每打一个字要比几千次，占过搜索的 37%；两边都是 `LauncherMatch.fold` 过的字时按 UTF-8 字节找（`memmem`）结果一样，快 30–40 倍。没折叠的字别用它（大小写、变音符号会照字节比）。

### GitCode 国内分发（2026-11-25）

用户：国内打不开 GitHub，代码已经由 GitCode 镜像 https://gitcode.com/yyandbug/kitty-tools 自动同步，要让国内用户也能下载、App 内更新。
（2026-12-28 起镜像关了，代码改成推送时先 GitHub、后 GitCode，`publish-gitcode.sh` 发版时再补推一遍；mac-native §7。）
拍板页 https://claude.ai/artifact/FHmjtbwYMqFtW6dpoj5Whh（A–E），用户「按照推荐的来」。

查到的（别重查；接口文档 https://atomgit-api-doc.atomgit.com/ 的 14.release，帮助中心的「发行版」「仓库镜像」）：
- GitCode 2026 年改名 AtomGit，`gitcode.com` = `atomgit.com`、`api.gitcode.com` = `api.atomgit.com`。镜像只同步分支、标签、提交，**release 不过去**。
- 匿名下载 `https://gitcode.com/<用户>/<仓库>/releases/download/<tag>/<文件>` → 302 到 `file-cdn.gitcode.com` 带时效签名的地址，不要登录、
  不查来源页、支持 Range；格式和 GitHub 一样。单个 release 的页面是 `…/releases/<tag>`（没有 `tag/`，带了是 404）。
- **没有 `releases/latest/download/<文件>`**：那个地址回的是网页（200 + HTML），所以 GitCode 上的清单挂在固定标签的 release 上
  （mac `macos-update`、Windows `windows-update`）。`releases/latest` 接口默认按「最后改过的」挑，不用它。
- 写：`POST releases`（标签要已经在 GitCode 上）、`GET releases/{tag}/upload_url?file_name=` → 预签名地址 + 要带的头 → `PUT`；
  同名附件再传被拒，换要先 `DELETE releases/{tag}/attach_files/{id}`。附件大小、个数上限文档没写。限流 400 次 / 分。
- Windows 包没有代码签名，更新只信「GitHub 地址白名单 + 同站的 sha256」：接 GitCode 等于多一个信任根，所以先签清单（W1）。
  mac 不受影响：装之前只认本团队签名和版本号。

做法：
- **A1 发布**：`macos/publish-gitcode.sh <tag>…`（做法、令牌、失败怎么补都在它的头部）：GitHub 发完后把那个 release 原样搬过去、换上 GitCode 的清单；
  幂等，重跑就是补发；mac、Windows、表情包同一个脚本。
- **B1 mac 更新**：同时读 GitHub 和 GitCode 的清单，先回来、过了校验的为准（2026-12-14 起再等另一个站 2 秒、取新的，见表下）；下载从那个站下，网络原因没成换另一个站；「打开发布页」跟着它。
  清单里的地址只认 https、本仓库在两个站上的路径（防清单把发布页指到别处）。
- **W1 Windows**：清单用 ECDSA P-256 签名（私钥只在用户的钥匙串），App 写死公钥，GitCode 那份签名对得上才认。
- **C1**：中文 README、官网中文下载页加「国内下载（GitCode）」。**D1**：令牌用户自己建、自己存进钥匙串（`kitty-tools-gitcode`），脚本只读。
- **E1**：动画表情包也搬过去，App 按 B1 记下的站先取。

| 批 | 提交 | 内容 |
|---|---|---|
| 1 | `8d19c396` | A1 + D1：`publish-gitcode.sh`、build-dmg.sh 头部、mac-native §7 |
| 2 | — | B1 + E1：`Updater.Site`、`firstManifest`（两个站一起问；任务组的写法 Swift 6.2 的区域隔离检查器认不出，改成两个主线程任务 + AsyncStream）、`sources` / 下载换站、`Prefs.updateSite`；`EmojiPack` 先找 `Site.preferred`。HANDTEST「GitCode 国内分发」1–6 |
| 3 | — | W1 mac 这一半：`sign-manifest.swift`（CryptoKit P-256，私钥存钥匙串；`selftest` 出的测试向量用 openssl 交叉核过，Windows 单测用同一组）、`publish-gitcode.sh` 给 GitCode 的 windows-update.json 签名。Windows 那一半在 windows 分支 `claude/gitcode-win`（`windows/PLAN-gitcode.md`） |

**先回的之后再等 2 秒（2026-12-14，进 0.11.1）**：0.11.0 发出后、`publish-gitcode.sh` 跑完之前那一阵，GitCode 的清单还是 0.10.6，GitCode 先回的人被告知「已是最新」，开着抢先体验的人另读 GitHub 的 release 列表、看得到 0.11.0（用户反馈「只有开抢先体验才收到 0.11.0」）。`firstManifest` 改成：头一份认得出的清单到了，再等另一个站至多 2 秒（`grace`），两份都到取版本号大的；一样新用先到的那份（记下的站照旧是先回的，国内的人记着 GitCode）；另一个站没在 2 秒里回（国内 GitHub 卡着）就用头一份、取消它，连不上会立刻报错的不用等。2 秒：两个站都通时一般前后差不到一秒、从海外连 GitCode 慢一些；国内 GitHub 卡着的人每次检查多等这 2 秒，不等满 15 秒的超时。清单格式不变。单测 `UpdaterTests.newestManifestAcrossSites`。

### 抢先体验与反馈（2026-11-27 产品体检 P1–P3）

拍板页 https://claude.ai/artifact/TuBcxkCrQNbfhfQHnhYNDb「产品与发布」一组，用户「全部按推荐」；2026-11-30 定了 P5（支持作者）这一轮不做、P3 只加「拷贝环境信息」（官网不另写反馈渠道），P4（README / 官网第一句）在 main 分支另做。

- **P1 抢先体验**：设置 › 关于 更新那一组第三个勾选框「抢先体验」+ 一行副标题「先收到还没正式发布的版本」（`Prefs.updateEarlyAccess`，注册默认值 false：用户的选择，同「自动检查更新」跟着导出和同步走；导入的文件会把它从关变开时导入表单橙字说「会打开抢先体验」，`privacyLosses`）。**开关随时会被设置页、同步、导入拨动，一律按当下的开关算**（评审）：发现的那一版带 `Release.prerelease`（API 那条路带出来，清单那份都是 false），关着时预发布当没有（`Updater.counts`：角标 / 菜单 / 底栏的 `nudge`、`install`、后台下载 `prepare`、退出时装不装 `installsPrepared`、检查没查成时留不留）；偏好一变（AppDelegate 的偏好变化通知，同功能开关那条路）`Updater.defaultsChanged` 看拨没拨：关掉就把发现的、下好的、正在下的预发布都扔掉（`dropPrereleases`，关于页回到「检查更新」），开着「自动检查更新」时再按新口径查一次（没开就等用户点）；查的这一阵开关拨了，这次结果不算、按新口径重查（`settledLatest`）；正在装的不管（用户自己点的）。已经装上的不降级。列表里的那一版胜出时不改记着的站（它总是 GitHub 的，国内记着的 GitCode 别被换掉），只有清单那份记。检查的口径（`Updater.latest(earlyAccess:)`）：清单只挂在 latest（正式版）上，预发布只在 API 的 release 列表里，所以开着时清单之外总再读一次列表、连预发布一起挑（`release(from:prereleases:)`），和清单那份取版本号大的（一样新取清单那份：带校验值）；列表没读成（限流、连不上、解不出来）用清单那份，清单也没有才报错。**关着时逐字照旧**（读到清单就不碰 API、列表跳过预发布）。版本比较（`isNewer`）认「-」后缀：同号的正式版比预发布新、后缀按数字比；两边都不带后缀时整串按数字比，和原来一样。验签、版本号核对不变。发法在 `build-dmg.sh` 头部 / mac-native §7：`--prerelease --latest=false`、版本号就是正式版的号、转正式版 = 编辑 release，预发布不跑 `publish-gitcode.sh`。ponytail：GitCode 那边没有预发布，国内打不开 GitHub 的人开着也只收到正式版（要给就在 GitCode 另挂一份预发布的清单、一起问）。
- **P2 闪退之后**（`App/CrashReport.swift`，`AppDelegate.offerCrashFeedback`）：启动 8 秒后（错开「已更新到」那座岛、不挡启动，闪退后马上重开时系统写报告的那几秒也等到了）看 `~/Library/Logs/DiagnosticReports` 里名字是「<本进程名>-….ips」、改过的时刻比上次看的晚（`Prefs.crashReportsCheckedAt`，这台电脑自己的、不注册默认值；没有 = 第一次，只记时间不问）的，最多读最新的 5 份：头一行 JSON 的 bundle id 是本 App（Release 和 Dev 各认各的）、`bug_type` 是 309（崩溃）、不是识字子进程（父进程是本 App）的那份就算。岛上一句「上次意外退出了」+「反馈」（打开类，最近的提示里也点得到）：先在访达里选中那份报告（附不附用户定），再打开「反馈问题」那个新建问题的页面，标题带异常，正文是环境信息 + 异常和闪退的那一版 + 崩溃线程前 10 帧（镜像名 + 符号或偏移，只有镜像名、不带路径；一帧最多 140 字）+ 一句「改成 .txt 就能拖进来」（GitHub 不收 .ips）。网址超过 6000 字时帧从后往前砍（`AboutTab.maxURLLength`；GitHub 新建问题的网址 8 KB 左右就不收），查询串里的「+」编成 %2B（GitHub 当空格）。不自动上传、不读别的 App 的报告、不带报告里的 asi（Swift 的 fatalError 文字可能带数据）。第七轮体检 U5（2026-12-07）：岛上正挂着带按钮的提示（`Island.showsActions`）时等它走了再问（每秒看一次、最多 30 秒），不顶掉它；更新记着的站是 GitCode 的（`Updater.Site.preferred`，多半打不开 GitHub）按钮换成「拷贝崩溃信息」：同样在访达里选中报告，标题 + 正文（帧不砍，`AboutTab.crashText`）经 `Paster.write(string:record: true)` 写进剪贴板。2026-12-28（一份诊断包里四条全是单测崩的）：单测宿主（报告的镜像里有 XCTestCore）崩的不算，Dev 版不再误报；前 10 帧全是系统的时候再补往下第一处本 App 的帧（带原来的序号）；诊断包的 `crashes.txt` 每条带闪退的时刻，能对着日志看。
- **P3 拷贝环境信息**：关于页「反馈问题」旁边「拷贝环境信息」，`Paster.write(string:record: true)` + 岛上「已拷贝环境信息」。内容是 `AboutTab.environment`：版本（构建号、Release / Dev）、芯片、系统、界面语言、开着的功能和添加了的插件（写 id，不跟界面语言变）；不带路径、用户名、密钥、服务地址。「反馈问题」和 P2 的「反馈」预填的是同一个函数拼的。
- 手测 `HANDTEST.md`「产品体检手测」68–75。
- **2026-12-17 起 P1 改成测试版频道**（下一节）：上面「列表里挑预发布」「`-` 后缀」「转正式版」那一套不用了。

### 测试版频道（2026-12-17，P1 抢先体验的第二版）

用户要「市面上那种测试版：一天可能发很多个版本，用户开启了就能收到」，问「是不是业界标准，不是就改成标准」。对照 Sparkle（Mac 上
自己分发的 App 几乎都用它）和 electron-updater：频道分开（每个频道一份清单，测试版用户两份都读、取新的）、测试版放在一个固定的
release 上覆盖、一条命令发、测试版用户查得勤、关掉不降级——原来的「预发布挂在 API 列表里、版本号带 `-beta` 后缀、转正式版」
只做到一半：同一个号一天只能发一次、每天才查一次、发布页被刷屏、还要读限流的 API。版本号的标准两家不一样（Electron 用 semver 的
`-beta.N`，Apple / Sparkle 用单调递增的构建号），原生 Mac App 跟 Apple 的。

- **构建号**：`build-dmg.sh` 每次打包把 `CURRENT_PROJECT_VERSION` 换成打包时的 UTC 时刻「年月日.时分」（`20261217.0630`，Apple 要求的
  一到三段数字），清单另带 `build` 键（只加新键，旧版本照读）。`Updater.isNewer` 先比版本号、一样再比构建号，哪边没有就当一样
  （0.11.1 及以前的包都是 1、老清单没有）。同号的正式版比它的测试版晚打包，所以也比它新：测试版没有「转正」，照常发正式版就行。
  装前除了版本号也核构建号（`isGenuine`）。
- **测试版清单**：固定标签 `macos-beta` 的 release（预发布、不标 latest），`macos-beta.json` + `Kitty.Tools_beta_arm64.zip` / `.dmg`，
  每版覆盖（包先传、清单最后换；下着上一版的包时被换掉的，sha256 对不上，下次检查再来）。清单和正式版的同一个格式，另带
  `commit`（下一版测试版拼「改了什么」的起点）；测试版清单必须有 `build`。`Updater.latest(earlyAccess:)` 开着时和正式版的两个站一起问，
  取新的、一样新取正式版；正式版那头一个都没问到（限流）时有测试版就不报错。API 列表里的预发布一律跳过。关着时逐字照旧。
- **多久查一次**：开着抢先体验 4 小时，关着一天（`Updater.interval`）。定时任务每半小时醒一次看到没到点（上次查成的时刻
  `checkedAt`，谁点的都算），所以拨了开关马上按新间隔算、合盖醒来到点的马上查；没查成的照旧半小时后再试。
- **界面**：测试版写成「版本号 (构建号)」（`Release.name`：岛上、关于页、菜单、底栏、菜单栏角标的提示），跳过、提示过也按它记——
  同号的测试版一天几版，按版本号记会跳过一版连带跳过后面的。测试版包的 Info.plist 有 `KittyUpdateChannel = beta`
  （`KITTY_UPDATE_CHANNEL`，`build-beta.sh` 给），关于页的版本胶囊写「版本 0.12.0 (20261217.0630)」，环境信息写 Beta；正式版照旧只写
  版本号（2026-12-11 用户要求去掉构建号）。「抢先体验」的副标题改成「先收到测试版，一天可能有好几版」。
- **发法**：`macos/build-beta.sh`（工作区要干净；版本号用 `MARKETING_VERSION`、不写 changelog.json；构建号同一分钟只能一个；
  「改了什么」是上一版测试版以来 feat / ui / perf / fix 提交的标题（按这个顺序，新功能在前），接成一句，App 显示第一句的前 160 字；发布页列全）。只出 arm64，
  不上 GitCode（ponytail：国内打不开 GitHub 的人开着也只收到正式版；要给就在 GitCode 再挂一份测试版清单、一起问）、不更新 Homebrew。
  `DRY_RUN=1` 只打包不传。
- 不做：分阶段推送（Sparkle 的 phased rollout）、测试版自动打开抢先体验（手装测试版 DMG 的人要自己勾）、CI 自动出包（签名证书只在
  本机钥匙串）。
- 手测 `HANDTEST.md`「测试版频道」。

### 截图工具栏能拖开、能临时藏起来（issue #65，2026-12-03）
- 外部用户：全屏或上下占满整屏截图时，工具栏盖在选区里挡内容、那一块也没法标注；希望能拖开、能临时隐藏。拍板页
  https://claude.ai/artifact/Sfi2Wd2CUXrwpgfRrggC3d （A1–A6），同日用户「全部按推荐」。对标：系统截图（⌘⇧5）的栏能拖、不跟选区；
  开源 macshot 有同样的请求（它的 #490），只加了「设置里整个藏掉工具那一条」；eSearch 右键拖；CleanShot / iShot / Snipaste / PixPin
  公开资料里没查到。分支 `claude/issue-65-toolbar-drag-5a823a`（从本地 macos a9220575 切出）。
- A3 放旁边：`SelectionView.toolbarPlacement` 在「下方 → 上方」之后、「进选区」之前加一档——旁边放得下整条（栏宽 + 两边各 10）
  就放旁边、和选区底边对齐（选区没到屏幕底就对齐选区底边），靠右先试右边、居中先试空得多的那边，从底边长出、锚点对着离选区近的那头。
  录制条（tray 0）和录制 HUD 的摆位（`RecordingHUD.origin`）同一个函数，一起放旁边；标注遮罩的图只占可见区 78% 高，上方总放得下，
  不受影响。托盘横向夹在栏那一侧（`placeBars` 的 lane：栏在选区里夹在选区里、在旁边夹在那一侧、否则屏内）。真全屏照旧进选区底部。
  加把手后栏约 757 宽：14 寸 MacBook Pro（1512）半屏宽的窗口差一点、照旧进选区。
- A1 / A2 拖：栏最左头一个把手（`BarGrip`，两列三行 2 pt 圆点，白 0.40，10 × 32，只在截图框选的 `EditorToolbar(mode: .capture)` 里）；
  把手和栏上没按钮的地方（按钮间隙、两头、分隔线）本来就不接按下、顺着响应链落到遮罩（原来 `isOverBars` 直接 return），现在按下是
  `Drag.moveToolbar`，按钮照常自己接点按，所以不和画标注、挪选区、点按钮抢。拖到的左下角记在 `SelectionView.toolbarOrigin`（只管这一个
  选区：挪选区、改大小不跳回去，挪选区时照旧淡出再在原处长出来；`isAdjusting` 变 false（重新框、右键回到待选）和 `select`（D、单击窗口）
  作废），摆的时候夹在屏内 10、取整（`draggedToolbar`，纯函数），托盘叠在离选区中线远的一侧；双击空白处 / 把手回到贴着选区。光标：
  没按钮的地方张开的手、拖着握拳（`EditorToolbar.isBlank`）。拖动只在这块屏里（每块屏一个遮罩）。不记到下次、不加设置项。
- A4 藏：新的截图快捷键 `ShotKey.hideBars`（默认 H，`shotkey.hideBars`，设置 › 快捷键「截图时：出图和操作」自动列出、速查表「截图 · 框选」
  一行；加在枚举末尾，0.10.5 及之前的导出 / 同步不认、原样忽略）。按了 `SelectionView.barsHidden` 切换：工具栏、样式托盘、尺寸胶囊藏起
  （选区的框和手柄留着，框选 / 悬停时尺寸胶囊照常），快捷键照常；藏的那一下 `flashHint`「按 H 显示工具栏」+ 播报，这一次截图里一直藏着
  （重新框也是）。只在截图框选里（`perform` 里 `annotates` 挡着：录屏、截图翻译 / 识字不管）；标注遮罩不接。把手的悬停提示写着键。
- A5 画到栏底下自动淡出：不做。A6 标注遮罩（长截图、截图历史改标注）、截图翻译 / 识字不动；录制条只跟着「放旁边」，不加把手、不接 H。
- 自检：`ShotChromeTests/toolbarPlacementBesideTallSelection()`、`draggedToolbarClampsAndPicksTraySide()`，
  `SelectionInteractionTests/toolbarDragsByGripAndResets()`（事件发给命中的把手 / 空隙、顺着响应链到遮罩，macOS 27 玻璃下实测通）、
  `hideKeyTogglesBars()`；截图自检 `renderOverlay()` 新加 `toolbar-beside`、`toolbar-dragged`、`toolbar-grip`（深浅色）。手测见 HANDTEST
  「截图工具栏拖开与隐藏」。没做：拖到另一块屏、记住全屏时拖到的位置（拍板 A2 的备选）。

### 打码的涂黑（issue #105，2026-12-17）
- 外部用户：打码只有模糊、像素，「矩形 › 实心」是 0.28 的半透明，做不到 100% 遮挡；担心模糊、马赛克被模型反推，账号、号码、
  令牌这类结构化文字尤其。拍板页 https://claude.ai/artifact/FqC26BcvQCpEHpeKd21Trr （D1–D6），同日用户「按推荐做」。对标：CleanShot X
  的打码有像素 / 模糊 / 涂黑；Snagit 的模糊工具有「实色形状」、建议敏感信息用它、自动打码也能用；系统标注的实心形状只是叠一层。
  归类：给已有工具补一种，不加入口、开关（2026-12-15「先打磨」之内）。
- 做法：打码（`Annotation.Tool.mosaic`）加选项 2「涂黑」（英文 Black Out），托盘顺序模糊 / 像素 / 涂黑；固定纯黑（D2：一眼看出是遮掉的，
  不用管打码以前存下的默认红）；`Tool.blacksOut` 认它。画法在 `drawMosaic`：不取冻结帧，四边按设备像素往外取整、不抗锯齿填黑——
  屏幕和导出同一个 draw，导出图里那一块每个像素都是黑的（单测 `blackOutCoversEveryPixelOfTheBox`，2x / 1.5x、小数坐标的框）。
  涂黑时托盘三档灰掉不藏（D3：托盘不变宽），`Style.stepped` 原样返回（滚轮不换档、不记撤销）。
- 放在打码里而不是让矩形能调不透明（D1）：按「打码」这个工具认的保护一起带上——截图历史烧进存下的原图（`bakingMosaics`）、单击窗口
  截图不换补丁（`WindowShot.compose`）、垫在聚光灯下、整块点得中。自动打码用托盘上打码当下的样式（D4），每个工具本来就记住上次的样式
  （D5：第一次仍是模糊）。Windows 跟（D6），mac 这批过了以后在 windows 分支另做。

### 转文字（插件，2026-12-03 立项）

录音、录屏和任意音视频文件转成文字。拍板页 https://claude.ai/artifact/7itoN6UcazacuMNuFNWify（23 项，2026-12-03「全部按推荐」；页面源文件在共享笔记
local_da51f8b6…/transcribe-2026-12-03/decisions.html），三轮实测在 `macos/build/research/stt/`（10-03 旧接口合成音、10-29 真人录音 + 新接口、
12-03 长录音 / 视频 / 格式 / 边录边转 / 人声分离 / 声纹，v2/README.md 有全部数字和重跑步骤）。工作树 `kitty-tools-macos-transcribe`（分支 `transcribe-wip`，从本地 macos a9220575）。

- **拍板要点**：本机识别，macOS 26 起的 SpeechAnalyzer + SpeechTranscriber（T1），只在 macOS 26 起、Apple 芯片上有，Intel / Rosetta 不提供（T2）；
  语言默认翻译的第一语言，转出来像另一种装好的语言时提示「听起来是英文」一键重转（T3）；没装的模型先问再下（R2）；本 App 录的录音 / 录屏 +
  任意音视频（V1），入口：录音卡、视频卡、截图历史、访达右键、拖进转文字窗口、启动器「转文字」（V2）；手动转（T4）；边录边出字（L1，
  录制条上开关、默认关）；录着时大模型跟着改（A1，能开、默认关）；录屏 / 「两者」录音时系统声音和麦克风分开认「我 / 对方」（A2）；
  词表给大模型（A3）；在场多人分说话人第二期做（A4，声纹模型 pyannote 分段 + 3D-Speaker CAM++，要破「只用 Apple 框架」，先拿用户会议录音验证）；
  独立窗口（T5），按识别器的段落、点时间跳播、播到哪段亮哪段（T6）；导出 TXT / Markdown / SRT / VTT（E1）；存在录音旁边同名 .md（T7）；
  做成内置插件（P1）；总结 / 纠错 / 翻译走翻译服务里第一个启用的大模型（S1，默认内置智谱），总结固定结构（S2），窗口里「纠错」（S3），
  长录音整篇一次发（S4），翻译文字稿逐段对照、双语字幕（X1）；Windows 这期不跟（W1，记进 MAC-DIFF）。
- **分批**（每批实现 + 评审 + 一个提交）：1 内核 → 2 插件和文字稿窗口 → 3 入口 → 4 纠错 / 总结 / 词表 → 5 边录边转和我 / 对方 → 6 翻译文字稿 → 7 收尾；
  第二期 8 分说话人。
- **第 1 批（内核）**：`Transcribe/Transcript.swift`、`TranscriptFiles.swift`、`Transcriber.swift`（§4 表）。识别读文件交给 AVAudioFile（读第一条音轨，
  视频也行）；换音轨 / 混在一起先用系统导出另存临时 m4a；分析器 `priority: .utility`、`modelRetention: .whileInUse`；取消让分析器立刻收工。
  文字稿 .md 第一行 `<!-- kitty-transcript v1 locale=… duration=… created=… -->`，总结夹在 `<!-- kitty-summary -->` 里，段落行 `**[m:ss]** 文字`；
  读回来只认标记和时间行（标题、小节名会翻译，不拿来认）。字幕照 Netflix 规范：一条 ≤ 7 秒、中文两行各 16 字 / 英文 42 字符，句末断、
  逗号处攒够四分之一断、停顿 0.6 秒断，按系统分词的边界不切开词，中文末尾去掉逗号句号；重新打开的 .md 没有逐字时间，按字数均分（ponytail）。
  单测 `TranscriptTests`；按需实录自检 `TranscribeLiveTests`（`TEST_RUNNER_KITTY_LIVE_TRANSCRIBE=<文件绝对路径>`）。
- **第 2–3 批（窗口、入口，c669a4a0）**：`Feature.transcribe`（插件，默认不添加，`isAvailable` = `Transcriber.isAvailable`），全局动作「转文字…」
  （加在 `HotKeyAction` 末尾、默认不设键）。`TranscribeCenter`：旁边有 Kitty 写的 .md 直接打开；多选不开窗口、排队转完岛上一起说、「取消」停整批；
  模型没装在窗口里问再下（批量里碰到的开那一个的窗口）；重新转被取消留着上次的。窗口：播放条（AVPlayer，音视频都只放声音）、点时间跳播、
  播到哪段亮哪段、⌘F 查找（空格在查找框里让给打字：快捷键挂在隐藏按钮上、`searchFocused` 时禁用）、导出、换语言 / 音轨重转、拖文件进来、
  几扇窗口错开。入口：录音卡 / 视频卡 / 晾衣绳、截图历史详情和右键、访达右键（访达扩展另读插件开关，选中的都是音视频才出）、启动器；
  录音 / 录屏移到废纸篓时旁边 Kitty 写的 .md 一起移走（`TranscriptFiles.trashSidecar`，只认标记里文件名对得上的）。
- **第 4 批（纠错、总结、词表，77fa49fa）**：`TranscriptAI`；`Zhipu.chat` / `AIService.chat` 从翻译的 `stream` 里抽出来共用（翻译行为不变）。
  纠错：一段一行、行首 `[编号]`，按 `LongText.budget` 分组，回来的按编号对回去；删的、加的字各不超过四成才收（改写、合并段不要）；改过的字
  画品牌色线（只补的标点不画：实测 glm-4-flash 几乎每段补逗号），悬停看原来的，横幅「撤回」/ ✕ 收下。总结：一问一答的示例定格式
  （一句话、要点、待办），实测漏「一句话」后写明三节，没待办仍写「- 无」时出完去掉（`tidySummary`）；太长只发前面 6 万 token 估值、说只总结到哪。
  .md 在别处改过（修改时间变了）先读回来再做；同一份的几次存盘排队；做完、存完才放开按钮。
- **第 5 批（边录边转，b6374f54）**：录制条第五个开关「边录边出字」（`RecordBar.Item.captions`，插件添加着、这台 Mac 支持才有；栏宽跟着变）、
  设置里同一个偏好 `Prefs.transcribeLive`。录屏管线的样本回调（`RecordingEvents.listen`，只多一个 let 闭包）和只录麦克风时另开的 AVAudioEngine（第七轮体检 N8 起换成同一个采集会话里的样本）
  在回调线程里把样本换成 16 kHz 单声道 Int16（分析器的 `bestAvailableAudioFormat` 实测就是它）投出去；**分析器碰到和上一块重叠、往回走的
  时刻整个停掉**（实测 SFSpeechErrorDomain 17），所以交给它之前按采样点对齐、不早于上一块结尾（`LiveInputs`），时间离这次开始算；开录、暂停、
  继续的时刻记进 `LiveTimeline` 换成文件时间。两路各一个分析器：麦克风「我」、系统声音「对方」（只录一路、麦克风没授权时不标）；外放时
  麦克风录到的回声（和对方那句时间挨着、字七成一样）去掉。字幕窗：被录的屏底部的深色 HUD（录制 HUD 同皮肤），不进录像，✕ 只收窗。录完
  存 .md（**[0:12] 我** 正文）；退出、马上点「转文字」都等它存好。边录边改（A1，`Prefs.transcribeLiveCorrect`，默认关，打开时弹框说明、设置导入
  会打开它时列进隐私提醒）：每句定稿连前两句交给纠错的大模型，只认这一句，出错岛上说一声、这次不再发，录完最多再等 15 s。纠错前的字存进
  .md（每段后一行 `<!-- kitty-original … -->`），第 4 批的纠错重开也还标得出来、能撤回。
  ponytail（写在代码里）：录屏管线样本的时刻按主机时钟算，没在真机核对；暂停过的几段没拼成一个文件时文字稿按全程写在第一个旁边；
  两路切句不一样时回声对不上。
- **第 6 批（翻译文字稿）**：工具栏「翻译」：译成第一语言（文字稿本来就是第一语言就译成第二语言），同纠错的分组和编号，每段下面对照；
  .md 里段后一行 `> 译文`；导出多「双语字幕（.srt）」（译文按原文每条的字数分到各条下面，不切开词）和「只要译文的字幕（.srt）」
  （译文按字数均分这段的时间）；「删掉译文」。实测 glm-4-flash 中译英、英译中格式都对得上。
- **第 7 批（收尾）**：「新」标记（插件「转文字」，没添加时在「插件」那一行）先按 0.10.6 写，发版时按真的版本号改（`WhatsNewTests` 会拦）；
  手测在 `HANDTEST.md`「转文字」；Windows 不跟记进 `windows/MAC-DIFF.md`。更新日志等发版时写，草稿：
  「新插件「转文字」（macOS 26 起、Apple 芯片）：录音、录屏和任意音视频在本机转成文字，存在旁边的同名 .md；访达右键、录音卡、视频卡、
  截图历史里都能转。文字稿窗口点时间跳播、查找、导出 TXT / Markdown / SRT / VTT；大模型纠错（改过的字标出来、能撤回）、总结、
  逐段翻译和双语字幕。录屏、录音时能边录边出字，系统声音和麦克风分开标「我」「对方」，录完就是文字稿；还能让大模型跟着改。」

### 按住说话（转文字插件，2026-12-19）

五个新功能拍板页的 N4（2026-12-19「全部按推荐」，V1–V4），分支 `claude/n4-hold-to-talk`（从 `claude/v0111` 54ffe8f1），目标 0.12.0；
手测在 `HANDTEST.md`「按住说话」。

- **拍板**：V1 并进转文字插件（共用识别语言、改错字和词表；同样只在 macOS 26 起、Apple 芯片上有，15 上设置里这一节不出现）；
  V2 默认单独按住**右边的 ⌘**，能换成右 ⌥ / 右 ⌃ / 右 ⇧ 或录一个组合按住，不到 0.3 秒当没按，按着时按了别的键 / 点了鼠标 =
  组合键、作废；V3 松开后粘进光标所在的输入框（同片段展开的粘法）、记进剪贴板历史，开着改错字先改一遍，刘海岛上「正在听…」+ 实时的字；
  V4 按下才开麦、松开 / 作废立刻关。
- **认键**（`Transcribe/HoldToTalkGesture.swift`，纯函数，单测 `HoldToTalkTests`）：修饰键看 `NSEvent.modifierFlags` 里设备相关的
  左右位（IOLLEvent.h 的 `NX_DEVICER…KEYMASK`），连按两下（`ModifierTaps`）、App 快捷键的按住（`ModifierHold`）不分左右、不改它们；
  事件源同它们——全局 + 本地的 `flagsChanged` 监听，只听不拦、要辅助功能授权，不建事件拦截。录的组合走 `HotKeyCenter.holdKey`：
  固定 id 0x7FE 的 Carbon 热键，**全 App 只有它订松开事件**（`kEventHotKeyReleased`），在动作和命令之后注册（撞了是它失败，原因
  `holdFailureMessage` 写在设置那一行下面），跟着 `suspend` / `reload`、按 App 停用里「全部」也停它，`isActive` 算它。录制框
  `KeyTarget.holdToTalk`：规矩同全局动作，不认连按，和动作、命令两边查重（动作、命令的录制框只在按的是录的组合时查它，
  `HoldToTalk.claimedShortcut`）。按着时另挂一个全局监听看按键、鼠标键（作废）；松开时再用 `HotKeyCenter.quiet` 补被别的全局快捷键
  吃掉的键（录的组合不补：按住时它自己的重复按下也算按键）；松开事件漏了由看门狗兜（每 0.25 s 看那个键还按着没有）。
- **不响应**：Kitty 在忙（状态屏、录快捷键、截图框选）、前台 App 停用了全部快捷键——不出声；**录屏 / 录音中**（照录屏录音互斥 C9-a：
  麦克风已经在录）、**安全输入开着**（密码框：按键不经过全局监听，分不清按没按别的键）、没有麦克风授权、语言模型没装——不开麦，
  按够 0.3 秒、没按成组合键的才在松开时岛上说为什么（安全输入那条带「帮我关掉」，同 ⌥ 的那条）。App 快捷键默认也认按住 ⌘（不分左右）：
  按住说话按着时它不弹（`isSuppressed` 看 `HoldToTalk.isHolding`）。
- **开麦和识别**：`MicrophoneCapture` 加了只听不写文件的一种（`start(writingTo: nil)`：会话里只接麦克风和样本那一路，同一个样本队列，
  stop 当场停会话），麦克风照 设置 › 录制 的选单（`ScreenRecorder.microphoneInUse`）；识别用边录边转的 `LiveTranscriber`（只开麦克风
  一路，开起来之前的样本在它的流里攒着不丢；`lingers: true` = 语言模型用完让系统留一会儿），插件开着时先登记好语言（不下载）。
  丢的开头没在开发机上量（不开用户的麦克风）：每次日志里记「按下到第一块声音 N ms」（ponytail 在 HoldToTalk.swift 文件头）。
  **副作用**：按右 ⌘ 做组合键（右手 ⌘C）时麦克风也会开一下、马上关，菜单栏的橙点会闪一下——拍板选了按下才开、不常开，这是代价。
- **出字**：岛上按够 0.3 秒才出「正在听…」（`Island.Content.keepsOpen`：进行中的这一条不缩进耳朵），详情是实时的字、只露最后 18 个字；
  松开「正在出字…」等识别收尾；开着「说完让大模型改错字」（`Prefs.transcribeLiveCorrect`，原来只管边录边改，这次从「边录边转」挪进
  「大模型」那一组，边录边出字、按住说话任一开着才能开）就整段交给纠错的大模型改一遍（同 `TranscriptAI` 的纠错：只认改得不多的），
  10 秒没回、出错都粘原文、岛上说一声。粘：光标在本 App 自己的输入框里直接粘（`Paster.pasteTarget`）；不然同片段展开——存下剪贴板、
  `Paster.write(string:record: true)`（记进历史）、⌘V、1 秒后剪贴板没被别人动过就放回原来的；没有辅助功能授权时留在剪贴板里、岛上说。
- **设置**：设置 › 转文字「按住说话」一节（`Prefs.holdToTalk` 默认关、`holdToTalkKey`、`holdToTalkShortcut`；三个都注册默认值、跟着
  导出导入，**不同步**——要这台的麦克风和辅助功能授权、接的键盘各台不同）：打开时麦克风没问过当场问、不给就弹回去，拒绝过的弹回去并
  打开系统设置那一页（照录制条的麦克风开关）；打开着缺授权时那两行授权挂在下面（插件声明里两项都带 `option: Prefs.holdToTalk`）。
  演示加一段 `TranscribeDemoScene.holdToTalk`；速查表「转文字」一组第一行写现在按哪个键（`HoldToTalk.currentKeyLabel`）。
  导入会打开它（或者会打开改错字且按住说话开着）时进隐私提醒（`privacyLosses`）。截图自检 `SnapshotProbeTests/holdToTalk()`（图以 hold- 开头）。
- 没做：边说边往输入框里打（V3 没选：识别器会改前面的字）、常开麦预录（V4 没选）、按住时显示音量、Windows 版（记进 MAC-DIFF 由编排者定）。
- **独立审查后的修正（同日，13 条）**：跟出字的观察只弱引用识别器（原来每按一次漏一个 LiveTranscriber，单测锁住释放）；睡眠、显示器睡、
  切走用户、锁屏当场作废，按住超过 90 s 作废、岛上说；松开时记下往哪粘（前台 App、本 App 当 key 的窗口），粘之前对不上只复制、
  岛上说回去 ⌘V，输入法正在组字也只复制，粘进本 App 自己的输入框后当场还原剪贴板；本 App 自己发的 ⌘V 不算「按了别的键」
  （`HotKeyCenter.quiet(ignoringOwnKeys:)`、监听里比 OwnKeys）；改错字超时（取消后 for-await 照常结束、交回半截）结束后再看一眼取消；
  **按下后等 0.12 s 才开麦**（这段里按键、点按、滚轮、别的修饰键、指针挪远都作废，麦克风不开——快的组合键不碰麦克风），
  识别器满 0.3 s 才起；作废监听加本地那份和滚轮，修饰键模式下开麦、出岛、之后每 0.25 s 都补一遍 quiet；按下 / 开麦前 / 出岛前 /
  松开时鼠标键都得没按着；录制框查重看按住说话开没开、录的组合不收 ⌘Tab；出字途中关掉收进行中的岛；改错字开着时开关下面橙字说一句；
  看门狗改读 `HotKeyCenter.heldFlags`（系统的修饰键状态，带分左右的位就看右边那一位，录的组合看它的修饰键），不用 `CGEventSource.keyState`
  （头文件没写要不要授权，读不到会把每一段当成松开）。碰系统的几样（开麦和识别、按键 / 指针、往哪粘、粘）换成能注入的闭包，
  单测换成假的锁住「作废的不粘、每条路都关麦」（`HoldToTalkTests`）。开 / 关采集会话仍在主线程上等（ponytail，AirPods 切通话模式会卡一下）。

### 第七轮体检新功能（2026-12）

第七轮体检拍板页 https://claude.ai/artifact/CpwoY1E25m6H5HqCi2c1JG 里的新功能（2026-12-07「全部按推荐」），分支 `checkup7-wip`；
手测在 `HANDTEST.md`「第七轮体检手测」第 5 批（N1–N4）、第 6 批（N5–N7）、第 7 批（N8 起）。

- **N1 剪贴板 ⌘K「转换 ▸」**（对标那类工具通用动作里的大小写转换、改写；第五轮体检 N5 选了以后）：⌘K / 右键第一节（粘贴、复制那一节）
  末尾一行「转换 ›」，一级子列表，照「移到收藏夹 ›」的写法（`actions(for:targets:)` 里 `id: ClipboardPanelModel.transformMenu`，过滤框、
  空结果的字跟着换）。
  转换是纯函数 `Clipboard/TextTransform.swift`（单测 `TextTransformTests`）：大写、小写、首字母大写 | 去掉首尾空白和空行（每行去首尾
  空白，缩进也去）、合成一行（和识字、翻译的接行同一个 `OCR.joinLine`：中日文之间直接连）| 繁体转简体、简体转繁体（系统
  `StringTransform` 的 Hant-Hans / Hans-Hant，没有汉字的不跑）| URL 编码（只留 RFC 3986 的不保留字符）、URL 解码 | Base64 编码、解码
  （认换行折开、网址安全、没补 = 的；先扫一遍字节，有字母表和空白以外的当场返回；普通的词、数字很多也是「合法的 Base64」——评审拿
  词典试出 1330 个词、0–99999 里 1040 个数——所以没补 = 的要至少 8 个字、第一个字后面有大写字母，解出来要是 UTF-8、每个字都像人写的
  （ASCII 能打出来的、西欧带音标的字母、中日韩的字和标点、常用标点；JWT 的 JSON 载荷照认，阿拉伯文、希伯来文、国际音标这类乱码里
  常夹的不收；ponytail：俄文、希腊文的 Base64 也认不出），改完同一本词典 0 个误认）| JSON 排版、压成一行（顶层要是对象或数组；
  **不经 JSONSerialization 写回去**——它把 0.1 写成 0.10000000000000001、1e3 写成 1000、重复的键只留一个、键的顺序也丢了，评审抓到的；
  只拿它验一遍合法，再照原文的字节重排：字符串连转义、数字、true / false / null 原样照抄，只换结构符号旁边的空白，缩进两格、冒号后
  一个空格，空的 {} [] 不拆开；已经排好 / 已经是一行的和原文一样，自然不给。⌘Y 的「美化」只是显示，照旧用 JSONSerialization
  按键名排）。**只列这一条用得上的**：
  解不出来、换完和原文按字节一样的都不列。只对一条文字：多选、图片、文件不给；片段带占位符的不给
  （`{clipboard}`、`{input}`、日期、`{cursor}` 到粘的那一刻才定；ponytail：要给就在 run 里照 payload 先展开再转、接填空对话框）。
  「转换 ›」这一行出不出现不用真转（评审：250 KB 中文转一遍 65 ms，右键菜单每画一行都可能建一次动作表）：不空、不超过 64 KB
  就给（`TextTransform.offers`，Base64 编码对任何字都成立，子列表不会是空的）；子列表**真进去了才算**——`ActionMenu.Item` 加了
  `lazySubmenu`（放在 `run` 后面，调用处结尾的闭包照旧落到 `run` 上），`submenu` 改成现取，「有没有子列表」一律问 `hasSubmenu`
  （⌘K 的箭头、→ 进子列表、读屏、右键菜单都改了，翻译历史、便签的子列表照旧传数组）；算完按条目缓存（连正文一起记，同 linkCache，
  收起面板清空）。ponytail：超过 64 KB 的不给（`TextTransform.maxBytes`；64 KB 中文繁简两遍约 18 ms）。选了一项：换出来的字当新文字粘贴，和 ↩ 同一条路
  （`paste(transformed:)` → `send(_:)`，粘贴的尾巴拆出来共用：收起面板、粘回原 App，自家便签直接 paste、没授权只写剪贴板）；
  记进历史走 `Paster.recordText`（= `Paster.write(string:record: true)` 那一半：暂停记录、剪贴板关着、敏感文本过滤都照它），
  原来那条不动、不挪到最前。⌘K 里没有「按住修饰键只复制」的约定，没加。不做自定义转换、正则。
- **N2 截图历史能搜图里的字**（对标那类剪贴板工具 2025-12 加的搜截图里的字；产品体检 N6 选了以后）：`shots` 表加一列 `ocr_text`
  （照 `window` 那样幂等 `ADD COLUMN`、不升版本，旧版本读写写明列名、碰不到它；NULL = 还没识，"" = 识过、图里没字），`Item.text`。
  截图、长截图识，录屏 / 录音 / GIF 不识（封面里的字对不上那段录像）。**闲下来才识、一次一条**：`AppDelegate.shotTextReader`
  （`Memory.IdleTimer`，5 秒；闲 = 空闲回收的 `isIdle`——没在框选、主面板都收着——再加没在录屏录音、**没开低电量模式**、剪贴板后台识字
  的子进程没在跑（`ClipboardStore.isRecognizing`，两边不同时各起一个；评审：升级后几百到两千张旧截图约每 6 秒起一个子进程、跑一两个
  小时，电量要顾着））到点调
  `ShotHistory.readNextText`，识最新的一条没识过的，识完还有就再排一轮空闲（旧的几百条一条一条慢慢补，不一口气起几百个子进程）；
  新记一条截图（`onTextPending`）、启动和打开截图功能时（`applyFeatures`）排上；「保留截图历史」关着时不识不补（打开后下一次截图、
  下次启动接着补）。识字和剪贴板后台识字是同一个 `OCR.recognizeTextInHelper`（本 App 带 `--ocr` 起子进程、`.utility`、模型被系统
  清掉时等它重编），不另写一套；**子进程不成不退回进程内**（`fallback: false`，评审：长截图在主进程里识峰值几百 MB、识字模型留在
  主进程，每次启动再来一遍；剪贴板那边照旧退回）；子进程原来只肯识数据目录的 `images/` 和临时目录，**`OCR.helperRoots` 加了
  `shots/`**（同一条规矩：家目录那层解析、后面按字面接，`shots` 换成软链也过不了；里面都是本 App 自己存的图）。识不成的这次运行
  不再试（`textFailed`，同剪贴板的 `ocrFailed`）。**原图换过就作废重识**（`originalRewritten`：打码、裁过的原图一写完盘就版本加一、
  `forgetText`，不等后面落不落得了标注——评审：原来放在落标注那一步，中途又改了一回提前 return 时盘上已经打码、库里还是旧图的字）——
  码底下、裁掉的字不能还搜得到；识的这一会儿原图换了（`versions` 变了）或整条删了，这次的结果不落。删除、清空、过期清理删整行，字
  跟着走；截图历史不进同步、导出，**也不进每日备份**（`Backup.dropped` 整张删掉 shots 表，识出的字跟着不在备份里）。降级到这一版之前
  的版本再裁图 / 打码不会清 `ocr_text`（旧版本不认这一列），再升上来码底下的字还搜得到——只有手动降级才碰到，不处理。
  ponytail：存进库的字和剪贴板一样封顶 `OCR.maxCharacters`（4096 个字），长截图后面的字搜不到；要搜全就给历史另设一个大的上限，
  或者按屏分段识、分段存。
  搜索：`ShotHistoryModel.filtered` 并进这一列（折叠后的字节按编号缓存、`Search.contains`，比较口径同剪贴板搜索：不分大小写、全半角、
  变音符号；几百条长截图的字每打一个字都直接 `range(of:options:)` 会卡），照剪贴板的 `Search.filter` **按空白切词、每个词都要命中**，
  各词可以落在不同字段（「Safari 发票」= 来源 + 图里的字；识出来的字行与行之间是换行，「订单摘要 发票号」跨行也找得到）；命中字的
  卡片时间下面露一行摘录（`textExcerpt`：从第一个命中的词前 6 个字起，拉丁文字挪到词首——往回退到词首，词太长就往后挪到下一个词，
  不从「…mmary Invoice」半个词开始；换行并成空格，标黄底同剪贴板透镜，单行尾部截断），只命中来源、文件名的不露；网格改成顶对齐
  （同一行里多一行的卡不把别的往下挤）。搜索框提示改成「搜来源、种类、文件名、图里的字」。ponytail：识字只认原图（没画标注的那张），自己画的文字标注搜不到、
  用矩形盖住的字照样搜得到（要藏就用马赛克，它打进原图）；没给开关（跟着「保留截图历史」）。
- **N3 启动器算时区和日期**（对标那类启动器的计算器；产品体检 N7 选了以后）：`Launcher/TimeQuery.swift`（单测 `TimeQueryTests`），
  `Calculator.result` 在算式之后问它（「today + 30 days」先过一遍算式、算不出来才到这里；单位换算、进制、汇率都在前面，不抢），
  出的就是计算那一行（大字、右边小字、↩ 粘贴、⌘C 复制、`Paster.write(string:record: true)` 记进历史都照计算器，不另写）；
  不给 Tab 补全（`Calculator.Result.writesBack`：写回去「明天 00:30」这一行就没了）；↩ / ⌘C 时按那一刻再算一遍
  （`LauncherModel.refreshed`，同提醒 ↩ 时重新解析：启动器开着放一会儿，粘出去的不是列出来那一刻的钟点）。
  说法（中英都认，中文口语为主）：时区「东京时间」「东京几点」「time in Tokyo」「Tokyo time」→ 那边现在几点；「伦敦 3pm 是北京几点」
  「伦敦下午3点 北京」「3pm London in Beijing / to Tokyo」→ 那边今天的那个钟点换过去，没写目标城市换成本机时间；钟点认 3pm、3:30 pm、
  15:00、下午3点、3点半、3点钟、晚上8点15分、9 a.m.（结尾的点被去掉了也认）；「晚上 / 傍晚 12 点」是半夜、「中午 12 点」是中午。
  和参照的那天（现在几点是本机今天、换算是那边今天）不是同一天时大字前面写「明天」「昨天」，
  右边小字「城市 · 日期 星期」，城市写用户打的那个名字（「上海时间」写上海、「Tokyo time」写 Tokyo；没写目标城市时写本机时区在表里
  的名字，按界面语言）。日期「今天 + 30 天」「30 天后」「today + 30 days」「in 30 days」（也认 -、前、ago，周、个月、年）→ 那一天
  带星期；「2027-01-01 还有几天」「距离 2027-01-01」「days until 2027-01-01」→「还有 N 天」/「已过去 N 天」/「今天」；「12月25日 星期几」
  「2026-12-25 是星期几」「what day is Dec 25」→ 星期几。**不写年份的日期取今天或以后最近的那个**（今年的已经过了就是明年的：问星期几、
  还有几天多半是为了往后安排；右边小字带年份；「2月29日」往后找到下一个闰年）。城市是一张四十来行的表（中文名、英文名、几个只有一个
  时区的国家 → 时区 id），城市中文名和问法里的词是解析输入用的，不进目录（`LocalizationTests.notTranslated`）。
  **只在说法对得上时出一行**：认出来的城市、钟点、日期和几个虚词之外不能剩别的字（「罗马尼亚时间」不是罗马、「chrome time」不是 Rome、
  「东京时间表」不出）；光有城市要问时间（「东京」两个字不出），光有钟点不出。启动器每打一个字都问：没有阿拉伯数字、也没有
  「时间 / 几点 / time」的直接 nil。**只认阿拉伯数字**：Swift 正则的 `\d` 和 `Character.isNumber` 把「京」「万」这类有数值的汉字也算进去
  （「东京 3pm」的钟点先认到了「京」上，单测抓到的），TimeQuery 里一律写 `[0-9]`。正则全存成静态的（字面量每次调用都重新编译，
  评审量一个 150–180 µs；类型跟着 App 默认在主线程上，静态存储不用 Sendable），城市名先看头一个字在不在文字里再 `range(of:)`：
  一次从约 1.2 ms 降到 30–70 µs（-O）。「28 Days Later」会出一行日期，可以接受。日期、钟点按 `Date.FormatStyle` 跟界面语言
  （`Locale.current`，24 / 12 小时制跟系统）。现在和本机时区由 `LauncherModel.clock` 给（截图自检固定成 2026-12-07 23:30 北京时间）。
  速查表 › 启动器加一行例子（中英，`examplesParse` 查得算出来）。ponytail：钟点只认阿拉伯数字（「三点」不认），不写年份的「12/25」
  不认（月 / 日的先后各地不一样）；城市缺了往表里加一行。不做天气、航班。
- **N4 更新前就能看到这一版改了什么**（对标带更新说明的更新框；第五轮体检 N12 选了以后）：`build-dmg.sh` 写清单时从 changelog.json
  取这一版的 `summary` / `summaryEn`，**只加这两个新键**（已有的键一个不动；老版本的 `Manifest` 只解它认识的键，照旧能读）；
  `publish-gitcode.sh` 只用 sed 换地址、别的键原样带过去（实测 C / UTF-8 两种 locale 下中文都不坏），没改逻辑，头部注释写明了；
  Windows 的清单不动。`Updater.release(fromManifest:)` 另解一个只有这两个可选键的结构（没有、类型不对、null 都只是没有
  `Release.notes`，不连累认不认这一版），按界面语言挑：**英文界面只用 `summaryEn`，没有就不显示**（更新日志页缺英文时退回中文，
  那份随包、0.10.0 起都齐；清单这里宁可少一句也不给英文用户看中文，build-dmg.sh 缺英文本来就中止）。按不可信输入收拾
  （`Updater.notes`，纯函数）：只看前 4096 个字，控制字符和行 / 段分隔符换成空格，方向覆盖、零宽空格这类看不见的格式字符去掉
  （零宽连接符留着），空白并成一个；**只要第一句**（摘要是一整段，0.10.x 的中文 200–400 字、英文 800–1400 字，岛上、关于页放不下；
  中文到「。！？」，英文到后面跟空白的「. ! ?」，「15.0」不算），再长截到 160 字补「…」，空的是 nil。API 那条路（release 列表）没有它。
  一个字后面最多留 3 个组合附加符号（评审：上千个叠在一个字上只算 1 个字、截不掉，画出来很高一团）。
  显示：岛上「有新版本 x」的详情先说这一句、再接原来那句「点菜单栏图标，选「更新到 x」」（`Updater.availableDetail`：有句号接成
  两句，截短了的用分号）；**岛上那句只占约两行**（`Updater.brief` 截到 100 个半角字宽、中日韩算两个：中文约 50 字、英文约 100 字；
  评审：0.8.0–0.9.0 的第一句都到 160 字，展开的卡片最多 4 行、约 112 个中文字，「怎么更新」整句被挤掉）；跳过了的、换不了原地的
  照旧只说原来那句。关于页「有新版本」
  那一行下面一行灰字（最多两行、居中，悬停看全句；跳过了的不显示）。菜单「更新到 x…」下面一行 subtitle（`Updater.brief`：40
  个半角字宽，菜单不被撑宽），整句在悬停提示里；换不了原地的那一项照旧写原因。
- **N5 录屏在 App 里修剪首尾**（对标 CleanShot 自带的编辑器、⌘⇧5 录完的缩略图能直接修剪；第五轮体检 N4 选了以后、产品体检 N2 做了
  一半——那时「用 QuickTime Player 修剪」只是交给 QuickTime Player 打开）：视频卡、晾衣绳、截图历史（右边那一列、右键）里录屏的
  「修剪…」（`ShelfCard.Command.trim`，三处同名；`VideoExport.trimInQuickTime` 删了）开一扇小窗 `Screenshot/VideoTrimWindow.swift`：
  普通窗口（同截图历史窗口的打开 / 关闭：进程序坞、关掉时 `leaveDockIfNoWindows`），里面只有 AVKit 的 `AVPlayerView`，打开就进系统
  自带的修剪条（`beginTrimming`，带回调的那个、不 await——只关窗口时系统不回调，await 的任务会一直挂着拿着窗口；放掉 player 时系统用「取消」回调一次，评审实测），拖两头、
  ↩ 修剪、Esc 取消都是系统的；窗口按画面比例缩进 800 × 500、不放大、不小于 520 × 260（修剪条的按钮和时间放得下），标题「修剪「文件名」」。
  同一个文件再点只把开着的那扇带到前面。**开之前先读**：文件不在了、打不开、没有画面、时长是 0 → 岛上「这段录屏打不开」、不开窗口；
  播放项 5 秒还进不了修剪条（`canBeginTrimming`）→ 关窗口、岛上「这段录屏修剪不了」（ponytail：每 50 ms 看一眼，不挂 KVO）。
  留下哪一段（`VideoTrimWindow.kept`，纯函数）：起点是播放项的 `reversePlaybackEndTime`、终点 `forwardPlaybackEndTime`（系统修剪条
  把两头记在这两个上；没设过是无效时刻 = 开头 / 结尾），夹进整段；两头都没动（差不到 1/60 秒）、剩下的不到 1/60 秒、按了取消、
  关掉窗口都当没剪，什么都不做（不导出一份一样的）。
  选好了走转 GIF / 压缩那一条（`VideoJob.trim(CMTimeRange)`：进度岛带「取消」、结果岛、同一段同时只做一件）：`VideoExport.trim`
  用「原样拷贝」预设（`AVAssetExportPresetPassthrough` + `timeRange`，不重新编码、只拷数据（几百 MB 的要多久没量过），画质编码音轨同原片；
  起点不在关键帧上时文件里从前一个关键帧存起、靠编辑表从起点开始放，系统的做法），容器照原扩展名；**先写隐藏的临时名
  「.Kitty 修剪中 <UUID>.mp4」、做完再改名**、临时路径记在 `Prefs.compressingFiles`、中途退出的下次启动删——和压缩共用一份
  `VideoExport.export`（压缩那条路一字不改地挪进去）。存在**原文件旁边**「<原名> 修剪版.mp4」（`trimmedTarget`；后缀 `trimmedSuffix`
  **不翻**，同「 压缩版」，`LocalizationTests.notTranslated`），重名加序号、moveItem 不覆盖；修剪版再剪不叠后缀（「… 修剪版 2.mp4」），
  压缩版剪出来的还带「 压缩版」（照旧不再给「压缩」）。原文件不动。结果岛「已修剪」+「0:42 → 0:15」+「在访达中显示」「打开」，
  封面换成修剪版自己的最后一帧（`ScreenRecorder.poster`，取不到用原来那张）。**照压缩版的去处**：记进截图历史（历史、晾衣绳经
  `ShotActions.convert`；视频卡经 `ShotShelf.trim`）；从视频卡修剪的在角落叠一张修剪版的视频卡（`ShotShelf.add(video:)`，压缩版的那张
  也改走它：名字带「 压缩版」的才不给「压缩」）——**不靠原来那张卡**：在窗口里选的时候它多半已经滑走了，`ShotShelf.trim` 拿着它的
  位置（值）自己做；从历史、晾衣绳修剪的不叠卡（同压缩）。录音、GIF 原来就没有「修剪…」，没加。不做：剪中间一段、多段拼接、
  改分辨率、修剪之后接着转 GIF / 压缩（要的话对修剪版再点）。
  ponytail：修剪条的两头在系统的 `AVPlayerView` 里，它画什么、快捷键是什么由系统定，不另做自己的修剪条；要剪中间、多段就得自己
  画时间轴（`AVMutableComposition` 拼），等有人要再做。
- **N6 日程开始时像提醒那样出 + 开会时提醒降级**（对标 Alcove、boring.notch 的日程；产品体检 N8、第五轮 N7 选了以后）：
  设置 › 刘海岛 › 日程与月历「提前多久显示」下面一个选单「日程开始时：照常 / 边框 / 全屏」（`Prefs.islandEventAlert`，注册默认值
  normal，跟着导出和同步——它不跟授权走，`islandNextEvent` 本身照旧不注册；认不出的值当照常（`StartAlert(defaults)`），选单也显示照常）。
  照常 = 原来的样子（刘海上「已开始」挂 5 分钟）；边框 / 全屏借提醒的 `ReminderGlow` / `ReminderScreen`，`NextEvent` 自己一份实例：
  边框 = 四边的光 + `Island.pin` 挂一张卡（「知道了」主按钮在最右、有会议链接时「加入会议」；×、双指上滑同知道了），全屏 = 每块屏一张卡
  （`Content.snoozes` 空着时「稍后」那一组连字一起不画，`joins` 时多一颗 HUD 胶囊「加入会议」在「知道了」左边；↩ / Esc 仍是知道了，
  加入会议只能点——它会拉起会议 App、开麦，同第五轮 E4），会议链接照旧只认 `meetingHosts` 白名单里的 https。
  开始的那一刻（`refresh` 里 `isStarting`，响一声和出卡共用一个 `begun`，按 `occurrence`「编号@开始时刻」认）每一次只出一回。
  **卡的去留不跟刘海上挂哪一条走**（评审 3：挨着开的两个会，前一个开始时刘海上已经让给了后一个）：到它自己的 min(开始 + 5 分钟, 结束)
  收（`alertEnds`，计时任务也排到那一刻），下一个会开始时换成下一张；同一刻开始的几个会出一张（`startingTogether`），标题「已开始：A 等 N 个」、
  会议链接取第一个有的。已拒绝 / 取消的不出（「显示已拒绝的日程」开着时它们也会挂上刘海，评审 5）。关掉下一个日程、插件移除（stop）也收；
  接上 / 拔掉显示器按现在的屏重摆。**降级**（`NextEvent.startAlert`，纯函数）：专注模式开着（`SystemFocus.current`）、正在开会
  （`ReminderFocus.inCall`）、正在录屏录音（会录进去，同提醒 C11）、状态屏开着、锁着屏 / 会话切走一律照常——**不看提醒那一档、也不看
  提醒页「开会、通话时也算专注模式」的开关**（评审 8：只添加刘海岛的人关不掉；开会共享屏幕时全屏卡不会被共享出去）。选了边框 / 全屏时
  系统专注模式的日志也要读（`SystemFocus.apply` 的 `wanted`）。
  **刘海上「挂着」的位置和提醒共用**（评审 1）：`Island.pin` 带 `owner`（`ReminderCenter.pinOwner` / `NextEvent.pinOwner`），`unpin(owner:)`
  只收自己挂的，`pinOwner` 看现在是谁的；别人挂上来顶掉时叫前一个的 `onDisplaced`。提醒已经挂着时日程的边框那一档照常（不顶掉提醒；
  全屏不挂卡，照出），提醒后挂上来照旧顶掉日程的卡（提醒更要紧），日程的边框跟着收。提醒和日程的全屏同时出时，收掉后出的那组把 key
  交给还出着的另一组（`ReminderScreen.showing`，评审 9），↩ / Esc 接着管用。ponytail：出卡后才开始的录屏、状态屏不收它（同提醒已有的）。
  **开会**（`ReminderFocus.inCall`）= 别的 App 开着音频输入：macOS 14 起的 CoreAudio 进程对象（`kAudioHardwarePropertyProcessObjectList`、
  每个进程的 `kAudioProcessPropertyIsRunningInput` / `PID` / `BundleID`；只读属性，不开麦克风、不读声音、不要授权）。**按进程看、不按设备看**
  （评审 2：USB 耳麦、扩展坞、显示器这类输入输出合一的设备放音乐时设备也在跑；会议 App 用的不是默认麦克风时设备那条又漏掉）。不算的
  （`InputDevice.othersUsing`，纯函数）：本 App 自己（按 pid：录屏开着麦克风、录音、边录边转）、
  `com.apple.CoreSpeech`（「嘿 Siri」一直开着输入，评审在本机实测）、`com.apple.accessibility.heard`（声音识别，没实测）、
  `com.apple.replayd`（系统录屏服务：ScreenCaptureKit 录屏开麦克风时开麦克风的是它，2026-12-12 实测，见「菜单栏收纳」麦克风展开认错人）；挂在输出上的 AudioTap 也不算（`InputDevice.users` 只认输入设备列表里有设备的，同日）；2026-12-08 本机没开会时 31 个
  进程对象全是 0；没有 bundle id 的进程照算（FaceTime 这类系统通话开麦克风的可能是系统守护进程，没实测）。读和监听在 `Shell/OutputVolume.swift` 末尾（`InputDevice` 读、`InputWatch` 挂系统对象「进程列表」和每个进程「开没开输入」
  的属性监听，都投在主队列；列表一变旧的摘干净、按新列表重挂；空闲 0 CPU，不轮询）。**用得上才盯**（`ReminderFocus.watchesCalls`，评审 7：
  盯着就是常驻一个 CoreAudio 客户端，约 1.8 MB、两条线程）：开关开着且有开着的提醒、整点报时开着、日程的提示音开着、日程开始时不是照常，
  有一样才盯（`settingChanged`，启动时和偏好每次变化时调；盯没盯着没变时不读 CoreAudio）。**去抖**（`CallDebounce`，评审 6）：变成在开会
  当场算，变回没开会要连着 25 秒都没人开输入才算（会议 App 静音时松开麦克风、换设备、听写来回翻，压着的提醒不在通话中途弹出来响）。
  **提醒**：设置 › 提醒「专注模式」一节「开会、通话时也算专注模式」（`Prefs.remindersDuringCalls`，默认开，跟着导出、同步；只管提醒）开着时，
  `ReminderFocus.effective(…, inCall:)` 另按「专注模式开着时」那一档，和专注模式 / 滤镜叠在一起取更安静的那一档（照常 < 挂图标 < 先不提醒；
  滤镜说「照常」的模式开着时开会，照样按设置降）——提醒那边一行不用改：压着、挂耳朵、没添加刘海岛时照弹不出声、开完会合成一条弹一次
  响一声（B5），全是专注模式原来的路。整点报时、日程的提示音在开会时不响（`Chime.play`，同专注模式，不看那个开关；睡眠那一声照旧）。
  设置页「现在：」那一行没开专注模式、开着开关、正在开会时写「现在：正在开会，…」。
- **N7 保持唤醒：指定的 App 开着时自动开**（对标那类工具的「App 开着时」触发器；第五轮 N9 选了以后）：设置 › 保持唤醒 在「定时」
  下面加一组「这些 App 开着时」：一张 App 名单（同平滑滚动「在这些 App 里停用」的样子：`AppListRow` 一行一个图标 + 名字、「＋」里
  「正在运行的 App ▸」和「选择 App…」（`NSOpenPanel` 指到 /Applications、存 bundle id）、「−」和 ⌫ 删；本 App 自己加不进去），
  `Prefs.keepAwakeApps`（字符串数组，注册默认值空数组：跟着导出；**进 `SettingsSync.localKeys` 不同步**，装了哪些 App 每台不同，同定时）。
  执行在 `KeepAwake.evaluate`：**KVO 盯 `NSWorkspace.runningApplications`**（一个观察者；它只在主线程的 run loop 里变，回调就在主线程；不轮询。
  不用 App 打开 / 退出的通知：后台 App、菜单栏 App（LSUIElement）不发，评审 4；退出那一刻 App 也已经不在列表里了），名单空着、也没因为
  App 醒着时列表变了什么都不做，启动、偏好变了时看一遍。名单里正开着的按名单的顺序取第一个（`KeepAwakePlan.trigger`，纯函数，bundle id
  不分大小写，本 App 自己不算），记在 `KeepAwake.byApp`（名字，变了才写），`isActive` = 手动 || 定时 || App，任何一个要开就开，屏幕熄不熄
  照「屏幕也不熄」。状态那句手动 > 定时 > App（「「Xcode」开着」）：菜单栏「保持唤醒 · 「Xcode」开着」、子菜单里一行灰字（同定时那一行）、
  设置页「现在」；手动那段停了 / 到点时岛上的说明是「「Xcode」开着，接着保持唤醒」。开始 / 结束在岛上说一声（「保持唤醒 · 「Xcode」开着」
  「「Xcode」退出了，不再保持唤醒」），同进出时段：手动开着、在时段里时本来就醒着不说，改名单引起的不说；在 App 开着时进出时段也不说。
  不上刘海的耳朵（同定时）。主界面那一格只跟手动的那一段（同定时，没改）。插件移除 = `stop()`，观察者跟着撤。
- **N8 录音能选麦克风，录的时候看得到用的是哪个**（对标 QuickTime 录音的 ▾ 菜单、iShot；产品体检 N3 选了以后）：设置 › 录制「麦克风」
  （第四轮 X18，原来只管录屏、在「录屏」那一节）挪到「保存到」下面、两节之上，录屏、录音共用；偏好键 `screenRecordMicrophoneDevice`
  不改名、照旧不注册默认值（不导出、不同步），录音来源照旧在 `SettingsSync.localKeys`。用哪个：`ScreenRecorder.microphone(chosen:connected:
  systemDefault:)`（纯函数）+ `microphoneInUse(defaults)`——选的那个接着就用它，没选、选的不在了是系统默认的输入，不在了开录那一刻岛上
  「选的麦克风不在」（同录屏）；选过才列设备（DiscoverySession 第一次约 70 ms）。
  - 「两者」「系统声音」：只录声音模式的 `Options` 带上 `chosenMicrophone`，录屏管线开流时照 X18 核对、设 `microphoneCaptureDeviceID`。
  - 「麦克风」：`AVAudioRecorder`（只能录系统默认的输入）换成 `Screenshot/MicrophoneCapture.swift`——AVCaptureSession + AVCaptureDeviceInput
    （按 uniqueID）+ AVCaptureAudioFileOutput 写 m4a（同样的 AAC 48 kHz 单声道 128 kbps）。**不选 AVAudioEngine**：设输入设备要换成 CoreAudio
    的设备号（C 接口），还要自己转码、混成单声道、写 AAC；文件输出自带暂停续写同一个文件（`pauseRecording` / `resumeRecording`，macOS 一直有），
    连接上有 `audioChannels.averagePowerLevel`（20 Hz 主线程读，各声道取最响，`MicrophoneCapture.loudest`），出错（磁盘满、设备没了、编码出错）
    自己收好文件、回调 `didFinishRecording(error:)`。委托在别的线程回调：`CaptureEvents` 无状态、只投 AsyncStream（同 `RecordingEvents`）。
    开始写（`didStartRecording`）才出 HUD、开始计时；开了会话 5 s 还没开始写当没开起来（不留文件）；叫停后 HUD、停止项当场收，文件收好
    （`didFinish`）再挪，10 s 还没收好就停掉会话、当收好了（两个超时都按醒着的时间算，`Task.sleep(…, clock: .suspending)`：那一下
    合了盖，醒来不马上判失败；评审补的）。会话开不起来时把事件流也收掉（`start` 返回 false 之前 `feed.finish()`，不留一个一直等着的 Task）。没人叫停却停了：设备不在了按「麦克风断开了」，别的按「录音意外停止」，已录的
    部分照存（原来靠 20 Hz 看 `isRecording` 的那条 ponytail 去掉）。授权（只在开录时问）、中断（系统睡眠、开录时的那个设备断开、磁盘不到
    1 GB）、「没听到声音」、闪退恢复（`recover`）、挪文件都照旧。`startRunning` / `stopRunning` 在主线程等（同原来 `record()` 在主线程）。
  - 边录边转：同一个会话另挂一个 `AVCaptureAudioDataOutput`（只在要边录边转时；`audioSettings` 要 Float32 交错的 PCM，`LiveAudio.chunk`
    只认它），样本交给 `LiveHooks.listen`（同录屏管线），**少开一路**：`MicrophoneTap`（另开 AVAudioEngine 听系统默认输入——选了别的麦克风
    时听的是另一个）、`LiveHooks.tap`、`LiveAudio.chunk(AVAudioPCMBuffer…)` 删了。暂停时关那条连接（`isEnabled`），暂停的那段不进字幕。
    它的样本回调 SDK 要一个串行队列、不收 nil：全仓库唯一的这个 `DispatchQueue`（`kitty.record.listen`，mac-native §3 写明的例外）。
    会话拿着开录时那个设备，录着时在系统设置里换输入不影响录音和字幕（E17 的「后半段没有字幕 · 麦克风换了，接不回去」不再有）。
  - 显示：录音 HUD 计时下面一行 11 pt 再次文字色写这一次用的麦克风（`RecordingHUD.setMicrophone`：和计时的字左对齐、最宽 160 尾部截断、
    高度不变、右边线不动；只录系统声音、「两者」没拿到麦克风授权时没有这行）；「两者」写录屏管线开流时定下的那个（`ScreenRecorder.microphoneID`）。
    录制条、录音控制条待录时麦克风开关的提示写这一次会用的那个（`RecordBar.currentInput(defaults)`，原来一直写系统默认的）。
  - ponytail：样本时刻按主机时钟算（同录屏管线，没在真机核对；暂停之后的字幕时间会不会多出暂停那一段，HANDTEST 第七轮体检 104 专门看）；`startRunning` 在主线程等，蓝牙耳机切通话模式这类慢设备会卡一下，真卡
    得明显就把会话挪到自己的串行队列上；暂停时会话开着、菜单栏的麦克风指示照亮（停会话就接不上同一个文件）。没做：待录时的电平预览、
    设置里「跟随系统输入」后面写现在默认的是哪个。
- **N9 剪贴板粘贴队列：连续粘几样，每按一次 ⌘V 粘下一条**（对标那类剪贴板工具 2025-11 改版的粘贴队列；第四轮 X22、产品体检 N5 都选了
  以后）：剪贴板面板里多选（按复制先后，同「依次粘贴」）→ ⌘K 第一节「排成队列」（`actions(for:targets:)`，勾了不止一条、剪贴板
  这个功能开着才有；右键菜单是单条的、没有；只剩片段时没有）。`ClipboardPanelModel.queue`：有用不了的条目（图片文件丢了、文件都被移走）
  整个不排、岛上说；带 `{input}` 的先开填空（`Fill.queues`，填完接着排）；每条按排队这一刻备好写进剪贴板的样子（和粘贴同一个
  `payload(for: [条目])`：片段展开、`{clipboard}` 是排队前的剪贴板、带不带格式看「默认粘贴为纯文本」；条与条之间不补换行），收起面板
  交给 AppDelegate（`startQueue` → `AppDelegate+PasteQueue.swift`）。纯状态 `Clipboard/PasteQueue.swift`（单测 `PasteQueueTests`）：
  条目、剪贴板里是第几条（`position`「2 / 5」、`remaining`）、`written`（写完那一刻的 changeCount）、`paste()` / `settle(changeCount:)`。
  - 开始：第一条 `Paster.write`（不记新历史、不带 transient，同面板里的粘贴：从历史取出的已有条目，mac-native §5），岛上「粘贴队列
    1 / 5」带「停止」，说明听得到 ⌘V 时是「每按一次 ⌘V 粘一条，粘完自动换下一条」、听不到时「授权辅助功能后每次 ⌘V 自动换下一条；
    现在用「粘贴下一条」换」（没授权再带「打开系统设置」）、授权了却听不到（拦截建不起来）时「现在听不到 ⌘V，用「粘贴下一条」换下一条」，
    拦截中途失效（`SnippetExpander.onPasteLost`）时岛上重说一遍；菜单栏图标右下角剪贴板蓝底白字的剩几条（`StatusItem.pasteQueue`，悬停写
    「粘贴队列 2 / 5」；右下角同时只露一个：小锁 > 状态屏 > 粘贴队列 > 暂停，`StatusItem.corner`）。
  - 听 ⌘V **不新建事件拦截**：借片段展开那一处（`KeywordTap`，mac-overlay-panel §11 第五处，只听不吞）。排着时
    `SnippetExpander.watchesPaste`：有辅助功能就起着——片段展开关着、没有关键词也起（这时打的字不读不攒；`status` 照旧只说片段展开，
    只为队列起着时不展开任何东西）；拦截线程上只多认一种键（`KeywordTap.isPaste`，单测）：V 键（物理键位，同 Paster）、按着 ⌘、没按 ⌃
    （⇧⌘V、⌥⇧⌘V 也算）、不是连发、事件源的进程不是本 App（「粘贴下一条」、面板粘贴发的 ⌘V）、收键的不是本 App；认出来只投回一声
    （不带键、不带字）。主线程等目标 App 读完剪贴板（`PasteQueue.readDelay` 300 ms，照片段展开借剪贴板的经验）再写下一条、岛上换成
    「粘贴队列 2 / 5」+ 这一条的摘要；这 300 ms 里再按的 ⌘V 不算第二次。粘完最后一条：剪贴板留着它（不清空）、队列清掉、角标收、
    岛上「粘贴队列已粘完」。
  - 停：岛上「停止」、右键菜单最上面一组（排着时是「粘贴下一条」「停止粘贴队列」，`StatusMenuLayout`；剪贴板那一节照旧只单列片段）、
    启动器「停止粘贴队列」（`MenuExtra.stopPasteQueue`）；剪贴板换成了不是队列写的那一份（用户自己复制了别的、
    从面板粘了别的：`ClipboardWatcher.onChange` 看到的 changeCount 不是 `written`；换下一条之前再看一遍）→ 停、岛上「剪贴板换成了
    别的内容」，不拿下一条把它冲掉；剪贴板这个功能关掉 → 停
    （不说）。**不注册全局 Esc**（会吞掉所有 App 的 Esc）。暂停记录不影响队列。Kitty 自己借剪贴板又原样放回的（划词翻译走 ⌘C 兜底取词、
    排着时打关键词展开片段）不算被换了：借的那一下是带 transient 的自家写入（`Paster.ownTransient`），先不停；放回时 `Paster.restored`
    记下「snapshot 那一刻的 changeCount → 放回后的」，下一次 ⌘V / 「粘贴下一条」时 `PasteQueue.adopt` 认放回后的那个（评审时查出来的：
    原来会粘对这一条、却报「剪贴板换成了别的内容」停下）。
  - 退路：全局动作「粘贴下一条」（`HotKeyAction.pasteNext`，枚举末尾、归剪贴板、紧跟剪贴板历史，不设默认键；快捷键页那一行下面一句灰字
    `rowNote`）。**按听不听得到 ⌘V 分**（`listensForPaste`，不按有没有辅助功能——评审时查出来的：授权了但拦截没建起来时，照岛上说的先
    ⌘V 再按它，每条会粘两遍）：听得到 = 粘出剪贴板里这一条再换下一条（和按 ⌘V 一样：自己发的 ⌘V 拦截不算，这里自己记一次；上一下还在
    等目标 App 读时不再发）；听不到 = 只换下一条（用户自己 ⌘V），换到最后一条就结束（岛上「粘贴队列到最后一条了」，不挂着角标）——拍板写
    的是「换成下一条再 ⌘V」，那样第一按就跳过第一条，改成和 ⌘V 同一个意思。没在排队时按它岛上说怎么排。菜单栏、启动器只在排着时列（`ActionState.lists`、`pasteQueue`），主界面不摆（`Home.unlisted`），速查表、快捷键页、触控板
    手势照常有。
  - ponytail：安全输入开着时（密码框）拦截收不到键，那时的 ⌘V 粘的是这一条、不会自动换（关了安全输入接着用，或按「粘贴下一条」）；
    拦截线程起着不等于建成了（`listensForPaste` 是乐观的，建不起来要等它报回来）；在 Kitty 自己的窗口里（便签正文）按的 ⌘V 拦截
    不算（收键的是本 App：启动器、面板的搜索框里粘的是在搜，分不开），用「粘贴下一条」；图片条目排队时整份 PNG 读进内存、排着期间一直
    占着；`{cursor}` 不挪光标；V 按物理键位认，Dvorak 这类布局要改成按布局查。
    不做：在队列里编辑、跨重启保留、复制时自动入队、刘海两边的活动（耳朵：队列几分钟就完，角标够了）。

### 可发现性：已有的功能找得到（2026-12-08，下一版）

起因：issue #74「截图翻译直接在原图显示」——开关早就有（0.7.2，PR #5），0.10.1 设置改版挪进了 设置 › 翻译 › 高级…、默认关。翻了
#1–#75 全部 issue 和回复，15 条要的是已经做了的东西，原因集中在：入口不在用到的地方、藏在「高级…」或子页还默认关、设置搜索不认用户的说法
（「原图」「覆盖」搜不到「盖回」那一行）。证据表、拿原话试搜索的结果、对标（系统设置的同义词、Raycast / JetBrains 主搜索搜设置、Bob 的
「原图翻译」、CleanShot 的右键菜单）在拍板页 https://claude.ai/artifact/2oueUG15JYV1ZL24Eg2nnC（源文件
`macos/build/research/discoverability-2026-12-08/decisions.html`），用户「全部按推荐」。和产品方向页（还没回）的关系：属于「收敛版」，H2 并进
它的 C1 审计表。

- **原则**（P1，第 4 批写进 mac-native §1「设置的新行」后面「让已有的功能找得到」、mac-whisker settings.md「设置的三层结构」开头）：① 用到的地方先露一个入口——默认关、会改变某个界面结果的开关，
  在那个界面的「⋯」或 ⌘K 里能拨；② 两种结果的开关做成两项的选单；③ 搜索按用户的话认——回复「其实已有」时把原话补进那一行的搜索词；
  ④ issue 问到过的不放「高级…」；⑤ 不做新手引导、气泡和「你知道吗」。
- **第 1 批（设置搜索 + 截图翻译挪出高级）**：S1 证据表里搜不到的词补进那几行的搜索词（中英两份；录成 GIF、关掉刘海岛不是设置的一行，补在录制、
  刘海岛页的词里）。S2 `SettingsItem.rank` 在原来三档后面加两档：照启动器的匹配（`LauncherItem.searchTerms` + `LauncherMatch.score`：
  空格隔开的几个词各自对上、拼音、首字母、中文界面里打英文；ASCII 至少 2 个字）；不打空格的中文按顺序出现在标题里（`appearsInOrder`，3 个字起，「菜单图标」→「在菜单栏显示图标」，不分大小写）。
  只是夹在某个名字中间（拼音全拼的一段）的，要带汉字或至少 4 个字母才算（评审实测「an」原来多出 163 行）。拼音只取标题的，搜索词不转拼音（每项多转五六次，第一次搜索要多等）。L1 翻译页「行为」一组加「截图翻译：在浮窗里看 / 盖回原图」（两段的选单，
  偏好键照旧 `translateScreenshotOverlay`）和「截图翻译时复制识别出的原文」，「高级…」里去掉这一组。0.7.2 那条「新」按原来的标题记，key 不改。
- **第 2 批（翻译浮窗上的「盖回原图」，H1）**：⌥S、截图工具栏的「翻译」交给浮窗时带上选区（`RegionSelector.select` 改成交回
  `Capture`），浮窗原文那一排多一颗「盖回原图」：用同一个 `overlayTranslate` 合成，钉在框选的原处（`pins.pin`），岛上「以后都这样」
  才打开偏好；「⋯」菜单加「截图翻译盖回原图」的勾。没做「在截图页里接着标注」：浮窗出来时冻结帧已经收了，钉图能拷贝、存，要标注的
  选「盖回原图」那一种。评审后：留着的图另画一份位图（⌥S 交来的是 cropping 的结果，会拖住整屏冻结帧）；第二次识字不再记历史、
  不再写剪贴板（`records: false`）；识字、翻译、合成没成时只由 `overlayTranslate` 在岛上说一次（它补上了「没有识别到文字」「合成失败」
  两条，截图页那条路也受益）；截图关着不翻、合成完等框选收了再钉；设置已经是盖回时岛上不再给「以后都这样」。
- **第 3 批（启动器搜得到设置项，S3）**：`LauncherModel.settingRows` 用设置窗侧栏同一个 `SettingsItem.matching`：两个字起、最多 3 行，
  没添加的插件的不列，排在全部结果最后（不抢 ↩：没有本地结果时第一行照旧是网页搜索、第二行照旧是「在文件里搜」），行尾「设置」，
  ↩ 落到那一行。没做开关在结果里直接拨（拍板 S3 选的 a：看不到上下文就改了容易误拨），也没在行尾写「开着 / 关着」：两项的选单
  （截图翻译）存的也是开关，写「关着」会被读成「截图翻译关着」。
- **第 4 批（规则和对外）**：五条原则进 mac-native §1、mac-whisker settings.md；O1 回复「其实已经有了」的写法进 AGENTS「开发约定」
  （路径 + 一个保证搜得到的词 + 截图，同时把原话补进搜索词、`usersWordsFindTheRow` 加一条）。O2 官网 FAQ 加一条「想要的功能，会不会
  其实已经有了？」：在 main 上另开的分支 `claude/faq-discoverability`（工作树 `.claude/worktrees/faq-discoverability`），里面写了
  下一版才有的几样，**等这一版发了再推**，推之前问用户。H2（其余默认关的开关逐个找「用到的地方」）并进产品方向 C1 的「东西 × 动词」
  审计表一起出，方向页（https://claude.ai/artifact/8J35FhUx6YZPNc57mFcRrU）还没回，没做。O3（直达设置某一行的网址）和 #59 的公开网址
  一起以后定；O4 不做；L2 新装默认照旧浮窗；N1「新」挂多久不改。
- **和第七轮体检**：checkup7-wip（另一个克隆 kitty-tools-macos）也改了 SettingsIndex、AppDelegate+ShotText、AppDelegate+Screenshot、
  LauncherModel+Search，谁后并进 macos 谁合；它的 U10④（动画表情下载搜不到）已经修了，这边没重复。

### 外部推送上岛（issue #78，2026-12-09）
- 外部用户想让 AI 工具（Claude Code、Codex、Kettu）和脚本在跑完、出错、等确认时把提示推上刘海岛，只留一个岛；方案 A 网址、B 本机
  HTTP 接口。拍板页 https://claude.ai/artifact/6cXH7wst7hDb1ysMeDJQo7 （12 项），同日用户「全部按推荐」。分支
  `claude/issue-78-island-notify-ad38b4`（从 origin/macos 834b2e99 切出）。按第 1 项排在 0.11 收敛版之后发，代码先留在分支上。
- 公开网址 `kittytools://notify?title=…&body=…&level=…&duration=…&openUrl=…&bundleId=…`（Dev 版 `kittytools-dev://`；Info.plist
  `CFBundleURLTypes` 第二项、名字「<bundle id>.public」，xcconfig `PUBLIC_URL_SCHEME`）：字段名照 issue，**发布后只加不改**。
  #59 定成「以后做」的 `run/<动作>` 以后也走它（`Shell/PublicLinks.swift` 分流），共用来源名单和设置页。以 bundle id 命名的那个
  网址只留给访达扩展（`AppDelegate.application(_:open:)` 按 scheme 分开，两套核对不混）。
- 拆网址、收拾字、能打开什么、限频是纯函数（`Shell/NotifyLink.swift`，`NotifyLinkTests`）：title 必填、80 字、单行；body 400 字；
  level info / success / warning / error，不认识的当 info；duration 夹进 2–30 秒（不写按语气 × 「提示停多久」）；整条 8 KB；去控制字符、
  格式字符（改方向、零宽；留 U+200D）；「+」当空格（issue 的例子）。openUrl 只开 https / http，或默认打开方式就是发送方自己的链接
  （命令行发来的 2026-12-24 放宽，见下面「App 自己的链接」）；file、本 App 的网址一律不开；bundleId 只把装着的 App 切到前面。每个来源 10 秒 5 条，超了停 60 秒并说一次；同样的字 3 秒一次。
- 关口（`PublicLinks`）：发送方从苹果事件的审计令牌认（同 `FinderLink.fromOwnExtension`），签名里最外层的 .app；不在 .app 里的
  （终端 open、脚本、钩子）都算「命令行」一个来源；团队只认证书链到 Apple、叶子证书 OU 对得上的（`verifiedTeam`：临时签名里能随便写），
  这样的按团队 + bundle id 记，别的按 bundle id + 位置（设置页把位置列出来）。浏览器（登记能开 https 的 App，按 bundle id 比：
  /Applications/Safari.app 是替身）一律不认；本 App 自己的不理。来源的名字、域名都过 `NotifyLink.clean`。挡不住的写明了：本机已经
  在跑的程序能自己起 /usr/bin/open 算成「命令行」；把点到的链接交给 /usr/bin/open 的终端、脚本，点开别人给的链接也算「命令行」。总开关 `Prefs.externalNotices`（默认关）、名单 `Prefs.externalSources`（JSON，最多 50 个），
  **都不注册默认值**：不导出、不同步、不归恢复默认管。每个来源第一次岛上问「「X」想显示提示」允许 / 不允许（`isPinned` 排法、
  两个按钮一开始就露着，`dwell` 30 秒，没点 = 这次不允许），允许后补出等着的那条（这时开关还开着才补）。一次只问一个来源（问着时别的
  来源这次不问、不显示），专注模式开着时不问。被挡下的也刷新「上次发来」，不被新来的挤出名单。系统专注模式开着时只记进最近的提示（开关开着时
  `SystemFocus.wanted` 为真、一直读）。**不打断自家的提示**（评审）：岛上正显示着自家进行中的（含缩进耳朵的）、带按钮的、挂着的提醒，或者
  那一张开着（`Island.holdsOutside`）时，外来的排着（最多 5 条、60 秒，每半秒看一次），空了按先后出，过期的只记进最近的提示——不然
  `Island.show` 会结束进行中、把撤销 / 重试的按钮换掉。系统把本 App 拉到前台时（调用方没写 `open -g`）0.5 秒内还回去。提示的字不进日志（`Log.links`
  只记来源、语气）。
- 岛（`Island`）：`Leading.source(NSImage?)` 是来源的图标（命令行是终端符号），成功 / 警告 / 出错在右下角挂语气小符号；
  `Content.origin` 让展开的卡片最下面多一行「来自「X」」+「不再接收」（`onMuteOrigin` 交回 PublicLinks；名单里已经没有它时照最近发来的
  补上）；`Content.dwell` 盖掉按语气算的停留。`show(_ content:actions:)`、`remember`、`holdsOutside` 对外开放。「不再接收」键盘够不着
  （不是 `Island.Action`，不进按快捷键时交给按钮的那一圈），设置里能做同样的事。来源那一行上面一条细线（`IslandRule`）、左右撑开。
  **展开的卡片在刘海屏上至少铺满岛开着时的最窄宽度**（刘海宽 + `Island.openExtra` 64；2026-12-09 真机时用户提：内容窄的卡片整块飘在
  岛的正中、× 不在角上），Kitty 自己的卡片一起变；收着的一行照旧居中挂在刘海下面。
- **提示音**（2026-12-09 真机后用户加，推荐方案「照推荐加」）：网址里 `sound`——不写 / 0 / none 不响，1 / true / default 响设置里选的，
  写一个声音名（系统的、个人「声音」文件夹的）响那一声、这台 Mac 上没有就响设置里的（`NotifyLink.Sound`，名字过
  `ReminderSound.isValid`，`file:` 不认）。设置页「提示音」一行，选单照提醒详情页的拼（不响 / 系统 14 个 / 个人「声音」文件夹 /
  自己选的文件，`ReminderSound.choices` / `importFile`，文件拷进 `reminder-sounds/`），`Prefs.externalSound`（没存过 = 玻璃，空串 =
  不响，不注册默认值）；提醒清理没人用的文件时把它算进去（`ReminderCenter`）。提示真的出来那一刻才响（排着、专注模式、只记进最近
  的提示时不响），录屏录音时不响（`Chime.isRecording`），全局 5 秒最多一声、一声最多 5 秒（`PublicLinks.soundGap` / `soundLimit`）。
- **App 自己的链接**（issue #113，2026-12-24 用户「按他的建议都做」）：命令行（脚本、钩子）发来的提示，`openUrl` 也能写已安装 App 自己的
  链接（`kettu://session/…` 这种定位到具体会话的），行尾按钮是 Kitty 写的「打开「X」」，X 是系统登记的打开方式、不是网址里报的，点了
  才交给那一个 App（`open(_:withApplicationAt:)`：同一个协议能有几个 App 认领）。原来命令行发来的只有 https / http。
  给不给只看三样（`NotifyLink.opens`）：有 App 认领；那个 App 装在 /Applications 或 ~/Applications 里（下载文件夹、磁盘映像里的 App
  系统也会登记，点一下别变成第一次运行它）；**没有系统自带的 App（/System 下）也认领这个协议**。file、本 App 的网址照旧不给。
  - 「一打开就动手」的链接给不给，按认领的是谁分：系统自带 App 的**不给**——`shortcuts://run-shortcut` 点一下就跑整条快捷指令，
    `ssh://` `telnet://` 开终端连出去，`tel:` 拨号，`smb://` `vnc://` 连别的机器。不列名单，看有没有系统 App 认领：开发机上 ssh 的默认打开
    方式是第三方终端，只看默认的那个挡不住，列名单要跟着系统追。代价是 `mailto:`、`shortcuts://open-shortcut` 这类不动手的也一起不给。
    第三方 App 自己的**给**：哪条会动手只有那个 App 知道，认不出、名单也列不全；没多给权力——命令行程序本来就能自己 `open` 它们，
    这里反倒多了用户点的那一下，按钮上写着交给谁，和浏览器问「要打开“X”吗」同一道关口。
  - 某个 App 发来的照旧只能开自己的（别的 App 的它自己去开）。openUrl 和 bundleId 指到同一个 App 时只留一个按钮。
  - 网址没有回话：发 `notify` 的程序发完就走。要带按钮、等一个回答的走下面「外部的提问」，`notify` 自己不加按钮。
- 设置：通用 ›「提示」最下面推进行「其他 App 发来的提示」（`SettingsSubpage.generalExternal`，`Settings/ExternalNoticesPage.swift`）：
  开关、来源名单（开关 = 允不允许，右键移除 = 下次再问）、「怎么发」一条能拷贝的例子，下面默认收起的「更多例子」（2026-12-13 用户要的：终端、Claude Code 的 hooks、Codex 的 notify、快捷指令「打开 URL」各一段能拷贝的，网址方案跟着装的这一份走，单测 `settingsExamplesWork` 拆每段里的网址、Claude Code 那段按 JSON 解）。登记 `generalExternalNotices`、
  `generalExternalFormat`（不登记键）。
- 不做（拍板）：本机 HTTP 接口（Kettu 插件只能走它；第二个人要再拍，到时照 BTT：默认关、127.0.0.1、随机端口、Bearer）、按钮回调
  actions、挂着直到点掉、快捷指令（随 #59 动作入口）、直接认 Claude Code 的 http 钩子格式（2026-12-30 起能用命令行的 `kittytools hook`，见「刘海岛对标成熟产品后做的几项」）；脚本命令 `mode: island` 不动；Windows 不跟。
- 自检：`NotifyLinkTests`、`SystemFocusTests`、`SettingsIndexTests`、`LocalizationTests`；屏外截图 `SnapshotProbeTests/externalNotices()`
  （external- 开头：命令行成功、展开带来源行、问的那条、胶囊出错、设置子页关 / 开、通用页）。手测见 HANDTEST「外部推送上岛」。
  更新日志等发版时写。
- 第 0 批真机（2026-12-09，用户在场）：终端里 `open -g` 发来时 /usr/bin/open 已经退出，`SecCodeCopyGuestWithAttributes` 查不到
  （`open -W` 让它活着就认得出）→ 令牌在、进程已经退出的按「命令行」算（`PublicLinks.hasExited`，发网址的 App、浏览器这时都还开着）。
  再连发时又有一半认不出：`open` 刚退出、还没被 shell 收走（僵尸），签名查不到、`kill(pid, 0)` 却照样成功（`proc_pidinfo` 对僵尸直接失败）→
  改用 `sysctl`（`KERN_PROC_PID`，`p_stat` 是 SZOMB 也算退出），还在退出途中的再等最多 0.5 s（`PublicLinks.identify` 重试）。
  备忘录里的链接认成 `app:com.apple.Notes@/System/Applications/Notes.app`（名字跟系统语言，英文系统是 Notes）；Safari 的发送方位置是
  `/System/Volumes/Preboot/Cryptexes/App/System/Applications/Safari.app`（/Applications 里那个是替身，按 bundle id 认出是浏览器），
  Chrome 认成 `team:EQHXZ8M8AV:com.google.Chrome`，都没理；两个浏览器打开自定义网址前都先问了一次。开发机上同一个 bundle id 的
  Dev 版有好几份时，系统可能把网址交给另一份、新起一个进程（sync-strings 的构建目录就是一份），测之前只留一份登记着。

### 外部的实时活动（issue #112，2026-12-24）
- 外部用户想让 AI 工具、脚本把**一直在跑的事**挂上刘海岛（原来的 `notify` 一条最长 30 秒，没有「进行中」和进度）。评估后推荐最小版，
  2026-12-24 用户「按他的建议都做」。分支 `claude/issues-112-113-cddea2`，2026-12-28 并进 0.12.1。
- **接口定稿**（先于代码写的；**发布后只加不改**：字段名、取值、下面每一条出错时的做法都算接口）：

  `kittytools://activity?id=…&title=…&body=…&progress=…&state=…&openUrl=…&bundleId=…&sound=…&duration=…`（Dev 版 `kittytools-dev://`）

  | 字段 | 写什么 | 不写、写错时 |
  |---|---|---|
  | `id` | 必填，1–128 字节，随便什么字；同一个来源里认同一件事用，不显示 | 没有、空的、超长：整条不认（不截短：截短了两个会撞成一个） |
  | `state` | `running` 进行中、`done` 完成、`failed` 失败、`end` 收掉不出提示；大小写不分 | 不写、不认识的当 `running` |
  | `title` | 一行，最多 80 字 | 沿用这个 id 现在的标题；这个 id 还没有活动就整条不认（`end` 不用标题） |
  | `body` | 最多 400 字 | 没有说明 |
  | `progress` | 0–1 的小数，只看 `running` 的 | 不写、不是数、NaN、无穷：没有进度，只显示在进行；越界的夹进 0–1 |
  | `openUrl` `bundleId` | 同 `notify`（能打开什么也同） | 没有那个按钮 |
  | `sound` `duration` | 同 `notify`，只看 `done` / `failed` 出的那条提示 | 不响；按语气停 |

  - **每次发的都是这一刻的全部样子**，不是只写变了的：没写的字段就是没有（只有标题例外，见上）。丢一条、合并掉几条都不影响下一条。
  - 不分开始、更新：没有这个 id 就开始，有就原地换，开始的时刻不变。
  - `done` / `failed`：收掉活动，出一条普通提示（语气成功 / 出错），之后和 `notify` 一条走同一条路——同一个限频、专注模式时只记进最近的提示、
    不打断自家的提示。**没有这个 id 也照样出**（Kitty 中途重开过、被移除了、插件没添加）。`end` 静默收掉；没有这个 id 就什么都不做，也不为它
    问允不允许。
  - 同一个 id 只在同一个来源里算同一件事：两个来源用同一个 id 互不影响。命令行是一个来源，脚本之间不分——谁都能更新、结束别的脚本的，
    id 要自己起得不撞（说明里写明）。
  - 上限：一个来源同时 3 个、全部来源一共 5 个。满了新的不收；自己有超过 5 分钟没更新的，收掉其中最久的那个让位（脚本被中断、没来得及发
    结束的那种，不然要占一小时）。只挤自己的，不挤别的来源的。
  - 更新：岛上最多每秒换一次，中间的只留最后一次；`done` / `failed` / `end` 当场生效。不用 `notify` 那种「太频繁停 60 秒」：停住的话进度
    就卡在半路。
  - 多久收：1 小时没更新就静默收掉（每分钟看一次）；关总开关、设置里关掉或移除这个来源、点「不再接收」、发送的那个 App 退出（命令行
    没有这一条）时当场收。退出 Kitty 就没了，重开不恢复，下一次更新到了会再出来。Kitty 没开着时系统会先把它打开再交过来（同 `notify`）。
  - 授权、浏览器不认、收拾字、整条 8 KB、「+」当空格、不进日志，全同 `notify`；第一次照样问，点了允许才挂上（等着的是最后发来的那条）。
- 用新的网址、不给 `notify` 加字段：旧版 Kitty 认不出 `activity`，只记一行日志；加字段的话旧版会一条条弹出来。
- **先后**：新的一类 `Island.Activity.Kind.external`，在保持唤醒之上、专注模式里压着的提醒之下——录制、长任务、日程、到点的提醒都排在它
  前面，它盖过保持唤醒、提醒倒数、正在播放、专注模式。不能借 `.progress`：任何一条普通提示都会把那一类收掉，有它在时外来的提示全排着，
  60 秒没动静就过期。
- **样子**：耳朵左边是来源 App 的图标，说得出做到哪了外面再套一圈进度（issue #125，2026-12-29；命令行没有图标，照旧是一圈进度或进行中的符号）、
  右边百分比；卡片前面是来源的图标、最下面「来自「X」」+「不再接收」（同
  外来的提示），按钮是「打开 X」和「移除」。× 照旧只收起卡片。**移除**过的那个 id 之后的更新不再挂上来，直到它结束或者一小时没动静；结果照样出。
  没有刘海的屏上是菜单栏那一项（照旧是单色的符号，不画来源的图标：菜单栏里一个彩色的 App 图标，会当成是那个 App 自己放的）。刘海岛插件没添加时进行中的不显示（同别的活动），结束的那条提示照出。
- **按到的先后办**：发送方正在退出、要等一下才认得出的那条（终端里连发时约一半），后面到的排在它后面——不然先发的「进行中」可能在「完成」之后
  才办，活动又挂回去、一小时没人收。`notify` 一起受益。脚本自己放到后台并行发的，先后管不了。
- 不做：概览列表（刘海岛第 7 批 2026-11-14 已拍板那一张不列活动，往下滑轮换）、按钮回传（issue #113 另走「外部的提问」）、跨重启恢复、系统的实时活动、本机
  HTTP 接口、暂停状态。
- 问允不允许时同一件事只问一次：每秒来一条更新的话，没点、点了 × 之后马上又问就赶不走了；结束的那条（`done` / `failed`）照 `notify` 再问，同一个 id 结束之后再来算新的一件。
- 日志只记挂上、收掉（为什么）、满了没收，同一个来源同一句一分钟最多一次；id、标题、进度都不记。
- 代码：拆网址和记账（上限、过期、移除过的）是纯函数 `Shell/ActivityLink.swift`；入口、授权、上岛在 `PublicLinks`。

### 外部的提问（issue #113 第二步，2026-12-28）
- 外部用户想让 AI 工具在岛上直接问「允许 / 拒绝」、拿到点了哪个。2026-12-24 出方案，2026-12-28 用户拍板两条：带按钮**单独问一次**（以前答应的
  是「显示提示」）、专注模式开着时**不弹**；同日「先写代码」。分支 `claude/issues-112-113-cddea2`，2026-12-28 并进 0.12.1。
- **一条压过所有的**：没点、到点、关掉、撤权、岛忙、锁屏、连不上、崩了，**都不能变成「点了第一个按钮」**。Kitty 只交回点了哪个按钮，不执行命令、
  不打开网址、不判断那个请求在来源那边还有没有效。
- **接口**（**发布后只加不改**）：

  `"…/Kitty Tools.app/Contents/Helpers/kittytools" ask --title 文字 [--body 文字|-] --button 编号=文字 … [--timeout 秒]`

  | 参数 | 写什么 |
  |---|---|
  | `--title` | 必填，一行，最多 80 字 |
  | `--body` | 最多 300 字、6 行；`-` 从标准输入读（`ps` 看得到命令行参数）。结尾的换行去掉、tab 当空格 |
  | `--button` | 1–3 个。编号 `a-z 0-9 - _` 最多 32 个、不重复；文字最多 12 个字。编号留在小工具里，App 只回第几个 |
  | `--timeout` | 5–600 秒，默认 60；从发出算起，排队、第一次问允不允许的时间都在里面 |

  | 情况 | 标准输出 | 退出码 | 标准错误 |
  |---|---|---|---|
  | 点了第一个按钮 | 它的编号 | 0 | |
  | 点了别的按钮 | 它的编号 | 1 | |
  | 没有选择 | 空 | 3 | `timeout` 到点、`closed` 关掉、`blocked` 没允许 / 撤了、`busy` 排满 / 太频繁、`unavailable` 连不上 / 现在不方便 |
  | 参数不对（含 `--help`） | 空 | 64 | 哪里不对 |

  超长、带看不见的字符（控制字符、改方向的、零宽的）**整条拒收，不截短**：批准一条命令时，看不到的那一截可能正是要紧的。退出码 0 只有一种：
  脚本常写 `if kittytools ask …; then`；不用 2（有的钩子把 2 当成「拦下」，没有选择不该变成拒绝）。字数没超、可卡片放不下的（满篇表情、一个
  就占几十个字宽的字符，`Island.fitsCard`）同样不截，回 `unavailable`——不然按钮会被挤出窗口。
- **为什么是包里单独一个小工具**：旧版 Kitty 碰到不认识的参数照常启动、发现已经开着一个就退 0，主程序带参数的话装着旧版的人一运行就等于全允许；主程序
  身上有屏幕录制、辅助功能这些授权，不多开一个能带参数起它的口子。小工具没有任何授权和权利，不读文件、不开网址、不运行东西。Kitty 没开着时当场
  算没有选择，不替用户打开。
- **通道**：数据目录里的 Unix 套接字 `ask.sock`（0600），总开关开着时才听（`Shell/AskSocket.swift`）。不用网址回传（别的 App 能认领同一个网址）、
  本机端口（认不出谁在连）、苹果事件（要「自动化」授权）、登记系统服务的 XPC（多一个后台登录项）。**两头互相核签名**（`Shell/LocalPeer.swift`，
  `LOCAL_PEERTOKEN` 给审计令牌）：App 只收本团队签的、id 是「App 的 id + `.ask`」的；小工具核过对面真是包着它的那个 App 才把字交过去、才信它的回答——
  别的程序先占住套接字也冒充不了。约定（一行 JSON 进、一行答案出）和上面那些上限在 `Shell/AskWire.swift`，两头编的是同一个文件（工程里
  「KittyTools」文件夹给小工具 target 的例外），不抄两份。探针实测：认一次 1–16 ms，等着的一头被强行结束当场知道，沙盒里连不上。
- **来源**：小工具一直等着，沿它的父进程往上最近的那个 App 主程序就是（`AskSocket.app(above:)`；App 包里带的命令行工具、框架里的 Python.app 不算，接着
  往上）；找不到、或者是 Kitty 自己起的，算「命令行」。比 `notify` 细：脚本用 `open` 发的都算「命令行」，带按钮的认成「终端」「Kettu」。同一个终端里
  跑的脚本仍是一个来源——结果只回给问的那条连接，冒充的只拿得到自己那一问的回答。挡不住的：有辅助功能授权的程序能模拟点击；能改你脚本的能把「问」删掉。
- **授权**：名单同 `notify`，多一项 `Source.asks`（没存过 = 没问过，旧名单照样读）。第一次带按钮时问「「X」想用按钮问你」，允许 = 两样都给；不允许：
  以前允许过显示提示的只关掉按钮，没允许过的两样都关。没点、关掉 = 这个来源排着的都没有选择、下次再问。**Kitty 自己问的这两种卡片，图标从来源的
  换成 Kitty 的**（外面的程序显示不出这个图标）。
- **一问的一辈子**（`Shell/PublicLinks+Ask.swift`）：一次一张、连正显示的最多 3 个；限频和 `notify` 同一个数、分开数；岛忙着（`holdsOutside`）、有
  提醒挂着时排着，剩不到 5 秒就不拿出来了；专注模式、锁屏、熄屏、切走时当场没有选择（专注模式的记进最近的提示），问着时锁了也收（专注模式不收）。
  用 `Island.pin` 挂着，owner `external-ask`：别的提示来了先让、收起后换回来，提醒来了整个让出去、处理完再挂。点下去的那一刻再核没过期、还允许着、
  那头还连着；交一次就从名单里拿掉，双击、连点别的都找不到它了。总开关、来源关掉 / 移除、「不再接收」、来源的 App 退出、小工具没了：当场收。
- **卡片**（`Shell/IslandQuestion.swift`）：第一行 Kitty 写「「X」在问你」，来源的字从第二行起、整段露着；按钮单独一行、全是灰的、第一个在最右，
  一行放不下就一个一行；最下面「Kitty 只把你点的告诉「X」」+「不再接收」。出来（和被盖过又回来）的头 1 秒按钮是淡的、点了和按键都不算
  （`Island.questionGuard`）；点岛本身不算选；键盘接过来时一个都不预选，直接按 ↩ 没反应。
- 设置 › 通用 › 其他 App 发来的提示：问过的来源下面多一行「能带按钮问你」，「更多例子」加「等你点一下」。问过什么、点了哪个只进「最近的提示」
  （重开就没了）；日志只记来源、几个按钮、结果是哪一类。
- 不做：「总是允许」「记住选择」（要有也是来源自己的一个按钮）、输入框、图片、倒计时条、颜色、`notify` 网址加按钮、短名字的安装（要的人自己建替身，
  从替身运行也认得）、Windows。
- **不公证的包也能用**（2026-12-28 用户在本机 27.3 开着 Gatekeeper 实测，同样签法的测试 App）：「仍要打开」放行 App 时，系统把包里小工具的下载标记一起改成
  「用户批准过」，从终端直接运行不再评估、不弹框；没放行过的对照弹框、当场被终止（退出码 137）。照这个对照看，App 还没放行就先跑小工具也会被拦，退出码不是 0。
- 自检：`AskWireTests`（约定、上限、看不见的字符）、`AskTests`（排队、授权、撤权、过期、误点）、`AskSocketTests`（真的套接字）、`AskToolTests`（真的起包里
  那个小工具，看输出和退出码；冒充的一头）；截图 `external-question-*`。手测见 HANDTEST「别的程序带按钮问你」。

### 快捷键叫出翻译浮窗慢（issue #81，2026-12-09）

外部报告：按全局快捷键叫出翻译界面要等一会儿，比快捷键叫出 Sublime Text 慢；版本、哪个快捷键、慢多少都没写。
新探针 `KittyToolsTests/TranslateHotkeyProbeTests.swift`（按需开、用法在文件头，-O、每组一个新进程、屏外屏上各两轮）量了每一段：

| 段 | 改前 | 改后 |
|---|---|---|
| 开机后第一次 ⌥T 到首帧（建 SwiftUI 树 + 第一次排版） | 103–109 ms | 15–30 ms（开机闲下来时预排 65–74 ms、+5.3–5.6 MB） |
| 之后每次 ⌥T、空闲回收之后 | 1–9 ms | 不变（空闲回收不动翻译浮窗） |
| 第一次划词：三张结果卡第一次画 | 60–76 ms，之后 15–30 ms | 不变（预排的是空浮窗） |
| 语言检测（划词、复制即译在浮窗出来前同步做） | 第一次 8–15 ms，之后 2–7 ms | 不变 |
| AX 读选区（前台 Chrome） | 20 / 3 / 0.1 ms，都读不到 → ⌘C 兜底 | 不变 |
| ⌘C 兜底、剪贴板一直不变（没选中字、前台不理 ⌘C） | 529–686 ms | 焦点在系统输入框、AX 报空选区时不再等；Chromium / Electron 照旧 |
| 出场动画 | 0.12 s 淡入，`makeKey` 当场做，动画期间就能打字 | 不变 |

用户 2026-12-09 三项「全部按推荐」，三个提交：
- `77aecf62` 翻译浮窗接进 `prewarmPanels`（翻译开着才做），同启动器、剪贴板的 P7（mac-overlay-panel §1「屏外预排」）。
- `11c0fc8a` `SelectionReader.outcome`：AX 读成功、选中的是空的、焦点是系统文本框 / 文本区 / 组合框就是没选中，不发 ⌘C；网页区域、
  自绘视图报空可能只是没实现，照旧 ⌘C（mac-translate §5）。副作用：编辑器没选中时 ⌘C 拷整行的，AX 报空选区的话以后是输入翻译、不翻当前行。
  没做：缩短 ⌘C 的 500 ms 上限（没有慢 App 的实测）、先露出不当 key 的浮窗再取词（碰 mac-overlay-panel §6 红线，而且那半秒里打的字会落到前台 App）。
- `19c17aa2` 划词、输入翻译从快捷键来时，按下（Carbon 事件自己的时刻）到露出超过 150 ms 记一条 `Log.hotkeys`，分按下到回调、取词、回调到露出，只有毫秒数。
  报告人补信息时请他贴这几行：系统把按键交给 App 之前就慢（App 被挂起、主线程忙）这一段本机量不到。
同日用户录屏另报：⌥T 连按时浮窗一出来卡片先是红字「已中断，点重试重新翻译」再淡成骨架。原因是收起时 `cancel()` 把没出完的卡标成中断、
收着的窗口里画成了红字，再打开时换回等待带着 0.18 s 交叉淡变。`a9426e4b`：浮窗收着时的变化不带动画（`TranslatePanelView` 的 `.transaction`），
`OverlayPanel.present` 露出前先排一遍；单测 `TranslatePanelReopenTests`（修前第一帧 378 个红色像素，修后 0）。
手测在 `HANDTEST.md`「快捷键叫出翻译浮窗（issue #81）」。更新日志等发版时写。

### 菜单栏收纳（插件，2026-12-09 立项）

把别的 App 的菜单栏图标收起来、要时叫出来（对标 Bartender / Ice / Thaw / Hidden Bar）。2026-11-23 issue #49、11-25 #53 曾答复「暂时不做」（27 起整条菜单栏由系统画、
只能靠私有接口）；12-09 用户先要 Bartender 那样的、同日又有用户要 Ice 的（「mac 系统版本低，没有 27 的折叠」），再说「要做就做最好的，比市面上都好都丰富」。
拍板页 https://claude.ai/artifact/3Pc1y2HDTK7XLhWtaCJESP（第 4 版「完整版」，18 项，2026-12-10「全部按推荐」）；四份调研全文、本机探针源码和日志在
协调会话的共享笔记 `local_52cd15e9…/menubar-manager-2026-12-09/`（`features-matrix.md` 21 个产品 × 约 90 行功能、`user-voice.md` 5 个开源项目 2,285 条 issue
+ V2EX、`feasibility.md` 每项在 27 和 15–26 上怎么做、`oss-report.md`、`notes.md` 探针结果）。工作树 `kitty-tools-menubar-manager`（分支 `menubar-manager-wip`，从 origin/macos 439c64aa）。

- **27 上的系统事实**（27.0.1 本机探针）：菜单栏由系统进程 MenuBarAgent 画成每块屏一扇窗口，第三方图标没有自己的窗口（15–26 上一个图标一扇 25 层窗口）；
  辅助功能读 MenuBarAgent 的窗口一次拿到全部**看得见的**图标和主人（第一次 236 ms、之后约 5 ms），第三方图标的叶子 `AXButton` 都能 `AXPress`；
  宽分隔线被踢出菜单栏（600 点宽的根本不出现）。私有框架 MenuBarClientCore 的考试模式白名单（`MBAssessmentModeAssertion` + `MBAssessmentModeConfiguration`
  `initWithAllowedSystemItems:allowedBundleIdentifiers:`，两个参数都要 NSArray）按 App 藏：Apple Development 签的调用方能开、约 0.05 s 生效，
  **放行的 App 不在「应用程序」文件夹里照样被藏**，输入法（`com.apple.TextInputMenuAgent`）、`com.apple.systemuiserver` 能按 bundle id 放行，
  「正在播放」怎么放行都被藏，**调用方退出 1.5 s 内全部恢复**。别家实测：白名单开着时专注模式、隔空投送、实时活动、麦克风 / 摄像头的胶囊也藏，
  点时钟 / 电池 / Wi‑Fi 没反应、🌐N 不灵；`MBUtilities`（排序、列表）要私有权利，调不了；所有屏同一套、只能按 App。
- **拍板（全部按推荐）**：D1 完整版，40 项里做 33 项（5 项现有产品都没有）、分 6 批约 3.5 周；D2 27 上默认白名单，设置里能换成拨系统设置
  「允许在菜单栏中显示」的开关（`trackedApplications` 的 `isAllowed`，要用户选一次控制中心的偏好文件或完全磁盘访问，没有白名单的副作用），两种都做；
  D3 15–26 两条分隔线（小箭头左边收起、再往左始终隐藏，用户自己 ⌘ 拖）；D4 Kitty 不在「应用程序」里时（白名单方式）不收、说清为什么；
  D5 白名单收着时指针一进右边系统图标那一段就先放开（只听不拦、不发输入）；D6 麦克风 / 摄像头一开始用就展开一次、岛上说谁在用；
  D7 面板有屏幕录制就用真图标（每次展开时顺手截、缓存），没有用 App 图标（**2026-12-12 用户改成一律 App 图标**，见第 3 批）；D8 刘海岛插件添加了时点刘海那一张加一排收起的图标；
  D9 启动器和面板都能搜，连图标菜单里打开过的项；D10 按条件露出（App 在前台、电量低 / 充电、断网、专注模式、开会、接外接屏）；
  D11 演示模式（手动 + Kitty 录屏、截全屏、屏幕镜像时自动，敏感 App 点也不出）；D12 不替用户排先后；D13 不做菜单栏底色；
  D14 图标间距放「高级…」、写清要重开各 App；D15 名单、配置档、条件跟导出走，跨 Mac 同步默认关能开；D16 插件「菜单栏收纳」（Menu Bar Tidy），
  「桌面」组，默认不添加，辅助功能必要、屏幕录制和系统偏好文件可选，添加状态不跟同步；D17 别的收纳工具在跑时不收、页顶橙字，白名单方式下不碰系统设置；
  D18 先不做：图标变了就露出、Touch ID、脚本做的自定义图标、刘海小组件。
- **分批**：1 核心（27 白名单、三段名单、小箭头、快捷键、自动收回、新图标去向、输入法默认常显、不在「应用程序」不收、麦克风摄像头、崩溃 /
  系统进程重启后恢复、别家检测）→ 2 15–26 分隔线 → 3 收起图标的面板 + 刘海岛一排 → 4 搜索和展开方式 + 时钟 → 5 条件、配置档、演示模式 →
  6 系统开关方式、间距、导出同步、网址调用。每批：评审、全量单测、lint、一个提交；会动菜单栏的探针先问用户。
- **第 1 批（核心，27）**：`MenuBarTidy/` 五个文件（§4 表）+ `Settings/MenuBarTidyTab.swift`。插件声明（「桌面」组、辅助功能、添加状态
  和名单留在本机）、两个全局动作「显示收起的图标」「显示全部菜单栏图标」（加在枚举末尾、不设默认键；菜单栏子菜单、启动器、速查表，
  主界面只摆第一个）、小箭头（‹ / ›，⌥ 点全部、右键菜单）、自动收回（指针在菜单栏上、101 层的弹出菜单开着时等）、切 App 时收回
  （同样等）、新出现的图标（常显 / 收起 / 问我，第一次读到的一律常显）、输入法和 SystemUIServer 没写进名单也算常显、麦克风 / 摄像头
  开始用时全部展开（不管开没开白名单每秒看一次，免得拿着过时的值）、不在「应用程序」里 / 别的收纳工具在跑时不收、系统菜单栏进程
  换了（每 30 秒看一次）和醒来时重开。评审改的：在跑的 App 改用 KVO 看 `runningApplications`（只住在菜单栏里的 App 系统不发启动 /
  退出通知）；白名单回话之前不撤、回话了过时的再撤（不然晚到的那份没人拿着）；没开成的下一次不按「名单一样」跳过、每 10 秒重试；
  白名单只按能有菜单栏图标的 App 算（纯后台进程起落不跟着换名单、系统菜单栏不反复重排）；只在这个插件的偏好变了时动。
- **第 2 批（15–26）**：`MenuBarTidy/MenuBarDividers.swift`（§4 表补上）。小箭头左边两条分隔线（| 收起、‖ 始终隐藏，autosaveName
  记位置；小箭头先建、线后建，新建的状态栏项排在最左，第一次添加什么都不藏），收着时 | 撑到屏宽两倍（500–10,000 点，照 Hidden Bar），
  展开时 ‖ 撑开，全部展开都不撑；公开接口、不要授权、不管 Kitty 装在哪。15–26 上没有名单：设置页第一组换成「怎么收起」一句，
  「新出现的图标」「麦克风、摄像头」不出（SettingsIndex.isShown 跟着；「全部改回常显」后来并进一键还原），新出现的 App 不记、不问（「新出现的图标」2026-12-30 起也出了，见本节最后一条）。
  有刘海时设置页列出被刘海挡住的 App（辅助功能读每个图标的位置，和刘海那一块重叠的算；`MenuBarSections.coveredByNotch`），
  点开它们的面板在第 3 批。这台是 27，只能靠单测和屏外截图，真机项在 HANDTEST「菜单栏收纳第 2 批」。
- **第 3 批（面板、分组、刘海岛一排）**：`MenuBarTidy/MenuBarPanel.swift`（面板：模型、格子、键盘）。
  点小箭头默认「有刘海时用面板」（小箭头在有刘海的屏上开面板，别的屏照旧在菜单栏上露出来；能改成总是面板 / 总是露出来，⌥ 点一律全部露出来）；
  新全局动作「打开收起的图标」（加在枚举末尾、不设默认键，面板开在小箭头下面 / 指针旁边 / 屏幕上方，设置能选），小箭头右键菜单加「打开面板」。
  面板一个图标一格（5 列），按用户起的分组 → 收起 → 始终隐藏排，15–26 另有「被刘海挡住的」一组；每格右上角一个字母（名字的首字母、中文转拼音，
  撞了取名字里下一个、再按 A–Z 补，`MenuBarSections.hints`），方向键、↩ / 空格、右键 = 它的右键菜单（`AXShowMenu`）。
  点一个：27 把那个 App 临时放进白名单（`revealing`）、等它真的画出来（最多 1 秒：按没画出来的图标会把系统菜单栏卡住）再按；15–26 先展开、
  等 0.25 s 再按；等 1 秒还没画出来就不按（岛上说一声）；只有这一下自己放出来的，它的菜单关了、指针离开菜单栏 1 秒后收回（用户本来展开着的
  不替他收；换了状态就不再单独放）。`AXPress` / `AXShowMenu` 报 `cannotComplete` 算送到（菜单开着时它要等菜单关了才回话），不补按。
  点小箭头时按下那一下先被当成点了外面收起面板，刚收起 0.4 s 内不再开。格子和刘海岛那一排**一律画 App 图标**（2026-12-12 用户「不能直接拿到
  应用的 icon 吗？没必要自己绘制」）：原来 D7 的真图标是截一条菜单栏裁出来的，带着半透明菜单栏后面的壁纸色；图标刚放出来时辅助功能的
  位置先到、画面还没挪，裁到的是小箭头。开源的 Thaw（Ice 的分支，支持 27）只截系统菜单栏进程那扇窗口拿透明底的字形，再配一整套等画好、
  认出截到溢出箭头、重截的规矩（约 50 个文件），不值得。一个 App 有几个图标时格子名字带序号（「Stats 2」，同搜索）。读系统菜单栏画着的图标在主线程外。分组存 `Prefs.menuBarTidyGroups`（{bundle id: 名字} 的 JSON，名字去空白、
  40 字以内，留在本机同名单）；设置页每个 App 一行多一个分组菜单（15–26 上也列出扫到的 App，只能分组）。刘海岛（D8）：那一张上一排收起的图标
  （最多 9 个、占掉最近的提示两行），点了先收起那一张再打开；设置 › 刘海岛「列出收起的菜单栏图标」（`Prefs.islandMenuBarIcons`，默认开，
  菜单栏收纳插件没添加时这一行和那一排都不出）。辅助功能读别的 App / 系统菜单栏进程时每个元素都设 0.25 s 超时（超时只管设过的那个元素）。
  真机项在 HANDTEST「菜单栏收纳第 3 批」。
- **第 4 批（搜索、展开方式、点时钟）**：`MenuBarTidy/MenuBarSearch.swift`（行和配法）、`MenuBarReveal.swift`（展开方式的监听）。
  搜索（D9）：启动器新的行种类 `menuBarItem`（图标一行「菜单栏图标」、记下的菜单项一行「菜单项」，排在前台 App 的菜单项后面，不当默认选中），
  面板里按 / 或 ⌘F 进搜索（键盘在面板的 KeyView 上，不经输入法，中文按拼音、首字母配）。图标的菜单是点开时才有的：从面板 / 启动器打开过一次，
  当场读一遍（`MenuBarItems.readMenu`，主线程外 0.5 s 封顶）记进 `Prefs.menuBarTidyMenus`（这台 Mac 自己的，不注册默认值、不导出不同步；
  标题去「…」，超过 60 字的不记，最多 3 层、150 条）。评审后加的隐私护栏：只新记**这次运行里两次打开都一样**的项（剪贴板条目、网速这类会变的
  留不下来；上一次读到的只在内存），剪贴板、密码、日程、聊天类 App（`MenuBarSections.privateMenuApps`）和剪贴板「不记录的 App」不记；读空的不动、
  读完的拿掉菜单里没了的、没读完的一条不丢。只打 App 名字不列它的菜单项（至少一个词要对上标题）。按一条记下的项 = 打开那个图标、按标题一级级找到
  按下去：找不到就收起菜单、从记录里删掉、岛上说；灰着的、App 不接的只说一声不删。行（含拼音）在图标、记录变了时才重建。设置「记下图标菜单里的项」
  （默认开，关掉无条件全部忘掉）。
  展开方式（默认都关）：悬停在菜单栏空白处 0.4 s 展开、点空白处展开 / 收起、在菜单栏上滚动（手指往下拉 8 点展开、往上推收起，一次手势算一下，
  自然滚动两种方向都按手指算）。只听不拦：全局鼠标监听，不建事件拦截、不发输入；空白处 = 菜单栏那一条减去前台 App 的菜单标题、所有图标
  （27 读系统菜单栏进程，15–26 读 25 层窗口、本 App 撑开的分隔线不算）、刘海；前台 App 的菜单标题辅助功能只给活动那块屏的，平移到每一条上。
  只认此刻真画着菜单栏的那几条（窗口服务器 24 层的菜单栏窗口在不在：全屏 App、自动隐藏菜单栏时顶上是 App 的内容）。悬停到点、点下去时现读一遍
  再判断；没有辅助功能授权时悬停、点空白处都不做。普通鼠标滚轮按行报，乘 16。15–26 收着时空白处是本 App 撑开的分隔线：移动、滚动另用本地监听收
  （撑开时给那扇窗口开 mouseMoved），点它只在开了「点空白处」时算。点时钟（D5，27 白名单方式）：指针进最左边系统图标（AXIdentifier
  `com.apple.menuextra.*`）到右端那一段先撤白名单（`suspended`）；离开后先等 0.8 s（边上来回晃不反复开关、点 Wi‑Fi 往下移时面板还没出来），
  弹出菜单 / 控制中心 / 通知中心开着再等、最多 30 s，再开回（默认开，设置能关）。要藏东西时指针已经停在那一段上（停在时钟上滚动收起）也先放开；
  放开期间麦克风开始用照样展开一次。🌐 N 打开通知中心帮不上。`MenuBarItems.menuIsOpen` 认通知中心那一扇（notificationcenterui、差不多屏幕高）。
  触控板手势：手势动作表直接列全局动作，菜单栏收纳的三个已经在里面，不用另接。真机项在 HANDTEST「菜单栏收纳第 4 批」。
- **第 5 批（条件、配置档、演示模式、刚打开先露）**：`MenuBarTidy/MenuBarSignals.swift`（此刻的情况）。每个 App 一行的按钮换成「⋯」菜单
  （放进分组 / 收着时也露出来 / 演示时藏起来），行下面一行小字说它挂了什么。按条件露出（D10）：在前台、电量低于 10–50%（没充电时）、在充电、
  断网、专注模式开着（任何一个；指定某个模式要先列得出这台 Mac 有哪些模式，同 SystemFocus 的 ponytail）、日历里此刻有日程（NextEvent.inMeeting，
  只在已有授权时读、一分钟最多一次；设置里勾它的那一刻问授权）、接着外接屏；满足任意一条就露。都是 Kitty 已经在用的信号，每秒读一次
  （MenuBarTidy.evaluate，网络监听只在有人用「断网」时开，专注模式要跑起来由 SystemFocus.wanted 加的 menuBar 管）。27 并进白名单的放行，
  15–26 整段展开、都不满足了收回（只收自己展开的，用户中间动过就不管）。存 `Prefs.menuBarTidyConditions`（留在本机）。
  配置档（27）：几套三段名单（`menuBarTidyProfiles`、在用的 `menuBarTidyProfile`，留在本机），`menuBarTidySections` 一直是在用的那一套，
  换的时候先存回再换上；可设自动切换条件（外接屏、专注模式、开会、充电、断网；第一套满足的，都不满足回默认；只在自动目标变了时换，手动换过的
  不被每秒拉回去），新全局动作「切换菜单栏配置档」按顺序换、小箭头右键「配置档 ›」。15–26 上图标归哪段看位置，换名单换不动，没有配置档。
  演示模式（D11）：手动开关（新全局动作「菜单栏演示模式」、小箭头右键、设置；不存偏好，重开就关）+「Kitty 截图、录屏和投屏时自动打开」
  （默认开：截图 / 录屏框选到出完图、录着、有屏在镜像）。开着时要藏的 App（`menuBarTidySensitive`，每个 App 的「⋯」里勾，留在本机）
  27 上什么状态都藏（plan 的 `hiding`，面板放出来、条件满足也不放），面板、刘海岛、搜索都不列，点了不打开；15–26 要露的那段里有它就不展开、
  岛上说。截图前 `AppDelegate.beginCapture` 先等它藏好（27 看系统菜单栏画没画它、最多 0.3 s；15–26 等 0.25 s）再冻结；没挑要藏的 App 时一步都不多等。
  刚打开的 App 先露 8 秒（默认开，Ice 有）：27 临时放行收着的那个 App，15–26 读到新 App 的图标在收起那段时整段展开 8 秒；插件刚开的半分钟里不做。
  评审后改的：换配置档三个键一起写（写到一半 prefsChanged 不读回旧的），`lastAutoProfile` 只在配置档的条件改了时清（别的偏好一变就清会把
  手动换过的拉回去）；先露几秒的到期了照样重开白名单；D5 放开着、演示模式开着时只藏要藏的那几个；截图按次数记（两次会叠着）；15–26 条件只在
  新满足时展开、在始终隐藏段的全部展开、被演示模式挡住的静静跳过，收起后重读一遍图标位置；勾「开会时」先要到日历授权才勾上；网络变了等 3 秒稳住；
  自动开着时手动关不掉、岛上说什么时候自己关；面板开着时演示模式开了是重填、不收起。真机项在 HANDTEST「菜单栏收纳第 5 批」。
- **第 6 批（图标间距、名单跟着同步、内存）**：`MenuBarTidy/MenuBarSpacing.swift`。设置 › 菜单栏收纳 多了「高级…」（`.advancedSheet`）：
  图标间距（D14）四档 标准 / 紧凑 / 更紧 / 最紧（`NSStatusItemSpacing` / `NSStatusItemSelectionPadding` 16/16、10/12、6/8、2/4，
  公开的 CFPreferences 写这台机器的全局偏好，标准 = 删掉两个键；别处改成别的数时显示「别处改过的」），系统只在 App 建图标时读：「重新打开它们…」
  确认后一个个礼貌地退出（10 秒没退的跳过）再在后台打开，不含 Kitty 的两个版本和系统的，系统图标要重新登录；「正在重开」记在 MenuBarTidy 上
  （换一页回来不会叠着开第二轮），确认框列的那几个就是要重开的（不再重算）。读的时候所有机器那一层（`defaults write -g` 写的）有值也算
  「别处改过的」，选「标准」两层都删。移除插件不改回来（说明里写了）。导出（D15）：名单本来就跟着导出，评审发现三段名单、分组、条件、
  配置档这几段 JSON 按 `.string` 的 4096 字上限走，配置档一多就从导出里消失、导入时被删回默认——改登记成 `.text`（65,536）。
  内存探针加了第 8 节（`TEST_RUNNER_KITTY_MEMORY_PROBE_ONLY=menubar`，2026-12-10 Debug 屏外）：面板 30 格（当时带真图标），热身后每开一次 +2 MB、
  放掉回落；搜索的行最坏（30 个图标各记满 150 项、4530 行带拼音）+9 MB，挂到空闲回收上丢掉（`dropSearchCache`，下次搜时重建）。
  **没做的**：名单跨 Mac 同步（D15 的「能勾」）——先做了一版（这台的开关拨开时六个名单键进设置同步），评审推演出会丢数据：整串 JSON
  按后改的赢，会把另一台没装的 App 的设置抹掉；在用哪套配置档跟着这台的屏幕、Wi‑Fi，同步过去就挂在别人的配置档上；先开开关后加入同步，
  第一次合会清空本机名单；停一阵再开会把别台这期间改的翻回去。要做得另走一类 SyncSource、一个 App 一条（同状态屏的状态），在用哪套留在本机，
  这一版撤掉了，名单照旧留在本机（`SettingsSync.localKeys`）。D2 拨系统设置「允许在菜单栏中显示」的收法——开源代码里找不到 `trackedApplications` 每一条的写法（Thaw 3 的在闭源的
  PlatformRuntimeKit 里，Ice #995 用的是白名单），盲写会弄坏用户的系统设置。2026-12-10 晚用户点头跑了只读探针（打开面板里选文件就能读、
  不用完全磁盘访问）：顶层 `trackedApplications` 是一段 Data，里面是二进制 plist 的数组、键值交替（Swift 编码非字符串键的字典），键
  `{bundle: {_0: <bundle id>}}`，值 `{isAllowed, location: {bundle: …}, menuItemLocations: [{bundle: …}]}`。同晚用户点头跑了写入探针：
  `_CFPreferencesSetValueWithContainer` + `_CFPreferencesSynchronizeWithContainer`（经 cfprefsd，container 是组容器根目录）把一个 App 的
  `isAllowed` 改成 false，图标当场消失、不用推菜单栏，改回后回来、一字不差（第一轮会话中断把用户的 Clash 关着了，已恢复；之后的探针被打断也会先改回）。
  第一次要在打开面板里选那份文件，之后读写不用再选；详见共享笔记 notes.md。**做了**（同晚用户「做 D2」，见下面「D2 系统开关」）；网址调用（`kittytools://menubar/…`）等公开网址入口（PublicLinks，issue #78）合进这个分支再接。真机项在 HANDTEST「菜单栏收纳第 6 批」。

- **D2 系统开关（27.0）**：`MenuBarTidy/MenuBarSystemSwitch.swift`。设置 › 菜单栏收纳「收起方式」：白名单（默认）/ 系统开关（`Prefs.menuBarTidyEngine`，
  留在本机）。换成系统开关时没选过那份文件的先弹打开面板选一次（`requestAccess`，cfprefsd 才肯读），选了读得到才换。这种方式下不开白名单：
  `apply` 照同一份 `MenuBarSections.plan`（状态、面板放出来的、条件、刚打开先露、演示模式要藏的都算）得出「此刻该藏哪些」，按
  `MenuBarSystemSwitch.plan` 拨：只关开着的（用户自己关掉的不记账、不碰）、只开账上的；账本 `Prefs.menuBarTidySwitchedOff`（这台自己的、不注册默认值）
  **先记账再写**，写成了再把打开的从账上去掉；该藏的没变就不读写 cfprefsd（`switchedTo`），读写不成就退回白名单。停（移除插件、退出）、换回白名单、
  启动时插件没添加着（上次收着时崩了）都按账打开回来、清账。用不着白名单那些补救：D5 放开、麦克风展开都不做；Kitty 不在「应用程序」里也能收
  （`outsideApplications` 只拦白名单）。读写走 cfprefsd 的私有 `_CFPreferences{Copy,Set,Synchronize}…WithContainer`（按名字现取，取不到就没有这种方式；
  选了才用它）。评审后改的：启动时插件没添加着按账打开那一步挪到真会走到的地方；打开不成（读不了）时岛上列出还关着哪几个、给「打开系统设置」，
  换回白名单后每 10 秒再试；打开的那几个等 2 秒复查读回来确认开着了才离账（写完被系统菜单栏进程整段盖回去的，复查时再打开），`restore` 只清读回来
  确认了的；读之前先同步、写之前再读一次，别人刚改过就重读重算（.stale），写完只核对改的那几项、同步的结果不再丢；账本先落盘
  （`synchronize`）再拨；Kitty 的正式版、Dev 版都不碰；「收起方式」不注册默认值（导入、备份换不了它）、不再在白名单框架没了时悄悄换过去；
  面板点开一个用户自己关掉的，说它在系统设置里关着（不是放不下）。真机项在 HANDTEST「菜单栏收纳 D2」。

- **系统开关失效（2026-12-15，#101）**：27.2.1 用户报告文件已改、回读一致，但系统拒绝偏好读写，图标仍在。能用只在 27.0.1 上验过
  （12-10 的探针；本机 10-16 装 27.0.1、12-15 直接升 27.3，27.1、27.2.0 都没验），保守起见，27.1 起不加载这组函数（12-17 核对后从 27.2 收紧：
  27.2.1 的现场回读就是一致的，27.1 上要是同样被拒，同步结果和回读都拦不住），
  不请求文件授权、不试写、不自动恢复或重试。插件启动时已选系统开关的改回白名单，岛上说明。旧账仅供核对，设置页列出 App，用户点「已核对」
  才清账，不改系统设置；卡片下面一句「重启后要是哪个图标不见了，也在那里打开」（磁盘上那份可能还是关，重启后 cfprefsd 从磁盘读时可能生效，
  Kitty 不自己改回那份文件）。插件没添加着、账上有记录时，启动只在换回白名单的那一次说（`fallBackIfUnavailable`），账留着等插件再添加时列出来
  （原来每次启动都弹、插件没添加时又点不到「已核对」）。27.0 上同步失败不再取缓存，写前读不到按失败处理，读到不同内容才重算，确定要写才记账。切换后读写失败
  立即换回白名单，按原来的名单和展开状态重新应用。手测见 HANDTEST「菜单栏收纳 #101」。

- **一键还原**（2026-12-10 用户「做一个一键还原的开关，防止用户误操作」）：设置 › 菜单栏收纳「出了问题」的「一键还原…」（原来的「全部改回常显」并进来）
  和小箭头右键菜单，先弹确认框说清做什么（`MenuBarTidy.restoreExplanation`）。`restoreEverything`：关掉演示模式、换回默认那套配置档、系统开关方式下按账
  打开回来、收起方式换回白名单（删掉那个键）、图标间距改回系统默认（两层都删，改过的提醒要各 App 重新打开）、名单全部改回常显、收起（什么都不藏）；
  15–26 只能全部展开、不自动收回。分组、配置档里存的名单、记下的菜单项不动；打不开回来的照旧岛上列出来。真机项在 HANDTEST「一键还原」。
- **面板与图标操作（2026-12-14，#97、#98，覆盖前面第 3–5 批的旧交互）**。默认紧凑横条（36 点一格，最多两行，再多滚动），
  设置 › 菜单栏收纳 › 面板布局可选五列网格。非激活浮层切换搜索、范围时按原锚点重算大小。按范围过滤再分组，普通面板和刘海岛
  只列收起、被刘海挡住的，启动器另含常显。面板模式下 ⌥ 点小箭头或点末尾的「…」单独看始终隐藏的，关闭开关后按收起处理。
  搜索也按范围，执行前重新核验。自动条件和刚启动时的临时露出跳过始终隐藏，演示模式的敏感项优先；系统图标临时放开、麦克风和摄像头
  开始使用时的保护措施保留。第三方图标继续用 App 图标，不截屏。控制中心、系统菜单按每一格的辅助功能标识取名称和符号，
  读不到标识时尝试描述和标题。按位置排序时名称与按钮一起排，借位后按窗口编号核对，避免同一进程的图标换序后点错。
  - #97 左右键在核验过的槽位各只投递一次鼠标点击，指针归位。不再用打开新窗口推断 AXPress 有效（Electron 给的弹窗锚点可能是零），
    忽略旧 menuBarTidyPressMethods。设置里单个 App 的「⋯」可手动选「用辅助功能打开图标」（仅左键，名单只存本机）。
    27 单屏、多屏都在用户所在屏的菜单栏上连续两次核验 MenuBarAgent 的槽位，刘海后面、重叠、没画出来都不点。
  - 15–26 先查原位，再尝试只借一个图标。借不到时提示，保持分隔线不动（2026-12-15）。窗口服务器会把完全推出屏幕的窗口也标成
    在屏上，按实际坐标分开借位源和可点击的位置。源窗口和归还邻居读含屏外的 25 层窗口，核验桌面、菜单栏行、进程、
    窗口编号、辅助功能位置。借位落点和点击只认屏上。借用原有 MenuBarMover 的 ⌘ 拖动，MenuBarReveal 忽略自己的事件，
    操作串行；等菜单和挂在图标下面的新窗口（`MenuBarSections.isPopup`：顶边贴菜单栏、横向罩住图标、不到半条菜单栏宽）都关了再归还，
    点了打开的主窗口不算（核对时发现：原来算进去，主窗口开多久图标就借多久，期间面板点别的静静没反应）；又点了一个时最多等半秒，
    还开着也先还。挪回前退出 Kitty 或移除插件，图标会留在小箭头旁。
  - 面板 ⌥ 右键、设置每行「⋯」可以直接移到三区。15–26 临时展开，按单个图标移动到分隔线旁，核对实际分段并恢复原状态；
    27 按 App 改名单，仍由 apply 使用现有白名单或系统开关账本。真机项在 HANDTEST「菜单栏收纳 #97、#98」。
- **收纳复查（2026-12-15）**。只把进程号和 bundle id 的新组合视为启动，退出时撤掉旧图标。多开按 App 合并，唤醒和显示器变化后重读。
  - 扫描有 3 秒上限，先读控制中心和系统菜单，再读上次已有图标的进程。鼠标监听按开启的手势选择事件，只用 ⌘ 拖动时不监听移动和滚动。
  - 27 上面板临时放行只保留最后一个 App，单独等菜单关闭，保留原来的展开状态和倒计时。同 App 的图标没有到齐时不按序号点。
    系统图标之间夹着第三方图标或 Kitty 时，指针经过它们不触发临时放开。27.0 系统开关数据重复或损坏时不据此改写或清账。
  - 面板区分等待、需要辅助功能和空列表。记菜单只保留两次都出现的项，控制中心和排除名单里的 App 不记，旧记录一并清掉。
    同一级菜单有重名时不代点。15–26 演示模式和面板共用扫描时的分段，临时借位期间不因自动条件展开整段。
- **照 Ice 的操作**（2026-12-12，0.11.0 测试包用户「打开菜单栏收纳后看不到小箭头」，用户「尽量保持和 ice 的操作一样」；
  同日用户在合包会话里选了「A 画进 Kitty 图标里」（Kitty 图标藏了就退回单独的小箭头）和 15–26 的分隔线「像 Ice 那样摆」——
  **推翻第 2 批「第一次添加什么都不藏」**：竖线紧贴小箭头左边，第一次添加就把 Kitty 左边的图标全部收起，27 同样照位置收起；
  另两项也是同日用户选的：「照 Ice 默认不建」（「始终隐藏」默认关）、「保持默认常显」（27 新出现的图标默认常显，不跟 Ice）；拍板页
  https://claude.ai/artifact/EWoxYPuES8nZqTc8wq7xsu，只读了 Ice 的 README、发布说明、issue 和 Thaw 的公开文档，没看代码）：
  看不到的原因是小箭头是单独的状态栏项、建的时候排在最左，图标一多就被刘海挡住 / 收进 27 的 «。**本机 27.0.1 探针**：新建的状态栏项
  一律排在已有图标的最左，本进程偏好里的「NSStatusItem Preferred Position」只决定几个新项之间的先后（给 0 也排最左），位置由系统菜单栏
  进程自己的表记——单独一项摆不到 Kitty 旁边。所以**小箭头画进 Kitty 自己的图标里**（`StatusItem.arrow`，同一格「‹ 🐱」：点左边那一块是
  小箭头、⌥ 点、右键 / ⌃点是它的菜单，点猫照旧；27 上左键由系统的展开界面接口叫开，按那一刻指针在哪半边分；角标贴着猫；Kitty 图标
  藏着时退回原来单独的小箭头——27 上它排在最左，图标多时可能被挤到刘海后面），Kitty 图标就是界线（同 Ice 自己的图标和「隐藏」线挨着）：15–26 第一次添加
  （`Prefs.menuBarTidyLaidOut`，这台自己的）时把竖线摆到 Kitty 图标紧左边（建之前写系统记位置的键 = Kitty 的位置 + 1；Kitty 的位置先读
  系统存的，没存过按离屏幕右边多远算，`MenuBarSections.anchorPosition`），测试包里已经建过的拿掉重摆；27 第一次添加、名单还空着时
  Kitty 左边的 App 记成收起、右边的常显（`firstLayout`），已经排好的不动。按住 ⌘ 在菜单栏上按下先全部露出来（Ice 0.6.0），27 上松手后
  那个 App 的图标落在 Kitty 图标左边 = 收起、右边 = 常显（`dropped`，岛上说一声；一个 App 有图标在右边就算常显）；「始终隐藏」默认关
  （`Prefs.menuBarTidyAlwaysHidden`，Ice 0.11.3；关着时名单里的始终隐藏算收起、15–26 不建双线，打开时双线建在最左（⑬ 起；原来摆到竖线紧左边）；名单里已经有
  始终隐藏的这台替他打开；留在本机）；点空白处露着再点，开着始终隐藏时连它一起露、关着时收起（`emptyClicked`，Ice 0.6.2）；悬停多久
  能调（`Prefs.menuBarTidyHoverDelay`，0.2–1.5 s，默认 0.4，Ice 0.10.4）。保持我们的：27 新出现的图标默认常显（Ice 默认进隐藏段是它被
  抱怨最多的）、有刘海时点小箭头自动开面板（= 自动打开的 Ice Bar）、几秒收回 / 切 App 收回。不做：右键菜单栏空白处出菜单、露出时藏 App 菜单、
  菜单栏底色、换小箭头的样子、拖动排版界面。27 上 ⌘ 按下时换白名单会让系统菜单栏重排、可能打断第一次拖动，15–26 的摆法这台跑不到，
  都在 HANDTEST「菜单栏收纳照 Ice」。
- **演示**（2026-12-11，0.11.0 发版前用户「做演示再发」）：设置页头下面和介绍页上一块同样的舞台（`Settings/MenuBarTidyDemo.swift`，共用
  `DemoStage` / `DemoFocus` / `DemoDesk`）：左边放大的菜单栏右端（指针在上面点、悬停、滚动），右边整块小屏幕（面板、刘海、开会的窗口）。
  几段：收起、点小箭头（照「点小箭头」，「有刘海时用面板」看这台有没有刘海）、悬停 / 点空白处 / 滚动、自动收回（一圈走满，缩成 1.6 s）、
  麦克风开始用（15–26 没有）；打开页演一遍，停在名单、那几行上演那一段，改了演一遍，介绍页一直轮着。图标是摆出来的符号，不读真菜单栏。
  真机项在 HANDTEST「菜单栏收纳的演示」。
- **麦克风展开认错人**（2026-12-12，0.11.0 测试包用户报「一截图岛上就说「一个 App」在用麦克风，其实没人在用」）：本机系统日志 +
  探针查清，**扬声器一出声 corespeechd 就在输出上挂一个 AudioTap**（Siri 的回声参考），CoreAudio 把它报成开着输入、约 2.4 s，它不是 App、
  取不到名字——快门声、任何 App 放一声提示音都会；截图本身（冻结帧）不开任何输入。改成：`CaptureActivity` 不再自己读 CoreAudio，用「正在开会」
  那份 `InputDevice`，**只算输入设备列表（`kAudioProcessPropertyDevices` 输入那边）里有设备的进程**——挂在输出上的 tap 列表是空的
  （corespeechd、别人只录系统声音时的 replayd），真开麦克风的都有（自己开的、replayd 替 ScreenCaptureKit 开的）；「嘿 Siri」、声音识别照旧按
  bundle id 不算。**ScreenCaptureKit 录屏开着麦克风时 CoreAudio 报的是 replayd、不是开录的 App**（测试宿主实测）：别的 App 这样录时它是唯一的迹象，
  照算（名字取不到说「一个 App」）；本 App 正在录屏 / 录音时和录完 3 s 内不算（`MenuBarTidy.isRecording`、`recordedAt`：收尾不等停流回来，replayd 晚几百毫秒才关）。
  「正在开会」照旧一律不算 replayd。真机项在 HANDTEST「菜单栏收纳把快门声当成有人在用麦克风」。

- **15–26 收起把自家图标也收走**（2026-12-17 用户在 26 上报「收纳会导致我们自己的 icon 也被收纳」，全局优化拍板页
  https://claude.ai/artifact/NtvftgBS9sVzBbVpLaFrmj A1，「全部按推荐」）。读代码找到三处（26 真机没复现过，开发机是 27）：① Kitty 图标藏着时单独的
  小箭头（autosave `kitty.menuBarTidy.chevron`）建时没写位置，系统把新建的项放最左 = 竖线左边；② 第一次摆竖线用 Kitty **存着的**
  Preferred Position + 1，系统存的值只在建的那一刻作数，之后系统图标一多实际位置被挤动，旧值比实际靠右时竖线落到 Kitty 右边；
  ③ 收起前不核对。对标：Ice 空闲时用合成 ⌘ 拖摆正线的顺序（`enforceControlItemOrder`），Thaw 2 有一整套线的修复（issue #895 #958 #978：
  系统自己会存出颠倒的顺序），两家都把自己的图标摆在位置 0（只读了思路，GPL 不拷代码）。改：单独的小箭头建之前写位置 0；
  `MenuBarSections.anchorPosition` 先按自家图标此刻的**左沿**算、量不到才用存的；`MenuBarSections.controlBehind`（单测）判自家图标
  （`controlFrame` = 小箭头那一块，没画小箭头时 Kitty 图标）在不在任一条线左边，`applyDividers` 在挡着时一条都不撑、交给
  `repairDividers`：等 0.3 秒线缩回，按此刻的左沿重写位置、重建两条线，0.5 秒后还挡着就保持全部露着、刘海岛说一次「竖线跑到了
  小箭头右边」带「帮我挪」（点了才发 `MenuBarMover` 的合成 ⌘ 拖：自动发会打扰正在用电脑的人）；
  按着鼠标 / ⌘、借位中不动，一分钟最多重摆一次。`watchTick` 每秒看一次，连着两秒挡着才算（线刚改宽度那一下位置还没跟上），没挡着就
  照现在的状态再套一遍（误判、重摆好了都在这里收回去）。A5（#101）0.11.1 已经做了（27.1 起只留白名单，12-17 核对后从 27.2 收紧），没再改。
  **审查后改**（2026-12-17 独立审查，同日修）：① 重摆只动挡着的那条线（`MenuBarSections.reseated`，另一条照原来记的位置建回去，
  双线始终在竖线左边）；原来两条一起按图标重写，开着「始终隐藏」时整段收起会并进始终隐藏。单独的小箭头被挤到线左边时挪小箭头
  （写位置 0 重建），线不动（原来会把线挪到最左、什么都收不起来）。② 自动重摆试过一次没成就不再自动重摆（`reseatFailed`，
  原来每分钟重建一次、整排图标跳两下），用户自己 ⌘ 拖过、换屏、醒来后再给一次机会。③ 演示模式开着、全露出来会露出要藏的 App
  时不为这个展开（隐私优先）。④ 只认 `watchTick` 连着两秒看到的「挡着」（`behindConfirmed`），`apply()` 不再当场判（线刚改宽度、
  刚建好的那一下会误判、整排闪一下）。⑤ 只护画着的小箭头：小箭头关着时用户可以有意把 Kitty 图标拖进收起段（原来的用法）。
  ⑥ 重摆后重读一遍分段（`scan`）。另：`MenuBarDividers.remove` 拿掉两条线前先记下系统存的位置、拿掉后写回去——系统拿掉状态栏项时
  会把它记的位置一起删掉（同类工具的代码里写着这样处理），原来每次退出、移除插件都可能丢掉用户拖好的位置，没在 15–26 真机核过。
  真机项在 HANDTEST「菜单栏收纳 15–26 不收走自家图标」。

- **设置页三排布局、第一次添加的一句、常用 / 高级**（2026-12-17 全局优化拍板页 https://claude.ai/artifact/NtvftgBS9sVzBbVpLaFrmj A2–A4，
  「全部按推荐」；起因是用户「我发现我不会操作」：15–26 上设置页没有名单、只有一句「按住 ⌘ 拖到竖线左边」，27 上每个 App 一行下拉，
  日常靠 ⌘ 拖真菜单栏）。对标 Ice「Menu Bar Layout」、Thaw「Layout」、Bartender：一块三排、直接拖（只看了效果和文档，没看代码）。
  - **A2 三排布局**（`Settings/MenuBarTidyLayout.swift`，设置页第一块「菜单栏上的图标」）：「一直显示 / 收起 / 始终隐藏」三排，
    「始终隐藏」开关（挪到这一块最后一行）关着时只有前两排。每格是 App 图标（2026-12-12 用户定的不截屏；15–26 上控制中心的几格
    用它们的符号，同面板），格子由纯函数 `MenuBarSections.tiles` 分排（单测 `layoutTiles`）：27 一个 App 一格、按名单，名单里没在
    运行的半透明接在各排末尾、照样能拖；15–26 一个图标一格、按扫描那一刻的位置（`MenuBarTidy.scannedSections`，面板也读它）。
    拖动是 SwiftUI 的 `draggable` / `dropDestination`（内容是格子的 iconKey，落下时只认这一块里有的格子），落下调现成的
    `MenuBarTidy.classify`：27 改名单（拖到「始终隐藏」顺手打开开关），15–26 由 `MenuBarMover` 在真菜单栏上替用户 ⌘ 拖（0.11.1
    「移到…」那一套，指针会动一下，ⓘ 里写了）。原来每个 App 一行的名单、15–26 的「怎么收起」一句去掉；点一格（`NSHostingMenu`
    弹在指针处：SwiftUI 的 `contextMenu` 叫不出来、`Menu` 会吃掉拖动）、右键一格出原来「⋯」里的全部：移到另外两排、放进分组、
    收着时也露出来、演示时藏起来、用辅助功能打开；名字、装在「应用程序」外面（角上橙点）、几个图标一起收、没在运行、挂的条件写在
    悬停提示和菜单头两行。读屏：每格是按钮，值是在哪排，「移到…」是自定义动作，默认动作弹菜单。15–26 上没有辅助功能授权时读不到、
    拖不了，布局上面一行橙字说；被刘海挡住的照旧列在布局下面。
  - **A3 第一次添加只说一句**：第一次照 Kitty 图标收起左边的那一下（27 `layOutFirstTime` 真收起了几个、15–26 第一次摆好竖线）
    刘海岛说「Kitty 左边的图标收起来了」，详情「点 ‹ 看，在设置里拖图标换位置」，带「打开设置」（点岛也打开 设置 › 菜单栏收纳）。
    说过记在 `Prefs.menuBarTidyIntroduced`（这台 Mac 的，不注册默认值）；0.11.1 以前已经摆过的（`menuBarTidyLaidOut` 是 true）不说。
    不做引导卡（用户的原则：少写字、不做新手引导）。
  - **A4 常用 / 高级**：页上只留布局 +「始终隐藏」、点小箭头、展开后自动收回、一键还原，和要处理的事（收不起来的原因、#101 留下要
    核对的那几个——原来在「收起方式」下面，挪到页顶）；新出现的图标、面板布局、快捷键打开的面板、切换 App 时收回、刚打开先露、
    小箭头开关、麦克风、展开方式五行、记下菜单项、收起方式、配置档、演示模式、图标间距全进「高级…」，一个不删。`SettingsIndex` 里
    这些行的 place 改成 `.advanced`（搜到了打开表单落到那一行）；高级表单因此有了「恢复默认」，配置档、演示模式两行去掉登记的键
    （用户自己攒的配置档、要藏的 App 不该被恢复默认清掉，`everyResetPlaceRestoresItsKeys` 锁住）。挪进表单的行不挂悬停演示（被表单盖着）。
  - 截图自检 `menuBarTidySettings()` 多出 `menubar-tidy-settings-always`、`menubar-tidy-legacy-access`（15–26 没授权），
    原来一张 `menubar-tidy-advanced` 换成 `menubar-tidy-advanced-{top,middle,bottom}`（表单长了，滚着拍三张）；中英各看过。
    点格子弹的 `NSHostingMenu` 只用独立小程序核对过：建好当场就有菜单项（`Text` 是灰的标题行），没在设置窗里点过。**没验的**：真拖（屏外截图拖不了）、点格子弹出的 NSHostingMenu、15–26 上落下后
    真菜单栏跟着挪（开发机是 27）、刘海岛那一句的时机，都在 HANDTEST「菜单栏收纳三排布局」。15–26 落下后要等那一趟 ⌘ 拖和重扫
    完才换排，中间不先挪过去（ponytail 没写：挪不成时原地不动、岛上照旧说「挪不动」，先挪过去再弹回来更乱；
    2026-12-22 起反过来：松手就在新的一排，没挪成才回去，见 ⑬）。

- **点空白处跟着「点小箭头」**（2026-12-18，用户报「点一下不出来、点第二下才展开」+ 录屏，选「跟小箭头一样」）：录屏里没反应的两下点在
  图标下面约 8pt，已经出了菜单栏（刘海屏 38pt），落在桌面上——照旧不算（Thaw / Ice 也只认菜单栏那一条），设置的 ⓘ 里说一句；点在
  菜单栏上那一下第一次就展开了，但刘海屏上原地展开，露出来的挤到刘海后面、被系统收进「«」，看着像没反应。改成照 Thaw：
  `MenuBarSections.emptyClick`（纯函数，单测连点序列）——该用面板（「点小箭头」选「打开面板」，或「有刘海时用面板」且**点的那块屏**有刘海）
  且收着时开面板（小箭头在那块屏上就挂在它下面，不然开在指针那里），面板开着 / 刚被这一下点外面关掉（`panelClosedAt` 比点下去的时刻晚）
  时不做，别的照 `emptyClicked`；15–26 收着时撑开的分隔线被点也走这里。另修 Kitty 自己在前台（设置窗开着、刚拨完开关）时点菜单栏收不到：
  按下只发给本 App、全局监听收不到，`MenuBarReveal` 的本地监听补上按下（落在自家窗口上的不算，状态栏图标、分隔线、刘海岛自己管），
  Kitty 自己的菜单标题由 `MenuBarItems.ownMenus` 在主线程读（同一个进程当场答，后台读会碰 NSMenu，见 2026-12-11 闪退那条）。
  真机项在 HANDTEST「菜单栏收纳点空白处」。
  - **对标 Ice / Thaw 后同一批修的**（2026-12-19，用户「多对标 github 热门项目，好多 bug」；清单在共享笔记 menubar-tidy-audit-2026-12-18.md）：
    在菜单栏上按过一下、指针离开菜单栏之前不再悬停展开（照 Ice；原来点空白处刚收起，手一动又展开）；点空白处现读菜单栏那几条（缓存的可能是
    自动隐藏 / 全屏时菜单栏还没滑出来那一刻读的）；刘海岛占着的（画出来的刘海、耳朵、提示，`Island.occupiedZone`）不算空白，同晾衣绳；
    `menuIsOpen` 不认几个点大的 101 层窗口（分享面板没回话时 Kitty 自己挂着 1×1 的锚点 600 s，期间点空白处、自动收回全不动）；
    用面板时露着点小箭头是收起（原来又开面板、收不回去）；15–26 展开着、开着始终隐藏时撑开的是 ‖，点它原来整个收起，改成同点空白处
    （`MenuBarSections.dividerIsWide`）；第一次排布局不再拒绝主屏左边那块屏（x 是负的）。还没做的（读不到前台 App 菜单时整片算空白、
    27.4 上考试模式白名单还能不能用、收着时启动的已知 App 图标会不会只剩 3pt）记在那份笔记里。
  - **悬停 / 滚动也跟着「点小箭头」、开会时一直露着**（2026-12-19，用户「都按推荐改」）：Ice / Thaw 的悬停、滚动、点空白处、点控制项
    都走同一个 show()。悬停、往下拉在该用面板时开面板（`MenuBarTidy.openPanel`，不当 key——不抢正在打字的 App 的键盘；
    `closePanelWhenLeft`：指针在菜单栏和面板外扩 15 点之外满 1 秒、又没有菜单开着就收，照 Thaw 3；点进面板它当了 key 就不管、照常点外面收），
    往上推收面板。麦克风 / 摄像头：原来只在「开始」时展开一次，10 秒后自动收回又把系统的隐私提示藏了；现在用着时
    （`captureHolds`：watchTick 每秒更新的 `captureWasOn`，27 白名单方式、开关开着）`collapseWhenIdle` 不收——自动收回、切 App 收回、
    条件结束都走它；自己点收起照收，岛上说「提示也一起藏起来了」，之后这次通话不再自己展开。没照 Hidden Bar（开始时露一下就许收）。
  - **「面板位置」管所有打开方式**（2026-12-24，用户「我用点击空白处打开，面板好像只能在指针下面，不能固定屏幕上方」）：设置原名「快捷键打开的
    面板」，只管快捷键、菜单、启动器；点空白处、悬停、往下拉挂在小箭头下面，小箭头关着或在别的屏上就落到指针那里，从来不看它。
    照 Ice、Thaw 2 / 3（一个 Location 管点图标、点空白处、悬停、滚动、快捷键）改成都看它，算在纯函数 `MenuBarSections.panelSpot`，
    打开面板的全走 `togglePanel(by:)`：
    | 选的 | 点小箭头、它的右键菜单 | 点空白处、悬停、往下拉 | 快捷键、菜单、启动器 |
    |---|---|---|---|
    | 小箭头下面（默认） | 小箭头下面 | 图标在指针那块屏上就在它下面，不然在指针旁边 | 图标下面，没有图标在屏幕上方正中 |
    | 指针旁边 | 小箭头下面 | 指针旁边 | 指针旁边 |
    | 屏幕上方 | 小箭头下面 | 指针那块屏的上方正中 | 指针那块屏的上方正中 |
    默认那一行的「图标」= 小箭头，它关着时是 Kitty 图标（`MenuBarSections.panelAnchor`，同日用户「Kitty 图标下面那条也做了」）：小箭头开着的
    和原来一模一样，关着的不再退到指针旁边 / 屏幕上方正中——这会改到没碰过设置的人。Ice / Thaw 图标关着时停在屏幕右边、也从不退到指针。
    Kitty 图标自己也藏着、还没摆上，或 15–26 上被拖进收起那段（撑开的线把它推出屏幕）时不算，照旧指针旁边 / 上方正中。
    悬停、往下拉开的面板靠「指针离开菜单栏和面板满 1 秒」收：Ice / Thaw 的面板一律贴着菜单栏，没有路上被收掉的问题；我们的「屏幕上方」顶边在
    可见区 20% 处，从菜单栏右边斜着移过去要大半秒到一秒——指针两次看之间在靠近面板的不算离开（`MenuBarSections.approaches`），停住、走开照旧
    1 秒收。那一行原来在界面做减法 D1 的名单上（`SettingsItem.retired`，改过的人才看得到），同日用户「放回给所有人看」：
    从名单上拿掉，「高级…」里、搜索里人人都有。
  - **第二轮对标后修的四条**（2026-12-20，用户「修白名单报错和通知横幅」，中途又报「老是自动出现隐藏的内容，我也没动它」「27 上不展示系统的
    图标，26 就可以」；对标清单在记忆 menubar-tidy-audit2-2026-12-20）：
    ① **白名单被拒**：27.4 测试版起考试模式白名单报 VisibilityRestrictionError（Thaw / Dimble / Hidden Bar 同样全挂），原来只记日志、每 10 秒
    空试、小箭头还画着「收着」。现在连着第 3 次没开成（前两次可能是系统菜单栏进程刚重启这类一时的）就当收不起：`Block.refused`，撤掉、
    展开着，岛上主动说一次、设置页那句同其他三种 block；醒来、换屏、系统菜单栏进程重启（`apply(force:)`）、插件重开时清零再试。日志里
    记系统报的错（`MenuBarAllowList.activate` 的 done 交回 `Log.reason`）。2026-12-21 起被拒时自动换成系统开关（见下面 ⑤）。
    ② **通知横幅不算菜单开着**：本机 27.3 实测横幅也是 notificationcenterui 一扇整屏、同名的窗口，`menuIsOpen` 原来把它当成通知中心开着——
    横幅在时自动收回、面板临时放出的收回、D5 收回、晾衣绳都等，「提醒」样式不点掉就一直露着。现在有整屏的通知中心窗口时用辅助功能读一下
    （`MenuBarItems.onlyBanners`，纯函数、单测；树是 窗口 › 组 › 组 › 滚动区 › 横幅（subrole `AXNotificationCenterBanner`），旁边一个空的组），
    只有横幅和空容器就不算；有小组件、按钮这些（通知中心真打开）、读不全、没授权都照旧算开着。主线程读、60 个元素 / 0.3 s 封顶、结果留 1 秒
    （ponytail 写在代码里）。照 Hidden Bar 1.13.3（#579）的思路，没照它只认「编辑小组件」按钮（要认文字）。
    ③ **麦克风反复开关不再每次全部展开**：用户那天的日志里每一次「收起」前约 10 秒都是「在用麦克风」的提示，三分钟展开了四次；探针抓到是
    微信开麦克风十几秒（发语音这类）。同一个 App（摄像头算一个）10 分钟内被看到用过麦克风，再开就不展开、不弹岛（`captureSeen`，
    从最后一次看到它在用算起）；第一次照旧全部展开、用着时不自动收回（captureHolds 不变）。日志补上是哪个 App 触发的展开。
    Dimble 量到 27.3 起白名单不再藏麦克风 / 摄像头的胶囊——属实的话 27.3 起整个「开始用时展开」都可以不要，要真机看（HANDTEST）。
    ④ **27 上系统图标一个个列出来**：设置页三排原来在 27 上一个 App 一格，控制中心整个并成一格灰网格。Wi‑Fi、电池、控制中心、时钟这些系统图标
    白名单一直放行（系统图标编号全放），收不了：`MenuBarSections.tiles` 在 27 上把 `systemHosts` 按图标拆开——27.3 上它们挂在系统菜单栏进程
    MenuBarAgent 名下（2026-12-21 用户截图「MenuBarAgent，4 个图标，一起收」；它的每一格外面包一层组，`com.apple.menuextra.*` 的名字在
    里面那个 AXMenuBarItem 上，扫描时往里看一层），更早的 27 是控制中心，两个都算；拆开后，固定在「一直显示」（`Tile.fixed`：不能拖、菜单里只有名字、读屏没有「移到…」），符号和名字用扫描时读到的 `extras`（同 15–26）；
    只有一个图标的系统菜单（VPN 这类）也用它的符号，输入法画键盘。输入法、VPN 放行 bundle id 就留下（27.0.1 实测），照旧能拖。
  - **系统开关换成公开接口、面板压矮**（2026-12-21，用户「试一下」「改吧」，中途又报「点击展开的样式高度太高了，ice 就是和 icon 的大小差不多」）：
    ⑤ **系统开关在 27 上重新能用**：12-20 本机 27.3 写入探针——公开的 `CFPreferencesSetValue` / `Synchronize`，domain 写组容器那份 plist 的
    **绝对路径去掉 .plist**（照 Disbar），关掉一个 App 1.5 s 内从菜单栏消失、16 s 后还藏着（白名单同时开着也照样），打开 1.5 s 内回来，
    不用「先开再关」、不用重启系统菜单栏进程（探针在终端里跑，用的是终端自己的授权）。#101 失败的是私有 `_CFPreferences…WithContainer` 那条
    （回读一致、菜单栏不变）。`MenuBarSystemSwitch` 换成公开接口，`supports` 放开到整个 27（28 没验）。Kitty 自己没选过那份文件时读不到
    （12-21 Dev 版测试宿主实测，公开、私有两种读法都是 nil；按需的只读自检 `liveSystemSwitchRead`），第一次照旧在打开面板里选一次
    （`requestAccess`，同 Thaw 3 的「菜单栏布局访问」）；选了之后公开接口能不能读写还没实测（要用户点打开面板，HANDTEST 第 1 步）。**拨完核对**：
    `scheduleRecheck` 2 秒后用辅助功能读菜单栏（`MenuBarItems.drawnItems`），系统里记着「关」、菜单栏却还画着的再等 2 秒看一次，两次都在
    就是系统没认（#101 那种），换回白名单、岛上说，这次运行里不再自动换过去（`switchFailed`；⑬ 起一个都没下去才算没认、连着三次才换）。**白名单被拒**（①）连着第 3 次时，系统开关
    能用、又读得到那份偏好（选过那份文件）就自动换过去、岛上说一声；读不到就在「系统不让收起」那条提示上给「改用系统开关」按钮
    （要弹打开面板，不替用户弹）。插件没添加着时启动按账打开（`AppDelegate`）在 27 上也重新生效；27.1 起被换回白名单的不自动换回去。
    ⑥ **面板压矮**：横条照 Ice 那一条压到和菜单栏差不多高——图标 20 pt、格子 28 pt、间距 2、四周 4，一行 36 pt（原来 24 / 36 / 48）；
    没有收起的图标（名单里都在「始终隐藏」时就是这样）、正在读、要授权也是一行横条（`compactEmpty`，340 × 36），原来是 420 × 152 的一块空状态。
    格子的悬停底换成 control 圆角。五列网格模式不变。同日用户「往上到下的过渡动画怪怪的，空内容的时候」：面板出来时只淡入、内容不再从上方 6 pt
    落下（当时只这一块面板；同日用户又说剪贴板、启动器那样「从上往下」的都去掉，所有 `OverlayPanel` 都只淡入了，`dropsIn` 删掉）。同日用户「拖到别的图标上面再松手会卡顿一下」：设置页三排里
    拖回自己那一排原来返回 false，系统让拖着的图滑回原处，看着像卡；先改成算接住、什么都不动（后来整个拖动换成自己画的，见 ⑩）。
    一直显示那排不排顺序（27 上 Kitty 挪不了真菜单栏）。
    ⑦ **系统图标全查一遍**（同日用户「有些系统图标还是不会展示，和 macOS 保持一致，缺的告诉我」）：27.3 控制中心可执行文件里的
    `com.apple.menuextra.*` 共 23 个，写法带连字符（now-playing、screen-mirroring、keyboard-brightness…），原来只认连着写的，
    正在播放、屏幕镜像在 27.3 上落成灰格子，辅助功能快捷键、听觉、键盘亮度、能耗模式、FaceTime、音乐识别、计时器、快速用户切换、
    语音控制、视频与音频、天气（`com.apple.weather.menu`）、Siri 根本没写。现在去掉连字符再认、全部补上；符号照系统自己用的
    （同一个可执行文件里的符号名：时间机器换成 2024 的 `clock.arrow.trianglehead.counterclockwise.rotate.90`、FaceTime
    `rectangle.inset.filled.and.person.filled`、音乐识别 `shazam.logo.fill`、VPN 本来就对）。蓝牙、隔空投送、语音控制、能耗模式
    系统用的是私有符号：用户问「能帮我找一下吗」，本机试出来 `Bundle(path: CoreGlyphsPrivate.bundle).image(forResource:)`（公开接口、
    名字是私有的）取出来就是系统菜单栏画的那个（NSSymbolImageRep、模板图），四个都取得到——画的时候从系统里取、不随 App 带图，取不到
    （改名、旧系统）用最像的公开符号（`MenuBarItems.privateGlyphs` / `systemGlyph`，`MenuBarSymbol` 统一画）；能耗模式取低电量那个带条纹
    的闪电（菜单栏上跟着当前模式变）。苹果自己的进程都认名字和符号
    （`hasSystemLabels` 改成 `com.apple.` 开头：27 上聚焦、Siri、天气各有自己的进程，原来画的是它们的 App 图标）。
    ⑧ **输入法图标跟着换**（同日用户「收起了键盘，切换键盘不会实时更新」）：`MenuBarItems.InputSourceIcon` 听系统的
    `kTISNotifySelectedKeyboardInputSourceChanged`（分布式通知、立即送达），面板的格子和设置页三排都读它；设置页那一格原来固定画
    键盘符号，也改成当前输入法的图标。苹果自带的键盘布局（ABC 这类）只给旧式 IconRef，转图的接口 11.0 起弃用，仍画键盘符号。
    ⑨ **收起那排能排顺序**（同日用户「做收起排序」）：设置页「收起」「始终隐藏」两排里拖到哪格就排在哪格（起初是「拖到一格上占它的
    位置、那一格描圈」，⑩ 换成空出一格）；读屏多「往前挪」「往后挪」。顺序存
    `Prefs.menuBarTidyOrder`（格子 id 的 JSON 数组，读的时候从严、最多 300 个，跟着导出、留在本机不同步，一键还原不动它——同分组），
    `MenuBarTidy.icons()` 照它排，面板、搜索、刘海岛那一排都跟着。27 上一个 App 一格，它的几个图标跟着 App 走。「一直显示」那排不排
    （顺序只管 Kitty 自己画的；27 上挪不了真菜单栏）。
    ⑩ **设置页的拖动自己画**（同日用户录屏「拖动的时候图标会卡顿，松手时也是」）：录屏里系统拖动指针下没有图标跟着（只有绿色加号），
    松手也不落位；`.draggable` / `.dropDestination` 换成同启动台、便签墙的 DragGesture：按下挪过 3 pt 才算拖（没挪开松手 = 点一下弹菜单），
    原来那格透明着留在托盘里（手势挂在它上面，视图拿掉手势就断，同启动台），一份拷贝放大 1.12 倍带影子跟着指针；拖着那格的中心
    所在那排在落点空一格、其余 glide 让开（`TileFlow` 自己排格子；落点只看位置不看空在哪，`MenuBarLayoutGrid.slot`，不来回跳），
    要改东西的那排描圈；松手拷贝 glide 飞进那一格，到了再不带动画换成真的（`disablesAnimations`，不然真的那格再淡入一次）；拖出这一块飞回原处；
    手势被系统取消（视图没了、窗口被切走）靠 `@GestureState` 收掉拷贝。三排得在一个坐标系里：整块从表单里的三行合成一行，排与排之间
    自己画分隔线。「一直显示」拖进来飞到末尾（换排后照名字排，不在末尾的跳过去：换排是两个 ForEach，滑不过去），在这排里拖松手回原处、不描圈。15–26 换排要在真菜单栏上
    ⌘-拖，松手后格子先回原排、重读后才过去（同原来；⑬ 起松手就在新的一排）。
    ⑪ **15–26 始终隐藏 → 收起挪不动**（同日用户 26 截图：「始终隐藏的图标拖不到收起，报挪不动」，「收起」那排空着）：开发机是 27、
    又不能在用户用电脑时合成拖动，没复现；推测是「收起」空着时 ‖ 和 | 挨着，原来一律落在 | 的左沿，那一点也是 ‖ 的右沿，落到 ‖ 左边去了。
    改成按边界试（`MenuBarSections.boundaries`）：往收起挪从始终隐藏过来先试 ‖ 右边、从一直显示过来先试 | 左边，落不对再试另一条；
    每一种没成、展开后读不到、等不到窗口稳定都记一行「挪不动 …」日志（图标和线的框），下次还挪不动看日志。
    **真正的原因**（同日用户发来 26.7.4 的诊断包）：三次挪（magpie、控制中心 #10、输入法）都是「展开后 1 秒内没找到稳定的图标窗口或分隔线」，
    往前几天的七次「挪不动」也全是——26 上就没挪成过。26 起菜单栏图标的窗口在窗口列表里都记在控制中心名下（Thaw 源码的注释：
    owningApplication「In macOS 26 and later this is always Control Center」），原来按「图标所在 App 的进程」找它的窗口、按「Kitty 自己的
    进程」找两条线，都找不到。改成：`statusWindow` 进程对得上的一扇都没有时只按位置认（仍要恰好一扇），自家的线和 Kitty 图标先按窗口号、
    认不出再按它在屏幕上的位置认（`MenuBarTidy.ownWindow`，`MenuBarSections.topLeft` 换坐标）；合成的 ⌘ 拖照旧发给窗口的主人
    （26 上就是控制中心，Thaw 也是「delivered to the menu bar's owning process」）。面板点开放不下的图标（`prepareLegacy`）、
    「帮我挪」竖线同样靠这两处，一起好。**没真机验**，HANDTEST 6f。
    ⑪′ **26 上点开收起的图标一直说「放不下」**（2026-12-22 用户 26 截图：图标能挪进「收起」了，点它岛上说「它的图标没出来，菜单栏可能
    放不下了」，菜单栏明明空着）：点开走「只借一个」，它对着推出屏幕的窗口做，26 上哪一步不成没有日志；原来借不成就直接说放不下。**没复现**
    （开发机是 27，15–26 的分隔线在 27 上不生效），照 Thaw 2.x（26 上能用，GPL，只看）对出来的不同逐处改，再加一条不靠它的退路：
    - 退路（`prepareLegacy`）：借不成就露出它那一段（`MenuBarSections.revealing`；始终隐藏的要全部露出来），辅助功能报的位置连着两次一样、
      在菜单栏上、没被刘海和菜单挡着就在原处点；还挡着的露着时再借一次。菜单和弹窗都关了再收回（`Lent.undo`）。露成过一次，这次运行里
      以后直接露（`borrowFails`）。**推翻 2026-12-15「借不到时提示，保持分隔线不动」**：那一条只在演示模式要藏的在那一段里时还成立。
    - 合成 ⌘-拖（`MenuBarMover`）：26 起按下的位置要在落点、指针先挪过去（两种按法轮着来）；等窗口动的时间 50 → 250 ms；抬起前重读邻居的边；
      落下后等它排好再认；整趟最多 1.5 秒（第二种按法、等多久都在 ⑬ 又改过）。设置页拖图标换排也用它。
    - 自家的线按位置也认（`MenuBarSections.isLine`）：窗口号对不上时，撑开的线会因为太宽被筛掉，点开以后图标会被挪回线右边、一直露着。
    - 弹窗按图标自己的 App 认（`Lent.pid`）：原来按窗口的主人，26 上是控制中心，弹出框还开着图标就挪走了。
    - 借不出来的每一种原因连同当时菜单栏上的窗口记一行「借不出 …」。**没真机验**，HANDTEST 6g′。
    ⑪″ **26 上往「收起」拖一律「挪不动」**（2026-12-22 用户 26.7.4 录屏，逐帧看的；0cd1d0b4 之后挪得动了，还是报挪不动）：两个毛病叠着。
    - **两条线左右反了**：展开时菜单栏上是 `| magpie ‖ UU`。`MenuBarDividers.section` 先认「在 ‖ 左边 = 始终隐藏」，反着时没有一处会认成
      「收起」，怎么挪都落不对；收起时撑开的是左边的 |，‖ 和它右边的反而露着。原来的自愈只看线有没有跑到小箭头右边，不看两条线之间。
      怎么反的没查实（录屏第一帧就是反的；Thaw 的注释写着系统会把线恢复成反的，另外收着时打开「始终隐藏」，双线是挨着撑开的 | 建的，
      也可能落到它右边）。改成**角色跟着位置走**：谁在左边谁当 ‖（`settleOrder` 对调两个状态栏项的角色，不拖、不重建），怎么反的都不要紧。
      每秒核对连着两次看到、换排前、用户 ⌘ 拖完各认一次；系统记的位置拿掉线时按先后排好写回（`orderedPositions`）。
    - **放对了也当没成**：26 上松手后控制中心让邻居滑着让位约半秒，原来 200 ms 就认「贴没贴着」，于是又拖走，录屏里 UU 拖进「始终隐藏」
      第 1、3、5 趟都落对了，最后停在对的地方还是报「挪不动」。改成等两个都停住再认（`MenuBarSections.Landing`），换排成没成只看它落在
      哪一段；面板点开（borrow）同样，挪了以后看得见、点得到就算成——⑪′ 的「放不下」多半也有这一份。
    - 落在自家的线正边上时系统两边都可能挑（录屏里同一个落点两种结果都有；Thaw #923 同），26 起往要落的那一侧让 1 点（`dropX`）。
    **没真机验**（开发机是 27，分隔线在 27 上不生效），HANDTEST 6f′。（同日下午用户录屏：四次换排都一趟挪成。）
    ⑪‴ **换排时菜单栏不抖**（同日用户录屏「拖动图标上面会抖几下」「主要是状态栏那个区域」）：逐帧看不是来回重试，是每次必经的三步——
    线缩回（收着的整段一帧里露出来，左边的全往左跳）、⌘-拖（旁边的滑着让位约半秒）、线撑开（又一帧跳回来），约 0.7 秒。
    挪之前截下菜单栏这一条原样盖住（`MenuBarCurtain.swift`），全在底下做完再换成新样子；挪的办法一点没动。（2026-12-24 起收着时根本不展开，盖住只剩没挪成时的退路，⑮。）本机 27 实测截图加盖上 45 ms，
    底下放一块红的看不见，没多出录屏标记（26 上会不会没验）。没有「屏幕录制」授权、截不到时不盖，照旧看得见；最多盖 3 秒；只有
    收着时换排才盖。没选「收着不露、直接往屏幕外拖」：26 上从屏幕外拖出来的（面板点开）还没一次验成，不拿已经好使的去换。
    录屏的点按圈不画 `MenuBarItems.eventMark` 的点击（自己发的，不是用户按的）。HANDTEST 6f″。
    ⑫ **27 上 Wi‑Fi、电池这些系统图标能单独收**（同日用户「把 Wi‑Fi、电池做成能拖进收起吧」）：白名单的 `allowedSystemItems` 是系统图标
    编号，原来 0..<64 全放行所以收不了。编号对照 `MenuBarSections.systemItemNumbers`：系统菜单栏进程的 `MenuBarSystemItemIdentifier`
    （本机 27.3 读 Swift 反射）声明顺序 battery、bluetooth、clock、displays、keyboard、volume、wifi；0 电池、2 时钟、6 Wi‑Fi、8 控制中心
    holzBar（GPL，只看）、OnlySwitch、ellipsis 在 27.0–27.2 实测过，1 蓝牙、3 显示器、5 声音照 ellipsis 量的「0–6 和 AEMenuBarItem 一样」；
    4 和屏幕镜像不收。**本机没量**：几份白名单是并集（holzBar 实测），开着的 Kitty 放行全部时探针藏不掉任何东西。做法：扫描时记下系统菜单的
    辅助功能标识（`App.identifiers`），27、用白名单收时 `MenuBarTidy.listed` 把系统菜单栏进程名下能收的拆成各自一个「App」
    （`separatingSystemItems`，bundle 记成 `com.apple.menuextra.<名字>`、一格；收着的没读到也照样补一格——收着时系统菜单栏还列不列它没量过），
    名单、排序、分组、条件、演示模式都照 App 走；`apply` 把它们当在跑的 App 算，`allowedSystemItems` 去掉收着的那几个编号再开白名单。
    面板 / 搜索点它：放行它的编号，再在画着的格子里按标识找（`Drawn.identifier`、`systemSlot`；几格同一个进程，序号对不上），一律点那一格，
    菜单不记（`privateMenuApps` 加 `com.apple.menuextra.`）；`permits` 认它的进程是系统菜单栏进程。菜单里去掉「在前台时」「用辅助功能打开」。
    系统开关只认 App：用它收时不拆、照旧固定。**没验**，HANDTEST 6g。
    ⑬ **15 / 26 / 27 全查一遍**（2026-12-22 用户「检查 macos26 菜单栏收纳功能，一直都有 bug，然后 macos15、macos27 也都检查，去 github 找可能出现的
    问题，一并修复」，分支 `claude/menubar-3os`）。对着同类开源工具（Ice、Thaw、Hidden Bar、Dozer、SaneBar、holzBar、Disbar、OnlySwitch…，
    只看 issue 和思路）的问题一条条核对自家代码，成立的都改。**15 和 26 没有真机走过**（开发机 27.3，两条线在 27 上不生效），
    27 上会动菜单栏的也没实测；手测在 HANDTEST「菜单栏收纳第三轮」。
    - **15–26，两条线**（`MenuBarDividers`、`MenuBarTidy.installDividers`）：
      - 打开「始终隐藏」时双线不再写位置，照 Ice 建在最左。原来写成竖线 + 1、紧贴着竖线，收起的整排一下全落到双线左边，点小箭头什么都不出——
        用户 26 截图里「收起」那排空着多半就是它。旧版本替它写过的位置，打开那一刻清掉。
      - 图标在哪段按线的**右沿**比（`MenuBarSections.section(of:hidden:always:)`）：线往左撑，右沿不动。原来比左沿，一撑一缩差几千点，图标
        还在滑的那半秒里整段都认错。读图标之前等两条线停稳（`isSettled`：摆上了、改宽过了 0.6 秒），读的中间线又动了就重读（`readIcons`）；
        线一直摆不上菜单栏的，都当露着。
      - 26 上刚建的状态栏项头一两秒原点是 (0, 0)（`NSStatusItem.placedFrame` 当它还没有位置）：原来当真，以为线和小箭头叠在一起，把线重摆到最左。
      - 26 上状态栏项能被 ⌘ 拖出菜单栏、系统记着「不显示」重启也不回来：两条线、小箭头拖没了的放回来（`restoreRemoved`）。
      - 换状态时先撑要撑的那条、再缩另一条，不然始终隐藏的会闪一下。
    - **15–26，挪图标**（`MenuBarMover`、`classify` / `moveIcon`）：
      - 设置页接连拖几个都做完（原来只认最后一个），格子当场就在新的一排（`tileSections` / `placing`），没挪成才回去；正按着鼠标拖下一格时等放手。
      - 26 起第二种按法从「屏幕外」换成「按在图标自己身上」；等窗口动的时间 250 → 一趟比一趟久、最多 700 ms；整趟最多 4 秒；收着的那一段落点在
        屏幕外，抬起照按下之前算好的；没成一定补一个抬起（窗口没了也补，不然用户下一次点成了这次拖的结尾）；发完事件马上把指针放回去。
      - 菜单栏自动隐藏、全屏时先把它放下来再动手，用完把指针放回去（`showBar` / `putBack`）；从面板点开同样。放不下来、挪到一半指针移开又缩回去的
        都说「菜单栏没出来」。
      - 双线被挤得摆不上菜单栏时说「菜单栏放不下了」，不再说「挪不动」。
    - **15–26，借出去的图标**（`Lent`、`returnLent`、`moveBack`）：原来的邻居没了、挪不成时退到它那一段的边上，不会留在常显里；App 点一下重建了
      图标的照位置找；用户自己 ⌘ 拖走了的不还；菜单栏没画着时等它下次出来；手正动着鼠标、打着字时先等等（最多半分钟）。弹窗（不在菜单那一层的
      小窗口）开着时不还、也不自动收回（`hasPopup` / `iconPopupOpen`）；一直挂在菜单那一层的窗口满十分钟就不算菜单开着（`freshPopUps`）。
    - **15–26，展开着的**：条件满足撑着的（`conditionHeld`）不被自动收回收走；麦克风、⌘ 拖临时全部露出来的用完回到原来那一步（`returnsTo` / `Step`），
      不再一律收到底，选了「不自动收回」的也回得去。
    - **点空白处、悬停**（`MenuBarReveal`）：26 上撑开的线也归控制中心，原来整条都像被占着，悬停从来不展开——按宽（≥ 500）去掉；点在线上只由线的
      按钮管（26 上同一下两边都收得到，展开了又收起来）；前台 App 的菜单没读到、图标一个都没读到时算占着，不当成空白；盖着别的东西的不算点菜单栏；
      菜单按 `menuBarOwningApplication` 读（没有菜单栏的小工具在前台时）；指针顶到屏幕最上沿点线也认得（`NSMouseInRect`）；位置没量到的（.zero）
      不当成读到了；27 上系统图标报的框只有图案宽，缝里和时钟右边到屏角不算空白（`systemZone`，27.3 实测）。
    - **扫描**：没答上来的 App（忙着、到点还没问到）照上一次的留着，不再从三排、面板、搜索里消失；刚打开的 2、4、8 秒各看一次；
      系统的「«」不当成图标；27.3 上同一条菜单栏报了几扇窗口的只算一条（`isSameBar`）。
    - **27，系统开关**：关掉的一个都没下去才算系统没认（`isIgnored`）——原来有一个赖着不走就整个换回白名单、整排都放出来；读不了、没写成的过 10 秒再试，
      连着三次才换；装在别的 App 里的小助手拨外层 App 的开关（`switches(for:shown:in:)`）；同一个 App 记了两条的认得；醒来、系统菜单栏进程重启后再核对。
    - **27，白名单**：5 秒不回话的撤掉重试，连着三次就先展开着、每分钟再试一次（多半是系统菜单栏进程卡着，不算拒绝、不换方式）；连着三次都**回话说不行**才算被拒（`answeredRefusals`：
      卡着的进程被重启的那一下，还没回话的那份也会收到一个错）；系统拒过白名单的（27.4）换到系统开关以后不再换回来（`allowListRefused`），「系统不让收」主动只说一次。
    - **27，从面板点开**：图标被系统收进「«」的替用户点开它、用完点回去（`pressOverflow`）；单独放行没用的（不在「应用程序」里、收着时重开过的）
      先整个放开（`releasedForClick`）。
    - **27，按住 ⌘ 拖**：越过 Kitty 图标才改段（`dropped(wasLeft:isLeft:)`）——原来按住 ⌘ 点一下左边一个常显的图标，它就被收起了。
    - 配置档：重启时正用着自动换上去的那套，条件不满足了照样换回默认；只换它自己换上去的；最多 20 套，到了就说。
    - 27.3 起系统可能不弹辅助功能的授权框：一秒后没见到就打开系统设置那一页（`Permissions.requestAccessibility`，同类工具的记录，本机没验）。
    - **复查又补的**（15–26、27、共用三路各看一遍，每条再由另一路找反例）：
      - 15–26，两块屏：26 起每块屏的菜单栏上各有一份撑开的线，线自己只报得出一块屏上的——点没点在线上照窗口列表认（`MenuBarReveal.isOnItem`，细的那条也算：点它收起时，等读完菜单它已经撑开、成了「空白」，又会弹开）；
        借着图标时拔了那块屏，在小箭头那条菜单栏上还（`strip(of:)`）；菜单栏滑到屏幕上沿外面时，小箭头不算到摆在上面的那块屏上（`inScreen`）。
      - 15–26，位置：还没摆上菜单栏的框（`isPlaced`）不拿来认段；线后来才摆上的，摆上了重读一遍（`readEarly`）。
      - 15–26，点开：点下去头 3 秒当弹窗还在开（有的 App 一两秒才弹，`Press.at`）；没借位、露出来在原处点开的也记着，用完把那一段收回去（`inPlace`）；
        菜单栏放不下来就不挪、不盖幕布；没挪成只有那一格回去，前面刚挪成的不动。
      - 15–26，条件：露着的那一段分得清是 Kitty 展开的还是用户展开的（`conditionOpened`）——Kitty 展开的条件没了马上收，用户先展开的照他设的自动收回
        （开着「切换 App 时收回」、中途切走过的算早该收了）；全部露着时才满足的，收的时候收到「展开」那一步、由它接着撑（`heldBelow`）；
        被别的收纳工具、演示模式挡住的不算露过，能露了再露；从「全部显示」退回「显示收起的图标」，条件撑着的接着撑。
      - 改「展开后自动收回」对正露着的当场生效（原来要等下一次展开）：倒数记着是照设置排的、还是到点就收的（`rehideSetting`；nil = 切换 App、
        条件没了、刚打开的 App，不看设置）。挪图标、点开图标的那一两秒里用户自己又换了状态（一键还原、全部显示）的，完了听他的（`changes`）。
      - 15–26，一直全部露着的（不自动收回、一键还原过）挪完一个图标还是一直露着（`resumes`）；别的 App 在菜单栏那一层铺的宽面板不当成撑开的线
        （`statusWindows`），点在它画了东西的地方是点它（`isCovered`；点得穿的、全透明的地方系统不算点到它，2026-12-23 本机量过）；单独的小箭头拖出菜单栏，松手、换屏时就放回来，不用等重启。
      - 截图前藏敏感图标：26 上等 0.65 秒（图标要滑半秒，原来 0.25 秒会拍到正滑出去的）；收不起来时不白等。
      - 27，系统开关：关了菜单栏没认的先打开再关一次（`reflipped`），还不行才换白名单；白名单也被拒过的（27.4）图标放出来、照「系统不让收」说
        （`switchIgnored`，不再给「改用系统开关」）；写不进去的要真的又写成一次才算通了（`writeMissed`；光读得到就算的话会「收不了 → 又能收了」来回跳）；
        打开的那一下要停满 2 秒再关（`reopening`，关早了系统又漏看）；刚关的还没读到图标、菜单栏一格都没读到时不下结论（`isIgnored` 给 nil）；
        读不了、还有 Kitty 关掉的，说是哪几个、去哪开，不说「图标先都露着」（`stillOff`）；一条开关管着几个小助手的，有一个要露着就不动；刚启动还没读到谁有
        图标时不动外层 App 的，读到了再算（`adopt`）；醒来、名单和设置改了从头试起（`retrySwitch`）；没有自己一条开关的小助手，认没认按外层那条看
        （`MenuBarSystemSwitch.closed`）；醒来、系统菜单栏进程重启过要把关着的全部重新看一遍：在 `apply(force:)` 里就记下，那一轮读不到开关，重试时还在；
        进程换没换只由 `watchTick` 认（`agentPID` 记过就不在 `switchSystem` 里换，普通一轮跟着换掉就认不出来了）。
      - 27，从面板点开：「«」多看几次（图标回来得慢的、整个放开后才挤满的）；中途插件停了也把「«」点回去；整个放开着时麦克风开始用照样全部露出来。
      - 「收起来了」那句（第一次添加）真的收下去了才说（`introDue`）；27.3 上直接打开系统设置只在第一次请求授权时做（没授权时每粘贴一次都走到那里）；
        框弹没弹看那个进程有没有窗口——27.3 上不弹框时它照样起来、一直留着。
      - 配置档：上一次自动挑的那套记在这台 Mac 上（`Prefs.menuBarTidyAutoProfile`，不注册默认值），重启后分得清此刻这套是自动换上的还是用户自己挑的，
        自己挑的不动；那一套被删了就忘掉。
      - 先后顺序（两份模型逐行照代码写，穷举，2026-12-23）：15–26 把点小箭头、小箭头菜单、点空白处、⌘ 拖、条件来去、刚打开的 App、切换 App、演示模式、
        从面板点开、挪图标（都拆成开始和结束两步）、一键还原、中途改自动收回随便排，全部走完（约十五万个状态、六十万次核对，现在没有停错的），挑出来的几种走法——早该收的，中间临时全露过（⌘ 拖、挪图标、
        从面板点开）之后停在那里不收：临时露的不清 `conditionOpened`（`move` 的 `temporary`），`back` 直接收到底；借着图标时用户自己又换了状态，
        还图标时被收回去：换状态就清掉 `undo`；借着图标时条件断过又满足，不再展开：借着时也记下谁不满足了；还有上面改自动收回、挪到一半换状态那两种。27 把两种收法放进十五种环境（白名单好用 /
        被拒 / 不回话 × 系统开关好用 / 头一次漏看 / 不认 / 读不了 / 写不进），再加系统菜单栏进程卡住、重启、重启后图标又画出来、醒来那一下读不到开关、装在别的 App 里的小助手重开而图标晚几秒才读到，
        现在没有停错、来回跳、反复说的（约四百万次核对；只有这个进程二十秒里重启三次、每次都赶上正在开白名单，或者那个小助手几秒里重开三次、系统每次都漏看时，
        会当成收不了，醒来再试）。脚本没进仓库
        （状态散在类里）。15–26 那份 2026-12-30 抽成了 `MenuBarFlow`、放进单测（本节最后一条）；27 两种收法那份还没有。
    - **15，刘海后面的窗口**（2026-12-24，外部 PR #111，作者在 15.7 真机上量、改的）：`CGWindowListCopyWindowInfo(.optionIncludingWindow)` 只回系统标成在屏上的
      窗口（27.3 上量过，不在屏上的一扇都不回），分隔线、图标挤到刘海后面就读不到框，⌘-拖没发就停、报「挪不动」；图标挪进刘海后面也读不到落点，挪成了照样当没成。
      查不到时按窗口号再查一次（`MenuBarMover.statusInfo`，数组里放裸窗口号，装成 NSNumber 查不到，#97），只认图标那一层、当前桌面的。被刘海盖住一点的图标
      系统整扇标成不在屏上，`inMenuBar` 留作挪动的来源、不当成点得到的；收下后补了整扇挤到刘海左边的。没补：没有刘海的屏上被前台 App 的长菜单挤掉的图标
      （同样标成不在屏上），还是「挪不动」，换个菜单短的 App 在前台再拖。
      **「查得到」不等于「还在」**（27.3 用自己的面板量）：像状态栏项那样在所有桌面上的窗口，收起、关掉后只要没销毁，按窗口号照样查得到、
      `place` 还是当前桌面，「在屏」那一项是空的，和刘海后面的分不开。只拿来读位置，别拿来判断窗口关没关（`DockWindows.exists` 另有做法）。
    - **没做**（要真机先看，或收益小）：15 上按下的点 (20000, 20000) 会不会碰到屏角；用户在系统设置 › 菜单栏里把 Kitty 关掉时的提示；27.4 上白名单
      本身；录屏「停止」胶囊、实时活动被白名单一起藏；同一个麦克风第二个 App 开始用时不再展开。
    ⑭ **系统固定的图标锁住 + 读同类工具的 issue / PR**（2026-12-24，`claude/menubar-pinned`；用户录屏：26 上在设置页拖时钟，指针不见了、
      菜单栏上又露出两条线，「系统禁用拖动的话我们是不是也要禁用？hover 的时候应该有个标识」，之后「再多去寻找调研……慢慢打磨」）：
      - **固定的不给拖**（`MenuBarSections.pinned`，只在 15–26）：时钟、控制中心（系统菜单栏进程名下各取最右一个）和 SSMenuAgent 的。格子上停着才露一把小锁（不停不画），
        菜单里只有一句「系统固定的，挪不了」。Siri 不算（Thaw 2.2 起放开了，26 上挪得动）。认不出的照旧能拖，26 起两种按法都试过、
        图标一步没动就停（`refuses`；录屏里就是两条线、两种按法、几个落点全试一遍，指针藏了好几秒）。
      - **27.3 收进「«」的图标没了**（Thaw #1914）：App 自己答「没有图标」（−25212，和真没有的一样），系统菜单栏进程却还画着它那一格。答没有的
        再对一遍系统菜单栏进程画的（`MenuBarItems.recover`）：画着的、菜单栏没露着的（自动隐藏时谁都这么答，Hidden Bar #607）、正被收着的照上一次的留着；没见过却画着的补一条。
        「«」每个桌面各有一个，同一个地方的都点（`bars(everySpace:)`）。
      - 27：标成纯后台、却有图标的第三方小工具（Hidden Bar #465），见它画着一格就记进来（`background`）；没有 bundle id 的进程白名单放行不了，照旧收着时跟着藏。
      - 一直占着麦克风的（听写、降噪，Hidden Bar #477、#523）：用户自己收过一次就不再撑着、不再说（`captureDismissed`，到没有 App 在用为止）。
      - 登录、同步完才出图标的：启动后再多看两眼（半分钟、两分钟；15–26 上这两眼不为它展开整段）。
      - 屏幕边上一两点宽的感应条不当弹窗（`hangs`，Hidden Bar #548；原来最多撑十分钟不收回），弹窗顶边可以高出屏幕一截。
      - 单独小箭头的右键菜单照 `StatusItem.menuTop` 摆（按图标下沿算，27.3 刘海屏上头几项被收进滚动箭头）。
      - 系统开关：系统没给开关的 App 在设置页标「收不掉」（`unswitchable`；开了一分钟以上还没有才算）。
      - 对手名单去掉只藏「系统与App保护覆盖」图标的那个（它不碰白名单，开着它就收不了是误伤），加上 26 / 27 上新出的七个（bundle id 到各自仓库里核对过）。
      - 收纳之外：**会改事件的拦截，授权在运行中被关掉时系统会把经过的事件全丢掉**，直到进程退出（Thaw #1930）。访达的 ⌘X / ⌘V、
        音量亮度键那两条原来没听授权变化，补上（同 SmoothScroll：分布式通知、等一秒重建）；别的几条本来就听着。
      - 说明文字：27 上不能单独收的系统图标其实收着时会一起藏（原来写「一直显示」）；白名单下快捷键打不开通知中心 / 控制中心、iPhone 来电可能只响铃（Thaw #1987）；
        27.3 起那一栏叫「系统与App保护覆盖」（`Permissions.accessibilityPath`）。
      - 当时等用户定的几条在 ⑮ 做了。**验不了**：27.3 的「有限授权」查询（本机不管问谁都答有）。
    ⑮ **换排不再展开 + 六个同类工具全量过一遍 + 八条对标建议**（2026-12-24，`claude/menubar-benchmark`；用户两段录屏「拖动 WiFi、电池、输入法的时候，
      顶部的状态栏会闪几下」、刘海屏上从「始终隐藏」拖到「收起」报「挪不动」，「我一测试就会出现一些问题，希望你多看一下他们的 PR」「对标建议全部按推荐做」）：
      - **闪的来由**：盖上去的那张图用 ScreenCaptureKit 截的，不带下面窗口的阴影，26 / 27 的透明菜单栏盖上、撤掉各亮暗一次（本机量：真的 63–66、
        截的 194；`SCScreenshotManager.captureImage(in:)` 带阴影，逐像素一样，32 ms，要 15.2）；拖着的图标比盖子高一层，露一帧；淡出时新旧叠着。
        三处都改了，但**根子是不该展开**：
      - **刘海屏挪不动的来由**：全露出来以后图标太多，两条线挤到刘海后面，落点在刘海里系统不认；指针一次次伸进刘海，音乐岛跟着弹；没挪成的那次
        松手落在图标上成了点它一下，App 自己的窗口就开了（Thaw #1074、#1035、#1102）。
      - **改成就着收着的样子挪**（`relocate`，照 Thaw #1162 的结论：别为了挪它展开，趁它停在屏幕外时挪，落点在按下之前就定好）：收着时两条线和收起的
        图标都在屏幕外，在那边拖完，菜单栏上只有它一个动。露着、线又在刘海后面的先收起再挪。没挪成才退回老办法（盖住、全露出来再挪）。竖线自己
        挤到刘海后面、要拖进「一直显示」时，落在刘海右边放得下的第一个图标左边；没有这样的地方就说「菜单栏放不下了」，不试。26 起不再先 ⌘-点叫醒，
        没成的松手点挪到图标右沿外一点。
      - **读了什么**：Thaw 1906 条（1118 个 PR）、Ice 954、Hidden Bar 642、Dozer 208、dimble 204、CapyBar 18，去掉翻译 / 构建 / 文档约 3280 条。没有一家有
        「在设置里换排时菜单栏闪」这条。每条都对着自家代码核过，查实的修了：
        - CoreAudio 的闭包监听从 Swift 摘不掉（返回成功、照样来，独立小程序实测），进程列表每变一次多挂一轮：换成 C 函数那一组（`AudioPropertyListener`）。
        - 录制的停止项、没刘海时的活动是另起的状态栏项，15–26 上新建的排最左、收着时跟着没了：同小箭头，先写好最右的位置（`rightmostItem`）。
        - 新 App 的图标落在「始终隐藏」里时没露过一下；一分钟里重启到第四次的、又多起一个进程的小助手，不再为它露（dimble #12）。
        - 调度中心里指针推到顶上不算悬停（只认得出 27 的）；熄屏回来系统开关重拨一次（dimble #212）；15–26 收着时时钟不显示日期，说明里写怎么设（Hidden Bar #207）。
      - **八条建议**：① 15–26 重开后跑到左边那几段的挪回原来那段（`menuBarTidyPlaces` 记每个图标原来在哪段：第一次见到、用户自己换了段才写；
        `returnStrays` 等手停 2 秒、菜单栏上什么都没开着再挪，挪不成不说、下次再试；Kitty 没开时跑位的分不清，不管）；② 「点别处时」收回
        （`rehideOnClick` = −1，露着时才挂只听的鼠标监听）；③ 「接着外接屏时不收起」（默认关，本机不同步；自己收起的照收，到下次接上为止）；④ 27 上列出
        被系统收进「«」的（图标报的都是「«」的框，叠在一起的就是，`overflowed`）；⑤ 悬停露出来的离开满 1 秒就收（滚动露出来的照旧）；⑥ 没有收起的
        图标时点小箭头说一声、给「去设置」（15–26 照窗口判断，辅助功能读不到的也算）；⑦ 演示模式没挑 App 时藏全部第三方（15–26 是收起的都不露；截图、
        投屏自动开的不算，不然每次截图菜单栏空一下），自己打开时 Kitty 图标右下角一个小圆点；⑧ 27 上 ⌘ 拖换了段，岛上能撤销。
      - 先后顺序：外接屏、点别处、悬停三样加进 ⑬ 那种模型重跑（15–26 的点小箭头、菜单、悬停、⌘ 拖、条件、外接屏、演示模式、切 App、刚打开的 App、
        挪图标分两步，三种自动收回各走完，约六千三百个状态）：挑出「条件撑着时拔掉外接屏连条件要的也收了」「接着外接屏 ⌘ 拖完停在收起」「点别处收回时赶上刚
        ⌘ 拖过就停在展开」三种，修完没有停错的。切换 App、点别处、拔掉外接屏都走 `collapseSoon`。脚本当时没进仓库，2026-12-30 起在单测里（本节最后一条）。
      - **没真机验**（开发机是 27.3，15–26 那条路在这里跑不起来）：换排、刘海屏、跑位挪回、外接屏都要在 26 那台走，HANDTEST「换排不再展开」。
      - **没做**（同类工具里要得多的，等用户定）：15–26 新图标放哪段（12-30 做了，见本节最后一条）；放不下时用收起的换掉露着的；单个图标的快捷键；图标变了时露一下；菜单栏上的间隔和分组。

    ⑯ **收起里有的图标要过一会儿才出现**（2026-12-24 用户转的反馈，「比如 cc-switch、magpie」；同一个分支）：
      - **来由（27）**：收着时才打开的 App，这次开机以后图标从没露过面，系统就不建它，辅助功能一直答「没有图标」（27.3 用小程序实测；露过一次的
        收着也答得上来，微信、UU 远程就是；dimble #190、Hidden Bar #618 同一件事）。「收起」的打开时露 8 秒，碰巧就建好了；「始终隐藏」的、Kitty
        刚起来半分钟里的、关了「刚打开的 App 先露 8 秒」的从不放行，要等哪天全露出来一次才读得到。
      - **改法**：`MenuBarItems.recover` 加 `parked`：名单里记着收起、此刻没放行、又没读到过的，照名单补一格；点它时本来就先放出来，系统这时才建。
        不为了让系统建它而先露一下（「始终隐藏」的不该闪）。放出来等了两秒还是没有的，是它自己关了图标：拿掉、岛上说一声（`iconless`，记到那个进程退出）。
      - 忙着没答上来、上一次又没有它的，原来要等下次开面板才重读：`askAgain` 单独再问（同刚打开的 App 那几次）。15–26 上还没摆上菜单栏的，先照记住的
        那一段列着（`places`）。
      - 没真机走：补的那一格点开（HANDTEST 第 16、17 步）；15–26 的两条。

    ⑰ **又查了一遍**（2026-12-24 夜到 12-25，同一个分支；用户「你再检查一下有没有其他的 issues、PR 的 bug」「仔细一点，多检查，多找，多对比」）：
      - **读了什么**：前面六家近期的和没细看的约 1400 条，加上新找到的 12 个项目 517 条（SaneBar 181、Icey 127、pelmet 56、disbar 50、Cabinet 31、
        SmartHiddenBar 24、YoungBar 11、BarBar 11、ellipsis 9、ShelterBar 7、NoahSmo HiddenBar 7、HiddenBarIcons 3），每条都给了结论。改完由没参与的
        分两次通读改动挑错，成立的都改了。
      - **15–26 重开后一直显示的跑进收起**（Icey #20、Ice #769 / #702 / #732）：系统只在用户拖分隔线自己时才更新替它存的位置，别的图标挪进挪出之后
        旧值就不对了（别家 26.5 上存着 524、实际 616），我们退出时又把旧值原样写回。改成写**实际在哪**：`MenuBarDividers.measure` 每次重读、每半分钟、
        退出时各量一次（`MenuBarSections.linePositions`，双线扣掉被竖线推走的那一截），`remove()` 写回，Kitty 图标一起写。注销时 App 一个个退、图标都在往右挪：
        刚有 App 退出的十秒里不量，用之前量的。退出时日志写「停下：」一行，实际和存着的都有。
      - **跑位**：登录时比 Kitty 先起来的、没重开只拆了重建图标的也挪回（`noticeStrays`，窗口编号是新的、又比记着的靠左才算；一次超过三个不动）；
        用户正 ⌘ 拖着、刚松手还没重记的不算跑位（`dragging`）；按在自家分隔线、小箭头上的 ⌘ 拖也认得出松手（`MenuBarReveal.followRelease`）。
        系统图标的位置按辅助功能标识记，不按第几个；同名的不记。
      - **Kitty 图标藏起来再露出来**（SaneBar #12）：系统把它的位置也删了，露出来排到最左、竖线跟着它跑。`StatusItem.applyPrefs` 藏之前记下、藏完写回。
      - **几块屏并排**（SaneBar #11、#18、#136）：刚睡醒、刚点进另一块屏时同一排的两样会报着不同屏上的位置，比横坐标会以为线跑到了小箭头右边。
        `MenuBarSections.isElsewhere`：不同屏的不比，线撑开着、被推进左边那块屏坐标里的照样算——线一缩回看出是报错了屏的，先一直露着等它报对
        （`behindTicks`），不然撑开又像挡着，几秒闪一轮。线真跑到右边也等满 8 秒才重摆。
      - **26 升 27**（Ice #1006）：名单是空的，照 15–26 记着的段写一份（`MenuBarSections.list`），没记过的再按 Kitty 图标左右排一次。
      - **27 收着时打开常显的 App 没图标**：两家说法不一样——dimble #190 / #204 要整个放开一下，SmartHiddenBar #15 / #22 说先放行就行。两样都做：白名单里
        带上名单中常显、没在跑的（`plan` 的 `ahead`）；6 秒后还没有的整个放开一下（`letBuild`，6 秒、14 秒各一次，放开了也没有的这次运行里不再试——⑳ 改成按每次打开记）。
        只是有 App 退了就不换名单（`covers`；ellipsis #8 换得太勤时点图标没反应）。
      - **系统开关**：同一个 App 一条开、一条关时图标还露着，也要关（disbar #47）；解锁后系统自己摆回来的那几个单独打开再关一次（disbar #39、#41）；
        刚登录两分钟里系统不认先不换方式（disbar #5）；重新打开的 5 秒后再看一遍（CapyBar #23）。
      - 小的：27 睡醒后同一下点击送来两次只认一次（ellipsis #3、#6）；27 的提示文字不随收起展开变（变了会粘在屏幕上，SmartHiddenBar #19）；悬停刚展开 0.4 秒内的
        点击不收回（YoungBar #6）；图标上盖着别的窗口时改用辅助功能按（pelmet #43）；没刘海的屏满了、展开没地方画时改开面板（SaneBar #103）；
        自动隐藏的菜单栏，指针停在顶上等它滑出来（Thaw #1673）；27 上点另一块屏那份图标，菜单和面板开在那块屏（Thaw #1137）；锁屏时不拖着还图标。
      - **没做**：桌面空间多、每个空间一条菜单栏时窗口列表要合起来看（Thaw #1931、#1949）；同一个 bundle 两个进程都有图标（Thaw #1994）；从右往左的语言；
        26 上藏了「声音」后调音量的浮层不出来（Ice #701、#719，系统自己的）。
      - **没真机验**：上面 15–26 的全部、27 的睡醒和解锁。HANDTEST「又对着 18 个同类工具查了一遍」，第 1 步最要紧。
    - ⑱ **从面板点开、用完收回去时苹果菜单自己开、指针乱跳**（2026-12-25，用户录屏 + PR #116，macOS 15）。
      - 起因（PR #116 在 15.7 上量的，钉钉）：图标第一趟就放回收起那一段了，但挑的邻居和它压着 19 点，怎么放都贴不齐，当成没挪成又拖四趟；
        每趟之前还在它报的位置 ⌘-点一下「叫醒」（照 Ice 的 wakeUpItem），那是屏幕外，系统夹到左上角，点中苹果菜单，指针也跟着藏、放五次。
        用户那段录屏苹果菜单开了八次、最后还报「没挪回原处」：两个落点各试一遍、都没认出它已经回去了——多半是它还报着屏幕左沿（别家 26 上
        的日志有 (0, 16)、(3, 22)），这一半是推断。
      - 改法：压着的窗口不当邻居（`returnSpot`，PR #116）；每拖一趟先看是不是已经在要去的那一段，在就停（`MenuBarMover.move` 的 `isThere`，
        PR #116 只管收回去，设置页换排也用上了）；叫醒那一下整个删掉（Ice #642、Icey #122 都是它；Thaw #1187 量过，第一趟超时的后面 55 次一次
        也没成）；15 上最多三趟。报着左沿的（`MenuBarSections.isAtLeftEdge`）不算停住，多等一秒，还在那儿的当它落对了（`MenuBarTidy.isPut`）。
      - 指针：放回去之前等 20 ms 让最后一个事件过完（Thaw #318、#1348：不等的话停在屏幕角上）；放回去后马上能动（`MenuBarItems.warp`，系统默认
        有 0.25 秒不理真鼠标）；手没停就一直不挪，不再等满半分钟硬来。
      - 没做：菜单栏自动隐藏、手又一直没停过 0.7 秒的，图标会一直借着，等下一次。
      - **没真机验**：PR #116 自己的改动作者在 15.7 上走过；合起来的这一版还没有，开发机是 27，走不到这条路。HANDTEST「收回去时不碰苹果菜单」。
    - ⑲ **点开之后指针还是乱飞**（2026-12-25，用户装了带 ⑱ 的测试版 20261225.0608，在自己的 27.3 上点了五个又报）。⑱ 只管 15–26 的 ⌘-拖，
      27 上点开走的是另一条：真的把指针挪到图标上点一下再挪回来（`MenuBarItems.click`，#97 起）。
      - 起因一：**光标从来没藏住过**。Kitty 不在最前面时系统不理它的 `CGDisplayHideCursor`，还照样回成功（本机 27.3 用小程序截图核对：直接藏，
        光标还在；先设 `SetsCursorInBackground` 再藏，没了）。15–26 拖图标时同样藏不住，看着就是指针飞到屏幕边上再飞回来。Ice、Thaw 一启动就
        开着这个开关；我们只在借用指针的那零点几秒开（一直开着的话别的 App 的光标会变不了形状，Thaw #318 里它自己说的）。
      - 起因二：归位只挪指针、不发事件，和前面发的点击不在一个队里：点击送得慢时指针先回来、又被带走；菜单开着跟踪鼠标时光挪也可能不算数；
        那个图标的 App 不知道指针走了，提示条一直挂着（Thaw 2026-12-24 的 #1994 刚修同一处）。改成排在点击后面再发一个「移动」。
      - 改法：点击和 ⌘-拖共用一个 `MenuBarItems.borrowingPointer`（藏 → 做 → 等送完 → 归位 → 等 20 ms → 露出来，外面取消了也走完），原来两份各写各的
        删掉；自己发的事件都从 `mouseEvent` 出，发完不压住真鼠标（原来点击那一路没设，系统默认压 0.25 秒）。每次借用记一行日志（搜「借用指针」）。
      - 没做：不挪指针、只用辅助功能按（Thaw 3 先按、没反应再点）。#97 就是从那边改过来的：有的 App 按了弹窗开错位置，或者一开一关。
        菜单栏自动隐藏、全屏时要把指针推到屏幕顶上让菜单栏放下来，这一段（约半秒）照旧看得见。
    - ⑳ **点图标时光标闪一下、鼠标动不了；15 上有的 App 说「放不下」**（2026-12-25，用户装了带 ⑲ 的测试版 20261225.0639）。
      - **27 的闪和动不了是 ⑲ 改出来的**：藏着光标等 80 ms 再放回去。日志「借用指针：原来在 (1193, 92)，去了 (957, 489)，放回后在 (1193, 91)」：
        手已经把指针挪开了，又被拽回原处；手没动的，光标空了约 110 ms，看着就是闪一下。真的鼠标从它自己原来的位置接着走，不从发事件的地方走。
      - 量法（本机 27.3，拿自己临时放的一个状态栏图标，边点边录屏逐帧看，用户停手 45 秒才开始）：发完当场放回、不藏，12 次都收到（9–24 ms），
        光标多半一帧都没离开原处，偶尔一帧；直接发给系统菜单栏进程（带不带窗口编号）、发到 annotated 那一层都没人收。
      - 改法：`MenuBarItems.click` 只发按下、抬起，当场放回，不藏、不等；之后 100 ms 里要是还停在图标上（系统忙、点击送得慢）再放一次，手挪开了的
        不碰。手还按着时最多等一秒，不混成拖。⌘-拖（15–26，要几百毫秒）照旧藏着，做完要是指针已经在手里就不放回（`MenuBarSections.isHand`）。
      - 不改成「先用辅助功能按」（Thaw 3 的做法）：#97 的 Electron App 收到「按」时拿不到图标位置，弹窗掉到屏幕左下角；有没有反应也只能猜。
        ponytail: 照当前指针摆弹窗的 App 会开在指针那边，有人报再按 App 等一等。
      - **15 的「放不下」多半不是放不下**（读代码列的，没有用户那台的诊断包）：① App 忙，辅助功能只问一次、等 0.25 秒，没答就算失败 → 问四次，只有一个
        图标的直接看它的窗口在哪（`place`）；② 图标已经挪出来了，还要 App 自己也报对位置才点，答得慢就又拖回去 → 窗口编号对得上、点得到就点
        （`landing`）；③ 刚收回去的报着屏幕左沿，认不出在哪段 → 照扫描记着的，等它报出真的位置再点、再拖（左沿那一点是苹果菜单）；
        ④ 没读到的改说「没读到「X」的图标」，不再说放不下。
      - 顺手的（对着 Ice、Thaw、Hidden Bar、dimble 的反馈看的）：
        - 「只借一个」没借成按 App 记（`Borrowing`）：原来一个没借成，以后点谁都整段展开、先白等一两秒。
        - 再点还没收回去的同一个：原地再点，不先拖回去再拖出来（Thaw #342）；图标还没出来又点了一次的，接着等那一趟。
        - 先收起露出来的那一段、再把图标挪回去：原来反过来，邻居挤在刘海后面放不下，图标留在外面。收不用指针，收完再等手停才挪。
        - 展开满时间后还在用菜单栏的，用完再留三秒才收（Ice #39）；一秒还没点着的岛上说一声「正在打开」（Thaw #767）。
        - 快捷键、点空白处展开了放不下，也改开面板（原来只有点小箭头会，Hidden Bar #589）。
        - 15–26 上打开早就收着的 App，不再为它整排露 8 秒（27 只露它自己，照旧；第一次见到的照旧露）。
      - 没做：指针路过时钟、Wi‑Fi 时收起的闪出来（27，停一下再放的话快手第一下会点空，没量过，设置里能关）；连点两个时先开第二个再一起还；⌥ 点才有的菜单。
      - 27 上「整排放开一下让系统建图标」（`letBuild`，⑰）：真点测试时看到，不在「应用程序」里的 App 放开时出来、一收起又被系统藏掉，本机
        27.3 同 27.0.1——不再为它们放开，白闪；原来没等到就按 App 记住、重开它也不再试，改成按每次打开记（`buildAttempt`）。
        「应用程序」里的要不要整排放开才建，仍没量到（⑰ 手测第 9 步）。
      - 改完找没参与的看过一遍代码，查出九处（最重的：15–26 上图标还报着屏幕左沿时会照那一点点下去，点中苹果菜单），都改了。
      - 改完在本机 27.3 量过（2026-12-27，Kitty 退出后点自己放的图标；手在动是发合成的移动事件，边点边查每一步）：手停着 10、手在动 6、右键 4、
        弹菜单 4，24 次都收到、指针都在该在的地方，手停着和右键那 14 次一共只有 1 帧原处没光标；⑲ 的点法同样量 3 次，次次把指针拽回去两下。
        日志里用户从面板真点的两次，指针也没离开原处。
      - **没真机验**：15–26 的全部，包括「发完当场放回指针」在这两个系统上行不行。HANDTEST「菜单栏收纳：点图标不闪、不抢鼠标」。

- **「系统拒绝了」那句说清楚、给办法**（2026-12-28，0.12.1，分支 `menubar-refused-wip`；用户的反馈截图：设置页顶上一行橙字「这一版 macOS
  拒绝了收起菜单栏图标的请求……」，没有按钮，看的人不知道怎么办，用户「按建议改」）。对方的系统版本和日志没拿到，27.4 测试版拒了白名单是最可能的一种。
  - 原来四件不同的事都说成「拒绝了」，`MenuBarTidy.failure`（纯函数，单测 `failureKinds`）分开：`refused` 连着三次回话说不行；`unanswered`
    中间有没回话的（每分钟再试，不说「拒绝」）；`switchFailed` 白名单被拒过、系统开关又读不了或写不进；`ignored` 白名单被拒过、系统开关拨了菜单栏
    没变——**只有这一种才说这台 Mac 上收不了**。
  - 设置页那一行右边有按钮，和刘海岛上的是同一个（`MenuBarTidyTab.blockButton` → `useSystemSwitch`）：前两种「改用系统开关」，第三种「再试一次」。
    「收起方式」照旧在「高级…」里：要用到它的那一刻入口已经在页面最上面。
  - `requestAccess` 的结果多分一种：`denied` = 选对了文件系统还是不让读 → 说清楚、给「去授权」（完全磁盘访问权限；27.4 上同类工具有人要给了它、
    重开才行，Thaw #2019）；`unsupported` = 读得到、解不开。原来都说「无法确认系统是否应用了……」。读得到却解不开时不再弹选文件的窗口。
    结果记一行日志「要改用系统开关：granted / cancelled / denied / unsupported」。
  - 选文件的窗口改走 `FilePanel.begin`（原来 `NSApp.activate()` + `runModal`）：从刘海岛上点时 Kitty 不在前台，27 上那样开的窗口会落到别的窗口
    后面，看着像点了没反应。开着时再点一下拿到最前，不叠第二个（Thaw #2019 同样踩过）。
  - **选文件的授权不用另外存**（2026-12-28 本机 27.3 只读探针，用户自己在打开面板里选的文件；探针和 Kitty 同一个团队签名、读法一样）：没选过读不到；
    选完当场读得到；退出重开、换一个新编的版本（相当于更新）、系统重写了那份文件（换了文件编号）之后都还读得到，29 条。授权是系统记在文件上的
    扩展属性 `com.apple.macl`，重写时跟着留下。所以不学 Thaw 存 security-scoped bookmark。只验了读，重启电脑之后、Kitty 自己真的拨开关没验。
  - 27.4 上整条路没有机器试（Thaw #2019 有人选了文件照样读不到，那时走上面的「去授权」）。
  - **15–26 上也能选新图标放哪段**（2026-12-30，0.12.1，分支 `claude/menubar-new-icons`；对标 Ice 后用户「先做这条」。
    Ice #6 👍71 要了两年没做成；Thaw PR #349、Hidden Bar PR #503 都是做成一个设置）：
    - **来由**：15–26 系统把没见过的图标排在最左，正好落进收起、开着「始终隐藏」时落进始终隐藏，新装的 App 像是没有图标。原来只露 8 秒。
    - **做法**：「新出现的图标」（`Prefs.menuBarTidyNewApps`，常显 / 收起 / 问我）在 15–26 上也出。第一次见到的由 `welcome` 照
      `MenuBarSections.home` 定下归哪段、记进 `places`，挪的事交给原来挪回跑位图标的那一套（`returnStrays`：等手停 2 秒、菜单栏上
      什么都没开着，挪不成的下次打开再挪），不另写一条路。常显的挪好就看得见、不再整段露 8 秒，没挪出来才露；归收起的先露完再挪。
    - **问我**：没答之前先收着（27 上是先常显：那边不用挪，这边先挪出来、答了收起再挪回去，指针要跳两次）。
    - **默认常显，15–26 的行为因此变了**：升级上来的，以后第一次见到的图标会挪到竖线右边。默认值全 App 一套（mac-native §1），27 本来就是它。
    - **怎么算「第一次见到」**：刚打开、没记过位置的 App（`noticeLaunch`），或者早就开着、窗口是这十秒里新出来的（`newcomers`，在 App 自己的设置里
      打开了菜单栏图标）。`places` 会因为 App 没答上来而忘掉一格（`rememberPlaces` 的 missed），所以另记这次运行里见过谁（`seenApps`）：
      不然 App 卡住、用户重开它，收起的会被当成新的挪出来。刚启动半分钟、刚登录的两分钟里不算（一堆一起起来，分不清）。
      另外要排在最左才算（`isNew`）：左边还有早就在的图标，说明系统记得它的位置、用户以前摆过——不然升级后才第一次打开的、早就收着的 App 会被挪出来。
      收着的里面排在最左的那一个（升级上来还没记过、后来才打开的）分不清，照新的算。
    - **对标查过**（Ice #6 #572、Thaw #349 #699 #1069 #1370 #1421 #1531 #2047、Hidden Bar #334 #503 #679）：Thaw #2047 是把旧图标认错了主人、当成新的
      挪出去——我们按进程问辅助功能，窗口只用来看新不新，记过位置的一律不算新。
    - **没做**：一个 App 一次加好几个没名字的图标（Stats 这类）认不准是哪一个，不挪、不问，照旧露 8 秒（设置的说明里写了）；Kitty 没开时新装的，
      打开 Kitty 时照系统摆的地方记。**没真机验**：开发机是 27.3，这条路跑不起来，手测在 HANDTEST 同名一节。
  - **收起、展开的判断单独拆出来**（2026-12-30，0.12.1，同一个分支；用户「先做第二条」）：
    - **做法**：原来散在 `MenuBarTidy` 里的十来个状态搬进纯值类型 `MenuBarTidy/MenuBarFlow.swift`（不碰 AppKit、不读偏好、不起定时器）。`MenuBarTidy` 只经
      `act` 走：先把此刻的情况（自动收回几秒、演示模式最多露到哪、收不收得起来、麦克风）填进去，走一步，状态换了重套菜单栏、`timer` 换了重新计时。
      **以后改「什么时候收、什么时候展开」只改 `MenuBarFlow`，改完跑 `MenuBarFlowTests`。**
    - **穷举进了单测**（`MenuBarFlowTests`，⑬⑮ 那两次的脚本没留下来）：能做的事按任何先后全走一遍，看事情了结以后停的地方对不对、停不停得下来；对不对由一份
      只记「谁要它露着」的小账说，不照抄实现。平时分五组走，调试构建约 6 秒；全放在一起约一百零九万个状态、半分钟，用法在文件头，改了这一块要跑。故意改坏 19 处，处处查得出来。
    - **挑出来的停错**（都是原来就有的，修了）：① 一键还原（15–26 是全部露着）以后，两条线在刘海后面时挪一个图标，过几秒全收回去；还原以后改「展开后
      自动收回」也不照新的来；② 从面板点开图标时为它露出了那一段，紧接着在设置里挪的正是它，挪成以后那一段一直露着；③ 接着外接屏、演示模式开着时自己点收起，
      一秒后又展开；④ 条件撑着时挪图标、或挪到一半自己又展开，过几秒收掉，条件还满足着却不再展开；⑤ 全部展开着时条件来了，再点回「展开」，过几秒收掉，同样不再展开。
    - **没做**：27 的两种收法（白名单 × 系统开关，⑬ 的十五种环境）没抽，状态还在 `MenuBarTidy` 里。**没真机验**：①–⑤ 要么只在 15–26 上有，要么要挪图标，
      开发机是 27.3；手测在 HANDTEST 同名一节。
  - **卸载了的 App 不再剩空图标**（2026-12-30，0.12.1，分支 `claude/menubar-uninstalled`；用户在 27 上截图：收起那排末尾两个虚线框）：
    - 27 的三排把名单里没在跑的也列出来，没分「没在运行」和「已经卸载」，卸载了的取不到图标就画成虚线框。`tiles` 多收一个 `installed`
      （`MenuBarItems.isInstalled`：在跑，或系统找得到它、又不在废纸篓里），卸载了的不列。**名单和顺序都不删**：装回来还在原来那排，
      两台 Mac 装的 App 不一样时也不会互相删掉。面板、搜索、刘海岛只列菜单栏上真有的，本来就没有这个问题。
    - 跟着改了演示模式：那一格没了就取消不掉「演示时藏起来」，所以卸载了的不算挑过（`pickedToConceal`），剩它一个时照「没挑」办。
  - **声音、电池、专注模式画此刻的样子**（2026-12-31，0.12.1，分支 `claude/menubar-live-icons`；用户截图：菜单栏上是 AirPods，设置里那一格还是喇叭）：
    - 系统的「声音」跟着输出设备换图标，我们画死成喇叭；同类的查了一遍：电池（真菜单栏上有电量和闪电）、专注模式（跟着开着的那一种）也画死了。
      都在 `MenuBarSymbol` 一处换（`MenuBarLiveIcons`），面板、搜索、刘海岛那一排、设置三排一起跟上；输出设备和电源各挂一条系统通知，不轮询。
    - **认耳机按型号，不按名字**：用户的 AirPods Pro 改过名，名字里没有这几个字，刘海岛的「已连接」和播放卡片也一直画成普通耳机，一起修了。
      音频设备的型号是「2024 4c」（产品号 厂商号），交给系统的类型表认（`Headphones.kind`），不自己记编号；表里没有的（27.3 上是 AirPods 1、2、
      第一代 Pro）退回看名字。是不是耳机看输出流自己报的类型，蓝牙音箱不会认成耳机。
    - **没跟**：Wi‑Fi 强弱和关着、天气、VPN 连没连、计时器走的字：系统此刻画成什么读不到，猜错比固定的一个更糟。静音没量过，照旧画喇叭 / 耳机。
      第三方 App 照旧画 App 图标，不截菜单栏（2026-12-12 定的）。

### 截图里的图上选字和翻译方式（2026-12-16，下一版）

- 起因：用户「截图的时候识别并拷贝能切换为在截图上 OCR 识别、直接选想拷贝的文字（像那个聊天软件的截图）；翻译盖回原位的入口能放到截图页吗」。
  现状：图上选字只在钉图上有（2026-11-17）；盖回原图在 设置 › 翻译 和翻译浮窗「⋯」里，截图工具栏上看不出、拨不了，而且框选开始时就定了。
  调研：那个聊天软件把「提取文字」「翻译」直接放在截图工具栏上（翻译直接盖在原文上）；PixPin 钉图上选字；CleanShot X、iShot Pro 的识字都是整块拷走；
  系统截图缩略图点开后能用实况文本选字。拍板材料在会话共享笔记 `shot-text-select-2026-12-16.md`，用户「全部按推荐」：
  ① 在遮罩里选（不钉图）② 识字默认仍是拷贝全部 ③ 切换放在按钮旁的 ▾、点了即执行并记住 ④ 翻译旁同样加 ▾ ⑤ 设置那一行放 截图 外面。
- 做法：`Prefs.screenshotPicksText`（注册默认值 false，跟导出、同步）；设置 › 截图 外面一行「识字：拷贝全部文字 / 在图上选字」（`SettingsIndex` 的
  `screenshotPicksText`，搜索词带用户的说法「提取文字」「图上选字」「挑着拷」）。工具栏识字、翻译右边各一颗 ▾（`EditorToolbar.Item.recognizeMenu` /
  `translateMenu`，只在截图框选里；认不了实况文本的 Mac 没有识字的 ▾，翻译关着没有翻译的），按钮图标 / 名字跟着现在的方式（`setModes`）。
  在图上选字的交互和红线在 mac-overlay-panel「截图框选里的在图上选字」。翻译：`captureShots` 把就地翻译的能力总交给遮罩，点的那一刻看
  `translateScreenshotOverlay`（`SelectionView.translatesInPlace`），▾ 里选了就写这个偏好（同设置页、浮窗「⋯」那一项）；⌥S 的流程不动。
- 没做：⌥O（框完就拷）、长图标注、截图历史里的识字不跟这个设置；选字的右键菜单只有拷贝 / 全选 / 退出（没有钉图那样的翻译 / 搜索 / 查询）；
  截图工具栏不做 ⌘K；不加新快捷键。
- 坑：`ImageAnalyzer.isSupported` 每问一次都跨进程问一遍系统服务（测试宿主里每次打一行 XPC 日志），每次框选建工具栏都要问——改成 `LiveText.isSupported`
  缓存一次（钉图选字一并换）。系统选字层的右键菜单是 NSMenu，开在遮罩下面，右键要在 hitTest 里拦下换成 HUD 菜单。
- 单测 `ShotPickTextTests`（▾ 两项、点了照做并记住、认不出字退回、真的认字后 ⌘A / ⌘C / ↩ / Esc / 右键 / 换工具 / 切录屏）；屏上探针
  `liveRouting()`（按需，命令在 AGENTS；2026-12-16 用户同意后跑过一遍、全过：真的遮罩窗口里字上拖选中、选区里空白处按下归遮罩且选区不动、
  ⌘A、字上右键和 ⌃ 点出选字的 HUD 菜单、识字钮上右键照旧是改快捷键、选过字后 Esc 先清选中再退出选字）；截图自检
  `ScreenshotSnapshotTests/renderPickText()`（shot-pick- 开头）。真机项在 HANDTEST「截图里的图上选字和翻译方式」。

### 设置与剪贴板五项（2026-12-16，下一版）

- 起因：用户一次提了五件事：截图翻译默认盖回原图、剪贴板收藏做成按钮、截图设置太多、翻译服务列表占地方、列表的「+ −」挪到标题右边。
  拍板页 https://claude.ai/artifact/AHgX1i8xDi6NKrj912UeWk（现状截图、示意、选项），用户「全部按推荐」。分支 `settings-ux-wip`，一项一批。
- **1 截图翻译默认盖回原图**：只对新装（`Prefs.seedNewInstall` 写 `translateScreenshotOverlay = true`，同剪贴板留 30 天的先例）；注册的默认值不动——
  改它会让没拨过的老用户、旧导出文件、还在旧版的另一台 Mac 悄悄变（mac-native §1「默认值全 App 一套」）。退回浮窗两条：译文卡片上一次性的
  「在浮窗里看」，和认出来只有一个词 / 词组时自动走浮窗（看词典释义；`AppDelegate.looksUp`）。没做：竖排文字（系统识字只按横排认）没实测。
- **2 剪贴板收藏做成标签**：列表样式的搜索线右边放卡片样式顶栏那一排（`Clipboard/ClipTabs.swift`，从 `ClipShelfView` 抽出来两种样式共用）：
  全部 · 收藏 · 各个收藏夹 · 片段，按搜索线量出来的宽用 `ClipShelfView.middle` 分（输入框连粉色标签至少 260，放不下的收藏夹收进
  「更多 ▾」），右键一个标签出「管理收藏夹…」。**做成开关、默认关**（用户看过之后要的：设置 › 剪贴板「搜索框右边显示收藏和收藏夹」，
  `Prefs.clipboardListTabs`，注册默认值 false，跟导出、同步）：关着时一个字不变（范围、收藏夹照旧是粉色标签，Tab 筛选里列着，⇧Tab
  在三个范围里转，⌘← ⌘→ 挪光标）；开着时同卡片样式（`ClipboardPanelModel.tabsShown`：不出范围、收藏夹的粉色标签，筛选里不列，
  ⇧Tab、⌘← ⌘→ 在标签里换）。选卡片样式时这一行变灰（卡片一直有这一排）。不放数字角标：⌘1–9 是粘贴第 N 条，⌃ 数字是系统切桌面。
- **3 截图设置**：外面 7 组 11 行 → 4 组 9 行（快捷键 + 截完图放哪｜拷贝与保存：截图拷贝为、识字、快速保存到、快门声｜「框选与截取 ›」
  「截图历史 ›」｜按键一行两个按钮）；新子页 `screenshot.capture`「框选与截取」：框选时（放大镜、工具栏位置、悬停时识别、保持原色、
  操作提示）+ 截下来的图（圆角、窗口阴影、鼠标指针、隐藏桌面图标），行尾 `ScreenshotTab.captureValue`（圆角 · 工具栏靠哪边）；
  「高级…」16 行 → 7 行、分三组（存出去的文件、计时、识字与钉图）。工具栏位置和 #65（工具栏挡内容）有关，挪出高级。录制页不动。
  偏好键一个没改名，`SettingsIndex` 里挪过的行改了 place；「改按键」那一行并进按键行，登记的标题换成按钮上的「截图里的快捷键…」。
- **4 翻译服务**：外面只留一行「翻译服务 ›」（子页 `translate.services`；行尾 `TranslateTab.servicesValue`：缺配置的先说、一个都没开也是橙字，
  否则列开着的、超过三个写「等 N 个」），推进去是整张列表（组标题「已添加的服务」+ ⓘ、右边「+」），点一行再推进到详情（路径
  `[子页, 服务 id]`，‹ 一层一层退；浮窗错误卡直达某个服务同样先进子页）。搜索「翻译服务」「系统翻译」落到子页那张列表。
- **5 列表的「+ −」**：「+」挂到组标题右边（`ListEditBar` + `.listEditing`，`Settings/OrderedList.swift`；网页搜索的列表就是整页，挂页头
  `DetailHeader` 的 trailing）。点一行就推进详情页的四张（提醒、翻译服务、网页搜索、状态屏的状态）不要「−」：鼠标点不出选中，「−」一直灰，
  删除在详情页底部、右键、↑↓ 选中后 ⌫；点一行是选中的八张名单「+ −」并排。空列表时探头猫和正中的按钮照旧，标题右边的「+」也在。
  别的「添加…」「新建…」文字按钮不动（录一个键、开编辑器、加一行，换成「+」看不出点了会怎样）。
- **6 页头不重复标题、根页不露返回**（拍板之后用户另提的两条，2026-12-16）：标题只留工具栏里的那个——列表页 `PageHeader` 只剩一句说明
  和功能页右边的总开关（两样都没有的页不画），推进去的页 `DetailHeader` 只剩一句状态（名字给读屏）；色块侧栏、推进行上已经有，不再画，
  只有详情页这一项自己的图（翻译服务标志、提醒 / 状态的表情、网页搜索的网站图标、插件图标，`showsIcon`）留着。根页上工具栏的「‹」
  原来是置灰的占位，看着像能点；隐藏后留在左侧又会把标题顶向右约 30 pt：改成根页只在右侧 `.primaryAction` 放无界面占位（26 起
  `ToolbarSpacer(.fixed, placement: .primaryAction)`，15 为 1 × 1 透明不可交互占位）维持工具栏高度（避免推进 / 退回时标题栏 28 ↔ 52 连着内容跳），
  让根页标题直接与下方正文左边线对齐。插件页和推进页的「‹」照旧在左侧露着。

### 日志（2026-12-14 立项）

起因：用户在 0.10.5 截图不出工具栏，日志里查不到任何东西（当时全 App 114 行日志，74 行是出错才写的；截图框选、翻译请求、启动台一行都没有，21 个功能和插件里 8 个一行没有）。用户要求所有操作都记、设置里能看能导出、「像业界标准的产品一样可以随时排查得到」。拍板页 https://claude.ai/artifact/JMykYdao98ReAbAQLPcqze「全部按推荐」（源文件不进仓库）：

- **A1 覆盖面**：外壳 + 全部 21 个功能和插件，每个用户动作一行、每个后台活一行、所有出错都记。**A2 隐私**：只记事件和数字（mac-native §9）。**A3** 平时就全记，不设「详细日志」开关；高频的只记开始、结束和汇总。
- **B1 存法**：自己写文件 + 照旧写系统日志。App 自己只能读回本次启动之后的系统日志（`OSLogStore` 的 `.currentProcessIdentifier`），一重启、一闪退就看不到；`.info` 级系统还不落盘。对标 Raycast 写在 `~/Library/Logs/com.raycast.macos`。**B2** 留 7 天，整个目录超过 50 MB 先删日期比今天晚的、再删最旧的；一天写满 20 MB 就停（记一句）。
- **C1** 设置 › 关于加一行「日志」：「查看…」「导出诊断包…」；启动器里搜得到「查看日志」「导出日志」。**C2** 单独的查看窗口：实时、按功能筛、只看问题、搜索、按天。**C3** 不为普通出错上岛，只在闪退后那座岛的「反馈」里顺手导出。
- **D1 诊断包**：一个 zip 存到桌面、访达里选中，不自动上传：最近 7 天日志 + 环境信息（再加屏幕数和缩放、各项授权）+ 改过的设置（只有开关和选项，不含自己写的文字、地址、文件夹）+ 本 App 最近闪退的摘要（异常和崩溃线程前几帧，同「反馈问题」预填的那份，不带 .ips 原文：asi 里可能有数据）。**D2**「反馈问题」先导出诊断包再开新建问题页。
- **E1** 调用方线程同步追加一行（一次 write，闪退不丢），后台线程也能调（`nonisolated` + `Mutex`），不开队列。**E2** 规矩写进 mac-native §9 + `LogTests` 扫源码。**E3** Windows 之后另起一版 PLAN 跟上查看、导出和覆盖面。
- 分五批（单独分支 `claude/logging`；原定不进 0.11.1，用户 2026-12-16「没放进来的都放进来」改为随 0.11.1）：① 底座；② 外壳、截图、录制；③ 剪贴板、片段、翻译、启动器、启动台；④ 便签与同步、备份、更新、提醒、状态屏、其余插件；⑤ 查看窗口、导出诊断包、「反馈问题」接上。

**第 1 批（底座）**：`Log` 改成自己的 `Channel`（`info` / `warning` / `error` 收 `String`，系统日志里标公开——文件里有什么系统日志就有什么），频道按功能重分（`panel` 并进 `app`、`scroll` 并进 `screenshot`、`nowPlaying` 并进 `island`、`finder` → `finderMenu`、`menuBar` → `menuBarTidy`；片段展开、转文字、更新、便签、同步、状态屏表情、翻译历史、启动器、剪贴板写库各回各的频道）。原有 114 行全部改写：`notice` 按意思分成 `info` / `warning`，错误一律 `Log.reason`，去掉文件名（备份文件名、录屏文件名、音轨文件名）、键盘的名字；录屏 / 录音的出错原话（`localizedDescription`）只给界面，日志在委托回调里另记域和代码。日志文件由 `Main` 在启动 App 之前开（识字子进程、单测宿主不写）。

**第 2 批（外壳、截图、录制）**：`App/AppDelegate+Logging.swift` 启动时记一行环境（版本、系统、芯片、界面语言、开着的功能）、每块屏的大小和缩放、三项授权；系统事件（睡眠 / 醒来、显示器睡醒、切用户、锁屏 / 解锁，记通知原名）、屏幕变化各一行；设置改动按注册过默认值的键逐个比（开关 on / off、数字、短选项照写，自己写的文字记 `<text>`、列表记 `<changed>`）。快捷键（键 → 动作）、菜单和别处触发的动作、每块浮层出现 / 收起 / 关掉（`OverlayPanel.logKind`）、要授权、没有屏幕录制授权。**刘海岛的每条提示记格式串**（`Content.source.key`，插进去的文件名、App 名、文字是 %@；带进度的不记）：全 App 的成败差不多都从这里说，一处接上就有了。截图：开始框选（模式、几块屏、鼠标在哪块）、选区确定（点和像素、第几块屏）、**工具栏每次露出来 / 挪了记位置和大小**（下方 / 上方 / 选区里 / 拖过，出了屏幕、藏着也记）、按 H、框选结束（取消 / 出了什么图多大 / 色值 / 长截图 / 录屏）、拷进剪贴板（图像或文件、多大）、快速保存 / 另存为（好了 / 取消 / 失败的代码）、延时截图、识字拷贝、钉图、截图历史、晾衣绳。录制：准备（区域、几路声音、点按、按键、GIF、倒数）、开始写、暂停、继续、结束（原因、时长、几个文件、挪没挪进保存目录）；录音同样。在 `Log` 调用外面拼的词用英文标识（原因 `cancelled`、位置 `below`）——中文字面量写在调用外面会被多语言的漏网检查当成漏翻的界面字（mac-native §9）。

**第 3 批（剪贴板、片段、翻译、启动器、启动台）**：剪贴板每记一条（种类、带不带格式、来源 bundle id、新的还是挪到最前、共几条）、每次没记的原因（忽略下一次、隐私标记、排除的 App、太大、像密钥、图片没存成）、粘贴（几条、各是什么、纯文本）；向前台 App 发 ⌘V（发给谁、光标左移几格，没有辅助功能授权也记）。片段展开（展开到哪个 App、带填空、有 {cursor}；没展开的原因原来就有）。翻译每次一行（字数、语言方向、几个服务、折叠几个、查词、不用缓存），每个服务一行（用了缓存 / 多少毫秒多少字 / 没成的种类和状态码、截断）。启动器每次执行（哪一类、第几条、共几条、搜了几个字、带命令）。启动台打开（捏合、先退调度中心）、收起、打开哪个 App（bundle id）、删 App 的结果、打不开。

**第 4 批（便签与同步、更新、导入导出、提醒、状态屏、插件）**：便签新建 / 归档 / 删 / 清空最近删除（只有条数）；同步开（文件夹 / 服务器）、停、每一轮开始（手动、文件夹还是服务器）和结果（写了几个文件、拿下几张图、删几张共用图），刹车（要删几条），停下的原因（`Problem.logLabel`：电脑名、出错原话不记）。应用内更新：每次检查（触发、最新版本、抢先体验、哪个站）、没查成、安装（现下 / 用后台下好的）、换好重开、没装成的种类和代码。设置导出（哪几类、多大、带不带密钥）、导入 / 从备份恢复（哪几类、便签跳过 / 没存上）。提醒到点 / 错过几条、推迟、压着的知道了 / 稍后、暂停 / 恢复。状态屏没授权进不去、退出（原因、盖了多久）。保持唤醒开始（多久）/ 停止；睡眠关蓝牙睡前关 / 醒来开；菜单栏收纳展开 / 收起 / 被挡着；程序坞预览弹出（哪个 App、几扇）；访达右键每一项（`Log.caseName`：只要 case 名，带的路径、App 不要）；App 快捷键列了几个；平滑滚动没授权；键位映射套用几个键盘；手势 / 鼠标键做了什么；转文字开始（语言、批量、排着几个）/ 没转成的原因。

**第 5 批（查看、导出、反馈）**：`Shell/LogWindow.swift` 一扇普通窗口（同截图历史窗口）：顶上选哪一天、哪个功能（只列这一天出现过的；功能、插件用设置页的名字）、「只看问题」、搜索；一行一条（时刻、功能、话），不对劲的橙、没做成的红（报错的语义色，不是危险色）；今天那份每秒接着读新写的，没选中东西时跟着滚到底；选中几行「拷贝」/ ⌘C（经 `Paster.write`）；一天最多读后面 2 万行。`App/Diagnostics.swift` 诊断包：`logs/`（ditto 原样拷）、`environment.txt`（`AboutTab.environment` + 每块屏 + 三项授权 + 改过的设置，写法同日志的设置改动）、`crashes.txt`（`CrashReport.recent`：最近 7 天最多 5 次闪退的摘要，不带 .ips 原文），ditto 压成「Kitty Tools 诊断 日期 时分.zip」放桌面、访达里选中（桌面写不进去留在临时目录），不自动上传。入口：设置 › 关于品牌区第二排「查看日志」「导出诊断包…」；启动器「查看日志」「导出诊断包」（`MenuExtra.logs` / `.diagnostics`，不进菜单栏菜单）；「反馈问题」和闪退后岛上的「反馈」先导出诊断包再开新建问题页（正文多一句「诊断包已存到桌面…」，闪退那条不再在访达里选中 .ips——摘要已经在包里）。截图自检 `SnapshotProbeTests.logs()`（logs-*），手测 HANDTEST「日志」1–14。

### 窗口布局（插件，2026-12-19 立项，0.12.0）

拍板页 W1–W5、E3「全部按推荐」（对标 Rectangle；分支 `claude/n1-window-layout`）。代码在 `WindowLayout/`（§4），设置页 `Settings/WindowLayoutTab.swift`。

- **W1 插件**：`Feature.windowLayout`（偏好键 `feature.windowLayout`，排在刘海岛前面），新装、升级都默认不添加，添加后才注册快捷键；归插件页「桌面」组；
  要「辅助功能」（`pluginPermissions`，没有时按快捷键岛上说一声 + 弹系统授权框）。添加状态不同步（`syncsAddition`：一添加就占一整套 ⌃⌥、按下就要授权）。
  设置页只有「快捷键 ›」（十九个录制框在快捷键页「窗口布局」那一节）、权限、关于；页头和介绍页一块演示（`WindowLayoutDemo`：用插件自己的算法在一块
  虚拟屏上轮着摆居中、半屏、四分之一、三分之一、最大化、还原）。家族色自定义的陶土色（`Style.Family.windowLayout`），符号 SF 的窗格。
- **W2 十九个动作**（`HotKeyAction.windowLayoutActions`，枚举末尾追加）：左 / 右 / 上 / 下半屏，四个四分之一，左 / 中 / 右三分之一，左 / 右三分之二，
  最大化，几乎最大化（90%），居中，还原窗口，移到上一块 / 下一块屏幕。
- **W3 默认键**：⌃⌥←→↑↓ 半屏、⌃⌥↩ 最大化、⌃⌥C 居中、⌃⌥U / I / J / K 四个角、⌃⌥D / F / G 三分之一、⌃⌥E / T 三分之二、⌃⌥⌫ 还原、⌃⌥⌘← / → 换屏，
  几乎最大化不设。核过：和别的动作的默认键都不撞（单测），不是系统保留键、不是通用编辑键，⌃⌥ 不出字、别的 App 输密码时照样收得到。
- **审查后改的（2026-12-19）**：
  - **输密码时替身优先**：⌥C / ⌥D / ⌥T 在安全输入时临时挂的 ⌃⌥C / ⌃⌥D / ⌃⌥T 和居中 / 左三分之一 / 右三分之二同一个组合。默认键不改（拍板定的），
    挡着的那段时间让给替身：`secureInputFallbacks(yielding:)` 把窗口布局此刻的键当成可占，`applyFallbacks` 遇到已经注册着的组合不再注册（同进程重复
    注册是 -9878）、直接记进 `fallbackLive`，`fire` 收到窗口布局动作时先看它的键是不是被替身占着、是就改派。持有者在前台、被留在后台（`likely`）都让：
    那段时间只带 ⌥ 的键全收不到，剪贴板、翻译只剩替身这条路，摆窗口还有菜单栏和启动器；只在前台时让的话，被浏览器留着几十分钟的那种剪贴板整段用不了。
    终端类（`takesFallbacks` 为假）、按 App 停用的（`reserved`）照旧不让。快捷键页的演示和录制框的提示教的 ⌃⌥C 又对了；单测锁住「全部默认键时每个
    只带 ⌥ 的默认键都有替身」。
  - **没添加时不占查重**：录制框（全局动作、启动器命令两处）跳过「所属插件没添加、自己也没存过键」的动作（`HotKeyAction.checkedForDuplicates`）——看不见
    也清不掉。添加时 `resolve` 把默认键让给别的动作存下的键，**也让给启动器命令设了的键**（`taken`，`hotKey` 读命令的快捷键表）：不然没添加时录给命令的
    ⌃⌥ 键在添加后反倒让命令注册失败。别处（关着的功能、存过键的）照旧算。
  - **别的摆窗口工具也在跑**：设置页、介绍页按 bundle id 认（Rectangle、Rectangle Pro、Spectacle、Magnet、BetterSnapTool、Moom——后四个是 Rectangle 自己
    认的那份），有就一行橙字「另一个摆窗口的工具也在运行，同样的快捷键两边都会响」（不写名字）。不改注册：全局快捷键是非独占的，两边都会收到。
  - **旁白让路**：旁白的修饰键就是 ⌃⌥，VO + 方向键是主导航，VO-U / I / J / K / F / G / E / T / C / D 都有用。旁白开着（`NSWorkspace.isVoiceOverEnabled`，
    KVO 看着、窗口布局添加着时变了就重新注册）时不注册窗口布局里修饰键恰好是 ⌃⌥ 的那十六个（`yieldsToVoiceOver`；带 ⌘ 的换屏照常，用户改成别的
    修饰键的照常），快捷键页那一行写「旁白开着，这个键让给旁白」、设置页说一句；菜单栏、启动器、手势、鼠标键照样能摆。不用「旁白开着时整个插件停掉」：
    换屏的两个和别的入口还有用。
  - **写的超时**：写大小位置、摆完读回来放宽到 1 s（`WindowLayout.writeTimeout`，`DockWatcher.value` 加了 `timeout` 参数），一下写超时就不再写后面的；
    读回来读不到不当成摆好了（原来 `?? wanted` 会让对齐那一步不跑）。那个 App 卡住时主线程最坏约 4 s。
  - **还原的记账**抽成纯的 `WindowRestores`（单测）。
- **W4** 不做拖到屏幕边吸附（macOS 15 起系统自带）。
- **W5 别的入口**：菜单栏右键一行「窗口布局 ›」子菜单（StatusMenuLayout 每族一行）；启动器打「左半」「最大化」「居中」、英文 left half / maximize 出对应动作
  （`LauncherItem.aliases`）；触控板手势、鼠标按键的动作表（`TargetMenuItems` 按 `HotKeyAction.sections`）自动多一组，插件没添加时那组不列、
  绑了的不响应（`isActive`）；速查表一组；主界面不摆格子（`Home.unlisted`：插件那一节会多出十九格）。
- **E3 算法**：位置怎么算改写自 Rectangle（MIT，许可随包 `Resources/rectangle-LICENSE.txt`，关于页 credits 一行）的 WindowCalculation——半屏 / 四分之一
  （HalfSplitFrameCalculation，往下取整前加 0.0001）、三分之一和三分之二（竖着的屏换成上中下）、居中（比屏大的那一边铺满，两边都大 = 最大化）、几乎最大化、
  换屏（DisplayTransfer：贴着屏幕边的到那边照贴、没贴的按中心点比例、太长截短，四边都贴 = 铺满，横竖屏互换时贴三边的那扇改成原长居中）、屏幕先后
  （yThenMinX：按上下分排、每排从左到右，2 块屏上一块 = 下一块）、设不进去的大小（照目标贴着的边对齐，再挪回可用区域——放不下时让左边、上边留在屏上，
  这一处是我们自己的写法）。都在 `WindowPlacement`，纯函数、Cocoa 坐标，单测 `WindowLayoutTests`。**没搬**：它的偏好（几乎最大化的比例、分屏比例）、
  重复按切换尺寸 / 换屏（subsequent execution）、间隙、台前调度避让、动画、`DockUtil.correctedVisibleFrame`（程序坞跟着鼠标换屏的那一刻 visibleFrame
  可能还是旧的，按下那一刻读；真遇到摆进程序坞底下再补，ponytail 在 `WindowLayout.swift`）。
- **执行**（`WindowLayout.perform`，主线程、按下才做）：前台 App 的焦点窗口（没有取第一扇；表单不摆），窗口跨着两块屏时看标题栏在哪块（没有再看面积）、用那块屏的 visibleFrame；
  辅助功能坐标原点在主屏左上，和 Cocoa 的互换只用主屏的高（`NSScreen.screens[0]`，上下错落摆的屏也对）。摆法照 Rectangle：大小 → 位置 → 再大小；
  App 开着 `AXEnhancedUserInterface` 时先关、摆完打开回来；换屏后大小没对上再摆一遍、25 ms 后再核一次；读回来大小还不对就照贴边对齐、挪回屏里。读复用
  `DockWatcher.value / point / size`（读窗口 0.3 s，写和摆完读回来 1 s，见上）。**还原**按窗口记（辅助功能对象 CFEqual，`WindowRestores`）：第一次摆之前的框；窗口被手动挪过（现在的框 ≠ 上次摆完读回来的）
  就重记；还原成了才忘。App 退了的下次摆时扔掉，最多 64 扇，插件移除时全忘。ponytail：关掉的窗口那一条留到 App 退出或被挤掉；本 App 自己在前台
  （设置窗、全部便签）时只响一声（主线程用辅助功能问自己要等到超时）。
- **又对着同类工具查了一遍、修的 6 条**（2026-12-25，用户「窗口布局也去寻找 github 热门高星项目」「一起修掉」；看了 Rectangle、Loop、AeroSpace、yabai、
  Amethyst、Hammerspoon 的代码，前五个连 issue / PR，OmniWM、MacsyZones、Spectacle 只搜了 issue / PR）：
  ① **那块屏拔掉后还原**：原来照旧坐标写，27.3 实测窗口被系统拦在屏幕边上、只露 40 点一条，还返回成功，记账又先删了、再按只响一声。现在旧框的标题栏在现在的
  屏上露不出 40 点就大小照旧、在当前屏居中（`WindowPlacement.restored`），还原走和别的动作一样的 `place`，写成了才忘掉记账。
  ② **换屏后拿到最前**（`bringForward`，同切窗口的 `WindowServer.bringToFront`）：那块屏正开着全屏 App 时窗口落在它后面的桌面上，像是不见了（Rectangle #120 / #255）。
  ③ **调度中心开着不摆**（`LaunchpadMissionControl.isActive`，只认 27），响一声。
  ④ **换屏后 25 ms 再核一次大小**（`recheck`，Rectangle、Loop 都这么做）：系统按窗口当时算在的那块屏限制大小（27.3 实测），刚挪过去时可能还按旧屏算。没对上先只写大小，
  写得进去才重摆——最小尺寸的窗口不会挪出去又挪回来。25 ms 里又按了别的动作，上一次就不再核。
  ⑤ **跨着两块屏看标题栏**（Rectangle #2005）。
  ⑥ **大小没变只写位置**（Rectangle #1899，少闪一下）：贴着程序坞时系统少给 1 点高，所以按「上次要的多大」认（`WindowRestores.needsResize`），不能只看差不多大——
  中间三分之一比两边宽 1 点，不写就留缝。
  **先不做**：前台 App 进程号是 -1（27.0.x，本机 27.3 上 117 个进程一个都没有；牵涉切换器、App 快捷键等好几处，单独做）；程序坞自动隐藏时底下留空**别照 Rectangle 校正**
  （#1922 有人在 27.2.1 量过：旧的可用区域连 App 的大小一起限制，校正后空隙变成上下各 44 点）；没有焦点窗口时取第一扇（可能是访达后面的某扇，没证实）。
- 手测 HANDTEST「窗口布局」和「窗口布局：对着同类工具查完修的 6 条」。

### 截图上传（2026-12-19 拍板 U1–U3「全部按推荐」，0.12.0，分支 `claude/n3-shot-upload`）

- **U1 传到哪**：S3 兼容存储（AWS S3、R2、阿里云 OSS、腾讯云 COS、七牛、MinIO：接入地址、区域（空 = us-east-1，R2 填 auto）、存储桶、Access Key ID、Secret、路径前缀、可选的公开访问地址、路径风格）+ WebDAV（单独一套：地址、用户名、密码、文件夹、公开访问地址，不混用同步的）。S3 一次 PUT、SigV4 自己算（CryptoKit 的 HMAC-SHA256 / SHA256），签名按 AWS 文档的两组测试向量核过（`ShotUploadTests`）；跳转不跟（签过名的头不交给别的主机）。WebDAV 复用 `WebDAV`（`put` 多了内容类型和进度两个参数），先 `makeFolders` 建日期目录再 PUT。代码在 `Screenshot/ShotUpload.swift`。
- **偏好怎么存（替用户定的）**：传到哪、两套配置（JSON）、截完自动上传都是**这台电脑自己的状态、不注册默认值**——不导出、不导入、不进全局同步（同截图的存储文件夹、同步的服务器：别人给的文件不该能把截图改发到他的服务器、替你打开自动上传）。所以 `customHosts` / `privacyLosses` 不用补。只有「链接拷贝成」注册了默认值（`url`），跟着导出走。Secret / 密码只进钥匙串（`shotUpload.s3.secret` / `shotUpload.webdav.password`）；日志只记字节数和成败。
- **U2 入口**：角落的缩略图、晾衣绳（`ShelfCard.Command.upload`）、截图历史（右边那一列和右键，`ShotActions.upload`）、钉图右键「上传并拷贝链接」，都归截图功能（关着不出）。没配好时这一项照样在，点了打开 设置 › 截图 › 上传 那一行（`showSettings(.screenshotUploadService)`）。设置 › 截图 第三组多一行「上传 ›」（行尾写传到哪），子页：传到哪（选单 +「设置…」开表单 `Settings/ShotUploadForm.swift`，表单里「测试连接」写一个小文件再试着删掉）、截完自动上传（默认关，没配好时灰着，开着时副标题写传到哪）、链接拷贝成。连接信息在表单里、不进登记表（同同步的「连接服务器…」），登记表里三行都有舞台演示（`ScreenshotPreview.upload / uploadAuto / uploadFormat`）。传的时候刘海岛「正在上传…」+ 百分比细条 + 「取消」，传完「链接已拷贝」（前导缩略图），失败说原因、给「打开设置」（地址 / 密钥 / 权限类）或「重试」（网络 / 服务器忙）。
- **截完自动上传**：拷贝、存储、另存为之后（框选、长截图都走 `output`；刚拼好的长截图进标注遮罩后从那里出图也传，从截图历史改标注的不传），钉图、识字、截图翻译不传。钥匙串里没有密钥时出警告岛 + 「打开设置」，不替用户开窗口。
- **传完写不写剪贴板**（12-19 审查 1）：开始上传时记下剪贴板的 changeCount，传完时没变才写链接（「链接已拷贝」）；变了（又截了一张、在别处拷了字，或者剪贴板历史关着时刚拷的图）不冲掉，岛上「已上传」+「拷贝链接」。几张一起传：后开始的接管岛（进度、取消），前面的不再推进度、结果照常出（ponytail：被接管的那次没法再取消）。
- **审查后补的几条**（12-19）：WebDAV 换了服务器（主机、端口、https 降成 http）或用户名时，钥匙串里的旧密码不沿用、要重填（S3 的 Secret 只签名、不出网，照用）；存进偏好前规范化（地址去掉查询串），地址里带用户名密码的表单不收；存储桶名带点又走 https、接入地址是 IP 时自动按路径风格（同 AWS SDK）；IPv6 字面地址用 URLComponents 拼；S3 的 RequestTimeout / SlowDown 这类归「重试」；配置的 JSON 缺键照样读（`init(from:)` 用 decodeIfPresent）；表单只在打开时读一次钥匙串。
- **U3 拷贝成**：网址（默认）/ Markdown `![](…)` / HTML `<img src="…">`，`Paster.write(string:record: true)`。
- **对象名**：前缀 / 年 / 月 / 日 / 时分秒-6 位随机.扩展名（本地时区）；传的是截图存出去的同一份编码（默认 PNG 原样，设置里选了 JPG / 1 倍按存储的规矩换一次）。
- ponytail：一次 PUT、不分片、不后台续传（S3 单次上限 5 GB，截图几十 MB 以内）；几张一起传各传各的、岛上是最后那张的进度；表单里没有「清掉这套配置 / 删掉钥匙串里的密钥」，要的话再加。录屏、录音不传。

### 界面做减法（2026-12-22 拍板，分支 `claude/calm-ui`；前三批同日撤回）

用户「按照你的审美和设计思路，你认为当前应用还有哪些优化的方案和空间」→ 方案页 https://claude.ai/artifact/DDYJQoDLtX5GdzXz4rhmNV ，
12 项「全部按推荐」，四批做完后随 12-22 16:23 那一版测试版发了出去。

- **前三批撤回了**（2026-12-22 晚，分支 `claude/calm-revert`，一批一个撤回提交）：测试版用户反馈新排版不好看，用户「还是改回之前的」。
  撤回的是第一批（A3 剪贴板来源只说一次、A4 启动器不逐行写「应用」、A5 翻译原文框跟着字数长、C2 空状态换成猫）、
  第二批（A1 家族色 19 → 6、A2 红只留给危险、A6 字号 22 → 6 档）、第三批（B1 主界面分主次和共用一份「常用」、
  B2 第一次打开先按 ⌥C、B3 插件介绍页的静态图）。界面、mac-whisker 里跟着改的规矩、手测都回到这三批之前的样子。
  以后要再动这些地方，先出真截图给用户看过再做，别照那张方案页直接重做。
  - 那一版测试版启动时删了刘海岛快捷动作的先后和关掉的几个（`islandActionOrder` / `islandActionsOff`）：撤回后先后回到默认；
    六个全关过的在那一版被换成了总开关 `islandShowsActions`，`Prefs.migrate` 把它换回「六个都关」（单测
    `retiredIslandSwitchTurnsBackIntoSixOff`）。`homeFavorites`、`homeFavoritesMigrated`、`clotheslineHintShown` 三个键留在装过
    那一版的偏好里，没人读。
- D1 删设置选项（用户 12-22「全部按建议删」：清单页 https://claude.ai/artifact/Qn5wd7QkQHoLnzH7ZLzeRk ，225 项删 26 项，拿不准的 7 项
  都留着）。没改过的人那一行没了、效果就是默认值；改过的人照旧看得到、改得了，改回默认后下次打开才没有。
  - 2026-12-24 起是 25 项：菜单栏收纳的「面板位置」（原名「快捷键打开的面板」）改成管所有打开方式，用户「放回给所有人看」。
  - 名单只有一份 `SettingsItem.retired`，页面上那一行包一层 `RetiredRows`（改过才列；列出来以后当场不消失），设置搜索、启动器搜设置走
    `isShown` 看同一条。偏好键、导出、同步、「恢复默认」都没动。
  - 跟着变的只有三处：日历两项（月历标出有日程的日子、日程用日历的颜色）默认从关变成开；刘海岛的触感跟着 通用 › 高级「触控板触感」，
    单独关过岛的照旧关；菜单栏收纳「悬停展开」的说明不再提下面那一行。
  - 刘海岛「高级…」里三项都在名单上：一项都没改过时按钮也不出；切换窗口「更多」同理整组不出。
  - 原来就打开了日历那两项的人，那一行也没了（和新默认一样）。
  - 评审抓到两条（都改了、各补一条单测）：设置窗关掉只是藏起来，两分钟内再开时改回默认的行还在（`SettingsNavigation.closings`）；
    侧栏按页的搜索词里还留着「模糊」「触感」「快捷指令」「出场」。月历标点默认开了，整月读日程时不再取标题、备注。
- **单独**：C1 启动器直接搜到「你抓住过的」（剪贴板 / 截图里的字 / 便签，最多三条、
  满两字才出、能关），单独立项，先出样子和速度实测。
- 不动：弹簧动效、截图飞入、晾衣绳、刘海岛、截图工具栏的分组。不做：主题皮肤、更多动效、新插件。

### 关闭全部钉图的快捷键（2026-12-24，0.12.0，分支 `pins-close-hotkey-wip`）

用户「一键快捷键取消所有钉图，加一下这个功能」。原来「关闭全部钉图」「隐藏 / 显示全部钉图」只是菜单项（菜单栏、启动器、主界面），没有快捷键。

- 两项都改成全局动作（`HotKeyAction.pinsClose` / `pinsToggle`，追加在枚举末尾，归截图），快捷键页、速查表、触控板手势、鼠标按键、
  「在这些 App 里停用」、导出和同步跟着都有。启动器里的 id 沿用 `pins-toggle` / `pins-close`（使用记录不丢）。
- **默认不设键**：低频、会关东西，老用户也不该突然多一个这样的键（同钉住剪贴板内容、录音、晾衣绳）。
- **关闭全部能撤销**：岛上「已关闭全部钉图 · N 张」带「撤销」（6 秒，指针停在上面不走表），放回来的是原来那几扇窗口，位置、大小、透明度、
  认出来的字、谁压着谁都在。图只多留到提示收起，峰值不涨。单独关一张（双击、Esc、×）照旧不带撤销。
- 一张都没有：岛上「屏幕上没有钉图」；刚关掉、还能撤销时再按一下，给的还是带「撤销」的那条。藏着时按关闭：照样关，撤销后露出来。
- 设置里搜「取消钉图」「取消所有钉图」「关闭钉图」「一键关闭钉图」直接落到快捷键页那一行（`SettingsItem.hotkeysPinsClose`）。

### 钉图能去掉边框和阴影（2026-12-29，issue #126，0.12.1，分支 `claude/issue-126-pin-nudge-script-6f9546`）

用户想要「仅保留截图内容本身」：钉图固定有圆角、描边和系统阴影，拿来对照界面时碍事。

- 钉图右键菜单「隐藏边框和阴影」/「显示边框和阴影」，合成一项（分开两个开关没人要，要拆再拆）。**默认照旧有框**。
- 管所有钉图、记住（`Prefs.pinHidesFrame`，跟着导出和同步）：一起摆着对照的几张一张有框一张没框反而怪。同类产品也都是一个全局开关。
- 设置里不放：用到的地方就在钉图上，右键即到。
- 指针停在上面时描一圈中灰细边；带阴影的窗口截图没有这一项。做法和红线在 mac-overlay-panel §9「外观」。

### 用图代替说明文字（2026-12-30，0.12.1，分支 `claude/ui-over-text`）

用户：「整体项目优化。用UI交互代替文字性描述」。只动设置窗（各面板的说明 12-22 减法那次刚按用户的意思恢复原样，不碰），守「设置里不做演示」：
图都是静态的，不循环、不跟指针。

- **选位置就在图上选**（`Settings/PlaceMap.swift`）：`EdgeMap` 画一块触控板 / 屏幕，四边各挨着一个系统弹出菜单，设了的边亮起来、画上做什么和哪头是加
  （触控板手势「边缘滑动」、平滑滚动「屏幕边上的滚轮」）；`CornerMap` 四个角点得到（启动台「屏幕角」再点一下关掉；触控板手势「角落」原来八行，现在
  点一个角、下面只列它的两行，打开页面先停在设了东西的角，设了的角淡淡亮着）。菜单、按钮都有读屏的名字和提示，图本身对读屏藏起来。
- **七行开关 / 选单换成缩略图**（`Settings/ChoiceThumbnails.swift`、`MenuBarTidyThumbnails.swift` 的 `MenuBarClickThumbnail`）：叫出晾衣绳、悬停时识别、
  框选时保持屏幕原色、只冻结鼠标所在的屏幕、选中时原地展开预览、列表里直接显示图片、点小箭头。标题、锚点、偏好键、读写都没变。
- **复述图的那句去掉**：`ThumbnailRow.caption` 改成可选，图上看不出来的才写（「按 C 拷贝放大镜下的色值」「松手处就是 ✓」）。连同上面两条少了 75 条文字。
- **写到路径的说明给按钮**（`Settings/SettingsPaths.swift`）：从本地化好的字里认「设置 › …」「系统设置 › …」，ⓘ 的弹出框和四处橙字下面各排一行按钮
  （`PathButtons`），没添加的插件去它在插件页的那一行。写说明照常写路径，不用登记；认不出来的 `SettingsPathsTests.everyPathInCatalogResolves` 会红
  （中英各跑一遍）。同步里功能关着的那行，路径换成「去打开」「去添加」按钮。

没做、要先问用户的：插件介绍页的文字换成图（12-22 做过静态图、同日撤回）。

### 增量翻译（2026-12-28，0.12.1，分支 `translate-extras-wip`；2026-12-30 改成整篇重翻）

- 来由：同一条用户反馈。读长文时一段段划，新的接在后面，不用每次从头划。Windows 先做，用户拍板的规则在 `windows/PLAN-v60.md` §1，mac 照着做一样的；
  做法在 mac-translate §5.2b。
- **2026-12-30 用户改定**：接上新的一段以后，每个服务把接长了的**整篇**重新翻一遍（「外文被增量添加之后，翻译引擎再重新翻译一次，从而达到完整理解
  上下文的效果」）。原来是只翻新加的那段、译文接在后面，省额度，但那一段看不到上文。按段记账的那一套删掉了，接长原文以后走平常的 `start()`，每张卡只多记
  一个上一次的译文。代价：接得越长，每接一段用的额度越多。
- 界面：浮窗原文那一排「清空」右边一颗 `text.append`，亮着是强调色；不进设置、不记住（重启后关着，特意关掉浮窗也关）。
- mac 自己定的：输入翻译的快捷键再打开时，接过几段的原文不全选、光标放到最后（全选的话一打字就全换掉了）；亮着时截图翻译不走「盖回原图」，也接进浮窗；
  读屏只读译文的最后一段；没翻成的卡朗读、拷贝的是上一次的译文；整篇译成的语言变了（先划外文、后面中文多了）时历史另记一条。
- **管不到的**：整篇超过服务的单次输出上限时，`LongText` 照旧切开分别翻，块和块之间看不到前后文（内置的免费智谱切得最碎）。要改得 mac 和 Windows 一起改。
- 不做：记住开关、单独的快捷键。

### 附加请求参数（2026-12-28，0.12.1，分支 `translate-extras-wip`）

- 来由：用户反馈「增加增量翻译功能和增加 llm api 的附加请求参数」。Windows 先做（`windows/PLAN-v60.md`，规则以它为准），用户定 mac 照着做一样的，推翻
  2026-12-10「不加自定义请求参数」。规则和做法在 mac-translate §3，这里只记两端的约定。
- **两端共用**：键名 `extraBody`，值是 JSON 原文的字符串；导出文件带上、不升 `currentFormat`，两边互相读得到，读到写错的当没写。
- **不进同步，这一版起就别单边加**：`SyncRecords.decodeExact` 见到不认识的字段会让整类停下。以后要同步，mac 和 Windows 同一版一起加、键名还是 `extraBody`；在那之前
  收到带着它的记录当成更新版本写的。
- mac 自己定的：输入框用现成的 `SourceTextView`（等宽、弯引号等自动替换本来就关着）；红字停 0.6 秒或离开输入框才出，边打边红太吵；写了思考参数的请求等 180 秒
  （有的服务想的时候一个字都不发）；设置里搜「温度」「max_tokens」「extra body」这些找得到。

### 框选：点一下边再按方向键（2026-12-29，issue #126，0.12.1，分支 `claude/issue-126-pin-nudge-script-6f9546`）

用户想要「选区键盘微调」：点中边框后按键 1 像素地推那条边。方向键挪选区、⌘ / ⌥ + 方向键推 / 收一条边早就有，缺的是「点中哪条就只动哪条」。

- 点一下边或角（位移不到 3 点）= 记住它（`SelectionView.activeHandle`），画成悬停时的样子一直留着，方向键只动它（`RegionSelector.nudged`）。
  拖开了的不算：拖完接着按方向键挪整个选区的老习惯不变。和选中标注互斥；Esc 先取消它。
- 动选区的步长改成**冻结帧的 1 个像素**（⇧ 10 个），和尺寸胶囊上的数一个单位；原来是 1 点，视网膜屏上一下差 2。挪标注照旧按点。
- **不加 WASD**：S 是长截图、D 是上次区域，这些单键还能改；截图时手本来就在鼠标上，方向键够用。
- 录屏框选同一个视图，一起有；截图翻译、识字（松手就出结果）没有调整这一步。

### 截图四件：长图识字、贴进 App、历史撤销、虚线（2026-12-30，0.12.1，分支 `claude/shot-seven-next`）

起因：拿一个开源的截图工具逐项对了一遍（只借想法），用户「按照你的建议开始」。录屏时能画工作量大，放在下面「截图后续九件」里。

- **长图识字切段**：本机量的（27.3，1400 宽、26 像素的字）整张给系统，3000 高认出 59 / 66 行、6000 高 22 / 134、8500 起一行都没有；切成 1280 一段、叠 96 全认得出，8500 高约 2–3 秒。拷贝图中文字、截图翻译、自动打码、剪贴板和截图历史的后台识字都走这一条。顺带：普通整屏（2880 × 1800、小字）有时一行都认不出，切两半再认能救回大半。宽图左右不切（会把一行字切断）。规矩在 mac-clipboard §1。
- **贴进 App**（V）：第一次先选、选过就记住，钮换成它的图标。**没加设置和「允许哪些 App」的名单**：点的那一下就是允许，菜单里自己找得到。红线在 mac-overlay-panel §8。只等到窗口接得了键盘，不查光标在不在输入框里；有人反馈贴不进去再加。长截图、标注遮罩、截图历史里没有这颗。
- **历史删除能撤销**：同剪贴板、便签那样不问直接删，岛上带「撤销」，5 分钟内有效；晾衣绳的「从历史里删掉」同样。只留在这次运行里，退出就真删。
- **虚线**：矩形、椭圆、箭头、直线。只有一种，点线没人要。
- 工具栏宽了 44，约 825 pt。

### 截图后续九件（2026-12-30，0.12.1，分支 `claude/shot-seven-next`，接「截图四件」）

用户「还有哪些没做的呢」→ 列了清单 →「逐个开始直至全部完成」。

- **钉图上标注**（A、右键「标注…」）：不在钉图上另做一套画布，打开现成的标注遮罩（长图、截图历史改标注的那个），「完成」和出图都把标好的换到钉图上（`PinPanel.show`）；原图和标注留在 `PinPanel.original` / `annotations`，再按 A 接着改。关掉钉图就没了，不进历史。
- **剪掉首尾**：录屏卡悬停右下角直接有「修剪…」，原来只在右键里。
- **荧光笔贴字行**（`Screenshot/TextRow.swift`）：看像素、不识字——鼠标附近一条（左右 110、上下 44 点）里最多的亮度当底色，差得多的算墨，按行连成段，取离鼠标最近的一段；整列都是墨的（卡片边、分栏线）不算。每动一下鼠标问一次，光标就是那一笔的高。横着拖贴住这行，竖着拖、按 ⌥、认不出（照片、花底）照旧随手画。
- **细样式**（`Screenshot/StylePanel.swift`）：托盘多一颗「更多样式」，开出来是一个 HUD 菜单（开关、Esc、点别处收起都是现成的），五条滑杆：色相、饱和度、亮度、不透明度、粗细。`Style` 加三个可选键 `width`、`opacity`、`dotted`，旧历史照样读。拖着只改样子，松手才记一步撤销。聚光灯的椭圆用原来空着的 `option`。没做：颜色收藏夹、手打色值（遮罩里再开输入框要抢键盘，吸管够用）。
- **几扇窗口一起截**（`Screenshot/SelectionView+WindowGroup.swift`）：待选时按住 ⌘ 单击窗口选上 / 去掉（一律整扇，不认元素），松开 ⌘ 合成一块选区，之后标注、出图和平常一样。出图时每扇各单独截一张，按冻结时的前后次序拼（`WindowShot.compose(_:group:shadowed:)`），空隙透明；没选的窗口挡住的地方换成单独截的，截不到的那扇用冻结帧。标注不按窗口裁，能跨过空隙。挪过选区就是普通矩形。只在一块屏里选。
- **截图文件名规则**（`Screenshot/ShotFileName.swift`，设置 › 截图 › 高级）：一句带花括号的规则（{日期} {时间} {App} 和拆开的年月日时分秒），空的 = 原来的名字；中英两种写法都认（会同步到别的电脑）。每一种出图文件都走 `ShotFileName.name`，录屏、录音不跟。`/ \ : | ? * " < >` 换成「-」，不以「.」开头，最多 200 字节，重名照旧加「 2」。没做：`/` 分子文件夹、窗口标题（会把隐私写进文件名）。
- **对照原图改字、表格还原**（`Screenshot/TextProofWindow.swift` + `TextProofView.swift`、`OCRTable.swift`）：一扇普通窗口，左边原图（捏合 / ⌘ 滚动放大，光标所在那一行标出来，点图上一行跳到对着的字），右边能改的字；「按段接好 / 照原图分行 / 表格」三种排版，各自改过的都留着，在「照原图分行」里改的字换成按段接好时跟着走；加减过行就不标了（对不上，不乱标）。⌘↩ 拷贝全部；改过没拷就关窗口的记进剪贴板历史。入口：识字旁 ▾「对照原图改字…」，识字拷贝完岛上「对照着改」。表格在 26 起用系统的 `RecognizeDocumentsRequest`（合并过的格子按它说的第几行第几列摆），15 上、它没认出来时按行框的位置排（`OCRTable.rows`，一格里折成两行的会分成两行）；拷贝时纯文字用 Tab 隔开、另带一份 HTML，粘进表格软件是真的表格，也能拷成 Markdown。
- **录屏时在画面上画**（`Screenshot/RecordPen.swift`）：录制 HUD 上一颗画笔，点一下展开画笔 / 箭头 / 矩形三颗，在被录区域里拖就画，⇧ 画正、画直，松手 2.5 秒后自己淡掉，画的都录进视频；颜色、粗细用截图里那个工具上次的样式。画的时候下面的 App 点不到、滚不动（打字照旧），再点一下亮着的、按 Esc、暂停、停止都是不画了。窗口第一次点才建、之后留到录完（窗口号不变，过滤器只换一次；第一笔最快约零点几秒后才进画面）。没做：换光标（要私有接口）、全局快捷键、在 HUD 上选颜色。
- **动作改名**：「钉住剪贴板内容」→「钉住剪贴板里的图或文字」（自己起的名字，编号不变，设过的快捷键照旧）。

### 截图里的字四处小改（2026-12-30，0.12.1，分支 `claude/shot-text-four`）

用户让看开源的截图翻译工具 Seven（github.com/crismakes/Seven，MIT）有什么值得借鉴的，对照后先做这四处；只借想法，代码自己写。

- **一键打码认密钥**（`Screenshot/Redaction.swift`）：固定开头的、Bearer 后面的、「API Key:」这类标签后面的，加上要看上下行的三种
  （折到下一行的、标签和值分成左右两块的、私钥块）。「密码：xxx」不认：没有格式可认，盖错盖漏都说不清。
- **识字保留代码的换行和缩进**（`OCR.codeText`）：不管「接起来」开没开。没做成开关：代码接成一行没人要。
- **截图翻译盖回时不翻网址、邮箱、@账号**（`Translate/KeptText.swift`）：先照常翻，译文里少了、被改了才拆开重翻，不塞占位符。
  浮窗那条路没动：那里是一整段普通翻译，服务本来就会留着网址，用户也能自己改原文。
- **认网页元素时遮罩 99.9% 不透明**（`SelectionOverlay`）：完全不透明的窗口盖住时，底下的窗口 `occlusionState` 是看不见；0.999 就还看得见
  （27.3 小窗口实测两遍）。只在「悬停时识别」选「连网页里的也认」时这样。真浏览器里有没有变好待手测，通过后补更新日志。
- 规矩在 mac-overlay-panel §8、mac-translate §5；手测 HANDTEST「截图里的字四处小改」。

### 操作细节十一条（2026-12-30，0.12.1，分支 `claude/shot-text-four`）

用户「还有一些交互的细节呀，操作的细节，希望你也能多找一下参考一下」，列了 11 条，「接着做这 11 条」。

- **截图、录制**：另存为取消后岛上给「拷贝」「继续标注」（原来图直接没了）；放大镜拖选时让开选区；钉图方向键挪 1 点、⇧ 10 点；GIF 最后 10 秒计时变橙、
  写上限；滚轮连着改粗细算一步撤销；录屏和截图各记各的上次区域（`Prefs.recordingLastRegion`，不注册默认值，没录过时用截图的）。
- **没选中就划词**：⌘C 发出约 0.1 秒没动静时读菜单里「拷贝」灰没灰，灰的约 0.15 秒就停（原来约 0.5 秒）。
  - 先看菜单再决定发不发 ⌘C 不行：自己的小程序上实测，没走过 ⌘C 时读到的是旧的，`AXPress` 也不刷新。所以**前台 App 那一声「咚」还在**：
    它是 App 收到做不了的 ⌘C 时自己响的。
  - 「拷贝」一直亮着的 App（多数 Electron）照旧等满。
- **不把整行、文件名当选中的字**：访达看剪贴板里有没有文件网址，VS Code 一家看它自己写的 `isFromEmptySelection`。JetBrains 系没有说明，认不出来。
- **替换原文**（静默替换和浮窗按钮共用 `pasteBack`）：粘之前选中的字变了就只复制；粘完 0.8 秒内原文还原样选着，就说这里粘不进去。
  辅助功能读不到的 App 没法核对，照旧直接粘、当作成了。
- **系统翻译**：「没下载」连着 6 次（约 1.5 秒）才报；真没下载时提示因此晚 1.5 秒。没在真机上复现过误报，依据是同类 App 的记录。
- **⌘Z 恢复**：回来的条目都被筛选挡住时底栏说一声。
- 手测 HANDTEST「操作细节十一条」。

### 截图翻译盖回原图三处（2026-12-30，0.12.1，分支 `claude/shot-text-four`）

用户问「截图翻译对标 Seven，他们有什么优势」，列了差距后「先做这三项」。

- **打码的地方不识别、不发出去**（原来的漏洞：打码是浮在图上的标注，就地翻截的是没打码的冻结帧，底下的字照样发给翻译服务、记进剪贴板历史）：
  识字用的那张先把打码（和不透明的矩形、椭圆）盖住的地方涂成周围的底色（`ScreenshotOverlay.masked`），不拿模糊过的图去认。译文不往里排，
  跨着打码的段留原文、译文进卡片；贴回去用没涂过的图，撤掉打码还是原来的字。
- **翻好几段先贴几段**（`Translate/OverlayPreview.swift`）：流式的服务出完一行贴一行，别的一批一批贴；一次只贴一遍，最后照旧用全部译文整个重排，
  结果和以前一样。哔哩哔哩五段实测第一段 1.3 秒、全部 3.5 秒。已经有译文时再翻不先换成半截的；一段都没翻成换回原文。钉图那条（`overlayInPlace`）一次钉好，不贴半截。
- **一段没翻成不连累整张图**（`AppDelegate.toleratingFailures`）：没成的留原文，顶上说几段、点「翻译」再试一次（整个重翻，没做只补那几段的）。
  一个都没成、连着 3 批没成就不往下试。有没翻成的时，翻译历史只记翻成了的那几段。
- 每次记一行日志：识字、第一次贴上、翻完、贴完各多少毫秒，几段没翻成、放不下。
- 手测 HANDTEST「截图翻译盖回原图三处」。

### 截图翻译盖回原图再五处（2026-12-30，0.12.1，分支 `claude/shot-text-four`）

用户「剩下的也全部优化掉吧」（对标 Seven 列的差距里剩下的）。

- **当场换语言和服务**：「翻译」旁的 ▾（选着「盖回原图」时）和译文卡片上的地球钮，两项「译成：…」「服务：…」，点开是下一级 HUD 菜单（语言先列第一、第二和常用的，
  别的在「更多…」）。语言只管这一次截图（`SelectionSession.translateTarget`，起始值跟翻译浮窗顶上固定的，不改浮窗的）；服务记住
  （`Prefs.translateOverlayService`，不注册默认值；选的排最前，它没翻成照旧按列表试别的，停用了、删了当没选过）。选区和打码都没变就用上次认出来的字，
  不再识一遍、不再记一次历史（`Outcome.recognized` → `Shot.recognized`）。卡片标题写哪家翻的。
- **点一段看原文**：点图上翻好的一段，图上描出它，卡片换成这一段的原文和译文（都全文、能选中，「拷贝译文」拷这段）；又点它、Esc 回到平常的卡片。
  按住拖照旧是挪选区，所以选字在卡片里选，不在图上直接拖选。
- **挪了选区停下就重翻**：停下 0.4 秒（`SelectionView.retranslateSoon`）；手还按着、在画、在打字、开着菜单时接着等。另框一个新的不翻（⌥S 框完自己会翻）；
  自动重翻的只认出一个词时不去浮窗（不然截图页自己没了）。
- **代码不翻**（`ScreenshotOverlay.markSourceCode`）：整张图至少 3 行像代码时，过半的行是代码的段留原文；「$ 命令」一行就算；注释、正文照翻。
  全是代码、网址、本来就是目标语言的，说「没有要翻译的文字」（原来说成「合成失败」）。
- **小字放大再认一遍**（`OCR.readsBetterEnlarged`，识字、截图翻译、一键打码共用）：长边 1400 像素以内、一半以上的行是 12 像素以下的西文或 8 像素以下的中日韩文、
  或者一行都没认出来，放大一倍再认，用后一份。实测 11 像素英文 65% → 100%，汉字 9–11 像素反而差两三个百分点所以不放大；英文多花 0.1–0.4 秒。
  等于只管 1 倍的外接屏，Retina 屏的字都比这大。
- 手测 HANDTEST「截图翻译盖回原图再五处」。

### 截图翻译：放不下的再缩一轮（2026-12-30，0.12.1，分支 `claude/shot-seven-next`）

用户拿中文列表译成英文的截图问「有些不会翻译，这也是预期的吗」：日志里 8 段全翻成了，4 段「放不下」留了原文——几乎占满一行的中文译成英文长出不少，
上下两条又挨得近，折不了行。看过 Seven 怎么做之后，用户「按这个改」。

- **做法**：平常的排法一个不变；放不下的段排到队尾再来一轮（`ScreenshotOverlay.layout` 的 `squeezes`、`squeezedPlacement`）：两行排紧（上下按字实际画出来的
  高度算，行间只留 0.14 倍字号）、最小缩到 10 pt，上下最多用到和邻段正中间；右边、上下有图标时只用原文那块。容器里的段（`containerSpan`）同样多这一轮。
  再放不下才留原文、进卡片。改的是 2026-11-08 拍板 A1 里「最多缩到四分之三」这一半，「不小于 10 pt」没动。
- **顺带修的**：「这块空不空」原来只看整块的占比（不是底色的不到 3%）和竖边框，大块空白里的一个小图标占不到 3%，译文会盖上去（单测抓到）；
  现在另按 8 pt 的小格看，两轮都用（`isBlank` 的 `tile`）。
- **Seven 的规则**（只读源码，没编没跑）：每段自己从行高的 0.92 倍二分往下缩，下限是 8 个图像像素（Retina 上约 4 pt），折行按字形高度挨着排、行间 0.14 倍字号，
  只借右边和下面的纯色空白；还放不下留原文，点一下弹原文和译文。学了「挨着排」和「先缩再放弃」，没学 4 pt。
- **数**（用户那张截图，译文是自拟的）：原来放不下 3 段，现在 0 段；再缩的三段是 12.7–15 pt，没缩过的约 17.7 pt。
- **代价**：同一个列表里字有大有小（原来也有：能放下的按原字号，放不下的各缩各的）。要统一得整组一起缩，嫌乱时再做。
- 手测 HANDTEST「截图翻译：放不下的再缩一轮」。

### 长截图接不上与五处小改（2026-12-30，0.12.1，分支 `claude/shot-text-four`）

用户「都做，先修长截图」（自查日志列出来的六件）。

- **长截图一直对不上、长图发虚**：12-30 的日志里六次长截图有五次大片「对不上」（最多 812 帧）。根因不在拼接：2x 屏上选区的边能停在半点上，
  ScreenCaptureKit 的 `sourceRect` 有一边不在整点，系统就把整块画面重新缩放一遍——本机 27.3 拿整屏原图比，四边都是整点时约 180 个像素不同
  （画面自己在动），任何一边在半点上时三分之一的像素变样。每行都和上一帧差一点，逐行哈希几乎全废，容差那步认出了对的位移、又被 12-21 加的
  逐像素复核（`ScrollOverlap.conflicts`）挡下。改 `RegionSelector.captureRect`：往外扩到整点，最多多一个像素；录屏共用它，半点选区录出来
  的发虚一起好了。拼接的判据一个没动。
- **系统翻译没下载语言**：错误卡的按钮直接打开系统设置的「语言与地区」（原来先到 Kitty 的设置，那里也只有同一颗按钮）；设置里那一行写
  「没下载翻译语言」（`AppleLanguages`：第一、第二语言之间翻不翻得了，打开设置、换语言、回到前台时问）。
- **有道词典没有这个词**：不算出错（`TranslateError.Kind.notFound`），一行灰字、不给「重试」。
- **没装的 App 写名字**：不记录列表里默认的几个密码管理器没装时写名字、行尾「没安装」，原来是 bundle ID。
- **划词翻译并替换**：和划词翻译共用 `yieldKeyForSelection`（原来抄了一份、漏了关启动台）。
- **Dvorak**：合成的 ⌘C、⌘V 按当前布局找键（`HotKey.keyCode(typing:command:)`，原来固定美式的位置，纯 Dvorak 上 ⌘V 成了 ⌘K）；
  粘贴队列和访达 ⌘X / ⌘V 的事件拦截按打出来的字认（`CGEvent.typedKeyCode`）。
- 手测 HANDTEST「长截图接不上与五处小改」。

### 截图翻译默认盖回原图、去掉开关（2026-12-30，0.12.1，分支 `claude/shot-text-four`）

用户「截图翻译的盖在原图可以默认开启了，这个开关我认为也没有必要了」。改了 12-16 拍板 1「只对新装默认开、注册的默认值不动」：
这几批做完（打码、边翻边贴、换语言和服务、点一段看原文）以后，盖回原图该是所有人的默认。

- `Prefs.translateScreenshotOverlay` 注册的默认值改成 true，`seedNewInstall` 不再单独写它。**升级上来没拨过的也跟着变**；旧导出文件里
  没有这一项的，导入后同样是盖回原图。
- 开关按删设置项的规矩退役（`SettingsItem.retired`）：没改过的人看不到、搜不到；存过「在浮窗里看」（false）的照旧走浮窗，那一行还在、能改回来。
- 一起删的：浮窗「⋯」里的勾、浮窗上的「盖回原图」按钮和岛上的「以后都这样」（两样都是为了让人发现这个开关）、翻译 ▾ 里的二选一、
  设置里的两张缩略图、「新」标记 `screenshot-overlay`。
- 要在浮窗里看：译文卡片、翻译 ▾ 里的「在浮窗里看」，只管这一次；只认出一个词 / 词组、「增量翻译」亮着时照旧自己走浮窗。
- #74 用户的说法（盖回原图、原图翻译、覆盖、原位）搜到的是 设置 › 快捷键「截图时：出图和操作」。
- 手测 HANDTEST 同名一节。

### 多余的开关和确认六条（2026-12-30，0.12.1，分支 `claude/shot-text-four`）

用户「系统中还有挺多这种多余的交互，你可以帮我检查并找出一下」，列了清单，「6 条都做」。

1. **识字默认在图上选字**：`screenshotPicksText` 默认改成 true、设置那一行退役；存过「拷贝全部文字」的不变。▾ 不再是记住的二选一，
   里面是只管这一次的另一种方式和「对照原图改字…」。没选字时 ⌘C / ↩ 照旧拷全部。选区里又有字又有二维码时，图上选字不读码：
   要码的内容点 ▾「拷贝全部文字」或按 ⌥O；只有码、没有字的照旧直接拷码。
2. **「呼出面板时挤压弹开」退役**（默认关着）。
3. **「叫出晾衣绳前停多久」退役**（固定 0.3 秒；12-22 说再等一版，0.12.0 发出后没有新的反馈）。
4. **便签边缘「一直展开」「不显示药丸」合成一行「平时显示」**：药丸 / 一直展开 / 不显示。存的还是原来两个键（同步、导出、旧版本照认），
   两个都开着算一直展开。
5. **启动台「恢复默认排列」「从系统启动台导入」不先问**：岛上和「撤销上一次导入或恢复默认」能换回来。去掉确认以后连点两次导入会把撤销点
   换成导进来的样子，所以加了「已经一样就什么都不换」（恢复默认原来就有）。
6. **触控板手势的边缘触感跟「触控板触感」总开关**：总开关关着时每条边都不震，「高级…」里那一组变灰、写明原因、给去总开关的按钮。

- 没做、也没人要的：睡眠关蓝牙「醒来时重新打开」、「钉图上的字可以直接选」、设置里三处删除改成能撤销。
- 退役的规矩同 12-22「界面做减法」D1：没改过的人看不到，改过的人还能改回来。手测 HANDTEST 同名一节。

### 更新完没有自己打开（2026-12-31，0.12.1，分支 `update-relaunch-wip`）

用户反馈应用内更新装好后偶尔不重新打开。用户这台 12-25 到 12-30 点「更新」11 次，12-25 11:03:38 那次没起来。

- **原因（系统日志证实）**：重开是一个 sh 等旧进程没了就 `open` 一次。旧进程没了到 LaunchServices 把它注销之间隔着 10–210 毫秒；那次 `open` 和 launchd 报告退出在同一毫秒，注销晚了 90 毫秒，系统以为它还开着，给它发「重新打开」事件，得到 -609（`connectionInvalid`），就此结束。原来不看退出码、不再试、不留记录。
- **改法**：`Updater.relaunchScript` 看 `open` 的退出码，没成隔 0.5 秒再试、最多 20 次，成了就停；不带 `-n`，已经开着时 `open` 只是叫它一声，不会开出两个。换语言后的「现在重新打开」、岛上的「重新打开本 App」走同一个函数，一起好了。换包到 `open` 之间不用另等什么：包换好、核过才走到这里，那次失败也不是包没登记完。
- **留痕**：脚本把等到旧进程退出的时刻、每次 `open` 的退出码记在缓存目录的 `relaunch`，新开的 App 读完就删，在 `update` 频道写一行「重开成了：…」或「上次重开没成：…」（`Updater.Relaunch`：`neverExited` 没等到旧进程退出、`openFailed` 每次都报错、`neverStarted` open 说打开了却没起来、`interrupted` 试到一半断了）；只取退出码和错误代码。另补三行日志：退出时装好了不重开、换好了但退出被取消、发现更早打开的实例自己退出。
- **量过**（临时目录里的假 App，杀掉后由脚本重开，等旧进程的间隔调密好多撞几次，27.3）：旧脚本 101 轮有 20 轮没起来；新脚本 202 轮，14 轮第一次没成、再试就成了，1 轮没起来（就是下面「没做」那种，假 App 第一次运行），没有一次开出两个。旧脚本的 20 轮里有 3 轮也是第一次运行。探针和那几次的系统日志在 `macos/build/research/update-relaunch-2026-12-31/`（不进仓库）。
- **没做**：`open` 返回 0 却没起来时不再试（只记日志）——量的时候只在假 App 第一次运行、系统还在扫描它就被杀掉时出现过，正常跑着的没有。15、26 上没量过。
- 只在「从带这个改动的版本往后更新」时生效：重开是旧版本的代码做的。

### 玻璃调透两处（2026-12-31，0.12.1，分支 `claude/glass-hud`）

有用户建议整个 App 全面液态玻璃。给用户的结论是不全面换（内容层、面板里的卡片照系统的用法不上玻璃，面板垫的底已经贴着看得清的
下限），只挑三处；用户「先做第 1 和第 3 处」。

1. **截图那几条窄栏的底调浅**：工具栏两段、样式托盘、尺寸胶囊、录制条在玻璃里垫的底从 0.82 降到 0.70（`Style.HUD.barFill`），
   看得出是玻璃。它们挨着、或在同一个位置互换，所以一起改。样式托盘没选中的分段字从 0.60 提到 0.80，对比度和原来持平。
   「降低透明度」「增强对比度」开着时不调浅。字多的（HUD 菜单、译文卡片、长截图面板、录制 HUD、字幕）照旧 0.82。
2. **便签多选时底下那一条换成液态玻璃**（`NotesBatchSurface`），垫 `Style.panelUnderlay`；15 上照旧。

- 屏上实测（窗口抓图，「透明」压纯白页面，主文字 0.95 / 次文字 0.60）：0.82 → 8.6 / 4.5，0.75 → 7.1 / 3.9，0.70 → 6.2 / 3.6，
  0.65 → 5.6 / 3.3。「着色」下 0.70 是 9.2 / 4.8。
- 便签那一条实测：底在墙上浅色 0.93 / 深色 0.24（「透明」），改前是 0.89 / 0.28，字不比原来难认，便签的颜色透得出来。SwiftUI 的
  玻璃自己不带投影（条外一个像素就是底色），白条浮在白底上只剩一圈细线，所以另垫一层投影、条身下面挖空。
- 第 2 处（截图的几个浮动控件并进同一个玻璃容器）**暂不做**（用户同日定）：原来想做是怕相邻的玻璃颜色不一致，实测工具栏、样式托盘、
  尺寸胶囊同一场景里最多差 0.01（4 种场景、两档玻璃），看不出来；要动挂载层级和前后遮挡，菜单、译文卡片还可能和别的玻璃融成一块。
  看出几条栏颜色不一样、或者工具栏掉帧时再考虑。没量过：彩色壁纸、下拉菜单、译文卡片、省多少渲染。
- 探针和截图在 `macos/build/research/glass-hud-2026-12-31/`（不进仓库）。手测 HANDTEST 同名一节。

### 工具栏小箭头的悬停底（2026-12-31，0.12.1，分支 `claude/glass-hud`）

用户截图：工具栏「翻译」旁 ▾ 的悬停底是竖着的橄榄形，「期望能优化，然后再检查应用其他 icon 也存在相同情况」。

- **原因**：栏按钮（`BarButton`）的悬停底圆角写死 12，不看钮多大；▾ 只有 14 宽，圆角比半宽（7）还大，系统画出来两头是尖的。
- **改法**：本体和它的 ▾ 装进一个 44 × 32 的容器、圆角由容器裁（`BarButton.join`）：悬停底一整块，指着的那半亮、另一半淡一档，按下
  一起缩。截图工具栏的识字、翻译、贴进 App、存储，长截图面板的存储，一共五处。先试过只圆 ▾ 右边两个角：图层画一个角最多用半宽，
  屏上看右上、右下各缺一小块。
- **全 App 查了一遍**（所有画悬停底的地方）：同一个写死的 12 还影响三处，一起改了——译文卡片上 24 点的小钮（画成了圆，改成和
  别处小图标钮一样的 6）、钉图的四个圆钮（悬停底比钮的半径大 1，改成同心）、改快捷键时 ▾ 上等新键的那块粉底。
  面板、设置、便签里的（SwiftUI）都按大小给的圆角，没有这个问题。
- 单测 `ShotChromeTests` 的 `barButtonHoverCornersFit`、`caretSharesHoverWithItsButton`；改前改后的屏上实拍是探针目录里的 `hover.png`。
  手测 HANDTEST「玻璃调透两处」第 5–6 条。

### 钉图缩放改成滑条（2026-12-31，0.12.1，分支 `claude/shot-seven-next`）

用户发来透明度滑块的截图，问放大缩小要不要和它一致、做成进度条形式；看过建议后「改成滑条」。

- **做法**：悬停圆钮从四颗变三颗（缩放 `plus.magnifyingglass`、透明度、关闭），点缩放弹出 `− ━●━ + 100%`。和透明度共用一个 `PinSlider`（菜单里的一行）：
  刻度是倍数的对数（10%–500%，小倍数那头也好拖），两头 − / + 留着原来「点一下一档、能连点」的用法，点百分比回原始大小。
- **锚点是钉图右上角**：圆钮和弹出的那一行在屏上不动，钉图往左下变。滑条上已经有百分比，中央那块不再出。
- 放得下全部圆钮的宽度从 118 点降到 90 点。滚轮、捏合、拖边拖角、⌘+ / ⌘-、右键菜单不变。
- **代价**：用按钮缩放要多点一下打开那一行。
- 同类项目查过（Snapzy、macshot、flameshot 的钉图缩放）：报的是捏合收不到、滚到最小后要多滚几下才动（倍数在界面夹住、存的没夹）、边画边改尺寸会闪；
  我们每次都从窗口现在的帧算、夹过再落，单测查了到头再点不动。
- 手测 HANDTEST「钉图缩放改成滑条」。


### 自己设快捷键（2026-12-24，分支 `pins-close-hotkey-wip`）

用户「还有一些其他的操作，可能用户也想设快捷键，但是现在我们没有给入口」「能不能把这个选择权交给用户……放得太开的话，好像又不太好」；调研后
给的推荐范围，用户「按推荐做」。

**一句话**：启动器里搜得到的固定东西都能就地设一个键；默认一个都不带，设过的才列出来。

- 调研（高星开源应用的实现和 issue / PR）：Vicinae 每条命令可设键、后来又在根搜索里加了就地设键（PR #1762）；ShareX 约 85 种动作，默认只带 5 个键；
  Rectangle、AltTab 的作者有意收着。踩过的坑：列表一长就乱（OBS #2133）、撞键不说和谁撞（PowerToys #44416）、目标没了还占着键又不能覆盖
  （Vicinae #2129）。Raycast 撞键可以「覆盖」，主热键除外。
- **就地设**：启动器里选中一项，⌘K 或右键「设置快捷键…」，列表换成那一行 + 录制框，一出来就开始录（`LauncherHotKeyPage`）。能设的
  （`LauncherModel.hotKeyTarget`）：App、命令、脚本、快捷指令、网页搜索和快捷链接、内置动作、状态屏的一个状态。有全局动作的
  （截图、翻译…）设的就是那个全局快捷键，别的存进原来「命令和别名」那段 JSON（`Prefs.launcherCommandHotKeys`），编号多四种前缀
  `app:` `web:` `action:` `shortcut:`（`LauncherHotKeyItem`，**发布后别改**）。旧版本读到不认识的前缀不注册、原样留着；导出、同步不用另外接。
- **按下**：App、快捷链接直接打开；网页搜索打开启动器、填好「关键词 空格」；内置动作、状态、快捷指令直接做。功能关着、东西不在了的不注册。
- **补的动作**：长截图、取色（`HotKeyAction.scrollScreenshot` / `pickColor`，追加在枚举末尾，默认不设键，主界面不列）。长截图和截图同一个框选，
  框完松手或单击选中就转过去；太矮的照旧提示、留在调整里。取色用系统的 `NSColorSampler`，不要屏幕录制授权。暂停记录剪贴板、忽略下一次复制、
  复制即译本来就搜得到，不另加动作。
- **快捷键页「自己加的」**（通用那一类最上面）：只列设过的，能改能清；东西不在了的橙字标出来。「全部恢复默认」不清它们。
- **撞键能换**（`HotKeyNote.reassign`）：说清和谁重复，给「改给这个」（录着时按 ↩ 也行）：清掉对方的、存成这一个的，设置里各处的录制框都有。
  启动器自己的键不给换：换走了就没有键能打开它。各 App 通用的编辑键照旧拒。
- **不做**：会消失的东西（一条剪贴板记录、一个文件、一扇窗口）、书签、面板和工具栏里的小按钮。

## 11½. Whisker 设计语言改造（2026-09-25 起）

已归档到 `docs/archive/PLAN-12.md` §11½（A–E 各阶段的内容、状态和 2026-09-26 的交接）。现状：A 基础与招牌时刻、B 界面重做、C 品牌、E 截图重设计都已完成（待手测）；D 深度只剩「macOS 26 玻璃 + `.icon`」——玻璃分支第 11 批已写好，等 26 测试机按 `HANDTEST.md`「macOS 26 手测」实测；`.icon` 2026-11-24 已进包（§10「美化与提速」第 6 批）。规范正文在 `.claude/skills/mac-whisker/rule.md`（核心）和各 `mac-whisker/<界面>.md`。

## 12. 进度与交接（2026-09-24，新会话从这里接着做）

> 2026-10-03 瘦身：原来的完成记录和整段的「下一步」「暂不发版」「发布」「接手须知」原样挪到 `docs/archive/PLAN-12.md`；**手测清单**（原「待用户手测」那一大段）原样挪到 `HANDTEST.md`，条目和编号不变——代码注释里的「PLAN §12 第 N 条」「§12「录屏 / 录音手测」N」「§12「macOS 26 手测」第 1 条」都去那里按小节名找。新的手测条目加在 `HANDTEST.md` 里。2026-11-01（第四轮体检 W1）起这些旧条目连同「发版冒烟清单」又原样挪进了 `docs/archive/HANDTEST-2026-10.md`（编号不变，上面这些引用和下文的「`HANDTEST.md`「X 手测」N」都去那里找）；`HANDTEST.md` 现在是「真机回归清单」+ 正在验收的那一轮。

> 2026-10-28（第三轮体检第 7 批）：2026-10-22 及更早的进度记录、做完的「已知的小毛病」、旧的「现状」「下一步」原样挪到 `docs/archive/PLAN-batches-2026-10.md` §12；AGENTS.md「项目概述」原来的长段原样挪到本节末尾「各族进度摘要（原 AGENTS 项目概述）」。

**2026-12-24：对标同类高星开源项目的全局排查**（用户要的；只查没改产品代码）：每一族对着同类项目的 issue、合并的修复 PR 和源码过了一遍，
发现、确认到哪一步、反驳之后的修法、要真机看的、要用户定的都在 `docs/oss-benchmark-2026-12-24/README.md`（各族细节在同目录）；
别人踩过、我们已经挡住的坑进了技能 `mac-oss-check`（`pitfalls.md`），以后加功能、修 bug 动手前后各查一遍。
12-25 在工作树 `kitty-tools-oss-benchmark`（分支 `claude/oss-benchmark`）修了第一批十条（那份 README §1 标「✓ 已修」的），待手测 HANDTEST「对标开源
项目第一批修的 10 条」1–16；没 push。当天并进 v0120，接着修了第二批三条（27.3 部分授权、切换器记窗口先后、微信 ⌘H），待手测 HANDTEST「第二批修的 3 条」1–12。
同日第三批：那份 README §2 剩下的 P2 修了 68 条（标「✓」的；另 7 条里 3 条别的会话修了、1 条归菜单栏收纳、1 条等真机、2 条要用户定），
借剪贴板再放回收到 `Paster` 一处、放长到 1 秒，触控板钉指针和鼠标键拖动的拦截平时关着，落下来的文件名合回去；待手测 HANDTEST「第三批修的」1–44。
下一步：先真机看外接盘右键（misc-B1）；README §4 的四件等用户定。

**2026-12-08：可发现性——已有的功能找得到**（#74 等 15 条 issue 要的是已经做了的功能；拍板页 2oueUG15JYV1ZL24Eg2nnC「全部按推荐」）：
工作树 `.claude/worktrees/discoverability-e09af7`（分支 `claude/discoverability-e09af7`，从本地 macos `834b2e99`），五个提交：设置搜索 + 截图翻译
挪出高级 `f0c40a27`、浮窗上的「盖回原图」`bbf72a35` + 评审修正 `6931460b`、启动器搜设置 `036e71c2`、规则和回复约定（第 4 批）；
FAQ 在 main 上的分支 `claude/faq-discoverability` `e6d3ac5e`（等下一版发了再推）。都没 push、没并、没写更新日志。做法和取舍在 §10「可发现性」，
待手测 HANDTEST「已有的功能找得到」1–18。H2 等产品方向页回复后并进 C1 的审计表。

**2026-12-03–04：转文字插件**（拍板页 7itoN6UcazacuMNuFNWify「全部按推荐」）：第一期 1–7 批在工作树 `kitty-tools-macos-transcribe`、分支 `transcribe-wip`
（从本地 macos a9220575），每批评审后一个提交，没 push、没并、没升版本；做法和取舍在 §10「转文字」，手测在 `HANDTEST.md`「转文字」（真机都还没走）。
第二期（第 8 批分说话人）等用户的会议录音验证阈值。

**2026-11-27–30：产品体检**（用户「从产品和用户的角度全面优化」「优先 macos」，补了「少写字、让布局自己说话」「视觉对齐、按视觉重心摆不对称图标」两条原则；
拍板页 https://claude.ai/artifact/TuBcxkCrQNbfhfQHnhYNDb 56 项，「全部按推荐」）：分支 `visual-align-wip`（工作树 `kitty-tools-macos-visual`，从 origin/macos
`80970f64`、后来变基到 `d71c4a6a`），八个提交：第 1 批上手与提示 `a200851e`、第 2 批新装默认值 `ed4e96ca`（这两批已并进 0.10.5 集成分支 `claude/v0105`）、
第 3 批启动器 `18347b49`、第 4 批剪贴板与翻译 `003b3778`、第 5 批截图与录制 `10921d2b`、第 6 批提醒与便签 `4322f41d`、第 7 批少写字与视觉对齐 `89a2c699`、
第 8 批抢先体验 / 闪退反馈 / 拷贝环境信息 `e772f475`；P4 README 第一句在 main 分支 `714f539f`。和拍板不一样的：B1「在文件里搜」放在网页兜底**后面**
（前面会变成默认选中、↩ 不再网页搜索）；D6 实测不用做（系统录屏时自己静音通知横幅，§10 有记录）；V6 不改（分组表单不认 `listRowSeparatorLeading`，
要做只能藏系统的线自己画；用户看过对比图后定不改）；P5 支持作者用户定不做；B6 右键菜单、V4 主界面间距交给 #60（`claude/issue-60-home-fe9df9`），C7「记下选中的字」
主界面先不摆（`Home.unlisted`）等 #60 并进来再定。都没 push、没升版本；用户看得见的变化逐批记在研究目录 `macos/build/research/product-checkup-2026-11-27/CHANGELOG-NOTES.md`，
第 3 批起进 0.10.5 之后那一版的更新日志。待手测：HANDTEST「产品体检手测（下一版；2026-11-27）」1–75；抢先体验要真发一个预发布才能走完（69–70，发之前问用户）。

**2026-11-24：0.10.3 集成**（用户「0.10.2 之后的代码都打包进来，版本号 0.10.3，打包给我测试，没问题就准备发布」）：分支 `claude/v0103`
（工作树 `.claude/worktrees/v0103`，从 origin/macos `616c7c72`），收了本地 macos 的 `07aed0ee`（插件侧栏改版，快进）、`polish-wip`（美化与提速五批 +
图标 A，合并提交；冲突只在 mac-whisker settings.md 和 HANDTEST）、`claude/eloquent-darwin-e7fad4` 和 `claude/frosty-kepler-6e4101`（两条偶发失败的
单测修稳，11-22 别的会话做的、没并过）。origin/macos 上 0.10.2 之后的：PR #42 识字缓存恢复、PR #43 #46 键位映射插件、启动台隐藏 App（issue #44）、
片段展开插件、PR #45 拷贝图中文字用实况文本、录制暂停（issue #48）。`MARKETING_VERSION` 升到 0.10.3，更新日志 0.10.3 共 15 条（中英）；`WhatsNew` 标两个新插件
（算一个）和「暂停 / 继续录制」。设置窗内存不回落那个会话（`claude/settings-memory`）还在做，没收。没 push、没 tag；测试包在工作树 `macos/build/`，
用户测完说「发布」再发。待手测：HANDTEST「启动台的隐藏 App 和常用一排」「片段展开」「拷贝图中文字」「录制暂停」「插件侧栏改版」「美化与提速手测」各节。

**2026-11-23–24：美化与提速**（外部反馈「UI 可以更美、有些卡」，用户「全部按推荐」）：分支 `polish-wip`（工作树 `kitty-tools-macos-polish`，
从 origin/macos `7c94b0f1`），提交 `0ae5c297`…`1fb770c1`，随 0.10.3 集成分支合进去（见上一条），没单独 push、没升版本、没写更新日志、没打包；做了什么、数字和没达到的目标见 §10「美化与提速」。
App 图标的 `.icon` 样稿用户选了 A（`build/research/polish-2026-11-23/icon/overview.png`），第 6 批 `1a801cfc` 已进包。待手测：HANDTEST「美化与提速手测」1–56。

**2026-11-20：0.10.2 开头**（用户「放到0.10.2里面去」）：分支 `claude/settings-feedback-120ed5`（工作树 `.claude/worktrees/settings-feedback-120ed5`，
从 origin/macos `41ef6134` = 0.10.1 + 发布记录）。0.10.1 装上后用户看设置窗口报的两处：`2f28573d` 平滑滚动「滚动」一组页脚的「恢复默认」、
`05424ea2` 刘海岛页的悬停预览钉在页头下面、正在播放 / 日程与月历 / 音量与亮度三个子页也有一块（mac-whisker settings.md「设置的三层结构」）。
`MARKETING_VERSION` 升到 0.10.2，更新日志 0.10.2 一条（中英两条，都是 ui）；这两处都不是新入口，`WhatsNew` 没挑。以后进 0.10.2 的改动更新日志加在同一条里。
没 push、没打 tag、没打测试包。全量 2540 过。待手测：HANDTEST「设置的两处反馈」1–5。

**2026-11-20：0.10.2 收齐**（用户「0.10.1 后面的所有功能都放在 0.10.2，然后打包给我测试准备发布 0.10.2」）：集成分支 `claude/v0102`
（工作树 `.claude/worktrees/v0102`，从 origin/macos `ffc5a397`；那上面已有 PR #39 识字预热、剪贴板图片行、截图圆角），合并提交收：
`claude/settings-feedback-120ed5`（上面那条，含升版本）、`claude/vibrant-tesla-52b5b5`（`Subprocess.lines` 退出前读完管道）、
`claude/clip-space-preview`（空格开关放大预览）、`claude/self-capture`（长截图拍得到自家普通窗口）、`claude/app-shortcuts-panel`
（App 快捷键面板改版三批）、`claude/secure-input-hotkeys`（安全输入的小锁和录键提醒，issue #27 第二轮）。11-16/17 那几个旧分支查过都已经以改过的样子进了
0.10.0；`claude/launcher-crash` 的测试提交是 0.10.0 之前的、没收。更新日志 0.10.2 共 12 条（`Subprocess` 那条看不出来，不写）；`WhatsNew` 挑了
「截图圆角」一个。arm64 + x86_64 测试包在工作树 `macos/build/`。没 push、没 tag；用户测完说「发布」再发。待手测：HANDTEST「空闲时释放识字模型」1–5、
「剪贴板图片行」1–8、「截图圆角」1–10、「设置的两处反馈」1–5、「剪贴板空格预览」1–10、「截图、录屏、长截图拍到 Kitty 自己的窗口」1–5、
「App 快捷键手测」37–45、「安全输入挡住快捷键」6–15。

**2026-11-20：0.10.2 已发布**（用户「测过了，发布」）：tag `macos-v0.10.2` = `a67e31c4`（latest），origin/macos 快进 `ffc5a397` → `a67e31c4`。
附 `Kitty.Tools_0.10.2_arm64.dmg/.zip`、`macos-update.json`、`_x86_64.dmg/.zip`，两条 curl 都 200，UpdaterTests 用这次的 zip 过。
arm64 包是发布前从同一个提交重打的（第一次打完 x86_64 的归档把 arm64 的 dSYM 顶掉了）；dSYM 在工作树 `macos/build/dsym-0.10.2-arm64` /
`-x86_64`（UUID 和包里的对得上），发布说明 `macos/build/release-notes-0.10.2.md`（感谢 #39 @DCDYSMRZ）。上面列的手测用户说测过了，没逐条打勾。

**2026-11-19：0.10.1 发布**（用户「测过了，发布」）：tag `macos-v0.10.1` = `b85f0e0b`，latest，origin/macos 快进 `ffe16444` → `b85f0e0b`。
发布前按用户「先并进来再发」又并了 #36（输入框不弹系统「填充验证码」）、#37（平滑滚动按修饰键缩放时停滑、钉图滚轮缩放幅度）、#32（跨设备同步来的
剪贴板不看临时标记）三个提交，更新日志补三条（共 34 条）、日期改成 11-19；这三处用户没在测试包里试过。全量 2539 过（第一遍
`NoteImageThumbnailTests.failedDecodesAreNotRetriedAndDoNotInvalidate` 在 Spotlight 占满 CPU 时超时，单独两遍、再跑全量都过）、
UpdaterTests 用这次的 zip 过。附 `Kitty.Tools_0.10.1_arm64.dmg/.zip`、`macos-update.json`、`_x86_64.dmg/.zip`，两条 curl 都 200。
dSYM 在集成工作树 `macos/build/dsym-0.10.1-arm64` / `-x86_64`；发布说明 `macos/build/release-notes-0.10.1.md`（照 0.10.0：从旧版升级、更新内容、
感谢 #31–#37、安装，中英）。issue #32–#37 还没回复、没关。

**2026-11-19：0.10.1 收齐**（用户「把0.10.0之后的所有功能整合，准备发布0.10.1」）：`claude/v0101-cc84e7` 收齐了下面那一段列的分支、
第五轮体检九批（最后 `dffe22a4`；第 7 批由体检会话先把集成分支合进去再交 `d5aa8dc2`，拆文件的冲突在那边解）和设置改版六批（最后 `c2f3bc38`，
每批提交前先合集成分支，所以并进来都是树一致的合并）。更新日志 0.10.1 一条共 31 条（设置改版 6、体检 16、其余 9，中英）。`WhatsNew` 这一版挑了
三个：延时截图（新动作）、访达右键「在访达里用 ⌘X 剪切、⌘V 移动」、翻译 › 查词与朗读「朗读速度」；设置改版、讲解外文句子（藏在每个服务的详情里）、
路径模式、搜菜单项、窗口截图阴影不标（理由在 `WhatsNew.entries` 的注释里）。全量单测、lint、偏好 md5 过了以后打 arm64 和 x86_64 测试包给用户；
**用户测过、说发布才 push、打 tag `macos-v0.10.1`、发 release**。待手测：下面那一段列的几节、「第五轮体检手测」1–115、「设置改版手测」。

**2026-11-18：0.10.1 集成分支**（用户「设置改版放到 0.10.2，然后 0.10.0 之后所有的新功能都放在 0.10.1」）：分支 `claude/v0101-cc84e7`
（工作树 `.claude/worktrees/v0101-cc84e7`，从 origin/macos `ffe16444` = 0.10.0 + PR #31 的组字单测）用合并提交收进：
`claude/issue-35-ai-prompt-cb8cbd`（翻译讲解外文句子、附加要求、朗读速度，issue #35）、`claude/smooth-scroll-magic-mouse`（平滑滚动认出妙控鼠标）、
`claude/issue-34-finder-newfile-3c97b5`（访达新建文件先核对选中的是新文件再改名，issue #34）、`claude/reminder-snooze`（刘海上提醒的两个按钮不挪）、
`claude/issues-18-29-32-33-a05031`（访达 ⌘X 剪切、⌘V 移动，issue #33），`path-wip`（启动器输入路径列出文件夹里的东西，§10「启动器浏览文件夹」），和第五轮体检 `claude/checkup5-0dbe08`（会话 checkup5-impl 分 9 批做，
做完一批并一批；第 8 批 N1–N3 要等用户看截图点头；**体检和设置改版全部并完之前 0.10.1 不算收齐**）。`claude/launcher-crash` 的 `f271a9e2`（启动器组字单测）
已经以 `f5846c9b` 在 0.10.0 里，没再拣。冲突只在文档和字串目录：HANDTEST 两边各加的几节都留，规则和 PLAN 里两边改同一行的按字三方合并，
字串目录同一处插进的两个 key 都留。`MARKETING_VERSION` 升到 0.10.1，更新日志 0.10.1 一条（中英；体检的条目由体检收尾那批写进同一条），
`WhatsNew` 发版时再挑。**设置改版也进 0.10.1**（会话 settings-redesign；同日先定 0.10.2，22 点用户改口「都可以一起发布0.10.1，
设置改版不用放到0.10.2了」）：从这条分支的 `9ef09943`（体检到第 4 批）切出、和体检第 5–9 批同时做，每批提交前先把这条分支最新的 merge 进去、
体检新加的设置行由它按规格挪到新位置；不升版本，更新日志写进 0.10.1 那一条。**发布条件**：体检和设置改版全部并完 → 打一个测试包 → 用户测过再发。
没 push、没打 tag。待手测：HANDTEST「朗读速度」「句子讲解与附加要求」「访达右键新建文件后的改名」「访达 ⌘X / ⌘V 手测」、平滑滚动手测 4 和 8b–8d、
提醒手测 56–57、「第五轮体检手测」。

**2026-11-19：第五轮体检九批做完**（§10「第五轮体检」）：`claude/checkup5-0dbe08` 最后的提交见那一节的表和收尾提交，都已（或将）以合并提交进 0.10.1 集成分支；
更新日志写在 0.10.1 那一条里（体检 16 条，中英），没改版本号、没打包（0.10.1 全部并完后由集成会话打一个测试包）。待真机手测 HANDTEST「第五轮体检手测」1–115，
重点：WebDAV 改密码后（1–18）、法语 / 德语 / 俄语键盘（87–90）、改系统时间和暂停（19–34）、读屏（69–86 里的 A1 A4）、窗口截图带阴影（102–107，单窗口截图没在真机跑过）。

**2026-11-18 – 19：设置改版**（§10「设置改版」）：会话 settings-redesign，分支 `claude/settings-redesign-3e749a`（工作树 `.claude/worktrees/settings-redesign-3e749a`，
从 `claude/v0101-cc84e7` 的 `9ef09943` 切出），六批各一个提交、每批提交前后把集成分支最新的 merge 进来：第 1 批 `f0668a2a`（搜索落到行、面板直达）、
第 2 批 `a4b161ac`（通用 / 剪贴板 / 截图 / 录制；做完给用户看了中英浅深截图，用户「Looks good, continue」）、第 3 批 `0fd885fe`（翻译 / 启动器 / 便签 / 刘海岛）、
第 4 批 `e4585d3c`（说明文字）、第 5 批 `a7341059`（悬停预览）、第 6 批收尾（规则、PLAN、HANDTEST、更新日志）。每批由集成会话并进 0.10.1。
没 push。待手测 HANDTEST「设置改版手测」。体检第 8 批（N1–N3）新加的设置行，说明文字照第 4 批的口径收一遍（它并进来之后）。

**2026-11-18：issue #35 翻译讲解与附加要求**（§10「翻译讲解与附加要求」）：拍板页九项「全部按推荐」；查过设置改版不动服务详情页，用户「现在做进 0.10.1」，当天做了。
issue 已回复两条（单词模式默认开、截图看起来是关了；句子讲解和附加要求会做；追加的朗读速度先做）。朗读速度当天做了（§10 同一节最后一条），
讲解和附加要求也做完。都没 push、没并回 macos；0.10.1 的更新日志要写这三条；待手测 HANDTEST「朗读速度」1–4、「句子讲解与附加要求」。

**2026-11-18：启动器浏览文件夹（路径模式）**（§10 同名一节）：检出 `kitty-tools-macos-path`（分支 `path-wip`，从 origin/macos `ffe16444`）
两个提交（第二个是真机实测后改的匹配：名字中间至少两个字、不带隐藏项）；全量单测过、英文补齐。用户装测试包试过说「没问题，
放到 0.10.1 里面去」（改了拍板 15A 原定的「0.10.2 之后」），以合并提交并进 `claude/v0101-cc84e7`，0.10.1 更新日志加了两条。
没 push。待手测 HANDTEST「启动器浏览文件夹」1–18。

**2026-11-17 – 18：搁着的计划**（§10「搁着的计划（第四轮体检新功能）」）：第四轮体检选了「做」的 X1–X20 和 T3、T5，用户「先按照你推荐的全部
开始执行直至全部完成」。分支 `claude/backlog-0de062`（工作树 `.claude/worktrees/backlog-0de062`，从 `i18n-wip` 的 `161c2925`）按族五批、
各批评审后一个修改提交，第六批写文档、更新日志（并进 0.10.0 那一条，中英）；`MARKETING_VERSION` 没动。2026-11-18 用户「放到 0.10.0
里面去」：合并进 `i18n-wip`（合并提交，字串目录按 key 三方合并、两边没有同改的一条）。没并回 macos、没 push、没打 tag。测试包
`Kitty Tools_0.10.0_搁着的计划_arm64.dmg`（合并前从分支打的，没有访达右键那四个提交）。待手测 HANDTEST「搁着的计划手测」1–26。X21–X24 照拍板留到以后。

**2026-11-17：平滑滚动插件**（§10「平滑滚动」，issue #14）：先在 `smooth-scroll-wip`（检出 `kitty-tools-macos-smoothscroll`，
从 origin/macos `09e5eced`）做完第 1 批、跑过实机自检；同日用户「修改的功能都放到 0.10.0 里面去」「合并到 i18n-wip」，
挪到 `smooth-scroll-0.10`（同一个检出，变基到 `i18n-wip` 的 `70f5d90d`，含插件页改版、睡眠关蓝牙、钉图选字）：换成插件页改版的写法
（`Plugin.swift` 的声明、新建的「键盘与鼠标」组、统一的「权限」和「关于这个插件」两组、添加状态不同步），补英文，0.10.0 更新日志加一条、
「新」挂上，快进合进 `i18n-wip`。没 push。待手测 HANDTEST「平滑滚动手测」。

**2026-11-15 – 16：多语言（先英文）**（§10「多语言」）：拍板页「全部按推荐」；分支 `i18n-wip`（工作树
`.claude/worktrees/i18n-english-a53944`，从 macos `894b8b2c`）分十批做完（第 0–9 批），`MARKETING_VERSION` 升到 0.10.0、
更新日志加 0.10.0（中英，日期 2026-11-16），旧的 15 版补了英文；`WhatsNew` 0.10.0 一个：通用「语言」那一行。没并回 macos、
没 push、没打包、没发布（用户说发再走 `build-dmg.sh`）。待手测 HANDTEST「多语言」1–23（8 起是英文界面逐族的，录制控制条那条屏外截不到）。

**2026-11-16：保持唤醒回来**（§10「插件与保持唤醒」）：用户要把 0.9.0 发布前拆掉的保持唤醒以插件形式合回来；分支
`claude/keep-awake-plugin-753640`（从 macos `9acd4306`）`git revert 07da6ad3`，冲突只有更新日志和 §4 的一行。0.9.0 那条日志挪到下一版
（0.10.0，`MARKETING_VERSION` 没改，等多语言那边定）；自带的 awake 脚本再删掉。没并回 macos、没 push；英文要等多语言并进来再补。
待手测 HANDTEST「插件与保持唤醒」1–11 和「刘海岛完善第 1 批」10–14。截图自检加了 `island-wings-awake`（-card）两张，看出右耳
「1:00:00」10 pt 也要 40 pt 宽、36 pt 的耳朵截掉最后一位；用户「照这样改」：耳朵上倒数一小时以上写「4小时」（往下取整，
`Island.Activity.wingReading`），一小时以内照旧按秒倒数，字号按排出来的宽度挑（「15小时」缩到 10 pt）；卡片、菜单栏、读屏照旧精确。
录屏超过一小时的正计时「1:02:03」照旧被截一点（录着要看秒在走，没改）。

**2026-11-15：折叠的服务不自动翻译**（有用户问折叠的 AI 服务还耗不耗 token：会，折叠只藏正文、所有启用的服务都请求，
「闪一下」是折叠着也在画的彗星光和完成闪光）：拍板页 https://claude.ai/artifact/DFEx7K9FX9TXnW7kCuy42c 七项「全部按推荐」
（对标 Easydict 的点开才查）。分支 `collapse-wip`（检出 `kitty-tools-macos-collapse`，从 macos `58f15ee3`）一个提交：
折叠 = 不自动翻译、不加开关，点开才翻当前原文，主结果不认没翻的和点开后才翻的，静默替换 / 截图盖回先用没折叠的；规矩在
mac-translate §2。没并回 macos、没 push；**下一版的更新日志要写一句**（老用户折叠过的服务以后要点开才翻）。待手测 HANDTEST
「折叠的服务不自动翻译」1–11。Windows 同样改，写进 Windows 的 PLAN（D7）。

**2026-11-13：0.9.0 准备中**（会话工作树 `claude/release-0-9-0-3adad5`，从 macos `632e5c4e`）：发版拍板页
https://claude.ai/artifact/YTu1NosyLqkNFq9PDPsQZT 和「功能改插件与压缩跳过」https://claude.ai/artifact/DEKeRvQeZR3VxkVA9Bx2Fr
都「全部按推荐」。island-atoll-wip 快进、plugins-wip 拣在上面（顺手清掉 7806b585 误提交进本文件的冲突标记），再加七样改插件、
压缩时跳过、0.9.0 的版本号 / 更新日志 / 「新」。之后按用户「0.9.0 最近的新功能、修复、优化都要并进来」又并了外部 PR #20（长截图小滚动区）、
WebDAV 同步（issue #18）和刘海岛的正在播放（第 2 期）；「新」是 plugins、island-now-playing（原来的 island-notices 让给正在播放）、
sync-server。没并回 macos、没 push、没打 tag；待用候选包走
0.9.0 拍板页 D11 的必走清单，用户说「发」再快进 macos、发布。

**2026-11-12：插件与保持唤醒**（§10 同名一节）：拍板页「全部按推荐」；分支 `plugins-wip`（从 macos `632e5c4e`），
插件页 + 保持唤醒做完，全量单测过；没并回 macos、没 push、没写更新日志（下一版发版时写，`WhatsNew` 也那时挑）。
待手测 HANDTEST「插件与保持唤醒」。#14 平滑滚动还没开始。

**2026-11-10：按 App 停用快捷键**（§10 同名一节）：检出 `kitty-tools-macos-hotkeyblock`（分支 `hotkey-block-wip`，从 macos
`80e01660`）一个提交，写了 0.8.1 的更新日志；没并回 macos、没 push。待手测 HANDTEST「按 App 停用快捷键」1–9。Windows 那一半是
`windows/PLAN-v17.md`（windows 分支）。

**2026-11-18：0.10.0 已发布**（tag `macos-v0.10.0` = `0469a924`，latest；用户「合并完后准备打包 0.10.0，然后准备发布」→ 看过发布步骤后「Release」）：
从 `focus-wip`（识别专注模式 + 刘海岛照 Alcove 的那一轮，并进了 i18n-wip 691f1566 之后的全部）打包，`origin/macos` 快进 `09e5eced..0469a924`。
附 arm64 DMG / `_arm64.zip` / `macos-update.json` 和 Intel 的 `_x86_64.dmg` / `.zip`；两条 curl 都 200、`releases/latest` 是它。dSYM 在那个工作树
（`kitty-tools-macos-focus`）的 `macos/build/dsym-0.10.0-arm64`、`dsym-0.10.0-x86_64`（Intel 那次把 arm64 的归档顶掉了，arm64 重打了一遍才留下对得上的）。
发布说明照 0.9.0 的格式（中英两份：从旧版升级、更新内容、感谢 #21 #22 #25 #28 和 #3 #14 #27 #30、安装）。打包时修了 build-dmg.sh 在 Intel 那次把
发布说明里的文件名写成 `_x86_arm64.dmg`。全量 2432 过、UpdaterTests 用这次的 zip 过。**没做**：README / 官网英文版（`site-en-wip`）没推——它还没写
11-16 之后加的功能；issue #3 #14 #27 #30 的回复和关闭等用户看过回复；各批真机手测照旧没走完（HANDTEST「刘海岛上的专注模式」1–29、「搁着的计划手测」1–26 等）。

**2026-11-14：0.9.0 已发布**（tag `macos-v0.9.0` = `2776aada`，latest；用户「现在发布」——发布前我建议先手测，用户定了直接发）：
从候选分支 `claude/release-0-9-0-3adad5` 打，快进推到 macos；附 DMG、`_arm64.zip`、`macos-update.json`（两条 curl 核对都是 200，
下回来的 zip 校验值和清单一致），dSYM 在候选工作树的 `macos/build/dsym-0.9.0/`；全量单测 2247 过，`UpdaterTests` 用这次的 zip 过。
这一版：插件框架 + 七样改插件 + 刘海岛插件（活动、正在播放、系统提示）、刘海岛完善第 1–17 批（发布当晚并进来）、截图标注、
访达右键 RAR 和压缩跳过、WebDAV 同步、剪贴板图片 256 MB、主界面重排，外部 PR #1 #17 #20。**保持唤醒发布当晚按用户「拿掉」
拆出去了**（`07da6ad3`，代码在 `plugins-wip`）。`WhatsNew` 0.9.0 三个：通用「功能」、刘海岛「正在播放」、通用「同步」。发布说明
照 0.8.1 的格式，「感谢」写了 #17 #20 #1 #16 #18 #19。
**带着没验的东西发的**：刘海岛完善的手测一条没勾；耳机电量没有真耳机验过；渐进模糊的私有滤镜、免授权读耳机电量只在 macOS 27
上试过（15 / 26 没验）；拿掉保持唤醒之后的主界面、设置侧栏只过了单测。专注模式的提示没做。没在 GitHub 上留言（#16 #18 #19、
PR #17 #20 都还开着，要回复 / 关闭等用户说）；README 和官网的功能介绍没改。

**2026-11-10：0.8.1 已发布**（tag `macos-v0.8.1` = `933efb2a`，latest；用户说「我都测试过了，可以发布了」）：直接从 macos 打，
附 DMG、`_arm64.zip` 和第一次附上的更新清单 `macos-update.json`（两条 curl 核对都是 200），dSYM 在 `build/dsym-0.8.1/`；
全量单测 2128 过，`UpdaterTests` 用这次的 zip 过。这一版并进了外部 PR #13（SeyoZhou，应用别名：保留作者提交、合并提交并入，
补了它导出单测里编译不过的一处），和读 iPad App 里面那层包的中文名（美区小红书叫 rednote，xhs 搜不到）。`WhatsNew` 0.8.1 两个：
启动器「应用别名」、快捷键「在这些 App 里停用」。发布说明照 0.8.0 的格式，「感谢」写了 #13 #12 #11。PR #13 留下的小尾巴没做：
启动台搜索不认 App 别名、「命令和别名」查重不知道 App 别名、`Bundle(url:)` 取 bundle id 会常驻一份 Bundle。

**2026-11-10：启动器 / 启动台按使用习惯排 App**（§10 同名一节）：检出 `kitty-tools-macos-ranking`（分支 `ranking-wip`，从 macos
`a15a904e`）一个提交，全量单测过；没并回 macos、没 push、没写更新日志（下一版发版时写）。待手测 HANDTEST「按使用习惯排 App」1–6。

**2026-11-09：0.8.0 已发布**（tag `macos-v0.8.0`，latest；用户先要了测试包、装上试过说「没问题，发布」）：从 macos `a0fec9ef`
（升 0.8.0、写更新日志 24 条、`WhatsNew` 0.8.0 三个：提醒、通用 › 功能、启动器「脚本命令」一节）打的包，dSYM 在 `build/dsym-0.8.0/`；
全量单测 2101 过，`UpdaterTests` 用这次的 zip 过。发布说明照 0.7.3 的格式（这一版没有外部贡献者的新提交，不写「感谢」）。
关于页「未来计划」的四条（片段关键词、粘贴队列、窗口布局、程序坞速览）都还没做，原样留着。上面这些「待手测」照旧没逐条走完。

**2026-11-08：访达右键（第十一族）**（§10「访达右键」）：两张拍板页都「全部按推荐」；检出 `kitty-tools-macos-finder`
（分支 `finder-wip`，从 macos `8bbc2f8d`）做完最早两批、和业界对齐、右键扩充三批（11 项）、六轮独立检查的修正、4 个新功能、
刘海岛进度条；同日用户说「提交并合并到 macos」，以合并提交并进 macos（全量单测过），没 push、没动版本号和更新日志。
用户真机试过一轮没发现问题；待手测 HANDTEST「访达右键手测」1–53。

**2026-11-08：截图翻译盖回的小字（0.8.0）**（§10「截图翻译盖回的小字」）：第一轮 9 项、第二轮 6 项都「全部按推荐」；检出
`kitty-tools-macos-overlay`（分支 `overlay-wip`，从 macos `15bcac45`）第一轮三个提交（排版、卡片、复查）、第二轮三个提交
（E1 窄栏、F1–F3 识字分段连同复查、G1 同时 3 段）；2026-11-08 用户说并，变基到 macos `6449e5f6` 之后快进并回（全量 1987 过），
没 push、没打包、没动版本号和更新日志（0.8.0 发版时写一条 fix）。待手测 HANDTEST「截图翻译盖回的小字」1–23。2026-11-10 用户报有序列表并成一行：「1.」后面没空格认不出记号、
列表后面的正文并进最后一项，修了；同时修了单行的段先缩字（和旁边原字号的列表项大小不一）、1x 截图里按钮周围晕开一圈。
截图页（SelectionView）改得多，`element-wip` 并回时要变基到这之后。
**2026-11-08：截图识别元素（下一版）**（§10「截图识别元素」）：拍板 15 项「全部按推荐」；检出 `kitty-tools-macos-element`
（分支 `element-wip`，从 macos `15bcac45`）两批各一个提交（第 1 批 `8e0ab3c1`），同日第二轮（往下钻、程序坞和菜单栏）一个提交，之后又改成默认关；11-08 用户说「都合并到 macos 并推送」，以合并提交并回 macos 并 push，没动版本号和更新日志，
发版时 `WhatsNew.entries` 可挑「悬停时识别窗口里的元素」。待手测 HANDTEST「截图识别元素」。

**2026-11-07：启动器脚本命令（0.8.0）**（§10「脚本命令」）：拍板 17 项「全部按推荐」；检出 `kitty-tools-macos-scripts`
（分支 `scripts-wip`，从 macos `29c2d080`）四批各一个提交，没 push、没打包、没动版本号和更新日志（0.8.0 发版时一起写，
发版时 `WhatsNew.entries` 可挑「脚本命令」）。待手测 HANDTEST「启动器脚本命令」；并回 macos 等用户说。
同日真机反馈 + 评审修正已并回本地 macos（`776554be`）；第二轮（给 AI 的写法说明、网址 / 深色图标、命令表我的在前、⌘K 管理、
看输出、编辑器）三批 + 独立评审在 `scripts-wip` 做完，待手测 HANDTEST「启动器脚本命令」29–42。
2026-11-08 第三轮评审（三路独立审查 37 处 + 复查 5 处，四个提交）修完，待手测 47–57；对标后的第三轮拍板页用户「全部按推荐」，
四批在 `scripts-wip` 做完（§10「脚本命令」第三轮对标，各批一个提交、各一次独立评审，评审修在单独的提交里），待手测 58–71。

**2026-11-06：用户四条 + ⌘Tab 预览**（§10「用户四条 + ⌘Tab 预览」）：检出 `kitty-tools-macos-four`（分支 `four-wip`）；长截图大选区反复对不上、
程序坞预览悬停时间各一个提交，截图工具条快捷键、连按两下修饰键、⌘Tab 预览先出拍板页等用户回复；没 push、没打包。待手测 HANDTEST「用户四条（2026-11-06）」。

**2026-11-05：翻译反馈四条**（§10「翻译反馈四条」）：词典排版、有道真人发音和卡片朗读、系统翻译和有道词典、三块面板拖边改大小；在 `translate-wip` 四批各一个提交，同日用户说「并回并打包」：已快进并回本地 macos（没 push），测试包 `build/Kitty Tools_0.7.1_翻译反馈_arm64.dmg`；待手测 HANDTEST「翻译反馈手测」。

**2026-11-03：0.7.1 已发布**（tag `macos-v0.7.1`，latest；用户要求推送并发布，从 `d25494a2` 的干净检出打的包（带 DMG 版式），dSYM 在 `build/dsym-0.7.1/`；更新日志日期改成当天；发布说明照 0.7.0 的格式，「从旧版升级」写了中国大陆默认兜底搜索换百度、包变成 12.4 MB。真机回归清单和「第四轮体检手测（0.7.1）」1–78 都没走完，照旧待做）。

**2026-10-30 – 11-01：第四轮体检（0.7.1）**：0.7.0 发布当天用户说「全局检查当前项目整体的所有功能是否还有可以打磨，优化，完善的地方」；本机取证（正式版连跑 4.4 h：footprint 162 MB / 峰值 296、平均 CPU 0.4%、无崩溃报告；编译 0 警告、lint 0）+ 六块只读审查报 96 条，合并成拍板页 https://claude.ai/artifact/7BPsniwYMM7cbvJmpYuCGw（67 项，用户「全部按推荐」；生成脚本、规格 `SPEC.md` 在主检出 `macos/build/research/checkup-4-2026-10-30/`）。在检出 `kitty-tools-macos-checkup4`（分支 `checkup4-wip`，从 `75099259`）里六批各一个提交：第 1 批 `17f7d0d0` 剪贴板与同步、第 2 批 `3b305931` 截图与录制、第 3 批 `402e476a` 翻译与启动器、第 4 批 `d54e1cf8` 便签、第 5 批 `1fde819a` 外壳 / 启动台 / 程序坞预览 / 状态屏（含修稳三条满载偶发的单测）、第 6 批（`26d697f6` 手测清单原样归档 + 本批：文案、真机回归清单、`MARKETING_VERSION` 0.7.1、更新日志、`roadmap.json` 加四项「以后」）。高风险的第 1、4 批各两名评审、第 2、5 批各一名；评审抓到并改掉的重要几处：安全删除用 ON 不用 FAST（FAST 不清长正文的溢出页）、改标注时马赛克「先删后写」会露明文、便签组字中被当空白删掉、导入时被「碰过」的旧文件盖掉新内容。拍板页里选了「做」的新功能 X1–X20 进 0.8.0，每项先出屏外截图；X21–X24 写进 `roadmap.json`。没 push、没并回 macos、没打包。待手测 `HANDTEST.md`「第四轮体检手测（0.7.1）」1–78。

**2026-10-29：主界面（0.7.0）**（§10「主界面」）：拍板「全部按推荐」；在检出 `kitty-tools-macos-home`（分支 `home-wip`，从 main `605f41c8`）
做两批 + 收尾，各一个提交；待手测 HANDTEST「主界面手测」。Windows 那一半等 0.1.0 打完包（`windows/PLAN-v10.md`）。

**2026-10-27–28：第三轮体检**：拍板页 https://claude.ai/artifact/WXzDXTWQDDmbesNDjnPrqr（33 项，用户「全部按推荐」；生成脚本和核实记录在主检出 `macos/build/research/checkup-3-2026-10-27/`）。在检出 `kitty-tools-macos-checkup`（分支 `checkup-wip`）里七批各一个提交：第 1 批 `e910f432` 同步、第 2 批 `e9a4e2a8` 截图历史与晾衣绳、第 3 批 `504e78a6` 外壳、第 4 批 `feb9d6d3` 翻译启动器启动台、第 5 批 `27304ba7` 便签（含拣进来的 `perf-wip` 两个提交 `e19c05c6`、`c6cac5d2`）、第 6 批 `03f47047` 同步提速、第 7 批本批（文档与更新日志：AGENTS「项目概述」压到一屏、原文挪到本节末尾；PLAN 再归档一次；changelog 0.7.0 补上老功能的修复、summary 补全）；中间夹着的 `694e8dcc`、`08d64efc`、`1ec2ca9a` 是 main 上截图历史 / 晾衣绳的提交，不属于体检。第 1–4 批已在 origin/main（`1ec2ca9a`），第 5、6 批和本批没 push；没打包、没发布；待手测 `HANDTEST.md`「第三轮体检手测」1–48（48 是第 7 批补的 B10 第三条）。P7（约 50 MB 的 ColorSync CMYK / Lab 查找表）查明机理、没定位到触发代码、没改，下一步用 MallocStackLogging 取分配栈；B10 三条只写了手测（39、40、48，先确认再修）。`perf-wip` 分支的内容已拣进来，分支可以删了，留给用户决定。

**2026-10-26：晾衣绳（第十族，0.7.0）**（§10「晾衣绳」）：拍板「全部按推荐」；四批在从 main 切出来的
`claude/clothesline-110f0a` 工作树上做完（`758ba482` / `56a5c487` / `21055d34` + 收尾），**没 push、没并回 main、
没动 `MARKETING_VERSION`**（更新日志加在已有的 0.7.0 条目里）。待手测 HANDTEST「晾衣绳手测」1–22；
自动验不了的那几样（手感、挡不挡菜单、点不点得穿、全屏、拖拽落点）在 §10 那一节末尾列着。

**2026-10-26：刘海岛交互（0.7.0）**（§10「刘海岛交互」）：拍板「全部按推荐」；两批在 `island-wip` 做完，同日用户试了
测试包要「主动叫出来」，第三批（点刘海 / 快捷键叫出「那一张」，修窗口改大小的崩溃）也在 `island-wip`；没 push、没并回 main；
待手测 HANDTEST「刘海岛交互手测」1–23。

**2026-10-30：0.7.0 已发布**（tag `macos-v0.7.0`，latest；用户要求发布，从 `936140f8` 的干净检出打的包（带 DMG 版式），dSYM 在 `build/dsym-0.7.0/`；更新日志补齐 10-24 之后的改动、日期改成当天；发布说明照 0.6.0 的格式，「从旧版升级」写了左键开主界面、翻译浮窗默认在屏幕上方、复制即译复制中文也弹、程序坞预览默认关、同步多了几类要每台先更新、截图历史默认开、包变成 12.3 MB。各批手测和发版冒烟清单都没走完，照旧待做）。

**2026-10-24：0.7.0 并进 main**（用户要求，0.6.0 发布之后）：`sync-wip`（程序坞预览三批 + 手测反馈、全局同步第 2–5 批）以合并提交 `c2dca076` 并进 main（main 为第一个父提交，冲突只在 AGENTS / PLAN 的文档），`MARKETING_VERSION` 升到 0.7.0、`changelog.json` 加 0.7.0（照 §10「全局同步」的草稿 + 程序坞预览一句）；全量单测过。没 push、没打包、没发布。待手测 HANDTEST「全局同步手测」1–18、「程序坞预览手测」1–14；`perf-wip`（便签上千条的调优 + 修稳两条偶发失败的单测）2026-10-27 拣进第三轮体检（`checkup-wip`），复查后在第 5 批补了两处：三个视图命中缓存时也要读一下 `notes`（不然同一代里只有第一个读的界面登记上「看着它变」，那叠扇开时改标题标签列不变），搜索的折叠缓存改成按标题、正文比（修订号到顶就不再变）。

**2026-10-24：0.6.0 已发布**（tag `macos-v0.6.0`，latest；用户要求发布，从 `147e54b3` 的干净检出打的包，更新日志日期改成当天；发布说明照 0.5.0 的格式，「从旧版升级」写了启动台只在 macOS 26 起出现、功能开关默认都开、便签同步每台都要先更新、包变成 11.4 MB。启动台手测、功能开关手测、便签四个新功能和同步的手测（`HANDTEST.md` 270–295）、发版冒烟清单都没走完，照旧待做）。0.7.0（程序坞预览 + 全局同步）在 roadmap 检出的 `sync-wip`，接下来并回 main；`perf-wip`（便签上千条的调优 + 修稳两条偶发单测，2026-10-21）还没复查、没进 main。

**2026-10-24：全局同步（0.7.0）**（§10「全局同步」）：拍板「全部按推荐」；第 1 批（挪位置）在 main（0.6.0），第 2–5 批（引擎；片段、收藏、生词本；
搜索、翻译服务、启动器收藏；设置、快捷键、功能开关、状态屏的状态）在 roadmap 检出的 `sync-wip` 上各一个提交，程序坞预览（`dock-wip`）也合进了 `sync-wip`
（0.7.0 一条线，main 保持 0.6.0）；没 push、没打包。待手测 HANDTEST「全局同步手测」1–18；保留天数、「不记录」的 App 这几项继续同步（用户 2026-10-24 定，§10 第 5 批）。

**更早的进度**：2026-10-22 程序坞预览、功能开关，2026-10-19 0.5.0 发布，2026-10-18 任务方框、调优一批、便签第 9 批和第 8 批之后的一轮，2026-10-12 0.4.0 发布（连便签各批的进度），2026-10-10 0.3.2 发布，「现状（2026-10-08）」，启动台的进度，便签的四个新功能的调研，便签条数多时（2026-10-21）——都已原样归档到 `docs/archive/PLAN-batches-2026-10.md` §12。

**还没做的**（从归档的「便签条数多时」（2026-10-21）摘的）：全部便签窗口打开到第一屏 -O 5000 还是 2.6 s、点另一条 / 新建 / 删除 100–140 ms——`sample` 拍下来是 SwiftUI 的 `OutlineList` 一次插 5000 行、逐行问 `ForEach` 要视图，要改得把左栏 `List` 换成自己窗口化的列（界面、拖动排序都跟着动）。

**下一步**（2026-11-01；2026-10-28 那条：0.7.0 发布前走冒烟清单和各节手测，0.7.0 已发布、清单已归档）：0.7.1 已发布（2026-11-03），`HANDTEST.md`「真机回归清单」和「第四轮体检手测（0.7.1）」照旧待走。之后照第四轮体检拍板页做 0.8.0 的新功能 X1–X20（先分批出屏外截图给用户看样子）。

**以后可能做的**（开发备忘，不给用户看）：~~片段关键词~~（2026-11-22 做了：片段展开）、~~粘贴队列~~（2026-12 第七轮体检 N9 做了：⌘K「排成队列」）、窗口布局（左右半屏、最大化、居中、移到另一块屏）、程序坞预览速览（鼠标停在缩略图上时在原位置速览那扇窗口）——第四轮体检选了「以后」的四项，都没做。设置 › 关于 原来有一节「未来计划」把它们列给用户看（2026-10-18 加，随包的 `roadmap.json`），**2026-11-13 用户要求删除**（0.9.0）：界面、数据文件、读它的代码和单测都删了，以后的打算只记在这里，不再往 App 里放。更早的完成记录在 `docs/archive/PLAN-batches-2026-10.md` §12「已知的小毛病和以后的大功能」。

**各族进度摘要（原 AGENTS 项目概述）**

> 2026-10-28（第三轮体检第 7 批）从 AGENTS.md「## 项目概述」原样挪来，一个字没改，之后不再更新；AGENTS 里现在只留一屏的概述。

**kitty-tools 原生 macOS 版**：用 Swift 6 + SwiftUI / AppKit 重写的纯原生菜单栏工具，替代 Tauri 版的 macOS 端。基本自用：只支持 Apple 芯片（arm64），最低 macOS 15.0。

- **功能**：剪贴板历史、翻译（划词 / 输入 / 复制即译 / 截图翻译，全部翻译服务）、启动器（`Launcher/`，⌥Space 的搜索框）、启动台（`Launchpad/`，第八族，0.6.0，复刻 macOS 15 的全屏图标网格，只在 macOS 26 起出现：分页、搜索、拖动排序、文件夹、抖动删 App、触控板捏合、触发角、导入系统旧布局）、截图（`Screenshot/`：框选、标注、识字、钉图、长截图，长图拼完还能标注（整屏遮罩，同截图那套工具栏）；截图历史把截图 / 长截图 / 录制都收在一处、能回头接着改标注，2026-10-26）；**晾衣绳**（`Screenshot/Clothesline*.swift`，第十族，0.7.0，2026-10-26：截完图挂到屏幕顶上一根绳子上，鼠标停到菜单栏那一条上它就滑下来，和右下角的常驻缩略图二选一；绳子是真的物理（verlet 质点，`ClotheslineRope.swift`），挂上去、摇摆、取下都是它带的；挂的就是截图历史里的那几条，规矩在 `mac-overlay-panel` §14、长相在 `mac-whisker/capture.md`，PLAN §10「晾衣绳」、手测 `HANDTEST.md`「晾衣绳手测」1–22）、录屏与录音（`Screenshot/ScreenRecorder.swift`、`AudioRecorder.swift`）都已做完。程序坞预览（`DockPreview/`，第九族，0.7.0，2026-10-22 立项：鼠标停在程序坞的 App 图标上弹出它所有窗口的缩略图，点一张切过去；拍板页 `macos/build/research/dock-preview-2026-10-22/decisions.html` 全部按推荐，主会话在 `kitty-tools-macos-dock`（分支 `dock-wip`）分批做，第 1–3 批（底层、面板和设置页、内存和规则）和手测反馈做完，2026-10-24 随 0.7.0 并进 main、没发布，规矩在 `mac-dock-preview` + `mac-whisker/dock-preview.md`，PLAN §10「程序坞预览」）。状态屏（`StatusScreen/`：一键把所有屏幕盖上告示、拦住键盘鼠标，状态可自定义；2026-10-10 立项，0.4.0，代码已做完、待真机手测，PLAN §10「状态屏」；告示上的图标是 Microsoft Fluent Emoji 的动画表情，MIT，素材随包）。每个功能都能在 设置 › 通用 › 功能 里整个关掉（2026-10-22，`Shell/Feature.swift`，PLAN §10「功能开关」）。
- **版本**：已发布 0.1.0、0.2.0、0.3.0（录屏录音）、0.3.1（第二轮体检）、0.3.2（设置的导出与导入、每天自动备份、启动器 port、长列表性能和常驻内存）、0.4.0（状态屏和全 App 的视觉对齐）、0.5.0（2026-10-19；便签）、0.6.0（latest，2026-10-24；启动台、功能开关、便签的四个新功能和同步。这几版都是用户要求发布的，真机手测都还没走完，`macos/HANDTEST.md`「状态屏手测」「视觉对齐手测」「便签手测」「启动台手测」「功能开关手测」照旧待做）。**便签**（屏幕边缘的便签，第七族，0.5.0）2026-10-12 立项、2026-10-18 八批全部做完，2026-10-19 随 0.5.0 发布：⌥N 快速记一条、全部便签窗口（便签墙 / 列表）、屏幕边缘那叠、浮动便签；正文是纯文本 + Markdown 显示样式、任务五种状态、文字颜色、行内图片、查找和撤销，能整个或单条导出成 Markdown 再导回，和剪贴板 / 启动器 / 划词翻译打通；便签有单独的库和每日备份、删除留 30 天。代码在 `Notes/`（39 个文件，§4 文件表），拍板和每批摘要看 PLAN §10「便签」（详细记录在 `docs/archive/PLAN-notes.md`），规矩在 mac-overlay-panel §3 §5 §12、mac-whisker-notes、mac-translate §5、mac-clipboard §1；手测 `HANDTEST.md`「便签手测」1–264，发版前先走冒烟清单「便签」15 步（用户试过几轮、报的问题都修了，清单还没逐条打勾）。**启动台**（第八族，0.6.0）2026-10-18 立项，四批、两轮审查和六轮真机反馈都做完，2026-10-19（0.5.0 发布后）并进 main，2026-10-24 随 0.6.0 发布：拍板和做法在 PLAN §10「启动台」，代码在 `Launchpad/`，规矩在 `mac-launchpad` + `mac-whisker/launchpad.md`，手测在 `macos/HANDTEST.md`「启动台手测」1–66（真机都还没走）。**0.7.0**（程序坞预览，第九族；全局同步：设置、快捷键、片段和收藏、生词本、网页搜索、翻译服务、状态屏的状态、启动器收藏都能在几台 Mac 之间同步）2026-10-24 从 `sync-wip` 并进 main、`MARKETING_VERSION` 升到 0.7.0，没发布（2026-10-26 又加了刘海岛交互：提示能悬停展开、带按钮，点刘海 / 快捷键能叫出最近的提示和快捷动作，PLAN §10「刘海岛交互」，手测 `HANDTEST.md`「刘海岛交互手测」1–23）：全局同步的拍板和每批摘要在 PLAN §10「全局同步」，手测 `HANDTEST.md`「全局同步手测」1–18、「程序坞预览手测」。哪些待手测、下一步做什么看 PLAN §12「现状」；手测条目和发版冒烟清单在 `macos/HANDTEST.md`；里程碑 M7–M13、已拍板的 D1–D5 与不迁清单见 PLAN §10。
- Bundle ID `com.yy.kitty-tools.native`（Debug `com.yy.kitty-tools.native.dev`），不再改（改了会丢偏好、钥匙串和授权）；产品名 / .app 名 `Kitty Tools`（Debug `Kitty Tools Dev`，2026-09-26 起，之前叫 Kitty Tools Native）。和 Tauri 旧版同名：安装前先删掉 /Applications 里旧版的 `Kitty Tools.app`。
- **规格**：各 `mac-*` 规则（界面与动效按 `mac-whisker`）+ 对标产品（启动器 Alfred / Raycast、翻译 Bob、截图 iShot / CleanShot、录屏 CleanShot / ⌘⇧5、录音 QuickTime / iShot、剪贴板 Paste）。`macos/PLAN.md` 只留仍有效的：§2 技术栈白名单、§4 架构与文件表、§8 打包、§10 约束与已拍板决定、§11 旧逻辑问题与语言规则、§12 现状与下一步；迁移期历史（§5 的 Tauri 映射、§6 数据迁移等）和已完成批次的实现记录原样归档在 `macos/docs/archive/`（PLAN 原位置写了去处）。
- **Windows 原生版**在 `windows/`（C# + WinUI 3，2026-10-23 立项，第一版剪贴板 / 翻译 / 启动器 / 截图，用户的 agent 分批实现、Claude 审查）：规矩和方案在 `windows/AGENTS.md`、`windows/PLAN.md`。本文件其余部分和 `.claude/` 里的规则只管 `macos/`；Windows 的提交写成 `<type>(win): …`，release 不标 latest。

**发布**：`macos/build-dmg.sh` 出 arm64 DMG 和 `_arm64.zip` → 本仓库 github.com/YyAdnBug/kitty-tools 发**正式 release、标 latest**（App 内更新读 `releases/latest`），两个文件都附上，tag `macos-v<版本>` 打在 `main`；**发布前须经用户确认**。细节见 §8.5、`build-dmg.sh` 头部注释和 AGENTS.md「开发约定」。

**接手须知**：先读 `AGENTS.md`、`.claude/rules/mac-native.md`，改哪块读哪块的技能（mac-overlay-panel / mac-clipboard / mac-translate；界面先读 mac-whisker 核心，再读那个界面的 `mac-whisker/<界面>.md`）。界面改动用 SnapshotProbeTests 屏幕外渲染自检，**不要**为截图弹出浮层（会抢用户键盘）；按需开关（默认都不跑；用法在 AGENTS.md「常用命令」和各测试文件头）：联网冒烟 `TEST_RUNNER_KITTY_LIVE_TRANSLATE=1`、链接预览 `TEST_RUNNER_KITTY_LIVE_LINK=1`、文件搜索 `TEST_RUNNER_KITTY_LIVE_FILES=1`、菜单开着时热键 `TEST_RUNNER_KITTY_LIVE_HOTKEY=1`、应用内更新整条链路 `TEST_RUNNER_KITTY_UPDATE_ZIP=<zip 路径>`、截图自检 `TEST_RUNNER_KITTY_SNAPSHOT_DIR=<目录>`、录屏 / 录音实录 `TEST_RUNNER_KITTY_LIVE_RECORD_DIR=<目录>`、内存探针 `TEST_RUNNER_KITTY_MEMORY_PROBE_DIR=<目录>`。用户要求：只兼容 macOS、不照搬 Tauri 实现、样式与交互可按 macOS 习惯重新设计、照搬行为前先核对旧逻辑有没有 bug（记入 §11）。

## 11. 实现原则与旧逻辑问题

**对标成熟产品（用户要求，2026-09-24）**：功能与交互对标 Alfred（启动器）、Bob（翻译）、iShot Pro（截图）等成熟 App，不对标自家 Tauri 旧版；旧版只提供用户真实使用数据（排优先级）、旧数据导入和旧 bug 核对。

**实现原则（用户要求，2026-09-24）**：只需兼容 macOS，**不照搬 Tauri 实现**。§5 的 Tauri path:line 只当「用户可见行为清单」；算法、数据结构、表结构、时序 hack 全部按原生方式重新设计。§6 的旧库只在 M6 导入时做一次格式转换，不约束新表结构。

**界面与交互（用户要求，2026-09-24）**：样式和交互逻辑都不沿用旧版，按 macOS 习惯重新设计。§5.1 里「点击语义」「键盘」「删除确认」「粘贴开关」等行以 `mac-clipboard` 技能 §4 为准：单击选中、双击或 ↩ 粘贴、⌥↩ 纯文本、⌘↩ 仅复制、⌘1–9 直接粘贴、删除不确认可撤销（⌘Z）、Esc 逐级退出；`clipboardPasteOnEnter` 设置取消。

**翻译语言（用户反馈「自动 - 自动」「英文 - 日语」混乱后重做，2026-09-24）**：参照 Bob / Easydict / Pot / DeepL / Google 的调研，M4 的「母语 / 常用外语 + 智能」模型改为：
- 浮窗顶部：源 =「自动检测」或固定语言；目标 =「自动（第一语言 ⇄ 第二语言）」或固定语言。在浮窗里改、全局记住（用户选定）；设置页只剩第一 / 第二语言，二者不能同属一种语言（选成同一种就互换）。
- 目标自动：原文是第一语言译成第二语言，否则译成第一语言。源自动时发给服务的源语言为空，让服务自己识别；本地检测只用来定目标和显示。
- 源自动、固定目标正好是原文语言：改按「自动」译，并在方向标签写「（原文已是 X）」（用户选定，Pot / DeepL / Raycast 的做法）。固定源与检测不符：照所选发出，标签提示「· 检测到 X」。两侧选成同一种固定语言：自动互换，不会出现「英 → 英」。
- 交换按钮原样互换（「自动」也照换，Bob 的做法），两侧都自动时禁用；不再把检测结果写成固定语言（旧做法会让之后的日文被当成中文发出）。
- 新装时的第一 / 第二语言（2026-11-27 产品体检 A8）：第一语言跟系统语言列表里最靠前的、支持的那一种（繁体系统是繁体，zh-HK、zh-TW 按地区补成繁体），第二语言英语，第一语言是英语时简体中文；推出来就是简体中文 / 英语、或者一种都不支持的不写。系统第一语言不支持时看下一种（原来的「英文排在中文前面」是它的特例）。
- 检测：`NLLanguageRecognizer` 加第一 / 第二语言先验、不设置信度门槛（实测不加先验时「你好」判成繁体、「API」判成意大利语，单字「猫」检测不出导致中译中）；中日韩文夹英文词时只看 CJK 部分（「请帮我 review 一下这个 PR」原先判成英语）；只有纯数字 / 符号返回 nil。方向标签只读本次会话的值（不看浮窗上此刻的选择）；一次交换只重译一次。

**旧逻辑问题**（核对行为时发现，原生版已按正确方式实现；Tauri 版是否修由用户决定）：

| # | 位置（Tauri） | 问题 | 原生版做法 |
|---|---|---|---|
| 1 | `src-tauri/src/clipboard/filter.rs` `looks_like_sensitive_text` | `sk-` 后要求紧跟 20 个字母数字，`sk-proj-…`、`sk-ant-api03-…` 等现行密钥格式全部漏拦 | 允许 `-` `_`；另要求 prefix 前是词边界、token 含数字，防连字符英文误伤 |
| 2 | 同上 | `bearer ` 之后量的是**整段剩余文字**长度，任何提到 bearer token 的长文本都被当成密钥、整段不进历史 | 只量紧跟的 token（`[A-Za-z0-9-_.~+/=]`），≥24 且含数字 |
| 3 | `src/features/clipboard/lib/clipboard-snippet.ts` | 片段 `{cursor}` 只是被删掉，光标不会定位过去（功能缺失） | 原生版暂保持同样行为并在代码里标 `ponytail:`；要做需在粘贴完成后按左方向键，时序难保证 |
| 4 | `src-tauri/src/translate/api.rs` 微软翻译（未填 key） | 依赖 `edge.microsoft.com/translate/auth` 换 token，该地址 2026-08 起返回 404，**旧版微软免费翻译已失效** | 改调免登录的 `edge.microsoft.com/translate/translatetext`（字符串数组请求体，返回结构与认知服务相同）；填了 key 仍走 Azure 认知服务 |
| 5 | `src-tauri/src/translate/api.rs` DeepL 语言码 | 源 / 目标共用一张映射：简繁都映射成 `ZH`（繁体丢失），目标 `EN` / `PT` 已被 DeepL 弃用 | 源用基础码，目标用 `ZH-HANS` / `ZH-HANT` / `EN-US` / `PT-BR`，配单测 |
| 6 | `src-tauri/src/translate/history_db.rs` `record_blocking`、`FloatingResult` 写历史处 | 翻译历史的 `target_lang` 记的是**设置值**（常为 `auto`；双向互译时也不是实际方向），去重键 `(source_text, target_lang)` 因此让同一原文在「自动」和固定语言下各存一条，应用历史时也还原不出实际目标语言 | 记实际译成的语言；M6 导入时以译文的语种检测为准还原（本机 500 条里 5 条因此合并） |
| 7 | `src-tauri/src/translate/api.rs:175-191,707-708`、`translate/pipeline.rs:300-310` | 百度图片翻译把目标语言 `auto` 原样发出，译文与原文相同（旧库 24 条 auto→auto 的百度截图记录全是原文） | 不接百度图片翻译，截图原文交给各服务按统一的语言规则翻译 |
| 8 | `src-tauri/src/ocr.rs:304-329` | Google Vision 响应按 `text_annotations` 解析，实际字段是 `textAnnotations`，结果永远为空，这条路径从没工作过 | 不接云端 OCR |
| 9 | `src-tauri/src/translate/api.rs:1679-1691,1726-1732` | 智谱识图把「没有可见文字」之类说明句当原文发给各服务翻译，之后才判失败 | Vision 识别为空时只提示「没有识别到文字」，不开翻译 |
| 10 | `FloatingResult/index.tsx:779-788,632-647` | 识图失败只清掉截图服务那张卡，其余卡一直「翻译中」、翻译按钮被锁 | 识别完成后才开翻译会话 |
| 11 | `FloatingResult/index.tsx:916-923` | 识图失败后点「重试」拿到空原文，没反应 | 同上 |
| 12 | `FloatingResult/index.tsx:278-288,550-558` | 截图时写历史取截图服务、自动复制取列表第一个，可能不是同一个服务 | 都只认列表第一个服务（`finished()`） |
| 13 | `translate/pipeline.rs:300-310` 对比 `FloatingResult:722` | 百度用按热键时的语言设置，其它卡用浮窗当前设置 | 一个会话只在 `start()` 读一次语言 |
| 14 | `screenshot/desktop_capture/platform_capture.rs:106-128`、`frozen.rs:493-501` | 混合缩放多屏时只截鼠标所在屏、拉伸铺满整块桌面，框的和截的不是同一处 | 每块屏幕单独截、按各自像素尺寸换算 |
| 15 | `screenshot_macos_permission.rs:36-47`、`RegionSelectApp/index.tsx:532-548` | 缺权限的报错发给停在屏外的遮罩，用户看不见；系统设置被打开两次、和系统授权框同时弹 | 只弹一次系统框，同时打开一次系统设置的「屏幕录制」（同设置 › 通用、引导的授权按钮），刘海岛说原因（2026-09-27 前是翻译浮窗提示 + 按钮） |
| 16 | `screenshot/pipeline.rs:576-582` | 翻译模式下单击截窗仍会激活目标 App 并同步等 120ms | 不做单击截窗 |
| 17 | `RegionSelect/index.tsx:912-938`、`screenshot/commands.rs:290-298` | 翻译模式下仍响应 P 钉图（直接结束会话）、H 截图历史、C 取色 | 不做 |
| 18 | `RegionSelect/index.tsx:569-584,725-747` | 延时倒计时期间遮罩仍拦着键鼠，达不到「摆好界面」的目的 | 不做延时 |
| 19 | `window_hit_test.rs:221,276-288` | 窗口识别读的是实时窗口列表而不是冻结那一刻的；非主屏的程序坞 / 菜单栏条带坐标算错 | 不做窗口吸附 |
| 20 | `RegionSelect/index.tsx:898-910` | Enter 截全部屏幕后缩到 2560，小字识别不出 | 不做 Enter 全屏 |
| 21 | `clipboard/ocr_local.rs:14`（原生 M2 照搬到 `Clipboard/OCR.swift`） | Vision 语言写死简中 / 繁中 / 英文：日文假名丢失、韩文为空、俄文变拉丁乱码 | 只开自动识别语种、不给提示（实测给第一 / 第二语言作提示时，中日韩混排图里日文、韩文整行丢失），配单测 |
| 22 | `translate/api.rs:1640` | 智谱识图 max_tokens 1024 且不看 finish_reason，长截图被静默截断 | 不接智谱识图 |
| 23 | `src/features/settings/lib/translate-provider-settings.tsx:127,197-201` | 设置说明与实际不符（「由划词默认引擎翻译」「百度 OCR 兜底」） | 这些设置项不迁 |
| 24 | `launcher/mod.rs:1059-1065` | 锁屏调用的 CGSession 在 15.7 上已不存在，命令必失败 | 锁屏改用私有 `SACLockScreenImmediate`，找不到退回 ⌃⌘Q（D2，2026-09-27） |
| 25 | `system_apps.rs:468-540` + `installed_apps.rs:529-535` | 9 个系统 App 各出现两行，使用次数也被拆开 | 只有一个 App 目录，不写死系统 App（M7） |
| 26 | `installed_apps.rs:602-619` | 标题用文件名，中文名和拼音搜不到（本机 7/50 个 App 显示名与文件名不同） | 索引显示名、文件名、zh loctable / strings 里的中文名及其拼音（M7） |
| 27 | `mod.rs:634-648,1283-1312` | `~` 不展开，`./` 按 GUI 进程目录解析 | 展开 `~`，不认相对路径（M8） |
| 28 | `files.rs:901-913` | find 回车打开父目录、文件没被选中 | `activateFileViewerSelecting`（M13） |
| 29 | `recency.rs:143-153,247,356` | 另起线程非原子整份写 JSON，可能乱序覆盖；key 用 `::` 拼接有歧义 | SQLite 表，每个字段一列（M7） |
| 30 | `recency.rs:157-164`、`mod.rs:832-856` | 网址被转成小写再打开 | 存原始网址；导入时用书签还原大小写（M8） |
| 31 | `recency.rs:171-175` | 次数永不衰减；注释里的「半衰期」其实是时间常数 | 每用一次：衰减后的分 + 1（M7） |
| 32 | `mod.rs:1516-1541`、`kill.rs:795-805` | 搜索结果页、reveal_path、kill_port 也记进频率，挤占「最近使用」 | 只记能还原的类型；导入时丢掉搜索结果页（M7） |
| 33 | `mod.rs:1394-1399` | 先隐藏再执行，失败提示显示在看不见的窗口里 | 先执行，成功才收起；失败在面板里显示（M7）。例外（2026-09-27 用户要求）：打开 App / 文件 / 网址 / 搜索页 ↩ 当下就收起、系统在后台打开（同步的 `NSWorkspace.open` 要等 App 启动完才返回，面板一直挂着），打开成功才记使用，打不开用刘海岛说 |
| 34 | `windows/mod.rs:1249-1287` | 启动器总在上次那块屏幕上弹出 | 鼠标所在屏（M7） |
| 35 | `launcherCommandToken.ts:158-167` | 刚打全的指令词要按两次 ↩ | 不做 chip，↩ 直接执行首项（M8） |
| 36 | `mod.rs:1339-1346` | `Safari.app` 被当成网址，`localhost:3000` 反而不认 | 去掉 .app 后缀判断，识别 localhost[:端口]（M8） |
| 37 | `launcherCalculator.ts:32-47` | `2024-01-01` 被算成 2022 并置顶，还吞掉网页搜索 | 日期形式不算式；计算结果不压掉网页搜索（M8） |
| 38 | `launcherFilePrefix.ts:12-29` | 「find my」被文件搜索截走 | 指令模式的列表末尾仍附整句的 App 匹配（M13） |
| 39 | `kill.rs:1678-1696` | 普通结束 400ms 后自动升级 SIGKILL | GUI App 用 `terminate()`，其它进程只发 SIGTERM；⌘↩ 才强杀（M13） |
| 40 | `bookmarks.rs:139-147` | 30 秒缓存期内不看开关变化 | 按文件修改时间和开关失效（M8） |
| 41 | `useWindowHitTest.ts:41-50`、`window_hit_test.rs:221` | 窗口候选按面积排而不是 Z 序，会选中被遮挡的小窗；读的是实时窗口列表 | 冻结时拍窗口快照，按 Z 序命中（M9） |
| 42 | `capture.rs:119-122` | 长边硬压到 4096px，5K / 6K 屏截图变糊 | 保持原生像素（M9） |
| 43 | `RegionSelectApp:870-915`、`history_db.rs:274` | 调整选区会静默清空全部标注 | 标注存整屏坐标，导出时才裁剪（M10 已做） |
| 44 | `ScreenshotEditor:797`、`commands.rs:533-558` | 识字把未打码的原图上传智谱 | 本机 Vision，识别打码后的合成图（M10 已做，单测锁住） |
| 45 | `export.rs:115-137` | JPEG 透明区域变黑；WebP 无视质量设置 | 首版只出 PNG（M9） |
| 46 | `export.rs:245-252,349-362` | 同一秒快速保存两次，前一张被覆盖 | 重名追加序号（M9） |
| 47 | `excalidraw-layer.tsx:104-108,455-489`、`ScreenshotEditor:1186-1189` | 高亮颜色选择不生效；所有工具共用线宽；改样式不作用于选中的标注 | 样式改动作用于选中的标注（M10 已做） |
| 48 | `pin_click_through.rs:24-33`、`windows/mod.rs:4457-4461` | 钉图穿透时全局抢走 ⇧⌘P；钉图显示时抢焦点 | 不做穿透；钉图窗口不激活 App（M9） |
| 49 | `history_db.rs:234-313`、`pin_history_db.rs:206-230` | 缩略图泄漏（本机 351 个孤儿、目录 43MB）；淘汰时删掉仍开着的钉图的 PNG | 不做这两个历史 |
| 50 | `focused_window.rs:120-144` | 窗口置顶在 macOS 上是空实现，却提示「已切换」 | 不迁 |
| 51 | `files.rs`（find / open） | 文件搜索起 `mdfind` 子进程用子串 `*词*`，短词要几秒、靠看门狗强杀；每条结果 stat 判断是不是目录，碰到受保护文件夹会弹授权框 | 进程内 `NSMetadataQuery` + 词首谓词，只读 Spotlight 属性、图标按类型取（M13） |
| 52 | `file_search_filter.rs` | 排除目录默认值靠 serde default，老用户收不到新增的默认项（本机缺 8 项） | 排除规则写死在代码里，想再排除用系统 Spotlight 隐私（M13） |
| 53 | `FloatingResult/index.tsx:859-873`（PLAN 附录评审 #34 照搬） | 翻译浮窗固定时 Esc 不关，剪贴板固定时 Esc 照样关，两个图钉语义不同 | 固定只管点别处 / 失焦不收起，Esc、⌘W、再按热键一律收起；剪贴板和启动器也认 ⌘W，剪贴板 ⌘P 切换固定（2026-09-28 体检 A9） |
| 54 | `SettingsClipboardTab/index.tsx:60-68` | 「失焦时自动关闭」开关和浮层图钉是同一个值，两个入口 | 删掉设置页那一行，只留底栏图钉 / ⌘P，偏好键保留（体检 A9） |
| 55 | `config.rs:315-317` | 输入翻译默认 ⌘⇧I，别的默认键都是单 ⌥；⌘⇧ 组合常被各 App 占用 | 默认 ⌥T，只影响没改过的人（体检 A15） |
| 56 | `app_update.rs:177-227`、`WhatsNewDialog` | 更新后第一次启动自动弹设置窗（切 .regular、抢前台，开机由登录项拉起时也弹） | 刘海岛「已更新到 x」+ 摘要，不开窗（体检 A29） |
| 57 | `clipboard/suppress.rs`、`paste.rs:33-41` | 自家写剪贴板一律抑制，复制的译文、计算结果在剪贴板历史里找不到 | 本 App 生成的新文字经 `Paster.write(string:record: true)` 记进历史，历史里取出的、划词还原、面板里的色值块不记（体检 A30，mac-native §5） |
| 58 | `tray.rs:522`、`SettingsGeneralTab/index.tsx:46` | 托盘「退出」、页头「开机自启」 | 「退出 Kitty Tools」、「登录时打开」（同系统设置的叫法，体检 B50 / B51） |
| 59 | `useClipboard.ts` favorited + snippet + groupId、`ClipboardGroupManageDialog`、`clipboard-groups-db.ts:13,33` | 收藏 / 片段 / 分组三套保留并存；删分组只解除归属，组里的旧条目随后被天数上限静默删光；管理分组铅笔 + 垃圾桶 + 兼用输入框、按创建时间排、名字悄悄截到 24 字 | 分组并进收藏（命名收藏夹，归进去就是收藏），删收藏夹条目留在收藏、可 ⌘Z；键盘列表管理、拖动排序存 `position`；超过 24 字拦住不截断；取消收藏后超期的先提示、收起面板才清（体检 A1） |
| 60 | `clipboard-delete.tsx:10` | 撤销删除只有 5 秒、只能撤一层；中途弹别的提示后 ⌘Z 又一直有效；退出时不提交；待删期间再复制会多出一条 | 撤销栈，⌘Z 连撤，面板收起 / 退出时才提交；再复制同内容拿回原条目（体检 A2） |
| 61 | `useClipboard.ts:784-791,1011-1014`、`clipboard-item-note.ts` | 备注只给收藏 / 片段，取消收藏清备注；对话框说「Enter 保存，Shift+Enter 换行」 | 所有条目能写，取消收藏不清，单行 ↩ 保存（体检 A3） |
| 62 | `SettingsClipboardTab`、`clipboard-history-settings.ts`、`config.rs:828-839` | 条数 / 天数 / MB 三个旋钮；「保留文本格式」关掉就不再采集格式 | 只留「保留普通历史」时间档位 + 图片兜底；格式总是采集，改「默认粘贴为纯文本」（体检 A4 A5） |
| 63 | `clipboard-keyword-search.ts:8,105-121` | 按字段权重排序、有搜索词改平铺（分组 ↔ 平铺整批换行身份是透镜错位 bug 的根源） | 只过滤、始终按天分组（体检 A6） |
| 64 | `clipboard-snippet.ts` | 占位符只有 date / clipboard / cursor；多选合并粘贴时原生版没展开占位符（回归） | 加 time / datetime / weekday / uuid / clipboard:N；合并时展开（体检 A7 B1） |
| 65 | `useClipboard.ts:692` | ⌘C 不置顶，下次打开第一条和剪贴板对不上 | 面板开着不动，收起时置顶（体检 A8） |
| 66 | `filter.rs:7-22`、`config.rs:671-679`、`privacy_markers.rs`、`source.rs:23-66` | 排除 App 关键词子串匹配（「Code」连 Xcode 一起排除）；隐私标记只有 3 种；敏感文本只认 sk- / bearer / 卡号；来源靠轮询时的前台 App 猜 | bundle ID 精确匹配 + App 列表（旧列表迁一次）；补 5 种标记、7 种密钥格式；先读来源标记、通用剪贴板记「其他设备」（体检 A11 B4 B5 B6） |
| 67 | `image_budget.rs`、`paste.rs:209-211` | 图片预算把收藏图片也算进去，新截图一进来就被删；多选文件 ⌘C 只写第一个、粘贴逐个等 250 ms、依次粘贴顺序反、文本间没换行 | 只算普通图片、保住最新一张；全是文件一次写、一次 ⌘V，其余按复制先后、文本间补换行（体检 B2 B3） |
| 68 | `clipboard-preview-actions.ts:27`（套到了 JSON 美化上） | 「切换条目时重置」让压缩 JSON 每换一条都得再点一次「美化」 | 默认美化，一次呼出里看原文就一直原文，收起面板复位；美化结果按条目缓存（体检 A10） |
| 69 | `ClipboardItemCard/index.tsx:254-327`（原生照搬后又单写了一份 ⌘K） | 右键菜单和 ⌘K 各写一份：名字、条件对不上（带格式才有纯文本粘贴、当前分组置灰），右键缺复制为纯文本 / 打开链接 / 美化；右键「复制」复制的是全部勾选项 | 同一个 `actions(for:targets:)`，右键传被点的那条（体检 B9 B12） |
| 70 | `useClipboard.ts:589-591,605-608`（原生没带过来） | 原生按 id 选中：删除、收藏范围取消收藏、移出收藏夹后跳回第一条，连按 ⌘⌫ 删错；勾选不随搜索裁剪，批量删到看不见的条目 | `changingList`：选中挪到下一条；勾选裁成看得见的，底栏计数和批量操作只对它们（体检 B7 B8） |
| 71 | `ClipboardItemEditDialog`、`ClipboardSnippetCreateDialog` | 编辑对话框空白 / 没改动也能保存、不分情况提示丢格式；新建片段没有名称 | 空白或没改动时保存置灰；只在带格式时提示；新建片段加可选名称（存成备注）（体检 C2） |
| 72 | `clipboard_monitor.rs:43-58`、PLAN §5.2 复制即译行 | 复制即译不挑内容：网址、路径、数字、自己写的中文都弹浮窗、每个服务请求一遍；超过 32 KB 弹一个只有「原文太长」的浮窗；「与上次翻译过的文本指纹相同不触发」原生漏了；自家浮窗里 ⌘C 半句译文也被当成新原文 | 静默跳过网址、路径、纯数字 / 符号、超长、目标自动时的第一语言、刚翻过的同一段（`worthTranslating`）；自家浮层里复制的来源记本 App、不触发（体检 A12 B20） |
| 73 | `config.rs:466-467` floating_window_x/y、PLAN §5.2 浮窗行 | 浮窗总在上次的位置（双屏时要转头找） | 设置「浮窗位置」跟随鼠标（默认，光标右下 12 pt、放不下翻边）/ 上次位置；输入翻译总在上次拖到的位置；只记用户拖过的位置（体检 A13） |
| 74 | `pipeline.rs:103-125` | 输入翻译每次清空原文和结果、再按热键不收起 | 热键是开关，再打开保留上次的、原文全选，中断的卡片重跑（体检 A14） |
| 75 | PLAN §5.2 划词行「选区为空时打开空白输入面板」 | 没取到选中文字时和平时的输入翻译一模一样，看不出是没取到 | 占位换成「没取到选中的文字，可以直接输入或粘贴」+ VoiceOver 播报（体检 A16） |
| 76 | `translate-services.ts:27-36` | 智谱第二档是识图用的 glm-4.6v-flash | 换成免费纯文本的 glm-4.7-flash，读到旧值回落 glm-4-flash（体检 A17） |
| 77 | `history_db.rs:19,22`、`config.rs` default 500 | 历史保留 100–2000 五档、默认 500，列表只显示最近 200 条 | 1000 / 5000 / 不限（默认 5000），列表每页 500 条、滚到底取下一页，查询按 (revision, 搜索词, 范围, 页数) 缓存（体检 A18 B22） |
| 78 | `FloatingResult:246-249` | 开了复制即译，划词、输入、截图翻译都不再自动复制（理由「免得自己触发自己」在原生已不成立） | 只有复制即译带来、没改过的原文不自动复制（体检 A19） |
| 79 | `text_preprocess.rs` strip_translate_newlines | 「合成一段」把中日文行间插空格、两段并成一段、「State-\nOf」接成「StateOf」；截图翻译按视觉行断开送去翻，一句被拆成几截 | 翻译和识字共用 `OCR.joiningLines` / `OCR.paragraphs`：按行框间距和句末短行切段，段内按中日文 / 其它接、连字符只在小写前去掉；截图翻译总是按段、段间空一行（体检 A32） |
| 80 | `validation.rs:5`、内置智谱 max_tokens 1024 | 输出到上限被截断时按完成处理：半截写历史、自动复制、能替换原文 | 认 finish_reason = length / stop_reason = max_tokens，卡片 `.truncated`：正文照常 + 一行说明，不写历史、不自动复制、不给收藏和替换（体检 B19） |
| 81 | PLAN §5.2 翻译设置 Tab「服务列表」 | 8 个内置服务常驻列表、只能关不能删；新建 AI 服务没有厂商预设（PLAN 写了「预设照搬」但没做） | 列表只放加进来的，「+」加回内置 / 新建 AI（9 家预设 + 自定义 / Azure），删内置不确认、密钥留着（体检 B21 D15） |
| 82 | `speak-text.ts` | 收起浮窗不停朗读；声线只按语言取默认 | 收起时停；按品质挑已下载的高音质声线（体检 B23） |
| 83 | `api.rs` 百度 / 有道错误 | 错误只给码或英文原文；错误卡不分配置 / 网络，「打开设置」只到列表页 | 错误码译成中文；配置类橙卡只给「打开设置」直达服务详情页，网络 / 服务类红卡给「重试」（体检 B24 C5） |
| 84 | `launcher/mod.rs:53-56,790-822` | 空查询叫「最近使用」，其实按频率 × 新近取前 8；顺序跟着使用变，⌘1–9 对的不固定 | 改名「常用」；上面加用户自己排的「收藏」（⌘D、⌥⌘↑↓、最多 8 个），⌘1–N 固定（体检 A22 D13） |
| 85 | `launcherCalculator.ts:169,187` | % 是取模，「200*15%」「100+10%」算不出来、落到网页搜索 | % 是百分号（a ± b% = a ×（1 ± b/100）），取模用 mod（体检 A23） |
| 86 | `launcherCalculator.ts:9` | 只认 ASCII：中文输入法的全角括号、× ÷、千分位、全角数字都不算算式 | 先归一（widthInsensitive、× ✕ ÷、去千分位逗号），算式那一栏照常显示原文（体检 B32） |
| 87 | `config.rs:712-728` | 新装默认 Google、Bing、百度三个都兜底，三行做同一件事 | 只让 Google 兜底，另两个只走关键词（体检 A24） |
| 88 | `installed_apps.rs:613` | App 副标题写「应用程序」，和右侧类型「应用」重复；同名两份分不清 | 标准目录里的留空，别处的写所在位置（体检 A25） |
| 89 | `launcher/mod.rs:927-976` | 内置动作只有旧版那 6 个，截取上次区域、划词翻译并替换、暂停记录剪贴板、复制即译、钉图、关于、检查更新都搜不到；菜单和启动器各写一份 switch | 按 `HotKeyAction.sections` 生成、和菜单栏同名同序，`AppDelegate.run(_:)` 共用（体检 A26） |
| 90 | `LauncherSearchBody/index.tsx:506-509` | 一收起就清空查询，点到外面要重打 | 没执行就收起的 60 秒内再呼出保留查询和选中项、全选（体检 A27） |
| 91 | `catalog.rs:59,108` | App 目录 5 分钟过期才重扫，刚装的 App 第一次呼出搜不到 | 呼出前比较应用程序目录的修改时间，变了先重扫；5 分钟兜底保留（体检 B31） |
| 92 | `launcherClipboardCommand.ts:21-40` | 单输 cb 独占列表，以 cb 开头的 App、书签被挤掉（原生另把大小写判断弄丢了） | 单输 cb 时 cb 那一行排第一、后面照常；不分大小写（体检 B33） |
| 93 | `launcherSupplements.ts:7-30,44-60` | 网址靠顶级域白名单，docs.rs/serde、bun.sh/docs 这类不认 | 裸域名仍用白名单，后面跟 / 或 :端口 时 2–13 个字母的后缀都认（体检 B34） |
| 94 | `launcherCalculator.ts:1-30` | 计算器只出十进制、不分组，没有单位换算和进制 | 单位换算（`Measurement`，中英文单位名）、进制、千分位分组，⌘K 复制原始数字 / 别的进制；汇率 D11 没做，2026-11-04 补上（`ExchangeRates`） |
| 95 | `launcher/favicon.rs:1-30` | 网址行的网站图标联网抓取第三方服务 | 不联网：只读本机 Chrome 的 Favicons 库 + 剪贴板链接预览取到的（体检 D6） |
| 96 | `screenshot/export.rs:229,320,349` | 「另存为」存完把目录记成快速保存目录，之后 ⌘S、常驻缩略图的存储、双击打开都改存到那里；设置里选过就回不到系统截屏位置 | 另存为不改快速保存目录（存储面板自己记住上次的文件夹，同 ⌘⇧5 / CleanShot），设置 › 截图「快速保存到」显示文件夹图标 + 名字、能恢复默认（体检 A28） |

## 附录：评审处理记录

已归档到 `docs/archive/PLAN-migration.md`（方案评审的 41 条处理记录，全部采纳）。

## 附录：用户决策记录（2026-09-24）

已归档到 `docs/archive/PLAN-migration.md`（签名、公证、架构、翻译服务这些迁移期的决定，以及 2026-09-28 体检各批、第 9–13 批拍板时的用户原话和范围）。仍有效的已写进规则：Apple Development 签名、Team `HTX9F4KG39`、长期不公证（mac-native §6）；只支持 Apple 芯片（mac-native §2）。
