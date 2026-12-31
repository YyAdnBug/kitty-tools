# Kitty Tools Windows 版：第六十六版方案（PLAN-v62「rec」块：录屏、录音、录完的卡片和修剪窗口）

2026-12-31。总方案 `PLAN-v62.md`；规格 `reference/mac-0.12.1/rec.md`；清单 `reference/mac-0.12.1/points/rec.txt`（61 行，全部在 §7）。
**状态：在 Mac 上写的，一行没编译、没跑单测、没上机。** 分支 `claude/win-v62-rec-5405f5`，交接 R387–R396，手测 4540–4597（到 4619 空着）。
**第二轮**（同日，十二块并进 `claude/win-v62` 之后）：照复查把「停下以后怎么存」重写了一遍（R396），接上整扇淡入；逐条的处理在 §8。

- 路径相对 `windows/`，`Recording/` 指 `KittyTools/Recording/`，`Core/` 指 `KittyTools.Core/`。对照的 mac 是 `41cd47d1`。
- **设置同步表：Shared +0、C 组 +0**，没有要迁移的，没有新设置行（mac 也没有）。临时热键号没用（993–995 空着）：Esc 走现成的 `EscapeKey`（929）。
- `NativeMethods.txt` 没加东西（P/Invoke 写在类里，照 `LayeredLayer`、`CameraBubble`）。英文表：新用到的四句都在 `L10nTable.Mac.cs`；`L10nTable.Capture.cs` 删了没人用的「等这一轮做完」。
- 新文件：`Recording/RecordPen.cs`（在画面上画）、`HudWidth.cs`（控制条变宽的弹簧）、`DiskRoom.cs`（剩余空间）、`Core/RecordPenRules.cs`、`Core/RecordWait.cs`、
  `KittyTools.Tests/RecordPenTests.cs`、`KittyTools/App/MotionScreenProbe.Rec.cs`；第二轮加 `Recording/RecordingFile.cs`（正在录的那个文件，从开录到存好）、`RecordingSaves.cs`（「进行中」、等存好、退出、下次找回）、
  `Core/RecordFiles.cs` 和 `RecordFilesTests.cs`。
- 设置里多两个 `RecordingPending` / `AudioPending`（「进行中」，这台电脑自己的，不导出、不同步）；旧的 `RecordingTempPath` / `AudioTempPath` 只在启动时读一次并进来，`Settings.Version` 不用升。
- 自己这一块以外只动了：`App/MotionScreenProbe.cs` 加四行（调 `RecordingAsync`）、`Core/CompressionRules.cs`（压缩版重名；没有别的块认领，mac 在 `VideoExport.swift` 里）、`RecordingOverlayTests.cs` 两条断言；第二轮 `App/Settings.cs` 那两行、`Shell/ShellRuntime.cs` 三处（启动找回、退出时等存好）。

## 1. 逐条对照

| 条目 | mac | Windows 原来 | 怎么做 | R |
|---|---|---|---|---|
| 新 4 录屏时在画面上画 | `4f462f4e` | 没有 | **照做**，接鼠标和画线的窗口换成 Windows 的做法（§2 第 1–3 条） | R387 R388 |
| 新 42 卡片上「修剪…」 | `842a535e` | 只在右键里 | 卡片归 pin 块，现成方法和要加的写在 §3.9 | — |
| 新 50 GIF 最后 10 秒预告 | `cabaef73` | 到点一声不响 | **照做** | R388 |
| 旧 104 外接盘、网络盘不误报磁盘满 | `765a21db` | 拿路径开头的盘符问：网络共享问不出来（当够）、挂在文件夹里的盘问成 C 盘；在 UI 线程上问；GDI 退路按没压缩的画面估，剩几 GB 也说不够 | **换成 Windows 的做法**：`GetDiskFreeSpaceEx` 问那个文件夹本身，在线程池上问 | R391 |
| 旧 119 奇数像素不发糊 | `765a21db` | 选区早就是裁掉一个像素、原样拷；**录单个窗口**每一帧都为那一个像素重新采样 | **照做**：只差取偶数那一个像素的不缩放 | R391 |
| 旧 119 停止那几秒睡眠醒来不误报 | `765a21db` | 界面线程上等 20 秒 / 15 秒，睡着的时间可能算进去；转存超时了改名撞上还开着的文件 → 「录屏没能存进…」 | **照做**：按醒着的时间等 | R391 |
| 停的时候最后一块声音不丢 | `765a21db`（先停会话、再摘委托） | 已有：停了以后再取一遍、写完才收（`WgcRecorder`、`AudioRecorder`） | 核过，不改 | — |
| 摄像头小窗、点按圈的层级高过遮罩 | `765a21db` 前后 | 都是最前面、按先后提 | 已有 | — |
| 没列在日志里的：停止项占菜单栏最右、macOS 27 的菜单录得进去 | `ScreenRecorder.swift` | — | **不适用**（菜单栏；Windows 的菜单本来就录得进去） | — |

顺着 mac 源码逐处对的时候改掉的（不在日志里）：

- **录音「按了开始、还没录起来」**：mac 开关和 ● 变淡、✕ 还能点；Windows 原来在界面线程上干等（最多 8 秒，蓝牙麦克风一两秒很常见），控制条先换成录着的样子、整个卡住。R390。
- **转 GIF / 压缩 / 修剪正忙时再点**：mac 把那条进度再亮一次、带「取消」；Windows 原来出一条警告。**压缩**原来全 App 一次一段，第三次压会**盖掉第二次压的**。R392。
- 控制条变宽、录音条长出来、红点、暂停、换形态、摄像头小窗、悬停控件、按键胶囊的淡入：曲线和时长逐条在 §7。R389 R393。
- 修剪窗口的播放头每 50 毫秒跳一下，方向键没做。R394。

**不跟**：转文字（边录边出字）相关的全部——Windows 没有这个功能（总方案 §1）。

## 2. 替用户定的

1. **画布是一扇 1/255 不透明的中灰窗口**。Windows 上逐像素透明的窗口在全透明的地方点得穿，接不到鼠标；mac 的透明面板接得到。盖上去每个像素最多差半级（255 级里），看不出、H.264 之后也没了。
   另一条路是装低级鼠标钩子把左键吞掉：下面的程序还会有悬停反应、超过系统时限会被摘掉，没选。没给它设「不进截图录屏」：分层窗口设了它连屏幕上都不显示（PLAN-v47 §5），不冒这个险。
