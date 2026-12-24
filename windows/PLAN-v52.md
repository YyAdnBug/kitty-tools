# Kitty Tools Windows 版：第五十二版方案（PLAN-v47「camera」块：录屏叠加摄像头、录制条、录制界面复查）

2026-12-22。PLAN-v47 §2 的 camera 一块：mac 0.12.0 更新日志第 4 条「录屏能叠加摄像头」、录制条接控制条（`d15b4933`），旧账「角落视频卡里压缩过的不再出压缩」，
再把录制条、倒数、录制控制条、录音控制条、视频卡、录音卡、修剪窗口对着 mac `f50c5fbe` 整个过一遍。

**2026-12-25 在 Windows 上编过、单测全过、核过一遍**，改了什么、哪些没测在 `REVIEW.md`「PLAN-v47」的核验结果；下面是当时写的：
**状态：在 Mac 上写的，一行没编译、没跑单测、没上机。** 分支 `claude/win-v47-camera`（从 `claude/win-v47` 的 `d20f762e` 切），交接 R281–R288，手测 3710–3769。
2026-12-23 另一个会话对着 mac 独立复查，列了 41 条加 E1–E6：归这一块的 32 条和 E1、E2、E4、E6 都改了（§1「复查后改的」），归 shot、log 块的没动。
规格 `reference/mac-0.12/c2-camera.md`（先写的规格后写的代码；第五节是「Windows 怎么对上」）。
`REVIEW.md`、`HANDTEST.md`、`MAC-DIFF.md`、`STATUS.md`、`AGENTS.md`、`changelog.json`、`Directory.Build.props` 没碰。

- 对照的 mac：`128effc9` `df0027c9` `a0f0c4d5`（小窗）、`d15b4933`（控制条接在拖过的录制条那里），样子以 `f50c5fbe` 为准。路径相对 `windows/`，App 工程省掉 `KittyTools/`。
- 设置同步表：**Shared +1**（`screenRecordCameraSize`，`SettingsSyncTests` 137 → 138；合并时按合完的实际数写），**C 组 +0**。没有要迁移的（`Settings.Version`、`Schema.Steps` 不动）。没用临时热键号（948–950 空着）。
- `NativeMethods.txt` 没加东西（要的几个 P/Invoke 写在类里，照 `ShotToss`、`ClotheslineLayer` 的写法）。`SettingsIndex` 没加行（mac 设置里就没有摄像头的行）。

- 新文件：`Recording/CameraBubble.cs`（小窗）、`CameraFeed.cs`（取画面）、`CameraControls.cs`（悬停控件）、`RecordCamera.cs`（总管）、`RecordingAccess.cs`（授权）、
  `InputOverlay.cs`（点按圈、按键胶囊的小窗口）、`InputMarks.cs`（它们怎么画）、`LayeredLayer.cs`（一扇点穿的分层小窗口，圈、胶囊、边框的发光共用）、`CaptureCover.cs`（截图那一下一起让开），
  `Screenshot/ScreenshotSession.Camera.cs`、`SelectionOverlayWindow.Camera.cs`（框选时）、`App/Settings.Camera.cs`、`App/UiSnapshotProbe.Camera.cs`、`KittyTools.Core/RecordCameraRules.cs`、
  `KittyTools.Tests/RecordCameraTests.cs`、`RecordingOverlayTests.cs`。大改的：`RecordingFrame.cs`、`RecordingEffects.cs`、`InputHooks.cs`、`RecordingHost.cs`、`RecordingHud.cs`、`AudioHud.cs`、`WgcRecorder.cs`、`KittyTools.Core/RecordingOverlay.cs`、`RecordingFrameRules.cs`。

## 1. 逐条对照

| mac | 提交 | Windows 原来 | 怎么做 | R | 规模 |
|---|---|---|---|---|---|
| 圆形摄像头小窗：三档、镜像、占位、拖、夹回屏里、悬停控件 | `128effc9` `a0f0c4d5` | 没有 | **照做**：分层窗口自己画（透明 WinUI 窗口在用户机器上是白的），`Recording/CameraBubble.cs`、`CameraControls.cs` | R281 | 大 |
| 开、停摄像头，断开、被占着、没有摄像头 | `128effc9` `df0027c9` | 没有 | **照做**，全在主线程外：`Recording/CameraFeed.cs`（`MediaCapture` + `MediaFrameReader`，先共享再独占） | R282 | 中 |
| 录制条上一颗开关；框选时跟着选区、让开录制条；✕ 关掉时开关跟着变 | `128effc9` `df0027c9` | 录制条四颗开关 | **照做**：`BuildRecordBar` 多一颗，其余在 `ScreenshotSession.Camera.cs`、`SelectionOverlayWindow.Camera.cs` | R283 | 中 |
| 录制中控制条上能开关；暂停锁屏先停；停录时文件写完才收；授权并成一条、录完才打开设置页 | `128effc9` `df0027c9` | 没有；麦克风没授权在开录那一刻才知道 | **照做**：`Recording/RecordCamera.cs`、`RecordingAccess.cs`；麦克风的授权跟着提前到倒数前 | R284 | 中 |
| 录屏录得到小窗 | `128effc9`（过滤器例外） | — | 录屏幕：系统自己录进去。**录单个窗口**（Windows 才有这条）：录制线程每帧自己画进去；点按圈、按键胶囊同一条路 | R285 | 中 |
| 录屏中截图：小窗不接鼠标、截图里没有它 | `df0027c9` | — | **照做**：拍得到它时才让，那一下变全透明，录制线程补画那几帧；点按圈、按键胶囊、选区边框一起 | R286 | 小 |
| 控制条接在拖过的录制条那里，压过这块屏记着的位置、不记成这块屏的 | `d15b4933` | 有录制条的位置就用，但「这块屏拖过的」压过它；整屏时也跟录制条 | **照做**：先后换成 mac 的（`HudPlacement.Anchor`） | R284 | 小 |
| 设置：`screenRecordCamera`（不同步、导出）、`screenRecordCameraSize`（同步） | `128effc9` | 没有 | **照做** | R287 | 小 |
| 录制条、倒数、控制条、录音条整个过一遍 | `f50c5fbe` | 字色三档、分隔线、间距、悬停底和 mac 差一点；录音条红点夹在两行中间；● 和 ■ 差 2.5 | **照做**，见 §7 C2-11–C2-14 | R288 | 小 |
| 旧账：角落视频卡压缩过的不再出「压缩」 | — | **代码里早就不出了**（`ScreenshotCard.cs` 悬停角钮、右键两处都看 `CompressionRules.IsCompressed`），只是 `MAC-DIFF.md` 那句没删 | 删那句（§6） | — | — |

复查时顺手修的（不在 mac 那几个提交里）：

- **点按圈画歪**（R288）：坐标减了两次选区原点，选区不从屏幕左上角开始、录一扇不在左上角的窗口时圈不在点的地方。`InputHooks` 改成交出屏幕坐标，录制线程换算。（复查后圈和胶囊整个重做了，见下表。）
- 点在录不进画面的自家窗口（控制条、角落卡、小窗）上不画圈，照 mac `InputOverlay.showsClick(onOwnWindow:)`。
- **倒数中再按录屏快捷键 = 取消**（mac `screenRecord`）；原来会再开一层框选。
- **暂停中锁屏 / 睡眠不结束录制**（mac `keepsPaused`，拍板 Q2），录屏、录音都是；原来一律停掉存下。开着摄像头暂停、只是熄屏（没锁）时摄像头同样停、亮屏再开。
- **倒数中锁屏、睡眠、被录的那块屏拔了 / 改了分辨率 = 取消**（mac `observeInterruptions`）；原来锁着屏也数完、对着锁屏界面开录。
- **录屏和录音同时只录一个**（mac `recordingBlocker`）：正在录音时按录屏快捷键说「正在录音 · 先停止这一段再录」，反过来「正在录屏 · …」；原来两样会叠着录。录音待录不算在录。

不跟：没有。做不到的几处写在 §6。

### 复查后改的（2026-12-23）

编号是复查清单的。每一行都对着 mac 的源码核过再改。

