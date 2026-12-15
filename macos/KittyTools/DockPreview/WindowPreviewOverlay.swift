// 窗口切换器的「预览所选窗口」（2026-12-15 加强第 3 批，拍板页 https://claude.ai/artifact/CH6mvPSgZDrQa9mTbeXpFz A5，默认关）：
// 选中的那扇在它原来的位置盖一层全尺寸的图（透明度 0.85），挪选中时跟着换，一眼看出切过去是什么样；切过去、收起时收掉。
// 一块无边框、不接鼠标、不当 key 的普通 NSPanel 实例，摆在切换器面板下面一层（mac-overlay-panel §1：面板一律是实例，不建子类）。
// 图是另截的一张（WindowShots.shoot 的 remembers: false、fullResolution：按真实像素截，Retina 上 1x 拉满整扇窗口字是糊的；
// 长边最多 2560 像素，一张最多约 16 MB，不进缩略图缓存），只留当前这一张，收起时放掉、空闲回收时连面板一起放；
// 挪选中时等 settle 停稳再截（按住 Tab 连着挑时不每张都截）。位置不知道的（没有窗口的 App）、截不到的（多半是最小化、隐藏的）不盖。

import AppKit

@MainActor final class WindowPreviewOverlay {
  private let shots: WindowShots
  private var panel: NSPanel?
  private var task: Task<Void, Never>?
  /// 正盖着、或者正在截的是哪扇
  private var showing: CGWindowID?
  /// 挪选中后停多久再截
  static let settle: Duration = .milliseconds(50)
  /// 截的图长边最多多少像素（5K 屏上全屏的窗口也不截到 5120）
  static let longestSide: CGFloat = 2560

  init(shots: WindowShots) { self.shots = shots }

  /// 盖到这扇窗口上（above：切换器面板，盖层摆在它下面一层）
  func show(_ window: DockWindow, below above: NSWindow) {
    guard window.id != showing else { return }
    showing = window.id
    task?.cancel()
    guard window.state != .windowless, window.frame != .zero,
      let screen = NSScreen.screens.first
    else { return hidePanel() }
    // 窗口服务器的坐标（原点主屏左上、y 向下）换成 AppKit 的
    let frame = NSRect(
      x: window.frame.minX, y: screen.frame.maxY - window.frame.maxY, width: window.frame.width,
      height: window.frame.height)
    let scale = NSScreen.containing(NSPoint(x: frame.midX, y: frame.midY))?.backingScaleFactor ?? 2
    let fit = min(1, Self.longestSide / max(frame.width * scale, frame.height * scale))
    let box = CGSize(width: frame.width * scale * fit, height: frame.height * scale * fit)
    task = Task { [weak self, weak above] in
      try? await Task.sleep(for: Self.settle)
      guard let self, !Task.isCancelled else { return }
      let image = await self.shots.shoot(
        window, maxPixels: box, remembers: false, fullResolution: true)
      guard !Task.isCancelled, self.showing == window.id, let above, above.isVisible else { return }
      guard let image else { return self.hidePanel() }
      self.present(image, at: frame, below: above)
    }
  }

  /// 收掉（切换器收起、关掉这个设置）：图一起放掉
  func hide() {
    task?.cancel()
    task = nil
    showing = nil
    hidePanel()
  }

  /// 空闲回收：收掉、面板也放掉（下次再建）
  func reclaim() {
    hide()
    panel = nil
  }

  private func hidePanel() {
    panel?.orderOut(nil)
    (panel?.contentView as? NSImageView)?.image = nil
  }

  private func present(_ image: CGImage, at frame: NSRect, below above: NSWindow) {
    let panel = self.panel ?? makePanel()
    (panel.contentView as? NSImageView)?.image = NSImage(cgImage: image, size: frame.size)
    panel.setFrame(frame, display: false)
    panel.level = above.level
    panel.order(.below, relativeTo: above.windowNumber)
  }

  private func makePanel() -> NSPanel {
    let panel = NSPanel(
      contentRect: .zero, styleMask: [.borderless, .nonactivatingPanel], backing: .buffered,
      defer: true)
    panel.isOpaque = false
    panel.backgroundColor = .clear
    panel.hasShadow = false
    panel.ignoresMouseEvents = true
    panel.isReleasedWhenClosed = false
    // 切换器从不激活本 App：默认的 true 会让它一出来就被藏到别的窗口后面（mac-overlay-panel：新加的面板也照这样设）
    panel.hidesOnDeactivate = false
    panel.animationBehavior = .none
    panel.alphaValue = 0.85
    panel.collectionBehavior = [
      .moveToActiveSpace, .fullScreenAuxiliary, .transient, .ignoresCycle,
    ]
    let view = NSImageView()
    view.imageScaling = .scaleAxesIndependently
    view.wantsLayer = true
    // 同系统窗口的圆角（macOS 15 约 10 点；26 起更圆，盖层略方一点看不出来）
    view.layer?.cornerRadius = 10
    view.layer?.masksToBounds = true
    panel.contentView = view
    self.panel = panel
    return panel
  }
}
