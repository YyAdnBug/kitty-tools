// 平滑滚动（插件，2026-11-17）：哪些滚轮归它管、修饰键和反向、滚多远、怎么滑（指数逼近、整数像素不丢）、滚轮抖一下不理、
// 停用的 App、别的改滚轮的工具、设置页的橙字、屏幕边上的滚轮（issue #71：认外沿、哪一格换成调一档、四条边的偏好）。
// 平时的单测不建拦截、不发事件。
// 另有两个按需的实机自检（要测试宿主有「辅助功能」授权；**跑之前先跟用户说一声**）：
// - liveProbe（TEST_RUNNER_KITTY_LIVE_SMOOTH_SCROLL=1）：真的起滚动线程、建拦截（探针模式：真的滚轮原样放过），发几个带探针
//   记号的**合成**滚轮事件，量第一帧多快出来、一共滑多远、主线程卡住半秒时帧还在不在出、停了之后线程退没退。帧也带记号、
//   回到拦截里就吞掉，一个都到不了别的 App。只有拦截没建起来时探针事件才会落到光标下的窗口（滚一下）：先等拦截建好才发
// - record（TEST_RUNNER_KITTY_SMOOTH_SCROLL_RECORD=<秒>）：只听不改的拦截，这几秒里用真鼠标拨滚轮，打印系统给的每个事件的
//   行数 / 像素 / 定点、连续不连续、阶段、发送设备认成哪种（拿来定「每行 40 点、一格至少一行」那两个数；issue #103 起也看高分辨率
//   滚轮是不是认成滚轮鼠标）；触控板也可以划几下对比

import AppKit
import Foundation
import IOKit
import Synchronization
import Testing

@testable import KittyTools

@MainActor
struct SmoothScrollTests {
  typealias S = ScrollSmoothing

  // MARK: 归不归它管

