# 截图框选遮罩 / 两段式工具栏 / 样式托盘 / 放大镜 / 译文卡片：mac ↔ Windows 差异清单

只读审查，2026-12-11。只列真的不一样的；对得上的（两段间距 6、栏高 40、钮 32×32、工具顺序、托盘高 34 / 圆角 10 / 内边距 6、
色点 26 格 + 14 点 + 2 粉环、选项分段轨道 h26 r6 + 选项 h22 r4、放大镜 15×9 / 圆角 10 / 白环 2 / 网格 0.14 / 十字带 0.18、
尺寸胶囊高 26 r6、摆放纯函数 SelectionChrome 的 Toolbar / SizeCapsule / TranslationCard、拷贝钮和 ✕ 的间距、选区外 8 / 10 这些距离）没列。

路径缩写：
- M = `/Users/yy/Desktop/yy/Codes/Tauri/kitty-tools-v0110/macos/KittyTools/`
- W = `/Users/yy/Desktop/yy/Codes/Tauri/kitty-win-v38-shot/windows/KittyTools/`
- 规格 = `/Users/yy/Desktop/yy/Codes/Tauri/kitty-tools-v0110/.claude/skills/mac-whisker/capture.md`（行号）
- SOW = `W Screenshot/SelectionOverlayWindow.cs`；`.Chrome` `.Style` `.ShotKeys` `.TC`(TranslationCard) 同目录分部

颜色写法：#AARRGGBB。mac 的点 = DIP 1:1。

---

## A. 改起来简单的数值（尺寸、间距、圆角、字号、颜色、顺序）

### A0 公共常量（`W Shell/Theme.cs` 的 `Theme.Shot`）

1. **截图强调色**：mac `Style.Shot.accent` = 当前强调色的**深色值**，固定不随深浅色（M Shell/Style.swift:607，填充上的符号 `onAccent` :609）。
   W `Theme.Shot.Accent = BrandPink` 写死（Theme.cs:28），遮罩全用它（SOW:29）；但当前工具底块用的是 `Theme.AccentColor`（SOW:1017，跟着 App 深浅色取值）——两种粉混着用。
   → 改成属性：`AccentPalette.Value(palette, dark: true)`（跟随系统时取系统强调色），`OnAccent` 同理；遮罩、工具栏、托盘、尺寸胶囊、卡片一律取它。做得到。
2. **HUD 文字三档**：mac 0.95 / 0.60 / 0.40（Style.swift:641-643）。W `HudText` 1.0（Theme.cs:33）、`HudTextMuted` 0.90（:34，被当成图标色和次要字色到处用）、`HudTextFaint` 0.35（:35）。
   → `HudText` = #F2FFFFFF；新增 `HudSecondary` #99FFFFFF、`HudTertiary` #66FFFFFF。图标一律 HudText；下面各条里写「次要色」的换 HudSecondary。
3. **分隔线**：mac white 0.14（Style.swift:649）。W `ToolbarSeparator` #3CFFFFFF = 0.235（Theme.cs:39）→ #24FFFFFF。
4. **分段选中底**：mac `selectedFill` 0.16（Style.swift:653）。W `SelectedFill` #2E = 0.18（Theme.cs:55，注释也写错成 0.18）→ #29FFFFFF。
5. **图层画的 HUD 底**（尺寸胶囊、顶部提示、放大镜信息卡）：mac `HUD.fill` = white 0.11 @0.82 → #D11C1C1C（Style.swift:629，applySkin :690）。
   W `LabelBackground` #E1141414（Theme.cs:36）、`HudBackground` #FF202020（:31）→ 都换 #D11C1C1C。
6. **外圈描边**：mac 所有 HUD 件都是内 0.5 white 0.14 + **外 0.5 black 0.5**（圆角 +0.5，Style.swift:634-637、:700-715；HUDBar EditorToolbar.swift:141-146）。
   W 只有内圈（SOW:1208-1209 工具栏、:1236-1237 托盘、.Chrome:142-143 尺寸胶囊、.TC:142-143 卡片、SOW:2161 信息卡）。
   → XAML 件外面再套一层 Border（CornerRadius = r + 0.5、BorderThickness 0.5、#80000000）；Win2D 件多画一圈。做得到。

