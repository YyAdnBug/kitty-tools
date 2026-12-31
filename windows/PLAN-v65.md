# Kitty Tools Windows 版：第六十五版方案（PLAN-v62「pin」块：钉图、截图历史、角落缩略图、晾衣绳、截图文件名）

2026-12-31。总方案 `PLAN-v62.md`；规格 `reference/mac-0.12.1/pin.md`；清单 `reference/mac-0.12.1/points/pin.txt`（156 行，全部在 §7）。
**状态：在 Mac 上写的，一行没编译、没跑单测、没上机。** 分支 `claude/win-v62-pin-d4368a`，交接 R377–R386，手测 4460–4539（用满了）。
**第二轮**（同日，在合并后的 `claude/win-v62` 上）：改复查找到的、接别的块留的话、补 mac 当天中午的两处（`09fd4633` 钉图缩放换成滑条、`dd4e9b07` 圆钮悬停底），逐条在 §8。
**第三、四批**（同日）：总复查 `v62-audit/gap-5.md`、`gap-4.md` 归 pin 的几条，40 行「没对上行号」的，和别的块留给 pin 的逐条接在哪，在 §8 末尾。

- 路径相对 `windows/`；没写目录的在 `KittyTools/Screenshot/`，`Core/` 指 `KittyTools.Core/`。对照的 mac 是 `41cd47d1`，加上 `09fd4633`、`dd4e9b07`。
- **要和 island、ocr 一起并**：用了 island 的 `NoticeHost.ShowWith`（`00f947aa`）、ocr 的 `OcrService.CopyText` 和 `SayNotInstalled`（`1cf3a11c`），单编这条分支会缺这三个方法；还用了 rec 的 `RecordingSaves.Busy`（`211ee71e`），也要一起并。ocr 的 `3de9c784` 已经并进来了。
- **设置同步表**：这一块加了 Shared 两个（`pinHidesFrame`、`screenshotFileName`），没有要迁移的；合并后 Shared 182、C 组 29。
- 新设置行一行：`AddShotFileNameRow`（`Settings/SettingsWindow.NewPin.cs`），settings 块摆进页里了。新全局动作两个：`pinsToggle`、`pinsClose`，默认不设键。
- 临时热键号：钉图停上去时挂 970–973、975–982（Esc 和带 Ctrl 的）；974（O）和第一轮用过的 990–992（A、方向键）都空出来了。
- 英文表：句子大多在 `L10nTable.Mac.cs`；`L10nTable.Capture.cs` 加了自己那几句；`L10nTable.Kept.cs` 删了两条换掉说法的旧句子（「钉住剪贴板内容」最后那条 launch 改名时一起删）。
- 新文件：`PinWindow.Frame.cs`（钉图的外框和动画）、`PinWindow.Slider.cs`（圆钮点开的那一行滑块）、`ShotHistoryPile.cs`（拖出去的一叠）、`App/Settings.Pin.cs`、`Core/ShotFileName.cs`、`KittyTools.Tests/ShotFileNameTests.cs`、`Settings/SettingsWindow.NewPin.cs`、`App/MotionScreenProbe.Pin.cs`。
- 自己这一块以外动了：`App/HotKeyDefaults.cs`、`Core/ActionSections.cs`、`Shell/ShellRuntime.cs`（两个动作 + 退出时真删图那一行）、`Core/SettingsIndex.cs`、`Core/Sync/SettingsSyncMap.cs`、`Storage/SettingsSyncFields.cs`、
  `App/MotionScreenProbe.cs`（四行），和 **`Storage/Recovery.cs`**（没有块认领：备份里带着截图历史的记录，「重新开始」「用备份」两条路上原图得跟着，挪不成就停下，R383）。

## 1. 逐条对照

| 条目 | mac | Windows 原来 | 怎么做 | R |
|---|---|---|---|---|
| 新 7 截图文件名规则 | `ba14e287` | 固定「截图 日期 时间」 | **照做**；保留名（CON、NUL……）后面补「-」是 Windows 自己要的 | R380 |
| 新 9 钉图上接着标注 | `842a535e` | 没有 | **照做**：点一下钉图按 A，或者右键；开现有的标注窗口，成品换到钉图上，之后还能再改（打码也能） | R378 |
| 新 10 历史删掉能撤销 | `9a833139` | 删前问、删了就没 | **照做**：不问，提示上「撤销」或 Ctrl+Z，5 分钟内 | R382 |
| 新 22 隐藏边框和阴影 | `27cc67f3` | 没有 | **照做** | R377 |
| 新 30 方向键微调 | `a1eba924` | 没有 | **照做**：点一下钉图后按；1 / Shift 10，不许整张挪出屏幕 | R378 |
| 旧 23 隐藏 / 显示、关闭全部钉图能设快捷键，关错能撤销 | `a83c5560` | 只在菜单里，关了就没 | **照做**；提示在，就撤得了（同 mac） | R379 |
| 旧 25 拖边、拖角改大小 | `c09f9b80` `68392d11` `b7f7ffa3` | 没有 | **照做**，带换光标 | R378 |
| 旧 98 平滑滚轮下缩放、边拖边滚 | `940adf93` | 小增量已经按比例算；按住拖着拨滚轮，松手会跳 | **照做**后一半：拖动记「指针离左上角多远」 | R378 |
| 旧 109 拖缩略图不闪退 | `afc387df` | 不会闪退：拖拽图一直是自己给的位图，没有 macOS 那条软件画玻璃的路 | 核过，不改 | — |
| 旧 122 后半 删掉的原图不占地方 | `cabaef73` | 闪退、删到一半留下的一直在 | **照做**：启动时清没有记录的；库空过一次就留个记号，那之前的图以后也不清 | R383 |
| 双击关等松手 | `765a21db` | 按下第二下就关 | **照做**：没拖开才关 | R378 |
| 忽略划词软件代发的 ⌘C | `765a21db` | 临时热键只认真键盘按的（PLAN-v47 已有）；点过的钉图照样当真 | **照做**后一半：松手就来的 Ctrl+C 不理 | R378 |
| 新 42 录屏卡露出「修剪…」 | `842a535e`（rec 块交过来的，PLAN-v66 §3.9） | 只在右键里 | **照做** | R381 |
| 「钉住剪贴板内容」改名 | `842a535e` | 旧名字 | **照做** | R379 |
| 没标注过的图右键菜单 | `commands` 1150–1240 | 少「标注…」「隐藏边框和阴影」 | 补上，先后逐项对过 | R377 R378 |
| 钉图缩放换成滑条（当天中午） | `09fd4633` | 放大、缩小两颗圆钮，一下一档 | **照做**：合成一颗，点开「− ━●━ + 100%」 | R386 |
| 圆钮悬停底和外圈同心 | `dd4e9b07` | 整颗填，本来就是同一个圆 | 核过，不改 | — |
| 透明度滑块在右键菜单里 | `opacityMenu` | 点了另开一个小浮层 | **照做**：子菜单里就是滑块 | R386 |
| 截图上传 `ShotUpload` | 这一轮没改行为 | PLAN-v51 已对齐 | 读过 `run` / `deliver`，一样，不改 | — |

顺着 mac 源码逐处对的时候改掉的（不在日志里），逐条在 §7：钉上 / 关掉 / 按键缩放的动画、缩略图的交接和角标、转出来的卡弹出来、历史网格删一张别的不闪、晾衣绳的悬停抬起、角标、收起、大图进出。

**不跟**：转文字（Windows 没有）；触控板触点自己认捏合（`PinPinch.swift`：macOS 上本程序不在前台收不到捏合才要，Windows 的捏合照样送到指针下面那扇窗口，是 Ctrl + 滚轮）；快门声走提示音服务（`NSSound` 的事，这边归 shot 的 `ShotFeedback`）。

## 2. 替用户定的

1. **指针停在钉图上时，Esc 和带 Ctrl 的几个键归钉图**（原来就这样，这次没动）。mac 0.12.1 要先点一下才收任何键；这边停够 0.3 秒、最近 1 秒没打字才拿，前台程序少有人这时按 Ctrl+C。A、O、方向键不拿，点一下钉图才归它（同 mac）。
2. **取下晾衣绳上最后一张时，绳子留到指针离开**（原来就这样，这次没动）。mac 当场收起；这边紧跟的 Ctrl+Z 会落进前台程序，所以留着。
3. **历史窗口的钉图键还是 P**（mac T）。截图时 T 给了翻译、P 是钉图（用户拍板过的），历史里跟着同一个键。
4. **历史里 ↑ ↓ 找正上方 / 正下方那张**，不是数格子（mac 按一行几张数，跨组时会歪）。原来就这样，看着更对，没改回去。
5. **样例里假装在用的程序写「记事本」**，mac 写「备忘录」：Windows 上没有备忘录。
6. **滑块那一行是自己的一扇小窗口**，不是挂在钉图里的浮层：钉图跟着滑块一路改大小，挂在它里面的会跟着挪、可能当场收掉。样子照系统菜单（亚克力、圆角、阴影）。
7. **历史窗口关着时点「撤销」，读屏开着才出一条「已恢复」**。mac 只播报、屏上没有；Windows 的播报要挂在一扇开着的窗口上，这时只有提示那扇。没开读屏的人看到的和 mac 一样。

