// 不激活前台的浮层（NSPanel）：剪贴板面板、翻译浮窗、启动器共用这一个类，各建一个实例（PLAN §4）。
// 显示只 orderFrontRegardless + makeKey，永远不调 NSApp.activate：前台 App 保持不变，
// 粘贴时发的 ⌘V、划词时发的 ⌘C 才会落到它身上。
// 外观是 Whisker 的 Panel 皮肤（mac-whisker §2）：无边框、16 pt 连续圆角（maskImage 裁，系统阴影跟着走；蒙版按屏幕倍率现画，
// issue #106）+ 描边
// （macOS 26 起换成液态玻璃 NSGlassEffectView，不画描边，玻璃里垫一层 Style.panelUnderlay）；
// 出现时只淡入（原来内容还从上方落下 6 pt，2026-12-21 用户嫌「很奇怪」去掉了），用户关掉时一块替身在原位淡出（真窗口立刻收走，键盘马上回到原 App；不用系统的窗口淡出，
// 它会泛白，见 fadeOutStandIn），高度可带动画伸缩。
// ⌘Y 放大预览用 zoom / unzoom：从检查器卡片的位置长出来、缩回去。剪贴板、启动器、翻译浮窗可选「挤压入场」（设置 › 通用「动效」，squeezesIn）。
// 翻译浮窗、剪贴板面板、启动器（frameName）：present 带 anchor 时出现在光标右下 12 pt（放不下翻到另一侧，体检 A13），
// 带 atTop 时在屏幕上方，都不带时回到用户上次拖到的位置（userFrame；所在屏不是鼠标所在屏时换算到鼠标所在屏同一相对位置）；
// 只有用户拖过、拖宽过才记下新位置。剪贴板面板、启动器的这三种由设置里的「面板位置」选（2026-11-04，同翻译「浮窗位置」）。
// 剪贴板的卡片样式（bottomSpanning，issue #88）：每次摆在鼠标所在屏可见区的底部、左右下各留 8 pt 横跨整块屏，不能拖、
// 不记位置；从屏幕底边升起（glide 弹簧，同挤压入场逐帧挪窗口）、关掉时替身往下沉着淡出。改高度时底边不动、往上长
// （开对话框，#88 K2），内容贴底；⌘Y 大卡摆在它上面那块。

import AppKit
import Carbon.HIToolbox
import OSLog
import SwiftUI

final class OverlayPanel: NSPanel {
  /// 自动收起的时机。固定（isPinned）只管这一条「点别处不收起」；Esc、⌘W、再按热键一律收起（mac-overlay-panel §2）
  enum AutoHide {
    /// 点本 App 浮层以外的地方就关（剪贴板面板、启动器）
    case clickOutside
    /// 失去 key 就关（翻译浮窗）
    case resignKey
  }

  var onHide: (() -> Void)?
  /// 最近一次收起是用户用键盘特意关的（Esc、⌘W、再按一次快捷键），onHide 里看；点别处、失焦、给别的让路（hide）都不算
  private(set) var closedByKeyboard = false
  /// 这次显示前处于 key 的自家浮层：收起时把 key 还给它（翻译浮窗用）
  private(set) weak var previousKeyPanel: OverlayPanel?
  /// 第 8 批：面板被叫出来当 key 时，之前 key 的自家哪个窗口（便签那叠 / 浮动便签 / 全部便签窗口 / 设置窗）。
  /// 面板开着时用户点回了自家别的窗口就改记它；别的 App 被激活了就清掉。粘贴时直接落进它里面（R12）
  private(set) weak var pasteTargetWindow: NSWindow?
  private var isWatchingPasteTarget = false
  /// 别的 App 被激活时清掉的那个粘贴目标和清掉它的那个 App：拿回键盘时抢走它的正是这个 App（慢 App 启动那一下），
  /// 就放回去（LaunchSteal.onReclaim）；你点进别的 App 清掉的不放回
  private weak var droppedPasteTarget: NSWindow?
  private var droppedBy: pid_t?
  /// 这一次拿键盘呼出：呼出前点开的慢 App 启动完抢走键盘时拿回来（Shell/LaunchSteal.swift）；收起就放掉
  private var launchSteal: LaunchSteal?
  /// ⌘ 组合键先给它处理，返回 true 表示已处理
  var keyEquivalentHandler: ((NSEvent) -> Bool)?
  private let autoHide: AutoHide
  private let isPinned: () -> Bool
  /// 记位置用的名字（翻译浮窗）：nil 时每次都居中到鼠标所在屏
  private let frameName: String?
  /// 日志里叫它什么（出现、收起各记一行）：默认是 frameName 或内容视图的类型名；内容包了 AnyView 的由建它的地方另给
  var logKind: String
  /// 这次显示时摆好的左上角和宽度：收起时和它不同 = 用户拖过 / 拖宽过，才记下来（跟随鼠标摆的位置不算「上次位置」）
  private var placed: (topLeft: NSPoint, width: CGFloat)?
  /// 用户上次拖到的左上角和宽度（启动时从 frameName 读回）：不带锚点出现时回到这里，不用内存里上次弹出的位置
  private var userFrame: (topLeft: NSPoint, width: CGFloat)?
  /// 下一次出现时的锚点（present 传进来的鼠标位置）
  private var anchor: NSPoint?
  /// 这一次出现放到屏幕上方（翻译浮窗「屏幕上方」：和 topAnchored 的启动器同一个位置，但只管这一次）
  private var atTop = false
  /// 这一次出现挂在这个图标下面（主界面：点菜单栏图标打开的，图标在屏幕上的位置）
  private var below: NSRect?
  /// 点在这些地方（屏幕坐标）不算点了外面（主界面：15–26 上再点一下菜单栏图标由图标自己收起，见 StatusItem.ownsClick）
  var ignoresClick: (NSPoint) -> Bool = { _ in false }
  /// 启动器：每次都放在鼠标所在屏、顶边在可见区 20% 处，高度随内容往下伸缩
  private let topAnchored: Bool
  /// 剪贴板的卡片样式（issue #88）：每次都摆在鼠标所在屏可见区的底部、横跨整块屏（frame(spanningBottomOf:height:)），
  /// 从底边升起、往下沉着收起；不能拖、不记位置
  private let bottomSpanning: Bool
  private var mouseMonitors: [Any] = []
  /// SwiftUI 内容：入场时它下落，材质本身不动
  private let host: NSView
  /// 上次淡出的时刻：淡出的替身还在时又被呼出，就不再淡入（不然旧内容叠在新内容上）
  private var lastDismiss: CFTimeInterval = 0
  /// 用户正在拖左右边改宽度：这期间改高度不做动画（动画结束会盖掉拖动设的帧）
  fileprivate var isUserResizing = false
  /// 记宽度的偏好键（2026-11-05 拍板 W1；这台电脑自己的状态，不注册默认值、不跟导出走）：拖左右边松手时写，
  /// 每次出现前按它摆宽度；没写过（0）就不动（翻译浮窗拖过的宽度以前记在 frameName 里，照旧用那份）。
  /// 「恢复默认大小」写回默认宽度
  var widthKey: String?
  /// 拖下边改「最高多高」（W2）：设了才有下边的拖边。拖的时候窗口跟着鼠标、夹在 heightRange 里（不听内容改高度），
  /// 松手交给 heightDragged 记下来，内容再按新的上限把高度改回去（内容少时照样缩回去）
  var heightRange: (() -> ClosedRange<CGFloat>)? {
    didSet {
      guard oldValue == nil, heightRange != nil else { return }
      host.superview?.addSubview(ResizeEdge(side: .bottom))
    }
  }
  var heightDragged: ((CGFloat) -> Void)?
  /// 正在拖下边：内容这时要改的高度先不做（松手后内容会按新的上限再改一次）
  fileprivate var isDraggingHeight = false
  /// 内容最近一次要的高度：拖下边松手后先回到它（新上限算出来的高度要是没变，内容不会再要一次）
  fileprivate var requestedHeight: CGFloat?
  /// 面板自己定的顶边（摆位置、改高度时记下）：改高度按它、不按窗口眼下的顶边。2026-12-09 用户报启动器偶尔顶到屏幕
  /// 最上面、高度停在旧值：帧被别的东西改了（存下的位置顶边正好是菜单栏下沿、x 没动，像系统把伸出菜单栏的帧压回来的样子；
  /// 2026-12-11 查清是宿主排版时改帧，见 deferredUntilLaidOut），原来按眼下的顶边伸缩，就一直错下去。用户在面板上按下鼠标
  /// （拖窗口、拖边）就作废，听窗口的
  private var anchoredTop: CGFloat?
  /// 面板自己起的弹簧（改高度、move、zoom，animateOwnFrame）最晚什么时候停稳：这之前中间帧不算被别人改了，眼下的帧是半路上的、
  /// 和新要的一样也不能当「不用改」（见 setContentHeight）。按时间算、不数完成回调：被顶掉的弹簧不一定回调，原来的计数
  /// （heightAnimations）屏外随机测试里卡在 12–18 段减不回来，「被别人改了就对回去」那道保险就一直不生效
  private var frameAnimationEnd: CFTimeInterval = 0
  private var isAnimatingFrame: Bool { CACurrentMediaTime() < frameAnimationEnd }
  /// 面板的弹簧最长多久停稳：最慢的 islandGrow（0.42 s）实测约 1.1 s
  private static let frameSettleTime: CFTimeInterval = 1.2
  /// 自己的弹簧要落到哪（animateOwnFrame 记下）：最后不到 1 pt 那截由 landFrame 直接落
  private var frameTarget: NSRect?
  /// 被改了的帧已经排着对回去 / 这次要的高度已经对回去过一次（系统再改回来就不拉锯，内容要新的高度时重置）
  private var repairScheduled = false
  private var hasRepaired = false
  /// 每次出现 / 收起加一：缩回动画的收尾发现期间又被打开（或已被别处收起）就什么都不做
  private var showGeneration = 0
  /// 出现时用挤压入场（设置 › 通用「动效」的开关，剪贴板 / 启动器 / 翻译浮窗共用）；false 只淡入
  var squeezesIn: () -> Bool = { false }
  /// 正在挤压入场 / 升起：起止帧、开始时刻、用哪条弹簧，逐帧驱动的显示器刷新
  private var squeeze: (start: NSRect, end: NSRect, began: CFTimeInterval, spring: Spring)?
  private var squeezeLink: CADisplayLink?
  /// 窗口自己的排版（layoutIfNeeded）嵌套了几层；排版中要改的帧排完再改（见 layoutIfNeeded）
  private var layoutDepth = 0
  /// SwiftUI 宿主自己的 layout() 嵌套了几层（PanelHost 记）：SwiftUI 在这里出内容、顺手发 onChange，这时也不能改帧
  fileprivate(set) var hostLayoutDepth = 0
  private var frameChangeAfterLayout: (() -> Void)?
  private var frameChangeScheduled = false

