// 菜单栏图标与菜单（Whisker §6 菜单栏，D 阶段）：从 SwiftUI MenuBarExtra 迁到 NSStatusItem 才能给图标做动效——
// 左键打开主界面（Shell/HomePanel.swift，2026-10-29 拍板），右键和 ⌃点弹下面这个菜单（不挂 item.menu：挂了左右键都是菜单）。
// 左键也弹菜单的时候（prefersMenu）：在状态屏里、设置 › 通用 › 菜单栏「左键点图标」选了弹出菜单、主界面一格都没有（2026-12-19）。
// macOS 27 起左键走系统的展开界面接口（expandedInterfaceDelegate：系统说什么时候开、什么时候收，键盘导航、在几个菜单栏
// 菜单之间滑着切换才对）；15–26 走按钮的动作。27.0.1 样机实测（macos/build/research/home-panel-2026-10-29/probe/）：
// 右键照样到得了按钮的动作；菜单要从按钮上直接弹（挂 item.menu 再 performClick 会被当成左键、开出主界面）；主界面开着时
// 再点图标系统什么都不说，靠主界面「点了外面」收起（15–26 上图标自己收，ownsClick）；⌃点系统当左键开展开、按钮同时还收到
// 一次右键，所以带 ⌃ 的展开当场取消、只弹菜单（只认鼠标点击时带的 ⌃——当前事件是鼠标事件就看它，不是就看此刻鼠标键和 ⌃
// 是不是都按着，第四轮体检 U12①：读屏、键盘导航按着 ⌃ 时照样开主界面）；菜单另有读屏自定义动作「显示菜单」。
// 主动完成一件事时弹一下（pop），长任务期间呼吸（opacity 1 ↔ 0.45，1.2 s 往返），被动的剪贴板采集不播；
// 减弱动态效果时都不动。刘海岛出「进行中」就呼吸、出「成功」就弹（Island.onToneChange），截图飞行卡片落地也弹。
// 菜单每次打开前重建（快捷键、钉图状态会变），用 sectionHeader 分 剪贴板与启动器 / 翻译 / 截图与录制 三节（N15，AppDelegate 按
// HotKeyAction.sections 填，和快捷键页同名同序），菜单项左侧是家族色符号，没设快捷键的右边留空。
// 不对应全局热键的项（暂停记录、复制即译、钉图、设置、关于、检查更新、退出）是 MenuExtra，启动器的内置动作读同一份。
// 图标默认是角色「探头」的剪影（资源 StatusIcon，22 × 16 pt 模板图，由 macos/brand-icons.swift 生成）；设置 › 通用 › 菜单栏可换成
// 彩色（App 图标的主体 ColorIcon16）或隐藏（第 9 批 M1 M2；2026-12-08 删过单色、只留彩色，没发布，12-12 用户「默认还是灰色，
// 有的用户不习惯彩色」恢复），偏好一变立刻跟着变。隐藏只是 isVisible = false，动效照常调、看不见而已；
// 隐藏后靠再打开一次本 App 回到主界面（AppDelegate.applicationShouldHandleReopen，设置从那里一键过去），退出在启动器里（MenuExtra.quit）。
// 有新版本时图标右上角一个强调色小圆点（updateVersion，2026-10-06）：常驻到更新为止，点开菜单最上面就是「更新到 x…」。
// 暂停记录剪贴板时右下角一个灰色的暂停角标（clipboardPaused，第四轮体检 X13）：暂停只在这次运行里有效，很容易忘了。
// 别的 App 开着安全输入、挡着只带 ⌥ 的快捷键时，同一个位置换成橙色小锁（secureInput，issue #27 2026-11-20）：按了没反应时
// 看一眼就知道为什么，悬停说是谁开着、怎么关；两样同时有时显示锁。
// 菜单栏收纳插件开着时，图标左边同一格里画它的小箭头（arrow，2026-12-12 用户「尽量保持和 ice 的操作一样」：Ice 自己的图标就是
// 开关、紧挨着它的分隔线）：27 上新建的状态栏项一律排在已有图标的最左（本机探针，给建议位置也一样），单独一项摆不到 Kitty 旁边，
// 图标多时被刘海挡住、收进 «。点左边那一块是小箭头（⌥ 点、右键 / ⌃点各归各的），点猫照旧；角标贴着猫。图标藏着时菜单栏收纳退回
// 单独的小箭头（MenuBarTidy.applyChevron）。
// 排着剪贴板的粘贴队列时同一个位置是剪贴板蓝底白字的剩几条（pasteQueue，第七轮体检 N9），悬停写「粘贴队列 2 / 5」。
// 右下角同时只露一个：小锁 > 状态屏 > 粘贴队列 > 暂停（小锁说的是此刻按键为什么不灵——安全输入开着时 ⌘V 也不会自动换下一条；
// 状态屏里键盘拦着；队列是正在做的事、几分钟就完，暂停是一直挂着的提醒，让给它），悬停提示里几样都写。

import AppKit
import Carbon.HIToolbox
import SwiftUI

