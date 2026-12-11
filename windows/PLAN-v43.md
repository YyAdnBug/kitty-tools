# Kitty Tools Windows 版：第四十三版方案（PLAN-v38 块 5：录屏和录音）

2026-12-11。PLAN-v38 §2 的块 5：mac 0.11.0 第 16 条录制条「GIF」开关、第 17 条在 App 里修剪首尾、第 18 条录音也能选麦克风，第 47 条里 `45c3232b` 录制那一半；
外加 PLAN-v38 §0 用户追加的「样式和布局整体对齐 mac」里块 5 那一片：录屏的选区和倒数、录制条、录音控制条、视频卡 / 录音卡、修剪窗口。

**状态：审查方在 Mac 上写的，一行没编译、没跑单测、没上机**（同 PLAN-v29–v37）。分支 `claude/win-v38-rec`（从 `claude/win-v38` `a7afdcdf` 切），交接 R224–R231，手测 3080–3119。
mac 读的是本地 `refs/heads/macos`（0.11.0）；路径相对 `windows/`，mac 路径省略 `macos/KittyTools/`。

## 1. 逐条对照

规模：小 = 一两天以内；中 = 一批里的一块。

| # | mac（提交） | Windows 原来 | 怎么做 | 规模 | R |
|---|---|---|---|---|---|
| 1 | **录制条「GIF」开关**（0.11.0 第 16 条 `834b2e99`，issue #73）：录制条最前面一个 GIF 开关（后面分隔线，`screenRecordGIF` 默认关、记住上次、跟着同步，设置页不重复），关 = 空心框、开 = 实心块镂出字；开着时系统声音、麦克风变灰、提示「GIF 没有声音」；录制 HUD 声音图标的位置换成只读的「GIF」小标；录满 1 分钟自动停；停下后先照常写成视频再转 GIF、转好删视频、出 GIF 卡；转不成 / 取消存成录屏 | 只有角落卡、截图历史、晾衣绳上「转成 GIF」 | **照做**：`Settings.RecordGif`（同步键 `screenRecordGIF`，进 Shared）；录制条 `BuildRecordBar` 最前面 GIF 开关 + 分隔线（`SelectionOverlayWindow.GifBadge`，录制 HUD 共用）；`RecordingHost` 开录时 GIF 就不录声音（两个开关的值不动）、1 秒一跳的计时器录满 `GifRules.MaxSeconds` 就 `StopCore(gifLimit)`；正常停 / 录满的交给 `GifService.ConvertAsync(note, fromRecording)`，转好删 MP4（GIF 的历史、卡、提示 GifService 自己出），转不成 / 取消 / 正在转别的照常 `Saved` 成录屏、提示里说一声；中断的照常存录屏。不边录边编（同 mac） | 中 | R224 |
| 2 | **在 App 里修剪首尾**（第 17 条 `fcbd7975`，第七轮体检 N5）：视频卡、晾衣绳、截图历史的「修剪…」开一扇小窗（系统播放器的修剪条），原样拷贝导出成原文件旁边的「… 修剪版」（后缀不翻），记进历史，原文件不动；进度、取消、结果「0:42 → 0:15」 | 没有（MAC-DIFF：没有「修剪」） | **换成 Windows 的做法**：`Recording/VideoTrimWindow.cs`（普通窗口，画面 + 「开头」「结尾」两条滑块 + 取消 / 修剪；Windows 没有系统的修剪控件）；`Recording/TrimService.cs` 用 `Windows.Media.Editing`（MediaComposition + `TrimTimeFromStart/End` + `RenderToFileAsync`，按原片的编码设置和码率，**重新编码**）——同一套接口 `GifService` 已经在没打包、AOT 的这个程序里用着；命名和留下哪一段在 Core `TrimRules`（期望值照 mac 单测）；入口三处 + 晾衣绳 `ShelfCommand.Trim`（位置同 mac） | 中 | R225 |
| 3 | **录音也能选麦克风**（第 18 条 `1ac6eae9` `fbc413c0`，N8）：设置 › 录制「麦克风」挪到「保存到」下面、录屏录音共用；录音控制条计时下面一行写这一次用的麦克风；选的不在了开录时说一声 | 录音一直用系统默认的输入（`AudioRecorder` 不传设备） | **照做**：`AudioRecorder.Start` 多一个设备参数、`FellBack`；`AudioHost` 传 `RecordMicrophoneDevice`，没连着时提示「选的麦克风不在」；`AudioDevices.NameInUseAsync`（Core `AudioEndpoints.InUse`，照 mac `microphone(chosen:connected:systemDefault:)`，系统默认的用 `MediaDevice.GetDefaultAudioCaptureId`）→ `AudioHud.SetMicrophone`；设置行挪到「保存到」下面、副标题「录屏和录音共用」、说明照 mac。mac 换成 AVCaptureSession 的那一半（文件输出的格式、委托线程）Windows 不需要：WASAPI 本来就能按端点 Id 开 | 小 | R226 |
| 4 | 录音的两个超时按醒着的时间算、开不起来时收掉事件流（`33ab5b08`） | `AudioRecorder.Start` 等 8 s、`Stop` 等 15 s | **已有**：Windows 8 起系统的等待超时不算睡着的时间（`WaitForSingleObject` 文档），.NET 的 `Join` / `ManualResetEventSlim.Wait` 落到它上面；开不起来时 `Start` 已经 `_stop.Set()` + `Join` + `Dispose`。手测 3109 合盖确认一次 | — | R227 |
| 5 | 录制倒数条不留空位、计时只留在操作条上（`00d6e777`）：倒数 `[3 秒后开始] ｜ [✕]` 比录制态短一个 ■，数完往右长出 ■；刘海岛耳朵只挂记号不走秒；菜单栏停止项只剩「■」 | 倒数条宽度跟内容（已经没有空格子），但右边线和录制态一样；顶部胶囊的录制活动走秒 | **照做**：`RecordingHud.Fit` 倒数态按「再加一个 ■」摆再让出来，数完 `HudFrame.FitWidth(growRightDip: 34)` 往右长；顶部胶囊的录制活动不走秒、暂停时换暂停记号（`NoticeActivities.RecordActivity`）；托盘本来就不写计时 | 小 | R228 |
| 6 | 录制 HUD 变宽时 ✕ 不再滑（`2e9d3cd8`） | — | **已有**：`HudFrame.FitWidth` 一次 `MoveAndResize`，没有弹簧，右边线当场不动 | — | R228 |
| 7 | `45c3232b` 录制那一半 **E14**：临时 Esc 叠成一摞，注销只拿掉自己那个（倒数一结束录音条的 Esc 不再没了）；长截图那组键里的 Esc 也进这一摞 | 录屏倒数（930）、延时截图（931）、角落卡悬停（934）、晾衣绳悬停（962）各自 `RegisterHotKey(VK_ESCAPE)`：同一个组合第二次注册不上；录音待录条根本没有 Esc（mac 0.10.1 第五轮体检 A3 没跟上） | **照做**：Core `EscapeStack`（纯数据，配单测）+ `Shell/EscapeKey.cs`（只注册一次 929，摞空才注销，`ShellRuntime` WM_HOTKEY 交给最上面那个）；录屏倒数、延时截图改走它；录音待录条挂一个（= ✕ 关闭），前台换了就放开（`HotKeyBlocker.ForegroundChanged`，mac `escapeFront`）。长截图的 Esc Windows 本来是只听不吞的钩子（`EscapeKeyWatch`），不用进摞。**角落卡、晾衣绳悬停那两处是块 4 的文件，没改**（R229 交接） | 小 | R229 |
| 8 | `45c3232b` 录制那一半 **E12**：闪退恢复暂停过的录屏（各段记录、拼好挪完才删、开机就开录的那段不当成上次没收尾） | 暂停是一个文件写到底（MAC-DIFF「录屏暂停」）；`RecoverOnStartupAsync` 先读好临时路径、恢复完只在没换成新的时才清 | **不适用 / 已有**：没有分段；「开机就开录」那条已经是对的 | — | — |
| 9 | **整体对齐：录制 HUD**（capture.md「录制 HUD」「倒数」，PLAN-v38 §0） | 文字按钮「✕ 取消」「暂停 / 继续」「✕ 放弃」「■ 停止」（橙红底）、10 的静止红点、14 号计时、橙字备注 | **照做**：`Recording/HudParts.cs` 共用件；倒数 `[3 秒后开始] ｜ [✕]`（22 号半粗数字每跳 pop、「秒后开始」12 号次要色）；录制 `[● 0:12][声音图标 / GIF] ｜ [⏸] ｜ [✕][■]`：8 的红点呼吸 1 ↔ 0.45、1.2 s，暂停换暂停记号；计时 13 号半粗、逐位滚（`TickerText` 加了半粗）、暂停变灰停住、过一小时写「1:02:03」；声音图标：录 = 强调色、不录 = 灰带斜杠、断了 = 橙带斜杠（不再出橙字备注，读屏念一句）；⏸ / ▶ 图标钮；✕ 放弃第一下变危险色、2 s 不点恢复；■ = 28 的强调色实心圆、提示写停止键；不倒数时头一小段（系统双击间隔）不认 ■；暂停时选区边框变灰、点按圈 / 按键胶囊收起 | 中 | R230 |
| 10 | **整体对齐：录音控制条**（capture.md「录音 HUD」「待录态」） | 「待录」文字 +「开始」「✕ 关闭」文字钮；录着 54 宽的一根电平条、文字钮 | **照做**：待录 `[系统声音][麦克风] ｜ [✕][●]`（图标开关，关掉唯一开着的那个时另一个自动打开）；录着 `[● 0:42 / 麦克风名][没听到声音][电平] ｜ [⏸] ｜ [✕][■]`：电平 24 根 × 2 宽、96 × 20，高按 dB（Core `RecorderRules.MeterHeight`，期望值照 mac），最新一根白往左渐淡、过 −1 dB 橙，暂停冻住变淡；打开 / 开始 / 暂停 / 放弃上膛各播报一句；提示在顶部时离底 24（同 mac），在底部时照旧 70 让开底部提示 | 中 | R230 |
| 11 | **整体对齐：视频卡 / 录音卡 / GIF 卡**（capture.md「常驻缩略图」里视频卡那几段） | 悬停「拷贝」「打开」、右上在资源管理器中显示；没有时长；右键顺序不同 | **照做（录制卡那几支）**：常显左下时长胶囊（GIF 卡写「GIF」，11 号半粗、高 18、离角 6）、录屏中间播放记号，悬停时让出来；悬停中间「拷贝」+（录屏）「转成 GIF」，左上关闭、左下在资源管理器中显示、右下压缩（录屏）；右键「拷贝 / 共享… / 转成 GIF / 压缩 / 打开 / 修剪… / 在资源管理器中显示 / 在历史里看 ｜ 移到回收站 ｜ 关闭」。**录音卡的波形图没做**（§6） | 小 | R231 |
| 12 | 整体对齐：录屏的选区（record 模式的框选遮罩） | 同截图遮罩 | 归块 4（截图遮罩整套），这里只改录制条那一段（第 1 条） | — | — |