2. **画的时候光标是十字**。mac 的注释写着想换、换不了（要私有接口）；Windows 换得了，和截图标注一样。光标会录进视频，看得出正在画。
3. **录单个窗口时画布跟着窗口走，画上的线留在屏幕原处**。mac 单击窗口录的是屏幕上那一块，没有这回事；这里照点按圈的规矩（记屏幕坐标，画进视频时换算）。
4. **有配额的盘看自己那一份**，不取大的：mac 两个口径取大的是因为其中一个在外接盘上恒为 0；Windows 的两个数，小的那个是「这个用户还能写多少」，取大的会写到一半失败。两个都是 0 照 mac 当不知道。
5. **修剪窗口的 ← → 一次 1/30 秒**：系统的修剪条在 mac 上是一帧；Windows 这边不读帧率，60 帧的片子一次走两帧。
6. 暂停钮、红点那几处照 mac 用交叉淡变（不是换图标的弹出来）；录制条上的开关照旧是弹出来。
7. **退出时每一段最多等 20 秒**（mac 5 秒）：平常一两秒就好；等不完的「进行中」还记着，下次打开接着存，所以多等只是少让人看到「没有正常结束」。
8. **「进行中」记一列，最多 20 段**（mac 只记一段、挪不进去的当场改名）：保存的盘拔了、满了时，录下的留在那个盘上，插回来以后还找得回；盘不在的时候不吭声，一直记着。
9. **录音时电脑也不自己睡**，录系统声音时屏幕也不自己关（同 mac `beginActivity`；以前只有录屏管）。只录麦克风的屏幕照常关、照录。
10. **转 GIF 有一帧读不出来就算没转成**，原来的录像照常存下。mac 是一帧都没有才算；Windows 是一帧一帧取的，少一帧后面全提前，接着还要删原件，宁可严一点。

## 3. 交接

**先核对编译**：静态检查脚本没有新问题，但没有编译器。最可能断的地方：`RecordPen.cs`（`HBRUSH` / `HCURSOR` 的构造函数、`OnMessage` 里带 `when` 的 case）、`HudWidth.cs`（带名字的可空元组）、
`CameraBubble.Glide`（局部函数里 `SpringRun?` 的 `?.Turn(…) ??`）、`AudioHost.StartAsync`（`Task.Run` 里 `out` 的返回元组、具名参数后面跟位置参数）；第二轮的 `Mp4Remux.Run`、`RecordingSaves`（`LibraryImport`、`Take` 记录里叫 `File` 的成员）、
`RecordingHost.NotSaved`（条件式两边都是集合表达式，靠 `params NoticeAction[]` 定类型）。

- **R387 在画面上画**（`Recording/RecordPen.cs`、`LayeredLayer.Behind` / `Owns`、`WgcEffects.DrawPen`、`WgcRecorder.Decorate` / `Redraw` / `TakesPen`、`RecordingHost`、`Core/RecordPenRules.cs`）。
  画布 = 一扇盖住被录区域的分层窗口，只在画的时候露着；画出来的是点穿的小窗口，一笔切成 256 像素一格，手往前走只重画最后那一两格，淡掉只换整扇的透明度。
  录屏幕靠系统录进去，录单个窗口（和截图让开的那几帧）由录制线程画进去。暂停、停止、放弃在 `RecordingHost` 里接。
  **先核对**：① 画布露着时下面的程序真的点不到、滚不动，打字照旧给它；② 控制条在被录区域里时一直点得到（画布盖上来后控制条、小窗、圈依次提到前面）；③ 新露出来的格子插在画布后面，不会压到控制条上；
  ④ 4K 上快速画大圈跟不跟手（日志里没有计时，录一段看）；⑤ 副屏在左边（坐标是负的）时位置对。
  **要做**：跑 `--record-effects`（录单个窗口）看视频里三笔都在；跑手测 4540–4555。
- **R388 控制条上的画笔、GIF 预告**（`RecordingHud.ShowPens` / `ShowClock`、`Core/GifRules.Clock`）。三颗钮当场出现 / 收起，动的只有栏宽。计时换颜色时先把字清掉再写，让整行按新颜色重排——**核对**没有闪一下空白。
- **R389 控制条的动画**（`HudWidth.cs`、`HudParts` 的 `Trade` / `PauseButton` / `Dot` / `Appear` / `AppearFromBottom`）。变宽从 0.25 秒手写缓动换成 settle 弹簧，跟着刷新走、半路换目标接着速度，右边线按终点算
  （原来倒数 → 录制时往右长出 ■ 的半路上再量一次宽，右边线会停在半路）。换形态时旧的一排靠系统的隐式收起动画淡出。**核对**：倒数 → 录制时旧的那排真的淡出了（没有的话看 `SetImplicitHideAnimation` 在这扇窗口里有没有生效）。
- **R390 录音开设备不卡界面**（`AudioHost.Start` / `StartAsync` / `StopCore`、`AudioHud.SetStarting`）。开设备挪到线程池；开着的时候 ✕、再按快捷键、锁屏、退出都是「不录了」，开好的那一路丢掉、文件删掉。
  `AudioHost.IsRecording` 在开设备时就是 true（同 mac `isStarted`）。**核对**：`--audio-rec-ui=5` 照旧能录；麦克风在系统里关着时退回录系统声音那条路还在。
