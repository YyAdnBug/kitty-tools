# Kitty Tools Windows 版：第四十一版方案（块 3：启动器与翻译，跟上 mac 0.11.0）

2026-12-11。PLAN-v38 §2 的块 3：mac 0.11.0 第 12、13、15、32、37、38、40、41 条，第 33 条里启动器算式那一半，和浮层贴顶 / 弹簧那几个提交；
开工后用户追加（PLAN-v38 §0）：「整个样式和布局都要对齐 macOS，实在不能对齐的标注出来」——启动器、翻译浮窗、翻译历史整体照 mac 对一遍（§1.2 §1.3）。

**状态：审查方在 Mac 上写的，一行没编译、没跑单测、没上机**（另有一名只读复查通读过全部 diff：没找到编译错误，找到的两处会挂的单测已修）。
分支 `claude/win-v38-launch`（从 `claude/win-v38` 切，并过 `a7afdcdf`）：`cd6d6753`（0.11.0 那几条）、`c62183e8` `faf664de` `39a50698` `c2a2d92b`（样式）、`b096c08d`（§7 细节核对补的 5 处）、`89a6b937`（单测白名单）。
交接 R208–R215（§3），手测 2940–3009（§4）。设置同步：**Shared +0、C 组 +0**（没有新键：截图翻译的选单读写的还是 `TranslateScreenshotOverlay`）。
mac 对照用的是本地 `refs/heads/macos`（0.11.0）；mac 路径省略 `macos/KittyTools/`，Windows 路径相对 `windows/`。

## 1. 逐条对照

### 1.1 mac 0.11.0 的那几条

| # | mac（提交） | Windows 原来 | 怎么做 | 规模 | 交接 |
|---|---|---|---|---|---|
| 12 | **启动器算时区和日期**（`a57ba750` 那一半，`Launcher/TimeQuery.swift`）：「东京时间」「伦敦 3pm 是北京几点」「今天 + 30 天」「2027-01-01 还有几天」「12月25日 星期几」和英文说法，按计算器那一行出；↩ / ⌘C 时按那一刻重算；不给 Tab 补全；速查表一行 | 没有 | **照做**：Core `TimeQuery`（逐条照 mac 搬，正则源生成）；`Calculator.ResultFor` 在算式之后问它（`Result` 多一个 `WritesBack`，时区日期的不写回）；`LauncherModel.Refreshed` 在 Enter / 复制时按那一刻再算；速查表「启动器 · 输入」加一行。**时区表写 Windows 的时区 id**（工程没开 `InvariantGlobalization`，ICU 在 Win10 2004 起都有，但 Windows id 不靠它、`TimeZoneInfo.Local.Id` 也是这种名字、直接比得上），代价见 §2 第 1 条。单测 `TimeQueryTests` 期望值照 mac | 中 | R208 |
| 13 | **启动器搜得到设置里的每一行**（`036e71c2`）；**设置搜索认用户的说法、拼音和首字母**（`f0c40a27` S1 S2、`cdd7b64a` issue #86） | 启动器搜不到 Kitty 自己的设置；设置搜索只有三档（标题打头 / 标题里有 / 搜索词里有） | **照做**：`SettingsIndex.Rank` 后面加两档（3 = 启动器那一套 `LauncherMatch.Score`：几个词、全拼、首字母、中文界面里打英文，夹在中间的要带汉字或 ≥ 4 个字母；4 = 不打空格的中文按顺序出现在标题里，3 个字起）；登记表补 issue 里的说法（mac 那几行在 Windows 有对应的都补了）；`SettingsIndex.LauncherRows`：两个字起、最多 3 行、排在全部结果最后，没添加的插件不列，副标题「设置 › 翻译 · 高级」，行尾「设置」，色块和图标是那一页的，Enter 经 `ShowSettingsItem` 落到那一行描一圈。单测 `SettingsDiscoverabilityTests` | 中 | R209 |
| 15 | **截图翻译在 设置 › 翻译 里选「在浮窗里看 / 盖回原图」**（`f0c40a27` L1）；**浮窗上一键「盖回原图」**（`bbf72a35` `6931460b`） | 「把译文直接盖回截图上」「复制识别出的原文」两个开关在「高级」里；浮窗上没有 | **照做**：两行挪到外面「行为」最后，盖回那一行改成两段的「截图翻译：在浮窗里看 / 盖回原图」（键照旧）；截图翻译、截图工具栏的「翻译」交给浮窗时带上那块图（BGRA，和冻结帧 1:1，带标注）和它在屏幕上的位置（`TranslateOverlayShot`）；原文那一排右边多一颗「盖回原图」（截图关着时不给），点了浮窗收起、走 `ScreenshotTranslator`（**这次不再记原文**，mac 6931460b）、`PinHost.Show` 钉在框选的原处；慢了（0.6 s）提示「正在盖回原图…」；成了「已盖回原图」+「以后都这样」（设置已经是盖回时不给）；「⋯」菜单照 mac 重排（清空历史放最后一组）并加「截图翻译盖回原图」的勾 | 中 | R209 R210 |
| 32 | **翻译浮窗开机闲下来预排**（`77aecf62`）；**没选中字时划词不白等**（`11c0fc8a`）；快捷键叫出浮窗慢了记日志（`19c17aa2`） | 预排：**已有**（`TranslateHost.Prewarm`，开机 3 秒预建，PLAN-v2 §4.2）；UIA 读到空选区照样发 Ctrl+C 等 500 ms；没有慢日志 | 预排不改。**划词照做**：Core `SelectionRead.Outcome`——焦点是编辑框 / 组合框、框架是 Win32 / WinForm / WPF / XAML / DirectUI、TextPattern 读成功且选中是空的 = 确定没选中，不发 Ctrl+C（网页输入框的框架是 Chrome / Gecko，不信）。**慢日志照做**：`HotKeys.CurrentPress`（WM_HOTKEY 的消息时间 → 处理到它），划词 / 输入翻译露出后超过 150 ms 记 `hotkey.translate-slow total=… key-to-handler=… reading=… handler-to-shown=…`（Core `HotKeyLatency`，只有毫秒数） | 小 | R211 R212 |
| 33 | 数字换字淡入淡出（`c22c66ab`，启动器算式那一半） | Windows 的行每次整行重建、结果直接换字，没有 numericText 那种逐帧变形，也就没有 mac 那份字形缓存只涨不落 | **不适用 / 已有**（换字不带动画是和 mac 不一样的地方，记在 §1.2 L16 没做） | — | — |
| 37 | 快速打字删字时启动器不再顶到屏幕最上面、不再留一大块空白（`17c8252b`，和 `b8668fe0` `3bc57bae`） | **有同样的毛病**：`OverlayWindow.RequestHeight` 按眼下的高度比，弹簧刚起步又要回原来的高度时被跳过、停在高的那头；收起时不停弹簧，再呼出被拖回上一次要的高度 | **照做**：弹簧在走时同样的高度也照改；`ShowOverlay` 先停弹簧；变高 0.18 / 变矮 0.14 不回弹（mac panelTaller / panelShorter）。顶到屏幕最上面是 AppKit 把面板压回菜单栏下沿（`b7b55c65`），**不适用** | 小 | R214 |
| 38 | 刚点开的 App 启动完时不再抢走面板输入框的键盘（`f5e21770`） | Windows 的前台锁（ForegroundLockTimeout）本来就挡：用户在别的窗口里打着字时，后起来的程序只在任务栏闪，不抢前台 | **不跟**，手测 3004 核一次；真抢了再照 mac 做（记下呼出时正在启动的进程，它第一次 SetForegroundWindow 时把前台还回去） | — | — |
| 40 | 自己加的 AI 服务连旧网关时被拒的参数去掉重发（`e2f6c06b`） | 只在 400 / 422 降一档；max_tokens 没有退路 | **照做**：Core `AiEndpoint.Retry`（照 mac `AIService.retry`：原话提到 max_tokens 去掉它，原话提到 reasoning / thinking 不看状态码降一档，模型名带关键词的先去掉模型名；401/403/404/408/429/502–504 不重发）；`AiStreamRunner` 按「档位 + 去没去 max_tokens」记带法，正文露出来以后不重发，流里报的错同样认；Anthropic 不去 max_tokens；`TranslateError` 多存 `ServerMessage`（不进日志）。单测 `AiRetryTests` | 小 | R213 |
| 41 | 再打开翻译浮窗时卡片不再先闪「已中断」（`a9426e4b`） | Windows 收起时卡片照样标成中断，但再打开前先换内容、`Motion.FadeIn(_body)` 是从 0 淡入新内容，第一帧就是骨架 | **已有**（推断，没上机），手测 3005 核一次 | — | — |
| — | 浮层贴顶（`c9d57ed6` `e09fd569`）、往矮里收完多 1 pt（`4c228821`）、帧被外力改了（`b7b55c65`） | XAML 内容按窗口排、多出的往下裁；窗口边按像素取整（`MonitorLayout.Pixels`） | **不适用**（AppKit 的毛病） | — | — |

### 1.2 启动器整体对一遍 mac（PLAN-v38 §0）

对照的是 mac `Launcher/LauncherPanelView.swift`、`Shell/SearchLine.swift`、`Shell/Style.swift`、`Shell/ActionMenu.swift` 和 `mac-whisker/launcher.md`。已经一致的不列（宽 720、拖宽 560–1200、搜索线高 56 左右 18、行高 40、计算卡 64、分组标题 28、四周内缩 6、行内边距 10、图标 24、标题 14 medium、种类 12 tertiary、选中 / 悬停的底色和曲线、Ctrl 键帽错开、底栏高 36 左右 16、菜单行高 28 等）。

