// Whisker 设计刻度（mac-whisker §2–4、§7）：圆角、七条命名弹簧曲线、强调色（取自 Accent）、中性色与功能家族色、
// 面板描边、卡片表面（CardSurface）、发丝线（Hairline / hairlineBorder，增强对比度时 1 pt）、输入框底、复制对勾停留、
// 种类色块与键帽、面板内浮层的阴影（floatingShadow）、空状态（EmptyState）、列表型面板的宽、色值色块的内描边。
// 界面里的圆角、曲线、强调色、选中色、发丝线一律从这里取，不硬编码；新增的值至少要被三处复用才放进来。

import AppKit
import SwiftUI

enum Style {
  // MARK: 圆角（一律 continuous）

  enum Radius {
    /// 浮层面板、截图主工具栏、长截图 HUD
    static let panel: CGFloat = 16
    /// 选中高亮（面板内缩 6，16 − 6 同心）、卡片、输入框、钉图、放大镜
    static let card: CGFloat = 10
    /// 尺寸标签、小图标按钮的悬停底、分组标签
    static let control: CGFloat = 6
    /// 键帽、行内高亮、角标
    static let mini: CGFloat = 4

    /// 色块（App 图标比例）：18 → 4、24 → 5.5、30 → 7、40 → 9
    static func tile(_ side: CGFloat) -> CGFloat { side * 0.225 }

    /// 启动台（第八族）：图标的选中底 / 文件夹里的格子 22、18，搜索框 9，文件夹面板 26
    static let launchpadIcon: CGFloat = 22
    static let launchpadFolderIcon: CGFloat = 18
    static let launchpadSearch: CGFloat = 9
    static let launchpadFolder: CGFloat = 26
  }

  // MARK: 尺寸

  /// 列表型面板（剪贴板、启动器）的宽：两块面板同位置同宽（mac-whisker-clipboard「窗口」），只写这一处
  static let listPanelWidth: CGFloat = 720
  /// 启动器、剪贴板面板拖左右边能拖到多宽（2026-11-05 W1）
  static let listPanelWidths: ClosedRange<CGFloat> = 560...1200

  // MARK: 动效

  /// 「减弱动态效果」（AppKit 侧；SwiftUI 视图读 `@Environment(\.accessibilityReduceMotion)`）
  static var reduceMotion: Bool { NSWorkspace.shared.accessibilityDisplayShouldReduceMotion }

  /// 当前事件是按住不放的按键连发（先瞬时，再动画）。isARepeat 只能问 keyDown / keyUp，
  /// 问鼠标、KitDefined 等事件会抛 NSInternalInconsistencyException，所以先看类型
  static var isKeyRepeat: Bool {
    guard let event = NSApp.currentEvent, event.type == .keyDown || event.type == .keyUp else {
      return false
    }
    return event.isARepeat
  }

  /// 当前事件是不是回车键（含小键盘 Enter）。⌃O 等也会发 insertNewline… 选择器，按选择器区分不了；
  /// 当前事件不是按键时问 keyCode 会抛异常，先看类型。36 = kVK_Return，76 = kVK_ANSI_KeypadEnter
  static var isReturnKey: Bool {
    guard let event = NSApp.currentEvent, event.type == .keyDown else { return false }
    return event.keyCode == 36 || event.keyCode == 76
  }

  /// 当前事件是鼠标的第几下连击（按钮动作里区分单击 / 双击），不是鼠标点的是 0。只读鼠标事件的 clickCount：用键盘或
  /// VoiceOver 激活按钮时 currentEvent 是按键事件，直接读 clickCount 会抛 NSInternalInconsistencyException
  static var clickCount: Int {
    guard let event = NSApp.currentEvent,
      event.type == .leftMouseDown || event.type == .leftMouseUp
    else { return 0 }
    return event.clickCount
  }

  static var isDoubleClick: Bool { clickCount >= 2 }

  /// 九条命名曲线（SwiftUI `Spring(duration:bounce:)` 与 `CASpringAnimation(perceptualDuration:bounce:)` 参数一致；
  /// bounce = 1 − 阻尼比）
  enum Motion {
    /// 按键连发、结果刷新、放大镜跟随、粘贴时收起面板：不做动画
    case instant
    /// 拖动中跟着手走（2026-12-09 设置焕新 B4，第 8 条）：SwiftUI 的 interactiveSpring，几乎是瞬时的；
    /// 用它而不是不带动画，松手时接上的那条弹簧才拿得到拖动的速度（不带动画的话从静止起步、顿一下）
    case track
    /// 键盘驱动的选中高亮、范围胶囊、键帽依次出现
    case snap
    /// 指针驱动的位移：截图悬停洞、工具滑块、语言胶囊互换
    case glide
    /// 高度变化、内容交叉淡变、列表插入删除、折叠
    case settle
    /// 小东西出现：对勾、手柄、色块、钉图
    case pop
    /// 刘海岛长出来、飞行卡片落地
    case island
    /// 刘海岛缩回
    case retract
    /// 拿得起来的物件（纸、卡片、照片）绕一个支点摆（2026-12-09 手感 R0，mac-whisker §4）：周期 0.5 s、阻尼比 0.45，
    /// 冲过头再回来两三下；只在用户动它或它刚落位时摆，不循环。便签墙拖着的那张用它；晾衣绳的摆另有自己的参数
    case swing

    /// (duration, bounce)；instant 为 nil
    var parameters: (duration: Double, bounce: Double)? {
      switch self {
      case .instant: nil
      // interactiveSpring 的默认值（response 0.15、阻尼 0.86 ≈ bounce 0.14）
      case .track: (0.15, 0.14)
      case .snap: (0.16, 0.15)
      // 2026-12-09 设置焕新 B2 改成 0、12-10 改回 0.10（用户：截图框选从一扇窗口挪到另一扇没 0.10.6 丝滑）：超调只有 0.15% 看不出来，
      // 差在收尾——0 是临界阻尼，200 ms 时还差 4.6%、拖着一条长尾巴；0.10 同一刻只差 1.6%，250 ms 就到了
      case .glide: (0.26, 0.10)
      case .settle: (0.24, 0)
      case .pop: (0.32, 0.25)
      case .island: (0.42, 0.22)
      case .retract: (0.34, 0)
      case .swing: (0.5, 0.55)
      }
    }

    /// 减弱动态效果时：track / snap / glide / swing 变成不做动画，其余变成 0.2 s easeInOut（调用方只改透明度）
    func animation(reduced: Bool = Style.reduceMotion) -> Animation? {
      guard parameters != nil else { return nil }
      if reduced { return Self.still.contains(self) ? nil : Style.Curve.reduced }
      return curve
    }

    /// 减弱动态效果时不做动画的几条
    private static let still: [Motion] = [.track, .snap, .glide, .swing]

    /// 不看减弱动态效果的那条弹簧（调用方自己判断减弱动态效果、或者要非可选的 Animation 时用）；instant 给 settle
    var curve: Animation {
      if self == .track { return .interactiveSpring() }
      let (duration, bounce) = parameters ?? (0.24, 0)
      return .spring(duration: duration, bounce: bounce)
    }

    /// Core Animation 版本；减弱动态效果时退成 0.2 s 基本动画（snap / glide 返回 nil，直接设值）。
    /// bounce 只给「工具栏浮现」这类规则里写明的变体用（pop 配 0.18）
    func caAnimation(
      keyPath: String, reduced: Bool = Style.reduceMotion, bounce override: Double? = nil
    ) -> CAAnimation? {
      guard let (duration, standard) = parameters else { return nil }
      let bounce = override ?? standard
      if reduced {
        guard !Self.still.contains(self) else { return nil }
        let basic = CABasicAnimation(keyPath: keyPath)
        basic.duration = 0.2
        basic.timingFunction = CAMediaTimingFunction(name: .easeInEaseOut)
        return basic
      }
      let spring = CASpringAnimation(perceptualDuration: duration, bounce: bounce)
      spring.keyPath = keyPath
      spring.duration = spring.settlingDuration
      return spring
    }
  }

  /// 弹簧在 t 秒时的进度和速度（进度从 0 走到 1；速度是进度 / 秒）：CASpringAnimation 的质量、刚度、阻尼、初速度
  /// （初速度也按进度算，朝终点为正）。纯函数，换目标时拿它接速度（CALayer.addSpring），StyleTests 锁住
  nonisolated static func spring(
    at t: Double, mass: Double, stiffness: Double, damping: Double, initialVelocity v0: Double
  ) -> (progress: Double, velocity: Double) {
    // 离终点的位移 x = 进度 − 1：x(0) = −1，x'(0) = v0
    let omega = (stiffness / mass).squareRoot()
    let zeta = damping / (2 * (stiffness * mass).squareRoot())
    let a = -1.0
    if abs(zeta - 1) < 1e-6 {
      let b = v0 + omega * a
      let decay = exp(-omega * t)
      return (1 + (a + b * t) * decay, decay * (b - omega * (a + b * t)))
    }
    if zeta < 1 {
      let wd = omega * (1 - zeta * zeta).squareRoot()
      let b = (v0 + zeta * omega * a) / wd
      let decay = exp(-zeta * omega * t)
      let (c, s) = (cos(wd * t), sin(wd * t))
      let x = decay * (a * c + b * s)
      let v = decay * ((b * wd - zeta * omega * a) * c - (a * wd + zeta * omega * b) * s)
      return (1 + x, v)
    }
    let root = (zeta * zeta - 1).squareRoot()
    let r1 = -omega * (zeta - root)
    let r2 = -omega * (zeta + root)
    let c2 = (v0 - r1 * a) / (r2 - r1)
    let c1 = a - c2
    let x = c1 * exp(r1 * t) + c2 * exp(r2 * t)
    return (1 + x, r1 * c1 * exp(r1 * t) + r2 * c2 * exp(r2 * t))
  }

