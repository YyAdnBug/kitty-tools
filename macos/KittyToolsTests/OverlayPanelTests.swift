// 浮层里的撤销 / 重做（2026-10-13：原来没有任何地方接 ⇧⌘Z）：⌘Z / ⇧⌘Z 的事件交给面板的 performKeyEquivalent，
// 焦点所在输入框里打的字回去、再回来——多行的（SourceTextView：翻译原文框、剪贴板的编辑对话框）和单行的
// （CommandTextField：字段编辑器自己的栈）。面板只建不显示、不当 key；事件对象直接交给面板，不往系统里发。
// 另有 macOS 27 的「排版里改高度，contentView 和窗口差一截」（2026-10-17）。
// 另有「内容比窗口高 / 矮时都贴顶」（2026-12-10：改高度时内容先换、窗口后跟上，宿主原来上下居中——启动器首字抖一下、
// 主界面变矮时先掉一截）。
// 另有输入法组字的回报（issue #16）：组着的字确认前不进绑定，两种输入框都要报「在组字」，外面自己画的占位据此藏起来；
// 报了之后那次重画不能拿绑定盖掉组到一半的拼音（issue #30：打 zhe 只剩 he）。

import AppKit
import Carbon.HIToolbox
import SwiftUI
import Testing

@testable import KittyTools

struct OverlayPanelTests {
  /// 内容要的高度：变了就让面板改高（同启动器的 model.resize）
  @Observable fileprivate final class Resizing {
    var height: CGFloat = 260
    @ObservationIgnored var resize: (CGFloat) -> Void = { _ in }
  }

  private struct ResizingView: View {
    let model: Resizing
    var body: some View {
      Color.clear.frame(height: model.height)
        .onChange(of: model.height, initial: true) { model.resize(model.height) }
    }
  }

  /// 变矮时的内容：自然高度（没有 Spacer），顶上那条在窗口里的位置每拍记下来
  @Observable fileprivate final class Shrinking {
    var tall = true
    @ObservationIgnored var tops: [CGFloat] = []
    @ObservationIgnored var resize: (CGFloat) -> Void = { _ in }
  }

  private struct ShrinkingView: View {
    let model: Shrinking
    var body: some View {
      VStack(spacing: 0) {
        Color.red.frame(height: 56)
          .onGeometryChange(for: CGFloat.self) {
            $0.frame(in: .global).minY
          } action: {
            model.tops.append($0)
          }
        if model.tall { Color.green.frame(height: 200) }
        Color.blue.frame(height: 36)
      }
      .onChange(of: model.tall, initial: true) { model.resize(model.tall ? 292 : 92) }
    }
  }

  private final class Draft {
    var text = "原文"
    var name = ""
  }

  @Observable fileprivate final class ComposingDraft {
    var text = ""
    var composing = false
  }

  private struct ComposingView: View {
    @Bindable var draft: ComposingDraft

    var body: some View {
      // 用字号确认 updateNSView 真跑过，不能只查回调（普通的日志数组不会触发 SwiftUI 刷新）。
      SourceTextView(
        text: $draft.text, submitsOnEnter: false, fontSize: draft.composing ? 15 : 14,
        onComposingChange: { draft.composing = $0 })
    }
  }