### A1 遮罩画面（`SOW.Draw` / `DrawSelection` / `DrawHint`）

7. **压暗**：mac 没有洞时 0.18、有洞（悬停窗口 / 选区）0.45，切换 0.12 s（SelectionView.swift:270-272，Drawing.swift:287-301）。
   W 一律 `Dim` #73000000 = 0.45（Theme.cs:29，SOW:1780 无洞分支也是它）→ 无洞 #2E000000、有洞 #73000000（过渡见 B11）。
8. **悬停窗口 / 元素的框**：mac 粉填充 0.12 + 2 pt 粉描边，框比洞内缩 1、圆角 = 窗口真实圆角（开「窗口截图带阴影」时）否则「截图圆角」，洞本身也按这个圆角挖（Drawing.swift:239-251、:468；SelectionView.swift:353-355；规格:8）。
   W 白色 1.5 直角描边、洞是直角（SOW:1762-1765，`Theme.Shot.Outline` 白）。
   → `FillRoundedRectangle(洞内缩 1, r−1, accent@#1F)` + `DrawRoundedRectangle(同一框, accent, 2)`；洞外压暗按同一圆角挖（选区分支已有挖圆角的写法 SOW:1766-1774）。保持原色开关开着时只描不填。
9. **选区边框**：mac 双描边，内 1.5 pt 粉画在洞外（中线 = 选区外扩 0.75）+ 外 1 pt black 0.28（中线外扩 2）；圆角时半径 + 外扩量同心；贴着屏幕边的边画进屏里（Drawing.swift:134-141，SelectionView.swift:343-348）。
   W 单条 2 DIP 粉、骑在边线上（SOW:1993-2002）。
   → `DrawRect(选区外扩 0.75, accent, 1.5)` + `DrawRect(选区外扩 2, #47000000, 1)`，矩形先和「屏幕内缩半个线宽」求交。
10. **选区手柄**：mac 角 = 10 pt 白圆 + 1.5 粉环；边中点 = 16×5 白胶囊（r 2.5）+ 1.5 粉环（左右边竖着）；手柄带阴影 black 0.3 / 模糊 3 / 下 0.5；短边 < 40 不画边中点；贴屏幕边的往里挪到整个露出来；圆角选区的角手柄落在圆弧正中（Drawing.swift:305-345、:638-652；SelectionView.swift:356-366；规格:10）。
    W 八个 8×8 白方块 + 1 粉框，不藏、不挪（SOW:2003-2013）→ 照 mac 改形状、尺寸、隐藏和夹边规则（阴影见 B2）。
11. **十字准线**：mac 白 0.6 + 黑 0.25（SelectionView.swift:379-385）。W 0.85 / 0.45（.Chrome:677-678）→ #99FFFFFF / #40000000。
12. **顶部提示胶囊的数值**：mac 13 pt 系统字、内边距 14×7、圆角 = 一行高 / 2（胶囊）、HUD 底 + 内外描边 + 阴影、字 0.95、「 · 」0.40、**上沿离屏顶 64**、宽度按字量、最宽 = 可见宽度 − 64（SelectionView.swift:204、:919-990、:482；Drawing.swift:170-175；规格:8）。
    W Segoe UI 11（SOW:72）、内边距 10×5、圆角 6、离屏顶 14、**固定宽** min(屏宽 − 32, 640)、底 #E1141414、字白 1.0、点和字同色（SOW:2042-2053）。
    → 字号 13（PLAN-v7 §2.1 字号表写 13→14，按 1:1 是 13，二选一待定）、内边距 14/7、宽 = 量出的字宽 + 28、圆角 h/2、y = 64、颜色同 A2/A5。尺寸胶囊让位的提示框（.Chrome:362-363 写死 y 10、高 34、宽 640）跟着改。