## 3. 交接

**先核对编译**：静态检查脚本只剩一条认得的误报（`FileRandomAccessStream.OpenAsync` 两个参数）。最可能断的地方：`PinWindow.Frame.cs` 的 `DwmSetWindowAttribute`（取地址的 `unsafe`）和 `FadeTo` 里的局部函数、
`ClotheslinePreview` 只给三个成员加的 `unsafe`、`ShotHistoryPile.cs` 的 Win2D → `SoftwareBitmap`、`ShotHistory` 里 `ConditionalWeakTable<byte[], string>`、`ClotheslineCard` 的可空元组；第二轮的 `PinWindow.Slider.cs`（局部函数、方法组转 `Action<Button, Action>`）和 `Recovery.cs`（类改成 `partial`，`CreateHardLinkW` 的 `LibraryImport`）。

- **R377 钉图的外框和动画**（`PinWindow.Frame.cs`、`Core/PinFrame.cs`）。窗口没有系统边框（同晾衣绳卡片那一招），图正好贴着窗口；弹出来、缩掉、按键缩放都是逐帧摆窗口（`FrameSpring`），淡是整扇窗口的透明度。
  **先核对**：① 去边框 + 分层 + DWM 阴影三样同时在，阴影和圆角还画；② 4K 上半屏大的图弹出来不掉帧、右边下边不露底色；③ 隐藏边框以后真的没有阴影和细边（Win10、Win11 各看）；④ 撤销放回来的那一下不闪。
- **R378 拖边、微调、标注**（`PinWindow.Frame.cs`、`PinWindow.cs`、`PinHost.TakesEdit`、`ShotHistory.UpdateAnnotations` 开头一行）。标注窗口回写时按编号的头 `pin:` 认出是钉图，换图、不碰历史。
  裁好的原图没编出来时，标好的那张就当原图（这一次画的改不了了）：不能退回裁之前的那张，打的码会露出来。
  **核对**：没点过钉图时按 A、O、方向键都归前台程序，点一下以后才归钉图；换图以后识出来的字清掉重认。识字、拷选中的字走 ocr 共用的 `SayIfSlowAsync` / `CopyText` / `SayNotInstalled`。
- **R379 两个全局动作、撤销**（`PinHost.ToggleHidden` / `CloseAllByUser` / `Undo`、`HotKeyDefaults`、`ActionSections`、`ShellRuntime.RunAction`）。关掉的钉图先藏着，那条提示收了才真的关（`NoticeHost.ShowWith` 的 `gone`；再说一遍时前一条被换掉不算，`_undoTurn`）。托盘、主界面、快捷键页、启动器都认这两个编号。
  **核对**：别的程序全屏时提示不出，`gone` 当场就叫：钉图还在淡，要淡完再关（`Discard` 看 `_keep`）；点「撤销」是先放回来、后叫 `gone`。
- **R380 截图文件名**（`Core/ShotFileName.cs`、`ScreenshotOutput.FileStem` / `QuickSavePngAsync` / `SavePngAsAsync`、`ShotHistory.SourceFor`）。程序名按图记着（`ConditionalWeakTable`，图放掉就没了），历史里再存用记录里的来源；从历史读出来的、钉图标过一遍换上来的是新的一份，来源跟过去（`ShotHistory.RememberSource`），所以钉图、角落卡存的时候不用另传 `app`。
  **核对**：拖出去、拷贝成文件、共享三条路也用上了规则；另存为的建议名对。
- **R381 角落缩略图**（`ShotToss.cs` 的三条路 `Toss` / `Glide` / `Pop`、`Core/ShotTossPath.cs`、`ScreenshotCard.cs`）。飞行卡片离落点不到一个像素就交接（最早 0.45 秒、最晚 0.75 秒）。
  **先核对**：① `--clothesline-screen-test` 的 ⑥、`--overlay-screen-test` 的 card 段，交接那一帧没有跳；② GIF 转完弹出来——图是 GIF 字节直接给 `CanvasBitmap.LoadAsync`，只要第一帧；③ 同时压两段，关掉一张卡只停那一段（`CompressionService.Cancel(路径)`）。
  shot 第二轮在这几个文件里把「拷好了才起飞」改成边飞边拷（PLAN-v63 §3），和这边的改动试合过。
- **R382 历史删掉能撤销**（`ShotHistory.Remove(undoable)` / `UndoRemove` / `ForgetRemoved`、`ShotHistoryWindow`、`ShotHistoryPile.cs`）。记录当场出库、图留着；5 分钟、清空、退出时真删。网格重排时没变的卡片接着用。正写着新图时删掉、还放得回来的照样写完（`Kept`），不然撤销回来的是打码之前的成品。
  **核对**：重用的卡片换父容器不抛（WinUI 一个元素只能有一个父亲：先从旧的摘下来）；拖出去那叠在 `GetDeferral` 里设 `SetContentFromSoftwareBitmap` 来得及。
- **R383 没人认的原图、恢复备份**（`ShotHistory.RemoveOrphans`、`Core/ShotHistoryRules.Orphans`、`Storage/Recovery.SetAside`）。只删这次启动之前写的、名字是「编号.png / -t / -c」的；库里一条记录都没有时不删（库可能刚坏过）。
  库里一条都没有、目录里却有图时留一个空文件 `shots/.keep`：以后有了新记录，它的修改时间以前的图也不清（不然再截一张、下次启动旧图全没）。
  反过来，图不在了的截图记录启动时一起清掉（用备份恢复的库里有那天以后删掉的；整个目录空着时不清）。回写到一半留下的 `*.png.new` 也清。
  恢复数据时**先**处理 `shots`：「重新开始」整个挪进 `damaged-…`，「用备份」另留一份硬链接（不占地方，做不了硬链接的盘才拷）；没挪成、没留全就停下，库一点没动，说一声让人腾地方再来。
  **先核对**：① 用备份 → `damaged-…/shots` 里的文件数和原地一样，`fsutil hardlink list` 看得到两个名字；② 开着一个 `shots` 里的文件选「重新开始」→ 停下、原来的库还在；③ 正常退出再开，图一张不少。
- **R384 晾衣绳**（`Clothesline*.cs`、`Core/ClotheslineLayout.cs`）。悬停抬起是逐帧改小窗大小，深的那层影画在绳子那扇分层窗口里；角标在摆着的卡上由分层窗口画，摆完换回卡片自己画；大图从卡片长出来、缩回去。
  **先核对**：① 抬起时卡片里的图和窗口一起大，不慢一帧露底色；② 角标换手那一下位置、字形对得上（差半个像素就看得出）；③ 大图是视频时长大的过程中不黑、不闪；④ 图还在解时连按两下空格 = 不开（`IsShowing` 没算解图那一段，键留不留看真机）。
- **R386 滑块**（`PinWindow.Slider.cs`、`Core/PinFrame.ZoomRange` / `ZoomAt` / `FitsZoomButton`、`PinWindow.OpacityMenu`）。缩放的刻度是倍数的对数，以右上角为准，拖着时圆钮和那一行都不动。右键「透明度 ▸」把滑块塞进菜单项的模板里，认不出模板就还是一行字、点了开小窗。
  **先核对**：① 菜单项模板的第一个孩子是不是 `Grid`（不是的话日志里没有异常，只是还是一行字）；在菜单里拖滑块，菜单不关；② 拖着缩放时那一行一动不动，钉图右上角不动；③ 点别处、Esc 都收，Esc 以后前台是钉图；④ 开着时再点那颗圆钮是收起，不会又开一次；
  ⑤ 键盘走到「透明度」按 Enter，小窗开得出来、没有当场收掉；⑥ 小窗最矮 40 DIP，系统没有把它撑高。
- **R385 逐帧自检**：`--motion-screen-test=<目录>` + `KITTY_MOTION_ONLY=pin`，15 段 `pin-01`–`pin-08`、`pin-11`–`pin-17`，约 40 秒，期望值在 §4 末尾。会记进测试档的截图历史，跑完晾衣绳取空。

### 3.9 给别的块

第一轮交出去的，2026-12-31 傍晚逐条回各块的工作树里看过：

| 交给谁 | 说什么 | 接了没有 |
|---|---|---|
| settings 1–4 | 文件名那一行摆进页里；两个动作的图标和搜索锚点；速查表的「钉图」组；「现在清空…」换成 `ShotHistory.Clear()` | **都接了**（在它工作树里，还没提交）；速查表「截图历史」组少一行「Ctrl+Z 撤销删除」 |
| launch | 「钉住剪贴板里的图或文字」改名；钉图两项接上全局动作 | **都接了**（同上） |
| ocr 1、2 | 从钉图开的标注窗口不说「已存回截图历史」；打码不烧进原图 | **都接了**，钉图上的打码能再改 |
| shot ① | 存储时把来源程序传过来 | 换了做法：编码之前就按图记着，查得到，不用传 |
| shot ② | 先起飞、拷好了再出角标 | **做了**，动了这边 `Clothesline.cs`、`ScreenshotCard.cs`、`ShotHistory.cs` 几处（PLAN-v63 §3），留着它的 |
| island | 提示收了的回调、能指定图标 | **给了** `NoticeHost.ShowWith`，这边三处换上了（关闭全部钉图、历史删除、移到回收站） |
| 主会话 | `Motion.Exit` 的缓入 | 没人用，删了 |

