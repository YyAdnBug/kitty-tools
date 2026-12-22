// macOS 26 上程序坞图标常驻（PR #1，2026-11-12）：只在 26 上、默认开、关掉就照原来的样子；别的系统版本不受影响

import AppKit
import Testing

@testable import KittyTools

@MainActor
struct DockIconTests {
  @Test func onlyTahoeKeepsTheDockIconByDefault() throws {
    let suite = TestDefaults.name("dock-icon-tests")
    let defaults = try #require(UserDefaults(suiteName: suite))
    defer { TestDefaults.remove(suite) }
    // 没存过（启动入口在注册默认值之前就读）：26 上常驻
    #expect(NSApplication.keepsDockIcon(osMajor: 26, defaults: defaults))
    #expect(!NSApplication.keepsDockIcon(osMajor: 15, defaults: defaults))
    #expect(!NSApplication.keepsDockIcon(osMajor: 27, defaults: defaults))
    defaults.set(false, forKey: Prefs.dockIconOnTahoe)
    #expect(!NSApplication.keepsDockIcon(osMajor: 26, defaults: defaults))
    defaults.set(true, forKey: Prefs.dockIconOnTahoe)
    #expect(!NSApplication.keepsDockIcon(osMajor: 27, defaults: defaults))
    #expect(Prefs.defaults[Prefs.dockIconOnTahoe] as? Bool == true)
  }

  /// 普通窗口开着没有：最小化的、⌘H 藏起来的 isVisible 是 false 也算开着；藏着时关掉却还留着的（哪个桌面都不在）、
  /// 问不到桌面的不算；没藏着时不问桌面
  @Test func minimizedAndHiddenWindowsCountAsOpen() {
    func isOpen(
      _ visible: Bool = false, miniaturized: Bool = false, hidden: Bool = false,
      place: WindowServer.Place? = .current
    ) -> Bool {
      NSWindow.isOpen(
        visible: visible, miniaturized: miniaturized, appHidden: hidden, place: place)
    }
    #expect(isOpen(true))
    #expect(isOpen(miniaturized: true, place: nil))
    #expect(isOpen(hidden: true) && isOpen(hidden: true, place: .other))
    #expect(!isOpen(hidden: true, place: .nowhere) && !isOpen(hidden: true, place: nil))
    #expect(!isOpen())
  }
}
