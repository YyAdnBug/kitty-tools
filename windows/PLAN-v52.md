# Kitty Tools Windows 版：第五十二版方案（PLAN-v47「camera」块：录屏叠加摄像头、录制条、录制界面复查）

2026-12-22。PLAN-v47 §2 的 camera 一块：mac 0.12.0 更新日志第 4 条「录屏能叠加摄像头」、录制条接控制条（`d15b4933`），旧账「角落视频卡里压缩过的不再出压缩」，
再把录制条、倒数、录制控制条、录音控制条、视频卡、录音卡、修剪窗口对着 mac `f50c5fbe` 整个过一遍。

**状态：在 Mac 上写的，一行没编译、没跑单测、没上机。** 分支 `claude/win-v47-camera`（从 `claude/win-v47` 的 `d20f762e` 切），交接 R281–R288，手测 3710–3753。
规格 `reference/mac-0.12/c2-camera.md`（先写的规格后写的代码；第五节是「Windows 怎么对上」）。
`REVIEW.md`、`HANDTEST.md`、`MAC-DIFF.md`、`STATUS.md`、`AGENTS.md`、`changelog.json`、`Directory.Build.props` 没碰。

- 对照的 mac：`128effc9` `df0027c9` `a0f0c4d5`（小窗）、`d15b4933`（控制条接在拖过的录制条那里），样子以 `f50c5fbe` 为准。路径相对 `windows/`，App 工程省掉 `KittyTools/`。
- 设置同步表：**Shared +1**（`screenRecordCameraSize`，`SettingsSyncTests` 137 → 138），**C 组 +0**。没有要迁移的（`Settings.Version`、`Schema.Steps` 不动）。没用临时热键号（948–950 空着）。
- `NativeMethods.txt` 没加东西（要的几个 P/Invoke 写在类里，照 `ShotToss`、`ClotheslineLayer` 的写法）。`SettingsIndex` 没加行（mac 设置里就没有摄像头的行）。

## 1. 逐条对照

| mac | 提交 | Windows 原来 | 怎么做 | R | 规模 |
|---|---|---|---|---|---|
| 圆形摄像头小窗：三档、镜像、占位、拖、夹回屏里、悬停控件 | `128effc9` `a0f0c4d5` | 没有 | **照做**：分层窗口自己画（透明 WinUI 窗口在用户机器上是白的），`Recording/CameraBubble.cs`、`CameraControls.cs` | R281 | 大 |
| 开、停摄像头，断开、被占着、没有摄像头 | `128effc9` `df0027c9` | 没有 | **照做**，全在主线程外：`Recording/CameraFeed.cs`（`MediaCapture` + `MediaFrameReader`，先共享再独占） | R282 | 中 |
| 录制条上一颗开关；框选时跟着选区、让开录制条；✕ 关掉时开关跟着变 | `128effc9` `df0027c9` | 录制条四颗开关 | **照做**：`BuildRecordBar` 多一颗，其余在 `ScreenshotSession.Camera.cs`、`SelectionOverlayWindow.Camera.cs` | R283 | 中 |
| 录制中控制条上能开关；暂停锁屏先停；停录时文件写完才收；授权并成一条、录完才打开设置页 | `128effc9` `df0027c9` | 没有；麦克风没授权在开录那一刻才知道 | **照做**：`Recording/RecordCamera.cs`、`RecordingAccess.cs`；麦克风的授权跟着提前到倒数前 | R284 | 中 |
| 录屏录得到小窗 | `128effc9`（过滤器例外） | — | 录屏幕：系统自己录进去。**录单个窗口**（Windows 才有这条）：录制线程每帧自己画进去 | R285 | 中 |
| 录屏中截图：小窗不接鼠标、截图里没有它 | `df0027c9` | — | **照做**：拍的那一下变全透明让开；录制线程补画那几帧 | R286 | 小 |
| 控制条接在拖过的录制条那里，压过这块屏记着的位置、不记成这块屏的 | `d15b4933` | 有录制条的位置就用，但「这块屏拖过的」压过它；整屏时也跟录制条 | **照做**：先后换成 mac 的（`HudPlacement.Anchor`） | R284 | 小 |
| 设置：`screenRecordCamera`（不同步、导出）、`screenRecordCameraSize`（同步） | `128effc9` | 没有 | **照做** | R287 | 小 |
| 录制条、倒数、控制条、录音条整个过一遍 | `f50c5fbe` | 字色三档、分隔线、间距、悬停底和 mac 差一点；录音条红点夹在两行中间；● 和 ■ 差 2.5 | **照做**，见 §7 C2-11–C2-14 | R288 | 小 |
| 旧账：角落视频卡压缩过的不再出「压缩」 | — | **代码里早就不出了**（`ScreenshotCard.cs` 悬停角钮、右键两处都看 `CompressionRules.IsCompressed`），只是 `MAC-DIFF.md` 那句没删 | 删那句（§6） | — | — |