  /// 数、点、尺寸、矩形拆成分量（接速度用）；路径、变换这类拿不到速度，nil
  nonisolated static func components(_ value: Any?) -> [Double]? {
    if let number = value as? NSNumber { return [number.doubleValue] }
    guard let value = value as? NSValue else { return nil }
    switch String(cString: value.objCType) {
    case let type where type.hasPrefix("{CGPoint"):
      let point = value.pointValue
      return [point.x, point.y]
    case let type where type.hasPrefix("{CGSize"):
      let size = value.sizeValue
      return [size.width, size.height]
    case let type where type.hasPrefix("{CGRect"):
      let rect = value.rectValue
      return [rect.minX, rect.minY, rect.width, rect.height]
    default: return nil
    }
  }

  /// Core Animation / NSAnimationContext 写的时长（秒）：和 Curve 一样起名字，调用处不写数字（2026-12-09 设置焕新 B4；
  /// StyleTests.curvesHaveNames 一起扫）。数值都是原来调好的；ambient 循环写的是一程（autoreverses 的来回是它的两倍）
  enum Beat {
    /// 减弱动态效果的退路：0.2 s，只改透明度（同 Curve.reduced）
    static let reduced = 0.2
    /// 悬停底色淡变（标注工具栏按钮；同 Curve.hover）
    static let hover = 0.10
    /// 小东西收起、按下缩放（工具高亮缩回、按钮按下、遮罩换色）
    static let quick = 0.12
    /// 截图框选：遮罩淡进来
    static let shadeIn = 0.15
    /// 图上整块换掉时的交叉淡变（截图翻译盖回译文、看原文；同 Curve.crossfade）
    static let crossfade = 0.18
    /// 钉图关掉：缩一点、淡掉
    static let pinClose = 0.16
    /// 便签里勾上任务方框：对勾画出来（手感 G3）
    static let checkDraw = 0.2
    /// 屏幕边那叠接住飞来的纸条：药丸鼓一下（手感 F3）
    static let pillSwell = 0.4
    /// 晾衣绳收走：和滑回去的位移同时跑（淡得太快就看不见它滑上去了）
    static let lineFadeOut = 0.18
    /// 截图卡片淡进来（不从别处飞来时）
    static let cardFadeIn = 0.2
    /// 截图卡片向右滑出屏幕（同 Curve.flyExit）
    static let slideOut = 0.28
    /// ⌘Y 放大预览缩回去
    static let unzoom = 0.24
    /// 长截图预览条往上 / 下推
    static let stripSlide = 0.2
    /// 长截图接缝处闪一下
    static let seamFlash = 0.4
    /// 长截图跟丢了：状态那一行左右晃
    static let shake = 0.35
    /// 刘海岛背后的渐进模糊长出来 / 收回去
    static let blurIn = 0.3
    static let blurOut = 0.08
    /// 启动台抖动的一程（同 Curve.jiggle）
    static let jiggle = 0.13
    /// ambient：录制红点、菜单栏图标的呼吸一程（来回 1.2 s）
    static let breathe = 0.6
    /// ambient：长截图边框阴影慢呼吸一程（来回 2.4 s）
    static let slowBreathe = 1.2
    /// ambient：长截图边框行军蚁走一节
    static let march = 0.5
    /// ambient：标注工具条当前工具的脉冲一程
    static let pulse = 0.7
    /// ambient：截图框选的扫光一趟
    static let sweep = 1.1
    /// ambient：翻译卡片的彗星边框一圈、扫光一趟、末尾光标闪一程
    static let comet = 2.4
    static let shimmer = 1.3
    static let caret = 0.55
  }

  /// 淡入 0.12 s easeOut / 淡出 0.10 s easeIn（面板进出、岛的内容）
  static let fadeIn: Double = 0.12
  static let fadeOut: Double = 0.10

  /// 七条命名曲线（Motion）之外有名字的几条（2026-12-09 设置焕新 B2）。调用处不直接写时长、弹簧参数：要么用 Motion 的七条，
  /// 要么用这里的名字，StyleTests.curvesHaveNames 扫源码锁住。数值都是原来调好的——刘海岛、截图飞行卡片、启动台是照逐帧
  /// 实录定的，别为了「整齐」改；改之前先看那一族的规则
  enum Curve {
    // 通用
    /// 0.12 s 淡入：东西出现、悬停高亮出现、键帽依次出现（配 .delay 错开）
    static let fadeIn = Animation.easeOut(duration: Style.fadeIn)
    /// 0.10 s：悬停底色、按下变暗
    static let hover = Animation.easeOut(duration: Style.fadeOut)
    /// 减弱动态效果时的退路：只改透明度、不位移不缩放
    static let reduced = Animation.easeInOut(duration: 0.2)
    /// 滚轮、翻页带动的滚动
    static let scroll = Animation.easeOut(duration: 0.15)
    /// 跟着指针的小倾斜、拖滑块时的预览：短、不过冲
    static let follow = Animation.smooth(duration: 0.18)
    /// 剪贴板透镜换内容（≤ 0.18 s）
    static let lens = Animation.easeOut(duration: 0.16)
    /// 翻译卡片换状态（加载 → 结果）的交叉淡变
    static let crossfade = Animation.easeInOut(duration: 0.18)
    /// 彗星边框收起
    static let glowOut = Animation.easeOut(duration: 0.35)
    /// 设置里搜到的那一行，描边慢慢淡掉
    static let highlightOut = Animation.easeOut(duration: 0.3)
    /// 快捷键页按下哪个键、那一行闪一下之后淡掉（设置焕新 A7）
    static let rowFlash = Animation.easeOut(duration: 1.2)
    /// 换来源 App 的图标
    static let iconSwap = Animation.smooth(duration: 0.25)
    /// 实时字幕往上推
    static let captions = Animation.smooth(duration: 0.2)
    /// 启动台滚轮平滑翻页：连续改目标的弹簧沿用当前速度，不回弹（#93）
    static let launchpadWheel = Animation.smooth(duration: 0.54)
    /// 表情面板换分类
    static let tab = Animation.easeOut(duration: 0.2)
    /// 状态屏底边「按住 Esc」提示露出来
    static let peek = Animation.default
    // 刘海岛（照 Alcove 的逐帧实录）
    /// 展开成卡片 / 那一张：冲过头约 7% 再落回，只给岛的大面
    static let islandBloom = Animation.spring(duration: 0.38, bounce: 0.39)
    /// 宽度跟着内容变
    static let islandResize = Animation.spring(duration: 0.32, bounce: 0.15)
    /// 岛长开（提示那一行、耳朵、一瞥）和 ⌘Y 放大预览长出来：island 的时长、回弹降到 0.12（2026-12-09 设置焕新 B3：
    /// 悬停、快捷键叫出来的没有手势的动量，回弹大了显得晃；飞行卡片落地照旧 0.22，大面照旧 islandBloom）
    static let islandGrow = Animation.spring(duration: 0.42, bounce: 0.12)
    /// 探头猫（Settings/Illustration.swift）：头从框沿后面冒上来 / 点一下缩回去再弹起（出现，带一点回弹）、爪子搭上框沿、
    /// 头慢半拍偏向指针（比瞳孔的跟手慢：眼睛先到、头后到）
    static let catRise = Animation.spring(duration: 0.5, bounce: 0.22)
    static let catGrip = Animation.spring(duration: 0.3, bounce: 0.18)
    static let catLook = Animation.spring(duration: 0.6, bounce: 0)
    /// 面板跟着内容变高 / 变矮（启动器、剪贴板的结果条数变了）：原来 0.18 / 0.14 s 的贝塞尔，换成同样时长、不回弹的弹簧
    static let panelTaller = Animation.spring(duration: 0.18, bounce: 0)
    static let panelShorter = Animation.spring(duration: 0.14, bounce: 0)
    /// 捏一下（点刘海的按下）、换面时内容先淡出：0.12 s easeIn
    static let islandQuick = Animation.easeIn(duration: 0.12)
    /// 音量 / 亮度的提示长开
    static let islandLevel = Animation.smooth(duration: 0.4)
    /// 落座（换面之后坐回刘海）
    static let islandSeat = Animation.smooth(duration: 0.42)
    /// 内容化开（配 .delay(0.08)）
    static let islandMelt = Animation.smooth(duration: 0.3)
    /// 内容浮现（配 .delay(0.06)）
    static let islandEmerge = Animation.smooth(duration: 0.28)
    /// 内容离开
    static let islandLeave = Animation.easeIn(duration: 0.18)
    /// 点按的回弹（关键帧里的那一段）
    static let islandTap = Spring.snappy
    /// 播放 / 暂停换样子
    static let playState = Animation.easeInOut(duration: 0.2)
    /// 进度条往前走一小段
    static let progress = Animation.linear(duration: 0.2)
    /// 每秒一格的播放进度
    static let tick = Animation.linear(duration: 1)
    /// 电平条
    static let meter = Animation.linear(duration: 0.08)
    /// 封面翻过去 / 翻回来
    static let flipOut = Animation.easeIn(duration: 0.14)
    static let flipIn = Animation.spring(duration: 0.32, bounce: 0.3)
    // 截图飞行卡片（招牌时刻 S1）
    static let flyFrame = Animation.spring(duration: 0.45, bounce: 0)
    static let flyShrink = Animation.easeOut(duration: 0.18)
    static let flyRise = Animation.spring(duration: 0.50, bounce: 0.10)
    static let flySlide = Animation.spring(duration: 0.42, bounce: 0.10)
    static let flyExit = Animation.easeIn(duration: 0.28)
    // 快速记一条存好后纸条飞进屏幕边那叠（手感 F3）：位移、缩小照截图飞行卡片（flyFrame / flyRise / flySlide）
    /// 字、纸条顶上的色带、阴影淡掉
    static let noteFlyFade = Animation.easeIn(duration: 0.2)
    /// 纸面换成那叠里的色条
    static let noteFlyPaper = Animation.easeIn(duration: 0.4)
    // 启动台
    /// 文件夹展开：纸从方块长到屏幕中间，不回弹
    static let folderGrow = Animation.spring(duration: 0.3, bounce: 0)
    /// 拖动时别的图标让位
    static let reflow = Animation.spring(duration: 0.45, bounce: 0)
    /// 文件夹关上时内容一开始就掉
    static let folderFade = Animation.easeOut(duration: 0.07)
    /// 抖动的一下（SwiftUI 那条退路；平时走图层）
    static let jiggle = Animation.easeInOut(duration: 0.13)
    // 设置里的悬停演示
    /// 挤压弹开演完收回
    static let squeezeBack = Animation.easeIn(duration: 0.15)
    /// 没开挤压弹开时的普通出现
    static let squeezeOff = Animation.easeOut(duration: 0.2)
    /// 触控板手势的演示：点下去那一圈往外散开
    static let tapRipple = Animation.easeOut(duration: 0.5)
    /// 触控板手势的演示：长按的环走满，和识别一样长
    static let holdRing = Animation.linear(duration: FingerGesture.holdDuration)
    /// 触控板手势的演示：手指顺着边滑过去（5 步 × 0.28 s，同 TrackpadGesturesDemo.stepMilliseconds，刻度跟着亮）
    static let edgeSlide = Animation.linear(duration: 1.4)
    /// 启动台的演示：手指捏拢、启动台跟着浮出来（同一条，两边对得上）
    static let pinchFollow = Animation.easeInOut(duration: 0.7)
    /// 几块演示里指针（和带它的那根手指）挪到屏幕角、屏幕边上
    static let pointerTravel = Animation.easeInOut(duration: 0.8)
    /// 平滑滚动的演示：拨一格滑出去、先快后慢，3τ 滑完九成五（τ 同 ScrollSmoothing.Settings.tau）
    static func wheelGlide(tau: Double) -> Animation { .easeOut(duration: tau * 3) }
    /// App 快捷键的演示：按住的键外面那一圈走满「按住多久」
    static func keyHold(seconds: Double) -> Animation { .linear(duration: seconds) }
  }
  /// 复制后图标换成对勾、停这么久再换回（Whisker §4 符号动效）：翻译卡片、透镜 / ⌘Y 色值、翻译历史行尾共用。
  /// 剪贴板底栏的文字提示（showToast）不是符号动效，不走它
  static let copiedHold: Duration = .seconds(1.2)
  /// 自绘控件禁用时的不透明度（Whisker §3 状态）；系统控件 .disabled 自己会变淡
  static let disabledOpacity: Double = 0.35

