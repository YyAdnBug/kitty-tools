// 按住说话认键的纯函数（转文字插件，2026-12-19 拍板 V2，PLAN §10「按住说话」）：按哪个键、什么时候算开始 / 说完 / 作废，
// 和岛上那行字、几段识别结果怎么拼。配单测 HoldToTalkTests。
// - 默认单独按住右边的 ⌘；能换成右 ⌥ / 右 ⌃ / 右 ⇧，或者录一个组合按住（Carbon 热键的按下 / 松开，HotKeyCenter.holdKey）。
// - 分左右：看修饰键里设备相关的那几位（IOLLEvent.h 的 NX_DEVICE…KEYMASK）；连按两下、App 快捷键的按住不分左右
//   （ModifierTaps、ModifierHold 看设备无关的位），这里要分，所以单写一个，不改它们。
// - 只按着那一个键时开始（began，带按下的时刻）；按着时又按了别的修饰键、左边那个、🌐，或者调用方说按了别的键 / 点了鼠标
//   （interrupted）= 这是一个组合键，作废（cancelled），全部松开之前不再算；按得不到 minHold 就松开 = 当没按（cancelled）。
// - 录的组合：系统按住时可能重复发按下，只认第一下；松开时同样看够不够 minHold。

import AppKit
import Carbon.HIToolbox

nonisolated enum HoldToTalkKey: String, CaseIterable {
  case rightCommand, rightOption, rightControl, rightShift
  /// 录的一个组合（按住）
  case shortcut

  /// 设备无关的那一位（录的组合没有）
  var flag: NSEvent.ModifierFlags? {
    switch self {
    case .rightCommand: .command
    case .rightOption: .option
    case .rightControl: .control
    case .rightShift: .shift
    case .shortcut: nil
    }
  }

  /// 设备相关的右边、左边那一位（IOLLEvent.h：NX_DEVICER…KEYMASK / NX_DEVICEL…KEYMASK）
  var deviceMasks: (right: UInt, left: UInt) {
    switch self {
    case .rightCommand: (0x10, 0x08)
    case .rightOption: (0x40, 0x20)
    case .rightControl: (0x2000, 0x01)
    case .rightShift: (0x04, 0x02)
    case .shortcut: (0, 0)
    }
  }

  /// 修饰键自己的键位（右边那个）
  var keyCode: Int? {
    switch self {
    case .rightCommand: kVK_RightCommand
    case .rightOption: kVK_RightOption
    case .rightControl: kVK_RightControl
    case .rightShift: kVK_RightShift
    case .shortcut: nil
    }
  }

  /// 键帽上的符号（演示画键用；录的组合没有）
  var symbol: String {
    switch self {
    case .rightCommand: "⌘"
    case .rightOption: "⌥"
    case .rightControl: "⌃"
    case .rightShift: "⇧"
    case .shortcut: ""
    }
  }

  /// 选单、演示、岛上写的名字
  var title: String {
    switch self {
    case .rightCommand: String(localized: "右边的 ⌘")
    case .rightOption: String(localized: "右边的 ⌥")
    case .rightControl: String(localized: "右边的 ⌃")
    case .rightShift: String(localized: "右边的 ⇧")
    case .shortcut: String(localized: "录一个快捷键…")
    }
  }

  /// 存的认不出（导入的文件写了别的）时按右 ⌘
  static func stored(_ value: Any?) -> Self {
    (value as? String).flatMap(Self.init(rawValue:)) ?? .rightCommand
  }
}