| 编号 | 原来 | 现在 | 提交 |
|---|---|---|---|
| **1**（高） | 录着时改分辨率、转方向，或者写帧失败，录制线程自己停了，控制条照样走，后面的全没录上 | 按停止收尾、存下已录的：屏变了说「屏幕有变化，已自动停止」，别的说「录制意外结束」；GDI 退路自己看屏的范围和缩放 | `667c3ac1` |
| E4 | 改名、重封装失败时照样说「已保存录屏」，临时文件再也找不回 | 「录屏没能存进「…」· 录下的还在，下次打开 Kitty Tools 时再存一次」，按钮带去看那份；录音同样 | `667c3ac1` |
| 7 | 倒数时要录的窗口关了，倒数条留在屏上，点哪都没反应 | 控制条跟着收 | `667c3ac1` |
| 38 前半 | 磁盘 10 秒看一次、暂停着也看：暂停时盘被写满，录屏自己结束 | 5 秒一次，暂停着不看 | `667c3ac1` |
| 11 | 点按圈和按键胶囊只画进视频，录的人自己看不到；GDI 退路一个都不画 | 真的盖在屏上的点穿小窗口，录屏幕时系统照实录进去；录单个窗口、截图让开的那几帧才往画面上补画 | `d0debd69` |
| 5、13 | 圈是又细又淡的一圈，颜色写死，一松手就没，拖动不跟，中键没有 | 44 的强调色圆盘带白边，弹出来、松手扩开淡掉，轻点至少留 0.2 秒，按住拖着走；右键、中键、侧键是空心环 | `d0debd69` |
| 12、15、E1 | 胶囊只留最后一个键，矮、半透明，高分屏上更小；翻页键、Home、End、小键盘按了不显示；右 Ctrl + C 写成 Ctrl + Alt + C | 接着写、写「×n」、放不下从左边丢、停手 1.6 秒收；高 46、字 24、底不透明，按屏幕缩放；补上那些键；不再多写 Alt | `d0debd69` |
| 6 | 画面不动时圈和胶囊卡在视频里或者不出来；这时开摄像头会把旧胶囊当成干净的底 | 到点自己收；录单个窗口时画面不动也照样补画、收掉，底始终是没画过东西的那一帧 | `d0debd69` |
| 25 | 截图拍的地方离小窗很远，也让它消失一下 | 拍得到才让；圈、胶囊、边框一起归它管（`CaptureCover`） | `d0debd69` |
| 4、26 | 最大化的窗口被当成整屏，控制条跳到屏幕底部正中；整屏录制的倒数条偏左 16 | 铺满整块屏才算整屏；倒数条按自己的宽居中 | `d0debd69` |
| **14**、E2 | 在密码框里打的字会录进视频，别的程序的也会 | 每按一个键问一次系统焦点在不在密码框里，在就不显示 | `c0a2d21a` |
| 34 更新那半、E6 | 正在装更新时照样开录，录到一半被重启截断；`RecordingHud.Anchor` 和 shot 块两种写法 | 「正在更新 · 装好会自动重新打开，之后再录屏 / 录音」，不开；`Anchor` 换成 shot 的元组 | `c0a2d21a` |
| 22、36 | 边框一直是实线、没有发光；换了强调色要重启才跟 | 倒数走蚂蚁线、暂停是静止的灰虚线、线外面有光；颜色每次现取 | `f60372fb` |
| 8 | 录单个窗口时挪了窗口，小窗留在原处、从视频里跑出去 | 没拖过的小窗跟着窗口走 | `f60372fb` |
| 19、20、24、28–31 | 「再点一次放弃」多红 1 秒、那 1 秒点了不放弃；倒数那颗是系统按钮的皮；数字和小字没对齐；淡变 0.12 秒；按下没有过渡；▶ 偏左；断了的图标直接换 | 都照 mac：正好 2 秒、同一套皮、基线对齐、0.18 秒、0.12 秒缩到 0.90、往右挪 1、淡着换 | `780b9b8a` |
| 21 | 待录的录音条要到倒数完才收，整屏录制时两条叠着 | 确认选区那一刻就收 | `780b9b8a` |
| 18 录音条那半、27、32 控制条那半、35、38 后半 | 麦克风关着时不提醒蓝牙；读数念「0:12」、待录没有读数；读屏名、播报缺第二行；录音条橙字限宽、没有提示、说两遍；开录多念一句「录成 GIF」 | 关着也提醒；念「已录 12 秒」「还没开始录」；整句；橙字不限宽、悬停出整句、只念一遍；只念「开始录屏」 | `780b9b8a` |
| 33、39、41 | 关着的摄像头图标，斜线旁的缝是一条实色；刚点开还没画面时截图，小窗能被拖；小窗没等到锁时新位置丢了 | 整颗用路径画、缝留空；正在开也算，一样不接鼠标；先记着、下一帧补 | `780b9b8a` |

另外自己又对出来的三处（`bba3e631`）：别的程序代点的鼠标（远程控制软件）也画圈，mac 一律画，原来跳过了；暂停着挪了被录的窗口再截图，边框也让开；`RecordingHost._region` 的声明和赋值换成和 shot 块一字不差（空跑合并时看到的：不改的话 git 会不声不响合出两份，编不过）。

没改的：

- **归 shot 块**（它重写过那几个方法，两边都改会撞）：2、3、9、10、16、17、23、37、40、E5，18 和 32 里录制条的那几颗，34 里截图中按 R 的那两句。
- **归 log 块**：E3（录着时点「更新」不拦），它的分支里已经改了。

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
10. **截图的那一下小窗闪一下**（不到 0.1 秒）：分层窗口设不了「不进截图」（设了连屏幕上都不显示）。小窗、点按圈、按键胶囊、选区边框共用一个开关（`CaptureCover`），
    **拍的那一块里没有它们就不让**：在别的屏、远处截图时录着的那块什么都不闪。长截图期间一直让开，停拍 0.6 秒后回来；这段时间的录屏里照样有小窗、圈和胶囊（录制线程补画）。
11. **醒来还锁着时不开摄像头**：等解锁；醒来、亮屏时不用登录的当时就开（mac 只有解锁和继续两个时机，只熄屏没锁的要等到点继续）。
12. **自检的假摄像头**：测试档里 `KITTY_FAKE_CAMERA=pattern`（左粉右蓝的图案、一条白线来回走）/ `drop`（5 秒后断开）/ `none` / `busy` / `denied` / `denied-desktop`，没有摄像头的电脑、虚拟机也走得到每一条。正式版不认。
13. **停掉的摄像头开不回来**（锁着时拔掉了、刚醒来还没认回来）：还暂停着就留着占位，点继续时再试一次（同 mac）；已经接着录了就当断开——收掉、提示「摄像头断开了」。mac 会把灰圆一直录进画面。

下面是复查后定的：

14. **圈一个一扇、胶囊一扇小窗口**，不铺一整块透明窗口（mac 是盖满被录区域的一块）：4K 上那样每一帧要传 33 MB。动画在 UI 线程上一帧一帧画（mac 交给渲染服务），主线程卡一下它跟着卡；只在有圈、有胶囊时跑，放完就停。
    最多同时 16 个圈，再多的丢最早的；缩放、强调色、减弱动态效果在按下的那一刻记住。都裁在被录的区域里，控制条拖到胶囊那里会叠着（同 mac）。
15. **键名用 Windows 的写法**：「Ctrl+Shift+S」（和快捷键页一样）、方向键画箭头、小键盘写它上面的字、翻页那几颗写 PgUp、PgDn、Home、End、Insert，记号之间空一格；没有名字的键不显示（mac 写「#键码」）。
16. **别的程序代发的键不显示**（屏幕键盘、改键软件、远程控制、密码管理器自动填的），原来就是这样，没有改成 mac 的「只不算自己发的」：装着改键软件时真键和它补发的键都收得到，会一下显示两个；
    密码管理器往没有密码框的地方（终端）自动打的密码也会录进去。代点的鼠标没有这两个问题，照画。
17. **密码框在按下的那一刻就问系统**，0.3 秒问不出来（那个程序卡着）当是密码框；密码之后的半秒也不显示（最后一位一打完框就关掉的 PIN）。宁可少显示一个键，不把密码录进去。
18. **录制线程自己停了，最多晚 1 秒收尾**：每秒看一次。屏变了的那种由录制线程当场说，不等这一秒。
19. **没存成的不当场重试**：录下的留着、记下来，下次打开 Kitty Tools 时按「上次录屏没有正常结束」再存一次（mac 只在访达里选中它）。
20. **正在更新时在三处挡**：按录屏快捷键、录音（出来和按 ● 各一次）、选区确认那一刻（框选着的时候更新才开始装）。
21. **边框还是四条细窗口**：虚线的缝填一种近乎黑的颜色、设成整扇窗口的透明色，只在画虚线时才开——万一哪台机器不认，缝是黑的，看着仍是虚线。发光另是四扇，只画线外面那半圈（里半圈会录进视频、拼进长截图）；
    贴着屏幕边收进选区里的几条一直是实线、没有光。录屏的光停在 0.4 不呼吸（同 mac）；换样子时线的颜色过渡 0.2 秒，光当场换；减弱动态效果时虚线不走；不倒数（0 秒）直接是实线。
    长截图那一套（光呼吸、自动滚动换成蚂蚁线）也在 `RecordingFrame` 里做了，没动 shot 块的文件。
22. **录单个窗口时没拖过的小窗跟着窗口走**：每 0.2 秒看一次，贴到窗口的右下角。拖过的留在屏幕原处，关掉的不会自己回来。
23. **录音条的橙字只写录到一半断了的**；一开始就没打开的只出一条提示（「这段录音不带麦克风」「这段录音不带系统声音」），「没听到声音」也只在麦克风真的打开了时才看。
24. 几处小的：倒数的小字往上抬 2.5（按两种字号的下沿算的，真机看一眼）；摄像头的图标开、关都自己画（斜线粗 1.3、旁边的缝 1.1 留空，边对着整像素）；读屏名里的换行换成逗号。

