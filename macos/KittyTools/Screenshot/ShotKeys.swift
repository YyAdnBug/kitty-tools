// 截图时的快捷键（2026-11-06 用户：「截图之后的工具条支持自定义快捷键」；拍板页 A1–A5 全部按推荐）：
// 工具栏上看得到的都能改——十种标注工具、钉图、长截图、识字、录屏、拷贝、存储、另存为、撤销、重做，加上同样是单字母的
// 「上次区域」「取色」，和藏起工具栏的 H（issue #65）。Esc ↩ ⌫ Tab 空格、方向键、⌘D、标注遮罩的缩放键固定不改（reserved）。
// 截图框选（SelectionView）和标注遮罩（ScrollCanvas、AnnotateOverlay）用同一份；长截图面板没有工具栏，不变。
// 存在偏好的 shotkey.<名字>（同全局快捷键：组合的 JSON，空数据 = 清除了，没存过 = 默认），跟设置导出 / 导入、同步的
// 「快捷键」一类走（SettingsArchive 里记成 shot.<名字>，同步里是 shotkey:<名字>；0.7.2 及之前都不认、原样忽略）。
// 设置在 设置 › 快捷键「截图时」两组（HotkeysTab，录制框同 HotKeyRecorder）；工具栏悬停提示、HUD 菜单、速查表都按这里写键。

import AppKit
import Carbon.HIToolbox

extension NSEvent {
  /// 划词软件替用户发的 ⌘C（2026-12-25，对标排查 screenshot-A1）：有的软件看到鼠标拖了一下就发一次 ⌘C 去取选中的字，截图时
  /// 框完一松手、画完一笔、挪完钉图，这一下落到我们头上，当真了截图就自己拷贝、收起。截图框选、标注遮罩、钉图都先问它
  var isStrayCopy: Bool {
    guard type == .keyDown, typedKeyCode == kVK_ANSI_C,
      modifierFlags.intersection([.command, .control, .option, .shift]) == .command
    else { return false }
    // 从「上一次松开左键」算：钉图是系统拖的，收不到自己的 mouseUp
    let released =
      ProcessInfo.processInfo.systemUptime
      - CGEventSource.secondsSinceLastEventType(.combinedSessionState, eventType: .leftMouseUp)
    let source = pid_t(clamping: cgEvent?.getIntegerValueField(.eventSourceUnixProcessID) ?? 0)
    let stray = Self.isStrayCopy(after: timestamp - released, source: source)
    if stray { Log.screenshot.info("松开鼠标就来的 ⌘C 没理（来源进程 \(source)）") }
    return stray
  }

  /// 纯函数，配单测。after：离松开左键多少秒；source：发它的进程（真的键盘是 0）。别的进程发的给四分之一秒（对方实测
  /// 104 毫秒）；来源是 0 的可能真是手快的人按的，只给 0.15 秒；自己发的不算。
  /// ponytail: 别家驱动把鼠标侧键换成 ⌘C 的，松开左键不到四分之一秒就按侧键也会被当成划词软件吞掉（再按一次就好，日志里有）
  nonisolated static func isStrayCopy(
    after: TimeInterval, source: pid_t, own: pid_t = ProcessInfo.processInfo.processIdentifier
  ) -> Bool {
    after >= 0 && source != own && after < (source == 0 ? 0.15 : 0.25)
  }
}

enum ShotKey: String, CaseIterable {
  case rectangle, ellipse, arrow, line, pen, highlighter, text, counter, mosaic, spotlight
  case copy, save, saveAs, pin, recognize, scroll, record, undo, redo, lastRegion, pickColor
  /// 标注遮罩（长截图、截图历史的改标注）里的裁剪（第四轮体检 X17，默认 X，Windows 同一个键）
  case crop
  /// 截图框选时藏起 / 叫回工具栏、样式托盘和尺寸胶囊（issue #65，默认 H）。只在截图框选里有，标注遮罩、录屏不管它
  case hideBars
  /// 拷贝并贴进上次贴过的 App（ShotPaste，默认 V）；还没贴过时弹菜单先选。只在截图框选里有
  case paste

  /// 设置页的两组：十种标注工具，出图和别的
  static var tools: [ShotKey] { Annotation.Tool.allCases.map { ShotKey($0) } }
  static var others: [ShotKey] { allCases.filter { $0.tool == nil } }

  init(_ tool: Annotation.Tool) {
    self =
      switch tool {
      case .rectangle: .rectangle
      case .ellipse: .ellipse
      case .arrow: .arrow
      case .line: .line
      case .pen: .pen
      case .highlighter: .highlighter
      case .text: .text
      case .counter: .counter
      case .mosaic: .mosaic
      case .spotlight: .spotlight
      }
  }

  var tool: Annotation.Tool? {
    Annotation.Tool.allCases.first { ShotKey($0) == self }
  }

