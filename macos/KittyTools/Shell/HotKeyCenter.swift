// 全局热键（Carbon RegisterEventHotKey，唯一能「按下即消费」的公开 API）。
// 每个动作的组合存在 UserDefaults；清除后为 nil、不注册。默认非独占注册：别的 App 注册了同一组合也会成功，
// 按一次两边都响应，且检测不到这种跨进程冲突（M1 实测，见 mac-overlay-panel 技能）。
// 另外给界面用：动作的分组 / 色块（快捷键页、速查表、引导、菜单栏共用）、注册失败的原因、最近一次触发（引导「按一下试试」）。
// 本 App 自己的菜单开着时热键事件会压在队列里、关了才派发，所以看到热键就先关菜单（watch(_:)）；截图家族先冻结（拍进菜单）
// 再关（freezesScreen、closeOpenMenu）。
// 录屏倒数期间临时注册一个不带修饰键的 Esc（registerEscape，录制 HUD 不当 key、收不到按键；和各动作的热键分开记）。
// 几处同时要它时（倒数中开了录音条、录音条开着进长截图）叠成一摞：后挂的收 Esc，注销只拿掉自己那一个（第七轮体检 E14）。
// 长截图期间临时挂一组键（registerSessionKeys：Esc ↩ 空格 A ⌘C ⌘S ⇧⌘S，长截图面板不当 key——被截的 App 失焦会变样，issue #57）。
// 启动器「命令和别名」里每条命令的快捷键（脚本命令第三轮 D1）也在这里注册：哪些由 commandHotKeys 给（AppDelegate 只给此刻
// 能做事的），按下交给 onCommand；热键 id 从 commandBase 起，每条命令这次运行里一个固定的号（不按排在第几：重新注册后，
// 按旧号排着队的事件不能落到别的命令上），和动作的下标、临时 Esc 不撞；注册失败的原因记在 commandFailures。
// 连按两下修饰键（2026-11-06 拍板 B）不走 Carbon：全局 + 本地监听修饰键变化，交给 ModifierTaps 认，只听不拦；
// 要「辅助功能」授权（没有时那一行写橙字 + 去授权，别的快捷键照常），授权变了跟着重来。
// 按 App 停用（2026-11-10，HotKeyBlock）：名单里的 App 在前台时 reload 不注册它停用的那几个（「全部」时连命令的快捷键、
// 连按两下一起），按键原样到那个 App；看着前台切换（frontChanged），停用的集合变了才重新注册一遍（8 个热键约 0.3 ms）。
// 录屏倒数的临时 Esc 不受名单管。本 App 的浮层不激活自己，开在名单里的 App 上面时前台还是它、快捷键照样停着。
// 安全输入（issue #27）：别的 App 开着它时只带 ⌥ 的出字的键收不到（HotKey.yieldsToSecureInput），注册照样成功、什么都看不出来；
// 系统故意的，公开接口绕不过去（2026-11-20 实测）。主界面打开时看一眼（secureInputBlock），挡着就在底下写一行是哪个 App；
// 菜单栏图标的橙色小锁跟着 checkSecureInput 走（切换前台 App、按下 ⌥ 或 ⌃ 时看，挡着时 3 秒复查到没了为止）；
// 开着它的 App 在后台、被留着没关时按下 ⌥，刘海岛上说一次（onSecureInputHint，2026-12-11）。
// 挡着的那段时间里，每个只带 ⌥ 的出字的键临时多挂一个「加 ⌃」的（⌃⌥C，applyFallbacks；设置 › 快捷键「输密码时加按 ⌃」，
// 默认开，2026-12-04 用户拍板）：⌃⌥ 不出字、系统放行；没挡着时撤掉，平时不占这些组合。终端、iTerm2 开着「安全键盘输入」时不挂
// （它会一直开着，⌃⌥ 加字母就一直被占；按 App 停用让出来的组合也不占回，第七轮体检 E16）。
// 按住说话（转文字插件，2026-12-19）录的组合也在这里注册（holdKey：固定 id，按下、松开各回调一次——只有它订 Carbon 的松开事件）；
// 在动作和命令之后注册，撞了是它注册不上（holdFailure），跟别的快捷键一起停、一起恢复，前台 App 停用了全部快捷键时不挂。
// 重新注册、停用都记一条日志（类别 hotkeys）。

import AppKit
import Carbon.HIToolbox
import IOKit
import OSLog
import Observation
import SwiftUI

struct HotKey: Codable, Hashable {
  /// 虚拟键码（kVK_*，按物理键位）
  var keyCode: UInt32
  /// Carbon 修饰键位：cmdKey / shiftKey / optionKey / controlKey
  var modifiers: UInt32

  /// 录制时从按键事件构造；没有 ⌘ / ⌃ / ⌥ 的组合（F1–F20 除外）不能当全局热键，会吞掉正常输入
  init?(event: NSEvent) {
    let key = HotKey(keyCode: event.keyCode, flags: event.modifierFlags)
    guard key.hasGlobalModifier else { return nil }
    self = key
  }

  /// 连按两下这个修饰键（拍板 B）：键位是修饰键自己的（左边那个）、不带修饰键位。0.7.2 及之前的版本读到它是一个
  /// 「没有修饰键的修饰键」，isUsable 不认，导入、同步都会丢掉；注册了也永远按不出来
  init(doubleTap key: ModifierTaps.Key) {
    self.init(keyCode: key.keyCode, modifiers: 0)
  }

  /// 是连按两下哪个修饰键（不是返回 nil）
  var doubleTap: ModifierTaps.Key? {
    guard modifiers == 0 else { return nil }
    return ModifierTaps.Key.allCases.first { $0.keyCode == Int(keyCode) }
  }

  /// ⌘Tab、⇧⌘Tab：系统切换 App 的键。平时系统先收走、录不进来；窗口切换器换掉它（2026-12-14）、录快捷键时热键都停着，按下去
  /// 会落进录制框——拒掉，要用 ⌘Tab 打开切换器走设置里的那个开关
  var isSystemSwitcherKey: Bool {
    keyCode == UInt32(kVK_Tab)
      && (modifiers == UInt32(cmdKey) || modifiers == UInt32(cmdKey | shiftKey))
  }

  /// 带 ⌘ / ⌃ / ⌥，或者是 F1–F20：能当全局热键的最低要求（录制框、导入设置同一条）
  var hasGlobalModifier: Bool {
    modifiers & UInt32(cmdKey | optionKey | controlKey) != 0
      || Self.functionKeys.keys.contains(Int(keyCode))
  }

  /// 文件里读进来的组合能不能用（导入设置，SettingsArchive）：键码、修饰键位都在范围里，录制框会拒绝的这里也拒绝
  var isUsable: Bool {
    keyCode < 128 && modifiers & ~UInt32(cmdKey | shiftKey | optionKey | controlKey) == 0
      && (doubleTap != nil || (hasGlobalModifier && !isReservedEditKey))
  }

  /// 算不算一次「快捷键」（录屏「只显示快捷键」，InputOverlay）：带 ⌘ / ⌃ / ⌥ 的组合，或者不带它们的 F 键、Esc——这两样
  /// 不出字、是一步操作，观众从画面上看不出按了什么。字母数字符号、空格、⇧ 加它们是打字；↩ ⇥ ⌫ 方向键是打字时的编辑和移动
  /// （结果在画面上看得到，按得又多），都不算
  var isShortcut: Bool {
    modifiers & UInt32(cmdKey | optionKey | controlKey) != 0
      || Self.functionKeys.keys.contains(Int(keyCode)) || Int(keyCode) == kVK_Escape
  }

  /// 按键事件的键位和修饰键原样记下（不管能不能当全局热键）：录屏的按键提示拿它的 display 当键名（InputOverlay），
  /// 和快捷键页、菜单同一套写法，不另写一份映射
  init(keyCode: UInt16, flags: NSEvent.ModifierFlags) {
    let flags = flags.intersection(.deviceIndependentFlagsMask)
    var modifiers = 0
    if flags.contains(.command) { modifiers |= cmdKey }
    if flags.contains(.option) { modifiers |= optionKey }
    if flags.contains(.control) { modifiers |= controlKey }
    if flags.contains(.shift) { modifiers |= shiftKey }
    self.init(keyCode: UInt32(keyCode), modifiers: UInt32(modifiers))
  }

  init(keyCode: Int, modifiers: Int) {
    self.keyCode = UInt32(keyCode)
    self.modifiers = UInt32(modifiers)
  }

  init(keyCode: UInt32, modifiers: UInt32) {
    self.keyCode = keyCode
    self.modifiers = modifiers
  }

  /// 各 App 通用的编辑 / 窗口快捷键（⌘Q ⌘W ⌘A ⌘S ⌘Z ⇧⌘Z ⌘X ⌘C ⌘V ⌘H ⌘M ⌘`）：注册成全局热键后所有 App 里都收不到，
  /// 录制时直接拒绝。系统自己拦截的（⌘⇧4、⌘Space 等）根本录不进来，不用列
  static let reservedEditKeys: Set<HotKey> = Set(
    [
      (kVK_ANSI_Q, cmdKey), (kVK_ANSI_W, cmdKey), (kVK_ANSI_A, cmdKey), (kVK_ANSI_S, cmdKey),
      (kVK_ANSI_Z, cmdKey), (kVK_ANSI_Z, cmdKey | shiftKey), (kVK_ANSI_X, cmdKey),
      (kVK_ANSI_C, cmdKey), (kVK_ANSI_V, cmdKey), (kVK_ANSI_H, cmdKey), (kVK_ANSI_M, cmdKey),
      (kVK_ANSI_Grave, cmdKey),
    ].map { HotKey(keyCode: $0.0, modifiers: $0.1) })

  var isReservedEditKey: Bool { Self.reservedEditKeys.contains(self) }

  /// 只带 ⌥（或 ⌥⇧）的字母数字符号键——会打出字的那些：有进程开着安全输入（别的 App 在输密码）时，系统不把它交给全局热键，
  /// 按键原样打进前台 App（issue #27；macOS 27.0.1 实测，2026-11-16 和 11-20 两次，合成按键和真键盘一样：⌥J、⌥⇧J、⌥1、⌥/
  /// 不响应，独占注册也一样；⌃⌥J、⌘⌥J 照常，**不出字的键照常**——⌥空格、⌥↩、⌥⌫、⌥↓、⌥Home、⌥F19、F18；连按两下不走
  /// Carbon，也照常。安全输入一关马上恢复）。默认键除了 ⌥空格（启动器）、⌥Tab（窗口切换器，2026-12-14）全是这种
  var yieldsToSecureInput: Bool {
    modifiers & UInt32(cmdKey | controlKey) == 0 && modifiers & UInt32(optionKey) != 0
      && Self.specialKeys[Int(keyCode)] == nil && Self.functionKeys[Int(keyCode)] == nil
  }

  /// 输密码时临时改按的组合：只带 ⌥ 的出字的键加上 ⌃（⌥C → ⌃⌥C；⌃⌥ 不出字，安全输入开着时系统照样交出来，
  /// 2026-12-04 实测安全输入开着之后才注册的也收得到）；别的 nil
  var secureInputFallback: HotKey? {
    yieldsToSecureInput ? HotKey(keyCode: keyCode, modifiers: modifiers | UInt32(controlKey)) : nil
  }

  /// 录制框录到这种组合时那一行的提示（不拦）。fallback：开着「输密码时加按 ⌃」，就告诉那时按什么
  func secureInputHint(fallback: Bool) -> String? {
    guard let alternate = secureInputFallback else { return nil }
    return fallback
      ? String(localized: "别的 App 在输密码时这个组合收不到，那时加按 ⌃（\(alternate.display)）照样能用")
      : String(localized: "别的 App 在输密码时这个组合会失效；要随时能用，加上 ⌃ 或 ⌘，或改成连按两下修饰键")
  }

  /// 例如 ⌘⇧V；连按两下是两个同样的修饰键「⌘⌘」（KeyCombo 画成两个键帽）
  var display: String {
    if let doubleTap { return doubleTap.symbol + doubleTap.symbol }
    return Self.symbols(modifiers) + keyName
  }

  /// 修饰键位写成「⌃⌥⇧⌘」（按这个先后；鼠标按键 MouseButton.display 也用）
  nonisolated static func symbols(_ modifiers: UInt32) -> String {
    let symbols = [(controlKey, "⌃"), (optionKey, "⌥"), (shiftKey, "⇧"), (cmdKey, "⌘")]
    return symbols.filter { modifiers & UInt32($0.0) != 0 }.map(\.1).joined()
  }

  /// 菜单里显示用；按当前键盘布局取字符，取不到返回 nil
  var keyEquivalent: KeyEquivalent? {
    if doubleTap != nil { return nil }  // 系统菜单画不出连按
    if Int(keyCode) == kVK_Space { return .space }
    guard keyName.count == 1, let character = keyName.lowercased().first else { return nil }
    return KeyEquivalent(character)
  }

  var eventModifiers: SwiftUI.EventModifiers {
    var result: SwiftUI.EventModifiers = []
    if modifiers & UInt32(cmdKey) != 0 { result.insert(.command) }
    if modifiers & UInt32(shiftKey) != 0 { result.insert(.shift) }
    if modifiers & UInt32(optionKey) != 0 { result.insert(.option) }
    if modifiers & UInt32(controlKey) != 0 { result.insert(.control) }
    return result
  }

  private var keyName: String {
    if let name = Self.specialKeys[Int(keyCode)] ?? Self.functionKeys[Int(keyCode)] { return name }
    return Self.currentLayout().flatMap {
      Self.printedKey(UInt16(keyCode), command: modifiers & UInt32(cmdKey) != 0, in: $0)
    } ?? "#\(keyCode)"
  }

  /// 键帽上写的字（纯函数，对标排查 plugins-A3）：组合里有 ⌘ 的先取按着 ⌘ 的那一层（Dvorak - QWERTY ⌘、越南语数字行这类布局
  /// 按着 ⌘ 是另一个字），那一层没有的再取平时那层；取出来是控制字符的不算。大写会变长的（ß → SS）用原字
  nonisolated static func printedKey(_ keyCode: UInt16, command: Bool, in layout: Data) -> String? {
    let layers = command ? [UInt32(cmdKey), 0] : [0]
    return layers.firstNonNil { layer in
      guard let text = character(for: keyCode, modifiers: layer, in: layout),
        !text.unicodeScalars.contains(where: { $0.properties.generalCategory == .control })
      else { return nil }
      let upper = text.uppercased()
      return upper.count == text.count ? upper : text
    }
  }

  /// 当前键盘布局下这个键打出的字符（中文输入法下用它背后的 ASCII 布局）。modifiers：同时按着的 Carbon 修饰键位
  /// （E9 查 ⌥ + 字母打出什么）；死键给的是它自己那个附加符号，不是字母
  static func character(for keyCode: UInt16, modifiers: UInt32 = 0) -> String? {
    currentLayout().flatMap { character(for: keyCode, modifiers: modifiers, in: $0) }
  }

  /// 当前键盘布局（中文输入法下是它背后的 ASCII 布局）的 uchr 数据
  private static func currentLayout() -> Data? {
    guard let source = TISCopyCurrentASCIICapableKeyboardLayoutInputSource()?.takeRetainedValue(),
      let pointer = TISGetInputSourceProperty(source, kTISPropertyUnicodeKeyLayoutData)
    else { return nil }
    return Unmanaged<CFData>.fromOpaque(pointer).takeUnretainedValue() as Data
  }

  /// 当前键盘布局写着的第一种语言（波兰语 Pro 是 pl；E9 拿它补系统语言）
  private static func currentLayoutLanguage() -> String? {
    guard let source = TISCopyCurrentASCIICapableKeyboardLayoutInputSource()?.takeRetainedValue(),
      let pointer = TISGetInputSourceProperty(source, kTISPropertyInputSourceLanguages)
    else { return nil }
    return (Unmanaged<CFArray>.fromOpaque(pointer).takeUnretainedValue() as? [String])?.first
  }

  /// 给定布局（uchr 数据）下这个键打出的字符（单测按 id 取系统自带的布局来算，不切换系统布局）
  nonisolated static func character(for keyCode: UInt16, modifiers: UInt32 = 0, in data: Data)
    -> String?
  {
    data.withUnsafeBytes { buffer -> String? in
      guard let layout = buffer.baseAddress?.assumingMemoryBound(to: UCKeyboardLayout.self) else {
        return nil
      }
      var deadKeys: UInt32 = 0
      var length = 0
      var characters = [UniChar](repeating: 0, count: 4)
      let status = UCKeyTranslate(
        layout, keyCode, UInt16(kUCKeyActionDisplay), (modifiers >> 8) & 0xFF,
        UInt32(LMGetKbdType()),
        OptionBits(kUCKeyTranslateNoDeadKeysBit), &deadKeys, characters.count, &length, &characters)
      guard status == noErr, length > 0 else { return nil }
      return String(utf16CodeUnits: characters, count: length)
    }
  }

  /// 键名（App 快捷键把菜单里只给了键码的快捷键还原成符号时也查这两张，MenuShortcuts）
  nonisolated static let specialKeys: [Int: String] = [
    kVK_Space: String(localized: "空格", comment: "按键名：空格键（快捷键里显示成 ⌥空格）"), kVK_Return: "↩",
    kVK_Tab: "⇥", kVK_Delete: "⌫", kVK_ForwardDelete: "⌦",
    kVK_Escape: "⎋", kVK_LeftArrow: "←", kVK_RightArrow: "→", kVK_UpArrow: "↑", kVK_DownArrow: "↓",
    kVK_Home: "↖", kVK_End: "↘", kVK_PageUp: "⇞", kVK_PageDown: "⇟",
    // 小键盘的 Enter / Clear 按布局取出来是控制字符（画不出来）
    kVK_ANSI_KeypadEnter: "⌤", kVK_ANSI_KeypadClear: "⌧",
    // 同上：PC 键盘的 Insert（老苹果键盘的 Help）、菜单键（110），日文键盘空格两边的英数、かな（照键帽上印的写，不翻）
    kVK_Help: "Insert", 110: "☰", kVK_JIS_Eisu: "英数", kVK_JIS_Kana: "かな",
  ]