  // MARK: 颜色

  /// 浅色取 light、深色取 dark 的动态色；「增强对比度」时换成 contrast（没给就不变）
  /// nonisolated：取色闭包由 AppKit 在解析颜色的线程上调，SwiftUI 在显示链接线程异步渲染动画（彗星边框、扫光）时
  /// 也会调；闭包默认继承主线程隔离的话，一到后台就触发执行器断言闪退（2026-09-27 实测）。闭包里只读传进来的颜色和系统开关
  nonisolated static func dynamic(
    light: NSColor, dark: NSColor, contrast: (light: NSColor, dark: NSColor)? = nil
  ) -> Color {
    Color(nsColor: dynamicNSColor(light: light, dark: dark, contrast: contrast))
  }

  /// 同 dynamic，给 AppKit 图层用（只在 updateLayer / draw 里取 cgColor，Whisker §2「外观」）。
  /// solid：「降低透明度」时换成它（先于 contrast）
  nonisolated static func dynamicNSColor(
    light: NSColor, dark: NSColor, contrast: (light: NSColor, dark: NSColor)? = nil,
    solid: (light: NSColor, dark: NSColor)? = nil
  ) -> NSColor {
    NSColor(name: nil) { appearance in
      let isDark =
        appearance.bestMatch(from: [.darkAqua, .vibrantDark, .accessibilityHighContrastDarkAqua])
        != nil
      if let solid, NSWorkspace.shared.accessibilityDisplayShouldReduceTransparency {
        return isDark ? solid.dark : solid.light
      }
      // 高对比外观按名字匹配不到（NSAppearance 会归到普通外观），直接读系统开关；开关一变系统会重画
      if let contrast, NSWorkspace.shared.accessibilityDisplayShouldIncreaseContrast {
        return isDark ? contrast.dark : contrast.light
      }
      return isDark ? dark : light
    }
  }

