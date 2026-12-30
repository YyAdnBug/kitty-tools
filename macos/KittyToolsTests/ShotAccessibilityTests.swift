// 截图的旁白（mac-whisker §7「不许省」）：遮罩是一个分组、标签读状态（待选 / 选区像素尺寸、当前工具、比例），进入调整、
// 换工具、锁比例时主动播报；工具栏、样式托盘、尺寸胶囊、HUD 菜单的控件都有名字，菜单项是按钮；长截图面板的粉色拷贝钮不出悬停底；
// 钉图是一个有名字、有值、有自定义动作的图像元素（体检 B45）。
// （矮的常驻缩略图只剩图标的按钮名字（B46）没法在这里查：屏外的 NSHostingView 没有 VoiceOver 连着时不建无障碍树，
// 只看得到一个空分组；外观在 ScreenshotSnapshotTests 的 shot-shelf-compact-hover。）
// 用 SelectionInteractionTests 的屏外窗口 + 合成事件（不弹遮罩、不抢键盘）。

import AppKit
import Carbon.HIToolbox
import Testing

@testable import KittyTools

@MainActor @Suite(.serialized)
struct ShotAccessibilityTests {
  typealias Harness = SelectionInteractionTests.Harness

  /// view 里的全部按钮（按钮里面不再往下找）
  private func buttons(in view: NSView) -> [NSButton] {
    view.subviews.flatMap { ($0 as? NSButton).map { [$0] } ?? buttons(in: $0) }
  }

  @Test func overlayReadsStateAndAnnouncesChanges() throws {
    let h = Harness(windows: [CGRect(x: 100, y: 100, width: 400, height: 300)])
    #expect(h.view.isAccessibilityElement())
    #expect(h.view.accessibilityRole() == .group)
    #expect(h.view.accessibilityLabel() == "待选")
    #expect(h.view.accessibilityHelp()?.hasPrefix("拖动框选") == true)
    h.move(CGPoint(x: 200, y: 200))
    #expect(h.view.accessibilityLabel() == "待选，窗口 400 × 300 像素")
    h.drag(CGPoint(x: 600, y: 450), CGPoint(x: 1000, y: 750))
    #expect(h.view.announcement == "已选中 400 × 300")
    #expect(h.view.accessibilityLabel() == "选区 400 × 300 像素")
    h.key(kVK_ANSI_1, "1")
    #expect(h.view.announcement == "矩形工具")
    #expect(h.view.accessibilityLabel() == "选区 400 × 300 像素，当前工具：矩形")
    h.key(kVK_ANSI_1, "1")
    #expect(h.view.announcement == "已收起工具")
    h.key(kVK_ANSI_2, "2")
    h.key(kVK_Escape, "\u{1b}")
    #expect(h.view.tool == nil)
    #expect(h.view.announcement == "已收起工具")
  }

  // 比例菜单是一组按钮，勾着的那项值是「已选中」；锁上播报、标签带比例，选「自由」播报解锁
  @Test func ratioMenuIsButtonsAndLockIsAnnounced() throws {
    let h = Harness()
    h.makeSelection()
    h.clickSize(nil)
    let menu = try #require(h.menu)
    #expect(menu.accessibilityRole() == .group)
    #expect(menu.accessibilityLabel() == "比例")
    let rows = menu.effect.subviews.filter { $0.accessibilityLabel() != nil }  // 材质自己也有子视图
    #expect(rows.map { $0.accessibilityLabel() } == RegionSelector.ratios.map(\.title))
    #expect(rows.allSatisfy { $0.accessibilityRole() == .button })
    #expect(rows.first?.accessibilityValue() as? String == "已选中")
    h.pick("1:1")
    #expect(h.view.announcement == "已锁定比例 1:1")
    #expect(h.view.accessibilityLabel()?.hasSuffix("，比例 1:1") == true)
    h.clickSize(nil)
    h.pick("自由")
    #expect(h.view.announcement == "已解锁比例")
  }

