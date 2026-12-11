# 截图历史窗口 / 长图标注窗口 / 长截图预览面板：Windows 对 mac 的差异清单

只读审查，2026-12-11 14:50 左右的工作区。

- mac 基准：`kitty-tools-v0110/macos/KittyTools/`（下文简写 `mac/`），规格 `.claude/skills/mac-whisker/capture.md` 第 35 行（截图历史）、第 61 行（标注遮罩）、第 63 行（长截图），核心 `rule.md` §3。
- Windows 基准：`kitty-win-v38-shot/windows/KittyTools/`（下文简写 `win/`）。**`ShotHistoryWindow.cs`、`LongAnnotateWindow.cs`、`ScreenshotSession.cs` 有没提交的改动**（PLAN-v42 R216 / R220，正在改），行号按 14:48 的工作区算，之后会漂。`ScrollPreviewPanel.cs` 没改动。
- 换算：mac 的 pt = Windows 的 DIP（1:1）。只列真的不一样的；数值对得上的不列。第 E 节列「工作区里已经改对了」的，免得重复改。

---

## 0. 跨块的全局刻度（这三扇窗口都受影响；改 Styles.xaml / Theme.cs 要和别的块一起定，工作区注释里写了「块 6 统一刻度时再收」）

| 元素 | mac | Windows 现在 | 改成 | 做得到吗 |
|---|---|---|---|---|
| 卡片圆角 `Kitty.Corner.Card` | card 10（rule.md §3 圆角） | 8（`win/Shell/Styles.xaml:103`） | 10 | 能。PLAN-v7 §2.1 定 8 的理由是「Windows 11 本身就是 8 / 4」，属于 Windows 习惯，已经不算理由 |
| 控件圆角 `Kitty.Corner.Control` | control 6 / mini 4 | 4（`Styles.xaml:104`） | 拆成 Control 6、Mini 4 两档 | 能 |
| 正文字号 `Kitty.FontSize.Body` | 13 | 14（`Styles.xaml:113`） | 13 | 能。PLAN-v7 定 14 是 Windows 习惯 |
| 元信息字号 `Kitty.FontSize.Meta` | 11 | 12（`Styles.xaml:115`） | 11 | 能。「Windows 最小的 Caption 是 12」是习惯，不是做不到 |
| 组标题 `Kitty.FontSize.GroupHeader` | 11 semibold | 12（`Styles.xaml:116`） | 11 | 能 |
| 危险色 `Kitty.Danger` | systemRed：浅 #FF3B30 / 深 #FF453A（`mac/Shell/Style.swift:518`） | #C42B1C / #FF6B5B（`Styles.xaml:24,59`） | 改成 mac 的两档 | 能 |
| 截图家族强调色 `Theme.Shot.Accent` | 当前强调色的深色值，跟设置里换的强调色走（`mac/Shell/Style.swift:607`） | 写死 BrandPink（`win/Shell/Theme.cs:28`）；长截图面板的 ✓、长图标注的「拷贝」直接用 `Theme.BrandPink` | 改成 `AccentPalette` 的深色值；填充上的符号用 OnAccent（亮强调色上是 black 0.85） | 能 |
| HUD 文字三档 | white 0.95 / 0.60 / 0.40（`Style.swift:641-643`） | HudText 1.0、HudTextMuted 0.90、HudTextSecondary 0.70、HudTextFaint 0.35（`Theme.cs:33-35,49`） | 0.95 / 0.60 / 0.40 | 能 |
| HUD 分隔线 | 1 × 18，white 0.14（`Style.swift:649`，`mac/Screenshot/EditorToolbar.swift:1468-1478`） | 截图遮罩 0.235（`Theme.cs ToolbarSeparator`）、长截图面板 0.18（`ScrollPreviewPanel.cs:333`）、长图标注 0.35（`LongAnnotateWindow.cs:369` HudTextFaint） | 统一 white 0.14 | 能 |
| HUD 栏按钮（`SelectionOverlayWindow.ToolbarButton`，`win/Screenshot/SelectionOverlayWindow.cs:1541`，长截图面板和长图标注都用它） | 32 × 32，符号 15 medium，HUD.text 0.95；悬停 white 0.10 底、圆角 `Shot.toolRadius` 12；按下缩到 0.90；禁用整体 0.35（`EditorToolbar.swift:1447-1466, 1501-1534`） | 字形 16、HudTextMuted 0.90、圆角 4、悬停 / 按下是 WinUI Button 默认的底 | 字形 15、0.95、圆角 12、悬停 white 0.10、按下 0.90、禁用 0.35 | 能。和截图遮罩那份同一个函数，跟块 4 截图遮罩那位一起改 |

---

## A. 改起来简单的数值（尺寸、间距、圆角、字号、颜色、顺序、文案）

### A1 截图历史窗口