13. **顶部提示的文字**（mac SelectionView.swift:412-441）：
    - 截图：mac「拖动框选 · 单击选中窗口 · … · 双击直接拷贝 · D 上次区域 · Esc 取消」；W「拖动框选（按住空格平移） · 单击窗口截整窗 · …」（SOW:2040）。
    - 录屏：mac 多「单击桌面录整屏 · 双击直接开始」、叫「单击选中窗口区域」；W「单击窗口录这个窗口」，少那两段（SOW:2035）。
    - 盖回翻译：mac「单击翻译 / 单击翻译窗口」；W「单击翻这一块 / 单击翻整扇窗口」（SOW:2032）。
    → 照 mac 的段落和措辞（英文表同步）。有选区后的那句见 B5。

### A2 工具栏（`SOW.BuildToolbar` :992-1176、`ToolbarButton` :1541-1585、`Capsule` :1193、`Separator` :1213）

14. **胶囊圆角**：mac panel 16（EditorToolbar.swift:238-239）。W 8（SOW:1196）。PLAN-v7 的「16→8」是 DWM 窗口才有的限制，遮罩里的 XAML Border 画得出 16 → 16。
15. **胶囊底**：mac 是平的 HUD 材质，没有上下渐变（EditorToolbar.swift:120-140）。W 上 #F2262626 → 下 #EB181818 的渐变（SOW:1198-1207）→ 先改成平的 #D11C1C1C（真材质见 B1）。
16. **按钮悬停底**：mac white 0.10、圆角 12（和栏同心）、0.10 s 淡入（EditorToolbar.swift:1519-1524、:1556-1566）。
    W 圆角 4（SOW:1566；录制条开关 :2883、托盘字钮 .Style:40/72/106、尺寸胶囊 .Chrome:120/160/183 同样），悬停 / 按下底色没覆盖、用的是 WinUI 默认主题资源，遮罩根没设 `RequestedTheme`——App 是浅色主题时是浅灰底压在深色栏上（待核，看一张浅色主题的截图就知道）。
    → 栏钮 CornerRadius 12；`Resources["ButtonBackgroundPointerOver"]` = #1AFFFFFF、`ButtonBackgroundPressed` = #1AFFFFFF（mac 按下不换色、靠缩放，见 B9）、`ButtonBackgroundDisabled` = 透明；遮罩根 `RequestedTheme = Dark`（HUD 永远深色，同 mac `appearance = darkAqua`）。托盘里的字钮、色点、尺寸胶囊数字钮同样覆盖，圆角按 mac（字钮 4）。
17. **禁用**：mac 整颗 alpha 0.35（EditorToolbar.swift:1532-1536）。W 撤销 / 重做只设 `IsEnabled`（SOW:1690-1697），FontIcon 的前景是写死的，模板的禁用前景盖不上——**很可能看起来没变灰**（待核）→ `Opacity = IsEnabled ? 1 : 0.35`。
18. **图标色**：mac HUD.text 0.95（EditorToolbar.swift:1461、:502）。W HudTextMuted 0.90（SOW:1551、:1680、:2893）→ HudText。字号 16（mac 15）保持，Fluent 字形同号显小，待截图核。
19. **分隔线**：mac 占 9 宽（1 × 18 线、两边各 4）（EditorToolbar.swift:1468-1479）。W 两边 margin 2、共 5 宽（SOW:1219）→ Margin 4,0,4,0；颜色见 A0-3。
20. **当前工具底块**：mac 32×32、圆角 12（Style.swift:611、EditorToolbar.swift:326-331）。W 圆角 4、`Theme.AccentColor`（SOW:1012-1022）→ 圆角 12、截图强调色。
21. **存储 + ▾**：mac 存储 30×32、▾ 14×32、两者之间 0、▾ 9 pt semibold 次要色（EditorToolbar.swift:306、:346-347、:363-366）。
    W 存储 32、▾ 18、间距 2、▾ 字号 10、HudTextMuted（SOW:1076-1089）→ 30 / 14 / 间距 0（两颗放进 Spacing 0 的小 StackPanel）/ 9 / 次要色。
