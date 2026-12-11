# Kitty Tools Windows 版：第四十三版方案（PLAN-v38 块 5：录屏和录音）

2026-12-11。PLAN-v38 §2 的块 5：mac 0.11.0 第 16 条录制条「GIF」开关、第 17 条在 App 里修剪首尾、第 18 条录音也能选麦克风，第 47 条里 `45c3232b` 录制那一半；
外加 PLAN-v38 §0 用户追加的「样式和布局整体对齐 mac」里块 5 那一片：录屏的选区和倒数、录制条、录音控制条、视频卡 / 录音卡、修剪窗口。

**状态：审查方在 Mac 上写的，一行没编译、没跑单测、没上机**（同 PLAN-v29–v37）。分支 `claude/win-v38-rec`（从 `claude/win-v38` `a7afdcdf` 切），交接 R224–R231，手测 3080–3134。第三轮（独立复查 36 条）改的见 §3 末尾、§7.7。
mac 读的是本地 `refs/heads/macos`（0.11.0）；路径相对 `windows/`，mac 路径省略 `macos/KittyTools/`。

## 1. 逐条对照

规模：小 = 一两天以内；中 = 一批里的一块。

| # | mac（提交） | Windows 原来 | 怎么做 | 规模 | R |
|---|---|---|---|---|---|
| 1 | **录制条「GIF」开关**（0.11.0 第 16 条 `834b2e99`，issue #73）：录制条最前面一个 GIF 开关（后面分隔线，`screenRecordGIF` 默认关、记住上次、跟着同步，设置页不重复），关 = 空心框、开 = 实心块镂出字；开着时系统声音、麦克风变灰、提示「GIF 没有声音」；录制 HUD 声音图标的位置换成只读的「GIF」小标；录满 1 分钟自动停；停下后先照常写成视频再转 GIF、转好删视频、出 GIF 卡；转不成 / 取消存成录屏 | 只有角落卡、截图历史、晾衣绳上「转成 GIF」 | **照做**：`Settings.RecordGif`（同步键 `screenRecordGIF`，进 Shared）；录制条 `BuildRecordBar` 最前面 GIF 开关 + 分隔线（`SelectionOverlayWindow.GifBadge`，录制 HUD 共用）；`RecordingHost` 开录时 GIF 就不录声音（两个开关的值不动）、1 秒一跳的计时器录满 `GifRules.MaxSeconds` 就 `StopCore(gifLimit)`；正常停 / 录满的交给 `GifService.ConvertAsync(source, note)`，转好删 MP4（GIF 的历史、卡、提示 GifService 自己出），转不成先说「没能转成 GIF · 原因」、取消只收进度，再照常 `Saved` 成录屏（同 mac）；中断的照常存录屏。帧计划照 mac（15 fps、宽不超过 960、高取偶数）；同一段一次一件事（`VideoJobs`），不同的段各转各的。不边录边编（同 mac） | 中 | R224 |
| 2 | **在 App 里修剪首尾**（第 17 条 `fcbd7975`，第七轮体检 N5）：视频卡、晾衣绳、截图历史的「修剪…」开一扇小窗（系统播放器的修剪条），原样拷贝导出成原文件旁边的「… 修剪版」（后缀不翻），记进历史，原文件不动；进度、取消、结果「0:42 → 0:15」 | 没有（MAC-DIFF：没有「修剪」） | **换成 Windows 的做法**：`Recording/VideoTrimWindow.cs`（深色普通窗口：系统播放器画面 + 自己画的修剪条——胶片条、黄色两头、白色播放头，▶ / 空格只放留下的一段；Windows 没有系统的修剪控件）；`Recording/TrimService.cs` 用 `Windows.Media.Editing`（MediaComposition + `TrimTimeFromStart/End` + `RenderToFileAsync`，按原片的编码设置和码率，**重新编码**：Media Foundation 的原样拷贝只能从关键帧开始、写不了编辑列表，§6）——同一套接口 `GifService` 已经在没打包、AOT 的这个程序里用着；命名和留下哪一段在 Core `TrimRules`（期望值照 mac 单测）；入口三处 + 晾衣绳 `ShelfCommand.Trim`（位置同 mac） | 中 | R225 |
| 3 | **录音也能选麦克风**（第 18 条 `1ac6eae9` `fbc413c0`，N8）：设置 › 录制「麦克风」挪到「保存到」下面、录屏录音共用；录音控制条计时下面一行写这一次用的麦克风；选的不在了开录时说一声 | 录音一直用系统默认的输入（`AudioRecorder` 不传设备） | **照做**：`AudioRecorder.Start` 多一个设备参数、`FellBack`；`AudioHost` 传 `RecordMicrophoneDevice`，没连着时提示「选的麦克风不在」；蓝牙的提示多一句「蓝牙耳机麦克风会变成通话音质」；`AudioDevices.NameInUseAsync`（Core `AudioEndpoints.InUse`，照 mac `microphone(chosen:connected:systemDefault:)`，系统默认的用 `MediaDevice.GetDefaultAudioCaptureId`）→ `AudioHud.SetMicrophone`；设置行挪到「保存到」下面、副标题「录屏和录音共用」、说明照 mac。mac 换成 AVCaptureSession 的那一半（文件输出的格式、委托线程）Windows 不需要：WASAPI 本来就能按端点 Id 开 | 小 | R226 |
| 4 | 录音的两个超时按醒着的时间算、开不起来时收掉事件流（`33ab5b08`） | `AudioRecorder.Start` 等 8 s、`Stop` 等 15 s | **已有**：Windows 8 起系统的等待超时不算睡着的时间（`WaitForSingleObject` 文档），.NET 的 `Join` / `ManualResetEventSlim.Wait` 落到它上面；开不起来时 `Start` 已经 `_stop.Set()` + `Join` + `Dispose`。手测 3109 合盖确认一次 | — | R227 |
| 5 | 录制倒数条不留空位、计时只留在操作条上（`00d6e777`）：倒数 `[3 秒后开始] ｜ [✕]` 比录制态短一个 ■，数完往右长出 ■；刘海岛耳朵只挂记号不走秒；菜单栏停止项只剩「■」 | 倒数条宽度跟内容（已经没有空格子），但右边线和录制态一样；顶部胶囊的录制活动走秒 | **照做**：`RecordingHud.Fit` 倒数态按「再加一个 ■」摆再让出来，数完 `HudFrame.FitWidth(growRightDip: 34)` 往右长；顶部胶囊的录制活动不走秒、暂停时换暂停记号（`NoticeActivities.RecordActivity`）；托盘本来就不写计时 | 小 | R228 |
| 6 | 录制 HUD 变宽时 ✕ 不再滑（`2e9d3cd8`） | — | **已有**：`HudFrame.FitWidth` 一次 `MoveAndResize`，没有弹簧，右边线当场不动 | — | R228 |
| 7 | `45c3232b` 录制那一半 **E14**：临时 Esc 叠成一摞，注销只拿掉自己那个（倒数一结束录音条的 Esc 不再没了）；长截图那组键里的 Esc 也进这一摞 | 录屏倒数（930）、延时截图（931）、角落卡悬停（934）、晾衣绳悬停（962）各自 `RegisterHotKey(VK_ESCAPE)`：同一个组合第二次注册不上；录音待录条根本没有 Esc（mac 0.10.1 第五轮体检 A3 没跟上） | **照做**：Core `EscapeStack`（纯数据，配单测）+ `Shell/EscapeKey.cs`（只注册一次 929，摞空才注销，`ShellRuntime` WM_HOTKEY 交给最上面那个）；录屏倒数、延时截图改走它；录音待录条挂一个（= ✕ 关闭），前台换了就放开（`HotKeyBlocker.ForegroundChanged`，mac `escapeFront`）。长截图的 Esc Windows 本来是只听不吞的钩子（`EscapeKeyWatch`），不用进摞。**角落卡、晾衣绳悬停那两处是块 4 的文件，没改**（R229 交接） | 小 | R229 |
| 8 | `45c3232b` 录制那一半 **E12**：闪退恢复暂停过的录屏（各段记录、拼好挪完才删、开机就开录的那段不当成上次没收尾） | 暂停是一个文件写到底（MAC-DIFF「录屏暂停」）；`RecoverOnStartupAsync` 先读好临时路径、恢复完只在没换成新的时才清 | **不适用 / 已有**：没有分段；「开机就开录」那条已经是对的 | — | — |
| 9 | **整体对齐：录制 HUD**（capture.md「录制 HUD」「倒数」，PLAN-v38 §0） | 文字按钮「✕ 取消」「暂停 / 继续」「✕ 放弃」「■ 停止」（橙红底）、10 的静止红点、14 号计时、橙字备注 | **照做**：`Recording/HudParts.cs` 共用件；倒数 `[3 秒后开始] ｜ [✕]`（22 号半粗数字每跳 pop、「秒后开始」12 号次要色）；录制 `[● 0:12][声音图标 / GIF] ｜ [⏸] ｜ [✕][■]`：8 的红点呼吸 1 ↔ 0.45、1.2 s，暂停换暂停记号；计时 13 号半粗、逐位滚（`TickerText` 加了半粗）、暂停变灰停住、过一小时写「1:02:03」；声音图标：录 = 强调色、不录 = 灰带斜杠、断了 = 橙带斜杠（不再出橙字备注，读屏念一句）；⏸ / ▶ 图标钮；✕ 放弃第一下变危险色、2 s 不点恢复；■ = 28 的强调色实心圆、提示写停止键；不倒数时头一小段（系统双击间隔）不认 ■；暂停时选区边框变灰、点按圈 / 按键胶囊收起；一律深色，出来时内容淡入，换态淡入淡出，宽度变化右边线钉住、左边缓过去；右边线对着录制条的右边线（靠右、居中都是） | 中 | R230 |
| 10 | **整体对齐：录音控制条**（capture.md「录音 HUD」「待录态」） | 「待录」文字 +「开始」「✕ 关闭」文字钮；录着 54 宽的一根电平条、文字钮 | **照做**：待录 `[系统声音][麦克风] ｜ [✕][●]`（图标开关，关掉唯一开着的那个时另一个自动打开）；录着 `[● 0:42 / 麦克风名][没听到声音][电平] ｜ [⏸] ｜ [✕][■]`：电平 24 根 × 2 宽、96 × 20，高按 dB（Core `RecorderRules.MeterHeight`，期望值照 mac），最新一根白往左渐淡、过 −1 dB 橙，暂停冻住变淡；每根是那一段里最响的（`AudioLevels`，照 mac `Levels`）；打开 / 开始 / 暂停 / 放弃上膛各播报一句；离底 24、从低 8 的地方升上来（同 mac），底部提示让到它上面（`NoticeHost.BottomRaise`） | 中 | R230 |
| 11 | **整体对齐：视频卡 / 录音卡 / GIF 卡**（capture.md「常驻缩略图」里视频卡那几段） | 悬停「拷贝」「打开」、右上在资源管理器中显示；没有时长；右键顺序不同 | **照做（录制卡那几支）**：常显左下时长胶囊（GIF 卡写「GIF」，11 号半粗、高 18、离角 6）、录屏中间播放记号，悬停时让出来；悬停中间「拷贝」+（录屏）「转成 GIF」，左上关闭、左下在资源管理器中显示、右下压缩（录屏）；右键「拷贝 / 共享… / 转成 GIF / 压缩 / 打开 / 修剪… / 在资源管理器中显示 / 在历史里看 ｜ 移到回收站 ｜ 关闭」，菜单从不变灰。录音卡的图是录完画的波形（`Waveform`，200 × 125）+ 左上波形记号 | 小 | R231 |
| 12 | 整体对齐：录屏的选区（record 模式的框选遮罩） | 同截图遮罩 | 归块 4（截图遮罩整套），这里只改录制条那一段（第 1 条） | — | — |

## 2. 替用户定的

