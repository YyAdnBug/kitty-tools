// 触控板手势插件（TrackpadGestures/）：识别（FingerGesture、TapSequence——Trackpad Edges 的 GestureChecks.swift 里多指、角落、边缘的
// 那几条照搬过来，他按主线程定时器 consumePress 的长按改成看帧的时间）、主线程上轻点 / 双击怎么分（TapDispatch）、角落的一下让给点按
// （ClickYield）、偏好里那一段的读写（认不出的行原样留着）、听哪几种、按 App 停用、系统的三指手势，边缘滑动（E1）的设置、触感节奏
// （他的 HapticCadence 自检照搬）、钉指针的状态、发出去的媒体键 MediaKeys 认不认，和 G1（收帧的闭包在后台线程上调不 trap）。
// **不订真的 Touchpad、不注册框架的回调、不读真触点、不建事件拦截、不挪指针、不发合成事件**；偏好读临时偏好域。

import CoreGraphics
import Foundation
import Synchronization
import Testing

@testable import KittyTools

@MainActor
struct TrackpadGesturesTests {
  /// 他的 fingers(_:x:)：一排按着的手指，id 从 1 起、横着隔 0.08
  private static func fingers(_ count: Int, x: Double = 0.3) -> [TouchPoint] {
    (1...count).map { TouchPoint(id: Int32($0), x: x + 0.08 * Double($0), y: 0.5, state: 4) }
  }

  /// GestureChecks.swift 里多指的那几条：轻点按最多同时几根算、一根根抬起来也算；挪了不算；太久不算；长按过的抬起来不算轻点
  @Test func tapsAndHoldsFromTrackpadEdges() {
    var gesture = FingerGesture()
    func frame(_ touches: [TouchPoint], _ time: Double) -> FingerGesture.Event? {
      gesture.update(touches, at: time)
    }
    #expect(frame(Self.fingers(3), 6) == nil)
    #expect(gesture.holdCandidate == 3)
    #expect(frame([], 6.1) == .tap(fingers: 3))
    #expect(frame(Self.fingers(3), 7) == nil)
    #expect(frame(Self.fingers(4), 7.04) == nil)
    #expect(gesture.holdCandidate == 4)
    #expect(frame(Array(Self.fingers(4).dropLast()), 7.1) == nil)
    #expect(gesture.holdCandidate == nil)
    #expect(frame([], 7.2) == .tap(fingers: 4))
    // 他的 consumePress（0.55 s 的定时器到点再认一次）：这里看帧的时间，到点算一次，之后再按着、抬起来都不算
    #expect(frame(Self.fingers(4), 8) == nil)
    #expect(frame(Self.fingers(4), 8.3) == nil)
    #expect(frame(Self.fingers(4), 8.56) == .hold(fingers: 4))
    #expect(frame(Self.fingers(4), 8.7) == nil)
    #expect(gesture.holdCandidate == nil)
    #expect(frame([], 8.8) == nil)
    #expect(frame(Self.fingers(3), 9) == nil)
    #expect(frame(Self.fingers(3, x: 0.4), 9.1) == nil)
    #expect(gesture.holdCandidate == nil)
    #expect(frame([], 9.2) == nil)
    #expect(frame(Self.fingers(5), 10) == nil)
    #expect(frame([], 10.4) == nil)
    #expect(gesture.idle)
  }

  /// 一根手指在某个角
  private static func finger(_ x: Double, _ y: Double, id: Int32 = 1) -> [TouchPoint] {
    [TouchPoint(id: id, x: x, y: y, state: 4)]
  }

  /// GestureChecks.swift 里角落的那几条，加上：四个角各认对（9%，y = 1 是上沿；左下角那个点是 2026-11-28 真机探针里的）、
  /// 挪了没过 slop 却出了角不算、两根手指 / 换了一根手指不算、太久不算、角落不认长按、单指在中间和边上不算
  @Test func cornerTaps() {
    var gesture = FingerGesture()
    func frame(_ touches: [TouchPoint], _ time: Double) -> FingerGesture.Event? {
      gesture.update(touches, at: time)
    }
    #expect(frame(Self.finger(0.04, 0.04), 11) == nil)
    #expect(frame([], 11.1) == .corner(.bottomLeft))
    #expect(frame(Self.finger(0.96, 0.96), 12) == nil)
    #expect(frame(Self.finger(0.89, 0.96), 12.1) == nil)
    #expect(frame([], 12.2) == nil)
    let corners: [(Double, Double, FingerGesture.Corner)] = [
      (0.02, 0.98, .topLeft), (0.97, 0.93, .topRight), (0.004, 0.008, .bottomLeft),
      (0.95, 0.05, .bottomRight),
    ]
    for (index, (x, y, corner)) in corners.enumerated() {
      let start = 20 + Double(index)
      #expect(frame(Self.finger(x, y), start) == nil)
      #expect(frame(Self.finger(x, y), start + 0.2) == nil)
      #expect(frame([], start + 0.3) == .corner(corner), "\(corner)")
    }
    // 挪了 0.01（没过 slop）却出了角
    #expect(frame(Self.finger(0.085, 0.95), 30) == nil)
    #expect(frame(Self.finger(0.095, 0.95), 30.05) == nil)
    #expect(frame([], 30.1) == nil)
    // 两根手指都在角上不算
    #expect(frame(Self.finger(0.03, 0.03) + Self.finger(0.06, 0.05, id: 2), 31) == nil)
    #expect(frame([], 31.1) == nil)
    // 快快点两下、中间没有一帧是空的（前一根还在「正在离开」，后一根已经碰上；2026-11-28 真机探针）：换了一根就是两下
    #expect(frame(Self.finger(0.03, 0.03), 32) == nil)
    #expect(frame(Self.finger(0.03, 0.04, id: 2), 32.12) == .corner(.bottomLeft))
    #expect(frame([], 32.2) == .corner(.bottomLeft))
    // 换上来的那一根挪出了角，第二下不算，第一下照样算
    #expect(frame(Self.finger(0.03, 0.03), 33) == nil)
    #expect(frame(Self.finger(0.3, 0.3, id: 2), 33.1) == .corner(.bottomLeft))
    #expect(frame([], 33.2) == nil)
    // 太久；按着一秒也不算长按（拇指搭在角上）
    #expect(frame(Self.finger(0.03, 0.03), 33) == nil)
    #expect(frame(Self.finger(0.03, 0.03), 33.6) == nil)
    #expect(frame(Self.finger(0.03, 0.03), 34) == nil)
    #expect(frame([], 34.1) == nil)
    // 中间、左边缘中间
    #expect(frame(Self.finger(0.5, 0.5), 35) == nil)
    #expect(frame([], 35.1) == nil)
    #expect(frame(Self.finger(0.05, 0.5), 36) == nil)
    #expect(frame([], 36.1) == nil)
    #expect(FingerGesture.Corner(x: 0.1, y: 0.95) == nil)
    #expect(FingerGesture.Corner(x: 0.95, y: 0.1) == nil)
    #expect(gesture.idle)
  }

  /// 长按的候选变了（多落下一根）从那一帧重新算，前面三指那一段不算进来
  @Test func holdRestartsWhenTheFingerCountChanges() {
    var gesture = FingerGesture()
    #expect(gesture.update(Self.fingers(3), at: 0) == nil)
    #expect(gesture.update(Self.fingers(4), at: 0.3) == nil)
    #expect(gesture.update(Self.fingers(4), at: 0.6) == nil)
    #expect(gesture.update(Self.fingers(4), at: 0.86) == .hold(fingers: 4))
    // 挪了一点点（没过 0.035 / 0.05）照样算
    var drift = FingerGesture()
    #expect(drift.update(Self.fingers(5), at: 0) == nil)
    let moved = Self.fingers(5).map { TouchPoint(id: $0.id, x: $0.x + 0.03, y: 0.54, state: 4) }
    #expect(drift.update(moved, at: 0.6) == .hold(fingers: 5))
  }

