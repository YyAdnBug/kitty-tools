// 只用当前进程作身份标记。窗口、进程编号和读取结果都是模拟值，不访问辅助功能或屏幕。
import AppKit
import Testing

@testable import KittyTools

@MainActor
struct SwitcherWindowCacheTests {
  typealias Entry = DockWindows.ServerEntry
  let cache = SwitcherWindowCache()

  private func window(_ id: CGWindowID, layer: Int = 0) -> Entry {
    Entry(
      id: id, title: "窗口", layer: layer, alpha: 1,
      frame: CGRect(x: 10, y: 20, width: 400, height: 300), place: .current, onScreen: true)
  }

  /// 用编号标记读了几次，命中应沿用上一次的窗口和按钮。
  @MainActor private final class Reader {
    var count: CGWindowID = 0

    func read(failed: Bool = false) -> (SwitcherWindowCache.Snapshot, Bool) {
      count += 1
      let window = DockWindow(id: count, title: "", state: .shown, size: .zero)
      return (.init(windows: [window], elements: [:], closable: [count]), failed)
    }
  }

  @Test func reorderAndMenuReuseSnapshot() {
    let reader = Reader()
    let a = window(1)
    let b = window(2)
    _ = cache.resolve(.current, pid: 1, hidden: false, server: [a, b]) { reader.read() }
    let hit = cache.resolve(.current, pid: 1, hidden: false, server: [b, window(3, layer: 25), a]) {
      reader.read()
    }
    #expect(reader.count == 1)
    #expect(hit.windows.map(\.id) == [1])
    #expect(hit.closable == [1])
  }

  @Test func catchesMissedEvents() {
    let reader = Reader()
    func lookup(_ entries: [Entry], hidden: Bool = false) {
      _ = cache.resolve(.current, pid: 1, hidden: hidden, server: entries) { reader.read() }
    }
    var a = window(1)
    lookup([a])
    a.frame.origin.x += 1
    lookup([a])
    a.onScreen = false
    lookup([a])
    a.place = .other
    lookup([a])
    a.title = "新标题"
    lookup([a])
    lookup([a, window(2)])
    lookup([window(2)])
    lookup([window(2)], hidden: true)
    lookup([window(2)], hidden: true)
    #expect(reader.count == 8)
  }

  @Test func invalidateOnlyChangedApp() {
    let reader = Reader()
    func lookup(_ pid: pid_t) -> Set<CGWindowID> {
      cache.resolve(.current, pid: pid, hidden: false, server: []) { reader.read() }.closable
    }
    #expect(lookup(1) == [1])
    #expect(lookup(2) == [2])
    cache.invalidate(1, warm: false)
    #expect(lookup(2) == [2])
    #expect(lookup(1) == [3])
  }

  @Test func failedReadIsRetried() {
    let reader = Reader()
    for _ in 1...2 {
      _ = cache.resolve(.current, pid: 1, hidden: false, server: []) { reader.read(failed: true) }
    }
    #expect(reader.count == 2)
  }

  @Test func stopDropsSnapshots() {
    let reader = Reader()
    _ = cache.resolve(.current, pid: 1, hidden: false, server: []) { reader.read() }
    cache.stop()
    cache.stop()
    _ = cache.resolve(.current, pid: 1, hidden: false, server: []) { reader.read() }
    #expect(reader.count == 2)
  }
}