- **R391 剩余空间、睡眠、奇数像素**（`DiskRoom.cs`、`Core/RecordWait.cs`、`RecordingPipeline.NeedsScaling`）。**核对**：录单个窗口时日志里不再有 `wgc.scaled`（除非拉大过窗口、或者选了「标准」清晰度）。
- **R392 转 GIF / 压缩 / 修剪**（`VideoJobs.cs` 和三个服务）。进度提示都从 `VideoJobs` 出。`CompressionService.Cancel(路径)` 是新的，不带参数的取消全部。
- **R393 摄像头小窗、悬停控件、按键胶囊、边框的光**：小窗换大小半路再换一档接着速度；悬停控件离开后里面的东西 0.12 秒淡掉再没；胶囊淡入是 easeOut；边框的光和线一起过渡颜色。
- **R394 修剪窗口**：放着的时候播放头挂在屏幕刷新上；▶ ⏸ 换图标弹一下；← → 一帧一帧挪。
- **R395 屏上逐帧自检**：`--motion-screen-test=<目录>` + `KITTY_MOTION_ONLY=rec`，八段 `rec-01` … `rec-08`，期望值在 §7 末尾。
- **R396 停下以后怎么存**（`RecordingFile.cs`、`RecordingSaves.cs`、`Core/RecordFiles.cs`、`Mp4Remux.cs`、三种录制器、两个 Host、`ShellRuntime.FinishSession`）。
  录制线程自己收尾：分段 MP4 转存 → 改成正式的名字 → 删临时文件；转不成原样改名，改名不成留在原地。界面只等一个 `Task`，不卡；超过 1 秒出「正在存储录屏…」；**真存好了**才出卡片、说「已保存」、把「进行中」划掉。
  转存没有总时限，看有没有在往前走（60 秒没动静才叫停）；放弃的不转存、直接删；退出时等一等，等不完的下次启动接着存。
  **先核对**：① 平常录十几秒，停下到出卡片和以前一样快、没有闪一下「正在存储…」；② 摄像头小窗在视频最后一帧里还在；③ `Mp4Remux` 每一路都读到头才算完——正常的录像（有声、没声、只有声音、录单个窗口）都走 `Done`，
  日志里没有 `record.rename-failed`、存好的能拖进度条；④ 录音写不进去（录着拔 U 盘）一秒内停下。**要做**：手测 4584–4592，尤其是任务管理器结束进程那条。

### 3.9 给别的块

- **pin**（`Screenshot/ScreenshotCard.cs`）：
  1. 录屏卡悬停的右下角多一颗「修剪…」（mac `ShotShelf.swift:1296–1307`）：和「压缩」一排、排在它**左边**，间距 4，同样的圆钮；图标 `Glyphs.Cut`（和右键那一项、mac 的剪刀一样），提示、读屏名字 `T("修剪…")`，
     点了调现成的 `Trim(file)`（→ `VideoTrimWindow.ShowAsync(file, showCard: true)`）。压缩出来的那段没有「压缩」、仍有「修剪…」（独自在右下角）；录音卡、GIF 卡没有。卡片小于 120 × 84 时四角都不画，照旧。
  2. `Compress(video)` 里的取消换成 `() => CompressionService.Cancel(video)`：几段能同时压了，不带参数的会把别的卡起的也停掉。
  3. 1333 行那段注释里「压缩一次只做一段「等这一轮做完」」已经不对，删掉那半句。
- **input**（`Shell/HudFrame.cs`）：`FitWidth` 和它的 `Resizing` / `Resize` 没人用了（录屏、录音两条控制条换成了 `Recording/HudWidth.cs`），可以删，`Close` 里停定时器那几行一起；文件头那句「宽度跟着内容走（FitWidth…）」跟着改。
  （主会话并完已经删了，不用再做。）
- **shot**：录制中截图时画布不会被当成一扇窗口选中（`LayeredLayer.Owns` 已经带上它，`WindowList` 不用改）。录完的卡片落地时托盘图标弹一下在你的分支上做了（`ScreenshotCard`、`Clothesline`），录屏卡、录音卡走同一处，**这边不再接一次**。
- **settings**（`App/AutoUpdater.cs` 的 `Blocked`）：加上 `RecordingSaves.Busy`——停下以后还在存的那一会儿不自动装更新（装了也不丢：退出时会等，等不完的下次接着存，只是更新要多等）。
- **pin / shot**（`ShotHistory.Idle`）：加上 `!RecordingSaves.Busy`；那里「收尾是同步的」的注释已经不对。
- **calm**（状态屏 `StatusScreenHost`）：它也在界面线程上调 `SetThreadExecutionState`，和录制的 `RecordingSaves.KeepAwake` 是同一个线程的同一份状态，后调的盖掉先调的（原来录屏就这样）。录着屏进出状态屏会撞上，退出状态屏时补一句 `RecordingSaves.KeepAwake()` 就行。
- **主会话**：`MotionScreenProbe.RunAsync` 每块都加几行，合并时都留。

## 4. 手测（4540–4583，写法照 `HANDTEST.md`；都**没测**）

慢放：手机 240 帧拍屏，或者录屏后逐帧看。标 ★ 的先走。

### 在画面上画

4540. ★ **画得出来、录得进去**：录一块区域、录整屏各一次，点控制条上的画笔 → 它变成强调色、右边多出箭头和矩形，读屏念「在画面上拖动来画，按 Esc 退出」；在画面里拖 → 跟手画出来，下面的窗口不动。停下来看视频：画的都在，控制条不在。
4541. ★ **自己淡掉**：松手 → 停约 2.5 秒，再用约半秒淡掉。连着画三笔，各自到点各自淡。
4542. ★ **不穿透、键盘照旧**：画的时候点下面的按钮、滚滚轮 → 都没反应；先点进记事本再开画笔，打字 → 字照样进记事本。
4543. **三样工具**：箭头、矩形从按下拖到松手；只点一下 → 画笔是一个点，箭头、矩形什么都没有。点亮着的那颗 → 收回一颗、不画了，下面又能点。
4544. **Shift**：按着 Shift 拖矩形是正方形，拖箭头吸在 45° 的倍数；半路松开 Shift 马上变回来。
4545. **颜色、粗细**：先在截图里把箭头改成蓝色粗的、双头 → 录屏里画的箭头也是蓝色粗双头；画笔、矩形各用各的。
4546. **看得清**：在纯白、纯黑、和笔同色的底上各画一笔 → 边上有一圈淡黑，都看得出来。
4547. ★ **控制条一直点得到**：录整屏（控制条在画面里），开着画笔 → 停止、暂停、换工具、拖控制条都点得动；画的线压不到控制条上。
4548. **Esc**：画着按 Esc → 不画了（录屏不停）；没在画时 Esc 照旧给别的程序。画着打开 Kitty 的设置窗，在里面按 Esc → 归设置窗，切回别的程序再按才是不画了。
4549. **暂停**：画着点暂停 → 不画了，画上的照样淡掉；继续以后再点画笔还能画、还录得进去。
4550. **停止、放弃**：屏上还有没淡完的线时停止 / 放弃 → 线、画布当场全没，下面马上能点。
4551. **显示点按开着**：画的地方不另外出圈；不画了以后点按照样出圈。
4552. ★ **录单个窗口**：单击一扇窗口录它，画几笔 → 视频里位置对得上；画的线盖着窗口外的部分不进视频。用键盘挪一下窗口（Win + 方向键）→ 画布跟过去还能画。
4553. **缩放、副屏**：150%、200% 的屏上线的粗细和截图标注一样；录左边那块副屏时画的位置对得上手。
4554. **录屏中截图**：画着时按截图快捷键 → 能框选，截图里没有画的线，悬停不会选中一整块看不见的窗口；视频里线还在。
4555. **大圈跟手**：4K 屏上快速画一个占满屏的圈、拖一个占满屏的矩形 → 跟手，不一顿一顿。