  /// - Parameters:
  ///   - minSize: 传了就允许拖左右边改宽度（无边框窗口没有系统的拖边，用两条 ResizeEdge）
  ///   - frameName: 传了就记住用户拖到的位置和宽度（首次居中），present 可带锚点跟随鼠标；不传则每次显示都居中到鼠标所在屏幕
  ///   - topAnchored: 放在屏幕上部（启动器），配合 setContentHeight 伸缩
  ///   - bottomSpanning: 摆在屏幕底部、横跨整块屏（剪贴板的卡片样式），从底边升起
  ///   - firstMouse: 不是 key 时第一下点击也交给内容（App 快捷键：按着 ⌘ 时面板不拿键盘，点一行要直接执行）
  init<Content: View>(
    size: NSSize, minSize: NSSize? = nil, frameName: String? = nil, topAnchored: Bool = false,
    bottomSpanning: Bool = false, firstMouse: Bool = false, autoHide: AutoHide,
    isPinned: @escaping () -> Bool, content: Content
  ) {
    self.autoHide = autoHide
    self.isPinned = isPinned
    self.frameName = frameName
    logKind = frameName ?? String(String(describing: Content.self).prefix { $0 != "<" })
    self.topAnchored = topAnchored
    self.bottomSpanning = bottomSpanning
    let hosting = PanelHost(rootView: PanelRoot(content: content, bottom: bottomSpanning))
    hosting.firstMouse = firstMouse
    hosting.sizingOptions = []  // 窗口大小由这里定，不让 SwiftUI 的理想尺寸反推窗口
    hosting.wantsLayer = true
    host = hosting
    // styleMask 必须在 init 里一次写全：.nonactivatingPanel 初始化后再加不生效
    super.init(
      contentRect: NSRect(origin: .zero, size: size),
      styleMask: [.nonactivatingPanel, .borderless],
      backing: .buffered, defer: true)
    isFloatingPanel = true
    level = Self.windowLevel
    hidesOnDeactivate = false
    becomesKeyOnlyIfNeeded = false
    isReleasedWhenClosed = false
    collectionBehavior = [.canJoinAllSpaces, .fullScreenAuxiliary]
    // 卡片样式横跨屏幕底部、每次重新摆：不让拖走
    isMovableByWindowBackground = !bottomSpanning
    isOpaque = false
    backgroundColor = .clear
    hasShadow = true
    animationBehavior = .none
    if let minSize { contentMinSize = minSize }
    // 材质（mac-whisker §2）：root 是窗口的 contentView，内容和左右拖边放进 background
    let (root, background) = Self.makeBackground()
    hosting.frame = background.bounds
    hosting.autoresizingMask = [.width, .height]
    background.addSubview(hosting)
    if minSize != nil {
      for edge in [ResizeEdge.Side.left, .right] { background.addSubview(ResizeEdge(side: edge)) }
    }
    contentView = root
    for name in [NSWindow.didResizeNotification, NSWindow.didMoveNotification] {
      NotificationCenter.default.addObserver(
        self, selector: #selector(frameDidChange), name: name, object: self)
    }
    // 不用 setFrameAutosaveName：它连跟随鼠标摆的位置也记，「上次位置」就成了上次弹出的地方
    if let frameName {
      if setFrameUsingName(frameName) {
        userFrame = (NSPoint(x: frame.minX, y: frame.maxY), frame.width)
      } else {
        center()
      }
    }
  }

  /// 浮层的层级（2026-12-21 用户：卡片样式的剪贴板面板被别的 App 的「另存为」盖住）。原来是 .floating（3），别的 App 的模态
  /// 对话框（.modalPanel，8）、同在浮动层的面板都会压在上面。现在放在程序坞（20）之上、菜单栏（24）之下一层：呼出来就在最上面；
  /// 菜单和截图遮罩（弹出菜单层级起）、输入法候选窗（本机微信输入法在最高的几层）、工具提示（系统按它挂的窗口往上摆）、
  /// 刘海岛和状态栏层级的装饰照旧在它上面；不到菜单栏那一层，系统照旧把伸进菜单栏的面板压回菜单栏下沿。
  /// 从浮层里开的存储 / 打开面板要比它高（FilePanel）
  static let windowLevel = NSWindow.Level(rawValue: NSWindow.Level.mainMenu.rawValue - 2)

  /// 材质底：返回窗口的 contentView 和放内容的那一层（面板和退场淡出的替身用同一份；程序坞预览的面板也用它，2026-10-22）
  static func makeBackground() -> (root: NSView, background: NSView) {
    if #available(macOS 26, *) {
      // 液态玻璃：圆角交给玻璃（不用 maskImage、PanelRim 不画），内容进它的 contentView（玻璃用 Auto Layout 撑满）
      // 图层按同一个圆角再裁一遍（macOS 27 当 key 时圆角外的黑边，见 NSGlassEffectView.clipped）
      let glass = NSGlassEffectView.clipped(cornerRadius: Style.Radius.panel)
      let background = GlassUnderlay()  // 垫一层底：玻璃「透明」时字压不住背后（Style.panelUnderlay）
      background.autoresizingMask = [.width, .height]  // 自动缩放掩码和玻璃撑满它的约束一致、不打架
      glass.contentView = background
      return (glass, background)
    }
    let effect = material()
    return (effect, effect)
  }

  /// macOS 15 的面板底（26 起 makeBackground 换成玻璃、不用它；单测和截图自检在 26 上直接建它看回退分支）
  static func material() -> NSVisualEffectView {
    // 系统毛玻璃底：state 必须 .active，本 App 从不激活，跟随窗口状态会一直是灰的非激活外观
    let effect = PanelMaterial()
    effect.material = .popover
    effect.blendingMode = .behindWindow
    effect.state = .active
    effect.maskImage = cornerMask(radius: Style.Radius.panel)
    return effect
  }

  override var canBecomeKey: Bool { true }
  override var canBecomeMain: Bool { false }

  /// 用户在面板上按下鼠标：接下来可能拖窗口、拖边，顶边听窗口的（下次改高度时按那时的位置重新记）
  override func sendEvent(_ event: NSEvent) {
    if event.type == .leftMouseDown { anchoredTop = nil }
    super.sendEvent(event)
  }

  /// 收起后自己定的顶边作废：收着时代码怎么摆都算数，下次出现时 placeForShow 重新记
  override func orderOut(_ sender: Any?) {
    anchoredTop = nil
    super.orderOut(sender)
  }

  /// 帧变了：用户没动过、不是自己的动画，却和要的顶边 / 高度对不上 = 被别的东西改了，下一轮对回去（不在这一刻改：
  /// 可能正在排版或 SwiftUI 出内容的半路）。弹簧该停稳的那一刻也查一次（animateOwnFrame 排的）：停在半路、之后帧不再变的，
  /// 原来没人发现
  @objc private func frameDidChange() {
    if frameTarget != nil { scheduleLanding() }
    guard !repairScheduled, !hasRepaired, isDisplaced else { return }
    repairScheduled = true
    RunLoop.main.perform {
      MainActor.assumeIsolated { [weak self] in self?.repairFrame() }
    }
  }

  private var isDisplaced: Bool {
    guard isVisible, squeeze == nil, !isAnimatingFrame, !isDraggingHeight,
      let top = anchoredTop, let height = requestedHeight
    else { return false }
    return abs(frame.maxY - top) > 0.5 || abs(frame.height - height) > 0.5
  }

  private func repairFrame() {
    repairScheduled = false
    guard !hasRepaired, isDisplaced, let top = anchoredTop, let height = requestedHeight else {
      return
    }
    hasRepaired = true
    // 日志可记：窗口的帧
    Log.app.warning(
      "面板的帧被改了，对回去：顶边 \(Double(top)) 高 \(Double(height))，实际 \(String(describing: self.frame))"
    )
    setContentHeight(height)
  }

  /// macOS 27：**窗口自己排版的半路不能改它的帧**。orderFront、displayIfNeeded 都会让窗口排版，SwiftUI 在这一趟里当场
  /// 出内容，内容要的高度一变就会调 setContentHeight（⌘Y 大卡是 move）；这时改帧，排完系统又按排版前的尺寸把
  /// contentView 挪一遍（contentView 比窗口多出 / 少了一次改动量：内容上下被裁），玻璃底的约束还会把窗口改成一个
  /// 过时的高度，都要等下一次改帧才对回来（用户 2026-10-16 报启动器、翻译浮窗「高度不对」）。所以排版中的改帧记下来，
  /// 排完当场再做（还在同一次 order / 显示里，画出来之前）。2026-10-17 本机 macOS 27.0.1 实测：正常的显示周期、拖宽度
  /// 时的连锁改高、带标题栏的窗口、先改帧再 order 都没这个问题
  override func layoutIfNeeded() {
    layoutDepth += 1
    super.layoutIfNeeded()
    layoutDepth -= 1
    if layoutDepth == 0, hostLayoutDepth == 0 { changeFrameAfterLayout() }
  }

  /// 正在排版：把这次改帧记下（只留最后一次），返回 true，调用方直接返回。
  /// 另一条路是 **SwiftUI 宿主自己的 layout()**：窗口改了大小（弹簧的一拍、上一次改高度）、宿主排版时 SwiftUI 顺手出内容，
  /// 把攒着的 onChange 当场发出来（启动器打字时高度的那个），这时改帧会让宿主重入排版——SwiftUI 报「NSHostingView is
  /// being laid out reentrantly」、跳过这一趟，窗口被玻璃底的约束改成过时的高度、底边不动，顶边冲出屏幕盖住菜单栏
  /// （2026-12-11 用户录屏 + 正式版日志里这条 fault 的调用栈对上；屏外复现过，顶边往上冲了 327 pt）。它不经过窗口的
  /// layoutIfNeeded，排完没有地方接，下一轮再改：这一帧内容先换、窗口晚一帧跟上（内容贴顶，同 PanelRoot）
  private func deferredUntilLaidOut(_ change: @escaping () -> Void) -> Bool {
    guard layoutDepth > 0 || hostLayoutDepth > 0 else { return false }
    frameChangeAfterLayout = change
    // 下一轮总排一次：窗口排完当场做掉了的话，到时候什么都不剩
    if !frameChangeScheduled {
      frameChangeScheduled = true
      RunLoop.main.perform {
        MainActor.assumeIsolated { [weak self] in
          self?.frameChangeScheduled = false
          self?.changeFrameAfterLayout()
        }
      }
    }
    return true
  }

