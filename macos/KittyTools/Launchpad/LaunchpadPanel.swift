// 启动台的全屏面板（SPEC §8）。自建窗口例外：它要盖住整块屏（从程序坞图标打开时菜单栏和程序坞留在上面）、要当 key 收按键、无边框、
// 不激活本 App——和浮层的 OverlayPanel 没有交集（不居中、不点外关闭、没有 16 pt 圆角材质），所以单独子类化。
// - 层级 statusBar（高过菜单栏 mainMenu / 程序坞；低于截图的遮罩 popUpMenu+1），所有桌面和别的 App 的全屏里都能出。
// - 不调 NSApp.activate：makeKey 只把键盘拿过来，前台 App 不变（同 NoteDeckPanel 的做法）。
// - 背景照 macOS 15 是壁纸模糊后的样子（SwiftUI 里画 LaunchpadWallpaper 做好的那张图，再轻轻压暗）；壁纸拿不到时
//   露出底下这块 NSVisualEffectView `.fullScreenUI`（把整块桌面模糊掉）。macOS 26 上同一块材质仍可用，不另起玻璃分支
//   （它不是 Panel / HUD / Island 三种皮肤里的一种，见 mac-whisker-launchpad）。
// - 滚轮 / 两指滑动从 sendEvent 进（不装事件监听）；⌘←/⌘→ 第一页 / 最后一页；其余方向键、↩、Esc 由搜索框的
//   doCommandBy 或这里的 keyDown 两支收（焦点在搜索框时是前一支）。

import AppKit
import Carbon.HIToolbox
import SwiftUI

final class LaunchpadPanel: NSPanel {
  private(set) weak var model: LaunchpadModel?
  var onNavigate: ((LaunchpadDirection) -> Void)?
  var onReturn: (() -> Void)?
  var onCancel: (() -> Void)?
  var onFirstPage: (() -> Void)?
  var onLastPage: (() -> Void)?
  var onCloseRequest: (() -> Void)?
  /// 修饰键变了（抖动模式：单独按下 ⌥ 进、松开退，进不进由模型按前后两次的修饰键定）
  var onFlagsChanged: ((NSEvent.ModifierFlags) -> Void)?
  /// 失去 key（F23：确认框是挂在面板上的 sheet 时不收，别的 App 到前台就收）
  var onResignKey: (() -> Void)?
  /// 成为 key（拿到键盘那一刻重新对一次按着的修饰键，E24⑥）
  var onBecomeKey: (() -> Void)?
  /// 在搜索框上按下（焦点本来就在框里，点了没变化；界面据此把占位挪到左边、亮出插入点）
  var onSearchClick: (() -> Void)?

  /// 把 App 拖到了程序坞、系统接过去了（LaunchpadDockDrop）：总控收起启动台
  var onDragToDock: (() -> Void)?
  /// 系统还拖着这块面板给出去的 App：没结束之前面板不能 orderOut / 拆内容（总控 finishClose）
  var isDraggingToDock = false
  /// 系统的拖曳结束（松在哪都算）时调一次
  var onDragEnd: (() -> Void)?
  /// 盖着程序坞（平时）；从程序坞里的独立图标打开时程序坞在上面
  let coversDock: Bool
  static let belowDock = NSWindow.Level(rawValue: Int(CGWindowLevelForKey(.dockWindow)) - 1)

  let host: NSHostingView<LaunchpadView>
  /// 网格那一块的左上角在界面里的位置（从独立图标打开时给菜单栏、程序坞让出来的边；平时是 0）
  private let gridOrigin: CGPoint