### 控制条、录音条的动画

4556. ★ **画笔展开**：点画笔 → 三颗当场出现，栏从左边长出 68，约 0.25 秒到位、不冲过头，右边的 ✕ ■ 一动不动；不画了收回去。**慢放看**：每一帧 ✕ 和 ■ 的位置。
4557. **展开到一半又收**：连点两下画笔 → 从半路折回去，不顿、不跳。
4558. ★ **倒数 → 录制**：两排交叉淡变约 0.18 秒（看得到旧的数字淡掉），栏往右长出 ■、往左长开；■ 落在录制条的 ● 上。
4559. **倒数**：第一个数出来时不跳，之后每换一个数从小一点弹到原大。
4560. ★ **录音条出现**：从屏幕底边长出来：晚一点点，往上升 8、里面的东西同时从小一点放到原大，起步快、收尾软，几乎不冲过头。原来是平着滑上来。
4561. **待录 → 录着**：两排交叉淡变，往左长出计时和电平，✕ 不动、■ 落在 ● 的位置。
4562. ★ **红点**：出来时弹一下，弹完才开始一明一暗；暂停 → 红点和暂停记号交叉淡变；继续 → 红点**又弹一下**再开始明暗。
4563. **暂停钮**：⏸ 和 ▶ 交叉淡变（不是弹出来），计时跟着淡成灰的 / 淡回来。录屏、录音各看一遍。
4564. **悬停底**：在控制条的钮上移进移出 → 底色约 0.1 秒淡进淡出；按下缩小、松手回来。
4565. **没听到声音**：录音时把麦克风静音 → 5 秒后淡出橙字、栏往左变宽；出声了 → 字淡掉、栏变窄。暂停着的时候字不变。
4566. **减弱动态效果**：系统关掉动画效果 → 栏宽当场换，红点不弹不闪，录音条只淡入，画的线 0.2 秒淡掉。

### 录音开始

4567. ★ **蓝牙耳机**：来源选麦克风、用蓝牙耳机，待录条上点 ● → 两个开关和 ● 当场变淡，界面不卡（能拖控制条）；一两秒后换成录着的样子，计时从 0:00 走起。
4568. ★ **开着的时候反悔**：上一条变淡的那一会儿点 ✕ → 控制条当场没，不留文件；再按一次录音快捷键也是。
4569. **立即开始**：设置 › 录制 打开「按快捷键后立即开始录音」→ 按下后录起来了才出控制条。

### GIF、磁盘、窗口、睡眠

4570. ★ **GIF 预告**：开着 GIF 录 → 到 0:50 计时变橙、写「0:50 / 1:00」，栏往左变宽，读屏念「GIF 最长 1 分钟，快到了」；之后每秒数字照样滚；这时暂停 → 变灰，继续 → 又是橙的；到 1:00 自己停、转 GIF。
4571. ★ **外接盘、网络盘**：保存到 U 盘、移动硬盘、网络共享（`\\电脑\文件夹`）各录 15 秒 → 不会自己停。
4572. **真快满了**：保存到只剩不到 1 GB 的盘 → 几秒后停下、存好，说「磁盘剩余不到 1 GB，已自动停止」。
4573. **网络盘断开**：录到网络共享时拔网线 → 控制条照样走、能点（不卡界面）。
4574. ★ **窗口宽高是奇数**：录一扇宽或高是奇数像素的窗口（拖边调几次），看视频里的小字 → 和屏幕上一样利落，不发虚。
4575. **停止时合盖**：录一段长的（10 分钟以上），点停止后马上合上盖子，过几分钟打开 → 说「已保存录屏」，文件能放，没有「没能存进」。

### 转码、摄像头小窗、修剪

4576. ★ **正忙时再点**：录屏卡上点「压缩」，做到一半在截图历史里对同一段再点「转成 GIF」→ 顶部那条「正在压缩…」再亮一次、写「这一段还没做完」、带「取消」，进度不从头来。
4577. **同时压两段**：两段不同的录屏都点「压缩」→ 都做完；关掉其中一张卡只停那一段（取消只停一段由 pin 块接）。
4578. **重名**：同一段压三次 → 「… 压缩版」「… 压缩版 2」「… 压缩版 3」，前面的都在。
4579. **小窗换大小**：悬停小窗，连着点小、大 → 从半路接着走，不顿一下；拖出屏幕松手 → 滑回来。
4580. **悬停控件**：指针离开小窗约 0.4 秒 → 里面的钮淡掉、条没了；淡到一半移回去 → 接着淡回来。
4581. **修剪窗口**：放着的时候播放头平滑走；← → 一帧一帧挪、画面跟着；空格、Enter、Esc 照旧。
4582. **录屏卡「修剪…」**（pin 块做的钮）：悬停录屏卡 → 右下角「修剪…」在「压缩」左边；点它开修剪窗口。
4583. **逐帧自检**：`KITTY_MOTION_ONLY=rec` 跑 `--motion-screen-test`，八段对着 §7 末尾的期望值看。

### 停下以后存得好不好（第二轮）