  nonisolated static let functionKeys: [Int: String] = [
    kVK_F1: "F1", kVK_F2: "F2", kVK_F3: "F3", kVK_F4: "F4", kVK_F5: "F5", kVK_F6: "F6",
    kVK_F7: "F7", kVK_F8: "F8", kVK_F9: "F9", kVK_F10: "F10", kVK_F11: "F11", kVK_F12: "F12",
    kVK_F13: "F13", kVK_F14: "F14", kVK_F15: "F15", kVK_F16: "F16", kVK_F17: "F17",
    kVK_F18: "F18", kVK_F19: "F19", kVK_F20: "F20",
  ]
}

extension HotKey {
  /// 主键盘上的 1–9，按顺序：面板里 ⌘1–9（不带 ⌘ 的 1–9）选第几项都按它认（启动器、翻译浮窗、剪贴板、快速记一条、
  /// 选状态，第五轮体检 H4：原来各写一份）
  static let digitKeys = [
    kVK_ANSI_1, kVK_ANSI_2, kVK_ANSI_3, kVK_ANSI_4, kVK_ANSI_5, kVK_ANSI_6, kVK_ANSI_7, kVK_ANSI_8,
    kVK_ANSI_9,
  ]
  /// 小键盘的 1–9（选状态、状态屏的退出密码也认它）
  static let keypadDigitKeys = [
    kVK_ANSI_Keypad1, kVK_ANSI_Keypad2, kVK_ANSI_Keypad3, kVK_ANSI_Keypad4, kVK_ANSI_Keypad5,
    kVK_ANSI_Keypad6, kVK_ANSI_Keypad7, kVK_ANSI_Keypad8, kVK_ANSI_Keypad9,
  ]

  /// 面板里的固定键（⌘ + 字母、标点，和钉图、长截图面板上不带 ⌘ 的单个字母）按「打出来的字」认（第五轮体检 E2）：给回美式键盘上
  /// 打这个字的键位，调用方照旧拿 kVK_ANSI_* 比。德语键盘 Z、Y 互换、法语 A/Q Z/W 互换：⌘Z 认的是印着 Z 的那个键，同系统菜单。
  /// 打出来的不是 ASCII 字母 / 标点（俄文、希腊文这类布局）就退回物理键位（照美式的位置认，同这些布局下按 ⌘ 时系统菜单的做法）。
  /// 主键盘那一排数字、小键盘照旧按键位（法语键盘不按 ⇧ 时那一排打出的是 &é"'(，⌘1–9 认位置）；方向键、回车、Esc、Tab、Delete
  /// 打出来的是控制字符、不在表里，也照旧按键位。字母不分大小写（⇧ 照旧看修饰键）；⌥ ⌃ 不改这里认的字。纯函数，配单测。
  /// 录制框录的键（全局快捷键、截图时能改的键）不走这里：存的是物理键位、显示时按布局翻成字，本来就对得上。
  /// characters 由 NSEvent.shortcutCharacters 给：按着 ⌘ 时取布局 ⌘ 那一层的字（Dvorak – QWERTY ⌘ 这类按 ⌘ 换成美式的布局），
  /// 不按 ⌘ 的单键取 charactersIgnoringModifiers（typedCharacters）。
  /// 「+」也认（北欧在美式 - 的位置、德西意在 ] 的位置，不按 ⇧ 就打出来）：当成 ⌘= 那个键（⌘+ 放大），调用方照旧 (=, ⌘ / ⌘⇧) 都认。
  /// ponytail: 别的要按 ⇧ 才打得出的标点（法语键盘的「.」）照旧按键位；要认再把 ⇧ 也一起换算
  nonisolated static func keyCode(_ keyCode: Int, typing characters: String?) -> Int {
    guard !positionalKeys.contains(keyCode), let typed = characters?.lowercased(),
      typed.count == 1, let character = typed.first, let mapped = usKeys[character]
    else { return keyCode }
    return mapped
  }

  /// 反过来：给定布局（uchr 数据）下打出这个字的键位（command：按 ⌘ 那一层，Dvorak – QWERTY ⌘ 这类按 ⌘ 时换成美式）。
  /// 长截图面板不当 key、按键靠临时快捷键（HotKeyCenter.registerSessionKeys），Carbon 只认键位，而面板里的字母按打出来的字认
  /// （E2：法语键盘的 A 在美式 Q 的位置），所以先查哪个键打出这个字。主键盘数字、方向键这类按位置认的不查；查不到给 nil。
  /// 纯函数，配单测（按 id 取系统自带的布局）
  nonisolated static func keyCode(typing character: Character, command: Bool, in data: Data) -> Int?
  {
    (0..<128).first { code in
      !positionalKeys.contains(code)
        && Self.character(
          for: UInt16(code), modifiers: command ? UInt32(cmdKey) : 0, in: data)?.lowercased()
          == String(character)
    }
  }

  /// 同上，用当前键盘布局（中文输入法下用它背后的 ASCII 布局）；查不到退回美式的位置
  static func keyCode(typing character: Character, command: Bool) -> Int {
    currentLayout().flatMap { keyCode(typing: character, command: command, in: $0) }
      ?? usKeys[character] ?? kVK_ANSI_A
  }

  /// 美式键盘不按 ⇧ 时每个字母、标点在哪个键上（加一个「+」，见上）
  nonisolated private static let usKeys: [Character: Int] = {
    let letters = [
      kVK_ANSI_A, kVK_ANSI_B, kVK_ANSI_C, kVK_ANSI_D, kVK_ANSI_E, kVK_ANSI_F, kVK_ANSI_G,
      kVK_ANSI_H, kVK_ANSI_I, kVK_ANSI_J, kVK_ANSI_K, kVK_ANSI_L, kVK_ANSI_M, kVK_ANSI_N,
      kVK_ANSI_O, kVK_ANSI_P, kVK_ANSI_Q, kVK_ANSI_R, kVK_ANSI_S, kVK_ANSI_T, kVK_ANSI_U,
      kVK_ANSI_V, kVK_ANSI_W, kVK_ANSI_X, kVK_ANSI_Y, kVK_ANSI_Z,
    ]
    var map = Dictionary(uniqueKeysWithValues: zip("abcdefghijklmnopqrstuvwxyz", letters))
    let punctuation: [(Character, Int)] = [
      ("-", kVK_ANSI_Minus), ("=", kVK_ANSI_Equal), ("[", kVK_ANSI_LeftBracket),
      ("]", kVK_ANSI_RightBracket), (";", kVK_ANSI_Semicolon), ("'", kVK_ANSI_Quote),
      ("\\", kVK_ANSI_Backslash), (",", kVK_ANSI_Comma), (".", kVK_ANSI_Period),
      ("/", kVK_ANSI_Slash), ("`", kVK_ANSI_Grave), ("+", kVK_ANSI_Equal),
    ]
    for (character, code) in punctuation { map[character] = code }
    return map
  }()

  /// 认哪一层的字（纯函数，配单测）：按着 ⌘ 时用布局 ⌘ 那一层的（取不到退回不按修饰键的），不按 ⌘ 时用不按修饰键的
  nonisolated static func typedCharacters(command: Bool, commandLayer: String?, plain: String?)
    -> String?
  {
    command ? commandLayer ?? plain : plain
  }

  /// 照旧按键位认的：主键盘那一排数字和整个小键盘
  nonisolated private static let positionalKeys: Set<Int> = [
    kVK_ANSI_0, kVK_ANSI_1, kVK_ANSI_2, kVK_ANSI_3, kVK_ANSI_4, kVK_ANSI_5, kVK_ANSI_6,
    kVK_ANSI_7, kVK_ANSI_8, kVK_ANSI_9, kVK_ANSI_Keypad0, kVK_ANSI_Keypad1, kVK_ANSI_Keypad2,
    kVK_ANSI_Keypad3, kVK_ANSI_Keypad4, kVK_ANSI_Keypad5, kVK_ANSI_Keypad6, kVK_ANSI_Keypad7,
    kVK_ANSI_Keypad8, kVK_ANSI_Keypad9, kVK_ANSI_KeypadDecimal, kVK_ANSI_KeypadMultiply,
    kVK_ANSI_KeypadPlus, kVK_ANSI_KeypadClear, kVK_ANSI_KeypadDivide, kVK_ANSI_KeypadEnter,
    kVK_ANSI_KeypadMinus, kVK_ANSI_KeypadEquals,
  ]
}

extension HotKey {
  /// 只带 ⌥（或 ⌥⇧）的字母键在当前键盘布局下打出、这台 Mac 的语言里又用得到的那个字母（第五轮体检 E9）：设成全局快捷键后，
  /// 这个字在别的 App 里就打不出来了（波兰语 Pro 布局的 ⌥A = ą；用美式布局的法语用户 ⌥C = ç，北欧用户 ⌥A ⌥O = å ø）。
  /// 不是这种组合、打出来的不是非 ASCII 的字母（⌥Space 的不换行空格、⌥D 的 ∂、死键）、同一个布局不按 ⌥ 也打得出它的（土耳其 Q
  /// 的 ç ö 有自己的键）、语言里用不到它的（中文、英文系统 ABC 布局的 ⌥C = ç）都是 nil。语言 = 系统的语言列表（读不到退回
  /// Locale.preferredLanguages）加上当前布局写着的第一种语言（英文系统 + 波兰语 Pro 也算波兰语）。
  /// 新装第一次启动时这样的默认键先不注册（HotKeyAction.seedNewInstall）；录制框录到时提示一句（不拦）。
  /// ponytail: 两样没管——加拿大法语 CSA 布局的 ⌥A = æ（法语用到 æ，会被误扣，自己设回来）；美式布局上 ⌥N 是打 ñ 的死键，
  /// 死键不算字母、⌥N（快速记一条）照旧注册，西班牙语用户要自己改键
  var swallowedLetter: Character? {
    guard modifiers & UInt32(cmdKey | controlKey) == 0, modifiers & UInt32(optionKey) != 0,
      Self.specialKeys[Int(keyCode)] == nil, Self.functionKeys[Int(keyCode)] == nil,
      let layout = Self.currentLayout()
    else { return nil }
    let languages = Self.languages(
      system: InterfaceLanguage.systemLanguages, preferred: Locale.preferredLanguages,
      layout: Self.currentLayoutLanguage())
    return Self.swallowedLetter(
      typed: Self.character(for: UInt16(keyCode), modifiers: modifiers, in: layout),
      plain: Self.plainCharacters(in: layout), languages: languages)
  }

  /// 拿哪些语言判断（纯函数）：系统的语言列表（读不到用 preferred），布局的语言只在系统语言里没有同一种语言时才补——英文系统 +
  /// 波兰语 Pro 补上 pl；瑞士德语布局写的是 de（字母里有 ß），系统是 de-CH（瑞士不用 ß），不补，免得 ⌥S 被当成吞 ß
  nonisolated static func languages(system: [String], preferred: [String], layout: String?)
    -> [String]
  {
    let base = system.isEmpty ? preferred : system
    guard let layout else { return base }
    let code = Locale.Language(identifier: layout).languageCode
    return base.contains { Locale.Language(identifier: $0).languageCode == code }
      ? base : base + [layout]
  }

  /// 这个布局不按修饰键、只按 ⇧ 时各个键打得出的字（小写）
  nonisolated static func plainCharacters(in layout: Data) -> Set<String> {
    var typed = Set<String>()
    for code in 0..<UInt16(128) {
      for modifiers in [0, UInt32(shiftKey)] {
        if let text = character(for: code, modifiers: modifiers, in: layout) {
          typed.insert(text.lowercased())
        }
      }
    }
    return typed
  }

  /// 纯函数：typed 是这个组合打出来的字，plain 是同一个布局不按 ⌥ 打得出的字（小写），languages 是这台 Mac 的语言（每种语言
  /// 用到的字母取系统的 exemplarCharacterSet）
  nonisolated static func swallowedLetter(typed: String?, plain: Set<String>, languages: [String])
    -> Character?
  {
    guard let typed, typed.count == 1, let letter = typed.first, letter.isLetter, !letter.isASCII,
      !plain.contains(typed.lowercased())
    else { return nil }
    let lower = typed.lowercased()
    let used = languages.contains { language in
      let set = NSLocale(localeIdentifier: language).object(forKey: .exemplarCharacterSet)
      guard let set = set as? CharacterSet else { return false }
      return lower.unicodeScalars.allSatisfy(set.contains)
    }
    return used ? letter : nil
  }

  /// 录制框录到会吞字母的组合时那一行的提示（E9，不拦）
  var swallowHint: String? {
    swallowedLetter.map {
      String(
        localized: "在现在的键盘布局下 \(display) 会打出「\(String($0))」，设成全局后别的 App 里就打不出这个字了")
    }
  }
}

nonisolated extension CGEvent {
  /// 按键事件打出来的字（事件拦截的线程上也能读）
  var typedText: String {
    var length = 0
    var units = [UniChar](repeating: 0, count: 8)
    keyboardGetUnicodeString(
      maxStringLength: units.count, actualStringLength: &length, unicodeString: &units)
    return String(utf16CodeUnits: units, count: min(length, units.count))
  }

  /// 同 NSEvent.typedKeyCode，给事件拦截用：Dvorak 上的 ⌘V 按的是美式「.」那个键
  var typedKeyCode: Int {
    HotKey.keyCode(Int(getIntegerValueField(.keyboardEventKeycode)), typing: typedText)
  }
}

extension NSEvent {
  /// 这一下按键在面板里当成哪个键（HotKey.keyCode(_:typing:)，第五轮体检 E2）。只对按键事件用
  var typedKeyCode: Int {
    HotKey.keyCode(Int(keyCode), typing: shortcutCharacters)
  }

  /// 认快捷键用的字：按着 ⌘ 时取布局 ⌘ 那一层打出的字（Dvorak – QWERTY ⌘ 按 ⌘ 时换成美式；法语、德语、瑞典的 ⌘ 层和不按
  /// 修饰键一样），不按 ⌘ 时取 charactersIgnoringModifiers（HotKey.typedCharacters）。只对按键事件用
  var shortcutCharacters: String? {
    let command = modifierFlags.contains(.command)
    return HotKey.typedCharacters(
      command: command,
      commandLayer: command
        ? characters(byApplyingModifiers: modifierFlags.intersection([.command, .shift])) : nil,
      plain: charactersIgnoringModifiers)
  }
}

/// 追加动作只能加在末尾：注册时用 allCases 的下标当热键 id
enum HotKeyAction: String, CaseIterable {
  case clipboard, selectionTranslate, inputTranslate, screenshotTranslate, launcher, screenshot,
    screenshotLastRegion, recognizeText, translateReplace, screenRecord, audioRecord, pinClipboard,
    statusScreen, noteCapture, noteNew, noteAll, launchpad, shotHistory, island, clothesline, home,
    reminderNew, keepAwake, appShortcuts, noteDeck, delayedScreenshot, recordPause,
    noteFromSelection, snippets, transcribe, menuBarTidy, menuBarTidyAll,
    menuBarTidyPanel, menuBarTidyProfile, menuBarTidyPresent, pasteNext, windowSwitcher,
    windowSwitcherApp,
    // 窗口布局（插件，2026-12-19）：十九个动作一起追加在末尾
    layoutLeftHalf, layoutRightHalf, layoutTopHalf, layoutBottomHalf, layoutTopLeft,
    layoutTopRight, layoutBottomLeft, layoutBottomRight, layoutFirstThird, layoutCenterThird,
    layoutLastThird, layoutFirstTwoThirds, layoutLastTwoThirds, layoutMaximize,
    layoutAlmostMaximize, layoutCenter, layoutRestore, layoutPreviousDisplay, layoutNextDisplay,
    // 钉图两项（2026-12-24 用户：一键快捷键取消所有钉图；原来只是菜单项 MenuExtra）
    pinsToggle, pinsClose,
    // 长截图、取色（2026-12-24「自己设快捷键」）：原来只能进了截图再按 S / C
    scrollScreenshot, pickColor,
    // 在访达里弹出右键里的那几项（2026-12-31，FinderMenu/FinderMenuPopup）
    finderPopup

  var title: String { String(localized: titleResource) }

