// 按住说话（转文字插件，2026-12-19，Transcribe/HoldToTalkGesture.swift、HoldToTalk.swift）的纯函数：认键的状态机（分左右、
// 按得太短、按成组合键、录的组合重复按下）、几段识别结果怎么拼、岛上那一行露哪一截、存的键和组合认不出时怎么办。
// 真按键、真麦克风、真粘贴单测验不了（也不合成按键：用户在用电脑），见 HANDTEST「按住说话」。

import AppKit
import Carbon.HIToolbox
import Testing

@testable import KittyTools

struct HoldToTalkTests {
  // 设备相关的左右位（IOLLEvent.h）+ 设备无关的那一位
  private static let rightCommand = NSEvent.ModifierFlags.command.rawValue | 0x10
  private static let leftCommand = NSEvent.ModifierFlags.command.rawValue | 0x08
  private static let bothCommands = NSEvent.ModifierFlags.command.rawValue | 0x18
  private static let rightOption = NSEvent.ModifierFlags.option.rawValue | 0x40
  private static let rightControl = NSEvent.ModifierFlags.control.rawValue | 0x2000
  private static let rightShift = NSEvent.ModifierFlags.shift.rawValue | 0x04

  /// 单独按住右 ⌘：按下开始，按够 0.3 秒松开出字，不够当没按
  @Test func rightCommandAlone() {
    var gesture = HoldToTalkGesture()
    #expect(gesture.flagsChanged(Self.rightCommand, at: 10, key: .rightCommand) == .began(10))
    #expect(gesture.since == 10)
    // 同一个键还按着（重复的修饰键事件）：不算新的一下
    #expect(gesture.flagsChanged(Self.rightCommand, at: 10.1, key: .rightCommand) == nil)
    #expect(gesture.flagsChanged(0, at: 10.5, key: .rightCommand) == .finished)
    #expect(gesture.since == nil)
    #expect(gesture.flagsChanged(Self.rightCommand, at: 20, key: .rightCommand) == .began(20))
    #expect(gesture.flagsChanged(0, at: 20.29, key: .rightCommand) == .cancelled)
    // 正好 0.3 秒算够
    #expect(gesture.flagsChanged(Self.rightCommand, at: 30, key: .rightCommand) == .began(30))
    #expect(gesture.flagsChanged(0, at: 30.3, key: .rightCommand) == .finished)
  }

  /// 分左右：左 ⌘ 不算；两边一起按着是组合键的样子，作废
  @Test func leftSideDoesNotCount() {
    var gesture = HoldToTalkGesture()
    #expect(gesture.flagsChanged(Self.leftCommand, at: 1, key: .rightCommand) == nil)
    #expect(gesture.flagsChanged(0, at: 2, key: .rightCommand) == nil)
    #expect(gesture.flagsChanged(Self.rightCommand, at: 3, key: .rightCommand) == .began(3))
    #expect(gesture.flagsChanged(Self.bothCommands, at: 3.2, key: .rightCommand) == .cancelled)
    // 松开左边、右边还按着：按乱了，全部松开之前不再算
    #expect(gesture.flagsChanged(Self.rightCommand, at: 3.4, key: .rightCommand) == nil)
    #expect(gesture.flagsChanged(0, at: 4, key: .rightCommand) == nil)
    #expect(gesture.flagsChanged(Self.rightCommand, at: 5, key: .rightCommand) == .began(5))
  }

  /// 按着时又按了别的修饰键、🌐：组合键，作废；全部松开才重新算
  @Test func otherModifiersCancel() {
    var gesture = HoldToTalkGesture()
    #expect(gesture.flagsChanged(Self.rightCommand, at: 1, key: .rightCommand) == .began(1))
    let withShift = Self.rightCommand | NSEvent.ModifierFlags.shift.rawValue | 0x02
    #expect(gesture.flagsChanged(withShift, at: 1.5, key: .rightCommand) == .cancelled)
    #expect(gesture.flagsChanged(Self.rightCommand, at: 1.6, key: .rightCommand) == nil)
    #expect(gesture.flagsChanged(0, at: 2, key: .rightCommand) == nil)
    let withFn = Self.rightCommand | NSEvent.ModifierFlags.function.rawValue
    #expect(gesture.flagsChanged(Self.rightCommand, at: 3, key: .rightCommand) == .began(3))
    #expect(gesture.flagsChanged(withFn, at: 3.5, key: .rightCommand) == .cancelled)
    // 大写锁定不算别的修饰键
    #expect(gesture.flagsChanged(0, at: 4, key: .rightCommand) == nil)
    let withCaps = Self.rightCommand | NSEvent.ModifierFlags.capsLock.rawValue
    #expect(gesture.flagsChanged(withCaps, at: 5, key: .rightCommand) == .began(5))
  }

