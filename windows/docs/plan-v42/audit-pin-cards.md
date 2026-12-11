# 钉图 / 角落缩略图 / 晾衣绳卡片：mac ↔ Windows 差异清单

只读审查，2026-12-11。路径缩写：
- mac = `/Users/yy/Desktop/yy/Codes/Tauri/kitty-tools-v0110/macos/KittyTools/`
- win = `/Users/yy/Desktop/yy/Codes/Tauri/kitty-win-v38-shot/windows/KittyTools/`
- 规格 = `/Users/yy/Desktop/yy/Codes/Tauri/kitty-tools-v0110/.claude/skills/mac-whisker/capture.md`（第 36–59 行晾衣绳、第 62 行钉图 / 常驻缩略图 / 视频卡 / 录音卡 / GIF 卡）

换算：点 = DIP（1:1）。下面「HUD 底」一律指 mac `Style.HUD.fill` = white 0.11 @ 0.82 → **ARGB(209, 28, 28, 28)**（降低透明度时 0.97 → ARGB(247, 28, 28, 28)，Windows 对应「透明度效果」关着）；mac `Style.swift:629`。
mac 不透明图底 `HUD.solidFill` = **ARGB(255, 28, 28, 28)**（`Style.swift:632`）；HUD 主文字 white 0.95 = **ARGB(242, 255, 255, 255)**（`Style.swift:641`）。

数值对得上、没列的：角落卡最多 3 张、离工作区右下 16、6 s / 移开 2.5 s 滑走、悬停蒙层 black 0.35（`CardScrim` 89）、悬停层淡入 0.12、胶囊高 26 / 左右 10 / 图标字间距 6、只剩图标时 26 × 26 圆、角钮 22 / 字形 10 / 离边 6、角钮出现门槛 120 × 84、内描边 white 0.14 0.5（`HudStroke` 36）、钉图悬停 0.3 s 才出、钉图 Ctrl 键位、文字卡片（15 字号 / 行距 +3.5 / 四周 12 / 宽 560 且 ≤ 六成 / 高 ≤ 八成 / 深 #1E1E1E 浅白）、晾衣绳卡高 92 / 宽 64–180 / ✕ 22 离角 6 / 悬停时种类角标藏起。

---

## 一、改起来简单的（数值、顺序、文案、颜色）

### 共用的 HUD 小件（钉图圆钮、角落卡胶囊和角钮、晾衣绳 ✕ 和种类角标）

| # | 元素 | mac | Windows 现在 | 改成 | 做得到吗 |
|---|---|---|---|---|---|
| A1 | HUD 底色 | white 0.11 @ 0.82（`Shell/Style.swift:629`；`hudSkin` `Style.swift:1159`、`hudMark` `Screenshot/FlyCard.swift:542`） | `Theme.Shot.HudBackgroundStrong` ARGB(235,24,24,24)（win `Shell/Theme.cs:32`），用在 `ScreenshotCard.cs:482`（胶囊 / 角钮）、`:529`（已保存角标）、`ClotheslineCard.cs:61`（种类角标）、`:216`（✕） | 新加 `Theme.Shot.HudFill` = ARGB(209,28,28,28)（「透明度效果」关时 247），这几处换成它。别直接改 `HudBackgroundStrong`（遮罩那块还在用） | 能 |
| A2 | HUD 主文字 | white 0.95（`Style.swift:641`） | `HudText` 纯白 255（`Theme.cs:33`） | 这几处用 ARGB(242,255,255,255) | 能 |
| A3 | 外圈描边 | `hudSkin` 内 0.5 white 0.14 **加外 0.5 black 0.5**（`Style.swift:1159-1185`） | 只有一圈 `BorderThickness 0.5` `HudStroke`（`ScreenshotCard.cs:436,465,486`、`ClotheslineCard.cs:213`） | 套一层外 Border：0.5 black 0.5（ARGB(128,0,0,0)），圆角 +0.5，大小 +1（同 mac 往外 0.5）。亮图上才看得出边 | 能 |
| A4 | 悬停 / 按下 | 角落卡和晾衣绳的胶囊、圆钮**没有悬停变色**，按下缩到 0.97（`PressScale`，mac `Clipboard/PreviewView.swift:238`）；钉图圆钮是栏按钮：悬停圆里 white 0.10、按下 0.90（`Screenshot/EditorToolbar.swift:1500-1580`） | 悬停换 `HudHover` ARGB(245,52,52,52)、按下 `HudPressed`（`ScreenshotCard.cs:483-497`、`ClotheslineCard.cs:220-223`）；钉图圆钮透明底、系统按钮的悬停 | 角落卡 / 晾衣绳：`ButtonBackgroundPointerOver` / `Pressed` = 同 A1 的底，按下给 0.97 缩放（`RenderTransform` / `Scale`，可省）。钉图圆钮：悬停 white 0.10（ARGB(26,255,255,255)）叠在底上、按下 0.90 | 能 |
| A5 | 卡片图底 | `HUD.solidFill` (28,28,28) 不透明（`Style.swift:632`） | `HudBackground` (32,32,32)（`ScreenshotCard.cs:111`、`ClotheslineCard.cs:42`） | ARGB(255,28,28,28) | 能 |