  /// 只认真按着的（悬着的、正在离开的不算）；两指、六指不算；抬起一根又落下另一根的不算
  @Test func onlyTouchingFingersCount() {
    var gesture = FingerGesture()
    let hovering = Self.fingers(3) + [TouchPoint(id: 9, x: 0.9, y: 0.5, state: 2)]
    #expect(gesture.update(hovering, at: 0) == nil)
    #expect(
      gesture.update([TouchPoint(id: 1, x: 0.38, y: 0.5, state: 5)], at: 0.1) == .tap(fingers: 3))
    #expect(gesture.update(Self.fingers(2), at: 1) == nil)
    #expect(gesture.update([], at: 1.1) == nil)
    #expect(gesture.update(Self.fingers(6, x: 0.2), at: 2) == nil)
    #expect(gesture.update([], at: 2.1) == nil)
    let three = Self.fingers(3)
    #expect(gesture.update(three, at: 3) == nil)
    #expect(gesture.update(Array(three.prefix(2)), at: 3.05) == nil)
    let swapped = Array(three.prefix(2)) + [TouchPoint(id: 7, x: 0.62, y: 0.5, state: 4)]
    #expect(gesture.update(swapped, at: 3.1) == nil)
    #expect(gesture.update([], at: 3.2) == nil)
  }

  /// 他的 TapSequence 那几条（前台 App 那一维换成设备）：0.29 s 内同一种第二下 = 双击，别的手指数、别的设备各等各的
  @Test func doubleTapsPairTheSameDeviceAndFingers() throws {
    var sequence = TapSequence()
    // 宏里不能直接调会改它的方法：经两个小函数
    func tap(_ key: TapSequence.Key, _ time: Double) -> TapSequence.Pending? {
      sequence.tap(key, at: time)
    }
    func take(_ pending: TapSequence.Pending) -> Bool { sequence.takeSingle(pending) }
    let three = TapSequence.Key(device: 1, source: .fingers(3))
    let four = TapSequence.Key(device: 1, source: .fingers(4))
    let otherDevice = TapSequence.Key(device: 2, source: .fingers(3))
    let corner = TapSequence.Key(device: 1, source: .corner(.bottomLeft))
    let cornerSingle = try #require(tap(corner, 12.98))
    let threeSingle = try #require(tap(three, 13))
    let fourSingle = try #require(tap(four, 13.03))
    let otherSingle = try #require(tap(otherDevice, 13.05))
    #expect(tap(three, 13.15) == nil)
    #expect(tap(corner, 13.15) == nil)
    #expect(!take(threeSingle))
    #expect(!take(cornerSingle))
    #expect(take(fourSingle))
    #expect(take(otherSingle))
    // 过了 0.29 s 的第二下重新开始等，前一下作废
    let late = try #require(tap(three, 20))
    let next = try #require(tap(three, 20.3))
    #expect(!take(late))
    #expect(take(next))
  }

  /// 主线程上：没绑双击的轻点当场做（拍板 B1）；绑了双击，第一下等着，0.29 s 内第二下是双击、等着的那下作废，没有第二下就算轻点
  @Test func tapWaitsOnlyWhenADoubleTapIsBound() {
    var dispatch = TapDispatch()
    let tap = TrackpadGesture(fingers: 4, kind: .tap)
    let double = TrackpadGesture(fingers: 4, kind: .doubleTap)
    let four = TrackpadGesture.Source.fingers(4)
    #expect(dispatch.tap(device: 1, source: four, at: 0, bound: { $0 == tap }) == .fire(tap))
    #expect(dispatch.tap(device: 1, source: .fingers(3), at: 0, bound: { $0 == tap }) == .none)
    let both: (TrackpadGesture) -> Bool = { $0 == tap || $0 == double }
    guard case .wait(let first) = dispatch.tap(device: 1, source: four, at: 1, bound: both) else {
      Issue.record("绑了双击时第一下要等")
      return
    }
    #expect(dispatch.tap(device: 1, source: four, at: 1.2, bound: both) == .fire(double))
    #expect(dispatch.expire(first, bound: both) == nil)
    guard case .wait(let lone) = dispatch.tap(device: 1, source: four, at: 5, bound: both) else {
      Issue.record("绑了双击时第一下要等")
      return
    }
    #expect(dispatch.expire(lone, bound: both) == tap)
    // 只绑了双击：等够了什么都不做
    let onlyDouble: (TrackpadGesture) -> Bool = { $0 == double }
    guard case .wait(let alone) = dispatch.tap(device: 1, source: four, at: 9, bound: onlyDouble)
    else {
      Issue.record("绑了双击时第一下要等")
      return
    }
    #expect(dispatch.expire(alone, bound: onlyDouble) == nil)
  }

  /// 角落同一套：只绑了轻点的角当场做；绑了双击的等第二下。那个角的一下让给了点按（cancel）时在等的第一下作废、
  /// 之后的一下重新开始等，别的角不受影响
  @Test func cornerTapsDispatchLikeFingers() {
    var dispatch = TapDispatch()
    let bottomLeft = TrackpadGesture.Source.corner(.bottomLeft)
    let topRight = TrackpadGesture.Source.corner(.topRight)
    let leftTap = TrackpadGesture(corner: .bottomLeft, kind: .tap)
    let leftDouble = TrackpadGesture(corner: .bottomLeft, kind: .doubleTap)
    let rightTap = TrackpadGesture(corner: .topRight, kind: .tap)
    #expect(
      dispatch.tap(device: 1, source: topRight, at: 0, bound: { $0 == rightTap }) == .fire(rightTap)
    )
    let bound: (TrackpadGesture) -> Bool = { $0 == leftTap || $0 == leftDouble || $0 == rightTap }
    guard case .wait(let first) = dispatch.tap(device: 1, source: bottomLeft, at: 1, bound: bound)
    else {
      Issue.record("绑了双击时第一下要等")
      return
    }
    #expect(dispatch.tap(device: 1, source: topRight, at: 1.1, bound: bound) == .fire(rightTap))
    dispatch.cancel(device: 1, source: bottomLeft)
    #expect(dispatch.expire(first, bound: bound) == nil)
    guard case .wait(let again) = dispatch.tap(device: 1, source: bottomLeft, at: 1.2, bound: bound)
    else {
      Issue.record("作废之后的一下重新开始等")
      return
    }
    #expect(dispatch.tap(device: 1, source: bottomLeft, at: 1.4, bound: bound) == .fire(leftDouble))
    #expect(dispatch.expire(again, bound: bound) == nil)
  }

  /// 角落的一下让给点按：主线程收到前 0.5 s、后 0.15 s 里按下过鼠标（左右中键都算）就不做
  @Test func cornerTapsYieldToClicks() {
    #expect(!ClickYield.coincides(tapAt: 100, mouseDowns: []))
    #expect(ClickYield.coincides(tapAt: 100, mouseDowns: [99.7]))
    #expect(ClickYield.coincides(tapAt: 100, mouseDowns: [100.1]))
    #expect(ClickYield.coincides(tapAt: 100, mouseDowns: [99.55]))
    #expect(!ClickYield.coincides(tapAt: 100, mouseDowns: [99.4, 100.2]))
    #expect(ClickYield.coincides(tapAt: 100, mouseDowns: [99, 99.9, 101]))
  }

  /// 偏好里那一段：默认四指轻点是剪贴板历史；认得的按九种的先后写回，认不出的（更新版本的手指数、目标）照原样排在后面，
  /// 同一种两行只认第一行、没有等号的扔掉；设一种时它原来认不出的那一行一起换掉
  @Test func bindingsRoundTripAndKeepUnknownLines() {
    let fourTap = TrackpadGesture(fingers: 4, kind: .tap)
    let fiveHold = TrackpadGesture(fingers: 5, kind: .hold)
    let threeTap = TrackpadGesture(fingers: 3, kind: .tap)
    #expect(
      TrackpadGestureBindings(text: TrackpadGestureBindings.defaultText).targets == [
        fourTap: .action(.clipboard)
      ])
    var bindings = TrackpadGestureBindings(
      text: [
        "5.hold=command:script:/x/y.sh", "6.tap=action:clipboard", "3.tap=action:futureThing",
        "4.tap=action:launcher", "4.tap=action:clipboard", "nonsense", "3.doubleTap=url:https://x",
      ].joined(separator: "\n"))
    #expect(
      bindings.targets == [fourTap: .action(.launcher), fiveHold: .command("script:/x/y.sh")])
    #expect(
      bindings.text
        == "4.tap=action:launcher\n5.hold=command:script:/x/y.sh\n6.tap=action:clipboard\n"
        + "3.tap=action:futureThing\n3.doubleTap=url:https://x")
    bindings[threeTap] = .action(.screenshot)
    bindings[fourTap] = nil
    #expect(
      bindings.text
        == "3.tap=action:screenshot\n5.hold=command:script:/x/y.sh\n6.tap=action:clipboard\n"
        + "3.doubleTap=url:https://x")
    #expect(TrackpadGestureBindings(text: bindings.text) == bindings)
    #expect(TrackpadGestureBindings(text: "").isEmpty)
    #expect(TrackpadGestureBindings(text: "").text.isEmpty)
    #expect(TrackpadGesture(key: "5.doubleTap") == TrackpadGesture(fingers: 5, kind: .doubleTap))
    for key in ["2.tap", "6.hold", "4.tap.x", "four.tap", "4.", ".tap", "4.tripleTap"] {
      #expect(TrackpadGesture(key: key) == nil, "\(key)")
    }
    #expect(TrackpadGestureTarget(stored: "command:") == nil)
    #expect(TrackpadGestureTarget(stored: "action:") == nil)
    #expect(TrackpadGesture.all.count == 17)
  }

  /// 角落那八种：「bottomLeft.doubleTap=action:screenshot」，排在手指的后面；角落的长按、认不出的角原样留着；默认没有角落
  @Test func cornerBindingsRoundTrip() {
    let leftDouble = TrackpadGesture(corner: .bottomLeft, kind: .doubleTap)
    let rightTap = TrackpadGesture(corner: .topRight, kind: .tap)
    var bindings = TrackpadGestureBindings(
      text: [
        "bottomLeft.doubleTap=action:screenshot", "bottomLeft.hold=action:launcher",
        "middle.tap=action:clipboard", "4.tap=action:clipboard",
      ].joined(separator: "\n"))
    #expect(
      bindings.targets == [
        leftDouble: .action(.screenshot),
        TrackpadGesture(fingers: 4, kind: .tap): .action(.clipboard),
      ])
    bindings[rightTap] = .command("system:lock")
    #expect(
      bindings.text
        == "4.tap=action:clipboard\ntopRight.tap=command:system:lock\n"
        + "bottomLeft.doubleTap=action:screenshot\nbottomLeft.hold=action:launcher\n"
        + "middle.tap=action:clipboard")
    #expect(TrackpadGestureBindings(text: bindings.text) == bindings)
    #expect(TrackpadGesture(key: "topLeft.tap") == TrackpadGesture(corner: .topLeft, kind: .tap))
    #expect(TrackpadGesture(key: "bottomRight.hold") == nil)
    #expect(
      TrackpadGestureBindings(text: TrackpadGestureBindings.defaultText).targets.keys.allSatisfy {
        $0.fingers != nil
      })
    #expect(Set(TrackpadGesture.all.filter { $0.fingers == nil }.map(\.key)).count == 8)
  }

  /// 听哪几种：轻点、双击都要认轻点；一种都没绑 = 不听（不订触控板）
  @Test func listensOnlyForBoundFingerCounts() {
    #expect(TrackpadGestures.listening(for: []) == nil)
    #expect(
      TrackpadGestures.listening(for: [
        TrackpadGesture(fingers: 4, kind: .tap), TrackpadGesture(fingers: 3, kind: .doubleTap),
        TrackpadGesture(fingers: 5, kind: .hold),
      ]) == TrackpadGestures.Listening(taps: [3, 4], holds: [5]))
    #expect(
      TrackpadGestures.listening(for: [
        TrackpadGesture(corner: .bottomLeft, kind: .doubleTap),
        TrackpadGesture(corner: .topRight, kind: .tap),
      ]) == TrackpadGestures.Listening(taps: [], holds: [], corners: [.bottomLeft, .topRight]))
  }

  /// 打字时手掌搭着触控板会被认成四指长按（2026-11-28 真机探针）：最近 1 秒按过键就不认长按
  @Test func holdsAreIgnoredWhileTyping() {
    #expect(TrackpadGestures.isTyping(secondsSinceKey: 0.2))
    #expect(TrackpadGestures.isTyping(secondsSinceKey: 0.99))
    #expect(!TrackpadGestures.isTyping(secondsSinceKey: 1.5))
    #expect(!TrackpadGestures.isTyping(secondsSinceKey: .infinity))
    // 第七轮体检 E9 评审：最后一次按下是本 App 自己发的（快进快退的 ← / →、手势绑的键、粘贴的 ⌘V）不算打字；
    // 自家发键之后用户又按了键（差得远）照样算
    #expect(!TrackpadGestures.isTyping(secondsSinceKey: 0.3, secondsSinceOwnKey: 0.31))
    #expect(!TrackpadGestures.isTyping(secondsSinceKey: 0.3, secondsSinceOwnKey: 0.28))
    #expect(TrackpadGestures.isTyping(secondsSinceKey: 0.1, secondsSinceOwnKey: 0.6))
    #expect(TrackpadGestures.isTyping(secondsSinceKey: 0.3, secondsSinceOwnKey: .infinity))
  }

  /// 按 App 停用跟着快捷键页（拍板 B7）：动作看那一条停没停它，启动器命令只跟「全部」
  @Test func blockedTargetsFollowTheShortcutsPage() {
    let clipboard = TrackpadGestureTarget.action(.clipboard)
    let command = TrackpadGestureTarget.command("system:lock")
    #expect(!clipboard.isBlocked(by: nil))
    #expect(!command.isBlocked(by: nil))
    #expect(clipboard.isBlocked(by: .all))
    #expect(command.isBlocked(by: .all))
    #expect(clipboard.isBlocked(by: .only([.clipboard])))
    #expect(!TrackpadGestureTarget.action(.launcher).isBlocked(by: .only([.clipboard])))
    #expect(!command.isBlocked(by: .only([.clipboard])))
  }

  /// 系统的三指手势（拍板 B6）：两个域里有一个是「三指轻点 = 查询」（2）/ 开着三指拖移就算；只读
  @Test func systemThreeFingerGesturesAreRead() throws {
    let names = (0..<2).map { _ in TestDefaults.name("kitty-test") }
    let builtIn = try #require(UserDefaults(suiteName: names[0]))
    let magic = try #require(UserDefaults(suiteName: names[1]))
    defer { for name in names { TestDefaults.remove(name) } }
    #expect(TrackpadSystemConflicts.read([builtIn, magic]) == TrackpadSystemConflicts())
    builtIn.set(0, forKey: TrackpadSystemConflicts.lookUpKey)
    magic.set(2, forKey: TrackpadSystemConflicts.lookUpKey)
    #expect(TrackpadSystemConflicts.read([builtIn, magic]) == .init(lookUp: true, drag: false))
    #expect(TrackpadSystemConflicts.read([builtIn]) == TrackpadSystemConflicts())
    builtIn.set(true, forKey: TrackpadSystemConflicts.dragKey)
    #expect(TrackpadSystemConflicts.read([builtIn]) == .init(lookUp: false, drag: true))
    magic.set(true, forKey: TrackpadSystemConflicts.tapToClickKey)
    #expect(TrackpadSystemConflicts.read([magic]).tapToClick)
    #expect(!TrackpadSystemConflicts.read([builtIn]).tapToClick)
  }

  /// G1：框架是在它自己的线程上交帧的。在后台线程上经插件真正用的收帧闭包喂一下四指轻点、一下没绑的三指轻点、左下角和
  /// 没绑的右上角各一下，不能 trap；只有绑了的那几种交到 onEvent
  @Test func trackerRunsOnABackgroundThread() async {
    let box = EventBox()
    let consumer = TrackpadGestures.consumer(
      feeding: GestureTracker(taps: [4], holds: [], corners: [.bottomLeft], onEvent: box.onEvent))
    let four = Self.fingers(4)
    let bottomLeft = Self.finger(0.02, 0.03)
    let topRight = Self.finger(0.98, 0.97)
    await withCheckedContinuation { (continuation: CheckedContinuation<Void, Never>) in
      DispatchQueue.global().async {
        consumer(1, TouchFrame(time: 1, touches: four))
        consumer(1, TouchFrame(time: 1.1, touches: []))
        consumer(1, TouchFrame(time: 2, touches: Array(four.prefix(3))))
        consumer(1, TouchFrame(time: 2.1, touches: []))
        consumer(1, TouchFrame(time: 3, touches: bottomLeft))
        consumer(1, TouchFrame(time: 3.1, touches: []))
        consumer(1, TouchFrame(time: 4, touches: topRight))
        consumer(1, TouchFrame(time: 4.1, touches: []))
        continuation.resume()
      }
    }
    #expect(box.events.withLock { $0 } == [.tap(fingers: 4), .corner(.bottomLeft)])
  }
}