| # | 元素 | mac | Windows 现在 | 改成 | 做得到吗 |
|---|---|---|---|---|---|
| H1 | 窗口最小尺寸 | contentMinSize 720 × 420（`mac/Screenshot/ShotHistoryWindow.swift:468`） | 没设（`win/Screenshot/ShotHistoryWindow.cs:234` 只 Resize 960 × 620） | `OverlappedPresenter.PreferredMinimumWidth/Height` = 720 / 420 × 缩放（同 `win/Settings/SettingsWindow.cs:358-359`） | 能 |
| H2 | 网格外边距 | LazyVStack `.padding(16)` 四边都是 16（`mac/Screenshot/ShotHistoryView.swift:179`） | `Padding(16, 4, 16, 24)`（`ShotHistoryWindow.cs:125`） | `Padding(16)` | 能 |
| H3 | 组和组、标题到网格的间距 | LazyVStack `spacing: 18`（`ShotHistoryView.swift:148`）；旧截图 `kitty-tools-main/docs/assets/shots/shot-history-light.png` 量下来标题底到卡片顶约 18、上一组时间字到下一组标题约 18 | StackPanel `Spacing 4` + 标题 `Margin(0,12,0,4)`（`ShotHistoryWindow.cs:125, 424`），加上 GridViewItem 默认下边距 4，实际是标题到卡 8、组到组约 20 | StackPanel `Spacing 18`，标题 Margin 只留左边（见 H4） | 能 |
| H4 | 组标题 | 11 semibold tertiary，左缩进 10（`ShotHistoryView.swift:170-175`） | 12 semibold tertiary，左缩进 0（`ShotHistoryWindow.cs:419-425`） | FontSize 11，`Margin(10,0,0,0)` | 能 |
| H5 | 组标题的日期写法 | 今天 / 昨天 / 模板 `Md`、`yMd`（`ShotHistoryWindow.swift:195-216`）；旧截图里是「11/1」 | 「M 月 d 日」「yyyy 年 M 月 d 日」（`win/KittyTools.Core/ShotHistoryRules.cs:532-533`） | 照 mac 的模板出：简体中文「M/d」「y/M/d」（CLDR zh 的 Md / yMd），英文照 en 的 Md / yMd。**待核**：拿 mac 截图自检 `shot-history` 的当前图对一下字 | 能 |
| H6 | 卡片之间的间距 | GridItem `spacing: 12`、行间 `spacing: 12`（`ShotHistoryView.swift:152-156`） | GridView 默认 ItemContainer 的 Margin（0,0,4,4），没改（`ShotHistoryWindow.cs:427`） | ItemContainerStyle：Margin 0,0,12,12、Padding 0、MinWidth/MinHeight 0 | 能 |
| H7 | 卡片悬停 / 按下 | 没有悬停底、没有按下动画（`ShotHistoryView.swift:461-523`） | GridViewItem 默认的悬停底、按下缩小、键盘焦点框 | ItemContainerStyle 里把 PointerOver / Pressed 的底设透明、关掉按下动画；焦点框 `UseSystemFocusVisuals=False`（选中描边就是指示） | 能 |
| H8 | 右边大预览的圆角 | card 10（`ShotHistoryView.swift:272`） | `Kitty.Corner.Card` 8（`ShotHistoryWindow.cs:147`） | 10（卡片已经局部写成 `CardRadius = 10`，这里也用它） | 能 |
| H9 | 大预览里的图 | aspect fit、四边让 4（`ShotHistoryView.swift:276-279`） | Image Uniform 直接塞满 Border（`ShotHistoryWindow.cs:132-150`） | Image `Margin(4)` | 能 |
| H10 | 大预览没图时 | 种类符号 28 secondary（`ShotHistoryView.swift:281-282`） | 空着（`ShotHistoryWindow.cs` Select：`_preview.Source = null`） | 盖一个 FontIcon（KindGlyph，28，SecondaryText），有图时藏 | 能 |
| H11 | 信息第一行 | 只写时间（shortened）· 像素尺寸 · 来源，12 pt primary（`ShotHistoryWindow.swift:219-226`，`ShotHistoryView.swift:288`） | 「yyyy-MM-dd HH:mm」· 尺寸 · 来源，Body 14（`ShotHistoryWindow.cs:151-155, 678`） | 时间用 `ToString("t", L10n.Culture)`（同卡片下那行），FontSize 12 | 能 |
| H12 | 信息第二行 | 只在有内容时出：「已存到「文件夹名」」· N 条标注 · 钉过，11 secondary（`ShotHistoryWindow.swift:229-243`，`ShotHistoryView.swift:289-292`） | 总有一句：「已存到 X」（没有「」）/「存过（文件已经不在了）」/「没存成文件」，Meta 12（`ShotHistoryWindow.cs:156-160, 690-697`） | 「已存到「{0}」」；没存过不写；「文件已经不在了」mac 没有，照 mac 去掉；FontSize 11；全空时藏起这一行 | 能 |
| H13 | 信息和操作之间 | 一条 `Divider()`（`ShotHistoryView.swift:293, 314`） | 没有 | 加一条发丝线（`Kitty.Hairline`，1 px） | 能 |
| H14 | 操作行的排法 | VStack `spacing 8`；一行 = 符号 + 标题（13 pt）+ 右边键位（13 pt tertiary、等宽数字），plain 按钮、没有悬停底（`ShotHistoryView.swift:333, 372-388`） | StackPanel `Spacing 2`；Button 默认 Padding（约 11,5,11,6）、有悬停底；图标 14、ColumnSpacing 10、标题 Body 14、键 Meta 12 secondary（禁用 tertiary）（`ShotHistoryWindow.cs:162, 747-766, 861-895`） | Spacing 8；Button `Padding 0`、`MinHeight 0`、悬停 / 按下底透明；图标 13、图标到字 6（mac Label 的间距，**待核**）、标题 13、键 13 tertiary | 能 |
| H15 | 单条截图的操作文案 | 改标注 ↩ / 拷贝 ⌘C / 存储到「桌面」⌘S / 另存为… ⇧⌘S / 共享… / 钉到屏幕 T / 识字并拷贝 ⌘O / 在访达中显示 ⇧⌘R / 删除 ⌫（`ShotHistoryView.swift:335-367`） | 「存储」、「钉到屏幕 Ctrl+P」、「删除…」（`ShotHistoryWindow.cs:836, 839, 842`） | 「存储到「{0}」」（同截图工具栏的 saveTitle）；钉图键改成单键 **T**（mac 第五轮体检 U4③：⌘P / Ctrl+P 是打印），`OnPreviewKeyDown` 跟着改（`ShotHistoryWindow.cs:1190`），在搜索框里打字时不认；「删除」不带省略号 | 能 |
| H16 | 「在资源管理器中显示」能不能点 | 没有文件时变灰（`ShotHistoryView.swift:365-366, 427-428`） | 一直能点、点了出提示（`ShotHistoryWindow.cs` Actions 里 Enabled 写死 true） | Enabled = 有文件（`FilePath ?? SavedPath` 存在） | 能 |
| H17 | 录制那几条的顺序和文案 | 打开 ↩ / 拷贝 ⌘C / 共享… / 转成 GIF / 压缩 /（转文字）/（修剪…）/ 在访达中显示 ⇧⌘R / 删除 ⌫（`ShotHistoryView.swift:349-367`，标题在 `mac/Screenshot/ShotShelf.swift:261-270`） | 打开 / 拷贝 / 共享… / 在资源管理器中显示 / 转成 GIF（10 fps，长边 800）/ 压缩（不超过 60%）/ 从历史里删掉…（`ShotHistoryWindow.cs:814-828`） | 顺序：打开、拷贝、共享…、转成 GIF、压缩、（修剪…，块 5 做了修剪窗口再加）、在资源管理器中显示、删除；文案去掉括号里的参数，「从历史里删掉…」改「删除」 | 能 |
| H18 | 压缩版的录屏还有没有「压缩」 | 没有（`mac/Screenshot/VideoExport.swift:374-377`：`isCompressed` 时只给 GIF） | 有（`ShotHistoryWindow.cs:824`；MAC-DIFF 第 391 行也记着） | 文件名带「 压缩版」后缀时不给「压缩」 | 能 |
| H19 | 「打开」「压缩」的图标 | `play.rectangle`、`arrow.down.right.and.arrow.up.left`（`ShotHistoryView.swift:349`，`ShotShelf.swift` compressSymbol） | `OpenInNewWindow`、`Down`（`ShotHistoryWindow.cs:814, 824`） | 打开用 Play（E768）一类、压缩用 BackToWindow（E73F，两个箭头往里收）；**待核**：和视频卡上同一动作的图标一致（全 App 同一动作同一图标） | 能 |
| H20 | 卡片 / 预览占位符号 | 截图 photo、长截图 rectangle.expand.vertical、录屏 video、录音 waveform、GIF photo.stack（`ShotHistoryView.swift:257-265`） | 录屏 Record、录音 Microphone、GIF Image、截图和**长截图**都是 Screenshot（`ShotHistoryWindow.cs:1557`） | 截图 Image / Photo、长截图 `Glyphs.LongScreenshot`（EC8F，已有）、录屏 Video（E714）、录音用 App 里录音那一族在用的字形（**待核**）、GIF Image | 能 |
| H21 | 多选时右边那一格 | 180 高的框里：`square.on.square` 26 secondary + 「已选 N 项」13 medium（`ShotHistoryView.swift:304-312`） | 框是空的，「已选 N 项」在框下面、Body 14（`ShotHistoryWindow.cs:717-727`） | 框里放图标（Glyphs 里「多张」一类，**待核**用哪个）+ 「已选 N 项」13 SemiBold/Medium，框下面那行只放摘要 | 能 |
| H22 | 多选摘要的写法 | 「截图 × 2 · 录屏 × 1 · 12.3 MB」，没大小时不写（`ShotHistoryWindow.swift:390-400`），12 secondary | 「2 张截图 · 1 段录屏 · 共 12 MB」，总写大小（`ShotHistoryRules.cs:480-501`），Meta 12 | 「{种类} × {N}」、大小前不加「共」、0 字节不写 | 能（PLAN-v37 D 的英文单复数随之作废，英文同 mac「Screenshot × 2」） |
| H23 | 多选时右边四行的文案 | 拷贝 ⌘C / 存储到「桌面」⌘S / 在访达中显示 ⇧⌘R / 删除 ⌫，**不带条数**（`ShotHistoryView.swift:315-322`） | 「拷贝 N 项」「存储 N 项」「删除 N 项…」（`ShotHistoryWindow.cs:847-857`，和右键菜单共用一份） | 右边那列不带条数（同单条的叫法）；条数只在右键菜单里写（见 H24） | 能（右边那列和菜单分成两份列表） |
| H24 | 右键菜单 | 单张截图：改标注 / 拷贝 / 存储到「桌面」/ 另存为… / 共享… / 钉到屏幕 / 识字并拷贝 / 在访达中显示 ─ 删除（红）；录制：打开 / 拷贝 / 共享… / 转成 GIF / 压缩 /（转文字）/（修剪…）/ 在访达中显示 ─ 删除；多选：拷贝 N 项 / 存储 N 项到「桌面」/ 在访达中显示 ─ 删除 N 项。没有图标、没有键位（`ShotHistoryView.swift:390-432`） | 和右边那列同一份：每项带图标和键位，删除前没有分隔线，多选的「存储 N 项」不带文件夹名（`ShotHistoryWindow.cs:772-805`） | ① 删除前加 `MenuFlyoutSeparator`；② 多选写「存储 {N} 项到「{文件夹}」」；③ 顺序同 H15/H17；④ 图标和键位：mac 没有——照 mac 就去掉，但和 PLAN-v7 ActionMenu「每一项带图标、键位右对齐」冲突，**待用户定** | 能 |
| H25 | 删除确认的字 | 单条多条同一句：标题「删掉 N 条？」，按钮「删除」，说明「历史里这几条连同留着的原图一起删掉，不能撤销；已经存到文件夹里的文件不动。」（`ShotHistoryView.swift:62-76`） | 三种：「从历史里删掉这一条？」「删除这张截图？」「删除这 N 项？」，说明各一句（`ShotHistoryWindow.cs:1153`、`1535`） | 统一成 mac 那一句（确认框本身是系统的 ContentDialog，不用换） | 能 |
| H26 | 底下「共 N 条」那一行 | 高 36、左右 16、字 11 secondary、`DangerButton` small（`ShotHistoryView.swift:200-215`） | 高 40、字 Meta 12、按钮默认大小（约 32 高）（`ShotHistoryWindow.cs:177-204`） | Height 36、字 11、按钮 `Padding(8,1,8,2)` `MinHeight 0` `FontSize 11`（mac small 约 20 高，**待核**实机量） | 能 |
| H27 | 空状态的位置 | 网格顶上让 80 再画（`ShotHistoryView.swift:146`） | `EmptyState.Create` 自带 Padding 24，放在 StackPanel 顶上（约离顶 28） | 外面再加 `Margin(0,80,0,0)` | 能 |
| H28 | 空状态的字 | 搜不到：放大镜 +「没有匹配的截图」+「换个词试试」；平常：时钟 +「还没有截图」+「截图、长截图和录屏录音都会留在这里，保留 N 天」（0 天写「一直留着」，`ShotHistoryView.swift:225-255`） | 「没有符合的」+「换个关键词，或者切回「全部」」；「截图、长截图、钉过的图和录制都会记在这里，留 30 天」——**30 天是写死的**，设置改了也不变（`ShotHistoryWindow.cs:409-410`） | 照 mac 的字，天数读 `SettingsService.Current.ShotHistoryDays`（`ShotHistoryRules` 里加一个 KeepLine，同 CountLine） | 能 |
| H29 | 筛选控件的字号 / 宽 | 系统分段控件、至少 280 宽（`ShotHistoryView.swift:43-51`） | SelectorBar（下划线式标签）（`ShotHistoryWindow.cs:100-107`） | 见 B2（换控件） | — |
| H30 | 键位标注 | mac 写 ⌘ 系列 | Windows 写 Ctrl+… | 不改（键名跟系统，AGENTS 允许） | — |