### 钉图

| # | 元素 | mac | Windows 现在 | 改成 | 做得到吗 |
|---|---|---|---|---|---|
| A6 | 窗口圆角 | 10（随截图圆角放大）+ 0.5 发丝线（`Screenshot/PinPanel.swift:581-591`） | `DwmSetWindowAttribute(33, 1)` = **DWMWCP_DONOTROUND，直角**（win `Screenshot/PinWindow.cs:124-128`；PLAN-v2 §3.8 原意是「拿到圆角和阴影」） | `pref = 2`（DWMWCP_ROUND，Win11 8 px） | 能（10 做不到，DWM 只有 8 / 4，见 C1） |
| A7 | 悬停圆钮的形状 | **两颗分开的** 22 × 22 HUD 圆钮，间距 6，离右上角各 6；符号 10 pt bold、white 0.95；HUD 底 + 内外描边 + 阴影 black 0.35 / r18 / y6（`PinPanel.swift:497-515, 536-545, 690-695`；`EditorToolbar.swift:100-190`） | **一整条黑胶囊**（ARGB(210,0,0,0)、圆角 14、内边距 2、外边距 8）里两颗 28 × 28 透明按钮、间距 2、字形 12 纯白（`PinWindow.cs:147-190`） | 去掉外层 Border 的底；`StackPanel.Spacing = 6`、`Margin = 6`；每颗 Button 22 × 22、`CornerRadius 11`、底 A1、描边 A3、FontIcon 10；阴影用 Composition `DropShadow`（opacity 0.35、BlurRadius 18、Offset y 6）或 `ThemeShadow`，省掉也行（mac 26 起玻璃也不画） | 能 |
| A8 | 透明度圆钮的字形 | `circle.lefthalf.filled`（左半实心圆） | ``（`PinWindow.cs:176`，待核是哪个字形） | Segoe Fluent 里「对比度 / 半实心圆」那个（码点待核），收进 `Glyphs.cs` 起名 `Opacity` | 能 |
| A9 | 关闭钮的名字 | 「关闭」（`PinPanel.swift:505-508`） | 「关闭钉图」（`PinWindow.cs:177`） | 「关闭」 | 能 |
| A10 | 圆钮淡入淡出 | 进 0.12 easeOut、出 0.10（`PinPanel.swift:547-568`，`Style.fadeIn` / `fadeOut`） | 计时器到点直接 `Opacity = 1`，离开直接 0（`PinWindow.cs:191-213`） | Border 加 `OpacityTransition`（进 0.12；出 0.10 要分开就用 `Motion.Fade`） | 能 |
| A11 | 钉图太小不出圆钮 | 小于 64 × 34 不出（`PinPanel.swift:554`） | 没有这条 | 计时到点时 `_root.ActualWidth < 64 || ActualHeight < 34` 就不出 | 能 |
| A12 | 滚轮缩放一格 | 一行 8 点 → ×e^0.08 ≈ **1.083**（`PinPanel.swift:275-280, 666`） | ×1.1（win `KittyTools.Core/PinWheel.cs` `Math.Pow(1.1, delta/120)`） | `Math.Exp(0.08 * delta / 120)` | 能 |
| A13 | 调透明度一格 | 一行 **5%**（`PinPanel.swift:300`） | Alt + 一格 10%（`PinWheel.OpacityStep = 0.1`） | 0.05 | 能（修饰键 Alt 见 C9） |
| A14 | 缩放下限 | 原大 10% 且宽高都 ≥ 24 点，上限 5 倍（`PinPanel.swift:666-675`） | 只夹 0.1–5（`PinWindow.cs:461-471`） | 再加「宽高都不小于 24 DIP」 | 能 |
| A15 | 滚轮 / 捏合缩放的锚点 | 鼠标（⌘+ / ⌘- 和菜单才用中心）（`PinPanel.swift:666-690`） | 一律钉图中心（`PinWindow.cs:466-470`；MAC-DIFF 第 314 行写了但没写做不到的原因） | 滚轮、捏合按 `GetCursorPos` 当锚点：新左上 = 锚点 − (锚点 − 旧左上) × 比例；Ctrl+= / Ctrl+- / Ctrl+0 照旧中心 | 能 |
| A16 | 透明度浮层的内容 | 一行 224 × 30：左 14 起滑块、10–100 **按 1% 走**、右边 36 宽的「N%」（13 pt 等宽数字、secondary）、右 14；滑块填充 = 强调色；从圆钮正下方左对齐弹出、往下 4（`PinPanel.swift:1086-1134, 1003-1009`） | `Slider` 带 `Header = "透明度"`、`StepFrequency/SmallChange 10`、宽 200、没有右边的百分比、`Flyout` 默认位置（`PinWindow.cs:600-616`） | 去掉 Header；`StepFrequency = 1`、`SmallChange = 1`（LargeChange 10 可留）；右边加 36 宽 TextBlock「N%」13、`SecondaryText`、等宽数字；左右内边距 14；`Flyout.Placement = BottomEdgeAlignedLeft`；滑块填充资源 `SliderTrackValueFill*` = 强调色 | 能（放进右键菜单本身做不到，C6） |
| A17 | 右键菜单（选着字时） | 「拷贝 ⌘C / 翻译「前 12 字…」/ 用 X 搜索 / 查询「前 12 字…」/ 全选文字 ⌘A ｜ **拷贝图像**（不带键）/ 识字并拷贝 O / …」（`PinPanel.swift:775-833`；摘录 `excerpt` 换行并成空格、超 12 字加「…」） | 「拷贝选中的文字 Ctrl+C / 翻译选中的文字 / 查词 / 用X搜索「…」｜ 拷贝（不带键）…」，没有「全选文字」（`PinWindow.cs:553-584`） | 文案：「拷贝」「翻译「摘录」」「用 {0} 搜索」「查询「摘录」」（Windows 查的是翻译浮窗的查词，名字照 mac 叫「查询」）、「全选文字 Ctrl+A」（开着选字、认出字时才有）；顺序 拷贝 / 翻译 / 搜索 / 查询 / 全选文字；下一组第一项选着字时叫「拷贝图像」 | 能 |
| A18 | 钉住剪贴板内容的位置 | 鼠标那块屏**可见区正中**，超 80% 等比缩，已有一张在那格就往右下错 24（`App/AppDelegate+Entry.swift:485-493`、`Clipboard/ClipboardPanelModel.swift:1205-1214`） | 以**光标为中心**、夹在工作区里（`PinWindow.cs:870-895`） | 中心换成那块屏 `WorkArea` 的正中，错开规则不变 | 能 |
| A19 | 角落卡钉长截图 | 选区宽、顶边对齐选区、高到可见区 90%（`PinPanel.swift` `restoredFrame` 约 245-258 行） | 长截图钉到光标旁边（`ScreenshotCard.cs:627-645`） | 照 mac 的 `restoredFrame` 算 | 能 |