22. **拷贝 ✓**：mac 符号 13 pt bold、`onAccent`（EditorToolbar.swift:356-362）。W FontSize 14、白色写死（SOW:1107）→ 色用 OnAccent（黄、橙、绿、浅石墨强调色上是 black 0.85）、13；Fluent 的 E73E 偏细，换粗一点的勾待核。
23. **把手**：mac 10 宽，两列三行 2 pt 圆点、圆心距 4、white 0.40（EditorToolbar.swift:855-878）。
    W 12 宽，Fluent `Gripper` 字形 12 号、HudTextMuted（.Chrome:688-711）→ 10×32 的格子里画 6 个 2×2 Ellipse（x 2/6，y 11/15/19），#66FFFFFF。做得到（光标见 C3）。
24. **等新快捷键的钮**：mac 钮里一块强调色 @0.55、圆角 12（EditorToolbar.swift:416-450）。W 整块实心强调色、圆角 4（.ShotKeys:66）→ @0.55、圆角 12（呼吸见 B12）。
25. **长出来的位移**：mac rise 8（EditorToolbar.swift:24-28）。W 6（.Chrome:484、:582、:795）→ 8（缩放见 B10）。

### A3 样式托盘（`SOW.BuildStyleTray` :1228、`RebuildTray` :1258、`UpdateStyleTray` :1437、`.Style`）

26. **横向夹边**：mac 屏内 10（SelectionView+Toolbar.swift:139）。W 4（SOW:1506）→ 10。
27. **栏进了选区时托盘夹在选区里、离四边 8**（Toolbar.swift:140-152）。W 没跟（`W KittyTools.Core/SelectionChrome.cs:93` 的 ponytail、MAC-DIFF:311）→ `TrayLane` 栏在选区里时返回 (sel.X+8, sel.Right−8)，放不下再退回屏内。纯函数，单测跟一条。
28. **色点描边**：mac 0.5 pt `swatchStroke` white 0.35（EditorToolbar.swift:1241-1244、Style.swift:655）。W 1 DIP HudStroke 0.14（SOW:1378-1379）→ 0.5、#59FFFFFF。
29. **选中放大 1.1**：mac 放大的是整块（点 + 环）（EditorToolbar.swift:1262-1267）。W 只放大点、环不动（SOW:1418-1435）→ 缩放挂在 26×26 的 Grid 上。
30. **选项分段**：未选中字色 mac 次要色 0.60（EditorToolbar.swift:1130-1138），W HudTextMuted 0.90（SOW:1477）→ HudSecondary；选中底见 A0-4。
31. **吸管**：mac 26×26、12 pt、圆角 4（EditorToolbar.swift:995-1006）。W 24×22、13 号（.Style:62-74）→ 26×26 / 12。
32. **文字的字号**：mac「A− 20 A+」三颗在**同一条轨道**里（chipFill 0.08、高 26、圆角 6、内缩 2；钮高 22、圆角 4、最小宽 26、12 pt medium 等宽数字、钮本身透明）（EditorToolbar.swift:1008-1020、:1087-1118）。
    W 三颗分开：A− / A+ 透明、最小宽 22，数字钮自己带 ChipFill、最小宽 30（.Style:83-124）→ 包进同一个轨道 Border（Padding 2、r 6、#14FFFFFF），三颗透明、MinWidth 26。
33. **序号编号**：mac「− n +」同样在轨道里，n 宽 26（EditorToolbar.swift:1021-1037）。W 没轨道、n 最小宽 18（.Style:127-147）→ 同上。
34. **打码「自动」**：mac 轨道（h26 r6）里一颗透明字钮（EditorToolbar.swift:1072-1081）。W 单颗 h22 r4 自带 ChipFill（SOW:1334-1352）→ 套轨道。
35. **字号档位菜单的字**：mac「12 pt」并打勾（EditorToolbar.swift:1209-1214）。W「12」（.Style:111-121）→ 加「 pt」（菜单本身见 B4）。