/// 边缘滑动（E1）：他的 GestureChecks 里边缘那几条、钉指针、设置、触感、发出去的键
@MainActor
struct TrackpadEdgeTests {
  /// 他的默认（Settings.swift 的 GestureSettings.slides）：左边亮度 0.055、右边音量 0.055、上边切换 App 0.12、下边预览 0.017
  private static let upstream: [FingerGesture.Edge: Double] = [
    .left: 0.055, .right: 0.055, .top: 0.12, .bottom: 0.017,
  ]

  private static func finger(_ x: Double, _ y: Double, id: Int32 = 1) -> [TouchPoint] {
    [TouchPoint(id: id, x: x, y: y, state: 4)]
  }

  /// GestureChecks.swift 里边缘的那几条（他的 allowSlide: false = 那条边没设动作，这里传空的 slides）：下边认出来走 4 步、往回 -3 步、
  /// 抬起来停（commit）；左边走 2 步、滑出边停（不 commit）；右边往下 -1 步；上边走 2 步、离开上沿停；角上的不开滑动、照样是角落轻点
  @Test func edgeSlidesFromTrackpadEdges() {
    var gesture = FingerGesture()
    func frame(_ touches: [TouchPoint], _ time: Double, slides: Bool = true) -> FingerGesture.Event?
    {
      gesture.update(touches, at: time, slides: slides ? Self.upstream : [:])
    }
    #expect(frame(Self.finger(0.25, 0.04), 1) == nil)
    #expect(gesture.slidePhase == .pending)
    #expect(frame(Self.finger(0.32, 0.045), 1.1) == .slide(.bottom, steps: 4))
    #expect(gesture.slidePhase == .sliding)
    #expect(frame(Self.finger(0.26, 0.05), 1.2) == .slide(.bottom, steps: -3))
    #expect(frame([], 1.3) == .slideEnded(.bottom, commit: true))
    #expect(gesture.slidePhase == .none)
    #expect(frame(Self.finger(0.25, 0.04), 2, slides: false) == nil)
    #expect(frame(Self.finger(0.60, 0.04), 2.1, slides: false) == nil)
    #expect(frame([], 2.2) == nil)
    #expect(frame(Self.finger(0.02, 0.44), 3) == nil)
    #expect(frame(Self.finger(0.03, 0.56), 3.1) == .slide(.left, steps: 2))
    #expect(frame(Self.finger(0.22, 0.57), 3.15) == .slideEnded(.left, commit: false))
    #expect(frame([], 3.2) == nil)
    #expect(frame(Self.finger(0.99, 0.50), 4) == nil)
    #expect(frame(Self.finger(0.98, 0.43), 4.1) == .slide(.right, steps: -1))
    #expect(frame([], 4.2) == .slideEnded(.right, commit: true))
    #expect(frame(Self.finger(0.30, 0.97), 5) == nil)
    #expect(frame(Self.finger(0.60, 0.97), 5.1) == .slide(.top, steps: 2))
    #expect(frame([], 5.2) == .slideEnded(.top, commit: true))
    #expect(frame(Self.finger(0.30, 0.97), 5.3) == nil)
    #expect(frame(Self.finger(0.64, 0.97), 5.4) == .slide(.top, steps: 2))
    #expect(frame(Self.finger(0.64, 0.81), 5.5) == .slideEnded(.top, commit: false))
    #expect(frame([], 5.6) == nil)
    #expect(frame(Self.finger(0.04, 0.04), 11) == nil)
    #expect(gesture.slidePhase == .none)
    #expect(frame([], 11.1) == .corner(.bottomLeft))
    #expect(frame(Self.finger(0.96, 0.96), 12) == nil)
    #expect(gesture.slidePhase == .none)
    #expect(frame(Self.finger(0.89, 0.96), 12.1) == nil)
    #expect(frame([], 12.2) == nil)
    #expect(gesture.idle)
  }