4584. ★ **大录像**：录 30 分钟以上、或者存到 U 盘 / 网络盘录 5 分钟，点停止 → 界面不卡，超过 1 秒顶部出「正在存储录屏…」；存好了才出卡片；文件能放、能拖进度条、时长对。存着的时候能再录一段。
4585. ★ **存到一半退出**：「正在存储录屏…」亮着时退出 Kitty → 最多等 20 秒就退；下次打开几秒后说「上次录屏没有正常结束，已保存」，文件名是**开录那一刻**的时间，能放。
4586. ★ **录着时结束进程**（任务管理器）：录屏、录音各一次 → 再打开 Kitty 都找得回来（两条提示先后出，隔几秒），文件夹里不留点开头的文件。
4587. ★ **没存成的不会被下一段盖掉**：存到 U 盘，录屏时拔掉 → 停下，说「录屏没能存进「…」」；保存位置改回本机再录一段，正常存好；插回 U 盘、重开 Kitty → 第一段找回来，存在 U 盘上。没插着重开 → 什么都不说。
4588. ★ **录音写不进去**：存到 U 盘录音，录着拔掉 → 一秒左右自己停下、说「录音意外停止」一类，不再继续走字。
4589. **放弃**：录 10 分钟以上点 ✕ 两下 → 当场收掉、界面不卡；文件夹里什么都不留。录音同样。
4590. **录成 GIF，转到一半退出** → 下次打开说「上次录屏没有正常结束，已保存」，MP4 在文件夹里。
4591. **最后几帧**：开着摄像头小窗、藏着桌面图标录一段停下 → 视频最后一帧小窗还在、桌面图标没冒出来；录成 GIF 循环时不闪。
4592. **找不回来的照实说**：录着时硬关电源（或者把找回前的临时文件截短）→ 说「…没有正常结束，文件打不开」，文件改成了正常的名字。

### 录音、修剪、进度、淡入（第二轮）

4593. **录音时不睡**：系统设成 1 分钟关屏、2 分钟睡眠，只录麦克风 5 分钟不碰键鼠 → 屏幕照常关，录音没断；停下以后照常睡。录系统声音时屏幕也不关。
4594. **开着设备时锁屏**：来源选「两者」、用蓝牙耳机，点开始马上 Win + L → 解锁后没在录，也没留文件。
4595. **修剪窗口的键**：打开后直接按 Enter → 修剪（不是播放）；点过 ▶ 再按 Enter → 还是修剪；空格一直是放 / 停；Tab 走到「取消」按 Enter → 关窗口。
4596. **进度提示**：转 GIF、压缩、修剪各有各的符号，进行中一直轻轻呼吸。压缩一段几百 MB、保存到另一个盘的 → 做完那一下界面不卡。
4597. ★ **淡入**：倒数时出来的录屏控制条、录音条 → 底板和里面的一起淡进来，不是先出一块空底板；还没录时悬停摄像头小窗 → 控件整条淡进来。**录着时**悬停小窗 → 视频里没有控件、也没有一块盖上去的残影。

## 5. 更新日志建议（0.8.0）

| type | 中文 | English |
|---|---|---|
| feat | 录屏时能在画面上画：点录制控制条上的画笔，画线、箭头、矩形，松手几秒后自己淡掉，都录进视频 | Draw on screen while recording: click the pen in the recording controls to add lines, arrows, and rectangles that are captured in the video and fade out a few seconds later |
| ui | 录完的卡片上多了「修剪…」按钮，不用再去右键菜单里找 | The card shown after a screen recording now has a Trim button, so you no longer need the right-click menu |
| ui | 录成 GIF 快到 1 分钟上限时有预告：最后 10 秒计时变成橙色，后面带上「/ 1:00」 | When recording a GIF, the timer turns orange and shows “/ 1:00” for the last 10 seconds before the 1-minute limit |
| ui | 录屏、录音控制条的动画更顺：变宽、暂停、换成录制时都接着上一下走，右边的按钮一直在原地 | Recording controls move more smoothly when they widen, pause, or start recording, and the buttons on the right stay put |
| fix | 用蓝牙耳机录音，点开始后不再卡住一两秒；还没录起来时能取消 | Starting an audio recording with a Bluetooth headset no longer freezes for a second or two, and you can cancel before it begins |
| fix | 录单个窗口时，窗口宽高是奇数像素也不再发虚 | Recordings of a single window are no longer blurry when its width or height is an odd number of pixels |
| fix | 录屏、录音存到网络共享或挂在文件夹里的硬盘时，剩余空间看得准；停止时合上盖子，醒来不再误报没存好 | Free space is now checked correctly when saving to a network share or a drive mounted in a folder, and closing the lid while a recording is stopping no longer reports it as unsaved |
| fix | 很长的录屏、录音停下后不再卡住界面，真存好了才说「已保存」；没等存完就退出、更新或关机的，下次打开自动接着存好 | Stopping a long recording no longer freezes the app, and it’s only reported as saved once it really is; if you quit, update, or shut down before then, saving finishes the next time you open Kitty Tools |
| fix | 录音写不进去时（比如拔掉了硬盘）马上停下并告诉你，不再继续走字却什么都没录上 | If an audio recording can’t be written, for example because the drive was unplugged, it now stops and tells you instead of running on without recording anything |
| fix | 录成 GIF 时有画面没转好，不再删掉原来的录像 | The original recording is now kept if any frame fails to convert while making a GIF |
| fix | 录音时电脑不会自己睡着、把录音打断 | Your PC no longer falls asleep in the middle of an audio recording |
| fix | 修剪录屏时按 Enter 就是修剪，不再变成播放 | Pressing Enter in the trim window now trims the recording instead of playing it |
| fix | 同一段录屏多压缩几次，不再盖掉以前压的；几段能同时压缩 | Compressing the same recording again no longer overwrites earlier results, and several recordings can be compressed at once |

## 6. `MAC-DIFF.md` 要加 / 要删的

**改**：
- 「录制（PLAN-v43）· 录制 HUD、录音控制条」那句「录音条从低 8 的地方升上来，没有 0.94 → 1 的缩放、窗口本身不淡（…内容缩放会露出窗口底色…）」→「录音条从低 8 的地方升上来、整扇淡入，里面的东西从 0.94 放到 1；窗口的底和边框不跟着缩放
  （底、圆角、阴影是 DWM 画的，逐帧改大小跟不上）」。