复查时顺手修的（不在 mac 那几个提交里）：

- **点按圈画歪**（R288）：坐标减了两次选区原点，选区不从屏幕左上角开始、录一扇不在左上角的窗口时圈不在点的地方。`InputHooks` 改成交出屏幕坐标，录制线程换算。
- 点在录不进画面的自家窗口（控制条、角落卡、小窗）上不画圈，照 mac `InputOverlay.showsClick(onOwnWindow:)`。
- **倒数中再按录屏快捷键 = 取消**（mac `screenRecord`）；原来会再开一层框选。
- **暂停中锁屏 / 睡眠不结束录制**（mac `keepsPaused`，拍板 Q2），录屏、录音都是；原来一律停掉存下。

不跟：没有。做不到的几处写在 §6。

## 2. 替用户定的（mac 没有答案，或者 Windows 只能换个做法）

1. **小窗用分层窗口**：圆边抗锯齿、带投影，和 mac 一个样；`SetWindowRgn` 剪出来的圆是锯齿边、没有投影。代价是每帧把画面从显卡读回来再交给系统，只在有新的一帧时做（摄像头的帧率，30）。
2. **小窗的画面不在 UI 线程上画**：开录、停录、开面板时 UI 线程会卡一会儿，卡的那一下会录进视频。新的一帧在取画面的线程上画好直接交给系统（WPF 的透明窗口也是这么做的）。
3. **录单个窗口时也录得进去**：mac 单击窗口只是把选区框成那扇窗口，录的是屏幕；Windows 真的只抓那一扇窗口，小窗不在里面。没有改成「开着摄像头就录屏幕那一块」（会丢掉「窗口挪了、被挡住照录」），
   而是按小窗此刻在屏幕上相对那扇窗口的位置画进视频：拖到窗口外面就不在视频里，和看到的一样。
4. **用哪个摄像头**：先挑屏幕这一面的，再是外接的，背面的垫底；带红外的笔记本不会挑到红外那一路。mac 用系统默认的，也没有给用户挑的地方。
5. **先共享、再独占**：开会软件正用着摄像头时照样出画面，也不抢它的；共享的方式收不到画面再独占一次。
6. **画面读 960 × 540**（短边封顶 540）：大号在 200% 缩放的屏上正好一比一；再大只是白搬。
7. **开录前最多等 3 秒**：框选时就在后台开了，一般早就好了；还没好就先开始倒数，小窗先是深色圆，画面来了自己补上，开不起来再说。
8. **没授权的话写到具体的开关**：只有「允许桌面应用访问你的相机」关着时，录制中点那颗的提示写明是它。
9. **开着却 5 秒没有新画面当断开**：有的驱动拔掉时不报错。
10. **截图的那一下小窗闪一下**（不到 0.1 秒）：分层窗口设不了「不进截图」（设了连屏幕上都不显示）。长截图期间一直让开，停拍 0.6 秒后回来；这段时间的录屏里照样有它（录制线程补画）。
11. **醒来还锁着时不开摄像头**：等解锁；醒来不用登录的当时就开。
12. **自检的假摄像头**：测试档里 `KITTY_FAKE_CAMERA=pattern`（左粉右蓝的图案、一条白线来回走）/ `drop`（5 秒后断开）/ `none` / `busy` / `denied` / `denied-desktop`，没有摄像头的电脑、虚拟机也走得到每一条。正式版不认。

## 3. 交接（Windows 那边编译后先核对的）

- **R281 小窗**（`Recording/CameraBubble.cs`、`CameraControls.cs`）。先核：
  1. 编译（`HCURSOR(IntPtr)`、`UpdateLayeredWindow` 的指针参数、`Monitor.TryEnter`）。
  2. 线程：小窗开着时打开设置窗、启动器，小窗里的画面**不能停**；反复拖、换大小、同时截图几十次，不能卡死（两边都要画时 UI 线程最多等 100 ms）。
     `UpdateLayeredWindow` 从别的线程调、不带位置：如果发现它会等 UI 线程，改成 `DispatcherQueue` 里交（`Paint` 只画、`Present` 投回去）。
  3. 屏上看圆边、投影、四周没有黑框白框；100% / 150% / 200% 各看一眼；`Segoe Fluent Icons`（Win10 是 `Segoe MDL2 Assets`）的 EA0C 是实心摄像机。
  4. 悬停控件淡入、按钮能点（窗口不激活）。