### A4 尺寸胶囊（`.Chrome:73-147`）

36. **底**：HUD 底 #D11C1C1C + 内外描边 + 阴影（SizeField.swift:70、:192-199）。W #E1141414、只有内圈、无阴影（.Chrome:136-147）→ A0-5、A0-6、B2。
37. **数字色**：mac 0.95（SizeField.swift:68）。W 1.0（.Chrome:64）→ HudText。左右内边距 mac 8、件间 2（SizeField.swift:174-186）；W 左 4+3、右 3、数字和 × 之间 3+2（.Chrome:93-145）→ 照 mac 量，待截图核。
38. **比例钮**：mac 高 18、离高度数字 6、左右内边距 5、离胶囊右边 4、圆角 4、11 pt medium「自由 ▾」；没锁时 chipFill 0.08、锁住时强调色 @0.9 + onAccent 字（SizeField.swift:116-121、:185-192）。
    W 高 20、margin 4、内边距 6、12 号字 + 8 号 Fluent 下箭头（HudTextMuted）、没锁时透明、锁住时实心强调色但字仍是白（.Chrome:103-125、:350）→ 照 mac。
39. **就地输入框**：mac 没有底色、宽 = max(字宽, 「00000」+4) + 6（约 46）（SizeField.swift:170-183、:280 NumberField `drawsBackground = false`）。W 白 0.10 底、固定 54（.Chrome:175、:191-196）→ 去底、按字量宽。焦点外发光见 B14。

### A5 放大镜（`SOW.DrawMagnifier` :2074-2174）

40. **信息卡**：mac HUD 底 #D11C1C1C + 内 0.5 / 外 0.5 描边 + 浮动阴影（SelectionView.swift:557-563）。W 实心 #FF202020 + 1 DIP 描边 + 下移 2 的一块 0.27 黑（SOW:2158-2161）→ A0-5 / A0-6 + B2。
41. **卡上的零件**：色块描边 mac 0.35（SelectionView.swift:567），W 0.25（SOW:2165）→ #59FFFFFF；「C」键帽底 mac chipFill 0.08（:571），W 0.157（SOW:2173）→ #14FFFFFF；
    坐标字色 mac 次要色 0.60、10 pt 等宽数字的系统字（Drawing.swift:560-574），W Consolas 10、HudTextMuted（SOW:2061、:2168）→ Segoe UI Variable 10（数字本来等宽）、HudSecondary；
    HEX 字体 W Consolas（SOW:2056-2059）→ "Cascadia Mono, Consolas"（和尺寸胶囊、PLAN-v7「代码」那一档一致）。
42. **坐标是哪块屏的**：mac 这块屏里的像素坐标（Drawing.swift:532-557）。W 全局物理像素（SOW:2167，MAC-DIFF:113）→ 改成 `(int)_cursor.X, (int)_cursor.Y`。
43. **出不出**：mac 只在待选、框选、拖手柄、吸管取色时出，平移选区、画 / 拖标注、拖工具栏、调整阶段闲着、指针在栏上时都不出（Drawing.swift:625-636）。
    W 拿着键盘、光标在这块屏上就画（SOW:1806-1820），压在工具栏底下也画 → 照 mac 的条件（MAC-DIFF:114 这半条删）。
44. **吸管取色时不管设置**：mac 放大镜和信息卡都出（Drawing.swift:625、SelectionView.swift:498）。W 设置成「不显示」就不画、成「只显示放大镜」就没有卡（SOW:1812、:2083）→ `_picking` 时强制按 full 画。

### A6 译文卡片（`.TC`）