  /// 列表选中（一块灰色高亮，文字不反白）。macOS 26 起浓一档（2026-11-23 美化 V2）：面板换成垫了底的玻璃，
  /// 0.07 / 0.10 在上面几乎看不出选中了哪行（屏上实抓 PolishProbeTests.glass()）；增强对比度那档不变
  static let selectedFill: Color = {
    let contrast = (NSColor.black.withAlphaComponent(0.16), NSColor.white.withAlphaComponent(0.22))
    if #available(macOS 26, *) {
      return dynamic(
        light: .black.withAlphaComponent(0.10), dark: .white.withAlphaComponent(0.14),
        contrast: contrast)
    }
    return dynamic(
      light: .black.withAlphaComponent(0.07), dark: .white.withAlphaComponent(0.10),
      contrast: contrast)
  }()

  /// macOS 26 起面板玻璃里垫的那层底（2026-11-23 美化 V1，mac-whisker §2「26 分支」）：OverlayPanel.makeBackground
  /// 的玻璃 contentView（剪贴板、启动器、翻译浮窗、主界面、程序坞预览和它们退场的替身）铺的就是它（浮起来的卡片、吸顶
  /// 分组标题各有一份同类的：floatingUnderlay、stickyHeaderFill）。液态玻璃选「透明」（系统默认，NSGlassTintAmount = 0）时玻璃几乎全透：浅色页面上字和背后
  /// 的字糊在一起，彩色壁纸上整块染成壁纸色，深色压在浅色页面上是一块发灰的板子（开发机设的是「着色」，看不出来）。
  /// 值按屏上实抓定（PolishProbeTests.glass()，「透明 / 着色」× 浅深 × 页面 / 壁纸）：正文和选中行标题 ≥ 4.5:1。
  /// 降低透明度时换成实底
  static let panelUnderlay = dynamicNSColor(
    light: .white.withAlphaComponent(0.6), dark: .black.withAlphaComponent(0.55),
    solid: panelSolid)
  /// 「降低透明度」时面板的实底（panelUnderlay、stickyHeaderFill 共用）
  private static let panelSolid = (
    light: NSColor(white: 0.96, alpha: 1), dark: NSColor(white: 0.14, alpha: 1)
  )
  /// 面板里浮起来的卡片（floatingSurface）在材质上垫的底：比面板再实一点（浅色的材质本身发灰，垫 0.6 的话卡片比面板
  /// 还暗）。深色照 macOS 的习惯「浮起来的更亮一层」：一块比面板亮的灰，垫黑的话菜单像面板上挖的洞
  static let floatingUnderlay = dynamicNSColor(
    light: .white.withAlphaComponent(0.8), dark: NSColor(white: 0.21, alpha: 0.92),
    solid: panelSolid)
  /// floatingSurface 的 1 pt 描边（比 hairline 重一档：玻璃上要一眼看出卡片的边）
  static let floatingRim = dynamic(
    light: .black.withAlphaComponent(0.14), dark: .white.withAlphaComponent(0.18),
    contrast: (.black.withAlphaComponent(0.35), .white.withAlphaComponent(0.4)))
  /// 吸顶分组标题的底（2026-11-23 美化 V5，下沿由用的地方淡出）：玻璃 + panelUnderlay 叠出来的面板颜色的近似
  /// （屏上实抓的中位：浅 0.96–0.98、深 0.18–0.35），压住下面滚过去的行。不直接拿 panelUnderlay：叠在已经垫过底的
  /// 面板上，深色时又是一条发黑的带子
  static let stickyHeaderFill = dynamicNSColor(
    light: NSColor(white: 0.98, alpha: 0.85), dark: NSColor(white: 0.25, alpha: 0.85),
    solid: panelSolid)

  /// 行尾元信息（剪贴板的「来源 · 多久前」、启动器的类型、翻译历史的时间）和分组标题这类次要文字（2026-11-23 美化 V3）：
  /// 15 照旧 tertiary；macOS 26 起玻璃面板上 tertiary 只有 1.6–2.3:1，换成 secondary 也只到 2.4–2.9（玻璃上的层级色
  /// 走鲜亮混合，比标称的浅），用定死的 black 0.6 / white 0.62（≥ 3:1，屏上实抓 PolishProbeTests.glass()）
  static let metaText: AnyShapeStyle = {
    if #available(macOS 26, *) {
      return AnyShapeStyle(
        dynamic(
          light: .black.withAlphaComponent(0.6), dark: .white.withAlphaComponent(0.62),
          contrast: (.black.withAlphaComponent(0.75), .white.withAlphaComponent(0.8))))
    }
    return AnyShapeStyle(.tertiary)
  }()
  /// 剪贴板行尾的备注（用户自己写的，比「来源 · 多久前」深一档）、翻译语言胶囊里的「自动」（10 pt 的小字，2026-11-24
  /// 美化 V7 起不再是强调色）：15 照旧 secondary；26 起同 metaText 的原因换成定死的
  /// black 0.72 / white 0.75（secondary 在玻璃上比 metaText 还浅，层级就倒过来了）
  static let noteText: AnyShapeStyle = {
    if #available(macOS 26, *) {
      return AnyShapeStyle(
        dynamic(
          light: .black.withAlphaComponent(0.72), dark: .white.withAlphaComponent(0.75),
          contrast: (.black.withAlphaComponent(0.85), .white.withAlphaComponent(0.9))))
    }
    return AnyShapeStyle(.secondary)
  }()
  /// 悬停
  static let hoverFill = dynamic(
    light: .black.withAlphaComponent(0.04), dark: .white.withAlphaComponent(0.05))
  /// 控件底（胶囊按钮、键帽）
  static let controlFill = Color.primary.opacity(0.06)
  /// 输入框底（Whisker §2：primary 0.045 / 深 0.07）：翻译原文框、历史搜索框、剪贴板对话框、快捷键录制框
  static let inputFill = dynamic(
    light: .black.withAlphaComponent(0.045), dark: .white.withAlphaComponent(0.07))
  /// 发丝线的颜色（增强对比度时 0.25，线宽由 Hairline / hairlineBorder 换成 1 pt，Whisker §7）
  static let hairline = dynamic(
    light: .black.withAlphaComponent(0.08), dark: .white.withAlphaComponent(0.10),
    contrast: (.black.withAlphaComponent(0.25), .white.withAlphaComponent(0.25)))
  /// 输入框没拿焦点时那圈线（InputBox）：15 就是 hairline；macOS 26 起深一档 black 0.12 / white 0.16（2026-11-24 美化 V7：
  /// 翻译原文框平时不亮焦点环了，垫了底的玻璃上 0.08 的线和面板只差约 1.2:1，看不出框在哪）；增强对比度同 hairline 的 0.25
  static let inputRim: Color = {
    if #available(macOS 26, *) {
      return dynamic(
        light: .black.withAlphaComponent(0.12), dark: .white.withAlphaComponent(0.16),
        contrast: (.black.withAlphaComponent(0.25), .white.withAlphaComponent(0.25)))
    }
    return hairline
  }()
  /// 发丝线宽：平时 0.5 pt，增强对比度 1 pt
  static func hairlineWidth(_ contrast: ColorSchemeContrast) -> CGFloat {
    contrast == .increased ? 1 : 0.5
  }
  /// 色值色块的内描边（线宽 1 pt）：剪贴板行图标、透镜、⌘Y 大卡三处的色块共用，颜色再浅在浅底上也有边。
  /// 种类色块 KindTile 的 0.18 / 0.5 pt 是另一种东西（渐变色块的边），不用它
  static let swatchRim = Color.white.opacity(0.2)
  /// 降低透明度时自绘的卡片 / 剪贴板透镜垫 0.9 不透明底（§7）：只给 15 的毛玻璃；macOS 26 的面板玻璃自己变实，不再垫
  static func opaqueUnderlay(reduceTransparency: Bool) -> Bool {
    if #available(macOS 26, *) { return false }
    return reduceTransparency
  }

  /// 危险色（mac-whisker §3「危险色」，用户 2026-10-07：删除类按钮和删除的二次确认全 App 统一）：会删掉 / 清空用户的
  /// 东西、放弃正在录的、不能撤销的操作（删除、清空、移到废纸篓、放弃录制、强制退出 / 结束、清倒废纸篓）和它们的二次确认
  /// 都用它，不各写各的 systemRed / .red。就是系统的破坏性颜色（HIG：destructive 用 system red），跟着深浅色和
  /// 「增强对比度」走。操作本身 = 文字和图标用它、底不变；等着再按一次的主按钮键帽用它填充（KeyCap 的 danger）。
  /// 错误、录制中的红是别的语义（值一样、名字分开），不从这里取
  static let danger = Color(nsColor: .systemRed)
  /// 危险色填充上的符号：白；深色 + 增强对比度时系统红变浅（#FF6961，白色只剩 2.8:1），换 black 0.85
  static let onDanger = dynamic(
    light: .white, dark: .white, contrast: (.white, .black.withAlphaComponent(0.85)))

  /// 不对称符号的视觉居中（2026-11-27 产品体检 V1–V3；量法和数在 build/research/product-checkup-2026-11-27/glyphs/）：
  /// 单独居中在圆、胶囊、方块、按钮里的符号按外框居中摆看着偏，返回该挪多少（SwiftUI 的 offset：x 正 = 往右，y 正 = 往下；
  /// AppKit 的栏按钮走 barButton(shifted: true) + imageShift，同一个口径）。和字排在一行的跟着基线走，不用它。
  /// - 播放三角重心偏左：往右挪三角宽的一成，同苹果自己在 play.circle.fill 里的挪法；三角宽约 0.78 × 字号（0.73–0.81，看字重）
  /// - 上一首 / 下一首：双三角宽约 1.42 × 字号，挪宽的 0.055（同 forward / backward.circle.fill）
  /// - 实心喇叭（朗读中）重心偏左约 0.08 × 字号，挪一半：空心那一态是平衡的，换态时图标不再往左跳
  /// - 存储箭头单独放时重心偏下 1.2–1.6 点：往上 0.5（星形实测偏 0.5 以内，不挪）
  /// 横向按画出来的字号算、取到 0.5 点；别的符号（含对称的暂停）是 0，播放 ↔ 暂停换符号时偏移跟着换
  static func opticalOffset(_ symbol: String, size: CGFloat) -> CGSize {
    let x: CGFloat =
      switch symbol {
      case "play.fill": 0.78 * size * 0.1
      case "forward.fill": 1.42 * size * 0.055
      case "backward.fill": -1.42 * size * 0.055
      case "speaker.wave.2.fill": 0.04 * size
      default: 0
      }
    return CGSize(
      width: (x * 2).rounded() / 2, height: symbol == "square.and.arrow.down" ? -0.5 : 0)
  }

  /// 功能家族色：启动器种类色块、设置页头、菜单图标全 App 统一
  enum Family {
    static let clipboard = Color(nsColor: .systemBlue)
    static let command = Color(nsColor: .systemPurple)
    static let screenshot = Color(nsColor: .systemPink)
    static let translate = Color(nsColor: .systemGreen)
    static let keyboard = Color(nsColor: .systemOrange)
    static let general = Color(nsColor: .systemGray)
    static let url = Color(nsColor: .systemTeal)
    static let search = Color(nsColor: .systemIndigo)
    /// 状态屏（告示牌的木色；现有家族没用过，不和网址的 teal 撞）
    static let statusScreen = Color(nsColor: .systemBrown)
    /// 便签（便利贴的黄，PLAN §10「便签」C③）。黄太亮：色块上的符号不用白（onTile）
    static let notes = Color(nsColor: .systemYellow)
    /// 启动台（第八族，2026-10-18；薄荷绿，和现有家族都没撞）：设置页头、快捷键页、速查表、菜单栏
    static let launchpad = Color(nsColor: .systemMint)
    /// 程序坞预览（第九族，2026-10-22）：系统色里最后一个没用过的
    static let dockPreview = Color(nsColor: .systemCyan)
    /// 提醒（2026-11-04，拍板 A5）：系统色用完了、红是危险色，自定义的琥珀色（铃铛的金），浅深各一套
    static let reminders = Style.dynamic(
      light: NSColor(srgbRed: 0.90, green: 0.60, blue: 0.08, alpha: 1),
      dark: NSColor(srgbRed: 0.96, green: 0.68, blue: 0.22, alpha: 1))

    /// 保持唤醒（第一个插件，2026-11-12）：系统色用完了，自定义的靛紫（夜里也醒着），比系统靛蓝偏紫、比启动器的紫偏蓝
    static let keepAwake = Style.dynamic(
      light: NSColor(srgbRed: 0.42, green: 0.36, blue: 0.86, alpha: 1),
      dark: NSColor(srgbRed: 0.60, green: 0.55, blue: 1.0, alpha: 1))
    /// 访达右键（2026-11-08）：系统色用完了，自定义的石板蓝（访达文件夹的蓝压暗、去饱和），和剪贴板的系统蓝、通用的灰分得开
    static let finderMenu = Style.dynamic(
      light: NSColor(srgbRed: 0.33, green: 0.47, blue: 0.62, alpha: 1),
      dark: NSColor(srgbRed: 0.47, green: 0.61, blue: 0.76, alpha: 1))
    /// 睡眠关蓝牙（2026-11-17）：自定义的午夜蓝（蓝牙的蓝压暗，夜里睡着），比系统靛蓝暗、比访达右键的石板蓝饱和
    static let bluetoothSnooze = Style.dynamic(
      light: NSColor(srgbRed: 0.15, green: 0.30, blue: 0.68, alpha: 1),
      dark: NSColor(srgbRed: 0.43, green: 0.57, blue: 0.96, alpha: 1))
    /// 平滑滚动（插件，2026-11-17）：系统色用完了，自定义的橄榄绿（和翻译的系统绿、启动台的薄荷分得开：偏黄、偏暗）
    static let smoothScroll = Style.dynamic(
      light: NSColor(srgbRed: 0.42, green: 0.58, blue: 0.16, alpha: 1),
      dark: NSColor(srgbRed: 0.60, green: 0.78, blue: 0.32, alpha: 1))

    /// 菜单栏收纳（插件，2026-12-09）：自定义的梅子紫（比启动器的系统紫偏红、偏暗；系统色早用完了，红是危险色）
    static let menuBarTidy = Style.dynamic(
      light: NSColor(srgbRed: 0.58, green: 0.30, blue: 0.60, alpha: 1),
      dark: NSColor(srgbRed: 0.78, green: 0.52, blue: 0.82, alpha: 1))

    /// 窗口布局（插件，2026-12-19）：自定义的陶土色（比快捷键的系统橙偏红、偏暗，比状态屏的棕饱和；红是危险色）
    static let windowLayout = Style.dynamic(
      light: NSColor(srgbRed: 0.76, green: 0.38, blue: 0.26, alpha: 1),
      dark: NSColor(srgbRed: 0.92, green: 0.56, blue: 0.43, alpha: 1))

    /// 种类色块上的符号色：白；便签的黄上白色只有约 1.5:1，换成 black 0.85（同强调色选黄时 onBrand 的做法）
    static func onTile(_ color: Color) -> Color { color == notes ? .black.opacity(0.85) : .white }
  }

  // MARK: 无障碍开关（AppKit 侧）

  static var reduceTransparency: Bool {
    NSWorkspace.shared.accessibilityDisplayShouldReduceTransparency
  }
  static var increaseContrast: Bool {
    NSWorkspace.shared.accessibilityDisplayShouldIncreaseContrast
  }

  // MARK: 截图家族

  /// 截图家族（遮罩、工具栏、样式托盘、放大镜、钉图、常驻缩略图、长截图、飞行卡片）
  enum Shot {
    /// 强调色的深色值（默认品牌粉 #FF4D7E），固定不随深浅色，给永远深色的 HUD / CALayer 用；图层在创建时取
    static var accent: NSColor { Accent.shared.palette.fill.dark }
    /// 强调色填充上的符号 / 文字（白；黄色这种亮色上是 black 0.85）
    static var onAccent: NSColor { Accent.shared.palette.onFill.dark }
    /// 当前工具的实心底块圆角（全 App 唯一一处强调色填满的块）
    static let toolRadius: CGFloat = 12
    /// 卡片（飞行卡片、常驻缩略图）的描边 white 0.25、阴影 black 0.28（r16 / y6，View.shotCard）、悬停时压在图上的蒙层 black 0.35
    static let cardStroke = Color.white.opacity(0.25)
    static let cardShadow = Color.black.opacity(0.28)
    static let cardScrim = Color.black.opacity(0.35)
  }

  /// HUD 皮肤（永远深色，mac-whisker §2）：截图工具栏、样式托盘、尺寸胶囊、提示、放大镜信息卡、钉图圆钮、
  /// 常驻缩略图胶囊、长截图面板共用。有材质的用 NSVisualEffectView（`.hudWindow` + vibrantDark），
  /// 纯图层画的小控件用 fill；降低透明度时不透明、增强对比度时内描边加粗、小底块和分隔线加深。
  /// macOS 26 起 HUDBar、尺寸胶囊、长截图面板、常驻缩略图的胶囊与圆钮换液态玻璃（darkAqua，`Style.HUD.glass`），
  /// 玻璃里照样垫 fill（2026-11-09：液态玻璃「透明」时深色玻璃在亮底上几乎全透），不用内外描边和 applyShadow
  /// （两个无障碍开关交给玻璃）；提示、放大镜信息卡 26 上照旧用 fill + applySkin。
  /// ponytail: 提示和信息卡是遮罩 Canvas 里的 CALayer、放不了 NSGlassEffectView，换玻璃得改成 SelectionView 里的视图、
  /// 另写布局（超出「只换材质」）；26 实测和玻璃栏不搭时再改（mac-whisker §2「26 分支」）。
  /// 截图家族里自绘的半透明 HUD 零件一律从这里取色，不写字面量（不然两个无障碍开关管不到）
  enum HUD {
    /// 纯图层控件的底色
    static var fill: NSColor { NSColor(white: 0.11, alpha: reduceTransparency ? 0.97 : 0.82) }
    /// fill 的不透明版：当「图」用的底（录音的波形 poster、录屏没取到最后一帧的占位）。它们下面没有模糊，半透明会透出
    /// 卡片下面桌面的字（截图卡、视频卡都是不透明的图）
    static let solidFill = NSColor(white: 0.11, alpha: 1)
    /// 内圈描边 0.5 pt white 0.14（增强对比度 1 pt white 0.35）
    static var innerStroke: NSColor { .white.withAlphaComponent(increaseContrast ? 0.35 : 0.14) }
    static var strokeWidth: CGFloat { increaseContrast ? 1 : 0.5 }
    /// 外圈 0.5 pt black 0.5
    static let outerStroke = NSColor.black.withAlphaComponent(0.5)
    /// 危险色（同 Style.danger）：放弃录制 / 录音上膛后的 ✕。HUD 永远深色，系统红按视图的外观取深色值
    static let danger = NSColor.systemRed
    /// 文字三档：主 / 次 / 再次
    static let text = NSColor.white.withAlphaComponent(0.95)
    static let secondaryText = NSColor.white.withAlphaComponent(0.60)
    static let tertiaryText = NSColor.white.withAlphaComponent(0.40)
    /// 整屏压暗（状态屏的「透出」样式：后面的窗口还看得见；增强对比度时压得更深）
    static var scrim: NSColor { .black.withAlphaComponent(increaseContrast ? 0.82 : 0.68) }
    /// 悬停底（按钮后面 control 圆角的浅色块）white 0.10（增强对比度 0.20）
    static var hoverFill: NSColor { .white.withAlphaComponent(increaseContrast ? 0.20 : 0.10) }
    /// 分组分隔线 1 × 18 white 0.14（增强对比度 0.35）
    static var separator: NSColor { .white.withAlphaComponent(increaseContrast ? 0.35 : 0.14) }
    /// 小底块（键帽、比例按钮、分段轨道、预览槽）white 0.08（增强对比度 0.20）
    static var chipFill: NSColor { .white.withAlphaComponent(increaseContrast ? 0.20 : 0.08) }
    /// 分段里选中的那段 white 0.16（增强对比度 0.32）
    static var selectedFill: NSColor { .white.withAlphaComponent(increaseContrast ? 0.32 : 0.16) }
    /// 色点描边（黑色点在深色栏上也看得见）white 0.35（增强对比度 0.60）
    static var swatchStroke: NSColor { .white.withAlphaComponent(increaseContrast ? 0.60 : 0.35) }
    /// HUD 里的键帽（HUD 菜单的键位、放大镜信息卡的「C」）：11 pt medium 圆体（mac-whisker §3「字体」的键帽）
    static let keyFont: NSFont = {
      let font = NSFont.systemFont(ofSize: 11, weight: .medium)
      return font.fontDescriptor.withDesign(.rounded).flatMap { NSFont(descriptor: $0, size: 11) }
        ?? font
    }()

    /// 遮罩里的浮动控件阴影：black 0.35、模糊 18（CALayer shadowRadius 取一半）、向下 6，必须设 shadowPath
    static func applyShadow(to layer: CALayer, path: CGPath) {
      layer.shadowColor = NSColor.black.cgColor
      layer.shadowOpacity = 0.35
      layer.shadowRadius = 9
      layer.shadowOffset = CGSize(width: 0, height: -6)
      layer.shadowPath = path
    }

    /// HUD 的深色玻璃（截图工具栏和它的托盘 / 菜单 / 录制条、尺寸胶囊、钉图的圆钮、长截图面板，都走这里）：clipped + darkAqua，
    /// content 当 contentView 并垫一层 fill。HUD 的字和图标写死是白的，深色外观的玻璃却不保证自己是暗的：
    /// 系统设置 › 外观 › 液态玻璃选「透明」（系统默认）时，压在亮底上的玻璃几乎全透，白字白图标看不见（2026-11-09 用户反馈
    /// 截图工具栏「几乎透明」：开了「框选时保持屏幕原色」、或者栏落进选区里时，栏下面就是没压暗的亮页面）。屏上实录对比度
    /// 1.8 → 垫了之后 8.7 以上（build/research/toolbar-transparent-2026-11-09/）；玻璃的 tintColor 染深色反而更浅，不用。
    /// 开发机选的是「着色」，那样玻璃自己发灰，所以一直没看出来
    @available(macOS 26, *)
    static func glass(cornerRadius: CGFloat, content: NSView) -> NSGlassEffectView {
      let glass = NSGlassEffectView.clipped(cornerRadius: cornerRadius)
      glass.appearance = NSAppearance(named: .darkAqua)
      content.wantsLayer = true
      content.layer?.backgroundColor = fill.cgColor
      glass.contentView = content
      return glass
    }

    /// 纯图层画的 HUD 小控件（尺寸胶囊、提示、信息卡）：底色 + 内描边 + 圆角，外圈 0.5 pt black 0.5 是边外 0.5 的子图层
    /// （跟着宽高伸缩，圆角大 0.5 同心；亮底上才有和工具栏一样的深色发丝边）。改了尺寸 / 圆角再调一次就行
    static func applySkin(
      to layer: CALayer, radius: CGFloat, curve: CALayerCornerCurve = .continuous
    ) {
      layer.backgroundColor = fill.cgColor
      layer.borderColor = innerStroke.cgColor
      layer.borderWidth = strokeWidth
      layer.cornerRadius = radius
      layer.cornerCurve = curve
      let name = "hud.outerStroke"
      let ring =
        layer.sublayers?.first { $0.name == name }
        ?? {
          let ring = CALayer()
          ring.name = name
          ring.borderWidth = 0.5
          ring.borderColor = outerStroke.cgColor
          ring.autoresizingMask = [.layerWidthSizable, .layerHeightSizable]
          layer.addSublayer(ring)
          return ring
        }()
      ring.frame = layer.bounds.insetBy(dx: -0.5, dy: -0.5)
      ring.cornerRadius = radius + 0.5
      ring.cornerCurve = curve
    }
  }

  /// 全 App 功能强调色（设置 › 通用「强调色」，默认跟随系统：系统是「多色」时就是品牌粉 #FF4D7E，深浅色同值、
  /// 增强对比度时压深到 #D12A5F）。取自 `Accent`：换色后读过它的视图自动重画
  static var brand: Color { Accent.shared.brand }
  /// 强调色的文字色（品牌粉：#D12A5F / 深 #FF8FAB）
  static var brandInk: Color { Accent.shared.ink }
  /// 强调色填充上的符号 / 文字（白；黄色这种亮色上是 black 0.85）
  static var onBrand: Color { Accent.shared.onBrand }
  /// 品牌奶油底（#FFF5F0 / 深 #2A1D22）：关于页、引导的底色，是品牌色、不随强调色变
  static let brandCream = dynamic(
    light: NSColor(red: 1, green: 0.961, blue: 0.941, alpha: 1),
    dark: NSColor(red: 0.165, green: 0.114, blue: 0.133, alpha: 1))
}