  /// 按着时按了别的键、点了鼠标（调用方告诉它）：作废，松开时不出字
  @Test func interruptionCancels() {
    var gesture = HoldToTalkGesture()
    #expect(gesture.interrupted() == nil)
    #expect(gesture.flagsChanged(Self.rightCommand, at: 1, key: .rightCommand) == .began(1))
    #expect(gesture.interrupted() == .cancelled)
    #expect(gesture.interrupted() == nil)
    #expect(gesture.flagsChanged(0, at: 3, key: .rightCommand) == nil)
    #expect(gesture.flagsChanged(Self.rightCommand, at: 4, key: .rightCommand) == .began(4))
  }

  /// 另外三个键各认各的右边那一位
  @Test func otherRightKeys() {
    for (key, raw) in [
      (HoldToTalkKey.rightOption, Self.rightOption), (.rightControl, Self.rightControl),
      (.rightShift, Self.rightShift),
    ] {
      var gesture = HoldToTalkGesture()
      #expect(gesture.flagsChanged(raw, at: 1, key: key) == .began(1), "\(key)")
      #expect(gesture.flagsChanged(0, at: 2, key: key) == .finished, "\(key)")
      // 别的键的右边不算
      #expect(gesture.flagsChanged(Self.rightCommand, at: 3, key: key) == nil, "\(key)")
    }
    var gesture = HoldToTalkGesture()
    let leftOption = NSEvent.ModifierFlags.option.rawValue | 0x20
    #expect(gesture.flagsChanged(leftOption, at: 1, key: .rightOption) == nil)
  }

  /// 录的组合：按住时系统重复发按下只认第一下；按着时作废了，没松开之前的重复按下不再开始；修饰键的变化不看
  @Test func recordedShortcut() {
    var gesture = HoldToTalkGesture()
    #expect(gesture.flagsChanged(Self.rightCommand, at: 1, key: .shortcut) == nil)
    #expect(gesture.shortcut(pressed: true, at: 2) == .began(2))
    #expect(gesture.shortcut(pressed: true, at: 2.1) == nil)
    #expect(gesture.shortcut(pressed: false, at: 3) == .finished)
    #expect(gesture.shortcut(pressed: true, at: 4) == .began(4))
    #expect(gesture.shortcut(pressed: false, at: 4.1) == .cancelled)
    #expect(gesture.shortcut(pressed: true, at: 5) == .began(5))
    #expect(gesture.interrupted() == .cancelled)
    #expect(gesture.shortcut(pressed: true, at: 5.5) == nil)
    #expect(gesture.shortcut(pressed: false, at: 6) == nil)
    #expect(gesture.shortcut(pressed: true, at: 7) == .began(7))
  }

  /// 几段拼成一段：中日文之间、挨着全角标点直接连，别的（英文之间、中英文之间）隔一个空格；空的段丢掉
  @Test func joinsSegments() {
    #expect(HoldToTalkGesture.join(["今天先看数据", "然后开会。"]) == "今天先看数据然后开会。")
    #expect(HoldToTalkGesture.join(["今天先看数据，", "然后开会。"]) == "今天先看数据，然后开会。")
    #expect(HoldToTalkGesture.join(["Hello there.", " How are you"]) == "Hello there. How are you")
    #expect(HoldToTalkGesture.join(["打开 Xcode", "然后编译"]) == "打开 Xcode 然后编译")
    #expect(HoldToTalkGesture.join(["用", "SwiftUI", "写"]) == "用 SwiftUI 写")
    #expect(HoldToTalkGesture.join(["好的。", "Hello"]) == "好的。Hello")
    #expect(HoldToTalkGesture.join(["", "  ", "好的"]) == "好的")
    #expect(HoldToTalkGesture.join([]) == "")
  }

  /// 岛上那一行：长了只露最后几个字
  @Test func tailForIsland() {
    #expect(HoldToTalkGesture.tail("短的") == "短的")
    let long = String(repeating: "一", count: 30) + "最后几个字"
    let tail = HoldToTalkGesture.tail(long, limit: 5)
    #expect(tail == "…最后几个字")
  }

