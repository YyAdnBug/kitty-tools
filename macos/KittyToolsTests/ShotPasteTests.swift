import AppKit
import Carbon.HIToolbox
import Testing

@testable import KittyTools

// 截完一键贴进 App（ShotPaste，2026-12-30）：菜单的顺序、记住贴过的、工具栏的钮跟着换图标、V 和 ▾ 交回的结果带着贴进谁。
// 真的切过去按 ⌘V 要抢前台，单测不做（HANDTEST）
@MainActor @Suite(.serialized)
struct ShotPasteTests {
  typealias Harness = SelectionInteractionTests.Harness

  @Test func ordersTargets() {
    // 贴过的在前（没开着的跳过）、再是屏幕上从前到后、最后别的开着的；不重复
    #expect(
      ShotPaste.order(
        remembered: ["chat", "quit"], onScreen: ["editor", "chat", "editor"],
        running: ["mail", "editor", "chat"]) == ["chat", "editor", "mail"])
    let many = (0..<20).map { "app\($0)" }
    #expect(ShotPaste.order(remembered: [], onScreen: [], running: many).count == ShotPaste.listed)
  }

  @Test func remembersRecentFirst() throws {
    let suite = TestDefaults.name("kitty-test-shot-paste")
    let defaults = try #require(UserDefaults(suiteName: suite))
    defer { TestDefaults.remove(suite) }
    #expect(ShotPaste.preferred(in: defaults) == nil)
    for id in ["a", "b", "a", "c", "d", "e", "f"] { ShotPaste.remember(id, in: defaults) }
    #expect(
      defaults.stringArray(forKey: Prefs.screenshotPasteApps) == ["f", "e", "d", "c", "a"])
    // 这台 Mac 自己的：不注册默认值，就不导出、不同步
    #expect(Prefs.defaults[Prefs.screenshotPasteApps] == nil)
  }

  /// 能贴的里不会有访达和本 App；没贴过时按 V 只弹菜单、截图不收
  @Test func asksFirstThenPastes() async throws {
    let h = Harness()
    h.makeSelection()
    let toolbar = try #require(h.toolbar)
    let button = try #require(toolbar.button(for: .paste))
    #expect(button.accessibilityLabel() == "拷贝并贴进 App")
    #expect(button.toolTip == "拷贝并贴进 App（V）")
    let apps = ShotPaste.targets(owners: [], in: h.styles)
    #expect(!apps.contains { $0.bundleIdentifier == "com.apple.finder" })
    #expect(!apps.contains { $0.bundleIdentifier == Bundle.main.bundleIdentifier })
    // 没有别的 App 开着的机器上没得贴（响一声），下面不用测
    guard let app = apps.first, let id = app.bundleIdentifier else { return }

    h.key(kVK_ANSI_V, "v")
    let menu = try #require(h.menu)
    #expect(menu.accessibilityLabel() == "贴进哪个 App")
    #expect(h.view.isAdjusting)
    h.key(kVK_Escape, "\u{1b}")
    #expect(h.menu == nil)

    // 贴过的：钮换成它的名字，按 V 直接拷贝、带着贴进谁
    ShotPaste.remember(id, in: h.styles)
    h.view.refreshModes()
    #expect(button.accessibilityLabel() == "拷贝并贴进 \(app.localizedName ?? "")")
    let outcome = await withCheckedContinuation { continuation in
      h.session.continuation = continuation
      h.key(kVK_ANSI_V, "v")
    }
    guard case .capture(let capture)? = outcome else {
      Issue.record("没交回截图")
      return
    }
    #expect(capture.action == .copy && capture.pasteInto == id)
  }

  /// 普通的拷贝不带贴进谁
  @Test func plainCopyDoesNotPaste() async throws {
    let h = Harness()
    h.makeSelection()
    ShotPaste.remember("com.apple.TextEdit", in: h.styles)
    let outcome = await withCheckedContinuation { continuation in
      h.session.continuation = continuation
      h.view.output(.copy)
    }
    guard case .capture(let capture)? = outcome else {
      Issue.record("没交回截图")
      return
    }
    #expect(capture.pasteInto == nil)
  }
}
