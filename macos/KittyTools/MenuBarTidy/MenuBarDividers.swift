// 菜单栏收纳在 macOS 15–26 上的收起办法（PLAN §10「菜单栏收纳」D3）：Kitty 图标（左边画着小箭头）左边的分隔线。
// - 「收起」那条（|）收着时撑到几千点宽，把它左边的图标全推出屏幕；「始终隐藏」那条（‖）在更左边、要在设置里打开才有（照 Ice
//   默认关），展开时它撑开、只藏它左边的。用户自己按住 ⌘ 把图标拖到哪段就在哪段（系统按 autosaveName 记位置），我们只管线多宽。
// - 第一次添加时竖线摆到 Kitty 图标紧左边（MenuBarTidy.installDividers 建之前写好系统记位置的那个键；照 Ice 它的图标和「隐藏」线挨着）。
// - 公开接口、不要授权，10.13 用到 26 没坏过（Hidden Bar、Ice、Dozer 同一招，宽度照 Hidden Bar：屏宽两倍、500–10,000 点）。
//   27 上撑宽的图标会被系统整个踢出菜单栏（27.0.1 实测 600 点的都不出现），27 用白名单（MenuBarAllowList）。
// - 哪条当 |、哪条当 ‖ 看它们此刻谁在左边，不看建的时候叫什么（settleOrder）：系统会把两条线摆成反的，反了就没有「收起」那一段。
// - 这台开发机是 27，这条路只能靠单测和 15 / 26 的真机手测（HANDTEST 菜单栏收纳第 2 批）。

import AppKit

@MainActor final class MenuBarDividers {
  private var hidden: NSStatusItem?
  private var always: NSStatusItem?
  /// 上一次设的宽（一样就不再设：在跑的 App 一变就会来一遍）
  private var applied: [CGFloat?]?
  /// 上一次真的改宽的时刻
  private(set) var resizedAt = ContinuousClock.now - .seconds(1)
  /// 点线上任何一条：同点小箭头（MenuBarTidy 接）
  /// 点了一条线（always：点的是「始终隐藏」那条 ‖）
  var clicked: (_ always: Bool) -> Void = { _ in }

  var isInstalled: Bool { hidden != nil }
  var hasAlways: Bool { always != nil }

  /// 系统按这两个名字记两条线的位置
  static let hiddenName = "kitty.menuBarTidy.hidden"
  static let alwaysName = "kitty.menuBarTidy.alwaysHidden"

  /// 建缺的线；双线跟着「始终隐藏」开关建 / 拿掉（竖线不动：拿掉再建会丢掉用户拖过的位置）
  func install(always alwaysOn: Bool) {
    if !alwaysOn, let item = always {
      if hidden?.autosaveName == Self.hiddenName {
        NSStatusBar.system.removeStatusItem(item)
        always = nil
        spots?.always = nil
      } else {
        // 对调过角色（settleOrder）：留下的那条记在双线的名下，按 remove 排好的位置用回自己的名字重建
        remove()
      }
      // 不留旧地方：下次打开照第一次那样建在最左，收起的那些还是收起
      UserDefaults.standard.removeObject(forKey: MenuBarTidy.positionKey(Self.alwaysName))
    }
    if hidden == nil { hidden = make(autosave: Self.hiddenName, lines: 1) }
    if alwaysOn, always == nil { always = make(autosave: Self.alwaysName, lines: 2) }
    applied = nil
  }

  /// 两条线左右反了就对调角色：谁在左边谁当 ‖，不去挪、不重建（在菜单栏上看就是两条线换了个画法）。换过 true，之后要再 apply 一遍。
  /// 名字（系统记位置用的）不跟着换，拿掉时按先后写回（remove）
  func settleOrder() -> Bool {
    guard isCrossed else { return false }
    swap(&hidden, &always)
    applied = nil
    return true
  }

  var isCrossed: Bool {
    MenuBarSections.linesCrossed(
      hidden: hiddenFrame, always: alwaysFrame, screens: NSScreen.screens.map(\.frame))
  }

  /// 最近一次停稳时两条线实际在哪（MenuBarSections.linePositions）：拿掉时照它写回
  var spots: (hidden: Double, always: Double?)?