第二轮新交的：

- **island**：晾衣绳换成 `NoticeFullScreen.Covers` 以后，`NoticeHost.ForegroundBounds()` 和 `NoticeRules.HidesInFullScreen` 没有产品代码在用了（后者有单测），可以删。
- **settings**：速查表「截图历史」组补一行 `Ctrl+Z`「撤销删除」；「钉图」组的「滚轮」那几行前面补「拖边、拖角 改大小」。都只是说明，不补也能用。
- **ocr**：标注窗口里存储、另存为没带来源：出的图是新的一份，前台又是标注窗口自己，文件名里的「App」会空着。`LongAnnotateWindow.Save` 那三处加上 `app: _png is null ? null : ShotHistory.SourceFor(_png)` 就行：两个 `SavePngAsAsync` 都收 `app` 了，从历史、钉图、角落卡打开的那张图也都记着来源（`ShotHistory.ReadImage` 顺手记的，`ScreenshotSession.StartEditing` 不用改）。
- **shot**：`ScreenshotSession.ForegroundAppName` 里「任务栏在前台」那个条件加上 `|| PinHost.Owns(hwnd)`：点过的钉图自己成了前台，存一张没有来源的（剪贴板里钉的图、文字卡片）时「App」会空着；mac 点钉图不换前台，写的是正在用的那个程序。
- **主会话**：`gap-5.md` 第 6 条里 pin 的五处（`PinWindow.cs` 两处「没能钉到屏幕」、`ShotHistoryWindow.cs`「打不开这个文件」、`ScreenshotCard.cs`「没能复制」、`ScreenshotOutput.cs` 存储失败）没动：那一条要一个全 App 共用的函数，等定了归谁写再换。

## 4. 手测（4460–4539，写法照 `HANDTEST.md`；都**没测**）

慢放：手机 240 帧拍屏，或者录屏后逐帧看（晾衣绳的绳子、弹出来的卡在录屏里看不见，只能拍）。标 ★ 的先走。

### 钉图

4460. ★ **弹出来**：截一小块点「钉到屏幕」→ 从大一点点弹回原位、同时淡入，很快就稳。**慢放看**：头一帧比选区大一圈（4%），约 0.15 秒缩过头一点点再回来，约 0.35 秒停；阴影一起动，右边下边不露底色。
4461. **大图、减弱动态效果**：钉一张超过半块屏的 → 只淡入、不弹；系统关了动画效果再钉一张小的 → 只淡入，慢一点。
4462. ★ **关掉**：双击、Ctrl+W、✕、（停上去）Esc 各一次 → 缩小一点点、同时淡掉，约 0.16 秒，先慢后快；停着圆钮时圆钮跟着一起缩、一起淡。
4463. ★ **双击和拖**：触控板开着「轻点两下并拖动」，在钉图上轻点两下、第二下按住拖 → 钉图跟着挪，不关；原地双击 → 关。
4464. ★ **按 A 标注**：点一下钉图再按 A → 标注窗口开的是这张；画个箭头点完成 → 钉图上有了，位置大小没变，读屏念「已标到钉图上」。再按 A → 箭头还能挪、能删；打的码也能。截图历史里没有多一条。
4465. **裁剪着标**：标注时裁掉一半再完成 → 钉图左上角不动，宽按比例变小。
4466. **正标着又按 A**：一张在标，去另一张按 A → 说「先完成或放弃正在标的那张」。正标着把那张钉图关了再完成 → 什么都不发生，不报错。
4467. ★ **前台程序的键不丢**：在记事本里打字、停手几秒，鼠标一直压在钉图上（没点过它）→ 按 A、O、方向键都进记事本，钉图不动、不开标注。点一下钉图再按 → 归钉图；点回记事本又都归记事本。
4468. ★ **隐藏边框和阴影**：右键点它 → 所有钉图的圆角、细边、阴影一起没；指针停上去描出一圈灰细边，移开就没。右键变成「显示边框和阴影」，点了都回来。Win10、Win11 各看一次。
4469. **记住**：藏着边框时再钉一张 → 也没有边框；退出重开再钉 → 还是没有。
4470. **带阴影的窗口截图**：截窗口时开着阴影，钉出来 → 右键里没有这一项。
4471. ★ **方向键**：点一下钉图再按 → 一下挪 1 点，按住连着走，按住 Shift 一下 10 点。一直往屏幕外挪 → 剩一小条时不动了、响一声。
4472. ★ **拖边拖角**：指针挪到边上、角上 → 光标变双向箭头（没点过的钉图也变）；拖 → 保持比例，对面那条边（那个角）不动，正中出百分比；拖出图外松手 → 光标还回去。
4473. **很小的钉图**：缩到三四十点宽，中间还能拖着挪、不会全是认边的地方。
4474. ★ **边拖边滚**：按住钉图拖着，另一只手拨滚轮 → 绕指针缩放，松手不跳回去。平滑滚动开着再来一遍。
4475. **按键缩放**：Ctrl+= 按一下 → 平滑变大（约 0.24 秒），按住不放 → 一档一档直接变；滚轮、右键菜单里的放大 → 一下子到，正中出百分比。
4476. ★ **关闭全部、撤销**：钉三张，调过大小、透明度、互相压着 → 「关闭全部钉图」→ 三张一起缩着淡掉，顶上说「已关闭全部钉图」「3 张」带「撤销」，图标是划掉的图钉；点撤销 → 淡回来，位置、大小、透明度、谁压着谁都没变。
4477. **连按两下**：给「关闭全部钉图」设个快捷键，连按两下 → 第二下还是那条带「撤销」的提示。指针停在提示上一分多钟再点「撤销」→ 照样都回来；提示自己收了再按快捷键 → 「屏幕上没有钉图」。
4478. **藏着时撤销**：先隐藏全部，再从托盘关闭全部、撤销 → 都露出来。
4479. ★ **快捷键**：设置 › 快捷键「截图与录制」末尾有「隐藏 / 显示全部钉图」「关闭全部钉图」，默认空着；设上以后按得动。没有钉图时按 → 都说「屏幕上没有钉图」。
4480. **隐藏全部**：一下子没、一下子回来，没有淡、没有提示。
4481. **长截图让开**：钉图压着要滚的窗口时开始长截图 → 钉图藏起来，完了 0.18 秒淡回来。
4482. **副屏、不同缩放**：150% 和 100% 两块屏之间拖、缩放、弹出来 → 不跳大小。
4483. **右键菜单**：先后对着 `reference/mac-0.12.1/pin.md` §1.7 看一遍，没标注过和标注过的一样。

### 截图文件名

4484. ★ **设置行**（settings 块摆好以后）：设置 › 截图 › 高级 › 截图文件名 → 小字边打边变；「插入」点「{时间}」→ 空着时先填默认的那一句再接上；拨「存成 JPG」→ 小字的扩展名跟着变。
4485. ★ **五条路**：规则写 `{App} {日期}`，在浏览器里截一张 → 存储、另存为的建议名、从角落卡拖到桌面、拷贝成文件后在文件夹里粘贴、共享，名字都是「浏览器名 日期」。
4486. **历史里再存**：隔一阵从截图历史存那一张 → 还是当时的程序，日期是现在的。从历史、晾衣绳把它钉出来，换到别的程序再在钉图上 Ctrl+S、「另存为…」→ 也是当时的程序；钉图标过一遍、裁过再存同样。
4487. **重名、怪字符**：一秒内存两张 → 第二张后面是「 2」；规则写 `a/b:c?` → 「a-b-c-」；只写 `CON` → 存得下来。
4488. **录屏不跟**：录一段 → 还是「录屏 日期 时间」。
4489. **英文界面**：规则里的中文词照样认；换成英文界面后「插入」给的是英文词。

### 角落缩略图

4490. ★ **飞过去**：截一块 → 从选区飞到右下角，停下那一刻不跳；拷贝的 ✓ 紧接着弹出来。**慢放看**：交接那一帧位置、圆角、阴影没有变。
4491. ★ **录屏卡**：录一段，悬停卡片 → 右下角「修剪…」在左、「压缩」在右；点修剪开修剪窗口。压缩完的那张只有「修剪…」。录音、GIF 卡没有。
4492. ★ **转出来的弹出来**：录屏卡点「转成 GIF」→ 做好后整张（带投影）从小一点弹到原大、淡进来；压缩、剪出来的也一样。
4493. **播放记号**：录屏停下来飞到角落 → 落到了播放三角和时长才淡进来，飞着的时候没有。
4494. **再存一次**：存过的卡再点「存储到…」同一个文件夹 → 角标不动；另存到别的文件夹 → 角标弹成新名字。
4495. **让位、甩走**：连截四张 → 一张接一张让位、最旧的滑走；触控板往右扫一下 → 甩出去，扫一点点停住 → 弹回来，往左拉有阻力。
4496. **滑走**：放着不动 6 秒 → 先慢后快滑出屏幕，最后一截阴影也出去了才没。
4497. **都不要**：「截完图放哪」选「都不要」→ 飞过去、弹完角标约 0.9 秒滑走。