## 3. 交接（Windows 那边编译后先核对的）

- **R281 小窗**（`Recording/CameraBubble.cs`、`CameraControls.cs`）。先核：
  1. 编译（`HCURSOR(IntPtr)`、`UpdateLayeredWindow` 的指针参数、`Monitor.TryEnter`）。
  2. 线程：小窗开着时打开设置窗、启动器，小窗里的画面**不能停**；反复拖、换大小、同时截图几十次，不能卡死（两边都要画时 UI 线程最多等 100 ms，没等到的位置记着、下一帧补）。
     `UpdateLayeredWindow` 从别的线程调、不带位置：如果发现它会等 UI 线程，改成 `DispatcherQueue` 里交（`Paint` 只画、`Present` 投回去）。
  3. 屏上看圆边、投影、四周没有黑框白框；100% / 150% / 200% 各看一眼；`Segoe Fluent Icons`（Win10 是 `Segoe MDL2 Assets`）的 EA0C 是实心摄像机。
  4. 悬停控件淡入、按钮能点（窗口不激活）。
  5. 小窗自己登记了显示器开关的通知（`RegisterPowerSettingNotification`，同 `ReminderCenter`）：暂停着熄屏、亮屏各来一次（3756）。
  6. 圈、胶囊、边框的发光是同一种分层窗口（`LayeredLayer.cs`，只在 UI 线程上用）。只换整体透明度时来源给空（`Fade`），调法和真机验过的 `ReminderGlow.SetAlpha` 一样。
- **R282 取画面**（`Recording/CameraFeed.cs`）。先核：Release AOT 下 `MediaFrameSourceGroup.FindAllAsync`、`FrameSources[...]`、`FrameArrived` 都能用；共享的方式没有别的程序开着时出不出画面
  （日志 `record.camera-shared-failed` 之后有没有 `record.camera-opened`）；`record.camera-opened ms=` 记几个数；停下后相机灯灭、`record.camera-stopped ms=`；拔掉时走 `Failed` 还是 5 秒没画面。
  连着点几次开关：后一次等前一次放开了再开（最多等 2 秒），日志里 `record.camera-stopped` 在下一次 `record.camera-opened` 前面，不误报「可能被别的 App 占着」。
- **R283 框选**（`ScreenshotSession.Camera.cs`、`SelectionOverlayWindow.Camera.cs`）。先核：小窗在遮罩**上面**看得见、拖得动（遮罩拿前台后靠 `CameraBubble.Raise` 提回来）；拖选区时跟手；多屏时点另一块屏的遮罩不会盖住它。
  **给 shot 块**：录制条能拖以后，拖到的位置照旧存 `_toolbarOrigin` 就行——`RecordBarFrame()`（小窗让开它）和 `RecordBarBounds()` 的第二个值（是不是拖开的，控制条接在那里）都读它；换了存法改这两处。
- **R284 录制中**（`RecordCamera.cs`、`RecordingAccess.cs`、`RecordingHud.cs`、`RecordingCountdown.cs`、`HudPlacement.Anchor`）。先核：摆位先后的四种（§4 3740–3743）；`RecordingCountdown.Start` 现在是 `async void`，没开摄像头时一路同步走完、和以前一样；倒数中按 Win+L（3755）锁屏的通知来得及取消，解锁后没有在录。
  复查后加的（`RecordingHost.cs`、`RecordingCountdown.cs`、`AudioHost.cs`、`SnippetTyping.FocusIsPassword`），先核：
  1. **录着时改被录那块屏的分辨率**（3764）：WGC 和 GDI 两条路都要停下、文件能放；日志有 `record.interrupted`。改别的屏照录。
  2. **没存成**（3765）：`recorder.Stop()` 交回空的那一支，临时文件还在、下次启动 `RecoverOnStartupAsync` 找得回；放弃的删干净、不会被找回。
  3. **密码框**（3763）：每按一个键在线程池上问一次系统焦点。看打字快时胶囊跟不跟得上、先后乱不乱；浏览器里的密码框认不认得出。
  4. **正在更新**（3769）：`AutoUpdater.IsBusy` 的意思 log 块改准了再核（没合之前，后台悄悄下载时也会说「正在更新」）。
- **R285 录单个窗口**（`WgcRecorder.Decorate` / `Redraw`、`WgcEffects.DrawCamera` / `DrawInput`）。先核：
  `KITTY_FAKE_CAMERA=pattern KittyTools.exe --record-test=10 --record-camera`（录测试图案那扇窗口）和 `--record-region=10 --record-camera`（录一块屏幕），再 `--thumb=<文件> --thumb-at=5` 取一帧：右下角有圆、**左蓝右粉**；
  加 `--record-resize` 看窗口拉小再拉大时圆的位置和大小跟着；看 `wgc.stats` 的 CPU 比不开摄像头多多少。
  加 `--record-effects`（每半秒左键、右键各轻点一下、按一次 Ctrl+Shift+S，两个开关关着也画）：屏上和视频里都有圆盘、空心环，胶囊越写越长、到 640 宽从左边丢；停录前最后几帧里没有卡住的圈。
- **R286 截图让开**（`CaptureCover.cs`；调它的是 `ScreenCapture.CaptureAll(recording:)` 和 `CaptureRegion`，`WindowList` 跳过这些窗口）。先核：录屏中截图，图里没有圆、圈、胶囊、边框，视频里那一下圆没断；在另一块屏上截图时录着的那块不闪（3759）；GDI 退路录的视频里有圆（`BitBlt` 拍得到分层窗口：晾衣绳的绳子以前就这样进过冻结帧）。
- **R287 设置**（`App/Settings.Camera.cs`、`SettingsSyncMap`、`SettingsSyncFields`、`ArchiveService`、`L10nTable.Capture.cs`）。先核：`SettingsSyncTests` 138；导出文件里有 `screenRecordCamera` 和 `pref:screenRecordCameraSize`。
- **R288 录制界面**（`HudParts.cs`、`RecordingHud.cs`、`AudioHud.cs`、`Waveform.cs`、`InputOverlay.cs`、`InputMarks.cs`、`InputHooks.cs`、`RecordingFrame.cs`）。先核：
  1. `--ui-snapshots` 的 `shot-record-*`、`shot-audio-*`、`camera-*` 几张（圈和胶囊是 `camera-input.png`）。
  2. **圈和胶囊看得见、点穿、录屏幕时录得进去**（3761、3762）：这台机器上分层窗口设了「不进录屏」会整个看不见，它们没设。点在圈上、胶囊上能点到下面的窗口。
  3. **边框**（3758）：虚线的缝是透明的、不是黑的；外面那圈光看得见；录整屏时光和缝不闪。
  4. `Motion.PressScale` 换成了带倍数和时长的（和 shot 块一字不差），别处的按钮还是 0.97。
  **给 shot 块**（`ScreenshotCard.cs` 归你们，我没动）：录制卡的小标记 mac 是底 white 0.11 × 0.82（`Theme.Shot.HudFill`）、字主色（`HudLabel`）、描边跟着高对比度（`HudStrokeWidth`），`d20f762e` 上是 `HudBackgroundStrong` / 纯白 / 写死 0.5，shot 的分支里已经改了；
  矮卡的门槛 mac 是「高不到 90 或宽不到 150」，`d20f762e` 上是高不到 84，合完看一眼。

新单测 `RecordCameraTests`（15 条，期望值照 mac `RecordCameraTests` / `ScreenRecorderTests.deniedNoticeMergesWhatWasMissing` / `RecordingHUDTests`，换成左上原点）、
`RecordingOverlayTests`（10 条，照 mac `InputOverlayTests`），`RecordingFrameRulesTests` 加了 2 条（虚线拐角接得上、发光的数）。没有 .NET，用 Python 按同一套算法把每个数重算过一遍。

### 和别的块合并

2026-12-23 拿 `bba3e631` 和十个分支当时的头各空跑合并过一遍（shot `22a7f0c1`、log `266a27cd`、calm `3d5702e4`、launch `d0139db5`、clip `c5b75774`、upload `eea831ee`、windows `45d1cfe1`、island `d2b62adf`、input `007224cf`、settings `f1305520`），
另用脚本查过：合出来的同一个类里没有两份一样的声明，也没有一边改了名字、参数，另一边还照旧的写。settings 不冲突，别的会撞的：