  /// 量一遍两条线实际在哪；没停稳、量不准的留着上一次的
  func measure() {
    guard let applied, isPlaced, isSettled, !isCrossed, let hiddenFrame else { return }
    // 竖线撑开着时它自己多宽量不到：双线那时是细的，图只比竖线宽 2 点（lineImage）
    let thin = applied[0] == nil ? hiddenFrame.width : (alwaysFrame?.width ?? 2) - 2
    guard
      let now = MenuBarSections.linePositions(
        hidden: hiddenFrame, always: alwaysFrame, thin: thin, screens: NSScreen.screens.map(\.frame)
      )
    else { return }
    // 双线这次没量准的留着上一次的
    spots = (now.hidden, always == nil ? nil : now.always ?? spots?.always)
  }

  /// 系统此刻替这两条线存着的位置
  private var stored: (hidden: Double?, always: Double?) {
    func value(_ item: NSStatusItem?, _ name: String) -> Double? {
      UserDefaults.standard.object(forKey: MenuBarTidy.positionKey(item?.autosaveName ?? name))
        as? Double
    }
    return (value(hidden, Self.hiddenName), value(always, Self.alwaysName))
  }

  /// 停下时记一行：两条线、Kitty 图标实际在哪，系统替线存着哪儿（重开后图标跑了段时对着看；− 是没有）
  func logSpots(kitty: Double?) {
    func x(_ value: Double?) -> String { value.map { "\(Int($0))" } ?? "−" }
    let old = stored
    Log.menuBarTidy.info(
      "停下：| 实际 \(x(spots?.hidden))、存着 \(x(old.hidden))；‖ 实际 \(x(spots?.always))、存着 \(x(old.always))；Kitty 实际 \(x(kitty))"
    )
  }

  /// 拿掉两条线。系统拿掉状态栏项时会把它记的位置一起删掉（同类工具的代码里写着要先记下再写回），所以先读出来、拿掉后写回去：
  /// 不然每次退出、移除插件都丢掉用户拖好的位置，下次启动线建在最左、什么都收不起来（2026-12-17 审查）。写回时按角色、排好先后；
  /// 量到过实际位置的写实际的（measure），没量到的才照存的
  func remove() {
    let standard = UserDefaults.standard
    let old = stored
    let kept = MenuBarSections.orderedPositions(
      hidden: spots?.hidden ?? old.hidden, always: spots?.always ?? old.always)
    spots = nil
    for item in [hidden, always].compactMap(\.self) { NSStatusBar.system.removeStatusItem(item) }
    for (name, value) in [(Self.hiddenName, kept.hidden), (Self.alwaysName, kept.always)] {
      if let value { standard.set(value, forKey: MenuBarTidy.positionKey(name)) }
    }
    hidden = nil
    always = nil
    applied = nil
  }

  /// 按收起到哪一步定两条线多宽
  func apply(_ state: MenuBarSections.State) {
    let widest = NSScreen.screens.map(\.frame.width).max() ?? 1440
    let lengths = MenuBarSections.dividerLengths(state, widestScreen: widest)
    guard applied != [lengths.hidden, lengths.always] else { return }
    applied = [lengths.hidden, lengths.always]
    resizedAt = .now
    // 先撑要撑开的那条、再缩另一条：倒过来的话中间有一下两条都是细的，始终隐藏的会闪出来
    if lengths.always != nil { set(always, pushing: lengths.always, lines: 2) }
    set(hidden, pushing: lengths.hidden, lines: 1)
    if lengths.always == nil { set(always, pushing: nil, lines: 2) }
  }

  /// 26 上状态栏项能被 ⌘ 拖出菜单栏，系统记着「不显示」、重启也不回来：插件开着就得有这两条线，拖没了的放回来
  func restoreRemoved() {
    for item in [hidden, always].compactMap(\.self) where !item.isVisible { item.isVisible = true }
  }

  /// 物理窗口编号只在这次布局有效，尚未装上时不能转换负数。
  private func number(_ item: NSStatusItem?) -> CGWindowID? {
    guard let n = item?.button?.window?.windowNumber, n > 0 else { return nil }
    return CGWindowID(exactly: n)
  }