nonisolated struct HoldToTalkGesture {
  /// 按住不到这么久就松开 = 当没按（拍板 V2）
  static let minHold: TimeInterval = 0.3

  enum Event: Equatable {
    /// 开始按住（时刻同 NSEvent.timestamp，开机以来的秒数）
    case began(TimeInterval)
    /// 按够了、松开了：出字
    case finished
    /// 按得太短、按成了组合键：这一次不算，丢掉
    case cancelled
  }

  /// 正按着的那一次的开始时刻
  private(set) var since: TimeInterval?
  /// 按乱了：全部松开之前什么都不算
  private var spoiled = false

  /// 修饰键变了一次（raw：NSEvent.modifierFlags.rawValue，带设备相关的左右位）。录的组合不看这个
  mutating func flagsChanged(_ raw: UInt, at time: TimeInterval, key: HoldToTalkKey) -> Event? {
    guard let flag = key.flag else { return nil }
    let held = NSEvent.ModifierFlags(rawValue: raw)
      .intersection([.command, .option, .control, .shift, .function])
    if held.isEmpty {
      spoiled = false
      return release(at: time)
    }
    let masks = key.deviceMasks
    guard held == flag, raw & masks.right != 0, raw & masks.left == 0, !spoiled else {
      return spoil()
    }
    guard since == nil else { return nil }
    since = time
    return .began(time)
  }

  /// 按着时按了别的键、点了鼠标：这一次作废，全部松开之前不再算
  mutating func interrupted() -> Event? {
    guard since != nil else { return nil }
    return spoil()
  }

  /// 录的组合按下 / 松开（Carbon 热键）
  mutating func shortcut(pressed: Bool, at time: TimeInterval) -> Event? {
    if pressed {
      guard since == nil, !spoiled else { return nil }
      since = time
      return .began(time)
    }
    spoiled = false
    return release(at: time)
  }

  /// 看门狗（纯函数）：此刻按着的修饰键（raw，HotKeyCenter.heldFlags）里那个键还按没按着。修饰键：带了分左右的设备位就看右边
  /// 那一位，没带只看那一类修饰键；录的组合（shortcutModifiers：它的 Carbon 修饰键位）：它的修饰键都还按着——字母那一下从系统的
  /// 状态里不读（见 heldFlags），只带 F 键、没有修饰键的组合认不出，当按着
  static func stillHeld(_ raw: UInt, key: HoldToTalkKey, shortcutModifiers: UInt32?) -> Bool {
    let flags = NSEvent.ModifierFlags(rawValue: raw)
    if let flag = key.flag {
      guard flags.contains(flag) else { return false }
      let masks = key.deviceMasks
      return raw & (masks.right | masks.left) == 0 || raw & masks.right != 0
    }
    guard let modifiers = shortcutModifiers else { return true }
    let pairs: [(Int, NSEvent.ModifierFlags)] = [
      (cmdKey, .command), (optionKey, .option), (controlKey, .control), (shiftKey, .shift),
    ]
    return pairs.allSatisfy { bit, flag in modifiers & UInt32(bit) == 0 || flags.contains(flag) }
  }

  private mutating func release(at time: TimeInterval) -> Event? {
    guard let since else { return nil }
    self.since = nil
    return time - since >= Self.minHold ? .finished : .cancelled
  }

  private mutating func spoil() -> Event? {
    spoiled = true
    guard since != nil else { return nil }
    since = nil
    return .cancelled
  }
}

nonisolated extension HoldToTalkGesture {
  /// 几段定稿 + 还在变的草稿拼成一段：两边都是中日韩的字、或者挨着全角标点时直接连，别的隔一个空格（中英文之间留空格，
  /// 同界面文案的排版）
  static func join(_ parts: [String]) -> String {
    var out = ""
    for part in parts.map({ $0.trimmingCharacters(in: .whitespacesAndNewlines) })
    where !part.isEmpty {
      if let last = out.last, let first = part.first,
        !(isWide(last) && isWide(first)), !isFullWidthMark(last), !isFullWidthMark(first)
      {
        out += " "
      }
      out += part
    }
    return out
  }

  /// 汉字、假名、谚文和全角标点
  private static func isWide(_ character: Character) -> Bool {
    character.unicodeScalars.contains {
      (0x2E80...0x9FFF).contains($0.value) || (0xAC00...0xD7AF).contains($0.value)
        || (0xF900...0xFAFF).contains($0.value) || (0xFF00...0xFFEF).contains($0.value)
    }
  }

  /// 全角标点（。、「」，！？：；）这类）：挨着它不加空格
  private static func isFullWidthMark(_ character: Character) -> Bool {
    character.unicodeScalars.contains {
      (0x3000...0x303F).contains($0.value) || (0xFF00...0xFF0F).contains($0.value)
        || (0xFF1A...0xFF20).contains($0.value) || (0xFF3B...0xFF40).contains($0.value)
        || (0xFF5B...0xFF65).contains($0.value)
    }
  }

  /// 岛上那一行：说得长了只露最后 limit 个字（刚说的那几个），前面补「…」（详情那一行最宽 280 pt、中间截断，看不到尾巴；
  /// 18 个汉字放得下）
  static func tail(_ text: String, limit: Int = 18) -> String {
    text.count <= limit ? text : "…" + text.suffix(limit)
  }
}
