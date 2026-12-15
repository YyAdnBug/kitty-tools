# Kitty Tools Windows 版：第四十二版方案（块 4：截图，跟上 mac 0.11.0 + 截图各窗口整体对齐 mac）

2026-12-11。总表和共同约定在 `PLAN-v38.md`（块 4），分支 `claude/win-v38-shot`。用户：「windows 的功能也要开始对齐 macos……样式布局 windows 都要对齐」；
开工后追加（PLAN-v38 §0）：「注意整个样式和布局都要对齐 macOS。如果实在有不能对齐的就标注出来」——这一块要整体对一遍的窗口：
截图遮罩、两段式工具栏、放大镜、钉图、角落缩略图、晾衣绳、截图历史窗口、长图标注窗口（长截图面板顺手一起看了）。

**状态：审查方在 Mac 上写的，一行没编译、没跑单测、没上机。** 0.11.0 的那几条（§1）都写了；样式对齐（§1.2）三份逐项清单在
`docs/plan-v42/audit-*.md`（三个只读审查代理对着 mac 最新代码和 `mac-whisker/capture.md` 逐项量的，带 mac / Windows 的文件:行），
这一版改了其中最显眼、能直接照数改的那一批，剩下的在清单里标着、按 §1.2 的顺序接着做。
之后又过了两轮：§7 细节核对（332 行），和主会话的独立复查（55 条：细节 28、运行会错 12、能照 mac 做 15，§7.2 一条一行，改的在 §3「复查后改的」）。

- **对照的 mac**：本地 `refs/heads/macos`（0.11.0）。读源码用只读检出 `/Users/yy/Desktop/yy/Codes/Tauri/kitty-tools-v0110`。
- **怎么读**：同 PLAN-v29——「照做」「换成 Windows 的做法」「已有」「不适用」「不跟」。

## 1. 逐条对照（mac 0.11.0 第 14、24、26 半条、34、47 半条，加钉图两条、圆角副标题）

规模：小 = 一两天以内；中 = 一批里的一块。

| # | mac | Windows 原来 | 这一版怎么做 | 规模 | R |
|---|---|---|---|---|---|
| 1 | `75fdf28e` N2 截图历史搜图里的字：shots 加 `ocr_text`；截图、长截图闲下来时一条一条识（子进程），旧的也补；打码 / 裁剪换了原图就作废重识；搜索按词切、跨字段；命中图里的字的卡片下露一行摘录、命中词标黄；只存前 4096 字 | 没有；搜索是整串子串、只搜种类 / 日期 / 来源 / 文件名 | **换成 Windows 的做法**：Schema 第 12 步加列；`ShotHistory.ScheduleText` 闲下来 5 秒（没在框选、长截图、录制，没开省电模式）识一条（Windows.Media.Ocr，**进程内**——Windows 没有 mac 那个识字子进程；比引擎上限宽的等比缩、只是高的认最上面那一段，见 §2）；`ForgetText` 在原图换过时作废；Core `ShotHistoryRules.Matches` / `TextExcerpt` / `StoredText`（单测照 mac `searchesTextInImages`）；卡片照 mac 改成「卡 + 下面一行时间 +（在搜时）一行摘录」 | 中 | R216 |
| 2 | `b489ebd7` 晾衣绳重做第 1 批：弹簧动作（绕夹子摆、鼓包、受重力掉下来、补位滑过去）、飞过来接住、占位 | 一扇扇不透明小窗排一条直线，出现淡入、收起直接藏、补位一下到位 | **换成 Windows 的做法**：Core `ClotheslineMotion` 搬了 mac 里**挪位置**的弹簧（补位沿那一排滑、挂上 / 取下那儿鼓包、出来从屏幕顶上受重力掉下来到位一沉、收起往上滑 0.2 s）；**绕夹子的摆做不到**（窗口转不了，§6）；截完图不飞过来（Windows 0.1.0 起截图不飞，§8 Q1；**2026-12-15 用户改定照 mac 飞**，见 Q1）；每帧 `CompositionTarget.Rendering` 挪窗口，全静下来摘掉 | 中 | R218 |
| 3 | `c5d7a93b` 第 2 批：弹簧夹、悬停抬起 3% + 加深影、✕ 0.6→1、绳子高光、不压暗 | 两根粉条夹子、悬停压 black 0.35 | 夹腿画在卡片里那一截（强调色左亮右暗 + 竖高光，固定的深灰）；✕ 0.6→1（glide）；去掉压暗；**抬起 / 加深影做不到**（窗口不能逐帧改大小、阴影是 DWM 的） | 小 | R217 |
| 4 | `5c6a4d5a` 第 3 批：固定 / 取消固定、拖进文件夹取下、空格看大图、⌫ / ⌦ 取下、⌘Z 挂回 | 没有 | 照做：右键「固定 / 取消固定」（英文显式键 `clothesline.keep` / `unkeep`），固定的排最前挂最左、挤不掉、挂满了固定的新截图不挂；拖出去的截图每次另拷一份、许移动，`DropCompleted` 报移动就取下（回收站也是移动）；指针停 0.4 秒临时挂 空格 / Backspace / Delete / Ctrl+Z（`MOD_NOREPEAT`，取下、开着大图时键留到指针离开这一排）；空格的大图是 `ClotheslinePreview`（不抢前台，§2） | 中 | R217 |
| 5 | `c4fc7d0a` 夹子左右、高低按编号散开，卡片错落 | 一条直线、夹子居中 | 照做：Core `Scatter`（FNV-1a，GUID 按 RFC 字节序，和 mac 同一张散得一样）/ `Clip` ±22% / `Hang` 0–12 DIP；`Plan` 带 `sides`（取下不换边）、`hangs` | 小 | R217 |
| 6 | `a4dc66a2` 大图飞上去不卡（卡片图挪出主线程、拖出文件等摆停） | 卡片图是缩略图文件按卡宽解码（本来就不在 UI 线程解）；拖出文件拖的那一下才做 | **已有** | — | — |
| 7 | `4e49d698` 挂着的跨重启；单击当场拷贝、原图 PNG 原样进剪贴板 | 不跨重启；单击等双击间隔 | 照做：`Settings.ClotheslinePegged` / `ClotheslineKept`（这台电脑的，不导出不同步），启动时 `Clothesline.Restore`；单击当场拷（双击第一下也拷了）。拷的那份本来就是 `ShotHistory.ReadOutput` 读盘的 PNG，没重编 | 小 | R217 |
| 8 | `31d0ceca` `1d07ba73` 角落缩略图甩走接手速、弹回带劲、被一张张撞上去 | 没有横扫；叠放一下到位；收走直接没 | 照做（换做法）：触控板横向滚动跟手（往左有阻力），停 120 ms 算松手（Windows 的横向滚动没有「结束」），按手速甩走 / 带着手速弹回；新卡来时上面的一张接一张被撞上去（晚 40 ms、弹簧 0.35 / 0.8）；关闭 / 到点 / 被挤走往右滑出 0.28 s；Core `ShelfSwipe`（单测照 mac `shelfSwipe`）；`1d07ba73` 的便签那半归块 7 | 中 | R219 |
| 9 | `0961da64` 钉图捏合、滚动经过 100% 不再卡住 | 没加过那个卡位 | **已有** | — | — |
| 10 | `6831e581` 带阴影的钉图按键缩放后圆钮落回窗口本体 | 按键缩放一下子到、圆钮是 XAML 贴右上角 | **不适用** | — | — |
| 11 | `2b023154` 截图、录屏拍得到本 App 开着的菜单 | 托盘菜单（Win32 `TrackPopupMenuEx`）开着时按截图键：热键在菜单的模态循环里派发、冻结帧本来拍得到菜单，但遮罩出来时菜单还开着（还拿着鼠标），收起后又把焦点还给通知区域 | 照做（换做法）：冻结完 `TrayMenu.CloseThen` 收菜单、等 `TrackPopupMenuEx` 退出再出遮罩，这次不还焦点；截取上次区域那条路冻结完直接收菜单。WinUI 的弹出菜单（设置窗的下拉、右键）本来就进冻结帧、遮罩一拿前台就自己收。录屏那一半 Windows 本来就录得到（只排除设了 WDA 的几扇）。**待真机核**：菜单开着时 WM_HOTKEY 到底派不派（§4 3046） | 小 | R221 |
| 12 | `1c391e59` 截图圆角副标题跟着「窗口截图带阴影」 | 一句固定的 | 照做 | 小 | R223 |
| 13 | `45c3232b` 第七轮体检第 3 批截图那半：E6 改了选区停掉正在翻的那次；E7 实况文本空时 Vision 重认；E11 改过的标注不被第二个顶掉；E18 合批出错只在截断时逐段补；U9 没认出字和出错分开说 | E6 同样的毛病（新选区不翻、旧结果被扔）；E11 一声不响不开（长图标注）或不开（截图遮罩）；E18 合批出错一律逐段再请求；U9 识字出错说「翻译失败」 | E6 E11 E18 U9 照做；**E7 不适用**（Windows 只有一个识字引擎）；E12 E14 归块 5（共享笔记里写了） | 小 | R220 |
| 14 | mac `Shot.accent` 跟着强调色、HUD 刻度（0.95 / 0.60 / 0.40、#D11C1C1C、分隔 0.14） | `Theme.Shot.Accent` 写死品牌粉，HUD 颜色几处各用各的 | `Theme.Shot.Accent` 改成取强调色的深色档（`Theme.AccentInDark`），加 `HudFill` / `HudOutline` / `HudLabel` / `HudSecondaryLabel` / `HudTertiaryLabel` / `HudSeparator` / `HudSelectedFill` / `KeptPeg`；旧常量还有别处（录制条、长截图面板）在用，各窗口对齐时换过去 | 小 | R222 |

### 1.2 样式整体对齐（PLAN-v38 §0）

逐项清单：`docs/plan-v42/audit-overlay.md`（遮罩、两段工具栏、样式托盘、放大镜、译文卡片：A 49 条、B 14 条、C 8 条）、
`docs/plan-v42/audit-pin-cards.md`（钉图、角落缩略图、晾衣绳卡片：A 37 条、B 7 条、C 11 条）、
`docs/plan-v42/audit-history-long.md`（截图历史窗口、长图标注、长截图面板；另有第 0 节「跨块的全局刻度」）。行号是 2026-12-11 14:48 的，之后会漂。

**这一版改了的**（R222）：

- 遮罩：没有洞时压暗 0.18（A7）；十字准线 0.6 / 0.25（A11）；工具栏段圆角 16、平的 #D11C1C1C、内外两圈描边（A6 A14 A15）；栏按钮悬停 white 0.10 圆角 12、
  `RequestedTheme = Dark`、禁用整颗 0.35、图标 0.95（A16–A18）；分隔线两边 4、white 0.14（A19）；当前工具底块圆角 12、截图强调色（A20）；存储 30 / ▾ 14 贴着、
  ▾ 9 号次要色（A21）；拷贝 ✓ 13 号粗、onAccent（A22）；托盘夹屏内 10（A26）；色点描边 0.5 white 0.35（A28）。
- 钉图：DWM 圆角（A6）；两颗分开的 22 圆钮、间距 6、离角 6、淡入淡出、小于 64 × 34 不出、「关闭」（A7 A9–A11）；滚轮 ×1.083、Alt 5%、宽高不小于 24、
  滚轮以鼠标为中心（A12–A15）；透明度那一行（A16）；选字时右键照 mac（A17）；正中「N%」「透明度 N%」HUD（B2）。
- 角落缩略图：HUD 底 / 字 / 悬停不变色（A1 A2 A4）；间距 10（A22）；胶囊 12 号 Medium、高 < 90 只剩图标（A23 A24）；录制卡中间（A26）；四角（A27）；「钉图」（A28）；
  右上结果角标（A29）；两份右键（A30 A31）；让位、滑走（B5 的动作部分）。
- 晾衣绳卡片：不压暗、✕ 0.6→1、HUD 角标、夹子强调色 / 错开（A32–A35 A37、B6 卡片里那截）。
- 截图历史：卡片（圆角 10、图按比例放进去四边让 2、胶囊角标、选中只描边、下面一行时间）；组间距 18、四边 16、组标题 11 号缩进 10（H3 H4）；最小 720 × 420（H1）；
  空状态的字和天数读设置、离顶 80（H27 H28：原来「留 30 天」写死，是个 bug）；压缩出来的录屏不再给「压缩」、「转成 GIF」「压缩」去掉括号（H18）。
- 长图标注：存储 30 / ▾ 14 贴着（L1 L2）；拷贝换成 28 的强调色 ✓ 圆（B9 的一部分）。

**还没改、照清单接着做的**（都标「能」的，按这个顺序）：

1. 遮罩：悬停窗口的粉填充 + 圆角框（A8）、选区双描边（A9）、手柄形状和隐藏规则（A10）、顶部提示的数值和文字（A12 A13）、尺寸胶囊（A4 节）、放大镜（A5 节）、
   托盘的轨道包法（A32–A34）、译文卡片（A6 节）；B 组的材质、浮动阴影、HUD 菜单、提示只在没选区时出。
2. 钉图：B1 整窗透明（`WS_EX_LAYERED` + `LWA_ALPHA`，待实测）；A18 钉剪贴板内容的位置、A19 角落卡钉长截图。（复查补了：四颗圆钮、外圈描边、按下 0.90、HUD 字体和出现方式、PinFrame 开窗口。）
3. 角落缩略图：A20 按选区定大小、不放大（待核 DWM 小窗的最小尺寸）、A21 录音卡尺寸；B3 录制卡的播放圆和时长、B4 忙着时。
4. 截图历史：H5 组标题的日期写法、H15 文案和钉图键 T、H21 H22 多选那一格和摘要；B 组：筛选和搜索并进标题栏、分段控件、吸顶组标题、
   不自动选第一张、记住窗口位置；历史里改标注一律走长图标注（mac 就是这样）。（复查补了：自排网格 ShotGridPanel、「截图历史已关闭」空状态 +「打开设置」、
   H2 H6–H14 H16 H17 H23–H26。）
5. 长图标注：B9 两段胶囊（复用截图遮罩的 `Capsule`、`UpdateToolChip`）、B10 样式托盘复用 `BuildStyleTray`、图摆在居中的框里、去掉常驻提示。
6. 长截图面板：S2–S12（高度、间距、状态行、接缝闪光位置、按钮间距）、B13 速度分段控件、临时键（空格、A、Ctrl+C / S）。
7. 跨块的全局刻度（`Styles.xaml`：卡片圆角 10、控件 6、正文 13、元信息 11、组标题 11、危险色 systemRed）**归块 6**统一改，各窗口这次是就地写数（注释里写了「块 6 统一刻度时再收」）。

## 2. 替用户定的

1. **截图历史识字在进程内做**（mac 起一个识字子进程、子进程不成不退回）：Windows 的识字是系统的 Windows.Media.Ocr，没有 mac 那个要几百 MB 的模型，没另起进程。
   走 `OcrService.RecognizeAsync`（小字放大重认、`JoinWords`，同「识字」，复查 A7）。长截图按段解码（一段 2000 行、段尾往上 400 行里找空白行切），逐段识、攒够 4096 字停
   （复查 C9；原来只认最上面一段）；比上限还宽的等比缩。闲不闲看框选、长截图、录屏（含倒数、待录）、录音、转 GIF / 压缩、剪贴板后台识字、主面板都收着、省电模式（复查 A23 C14）。
   识不成的这次运行不再试，下次启动再试（同 mac）；没装识字组件时停下、不记成识不成（复查 B11）。读原图带 FILE_SHARE_DELETE、读完就放（打码回写不撞，复查 B3）。
2. **截图历史的摘录**：照 mac 只有命中的那张高一点、顶对齐（自排的 `ShotGridPanel`：列数按宽度算、列宽均分、卡在列里居中，复查 C8；原来 GridView 格子一样高、在搜时每张都留一行）。
3. **晾衣绳的绳子、夹子、摆**（复查 C1 C2，主会话拍板）：绳子、弹簧夹画在盖在卡片**上面**的一扇点穿、不激活的分层窗口里（`ClotheslineLayer`：Win2D 画、
   `UpdateLayeredWindow` 交给系统；只在动着时逐帧从显卡读回整块画面，4K 一帧约 6 MB），静止的卡片那一块挖空（绳子从卡片后面穿过）。摆的那一两秒把卡片的快照
   （`RenderTargetBitmap`，等缩略图解出来再拍）转着画在那一层，下面那扇小窗按转过的形状往里收 3 裁小（`SetWindowRgn`）、被快照整个盖住——点照样点在小窗上，
   转出去的四个角点不到；静下来换回小窗。挂上来那一下、拷贝那一晃等快照拍好再起摆（不然先正着露一下再一下子歪过去）。**静止时不歪**（mac ±1° + 夹子偏带的垂）：
   静止时卡片是不透明的小窗、转不了，要歪就得一直画在分层窗口里、悬停 / 拖出去 / 右键 / 读屏全得在位图上重做。取下的那张快照在那一层往下坠、淡掉（拍不成挪小窗、只坠）。
   出来 / 收起时露到工作区外面的那一截卡片裁掉，屏幕上面接着别的屏、顶上有任务栏也照样掉 / 滑（复查 C11）。**录屏时分层窗口藏着**（设「不进录屏」的分层窗口在这台机器上
   连屏幕上都不显示，见 ReminderGlow）：那几秒没有绳子和夹子、卡片不摆；拍屏之前（`ScreenCapture.CaptureAll` / `CaptureRegion`）藏起来、`DwmFlush` 一帧。收起时连画布一起放掉。
4. **空格看大图**：一扇不抢前台的大图窗口（`WS_EX_NOACTIVATE`、不进截图），摆在卡片下面那一块工作区的正中（mac 是可见区正中、在绳子面板下面）；录屏、录音用系统播放器
   （`MediaPlayerElement`，带播放条）放（复查 C4），GIF 会动；点外面收起靠开着时才挂的低级鼠标钩子（复查 A19）；收起就关窗口（mac TransientPanel）。