  /// 能本地化的标题（key 是中文原文；启动器搜索拿它的中文原文和拼音匹配，英文界面也搜得到中文）
  var titleResource: LocalizedStringResource {
    switch self {
    case .clipboard: "剪贴板历史"
    // 「片段」这个 key 别处是单数（条目的种类）：和页名同一个显式 key（Snippets）
    case .snippets: SettingsPage.snippets.titleResource
    case .selectionTranslate: "划词翻译"
    case .inputTranslate: "输入翻译"
    case .screenshotTranslate: "截图翻译"
    case .launcher: "启动器"
    // 同一个中文、英文不同（页名「截图」是 Screenshot）：显式 key 分开
    case .screenshot:
      LocalizedStringResource("action.screenshot", defaultValue: "截图", comment: "动作：框选截图")
    case .screenshotLastRegion: "截取上次区域"
    case .delayedScreenshot: "延时截图"
    case .recognizeText: "识字"
    case .translateReplace: "划词翻译并替换"
    case .screenRecord: "录屏"
    case .audioRecord: "录音"
    case .recordPause: "暂停 / 继续录制"
    case .pinClipboard: "钉住剪贴板里的图或文字"
    case .pinsToggle: "隐藏 / 显示全部钉图"
    case .pinsClose: "关闭全部钉图"
    case .scrollScreenshot: "长截图"
    case .pickColor: "取色"
    case .shotHistory: "截图历史"
    case .clothesline: "晾衣绳"
    case .statusScreen: "状态屏"
    case .noteCapture: "快速记一条"
    case .noteNew: "新建便签"
    case .noteAll: "全部便签"
    case .noteDeck: "屏幕边缘的便签"
    // 产品体检 C7：主界面的格子一行放得下（「把选中的字记成便签」放不下，整块面板的格子会跟着高一行）
    case .noteFromSelection: "记下选中的字"
    case .launchpad: "启动台"
    case .windowSwitcher: "切换窗口"
    case .windowSwitcherApp: "切换当前 App 的窗口"
    case .island: "打开刘海岛"
    case .home: "打开主界面"
    case .reminderNew: "新建提醒"
    case .keepAwake: "保持唤醒"
    case .transcribe: "转文字…"
    case .appShortcuts: "显示 App 快捷键"
    case .menuBarTidy: "显示收起的图标"
    case .menuBarTidyAll: "显示全部菜单栏图标"
    case .menuBarTidyPanel: "打开收起的图标"
    case .menuBarTidyProfile: "切换菜单栏配置档"
    case .menuBarTidyPresent: "菜单栏演示模式"
    case .pasteNext: "粘贴下一条"
    case .layoutLeftHalf: "左半屏"
    case .layoutRightHalf: "右半屏"
    case .layoutTopHalf: "上半屏"
    case .layoutBottomHalf: "下半屏"
    case .layoutTopLeft: "左上四分之一"
    case .layoutTopRight: "右上四分之一"
    case .layoutBottomLeft: "左下四分之一"
    case .layoutBottomRight: "右下四分之一"
    case .layoutFirstThird: "左三分之一"
    case .layoutCenterThird: "中间三分之一"
    case .layoutLastThird: "右三分之一"
    case .layoutFirstTwoThirds: "左三分之二"
    case .layoutLastTwoThirds: "右三分之二"
    case .layoutMaximize: "最大化"
    case .layoutAlmostMaximize: "几乎最大化"
    case .layoutCenter: "居中"
    case .layoutRestore: "还原窗口"
    case .layoutPreviousDisplay: "移到上一块屏幕"
    case .layoutNextDisplay: "移到下一块屏幕"
    case .finderPopup: "弹出访达右键菜单"
    }
  }

  /// 快捷键页这一行名字下面的灰字（只有要多说一句的才有）：「粘贴下一条」只在排着粘贴队列时有用，有辅助功能时按 ⌘V 就会自动换
  var rowNote: LocalizedStringResource? {
    switch self {
    case .pasteNext: "剪贴板 ⌘K「排成队列」后按它粘下一条；授权了辅助功能，直接按 ⌘V 就会自动换下一条"
    case .finderPopup: "在访达里按它，鼠标旁边弹出右键里的那几项；iCloud 云盘、网盘的文件夹里也能用"
    default: nil
    }
  }

  /// 菜单栏、启动器里的标题：recording 是这一项正在录（录屏 / 录音录着时叫「停止录屏」/「停止录音」，再按一次快捷键也是停止；
  /// 录音控制条待录时不算在录，仍叫「录音」，点它 / 再按一次是开始）。保持唤醒手动开着一段时也算（再按一次是停止）。
  /// 暂停 / 继续录制（issue #48，只在录着时列）：recording 是那一段暂停着——叫「继续录制」，否则「暂停录制」。
  /// 隐藏 / 显示全部钉图（只在有钉图时列）：recording 是藏着——叫「显示全部钉图」，否则「隐藏全部钉图」
  func title(recording: Bool) -> String { String(localized: titleResource(recording: recording)) }

  func titleResource(recording: Bool) -> LocalizedStringResource {
    if self == .recordPause { return recording ? "继续录制" : "暂停录制" }
    if self == .pinsToggle { return recording ? "显示全部钉图" : "隐藏全部钉图" }
    guard recording else { return titleResource }
    return switch self {
    case .screenRecord: "停止录屏"
    case .audioRecord: "停止录音"
    case .keepAwake: "停止保持唤醒"
    case .menuBarTidy: "收起菜单栏图标"
    default: titleResource
    }
  }

  /// 快捷键页、速查表里这一行的名字：状态屏的键照它实际做的事写（rowTitle(statusEntersFirst:)），别的同 title
  var rowTitle: String {
    rowTitle(
      statusEntersFirst: UserDefaults.standard.bool(forKey: Prefs.statusScreenHotKeyEntersFirst))
  }

  /// 状态屏的键默认是先出一排预览卡片、选一个再进（Z13a）；设置 › 状态屏打开「按快捷键直接进入排在最前面的状态」时
  /// 进的是列表里的第一个（Z10）
  func rowTitle(statusEntersFirst: Bool) -> String {
    guard self == .statusScreen else { return title }
    return statusEntersFirst ? String(localized: "进入排在最前面的状态") : String(localized: "选一个状态进入")
  }

  /// nil = 默认不设键（静默替换这类用得少、又容易误触的）
  var defaultHotKey: HotKey? {
    switch self {
    // C = Clipboard，和 ⌥D / ⌥S / ⌥Space / ⌥A 同一组单 ⌥ 键。
    // 15.0–15.1 上只带 ⌥ 的组合注册不了，快捷键页会提示（下面的 ⌥ 键同样）
    case .clipboard: HotKey(keyCode: kVK_ANSI_C, modifiers: optionKey)
    // Bob 的划词翻译默认键；⌘⇧T 会占浏览器的「重新打开关闭的标签页」
    case .selectionTranslate: HotKey(keyCode: kVK_ANSI_D, modifiers: optionKey)
    // Bob 的输入翻译用 ⌥A（这里给了截图），取 ⌥T（T = Translate），和其它功能一样是单 ⌥ 键（体检 A15，2026-09-28）；
    // 只影响没改过这个键的人（hotKey 没存过才取默认）
    case .inputTranslate: HotKey(keyCode: kVK_ANSI_T, modifiers: optionKey)
    // Bob 的截图翻译默认键；不占各 App 的 ⌘⇧S「另存为」
    case .screenshotTranslate: HotKey(keyCode: kVK_ANSI_S, modifiers: optionKey)
    // Alfred 的默认键
    case .launcher: HotKey(keyCode: kVK_Space, modifiers: optionKey)
    // iShot 的框选截图默认键
    case .screenshot: HotKey(keyCode: kVK_ANSI_A, modifiers: optionKey)
    // iShot 的默认键，可以连按
    case .screenshotLastRegion: HotKey(keyCode: kVK_ANSI_X, modifiers: optionKey)
    // iShot 的默认键（O = OCR）
    case .recognizeText: HotKey(keyCode: kVK_ANSI_O, modifiers: optionKey)
    // 选中文字直接换成译文，不弹窗（Bob 的静默划词翻译也不设默认键）
    case .translateReplace: nil
    // R = Record，和截图框选里将来（第 2 批）按 R 转录屏对上
    case .screenRecord: HotKey(keyCode: kVK_ANSI_R, modifiers: optionKey)
    // 录音不设默认键（录音第 5 批：从菜单栏、启动器进，要快捷键到 设置 › 快捷键 里自己设）
    case .audioRecord: nil
    // 暂停 / 继续录制（issue #48 拍板 Q3）不设默认键：主入口是 HUD 和刘海岛，要快捷键的人自己设
    case .recordPause: nil
    // 同上（第二轮体检 F1）
    case .pinClipboard: nil
    // 钉图两项（2026-12-24）不设默认键：「关闭全部」会关东西，老用户也不该突然多一个这样的键；要的人自己设
    case .pinsToggle, .pinsClose: nil
    // 长截图、取色（2026-12-24）不设默认键：截图里按 S / C 就有，常用的人自己设
    case .scrollScreenshot, .pickColor: nil
    // 弹出访达右键菜单（2026-12-31）不设默认键：右键出得来的地方用不着它，常待在网盘文件夹里的人自己设
    case .finderPopup: nil
    // 截图历史（2026-10-26 拍板 C2）：不占默认键，要的人自己设
    case .shotHistory: nil
    // 晾衣绳（第十族，2026-10-26 拍板 C1）：主入口是鼠标停到菜单栏那一条上，键给要的人自己设
    case .clothesline: nil
    // 状态屏（Z10）不设默认键：不能让人误触。设了键是先出选状态的面板（Z13a；设置里可改成直接进入列表里的第一个状态）
    case .statusScreen: nil
    // N = Note，和别的默认键一样是单 ⌥（便签拍板 F①：只有「快速记一条」有默认键）
    case .noteCapture: HotKey(keyCode: kVK_ANSI_N, modifiers: optionKey)
    // 新建便签、全部便签不设默认键：从菜单栏、启动器进，要快捷键到 设置 › 快捷键 里自己设
    case .noteNew, .noteAll: nil
    // 屏幕边缘那叠（第四轮体检 X16）不设默认键：主入口是鼠标靠过去，键给键盘用户自己设
    case .noteDeck: nil
    // 把选中的字记成便签（产品体检 C7）不设默认键：要的人到 设置 › 快捷键 里自己设
    case .noteFromSelection: nil
    // 片段（2026-12-05）不设默认键：剪贴板开着时 ⌥C 后 ⇧Tab 就到；剪贴板关着、要用面板的人到 设置 › 快捷键 里自己设
    case .snippets: nil
    // 启动台（第八族）不设默认键：触控板捏合是主入口（系统那项开着时设置页会提示关），快捷键到 设置 › 快捷键 里自己设（SPEC R8）
    case .launchpad: nil
    // 窗口切换器（2026-12-14 拍板 B3）：同 AltTab 的默认键，不碰系统的 ⌘Tab；⌥` 只列前台 App 的（同系统 ⌘` 的意思）。
    // ponytail: ⌥` 在美式布局上是打 à è 的死键、在一些 ISO 布局上打一个符号，E9 只认吞字母的、管不到它；有人报再换默认键
    case .windowSwitcher: HotKey(keyCode: kVK_Tab, modifiers: optionKey)
    case .windowSwitcherApp: HotKey(keyCode: kVK_ANSI_Grave, modifiers: optionKey)
    // 新建提醒（2026-11-04，提醒 D5）不设默认键：打开启动器、填好「提醒 」，要快捷键到 设置 › 快捷键 里自己设
    case .reminderNew: nil
    // 保持唤醒（第一个插件，2026-11-12 拍板 B2）不设默认键：按一下开（无限期）、再按一下停
    case .keepAwake: nil
    // 转文字（插件，2026-12-03）不设默认键：主入口是录音卡、视频卡和访达右键
    case .transcribe: nil
    // 刘海岛（2026-10-26）：刘海屏点刘海就能打开，键给没有刘海的屏用，到 设置 › 快捷键 里自己设
    case .island: nil
    // 主界面（2026-10-29）：主入口是点菜单栏图标，键给把图标藏起来的人自己设
    case .home: nil
    // App 快捷键（2026-11-17 拍板 B4）：主入口是按住 ⌘，键给不喜欢长按的人自己设
    case .appShortcuts: nil
    // 延时截图（第五轮体检 N2）不设默认键：要的人到 设置 › 快捷键 里自己设
    case .delayedScreenshot: nil
    // 菜单栏收纳（2026-12-09）：主入口是菜单栏上的小箭头，键给想用键盘的人自己设
    case .menuBarTidy, .menuBarTidyAll, .menuBarTidyPanel, .menuBarTidyProfile,
      .menuBarTidyPresent:
      nil
    // 粘贴下一条（第七轮体检 N9）不设默认键：给了辅助功能时 ⌘V 就会自动换下一条，用不着它；没给辅助功能的人自己设
    case .pasteNext: nil
    // 窗口布局（插件，2026-12-19，拍板 W3）：添加插件就带一整套 ⌃⌥（窗口管理工具通行的那一套），只有几乎最大化不设。
    // ⌃⌥ 不出字，别的 App 输密码时照样收得到；和别的默认键都不撞。「输密码时加按 ⌃」要挂的 ⌃⌥C / ⌃⌥D / ⌃⌥T 和它的
    // 居中 / 左三分之一 / 右三分之二同一个组合：安全输入挡着时替身优先（secureInputFallbacks 的 yielding，按下时 fire 改派），
    // 那段时间这三个摆窗口的键临时归剪贴板、划词翻译、输入翻译。旁白开着时只带 ⌃⌥ 的这些不注册（yieldsToVoiceOver）
    case .layoutLeftHalf: HotKey(keyCode: kVK_LeftArrow, modifiers: controlKey | optionKey)
    case .layoutRightHalf: HotKey(keyCode: kVK_RightArrow, modifiers: controlKey | optionKey)
    case .layoutTopHalf: HotKey(keyCode: kVK_UpArrow, modifiers: controlKey | optionKey)
    case .layoutBottomHalf: HotKey(keyCode: kVK_DownArrow, modifiers: controlKey | optionKey)
    case .layoutTopLeft: HotKey(keyCode: kVK_ANSI_U, modifiers: controlKey | optionKey)
    case .layoutTopRight: HotKey(keyCode: kVK_ANSI_I, modifiers: controlKey | optionKey)
    case .layoutBottomLeft: HotKey(keyCode: kVK_ANSI_J, modifiers: controlKey | optionKey)
    case .layoutBottomRight: HotKey(keyCode: kVK_ANSI_K, modifiers: controlKey | optionKey)
    case .layoutFirstThird: HotKey(keyCode: kVK_ANSI_D, modifiers: controlKey | optionKey)
    case .layoutCenterThird: HotKey(keyCode: kVK_ANSI_F, modifiers: controlKey | optionKey)
    case .layoutLastThird: HotKey(keyCode: kVK_ANSI_G, modifiers: controlKey | optionKey)
    case .layoutFirstTwoThirds: HotKey(keyCode: kVK_ANSI_E, modifiers: controlKey | optionKey)
    case .layoutLastTwoThirds: HotKey(keyCode: kVK_ANSI_T, modifiers: controlKey | optionKey)
    case .layoutMaximize: HotKey(keyCode: kVK_Return, modifiers: controlKey | optionKey)
    case .layoutAlmostMaximize: nil
    case .layoutCenter: HotKey(keyCode: kVK_ANSI_C, modifiers: controlKey | optionKey)
    case .layoutRestore: HotKey(keyCode: kVK_Delete, modifiers: controlKey | optionKey)
    case .layoutPreviousDisplay:
      HotKey(keyCode: kVK_LeftArrow, modifiers: controlKey | optionKey | cmdKey)
    case .layoutNextDisplay:
      HotKey(keyCode: kVK_RightArrow, modifiers: controlKey | optionKey | cmdKey)
    }
  }

  /// 没存过 → 默认组合（新装时替这台 Mac 空着的默认键除外，E9）；存了空数据 → 已清除（nil）。默认键也让给启动器命令设了的键
  /// （没添加的插件不查重，命令可能先录了它的默认键）
  var hotKey: HotKey? {
    get {
      resolve(
        withheld: Self.withheld(), taken: Set(LauncherModel.savedCommandHotKeys().values)
      ) { UserDefaults.standard.data(forKey: $0.prefsKey) }
    }
    nonmutating set { UserDefaults.standard.set(Self.stored(newValue), forKey: prefsKey) }
  }

  /// 偏好里的键（设置的导出 / 导入也读写它，SettingsArchive）
  var prefsKey: String { "hotkey." + rawValue }

  /// 新装第一次启动（第五轮体检 E9；时机、条件同 Feature.seedNewInstall：Prefs.registerDefaults 之前，没看过任何一版、引导也
  /// 没开过）：默认键在这台的键盘布局和语言下会吞掉一个要用的字母的（HotKey.swallowedLetter），记进 Prefs.hotkeysWithheld——
  /// 这台 Mac 上不取这个默认（没存过的当没设、不注册），快捷键页那一行橙字说明（withheldNote），要用自己设一个。
  /// **不写 `hotkey.<动作>`**：那是改过的键，会跟着导出 / 同步去别的 Mac 把对面的默认键清掉，导入、加入同步时又被抹掉。
  /// 自己设的、同步 / 导入来的键照样盖过它（存着的就用存着的）。升级上来的不碰。swallows 单测里换掉
  static func seedNewInstall(
    _ defaults: UserDefaults = .standard, domainName: String? = Bundle.main.bundleIdentifier,
    swallows: (HotKey) -> Bool = { $0.swallowedLetter != nil }
  ) {
    let persisted = domainName.flatMap(defaults.persistentDomain(forName:)) ?? [:]
    guard persisted[Prefs.lastSeenVersion] == nil, persisted[Prefs.onboardingScreen] == nil,
      persisted[Prefs.hotkeysWithheld] == nil
    else { return }
    let withheld = allCases.filter { action in
      persisted[action.prefsKey] == nil && action.defaultHotKey.map(swallows) == true
    }
    if !withheld.isEmpty { defaults.set(withheld.map(\.rawValue), forKey: Prefs.hotkeysWithheld) }
  }

  /// 这台 Mac 上替用户空着的默认键（E9，seedNewInstall 记的）
  static func withheld(in defaults: UserDefaults = .standard) -> Set<HotKeyAction> {
    Set(
      (defaults.stringArray(forKey: Prefs.hotkeysWithheld) ?? []).compactMap(Self.init(rawValue:)))
  }

  /// 快捷键页这一行的橙字（E9）：新装时替这台 Mac 空着、现在也还空着的，说为什么空着；换了布局、现在不吞字母了的给一句通用的
  var withheldNote: String? {
    guard hotKey == nil, Self.withheld().contains(self), let key = defaultHotKey else {
      return nil
    }
    guard let letter = key.swallowedLetter else { return Self.withheldNote }
    return Self.withheldNote(key, letter: letter)
  }

  /// 换了布局、现在不吞字母了的那一句
  static var withheldNote: String {
    String(localized: "新装时按当时的键盘布局没占用这个默认键；要用就在右边设一个")
  }