  // 工具栏、样式托盘（色点是颜色名、粗细点是档名、选项分段是选项名）、尺寸胶囊都有名字；旁白按下尺寸数字开始输入、按下比例钮弹菜单
  @Test func controlsHaveNames() throws {
    let h = Harness()
    h.makeSelection()
    let toolbar = try #require(h.toolbar)
    #expect(toolbar.button(for: .saveMenu)?.accessibilityLabel() == "更多存储选项")
    #expect(toolbar.button(for: .tool(.rectangle))?.accessibilityLabel() == "矩形")
    #expect(buttons(in: toolbar).allSatisfy { $0.accessibilityLabel()?.isEmpty == false })
    h.view.tool = .rectangle
    let tray = try #require(h.view.subviews.lazy.compactMap { $0 as? StyleBar }.first)
    #expect(
      buttons(in: tray).map { $0.accessibilityLabel() ?? "" } == [
        "粉色", "红色", "橙色", "黄色", "绿色", "蓝色", "黑色", "白色", "吸管取色", "更多样式", "细", "中", "粗",
        "空心", "实心", "不透明", "虚线", "点线",
      ])
    let size = try #require(h.sizeField)
    // macOS 26 的零件在玻璃的 contentView 里：往下找
    func parts(in view: NSView) -> [NSView] { view.subviews.flatMap { [$0] + parts(in: $0) } }
    let chip = try #require(parts(in: size).first { $0.accessibilityRole() == .button })
    #expect(chip.accessibilityLabel() == "比例：自由")
    #expect(chip.accessibilityPerformPress())
    #expect(h.menu != nil)
    h.key(kVK_Escape, "\u{1b}")
    #expect(h.menu == nil)
    let width = try #require(parts(in: size).first { $0.accessibilityLabel() == "宽（像素）" })
    #expect(parts(in: size).contains { $0.accessibilityLabel() == "高（像素）" })
    #expect(width.accessibilityPerformPress())
    #expect(size.isEditing)
    h.key(kVK_Escape, "\u{1b}")
  }

  // 钉图（体检 B45）：平时没有看得见的按钮，整张图是一个图像元素，名字「钉图」、值是大小和透明度；
  // 操作都在自定义动作里，和右键菜单同名（拷贝 / 识字并拷贝 / 翻译 / 存储到 / 另存为… / 原始大小 / 关闭）
  @Test func pinHasNameAndActions() throws {
    let context = try #require(
      CGContext(
        data: nil, width: 400, height: 200, bitsPerComponent: 8, bytesPerRow: 0,
        space: CGColorSpace(name: CGColorSpace.sRGB)!,
        bitmapInfo: CGImageAlphaInfo.premultipliedLast.rawValue))
    let board = PinBoard()
    var outputs: [RegionSelector.Action] = []
    board.output = { action, _, _ in outputs.append(action) }
    board.pin(
      try #require(context.makeImage()),
      frame: CGRect(x: -20000, y: -20000, width: 200, height: 100))
    defer { board.closeAll() }
    let panel = try #require(board.panels.first)
    panel.finishPopIn()
    RunLoop.main.run(until: Date.now.addingTimeInterval(0.3))  // 淡入放完
    panel.opacity = 0.8
    let view = try #require(panel.contentView)
    #expect(view.isAccessibilityElement())
    #expect(view.accessibilityRole() == .image)
    #expect(view.accessibilityLabel() == "钉图")
    #expect(view.accessibilityValue() as? String == "200 × 100 点，透明度 80%")
    let actions = try #require(view.accessibilityCustomActions())
    // 翻译这个功能关着（跟本机的功能开关）时没有「翻译」这一项
    let translates = Feature.translate.isOn
    #expect(
      actions.map(\.name)
        == ["拷贝", "标注…", "识字并拷贝"] + (translates ? ["翻译"] : []) + [
          ScreenshotOutput.saveTitle, "另存为…", "共享…", "上传并拷贝链接", "放大", "缩小", "原始大小",
          "隐藏边框和阴影", "关闭",
        ])
    for action in actions.prefix(translates ? 6 : 5) { #expect(action.handler?() == true) }
    #expect(outputs == [.copy, .recognize] + (translates ? [.translate] : []) + [.save, .saveAs])
    #expect(actions.last?.handler?() == true)
    #expect(board.panels.isEmpty)
  }

  // 长截图面板：粉色拷贝钮是整张圆图，不出悬停底（不然圆后面露出一块方角）；其余按钮照常
  @Test func scrollCopyButtonHasNoHoverSquare() throws {
    let all = buttons(in: ScrollCaptureHUD()).compactMap { $0 as? BarButton }
    let copy = try #require(all.first { $0.accessibilityLabel() == "拷贝（↩）" })
    #expect(!copy.showsHover)
    #expect(all.filter(\.showsHover).count == all.count - 1)
  }
}