- **R282 取画面**（`Recording/CameraFeed.cs`）。先核：Release AOT 下 `MediaFrameSourceGroup.FindAllAsync`、`FrameSources[...]`、`FrameArrived` 都能用；共享的方式没有别的程序开着时出不出画面
  （日志 `record.camera-shared-failed` 之后有没有 `record.camera-opened`）；`record.camera-opened ms=` 记几个数；停下后相机灯灭、`record.camera-stopped ms=`；拔掉时走 `Failed` 还是 5 秒没画面。
- **R283 框选**（`ScreenshotSession.Camera.cs`、`SelectionOverlayWindow.Camera.cs`）。先核：小窗在遮罩**上面**看得见、拖得动（遮罩拿前台后靠 `CameraBubble.Raise` 提回来）；拖选区时跟手；多屏时点另一块屏的遮罩不会盖住它。
  **给 shot 块**：录制条能拖以后，拖到的位置照旧存 `_toolbarOrigin` 就行——`RecordBarFrame()`（小窗让开它）和 `RecordBarDragged`（控制条接在那里）都读它；换了存法改这两处。
- **R284 录制中**（`RecordCamera.cs`、`RecordingAccess.cs`、`RecordingHud.cs`、`RecordingCountdown.cs`、`HudPlacement.Anchor`）。先核：摆位先后的四种（§4 3740–3743）；`RecordingCountdown.Start` 现在是 `async void`，没开摄像头时一路同步走完、和以前一样。
- **R285 录单个窗口**（`WgcRecorder.Decorate` / `RedrawCamera`、`WgcEffects.DrawCamera`）。先核：
  `KITTY_FAKE_CAMERA=pattern KittyTools.exe --record-test=10 --record-camera`（录测试图案那扇窗口）和 `--record-region=10 --record-camera`（录一块屏幕），再 `--thumb=<文件> --thumb-at=5` 取一帧：右下角有圆、**左蓝右粉**；
  加 `--record-resize` 看窗口拉小再拉大时圆的位置和大小跟着；看 `wgc.stats` 的 CPU 比不开摄像头多多少。
- **R286 截图让开**（`ScreenCapture.CaptureAll(recording:)`、`CaptureRegion`、`GdiMp4Recorder`、`WindowList`）。先核：录屏中截图，图里没有圆、视频里那一下圆没断；GDI 退路录的视频里有圆（`BitBlt` 拍得到分层窗口：晾衣绳的绳子以前就这样进过冻结帧）。
- **R287 设置**（`App/Settings.Camera.cs`、`SettingsSyncMap`、`SettingsSyncFields`、`ArchiveService`、`L10nTable.Capture.cs`）。先核：`SettingsSyncTests` 138；导出文件里有 `screenRecordCamera` 和 `pref:screenRecordCameraSize`。
- **R288 录制界面**（`HudParts.cs`、`RecordingHud.cs`、`AudioHud.cs`、`Waveform.cs`、`InputHooks.cs`）。先核：`--ui-snapshots` 的 `shot-record-*`、`shot-audio-*`、`camera-*` 几张；点按圈在点的地方。
  **给 shot 块**（`ScreenshotCard.cs` 归你们，我没动）：录制卡的小标记 mac 是底 white 0.11 × 0.82（`Theme.Shot.HudFill`）、字主色（`HudLabel`）、描边跟着高对比度（`HudStrokeWidth`），现在是 `HudBackgroundStrong` / 纯白 / 写死 0.5；
  矮卡的门槛 mac 是「高不到 90 或宽不到 150」，现在是高不到 84。录制条的开关「关」用 `HudTextMuted`（0.90），mac 是 0.95（`HudLabel`）。

新单测 `RecordCameraTests`（16 条，期望值照 mac `RecordCameraTests` / `ScreenRecorderTests.deniedNoticeMergesWhatWasMissing` / `RecordingHUDTests`，换成左上原点；没有 .NET，用 Python 按同一套算法把每个数重算过一遍）。

