// 录屏叠加摄像头（2026-12-19 拍板 R1–R2「全部按推荐」，PLAN §10「录屏叠加摄像头」；对标 Loom 的气泡、CleanShot X 的摄像头叠加）：
// 屏幕上一个能拖的圆形摄像头小窗，录屏照常把它录进去（所见即所得，不另外合成进视频）。
// - 开关：录制条的「摄像头」（RecordBar，Prefs.screenRecordCamera 记住上次）和录制 HUD 上那颗（录制中途开 / 关）；只录声音
//   没有。用户点小窗的 ✕ = 关掉摄像头（偏好写回关，两处的开关跟着变）。
// - 位置：框选调整时（录制条露出来）摆在选区里的右下角、离右边和底边 24；整屏录制是那块屏可见区的右下角（躲开程序坞）。
//   没拖过就跟着选区走（0 ms），拖过就留在拖到的地方（只管这一次框选 + 录制，下次又回右下角）；拖出屏幕的松手时夹回那块屏。
// - 大小：小 / 中 / 大（直径 120 / 180 / 260，默认中，Prefs.screenRecordCameraSize），悬停时小窗下面出一条 HUD 控件
//   [小][中][大] ｜ [✕]——那条是另一扇窗口，不在录屏过滤器的例外里，不进画面。没拖过的按右下角换，拖过的按中心换。
// - 画面：AVCaptureVideoPreviewLayer（系统画，不逐帧自己画），像照镜子那样左右翻转（连接的 isVideoMirrored，连接不支持时
//   翻图层）。没授权 / 还没问 / 找不到摄像头时画占位（深色圆 + 摄像头符号）。
// - 窗口：普通 NSPanel 实例（mac-overlay-panel §1 不子类化）：无边框、不激活本 App、当不了 key、所有桌面和全屏 App 上都在；
//   层级 popUpMenu + 2（同点按圈 InputOverlay）：框选时要高过截图遮罩（popUpMenu + 1）才看得见、拖得动，录制时高过录制边框和
//   HUD（状态栏层级）。层级在状态栏以上，所以截图冻结帧（keptOwnWindows）和录屏白名单（recordedOwnWindows）都不收它——
//   ScreenRecorder.exceptedOwnWindows 把它的窗口号并进过滤器的例外才录得进画面；录制中途开 / 关由每秒比一次的换过滤器跟上
//   （SCStream.updateContentFilter，不停录）。
// - 授权（同麦克风，mac-overlay-panel §8）：框选时遮罩会压住系统授权框，录制条上打开只记偏好；有授权就当场开摄像头，没问过的
//   按开始、遮罩收起后由 ScreenRecorder 问，被拒照样开录、不带摄像头。
// - 收：录完 / 放弃 / 取消录制（ScreenRecorder.hideChrome）、框选取消（SelectionSession.finish）关窗口、停摄像头（菜单栏的
//   绿点灭）；暂停时不收（还看得到自己、继续时不用重开）。摄像头断开了（拔了外接的）自己收。
// ponytail: AVCaptureSession.startRunning / stopRunning 在主线程等设备开 / 关（同 MicrophoneCapture 的写法），开的那一下卡多久
// 没实测（做的时候用户在用电脑，没开摄像头量；每次开的耗时记在日志「摄像头开了」）。真卡得明显就把会话挪到它自己的串行队列上
// 建、开、停（要在 mac-native §3 补一类后台活）

import AVFoundation
import AppKit

final class RecordCamera {
  /// 小窗的三档
  nonisolated enum Size: String, CaseIterable {
    case small, medium, large

    /// 直径（点）
    nonisolated var diameter: CGFloat {
      switch self {
      case .small: 120
      case .medium: 180
      case .large: 260
      }
    }

    var title: String {
      switch self {
      case .small: String(localized: "小号")
      case .medium: String(localized: "中号")
      case .large: String(localized: "大号")
      }
    }
  }

  /// 默认位置离区域右边、底边多远
  nonisolated static let margin: CGFloat = 24
  /// 悬停控件离小窗多远
  nonisolated static let controlsGap: CGFloat = 8
  /// 窗口层级：同点按圈，高过截图遮罩（popUpMenu + 1）和录制边框、HUD
  static let level = NSWindow.Level(rawValue: NSWindow.Level.popUpMenu.rawValue + 2)

