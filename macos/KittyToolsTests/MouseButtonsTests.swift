// 鼠标中键、侧键当快捷键（issue #92）：键和修饰键的写法、偏好里那一段、按下抬起成对吞、归不归 Kitty、哪个进程让出哪几颗、
// 拦截只收中键和侧键、设置页那一节列哪几行和橙字、速查表的按法。平时的单测不建拦截、不发事件、不写偏好；
// 文件末尾另有按需的实机自检 MouseButtonsLiveTests（发合成的鼠标键，跑之前先问用户）。

import AppKit
import Carbon.HIToolbox
import CoreGraphics
import Synchronization
import Testing

@testable import KittyTools

@MainActor
struct MouseButtonsTests {
  private func button(_ number: Int, _ modifiers: Int = 0) -> MouseButton {
    MouseButton(number: number, modifiers: UInt32(modifiers))!
  }

  // MARK: 键

  @Test func buttonsFromEvents() {
    // CGEvent 的 buttonNumber 从 0 数：2 是中键、3 / 4 是两颗侧键；左右键不能设
    #expect(MouseButton(buttonNumber: 2, flags: []) == button(3))
    #expect(MouseButton(buttonNumber: 3, flags: [.maskAlternate]) == button(4, optionKey))
    #expect(
      MouseButton(buttonNumber: 4, flags: [.maskCommand, .maskShift, .maskControl])
        == button(5, cmdKey | shiftKey | controlKey))
    #expect(MouseButton(buttonNumber: 0, flags: []) == nil)
    #expect(MouseButton(buttonNumber: 1, flags: []) == nil)
    #expect(MouseButton(buttonNumber: 40, flags: []) == nil)
    // 大写锁定、fn、数字键盘这些位不算修饰键
    #expect(
      MouseButton(buttonNumber: 3, flags: [.maskAlphaShift, .maskSecondaryFn, .maskNumericPad])
        == button(4))
  }

  @Test func keysRoundTrip() {
    for key in ["3", "4", "5", "9", "4.\(optionKey)", "3.\(cmdKey | shiftKey)"] {
      #expect(MouseButton(key: key)?.key == key)
    }
    // 左右键、超出的号、不认识的修饰键位、乱写的都不认
    for key in ["1", "2", "33", "4.1", "4.", "x", "4.2048.1", ""] {
      #expect(MouseButton(key: key) == nil, "\(key)")
    }
  }

  @Test func names() {
    #expect(button(3).display == "中键")
    #expect(button(4).display == "侧键 4")
    #expect(button(5, optionKey | cmdKey).display == "⌥⌘侧键 5")
    #expect(button(6).display == "鼠标键 6")
    #expect(KeyCombo.caps(button(4, controlKey).display) == ["⌃", "侧键 4"])
    // 按键号排，同一颗键不带修饰键的在前
    #expect(
      [button(5), button(4, optionKey), button(3), button(4)].sorted() == [
        button(3), button(4), button(4, optionKey), button(5),
      ])
  }

  // MARK: 偏好里那一段

  @Test func bindingsParseAndWriteBack() {
    let text = [
      "5=command:system.lock", "4=action:clipboard", "4=action:launcher",
      "3.\(optionKey)=keys:13.256",
      "9=system:mute", "nonsense", "77=action:clipboard", "4.\(cmdKey)=action:nothing",
    ].joined(separator: "\n")
    var bindings = MouseButtonBindings(text: text)
    #expect(bindings[button(4)] == .action(.clipboard))  // 同一颗写了两行只认第一行
    #expect(bindings[button(5)] == .command("system.lock"))
    // 发送快捷键、系统动作（2026-12-18 起收）
    #expect(bindings[button(3, optionKey)] == .keys(HotKey(keyCode: 13, modifiers: 256)))
    #expect(bindings[button(9)] == .system(.mute))
    #expect(bindings.buttons == [button(3, optionKey), button(4), button(5), button(9)])
    // 写回：认得的按键号排，认不出的照原来的先后在后面
    #expect(
      bindings.text
        == [
          "3.\(optionKey)=keys:13.256", "4=action:clipboard", "5=command:system.lock",
          "9=system:mute", "77=action:clipboard", "4.\(cmdKey)=action:nothing",
        ].joined(separator: "\n"))
    // 改一颗
    bindings[button(9)] = .action(.launcher)
    bindings[button(4)] = nil
    bindings[button(5)] = .system(.missionControl)
    #expect(bindings.buttons == [button(3, optionKey), button(5), button(9)])
    #expect(bindings.text.contains("5=system:missionControl"))
    #expect(bindings.text.contains("9=action:launcher"))
    // 选了「发送快捷键」还没录：存着，但不听
    let unrecorded = MouseButtonBindings(text: "4=keys:\n5=system:fullscreen")
    #expect(unrecorded[button(4)] == .keys(nil))
    #expect(unrecorded.text == "4=keys:\n5=system:fullscreen")
    #expect(Array(unrecorded.active.keys) == [button(5)])
    #expect(MouseButtonBindings(text: "").text == "")
    // 同一颗键换个写法也只认第一行（写回时不丢第一行）
    let twice = MouseButtonBindings(text: "4.0=action:clipboard\n4=action:launcher")
    #expect(twice[button(4)] == .action(.clipboard))
    #expect(twice.text == "4=action:clipboard")
  }

  /// 录制框录好发送的快捷键：从偏好现读、只改那一颗、写回
  @Test func changeWritesOneButton() throws {
    let suite = TestDefaults.name("kitty-mouse-change")
    let defaults = try #require(UserDefaults(suiteName: suite))
    defer { TestDefaults.remove(suite) }
    defaults.set("4=action:clipboard", forKey: Prefs.mouseButtonBindings)
    let right = HotKey(keyCode: UInt32(kVK_RightArrow), modifiers: UInt32(controlKey))
    MouseButtonBindings.change(button(5), to: .keys(right), in: defaults)
    #expect(
      defaults.string(forKey: Prefs.mouseButtonBindings)
        == "4=action:clipboard\n5=keys:\(kVK_RightArrow).\(controlKey)")
    MouseButtonBindings.change(button(5), to: nil, in: defaults)
    #expect(defaults.string(forKey: Prefs.mouseButtonBindings) == "4=action:clipboard")
  }

  // MARK: 拦截线程

  /// 吞了按下就吞它的拖动和抬起，放了按下就整次放行；上一次的抬起丢了，下一次按下重新算
  @Test func pressesArePaired() {
    var capture = MouseCapture()
    func press(_ phase: MouseCapture.Phase, _ button: Int64, takes: Bool) -> Bool {
      capture.event(phase, button: button, takes: takes)
    }
    #expect(press(.down, 3, takes: true))
    #expect(press(.drag, 3, takes: false))  // 拖动、抬起跟着按下走，不看 takes
    #expect(!press(.drag, 2, takes: true))  // 别的键按着拖
    #expect(press(.up, 3, takes: false))
    #expect(!press(.up, 3, takes: true))  // 抬过了，没头的抬起放行
    #expect(!press(.down, 2, takes: false))
    #expect(!press(.drag, 2, takes: true))
    #expect(!press(.up, 2, takes: true))
    // 抬起丢了：下一次按下不归 Kitty，这一次的抬起放行（不白吞）
    #expect(press(.down, 4, takes: true))
    #expect(!press(.down, 4, takes: false))
    #expect(!press(.up, 4, takes: true))
    #expect(capture.held.isEmpty)
  }

  @Test func routeTakes() {
    var route = MouseRoute(bound: [button(4), button(3, optionKey)], yields: [42: [button(4)]])
    #expect(route.takes(button(4), pid: 7))
    #expect(!route.takes(button(4), pid: 42))  // 这个进程让出了这颗
    #expect(route.takes(button(3, optionKey), pid: 42))
    #expect(!route.takes(button(3), pid: 7))  // 修饰键要完全对上
    #expect(!route.takes(button(5), pid: 7))
    route.paused = true
    #expect(!route.takes(button(4), pid: 7))
  }

  /// 会吞事件的拦截只收中键和侧键（企业微信卡顿之后的规矩：普通点击、拖动、指针移动、滚轮都不经过它）
  @Test func tapOnlySeesOtherButtons() {
    // 拖动在另一个平时关着的拦截里（对标排查 input-A2）
    #expect(MouseButtons.dragMask == 1 << CGEventMask(CGEventType.otherMouseDragged.rawValue))
    let mask = MouseButtons.mask
    #expect(mask & MouseButtons.dragMask == 0)
    for type: CGEventType in [.otherMouseDown, .otherMouseUp] {
      #expect(mask & (1 << CGEventMask(type.rawValue)) != 0)
    }
    for type: CGEventType in [
      .leftMouseDown, .leftMouseUp, .leftMouseDragged, .rightMouseDown, .rightMouseUp,
      .rightMouseDragged, .mouseMoved, .scrollWheel, .keyDown, .keyUp, .flagsChanged,
    ] {
      #expect(mask & (1 << CGEventMask(type.rawValue)) == 0, "\(type.rawValue)")
    }
  }

  // MARK: 让出

  @Test func yieldsFollowBlockListAndBuiltIns() {
    let active: [MouseButton: TrackpadGestureTarget] = [
      button(4): .action(.clipboard), button(5): .action(.launcher),
      button(3): .command("system.lock"),
    ]
    let apps: [Int32: (id: String, category: String?)] = [
      1: ("com.google.Chrome", nil),
      2: ("org.blenderfoundation.blender", "public.app-category.graphics-design"),
      3: ("com.apple.TextEdit", nil),
      4: ("com.vmware.fusion", nil),
      5: ("com.example.game", "public.app-category.action-games"),
      6: ("com.example.notes", nil),
    ]
    let blocked = [
      "com.google.Chrome|clipboard", "org.blenderfoundation.blender",
      "com.example.notes|nothing",
    ]
    let yields = MouseButtons.yields(apps: apps, active: active, blocked: blocked)
    // 只停一个动作：只让出设成它的那颗；命令只跟「全部」
    #expect(yields[1] == [button(4)])
    #expect(yields[2] == [button(3), button(4), button(5)])
    #expect(yields[3] == nil)
    // 虚拟机、游戏：全让出
    #expect(yields[4] == [button(3), button(4), button(5)])
    #expect(yields[5] == [button(3), button(4), button(5)])
    // 发送快捷键、系统动作同命令：只跟「全部」
    let sent = MouseButtons.yields(
      apps: apps,
      active: [button(6): .keys(HotKey(keyCode: 13, modifiers: 256)), button(7): .system(.mute)],
      blocked: blocked)
    #expect(sent[1] == nil)
    #expect(sent[2] == [button(6), button(7)])
    // 名单里那一条停的动作都认不出：当没停
    #expect(yields[6] == nil)
    #expect(MouseButtons.yields(apps: apps, active: [:], blocked: blocked).isEmpty)
  }

  @Test func otherTools() {
    let names = MouseButtons.runningOtherTools([
      ("com.nuebling.mac-mouse-fix.helper", "Mac Mouse Fix Helper"), ("com.apple.Safari", "Safari"),
      ("com.hegenberg.BetterTouchTool", nil), (nil, "x"),
    ])
    #expect(names == ["Mac Mouse Fix Helper", "com.hegenberg.BetterTouchTool"])
  }

  // MARK: 设置页、速查表

  @Test func sectionRows() {
    let bindings = MouseButtonBindings(text: "4=action:clipboard\n7.\(optionKey)=action:launcher")
    #expect(
      MouseButtonsSection.rows(bindings: bindings, pending: nil) == [
        button(3), button(4), button(5), button(7, optionKey),
      ])
    #expect(
      MouseButtonsSection.rows(bindings: bindings, pending: button(4, cmdKey)) == [
        button(3), button(4), button(4, cmdKey), button(5), button(7, optionKey),
      ])
    #expect(MouseButtonsSection.rows(bindings: .init(text: ""), pending: button(3)).count == 3)
  }

  @Test func sectionWarning() {
    // 没设键：不提授权、不提别的工具
    #expect(MouseButtonsSection.warning(status: .off, others: ["X"], bound: false) == nil)
    #expect(MouseButtonsSection.warning(status: .running, others: [], bound: true) == nil)
    let permission = MouseButtonsSection.warning(status: .needsPermission, others: [], bound: true)
    #expect(permission?.contains("辅助功能") == true)
    let both = MouseButtonsSection.warning(status: .failed, others: ["A", "B"], bound: true)
    #expect(both?.contains("「A」「B」") == true)
    #expect(both?.split(separator: "\n").count == 2)
  }

  @Test func cheatSheetListsMouseButtons() {
    let keys = ShortcutsSheet.keys(
      of: .clipboard,
      mouse: "4=action:clipboard\n5=action:launcher\n3.\(optionKey)=action:clipboard")
    #expect(Array(keys.suffix(2)) == ["⌥中键", "侧键 4"])
    #expect(!ShortcutsSheet.keys(of: .clipboard, mouse: "").contains("侧键 4"))
  }
}