1. **录成 GIF 的文件放在录屏文件夹、视频旁边**（「录屏 日期 时间.gif」，撞名往上数「… 2.gif」）：mac 放快速保存目录，但 mac 的录屏本来也在那里；Windows 录屏、截图的保存位置是分开的（MAC-DIFF），GIF 跟着录屏走。
2. **修剪重新编码**，码率照原片实际的（同压缩的算法、不打折）：Media Foundation 的原样拷贝只能从前一个关键帧开始、写不了 MP4 的编辑列表（§6）。修剪出来的卡同 mac：只有从视频卡修剪的才在角落叠一张，从历史、晾衣绳修剪的只记历史。
3. **修剪条是自己画的**，样子照 macOS 系统的修剪条（十格胶片、黄色两头、外面压暗、白色播放头）；▶ / 空格只放留下的一段，Enter 修剪、Esc 取消（同 mac 系统修剪条的键）；窗口能拉大，最小是画面 520 × 260 加修剪条。
4. **录音待录条的 Esc**：打开它那一刻的前台是别的程序时挂着，前台换走放开、换回来再挂（同 mac `escapeFront`）；前台是 Kitty 自己的窗口时不挂（Esc 归那扇窗口，同 mac 把 Esc 转给本 App 的窗口），等前台第一次换到别的程序时认它当「打开时的前台」。
5. **只留一个计时**：顶部胶囊的录制活动不走秒（同 mac 耳朵）；胶囊点开的卡片也不写时间（mac 卡片同样只有停止 / 暂停）。
6. **只录麦克风、一个输入都没有时退回录系统声音**（PLAN-v9 定的；主会话 2026-12-11 定保持），mac 是「录音失败 · 找不到麦克风」（§6）。
7. **压缩照旧全 App 一次一段**（托盘那一项只显示一个百分比，PLAN-v6）；转 GIF、修剪改成按文件（同 mac），同一段同时只做一件。

## 3. 交接（R224–R231，都是 Mac 上写的、没编译）

改动按文件：新文件 `KittyTools.Core/TrimRules.cs`、`KittyTools.Core/EscapeStack.cs`、`KittyTools.Core/Sizes.cs`、`KittyTools.Core/AudioLevels.cs`、`KittyTools/Recording/HudParts.cs`、`KittyTools/Recording/TrimService.cs`、
`KittyTools/Recording/VideoTrimWindow.cs`、`KittyTools/Recording/VideoJobs.cs`、`KittyTools/Recording/Waveform.cs`、`KittyTools/Shell/EscapeKey.cs`、`KittyTools.Tests/RecordingV43Tests.cs`；整个重写 `Recording/RecordingHud.cs`、`Recording/AudioHud.cs`；
改了 `Recording/{RecordingHost,AudioHost,AudioRecorder,AudioCaptureSet,AudioDevices,GifService,CompressionService,RecordingCountdown,RecordingFrame}.cs`、`Screenshot/{SelectionOverlayWindow,SelectionOverlayWindow.Chrome,ScreenshotCard,ScreenshotSession,ShotHistoryWindow,Clothesline,ClotheslineCard,DelayedShot}.cs`、
`Shell/{HudFrame,HotKeyBlocker,Notice,NoticeActivities,ShellRuntime}.cs`、`Shell/Ui/TickerText.cs`、`Settings/SettingsWindow.cs`（录制页两处）、`App/Settings.cs`、`Storage/SettingsSyncFields.cs`、
Core `AudioEndpoints.cs`、`ClotheslineLayout.cs`、`RecorderPlan.cs`、`SettingsIndex.cs`、`Sync/SettingsSyncMap.cs`、`L10n/L10nTable.Capture.cs`；测试 `ClotheslineTests`、`SettingsSyncTests`、`L10nTests`、`PlanV4Batch3GifTests`（GIF 的期望值换成 mac 的）。
**设置同步：Shared +1（`screenRecordGIF`，117），C 组 +0**。

### R224 录成 GIF

- **改了什么**：见 §1 第 1 条。`GifService.ConvertAsync(source, note)`：note 是进度 / 结果先说的一句（「GIF 最长 1 分钟，已自动停止」）；转不成说「没能转成 GIF · 原因」、取消只收进度，都交回 null。
  `RecordingHost.StopCore(reason, gifLimit)`：`AsGif && (reason is null || gifLimit)` 才转；`Saved(path, reason, microphoneLost, clock)` 是原来的收尾（记历史、出卡、提示），GIF 交回 null 时走它（「已保存录屏 · 文件名 · 时长」）。时长、麦克风断没断在停的那一刻取成局部变量（复查 B8）。
  录制条 `BuildRecordBar` 重写成通用的 `Toggle(name, read, write, mark, detail, needsSound)`，GIF 一换声音两颗跟着重画。
- **要先核对的**：`GifBadge` 的 `FontWeights.Black` 9 号字在 24 × 16 里放不放得下（不下就 Bold / 8.5）；镂出字用的是 `Theme.Shot.HudBackground`，录制条胶囊的底要是 `HudBackgroundStrong`，两个颜色差一点看不出来就不管。
  GIF 录满 1 分钟的计时器在 `WatchForInterruptions` 里，`queue is null` 时不建（和磁盘那个一样）。
- **要你们做**：编译；`SettingsSyncTests`（117）；手测 3080–3087；截 `shot-record-bar`（GIF 开 / 关两张）、`shot-record-hud`（GIF 小标）推 `windows-shots` 的 `0.6.0-v43/`。

### R225 修剪首尾

- **改了什么**：见 §1 第 2 条。`TrimRules`（`OutputPath` / `Kept` / `PreviewSize` / `LengthChange`，单测 `RecordingV43Tests` 照 mac 期望值）；`L10nTests.NotTranslated` 加了 `TrimRules.cs` 的「 修剪版」。
- **要先核对的**：`MediaComposition.RenderToFileAsync(file, MediaTrimmingPreference.Precise, profile)` 在没打包、AOT 下能跑（`GetThumbnailAsync` 已经在 GifService 里跑过，渲染没跑过）；进度回调报的是 0–100（文档样例是这样写的，0–1 的话进度条只到 1%，改一个系数）；
  取消（`IAsyncOperation.Cancel`）后 `await` 抛的是 `TaskCanceledException` 还是返回一个失败原因（取消一律按 `cancel.IsCancellationRequested` 认，两种都收进度）；`MediaEncodingProfile.CreateFromFileAsync` 拿到的音轨 / 帧率和原片一样；
  `VideoTrimWindow`（第三轮重写）：`MediaPlayerElement` + `MediaPlayer` 在没打包、AOT 下放得出来；胶片格 `GetThumbnailAsync(NearestKeyFrame)` 十次要多久（慢就先出灰格再补）；拖动用 `CapturePointer`，拖出窗口外照样跟；`AppWindow.ResizeClient` 按 DPI 换算对不对。
- **要你们做**：手测 3088–3097（量一段 1 分钟 1080p 的修剪要多久，写进报告）；截修剪窗口浅色 / 深色 `shot-video-trim*`；1 分钟以内的、带声音的、暂停过的录屏各剪一次，用「照片」和浏览器都放一下；剪出来开头那一帧和修剪条上选的对得上（不是前一个关键帧）。

### R226 录音选麦克风

- **改了什么**：见 §1 第 3 条。`MediaDevice.GetDefaultAudioCaptureId(AudioDeviceRole.Default)` 对的是 WASAPI 打开系统默认输入时的 `eConsole`。
- **要先核对的**：`Windows.Media.Devices.MediaDevice` 在没打包的桌面程序里能调（不能就 catch 住、名字只在选了设备时写）；控制条计时下面那一行 11 号字和 13 号计时叠起来在 40 高里不被裁（裁了就把麦克风名字那行的 `LineHeight` 再压一点）。
- **要你们做**：手测 3098–3103；蓝牙耳机（AirPods、普通蓝牙耳麦）各接一次看提示有没有第二句（枚举器名读不到时靠名字认）。

### R227 录音的两个超时（已有）

- 没改代码。**要你们做**：手测 3109（开始录音的那一秒合盖、醒来不报「没能开始录音」；停止的那一下合盖、醒来文件还在）。

### R228 倒数条不留空位、只留一个计时

- **改了什么**：`RecordingHud.Fit` / `EnterRecording`（`StopSlot` 34）、`HudFrame.FitWidth(growRightDip)`；`NoticeActivities.RecordActivity` 去掉 `Reading`、暂停时 `Glyphs.Pause`；`RecordingHost.Elapsed` / `AudioHost.Elapsed` 改成 `CapsuleActivities.Clock`（过一小时写「1:02:03」，原来「62:03」）。
- **要先核对的**：靠右和居中两种「工具栏位置」下，倒数时 ✕ 和录制条的 ✕ 对齐、数完 ■ 落在录制条的 ● 上（第三轮起两种都对着 `RecordingHud.Anchor`——录制条在屏幕上的位置）。
- **要你们做**：手测 3104–3108。

### R229 临时 Esc 一摞

- **改了什么**：见 §1 第 7 条。`RecordingCountdown.EscapeId`、`DelayedShot.EscapeId` 删了；`ShellRuntime.OnHiddenMessage` 先问 `EscapeKey.Handle`。
- **主会话并的时候要做的（块 4 的文件，我没动）**：`Screenshot/ScreenshotCard.cs`（`CloseKeyId` 934）和 `Screenshot/Clothesline.cs`（`CloseKeyId` 962）悬停时自己 `RegisterHotKey(…, 0, 0x1B)`——改成
  `_escape = EscapeKey.Push(CloseCard / 取下那一张)`、离开时 `EscapeKey.Pop(_escape)`，`HandleKey` 里去掉 Esc 那一支（Ctrl+C / Ctrl+S 两张卡不会同时挂，不用进摞）。不改的话：延时截图倒数时指针停在角落卡上，卡的 Esc 注册不上（不影响倒数）；先停在卡上再开倒数 / 录音条，后者的摞拿不到 Esc（`EscapeKey.Push` 返回 null，只能点 ✕）。
- **要你们做**：单测 `RecordingV43Tests.EscapeGoesToTheLastHolderAndRemovingOnlyDropsYourOwn`；手测 3110–3114。

### R230 录制条 / 录音控制条整体对齐 mac

- **改了什么**：见 §1 第 9、10 条。`SelectionOverlayWindow.AccentCircleButton` 从 private 改成 internal（`HudParts.Stop` / `Start` 用它）；`TickerText` 多一个 `semibold` 参数（默认不变，状态屏那处不受影响）；
  `RecordingFrame.SetRecordingPaused`（第二种染色，同长截图「对不上」变橙那一套，`SetLost` 改名 `SetTint`）。
- **要先核对的**：`HudParts.Breathe` / `Pop` 在 HUD 窗口第一次 `Show` 之前调（等 `Loaded`）；`TickerText` 在设了 `WDA_EXCLUDEFROMCAPTURE`、不激活的窗口里逐位滚得动（滚不动会退回整行文字，看日志 `ticker.cells-failed`）；
  录音条电平 50 ms 一跳的 CPU（`--hud-close-test` 之外开着录 1 分钟看任务管理器）；HUD 上的按钮 `CornerRadius 12` 悬停底画出来是圆角 12。
- **要你们做**：`--ui-snapshots` 里 `shot-record-countdown`、`shot-record-hud`、`shot-audio-pending` 重截（和 mac 的 `record-hud-*`、`shot-audio-hud-ready` 并排看），加截暂停态、放弃上膛、「没听到声音」、麦克风名字那一行；英文各一张（2725–2729 的期望要换成新的按钮名，§4 末尾）；手测 3115–3134（3120 起是第三轮加的，3135–3149 留空）。

### R231 视频卡 / 录音卡 / GIF 卡

- **改了什么**：见 §1 第 11 条，只动 `ScreenshotCard` 里录制卡那几支（截图卡的悬停、右键没动；共用的「在历史里看」那一行改成只给截图卡加，录制卡自己在第一节里加）。
- **要先核对的**：`StorageFile.Properties.GetMusicPropertiesAsync().Duration` 对我们写的 .m4a 有值；`Typography.SetNumeralAlignment(…, Tabular)` 在 `TextBlock` 上编得过、真的等宽（编不过就删掉这一句，Segoe UI Variable 的数字本来近似等宽）；录音卡的波形图（Win2D 离屏画，`Waveform.PosterAsync`）在没有 GPU 的虚拟机上画得出来；卡片 112 宽时「拷贝」「转成 GIF」两个带字胶囊放不下就只剩图标（`withText` 门槛 168 是原来两个胶囊量的）。
- **要你们做**：手测 3116–3118 那几条里的卡片部分；截 `shot-card-video`、`shot-card-audio`、`shot-card-gif`（常显 + 悬停各一张）。