## 4. 手测（3710–3753，写法照 `HANDTEST.md`）

要一台有摄像头的电脑（内建或 USB）。没有的话在测试档里设 `KITTY_FAKE_CAMERA=pattern`，除 3724、3736、3737 外都能走。

**录制条和小窗**

3710. 按录屏快捷键框半个屏 → 录制条在「显示按键」后面多一颗摄像头（摄像机压一道斜线）。悬停 → 「摄像头：关」；打开后提示第二行「小窗能拖动，在录制区域里的部分会录进画面」。
3711. 点这颗 → 换成强调色的实心摄像机；选区右下角（离右边、底边各约 24）出一个中号的圆：先是深色圆，一秒左右出画面，像照镜子（举右手，画面里的手在右边）；相机灯亮。圆边光滑、有一圈淡投影，四周没有黑边白边。
3712. 拖选区的手柄、整个挪选区 → 圆一直贴着选区右下角走。右键清掉选区 → 圆藏起来、相机灯还亮；重新框 → 圆出现在新选区右下角，马上有画面。
3713. 按住圆拖到别处 → 跟着手走；再拖选区，圆不再跟着。往屏幕外拖、只露一点就松手 → 弹回屏里。
3714. 悬停在圆上 → 下面出一条深色小条：三颗大小不同的圆点 ｜ ✕，中间那颗是强调色；提示「小号」「中号（现在）」「大号」「关掉摄像头」。指针从圆挪到小条上不消失；移开约半秒收起。圆贴着屏幕底时小条在圆上面。
3715. 点最大、最小那颗 → 圆变大变小（有一点缓动）。没拖过的贴着选区右下角，拖过的圆心不动。退出再录 → 大小记得，位置回到右下角。
3716. 点小条的 ✕ → 圆消失、灯灭，录制条那颗变回斜线。再点录制条那颗 → 圆回到右下角。
3717. 框选时按 Esc → 圆消失、灯灭。截图里按 R 切成录屏、摄像头开着 → 圆同样出来。
3718. 整屏录制（单击桌面）、任务栏设成自动隐藏 → 录制条进了屏幕底部，圆在录制条**上面**，不挡 ✕ 和 ●。
3719. 两块屏：A 屏框选、把圆拖到 A 屏左上角，再到 B 屏框选 → 圆回到 B 屏新选区的右下角。两块屏缩放不同：把圆拖过去松手 → 大小按那块屏的缩放换。
3720. 减弱动态效果（系统关掉动画）→ 换大小、弹回屏里都直接到，不缓动。

**开录前**

3721. 开着摄像头按 Enter → 遮罩收起、倒数，圆留在原地。倒数中按 Esc / 点 ✕ / **再按一次录屏快捷键** → 都取消，圆消失、灯灭。
3722. 设置 › 隐私和安全性 › 相机 里关掉「允许桌面应用访问你的相机」→ 录制条上打开摄像头，圆画灰色摄像机 → Enter → 圆消失、开关弹回关，提示「没有摄像头授权 · 这段录屏不带摄像头」带「打开设置」，录屏照常；停止后自动打开相机那一页。
3723. 再把麦克风也关掉、录制条上两样都开着 → 只出一条「没有麦克风和摄像头授权 · 这段录屏不带麦克风和摄像头」；停止后只打开麦克风那一页。只关麦克风 → 「没有麦克风授权 · 这段录屏不带麦克风」，倒数前就出。
3724. 没有摄像头的电脑 → 「找不到摄像头 · 这段录屏不带摄像头」，开关弹回关。（假：`KITTY_FAKE_CAMERA=none`）
3725. 相机被别的程序独占着 → 圆照常出来（共享）；出不来的话提示「摄像头这会儿开不了 · 可能被别的 App 占着，这段录屏不带摄像头」，开关**仍是开的**。（假：`busy`）

**录进画面**

3726. 录一块区域几秒，期间拖圆、换一次大小 → 视频里有圆、跟着走，**一直到最后一帧都有**；悬停的小条不在视频里。停的那一刻控制条先消失，圆晚一点点消失、灯灭。
3727. 单击一扇窗口录：圆摆在窗口里 → 视频里圆在同样的位置，窗口不动时圆里的画面照样在动。把圆拖到窗口外 → 视频里没有；挪窗口 → 圆留在屏幕原处，视频里相对窗口的位置跟着变。
3728. 清晰度选「标准」、在 2K / 4K 屏上录窗口和区域各一段 → 圆的位置、大小对得上。
3729. 开着 GIF 录 → GIF 里有圆，每一圈结尾不闪掉。
3730. 开着「显示按键」框一块窄一点的（宽约 700）→ 录着按几个键，胶囊在底部正中、圆在它上面，不叠。
3731. 录着时打开设置窗、启动器、剪贴板 → 圆里的画面不停。