- 「录屏叠加摄像头 · 悬停控件收起时当场消失」→「录着时悬停控件的底板当场出来、最后一下才没，只有里面的东西淡（整扇淡靠盖一张屏幕照片：录着时会录进视频；这扇窗设了「不进录屏」，收起时也照不到它）；没在录时露面整扇一起淡」。
- 「选区边框 · 换样子时光当场换、线 0.2 秒过渡（mac 都过渡）」→ 删这半句（光的颜色也过渡了）。

**删**：
- 「录制（PLAN-v43）· **压缩**：全 App 一次一段…」整条（和 mac 一样了）。

**加**（「录制」长期例外）：
- **在画面上画**：接鼠标的画布是 1/255 不透明的中灰（全透明的分层窗口点得穿；mac 的透明面板接得到），录进视频的每个像素最多差半级；画着时光标是十字（mac 想换、换不了）；录单个窗口时画布跟着窗口走，画上的线留在屏幕原处、只有落在窗口里的进视频（mac 录的是屏幕上那一块）。
- **剩余空间**：有配额的盘看自己还能写多少（mac 两个口径取大的）。

## 7. 动画和交互对照表

`points/rec.txt` 61 行都在这里（同一件事的并成一行）。「改在哪」没写目录的在 `Recording/`。

### 7.1 `InputOverlay.swift`（点按圈、按键胶囊）

| mac 行 | 是什么 | Windows 现在 | 结果 | 改在哪 |
|---|---|---|---|---|
| 176、179、246、248、250 | 鼠标按下 / 拖动 / 松开的监听和分发：按下出圈、按住跟着走、松开收 | 低级鼠标钩子同样三种，按住时在钩子线程上直接挪 | 一样 | — |
| 208、209、211、213、220 | 键盘监听：别的 App 的、自家窗口的，密码框里的不显示 | 低级键盘钩子一处收全；密码框问系统的焦点 | 一样（来源换成 Windows 的） | — |
| 273、274 | 圈出来 0.5 → 1，pop | `RecordingOverlay.RingAt`，同一根弹簧 | 一样 | — |
| 315、316 | 涟漪 44 → 72，retract | 同上 | 一样 | — |
| 332、333 | 收起的淡出：retract；减弱 0.2 秒 easeInOut；圈、胶囊、画的线共用 | 减弱时是匀速 | **改了** | `Core/RecordingOverlay.FadeOut` |
| 422、424 | 胶囊淡入 0.12 秒 easeOut；减弱 0.2 秒 easeInOut | 匀速 | **改了** | `Core/RecordingOverlay.KeysAt` |
| 428、429 | 胶囊 0.9 → 1，pop；已经露着时换字、改宽当场换 | 同 | 一样 | — |

### 7.2 `RecordCamera.swift`（摄像头小窗）

| mac 行 | 是什么 | Windows 现在 | 结果 | 改在哪 |
|---|---|---|---|---|
| 252 | 换大小：框走 settle；半路又换接着速度 | settle，半路又换从静止重来 | **改了** | `CameraBubble.Glide` |
| 290 | 松手夹回屏里：settle | 同一个 `Glide` | **改了** | 同上 |
| 331、333 | 悬停控件淡入 0.12 秒；淡出到一半又回来接着淡回去 | 里面的东西淡入 0.12 秒；没有淡出，谈不上接着 | **改了**；没在录时连底板一起淡（录着时底板当场出现：做不到，见 7.6） | `CameraControls.Show` |
| 344、345、346 | 离开 0.4 秒后淡出 0.12 秒 | 当场没 | **改了**（底做不到） | `CameraControls.Hide(animated)`、`RecordCamera.OnHover` |
| 378、494、562、568、574、577 | 按住哪儿都能拖、第一下就响应、0 ms 跟手，松手夹回 | `WM_LBUTTONDOWN` / `MOUSEMOVE` / `LBUTTONUP` 同样；另认「鼠标被抢走」当松手 | 一样 | — |
| 379、380、495、522、580、581 | 小窗的指针进出 → 出 / 收控件 | `WM_MOUSEMOVE` + `TrackMouseEvent` | 一样 | — |
| 404、589、611、655、656 | 控件自己的指针进出（从小窗挪到控件上不收） | `PointerEntered` / `PointerExited` | 一样 | — |

形状：mac 只有圆形，没有换形状；三档直径、镜像、占位都一样（PLAN-v52 §7）。

### 7.3 `RecordPen.swift`

| mac 行 | 是什么 | Windows 现在 | 结果 | 改在哪 |
|---|---|---|---|---|
| 154 | 按下：起一笔，第一下就响应 | 没有 | **做了** | `RecordPen.OnMessage` |
| 158 | 拖：加一个点，Shift 每次现看，当场换路径没有动画 | 没有 | **做了**（一帧跟一次） | `RecordPen.Extend` |
| 164 | 松手：留 2.5 秒再 retract 淡掉 | 没有 | **做了** | `RecordPen.End`、`Core/RecordPenRules.AlphaAt` |

### 7.4 `RecordingHUD.swift`（录制控制条、录音控制条）

| mac 行 | 是什么 | Windows 现在 | 结果 | 改在哪 |
|---|---|---|---|---|
| 270 | 录屏条出现：settle 淡入 | 0.18 秒 easeOut 淡入 | **改了**：里面走 settle，倒数时出来的底板 0.12 秒淡进来（没倒数、已经在录的底板当场出现，见 7.6） | `HudParts.Appear`、`RecordingHud.Fit` |
| 392、394 | 换形态、暂停 / 继续、橙字出收：交叉淡变 0.18 秒 | 只有新的淡入，旧的当场没；暂停钮是弹出来的；计时变淡当场跳；橙字收起当场没 | **改了** | `HudParts.Trade` / `PauseButton` / `Dot`、`RecordingHud`、`AudioHud` |
| 648 | 按钮以外的地方按住拖 | `HudFrame.EnableDrag` | 一样 | — |
| 661 | 栏宽走 settle、右边线不动、半路接着速度 | 0.25 秒手写缓动、15 毫秒的定时器；半路重来，往右长的那一次右边线会停在半路 | **改了** | `HudWidth.cs` |
| 943、944 | 红点 0.3 → 1，pop；**继续时也弹** | 只在第一次出来时弹 | **改了** | `HudParts.Dot.Show` |
| 955、958 | 呼吸 1 ↔ 0.45、一程 0.6 秒 easeInEaseOut，弹完才开始；锁屏、熄屏停下 | 和弹出来同时开始、缓动没指定 | **改了**。锁屏时停：不用，在系统合成器里跑，屏幕熄了它就不画 | `HudParts.Breathe` |
| 1000 | 声音图标、开关换图 `.replace`，只有变了的那颗 | 声音图标、来源开关是弹出来的，摄像头那颗是淡入 | **改了**（摄像头那颗） | `RecordingHud.RefreshCamera` |
| 1064、1065、1077、1082 | 倒数的数字每换一个从 0.85 弹到 1，第一个不跳 | 第一个也跳 | **改了** | `RecordingHud.EnterCountdown` |