  static func withheldNote(_ key: HotKey, letter: Character) -> String {
    String(
      localized: "在现在的键盘布局下 \(key.display) 用来打「\(String(letter))」，所以默认没占用；要用就在右边设一个")
  }

  /// 偏好里存的数据：组合的 JSON；清除了 = 空数据
  static func stored(_ hotKey: HotKey?) -> Data {
    hotKey.flatMap { try? JSONEncoder().encode($0) } ?? Data()
  }

  /// 设置 › 快捷键「全部恢复默认」（第五轮体检 U5；issue #67 起全局动作的也算，原来只管截图时的，删掉的全局键点了不回来）：
  /// 全局动作和截图时的键里存着的（改过的、清除了的空数据）删掉、回到「没存过」= 默认，交回原样给「撤销」；空的 = 本来就都是默认的。
  /// 关着的功能、没添加的插件的也删：留着的话它的键可能正是某个默认键，resolve 会把那一行让成空的。删不写默认值（同 ShotKey.set，
  /// 同步那边「改回默认 = 删掉这一条」），E9 替这台 Mac 空着的默认键照旧空着
  static func resetAll(in defaults: UserDefaults = .standard) -> [String: Data] {
    var before: [String: Data] = [:]
    for key in allCases.map(\.prefsKey) + ShotKey.allCases.map(\.prefsKey) {
      guard let data = defaults.data(forKey: key) else { continue }
      before[key] = data
      defaults.removeObject(forKey: key)
    }
    return before
  }

  /// 撤销 resetAll：只放回现在还是「没存过」的，恢复默认之后又录的、同步落下的不盖
  static func restore(_ before: [String: Data], in defaults: UserDefaults = .standard) {
    for (key, data) in before where defaults.data(forKey: key) == nil {
      defaults.set(data, forKey: key)
    }
  }

  /// stored：各动作存的数据（nil = 没存过）。没存过取默认，但默认键已被别的动作自己设走时让给它、这个当没设：
  /// 改了默认键（A15 输入翻译 ⌘⇧I → ⌥T）以后，早先把 ⌥T 手动给了别的动作的人不该被新默认顶掉（抢先注册会让那个动作
  /// 每次启动都注册失败）。只比别的动作存下的值，不递归取默认。withheld：这台 Mac 上替用户空着的默认键（E9），没存过也当没设。
  /// taken：别处（启动器命令）设了的组合，默认键同样让给它（2026-12-19：没添加的插件不查重，命令可能先录了它的默认键）
  func resolve(
    withheld: Set<HotKeyAction> = [], taken: Set<HotKey> = [], stored: (HotKeyAction) -> Data?
  ) -> HotKey? {
    let decode = { (data: Data) in try? JSONDecoder().decode(HotKey.self, from: data) }
    if let data = stored(self) { return decode(data) }
    guard !withheld.contains(self), let fallback = defaultHotKey, !taken.contains(fallback),
      !Self.allCases.contains(where: { $0 != self && stored($0).flatMap(decode) == fallback })
    else { return nil }
    return fallback
  }

  /// 快捷键页、菜单栏、启动器、引导的分组（N13 / N15：同名同序），只列开着的功能（Feature；macOS 15 上没有启动台）。
  /// 每次现算：功能随时能在设置里开关
  static var sections: [Section] {
    visibleSections(enabled: Feature.enabled)
  }

  /// 一节：title 是显示的字，key 是它在目录里的 key（「节标题和唯一那一项同名」按 key 比，不拿显示的字比）
  typealias Section = (title: String, key: String, actions: [HotKeyAction])

  /// 单测喂集合：关着的功能的动作去掉、空了的节去掉；两个功能合一节的（剪贴板与启动器、截图与录制）只剩一个功能时，
  /// 节标题换成它的名字。三个功能合一节的（剪贴板、片段与启动器）关掉一个时剩下两个的名字连起来（「片段与启动器」）
  static func visibleSections(enabled: Set<Feature>) -> [Section] {
    allSections.compactMap { section in
      let actions = section.actions.filter { $0.feature.map(enabled.contains) ?? true }
      guard let first = actions.first else { return nil }
      let owners = features(of: section.actions)
      let left = features(of: actions)
      let title: LocalizedStringResource =
        if owners.count > 1, left.count == 1 {
          first.feature.map(\.page.titleResource) ?? section.title
        } else if owners.count > 2, left.count == 2 {
          "\(left[0].page.title)与\(left[1].page.title)"
        } else {
          section.title
        }
      return (String(localized: title), title.key, actions)
    }
  }

  /// 这几个动作归的功能：按出现的先后、不重复
  private static func features(of actions: [HotKeyAction]) -> [Feature] {
    var seen = Set<Feature>()
    return actions.compactMap(\.feature).filter { seen.insert($0).inserted }
  }

  /// 归哪个功能（Feature）：就是它所在的那一节——截图翻译归翻译（截图关了它照样能用）、钉住剪贴板里的图归截图。
  /// nil = 不属于哪个功能、一直在（打开刘海岛：岛是全 App 的轻提示，关不掉；打开主界面：全部功能的入口）
  var feature: Feature? {
    switch self {
    case .clipboard, .pasteNext: .clipboard
    case .snippets: .snippets
    case .launcher: .launcher
    case .selectionTranslate, .inputTranslate, .translateReplace, .screenshotTranslate: .translate
    case .screenshot, .screenshotLastRegion, .delayedScreenshot, .recognizeText, .pinClipboard,
      .shotHistory, .clothesline, .pinsToggle, .pinsClose, .scrollScreenshot, .pickColor:
      .screenshot
    case .screenRecord, .audioRecord, .recordPause: .record
    case .noteCapture, .noteNew, .noteAll, .noteDeck, .noteFromSelection: .notes
    case .launchpad: .launchpad
    case .windowSwitcher, .windowSwitcherApp: .dockPreview
    case .statusScreen: .statusScreen
    case .reminderNew: .reminders
    case .keepAwake: .keepAwake
    case .transcribe: .transcribe
    case .appShortcuts: .appShortcuts
    case .menuBarTidy, .menuBarTidyAll, .menuBarTidyPanel, .menuBarTidyProfile, .menuBarTidyPresent:
      .menuBarTidy
    // 「打开刘海岛」2026-11-13 起归刘海岛插件（原来 nil、一直在）；岛上的提示不归它
    case .island: .island
    case .home: nil
    case .finderPopup: .finderMenu
    case .layoutLeftHalf, .layoutRightHalf, .layoutTopHalf, .layoutBottomHalf, .layoutTopLeft,
      .layoutTopRight, .layoutBottomLeft, .layoutBottomRight, .layoutFirstThird, .layoutCenterThird,
      .layoutLastThird, .layoutFirstTwoThirds, .layoutLastTwoThirds, .layoutMaximize,
      .layoutAlmostMaximize, .layoutCenter, .layoutRestore, .layoutPreviousDisplay,
      .layoutNextDisplay:
      .windowLayout
    }
  }

  /// 这一族的主快捷键（快捷键页里这个功能排在最前的那一项：剪贴板、启动器、划词翻译、截图、录屏…）：功能页「快捷键 ›」
  /// 那一行行尾的键帽（产品体检 B5）。纯函数配单测
  static func primary(of feature: Feature) -> HotKeyAction? {
    allSections.lazy.flatMap(\.actions).first { $0.feature == feature }
  }

  /// 按下先冻结屏幕的（截图家族、录屏框选）：本 App 的菜单开着时不先收菜单，冻结帧要拍到它（HotKeyCenter.watch）
  var freezesScreen: Bool {
    [
      .screenshot, .screenshotLastRegion, .screenshotTranslate, .recognizeText, .screenRecord,
      .scrollScreenshot,
    ].contains(self)
  }

  /// 这台系统上有没有这一项（启动台只在 macOS 26 起有）：没有的不注册、不参与查重
  var isAvailable: Bool { feature?.isAvailable ?? true }

  /// 现在用得上：系统有、功能也开着。关着的功能不注册热键（交还给系统和别的 App）、不出现在任何入口；
  /// 查重仍然算它（HotKeyRecorder：重新打开时不和别的动作抢同一个组合）
  var isActive: Bool { feature?.isOn ?? true }

  /// 旁白（VoiceOver）开着时让给它、不注册（2026-12-19 审查）：旁白的默认修饰键就是 ⌃⌥，VO + 方向键是主导航，VO-U / I / J / K /
  /// F / G / E / T / C / D 都有用——窗口布局里修饰键恰好是 ⌃⌥ 的那些键会把它们吃掉。带 ⌘ / ⇧ 的（换屏）照常；别的动作是用户
  /// 自己设的，不管
  func yieldsToVoiceOver(_ key: HotKey) -> Bool {
    feature == .windowLayout && key.modifiers == UInt32(controlKey | optionKey)
  }

  /// 录制框查重算不算它：这台系统上有，而且不是「插件没添加、自己也没存过键」——没添加的插件带的默认键看不见也清不掉，
  /// 不该挡住别处录同一个组合（2026-12-19 审查，起因是窗口布局的十八个 ⌃⌥）；添加插件时 resolve 会把默认键让给别处存下的键。
  /// 关着的功能、存过键的照旧算（它重新打开时两个动作别抢同一个组合）
  func checkedForDuplicates(_ defaults: UserDefaults = .standard) -> Bool {
    checkedForDuplicates(added: feature?.isOn ?? true, stored: defaults.data(forKey: prefsKey))
  }

  /// 同上（纯的，单测）：added = 所属的功能 / 插件开着，stored = 偏好里存的键（nil = 没存过）
  func checkedForDuplicates(added: Bool, stored: Data?) -> Bool {
    guard isAvailable else { return false }
    guard let feature, feature.isPlugin, !added else { return true }
    return stored != nil
  }

  /// 这一项所在那一节（没去掉关着的功能之前）打头的功能：那一节算功能的还是插件的、快捷键页归哪一类都看它，不看这会儿
  /// 剩下的第一项——片段 2026-12-21 起是插件，它那一项在「剪贴板与启动器」节里，剪贴板关着时那一节打头的成了片段
  var sectionLead: Feature? {
    Self.allSections.first { $0.actions.contains(self) }?.actions.first?.feature
  }

  private static let allSections: [(title: LocalizedStringResource, actions: [HotKeyAction])] = [
    // 片段（2026-12-05 从剪贴板里分出来的功能）跟剪贴板挨着；三个都开着时节名照旧（片段是剪贴板里的东西）
    // 粘贴下一条（第七轮体检 N9）紧跟剪贴板：菜单栏、启动器里只在排着粘贴队列时列（ActionState.lists）
    ("剪贴板与启动器", [.clipboard, .pasteNext, .snippets, .launcher]),
    ("翻译", [.selectionTranslate, .inputTranslate, .translateReplace, .screenshotTranslate]),
    // 隐藏 / 关闭全部钉图排在最后：菜单栏、启动器、主界面里只在有钉图时列（ActionState.lists）
    (
      "截图与录制",
      [
        .screenshot, .screenshotLastRegion, .delayedScreenshot, .scrollScreenshot, .recognizeText,
        .pickColor, .screenRecord, .audioRecord, .recordPause, .pinClipboard, .shotHistory,
        .clothesline, .pinsToggle, .pinsClose,
      ]
    ),
    // 便签（PLAN §10「便签」F②）：菜单栏、启动器、快捷键页、速查表各一节，三项同名同序
    ("便签", [.noteCapture, .noteNew, .noteAll, .noteDeck, .noteFromSelection]),
    // 提醒（2026-11-04）：菜单栏里这一节同状态屏，只有一项「提醒」带子菜单（AppDelegate.addReminderMenu）。
    // 便签、提醒、状态屏挨着（功能管理拍板 M3，和设置侧栏同序）
    ("提醒", [.reminderNew]),
    // 菜单栏里这一节不画节标题，只有一项「状态屏」带子菜单（每个状态一行，AppDelegate.buildStatusMenu）
    ("状态屏", [.statusScreen]),
    // 启动台（第八族，2026-10-18）：和便签分开一节，菜单栏、启动器、快捷键页、速查表里的名字和设置页同名；
    // 2026-11-04 起排在状态屏后面（和程序坞预览一组）
    ("启动台", [.launchpad]),
    // 窗口切换器（2026-12-14）归程序坞预览：节名同设置页
    ("程序坞预览", [.windowSwitcher, .windowSwitcherApp]),
    // 访达右键（2026-12-31）：同设置侧栏，排在程序坞预览后面
    ("访达右键", [.finderPopup]),
    // 插件排在功能后面（同设置侧栏）。保持唤醒：菜单栏里同提醒，只有一项带子菜单（AppDelegate.addKeepAwakeMenu）
    ("保持唤醒", [.keepAwake]),
    // App 快捷键（插件，2026-11-17）：排在启动台后面、刘海岛前面（同设置侧栏）
    ("App 快捷键", [.appShortcuts]),
    // 转文字（插件，2026-12-03）：排在刘海岛前面（同设置侧栏）
    ("转文字", [.transcribe]),
    // 菜单栏收纳（插件，2026-12-09）：排在刘海岛前面（同设置侧栏）
    (
      "菜单栏收纳",
      [.menuBarTidy, .menuBarTidyAll, .menuBarTidyPanel, .menuBarTidyProfile, .menuBarTidyPresent]
    ),
    // 窗口布局（插件，2026-12-19）：排在刘海岛前面（同设置侧栏）；半屏、四分之一、三分之一、整屏、换屏各挨着
    ("窗口布局", windowLayoutActions),
    // 刘海岛（2026-10-26）：2026-11-13 起归刘海岛插件，没添加时不列
    ("刘海岛", [.island]),
    // 主界面（2026-10-29）：不属于哪个功能、一直在；菜单栏菜单里不列（菜单就是图标的另一半），主界面里也不列它自己
    ("主界面", [.home]),
  ]

  /// 窗口布局的十九个动作（快捷键页、菜单栏子菜单、速查表、演示同序）
  static let windowLayoutActions: [HotKeyAction] = [
    .layoutLeftHalf, .layoutRightHalf, .layoutTopHalf, .layoutBottomHalf, .layoutTopLeft,
    .layoutTopRight, .layoutBottomLeft, .layoutBottomRight, .layoutFirstThird, .layoutCenterThird,
    .layoutLastThird, .layoutFirstTwoThirds, .layoutLastTwoThirds, .layoutMaximize,
    .layoutAlmostMaximize, .layoutCenter, .layoutRestore, .layoutPreviousDisplay,
    .layoutNextDisplay,
  ]

  /// 刘海岛那一张上的快捷动作（2026-10-26）：截图家族在前（同截图工具栏的顺序），再录制、快速记一条
  static let islandShortcuts: [HotKeyAction] = [
    .screenshot, .recognizeText, .screenshotTranslate, .screenRecord, .audioRecord, .noteCapture,
  ]

  /// 设置 › 刘海岛排的先后（Prefs.islandActionOrder，一行一个 rawValue）：不认识的、重复的丢掉，没排过的（以后新加的）
  /// 照 islandShortcuts 的先后补在最后。偏好是从导入、同步来的，不信它
  static func islandOrder(_ stored: String) -> [HotKeyAction] {
    var list: [HotKeyAction] = []
    for id in stored.split(separator: "\n") {
      if let action = HotKeyAction(rawValue: String(id)), islandShortcuts.contains(action),
        !list.contains(action)
      {
        list.append(action)
      }
    }
    return list + islandShortcuts.filter { !list.contains($0) }
  }

  /// 那一张上关掉的快捷动作（Prefs.islandActionsOff，一行一个 rawValue）
  static func islandOff(_ stored: String) -> Set<HotKeyAction> {
    Set(stored.split(separator: "\n").compactMap { HotKeyAction(rawValue: String($0)) })
      .intersection(islandShortcuts)
  }