  /// 存的键认不出（导入的文件写了别的）按右 ⌘；四个修饰键的位、键码对得上
  @Test func storedKey() {
    #expect(HoldToTalkKey.stored(nil) == .rightCommand)
    #expect(HoldToTalkKey.stored("fn") == .rightCommand)
    #expect(HoldToTalkKey.stored(3) == .rightCommand)
    #expect(HoldToTalkKey.stored("rightOption") == .rightOption)
    #expect(HoldToTalkKey.rightCommand.keyCode == 0x36)
    #expect(HoldToTalkKey.shortcut.flag == nil)
    #expect(HoldToTalkKey.rightShift.deviceMasks.right == 0x04)
  }

  /// 录的组合存成 JSON：能当全局热键的才收（没修饰键的、连按两下的、坏的都不认），存了再读回来一样
  @Test func storedShortcut() throws {
    #expect(HoldToTalk.shortcut(from: nil) == nil)
    #expect(HoldToTalk.shortcut(from: "") == nil)
    #expect(HoldToTalk.shortcut(from: "{") == nil)
    let good = HotKey(keyCode: kVK_ANSI_D, modifiers: controlKey | optionKey)
    let text = try #require(String(data: JSONEncoder().encode(good), encoding: .utf8))
    #expect(HoldToTalk.shortcut(from: text) == good)
    for bad in [
      HotKey(keyCode: kVK_ANSI_D, modifiers: 0), HotKey(doubleTap: .command),
      HotKey(keyCode: kVK_ANSI_C, modifiers: cmdKey), HotKey(keyCode: kVK_Tab, modifiers: cmdKey),
    ] {
      let json = try #require(String(data: JSONEncoder().encode(bad), encoding: .utf8))
      #expect(HoldToTalk.shortcut(from: json) == nil, "\(bad)")
    }
    // 存进临时偏好域再读回来
    let name = "kitty-tests-hold-\(UUID().uuidString)"
    let defaults = try #require(UserDefaults(suiteName: name))
    defer { defaults.removePersistentDomain(forName: name) }
    HoldToTalk.setShortcut(good, defaults)
    #expect(HoldToTalk.storedShortcut(defaults) == good)
    // 按的不是录的组合、按住说话没开、插件没添加时别的录制框都不查它（审查 8）
    #expect(HoldToTalk.claimedShortcut(defaults) == nil)
    defaults.set(HoldToTalkKey.shortcut.rawValue, forKey: Prefs.holdToTalkKey)
    #expect(HoldToTalk.claimedShortcut(defaults) == nil)
    defaults.set(true, forKey: Prefs.holdToTalk)
    defaults.set(false, forKey: Feature.transcribe.prefsKey)
    #expect(HoldToTalk.claimedShortcut(defaults) == nil)
    defaults.set(true, forKey: Feature.transcribe.prefsKey)
    #expect(HoldToTalk.claimedShortcut(defaults) == (Transcriber.isAvailable ? good : nil))
    #expect(HoldToTalk.currentKeyLabel(defaults) == good.display)
    HoldToTalk.setShortcut(nil, defaults)
    #expect(HoldToTalk.storedShortcut(defaults) == nil)
  }