### 角落缩略图

| # | 元素 | mac | Windows 现在 | 改成 | 做得到吗 |
|---|---|---|---|---|---|
| A20 | 卡片尺寸 | **按选区**缩进 200 × 140、**不放大、没有下限**；图是「选区比例的顶部」（长截图只露开头一屏）（`Screenshot/FlyCard.swift:121-122, 163-185`） | 按**图本身**的像素比例、**一律放到 200 宽**（小截图被放大），下限 112 × 72、`UniformToFill` 居中裁（`ScreenshotCard.cs:33-36, 93, 219-232`） | `fit = min(1, 200/w, 140/h)`，w、h 用选区的 DIP（`origin` ÷ 屏缩放）；长截图 `Image.VerticalAlignment = Top`（露开头）。下限去掉——**待核**：带 DWM 细边框的窗口能不能 `MoveAndResize` 到 112 以下（最小跟踪尺寸）；不行就留下限、写进 MAC-DIFF | 待核 |
| A21 | 录音卡尺寸 | 波形图 200 × 125（规格第 62 行） | 没有图时按 200 × 112（`ScreenshotCard.cs:277`） | 录音 200 × 125 | 能 |
| A22 | 叠放间距 | 10（`ShotShelf.swift:55`） | 8（`ScreenshotCard.cs:38`） | 10 | 能 |
| A23 | 胶囊字号 | 图标、字都 12 medium（`ShotShelf.swift:1290-1296`） | 图标 13、字 12 regular（`ScreenshotCard.cs:418-428`） | FontIcon 12；TextBlock `FontWeight = Medium` | 能 |
| A24 | 何时只剩图标 | 高 < 90 **或** 宽 < 150（`ShotShelf.swift:1206`） | 只看宽 ≥ 196 / 168（`ScreenshotCard.cs:363`，Segoe 实测） | 补上「高 < 90 就只剩图标」；宽的门槛 mac 写 150，Segoe 实测 176 才放得下，保留实测值并记进 MAC-DIFF（字宽不同） | 能（宽门槛留实测） |
| A25 | 太小不出按钮 | 小于 76 × 34 整个不画、只剩右键（`ShotShelf.swift:1208`） | 没有（下限保住了） | A20 去掉下限后补上 | 能 |
| A26 | 录制卡中间的胶囊 | 录屏：拷贝 + **转成 GIF**（`photo.stack`）；录音、GIF：**只有拷贝**（`ShotShelf.swift:1227-1256`；转文字是 mac 独有，不算） | 录屏 / 录音 / GIF 都是 拷贝 + 打开（`ScreenshotCard.cs:382-386`） | 录屏 = 拷贝 + 转成 GIF（字形待核：一叠照片）；录音、GIF = 只拷贝；「打开」留在双击和右键里 | 能 |
| A27 | 四角圆钮的位置 | 左上 ✕；**右下**钉图（`pin.fill`，截图卡）/ 压缩（没压过的录屏）；**左下**文件夹「在访达中显示」（存过的截图、所有录制卡）；**右上留给角标**（`ShotShelf.swift:1264-1279`） | 左上 ✕、**右上**钉图（截图）/ 文件夹（录制）（`ScreenshotCard.cs:389-403`） | 钉图挪到右下；文件夹挪到左下（截图卡存过之后也出）；录屏右下加「压缩」（字形待核：两个往里的箭头）；右上空出来放角标（A29） | 能 |
| A28 | 名字「钉图」 | `Command.pin` = 「钉图」（`ShotShelf.swift:273`） | 圆钮和右键都叫「钉到屏幕」（`ScreenshotCard.cs:402, 708`） | 「钉图」 | 能 |
| A29 | 结果角标 | 右上角**强调色**角标，一直挂着：拷贝 = 22 圆 + ✓（11 bold）；存过 = 高 22 胶囊、左右 8、实心文件夹 + 目录名（11 semibold）；字是 onAccent；阴影 black 0.25 / r3 / y1；换成「存过」时 pop（`FlyCard.swift:553-597`、`ShotShelf.swift:1161-1168`）。颜色 = 当前强调色的深色值（`Style.swift:607`） | 只在存过之后左下角一枚**深色** HUD 胶囊「✓ 已保存」高 20（`ScreenshotCard.cs:502-538`）；拷贝时什么都没有 | 换成右上角的强调色角标（拷贝 ✓ 一出来就有，存过换成文件夹 + 目录名），放在卡片**里面**离右上各 6（mac 伸出卡片 10 / 10，C5）；颜色用 `AccentPalette` 的深色值（不是写死的 `BrandPink`） | 能（伸出去那一截做不到） |
| A30 | 截图卡右键 | 拷贝 / 存储 / 共享… / 改标注 / 钉图 /（**存过才有**）在访达中显示 / 在历史里看 ｜ 关闭（`ShotShelf.swift:427-450`） | 多一个「打开」；「在资源管理器中显示」没存过时**灰着**；「钉到屏幕」（`ScreenshotCard.cs:700-716`） | 去掉「打开」（双击照旧打开）；没存过时不列「在资源管理器中显示」；改名「钉图」 | 能 |
| A31 | 录制卡右键 | 拷贝 / 共享… / 转成 GIF / 压缩 / 打开 / 在访达中显示 / 在历史里看 ｜ 移到废纸篓（危险色）｜ 关闭（修剪、转文字 mac 独有）（`ShotShelf.swift:431-444, 1181-1186`） | 拷贝 / 共享… / 打开 / 在资源管理器中显示 ｜ 转成 GIF（10 fps，长边 800）/ 压缩（不超过 60%）｜ 移到回收站 / 在历史里看 ｜ 关闭（`ScreenshotCard.cs:718-753`） | 顺序和分组照 mac；文案去掉括号（「转成 GIF」「压缩」）；「移到回收站」单独一组、字用 `Kitty.Danger`（同 `ClotheslineCard.cs:286-289` 的写法）；压缩出来的那张不给「压缩」（mac 按文件名「 压缩版」认，Windows 压缩产物的名字待核） | 能 |