**录制中**

3732. 控制条 ⏸ 前面有一颗摄像头。点 → 圆消失、变斜线、灯灭；再点 → 那颗先淡一半，约一秒后圆回到被录区域的右下角。视频里关掉那段没有圆。正在开的时候再点一下 → 不开了。
3733. 暂停 → 圆还在、画面还在动；继续 → 视频里暂停前后都有。
3734. 暂停着按 Win+L 锁屏 → **录屏不结束**，灯灭；解锁 → 圆里又有画面。暂停着睡眠再醒：锁着时灯不亮，解锁后亮；点继续能接着录、停止后文件能放。
3735. 没暂停时锁屏、睡眠 → 照旧停止并保存。录音：暂停着锁屏 / 睡眠不结束；没暂停、录着系统声音时锁屏照旧停。
3736. 录着时拔掉摄像头 → 圆自己消失、控制条那颗变斜线，提示「摄像头断开了 · 后面的画面里没有摄像头小窗」，录屏照常。（假：`drop`，5 秒后断开）
3737. 3722 的状态下录制中点那颗 → 圆不出来，提示「没有摄像头授权 · 在 设置 › 隐私和安全性 › 相机 里打开「允许桌面应用访问你的相机」」，不自动打开设置。
3738. 录屏中按截图快捷键 → 圆浮在遮罩上面，从圆上按下拖动是在框选、圆不动；截出来的图里没有圆；截完圆又能拖。视频里截图那一下圆没有断。
3739. 录屏中截一张长图 → 长图里没有圆；停下约半秒圆回到屏幕上。

**控制条的位置**

3740. 录一块区域 → 控制条的右边线对着录制条的右边线，**■ 正好在刚才 ● 的位置**，✕ 也在原处。
3741. 整屏录制 → 控制条在底部居中、离底约 24，不跟录制条。
3742. 把控制条拖到别处、停止、再录这块屏 → 放回拖到的地方（区域、整屏都是）。
3743. （shot 块做完录制条能拖以后）拖开录制条再开录 → 控制条接在录制条那里，压过 3742 记着的位置；下一次不拖 → 回到 3742 的位置。

**界面复查**

3744. 控制条：红点离左边 12、计时、两个声音图标 ｜ 摄像头 ⏸ ｜ ✕ ■；分隔线两边一样宽（各 6）；暂停时计时变灰、放弃点一下 ✕ 变系统红。
3745. 录音条：红点对着计时那一行（不是两行中间），下面一行麦克风名字和计时的字左对齐；5 秒没声音时橙色「没听到声音」紧跟在计时后面。
3746. 设置里强调色换成黄色 → 录制条的 ●、控制条的 ■ 上的记号是黑的。
3747. 录一块**不在屏幕左上角**的区域、开着「显示点按」→ 圈正好在点的地方；录一扇窗口、录着把窗口挪开再点 → 圈仍在点的地方；点控制条的 ⏸ ■、拖小窗 → 画面里没有圈。
3748. 录音卡的波形图、修剪窗口的时间，和 3744 一起看一眼颜色没有突兀。

**设置、英文、读屏**

3749. 设置 › 通用「导出…」的文件里有 `screenRecordCamera` 和 `pref:screenRecordCameraSize`；和 Mac 同步时大小跟着变，**对面不会跟着开摄像头**。
3750. 英文界面：Camera: On / Off、Small / Medium / Large、Medium (current)、Turn Off Camera、几条提示不截断。
3751. 讲述人：点录制条、控制条那颗念「摄像头：开 / 关」；换大小念「摄像头小窗：大号」；移到圆上念「摄像头小窗」。
3752. 录音（只录声音）的控制条上没有摄像头；功能里关掉「录制」→ 截图工具栏没有录屏。
3753. Windows 10（2004 起）上 3711、3714、3726 各走一遍。

## 5. 更新日志建议