  /// 落在哪条边（6.5%，角先认）、还在不在边上（14%）、顺着 / 横着各多远
  @Test func edgeBands() {
    typealias Edge = FingerGesture.Edge
    #expect(Edge(startingAt: 0.065, y: 0.5) == .left)
    #expect(Edge(startingAt: 0.066, y: 0.5) == nil)
    #expect(Edge(startingAt: 0.94, y: 0.5) == .right)
    #expect(Edge(startingAt: 0.5, y: 0.94) == .top)
    #expect(Edge(startingAt: 0.5, y: 0.06) == .bottom)
    #expect(Edge(startingAt: 0.5, y: 0.5) == nil)
    // 角上（两个方向都在 9% 以内）不开滑动
    #expect(Edge(startingAt: 0.03, y: 0.05) == nil)
    #expect(Edge(startingAt: 0.97, y: 0.95) == nil)
    // 靠近角、只有一个方向在 9% 以内：还是边
    #expect(Edge(startingAt: 0.03, y: 0.1) == .left)
    #expect(Edge.left.keeps(x: 0.14, y: 0.5) && !Edge.left.keeps(x: 0.15, y: 0.5))
    #expect(Edge.bottom.keeps(x: 0.9, y: 0.14) && !Edge.top.keeps(x: 0.5, y: 0.85))
    let left = Edge.left.distance(from: (0.02, 0.4), to: (0.05, 0.5))
    #expect(abs(left.along - 0.1) < 1e-9 && abs(left.across - 0.03) < 1e-9)
    let top = Edge.top.distance(from: (0.5, 0.97), to: (0.4, 0.95))
    #expect(abs(top.along + 0.1) < 1e-9 && abs(top.across + 0.02) < 1e-9)
  }

  /// 滑动不碍着别的：没设动作的边当普通挪指针；还没认出来时横着挪开就作废、抬起来不算任何一下；落下第二根手指就停（不 commit），
  /// 接着照样能凑成三指轻点；认出来之前挪得不够、抬起来什么都没有；换了一根手指（中间没有空帧）= 前一段抬起来了
  @Test func slidesLeaveOtherGesturesAlone() {
    var gesture = FingerGesture()
    let left: [FingerGesture.Edge: Double] = [.left: 0.055]
    func frame(_ touches: [TouchPoint], _ time: Double) -> FingerGesture.Event? {
      gesture.update(touches, at: time, slides: left)
    }
    // 右边没设动作
    #expect(frame(Self.finger(0.98, 0.5), 0) == nil)
    #expect(gesture.slidePhase == .none)
    #expect(frame(Self.finger(0.98, 0.7), 0.1) == nil)
    #expect(frame([], 0.2) == nil)
    // 从左边往里横着挪：作废，当普通挪指针
    #expect(frame(Self.finger(0.03, 0.5), 1) == nil)
    #expect(frame(Self.finger(0.08, 0.51), 1.05) == nil)
    #expect(gesture.slidePhase == .none)
    #expect(frame(Self.finger(0.08, 0.6), 1.1) == nil)
    #expect(frame([], 1.2) == nil)
    // 只挪了一点点（不到 0.022）就抬起来：不是滑动、也不是轻点
    #expect(frame(Self.finger(0.03, 0.5), 2) == nil)
    #expect(frame(Self.finger(0.03, 0.51), 2.05) == nil)
    #expect(gesture.slidePhase == .pending)
    #expect(frame([], 2.1) == nil)
    // 滑着落下第二根、第三根：停（不 commit），三根一起抬起来不算轻点（挪过了）
    #expect(frame(Self.finger(0.03, 0.3), 3) == nil)
    #expect(frame(Self.finger(0.03, 0.42), 3.1) == .slide(.left, steps: 2))
    let three =
      Self.finger(0.03, 0.42) + Self.finger(0.3, 0.5, id: 2) + Self.finger(0.4, 0.5, id: 3)
    #expect(frame(three, 3.15) == .slideEnded(.left, commit: false))
    #expect(frame([], 3.2) == nil)
    // 还没认出来就落下三根：候选作废，照样是三指轻点
    #expect(frame(Self.finger(0.03, 0.5), 4) == nil)
    let fingers =
      Self.finger(0.03, 0.5) + Self.finger(0.3, 0.5, id: 2) + Self.finger(0.4, 0.5, id: 3)
    #expect(frame(fingers, 4.05) == nil)
    #expect(gesture.slidePhase == .none)
    #expect(frame([], 4.1) == .tap(fingers: 3))
    // 换了一根手指、中间没有空帧：前一段抬起来了（commit），新的一根落在边上又是一段候选
    #expect(frame(Self.finger(0.03, 0.3), 5) == nil)
    #expect(frame(Self.finger(0.03, 0.42), 5.1) == .slide(.left, steps: 2))
    #expect(frame(Self.finger(0.03, 0.6, id: 2), 5.15) == .slideEnded(.left, commit: true))
    #expect(gesture.slidePhase == .pending)
    #expect(frame([], 5.2) == nil)
    #expect(gesture.idle)
  }

  /// 第七轮体检 E9：打字时手掌落在边上、角上不开滑动和角落（busy 只在落下、认出滑动时问）；按着鼠标键拖着沿边走不算滑动；
  /// 多指轻点照常
  @Test func edgesAndCornersWaitWhileBusy() {
    var gesture = FingerGesture()
    var busy = true
    var asked = 0
    func frame(_ touches: [TouchPoint], _ time: Double) -> FingerGesture.Event? {
      gesture.update(touches, at: time, slides: Self.upstream) {
        asked += 1
        return busy
      }
    }
    // 打字时落在下边：不开候选，挪着走也不是滑动
    #expect(frame(Self.finger(0.25, 0.04), 1) == nil)
    #expect(gesture.slidePhase == .none)
    #expect(frame(Self.finger(0.32, 0.045), 1.1) == nil)
    #expect(frame([], 1.2) == nil)
    // 打字时轻点左下角：不算
    #expect(frame(Self.finger(0.04, 0.04), 2) == nil)
    #expect(frame([], 2.1) == nil)
    // 中间没落在边上、角上的那几帧不问
    asked = 0
    #expect(frame(Self.finger(0.5, 0.5), 3) == nil)
    #expect(frame(Self.finger(0.52, 0.5), 3.1) == nil)
    #expect(frame([], 3.2) == nil)
    #expect(asked == 0)
    // 三指轻点照常
    let three =
      Self.finger(0.3, 0.5) + Self.finger(0.4, 0.5, id: 2) + Self.finger(0.5, 0.5, id: 3)
    #expect(frame(three, 4) == nil)
    #expect(frame([], 4.1) == .tap(fingers: 3))
    // 不打字了：落下时不忙，认出滑动的那一刻鼠标键按着（按下去拖）：候选作废，之后也不再开
    busy = false
    #expect(frame(Self.finger(0.25, 0.04), 5) == nil)
    #expect(gesture.slidePhase == .pending)
    busy = true
    #expect(frame(Self.finger(0.32, 0.045), 5.1) == nil)
    #expect(gesture.slidePhase == .none)
    busy = false
    #expect(frame(Self.finger(0.40, 0.045), 5.2) == nil)
    #expect(frame([], 5.3) == nil)
    // 都不忙：照常
    #expect(frame(Self.finger(0.25, 0.04), 6) == nil)
    #expect(frame(Self.finger(0.32, 0.045), 6.1) == .slide(.bottom, steps: 4))
    #expect(frame([], 6.2) == .slideEnded(.bottom, commit: true))
    #expect(frame(Self.finger(0.04, 0.04), 7) == nil)
    #expect(frame([], 7.1) == .corner(.bottomLeft))
  }

  /// 他的 HapticCadence 自检（GestureChecks.swift 里那几条，原样）
  @Test func hapticCadenceFromTrackpadEdges() {
    var feedback = HapticCadence()
    func step(
      _ style: EdgeHaptics, _ count: Int, emphasis: Bool = false, _ sampled: Double, _ now: Double
    )
      -> HapticCadence.Pulse?
    {
      feedback.step(style, count: count, emphasis: emphasis, sampledAt: sampled, now: now)
    }
    #expect(step(.layered, 1, 17, 17.005) == .tick)
    #expect(step(.layered, 3, 17.02, 17.021) == nil)
    #expect(step(.layered, 1, 17.08, 17.082) == .accent)
    #expect(step(.strong, 1, 17.1, 17.2) == nil)
    feedback.endStroke()
    #expect(step(.strong, 1, 17.3, 17.301) == .strong)
    #expect(step(.off, 1, emphasis: true, 18, 18) == nil)
    // 轻柔一直是轻的那下
    #expect(step(.light, 8, 19, 19) == .tick)
  }

  /// 钉指针：落在边上记下指针在哪，认出滑动那一帧挪回去一次，之后的指针移动都挪回去（吞掉）；停了、0.35 s 没来帧松开；
  /// 别的设备的帧不动它，别的设备钉着却很久没来帧当没有
  @Test func pointerPinFollowsTheSlide() {
    var pin = PointerPin()
    let origin = CGPoint(x: 300, y: 200)
    var reads = 0
    func frame(_ device: UInt, _ phase: FingerGesture.SlidePhase, _ now: Double) -> CGPoint? {
      pin.frame(device: device, phase: phase, at: now) {
        reads += 1
        return origin
      }
    }
    #expect(frame(1, .none, 0) == nil)
    #expect(pin.pin == nil && reads == 0)
    #expect(frame(1, .pending, 1) == nil)
    #expect(reads == 1)
    // 还没认出来：指针照常挪
    #expect(pin.moved(at: 1.01) == nil)
    #expect(frame(1, .pending, 1.02) == nil)
    #expect(reads == 1)
    #expect(frame(1, .sliding, 1.03) == origin)
    #expect(frame(1, .sliding, 1.04) == nil)
    #expect(pin.moved(at: 1.05) == origin)
    // 别的设备没在滑：不动这一个
    #expect(frame(2, .none, 1.06) == nil)
    #expect(pin.moved(at: 1.07) == origin)
    // 帧停了 0.35 s 以上：松开
    #expect(pin.moved(at: 1.5) == nil)
    #expect(pin.pin == nil)
    // 还没认出是滑动时帧停了：同样松开（不然拦截一直开着）
    #expect(frame(1, .pending, 1.6) == nil)
    #expect(pin.moved(at: 1.7) == nil && pin.pin != nil)
    #expect(pin.moved(at: 2) == nil && pin.pin == nil)
    // 滑动停了：松开
    #expect(frame(1, .pending, 2) == nil)
    #expect(frame(1, .sliding, 2.1) == origin)
    #expect(frame(1, .none, 2.2) == nil)
    #expect(pin.moved(at: 2.21) == nil)
    // 别的设备钉着、很久没来帧（重新枚举换了编号）：这个设备照样钉得上
    #expect(frame(1, .pending, 3) == nil)
    #expect(frame(2, .pending, 3.1) == nil)
    #expect(pin.pin?.device == 1)
    #expect(frame(2, .pending, 4) == nil)
    #expect(pin.pin?.device == 2)
    pin.release()
    #expect(pin.pin == nil)
    // 读不到指针位置：不钉
    #expect(pin.frame(device: 1, phase: .sliding, at: 5) { nil } == nil)
    #expect(pin.pin == nil)
  }