- **shot**
  - `Recording/RecordingHost.cs` 的 `Saved`：取 shot 的（`async void`、`LandAsync`、飞过去的不再出提示），它最后那句 `OpenMicrophoneSettingsIfPending()` 换成这边的 `RecordingAccess.OpenPendingPage()`（前一个已经没有了）；紧接着的 `NotSaved(…)` 整个留下。
  - `Recording/RecordingHud.cs` 两处都取这边的：`Anchor` 的声明两边一样，这边另有一行 `EstimatedWidthDip`；摆在哪这边整段挪进了 `Place`，它的「拖开过的录制条压过这块屏记着的位置」已经在 `HudPlacement.Anchor` 里。
  - `Screenshot/ScreenshotSession.cs`：`SwitchToRecording` 里那两段检查取 shot 的（它挪进了 `RecordingBlocker()`，「正在更新」也在里面）；`BeginRecordingSelection` 取 shot 的注释，**留住这边的 `_handsCameraOver = true;`**——漏了它，一开录小窗就没了。
  - `Screenshot/SelectionOverlayWindow.cs` 只撞 `BuildRecordBar` 的注释：取 shot 的，在「显示按键」后面补「、摄像头」。录制条 ✕ ● 那一段、`SelectionOverlayWindow.Chrome.cs` 里摆录制条的，以 shot 为准。
  - 自动合上、不用管的：`Motion.PressScale` 和 `RecordingHost._region`（两边一字不差）、`WindowList.cs`（两边加的条件都在）。
- **log**
  - `AudioHost.StopCore`、`RecordingHost.StopCore` 各一处「没有文件」：它的 `Log.Error("audio.no-file")` / `Log.Error("record.no-file")` 和这边的 `NotSaved(…)`（录屏那处还有下一行 `RecordingAccess.OpenPendingPage();`）都留，它那句「没有写出文件」的提示不要。
  - 合完把它在 `RecordingHost` 里的 `Log.Warn("record.mic-denied")` 挪进 `RecordingAccess.TurnMicrophoneOff`，开录前就查出来的那条路也有这一行。
  - `AutoUpdater.IsBusy` 的意思它已经改准（后台悄悄下着的不算）。没合之前单独编这一块，后台下载着时也会说「正在更新」，不是错。
- **calm、launch**：`App/UiSnapshotProbe.cs` 的字形表两边的码点都留，这边加的只有 `EA0C`，个数按合完的数。calm 给录制界面挂换图标的小动效时注意：录制条、控制条上摄像头那颗的图是 `Path`，不是 `FontIcon`，`Motion.SwapGlyph` 不能直接用（现在是淡进来）。
- **clip、upload、windows、island、input**：只有 `SettingsSyncTests` 的条数，按合完的实际数写。island 的 `UpdateProgress` 换掉 `GifService`、`CompressionService`、`TrimService` 里逐格的进度提示，这边没动那几处。
- `KittyTools.Core/L10n/L10nTable.Capture.cs`：这边删了「开始录屏，录成 GIF」一行、末尾加了几行；shot 删了很多行，自动合得上，合完跑一遍 `python3 windows/tools/l10n-mac.py --leaks`。

## 4. 手测（3710–3769，写法照 `HANDTEST.md`）

3710–3757 要一台有摄像头的电脑（内建或 USB）。没有的话在测试档里设 `KITTY_FAKE_CAMERA=pattern`，除 3724、3736、3737、3757 外都能走。3758 起是复查后加的，不用摄像头。

**录制条和小窗**

3710. 按录屏快捷键框半个屏 → 录制条在「显示按键」后面多一颗摄像头（摄像机压一道斜线）。悬停 → 「摄像头：关」；打开后提示第二行「小窗能拖动，在录制区域里的部分会录进画面」。
      关着时斜线两边的缝是空的：指针停上去，缝里是悬停底的颜色，不是一条深色。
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
3727. 单击一扇窗口录：圆摆在窗口里 → 视频里圆在同样的位置，窗口不动时圆里的画面照样在动。没拖过圆时把窗口挪开、拉大 → 圆跟到窗口的右下角，视频里一直有。
      拖过圆再挪窗口 → 圆留在屏幕原处，落到窗口外面视频里就没有。点 ✕ 关掉圆再挪窗口 → 圆不会自己回来。
3728. 清晰度选「标准」、在 2K / 4K 屏上录窗口和区域各一段 → 圆的位置、大小对得上。
3729. 开着 GIF 录 → GIF 里有圆，每一圈结尾不闪掉。
3730. 开着「显示按键」框一块窄一点的（宽约 700）→ 录着连着打字，胶囊在底部正中、离底约 32，越写越长，最宽约 640；圆在它上面，打到最宽也不叠。
3731. 录着时打开设置窗、启动器、剪贴板 → 圆里的画面不停。

**录制中**

3732. 控制条 ⏸ 前面有一颗摄像头。点 → 圆消失、变斜线、灯灭；再点 → 那颗先淡一半，约一秒后圆回到被录区域的右下角。视频里关掉那段没有圆。正在开的时候再点一下 → 不开了。
3733. 暂停 → 圆还在、画面还在动；继续 → 视频里暂停前后都有。
3734. 暂停着按 Win+L 锁屏 → **录屏不结束**，灯灭；解锁 → 圆里又有画面。暂停着睡眠再醒：锁着时灯不亮，解锁后亮；点继续能接着录、停止后文件能放。
3735. 没暂停时锁屏、睡眠 → 照旧停止并保存。录音：暂停着锁屏 / 睡眠不结束；没暂停、录着系统声音时锁屏照旧停。
3736. 录着时拔掉摄像头 → 圆自己消失、控制条那颗变斜线，提示「摄像头断开了 · 后面的画面里没有摄像头小窗」，录屏照常。（假：`drop`，5 秒后断开）
3737. 3722 的状态下录制中点那颗 → 圆不出来，提示「没有摄像头授权 · 在 设置 › 隐私和安全性 › 相机 里打开「允许桌面应用访问你的相机」」，不自动打开设置。
3738. 录屏中按截图快捷键 → 圆浮在遮罩上面，从圆上按下拖动是在框选、圆不动；截出来的图里没有圆；截完圆又能拖。视频里截图那一下圆没有断。摄像头刚点开、还没有画面时按截图也一样：拖不动它、不出小条。
3739. 录屏中截一张长图 → 长图里没有圆；停下约半秒圆回到屏幕上。

**控制条的位置**

3740. 录一块区域 → 控制条的右边线对着录制条的右边线，**■ 正好在刚才 ● 的位置**，✕ 也在原处。
      录一扇最大化的窗口、框一块没盖住任务栏的大选区也是接在录制条那里，不会跳到屏幕底部正中。
3741. 整屏录制（选区铺满整块屏）→ 控制条在底部正中、离底约 24，不跟录制条。倒数的那一条自己也是正中；数完 ✕ 留在原处，右边长出 ■。
3742. 把控制条拖到别处、停止、再录这块屏 → 放回拖到的地方（区域、整屏都是）。
3743. （shot 块做完录制条能拖以后）拖开录制条再开录 → 控制条接在录制条那里，压过 3742 记着的位置；下一次不拖 → 回到 3742 的位置。

**界面复查**

3744. 控制条：红点离左边 12、计时、两个声音图标 ｜ 摄像头 ⏸ ｜ ✕ ■；分隔线两边一样宽（各 6）；暂停时计时变灰。点一下 ✕ → 变系统红，正好 2 秒后恢复；红着的时候再点就放弃。
3745. 录音条：红点对着计时那一行（不是两行中间），下面一行麦克风名字和计时的字左对齐；5 秒没声音时橙色「没听到声音」紧跟在计时后面。
3746. 设置里强调色换成黄色 → 录制条的 ●、控制条的 ■ 上的记号是黑的；不重启，下一次录的边框、点按圈也是黄的。
3747. 录一块**不在屏幕左上角**的区域、开着「显示点按」→ 屏幕上和视频里都有圈，正好在点的地方；录一扇窗口、录着把窗口挪开再点 → 圈仍在点的地方；点控制条的 ⏸ ■、拖小窗 → 没有圈。
3748. 录音卡的波形图、修剪窗口的时间，和 3744 一起看一眼颜色没有突兀。

**设置、英文、读屏**

3749. 设置 › 通用「导出…」的文件里有 `screenRecordCamera` 和 `pref:screenRecordCameraSize`；和 Mac 同步时大小跟着变，**对面不会跟着开摄像头**。
3750. 英文界面：Camera: On / Off、Small / Medium / Large、Medium (current)、Turn Off Camera、几条提示不截断。
3751. 讲述人：移到录制条、控制条那颗上，开着念「摄像头：开，小窗能拖动，在录制区域里的部分会录进画面」（一句，中间没有断开），关着念「摄像头：关」；点它念「摄像头：开 / 关」；换大小念「摄像头小窗：大号」；移到圆上念「摄像头小窗」。
3752. 录音（只录声音）的控制条上没有摄像头；功能里关掉「录制」→ 截图工具栏没有录屏。
3753. Windows 10（2004 起）上 3711、3714、3726 各走一遍。
3754. 正在录音时按录屏快捷键 → 不出遮罩，提示「正在录音 · 先停止这一段再录」；正在录屏（和倒数中）按录音快捷键 → 「正在录屏 · 先停止这一段再录」。录音条待录着（没按 ●）时录屏照常，**按 Enter 确认选区那一刻**待录条就收掉，倒数时屏上只有录屏那一条。

**锁屏、熄屏、拔掉**