## 2. 替用户定的

1. **GIF 开着时声音那两颗不禁用、只变淡**（0.35，点了只说「GIF 没有声音」）：mac 是禁用；WinUI 禁用的钮不出悬停提示，「GIF 没有声音」就看不到了。值同样不动。
2. **录成 GIF 的文件放在录屏文件夹**（「录屏 日期 时间.gif」，同 MP4 一个地方）：mac 放快速保存目录，但 mac 的录屏本来也在那里；Windows 录屏、截图的保存位置是分开的（MAC-DIFF），GIF 跟着录屏走。
3. **正在转别的 GIF 时停下的 GIF 录制存成录屏**，提示「正在转另一段 GIF，这段存成了录屏」（`GifService` 一次只做一段；mac 是每段各自一份任务）。
4. **修剪重新编码**，码率照原片实际的（同压缩的算法、不打折）：Windows 的编辑接口剪片段不给原样拷贝（§6）。修剪出来的不管从哪点的都出角落卡、记历史（同 Windows 的压缩；mac 只从视频卡修剪的才叠卡）。
5. **修剪窗口是两条滑块**（「开头」「结尾」）+ 一帧画面，拖哪条画面跳到哪一帧；Enter 修剪、Esc 取消（同 mac 系统修剪条的键）。
6. **录音待录条的 Esc 只在打开它那一刻的前台没换时挂着**（同 mac `escapeFront`）；切到 Kitty 自己的窗口也算换了（mac 是把 Esc 转给本 App 的窗口，Windows 的全局热键转不了，干脆放开）。
7. **录音控制条离底**：提示在顶部时 24（同 mac）；在底部（默认）时照旧 70，不然开录那条提示盖在控制条上。
8. **只留一个计时**：顶部胶囊的录制活动不走秒（同 mac 耳朵）；胶囊点开的卡片也不写时间（mac 卡片同样只有停止 / 暂停）。