  /// 录制条上开着摄像头
  static func isOn(_ defaults: UserDefaults) -> Bool {
    defaults.bool(forKey: Prefs.screenRecordCamera)
  }

  static func size(_ defaults: UserDefaults) -> Size {
    defaults.string(forKey: Prefs.screenRecordCameraSize).flatMap(Size.init) ?? .medium
  }

  /// 小窗出来了 / 收了：谁管着它谁接（框选时录制条的开关、录制时 HUD 的开关跟着变）
  var onChange: (Bool) -> Void = { _ in }
  private let defaults: UserDefaults
  private var panel: NSPanel?
  private var bubble: CameraBubble?
  private var controls: (panel: NSPanel, bar: CameraControls)?
  private var session: AVCaptureSession?
  private var disconnect: NSObjectProtocol?
  /// 跟着的区域和那块屏的可见区（全局坐标）
  private var anchor: (region: CGRect, visible: CGRect)?
  /// 用户拖过：不再跟着区域
  private var moved = false
  /// 指针离开小窗和控件后，等一下再收控件
  private var hiding: Task<Void, Never>?

  init(defaults: UserDefaults = .standard) {
    self.defaults = defaults
  }

  var isShown: Bool { panel?.isVisible == true }

  /// 小窗的窗口号（露着时；ScreenRecorder 把它列进过滤器的例外）
  var windowID: CGWindowID? {
    guard let panel, panel.isVisible else { return nil }
    return ScreenCapture.windowID(panel.windowNumber)
  }

  // MARK: 出现 / 收

  /// 摆到 region（选区 / 被录区域，全局坐标）的右下角，visible 是那块屏的可见区；拖过就不跟。还没出来就出来，有授权时开摄像头
  /// （开不了画占位）
  func follow(region: CGRect, visible: CGRect) {
    anchor = (region, visible)
    let panel = panel ?? makePanel()
    if !moved {
      let frame = Self.defaultFrame(
        diameter: Self.size(defaults).diameter, region: region, visible: visible)
      if panel.frame != frame { panel.setFrame(frame, display: true) }
    }
    guard !panel.isVisible else { return }
    panel.orderFrontRegardless()
    start()
    onChange(true)
  }

  /// 有授权就开摄像头（开着的不再开），返回开没开起来：没授权、找不到摄像头时 false（小窗画占位）
  @discardableResult func start() -> Bool {
    guard let bubble else { return false }
    if session != nil { return true }
    guard Permissions.cameraStatus == .authorized,
      let device = AVCaptureDevice.default(for: .video),
      let input = try? AVCaptureDeviceInput(device: device)
    else { return false }
    let session = AVCaptureSession()
    session.beginConfiguration()
    if session.canSetSessionPreset(.high) { session.sessionPreset = .high }
    guard session.canAddInput(input) else {
      session.commitConfiguration()
      return false
    }
    session.addInput(input)
    session.commitConfiguration()
    // 先接上预览（连接要有输入才有，镜像设在连接上），再开
    bubble.show(session)
    let began = ContinuousClock.now
    session.startRunning()
    Log.record.info("摄像头开了：\(Int((ContinuousClock.now - began) / .milliseconds(1))) ms")
    self.session = session
    disconnect = NotificationCenter.default.addObserver(
      forName: AVCaptureDevice.wasDisconnectedNotification, object: device, queue: .main
    ) { [weak self] _ in
      MainActor.assumeIsolated { self?.close() }
    }
    return true
  }

  /// 暂时藏起来（框选时选区没了：右键重新框）；摄像头不停，选好了接着用
  func hide() {
    hideControls(animated: false)
    panel?.orderOut(nil)
  }

  /// 程序收（录完、放弃、取消、框选取消、摄像头断开）：关窗口、停摄像头、放掉窗口，偏好不动
  func close() {
    let wasShown = isShown
    hiding?.cancel()
    hideControls(animated: false)
    controls = nil
    panel?.orderOut(nil)
    bubble?.show(nil)
    session?.stopRunning()
    session = nil
    if let disconnect { NotificationCenter.default.removeObserver(disconnect) }
    disconnect = nil
    panel = nil
    bubble = nil
    anchor = nil
    moved = false
    if wasShown { onChange(false) }
  }