  /// 看门狗：带了分左右的设备位看右边那一位（左边按着、右边松了也认得出），没带只看那一类；录的组合看它的修饰键都还按着
  @Test func watchdogReadsHeldFlags() {
    #expect(
      HoldToTalkGesture.stillHeld(Self.rightCommand, key: .rightCommand, shortcutModifiers: nil))
    #expect(
      !HoldToTalkGesture.stillHeld(Self.leftCommand, key: .rightCommand, shortcutModifiers: nil))
    #expect(!HoldToTalkGesture.stillHeld(0, key: .rightCommand, shortcutModifiers: nil))
    // 系统给的状态里没有设备位：只看 ⌘ 那一类
    let plain = NSEvent.ModifierFlags.command.rawValue
    #expect(HoldToTalkGesture.stillHeld(plain, key: .rightCommand, shortcutModifiers: nil))
    let controlOption = UInt32(controlKey | optionKey)
    let held = NSEvent.ModifierFlags([.control, .option]).rawValue
    #expect(HoldToTalkGesture.stillHeld(held, key: .shortcut, shortcutModifiers: controlOption))
    let onlyControl = NSEvent.ModifierFlags.control.rawValue
    #expect(
      !HoldToTalkGesture.stillHeld(onlyControl, key: .shortcut, shortcutModifiers: controlOption))
    // F 键这类没有修饰键的组合认不出，当按着
    #expect(HoldToTalkGesture.stillHeld(0, key: .shortcut, shortcutModifiers: 0))
  }

  /// 本 App 自己发的键（上一段粘贴的 ⌘V）和 OwnKeys 记的时刻差不到 0.05 s：不算按了别的键
  @Test func ownKeysDoNotBreak() {
    #expect(HoldToTalk.isOwnKey(at: 100.01, lastSent: 100))
    #expect(!HoldToTalk.isOwnKey(at: 100.2, lastSent: 100))
    #expect(!HoldToTalk.isOwnKey(at: 100, lastSent: -.infinity))
  }

  // MARK: 一次按住的各条路（假的麦克风和识别、假的按键 / 指针 / 粘贴）

  /// 假的麦克风和识别：记开了几次、关了几次、开识别、放弃
  @MainActor final class FakeMic {
    var opened = 0
    var closed = 0
    var started = 0
    var cancelled = 0
    var words = ["你好"]
    /// 收尾要多久（改错字慢、识别慢）
    var slow = Duration.zero

    func listening() -> HoldToTalk.Listening {
      opened += 1
      return HoldToTalk.Listening(
        close: { self.closed += 1 }, start: { self.started += 1 },
        finish: { [words, slow] in
          try? await Task.sleep(for: slow)
          return words
        },
        cancel: { self.cancelled += 1 }, text: { self.words.joined() })
    }
  }

  /// 粘出去的（字、还是不是松开时那个地方）
  @MainActor final class Pasted {
    var items: [(String, Bool)] = []
  }

  /// 照真的接好（不挂监听）：按键安静、键一直按着、鼠标没动没按、能开麦、目标不变、不改错字
  private func make(_ mic: FakeMic, _ pasted: Pasted) -> HoldToTalk {
    let talk = HoldToTalk()
    talk.open = { _, _ in mic.listening() }
    talk.quiet = { _, _ in true }
    talk.heldFlags = { Self.rightCommand }
    talk.pointer = { (.zero, 0) }
    talk.blocker = { nil }
    talk.target = { .init(app: 1, window: nil) }
    talk.correctsErrors = { false }
    talk.pasteHook = { pasted.items.append(($0, $1)) }
    // 全量跑时主线程排队很久（实测一个等待能拖到几分钟）：按住的时长按墙上的钟算，别让「按得太久」先到
    talk.holdLimit = .greatestFiniteMagnitude
    talk.run(.rightCommand)
    return talk
  }

  private var now: TimeInterval { ProcessInfo.processInfo.systemUptime }

  /// 等到 condition 成立（按墙上的钟最多 120 秒：全量跑时主线程排队很久）
  private func eventually(_ condition: () -> Bool) async {
    let deadline = ContinuousClock.now + .seconds(120)
    while !condition(), ContinuousClock.now < deadline {
      try? await Task.sleep(for: .milliseconds(20))
    }
  }

  /// 按够了、松开了：开麦、满 0.3 秒开识别，松开关麦、粘一次
  @Test func finishedTakePastesOnce() async {
    let (mic, pasted) = (FakeMic(), Pasted())
    let talk = make(mic, pasted)
    talk.flagsChanged(Self.rightCommand, at: now - 1)
    await eventually { mic.started == 1 }
    #expect(mic.opened == 1 && mic.closed == 0)
    talk.flagsChanged(0, at: now)
    await eventually { !pasted.items.isEmpty }
    #expect(pasted.items.count == 1)
    #expect(pasted.items.first?.0 == "你好")
    #expect(pasted.items.first?.1 == true)
    #expect(mic.closed == 1)
  }

  /// 按得太短、开麦之前就按了别的键：麦克风根本不开，什么都不粘
  @Test func earlyEndsNeverOpenMicrophone() async {
    let (mic, pasted) = (FakeMic(), Pasted())
    let talk = make(mic, pasted)
    let pressed = now
    talk.flagsChanged(Self.rightCommand, at: pressed)
    talk.flagsChanged(0, at: pressed + 0.1)
    talk.flagsChanged(Self.rightCommand, at: now)
    talk.brokeIn()
    try? await Task.sleep(for: .milliseconds(400))
    talk.flagsChanged(0, at: now)
    try? await Task.sleep(for: .milliseconds(100))
    #expect(mic.opened == 0)
    #expect(pasted.items.isEmpty)
  }

  /// 开麦之前指针挪远了（⌘ 悬停、⌘ 拖）、按下时鼠标键按着：作废，麦克风不开
  @Test func pointerBreaksBeforeMicrophone() async {
    let (mic, pasted) = (FakeMic(), Pasted())
    let talk = make(mic, pasted)
    var location = NSPoint.zero
    talk.pointer = { (location, 0) }
    talk.flagsChanged(Self.rightCommand, at: now)
    location = NSPoint(x: 100, y: 0)
    try? await Task.sleep(for: .milliseconds(400))
    #expect(mic.opened == 0)
    talk.flagsChanged(0, at: now)
    talk.pointer = { (.zero, 1) }
    talk.flagsChanged(Self.rightCommand, at: now - 1)
    try? await Task.sleep(for: .milliseconds(200))
    talk.flagsChanged(0, at: now)
    try? await Task.sleep(for: .milliseconds(100))
    #expect(mic.opened == 0)
    #expect(pasted.items.isEmpty)
  }

  /// 开着麦之后的各种作废：按了别的键、睡眠锁屏、按得太久、关掉了、松开时不安静 / 鼠标键按着——都关麦、都不粘
  @Test func everyCancelClosesMicrophoneAndPastesNothing() async {
    typealias Ending = (String, (HoldToTalk) -> Void)
    let endings: [Ending] = [
      ("按了别的键", { $0.brokeIn() }),
      ("锁屏", { $0.interrupted() }),
      ("关掉了", { $0.run(nil) }),
    ]
    for (name, end) in endings {
      let (mic, pasted) = (FakeMic(), Pasted())
      let talk = make(mic, pasted)
      talk.flagsChanged(Self.rightCommand, at: now - 1)
      await eventually { mic.started == 1 }
      end(talk)
      #expect(mic.closed == 1, "\(name)")
      #expect(mic.cancelled >= 1, "\(name)")
      talk.flagsChanged(0, at: now)
      try? await Task.sleep(for: .milliseconds(100))
      #expect(pasted.items.isEmpty, "\(name)")
    }
    // 按住超过 maxHold：下一次看门狗就作废
    do {
      let (mic, pasted) = (FakeMic(), Pasted())
      let talk = make(mic, pasted)
      talk.holdLimit = 1
      talk.flagsChanged(Self.rightCommand, at: now - 2)
      await eventually { mic.closed == 1 }
      talk.flagsChanged(0, at: now)
      try? await Task.sleep(for: .milliseconds(100))
      #expect(mic.closed == 1 && pasted.items.isEmpty)
    }
    // 松开时：按过别的键（被全局热键吃掉、监听收不到的）、鼠标键按着
    for (name, change) in [
      ("不安静", { (talk: HoldToTalk) in talk.quiet = { _, _ in false } }),
      ("鼠标键按着", { (talk: HoldToTalk) in talk.pointer = { (.zero, 1) } }),
    ] {
      let (mic, pasted) = (FakeMic(), Pasted())
      let talk = make(mic, pasted)
      talk.flagsChanged(Self.rightCommand, at: now - 1)
      await eventually { mic.started == 1 }
      change(talk)
      talk.flagsChanged(0, at: now)
      try? await Task.sleep(for: .milliseconds(100))
      #expect(mic.closed == 1, "\(name)")
      #expect(pasted.items.isEmpty, "\(name)")
    }
  }

  /// 连说两句，先说的那句出字慢：照样先粘先说的（对标排查 recording-A6）
  @Test func pastesInSpokenOrder() async {
    let (mic, pasted) = (FakeMic(), Pasted())
    let talk = make(mic, pasted)
    (mic.words, mic.slow) = (["一"], .milliseconds(600))
    talk.flagsChanged(Self.rightCommand, at: now - 1)
    await eventually { mic.started == 1 }
    talk.flagsChanged(0, at: now)
    (mic.words, mic.slow) = (["二"], .zero)
    talk.flagsChanged(Self.rightCommand, at: now - 1)
    await eventually { mic.started == 2 }
    talk.flagsChanged(0, at: now)
    await eventually { pasted.items.count == 2 }
    #expect(pasted.items.map(\.0) == ["一", "二"])
  }

  /// 触控板的惯性还在滚：不作废，之后问系统「上次滚轮多久前」时也不看滚轮；真的滚一下照样作废（对标排查 dictation-A5）
  @Test func momentumDoesNotBreak() async throws {
    func scroll(momentum: Int64) throws -> NSEvent {
      let event = try #require(
        CGEvent(
          scrollWheelEvent2Source: nil, units: .pixel, wheelCount: 1, wheel1: 5, wheel2: 0,
          wheel3: 0))
      event.setIntegerValueField(.scrollWheelEventIsContinuous, value: 1)
      event.setIntegerValueField(.scrollWheelEventMomentumPhase, value: momentum)
      return try #require(NSEvent(cgEvent: event))
    }
    let (mic, pasted) = (FakeMic(), Pasted())
    let talk = make(mic, pasted)
    var asked: [Bool] = []
    talk.quiet = { _, coasting in
      asked.append(coasting)
      return true
    }
    talk.flagsChanged(Self.rightCommand, at: now - 1)
    let coasting = try scroll(momentum: 2)
    #expect(!coasting.momentumPhase.isEmpty)
    talk.broke(coasting)
    await eventually { mic.started == 1 }
    #expect(!asked.isEmpty && asked.allSatisfy { $0 })
    talk.broke(try scroll(momentum: 0))
    talk.flagsChanged(0, at: now)
    try? await Task.sleep(for: .milliseconds(100))
    #expect(mic.closed == 1 && pasted.items.isEmpty)
  }

  /// 松开的事件漏了：看门狗看到键已经松了，按松开算、照常出字
  @Test func watchdogReleases() async {
    let (mic, pasted) = (FakeMic(), Pasted())
    let talk = make(mic, pasted)
    talk.flagsChanged(Self.rightCommand, at: now - 1)
    await eventually { mic.started == 1 }
    talk.heldFlags = { 0 }
    await eventually { !pasted.items.isEmpty }
    #expect(pasted.items.count == 1 && mic.closed == 1)
  }

  /// 松开之后换了地方（切了 App、点了别的窗口）：交出去的标成「不是原处」（真的粘法只复制、岛上说回去 ⌘V）
  @Test func changedTargetOnlyCopies() async {
    let (mic, pasted) = (FakeMic(), Pasted())
    let talk = make(mic, pasted)
    var calls = 0
    talk.target = {
      calls += 1
      return .init(app: pid_t(calls), window: nil)
    }
    talk.flagsChanged(Self.rightCommand, at: now - 1)
    await eventually { mic.started == 1 }
    talk.flagsChanged(0, at: now)
    await eventually { !pasted.items.isEmpty }
    #expect(pasted.items.first?.1 == false)
  }

  /// 假的大模型：每隔 step 多吐一截（照审查的复现）。在主线程外吐（nonisolated），全量跑时不跟着主线程排队
  nonisolated private static func chat(_ step: Duration) -> AsyncThrowingStream<String, Error> {
    AsyncThrowingStream { continuation in
      let task = Task {
        var text = ""
        for word in ["[1] 我明天", "下午三点", "去开会。"] {
          do {
            try await Task.sleep(for: step)
          } catch {
            return continuation.finish()
          }
          text += word
          continuation.yield(text)
        }
        continuation.finish()
      }
      continuation.onTermination = { _ in task.cancel() }
    }
  }

  /// 改错字超时：消费流的任务被取消后 for-await 照常结束、交回半截——要粘原文、说没回（审查 4，注入慢的流）；回得及就收改好的
  @Test func correctionTimesOut() async {
    let original = "我明天下午三点去开回。"
    let (slow, slowFailure) = await HoldToTalk.correct(original, timeout: .milliseconds(200)) {
      Self.chat(.seconds(5))
    }
    #expect(slow == original)
    #expect(slowFailure != nil)
    let (fast, fastFailure) = await HoldToTalk.correct(original, timeout: .seconds(120)) {
      Self.chat(.milliseconds(1))
    }
    #expect(fast == "我明天下午三点去开会。")
    #expect(fastFailure == nil)
  }

  /// 跟着识别器出字的观察只弱引用它：作废之后识别器放得掉（审查 1：原来每按一次漏一个）
  @Test func followDoesNotLeakTranscriber() {
    guard #available(macOS 26, *) else { return }
    weak var weakLive: LiveTranscriber?
    do {
      let live = LiveTranscriber(sources: [.microphone], lingers: true)
      weakLive = live
      HoldToTalk.follow(live) {}
      live.cancel()
    }
    #expect(weakLive == nil)
  }
}
