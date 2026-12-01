// 系统的共享面板（产品体检 C5）：截图家族右键里的「共享…」都走这里——角落的缩略图、晾衣绳、截图历史、钉图。
// 服务不自己列（隔空投送、信息、邮件…由 NSSharingServicePicker 按文件类型给，同系统各 App 的「共享…」）；给它的一律是文件。
// 面板要挂在一个视图上：挂在卡片 / 绳子上的话，卡片到点滑走、绳子收起时面板跟着没了，所以在点「共享…」的地方另放一块
// 透明的 1 点小窗口当锚点（不接鼠标、不当 key），关掉面板、或选的那项服务做完再收走。

import AppKit

enum SharePicker {
  /// 在 point（屏幕坐标，默认鼠标所在处：点菜单项的那一下就在那里）弹系统的共享面板
  static func show(_ files: [URL], at point: CGPoint = NSEvent.mouseLocation) {
    guard !files.isEmpty else { return }
    let session = Session(at: point)
    sessions.append(session)
    session.show(files)
  }

  /// 开着的面板（锚点窗口和代理要留到面板收起、服务做完）
  private static var sessions: [Session] = []

  private final class Session: NSObject, NSSharingServicePickerDelegate, NSSharingServiceDelegate {
    let anchor: NSPanel
    private var finished = false
    /// 选了服务、它却一直不回话（有的服务不调代理）：锚点最多留这么久
    private var fallback: Task<Void, Never>?

    init(at point: CGPoint) {
      anchor = NSPanel(
        contentRect: CGRect(x: point.x, y: point.y, width: 1, height: 1),
        styleMask: [.borderless, .nonactivatingPanel], backing: .buffered, defer: false)
      anchor.isOpaque = false
      anchor.backgroundColor = .clear
      anchor.hasShadow = false
      anchor.ignoresMouseEvents = true
      anchor.isReleasedWhenClosed = false
      anchor.hidesOnDeactivate = false
      // 压在卡片、晾衣绳（状态栏层级）和钉图上面：面板跟着锚点的层级
      anchor.level = .popUpMenu
      anchor.collectionBehavior = [.canJoinAllSpaces, .fullScreenAuxiliary, .ignoresCycle]
      anchor.animationBehavior = .none
      super.init()
    }

    func show(_ files: [URL]) {
      anchor.orderFrontRegardless()
      guard let view = anchor.contentView else { return end() }
      let picker = NSSharingServicePicker(items: files)
      picker.delegate = self
      picker.show(relativeTo: view.bounds, of: view, preferredEdge: .minY)
    }

    func sharingServicePicker(
      _ sharingServicePicker: NSSharingServicePicker,
      delegateFor sharingService: NSSharingService
    ) -> (any NSSharingServiceDelegate)? { self }

    func sharingServicePicker(
      _ sharingServicePicker: NSSharingServicePicker, didChoose service: NSSharingService?
    ) {
      guard service != nil else { return end() }
      // ponytail: 服务做完会回 didShare / didFail；不回的最多留 10 分钟（一块 1 点的透明窗口），要准得逐个服务实测
      fallback = Task { [weak self] in
        try? await Task.sleep(for: .seconds(600))
        if !Task.isCancelled { self?.end() }
      }
    }

    func sharingService(_ sharingService: NSSharingService, didShareItems items: [Any]) { end() }

    func sharingService(
      _ sharingService: NSSharingService, didFailToShareItems items: [Any], error: any Error
    ) { end() }

    private func end() {
      guard !finished else { return }
      finished = true
      fallback?.cancel()
      anchor.orderOut(nil)
      SharePicker.sessions.removeAll { $0 === self }
    }
  }
}