| # | 元素 | mac | Windows 原来 | 结论 |
|---|---|---|---|---|
| L2 | 底栏动词 | 12 regular，主色字（主动作只靠强调色键帽认） | SemiBold，主动作字是强调色 | **改了**（`Shell/Ui/PanelFooter.cs`，剪贴板同用） |
| L3 | 键帽 | 10.5，普通 medium 次要色，实心的 semibold | 11，全 SemiBold，主色字 | **改了**（`KeyCap.cs`、`Styles.xaml`，全 App） |
| L4 | 底栏左边色块 | 16 的色块在宽 24 的格子里、和种类名间距 10 | 没格子、间距 6 | **改了** |
| L5 | 搜索线字的起点 | 50 | 58（符号 22 + 10，空的标签栏还留 8） | **改了**（`SearchLine.cs`） |
| L6 L7 | 副标题、算式、空结果 | 13 | 14 | **改了**（新字号 `Kitty.FontSize.Subtitle`；Body 全局要不要换成 13 见 §2 第 6 条） |
| L8 | 分组标题 | 11 semibold | 12 | **改了**（全 App） |
| L9 | 面板改高度 | 变高 0.18 / 变矮 0.14 弹簧；连着打字、⌘K 菜单开着时直接到位 | 一律不带动画；弹簧用 settle 0.24 | **改了**（R214） |
| L10 | 入场 | 淡入 + 从上方 6 落下，settle 带 0.12 回弹 | glide 0.26 / 0.10 | **改了** |
| L13 L14 | 标题 / 副标题分宽度、行里间距 | 标题优先、副标题至少 44；间距 10 | 标题写死 MaxWidth 440；间距 8 | **改了**（标题宽按行宽 − 44 − 10 跟着面板变） |
| L15 | 选中的内置动作右边的全局快捷键 | 一个键一个键帽、间距 3 | 整串一个键帽 | **改了** |
| L17 | 种类色块渐变 | 下面一档不透明、和黑按 18% 混 | 下面 0.75 透明 | **改了**（全 App） |
| MD:67 | 兜底那一组「在文件里搜」 | 排在网页兜底**后面**，「在文件里搜「x」」，没副标题 | 第一行「在文件里找「x」」+ 副标题 | **改了**（Enter 照旧先是网页搜索） |
| MD:99 | 内置命令「设置」 | 落到 设置 › 启动器「空搜索框里列出常用」 | 开设置窗本身 | **改了** |
| MD:327 | Ctrl+K「放到主界面」的图标 | 四个方块 | 主页符号 | **改了**（Segoe GridView） |
| MD:364 | Shift+↑↓ 多选的读屏 | 「已选 N 个，标题」 | 「勾选了 N 项」 | **改了** |
| L1 | 底栏「更新到 x」 | 左边、种类名后面，下载圆圈图标 + 强调色字，没有键帽 | 右边，当动词 | **改了**（`PanelFooter.SetExtra`，就地提示出来时让开；Segoe 没有实心圆圈的下载符号，用 Download） |
| L11 L12 | 跟着选中滚动、40 / 64 两种行之间换选中时高亮的高度 | 同一条曲线动 | 直接跳 | **没做**（要把 `ScrollViewer.ChangeView` 换成按曲线采样的滚动，`LauncherListView` 的高亮高度加弹簧） |
| L16 | 计算结果 | 放不下先缩到 0.5、换字淡入淡出、等宽数字 | 截成省略号、直接换、没显式等宽 | **改了一半**：放不下先缩（占满剩下宽度的那一列里放只缩不放的 `Viewbox`，没有 0.5 的下限）；换字淡变、显式等宽数字**没做**（Segoe UI Variable 的数字默认就是等宽的，截图核一下） |
| L18 | 多选 | 行首 15 号勾选圆、勾中的行品牌色 0.14 底、底栏「已选 N 个 · 取消 Esc · 打开 N 个 ↩」 | 勾中的行铺悬停底，底栏不变 | **没做** |
| L23 | 打不开时的错误 | 面板里搜索线下面一行 28 高、12 号红字带三角 | 底部提示 | **没做** |
| L24 / MD:86 | 路径模式 | 第一行就是这个文件夹（标题文件夹名、副标题「上一级 · 这个文件夹」），没有分组标题，副标题写所在位置，最多 50 行 +「还有 N 项」，没读到时先留着上一次的、0.15 s 后才写「正在读取…」 | 「打开「X」」+ 整条路径、分组标题、500 行、马上清空 | **没做**（下一批；`C:\`、`%变量%`、`\\服务器` 这些写法照旧是平台差异） |
| MD:74 | 脚本看全文 / 全部输出 | 面板里原地换成高 320 的一页 | 单独一扇窗口 | **没做** |
| MD:76 | 脚本行的网址图标 | 下载到了就换上 | 统一脚本图标 | **没做** |
| L19–L22 / MD:403 MD:107 | Ctrl+K 菜单（宽 260、圆角 10、材质 + 阴影、快捷键纯文字、说明和快捷键都显示、过滤认两种语言）、面板下面两个角能拖 | — | — | **块 1 做了**（`Clipboard/ClipPalette.cs` 照 ActionMenu 改：宽 260、内缩 5、应用内亚克力、图标 12 主色、键位 11 号纯字、说明和键位都显示、0.35、空结果按菜单说、滚动条 Auto；`PanelResize` 下面两个角当下边。块 1 没做：阴影、从小放大、消失淡出、过滤认中文原文，写在 PLAN-v39 §6） |
| L25 | 发丝线 | 0.5 pt = 1 个物理像素 | 1 DIP（150–200% 是 1.5–2 像素） | **待定**（§2 第 6 条，全 App 的事） |
| — | 面板圆角 16、外圈 rim、退场淡出、挤压入场整扇窗口变形、高亮圆角 10→4（同心规则从 DWM 的 8 算出来）、SF Rounded、文字层级色用系统的 TextFillColor* | — | — | **做不到**（§6） |

### 1.3 翻译浮窗、翻译历史整体对一遍 mac

对照 mac `Translate/TranslatePanelView.swift`、`ProviderCardView.swift`、`DictionaryCardView.swift`、`HistoryView.swift`、`Shell/Style.swift` 和 `mac-whisker/translate.md`。已经一致的不列（默认宽 420、内边距 12、层间距 10、顶栏 28、语言胶囊、互换钮、图钉 / ⋯、原文框 76 高 15 号字、卡片内边距和标题行、正文 15 / 22、骨架尺寸、彗星光、完成 / 复制闪、光标、历史行 44、分组标题、范围胶囊等）。

| # | 元素 | mac | Windows 原来 | 结论 |
|---|---|---|---|---|
| T1 | 按钮悬停 / 按下 | plain 按钮，不冒底色、不换字色 | WinUI 默认模板：灰底、字变色（「翻译 ↩」悬停变灰底黑字） | **改了**（`TranslateWindow.Plain`：图标钮、带字的钮、语言胶囊、互换钮、「翻译 ↩」、空状态的按钮）。按下缩到 0.97 **没做** |
| T2 | 原文框焦点环 | 强调色 0.55 的线 + 外面 0.18 的光、0.12 s 淡变 | 不透明强调色 | **改了一半**：线改成 0.55；外圈的光和淡变没做（ponytail 注释） |
| T3 | 历史搜索框 | 卡片圆角、发丝线 | 控件圆角、没线 | **改了**（焦点环没做） |
| T4 | 源语言胶囊里的「自动」 | 没底、次要灰字、左右 4 | 有底 | **改了** |
| T5 | 骨架扫光 | 带子和条一样宽、正中 primary 0.14（浅色下变深） | 80 宽、白 0.35（浅色下发白） | **改了** |
| T8 | 浮窗改高度 | 变高 0.18 / 变矮 0.14；出字时、不到 8 时直接到位 | 直接跳 | **改了**（逐帧 MoveAndResize，同剪贴板 / 启动器那条路；弹簧没走完时按终点比、收起和再呼出时停掉） |
| T13 | 错误卡颜色 | systemRed / systemOrange，底 0.05、描边 0.18，深浅一样 | Windows 的 #C42B1C / #9D5D00，深色 0.086 / 0.24 | **改了**（图标照旧用系统的 Critical / Caution） |
| T14 T15 T16 | 原文那一排 | 一排 spacing 12、左缘 12、星标右缘 12、「翻译 ↩」往外让 4；「替换原文」13 medium；截图翻译来的有「盖回原图」 | 间距、边距偏宽；替换原文 12 号 | **改了**（按 Windows 24 宽的图标钮换算：图标间距 4、左右 6；带字的钮 13 medium、无内边距） |
| T17 | 「⋯」菜单 | 翻译历史 / 导出 › / 共 N 条 ─ 复制即译 / 截图翻译盖回原图 ─ 设置… ─ 清空历史… | 清空历史在第 2 项，没有盖回的勾 | **改了**（R210） |
| T18 | 最窄 | 360，窄时先收掉「自动」 | 420 | **改了**（不到 400 宽不带「自动」小字，是按宽度估的；mac 是放不下才换） |
| T19 | 原文框第一行、占位字 | 离框顶 8 + 6、tertiary | 离顶 8、secondary | **改了** |
| T20 T21 | 空状态 | 不叠两层边距、三行之间 6；主按钮强调色胶囊；另有「启用的服务只能查单词」一态 | 两层边距（可能被裁）、方角系统按钮；没有那一态 | **改了**（「只能查单词」那一态：原文不是单词、启用的服务都只能查词时说「启用的服务只能查单词」+ 一句说明 + 同一颗按钮，`TranslateCoordinator.OnlyDictionaries`） |
| T22 | 历史行右边 | 时间在上、星标 10 在下；「已复制」带对勾图标、tertiary；两行间距 2 | 左右排、星标 11、「✓ 已复制」强调色 | **改了** |
| T26 T27 | 读音行、正在朗读 | 读音主色字、小喇叭 11 号 18 × 16 平时 0.7；读着时实心喇叭、颜色不变 | 次要色、12 号 20 × 18、读着时强调色 | **改了**（波纹动的那一下没做：Segoe 没有可变色的喇叭） |
| T28 | 互换钮旋转 | glide 弹簧 | 0.3 s 关键帧 | **改了** |
| T29 | 小处 | 错误卡按钮间距 8、光标离字 1.5、模型名和服务名按基线对齐、⋯ 字形贴右、复制换对勾淡变 | 6、1、上边距凑、居中、直接换 | 间距和光标**改了**，后三样**没做** |
| T6 T7 | 「思考中」高光扫过字、正文超 8 行时上下渐隐 | 字当遮罩的扫光；一行高的透明度遮罩 | 透明度呼吸；没做 | **没做**（要 `CompositionMaskBrush` + `GetAlphaMask` / `CompositionVisualSurface`，下一批） |
| T9 T10 T23 | 卡片收起展开、结果区换状态、历史列表的动效 | 滑入 + 淡入、箭头转 180°；settle 交叉淡变；删一行淡出缩到 0.96、换范围交叉淡变 | 直接切 | **没做**（下一批） |
| T12 | 深色下卡片顶部高光 | 1 pt white 0.12 渐隐到 40% | 没有 | **改了**（并进描边：深色下从上往下 white 0.22 → 0.10 的渐变，高对比度不画） |
| T11 / 菜单放大 | 「翻译 ↩」从 0.6、复制即译胶囊从 0.85 放大淡入；Ctrl+K 菜单从 0.92 | 只淡入 | **待定**：`Shell/Motion.cs` 顶上写着 0.1.0 用户定的「全 App 不做从小放大」，新规矩推不推翻它要用户说（§2 第 7 条） |
| T24 T25 | 卡片 / 原文框圆角 10、发丝线 1 物理像素 | — | 8、1 DIP | **待定**（§2 第 6 条） |
| MD:106 | 翻译服务的图标按官网取（哔哩哔哩 Index 是官网图标） | — | 色块「哔」 | **没做**（要把 mac `Translate/ServiceIcons.swift` 搬过来：从地址推官网、取网站图标、缩到 128 存起来、7 天后台重取、本机和内网不取） |
| MD:404 | 翻译历史 Ctrl+K 过滤认两种语言 | — | 只认显示的那种 | **交给块 1**（同一个 `ClipPalette`） |
| — | 浮窗圆角 16、自己画的阴影、关掉时替身淡出；语言菜单 / ⋯ / 右键菜单的外框 | — | DWM 8、系统阴影和亚克力；MenuFlyout | **做不到**（§6） |

## 2. 替用户定的

1. **时区表用 Windows 的时区 id**（不用 IANA）：不靠 ICU、本机时区的 id 直接比得上。Windows 一个时区管好几座城（北京 / 香港都是 China Standard Time，柏林 / 罗马 / 阿姆斯特丹 / 苏黎世都是 W. Europe Standard Time），规则和 IANA 那几座一样；
   **本机时区不在表里写名字时取表里第一座**：在香港的人「伦敦 3pm」右边小字写「北京」（mac 写「香港」）。mac 的 GMT 是固定 +0，Windows 的「GMT Standard Time」是伦敦（有夏令时），所以 GMT 那一行写 UTC。
2. **划词「信得过的空选区」认 UIA 的框架**：编辑框 / 组合框、框架是 Win32 / WinForm / WPF / XAML / DirectUI 才算（mac 认 AXTextField / AXTextArea / AXComboBox、不认网页区域）；Chromium / Electron / Firefox 里的输入框（框架 Chrome / Gecko）报空照旧发 Ctrl+C。
   Word、记事本的富文本这类文档控件（Document）照旧发 Ctrl+C。
3. **浮窗「盖回原图」用截图翻译交过来的那张图**（选区 + 标注，和冻结帧 1:1），钉图钉在选区的物理像素位置；「窗口截图带阴影」那条路截出来的图比选区大，钉上去会被压回选区大小（少见，没另外处理）。
4. **启动器面板改高度带动画**的规则照 mac（停下打字后的变化、关 Ctrl+K 菜单后回到结果的高度带动画；连着打字、打开菜单时直接到位），弹簧照 mac 的时长；剪贴板面板共用这条路，跟着变成 0.18 / 0.14。
5. **翻译浮窗最窄 360**，窄时按宽度（< 400）收掉「自动」小字，不是 mac 那种放不下才换；语言名照旧不截。
6. **全局刻度只改了 mac 全 App 一样、Windows 也只在这几处用的**：键帽 10.5、分组标题 11、错误卡颜色、种类色块渐变、底栏动词；**正文 / 副标题 14 → 13（Body）、卡片圆角 8 → 10、发丝线 1 物理像素没改**，它们牵动全 App（设置窗、便签、截图），留给主会话和块 6 一起定，这一块只在启动器加了 13 号的 `Kitty.FontSize.Subtitle`。
   卡片圆角 10 有个代价：窗口是 DWM 的 8，卡片会比窗口还圆。
7. **「从小放大」的入场没做**（「翻译 ↩」0.6、复制即译胶囊 0.85、Ctrl+K 菜单 0.92）：`Shell/Motion.cs` 记着 0.1.0 用户反馈后定的「Windows 全 App 不做从小放大」，新规矩（样式一律照 mac）推不推翻它，要用户说。
8. **Ctrl+K 菜单、面板拖角**是 `Clipboard/ClipPalette.cs`、`PanelResize` 的事，交给块 1，这一块没动。

## 3. 交接（要 Windows 那边做的）

### R208 启动器算时区和日期
- **改了什么**：`KittyTools.Core/TimeQuery.cs`（新）、`Calculator.cs`（`Result.WritesBack`、`ItemFor` / `ResultFor` 多 `nowUtc` / `zone`）、`Launcher/LauncherModel.cs`（`Refreshed`，Enter 和 `Copy` 里用）、`Settings/ShortcutsSheet.cs`（一行）、`L10nTable.Panels.cs`；单测 `TimeQueryTests.cs`。
- **先核对**：编译（正则是 `[GeneratedRegex]`，`TimeQuery` 是 `static partial class`）；`TimeQueryTests` 全过——中文日期格式靠 zh-CN 的 `dddd` 是「星期二」、`HH:mm` 是「00:30」；英文那条靠 en-US 的 `{0:t}` 是「12:30 AM」、`{0:dddd, MMM d}` 是「Tuesday, Dec 8」（测试机是 en-GB 时 AM 可能是小写，断言只看「Tomorrow」开头和「12:30」）。
  `ThroughCalculator` 九条都要出得来：要是哪条被单位换算 / 汇率先认走了，看 `Calculator.Convert`、`ExchangeRates.RequestFor` 的正则，别改期望值。`CalculatorMacTests` 照旧全过。
- **要你们做**：手测 2940–2947；英文界面看一遍。

### R209 设置搜索、启动器里的设置项、截图翻译挪出「高级」
- **改了什么**：`Core/SettingsIndex.cs`（`Rank` 两档、`AppearsInOrder`、`LauncherRows`、`FromLauncher`、`LauncherPrefix`；登记表的说法；`translate.overlay` 标题改「截图翻译」、和 `translate.copyRecognized` 一起挪到外面）、`Core/PanelFooterText.cs`（种类「设置」、动词「打开设置」）、`Shell/Ui/KindTile.cs`（那一页的家族色和图标）、`Launcher/LauncherModel.cs`（结果最后接上、Enter 落行）、`Settings/SettingsWindow.Find.cs`（`SearchablePages`、`Shown` 改 internal）、`SettingsWindow.cs`（`PageGlyph`、`FamilyForPage` 改 internal）、`SettingsWindow.Translate.cs`（两行挪到「行为」）；单测 `SettingsDiscoverabilityTests.cs`。
- **先核对**：`SettingsIndexTests` 全过（`EveryItemIsAnchoredOnce` 照旧：两行的锚点挪了位置但还是各一次）；`SettingsDiscoverabilityTests` 的「an」< 40、「ai」< 5 是 mac 的上限，Windows 的登记表行数不一样，**超了先看是哪几行凑上的**（`Rank == 3` 的那几项），是规则漏了就改规则，确实是 Windows 多出来的合理命中就在报告里写清再调上限。
  启动器打「盖回」「显示」看速度：每打一个字多扫一遍 ~250 行登记表（第一次算拼音，之后缓存）。
- **要你们做**：手测 2948–2959。

### R210 翻译浮窗上的「盖回原图」
- **改了什么**：`Translate/TranslateCoordinator.cs`（`TranslateOverlayShot`、`OverlayShot`，换来源 / 清空 / 收起时清掉）、`TranslateWindow.cs`（`_overlay` 按钮、`SetOverlayShot`、⋯ 菜单）、`TranslateHost.cs`（`ShowRecognized(text, shot)`、`OverlayInPlace`）、`Screenshot/ScreenshotTranslator.cs`（`records` 参数）、`ScreenshotSession.cs`（交图）。
- **先核对**：钉上去的位置和框选的一样（多屏、150% 缩放各一次）：`PinHost.Show(png, 选区的物理像素框)`，png 和选区 1:1（`ExportPngAsync` 的注释这么写的，没在真机上量）；浮窗开着时去 设置 › 通用 › 功能 关掉截图 → 「盖回原图」消失（`RefreshSourceArea` 要在功能开关变了时被调到；没调到的话下次打开浮窗才消失，点了也只响一声）。
- **要你们做**：手测 2960–2969。

### R211 划词不白等
- **改了什么**：`Core/SelectionRead.cs`（新）、`Translate/SelectionReader.cs`（读焦点元素的 `CurrentControlType` / `CurrentFrameworkId`，一段选区都没有当 ""）；单测 `TranslateHotkeyTests`。
- **先核对**：编译（`focused->CurrentControlType`、`CurrentFrameworkId` 是 CsWin32 生成的属性，同 `MenuReader` 用的 `CachedControlType`）；在记事本（Win11 新记事本是 XAML 的 RichEditBox，控件类型应该是 Edit）、设置的搜索框、Word、Chrome 地址栏、Chrome 网页输入框、VS Code 里各不选字按一次划词，看日志：前两个 `selection.empty-input`，后几个照旧 `selection.clipboard` / `selection.none`。
  **不选字时 Ctrl+C 会拷整行的编辑器**（VS Code 是 Chrome 框架，不受影响）照旧。
- **要你们做**：手测 2970–2974。

### R212 快捷键叫出翻译浮窗慢了记日志
- **改了什么**：`Core/HotKeyLatency.cs`（新）、`Shell/HotKeys.cs`（`CurrentPress`，`GetMessageTime`，`NativeMethods.txt` 加了它）、`ShellRuntime.cs`、`TranslateHost.cs`。
- **先核对**：`HotKeys.Fire` 里 `Pressed` 回调结束后 `CurrentPress` 清掉；托盘、启动器打开的不记；日志里只有毫秒数。
- **要你们做**：手测 2975–2976。

### R213 AI 参数被拒时去掉重发
- **改了什么**：`Core/AiEndpoint.cs`（`AiAttempt`、`Retry`）、`Translate/TranslateHttp.cs`（`TranslateError.ServerMessage`，`Describe` 带上）、`Providers/AiStream.cs`（按带法重发、记带法、流里的错也认）、`AiServiceProvider.cs`（Anthropic `keepsMaxTokens: true`）；单测 `AiRetryTests`。
- **先核对**：`AiStreamRunner.RunAsync` 里 `catch … when (… is { } next)` 的 `next` 在 catch 里能用；流里报错那一支 `break` 跳出的是读事件的循环；智谱、哔哩哔哩 Index 照常（它们的请求体有 max_tokens，`canDrop` 是 true，同 mac）。
  mac 的端到端假网关测试（URLProtocol）没搬：要的话在 Windows 起一个 `HttpListener` 回 500「Invalid reasoning effort: none」→ 400「Unsupported parameter: 'max_tokens'」→ 200，看请求体。
- **要你们做**：手测 2977–2980。

### R214 面板改高度的弹簧、入场
- **改了什么**：`Shell/OverlayWindow.cs`（`RequestHeight` 弹簧在走时照改、`ShowOverlay` 先停、0.18 / 0.14、入场 settle + 0.12）、`Shell/Motion.cs`（`Entrance` 的 `spring`、float 的 `CurveTo`）、`Launcher/LauncherPanel.xaml.cs`（`AnimatesHeight`）。
- **先核对**：启动器 `z` 打了马上删、来回快按二十下：最后只剩搜索框、下面没有空白；剪贴板换范围的高度动画照旧顺；关了系统动画时直接到位。
- **要你们做**：手测 2981–2985。

### R215 样式对齐（启动器、翻译浮窗、翻译历史和共用件）
- **改了什么**：§1.2 §1.3 里标「改了」的那些。共用件（`KeyCap`、`PanelFooter`、`SearchLine`、`KindTile`、`Styles.xaml` 的键帽 / 分组标题字号、错误卡颜色）剪贴板、设置窗也跟着变——同 mac 全 App 一套；块 1、块 6 已经知道（共享笔记 + 发了消息），并的时候撞了以这一块的值为准、除非那边有更新的 mac 依据。
- **先核对**：浅、深、高对比度各截一张启动器（有结果、计算、空结果、Ctrl+K 开着）、翻译浮窗（空、三张卡出字中、错误卡、单词卡、窄到 360）、翻译历史；高对比度下 `Plain` 设的悬停底色是平时那一份、键帽次要色字对比度够不够（不够就只在高对比度下换回 PrimaryText）。
  `TranslateWindow` 的高度弹簧和拖边（`_resize.IsSizing`）、`OnWindowChanged`（`_resizing`）不打架；流式出字时不动画。
- **要你们做**：截图推 `windows-shots` 的 `0.6.0-v41/`；手测 2986–3009。

## 4. 手测（2940–3009，写法照 `HANDTEST.md`，进 `HANDTEST.md` 时放在「PLAN-v41」一节）

**启动器算时区和日期（R208）**
- [ ] 2940. Alt+Space 打「东京时间」→ 计算那一行：大字是东京现在几点（和本机不是同一天时前面写「明天」「昨天」），右边小字「东京 · 12月8日 星期二」这种；Enter 粘贴的就是大字那串，Alt+C 剪贴板历史里多一条（算式 `12*3` 的 Enter 粘贴也记一条，原来不记）。「日本时间」右边写「日本」、「Tokyo time」写「Tokyo」。
- [ ] 2941. 「伦敦 3pm 是北京几点」「3pm London to Tokyo」「伦敦 下午3点」（没写目标城市 → 换成本机时间）→ 各出一行，钟点对。
- [ ] 2942. 「今天 + 30 天」「30 天后」「in 2 weeks」「3个月后」→ 那一天（带星期）；「今天 + 999999 年」→ 不出这一行。
- [ ] 2943. 「2027-01-01 还有几天」「距离 12月1日」「days since 2026-12-01」→ 「还有 N 天」/「已过去 N 天」，右边小字是那一天；不写年份、今年已经过了的取明年。
- [ ] 2944. 「12月25日 星期几」「what day is Dec 25」→ 星期几；「2月30日 星期几」→ 不出。
- [ ] 2945. 不出一行的：「东京」「3pm」「罗马尼亚时间」「chrome time」「iphone 15」「12*3」照旧是算式 36。
- [ ] 2946. 「东京时间」那一行按 Tab → 不写回搜索框；「12*3」按 Tab 照旧写回 36。启动器开着放过一分钟再 Enter → 粘出去的是这一刻的钟点。
- [ ] 2947. 英文界面：「Tokyo time」→「Tomorrow 12:30 AM」这种、右边「Tokyo · Tuesday, Dec 8」；速查表 启动器 · 输入 多了「时区和日期」那一行。

**设置搜索和启动器里的设置项（R209）**
- [ ] 2948. 设置窗左上角搜「原图」→ 设置项第一行「截图翻译」、写在「翻译」；点它 → 翻译页「行为」那一行描一圈。
- [ ] 2949. 搜「截图 翻译」「jietufanyi」「jtfy」「覆盖」→ 都有「截图翻译」。
- [ ] 2950. 搜「这些停用」（字按顺序、中间隔着字）→ 有「快捷键 › 在这些应用里停用」；搜「an」「ai」→ 不会列出一大片。
- [ ] 2951. 搜「GIF」→ 侧栏留着「录制」页。搜「定时清空」→ 第一行「自动清空普通历史」；「清空历史」→ 剪贴板「立即清空普通历史…」、截图「打开或清空截图历史」都在；「默认搜文件」「搜文件」→ 第一行「建了索引的位置」；「工作流」「workflow」→「脚本命令」。
- [ ] 2952. 设置 › 翻译「行为」一组最下面两行：「截图翻译」两段「在浮窗里看 | 盖回原图」（新装在浮窗里看），下面「截图翻译时复制识别出的原文」开关；「高级…」里只剩译文字号、面板大小、换行接起来。原来开着「把译文直接盖回截图上」的升级上来停在「盖回原图」。
- [ ] 2953. 选「盖回原图」→ 截图翻译留在截图页里盖回；改回「在浮窗里看」→ 弹翻译浮窗。
- [ ] 2954. 启动器打「盖回」→ 结果最下面一行「截图翻译」、副标题「设置 › 翻译」、左边翻译的色块、行尾「设置」、底栏动词「打开设置」；Enter → 启动器收起、设置窗开到翻译页那一行描一圈。
- [ ] 2955. 设置项那一行按 Ctrl+K → 第一项「打开设置」是齿轮图标。启动器打「显示」→ 设置项最多 3 行、排在应用、动作、网页搜索、「在文件里搜」后面；只打一个字 → 不出设置行；打「记事本」这类本来就有结果的 → 第一行还是应用。
- [ ] 2956. 没添加保持唤醒插件时打「屏幕也不熄」→ 没有设置行（有「添加…插件」那一行）；添加了再打 → 出保持唤醒的那一行，Enter 推进到它的页。
- [ ] 2957. 打「译文字号」→ 副标题「设置 › 翻译 · 高级」，Enter 打开翻译的「高级」那一页、那一行描一圈。
- [ ] 2958. 英文界面打「overlay」「workflow」→ 出英文标题的设置行，副标题「Settings › Translate」。
- [ ] 2959. 设置 › 通用 › 功能 关掉翻译 → 启动器照样搜得到翻译的设置行（关着的功能的页不藏，同侧栏）。

**翻译浮窗上的「盖回原图」（R210）**
- [ ] 2960. 「截图翻译」选「在浮窗里看」，截图翻译框一段外文 → 浮窗原文那一排右边多一颗「盖回原图」（图标 + 字）；划词、输入翻译、复制即译的浮窗上没有它。英文界面叫「Show on Image」。
- [ ] 2961. 点「盖回原图」→ 浮窗收起，过一会儿框选的那块原地钉上一张盖好译文的图（位置和刚才框的一样，150% 缩放的屏也对），提示「已盖回原图 · 钉在框选的原处」带「以后都这样」。慢的时候先出「正在盖回原图…」。
- [ ] 2962. 点「以后都这样」→ 设置里「截图翻译」变成「盖回原图」；不点 → 不变。设置已经是盖回时（比如在 ⋯ 里勾上了）提示上没有这颗。
- [ ] 2963. 截图（Ctrl+Shift+A 那种），框好后画个箭头，点工具栏「翻译」→ 浮窗上同样有「盖回原图」，钉上去的图带着箭头。
- [ ] 2964. 开着「截图翻译时复制识别出的原文」和「自动复制译文」：浮窗里出了译文、剪贴板是译文；再点「盖回原图」→ 剪贴板还是译文（没被原文顶掉），剪贴板历史里原文只有一条。
- [ ] 2965. 框一块只有图标没有字的 → 点「盖回原图」→ 提示「没有识别到文字 · 可以把选区框大一些再试」，不钉图。框一段字后把翻译服务全关掉再点「盖回原图」→ 只有一条「翻译失败 · <原因>」，不钉图。
- [ ] 2966. 浮窗开着时去 设置 › 通用 › 功能 关掉截图 → 「盖回原图」不在了（或者点了只响一声）。
- [ ] 2967. 浮窗右上角「⋯」→ 顺序：翻译历史、导出 ›、共 N 条 · 收藏 M ─ 复制即译、截图翻译盖回原图 ─ 设置… ─ 清空历史…；「截图翻译盖回原图」的勾和设置一致，在这里勾上设置页的选单跟着变。
- [ ] 2968. 截图翻译浮窗出来后，在原文框里改几个字 Enter 重译 → 「盖回原图」还在（用的还是那张图）；清空、划词一段新的 → 没了。
- [ ] 2969. 浮窗收起再用输入翻译打开 → 没有「盖回原图」。

**划词不白等（R211）**
- [ ] 2970. 记事本里放好光标、不选字，按划词翻译 → 浮窗马上出来（以前要等约半秒），说「没取到选中的文字」，日志 `selection.empty-input framework=…`。
- [ ] 2971. 设置的搜索框、文件资源管理器地址栏里不选字按划词 → 同样马上出来。
- [ ] 2972. 记事本里选中一句按划词 → 照常翻这一句。
- [ ] 2973. Chrome 网页里的输入框、VS Code 编辑区里不选字按划词 → 照旧（日志 `selection.clipboard` 或 `selection.none`，不是 empty-input）。
- [ ] 2974. Word 正文里选中一段按划词 → 照常翻（Word 是文档控件，没选字时照旧走 Ctrl+C）。

**慢了记日志（R212）**
- [ ] 2975. 在 Chrome 网页里（UIA 读不到、要等 Ctrl+C 兜底）不选字按划词翻译 → 日志 `hotkey.translate-slow entry=selection total=…ms key-to-handler=…ms reading=…ms handler-to-shown=…ms`（reading 那一段约 500 ms）；记事本里选中字再按、平时快的时候没有这一行。
- [ ] 2976. 托盘菜单、启动器打开的输入翻译 → 不记。

**AI 参数被拒时重发（R213）**
- [ ] 2977. 加一个自定义 AI 服务指向会拒「reasoning_effort: none」的网关（旧版 LiteLLM；或自己用 HttpListener 回 500「Invalid reasoning effort: none」）→ 翻译照常出来；同一个服务再翻一次只发一次请求。
- [ ] 2978. 网关回 400「Unsupported parameter: 'max_tokens' … Use 'max_completion_tokens'」→ 去掉 max_tokens 重发、照常出来。
- [ ] 2979. Key 填错（401）→ 照常报「密钥无效或没有权限」，不重发；限流 429 不重发。
- [ ] 2980. 智谱、哔哩哔哩 Index、OpenAI 官方照常。

**面板改高度、入场（R214）**
- [ ] 2981. 启动器打 z 马上删掉、z ⌫ 来回快按二十多下 → 最后只剩搜索框、下面没有一大块空白，面板不跑出屏幕。
- [ ] 2982. 启动器打一个会慢慢冒出文件结果的词，停手 → 文件结果到了以后面板平滑长高（0.18 s）；连着打字时直接跳。
- [ ] 2983. 启动器 Ctrl+K 打开菜单 → 面板一下子长够；Esc 关菜单 → 平滑回到结果的高度。
- [ ] 2984. 剪贴板换范围（Tab）让面板变高再马上 Esc 收起、1 秒内在别的屏再呼出 → 高度是这次内容的，不被拖回去。
- [ ] 2985. 剪贴板 / 启动器呼出：内容从上方 6 落下、略带一点回弹；系统设置里关了动画效果 → 只淡入。

**样式对齐（R215）**
- [ ] 2986. 启动器底栏：左边色块和行图标那一列对齐、和种类名隔 10；有新版本时「更新到 x」（下载图标 + 粉字）在种类名后面，复制了东西出就地提示时它让开；动词是普通粗细的主色字，主动作的键帽强调色实心；普通键帽字是灰的、比以前小一点。
- [ ] 2987. 搜索框里的字和行标题左边对齐（都从 50 起）；剪贴板加了筛选标签时标签和字之间空 6、没有标签时不留空。
- [ ] 2988. 启动器行的副标题、计算卡的算式、「没有结果」那一行比标题小一号（13）；分组标题 11。
- [ ] 2989. 把启动器拖到最宽，搜一个很长名字的应用 → 标题能放更长（以前到 440 就截）；副标题至少还留一小截。
- [ ] 2990. 选中一个设了全局快捷键的内置动作 → 右边的快捷键一个键一个键帽（Ctrl、Shift、S 三个）。
- [ ] 2991. 种类色块下面一截比上面深一点、不透明（深色背景上看不出透出底色）。启动器算一个很长的式子（`123456789*987654321*12345`）→ 结果大字缩小放下、不截成省略号。
- [ ] 2992. 启动器打一个没有本地结果的词 → 先是网页搜索那几行，「在文件里搜「x」」在它们后面、没有副标题；Enter 还是网页搜索。
- [ ] 2993. 启动器内置命令「设置」→ 设置窗开到启动器页「空搜索框里列出常用」那一行。Ctrl+K「放到主界面」的图标是四个方块。
- [ ] 2994. 讲述人开着，启动器文件搜索里 Shift+↓ 勾几行 → 念「已选 N 个，<那一行的标题>」。
- [ ] 2995. 翻译浮窗：鼠标停在语言胶囊、互换钮、图钉、⋯、原文那一排的图标、「替换原文」「盖回原图」、「翻译 ↩」上 → 都不冒灰底、字色不变（「翻译 ↩」悬停还是强调色实心白字）。
- [ ] 2996. 源语言是自动时胶囊里的「自动」是灰字、没有底；把浮窗拖窄到 400 以下 → 「自动」小字收掉；最窄能拖到 360。
- [ ] 2997. 点进原文框改字 → 边框是淡一点的强调色（不是实心粉）；空的原文框占位字比正文浅一档；第一行字离框顶比以前多一点。
- [ ] 2998. 原文那一排：朗读图标的左缘和原文的字左对齐，星标的右缘和下面卡片右上角的图标同一条线；「翻译 ↩」胶囊比星标往外一点。
- [ ] 2999. 没有启用的翻译服务时 → 空状态完整没被裁，「打开翻译设置」是强调色胶囊按钮；空浮窗的三行快捷键挨得紧一点（间距 6）。只开着有道词典时翻一句话 → 结果区「启用的服务只能查单词」+「翻译句子要再启用一个翻译服务」+ 按钮（不再像没开始翻译那样列三个入口）；翻一个单词照常出词典卡。
- [ ] 3000. 等结果时骨架上的扫光：浅色下是一道略深的带子扫过（不是发白），带子和条一样宽。
- [ ] 3001. 把一个服务的 Key 改错 → 橙色错误卡（底很淡、描边淡橙）；断网翻译 → 红色错误卡；「重试」「打开设置」之间间距 8。
- [ ] 3002. 查一个英文单词 → 读音「美 /…/」是正文颜色、小喇叭小一号略淡，点了读的时候喇叭变实心、颜色不变。
- [ ] 3003. 连按互换钮 → 箭头转半圈带一点弹性；翻长文时浮窗平滑长高、出字时不一卡一卡地动画。深色下结果卡顶边有一道淡淡的高光、往下渐隐。

**已有 / 不跟的核一次**
- [ ] 3004.（#38）点开一个启动慢的程序（刚开机后的 Word、Photoshop），马上呼出剪贴板打字搜 → 那个程序起来时面板不丢键盘（Windows 的前台锁挡着，它只在任务栏闪）。丢了就记下来，照 mac f5e21770 做。
- [ ] 3005.（#41）开两三个大模型服务，Alt+T 翻一段英文，趁卡片还在等 / 出字时 Alt+T 收起、马上再 Alt+T 打开，来回十几次 → 卡片直接是等待的骨架或在出字，从不先闪红字「已中断，点重试重新翻译」。
- [ ] 3006.（#32）开机后第一次按划词 / 输入翻译 → 浮窗和以后几次一样快（开机 3 秒预建过）。

**翻译历史（R215）**
- [ ] 3007. 浮窗 Ctrl+H 打开历史 → 搜索框是卡片圆角、有一条细边；行右边时间在上、收藏的星标（小一号）在下。
- [ ] 3008. 历史里 Ctrl+1 复制一条 → 那一行右边换成「✓ 已复制」（对勾图标、灰字），不是粉色。
- [ ] 3009. 深色、高对比度下把上面 2986–3008 看一遍。

## 5. 更新日志建议（0.6.0，主会话收进 `changelog.json`）

```json
{ "type": "feat", "scope": "启动器", "text": "能算时区和日期：「东京时间」「伦敦 3pm 是北京几点」「今天 + 30 天」「2027-01-01 还有几天」「12月25日 星期几」，英文说法也认，Enter 粘贴结果", "textEn": "The Launcher handles time zones and dates: “Tokyo time”, “3pm London in Beijing”, “today + 30 days”, “days until 2027-01-01”, “what day is Dec 25”; Enter pastes the result" },
{ "type": "feat", "scope": "启动器", "text": "搜得到设置里的每一行，Enter 打开设置、落到那一行", "textEn": "The Launcher finds every row in Settings; Enter opens Settings at that row" },
{ "type": "feat", "scope": "设置", "text": "设置搜索认更多说法：空格隔开的几个词、拼音和首字母、按顺序打的几个字，也认用户在反馈里的叫法（「原图」「定时清空」「工作流」）", "textEn": "Settings search understands more: several words, pinyin and initials, characters typed in order, and the words people use in feedback" },
{ "type": "feat", "scope": "翻译", "text": "截图翻译在 设置 › 翻译 里选「在浮窗里看 / 盖回原图」；截图翻译的浮窗上一键「盖回原图」，钉在框选的原处", "textEn": "Choose how screenshots are translated in Settings › Translate (In the Panel / On the Image); the panel from a screenshot translation has Show on Image, pinned where you selected" },
{ "type": "perf", "scope": "翻译", "text": "输入框里没选中字时按划词翻译不再白等半秒", "textEn": "Translate Selection no longer waits half a second when nothing is selected in a text field" },
{ "type": "fix", "scope": "翻译", "text": "自己加的 AI 服务连到较旧的模型网关时，不认关掉思考的参数或输出上限的参数就整个报错；现在被拒时去掉那个参数重发", "textEn": "Custom AI services behind older model gateways no longer fail outright when the gateway rejects the parameter that turns off reasoning or the one that limits output length; the request is sent again without it" },
{ "type": "fix", "scope": "启动器", "text": "快速打字删字后面板不再留一大块空白；收起后马上再呼出不再停在上一次的高度", "textEn": "The Launcher no longer leaves a big blank area after quick typing and deleting, or opens at the previous height right after closing" },
{ "type": "ui", "scope": "启动器", "text": "启动器、翻译浮窗和翻译历史的字号、间距、键帽、按钮、颜色和动效照 mac 对齐", "textEn": "Launcher, Translate panel and translation history now match the Mac version’s type sizes, spacing, key caps, buttons, colors and motion" }
```

## 6. `MAC-DIFF.md` 要改的

**删掉**（照 mac 改了）：
- 「启动器」那条里「普通搜索的兜底那一组第一行有「在文件里找」（mac 没有，跟不跟另议；PLAN-v25）」。
- 「启动器内置命令「设置」照旧开设置窗本身（mac 落到启动器页）」。
- PLAN-v29 那一节「启动器 Ctrl+K「放到主界面」的图标是 Segoe 的主页符号（mac 四个方块）」。
- PLAN-v30 那一节「Shift+↑↓ 多选照旧念「勾选了 N 项」（mac「已选 N 个，标题」）」。
- 截图翻译盖回截图上那条里「设置在 翻译 › 高级」之类的位置说法（如果有），改成「设置 › 翻译『截图翻译：在浮窗里看 / 盖回原图』」。

**加上**（「长期例外」一节，PLAN-v41）：
- **启动器算时区**：时区写 Windows 的 id，一个时区管几座城时本机时区的名字取表里第一座（在香港写「北京」），GMT 按 UTC 算（Windows 的 GMT Standard Time 是伦敦、有夏令时）。
- **划词不白等**：只信系统控件框架（Win32 / WinForm / WPF / XAML / DirectUI）里编辑框报的空选区（mac 认 AX 的文本框 / 文本区 / 组合框）。
- **启动器、翻译浮窗、翻译历史里做不到的**：面板圆角 8（DWM 只有 8 / 4 两档，mac 16）、外圈的发丝线和顶部高光由 DWM 画、退场不淡出（要放弃系统亚克力）、挤压入场只缩放内容（DWM 的外框跟不上逐帧改尺寸）、列表高亮圆角 4（同心规则从 8 算出来，mac 10）、
  计算结果和键帽用 Segoe UI Variable（SF Pro Rounded 不能用）、图标是 Segoe Fluent Icons 一一对应（没有 SF 符号的粗细和可变色：朗读时的喇叭不动波纹）、文字层级色用系统的 TextFillColor*（照 mac 的 tertiary 0.26 对比度只剩约 2:1）、语言菜单 / ⋯ / 右键菜单的外框是系统的 MenuFlyout。
- **还没对齐、下一批做的**（写进「还没对齐」）：启动器跟着选中滚动和高亮高度的动画、计算结果换字淡变、多选的勾选圆和底栏、打不开时面板里的错误行、路径模式第一行和读取中的样子、脚本输出在面板里原地显示、脚本网址图标；
  翻译「思考中」的扫光和正文上下渐隐、卡片收起展开和结果区交叉淡变、历史列表动效、原文框外圈的光、按下缩到 0.97、模型名和服务名按基线对齐、翻译服务按官网取图标（mac ServiceIcons）。
- **待用户定**：全 App 正文 13（现在 14）、卡片圆角 10（现在 8）、发丝线 1 物理像素、「从小放大」的入场（0.1.0 定的不做）。

## 7. 细节核对表

2026-12-11 主会话要求「多注意每一个功能的细节」：每个 mac 提交从头读 diff 和 mac `HANDTEST.md` 里对应的那几条，把用户碰得到的细节一条条对到 Windows。行号按 `claude/win-v38-launch` 写这一节时的样子。
状态：**有**（Windows 原来就有）、**补了**（这一块写的，含这次核对补上的）、**不跟**（写原因）、**不适用**。这次核对补了 5 处（7 行标「补了（核对）」）：Enter 粘贴的计算结果记进剪贴板历史、设置项那一行 Ctrl+K 第一项的齿轮、搜「GIF」落到录制页、「正在盖回原图…」0.3 s、盖回失败时的三种说法。

### a57ba750 启动器算时区和日期（mac `Launcher/TimeQuery.swift`、`Calculator.swift`、`LauncherModel+*.swift`、`ShortcutsSheet.swift`，HANDTEST 第七轮 67–71）

| 细节 | mac | Windows | 状态 |
|---|---|---|---|
| 和计算器同一行出、排在算式后面（「today + 30 days」先过一遍算式） | `Calculator.result` 末尾 | `Core/Calculator.cs:74` | 补了 |
| 汇率换算关着时照样算时区日期 | `calculationItem(currency:false)` 也传 now / zone | `Calculator.ItemFor` 不看汇率开关（`LauncherModel.cs` CalculationRow） | 补了 |
| 没数字、也没「时间 / 几点 / time」直接不算（每打一个字都问，不卡） | `result(for:)` guard | `Core/TimeQuery.cs:147` | 补了 |
| 全角转半角、不分大小写；结尾的「?？。.」去掉 | `folding` + while | `TimeQuery.cs:163`、`:140` | 补了 |
| 「东京时间 / 几点 / 现在几点」「time in Tokyo」「Tokyo time」「what time is it in Tokyo」 | zoneResult 无钟点分支 | `TimeQuery.cs:367` | 补了 |
| 右边小字写用户打的那个名字（「日本」「Tokyo」「上海」），不换成标准名 | `names` 的 shown | `TimeQuery.cs` Names / `:474` | 补了 |
| 和本机不是同一天时大字前面写「明天」「昨天」，按参照那边的日子算 | `show` dayNumber | `TimeQuery.cs:412` | 补了 |
| 右边小字「城市 · 12月8日 星期二」（英文「Tokyo · Tuesday, Dec 8」） | `month().day().weekday(.wide)` | `T("{0:M月d日 dddd}")` / en `{0:dddd, MMM d}` | 补了 |
| 钟点「HH:mm」；英文按当地 12 / 24 小时（「12:30 AM」） | `hour().minute()` | `T("{0:HH:mm}")` / en `{0:t}` | 补了 |
| 换算「伦敦 3pm 是北京几点」「3pm London in Beijing」「to Tokyo」：那边今天的那个钟点 | zoneResult 钟点分支 | `TimeQuery.cs:340` 起 | 补了 |
| 没写目标城市 → 换成本机时间，本机时区在表里写表里的名字（按界面语言），不在写系统的时区名 | `local` | `TimeQuery.cs:392`（Windows 一个时区几座城时写第一座，§2 第 1 条） | 补了 |
| 「晚上12点」是半夜、「中午12点」是中午、「凌晨12点」0 点、「3点钟」「3点半」「8点15分」「9 a.m.」 | `clock(...)` | `TimeQuery.cs:426`、`:458` | 补了 |
| 只打一个数（「15 伦敦」）、25:00 不算钟点 | clock guard | `TimeQuery.cs:426` | 补了 |
| 城市名是别的词的一截不算（「罗马尼亚」「chrome」「东京塔」「东京时间表」） | onlyFillers | `TimeQuery.cs:494` | 补了 |
| 城市从左往右最多两个，同一处取最长的名字 | firstPlace | `TimeQuery.cs:474` | 补了 |
| 夏令时跳过去那一小时的钟点 | Calendar.date(from:) 往后挪 | `TimeQuery.cs:380` | 补了 |
| 「今天 + 30 天」「30 天后 / 以后」「in 30 days」「30 days later / ago / from now」；周、个月、年 | offset | `TimeQuery.cs:239` | 补了 |
| 加出来超过 1–9999 年不出一行 | isSane | `TimeQuery.cs:201` | 补了 |
| 日期那一行右边小字「日期」 | `note: "日期"` | `TimeQuery.cs:208` | 补了 |
| 「还有 N 天」「已过去 N 天」「今天」（英文单复数「1 day left」） | dateResult | `TimeQuery.cs:231`、表 `{0\|…}` | 补了 |
| 星期几：大字星期、右边小字带年份 | asksWeekday | `TimeQuery.cs:226` | 补了 |
| 不写年份取今天或以后最近的；「2月29日」找下一个闰年；不存在的日子不出 | resolve | `TimeQuery.cs:315` | 补了 |
| 日期写法：2027-01-01 / 2027/1/1 / 2027年1月1日 / 12月25日（号）/ Dec 25 / 25 December 2026；「12/25」不认 | findDate | `TimeQuery.cs` FindDate | 补了 |
| Enter 粘贴、Ctrl+Enter / Ctrl+C 复制时按那一刻再算 | `refreshed` | `LauncherModel.cs:727`、`:1577`、`:2151` | 补了 |
| Enter 粘贴的结果记进剪贴板历史 | `Paster.write(record: true)` | `LauncherModel.cs:1970`（原来 Windows 的计算 / ip 粘贴都不记，只有复制记） | 补了（核对） |
| 不给 Tab 写回（算式照旧写回） | `writesBack` | `Calculator.cs:30`、`:53` | 补了 |
| 副标题（Windows 选中按修饰键时那一格） | — | 「计算结果 · Enter 粘贴」（不写 Tab 接着算） | 补了 |
| 读屏念「大字，右边那一格」 | announceSettled | `LauncherPanel.xaml.cs` 原有的 `AnnounceSettled(title, KindName)`（KindName 先取 Note） | 有 |
| 速查表 启动器那一组多一行例子（例子要真能认出来） | ShortcutsSheet + LocalizationTests.examplesParse | `ShortcutsSheet.cs:447`；例子四句都在 `TimeQueryTests` 里 | 补了 |
| 英文界面城市写英文（本机时区那一格） | `english` | `TimeQuery.Result(english:)` | 补了 |

### 036e71c2 启动器搜得到设置项（mac `LauncherModel+Search/Execute.swift`、`LauncherPanelView.swift`，HANDTEST 可发现性 15–18）

| 细节 | mac | Windows | 状态 |
|---|---|---|---|
| 和设置侧栏搜索同一套匹配 | `SettingsItem.matching` | `SettingsIndex.Matching`（`SettingsIndex.cs:260`） | 补了 |
| 两个字起、最多 3 行 | `settingRows` | `SettingsIndex.cs:260` | 补了 |
| 排在全部结果最后（兜底网页搜索、「在文件里搜」之后） | `tail + settingRows` | `LauncherModel.cs:588` | 补了 |
| 没添加的插件的设置不列 | `hidden` | `SettingsWindow.Find.cs:26` SearchablePages（同侧栏） | 补了 |
| 关着的功能的设置照列（同侧栏不藏） | Feature 只滤插件 | 同上 | 补了 |
| 只在多块屏时有的行不列 | — | `SettingsWindow.Shown` 一起传 | 补了（Windows 多出来的） |
| 标题跟界面语言；副标题「设置 › 翻译」「设置 › 翻译 · 高级」「设置 › 截图 › 截图历史」 | `item.location` | `SettingsIndex.Location` + `T("设置 › {0}")` | 补了 |
| 行尾种类「设置」（和系统设置页同一个词） | `launcher.kind.settings` | `PanelFooterText.cs:63` | 补了 |
| 色块、图标是那一页的 | `settingPage?.color / symbol` | `KindTile.cs:243`、`:271` | 补了 |
| 底栏动词「打开设置」、Ctrl+K 第一项齿轮图标 | `act("打开设置", "gearshape")` | `PanelFooterText.cs:92`、`LauncherModel.cs:2325` | 补了（核对：图标原来会是那一页的） |
| Enter：收起启动器、打开设置落到那一行描一圈（子页推进去、「高级」打开） | `openSetting` → showSettings | `LauncherModel.cs:1651` → `ShowSettingsItem` | 补了 |
| 不记使用、不进常用、不能收藏 | `.prompt` | Prompt 不在 IsRecorded | 有 |
| Tab 不补全 | completion nil | `LauncherText.Completion` Prompt → null | 有 |
| 行尾不写开着 / 关着 | 拍板 | 不写 | 补了 |
| 英文界面打英文也搜得到 | titles 两种 | `L10n.SearchForms` | 补了 |

### f0c40a27 + cdd7b64a 设置搜索认用户的说法；截图翻译挪出「高级」（mac `SettingsIndex.swift`、`SettingsWindow.swift`、`TranslateTab.swift`，HANDTEST 可发现性 1–8）

| 细节 | mac | Windows | 状态 |
|---|---|---|---|
| 搜索第 3 档：几个词、全拼、首字母、中文界面打英文；夹在中间的要带汉字或 ≥ 4 个字母 | `loosely` | `SettingsIndex.cs:199` | 补了 |
| 第 4 档：中文按顺序出现在标题里，3 个字起、要带汉字，不分大小写 | `appearsInOrder` | `SettingsIndex.cs:214` | 补了 |
| 放宽的两档排在原来三档后面 | rank 3 / 4 | `SettingsIndex.cs:187` | 补了 |
| 「原图 / 覆盖 / 盖回原图 / 原位 / 原处 / 贴回 / 就地 / 浮窗 / 在浮窗里看」→ 截图翻译 | search.translate.overlay | `SettingsIndex.cs:444`（另加英文 Overlay / On the Image / In Place） | 补了 |
| 「复制原文 / 识别」→ 复制识别出的原文 | search.translate.copyRecognized | `SettingsIndex.cs:446` | 补了 |
| 「定时清空 / 自动删除 / 清空历史」→ 自动清空普通历史 | search.clipboard.autoClear | `SettingsIndex.cs:404` | 补了 |
| 「清空历史 / 一键清空 / 全部删除」→ 立即清空普通历史 | clearNow | `SettingsIndex.cs:405` | 补了 |
| 「搜文件 / 找文件 / 默认搜文件 / 直接搜文件 / 空格开头」→ 文件搜索那一行（issue #86） | fileSearch | `SettingsIndex.cs:423`（Windows 那一行是「建了索引的位置」） | 补了 |
| 「工作流 / workflow / 自动化」→ 脚本命令 | scripts | `SettingsIndex.cs:427` | 补了 |
| 「清空历史」→ 翻译历史导出和清空、截图历史现在清空 | historyExport / historyClear | `SettingsIndex.cs:453`、`:467` | 补了 |
| 「缩放 / 放大缩小」→ 平滑滚动在这些程序里停用 | smoothScroll.excluded | `SettingsIndex.cs:539` | 补了 |
| 「恢复默认 / 全部恢复默认 / 还原快捷键」→ 面板里的按键 | hotkeys.panels | `SettingsIndex.cs:554` | 补了 |
| 「GIF / 动图」→ 录制页 | SettingsPage.record keywords | `SettingsWindow.cs:184` | 补了（核对） |
| 「菜单栏图标 / 藏起图标」「关闭刘海」 | menuBarIcon / island | Windows 没有菜单栏图标那一行、没有刘海岛页 | 不适用 |
| 截图翻译两行挪到外面「行为」最后 | `screenshotRows` | `SettingsWindow.Translate.cs:142`、`:148`；登记表 `Sub = null` | 补了 |
| 「截图翻译」两段「在浮窗里看 / 盖回原图」，新装在浮窗里看，键照旧 | Picker segmented | `SettingsWindow.Translate.cs:142`（`TranslateScreenshotOverlay` 默认 false） | 补了 |
| 「截图翻译」ⓘ 原文 | info | 同上 | 补了 |
| 复制识别出的原文 ⓘ 跟着「自动复制译文」两种说法 | copyRecognizedInfo | `SettingsWindow.Translate.cs:148` | 有（原来就跟着） |
| 「高级…」只剩译文字号、面板大小、换行接起来 | advanced | `SettingsWindow.Translate.cs:258` | 补了 |
| 拨过那一行「新」标记算看过 | WhatsNew.touch | Windows 没有这一节的新功能条目 | 不适用 |
| 页的「恢复默认」管到这两项（挪到外面以后） | ResetKeys | `SettingsIndex.ResetKeys(page, null)` 按登记自动 | 补了 |
| 英文「Translate Screenshot」「In the Panel / On the Image」、ⓘ 英文 | xcstrings | `L10nTable.Mac.cs`（标题）、`Panels.cs`（两段、ⓘ） | 补了 |

### bbf72a35 + 6931460b 翻译浮窗上的「盖回原图」（mac `AppDelegate+ShotText.swift`、`TranslatePanelView.swift`、`TranslateCoordinator.swift`，HANDTEST 可发现性 9–14）

| 细节 | mac | Windows | 状态 |
|---|---|---|---|
| 只有截图翻译、截图工具栏「翻译」交来的才给；划词 / 输入 / 复制即译 / 钉图上的翻译不给 | `translateInPanel(frame:)` | `ScreenshotSession.cs:1317`；钉图 `PinWindow.cs` 照旧 `ShowRecognized(text)` 不带图 | 补了 |
| 截图功能关着时交的时候不带、显示时也不给 | `Feature.screenshot.isOn` | `TranslateHost.cs:177` 起、`TranslateWindow.cs:1063` | 补了 |
| 交的那块图另存一份、不拖住整屏冻结帧 | Annotation.render 拷贝 | PNG 解出来的新数组（本来就和冻结帧无关） | 有 |
| 钉上去的图带着刚画的标注 | capture.image | `ExportPngAsync` 带标注 | 补了 |
| 换来源开始翻译、清空、浮窗收起时清掉 | overlayShot = nil ×3 | `TranslateCoordinator.cs:277`、`:208`、`TranslateWindow.cs:557` | 补了 |
| 位置：原文那一排右边，和「替换原文」同一处；图标 + 字 | Button titleAndIcon | `TranslateWindow.cs:267` | 补了 |
| 按钮名是显式键，英文「Show on Image」（设置里的选项是 On the Image） | translate.overlayButton | `L10n.Id("translate.overlayButton")` | 补了 |
| 悬停说明 | `.help` | `ToolTipService` 同句 | 补了 |
| 点了浮窗收起 | translatePanel.dismiss | `TranslateHost.cs:200` Hide | 补了 |
| 慢的时候先说「正在盖回原图…」（0.3 s 后） | showIfSlow 300 ms | `TranslateHost.cs:279` | 补了（核对：原写 0.6 s） |
| 这次不再记原文、不再写剪贴板 | `records: false` | `ScreenshotTranslator.cs:57` | 补了 |
| 合成要几秒，这期间又开始截图：等框选收了再钉 | untilCaptureEnds | `TranslateHost.cs:218` | 补了 |
| 钉在框选的原处 | pins.pin(frame:) | `TranslateHost.cs:235` | 补了 |
| 成了「已盖回原图 · 钉在框选的原处」；有放不下的「有 N 段放不下，没盖上」 | island.show | `TranslateHost.cs` 同句 | 补了 |
| 「以后都这样」才打开设置，不替人改；设置已经是盖回时不给这颗 | `asks` | `TranslateHost.cs:239` | 补了 |
| 一段都放不下：「没盖回去 · N 段都放不下」 | leftovers | `TranslateHost.cs:225` | 补了 |
| 没识别到字：「没有识别到文字 · 可以把选区框大一些再试」（警告） | overlayTranslate | `TranslateHost.cs:253` | 补了（核对：原写「没盖回去 · 原因」） |
| 合成失败：「合成失败」（出错） | 同上 | 同上 | 补了（核对） |
| 翻译失败（服务全关、请求出错）：「翻译失败 · 原因」，只说一次 | 同上 | 同上 | 补了（核对） |
| 浮窗开着时关掉了截图：点了只响一声、不翻 | NSSound.beep | `TranslateHost.cs:205` | 补了 |
| 「⋯」菜单顺序：翻译历史 / 导出 › / 共 N 条 ─ 复制即译 / 截图翻译盖回原图 ─ 设置… ─ 清空历史… | MoreMenu | `TranslateWindow.cs:870`–`:888` | 补了 |
| 「⋯」里的勾和设置同一个值、勾了设置页跟着变 | @AppStorage | 同一个 `TranslateScreenshotOverlay`（设置窗下次露出时重建，R44） | 补了 |
| 英文：菜单「Translate Screenshots on the Image」，提示几句 | xcstrings | `L10nTable.Panels.cs` | 补了 |

### 77aecf62 / 11c0fc8a / 19c17aa2 快捷键叫出翻译浮窗（issue #81，mac HANDTEST「快捷键叫出翻译浮窗」1–9）

| 细节 | mac | Windows | 状态 |
|---|---|---|---|
| 开机闲下来预排翻译浮窗（翻译开着才做） | prewarmPanels | `ShellRuntime.cs:281` → `TranslateHost.cs:292`（开机 3 秒预建） | 有 |
| 系统输入框里不选字划词：不发 Ctrl+C、马上出「没取到选中的文字…」，剪贴板没被动 | `outcome(.empty)` | `SelectionReader.cs:21`、`Core/SelectionRead.cs:28` | 补了 |
| 「信得过的空」只认系统的文本框 / 文本区 / 组合框；网页区域、自绘的照旧 Ctrl+C | trustedEmptyRoles | 编辑框 / 组合框 × 系统框架（§2 第 2 条） | 补了 |
| 读不到（Chromium / Electron）照旧 Ctrl+C | `.unknown` | `SelectionReader.cs`（Read(null)） | 有 |
| 划词翻译并替换、记下选中的字同一个判断（不选字马上「没有选中文字」） | SelectionReader.read 共用 | `TranslateHost.cs`（替换）、`NotesHost.cs`（记下）都走 `ReadAsync` | 补了 |
| 不选字时拷整行的编辑器以后是「没取到」 | 副作用 | Windows 只影响系统框架的编辑框（VS Code 是 Chrome 框架、不受影响） | 补了 |
| 慢于 150 ms 记一条，只有毫秒数，分三段 | latencyNote | `Core/HotKeyLatency.cs:15` | 补了 |
| 按下的时刻用按键事件自己的时刻 | GetEventTime | `HotKeys.cs:293`（WM_HOTKEY 的消息时间） | 补了 |
| 连按两下（修饰键）是第二下的时刻 | tap pressedAt | Raw Input 来的当 0（处理到它的那一刻） | 补了 |
| 只记快捷键按出来的；托盘、启动器打开的不记 | byKey | `HotKeys.cs:302` CurrentPress 只在回调里有 | 补了 |
| 划词 / 输入翻译两处记，输入翻译收起时不记 | logLatency ×2 | `TranslateHost.cs:147`、`:86` | 补了 |

### a9426e4b 再打开翻译浮窗不先闪「已中断」（mac HANDTEST「快捷键叫出翻译浮窗」10–11）

| 细节 | mac | Windows | 状态 |
|---|---|---|---|
| 收着时的变化不带动画、露出前先排一遍 | `.transaction`、layoutSubtreeIfNeeded | 卡片换状态是先换内容、`TranslateCardView.cs:376` 从 0 淡入新内容；`ShowCore` 之前同步刷新 | 有（推断，手测 3005） |

### e2f6c06b AI 参数被旧网关拒绝时去掉重发（mac `AIService.swift`、`HTTP.swift`）

| 细节 | mac | Windows | 状态 |
|---|---|---|---|
| 原话提到 max_tokens → 去掉它重发 | retry | `Core/AiEndpoint.cs:44` | 补了 |
| 原话提到 reasoning / thinking → 不看状态码降一档 | 同上 | 同上 | 补了 |
| 400 / 422 照旧降一档 | 同上 | 同上 | 补了 |
| 模型名自带关键词的先去掉再认 | 同上 | 同上 | 补了 |
| 401 / 403 / 404 / 408 / 429 / 502–504 不重发 | 同上 | 同上 | 补了 |
| Anthropic 协议 max_tokens 必填不去 | keepsMaxTokens | `AiServiceProvider.cs:80` | 补了 |
| 正文露出来以后不重发；流里报的错同样认 | shown 判断 | `AiStream.cs:63`、`:93` | 补了 |
| 成功的带法按地址 + 模型记在内存，下次从它开始；换协议时档位夹住 | workingAttempt | `AiStream.cs:132`、`:36` | 补了 |
| 服务端原话只用来判断，不进日志、不显示 | serverMessage | `TranslateHttp.cs:53` | 补了 |
| 今天能用的服务请求不变；不加设置、不动偏好 / 同步 | — | 同 | 补了 |

### f5e21770 刚启动的 App 不抢面板输入框的键盘

| 细节 | mac | Windows | 状态 |
|---|---|---|---|
| 呼出前就在启动的程序，启动时跳到前台那一下不算数 | LaunchSteal | 系统的前台锁本来就挡（用户在别的窗口里输入时，后起来的程序只在任务栏闪） | 不跟（手测 3004；真抢了再照做） |
| 自己点别处、切窗口、固定着的面板照常不抢 | D2 | 原来就这样 | 有 |

### 17c8252b / b8668fe0 / 3bc57bae / c9d57ed6 / e09fd569 / b7b55c65 / 4c228821 浮层改高度（mac HANDTEST「启动器顶到屏幕最上面」1–14）

| 细节 | mac | Windows | 状态 |
|---|---|---|---|
| 弹簧在走时同样的高度也照改（打 z 马上删不留空白） | 17c8252b | `OverlayWindow.cs:346`；翻译浮窗 `TranslateWindow` ResizeToContent 按终点比 | 补了 |
| 收起后 1 秒内再呼出不被没走完的弹簧拖回去 | 3bc57bae / b8668fe0 | `OverlayWindow.cs:189`；翻译浮窗 ShowCore 先停 | 补了 |
| 变高 0.18 / 变矮 0.14 不回弹 | panelTaller / panelShorter | `OverlayWindow.cs:368` | 补了 |
| 连着打字、Ctrl+K 菜单开着时直接到位，停下来后的变化带动画 | isTyping | `LauncherPanel.xaml.cs:462` | 补了 |
| 「屏幕上方」每次重新摆、拖过的位置、上次位置、拖宽照旧 | — | 没动摆放 | 有 |
| 变高 / 变矮时内容贴顶不跳 | c9d57ed6 / e09fd569 | XAML 按窗口排、多出的往下裁 | 不适用 |
| 帧被外力改了对回去、收完多 1 pt | b7b55c65 / 4c228821 | AppKit 的事（菜单栏压回、边按整点取） | 不适用 |

### c22c66ab 数字换字（启动器算式那一半）

| 细节 | mac | Windows | 状态 |
|---|---|---|---|
| 结果换字淡入淡出（不用 numericText，内存不涨） | `.contentTransition(.opacity)` | 行整个重建、直接换字；没有逐帧变形也就没有字形缓存只涨不落 | 不适用（淡变没做，§1.2 L16） |