/// 按需的实机自检（TEST_RUNNER_KITTY_LIVE_MOUSE_BUTTONS=1；要测试宿主有「辅助功能」授权；**跑之前先问用户**，手离开鼠标）：
/// 真的建拦截（绑定在临时偏好域里：第 9 颗键 → 打开主界面，只记下、不真的打开），在屏幕左上角摆一扇 40 × 40 的小窗口约两秒
/// （合成的键送到它这里，事件上的目标进程就是本进程，好试停用名单），往它上面发带记号的**合成**第 9 颗键：设了的吞掉、做了一次；
/// 修饰键对不上的、停着的、这个进程在停用名单里的放过去。**放过去的也到不了任何窗口**：先建一个探针拦截（排在鼠标按键那一处
/// 后面），带记号的一律记下、吞掉（mac-overlay-panel §11：实机自检里只发会被吞掉的合成键）。改了 Shell/MouseButtons.swift 后、
/// 每个 macOS 大版本跑一遍
@MainActor
struct MouseButtonsLiveTests {
  private final class Probe: Sendable {
    let passed = Mutex<[Int64]>([])
  }

  nonisolated static let marker: Int64 = 0x4B54_4D42

  @Test(.enabled(if: ProcessInfo.processInfo.environment["KITTY_LIVE_MOUSE_BUTTONS"] == "1"))
  func liveSwallowsBoundButton() async throws {
    try #require(Permissions.isAccessibilityTrusted, "测试宿主没有「辅助功能」授权")
    // 探针拦截先建：鼠标按键那一处后建、头插，排在它前面；它放过去的才到这里
    let probe = Probe()
    let created = CGEvent.tapCreate(
      tap: .cgAnnotatedSessionEventTap, place: .headInsertEventTap, options: .defaultTap,
      eventsOfInterest: MouseButtons.mask,
      callback: { _, _, event, refcon in
        guard let refcon,
          event.getIntegerValueField(.eventSourceUserData) == MouseButtonsLiveTests.marker
        else { return Unmanaged.passUnretained(event) }
        let probe = Unmanaged<Probe>.fromOpaque(refcon).takeUnretainedValue()
        if event.type == .otherMouseDown {
          probe.passed.withLock { $0.append(event.getIntegerValueField(.mouseEventButtonNumber)) }
        }
        return nil  // 带记号的都吞掉：到不了任何 App
      }, userInfo: Unmanaged.passUnretained(probe).toOpaque())
    let port = try #require(created, "探针拦截没建起来")
    let source = CFMachPortCreateRunLoopSource(nil, port, 0)
    CFRunLoopAddSource(CFRunLoopGetMain(), source, .commonModes)
    CGEvent.tapEnable(tap: port, enable: true)
    defer {
      CGEvent.tapEnable(tap: port, enable: false)
      CFRunLoopRemoveSource(CFRunLoopGetMain(), source, .commonModes)
      CFMachPortInvalidate(port)
      withExtendedLifetime(probe) {}
    }

    let suite = TestDefaults.name("kitty-live-mouse")
    let prefs = try #require(UserDefaults(suiteName: suite))
    defer { TestDefaults.remove(suite) }
    prefs.set("9=action:home", forKey: Prefs.mouseButtonBindings)
    let mouse = MouseButtons(defaults: prefs, observes: false)
    var fired: [TrackpadGestureTarget] = []
    mouse.perform = { fired.append($0) }
    mouse.apply()
    defer {
      prefs.set("", forKey: Prefs.mouseButtonBindings)
      mouse.apply()
    }
    try #require(mouse.status == .running, "拦截没建起来：\(mouse.status)")

    // 屏幕左上角（菜单栏下面）一扇小窗口：合成的键的目标进程是本进程
    let screen = try #require(NSScreen.screens.first)
    let frame = NSRect(
      x: screen.visibleFrame.minX + 8, y: screen.visibleFrame.maxY - 48, width: 40, height: 40)
    let window = NSWindow(
      contentRect: frame, styleMask: [.borderless], backing: .buffered, defer: false)
    window.isReleasedWhenClosed = false
    window.level = .floating
    window.backgroundColor = .systemPink
    window.orderFrontRegardless()
    defer { window.orderOut(nil) }
    try await Task.sleep(for: .milliseconds(300))

    // CG 的坐标原点在主屏左上角
    let point = CGPoint(x: frame.midX, y: screen.frame.maxY - frame.midY)
    func click(flags: CGEventFlags = []) async -> Bool {
      let before = probe.passed.withLock(\.count)
      for type: CGEventType in [.otherMouseDown, .otherMouseUp] {
        let event = CGEvent(
          mouseEventSource: CGEventSource(stateID: .privateState), mouseType: type,
          mouseCursorPosition: point, mouseButton: CGMouseButton(rawValue: 8)!)
        event?.flags = flags
        event?.setIntegerValueField(.eventSourceUserData, value: Self.marker)
        event?.post(tap: .cgSessionEventTap)
      }
      try? await Task.sleep(for: .milliseconds(250))
      return probe.passed.withLock(\.count) > before
    }

    #expect(await click() == false, "设了的那颗要吞掉")
    #expect(fired == [.action(.home)], "设了的那颗要做一次")
    #expect(await click(flags: .maskAlternate), "修饰键对不上：放过")
    mouse.setPaused(true)
    #expect(await click(), "热键停着：放过")
    mouse.setPaused(false)
    prefs.set([Bundle.main.bundleIdentifier ?? ""], forKey: Prefs.hotKeyBlockedApps)
    mouse.apply()
    #expect(await click(), "这个进程在停用名单里：让出（同时说明这一点上读得到目标进程）")
    #expect(fired.count == 1)
  }
}