  init(frame: NSRect, model: LaunchpadModel, visibleFrame: NSRect? = nil) {
    self.model = model
    let grid = visibleFrame ?? frame
    let insets = EdgeInsets(
      top: frame.maxY - grid.maxY, leading: grid.minX - frame.minX,
      bottom: grid.minY - frame.minY, trailing: frame.maxX - grid.maxX)
    coversDock = visibleFrame == nil
    gridOrigin = CGPoint(x: insets.leading, y: insets.top)
    host = LaunchpadHost(rootView: LaunchpadView(model: model, gridInsets: insets))
    // styleMask 必须在 init 里一次写全：.nonactivatingPanel 初始化后再加不生效
    super.init(
      contentRect: frame, styleMask: [.borderless, .nonactivatingPanel], backing: .buffered,
      defer: false)
    // 只有从独立图标打开时让程序坞留在上面，再点同一图标能收起。
    level = coversDock ? .statusBar : Self.belowDock
    // 按截图 / 录屏键时先冻结（拍进去）再收（2026-12-14 用户：截图、录屏要拍得到 Kitty 自己的界面）
    identifier = ScreenCapture.captureMark
    collectionBehavior = [.canJoinAllSpaces, .fullScreenAuxiliary, .stationary, .ignoresCycle]
    hidesOnDeactivate = false
    becomesKeyOnlyIfNeeded = false
    isReleasedWhenClosed = false
    isOpaque = false
    backgroundColor = .clear
    hasShadow = false
    isMovable = false
    animationBehavior = .none
    acceptsMouseMovedEvents = true
    worksWhenModal = true
    // 启动台永远是深色的画面（糊开的壁纸上压一层暗）：不跟系统浅色，搜索框的占位、确认框的按钮都按深色画（F16）
    appearance = NSAppearance(named: .darkAqua)

    let effect = NSVisualEffectView(frame: frame)
    effect.material = .fullScreenUI
    effect.blendingMode = .behindWindow
    effect.state = .active
    effect.autoresizingMask = [.width, .height]
    host.sizingOptions = []
    host.frame = effect.bounds
    host.autoresizingMask = [.width, .height]
    effect.addSubview(host)
    contentView = effect
    setFrame(frame, display: false)
  }

  override var canBecomeKey: Bool { true }
  override var canBecomeMain: Bool { false }

  /// 无边框全屏窗口别被系统挪到菜单栏下面
  override func constrainFrameRect(_ frameRect: NSRect, to screen: NSScreen?) -> NSRect {
    frameRect
  }

  /// 两指滑动 / 滚轮只给翻页；在搜索框上按下另报一声（不拦，照常派发）；别的事件照常派发（搜索框、按钮）
  override func sendEvent(_ event: NSEvent) {
    if event.type == .scrollWheel {
      model?.scroll(
        deltaX: event.scrollingDeltaX, deltaY: event.scrollingDeltaY,
        precise: event.hasPreciseScrollingDeltas, phase: event.phase,
        momentum: event.momentumPhase, time: event.timestamp,
        inverted: event.isDirectionInvertedFromDevice,
        shift: event.modifierFlags.contains(.shift))
      return
    }
    if event.type == .leftMouseDragged, handOffToDock(event) { return }
    // 右键 / ⌃ 点在图标上：弹菜单，不往下派发（⌃ 点到了 SwiftUI 那儿就是按下，会拿起图标）
    if ActionSystemMenu.Source.opensMenu(event), attachedSheet == nil {
      let point = gridPoint(event)
      if let target = model?.menuTarget(at: point) { return showMenu(target, at: point) }
    }
    if event.type == .leftMouseDown, hitsSearchField(event.locationInWindow) { onSearchClick?() }
    super.sendEvent(event)
  }

  /// 事件的位置换成界面里那个命名坐标空间（左上角为原点，去掉给程序坞和菜单栏让出来的边）
  func gridPoint(_ event: NSEvent) -> CGPoint {
    let point = host.convert(event.locationInWindow, from: nil)
    return CGPoint(x: point.x - gridOrigin.x, y: point.y - gridOrigin.y)
  }

  /// 图标的右键菜单（LaunchpadMenu）；弹出是同步的，菜单关掉才返回
  func showMenu(_ target: LaunchpadMenuTarget, at point: CGPoint) {
    guard let model else { return }
    let items = model.menuItems(for: target)
    guard !items.isEmpty else { return }
    NSMenu.of(items).popUp(
      positioning: nil, at: CGPoint(x: point.x + gridOrigin.x, y: point.y + gridOrigin.y), in: host)
    // 菜单开着时松开的修饰键（⌃ 点的那个 ⌃）收不到 flagsChanged：不对一次的话下一次单按 ⌥ 不进抖动
    // 按着 ⌥ 抖着的，松开了也在这里停下；停的时候会清掉要删哪个，刚在菜单里点了「删除…」的留住
    let deleting = model.deleteCandidate
    model.optionChanged(NSEvent.modifierFlags)
    if let deleting { model.deleteCandidate = deleting }
  }