  @Test func onlyMouseWheelsAreSmoothed() {
    let settings = S.Settings()
    // 连续的、带阶段的不平滑（触控板放过；妙控鼠标只反向，见下一条）
    #expect(S.decide(.init(continuous: true, dy: -3), settings: settings, excluded: false) == .pass)
    #expect(S.decide(.init(phased: true, dy: -3), settings: settings, excluded: false) == .pass)
    // 停用的 App 在前台（没开反向）、没有距离的：放过
    #expect(S.decide(.init(dy: -1), settings: settings, excluded: true) == .pass)
    #expect(S.decide(.init(), settings: settings, excluded: false) == .pass)
    // 鼠标滚轮：一行 40 点
    #expect(
      S.decide(.init(dy: -1), settings: settings, excluded: false)
        == .smooth(dx: 0, dy: -40, flipped: false))
    #expect(
      S.decide(.init(dx: 2), settings: settings, excluded: false)
        == .smooth(dx: 80, dy: 0, flipped: false))
  }

  /// 妙控鼠标：不平滑，只照开关反向；触控板发一模一样的事件，照样放过（2026-11-18 用户反馈 0.10.0「怎么设都不对、鼠标没反向」：
  /// 用户接的是妙控鼠标，原来连续的一律放过）。样本是那天只听的探针在用户的妙控鼠标（蓝牙 0x004C / 0x0269）和 M3 Air 触控板上
  /// 录的原值：两台的事件一样，只有发送设备（字段 87）不同
  @Test func magicMouseIsOnlyReversed() {
    // 妙控鼠标往上滑一下：开始（行数、定点都是 0，像素 1）→ 变化 → 结束 → 惯性
    let samples: [S.Wheel] = [
      .init(continuous: true, phased: true, dy: 0),  // phase=1 d1=0 pt1=1 fx1=0
      .init(continuous: true, phased: true, dy: 1.4),  // phase=2 d1=1 pt1=14 fx1=1.4
      .init(continuous: true, phased: true, dy: 2.3),  // phase=2 d1=2 pt1=23 fx1=2.3
      .init(continuous: true, phased: true, dy: 0),  // phase=4（结束）
      .init(continuous: true, phased: true, dy: 2.6),  // mom=1 d1=2 pt1=26 fx1=2.6
      .init(continuous: true, phased: true, dy: 2.7),  // mom=2 d1=2 pt1=27 fx1=2.7
      .init(continuous: true, phased: true, dy: -2.2),  // 往下：phase=2 d1=-2 pt1=-23 fx1=-2.2
      .init(continuous: true, phased: true, dy: 0.8, dx: -1),  // 斜着划：d2=-1 pt2=-5
    ]
    var reverse = S.Settings()
    reverse.reverseVertical = true
    for var wheel in samples {
      // 触控板（同样的值）：开不开反向都放过
      #expect(S.decide(wheel, settings: reverse, excluded: false) == .pass)
      wheel.magicMouse = true
      // 妙控鼠标：没开反向放过；开了每个事件都反（开头距离是 0 的也反，不然那一个像素倒着走）
      #expect(S.decide(wheel, settings: S.Settings(), excluded: false) == .pass)
      #expect(
        S.decide(wheel, settings: reverse, excluded: false)
          == .flip(vertical: true, horizontal: false))
      // 停用的 App 里照样反（issue #89）
      #expect(
        S.decide(wheel, settings: reverse, excluded: true)
          == .flip(vertical: true, horizontal: false))
    }
    // 修饰键、平滑程度 0 都不影响反向；左右反向管妙控鼠标左右划（它有真的横向，⇧ 不改归哪个开关）
    var both = reverse
    both.reverseHorizontal = true
    both.strength = 0
    let swipe = S.Wheel(continuous: true, phased: true, magicMouse: true, dx: -1, shift: true)
    #expect(
      S.decide(swipe, settings: both, excluded: false) == .flip(vertical: true, horizontal: true))
    var sideways = S.Settings()
    sideways.reverseHorizontal = true
    #expect(
      S.decide(
        .init(continuous: true, magicMouse: true, dy: 2, option: true), settings: sideways,
        excluded: false)
        == .flip(vertical: false, horizontal: true))
    // 合成的事件、拿不到设备的：不当成妙控鼠标
    #expect(ScrollTap.device(sender: 0) == nil)
    #expect(ScrollTap.device(sender: -1) == nil)
  }

  /// issue #103：罗技 MX Master 这类高分辨率滚轮自由滚动时发连续、不带阶段的像素滚动（报告人：isContinuous = 1、scrollPhase = 0），
  /// 原来和触控板一起原样放过，平滑完全不起作用。滚轮鼠标（按发送设备认）发的这种照样平滑，按像素算、不放大成一行 40 点；
  /// 反向、修饰键、停用的 App（#89）、一格一页（#72）、平滑程度 0 照一格一格的那套；合成的、触控板的、带阶段的照旧放过
  @Test func hiResWheelIsSmoothedByPixels() {
    var settings = S.Settings()
    // 一下 3 个像素（行数是像素 / 10 = 0.3：按行算会放大成 40 点）
    let notch = S.Wheel(continuous: true, wheelMouse: true, dy: -0.3, py: -3)
    #expect(notch.isMouseWheel)
    #expect(
      S.decide(notch, settings: settings, excluded: false) == .smooth(dx: 0, dy: -3, flipped: false)
    )
    // 一串加起来和不平滑时一样远：30 下 90 点，一点不差地放出去
    var motion = S.Motion()
    for _ in 0..<30 {
      guard case .smooth(let dx, let dy, _) = S.decide(notch, settings: settings, excluded: false)
      else {
        Issue.record("没平滑")
        return
      }
      motion.add(dx: dx, dy: dy)
    }
    var sent = 0
    while !motion.isIdle { sent += motion.step(dt: 1.0 / 60, tau: settings.tau).dy }
    #expect(sent == -90)
    // 滚动距离照乘；拇指滚轮（左右）同样
    settings.speed = 200
    #expect(
      S.decide(notch, settings: settings, excluded: false) == .smooth(dx: 0, dy: -6, flipped: false)
    )
    settings.speed = 100
    #expect(
      S.decide(
        .init(continuous: true, wheelMouse: true, dx: 0.5, px: 5), settings: settings,
        excluded: false)
        == .smooth(dx: 5, dy: 0, flipped: false))
    // ⇧ 换成左右；不到一个像素的那下放过、也不把正在滑的那一段停掉
    var shifted = notch
    shifted.shift = true
    #expect(
      S.decide(shifted, settings: settings, excluded: false)
        == .smooth(dx: -3, dy: 0, flipped: false))
    let crumb = S.Wheel(continuous: true, wheelMouse: true, dy: 0.05)
    #expect(S.decide(crumb, settings: settings, excluded: false) == .pass)
    #expect(!S.halts(crumb, decision: .pass))
    // 反向；按着 ⌥ / ⌘、停用的 App、一格一页、平滑程度 0：不平滑、照样反，正在滑的停下
    settings.reverseVertical = true
    #expect(
      S.decide(notch, settings: settings, excluded: false) == .smooth(dx: 0, dy: 3, flipped: true))
    var option = notch
    option.option = true
    var command = notch
    command.command = true
    let flip = S.Decision.flip(vertical: true, horizontal: false)
    #expect(S.decide(option, settings: settings, excluded: false) == flip)
    #expect(S.decide(command, settings: settings, excluded: false) == flip)
    #expect(S.decide(notch, settings: settings, excluded: true) == flip)
    #expect(S.decide(notch, settings: settings, excluded: false, paged: true) == flip)
    #expect(S.halts(command, decision: flip))
    settings.strength = 0
    #expect(S.decide(notch, settings: settings, excluded: false) == flip)
    // 屏幕边上的滚轮不换成调一档（一下只是一格的几分之一）
    #expect(S.edgeStep(notch, inverted: false, excluded: false) == nil)
    // 不是滚轮鼠标发的（合成的、触控板的）、带阶段的：照旧放过，开着反向也不动
    for other in [
      S.Wheel(continuous: true, dy: -0.3, py: -3),
      S.Wheel(continuous: true, phased: true, wheelMouse: true, dy: -0.3, py: -3),
    ] {
      #expect(!other.isMouseWheel)
      #expect(S.decide(other, settings: S.Settings(), excluded: false) == .pass)
      #expect(S.decide(other, settings: settings, excluded: false) == .pass)
    }
  }

  /// 从真的 CGEvent 取（只建不发）：连续的像素滚动按发送设备分——滚轮鼠标平滑、合成的（认不出设备）和触控板放过；
  /// 一格一格的、本 App 自己发的（长截图自动滚动）不问设备
  @Test func hiResWheelFromEvent() throws {
    /// 建的事件记着本进程是发送方；不是本 App 发的（真的滚轮）改成 0
    func event(_ pixels: Int32, continuous: Bool = true, own: Bool = false) throws -> CGEvent {
      let event = try #require(
        CGEvent(
          scrollWheelEvent2Source: nil, units: continuous ? .pixel : .line, wheelCount: 1,
          wheel1: pixels, wheel2: 0, wheel3: 0))
      #expect(event.getIntegerValueField(.eventSourceUnixProcessID) == Int64(getpid()))
      if !own { event.setIntegerValueField(.eventSourceUnixProcessID, value: 0) }
      // 不带事件源建的事件抄会话里此刻按着的修饰键（别的进程发的合成按键没松开时是 ⌥）：清掉，只看这里给的
      event.flags = []
      return event
    }
    let settings = S.Settings()
    let mouse = ScrollTap.wheel(try event(-7), device: { _ in .wheelMouse })
    #expect(mouse.continuous && !mouse.phased && mouse.wheelMouse && mouse.py == -7)
    #expect(
      S.decide(mouse, settings: settings, excluded: false) == .smooth(dx: 0, dy: -7, flipped: false)
    )
    for device: ScrollTap.Device? in [nil, .trackpad] {
      let other = ScrollTap.wheel(try event(-7), device: { _ in device })
      #expect(S.decide(other, settings: settings, excluded: false) == .pass)
    }
    var asked = false
    let notch = ScrollTap.wheel(
      try event(-1, continuous: false),
      device: { _ in
        asked = true
        return nil
      })
    #expect(!asked && notch.isMouseWheel)
    let own = ScrollTap.wheel(
      try event(-7, own: true),
      device: { _ in
        asked = true
        return .wheelMouse
      })
    #expect(!asked && S.decide(own, settings: settings, excluded: false) == .pass)
    // 合成的事件字段 87 是 0：认不出设备
    let synthetic = try event(-7)
    #expect(ScrollTap.senderField.map { synthetic.getIntegerValueField($0) } == 0)
    #expect(ScrollTap.device(sender: 0) == nil && ScrollTap.device(sender: -1) == nil)
  }

  /// 本机 IORegistry 里的设备认得对（只读；没有的那种跳过）：触控板发滚动的 AppleMultitouchDevice 是触控板、不是滚轮鼠标；
  /// 接着妙控鼠标的话它是妙控鼠标；蓝牙 / USB 的 HID 设备（AppleUserHIDEventService，鼠标就是这一种）是滚轮鼠标
  @Test func devicesFromRegistry() {
    /// 这一类的每一个（child：换成它下面的 AppleMultitouchDevice）在 IORegistry 里的编号
    func ids(of name: String, child: Bool = false) -> [Int64] {
      var iterator: io_iterator_t = 0
      guard
        IOServiceGetMatchingServices(kIOMainPortDefault, IOServiceMatching(name), &iterator)
          == KERN_SUCCESS
      else { return [] }
      defer { IOObjectRelease(iterator) }
      var found: [Int64] = []
      while true {
        var entry = IOIteratorNext(iterator)
        if entry == 0 { break }
        if child {
          var device: io_registry_entry_t = 0
          let got = IORegistryEntryGetChildEntry(entry, kIOServicePlane, &device) == KERN_SUCCESS
          IOObjectRelease(entry)
          guard got else { continue }
          entry = device
          #expect(IOObjectConformsTo(entry, "AppleMultitouchDevice") != 0)
        }
        defer { IOObjectRelease(entry) }
        var id: UInt64 = 0
        if IORegistryEntryGetRegistryEntryID(entry, &id) == KERN_SUCCESS { found.append(Int64(id)) }
      }
      return found
    }
    for sender in ids(of: "AppleMultitouchTrackpadHIDEventDriver", child: true) {
      #expect(ScrollTap.device(sender: sender) == .trackpad)
    }
    for sender in ids(of: "AppleMultitouchMouseHIDEventDriver", child: true) {
      #expect(ScrollTap.device(sender: sender) == .magicMouse)
      #expect(ScrollTap.device(sender: sender) == .magicMouse)
    }
    // 别的真设备是滚轮鼠标；通用控制的虚拟鼠标、数位板不认（B4）
    for sender in ids(of: "AppleUserHIDEventService") {
      let service = IOServiceGetMatchingService(
        kIOMainPortDefault, IORegistryEntryIDMatching(UInt64(sender)))
      defer { IOObjectRelease(service) }
      let foreign = ScrollTap.isForeignPointer(service)
      #expect(ScrollTap.device(sender: sender) == (foreign ? nil : .wheelMouse))
    }
  }

  /// 不是滚轮的指针设备（B4）：通用控制的虚拟鼠标（hidutil 里 Transport UniversalControl、厂商号 0xff00）、数位板（0x0D）
  @Test func foreignPointersAreNotWheels() {
    #expect(S.isForeignPointer(transport: "UniversalControl", vendor: 0xff00, usagePage: 1))
    #expect(S.isForeignPointer(transport: nil, vendor: 0xff00, usagePage: nil))
    #expect(S.isForeignPointer(transport: "USB", vendor: 0x056a, usagePage: 0x0D))
    #expect(!S.isForeignPointer(transport: "Bluetooth Low Energy", vendor: 0x046d, usagePage: 1))
    #expect(!S.isForeignPointer(transport: nil, vendor: nil, usagePage: nil))
  }

  /// 就地反向对连续的（妙控鼠标的惯性那一段，探针原值 d1=2 pt1=27 fx1=2.7）同样三个都反，App 读到的精确距离也反了、阶段不变。
  /// 只建事件、不发
  @Test func negateFlipsContinuousEvent() throws {
    let event = try #require(
      CGEvent(
        scrollWheelEvent2Source: nil, units: .pixel, wheelCount: 1, wheel1: 0, wheel2: 0, wheel3: 0)
    )
    event.setIntegerValueField(.scrollWheelEventIsContinuous, value: 1)
    event.setIntegerValueField(.scrollWheelEventMomentumPhase, value: 2)
    event.setIntegerValueField(.scrollWheelEventDeltaAxis1, value: 2)
    event.setIntegerValueField(.scrollWheelEventPointDeltaAxis1, value: 27)
    event.setDoubleValueField(.scrollWheelEventFixedPtDeltaAxis1, value: 2.7)
    ScrollTap.negate(event, axis: 1)
    #expect(event.getIntegerValueField(.scrollWheelEventDeltaAxis1) == -2)
    #expect(event.getIntegerValueField(.scrollWheelEventPointDeltaAxis1) == -27)
    #expect(abs(event.getDoubleValueField(.scrollWheelEventFixedPtDeltaAxis1) + 2.7) < 0.001)
    let ns = try #require(NSEvent(cgEvent: event))
    #expect(ns.hasPreciseScrollingDeltas)
    #expect(ns.scrollingDeltaY == -27)
    #expect(ns.momentumPhase == .changed)
  }

  /// 一格至少一行（系统加速在慢慢拨时给不到一行）；快拨时系统给的多行照算；滚动距离按百分比乘
  @Test func distanceFollowsSystemLinesAndSpeed() {
    var settings = S.Settings()
    #expect(
      S.decide(.init(dy: -0.3), settings: settings, excluded: false)
        == .smooth(dx: 0, dy: -40, flipped: false))
    #expect(
      S.decide(.init(dy: 2.5), settings: settings, excluded: false)
        == .smooth(dx: 0, dy: 100, flipped: false))
    settings.speed = 200
    #expect(
      S.decide(.init(dy: 1), settings: settings, excluded: false)
        == .smooth(dx: 0, dy: 80, flipped: false))
    // 范围外的（导入、同步来的）夹进 50…300
    settings.speed = 10
    #expect(settings.pointsPerLine == 20)
    settings.speed = 1000
    #expect(settings.pointsPerLine == 120)
    #expect(S.lines(0) == 0 && S.lines(-0.1) == -1 && S.lines(3.5) == 3.5)
  }

  @Test func modifiersAndReverse() {
    var settings = S.Settings()
    // ⌥：不平滑；⌘ / ⌃：交给 App（缩放）
    #expect(S.decide(.init(dy: -1, option: true), settings: settings, excluded: false) == .pass)
    #expect(S.decide(.init(dy: -1, command: true), settings: settings, excluded: false) == .pass)
    // ⇧：上下换成左右，照样平滑；系统已经换成左右的不再换
    #expect(
      S.decide(.init(dy: -1, shift: true), settings: settings, excluded: false)
        == .smooth(dx: -40, dy: 0, flipped: false))
    #expect(
      S.decide(.init(dx: 1, shift: true), settings: settings, excluded: false)
        == .smooth(dx: 40, dy: 0, flipped: false))
    // 反向：平滑的距离反过来；按着修饰键时不平滑，但照样反
    settings.reverseVertical = true
    #expect(
      S.decide(.init(dy: -1), settings: settings, excluded: false)
        == .smooth(dx: 0, dy: 40, flipped: true))
    #expect(
      S.decide(.init(dy: -1, option: true), settings: settings, excluded: false)
        == .flip(vertical: true, horizontal: false))
    #expect(
      S.decide(.init(dx: 1, command: true), settings: settings, excluded: false) == .pass)
    // ⇧ 拨的还是上下那个滚轮：跟着「上下反向」，系统换没换到左右那一轴都一样
    #expect(
      S.decide(.init(dy: -1, shift: true), settings: settings, excluded: false)
        == .smooth(dx: 40, dy: 0, flipped: true))
    #expect(
      S.decide(.init(dx: 1, shift: true), settings: settings, excluded: false)
        == .smooth(dx: -40, dy: 0, flipped: true))
    // 「左右反向」只管横向的滚轮，不管 ⇧ 拨的
    settings.reverseVertical = false
    settings.reverseHorizontal = true
    #expect(
      S.decide(.init(dx: 1, shift: true), settings: settings, excluded: false)
        == .smooth(dx: 40, dy: 0, flipped: false))
    #expect(
      S.decide(.init(dx: 1), settings: settings, excluded: false)
        == .smooth(dx: -40, dy: 0, flipped: true))
    settings.reverseVertical = true
    #expect(
      S.decide(.init(dy: 1, dx: 1, command: true), settings: settings, excluded: false)
        == .flip(vertical: true, horizontal: true))
    // 停用的 App 里照样反（issue #89）
    #expect(
      S.decide(.init(dy: -1, option: true), settings: settings, excluded: true)
        == .flip(vertical: true, horizontal: false))
  }

  /// issue #37：按着 ⌘ / ⌃ / ⌥ 拨的一格原样放过（缩放交给 App 和系统），滑着的那一段停下（不然一边缩放一边往下滚）。
  /// 修饰键从真的 CGEvent 上取（只建不发）
  @Test func modifierWheelsPassAndHalt() throws {
    let settings = S.Settings()
    func wheel(_ flags: CGEventFlags) throws -> S.Wheel {
      let event = try #require(
        CGEvent(
          scrollWheelEvent2Source: nil, units: .line, wheelCount: 1, wheel1: -1, wheel2: 0,
          wheel3: 0))
      event.flags = flags
      return ScrollTap.wheel(event, device: { _ in nil })
    }
    let zooms: [CGEventFlags] = [
      .maskCommand, .maskControl, .maskAlternate, [.maskCommand, .maskShift],
    ]
    for flags in zooms {
      let zoom = try wheel(flags)
      #expect(!zoom.continuous && !zoom.phased && zoom.dy == -1 && zoom.dx == 0)
      let decision = S.decide(zoom, settings: settings, excluded: false)
      #expect(decision == .pass)
      #expect(S.halts(zoom, decision: decision))
    }
    // ⌘、⌃ 分开认：⌃ 设了滚快时照它，⌘ 照旧交给 App
    #expect(try wheel(.maskControl).control && !wheel(.maskControl).command)
    #expect(try wheel(.maskCommand).command && !wheel(.maskCommand).control)
    var fast = settings
    fast.controlAction = .fast
    #expect(
      S.decide(try wheel(.maskControl), settings: fast, excluded: false)
        == .smooth(dx: 0, dy: -160, flipped: false))
    #expect(S.decide(try wheel(.maskCommand), settings: fast, excluded: false) == .pass)
    // 不按修饰键的照样平滑、不停；按着 ⇧ 的换成左右、照样平滑
    let plain = try wheel([])
    let smooth = S.decide(plain, settings: settings, excluded: false)
    #expect(smooth == .smooth(dx: 0, dy: -40, flipped: false))
    #expect(!S.halts(plain, decision: smooth))
    #expect(
      S.decide(try wheel(.maskShift), settings: settings, excluded: false)
        == .smooth(dx: -40, dy: 0, flipped: false))
    // 触控板（连续的）一碰就停；没有距离的不连续事件不停
    #expect(S.halts(.init(continuous: true), decision: .pass))
    #expect(!S.halts(.init(), decision: .pass))
  }

  /// issue #37：钉图滚轮缩放，开着平滑滚动（一格变成一串没有手势阶段的像素增量，默认一行 40 点）和不开时一格一样大；
  /// 触控板、妙控鼠标（带阶段）照旧
  @Test func pinZoomMatchesSmoothedWheel() {
    let line = PinPanel.zoomDelta(1, precise: false, phased: false)
    #expect(line == 8)
    #expect(PinPanel.zoomDelta(S.Settings().pointsPerLine, precise: true, phased: false) == line)
    #expect(PinPanel.zoomDelta(40, precise: true, phased: true) == 40)
  }

  /// 平滑程度 0：不平滑，只反向
  @Test func zeroStrengthOnlyReverses() {
    var settings = S.Settings(strength: 0)
    #expect(!settings.smooths)
    #expect(S.decide(.init(dy: -1), settings: settings, excluded: false) == .pass)
    settings.reverseVertical = true
    #expect(
      S.decide(.init(dy: -1), settings: settings, excluded: false)
        == .flip(vertical: true, horizontal: false))
  }

  /// 投给一格一页的界面（issue #72：15 及以前的系统启动台，程序坞画的）的一格：不平滑、反向照旧，一格还是一格；
  /// 停用的 App 同样不平滑、照样反（issue #89），妙控鼠标照旧只反向，正在滑的那一段停下
  @Test func pagedTargetsGetWholeNotches() {
    var settings = S.Settings()
    #expect(S.decide(.init(dy: -1), settings: settings, excluded: false, paged: true) == .pass)
    #expect(S.halts(.init(dy: -1), decision: .pass))
    settings.reverseVertical = true
    #expect(
      S.decide(.init(dy: -1), settings: settings, excluded: false, paged: true)
        == .flip(vertical: true, horizontal: false))
    #expect(
      S.decide(.init(dy: -1), settings: settings, excluded: true, paged: true)
        == .flip(vertical: true, horizontal: false))
    #expect(
      S.decide(
        .init(continuous: true, phased: true, magicMouse: true, dy: -1), settings: settings,
        excluded: false, paged: true) == .flip(vertical: true, horizontal: false))
  }

  /// 本机正在跑的程序坞的可执行文件就是 pagedProcesses 里那条（只读：按编号问路径），本进程不是
  @Test func dockIsPaged() throws {
    let dock = try #require(
      NSRunningApplication.runningApplications(withBundleIdentifier: "com.apple.dock").first)
    let path = try #require(ScrollTap.executablePath(pid: dock.processIdentifier))
    #expect(S.pagedProcesses.contains(path))
    let own = try #require(ScrollTap.executablePath(pid: getpid()))
    #expect(!S.pagedProcesses.contains(own))
    #expect(ScrollTap.executablePath(pid: 0) == nil)
  }

  @Test func strengthMapsToTau() {
    var settings = S.Settings()
    #expect(abs(settings.tau - 0.12) < 1e-9)
    // 平滑程度 0 不平滑：τ 是 0（按着滚快 / 滚慢的修饰键时一帧放完）
    settings.strength = 0
    #expect(settings.tau == 0 && settings.glideSeconds == 0)
    settings.strength = 1
    #expect(abs(settings.tau - 0.0416) < 1e-9)
    settings.strength = 100
    #expect(abs(settings.tau - 0.2) < 1e-9)
    settings.strength = 500
    #expect(abs(settings.tau - 0.2) < 1e-9)
  }

  /// 就地反向：行、像素、定点三个都反过来（写行数时系统会重算后两个），NSEvent 读到的也反了；「方向已经翻过」跟着翻。
  /// 只建事件、不发
  @Test func negateFlipsAllThree() throws {
    for axis in [1, 2] {
      let event = try #require(
        CGEvent(
          scrollWheelEvent2Source: nil, units: .line, wheelCount: 2, wheel1: axis == 1 ? 3 : 0,
          wheel2: axis == 2 ? 3 : 0, wheel3: 0))
      ScrollTap.negate(event, axis: axis)
      let (line, point, fixed): (CGEventField, CGEventField, CGEventField) =
        axis == 1
        ? (
          .scrollWheelEventDeltaAxis1, .scrollWheelEventPointDeltaAxis1,
          .scrollWheelEventFixedPtDeltaAxis1
        )
        : (
          .scrollWheelEventDeltaAxis2, .scrollWheelEventPointDeltaAxis2,
          .scrollWheelEventFixedPtDeltaAxis2
        )
      #expect(event.getIntegerValueField(line) == -3)
      #expect(event.getIntegerValueField(point) == -30)
      #expect(event.getDoubleValueField(fixed) == -3)
      let ns = try #require(NSEvent(cgEvent: event))
      #expect((axis == 1 ? ns.scrollingDeltaY : ns.scrollingDeltaX) == -3)
    }
    let event = try #require(
      CGEvent(
        scrollWheelEvent2Source: nil, units: .pixel, wheelCount: 1, wheel1: 5, wheel2: 0, wheel3: 0
      ))
    #expect(NSEvent(cgEvent: event)?.isDirectionInvertedFromDevice == false)
    ScrollTap.toggleInverted(event)
    #expect(NSEvent(cgEvent: event)?.isDirectionInvertedFromDevice == true)
    ScrollTap.toggleInverted(event)
    #expect(NSEvent(cgEvent: event)?.isDirectionInvertedFromDevice == false)
    // iPhone 镜像读的 175–178（加速过的 X / Y、原始的 X / Y）跟着本轴反，另一轴的不动（B5）
    let mirrored = try #require(
      CGEvent(
        scrollWheelEvent2Source: nil, units: .pixel, wheelCount: 2, wheel1: 4, wheel2: 0, wheel3: 0
      ))
    let raw = try [175, 176, 177, 178].map { try #require(CGEventField(rawValue: $0)) }
    for (field, value) in zip(raw, [1.5, 4.5, 0.5, 2.0]) {
      mirrored.setDoubleValueField(field, value: value)
    }
    ScrollTap.negate(mirrored, axis: 1)
    #expect(raw.map { mirrored.getDoubleValueField($0) } == [1.5, -4.5, 0.5, -2.0])
  }

  // MARK: 2026-12-21 对标优化

  /// 「快速拨时滚得更远」关着：不要系统的加速，拨多快一格都是一行；慢拨不到一行的照旧按一行。高分辨率滚轮的像素不管它
  @Test func accelerationCanBeTurnedOff() {
    var settings = S.Settings()
    #expect(
      S.decide(.init(dy: 2.5), settings: settings, excluded: false)
        == .smooth(dx: 0, dy: 100, flipped: false))
    settings.accelerates = false
    #expect(
      S.decide(.init(dy: 2.5), settings: settings, excluded: false)
        == .smooth(dx: 0, dy: 40, flipped: false))
    #expect(
      S.decide(.init(dy: -0.3), settings: settings, excluded: false)
        == .smooth(dx: 0, dy: -40, flipped: false))
    #expect(
      S.decide(.init(dx: -6), settings: settings, excluded: false)
        == .smooth(dx: -40, dy: 0, flipped: false))
    #expect(S.notch(0) == 0 && S.notch(-7) == -1 && S.notch(0.2) == 1)
    #expect(
      S.decide(
        .init(continuous: true, wheelMouse: true, py: -9), settings: settings, excluded: false)
        == .smooth(dx: 0, dy: -9, flipped: false))
  }

  /// 「左右滚动也平滑」关着：滚出来是左右的那一下（横着的滚轮、⇧ 换过来的、系统已经换好的）照原样，开着的反向照旧；上下的照样平滑
  @Test func horizontalSmoothingCanBeTurnedOff() {
    var settings = S.Settings(smoothsHorizontal: false)
    #expect(S.decide(.init(dx: 1), settings: settings, excluded: false) == .pass)
    #expect(S.decide(.init(dy: -1, shift: true), settings: settings, excluded: false) == .pass)
    #expect(S.decide(.init(dx: 1, shift: true), settings: settings, excluded: false) == .pass)
    #expect(
      S.decide(.init(dy: -1), settings: settings, excluded: false)
        == .smooth(dx: 0, dy: -40, flipped: false))
    // 上下、左右一起有的那一下（少见）照样平滑
    #expect(
      S.decide(.init(dy: 1, dx: 1), settings: settings, excluded: false)
        == .smooth(dx: 40, dy: 40, flipped: false))
    settings.reverseVertical = true
    settings.reverseHorizontal = true
    #expect(
      S.decide(.init(dx: 1), settings: settings, excluded: false)
        == .flip(vertical: false, horizontal: true))
    #expect(
      S.decide(.init(dy: -1, shift: true), settings: settings, excluded: false)
        == .flip(vertical: true, horizontal: false))
    // 不平滑的那一下是不归平滑管的一下：滑着的那一段停下
    #expect(S.halts(.init(dx: 1), decision: .pass))
  }

  /// 按住 ⌥ / ⌃：原样（默认，⌥ 不平滑、⌃ 交给 App）、滚快 4 倍、滚慢 4 倍；⌘ 照旧原样；两个一起按有一个是原样就原样；
  /// 平滑程度 0 时滚快 / 滚慢照样放大缩小（τ 是 0，一帧放完）；滚快 / 滚慢的一格不停正在滑的那一段
  @Test func modifierActions() {
    var settings = S.Settings()
    #expect(S.ModifierAction.fastFactor == 4 && S.ModifierAction.slowFactor == 0.25, "选单上写的是 4 倍")
    #expect(S.decide(.init(dy: -1, option: true), settings: settings, excluded: false) == .pass)
    #expect(S.decide(.init(dy: -1, control: true), settings: settings, excluded: false) == .pass)
    settings.optionAction = .fast
    settings.controlAction = .slow
    let fast = S.decide(.init(dy: -1, option: true), settings: settings, excluded: false)
    #expect(fast == .smooth(dx: 0, dy: -160, flipped: false))
    #expect(!S.halts(.init(dy: -1, option: true), decision: fast))
    #expect(
      S.decide(.init(dy: 2, control: true), settings: settings, excluded: false)
        == .smooth(dx: 0, dy: 20, flipped: false))
    #expect(
      S.decide(.init(dy: -1, option: true, shift: true), settings: settings, excluded: false)
        == .smooth(dx: -160, dy: 0, flipped: false))
    #expect(
      S.decide(.init(dy: -1, option: true, command: true), settings: settings, excluded: false)
        == .pass)
    // 停用的 App、一格一页的界面里照旧只反向
    #expect(S.decide(.init(dy: -1, option: true), settings: settings, excluded: true) == .pass)
    #expect(
      S.decide(.init(dy: -1, option: true), settings: settings, excluded: false, paged: true)
        == .pass)
    settings.controlAction = .raw
    #expect(
      S.decide(.init(dy: -1, option: true, control: true), settings: settings, excluded: false)
        == .pass)
    // 平滑程度 0：不按修饰键的照原样，按着滚快的照样放大
    settings.strength = 0
    #expect(S.decide(.init(dy: -1), settings: settings, excluded: false) == .pass)
    #expect(
      S.decide(.init(dy: -1, option: true), settings: settings, excluded: false)
        == .smooth(dx: 0, dy: -160, flipped: false))
    var motion = S.Motion()
    motion.add(dx: 0, dy: -160)
    #expect(motion.step(dt: 1.0 / 120, tau: settings.tau).dy == -160 && motion.isIdle)
  }

  /// 连着快拨：第三下起越滚越远、有上限；慢拨、短的、停一会儿、换方向、换地方都从头算
  @Test func flicksReachFurther() {
    /// 拨 count 下，每下 notches 格、格与格 step 秒、两下之间停 rest 秒；返回每一下最后一格的倍数
    func roll(
      _ count: Int, notches: Int = 5, step: Double = 0.03, rest: Double = 0.25,
      flicks: inout S.Flicks, from start: Double = 100
    ) -> [Double] {
      var time = start
      return (0..<count).map { _ in
        var last = 0.0
        for notch in 0..<notches {
          if notch > 0 { time += step }
          last = flicks.factor(dx: 0, dy: -40, time: time)
        }
        time += rest
        return last
      }
    }
    var flicks = S.Flicks()
    #expect(roll(4, flicks: &flicks) == [1, 1, 1.5, 2.25])
    flicks = .init()
    #expect(roll(20, flicks: &flicks).last == S.Flicks.limit)
    // 慢慢一格格翻、一次一两格、拨得不够快、两下之间停久了：一直是 1 倍
    for (notches, step, rest) in [(1, 0.0, 0.2), (2, 0.03, 0.25), (6, 0.1, 0.25), (5, 0.03, 0.5)] {
      flicks = .init()
      let factors = roll(8, notches: notches, step: step, rest: rest, flicks: &flicks)
      #expect(factors.allSatisfy { $0 == 1 }, "\(notches) 格、\(step) 秒、停 \(rest) 秒")
    }
    // 一直连着拨（中间没有抬手）算一下
    flicks = .init()
    #expect(roll(1, notches: 200, flicks: &flicks) == [1])
    // 反向、换成左右、挪到别的窗口：从头算
    for (dx, dy, target) in [
      (0.0, 40.0, S.Target()), (-40, 0, S.Target()), (0, -40, S.Target(pid: 7)),
    ] {
      flicks = .init()
      #expect(roll(5, flicks: &flicks).last == 3.375)
      #expect(flicks.factor(dx: dx, dy: dy, time: 101.7, to: target) == 1)
    }
  }

  /// 按住 ⌘ 平滑缩放：默认关；开了只认单独按着 ⌘、拨上下滚轮的，往前拨是放大（自然滚动翻过的翻回来），一格就是一格
  @Test func commandZooms() {
    var settings = S.Settings()
    func zoom(_ wheel: S.Wheel, inverted: Bool = false, excluded: Bool = false) -> Double? {
      S.zoomStep(wheel, settings: settings, inverted: inverted, excluded: excluded)
    }
    #expect(zoom(.init(dy: 1, command: true)) == nil)
    settings.commandZooms = true
    settings.reverseVertical = true
    #expect(zoom(.init(dy: 1, command: true)) == S.zoomPerNotch)
    #expect(zoom(.init(dy: -9, command: true)) == -S.zoomPerNotch)
    #expect(zoom(.init(dy: -1, command: true), inverted: true) == S.zoomPerNotch)
    #expect(zoom(.init(dy: 1, command: true), excluded: true) == nil)
    for wheel: S.Wheel in [
      .init(dy: 1), .init(dx: 1, command: true), .init(command: true),
      .init(dy: 1, option: true, command: true), .init(dy: 1, shift: true, command: true),
      .init(dy: 1, command: true, control: true),
      .init(continuous: true, phased: true, dy: 1, py: 10, command: true),
      .init(continuous: true, dy: 1, py: 10, command: true),
    ] { #expect(zoom(wheel) == nil, "\(wheel)") }
    // 高分辨率滚轮按像素折算，一下最多一格
    #expect(
      zoom(.init(continuous: true, wheelMouse: true, py: 10, command: true))
        == S.zoomPerNotch / 4)
    #expect(
      zoom(.init(continuous: true, wheelMouse: true, py: -400, command: true))
        == -S.zoomPerNotch)
  }

  /// 哪些 App 要在捏合开头补一截、哪些不认
  @Test func pinchTargets() {
    func pinch(_ app: String, _ executable: String) -> S.Pinch {
      S.pinch(executable: "/Applications/\(app).app/Contents/MacOS/\(executable)")
    }
    #expect(pinch("Google Chrome", "Google Chrome") == .primed)
    #expect(pinch("Google Chrome Canary", "Google Chrome Canary") == .primed)
    #expect(pinch("Arc", "Arc") == .primed)
    #expect(pinch("Archiver", "Archiver") == .direct)
    #expect(pinch("Safari", "Safari") == .direct)
    #expect(pinch("Firefox", "firefox") == .unsupported)
    #expect(S.pinch(executable: nil) == .direct && S.pinch(executable: "/usr/bin/zen") == .direct)
    // 补的那一截停在浏览器内核那条线（1.5 / 0.667 倍）里面，再走半格就过线
    let (up, down) = (S.Pinch.primed.opening(zoom: 1) ?? 0, S.Pinch.primed.opening(zoom: -1) ?? 0)
    #expect(1 + up < 1.5 && (1 + up) * exp(S.zoomPerNotch / 2) > 1.5)
    #expect(1 + down > 0.667 && (1 + down) * exp(-S.zoomPerNotch / 2) < 0.667)
    #expect(S.Pinch.direct.opening(zoom: 1) == nil)
  }

  /// 发出去的捏合 AppKit 认得出来（没公开的字段；每个 macOS 大版本跟着单测核一遍）。只建不发
  @Test func magnifyEvents() throws {
    for (phase, expected) in [
      (ScrollTap.PinchPhase.began, NSEvent.Phase.began), (.changed, .changed), (.ended, .ended),
    ] {
      let event = try #require(ScrollTap.magnify(phase, by: -0.25))
      let seen = try #require(NSEvent(cgEvent: event))
      #expect(seen.type == .magnify && seen.phase == expected)
      #expect(abs(seen.magnification + 0.25) < 1e-6)
      #expect(seen.modifierFlags.intersection(.deviceIndependentFlagsMask).isEmpty)
    }
  }

  /// 一格缩放分成很多帧，乘起来正好是一格；往回一格回到原样
  @Test func zoomFramesMultiplyToOneNotch() {
    func scale(_ step: Double) -> Double {
      var motion = S.Motion()
      motion.add(dx: 0, dy: step * ScrollTap.pinchUnit)
      var scale = 1.0
      while !motion.isIdle {
        let frame = motion.step(dt: 1.0 / 120, tau: S.Settings().tau)
        scale *= 1 + expm1(Double(frame.dy) / ScrollTap.pinchUnit)
      }
      return scale
    }
    #expect(abs(scale(S.zoomPerNotch) - exp(S.zoomPerNotch)) < 1e-9)
    #expect(abs(scale(S.zoomPerNotch) * scale(-S.zoomPerNotch) - 1) < 1e-9)
  }

  /// 起步是软的（两级低通）：第一帧不是最大的一步，几帧之内到最快，之后越来越慢；加起来照样一点不差
  @Test func motionStartsSoftly() {
    var motion = S.Motion()
    motion.add(dx: 0, dy: 400)
    var frames: [Int] = []
    while !motion.isIdle, frames.count < 1000 {
      frames.append(motion.step(dt: 1.0 / 120, tau: S.Settings().tau).dy)
    }
    #expect(frames.reduce(0, +) == 400)
    let peak = frames.firstIndex(of: frames.max() ?? 0) ?? 0
    #expect(frames[0] > 0 && frames[0] < frames[1], "\(frames.prefix(6))")
    #expect(peak >= 1 && peak <= 4, "最快的那一帧在第 \(peak) 帧")
    // 过了最快那一帧就只慢不快（整数像素，允许差 1）
    let tail = Array(frames.dropFirst(peak + 1))
    #expect(zip(tail, tail.dropFirst()).allSatisfy { $1 <= $0 + 1 })
    // 拨一格约滑几秒（设置页写的）和真的滑完九成五差不多
    let glide = S.Settings().glideSeconds
    var sent = 0
    for (index, frame) in frames.enumerated() where Double(index + 1) / 120 <= glide {
      sent += frame
    }
    #expect(sent >= 370 && sent <= 392, "\(glide) 秒滑了 \(sent)")
  }

  /// 新加的四个偏好：默认值和滚动用的一致；从偏好读（认不出的修饰键动作当原样）
  @Test func newPreferences() throws {
    #expect(Prefs.defaults[Prefs.smoothScrollAccelerates] as? Bool == S.Settings().accelerates)
    #expect(Prefs.defaults[Prefs.smoothScrollHorizontal] as? Bool == S.Settings().smoothsHorizontal)
    #expect(
      Prefs.defaults[Prefs.smoothScrollOptionAction] as? String
        == S.Settings().optionAction.rawValue)
    #expect(
      Prefs.defaults[Prefs.smoothScrollControlAction] as? String
        == S.Settings().controlAction.rawValue)
    let suite = TestDefaults.name("smooth-scroll")
    let defaults = try #require(UserDefaults(suiteName: suite))
    defer { TestDefaults.remove(suite) }
    defaults.set(false, forKey: Prefs.smoothScrollAccelerates)
    defaults.set(false, forKey: Prefs.smoothScrollHorizontal)
    defaults.set("fast", forKey: Prefs.smoothScrollOptionAction)
    defaults.set("zoom", forKey: Prefs.smoothScrollControlAction)
    #expect(Prefs.defaults[Prefs.smoothScrollCommandZooms] as? Bool == S.Settings().commandZooms)
    defaults.set(true, forKey: Prefs.smoothScrollCommandZooms)
    #expect(
      SmoothScroll.settings(defaults)
        == S.Settings(
          accelerates: false, smoothsHorizontal: false, optionAction: .fast, commandZooms: true))
    // 设置页「拨一格约滑几秒」
    #expect(abs(SmoothScrollTab.glide(50) - 0.372) < 1e-9)
    #expect(SmoothScrollTab.glide(0) == 0)
  }

  // MARK: 滑

  /// 放完的帧加起来一点不差、每帧同向、越来越慢，一秒内滑完；默认平滑程度九成五在 0.4 秒内
  @Test func motionDeliversEveryPixel() {
    let tau = S.Settings().tau
    for distance in [1.0, 7.3, 40, 120, -333.7, 4000] {
      var motion = S.Motion()
      motion.add(dx: 0, dy: distance)
      var sent = 0
      var frames: [Int] = []
      while !motion.isIdle, frames.count < 1000 {
        let step = motion.step(dt: 1.0 / 120, tau: tau)
        #expect(step.dx == 0)
        sent += step.dy
        frames.append(step.dy)
      }
      #expect(sent == Int(distance.rounded()))
      #expect(frames.allSatisfy { $0 == 0 || ($0 > 0) == (distance > 0) })
      #expect(Double(frames.count) / 120 < 1.2, "\(distance)：\(frames.count) 帧")
    }
    var motion = S.Motion()
    motion.add(dx: 0, dy: 400)
    var sent = 0
    for _ in 0..<Int(0.4 * 120) { sent += motion.step(dt: 1.0 / 120, tau: tau).dy }
    #expect(sent >= 380)
  }

  /// 同向接着拨：叠上去；往回拨：没滚完的扔掉、马上往回走
  @Test func motionAccumulatesAndReverses() {
    var motion = S.Motion()
    motion.add(dx: 0, dy: 40)
    motion.add(dx: 0, dy: 40)
    #expect(motion.remainingY == 80)
    _ = motion.step(dt: 1.0 / 60, tau: 0.12)
    #expect(motion.remainingY > 0 && motion.remainingY < 80)
    motion.add(dx: 0, dy: -40)
    #expect(motion.remainingY == -40)
    var sent = 0
    while !motion.isIdle { sent += motion.step(dt: 1.0 / 60, tau: 0.12).dy }
    #expect(sent == -40)
    // 两个轴都有的一格：各管各的，反了的那个轴才扔
    motion.add(dx: 30, dy: -10)
    motion.add(dx: -5, dy: -10)
    #expect(motion.remainingX == -5 && motion.remainingY == -20)
  }

  /// 上下滑到一半改拨左右（横着的滚轮、按下 ⇧）：剩下的那截扔掉，之后只往左右走，不斜着滑；反过来也一样
  @Test func motionDropsOtherAxis() {
    let tau = S.Settings().tau
    var motion = S.Motion()
    for _ in 0..<5 { motion.add(dx: 0, dy: -40) }
    for _ in 0..<6 { _ = motion.step(dt: 1.0 / 60, tau: tau) }
    #expect(motion.remainingY < -40)
    motion.add(dx: 40, dy: 0)
    #expect(motion.remainingX == 40 && motion.remainingY == 0)
    var sent = 0
    for _ in 0..<3 {
      let step = motion.step(dt: 1.0 / 60, tau: tau)
      #expect(step.dy == 0 && step.lines.y == 0)
      sent += step.dx
    }
    #expect(sent > 0 && motion.remainingX > 0)
    motion.add(dx: 0, dy: 40)
    #expect(motion.remainingX == 0 && motion.remainingY == 40)
  }

  /// 帧上的整数行数攒够 10 个像素才算一行（不够写 0）：一格拆成多少帧，加起来都是定点那份的行数；和像素同向；接着拨接着攒，
  /// 往回拨从头攒
  @Test(arguments: [60.0, 120, 144]) func linesAddUp(hz: Double) {
    let tau = S.Settings().tau
    for (distance, expected) in [(40.0, 4), (-40, -4), (120, 12), (20, 2), (5, 1), (3, 0)] {
      var motion = S.Motion()
      motion.add(dx: distance, dy: distance)
      var sent = (x: 0, y: 0)
      while !motion.isIdle {
        let step = motion.step(dt: 1 / hz, tau: tau)
        #expect(step.lines.y == 0 || (step.lines.y > 0) == (step.dy > 0))
        // 没有像素的帧不发：行数不能落在它上面
        #expect(step.dy != 0 || step.lines.y == 0)
        sent = (sent.x + step.lines.x, sent.y + step.lines.y)
      }
      #expect(sent.x == expected && sent.y == expected, "\(distance)")
    }
    var motion = S.Motion()
    motion.add(dx: 0, dy: 40)
    var lines = 0
    for _ in 0..<4 { lines += motion.step(dt: 1 / hz, tau: tau).lines.y }
    motion.add(dx: 0, dy: 40)
    while !motion.isIdle { lines += motion.step(dt: 1 / hz, tau: tau).lines.y }
    #expect(lines == 8)
  }

  /// 再拨一格换了地方（issue #50）：原来没滚完的扔掉、新地方只滚新拨的这一格；同一个地方（手晃几个点）接着叠、跟着最近那一格。
  /// 别的进程、同一个进程里挪开 40 点以上（另一扇窗口、侧栏和正文）都算换了地方
  @Test func motionDropsRemainderOnNewTarget() {
    let right = S.Target(pid: 100, location: CGPoint(x: 900, y: 400))
    var motion = S.Motion()
    motion.add(dx: 0, dy: 120, to: right)
    _ = motion.step(dt: 1.0 / 60, tau: 0.12)
    let left = motion.remainingY
    let jitter = S.Target(pid: 100, location: CGPoint(x: 920, y: 430))
    motion.add(dx: 0, dy: 40, to: jitter)
    // 两级加起来是浮点和：差在最后几位
    #expect(abs(motion.remainingY - (left + 40)) < 1e-9 && motion.target == jitter)
    let other = S.Target(pid: 200, location: CGPoint(x: 925, y: 430))
    motion.add(dx: 0, dy: 40, to: other)
    #expect(motion.remainingY == 40 && motion.target == other)
    motion.add(dx: 10, dy: 0, to: S.Target(pid: 200, location: CGPoint(x: 300, y: 430)))
    #expect(motion.remainingX == 10 && motion.remainingY == 0)
    var sent = 0
    while !motion.isIdle { sent += motion.step(dt: 1.0 / 60, tau: 0.12).dx }
    #expect(sent == 10)
  }

  /// 会吞事件的拦截不收鼠标按下（企业微信点聊天卡片卡顿，2026-11-30：收了的话每一下点击都要等滚动线程回话）；
  /// 按下只在只听的那个里
  @Test func clicksAreOnlyListened() {
    let clicks = ScrollTap.mask([.leftMouseDown, .rightMouseDown, .otherMouseDown])
    #expect(ScrollTap.mask(ScrollTap.swallowedTypes) == ScrollTap.mask([.scrollWheel]))
    #expect(ScrollTap.mask(ScrollTap.listenedTypes) == clicks)
  }

  /// 帧是最近那一格滚轮的拷贝（issue #50）：位置和系统记的目标都跟着那一格——滑着时鼠标挪走，帧还投到原处；整数行数是给它的
  /// 那个；没公开的 175–178（加速过的、原始的 X / Y）是这一帧的像素，不留着原来那一整格；别的距离、连续、修饰键清空、「方向已经翻过」和新建的像素滚动一样；时刻是现在；记号写在帧的事件源上（拷贝带着原滚轮的事件源，发出去时
  /// 按事件源上的记号算，字段上写的留不住：liveProbe 实测，这里只能看事件源）。目标从那一格上读。只建事件、不发
  @Test func frameFollowsLastWheel() throws {
    let wheel = try #require(
      CGEvent(
        scrollWheelEvent2Source: nil, units: .line, wheelCount: 2, wheel1: -3, wheel2: 0, wheel3: 0
      ))
    wheel.location = CGPoint(x: 123, y: 456)
    wheel.flags = .maskShift
    wheel.setIntegerValueField(.eventTargetUnixProcessID, value: 4242)
    wheel.setIntegerValueField(.scrollWheelEventScrollCount, value: 5)
    let raws = try (175...178).map { try #require(CGEventField(rawValue: $0)) }
    for (raw, value) in zip(raws, [0, -3.5, 0, -1]) { wheel.setDoubleValueField(raw, value: value) }
    #expect(ScrollTap.target(wheel) == S.Target(pid: 4242, location: CGPoint(x: 123, y: 456)))
    let source = try #require(CGEventSource(stateID: .privateState))
    let ints: [CGEventField] = [
      .scrollWheelEventDeltaAxis1, .scrollWheelEventPointDeltaAxis1, .scrollWheelEventDeltaAxis2,
      .scrollWheelEventPointDeltaAxis2, .scrollWheelEventIsContinuous, .scrollWheelEventScrollCount,
      .eventSourceUserData,
    ]
    let doubles: [CGEventField] = [
      .scrollWheelEventFixedPtDeltaAxis1, .scrollWheelEventFixedPtDeltaAxis2,
    ]
    let steps: [(Int, Int, lines: (x: Int, y: Int))] = [
      (0, 7, (0, 1)), (0, -7, (0, 0)), (5, 0, (1, 0)), (-33, 120, (-3, 12)), (0, 1, (0, 0)),
    ]
    for (dx, dy, lines) in steps {
      let frame = try #require(
        ScrollTap.frame(
          from: wheel, dx: dx, dy: dy, lines: lines, inverted: 1, marker: ScrollTap.ownMarker,
          source: source))
      let fresh = try #require(
        ScrollTap.frame(
          from: nil, dx: dx, dy: dy, lines: lines, inverted: 1, marker: ScrollTap.ownMarker,
          source: source))
      #expect(frame.getIntegerValueField(.scrollWheelEventDeltaAxis1) == Int64(lines.y))
      #expect(frame.getIntegerValueField(.scrollWheelEventDeltaAxis2) == Int64(lines.x))
      #expect(frame.getIntegerValueField(.scrollWheelEventPointDeltaAxis1) == Int64(dy))
      #expect(frame.getIntegerValueField(.scrollWheelEventPointDeltaAxis2) == Int64(dx))
      // 系统给像素滚动算的定点行数：S.Motion.pixelsPerLine 照它
      let fixed = frame.getDoubleValueField(.scrollWheelEventFixedPtDeltaAxis1)
      #expect(abs(fixed - Double(dy) / S.Motion.pixelsPerLine) < 0.001)
      #expect(raws.map { frame.getDoubleValueField($0) } == [dx, dy, dx, dy].map(Double.init))
      #expect(frame !== wheel)
      #expect(frame.location == wheel.location)
      #expect(ScrollTap.target(frame) == ScrollTap.target(wheel))
      #expect(CGEventSource(event: frame)?.userData == ScrollTap.ownMarker)
      for field in ints {
        #expect(frame.getIntegerValueField(field) == fresh.getIntegerValueField(field), "\(field)")
      }
      for field in doubles {
        #expect(frame.getDoubleValueField(field) == fresh.getDoubleValueField(field), "\(field)")
      }
      #expect(frame.flags == fresh.flags && !frame.flags.contains(.maskShift))
      let ns = try #require(NSEvent(cgEvent: frame))
      #expect(ns.scrollingDeltaY == CGFloat(dy) && ns.scrollingDeltaX == CGFloat(dx))
      #expect(ns.hasPreciseScrollingDeltas && ns.isDirectionInvertedFromDevice)
      #expect(abs(ns.timestamp - ProcessInfo.processInfo.systemUptime) < 1)
    }
    // 别的工具把自己的记号写在了原来那一格上（同类工具 issue 区：远控、键鼠共享工具会这样）：帧上照样是我们的记号（B10）
    let marked = try #require(CGEventSource(stateID: .privateState))
    marked.userData = 0x0BAD
    let foreign = try #require(wheel.copy())
    foreign.setSource(marked)
    foreign.setIntegerValueField(.eventSourceUserData, value: 0x0BAD)
    let relabeled = try #require(
      ScrollTap.frame(
        from: foreign, dx: 0, dy: 7, lines: (0, 1), inverted: 0, marker: ScrollTap.ownMarker,
        source: source))
    #expect(CGEventSource(event: relabeled)?.userData == ScrollTap.ownMarker)
    // 没有事件源时退回新建的（位置是现在的光标）
    let bare = try #require(
      ScrollTap.frame(
        from: wheel, dx: 0, dy: 7, lines: (0, 1), inverted: 0, marker: ScrollTap.ownMarker,
        source: nil))
    #expect(bare.getIntegerValueField(.scrollWheelEventScrollCount) == 0)
  }

  /// 线程被耽搁了很久：这一帧也只按 maxStep 放，不一下子跳到底
  @Test func longGapsAreCapped() {
    var motion = S.Motion()
    motion.add(dx: 0, dy: 1000)
    let step = motion.step(dt: 5, tau: 0.12)
    #expect(step.dy > 0 && step.dy < 400)
    #expect(motion.step(dt: -1, tau: 0.12).dy == 0)
  }

  /// 一串里夹的单独一格反向不理；连着两格反向才认（只丢第一格）；隔得久的反向马上认
  @Test func bounceIsIgnored() {
    var bounce = S.Bounce()
    // （左右, 上下, 时刻）→ 认不认
    let steps: [(Double, Double, Double, Bool)] = [
      (0, -40, 0, true), (0, -40, 0.03, true),
      // 一串里夹的单独一格反向
      (0, 40, 0.04, false), (0, -40, 0.06, true),
      // 真往回拨：第一格丢，第二格认，之后照常
      (0, 40, 0.08, false), (0, 40, 0.1, true), (0, 40, 0.12, true),
      // 停了一会儿再往回：马上认
      (0, -40, 0.5, true),
      // 换到另一个轴不算反向；左右之间也认抖动
      (40, 0, 0.51, true), (-40, 0, 0.52, false),
    ]
    for (dx, dy, time, expected) in steps {
      let accepted = bounce.accept(dx: dx, dy: dy, time: time)
      #expect(accepted == expected, "时刻 \(time)")
    }
  }

  // MARK: 停用的 App、别的工具

  /// issue #89：远程桌面 App（自带的停用名单里）里「鼠标上下反向」不起作用，App 自己的设置页、连上的 Windows 里都是——停用原来
  /// 连反向一起不管。停用的 App 在前台时只是不平滑：一格还是一格，反向照开关来，正在滑的那一段停下；没开反向的原样放过
  @Test func excludedAppsStillReverse() {
    var settings = S.Settings()
    let remote = S.isExcluded(app: "com.microsoft.rdc.macos", category: nil, list: [])
    #expect(remote)
    #expect(S.decide(.init(dy: -1), settings: settings, excluded: remote) == .pass)
    settings.reverseVertical = true
    let down = S.decide(.init(dy: -1), settings: settings, excluded: remote)
    #expect(down == .flip(vertical: true, horizontal: false))
    #expect(S.halts(.init(dy: -1), decision: down))
    // 用户自己加的、游戏同样；左右反向、⇧ 拨的跟着上下反向，同不停用时
    settings.reverseHorizontal = true
    #expect(
      S.decide(.init(dy: 2, dx: -1), settings: settings, excluded: true)
        == .flip(vertical: true, horizontal: true))
    settings.reverseHorizontal = false
    #expect(
      S.decide(.init(dx: 1, shift: true), settings: settings, excluded: true)
        == .flip(vertical: false, horizontal: true))
    // 触控板照旧放过
    #expect(
      S.decide(.init(continuous: true, phased: true, dy: -1), settings: settings, excluded: true)
        == .pass)
  }

  /// 停用按这一格去的 App 判（B2）：主线程按系统认的 bundle id 和分类算，认不出的（没有 bundle id、没有分类，如 Wine 包着的
  /// 游戏、命令行程序）是 unknown，滚动线程照前台 App 判
  @Test func targetExclusionFromSystemIdentity() {
    #expect(S.targetExclusion(app: "com.vmware.fusion", category: nil, list: []) == .excluded)
    #expect(S.targetExclusion(app: "com.apple.Safari", category: nil, list: []) == .allowed)
    #expect(
      S.targetExclusion(app: "com.example.a", category: nil, list: ["com.example.a"]) == .excluded)
    #expect(
      S.targetExclusion(app: nil, category: "public.app-category.action-games", list: [])
        == .excluded)
    #expect(S.targetExclusion(app: nil, category: nil, list: []) == .unknown)
    #expect(
      S.TargetExclusion.unknown.excluded == nil && S.TargetExclusion.allowed.excluded == false)
  }

  @Test func excludedApps() {
    #expect(S.isGame(category: "public.app-category.games"))
    #expect(S.isGame(category: "public.app-category.role-playing-games"))
    #expect(!S.isGame(category: "public.app-category.developer-tools"))
    #expect(!S.isGame(category: "games") && !S.isGame(category: nil))
    #expect(S.isExcluded(app: "com.example.a", category: nil, list: ["com.example.a"]))
    #expect(S.isExcluded(app: "com.vmware.fusion", category: nil, list: []))
    // 远程桌面的控制端（2026-12-25 补）
    for app in [
      "com.carriez.rustdesk", "com.youqu.todesk.mac", "com.oray.sunlogin.macclient",
      "com.netease.uuremote",
    ] {
      #expect(S.isExcluded(app: app, category: nil, list: []), "\(app)")
    }
    #expect(S.isExcluded(app: nil, category: "public.app-category.action-games", list: []))
    #expect(
      !S.isExcluded(app: "com.apple.Safari", category: "public.app-category.productivity", list: [])
    )
  }

  /// 远程控制软件被控那一端：按可执行文件的路径认，不分大小写
  @Test func remoteControlSenders() {
    #expect(S.isRemoteControl(executable: "/Applications/CrossDesk.app/Contents/MacOS/CrossDesk"))
    #expect(S.isRemoteControl(executable: "/Applications/RustDesk.app/Contents/MacOS/RustDesk"))
    #expect(!S.isRemoteControl(executable: "/Applications/Safari.app/Contents/MacOS/Safari"))
  }

  /// 替用户发滚轮的程序整个放过（截图工具自动滚动、键盘滚动），远程控制的照旧只反向，别的照常平滑
  @Test(arguments: [
    ("/Applications/CleanShot X.app/Contents/MacOS/CleanShot X", S.Sender.scroller),
    ("/Applications/Shottr.app/Contents/MacOS/Shottr", .scroller),
    ("/Applications/Homerow.app/Contents/MacOS/Homerow", .scroller),
    ("/Applications/RustDesk.app/Contents/MacOS/RustDesk", .remoteControl),
    ("/Applications/Safari.app/Contents/MacOS/Safari", nil),
    // 只认 .app 的名字，不认路径里碰巧有的字
    ("/Users/homerow/bin/tool", nil),
  ]) func senders(path: String, expected: S.Sender?) {
    #expect(S.sender(executable: path) == expected)
  }

  /// 按整行滚的终端（iTerm2 默认把 deltaY 往外取整）：帧上的定点只在攒够一行的那几帧才有数，一格一共四行；像素一点不少
  @Test(arguments: [60.0, 120]) func wholeLinesForTerminals(hz: Double) throws {
    #expect(S.wantsWholeLines(executable: "/Applications/iTerm.app/Contents/MacOS/iTerm2"))
    #expect(!S.wantsWholeLines(executable: "/Applications/Safari.app/Contents/MacOS/Safari"))
    let wheel = try #require(
      CGEvent(
        scrollWheelEvent2Source: nil, units: .line, wheelCount: 2, wheel1: 1, wheel2: 0, wheel3: 0))
    let source = try #require(CGEventSource(stateID: .privateState))
    func roll(wholeLines: Bool) throws -> (rows: Double, pixels: Double) {
      var motion = S.Motion()
      motion.add(dx: 0, dy: 40)
      var (rows, pixels) = (0.0, 0.0)
      while !motion.isIdle {
        let step = motion.step(dt: 1 / hz, tau: S.Settings().tau)
        guard step.dy != 0 else { continue }
        let frame = try #require(
          ScrollTap.frame(
            from: wheel, dx: 0, dy: step.dy, lines: step.lines, wholeLines: wholeLines, inverted: 0,
            marker: ScrollTap.ownMarker, source: source))
        let event = try #require(NSEvent(cgEvent: frame))
        rows += event.deltaY.rounded(.awayFromZero)
        pixels += event.scrollingDeltaY
      }
      return (rows, pixels)
    }
    let whole = try roll(wholeLines: true)
    #expect(whole.rows == 4)
    #expect(whole.pixels == 40)
    // 不这么写就是一帧一行
    #expect(try roll(wholeLines: false).rows >= 20)
  }

  /// 菜单开着时记下时刻、合上清掉；合上的那一声漏了，再看一眼没开着就清掉；已经合上的不会被晚到的「还开着」记回去
  @Test func menusPauseSmoothing() throws {
    let suite = "smooth-scroll-menu-\(UUID().uuidString)"
    let defaults = try #require(UserDefaults(suiteName: suite))
    defer { defaults.removePersistentDomain(forName: suite) }
    let scroll = SmoothScroll(defaults: defaults, observes: false)
    func seen() -> TimeInterval? { scroll.shared.state.withLock(\.menuSeen) }
    #expect(seen() == nil)
    scroll.menuBegan()
    let began = try #require(seen())
    SmoothScroll.recheckMenu(shared: scroll.shared, isOpen: true)
    #expect(try #require(seen()) >= began)
    SmoothScroll.recheckMenu(shared: scroll.shared, isOpen: false)
    #expect(seen() == nil)
    SmoothScroll.recheckMenu(shared: scroll.shared, isOpen: true)
    #expect(seen() == nil)
    scroll.menuBegan()
    scroll.menuEnded()
    #expect(seen() == nil)
  }

  @Test func otherToolsAreNamed() {
    #expect(
      S.runningOtherTools([
        ("com.caldis.Mos", "Mos"), ("com.apple.Safari", "Safari"), (nil, nil),
        ("com.pilotmoon.scroll-reverser", nil),
      ]) == ["Mos", "com.pilotmoon.scroll-reverser"])
    #expect(SmoothScrollTab.warning(failed: false, others: []) == nil)
    let both = SmoothScrollTab.warning(failed: true, others: ["A", "B"]) ?? ""
    #expect(both.contains("关掉再打开"))
    #expect(both.contains("「A」「B」也在处理鼠标滚轮"))
  }

  /// 偏好读成设置：没存过是默认值（临时偏好域，不碰用户的）
  @Test func settingsFromDefaults() throws {
    let suite = TestDefaults.name("smooth-scroll")
    let defaults = try #require(UserDefaults(suiteName: suite))
    defer { TestDefaults.remove(suite) }
    #expect(SmoothScroll.settings(defaults) == S.Settings())
    defaults.set("soft", forKey: Prefs.smoothScrollMode)
    #expect(.soft == SmoothScroll.settings(defaults).mode)
    defaults.set("unknown", forKey: Prefs.smoothScrollMode)
    #expect(.classic == SmoothScroll.settings(defaults).mode)
    defaults.set(80, forKey: Prefs.smoothScrollStrength)
    defaults.set(150, forKey: Prefs.smoothScrollSpeed)
    defaults.set(true, forKey: Prefs.smoothScrollReverseVertical)
    #expect(
      SmoothScroll.settings(defaults)
        == S.Settings(strength: 80, speed: 150, reverseVertical: true))
  }

  /// 「滚动」页脚的恢复默认：只管模式和两条滑块，回到的正是滚动用的默认值，反向开关不动（临时偏好域）
  @Test func resetRestoresModeAndSliders() throws {
    #expect(
      SmoothScrollTab.resetKeys == [
        Prefs.smoothScrollMode, Prefs.smoothScrollStrength, Prefs.smoothScrollSpeed,
      ])
    #expect(Prefs.defaults[Prefs.smoothScrollStrength] as? Int == S.Settings().strength)
    #expect(Prefs.defaults[Prefs.smoothScrollSpeed] as? Int == S.Settings().speed)
    let suite = TestDefaults.name("smooth-scroll")
    let defaults = try #require(UserDefaults(suiteName: suite))
    defer { TestDefaults.remove(suite) }
    defaults.set(80, forKey: Prefs.smoothScrollStrength)
    defaults.set(150, forKey: Prefs.smoothScrollSpeed)
    defaults.set(true, forKey: Prefs.smoothScrollReverseVertical)
    defaults.set("soft", forKey: Prefs.smoothScrollMode)
    #expect(SettingsReset.differs(SmoothScrollTab.resetKeys, in: defaults))
    _ = SettingsReset.reset(SmoothScrollTab.resetKeys, in: defaults, domain: suite)
    #expect(SmoothScroll.settings(defaults) == S.Settings(reverseVertical: true))
  }

  // MARK: 屏幕边上的滚轮（issue #71）

  /// AppKit 的 frame 换成全局坐标；认外沿：两块屏相接的那段不算、角上先看近的那条、只认设了动作的、离边 2 点以内
  @Test func edgesAreOuterSidesOnly() {
    // 主屏 1440×900；右边接一块 1920×1080（底对齐）；主屏上面还有一块 1440×900
    let displays = S.globalFrames([
      CGRect(x: 0, y: 0, width: 1440, height: 900),
      CGRect(x: 1440, y: 0, width: 1920, height: 1080),
      CGRect(x: 0, y: 900, width: 1440, height: 900),
    ])
    #expect(
      displays == [
        CGRect(x: 0, y: 0, width: 1440, height: 900),
        CGRect(x: 1440, y: -180, width: 1920, height: 1080),
        CGRect(x: 0, y: -900, width: 1440, height: 900),
      ])
    let all = Set(FingerGesture.Edge.allCases)
    func edge(_ x: CGFloat, _ y: CGFloat, _ wanted: Set<FingerGesture.Edge> = all)
      -> FingerGesture.Edge?
    {
      S.edge(at: CGPoint(x: x, y: y), displays: displays, wanted: wanted)
    }
    #expect(edge(0, 450) == .left)
    #expect(edge(1.5, 450) == .left)
    #expect(edge(2, 450) == nil)
    #expect(edge(3359.5, 500) == .right)
    #expect(edge(700, -900) == .top)
    #expect(edge(700, 899) == .bottom)
    // 主屏右边接着另一块、上边接着另一块，右边那块的左边整段贴着别的屏：都不算
    #expect(edge(1439, 450) == nil)
    #expect(edge(700, 0) == nil)
    #expect(edge(1440, -100) == nil)
    // 角上：先看离得近的；它没设动作就看另一条
    #expect(edge(0, 899) == .left)
    #expect(edge(0, 899, [.bottom]) == .bottom)
    #expect(edge(0, 450, [.right]) == nil)
    #expect(edge(0, 450, []) == nil)
    // 不在任何一块屏里
    #expect(edge(-50, 450) == nil)
  }

  /// 哪一格换成调一档：只要一格一格的鼠标滚轮、不带修饰键、没停用、拨的是上下那个；往前拨是调高，自然滚动翻过的翻回来
  @Test func edgeStepFollowsTheHand() {
    #expect(S.edgeStep(S.Wheel(dy: 1), inverted: false, excluded: false) == 1)
    #expect(S.edgeStep(S.Wheel(dy: -3), inverted: false, excluded: false) == -1)
    #expect(S.edgeStep(S.Wheel(dy: -1), inverted: true, excluded: false) == 1)
    #expect(S.edgeStep(S.Wheel(dy: 1), inverted: false, excluded: true) == nil)
    #expect(S.edgeStep(S.Wheel(dx: 1), inverted: false, excluded: false) == nil)
    #expect(S.edgeStep(S.Wheel(continuous: true, dy: 1), inverted: false, excluded: false) == nil)
    #expect(S.edgeStep(S.Wheel(phased: true, dy: 1), inverted: false, excluded: false) == nil)
    for wheel in [
      S.Wheel(dy: 1, option: true), S.Wheel(dy: 1, shift: true), S.Wheel(dy: 1, command: true),
      S.Wheel(dy: 1, control: true),
    ] {
      #expect(S.edgeStep(wheel, inverted: false, excluded: false) == nil)
    }
  }

  /// 四条边的偏好：键名、默认关、只认关 / 亮度 / 音量（别的当关）、留在本机不同步（临时偏好域）
  @Test func edgePreferences() throws {
    #expect(FingerGesture.Edge.left.wheelEffectKey == "smoothScrollEdgeLeft")
    #expect(FingerGesture.Edge.bottom.wheelEffectKey == "smoothScrollEdgeBottom")
    let suite = TestDefaults.name("smooth-scroll")
    let defaults = try #require(UserDefaults(suiteName: suite))
    defer { TestDefaults.remove(suite) }
    for edge in FingerGesture.Edge.allCases {
      #expect(Prefs.defaults[edge.wheelEffectKey] as? String == EdgeEffect.off.rawValue)
      #expect(SettingsSync.localKeys.contains(edge.wheelEffectKey))
      #expect(SmoothScroll.wheelEffect(edge, in: defaults) == .off)
    }
    defaults.set(EdgeEffect.volume.rawValue, forKey: FingerGesture.Edge.right.wheelEffectKey)
    defaults.set(EdgeEffect.switchApps.rawValue, forKey: FingerGesture.Edge.top.wheelEffectKey)
    defaults.set("later", forKey: FingerGesture.Edge.left.wheelEffectKey)
    #expect(SmoothScroll.wheelEffect(.right, in: defaults) == .volume)
    #expect(SmoothScroll.wheelEffect(.top, in: defaults) == .off)
    #expect(SmoothScroll.wheelEffect(.left, in: defaults) == .off)
  }

  // MARK: 按需的实机自检

  /// 见文件头。合成的探针滚轮：3 行往下，应滑出 120 点
  @Test(
    .enabled(if: ProcessInfo.processInfo.environment["KITTY_LIVE_SMOOTH_SCROLL"] == "1")
  )
  func liveProbe() async throws {
    try #require(Permissions.isAccessibilityTrusted, "测试宿主没有「辅助功能」授权")
    // 两轮串行进行，避免两个拦截同时吞掉同一探针事件。
    for mode in [S.Mode.classic, .soft] {
      try await checkLiveScroll(mode)
    }
  }

  private func checkLiveScroll(_ mode: S.Mode) async throws {
    let suite = TestDefaults.name("smooth-scroll-live")
    let defaults = try #require(UserDefaults(suiteName: suite))
    defer { TestDefaults.remove(suite) }
    defaults.set(true, forKey: Feature.smoothScroll.prefsKey)
    defaults.set(mode.rawValue, forKey: Prefs.smoothScrollMode)
    let scroll = SmoothScroll(defaults: defaults)
    scroll.shared.state.withLock { $0.probe = true }
    // 起之前本进程已有的拦截（片段展开没有输入监控时也有一个同掩码的只听鼠标按下）：下面按多出来的算
    let before = Self.ownTaps()
    scroll.apply()
    defer {
      defaults.set(false, forKey: Feature.smoothScroll.prefsKey)
      scroll.apply()
    }
    #expect(scroll.status == .running)
    for _ in 0..<40 where !scroll.shared.isListening {
      try await Task.sleep(for: .milliseconds(50))
    }
    let listening = scroll.shared.isListening
    try #require(listening, "拦截没建起来")

    // 系统记下的、本进程的拦截：滚动线程多建了两个——会吞的只收滚轮，三种鼠标按下在只听的那个里（企业微信点卡片卡顿）
    let taps = Self.ownTaps()
    print(
      "smooth-scroll-probe 拦截 "
        + taps.map { "\($0.listen ? "只听" : "会吞") 0x\(String($0.mask, radix: 16))" }
        .joined(separator: "、") + "；输入监控 \(CGPreflightListenEventAccess())")
    let added = { (listen: Bool, types: [CGEventType]) in
      let count = { (list: [(listen: Bool, mask: CGEventMask)]) in
        list.filter { $0.listen == listen && $0.mask == ScrollTap.mask(types) }.count
      }
      return count(taps) - count(before)
    }
    #expect(added(false, ScrollTap.swallowedTypes) == 1)
    #expect(added(true, ScrollTap.listenedTypes) == 1)
    #expect(!taps.contains { !$0.listen && $0.mask & ScrollTap.mask(ScrollTap.listenedTypes) != 0 })

    // 一格：第一帧多快、一共多远、多久滑完
    let posted = ProcessInfo.processInfo.systemUptime
    let spot = try Self.postProbe(lines: -3)
    try await Task.sleep(for: .milliseconds(900))
    let frames = scroll.shared.state.withLock { state in
      defer { state.probeFrames = [] }
      return state.probeFrames
    }
    let first = try #require(frames.first, "一帧都没收到")
    let total = frames.reduce(0) { $0 + $1.dy }
    let span = (frames.last?.time ?? first.time) - first.time
    print(
      "smooth-scroll-probe \(mode.rawValue) 第一帧 \(Int((first.time - posted) * 1000)) ms，\(frames.count) 帧，"
        + "共 \(total) 点，滑了 \(Int(span * 1000)) ms；帧在 \(first.location)（探针那一格在 \(spot)），"
        + "目标进程 \(first.targetPID)")
    let displayTicks = scroll.shared.state.withLock { $0.probeDisplayTicks }
    let gaps = zip(frames.dropFirst(), frames).map { ($0.time - $1.time) * 1000 }.sorted()
    if !gaps.isEmpty {
      print("smooth-scroll-probe 显示回调 \(displayTicks)，输出间隔中位数 \(gaps[gaps.count / 2]) ms")
    }
    // 几块屏刷新率不一样时经典也跟刷新信号（ScrollClock.select）
    let rates = Set(NSScreen.screens.map(\.maximumFramesPerSecond))
    if mode == .classic, rates.count == 1 { #expect(0 == displayTicks) }
    #expect(total == -120)
    #expect(frames.allSatisfy { $0.dy <= 0 && $0.dx == 0 })
    // issue #50：帧是那一格的拷贝、在它的位置；会话层加了注解的那一点上有目标进程（帧照它 postToPid）
    #expect(frames.allSatisfy { $0.location == spot })
    #expect(first.targetPID > 0)
    #expect(first.time - posted < 0.05)
    #expect(frames.count > 10 && span < 0.8)

    // 主线程卡住半秒：帧照样出（拦截和出帧都在滚动线程上）
    try Self.postProbe(lines: 3)
    let blockStart = ProcessInfo.processInfo.systemUptime
    usleep(500_000)
    let blockEnd = ProcessInfo.processInfo.systemUptime
    try await Task.sleep(for: .milliseconds(600))
    let during = scroll.shared.state.withLock { state in
      state.probeFrames.filter { $0.time > blockStart && $0.time < blockEnd }
    }
    print("smooth-scroll-probe 主线程卡住的半秒里出了 \(during.count) 帧")
    let back = scroll.shared.state.withLock { $0.probeFrames.reduce(0) { $0 + $1.dy } }
    #expect(during.count > 10)
    #expect(back == 120)

    // 停：线程退出、拦截撤掉
    defaults.set(false, forKey: Feature.smoothScroll.prefsKey)
    scroll.apply()
    for _ in 0..<40 where scroll.shared.isListening {
      try await Task.sleep(for: .milliseconds(50))
    }
    let stillListening = scroll.shared.isListening
    try #require(!stillListening)
    #expect(scroll.status == .off)
  }

  /// 本进程开着的事件拦截（只听不听、掩码），只读系统的列表
  private static func ownTaps() -> [(listen: Bool, mask: CGEventMask)] {
    var count: UInt32 = 0
    CGGetEventTapList(0, nil, &count)
    // 多留几格：两次调用之间别处可能又建了拦截
    var list = [CGEventTapInformation](repeating: .init(), count: Int(count) + 16)
    CGGetEventTapList(UInt32(list.count), &list, &count)
    return list.prefix(Int(count))
      .filter { $0.tappingProcess == getpid() && $0.enabled }
      .map { ($0.options == .listenOnly, $0.eventsOfInterest) }
  }

  /// 带探针记号的合成滚轮（行单位：不连续，同鼠标滚轮）；返回它的位置（光标那里）
  @discardableResult private static func postProbe(lines: Int32) throws -> CGPoint {
    let event = try #require(
      CGEvent(
        scrollWheelEvent2Source: nil, units: .line, wheelCount: 1, wheel1: lines, wheel2: 0,
        wheel3: 0))
    // 不带修饰键（系统修饰键状态卡着时新建的事件会带上：带 ⌘ 的不吞、会落到光标下的窗口去缩放）
    event.flags = []
    event.setIntegerValueField(.eventSourceUserData, value: ScrollTap.probeMarker)
    event.post(tap: .cgSessionEventTap)
    return event.location
  }

  /// 见文件头：只听不改，打印真滚轮给的值
  @Test(
    .enabled(
      if: ProcessInfo.processInfo.environment["KITTY_SMOOTH_SCROLL_RECORD"] != nil))
  func record() async throws {
    let seconds =
      Int(ProcessInfo.processInfo.environment["KITTY_SMOOTH_SCROLL_RECORD"] ?? "")
      ?? 15
    let recorder = Recorder()
    let tap = CGEvent.tapCreate(
      tap: .cgSessionEventTap, place: .tailAppendEventTap, options: .listenOnly,
      eventsOfInterest: CGEventMask(1) << CGEventMask(CGEventType.scrollWheel.rawValue),
      callback: { _, type, event, refcon in
        guard type == .scrollWheel, let refcon else { return Unmanaged.passUnretained(event) }
        let field = { (name: CGEventField) in event.getIntegerValueField(name) }
        let line =
          "连续 \(field(.scrollWheelEventIsContinuous)) 阶段 \(field(.scrollWheelEventScrollPhase))/"
          + "\(field(.scrollWheelEventMomentumPhase)) 行 \(field(.scrollWheelEventDeltaAxis1)) "
          + "定点 \(event.getDoubleValueField(.scrollWheelEventFixedPtDeltaAxis1)) "
          + "像素 \(field(.scrollWheelEventPointDeltaAxis1)) 左右行 \(field(.scrollWheelEventDeltaAxis2)) "
          + "设备 \(ScrollTap.senderField.flatMap { ScrollTap.device(sender: field($0)) }.map { "\($0)" } ?? "合成的") "
          + "时刻 \(event.timestamp / 1_000_000) ms"
        Unmanaged<Recorder>.fromOpaque(refcon).takeUnretainedValue().lines.withLock {
          $0.append(line)
        }
        return Unmanaged.passUnretained(event)
      }, userInfo: Unmanaged.passUnretained(recorder).toOpaque())
    let port = try #require(tap, "建不起只听的拦截")
    let source = CFMachPortCreateRunLoopSource(nil, port, 0)
    CFRunLoopAddSource(CFRunLoopGetMain(), source, .commonModes)
    print("smooth-scroll-record 开始：\(seconds) 秒里拨鼠标滚轮（慢拨几格、快拨一串），也可以在触控板上划几下")
    try await Task.sleep(for: .seconds(seconds))
    CFRunLoopRemoveSource(CFRunLoopGetMain(), source, .commonModes)
    CFMachPortInvalidate(port)
    for line in recorder.lines.withLock({ $0 }) { print("smooth-scroll-record \(line)") }
    withExtendedLifetime(recorder) {}
  }

  /// record() 的拦截回调往这里记（回调拿到的是它的指针）
  private final class Recorder: Sendable {
    let lines = Mutex<[String]>([])
  }
}
