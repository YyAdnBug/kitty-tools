// 访达右键「吸附到网格并整理」的纯函数（IconCleanup）：读访达脚本的输出、认是哪扇窗口还是桌面、撤销交回去的参数、桌面叠放。
// 不碰访达（真的整理会挪用户的图标），实机看 HANDTEST「吸附到网格并整理」。

import CoreGraphics
import Foundation
import Testing

@testable import KittyTools

@MainActor struct IconCleanupTests {
  private let desktop = "/Users/a/Desktop"

  private func window(
    _ id: Int, _ index: Int, _ bounds: CGRect, _ folder: String?, collapsed: Bool = false
  ) -> IconCleanup.Window {
    IconCleanup.Window(id: id, index: index, collapsed: collapsed, bounds: bounds, folder: folder)
  }

  /// 列窗口那一步：一扇一段、NUL 隔开，路径放最后（里面有 tab 也照留），按前后顺序排好；不是文件夹的路径是空的
  @Test func windowsParse() {
    let output =
      "67253\t2\tfalse\t160\t160\t860\t660\t/Users/a/a\tb/\0"
      + "66756\t1\ttrue\t0\t25\t800\t600\t\0bad\0\n"
    #expect(
      IconCleanup.windows(output) == [
        window(66756, 1, CGRect(x: 0, y: 25, width: 800, height: 575), nil, collapsed: true),
        window(67253, 2, CGRect(x: 160, y: 160, width: 700, height: 500), "/Users/a/a\tb/"),
      ])
    #expect(IconCleanup.windows("").isEmpty && IconCleanup.windows("\n").isEmpty)
  }

  /// 认哪一个：鼠标位置落在哪扇（前面的先）、文件夹也对得上的；落不进而文件夹是桌面 → 桌面；没有位置 → 最前面那扇对得上的
  @Test func pickWindowOrDesktop() {
    let front = window(1, 1, CGRect(x: 0, y: 0, width: 500, height: 500), "/Users/a/Desktop/")
    let back = window(2, 2, CGRect(x: 300, y: 300, width: 500, height: 500), "/Users/a/Desktop")
    let other = window(3, 3, CGRect(x: 0, y: 0, width: 2000, height: 2000), "/Users/a/文稿")
    let windows = [front, back, other]
    // 点在前面那扇里
    #expect(
      IconCleanup.pick(windows, folder: desktop, at: CGPoint(x: 400, y: 400), desktop: desktop)
        == "1")
    // 只落在后面那扇里
    #expect(
      IconCleanup.pick(windows, folder: desktop, at: CGPoint(x: 700, y: 700), desktop: desktop)
        == "2")
    // 哪扇都不在（点在桌面上）：桌面；大小写、结尾的「/」不算不同
    #expect(
      IconCleanup.pick(
        windows, folder: "/users/A/Desktop/", at: CGPoint(x: 1900, y: 1900), desktop: desktop)
        == IconCleanup.desktopTarget)
    // 别的文件夹：点在它窗口里认它，点在外面退回最前面那扇对得上的
    #expect(
      IconCleanup.pick(windows, folder: "/Users/a/文稿", at: CGPoint(x: 10, y: 10), desktop: desktop)
        == "3")
    #expect(
      IconCleanup.pick(windows, folder: "/Users/a/文稿", at: CGPoint(x: 5000, y: 5), desktop: desktop)
        == "3")
    // 收进程序坞的不算；没有位置（工具栏按钮）：最前面那扇
    let collapsed = window(4, 1, CGRect(x: 0, y: 0, width: 900, height: 900), "/p", collapsed: true)
    #expect(
      IconCleanup.pick([collapsed], folder: "/p", at: CGPoint(x: 1, y: 1), desktop: desktop) == nil)
    #expect(IconCleanup.pick(windows, folder: desktop, at: nil, desktop: desktop) == "1")
    #expect(IconCleanup.pick([], folder: "/q", at: nil, desktop: desktop) == nil)
    // 名字是分解写法的（访达给的）也对得上
    let decomposed = window(5, 1, .zero, "/Users/a/Cafe\u{301}")
    #expect(
      IconCleanup.pick([decomposed], folder: "/Users/a/Café", at: nil, desktop: desktop) == "5")
  }

  /// 整理那一步的输出：不是图标视图、做了（带每一项的位置 = 能撤销）、太多了（不带位置）、认不出
  @Test func outcomeParse() {
    #expect(IconCleanup.outcome("\(IconCleanup.notIconMark)\n", target: "7") == .notIcon)
    let done = IconCleanup.outcome(
      "kitty-ok\0snap to grid\02\0a b.txt\066\046\0中文\0-3\0120\n", target: "7")
    #expect(
      done
        == .done(
          count: 2,
          snapshot: IconCleanup.Snapshot(
            target: "7", arrangement: "snap to grid",
            positions: [
              IconCleanup.Position(name: "a b.txt", x: 66, y: 46),
              IconCleanup.Position(name: "中文", x: -3, y: 120),
            ])))
    // 超过上限：只有几项，不带位置
    #expect(
      IconCleanup.outcome("kitty-ok\0not arranged\0900\n", target: "desktop")
        == .done(count: 900, snapshot: nil))
    // 空文件夹也算做了
    #expect(
      IconCleanup.outcome("kitty-ok\0not arranged\00\n", target: "7")
        == .done(
          count: 0,
          snapshot: IconCleanup.Snapshot(target: "7", arrangement: "not arranged", positions: [])))
    // 位置不是整数：不给撤销
    #expect(
      IconCleanup.outcome("kitty-ok\0not arranged\01\0a\0x\01\n", target: "7")
        == .done(count: 1, snapshot: nil))
    #expect(IconCleanup.outcome("", target: "7") == nil)
    #expect(IconCleanup.outcome("ok\n", target: "7") == nil)
  }

  /// 撤销交回去的：哪一个、原来的排列方式，后面每三个是名字、x、y；脚本里认得的排列方式和吸附到网格那一步
  @Test func undoArgumentsAndScripts() {
    let snapshot = IconCleanup.Snapshot(
      target: "desktop", arrangement: "arranged by kind",
      positions: [IconCleanup.Position(name: "a", x: 1, y: -2)])
    #expect(
      IconCleanup.undoArguments(snapshot) == ["desktop", "arranged by kind", "a", "1", "-2"])
    for arrangement in [
      "arranged by name", "arranged by modification date", "arranged by creation date",
      "arranged by size", "arranged by kind", "arranged by label",
    ] {
      #expect(IconCleanup.undoScript.contains("arr is \"\(arrangement)\""), "\(arrangement)")
    }
    #expect(IconCleanup.undoScript.contains("arr is \"snap to grid\""))
    #expect(
      IconCleanup.cleanupScript.contains(
        "set arrangement of icon view options of w to snap to grid"))
    #expect(IconCleanup.cleanupScript.contains("clean up w by name"))
    #expect(IconCleanup.cleanupScript.contains("clean up w by modification date"))
  }

  /// 桌面开着叠放：访达偏好 DesktopViewSettings 里的 GroupBy 不是 None
  @Test func stacksDetected() {
    #expect(IconCleanup.stacksOn(["GroupBy": "Kind"]))
    #expect(!IconCleanup.stacksOn(["GroupBy": "None"]))
    #expect(!IconCleanup.stacksOn(["IconViewSettings": ["arrangeBy": "none"]]))
    #expect(!IconCleanup.stacksOn(nil))
  }
}