## 3. 交接（R224–R231，都是 Mac 上写的、没编译）

改动按文件：新文件 `KittyTools.Core/TrimRules.cs`、`KittyTools.Core/EscapeStack.cs`、`KittyTools/Recording/HudParts.cs`、`KittyTools/Recording/TrimService.cs`、
`KittyTools/Recording/VideoTrimWindow.cs`、`KittyTools/Shell/EscapeKey.cs`、`KittyTools.Tests/RecordingV43Tests.cs`；整个重写 `Recording/RecordingHud.cs`、`Recording/AudioHud.cs`；
改了 `Recording/{RecordingHost,AudioHost,AudioRecorder,AudioDevices,GifService,RecordingCountdown,RecordingFrame}.cs`、`Screenshot/{SelectionOverlayWindow,SelectionOverlayWindow.Chrome,ScreenshotCard,ShotHistoryWindow,Clothesline,ClotheslineCard,DelayedShot}.cs`、
`Shell/{HudFrame,HotKeyBlocker,NoticeActivities,ShellRuntime}.cs`、`Shell/Ui/TickerText.cs`、`Settings/SettingsWindow.cs`（录制页两处）、`App/Settings.cs`、`Storage/SettingsSyncFields.cs`、
Core `AudioEndpoints.cs`、`ClotheslineLayout.cs`、`RecorderPlan.cs`、`SettingsIndex.cs`、`Sync/SettingsSyncMap.cs`、`L10n/L10nTable.Capture.cs`；测试 `ClotheslineTests`、`SettingsSyncTests`、`L10nTests`。
**设置同步：Shared +1（`screenRecordGIF`，117），C 组 +0**。