final class StatusItem: NSObject, NSMenuDelegate {
  private let item = NSStatusBar.system.statusItem(withLength: NSStatusItem.squareLength)
  private let menu = NSMenu()
  /// 打开菜单前往里填菜单项（AppDelegate 给）
  var buildMenu: (NSMenu) -> Void = { _ in }
  /// 左键：打开主界面，参数是图标在屏幕上的位置（主界面挂在它下面）；收起；开着没有（AppDelegate 给）
  var openHome: (NSRect) -> Void = { _ in }
  var closeHome: () -> Void = {}
  var homeIsOpen: () -> Bool = { false }
  /// 左键也出菜单（在状态屏里，issue #60 B6；设置里「左键点图标」选了弹出菜单、主界面一格都没有，2026-12-19）
  var prefersMenu: () -> Bool = { false }
  /// 菜单栏收纳的小箭头（MenuBarTidy 经 AppDelegate 设）：nil = 不画；collapsed：收着画 ‹、露着画 ›
  var arrow: Arrow? {
    didSet { if arrow != oldValue { applyImage() } }
  }
  struct Arrow: Equatable {
    var collapsed: Bool
  }
  /// 点了小箭头那一块（option = ⌥ 点）；右键、⌃点那一块（MenuBarTidy 接）
  var arrowClicked: (_ option: Bool) -> Void = { _ in }
  var arrowMenu: () -> Void = {}
  private var isWorking = false
  private var isApplying = false
  /// 按钮上现在是哪种图（nil = 还没设）
  private var style: IconStyle?
  /// 小箭头那一格多宽、和猫隔多远（pt）
  nonisolated static let arrowWidth: CGFloat = 11
  nonisolated static let arrowGap: CGFloat = 3
  private let badge = BadgeDot(.update)
  private let pauseBadge = BadgeDot(.paused)
  private let lockBadge = BadgeDot(.lock)
  private let statusBadge = BadgeDot(.statusScreen)
  private let queueBadge = BadgeDot(.queue)
  private let presentBadge = BadgeDot(.presenting)
  /// 有新版本（Updater.available 的版本号，AppDelegate 给）：图标右上角出小圆点、悬停提示写版本号；nil = 没有
  var updateVersion: String? {
    didSet { if updateVersion != oldValue { applyBadge() } }
  }
  /// 暂停记录剪贴板（AppDelegate 跟 ClipboardWatcher.isUserPaused 一起设）：右下角灰色暂停角标、悬停提示说一声
  var clipboardPaused = false {
    didSet { if clipboardPaused != oldValue { applyBadge() } }
  }
  /// 安全输入挡着只带 ⌥ 的快捷键（HotKeyCenter.onSecureInputChange）：右下角橙色小锁（压过暂停角标），悬停说是谁开着、怎么关
  var secureInput: HotKeyCenter.SecureInputBlock? {
    didSet { if secureInput != oldValue { applyBadge() } }
  }
  /// 在状态屏里（issue #60 B5，不遮屏时屏幕上看得到菜单栏）：右下角状态屏家族色的小圆点（压过暂停角标，让小锁），
  /// 悬停写怎么退出（StatusScreen.exitWording）；不在 nil
  var statusScreenExit: String? {
    didSet { if statusScreenExit != oldValue { applyBadge() } }
  }
  private var statusScreenOn: Bool { statusScreenExit != nil }
  /// 自己打开了菜单栏收纳的演示模式（截图、投屏时自动开的不算，不然截图里就有它）：右下角小圆点，悬停说一声
  var presenting = false {
    didSet { if presenting != oldValue { applyBadge() } }
  }
  /// 排着粘贴队列（AppDelegate+PasteQueue 设）：「2 / 5」写进悬停提示、剩几条（含剪贴板里这一条）画在角标上；nil = 没在排队
  var pasteQueue: (position: String, remaining: Int)? {
    didSet {
      queueBadge.text = pasteQueue.map { String($0.remaining) } ?? ""
      applyBadge()
    }
  }

  /// 图标样式（设置 › 通用 › 菜单栏「图标样式」）：单色 = 角色剪影模板图（跟着菜单栏深浅反色，默认）；彩色 = App 图标的主体
  /// （不反色，菜单打开时的高亮上也保持原色）
  enum IconStyle: String, CaseIterable, Identifiable {
    case template, color

    var id: String { rawValue }

    /// 偏好值 → 样式；没存过、存了认不得的值都算单色
    init(pref: String?) { self = pref.flatMap(Self.init(rawValue:)) ?? .template }

    var title: String { self == .template ? String(localized: "单色") : String(localized: "彩色") }

    /// 菜单栏上的图（设置页分段里的小预览也用它）
    var image: NSImage { self == .template ? StatusItem.templateIcon : StatusItem.colorIcon }
  }

  static let templateIcon: NSImage = {
    let image = NSImage(named: "StatusIcon") ?? NSImage(size: NSSize(width: 22, height: 16))
    image.isTemplate = true
    image.accessibilityDescription = "Kitty Tools"
    return image
  }()

  /// 彩色 = 平面 App 图标的主体（资源里的 ColorIcon16：brand-icons.swift 从 1024 px 那张裁掉四周留白、按主体外形去掉
  /// 底角的烘焙阴影，预先画成 16 pt 的 @1x / @2x；不用 16 / 32 px 手调简化版）。16 pt 高，和单色剪影的视觉高度一样；按钮仍是
  /// squareLength，换样式宽度不跳。不从 NSApp.applicationIconImage 现画（2026-11-24 美化 V6）：26 起它是系统按图标风格
  /// （深色 / 着色 / 透明）渲的分层图标，菜单栏上的彩色图标不该跟着程序坞的风格变色
  static let colorIcon: NSImage = {
    let image = NSImage(named: "ColorIcon16") ?? NSImage(size: NSSize(width: 16, height: 16))
    image.accessibilityDescription = "Kitty Tools"
    return image
  }()

  override init() {
    super.init()
    item.button?.wantsLayer = true
    menu.delegate = self
    item.button?.target = self
    item.button?.action = #selector(clicked)
    item.button?.sendAction(on: [.leftMouseUp, .rightMouseUp])
    #if compiler(>=6.4)
      if #available(macOS 27, *) { item.expandedInterfaceDelegate = self }
    #endif
    // 读屏用户按不出右键 / ⌃点：菜单另给一个自定义动作（U12①）
    applyAccessibility()
    applyPrefs()
    // 设置 › 通用改了立刻生效（@AppStorage 写的就是 standard）；别的偏好变了也会来，没变的不碰
    NotificationCenter.default.addObserver(
      forName: UserDefaults.didChangeNotification, object: UserDefaults.standard, queue: .main
    ) { [weak self] _ in
      MainActor.assumeIsolated { self?.applyPrefs() }
    }
  }

  /// 按偏好显示 / 隐藏、换样式：启动时（AppDelegate 已 registerDefaults）和偏好一变都调。
  /// behavior 没有 .removalAllowed：按住 ⌘ 只能挪位置、拖不出菜单栏，isVisible 只有这里改，不用反过来同步回偏好
  private func applyPrefs() {
    // 防重入：isVisible 的 setter 会先把自己的 autosave 键（NSStatusItem Visible Item-N）写进 standard、同步发出
    // didChangeNotification，这时 isVisible 还没变成新值，上面的「没变不碰」拦不住，会无限递归到栈溢出
    // （2026-09-29 用户切换「在菜单栏显示图标」时崩溃，macOS 15.7.7）
    guard !isApplying else { return }
    isApplying = true
    defer { isApplying = false }
    let defaults = UserDefaults.standard
    let visible = defaults.bool(forKey: Prefs.statusItemVisible)
    if item.isVisible != visible {
      // 藏起来时系统会把它记的位置一起删掉：再露出来就排到最左，15–26 上菜单栏收纳的竖线跟着它挪过去，收起的全露出来了。
      // 藏之前记下、藏完写回；早就丢了的露出来时摆最右。存着的在别的图标增减之后就不对了，15–26 上照它此刻实际在哪
      let key = MenuBarTidy.positionKey(item.autosaveName)
      let actual = MenuBarTidy.usesDividers ? iconFrame.flatMap(MenuBarTidy.spot) : nil
      let spot = actual ?? defaults.object(forKey: key) as? Double
      if visible { MenuBarTidy.seatRightmost(item.autosaveName) }
      item.isVisible = visible
      if !visible, let spot { defaults.set(spot, forKey: key) }
    }
    // 强调色在设置里换了：圆点跟着重画
    badge.needsDisplay = true
    let style = IconStyle(pref: defaults.string(forKey: Prefs.statusItemStyle))
    guard style != self.style else { return }
    self.style = style
    applyImage()
  }