  /// 种类色块里的符号：自画的功能图标（2026-10-30 拍板，mac 和 Windows 共用一套，见 SymbolImage）。
  /// 色块、菜单栏菜单、主界面、刘海岛、速查表都用它；截图工具栏、⌘K 里的同名按钮照旧是 SF Symbols（拍板 D2）
  var symbol: String {
    switch self {
    case .clipboard: "kitty.clipboard"
    case .launcher: "kitty.launcher"
    case .selectionTranslate: "kitty.translate.selection"
    case .inputTranslate: "kitty.translate.input"
    case .translateReplace: "kitty.translate.replace"
    // 截图家族三个共用取景框四角：截图、识字、截图翻译
    case .screenshotTranslate: "kitty.translate.screenshot"
    case .screenshot: "kitty.screenshot"
    case .screenshotLastRegion: "kitty.screenshot.last"
    // 自画的那套里没有计时器：用 SF 的（同屏幕边缘的便签）
    case .delayedScreenshot: "timer"
    case .recognizeText: "kitty.screenshot.text"
    case .screenRecord: "kitty.record"
    case .audioRecord: "kitty.record.audio"
    // 自画的那套里没有暂停：用 SF 的
    case .recordPause: "pause.circle"
    // 同速查表的「钉图」组；「隐藏 / 关闭全部钉图」是 SF 的 pin
    case .pinClipboard: "kitty.pin"
    case .pinsToggle: "pin"
    case .pinsClose: "pin.slash"
    // 同截图工具栏的长截图钮；取色是系统通用的吸管
    case .scrollScreenshot: "rectangle.expand.vertical"
    case .pickColor: "eyedropper"
    case .shotHistory: "kitty.screenshot.history"
    case .clothesline: "kitty.clothesline"
    case .statusScreen: "kitty.status.screen"
    case .noteCapture: "kitty.notes.capture"
    case .noteNew: "kitty.notes.new"
    // 便签家族的符号（设置页头、速查表那一组也是它）
    case .noteAll: "kitty.notes"
    // 屏幕边缘那一列（X16）：SF 的侧栏
    case .noteDeck: "sidebar.right"
    // 自画的那套里没有「带字的便签 +」：用 SF 的
    case .noteFromSelection: "note.text.badge.plus"
    case .snippets: SettingsPage.snippets.symbol
    case .launchpad: "kitty.launchpad"
    // 程序坞预览的符号（设置页头同一个）；只看当前 App 的用 SF 的一叠窗口
    case .windowSwitcher: SettingsPage.dockPreview.symbol
    case .windowSwitcherApp: "macwindow.on.rectangle"
    case .island: "kitty.island"
    // 从菜单栏垂下来的那一块
    case .home: "kitty.home"
    case .reminderNew: SettingsPage.reminders.symbol
    case .keepAwake: SettingsPage.keepAwake.symbol
    case .transcribe: TranscribeCenter.symbol
    case .appShortcuts: SettingsPage.appShortcuts.symbol
    case .menuBarTidy: SettingsPage.menuBarTidy.symbol
    // 往下展开的那一块：连始终隐藏的一起露出来
    case .menuBarTidyAll: "menubar.arrow.down.rectangle"
    // 菜单栏下面掉下来的那一块
    case .menuBarTidyPanel: "rectangle.grid.3x2"
    case .menuBarTidyProfile: "square.stack.3d.up"
    case .menuBarTidyPresent: MenuBarTidy.presentSymbol
    // 自画的那套里没有队列：用 SF 的（同 ⌘K「排成队列」）
    case .pasteNext: PasteQueue.symbol
    // 窗口布局：SF 的窗格符号（macOS 12 起都有）；三分之二没有现成的，借半边实心的
    case .layoutLeftHalf: "rectangle.lefthalf.inset.filled"
    case .layoutRightHalf: "rectangle.righthalf.inset.filled"
    case .layoutTopHalf: "rectangle.tophalf.inset.filled"
    case .layoutBottomHalf: "rectangle.bottomhalf.inset.filled"
    case .layoutTopLeft: "rectangle.inset.topleft.filled"
    case .layoutTopRight: "rectangle.inset.topright.filled"
    case .layoutBottomLeft: "rectangle.inset.bottomleft.filled"
    case .layoutBottomRight: "rectangle.inset.bottomright.filled"
    case .layoutFirstThird: "rectangle.leftthird.inset.filled"
    case .layoutCenterThird: "rectangle.split.3x1.fill"
    case .layoutLastThird: "rectangle.rightthird.inset.filled"
    case .layoutFirstTwoThirds: "rectangle.lefthalf.filled"
    case .layoutLastTwoThirds: "rectangle.righthalf.filled"
    case .layoutMaximize: "rectangle.inset.filled"
    case .layoutAlmostMaximize: "arrow.up.left.and.arrow.down.right.rectangle"
    case .layoutCenter: "rectangle.center.inset.filled"
    case .layoutRestore: "arrow.uturn.backward"
    case .layoutPreviousDisplay: "rectangle.lefthalf.inset.filled.arrow.left"
    case .layoutNextDisplay: "rectangle.righthalf.inset.filled.arrow.right"
    case .finderPopup: SettingsPage.finderMenu.symbol
    }
  }

  /// 功能家族色（截图翻译算翻译，和菜单栏一致）
  var color: Color {
    switch self {
    case .clipboard, .snippets, .pasteNext: Style.Family.clipboard
    case .launcher: Style.Family.command
    case .selectionTranslate, .inputTranslate, .translateReplace, .screenshotTranslate:
      Style.Family.translate
    case .screenshot, .screenshotLastRegion, .delayedScreenshot, .recognizeText, .screenRecord,
      .audioRecord, .recordPause, .pinClipboard, .shotHistory, .clothesline, .pinsToggle,
      .pinsClose, .scrollScreenshot, .pickColor:
      Style.Family.screenshot
    case .statusScreen: Style.Family.statusScreen
    case .noteCapture, .noteNew, .noteAll, .noteDeck, .noteFromSelection: Style.Family.notes
    case .launchpad: Style.Family.launchpad
    case .windowSwitcher, .windowSwitcherApp: Style.Family.dockPreview
    case .reminderNew: Style.Family.reminders
    case .keepAwake: Style.Family.keepAwake
    case .transcribe: Style.Family.screenshot
    case .appShortcuts: Style.Family.keyboard
    case .menuBarTidy, .menuBarTidyAll, .menuBarTidyPanel, .menuBarTidyProfile,
      .menuBarTidyPresent:
      Style.Family.menuBarTidy
    case .island, .home: Style.Family.general
    case .finderPopup: Style.Family.finderMenu
    case .layoutLeftHalf, .layoutRightHalf, .layoutTopHalf, .layoutBottomHalf, .layoutTopLeft,
      .layoutTopRight, .layoutBottomLeft, .layoutBottomRight, .layoutFirstThird, .layoutCenterThird,
      .layoutLastThird, .layoutFirstTwoThirds, .layoutLastTwoThirds, .layoutMaximize,
      .layoutAlmostMaximize, .layoutCenter, .layoutRestore, .layoutPreviousDisplay,
      .layoutNextDisplay:
      Style.Family.windowLayout
    }
  }
}

/// 几方停着热键（纯的，单测）：截图框选、状态屏、录快捷键各 suspend 一次，可能叠在一起（不遮屏的状态屏开着时延时截图倒数完
/// 开始框选：框选停之前热键已经被状态屏停了，它的 wasActive 是 false）。最后一方结束时才定要不要重新注册：停着的几方里有一方
/// 停之前注册着，或者停着时别处要过重新注册（pending），就要（第七轮体检 E13 评审：原来先结束的那一方把「停着」清掉，后结束的
/// 状态屏被挡住、热键再也不恢复）
struct HotKeyHolds: Equatable {
  private(set) var count = 0
  private var wanted = false
  /// 停着时别处要过重新注册（导入、同步、功能开关、命令变了、辅助功能授权变了）
  var pending = false

  mutating func suspend() { count += 1 }

  /// 一方结束：还有别的一方停着是 nil；最后一方结束时交回要不要重新注册，并清零
  mutating func resume(wasActive: Bool) -> Bool? {
    count = max(count - 1, 0)
    wanted = wanted || wasActive
    guard count == 0 else { return nil }
    defer { self = HotKeyHolds() }
    return wanted || pending
  }
}

extension UserDefaults {
  /// 「输密码时加按 ⌃」给 KVO 用：属性名就是偏好的键（KVO 按名字认），进程外的 defaults write 也会通知（取自 PR #90）
  @objc nonisolated dynamic var hotkeysSecureInputFallback: Bool {
    bool(forKey: Prefs.hotkeysSecureInputFallback)
  }
}

@Observable final class HotKeyCenter {
  /// 当前生效的组合（菜单显示用）
  private(set) var bindings: [HotKeyAction: HotKey] = [:]
  /// 注册失败的动作及 OSStatus（-9868：15.0/15.1 上只带 ⌥ 的组合；-9878：本进程重复）。
  /// 只由 reload / suspend 写；不是 private(set) 只为截图自检直接摆出失败态（自检不能真注册热键，会吞用户的按键）
  var failures: [HotKeyAction: OSStatus] = [:]
  /// 最近一次触发的动作和累计触发次数（引导「按一下试试」看次数变化打勾：同一个键再按一次也要算）
  private(set) var lastFired: HotKeyAction?
  private(set) var fireCount = 0
  /// 一次全局快捷键的两个时刻（开机以来的秒数，同 ProcessInfo.systemUptime）：按下（Carbon 事件自己带的时刻；连按两下是
  /// 第二下松开）和回调到本 App。翻译浮窗慢了记日志用（issue #81）
  struct Press {
    var pressed: TimeInterval
    var fired: TimeInterval
  }
  /// 最近一次触发动作的那一下
  private(set) var lastPress: Press?
  /// 正在录制的那一个（设置 › 快捷键：全局动作或截图时的键）：同一时刻只录一个，点了别的录制框，前一个就停下
  var recording: KeyTarget?
  /// 按偏好重新注册过几次：同步、导入改了快捷键后都会 reload，开着的录制框据此重读自己的组合（第四轮体检 E19）
  private(set) var generation = 0
  @ObservationIgnored private var handlers: [HotKeyAction: () -> Void] = [:]
  @ObservationIgnored private var refs: [EventHotKeyRef] = []
  @ObservationIgnored private var handlerRef: EventHandlerRef?
  /// 菜单跟踪通知的接收者（selector 形式，见 MenuTracking）
  @ObservationIgnored private var menuTracking: MenuTracking?
  @ObservationIgnored private var menuWatch: CFRunLoopTimer?
  /// 本 App 正在跟踪的菜单（根菜单；didBeginTracking 到 didEndTracking 之间）：冻结帧留不留自家菜单看它，
  /// 冻结完由 closeOpenMenu 收
  @ObservationIgnored private(set) weak var openMenu: NSMenu?
  /// 临时注册的 Esc（不带修饰键）：摞里有人就挂着，最上面那个收；suspend / reload 不碰它
  @ObservationIgnored private var escapeRef: EventHotKeyRef?
  @ObservationIgnored private var escapes = EscapeStack()
  /// 长截图期间临时挂的键（registerSessionKeys）和它们的注册；suspend / reload 不碰它们。其中的 Esc 不单独注册，
  /// 放进临时 Esc 那一摞（sessionEscape 是它的标识）
  @ObservationIgnored private var sessionKeys: [SessionKey] = []
  @ObservationIgnored private var sessionRefs: [EventHotKeyRef] = []
  @ObservationIgnored private var sessionEscape: Int?
  private static let signature: OSType = 0x4B54_5459  // 'KTTY'
  /// 临时 Esc 的热键 id：不和动作的下标（allCases）撞
  private static let escapeID: UInt32 = 0xE5C
  /// 窗口切换器换掉系统 ⌘Tab 时多挂的那个 ⌘Tab：在动作的下标之上、「加 ⌃」那组之下
  private static let commandTabID: UInt32 = 0x7FF
  /// F4 打开启动台时挂的放大镜键 / 启动台键（launchpadKey）：同上
  private static let launchpadKeyID: UInt32 = 0x7FD
  /// 按住说话录的组合（holdKey）：同上
  private static let holdID: UInt32 = 0x7FE
  /// 长截图临时挂的那组键的热键 id 从这里起（第几个加上它）：在动作的下标之上、临时 Esc 之下
  private static let sessionBase: UInt32 = 0xD00
  /// 命令的快捷键的热键 id 从这里起（第几条加上它）
  private static let commandBase: UInt32 = 0x1000
  /// 输密码时临时挂的「加 ⌃」的热键 id：动作的从这里起（加下标，在动作的下标之上、长截图那组之下）；命令的是它自己的号
  /// 加上 fallbackCommandOffset。ponytail: 命令的号假定不到 0x40000（这次运行里加过的命令条数），真有那么多再分段
  private static let fallbackBase: UInt32 = 0x800
  private static let fallbackCommandOffset: UInt32 = 0x40000
  /// 要注册的命令的快捷键（编号、组合；按编号排好）和按下时做什么
  @ObservationIgnored var commandHotKeys: () -> [(id: String, hotKey: HotKey)] = { [] }
  @ObservationIgnored var onCommand: (String) -> Void = { _ in }
  /// 这次要注册的（注册没注册上都算）、注册上的组合，没注册上的和原因（-9878：和本 App 别的快捷键重复）
  @ObservationIgnored private var commandAttempts: [(id: String, hotKey: HotKey)] = []
  private(set) var commandBindings: [String: HotKey] = [:]
  private(set) var commandFailures: [String: OSStatus] = [:]
  /// 每条命令的热键 id（这次运行里不变、不复用）和反查
  @ObservationIgnored private var commandNumbers: [String: UInt32] = [:]
  @ObservationIgnored private var commandsByNumber: [UInt32: String] = [:]
  /// 这条命令在这台 Mac 上有没有（录制框查重只算有的：同步来的、删掉的脚本留下的组合没有那一行，改不掉，不该挡别人）
  @ObservationIgnored var knowsCommand: (String) -> Bool = { _ in true }

  /// 有生效的热键（动作的或命令的，或者只是因为前台 App 在停用名单里才没注册）：截图框选、状态屏停热键前看它，结束时才重新注册
  /// 鼠标按键没停着也算（停着 = 嵌在录快捷键这类别的停用里，由那一方恢复；issue #92 评审）
  var isActive: Bool {
    !bindings.isEmpty || !commandBindings.isEmpty || blockedSomething
      || mouseButtons?.isPaused == false || commandTab != nil || launchpadKey != nil
      || holdKey != nil
  }
  /// 鼠标按键（issue #92，AppDelegate 接上）：热键停着时它的拦截整条放行，reload 时恢复
  @ObservationIgnored weak var mouseButtons: MouseButtons?
  /// 连按两下要辅助功能授权、还没有（failures 里的值，不是 Carbon 的错误码）
  static let needsAccessibility: OSStatus = 1
  /// 连按两下：哪个修饰键归哪个动作，和认连按的状态机、两个监听（全局：别的 App 在前台；本地：本 App 的面板拿着键盘）
  @ObservationIgnored private var tapActions: [ModifierTaps.Key: HotKeyAction] = [:]
  @ObservationIgnored private var taps = ModifierTaps()
  @ObservationIgnored private var tapMonitors: [Any] = []
  /// 设了连按时盯着辅助功能授权的变化（系统改授权列表时发的分布式通知）：给了就装上监听，收回了就写橙字
  @ObservationIgnored private var trustObserver: DistributedObserver?
  @ObservationIgnored private var trustedWhenLoaded = false
  /// 热键停着（录快捷键、截图框选、状态屏）：授权变了也先不重新注册，等停的那一方自己 reload
  @ObservationIgnored private var suspended = false
  /// 几方停着热键、最后一方结束时要不要重新注册（HotKeyHolds：截图框选、状态屏、录快捷键可能叠在一起）
  @ObservationIgnored private var holds = HotKeyHolds()
  /// 按 App 停用：上次 reload 时对前台 App 生效的规则（nil = 没停），和因为它没注册的（isActive 也算它们：
  /// 截图框选、状态屏结束时据此决定要不要 reload，不然在名单 App 里开的截图结束后热键就永远停着了）
  @ObservationIgnored private var appliedBlock: HotKeyBlock.Rule?
  @ObservationIgnored private var blockedSomething = false
  @ObservationIgnored private var frontObserver: NSObjectProtocol?
  /// 菜单栏图标的橙色小锁（AppDelegate 接）：挡着快捷键的安全输入出现、换了持有者、没了时调（checkSecureInput）
  @ObservationIgnored var onSecureInputChange: (SecureInputBlock?) -> Void = { _ in }
  /// 刘海岛上说一次（AppDelegate 接）：被留着没关的安全输入挡着时按下了 ⌥（checkSecureInput 的 optionPressed）；这一段说过没有
  @ObservationIgnored var onSecureInputHint: (SecureInputBlock) -> Void = { _ in }
  @ObservationIgnored private var secureHinted = false
  /// 上次交给 onSecureInputChange 的；排着的那次复查；按下 ⌥ 时看一眼的全局监听
  @ObservationIgnored private var secureBlock: SecureInputBlock?
  @ObservationIgnored private var secureCheck: Task<Void, Never>?
  /// 挡着时临时挂的「加 ⌃」（applyFallbacks）：注册和要挂的那组组合
  @ObservationIgnored private var fallbackRefs: [EventHotKeyRef] = []
  @ObservationIgnored private var fallbackKeys: [HotKey] = []
  /// 真挂上了的（热键 id 和组合，按先后）：fire 只认它们，提示只列它们（取自 PR #90）
  @ObservationIgnored private var fallbackLive: [(id: UInt32, hotKey: HotKey)] = []
  /// 看着「输密码时加按 ⌃」：从哪儿改的（设置页、导入、同步、defaults write）都马上挂上 / 撤掉（取自 PR #90）
  @ObservationIgnored private var fallbackObservation: NSKeyValueObservation?
  /// 看着旁白开没开（窗口布局只带 ⌃⌥ 的键让给它）；这次让出去没注册的那几个（快捷键页那一行下面写为什么）
  @ObservationIgnored private var voiceOverObservation: NSKeyValueObservation?
  private(set) var voiceOverYields: Set<HotKeyAction> = []
  @ObservationIgnored private var optionMonitor: Any?
  /// 前台 App 的 bundle id：开始看时取一次，之后跟着激活通知改（通知里带的那个，不在通知里再读 frontmostApplication）
  @ObservationIgnored private var frontID: String?

  /// 窗口切换器换掉了系统的 ⌘Tab（2026-12-14，AppDelegate.applyCommandTab；系统的 ⌘Tab、⇧⌘Tab 已经关了）：多挂一个 ⌘Tab，
  /// 按下时调它。nil = 不挂。跟别的快捷键一起停、一起恢复（reload 里挂）；换了就按偏好重新注册（停着时等停的那一方结束）
  @ObservationIgnored var commandTab: (() -> Void)? {
    didSet { if (oldValue == nil) != (commandTab == nil) { reloadUnlessSuspended() } }
  }

  /// F4 打开启动台（设置 › 启动台，AppDelegate.applyLaunchpadKey；系统登记在这个键上的动作已经关了）：挂上 Apple 键盘 F4 发的那两个
  /// 键，按下时调它。同 commandTab：nil = 不挂，跟别的快捷键一起停、一起恢复
  @ObservationIgnored var launchpadKey: (() -> Void)? {
    didSet { if (oldValue == nil) != (launchpadKey == nil) { reloadUnlessSuspended() } }
  }
  /// 这两个键（媒体键的位置，HotKey 不认 128 以上的键码，所以录制框录不进来）：177 = 放大镜，131 = 老键盘的启动台图标
  static let launchpadKeyCodes: [UInt32] = [177, 131]
  /// 上一次 F4 是什么时候按的：带 fn 标志和不带的各注册了一份，同一下两份都来时只认一次
  @ObservationIgnored private var launchpadKeyPressed: TimeInterval?