  /// 拦截没建着时不钉（光挪不吞，指针会一跳一跳）：PointerPinShared 直接松开、不读指针、不挪
  @Test func pinWaitsForTheTap() {
    let shared = PointerPinShared()
    shared.frame(device: 1, phase: .sliding)
    #expect(shared.pin.withLock { $0.pin } == nil)
    #expect(!shared.pinArmed)
    // 建着时：手指落在边上才开（全系统的指针移动平时不经过它），离开就关（对标排查 input-A2）
    shared.listening.add(1, ordering: .relaxed)
    shared.frame(device: 1, phase: .pending)
    #expect(shared.pinArmed)
    shared.frame(device: 2, phase: .none)
    #expect(shared.pinArmed)
    shared.frame(device: 1, phase: .none)
    #expect(!shared.pinArmed)
  }

  /// 偏好：没存过全关、每步跟着动作（0.055）、触感层次、细调关；存着的每步夹进 0.01…0.2，0 / 不是有限数用默认；认不出的动作、触感当默认
  /// （存着的不动）；只有设了动作的边进 steps；注册的默认值四条边各四个键
  @Test func edgeSettingsReadFromPrefs() throws {
    let suite = TestDefaults.name("kitty-test")
    let defaults = try #require(UserDefaults(suiteName: suite))
    defer { TestDefaults.remove(suite) }
    #expect(EdgeSlide.defaults.count == 20)
    #expect(FingerGesture.Edge.left.effectKey == "trackpadEdgeLeft")
    #expect(FingerGesture.Edge.bottom.fineKey == "trackpadEdgeBottomFine")
    let fresh = EdgeSlide.all(in: defaults)
    #expect(fresh.values.allSatisfy { $0 == EdgeSlide() })
    #expect(EdgeSlide().step == 0.055 && EdgeSlide().haptics == .layered)
    #expect(EdgeSlide.steps(fresh).isEmpty && !EdgeSlide.anyOn(in: defaults))
    defaults.set("brightness", forKey: FingerGesture.Edge.left.effectKey)
    defaults.set(0.5, forKey: FingerGesture.Edge.left.stepKey)
    defaults.set("strong", forKey: FingerGesture.Edge.left.hapticsKey)
    defaults.set(true, forKey: FingerGesture.Edge.left.fineKey)
    // 他的「实时视频预览」我们不做：当成认不出的（更新版本加的）动作
    defaults.set("preview", forKey: FingerGesture.Edge.top.effectKey)
    defaults.set("rumble", forKey: FingerGesture.Edge.top.hapticsKey)
    defaults.set("volume", forKey: FingerGesture.Edge.right.effectKey)
    defaults.set(0.003, forKey: FingerGesture.Edge.right.stepKey)
    let slides = EdgeSlide.all(in: defaults)
    #expect(
      slides[.left] == EdgeSlide(effect: .brightness, step: 0.2, haptics: .strong, fineAdjust: true)
    )
    #expect(slides[.top] == EdgeSlide())
    #expect(slides[.right]?.step == 0.01)
    #expect(EdgeSlide.steps(slides) == [.left: 0.2, .right: 0.01])
    #expect(EdgeSlide.anyOn(in: defaults))
    // 「触控板触感」总开关关着：每条边都不震，别的设置不动
    defaults.set(false, forKey: Prefs.haptics)
    #expect(EdgeSlide.all(in: defaults).values.allSatisfy { $0.haptics == .off })
    #expect(EdgeSlide(.left, in: defaults).effect == .brightness)
    defaults.set(true, forKey: Prefs.haptics)
    #expect(EdgeSlide(.left, in: defaults).haptics == .strong)
    // 更新版本写的动作留着，没被读的时候改掉
    #expect(defaults.string(forKey: FingerGesture.Edge.top.effectKey) == "preview")
    #expect(EdgeSlide.step(stored: .nan, effect: .volume) == 0.055)
    #expect(EdgeSlide.step(stored: -1, effect: .volume) == 0.055)
    #expect(EdgeSlide.step(stored: 0.07, effect: .volume) == 0.07)
    // 插件的授权跟着「有没有哪条边设了动作」
    #expect(PluginPermission.isOn(Prefs.trackpadEdge, in: defaults))
    defaults.set("off", forKey: FingerGesture.Edge.left.effectKey)
    defaults.set("off", forKey: FingerGesture.Edge.right.effectKey)
    #expect(!PluginPermission.isOn(Prefs.trackpadEdge, in: defaults))
    #expect(Set(EdgeSlide.defaults.keys).isSubset(of: Prefs.defaults.keys))
  }

  /// 发出去的键（他的 sendMediaKey）：MediaKeys 认得出是哪个键、按下还是抬起、不是连发；不细调的它接（刘海岛开着「音量和亮度」时
  /// 吞掉、自己调一格，按下吞了、抬起也吞，一下只调一次），细调的带 ⇧⌥、它交回系统（系统走四分之一格，也只一次）。只造、不发
  @Test func mediaKeysTakeOurKeysExactlyOnce() throws {
    for key in [MediaKeys.Key.brightnessUp, .brightnessDown, .volumeUp, .volumeDown] {
      for fine in [false, true] {
        let down = try #require(EdgeEffect.mediaKey(key, down: true, fine: fine))
        let up = try #require(EdgeEffect.mediaKey(key, down: false, fine: fine))
        let pressed = try #require(MediaKeys.decode(event: down))
        let released = try #require(MediaKeys.decode(event: up))
        #expect(pressed.key == key && pressed.down && !pressed.isRepeat)
        #expect(released.key == key && !released.down && !released.isRepeat)
        let takes = MediaKeys.takes(flags: down.flags, locked: false)
        #expect(takes == !fine, "\(key) fine \(fine)")
        let first = MediaKeys.verdict(down: true, isRepeat: false, held: false, takes: takes)
        #expect(first == (fine ? .pass : .act))
        let second = MediaKeys.verdict(down: false, isRepeat: false, held: !fine, takes: takes)
        #expect(second == (fine ? .pass : .swallow))
      }
    }
    #expect(EdgeEffect.brightness.key(up: true) == .brightnessUp)
    #expect(EdgeEffect.volume.key(up: false) == .volumeDown)
    #expect(EdgeEffect.off.key(up: true) == nil)
  }

  /// 听哪几种：边只在设了动作（并且有授权，apply 里定）时才算；只设了边也要订触控板；快进快退的边另记一份（换了要重订）
  @Test func listensForEdges() {
    #expect(
      TrackpadGestures.listening(for: [], edges: [.left: 0.055])
        == TrackpadGestures.Listening(taps: [], holds: [], edges: [.left: 0.055]))
    #expect(TrackpadGestures.listening(for: [], edges: [:]) == nil)
    let seeking = TrackpadGestures.listening(
      for: [], edges: [.left: 0.055, .bottom: 0.02], seekEdges: [.bottom])
    #expect(seeking?.seekEdges == [.bottom])
    #expect(seeking != TrackpadGestures.listening(for: [], edges: [.left: 0.055, .bottom: 0.02]))
  }

  /// G1：经插件真正用的收帧闭包在后台线程上喂一段左边的滑动（带钉指针的共享状态，拦截没建着：不读指针、不挪），不能 trap；
  /// 滑动走的几步和停下交到 onEvent，没设动作的右边一下都不交
  @Test func edgeTrackerRunsOnABackgroundThread() async {
    let box = EdgeEventBox()
    let consumer = TrackpadGestures.consumer(
      feeding: GestureTracker(
        taps: [], holds: [], corners: [], edges: [.left: 0.055], pin: PointerPinShared(),
        onEvent: box.onEvent))
    let frames = [
      Self.finger(0.03, 0.3), Self.finger(0.03, 0.42), [], Self.finger(0.97, 0.3),
      Self.finger(0.97, 0.42), [],
    ]
    await withCheckedContinuation { (continuation: CheckedContinuation<Void, Never>) in
      DispatchQueue.global().async {
        for (index, touches) in frames.enumerated() {
          consumer(1, TouchFrame(time: 1 + Double(index) / 10, touches: touches))
        }
        continuation.resume()
      }
    }
    #expect(
      box.events.withLock { $0 } == [.slide(.left, steps: 2), .slideEnded(.left, commit: true)])
  }
}

/// 边缘滑动 E2：切换 App（先后、走过头接上、一排摆哪一段、换不换过去）、快进快退（哪些 App、前台换了就停、发的方向键）
@MainActor
struct TrackpadEdgeSwitchTests {
  private static func finger(_ x: Double, _ y: Double) -> [TouchPoint] {
    [TouchPoint(id: 1, x: x, y: y, state: 4)]
  }

  private static func apps(_ names: [String]) -> [AppSwitch.App] {
    names.enumerated().map { AppSwitch.App(pid: pid_t($0.offset + 1), name: $0.element) }
  }

