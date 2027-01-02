# Kitty Tools Windows 版：第七十六版方案「shot」块（截图、标注、截图历史）

2027-01-03。PLAN-v76 §2 的 shot 一块：第十一种标注「局部放大」、框选「Tab 认元素」、Esc 和右键一层层退、方向键挪动算一步、历史换筛选、别的盘上的文件不在界面线程看。

**状态：在 Mac 上写的，一行没编译、没跑单测、没上机。** 分支 `claude/win-v76-shot`（从 `claude/win-v76` 的 `ec7478f8` 切），交接 R480–R486，手测 5405–5434。
mac 的参照 `18e6ef90`（路径相对 `macos/KittyTools/`），Windows 路径相对 `windows/`。

- 设置同步表：**Shared +0、C 组 +0**，没有新设置项。多了一个截图时能改的键 `shot.magnifier`（跟着 `ShotKeys.All` 走，快捷键不在那两个数里）。`Settings.Version` 不动。
- `NativeMethods.txt` 没加；没加包；没加热键号；没加图标（局部放大用现成的 `Glyphs.ZoomIn`）。
- 新文件只有一个单测 `KittyTools.Tests/AnnotationMagnifierTests.cs`。
- 共用文档没碰，要改的写在 §3–§6。

## 1. 逐条对照

### 1.1 局部放大（第十一种标注）

| mac | 是什么 | Windows 原来 | 怎么做 | R |
|---|---|---|---|---|
| `Screenshot/Annotation.swift:129` | 形状 = 放大哪里的中心 + 镜片的框；存进历史叫 `magnifier` | 十种 | **照做**。`AnnotationKind.Magnifier`，镜片放 `Rect`、中心放 `From`（`Core/AnnotationGeometry.cs`），存盘的名字同 mac | R480 |
| 同上 `:68` `:103` `:189` | 名字「局部放大」、键 M；圆形 / 方形；三档是 1.5× / 2× / 3× | — | **照做**。默认红、2×、圆形；没有虚线；样式照旧每种工具各记各的（`RememberStyle` 没改，自动多一种） | R480 |
| 同上 `:831` | 按下的地方是要放大的，拖到哪镜片放哪；单击就在原处；镜片 140，小选区里是短边的六成；整个在选区里；Shift 锁 45° | — | **照做**。`Drawn(..., room, unit)`：140 按那块屏的缩放换成像素 | R480 |
| `SelectionView+Mouse.swift:181`、`ScrollCanvas.swift:800` | 按下就出镜片（不等拖动） | 按下就有草稿，只是别的工具那时还没大小 | **已有**（按下就建 `_draft`），`Drawn` 给了 140 的框就当场看得见 | R480 |
| `Annotation.swift:642` `:651` | 拖着挪、方向键挪、⌘D、⌥ 拖只挪镜片，放大的还是那一块；裁剪、换坐标两样一起平移 | 只有 `Offset` | **照做**。`Moved` 给挪的用，`Offset` 照旧整个平移；`Kept` 里往回收也改成 `Moved` | R480 |
| 同上 `:686` `:752` | 手柄：镜片八个（边短的不给边中点），放大的那块没被镜片整个盖着时中心另有一个；拖角时正的保持正，别的按 Shift 才保持；倍数不变 | — | **照做** | R480 |
| 同上 `:844` | 圆形、方形（圆角是短边的十分之一）；镜片的边 3、原来那一块的边 2，不跟着三档变；点中按形状算 | — | **照做** | R480 |
| 同上 `:869` | 画法：原来那一块描圈、连线到镜片（圈里不画线）；放大处贴着选区边时往里挪到放得满；选区外的像素不进镜片；放不满露灰；整条一起按不透明度淡；高质量取样 | — | **照做**（`Screenshot/Annotation.cs` 的 `DrawMagnifier` / `DrawFrozen` / `LensGeometry`） | R481 |
| 同上 covers | 镜片里照样画打码和不透明的块（不然打过的码在镜片里还是明文）；箭头、文字、荧光笔不进镜片 | — | **照做**，同一个 `ponytail` | R481 |
| `SelectionView.swift:918` `:978` `:1018` | 打码、不透明的块、选区一变，镜片跟着重画 | 定了的标注整层画一遍；拖着的草稿单独叠在上面 | **换成 Windows 的做法**：整层本来就是每次全画，只补一处——拖着镜片、或者图上有镜片又正在画打码 / 实心块时，草稿和定了的一起整份现画（`DrawAnnotations`） | R481 |
| 出图和屏上一致 | 同一个函数画 | 同一个 `AnnotationRenderer.Draw`（截图、跨窗口组、长图、历史缩略图、钉图接着标都走它） | **已有** | R481 |
| `ScrollCanvas.swift:463` | 裁掉的那些里，聚光灯和局部放大在框外也留（放大的那一块还在里面时圈还画着） | 只留聚光灯 | **照做**。镜片只放大收下的框里的（`kept`） | R482 |
| `ShotHistory.swift:1013` | 历史里的标注**一条一条解**：哪条解不出来只丢那一条 | 不认识的种类本来就只丢那一条；字段类型不对的一条会让整张的标注都没了 | **补齐**。`ShotHistoryRules.DecodeAnnotations` 每条各自 `try`。0.8.x 及以前读到 `magnifier` 也只丢那一条，别的标注还在（mac 旧版是整张的都没了） | R483 |
| `ShotKeys.swift:49` | 排在最后（早把别的动作改到 M 上的人，M 还是他设的那个） | 工具按顺序排在最前 | **照做**。设置里「标注工具」那组多一行「局部放大」，自动来的 | R480 |
| `EditorToolbar.swift:2` | 工具栏左段 11 颗 | 10 颗 | **照做**（按钮由 `AnnotationKinds.All` 生成），图标 `Glyphs.ZoomIn` | R480 |
| `StyleBar`（没改） | 托盘：三档字、两个选项、颜色 | 同一套按种类生成 | **已有**，只加了那几个标题 | R480 |
| `SelectionView.swift` 自检样图 | 多一条局部放大 | 十种 | **照做**：遮罩和长图两张样图里镜片都压着打了一半码的地方；另有 `shot-tray-magnifier` | R481 |