  /// 排着的改帧做掉（窗口排完当场、或下一轮；先到的那个做，后到的什么都不剩）
  private func changeFrameAfterLayout() {
    guard let change = frameChangeAfterLayout else { return }
    frameChangeAfterLayout = nil
    change()
  }

  /// 面板开着期间盯着「自家哪个窗口是 key」「别的 App 被激活」：前者改记，后者清掉（点进文本编辑再回来粘贴要粘进
  /// 文本编辑，不是在别处刚点过的便签）
  private func watchPasteTargetWindow() {
    guard !isWatchingPasteTarget else { return }
    isWatchingPasteTarget = true
    NotificationCenter.default.addObserver(
      self, selector: #selector(ownWindowBecameKey(_:)), name: NSWindow.didBecomeKeyNotification,
      object: nil)
    NSWorkspace.shared.notificationCenter.addObserver(
      self, selector: #selector(anotherAppActivated(_:)),
      name: NSWorkspace.didActivateApplicationNotification, object: nil)
  }

  /// 面板开着时自家别的窗口当上了 key（用户点回了便签）：改记它
  @objc private func ownWindowBecameKey(_ note: Notification) {
    guard isVisible, let window = note.object as? NSWindow, window !== self else { return }
    pasteTargetWindow = window
  }

  /// 别的 App 被激活（用户点了别的 App）：清掉——固定着的剪贴板面板开着、点进文本编辑再回来粘贴，要粘进文本编辑
  @objc private func anotherAppActivated(_ note: Notification) {
    let app = note.userInfo?[NSWorkspace.applicationUserInfoKey] as? NSRunningApplication
    guard app?.bundleIdentifier != Bundle.main.bundleIdentifier else { return }
    if pasteTargetWindow != nil {
      droppedPasteTarget = pasteTargetWindow
      droppedBy = app?.processIdentifier
    }
    pasteTargetWindow = nil
  }

  /// 这一次呼出结束（hide / dismiss）：慢 App 抢键盘那件事不再管，清掉的粘贴目标也作废
  private func endSession() {
    launchSteal?.end()
    launchSteal = nil
    droppedPasteTarget = nil
    droppedBy = nil
  }

  /// 面板收起：不再盯，记着的窗口也作废（下次呼出重新记）
  private func stopWatchingPasteTarget() {
    guard isWatchingPasteTarget else { return }
    isWatchingPasteTarget = false
    NotificationCenter.default.removeObserver(
      self, name: NSWindow.didBecomeKeyNotification, object: nil)
    NSWorkspace.shared.notificationCenter.removeObserver(
      self, name: NSWorkspace.didActivateApplicationNotification, object: nil)
    pasteTargetWindow = nil
  }

  /// 现在粘得进哪个文本视图（记着的窗口在屏上、第一响应者是能编辑的 NSTextView）；nil = 照旧发给前台 App
  func pasteTarget() -> NSTextView? { Paster.pasteTarget(in: pasteTargetWindow) }

  /// 屏外预排（2026-11-23 美化与提速 P7）：开机闲下来以后先把 SwiftUI 的树建好、排一遍，第一次呼出就不用当场做。
  /// **不显示**：不 orderFront、不 makeKey、不装鼠标监听，窗口还是 defer 着的（窗口服务器那边的窗口第一次 order 时才建）。
  /// 只排版、不画：屏外先画一遍（displayIfNeeded）实测不省第一次呼出的时间（窗口第一次上屏时照样重画），白花 CPU。开着时什么都不做
  func prewarm() {
    guard !isVisible else { return }
    contentView?.layoutSubtreeIfNeeded()
  }

  /// makingKey = false：只露出来、不抢键盘（复制即译），此时靠点外关闭。
  /// anchor：新出现时放在这一点（鼠标位置）的右下 12 pt（翻译浮窗、剪贴板面板、启动器「跟随鼠标」）；已经开着就不挪。
  /// atTop：新出现时放在鼠标所在屏的上方正中（翻译浮窗「屏幕上方」，同启动器的位置）；已经开着就不挪。
  /// below：新出现时挂在这个图标（屏幕坐标）下面（主界面，点菜单栏图标打开的）；已经开着就不挪。
  /// keepsPlace：原地重新露出来（划词翻译并替换期间临时 orderOut 的固定浮窗），不重新摆
  func present(
    makingKey: Bool = true, anchor: NSPoint? = nil, atTop: Bool = false, below: NSRect? = nil,
    keepsPlace: Bool = false
  ) {
    let appearing = !isVisible
    if appearing { Log.app.info("面板 \(logKind) 出现\(makingKey ? "" : "（不拿键盘）")") }
    // 淡出的替身 0.10 s 内还在：直接不透明盖住它
    let fades = appearing && CACurrentMediaTime() - lastDismiss > 0.15
    if appearing {
      // 直接 orderOut 收起的（划词时浮窗是 key）没经过 hide / dismiss：这里补记用户拖过的位置
      saveFrameIfMoved()
      self.anchor = anchor
      self.atTop = atTop
      self.below = below
      if !keepsPlace { placeForShow() }
      animationBehavior = .none
      alphaValue = fades ? 0 : 1
      // 收着时内容变了（翻译浮窗：收起时卡片标成「已中断」，再打开前换回等待）：露出来之前先排一遍，第一帧就是新的，
      // 不是收着时画的那一份（2026-12-09 用户录屏：⌥T 一出来先闪红字「已中断」）
      contentView?.layoutSubtreeIfNeeded()
    }
    // 新出现就是新的一次呼出；不拿键盘的（复制即译）没有键盘可丢
    if appearing { endSession() }
    if makingKey, let launchSteal {
      launchSteal.summoned()  // 开着时再按快捷键拿回键盘：这一下也是自己的
    } else if makingKey {
      let steal = LaunchSteal()
      steal.onReclaim = { [weak self] thief in
        guard let self, self.pasteTargetWindow == nil, self.droppedBy == thief else { return }
        self.pasteTargetWindow = self.droppedPasteTarget
      }
      launchSteal = steal
    }
    orderFrontRegardless()
    if makingKey {
      // 每次都重新记：key 不是别的自家浮层时清掉旧值，免得收起时把 key 还给早就不相干的面板
      let current = NSApp.keyWindow as? OverlayPanel
      if current !== self { previousKeyPanel = current }
      // 呼出前焦点在自家哪个窗口里（便签正文、标题框…）：粘贴时落回它，不发给前台那个 App
      if let key = NSApp.keyWindow, key !== self { pasteTargetWindow = key }
      watchPasteTargetWindow()
      makeKey()
      // 首次显示时 SwiftUI 还没建出输入框，先把布局跑完再聚焦
      contentView?.layoutSubtreeIfNeeded()
      if let field = initialFirstResponder { makeFirstResponder(field) }
    }
    if autoHide == .clickOutside || !makingKey, mouseMonitors.isEmpty { installMouseMonitors() }
    if fades {
      if bottomSpanning && !Style.reduceMotion {
        riseIn()
      } else if squeezesIn() && !Style.reduceMotion {
        squeezeIn()
      } else {
        animateIn()
      }
    }
  }

  /// 挤压入场（像 macOS 26 的 Spotlight）：窗口从窄一成、矮四分之一（顶边不动、左右居中）弹开到原尺寸，
  /// 冲过头一点再回来（island 曲线 0.42 s / bounce 0.22）。动的是窗口本身（毛玻璃、阴影由窗口服务器按真实大小画）；
  /// 窗口帧动画只支持贝塞尔，实测冲不过头（还会忽略时长），所以跟着显示器刷新逐帧按 SwiftUI 的 Spring 算帧。
  /// 逐帧改窗口尺寸本身就贵（2026-10-03 屏外实测主线程每帧中位 4–6 ms、慢的 15–30 ms，大头是窗口服务器重分配缓冲、
  /// 重算形状和阴影，SwiftUI 重排只占 1–2 ms），所以最高 60 Hz：120 Hz 屏上每帧只有 8.3 ms，跟不上就掉帧。
  /// ponytail: 要更顺得把窗口定在终点、只动图层，可阴影是窗口服务器按窗口内容算的、跟不上图层动画，没有公开接口
  private func squeezeIn() {
    NSAnimationContext.runAnimationGroup { context in
      context.duration = Style.fadeIn
      context.timingFunction = CAMediaTimingFunction(name: .easeOut)
      animator().alphaValue = 1
    }
    let end = frame
    let size = NSSize(width: end.width * 0.9, height: end.height * 0.75)
    let start = NSRect(
      x: end.midX - size.width / 2, y: end.maxY - size.height, width: size.width,
      height: size.height)
    step(from: start, to: end, spring: Spring(duration: 0.42, bounce: 0.22))
  }

  /// 卡片样式（issue #88）从屏幕底边升起：窗口从几乎整块落在可见区底边下面（程序坞后面）的地方弹到原位，glide 弹簧，
  /// 同时淡入。走挤压入场那一套逐帧挪窗口，只改位置、不改大小（窗口服务器不用重分配缓冲）。起点要留一截在屏内：
  /// 程序坞在左右、副屏没有程序坞时可见区的底就是屏幕底边，整块在屏外的话视图不在任何显示器上，displayLink 不触发
  /// （Apple 文档），窗口就停在屏外、看不见却当着 key（评审抓的）
  private func riseIn() {
    NSAnimationContext.runAnimationGroup { context in
      context.duration = Style.fadeIn
      context.timingFunction = CAMediaTimingFunction(name: .easeOut)
      animator().alphaValue = 1
    }
    let end = frame
    let (duration, bounce) = Style.Motion.glide.parameters ?? (0, 0)
    step(
      from: end.offsetBy(dx: 0, dy: -end.height), to: end,
      spring: Spring(duration: duration, bounce: bounce))
  }