  /// 两个新动作：默认每步（切换 App 他的 0.12，快进快退 0.02），没有细调档、不发媒体键；原始值和他的同名
  @Test func newEffects() {
    #expect(EdgeEffect.allCases == [.off, .brightness, .volume, .switchApps, .seek])
    #expect(EdgeEffect.switchApps.rawValue == "switchApps" && EdgeEffect.seek.rawValue == "seek")
    #expect(EdgeEffect.switchApps.defaultStep == 0.12 && EdgeEffect.seek.defaultStep == 0.02)
    #expect(!EdgeEffect.switchApps.hasFineAdjust && !EdgeEffect.seek.hasFineAdjust)
    #expect(EdgeEffect.switchApps.key(up: true) == nil && EdgeEffect.seek.key(up: false) == nil)
    #expect(EdgeSlide(effect: .seek).step == 0.02)
    #expect(EdgeSlide.step(stored: 0, effect: .switchApps) == 0.12)
  }

  /// 切换 App 一排几个（他的切换栏宽度）：没存过 9 个、不是正数当默认、多了夹到 20；屏幕摆不下时按屏宽少摆、至少一个
  @Test func switcherSlots() throws {
    let suite = TestDefaults.name("TrackpadEdgeSwitchTests")
    let defaults = try #require(UserDefaults(suiteName: suite))
    defer { TestDefaults.remove(suite) }
    defaults.register(defaults: EdgeSlide.defaults)
    #expect(EdgeSlide(.top, in: defaults).slots == 9)
    defaults.set(12, forKey: FingerGesture.Edge.top.slotsKey)
    #expect(EdgeSlide(.top, in: defaults).slots == 12)
    defaults.set("wide", forKey: FingerGesture.Edge.top.slotsKey)
    #expect(EdgeSlide(.top, in: defaults).slots == 9)
    #expect(EdgeSlide.slots(stored: -3) == 9 && EdgeSlide.slots(stored: 99) == 20)
    #expect(AppSwitcherModel.fitting(width: 1512) == 21)
    #expect(AppSwitcherModel.fitting(width: 632 + 32) == 9)
    #expect(AppSwitcherModel.fitting(width: 10) == 1)
  }

  /// 最近用过的在前（同一个再用一次挪回最前），没记过的按名字；排的时候忘掉不在跑的
  @Test func recentAppsComeFirst() {
    var recent = RecentApps()
    for pid: pid_t in [1, 2, 3, 1] { recent.activated(pid) }
    #expect(recent.pids == [1, 3, 2])
    let running = [
      AppSwitch.App(pid: 4, name: "Zed"), AppSwitch.App(pid: 2, name: "B"),
      AppSwitch.App(pid: 5, name: "alpha"), AppSwitch.App(pid: 1, name: "Z"),
    ]
    #expect(recent.ordered(running).map(\.pid) == [1, 2, 5, 4])
    #expect(recent.pids == [1, 2])
  }

  /// 不到两个 App 不开；从前台那个起（前台不在里面从第一个起），每步挪一格，走过头从另一头接上（两个方向、一次好几步）
  @Test func selectionWrapsAround() throws {
    #expect(AppSwitch(apps: Self.apps(["A"]), front: 1, device: 7) == nil)
    var state = try #require(
      AppSwitch(apps: Self.apps(["A", "B", "C", "D"]), front: 2, device: 7))
    #expect(state.selected == 1 && state.device == 7)
    state.move(1)
    #expect(state.current.name == "C")
    state.move(2)
    #expect(state.current.name == "A")
    state.move(-1)
    #expect(state.current.name == "D")
    state.move(-9)
    #expect(state.current.name == "C")
    #expect(AppSwitch(apps: Self.apps(["A", "B"]), front: 99, device: 1)?.selected == 0)
  }

  /// 一排摆得下 9 个：选中的尽量在中间，两头不留空；App 不够 9 个全摆
  @Test func windowKeepsSelectionInView() throws {
    var state = try #require(
      AppSwitch(apps: Self.apps((1...12).map { "\($0)" }), front: 1, device: 1))
    #expect(state.window(slots: 9) == 0..<9)
    state.move(6)
    #expect(state.window(slots: 9) == 2..<11)
    state.move(5)
    #expect(state.selected == 11 && state.window(slots: 9) == 3..<12)
    let few = try #require(AppSwitch(apps: Self.apps(["A", "B", "C"]), front: 1, device: 1))
    #expect(few.window(slots: 9) == 0..<3)
  }

  /// 换不换过去：抬起来（commit）、选中的不是原来的前台才换；滑出边、第二根手指（不 commit）不换；绕一圈回到原来的也不换
  @Test func commitOnlySwitchesToAnotherApp() throws {
    var state = try #require(AppSwitch(apps: Self.apps(["A", "B", "C"]), front: 1, device: 1))
    state.move(1)
    #expect(state.target(commit: true) == 2)
    #expect(state.target(commit: false) == nil)
    state.move(2)
    #expect(state.target(commit: true) == nil)
  }

  /// 面板多大：一格 48 + 两边 8，格间 4，四周 12，下面名字一行；只有两三个 App 时至少 220 宽
  @Test func panelSize() {
    #expect(AppSwitcherModel.size(count: 9) == NSSize(width: 632, height: 112))
    #expect(AppSwitcherModel.size(count: 2) == NSSize(width: 220, height: 112))
  }

  /// 快进快退认哪些 App：浏览器（含启动器认的那些）、视频播放器；访达、不知道是谁的不认
  @Test func seekOnlyInBrowsersAndPlayers() {
    for id in [
      "com.apple.Safari", "com.google.Chrome", "company.thebrowser.Browser", "org.mozilla.firefox",
      "com.colliderli.iina", "com.apple.QuickTimePlayerX", "org.videolan.vlc",
    ] {
      #expect(EdgeEffect.seeks(id), "\(id)")
    }
    #expect(Browsers.all.allSatisfy { EdgeEffect.seeks($0.bundleID) })
    #expect(!EdgeEffect.seeks("com.apple.finder"))
    #expect(!EdgeEffect.seeks(nil))
  }

  /// 一步发什么：快进快退是 → / ←（124 / 123）按下 + 抬起，不带修饰键；切换 App、关不发键。只造、不发
  @Test func seekStepsAreArrowKeys() throws {
    for (up, code) in [(true, Int64(124)), (false, 123)] {
      let events = EdgeEffect.seek.events(up: up, fine: true)
      #expect(events.count == 2)
      #expect(events.allSatisfy { $0.getIntegerValueField(.keyboardEventKeycode) == code })
      #expect(events.map { $0.type } == [.keyDown, .keyUp])
      #expect(events.allSatisfy { $0.flags.isEmpty })
    }
    #expect(EdgeEffect.switchApps.events(up: true, fine: false).isEmpty)
    #expect(EdgeEffect.off.events(up: true, fine: false).isEmpty)
    #expect(EdgeEffect.volume.events(up: true, fine: false).count == 2)
  }

  /// 识别器那一半：调用方说不许了（快进快退时前台换了 App）就停、不算数，抬起来那一下也不算 commit
  @Test func disallowedSlideStops() {
    var gesture = FingerGesture()
    let bottom: [FingerGesture.Edge: Double] = [.bottom: 0.02]
    #expect(gesture.update(Self.finger(0.3, 0.03), at: 1, slides: bottom) == nil)
    #expect(gesture.slideEdge == .bottom)
    #expect(
      gesture.update(Self.finger(0.35, 0.03), at: 1.1, slides: bottom) == .slide(.bottom, steps: 2))
    #expect(
      gesture.update(Self.finger(0.4, 0.03), at: 1.2, slides: bottom, allowed: false)
        == .slideEnded(.bottom, commit: false))
    #expect(gesture.slideEdge == nil)
    #expect(gesture.update(Self.finger(0.5, 0.03), at: 1.3, slides: bottom) == nil)
    #expect(gesture.update([], at: 1.4, slides: bottom) == nil)
    #expect(gesture.update(Self.finger(0.3, 0.03), at: 2, slides: bottom) == nil)
    #expect(
      gesture.update(Self.finger(0.35, 0.03), at: 2.1, slides: bottom) == .slide(.bottom, steps: 2))
    #expect(
      gesture.update([], at: 2.2, slides: bottom, allowed: false)
        == .slideEnded(.bottom, commit: false))
  }

  /// 识别器（经插件真正用的收帧闭包、在后台线程上喂，G1）：前台不能快进快退时下边不开滑动（左边的亮度照常）；能的时候开，
  /// 滑到一半前台换了 App 就停（不 commit）、之后这一下不再走；换回能快进快退的 App 以后，新的一下照常
  @Test func trackerGatesSeekOnTheFrontApp() async {
    let box = SwitchEventBox()
    let tracker = GestureTracker(
      taps: [], holds: [], corners: [], edges: [.left: 0.055, .bottom: 0.02], seekEdges: [.bottom],
      onEvent: box.onEvent)
    let consumer = TrackpadGestures.consumer(feeding: tracker)
    func feed(_ frames: [[TouchPoint]], from start: Double) async {
      await withCheckedContinuation { (continuation: CheckedContinuation<Void, Never>) in
        DispatchQueue.global().async {
          for (index, touches) in frames.enumerated() {
            consumer(1, TouchFrame(time: start + Double(index) / 10, touches: touches))
          }
          continuation.resume()
        }
      }
    }
    let bottom = [Self.finger(0.3, 0.03), Self.finger(0.35, 0.03), []]
    tracker.setFront(.init(pid: 10, seeks: false))
    await feed(bottom + [Self.finger(0.03, 0.3), Self.finger(0.03, 0.42), []], from: 1)
    #expect(box.take() == [.slide(.left, steps: 2), .slideEnded(.left, commit: true)])
    tracker.setFront(.init(pid: 10, seeks: true))
    await feed(bottom, from: 2)
    #expect(box.take() == [.slide(.bottom, steps: 2), .slideEnded(.bottom, commit: true)])
    await feed([Self.finger(0.3, 0.03), Self.finger(0.35, 0.03)], from: 3)
    tracker.setFront(.init(pid: 11, seeks: true))
    await feed([Self.finger(0.4, 0.03), Self.finger(0.5, 0.03), []], from: 3.2)
    #expect(
      box.take() == [.slide(.bottom, steps: 2), .slideEnded(.bottom, commit: false)])
    await feed(bottom, from: 4)
    #expect(box.take() == [.slide(.bottom, steps: 2), .slideEnded(.bottom, commit: true)])
  }
}