### 1.2 框选、长图标注

| mac | 是什么 | Windows 原来 | 怎么做 | R |
|---|---|---|---|---|
| `RegionSelector.swift:522` | 设置里没开认元素，框选时也能按 Tab 认：提示写「Tab 认元素」，只管这一次、不写设置 | 没开就认不了、提示里没有，按 Tab 没反应 | **照做**。`ScreenshotSession.WindowsOnly` 的初值看设置；`_elementsOn` 只看是不是截图 / 录屏。「没授权就不提」不适用：Windows 读界面元素不要授权 | R484 |
| `SelectionView+Mouse.swift:502` | 开着 HUD 菜单（不管哪块屏）时右键只收菜单，选区还在；选字时选区里照旧出选字的菜单 | 右键收了菜单接着往下走，选区也没了 | **照做**。`ScreenshotSession.ClosesMenu`；同一下的 `RightTapped` 用 `_rightClosedMenu` 挡住 | R484 |
| `Annotation.swift:542`、`SelectionView+Keyboard.swift:219`、`ScrollCanvas.swift:431` | 方向键连着挪同一条（隔不到 1 秒、中间没改过别的）只算一步撤销；到边了挪不动的不算 | 每按一下记一步 | **照做**。`AnnotationDocument.Nudge`，两个地方共用 | R484 |
| `ScrollCanvas.swift:1005` | 长图标注的 Esc：取色 → 收文字 → **取消选中 → 收工具** → 关 | 先收工具、再取消选中 | **照做** | R482 |
| `AnnotateOverlay.swift:51` `:269` | 长图标注顶上写出来：「再按一次 Esc 放弃这些改动」「正在打码，稍等再出图」「单击取色，Esc 取消」「裁剪：……」、打码失败 / 没找到；2 秒后淡出，同时念给读屏 | 只响一声、念给读屏 | **照做**。`LongAnnotateWindow.ShowHint`（离顶 64、居中、从下面 8 浮上来） | R482 |
| 截图遮罩里的「再按一次 Esc」 | 顶部提示 | 顶部提示里有（`FlashHint`） | **已有** | — |
| `ScrollCanvas.swift:947` | 裁图四角是斜向光标 | `EdgeCursor` 早就按角给斜向的 | **已有** | — |
| `SelectionView+Keyboard.swift` 的 `escape` | 选中标注时 Esc 先取消选中 | `EscapeStack` 就是这个顺序 | **已有** | — |
| `SelectionView+Drawing.swift:45`、`SelectionView+Output.swift:692`、`SelectionView.swift:1163` | `showHint` 挪进 `HintPill.show`，样子没变 | — | **不适用**：只是 mac 自己挪代码 | — |
| `PinPanel.swift:410` | 本 App 没激活时悬停提示照样出 | WinUI 的悬停提示不看窗口激没激活 | **不适用** | — |
| `TextProofView.swift:39` | 「对照着改」的拷贝钮换成品牌色的主按钮 | `TextProofWindow.cs:168` 就是 `AccentButtonStyle` | **已有** | — |