  /// 按住说话录的那个组合（HoldToTalk.apply 给；nil = 不挂）：按下、松开各调一次，带事件的时刻（开机以来的秒数）。
  /// 系统按住时可能重复发按下，调用方只认第一下。换了组合就重新注册（停着时等停的那一方结束）
  struct HoldKey {
    let hotKey: HotKey
    let pressed: (TimeInterval) -> Void
    let released: (TimeInterval) -> Void
  }
  @ObservationIgnored var holdKey: HoldKey? {
    didSet { if oldValue?.hotKey != holdKey?.hotKey { reloadUnlessSuspended() } }
  }
  /// 按住说话的组合没注册上的原因（-9878：和本 App 别的快捷键重复；设置 › 转文字那一行下面写）
  private(set) var holdFailure: OSStatus?

  /// 按住说话的组合没注册上时那一行下面的字
  var holdFailureMessage: String? {
    holdFailure.map { Self.failureMessage($0, hotKey: holdKey?.hotKey) }
  }

  func setHandler(for action: HotKeyAction, _ handler: @escaping () -> Void) {
    handlers[action] = handler
  }

  /// 按偏好重新注册全部热键
  func reload() {
    unregisterAll()
    suspended = false
    holds = HotKeyHolds()
    mouseButtons?.setPaused(false)
    generation += 1
    installHandlerIfNeeded()
    let trusted = Permissions.isAccessibilityTrusted
    trustedWhenLoaded = trusted
    watchFront()
    let block = HotKeyBlock.rule(for: frontID, in: HotKeyBlock.stored)
    appliedBlock = block
    let voiceOver = NSWorkspace.shared.isVoiceOverEnabled
    for (index, action) in HotKeyAction.allCases.enumerated() {
      guard action.isActive, let hotKey = action.hotKey else { continue }
      if block?.blocks(action) == true {
        blockedSomething = true
        continue
      }
      if voiceOver, action.yieldsToVoiceOver(hotKey) {
        voiceOverYields.insert(action)
        continue
      }
      if let key = hotKey.doubleTap {
        if trusted {
          tapActions[key] = action
          bindings[action] = hotKey
        } else {
          failures[action] = Self.needsAccessibility
        }
        continue
      }
      var ref: EventHotKeyRef?
      let status = RegisterEventHotKey(
        hotKey.keyCode, hotKey.modifiers,
        EventHotKeyID(signature: Self.signature, id: UInt32(index)), GetApplicationEventTarget(), 0,
        &ref)
      if status == noErr, let ref {
        refs.append(ref)
        bindings[action] = hotKey
      } else {
        failures[action] = status
      }
    }
    if commandTab != nil, HotKeyAction.windowSwitcher.isActive {
      var ref: EventHotKeyRef?
      let status = RegisterEventHotKey(
        UInt32(kVK_Tab), UInt32(cmdKey),
        EventHotKeyID(signature: Self.signature, id: Self.commandTabID),
        GetApplicationEventTarget(), 0, &ref)
      if status == noErr, let ref {
        refs.append(ref)
      } else {
        Log.hotkeys.error("换掉系统 ⌘Tab 后挂的 ⌘Tab 没注册上：\(status)")
      }
    }
    if launchpadKey != nil {
      // 系统把这两个键记成带 fn 的；27.3 上带和不带能同时注册上、两者不是一回事，没有真按过分不出认哪个，都挂上
      for code in Self.launchpadKeyCodes {
        for modifiers in [0, UInt32(kEventKeyModifierFnMask)] {
          var ref: EventHotKeyRef?
          let status = RegisterEventHotKey(
            code, modifiers, EventHotKeyID(signature: Self.signature, id: Self.launchpadKeyID),
            GetApplicationEventTarget(), 0, &ref)
          if status == noErr, let ref {
            refs.append(ref)
          } else {
            Log.hotkeys.error("F4 打开启动台：键 \(code)（修饰 \(modifiers)）没注册上：\(status)")
          }
        }
      }
    }
    registerCommands(blocked: block?.blocksCommands == true)
    registerHoldKey(blocked: block?.blocksCommands == true)
    watchTaps()
    watchOption()
    if fallbackObservation == nil {
      fallbackObservation = UserDefaults.standard.observe(\.hotkeysSecureInputFallback) {
        @Sendable [weak self] _, _ in
        Task { @MainActor in self?.checkSecureInput() }
      }
    }
    // 旁白开关（yieldsToVoiceOver）：只有窗口布局添加着时才要重新注册
    if voiceOverObservation == nil {
      voiceOverObservation = NSWorkspace.shared.observe(\.isVoiceOverEnabled) {
        @Sendable [weak self] _, _ in
        Task { @MainActor in
          if Feature.windowLayout.isOn { self?.reloadUnlessSuspended() }
        }
      }
    }
    checkSecureInput()
    watchTrust(HotKeyAction.allCases.contains { $0.isActive && $0.hotKey?.doubleTap != nil })
    // 只记个数和错误码（命令的编号可能是用户的脚本名，不记）
    let actions = failures.map { "\($0.key.rawValue) \($0.value)" }
    let commands = commandFailures.values.map { "command \($0)" }
    let failed = (actions + commands).sorted().joined(separator: ", ")
    Log.hotkeys.info(
      "重新注册：\(self.bindings.count) 个动作、\(self.commandBindings.count) 条命令，按 App 停用 \(self.blockedSomething)，没注册上 [\(failed)]"
    )
  }

  /// 此刻挡着快捷键的安全输入（主界面底下那一行、菜单栏图标的小锁、菜单最上面那行、按下 ⌥ 时岛上那一次）。
  /// holder / bundleID：认得出是哪个 App 时显示，认不出时为 nil；likely：名字是推断的（开着它的不在前台），写「多半是」。
  struct SecureInputBlock: Equatable {
    var holder: String?
    var bundleID: String? = nil
    var likely = false
    /// 这时临时挂着的「加 ⌃」的组合（显示用，按快捷键页的先后；没开「输密码时加按 ⌃」时空）
    var fallbacks: [String] = []
    /// 开着它的进程（「帮我关掉」用，SecureInputRelease）
    var pid: pid_t? = nil

    /// 此刻的安全输入状态（不管挡没挡着快捷键；片段展开的设置页也用）；没开 nil
    static func current() -> SecureInputBlock? {
      guard IsSecureEventInputEnabled() else { return nil }
      let session = CGSessionCopyCurrentDictionary() as? [String: Any]
      let found = reportedHolder(session: session, consoleUsers: readConsoleUsers())
      let app = found.flatMap { NSRunningApplication(processIdentifier: $0.pid) }
      return SecureInputBlock(
        holder: app?.localizedName, bundleID: app?.bundleIdentifier, likely: found?.likely == true,
        pid: app?.processIdentifier)
    }

    /// 是哪个 App 开着（纯函数，单测）：会话字典和 IORegistry 根上 `IOConsoleUsers` 里当前控制台用户那一条各记一份
    /// `kCGSSessionSecureInputPID`（只在开着时才有，2026-11-16 实测）。2026-12-11 本机探针（27.0.1，会话共享笔记
    /// `secure-input-2026-12-11.md`）：**会话字典那份就是此刻的前台 App**——开着安全输入的进程退到后台后，切到哪个 App
    /// 就记成哪个（0.10.6 只读它：浏览器在密码框里直接提交、留着安全输入没关，切到微信就说「「微信」开着」）；IORegistry
    /// 那份一直记着开的那个。所以两份一样 = 开着它的就在前台（多半在它的密码框里），照写；对不上 = 开着它的在后台、被留着
    /// 没关，用 IORegistry 那份、写「多半是」（likely：它也会记错——后台 App 打开安全输入时记成当时在前台的 App，
    /// rdar://48953777；PR #82 那次是对的）。没有 IORegistry 那份、不在控制台、别的用户的都不认。
    /// ponytail: 后台进程打开时两份都记成前台 App，照样写错名字（不带「多半是」），公开接口没有更准的来源
    static func reportedHolder(
      session: [String: Any]?, consoleUsers: [[String: Any]]
    ) -> (pid: pid_t, likely: Bool)? {
      let pidKey = "kCGSSessionSecureInputPID"
      guard let session,
        (session[kCGSessionOnConsoleKey] as? NSNumber)?.boolValue == true,
        let userID = (session[kCGSessionUserIDKey] as? NSNumber)?.uint32Value
      else { return nil }
      let consoleUser = consoleUsers.first {
        ($0[kCGSessionOnConsoleKey] as? NSNumber)?.boolValue == true
          && ($0[kCGSessionUserIDKey] as? NSNumber)?.uint32Value == userID
      }
      guard let pid = (consoleUser?[pidKey] as? NSNumber)?.int32Value, pid > 0 else { return nil }
      return (pid, (session[pidKey] as? NSNumber)?.int32Value != pid)
    }

    private static func readConsoleUsers() -> [[String: Any]] {
      let root = IORegistryGetRootEntry(kIOMainPortDefault)
      guard root != IO_OBJECT_NULL else { return [] }
      defer { IOObjectRelease(root) }
      let value = IORegistryEntryCreateCFProperty(
        root, "IOConsoleUsers" as CFString, kCFAllocatorDefault, 0)
      return value?.takeRetainedValue() as? [[String: Any]] ?? []
    }

    /// 「「Google Chrome」开着安全输入，⌥ 快捷键暂时不响应」；挂着「加 ⌃」的时候说「这时加按 ⌃」
    var summary: String {
      if !fallbacks.isEmpty {
        return holder.map {
          likely
            ? String(localized: "多半是「\($0)」开着安全输入，⌥ 快捷键这时加按 ⌃")
            : String(localized: "「\($0)」开着安全输入，⌥ 快捷键这时加按 ⌃")
        } ?? String(localized: "有 App 开着安全输入，⌥ 快捷键这时加按 ⌃")
      }
      return holder.map {
        likely
          ? String(localized: "多半是「\($0)」开着安全输入，⌥ 快捷键暂时不响应")
          : String(localized: "「\($0)」开着安全输入，⌥ 快捷键暂时不响应")
      } ?? String(localized: "有 App 开着安全输入，⌥ 快捷键暂时不响应")
    }

    /// 挡着时多久再看一次：开着它的在前台（多半在它的密码框里，离开就该撤小锁和「加 ⌃」）3 秒；在后台被留着没关的 15 秒——
    /// 一挂就是几十分钟，不必 3 秒问一遍，切回它、按 ⌥ 时当场会看（取自 PR #90）
    var recheckInterval: Duration { likely ? .seconds(15) : .seconds(3) }

    /// 「⌃⌥C ⌃⌥A ⌃⌥D ⌃⌥T …」（最多列 4 个）；没挂 nil。菜单栏图标的悬停说明、菜单最上面那行把它接在 summary 后面
    /// （summary 已经说了「这时加按 ⌃」，再接 instead 就说两遍）
    var keys: String? {
      guard !fallbacks.isEmpty else { return nil }
      return fallbacks.prefix(4).joined(separator: " ") + (fallbacks.count > 4 ? " …" : "")
    }

    /// 「这时加按 ⌃：⌃⌥C ⌃⌥A ⌃⌥D ⌃⌥T …」（悬停说明里用）；没挂 nil
    var instead: String? { keys.map { String(localized: "这时加按 ⌃：\($0)") } }

    /// 怎么让它关掉，按开着它的 App 给（一句，不带句号）
    var advice: String {
      switch Holder(bundleID: bundleID) {
      case .terminal: String(localized: "在「终端」菜单里关掉「安全键盘输入」")
      case .iTerm: String(localized: "在「iTerm2」菜单里关掉「Secure Keyboard Entry」")
      // 在密码框里直接提交（光标还在框里）后浏览器一直开着；它在前台时在网页上点一下当场放掉，光切回去不放（2026-12-11
      // 实测：⌘Tab 切回待 2.5 秒没放，点一下 0.1 秒放；程序切过去、给它发 ⇧ 都放不掉，合成点击会点到链接，不替用户做）
      case .browser:
        holder.map { String(localized: "切回「\($0)」，在网页空白处点一下；还不行就退出它再打开") }
          ?? String(localized: "切回浏览器，在网页空白处点一下；还不行就退出浏览器再打开")
      case .onePassword: String(localized: "锁定 1Password 再解锁，或者更新到新版")
      case .loginWindow: String(localized: "多半是锁屏或登录时留下的：锁定屏幕再解锁，还不行就注销重新登录")
      case .other:
        holder.map { String(localized: "切回「\($0)」点一下别的输入框，或者退出它") }
          ?? String(localized: "离开正在输密码的输入框，或者退出开着它的 App")
      }
    }

    /// 主界面那一行、菜单栏图标的悬停说明：为什么、怎么关、哪些不受影响
    var explanation: String {
      String(
        localized:
          "输入密码时系统会打开安全输入，这时只带 ⌥ 的字母、数字、符号键收不到，按键会打进那个输入框。\(advice)。带 ⌘ 或 ⌃ 的快捷键、⌥空格、F 键和连按两下修饰键不受影响。"
      ) + (instead.map { "\n" + $0 } ?? "")
    }

    /// 挂不挂「加 ⌃」：终端、iTerm2 的「安全键盘输入」开了就一直开着，挂上的 ⌃⌥ 加字母会一直占着、别的 App 收不到（第七轮体检
    /// E16），这时不挂，照旧显示小锁和关法
    var takesFallbacks: Bool {
      switch Holder(bundleID: bundleID) {
      case .terminal, .iTerm: false
      case .browser, .onePassword, .loginWindow, .other: true
      }
    }

    /// 常见的几种持有者（有自己的关法）：终端和 iTerm2 的「安全键盘输入」会一直开着；Chromium 系浏览器离开密码框后有时不关
    /// （issue #27 报告人那次就是 Chrome）；1Password 旧版本有同样的问题；loginwindow 是锁屏、登录输密码时留下的
    enum Holder: Equatable {
      case terminal, iTerm, browser, onePassword, loginWindow, other

      init(bundleID: String?) {
        let id = bundleID?.lowercased() ?? ""
        let browsers = [
          "com.google.chrome", "com.microsoft.edgemac", "com.brave.browser", "company.thebrowser.",
          "com.vivaldi.vivaldi", "com.operasoftware.opera", "org.chromium.chromium",
          "com.apple.safari", "org.mozilla.firefox",
        ]
        self =
          switch id {
          case "com.apple.terminal": .terminal
          case "com.googlecode.iterm2": .iTerm
          case "com.apple.loginwindow": .loginWindow
          case _ where id.hasPrefix("com.1password.") || id.hasPrefix("com.agilebits.onepassword"):
            .onePassword
          case _ where browsers.contains(where: id.hasPrefix): .browser
          default: .other
          }
      }
    }
  }

  /// 有进程开着安全输入、生效的快捷键里又有只带 ⌥ 的出字的键（这时它们按了没反应）才有
  func secureInputBlock() -> SecureInputBlock? {
    guard
      bindings.values.contains(where: \.yieldsToSecureInput)
        || commandBindings.values.contains(where: \.yieldsToSecureInput),
      var block = SecureInputBlock.current()
    else { return nil }
    block.fallbacks = block.takesFallbacks ? fallbackLive.map(\.hotKey.display) : []
    return block
  }

  /// 设置 › 快捷键「输密码时加按 ⌃」（默认开；fallbackObservation 看着它）
  static var secureInputFallbackIsOn: Bool {
    UserDefaults.standard.bool(forKey: Prefs.hotkeysSecureInputFallback)
  }

  /// 输密码时临时多挂哪些（纯函数，单测）：keys 是此刻注册着的全部快捷键（按先后排好），每个只带 ⌥ 的出字的键一个
  /// 「加 ⌃」的；和别的快捷键撞了的（自己设过 ⌃⌥C）、和前面已经要挂的撞了的不挂。reserved：按 App 停用、此刻让给前台 App 的
  /// 组合，也不占回（第七轮体检 E16：在那个 App 里停用了 ⌃⌥C，它该收到这个键）。yielding：注册着、但这段时间让给替身的组合
  /// （2026-12-19 审查：窗口布局的默认 ⌃⌥C / ⌃⌥D / ⌃⌥T 正好是剪贴板、划词翻译、输入翻译的替身；替身优先）
  static func secureInputFallbacks<ID>(
    for keys: [(id: ID, hotKey: HotKey)], reserved: Set<HotKey> = [], yielding: Set<HotKey> = []
  ) -> [(id: ID, hotKey: HotKey)] {
    let taken = Set(keys.map(\.hotKey)).subtracting(yielding).union(reserved)
    var planned = Set<HotKey>()
    return keys.compactMap { id, hotKey in
      guard let alternate = hotKey.secureInputFallback, !taken.contains(alternate),
        planned.insert(alternate).inserted
      else { return nil }
      return (id, alternate)
    }
  }

  /// 此刻该挂的「加 ⌃」和它们的热键 id：动作按快捷键页的先后（fallbackBase + 下标），命令按编号（加 fallbackCommandOffset）；
  /// 开关关着时空
  private func fallbackPlan() -> [(id: UInt32, hotKey: HotKey)] {
    guard Self.secureInputFallbackIsOn else { return [] }
    let actions = HotKeyAction.allCases.enumerated().compactMap { index, action in
      bindings[action].map { (id: Self.fallbackBase + UInt32(index), hotKey: $0) }
    }
    let commands = commandBindings.compactMap { command, hotKey in
      commandNumbers[command].map { (id: $0 + Self.fallbackCommandOffset, hotKey: hotKey) }
    }.sorted { $0.id < $1.id }
    // 按 App 停用、这时让给前台 App 的组合（E16）
    var reserved = Set(
      HotKeyAction.allCases.compactMap { action in
        action.isActive && appliedBlock?.blocks(action) == true ? action.hotKey : nil
      })
    if appliedBlock?.blocksCommands == true { reserved.formUnion(commandAttempts.map(\.hotKey)) }
    // 窗口布局的键这段时间让给替身（不论持有者在前台还是被留在后台：那时只带 ⌥ 的键全收不到，剪贴板、翻译只剩替身这条路；
    // 摆窗口还有菜单栏、启动器）
    let yielding = Set(
      HotKeyAction.windowLayoutActions.compactMap { bindings[$0] })
    return Self.secureInputFallbacks(
      for: actions + commands, reserved: reserved, yielding: yielding)
  }