nonisolated private final class SwitchEventBox: Sendable {
  let events = Mutex<[FingerGesture.Event]>([])

  var onEvent: @Sendable (UInt, FingerGesture.Event, Double) -> Void {
    { [self] _, event, _ in events.withLock { $0.append(event) } }
  }

  /// 拿走记下的那几下
  func take() -> [FingerGesture.Event] {
    events.withLock {
      defer { $0 = [] }
      return $0
    }
  }
}

nonisolated private final class EdgeEventBox: Sendable {
  let events = Mutex<[FingerGesture.Event]>([])

  var onEvent: @Sendable (UInt, FingerGesture.Event, Double) -> Void {
    { [self] _, event, _ in events.withLock { $0.append(event) } }
  }
}

/// 在（后台的）框架线程上记下交出来的那几下（Mutex 不能直接被逃逸闭包捕获，包一层；闭包在 nonisolated 的上下文里建，G1）
nonisolated private final class EventBox: Sendable {
  let events = Mutex<[FingerGesture.Event]>([])

  var onEvent: @Sendable (UInt, FingerGesture.Event, Double) -> Void {
    { [self] _, event, _ in events.withLock { $0.append(event) } }
  }
}

/// E3（2026-11-30）：发送快捷键、系统动作、只在某个 App 里做（他的 PressEffect / PressBinding / AppScope）
@MainActor
struct TrackpadGestureTargetTests {
  private static let three = TrackpadGesture(fingers: 3, kind: .tap)
  private static let corner = TrackpadGesture(corner: .bottomLeft, kind: .doubleTap)

  /// 存法往返：快捷键（键码.Carbon 修饰键位，没录的是空的）、系统动作、限定的 App 写在前面；坏的行原样留着、不认
  @Test func newTargetsRoundTrip() {
    let text = [
      "3.tap=app:com.apple.Safari;keys:13.256", "3.doubleTap=keys:", "4.hold=system:missionControl",
      "bottomLeft.doubleTap=app:com.apple.finder;system:captureSelection",
      "5.tap=keys:200.256", "5.doubleTap=keys:13.99999", "5.hold=app:;action:clipboard",
      "4.tap=app:bad id;action:clipboard", "4.doubleTap=system:explode",
      "topLeft.tap=app:com.apple.Safari", "3.hold=app:com.apple.Safari;action:clipboard",
    ].joined(separator: "\n")
    let bindings = TrackpadGestureBindings(text: text)
    #expect(bindings[Self.three] == .keys(HotKey(keyCode: 13, modifiers: 256)))
    #expect(bindings.apps[Self.three] == "com.apple.Safari")
    #expect(bindings[TrackpadGesture(fingers: 3, kind: .doubleTap)] == .keys(nil))
    #expect(bindings[TrackpadGesture(fingers: 4, kind: .hold)] == .system(.missionControl))
    #expect(bindings[Self.corner] == .system(.captureSelection))
    #expect(bindings.apps[Self.corner] == "com.apple.finder")
    #expect(bindings[TrackpadGesture(fingers: 3, kind: .hold)] == .action(.clipboard))
    // 键码超出、修饰键位不对、App 是空的 / 带空格、认不出的系统动作、只有 App 没有目标：都当认不出的行
    for key in ["5.tap", "5.doubleTap", "5.hold", "4.tap", "4.doubleTap", "topLeft.tap"] {
      #expect(TrackpadGesture(key: key).flatMap { bindings[$0] } == nil, "\(key)")
      #expect(bindings.text.contains(key + "="), "\(key) 原样留着")
    }
    #expect(TrackpadGestureBindings(text: bindings.text) == bindings)
    #expect(
      bindings.text.hasPrefix(
        "3.tap=app:com.apple.Safari;keys:13.256\n3.doubleTap=keys:\n3.hold=app:com.apple.Safari;"))
  }

  /// 用得上：快捷键要录好；限定了 App 的只在那个 App 在前台时做；清掉目标连 App 一起清，没目标设不上 App
  @Test func appScopeAndActivity() {
    var bindings = TrackpadGestureBindings(text: "")
    bindings[Self.three] = .keys(nil)
    #expect(!bindings.applies(Self.three, front: nil))
    #expect(bindings.active.isEmpty)
    bindings[Self.three] = .system(.mute)
    #expect(bindings.applies(Self.three, front: nil))
    bindings.setApp("com.apple.Safari", for: Self.three)
    #expect(bindings.applies(Self.three, front: "com.apple.Safari"))
    #expect(!bindings.applies(Self.three, front: "com.apple.finder"))
    #expect(!bindings.applies(Self.three, front: nil))
    bindings.setApp("bad;id", for: Self.three)
    #expect(bindings.apps[Self.three] == "com.apple.Safari")
    bindings.setApp(nil, for: Self.three)
    #expect(bindings.applies(Self.three, front: "com.apple.finder"))
    bindings.setApp("com.apple.Safari", for: Self.three)
    bindings[Self.three] = nil
    #expect(bindings.apps.isEmpty)
    bindings.setApp("com.apple.Safari", for: Self.three)
    #expect(bindings.apps.isEmpty)
    #expect(TrackpadGestureBindings.isBundleID("com.google.Chrome.canary-1"))
    #expect(TrackpadGestureBindings.isBundleID("com.old_app.Name"))
    #expect(!TrackpadGestureBindings.isBundleID("") && !TrackpadGestureBindings.isBundleID("a b"))
  }

  /// 发按键的才要辅助功能；按 App 停用只跟「全部」（同命令）；录好「发送快捷键」经偏好写回、不动别的行
  @Test func accessibilityBlockingAndChange() throws {
    #expect(TrackpadGestureTarget.keys(nil).needsAccessibility)
    #expect(TrackpadGestureTarget.system(.mute).needsAccessibility)
    #expect(!TrackpadGestureTarget.action(.clipboard).needsAccessibility)
    #expect(!TrackpadGestureBindings(text: "4.tap=action:clipboard").needsAccessibility)
    #expect(TrackpadGestureBindings(text: "4.tap=system:mute").needsAccessibility)
    let some = HotKeyBlock.Rule.only([.clipboard])
    #expect(!TrackpadGestureTarget.system(.mute).isBlocked(by: some))
    #expect(TrackpadGestureTarget.keys(nil).isBlocked(by: .all))
    let suite = TestDefaults.name("TrackpadGestureTargetTests")
    let defaults = try #require(UserDefaults(suiteName: suite))
    defer { TestDefaults.remove(suite) }
    defaults.set("4.tap=action:clipboard\n9.tap=action:x", forKey: Prefs.trackpadGestureBindings)
    TrackpadGestureBindings.change(
      Self.three, to: .keys(HotKey(keyCode: 0, modifiers: 0)), in: defaults)
    #expect(
      defaults.string(forKey: Prefs.trackpadGestureBindings)
        == "3.tap=keys:0.0\n4.tap=action:clipboard\n9.tap=action:x")
    // 插件要不要辅助功能：边都关着、只有发按键的手势也要
    #expect(PluginPermission.isOn(Prefs.trackpadEdge, in: defaults))
    defaults.set("4.tap=action:clipboard", forKey: Prefs.trackpadGestureBindings)
    #expect(!PluginPermission.isOn(Prefs.trackpadEdge, in: defaults))
  }

  /// 系统动作发的组合（他的 systemShortcut）；发出去的按键带修饰键，方向键另带小键盘、Fn 两位。只造、不发
  @Test func systemActionsAndKeyEvents() throws {
    #expect(TrackpadSystemAction.mute.keys == nil)
    #expect(TrackpadSystemAction.captureSelection.keys?.display == "⇧⌘4")
    #expect(TrackpadSystemAction.captureScreen.keys?.display == "⇧⌘3")
    #expect(TrackpadSystemAction.captureToolbar.keys?.display == "⇧⌘5")
    #expect(TrackpadSystemAction.fullscreen.keys?.display == "⌃⌘F")
    let close = try #require(
      TrackpadGestures.keyEvent(HotKey(keyCode: 13, modifiers: 256), down: true))
    #expect(close.getIntegerValueField(.keyboardEventKeycode) == 13)
    #expect(close.type == .keyDown && close.flags == .maskCommand)
    let up = try #require(
      TrackpadGestures.keyEvent(HotKey(keyCode: 126, modifiers: 4096), down: false))
    #expect(up.type == .keyUp)
    #expect(up.flags == [.maskControl, .maskNumericPad, .maskSecondaryFn])
  }
}

/// E3：三到五根手指按下去的点按算轻点（他的 capturedClick / consumePress）
@MainActor
struct TrackpadClickTests {
  private static func fingers(_ count: Int, x: Double = 0.4) -> [TouchPoint] {
    (0..<count).map { TouchPoint(id: Int32($0 + 1), x: x + Double($0) * 0.08, y: 0.5, state: 4) }
  }

