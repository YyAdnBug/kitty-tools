---
name: mac-whisker
description: 原生分支的视觉与动效设计语言 Whisker（用户 2026-09-25 拍板「以后都按这个执行，所有效果都要」）。在新建或修改任何界面、面板、卡片、列表、按钮、图标、动画、轻提示、截图遮罩、设置页、菜单栏图标、App 图标之前必须先读；或涉及 样式 / 视觉 / 好看 / 惊艳 / 动效 / 动画 / 弹簧 / 过渡 / 圆角 / 阴影 / 毛玻璃 / 材质 / 配色 / 强调色 / 品牌色 / 选中高亮 / 刘海岛 / 灵动岛 / 轻提示 / HUD / 飞入 / 磁吸 / 显影 / 彗星边框 / 扫光 / Liquid Glass / 录屏点按圈 / 录屏按键胶囊 / 录音控制条待录态 / 便签墙 / 卡片瀑布流 / 卡片倾斜 / 编辑卡放大 / 减弱动态效果 等问题时。
---

# mac-whisker

动手前先读同目录 `rule.md` 全文（核心：原则、三种皮肤、刻度、动效、招牌时刻、无障碍、性能红线、验收与检查清单），再读要改的那个界面的文件（同目录，2026-10-03 从核心 §6 原样拆出）：
- `launcher.md`：启动器（含系统命令）
- `clipboard.md`：剪贴板透镜指令条 Lens Bar（含 ⌘Y 放大卡）
- `translate.md`：翻译浮窗、词典卡、翻译历史
- `capture.md`：截图、录屏、录音、钉图、常驻缩略图、长截图
- `settings.md`：动作菜单（⌘K / 筛选面板，三处共用）、设置窗、引导与关于、菜单栏与图标
- `status-screen.md`：状态屏（全屏告示的三种样式、退出提示、防残影）和 设置 › 状态屏
- `launchpad.md`：启动台（第八族：压暗桌面、7 × 5 网格、文件夹原地展开、抖动、翻页跟手、读屏）
- `dock-preview.md`：程序坞预览（第九族：Panel 皮肤、缩略图卡片、贴在图上的角标和 ✕、换行、弹出 / 换图标 / 收起）
- `app-shortcuts.md`：App 快捷键（插件，2026-11-17：按住 ⌘ 弹出的前台 App 快捷键面板——Panel 皮肤、不画卡片的连续分栏（2026-11-20 改版）、一串符号的快捷键、子菜单小标题、收起「移动与调整大小」、各栏依次浮现、按住别的修饰键过滤、读不到时的几句话）
- `notes.md`：便签（8 种纸色两套和用法、快速记一条的面板、全部便签窗口——便签墙（卡片、瀑布流、倾斜、悬停、选中、编辑卡）和列表、屏幕边缘那叠——药丸 / 标签列（可设成倾斜）/ 预览卡 / 打开的便签、浮动便签——和打开的便签同一张、把手、一律浮动层级、脱出 / 落下 / 收回的动效——、正文里的任务——方框、做完的样式、进度——和查找条、正文里的 Markdown——标题 / 粗体 / 斜体 / 代码 / 引用 / 链接的数值、标记的淡度——、设置 › 便签；纸色是内容的颜色、不是强调色，纸上的字一律用墨）

只动皮肤、刻度、曲线、强调色这类跨界面的东西时读核心就够；「mac-whisker §6「X」」这类引用在核心 §6 的索引表里查在哪个文件。可操作的方案页：https://claude.ai/artifact/1iPQSF1Vr6XswMp4mDkZyN