### R224 录成 GIF

- **改了什么**：见 §1 第 1 条。`GifService.ConvertAsync(source, note, fromRecording)`：note 是进度 / 结果先说的一句（「GIF 最长 1 分钟，已自动停止」），fromRecording 时忙着、转不成、取消都不自己出提示、交回 null。
  `RecordingHost.StopCore(reason, gifLimit)`：`AsGif && (reason is null || gifLimit)` 才转；`Saved(path, reason, partial)` 是原来的收尾（记历史、出卡、提示），GIF 转不成那一路 `partial: false`（提示「没有转成 GIF，存成了录屏 · 文件名」）。
  录制条 `BuildRecordBar` 重写成通用的 `Toggle(name, read, write, mark, detail, needsSound)`，GIF 一换声音两颗跟着重画。
- **要先核对的**：`GifBadge` 的 `FontWeights.Black` 9 号字在 24 × 16 里放不放得下（不下就 Bold / 8.5）；镂出字用的是 `Theme.Shot.HudBackground`，录制条胶囊的底要是 `HudBackgroundStrong`，两个颜色差一点看不出来就不管。
  GIF 录满 1 分钟的计时器在 `WatchForInterruptions` 里，`queue is null` 时不建（和磁盘那个一样）。
- **要你们做**：编译；`SettingsSyncTests`（117）；手测 3080–3087；截 `shot-record-bar`（GIF 开 / 关两张）、`shot-record-hud`（GIF 小标）推 `windows-shots` 的 `0.6.0-v43/`。

### R225 修剪首尾

- **改了什么**：见 §1 第 2 条。`TrimRules`（`OutputPath` / `Kept` / `PreviewSize` / `LengthChange`，单测 `RecordingV43Tests` 照 mac 期望值）；`L10nTests.NotTranslated` 加了 `TrimRules.cs` 的「 修剪版」。
- **要先核对的**：`MediaComposition.RenderToFileAsync(file, MediaTrimmingPreference.Precise, profile)` 在没打包、AOT 下能跑（`GetThumbnailAsync` 已经在 GifService 里跑过，渲染没跑过）；进度回调报的是 0–100（文档样例是这样写的，0–1 的话进度条只到 1%，改一个系数）；
  取消（`IAsyncOperation.Cancel`）后 `await` 抛的是 `TaskCanceledException` 还是返回一个失败原因（两种都处理了，但提示字不同）；`MediaEncodingProfile.CreateFromFileAsync` 拿到的音轨 / 帧率和原片一样；
  `VideoTrimWindow` 两条 `Slider` 先设 `Maximum` 再设 `Value`（对象初始化器按写的顺序）；`Preview` 是 `async void`（只在界面线程上调）。
- **要你们做**：手测 3088–3097（量一段 1 分钟 1080p 的修剪要多久，写进报告）；截修剪窗口浅色 / 深色 `shot-video-trim*`；1 分钟以内的、带声音的、暂停过的录屏各剪一次，用「照片」和浏览器都放一下。

### R226 录音选麦克风