  /// 安全输入挡着时把「加 ⌃」挂上、没挡着（或热键停着）时撤掉；要挂的变了（换了键、拨了开关）就整组重挂。每次看安全输入时都调，
  /// 没变时什么都不做
  private func applyFallbacks(_ block: SecureInputBlock?) {
    let wanted = block?.takesFallbacks != true || suspended ? [] : fallbackPlan()
    guard wanted.map(\.hotKey) != fallbackKeys else { return }
    removeFallbacks()
    let registered = Set(bindings.values)
    for (id, hotKey) in wanted {
      // 让出来的窗口布局键：已经以它自己的号注册着（同进程重复注册是 -9878），不再注册，按下时 fire 改派给替身
      if registered.contains(hotKey) {
        fallbackLive.append((id, hotKey))
        continue
      }
      var ref: EventHotKeyRef?
      let status = RegisterEventHotKey(
        hotKey.keyCode, hotKey.modifiers, EventHotKeyID(signature: Self.signature, id: id),
        GetApplicationEventTarget(), 0, &ref)
      if status == noErr, let ref {
        fallbackRefs.append(ref)
        fallbackLive.append((id, hotKey))
      }
    }
    // 记要挂的（不只是挂上的）：有一个没挂上时，不该每 3 秒复查都当变了重挂一遍
    fallbackKeys = wanted.map(\.hotKey)
    Log.hotkeys.info(
      "输密码时加按 ⌃：挂着 \(self.fallbackLive.count) 个（要挂 \(wanted.count) 个，借用 \(self.fallbackLive.count - self.fallbackRefs.count) 个）"
    )
  }

  private func removeFallbacks() {
    for ref in fallbackRefs { UnregisterEventHotKey(ref) }
    fallbackRefs = []
    fallbackKeys = []
    fallbackLive = []
  }

  /// 看一眼安全输入挡没挡着快捷键，和上次不一样就交给 onSecureInputChange（菜单栏图标的小锁）。挡着时过一会儿再看一次（recheckInterval），
  /// 直到没了——安全输入关掉没有通知，只能复查；不挡着时不排下一次，平时不轮询。delay：切换前台 App 时等半秒（从密码框
  /// 切走的那一刻安全输入可能还没关，马上看会让小锁闪一下）。optionPressed：只按下了 ⌥（没带 ⌃）——挡着、开着它的又不在
  /// 前台（被留着没关，likely）时交给 onSecureInputHint 上岛说一次，同一段只说一次（2026-12-11 用户拍板：用户根本没注意到
  /// 小锁；在密码框里打字时开着它的就在前台，不说，免得打 ⌥ 字符时吵）
  func checkSecureInput(after delay: Duration = .zero, optionPressed: Bool = false) {
    secureCheck?.cancel()
    secureCheck = Task { [weak self] in
      if delay > .zero { try? await Task.sleep(for: delay) }
      guard !Task.isCancelled, let self else { return }
      var block = secureInputBlock()
      applyFallbacks(block)
      // 刚挂上 / 撤掉的：提示照真挂上了的写
      let shown = block?.takesFallbacks == true ? fallbackLive.map(\.hotKey.display) : []
      block?.fallbacks = shown
      if block != secureBlock {
        secureBlock = block
        Log.hotkeys.info(
          "安全输入挡着只带 ⌥ 的快捷键：\(block.map { ($0.bundleID ?? "认不出") + ($0.likely ? "（多半是）" : "") } ?? "没了")"
        )
        onSecureInputChange(block)
      }
      if block == nil {
        secureHinted = false
      } else if optionPressed, let block, block.likely, !secureHinted {
        secureHinted = true
        onSecureInputHint(block)
      }
      guard let block else { return }
      try? await Task.sleep(for: block.recheckInterval)
      guard !Task.isCancelled else { return }
      checkSecureInput()
    }
  }

  /// 有只带 ⌥ 的出字的键注册着时，看着全局的修饰键变化：⌥ 或 ⌃（开着「输密码时加按 ⌃」时）按下的那一刻多半是要按快捷键
  /// （输密码时改按 ⌃⌥C 的人常常先按 ⌃），看一眼安全输入、该挂的「加 ⌃」当场挂上——比按下字母早几十毫秒（安全输入开着时修饰键的变化照样收得到，2026-11-20
  /// 实测）。要辅助功能授权，没有时监听收不到东西，只剩切换前台 App 那一处在看
  private func watchOption() {
    if let optionMonitor { NSEvent.removeMonitor(optionMonitor) }
    optionMonitor = nil
    guard
      bindings.values.contains(where: \.yieldsToSecureInput)
        || commandBindings.values.contains(where: \.yieldsToSecureInput)
    else { return }
    optionMonitor = NSEvent.addGlobalMonitorForEvents(matching: .flagsChanged) {
      [weak self] event in
      MainActor.assumeIsolated {
        let option = [kVK_Option, kVK_RightOption].contains(Int(event.keyCode))
        // ⌃ 只为提前挂「加 ⌃」才看：开关关着时不看，免得每按一次带 ⌃ 的组合都查一遍（取自 PR #90）
        let control =
          [kVK_Control, kVK_RightControl].contains(Int(event.keyCode))
          && Self.secureInputFallbackIsOn
        guard option || control, !event.modifierFlags.isDisjoint(with: [.option, .control]) else {
          return
        }
        // 按下的是 ⌥、而且没带 ⌃（带 ⌃ 的是在按「加 ⌃」的组合，已经知道了）
        self?.checkSecureInput(
          optionPressed: option && event.modifierFlags.contains(.option)
            && !event.modifierFlags.contains(.control))
      }
    }
  }

  /// 命令的快捷键（在各动作之后注册：和动作撞了的是命令这边失败）。blocked：前台 App 停用了全部快捷键，照样记下要注册的
  /// （reloadCommandsIfChanged 和它比），一个都不注册
  private func registerCommands(blocked: Bool) {
    commandAttempts = commandHotKeys()
    if blocked {
      blockedSomething = blockedSomething || !commandAttempts.isEmpty
      return
    }
    for (id, hotKey) in commandAttempts {
      let number =
        commandNumbers[id]
        ?? {
          let next = Self.commandBase + UInt32(commandNumbers.count)
          commandNumbers[id] = next
          commandsByNumber[next] = id
          return next
        }()
      var ref: EventHotKeyRef?
      let status = RegisterEventHotKey(
        hotKey.keyCode, hotKey.modifiers, EventHotKeyID(signature: Self.signature, id: number),
        GetApplicationEventTarget(), 0, &ref)
      if status == noErr, let ref {
        refs.append(ref)
        commandBindings[id] = hotKey
      } else {
        commandFailures[id] = status
      }
    }
  }

  /// 按住说话的组合（在命令之后注册：撞了的是它失败）。blocked：前台 App 停用了全部快捷键，不挂（算进 blockedSomething）
  private func registerHoldKey(blocked: Bool) {
    guard let holdKey else { return }
    if blocked {
      blockedSomething = true
      return
    }
    var ref: EventHotKeyRef?
    let status = RegisterEventHotKey(
      holdKey.hotKey.keyCode, holdKey.hotKey.modifiers,
      EventHotKeyID(signature: Self.signature, id: Self.holdID), GetApplicationEventTarget(), 0,
      &ref)
    if status == noErr, let ref {
      refs.append(ref)
    } else {
      holdFailure = status
      Log.hotkeys.error("按住说话的组合没注册上：\(status)")
    }
  }

  /// 要注册的命令变了（脚本加了 / 删了、命令开了 / 关了、功能开关）：重新注册一遍；没变、正在录、热键停着的不动
  func reloadCommandsIfChanged() {
    // 停着时只记下，停的那一方结束时一并按新的注册（第七轮体检 E13 评审：原来直接丢掉）
    guard !suspended else {
      holds.pending = true
      return
    }
    let wanted = commandHotKeys()
    // 和上次要注册的比（不只比注册上的：有一条没注册上时，不该每次都当变了）
    guard
      wanted.map(\.id) != commandAttempts.map(\.id)
        || wanted.map(\.hotKey) != commandAttempts.map(\.hotKey)
    else { return }
    reload()
  }

  /// 命令的快捷键没注册上的原因（「命令和别名」那一行下面的橙字）
  func failureMessage(forCommand id: String) -> String? {
    commandFailures[id].map {
      Self.failureMessage($0, hotKey: LauncherModel.savedCommandHotKeys()[id])
    }
  }

  /// 注销全部（录制快捷键、截图框选、状态屏期间，免得按到现有组合就触发）；停的那一方结束时 reload（录快捷键）或 resume
  func suspend() {
    Log.hotkeys.info("停用全部快捷键（录快捷键、框选或状态屏）")
    holds.suspend()
    unregisterAll()
    mouseButtons?.setPaused(true)
  }

  /// 别处（导入设置、同步落下了别的 Mac 改的设置、功能开关变了）要按新偏好重新注册：热键停着时只记下，停的那一方结束时一并按新偏好
  /// 注册（第七轮体检 E13：截图框选中途同步落下设置，原来当场注册回来，框选时按到的组合就触发了）
  func reloadUnlessSuspended() {
    if suspended { holds.pending = true } else { reload() }
  }

  /// 截图框选、状态屏结束（wasActive：停之前看的 isActive）：还有别的一方停着（不遮屏的状态屏里开了延时截图）就等它；最后一方
  /// 结束时，停着的几方里有停之前注册着的、或者停着时别处要过重新注册，就按现在的偏好 reload，都没有时只把「停着」清掉（不然以后
  /// 别处的 reloadUnlessSuspended 一直只记不做）。正在录快捷键时不动：录完它自己 reload
  func resume(wasActive: Bool) {
    guard let reloads = holds.resume(wasActive: wasActive), recording == nil else { return }
    if reloads { reload() } else { suspended = false }
  }

  private func unregisterAll() {
    for ref in refs { UnregisterEventHotKey(ref) }
    refs = []
    suspended = true
    bindings = [:]
    failures = [:]
    voiceOverYields = []
    tapActions = [:]
    commandAttempts = []
    commandBindings = [:]
    commandFailures = [:]
    holdFailure = nil
    appliedBlock = nil
    blockedSomething = false
    removeFallbacks()
    watchTaps()
    watchOption()
  }

  /// 第一次 reload 时开始看前台切换（之后一直看着；只比较规则，开销可以忽略）
  private func watchFront() {
    guard frontObserver == nil else { return }
    frontID = NSWorkspace.shared.frontmostApplication?.bundleIdentifier
    frontObserver = NSWorkspace.shared.notificationCenter.addObserver(
      forName: NSWorkspace.didActivateApplicationNotification, object: nil, queue: .main
    ) { [weak self] note in
      let app = note.userInfo?[NSWorkspace.applicationUserInfoKey] as? NSRunningApplication
      let id = app?.bundleIdentifier
      MainActor.assumeIsolated { self?.frontChanged(id) }
    }
  }

  /// 前台换了 App：对它生效的停用规则和上次注册时不一样才重新注册（大多数切换两边都是「不停」，什么都不做）。
  /// 热键停着（录快捷键、截图框选、状态屏）时不动，停的那一方结束时 reload 会按那时的前台算
  private func frontChanged(_ bundleID: String?) {
    frontID = bundleID
    checkSecureInput(after: .milliseconds(500))
    guard !suspended, handlerRef != nil,
      HotKeyBlock.rule(for: bundleID, in: HotKeyBlock.stored) != appliedBlock
    else { return }
    reload()
  }

  /// 停用名单改了（设置页、菜单栏那一项）：对此刻的前台重新算一遍
  func blocksChanged() {
    guard recording == nil, frontObserver != nil else { return }
    frontChanged(frontID)
  }

  /// 设了连按两下（有授权）才挂两个监听，否则摘掉；换了一批就从头认
  private func watchTaps() {
    for monitor in tapMonitors { NSEvent.removeMonitor(monitor) }
    tapMonitors = []
    taps = ModifierTaps()
    guard !tapActions.isEmpty else { return }
    let global = NSEvent.addGlobalMonitorForEvents(matching: .flagsChanged) { [weak self] event in
      MainActor.assumeIsolated { self?.flagsChanged(event) }
    }
    let local = NSEvent.addLocalMonitorForEvents(matching: .flagsChanged) { [weak self] event in
      MainActor.assumeIsolated { self?.flagsChanged(event) }
      return event
    }
    tapMonitors = [global, local].compactMap { $0 }
  }

  /// 修饰键变了：连按成了，而且第一下按下以来没按过别的键、鼠标（B3 B5：⌘C、⌘ 点击这些都不算），就触发那个动作
  private func flagsChanged(_ event: NSEvent) {
    guard let tap = taps.handle(flags: event.modifierFlags, at: event.timestamp),
      let action = tapActions[tap.key],
      Self.quiet(since: tap.since, now: ProcessInfo.processInfo.systemUptime)
    else { return }
    fire(UInt32(HotKeyAction.allCases.firstIndex(of: action) ?? 0), pressedAt: event.timestamp)
  }

  /// 从 since（开机以来的秒数，同事件的时刻）到 now 之间没按过键盘上的键、鼠标键（App 快捷键的按住 ⌘、按住说话另算滚轮）。
  /// ignoringOwnKeys：最后一次按下是本 App 自己发的（粘贴的 ⌘V，OwnKeys）不算（按住说话：上一段还在粘时又按住了下一段）。
  /// ponytail: 只看「最后一次」：用户按了键、紧接着本 App 又发了一下，用户那一下就被盖住了
  static func quiet(
    since: TimeInterval, now: TimeInterval,
    types: [CGEventType] = [.keyDown, .leftMouseDown, .rightMouseDown, .otherMouseDown],
    ignoringOwnKeys: Bool = false
  ) -> Bool {
    let own = now - OwnKeys.lastSent
    let latest =
      types.map { type -> Double in
        let ago = CGEventSource.secondsSinceLastEventType(.combinedSessionState, eventType: type)
        let mine =
          ignoringOwnKeys && type == .keyDown && abs(ago - own) < TrackpadGestures.ownKeySlack
        return mine ? .infinity : ago
      }.min() ?? .infinity
    return latest > now - since
  }

  /// 此刻按着的修饰键（系统的修饰键状态，和 NSEvent.modifierFlags 同一个来源；位和 NSEvent.ModifierFlags 一样，可能带分左右的
  /// 设备位）：按住说话的看门狗读它。不用授权（同 App 快捷键在后台读 NSEvent.modifierFlags）。
  /// ponytail: 带不带分左右的设备位没实测（头文件没写）：带了看右边那一位，没带只看那一类修饰键（HoldToTalkGesture.stillHeld）。
  /// 不用 CGEventSource.keyState 看字母键：头文件没写要不要授权，读不到的话每一段都会被看门狗当成松开
  static var heldFlags: UInt { UInt(CGEventSource.flagsState(.combinedSessionState).rawValue) }

  /// 设了连按两下时盯着辅助功能授权：系统改授权列表时发一个分布式通知（不带是谁），等一下再读（立刻读可能还是旧的），
  /// 变了就重新注册一遍（录快捷键时热键停着，录完自己会重来）
  private func watchTrust(_ needed: Bool) {
    guard needed != (trustObserver != nil) else { return }
    trustObserver?.cancel()
    trustObserver = nil
    guard needed else { return }
    // 要立即送达（DistributedObserver）：闭包版在本 App 不在前台时被系统攒着，给了授权也不重新注册
    trustObserver = DistributedObserver(Notification.Name("com.apple.accessibility.api")) {
      [weak self] in
      Task { @MainActor [weak self] in
        try? await Task.sleep(for: .milliseconds(500))
        guard let self, Permissions.isAccessibilityTrusted != self.trustedWhenLoaded else { return }
        // 停着时只记下（E13 评审：原来直接丢掉）
        self.reloadUnlessSuspended()
      }
    }
  }

  /// 这一行是连按两下、缺辅助功能授权（快捷键页那一行给「去授权」）
  func needsAccessibility(_ action: HotKeyAction) -> Bool {
    failures[action] == Self.needsAccessibility
  }

  /// 录屏倒数期间临时抢一个不带修饰键的 Esc（mac-overlay-panel §4）：录制 HUD 永不当 key，按键到不了它。只在倒数那几秒
  /// 挂着，倒数结束 / 取消 / 开录立刻 unregisterEscape（挂着时别的 App 都收不到 Esc）。本 App 自己的面板拿着键盘时
  /// 这一下交给它、不回调（escapePressed）。交回这一次的标识，注销时交回来；nil = 没注册上（记一条日志，只能用录屏快捷键或
  /// HUD 的 ✕ 取消）。
  /// 录音待录条（第五轮体检 A3）也用它：toWindows = 本 App 的普通窗口（设置窗、全部便签、截图历史）当 key 时同样把 Esc
  /// 转给那扇窗口（倒数只有那几秒，设置窗在前台时 Esc 照旧取消倒数）。
  /// 几处同时要（延时截图倒数中开了录音条、录音条开着进长截图……）叠成一摞（第七轮体检 E14：原来全 App 只有一个，
  /// 后挂的顶掉先挂的，先挂的那方结束时又把后挂的注销了——倒数一结束录音条的 Esc 就没了）：Esc 交给最上面那个，
  /// 它注销了下面那个接着收；Carbon 的热键只注册一次，摞空了才注销。标识不许丢（不加 @discardableResult）：丢了就注销不掉
  func registerEscape(toWindows: Bool = false, _ handler: @escaping () -> Void) -> Int? {
    if escapeRef == nil {
      installHandlerIfNeeded()
      var ref: EventHotKeyRef?
      let status = RegisterEventHotKey(
        UInt32(kVK_Escape), 0, EventHotKeyID(signature: Self.signature, id: Self.escapeID),
        GetApplicationEventTarget(), 0, &ref)
      guard status == noErr, let ref else {
        Log.record.error("临时 Esc 热键没注册上：\(status)")
        return nil
      }
      escapeRef = ref
    }
    return escapes.push(toWindows: toWindows, handler)
  }