红线速查：
- 三种皮肤：Panel（系统毛玻璃，深浅跟随设置 › 通用的「外观」，16 pt）/ HUD（永远深色）/ Island（纯黑）。圆角、字号、颜色、曲线只从 `Shell/Style.swift` 取，不硬编码。
- 九条曲线：instant / track（跟手，interactiveSpring，2026-12-09 加）/ snap 0.16·0.15 / glide 0.26·0.10 / settle 0.24 / pop 0.32·0.25 / island 0.42·0.22 / retract 0.34 / swing 0.5·0.55（只给纸、卡片这类物件绕支点摆，用户动它才摆、1.5 s 内停），外加 ambient；除 swing 和写明的例外，bounce ≤ 0.25。岛长开用 `Island.grow`（0.42·0.12）；窗口帧走 `NSWindow.animateFrame`（真弹簧），图层中途换目标用 `CALayer.addSpring` 接速度；CA 的时长用 `Style.Beat`。
- 先瞬时再动画：粘贴、连发、拖动、结果刷新 0 ms；粘贴路径无退场动画。
- 强调色 = `Style.brand`（文字 `Style.brandInk`、填充上的符号 `Style.onBrand`，截图家族 `Style.Shot.accent` / `onAccent`），全 App 统一，取自 `Shell/Accent.swift`：默认跟随系统（系统「多色」= 品牌粉），设置 › 通用可换 8 色；不用 `Color.accentColor` / `controlAccentColor`、不写死品牌粉或白字；只给光标、焦点环、主按钮、当前工具、多选勾、生成中的光；列表选中用中性灰高亮、文字不反白，一块高亮滑动（不用 matchedGeometryEffect）；设置窗侧栏例外：选中自绘，窗口 key 时强调色填充 + `onBrand` 字、否则中性灰（原生高亮关掉，settings.md「设置」）；功能的颜色一个分组一种（`Style.Family` 六色 + 通用灰，只在 `SettingsPage.color` 定，新功能不调新色）；界面里的字只有六档（`Style.FontSize`，不写数字，有单测）；剪贴板的高亮就是透镜的底（按类型定高的常数）。浮起的菜单 / ⌘K 共用 `Shell/ActionMenu.swift`。
- 危险色 = `Style.danger`（系统红，HUD 是 `Style.HUD.danger`）：删除、清空、移到废纸篓、放弃录制、强制退出 / 结束这类操作的图标和文字，和它们的二次确认（提示文字、主按钮键帽 `KeyCap(danger:)`）全 App 统一用它（用户 2026-10-07）；动作菜单给 `isDestructive`、设置里的系统按钮用 `DangerButton`，确认框和系统菜单只给 `role: .destructive`；不手写 systemRed / `.red`，报错和「录制中」的红是别的语义（rule §3「危险色」）。
- 五个招牌时刻：截图咔嚓飞入（录屏飞最后一帧、录音从 HUD 飞波形，rule §5 S1）、刘海岛、译文生成（末尾光标 + 彗星边框；原来的「显影」在可选中的文字上显示不出来，已按用户的决定拿掉，rule §5 S3）、会呼吸的面板、窗口磁吸——改相关代码不能丢。
- 循环动效（彗星边框、扫光这类 ambient）只动变换：渐变画一次，循环挂在 `rotationEffect` / `offset` 的隐式动画上，不逐帧改渐变参数、不用 `TimelineView` 驱动（逐帧重画渐变吃掉过 30% 以上的 CPU）；裁剪区里带 offset 的渐变先 `compositingGroup()` 再裁，不然带子不动（rule §8）。
- 在 macOS 15 上就要完整，Liquid Glass 只在 `#available(macOS 26, *)` 里替换材质。26 起面板玻璃里垫 `Style.panelUnderlay`、浮起的卡片走 `floatingSurface`、行尾元信息和分组标题用 `Style.metaText`（液态玻璃「透明」是系统默认、开发机是「着色」：验玻璃两档都看，屏上抓图 `PolishProbeTests.glass()`，rule.md §2「26 分支」）。
- 现成件（体检 2026-09-28）：卡片 `.cardSurface()`（不加阴影）、输入框底 `Style.inputFill`、分隔线 `Hairline()` / 描边 `shape.hairlineBorder()`（增强对比度自动 1 pt，别写死 `lineWidth: 0.5`）、带文字的主按钮 `BrandButtonStyle`（不用 `.borderedProminent` + tint）、复制对勾停 `Style.copiedHold`、列表行悬停 `Shell/HoverTracker`（不用 `onHover`）。
- 减弱动态效果 / 降低透明度 / 增强对比度都要处理；岛和飞行卡片要发 VoiceOver 播报。
- 每个新界面过一遍 rule §10 的检查清单；截图自检补新状态。

提醒（2026-11-04，第十个功能）的界面规范在同目录 `reminders.md`：设置 › 提醒、刘海岛上挂着的提醒、边框、全屏提醒、启动器的「提醒 …」行、菜单栏子菜单。