- **改了什么**：见 §1 第 3 条。`MediaDevice.GetDefaultAudioCaptureId(AudioDeviceRole.Default)` 对的是 WASAPI 打开系统默认输入时的 `eConsole`。
- **要先核对的**：`Windows.Media.Devices.MediaDevice` 在没打包的桌面程序里能调（不能就 catch 住、名字只在选了设备时写）；控制条计时下面那一行 11 号字和 13 号计时叠起来在 40 高里不被裁（裁了就把麦克风名字那行的 `LineHeight` 再压一点）。
- **要你们做**：手测 3098–3103。

### R227 录音的两个超时（已有）

- 没改代码。**要你们做**：手测 3109（开始录音的那一秒合盖、醒来不报「没能开始录音」；停止的那一下合盖、醒来文件还在）。

### R228 倒数条不留空位、只留一个计时

- **改了什么**：`RecordingHud.Fit` / `EnterRecording`（`StopSlot` 34）、`HudFrame.FitWidth(growRightDip)`；`NoticeActivities.RecordActivity` 去掉 `Reading`、暂停时 `Glyphs.Pause`；`RecordingHost.Elapsed` / `AudioHost.Elapsed` 改成 `CapsuleActivities.Clock`（过一小时写「1:02:03」，原来「62:03」）。
- **要先核对的**：靠右和居中两种「工具栏位置」下，倒数时 ✕ 和录制条的 ✕ 对齐、数完 ■ 落在录制条的 ● 上（居中时录制条比 HUD 宽，HUD 照旧按自己的宽居中摆——见 §6）。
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
  录音条电平 125 ms 一跳的 CPU（`--hud-close-test` 之外开着录 1 分钟看任务管理器）；HUD 上的按钮 `CornerRadius 12` 悬停底画出来是圆角 12。
- **要你们做**：`--ui-snapshots` 里 `shot-record-countdown`、`shot-record-hud`、`shot-audio-pending` 重截（和 mac 的 `record-hud-*`、`shot-audio-hud-ready` 并排看），加截暂停态、放弃上膛、「没听到声音」、麦克风名字那一行；英文各一张（2725–2729 的期望要换成新的按钮名，§4 末尾）；手测 3115–3119（不够的接着往下编，到 3149）。

### R231 视频卡 / 录音卡 / GIF 卡

- **改了什么**：见 §1 第 11 条，只动 `ScreenshotCard` 里录制卡那几支（截图卡的悬停、右键没动；共用的「在历史里看」那一行改成只给截图卡加，录制卡自己在第一节里加）。
- **要先核对的**：`StorageFile.Properties.GetMusicPropertiesAsync().Duration` 对我们写的 .m4a 有值；卡片 112 宽时「拷贝」「转成 GIF」两个带字胶囊放不下就只剩图标（`withText` 门槛 168 是原来两个胶囊量的）。
- **要你们做**：手测 3116–3118 那几条里的卡片部分；截 `shot-card-video`、`shot-card-audio`、`shot-card-gif`（常显 + 悬停各一张）。

## 4. 手测（3080–3149，写法照 `HANDTEST.md`；主会话收进去）

### PLAN-v43 录制：录成 GIF、修剪、录音选麦克风、录制条对齐 mac（3080–3149）