### 1.3 截图历史、晾衣绳

| mac | 是什么 | Windows 原来 | 怎么做 | R |
|---|---|---|---|---|
| `ShotHistoryWindow.swift:339` | 换筛选、搜索后，选着的那张被挡住：右边收起来；换回来还选着 | 被挡住就从选中里丢掉 | **照做**。`_picked` 留着，`PickedItems()` 只认列出来的；拷贝、存储、Delete、拖出去、右键都看它，碰不到看不见的。删掉的照旧拿掉 | R485 |
| `ShotHistoryWindow.swift:339`（`picked` 不筛） | 删掉又「恢复」的那张被筛选挡着也选上 | 不选 | **照做** | R485 |
| `ShotHistory.swift:395` `:605–674` | 打开、拷贝文件、在访达中显示、拖出去之前看文件在不在：不在主线程看；外接盘的排一条队 | 都是 `File.Exists` 直接在界面线程，断了的网络盘上卡几十秒 | **照做**。`ShotHistory.FileExistsAsync` / `IsThereAsync`；历史窗口的打开、拷贝文件、在资源管理器中显示、转 GIF、压缩、修剪、拖出去，晾衣绳的空格看大图都改走它；右边小结里录制的大小也挪到线程池 | R486 |
| `ShotHistory.swift:445` `isAway` | 哪些算「别的盘」 | — | **换成 Windows 的做法**：和临时文件夹不在同一个盘根的（D 盘、U 盘、`\\服务器`） | R486 |
| `ShotHistory.swift:448` `precheck`、`dragFileNow` | 先看好、拖的那一下同步取 | 拖出去走 `GetDeferral` + `await` | **不适用**：WinUI 的拖动能等 | — |
| 历史右边「已存到「X」」 | 名字存的时候就记下 | 每次换选中现问系统，网络盘上会顿 | **换成 Windows 的做法**：网络盘上的写路径最后一段、不去问（`ScreenshotOutput.FolderName`，同设置里那一行） | R486 |
| `ShotShelf.swift`、`Clothesline.swift` 里右键那几处 `fileExists` | 角落卡片、晾衣绳右键还是同步看 | `ScreenshotCard.cs` 一样 | **不跟**：mac 也没改这几处 | — |
| `ShotHistoryView.swift:413`、`Clothesline*.swift`、`AppDelegate+Screenshot.swift` 其余 | 上传录制、GIF 三档 | — | **归 rec** | — |

### 1.4 设置、速查表

| mac | 是什么 | Windows 原来 | 怎么做 |
|---|---|---|---|
| `Settings/ScreenshotTab.swift`「截图里的快捷键…」 | 直接落到快捷键页「截图时能改的键」那一组 | 只换到快捷键页最顶上 | **照做**（`OpenItem("hotkeys.shotTools")`） |
| 同上「悬停时识别」的说明 | 说清 Tab 两个方向都能临时换 | 只说「Tab 只认整扇窗口」 | **照做**，Windows 版的句子自己写（浏览器那半句两边做法不一样） |
| 同上三处 `.settingsText` | 链接钮的样子 | — | **归 settings** |
| 同上「上传到自己的图床」两段说明 | 录屏也能传 | — | **归 rec** |
| `Settings/ShortcutsSheet.swift` | 标注那页多一行局部放大；总表「1–0」「M」「标注工具（再按一次收起）」 | 「十种标注工具」 | **照做**；Tab 那行改成「悬停时在「认元素 / 只认窗口」之间切」 |
| `SettingsIndex` 搜索词 | 「截图时能改的键」多认放大镜标注、局部放大、聚光灯、打码 | — | **照做** |

## 2. 替用户定的