5. **拖进文件夹取下**：Windows 拖出去的每次在 `kitty-shots\clothesline\<编号>\` 另做一份、许拷贝和移动、不指定首选
   （指定移动的话有的聊天程序会照着报移动、把卡片误取下）：截图拷一份；**录制做硬链接**（同一块盘常数时间，挪走、删掉的只是这个链接，复查 C3；mac 是克隆）。
   放下后报 Move、或者那一份已经不在了（资源管理器同盘「优化移动」时报的不准，复查 B2）就取下、能 Ctrl+Z 挂回。录制在另一块盘上、做不了硬链接的拖原文件、只许拷贝，卡片留着。
   原来 MAC-DIFF 的「拖到回收站不取下」**改成照 mac**（扔掉的只是那份拷贝 / 链接）。ponytail：拿到硬链接的程序要是就地改文件，改的是原来那个录像。
6. **角落缩略图横扫**：Windows 触控板横向两指滑到程序这里是横向滚轮（`IsHorizontalMouseWheel`），没有「松手」那一下：停 120 ms 没新的就算松手，手速按最后一下往前 80 ms 算；
   一格 120 ≈ 100 DIP、**方向待真机核**（反了就把 `WheelDip` 改成负的）。复查改了：只认触控板（`PointerDeviceType.Touchpad`，鼠标倾斜轮、拇指轮不算），方向读系统「触控板滚动方向」
   （注册表 `PrecisionTouchPad\ScrollDirection`，B12）；横扫一半指针离开卡片由开始横扫时挂的低级鼠标钩子接着（A12）。真正的松手和手速试 DirectManipulation（C13，要真机）。
7. **托盘菜单开着时按截图键**：冻结帧拍进菜单，再收菜单、出遮罩（同 mac）；截取上次区域不出遮罩，冻结完直接收菜单。
8. **E11 截图遮罩**：已经在改历史里的一张、改过了，再双击另一张 → 不换、提到前面、提示；一笔没改的照旧换掉（同 mac）。长图标注同样；长截图拼完按 A 没开成时，
   在历史里就说去历史里标，不在（历史关着）就存进截图文件夹、提示里带「在资源管理器中显示」（mac 带的是文件）。
9. **E18** 只认 `TranslateError.Truncated`（Windows 截断就是这一个共享实例）。
10. **钉图圆钮的悬停**：mac 是栏按钮——悬停圆里叠 white 0.10；Windows 把悬停底设成 #E5303030（底 + 0.10 叠出来的近似色），按下缩到 0.90、不变灰（复查 C10）。
11. **角落卡的外圈黑描边**（mac 0.5 black 0.5）：圆钮和胶囊外面另套一层 Border（复查 C10）；按下缩到 0.97（mac 这张卡的胶囊和圆钮都是 0.97）。
12. 新加的两个 Fluent 字形 `Glyphs.Gif`（E8B9，一叠照片）、`Glyphs.Compress`（E73F，两个往里的箭头）**待核**样子对不对。
13. **钉图 Ctrl+= / Ctrl+- / Ctrl+0 一下子到**（mac 走弹簧）：逐帧改窗口大小 DWM 跟不上，原来就这样。
14. **晾衣绳大图「点外面就收」**：开着时挂一个低级鼠标钩子，只看按下的位置（复查 A19；原来每 100 ms 看鼠标键的「按过」位会漏）；点卡片、右键、拖时先收。
15. **晾衣绳 / 角落卡 / 钉图拿键盘**（mac HoverKeyPanel）：Core `HoverKeys` + `Shell/KeyActivity`——停够 0.4 s 后，最近 1 秒真键盘按过（借 `ModifierTapListener` 那一份键盘
    Raw Input，露着时才订；鼠标移动不算）、指针下面不是这扇窗口（`WindowFromPoint`）、前台是本程序别的窗口，都先不拿；划词发合成 Ctrl+C 之前 `KeyActivity.ReleaseAll` 撤掉
    临时挂的键（复查 A17 C12 A4 B8）。
16. **截图翻译盖回出错 / 没字**：遮罩顶上说一句，屏幕的提示里也说一遍（mac 遮罩上和岛上各一遍）。
17. **晾衣绳挂满了固定的、Ctrl+Z 挂回的那张没地方**：取下它、响一声（MessageBeep，mac NSSound.beep）；空格时文件不在了（录音除外）同样响一声。
18. **截图强调色照 mac 实测值**（复查 A1）：8 档浅 / 深照 mac `Accent.swift` 的 fixed（品牌粉深浅同值 #FF4D7E，原来深色是 #FF375F）。这是全 App 的 `AccentPalette`，
    块 6 统一刻度时知道一下；深色下的强调文字改成往白里提（mac 混 37% 白；原来往黑里压，紫色 #A550A7 压不出 4.5:1）。跟随系统时截图取系统强调色的深色档
    （`AccentLight2`，WinUI 深色主题的强调填充，A24）。截图强调色填充上的符号按 mac onFill（白字够 3:1 就白，不够 black 0.85，`Theme.Shot.OnAccent`，A16）。
    `Theme.Shot.Accent` 按设置值缓存、跟随系统时一秒最多问一次（B7）。
19. **HUD 刻度的无障碍两档**（复查 A26）：系统「透明效果」关着 = 降低透明度（底 0.97），高对比度开着 = 增强对比度（内描边、分隔线、选中段加深，描边 1）；
    `Hud*` 改成属性，一秒最多问一次系统。
20. **截图、录屏不先收面板**（复查 C5，照 mac `hidingPanels: false`）：面板进冻结帧；识字、截图翻译照旧收（固定着的翻译浮窗留着）。剪贴板面板读不到「固定着」，
    识字 / 截图翻译时固定的也收（ponytail）；Windows 的面板一失去激活就自己收（`OverlayWindow.cs:474`、`TranslateWindow.cs:655`），截完面板不在了——不归这一块，没改。
21. **截图工具栏的底**（复查 C6）：窗口内 `AcrylicBrush`（着色 0.72、亮度 0.86 照 mac 深色 HUD 估的，待真机），透明效果关着 / 取不到退回平的 `HudFill`。
22. **单击拷贝要快**（复查 A5）：PNG 当场写进剪贴板、CF_DIBV5 延迟渲染（`WM_RENDERFORMAT` / `WM_RENDERALLFORMATS`，转码在后台），所有截图拷贝都走这条；
    有程序马上要 DIB（开着 Win+V）时 UI 线程等转完（ponytail）；会不会让自家剪贴板历史多记一条待核。
23. **改标注时历史没记成**（复查 C7）：角落卡走长图标注窗口（遮罩那条路要 `ScreenshotSession` 加不带历史编号的入口，没加）；改标注 / 钉图钮按截图功能开没开出（同 mac）。
24. **钉图窗口截图**（复查 B5）：钉图按 mac `restoredFrame` 开（`PinFrame.Restored`：宽照选区、高按图的比例、太高缩到可见区九成），图 UniformToFill、不压扁；
    带阴影的窗口截图只显示去掉四周阴影边的窗口本体（系统给阴影和圆角），拷贝 / 存储 / 共享用带阴影的整张；历史里再钉窗口截图照旧带阴影边（历史没记「是不是窗口截图」）。
25. **角落卡多屏**（复查 A15）：每块屏各叠各的、每块最多 3 张。
26. **晾衣绳挂上来那张的结果角标**：要摆时直接出来（不弹 0.4→1），一起拍进快照、跟着卡片摆，摆完再停 1.3 s（最多 4 s）；不摆（关了动画效果、录屏开着）时照旧弹。
27. **热键编号**：长截图暂停的 A（`ScrollingCapture.ResumeId`）从 934 改成 935——和角落卡的 Esc 撞号（原有问题，复查时查出来的）；钉图临时键 970–982。

## 3. 交接（R216–R223，都没编译）

**核验顺序**：R216 → R217 → R218 → R219 → R220 → R221 → R222 → R223。新的纯函数单测：`ShotHistoryTests`（SearchesTextInImages、StoredTextIsCleanAndCapped）、
`ClotheslineTests`（CardMenu 改了、SidesStayPutWhenACardLeaves、KeptCardsComeFirst、ClipsScatterAndCardsHangStaggered、PreviewFrame、BumpsStayOnTheirSegmentAndSettle、
FallingRowLandsWithAJolt、CardsSlideToNewPlacesAndFollowTime）、`ShelfSwipeTests`、`PlanV29ScreenshotTests.PinWheelSplitsZoomAndOpacity`（期望值照 mac 改了）。
`SettingsSyncTests` 的条数不变（Shared +0、C 组 +0：晾衣绳那两个键是这台电脑的，不进同步表）。

### R216 截图历史搜图里的字
- 改了：`Core/Schema.cs` 第 12 步；`Core/ShotHistoryRules.cs`（`ReadsText`、`StoredText`、`Matches`、`TextExcerpt`、`ChineseTitle`）；`Screenshot/ShotHistory.cs`（`ShotItem.Text`、
  `ScheduleText` / `ReadNextText` / `ForgetText` / `RecognizeFileAsync`、`TextRead` 事件）；`Screenshot/ShotHistoryWindow.cs`（搜索、占位字、卡片、`TextRead` 时在搜就重排）。
- 先核对：Schema 第 12 步和别的块有没有撞号（块 1 加置顶要不要加列，见共享笔记）；`BitmapTransform.Bounds` 和缩放一起用没用、裁最上面那段对不对；
  `Search.HitRanges` 的大小写 / 全角口径和 `Search.FoldBytes` 一致（单测里「ＩＮＶＯＩＣＥ」那条）；`_groups.Children[^1]` 编不编得过。
- 要你们做：编译、单测；手测 3010–3017。

### R217 晾衣绳：固定、撤销、键、大图、拖进文件夹、跨重启、单击当场拷贝、夹子
- 改了：`Core/ClotheslineLayout.cs`（重写：`Plan` 带 sides / hangs、`Hangable`、`Scatter` / `Clip` / `Hang`、`Segment`、`PreviewFrame`、`Menu` 加 kept / compressed、名字照 mac、
  `ClotheslineTakeDown`）；`Core/CompressionRules.IsCompressed`；`Screenshot/Clothesline.cs`（重写）；`Screenshot/ClotheslineCard.cs`（重写）；新 `Screenshot/ClotheslinePreview.cs`；
  `App/Settings.cs` 两个键；`Shell/ShellRuntime.cs` 启动时 `Clothesline.Restore()`。
- 先核对：热键编号 963–966 没和别处撞；`RegisterHotKey` 不带修饰键的空格 / Backspace / Delete 注册得上；`UIElement.DropCompleted` 在资源管理器放下时报的是不是 `Move`、
  拖到聊天程序报的是不是 `Copy`；`Guid.TryWriteBytes(span, bigEndian: true, out _)`（.NET 8+）；`ClotheslinePreview` 的 `WS_EX_NOACTIVATE` 点了不抢前台。
- 要你们做：编译、单测；手测 3018–3033。

### R218 晾衣绳的动作
- 改了：新 `Core/ClotheslineMotion.cs`；`Clothesline.OnFrame` / `Apply`（逐帧挪窗口）、出来掉下来、收起往上滑、取下往下坠。
- 先核对：8 扇小窗每帧 `AppWindow.Move` 跟不跟手（掉帧的话量一下）；全静下来以后 `CompositionTarget.Rendering` 摘掉了（空闲 CPU 回到 0）；上面接着别的屏时不掉不滑。
- 要你们做：手测 3034–3039；录一段 3–5 秒的短视频放 `windows-shots`。

### R219 角落缩略图甩走 / 弹回 / 被撞上去，样子对齐
- 改了：新 `Core/ShelfSwipe.cs`；`Screenshot/ScreenshotCard.cs`（Layout 改弹簧、`Dismiss` 滑出、横扫、悬停层 / 角标 / 菜单照 mac）；`Shell/Glyphs.cs` 两个字形。
- 先核对：横向滚轮的正负和手指方向（§2 第 6 条）；精确式触控板一下给多少 delta；`AppWindow.Move` 带系统边框的小窗逐帧挪是否平滑；`CloseNow` 和 `Dismiss` 的几条路（改标注走 CloseNow）。
- 要你们做：手测 3040–3045。

### R220 第七轮体检第 3 批截图那半（E6 E11 E18 U9）
- 改了：`SelectionOverlayWindow.Translate.cs`（选区一动停掉这次、误拖退回接着翻）、`SelectionOverlayWindow.cs`（按下清记录、退回时接着翻、`IsChanged` 改 internal）；
  `ScreenshotSession.StartEditing`（改过的不顶掉）、长截图按 A 没开成时不丢；`LongAnnotateWindow.Open` 交回 bool、改过的不顶掉、没改过的换掉；`ScreenshotTranslator`（U9 识字出错说「识别失败」、E18）。
- 要你们做：手测 3046–3053。

### R221 托盘菜单开着时按截图键
- 改了：`Shell/TrayMenu.cs`（`CloseThen`、收起后不还焦点）、`ScreenshotSession.Start` / `StartLast`。
- 先核对：TrackPopupMenuEx 的模态循环里 WM_HOTKEY 派不派（不派就等菜单收了才响，和原来一样，记进 HANDTEST 的结果）；`EndMenu` 之后 `TrackPopupMenuEx` 很快返回。
- 要你们做：手测 3054–3057。

### R222 样式对齐（§1.2「这一版改了的」）
- 改了：`Shell/Theme.cs`（`Shot.Accent` 改属性、HUD 刻度常量、`AccentInDark`）；`SelectionOverlayWindow*.cs`；`PinWindow.cs`、`Core/PinWheel.cs`；`ScreenshotCard.cs`；`ClotheslineCard.cs`；
  `ShotHistoryWindow.cs`；`LongAnnotateWindow.cs`。
- 先核对：浅色主题下工具栏按钮的悬停（原来可能是浅灰压在深色栏上，现在设了 Dark）；撤销 / 重做禁用时变淡；工具栏还是 40 高、摆放没偏；钉图圆角后四角有没有被切掉图；
  `Theme.Shot.Accent` 改属性后录制边框（`RecordingFrame.cs:226`，块 5 的文件）跟着强调色变；中英浅深各截一套截图逐张对 mac（`--ui-snapshots`）。
- 要你们做：截图自检、手测 3058–3070。

### R223 截图圆角的副标题
- 改了：`Settings/SettingsWindow.cs` 那一行；英文进 `L10nTable.Settings.cs`。
- 要你们做：手测 3071。

### 细节核对后补的（§7「已补」那 46 行，分散在上面几个 R 里）
- R216：`Shell/ShellRuntime.ApplyFeatures` 打开截图功能时排一轮补字；`ShotHistory.Idle` 多看录音、剪贴板后台识字（`Clipboard/OcrQueue.Running`）。
- R217 / R218：`ClotheslineCard.ShowResult`（挂上时右上的 ✓ / 文件夹名，1.3 s）、`RefreshPeg`、夹腿照 mac（7.2 宽圆头、四段渐变、高光、细边、截图强调色深色档）、✕ 移开缩回、
  种类角标去描边、关了动画效果不淡入；`ClotheslineMotion.Catch` 包砸在夹子那一点、取下按此刻的夹子；Stopwatch 逐帧；换屏不再掉；顶上任务栏 / 上面接着屏的判断；
  固定只在换边时直接摆过去、固定后挤掉挂不下的；Ctrl+Z 挂回的那张没地方时取下它响一声；取下（✕、右键、拖走）后键先拿着、第二下 Ctrl+Z 吞掉；停到别的卡「先拿着」作废；
  拿键盘前看最近 1 秒有没有输入；大图点外面收、按屏幕倍率、四边 6、文件不在响一声；截图不论存没存过拖出去都许移动、不指定首选；「钉图」英文用显式键 Pin。
- R219：`ScreenshotCard` 逐帧用 Stopwatch；甩走 / 滑出算到卡片左边到屏幕右边、1.5 s 计时器兜底；「钉图」显式键。
- R220：`ScreenshotSession.RefusesEdit`（裁过、长图标注改过也算，角落卡「改标注」被拒时卡片留着）、`LongAnnotateWindow.Open` 交回 `bool?`（出错不再盖成「先完成…」）、
  `IsChanged` 算正打着的字（Esc 两下同口径）；截图翻译盖回出错 / 没字另弹提示。
- R221：截屏失败、没抓到屏时也收起托盘菜单。

### 复查后改的（主会话独立复查 55 条，§7.2 一条一行；归在上面几个 R 下面）
- 共用：新 `Core/HoverKeys.cs`、`Shell/KeyActivity.cs`（拿键盘的条件、`ReleaseAll`）；`Shell/Theme.cs`（`Shot.OnAccent`、`HudStrokeWidth`、HUD 两档、`AccentInDark` 缓存、
  `ReduceTransparency` / `IncreaseContrast`）；`Core/AccentPalette.cs`（mac 实测值、`OnFill`、`Mix`、深色文字往白里提）。
- R216：`ShotHistory.cs`（按段识字、走 OcrService、共享读、没组件停下、闲的条件、识出一条只动那一格）、`ShotHistoryWindow.cs`（`ShotGridPanel`、空状态三支、A8 那批样式、
  读屏 caption、黄底两档、搜索不搜日期）、`Core/ShotHistoryRules.cs`（按字素切）、`Clipboard/ClipboardWriter.cs` + `ScreenshotOutput.cs`（PNG 当场写、DIB 延迟渲染）。
- R217 / R218：新 `Screenshot/ClotheslineLayer.cs`（分层窗口：绳子、弹簧夹、转着的快照）；`Core/ClotheslineLayout.cs`（RopeTop、RestSag、Drop、PanelHeight、Hang −3…9、
  卡片挂在弧线下、PegTop / PegBottom、ButtonGap）；`Core/ClotheslineMotion.cs`（角度弹簧：Catch 起摆、Nudge、Land 交替晃、滑动带着晃、Swinging、Fraction）；
  `Clothesline.cs`（Apply 画层、快照的拍和扔、Kick、取下在层里坠 + 淡、裁到工作区、录屏时藏层、KeyActivity、长图标注开着不出来）；`ClotheslineCard.cs`
  （图钉圆钮、读屏名字 + 上下文菜单、角标显示名 + 投影 + hold、CaptureFaceAsync、Clip、PlaceAgain、拖出去看文件在不在、录制硬链接；夹腿挪去分层窗口）；
  `ClotheslinePreview.cs`（播放器、钩子、关窗口、不进截图）；`ScreenCapture.cs`（拍之前藏层）；`LongAnnotateWindow.IsOpen`。
- R219：`ScreenshotCard.cs`（不抢前台 + Closed、只认触控板 + 方向、横扫钩子、读屏、转换时不走 + 取消、双击先存、每屏各叠、角标显示名 + 投影 + pop、EaseIn、0.10、
  外圈描边、按下 0.97、KeyActivity）、新 `Core/ShelfCardRules.cs`。
- R220：`ScreenshotCard.EditAnnotations`（C7）、`Core/OverlayRetry.cs`（E18）、`LongAnnotateWindow`（冻一帧压 0.68）、`ScreenshotSession`（E11「打开」、来源、C5）。
- R221：`TrayMenu.cs`（B10）、`ShellRuntime.OnHotKey`（A10）、`SelectionReader.cs`（B8）。
- R222：`SelectionOverlayWindow*.cs`（A9 窗口圆角、A16 图标色、A27 胶囊几何 / 拷贝圆钮、C6 亚克力、B5 交钉图阴影边宽）、`WindowShadowShot.cs`（`CornerRadius` internal、
  `MarginPixels`）、`PinWindow.cs`（A3 A4 A11 A20 A24 A25 B4 B5 B6 C10）、`Core/PinWheel.cs`、新 `Core/PinFrame.cs`、`ScrollingCapture.ResumeId` 935。
- 新单测：`AccentPaletteTests.TiersMatchMacAndScreenshotSymbolFollowsMacRule`；`ClotheslineTests`（RopeSagsInTheMiddle、CaughtCardSwingsThenRests、LandingAndSlidingSwingTheCards、
  HoverKeysTakeOnlyWhenQuietAndUnderPointer，CardsHangFromBothEnds / ClipsScatter 改了）；`ShotHistoryTests.TextCutsWholeCharacters`；`PinFrameTests`；
  `PlanV29ScreenshotTests` PinWheel 那段（透明度不取整）；`ShelfCardRulesTests`；`OverlayRetryTests`。
- **先核对（编译 / 运行时最没把握的）**：Win2D `CanvasBitmap.GetPixelBytes(IBuffer)` 这个重载在 1.4.0 里有没有（没有就换 `GetPixelBytes()`）；`RenderTargetBitmap` 对不激活的
  小窗拍不拍得到（拍不到的话卡片照旧不转，看日志 `clothesline.face-capture-failed`）；WinUI 小窗 `SetWindowRgn` 以后 DWM 的圆角 / 阴影去掉、撤掉区域后回不回来；
  分层窗口提到卡片上面后点卡片照样点得到（`WS_EX_TRANSPARENT`）、点了卡片后夹子还在上面（`PointerPressed` 里 Raise）；`MediaPlayerElement` 在 WinAppSDK 2.x 的
  `WS_EX_NOACTIVATE` 窗口里播放条点得动；`CreateHardLinkW`；`required` 成员；每帧读回的耗时（8 张卡、4K）。

## 4. 手测（3010–3079）

先在 设置 › 截图「截完图放哪」选「挂到晾衣绳上」、「保留截图历史」开着（晾衣绳那几条）。

### 截图历史搜图里的字（R216）
3010. 截几张带字的图（网页、文档），等十来秒（别动键鼠）→ 打开截图历史，搜里面的一个词 → 那张出来，卡片下面一行摘录、词标黄底；英文从词首开始（不是「…mmary」）。
3011. 搜两个词（一个是来源程序名、一个是图里的字，如「Edge 发票」）→ 都命中的才出来；只命中来源的那张底下不露摘录。
3012. 搜全角「ＩＮＶＯＩＣＥ」→ 找得到图里的 invoice。
3013. 画一块马赛克盖住一个词，完成存回历史，过十来秒再搜这个词 → 找不到（原图换了、重识了）。
3014. 长截图（很长的网页）→ 搜它开头、后面的字都找得到（按段识，到 4096 字为止，§2 第 1 条）；补字时主进程内存不跳到上百 MB。
3015. 录一段屏 → 录屏那条搜它封面上的字找不到（录制的不识）。
3016. 设置 › 截图历史 关掉「保留截图历史」→ 不再识；打开省电模式时也不识，关掉后补上。
3017. 空状态：历史清空 → 写「保留 N 天」（N 跟设置走，设成永久写「一直留着」）；搜不到 → 「没有匹配的截图 / 换个词试试」。窗口拖小 → 不小于 720 × 420。

### 晾衣绳（R217 R218）
3018. 挂 3 张，右键第三张「固定」→ 它挪到左边最外头（直接出现在那儿，不横穿）、夹子变深灰；菜单里那一项变「取消固定」。英文界面是「Keep on Line / Stop Keeping」。
3019. 固定一张后一直截图到挂满再多截几张 → 被挤掉的都是没固定的；把挂得下的都固定了再截 → 新截图不挂（右下角闪一下）；再固定一张没地方时 → 提示「绳子挂满了固定的，先取消固定一张」。
3020. 「取消固定」→ 夹子变回强调色，按挂上的先后排回去。
3021. 按住一张拖到桌面（或资源管理器的一个文件夹）→ 桌面上多一张图，晾衣绳上那张往下坠没了；截图历史里那条还在；鼠标停到卡上按 Ctrl+Z → 挂回来。拖进聊天程序 → 发过去一份，卡片留着。拖到回收站 → 取下。
3022. 录一段屏挂上去（录像存在系统盘上），拖到桌面 → 桌面上多一个（硬链接，马上出来、不拷几百 MB），卡片取下、历史里那条照样能放；拖进聊天程序 → 卡片留着。
      录像存在另一块盘上 → 拖到桌面是拷贝、卡片留着。
3023. 指针停在一张截图卡上（等半秒）按空格 → 卡片下面那块屏中间出一张大图（不抢前台：前台程序的输入框光标还在）；再按空格 / Esc → 收起；大图开着时把指针从卡片挪到大图上 → 晾衣绳不收。GIF 卡 → 大图会动；录屏卡、录音卡 → 出播放器、自己放，播放条点得动；收起后声音停。
3024. 指针停在卡上按 Backspace → 取下；指针不动马上按 Ctrl+Z → 挂回原来的位置（前台程序里什么都没撤销）；再按 Ctrl+Z → 什么都不发生（指针还在这一排时被吞掉，前台程序里也没撤销）；
      指针移出这一排再按 Ctrl+Z → 归前台程序。取下固定的那张再 Ctrl+Z → 还是固定的、回到固定的里原来那个位置。点 ✕、右键「取下」之后马上 Ctrl+Z → 同样挂回。
3025. 前台开着资源管理器选着一个文件，指针停在卡上按住 Delete 一两秒 → 只取下一张，文件没被删；指针不动再按一下 → 取下补位滑过来的那张。
3026. 指针不在卡上时按空格、Ctrl+Z → 都归前台程序。
3027. 挂 4 张以上看一排 → 夹子不都在正中，有偏左有偏右；卡片一高一低错落着；同一张取下再 Ctrl+Z → 还是原来那个位置、那个高低。
3028. 挂四五张、固定其中一张 → 退出再打开 Kitty Tools、App 内更新一次 → 鼠标停到屏幕最上沿，还是那几张、先后不变、固定的还在最左；在截图历史里删掉一张再重启 → 那张不挂了；
      设置 › 截图「截完图放哪」换成「角落的缩略图」再换回来 → 晾衣绳是空的。
3029. 单击一张整屏截图 / 长截图 → 「已复制」马上出来（不晚半秒）；双击 → 进改标注（剪贴板里也拷上了这张，正常）。
3030. 鼠标停在一张卡上 → 右上角图钉和 ✕ 一起从小弹到正常大小，图不变暗；移开淡掉。点图钉 → 固定（夹子变深灰、图钉变实心）；再点 → 取消固定。关了系统的动画效果 → 只出现、不弹。
3031. 换强调色（设置 › 通用）→ 夹子跟着换色；固定的那张照旧深灰。
3032. 右键菜单：截图「改标注 / 拷贝 / 存储 / 共享… / 钉图 / 在历史里看 ｜（两张以上）全部存储 ｜ 固定 / 取下 ｜ 从历史里删掉」；录屏多「转成 GIF / 压缩」，压缩出来的那段没有「压缩」。
3033. 共享…、全部存储、从历史里删掉、在历史里看 照旧（回归 PLAN-v35 的 2610–2639）。
3034. 晾衣绳收着时鼠标停到屏幕最上沿 0.3 秒 → 一根绳子连着卡片从屏幕顶上**掉**下来（越掉越快），到位那一下整根往下一沉再弹回、挂着的卡左右交替晃一下；
      移开 0.4 秒 → 往上滑回屏幕顶上面（不是一下没了）。绳子两头从屏幕顶边伸出来、中间往下垂，正中断开一段；靠中间的卡比靠边的低。
3035. 截一张挂上去 → 新卡直接出现、摆两三下停住（一秒多），它那儿的绳子往下一砸再弹回；挂满了再截 → 最旧的那张往下坠、淡掉，那儿往上一弹，别的沿绳子滑过去补位、被带着晃一点。
3036. 点 ✕ 取下一张 → 往下坠、淡掉，旁边的滑过来补位。
3037. 两块屏、副屏在主屏上面 → 主屏的晾衣绳照样掉下来 / 滑回去，没有一截露在副屏上（卡片裁到工作区里）。
3038. 系统设置 › 辅助功能 › 视觉效果 关掉动画效果 → 不掉、不滑、不砸，直接出现 / 消失。
3039. 晾衣绳静下来以后看任务管理器里 Kitty Tools 的 CPU → 回到 0 附近。

### 角落缩略图（R219，R222 的那几样）
3040. 截一张（落点「角落的缩略图」）→ 两指在卡片上往右滑 → 卡片跟着手走；往左滑 → 走一点就拉不动了（有阻力）；松手：滑得远或快 → 接着往右滑出屏；轻轻一碰 → 弹回原位（略冲一点）。**方向反了记下来**。
3041. 弹回的半路上再滑 → 从它当时的位置接着跟，不跳回原位。
3042. 连截三张 → 新的落在右下角时上面那几张从下往上一张接一张被推上去（不是一起跳）；关掉中间那张 → 它往右滑出屏，上面的一张接一张落回来。
3043. 卡片停 6 秒到点 → 往右滑出屏（0.28 秒），不是一下没了；关了动画效果 → 直接没。
3044. 悬停一张截图卡 → 中间「拷贝 / 存储 / 改标注」，左上关闭、右下钉图（「钉图」），右上一枚强调色的 ✓；按「存储」→ 右上换成文件夹 + 存到的文件夹名，左下多一颗「在资源管理器中显示」。
      卡片很矮（截一条窄长的）→ 中间只剩图标的圆。
3045. 录屏卡悬停 → 中间「拷贝 / 转成 GIF」、右下「压缩」、左下文件夹；录音卡、GIF 卡中间只有「拷贝」；右键顺序照 §1 第 8 条下面那张表，「移到回收站」是红字、单独一组。

### 体检第 3 批（R220）
3046. 设置 › 翻译 开着「把译文直接盖回截图上」，截图翻译快捷键框一块字多的区域 → 扫光还在走时拖选区的边 → 扫光停下；松手后点工具栏「翻译」→ 照常翻新的选区。
3047. 同上，正在翻时在选区外拖出一个新框 → 松手后自动翻新的那块。
3048. 同上，正在翻时在选区外轻轻点一下（太小算误触）→ 选区退回原来那块，接着翻。
3049. 截图翻译框一块纯色区域 → 遮罩顶上写「没有识别到文字」（不是「识别失败」）；Esc 取消不说话。
3050. 设置 › 翻译 只留一个要密钥的服务、把密钥改错（或断网）→ 截图翻译框一块有好几段字的区域 → 报错比原来快（不再合批失败后逐段又请求一遍）。
3051. 两块屏：截图历史里双击一张进改标注、画一笔不出图；在另一块屏的截图历史里双击另一张 → 不换，画了一笔的那个遮罩还在，提示「先完成或放弃正在标的那张」。一笔没画的再双击另一张 → 换成另一张。
3052. 历史里双击一张长截图进长图标注、画一笔；再长截图拼完按 A → 不换，提示「先完成或放弃正在标的那张 / 这张图在截图历史里，可以在那里改标注」，历史里有这张长图。
3053. 同 3052，先关掉「保留截图历史」→ 提示写「这张图已存为「截图 ….png」」，点「在资源管理器中显示」找得到。

### 托盘菜单开着时按截图键（R221）
3054. 右键托盘图标打开菜单（展开一个子菜单），菜单开着时按截图快捷键 → 冻结帧里有这个菜单；遮罩出来时菜单已经收了，能正常框选；单击菜单那一块截下来，Enter 拷贝后粘到别处看得到菜单的字。**菜单开着时按了没反应、收起才出遮罩的话记下来**（WM_HOTKEY 没派）。
3055. 同上换成识字、截图翻译、截取上次区域 → 冻结帧里都有菜单、之后菜单不残留。
3056. 从托盘菜单里点「截图」（不是按快捷键）→ 冻结帧里没有菜单的淡出残影（同原来）。
3057. 设置窗里点开一个下拉框，开着时按截图快捷键 → 下拉框在冻结帧里，遮罩出来后下拉框收了。

### 样式对齐（R222）——每条都对着 mac 的截图看
3058. 截图遮罩：还没框时整屏压得很浅（0.18），停到窗口上 / 框出选区后四周压深（0.45）；十字准线浅一些。
3059. 工具栏两段：圆角明显（16）、平的深色底、外面一圈细黑边；悬停按钮出圆角 12 的浅白底；撤销 / 重做没东西可撤时变淡；浅色主题下也是深色的悬停。
3060. 当前工具的底块：圆角 12、强调色（换强调色跟着换，原来一直是品牌粉的地方也跟着换）；存储和 ▾ 挨在一起、▾ 小一号偏灰；拷贝 ✓ 在黄 / 橙 / 绿强调色上是黑勾。
3061. 样式托盘离屏幕边至少 10；色点的描边更细。
3062. 钉图：四角圆角；悬停 0.3 秒右上出四颗分开的小圆钮（缩小、放大、透明度、关闭），淡入；钉图窄于 118 只剩透明度、关闭；钉一张很小的图（小于 64 × 34）不出圆钮。
3063. 钉图滚轮缩放：以鼠标所在那一点为中心放大缩小，一格比原来小一点；正中出「125%」这样的小 HUD，停手 0.7 秒淡掉；缩到很小时宽高不小于 24。
3064. 钉图 Alt + 滚轮 → 一格 5%，正中出「透明度 80%」；右上的透明度钮 → 浮层里一行：滑块 + 右边「N%」，按 1% 走。
3065. 钉图上选一段字右键 → 「拷贝 / 翻译「…」/ 用 X 搜索 / 查询「…」/ 全选文字 ｜ 拷贝图像 / 识字并拷贝 …」。
3066. 截图历史：卡片圆角 10、图完整地放在卡里（不裁）、非截图的角标是胶囊、选中只有一圈强调色描边；卡片下面一行时间；组和组之间空得多一些，组标题小一号、往里缩一点。
3067. 截图历史里录屏那条的操作：「转成 GIF」「压缩」（不带括号）；压缩出来的那条没有「压缩」。
3068. 长图标注：存储和 ▾ 挨着；最右边是强调色的 ✓ 圆（不再是「拷贝」两个字）。
3069. 晾衣绳卡片的角标、✕ 是半透明深色底、0.95 白字（同 3030）。
3070. 中英、浅深各截一套（`--ui-snapshots`），和这一版之前的对一遍，只有上面这些地方变了。

### 圆角副标题（R223）
3071. 设置 › 截图「截图圆角」：截图 › 高级 里「窗口截图带阴影」开着时副标题是「拖出来的框和截图用它，整扇窗口按自己的」，关掉后换回「框选的框和截出来的图都是这个圆角」；英文一行放得下。

3072. **大图不卡**：4K / 5K 整屏框满按 Enter 连着来五六次，再来一张画了标注的、一张长截图 → 新卡出现、别的卡补位滑过去、那儿砸下去都不顿；挂上马上拖到桌面 → 拖得出来。
3073. 截一张（拷贝）挂上去 → 这张卡右上弹出强调色的 ✓，1 秒多后淡掉；按「存储」的截一张 → 弹的是文件夹 + 文件夹名；鼠标停到卡上 → 角标让开、出 ✕。录屏挂上去没有角标。
3074. 空格开着大图，点大图外面（桌面、别的窗口、另一张卡）→ 大图收起；很快地点一下也收。
3075. 指针停在一张卡上、手在键盘上一直打字（另一个程序有焦点）→ 打的空格、退格照常进那个程序，卡片不被取下；停手一秒以后按空格 → 出大图。
      指针在卡上一直轻轻晃（不打字）→ 半秒后照样拿到键（鼠标移动不算打字）；设置窗开着、在设置窗里打字时停到卡上 → 不拿键。
3076. 换屏：两块屏左右排，晾衣绳在左屏出着，鼠标顶到右屏最上沿 → 晾衣绳直接出现在右屏（不再掉一次）。任务栏挪到屏幕顶上 → 出来 / 收起时卡片、绳子不盖在任务栏上露出来。

### 复查后补的（编号用尽，3077–3079 分小项）
3077. 晾衣绳（R217 R218）：
  a. 单击一张卡拷贝 → 卡片左右轻晃一下（一边一次），提示「已复制」马上出来；摆着时双击照样进改标注。
  b. 摆着的卡看起来是转着的（不是正方的小窗），四周没有直角的边露出来；停下来那一下不跳。
  c. 夹子：整只露在卡片上面（夹腿、银色弹簧圈、弹簧臂、往右下一点影），绳子从夹子中间穿过；不同卡夹子高低、左右不一样；换强调色夹子跟着换。
  d. 浅色外观绳子是深色的线、深色外观是浅色的线，底下有一道淡影。
  e. 截图（Win+Shift+S / 本程序截图）时晾衣绳出着 → 冻结帧里没有绳子；录屏时 → 绳子、夹子藏起来，卡片照旧，录出来的视频里都没有；停止录屏后绳子回来。
  f. 挂上来那张的 ✓ / 文件夹角标跟着卡片一起摆，摆完 1 秒多淡掉；存到「桌面」的中文系统写「桌面」。
  g. 把一张拖进同一块盘的文件夹 → 取下（不管资源管理器报的是不是移动）；拖进另一块盘 → 卡片留着。
  h. 长图标注窗口开着时鼠标顶到屏幕最上沿 → 晾衣绳不出来。
  i. 讲述人：停到卡上读「截图，下午 3:20 · 1920 × 1080 · Edge」这样；Shift+F10 弹右键那一套。
  j. 新卡建在缩放不同的另一块屏上（150% 和 100%）→ 卡片大小对，不用等下一次出来。
  k. 指针停在卡上按划词翻译 → 取到的是前台程序选中的字，不是截图。
3078. 角落缩略图、钉图（R219 R222）：
  a. 角落卡出来不抢前台（前台程序的输入框光标还在）；Alt+F4 关它不报错。
  b. 两指横扫一半手滑出卡片，卡片还跟着走到底；鼠标倾斜轮 / 拇指轮不触发；系统里把触控板滚动方向翻过来，卡片照样跟着手指。
  c. 转 GIF / 压缩时卡片不走、完了 2.5 秒后走；转着时关掉卡片 → 那次转换取消。
  d. 双击没存过的截图卡 → 先存进截图文件夹、角标换成文件夹，打开的是存好的那份。
  e. 两块屏各截几张 → 各自右下角各叠各的、每块最多 3 张。
  f. 讲述人读角落卡「截图缩略图」「录屏，1 分 5 秒」，能走到每个动作；讲述人开着时卡片不自己走。
  g. 钉图钉上不抢前台；指针停 0.3 秒后 Esc / Ctrl+C 才起作用；拿着键时打一个钉图不认的键 → 键还回去。
  h. 钉图拖到缩放不同的屏上再滚轮 → 大小不跳；Alt + 触控板慢慢滑 → 透明度一点点变。
  i. 带阴影的单扇窗口截图按 T 钉上 → 窗口本体 + 系统阴影，不压扁、四周没有黑边；Ctrl+C 拷出来的是带阴影的整张。长截图从历史里再钉 → 按比例、太高缩到可见区九成。
  j. 钉图右键（认出了字、没选中）有「全选文字」；「透明度 N%…」浮层出在点的地方；讲述人读「钉图」「宽 × 高 点，透明度 N%」，钉上时念「已钉到屏幕」。
3079. 截图历史、遮罩、托盘（R216 R220–R222）：
  a. 正在搜、后台补字时网格不闪，开着的右键菜单、焦点不丢；搜一个词只有命中那张高、其余顶对齐；拉宽窗口卡片均匀散开，↑↓ 一次跳一行。
  b. 关掉「保留截图历史」后打开历史 → 「截图历史已关闭」+「打开设置」能跳过去。
  c. 晾衣绳 / 历史单击拷贝一张长截图 → 「已复制」马上出来，粘进画图、Word 正常；拷完马上退出 Kitty 再粘也行；剪贴板历史没多记一条。
  d. 卸掉识字语言后历史不被记成「识不成」，装回来截一张接着补。
  e. 开「窗口截图带阴影」：悬停普通窗口洞和框是 8 圆角、最大化窗口直角；录屏框选全是直角。
  f. 剪贴板面板开着时按截图 → 冻结帧里有面板，能悬停选中它；按识字时面板先收。
  g. 托盘菜单开着按启动器快捷键 → 菜单先收、启动器出来能打字；之后点托盘图标有反应；托盘菜单开着时截的图，历史里的来源是菜单打开前在用的程序。
  h. 工具栏：选中工具粉底白图标，黄色强调色时黑图标；拷贝圆钮悬停没有灰圈；系统里关掉「透明效果」后栏变成平的深色、开着时是半透明的毛玻璃；高对比度开着时内圈描边变粗变亮。
  i. 长图标注：背后是刚才的桌面压暗（不是一块深灰）。

## 5. 更新日志建议（type 只用 feat / fix / perf / ui，中英两份）

```json
{ "type": "feat", "scope": "截图", "text": "截图历史能搜图里的字：截图和长截图在空闲时在本机识字，旧的也慢慢补上，搜到的卡片下露一行摘录",
  "textEn": "Screenshot History can search text inside images: screenshots and scrolling captures are read on your PC while it’s idle, older ones too, and matches show a snippet under the card" },
{ "type": "feat", "scope": "截图", "text": "晾衣绳重做：屏幕顶上一根绳子，截图用弹簧夹沿着绳子的弧度挂；挂上时摆一下、拷贝时轻晃，取下、补位都是弹簧；右键能「固定」，拖进文件夹就取下，指针停在卡上按空格看大图、Backspace 取下、Ctrl+Z 挂回；挂着的重新打开、更新后还在，单击马上拷贝",
  "textEn": "The Clothesline is rebuilt: a line across the top of the screen with screenshots clipped along its curve; cards swing when hung and when copied, and taking down and reflowing use springs; right-click to Keep on Line, drag a card into a folder to take it off, and while hovering press Space for a large preview, Backspace to take it off and Ctrl+Z to hang it back; cards stay after you reopen or update the app, and a click copies right away" },
{ "type": "ui", "scope": "截图", "text": "角落缩略图跟着两指横扫甩走、弹回，被新截图一张张撞上去，收走时滑出屏幕",
  "textEn": "Corner thumbnails fly off with a two-finger swipe or spring back, get nudged up one by one by new screenshots, and slide off the screen when they go" },
{ "type": "fix", "scope": "截图", "text": "托盘菜单开着时按截图、识字、截图翻译的快捷键，截得到菜单",
  "textEn": "Screenshot, Recognize Text and Screenshot Translate shortcuts pressed while the tray menu is open now capture the menu" },
{ "type": "fix", "scope": "截图", "text": "截图翻译中途改了选区会停掉正在翻的那次、新选区照常自动翻；没认出字说「没有识别到文字」；服务出错时不再白等一遍；正在改的标注不会被另一张顶掉，长截图按 A 没开成时也不丢",
  "textEn": "Changing the selection during Screenshot Translate stops that translation and the new selection translates as usual; “No text recognized” when there’s no text; service errors no longer wait for a second round; an image you’re annotating isn’t replaced by another, and a scrolling capture that couldn’t open for annotation is kept" },
{ "type": "ui", "scope": "截图", "text": "截图工具栏、钉图、角落缩略图、截图历史、长图标注的样子照 Mac 版对齐：圆角、底色、按钮、角标；截图的强调色跟着设置里选的走；钉图滚轮以鼠标为中心缩放、正中显示倍数",
  "textEn": "The screenshot toolbar, pins, corner thumbnails, Screenshot History and long-image annotation now match the Mac version: corners, fills, buttons and badges; screenshot accents follow your chosen accent color; pins zoom around the pointer and show the zoom level" }