- feat · 录屏：能叠加摄像头：录制条上点摄像头按钮，屏幕上出一个圆形的摄像头小窗（小 / 中 / 大，像照镜子一样左右翻转），默认在录制区域右下角、能拖到任何地方，录屏时一起录进画面，录单个窗口时也有；录制中能在控制条上开关，暂停时锁屏会先关掉摄像头。要在 设置 › 隐私和安全性 › 相机 里允许桌面应用访问相机
  / Screen recordings can include your camera: click the camera button on the recording bar to show a round camera bubble (small, medium or large, mirrored like a mirror) in the bottom-right of the recorded area, drag it anywhere, and it is recorded along with the screen, even when you record a single window; turn it on or off from the controls while recording, and the camera is turned off if you lock the PC while paused. Needs “Let desktop apps access your camera” in Settings › Privacy & security › Camera
- fix · 录屏：显示点按：录一块区域或一扇窗口时圈画在点的地方（原来只有录整屏时位置对），点录制控制条时画面里不再多一个圈
  / Show Clicks: when recording a region or a window, rings now appear where you click (they were only right for full-screen recordings), and clicking the recording controls no longer leaves a ring in the video
- fix · 录屏：录屏、录音暂停着的时候锁屏或睡眠不再结束录制，回来接着录
  / Locking the PC or letting it sleep while a recording is paused no longer ends it; carry on when you’re back
- feat · 录屏：倒数的时候再按一次录屏快捷键就取消；麦克风没授权在倒数前就说，和摄像头的并成一条
  / Press the screen recording shortcut again during the countdown to cancel; missing microphone access is reported before the countdown, together with the camera’s
- ui · 录屏：录制条换成控制条时按钮留在原位，整屏录制的控制条固定在底部居中；录制、录音控制条的字色和间距更清楚
  / Buttons stay put when the recording bar turns into the controls, full-screen recordings always put the controls at the bottom center, and the recording controls have clearer text and spacing

## 6. `MAC-DIFF.md` 要加 / 要删

**删**：第 176 行开头「角落视频卡压缩出来的照旧有「压缩」（晾衣绳、截图历史照 mac 不出了，PLAN-v42）；」（早就不出了；同一行后半句「设置 › 录制「录哪个麦克风」…」留着，归 settings）。

**加**（录制一节）：

- **录屏叠加摄像头**（PLAN-v52）：样子、三档、摆位、让开的规矩、各种提示同 mac。不一样的：
  - 录**单个窗口**时 Windows 抓的是那扇窗口本身，小窗按它在屏幕上相对窗口的位置画进视频，拖到窗口外就不在视频里（mac 单击窗口录的是屏幕上那一块）。
  - 录屏中截图的那一下小窗会闪一下（不到 0.1 秒），长截图期间一直让开；mac 靠窗口层级排除、不用让。这几帧的录屏里照样有它。
  - 没有「第一次问授权」：桌面程序没有这一步，设置 › 隐私和安全性 › 相机 里开着就能用；关着时开录前说、录完打开那一页。
  - 用哪个摄像头：屏幕这一面的 → 外接的 → 背面的（mac 是系统默认的那个）。两边都没有挑的地方。
  - 悬停控件收起时当场消失（mac 淡出 0.12 秒）：不透明的 DWM 窗口整窗淡不了，同录制控制条。圆角是 DWM 的 8。
  - **读屏**：小窗念得到名字，没有「小号 / 中号 / 大号 / 关掉摄像头」这几个动作（窗口是自己画的，没有 UIA 提供者）。关掉用录制条 / 控制条那颗；换大小只能用鼠标。
  - 「关」的摄像机斜线是自己画的（Segoe Fluent、MDL2 里都没有带斜线的）；投影是自己画的（black 0.28、模糊 8、往下 6），mac 是系统的窗口阴影。
  - 圆外面那圈投影（十几像素）点不穿到别的程序的窗口。
  - GDI 退路（WGC 起不来时）录单个窗口等于录它那块屏幕，小窗照拍。
- 录制控制条的「倒数前等摄像头」：Windows 开一次相机要半秒到一秒多，最多等 3 秒，还没好就先倒数、小窗先是深色圆（mac 同步开、开好了才往下走）。

## 7. 细节核对表（规格逐条 → 代码在哪 / 为什么不一样）

行号是本分支最后一个提交的。`CB` = `Recording/CameraBubble.cs`，`RC` = `Recording/RecordCamera.cs`，`CC` = `Recording/CameraControls.cs`，`CF` = `Recording/CameraFeed.cs`，`Rules` = `KittyTools.Core/RecordCameraRules.cs`。

@@TABLE@@