3080. 按 Alt+R 框一块：录制条最前面是「GIF」空心框，后面一条分隔线，再是系统声音、麦克风、显示点按、显示按键，最后 ✕ ●。悬停 GIF：「录成 GIF：关」。
3081. 点 GIF：变成粉色实心块（字是镂出来的深色）、悬停「录成 GIF：开」+ 第二行「不带声音，最长 1 分钟」；系统声音、麦克风两颗变淡，悬停只写「GIF 没有声音」，点它们不变、讲述人念「GIF 没有声音」。
3082. 再点 GIF 关掉：两颗声音恢复，开关的值和开 GIF 之前一样。退出截图再按 Alt+R：GIF 记着上次的状态。
3083. GIF 开着录 5 秒：录制条声音图标的位置是一个粉色「GIF」小标（悬停「录成 GIF：不带声音，最长 1 分钟」）；提示「正在录屏 · 录成 GIF：不带声音，最长 1 分钟」。点 ■：进度提示「正在转 GIF · 10 fps，长边 800 · N%」带「取消」，转好「GIF 好了」，录屏文件夹里只有「录屏 … .gif」、没有 .mp4；角落出一张 GIF 卡（左下「GIF」胶囊）；截图历史里是 GIF。
3084. GIF 开着一直录：到 1:00 自己停，进度提示先写「GIF 最长 1 分钟，已自动停止 · N%」，结果提示同样先写这句。暂停 20 秒的那一段不算进 1 分钟。
3085. GIF 开着录、转的时候点「取消」：提示「录屏已保存 · 没有转成 GIF，存成了录屏 · 录屏 … .mp4」（普通语气，不是「已录的部分」），角落是视频卡。
3086. GIF 开着录、中途锁屏：照常存成录屏（警告提示「<原因>，已录的部分存在 …」），不转 GIF；之后视频卡上「转成 GIF」照常能用。
3087. 先在角落卡上「转成 GIF」一段长录屏，转着的时候再录一段 GIF 并停下：提示「正在转另一段 GIF，这段存成了录屏」。
3088. 角落视频卡右键：「拷贝 / 共享… / 转成 GIF（10 fps，长边 800）/ 压缩（不超过 60%）/ 打开 / 修剪… / 在资源管理器中显示 / 在历史里看 ｜ 移到回收站 ｜ 关闭」。点「修剪…」：打开「修剪「录屏 … .mp4」」窗口，上面是第一帧画面（按比例、黑边），下面「开头」「结尾」两条滑块和时间，底下「拖「开头」「结尾」选要留下的一段」，「修剪」是灰的。
3089. 拖「开头」到 0:03：画面跳到第 3 秒那一帧，底下「留下 0:xx，存成「录屏 … 修剪版.mp4」」，「修剪」能点。把「开头」拖过「结尾」：「结尾」跟着走。按 Esc：窗口关掉、什么都没做。
3090. 再开、两头各剪一截、按 Enter：窗口关掉，进度「正在修剪… N%」带「取消」，好了「已修剪 · 0:42 → 0:15 · 录屏 … 修剪版.mp4」带「在资源管理器中显示」「打开」；原文件还在、大小不变；修剪版用「照片」和浏览器都能放、长度对、声音对得上；角落多一张视频卡，截图历史里多一条。
3091. 对「… 修剪版.mp4」再修剪：存成「… 修剪版 2.mp4」（不是「修剪版 修剪版」）；对「… 压缩版.mp4」修剪：「… 压缩版 修剪版.mp4」。
3092. 修剪中点「取消」：提示「已取消修剪」，文件夹里没有修剪版、没有 `.kitty-trim-*` 临时文件。
3093. 同一段录屏点两次「修剪…」：只有一扇窗口，第二次把它拿到前面。
3094. 把录屏文件在资源管理器里删掉、再在历史里点「修剪…」：「文件已经不在了」；把一个改了扩展名的文本文件当 .mp4 拖进录屏文件夹、从卡片上修剪：「这段录屏打不开」、不开窗口。
3095. 截图历史选一段录屏：右边那一列和右键都有「修剪…」（剪刀图标）；晾衣绳上一张录屏的右键：「拷贝 / 共享… / 转成 GIF / 压缩 / 打开 / 修剪… / 在资源管理器中显示 / 在历史里看」，点修剪先收起绳子再开窗口。
3096. 正在修剪时，三处的「修剪…」都是灰的。
3097. 英文界面：窗口标题「Trim “…”」，滑块「Start」「End」，按钮「Cancel」「Trim」，结果「Trimmed」。
3098. 设置 › 录制：「录哪个麦克风」在「保存到」下面、「录屏」「录音」两节上面，副标题「录屏和录音共用」，ⓘ「选的那个没连着时，这次用系统默认的输入，开录时会提示一句。录音时控制条上写着用的是哪一个。」
3099. 选一个 USB 麦克风、录音来源选「麦克风」、开始录音：控制条计时下面一行小字写这个麦克风的名字（太长尾部省略，悬停看全名）；录出来的是这个麦克风的声音（对着两个麦克风分别说话确认）。
3100. 选「跟随系统」：小字写系统默认的那个输入；在 Windows 声音设置里换默认输入后再录：跟着换。
3101. 选了 USB 麦克风后拔掉、开始录音：提示「选的麦克风不在 · 选的麦克风没连着，用的是系统默认的」，照样用默认的录，小字写默认的名字。
3102. 来源「系统声音」：没有麦克风名字那一行，控制条和以前一样高。来源「两者」：有。
3103. 录屏（麦克风开着）选了 USB 麦克风：录的是它（和以前一样，回归）。
3104. 倒数 3 秒开录屏：倒数条是「3 秒后开始 ｜ ✕」，大的数字每秒跳一下（放大回来），✕ 和刚才录制条上的 ✕ 在同一个位置；数完条往右长出 ■，■ 落在录制条 ● 原来的位置，✕ 不动。
3105. 「开始前倒数」选「不倒数」：直接是录制态，双击 ● 开始的第二下落在 ■ 上不会马上停（半秒后点 ■ 才停）。
3106. 提示显示在顶部、录屏 / 录音时：顶部胶囊的录制活动只有红色记号、不走秒；暂停时换成暂停记号；点开卡片「停止」「暂停 / 继续」照常。
3107. 录屏录过一小时：录制条计时写「1:00:00」，不是「60:00」。
3108. 「工具栏位置」选居中再录一次：倒数、录制条都在选区下方居中附近，换态时 ✕ 不动、往右长出 ■。
3109. （R227）开始录音的那一秒合上盖子，醒来：不报「没能开始录音」，要么在录、要么干净地没开；录着时点停止的同时合盖，醒来文件还在。
3110. 延时截图（5 秒）倒数中，按录音快捷键打开录音控制条：按 Esc 关掉的是录音条（后开的那个）；再按 Esc 取消延时截图。
3111. 反过来：先开录音控制条（待录），再按延时截图：Esc 先取消延时截图，再按一次 Esc 关掉录音条（原来第二个注册不上、先结束的把 Esc 带走）。
3112. 录音控制条（待录）打开后点一下记事本（前台换了）：在记事本里按 Esc 是记事本收到（控制条不关）；控制条上的 ✕ 照样能关。
3113. 录屏倒数中按 Esc：取消、提示「已取消录屏」；倒数结束后在别的程序里按 Esc 照常给那个程序。
3114. 讲述人开着：录音控制条打开时念「录音控制条已打开，点「开始录音」开始」（设了录音快捷键时带键）。
3115. 录屏录制态：左边 8 的红点一明一暗（约 1.2 秒一次）、计时数字往上滚（不是整行闪）；点 ⏸：红点换成灰的暂停记号、计时变灰停住、选区边框变灰、⏸ 变 ▶（悬停「继续录屏」）、点按圈 / 按键胶囊不再出；点 ▶ 恢复。系统「动画效果」关掉时红点不闪、数字直接换。
3116. 点 ✕：图标变红、悬停「再点一次放弃，不会保存」，2 秒内再点放弃；不点的话 2 秒后变回白色。■ 是粉色实心圆，悬停「停止并保存（Alt+R）」。声音图标：开 = 粉色、关 = 灰色带斜杠；录着时拔掉麦克风：麦克风图标变橙色带斜杠、讲述人念那句，不再出橙字。
3117. 录音控制条待录：「系统声音」「麦克风」两个图标开关 ｜ ✕ ●；把唯一开着的麦克风关掉：系统声音自动打开。点 ●：原地换成录着（右边线不动），电平是 24 根细竖条、最新的在右边、说话时一跳一跳，大声到顶时最右那根变橙；暂停时竖条冻住变淡。
3118. 角落卡：视频卡常显左下时长（如「0:42」）和中间播放记号，悬停时这两样淡掉、出现「拷贝」「转成 GIF」和左上 ✕、左下文件夹、右下压缩三个圆钮；录音卡左下时长；GIF 卡左下「GIF」。双击照常打开。
3119. 英文界面截一遍录制条、录音条（待录 / 录着 / 暂停 / 上膛）、卡片：没有截断；按钮的读屏名是英文（「Pause Screen Recording」「Discard (click twice)」「Stop and Save (Alt+R)」……）。