  /// 从 start 逐帧弹到 end（挤压入场、升起）：跟着显示器刷新按弹簧算帧
  private func step(from start: NSRect, to end: NSRect, spring: Spring) {
    squeeze = (start, end, CACurrentMediaTime(), spring)
    setFrame(start, display: false)
    guard let link = contentView?.displayLink(target: self, selector: #selector(stepSqueeze))
    else { return endSqueeze() }
    link.preferredFrameRateRange = CAFrameRateRange(minimum: 30, maximum: 60, preferred: 60)
    link.add(to: .main, forMode: .common)
    squeezeLink = link
  }

  @objc private func stepSqueeze(_ link: CADisplayLink) {
    guard let squeeze else { return endSqueeze() }
    let spring = squeeze.spring
    let time = CACurrentMediaTime() - squeeze.began
    guard time < spring.settlingDuration(target: 1.0, epsilon: 0.002) else { return endSqueeze() }
    let progress = spring.value(target: 1.0, time: time)
    let (a, b) = (squeeze.start, squeeze.end)
    setFrame(
      NSRect(
        x: a.minX + (b.minX - a.minX) * progress, y: a.minY + (b.minY - a.minY) * progress,
        width: a.width + (b.width - a.width) * progress,
        height: a.height + (b.height - a.height) * progress), display: true)
  }

  /// 停下挤压，落到终点（收起、放完、中途被打断都走这里）
  private func endSqueeze() {
    squeezeLink?.invalidate()
    squeezeLink = nil
    guard let end = squeeze?.end else { return }
    squeeze = nil
    setFrame(end, display: true)
    invalidateShadow()
  }

  /// 入场：窗口原地淡入（fadeIn），内容不动。原来内容还从上方 6 pt 带回弹落下，2026-12-21 用户嫌剪贴板、启动器
  /// 出来时「从上往下……很奇怪」，所有面板都去掉了（当天先只去了菜单栏收纳那一块）
  private func animateIn() {
    NSAnimationContext.runAnimationGroup { context in
      context.duration = Style.fadeIn
      context.timingFunction = CAMediaTimingFunction(name: .easeOut)
      animator().alphaValue = 1
    }
  }

  /// 立刻收起（粘贴前、打开设置、程序切换）：没有退场动画，⌘V 发出时面板已经不在
  func hide() {
    endSqueeze()
    guard isVisible else { return }
    closedByKeyboard = false
    Log.app.info("面板 \(logKind) 收起")
    Island.cancelSettled()
    saveFrameIfMoved()
    showGeneration += 1
    animationBehavior = .none
    orderOut(nil)
    alphaValue = 1
    removeMouseMonitors()
    stopWatchingPasteTarget()
    endSession()
    onHide?()
  }

  /// 固定着的不动，没固定的立刻收起（截图翻译 / 识字 / 长截图前让开）。固定只看构造时给的 isPinned
  func hideUnlessPinned() {
    if !isPinned() { hide() }
  }

  /// 用户关掉（Esc、⌘W、点外面、再按热键、失焦）：淡出（替身在原位淡，减弱动态效果时没有）。窗口立刻移走，
  /// 键盘马上回到原 App——呼出前焦点在自家便签里（同粘贴落到哪，pasteTarget）、又是用键盘关的，就回到那条便签：
  /// 那叠里打开的、浮动的便签是不激活本 App 的面板，系统不一定把 key 还给它们，原来要再点一下才能接着打字。
  /// byKeyboard = false：点别处、失焦关掉的（用户正要去别处，不抢）
  func dismiss(byKeyboard: Bool = true) {
    endSqueeze()
    guard isVisible else { return }
    closedByKeyboard = byKeyboard
    Log.app.info("面板 \(logKind) 关掉\(byKeyboard ? "" : "（点了别处 / 失焦）")")
    let returnTo = byKeyboard ? pasteTarget()?.window : nil
    Island.cancelSettled()  // 键盘换选中时排着要念的那一行不念了（A1）
    saveFrameIfMoved()
    showGeneration += 1
    lastDismiss = CACurrentMediaTime()
    if !Style.reduceMotion { fadeOutStandIn(sinks: bottomSpanning) }
    animationBehavior = .none
    orderOut(nil)
    alphaValue = 1
    removeMouseMonitors()
    stopWatchingPasteTarget()
    endSession()
    onHide?()
    // onHide 可能已经把 key 还给了别的浮层（翻译浮窗 → 剪贴板面板：记着的就是它），系统也可能已经还了，不重复
    if let returnTo, NSApp.keyWindow !== returnTo { returnTo.makeKey() }
  }

  /// 退场淡出的替身：一块同样材质、同样位置的窗口，里面是这一刻内容的图，盖在面板上面按 fadeOut 淡掉；面板自己同时
  /// 立刻收走（onHide 把内容复位、键盘还给原 App 都不等它）。
  /// 不用系统的窗口淡出（orderOut 前临时设 animationBehavior = .utilityWindow，2026-10-03 之前的做法）：系统淡的是
  /// 窗口自己那层画面，不带毛玻璃对背后的压暗，淡出第一帧整块面板变成浅灰——屏上逐帧实测，深色背景上面板亮度
  /// 42 → 87，再用约 130 ms 淡掉，看着就是关闭时泛白闪一下（用户 2026-10-03 报，三块面板都是）。
  /// 替身的毛玻璃是活的，窗口透明度动画不丢压暗（实测亮度单调降到背景）
  /// sinks：卡片样式（issue #88）关掉时替身同时往下沉（沉下去约四成高，时长是淡出的两倍）
  private func fadeOutStandIn(sinks: Bool = false) {
    let images = Self.snapshots(of: host)
    guard !images.isEmpty else { return }
    let standIn = PanelStandIn(
      frame: frame, level: level, behavior: collectionBehavior, hasShadow: true)
    standIn.appearance = appearance
    standIn.alphaValue = alphaValue  // 淡入到一半就被关掉的，从当前的透明度接着淡
    let (root, background) = Self.makeBackground()
    standIn.contentView = root
    root.layoutSubtreeIfNeeded()
    let content = NSView(frame: background.bounds)
    content.autoresizingMask = [.width, .height]
    content.wantsLayer = true
    for (image, filter) in images {
      let layer = CALayer()
      layer.frame = content.bounds
      layer.contents = image
      layer.compositingFilter = filter
      content.layer?.addSublayer(layer)
    }
    background.addSubview(content)
    standIn.order(.above, relativeTo: windowNumber)
    NSAnimationContext.runAnimationGroup { context in
      context.duration = sinks ? Style.fadeOut * 2 : Style.fadeOut
      context.timingFunction = CAMediaTimingFunction(name: .easeIn)
      standIn.animator().alphaValue = 0
      if sinks {
        standIn.animator().setFrameOrigin(
          NSPoint(x: standIn.frame.minX, y: standIn.frame.minY - standIn.frame.height * 0.4))
      }
    } completionHandler: {
      MainActor.assumeIsolated { standIn.orderOut(nil) }
    }
  }

  /// 把内容画成图给替身用：普通内容一张；挂着合成滤镜的图层按滤镜各一张、带上那个滤镜。
  /// 毛玻璃上「鲜亮」的次要文字、图标、分隔线，SwiftUI 是给图层挂合成滤镜（深色外观 plusL、浅色 plusD）实时和底下的
  /// 材质混出来的；直接画成一张图会丢掉这层混合（深色面板在浅色背景上，副标题、键帽几乎看不见，替身一出来内容就闪一下），
  /// 所以这些图层单独画、在替身里挂回同一个滤镜——屏上实测替身和真面板逐像素一样（深 / 浅外观 × 深 / 浅背景）。
  /// 画的时候临时把另一半图层藏起来，画完原样放回（不提交，屏上看不出）。启动器一次约 18 ms
  static func snapshots(of view: NSView) -> [(image: CGImage, filter: Any?)] {
    guard let root = view.layer else { return [] }
    var vibrant: [CALayer] = []
    // 不带滤镜、子树里也没有带滤镜的图层：画带滤镜的那张时藏起来（它们的上级只是容器，留着才有位置和裁剪）
    var plain: [CALayer] = []
    @discardableResult func sort(_ layer: CALayer) -> Bool {
      if layer.compositingFilter != nil {
        vibrant.append(layer)
        return true
      }
      let children = layer.sublayers ?? []
      let mixed = children.map { sort($0) }
      guard mixed.contains(true) else { return false }
      for (child, has) in zip(children, mixed) where !has { plain.append(child) }
      return true
    }
    sort(root)
    func render(hiding layers: [CALayer]) -> CGImage? {
      let shown = layers.filter { !$0.isHidden }
      CATransaction.begin()
      CATransaction.setDisableActions(true)
      for layer in shown { layer.isHidden = true }
      defer {
        for layer in shown { layer.isHidden = false }
        CATransaction.commit()
      }
      guard let bitmap = view.bitmapImageRepForCachingDisplay(in: view.bounds) else { return nil }
      view.cacheDisplay(in: view.bounds, to: bitmap)
      return bitmap.cgImage
    }
    var images: [(image: CGImage, filter: Any?)] = []
    if let image = render(hiding: vibrant) { images.append((image, nil)) }
    var done: Set<String> = []
    for layer in vibrant {
      let name = String(describing: layer.compositingFilter)
      guard done.insert(name).inserted else { continue }
      let others = vibrant.filter { String(describing: $0.compositingFilter) != name }
      if let image = render(hiding: plain + others) {
        images.append((image, layer.compositingFilter))
      }
    }
    return images
  }

  /// 面板里的一块（SwiftUI 坐标，原点左上）换成屏幕坐标：⌘Y 大卡从选中行长出来、缩回去用（剪贴板透镜、启动器选中行）
  func screenRect(of rect: CGRect) -> NSRect {
    NSRect(
      x: frame.minX + rect.minX, y: frame.maxY - rect.maxY, width: rect.width, height: rect.height)
  }

  /// ⌘Y 大卡最大能多大：所在屏可见区的 90%；卡片样式（贴着屏幕底）是它上面那块，不盖住卡
  var cardLimit: NSSize {
    let visible = (screen ?? NSScreen.main)?.visibleFrame ?? .zero
    let height =
      bottomSpanning ? max(visible.maxY - frame.maxY - 24, 160) : visible.height * 0.9
    return NSSize(width: visible.width * 0.9, height: height)
  }

  /// 以这块面板为中心摆 size 大的卡片（⌘Y 大卡）：最大到 cardLimit，再整个挪进可见区
  func centeredFrame(_ size: NSSize) -> NSRect {
    let visible = (screen ?? NSScreen.main)?.visibleFrame ?? .zero
    let width = min(size.width, cardLimit.width)
    let height = min(size.height, cardLimit.height)
    // 卡片样式：摆在它上面那块的正中
    let midY = bottomSpanning ? (frame.maxY + visible.maxY) / 2 : frame.midY
    return NSRect(
      x: min(max(frame.midX - width / 2, visible.minX), visible.maxX - width),
      y: min(max(midY - height / 2, visible.minY), visible.maxY - height), width: width,
      height: height)
  }

  /// ⌘Y 放大预览：从 source（屏幕坐标，检查器卡片）长到 target。不抢键盘、点外关闭；已经开着就直接挪到 target。
  /// 窗口本身在长（毛玻璃由窗口服务器按真实大小画），不缩放内容图层；减弱动态效果时在 target 淡入
  func zoom(from source: NSRect, to target: NSRect) {
    showGeneration += 1
    anchoredTop = nil  // 位置由这里定，不是被别人改了
    let grows = (!isVisible || alphaValue < 1) && !Style.reduceMotion
    animationBehavior = .none
    if !isVisible {
      move(to: grows ? source : target, animated: false)
      alphaValue = 0
    }
    orderFrontRegardless()
    if mouseMonitors.isEmpty { installMouseMonitors() }
    NSAnimationContext.runAnimationGroup { context in
      context.duration = Style.fadeIn
      context.timingFunction = CAMediaTimingFunction(name: .easeOut)
      animator().alphaValue = 1
    }
    // 长出来：岛长开那条弹簧（2026-12-09 设置焕新 B4 起窗口帧也走真弹簧，原来是 0.36 s 贝塞尔近似）
    animateOwnFrame(target, with: grows ? Style.Curve.islandGrow : nil)
  }

  /// 缩回 source 并淡出（⌘Y / Esc 关掉放大预览）；减弱动态效果时原地淡出，没有 source（剪贴板面板已经不在）时系统淡出。
  /// onHide 在动画放完、窗口收走后才调（调用方先把 key 还回去）
  func unzoom(to source: NSRect?) {
    guard isVisible else { return }
    // 减弱动态效果：原地淡出（只改透明度）
    guard let source = Style.reduceMotion ? frame : source else { return dismiss() }
    showGeneration += 1
    let generation = showGeneration
    removeMouseMonitors()
    NSAnimationContext.runAnimationGroup { context in
      context.duration = Style.reduceMotion ? Style.Beat.reduced : Style.Beat.unzoom
      context.timingFunction = CAMediaTimingFunction(name: .easeInEaseOut)
      animator().setFrame(source, display: true)
      animator().alphaValue = 0
    } completionHandler: {
      MainActor.assumeIsolated {
        guard self.showGeneration == generation else { return }
        self.orderOut(nil)
        self.alphaValue = 1
        self.onHide?()
      }
    }
  }

  /// 换位置和大小（放大预览换了条目）；animated 走 settle，连按方向键时调用方传 false。
  /// 不动画也走零时长的 animator，理由同 setContentHeight
  func move(to target: NSRect, animated: Bool) {
    if deferredUntilLaidOut({ [weak self] in self?.move(to: target, animated: animated) }) {
      return
    }
    // 弹簧还在走时眼下的帧是半路上的：和 target 一样也照改（同 setContentHeight；连按方向键在两条之间来回）
    guard isAnimatingFrame || target != frame else { return }
    anchoredTop = nil  // 位置由这里定，不是被别人改了
    let animates = animated && isVisible && !Style.reduceMotion
    animateOwnFrame(target, with: animates ? Style.Motion.settle.curve : nil)
  }

  /// 面板自己改帧都走这里：起弹簧时记下最晚什么时候停稳（frameAnimationEnd），到时候查一次帧对不对；零时长的当场到位、
  /// 顶掉在走的那条，清零
  private func animateOwnFrame(_ target: NSRect, with curve: Animation?) {
    Self.cancelPreviousPerformRequests(
      withTarget: self, selector: #selector(frameDidChange), object: nil)
    frameAnimationEnd = 0
    frameTarget = nil
    if curve != nil {
      frameAnimationEnd = CACurrentMediaTime() + Self.frameSettleTime
      frameTarget = target
      perform(#selector(frameDidChange), with: nil, afterDelay: Self.frameSettleTime)
      scheduleLanding()  // 整段不到 1 pt 的弹簧一拍都不出，也要落
    }
    animateFrame(target, with: curve) { self.invalidateShadow() }
  }

  /// 弹簧最后不到 1 pt 那截：窗口的边按整点往外取，往矮里收时停在多 1 pt 的地方，要等弹簧完全停稳（0.14 s 的约 0.5 s）
  /// 才补上——收完停一下、又往上缩一点（2026-12-11 用户录屏，启动器删光字；屏外实测 142 → 56：174 ms 到 57，491 ms 才到 56）。
  /// 帧停住 50 ms、离终点每条边都不到 1 pt，就当场落（零时长的顶掉弹簧）；往高里长取整正好先到，不受影响
  private func scheduleLanding() {
    Self.cancelPreviousPerformRequests(
      withTarget: self, selector: #selector(landFrame), object: nil)
    perform(#selector(landFrame), with: nil, afterDelay: 0.05)
  }

  @objc private func landFrame() {
    guard isAnimatingFrame, let target = frameTarget else { return }
    let gap = max(
      abs(frame.minX - target.minX), abs(frame.maxX - target.maxX), abs(frame.minY - target.minY),
      abs(frame.maxY - target.maxY))
    guard gap > 0, gap <= 1 else { return }
    animateOwnFrame(target, with: nil)
  }

  /// anchor、atTop 同 present（剪贴板面板、启动器的「面板位置」，placement 算）
  func toggle(anchor: NSPoint? = nil, atTop: Bool = false) {
    if isVisible && isKeyWindow { dismiss() } else { present(anchor: anchor, atTop: atTop) }
  }

  /// 「面板位置」怎么摆这一次（剪贴板面板、启动器，纯函数配单测）：top 屏幕上方 / mouse 光标右下 / last 上次拖到的地方，
  /// 没拖过的「上次位置」和认不出的值都按屏幕上方
  static func placement(_ position: String?, hasUserFrame: Bool, mouse: NSPoint) -> (
    anchor: NSPoint?, atTop: Bool
  ) {
    switch position {
    case "mouse": (mouse, false)
    case "last": (nil, !hasUserFrame)
    default: (nil, true)
    }
  }

  override func performKeyEquivalent(with event: NSEvent) -> Bool {
    if keyEquivalentHandler?(event) == true || super.performKeyEquivalent(with: event) {
      return true
    }
    // ⌘Z / ⇧⌘Z：焦点在输入框里时撤销 / 重做它里面打的字（原来没有任何地方接重做）
    if let done = Self.undoRedo(event, in: self) { return done }
    // 不看 Caps Lock（deviceIndependentFlagsMask 含 .capsLock，大写锁定开着 ⌘W 会失灵）
    guard event.modifierFlags.intersection([.command, .control, .option, .shift]) == .command else {
      return false
    }
    // ⌘W 关闭（各浮层都认，固定着也关：固定只管点别处不收起）。本 App 不激活，主菜单的「关闭」收不到。
    // 字母、标点按打出来的字认（E2：法语键盘上印着 W 的键在美式的 Z 位置），同下面的编辑键
    if event.typedKeyCode == kVK_ANSI_W {
      dismiss()
      return true
    }
    // 浮层不激活本 App，主菜单的 ⌘C / ⌘V 等不一定收得到：直接发给当前输入框
    guard let action = Self.editActions[event.typedKeyCode] else { return false }
    return Self.sendEditAction(action, from: self)
  }

  /// 截图里输入文字时也用它（同样不激活本 App）。键是 NSEvent.typedKeyCode（按打出来的字认，E2）
  static let editActions: [Int: Selector] = [
    kVK_ANSI_X: #selector(NSText.cut(_:)), kVK_ANSI_C: #selector(NSText.copy(_:)),
    kVK_ANSI_V: #selector(NSText.paste(_:)), kVK_ANSI_A: #selector(NSText.selectAll(_:)),
    kVK_ANSI_Z: Selector(("undo:")),
  ]

  /// ⌘Z 撤销 / ⇧⌘Z 重做**焦点所在的输入框**里打的字（NSWindow.undoFocusedText：直接动它登记撤销的那个栈，
  /// 不发 undo: / redo: 动作）。不是这两个键、焦点不在输入框里给 nil（调用方照原来的路走）；没有可撤销 / 重做的给
  /// false（不算处理了，系统响一声）。浮层（OverlayPanel）和便签那叠的面板（NoteDeckPanel）共用
  static func undoRedo(_ event: NSEvent, in window: NSWindow) -> Bool? {
    let flags = event.modifierFlags.intersection([.command, .control, .option, .shift])
    guard flags == .command || flags == [.command, .shift],
      event.typedKeyCode == kVK_ANSI_Z, window.firstResponder is NSTextView
    else { return nil }
    return window.undoFocusedText(redo: flags != .command)
  }

  /// 把编辑动作发给当前输入框；拷贝 / 剪切改了剪贴板就记下这次是在自家浮层里复制的（Paster.panelCopyChangeCount）。
  /// ponytail: 右键菜单里的「拷贝」不经这里，照外部复制算；真碰上再给浮层里的文本视图接 copy:
  static func sendEditAction(_ action: Selector, from sender: Any?) -> Bool {
    let before = NSPasteboard.general.changeCount
    let handled = NSApp.sendAction(action, to: nil, from: sender)
    let after = NSPasteboard.general.changeCount
    if after != before { Paster.panelCopyChangeCount = after }
    return handled
  }

  /// Esc（面板里有展开的层时各自先逐级退，退到头才转到这里）：固定着也关
  override func cancelOperation(_ sender: Any?) {
    dismiss()
  }

  override func resignKey() {
    super.resignKey()
    guard isVisible else { return }
    // key 让给自己的 sheet（确认框等）、让给截图遮罩时不算失焦
    let loseFocus = { [weak self] in
      guard let self, self.autoHide == .resignKey, self.isVisible, !self.isKeyWindow,
        self.attachedSheet == nil, !self.isPinned(), !Self.isSelectingRegion(in: NSApp.windows)
      else { return }
      self.dismiss(byKeyboard: false)
    }
    // 拿键盘呼出的：先看是不是呼出前点开的慢 App 启动完抢走的（是就拿回来，不算失焦；50 ms 后才知道）
    if let launchSteal { launchSteal.keyLost(by: self, otherwise: loseFocus) } else { loseFocus() }
  }

  /// 截图框选中（有看得见的遮罩）：遮罩当 key、点遮罩都不算失焦 / 点外。用户 2026-09-26：截图时本 App 开着的窗口
  /// 留在冻结帧里、能悬停和单击选中，截完还开着（mac-overlay-panel §2）
  static func isSelectingRegion(in windows: [NSWindow]) -> Bool {
    windows.contains { $0 is SelectionOverlay && $0.isVisible }
  }

  /// global 监听收到的这一下点在输入法的窗口上：系统的「表情与符号」、候选窗、长按出来的重音字母都是别的进程的窗口，
  /// 点它们是在给输入框挑字，不算点别处（便签那叠、各浮层的点外共用）
  static func isInputMethodClick() -> Bool {
    let owner = ScreenCapture.ownerPID(at: NSEvent.mouseLocation)
    return isInputMethod(owner.flatMap { NSRunningApplication(processIdentifier: $0)?.bundleURL })
  }

  /// 这个 App 是不是输入法（纯函数，单测）：系统的（「表情与符号」是 /System/Library/Input Methods/CharacterPalette.app）
  /// 和第三方的（/Library/Input Methods、~/Library/Input Methods）都装在叫「Input Methods」的目录里
  static func isInputMethod(_ bundle: URL?) -> Bool {
    bundle?.deletingLastPathComponent().lastPathComponent == "Input Methods"
  }

  /// 菜单栏收纳在横条、网格、搜索间切换时宽高一起变，继续挂在原来的图标 / 指针 / 屏幕上方。
  func fitMenuBarPanel(_ size: NSSize) {
    if deferredUntilLaidOut({ [weak self] in self?.fitMenuBarPanel(size) }) { return }
    guard size != frame.size else { return }
    stopFrameAnimation()
    var target = NSRect(origin: frame.origin, size: size)
    if isVisible, let visible = screen?.visibleFrame {
      if let below {
        target = Self.frame(below: below, size: size, in: visible)
      } else if let anchor {
        target = Self.frame(near: anchor, size: size, in: visible)
      } else {
        target = Self.frame(atTopOf: visible, size: size)
      }
      anchoredTop = target.maxY
      placed = (NSPoint(x: target.minX, y: target.maxY), target.width)
    }
    requestedHeight = size.height
    hasRepaired = false
    animateOwnFrame(target, with: nil)
  }

  /// 改高度时顶边不动，只往下伸缩（启动器随结果条数、翻译浮窗随内容变化）；往下出了屏幕可见区就整体往上挪。
  /// animated：变高 0.18 s、变矮 0.14 s（首次显示、拖边改宽和减弱动态效果时不动画）。
  /// 不动画时也走零时长的 animator：直接 setFrame 盖不掉正在跑的帧动画，动画结束会把旧目标写回来
  func setContentHeight(_ height: CGFloat, animated: Bool = false) {
    if deferredUntilLaidOut({ [weak self] in self?.setContentHeight(height, animated: animated) }) {
      return
    }
    // 窗口的帧只落在整点上（往外取）：先取整再记，不然 837.25 永远对不上窗口的 838，被当成「被别人改了」、把只有一次的
    // 对回去用掉（见 repairFrame）。减去的那一点是浮点误差，不为它多出 1 pt
    let height = (height - 0.001).rounded(.up)
    if requestedHeight != height { hasRepaired = false }
    requestedHeight = height
    guard !isDraggingHeight else { return }
    // 挤压入场还在弹：改它的终点（顶边不动），别另起一段帧动画和它抢
    if var running = squeeze {
      if !bottomSpanning { running.end.origin.y = running.end.maxY - height }
      // 卡片样式升起的半路开对话框（设置 › 片段「新建片段…」）：顶边跟着变，记下来，升完别当成被别人改了
      if bottomSpanning, isVisible { anchoredTop = running.end.minY + height }
      running.end.size.height = height
      squeeze = running
      return
    }
    let top = isVisible ? anchoredTop ?? frame.maxY : frame.maxY
    // 弹簧还在走（isAnimatingFrame）：眼下的帧是半路上的，和这次要的一样也照改。刚往高里起步、第一拍还没到（帧还是原来的高）
    // 时又要回原来的高度，按眼下的帧比就跳过了，弹簧接着走完、停在高的那头：只剩搜索框、下面一大块空白，内容要的高度
    // 不再变、也没人对回来（2026-12-11 用户录屏：启动器打 z 马上删掉）
    guard isAnimatingFrame || abs(frame.height - height) > 0.5 || abs(frame.maxY - top) > 0.5
    else { return }
    var target = frame
    target.origin.y = top - height
    target.size.height = height
    if bottomSpanning {
      // 卡片样式：底边不动、往上长（#88 K2）；按所在屏重摆一遍，被别的东西挪过也对得回去
      target.origin.y = frame.minY
      if let visible = screen?.visibleFrame {
        target = Self.frame(spanningBottomOf: visible, height: height)
      }
    } else if let visible = screen?.visibleFrame, target.minY < visible.minY {
      target.origin.y = min(visible.minY, visible.maxY - height)
    }
    // 程序挪的（变高出了屏幕往上挪）不算用户拖过：摆好的位置跟着改
    if let placed, placed.topLeft == NSPoint(x: frame.minX, y: top) {
      self.placed = (NSPoint(x: target.minX, y: target.maxY), placed.width)
    }
    if isVisible { anchoredTop = target.maxY }
    let animates =
      animated && isVisible && alphaValue == 1 && !isUserResizing && !Style.reduceMotion
    // 连着打字时条数一直在变：弹簧中途换目标接着速度，不会每次顿一下（设置焕新 B4）
    let curve = height > frame.height ? Style.Curve.panelTaller : Style.Curve.panelShorter
    // 弹簧在走的这期间帧在变，不算被别人改了（启动器顶到屏幕最上面）
    animateOwnFrame(target, with: animates ? curve : nil)
  }

  private func placeForShow() {
    // 收起时还没走完的弹簧（setContentHeight / move 的 animateFrame，尾巴约 1 秒）会接着往窗口上写帧：1 秒内换个地方
    // 再呼出，会被它拖回旧位置、旧高度（2026-12-09 合包后实测，「跟随鼠标」、主界面）
    stopFrameAnimation()
    // 记着的宽度（W1）先摆上：下面几种摆法都按当前的宽度算
    if let widthKey, case let width = UserDefaults.standard.double(forKey: widthKey), width > 0 {
      let minWidth = max(minSize.width, contentMinSize.width)
      let clamped = min(max(CGFloat(width), minWidth), maxSize.width)
      if abs(clamped - frame.width) > 0.5 {
        setFrame(
          NSRect(x: frame.minX, y: frame.minY, width: clamped, height: frame.height), display: false
        )
      }
      if let user = userFrame { userFrame = (topLeft: user.topLeft, width: clamped) }
    }
    // 挂在图标下面时用图标所在的那块屏（键盘、旁白点开的，鼠标不一定在那儿）
    let point = below.map { NSPoint(x: $0.midX, y: $0.midY) } ?? NSEvent.mouseLocation
    let screen = NSScreen.containing(point) ?? NSScreen.main
    guard let visible = screen?.visibleFrame else { return }
    defer {
      placed = (NSPoint(x: frame.minX, y: frame.maxY), frame.width)
      anchoredTop = frame.maxY
      hasRepaired = false
    }
    if let below {
      return setFrameOrigin(Self.frame(below: below, size: frame.size, in: visible).origin)
    }
    if bottomSpanning {
      return setFrame(Self.frame(spanningBottomOf: visible, height: frame.height), display: false)
    }
    // 这一次指定的（锚点、屏幕上方）在前，记着的位置（frameName）其次，topAnchored 最后：剪贴板面板、启动器
    // 「面板位置」选上次位置时既 topAnchored 又有 frameName，要回到拖到的地方
    if let anchor {
      return setFrameOrigin(Self.frame(near: anchor, size: frame.size, in: visible).origin)
    }
    if atTop {
      return setFrameOrigin(Self.frame(atTopOf: visible, size: frame.size).origin)
    }
    if frameName != nil {
      return setFrame(
        Self.lastFrame(
          user: userFrame, size: frame.size, screens: NSScreen.screens.map(\.visibleFrame),
          in: visible), display: false)
    }
    if topAnchored {
      return setFrameOrigin(Self.frame(atTopOf: visible, size: frame.size).origin)
    }
    setFrameOrigin(NSPoint(x: visible.midX - frame.width / 2, y: visible.midY - frame.height / 2))
  }

  /// 顶掉还在走的帧动画（零时长的 animator）。改高度的弹簧落到内容
  /// 要的高度（顶边不动），不停在半路：内容要的高度没再变，onChange 不会再来，「被别人改了就对回去」也只认露着的时候，
  /// 停在半路就一直错下去——启动器停一下删光字、面板往回缩的时候收起又马上呼出，只剩搜索框、下面却多出一大块空白；
  /// 打第一个字长到一半时收起再呼出，结果被截掉下半截（2026-12-10 用户报）。别的（move / zoom）停在原地，摆的人会重摆
  func stopFrameAnimation() {
    var settled = frame
    if isAnimatingFrame, let requestedHeight {
      // 卡片样式（bottomSpanning）底边不动
      if !bottomSpanning { settled.origin.y = settled.maxY - requestedHeight }
      settled.size.height = requestedHeight
    }
    animateOwnFrame(settled, with: nil)
  }

  /// 用户拖过这块浮层（有记下的位置）：翻译浮窗「屏幕上方」时，输入翻译没拖过就放到上方、拖过就回到拖到的地方
  var hasUserFrame: Bool { userFrame != nil }

  /// 收起时：用户拖过、拖宽过（和这次摆好的左上角 / 宽度不同）才记下来。比左上角：高度随内容变、顶边不动。
  /// 只拖宽没挪（右边的拖边）时位置沿用 userFrame，没有才用当前位置
  private func saveFrameIfMoved() {
    let topLeft = NSPoint(x: frame.minX, y: frame.maxY)
    guard let frameName, let placed, placed.topLeft != topLeft || placed.width != frame.width
    else { return }
    let moved = placed.topLeft != topLeft
    userFrame = (moved ? topLeft : userFrame?.topLeft ?? topLeft, frame.width)
    self.placed = (topLeft, frame.width)
    // ponytail: saveFrame 只能存当前帧，只拖宽而 userFrame 在别处时磁盘上不更新（宽度这次运行内有效）；要存再自己写偏好
    if userFrame?.topLeft == topLeft { saveFrame(usingName: frameName) }
  }

  /// 不带锚点出现的位置（纯函数配单测，体检 A13）：用户拖到的左上角和宽度，高度沿用当前内容高；所在屏不是鼠标所在屏时
  /// 换算到鼠标所在屏同一相对位置。没拖过、或哪块屏都不在（拔了外接屏）就居中到鼠标所在屏
  static func lastFrame(
    user: (topLeft: NSPoint, width: CGFloat)?, size: NSSize, screens: [NSRect], in visible: NSRect
  ) -> NSRect {
    let width = user?.width ?? size.width
    let centered = NSRect(
      x: visible.midX - width / 2, y: visible.midY - size.height / 2, width: width,
      height: size.height)
    guard let user else { return centered }
    let frame = NSRect(
      x: user.topLeft.x, y: user.topLeft.y - size.height, width: width, height: size.height)
    guard let home = screens.max(by: { overlap($0, frame) < overlap($1, frame) }),
      overlap(home, frame) > 0
    else { return centered }
    return relocated(frame, from: home, to: visible)
  }

  private static func overlap(_ a: NSRect, _ b: NSRect) -> CGFloat {
    let common = a.intersection(b)
    return common.isNull ? 0 : common.width * common.height
  }

  /// 跟随鼠标（体检 A13，纯函数配单测）：左上角放在光标右下 12 pt；右边放不下翻到光标左边、下边放不下翻到光标上面，
  /// 最后夹进屏幕可见区（四周内缩 8；比可见区还大时左上角露在里面）
  static func frame(near mouse: NSPoint, size: NSSize, in visible: NSRect) -> NSRect {
    let gap: CGFloat = 12
    let area = visible.insetBy(dx: 8, dy: 8)
    var x = mouse.x + gap
    if x + size.width > area.maxX { x = mouse.x - gap - size.width }
    var top = mouse.y - gap
    if top - size.height < area.minY { top = mouse.y + gap + size.height }
    x = max(min(x, area.maxX - size.width), area.minX)
    top = min(max(top, area.minY + size.height), area.maxY)
    return NSRect(x: x, y: top - size.height, width: size.width, height: size.height)
  }

  /// 屏幕上方（启动器、剪贴板面板、主界面、翻译浮窗「屏幕上方」，纯函数配单测）：横向居中、顶边在可见区 20% 处；
  /// 高的面板（主界面 606）在矮的可见区里底边会掉出去，那就整体往上挪到底边贴着可见区底，但顶边不超过可见区顶
  /// （比可见区还高时顶边贴顶、露出上面那部分；第四轮体检 E14）
  static func frame(atTopOf visible: NSRect, size: NSSize) -> NSRect {
    let top = visible.maxY - visible.height * 0.2
    var bottom = top - size.height
    if bottom < visible.minY { bottom = min(visible.minY, visible.maxY - size.height) }
    return NSRect(
      x: visible.midX - size.width / 2, y: bottom, width: size.width, height: size.height)
  }

  /// 屏幕底部横跨（剪贴板的卡片样式，issue #88，纯函数配单测）：左右下各留 8 pt、宽是可见区宽减 16（在程序坞上面：
  /// 可见区本来就不含程序坞）；比可见区还高时夹到可见区里
  static func frame(spanningBottomOf visible: NSRect, height: CGFloat) -> NSRect {
    let inset: CGFloat = 8
    let height = min(height, visible.height - inset * 2)
    return NSRect(
      x: visible.minX + inset, y: visible.minY + inset, width: visible.width - inset * 2,
      height: height)
  }

  /// 挂在菜单栏图标下面（主界面，纯函数配单测）：右边对着图标的右边，顶边在图标（菜单栏）下面 6 pt；
  /// 左右夹进可见区（内缩 8）
  static func frame(below icon: NSRect, size: NSSize, in visible: NSRect) -> NSRect {
    let area = visible.insetBy(dx: 8, dy: 0)
    let x = max(min(icon.maxX - size.width, area.maxX - size.width), area.minX)
    let top = min(icon.minY, visible.maxY) - 6
    return NSRect(x: x, y: top - size.height, width: size.width, height: size.height)
  }

  /// 上次的位置换算到另一块屏（纯函数配单测）：左上角在可见区里的相对位置不变，再夹进新屏的可见区
  static func relocated(_ frame: NSRect, from old: NSRect, to new: NSRect) -> NSRect {
    guard old != new, old.width > 0, old.height > 0 else { return frame }
    let rx = (frame.minX - old.minX) / old.width
    let ry = (old.maxY - frame.maxY) / old.height
    var x = new.minX + rx * new.width
    var top = new.maxY - ry * new.height
    x = max(min(x, new.maxX - frame.width), new.minX)
    top = min(max(top, new.minY + frame.height), new.maxY)
    return NSRect(x: x, y: top - frame.height, width: frame.width, height: frame.height)
  }

  /// 点外即关：global 监听管别的 App，local 监听管自家窗口。点中任一自家浮层、截图框选中点遮罩都不关
  /// （兄弟窗口豁免），点击时实时判断；显示时装、隐藏时卸，成对出现
  private func installMouseMonitors() {
    let mask: NSEvent.EventTypeMask = [.leftMouseDown, .rightMouseDown, .otherMouseDown]
    let global = NSEvent.addGlobalMonitorForEvents(matching: mask) { [weak self] _ in
      MainActor.assumeIsolated {
        if !Self.isInputMethodClick() { self?.clickedOutside() }
      }
    }
    let local = NSEvent.addLocalMonitorForEvents(matching: mask) { [weak self] event in
      MainActor.assumeIsolated {
        if !(event.window is OverlayPanel || Self.isSelectingRegion(in: NSApp.windows)) {
          self?.clickedOutside()
        }
      }
      return event
    }
    mouseMonitors = [global, local].compactMap { $0 }
  }

  private func removeMouseMonitors() {
    mouseMonitors.forEach(NSEvent.removeMonitor)
    mouseMonitors = []
  }

  private func clickedOutside() {
    guard !ignoresClick(NSEvent.mouseLocation) else { return }
    if !isPinned() { dismiss(byKeyboard: false) }
  }

  /// 可拉伸的圆角蒙版：连续曲线的过渡比圆角半径长，拉伸区留 1.6 倍。
  /// **按要画的倍率现画**（issue #106）：毛玻璃按窗口当时的倍率向它要一张位图挂在蒙版层上。原来写死一张 2x 位图，
  /// 1x 屏（不是 Retina 的外接屏）上被当成两倍大拉伸，圆角成了 32 pt，和 16 pt 的 PanelRim 描边之间漏出一道白月牙；
  /// 2x 上和原来逐像素一样（屏外比过）。画图的闭包可能不在主线程调，只用传进来的数
  nonisolated private static func cornerMask(radius: CGFloat) -> NSImage {
    let cap = ceil(radius * 1.6)
    let side = cap * 2 + 1
    let image = NSImage(size: NSSize(width: side, height: side), flipped: false) {
      @Sendable rect in
      guard let context = NSGraphicsContext.current?.cgContext else { return false }
      context.addPath(
        RoundedRectangle(cornerRadius: radius, style: .continuous).path(in: rect).cgPath)
      context.fillPath()
      return true
    }
    image.capInsets = NSEdgeInsets(top: cap, left: cap, bottom: cap, right: cap)
    image.resizingMode = .stretch
    return image
  }
}

/// 退场淡出的替身窗口（OverlayPanel.fadeOutStandIn；浮动便签收回时的替身也用它，NoteFloat.leave）。不是另一种浮层，
/// 子类化只为有个类名：截图的留用名单（ScreenCapture.keptOwnWindows）按类名把它排除，淡出中的面板不进冻结帧和悬停列表
final class PanelStandIn: NSPanel {
  /// 两处替身共同的样子：无边框、不激活、透明、不接鼠标、不进旁白、没有系统的窗口动画、关了不释放；层级和在哪些桌面
  /// 出现跟着被替下来的那块（level / behavior）。系统阴影看替的是什么：浮层要（材质底是窗口自己的），浮动便签的阴影
  /// 画在动着的图层上（窗口的阴影跟不上它）
  convenience init(
    frame: NSRect, level: NSWindow.Level, behavior: NSWindow.CollectionBehavior, hasShadow: Bool
  ) {
    self.init(
      contentRect: frame, styleMask: [.borderless, .nonactivatingPanel], backing: .buffered,
      defer: false)
    isReleasedWhenClosed = false
    // 本 App 失活时不收：退场的动画放到一半被收走就没了（NSPanel 默认收；收回浮动便签后 NoteFloats.returnKeyboard
    // 会 deactivate 一次）
    hidesOnDeactivate = false
    self.level = level
    collectionBehavior = behavior
    isOpaque = false
    backgroundColor = .clear
    self.hasShadow = hasShadow
    ignoresMouseEvents = true
    animationBehavior = .none
    setAccessibilityElement(false)
  }
}

/// 浮层的 SwiftUI 宿主：排版时告诉面板（hostLayoutDepth），SwiftUI 在这一趟里发的 onChange 要改帧就等排完
/// （OverlayPanel.deferredUntilLaidOut）。firstMouse：面板不是 key 时第一下点击也交给内容（同程序坞预览的 PreviewHost）
private final class PanelHost<Content: View>: NSHostingView<PanelRoot<Content>> {
  var firstMouse = false

  override func acceptsFirstMouse(for event: NSEvent?) -> Bool {
    firstMouse || super.acceptsFirstMouse(for: event)
  }

  override func layout() {
    let panel = window as? OverlayPanel
    panel?.hostLayoutDepth += 1
    super.layout()
    panel?.hostLayoutDepth -= 1
  }
}

/// 浮层内容的根：描边 + 减弱动态效果时去掉全部 SF Symbol 动效（mac-whisker §7，一处管三个面板）
private struct PanelRoot<Content: View>: View {
  let content: Content
  /// 贴底（卡片样式：往上长，长出来的那块在上面，下面的卡不动）
  let bottom: Bool
  @Environment(\.accessibilityReduceMotion) private var reduceMotion

  /// 纵向铺满窗口、内容贴顶：比窗口高时多出的往下裁，比窗口矮时空在下面。改高度都是顶边不动、往下伸缩，内容当场换、
  /// 窗口后跟上（弹簧零初速起步），宿主原来把内容上下居中：启动器打第一个字，搜索框先往上窜 18 pt、底栏露出半截再落回
  /// （2026-12-10 用户录屏，屏上实录对上）；主界面从「端口 / IP」退回格子这种变矮，自然高度的内容先往下掉一截再升回来
  /// （同日屏外实测 100 pt）。别的浮层的内容本来就铺满（Spacer / maxHeight .infinity），停稳时不变
  var body: some View {
    content.ignoresSafeArea()
      .frame(minHeight: 0, maxHeight: .infinity, alignment: bottom ? .bottom : .top)
      .overlay(PanelRim())
      .symbolEffectsRemoved(reduceMotion).appAccent()
  }
}

/// macOS 15 的面板毛玻璃（OverlayPanel.material）：换到倍率不同的屏上时重画一遍。毛玻璃只在重画时按窗口当时的倍率
/// 重取蒙版、连同蒙版层的倍率一起换（issue #106 屏外探针：只调 viewDidChangeBackingProperties 时两样都不动）；
/// 蒙版层的倍率和位图对不上（1x 的倍率配 2x 的位图）圆角就大一倍。系统换屏时是不是只改了倍率没法在本机验（没有 1x 屏），
/// 重画一遍让两样一起换
private final class PanelMaterial: NSVisualEffectView {
  override func viewDidChangeBackingProperties() {
    super.viewDidChangeBackingProperties()
    needsDisplay = true
  }
}

/// macOS 26 起面板玻璃 contentView 里放内容的那一层，自己铺一层 Style.panelUnderlay（2026-11-23 美化 V1）。
/// 颜色在 updateLayer 里按这块视图的外观解析（外观变了 AppKit 会再调；「降低透明度」开关变了自己盯着通知重画）
private final class GlassUnderlay: NSView {
  override var wantsUpdateLayer: Bool { true }

  override init(frame: NSRect) {
    super.init(frame: frame)
    wantsLayer = true
    NSWorkspace.shared.notificationCenter.addObserver(
      self, selector: #selector(displayOptionsChanged),
      name: NSWorkspace.accessibilityDisplayOptionsDidChangeNotification, object: nil)
  }

  required init?(coder: NSCoder) { fatalError("init(coder:) has not been implemented") }

  override func updateLayer() { layer?.backgroundColor = Style.panelUnderlay.cgColor }

  @objc private func displayOptionsChanged() { needsDisplay = true }
}

/// 无边框窗口的拖边：左右改宽度（夹在 minSize / maxSize 之间，另一边不动），下边改「最高多高」（W2，顶边不动、
/// 夹在 heightRange 里，松手交给 heightDragged）。本 App 不激活，光标矩形不生效：用 activeAlways 的追踪区手动设光标
private final class ResizeEdge: NSView {
  enum Side { case left, right, bottom }

  private let side: Side
  private var start: (mouse: CGFloat, frame: NSRect)?
  private static let width: CGFloat = 6

  init(side: Side) {
    self.side = side
    super.init(frame: .zero)
    autoresizingMask =
      switch side {
      case .left: [.height, .maxXMargin]
      case .right: [.height, .minXMargin]
      case .bottom: [.width, .maxYMargin]
      }
  }

  required init?(coder: NSCoder) { fatalError("init(coder:) has not been implemented") }

  override func viewDidMoveToSuperview() {
    super.viewDidMoveToSuperview()
    guard let superview else { return }
    let bounds = superview.bounds
    frame =
      switch side {
      case .left: NSRect(x: 0, y: 0, width: Self.width, height: bounds.height)
      case .right:
        NSRect(x: bounds.maxX - Self.width, y: 0, width: Self.width, height: bounds.height)
      // 两头让开左右拖边的那 6 pt；父视图是翻转坐标时（没实测玻璃底的 contentView 是不是）底边在 maxY
      case .bottom:
        NSRect(
          x: Self.width, y: superview.isFlipped ? bounds.maxY - Self.width : 0,
          width: max(bounds.width - 2 * Self.width, 0), height: Self.width)
      }
    if side == .bottom {
      autoresizingMask = [.width, superview.isFlipped ? .minYMargin : .maxYMargin]
    }
  }

  override func updateTrackingAreas() {
    super.updateTrackingAreas()
    trackingAreas.forEach(removeTrackingArea)
    addTrackingArea(
      NSTrackingArea(
        rect: bounds, options: [.mouseEnteredAndExited, .activeAlways, .inVisibleRect],
        owner: self))
  }

  override func mouseEntered(with event: NSEvent) {
    (side == .bottom ? NSCursor.resizeUpDown : NSCursor.resizeLeftRight).set()
  }
  override func mouseExited(with event: NSEvent) { if start == nil { NSCursor.arrow.set() } }
  override func acceptsFirstMouse(for event: NSEvent?) -> Bool { true }
  override var mouseDownCanMoveWindow: Bool { false }

  override func mouseDown(with event: NSEvent) {
    guard let window else { return }
    let mouse = NSEvent.mouseLocation
    start = (side == .bottom ? mouse.y : mouse.x, window.frame)
    (window as? OverlayPanel)?.isUserResizing = true
    if side == .bottom { (window as? OverlayPanel)?.isDraggingHeight = true }
  }

  /// 只改 x 和宽度；高度和 y 取当前的（宽度一变内容重排，高度会跟着 setContentHeight 变）
  override func mouseDragged(with event: NSEvent) {
    guard let window, let start else { return }
    if side == .bottom {
      // 往下拖 = 变高；顶边不动，夹在 heightRange 和屏幕可见区里
      let range =
        (window as? OverlayPanel)?.heightRange?() ?? start.frame.height...start.frame.height
      let bottom = window.screen?.visibleFrame.minY ?? -.greatestFiniteMagnitude
      let proposed = start.frame.height + start.mouse - NSEvent.mouseLocation.y
      let height = min(max(proposed, range.lowerBound), range.upperBound, start.frame.maxY - bottom)
      var frame = start.frame
      frame.origin.y = start.frame.maxY - height
      frame.size.height = height
      NSAnimationContext.runAnimationGroup { context in
        context.duration = 0
        window.animator().setFrame(frame, display: true)
      }
      return
    }
    let delta = NSEvent.mouseLocation.x - start.mouse
    let minWidth = max(window.minSize.width, window.contentMinSize.width)
    let maxWidth = min(
      window.maxSize.width, window.screen?.visibleFrame.width ?? .greatestFiniteMagnitude)
    var frame = window.frame
    frame.size.width = min(
      max(start.frame.width + (side == .left ? -delta : delta), minWidth), maxWidth)
    frame.origin.x = side == .left ? start.frame.maxX - frame.width : start.frame.minX
    NSAnimationContext.runAnimationGroup { context in
      context.duration = 0
      window.animator().setFrame(frame, display: true)
    }
  }

  override func mouseUp(with event: NSEvent) {
    guard let panel = window as? OverlayPanel else { return }
    let dragged = start.map { $0.frame.size != panel.frame.size } ?? false
    start = nil
    panel.isUserResizing = false
    NSCursor.arrow.set()
    if side == .bottom {
      panel.isDraggingHeight = false
      // 按住没拖就松手不改设置
      if dragged { panel.heightDragged?(panel.frame.height) }
      if let height = panel.requestedHeight { panel.setContentHeight(height, animated: true) }
    } else if dragged, let key = panel.widthKey {
      UserDefaults.standard.set(Double(panel.frame.width), forKey: key)
    }
  }

  /// 拖边盖在内容的最左 / 最右 6 pt 上：滚轮转给下面的内容（结果列表的滚动条在这里）
  override func scrollWheel(with event: NSEvent) {
    guard let superview,
      let content = superview.subviews.first(where: { !($0 is ResizeEdge) }),
      let target = content.hitTest(superview.convert(event.locationInWindow, from: nil))
    else { return super.scrollWheel(with: event) }
    target.scrollWheel(with: event)
  }
}

extension NSWindow {
  /// 面板放 SwiftUI 宿主（mac-overlay-panel §1）：宿主包在一个普通容器里、跟着容器铺满，**不直接当 contentView**。
  /// 宿主当了 contentView 时，SwiftUI 会按内容去改窗口的最小 / 最大尺寸（光 sizingOptions = [] 不够），窗口一改大小就在
  /// 「更新约束」里一圈圈绕下去、抛 NSGenericException 闪退（刘海岛 2026-10-26 屏上复现；那叠的面板屏外复现见
  /// PanelHostingTests）。普通窗口用 NSViewController.windowContent，同一个道理
  func setHostedContent(_ host: NSView) {
    let container = NSView(
      frame: NSRect(origin: .zero, size: contentRect(forFrameRect: frame).size))
    host.frame = container.bounds
    host.autoresizingMask = [.width, .height]
    container.addSubview(host)
    contentView = container
  }

  /// 焦点所在的输入框自己的撤销栈：多行的文本视图问到的那个（便签正文是这条便签的，NoteTextView.noteUndo；别的顺着
  /// 响应链问到窗口的），单行输入框是它的字段编辑器的（系统给每个输入框单独一个，结束编辑就丢）。焦点不在输入框里是 nil
  var focusedTextUndo: UndoManager? { (firstResponder as? NSTextView)?.undoManager }

  /// 撤销（redo：重做）焦点所在输入框里打的字，返回做没做（焦点不在输入框里、没有可撤销 / 重做的是 false）。
  /// ⌘Z / ⇧⌘Z 的入口都到这里（浮层和便签那叠的面板：OverlayPanel.undoRedo；全部便签窗口：NotesWindowModel.undo / redo）。
  /// 两件事都是 2026-10-13 实测（macOS 15.7）定的：
  /// - **直接动那个栈，不发 undo: / redo: 动作**：动作顺着响应链到头是窗口接（文本视图自己不响应它），而 NSWindow 的
  ///   undo: 动的是窗口内部的撤销栈——窗口子类重写了 undoManager 它也不看（重写了的窗口里 undo:「处理了」但字不变）。
  ///   便签那叠的面板原来正是重写的，正文里的 ⌘Z 因此一直不灵（用户报「便签输入区域不支持撤销和回退」）。
  /// - **撤完补发一次「文字变了」**：TextKit 2 的文本视图（SourceTextView、单行输入框的字段编辑器）撤销 / 重做之后
  ///   自己不发 textDidChange，不补的话界面上的字回去了、绑定里那份（搜索词、翻译的原文、便签的标题）却没变。
  ///   TextKit 1 的（便签正文 NoteTextView）自己会发，不重复
  @discardableResult
  func undoFocusedText(redo: Bool = false) -> Bool {
    guard let view = firstResponder as? NSTextView, let stack = view.undoManager,
      redo ? stack.canRedo : stack.canUndo
    else { return false }
    if redo { stack.redo() } else { stack.undo() }
    if view.textLayoutManager != nil { view.didChangeText() }
    return true
  }
}

extension NSScreen {
  /// 含 point（屏幕坐标）的是 frames 里的第几块。**含上边**（NSMouseInRect）：光标在屏幕最上一行时 y 正好等于 frame.maxY，
  /// frame.contains 不算——第五轮体检 H4：录音那两处这样漏了最上一行，控制条可能出在别的屏上。面板、遮罩、录音条要摆在
  /// 「鼠标所在的屏」上的都走这里（原来十来份各写各的）。纯函数，配单测
  nonisolated static func index(containing point: CGPoint, in frames: [CGRect]) -> Int? {
    frames.firstIndex { NSMouseInRect(point, $0, false) }
  }

  /// 含 point（屏幕坐标）的那块屏
  static func containing(_ point: CGPoint) -> NSScreen? {
    let screens = screens
    return index(containing: point, in: screens.map(\.frame)).map { screens[$0] }
  }

  /// 鼠标所在的那块屏；哪块都不在（拔屏的那一瞬）给主屏
  static var underMouse: NSScreen? { containing(NSEvent.mouseLocation) ?? main }
}