1. 局部放大存成 `magnifier`：镜片放 `rect`、放大哪里放 `points` 的第一个，不加新字段——装回 0.8.x 时只有这一条不见，别的标注照旧。
2. 「别的盘」按盘根认：内置的 D 盘也排那条队。平时一句 `File.Exists` 不到 1 毫秒，排着也看不出来；为了分清是不是外接去问系统反而可能卡。
3. 跨屏的选区照旧不能标注，局部放大一样（MAC-DIFF 已有）。
4. Tab 那句提示的「认元素」两边同一个词，录屏的框选也有；取色、识字、截图翻译热键那条没有。
5. 长图标注顶上的提示，材质用那排栏的同一套（窗口内亚克力、系统关了透明效果时是平的深色），不照截图遮罩那颗画在画布上的重写一份。

## 3. 交接（Windows 那边先核对、再真机看）

先编过、单测全过。新加 `AnnotationMagnifierTests` 8 条（落点、挪镜片不动放大处、手柄和改大小、贴边往里挪、点中按形状、键和样式、不认识的只丢那一条、方向键什么时候并成一步），改了 `AnnotationGeometryTests`、`ShotKeysTests`（标注工具 11 个）、`PlanV29ScreenshotTests`。
然后 `--ui-snapshots` 看 `shot-` 开头的：遮罩那张里镜片压着马赛克的左边，长图那张镜片放大的是接缝和打码处，`shot-tray-magnifier` 是托盘。

- **R480 局部放大的数据**：`Core/AnnotationGeometry.cs`、`Core/ShotKeys.cs`。先核对 `switch` 表达式没有漏掉的种类（原来几处拿 `_ =>` 当聚光灯，都改成写明了；要是还有别处拿 `_` 当聚光灯，局部放大会画成压暗一圈）。
- **R481 局部放大的画法**：`Screenshot/Annotation.cs` 的 `DrawMagnifier`。最可能断的：
  `ds.CreateLayer(1, CanvasGeometry)` 里再嵌 `CreateLayer(1, Rect)`、里面再调一次 `Draw`（打码那一支自己也开层）——Win2D 许嵌套，但要按相反的顺序关，代码靠 `using` 保证；
  不透明度 < 100% 时最外面多一层。
  先核对：镜片里的马赛克格子和外面那块对得上（放大 2 倍就是格子也大 2 倍，不是重新打一遍更细的）；150% 缩放的屏上镜片是 210 像素、边 4.5 像素；拷贝出来的图和屏幕上一样。
- **R482 长图标注**：`LongAnnotateWindow` 按条画，镜片放大的那块不在这一条里时从整图裁（`FrozenScreen.Crop`，带 `ponytail`：很大的镜片每画一次裁一次、传一次显卡）。先核对滚动时不卡；卡的话把裁好的位图按「哪一块」存一张。
  顶上的提示是一个 XAML 的 `Border`（`ShowHint`）：看它有没有跟主栏叠在一起、淡出后点得到底下的图（`IsHitTestVisible = false`）。
  裁掉一部分以后，镜片里不该出现裁掉的内容；框外的圈和镜片存进历史、再打开还在。
- **R483 历史一条条解**：`Core/ShotHistoryRules.DecodeAnnotations`。还是手工读 `JsonElement`，没有反射。手工把一条的 `tool` 改成 `foo`、另一条 `points` 里的某个数换成字符串，别的标注都还在。
- **R484 框选里的键和右键**：`SelectionOverlayWindow*`、`ScreenshotSession`、`Core/AnnotationDocument.Nudge`。
  先核对右键的先后：`PointerPressed` 收菜单、设 `_rightClosedMenu`，松手的 `RightTapped` 看到它就不往下走；菜单开在 A 屏、右键点 B 屏时走的是 `OnRightClick` 里的 `ClosesMenu`。要是 B 屏上那一下 A 屏先因为失去激活自己收了菜单，选区就会没——看到了告诉审查方。
  「Tab 认元素」让设置没开的人第一次也会去读界面元素：第一次按 Tab 可能要等 0.1–0.3 秒才认出来，框先停在窗口上，是对的。
- **R485 历史换筛选**：`ShotHistoryWindow.Reselect` / `PickedItems` / `ManyWith`。先核对 `_picked` 里有被挡着的时，Ctrl+C、Delete、拖出去、右键「N 张」都不带上它们；删掉最后一张列着的以后右边收起来。
- **R486 别的盘上的文件**：`ShotHistory.FileExistsAsync`。先核对：存到 `\\不存在的机器\共享` 的那条，点「打开」时窗口还能动，等完才说「文件已经不在了」；期间点系统盘上的另一条马上就开。拖出去靠 `GetDeferral`，断了的盘上拖着会等，松手前鼠标是禁止的样子也对。