  var hiddenID: CGWindowID? { number(hidden) }
  var alwaysID: CGWindowID? { number(always) }
  var ids: Set<CGWindowID> { Set([hiddenID, alwaysID].compactMap(\.self)) }

  /// 竖线（|）的右沿（x 和辅助功能的坐标同一根轴）：临时挪出来的图标落在它右边（MenuBarTidy.lend）；线没建 nil
  var lineMaxX: CGFloat? { hiddenFrame?.maxX }

  /// 建着的线此刻在哪（屏幕坐标）：自家图标不能在它们左边（MenuBarSections.controlBehind）
  var lineFrames: [CGRect] { [hiddenFrame, alwaysFrame].compactMap(\.self) }
  var hiddenFrame: CGRect? { hidden?.placedFrame }
  var alwaysFrame: CGRect? { always?.placedFrame }

  /// 建着的线都摆上菜单栏了（26 上刚建好要一两秒）
  var isPlaced: Bool { lineFrames.count == [hidden, always].compactMap(\.self).count }
  /// 停稳了：摆上了，改宽也过了 0.6 秒（图标要滑约半秒才到位）。没停稳时读的图标位置和线对不上；一直摆不上的最多等 5 秒
  var isSettled: Bool {
    let since = resizedAt.duration(to: .now)
    return since > .milliseconds(600) && (isPlaced || since > .seconds(5))
  }

  /// 一个图标（辅助功能的坐标，x 和屏幕坐标同一根轴）在哪段（MenuBarSections.section(of:hidden:always:)）。
  /// 量不到线在哪（线没建、在别的屏上）、它自己还没摆上菜单栏 nil
  func section(of frame: CGRect?) -> MenuBarSections.Section? {
    guard let frame, MenuBarSections.isPlaced(frame), let hiddenFrame,
      !MenuBarSections.isElsewhere(frame, from: lineFrames, screens: NSScreen.screens.map(\.frame))
    else { return nil }
    return MenuBarSections.section(of: frame, hidden: hiddenFrame, always: alwaysFrame)
  }

  private func make(autosave: String, lines: Int) -> NSStatusItem {
    let item = NSStatusBar.system.statusItem(withLength: NSStatusItem.variableLength)
    item.autosaveName = autosave
    if !item.isVisible { item.isVisible = true }
    item.button?.target = self
    item.button?.action = #selector(dividerClicked)
    set(item, pushing: nil, lines: lines)
    return item
  }

  /// 撑开（push 点宽、不画线）或者露着（画一条 / 两条细线，按内容宽）
  private func set(_ item: NSStatusItem?, pushing push: CGFloat?, lines: Int) {
    guard let item else { return }
    item.button?.setAccessibilityLabel(
      lines == 1
        ? String(localized: "菜单栏收纳的分隔线：左边的图标收起")
        : String(localized: "菜单栏收纳的分隔线：左边的图标始终隐藏"))
    if let push {
      item.button?.image = nil
      item.length = push
      // 撑开时它占着菜单栏左边一大片：指针在上面移动也要收得到（展开方式的悬停，MenuBarReveal 的本地监听）
      item.button?.window?.acceptsMouseMovedEvents = true
    } else {
      item.button?.image = Self.lineImage(count: lines)
      item.length = NSStatusItem.variableLength
    }
  }

  @objc private func dividerClicked(_ sender: NSStatusBarButton) {
    clicked(always?.button === sender)
  }

  /// 一条或两条竖细线的模板图（跟着菜单栏深浅反色）；画图的闭包可能不在主线程调，只用传进来的数
  nonisolated private static func lineImage(count: Int) -> NSImage {
    let size = NSSize(width: count == 1 ? 7 : 9, height: 16)
    let image = NSImage(size: size, flipped: false) { @Sendable rect in
      NSColor.black.setFill()
      for index in 0..<count {
        let x = (rect.width - CGFloat(count * 2 - 1) * 1.5) / 2 + CGFloat(index) * 3
        NSBezierPath(
          roundedRect: NSRect(x: x, y: 2, width: 1.5, height: rect.height - 4), xRadius: 0.75,
          yRadius: 0.75
        )
        .fill()
      }
      return true
    }
    image.isTemplate = true
    return image
  }
}
