// 菜单栏收纳在 macOS 15–26 上的收起办法（PLAN §10「菜单栏收纳」D3）：小箭头左边两条分隔线。
// - 「收起」那条（|）收着时撑到几千点宽，把它左边的图标全推出屏幕；「始终隐藏」那条（‖）在更左边，展开时它撑开、只藏它左边的。
//   用户自己按住 ⌘ 把图标拖到哪段就在哪段（系统按 autosaveName 记位置），我们只管两条线多宽。
// - 公开接口、不要授权，10.13 用到 26 没坏过（Hidden Bar、Ice、Dozer 同一招，宽度照 Hidden Bar：屏宽两倍、500–10,000 点）。
//   27 上撑宽的图标会被系统整个踢出菜单栏（27.0.1 实测 600 点的都不出现），27 用白名单（MenuBarAllowList）。
// - 新建的状态栏项排在最左：小箭头先建、两条线后建，第一次添加时线在所有图标左边、什么都不藏。
// - 这台开发机是 27，这条路只能靠单测和 15 / 26 的真机手测（HANDTEST 菜单栏收纳第 2 批）。

import AppKit

@MainActor final class MenuBarDividers {
  private var hidden: NSStatusItem?
  private var always: NSStatusItem?
  /// 上一次设的宽（一样就不再设：在跑的 App 一变就会来一遍）
  private var applied: [CGFloat?]?
  /// 点线上任何一条：同点小箭头（MenuBarTidy 接）
  var clicked: () -> Void = {}

  var isInstalled: Bool { hidden != nil }

  func install() {
    guard hidden == nil else { return }
    hidden = make(autosave: "kitty.menuBarTidy.hidden", lines: 1)
    always = make(autosave: "kitty.menuBarTidy.alwaysHidden", lines: 2)
  }

  func remove() {
    for item in [hidden, always].compactMap(\.self) { NSStatusBar.system.removeStatusItem(item) }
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
    set(hidden, pushing: lengths.hidden, lines: 1)
    set(always, pushing: lengths.always, lines: 2)
  }

  /// 竖线（|）的右沿（x 和辅助功能的坐标同一根轴）：临时挪出来的图标落在它右边（MenuBarTidy.lend）；线没建 nil
  var lineMaxX: CGFloat? { hidden?.button?.window?.frame.maxX }

  /// 一个图标（辅助功能的坐标，x 和屏幕坐标同一根轴）在哪段：在 ‖ 左边 = 始终隐藏，在 | 左边 = 收起，别的 = 常显。
  /// 量不到线在哪（线没建、在别的屏上）nil
  func section(of frame: CGRect?) -> MenuBarSections.Section? {
    guard let frame, let hiddenLine = hidden?.button?.window?.frame,
      let alwaysLine = always?.button?.window?.frame
    else { return nil }
    if frame.maxX <= alwaysLine.minX + 1 { return .alwaysHidden }
    if frame.maxX <= hiddenLine.minX + 1 { return .hidden }
    return .shown
  }

  private func make(autosave: String, lines: Int) -> NSStatusItem {
    let item = NSStatusBar.system.statusItem(withLength: NSStatusItem.variableLength)
    item.autosaveName = autosave
    item.button?.target = self
    item.button?.action = #selector(dividerClicked)
    item.button?.setAccessibilityLabel(
      lines == 1
        ? String(localized: "菜单栏收纳的分隔线：左边的图标收起")
        : String(localized: "菜单栏收纳的分隔线：左边的图标始终隐藏"))
    set(item, pushing: nil, lines: lines)
    return item
  }

  /// 撑开（push 点宽、不画线）或者露着（画一条 / 两条细线，按内容宽）
  private func set(_ item: NSStatusItem?, pushing push: CGFloat?, lines: Int) {
    guard let item else { return }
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

  @objc private func dividerClicked() { clicked() }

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