### 截图历史

4498. ★ **删了能撤销**：选三张按 Delete → 不问，当场没，顶上「已删除 3 条」带「撤销」；按 Ctrl+Z → 回来、选中着。连删两批，Ctrl+Z 两次 → 后删的先回来。
4499. ★ **点提示上的撤销**：删一张，把历史窗口关了，再点提示上的「撤销」→ 再开窗口那张在。讲述人开着时念「已恢复」（顶上也出这一句）；没开时屏上什么都不出。
4500. **真的删了**：删一张，过 5 分钟按 Ctrl+Z → 没反应；数据目录 `shots` 里那张的文件没了。删一张马上退出 → 文件也没了。
4501. **被挡住**：筛选停在「录屏」，撤销一张截图 → 说「已恢复 1 条，被搜索或筛选挡住了」。
4502. **清空历史**：把「保留截图历史」关掉开窗口 → 「打开设置」上是手型光标。清空照旧先问，文字写着不能撤销；清空后 Ctrl+Z 没反应。
4503. ★ **别的不闪**：历史里几十张，删中间一张、撤销 → 别的缩略图不重新载入、不闪一下。
4504. **连着选**：点第三张，按住 Shift 按 → 两次 → 第三到第五张；按 ← 一次 → 收回一张。
4505. **搜索框里 Enter**：搜一个词、只剩一张被选中，Enter → 直接开标注。Backspace 在搜索框里删字，不删图。
4506. ★ **拖一叠出去**：选三张拖其中一张 → 光标下是摞着的三张、带数字 3，放到桌面是三个文件。
4507. **没人认的图**：退出程序，往测试档的 `shots` 里拷一张别的编号的 `.png` → 打开程序、过一会儿它没了，历史里的都还在。
4508. ★ **恢复数据**：测试档里把库弄坏 → 选「用备份」→ 截图历史里的图都打得开，`damaged-…` 里有一份 `shots`、磁盘剩余空间几乎没变；选「重新开始」→ `shots` 挪进了 `damaged-…`。
4509. **晾衣绳上删**：绳子上右键「从历史里删掉」→ 不问、绳子还亮着、带「撤销」，点了它回历史（不挂回绳子）。

### 晾衣绳

4510. ★ **悬停抬起**：停在一张卡上 → 以夹子为轴大一点点、影子变深、图钉和 ✕ 弹出来、种类角标淡掉；移开都回去。**慢放看**：抬起时图和窗口一起大，边上不露底色；夹子不动。
4511. **减弱动态效果**：关了动画效果 → 不抬、影子不变，两颗钮只淡入淡出。
4512. ★ **角标**：截一张飞上绳子 → 卡片还在摆着的时候 ✓ 就在右上角弹出来、跟着一起摆，停约 1.3 秒缩小淡掉；摆完那一下角标不跳。
4513. ★ **收起**：指针离开 → 整排先慢后快滑回屏幕顶上，不淡。刚往下掉就按 Esc → 从那一刻的高度往回滑，不先跳到底。
4514. **取下**：点 ✕ → 那张往下坠、淡掉，绳子往上弹一下，旁边的滑过去补位。
4515. ★ **空格看大图**：停在卡片上按空格 → 从那张卡长出来、摆到绳子下面的正中；再按空格 → 缩回那张卡。Esc 也缩回去；点大图外面 → 当场关。横的、竖的长图、GIF、录屏各一次。
4516. **大图开着时**：指针挪到大图上 → 绳子不收；看着的那张被取下 → 大图跟着收。录屏的大图能播。
4517. **连按空格**：很大的一张连按两下空格 → 不开，或者开了又关，不会剩一扇关不掉的。
4518. **撤销取下**：✕ 取下后马上 Ctrl+Z → 挂回原来的位置；取下最后一张时绳子还亮着，也能挂回来。
4519. **要让开时**：绳子亮着时按截图快捷键 → 绳子当场没，不慢慢滑，遮罩里没有它。
4520. **固定**：点图钉 → 挪到最左、夹子变深灰，图钉和 ✕ 停下来以后按指针实际压着哪张重新出。
4521. **多屏、缩放**：150% 的副屏上走一遍 4510、4512、4515。

### 第二轮加的

4525. ★ **缩放那一颗**：指针停在钉图上 → 右上角三颗圆钮（放大镜、半圆、✕）；点放大镜 → 下面弹出「− ━●━ + 100%」，那颗圆钮保持按下的样子。
4526. ★ **拖滑条**：拖着时钉图往左下变大变小，右上角、圆钮、那一行都不动，正中不出百分比；− / + 一下一档，点百分比 → 回 100%。方向键也能调。
4527. **滑条收起**：拖到很小以后点别处 → 滑条收了、圆钮跟着淡掉；窄于 90 的钉图只剩半圆和 ✕。开着时再点放大镜 → 收起，不会又开；按 Esc → 收起，再按一下 Esc 才关钉图。
4528. **滑条在屏幕边**：钉图靠着屏幕右边、底边时点放大镜 → 整行都看得见。滚轮、Ctrl+= 缩放以后再点开 → 滑块停在当前倍数。
4529. ★ **透明度**：点半圆 → 「━●━ 100%」，拖着时整张淡下去、透得出底下；右键 › 透明度 ▸ → 子菜单里就是滑块，拖着菜单不关。键盘走到那一项按 Enter → 出圆钮那一行。
4530. ★ **识字、拷贝**：钉图上点一下按 O、历史里 Ctrl+O → 顶上「已复制」和头几个字，带「对照着改」，点开左边是图、右边是字。很大的图 → 过 0.3 秒先说「识别中…」，识完原地换成结果；右键「翻译」同样，浮窗出来时它收掉。
      没装识字组件 → 写着去哪装，带「打开设置」。
      让别的程序占着剪贴板（写个小程序 `OpenClipboard` 后停几秒）→ 识字、拷钉图上选中的字、历史里拷一段录屏 / 拷好几张、角落录屏卡的「拷贝」都说「没能复制 · 剪贴板被别的程序占着，稍后再试」，不说已复制。
      开着划词软件，在钉图上拖选几个字松手 → 不自己拷贝；自己按 Ctrl+C → 照常。
4531. ★ **钉图打码**：钉图上标注打一块码，完成 → 再按 A，码还能挪、能删，挪开后底下的字还在（钉图只在内存里）；把这张钉图存储 → 存出来的是打过码的。
4532. ★ **打码后马上删**：历史里给一张图打码，点完成立刻按 Delete、再 Ctrl+Z → 放回来的缩略图、大图、拖出去的都是打过码的。
4533. **正标着就关全部**：钉图标到一半（裁掉一半）→ 托盘「关闭全部钉图」→ 标注窗口点完成 → 提示上点「撤销」→ 放回来的是标好、裁好的那张，比例对。
4534. ★ **图挪不开就停下**：测试档里把库弄坏，用看图软件占住 `shots` 里一张图，选「重新开始」→ 说「没能恢复」「数据都没有动」，数据目录里原来的库还在；关掉看图软件、重新打开再选一次 → 成了。
4535. ★ **库丢了图不丢**：测试档里删掉库文件 → 打开（历史是空的）→ 截一张 → 退出再开 → `shots` 里旧的图都还在。
4536. **空记录**：测试档里删掉 `shots` 里一张图的三个文件 → 重开 → 历史里那一条没了，别的都在。
4537. **历史窗口的键**：用 Tab 走到筛选分段上按 Delete、Ctrl+Z → 照样删、照样放回来；按住 Ctrl+Shift 点一张 → 只加选那一张；点到别的窗口 → 选中的分段变灰，回来变回强调色。
4538. ★ **同时压两段**：两段录屏都点「压缩」，关掉其中一张卡 → 另一段照样压完。
4539. **晾衣绳在哪收**：副屏上放全屏视频 → 主屏的绳子照样出来，副屏的不出；任务栏自动隐藏时把窗口放大到底 → 绳子照样出来。关了动画效果 → 绳子和卡片 0.12 秒淡进来，不掉、不晃。

### 自检、合并后

4522. ★ **逐帧自检**：`KITTY_MOTION_ONLY=pin` 跑 `--motion-screen-test`，15 段对着下面的期望值看；`--overlay-screen-test`、`--clothesline-screen-test` 各跑一遍。
4523. **同步**：和 Mac（0.12.1）开着设置同步 → 藏边框、截图文件名两边跟着变；Mac 上写的中文词在 Windows 的英文界面里也认。
4524. **改名**：主界面、托盘、快捷键页、启动器里都叫「钉住剪贴板里的图或文字」，原来设的快捷键还在。

**逐帧自检的期望值**（`KITTY_MOTION_ONLY=pin`）：