### A2 长截图预览面板（`win/Screenshot/ScrollPreviewPanel.cs`，对 `mac/Screenshot/ScrollCapture.swift` 的 `ScrollCaptureHUD`）

| # | 元素 | mac | Windows 现在 | 改成 | 做得到吗 |
|---|---|---|---|---|---|
| S1 | 离选区的间隔 | 10（`ScrollCapture.swift:813`） | 12（`ScrollPreviewPanel.cs:39`） | 10 | 能 |
| S2 | 面板高度 | 和选区一样高、至少 260，顶边对齐选区；两边都放不下时放进选区右上角、320 高、离选区顶和右各 10（`ScrollCapture.swift:808-826`） | 固定 430（`ScrollPreviewPanel.cs:38, 251`），顶边对齐选区；放进选区里时不往里让 10（`KittyTools.Core/ScrollPreview.cs:176-189`） | 高 = `max(选区高, 260)`（放进选区时 320），再夹在工作区 − 2 × 间隔里；放进选区时 y = 选区顶 + 10 | 能 |
| S3 | 竖向间距 | 预览→读数 6、读数→状态 2、状态→速度 6、速度→按钮 6（`ScrollCapture.swift:1079-1080`） | 读数上 8、状态上 2、速度上 10、按钮上 10（`ScrollPreviewPanel.cs:48, 130, 181, 211`） | 6 / 2 / 6 / 6 | 能 |
| S4 | 状态行 | 11 pt；平常 HUD 次要字 0.60；**固定两行高、一行时竖直居中**（`ScrollCapture.swift:990-1002, 1092`） | 12 号；平常 white 0.65（166）；MaxLines 2 但没定高，一行变两行时上面的预览缩、读数跳（`ScrollPreviewPanel.cs:124-131, 490-492`） | FontSize 11、平常色 white 0.60（153）；外面包一层定高 = 两行字的高（11 号约 30，**待核**用 TextBlock 量），里面竖直居中 | 能 |
| S5 | 状态行的「危险」档 | 拼上过东西后第一下 Esc：状态行写「再按一次 Esc 放弃这张长图」，`HUD.danger`（系统红），播报（`ScrollCapture.swift:394, 1210`） | 状态行不变，另出一个橙色轻提示（`ScrollingCapture.cs:294`） | 状态行换成这句、红色（mac `HUD.danger` = systemRed 深色 #FF453A），不出轻提示 | 能 |
| S6 | 对不上时抖一下 | 刚变成对不上时状态行左右抖 0.35 s（[0,-6,6,-4,4,0]），减弱动态效果时不抖（`ScrollCapture.swift:1212-1218`） | 没有 | 加（Composition 的 Offset.X 关键帧，0.35 s；系统关了动画效果时不抖） | 能 |
| S7 | 高度读数下面那行 | 10 pt、HUD 第三档 white 0.40（`ScrollCapture.swift:1408-1410`） | 12 号、white 0.35（`ScrollHeightReading.cs:32-36`） | 10、white 0.40（102） | 能（「Windows 最小 12」是习惯） |
| S8 | 高度数字怎么变 | **整串淡入淡出**（`.contentTransition(.opacity)` + snap；2026-12-09 起不用 numericText，`ScrollCapture.swift:1399-1406`；规格 capture.md:63「换字淡入淡出（不用 numericText）」） | 变了的那几位上下滚（`ScrollHeightReading.cs`，照的是 mac 旧做法） | 整串交叉淡入淡出（snap 时长），删掉逐位滚动和 `ScrollPreview.Places` 那一套 | 能，代码还更少 |
| S9 | 预览的底 | HUD.chipFill white 0.08（`ScrollCapture.swift:979`） | 不透明 44,44,44（`ScrollPreviewPanel.cs:638`） | HUD 底 32 上叠 white 0.08 ≈ 50,50,50（或直接画 `Theme.Shot.ChipFill` 叠在 HudBackground 上） | 能 |
| S10 | 接缝闪光的位置 | 在预览**框**长的那头的边上（`ScrollCapture.swift:1268-1273`） | 在**图**长的那头的边上（`ScrollPreviewPanel.cs:663-671`；MAC-DIFF 第 182 行） | edge = 往下长时框底、往上长时框顶 | 能（一行） |
| S11 | 位置指示条颜色 | HUD 次要字 0.60（`ScrollCapture.swift:1101`） | white 0.65（`ScrollPreviewPanel.cs:696`） | 0.60 | 能 |
| S12 | 按钮行间距 | 钮间 2；存储和 ▾ 贴着（0）；✕ 和 ✓ 之间 4；分隔线两边各 6（9 宽的格子里线在 4，再加栈间距 2）（`ScrollCapture.swift:1056-1058`，`EditorToolbar.swift:1468-1478`） | 统一 Spacing 2（存储和 ▾ 之间也是 2）；✓ 左 Margin 4 + 2 = 6；分隔线 Margin 3 + 2 = 5（`ScrollPreviewPanel.cs:161-183, 327-334`） | 存储和 ▾ 之间 0（▾ Margin 左 −2）；✓ 的 Margin 左改 2；分隔线 Margin 4,0,4,0 | 能 |
| S13 | 按钮提示 | 「自动滚动（空格）」「标注（A）」「存储到「桌面」（⌘S）」「存储到「桌面」/ 另存为…」「取消（Esc）」「拷贝（↩）」，自动滚动那颗开关时提示不变（`ScrollCapture.swift:1014-1021`） | 「自动滚动」/「停止自动滚动」、「标注（拼完先标注再拷贝）」、「存储到「X」」、「拷贝（Enter）」（`ScrollPreviewPanel.cs:135-173, 352`） | 照 mac，键写 Windows 的（空格、A、Ctrl+S、Enter）——前提是 B6 把这几个键加上 | 能 |
| S14 | 存储 ▾ 菜单的项 | 「存储到「桌面」⌘S」「另存为… ⇧⌘S」带键位（`ScrollCapture.swift:1303-1324`） | 不带键位（`ScrollPreviewPanel.cs:148-158`） | 带 Ctrl+S / Ctrl+Shift+S（B6 之后） | 能 |
| S15 | 状态行的字 | 「在选区里滚动，或按空格自动滚动」「自动滚动中，按空格或移出选区停止」「已经最长了，按 ↩ 拷贝」「对不上了：往回滚一点，再慢慢滚」「对不上，已停止自动滚动」「已经滚到底了 / 到顶了」「自动滚动需要「辅助功能」授权，授权后点 ▶ 开始」（`ScrollCapture.swift:394-402, 465-466, 577, 595-596`） | 句句带「Enter 完成，Esc 放弃」，另有「点 ▶」「按 A 继续」（`ScrollingCapture.cs:178, 219, 231, 536, 737-740, 765`） | 照 mac 的字（「↩」写「Enter」）；B6 做完以后「点 ▶ / 按 A 继续」换成「按空格」 | 能 |
| S16 | 自动滚动钮关着时的颜色 | HUD.text 0.95（`ScrollCapture.swift:884`） | HudTextMuted 0.90（`ScrollPreviewPanel.cs:349`） | 随第 0 节 HUD 文字一起改 | 能 |