/// 种类色块：非 App 结果（命令、网址、搜索、计算…）和设置页头用，视觉重量和 App 图标一致
struct KindTile: View {
  let symbol: String
  let color: Color
  var size: CGFloat = 24

  var body: some View {
    let shape = RoundedRectangle(cornerRadius: Style.Radius.tile(size), style: .continuous)
    glyph
      .foregroundStyle(Style.Family.onTile(color))
      .frame(width: size, height: size)
      .background {
        shape.fill(
          LinearGradient(
            colors: [color.opacity(0.95), color.mix(with: .black, by: 0.18)], startPoint: .top,
            endPoint: .bottom))
      }
      .overlay(shape.strokeBorder(.white.opacity(0.18), lineWidth: 0.5))
  }

  /// 自画的 kitty.* 用配好字号的 NSImage 画：设置侧栏的 List 里按名字取的资源符号（Image("kitty.…")）什么都不画
  /// （2026-10-30 macOS 27 屏外实测：同一个 List 里系统符号、Image(nsImage:) 都正常，别处的 Image("kitty.…") 也正常）
  @ViewBuilder private var glyph: some View {
    if SymbolImage.isCustom(symbol), let image = SymbolImage.sized(symbol, pointSize: size * 0.5) {
      Image(nsImage: image)
    } else {
      Image(symbol: symbol).font(.system(size: size * 0.5, weight: .semibold))
    }
  }
}