### 第二轮（§7 细节核对）补的，要先核对的

- GIF 的提示字全换成 mac 的（§7 #14–#19），取消时 `NoticeHost.HideNow()`。（第二轮加的 `Source`、`Settings.TrimTempPath` 第三轮换成了 `VideoJobs`，见下。）
- `TrimService.TrimAsync(…, showCard)`；`VideoTrimWindow.ShowAsync(source, showCard)` 先查文件在不在、这一段是不是正在做别的。
- `AudioHost` 的计时器改成 1 秒一跳：录音线程没了（`AudioRecorder.Running`）→「录音意外停止」；只录麦克风、`SourcesLeft == 0` →「麦克风断开了」；磁盘照旧 10 秒看一次。
  `AudioCaptureSet.Live` 不加锁读 `List.Count`（ponytail 写了）。
- 录音待录条的 Esc：前台换走放开、换回打开时的那个前台再挂；`EscapeKey.Handle` 在 `ScrollingCapture.Active` 时什么都不做。截图遮罩拿前台时会触发一次前台变化（**核对：遮罩确实成了前台窗口**，不然录音条的 Esc 会挡住遮罩的 Esc）。
- `RecordingHost.Start` 开录屏时 `AudioHost.IsArmed` 就 `AudioHost.Stop()`（收掉待录条）。
- 提示的话全照 mac：开录不出提示；「已保存录屏 / 录音 · 文件名 · 时长」「已保存已录的部分 · 原因 · 时长」「已放弃录屏 · 没有保存」「上次录屏没有正常结束，已保存」；麦克风中途断的补「后半段没有麦克风声音」。
  **原来的 2725–2729（英文）和别处写着「录屏已保存」「正在录屏」的手测要跟着改**（主会话收 HANDTEST 时 grep 一遍）。
- `HudFrame.EnableDrag(window, surface, dropped)`：松手时交回右边线和底边；录屏条、录音条各自按屏记（这次运行有效）。`HudFrame.DisplayOf`。
- 录制条 / 待录条麦克风开关的提示「麦克风：开（名字）」是打开时列一遍设备后补上的（几十毫秒）。

### 第三轮（独立复查 36 条）改的，要先核对的

- **会编不过 / 会出错的（B1–B8）**：`RecordingFrame` 暂停那一支用错了变量（`client` → `paused`）；`TrimService` 取消的 catch 多余的 `or TaskCanceledException` 删了、改成 `when (cancel.IsCancellationRequested)`；
  录音条红点每 125 ms 重启呼吸（`HudParts.Dot` 记着上次画的是不是暂停，没变不动）；修剪窗口底下一排被裁（`AppWindow.ResizeClient` 按客户区摆）、画面被拉伸（`Stretch.Uniform`）；
  `VideoTrimWindow.ShowAsync` 每个 `await` 之后再查一次 `Opened`（等画面时又点了一次不会开两扇）；`TrimService` 在第一个 `await` 之前就登记 `VideoJobs`（连点两下不会剪两遍）；
  `RecordingHost` 停的那一刻把时长、麦克风断没断取成局部变量（转 GIF 的那几秒里下一段开录不会把它们改掉）。