### A3 长图标注窗口（`win/Screenshot/LongAnnotateWindow.cs`，对 `mac/Screenshot/AnnotateOverlay.swift` + `EditorToolbar(mode: .longShot)`）

| # | 元素 | mac | Windows 现在 | 改成 | 做得到吗 |
|---|---|---|---|---|---|
| L1 | 存储钮和 ▾ 的宽 | 存储 30、▾ 14、▾ 的符号 9 semibold、次要色（`EditorToolbar.swift:344-348, 363-365`） | 存储 32、▾ 18、字形 10（`LongAnnotateWindow.cs:218-224`） | 30 / 14 / 9，▾ 用 HUD 次要色 | 能 |
| L2 | 存储和 ▾ 之间、✕ 和 ✓ 之间 | 0、4（`EditorToolbar.swift:306-307`） | 都是 Spacing 2（`LongAnnotateWindow.cs:184`） | 0、4 | 能 |
| L3 | 当前工具的样子 | 强调色**实心**底块（圆角 12）、符号换 onAccent，在工具之间滑（glide）（`EditorToolbar.swift:327-332`） | 品牌粉 0.25 的底、圆角 4、符号不变色（`LongAnnotateWindow.cs:1402-1406`） | 用截图遮罩已有的工具底块（`SelectionOverlayWindow.Chrome.cs:492 UpdateToolChip`）那一套 | 能（并进 B3 一起做最省） |
| L4 | 提示文案 | 存储「存储到「桌面」（⌘S）」、▾「存储到「桌面」/ 另存为…」、完成「完成：标注存回截图历史，不出图」、拷贝「拷贝（↩）」（`EditorToolbar.swift:398-410, 261-267`） | 存储「存储（Ctrl+S）」、▾「更多存储选项」（`LongAnnotateWindow.cs:218-220`） | 照 mac 的字 | 能 |
| L5 | ▾ 菜单 | 锚在存储钮**下方**（`AnnotateOverlay.swift:261-300`） | MenuFlyout Bottom（`LongAnnotateWindow.cs:1645`）——方向对；样子见 B5 | — | — |
| L6 | 缩放一档 | ×1.25 / ÷1.25 连续乘，夹在 0.1–4（`AnnotateOverlay.swift:22-23, 392-396`） | 固定档位表 0.1 / 0.25 / 0.33 / … / 4（`KittyTools.Core/ZoomSteps.cs:7`） | 乘除 1.25、夹 0.1–4（钉图的 ⌘+ / ⌘- 也是这一档，看块 4 钉图那位有没有共用 ZoomSteps） | 能 |
| L7 | Esc 上膛时 | 提示音 + 读屏播报「再按一次 Esc 放弃这些改动」，界面上不出字（`AnnotateOverlay.swift:428-432`） | 底下提示行写「再按一次 Esc 放弃这次的标注」（`LongAnnotateWindow.cs:1544`） | 字改成 mac 那句；出法随 B4（去掉提示行后：`MessageBeep` + UIA 通知） | 能 |
| L8 | 裁剪开着时 | 裁剪钮的符号变强调色，不加底（`EditorToolbar.swift:501`） | 品牌粉 0.25 的底（`LongAnnotateWindow.cs:489-492`） | 底透明、字形换 `Theme.Shot.Accent` | 能 |