  /// 只拿掉自己挂的那一个（token 是 registerEscape 交回的；nil = 当初没注册上，什么都不做）
  func unregisterEscape(_ token: Int?) {
    guard let token else { return }
    escapes.remove(token)
    guard escapes.top == nil, let escapeRef else { return }
    UnregisterEventHotKey(escapeRef)
    self.escapeRef = nil
  }

  /// 临时 Esc 那一摞（第七轮体检 E14）：后挂的在上面、收 Esc；注销只拿掉自己那一个，下面那个接着收。纯值类型，配单测
  struct EscapeStack {
    struct Holder {
      let token: Int
      /// 本 App 的普通窗口当 key 时也把 Esc 转给它（录音待录条）
      let toWindows: Bool
      let handler: () -> Void
    }
    private var holders: [Holder] = []
    private var lastToken = 0

    /// 挂上，交回这一个的标识
    mutating func push(toWindows: Bool, _ handler: @escaping () -> Void) -> Int {
      lastToken += 1
      holders.append(Holder(token: lastToken, toWindows: toWindows, handler: handler))
      return lastToken
    }

    mutating func remove(_ token: Int) { holders.removeAll { $0.token == token } }

    /// 现在收 Esc 的那个
    var top: Holder? { holders.last }
  }

  /// 长截图期间临时挂的一个键：组合、合成按键时打出的字（交给本 App 自己拿着键盘的面板时用）、按下时做什么
  struct SessionKey {
    let hotKey: HotKey
    let characters: String
    let handler: () -> Void
  }

  /// 长截图期间临时挂一组键（issue #57，2026-11-26）：长截图面板不当 key——被截的 App 失焦会变样（WPS 把失焦的窗口整扇压暗，
  /// 第一帧亮、之后全暗，一张都接不上；别的 App 的选中高亮、光标也会变灰），所以面板上的键（Esc、↩、空格、A、⌘C、⌘S、⇧⌘S）
  /// 靠它们收。只在长截图开着时挂，结束（拷贝、存储、取消、出错）立刻 unregisterSessionKeys；挂着时别的 App 收不到这几个键
  /// （原来长截图时它们也到不了别的 App：面板拿着键盘）。本 App 自己的面板正拿着键盘时这一下交给它（同临时 Esc）。
  /// 别的 App 开着安全输入时不带 ⌘ 的那几个收不到（系统行为，同 issue #27），面板上的按钮照样能点。没注册上的记一条日志
  func registerSessionKeys(_ keys: [SessionKey]) {
    unregisterSessionKeys()
    installHandlerIfNeeded()
    sessionKeys = keys
    for (index, key) in keys.enumerated() {
      // 不带修饰键的 Esc 放进临时 Esc 那一摞（第七轮体检 E14）：单独注册会和录音待录条挂着的撞（同一组合注册不上），
      // Esc 关的就成了录音条。进了摞，长截图在上面先收；本 App 自己的面板拿着键盘时照样交给它（escapePressed）
      if key.hotKey == HotKey(keyCode: UInt32(kVK_Escape), modifiers: 0) {
        sessionEscape = registerEscape(key.handler)
        continue
      }
      var ref: EventHotKeyRef?
      let status = RegisterEventHotKey(
        key.hotKey.keyCode, key.hotKey.modifiers,
        EventHotKeyID(signature: Self.signature, id: Self.sessionBase + UInt32(index)),
        GetApplicationEventTarget(), 0, &ref)
      if status == noErr, let ref {
        sessionRefs.append(ref)
      } else {
        Log.hotkeys.error("长截图的临时快捷键 \(key.hotKey.display) 没注册上：\(status)")
      }
    }
  }

  func unregisterSessionKeys() {
    for ref in sessionRefs { UnregisterEventHotKey(ref) }
    sessionRefs = []
    sessionKeys = []
    unregisterEscape(sessionEscape)
    sessionEscape = nil
  }

  /// 注册失败的原因（快捷键页、引导里那一行下面的橙字）；注册成功或没设键时为 nil
  func failureMessage(for action: HotKeyAction) -> String? {
    if voiceOverYields.contains(action) {
      return String(localized: "旁白开着，这个键让给旁白（它的导航也是 ⌃⌥）；关掉旁白就回来")
    }
    return failures[action].map { Self.failureMessage($0, hotKey: action.hotKey) }
  }

  static func failureMessage(_ status: OSStatus, hotKey: HotKey?) -> String {
    let modifiers = hotKey?.modifiers ?? 0
    let optionOnly =
      modifiers & UInt32(cmdKey | controlKey) == 0 && modifiers & UInt32(optionKey) != 0
    // 15.0–15.1 上只带 ⌥（或 ⌥⇧）的组合返回 -9868（eventInternalErr，M1 实测；以前按 eventHotKeyInvalidErr
    // -9879 判断，从来没对上过），两个都认，但只在组合确实只带 ⌥ 时才这么说
    if status == needsAccessibility {
      return String(localized: Permissions.lacking("连按两下要「辅助功能」授权"))
    }
    return switch Int(status) {
    case eventInternalErr where optionOnly, eventHotKeyInvalidErr where optionOnly:
      String(localized: "macOS 15.0 / 15.1 不支持只带 ⌥ 的组合，加上 ⌘ 或 ⌃ 再录一次")
    case eventHotKeyExistsErr: String(localized: "和本 App 的另一个快捷键重复，没有注册上")
    default: String(localized: "没有注册上（错误 \(status)），换一个组合试试")
    }
  }

  /// pressedAt：按下（released 时是松开）的时刻（开机以来的秒数）；拿不到就当是现在。松开只有按住说话的组合要
  private func fire(_ id: UInt32, pressedAt: TimeInterval? = nil, released: Bool = false) {
    if id == Self.holdID {
      let time = pressedAt ?? ProcessInfo.processInfo.systemUptime
      if released { holdKey?.released(time) } else { holdKey?.pressed(time) }
      return
    }
    guard !released else { return }
    // 输密码时临时挂的「加 ⌃」：当成原来那个按下。只认此刻挂着的——撤掉以后才派发的排队事件（本 App 的菜单开着时热键事件压在
    // 队列里）不做（取自 PR #90）。ponytail: 撤掉又按同一个号挂回去之前排着的那一下照样认，同一个组合、同一个动作，不管
    let fallback =
      id >= Self.commandBase + Self.fallbackCommandOffset
      || (Self.fallbackBase..<Self.sessionBase).contains(id)
    if fallback {
      guard fallbackLive.contains(where: { $0.id == id }) else { return }
      let original =
        id >= Self.commandBase + Self.fallbackCommandOffset
        ? id - Self.fallbackCommandOffset : id - Self.fallbackBase
      return fire(original, pressedAt: pressedAt)
    }
    if id == Self.escapeID { return escapePressed() }
    if id == Self.commandTabID {
      // 记下按下的时刻：切换器拿它丢掉列窗口时排着的那一下（同动作的热键）
      let now = ProcessInfo.processInfo.systemUptime
      lastPress = Press(pressed: pressedAt ?? now, fired: now)
      commandTab?()
      return
    }
    if id == Self.launchpadKeyID {
      let now = ProcessInfo.processInfo.systemUptime
      guard pressedAt == nil || pressedAt != launchpadKeyPressed else { return }
      launchpadKeyPressed = pressedAt
      lastPress = Press(pressed: pressedAt ?? now, fired: now)
      launchpadKey?()
      return
    }
    if (Self.sessionBase..<Self.escapeID).contains(id) {
      return sessionPressed(Int(id - Self.sessionBase))
    }
    if id >= Self.commandBase {
      // 只认此刻注册着的：注销了的号上排着队的事件不做
      if let command = commandsByNumber[id], commandBindings[command] != nil { onCommand(command) }
      return
    }
    guard Int(id) < HotKeyAction.allCases.count else { return }
    let action = HotKeyAction.allCases[Int(id)]
    // 这个键这段时间让给了「加 ⌃」的替身（输密码时窗口布局的 ⌃⌥C 归剪贴板）：改派给替身
    if let key = bindings[action], let stand = fallbackLive.first(where: { $0.hotKey == key }) {
      return fire(stand.id, pressedAt: pressedAt)
    }
    lastFired = action
    fireCount += 1
    let now = ProcessInfo.processInfo.systemUptime
    lastPress = Press(pressed: pressedAt ?? now, fired: now)
    handlers[action]?()
  }

  /// 临时 Esc 按下：本 App 自己的面板拿着键盘（倒数中又开了截图框选、剪贴板、启动器、翻译浮窗，点了钉图……；录制 HUD
  /// 永不当 key，不会是它）时，这一下 Esc 是给那个面板的——Carbon 热键把按键整个吞了，合成一个 Esc 按下经 NSApp.sendEvent
  /// 照常派发（和真按键同一条路：本地监听、performKeyEquivalent、第一响应者），不回调；别的 App 或设置窗（NSWindow）在前台时
  /// 才回调（取消倒数）。录音待录条挂的（toWindows）本 App 的普通窗口当 key 时也交给它
  private func escapePressed() {
    guard let holder = escapes.top else { return }
    guard let window = NSApp.keyWindow, window is NSPanel || holder.toWindows,
      let escape = NSEvent.keyEvent(
        with: .keyDown, location: .zero, modifierFlags: [],
        timestamp: ProcessInfo.processInfo.systemUptime, windowNumber: window.windowNumber,
        context: nil, characters: "\u{1b}", charactersIgnoringModifiers: "\u{1b}",
        isARepeat: false, keyCode: UInt16(kVK_Escape))
    else { return holder.handler() }
    NSApp.sendEvent(escape)
  }

  /// 长截图临时挂的键按下：本 App 自己的面板拿着键盘（长截图时又开了剪贴板、启动器……）时合成同样一下交给它，
  /// 不然交给长截图（同 escapePressed）
  private func sessionPressed(_ index: Int) {
    guard sessionKeys.indices.contains(index) else { return }
    let key = sessionKeys[index]
    var flags: NSEvent.ModifierFlags = []
    if key.hotKey.modifiers & UInt32(cmdKey) != 0 { flags.insert(.command) }
    if key.hotKey.modifiers & UInt32(shiftKey) != 0 { flags.insert(.shift) }
    guard let window = NSApp.keyWindow, window is NSPanel,
      let event = NSEvent.keyEvent(
        with: .keyDown, location: .zero, modifierFlags: flags,
        timestamp: ProcessInfo.processInfo.systemUptime, windowNumber: window.windowNumber,
        context: nil, characters: key.characters, charactersIgnoringModifiers: key.characters,
        isARepeat: false, keyCode: UInt16(key.hotKey.keyCode))
    else { return key.handler() }
    NSApp.sendEvent(event)
  }

  /// 本 App 的菜单（菜单栏、右键、⋯、设置里的弹出菜单）跟踪期间，热键事件压在队列里，菜单关了才派发
  /// （同 KeyboardShortcuts #1、HotKey #17；实测按下后菜单一直开着，关掉那一刻才触发）。
  /// 跟踪期间一直看着 Carbon 主队列：有热键就先关菜单，压着的那个事件随后由主循环照常派发给
  /// fire()——只用它这一个，不会重复触发，也不用反注册、自己匹配键位。定时器 50 ms 看一次、只在菜单开着时跑
  /// （不指望热键唤醒跟踪中的 run loop）；关菜单不带淡出，带淡出浮层要多等约 0.25 s。实测按下到触发 15–65 ms，
  /// 见 HotKeyMenuTests。
  /// 截图家族（freezesScreen，2026-12-11 用户：录屏、截图截不到弹出菜单）反过来：菜单留着，那个事件从队列里取出来当场
  /// fire()，冻结帧拍进菜单之后 frozenSelection 再 closeOpenMenu（同 ⌘⇧4 开着菜单时按）
  fileprivate func watch(_ menu: NSMenu?) {
    openMenu = menu
    if let menuWatch { CFRunLoopTimerInvalidate(menuWatch) }
    menuWatch = nil
    // 录快捷键、框选截图时热键停着，不用看
    guard let menu, !refs.isEmpty else { return }
    let timer = CFRunLoopTimerCreateWithHandler(
      nil, CFAbsoluteTimeGetCurrent() + 0.05, 0.05, 0, 0
    ) { [weak self] timer in
      MainActor.assumeIsolated {
        var spec = EventTypeSpec(
          eventClass: OSType(kEventClassKeyboard), eventKind: UInt32(kEventHotKeyPressed))
        // 只看不取（会顺带从 WindowServer 拉新事件）：留在队列里，菜单关了由主循环派发
        guard
          let event = AcquireFirstMatchingEventInQueue(
            GetMainEventQueue(), 1, &spec, OptionBits(kEventQueueOptionsNone))
        else { return }
        defer { ReleaseEvent(event) }
        var hotKeyID = EventHotKeyID()
        GetEventParameter(
          event, EventParamName(kEventParamDirectObject), EventParamType(typeEventHotKeyID), nil,
          MemoryLayout<EventHotKeyID>.size, nil, &hotKeyID)
        guard let self, Self.action(for: hotKeyID.id)?.freezesScreen == true else {
          CFRunLoopTimerInvalidate(timer)
          return menu.cancelTrackingWithoutAnimation()
        }
        // 定时器接着看：这一下没开成截图（响了一声、没授权）菜单还开着，再按别的照常先收菜单
        RemoveEventFromQueue(GetMainEventQueue(), event)
        self.fire(hotKeyID.id, pressedAt: GetEventTime(event))
      }
    }
    CFRunLoopAddTimer(
      CFRunLoopGetMain(), timer, CFRunLoopMode(RunLoop.Mode.eventTracking.rawValue as CFString))
    menuWatch = timer
  }

  /// 收起本 App 开着的菜单（截图家族冻结完、出遮罩之前），等它的跟踪循环退出：遮罩要当 key、接鼠标，跟踪没退出时事件还归菜单。
  /// 实测 13 ms（SelfCaptureLiveTests.menusInEveryPath）。ponytail: 每 10 ms 看一眼、最多等 0.3 s；要省就换成 didEndTracking
  /// 时 resume 的 continuation
  func closeOpenMenu() async {
    guard let menu = openMenu else { return }
    menu.cancelTrackingWithoutAnimation()
    for _ in 0..<30 where openMenu != nil { try? await Task.sleep(for: .milliseconds(10)) }
  }

  /// 热键 id 对应的动作（「加 ⌃」的那份按原来的算）；命令、临时键是 nil
  private static func action(for id: UInt32) -> HotKeyAction? {
    let index = (fallbackBase..<sessionBase).contains(id) ? id - fallbackBase : id
    return index < HotKeyAction.allCases.count ? HotKeyAction.allCases[Int(index)] : nil
  }

  private func installHandlerIfNeeded() {
    guard handlerRef == nil else { return }
    let tracking = MenuTracking(center: self)
    let center = NotificationCenter.default
    center.addObserver(
      tracking, selector: #selector(MenuTracking.began(_:)),
      name: NSMenu.didBeginTrackingNotification, object: nil)
    center.addObserver(
      tracking, selector: #selector(MenuTracking.ended(_:)),
      name: NSMenu.didEndTrackingNotification, object: nil)
    menuTracking = tracking
    // 松开只有按住说话的组合要（fire 里别的 id 的松开直接丢掉）
    var specs = [
      EventTypeSpec(
        eventClass: OSType(kEventClassKeyboard), eventKind: UInt32(kEventHotKeyPressed)),
      EventTypeSpec(
        eventClass: OSType(kEventClassKeyboard), eventKind: UInt32(kEventHotKeyReleased)),
    ]
    // Carbon 事件在主线程投递
    InstallEventHandler(
      GetApplicationEventTarget(),
      { _, event, userData in
        var hotKeyID = EventHotKeyID()
        GetEventParameter(
          event, EventParamName(kEventParamDirectObject), EventParamType(typeEventHotKeyID), nil,
          MemoryLayout<EventHotKeyID>.size, nil, &hotKeyID)
        guard let userData else { return noErr }
        // 按下的那一刻（开机以来的秒数）：主线程忙、App 被系统挂起时，回调会比它晚
        let pressed = event.map(GetEventTime)
        let released = event.map(GetEventKind) == UInt32(kEventHotKeyReleased)
        MainActor.assumeIsolated {
          Unmanaged<HotKeyCenter>.fromOpaque(userData).takeUnretainedValue()
            .fire(hotKeyID.id, pressedAt: pressed, released: released)
        }
        return noErr
      }, 2, &specs, Unmanaged.passUnretained(self).toOpaque(), &handlerRef)
  }
}

/// 菜单开始 / 结束跟踪的通知接收者。菜单通知在主线程同步发出，@objc 方法按默认的 MainActor 隔离
/// （Swift 6 对 @objc 入口有运行时隔离检查兜底），所以不用在闭包里把 note.object 标成 nonisolated(unsafe)（mac-native §3）
private final class MenuTracking: NSObject {
  weak var center: HotKeyCenter?

  init(center: HotKeyCenter) { self.center = center }

  @objc func began(_ note: Notification) { center?.watch(note.object as? NSMenu) }
  @objc func ended(_ note: Notification) { center?.watch(nil) }
}