### 晾衣绳卡片（静态样子和悬停层）

| # | 元素 | mac | Windows 现在 | 改成 | 做得到吗 |
|---|---|---|---|---|---|
| A32 | 悬停蒙层 | **不压暗**（2026-12-09 拍板 D3，`Screenshot/ClotheslineView.swift:130-133`；规格第 53-55 行） | 盖 black 0.35（`ClotheslineCard.cs:202`） | 删掉那块 Border | 能 |
| A33 | ✕ 出现 | 0.6 → 1 + 淡入，`glide`（0.26 / 0.10）；减弱动态效果只淡入（`ClotheslineView.swift:133, 145-147`） | 整层 0.12 淡入（`ClotheslineCard.cs:196-200`） | ✕ 单独做：Composition `Scale` 0.6 → 1（中心点在钮中心，`Motion.CurveTo` + glide）+ 淡入；收起反过来 | 能 |
| A34 | ✕ 的底和悬停 | 同 A1 / A3 / A4（`ClotheslineView.swift:199-207`） | `HudBackgroundStrong` + `HudHover` / `HudPressed`（`ClotheslineCard.cs:216-223`） | 同 A1 / A3 / A4 | 能 |
| A35 | 种类角标 | 10 semibold、左右 6 上下 2、HUD 底胶囊、白字、离角 6（`ClotheslineView.swift:226-238`） | 底 `HudBackgroundStrong`、内边距 (6,1,6,2)、圆角 8（`ClotheslineCard.cs:57-77`） | 底 A1；内边距 (6,2,6,2)；圆角取高的一半（胶囊） | 能 |
| A36 | 没图时的底 | 只有 `solidFill`，没有图标（`ClotheslineView.swift:121-126`） | 底下垫一个 24 的 麦克风 / 播放 / 图片 字形（`ClotheslineCard.cs:45-53`） | 去掉字形、底用 A5；**待核**：Windows 历史里录音有没有缩略图（mac 是波形图），没有的话录音卡留着字形、记进 MAC-DIFF | 待核 |
| A37 | 夹子颜色 | 当前强调色的深色值（`Style.Shot.accent`，`Style.swift:607`） | 写死 `BrandPink` 0.9（`ClotheslineCard.cs:245`） | `AccentPalette` 深色值（样子另见 B6） | 能 |