/// 键帽（⌘1–9、↩、⌘K）。10.5 pt、左右内边距 5 是刻度的例外（mac-whisker §3「间距」，2026-10-12 视觉对齐时定的不改）：
/// 单个符号（⌘ ↩ ⇧ 宽 10–11）的键帽这样正好贴着最小宽 20（20–21），和高 18 接近方形；左右改成 6 会宽到 22–23，
/// 一排键帽就松了
struct KeyCap: View {
  let text: String
  /// 主按钮（底栏「粘贴 ↩」「打开 ↩」）：强调色实心 + 白色符号。只放符号：白字在品牌粉上约 3.2:1，只够非文本 3:1
  var isPrimary = false
  /// 主按钮这一下是危险操作（启动器「确认清倒废纸篓 ↩」「强制退出 ↩」）：换危险色实心（mac-whisker §3「危险色」）
  var isDanger = false

  init(_ text: String, primary: Bool = false, danger: Bool = false) {
    self.text = text
    isPrimary = primary
    isDanger = danger
  }

  var body: some View {
    // 🌐 🎤 画成系统符号（单色、跟着字色）：emoji 是彩色的，和别的键帽不搭（2026-11-20）
    Group {
      if let symbol = MenuKeys.symbols[text] {
        Image(systemName: symbol).imageScale(.small)
      } else {
        Text(text)
      }
    }
    .font(.system(size: 10.5, weight: isPrimary ? .semibold : .medium, design: .rounded))
    .monospacedDigit()
    .padding(.horizontal, 5)
    .frame(minWidth: 20, minHeight: 18)
    .foregroundStyle(
      isPrimary
        ? AnyShapeStyle(isDanger ? Style.onDanger : Style.onBrand) : AnyShapeStyle(.secondary)
    )
    .background(
      isPrimary
        ? AnyShapeStyle(isDanger ? Style.danger : Style.brand) : AnyShapeStyle(Style.controlFill),
      in: .rect(cornerRadius: Style.Radius.mini, style: .continuous))
  }
}

/// 危险操作的系统按钮（设置里的「删除…」「清空…」，mac-whisker §3「危险色」）：样子还是系统的带边框按钮，标题用
/// 危险色。颜色要挂在标签的 Text 上：macOS 15 的带边框按钮不看 role，也不看挂在按钮外面的 foregroundStyle 和 tint
/// （屏外实测标题都不变色）；role 照给——旁白和系统自己的样式靠它。自己上了色的标题置灰时系统不替它变淡
/// （屏外实测和能点时一个样）：禁用时自己乘上 disabledOpacity（设置 › 状态屏只剩一个状态时的「删除」）
struct DangerButton: View {
  let title: LocalizedStringResource
  let action: () -> Void
  @Environment(\.isEnabled) private var isEnabled

  /// 标题是能本地化的（调用处的字面量会被抽进目录）
  init(_ title: LocalizedStringResource, action: @escaping () -> Void) {
    self.title = title
    self.action = action
  }

  var body: some View {
    Button(role: .destructive, action: action) {
      Text(plain: title).foregroundStyle(
        Style.danger.opacity(isEnabled ? 1 : Style.disabledOpacity))
    }
  }
}

/// 主按钮（Whisker §3 状态：强调色实心 + onBrand 文字，按下 0.97，禁用 0.35）：关于页「更新并重新打开」、引导「继续 /
/// 开始使用」、速查表「完成」、剪贴板对话框的保存 / 创建 / 完成共用。不用系统的 .borderedProminent + tint：它的文字色
/// 由系统定，黄、橙、绿、浅色石墨这些亮强调色上也是白字（AccentPalette.onFill 这时是 black 0.85，AccentTests 锁住），
/// 而且屏外截图自检里画成灰的、看不出来。胶囊形，高度跟 controlSize：regular 和旁边的系统按钮一样高——系统带边框
/// 按钮常规档 15 上高 20（2026-10-12 视觉对齐时量的，原来这里是 22、比旁边的「取消」高 2），26 起系统控件整体加高
/// （WWDC25「Build an AppKit app with the new design」），27 上实测 24（2026-10-17；26 没有真机，按同一次改版算），
/// StyleTests 锁住；large 30（只有引导的「继续 / 开始使用」，旁边没有系统按钮；27 上系统的 large 是 28）。
/// 键盘等价（.defaultAction 等）照常挂在按钮上
struct BrandButtonStyle: ButtonStyle {
  @Environment(\.controlSize) private var controlSize
  @Environment(\.isEnabled) private var isEnabled

  /// 常规档的高和字往上让多少：15 上系统按钮的字在 20 高里偏上 1 pt（上 3.5 / 下 4.5），让 2 pt 并排时基线才齐；
  /// 27 上系统按钮的字在 24 高里居中，不用让（屏外逐像素和按基线并排都对过）
  private static let regular: (height: CGFloat, lift: CGFloat) = {
    if #available(macOS 26, *) { (24, 0) } else { (20, 2) }
  }()

  func makeBody(configuration: Configuration) -> some View {
    let large = controlSize == .large
    configuration.label
      .lineLimit(1)
      .foregroundStyle(Style.onBrand)
      .padding(.horizontal, large ? 16 : 11)
      .padding(.bottom, large ? 0 : Self.regular.lift)
      .frame(minHeight: large ? 30 : Self.regular.height)
      .background(Style.brand, in: .capsule)
      .contentShape(.capsule)
      .opacity(isEnabled ? 1 : Style.disabledOpacity)
      .scaleEffect(configuration.isPressed ? 0.97 : 1)
      .animation(.easeOut(duration: 0.1), value: configuration.isPressed)
  }
}

/// 一个组合拆成键帽（⌘ ⇧ 这类修饰键各一个，剩下的是一个）：「⇧⌘S」→ ⇧ ⌘ S。
/// 快捷键录制框、速查表、引导、启动器选中行共用。键帽之间 3 同样是刻度的例外（见 KeyCap）：一组键读成一个组合
struct KeyCombo: View {
  let combo: String

  init(_ combo: String) { self.combo = combo }

  var body: some View {
    HStack(spacing: 3) {
      ForEach(Self.caps(combo), id: \.self) { KeyCap($0) }
    }
    .accessibilityElement(children: .ignore)
    .accessibilityLabel(combo)
  }

  /// 前面的修饰键逐个拆开，其余整体一个键帽；只有修饰键时就是这几个修饰键。🌐（fn）也算修饰键：App 快捷键里
  /// 系统给每个 App 加的「窗口 › 移动与调整大小」那些是 🌐⌃F 这样的
  static func caps(_ combo: String) -> [String] {
    let modifiers = combo.prefix { "🌐⌃⌥⇧⌘".contains($0) }
    let rest = combo.dropFirst(modifiers.count).trimmingCharacters(in: .whitespaces)
    return modifiers.map(String.init) + (rest.isEmpty ? [] : [rest])
  }
}

/// 发丝线（分隔线）：横线（vertical 时竖线），0.5 pt `Style.hairline`，增强对比度时 1 pt。
/// 长度由外面定：横线铺满宽度，竖线用 `.frame(height:)` 给高
struct Hairline: View {
  var vertical = false
  @Environment(\.colorSchemeContrast) private var contrast

  var body: some View {
    let width = Style.hairlineWidth(contrast)
    Style.hairline.frame(width: vertical ? width : nil, height: vertical ? nil : width)
      .accessibilityHidden(true)
  }
}