3755. 倒数设成 5 秒、开着摄像头，倒数着按 Win+L → 解锁回来：倒数已经取消、没有在录，圆没了、灯灭。倒数中改被录那块屏的分辨率（或拔掉它）→ 同样取消；只改别的屏、被录的那块没动时照常。
3756. 开着摄像头录屏、暂停，把「关闭屏幕」设成 1 分钟、不锁屏，等它熄屏 → 相机灯灭；动一下鼠标亮屏 → 圆里又有画面，录屏还停在暂停。
3757. （只有一个 USB 摄像头）暂停着锁屏、拔掉它、解锁 → 圆里是灰色摄像机、录屏还暂停着。插回去点继续 → 又有画面；不插回去点继续 → 圆收掉、控制条那颗变斜线，提示「摄像头断开了 · 后面的画面里没有摄像头小窗」，视频里没有灰圆。

**边框、点按圈、按键胶囊（复查后加的）**

3758. 框半个屏录、倒数 3 秒：边框是走着的虚线（四个拐角接得上，不断也不叠），线外面有一圈淡淡的光；数完停成实线、光还在。暂停 → 静止的灰色虚线、没有光；继续 → 换回来，颜色有一小下过渡。
      选区贴着屏幕边（或整屏）→ 贴边的那几条在选区里面、一直是实线、没有光。视频里从头到尾没有边框和光。系统关掉动画 → 虚线不走；倒数设成 0 → 直接是实线。
3759. 录着一块区域（摄像头、显示点按、显示按键都开着），截一张带边框的区域 → 图里没有边框、光、圆、圈、胶囊，截图时指针停上去也选不到边框；视频里圆、圈、胶囊没有断。
      再到另一块屏上（或离得远的地方）截图 → 录着的那块一下都不闪。录一扇窗口、暂停、挪开窗口再截一张带窗口边的 → 图里没有灰虚线。
3760. 截一张长图：选区外的光慢慢亮、慢慢暗；按 A 自动滚动 → 换成走着的虚线、光停住；停下 → 恢复；滚太快对不上 → 变橙，接上变回来。拼好的长图边上没有光。
3761. 开着「显示点按」录屏（自己在屏上就看得到，视频里一样）：
      左键 → 一个约 44 大的强调色半透明圆盘，外面一圈白边，从小弹出来；松手 → 圆盘淡掉，一圈线往外扩到约 72 再没。飞快地点一下也看得清；连点几下，每下一个。
      按住拖 → 圆盘跟着指针走。右键、中键、侧键 → 空心的粗圈。缩放 100%、150%、200% 的屏上看着一样大。
      在选区外面按下 → 看不见；按住拖进来 → 出现。录一扇窗口也有。圈盖着的地方照样点得到下面的东西。用远程控制软件点 → 也有。系统关掉动画 → 不弹不扩，直接淡掉。
3762. 开着「显示按键」（显示全部按键）：
      连着打字 → 都写在同一颗胶囊里、越写越长；按住 ↓ → 「↓×12」这样数上去；太长时从左边丢；停手约 1.6 秒收掉。PgUp、Home、Insert、小键盘都写得出。右边的 Ctrl + C → 「Ctrl+C」，没有多出 Alt。
      整屏录制 → 胶囊在控制条上面，不叠。画面完全不动时按键 → 胶囊照样出来、照样收掉（录一扇窗口时也是）。按停止的快捷键 → 视频结尾没有那一颗。换成「只显示快捷键」→ 打字不出，Ctrl+S、Esc、F5 出。
3763. 开着「显示按键」，在这几处打字：浏览器登录页的密码框、Kitty 设置里填密钥的框、一打完就关掉的 PIN 框 → 屏上和视频里都没有那些字，最后一位也没有。
      离开密码框约半秒后再打字 → 照常显示。飞快地打一段普通的字 → 先后不乱，胶囊跟得上手。
3764. 录着一块区域时改这块屏的分辨率、缩放、方向各一次 → 每次都自己停下：「已保存已录的部分 · 屏幕有变化，已自动停止 · 0:12」，文件能放。改另一块屏 → 照录。
      （WGC 起不来、走 GDI 退路的机器上同样。）
3765. 录着时把保存文件夹的安全设置改成拒绝当前用户「创建文件」→ 停止 → 提示「录屏没能存进「…」· 录下的还在，下次打开 Kitty Tools 时再存一次」，按钮在资源管理器里选中临时的那一份、能放。
      改回权限、重新打开 Kitty Tools → 「上次录屏没有正常结束，已保存」，文件夹里有它。录音走一遍同样。
3766. 倒数的那一颗：指针停上去有悬停底、按下缩一点；数字和「秒后开始」在一条线上；⏸ 和 ▶ 都在圆的正中，换的时候淡一下。系统关掉动画 → 按下不缩。
      录音条待录着、再整屏录制 → 确认的那一刻待录条就没了。
3767. 讲述人停在录屏控制条上：倒数时读数「3 秒后开始」，录着「已录 12 秒」「已录 1 分 5 秒」，暂停「已暂停，已录 12 秒」，不会一秒一秒地念。录音条没按 ● 时「还没开始录」。
      开着「录成 GIF」开录 → 只念「开始录屏」。
3768. 录音（来源「两者」）录着时拔掉麦克风 → 计时后面橙字「麦克风断开了」整个看得见、不截断，指上去出整句，讲述人只念一遍。
      一开始麦克风就打不开 → 只出一条「这段录音不带麦克风」，没有橙字。录音条上关着麦克风、输入是蓝牙耳机 → 提示里带「蓝牙耳机麦克风会变成通话音质」；开着录音条时戴上蓝牙耳机再指上去，提示跟着变。
3769. 设置 › 关于 里点更新、正在下载时按录屏快捷键 → 不出遮罩，提示「正在更新 · 装好会自动重新打开，之后再录屏」；按录音快捷键 → 「…之后再录音」。
      先框着选区、更新这时才开始装 → 按 Enter：遮罩收起、小窗收掉、不录，同一句提示。

## 5. 更新日志建议（主会话收进 `changelog.json` 的 0.7.0）

- feat · 录制（Recording）：录屏能叠加摄像头：录制条上点摄像头按钮，屏幕上出一个圆形的摄像头小窗（小 / 中 / 大，像照镜子一样左右翻转），默认在录制区域右下角、能拖到任何地方，录屏时一起录进画面，录单个窗口时也有；录制中能在控制条上开关，暂停时锁屏会先关掉摄像头。要在 设置 › 隐私和安全性 › 相机 里允许桌面应用访问相机
  / Screen recordings can include your camera: click the camera button on the recording bar to show a round camera bubble (small, medium or large, flipped like a mirror) in the bottom-right of the recorded area, drag it anywhere, and it is recorded along with the screen, even when you record a single window; turn it on or off from the controls while recording, and the camera is turned off if you lock the PC while paused. Needs “Let desktop apps access your camera” in Settings › Privacy & security › Camera
- ui · 录制（Recording）：「显示点按」「显示按键」重做，录的时候自己在屏幕上也看得到：点按是大一圈的强调色圆盘，按住拖动时跟着走，右键、中键是空心的环；按键接着写在同一颗胶囊里，按住不放写成「↓×12」，翻页键、Home、End、小键盘也显示。圈总是画在点的地方，点录制控制条时不再多出一个
  / Show Clicks and Show Keys are redesigned, and you now see them on screen while you record: a click is a larger disc in your accent color that follows the pointer as you drag, right and middle clicks are hollow rings, and keys are added to one capsule as you type, with “↓×12” while one is held down. Page Up, Page Down, Home, End and the numeric keypad now show too, the disc is always where you clicked, and clicking the recording controls no longer adds one
- fix · 录制（Recording）：密码框里打的字不再出现在「显示按键」里，在哪个 App 里打的都一样
  / Anything you type in a password field, in any app, no longer appears in Show Keys
- fix · 录制（Recording）：录着时改分辨率、旋转屏幕或拔掉那块屏幕，会停下来存好已经录的（原来控制条照样走，后面的都没录上）；录好的文件没能存进文件夹时会照实说，先留着，下次打开 Kitty Tools 时再存一次
  / Changing the resolution, rotating or unplugging the display while recording now stops and saves what you have so far (the controls used to keep running while nothing more was recorded). If a recording can’t be saved to your folder, you’re told so, and it is kept and saved the next time you open Kitty Tools
- fix · 录制（Recording）：录屏、录音暂停着的时候锁屏或睡眠不再结束录制，回来接着录；倒数的时候锁屏、睡眠或拔掉那块屏幕就取消，不会对着锁屏界面开录
  / Locking the PC or letting it sleep while a recording is paused no longer ends it; carry on when you’re back. During the countdown, locking, sleeping or unplugging that display cancels it instead of recording the lock screen
- feat · 录制（Recording）：倒数的时候再按一次录屏快捷键就取消；麦克风没授权在倒数前就说，和摄像头的并成一条；录屏和录音不会再叠着录，会提示先停掉那一段；正在装更新时不会开始录
  / Press the screen recording shortcut again during the countdown to cancel; missing microphone access is reported before the countdown, together with the camera’s; screen and audio recordings no longer overlap (you’re asked to stop the current one first), and recording doesn’t start while an update is being installed