清单里没有、顺着同一个文件读到的：

| mac | 是什么 | Windows 现在 | 结果 | 改在哪 |
|---|---|---|---|---|
| `EditorToolbar:27` `grow(.bottom)` | 录音条从底边长出来：晚 0.04 秒、升 8、0.94 → 1、弹簧 (0.32, 0.18)、淡入 0.12 秒 | 0.25 秒手写缓动升 8、淡入 0.18 秒，不缩放 | **改了**，整扇一起淡（窗口的底不缩放：做不到） | `HudParts.AppearFromBottom`、`WindowReveal.WhenDrawn(fades)` |
| `BarButton.setHover` / `press` | 悬停底 0.10 秒；按下 0.90、0.12 秒 | 悬停底 0.083 秒（系统模板写死）；按下一样 | **改了** | `HudParts.Skin` |
| `Ticker.swift` | 数字滚动 0.6 行高 snap + 0.12 秒淡；换颜色整行换 | 同（`TickerText`） | 一样 | — |
| `applyClock` 402–414 | GIF 最后 10 秒变橙、带「/ 1:00」 | 没有 | **做了** | `RecordingHud.ShowClock` |
| `setDrawing` | 三颗当场出收，HUD 抬高一层 | 没有 | **做了** | `RecordingHud.ShowPens` / `Raise` |
| `closeClicked` | ✕ 第一下变红、2 秒恢复，颜色当场换 | 同 | 一样 | — |
| `ignoresStop` | 刚换上来的头 0.5 秒不认 ■ | 同 | 一样 | — |
| `setStarting` | 开设备时两个开关和 ● 0.35、✕ 能取消 | 界面卡住，先换成录着的样子 | **改了** | `AudioHost.StartAsync`、`AudioHud.SetStarting` |
| `LevelMeter` | 24 根、每秒 20 次当场换、−1 dB 以上橙 | 同 | 一样 | — |
| `setSilent` | 暂停着不看，写着的留着 | 一暂停就收起 | **改了** | `AudioHud.Refresh` |
| `close()` | 停止那一刻当场收 | 同（`WindowReveal.HideNow`） | 一样 | — |

### 7.5 边框、转码、修剪

| mac | 是什么 | Windows 现在 | 结果 | 改在哪 |
|---|---|---|---|---|
| `ScrollBorderView.applyAmbient` | 倒数蚂蚁线 [8, 6] 0.5 秒一轮；录着实线、光 0.4；暂停灰虚线 [6, 4] 没有光；长截图呼吸 0.25 ↔ 0.6 | 同（`RecordingFrameRules`） | 一样 | — |
| `applyColor` | 线和光的颜色 0.2 秒过渡 | 只有线过渡 | **改了** | `RecordingFrame.PaintGlow` |
| `VideoJob.start` 忙时 | 把那条进度再亮一次、带「取消」 | 另出一条警告 | **改了** | `VideoJobs.TryBegin` |
| `VideoJob` 按文件登记 | 几段同时做 | 压缩全 App 一段 | **改了** | `CompressionService` |
| `compressedTarget` | 重名接着编号 | 第三次盖掉第二次 | **改了** | `Core/CompressionRules.OutputPath` |
| `island.progress` | 百分比变了才报，进度条跟着走 | 同（提示归 island 块） | 一样 | — |
| `VideoJob` 的符号 | 三样各有各的，进行中一直呼吸 | 没有符号，不呼吸 | **改了** | `VideoJobs.TryBegin` |
| `ScreenRecorder.finalize` | 停下后异步收尾，超过 1 秒出「正在存储录屏…」 | 界面线程上干等，最多 20 秒 | **改了** | `RecordingSaves.WaitAsync` |
| 系统的修剪条 | 播放头平滑走、方向键一帧一帧、空格放停、Enter / Esc | 播放头每 50 毫秒跳一下、没有方向键 | **改了** | `VideoTrimWindow.Roll` / `Step` |

### 7.6 做不到（3 处）

| 哪里 | 为什么 |
|---|---|
| 录音条：窗口的**底和边框**不跟着从 0.94 放大（淡入跟） | 底、圆角、阴影是 DWM 画的，逐帧改大小跟不上 |
| **录着屏的时候**：悬停控件、没倒数的录屏条露面时底板当场出现；悬停控件收起时底板最后一下才没（录不录都是） | 整扇淡靠 `PanelStandIn` 盖一张屏幕照片：照片那扇窗录得进视频（分层窗口再设「不进录屏」连屏幕上都不显示，PLAN-v47 §5 第 2 条）；这两扇窗自己设了「不进录屏」，收起时从屏幕上照不到，`Cover` 没有东西可盖 |
| 摄像头小窗的读屏动作（小号 / 中号 / 大号 / 关掉） | 窗口是自己画的，没有 UIA 提供者（MAC-DIFF 已有，这次没动） |

### 7.7 逐帧自检的期望值（`KITTY_MOTION_ONLY=rec`）

| 段 | 看什么 |
|---|---|
| `rec-01-audio-appear` | 外框的上边从低 8 升到位，约 0.25 秒基本到位（冲过头不到 1 像素），0.45 秒内停稳；整扇（底板、边框、里面的）一起 0.12 秒到位，没有先出一块空底板 |
| `rec-02-audio-started` | 外框的**右边每一帧都不变**，左边单调往左、不冲过头，约 0.35 秒停稳；0.18 秒里新旧两排都看得见 |
| `rec-03-countdown` | 外框的位置大小不动，0.12 秒淡进来；里面约 0.35 秒淡满，数字不缩放 |
| `rec-04-number` | 外框不动；只有数字那一块变，0.85 → 冲过一点 → 1 |
| `rec-05-recording` | 右边往右长 32 × 缩放，左边往左长；两边同时走、约 0.35 秒停稳 |
| `rec-06-pen-open` | 右边不变，左边往左 68 × 缩放 |
| `rec-07-pen-strokes` | 三笔当场出现，2.5 秒内一个像素不变，之后约 0.5 秒淡完（前快后慢） |
| `rec-08-pen-close` | 右边不变，左边收回 68 × 缩放 |