@available(macOS 26, *)
extension NSGlassEffectView {
  /// 建一块玻璃，图层按同一个圆角（连续曲线）再裁一遍。**AppKit 里建玻璃一律走这里**：macOS 27 上玻璃所在的窗口当 key 时，
  /// 玻璃会在圆角外面（到它自己的方角）画一层很淡的黑（透明度约 4%–20%），四个角露出方形的黑边，窗口的系统阴影也按它算成
  /// 方的（2026-10-19 先在浮层上修了，e0c05c8f；2026-11-06 用户又在长截图面板上看到：那次只修了浮层，长截图面板、
  /// 截图工具栏、尺寸胶囊各自建玻璃，漏了）。不当 key 时没有。裁了之后圆角外全透明（独立小程序比过，
  /// build/research/launchpad/probe/border/）
  static func clipped(cornerRadius: CGFloat) -> NSGlassEffectView {
    let glass = NSGlassEffectView()
    glass.cornerRadius = cornerRadius
    glass.wantsLayer = true
    glass.layer?.cornerRadius = cornerRadius
    glass.layer?.cornerCurve = .continuous
    glass.layer?.masksToBounds = true
    return glass
  }
}

extension InsettableShape {
  /// 沿形状内侧描一圈发丝线：0.5 pt（增强对比度 1 pt）；color 默认 `Style.hairline`（错误卡等传自己的颜色）
  func hairlineBorder(_ color: Color = Style.hairline) -> some View {
    HairlineBorder(shape: self, color: color)
  }

  /// 中性选中高亮（Style.selectedFill）在增强对比度时加的 1 pt 强调色 0.6 描边（mac-whisker §7），平时不画。
  /// 启动器、剪贴板、翻译历史、动作菜单、管理收藏夹、设置侧栏的选中高亮共用
  func contrastSelectionBorder() -> some View {
    ContrastSelectionBorder(shape: self)
  }
}

private struct ContrastSelectionBorder<S: InsettableShape>: View {
  let shape: S
  @Environment(\.colorSchemeContrast) private var contrast

  var body: some View {
    if contrast == .increased {
      shape.strokeBorder(Style.brand.opacity(0.6), lineWidth: 1).allowsHitTesting(false)
    }
  }
}

private struct HairlineBorder<S: InsettableShape>: View {
  let shape: S
  let color: Color
  @Environment(\.colorSchemeContrast) private var contrast

  var body: some View {
    shape.strokeBorder(color, lineWidth: Style.hairlineWidth(contrast)).allowsHitTesting(false)
  }
}

/// 输入框底（Whisker §2：Style.inputFill + 发丝线（26 起深一档的 Style.inputRim；增强对比度 1 pt），圆角 card）：翻译原文框、
/// 历史搜索框、剪贴板对话框的输入框、快捷键录制框共用。isFocused 时换成焦点环（Whisker §3「输入框焦点」：1 pt 品牌粉 0.55 描边
/// + 粉 0.18 外发光），淡入淡出；翻译原文框只在「在改」时才给 true（TranslatePanelView.showsSourceFocus，美化 V7）
struct InputBox: ViewModifier {
  var isFocused = false
  @Environment(\.colorSchemeContrast) private var contrast

  func body(content: Content) -> some View {
    let shape = RoundedRectangle(cornerRadius: Style.Radius.card, style: .continuous)
    let fade = Animation.easeOut(duration: Style.fadeIn)
    content
      .background(Style.inputFill, in: shape)
      // 外发光画在描边上再模糊（不给整块加 shadow：那样连里面的字都带光晕）
      .background {
        shape.stroke(Style.brand.opacity(0.18), lineWidth: 4).blur(radius: 2)
          .opacity(isFocused ? 1 : 0)
          .animation(fade, value: isFocused)
      }
      .overlay {
        shape
          .strokeBorder(
            isFocused ? Style.brand.opacity(0.55) : Style.inputRim,
            lineWidth: isFocused ? 1 : Style.hairlineWidth(contrast)
          )
          .animation(fade, value: isFocused)
      }
  }
}

/// Panel 里的内容卡片表面（Whisker §2，翻译卡、词典卡、剪贴板 ⌘Y 大卡共用）：圆角 card；浅色 white 0.55、深色 white 0.06 底
/// + 发丝线描边（增强对比度 1 pt）+ 深色的顶部高光（内圈 1 pt white 0.12→clear，顶部 40%，同 PanelRim 的画法：
/// 纯色描边 + 渐变蒙版，不直接拿渐变描边，原因见 PanelRim）；
/// 不加阴影（§3 层级：卡片不加阴影）。降低透明度时底换成 windowBackground 0.9（§7，只在 15；26 交给玻璃）。
/// tint：错误卡（systemRed）= tint 0.05 底 + tint 0.18 描边、没有高光
struct CardSurface: ViewModifier {
  var tint: Color?
  @Environment(\.colorScheme) private var scheme
  @Environment(\.accessibilityReduceTransparency) private var reduceTransparency

  func body(content: Content) -> some View {
    let shape = RoundedRectangle(cornerRadius: Style.Radius.card, style: .continuous)
    let dark = scheme == .dark
    let opaque = Style.opaqueUnderlay(reduceTransparency: reduceTransparency)
    content
      .background {
        ZStack {
          if opaque {
            shape.fill(Color(nsColor: .windowBackgroundColor).opacity(0.9))
          }
          if let tint {
            shape.fill(tint.opacity(0.05))
          } else if !opaque {
            shape.fill(.white.opacity(dark ? 0.06 : 0.55))
          }
        }
      }
      .overlay {
        shape.hairlineBorder(tint?.opacity(0.18) ?? Style.hairline)
        if dark, tint == nil {
          shape.strokeBorder(Color.white.opacity(0.12), lineWidth: 1)
            .mask(
              LinearGradient(
                stops: [.init(color: .black, location: 0), .init(color: .clear, location: 0.4)],
                startPoint: .top, endPoint: .bottom)
            )
            .allowsHitTesting(false)
        }
      }
  }
}

extension View {
  /// 内容卡片表面，见 `CardSurface`
  func cardSurface(tint: Color? = nil) -> some View { modifier(CardSurface(tint: tint)) }

  /// 面板内浮层的阴影（mac-whisker §3「层级」）：black 0.25 / 模糊 18 / 向下 8。面板里浮起来的东西共用——动作菜单
  /// （Shell/ActionMenu，五处）、剪贴板对话框（Clipboard/Dialogs）；便签屏幕边缘那叠里打开的便签和预览卡
  /// （Notes/NoteDeckView：透明面板上浮着的纸）也用它；别各写各的。只挂在底上（材质那一层）或整块不含字的
  /// 视图上：挂在带字的内容上会给每个字都加阴影
  func floatingShadow() -> some View { shadow(color: .black.opacity(0.25), radius: 18, y: 8) }

  /// 面板里浮起来的卡片的底（⌘K 动作菜单、剪贴板对话框；mac-whisker §3「层级」）。macOS 26 起（2026-11-23 美化 V4）：
  /// 光是材质的话在玻璃面板上和后面的列表糊在一起（浅色差不多亮、深色只深一点、阴影几乎看不见），所以材质上再垫一层
  /// 面板那种底（Style.floatingUnderlay）、1 pt 发丝线、投影加深，阴影只挂在底上。15 原样走 legacy（各处原来的
  /// 材质 + hairlineBorder + floatingShadow）
  @ViewBuilder func floatingSurface<S: InsettableShape, Legacy: View>(
    _ shape: S, else legacy: (Self) -> Legacy
  ) -> some View {
    if #available(macOS 26, *) {
      background {
        shape.fill(.regularMaterial)
          .overlay(shape.fill(Color(nsColor: Style.floatingUnderlay)))
          .shadow(color: .black.opacity(0.35), radius: 22, y: 10)
      }
      .overlay(shape.strokeBorder(Style.floatingRim, lineWidth: 1))
    } else {
      legacy(self)
    }
  }
}

/// 空状态（剪贴板面板、翻译浮窗、翻译历史共用，2026-10-12 由两处各写一份合成）：28 pt 符号 + 14 semibold 标题 +
/// 下面的说明 / 文字按钮 / 键帽（12 pt），间距 8，在给它的地方里居中。四周留白由用的地方加（翻译浮窗 20：标题长了
/// 折行时别贴边）。启动器的空结果是一行 13 secondary（有意的紧凑写法），不用它
extension Style {
  /// 一行字（系统字体 size 号）在 width 宽里放不放得下（多语言：英文长，固定宽的格子里放不下的才折成两行，放得下的照旧一行、
  /// 一个像素都不变）。按 NSString 量，和 SwiftUI 的 Text 同一套字体排版
  static func fitsOneLine(_ text: String, size: CGFloat, width: CGFloat) -> Bool {
    let measured = (text as NSString).size(withAttributes: [.font: NSFont.systemFont(ofSize: size)])
    return measured.width.rounded(.up) <= width
  }
}

struct EmptyState<Detail: View>: View {
  let symbol: String
  /// 能本地化的字（调用处的字面量会被抽进目录）
  let title: LocalizedStringResource
  @ViewBuilder var detail: Detail

  var body: some View {
    VStack(spacing: 8) {
      Image(symbol: symbol)
        .font(.system(size: 28))
        .symbolRenderingMode(.hierarchical)
        .foregroundStyle(.tertiary)
      Text(plain: title)
        .font(.system(size: 14, weight: .semibold))
        .multilineTextAlignment(.center)
      detail.font(.system(size: 12))
    }
    .frame(maxWidth: .infinity, maxHeight: .infinity)
  }
}