```

summary 里可以加一句：「截图历史能搜图里的字，晾衣绳重做」。

## 6. `MAC-DIFF.md` 要改的

**删掉 / 改成照 mac 了**：
- 第 80 行「截图圆角」的「两边默认不一样，不进设置同步」：mac 2026-11-27 也改成默认直角了（审查代理查的），默认已一样；进不进同步主会话定（这一版没动同步表）。
- 第 112 行「悬停窗口本来只描边」、第 113–114 行放大镜整条、第 311 行托盘夹在屏内：**这一版没改完**，照 §1.2 第 1 条做完后删。
- 第 314 行钉图：「一格 10%」「不出中央 HUD」「以中心缩放」**和现在代码相反了**（复查 A28；滚轮以鼠标为中心、×1.083、出中央 HUD，照 mac）：主会话并的时候改，
  只留「透明度是 Alt + 滚轮（Ctrl + 滚轮在 Windows 上是缩放）」。
- 第 386–391 行晾衣绳：「没有绳子」「排成一条直线、不垂不歪、不晃」「夹子……没有弹簧那道弧」**都删掉**（复查 C1 C2 照 mac 做了），只留下面「要加的」第 1 条；
  「拖到回收站不取下」**删掉**（§2 第 5 条）；「压缩出来的录屏照样有压缩」**删掉**（照 mac 了）；「收着时小窗留着」留着。
- 第 391 行截图历史那一半（压缩版照样有压缩）**删掉**。
- 第 148 行「完成」已经做了，删掉。

**要加的**（每条写明为什么做不到）：
1. **晾衣绳**：静止时卡片不歪（mac ±1° + 夹子偏带的垂）、悬停不抬起不加深影——静止时每张卡是一扇不透明的 DWM 小窗，窗口转不了、不能逐帧改大小，阴影是 DWM 画的；
   绳子、夹子、摆、取下的淡出画在卡片上面的分层窗口里（照 mac 做了），摆着时卡片四个角转出去的那一点点不到。录屏时没有绳子、夹子，卡片不摆
   （分层窗口设「不进录屏」在用户机器上连屏幕上都不显示）。截完图不从选区飞过来（Windows 截图 0.1.0 起不飞，§8 Q1；2026-12-15 用户改定照 mac 飞，见 Q1）。
2. **晾衣绳的大图**：摆在卡片下面那一块、不从卡片长出来 / 缩回（mac zoom / unzoom，要逐帧改窗口大小）；只淡入 + 落 8。录屏、录音用系统播放器放（mac 是 Quick Look）。
3. **截图历史识字**：进程内识（没有 mac 的识字子进程）。
4. **角落缩略图横扫**：没有「松手」那一下，停 120 ms 算松手（§2 第 6 条；试 DirectManipulation 要真机）；拉过 50 点时没有触控板触感（Windows 精确式触控板没有给程序的触感接口，复查 A24）。
5. **钉图**：圆角是 DWM 的 8（mac 10 + 发丝线）；钉上不从 1.04 弹回、Ctrl+= / Ctrl+- / Ctrl+0 一下子到（逐帧改窗口大小 DWM 跟不上）；历史里再钉窗口截图带四周阴影边（历史没记是不是窗口截图）。
6. **截图工具栏**：窗口内亚克力（复查 C6），样子待真机对；透明效果关着时是平的。
7. **识字、截图翻译收面板**：截图、录屏照 mac 不收（复查 C5）；识字、截图翻译收没固定的（剪贴板面板读不到「固定着」，固定的也收）；Windows 面板一失去激活就自己收，截完面板不在了（mac 还开着）。
8. **晾衣绳 / 角落缩略图关了动画效果**：直接出现 / 消失（mac 淡入淡出 0.12 s）——窗口整体淡不了；角落卡关了动画效果时先把内容淡 0.2 s 再关。
9. **晾衣绳拖录制**：同一块盘做硬链接、许移动（mac 克隆）；另一块盘做不了硬链接，只许拷贝、卡片留着。
10. **晾衣绳 Esc**：mac 指针下没卡时不认 Esc；Windows 的 Esc 是临时全局热键，挂上了就吞，指针在两张卡之间按也收起。
11. **提示里放不了缩略图**（E11-9 那半、复查 C15 那半）：Notice 块 5 / 块 7 在改，加前导图等它们定了再用。
12. **读屏没有自定义动作**（WinUI 没有）：晾衣绳卡用上下文菜单键（Shift+F10）弹右键那一套；角落卡在卡下面放一排只有读屏看得见的按钮（复查 A11）。

## 7. 细节核对表（2026-12-11 用户「多注意每一个功能的细节」）

三个只读核对代理把这一块负责的每个 mac 提交从头到尾读了一遍 diff（不光看更新日志），用户碰得到的每个细节一行，对到 Windows 代码；审查方按表补了一轮。
一共 **332 行**：有 189、这一轮补上 46（「已补（本提交）」）、不适用 47、不跟 25、待核 18（要真机或量了才知道）、留着 3、缺 3（都是低优先的截图自检和单测，交核验时补）、没改 1（归 §1.2 遮罩样式那批）。
「不跟」的都写了原因，要进 MAC-DIFF 的已经收进 §6。
**复查（§7.2）之后**这 332 行是：有 185、已补 78（又补了 32）、不适用 34、不跟 14、待核 14、留着 3、缺 3、部分 1（E11-9：提示按钮补了、缩略图不跟）；
另加 §7.2 的 55 行（已补 51、部分 2、留着 1、交主会话 1；C2 已补但静止小歪不跟）。

- 行号：mac 按 `refs/heads/macos`；**Windows 按 `fa440980`（这一轮补之前），补过的行以状态那一栏写的为准**。缩写：A 组 mac 路径相对 `macos/KittyTools/`；B 组 C = `Clothesline.swift`、CV = `ClotheslineView.swift`、
  CL = `ClotheslineLayout.swift`、CM = `ClotheslineMotion.swift`、FC = `FlyCard.swift`，W-C = `KittyTools/Screenshot/Clothesline.cs`、W-Card = `ClotheslineCard.cs`、W-M / W-L = Core 的
  `ClotheslineMotion.cs` / `ClotheslineLayout.cs`、SF = `Screenshot/ShotFeedback.cs`；HT n = mac `HANDTEST.md`「晾衣绳重做」第 n 条，§14 = mac-overlay-panel §14。

#### A 组：截图历史搜字、体检第 3 批截图那半、菜单拍进截图、圆角副标题、钉图两条

#### 1. `75fdf28e` 截图历史搜图里的字（N2，只看截图历史那一半）

| # | 细节 | mac（文件:行） | Windows（文件:行） | 状态 |
|---|---|---|---|---|
| 1 | 库里存字：shots 加 `ocr_text`，NULL = 还没识，"" = 识过、没字；旧库补列，不升版本 | Screenshot/ShotHistory.swift:132, 142-143 | KittyTools.Core/Schema.cs:170-175（第 12 步，升 user_version） | 有（Windows 走迁移步骤，等价） |
| 2 | 读库带上 ocr_text | ShotHistory.swift reload（`text: row.text(14)`） | KittyTools/Screenshot/ShotHistory.cs:575 | 有 |
| 3 | 识哪些：截图、长截图；录屏 / 录音 / GIF 不识（封面里的字搜不到） | ShotHistory.swift:646 | KittyTools.Core/ShotHistoryRules.cs:555 | 有 |
| 4 | 存的字封顶 4096（长截图后面的搜不到，ponytail） | Clipboard/OCR.swift:18, 25 | ShotHistoryRules.cs:552-562 | 已补（复查 A23）：按字素切，不切开代理对 |
| 5 | 新记一条截图 / 长截图 → 排一轮补字 | ShotHistory.swift:783 | ShotHistory.cs:542-545 | 有 |
| 6 | 启动时排一轮（旧的、上次没识完的也补） | App/AppDelegate+Lifecycle.swift:455 | ShotHistory.cs:96（构造时） | 有 |
| 7 | 运行中把截图功能打开时排一轮 | AppDelegate+Lifecycle.swift:455（`turnedOn.contains(.screenshot)`） | 没有（Shell/ShellRuntime.cs:1313 `ApplyFeatures` 不调；ReadNextText 在功能关着时 return、不再排） | 已补（本提交）：ShellRuntime.ApplyFeatures 打开截图时 ScheduleText |
| 8 | 闲下来 5 秒才识一条，不闲就再等 5 秒 | App/AppDelegate.swift:1312-1321（`Memory.IdleTimer`） | ShotHistory.cs:583-595, 629-633 | 有 |
| 9 | 闲的条件：没在框选 | AppDelegate.swift:1315（`isCapturing`） | ShotHistory.cs:601（`ScreenshotSession.IsActive`） | 有 |
| 10 | 闲的条件：没在长截图 | 同上 | ShotHistory.cs:601（`ScrollingCapture.Active`） | 有 |
| 11 | 闲的条件：没在录屏 | AppDelegate.swift:1316（`recorder == nil`） | ShotHistory.cs:601（`RecordingHost.IsRecording`） | 有 |
| 12 | 闲的条件：没在录音（开录以后；待录不算） | AppDelegate.swift:1317（`audioRecorder?.isStarted != true`） | 没有（Idle 不看 `AudioHost.IsRecording`，Recording/AudioHost.cs:19） | 已补（本提交）：Idle 加 AudioHost.IsRecording |
| 13 | 闲的条件：低电量模式开着不识，关了过几秒接着补 | AppDelegate.swift:1317 | ShotHistory.cs:603-614（EnergySaverStatus.On） | 有 |
| 14 | 闲的条件：剪贴板后台识字正在跑时先让一轮（两边不同时识） | AppDelegate.swift:1318（`!clipboardStore.isRecognizing`） | 没有（Clipboard/OcrQueue.cs:18 `_running` 是私有的，Idle 不看） | 已补（本提交）：Idle 加 OcrQueue.Running |
| 15 | 闲的条件：主面板（启动器 / 剪贴板 / 翻译浮窗 / 全部便签）都收着 | AppDelegate.swift:622-629 | 没看 | 已补（复查 C14）：启动器 / 剪贴板、翻译浮窗、主界面都收着才识 |
| 16 | 一次只识一条、新的在前（刚截的先能搜） | ShotHistory.swift:658-668 | ShotHistory.cs:617, 624 | 有 |
| 17 | 识完还有没识的就再排一轮 | ShotHistory.swift:687 | ShotHistory.cs:666-669 | 有 |
| 18 | 识字方式：本 App 子进程、.utility、子进程不成不退回主进程 | Clipboard/OCR.swift:798-823（`fallback: false`） | 进程内 Windows.Media.Ocr、线程池（ShotHistory.cs:641, 692-725） | 不跟（§2.1） |
| 19 | 长截图识整张 | 子进程识整张 | 只认最上面 `OcrEngine.MaxImageDimension` 一段；比上限宽的整张等比缩（ShotHistory.cs:706-716） | 已补（复查 C9）：按段解码（一段 2000 行），逐段识、攒够 4096 字停 |
| 20 | 识不成的这次运行不再试，下次启动再试 | ShotHistory.swift:653, 685 | ShotHistory.cs:122, 662 | 有；没装识字组件时停下、不记（复查 B11） |
| 21 | 「保留截图历史」关着 / 截图功能关着：不识不补；打开历史后从下一次截图起接着补 | ShotHistory.swift:667（`isOn`）；HANDTEST 74 | ShotHistory.cs:103（IsOn = 设置 && 功能）, 624 | 有 |
| 22 | 原图换过（马赛克打进原图、裁过）→ 字作废、排着重识；写完原图那一刻就作废（中途又改一回也照样作废） | ShotHistory.swift:255, 299, 346-349, 692-699 | ShotHistory.cs:376-386（写完原图后 OnUi → ForgetText）, 674-685 | 有 |
| 23 | 识的这一会儿原图换了 / 整条删了 → 这次结果不要 | ShotHistory.swift:670-673 | ShotHistory.cs:637, 653 | 有 |
| 24 | 删一条 / 清空历史 → 字跟着没、搜不到；失败记录清掉 | ShotHistory.swift:715 | ShotHistory.cs:464-481 | 有 |
| 25 | 和剪贴板里同一张图各识各的 | HANDTEST 75 | Clipboard/OcrQueue.cs 各自 | 有 |
| 26 | 搜索框提示：「搜来源、种类、文件名、图里的字」/「Search source, type, file name or text in image」 | Screenshot/ShotHistoryView.swift:55；xcstrings | Screenshot/ShotHistoryWindow.cs:112；Core/L10n/L10nTable.Capture.cs:340 | 有 |
| 27 | 搜索按空白切词，每个词都要命中，各词可落在不同字段（「Safari 发票」） | Screenshot/ShotHistoryWindow.swift:126-146 | ShotHistoryRules.cs:569-586；ShotHistoryWindow.cs:358-393 | 有 |
| 28 | 图里的字比较口径：不分大小写、全半角、变音符号 | Clipboard/Search.swift:19-25 | Core/Search.cs:17-32 | 有 |
| 29 | 其它字段口径：只不分大小写（全角「ＩＮＶＯＩＣＥ」不认来源） | ShotHistoryWindow.swift:136-141 | ShotHistoryRules.cs:573（OrdinalIgnoreCase） | 有 |
| 30 | 搜的字段：来源、种类（界面语言 + 中文原名）、存下的文件名、图里的字 | ShotHistoryWindow.swift:136-142 | ShotHistoryWindow.cs:377-386：另外多搜日期（今天 / 昨天 / M 月 d 日、yyyy-MM-dd HH:mm）和录制的文件名（`SavedPath ?? FilePath`） | 已补（复查 C14）：去掉日期；录制的文件名照旧多搜 |
| 31 | 识出来的字跨行的两个词也找得到（「订单摘要 发票号」） | ShotHistoryWindow.swift:142（折叠整段） | 同（FoldBytes 整段） | 有 |
| 32 | 图里的字折叠字节按编号缓存，字变了重折（打字不卡） | ShotHistoryWindow.swift:94-104 | ShotHistoryWindow.cs:89-91, 335-350 | 有 |
| 33 | 摘录只在命中图里的字时出；只命中来源 / 文件名的不出；没在搜不出 | ShotHistoryWindow.swift:150-155 | ShotHistoryRules.cs:592-605；ShotHistoryWindow.cs:579-581 | 有 |
| 34 | 摘录起点：第一个命中词前 6 个字；换行并成空格；前面截掉补「…」；拉丁文字挪到词首（最多退 12 步，退不到挪到下一个词）；后面带到命中后 60 个字，交单行截断 | ShotHistoryWindow.swift:150-178 | ShotHistoryRules.cs:592-642 | 有（Windows 按 UTF-16 下标退 6 个，碰上 emoji 等代理对可能切半个；可忽略） |
| 35 | 摘录这一行：时间下面、11 号、次要色、一行、尾部「…」、宽 = 卡宽、上移 3 | ShotHistoryView.swift:498-506 | ShotHistoryWindow.cs:582-591 | 有 |
| 36 | 命中词黄底：每个词的每一处，systemYellow 0.35 | ShotHistoryView.swift:526-530；Clipboard/LensView.swift:64, 105-112 | ShotHistoryWindow.cs:594-602（#59FFCC00） | 已补（复查 C14）：浅 255,204,0、深 255,214,10 两档 |
| 37 | 网格顶对齐，只有命中的那张多一行 | ShotHistoryView.swift:154 | 在搜时每张都留出这一行（ShotHistoryWindow.cs:582） | 已补（复查 C8）：ShotGridPanel，只有命中的那张高 |
| 38 | 读屏：卡的名字后面接摘录 | ShotHistoryView.swift:519-522 | ShotHistoryWindow.cs:608-611；L10nTable.Capture.cs:341 | 已补（复查 C14）：种类，时间 · 尺寸 · 来源[，摘录] |
| 39 | 正在搜时新识出一条 → 结果跟着刷新 | ShotHistory.swift:98-103（revision） | ShotHistoryWindow.cs:326-332 | 已补（复查 A6）：只动那一格的摘录，原来不在、现在命中又落在这一页才重排 |
| 40 | 屏外截图自检 shot-history-text-*（命中 / 只命中来源，中英浅深） | KittyToolsTests/SnapshotProbeTests.swift（N2 那一段） | 没有（App/UiSnapshotProbe.cs 没这一张） | 缺（低，交核验时补）：UiSnapshotProbe 加截图历史在搜「发票 / invoice」和「Safari」的两张，中英浅深 |
| 41 | 单测：搜索和摘录 | KittyToolsTests/ShotHistoryTests.swift `searchesTextInImages` | KittyTools.Tests/ShotHistoryTests.cs:136-167 | 有（期望值逐条一样） |
| 42 | 单测：一次一条 / 失败与关着 / 原图换了作废 / 改写后又改一回 / 旧库补列 | ShotHistoryTests.swift 五个 | 没有 | 不适用（Windows 单测只测 Core） |
| 43 | `--ocr` 子进程允许 `shots/` | Clipboard/OCR.swift:729-740 | — | 不适用（没有子进程） |

#### 2. `45c3232b` 第七轮体检第 3 批截图那半（E6、E7、E11、E18、U9）

| # | 细节 | mac（文件:行） | Windows（文件:行） | 状态 |
|---|---|---|---|---|
| E6-1 | 就地翻译还在扫光时动了选区（拖边、挪、重新框、方向键）→ 当场停掉这次、扫光停 | Screenshot/SelectionView.swift:96-99；SelectionView+Output.swift:266-272 | Screenshot/SelectionOverlayWindow.Translate.cs:193-201, 157-178 | 有 |
| E6-2 | 停掉后顶上「翻译中… i/n」不留、不报错 | SelectionView+Output.swift:88（cancelled 直接 return） | Translate.cs:89, 120-123, 177（`_flash = null`） | 有 |
| E6-3 | 翻完那一刻已被停掉 → 不白合成 | App/AppDelegate+ShotText.swift:90（`checkCancellation`） | Screenshot/ScreenshotTranslator.cs:82 | 有 |
| E6-4 | ⌥S（截图翻译）停掉后重新框的那一下照常自动翻 | SelectionView+Mouse.swift（框完 autoTranslates） | SelectionOverlayWindow.cs:2884-2888 | 有 |
| E6-5 | 选区外误拖、太小又退回翻的那个选区 → ⌥S 时接着翻 | SelectionView+Mouse.swift:360-365 | SelectionOverlayWindow.cs:2865-2870；Translate.cs:148-155 | 有 |
| E6-6 | 每次按下鼠标清掉「被打断的那次」 | SelectionView+Mouse.swift:42 | SelectionOverlayWindow.cs:2213 | 有 |
| E6-7 | 停掉后点工具栏「翻译」→ 翻新的选区（工具栏翻译时不禁用） | SelectionView+Output.swift:67 | Translate.cs:40（只看 `_translating`） | 有 |
| E6-8 | 兜底：结果回来选区对不上不贴 | SelectionView+Output.swift:100-101 | Translate.cs:79-83 | 有（注释还写着「框选和工具栏这时本来不动」，过时） |
| E7 | 实况文本交回空、Vision 已准备好 → Vision 再认；没准备好照旧算没字 | AppDelegate+ShotText.swift:490-510 | — | 不适用（§1 #13：只有一个识字引擎） |
| E11-1 | 「改过」的口径：标注和打开时不一样、正在打字、裁过 | Screenshot/AnnotateOverlay.swift:425 | 截图遮罩 SelectionOverlayWindow.cs:378-379（标注、打字，**没算裁剪**：编辑历史时选区缩进原图就是裁）；长图标注 LongAnnotateWindow.cs:338（CanUndo ‖ 裁过，**没算正在打字**） | 已补（本提交）：RefusesEdit 把裁过（选区 ≠ 打开时那块）算改过；长图标注 IsChanged 算正打着的字 |
| E11-2 | 改过的不被第二个顶掉，提到前面、拿回键盘，正在输入的字接着打 | AnnotateOverlay.swift:217-220；AppDelegate+Screenshot.swift:430-435 | ScreenshotSession.cs:212-218（`Activate()`）；LongAnnotateWindow.cs:336-342 | 有（待核：Activate 后键盘焦点是不是回到正在打字的框） |
| E11-3 | 岛上「先完成或放弃正在标的那张」/「Finish or discard the image you’re annotating first」，警告色、没有副标题 | AppDelegate+Screenshot.swift:433；xcstrings | ScreenshotSession.cs:216；LongAnnotateWindow.cs:341；L10nTable.Capture.cs:345 | 有 |
| E11-4 | 一笔没改的 → 照旧换掉 | AppDelegate+Screenshot.swift:373-374 | ScreenshotSession.cs:221；LongAnnotateWindow.cs:345-346 | 有 |
| E11-5 | 历史窗口双击另一张走同一条 | App/AppDelegate.swift:1431-1438 | ShotHistoryWindow.cs:928-934 → StartEditing | 有 |
| E11-6 | 常驻缩略图「改标注」没开成 → 卡片留着 | Screenshot/ShotShelf.swift:640-644；AppDelegate+Lifecycle.swift:149 | Screenshot/ScreenshotCard.cs:727-728 先 `CloseNow()` 再 `StartEditing`，卡片已经没了 | 已补（本提交）：ScreenshotCard.EditAnnotations 先问 ScreenshotSession.RefusesEdit，被拒卡片留着 |
| E11-7 | 缩略图那条、历史关着（没记成）时没开成 → 存进快速保存目录、说一声 | AppDelegate+Lifecycle.swift:162-164 | Windows 的卡片不在历史里本来就不能改标注（ScreenshotCard.cs:721-724「还没记进截图历史」） | 已补（复查 C7）：历史没记成也对着这张图开（长图标注窗口） |
| E11-8 | 长截图拼完按 A 没开成、在历史里 → 「先完成或放弃正在标的那张」+「这张图在截图历史里，可以在那里改标注」 | AppDelegate+Screenshot.swift:260-263, 440-441 | ScreenshotSession.cs:998-1004；L10nTable.Capture.cs:346 | 有 |
| E11-9 | 同上、不在历史 → 存进快速保存目录，「这张图已存为「X」」，提示带那张图的缩略图和文件 | AppDelegate+Screenshot.swift:442-446 | ScreenshotSession.cs:1006-1010（按钮「在资源管理器中显示」；**没有缩略图**，Shell/Notice.cs:666 的 Show 不收图） | 提示里加「打开」+「在资源管理器中显示」（复查 A27）；缩略图那半照旧不跟（§6 第 11 条） |
| E11-10 | 长图标注真打不开（异常）时的提示 | — | LongAnnotateWindow.cs:354-360 说「长图标注打不开」后也交 false，ScreenshotSession.cs:998 接着说「先完成或放弃…」盖掉它 | 已补（本提交）：LongAnnotateWindow.Open 交回 bool?，出错是 null、不再盖成「先完成…」 |
| E11-11 | 只有一扇编辑器：长图标注改过时再双击普通截图也不开 | mac 历史里改标注一律走 AnnotateOverlay | Windows 两套：StartEditing（ScreenshotSession.cs:212）只看截图遮罩，长图标注改过时照样开遮罩（长图那扇留着、不丢） | 已补（本提交）：RefusesEdit 也看长图标注那扇改没改过（两套编辑器一起算） |
| E11-12 | HANDTEST 25 的英文 / 中文 3 句 | xcstrings | L10nTable.Capture.cs:345-347 | 有 |
| E18-1 | 合批请求出错：试过的服务里有一家截断才逐段补；断网 / 密钥 / 服务报错 / 没译文直接报 | AppDelegate+ShotText.swift:211-246, 303-305 | ScreenshotTranslator.cs:204-227 | 有 |
| E18-2 | 截断不一定是最后一家：每家的错各记一个 | AppDelegate+ShotText.swift（`failed:` 回调） | ScreenshotTranslator.cs:240-273（`failures`） | 有 |
| E18-3 | 单测 `batchErrorsRetrySegmentsOnlyWhenTruncated` | KittyToolsTests/ScreenshotOverlayTests.swift | 没有（判断写在 App 里，`TranslateError` 在 KittyTools/Translate/TranslateHttp.cs:23、不在 Core） | 已补（复查 C15）：Core OverlayRetry.RetriesSegments + OverlayRetryTests（照 mac 6 个用例） |
| U9-1 | 遮罩顶上：识字出错「识别失败」/「Recognition failed」 | AppDelegate+ShotText.swift:78 | ScreenshotTranslator.cs:52-58；L10nTable.Mac.cs:4240 | 有 |
| U9-2 | 遮罩顶上：没认出字「没有识别到文字」/「No text recognized」（分段后为空也是这句） | AppDelegate+ShotText.swift:79, 83-86 | ScreenshotTranslator.cs:61-64, 76-79；L10nTable.Mac.cs:3445 | 有 |
| U9-3 | 取消了不说 | AppDelegate+ShotText.swift:80；SelectionView+Output.swift:88 | ScreenshotTranslator.cs:53, 60；Translate.cs:120-123 | 有 |
| U9-4 | 岛上另说一遍：出错「文字识别失败 / 请重试」（错误色），没字「没有识别到文字 / 可以把选区框大一些再试」（警告色）；HANDTEST 32「遮罩顶上和岛上都写」 | AppDelegate+ShotText.swift:84, 133, 139 | 没有：Translate.cs:128 定的「人还在截图页，只在遮罩顶上说一句」 | 已补（本提交）：ScreenshotTranslator 出错 / 没字两处另弹 NoticeHost（中英照 mac） |
| U9-5 | 没装识字组件 | — | ScreenshotTranslator.cs:42-45「没装可用的识字组件」 | 不适用（Windows 特有） |

#### 3. `2b023154` 截图、录屏拍得到本 App 开着的菜单

| # | 细节 | mac（文件:行） | Windows（文件:行） | 状态 |
|---|---|---|---|---|
| 1 | 哪些键算「先冻结」：截图、截取上次区域、截图翻译、识字、录屏 | Shell/HotKeyCenter.swift:732-735 | ScreenshotSession.Start 各模式（Capture / Ocr / Translate / Record）+ StartLast | 有 |
| 2 | 本 App 菜单开着时这几个键当场触发、菜单留着 | HotKeyCenter.swift:1746-1773 | 托盘菜单：WM_HOTKEY 在 `TrackPopupMenuEx` 的模态循环里派不派——没核；WinUI 弹出菜单不是模态循环 | 待核（真机，手测 3054） |
| 3 | 冻结帧里有菜单（含展开的子菜单） | Screenshot/ScreenCapture.swift:60-65, 236-247 | ScreenshotSession.cs:127-133（拍屏时菜单还开着） | 有 |
| 4 | 菜单能悬停出粉框、单击选中整个菜单、出图带圆角阴影 | ScreenCapture.swift:52-55（`isMenu` 进 Shot.windows） | Screenshot/WindowList.cs:24-60 会列到 #32768 菜单窗口，能悬停；但遮罩出来前菜单已收、句柄已销毁，开着「窗口截图带阴影」时 SelectionOverlayWindow.cs:403-408 按句柄单独抓它会失败，退回按矩形裁 | 待核（真机，手测 3054） |
| 5 | 冻结完再收菜单、等跟踪循环退出才出遮罩（遮罩要当 key、接鼠标） | HotKeyCenter.swift:1784-1788；AppDelegate+Screenshot.swift:534 | Shell/TrayMenu.cs:42-52, 109-119；ScreenshotSession.cs:167-180 | 有 |
| 6 | 托盘菜单收起后不把焦点还给通知区域（遮罩要拿前台） | — | TrayMenu.cs:94-99 | 有；复查 B10：接着做的没拿走前台时照样还 |
| 7 | 截取上次区域（不出遮罩）：冻结完直接收菜单 | 同一条 capture 路 | ScreenshotSession.cs:818-819 | 有 |
| 8 | 冻结失败 / 超时 / 出错（mac 还有没授权）也收菜单 | AppDelegate+Screenshot.swift:522-525, 534-541 | ScreenshotSession.cs:137-148（抓屏异常、一块屏都没抓到）、:812-816（StartLast 异常）直接 return，托盘菜单留着 | 已补（本提交）：Start 两处失败、StartLast 失败的 return 前 TrayMenu.Close() |
| 9 | 没开成截图（已经在截图、响一声）时菜单留着，再按别的键照常 | HotKeyCenter.swift:1769-1771 | ScreenshotSession.cs:112-117 直接 return，菜单留着 | 有 |
| 10 | 从菜单里点「截图」（不是按键）→ 冻结帧里没有菜单淡出的残影 | ScreenCapture.swift:236-240（没开着时菜单不留） | TrayMenu.cs（Item.Capture 等菜单淡完再开始） | 有（原来就有） |
| 11 | 遮罩里 Esc → 原来的窗口回到前台，菜单不会自己再弹出来 | HANDTEST 2 | 托盘菜单已销毁不会再弹；前台回到谁 | 待核（真机，手测 3055） |
| 12 | 延时截图数的时候点开菜单 → 数完冻结帧里有菜单，Esc 后不残留 | AppDelegate+Screenshot.swift:529 | Screenshot/DelayedShot.cs:85 → Start → CloseThen | 有 |
| 13 | 主界面格子上右键、剪贴板面板里右键一行的菜单也截得到（HANDTEST 3） | ScreenCapture.swift keptOwnWindows（面板留在冻结帧里） | ScreenshotSession.cs:120-122 拍屏前先 `OverlayHost.Hide` / `TranslateHost.Hide`，面板和它的右键菜单都不进冻结帧 | 已补（复查 C5）：截图、录屏不收面板、进冻结帧；识字、截图翻译照旧收；主界面那个待核 |
| 14 | 设置窗里的弹出菜单 / 右键菜单拍得进 | — | WinUI 弹出菜单，PLAN §1 #11「本来就进冻结帧」 | 有（待核：能不能悬停单选它） |
| 15 | 录屏时本 App 的菜单（含子菜单）录得进，出来那一下最多晚一两帧（开着时每 0.1 s 换过滤） | ScreenCapture.swift:257-264；Screenshot/ScreenRecorder.swift:1270-1296 | 录屏只排除设了 WDA 的几扇，菜单本来就录得进 | 有 |
| 16 | 开着「显示点按」时点菜单项的圈也在菜单上 | HANDTEST 5 | 块 5 的事 | 不适用（不归本块） |
| 17 | 录制边框、HUD、岛的耳朵、停止项照旧不进视频 | ScreenCapture.swift:250-256 | WDA 排除 | 有（原来就有） |
| 18 | 别的 App 的菜单冻结帧、录屏都有（回归） | HANDTEST 6 | 系统窗口，照拍 | 有 |
| 19 | 单测 `keptOwnWindows(menus:)`、`recordedOwnWindows` 带菜单；按需自检 `menusInEveryPath` | KittyToolsTests/ScreenshotTests.swift；SelfCaptureLiveTests.swift | 没有 | 不适用（没有对应的纯函数） |

#### 4. `1c391e59` 截图圆角的副标题

| # | 细节 | mac（文件:行） | Windows（文件:行） | 状态 |
|---|---|---|---|---|
| 1 | 「窗口截图带阴影」开着：「拖出来的框和截图用它，整扇窗口按自己的」/「Used for dragged areas; whole windows keep their own」 | Settings/ScreenshotTab.swift:164, 247-250；xcstrings | Settings/SettingsWindow.cs:3473-3475；Core/L10n/L10nTable.Settings.cs:791 | 有 |
| 2 | 关着：「框选的框和截出来的图都是这个圆角」/「Used by the selection frame and the screenshot itself」 | ScreenshotTab.swift:249 | SettingsWindow.cs:3475；L10nTable.Mac.cs:3204 | 有 |
| 3 | 拨了阴影开关副标题马上换 | SwiftUI 实时 | 页面建的时候读一次；阴影开关在「高级」子页，返回时 `OpenSubpage` → `BuildPage` 重建（Settings/SettingsWindow.Subpages.cs:38, 58） | 有（同步 / 导入改了它、页面开着时不换，小） |
| 4 | 数值标签 48 宽 + 一行（「Square」「24 pt」「24 点」不折行） | ScreenshotTab.swift:177-180 | Windows 是下拉框「直角 / 4 / 8 … 24」（SettingsWindow.cs:3472, 3476），不带「点 / pt」 | 不适用（控件不同，PLAN-v26 S4 定的） |
| 5 | 英文两句都一行放得下 | HANDTEST 3 | 卡片副标题 | 待核（英文截图） |
| 6 | 拖一个框：框是设置的圆角，截出来四角透明 | SelectionView+Drawing（cornerRadius） | SelectionOverlayWindow.cs:2026-2038, 418-424 | 有 |
| 7 | 悬停 / 单击整扇窗口、阴影开着：**框**照窗口自己的圆角画；阴影关着照设置的 | SelectionView+Drawing（selectionRadius） | SelectionOverlayWindow.cs:2031-2034 框一律按设置的圆角；出图（WindowShadowShot）才按窗口的 | 已补（复查 A9）：按窗口自己的圆角画，录屏一律 0 |
| 8 | 默认圆角 | mac 默认和系统窗口一样 | 默认直角（App/Settings.cs:416） | 不跟（PLAN-v26 D5 = A） |

#### 5. `0961da64` 钉图捏合、滚动经过 100% 不再卡住

| # | 细节 | mac（文件:行） | Windows（文件:行） | 状态 |
|---|---|---|---|---|
| 1 | 捏合缩放连续，经过 100% 不停、不响 | Screenshot/PinPanel.swift:711, 734-748 | Screenshot/PinWindow.cs:432-447, 486-506；Core/PinWheel.cs | 有（从没加过卡位；`_scale` 单独记、不从取整后的窗口宽反算，没有 1.00055 的问题） |
| 2 | 滚轮缩放同样连续 | PinPanel.swift:625 | PinWheel.cs（×e^(0.08·delta/120)） | 有 |
| 3 | 小幅度慢慢捏也一下下跟着变 | HANDTEST「截图三处回归」1 | 精确式触控板捏合到 WinUI 是不是 Ctrl + 小 delta 的滚轮 | 待核（HANDTEST 2306） |
| 4 | 正中百分比每一下都更新、0.7 s 后淡出 | PinPanel.swift:772-776 | PinWindow.cs:505, 515-548 | 有 |
| 5 | 范围：最小原大 10% 且宽高都不小于 24，最大 5 倍 | PinPanel.swift:739-741 | PinWindow.cs:490-493 | 有 |
| 6 | 滚轮 / 捏合以鼠标为中心，按键 / 菜单以钉图中心 | PinPanel.swift:743 | PinWindow.cs:446, 497-503 | 有 |
| 7 | ⌘+ / ⌘- / ⌘0 平滑缩放（settle；按住连发一下子到） | PinPanel.swift（5b C12） | PinWindow.cs:613-625 一下子到 | 不跟：Windows 按键缩放一下子到（逐帧改窗口大小 DWM 跟不上），§2 第 13 条（MAC-DIFF 第 314 行要改，复查 A28） |
| 8 | 「触控板触感」开关不再管钉图 | HANDTEST 7 | Windows 没有触感 | 不适用 |

#### 6. `6831e581` 带阴影的钉图按键缩放后圆钮落回窗口本体

| # | 细节 | mac（文件:行） | Windows（文件:行） | 状态 |
|---|---|---|---|---|
| 1 | 按键缩放后圆钮按这次要到的倍数算阴影留边，弹簧停下后贴在窗口本体右上角 | PinPanel.swift:758-776 | 按键缩放一下子到；圆钮是 XAML、贴整个客户区右上角（PinWindow.cs:154-161） | 不适用（PLAN §1 #10） |
| 2 | 前提：单击整扇窗口（带阴影）按 T 钉上，钉图按窗口本体 + 四周透明阴影摆、圆钮落在窗口本体上 | PinPanel.swift:300-320（第五轮 N1） | SelectionOverlayWindow.cs:403-408 出的是带 32 DIP 阴影边的图，:3127-3135 却按选区（不含阴影）的大小钉；PinWindow.cs:66 `Stretch.Fill` 把整张压进小一圈的窗口、透明处是黑底（PinWindow.cs:64），圆钮落在黑底阴影上。历史里再钉（ShotHistoryWindow.cs:1070-1075，`item.Frame` + 带阴影的图）同样 | 已补（复查 B5）：PinFrame.Restored 开窗口不压扁，只显示窗口本体；历史里再钉照旧带阴影边 |
| 3 | 单测 `shadowedPinKeepsItsControlsOnTheWindowAfterKeyZoom` | KittyToolsTests/PinLayoutTests.swift | 没有 | 不适用 |

#### B 组：晾衣绳重做的动作和样子

#### b489ebd7 晾衣绳重做第 1 批：弹簧动作、弹道交接、受重力掉下来

| 细节 | mac（文件:行） | Windows（文件:行） | 状态 |
|---|---|---|---|
| 绳子是一条静止的弧线（二次贝塞尔，垂度 `restSag = min(0.074·span+21, 0.25·span)`，弧度同旧版） | CL:123、§14 | 没有 | 已补（复查 C1）：Core RestSag / Drop，ClotheslineLayer 画两段（34 点，二次曲线连） |
| 卡片静止高度沿弧线走：一段的中间比两头低 restSag（1512 宽约低 67 点） | CL:180 plan 里 `ropeTop + sagging` | 没有：W-L:169 卡片上沿 = 错落 0…12，一条直线 | 已补（复查 C1）：Plan 里 RopeTop + Drop(夹子那一点) + hang |
| 每张卡是绕夹子的阻尼摆：周期 0.8 s、阻尼比 0.33（提交里 0.3） | CM:22–23 | 没有 | 已补（复查 C2）：角度弹簧 0.8 s / 0.33；摆着的一两秒快照画进分层窗口里转 |
| 接住时起摆：横向速度 ≥200 点/s 给满 12°，再慢给八成（提交里六成），初速按阻尼补 `firstPeak`；往左飞来往左摆 | CM:19–28、132–141 | 没有 | 已补（复查 C2）：不飞，走 velocity .zero 那条路（八成 9.6°、firstPeak） |
| 摆幅上限：离静止角最多 0.3 rad，顶到就清速度 | CM:30、235–241 | 没有 | 已补（复查 C2）：SwingLimit 0.3 |
| 静止小歪：±2°（c4fc7d0a 改成 ±1° + lean），不跟绳子坡度歪（原来两头歪 9°） | CL:86、116 | 没有 | 不跟：静止时卡片是不透明小窗、转不了，停在 0（§2 第 3 条、§6 第 1 条） |
| 落卡时绳子那儿鼓一个包：高斯 σ 95 × sin(πt) 包络、两端钉死、只动自己那一段 | CM:40、176–188 | W-M:16、152–175 | 有 |
| 包的弹簧：周期 0.5、阻尼 0.3，砸下去最多 10 | CM:39–42 | W-M:14–20 | 有 |
| 砸下去的力度 `blow = clamp(vy/300, 0.5, 1)`（飞过来的按速度；不飞的给 0.5） | CM:143 | W-M:127 固定 0.5 | 有（不飞 = mac 不飞那条路的 0.5） |
| 落卡那个包的位置 = 这张卡的夹子那一点（第 1 批是卡片中线，c4fc7d0a 起是夹子 x） | C:~728 `catchCard(id, at: x)`、C:521 `at: pin` | W-C:479 `Springs.Catch(id, rect.X, side)` → W-M:125–127 包在 **rect.X（卡片左边沿）** | 已补（本提交）：ClotheslineMotion.Catch(id, x, pin, segment)，包砸在夹子那一点 |
| 取下时那儿往上弹：砸下去的 0.6 倍 | CM:44、149–156 | W-M:23、131–135 | 有 |
| 取下那个包的位置 = 这张卡此刻的夹子 x（`motion.x(of:)`，活的） | C:541–543 | W-C:370 `place.Rest.X + place.Rest.Width / 2`（静止框的中线） | 已补（本提交）：Remove 里按卡片此刻的 x + 夹子那一截 |
| 收着时取下不弹（下次出来不重放） | C:540 `if shown != nil` | W-C:255、271 `falls: _shown`、368 | 有 |
| 挂满了挤掉最旧的：HT 3 要求「往下坠、淡掉，那儿往上一弹，别的滑过去」 | C:804 trimmed（代码里挤掉那张**没调 release**、也没包 withAnimation，待核 mac） | W-C:246–257 Trim → Remove(falls) → Release + 坠下 | 有（Windows 照 HT 3 做了；mac 代码和 HT 3 对不上，待核 mac 那边） |
| 绳子出来受重力掉：3600 点/s² | CM:46、225–233 | W-M:26、200–213 | 有 |
| 掉的起点：面板高 + 12（1512 宽约 215 点，落地约 0.35 s） | C:905 | W-L:89 `FallHeight = 92 + 8 + 12 + 8 = 120`（约 0.26 s） | 有（几何不同的换算：从工作区顶上藏着的地方掉） |
| 到位整根一沉：最多 10、周期 0.42、阻尼 0.28；`clamp(落地速度/1000, 0.5, 1)` | CM:47–49、252–255 | W-M:28–32、228–232 | 有 |
| 一沉的形状 `sinking·4t(1−t)`（段中间沉得多、两头不动） | CM:179 | W-M:161 | 有 |
| 到位时挂着的卡左右交替晃 2–3.5°（按编号取，实际约 1.3–2.3°） | CM:34、256–261 | 没有 | 已补（复查 C2）：Land 按 Fraction(id) 左右交替 |
| 换了位置沿绳子滑：周期 0.35、阻尼 0.9（glide 那么快、几乎不冲过头） | CM:51–52、230–232 | W-M:35–37、221–224 | 有 |
| 滑的时候横向加速度带着卡片晃（摆长 52、系数 0.04） | CM:36–37、233–234 | 没有 | 已补（复查 C2）：Coupling 0.04、Pivot 52 |
| 拷贝时那张轻晃 3°（实际约 2°），每次换一边 | CM:32、158；C:361 | 没有 | 已补（复查 C2）：Clothesline.Nudge，左右轮着，快照好了再起 |
| 积分：1/240 s 一小步、一帧最多补 1/20 s；按真过去的时间走 | CM:54–56、207–214 | W-M:40–42、185–196 | 有 |
| 帧的时刻：显示链接的 `targetTimestamp`（跟屏幕刷新，120 Hz 也逐帧） | C:1084 `advance` | W-C:605、622 `Environment.TickCount64`（GetTickCount64，粒度约 15.6 ms） | 已补（本提交）：逐帧、坠下、收起都改用 Stopwatch（角落缩略图同） |
| 全都静下来停表：阈值 sink 0.02/0.2、x 0.05/0.5、包 0.02/0.2 | CM:190–197、214 | W-M:178–180、195；W-C:663–666 | 有 |
| 收起一定停表、settle（摆到一半收起的不接着摆） | C:924、931 | W-C:576–584 HideWindows 才 Settle；滑走的 0.2 s 里包和滑还在算 | 有（滑走时还在算 0.2 s，看不出来） |
| 出来之前先都静在排好的位置上（收着时取下 / 换位置的不重放） | C:889–890 | W-C:486–489 comingOut 时每张 Snap；HideWindows 已 Settle | 有 |
| 收起：整块往上滑回，0.2 s 缓入（easeIn），滑完才藏，不淡 | C:939–957、CL:288 | W-C:563–566、644–655 `FallHeight·t²`、W-L:91 | 有（t² 近似 easeIn） |
| 还在往下掉时收起：从此刻的高度滑回去，不先跳到底 | C:928–929 | W-C:686 `y = … − Springs.Lifted − lift`（lift 从 0 起，连续） | 有 |
| 换屏跟过去：直接挪，**不再掉一次** | C:878、884–885 | W-C:785–789 `Hide(animated:false)` 后 `Present` → `_shown=false` → comingOut → W-C:512–515 又 `StartFalling` | 已补（本提交）：Present(falls: false) |
| 减弱动态效果：出来只淡入（0.12 s easeOut），收起直接藏 | C:891–899、934–937 | W-C:512、517–520、563 直接出现 / 消失 | 不跟：窗口整体淡不了（DWM 阴影还在）；写进 MAC-DIFF |
| 减弱动态效果：不掉不滑不砸、卡片在静止位置 | C:891、§14 | W-C:517–520 Settle、384 不坠 | 有 |
| 取下的卡往下坠 60、0.22 s、easeIn，**同时淡出** | CV:44–48、C:545、CL:82–83 | W-C:628–641 坠 60·t²、0.22 s，不淡 | 已补（复查 C10）：快照在分层窗口里坠、淡；拍不成（录屏开着）照旧挪小窗只坠 |
| 减弱动态效果时取下 | CV:48（mac 照样坠 + 淡，没看 reduce） | W-C:384 直接关 | 有（Windows 更贴「减弱时不动」） |
| 新挂上的卡怎么出现：飞过来的落到就在（插入 `.identity`，不淡）；不飞的（GIF、减弱、没封面的录制）在静止位置上摆一下出现 | CV:47、C:515–521 | W-Card:185 `Arrive` → `Motion.Appear` 淡入 0.12 s（不看 Reduced，Motion.cs:193） | 已补（复查 C2）：不淡入，在静止位置上摆一下出现（快照好了再起摆） |
| 新挂上那张那儿往下砸（绳子正出着时） | C:515–521（不飞的 `catchCard(velocity: .zero)`） | W-C:477–479 | 有（位置见上面「落卡那个包的位置」那行的 bug） |
| 绳子收着时挂上一张：mac 不飞那条路是先掉下来、同时这张也砸一下 | C:514–521（present 后 `shown != nil` 就 catchCard） | W-C:477 `!comingOut` 才 Catch，出来时只有掉 + 一沉 | 已补（本提交）：去掉 && !comingOut，掉下来的同时这张也砸一下 |
| 截图飞过来：弹道 0.55 s、冲过挂点 18 点、横向指数减速（k=4），落到那一帧 = 卡片静止位置、位置差 0，最后 35% 跟绳子起伏 | FC Toss / TossCardView、§14 | 没有 | 2026-12-15 补上（用户定 Q1 照 mac 飞）：Core `ShotTossPath` + `Screenshot/ShotToss.cs`，落到那一帧交给绳子（`Clothesline.TryHandOff`） |
| 飞行卡片头 0.18 s 长出圆角 / 阴影、0.45 s 缩到落地尺寸（cubic） | FC TossCardView | 没有 | 不跟（同上） |
| 绳子先下来等着飞来的那张（`prepare`），等不来按 pegHold 收 | C prepare、§14 | 没有 | 不适用（不飞；Windows 挂上那一刻才出来） |
| ✓ 角标交给绳子上这张卡弹：拷贝 = 22 圆 + ✓ 11 粗、存储 = 高 22 胶囊（文件夹 + 文件夹名 11 半粗，左右 8）；强调色底、onAccent 字、black 0.25 r3 y1 影；scale 0.4→1 + 淡入（pop 0.32/0.25），**停 1.3 s** 后 easeOut 0.12 s 淡掉 | CV:265–288、FC:553–598、C:200、CL:283 | 没有（SF:27 `Clothesline.Peg(png, origin)` 连 savedPath 都没传；角落缩略图有同款角标 ScreenshotCard.cs:581–642） | 已补（本提交）：ClotheslineCard.ShowResult（拷贝 ✓ / 存过文件夹名，0.4→1 pop，停 1.3 s 淡出，悬停让开）；复查 A20：文件夹名用资源管理器的名字、加投影；挂上要摆时直接出来、跟着摆，摆完再算 1.3 s |
| 角标没弹完绳子不收（最多等 8 s） | C:714、1199–1215、CL:284 | 没有 | 有：挂上亮 2.5 s（≥ 角标的 1.3 s） |
| 角标弹出时菜单栏图标弹一下 | C:200–203 `onShow` | 没有 | 不适用（托盘图标没有这种动画） |
| 历史编号在截图那一刻定好；落到时历史没记好先挂占位（飞过来那张图，没有鼠标和菜单） | C:184、693–711、CV:241–262 | W-C:152–162、196–225 等 `ShotHistory.IdFor(png)` 记好了才挂 | 不跟（不飞就没有「落到那一刻」；换做法：记好再挂） |
| 15 秒还记不上（写盘失败、复制没成）就取下 | CL:286、C:705–710 | W-C:220–222 15 s 不再等、什么都不挂 | 有（换做法；结果同 mac 最后的样子。小差别：这 15 s 里 mac 有张占位卡，Windows 什么都没有） |
| 编码 / 存储失败放弃这张（`abandon`） | C:683–690 | 没有单独的路：存不成就没有 PNG、没进历史，WhenRecorded 15 s 后放弃 | 有（换做法） |
| 飞着的卡占位置（两张同时飞不落到一处） | C incoming / nextSlot | 没有 | 不适用（不飞） |
| 每张卡挂哪一边第一次定下、取下不换边（原来按单双定、取下后全换边横穿） | CL:180 `sides`、C sides | W-L:121–177、W-C:45、468；W-T `SidesStayPutWhenACardLeaves` | 有 |
| 新卡挂到张数少的那一边，一样多挂左边 | CL:194 | W-L:142 | 有 |
| 挂上后先亮 2.5 s | CL:281 | W-L:75、W-C:239 | 有 |
| 面板高 = 垂度 + 动起来的余量 24 + … | CL:25、130 | W-C:505–506 `_cardsBottom` = 8 + 92 + 12（不含弹簧起伏） | 已补（复查 C1）：ClotheslineLayout.PanelHeight，分层窗口按它开 |
| 收起 / 掉下来的那一截不露到别的屏上 | mac 面板窗口裁掉 | W-C:512、563、587–588 `ScreenAbove` 只看这块屏顶边**正中**上面有没有屏 | 已补（复查 C11）：照样掉 / 滑，小窗裁到工作区顶边（SetWindowRgn），绳子在分层窗口外面 |
| 任务栏在顶上时 | — | W-C:675、W-L:89：卡片从 `Work.Top + 8 − 120` 起掉，收起滑到 Work.Top 上面 120 | 已补（复查 C11）：同上，裁到工作区顶边 |
| 静下来 CPU 回到 0（不能有常驻循环） | §14、HT 11 | W-C:663–666；看指针的定时器 100/150 ms 只在挂着东西时跑（W-C:16 ponytail） | 有 |
| 读屏：占位卡读种类名 | CV:258–259 | 没有占位卡 | 不适用 |
| 种类角标抽成 KindBadge（左下，10 半粗，左右 6 上下 2，HUD.fill 胶囊、白字，离边 6；悬停时让出来） | CV:226–238、131 | W-Card:67–90、214–217 | 已补（本提交）：去掉外圈描边、字纯白 |
| 规格里「摆」是写明的例外（bounce 超 0.25） | mac-whisker rule | — | 不适用 |
| 单测：弹簧、弹道、交接、占位、换边、占位置、放弃 | ClotheslineTests | W-T:181、256、278、303 有换边 / 包 / 掉 / 滑；弹道、占位、交接没有 | 有（能搬的都搬了；不飞的那几样不适用） |
| 每帧开销探针（挂 8 张中位 0.5 ms） | ClotheslineProbeTests | 没有 | 待核（R218：8 扇小窗每帧 AppWindow.Move 跟不跟手）；复查后多了每帧从显卡读回分层窗口（4K 约 6 MB） |

#### c5d7a93b 第 2 批：弹簧夹、悬停抬起、✕、绳子高光

| 细节 | mac（文件:行） | Windows（文件:行） | 状态 |
|---|---|---|---|
| 夹子换成弹簧夹：一片夹腿 + 一圈金属弹簧 + 弹簧臂 + 投影，绳子从后面穿过，整只露在卡片上面 | CV:293–、PegArt | W-Card:292–317 只画咬进卡片的那一截 | 已补（复查 C1）：ClotheslineLayer 照 PegArt 画整只（夹腿、弹簧圈、弹簧臂、投影），盖在卡片上面 |
| 夹腿咬进卡片的那一截的形状：宽约 6.3（夹腿 7.2 往下收窄）、深 6、下头收成圆头 | CV PegArt `leg`（y 6…12 那段）、capture | W-Card:31–33、297–299：10 × 12 的方块、下两角圆角 2 | 已补（复查 A21）：整只照 mac 画，咬进 6 |
| 夹腿颜色：强调色的**深色档** `Shot.accent`（不随浅深色变） | CV:~296 `Style.Shot.accent`、Style.swift:607 | W-Card:321 `Theme.AccentColor`（跟 app 浅 / 深变） | 已补（本提交）：Theme.Shot.Accent（深色那档） |
| 夹腿渐变：左亮右暗四段——0：强调色混 45% 白、0.35：强调色、0.75：混 15% 黑、1：混 40% 黑 | CV:384–386 | W-Card:324–327 两段：×1.12 → ×0.78（乘法，饱和的通道顶到 255） | 已补（本提交）：四段 0 / 0.35 / 0.75 / 1 |
| 一道竖高光：离左边 1.1（夹腿宽 7.2）、白 0.55、粗 0.55 | CV:403–404 | W-Card:307–314：1 宽、白 110/255≈0.43、离左 2.5（夹腿宽 10） | 已补（复查 A21）：x −2.5、0.55 宽、white 0.55 |
| 细边：black 0.18、0.35 pt | CV:399–401 | W-Card:304–305：black 64/255≈0.25、0.5 | 已补（复查 A21）：0.35 |
| 夹子往右下投影（0.7, 1.3）、模糊 2、black 0.35 | CV:376–378 | 没有 | 已补（复查 C1）：ShadowEffect，往右下 0.7 / 1.3、模糊 2、black 0.35 |
| 固定的那张夹子深灰 0.33/0.34/0.37（#54575E） | CL:46、capture | W-L:94、Theme:75、W-Card:321 | 有 |
| 强调色换了重画（PegArt 按颜色缓存） | CV PegArt.image、HT 14 | W-Card:303 只在建卡和 SetKept 时取色；`Theme.ApplyAccent`（Theme:533）不通知晾衣绳 | 已补：按颜色缓存（ClotheslineLayer.PegImage），收起时放掉 |
| 深浅色外观各看一眼：夹子不随外观变、卡片 HUD 一律深色 | HT 13 | W-Card:51 RequestedTheme Dark；夹子见上「深色档」那行 | 已补（本提交）：同夹腿颜色 |
| 绳子：1.5 pt 墨色 0.55 圆头 + 线宽 +1、下偏 2.5 的 black 0.16 影 + 上沿 0.5 pt、上偏 0.4 的白 0.35 高光 | CL:36–42、CV:56–75 | 没有 | 已补（复查 C1） |
| 悬停：以夹子那一点的顶边为轴放大 3% | CL:44、CV:140–143 | 没有 | 不跟（窗口不能逐帧改大小，PLAN-v42 §1 第 3 条、§6 第 1 条） |
| 悬停：多垫一层 black 0.14（cardShadow 0.28 × 0.5）/ r22 / y9 的影 | CV:139 | 没有 | 不跟（阴影是 DWM 的，同上） |
| 悬停不再压 black 0.35 蒙层 | CV:133–136 | W-Card:209 不压 | 有 |
| ✕：22 pt 圆钮、离角 6、HUD 底（填充皮肤、不换玻璃）、xmark 10 粗 | CL:79–80、CV:199–207 | W-Card:255–286（22、Margin 6、HudFill + 0.5 HudOutline、Glyphs.Close 10） | 有 |
| ✕ 出现：scale 0.6→1 + 淡入，glide(0.26, 0.10) | CV:135、148–150 | W-Card:219–225 scale 0.6→1 glide；透明度走 ScalarTransition 0.12 s（W-Card:275） | 有（透明度时长是 fadeIn 0.12，mac 跟着 glide，看不出） |
| ✕ 收起：缩回 0.6 + 淡出（同一个过渡反着走） | CV:135 transition 的 removal | W-Card:213 只淡、不缩 | 已补（本提交）：SetHover(false) 缩回 0.6 + 淡出 |
| 减弱动态效果：不放大、✕ 只淡入 | CV:113 `lifted`、capture | W-Card:219 Reduced 时只设透明度 | 有 |
| 左下种类角标悬停时让出来（跟着 glide 淡） | CV:131、HT 16 | W-Card:214–217 Collapsed（一下没） | 有（mac 是淡掉，Windows 直接收；差别小） |
| ✕ 的提示条 | mac 没有（✕ 旁白隐藏，动作在 accessibilityActions） | W-Card:282–283 名字「取下」+ ToolTip「取下（还在截图历史里）」，英文 L10nTable.Capture.cs:217 有 | 留着：Windows 的圆钮都有悬停提示 |
| 占位卡同一只夹子 | CV:256 | 没有占位卡 | 不适用 |

#### c4fc7d0a 夹子左右、高低按编号散开，卡片错落着挂

| 细节 | mac（文件:行） | Windows（文件:行） | 状态 |
|---|---|---|---|
| 编号打散 FNV-1a（种子 0x9E3779B97F4A7C15、乘子 0x100000001B3，按 uuid 的 RFC 字节序），同一张每次一样 | CL:96–103 | W-L:203–216（GUID 按 bigEndian 写字节；认不出按 UTF-8） | 有 |
| 夹子左右：离正中 ±22% 宽，`(scatter/1000 % 1000 / 1000 − 0.5)·2·0.22` | CL:88、105–107 | W-L:78、219 | 有 |
| 夹子偏一边，另一头往下垂（lean 0.16，最多约 2°）；小歪改成 ±1°；最多 ±3° | CL:86–93、116–118 | 没有 | 不适用（不歪） |
| 高低：绳子穿过夹子的高度散开，卡片挂得高 3 到低 9（hangDrop 6 + −3…+9，共 12 点），`scatter/1e6 % 1000` | CL:28–32、110–113 | W-L:81、222：上沿往下错落 0…12（同一段取数） | 有（同样 12 点的差；没有绳子所以从 0 起算） |
| 静止高度按夹子那一点的弧线算 | CL:203–208 | 没有弧线 | 不适用（见第 1 批「卡片静止高度沿弧线走」那行） |
| 弹簧管的是夹子那一点的 x；卡片挂在那一点的绳子下面 | C:1036–1044、1050–1052 | W-C:683–686：弹簧管卡片左边沿 x，起伏在 `clipX` 处取 | 有（左边沿和夹子点只差一个常数，滑动一样；起伏取在夹子点，对） |
| 接住时起摆从夹子那一点算（飞行卡片给上沿中点，+clip·宽） | C:~720–728 | 没有 | 不适用（不飞） |
| 不飞的挂上那一下也从夹子那一点砸 | C:515–521 `Self.pin` | W-C:479 砸在左边沿 | 已补（本提交）：同落卡的包 |
| 落点带编号（`slot(for:id:on:)`），飞行卡片落到的就是这张自己的位置和高低 | C:775–790、AppDelegate shotLanding | 没有 | 不适用（不飞） |
| 转的锚点在夹子那儿（`0.5 + clip`, `−hang/高`） | CV:36–42 | 没有 | 已补（复查 C2）：绕夹子那一点的绳子转 |
| 悬停放大的锚点在夹子那儿 | CV:140–143 | 没有 | 不适用（不放大） |
| 夹子的图横着挪 `clip·卡片宽` | CV ClothesPin offset x | W-Card:294–302（居中 + 左 Margin 2·offset，等于挪 offset） | 有 |
| 面板按最低的多留 9 点 | CL:130–133 | W-C:505–506 `_cardsBottom` 加 HangSpread 12 | 有 |
| 同一张取下再挂回，夹子位置和高低不变 | HT 25 | Clip / Hang 只看编号；UndoTakeDown 原样挂回（W-C:292–319） | 有 |
| 截图飞上去落到那一下不跳 | HT 25 | — | 不适用（不飞） |
| 屏上实录只录本 App 的窗口（排除别的 App 会把同 bundle id 的 Dev 版也排除） | ClotheslineLiveTests、§14 | 没有屏上实录 | 不适用（测试设施） |
| 单测：夹子散开、高低、垂的方向、按夹子那一点挂 | ClotheslineTests `clipsScatterAndCardsHangUnderThem` | W-T:206 `ClipsScatterAndCardsHangStaggered`（散开、高低、大小写、只挪上下） | 有（垂的方向不适用；没有和 mac 对同一个 GUID 的固定值断言——两边不共用编号，可不加） |
| 更新日志「弹簧夹，每张夹的位置和高低都不一样，一排错落；悬停微微抬起、出 ✕」 | PLAN.md | PLAN-v42 §5 第 2 条只写「卡片错落着挂」，没写弹簧夹 / ✕ | 有（Windows 没有抬起，措辞不写抬起是对的） |

#### a4dc66a2 大图飞上去不卡

| 细节 | mac（文件:行） | Windows（文件:行） | 状态 |
|---|---|---|---|
| 落地尺寸的卡片图在主线程外缩（`cardImageInBackground`，@concurrent），接住 / 落地时没好就等 | FC:~123–143、199–214、279–290 | W-Card:188–200 BitmapImage 按卡宽异步解码缩略图文件 | 有（PLAN-v42 §1 第 6 条「已有」；Windows 不飞，没有起飞那一帧） |
| 角落缩略图那一路落地时等后台那张（`image = await shown.value`） | FC:~461 | — | 不适用（不飞） |
| 拖出去那份（有标注要合成整张）等表停了再备；摆停之前就拖的当场做 | C:757–765、1078–1080 | W-Card:377–413 拖的那一下才 `DragFileAsync` | 有（已有：动画中不做重活） |
| 图不在屏幕色彩空间时飞行卡片第一帧主线程逐像素换色（ponytail） | FC:~199–203 | 没有飞行卡片 | 不适用 |
| 挂上去时同步建卡片窗口 | — | W-C:470–474 `new ClotheslineCard`（WinUI Window）在 UI 线程上、别的卡正在滑 / 砸时 | 待核（真机量：建一扇 WinUI 窗口卡不卡正在补位的卡） |
| 「截图拷贝为 PNG 文件」时被读剪贴板主线程当场编 PNG（没改，记在 PLAN） | PLAN §10「晾衣绳」 | — | 不适用（Windows 不在这几个提交的范围；是否有同样的承诺写法另查） |
| 手测：整屏 / 5K / 带标注 / 长截图连截五六次，起飞、飞行、接住后摆都不顿；挂上马上拖到桌面拖得出来 | HT 26 | PLAN-v42 §4 没有对应条（3039 只看 CPU） | 已补（本提交）：§4 加 3072 |
| 探针 ClotheslineHitchProbeTests（每拍主线程间隔） | 新文件 | 没有 | 待核（同 R218） |

#### C 组：晾衣绳的功能、角落缩略图甩走

#### 1. `5c6a4d5a` 晾衣绳第 3 批：固定、拖进文件夹取下、空格 / ⌫ ⌦ / ⌘Z，以及评审修正（66 行）

| # | 细节 | mac（文件:行） | Windows（文件:行） | 状态 |
|---|---|---|---|---|
| 1 | 右键菜单（截图）：[改标注 拷贝 存储 共享… 钉图 (存过)在访达中显示 在历史里看] ｜ [固定 / 取消固定、取下] ｜ [从历史里删掉] | Clothesline.swift:76-100 | Core/ClotheslineLayout.cs:255-296 | 有。Windows 多一节「全部存储（N 张）」（挂两张以上截图时，Windows 先做的，MAC-DIFF 已有） |
| 2 | 录制的菜单同样多 [固定、取下] 那一节，在「从历史里删掉」前 | Clothesline.swift:84-94 | ClotheslineLayout.cs:258-273 | 有（mac 的修剪、转文字 Windows 没有，早就是） |
| 3 | 固定着的那张那一项变「取消固定」 | Clothesline.swift:82 | ClotheslineLayout.cs:258 | 有 |
| 4 | 中文名「固定」「取消固定」，在「取下」左边 | ShotShelf.swift:246-250 | ClotheslineLayout.cs:312-313 | 有 |
| 5 | 英文显式 key `clothesline.keep` / `clothesline.unkeep` = Keep on Line / Stop Keeping | ShotShelf.swift:246-250；xcstrings | ClotheslineLayout.cs:312-313；L10nTable.Capture.cs:342-343 | 有 |
| 6 | 同一张菜单里「钉图」英文是 Pin（显式 key `shot.command.pin`），和 Keep on Line、固定面板分得开（显式 key 就是为这个） | ShotShelf.swift:242 | ClotheslineLayout.cs:305 用 `T("钉图")` → L10nTable.Mac.cs:4642「Pinned Screenshots」（`shot.command.pin`=Pin 在 L10nTable.Mac.cs:439 没用上）；ScreenshotCard.cs:443、816 同 | 已补（本提交）：L10n.Id("shot.command.pin", "钉图")，英文 Pin（三处） |
| 7 | 读屏：卡片的读屏动作就是这张菜单（带固定 / 取消固定）；读屏名字 = 种类 + 「，」+ 说明 | ClotheslineView.swift:142-150 | ClotheslineCard.cs:122-125 只有名字「{0}，在晾衣绳上；单击拷贝，双击改标注」，没有自定义动作，右键菜单只能鼠标开 | 已补（复查 A11）：读「种类，时间 · 尺寸 · 来源」；上下文菜单键弹同一套（WinUI 没有自定义动作，§6 第 12 条） |
| 8 | 固定的排在最前（按固定的先后），挂左边那一段最外头 | Clothesline.swift:110-117；`keep` 里 `sides[id] = 0` :552 | ClotheslineLayout.cs:194-195 `Hangable`；Clothesline.cs:343 `Sides[id] = 0` | 有 |
| 9 | 只在**原来挂右边**、这次固定时直接摆过去（`motion.snap`），原来就在左边的、取消固定的照弹簧滑 | Clothesline.swift:565-566 `if side == 1, sides[id] == 0 { motion.snap(id) }` | Clothesline.cs:356-358 固定、取消固定都 `snap: id` | 已补（本提交）：只在固定、原来挂右边时直接摆过去，别的照弹簧滑 |
| 10 | 固定的夹子深灰 (0.33, 0.34, 0.37) | ClotheslineLayout.swift:41；ClotheslineView.swift:136 | Core/ClotheslineLayout.cs:94 (0x54,0x57,0x5E)；ClotheslineCard.cs:319-327 | 有（换算一致） |
| 11 | 取消固定 → 夹子回强调色 | ClotheslineView.swift:287 | ClotheslineCard.cs:203-207、321 | 已补：分层窗口按固定没固定取色；卡上图钉换实心 / 空心 |
| 12 | 取消固定 → 照挂上的先后排回去 | Clothesline.swift:110-117 | ClotheslineLayout.cs:194 | 有 |
| 13 | 挂满了挤最旧的时跳过固定的 | Clothesline.swift:753-775 | Clothesline.cs:246-257 | 有 |
| 14 | 只剩固定的还挂不下新截图：新截图不挂，当「都不要」 | Clothesline.swift:739-742 | Clothesline.cs:152-158、183-193（Peg 交 false，右下角闪一下） | 有（换做法；新的一张按 16:9 算，ponytail 写了） |
| 15 | 固定时先看「固定了以后还给新截图留得出一个位置」，留不出就不固定 | Clothesline.swift:553-558 | Clothesline.cs:333-339 | 有（mac 拿这一张的尺寸当新截图，Windows 按 16:9；mac 只在绳子出来时查，Windows 收着也查，更稳） |
| 16 | 那句提示原话「绳子挂满了固定的，先取消固定一张」/ The line is full of kept shots. Stop keeping one first. | Clothesline.swift:557；xcstrings | Clothesline.cs:337；L10nTable.Capture.cs:344 | 有（mac 出岛，Windows NoticeHost Warning） |
| 17 | 固定后左边多了一张、别的挂不下时，挤掉最旧的没固定的（同挂上一张新的） | Clothesline.swift:559-561 `trimmed(..., keeping: id)` | Clothesline.cs:325-360 没调 Trim | 已补（本提交）：固定后 Trim(display) |
| 18 | 固定、挂着都不跨重启 | Clothesline.swift:41-42 注释 | — | 不适用（4e49d698 推翻，见第 2 节） |
| 19 | 拖出目录里那份许 拷贝 / 移动 / 删除；用户自己的文件只许拷贝 | ClotheslineLayout.swift:49-51；ClotheslineView.swift:548-551 | ClotheslineCard.cs:388-401 | 有（截图） |
| 20 | 截图每次拖交一份自己的克隆（先拖进聊天再拖进文件夹，那边引用的不丢） | Clothesline.swift:134-142 | ClotheslineCard.cs:388-396（每次拷进 `kitty-shots\clothesline\<guid>\`） | 有 |
| 21 | 访达报移动 → 取下（还在历史里，能 ⌘Z） | ClotheslineView.swift:171、560 | ClotheslineCard.cs:416-423 | 有 |
| 22 | 拖到废纸篓（.delete）→ 取下 | ClotheslineView.swift:558-559 | 回收站报 Move 时走同一条（ClotheslineCard.cs:418） | 已补（复查 B2）：放下后看拖出去那一份还在不在，不只认报回来的 Move |
| 23 | 拖进别的 App 报拷贝 → 卡片留着；mac 只**许**移动，不**首选**移动 | ClotheslineLayout.swift:49-51 | ClotheslineCard.cs:401 `RequestedOperation = Move` | 已补（本提交）：只许移动、不指定首选（RequestedOperation = None） |
| 24 | 录制拖出去：mac 每次克隆一份（APFS 常数时间），也许移动，拖进文件夹同样取下；克隆不了才给原文件只许拷贝 | ShotHistory.swift dragFileNow（`clone(...) ?? file`） | ShotHistoryWindow.cs:1354-1357 给原文件；ClotheslineCard.cs:388 只许拷贝 | 已补（复查 C3）：同一块盘做硬链接、许移动；不同盘只许拷贝（§6 第 9 条） |
| 25 | **存过的截图**拖出去：mac 拖的是拖出目录里现合成的那份（名字借存过的），许移动，拖进文件夹取下 | ShotHistory.swift dragFile / dragName | ShotHistoryWindow.cs:1359-1362 给存的那个文件 → ClotheslineCard.cs:388 `movable` 为假、只许拷贝 | 已补（本提交）：截图不论存没存过都另拷一份、许移动；录制只许拷贝＝不跟（NTFS 没有克隆，几百 MB 的录像拷不起），写进 MAC-DIFF |
| 26 | 拖到另一块盘：访达报拷贝、卡片留着（mac ponytail） | ClotheslineView.swift:449-452 注释 | ClotheslineCard.cs:400-401 | 待核（手测：拖到另一块盘，资源管理器报拷贝还是移动） |
| 27 | 空格（不带修饰键）看大图 | HoverKeyPanel.swift:161-172；Clothesline.swift:300-302 | Clothesline.cs:974、1046-1053 | 有 |
| 28 | 大图内容：Quick Look——截图给拖出去那份成品，录制给文件本身（录屏能播、录音能放） | Clothesline.swift:570-597；ClotheslineView.swift:203-213 | ClotheslinePreview.cs:27-43（截图成品、录屏封面、GIF 会动、录音空格不接） | 已补（复查 C4）：录屏、录音用 MediaPlayerElement 放 |
| 29 | 大图从这张卡长出来（zoom），收起缩回这张卡（unzoom） | Clothesline.swift:591、607 | ClotheslinePreview.cs:63 只淡入 + 上移 8，收起直接藏 | 不跟：大图从卡片长出来 / 缩回要逐帧改窗口大小（DWM 跟不上），只淡入 + 落 8；写进 MAC-DIFF |
| 30 | 大图不抢键盘、不激活 | Clothesline.swift:265 | ClotheslinePreview.cs:129-130 WS_EX_NOACTIVATE | 有 |
| 31 | 大图大小：原图点尺寸，放不下等比缩到可见区 0.8，最小 360 × 240，正中 | ClotheslineLayout.swift:43-66 | Core/ClotheslineLayout.cs:96-101、228-236 | 有 |
| 32 | 换算用的倍率是**大图所在那块屏的** backingScaleFactor，所有种类一样 | Clothesline.swift:583-584 | ClotheslinePreview.cs:48 截图 / 长截图用 item.Scale、录屏 / GIF 用 1 | 已补（本提交）：一律按大图所在那块屏的倍率 |
| 33 | 大图摆在绳子面板下面那块可见区（卡片层级高，会压住上沿） | Clothesline.swift:580-582 | ClotheslinePreview.cs:45-47（cardsBottom + 8 以下） | 有 |
| 34 | 大图在 HUD 面板里、四边留 6 | ClotheslineView.swift:208 `.padding(6)` | ClotheslinePreview.cs:112-118 图贴边 | 已补（本提交）：Image 四边 6 |
| 35 | 再按空格收大图（指针在大图上、不在卡上也认） | Clothesline.swift:294-297 | Clothesline.cs:1047 | 有 |
| 36 | Esc 先收大图 | Clothesline.swift:294-297 | Clothesline.cs:1039-1043 | 有 |
| 37 | 点大图外面收（`autoHide: .clickOutside`，比如点了另一张卡） | Clothesline.swift:262 | 没有 | 已补（复查 A19）：开着时挂低级鼠标钩子 |
| 38 | 大图开着时指针在大图上（外扩 4 点）也算还在绳子上，不收 | Clothesline.swift:1132-1141 | Clothesline.cs:793、ClotheslinePreview.cs:98-108 | 有（没外扩 4，可忽略） |
| 39 | 大图开着时键盘先拿着，指针离开绳子和大图才还 | Clothesline.swift:589、1143-1144 | Clothesline.cs:1050、996、795-798 | 有 |
| 40 | 绳子收起时大图跟着收 | Clothesline.swift:862 | Clothesline.cs:551 | 有 |
| 41 | 正在看的那张被取下 / 被挤下去（挂新的、⌘Z 挂回别的）时大图跟着收 | Clothesline.swift:497、942 | Clothesline.cs:383 `CloseIfShowing` | 有 |
| 42 | 文件还在备（长截图现合成）时再按 / 收起作废那次，不响 | Clothesline.swift:571-576、598-600 | 同步出图 | 不适用 |
| 43 | 拿不到文件时响一声 | Clothesline.swift:578 `NSSound.beep()` | ClotheslinePreview.CanShow 假时什么都不做 | 已补（本提交）：文件不在（录音除外）MessageBeep |
| 44 | ⌫ / ⌦（不带修饰键）取下，能撤销 | HoverKeyPanel.swift:165-168；Clothesline.swift:303-305 | Clothesline.cs:975-976（0x08、0x2E）、1054-1058 | 有 |
| 45 | ⌘Z 挂回；⇧⌘Z、⌘ 空格等带别的修饰键的不认 | HoverKeyPanel.swift:170-171 | Clothesline.cs:989 MOD_CONTROL + Z | 有 |
| 46 | ⌘Z 不要求指针停在卡上（取下后指针下常是空的） | Clothesline.swift:289-290 | Clothesline.cs:1059-1062（注册着就认） | 有 |
| 47 | 没有能撤销的：mac 返回 false，但面板拿着键盘时这一下照样被吞、只是把键盘还回去——「再按 ⌘Z 没反应」 | Clothesline.swift:515-519；HoverKeyPanel.swift:131-133 | Clothesline.cs:983-991 没有能撤的就不注册 → 第二下 Ctrl+Z 直接进前台程序 | 已补（本提交）：取下 / 挂回后键还拿着时 Ctrl+Z 留着，第二下吞掉不做事 |
| 48 | 按住不放的自动重复：空格、⌫ 只认第一下，也不漏进前台 | Clothesline.swift:291-292 | Clothesline.cs:970-976 MOD_NOREPEAT | 待核（手测 3025：MOD_NOREPEAT 下重复的那几下漏不漏进前台） |
| 49 | 空格 / ⌫ 认指针停着的那张，没有就认指针下面那张（补位滑过来的收不到进入） | Clothesline.swift:298、610-614 | Clothesline.cs:1011-1020 `Target()` | 有 |
| 50 | ⌘C / ⌘S 同样认 hovered ?? 指针下那张 | Clothesline.swift:298 | Clothesline.cs:1032-1037 | 有 |
| 51 | Esc：没开大图时要指针下有卡才认（否则不认、还键盘） | Clothesline.swift:298-299、312 | Clothesline.cs:1038-1045 不看指针下有没有卡就收起 | 不跟（小）：Esc 是临时全局热键，挂上了就吞；指针下没卡时也收绳子 |
| 52 | 拿键盘的条件：停够 0.4 s、指针下真是这扇窗、**最近 1 s 没按过键**、键盘不在本 App 别的窗口 | HoverKeyPanel.swift:25-27、47-61 | Clothesline.cs:932-980（400 ms 就挂，ponytail 注释 930 说没看最近打字） | 已补（复查 A17）：KeyActivity（只看真键盘按下、WindowFromPoint、前台是不是本程序别的窗口） |
| 53 | 用户取下一张（✕、⌫、右键「取下」、拖进文件夹 / 废纸篓）后键盘先拿着（`hold`），紧跟的 ⌘Z 不落进前台 | Clothesline.swift:497-498 | 只有 Backspace / Delete 那条路设 `_keysHeld` + `UpdateUndoKey()`（Clothesline.cs:1055-1057）；✕（ClotheslineCard.cs:284）、右键「取下」（Clothesline.cs:891）走 `Unpeg` 不注册 Ctrl+Z | 已补（本提交）：Unpeg(undoable) 里拿着键、挂上 Ctrl+Z |
| 54 | 停到另一张卡上时「先拿着」清掉，离开那张就还 | HoverKeyPanel.swift:36-37 | `_keysHeld` 一直留到指针离开整排（Clothesline.cs:795） | 已补（本提交）：停到另一张卡上「先拿着」作废 |
| 55 | ⌘Z：挂回原来排第几、原来那一边，固定的回到固定的里原来那个位置 | Clothesline.swift:515-523 | Clothesline.cs:292-318 | 有 |
| 56 | ⌘Z 挂回后挂不下：挤别的最旧的没固定的（**不挤刚挂回的那张**）；只剩固定的就不挂、响一声 | Clothesline.swift:524-530、753-775（`keeping:`） | Clothesline.cs:314 `Trim(display)`，Trim（:250）取 `Pegged` 里第一张没固定的——刚挂回的那张原来是最旧的话马上又被挤掉；只剩固定的时它留在 Pegged 里不画、不响 | 已补（本提交）：Trim(display, keep)，没得挤时取下它、MessageBeep |
| 57 | 不能撤销的取下（历史里删掉）不清掉记着的那一张；挂回失败也不清 | Clothesline.swift:494、516-519 | Clothesline.cs:268-270 非 undoable 时设 null；:294-298 失败也清 | 已补（本提交）：不能撤销的取下不清掉记着的那张 |
| 58 | 挂回来的那张那儿砸一下、减弱动态效果不动 | Clothesline.swift:531-536 | Clothesline.cs:317 → Present arriving（:477-479 Catch、:531-534 Arrive 淡入） | 有 |
| 59 | ⌘Z 挂回后先备拖出文件（被挪走的那份） | Clothesline.swift:538-539 | 拖的那一下现做 | 不适用 |
| 60 | 能撤销的取下：✕、⌫、右键、拖到废纸篓 / 文件夹；挤掉的、历史删掉的不能 | Clothesline.swift:491-493 | ClotheslineCard.cs:284、421；Clothesline.cs:891、1056；Trim / OnHistoryChanged 不能 | 有 |
| 61 | 常驻缩略图不认这三个键 | HoverKeyPanel.swift:155-157；ClotheslineTests lineKeys | ScreenshotCard 只挂 Ctrl+C / Ctrl+S / Esc | 有 |
| 62 | 常驻缩略图的命令表里 keep / unkeep 不做事 | ShotShelf.swift:431 | ShelfCommand 只晾衣绳用 | 不适用 |
| 63 | 晾衣绳收起时还键盘、收大图 | Clothesline.swift:861-865 | Clothesline.cs:549-552 | 有 |
| 64 | 单测：lineKeys、dragAndPreviewGeometry、keptCardsStayAndTakeDownUndoes、fullOfKeptLeavesNoSlot | ClotheslineTests.swift:766-879 | ClotheslineTests.cs CardMenu、KeptCardsComeFirst、PreviewFrame 有；取下撤销、留位置（HasRoom）、键没有（都在 UI 层的静态类里） | 缺（低，交核验时补）：HasRoom / Trim(keep) / 挂回的插位置挪进 Core 配单测 |
| 65 | 截图自检 clothesline-kept（固定那张在最左、深灰夹子） | SnapshotProbeTests.swift:7129-7137 | `--ui-snapshots` 里没有晾衣绳 | 缺（低，交核验时补）：截图自检加晾衣绳固定那张（clothesline-kept） |
| 66 | 夹子图按颜色缓存两份 | ClotheslineView.swift:303-312 | 每张卡自己的 LinearGradientBrush | 不适用 |

#### 2. `4e49d698` 挂着的跨重启；单击当场拷贝、原图 PNG 原样进剪贴板（19 行）

| # | 细节 | mac（文件:行） | Windows（文件:行） | 状态 |
|---|---|---|---|---|
| 1 | 挂着的、固定的编号（字符串）记在这台电脑：两个键，不注册默认值 = 不导出、不同步 | Prefs.swift:202-206 | App/Settings.cs:356-362（不在导出白名单、同步表） | 有 |
| 2 | 每次挂着 / 固定那两串一变就写 | Clothesline.swift:67-68、409-412 | Clothesline.cs:139-146 `Remember`（Hang / Unpeg / Undo / SetKept / Stop） | 待核：每挂一张 SettingsService.Save 触发 Changed 的监听，量一下 |
| 3 | 第一次起时挂回历史里还在的那几张，先后照旧 | Clothesline.swift:386、393-407 | Clothesline.cs:108-137；Shell/ShellRuntime.cs:93（截图历史起来之后） | 有 |
| 4 | 固定照旧（先两串都读出来，再一张张固定） | Clothesline.swift:401-405 | Clothesline.cs:130-131 | 有 |
| 5 | 挂回时不出来、不摇，鼠标停到顶上才下来 | Clothesline.swift:390-391 | Clothesline.cs:133-136 只 Watch | 有 |
| 6 | 挂回后鼠标监听装上 | ClotheslineTests pegsSurviveRestarts | Clothesline.cs:135 | 有 |
| 7 | 挂回时拖出去那份先备上（「挂回来的马上拖到桌面拖得出来」） | Clothesline.swift:406 | 拖的那一下用 deferral 现做（ClotheslineCard.cs:377-413） | 不适用 |
| 8 | 历史里已经没有的不挂（关着期间按天数 / 总量清掉的） | Clothesline.swift:396-398 | Clothesline.cs:130 | 有 |
| 9 | 关掉截图、「截完图放哪」换成别的（stop）才清；退出、App 内更新、重装不清 | Clothesline.swift:414-431；AppDelegate+Lifecycle.swift:562 | Clothesline.cs:737-741 → Stop 415-430（Remember 写空） | 有 |
| 10 | 换回晾衣绳是空的 | ClotheslineTests pegsSurviveRestarts | 同上 | 有（Tick 150 ms 一次，来回切得比这快时记着的不清，可忽略） |
| 11 | 启动时截图关着：mac 不 start、也不 stop（只有「关掉」那一下才 stop），记着的留着、以后打开再挂回；「保留截图历史」关着时 restore 读不到历史也不清 | AppDelegate+Lifecycle.swift:464、559-562；Clothesline.swift:394 | Clothesline.cs:117-127 `!CanHang`（截图关、落点不是晾衣绳、历史关）一律清 | 留着：启动时截图关着、历史关着就清（同 Stop）；mac 可能留到以后打开再挂回 |
| 12 | 单击当场拷贝，不等双击间隔 | ClotheslineView.swift:550-556 | ClotheslineCard.cs:107-116 `Tapped` | 有 |
| 13 | 双击的第一下也拷了，第二下改标注（录制是打开） | ClotheslineView.swift:553-555 | ClotheslineCard.cs:117-118 | 有 |
| 14 | 点 ✕ 不拷 | ClotheslineView.swift:551 | ClotheslineCard.cs:110-113 | 有 |
| 15 | 取下 / 收起时不再有「等着的那一下单击」要作废 | ClotheslineView.swift:521-524（删掉的） | 没有延时单击 | 有 |
| 16 | 没画标注的：原图 PNG 原样进剪贴板，不解码再编；读盘在主线程外（5K 0.46 s → 2 ms） | AppDelegate.swift:1263-1274；ShotHistory.swift:551-553、857-859 | ShotHistoryWindow.cs:967-978 `ReadOutput`（原样读，但在 UI 线程同步读）→ ScreenshotOutput.cs:54-56 还要 `ExportAsync` + `PrepareImageAsync` 转 DIB | 已补（复查 A5）：PNG 当场写、CF_DIBV5 延迟渲染；还要量一次 |
| 17 | 画过标注的单击拷带标注的成品 | AppDelegate.swift:1275-1276 | ShotHistory.cs:441 `ComposedPath` 优先 | 有 |
| 18 | 提示「已复制截图」/ Copied screenshot，左边是历史的缩略图 | AppDelegate.swift:1270-1272 | ScreenshotOutput.cs:39（标题对，提示里有没有小图待核） | 有 |
| 19 | 「截图拷贝为 PNG 文件」时同样快，文件名借存过的；截图历史窗口的「拷贝」走同一条路 | AppDelegate.swift:1264-1268 | ShotHistoryWindow.cs:975（existingFile = DragFileAsync，存过的给存的文件）；晾衣绳和历史窗口共用 CopyAsync | 有 |

#### 3. `31d0ceca` 角落缩略图甩走接手速、弹回带劲、被一张张撞上去（26 行）

| # | 细节 | mac（文件:行） | Windows（文件:行） | 状态 |
|---|---|---|---|---|
| 1 | 触控板横扫往右 1:1 跟手 | ShotShelf.swift:789-799、829-832 | Core/ShelfSwipe.cs:32-33；ScreenshotCard.cs:1262-1296 | 有 |
| 2 | 往左有阻力：橡皮筋，最多 50，系数 0.55（拉 100 走 20 多） | ShotShelf.swift:821、829-832 | ShelfSwipe.cs:9、32-33 | 有 |
| 3 | 弹回半路再扫：从当时的位置接着跟（unfollowed 反算） | ShotShelf.swift:793、835-839 | ShelfSwipe.cs:36-45；ScreenshotCard.cs:1273-1276 | 有 |
| 4 | 样本只留最近 0.1 s；手速按最近 80 ms：走了多远 ÷ 用了多久（分母至少 8 ms） | ShotShelf.swift:795-796、842-846 | ShelfSwipe.cs:48-57；ScreenshotCard.cs:1279-1280 | 有 |
| 5 | 「松手」：mac 有手势结束那一下（ended） | ShotShelf.swift:799 | 横向滚轮停 120 ms 没新的就算（ShelfSwipe.cs:29；ScreenshotCard.cs:1284-1295） | 留着（复查 C13：试 DirectManipulation 要真机） |
| 6 | 手速在松手那一刻算（停住再抬手 = 0，只能靠 > 50 甩走） | ShotShelf.swift:800 `velocity(of:at: now)` | ScreenshotCard.cs:1305 按最后一下的时刻算：停住 120 ms 就当松手、手速是停之前的 → 16–50 之间停住不动再抬手，mac 弹回、Windows 可能甩走 | 不跟（§2-6 的连带后果；MAC-DIFF 那条补一句「停住再抬手」） |
| 7 | 惯性阶段（phase 为空）不跟 | mac-overlay-panel §8（本提交改的那段） | 横向滚轮分不出惯性 | 待核（手测 3040：惯性滚动会不会把轻轻一碰推成甩走） |
| 8 | 甩走阈值：拖过 50，或拖过 16 且手速 ≥ 500 | ShotShelf.swift:849-851 | ShelfSwipe.cs:60 | 有 |
| 9 | 甩走接着手速走，不低于 900、一路加速 2000/s² | ShotShelf.swift:818-819、896-900 | ShelfSwipe.cs:12-14；ScreenshotCard.cs:1038-1042、1204-1214 | 有 |
| 10 | 没甩够：带着手速弹回，弹簧 0.35 s / 阻尼比 0.75，略冲过一点 | ShotShelf.swift:805、815、889-896 | ShelfSwipe.cs:17-19；ScreenshotCard.cs:1189-1203、1316-1324 | 有 |
| 11 | 弹回停的判据：偏移 < 0.3、速度 < 5 | ShotShelf.swift:948 | ScreenshotCard.cs:1194 | 有 |
| 12 | 减弱动态效果：跟手照旧，抬手直接回原位 | ShotShelf.swift:805、884-888 | ScreenshotCard.cs:1316-1321 | 有 |
| 13 | 减弱动态效果：甩走的、关闭 / 到点 / 被挤走的 **0.2 s 原地淡出** | ShotShelf.swift:478、485-490（1d07ba73 版行号） | ScreenshotCard.cs:1030-1034 直接 CloseNow（一下没了） | 不跟：窗口整体淡不了（DWM 阴影还在），关了动画效果时直接关；写进 MAC-DIFF |
| 14 | 新卡落下：上面的**从下往上**一张接一张被推上去，离新卡最近的先动 | ShotShelf.swift:134-137 | ScreenshotCard.cs:323-352（从最新那张往上数 order） | 有 |
| 15 | 一张接一张晚 40 ms | ShotShelf.swift:57 | ShelfSwipe.cs:26；ScreenshotCard.cs:345 | 有 |
| 16 | 让位弹簧 0.35 s / 0.8，略冲过一点落定 | ShotShelf.swift:816、938-942 | ShelfSwipe.cs:21-23；ScreenshotCard.cs:1228-1243 | 有 |
| 17 | 收走一张：上面的同样一张接一张落回来（离它最近的先动） | ShotShelf.swift:150-155 | ScreenshotCard.cs:1021-1025 → Layout | 有 |
| 18 | 满 3 张时最旧的滑走 | ShotShelf.swift:138 | ScreenshotCard.cs:302-305 | 有 |
| 19 | 关闭、到点（6 s / 移开 2.5 s）、被挤走、Esc：0.28 s easeIn 往右滑出 | ShotShelf.swift:484-494 | ScreenshotCard.cs:1043-1048、1094、1215-1224（t²） | 有（缓入用 t² 近似） |
| 20 | 减弱动态效果：叠放直接到位 | ShotShelf.swift:465 | ScreenshotCard.cs:1153-1160 | 有 |
| 21 | 横扫着（不抬手）时再截一张：叠放照常让位，手上这张照样跟手 | ShelfMover 横、竖各一根 | ScreenshotCard.cs:1177-1246（横、竖分开） | 有 |
| 22 | 窗口位置只由逐帧弹簧挪，别再对它用别的动画（两边抢位置） | mac-overlay-panel §8 | ScreenshotCard.cs:1162-1163 ApplyPosition；Layout 只在换屏 / 换大小时 MoveAndResize（:338-342） | 有 |
| 23 | 全停了拆 display link | ShotShelf.swift:953 | ScreenshotCard.cs:1178-1182 摘 Rendering | 有 |
| 24 | 鼠标：悬停、点拷贝 / 存储、拖出去、6 秒后自己滑走都照旧 | HANDTEST F2 18 | 只认 `IsHorizontalMouseWheel`（ScreenshotCard.cs:1265） | 有 |
| 25 | 横扫一格多少、正负 | 手势的像素 delta | ScreenshotCard.cs:1091 `WheelDip = 100/120` | 待核（手测 3040，§2 第 6 条） |
| 26 | 单测 shelfSwipe（跟手、反算、手速、阈值） | ScreenshotTests.swift:540-566 | KittyTools.Tests/ShelfSwipeTests.cs | 有（ShelfSwipe.cs:1 文件头写的单测名 `ScreenshotCardSwipeTests` 不对，小） |

#### 4. `1d07ba73`（只看截图 / 缩略图那一半）甩走卡死的评审修正（5 行）

| # | 细节 | mac（文件:行） | Windows（文件:行） | 状态 |
|---|---|---|---|---|
| 1 | 甩走的终点：卡片左边过了屏幕右边就关（不再「再往外 10 + margin」——整扇窗出屏后 display link 不回调，永远到不了） | ShotShelf.swift:477-482 | ScreenshotCard.cs:1036-1037 `_exit = (right − baseX)/scale + 10`，逐帧靠 CompositionTarget.Rendering | 有（另加了 1.5 s 计时器兜底，帧不来也关） |
| 2 | 1.5 s 兜底：甩走的一定交回去，卡片不会卡在屏外不关 | ShotShelf.swift:903-918 | 没有 | 已补（本提交）：Dismiss 起 1.5 s 计时器，还在动就 CloseNow |
| 3 | 连甩十来次，之后截图、缩略图照常（没有卡在屏外的） | HANDTEST F2 9 | 手测 3040 没写「连甩十来次」 | 待核（手测 3043 补「连甩十来次」） |
| 4 | 单测 flungCardAlwaysFinishes（窗口不在屏上也在 2.5 s 内交回） | ScreenshotTests.swift:540-554 | 没有 | 不适用（靠 UI 线程的帧，单测宿主里起不来；兜底做了再说） |
| 5 | F1 吸附触感的「上一刻位置」每下拖动都记、按下时清（截图框选） | SelectionView+Mouse.swift:36、159-163 | Windows 没有触控板触感 | 不适用 |

### 7.2 主会话的独立复查（55 条，2026-12-11）

复查方照 mac 的提交逐条看这个分支，回了 55 条（细节 28、运行会错 12、能照 mac 做 15）；主会话另定了四件事：C1 C2 用分层窗口照 mac 做、C5 照 mac 不收面板、
设置页的圆角滑块归块 6（这一块没动设置页）、C7 C8 C9 都做。一条一行；上面表里受影响的行状态已经跟着改了（写「复查 xx」）。另外顺手修了一个原有问题：
长截图暂停的 A 和角落卡的 Esc 热键撞号（§2 第 27 条）。

| # | 复查说的 | Windows 改了什么 | 状态 |
|---|---|---|---|
| A1 | 截图强调色换成了另一个粉；其余 7 档也和 mac 不一样 | `Core/AccentPalette.cs` 8 档照 mac 实测值、`OnFill`；`Theme.AccentInDark`（缓存、跟随系统取 AccentLight2）、`Theme.Shot.OnAccent` | 已补（§2 第 18 条；全 App 的强调色表，块 6 知道一下） |
| A2 | 晾衣绳悬停少一颗「图钉」圆钮 | `ClotheslineCard`：✕ 左边隔 4 一颗图钉，实心 = 固定着，点它固定 / 取消固定 | 已补 |
| A3 | 钉图少「缩小 / 放大」两颗圆钮 | `PinWindow.BuildHoverBar` 四颗，窄于 118 只留后两颗，缩放以右上角为锚 | 已补 |
| A4 | 钉图键盘焦点反着来 | 钉上不激活；停 0.3 s 且 `KeyActivity.MayTake` 时临时挂 13 个键（970–982），离开 / 点了 / 不认的键撤 | 已补 |
| A5 | 单击晾衣绳卡拷贝「已复制」晚几百毫秒 | `ClipboardWriter.WriteImagePngDeferred`：PNG 当场写、CF_DIBV5 延迟渲染；`ScreenshotOutput.CopyPngAsync` 走它；读原图挪线程池 | 已补（§2 第 22 条） |
| A6 | 每识出一条字就整片重建网格 | `ShotHistoryWindow.OnTextRead` 只动那一格（`ShowExcerpt`），新命中、落在这一页才重排 | 已补 |
| A7 | 补字识字质量比「识字」差 | 走 `OcrService.RecognizeAsync`（小字放大重认、JoinWords） | 已补 |
| A8 | 截图历史窗口一批能对齐的样式（H2–H26） | 网格四边 16、间距 12、无悬停底；大预览圆角 10 让 4、没图画种类符号；信息两行照 mac；分隔线；操作列；HasFile；删除叫法、确认说法；右列、右键分隔线；底栏 36 | 已补 |
| A9 | 新副标题说「整扇窗口按自己的圆角」但框不照它画 | 悬停洞、粉框、选区框按 `WindowShadowShot.CornerRadius` 画，录屏一律 0 | 已补 |
| A10 | 托盘菜单开着时按截图以外的热键菜单不收 | `ShellRuntime.OnHotKey`：截图家族照常派发，别的先 `CloseThen` 收菜单再做 | 已补（块 2 也改了托盘菜单，冲突主会话解） |
| A11 | 读屏：角落卡、钉图、晾衣绳卡 | 角落卡：整张一个名字 + 读屏看得见的一排动作按钮、读屏开着不自己走；钉图：名字「钉图」、值「宽 × 高 点，透明度 N%」、钉上播报；晾衣绳卡：mac caption + 上下文菜单键 | 已补（WinUI 没有自定义动作，§6 第 12 条） |
| A12 | 角落卡横扫一半指针离开卡就接不住 | 开始横扫时挂 WH_MOUSE_LL 只听横向滚轮，松手 / 收走摘 | 已补（钩子收不收得到触控板的横扫待真机） |
| A13 | 转 GIF / 压缩时卡滑走、关了不取消 | `RunExport` 转着时不走、完了重起 2.5 s；`CancelExport` 关卡取消本卡起的那次 | 已补（块 5 也碰了这几行，冲突主会话解） |
| A14 | 双击没存过的截图写临时文件打开 | 先快速保存、角标换文件夹、打开存好的那份 | 已补 |
| A15 | 角落卡多屏都挪到最新那张的屏上 | 每块屏各叠各的、每块最多 3 张 | 已补 |
| A16 | 工具钮图标色被改回去 | 没选中 0.95、选中 `Theme.Shot.OnAccent` | 已补 |
| A17 | 晾衣绳拿键盘的时机 | `KeyActivity`：只看真键盘按下（Raw Input）、指针下真是这张卡、键盘不在本程序别的窗口 | 已补 |
| A18 | 晾衣绳 Suppressed 不看长图标注窗口 | 加 `LongAnnotateWindow.IsOpen` | 已补 |
| A19 | 空格大图点外面收不可靠、窗口一直留着、没排除出截屏 | 开着时挂低级鼠标钩子；收起关窗口；`SetWindowDisplayAffinity` 0x11 | 已补 |
| A20 | 结果角标：文件夹显示名、投影、pop | 晾衣绳、角落卡用 `ShellIcons.DisplayName`、black 0.25 r3 投影、0.4→1；钉图菜单的文件夹名也换 | 已补 |
| A21 | 夹腿咬进 12、描边 0.5、高光宽 1 | 夹子挪进分层窗口整只照 PegArt 画：咬进 6、0.35、0.55 | 已补 |
| A22 | 截图历史空状态三支 | `EmptyStateNow`：在搜 / 历史关着（+「打开设置」）/ 平常，离顶 80 | 已补 |
| A23 | 「闲着」漏了录屏倒数和收尾；按 UTF-16 切 | 闲着加倒数、待录、转换在跑；按字素切 + `TextCutsWholeCharacters` | 已补（录屏收尾在 StopCore 里同步做完，没有单独状态） |
| A24 | 角落卡和钉图的小数值 | 胶囊门槛 150、跟随系统取深色档、滑出 easeIn、圆钮淡出 0.10、中央 HUD 直接出现（字体原来就一样） | 部分：拉过 50 点的触控板触感不跟（没有给程序的触感接口，§6 第 4 条） |
| A25 | 钉图：全选文字、透明度浮层位置、字形、外圈描边 | 都改了（透明度钮自画左半实心圆） | 已补 |
| A26 | HUD 刻度没有无障碍两档 | `Hud*` 改属性，透明效果关着 0.97、高对比度描边 / 分隔线 / 选中段加深、`HudStrokeWidth` | 已补（§2 第 19 条） |
| A27 | 托盘菜单开着时来源、E11「打开」、拷贝圆钮悬停底、工具栏胶囊几何 | 来源记最后一个外部程序；提示多「打开」；拷贝圆钮不叠灰底；圆角 16 / 15.5、右段 6 | 已补 |
| A28 | MAC-DIFF 第 314 行和代码相反 | 写进 §6，主会话并的时候改 | 交主会话 |
| B1 | 角落卡一出来就抢前台、没挂 Closed | `Show(activateWindow:false)`；挂 Closed，关了以后逐帧那条路都停 | 已补（点了仍会激活，同晾衣绳卡） |
| B2 | 拖进文件夹只认 DropResult == Move | 放下后拖出去那一份不在了也算 | 已补 |
| B3 | 识字时开着原图，打码回写失败 | 读带 FILE_SHARE_DELETE、读完就放；回写 File.Move 隔 100 ms 重试 2 次 | 已补 |
| B4 | 钉图拖到缩放不同的屏后滚一格就跳 | 缩放基准改 DIP，按当前屏换算，差 2 px 以上先 Resync | 已补 |
| B5 | 带阴影的窗口截图钉上去被压扁、四周黑 | `PinFrame.Restored` 开窗口、UniformToFill；遮罩交阴影边宽（`WindowShadowShot.MarginPixels`），钉图只显示窗口本体 | 已补（历史里再钉照旧带阴影边，§6 第 5 条） |
| B6 | Alt + 滚轮小增量被吞 | `PinWheel.Opacity` 只夹 10%–100%、不取整 | 已补 |
| B7 | Theme.Shot.Accent 每读一次 new UISettings | 按设置值缓存，跟随系统一秒最多问一次 | 已补 |
| B8 | 划词的合成 Ctrl+C 被卡片吃掉 | `SelectionReader` 发之前 `KeyActivity.ReleaseAll()`，晾衣绳 / 角落卡 / 钉图订 Released | 已补 |
| B9 | 新卡建在缩放不同的屏上大小不对 | 露出来后 `PlaceAgain` 再摆一次 | 已补 |
| B10 | 托盘菜单收起后焦点可能不还 | `CloseThen` 接着做的跑完后前台还是托盘窗口就照样还 | 已补 |
| B11 | 没装识字组件整个历史被记成识不成 | 停下、不记，新截一张 / 重启 / 打开截图时再看 | 已补 |
| B12 | 横扫方向写死、倾斜轮也触发 | 只认触控板，方向读注册表 ScrollDirection | 已补（方向待真机） |
| C1 | 晾衣绳没有绳子 / 不沿弧线 / 夹子只画一截 / 没投影 | 新 `ClotheslineLayer`（分层窗口：绳子、弹簧夹、投影）；卡片挂在弧线下 | 已补（§2 第 3 条） |
| C2 | 卡片绕夹子摆、静止小歪、拷贝晃、落定交替晃 | 角度弹簧照 mac；摆的那一两秒快照在分层窗口里转，小窗裁小被盖住 | 已补；静止小歪不跟（静止时是小窗，§6 第 1 条） |
| C3 | 拖录制只许拷贝 | 同一块盘 `CreateHardLink`、许移动；不同盘只许拷贝 | 已补 |
| C4 | 空格大图录屏只给封面、录音不接 | `MediaPlayerElement` 放 | 已补 |
| C5 | 截图时面板一律先收 | 截图、录屏不收（进冻结帧）；识字、截图翻译照旧收 | 已补（§2 第 20 条） |
| C6 | 工具栏平的 #D11C1C1C | 窗口内 AcrylicBrush，取不到退 HudFill | 已补（样子待真机） |
| C7 | E11-7「不适用」 | 历史没记成也对着这张图开（长图标注窗口） | 已补（§2 第 23 条） |
| C8 | GridView 格子一样高 | 自排 `ShotGridPanel`，只有命中的那张高 | 已补 |
| C9 | 长截图只认最上面一段 | 按段解码逐段识，攒够 4096 字停 | 已补 |
| C10 | 外圈描边、按下缩放、淡出 | 角落卡外圈 Border、按下 0.97（mac 这张卡的值）、关了动画效果时内容淡 0.2 s 再关；钉图圆钮 0.90；晾衣绳取下在分层窗口里淡 | 已补 |
| C11 | 屏幕上面接着别的屏时不掉不滑 | 照样掉 / 滑，每帧 `SetWindowRgn` 把卡片裁到工作区里 | 已补 |
| C12 | 角落卡没看最近打字 | `KeyActivity.MayTake` | 已补 |
| C13 | 停 120 ms 算松手 | 只写交接：试 DirectManipulation / InteractionTracker，要真机 | 留着 |
| C14 | 截图历史：闲的条件、搜日期、读屏名字、黄底 | 主面板都收着才识；不搜日期；caption；黄底两档 | 已补 |
| C15 | 提示缩略图、长图标注不透明底、E18 单测 | 长图标注冻一帧压 0.68；E18 → `Core/OverlayRetry` + 单测 | 部分：提示里的缩略图没做（Notice 块 5 / 7 在改，§6 第 11 条） |

## 8. 要用户定的（没回之前照推荐）

- **Q1 截完图飞过去**（角落缩略图、晾衣绳）：**用户 2026-12-15 定：照 mac 飞**（原话「照 mac 飞过去」，晾衣绳和角落缩略图都飞，推翻 0.1.0 的「不飞」；
  做法和逐帧核验在 `REVIEW.md`「0.6.0 真机反馈：截完图飞过去」）。原来的问题：mac 截完从选区飞过去、落地交接；Windows `ScreenshotCard.cs` 文件头写着「0.1.0 用户定：不从选区飞过去」。照新规矩要么做（只能是固定大小的卡片窗口沿弧线挪过去的近似：从选区大小缩到卡片大小要逐帧改窗口大小，DWM 跟不上），
  要么写进 MAC-DIFF。**推荐**：先不飞（用户当时明确说过），写进 MAC-DIFF；要飞再做近似。
- **Q2 「从小放大」**：mac 的 GIF 卡 0.85→1、工具栏 0.94→1、托盘 0.9→1、放大镜 0.7→1，Windows `Motion.cs` 写着「0.1.0 用户反馈不再从 0.85 放大」。这几样都在窗口里面、做得到。**推荐**：照 0.1.0 的反馈不放大，写进 MAC-DIFF。
- **Q3 截图工具栏的「裁剪」钮**：mac 截图栏没有，Windows 一直有（审查代理建议只在从截图历史改标注时出）。**推荐**：留着（少一个入口不划算），写进 MAC-DIFF。
- **Q4 右键菜单的图标和键位**：mac 的右键菜单没有图标和键，Windows PLAN-v7 ActionMenu 规定每项带图标、键右对齐。**推荐**：照 mac 去掉（样式一律照 mac），归块 6 统一定。
- ~~**Q5 截图历史的网格**~~：复查 C8 照 mac 做了（`ShotGridPanel`：列宽均分、卡片居中、只有命中的那张高），不用再定。