  /// 按钮上的图：猫；有小箭头时左边加一格箭头（单色时整张是模板图、跟着菜单栏反色；彩色时箭头取正文色、跟着菜单栏深浅）
  private func applyImage() {
    guard let button = item.button else { return }
    let icon = (style ?? .template).image
    button.image = arrow.map { Self.arrowImage(icon: icon, collapsed: $0.collapsed) } ?? icon
    // 有小箭头时按图宽；只在变了时设（设长度会让系统重排菜单栏）
    let length = arrow == nil ? NSStatusItem.squareLength : NSStatusItem.variableLength
    if item.length != length { item.length = length }
    applyAccessibility()
    applyBadge()
  }

  /// 小箭头 + 猫画成一张（画图的闭包可能不在主线程调，只用传进来的值；彩色时箭头的颜色画的那一刻按外观取）
  nonisolated static func arrowImage(icon: NSImage, collapsed: Bool) -> NSImage {
    let config = NSImage.SymbolConfiguration(pointSize: 11, weight: .semibold)
    let chevron =
      NSImage(
        systemSymbolName: collapsed ? "chevron.left" : "chevron.right",
        accessibilityDescription: nil)?
      .withSymbolConfiguration(config) ?? NSImage()
    let template = icon.isTemplate
    let size = NSSize(
      width: arrowWidth + arrowGap + icon.size.width,
      height: max(icon.size.height, chevron.size.height))
    let image = NSImage(size: size, flipped: false) { rect in
      let mark = NSRect(
        x: (arrowWidth - chevron.size.width) / 2, y: (rect.height - chevron.size.height) / 2,
        width: chevron.size.width, height: chevron.size.height)
      if template {
        chevron.draw(in: mark)
      } else {
        // 彩色的猫不是模板图，整张不能交给系统反色：箭头自己按此刻的外观上色
        let tinted = NSImage(size: chevron.size, flipped: false) { inner in
          chevron.draw(in: inner)
          NSColor.labelColor.set()
          inner.fill(using: .sourceAtop)
          return true
        }
        tinted.draw(in: mark)
      }
      icon.draw(
        in: NSRect(
          x: arrowWidth + arrowGap, y: (rect.height - icon.size.height) / 2,
          width: icon.size.width, height: icon.size.height))
      return true
    }
    image.isTemplate = template
    image.accessibilityDescription = "Kitty Tools"
    return image
  }

  /// 按钮里猫占的那一块（角标贴着它）：没有小箭头时就是整个按钮
  private func iconArea(_ button: NSStatusBarButton) -> NSRect {
    guard arrow != nil, let size = button.image?.size else { return button.bounds }
    let iconWidth = size.width - Self.arrowWidth - Self.arrowGap
    return NSRect(
      x: button.bounds.midX + size.width / 2 - iconWidth, y: button.bounds.minY, width: iconWidth,
      height: button.bounds.height)
  }

  /// 按钮里的这一点落在小箭头那一块上（纯函数，单测）：图居中摆，箭头那一格往右再多算一半的间隔；左边的留白也算箭头
  static func hitsArrow(x: CGFloat, bounds: NSRect, imageWidth: CGFloat) -> Bool {
    x < bounds.midX - imageWidth / 2 + arrowWidth + arrowGap / 2
  }

  /// 这一下点在小箭头上：当前事件是这个按钮上的鼠标事件就看它，不是（27 的菜单栏在进程外、读屏）看此刻指针在哪
  private func clickHitsArrow(_ event: NSEvent?) -> Bool {
    guard arrow != nil, let button = item.button, let window = button.window,
      let width = button.image?.size.width
    else { return false }
    let inWindow: NSPoint
    let shift = Self.shift(from: window)
    if let event, event.window === window, shift == .zero,
      [.leftMouseUp, .leftMouseDown, .rightMouseUp, .rightMouseDown].contains(event.type)
    {
      inWindow = event.locationInWindow
    } else {
      var pointer = NSEvent.mouseLocation
      pointer.x -= shift.width
      pointer.y -= shift.height
      // 27.3 的图标窗口只有 24 高、在刘海屏 38 高的菜单栏里居中（menuTop）：点在上下那几点也是点它
      guard window.frame.insetBy(dx: -1, dy: -12).contains(pointer) else { return false }
      inWindow = window.convertPoint(fromScreen: pointer)
    }
    let local = button.convert(inWindow, from: nil)
    return Self.hitsArrow(x: local.x, bounds: button.bounds, imageWidth: width)
  }

  /// 读屏：有小箭头时多两个自定义动作（展开 / 收起、它的菜单）
  private func applyAccessibility() {
    var actions = [
      NSAccessibilityCustomAction(name: String(localized: "显示菜单")) { [weak self] in
        self?.showMenu()
        return true
      }
    ]
    if let arrow {
      actions.append(
        NSAccessibilityCustomAction(
          name: arrow.collapsed ? String(localized: "显示收起的图标") : String(localized: "收起菜单栏图标")
        ) { [weak self] in
          self?.arrowClicked(false)
          return true
        })
    }
    item.button?.setAccessibilityCustomActions(actions)
  }

  /// 小箭头在屏幕上的那一块（菜单栏收纳的面板挂在它下面）；没有小箭头、图标藏着时 nil
  var arrowFrame: NSRect? {
    guard arrow != nil, item.isVisible, item.placedFrame != nil, let button = item.button,
      let window = button.window, let width = button.image?.size.width
    else { return nil }
    let local = NSRect(
      x: button.bounds.midX - width / 2, y: button.bounds.minY, width: Self.arrowWidth,
      height: button.bounds.height)
    return window.convertToScreen(button.convert(local, to: nil))
  }