---

## B. 要改结构的

| # | 元素 | mac | Windows 现在 | 改成 | 做得到吗 |
|---|---|---|---|---|---|
| B1 | **截图历史：工具栏和标题栏合成一条** | 统一工具栏（`toolbarStyle = .unified`）：标题在左、筛选分段居中（至少 280）、系统搜索框在右，都在标题栏那一条里（`ShotHistoryView.swift:42-56`，`ShotHistoryWindow.swift:462-464`；旧截图里也是这样） | 系统标题栏下面另起一行：SelectorBar 靠左、240 宽的 TextBox 靠右，`Padding(16,8,16,8)`（`ShotHistoryWindow.cs:100-123`） | `ExtendsContentIntoTitleBar = true` + `SetTitleBar(拖动区)`，标题栏高按 mac 统一工具栏（约 52，**待核**）放：图标 + 「截图历史」、居中筛选、右边搜索框（让出系统三个钮的位置），控件区用 `InputNonClientPointerSource.SetRegionRects(Passthrough)` | 能（三个钮还是系统画的，属于做不到的那一半） |
| B2 | **筛选的样子** | 系统分段控件：一条中性的槽、选中那段是凸起的块，不用强调色 | SelectorBar：文字标签 + 下面一条强调色下划线 | 做成分段控件：槽 `Kitty.Fill.Control`、选中块 `Kitty.Card`/白、圆角 6、四段等宽；可以先看 `win/Settings/SettingsUi.cs:400 Segmented` 能不能改成这个样子后共用（块 6 设置窗也要） | 能 |
| B3 | **搜索框的样子** | 系统搜索框：左边放大镜、有字时右边清除钮、圆角（`.searchable`） | 普通 TextBox，默认样式（获得焦点时 Fluent 的底部粗横线，PLAN-v7 已经说过不要） | 套 `Kitty.InputStyle`（`Styles.xaml:161`），左边放 `Glyphs.Search`；WinUI TextBox 自带的清除钮留着 | 能 |
| B4 | **网格：一个分组的 GridView + 吸顶组标题，去掉「再显示 N 张」** | LazyVStack + LazyVGrid，组标题 `pinnedViews: [.sectionHeaders]` 吸顶、标题底是 `.bar`（`ShotHistoryView.swift:148, 175`）；全部条目一次列出、按需画 | 每天一个 GridView 摞在 StackPanel 里，标题不吸顶；一次只排 120 张，底下「再显示 N 张」按钮（`ShotHistoryWindow.cs:43, 413-459`） | 一个 GridView + `CollectionViewSource(IsSourceGrouped)` + `GroupStyle`；`ItemsWrapGrid.AreStickyGroupHeadersEnabled = true`，组标题底用 `Kitty.PageBackground`；自带虚拟化，去掉分页按钮和 ponytail。附带好处：多选可以交回系统（现在为了跨组自己画） | 能。注意 GridView 的 ItemsWrapGrid 是左对齐的，mac 的 `.adaptive` 会把多出来的宽平均分到每一格、卡片在格里居中——要一样就在 SizeChanged 里按 `(宽 − 32 + 12) / (168 + 12)` 算列数、把 ItemWidth 设成均分后的宽、卡片居中（**待定**：左对齐也行就不做） |
| B5 | **截图历史：没选中时右边那栏收起** | 打开时什么都不选；没选中时右边那栏和分隔线都不画，网格占满（`ShotHistoryView.swift:32-39`；`AppDelegate+Screenshot.swift` 只在「删这一条」时预选） | 一打开、或选中的被删 / 筛掉时自动选第一张，右边 280 一直在（`ShotHistoryWindow.cs:461-466`） | 不自动选；`_picked` 空时 detailPane `Collapsed`（列宽 Auto 自己收） | 能 |
| B6 | **截图历史：「截图历史已关闭」空状态 + 「打开设置」** | 截图功能或「保留截图历史」关着时：时钟 +「截图历史已关闭」+「在 设置 › 截图 › 截图历史 里打开「保留截图历史」，截图、长截图和录屏录音就会留在这里」（最宽 360、居中）+ `brandInk` 文字按钮「打开设置」（`ShotHistoryView.swift:230-242`） | 没有这一支；MAC-DIFF 第 99 行记着「截图历史窗口没有「打开设置」」 | `EmptyState.Create` 加一个能带一个按钮的重载（HyperlinkButton，前景 `Kitty.AccentText`），点了 `ShellRuntime.Instance?.ShowSettings(welcome: false, "screenshot")`（`win/App/WindowShadowProbe.cs:24` 已经这么调过） | 能 |
| B7 | **截图历史：记住窗口位置和大小** | `setFrameAutosaveName("ShotHistory")`（`ShotHistoryWindow.swift:470-474`） | 每次 960 × 620、位置由系统定 | 关窗时把位置大小存进本机偏好（不注册默认值、不同步），打开时还原（不在屏内就居中） | 能 |
| B8 | **截图历史改标注一律走长图标注那扇** | 截图历史里双击 / 「改标注」都开标注遮罩（`EditorToolbar(mode: .longShot)`：工具 ｜ 撤销重做；裁剪、识字 ｜ 存储 ▾ ｜ 完成 ✕ ✓），没有翻译 / 长截图 / 录屏 / 钉图（capture.md:61） | 放得进屏幕的截图走截图遮罩（整套截图工具栏，翻译、长截图、录屏、钉图都在），只有放不下的才开 LongAnnotateWindow（`ScreenshotSession.cs:208-250`；MAC-DIFF 第 315 行） | `ShotHistoryWindow.Open` / `ScreenshotCard` 里的改标注都直接 `LongAnnotateWindow.Open(..., fromHistory: true)`；`StartEditing` 的截图遮罩那条路删掉（R220 刚加的「改过的不顶掉」两边都有，删一边就行） | 能。前提是 B9–B11 先把长图标注做成 mac 的样子，不然小图在一扇铺满的深色窗口里显得空 |
| B9 | **长图标注：工具栏做成截图主栏的另一种形态** | 两段 HUD 胶囊、间距 6，高 40、圆角 16、左右内缩 4（右段右边 6）；左段 10 个工具 ｜ 撤销 重做；右段 裁剪 识字 ｜ 存储 ▾ ｜（完成）✕ ✓；✓ 是 28 的强调色实心圆 + 13 bold 对勾（`EditorToolbar.swift:248-334, 150-151`） | 一整条：`HudBackground` 实色、圆角 8、Padding 6；工具 ｜ 「颜色和粗细」钮 + 裁剪 + 撤销 重做 ｜ 识字 ｜ 存储 ▾ ｜（完成）✕ +「拷贝」两个字的粉色胶囊（高 32、圆角 16）（`LongAnnotateWindow.cs:184-279`） | 直接用截图遮罩的两段胶囊（`SelectionOverlayWindow.cs:1193 Capsule`）、拷贝圆钮（`SelectionOverlayWindow.Chrome.cs:521 AccentCircleButton`）、工具底块（`UpdateToolChip`）；裁剪挪到右段第一颗；「颜色和粗细」钮去掉（见 B10）。圆角 16 跟着截图遮罩那位的结论走（Capsule 现在也是 8） | 能 |
| B10 | **长图标注：样式托盘** | 不在工具栏里：选了工具或选中了标注就出 `StyleBar`（高 34、圆角 10，色点 ｜ 三档 ｜ 选项），锚在工具栏外侧 6、x 对着当前工具那颗钮、夹在屏内 10（`AnnotateOverlay.swift:267-288`） | 工具栏里一颗「颜色和粗细」钮，点开一个竖排的 Flyout（颜色一行、字号一行、粗细一行、编号一行、选项一行）（`LongAnnotateWindow.cs:197-201, 916-1130`） | 用截图遮罩的 `BuildStyleTray`（`SelectionOverlayWindow.cs:1228`，已经是 mac 的样子），位置照 mac | 能（要把托盘从 SelectionOverlayWindow 里抽成两边都能用，或者长图标注直接复用那个类的静态部分） |
| B11 | **长图标注：图摆在中间、外面一圈双描边、工具栏贴在图下** | 图框 = 可见区 84% 宽 × 78% 高里按比例放（最大 1:1，至少 240 × 160），居中再往上挪 28；框里能滚能缩；框外一圈内 1.5 强调色 + 外 1 black 0.28；工具栏贴在框下 10、以框为中心水平居中，下面放不下放上面（`AnnotateOverlay.swift:130-135, 179-196, 290-297`） | ScrollViewer 铺满窗口（四周 24 / 底 16），图在里面靠上居中；没有描边；工具栏固定在窗口底部一行、离滚动区 12（`LongAnnotateWindow.cs:271-293`） | 按 mac 的 `imageBox` 算出框，ScrollViewer 只占这个框；框外画双描边（两层 Border）；工具栏放在一个 Canvas 层上按 `toolbarPlacement` 摆 | 能 |
| B12 | **长图标注：去掉底下的提示行** | 没有提示行（`ScrollCanvas.swift:343` 注释「这扇遮罩没有顶部提示」）；Esc 上膛、打码结果、取色、正在打码都是提示音 + 读屏播报 | 工具栏下面一行常驻提示「Enter 拷贝 · Ctrl+S 存储 · 1–0 标注 · … · Esc 关闭」，还拿来显示缩放百分比、打字时的说明、取色结果、打码结果（`LongAnnotateWindow.cs:260-268, 1283, 1412-1421` 等） | 删掉 `_hint`；原来往里写的几句改成 UIA 通知（`AutomationPeer.RaiseNotificationEvent`）+ 需要时 `MessageBeep`；缩放百分比 mac 不显示，删 | 能 |
| B13 | **长截图面板：速度换成分段控件** | 系统分段控件 small、和内容一样宽（196）、三段等宽，选中那段是中性的凸起块（`ScrollCapture.swift:1066-1073`） | 三颗分开的 ToggleButton，ColumnSpacing 2、12 号字；选中那颗是 WinUI 默认的强调色实心（`ScrollPreviewPanel.cs:207-236`） | 一条槽 `Theme.Shot.ChipFill`（white 0.08）、选中段 `Theme.Shot.SelectedFill`（mac 0.16，Windows 现在 0.18）、圆角 6、字 11、高约 20（**待核**）；样式托盘的「选项分段」已经是这个画法，可以抽出来共用 | 能 |
| B14 | **长截图面板：键** | 面板也不当 key（issue #57），长截图期间临时注册全局键：Esc、↩ / 小键盘 Enter（拷贝）、空格（开关自动滚动）、A（标注）、⌘C、⌘S、⇧⌘S（`ScrollCapture.swift` `sessionKeys`，1337 起） | 只临时注册了 Enter（`ScrollingCapture.cs:160`）和暂停后的 A（= 继续，`ScrollingCapture.cs:764`），Esc 走低级钩子；空格 / A 标注 / Ctrl+C / Ctrl+S / Ctrl+Shift+S 没有（MAC-DIFF 第 175-176 行） | 同 Enter 的做法 `RegisterHotKey` 加：空格（开关自动滚动）、A（标注）、Ctrl+C、Ctrl+S、Ctrl+Shift+S；暂停后「按 A 继续」改成按空格（和 mac 一样，A 只管标注） | 能（和 mac 一样，这几秒里空格、A 被抢走，mac 也是） |
| B15 | **存储 ▾ 的菜单样子（长截图面板、长图标注）** | 遮罩自己画的深色 HUD 菜单（`HUDMenu`），Esc、点外面先收它 | 系统 MenuFlyout（浅色 / 深色跟系统），面板里 Placement Top、长图标注 Bottom | 做一个 HUD 皮肤的 Flyout（深色、圆角 10、行高同 mac HUDMenu，**待核**数值），长截图面板那个要 `ShouldConstrainToRootBounds = false`（面板只有 216 宽）。截图遮罩的 ▾（`SelectionOverlayWindow.cs:1178`）也是 MenuFlyout，三处一起改，跟截图遮罩那位对一下 | 能（不是系统右键菜单，是我们自己弹的菜单，不属于 MAC-DIFF 允许的那条） |