| 段 | 看什么 |
|---|---|
| `pin-01-pop` | 外框从比停稳时各边大 2% 缩回来，约 0.1 秒走完约七成，冲过头不到 1%，0.5 秒内停稳；亮度 0.12 秒到位 |
| `pin-02-frame-off` / `-03-frame-on` | 一帧之内换好：四个角从圆变直 / 变回圆，四周的阴影没了 / 回来；图本身不动 |
| `pin-04-hide-all` / `-05-show-all` | 一帧之内没 / 回来，没有半透明的中间帧 |
| `pin-06-close-all` | 两张一起：外框缩到 0.92、亮度回到底板，0.16 秒，先慢后快 |
| `pin-07-undo` | 位置大小一开始就是原来的，只有亮度变，0.18 秒 |
| `pin-08-close` | 同 06 |
| `pin-11-line-in` | 卡片从上面掉下来、加速，到头绳子一沉、卡片摆几下 |
| `pin-12-hover` / `-13-unhover` | 卡片上边不动，左右下长 3% / 缩回，约 0.2 秒；四周变暗 / 变回；右上两颗钮从 0.6 弹出来 / 缩回去 |
| `pin-14-badge` | 右上角 0.4 → 1（约 0.1 秒到八成，冲过头一点点），停约 1.3 秒，缩回去淡掉 |
| `pin-15-preview-in` / `-16-preview-out` | 外框从那张卡长到下面正中，约 0.4 秒 / 0.24 秒缩回去；中间每一帧都有图，没有整块的底色 |
| `pin-17-line-out` | 整排往上走、越来越快，0.2 秒全没；亮度不变 |

## 5. 更新日志建议（0.8.0）

| type | 中文 | English |
|---|---|---|
| feat | 钉在屏幕上的图能接着标注：点一下它再按 A，或者右键「标注…」，画好就换到钉图上，之后还能再改 | Keep annotating a pinned image: click it and press A, or right-click and choose Annotate. Your markup appears on the pin and stays editable |
| feat | 钉图能拖边、拖角改大小，方向键微调位置（按住 Shift 走大步），右键能隐藏边框和阴影 | Resize a pin by dragging its edges or corners, nudge it with the arrow keys (hold Shift for bigger steps), and hide its border and shadow from the right-click menu |
| feat | 「隐藏 / 显示全部钉图」「关闭全部钉图」能设快捷键；关错了点提示上的「撤销」就都回来 | Hide / Show All Pins and Close All Pins can have shortcuts, and closing them all by mistake can be undone from the message |
| feat | 截图存出去的文件名能自己定：用日期、时间、当时在用的 App 拼，在 设置 › 截图 › 高级 | Choose how screenshot files are named, using the date, time, and the app you were in. Find it in Settings › Screenshot › Advanced |
| ui | 钉图右上角的放大、缩小合成一颗，点开是和透明度一样的滑条：拖到想要的大小，两头的 − / + 一下一档，点百分比回到原始大小 | The zoom in and zoom out buttons on pinned screenshots are now one, opening a slider like the one for opacity. Drag to any size, step with − and +, or click the percentage to return to actual size |
| ui | 截图历史里删除不再先问，删错了点提示上的「撤销」或者按 Ctrl + Z 找回来 | Deleting from screenshot history no longer asks first. Click Undo in the message or press Ctrl+Z to bring items back |
| ui | 钉图出现和关掉、角落缩略图、晾衣绳上悬停和看大图的动画都更顺了 | Smoother animations for pins, the corner thumbnail, and hovering or previewing on the clothesline |
| perf | 截图历史里删掉的图不再占着硬盘 | Images removed from screenshot history no longer take up disk space |

| fix | 数据恢复时，截图历史的图挪不开就停下来、什么都不动，不会把图弄丢 | If screenshot history images can’t be set aside while recovering your data, recovery now stops and leaves everything untouched, so no images are lost |

「剪贴板被别的程序占着时不再说已复制」ocr 块写了（PLAN-v64 §5），这边两处并进那一条就行；「录完的卡片上多了「修剪…」」rec 块（PLAN-v66 §5）写了，不重复。

## 6. `MAC-DIFF.md` 要加 / 要删的

行号按合并后的 `babefbde`。

**删**：
- 138 行「**钉图**：透明度滑块在右键菜单……小浮层里（右键菜单是系统画的，放不了滑块）」那半句（子菜单里就是滑块了），后半句「透明度是 Alt + 滚轮……」和 346 行是同一件事，留一处。
- 498 行整条换成「**钉图**：圆角是 DWM 的 8（mac 10，截图圆角更大时跟着它）」；弹回、缩掉、按键缩放都和 mac 一样了。
- 556 行「转出来的 GIF、压缩版、修剪版的卡只淡入……Ctrl+Y 的放大预览同样）」这半句（弹出来了），后面几样照留。
- 497 行后半句「拉过 50 点时没有触控板触感……」（shot 会话接上了）。

**改**：
- 488 行 **晾衣绳**：「悬停不抬起不加深影」去掉（做了）；「窗口转不了、不能逐帧改大小」改成「窗口转不了」；491 行飞到角落那一段改成「离落点不到一个像素就交接（0.45–0.75 秒），角标这时才弹（mac 0.45 秒就在飞行卡片上弹、0.4 秒后交接）」；
  「起飞要先解开选区那张 PNG」那句照 PLAN-v63 §3「先起飞后拷贝」改。
- 493 行 **晾衣绳的大图**：「从卡片长出来、缩回去和 mac 一样，只是中间不淡（窗口整体淡要分层窗口，分层窗口再设「不进录屏」在用户机器上整个看不见）；录屏、录音用系统播放器放（mac 是 Quick Look，Windows 没有）」。
- 495 行：「**角落缩略图关了动画效果**：卡片里的东西淡、窗口的框和阴影当场出来 / 没（mac 整张淡）」；晾衣绳那半删掉（整张淡进来了）。
- 555 行 **钉图**：「停上去就拿 Esc 和带 Ctrl 的几个键（mac 0.12.1 要点一下才收任何键）；A、O、方向键同 mac，点一下才归它」；后面「截图圆角」那半照留。

**加**（长期例外）：
- **晾衣绳摆着的那一两秒**：指针停上去，图钉和 ✕ 点得到、看不见（卡片这时是分层窗口里的一张快照，盖在小窗上面；mac 摆着的就是活的视图）。
- **角标里的 ✓**：在摆着的卡上只弹、不描（描边动画画在 XAML 里，分层窗口里是一张定好的图）。
- **截图历史拖出一叠**：歪几度是定死的、带一个数字；mac 是系统的拖拽叠放。
- **「文件已经不在了」的图标**：是警告的「!」，mac 是带问号的文件夹（Windows 的图标字体里没有这个符号）。

## 7. 动画和交互对照表

`points/pin.txt` 156 行都在这里（同一件事的并成一行；「略」= 只是定义、注释或者把事件转出去的一行）。「改在哪」没写目录的在 `Screenshot/`。

### 7.1 `PinPanel.swift`（钉图）

| mac 行 | 是什么 | Windows 现在 | 结果 | 改在哪 |
|---|---|---|---|---|
| 474、475 | 长截图让开 0.18 秒淡到 0.3，完了淡回来 | 让开时直接藏起来；回来 0.18 秒淡入 | **改了**回来那一半；让开做不到（7.8） | `PinWindow.ShowAgain` |
| 482、484、503、513 | 钉上弹回：1.04 → 1，spring(0.35, 0.25)，逐帧摆窗口 | 只有里面的图收回来，没有回弹 | **改了** | `PinWindow.PopInAsync`、`Glide` |
| 495、497 | 钉上淡入 0.12 秒 easeOut；减弱 0.2 秒 easeInOut；超过半屏只淡 | 匀速 | **改了** | `PinWindow.PopInAsync` |
| 571、578、584、585 | 关掉 0.16 秒 easeIn：缩到 0.92 + 淡掉，圆钮一起 | 只淡 | **改了** | `PinWindow.FadeOut` |
| 695、711 | 跟踪指针；进来 0.3 秒出圆钮、认字、描灰边（不接键盘） | 同；多接 Esc 和带 Ctrl 的键（§2 第 1 条） | 圆钮、认字一样；键盘不一样，留着 | `PinWindow.HeldKeys` |
| 766、768 | 圆钮、正中的 HUD 淡入 0.12、淡出 0.10 | 同 | 一样 | — |
| 819、820、892、911 | 按下记第二下、动了 3 点才算拖、松手没拖开才关 | 按下第二下就关 | **改了** | `PinWindow` 的指针处理 |
| 861、872、874 | 边上角上换光标、离开还回去，没点过也换 | 没有 | **做了** | `PinWindow.UpdateCursor` |
| 921 | 滚轮缩放 / ⌘ 调透明度，按着拖时也行 | 缩放、Alt + 滚轮早有；拖着滚松手会跳 | **改了** | `Core/PinFrame.Dragged` |
| 965 | 捏合缩放，绕指针 | Ctrl + 滚轮就是它 | 一样 | — |
| 988 | 按键改大小走 settle，别的一下子到 | 都一下子到 | **改了** | `PinWindow.Zoom(animated)` |
| 1074、1080 | 点过以后：Esc 先清选中的字再关；方向键微调；其余查命令表 | 没有微调 | **做了**，A、O、方向键也是点过才收 | `PinWindow.Nudge`、`Core/PinFrame.MayNudge` |
| 1111、1113 | ⌘ 组合键查同一张表，按住不重复执行，代发的 ⌘C 不认 | 同 | 一样 | — |
| 1357 | 是不是真按键：菜单、连发不走动画 | 没有 | **做了** | `PinWindow.Zoom` |

