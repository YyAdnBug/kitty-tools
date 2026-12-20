// 只有剪贴板和快捷键这两张重表单独立托管。其余页面留在原来的 SwiftUI 树里，尤其是要桥接工具栏的 NavigationStack。
import SwiftUI

/// isHidden 不等于 SwiftUI 的 onDisappear。切走时同步交还按键，页面自己的任务按 active 停、回来后重新取值。
@Observable final class SettingsPageSession {
  private(set) var active = true
  var appearsActive: Bool
  @ObservationIgnored private var recordings: [UUID: () -> Void] = [:]

  init(appearsActive: Bool) { self.appearsActive = appearsActive }

  func trackRecording(_ id: UUID, stop: @escaping () -> Void) { recordings[id] = stop }
  func forgetRecording(_ id: UUID) { recordings[id] = nil }

  func pause() {
    active = false
    let pending = recordings
    recordings.removeAll()
    for stop in pending.values { stop() }
  }

  func resume() { active = true }
}

struct SettingsCachedPages: NSViewRepresentable {
  let page: SettingsPage
  let content: (SettingsPage) -> AnyView
  @Environment(SettingsNavigation.self) private var navigation
  @Environment(Island.self) private var island: Island?
  @Environment(HotKeyCenter.self) private var hotKeys: HotKeyCenter?
  @Environment(\.appearsActive) private var appearsActive

  static func accepts(_ page: SettingsPage) -> Bool { page == .clipboard || page == .hotkeys }

  func makeNSView(context: Context) -> SettingsPageCache {
    let cache = SettingsPageCache()
    navigation.pageCache = cache
    return cache
  }

  func updateNSView(_ cache: SettingsPageCache, context: Context) {
    cache.show(Self.accepts(page) ? page : nil, appearsActive: appearsActive) { session in
      AnyView(
        CachedForm(content: content(page), session: session)
          .environment(session).environment(navigation).environment(island).environment(hotKeys)
          .defaultAppStorage(navigation.defaults ?? .standard))
    }
  }

  static func dismantleNSView(_ cache: SettingsPageCache, coordinator: ()) {
    cache.removeAllPages()
  }

  private struct CachedForm: View {
    let content: AnyView
    let session: SettingsPageSession
    @Environment(\.accessibilityReduceMotion) private var reduceMotion

    var body: some View {
      content.environment(\.appearsActive, session.appearsActive)
        .symbolEffectsRemoved(reduceMotion).appAccent()
    }
  }
}

/// 最多保留一张隐藏的表单。切到普通页后只留下刚才那张，窗口变小、放大时也只排可见的一张。
final class SettingsPageCache: NSView {
  private struct Entry {
    let page: SettingsPage
    let session: SettingsPageSession
    let host: NSHostingView<AnyView>
  }

  private var current: Entry?
  private var parked: Entry?
  private var expiry: Task<Void, Never>?

  // 设置窗关掉后到空闲回收前还留在内存里。最小化也暂停，失去 key（例如打开 sheet）则由录制框自己处理。
  var windowVisible = true {
    didSet {
      guard windowVisible != oldValue else { return }
      if windowVisible {
        current?.session.resume()
      } else {
        dropHidden()
        current?.session.pause()
      }
    }
  }

  override func hitTest(_ point: NSPoint) -> NSView? {
    current == nil ? nil : super.hitTest(point)
  }

  func show(_ page: SettingsPage?, appearsActive: Bool, build: (SettingsPageSession) -> AnyView) {
    if current?.page == page {
      current?.session.appearsActive = appearsActive
      return
    }

    var next: Entry?
    if parked?.page == page, page != nil {
      next = parked
      parked = nil
      expiry?.cancel()
    }
    if let old = current {
      dropHidden()
      current = nil
      old.session.pause()
      resignFocus(in: old.host)
      old.host.isHidden = true
      parked = old
      expiry = Task { [weak self] in
        do { try await Task.sleep(for: .seconds(30)) } catch { return }
        self?.dropHidden()
      }
    }
    if !windowVisible { dropHidden() }
    guard let page else { return }
    if let next {
      current = next
      next.session.appearsActive = appearsActive
      if windowVisible { next.session.resume() }
      next.host.isHidden = false
    } else {
      let session = SettingsPageSession(appearsActive: appearsActive)
      if !windowVisible { session.pause() }
      let host = NSHostingView(rootView: build(session))
      // 2026-12-20 0.12.0 测试版在 macOS 27.0.1 上闪退（「Update Constraints in Window」轮数超过视图数）：外面那一列改宽度时
      // 安全区一路传下来，这个宿主自己盯着安全区、每次都请求更新约束，27.0.1 把分栏里的请求再交给 SwiftUI 重排分栏，
      // 一轮排版里转不出来。这一页已经摆在外面算好安全区的地方，不再自己看；大小靠 autoresizing 铺满，不在 layout() 里摆
      // （布局回调里改带 autoresizing 约束的子视图 frame 会让约束失效，issue #6）
      host.sizingOptions = []
      host.safeAreaRegions = []
      host.frame = bounds
      host.autoresizingMask = [.width, .height]
      current = Entry(page: page, session: session, host: host)
      addSubview(host)
    }
  }

  private func resignFocus(in host: NSView) {
    guard let window, let responder = window.firstResponder as? NSView else { return }
    let editor = responder as? NSTextView
    let owner = editor?.isFieldEditor == true ? editor?.delegate as? NSView : nil
    guard responder.isDescendant(of: host) || owner?.isDescendant(of: host) == true else { return }
    window.makeFirstResponder(nil)
  }

  func dropHidden() {
    expiry?.cancel()
    expiry = nil
    let old = parked
    parked = nil
    old?.host.removeFromSuperview()
  }

  func removeAllPages() {
    dropHidden()
    let old = current
    current = nil
    old?.session.pause()
    old?.host.removeFromSuperview()
  }
}

extension View {
  func onSettingsDefaultsChange(
    enabled: Bool = true, refresh: @escaping @MainActor () -> Void
  ) -> some View {
    modifier(SettingsDefaultsObserver(enabled: enabled, refresh: refresh))
  }
}

/// 只在修饰器里看 active。整张表单读一次，来回切页时两页就都要重算。
private struct SettingsDefaultsObserver: ViewModifier {
  let enabled: Bool
  let refresh: @MainActor () -> Void
  @Environment(SettingsPageSession.self) private var session: SettingsPageSession?

  func body(content: Content) -> some View {
    let active = enabled && session?.active != false
    return content.task(id: active) { @MainActor in
      guard active else { return }
      let changes = NotificationCenter.default.notifications(
        named: UserDefaults.didChangeNotification)
      refresh()
      for await _ in changes {
        guard !Task.isCancelled, session?.active != false else { return }
        refresh()
      }
    }
  }
}