---

## 二、要改结构的

| # | 元素 | mac | Windows 现在 | 改成 | 做得到吗 |
|---|---|---|---|---|---|
| B1 | **钉图的透明度** | 整扇窗口 `alphaValue`：调低了**透出下面的东西**（`PinPanel.swift:328-331`） | 只改 `_image.Opacity`，底是**黑的**（`PinWindow.cs:62, 438-441`）：调低了是**变暗**、看不到下面 | 钉图的 HWND 加 `WS_EX_LAYERED` + `SetLayeredWindowAttributes(LWA_ALPHA)`（仓库里 `StatusScreen/StatusScreenPanel.cs:849`、`Screenshot/ShotFlash.cs:60` 已经这么用，不过那两个是纯 Win32 窗口）。成了之后顺带：钉上时整窗 0.12 淡入（现在是窗框先出、里面 0.12 淡入，`PinWindow.cs:131`）、关闭 0.16 easeIn 淡出（mac `PinPanel.swift:423-442`；现在直接 `Close()`） | **待核**：WinUI 3 窗口加分层在用户机器上的表现要实测（已知「分层 + 不进截图」整个看不见；钉图不设不进截图）。不成就记 MAC-DIFF：「透明度是变暗，不是透明」 |
| B2 | 钉图中央百分比 HUD | 缩放时中央「N%」、⌘ 滚动时「透明度 N%」；高 26、圆角 6、左右 12、SF Mono 12 semibold、HUD 皮肤；最后一次变化后 0.7 s 淡出 0.10（`PinPanel.swift:471, 520-528, 698-722`） | 没有（MAC-DIFF 第 314 行「本来就没有」） | `_root` 里正中一个 Border：高 26、`CornerRadius 6`、`Padding 12,0`、Cascadia Mono 12 SemiBold、底 A1 + 描边 A3；滚轮 / 捏合 / Ctrl+= / Ctrl+- / Ctrl+0 写「{倍数×100}%」，Alt+滚轮写「透明度 N%」；`DispatcherQueueTimer` 0.7 s 后 `Motion.Fade` 到 0（0.10 s） | 能 |
| B3 | 视频卡 / 录音卡 / GIF 卡的标记 | 录屏：正中 28 圆（矮卡 22）+ 播放三角 12（9）bold、左下时长胶囊（11 semibold 等宽数字、高 18、左右 6、离角 6），都是 `hudMark`（HUD 底 + 内描边、没有外圈）；录音：图是波形（200 × 125）、左上 18 圆 + waveform 9 bold + 时长胶囊、没有播放符号；GIF：左下「GIF」胶囊；悬停时这几样淡出让给按钮（`FlyCard.swift:490-550`、`ShotShelf.swift:1132-1150`） | 录屏只有封面、没有播放圆和时长；录音是正中 28 的麦克风 + 文件名（`ScreenshotCard.cs:120-145`）；GIF 没有标记 | 加这三样标记；时长用 `StorageFile.Properties.GetVideoProperties/GetMusicPropertiesAsync().Duration` 读（或录完时把秒数传进 `ShowFile`）；录音的波形图要录的时候存电平包络——**待核** Windows 录音有没有留电平；没有就先只换成左上 waveform 圆 + 时长、去掉文件名，波形图记 MAC-DIFF | 能（波形图待核） |
| B4 | 胶囊忙着时 | 拷贝 / 存储进行中胶囊 0.5 + 小转圈、禁用（`ShotShelf.swift:1256-1262, 1303`） | 没有 | 中间那排 `Opacity 0.5` + `ProgressRing`（16）+ `IsEnabled=false` | 能 |
| B5 | 角落卡出现 / 收走 / 让位 | 出现：从飞行卡片原地交接（S1）；没飞时整张 0.2 s 淡入（`Style.Beat.cardFadeIn`）；GIF / 压缩版 pop 0.85 → 1 + 淡入。收走：往右滑出屏 0.28 s easeIn。让位：从下往上一张接一张晚 40 ms 被推上去，弹簧 response 0.35 / 阻尼比 0.8（`ShotShelf.swift:152-168, 474-533, 851-855`） | 出现：窗口带深色底**一下子出来**，只有图 0.12 淡入（`ScreenshotCard.cs:297-300`）；收走：`Hide` 直接没（`:897-916`）；让位：`MoveAndResize` 一下到位（`:304-325`） | 让位和滑走只**挪窗口**（不改尺寸）：`DispatcherQueueTimer` / `CompositionTarget.Rendering` 每帧 `AppWindow.Move`，弹簧照 mac 参数、错开 40 ms；滑走 0.28 easeIn 到屏外再关。出现：B1 成了就整窗 0.2 淡入，不成至少淡 `_root` 而不是只淡图 | 让位、滑走能；整窗淡入看 B1；飞入见 C11 |
| B6 | 晾衣绳夹子 | 弹簧夹位图 14 × 36（夹腿 7.2 × 30 左亮右暗渐变 + 竖高光 + 0.35 细边、金属弹簧圈 9.4 × 3.8、弹簧臂、右下投影）；绳子穿过的那一点在卡片顶边上方 6，**只有下端约 6 点咬进卡片**；横着在上沿正中 ±22% 宽的地方（按编号）（`ClotheslineView.swift:293-447`、`Screenshot/ClotheslineLayout.swift:28, 88, 105`） | 卡片里正中两根 4.5 × 12 粉条、底下圆角 2（`ClotheslineCard.cs:231-258`） | 卡片里能画的只有咬进去那一截：用 Win2D 照 `PegArt.draw` 的路径画（或出一张 3 倍 PNG），裁在卡片顶边，横向位置照 `clip(for:)`；上面那 20 点见 C5 | 卡片里那截能；整只夹子做不到 |
| B7 | 晾衣绳上的结果角标 | 拷贝 / 存储成功时右上角弹出同 A29 的角标（pop），停 1.3 s 淡掉（`ClotheslineView.swift:265-290`、`ClotheslineLayout.swift:283`） | 没有 | 同 A29（卡片里右上离边 6），挂上 / 拷贝时出、1.3 s 后淡出 | 能（伸出去做不到） |

