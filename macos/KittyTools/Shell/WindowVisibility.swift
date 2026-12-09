// 所在窗口看不看得见（2026-12-09 设置焕新 5b E6）：收起、被别的窗口整个挡住、在别的桌面上都算看不见（窗口的 occlusionState）。
// 一直在转的 TimelineView 拿它停——面板收起后视图还在（剪贴板链接预览的扫光、启动器跑脚本时的计时），没人看就别每帧 / 每秒重画。
// 用法：`@State private var visible = true` + `.background(WindowVisibility(visible: $visible))`，TimelineView 用带 paused 的排法
import AppKit
import SwiftUI

struct WindowVisibility: NSViewRepresentable {
  @Binding var visible: Bool

  func makeNSView(context: Context) -> Probe {
    let probe = Probe()
    probe.changed = { visible in
      // 不在 SwiftUI 更新视图的这一拍里改状态
      Task { @MainActor in if self.visible != visible { self.visible = visible } }
    }
    return probe
  }

  func updateNSView(_ nsView: Probe, context: Context) {}

  /// 一块不画东西的视图：进了窗口就盯着那扇窗口的遮挡状态
  final class Probe: NSView {
    var changed: (Bool) -> Void = { _ in }
    private var observer: NSObjectProtocol?

    override func viewDidMoveToWindow() {
      super.viewDidMoveToWindow()
      if let observer { NotificationCenter.default.removeObserver(observer) }
      observer = nil
      guard let window else { return changed(false) }
      changed(window.occlusionState.contains(.visible))
      observer = NotificationCenter.default.addObserver(
        forName: NSWindow.didChangeOcclusionStateNotification, object: window, queue: .main
      ) { [weak self] _ in
        MainActor.assumeIsolated {
          guard let self, let window = self.window else { return }
          self.changed(window.occlusionState.contains(.visible))
        }
      }
    }

    override func hitTest(_ point: NSPoint) -> NSView? { nil }
  }
}