（原来的 2725、2727 写的是「✕ Discard / Pause / ■ Stop」「Ready」「Start」这些文字按钮，换成 3116、3117、3119。）

## 5. 更新日志建议（0.6.0）

- feat · 录制 · 录制条最前面多了「GIF」开关：开着录，停下自动转成 GIF（不带声音，最长 1 分钟）。 / Recording: A GIF switch at the front of the recording bar records straight to a GIF when you stop (no sound, up to 1 minute).
- feat · 录制 · 录屏能在 Kitty Tools 里修剪首尾：视频卡、截图历史、晾衣绳里点「修剪…」，存成原文件旁边的「修剪版」。 / Recording: Trim the start and end of a screen recording right in Kitty Tools: choose Trim… on the video card, in screenshot history, or on the clothesline; it’s saved as a “trimmed” copy next to the original.
- feat · 录制 · 录音也能选麦克风（设置 › 录制，录屏和录音共用），录音控制条上写着用的是哪一个。 / Recording: Audio recording can use a chosen microphone too (Settings › Recording, shared with screen recording), and the control bar shows which one is in use.
- ui · 录制 · 录屏条、录音控制条换成和 Mac 版一样的样子：图标按钮、会呼吸的红点、滚动的计时、24 根电平竖条；倒数条不再多出一格；顶部胶囊不再重复走秒。 / Recording: The recording and audio control bars now match the Mac version: icon buttons, a breathing red dot, a rolling timer, and a 24-bar level meter; the countdown bar no longer has an empty slot, and the top capsule no longer repeats the timer.
- fix · 录制 · 延时截图倒数和录音控制条同时开着时，Esc 不再互相抢；录音控制条也能按 Esc 关掉。 / Recording: Esc no longer conflicts between the delayed-screenshot countdown and the audio control bar, and Esc now closes the audio control bar.