- **一段视频同一时间只做一件**（`Recording/VideoJobs.cs`）：转 GIF、压缩、修剪都按文件登记，同一段再点说「这一段还没做完」；转 GIF、修剪不同的段能同时做（压缩照旧一次一段，§2 第 7 条）。
  写到一半的文件都在 `%TEMP%\kitty-video\`，启动时一个个删掉（`ShellRuntime` 启动那一段；另一份 Kitty 正写着、删不动的跳过）。
- **提示能带一张小图**（`NoticeHost.ShowWithImage`，`Shell/Notice.cs`：标题左边 32 × 32、圆角 4；`_pending` 多了一个 `Image`）：GIF「已存成 GIF」带第一帧、修剪「已修剪」带修剪版的封面。块 7 改提示时别把这个位置弄丢。
  `NoticeHost.BottomRaise`：录音条开着时底部提示往上让 72，收起时归 0。
- **录屏 HUD 对着录制条**：`ScreenshotSession.BeginRecordingSelection` 在关遮罩之前把 `SelectionOverlayWindow.RecordBarBounds()` 交给 `RecordingHud.Anchor`（只用一次）；拖过的位置照旧优先。
- **动画**：`HudParts.Appear`（内容淡入 + 录音条窗口升 8）、`HudFrame.FitWidth` 250 ms 缓出（`DispatcherQueueTimer`，`ConditionalWeakTable` 记着正在动的那一个；关窗口时先停）、红点从 0.3 pop、倒数数字只缩放。**核对**：窗口一边动一边 `MoveAndResize` 不闪（闪就把 `FitWidth` 改回一步到位，§7 #100 写回「已有」）。
- **电平**：`AudioRecorder.TakePeak()` 交出这 50 ms 里最大的那一块（`volatile float`，采集线程写、界面线程取了清），`Core/AudioLevels` 照 mac 攒成 24 根和录完画波形用的包络（最多 256 个点，`Resample` 取峰值）。
- **录音卡**：`Recording/Waveform.cs`（Win2D 离屏 200 × 125、192 dpi，画成 PNG），`ScreenshotCard.ShowFile(path, kind, poster)` 多了一个图的参数；画不出来照旧是麦克风图标。
- **录制条**：开关包了一层 `Border` 挂提示（GIF 开着时声音两颗真的禁用）；提示的第二行只留 GIF、蓝牙麦克风、显示按键（§7 #135）；麦克风蓝牙那句（`AudioDevices.InUseAsync`）打开录制条时补。
- **压缩**：临时文件挪进 `%TEMP%\kitty-video\`（原来放在原文件旁边、退出了也不清）。
- 卡片、截图历史、晾衣绳的「转成 GIF」「压缩」「修剪…」从不变灰（`ClotheslineCard` 那句 `IsEnabled` 删了），名字不带括号里的参数。

## 4. 手测（3080–3149，写法照 `HANDTEST.md`；主会话收进去）

### PLAN-v43 录制：录成 GIF、修剪、录音选麦克风、录制条对齐 mac（3080–3149）

3080. 按 Alt+R 框一块：录制条最前面是「GIF」空心框，后面一条分隔线，再是系统声音、麦克风、显示点按、显示按键，最后 ✕ ●。悬停 GIF：「录成 GIF：关」；悬停系统声音、显示点按只有一行「系统声音：开」「显示点按：关」；显示按键开着时第二行「按下的键会录进画面，要输密码先关掉」（设置里选了只显示快捷键时是「只显示快捷键，打字不进画面」）。
3081. 点 GIF：变成粉色实心块（字是镂出来的深色）、悬停「录成 GIF：开」+ 第二行「不带声音，最长 1 分钟」；系统声音、麦克风两颗变淡、点不动，悬停只写「GIF 没有声音」（悬停在变灰的钮上也出提示）。
3082. 再点 GIF 关掉：两颗声音恢复，开关的值和开 GIF 之前一样。退出截图再按 Alt+R：GIF 记着上次的状态。
3083. GIF 开着录 5 秒：录制条计时右边是一个粉色「GIF」小标（悬停「录成 GIF：不带声音，最长 1 分钟」），没有喇叭、麦克风图标；开录时不出提示（讲述人念「开始录屏，录成 GIF」）。点 ■：进度提示「正在转成 GIF… · N%」带「取消」，转好「已存成 GIF · 1.2 MB」（大小按 1000 进位）带「在资源管理器中显示」「打开」，提示左边一张 GIF 第一帧的小图；录屏文件夹里只有「录屏 … .gif」、没有 .mp4；角落出一张 GIF 卡（左下「GIF」胶囊）；截图历史里是 GIF、没有 mp4。开着「显示点按」「显示按键」时 GIF 里有点按圈和按键胶囊。设置 › 截图「截完图放哪」选晾衣绳 → 挂到绳子上；选「都不要」→ 只有提示。
3084. GIF 开着一直录：到 1:00 自己停，进度提示先写「GIF 最长 1 分钟，已自动停止 · N%」，结果提示同样先写这句。暂停 20 秒的那一段不算进 1 分钟。
3085. GIF 开着录、转的时候点「取消」：进度提示收起，接着「已保存录屏 · 录屏 … .mp4 · 0:05」（普通语气），角落是视频卡；视频卡上「转成 GIF」照常能用。把一段改了扩展名的文本当录屏转 GIF：「没能转成 GIF · 视频里没有画面」。
3086. GIF 开着录、中途锁屏：照常存成录屏（警告提示「已保存已录的部分 · <原因> · 0:12」），不转 GIF；之后视频卡上「转成 GIF」照常能用。
3087. 先在角落卡上「转成 GIF」一段 1 分钟以上的录屏（进度先写「只转前 60 秒 · N%」），转着的时候再录一段 GIF 并停下：两段各转各的，都转成 GIF（不再存成录屏）。转着的时候再点同一段的「转成 GIF」「压缩」「修剪…」：「这一段还没做完 · 文件名」（警告），菜单不变灰。
3088. 角落视频卡右键：「拷贝 / 共享… / 转成 GIF / 压缩 / 打开 / 修剪… / 在资源管理器中显示 / 在历史里看 ｜ 移到回收站 ｜ 关闭」（名字后面不带参数）。点「修剪…」：打开深色的「修剪「录屏 …」」窗口（标题不带 .mp4），任务栏多一个它的按钮；上面是画面（按比例、黑边、不拉伸），下面一排 ▶ + 修剪条（十格胶片、两头黄色把手、外面压暗）+ 取消 / 修剪，底下「拖黄色的两头选要留下的一段」；「修剪」是灰的、按 Enter 没反应、窗口不关。
3089. 拖左边的黄色把手到 0:03：画面跳到第 3 秒那一帧，底下「留下 0:xx，存成「录屏 … 修剪版.mp4」」，「修剪」能点。拖胶片中间：白色播放头跟过去、画面跟着跳。按空格 / 点 ▶：从播放头放到右边把手停住，再按一次暂停。把左把手往右拖过右把手：停在右把手那里、拖不过去，「修剪」变灰。按 Esc：窗口关掉、什么都没做。拉窗口的边：能拉大、画面跟着变大，拉小到一定程度拉不动、底下一排不被裁。
3090. 再开、两头各剪一截、按 Enter：窗口关掉，进度「正在修剪… · N%」带「取消」，好了「已修剪 · 0:42 → 0:15」带「在资源管理器中显示」「打开」和一张修剪版的封面小图（记一下 1 分钟 1080p 用了多久）；原文件还在、大小不变；修剪版用「照片」和浏览器都能放、长度对、声音对得上、第一帧是修剪条上选的那一帧；角落叠一张修剪版的视频卡（时长是剪完的），截图历史最前面是它。在修剪窗口里停 10 秒以上再按 Enter（原来那张卡早滑走了）→ 照样叠卡。
3091. 对「… 修剪版.mp4」再修剪：存成「… 修剪版 2.mp4」（不是「修剪版 修剪版」）；对「… 压缩版.mp4」修剪：「… 压缩版 修剪版.mp4」。
3092. 修剪中点「取消」：进度提示收起、不另说，文件夹里没有修剪版、没有临时文件。修剪 / 压缩 / 转 GIF 中退出 Kitty Tools（托盘「退出」）再打开：`%TEMP%\kitty-video\` 里没有剩下的文件，录屏文件夹里也没有 `.kitty-*` 文件。点窗口的关闭钮 / 「取消」/ Esc：什么都不导出、不出提示。
3093. 同一段录屏点两次「修剪…」：只有一扇窗口，第二次把它拿到前面。
3094. 把录屏文件在资源管理器里删掉、再在历史里（或卡片上）点「修剪…」：「文件已经不在了」、不开窗口；把一个改了扩展名的文本文件当 .mp4 从卡片上修剪：「这段录屏打不开」、不开窗口。正在压缩 / 转 GIF 的那一段点「修剪…」：「这一段还没做完」（警告）、不开窗口。快速连点两下「修剪…」：只开一扇。
3095. 截图历史选一段录屏：右边那一列和右键都有「修剪…」（剪刀图标）；晾衣绳上一张录屏的右键：「拷贝 / 共享… / 转成 GIF / 压缩 / 打开 / 修剪… / 在资源管理器中显示 / 在历史里看」，点修剪先收起绳子再开窗口。从这两处修剪的进历史、**不叠角落的卡**（同 mac）。录音、GIF 的卡、历史、绳子上没有「修剪…」。
3096. 正在修剪 / 压缩 / 转 GIF 时，卡片、历史、绳子上的「修剪…」「转成 GIF」「压缩」都不变灰；点正在做的那一段：「这一段还没做完」；点别的段：转 GIF、修剪照常开始，压缩说「正在压缩… · 等这一轮做完」。
3097. 英文界面：窗口标题「Trim “…”」，底下「Drag the yellow ends to choose the part to keep」，按钮「Cancel」「Trim」，结果「Trimmed」；讲述人念修剪条「Trim bar: drag either end to choose what to keep」。
3098. 设置 › 录制：「录哪个麦克风」在「保存到」下面，副标题「录屏和录音共用」，ⓘ「选的那个没接着时，这次用系统默认的输入，开录时会提示一句。录音时控制条上写着用的是哪一个。」；选单第一项「跟随系统输入」，选过、拔掉的那个写「选过的麦克风（没接着）」；插拔 USB 麦克风选单马上跟上；录制功能关着时这一行变灰；设置搜索「录音 麦克风」「话筒」找得到它，搜「GIF」「动图」「修剪」落到录制页。
3099. 选一个 USB 麦克风、录音来源选「麦克风」、按录音快捷键：待录条上麦克风钮悬停「麦克风：开（USB 麦的名字）」；点 ● → 计时下面一行小字写这个麦克风的名字（太长尾部省略，悬停看全名）；录出来的是这个麦克风的声音（对着两个麦克风分别说话确认）。录屏的录制条上麦克风开关悬停同样写它（3103）。换成蓝牙耳机的麦克风：两处的提示多第二行「蓝牙耳机麦克风会变成通话音质」。
3100. 选「跟随系统输入」：提示和小字写系统默认的那个输入；在 Windows 声音设置里换默认输入后再录：跟着换。录着时在声音设置里换默认输入（不拔）：照录原来那个、不停、名字不变。
3101. 选了 USB 麦克风后拔掉、开始录音：提示「选的麦克风不在 · 这次用系统默认的输入；设置 › 录制 里能换」，照样用默认的录，小字写默认的名字；插回去再录 → 又用 USB 的、不提示。用 USB 麦只录麦克风录 10 秒、拔掉它 → 1 秒内停止并保存，提示「已保存已录的部分 · 麦克风断开了，已自动停止 · 0:10」，文件能播。
3102. 来源「系统声音」：没有麦克风名字那一行，控制条和以前一样高。来源「两者」：有；「两者」录着时拔掉麦克风 → 不停，计时后面橙字「麦克风断开了」，停止后「已保存录音 · 文件名 · 时长 · 后半段没有麦克风声音」（警告）。
3103. 录屏（麦克风开着）选了 USB 麦克风：录的是它（和以前一样，回归）。
3104. 倒数 3 秒开录屏：倒数条是「3 秒后开始 ｜ ✕」，大的数字每秒跳一下（从小一点放大回来，不闪），✕ 和刚才录制条上的 ✕ 在同一个位置；数完内容淡换成录制态、条往右长出 ■（不是一下子跳宽），■ 落在录制条 ● 原来的位置，✕ 不动；红点从小 pop 出来。
3105. 「开始前倒数」选「不倒数」：直接是录制态，双击 ● 开始的第二下落在 ■ 上不会马上停（半秒后点 ■ 才停）。
3106. 提示显示在顶部、录屏 / 录音时：顶部胶囊的录制活动只有红色记号、不走秒；暂停时换成暂停记号；点开卡片「停止」「暂停 / 继续」照常。
3107. 录屏录过一小时：录制条计时写「1:00:00」，不是「60:00」。
3108. 「工具栏位置」选居中再录一次：倒数条、录制条的右边线对着刚才录制条的右边线、底边对齐（不是照自己的宽居中），换态时 ✕ 不动、往右长出 ■。整屏录（不框选）：HUD 在那块屏底部居中、离底 24。
3109. （R227）开始录音的那一秒合上盖子，醒来：不报「没能开始录音」，要么在录、要么干净地没开；录着时点停止的同时合盖，醒来文件还在。
3110. 延时截图（5 秒）倒数中，按录音快捷键打开录音控制条：按 Esc 关掉的是录音条（后开的那个），倒数照常。再来一次：倒数中开出录音条，等倒数结束、在截图遮罩里按 Esc 退出截图（遮罩收到 Esc，录音条不关）→ 再按 Esc → 录音条关掉。
3111. 反过来：先开录音控制条（待录），再按延时截图：Esc 先取消延时截图，再按一次 Esc 关掉录音条（原来第二个注册不上、先结束的把 Esc 带走）。
3112. 录音控制条（待录）打开后点一下记事本（前台换了）：在记事本里按 Esc 是记事本收到（控制条不关）；点回打开控制条时的那个窗口再按 Esc → 控制条关掉；控制条上的 ✕ 照样能关。从 Kitty 的设置窗（前台是设置窗）按录音快捷键打开：在设置窗里按 Esc 是设置窗收到（✕ 的提示是「关闭」、不带 Esc）；切到记事本再按 Esc → 控制条关掉。录音条开着时截图、框好后按长截图 → Esc 退出的是长截图（录音条还在）；长截图收起后再按 Esc → 录音条关掉。待录时按 Alt+R 录屏 → 真开始录屏的那一刻录音条收掉。
3113. 录屏倒数中按 Esc：取消，不出提示（讲述人念「已取消」；倒数开始时念「3 秒后开始录屏，按 Esc 取消」）；倒数结束后在别的程序里按 Esc 照常给那个程序。
3114. 讲述人开着：录音控制条打开时念「录音控制条已打开，点「开始录音」开始」（设了录音快捷键时带键）。
3115. 录屏录制态：左边 8 的红点一明一暗（约 1.2 秒一次，暂停 / 继续之外不会时快时慢）、计时数字往上滚（不是整行闪）；点 ⏸：红点淡换成灰的暂停记号、计时变灰停住、选区边框变灰、⏸ 变 ▶（悬停「继续录屏」）、点按圈 / 按键胶囊不再出；点 ▶ 恢复。系统「动画效果」关掉时红点不闪、数字直接换、宽度一步到位。浅色外观下 HUD 照样是深色的，悬停按钮是一圈浅色的底。
3116. 点 ✕：图标变红、悬停「再点一次放弃，不会保存」，2 秒内再点放弃（提示「已放弃录屏 · 没有保存」）；不点的话 2 秒后变回白色。■ 是粉色实心圆、和 ✕ 隔 4，悬停「停止并保存（Alt+R）」；正常停：「已保存录屏 · 文件名 · 0:12」。声音图标：开 = 粉色、关 = 灰色带斜杠；录着时拔掉麦克风：麦克风图标变橙色带斜杠、讲述人念那句，不出橙字，停止后提示补「后半段没有麦克风声音」（警告）。录一个窗口、中途关掉它：「已保存已录的部分 · 录的窗口关了，已自动停止 · 0:08」；锁屏：「… · 锁屏时已自动停止 · …」。把录制条拖到别处、停掉再录同一块屏 → 出在拖到的地方（右边线、底边对齐）；换一块屏 → 照常摆；重开 Kitty Tools 后不记得（同 mac：这次运行有效）。录音条同样，两者分开记。
3117. 录音控制条待录：「系统声音」「麦克风」两个图标开关 ｜ ✕ ●；控制条从低一点的地方升上来、内容淡入；把唯一开着的麦克风关掉：系统声音自动打开（讲述人念「系统声音：开，麦克风：关」）。点 ●：原地淡换成录着（右边线不动），开录不另出提示；电平是 24 根细竖条、最新的在右边、说话时一跳一跳（短促的拍手也能看到一根冒尖），大声到顶时最右那根变橙；⏸ 暂停时竖条冻住变淡、念「已暂停」。放弃：「已放弃录音 · 没有保存」。控制条离屏幕底 24；这时出的底部提示在控制条上面、不盖住它，控制条收起后提示回到原来的高度。上次闪退留下的录音 / 录屏，下次打开：「上次录音（录屏）没有正常结束，已保存」。
3118. 角落卡：视频卡常显左下时长（如「0:42」，数字等宽）和中间播放记号（28 的深色圆、一圈细描边；矮卡 22），悬停时这两样淡掉、出现「拷贝」「转成 GIF」和左上 ✕、左下文件夹、右下压缩三个圆钮；录音卡的图是这一段的波形（说话处高、静音处平），左上一枚波形记号，左下时长；GIF 卡左下「GIF」。双击照常打开。
3119. 英文界面截一遍录制条、录音条（待录 / 录着 / 暂停 / 上膛）、卡片：没有截断；按钮的读屏名是英文（「Pause Screen Recording」「Stop and Save (Alt+R)」……），整条叫「Screen recording control bar」「Audio control bar」。

3120. 讲述人开着：录屏 HUD 整条念「录屏控制」、帮助文字「已录 0:12」；录音条「录音控制」；按钮念「停止并保存」「放弃录制」「关闭」，没有「（点两下）」。
3121. GIF 的文件：15 帧 / 秒（浏览器里放着顺）、宽不超过 960（2560 宽的屏整屏录出来是 960 宽、高是偶数）、最后一帧停住不跳回第一帧之前就结束（同一段转两次：第二个是「录屏 … 2.gif」，不覆盖）。
3122. GIF 开着录、转的时候托盘「退出」：再打开 Kitty Tools →「上次录屏没有正常结束，已保存 · 录屏 … .mp4」，录屏文件夹里没有半截的 .gif。
3123. 压缩一段：进度「正在压缩… · N%」带「取消」，好了「已压缩 · 121.8 MB → 29.3 MB」（按 1000 进位）；取消：进度收起、不另说；压缩中录屏文件夹里看不到临时文件。
3124. 把 Windows 切到浅色：录制条（截图工具栏那一排）照旧；录屏 HUD、录音条、修剪窗口都是深色的。
3125. 录屏录过 10 分钟、1 小时：计时变宽的那一下右边线不动、左边缓过去（不是整条一跳）。
3126. 录音时出一条底部提示（比如拔掉麦克风）：提示在录音条上面；录音条停掉后，下一条提示回到原来离底的位置。
3127. 卡片右键、截图历史、晾衣绳上一张录屏的菜单：「转成 GIF」「压缩」「修剪…」任何时候都能点（不变灰）。
3128. 修剪一段 2 分钟的录屏：胶片格一两秒内都出来（慢的话先是深灰的底）；拖把手时画面跟得上；窗口拉到最大，修剪条跟着变长、胶片格不变形。
3129. 两段不同的录屏同时修剪（先开一扇修剪窗口按 Enter，再开另一段的按 Enter）：两段都剪出来，各自有结果提示；同一段剪着时再点「修剪…」：「这一段还没做完」。
3130. 录屏结束出的视频卡、修剪 / 转 GIF 的结果提示，用讲述人看：小图不念（只念标题和详情）。
3131. 录音来源「两者」、开着蓝牙耳机录：待录条麦克风钮悬停有那句「蓝牙耳机麦克风会变成通话音质」；录屏的录制条上也有。没接蓝牙的时候没有。
3132. 只录麦克风、电脑上一个输入都没有（禁用所有录音设备）：照旧退回录系统声音并提示「这段录音不带麦克风」（Windows 的做法，MAC-DIFF）。
3133. 延时截图倒数时指针停在角落卡上（块 4 没并进 Esc 摞之前）：倒数照常，Esc 取消的是倒数；块 4 并了之后再走一遍 3110–3112。
3134. 英文界面：GIF 结果「Saved as GIF · 1.2 MB」，压缩「Compressed · 121.8 MB → 29.3 MB」，「This one isn’t finished yet」，中断原因「Stopped automatically because the recorded window closed」。

（原来的 2725、2727 写的是「✕ Discard / Pause / ■ Stop」「Ready」「Start」这些文字按钮，换成 3116、3117、3119。）

## 5. 更新日志建议（0.6.0）

- feat · 录制 · 录制条最前面多了「GIF」开关：开着录，停下自动转成 GIF（不带声音，最长 1 分钟）。 / Recording: A GIF switch at the front of the recording bar records straight to a GIF when you stop (no sound, up to 1 minute).
- feat · 录制 · 录屏能在 Kitty Tools 里修剪首尾：视频卡、截图历史、晾衣绳里点「修剪…」，存成原文件旁边的「修剪版」。 / Recording: Trim the start and end of a screen recording right in Kitty Tools: choose Trim… on the video card, in screenshot history, or on the clothesline; it’s saved as a “trimmed” copy next to the original.
- feat · 录制 · 录音也能选麦克风（设置 › 录制，录屏和录音共用），录音控制条上写着用的是哪一个。 / Recording: Audio recording can use a chosen microphone too (Settings › Recording, shared with screen recording), and the control bar shows which one is in use.
- ui · 录制 · 录屏条、录音控制条换成和 Mac 版一样的样子：图标按钮、会呼吸的红点、滚动的计时、24 根电平竖条；倒数条不再多出一格；顶部胶囊不再重复走秒；录音卡显示这一段的波形。 / Recording: The recording and audio control bars now match the Mac version: icon buttons, a breathing red dot, a rolling timer, and a 24-bar level meter; the countdown bar no longer has an empty slot, the top capsule no longer repeats the timer, and audio cards show the recording’s waveform.
- perf · 录制 · 转 GIF 改成每秒 15 帧、宽不超过 960，更顺；不同的录屏能同时转 GIF、修剪。 / Recording: GIFs are now 15 fps and up to 960 wide, so they play more smoothly, and different recordings can be converted or trimmed at the same time.
- fix · 录制 · 延时截图倒数和录音控制条同时开着时，Esc 不再互相抢；录音控制条也能按 Esc 关掉。 / Recording: Esc no longer conflicts between the delayed-screenshot countdown and the audio control bar, and Esc now closes the audio control bar.

## 6. `MAC-DIFF.md` 要加 / 要改 / 要删的

**要删 / 改**：
- 「录屏暂停」那条末尾「录制条上是文字按钮「暂停 / 继续」，同录音的控制条」——删掉（PLAN-v43 换成 ⏸ / ▶ 图标钮，同 mac）。
- 「**录制**：倒数时选区边框不走蚂蚁线、录制中不呼吸发光，是静止的实线」改成：「倒数时选区边框不走蚂蚁线、录制中不呼吸发光、暂停时是灰色实线不是虚线：边框是四条细窗口、每条只能整条填一种颜色（PLAN-v9 R6），
  透明的大窗口在这台用户的机器上是白的，画不了虚线和发光；暂停变灰做了（PLAN-v43）」。
- 「PLAN-v35 的长期例外 · 晾衣绳 · 菜单」里「没有 mac 的「修剪」「转文字」」改成「没有 mac 的「转文字」」。

**要加**（「PLAN-v43 的长期例外」一节）：
- **修剪**：修剪条是自己画的（样子照系统的：胶片条、黄色两头、白色播放头，能边放边看），不是系统控件——Windows 没有对应的系统控件；
  导出**重新编码**一遍（码率照原片），mac 是原样拷贝：Media Foundation 的原样拷贝只能从前一个关键帧开始、写不了 MP4 的编辑列表，剪出来开头会多出最多一个关键帧间隔；
  结果提示的封面是修剪版第 0.5 秒那一帧（同截图历史），mac 是最后一帧。
- **录成 GIF**：GIF 存在录屏文件夹、视频旁边（Windows 录屏和截图的位置本来分开）。
- **压缩**：全 App 一次一段（托盘那一项只显示一个百分比，PLAN-v6）；转 GIF、修剪同 mac 按文件。
- **录制 HUD、录音控制条**：圆角是 DWM 画的 8（mac 16）：透明的窗口在用户机器上是白的，圆角只能交给系统（同所有 HUD）；计时是 Segoe UI Variable 半粗等宽数字（mac SF Pro Rounded，Windows 上没有）；
  图标是 Segoe Fluent（同全 App）；出来时只有内容淡入、录音条从低 8 的地方升上来，没有 0.94 → 1 的缩放、窗口本身不淡（不透明的 DWM 窗口，内容缩放会露出窗口底色，整窗淡入要分层窗口）；
  断了一路声音时不在录制条上写橙字（同 mac），改成图标变橙 + 读屏念一句。
- **录音待录条的 Esc**：前台是 Kitty 自己的窗口时不挂、等前台第一次换到别的程序时认它（mac 把 Esc 转给本 App 的窗口；Windows 的全局热键做不到转交）。
- **只录麦克风、一个输入都没有**：退回录系统声音、提示「这段录音不带麦克风」（PLAN-v9 定的，主会话 2026-12-11 定保持），mac 是「录音失败 · 找不到麦克风」、不留文件。
- **顶部胶囊的录制活动**不走秒（同 mac 0.11.0 的耳朵，「只留一个计时」）——从「PLAN-v34 顶部胶囊的活动」那条里「右边的数字不滚、不等宽」去掉录制的说法。

- **第三轮复查后还不跟的**（§7）：#20 GIF 的位置、#40 修剪重编码、#71 没有输入时退回系统声音、#90 暂停边框不是虚线、#103 出现时没有缩放、#119 字体、#120 圆角、#146 压缩一次一段——原因都在上面。
  第二轮写的「结果提示没有封面」「不认蓝牙」「HUD 不淡入」「居中时 HUD 照自己的宽」「录音卡没有波形」「电平取那一刻」「录音条离底 70」「GIF 开着时声音只变淡」这一轮都做了，MAC-DIFF 里不用写。
- **要主会话 / 用户定的**（§7「留」）：设置 › 录制「录哪个麦克风」等块 6 拿掉录屏那一节的「麦克风」开关后改名「麦克风」；压缩版的卡照旧有「压缩」（PLAN-v35 的例外）。

没做成 / 留给别的块：角落卡、晾衣绳悬停时的 Esc 进摞（R229，块 4 的文件）；录屏选区（record 模式的框选遮罩）整体对齐归块 4；截图历史右边那一列里录屏几项的顺序（mac：打开、拷贝、共享、转成 GIF、压缩、修剪、在访达中显示）归块 4；
录制条那几颗钮悬停底的圆角（mac 12，Windows 截图工具栏整排是 4）跟着块 4 的工具栏一起改；角落卡拷贝后的提示带缩略图（#133）可以用这一块加的 `NoticeHost.ShowWithImage`。

## 7. 细节核对表（2026-12-11 第二轮：逐个读 mac 提交的 diff 和 mac `HANDTEST.md`「录成 GIF」1–14、「第七轮体检手测」26–30 / 79–84 / 98–108、「变宽变高时内容先换」1）

状态：**第一轮** = 第一次提交 `a923a4a5` 就做了；**补** = 第二轮核对出来、`204e53a4` 补的；**三轮** = 独立复查 36 条里查出来、第三轮提交改的（原来是别的状态的写在行里）；**已有** = Windows 原来就这样；**不跟** = 后面写了做不到的原因；**留** = 归别的块 / 要主会话定。
路径相对 `windows/`；第三轮动过的行写的是第三轮提交时的行号，别的行是第二轮的。mac 路径省略 `macos/KittyTools/`。

### 7.1 录成 GIF（`834b2e99`）

| # | mac（提交 / 文件） | Windows（文件:行，或「不跟：原因」） | 状态 |
|---|---|---|---|
| 1 | 偏好 `screenRecordGIF` 默认关、记住上次、注册默认值（跟着导出和同步），设置页不重复（`Storage/Prefs.swift`） | `KittyTools/App/Settings.cs:462`、`KittyTools.Core/Sync/SettingsSyncMap.cs:225`（Shared）、`Storage/SettingsSyncFields.cs`；设置页没有这一行 | 第一轮 |
| 2 | 录制条最前面「GIF」、后面一条分隔线，再是声音、麦克风、点按、按键 ｜ ✕ ●（`Screenshot/EditorToolbar.swift` RecordBar.Item 顺序） | `KittyTools/Screenshot/SelectionOverlayWindow.cs:2931`（GIF）、`:2933`（分隔线） | 第一轮 |
| 3 | GIF 图：24 × 16、圆角 4、9 号 rounded heavy「GIF」；关 = 1.5 空心框 HUD 字色，开 = 强调色实心、字镂空（`gifBadge`） | `SelectionOverlayWindow.cs:2964` `GifBadge`（Segoe UI Black 9 号；镂空用栏的底色画字） | 第一轮 |
| 4 | 提示「录成 GIF：关」/「录成 GIF：开\n不带声音，最长 1 分钟」 | `SelectionOverlayWindow.cs:2889` 起 `State()` + `detail`（`{0}：开`/`{0}：关` + 第二行） | 第一轮 |
| 5 | 开着时系统声音、麦克风（、边录边出字）禁用 0.35，照原样画开 / 关，提示只说「GIF 没有声音」；它们的值不动 | `SelectionOverlayWindow.cs:2899`、`:2903`：真的禁用（`IsEnabled = false`）、0.35，提示挂在外面一层 `Border` 上（WinUI 禁用的钮自己不出提示），值不动（复查 C9；第二轮是只变淡、点了只念一句） | 三轮 |
| 6 | 点 GIF 时声音两颗跟着重画、读屏播报新状态 | `SelectionOverlayWindow.cs` `Toggle` 点击里 `foreach (apply)` + `Announce(State())` | 第一轮 |
| 7 | 截图里按 R 切成录屏，录制条的 GIF 和 ⌥R 时一样 | `SelectionOverlayWindow.Chrome.cs` `BecomeRecorder` → `BuildToolbar` → `BuildRecordBar`（同一个函数） | 已有 |
| 8 | 开着 GIF 这次不录声音、不问麦克风授权（`ScreenRecorder.Options`） | `KittyTools/Recording/RecordingHost.cs:194`（`systemSound` / `microphone` 带 `!gif`） | 第一轮 |
| 9 | 录制 HUD：声音图标的位置换成只读「GIF」小标，强调色、28 × 32 + 右边 4，提示「录成 GIF：不带声音，最长 1 分钟」，点在上面算拖 | `KittyTools/Recording/RecordingHud.cs:145`（不是按钮，拖动照常） | 第一轮 |
| 10 | 录满 1 分钟自动停（`Reason.gifLimit`），暂停的时间不算 | `RecordingHost.cs:339`（1 秒一跳，`ElapsedMs` 不算暂停） | 第一轮 |
| 11 | 正常停 / 录满、一个文件 → 转 GIF；中断、失败的照常存录屏（`holdsForGIF`） | `RecordingHost.cs:406` | 第一轮 |
| 12 | 转好删录像、记历史、按「截完图放哪」出 GIF 卡 / 挂绳子 / 都不要（`landGIF`） | `RecordingHost.cs:416` + `GifService`（`ShotHistory.RecordFileAsync`、`ScreenshotCard.ShowFile` 认「截完图放哪」） | 第一轮 |
| 13 | 转不成 / 取消 → 录像照常存进去、出视频卡（`saveRecording`）：转不成先出「没能转成 GIF · 原因」，取消只收进度；然后照常「已保存录屏 · 文件名 · 时长」 | `RecordingHost.cs:423`（`ConvertAsync` 交回 null → `Saved(video, null, false, clock)`）、`GifService.cs:134`、`:140`（复查 A8：第二轮是「已保存录屏 · 没有转成 GIF，存成了录屏」） | 三轮 |
| 14 | 进度「正在转成 GIF…」带「取消」，详情百分比；录满的先说「GIF 最长 1 分钟，已自动停止」 | `KittyTools/Recording/GifService.cs:59`（标题原来是「正在转 GIF」、详情「10 fps，长边 800 · N%」） | 补 |
| 15 | 超过 60 秒的视频卡「转成 GIF」：详情先说「只转前 60 秒」 | `GifService.cs:73` | 补 |
| 16 | 结果「已存成 GIF」+ 大小（`byteCount(.file)`），录满的先说那句；岛上带 GIF 的封面 | `GifService.cs:127`：大小 `KittyTools.Core/Sizes.cs`（按 1000 进位、「29.3 MB」「512 KB」，同 `ByteCountFormatter` 的 .file）；提示左边 32 × 32 的第一帧（`NoticeHost.ShowWithImage`、`VideoJobs.PosterAsync`，复查 C11） | 三轮 |
| 17 | 转不成「没能转成 GIF」+ 原因 | `GifService.cs:140`（原来「没能转 GIF」） | 补 |
| 18 | 取消：进度收起，不另出提示，录像照常存 | `GifService.cs:134` `NoticeHost.HideNow` → 录屏照常存（#13） | 三轮 |
| 19 | 同一段正在转 / 压缩 / 修剪时再点：「这一段还没做完」；不同的段各转各的 | `KittyTools/Recording/VideoJobs.cs:24`（按文件登记；`GifService.cs:43`。复查 A3 / C5：第二轮是全 App 一次一段、别的段说「等这一轮做完」、录完的 GIF 碰上就存成录屏） | 三轮 |
| 20 | GIF 存在快速保存目录「录屏 <开录时刻>.gif」 | **不跟**：存在录屏文件夹、视频旁边（`GifRules.OutputPath`）：Windows 录屏和截图的保存位置本来分开（MAC-DIFF），GIF 跟着录屏（§2 第 1 条） | 不跟 |
| 21 | 停下后不飞最后一帧 | Windows 本来就不飞（0.1.0 用户定，角落卡直接淡入） | 已有 |
| 22 | 开着 GIF 时显示点按、显示按键照常画进画面 | `RecordingHost.cs`（`InputHooks` 照开，只认 `RecordClicks` / `RecordKeys`） | 已有 |
| 23 | 英文「Record as GIF: Off」「GIFs don’t have sound」「Stopped automatically: GIFs can be up to 1 minute long」 | `KittyTools.Core/L10n/L10nTable.Capture.cs:339` 起；`{0}：关` 已有 | 第一轮 |
| 24 | 设置搜索：录制页加「GIF、动图」（mac 第七轮体检 S1） | `KittyTools/Settings/SettingsWindow.cs:184`（PageKeywords，加了「修剪、剪辑」） | 补 |

### 7.2 修剪首尾（`fcbd7975`）

| # | mac（提交 / 文件） | Windows（文件:行，或「不跟：原因」） | 状态 |
|---|---|---|---|
| 25 | 视频卡、晾衣绳、截图历史（右边那一列和右键）「修剪…」，三处同名；录音、GIF 没有 | 卡 `KittyTools/Screenshot/ScreenshotCard.cs:843`；历史 `ShotHistoryWindow.cs:732`（剪刀 `Glyphs.Cut`，右边那一列和右键共用 `Actions`）；绳子 `KittyTools.Core/ClotheslineLayout.cs:173`、`Screenshot/Clothesline.cs:487` | 第一轮 |
| 26 | 晾衣绳菜单里在「打开」后面、「在访达中显示」前面 | `ClotheslineLayout.cs:173`、`KittyTools.Tests/ClotheslineTests.cs` | 第一轮 |
| 27 | 视频卡右键顺序「拷贝 / 共享… / 转成 GIF / 压缩 / 打开 / 修剪… / 在访达中显示 / 在历史里看 ｜ 移到废纸篓 ｜ 关闭」 | `ScreenshotCard.cs:830` | 第一轮 |
| 28 | 「修剪…」「转成 GIF」「压缩」三处菜单从不变灰；这一段正在做别的时点了说「这一段还没做完」（`VideoJob`） | 卡 `ScreenshotCard.cs`、历史 `ShotHistoryWindow.cs`、绳子 `ClotheslineCard.cs`（`IsEnabled` 那几句删了）；`VideoTrimWindow.cs:236`、`VideoJobs.TryBegin`（复查 A3：第二轮把「修剪…」在修剪时置灰，mac 没有这条） | 三轮 |
| 29 | 普通窗口、进程序坞，关掉时收 | `KittyTools/Recording/VideoTrimWindow.cs`（`Window`，任务栏有按钮） | 第一轮 |
| 30 | 标题「修剪「文件名」」，**不带扩展名** | `VideoTrimWindow.cs:87`（第一轮带了 .mp4） | 补 |
| 31 | 窗口按画面比例缩进 800 × 500、不放大、不小于 520 × 260 | `VideoTrimWindow.cs:188` → `KittyTools.Core/TrimRules.cs`（单测照 mac） | 第一轮 |
| 32 | 打开就是系统的修剪条（胶片条、黄色两头），拖两头选；能边放边看 | `VideoTrimWindow.cs`：系统播放器画面（`MediaPlayerElement`）+ 自己画的修剪条——十格胶片（按画面比例取帧）、黄色 12 宽的两头和 3 宽的框、外面压暗、白色播放头；拖两头 / 拖中间、▶ 只放留下的一段（复查 C2；第二轮是一帧画面 + 两条滑块）。**不跟的只有「是系统控件」本身**（Windows 没有） | 三轮 |
| 33 | ↩ 修剪、Esc 取消、空格播放 / 暂停；两头都没动时「修剪」灰、↩ 没反应、窗口不关 | `VideoTrimWindow.cs:452` 起（Esc / Enter / Space）、`:443`（底下那句和灰） | 三轮 |
| 34 | 留下哪一段：夹进整段，两头都没动、剩下不到 1/60 秒当没剪（`kept`） | `TrimRules.cs:50`（单测照 mac） | 第一轮 |
| 35 | 点关闭钮、取消、Esc：什么都不导出、不出提示 | `VideoTrimWindow.cs`（`Close` 不导出） | 第一轮 |
| 36 | 同一个文件再点只把开着的那扇拿到前面 | `VideoTrimWindow.cs:224`；等画面的那几百毫秒里再点也认得（`:254`，复查 B6） | 三轮 |
| 37 | 文件不在了：「文件已经不在了」，不开窗口 | `VideoTrimWindow.cs:230`（卡、绳子那条路原来说「这段录屏打不开」）；历史那条路 `ShotHistoryWindow.cs` 原来就是 | 补 |
| 38 | 打不开、没画面、时长 0：「这段录屏打不开」，不开窗口 | `VideoTrimWindow.cs:270` | 第一轮 |
| 39 | 这一段正在压缩 / 转 GIF：「这一段还没做完」（警告），不开窗口 | `VideoTrimWindow.cs:236`（`VideoJobs.IsBusy`，复查 A13：第二轮是普通语气） | 三轮 |
| 40 | 导出：原样拷贝（不重新编码） | **不跟**：`TrimService.cs` 用 `MediaComposition.RenderToFileAsync` 重新编码、码率照原片。Media Foundation 的原样拷贝只能从前一个关键帧开始、也写不了 MP4 的编辑列表，剪出来开头会多出最多一个关键帧间隔；mac 的原样拷贝靠编辑列表精确到帧（复查 C1：第二轮写的「编辑接口只给渲染」不准，改成这个原因） | 不跟 |
| 41 | 容器照原扩展名 | `TrimService.cs`（临时名带原扩展名，编码设置 `CreateFromFileAsync` 照原片） | 第一轮 |
| 42 | 先写隐藏的临时名、做完再改名；改名时被占了再起一个、不覆盖 | `TrimService.cs:42`（临时文件在 `%TEMP%\kitty-video\`，录屏文件夹里看不见，复查 A13）、`:112`（`File.Move` 不覆盖，名字是 `TrimRules.OutputPath` 起好的空名字） | 三轮 |
| 43 | 临时路径记下来，中途退出的下次启动删 | `VideoJobs.cs:45` `CleanUpOnStartup`（`%TEMP%\kitty-video\` 里的一个个删、删不动的跳过，转 GIF、压缩、修剪共用）、`Shell/ShellRuntime.cs:238`；第二轮的 `Settings.TrimTempPath` 删了 | 三轮 |
| 44 | 存在原文件旁边「<原名> 修剪版.<扩展名>」，后缀不翻；修剪版再剪不叠后缀（「… 修剪版 2」）；压缩版剪出来带「 压缩版」 | `TrimRules.cs:8`、`:26`（单测照 mac）；`KittyTools.Tests/L10nTests.cs:375`（不翻） | 第一轮 |
| 45 | 进度「正在修剪…」带「取消」、百分比 | `TrimService.cs:59` | 第一轮 |
| 46 | 取消：进度收起，不另说、不留文件 | `TrimService.cs:134`（第一轮出了「已取消修剪」）；取消在等编码设置的那一下也认（复查 B7） | 补 |
| 47 | 结果「已修剪」+「0:42 → 0:15」+「在访达中显示」「打开」 | `TrimService.cs:122`（第一轮后面还跟了文件名，去掉了） | 补 |
| 48 | 结果岛封面是修剪版的最后一帧 | `TrimService.cs:122`（`NoticeHost.ShowWithImage` + `VideoJobs.PosterAsync`）：封面是修剪版第 0.5 秒那一帧（同截图历史的封面 `ShotHistory.VideoPosterAsync`），不是最后一帧（复查 C11；第二轮写的「提示没有放图的位置」这一轮补上了） | 三轮 |
| 49 | 从视频卡修剪的在角落叠一张修剪版的卡（不靠原来那张卡还在）；从历史、晾衣绳修剪的不叠，都记进历史 | `TrimService.cs:116`（`showCard`）、`ScreenshotCard.cs`（`showCard: true`）；§2 那句「不管从哪点的都出卡」改掉了（复查 A16） | 补 |
| 50 | 失败「没能修剪」 | `TrimService.cs:97` 起 | 第一轮 |
| 51 | 「用 QuickTime Player 修剪」删掉 | Windows 原来就没有 | 已有 |
| 52 | 压缩版的卡没有「压缩」 | **留**：Windows 压缩版的卡、历史照样给「压缩」（PLAN-v35 起的长期例外，MAC-DIFF「晾衣绳 · 菜单」），这一块不动 | 留 |
| 53 | 英文「Trim…」「Trim “…”」「Trimming…」「Trimmed」「This recording can’t be opened」 | `L10nTable.Capture.cs:339` 起 | 第一轮 |

### 7.3 录音选麦克风（`1ac6eae9` `fbc413c0`）

| # | mac（提交 / 文件） | Windows（文件:行，或「不跟：原因」） | 状态 |
|---|---|---|---|
| 54 | 设置 › 录制「麦克风」挪到「保存到」下面、两节之上，录屏录音共用；偏好键不改名、不导出不同步 | `SettingsWindow.cs:3794`（挪位置）；键 `RecordMicrophoneDevice` 不变、不在同步表里 | 第一轮 |
| 55 | 副标题「录屏和录音共用」；ⓘ「选的那个没接着时，这次用系统默认的输入，刘海上会说一声。录音时控制条上写着用的是哪一个。」 | `SettingsWindow.cs:3365`（「刘海上会说一声」换成「开录时会提示一句」，Windows 没有刘海；第一轮写的「没连着」改成 mac 的「没接着」） | 补 |
| 56 | 行名「麦克风」 | **留**：Windows 叫「录哪个麦克风」——录屏那一节还有一行「麦克风」开关（mac 只在录制条上，MAC-DIFF「设置 › 录制」那条归块 6）；块 6 拿掉那行开关后改成「麦克风」 | 留 |
| 57 | 选单第一项「跟随系统输入」 | `SettingsWindow.cs:3346`（原来「跟随系统」） | 补 |
| 58 | 选过、拔了的「选过的麦克风（没接着）」 | `SettingsWindow.cs:3350`（原来「没连着」） | 补 |
| 59 | 插拔 USB 麦克风选单马上跟上 | `SettingsWindow.cs:3342` 起（PLAN-v26 V3 的设备监听） | 已有 |
| 60 | 录制功能关着时这一行变灰，「保存到」照常 | `SettingsWindow.cs:3794`（这一行没包 `Ungated`，「保存到」包了） | 已有 |
| 61 | 搜索词「输入,话筒,录音」 | `KittyTools.Core/SettingsIndex.cs:386`（「麦克风,输入,设备,录音,耳机,话筒」） | 第一轮 |
| 62 | 用哪个：选的那个接着就用它，没选、不在了是系统默认的输入；纯函数配单测 | `KittyTools.Core/AudioEndpoints.cs:40`（单测照 mac）；录音按它开 `KittyTools/Recording/AudioRecorder.cs:130`、`AudioHost.cs:149` | 第一轮 |
| 63 | 选的不在了：开录时「选的麦克风不在 · 这次用系统默认的输入；设置 › 录制 里能换」 | 录音 `AudioHost.cs:200`、录屏 `RecordingHud.cs:369`，第二行 `AudioCaptureSet.cs:47`（原来「选的麦克风没连着，用的是系统默认的」） | 补 |
| 64 | 录音控制条计时下面一行 11 号次要色写这一次用的麦克风，和计时的字左对齐，最宽 160 尾部截断，高度不变、右边线不动；只录系统声音时没有 | `AudioHud.cs:126`、`:320`、`AudioHost.cs:211`、`AudioDevices.cs:37` | 第一轮 |
| 65 | 录制条、录音待录条上麦克风开关的提示写这一次会用的那个「麦克风：开（名字）」 | 录制条 `SelectionOverlayWindow.cs:2940`、待录条 `AudioHud.cs:467`（列设备后补） | 补 |
| 66 | 蓝牙输入时提示多一句「蓝牙耳机麦克风会变成通话音质」 | `AudioDevices.cs:42` `InUseAsync`（枚举器名 `BTHENUM` / `BTHHFENUM`，读不到时看名字里有没有「Hands-Free」「Bluetooth」「蓝牙」「免提」）；录制条 `SelectionOverlayWindow.cs:2954`、待录条 `AudioHud.cs:477`（复查 C8；第二轮没做） | 三轮 |
| 67 | 录着时拔掉选的那个（只录麦克风）：停止并保存，「麦克风断开了」 | `AudioHost.cs:327`（每秒看还在采几路，原因写「麦克风断开了，已自动停止」；原来接着录静音） | 补 |
| 68 | 没人叫停却停了：「录音意外停止」，已录的照存 | `AudioHost.cs:320`（录音线程没了） | 补 |
| 69 | 录着时在系统里换默认输入：照录开录时那个、名字不变 | WASAPI 开的是那个端点，不跟着换 | 已有 |
| 70 | 「两者」录着时麦克风断开：不停，计时后面橙字「麦克风断开了」；结果补「后半段没有麦克风声音」 | 橙字 `AudioHud.cs`（`StatusNote`）已有；结果 `AudioHost.cs:349` | 补（结果那句） |
| 71 | 一个输入都没有：「录音失败 · 找不到麦克风」，不留文件 | **不跟**（主会话 2026-12-11 定）：Windows 只录麦克风开不了时退回录系统声音、提示「这段录音不带麦克风 · 麦克风用不了，改成录系统声音…」（PLAN-v9，`AudioHost.cs:205`），写进 MAC-DIFF（§6） | 不跟 |
| 72 | 两个超时按醒着的时间算；开不起来时收掉事件流（`33ab5b08`） | 已有（R227）；手测 3109 | 已有 |
| 73 | mac 换成 AVCaptureSession、文件输出的格式在接进会话后设（`fbc413c0`） | 不适用：Windows 一直是 WASAPI 采 + 自己编 AAC，格式由 `AacAudioWriter` 定 | 已有 |
| 74 | 英文「Shared by screen and audio recording」「System Input」「Chosen microphone (not connected)」「Microphone: On (…)」 | `L10nTable.Mac.cs` 已有这几条；Windows 自己的说明句 `L10nTable.Capture.cs` | 补 |

### 7.4 录制条、录音控制条（`00d6e777` `2e9d3cd8` + capture.md「录制 HUD」「倒数」「录音 HUD」「待录态」）

| # | mac（提交 / 文件） | Windows（文件:行，或「不跟：原因」） | 状态 |
|---|---|---|---|
| 75 | 高 40、按钮 32 × 32、悬停底圆角 12、分隔线 | `KittyTools/Recording/HudParts.cs:43`（圆角 12）、分隔线 `HudParts.Separator`；窗口高 40 | 第一轮 |
| 76 | 栏的边距左 8、右 6（右端是圆钮） | `RecordingHud.cs:191`、`AudioHud.cs` 同一句 | 补 |
| 77 | ✕ 和 ● / ■ 隔 4 | `RecordingHud.cs:162`、`AudioHud.cs`（`Margin 2` + 间距 2） | 补 |
| 78 | 倒数 `[3 秒后开始] ｜ [✕]`：数字 22 号半粗、每跳 pop 0.85 → 1（只缩放），「秒后开始」12 号次要色；点数字马上开始 | `RecordingHud.cs:341`（`HudParts.Pop` 只动缩放，复查 A5） | 三轮 |
| 79 | 倒数栏比录制态短一个主圆钮，数完往右长出 ■、✕ 不动 | `RecordingHud.cs:34`（`StopSlot` 36）、`:208`、`Shell/HudFrame.cs:83` | 第一轮（这一轮按新间距改成 36） |
| 80 | 开始时播报「3 秒后开始录屏，按 Esc 取消」 | `RecordingHud.cs:294` | 补 |
| 81 | ✕ / Esc / 再按快捷键取消：不出岛，只播报「已取消」 | `KittyTools/Recording/RecordingCountdown.cs:94`（原来出「已取消录屏」） | 补 |
| 82 | 录制态 `[● 0:12][声音图标] ｜ [⏸] ｜ [✕][■]` | `RecordingHud.cs`（`_recordingPanel`） | 第一轮 |
| 83 | 红点 8、systemRed、呼吸 1 ↔ 0.45、1.2 s；出现时从 0.3 pop；减弱动态效果不动 | `HudParts.cs:151`（`Dot`；状态没变不重启呼吸，复查 B3）、`RecordingHud.cs:366`、`AudioHud.cs:377`（`Pop(…, 0.3f)`，复查 A5） | 三轮 |
| 84 | 计时 13 号半粗等宽、变了的那几位往上滚；按当前位数留宽（到 10 分钟、1 小时各变宽一次，右边线不动、宽度 settle 过去） | `TickerText` 半粗（`Shell/Ui/TickerText.cs`）；宽度跟内容，`HudFrame.FitWidth` 右边线钉住、250 ms 缓出（`HudFrame.cs:119`，复查 A5） | 三轮 |
| 85 | 过一小时写「1:00:00」 | `RecordingHost.cs:66`、`AudioHost.cs:50`（原来「60:00」） | 第一轮 |
| 86 | 声音图标 13 号只读：开强调色、关第三级字色带斜杠、提示「录制中不能开关声音」；两个都关整段不出 | `RecordingHud.cs:396`、`:401` | 第一轮 |
| 87 | 麦克风中途断：图标换带斜杠 + systemOrange，播报「麦克风断开了…」，结果岛补「后半段没有麦克风声音」（正常停也是警告） | 图标 `RecordingHud.cs:396`；播报 `RecordingHud.cs:369` 起；结果 `RecordingHost.cs:382`、`:448` | 第一轮（结果那句是补） |
| 88 | ⏸ / ▶ 图标钮，提示「暂停录屏」「继续录屏」 | `RecordingHud.cs:341` | 第一轮 |
| 89 | 暂停：红点换暂停记号（次要色）、不呼吸，计时变次要色停住，选区边框变灰；点按圈、按键胶囊收起；播报「已暂停」「已继续」 | `RecordingHud.cs:341`、`RecordingFrame.cs:52`、`RecordingHost.cs:111`、`:267` | 第一轮 |
| 90 | 暂停时边框是灰色**静止虚线** [6, 4]、不发光 | **不跟虚线**：边框是四条细窗口、每条只能填一种颜色；透明的大窗在用户机器上是白的（MAC-DIFF）。灰色做了 | 不跟（虚线） |
| 91 | ✕ 放弃点两下：第一下变危险色、提示「再点一次放弃，不会保存」，2 s 过时恢复 | `RecordingHud.cs:435`、`AudioHud.cs:461` | 第一轮 |
| 92 | 放弃：「已放弃录屏 · 没有保存」（录音「已放弃录音」） | `RecordingHost.cs:502`、`AudioHost.cs:376`（原来「已放弃这段录屏」） | 补 |
| 93 | ■ = 28 强调色实心圆 + 方块，提示「停止并保存（⌥R）」写当前设的键 | `HudParts.cs:71`、`RecordingHud.cs:160` | 第一轮 |
| 94 | 不倒数时出现后的一小段（系统双击间隔，≤ 1 s）不认 ■ | `RecordingHud.cs:312`；录音从待录开始 `AudioHud.cs:261` | 第一轮 |
| 95 | 开录不出岛，播报「开始录屏」 | `RecordingHost.cs:282`（原来出「正在录屏 · Alt+R 或托盘…」）、`RecordingHud.cs:337` | 补（去掉提示） |
| 96 | 正常停：「已保存录屏」+ 文件名 · 时长 | `RecordingHost.cs:448`（原来「录屏已保存 · 文件名」） | 补 |
| 97 | 中断：「已保存已录的部分」+ 原因 · 时长（警告） | `RecorderRules.ResultText`（`KittyTools.Core/RecorderPlan.cs`，单测 `ResultNoticeReadsLikeTheMac`）；原因的写法见 #143 | 补 |
| 98 | 闪退恢复：「上次录屏没有正常结束，已保存」 | `RecordingHost.cs:564`、`AudioHost.cs:470`（原来「上次的录屏已保存」） | 补 |
| 99 | 拖过的位置按屏记在内存里、这次运行有效，录屏、录音分开记；倒数时记的是录制态的右边线 | `RecordingHud.cs:194`、`:229`；`AudioHud.cs:242`；`HudFrame.cs:107` | 补 |
| 100 | 摆好之后宽度再变一律右边线不动；帧弹簧时 ✕ 和圆钮不滑（`2e9d3cd8`） | `HudFrame.FitWidth`：右边线当场钉住、左边 250 ms 缓出跟过去（`HudFrame.cs:119`；减弱动态效果时一步到位），✕ 和圆钮贴着右边不滑 | 三轮 |
| 101 | HUD 右边线对着录制条的右边线（靠右 / 居中都是） | `RecordingHud.cs:235`：开录前截图会话把录制条在屏幕上的位置交给 `RecordingHud.Anchor`（`ScreenshotSession.cs`、`SelectionOverlayWindow.RecordBarBounds`），HUD 对着它的右边线、底边（复查 C4；第二轮居中时照自己的宽居中） | 三轮 |
| 102 | 整屏录制在那块屏可见区底部居中、离底 24 | `HudPlacement`（原来就是：整屏贴底部） | 已有 |
| 103 | 录制条出来接在录制条的位置 `settle` 淡入；录音条从底边长出来（pop、rise −8、scale 0.94），内容淡入 | `HudParts.Appear`（`RecordingHud.cs:285`、`AudioHud.cs:262`）：内容淡入，录音条窗口从低 8 的地方缓出升上来（复查 C6）。**不跟**：没有 0.94 → 1 的缩放、窗口本身不淡（不透明的 DWM 窗口，内容缩放会露出窗口底色，整窗淡入要分层窗口） | 三轮（缩放不跟） |
| 104 | 停止 / 放弃 / 取消那一刻 HUD 立刻收 | `HudFrame.Close`（关掉过渡动画再关） | 已有 |
| 105 | 刘海岛耳朵只挂记号、不走秒，暂停换暂停记号；点开卡片停止 / 暂停 | `KittyTools/Shell/NoticeActivities.cs:262`（顶部胶囊） | 第一轮 |
| 106 | 菜单栏停止项「■」不写计时 | 不适用：托盘图标只有录制红点、提示「正在录制」 | 已有 |
| 107 | 录音 `[● 0:42][电平] ｜ [⏸] ｜ [✕][■]`，「没听到声音」11 号橙字、播报一次 | `AudioHud.cs:296`（`_recording`）、`:398`（`没听到声音`，变了才播报） | 第一轮 |
| 108 | 电平 24 根、2 宽间隔 2、96 × 20、竖直居中、最新在右；每根是那一段里最响的（20 Hz 取样、2.5 个一根）；−50 dB 2 高、0 dB 20 高；最新一根 HUD 字色往左渐到第三级；过 −1 dB 橙；暂停冻住变第三级 | `AudioHud.cs:441`、`KittyTools.Core/AudioLevels.cs`（照 mac `Levels`，单测期望值照 mac）、`AudioRecorder.cs:48` `TakePeak`（这 50 ms 里最大的）、`RecorderPlan.MeterHeight`（复查 C7；第二轮每根取那一刻的电平） | 三轮 |
| 109 | 录音 ⏸ / ▶ 提示「暂停录音」「继续录音」，暂停 / 继续播报 | `AudioHud.cs:461` 起、`:191`、`:301` | 补（播报） |
| 110 | 录音条位置：鼠标所在屏可见区底部居中、离底 24；底部的提示让到它上面 | `AudioHud.cs:248`：离底 24，`NoticeHost.BottomRaise` 把底部提示抬到它上面、收起时归 0（`Shell/Notice.cs:855`，复查 C10；第二轮在底部时离底 70） | 三轮 |
| 111 | 待录 `[系统声音][麦克风] ｜ [✕][●]`，开 = 强调色、关 = HUD 字色带斜杠 | `AudioHud.cs:112` | 第一轮 |
| 112 | 关掉唯一开着的那个另一个自动打开，播报「系统声音：开，麦克风：关」 | `AudioHud.cs:487` | 第一轮 |
| 113 | ● 提示「开始录音（键）」，没设键不写括号；✕ 提示「关闭」 | `AudioHud.cs:96`、`:100` | 第一轮 |
| 114 | 打开时播报「录音控制条已打开，再按一次 <键> 或点「开始录音」开始」 | `AudioHud.cs:208` | 第一轮 |
| 115 | 按了开始到录起来之间两个开关和 ● 置灰 | 不适用：Windows 开录是同步的（`AudioRecorder.Start` 等线程起来才回来），中间没有可点的空档 | 已有 |
| 116 | 待录 → 录制同一个 HUD 原地换内容、右边线不动、红点 pop | `AudioHud.cs`（`MarkStarted` → `EnterRecording`） | 第一轮 |
| 117 | 开录不出岛（只播报「开始录音」） | `AudioHost.cs`（「正在录音 · 托盘…」去掉了；有问题的声音照出警告「这段录音不带麦克风」`AudioHost.cs:204`） | 补 |
| 118 | 待录不算在录：这时按 ⌥R 照常录屏，真正开录屏那一刻待录的控制条收掉 | `RecordingHost.cs:229` | 补 |
| 119 | 计时字体 SF Pro Rounded | **不跟**：Windows 没有这个字体，用 Segoe UI Variable 半粗 + 等宽数字 | 不跟 |
| 120 | HUD 圆角 16 | **不跟**：圆角是 DWM 画的 8（透明窗口在用户机器上是白的，所有 HUD 同样） | 不跟 |

### 7.5 临时 Esc 一摞（`45c3232b` E14）、闪退恢复（E12）

| # | mac（提交 / 文件） | Windows（文件:行，或「不跟：原因」） | 状态 |
|---|---|---|---|
| 121 | 几处同时要 Esc 叠成一摞，后挂的收，注销只拿掉自己的；热键只注册一次、摞空了才注销 | `KittyTools.Core/EscapeStack.cs:13`（单测）、`KittyTools/Shell/EscapeKey.cs:22`、`:58`、`ShellRuntime.cs:1610` | 第一轮 |
| 122 | 录屏倒数、延时截图倒数走这一摞 | `RecordingCountdown.cs:39`、`Screenshot/DelayedShot.cs:33` | 第一轮 |
| 123 | 录音待录条挂一个 Esc（= ✕）；前台换到别的 App 就放开 | `AudioHost.cs:100`、`:108` | 第一轮 |
| 124 | 本 App 自己的面板拿着键盘时 Esc 交给它（倒数结束、Esc 退出截图后，再按 Esc 关录音条；从本 App 的窗口打开录音条也一样） | `AudioHost.cs:108`：前台是 Kitty 自己的窗口时不挂；从别的程序打开的，前台换走放开、换回来再挂；从自家窗口打开的，等前台第一次换到别的程序时认它当「打开时的前台」（复查 A15；角落卡、晾衣绳那两处是块 4 的，#127） | 三轮 |
| 125 | 长截图那组键里的 Esc 也进摞、在最上面：录音条开着时 Esc 退的是长截图 | `EscapeKey.cs:58`：长截图开着时临时 Esc 什么都不做（长截图的 Esc 是只听不吞的钩子） | 补 |
| 126 | 先开录音条再按延时截图：照常开始倒数（原来响一声不开始） | `DelayedShot.cs:33`（摞里不会注册失败） | 第一轮 |
| 127 | 角落卡、晾衣绳悬停时的 Esc | **留**：块 4 的文件（`ScreenshotCard` 934、`Clothesline` 962），主会话并时改走 `EscapeKey`（R229） | 留 |
| 128 | 注册不上记日志 | `EscapeKey.cs:22`（`escape.register-failed`） | 第一轮 |
| 129 | E12 闪退恢复暂停过的录屏（各段、打不开的段标出来） | 不适用：Windows 暂停写同一个文件；「开机就开录的那段不当成上次没收尾」原来就对（`RecordingHost.RecoverOnStartupAsync` 先读好临时路径、恢复完只在没换时才清） | 已有 |

### 7.6 视频卡、录音卡、GIF 卡（capture.md「常驻缩略图」里视频卡那几段）

| # | mac（提交 / 文件） | Windows（文件:行，或「不跟：原因」） | 状态 |
|---|---|---|---|
| 130 | 视频卡常显中央播放符号（圆 28、矮卡 22，图标 12 / 9，HUD 底 + 一圈发丝描边）和左下时长（等宽数字）；录音卡左下时长；GIF 卡左下「GIF」胶囊（11 号半粗、HUD 底、高 18、离角 6），悬停时让出来 | `ScreenshotCard.cs:453` `BuildRecordingMarks`（复查 A9：尺寸、描边、`Typography.SetNumeralAlignment` 等宽数字） | 三轮 |
| 131 | 悬停：蒙层 + 中间「拷贝」（录屏另有「转成 GIF」）+ 左上关闭、左下在访达中显示、右下压缩（录屏；矮卡没有角钮） | `ScreenshotCard.cs:397`、`:416`、`:421` | 第一轮 |
| 132 | 录音卡的图是波形（200 × 125）、左上 18 的波形记号 | `KittyTools/Recording/Waveform.cs`（录着时攒下的包络 `AudioLevels.Envelope`，Win2D 画 200 × 125：条宽 3、间隔 2、边距 14、最高 0.56）、`AudioHost.cs:429`、`ScreenshotCard.cs:453`（波形记号）（复查 C3；第二轮没做） | 三轮 |
| 133 | 拷贝后岛「已复制录屏 / 录音 / GIF」+ 缩略图 | **留**：Windows 是「已拷贝 · 文件名」（块 4 的卡片公共部分；放图的位置这一轮有了，`NoticeHost.ShowWithImage`） | 留 |
| 134 | 读屏名字「录屏，1 分 23 秒」「录音，1 分 5 秒」「GIF 动图」 | **留**：块 4 的卡片读屏（这一块只加了常显的胶囊，胶囊不进读屏树） | 留 |


### 7.7 复查补的（第三轮：2026-12-11 独立复查 36 条里原表没有的）

| # | mac（提交 / 文件） | Windows（文件:行，或「不跟：原因」） | 状态 |
|---|---|---|---|
| 135 | 录制条提示照 `RecordBar.describe`：开 / 关一行；只有 GIF（不带声音…）、蓝牙麦克风、显示按键开着时有第二行（「按下的键会录进画面，要输密码先关掉」，只显示快捷键时「只显示快捷键，打字不进画面」） | `SelectionOverlayWindow.cs:2943` 起（复查 A1；第二轮每一颗都写了第二行） | 三轮 |
| 136 | GIF 帧计划：15 fps、宽不超过 960（高按比例取偶数）、最长 60 秒、最后一帧停住 | `KittyTools.Core/GifRules.cs`（`TargetSize` / `FrameCount` / `FrameDelay` 7 厘秒，单测 `PlanV4Batch3GifTests` 照 mac）、`GifService.cs:77`（复查 A2；原来 10 fps、长边 800） | 三轮 |
| 137 | 菜单名就是「转成 GIF」「压缩」，不带「（10 fps…）」「（不超过 60%）」 | `ScreenshotCard.cs`、`ShotHistoryWindow.cs`、`KittyTools.Core/ClotheslineLayout.cs`（复查 A2） | 三轮 |
| 138 | GIF 撞名：「录屏 … 2.gif」往上数，不覆盖 | `GifRules.OutputPath`（单测 `RecordingV43Tests.GifSitsBesideTheVideo`，复查 A10） | 三轮 |
| 139 | 转 GIF 时退出 / 闪退：下次启动录像按闪退恢复存回来，半截的 GIF 删掉 | `RecordingHost.cs`（转的时候 `RecordingTempPath` 留着录像的路径，转完才清）、`VideoJobs.CleanUpOnStartup`（复查 A11） | 三轮 |
| 140 | 录制 HUD、录音条一律深色（浅色外观下也是），按钮悬停 / 按下用 HUD 的那套 | `RecordingHud.cs:204`、`AudioHud.cs:232`（`RequestedTheme = Dark`）、`HudParts.Skin`（悬停 `HudStroke`、按下白 20%、缩到 0.9）（复查 A12） | 三轮 |
| 141 | 换态（倒数 → 录制、待录 → 录着、暂停 / 继续）淡入淡出，图标换字形时交叉淡 | `HudParts.SetIcon`、`HudParts.Dot`、`RecordingHud` / `AudioHud` 的面板淡（复查 A5） | 三轮 |
| 142 | HUD 的读屏：整条叫「录屏控制」「录音控制」、帮助文字「已录 0:12」；按钮「停止并保存」「放弃录制 / 放弃录音」「关闭」 | `RecordingHud.cs:211`、`AudioHud.cs:239`、`:203`、`:490`（复查 A6） | 三轮 |
| 143 | 自动停的原因都写成「…，已自动停止」：录的窗口关了 / 屏幕有变化 / 磁盘剩余不到 1 GB / 麦克风断开了 / 锁屏时 / 睡眠前；结果详情「原因 · 时长」 | `RecordingHost.cs:309`、`:326`、`AudioHost.cs:327`、`:334`、`ShellRuntime.StopRecordingForSession`、`RecorderRules.ResultText`（复查 A7） | 三轮 |
| 144 | 压缩：「正在压缩…」+ 百分比，好了「已压缩 · 121.8 MB → 29.3 MB」，取消只收进度 | `CompressionService.cs:60`、`:133`、`:142`（复查 A14） | 三轮 |
| 145 | 压缩写到一半的文件不进录屏文件夹，中途退出的下次启动删 | `CompressionService.cs:45`（`VideoJobs.Temporary`；原来 `.kitty-compress-*.tmp.mp4` 放在原文件旁边、从不清） | 三轮 |
| 146 | 不同的段能同时压缩 | **不跟**：压缩照旧全 App 一次一段（托盘那一项只显示一个「压缩中 43%」，PLAN-v6），别的段说「正在压缩… · 等这一轮做完」；同一段正在转 GIF / 修剪照样「这一段还没做完」 | 不跟 |
| 147 | 修剪窗口能拉大，有最小尺寸（画面 520 × 260 + 修剪条） | `VideoTrimWindow.cs:190`（`ResizeClient` 按画面摆、`PreferredMinimumWidth / Height`，复查 A13 / B4） | 三轮 |
| 148 | 修剪窗口的画面按比例、不拉伸 | `VideoTrimWindow.cs:95`（`MediaPlayerElement` `Stretch.Uniform`，胶片格按画面比例取帧，复查 B5） | 三轮 |

一共 **148 行**（第三轮加了 §7.7 的 14 行）：第一轮 52（含 #79 #87 两行半补）、补 32（含 #70 #95 #109 三行只补了一半）、三轮 38（原有的改了 25 行 + §7.7 的 13 行，#103 缩放那一半不跟）、
已有 14、不跟 7（#20 #40 #71 #90 #119 #120 #146）、留 5（#52 #56 #127 #133 #134）。
第三轮改的都在提交 `fix(win): 录制复查 36 条逐条修` 里；§4 手测跟着改了 3080–3119 里对应的那些条、加了 3120–3134。
