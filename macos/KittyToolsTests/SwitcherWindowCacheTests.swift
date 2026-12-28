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

  @Test func readsOnlyChangedApp() {
    let reader = Reader()
    func lookup(_ pid: pid_t, _ entries: [Entry] = []) -> Set<CGWindowID> {
      cache.resolve(.current, pid: pid, hidden: false, server: entries) { reader.read() }.closable
    }
    #expect(lookup(1) == [1])
    #expect(lookup(2) == [2])
    #expect(lookup(1, [window(1)]) == [3])
    #expect(lookup(2) == [2])
  }

  @Test func failedReadIsRetried() {
    let reader = Reader()
    for _ in 1...2 {
      _ = cache.resolve(.current, pid: 1, hidden: false, server: []) { reader.read(failed: true) }
    }
    #expect(reader.count == 2)
  }

  /// 读到一半没回话的那一遍不能顶替、也不能留着：之后全表再不变，缓过来了照样要重读
  @Test func partialReadIsNotKept() {
    let reader = Reader()
    func lookup(_ entries: [Entry], failed: Bool = false) {
      _ = cache.resolve(.current, pid: 1, hidden: false, server: entries) {
        reader.read(failed: failed)
      }
    }
    lookup([window(1)])
    #expect(cache.holds(1))
    lookup([window(1), window(2)], failed: true)
    #expect(!cache.holds(1))
    lookup([window(1), window(2)])
    lookup([window(1), window(2)])
    #expect(reader.count == 3)
  }

  /// 列出来的和屏上的对不上时不存：窗口刚开（全表有、列表还没有）、刚关（反过来）
  @Test func keepsOnlySettledReads() {
    func listed(_ id: CGWindowID, _ state: DockWindow.State = .shown) -> DockWindow {
      DockWindow(id: id, title: "窗口", state: state, size: CGSize(width: 400, height: 300))
    }
    var away = window(3)
    away.onScreen = false
    var tiny = window(4)
    tiny.frame.size = CGSize(width: 40, height: 20)
    let server = [window(1), window(2), away, tiny, window(5, layer: 25)]
    func settled(_ windows: [DockWindow]) -> Bool {
      SwitcherWindowCache.settled(windows, server: server)
    }
    #expect(settled([listed(1), listed(2)]))
    // 最小化、别的桌面上的不在屏上，不影响
    #expect(settled([listed(1), listed(2), listed(3, .minimized)]))
    #expect(settled([listed(1), listed(2), listed(3, .elsewhere)]))
    #expect(!settled([listed(1)]))
    #expect(!settled([listed(1), listed(2), listed(3)]))
    #expect(SwitcherWindowCache.settled([listed(3, .hidden)], server: [away]))
  }

  @Test func clearDropsSnapshots() {
    let reader = Reader()
    _ = cache.resolve(.current, pid: 1, hidden: false, server: []) { reader.read() }
    cache.clear()
    cache.clear()
    _ = cache.resolve(.current, pid: 1, hidden: false, server: []) { reader.read() }
    #expect(reader.count == 2)
  }
}