  /// 用户点了 ✕：关掉摄像头，偏好写回关（录制条、HUD 的开关跟着变）
  func dismiss() {
    defaults.set(false, forKey: Prefs.screenRecordCamera)
    close()
    Island.announce("摄像头：关")
  }

  /// 换大小（悬停控件里点的）：记住；没拖过的按区域右下角重摆，拖过的按中心换（夹回屏里），settle 过去
  func resize(to size: Size) {
    defaults.set(size.rawValue, forKey: Prefs.screenRecordCameraSize)
    controls?.bar.select(size)
    Island.announce("\(size.title)")
    guard let panel else { return }
    let target =
      if !moved, let anchor {
        Self.defaultFrame(diameter: size.diameter, region: anchor.region, visible: anchor.visible)
      } else {
        Self.clamped(
          Self.resized(panel.frame, to: size.diameter), screens: NSScreen.screens.map(\.frame))
      }
    guard target != panel.frame else { return }
    panel.animateFrame(target, with: Style.reduceMotion ? nil : Style.Motion.settle.curve) {
      [weak self] in
      panel.invalidateShadow()
      self?.placeControls()
    }
  }

  // MARK: 拖

  private func dragged(to origin: NSPoint) {
    moved = true
    panel?.setFrameOrigin(origin)
  }

  /// 松手：出了屏就夹回那块屏（settle）
  private func dropped() {
    guard let panel else { return }
    let target = Self.clamped(panel.frame, screens: NSScreen.screens.map(\.frame))
    guard target != panel.frame else { return placeControls() }
    panel.animateFrame(target, with: Style.reduceMotion ? nil : Style.Motion.settle.curve) {
      [weak self] in self?.placeControls()
    }
  }

  // MARK: 悬停控件

  private func hover(_ inside: Bool) {
    if inside {
      hiding?.cancel()
      showControls()
    } else {
      scheduleHide()
    }
  }

  /// 指针离开小窗或控件：等 0.4 s，还不在两者上就收（从小窗挪到下面的控件要经过中间的空隙）
  private func scheduleHide() {
    hiding?.cancel()
    hiding = Task { [weak self] in
      try? await Task.sleep(for: .milliseconds(400))
      guard !Task.isCancelled, let self else { return }
      let mouse = NSEvent.mouseLocation
      if panel?.frame.contains(mouse) == true || controls?.panel.frame.contains(mouse) == true {
        return
      }
      hideControls(animated: true)
    }
  }

  private func showControls() {
    guard let panel, panel.isVisible else { return }
    let (window, bar) = controls ?? makeControls()
    bar.select(Self.size(defaults))
    placeControls()
    // 淡出途中又悬停回来：还挂着，接着淡回去（淡出的完成回调看透明度不是 0 就不摘）
    if window.parent == nil {
      window.alphaValue = 0
      panel.addChildWindow(window, ordered: .above)
    }
    NSAnimationContext.runAnimationGroup { context in
      context.duration = Style.fadeIn
      window.animator().alphaValue = 1
    }
  }

  private func hideControls(animated: Bool) {
    guard let window = controls?.panel, window.parent != nil else { return }
    guard animated else {
      window.alphaValue = 0
      return detach(window)
    }
    NSAnimationContext.runAnimationGroup { context in
      context.duration = Style.Beat.quick
      window.animator().alphaValue = 0
    } completionHandler: {
      MainActor.assumeIsolated { [weak self] in self?.detach(window) }
    }
  }

  /// 淡出完了把控件从小窗上摘下来（淡出途中又悬停回来、透明度又上去了的不摘）
  private func detach(_ window: NSPanel) {
    guard window.alphaValue == 0 else { return }
    window.parent?.removeChildWindow(window)
    window.orderOut(nil)
  }