45. **标题色**：mac 次要色 0.60（TranslationCard.swift:90-92）。W 0.90（.TC:66）→ HudSecondary。
46. **每段原文色**：mac 次要色 0.60（:59-61）。W `HudTextFaint` 0.35（.TC:103）→ HudSecondary。
47. **三颗钮**：mac 24×24、悬停底圆角 12（就是圆）、图标 12 pt 0.95（:97-121 + BarButton :1522）。W 走 `ToolbarButton`、圆角 4、HudTextMuted（.TC:271-281）→ 圆角 12、HudText。
48. **「看原文」开着**：mac 图标换实心眼睛 `eye.fill`、染强调色，**不加底**（:155-163）。W 染强调色 + 加 SelectedFill 底（.TC:226-231）→ 去掉底；Fluent 有没有实心眼睛的字形待核（没有就只换色）。
49. **长出来**：mac `PopView.grow`，rise 8（EditorToolbar.swift:24-28）。W rise 6（.TC:163）→ 8（缩放见 B10）。底 / 描边 / 阴影见 B1、A0-6、B2（W .TC:141-143 现在是实心 #EB181818）。

---

## B. 要改结构的

- **B1 HUD 材质**：mac 工具栏两段、托盘、HUD 菜单、译文卡片、录制条是 `NSVisualEffectView(.hudWindow, vibrantDark, withinWindow)`——模糊冻结帧的深色玻璃（EditorToolbar.swift:120-140）。W 是实心 / 渐变（SOW:1198-1207、:1235，.TC:141）。
  → 试 WinUI 3 的 in-app `AcrylicBrush`（TintColor #1C1C1C、TintOpacity ≈ 0.82、FallbackColor #FF1C1C1C），看它能不能取到下面 Win2D CanvasControl 的冻结帧；取不到就走 PLAN-v7 §3.6 的「工具栏底下垫一块 Win2D 高斯模糊的冻结帧」。待实机核。系统「透明效果」关着时用实心 #F71C1C1C（mac reduceTransparency 0.97，Style.swift:629）。
- **B2 阴影**：mac 遮罩里所有浮动控件 black 0.35 / 模糊 18 / 下 6（Style.swift:664-671）；手柄 0.3 / 3 / 0.5；放大镜 0.45 / 12 / 2（SelectionView.swift:517-524）。W 工具栏、托盘、尺寸胶囊、卡片、提示、手柄都没有阴影，放大镜是三层半透明圆角矩形（SOW:2094-2100）。
  → XAML 件：Composition `DropShadow`（`ElementCompositionPreview` 挂 SpriteVisual，圆角形状做 Mask）或 ThemeShadow + Receivers，待核哪种在透明遮罩窗上稳；Win2D 件：形状尺寸固定，`ShadowEffect` 预渲染一次进 CanvasRenderTarget、每帧贴图，不占每帧开销。
- **B3 HUD 菜单**：存储 ▾（SOW:1178-1191）、比例（.Chrome:296-320）、字号（.Style:111-121）现在是系统 `MenuFlyout`（跟 App 主题，浅色时是白菜单）。
  mac 是遮罩里自画的 `HUDMenu`：圆角 10、行高 28、内缩 4、最窄 130、标题 13 pt 0.95、勾 12 pt semibold 强调色占 14 宽、键帽 chipFill r4 键帽字次要色、悬停底 r6 0.10、锚点下方 6（放不下翻上方）、snap 从锚点放大 0.94（EditorToolbar.swift:1287-1440）。
  → 在 `_root` 里画一块 HUD 菜单（同一套底、描边、阴影），Esc / 点外面先收它。工具栏钮上右键「改快捷键…」照旧系统菜单（C5）。