- ui · 录制（Recording）：录制区域的边框在倒数时是走着的虚线、暂停时是灰色虚线，外面多一圈淡淡的光，换了强调色马上跟着换；截长图时的边框也有光
  / The frame around the recorded area now shows moving dashes during the countdown and gray dashes while paused, has a soft glow, and follows a new accent color right away; the frame for scrolling screenshots glows too
- ui · 录制（Recording）：录制条换成控制条时按钮留在原位，录最大化的窗口时也是，整屏录制的控制条固定在底部正中；录制、录音控制条的字色、间距和图标更清楚
  / Buttons stay put when the recording bar turns into the controls, also for maximized windows; full-screen recordings always put the controls at the bottom center; and the recording controls have clearer text, spacing and icons

括号里是 `scopeEn`（0.7.0 起每条写 `scope` 和 `scopeEn`）。太长的话先合并第五、第六条。

## 6. `MAC-DIFF.md` 要加 / 要删（行号是 `d20f762e` 的），`HANDTEST.md` 要改

**删**：

- 第 150–151 行「**录制**：倒数时选区边框不走蚂蚁线、录制中不呼吸发光、暂停时是灰色实线不是虚线：……暂停变灰做了（PLAN-v43）。」整条：都做了。
- 第 176 行开头「角落视频卡压缩出来的照旧有「压缩」（晾衣绳、截图历史照 mac 不出了，PLAN-v42）；」（早就不出了；同一行后半句「设置 › 录制「录哪个麦克风」…」留着，归 settings）。

**加**（录制一节）：

- **录屏叠加摄像头**（PLAN-v52）：样子、三档、摆位、让开的规矩、各种提示同 mac。不一样的：
  - 录**单个窗口**时 Windows 抓的是那扇窗口本身，小窗按它在屏幕上相对窗口的位置画进视频，拖到窗口外就不在视频里；没拖过的小窗跟着窗口走（mac 单击窗口录的是屏幕上那一块）。点按圈、按键胶囊同样。
  - 录屏中截图、拍的那一块里有它们时，小窗、点按圈、按键胶囊、选区边框会一起闪一下（不到 0.1 秒），长截图期间一直让开；mac 靠窗口层级排除、不用让。这几帧的录屏里照样有小窗、圈和胶囊。
  - 没有「第一次问授权」：桌面程序没有这一步，设置 › 隐私和安全性 › 相机 里开着就能用；关着时开录前说、录完打开那一页。
  - 用哪个摄像头：屏幕这一面的 → 外接的 → 背面的（mac 是系统默认的那个）。两边都没有挑的地方。
  - 悬停控件收起时当场消失（mac 淡出 0.12 秒）：不透明的 DWM 窗口整窗淡不了，同录制控制条。圆角是 DWM 的 8。
  - **读屏**：小窗念得到名字，没有「小号 / 中号 / 大号 / 关掉摄像头」这几个动作（窗口是自己画的，没有 UIA 提供者）。关掉用录制条 / 控制条那颗；换大小只能用鼠标。
  - 摄像机的图标开、关都是自己画的（Segoe Fluent、MDL2 里没有带斜线的）；投影是自己画的（black 0.28、模糊 8、往下 6），mac 是系统的窗口阴影。
  - 圆外面那圈投影（十几像素）点不穿到别的程序的窗口。
  - GDI 退路（WGC 起不来时）录单个窗口等于录它那块屏幕，小窗照拍。
  - 暂停中停掉的摄像头开不回来时，接着录的话收掉小窗、说「摄像头断开了」（mac 一直录着灰圆）；亮屏没锁时马上再开（mac 等点继续）。
- **点按圈、按键胶囊**（PLAN-v52）：样子、时长、摆位同 mac。不一样的：
  - mac 是盖满被录区域的一整块透明窗口、动画由渲染服务跑；这里一个圈一扇、胶囊一扇小窗口，动画在主线程上画，主线程卡住时它跟着卡一下。
  - 键名按 Windows 的写法（Ctrl+Shift+S、PgUp、Home）；没有名字的键不显示（mac 写「#键码」）。
  - 别的程序代发的键不显示（屏幕键盘、改键软件、密码管理器自动填的；mac 只不算自己发的）。
  - 别的程序的密码框是每按一个键问一次系统，0.3 秒问不出来的也不显示（mac 由系统的安全键盘输入挡）。
- **选区边框**（PLAN-v52）：发光只有线外面那半圈，里半圈会录进视频、拼进长截图（mac 把自己的窗口滤掉，两边都有）；贴着屏幕边、收进选区里的几条一直是实线、没有光（mac 不画这几条）；换样子时光当场换、线 0.2 秒过渡（mac 都过渡）。
- **没能存进文件夹的录屏、录音**：留在临时的地方，提示里能去看它，下次打开 Kitty Tools 时再存一次（mac 在访达里选中它、不再存）。
- 录着的时候不听「显示器睡眠」（mac 停止并保存）：录屏时本来就不让系统熄屏，用按键手动熄屏的照录。
- 录制控制条的「倒数前等摄像头」：Windows 开一次相机要半秒到一秒多，最多等 3 秒，还没好就先倒数、小窗先是深色圆（mac 同步开、开好了才往下走）。

**`HANDTEST.md` 里跟着变的旧条目**（这边没碰那个文件，主会话收的时候改）：

- 2057：点按圈、按键胶囊现在屏幕上和视频里都有，不进视频的只有录制控制条。
- 3083：讲述人只念「开始录屏」。
- 3112：待录的录音条在确认录屏选区的那一刻收。
- 3115：暂停时边框是静止的灰色虚线，没有光。
- 3120：帮助文字「已录 0:12」换成「已录 12 秒」。

## 7. 细节核对表（规格逐条 → 代码在哪 / 为什么不一样）

行号是本分支最后一个提交的。`CB` = `Recording/CameraBubble.cs`，`RC` = `Recording/RecordCamera.cs`，`CC` = `Recording/CameraControls.cs`，`CF` = `Recording/CameraFeed.cs`，`Rules` = `KittyTools.Core/RecordCameraRules.cs`。

### C2-1 样子

| 规格 | 代码 | 对没对上 |
|---|---|---|
| 正圆、底是 HUD 不透明深色 | `CB:450`、`HudParts.cs:42`（28, 28, 28） | 同 |
| 0.5 点 white 0.25 的边 | `CB:480`、`CB:50`（1 物理像素） | 同（视网膜屏上 0.5 点就是一个像素） |
| 系统阴影 | `CB:440`（black 0.28、模糊 8、往下 6，和晾衣绳卡片同一套） | 自己画，§6 |
| 铺满、裁正中、左右翻转 | `CB:459`、`Rules:211` | 同 |
| 占位：video.fill、再次色、约三分之一、居中 | `CB:466`（EA0C、直径 × 0.34） | 同；还在开的时候只有深色圆，开不起来才画（mac 同步开，没有「还在开」） |
| 三档 120 / 180 / 260、默认中、认不出的按中 | `Rules:62`、`Rules:70` | 同（单测 `SizesAndSavedValue`） |
| 「小号」「中号」「大号」 | `Rules:84` | 同 |
| 读屏名「摄像头小窗」 | `CB:701`（窗口标题） | 同；四个自定义动作做不到，§6 |
| 换大小播报「摄像头小窗：中号」 | `RC:530` | 同 |
| `a0f0c4d5` 换大小途中占位也居中、占三分之一 | 每一帧按当时的直径画（`CB:427`） | 同 |

### C2-2 摆在哪

| 规格 | 代码 | 对没对上 |
|---|---|---|
| 区域 ∩ 可见区的右下角，离边 24，取整 | `Rules:98` | 同（单测 `DefaultFrameSitsInTheRegionsBottomRightCorner`） |
| 区域比小窗小：右下对齐、往左上伸 | 同上 | 同（`TinyRegionsStillKeepTheBubbleOnScreen`） |
| 压着要让开的就抬到上面 24，再压着再抬 | 同上 | 同（`DefaultFrameLiftsOverWhatItWouldCover`） |
| 最后夹进可见区 | 同上（`MonitorLayout.Clamp`） | 同 |
| 框选时让开录制条，现算它的位置 | `ScreenshotSession.Camera.cs:59`、`SelectionOverlayWindow.Camera.cs:51` | 同 |
| 录制时让开控制条（按录制条的宽估）和按键胶囊 | `RC:485`、`RecordingHud.cs:325`、`RC:504` | 同；控制条已经出来时用它真的位置，胶囊按最宽的那一条让，几何同 mac（C2-15） |

### C2-3 跟着选区走、拖