  private func placeControls() {
    guard let panel, let controls else { return }
    let center = CGPoint(x: panel.frame.midX, y: panel.frame.midY)
    let screen =
      NSScreen.screens.first { $0.frame.contains(center) }?.frame ?? panel.screen?.frame
      ?? panel.frame
    controls.panel.setFrameOrigin(
      Self.controlsOrigin(size: controls.bar.frame.size, bubble: panel.frame, screen: screen))
  }

  // MARK: 窗口

  private func makePanel() -> NSPanel {
    let size = Self.size(defaults).diameter
    let panel = Self.makeWindow(CGRect(x: 0, y: 0, width: size, height: size))
    panel.hasShadow = true
    let bubble = CameraBubble(frame: CGRect(x: 0, y: 0, width: size, height: size))
    bubble.autoresizingMask = [.width, .height]
    bubble.onDrag = { [weak self] in self?.dragged(to: $0) }
    bubble.onDrop = { [weak self] in self?.dropped() }
    bubble.onHover = { [weak self] in self?.hover($0) }
    panel.contentView = bubble
    self.panel = panel
    self.bubble = bubble
    return panel
  }

  private func makeControls() -> (NSPanel, CameraControls) {
    let bar = CameraControls()
    bar.onSize = { [weak self] in self?.resize(to: $0) }
    bar.onClose = { [weak self] in self?.dismiss() }
    bar.onHover = { [weak self] in self?.hover($0) }
    let window = Self.makeWindow(CGRect(origin: .zero, size: bar.frame.size))
    // 没留边：用系统阴影（同录制 HUD）
    window.hasShadow = true
    // 本 App 从不激活：不设的话按钮的提示永远不出来
    window.allowsToolTipsWhenApplicationIsInactive = true
    window.contentView = bar
    controls = (window, bar)
    return (window, bar)
  }

  /// 小窗和控件共用的窗口样子：无边框、不激活本 App、当不了 key、透明、所有桌面和全屏 App 上都在
  private static func makeWindow(_ frame: CGRect) -> NSPanel {
    let panel = NSPanel(
      contentRect: frame, styleMask: [.borderless, .nonactivatingPanel], backing: .buffered,
      defer: false)
    panel.level = level
    panel.collectionBehavior = [.canJoinAllSpaces, .fullScreenAuxiliary, .ignoresCycle]
    panel.isOpaque = false
    panel.backgroundColor = .clear
    panel.hidesOnDeactivate = false
    panel.isReleasedWhenClosed = false
    panel.animationBehavior = .none
    return panel
  }

  // MARK: 摆位（纯函数，配单测）

  /// 默认位置：区域和可见区相交的那块（整屏录制 = 可见区，躲开程序坞和菜单栏；区域录制一般就是区域）的右下角，离右边、底边
  /// 各 margin；区域比小窗还小时右下角对齐、往左上伸出去，再整个夹进可见区。取整
  nonisolated static func defaultFrame(diameter: CGFloat, region: CGRect, visible: CGRect)
    -> CGRect
  {
    let inside = region.intersection(visible)
    let area = inside.isNull || inside.isEmpty ? region : inside
    let frame = CGRect(
      x: (area.maxX - margin - diameter).rounded(), y: (area.minY + margin).rounded(),
      width: diameter, height: diameter)
    return clamp(frame, into: visible)
  }

  /// 拖完夹回来：整个小窗留在一块屏里——中心落在的那块，不在任何屏上就挑离中心最近的那块
  nonisolated static func clamped(_ frame: CGRect, screens: [CGRect]) -> CGRect {
    let center = CGPoint(x: frame.midX, y: frame.midY)
    func distance(_ screen: CGRect) -> CGFloat {
      let dx = max(screen.minX - center.x, 0, center.x - screen.maxX)
      let dy = max(screen.minY - center.y, 0, center.y - screen.maxY)
      return dx * dx + dy * dy
    }
    guard
      let screen = screens.first(where: { $0.contains(center) })
        ?? screens.min(by: { distance($0) < distance($1) })
    else { return frame }
    return clamp(frame, into: screen)
  }

  /// 按中心换成 diameter 的大小（取整）
  nonisolated static func resized(_ frame: CGRect, to diameter: CGFloat) -> CGRect {
    CGRect(
      x: (frame.midX - diameter / 2).rounded(), y: (frame.midY - diameter / 2).rounded(),
      width: diameter, height: diameter)
  }