清单里没有、顺着同一个文件读到的：

| mac | 是什么 | Windows 现在 | 结果 | 改在哪 |
|---|---|---|---|---|
| `popIn` | 图画上了才露面 | 先露一块底色 | **改了** | `PinWindow.PopInAsync` |
| `reappear` | 撤销放回：0.18 秒淡入，圆钮收着 | 没有撤销 | **做了** | `PinWindow.Reappear` |
| `toggleHidden` | 一下子到；从后往前露出来，压着的次序不变 | 次序会乱 | **改了** | `PinHost.SortByStacking` |
| `hidesFrame` | 直角、无影无边；停上去描一圈灰边 | 没有 | **做了** | `PinWindow.DrawFrame` / `UpdateEdge` |
| `zoomHUD` | 一下子出来，0.7 秒后淡出 0.10 | 同 | 一样 | — |
| `opacityMenu` | 透明度滑块在子菜单里 | 另开一个小浮层 | **做了** | `PinWindow.OpacityMenu` |
| `placeControls`（`09fd4633`） | 圆钮三颗，窄于 90 只留后两颗 | 四颗，118 | **改了** | `PinWindow.UpdateZoomButton` |
| `PinSlider`（`09fd4633`） | 「− ━●━ + 100%」，对数刻度，以右上角为准，正中不出百分比 | 没有 | **做了** | `PinWindow.Slider.cs`、`Core/PinFrame.ZoomAt` |
| `popUp` 开着时 | 圆钮保持按下的样子；不报离开；滚轮不管；收起时补看鼠标在不在 | 没有 | **做了** | `PinWindow` 的 `Look`、`MovedAway`、`SliderClosed` |
| 圆钮悬停底（`dd4e9b07`） | 和外圈同心 | 整颗填，同一个圆 | 一样 | — |
| `closed`（弱引用） | 提示收了，关掉的那批才放掉 | 定死 60 秒 | **改了** | `PinHost.CloseAllByUser` |
| `commands` | 菜单、按键、读屏同一张表 | 菜单缺「标注…」「隐藏边框和阴影」 | **改了** | `PinWindow` 的菜单 |

### 7.2 `FlyCard.swift`（飞到角落、飞上绳子、角标）

| mac 行 | 是什么 | Windows 现在 | 结果 | 改在哪 |
|---|---|---|---|---|
| 350、358、363 | 弹道的时钟：跟着屏幕刷新 | `CompositionTarget.Rendering` | 一样 | — |
| 401、445 | 圆角、描边、阴影 easeOut 0.18 秒长出来 | 匀速 | **改了** | `Core/ShotTossPath.Grow` |
| 442、464、465 | 尺寸 spring(0.45, 0)、y (0.50, 0.10)、x (0.42, 0.10) | 同 | 一样 | — |
| 450、453 | 播放记号、时长落地才淡入 0.12 秒 | 飞着就有 / 当场出现 | **改了** | `ScreenshotCard.FlyInAsync` |
| 458、461 | 角标 0.4 → 1 + 淡入（pop） | 固定 0.75 秒才交接，角标跟着晚 | **改了**：离落点不到一个像素就交接，早 0.05–0.2 秒 | `Core/ShotTossPath.Lands` |
| 466 | 滑出 0.28 秒 easeIn（「都不要」） | 同 | 一样 | — |
| 585、602、604 | 文件夹弹一下、✓ 描出来 / 弹一下 | ✓ 描出来、文件夹弹（`Motion.Cheer`）；摆着的卡上只弹 | 一样；摆着的卡上做不到（7.8） | — |

### 7.3 `HoverKeyPanel.swift`（停上去临时接键盘）

| mac 行 | 是什么 | Windows 现在 | 结果 | 改在哪 |
|---|---|---|---|---|
| 60 | 停 0.4 秒、最近 1 秒没按过键才接 | 同（`KeyActivity`） | 一样 | — |
| 119、124、125 | 认的键自己做，不认的还回去；代发的 ⌘C 不认 | 临时热键只挂认的那几个，别的本来就到不了这里 | 一样（换成 Windows 的做法） | — |

### 7.4 `ShotShelf.swift`（角落缩略图）

| mac 行 | 是什么 | Windows 现在 | 结果 | 改在哪 |
|---|---|---|---|---|
| 485、1053、1064、1070、1072、1076 | 指针进出 → 悬停、停计时 | `PointerEntered` / `Exited` / `Moved` | 一样 | — |
| 494、495、496 | 没有飞行卡片时淡入 0.20 秒 | 0.12 秒 | **改了** | `ScreenshotCard` |
| 528、529、532、535 | 滑走 0.28 秒 easeIn、多走 34 点；减弱 0.2 秒原地淡出 | 少走一截（快慢不一样） | **改了**；减弱时窗口的框淡不了（7.8） | `ScreenshotCard` 滑出 |
| 852 | 拉过甩走的门槛，触控板轻轻一下 | 没有 | **做了**（shot 会话） | `Shell/Haptics.cs` |
| 873、874、1008、1014 | 弹回 0.35 / 0.75、让位 0.35 / 0.8，逐帧 | 同 | 一样 | — |
| 920、1004、1020 | 略（时钟、状态名） | — | — | — |
| 1084、1089、1093 | 横扫：跟手，往左橡皮筋，窗口外也接着收 | 横向滚轮；停 120 毫秒算松手 | 一样的数；松手做不到（7.8） | — |
| 1154、1160、1169、1181 | 记号淡出、压暗和按钮淡入 0.12 秒 | 同 | 一样 | — |
| 1178、1180 | 换了文件夹角标重新弹；同一个不动 | 每存一次都弹、符号另外蹦 | **改了** | `ScreenshotCard.ShowResultBadge` |
| 1187 | GIF、压缩版、剪出来的：整张 0.85 → 1 + 淡入（pop） | 只淡入 | **改了** | `ShotToss.PopAsync` |
| 1189 | 拖出去，预览只有图 | 拖拽图本来就是自己给的位图 | 一样 | — |
| 1196 | 双击打开 | 同 | 一样 | — |
| 1198 | 右键菜单，先后和危险项 | 同（没有「转文字」） | 一样 | — |
| 1211 | 读屏动作 | 一排只有读屏看得见的按钮 | 一样（换了做法，MAC-DIFF 已有） | — |
| 1341、1354 | 圆钮、胶囊的提示 | 同；新加的「修剪…」也有 | 一样 | `ScreenshotCard` |

### 7.5 `ShotHistoryView.swift`、`ShotHistoryWindow.swift`（截图历史）

| mac 行 | 是什么 | Windows 现在 | 结果 | 改在哪 |
|---|---|---|---|---|
| ShotHistoryView.swift:57 | ⌫ 删除（不问） | 只认 Delete、先问 | **改了**：Backspace 也行、不问 | `ShotHistoryWindow.Forget` |
| ShotHistoryView.swift:68 | 减弱时系统符号不动 | 图标本来不动 | 一样 | — |
| ShotHistoryView.swift:88、ShotHistoryView.swift:89、ShotHistoryView.swift:91、ShotHistoryView.swift:93 | ← → ↑ ↓ | 同；↑ ↓ 找正上方 / 正下方那张 | 一样（§2 第 4 条） | — |
| ShotHistoryView.swift:94、ShotHistoryView.swift:97、ShotHistoryView.swift:106、ShotHistoryView.swift:108、ShotHistoryView.swift:110、ShotHistoryView.swift:112、ShotHistoryView.swift:117 | ⌘A、⌘C、⌘S、⌘O、⇧⌘R、⌘F、⌘1–4 | 换成 Ctrl | 一样 | — |
| ShotHistoryView.swift:95 | ⌘Z 撤销删除 | 没有 | **做了** | `ShotHistoryWindow.UndoDelete` |
| ShotHistoryView.swift:100 | T 钉到屏幕 | P | 不一样，留着（§2 第 3 条） | — |
| ShotHistoryView.swift:104 | ↩ 改标注 / 打开，搜索框里也行 | 搜索框里不行 | **改了** | `OnPreviewKeyDown` |
| ShotHistoryView.swift:152 | 右键菜单 | 同 | 一样 | — |
| ShotHistoryView.swift:225 | 「打开设置」手型光标 | 普通光标 | **改了** | `ShotHistoryWindow` 的空状态 |
| ShotHistoryView.swift:273 | 右栏预览拖出去 | 同 | 一样 | — |
| ShotHistoryView.swift:505 | 网格里拖 6 点起拖，拖选中的全部 | 拖出去的样子只有一张图（多远起拖是系统定的，约 4 点） | **改了**：摞成一叠带数字 | `ShotHistoryPile.cs` |
| ShotHistoryWindow.swift:536 | ⇧⌘S、⇧ + 方向键窗口自己认 | 连选的锚点会跟丢 | **改了** | `ShotHistoryWindow.Move` |