---

## C. 做不到的（留着，写进 MAC-DIFF「长期例外」）

| # | 元素 | mac | Windows | 为什么做不到 |
|---|---|---|---|---|
| C1 | 长截图面板的圆角 16 | panel 16 | DWM 圆角 8（`win/Shell/HudFrame.cs:34-35`） | DWM 只给 8（ROUND）和 4（ROUNDSMALL）；要 16 得用透明窗口自己画，透明的 WinUI 窗在用户机器上是白的（MAC-DIFF 状态屏一节实测过）；`SetWindowRgn` 没有抗锯齿 |
| C2 | 长截图面板的毛玻璃和两圈描边 | `.hudWindow` behindWindow 模糊 + 内 0.5 white 0.14 / 外 0.5 black 0.5 | 实色 32 + DWM 的边 | 模糊要系统背景材质：设置窗的 Mica 在 Release AOT 下抛过（R31），HUD 窗口上的亚克力 **待核**（能稳就换 `DesktopAcrylicBackdrop` 深色，不能稳就留实色）；两圈描边由 DWM 画，只能用 `DWMWA_BORDER_COLOR` 设成一种颜色（可以设成 white 0.14 近似） |
| C3 | 高度数字的圆体 | SF Pro Rounded 22 semibold | Segoe UI 22 SemiBold | 字体：Windows 没有 SF 圆体（MAC-DIFF 第 180 行这半条留着） |
| C4 | 截图历史窗口的标题栏三个钮、确认框 | 系统的红绿灯、`confirmationDialog` | 系统的三个钮、ContentDialog | 系统画的 |
| C5 | 右键菜单的外形 | 系统 NSMenu | MenuFlyout | 系统 / WinUI 画的（项和顺序照 mac，见 H24） |
| C6 | 「在访达中显示」⇧⌘R、「⌫」 | 访达、⌘ | 资源管理器、Ctrl+Shift+R、Delete | 系统名字和键名 |
| C7 | 录制条目的「转文字」 | 插件「转文字」 | 没有 | 拍板 W1 这期不跟（Windows 本机识别还是实验版） |
| C8 | 「修剪…」 | 应用内修剪窗口（0.11.0） | 现在没有 | 不是做不到：块 5 做修剪窗口后在 H17 的位置加 |