  /// 悬停控件的左下角：小窗正下方居中、隔 controlsGap；下面放不下（出了那块屏的底）放上面；左右夹进屏。取整
  nonisolated static func controlsOrigin(size: CGSize, bubble: CGRect, screen: CGRect) -> CGPoint {
    let below = bubble.minY - controlsGap - size.height
    let y = below >= screen.minY ? below : bubble.maxY + controlsGap
    let x = min(max(bubble.midX - size.width / 2, screen.minX), screen.maxX - size.width)
    return CGPoint(x: x.rounded(), y: y.rounded())
  }

  /// frame 整个放进 area（比 area 大时贴左下）
  nonisolated private static func clamp(_ frame: CGRect, into area: CGRect) -> CGRect {
    var frame = frame
    frame.origin.x = max(min(frame.minX, area.maxX - frame.width), area.minX)
    frame.origin.y = max(min(frame.minY, area.maxY - frame.height), area.minY)
    return frame
  }
}

/// 小窗的内容：圆形裁切的摄像头画面（没开时画占位），按住哪儿都能拖；指针进出告诉 RecordCamera（出 / 收悬停控件）。
/// 截图自检直接建它（不给会话 = 占位），不开摄像头
final class CameraBubble: NSView {
  var onDrag: (NSPoint) -> Void = { _ in }
  var onDrop: () -> Void = {}
  var onHover: (Bool) -> Void = { _ in }
  private var preview: AVCaptureVideoPreviewLayer?
  private let placeholder = PassiveImageView()
  /// 按下的那一点离窗口左下角多远（拖的时候窗口跟着指针走，这段距离不变）
  private var grab: NSPoint?

  override init(frame: NSRect) {
    super.init(frame: frame)
    wantsLayer = true
    layer?.masksToBounds = true
    layer?.backgroundColor = Style.HUD.solidFill.cgColor
    // 发丝线描边：浅色、深色的画面边上都分得出圆（同截图卡片的 white 0.25）
    layer?.borderWidth = 0.5
    layer?.borderColor = NSColor.white.withAlphaComponent(0.25).cgColor
    placeholder.image = NSImage(systemSymbolName: "video.fill", accessibilityDescription: nil)
    placeholder.symbolConfiguration = .init(pointSize: 48, weight: .medium)
    placeholder.imageScaling = .scaleProportionallyUpOrDown
    placeholder.contentTintColor = Style.HUD.tertiaryText
    addSubview(placeholder)
    addTrackingArea(
      NSTrackingArea(
        rect: .zero, options: [.activeAlways, .inVisibleRect, .mouseEnteredAndExited], owner: self))
    setAccessibilityElement(true)
    setAccessibilityRole(.image)
    setAccessibilityLabel(String(localized: "摄像头小窗"))
  }

  required init?(coder: NSCoder) { fatalError("init(coder:) has not been implemented") }

  /// 接上 / 断开摄像头画面（nil = 占位）。镜像：连接支持就让连接翻（画面本身翻过来），不支持就翻图层
  func show(_ session: AVCaptureSession?) {
    preview?.removeFromSuperlayer()
    preview = nil
    placeholder.isHidden = session != nil
    guard let session, let layer else { return }
    let preview = AVCaptureVideoPreviewLayer(session: session)
    preview.videoGravity = .resizeAspectFill
    if let connection = preview.connection, connection.isVideoMirroringSupported {
      connection.automaticallyAdjustsVideoMirroring = false
      connection.isVideoMirrored = true
    } else {
      preview.setAffineTransform(CGAffineTransform(scaleX: -1, y: 1))
    }
    layer.addSublayer(preview)
    self.preview = preview
    needsLayout = true
  }

  /// 圆角跟着边长（换大小走弹簧时每一拍都重排）；画面按 bounds + position 摆（带着翻转的变换，不设 frame）
  override func layout() {
    super.layout()
    CATransaction.begin()
    CATransaction.setDisableActions(true)
    layer?.cornerRadius = bounds.width / 2
    preview?.bounds = bounds
    preview?.position = CGPoint(x: bounds.midX, y: bounds.midY)
    CATransaction.commit()
    placeholder.frame = bounds.insetBy(dx: bounds.width * 0.34, dy: bounds.height * 0.34)
  }