### 3.9 给别的块

- **rec**：上传录制、GIF 三档的右键菜单我没碰。`ShotHistoryWindow.ConvertRecording(item, gif, onLine)`、`TrimRecording`、`OpenRecording`、`CopyFile` 签名没变，里面改成了 `WithFileAsync(item, path => …)`——加 GIF 档位、上传时也走它（文件不在了的提示它管）。晾衣绳、历史里看文件在不在一律 `ShotHistory.FileExistsAsync`，原来的 `FileExists` 删了。「上传到自己的图床」那两段说明归你们。
- **settings**：三处链接钮的样子（`.settingsText`）归你们。我动了 `SettingsWindow.cs`「截图里的快捷键…」那一句和「悬停时识别」的说明、`ShortcutsSheet.cs` 截图那几行、`Core/SettingsIndex.cs` 的 `hotkeys.shotTools` 一行、`L10nTable.Settings.cs` 两条，合并时撞了以你们的样子为准、我的字留着。
- **主会话**：`UiSnapshotProbe.cs` 多了一张 `shot-tray-magnifier`；`L10nTable.Kept.cs` 删了「十种标注工具」那两条。速查表里窗口切换器多的一个键（`windowSwitcherScreen`）归 island。

## 4. 手测（5405–5434，写法照 `HANDTEST.md`；都**没测**）

**局部放大**

- [ ] 5405. ★ 截图框一块，按 M（或点工具栏最后那颗放大镜）→ 按住一处小字往旁边拖：镜片跟着手走，小圈圈着按下的地方，一条线连着。松手后拖镜片 → 圈不动；拖圈里的点 → 换放大哪里；拖镜片的角 → 变大变小，一直是正圆。
- [ ] 5406. ★ 先放一块镜片，再在它放大的地方打一块码 → 拖着画的时候镜片里就已经是码；Enter 拷贝，贴出来的图和屏幕上一样。
- [ ] 5407. 单击不拖 → 就在原处放大（没有圈和线）。托盘换方形、换 3×、换颜色都跟着变；Ctrl+Z 一步一步退。
- [ ] 5408. 贴着选区的边按下去放大 → 镜片里是满的，不露灰；把选区拖小到不含放大的那一处 → 镜片里换成离它最近的一块，圈和线没了。
- [ ] 5409. 方向键、Alt 拖、Ctrl+D 一块镜片 → 动的、多出来的都只是镜片，放大的还是那一处。
- [ ] 5410. 在镜片放大的地方画箭头、写字 → 图上有、镜片里没有（同 mac）；画一个实心矩形 → 镜片里也盖住。
- [ ] 5411. 样式设成 3×、方形、蓝色，截下一张，再截一次按 M → 还是这一套；别的工具的颜色没变。
- [ ] 5412. 150% 缩放的屏和 100% 的屏各放一块 → 看起来一样大，线一样粗。
- [ ] 5413. 聚光灯和局部放大一起用 → 镜片画在压暗的上面，镜片里是亮的原图。
- [ ] 5414. ★ 带局部放大的截图 → 历史里的缩略图有镜片；双击接着标 → 镜片还能拖、能换倍数。钉图上「标注」一样。
- [ ] 5415. ★ 长截图后标注，按 M 放大上面一处、镜片拖到下面几屏 → 上下滚动都对得上、不卡；裁掉放大的那一半 → 镜片里没有裁掉的内容。
- [ ] 5416. 裁剪时把镜片裁在外面、放大的那处留着，点完成、从历史里再打开 → 圈还在。
- [ ] 5417. 设置 › 快捷键 › 截图时，「标注工具」那组最后是「局部放大 M」，改成别的键能用；早先把别的动作设成 M 的人，M 还是那个动作。
- [ ] 5418. 速查表「截图 · 标注」多一行局部放大，总表写「1–0」「M」。

**框选、右键、撤销**