---

## 三、做不到的（写进 MAC-DIFF 的理由）

| # | 元素 | mac | Windows | 为什么做不到 |
|---|---|---|---|---|
| C1 | 三种卡 / 钉图的圆角、发丝线、阴影 | 圆角 10、white 0.25 / 0.5 发丝线、black 0.28 / r16 / y6（`shotCard`，`Style.swift:1136-1143`）；钉图系统阴影 + separator 发丝线 | DWM 的 8 px 圆角、系统细边框、系统阴影 | 外壳由 DWM 画（MAC-DIFF 第 135 行）；透明窗口画自己的圆角阴影在用户机器上是白的。边框颜色可用 `DWMWA_BORDER_COLOR` 调近一点（可选，待核值得不得） |
| C2 | 钉图钉上 1.04 → 1、关闭缩到 0.92 | 窗口逐帧改尺寸（`PinPanel.swift:368-421`） | 只淡（还得看 B1） | 逐帧改窗口尺寸 DWM 跟不上（MAC-DIFF 第 31 行）；只缩里面的内容会被窗口边裁掉 |
| C3 | Ctrl+= / Ctrl+- 走 settle | 窗口帧动画 0.24（`PinPanel.swift:655-661`） | 一下到位 | 同 C2 |
| C4 | 晾衣绳悬停「拿起来」：放大 3% + 多一层 black 0.14 / r22 / y9 影 | `ClotheslineView.swift:138-143` | 没有 | 同 C2；阴影是 DWM 的、改不了 |
| C5 | 角标伸出卡片 10 / 10、夹子上半截露在卡片上面 | `FlyCard.swift:561`、`ClotheslineView.swift:304-309` | 只能画在卡片里 | 不透明窗口画不出自己的边；透明大窗在用户机器上是白的 |
| C6 | 透明度滑块在右键菜单里 | 子菜单「透明度 ▸」里一行滑块 | 「透明度 N%…」开一个小浮层 | `MenuFlyout` 只收菜单项，放不了 Slider（MAC-DIFF 第 108 行） |
| C7 | 钉图上选字的高亮 | 系统实况文本画（VisionKit），系统选中色 | 自己按 OCR 词框画：强调色 0.35、圆角 2、外扩 1（`PinWindow.cs:290-312`） | 没有 VisionKit。现状可留；唯一可再对的是颜色——mac 用的是系统选中色（跟系统强调色，不跟 Kitty 的强调色设置），Windows 现在用 Kitty 的，待核要不要换成系统的 |
| C8 | 带阴影的窗口截图钉上去 | 不裁圆角、不描边、不加系统阴影，四周透明（`PinPanel.swift:300-320, 584-591`） | 黑底 + DWM 框 | 透明窗口在用户机器上是白的 |
| C9 | 调透明度的修饰键 | ⌘ + 滚动 | Alt + 滚轮 | Ctrl + 滚轮在 Windows 上就是缩放，触控板捏合到程序这里也是它 |
| C10 | 钉图圆钮的材质 | `.hudWindow` 毛玻璃（withinWindow） | 纯色 A1 | 可以试 WinUI 的应用内 `AcrylicBrush`（模糊的正好是钉图本身），**待核**性能；mac 26 起也是「玻璃里垫底色」，纯色够用 |
| C11 | S1「咔嚓，飞入」 | 截图从选区飞到右下角、落地交接给常驻缩略图 | 角落直接淡入（`ScreenshotCard.cs:2` 写「0.1.0 用户定：不从选区飞过去」） | 从选区大小缩到卡片大小要逐帧改窗口尺寸（C2）或全屏透明层（白）。只能做「固定大小的卡片窗口沿弧线挪过去」的近似。**要用户定**：0.1.0 那次是用户反馈，不是做不到 |