  override func acceptsFirstMouse(for event: NSEvent?) -> Bool { true }

  override func mouseDown(with event: NSEvent) {
    guard let window else { return }
    let mouse = NSEvent.mouseLocation
    grab = NSPoint(x: mouse.x - window.frame.minX, y: mouse.y - window.frame.minY)
  }

  override func mouseDragged(with event: NSEvent) {
    guard let grab else { return }
    let mouse = NSEvent.mouseLocation
    onDrag(NSPoint(x: mouse.x - grab.x, y: mouse.y - grab.y))
  }

  override func mouseUp(with event: NSEvent) {
    guard grab != nil else { return }
    grab = nil
    onDrop()
  }

  override func mouseEntered(with event: NSEvent) { onHover(true) }
  override func mouseExited(with event: NSEvent) { onHover(false) }
}

/// 小窗悬停时下面那条（HUD 皮肤，同录制条：高 40、按钮 32）：[小][中][大] ｜ [✕]。三档是三颗大小不同的实心圆点，当前那档
/// 染强调色（ToggleButton，同录制条的开关）
final class CameraControls: HUDBar {
  var onSize: (RecordCamera.Size) -> Void = { _ in }
  var onClose: () -> Void = {}
  var onHover: (Bool) -> Void = { _ in }
  private var sizes: [ToggleButton] = []
  private var selected: RecordCamera.Size?

  init() {
    super.init(radius: Style.Radius.panel, height: 40, blending: .behindWindow)
    sizes = RecordCamera.Size.allCases.enumerated().map { index, size in
      let button = ToggleButton()
      button.tag = index
      button.target = self
      button.action = #selector(sizeClicked(_:))
      button.describe = { [unowned self] in
        selected == size ? String(localized: "\(size.title)（现在）") : size.title
      }
      return button
    }
    let close = barButton(
      NSImage(systemSymbolName: "xmark", accessibilityDescription: String(localized: "关掉摄像头"))!,
      tip: String(localized: "关掉摄像头"), action: #selector(closeClicked(_:)))
    install(sizes + [barSeparator(), close])
    addTrackingArea(
      NSTrackingArea(
        rect: .zero, options: [.activeAlways, .inVisibleRect, .mouseEnteredAndExited], owner: self))
    setAccessibilityElement(true)
    setAccessibilityRole(.group)
    setAccessibilityLabel(String(localized: "摄像头小窗"))
  }

  required init?(coder: NSCoder) { fatalError("init(coder:) has not been implemented") }

  func select(_ size: RecordCamera.Size) {
    selected = size
    for (index, button) in sizes.enumerated() {
      let each = RecordCamera.Size.allCases[index]
      button.show(Self.dot(each), on: each == size)
    }
  }

  /// 档位的图（模板图，ToggleButton 按开关染色）：16 × 16 里居中一颗实心圆，小 / 中 / 大直径 6 / 9 / 12。画图闭包在绘制时
  /// 才跑（不保证在主 actor 上），只用传进去的值
  nonisolated static func dot(_ size: RecordCamera.Size) -> NSImage {
    let diameter: CGFloat =
      switch size {
      case .small: 6
      case .medium: 9
      case .large: 12
      }
    let image = NSImage(size: NSSize(width: 16, height: 16), flipped: false) { rect in
      NSColor.black.set()
      NSBezierPath(
        ovalIn: CGRect(
          x: rect.midX - diameter / 2, y: rect.midY - diameter / 2, width: diameter,
          height: diameter)
      ).fill()
      return true
    }
    image.isTemplate = true
    return image
  }

  @objc private func sizeClicked(_ sender: NSButton) {
    onSize(RecordCamera.Size.allCases[sender.tag])
  }

  @objc private func closeClicked(_ sender: NSButton) { onClose() }

  override func mouseEntered(with event: NSEvent) { onHover(true) }
  override func mouseExited(with event: NSEvent) { onHover(false) }
}