---

## D. MAC-DIFF.md 里属于这一片的条目（`kitty-win-v38-shot/windows/MAC-DIFF.md`）

| 行 | 条目 | 结论 |
|---|---|---|
| 99 | 截图历史窗口没有「打开设置」 | **改成 mac**：见 B6，删掉这一条 |
| 148 | 截图历史改标注的「完成」排进 PLAN-v29 S8 | 已经做了（`LongAnnotateWindow.cs:230-235`），这条挪出「还没对齐」 |
| 174 | 长图标注是铺满工作区的深色窗口（透明那层在用户机器上发白） | **改成 mac**：理由只说明了「不能用透明窗」，没说明做不到 mac 的样子。打开时先把那块屏拍一张（截图遮罩本来就这么做冻结帧），盖住**整块屏**（不是工作区）、底下画这张图再压 black 0.68（mac `HUD.scrim`），效果和 mac 的半透明遮罩一样，不用透明窗口 |
| 175-176 | 长截图面板不拿键盘，没有空格 / A / ⌘S | **改成 mac**：mac 的面板现在也不拿键盘（issue #57），靠的是长截图期间临时注册的全局键；Windows 的 Enter 已经是这么做的，照样加上（B14） |
| 177-178 | 长截图时和选区相交的钉图藏起来（mac 淡到 0.3、不接鼠标） | **留着**：点穿要分层窗口，分层窗口设了「不进截图」在用户机器上整个看不见（2026-10-29 实测），不设又会被拍进长图——是做不到，原因成立 |
| 179 | 长图标注识字后窗口留着；超高的长图分段认 | 前半句**删掉**：mac 的标注遮罩识字后也是留着（`AnnotateOverlay.swift:406`），不是差异。后半句（引擎有最大边长，按空白行切段）是实现细节，留着、写明是 Windows 识字引擎的上限 |
| 180 | 高度数字 Segoe 半粗（没有圆体） | **留着**（C3） |
| 180-181 | 位数变多时整行宽度直接变、不跟动画 | **删掉**：mac 已经改成整串淡入淡出（S8），照做以后这条不存在 |
| 181 | 下面那行 12 号、white 0.35（mac 10、0.40） | **改成 mac**（S7）：「Windows 最小的说明字是 12」是习惯，不是做不到 |
| 182 | 接缝闪在图的边上（mac 在框的边上） | **改成 mac**（S10），一行 |
| 182 | 纸带被下一拍打断时接着当前位移滑（mac 从新位移重来、会跳一下） | **待用户定**：照搬就是照搬 mac 的一个跳；建议留着、反过来让 mac 跟（Windows 这样更顺），写进「Windows 先做了的」 |
| 253 | 长截图 Shift+S 往上滚（Windows 先做了） | 留着（Windows 先做，不是差异） |
| 301-306 | 长截图只往一个方向接、30000 行截断、手动滚只取本轮方向、认「开始滚了」的方式、32 位行哈希 | 不是样式布局，不在这次对齐范围。注意这几条写的不是「做不到」而是「没做」（mac 的双向接、relocate、回弹修复 Windows 也做得到），新规矩下要么另立项跟，要么在方案里写清为什么先不跟 |
| 315 | 「完成」在截图遮罩和长图标注两处都有（Windows 从历史开普通截图走截图遮罩） | **改成 mac**（B8）：历史改标注一律走长图标注，截图遮罩那颗「完成」随之删掉 |
| 391 | 压缩出来的录屏照样有「压缩」（同 Windows 截图历史） | 截图历史那半**改成 mac**（H18）；「全部存储」那半属于晾衣绳，不归这一片 |