  /// 菜单栏收纳的右键菜单从小箭头下面弹
  func popArrowMenu(_ menu: NSMenu) {
    guard let button = item.button, let width = button.image?.size.width,
      let origin = menuOrigin(x: button.bounds.midX - width / 2)
    else { return }
    menu.popUp(positioning: nil, at: origin, in: button)
  }

  /// 菜单的左上角（按钮坐标）：按钮里横坐标 x 那一点，竖着在菜单栏下沿往下 5 pt（menuTop）
  private func menuOrigin(x: CGFloat) -> NSPoint? {
    guard let button = item.button, let window = button.window,
      let point = Self.menuPoint(under: button, x: x)
    else { return nil }
    return button.convert(window.convertPoint(fromScreen: point), from: nil)
  }

  /// 同上，屏幕坐标（单独的小箭头也用它）。点的是另一块屏上的那一份就开在那块屏上
  static func menuPoint(under button: NSStatusBarButton, x: CGFloat) -> NSPoint? {
    guard let window = button.window else { return nil }
    let shift = shift(from: window)
    let here = shift == .zero ? nil : NSScreen.containing(NSEvent.mouseLocation)
    guard let screen = here ?? window.screen ?? NSScreen.main else { return nil }
    let left = window.convertPoint(toScreen: button.convert(NSPoint(x: x, y: 0), to: nil)).x
    let top = menuTop(
      icon: window.frame.offsetBy(dx: shift.width, dy: shift.height), screen: screen.frame,
      visible: screen.visibleFrame, safeTop: screen.safeAreaInsets.top)
    return NSPoint(x: left + shift.width, y: top)
  }

  /// 27 上每块屏各画一份图标，右键另一块屏上的那份，系统给的窗口还在原来那块屏（2026-12-14 双屏实测；Thaw #1137）：指针在哪块屏的
  /// 菜单栏上，就把窗口挪过去算——菜单栏图标都从右边排起，离屏幕右上角一样远。同一块屏、指针不在菜单栏上（读屏）是零
  private static func shift(from window: NSWindow) -> CGSize {
    let pointer = NSEvent.mouseLocation
    guard let home = window.screen?.frame, let here = NSScreen.containing(pointer)?.frame,
      here != home, pointer.y > here.maxY - 44
    else { return .zero }
    return CGSize(width: here.maxX - home.maxX, height: here.maxY - home.maxY)
  }

  /// 菜单顶（屏幕坐标，纯函数配单测）：图标下沿、菜单栏可见区的上沿、刘海的安全区下沿取最低的，再往下 5 pt。
  /// 只按图标下沿不够（2026-12-21 用户截图：菜单顶上一个「^」、第一项「剪贴板历史」藏在里面，指针移上去菜单才往下挪）：
  /// macOS 27.3 的图标窗口只有 24 高、在 38 高的刘海屏菜单栏里上下居中（辅助功能读到离屏幕顶 7），下沿往下 5 还在菜单栏里，
  /// 系统不让菜单盖住菜单栏，就把插进去的那截收进滚动箭头。菜单栏自动隐藏时可见区一直到屏幕顶，刘海屏靠安全区兜
  static func menuTop(icon: NSRect, screen: NSRect, visible: NSRect, safeTop: CGFloat) -> CGFloat {
    min(icon.minY, visible.maxY, screen.maxY - safeTop) - 5
  }

  /// 系统给这个图标记位置用的名字（没设过时系统自己起的，如 Item-0；15–26 上菜单栏收纳按它读 Kitty 图标的位置）
  var autosaveName: String { item.autosaveName }