---

## 四、MAC-DIFF（`/Users/yy/Desktop/yy/Codes/Tauri/kitty-win-v38-shot/windows/MAC-DIFF.md`）里属于这一片的条目

| 行 | 条目 | 结论 |
|---|---|---|
| 108 | 钉图透明度滑块在「透明度 N%…」打开的小浮层里 | **留**（MenuFlyout 放不了滑块）。浮层内容照 A16 改成 mac 那一行 |
| 314 | 钉图：Alt + 滚轮一格 10%、不出中央「透明度 N%」HUD、滚轮缩放以钉图中心 | 拆开：**Alt 留**（C9）；**10% 改 5%**（A13）；**中央 HUD 照 mac 做**（B2，「本来就没有」不是做不到的理由）；**锚点改成鼠标**（A15）；触控板两指滑认不认得出照旧等 HANDTEST 2306 |
| 177 | 长截图时相交的钉图藏起来（mac 淡到 0.3、不接鼠标） | **留**：点穿要分层窗口，「分层 + 不进截图」在用户机器上看不见，不设又会被拍进长图。原因已写清 |
| 84 | 钉图上选字用 Windows 识字的词框、查词开翻译浮窗、搜索用启动器 | **留**（没有 VisionKit / 系统词典）；但右键文案和顺序照 A17 改 |
| 82 | 角落缩略图的键盘没看「最近 1 秒有没有打字」 | **改成照 mac**：片段展开已经有只听不拦的 Raw Input 键盘（第 78 行），记下最后一次按键的时刻就行（待核那份监听在片段展开关着时起不起） |
| 312 | 共享面板挂在点的那扇窗口上（mac 在点的地方放 1 点锚点窗口）；角落卡点了共享 60 s 内不收走 | **留**：`DataTransferManager` 不能指定弹出位置。60 s 那条是行为，不在这次样式范围 |
| 135 | 窗口外壳 DWM 画、退场不淡出 | **留**（C1–C4）。B1 实测成了的话，把「钉图 / 角落卡退场不淡出」从这条里拿出来 |
| 168 | Windows 10 直角 | **留** |
| 386 | 晾衣绳：每张卡一扇不透明 DWM 小窗、排成直线不垂不歪、新挂上的淡入；夹子只画卡片里那截、没有弹簧那道弧 | 小窗、直线、动作归你那边。夹子这句**改写**：mac 12-09 已换成弹簧夹，「没有那道弧」过时了 → 改成「只画得了咬进卡片的那一截（B6），上面 20 点画不出窗口」。悬停层这次要补一句：**不压暗、✕ 缩放出现照 mac，放大 3% 和加深阴影做不到**（C4） |
| 386（菜单） | 压缩出来的录屏照样有「压缩」 | **改成照 mac**（A31），待核 Windows 压缩产物的文件名能不能认出来 |
| 386（拖到回收站不取下） | — | **留**（会把用户存的文件真扔了，原因已写清；行为不是样式） |
| 243 | 便签墙「不放大 1.02（全 App 不做放大）」 | 不是这一片的，但「全 App 不做放大」挡着这一片的 mac 放大：钉图 1.04、GIF 卡 0.85 → 1、晾衣绳 1.03。前一个和后一个本来就被 DWM 挡（C2 / C4）；GIF 卡的内容在自己窗口里从 0.85 长到 1 是**做得到**的（窗口一次定好大小），要不要做**问用户**（`Shell/Motion.cs:192` 写着「0.1.0 用户反馈不再从 0.85 放大」） |
| （没进 MAC-DIFF） | `ScreenshotCard.cs:2`「0.1.0 用户定：不从选区飞过去」 | 照新规矩要么做（近似，C11），要么写进 MAC-DIFF 并写原因。**问用户** |
| （没进 MAC-DIFF） | `Theme.Shot.Accent` 写死 `BrandPink`（`Theme.cs:28`），mac `Shot.accent` 跟着强调色 | 这一片的角标、夹子先各自用 `AccentPalette` 深色值（A29、A37）；`Shot.Accent` 本身遮罩那块也在用，归那边一起改 |

附带看到的两处注释和代码对不上（不影响样子，顺手改注释）：`PinWindow.cs:130` 写「从 1.04 倍弹回原大小」、`ClotheslineCard.cs:151` 写「淡入 + 一点点放大」，但 `Motion.Appear` 只淡入（`Shell/Motion.cs:192-198`）。