---

## E. 工作区里已经改对了的（不用再动，核过）

`ShotHistoryWindow.cs` 没提交的改动（PLAN-v42 样式对齐）里，卡片这几样已经和 mac 一样：圆角 10（`CardRadius`）、缩略图 Uniform 四边让 2、内圆角 8；没图时符号 22 secondary；角标胶囊（black 0.55、10 号半粗、左右 6 上下 2、离角 6）；选中只有 2 宽强调色描边、去掉了选中底；卡片下面 6 一行时间（11 号 secondary、短时间）。

待核一处：缩略图外面那层 `Border { CornerRadius = 8 }` 在 WinUI 3 里**不一定裁得住** Image 的角（Border 的圆角只裁背景和边框，子元素要裁得靠 Grid/Border 的 `CornerRadius` 在新版本里的裁剪行为，或者给 Image 套 `RectangleGeometry` Clip / 用 `ImageBrush` 当 Border 的 Background）——出一张 `--ui-snapshots` 放大看四角。

还有这些本来就对得上，不用改：窗口 960 × 620、卡片 168 × 112、右栏 280 宽 / 内边距 16 / 竖间距 10、大预览高 180、底栏发丝线和左右 16、「清空截图历史？」那句确认、长截图面板 216 宽 / 内边距 10 / 预览圆角 6 / 渐隐 18 / 纸带 0.2 s easeOut / 接缝 0.25→0、0.4 s、24 高 / 指示条 3 宽圆角 1.5 离右 6 / 按钮顺序 ▶ 标注 ｜ 存储 ▾ ｜ ✕ ✓ / ✓ 28 圆 13 号对勾 / 自动滚动开着时粉色 / 对不上橙色 #FF9F0A；长图标注工具顺序（共用 AnnotationKinds）、分隔线两边各 6、「完成」只在从历史打开时有、画过标注 Esc 要按两下。