- **B4 顶部提示的行为**：mac 只在**待选**（还没选区）时出，浮上 8 + 淡入、3 s 后淡出；有选区后只有临时那句（flash 1.5 s）；放不下时在「 · 」之间折行、各行排匀居中（Drawing.swift:38-79、:167-176；SelectionView.swift:445-475 `hintRows`）。
  W 一直挂着，有选区后换成「Enter 拷贝 · Ctrl+S 存储 · 1–0 标注 …」（SOW:1797-1802、:2036-2039），按词折行（SOW:2044-2047）→ 去掉有选区那句、加 3 s 计时和进出动画、把 `hintRows` 移进 Core（纯函数 + 单测）按段折行。
- **B5 悬停洞磁吸变形**：mac 窗口之间、桌面 ↔ 窗口、量到圆角时用 glide 弹簧变形，单击选中 pop 补齐（Drawing.swift:252-286）。W 直接跳（SOW:1749）→ Rendering 循环里按弹簧插值矩形 + 圆角。
- **B6 手柄的悬停和出场**：mac 指着的边加一条 2.5 pt 粉线（圆角时让出圆弧）、对应手柄 pop 到 1.3；进入调整时 8 个手柄从左上顺时针依次 pop（错开 15 ms）（Drawing.swift:319-383、:684-716）。W 都没有。
- **B7 当前工具底块的出现 / 收起**：mac 从无到有 scale 0.6→1 + 淡入，收起缩到 0.6 + 0.12 s 淡出（EditorToolbar.swift:509-575）。W 只淡入 / 淡出（.Chrome:500-513）。
- **B8 按下缩放**：mac 钮按下缩到 0.90、0.12 s easeOut（EditorToolbar.swift:1546-1580）。W 没有 → Composition Scale（CenterPoint 取中心）。
- **B9 「从小放大」整组（待用户拍板）**：mac 工具栏 / 译文卡片从锚点 scale 0.94 长出、托盘 0.9（EditorToolbar.swift:24-28、:1141-1145），放大镜 0.7→1 pop、翻边 glide 滑过去（Drawing.swift:578-621），加上 B6 / B7 / B3。
  W 的 `Shell/Motion.cs` 文件头写明「Windows 版全 App 不做从小放到大（0.1.0 用户定）」——和这次「一律照 mac」冲突，要用户说一句；照 mac 的话放大镜也得改成有状态的动画（现在是每帧现画，SOW:2074）。
- **B10 压暗的进场和过渡**：mac 进场 0.15 s 淡入、0.18↔0.45 切换 0.12 s（Drawing.swift:23-35、:298-301）。W 一出来就是终值。
- **B11 等新快捷键的呼吸**：mac 0.55 ↔ 0.22、0.7 s 往返（EditorToolbar.swift:436-449）。W 静止实心。Composition 透明度动画即可。
- **B12 截图工具栏多一颗「裁剪」**：mac 截图框选的栏**没有裁剪**（调选区就是裁剪），只有标注遮罩（长截图、从截图历史改标注）才有（EditorToolbar.swift:282-288）。
  W 一直在左段撤销前面（SOW:1028-1031）→ 只在 `IsEditingHistory` 时出（W 从历史打开走的是截图遮罩，相当于 mac 的标注遮罩）。会少掉 Windows 现有的入口和 X 键，**待用户拍板**。
- **B13 尺寸输入框的外发光**：mac 1 pt 强调色 0.75 环 + 强调色 0.22、模糊 3 的光（SizeField.swift:91-100）。W 只有 1 DIP 边（.Chrome:198-199）→ 外面再垫一圈低透明度的边或 DropShadow 近似，待截图核。
- **B14 录制条（顺带看到的）**：mac 最前面是「GIF」开关 + 分隔线（issue #73，EditorToolbar.swift:580-609），W 没有（SOW:2860-2919）——是功能缺口不是样式，待核 Windows 有没有排；它的钮同 A2-16/18（圆角 4、HudTextMuted）一起改。

---

## C. 做不到的（留着）