| 规格 | 代码 | 对没对上 |
|---|---|---|
| 没拖过跟着选区；换大小按右下角重摆 | `ScreenshotSession.Camera.cs:22`、`RC:67`、`RC:525` | 同 |
| 拖过留在原地，换大小按中心、夹回屏里 | `RC:546`、`RC:561` | 同（`ResizingKeepsTheCenter`） |
| 换到另一块屏框选：拖过的作废 | `RC:78` | 同 |
| 只管这一次，不记位置 | `RC:118`（`_moved` 清掉） | 同 |
| 按住哪儿都能拖，按下的那一点不变 | `CB:743`、`CB:749` | 同 |
| 松手夹回：中心所在的屏，不在任何屏上挑最近的 | `CB:772`、`Rules:135` | 同（`DroppingOutsideAScreenClampsBack`）；挪到缩放不同的屏另换直径 |
| 夹回、换大小走 settle，减弱动态效果直接到 | `CB:191` | 同 |

### C2-4 悬停控件

| 规格 | 代码 | 对没对上 |
|---|---|---|
| 正下方居中、隔 8；放不下放上面；左右夹进屏 | `CC:90`、`Rules:163` | 同（`ControlsGoBelowOrAbove`） |
| 高 40、按钮 32、三颗 6 / 9 / 12 ｜ ✕，当前那档强调色 | `CC:33`、`CC:83` | 同；圆角 DWM 的 8 |
| 提示「中号（现在）」「关掉摄像头」，读屏名「摄像头小窗」 | `CC:84`、`CC:49` | 同 |
| 淡入 0.12 秒 | `CC:107` | 同 |
| 离开等 0.4 秒再收 | `RC:572` | 同；收起当场消失，§6 |
| 不进录屏 | `CC:67` | 同 |
| 跟着小窗挪 | `RC:619` | 同 |
| ✕ = 关掉、偏好写回关、播报 | `RC:137` | 同 |
| 停录、截图、藏起时直接收 | `RC:146` | 同 |

### C2-5 窗口的性质

| 规格 | 代码 | 对没对上 |
|---|---|---|
| 不激活、当不了键盘窗口 | `CB:35`、`CB:741` | 同 |
| 比遮罩高、比控制条高 | `ScreenshotSession.Camera.cs:71`、`CB:300` | 遮罩拿前台后提回来；控制条不会和它重叠（让开了），按住小窗时提到最前 |
| 截图、长截图拍不到；悬停窗口选不到 | `CaptureCover.cs:29`、`ScreenCapture.cs:127`、`WindowList.cs:29` | 同，做法不同（§2 第 10 条） |
| 录屏录得到 | 录屏幕：不设「不进录屏」；录窗口：`WgcRecorder.cs:1008`、`WgcEffects.cs:60`；GDI：`GdiMp4Recorder.cs:110` | 同 |
| 录屏中截图：不接鼠标、收控件 | `RC:153`、`CB:313` | 同 |

### C2-6 录制条上的开关

| 规格 | 代码 | 对没对上 |
|---|---|---|
| 在 [显示按键] 后面，宽 34 | `SelectionOverlayWindow.cs:3087` | 同 |
| 开 video.fill 强调色、关带斜杠单色 | `SelectionOverlayWindow.Camera.cs:76` | 同（斜线自己画） |
| GIF 开着照常能点 | 没传 `needsSound` | 同 |
| 提示两行、播报 | `BuildRecordBar` 的 `Toggle` | 同 |
| 点 ✕ 时各屏的开关跟着变 | `ScreenshotSession.Camera.cs:47`、`SelectionOverlayWindow.Camera.cs:35` | 同 |
| 不同步、大小同步、都导出；设置里没有行 | `Settings.Camera.cs:8`、`SettingsSyncMap.cs:234`、`ArchiveService.cs:617` | 同 |

### C2-7 框选时

| 规格 | 代码 | 对没对上 |
|---|---|---|
| 选区定了才出（正在拖新的一框不算） | `SelectionOverlayWindow.Camera.cs:22`、`ScreenshotSession.Camera.cs:22` | 同 |
| 没有选区了先藏、摄像头不停 | `ScreenshotSession.Camera.cs:63` | 同 |
| 关了就收 | `ScreenshotSession.Camera.cs:33` | 同 |
| 截图里按 R 同样有 | `BecomeRecorder` 重建录制条时 `HookCamera` 接上（`SelectionOverlayWindow.Camera.cs:25`） | 同 |
| 开录的留着，别的收；只收自己摆出来的；收在最后 | `ScreenshotSession.Camera.cs:88`、`ScreenshotSession.cs:1317` | 同 |
| 没授权画占位、不弹框 | `RC:183` | 同 |

### C2-8 开录前

| 规格 | 代码 | 对没对上 |
|---|---|---|
| 关着：不带，出过的收掉 | `RC:315` | 同 |
| 开起来了：摆右下角、拖过的留在原地 | `RC:346` | 同；最多等 3 秒 |
| 没授权：照样录、开关写回关、录完打开设置页 | `RC:377`、`RecordingAccess.cs:80` | 同（取消、没开成时也打开，同 mac） |
| 麦克风也没授权：并成一条、只打开麦克风页 | `RecordingAccess.cs:56`、`Rules:263` | 同（`DeniedNoticeMergesWhatWasMissing`） |
| 没有摄像头：写回关 | `RC:368` | 同 |
| 开不了：开关不动 | `RC:371` | 同 |
| 倒数中锁屏、睡眠、被录的屏变了 = 取消 | `ShellRuntime.cs:1925`、`RecordingCountdown.cs:131` | 同；只改缩放不算（选区是物理像素，坐标没变），显示器睡眠不听（倒数最多 5 秒，人刚点过） |

### C2-9 录制中

| 规格 | 代码 | 对没对上 |
|---|---|---|
| 摄像头在 ⏸ 前面；倒数、录音没有 | `RecordingHud.cs:220` | 同 |
| 开着就关；关着就开，开起来才写回开、播报 | `RC:401` | 同；等的时候那颗淡一半，再点一下就不开了 |
| 三种开不起来各说各的 | 同上 | 同；没授权时写明是哪个开关 |
| 收尾了不开回来 | 同上（`_generation`、`IsRecording`） | 同 |
| 拔掉 / 出错：自己收、开关变、录屏不停 | `RC:233`、`CF:277` | 同 |
| 暂停不收；暂停中锁屏 / 睡眠 / 熄屏停、画占位，回来再开 | `RC:257`、`RC:281`、`ShellRuntime.cs:1930`、`RC:296`、`CB:786` | 同 |
| 再开开不起来：留着占位，继续时再试 | `RC:281` | 还暂停着时同；已经接着录的收掉、说一声（§2 第 13 条） |
| 文件写完才收；失败、倒数取消跟着收 | `RecordingHost.cs:546`、`RecordingCountdown.cs:40` | 同 |
| GIF、整屏 | 走同一条 | 同 |
| 日志 | `record.camera-opened ms=`、`-stopped ms=`、`-failed`、`-lost`、`record.begin … camera=` | 同（不记设备名） |

### C2-10 四种结果

| 规格 | 代码 | 对没对上 |
|---|---|---|
| live / noAccess / noCamera / unavailable | `Rules:17`、`Rules:252` | 同（`FailuresFallIntoThreeKinds`） |

### 三、控制条的位置

| 规格 | 代码 | 对没对上 |
|---|---|---|
| 四种先后 | `HudPlacement.cs:80`、`RecordingHud.cs:283` | 同（`HudFollowsTheMacOrder`） |
| 拖过的录制条不记成这块屏的 | `Dragged` 只在拖控制条松手时写（`RecordingHud.cs:243`） | 同 |
| 倒数的栏短一个圆钮、✕ 不动 | `RecordingHud.cs:38` | 同 |
| 加了摄像头之后宽度、右边线 | 录制条 301、控制条最宽约 274（DIP），右边线不动、往左长（`HudFrame.FitWidth`） | 同；● 和 ■ 原来差 2.5，去掉了录制条右端多留的 2 |

### C2-11–C2-14 录制界面

