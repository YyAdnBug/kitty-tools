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
      HotKey(keyCode: kVK_ANSI_C, modifiers: cmdKey),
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
    // 按的不是录的组合时别的录制框不查它
    #expect(HoldToTalk.claimedShortcut(defaults) == nil)
    defaults.set(HoldToTalkKey.shortcut.rawValue, forKey: Prefs.holdToTalkKey)
    #expect(HoldToTalk.claimedShortcut(defaults) == good)
    HoldToTalk.setShortcut(nil, defaults)
    #expect(HoldToTalk.storedShortcut(defaults) == nil)
  }
}