mac 这扇窗口没有自己的动画，Windows 也没有；删、放回时没变的卡片接着用，不再整页闪一下（**改了**，`_look` / 重用那一段）。

### 7.6 `Clothesline.swift`、`ClotheslineMotion.swift`、`ClotheslineView.swift`（晾衣绳）

| mac 行 | 是什么 | Windows 现在 | 结果 | 改在哪 |
|---|---|---|---|---|
| Clothesline.swift:34、Clothesline.swift:36、Clothesline.swift:308 | 悬停的那张 → 停够了接键盘 | 同 | 一样 | — |
| Clothesline.swift:208、ClotheslineView.swift:288、ClotheslineView.swift:291 | 角标弹出来（pop）、停 1.3 秒、缩回去淡掉 | 拍进快照里直接出现，收的时候只淡 | **改了** | `ClotheslineCard.HeldBadge`、`Core/ClotheslineBadge` |
| Clothesline.swift:297、Clothesline.swift:1079、Clothesline.swift:1100 | 每帧走一步，全停了就停表 | `CompositionTarget.Rendering`，停了就摘 | 一样 | — |
| Clothesline.swift:379 | 单击拷贝，左右轮着轻推一下 | 同 | 一样 | — |
| Clothesline.swift:561、ClotheslineView.swift:45 | 取下：下坠 60 + 淡出，0.22 秒 easeIn | 缓入换了一条曲线 | **改了** | `Clothesline` 的 `EaseIn` |
| Clothesline.swift:914、Clothesline.swift:917 | 减弱时出来只淡入 0.12 秒 | 直接出现 | **改了**：整张连阴影淡进来 | `Clothesline`、`WindowReveal.WhenDrawn` |
| Clothesline.swift:957 | 收起：从当时的高度滑回去，0.2 秒 easeIn | 正往下掉时先跳到底；缓入换了一条 | **改了** | `Core/ClotheslineLayout.TuckHeight` |
| Clothesline.swift:1151、Clothesline.swift:1153、Clothesline.swift:1158 | 看指针移动和按下，不要授权 | 100 / 150 毫秒看一次 | 一样的规则（MAC-DIFF 已有） | — |
| ClotheslineMotion.swift:100、ClotheslineMotion.swift:109、ClotheslineMotion.swift:120、ClotheslineMotion.swift:138、ClotheslineMotion.swift:139、ClotheslineMotion.swift:145、ClotheslineMotion.swift:154 | 掉下、补位、接住、砸绳子、松开往上弹的弹簧 | `Core/ClotheslineMotion` 照搬，单测期望值照 mac | 一样 | — |
| ClotheslineMotion.swift:277、ClotheslineMotion.swift:280、ClotheslineMotion.swift:281 | 直接跑到静止（减弱、截图自检） | 同 | 一样 | — |
| ClotheslineView.swift:142、ClotheslineView.swift:156、ClotheslineView.swift:157 | 图钉和 ✕ 0.6 → 1 + 淡入；种类角标让开；减弱 0.12 秒 | 钮一样；种类角标当场没 | **改了**种类角标 | `ClotheslineCard.SetHover` |
| ClotheslineView.swift:150 附近 `lifted` | 以夹子为轴放大 3%、影子加深（glide） | 没有 | **做了** | `ClotheslineCard`、`ClotheslineLayer.DrawLift` |
| ClotheslineView.swift:162 | 读屏动作 | Shift + F10 弹右键那一套 | 一样（换了做法，MAC-DIFF 已有） | — |
| ClotheslineView.swift:177、ClotheslineView.swift:472、ClotheslineView.swift:485、ClotheslineView.swift:499、ClotheslineView.swift:527、ClotheslineView.swift:534、ClotheslineView.swift:535、ClotheslineView.swift:536、ClotheslineView.swift:541 | 指针进出、挪动都算停着 | 同；都停下来后按指针重认一次 | 一样 | — |
| ClotheslineView.swift:195 | 右键菜单 | 同（没有「转文字」，多「全部存储」） | 一样 | — |
| ClotheslineView.swift:544、ClotheslineView.swift:545、ClotheslineView.swift:549、ClotheslineView.swift:561、ClotheslineView.swift:566 | 按下、拖出去、松手单击拷贝、双击改标注 / 打开 | 同 | 一样 | — |

清单里没有、顺着读到的：

| mac | 是什么 | Windows 现在 | 结果 | 改在哪 |
|---|---|---|---|---|
| `openPreview` → `OverlayPanel.zoom` | 大图从卡片长出来 spring(0.42, 0.12) | 在下面淡入 + 落 8 | **改了**；淡做不到（7.8） | `ClotheslinePreview.Present` |
| `closePreview` → `unzoom` | 0.24 秒 easeInEaseOut 缩回卡片 | 当场没 | **改了**；淡做不到 | `ClotheslinePreview.Shrink` |
| `previewLoading` | 图先解好再出来，再按一下作废 | 先出来再载图 | **改了** | `ClotheslinePreview.Show` |
| `hide(animated: false)` | 截图遮罩、状态屏要用屏幕时当场让开 | 慢慢滑 | **改了** | `Clothesline.Hide` |
| 静止时的小歪 | 每张 ±1° + 夹子的垂 | 正着 | 做不到（7.8） | — |
| 挂上来亮 2.5 秒、离开 0.4 秒收、停 0.3 秒出 | — | 同 | 一样 | — |

`ShotFileName`、`ShotUpload`、`SharePicker`、`ScreenshotOutput` 在清单里没有会动的行。

### 7.7 新功能的细节

| 细节 | mac | Windows |
|---|---|---|
| 再标时打码还能改 | 能 | 能（只在内存里；存出去、拷贝的都是打过码的） |
| 标注只开一扇 | 「先完成或放弃正在标的那张」 | 同一句 |
| 标完播报 | 「已标到钉图上」，不出提示 | 同 |
| 换图后的大小 | 左上角不动、宽按比例 | 同 |
| 藏边框时撤销放回来的 | 照现在的设置 | 同 |
| 微调挪出屏幕 | 各边 12 点以内算出去，响一声 | 同 |
| 认边的范围 | 边外 4 内 6，角外 4 内 12，不超过短边四分之一 | 同，按那块屏的缩放换算 |
| 关闭全部再按一下 | 那条提示再给一遍 | 同 |
| 文件名的词 | 中英都认、不分大小写 | 同，单测照 mac 那 12 条 + 保留名 |
| 文件名最长 | 200 字节 | 同 |
| 历史撤销 | 一批一批、放回来选中、挡住了说一声 | 同 |
| 清没人认的图 | 只删启动之前的，库空着不删 | 同；另留记号，库空过一次以后那之前的都不删 |
| 恢复数据时图挪不开 | 抛出来、停下 | 同；「用备份」留的是硬链接 |
| 提示上的图标 | 垃圾桶、划掉的图钉 | 同；「文件已经不在了」见 7.8 |

### 7.8 做不到（11 处）

| 哪里 | 为什么 |
|---|---|
| 钉图、晾衣绳卡片的圆角是 8（mac 10，钉图还会跟着截图圆角变大） | 圆角和阴影是 DWM 画的，只有这一档；自己画圆角就没有系统阴影 |
| 长截图时钉图不是淡到三成，是藏起来 | 点穿要分层 + 透明，这样的窗口再设「不进截图」在用户机器上整个看不见，不设就会印进长图 |
| 角标伸不出卡片（mac 伸出 10） | 卡片是一扇不透明的窗口，画不到外面去；给窗口留透明边就没有 DWM 的阴影 |
| 缩略图横扫：停 120 毫秒才算松手 | 触控板横扫到程序这里是横向滚轮，没有「松手」 |
| 关了动画效果时，角落卡只淡里面的东西，窗口的框和阴影当场出来 / 没 | 整扇淡要分层窗口或者盖一张快照上去：分层窗口再设「不进截图」整个看不见；快照盖上去的话，旁边叠着的卡片也「不进截图」，会闪没一下 |
| 录屏时没有绳子、夹子，卡片不飞、不摆、不弹出来 | 这几样画在分层窗口里，录的时候只能不画，不然会录进去 |
| 晾衣绳静止时卡片不歪（mac 最多约 3°） | 窗口转不了；换成快照就没有系统阴影、按钮点不了 |
| 卡片还在摆的那一两秒，停上去的图钉和 ✕ 看不见（点得到） | 这时看到的是盖在上面的快照 |
| 摆着的卡上，角标的 ✓ 只弹、不描 | 描边动画在 XAML 里，分层窗口里是一张画好的图 |
| 大图长出来、缩回去时不淡 | 整扇淡要分层窗口，分层窗口再设「不进截图」整个看不见 |
| 「文件已经不在了」的图标是「!」，不是带问号的文件夹 | Windows 的图标字体里没有这个符号 |

## 8. 复查（第二轮）