- **C1 SF Symbols → Segoe Fluent Icons**：分层上色（`.hierarchical`）没有对应；直线用横线转 −45°、序号写「①」、文字用「A」（mac `t.square`）、聚光灯用太阳（mac `circle.square.fill`，有没有更贴的字形待核）。
- **C2 字体**：SF Mono → Cascadia Mono，SF Pro Rounded（键帽、文字标注）→ Segoe UI Variable，没有圆体。
- **C3 拖工具栏的光标**：mac 张开的手 / 握拳，Windows 没有这两个系统光标，留四向箭头（自带 .cur 资源能做，要不要做待定）。
- **C4 HUD 材质的 vibrancy**（字和图标跟背景混色）：Acrylic 只有模糊和着色，没有这一层。
- **C5 工具栏钮上右键「改「…」的快捷键…」**：系统右键菜单，按约定可留。
- **C6 吸附时的触控板轻震**（mac `NSAlignmentFeedbackFilter`，规格:9）：不是样式；Windows 没有给精确式触控板发触感的接口。
- **C7 ⌃ 暂停吸附**：⌘ 和 ⌃ 在 Windows 都落到 Ctrl，Ctrl 已给了十字准线。
- **C8 macOS 26 液态玻璃分支**：不适用。

---

## D. MAC-DIFF.md 里属于这一片的条目（`/Users/yy/Desktop/yy/Codes/Tauri/kitty-win-v38-shot/windows/MAC-DIFF.md`）

| 行 | 条目 | 结论 |
|---|---|---|
| 80 | 截图圆角：Windows 默认直角、和 mac 默认不一样、不进同步 | **改写**：mac 2026-11-27 产品体检 A6 也改成默认 0（规格:8），「两边默认不一样」已过时；悬停框也要按圆角画（A8）。同步那半句不在本片，另核。 |
| 81 | 窗口截图带阴影：画了标注照旧按矩形裁 | 出图逻辑，不在本片，不评。 |
| 109 | 截图翻译盖回：识字切段、字体 Segoe UI / Cascadia Mono | **留**：识字引擎不同、SF 字体没有。 |
| 111 | 框选时识别元素用 UIA | **留**（平台接口）；粉框的样子跟 A8 一起改。 |
| 112 | 保持屏幕原色：「Windows 的悬停窗口本来只描边」 | **改成 mac**：平时粉填充 0.12 + 2 pt 粉框，开关开着才只描边（A8）。这条删掉。 |
| 113-114 | 放大镜：三层叠阴影 / 全局坐标 / 出现条件照 Windows 原来的 | **全改**：阴影预渲染 ShadowEffect（B2）；坐标改本屏（A42，「不重号」不是做不到）；出现条件照 mac（A43）。整条删。 |
| 115 | 吸附：⌃ 暂停吸附不跟 | **留**（C7）。 |
| 117 | 截图时的键：比 mac 多裁剪 X 等 | 键位不在本片；但对应「截图栏多一颗裁剪」见 B12，待拍板。 |
| 133 + PLAN-v7 §1 / §2.1 / §3.6 | 「截图遮罩照 PLAN-v7 对齐过」：工具栏圆角 8、悬停底和当前工具圆角 4、尺寸胶囊圆角 4（实际代码是 6） | **对遮罩作废**：8 / 4 两档是 DWM 窗口外框的限制，遮罩里的工具栏、托盘、胶囊是 XAML / Win2D 自己画的，16 / 12 / 10 / 6 / 4 都画得出（A14、A16、A20）。 |
| 310 | 截图工具栏：把手是 Fluent 字形、光标四向箭头、录制 HUD 间距 | 把手 **改成 mac**（画 6 个点，A23）；光标 **留**（C3）；录制 HUD 间距不在本片。 |
| 311 | 样式托盘：栏进了选区底部时托盘照旧夹在屏内 | **改成 mac**（A27），删。 |
| 357-360 | 跨屏选区 | 行为，不在样式范围，不评。 |
| （`W Shell/Motion.cs` 文件头，不在 MAC-DIFF） | 全 App 不做「从小放大」 | **待用户拍板**（B9）。拍了照 mac，MAC-DIFF 里各处「不放大」的说法一起改。 |