  private func undoKey(redo: Bool = false, in window: NSWindow) throws -> NSEvent {
    try #require(
      NSEvent.keyEvent(
        with: .keyDown, location: .zero, modifierFlags: redo ? [.command, .shift] : .command,
        timestamp: 0, windowNumber: window.windowNumber, context: nil, characters: "z",
        charactersIgnoringModifiers: redo ? "Z" : "z", isARepeat: false,
        keyCode: UInt16(kVK_ANSI_Z)))
  }

  private func find<T: NSView>(_ type: T.Type, in view: NSView?) -> T? {
    guard let view else { return nil }
    return (view as? T) ?? view.subviews.lazy.compactMap { find(type, in: $0) }.first
  }

  /// macOS 27：窗口自己排版的半路内容要改高度（启动器、翻译浮窗的 setContentHeight），要排完再改。没修时排完
  /// contentView 多出 / 少了一次改动量（变高 100 → 260 得 420，变矮 260 → 150 得 40：内容上下被裁），order 时玻璃底的
  /// 约束还会把窗口改成过时的高度（412 收起、变 172 再 order，窗口停在 250）。排版直接调 layoutIfNeeded（order 里也是它）；
  /// order 那段放在屏外、全透明、不当 key
  @Test func resizeDuringLayoutWaitsUntilLaidOut() {
    let content = Resizing()
    let panel = OverlayPanel(
      size: NSSize(width: 320, height: 100), autoHide: .clickOutside, isPinned: { false },
      content: ResizingView(model: content))
    content.resize = { [unowned panel] in panel.setContentHeight($0) }
    func fits(_ height: CGFloat) -> Bool {
      panel.frame.height == height && panel.contentView?.frame.size == panel.frame.size
    }
    for height: CGFloat in [260, 150, 330] {
      content.height = height
      panel.layoutIfNeeded()
      #expect(fits(height), "排版里改成 \(height)")
    }
    panel.setFrameOrigin(NSPoint(x: -30000, y: -30000))
    panel.alphaValue = 0
    for height: CGFloat in [412, 172] {
      content.height = height
      panel.orderFrontRegardless()
      #expect(fits(height), "order 里改成 \(height)")
      panel.orderOut(nil)
    }
    #expect(!panel.isVisible && !panel.isKeyWindow)
  }

  /// 露着的面板被别的东西改了帧（用户 2026-12-09 报启动器偶尔顶到屏幕最上面、高度停在旧值）：下一轮对回自己定的顶边和
  /// 内容要的高度，之后再改高度也按原来的顶边伸缩；收起再出现时不认上一次的顶边。屏外、全透明、不当 key
  @Test func displacedFrameReturnsToItsTop() {
    let content = Resizing()
    let panel = OverlayPanel(
      size: NSSize(width: 320, height: 100), autoHide: .clickOutside, isPinned: { false },
      content: ResizingView(model: content))
    content.resize = { [unowned panel] in panel.setContentHeight($0) }
    panel.setFrameOrigin(NSPoint(x: -30000, y: -30000))
    panel.alphaValue = 0
    panel.orderFrontRegardless()
    content.height = 150
    panel.layoutIfNeeded()
    let top = panel.frame.maxY
    #expect(panel.frame.height == 150)
    // 高度回到旧的 310、底边没动：顶边被顶上去 160
    var displaced = panel.frame
    displaced.size.height = 310
    panel.setFrame(displaced, display: false)
    for _ in 0..<3 { RunLoop.main.run(mode: .default, before: .now) }
    #expect(panel.frame.maxY == top && panel.frame.height == 150, "对回去：\(panel.frame)")
    content.height = 260
    panel.layoutIfNeeded()
    #expect(panel.frame.maxY == top && panel.frame.height == 260)
    // 收起之后代码挪了它（下次出现摆在别处），再露出来改高度按新的顶边
    panel.orderOut(nil)
    panel.setFrameOrigin(NSPoint(x: -30000, y: -31000))
    let moved = panel.frame.maxY
    panel.orderFrontRegardless()
    content.height = 120
    panel.layoutIfNeeded()
    #expect(panel.frame.maxY == moved && panel.frame.height == 120, "\(panel.frame)")
    panel.orderOut(nil)
    #expect(!panel.isVisible && !panel.isKeyWindow)
  }

  /// 内容要的高度带小数（翻译浮窗最高到可见区的 85%：985 × 0.85 = 837.25）：窗口的帧只落在整点上、往外取成 838，
  /// 不能当成「被别人改了」去对——那道保险一个高度只对一次，用在这上面以后真被改了就不管了（2026-12-27 自家日志里
  /// 一周八次「面板的帧被改了」都是它）。屏外、全透明、不当 key
  @Test func fractionalHeightIsNotADisplacement() {
    let panel = OverlayPanel(
      size: NSSize(width: 320, height: 100), autoHide: .clickOutside, isPinned: { false },
      content: Color.clear)
    panel.setFrameOrigin(NSPoint(x: -30000, y: -30000))
    panel.alphaValue = 0
    panel.orderFrontRegardless()
    defer { panel.orderOut(nil) }
    let top = panel.frame.maxY
    panel.setContentHeight(150.25)
    for _ in 0..<3 { RunLoop.main.run(mode: .default, before: .now) }
    let settled = panel.frame
    #expect(settled.height == 151 && settled.maxY == top, "往上取整、顶边不动：\(settled)")
    var displaced = settled
    displaced.size.height = 310
    panel.setFrame(displaced, display: false)
    for _ in 0..<3 { RunLoop.main.run(mode: .default, before: .now) }
    #expect(panel.frame == settled, "真被改了照样对回去：\(panel.frame)")
  }

  /// 卡片样式（bottomSpanning，#88 K2）：改高度时底边不动、往上长；内容贴底（长出来的那块在上面、卡不动）
  @Test func bottomSpanningGrowsUpward() throws {
    let panel = OverlayPanel(
      size: NSSize(width: 200, height: 56), bottomSpanning: true, autoHide: .clickOutside,
      isPinned: { false },
      content: VStack(spacing: 0) {
        Color(red: 0, green: 0, blue: 1).frame(height: 36)
        Color(red: 1, green: 0, blue: 0).frame(height: 56)
      })
    // 摆在所有屏外面：没有所在屏，只看底边
    panel.setFrame(NSRect(x: -20_000, y: -20_000, width: 200, height: 56), display: false)
    panel.setContentHeight(92)
    #expect(panel.frame.minY == -20_000 && panel.frame.height == 92)
    panel.setContentHeight(56)
    #expect(panel.frame.minY == -20_000 && panel.frame.height == 56)
    // 内容比窗口高（长高的那一拍）：贴着底边，底下的红条照样在
    func host(in view: NSView?) -> NSView? {
      guard let view else { return nil }
      if String(describing: type(of: view)).hasPrefix("PanelHost") { return view }
      return view.subviews.firstNonNil { host(in: $0) }
    }
    let content = try #require(host(in: panel.contentView))
    panel.contentView?.layoutSubtreeIfNeeded()
    let bitmap = try #require(content.bitmapImageRepForCachingDisplay(in: content.bounds))
    content.cacheDisplay(in: content.bounds, to: bitmap)
    let scale = CGFloat(bitmap.pixelsHigh) / content.bounds.height
    for y: CGFloat in [2, 28, 52] {
      let color = bitmap.colorAt(x: bitmap.pixelsWide / 2, y: Int(y * scale))?.usingColorSpace(
        .sRGB)
      #expect(
        (color?.redComponent ?? 0) > 0.8 && (color?.blueComponent ?? 1) < 0.2,
        "顶边往下 \(y) pt：\(String(describing: color))")
    }
  }

  /// 改高度的弹簧没走完就收起、马上又呼出（启动器停一下删光字、面板往回缩时 ⌥Space 两下）：呼出时顶掉弹簧要落到内容要的
  /// 高度，不停在半路——内容要的高度没再变，没人把它对回来，只剩搜索框、下面却多出一大块空白（2026-12-10 用户报）。
  /// 屏外摆出来；呼出那一步（placeForShow）会把面板摆到屏幕上，这里直接调它开头那一下
  @Test func showingAgainLandsAnUnfinishedResize() {
    guard !Style.reduceMotion else { return }  // 减弱动态效果时不走弹簧
    let content = Resizing()
    content.height = 400
    let panel = OverlayPanel(
      size: NSSize(width: 320, height: 400), autoHide: .clickOutside, isPinned: { false },
      content: ResizingView(model: content))
    content.resize = { [unowned panel] in panel.setContentHeight($0, animated: true) }
    panel.setFrameOrigin(NSPoint(x: -30000, y: -30000))
    panel.orderFrontRegardless()
    RunLoop.main.run(until: .now + 0.1)
    let top = panel.frame.maxY
    #expect(panel.frame.height == 400)
    // 往矮里走弹簧：内容一换就要，宿主排版时发的 onChange 排到下一轮（deferredUntilLaidOut），这一轮起步、还没走完
    content.height = 56
    panel.contentView?.layoutSubtreeIfNeeded()
    #expect(panel.frame.height == 400, "宿主排版时不改帧")
    RunLoop.main.run(mode: .default, before: .now)
    #expect(panel.frame.height > 56, "弹簧还没走完：\(panel.frame)")
    panel.orderOut(nil)
    panel.stopFrameAnimation()
    #expect(panel.frame.height == 56 && panel.frame.maxY == top, "落到内容要的高度：\(panel.frame)")
    RunLoop.main.run(until: .now + 1.2)
    #expect(panel.frame.height == 56, "顶掉的弹簧不再往窗口上写：\(panel.frame)")
  }

  /// 弹簧刚往高里起步（第一拍还没到，帧还是原来的高）就又要回原来的高度：照样回去，不跟着弹簧停在高的那头——2026-12-11
  /// 用户录屏：启动器打 z 马上删掉，只剩搜索框、下面一大块空白。⌘Y 大卡在两条之间来回换（move）同一个道理。屏外、真跑弹簧
  @Test func goingBackBeforeTheFirstTickLands() {
    guard !Style.reduceMotion else { return }  // 减弱动态效果时不走弹簧
    let panel = OverlayPanel(
      size: NSSize(width: 320, height: 56), autoHide: .clickOutside, isPinned: { false },
      content: Color.clear)
    panel.setFrameOrigin(NSPoint(x: -30000, y: -30000))
    panel.orderFrontRegardless()
    defer { panel.orderOut(nil) }
    RunLoop.main.run(until: .now + 0.1)
    let start = panel.frame
    panel.setContentHeight(400, animated: true)
    #expect(panel.frame.height == 56, "弹簧刚起步")
    panel.setContentHeight(56)  // 连着打字：不动画
    // 看 0.6 s 时：弹簧早停了，又还没到「该停稳了查一次」的 1.2 s（那道保险会把它对回来，这里要的是当场就对）
    RunLoop.main.run(until: .now + 0.6)
    #expect(panel.frame == start, "回到搜索框那么高：\(panel.frame)")
    RunLoop.main.run(until: .now + 0.7)
    var wider = start
    wider.size.width = 500
    panel.move(to: wider, animated: true)
    #expect(panel.frame == start, "弹簧刚起步")
    panel.move(to: start, animated: false)
    RunLoop.main.run(until: .now + 0.6)
    #expect(panel.frame == start, "回到原来那条：\(panel.frame)")
  }

  /// 往矮里收的弹簧最后不到 1 pt 不拖到弹簧完全停稳才补：窗口的边按整点往外取，原来停在多 1 pt 的地方约 0.3 s，收完又往上
  /// 缩一点（2026-12-11 用户录屏，启动器删光字；142 → 56 屏外实测 174 ms 到 57、491 ms 才到 56）。屏外、真跑弹簧
  @Test func shrinkingLandsWithoutALateStep() {
    guard !Style.reduceMotion else { return }  // 减弱动态效果时不走弹簧
    let panel = OverlayPanel(
      size: NSSize(width: 320, height: 142), autoHide: .clickOutside, isPinned: { false },
      content: Color.clear)
    panel.setFrameOrigin(NSPoint(x: -30000, y: -30000))
    panel.orderFrontRegardless()
    defer { panel.orderOut(nil) }
    RunLoop.main.run(until: .now + 0.1)
    let top = panel.frame.maxY
    panel.setContentHeight(56, animated: true)
    RunLoop.main.run(until: .now + 0.4)
    #expect(panel.frame.height == 56 && panel.frame.maxY == top, "收完就在 56：\(panel.frame)")
  }

  /// 快速改查询词时面板的帧（随机测试）：内容要的高度一会儿高一会儿矮，有的带弹簧、有的不带，有一半是窗口改了大小、宿主排版
  /// 时 SwiftUI 顺手出内容才发的 onChange——正式版就是这样把启动器顶出屏幕、盖住菜单栏的（2026-12-11 用户录屏；这时改帧，
  /// 宿主重入排版、SwiftUI 跳过这一趟，窗口底边不动、顶边往上冲，屏外照样复现）。每一次改帧都不在宿主排版的半路、顶边一直
  /// 不动，最后停在内容要的高度；停稳后被别人改了照样对回去（自己的弹簧都数回了 0）。屏外、真跑弹簧，种子固定
  @Test(arguments: [1, 2, 3, 4, 5, 6]) func rapidHeightChangesKeepTheTop(seed: Int) {
    guard !Style.reduceMotion else { return }  // 减弱动态效果时不走弹簧
    final class Frames {
      weak var panel: OverlayPanel?
      var wrong: [String] = []
    }
    var random = SeededRandom(seed: seed)
    let content = Resizing()
    content.height = 56
    let panel = OverlayPanel(
      size: NSSize(width: 320, height: 56), autoHide: .clickOutside, isPinned: { false },
      content: ResizingView(model: content))
    var animated = false
    content.resize = { [unowned panel] in panel.setContentHeight($0, animated: animated) }
    panel.setFrameOrigin(NSPoint(x: -30000, y: -30000))
    panel.orderFrontRegardless()
    RunLoop.main.run(until: .now + 0.1)
    let top = panel.frame.maxY
    let frames = Frames()
    frames.panel = panel
    let observers = [NSWindow.didResizeNotification, NSWindow.didMoveNotification].map { name in
      NotificationCenter.default.addObserver(forName: name, object: panel, queue: nil) { _ in
        MainActor.assumeIsolated {
          guard let panel = frames.panel else { return }
          if panel.hostLayoutDepth > 0 || abs(panel.frame.maxY - top) > 0.5 {
            frames.wrong.append("宿主排版 \(panel.hostLayoutDepth) 层：\(panel.frame)")
          }
        }
      }
    }
    defer {
      observers.forEach(NotificationCenter.default.removeObserver)
      panel.orderOut(nil)
    }
    for _ in 0..<40 {
      animated = Bool.random(using: &random)
      let height = ([56, 160, 382, 397] as [CGFloat]).randomElement(using: &random)!
      let resized = height != content.height && Bool.random(using: &random)
      content.height = height
      if resized {
        // 窗口改了大小（弹簧的一拍：顶边不动、高 1 pt），宿主排版时 SwiftUI 才出这次的内容、发 onChange
        var frame = panel.frame
        frame.origin.y -= 1
        frame.size.height += 1
        panel.setFrame(frame, display: false)
        panel.contentView?.layoutSubtreeIfNeeded()
      }
      RunLoop.main.run(until: .now + [0, 0.003, 0.016, 0.05].randomElement(using: &random)!)
    }
    RunLoop.main.run(until: .now + 1.3)  // 比面板弹簧最长的停稳时间（1.2 s）多一点
    #expect(frames.wrong.isEmpty, "种子 \(seed)：\(frames.wrong.prefix(5))")
    #expect(
      panel.frame.maxY == top && panel.frame.height == content.height,
      "种子 \(seed)：要 \(content.height)，停在 \(panel.frame)")
    var displaced = panel.frame
    displaced.size.height += 100
    panel.setFrame(displaced, display: false)
    for _ in 0..<3 { RunLoop.main.run(mode: .default, before: .now) }
    #expect(panel.frame.maxY == top && panel.frame.height == content.height, "对回去：\(panel.frame)")
  }

  /// 内容比窗口高（变高时内容先换、窗口后长那两三帧）：贴着顶边、多出的往下裁，不上下居中——宿主原来居中，启动器打第一个
  /// 字时搜索框先往上窜 18 pt、底栏露出半截（2026-12-10 用户录屏）。屏外、不显示
  @Test func overflowingContentStaysAtTheTop() throws {
    let panel = OverlayPanel(
      size: NSSize(width: 200, height: 56), autoHide: .clickOutside, isPinned: { false },
      content: VStack(spacing: 0) {
        Color(red: 1, green: 0, blue: 0).frame(height: 56)
        Spacer(minLength: 0)
        Color(red: 0, green: 0, blue: 1).frame(height: 36)
      })
    func host(in view: NSView?) -> NSView? {
      guard let view else { return nil }
      if String(describing: type(of: view)).hasPrefix("PanelHost") { return view }
      return view.subviews.firstNonNil { host(in: $0) }
    }
    let content = try #require(host(in: panel.contentView))
    panel.contentView?.layoutSubtreeIfNeeded()
    #expect(content.bounds.height == 56)
    let bitmap = try #require(content.bitmapImageRepForCachingDisplay(in: content.bounds))
    content.cacheDisplay(in: content.bounds, to: bitmap)
    let scale = CGFloat(bitmap.pixelsHigh) / content.bounds.height
    for y: CGFloat in [2, 28, 52] {  // 从顶边往下数，都该是红的（居中时 38 往下是蓝的）
      let color = bitmap.colorAt(x: bitmap.pixelsWide / 2, y: Int(y * scale))?.usingColorSpace(
        .sRGB)
      #expect(
        (color?.redComponent ?? 0) > 0.8 && (color?.blueComponent ?? 1) < 0.2,
        "顶边往下 \(y) pt：\(String(describing: color))")
    }
  }

  /// 内容比窗口矮（变矮时内容先换、窗口后缩那一段：主界面从「端口 / IP」退回格子、提示行收起）：照样贴着顶边，不上下居中——
  /// 居中的话自然高度的内容（没有 Spacer 撑满）先往下掉一截、再跟着窗口升回来（2026-12-10）。屏外摆出来、真跑弹簧，逐拍记
  @Test func shrinkingContentStaysAtTheTop() throws {
    guard !Style.reduceMotion else { return }  // 减弱动态效果时不走弹簧
    let model = Shrinking()
    let panel = OverlayPanel(
      size: NSSize(width: 200, height: 292), autoHide: .clickOutside, isPinned: { false },
      content: ShrinkingView(model: model))
    model.resize = { [unowned panel] in panel.setContentHeight($0, animated: true) }
    panel.setFrameOrigin(NSPoint(x: -30000, y: -30000))
    panel.orderFrontRegardless()
    defer { panel.orderOut(nil) }
    RunLoop.main.run(until: .now + 0.1)
    #expect(model.tops.last == 0, "排好时贴着顶边：\(model.tops)")
    var heights: Set<CGFloat> = []
    model.tops = []
    model.tall = false
    let end = Date().addingTimeInterval(0.6)
    while Date() < end {
      heights.insert(panel.frame.height)
      RunLoop.main.run(mode: .default, before: Date().addingTimeInterval(0.002))
    }
    #expect(heights.count > 2, "窗口高度没有中间值：弹簧没跑")
    #expect(panel.frame.height == 92)
    // 只在位置变了时报：一路贴着顶边就一次都不报
    #expect(model.tops.allSatisfy { $0 == 0 }, "顶上那条一路贴着顶边：\(model.tops)")
  }

  @Test func undoAndRedoKeysReachTheFocusedInput() throws {
    let draft = Draft()
    let panel = OverlayPanel(
      size: NSSize(width: 400, height: 260), autoHide: .clickOutside, isPinned: { false },
      content: VStack {
        CommandTextField(
          text: Binding {
            draft.name
          } set: {
            draft.name = $0
          }, placeholder: "名称")
        SourceTextView(
          text: Binding {
            draft.text
          } set: {
            draft.text = $0
          }, submitsOnEnter: false)
      })
    panel.contentView?.layoutSubtreeIfNeeded()
    #expect(!panel.isVisible && !panel.isKeyWindow)
    func press(redo: Bool = false) throws -> Bool {
      panel.performKeyEquivalent(with: try undoKey(redo: redo, in: panel))
    }
    func insert(_ text: String, into view: NSTextView) {
      view.insertText(text, replacementRange: NSRange(location: NSNotFound, length: 0))
    }
    // 多行输入框
    let editor = try #require(find(SourceTextView.FocusTextView.self, in: panel.contentView))
    #expect(panel.makeFirstResponder(editor) && editor.string == "原文")
    #expect(panel.focusedTextUndo === editor.undoManager)
    #expect(try !press() && !press(redo: true))  // 没有可撤销 / 重做的：不算处理了
    insert("加的字", into: editor)
    #expect(draft.text == "原文加的字")
    #expect(try press() && draft.text == "原文" && editor.string == "原文")
    #expect(try press(redo: true) && draft.text == "原文加的字")
    #expect(try !press(redo: true))
    // 单行输入框：字段编辑器自己的栈，多行框里打的字不动
    let field = try #require(find(CommandTextField.FocusField.self, in: panel.contentView))
    #expect(panel.makeFirstResponder(field))
    let fieldEditor = try #require(field.currentEditor() as? NSTextView)
    insert("片段名", into: fieldEditor)
    #expect(draft.name == "片段名")
    #expect(try press() && draft.name == "" && draft.text == "原文加的字")
    #expect(try press(redo: true) && draft.name == "片段名")
    // 焦点不在输入框里：不归这条路（照原来的走）；别的键也不归它
    panel.makeFirstResponder(nil)
    #expect(OverlayPanel.undoRedo(try undoKey(in: panel), in: panel) == nil)
    #expect(panel.makeFirstResponder(editor))
    let other = try #require(
      NSEvent.keyEvent(
        with: .keyDown, location: .zero, modifierFlags: .command, timestamp: 0,
        windowNumber: panel.windowNumber, context: nil, characters: "c",
        charactersIgnoringModifiers: "c", isARepeat: false, keyCode: UInt16(kVK_ANSI_C)))
    #expect(OverlayPanel.undoRedo(other, in: panel) == nil)
    let optioned = try #require(
      NSEvent.keyEvent(
        with: .keyDown, location: .zero, modifierFlags: [.command, .option], timestamp: 0,
        windowNumber: panel.windowNumber, context: nil, characters: "z",
        charactersIgnoringModifiers: "z", isARepeat: false, keyCode: UInt16(kVK_ANSI_Z)))
    #expect(OverlayPanel.undoRedo(optioned, in: panel) == nil)
  }

  /// 组字开始、确认、撤掉（给空的）、焦点走了：每次变了才报；组着的拼音不进绑定（不然一撤掉，绑定里留着拼音）
  @Test func composingIsReportedWhileTextStaysUncommitted() throws {
    final class Log {
      var multi: [Bool] = []
      var single: [Bool] = []
    }
    let log = Log()
    let draft = Draft()
    draft.text = ""
    let panel = OverlayPanel(
      size: NSSize(width: 400, height: 260), autoHide: .clickOutside, isPinned: { false },
      content: VStack {
        CommandTextField(
          text: Binding {
            draft.name
          } set: {
            draft.name = $0
          }, placeholder: "", onComposingChange: { log.single.append($0) })
        SourceTextView(
          text: Binding {
            draft.text
          } set: {
            draft.text = $0
          }, submitsOnEnter: false, onComposingChange: { log.multi.append($0) })
      })
    panel.contentView?.layoutSubtreeIfNeeded()
    let none = NSRange(location: NSNotFound, length: 0)
    func mark(_ text: String, in view: NSTextView) {
      view.setMarkedText(
        text, selectedRange: NSRange(location: (text as NSString).length, length: 0),
        replacementRange: none)
    }
    func spin() {
      for _ in 0..<5 { RunLoop.main.run(mode: .default, before: Date.now.addingTimeInterval(0.01)) }
    }
    // 多行输入框：在 NSTextView 子类里当场报
    let editor = try #require(find(SourceTextView.FocusTextView.self, in: panel.contentView))
    #expect(panel.makeFirstResponder(editor))
    mark("n", in: editor)
    mark("ni", in: editor)
    #expect(log.multi == [true] && editor.string == "ni" && draft.text == "")
    editor.insertText("你", replacementRange: none)
    #expect(log.multi == [true, false] && draft.text == "你")
    mark("h", in: editor)
    mark("", in: editor)
    #expect(log.multi == [true, false, true, false] && draft.text == "你")
    // 单行输入框：组字改的是窗口共用的字段编辑器，听它的选区变化
    let field = try #require(find(CommandTextField.FocusField.self, in: panel.contentView))
    #expect(panel.makeFirstResponder(field))
    let fieldEditor = try #require(field.currentEditor() as? NSTextView)
    mark("n", in: fieldEditor)
    #expect(log.single == [true] && draft.name == "")
    mark("", in: fieldEditor)
    spin()
    #expect(log.single == [true, false] && draft.name == "")
    mark("h", in: fieldEditor)
    fieldEditor.insertText("好", replacementRange: none)
    spin()
    #expect(log.single == [true, false, true, false] && draft.name == "好")
    // 组字中焦点走了：不再算在组字
    mark("a", in: fieldEditor)
    #expect(log.single.last == true)
    #expect(panel.makeFirstResponder(editor))
    spin()
    #expect(log.single.last == false)
    #expect(log.multi == [true, false, true, false])
  }

  /// issue #30：组字一开始就报「在组字」，外面藏占位的 @State 跟着变、SwiftUI 重画一轮——这一轮里输入框不能拿绑定里的
  /// 旧字（组着的字确认前不进绑定）把框里的盖掉，不然输入法组到一半的拼音被冲掉：打 zhe 只剩 he，每个字的第一个字母都丢。
  /// 便签的标题框（CommandTextField）也一样：组字中写 stringValue 会先把拼音当字母确认掉，打成「z和」。
  /// 用真的面板和视图：快速记一条的正文（SourceTextView）、便签的标题（CommandTextField）和正文（NoteTextView，
  /// 本来就认 reported、没坏，一起锁住），空着时开始组字、已经有字时再组一次
  @Test func composingSurvivesTheRedrawItTriggers() throws {
    let store = try NoteStore(db: Database(path: ":memory:"))
    let capture = NoteCaptureModel(store: store)
    let id = store.create(now: .now).id
    let panel = OverlayPanel(
      size: NSSize(width: Style.listPanelWidth, height: 520), autoHide: .clickOutside,
      isPinned: { false },
      content: VStack {
        NoteCaptureView(model: capture)
        NoteEditing(store: store, id: id)
      })
    panel.contentView?.layoutSubtreeIfNeeded()
    let none = NSRange(location: NSNotFound, length: 0)
    func mark(_ text: String, in view: NSTextView) {
      view.setMarkedText(
        text, selectedRange: NSRange(location: (text as NSString).length, length: 0),
        replacementRange: none)
    }
    func spin() {
      for _ in 0..<5 { RunLoop.main.run(mode: .default, before: Date.now.addingTimeInterval(0.01)) }
      panel.contentView?.layoutSubtreeIfNeeded()
    }
    /// 空着时组 zhe、确认成「这」，再组 s：每一步重画之后拼音都还在框里
    func typePinyin(in view: NSTextView, _ name: Comment) {
      for pinyin in ["z", "zh", "zhe"] {
        mark(pinyin, in: view)
        spin()
        #expect(view.hasMarkedText() && view.string == pinyin, name)
      }
      view.insertText("这", replacementRange: none)
      spin()
      #expect(!view.hasMarkedText() && view.string == "这", name)
      mark("s", in: view)
      spin()
      #expect(view.hasMarkedText() && view.string == "这s", name)
      view.insertText("是", replacementRange: none)
      spin()
      #expect(view.string == "这是", name)
    }
    let captureEditor = try #require(find(SourceTextView.FocusTextView.self, in: panel.contentView))
    #expect(panel.makeFirstResponder(captureEditor))
    typePinyin(in: captureEditor, "快速记一条的正文")
    #expect(capture.draft == "这是")
    // 外面真改了的照样换（组字中点了「记下」：草稿清空），拼音不留在框里
    mark("x", in: captureEditor)
    capture.draft = ""
    spin()
    #expect(!captureEditor.hasMarkedText() && captureEditor.string == "")
    // 第一个是快速记一条自己的标题框（没接 onComposingChange），要的是便签的那个
    func fields(in view: NSView) -> [CommandTextField.FocusField] {
      [view as? CommandTextField.FocusField].compactMap { $0 } + view.subviews.flatMap(fields)
    }
    let content = try #require(panel.contentView)
    let title = try #require(fields(in: content).last)
    #expect(panel.makeFirstResponder(title))
    let titleEditor = try #require(title.currentEditor() as? NSTextView)
    typePinyin(in: titleEditor, "便签的标题")
    #expect(store.note(id)?.title == "这是")
    let body = try #require(find(NoteTextView.self, in: panel.contentView))
    #expect(panel.makeFirstResponder(body))
    typePinyin(in: body, "便签的正文")
    store.flush()
    #expect(store.note(id)?.body == "这是")
  }

  /// 便签的标题框和正文框，写进仓库、按仓库里的这条重画（同全部便签窗口、屏幕边缘那叠）
  private struct NoteEditing: View {
    let store: NoteStore
    let id: String
    var body: some View {
      if let note = store.note(id) {
        NoteTitleField(
          note: note, setTitle: { store.setTitle($0, of: id) }, onCommand: { _ in false })
        NoteBodyField(
          note: note, fontSize: 15, margin: 18, setBody: { store.setBody($0, of: id) },
          onOverflow: {}
        )
        .frame(height: 120)
      }
    }
  }

  /// 每个字的首个拼音、后续拼音、确认 / 取消后再组字，都要经得住 SwiftUI 更新；选中文字重输也一样。
  @Test func swiftUIUpdatesPreserveMarkedText() throws {
    let draft = ComposingDraft()
    let panel = OverlayPanel(
      size: NSSize(width: 400, height: 260), autoHide: .clickOutside, isPinned: { false },
      content: ComposingView(draft: draft))
    panel.contentView?.layoutSubtreeIfNeeded()
    let editor = try #require(find(SourceTextView.FocusTextView.self, in: panel.contentView))
    #expect(panel.makeFirstResponder(editor))
    let none = NSRange(location: NSNotFound, length: 0)
    func refresh() {
      panel.layoutIfNeeded()
      #expect(editor.font?.pointSize == (draft.composing ? 15 : 14))
      #expect(!panel.isVisible && !panel.isKeyWindow)
    }
    func mark(_ pinyin: String, after prefix: String) {
      editor.setMarkedText(
        pinyin, selectedRange: NSRange(location: pinyin.utf16.count, length: 0),
        replacementRange: none)
      refresh()
      #expect(draft.composing && editor.hasMarkedText())
      #expect(draft.text == prefix && editor.string == prefix + pinyin)
      #expect(
        editor.markedRange() == NSRange(location: prefix.utf16.count, length: pinyin.utf16.count))
      #expect(editor.selectedRange() == NSRange(location: editor.string.utf16.count, length: 0))
    }
    for (pinyin, character) in [("zhe", "这"), ("shi", "是"), ("shen", "什"), ("me", "么")] {
      let prefix = draft.text
      for count in 1...pinyin.count { mark(String(pinyin.prefix(count)), after: prefix) }
      editor.insertText(character, replacementRange: none)
      refresh()
      #expect(!draft.composing && !editor.hasMarkedText())
      #expect(draft.text == prefix + character && editor.string == draft.text)
    }
    #expect(draft.text == "这是什么")
    mark("qu", after: "这是什么")
    editor.setMarkedText("", selectedRange: NSRange(location: 0, length: 0), replacementRange: none)
    refresh()
    #expect(!draft.composing && !editor.hasMarkedText())
    #expect(draft.text == "这是什么" && editor.string == draft.text)
    // 从绑定换成非空文字照常生效；选中末字后组字，不让旧文把候选盖回去。
    draft.text = "重输字"
    refresh()
    #expect(editor.string == "重输字")
    editor.setSelectedRange(NSRange(location: 2, length: 1))
    editor.setMarkedText(
      "z", selectedRange: NSRange(location: 1, length: 0), replacementRange: none)
    refresh()
    #expect(draft.text == "重输字" && editor.string == "重输z" && editor.hasMarkedText())
    editor.insertText("中", replacementRange: none)
    refresh()
    #expect(draft.text == "重输中" && editor.string == draft.text && !draft.composing)
    draft.text = ""
    refresh()
    #expect(editor.string.isEmpty)
  }
}