## 6. `MAC-DIFF.md` 要加 / 要改 / 要删的

**要删 / 改**：
- 「录屏暂停」那条末尾「录制条上是文字按钮「暂停 / 继续」，同录音的控制条」——删掉（PLAN-v43 换成 ⏸ / ▶ 图标钮，同 mac）。
- 「**录制**：倒数时选区边框不走蚂蚁线、录制中不呼吸发光，是静止的实线」改成：「倒数时选区边框不走蚂蚁线、录制中不呼吸发光、暂停时是灰色实线不是虚线：边框是四条细窗口、每条只能整条填一种颜色（PLAN-v9 R6），
  透明的大窗口在这台用户的机器上是白的，画不了虚线和发光；暂停变灰做了（PLAN-v43）」。
- 「PLAN-v35 的长期例外 · 晾衣绳 · 菜单」里「没有 mac 的「修剪」「转文字」」改成「没有 mac 的「转文字」」。

**要加**（「PLAN-v43 的长期例外」一节）：
- **修剪**：没有系统的修剪条（mac 是播放器自带的胶片条、黄色的两头、边放边剪）：Windows 没有对应的系统控件，换成一帧画面 +「开头」「结尾」两条滑块，不能边放边看；
  导出**重新编码**一遍（码率照原片），mac 是原样拷贝不重编——Windows 的编辑接口（`Windows.Media.Editing`）剪片段只给渲染；修剪出来的一律出角落卡（同 Windows 的压缩）。
- **录成 GIF**：GIF 开着时声音那两颗是变淡、不是禁用（WinUI 禁用的钮不出悬停提示）；GIF 存在录屏文件夹（Windows 录屏和截图的位置本来分开）；一次只转一段，正在转别的时这段存成录屏。
- **录制 HUD、录音控制条**：圆角是 DWM 画的 8（mac 16）：透明的窗口在用户机器上是白的，圆角只能交给系统（同所有 HUD）；计时是 Segoe UI Variable 半粗等宽数字（mac SF Pro Rounded，Windows 上没有）；
  图标是 Segoe Fluent（同全 App）；录屏 HUD 居中摆时照自己的宽居中（mac 对着录制条的右边线：HUD 出来时录制条已经随遮罩关了，Windows 拿不到它的位置，靠右时两者正好对齐）；
  录音控制条在提示显示在底部时离底 70（让开底部提示），提示在顶部时离底 24 同 mac；录音条的电平每 125 ms 取那一刻的电平（mac 取这 125 ms 里最大的）；
  断了一路声音时不在录制条上写橙字（同 mac），改成图标变橙 + 读屏念一句。
- **录音待录条的 Esc**：只在打开时的前台没换时挂着，换到 Kitty 自己的窗口也放开（mac 把 Esc 转给本 App 的窗口；Windows 的全局热键做不到转交）。
- **录音卡**：没有波形图，照旧是麦克风图标 + 文件名（**这一版没做**，不是做不到：要把整段音频解码一遍画包络；mac 是录完画的 200 × 125 波形 + 左上一枚波形记号）。
- **顶部胶囊的录制活动**不走秒（同 mac 0.11.0 的耳朵，「只留一个计时」）——从「PLAN-v34 顶部胶囊的活动」那条里「右边的数字不滚、不等宽」去掉录制的说法。

没做成 / 留给别的块：角落卡、晾衣绳悬停时的 Esc 进摞（R229，块 4 的文件）；录屏选区（record 模式的框选遮罩）整体对齐归块 4；截图历史右边那一列里录屏几项的顺序（mac：打开、拷贝、共享、转成 GIF、压缩、修剪、在访达中显示）归块 4；
录制条那几颗钮悬停底的圆角（mac 12，Windows 截图工具栏整排是 4）跟着块 4 的工具栏一起改。