| 规格 | 代码 | 对没对上 |
|---|---|---|
| 字色 0.95 / 0.60 / 0.40、危险 systemRed | `HudParts.cs:27`、`HudParts.cs:39` | 改成同 mac（原来 1 / 0.7 / 0.35） |
| 悬停底 0.10（高对比度 0.20）、按下 0.90 | `HudParts.cs:74` | 改成同 mac（原来 0.14）；悬停底的淡入是系统按钮自带的那一小段 |
| 分隔线两边各 4、white 0.14 | `HudParts.cs:147` | 改成同 mac（原来 2、0.24） |
| ■ ● 的记号 onAccent | `HudParts.cs:121` | 改成同 mac（原来写死白） |
| 倒数：22 + 12、间距 4、左右各留 8 | `RecordingHud.cs:131` | 改成同 mac（原来 6） |
| 红点离栏边 12、和计时隔 6、计时右边 6 | `RecordingHud.cs:164` | 改成同 mac |
| 声音图标各占 20、隔 2、右边 4 | `RecordingHud.cs:178` | 改成同 mac |
| 暂停：计时换次色 | `HudParts.cs:36` | 同（整行变淡到一样的颜色） |
| 录音条两行、红点对着上面那行 | `AudioHud.cs:163` | 改成同 mac |
| 电平第一根离计时 10、主色渐到再次色 | `AudioHud.cs:456` | 改成同 mac |
| 波形图底和竖条的颜色 | `Waveform.cs:30` | 改成同 mac |
| 视频卡 / 录音卡的小标记 | `Screenshot/ScreenshotCard.cs`（shot 块） | 没动，差的几处写在 R288 |
| 修剪窗口 | `VideoTrimWindow.cs:61`（时间用次色）；别的同 PLAN-v43 | 同 |
| 字号 | 控制条不归六档管（PLAN-v47 §3）；修剪窗口用系统默认的正文 14 | 同 |
| 放弃：变红「再点一次放弃」正好 2 秒，红着点就放弃 | `RecordingHud.cs:599` | 改成同 mac（原来最多红 3 秒，最后 1 秒点了不放弃） |
| 「3 秒后开始」那颗和别的钮一样的悬停底、按下 | `RecordingHud.cs:137` | 改成同 mac（原来是系统按钮的皮） |
| 倒数的数字和「秒后开始」基线对齐 | `RecordingHud.cs:119` | 改成同 mac；抬 2.5 是按字体的下沿算的，真机看一眼 |
| 整屏录制时倒数的栏按自己的宽居中；铺满整块屏才算整屏 | `RecordingHud.cs:292` | 改成同 mac（原来偏左 16；最大化的窗口也被当成整屏） |
| 换形态、换记号、断了的声音图标、橙字：0.18 秒淡着换 | `MotionCurves.cs:50`、`HudParts.cs:99`、`RecordingHud.cs:546` | 改成同 mac（原来 0.12，断了的图标直接换） |
| 按下 0.12 秒缩到 0.90，减弱动态效果时不缩 | `HudParts.cs:86` | 改成同 mac（原来一下跳过去，关了动画也缩） |
| 「继续」的 ▶ 往右挪 1 | `HudParts.cs:98` | 改成同 mac |
| 读屏的读数「3 秒后开始」「已录 1 分 5 秒」「还没开始录」 | `RecordingHud.cs:618`、`AudioHud.cs:488` | 改成同 mac（原来念「0:12」，待录时没有） |
| 摄像头、声音开关的读屏名、播报带第二行 | `RecordingHud.cs:370`；录制条那几颗归 shot 块 | 改成同 mac |
| 录音条的橙字不限宽、悬停出整句、念整句 | `AudioHud.cs:423`、`AudioCaptureSet.cs:46` | 改成同 mac（原来限宽 120、截断也没有提示） |
| 麦克风关着也先说「蓝牙耳机麦克风会变成通话音质」 | `AudioHud.cs:511`；录制条那颗归 shot 块 | 改成同 mac |
| 待录的录音条在确认选区那一刻就收 | `RecordingCountdown.cs:45` | 改成同 mac（原来要到倒数完，整屏录制时两条叠着） |

### C2-15 点按圈和按键胶囊

| 规格 | 代码 | 对没对上 |
|---|---|---|
| 盖在屏上、点穿、录的人自己也看得到 | `InputOverlay.cs:83`、`LayeredLayer.cs:22` | 改成同 mac（原来只画进视频）；mac 是盖满区域的一扇透明窗口，这里圈一个一扇、胶囊一扇（§2 第 14 条） |
| 左键：直径 44 的强调色圆盘（掺 30% 白、0.5 不透明）+ 2 描边；外面一圈 1.5 的白边带投影 | `RecordingOverlay.cs:66`、`InputMarks.cs:68` | 改成同 mac（原来是 8 → 24 视频像素的细圈，颜色写死） |
| 右键、中键、侧键：3 粗的空心环 | `InputMarks.cs:52`、`InputHooks.cs:181` | 改成同 mac（原来没有中键、侧键） |
| 按下从 0.5 弹到 1；松开圆盘淡出、涟漪扩到 72；轻点至少留 0.2 秒 | `RecordingOverlay.cs:99` | 改成同 mac（`RingStaysWhileHeld`、`QuickTapShowsForAtLeastTwoTenths`） |
| 按住拖动跟着走；区域外按下的看不见、拖进来才有；快速连点每下一圈 | `RecordingEffects.cs:83`、`RecordingEffects.cs:48` | 改成同 mac；最多同时 16 个 |
| 自家录不进画面的窗口上不画 | `RecordingHost.cs:367` | 同，摄像头小窗上也不画 |
| 胶囊：高 46、两端半圆、底不透明、字 24 半粗、左右 18；离底 32、最宽 640、左右至少 16 | `InputMarks.cs:108`、`RecordingOverlay.cs:154`、`RecordingOverlay.cs:138` | 改成同 mac（原来高 34、圆角 10、半透明、离底 16，200% 的屏上再小一半） |
| 接着写、按住不放写 ×n、放不下从左边丢、停手 1.6 秒收 | `RecordingOverlay.cs:32`、`RecordingOverlay.cs:52`、`RecordingOverlay.cs:122` | 改成同 mac（原来只留最后一个键）；`KeysAppendRepeatAndStartOver`、`KeysDropFromTheLeft`、`KeysFadeInAndOut` |
| 控制条落在区域里：放在它默认位置上面 24 | `RecordingOverlay.cs:145` | 同（`KeysStayAboveTheBarInsideTheRegion`）；拖过的控制条不让，同 mac |
| 很窄的区域里字缩到放得下 | `RecordingOverlay.cs:166` | 改成同 mac |
| 写什么；只显示快捷键时打字不进画面 | `RecordingOverlay.cs:175` | 键名写法是 Windows 的（§2 第 15 条）；翻页键、Home、End、Insert、小键盘补上了 |
| 密码框里打的不显示 | `RecordingHost.cs:390`、`SnippetTyping.cs:222` | 同，别的程序的密码框也盖住（mac 由系统挡着） |
| 自己发的合成按键不显示 | `InputHooks.cs:159` | 同；别的程序代发的也不显示（§2 第 16 条） |
| 减弱动态效果：不弹不扩，0.2 秒淡掉 | `RecordingOverlay.cs:99` | 同（`ReducedMotionOnlyFadesTheRing`） |
| 录得进去 | 录屏幕：系统照实录；录单个窗口：`WgcRecorder.cs:1091`、`WgcEffects.cs:42` | 同；录单个窗口是 Windows 才有的一条 |

### C2-16 录制边框

| 规格 | 代码 | 对没对上 |
|---|---|---|
| 倒数：画 8 空 6 的虚线，0.5 秒走一轮，拐角接得上 | `RecordingFrameRules.cs:13`、`RecordingFrameRules.cs:76` | 改成同 mac（原来一直是实线）；`DashesRunAroundTheWholeFrame` |
| 暂停：灰色、画 6 空 4、不走、没有光 | `RecordingFrameRules.cs:18`、`RecordingFrame.cs:116` | 改成同 mac（原来是灰实线） |
| 录着：实线，半径 6、0.4 的光 | `RecordingFrameRules.cs:105`、`RecordingFrame.cs:399` | 改成同 mac；只有线外面那半圈（§6） |
| 长截图：光在 0.25–0.6 之间呼吸；自动滚动换成蚂蚁线；对不上变橙 | `RecordingFrameRules.cs:105`、`RecordingFrame.cs:339` | 改成同 mac（`GlowFollowsTheMacNumbers`） |
| 换样子 0.2 秒过渡 | `RecordingFrame.cs:43`、`RecordingFrame.cs:184` | 线同；光当场换 |
| 颜色每次现取，换了强调色马上跟 | `RecordingFrame.cs:116` | 改成同 mac（原来要重启） |
| 不进录屏、不进截图、悬停选不到 | `RecordingFrame.cs:74`、`RecordingFrame.cs:77` | 同；贴屏幕边收进选区里的几条是 Windows 自己的（用户要的），一直是实线、没有光 |
| 录单个窗口：框跟着窗口走，没拖过的小窗也跟着 | `RecordingFrame.cs:170` | Windows 才有的一条 |

### C2-17 录着时出事

| 规格 | 代码 | 对没对上 |
|---|---|---|
| 被录的屏变了：停下存好，「屏幕有变化，已自动停止」 | `RecordingHost.cs:439`、`WgcRecorder.cs:796` | 改成同 mac（原来控制条照样走、后面的全没录上） |
| 没人叫停、录制自己停了：「录制意外结束」，存下已录的 | `RecordingHost.cs:482` | 改成同 mac |
| 磁盘不到 1 GB 自动停：5 秒看一次，暂停着不看 | `RecordingHost.cs:496` | 改成同 mac（原来 10 秒、暂停也看） |
| 没能存进保存的文件夹：照实说，带用户去看临时的那份 | `RecordingHost.cs:631` | 同；另会在下次打开时再存一次（§2 第 19 条） |
| 正在装更新时不开录 | `RecordingHost.cs:213` | 同 |
| 倒数时要录的窗口关了：控制条跟着收 | `RecordingHost.cs:240` | 改成同 mac（原来倒数条留在屏上、点哪都没反应） |