报告是 `v62-review-pin.md`（必修 2、该修 4、可不修 6）。十二条都在代码里走通过，说得都对：这边改了 11 条，第 5 条归 settings。

| 条 | 说什么 | 怎么改 |
|---|---|---|
| 必修 1 | 停在钉图上就把前台程序的 A、方向键拿走 | **改了**：停上去只挂 Esc 和带 Ctrl 的；A、O、方向键点一下钉图才收 |
| 必修 2 | 恢复时 `shots` 没挪成，下次启动真删图 | **改了**：最先处理 `shots`，不成就停、库不动；「用备份」换成硬链接；`shots/.keep` 记号挡住「库是空的重建的」那一条 |
| 该修 3 | 打码后马上删、再撤销，回来的是没打码的 | **改了**：还放得回来的照样把新图、标注写完 |
| 该修 4 | 码过的原图没编成时留着没打码的那张 | **改了**：标好的那张就当原图，往多打码的方向错；这一次画的改不了了 |
| 该修 5 | 设置里「现在清空…」清不掉等着撤销的 | 归 settings：它工作树里换成 `ShotHistory.Clear()` 了 |
| 该修 6 | 一张压缩的卡走了，停掉所有压缩 | **改了**：只停这一段 |
| 可不修 7 | 备份里留着 `shots` 表，恢复后有空壳 | **改了**：启动时清掉图不在了的记录；备份规则没动 |
| 可不修 8 | `*.png.new` 不清 | **改了** |
| 可不修 9 | 焦点在分段、按钮上时几个键不灵 | **改了**：只让出方向键、Enter、空格 |
| 可不修 10 | 右键菜单放得下滑块 | **改了**：子菜单里就是滑块 |
| 可不修 11 | 标着时关全部、裁过再撤销，比例不对 | **改了** |
| 可不修 12 | Ctrl+Shift 点图当连选 | **改了**：先看 Ctrl（同 mac） |

**别的块留给 pin 的**：

| 谁 | 说什么 | 结果 |
|---|---|---|
| ocr（PLAN-v64） | 识字拷完用 `TextProofWindow.NotifyCopied`，失败统一一句 | 做了，钉图和截图历史两处 |
| rec（PLAN-v66） | 「修剪…」钮、`Cancel(路径)`、注释 | 做了 |
| island（PLAN-v67） | 晾衣绳换 `NoticeFullScreen.Covers`；`ShowWith` 有了 | 都换了；撤销不再定死 60 秒 |
| calm（PLAN-v71） | 恢复数据时 `shots` 跟着走 | 第一轮就做了，这轮改成挪不成就停 |
| settings（PLAN-v73） | 历史窗口退到后台时分段变灰 | 做了 |
| input（PLAN-v74） | 整扇淡入淡出（`PanelStandIn.Cover`）、动作编号 | 钉图自己整扇淡；晾衣绳关了动画效果时淡进来；截图历史是普通窗口，系统自己淡；角落卡和大图做不到（7.8）。编号对得上 |
| shot（PLAN-v63） | 圆钮同心、`NotifyCopied`、它动过的三个文件 | 本来就一样；做了；留着它的 |

**写「一样」的行又回代码核了一遍**：钉图的弹簧和计时、`ClotheslineMotion` / `ClotheslineLayout` 的全部常数、角落卡停留 6 秒 / 移开 2.5 秒、接键盘 0.4 秒 / 1 秒、三条飞行弹簧、弹回和让位、角落卡 / 晾衣绳 / 截图历史三张右键菜单的先后和分节、截图历史的键、空状态、底栏文字，都对得上，也都有调用。
不对的只有三处，改了：7.1 的 695 / 711 行（mac 停上去不接键盘）、「透明度滑块放不进菜单」、晾衣绳关了动画效果时「做不到」淡入。

**第三批：总复查归 pin 的**（`v62-audit/gap-5.md`，照第一轮合并时的代码查的；三条都走通过，说得都对）：

| 条 | 说什么 | 怎么改 |
|---|---|---|
| 2 | 钉图、历史里的识字和截图里的不是一套 | **改了**：慢了先说「识别中…」、没装识字组件写明去哪装，都用 ocr 共用的；「对照着改」第二轮就换上了。图解不开时也说「文字识别失败 · 请重试」（原来钉图上一声不吭） |
| 3 | 剪贴板没写进去也说「已复制」 | **改了**：识字两处；钉图上拷选中的字原来没写成时一声不吭，也改了。别的写剪贴板的地方查了一遍：截图、录屏、好几张、上传的链接本来就看成没成，只有三处的话没说全，统一成一句 |
| 12 | 历史窗口关着时点「撤销」没回应 | **改了**（§2 第 7 条） |

顺带：`gap-4.md` 第 2 条末尾那句（钉图在前台时没认划词软件代发的 Ctrl+C），改了。

**「没对上行号」的 40 行**（`v62-audit/miss-pin.txt`，`ClotheslineView` 20 行、`ShotHistoryView` 20 行）：**真漏 0 处**。都在 §7.5、§7.6 里，只是写成「View 45」、或者两个文件合一张表没带文件名，脚本认不出；现在每个行号都带上了文件名。40 行逐条又对了一遍 mac 和 Windows 的代码，结论不变，只补了一句「多远起拖是系统定的」。

**单测**：照 mac 的 `pinZoomSlider`、`pinZoomButtonFoldsWhenNarrow` 补全（`PinFrameTests.ZoomSliderKeepsTheTopRightCorner`、`ZoomButtonFoldsWhenNarrow`）；没跑，算式另用 Python 走过一遍，每一步都对得上。

**第四批**（`v62-audit/gap-4.md` 归 pin 的两件，和别的块 §3.9 里点名给 pin 的）：

- **第 2 条末尾，钉图在前台时的 Ctrl+C**：上一批改了，`PinWindow.OnKeyDown` 先问 `SelectionOverlayWindow.IsStrayCopy`（里面就是 Core `ShotKeys.IsStrayCopy`，外加认是不是别的程序发的）。
- **存储时的程序名**：`PinWindow` 三处、`ScreenshotCard` 两处没传 `app`，但来源按图记着，刚截的那张本来就查得到。真跟丢的是**换了一份图**的两条路：从历史、晾衣绳钉出来的（从文件重新读的），钉图标过一遍的（换成标好的那张）。在读图、换图的地方把来源跟过去，五处都对了，不用一处一处传。`SavePngAsAsync(PixelBounds …)` 加了 `app`。没有来源的（剪贴板里钉的图、文字卡片）照旧看存的那一刻在用哪个程序，同 mac。

| 谁留的 | 说什么 | 接在哪 |
|---|---|---|
| ocr（PLAN-v64） | 识字外面包 `SayIfSlowAsync`、不出结果的调 `HideSlowNotice` | `PinWindow.RecognizedTextAsync`、`RecognizeAsync`、右键「翻译」；`ShotHistoryWindow.RecognizeAsync` |
| ocr（PLAN-v64） | `SayNotInstalled`、`CopyText`、`NotifyCopied` | 同上，加 `PinWindow.CopySelected` |
| rec（PLAN-v66） | 录屏卡右下角的「修剪…」 | `ScreenshotCard` 四角那一段（`Trim(video)`） |
| rec（PLAN-v66） | 取消只停这一段 | `ScreenshotCard.Compress`（`CompressionService.Cancel(video)`），转 GIF 同样 |
| rec（PLAN-v66） | 「一次只做一段」的注释 | `ScreenshotCard.ConvertToGif` 上面，改了 |
| rec（PLAN-v66） | 停下以后录像还在存时，不算闲着 | **这批补的**：`ShotHistory.Idle`（写着「pin / shot」，两边都没接） |
| island（PLAN-v67） | 晾衣绳认全屏换 `NoticeFullScreen.Covers` | `Clothesline.Suppressed` |
| island（PLAN-v67） | `NoticeHost.ShowWith` | `PinHost` 关闭全部、`ShotHistoryWindow.Forget`、`ScreenshotCard` 移到回收站 |
| input（PLAN-v74） | 收起时整扇淡出用 `PanelStandIn.Cover` | **不用**：钉图自己连着缩小一起整扇淡（`PinWindow.FadeOut`）；晾衣绳是滑走的，关了动画效果时露面用 `WindowReveal.WhenDrawn(fades: true)`；截图历史是普通窗口，系统自己淡；角落卡、大图「不进截图」，照不出自己（§7.8） |
| input（PLAN-v74） | 分段在后台退灰 | `ShotHistoryWindow.OnActivated` |
| input（PLAN-v74） | 卡片落地 `Tray.Pop()` | shot 接了（它的 `Clothesline.cs` 两处、`ScreenshotCard.cs` 一处），这边不再接 |
| input（PLAN-v74） | 钉图两项登记成全局动作 | `PinHost.ToggleHidden`、`CloseAllByUser`（R379） |
| calm（PLAN-v71） | 恢复数据时 `shots` 一起挪 | `Storage/Recovery.cs` |
| shot（PLAN-v63） | 圆钮同心、`NotifyCopied`、它动过的三个文件 | 本来就同心；接了；留着它的 |