### 7.8 新功能细节核对

| 规格（`rec.md`） | 代码 |
|---|---|
| 三颗的先后、符号、强调色、提示、读屏名字 | `RecordPenRules.Tools`、`RecordingHud.ShowPens`（符号同截图工具栏 `ToolGlyph`） |
| 点亮着的 = 不画了；换工具不再播报 | `RecordPen.Toggle` |
| Esc 只在画的时候挂；自家窗口在前台时归它 | `RecordPen.OnForegroundChanged` |
| 暂停、停止、放弃 = 不画了；停止、放弃全清 | `RecordingHost.TogglePause` / `StopCore` / `Abandon` |
| 右键、滚轮不穿下去；不激活 | `RecordPen.OnMessage` |
| 样式用那个工具上次的；箭头单 / 双头 | `RecordPen.Begin`、`Draw` |
| 淡黑 0.22、每边 1；圆头；矩形圆角 3；没拖开不画；点一下是个点 | `RecordPenRules`、`RecordPen.Draw` |
| 没有撤销、清空、设置项 | 没做，同 mac |
| 画的地方不出点按圈 | `RecordingHost.ShowsClick` |
| 截图拍不到、录屏那几帧补画 | `LayeredLayer` + `CaptureCover`、`WgcRecorder.TakesPen` |
| GIF 计时从 0:50 起、暂停仍是灰、只念一次 | `GifRules.Clock`、`RecordingHud.ShowClock` |
| 剩余空间 1 GB、5 秒一次、主线程外、不叠着问、暂停不看 | `DiskRoom`、`RecordingHost` / `AudioHost.CheckDiskAsync` |

## 8. 复查（2026-12-31，第二轮）

复查报告 15 条：**改了 14 条，1 条不改**。「在哪」没写目录的在 `Recording/`。

| 条 | 说的是 | 怎么处理 | 在哪 |
|---|---|---|---|
| 1 必修 | 大录像 20 秒没写完也说「已保存」，还把「进行中」划掉；等的时候界面卡死 | **改了**：等一个 `Task`，真存好了才说、才划；超过 1 秒出「正在存储…」；退出时等一等，等不完的下次接着存 | `RecordingFile.Settle`、`RecordingSaves` |
| 2 必修 | 录音写不进去照样走字 | **改了**：`Write` 交回 false 就停下收尾，界面一秒内报「录音意外停止」、存已录的 | `AudioRecorder.Run` |
| 3 | 转存超时后任务还占着文件；恢复失败不告诉人 | **改了**：没有总时限，60 秒没往前走才叫停、停了再改名；恢复也先写到旁边再改名，不成的提示「上次录屏没有正常结束」+ 在哪 + 「在资源管理器中显示」 | `Mp4Remux.Run`、`RecordingFile.Land`、`RecordingSaves.RecoverAsync` |
| 4 | 没存成的那段，再录一次就被盖掉 | **改了**：当场先试着改成正常的名字（5 次），不成的记在一列里，最多 20 段 | `RecordFiles.Add`、`RecordingSaves.Begin` |
| 5 | 放弃也先整段转存一遍，可能反而留在盘上 | **改了**：标记不要了，收尾直接删；界面不等 | `RecordingFile.Discard` |
| 6 | GIF 丢帧也算成功，还删 MP4 | **改了**：一帧解不出来就算没转成，MP4 照常存成录屏 | `GifService.ConvertAsync` |
| 7 | 三样进度没有符号、不呼吸 | **改了** | `VideoJobs.TryBegin` |
| 8 | 修剪窗口的 Enter、空格被按钮吃掉 | **改了**：先于按钮收；焦点用键盘走到「取消」上的照按钮的来 | `VideoTrimWindow.OnKeyDown` |
| 9 | 锁屏落在开录音设备那一两秒 | **改了**：开着的时候按要开的是哪几路答 | `AudioHost.RecordsSystemAudio` |
| 10 | 找回来的用现在的时刻起名 | **改了**：用临时文件的创建时间 | `RecordingSaves.Recover` |
| 11 | 做完那一下在界面线程上跨盘挪文件 | **改了**：三处都放进线程池 | `GifService`、`CompressionService`、`TrimService` |
| 12 | 退出时录音设备还在开，留个小文件 | **改了**：等它开完（最多 3 秒）、删掉 | `AudioHost.DropOpening` |
| 13 | 转存读到空样本就停、还当成功 | **改了**：每一路都读到头才算完，中途断的当没转成、分段的原样改名 | `Mp4Remux` |
| 14 | WGC 没开成，前一份空的临时文件留着 | **改了**：一帧都没写的收尾时删掉 | `RecordingFile.Settle(empty)` |
| 15 | 断了的网络盘上查剩余空间一直不回来 | **不改**：后果只是这一次录制不再看剩余空间，mac 一样；加时限也停不下已经卡在系统里的那次调用 | `DiskRoom` |

顺着同类再过一遍，另外改掉的：

- WGC 录屏出错退出时没把声音设备放掉，麦克风一直占着（`WgcRecorder.Run` 的收尾）。
- 停止的那一刻先收摄像头小窗、显示回桌面图标，视频最后几帧里没有小窗：改成等画面真停了再收（`RecordingHost.HaltAsync`）。
- 录音时不管电脑睡不睡（`RecordingSaves.KeepAwake`）。
- 录着时把盘拔了，说的是「没有录下内容」：录下的在那个盘上，改成「没能存进」；看文件在不在也挪出界面线程（`RecordingHost.NotSaved`）。

**别的块留的话**：整扇淡入（R470）接在录屏条、录音条、没在录时的悬停控件上；mac 停止、放弃时这几条都是当场没，不淡出。托盘「弹一下」由 shot 块接在卡片落地那一处，录屏卡、录音卡一起有了。`HudFrame.FitWidth` 主会话已经删掉。