  /// 这一点落在搜索框（或正编辑它的字段编辑器）上没有。搜索框是 initialFirstResponder（CommandTextField 挂进窗口时登记的）；
  /// 界面刚挂上、搜索框还没建出来时那里是整个界面视图（屏外单测量到的），所以只认输入框
  func hitsSearchField(_ point: NSPoint) -> Bool {
    // hitTest 要的是父视图坐标系里的点
    guard let field = initialFirstResponder as? NSTextField, let content = contentView,
      let hit = content.hitTest(content.superview?.convert(point, from: nil) ?? point)
    else { return false }
    return hit.isDescendant(of: field)
  }

  /// ⌘← / ⌘→ 第一页 / 最后一页（焦点在搜索框里也先到这里）；⌘W 收起
  override func performKeyEquivalent(with event: NSEvent) -> Bool {
    guard event.type == .keyDown else { return super.performKeyEquivalent(with: event) }
    // 只看 ⌘⌃⌥⇧：真键盘的方向键自带 fn 和小键盘两个标志，大写锁定开着时每个键都多一个，一起比的话 ⌘← / ⌘→ 从来不成立
    let flags = event.modifierFlags.intersection([.command, .control, .option, .shift])
    if flags == .command, event.keyCode == 123 {
      onFirstPage?()
      return true
    }
    if flags == .command, event.keyCode == 124 {
      onLastPage?()
      return true
    }
    if flags == .command, event.typedKeyCode == kVK_ANSI_W {
      onCloseRequest?()
      return true
    }
    return super.performKeyEquivalent(with: event)
  }

  /// 焦点不在搜索框里时的方向键、↩、Esc
  override func keyDown(with event: NSEvent) {
    switch Int(event.keyCode) {
    case 123: onNavigate?(.left)
    case 124: onNavigate?(.right)
    case 125: onNavigate?(.down)
    case 126: onNavigate?(.up)
    case 36, 76: onReturn?()
    case 53: onCancel?()
    default: super.keyDown(with: event)
    }
  }

  override func cancelOperation(_ sender: Any?) { onCancel?() }

  override func flagsChanged(with event: NSEvent) {
    onFlagsChanged?(event.modifierFlags)
    super.flagsChanged(with: event)
  }

  override func resignKey() {
    super.resignKey()
    onResignKey?()
  }

  override func becomeKey() {
    super.becomeKey()
    onBecomeKey?()
  }

  /// 搜索框拿 / 放焦点（G9：开文件夹、进抖动时放掉，关掉 / 退出时还回去，「一打字就进搜索」照常）。
  /// 按窗口自己的 firstResponder 做（不看 NSApp.keyWindow：单测里的屏外面板不当 key 也能验）
  func setSearchFocus(_ focused: Bool) {
    if focused {
      guard !(firstResponder is NSText), let field = initialFirstResponder else { return }
      makeFirstResponder(field)
    } else {
      makeFirstResponder(nil)
    }
  }
}

/// 收起的簿记（F20）：按窗口记，不用一个全局代号——「收 → 再开 → 旧的收起晚到」也只收走旧那块。
/// 纯窗口簿记，单测用两块屏外 NSWindow 喂（不建面板、不 makeKey）。
@MainActor
final class LaunchpadWindowBook {
  private(set) var panel: NSWindow?
  private(set) var isOpen = false

  func adopt(_ window: NSWindow) {
    panel = window
    isOpen = true
  }

  /// 开始收：把窗口交出去（自己不再拿着它），这样紧接着的打开能建新面板
  func beginClose() -> NSWindow? {
    guard isOpen || panel != nil else { return nil }
    let closing = panel
    panel = nil
    isOpen = false
    return closing
  }
}

/// 失去 key 要不要收起（F23）：新的 key 窗口是自己的子窗口 / sheet 就不收（SwiftUI 的确认框、弹出框），
/// 也是自己就不收，其余（别的 App 到前台、打开 App）都收。纯函数，配单测。
@MainActor
enum LaunchpadPanelShouldClose {
  static func onResign(key: NSWindow?, own: NSWindow?) -> Bool {
    guard let own else { return true }
    guard let key else { return true }
    if key === own { return false }
    if key.parent === own || key.sheetParent === own { return false }
    return true
  }
}

/// 第一下点击就给内容（本 App 不在前台时也一样）
private final class LaunchpadHost: NSHostingView<LaunchpadView> {
  override func acceptsFirstMouse(for event: NSEvent?) -> Bool { true }
}