- [ ] 5419. ★ 设置 › 截图「悬停时识别」选「整扇窗口」，按截图键 → 顶部提示有「Tab 认元素」；按 Tab → 停在按钮、一行上；截完再按截图键 → 又回到只认窗口，设置里也没变。
- [ ] 5420. 选另外两样时按 Tab → 这一次只认窗口，下一次又认。录屏的框选同样；取色、识字没有这句。
- [ ] 5421. ★ 框好选区，点开存储右边的 ▾，在图上点右键 → 只收菜单，选区和画的都还在；再点右键才回到待选。两块屏：菜单开在一块上，在另一块上点右键，一样。
- [ ] 5422. 在图上选字时开着菜单，在选区里点右键 → 换成选字的菜单。
- [ ] 5423. ★ 选中一条标注，按住 → 挪过去一截 → Ctrl+Z 一下就回到原处。挪一下、等两秒、再挪一下 → 要退两下。
- [ ] 5424. 已经顶到选区边上再按方向键 → 不多出一步撤销。

**长图标注**

- [ ] 5425. ★ 长图标注里画一笔，按 Esc 直到要关 → 顶上写「再按一次 Esc 放弃这些改动」，2 秒后淡掉；期间再按一次才关。
- [ ] 5426. 拿着工具又选中一条 → Esc 先取消选中，再按收工具，再按才是关。
- [ ] 5427. 点裁剪、吸管、一键打码（图里没有要打的）→ 顶上各写一句；提示盖着的地方照样点得到图。

**历史**

- [ ] 5428. ★ 选着一张图片，筛选换成「录屏」→ 右边收起来；按 Delete → 什么都没删；换回「全部」→ 那张还选着。
- [ ] 5429. 选三张，搜索只剩其中一张 → 右边是这一张的详情，Ctrl+C 拷的是它；清掉搜索 → 三张都还选着。
- [ ] 5430. ★ 录屏存到一个网络盘，断开它 → 在历史里点那条「打开」「在资源管理器中显示」：窗口一直能动，过一阵说「文件已经不在了」；期间打开系统盘上的另一条马上就开。
- [ ] 5431. 晾衣绳上挂着那条录屏，按空格 → 绳子不卡，过一阵响一声；系统盘上的照常出大图。
- [ ] 5432. 存到网络盘上的截图，右边「已存到「X」」写的是文件夹名，来回换选中不顿。

**复查补的**

- [ ] 5433. ★ 文字工具点出输入框，一个字不打，点托盘上的字号开菜单，再在输入框上点右键 → 只收菜单，选区和输入框都在；打了字再来一次 → 一样，不多弹「有标注时右键不清空」。
- [ ] 5434. ★ 翻译、录制都开着，在竖屏 125%（或 1280 宽 150%）的屏上框选 → 工具栏的钮窄一点、右边的 ✕ 和 ✓ 都在屏内；换工具时底块对得准。平常宽的屏上和以前一样。

## 5. 更新日志

```json
[
  ["截图", "feat", "截图和长图标注多了第十一种标注「局部放大」：按 M，按住要放大的地方，拖到哪镜片就放哪。可以是圆形或方形，放大 1.5、2 或 3 倍；打过码的地方在镜片里也是码", "A new annotation tool for screenshots and long screenshots: Magnify. Press M, then press on the spot to enlarge and drag to where you want the lens. Choose a circle or a rounded rectangle at 1.5×, 2×, or 3×; anything you redacted stays redacted inside the lens"],
  ["截图", "feat", "框选时按 Tab 就能认窗口里的按钮、列表这些元素，只管这一次；设置里选的是「整扇窗口」时也能用，顶上的提示里有写", "While selecting, press Tab to snap to buttons, lists, and other elements inside a window for that one capture. It works even when Settings is set to whole windows, and the hint at the top now mentions it"],
  ["截图", "fix", "长图标注里「再按一次 Esc 放弃」写在屏幕上了；开着菜单时点右键只收菜单，选区还在；按住方向键挪标注只算一步撤销", "“Press Esc again to discard” now shows on screen when annotating a long screenshot, right-clicking with a menu open closes only the menu, and holding an arrow key to move an annotation undoes in one step"],
  ["截图", "fix", "截图历史换了筛选再换回来，选中的还选着；存到断开的网络盘上的文件，点开时窗口不再卡住", "Screenshot History keeps your selection when you switch filters and back, and no longer freezes when you open a file saved to a disconnected network drive"]
]
```

## 6. `MAC-DIFF.md` 要改的

- 「截图时的键」那条：「一共 26 个（mac 24 个）」→「一共 27 个（mac 25 个）」（两边各多局部放大 M）。
- 「截图」加一条：**截图历史看文件在不在**：不在临时文件夹那块盘上的（D 盘、U 盘、网络盘）排一条队，mac 只排外接盘；效果一样。
- 没有要删的。