  /// 识别器：按下去认领了的那一下抬起来不再算轻点、按久了不再算长按；没挪过的三到五指才认领，单指、挪过的不认
  @Test func consumedPressIsNotATapOrHold() {
    var gesture = FingerGesture()
    #expect(gesture.update(Self.fingers(4), at: 0) == nil)
    #expect(gesture.consumePress() == 4)
    #expect(gesture.update(Self.fingers(4), at: 1) == nil)
    #expect(gesture.update([], at: 1.1) == nil)
    var quick = FingerGesture()
    _ = quick.update(Self.fingers(3), at: 0)
    #expect(quick.consumePress() == 3)
    #expect(quick.update([], at: 0.1) == nil)
    var single = FingerGesture()
    _ = single.update(Self.fingers(1), at: 0)
    #expect(single.consumePress() == nil)
    var moved = FingerGesture()
    _ = moved.update(Self.fingers(4), at: 0)
    _ = moved.update(Self.fingers(4, x: 0.5), at: 0.05)
    #expect(moved.consumePress() == nil)
    // 手指不离开连按两下：第二下也认领（评审：不然漏给 App、带着连击数 2）；长按算过了的不认
    var twice = FingerGesture()
    _ = twice.update(Self.fingers(4), at: 0)
    #expect(twice.consumePress() == 4)
    _ = twice.update(Self.fingers(4), at: 0.2)
    #expect(twice.pressCandidate == 4)
    #expect(twice.consumePress() == 4)
    var held = FingerGesture()
    _ = held.update(Self.fingers(4), at: 0)
    #expect(held.update(Self.fingers(4), at: 0.6) == .hold(fingers: 4))
    #expect(held.consumePress() == nil)
  }

  /// 拦截那一半：认领了的按下吞掉、拖动吞掉、抬起吞掉并交一次轻点；没认领的、别的键照常；被系统停了一下作废
  @Test func captureSwallowsTheWholeClick() {
    var capture = ClickCapture()
    #expect(capture.event(.leftMouseDown) { nil }.swallow == false)
    #expect(capture.event(.leftMouseUp) { (1, 4) }.swallow == false)
    #expect(capture.event(.leftMouseDown) { (7, 4) }.swallow)
    #expect(capture.event(.leftMouseDragged) { nil }.swallow)
    #expect(capture.event(.rightMouseUp) { nil }.swallow == false)
    let up = capture.event(.leftMouseUp) { nil }
    #expect(up.swallow && up.tap?.device == 7 && up.tap?.fingers == 4)
    #expect(capture.held == nil)
    #expect(capture.event(.rightMouseDown) { (2, 5) }.swallow)
    #expect(capture.event(.leftMouseUp) { nil }.swallow == false)
    capture.reset()
    #expect(capture.event(.rightMouseUp) { nil }.swallow == false)
  }

  /// §11：一直开着的那个拦截（钉指针）里没有鼠标键；鼠标键只在接点按的那个里，它平时关着
  @Test func pinTapHasNoMouseButtons() {
    let buttons: [CGEventType] = [
      .leftMouseDown, .leftMouseUp, .leftMouseDragged, .rightMouseDown, .rightMouseUp,
      .rightMouseDragged, .otherMouseDown, .otherMouseUp, .otherMouseDragged,
    ]
    #expect(EdgePointer.pinTypes == [.mouseMoved])
    #expect(EdgePointer.mask(EdgePointer.pinTypes) & EdgePointer.mask(buttons) == 0)
    let clicks = EdgePointer.mask(EdgePointer.clickTypes)
    #expect(clicks & (1 << CGEventType.mouseMoved.rawValue) == 0)
    #expect(clicks & (1 << CGEventType.rightMouseDown.rawValue) != 0)
    #expect(!PointerPinShared().clicksArmed)
  }

  /// 接点按的拦截只在能认领时开着：三到五根没挪过、要接的手指搭着（前台 App 对得上），吞着一次时开到抬起；没有手指、两指、
  /// 不接的手指数、挪过、搭久了算长按、App 不对都关着（不建拦截：没有端口时只记开关）
  @Test func clickTapArmsOnlyWhileClaimable() {
    let shared = PointerPinShared()
    let box = ClickEventBox()
    let tracker = GestureTracker(
      taps: [4, 5], holds: [], corners: [], clicks: [4: [nil], 5: ["com.apple.Safari"]],
      pin: shared, onEvent: box.onEvent)
    shared.replaceClicks(tracker)
    tracker.setFront(.init(pid: 1, bundle: "com.apple.finder"))
    func feed(_ touches: [TouchPoint], _ time: Double) {
      tracker.feed(device: 3, frame: TouchFrame(time: time, touches: touches))
    }
    #expect(!shared.clicksArmed)
    feed(Self.fingers(2), 0)
    #expect(!shared.clicksArmed)
    feed(Self.fingers(3), 0.05)
    #expect(!shared.clicksArmed)
    feed([], 0.1)
    // 四指没挪过：开；挪了：关
    feed(Self.fingers(4), 1)
    #expect(shared.clicksArmed)
    feed(Self.fingers(4, x: 0.2), 1.05)
    #expect(!shared.clicksArmed)
    feed([], 1.1)
    #expect(!shared.clicksArmed)
    // 搭着不按，到长按的时候关上（不能再认领）
    feed(Self.fingers(4), 2)
    #expect(shared.clicksArmed)
    feed(Self.fingers(4), 2.6)
    #expect(!shared.clicksArmed)
    feed([], 2.7)
    // 五指只在 Safari 里接
    feed(Self.fingers(5), 3)
    #expect(!shared.clicksArmed)
    feed([], 3.1)
    tracker.setFront(.init(pid: 2, bundle: "com.apple.Safari"))
    feed(Self.fingers(5), 4)
    #expect(shared.clicksArmed)
    feed([], 4.1)
    #expect(!shared.clicksArmed)
    // 吞着一次：按着拖、手指抬起来了也开着，吞完抬起再看一眼（拦截线程上回调返回以后）才关
    feed(Self.fingers(4), 5)
    let claimed = tracker.claimClick()
    #expect(shared.clicks.withLock { $0.event(.leftMouseDown) { claimed } }.swallow)
    feed(Self.fingers(4, x: 0.2), 5.05)
    #expect(shared.clicksArmed)
    feed([], 5.1)
    #expect(shared.clicksArmed)
    #expect(shared.clicks.withLock { $0.event(.leftMouseUp) { nil } }.swallow)
    tracker.settleClicks()
    #expect(!shared.clicksArmed)
    // 换识别器 / 退订：关上
    feed(Self.fingers(4), 6)
    #expect(shared.clicksArmed)
    shared.replaceClicks(nil)
    #expect(!shared.clicksArmed)
  }

  /// 哪几种手指数接点按：绑了轻点或双击的（长按不算），各带限定的 App；三指拖移开着时三指不接
  @Test func clickFingersFollowTheBindings() {
    let bindings = TrackpadGestureBindings(
      text:
        "3.tap=action:clipboard\n4.hold=action:clipboard\n5.doubleTap=app:com.apple.Safari;system:mute"
    )
    #expect(
      TrackpadGestures.clickFingers(bindings, threeFingerDrag: false) == [
        3: [nil], 5: ["com.apple.Safari"],
      ])
    #expect(
      TrackpadGestures.clickFingers(bindings, threeFingerDrag: true) == [5: ["com.apple.Safari"]])
  }

  /// 识别器认领：按着的手指数要接、前台在限定的 App 里才认领；认领了的那一下抬手不再出轻点，抬起交的那一次才是
  @Test func trackerClaimsOnlyBoundPresses() {
    let box = ClickEventBox()
    let tracker = GestureTracker(
      taps: [4, 5], holds: [], corners: [], clicks: [4: [nil], 5: ["com.apple.Safari"]],
      onEvent: box.onEvent)
    tracker.setFront(.init(pid: 1, bundle: "com.apple.finder"))
    tracker.feed(device: 3, frame: TouchFrame(time: 0, touches: Self.fingers(5)))
    #expect(tracker.claimClick() == nil)
    tracker.feed(device: 3, frame: TouchFrame(time: 0.1, touches: []))
    #expect(box.take() == [.tap(fingers: 5)])
    tracker.setFront(.init(pid: 2, bundle: "com.apple.Safari"))
    tracker.feed(device: 3, frame: TouchFrame(time: 1, touches: Self.fingers(5)))
    let claimed = tracker.claimClick()
    #expect(claimed?.device == 3 && claimed?.fingers == 5)
    tracker.feed(device: 3, frame: TouchFrame(time: 1.1, touches: []))
    #expect(box.take().isEmpty)
    tracker.deliverTap(device: 3, fingers: 5)
    #expect(box.take() == [.tap(fingers: 5)])
    tracker.feed(device: 4, frame: TouchFrame(time: 2, touches: Self.fingers(3)))
    #expect(tracker.claimClick() == nil)
    // 手指不离开连按两下：两下都认领、各交一次轻点（主线程凑成双击）
    tracker.feed(device: 3, frame: TouchFrame(time: 3, touches: Self.fingers(5)))
    #expect(tracker.claimClick()?.fingers == 5)
    tracker.deliverTap(device: 3, fingers: 5)
    tracker.feed(device: 3, frame: TouchFrame(time: 3.2, touches: Self.fingers(5)))
    #expect(tracker.claimClick()?.fingers == 5)
    tracker.deliverTap(device: 3, fingers: 5)
    #expect(box.take() == [.tap(fingers: 5), .tap(fingers: 5)])
    // 认领了以后按着拖：抬起时不交轻点（点按照样吞掉）
    tracker.feed(device: 3, frame: TouchFrame(time: 3.3, touches: Self.fingers(5, x: 0.2)))
    tracker.deliverTap(device: 3, fingers: 5)
    #expect(box.take().isEmpty)
    tracker.feed(device: 3, frame: TouchFrame(time: 3.4, touches: []))
    #expect(box.take().isEmpty)
  }
}

nonisolated private final class ClickEventBox: Sendable {
  let events = Mutex<[FingerGesture.Event]>([])

  var onEvent: @Sendable (UInt, FingerGesture.Event, Double) -> Void {
    { [self] _, event, _ in events.withLock { $0.append(event) } }
  }

  func take() -> [FingerGesture.Event] {
    events.withLock {
      defer { $0 = [] }
      return $0
    }
  }
}