  var title: String {
    if let tool { return tool.title }
    return switch self {
    case .copy: String(localized: "拷贝")
    case .save: String(localized: "存储")
    case .saveAs: String(localized: "另存为…")
    case .pin: String(localized: "钉到屏幕")
    case .recognize: String(localized: "识字并拷贝")
    case .scroll: String(localized: "长截图")
    case .record: String(localized: "录屏")
    case .undo: String(localized: "撤销")
    case .redo: String(localized: "重做")
    case .lastRegion: String(localized: "选中上次的区域")
    case .pickColor: String(localized: "复制放大镜里的色值")
    case .crop: String(localized: "裁剪")
    case .hideBars: String(localized: "隐藏 / 显示工具栏")
    case .paste: String(localized: "拷贝并贴进 App")
    default: ""
    }
  }

  /// 设置页那一行的符号（和工具栏上的钮一样）
  var symbol: String {
    if let tool { return tool.symbol }
    return switch self {
    case .copy: "checkmark"
    case .save: "square.and.arrow.down"
    case .saveAs: "square.and.arrow.down.on.square"
    case .pin: "pin"
    case .recognize: "text.viewfinder"
    case .scroll: "rectangle.expand.vertical"
    case .record: "record.circle"
    case .undo: "arrow.uturn.backward"
    case .redo: "arrow.uturn.forward"
    case .lastRegion: "arrow.counterclockwise"
    case .pickColor: "eyedropper"
    case .crop: "crop"
    case .hideBars: "eye.slash"
    case .paste: "arrow.up.forward.app"
    default: "keyboard"
    }
  }

  /// 原来写死的那一套：1–0 工具，T S O R D C 单字母，⌘C ⌘S ⇧⌘S ⌘Z ⇧⌘Z
  var defaultKey: HotKey {
    let digits = HotKey.digitKeys + [kVK_ANSI_0]
    if let tool { return HotKey(keyCode: digits[tool.rawValue - 1], modifiers: 0) }
    let (code, modifiers) =
      switch self {
      case .copy: (kVK_ANSI_C, cmdKey)
      case .save: (kVK_ANSI_S, cmdKey)
      case .saveAs: (kVK_ANSI_S, cmdKey | shiftKey)
      case .pin: (kVK_ANSI_T, 0)
      case .recognize: (kVK_ANSI_O, 0)
      case .scroll: (kVK_ANSI_S, 0)
      case .record: (kVK_ANSI_R, 0)
      case .undo: (kVK_ANSI_Z, cmdKey)
      case .redo: (kVK_ANSI_Z, cmdKey | shiftKey)
      case .lastRegion: (kVK_ANSI_D, 0)
      case .pickColor: (kVK_ANSI_C, 0)
      case .crop: (kVK_ANSI_X, 0)
      case .hideBars: (kVK_ANSI_H, 0)
      case .paste: (kVK_ANSI_V, 0)
      default: (kVK_ANSI_1, 0)
      }
    return HotKey(keyCode: code, modifiers: modifiers)
  }

  /// 指向别的功能（录屏）：那个功能关着时设置页不列这一行
  var feature: Feature { self == .record ? .record : .screenshot }

  var prefsKey: String { "shotkey." + rawValue }

  /// 现在的键：没存过 = 默认，存了空数据 = 清除了（nil），解不出来的也当清除了
  func key(in defaults: UserDefaults = .standard) -> HotKey? {
    guard let data = defaults.data(forKey: prefsKey) else { return defaultKey }
    return try? JSONDecoder().decode(HotKey.self, from: data)
  }

  /// 存一个键（nil = 清除；和默认一样时删掉这个键，回到「没存过」）
  func set(_ key: HotKey?, in defaults: UserDefaults = .standard) {
    if key == defaultKey {
      defaults.removeObject(forKey: prefsKey)
    } else {
      defaults.set(HotKeyAction.stored(key), forKey: prefsKey)
    }
  }

  /// 悬停提示、菜单、速查表里写的键（清除了是 nil）
  var label: String? { key()?.display }

  /// 「名字（键）」：工具栏悬停提示；清除了就只写名字
  func tip(_ name: String) -> String { label.map { Self.tip(name, key: $0) } ?? name }

  /// 「名字（键）」（英文「Name (key)」）：键是定死的那几处（长截图面板）也用它
  static func tip(_ name: String, key: String) -> String {
    String(localized: "shot.keyTip", defaultValue: "\(name)（\(key)）", comment: "悬停提示：名字（快捷键）")
  }

  /// 这一下按键对应哪个动作（只比键位和 ⌘ ⌥ ⌃ ⇧，别的位不管）
  static func matching(_ event: NSEvent, in defaults: UserDefaults = .standard) -> ShotKey? {
    matching(HotKey(keyCode: event.keyCode, flags: event.modifierFlags), in: defaults)
  }