/// Panel 皮肤的描边：外圈 0.5 pt 发丝线 + 内圈 1 pt 顶部高光（macOS 26 用玻璃时不画：玻璃自己画边、响应增强对比度）。
/// 高光是纯色描边 + 渐变蒙版（都是不带位图的图层），**不要写回 `strokeBorder(LinearGradient…)`**：拿渐变描形状，
/// SwiftUI 会把它栅格化成形状外接矩形那么大的位图图层（PaintShapeLayer），P3 屏上每像素 8 字节——一条 1 pt 的线，
/// 720 × 520 的面板要 11.4 MB，收起后也不还，窗口高度做动画时每帧重画一遍（3.5–4 ms，改后 0.9 ms）、还同时留两三份。
/// 2026-10-07 正式版实测：三块面板的描边 34 MB + 翻译四张卡的高光 11 MB 常驻。两种画法屏外逐像素最多差 1/255。
/// `StyleTests.rimAndCardHighlightAreNotRasterized` 锁住；规矩在 mac-whisker §8
struct PanelRim: View {
  @Environment(\.colorScheme) private var scheme
  @Environment(\.colorSchemeContrast) private var contrast

  var body: some View {
    if #unavailable(macOS 26) { rim }
  }

  /// 15 的那一套（截图自检在 26 起的开发机上也直接画它看回退分支）
  var rim: some View {
    let shape = RoundedRectangle(cornerRadius: Style.Radius.panel, style: .continuous)
    let dark = scheme == .dark
    let high = contrast == .increased
    return ZStack {
      shape.strokeBorder(Color.white.opacity(dark ? 0.16 : 0.55), lineWidth: 1)
        .mask(
          LinearGradient(
            stops: [.init(color: .black, location: 0), .init(color: .clear, location: 0.35)],
            startPoint: .top, endPoint: .bottom))
      shape.strokeBorder(
        Color.black.opacity(high ? 0.25 : dark ? 0.28 : 0.10), lineWidth: high ? 1 : 0.5)
    }
    .allowsHitTesting(false)
  }
}

/// 左右抖一下：0, −7, 6, −4, 2, 0，共 0.4 s，count 变一次播一次。刘海岛报错时整座岛抖（Shell/Island.swift）、
/// 状态屏挡下一次触碰时标题抖（StatusScreen/StatusScreenView.swift）共用
struct Shake: ViewModifier {
  let count: Int
  let enabled: Bool

  func body(content: Content) -> some View {
    content.keyframeAnimator(initialValue: CGFloat(0), trigger: count) { view, x in
      view.offset(x: enabled ? x : 0)
    } keyframes: { _ in
      KeyframeTrack {
        LinearKeyframe(-7, duration: 0.07)
        LinearKeyframe(6, duration: 0.08)
        LinearKeyframe(-4, duration: 0.08)
        LinearKeyframe(2, duration: 0.08)
        LinearKeyframe(0, duration: 0.09)
      }
    }
  }
}

extension View {
  /// 截图家族的卡片（飞行卡片、常驻缩略图同一套，交接时对得上）：按 shape 裁、发丝线描边 white 0.25（增强对比度时
  /// 1 pt）、阴影 black 0.28 / r16 / y6（mac-whisker §3「层级」）。shown = false 时描边和阴影都透明（飞行卡片起飞前
  /// 是选区原样，飞的头 0.18 s 里长出来）
  func shotCard<S: InsettableShape>(_ shape: S, shown: Bool = true) -> some View {
    clipShape(shape)
      .overlay(
        shape.strokeBorder(
          Style.Shot.cardStroke.opacity(shown ? 1 : 0), lineWidth: Style.HUD.strokeWidth)
      )
      .shadow(color: Style.Shot.cardShadow.opacity(shown ? 1 : 0), radius: 16, y: 6)
  }

  /// HUD 皮肤（`Style.HUD`）：底色、内描边、外 0.5 pt 描边、主文字色。降低透明度（底色 0.97）、增强对比度（内描边
  /// 1 pt white 0.35）在取值时判断：悬停才建这些按钮，每次悬停都重新取。
  /// macOS 26 起是深色液态玻璃（mac-whisker §2「26 分支」），不画底色和描边，两个无障碍开关交给玻璃。
  /// 常驻缩略图的胶囊和圆钮（Screenshot/ShotShelf.swift）、状态屏的退出提示和透出样式的底板（StatusScreenView）、
  /// 便签屏幕边缘标签列下的「+N」和「+」（Notes/NoteDeckView）共用。
  /// 屏外截图自检里 `Capsule()` 的两端各多一小段竖线，**真机没有**（2026-10-10 同一块视图真上屏抓图逐像素对过）：
  /// Capsule、RoundedRectangle 默认都是 continuous 圆角，SwiftUI 把描边交给一个 CALayer（cornerCurve continuous +
  /// borderWidth）；圆角被夹到高的一半时，截图自检走的 `CALayer.render(in:)` 在两端各多画一段直线（内、外描边各一条，
  /// 和线宽无关，底色那层没有），窗口服务器画的没有。传 `Capsule(style: .circular)` 屏外也干净，但真机上两端的边缘像素
  /// 会跟着变，所以没换；纯图层那边的同一件事见 SelectionView 的提示胶囊
  /// glass：macOS 26 起换不换液态玻璃。**小圆钮传 false**（2026-10-26 用户在 macOS 27 上报「晾衣绳的
  /// 关闭按钮样式不对」：22 点的圆钮上玻璃画出来是一块比它大、带圆角的方块——玻璃自己的边缘和高光铺到了
  /// 视图外面，圆形就看不出来了；排版尺寸是对的 22 × 22，问题只在画出来的样子）。照 mac-whisker §2
  /// 「26 上仍是填充」那一条处理：这几件小控件留在填充皮肤上
  @ViewBuilder func hudSkin<S: InsettableShape>(_ shape: S, glass: Bool = true) -> some View {
    if #available(macOS 26, *), glass {
      // 垫 HUD 底色：液态玻璃「透明」时深色玻璃压在亮底上几乎全透（见 Style.HUD.glass）
      foregroundStyle(Color(nsColor: Style.HUD.text))
        .background(Color(nsColor: Style.HUD.fill), in: shape)
        .glassEffect(.regular, in: shape)
        .environment(\.colorScheme, .dark)
        .contentShape(shape)
    } else {
      foregroundStyle(Color(nsColor: Style.HUD.text))
        .background(Color(nsColor: Style.HUD.fill), in: shape)
        .overlay(
          shape.strokeBorder(
            Color(nsColor: Style.HUD.innerStroke), lineWidth: Style.HUD.strokeWidth)
        )
        .overlay(
          shape.inset(by: -0.5).strokeBorder(Color(nsColor: Style.HUD.outerStroke), lineWidth: 0.5)
        )
        .contentShape(shape)
    }
  }
}

extension CALayer {
  /// 加一条从 from 走到 to 的弹簧（2026-12-09 设置焕新 B4）：同一个 key 上还有一条弹簧在走（中途换目标）时，新的这条
  /// 接上它此刻的速度——投到新的这一段上，不再从静止起步、顿一下。旧的不是弹簧、值不是数 / 点 / 尺寸 / 矩形时照旧从静止起步。
  /// from、to 都写明（下一次换目标要靠它们算这一条的速度）；不是弹簧的动画原样加上
  func addSpring(_ animation: CABasicAnimation, forKey key: String, from: Any, to: Any) {
    animation.fromValue = from
    animation.toValue = to
    if let spring = animation as? CASpringAnimation,
      let old = self.animation(forKey: key) as? CASpringAnimation, old.beginTime > 0,
      let oldFrom = Style.components(old.fromValue), let oldTo = Style.components(old.toValue),
      let newFrom = Style.components(from), let newTo = Style.components(to),
      oldFrom.count == newFrom.count, oldTo.count == newTo.count, oldFrom.count == newTo.count
    {
      let elapsed = convertTime(CACurrentMediaTime(), from: nil) - old.beginTime
      let rate = Style.spring(
        at: max(0, elapsed), mass: old.mass, stiffness: old.stiffness, damping: old.damping,
        initialVelocity: old.initialVelocity
      ).velocity
      let speed = zip(oldFrom, oldTo).map { rate * ($1 - $0) }
      let span = zip(newFrom, newTo).map { $1 - $0 }
      let length = span.reduce(0) { $0 + $1 * $1 }
      if length > 1e-6 {
        spring.initialVelocity = zip(speed, span).reduce(0) { $0 + $1.0 * $1.1 } / length
        spring.duration = spring.settlingDuration
      }
    }
    add(animation, forKey: key)
  }
}

extension NSWindow {
  /// 窗口帧走 SwiftUI 的弹簧（2026-12-09 设置焕新 B4：macOS 15 起 NSAnimationContext.animate 收 SwiftUI 的动画，
  /// 窗口帧也认，实测真弹簧、中途换目标接着速度；原来窗口帧只能拿贝塞尔近似）。animation 为 nil（不动画、减弱动态
  /// 效果）时走零时长的 animator：直接 setFrame 盖不掉正在跑的帧动画，零时长的 animator 盖得掉（同样实测过）。
  /// completion 只放晚到也无妨的事（刷新阴影）：弹簧的完成回调要等完全停稳，0.42 s 的弹簧实测 1.1 s 才到
  func animateFrame(
    _ frame: NSRect, with animation: Animation?, completion: (@MainActor () -> Void)? = nil
  ) {
    if let animation {
      NSAnimationContext.animate(animation) {
        animator().setFrame(frame, display: true)
      } completion: {
        completion?()
      }
    } else {
      NSAnimationContext.runAnimationGroup { context in
        context.duration = 0
        animator().setFrame(frame, display: true)
      } completionHandler: {
        MainActor.assumeIsolated { completion?() }
      }
    }
  }

  /// 同上，只挪位置
  func animateOrigin(_ origin: NSPoint, with animation: Animation?) {
    animateFrame(NSRect(origin: origin, size: frame.size), with: animation)
  }
}