  /// 小箭头的提示。27 上收起、展开是同一句：那边每改一次提示，它可能粘在屏幕上、跳到指针那儿（别家实测），而点完指针正停在箭头上
  static func arrowTip(collapsed: Bool, symbol: Bool) -> String {
    if #available(macOS 27, *) {
      return String(localized: "显示或收起菜单栏图标（⌥ 点：查看始终隐藏的图标）")
    }
    return switch (collapsed, symbol) {
    case (true, true): String(localized: "‹ 显示收起的图标（⌥ 点：查看始终隐藏的图标）")
    case (true, false): String(localized: "显示收起的图标（⌥ 点：查看始终隐藏的图标）")
    case (false, true): String(localized: "› 收起菜单栏图标")
    case (false, false): String(localized: "收起菜单栏图标")
    }
  }

  /// 圆点贴在图标的右上角、暂停角标 / 小锁贴在右下角（两种图标大小不一样，换样式时跟着挪；有小箭头时贴着猫）。不做出场动画：后台查到新版本的那一刻没人在看
  private func applyBadge() {
    guard let button = item.button else { return }
    let tips = [
      secureInput.map {
        [$0.summary, $0.keys, $0.advice].compactMap(\.self).joined(separator: "\n")
      },
      updateVersion.map { String(localized: "有新版本 \($0)") },
      pasteQueue.map { String(localized: "粘贴队列 \($0.position)") },
      clipboardPaused ? String(localized: "已暂停记录剪贴板") : nil,
      statusScreenExit,
      presenting ? String(localized: "演示模式开着") : nil,
      arrow.map { Self.arrowTip(collapsed: $0.collapsed, symbol: true) },
    ].compactMap(\.self)
    let tip = tips.isEmpty ? nil : tips.joined(separator: "\n")
    if button.toolTip != tip { button.toolTip = tip }
    let icon = (style ?? .template).image.size as NSSize?
    let area = iconArea(button)
    let corner = Self.corner(
      lock: secureInput != nil, statusScreen: statusScreenOn, presenting: presenting,
      queue: pasteQueue != nil, paused: clipboardPaused)
    for (view, shown, frame) in [
      (badge, updateVersion != nil, Self.badgeFrame),
      (pauseBadge, corner == .paused, Self.pauseFrame),
      (queueBadge, corner == .queue, Self.pauseFrame),
      (statusBadge, corner == .statusScreen, Self.pauseFrame),
      (presentBadge, corner == .presenting, Self.pauseFrame),
      (lockBadge, corner == .lock, Self.pauseFrame),
    ] {
      guard shown, let icon else {
        view.removeFromSuperview()
        continue
      }
      view.frame = frame(icon, area, button.isFlipped)
      if view.superview == nil { button.addSubview(view) }
    }
  }

  /// 右下角露哪一个（纯函数，单测；先后见文件头）：nil = 都不露
  static func corner(
    lock: Bool, statusScreen: Bool, presenting: Bool = false, queue: Bool, paused: Bool
  ) -> BadgeDot.Kind? {
    lock
      ? .lock
      : statusScreen
        ? .statusScreen : presenting ? .presenting : queue ? .queue : paused ? .paused : nil
  }

  /// 圆点的位置（纯函数，单测）：直径 6，圆心压在居中的图标的右上角往里 1 pt，不出按钮
  static func badgeFrame(icon: NSSize, in bounds: NSRect, flipped: Bool) -> NSRect {
    let side: CGFloat = 6
    let x = min(bounds.midX + icon.width / 2 - side / 2 - 1, bounds.maxX - side)
    let top = max(bounds.midY - icon.height / 2 - side / 2 + 1, bounds.minY)
    let bottom = min(bounds.midY + icon.height / 2 - side / 2 - 1, bounds.maxY - side)
    return NSRect(x: x, y: flipped ? top : bottom, width: side, height: side)
  }

  /// 暂停角标、小锁的位置（纯函数，单测）：直径 9，圆心压在图标的右下角往里 1 pt，不出按钮
  static func pauseFrame(icon: NSSize, in bounds: NSRect, flipped: Bool) -> NSRect {
    let side: CGFloat = 9
    let x = min(bounds.midX + icon.width / 2 - side / 2 - 1, bounds.maxX - side)
    let top = max(bounds.midY - icon.height / 2 - side / 2 + 1, bounds.minY)
    let bottom = min(bounds.midY + icon.height / 2 - side / 2 - 1, bounds.maxY - side)
    return NSRect(x: x, y: flipped ? bottom : top, width: side, height: side)
  }

  func menuNeedsUpdate(_ menu: NSMenu) {
    // 子菜单也挂着这个代理（下面换高亮的图），它们是跟着整个菜单一起建的，不在这里重建
    guard menu === self.menu else { return }
    menu.removeAllItems()
    Self.menuImages = [:]
    buildMenu(menu)
    func adopt(_ menu: NSMenu) {
      for case let submenu? in menu.items.map(\.submenu) {
        submenu.delegate = self
        adopt(submenu)
      }
    }
    adopt(menu)
  }

  /// 换了高亮、图还没跟上的那几层菜单，和各层最后一次说要高亮的那一项（等 settleNow）
  private var unsettled: [(menu: NSMenu, item: NSMenuItem?)] = []
  /// 高亮在一行上停多久才换图。ponytail: 拍脑袋的 60 ms（快速划过时一行只停十几到几十毫秒），26 上手测再调
  private static let settleDelay: TimeInterval = 0.06

  /// 高亮的那一行图标换成白色模板图、离开的换回家族色（第五轮体检 A4④），**停稳了再换**（2026-12-09，用户报 macOS 26 上
  /// 快速上下划时高亮跟不上）：改 item.image 会让开着的菜单把那一项重排重画，原来每过一行就改两张；现在这里只记下哪一层要高亮哪一项，
  /// 高亮在一行上停够 settleDelay 才换，快速划过时一张图都不改。延时挂在 common 模式里，菜单跟踪时照样到点
  func menu(_ menu: NSMenu, willHighlight item: NSMenuItem?) {
    unsettled.removeAll { $0.menu === menu }
    unsettled.append((menu, item))
    NSObject.cancelPreviousPerformRequests(
      withTarget: self, selector: #selector(settleNow), object: nil)
    perform(#selector(settleNow), with: nil, afterDelay: Self.settleDelay, inModes: [.common])
  }

  /// 到点时各层照最后一次 willHighlight 说的那一项换（不读 highlightedItem：只认系统明说的）
  @objc private func settleNow() {
    for (menu, item) in unsettled { Self.settle(menu, highlighted: item) }
    unsettled = []
  }

  /// 收起时这一层全换回彩色（子菜单收起时不一定先收到 willHighlight(nil)），还没到点的也不再换（不然收起后又换上模板图）
  func menuDidClose(_ menu: NSMenu) {
    unsettled.removeAll { $0.menu === menu }
    Self.settle(menu, highlighted: nil)
  }

  /// 这一层里高亮着的那一项换成模板图，别的都换回彩色（单测）
  static func settle(_ menu: NSMenu, highlighted: NSMenuItem?) {
    for item in menu.items { highlight(item, item === highlighted) }
  }

  /// 菜单栏菜单里家族色的图标在高亮时换成模板图（第五轮体检 A4④）：系统的高亮是强调色的底、字反白，家族色的符号在上面
  /// 几乎看不见（剪贴板是系统蓝，默认的蓝色高亮上整个没了）；模板图跟着字一起反白。NSMenuItem 没有「高亮时的图」，
  /// 由菜单的代理在高亮停稳后换（settle）。
  /// 记的是 addAction 放上去的两张图（彩色、模板），按菜单项认；每次重建菜单时清空。只换之后没被换掉的那张
  /// （状态屏的状态行换成了表情，不动）
  static var menuImages: [ObjectIdentifier: (colored: NSImage?, plain: NSImage)] = [:]

  static func highlight(_ item: NSMenuItem, _ highlighted: Bool) {
    guard let pair = menuImages[ObjectIdentifier(item)] else { return }
    if highlighted, item.image === pair.colored {
      item.image = pair.plain
    } else if !highlighted, item.image === pair.plain {
      item.image = pair.colored
    }
  }

  /// 图标在屏幕上的位置（藏着、刚建好还没摆上时 nil）
  var iconFrame: NSRect? { item.isVisible ? item.placedFrame : nil }

  /// 这一下点在图标上、由图标自己处理（主界面不当成点了外面）：只在 15–26——那里再点一下图标，按钮的动作负责收起；
  /// 27 上系统不把这一下交给我们，得让主界面当成点了外面收起
  func ownsClick(at point: NSPoint) -> Bool {
    #if compiler(>=6.4)
      if #available(macOS 27, *) { return false }
    #endif
    // 指针顶到屏幕最上沿时 y == maxY，contains 不算它
    return iconFrame.map { NSMouseInRect(point, $0, false) } == true
  }

  /// 按钮的动作：右键、⌃点弹菜单；15–26 的左键开 / 收主界面（27 上左键走 expandedInterfaceDelegate，到不了这里）
  @objc private func clicked() {
    let event = NSApp.currentEvent
    if clickHitsArrow(event) {
      closeHome()
      if Self.showsMenu(event) { return arrowMenu() }
      return arrowClicked((event?.modifierFlags ?? NSEvent.modifierFlags).contains(.option))
    }
    if Self.showsMenu(event) { return showMenu() }
    // 27 上左键归 expandedInterfaceDelegate：哪天也送到这里来，别开两次
    #if compiler(>=6.4)
      if #available(macOS 27, *) { return }
    #endif
    if prefersMenu() { return showMenu() }
    if homeIsOpen() { closeHome() } else { expand() }
  }

  /// 这一下是要菜单（U12①）：当前事件现取，此刻的鼠标键和修饰键是退路
  private static func showsMenu(_ event: NSEvent?) -> Bool {
    showsMenu(
      type: event?.type, flags: event?.modifierFlags ?? [],
      pressedButtons: NSEvent.pressedMouseButtons, held: NSEvent.modifierFlags)
  }

  /// 这一下是要菜单（纯函数，U12①）：当前事件是鼠标事件时——右键，或者左键点、带着 ⌃。读屏「按下」、键盘导航到图标时
  /// 当前事件是按键（读屏的组合键里就有 ⌃），不能当成 ⌃点。当前事件不是鼠标事件时（macOS 27 的菜单栏在进程外，系统叫开
  /// 展开界面时可能拿不到那一下点击）退到「此刻鼠标键按着、⌃ 也按着」
  static func showsMenu(
    type: NSEvent.EventType?, flags: NSEvent.ModifierFlags, pressedButtons: Int,
    held: NSEvent.ModifierFlags
  ) -> Bool {
    switch type {
    case .rightMouseDown, .rightMouseUp: true
    case .leftMouseDown, .leftMouseUp: flags.contains(.control)
    default: pressedButtons != 0 && held.contains(.control)
    }
  }

  private func expand() {
    guard let frame = iconFrame else { return }
    openHome(frame)
    item.button?.highlight(true)
  }

  /// 主界面收起了（点外面、Esc、点了格子、程序收起都算）：撤掉图标的高亮；27 上告诉系统这次展开结束了
  func homeDidClose() {
    item.button?.highlight(false)
    #if compiler(>=6.4)
      if #available(macOS 27, *) { item.expandedInterfaceSession?.cancel() }
    #endif
  }

  /// 菜单从按钮上直接弹（菜单项打开前在 menuNeedsUpdate 里现建）；主界面开着就先收起
  private func showMenu() {
    guard let button = item.button, let origin = menuOrigin(x: 0) else { return }
    closeHome()
    button.highlight(true)
    menu.popUp(positioning: nil, at: origin, in: button)
    button.highlight(false)
  }

  /// 刘海岛的语气变了：进行中 → 呼吸；成功 → 停下呼吸、弹一下；其它（含收起）→ 停下
  func reflect(_ tone: Island.Tone?) {
    setWorking(tone == .progress)
    if tone == .success { pop() }
  }

  /// 主动完成一件事：图标以中心放大到 1.2 倍再弹回（pop 曲线）。按中心缩放用整矩阵：
  /// 平移 + 缩放的矩阵元素对缩放倍数是线性的，逐元素插值就等于中心缩放
  func pop() {
    guard !Style.reduceMotion, let button = item.button, let layer = button.layer,
      let spring = Style.Motion.pop.caAnimation(keyPath: "transform") as? CABasicAnimation
    else { return }
    let center = CGPoint(x: button.bounds.midX, y: button.bounds.midY)
    var grown = CATransform3DMakeTranslation(center.x, center.y, 0)
    grown = CATransform3DScale(grown, 1.2, 1.2, 1)
    grown = CATransform3DTranslate(grown, -center.x, -center.y, 0)
    spring.fromValue = NSValue(caTransform3D: grown)
    spring.toValue = NSValue(caTransform3D: CATransform3DIdentity)
    layer.add(spring, forKey: "pop")
  }

  /// 长任务期间呼吸（ambient，结束立刻移除）
  private func setWorking(_ working: Bool) {
    guard working != isWorking, let layer = item.button?.layer else { return }
    isWorking = working
    guard working, !Style.reduceMotion else { return layer.removeAnimation(forKey: "breathe") }
    let breathe = CABasicAnimation(keyPath: "opacity")
    breathe.fromValue = 1
    breathe.toValue = 0.45
    breathe.duration = Style.Beat.breathe
    breathe.autoreverses = true
    breathe.repeatCount = .infinity
    breathe.timingFunction = CAMediaTimingFunction(name: .easeInEaseOut)
    layer.add(breathe, forKey: "breathe")
  }
}

#if compiler(>=6.4)
  @available(macOS 27, *)
  extension StatusItem: NSStatusItemExpandedInterfaceDelegate {
    /// 系统叫开（左键、键盘导航到图标）：开主界面。⌃点系统也当左键开，可按钮同时还收到一次右键（菜单从那里弹）——不开。
    /// 只认鼠标点击时带的 ⌃（U12①：原来看的是全局修饰键，读屏、键盘导航按着 ⌃ 时主界面一直开不出来；菜单栏在进程外，
    /// 当前事件可能不是那一下点击，那就看此刻鼠标键和 ⌃ 是不是都按着）
    func statusItem(
      _ statusItem: NSStatusItem,
      didBegin expandedInterfaceSession: NSStatusItemExpandedInterfaceSession
    ) {
      // 点在小箭头上（指针此刻在左边那一块）：收掉系统的展开，交给菜单栏收纳
      if clickHitsArrow(NSApp.currentEvent) {
        expandedInterfaceSession.cancel()
        if Self.showsMenu(NSApp.currentEvent) { return arrowMenu() }
        return arrowClicked(NSEvent.modifierFlags.contains(.option))
      }
      if Self.showsMenu(NSApp.currentEvent) { return expandedInterfaceSession.cancel() }
      // 在状态屏里：左键也出菜单（收掉系统的展开，自己从按钮上弹）
      if prefersMenu() {
        expandedInterfaceSession.cancel()
        return showMenu()
      }
      expand()
    }

    /// 系统叫收（别的菜单栏菜单接手了、键盘导航走开了）
    func statusItemDidEndExpandedInterfaceSession(_ statusItem: NSStatusItem, animated: Bool) {
      closeHome()
    }
  }
#endif

/// 菜单栏图标上的角标，在 draw 里取色，跟着菜单栏的深浅和设置里的强调色走（截图自检直接摆它）
final class BadgeDot: NSView {
  enum Kind {
    /// 有新版本：强调色实心小圆点（现在该操作的东西）
    case update
    /// 暂停记录剪贴板：灰底白色两竖（X13）
    case paused
    /// 安全输入挡着快捷键：橙底白色小锁（警示色，同主界面那行橙字）
    case lock
    /// 在状态屏里：状态屏家族色（棕）底白色举手
    case statusScreen
    /// 自己打开了演示模式：菜单栏收纳家族色底白色划掉的眼睛
    case presenting
    /// 排着粘贴队列：剪贴板家族色（蓝）底白色数字，剩几条（第七轮体检 N9）
    case queue
  }

  private let kind: Kind
  /// queue 画的字（剩几条）
  var text = "" {
    didSet { if text != oldValue { needsDisplay = true } }
  }

  init(_ kind: Kind) {
    self.kind = kind
    super.init(frame: .zero)
    wantsLayer = true
  }

  required init?(coder: NSCoder) { fatalError("init(coder:) has not been implemented") }

  override func draw(_ dirtyRect: NSRect) {
    switch kind {
    case .update:
      NSColor(Style.brand).setFill()
      NSBezierPath(ovalIn: bounds).fill()
    case .lock: drawSymbol("lock.fill", on: .systemOrange)
    case .statusScreen: drawSymbol("hand.raised.fill", on: NSColor(Style.Family.statusScreen))
    case .presenting: drawSymbol("eye.slash.fill", on: NSColor(Style.Family.menuBarTidy))
    case .paused:
      drawPause()
    case .queue:
      drawCount()
    }
  }

  private func drawSymbol(_ name: String, on color: NSColor) {
    color.setFill()
    NSBezierPath(ovalIn: bounds).fill()
    let config = NSImage.SymbolConfiguration(pointSize: bounds.height * 0.55, weight: .bold)
      .applying(.init(paletteColors: [.white]))
    guard
      let symbol = NSImage(systemSymbolName: name, accessibilityDescription: nil)?
        .withSymbolConfiguration(config)
    else { return }
    let size = symbol.size
    symbol.draw(
      in: NSRect(
        x: bounds.midX - size.width / 2, y: bounds.midY - size.height / 2, width: size.width,
        height: size.height))
  }

  /// 剩几条：一位数 7 pt 粗体，两位数缩小到放得进 9 pt 的圆；超过 99 写 99（几乎不会排这么多）
  private func drawCount() {
    NSColor(Style.Family.clipboard).setFill()
    NSBezierPath(ovalIn: bounds).fill()
    let digits = text.count > 2 ? "99" : text
    let size = bounds.height * (digits.count > 1 ? 0.62 : 0.8)
    let string = NSAttributedString(
      string: digits,
      attributes: [
        .font: NSFont.monospacedDigitSystemFont(ofSize: size, weight: .bold),
        .foregroundColor: NSColor.white,
      ])
    let measured = string.size()
    string.draw(
      at: NSPoint(x: bounds.midX - measured.width / 2, y: bounds.midY - measured.height / 2))
  }

  private func drawPause() {
    NSColor.systemGray.setFill()
    NSBezierPath(ovalIn: bounds).fill()
    NSColor.white.setFill()
    let bar = NSSize(width: max(1, bounds.width * 0.16), height: bounds.height * 0.46)
    for offset in [-0.13, 0.13] {
      NSBezierPath(
        rect: NSRect(
          x: bounds.midX + bounds.width * offset - bar.width / 2, y: bounds.midY - bar.height / 2,
          width: bar.width, height: bar.height)
      ).fill()
    }
  }

  /// 点在圆点上照常点到图标（开菜单）
  override func hitTest(_ point: NSPoint) -> NSView? { nil }
}

/// 菜单栏里不对应全局热键的项（体检 A26）：启动器的内置动作和菜单栏同一份标题、符号、家族色和位置（同名同序）。
/// rawValue 是启动器使用记录里的 id（改了会丢记录）；「快捷键速查表」只在启动器里。「退出」两边都有（第 9 批 M1：
/// 菜单栏图标可以隐藏，那时只剩启动器能退出）
enum MenuExtra: String, CaseIterable {
  case pauseClipboard = "pause-clipboard"
  /// 第七轮体检 U6：下一次复制不记
  case skipNextCopy = "skip-next-copy"
  case copyToTranslate
  case pinsToggle = "pins-toggle"
  case pinsClose = "pins-close"
  /// 第七轮体检 N9：排着粘贴队列时
  case stopPasteQueue = "stop-paste-queue"
  /// 日志两项（2026-12-14 日志方案 C1）：只在启动器里（菜单栏菜单不加：右键菜单瘦身），设置 › 关于 也有；
  /// 排在「检查更新」「退出」前面（退出永远是最后一条）
  case settings, shortcuts, about, logs, diagnostics, updates, quit

  /// 接在哪一节的末尾（那一节里有这个热键动作）；nil = 最后的设置那一节
  var section: HotKeyAction? {
    switch self {
    case .pauseClipboard, .skipNextCopy, .stopPasteQueue: .clipboard
    case .copyToTranslate: .selectionTranslate
    case .pinsToggle, .pinsClose: .screenshot
    case .settings, .shortcuts, .about, .updates, .quit, .logs, .diagnostics: nil
    }
  }

  /// 菜单里的标题（打开窗口的按菜单习惯带「…」，启动器里去掉）；pinsHidden：钉图藏着时写「显示全部钉图」
  func title(pinsHidden: Bool = false) -> String {
    String(localized: titleResource(pinsHidden: pinsHidden))
  }

  func titleResource(pinsHidden: Bool = false) -> LocalizedStringResource {
    switch self {
    case .pauseClipboard: "暂停记录剪贴板"
    case .skipNextCopy: "忽略下一次复制"
    case .copyToTranslate: "复制即译"
    case .pinsToggle: pinsHidden ? "显示全部钉图" : "隐藏全部钉图"
    case .pinsClose: "关闭全部钉图"
    case .stopPasteQueue: "停止粘贴队列"
    case .settings: "设置…"
    case .shortcuts: "快捷键速查表"
    case .about: "关于 Kitty Tools"
    case .updates: "检查更新…"
    case .quit: "退出 Kitty Tools"
    case .logs: "查看日志"
    case .diagnostics: "导出诊断包"
    }
  }

  /// 英文别名（启动器匹配用）
  var alias: String {
    switch self {
    case .pauseClipboard: "Pause Clipboard Recording"
    case .skipNextCopy: "Ignore Next Copy Skip"
    case .copyToTranslate: "Copy to Translate"
    case .pinsToggle: "Show Hide Pins"
    case .pinsClose: "Close Pins"
    case .stopPasteQueue: "Stop Paste Queue"
    case .settings: "Settings Preferences"
    case .shortcuts: "Keyboard Shortcuts"
    case .about: "About"
    case .updates: "Check for Updates"
    case .quit: "Quit Kitty Tools"
    case .logs: "View Logs Log Viewer"
    case .diagnostics: "Export Diagnostics Logs"
    }
  }

  var symbol: String {
    switch self {
    case .pauseClipboard: "pause.circle"
    case .skipNextCopy: "eye.slash"
    case .copyToTranslate: "doc.on.doc"
    case .pinsToggle: "pin"
    case .pinsClose: "pin.slash"
    case .stopPasteQueue: "stop.circle"
    case .settings: "gearshape"
    case .shortcuts: "keyboard"
    case .about: "info.circle"
    case .updates: "arrow.triangle.2.circlepath"
    case .quit: "power"
    case .logs: "doc.text.magnifyingglass"
    case .diagnostics: "archivebox"
    }
  }

  /// 家族色跟着所在那一节（暂停记录算剪贴板、复制即译算翻译、钉图算截图），最后一节是通用灰
  var color: Color { section?.color ?? Style.Family.general }

  /// 这时候有没有这一项：钉图两项要有钉图，检查更新要正式版，「忽略下一次复制」在暂停着时没有意义，「停止粘贴队列」要排着
  func isAvailable(_ state: LauncherItem.ActionState) -> Bool {
    switch self {
    case .pinsToggle, .pinsClose: state.pinsHidden != nil
    case .stopPasteQueue: state.pasteQueue != nil
    case .skipNextCopy: !state.recordingPaused
    case .updates: state.checksUpdates
    default: true
    }
  }

  /// 开关类的状态（菜单里打勾、启动器副标题）；不是开关的 nil
  func isOn(_ state: LauncherItem.ActionState) -> Bool? {
    switch self {
    case .pauseClipboard: state.recordingPaused
    case .skipNextCopy: state.skipsNextCopy
    case .copyToTranslate: state.copyToTranslate
    default: nil
    }
  }
}

extension NSMenu {
  /// 加一项：左边家族色符号；key 为空就不显示快捷键
  @discardableResult
  func addAction(
    _ title: LocalizedStringResource, symbol: String, color: NSColor, key: String = "",
    modifiers: NSEvent.ModifierFlags = .command, run: @escaping () -> Void
  ) -> NSMenuItem {
    let item = NSMenuItem(
      title: String(localized: title), action: #selector(MenuTarget.run), keyEquivalent: key)
    item.target = MenuTarget.shared
    item.representedObject = run
    item.image = NSImage.symbol(symbol)?
      .withSymbolConfiguration(.init(hierarchicalColor: color))
    // 高亮时换上的模板图（StatusItem.highlight）。具名的图是共用的一份：拷一份再改成模板
    if let plain = NSImage.symbol(symbol)?.copy() as? NSImage {
      plain.isTemplate = true
      StatusItem.menuImages[ObjectIdentifier(item)] = (item.image, plain)
    }
    item.keyEquivalentModifierMask = modifiers
    addItem(item)
    return item
  }

  /// 用一份动作表（面板里的 ⌘K 菜单、右键菜单用的同一份 ActionMenu.Item）建系统菜单：分节变了加分隔线、子列表是子菜单、
  /// 能勾选的打勾，不写键位。条目自己带的图**原样画（非模板）**——便签的纸色圆点靠的就是它：SwiftUI 的 Menu、
  /// contextMenu 桥成系统菜单时不带 Label 的图（2026-10-13 真机：工具栏的颜色下拉里没有色点；屏外实测右键菜单也没有），
  /// 自己建的系统菜单 image 是确定有的
  static func of(_ items: [ActionMenu.Item]) -> NSMenu {
    let menu = NSMenu()
    menu.autoenablesItems = false
    for (index, item) in items.enumerated() {
      if index > 0, items[index - 1].section != item.section { menu.addItem(.separator()) }
      let entry = NSMenuItem(title: item.title, action: nil, keyEquivalent: "")
      if let image = item.image {
        image.isTemplate = false
        entry.image = image
      }
      if let checked = item.isChecked { entry.state = checked ? .on : .off }
      if let submenu = item.submenu {
        entry.submenu = of(submenu)
      } else {
        entry.action = #selector(MenuTarget.run)
        entry.target = MenuTarget.shared
        entry.representedObject = item.run
      }
      menu.addItem(entry)
    }
    return menu
  }

  /// 从 SwiftUI 的按钮里弹出来（它拿不到自己的 NSView，没法挂在按钮下面）：左上角落在鼠标的位置。
  /// ponytail: 不是下拉的样子（按钮上没有箭头；旁白「按下」时也落在鼠标那儿）。要挂在按钮正下方，
  /// 把那个按钮换成自己的 NSView（NSViewRepresentable 包一个 NSButton，`popUp(positioning:at:in:)` 给它自己）
  func popUpAtPointer() {
    popUp(positioning: nil, at: NSEvent.mouseLocation, in: nil)
  }
}

extension NSStatusItem {
  /// 它的窗口在屏幕上的框；刚建好、系统还没摆它时 nil——26 上头一两秒（开机时更久）原点一直是 (0, 0)（同类工具 26.5.2 实测），
  /// 当真的话会以为分隔线和小箭头叠在一起、把线重摆到最左。27 上没画出来时只有横坐标是 0（同 MenuBarSections.isPlaced）
  var placedFrame: NSRect? {
    guard let frame = button?.window?.frame else { return nil }
    let placed = if #available(macOS 27, *) { frame.minX != 0 } else { frame.origin != .zero }
    return placed ? frame : nil
  }
}

/// 菜单项的 target：点了就跑存在 representedObject 里的闭包（不子类化 NSMenuItem：它的 init 不是主线程隔离的）
private final class MenuTarget: NSObject {
  static let shared = MenuTarget()

  @objc func run(_ sender: NSMenuItem) { (sender.representedObject as? () -> Void)?() }
}

extension HotKey {
  /// NSMenuItem 的 keyEquivalent（小写字符；空格键是空格）
  var menuKeyEquivalent: String? {
    keyEquivalent.map { String($0.character) }
  }

  var modifierFlags: NSEvent.ModifierFlags {
    var flags: NSEvent.ModifierFlags = []
    if modifiers & UInt32(cmdKey) != 0 { flags.insert(.command) }
    if modifiers & UInt32(shiftKey) != 0 { flags.insert(.shift) }
    if modifiers & UInt32(optionKey) != 0 { flags.insert(.option) }
    if modifiers & UInt32(controlKey) != 0 { flags.insert(.control) }
    return flags
  }
}