  static func matching(_ hotKey: HotKey, in defaults: UserDefaults = .standard) -> ShotKey? {
    allCases.first { $0.key(in: defaults) == hotKey }
  }

  /// 十种工具都是默认的 1–0（速查表那一行照旧写「1–0」，改过就逐个列）
  static func toolsAreDefault(in defaults: UserDefaults = .standard) -> Bool {
    tools.allSatisfy { $0.key(in: defaults) == $0.defaultKey }
  }

  // MARK: 能录什么

  /// 截图里另有用处、固定不改的键：Esc ↩ ⌫ Tab 空格、方向键（带什么修饰键都算）、⌘D（复制标注）、标注遮罩的缩放
  /// ⌘0 ⌘1 ⌘= ⇧⌘= ⌘- 和小键盘的 ⌘+ ⌘-。修饰键自己（连按两下那种）也不收。
  /// typing：这个键在录的那台 Mac 上打出来的字（录制时给，problem）——固定的 ⌘D ⌘= ⌘- 在截图里按打出来的字认（E2），录到的物理键
  /// 先换成它打出的字再比（法语键盘上 ⌘= 在美式 / 的位置）。不给（导入、同步的校验，isUsable）就按物理键位比：收不收不能看收的那台
  /// 是什么布局。纯函数
  static func isReserved(_ hotKey: HotKey, typing characters: String? = nil) -> Bool {
    let code = Int(hotKey.keyCode)
    let typed = HotKey(
      keyCode: UInt32(characters.map { HotKey.keyCode(code, typing: $0) } ?? code),
      modifiers: hotKey.modifiers)
    let anyModifiers: Set<Int> = [
      kVK_Escape, kVK_Return, kVK_ANSI_KeypadEnter, kVK_Delete, kVK_ForwardDelete, kVK_Tab,
      kVK_Space, kVK_LeftArrow, kVK_RightArrow, kVK_UpArrow, kVK_DownArrow,
    ]
    if anyModifiers.contains(code) || hotKey.doubleTap != nil { return true }
    if (54...63).contains(code) { return true }  // 修饰键、大写锁定、fn 的键位
    let fixed: Set<HotKey> = [
      HotKey(keyCode: kVK_ANSI_D, modifiers: cmdKey),
      HotKey(keyCode: kVK_ANSI_0, modifiers: cmdKey),
      HotKey(keyCode: kVK_ANSI_1, modifiers: cmdKey),
      HotKey(keyCode: kVK_ANSI_Equal, modifiers: cmdKey),
      HotKey(keyCode: kVK_ANSI_Equal, modifiers: cmdKey | shiftKey),
      HotKey(keyCode: kVK_ANSI_Minus, modifiers: cmdKey),
      HotKey(keyCode: kVK_ANSI_KeypadPlus, modifiers: cmdKey),
      HotKey(keyCode: kVK_ANSI_KeypadMinus, modifiers: cmdKey),
    ]
    return fixed.contains(typed)
  }

  /// 文件、同步里读进来的能不能用：键码、修饰键位在范围里，不是固定的键
  static func isUsable(_ hotKey: HotKey) -> Bool {
    hotKey.keyCode < 128
      && hotKey.modifiers & ~UInt32(cmdKey | shiftKey | optionKey | controlKey) == 0
      && !isReserved(hotKey)
  }

  /// 截图里别的哪个键占着它（「改给这个」清掉的就是它）
  static func owner(
    of hotKey: HotKey, besides shotKey: ShotKey, in defaults: UserDefaults = .standard
  ) -> ShotKey? {
    allCases.first { $0 != shotKey && $0.key(in: defaults) == hotKey }
  }

  /// 给 shotKey 录 hotKey 行不行：不行返回那一行下面的橙字（A2：固定的键、截图里重复、和全局快捷键一样）
  static func problem(
    with hotKey: HotKey, for shotKey: ShotKey, in defaults: UserDefaults = .standard
  ) -> String? {
    let typing = HotKey.character(
      for: UInt16(hotKey.keyCode), modifiers: hotKey.modifiers & UInt32(cmdKey | shiftKey))
    if isReserved(hotKey, typing: typing) {
      return String(localized: "这个键在截图里另有用处（Esc、↩、⌫、Tab、空格、方向键、⌘D、缩放），换一个")
    }
    if let other = owner(of: hotKey, besides: shotKey, in: defaults) {
      return String(localized: "和截图里的「\(other.title)」重复")
    }
    let globals = HotKeyAction.allCases.filter(\.isAvailable)
    if let action = globals.first(where: {
      $0.resolve(withheld: HotKeyAction.withheld(in: defaults)) {
        defaults.data(forKey: $0.prefsKey)
      } == hotKey
    }) {
      return String(localized: "和全局快捷键「\(action.title)」重复")
    }
    return nil
  }
}
