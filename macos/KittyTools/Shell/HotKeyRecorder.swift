// 快捷键录制框（N13，对标 Raycast / KeyboardShortcuts）：输入框式的圆角框，键位用 Whisker 键帽显示，
// 没有键时写占位「按下快捷键」；点一下开始录（品牌粉焦点环，按住的修饰键实时显示成键帽），按下组合即保存并重新注册，
// Esc 取消、⌫ 清除；右侧 ⓧ 清除（录制中是取消），「恢复默认」在右键菜单里。录制期间注销全部全局热键。
// 不按组合一刀切：直接尝试注册，注册失败的原因由那一行自己显示（HotKeyCenter.failureMessage）；
// 录制时的提示（缺修饰键、各 App 通用的编辑键如 ⌘C、和别的动作重复）经 message 交给那一行，同样显示在行下面，
// 并主动发 VoiceOver 播报。
// 录制时快速按两下同一个修饰键 = 连按两下（拍板 B7，ModifierTaps 认；显示两个键帽「⌘ ⌘」），录上后那一行下面提醒一句
// 可能和谁撞（B6：⇧ 是输入法切中英文，别的是系统听写）。一个动作只有一个快捷键，组合和连按二选一。
// 录上只带 ⌥ 的字母数字符号键（HotKey.secureInputHint）时同样提醒一句：别的 App 在输密码时它收不到（issue #27），不拦；
// 开着「输密码时加按 ⌃」时说那时按哪个。
// 也录截图时的快捷键（2026-11-06 拍板 A，KeyTarget.shot）：单个键、带不带修饰键都行，规矩在 ShotKey.problem；
// 不认连按。录的时候全局热键同样停着（不然按 ⌥A 会开截图）。
// 也录启动器「命令和别名」里每条命令的快捷键（脚本命令第三轮 D1，KeyTarget.command）：规矩同全局动作（要带修饰键、不收通用
// 编辑键），不认连按；和全局动作、别的命令一起查重（两边都查）。
// 也录触控板手势「发送快捷键」发出去的那个组合（2026-11-30，KeyTarget.gesture）：是发给前台 App 的、不注册，什么键都行、不查重，
// 不认连按；清除 = 还没录（那一种仍是「发送快捷键」）。快捷键页「鼠标按键」一颗键发的组合同样（2026-12-18，KeyTarget.mouseKeys）。
// 也录转文字「按住说话」按住的那个组合（2026-12-19，KeyTarget.holdToTalk）：规矩同全局动作，不认连按；和全局动作、命令两边一起查重。
// 撞了键（2026-12-24 用户「按推荐做」，PLAN §10「自己设快捷键」）：说清和谁重复，另给「改给这个」（录着时按 ↩ 也行）——清掉对方的、存成
// 这一个的（HotKeyNote.reassign）。启动器自己的键不给换：换走了就没有键能打开它。
// 启动器里就地录（同日，LauncherHotKeyPage 给 onEscape）：一出来就开始录，录着时按 Esc 直接回结果列表。

import AppKit
import Carbon.HIToolbox
import SwiftUI

/// 录制框录的是哪一个：全局动作，或截图时的一个键
enum KeyTarget: Hashable {
  case global(HotKeyAction)
  case shot(ShotKey)
  /// 「命令和别名」里的一条命令（编号、名字）
  case command(id: String, title: String)
  /// 触控板手势发的快捷键（哪一种、现在录的）
  case gesture(TrackpadGesture, HotKey?)
  /// 快捷键页「鼠标按键」那一节在录一颗鼠标键（issue #92；不经这个录制框，只借「同一时刻只录一个、录的时候热键停着」）
  case mouse
  /// 鼠标按键发的快捷键（哪一颗键、现在录的；同 gesture）
  case mouseKeys(MouseButton, HotKey?)
  /// 转文字「按住说话」按住的组合（现在录的：设置页从它读的偏好域里取，截图自检给临时的域）
  case holdToTalk(HotKey?)

  var title: String {
    switch self {
    case .global(let action): action.title
    case .shot(let key): key.title
    case .command(_, let title): title
    case .gesture(let gesture, _): String(localized: gesture.fullTitle)
    case .mouse: String(localized: "鼠标按键")
    case .mouseKeys(let button, _): button.display
    case .holdToTalk: String(localized: "按住说话")
    }
  }

  /// 现在的键（nil = 没设 / 清除了）
  var current: HotKey? {
    switch self {
    case .global(let action): action.hotKey
    case .shot(let key): key.key()
    case .command(let id, _): LauncherModel.savedCommandHotKeys()[id]
    case .gesture(_, let key), .mouseKeys(_, let key): key
    case .mouse: nil
    case .holdToTalk(let key): key
    }
  }

  var defaultKey: HotKey? {
    switch self {
    case .global(let action): action.defaultHotKey
    case .shot(let key): key.defaultKey
    case .command, .gesture, .mouse, .mouseKeys, .holdToTalk: nil
    }
  }
}

/// 录制框交给那一行写在下面的话；和别的快捷键撞了时带着「改给这个」要做的事
struct HotKeyNote {
  let text: String
  var reassign: (() -> Void)?
}

/// 那句话（橙字）和「改给这个」：设置里各处的录制框都用它
struct HotKeyNoteText: View {
  let note: HotKeyNote

  var body: some View {
    Text(note.text)
      .foregroundStyle(Color(nsColor: .systemOrange))
      .fixedSize(horizontal: false, vertical: true)
    if let reassign = note.reassign {
      Button("改给这个", action: reassign)
        .buttonStyle(.plain)
        .foregroundStyle(Style.brandInk)
        .pointerStyle(.link)
        .help("清掉原来的，把这个组合设给这一个（↩）")
    }
  }
}

struct HotKeyRecorder: View {
  let target: KeyTarget
  let center: HotKeyCenter
  /// 录制时的提示，显示在那一行下面
  @Binding var message: HotKeyNote?
  /// 设好的组合（UserDefaults 不可观察：这里记一份，save 时改；同步、导入改了偏好后热键中心会 reload，跟着重读）
  @State private var current: HotKey?
  @Environment(SettingsPageSession.self) private var session: SettingsPageSession?
  @State private var recordingID = UUID()
  @State private var monitor: Any?
  /// 录制中按住的修饰键（例如「⌥⇧」）
  @State private var held = ""
  /// 录制中认连按两下修饰键
  @State private var taps = ModifierTaps()

  /// 框的宽（「命令和别名」的表里窄一些）
  var width: CGFloat = 164
  /// 启动器里就地录：一出来就开始录，录着时按 Esc 停下并回去；nil = 设置里的样子（点一下才录，Esc 只取消）
  var onEscape: (() -> Void)?
  static let height: CGFloat = 26

  init(
    target: KeyTarget, center: HotKeyCenter, message: Binding<HotKeyNote?>, width: CGFloat = 164,
    onEscape: (() -> Void)? = nil
  ) {
    self.target = target
    self.center = center
    self.width = width
    self.onEscape = onEscape
    _message = message
    _current = State(initialValue: target.current)
  }

  private var isRecording: Bool { center.recording == target }

  var body: some View {
    HStack(spacing: 2) {
      Button(action: toggle) {
        HStack {
          if isRecording, !held.isEmpty {
            KeyCombo(held)
          } else if !isRecording, let current {
            KeyCombo(current.display)
          } else {
            Text(isRecording ? "按下快捷键…" : "按下快捷键")
              .foregroundStyle(
                isRecording ? AnyShapeStyle(Style.brandInk) : AnyShapeStyle(.tertiary))
          }
          Spacer(minLength: 0)
        }
        .padding(.leading, 6)
        .frame(maxHeight: .infinity)
        .contentShape(.rect)
      }
      .buttonStyle(.plain)
      .accessibilityLabel("\(target.title)的快捷键")
      .accessibilityValue(
        isRecording ? String(localized: "正在录制") : current?.display ?? String(localized: "未设置")
      )
      .accessibilityHint(isRecording ? "按下新的组合，Esc 取消" : "按下后录制新的快捷键")
      if isRecording || current != nil {
        Button(isRecording ? "取消录制" : "清除快捷键", systemImage: "xmark.circle.fill") {
          if isRecording { stop() } else { save(nil) }
        }
        .labelStyle(.iconOnly)
        .buttonStyle(.plain)
        .foregroundStyle(.tertiary)
        .help(isRecording ? "取消录制（Esc）" : "清除")
        .padding(.trailing, 6)
      }
    }
    .font(.system(size: 12))
    .frame(width: width, height: Self.height)
    // 录制中就是拿着焦点：和其它输入框同一个焦点环（Whisker §3「输入框焦点」）
    .modifier(InputBox(isFocused: isRecording))
    .contextMenu {
      Button("恢复默认") { save(target.defaultKey) }
        .disabled(current == target.defaultKey)
      Button("清除") { save(nil) }
        .disabled(current == nil)
    }
    .onChange(of: center.generation) { current = target.current }
    .onChange(of: center.recording) { _, recording in
      // 点了别的录制框：这里停止监听、收掉这一行录错的提示，热键由那一个录完再恢复
      if recording != target, monitor != nil {
        removeMonitor()
        message = nil
      }
    }
    // 设置窗失去键盘（切到别的 App、点了钉图、关窗）就停：不然全局热键一直停着。只看设置窗自己（普通 NSWindow；
    // 浮层、截图遮罩、钉图都是 NSPanel，它们失去 key 不相干）。录制中从菜单栏开截图、key 让给遮罩也不停：
    // 停了会重新注册热键，框选中按别的热键会弹出浮层抢走遮罩的 key；框选完 frozenSelection 把 key 还给设置窗，接着录
    // 启动器里就地录的（onEscape）在 NSPanel 上：固定着的启动器让出 key 时不收起，也要停
    .onReceive(NotificationCenter.default.publisher(for: NSWindow.didResignKeyNotification)) {
      note in
      guard monitor != nil, isRecording, onEscape != nil || !(note.object is NSPanel),
        !OverlayPanel.isSelectingRegion(in: NSApp.windows)
      else { return }
      stop()
    }
    .onAppear { if onEscape != nil { start() } }
    .onDisappear { if monitor != nil { stop() } }
    // 录制被拒（缺修饰键、通用编辑键、重复）只在行下改橙字，VoiceOver 看不到：主动播报
    .onChange(of: message?.text) { _, text in
      if let text { AccessibilityNotification.Announcement(text).post() }
    }
  }

  private func toggle() {
    if isRecording { stop() } else { start() }
  }

  private func start() {
    guard session?.active != false else { return }
    session?.trackRecording(recordingID, stop: stop)
    message = nil
    held = ""
    taps = ModifierTaps()
    center.recording = target
    center.suspend()
    monitor = NSEvent.addLocalMonitorForEvents(matching: [.keyDown, .flagsChanged]) { event in
      // 录制中从菜单栏开了截图框选：按键归遮罩（Esc 取消框选），不录进快捷键
      if event.window is SelectionOverlay { return event }
      MainActor.assumeIsolated { handle(event) }
      return nil
    }
  }

  private func handle(_ event: NSEvent) {
    let flags = event.modifierFlags.intersection([.control, .option, .shift, .command])
    if event.type == .flagsChanged {
      held = Self.symbols(flags)
      if allowsDoubleTap,
        let tap = taps.handle(flags: event.modifierFlags, at: event.timestamp)
      {
        save(HotKey(doubleTap: tap.key))
      }
      return
    }
    taps = ModifierTaps()  // 按了别的键：前面按过的修饰键不算连按的第一下
    // 按住不放的自动连发不算新按的一下（启动器里用 ↩ 打开录制页，那一下连发过来不该报「要带 ⌘」）
    guard !event.isARepeat else { return }
    switch Int(event.keyCode) {
    case kVK_Escape where flags.isEmpty:
      stop()
      onEscape?()
    case kVK_Return where flags.isEmpty && message?.reassign != nil:
      message?.reassign?()
    case kVK_Delete where flags.isEmpty, kVK_ForwardDelete where flags.isEmpty:
      save(nil)
    default:
      // 截图时的键：单个键也行，固定的键、重复的由 save 里的 ShotKey.problem 拒；触控板手势发的键什么都行
      switch target {
      case .shot, .gesture, .mouseKeys:
        return save(HotKey(keyCode: event.keyCode, flags: event.modifierFlags))
      case .global, .command, .mouse, .holdToTalk: break
      }
      if let hotKey = HotKey(event: event) {
        save(hotKey)
      } else {
        // 连按两下只有全局动作认
        message = HotKeyNote(
          text: allowsDoubleTap
            ? String(localized: "要带 ⌘、⌃ 或 ⌥（F1–F20 可以单独用），或者连按两下一个修饰键")
            : String(localized: "要带 ⌘、⌃ 或 ⌥（F1–F20 可以单独用）"))
      }
    }
  }

  private func removeMonitor() {
    session?.forgetRecording(recordingID)
    if let monitor { NSEvent.removeMonitor(monitor) }
    monitor = nil
    held = ""
  }

  private func stop() {
    removeMonitor()
    guard isRecording else { return }
    message = nil
    center.recording = nil
    center.reload()
  }

  /// 存下（nil = 清除）并重新注册；存不了的说一句、接着录
  private func save(_ hotKey: HotKey?) {
    if let hotKey, let problem = problem(with: hotKey) {
      message = problem
      return
    }
    switch target {
    case .global(let action): action.hotKey = hotKey
    case .shot(let key): key.set(hotKey)
    case .command(let id, _): LauncherModel.setCommandHotKey(hotKey, for: id)
    case .gesture(let gesture, _): TrackpadGestureBindings.change(gesture, to: .keys(hotKey))
    case .mouseKeys(let button, _): MouseButtonBindings.change(button, to: .keys(hotKey))
    case .holdToTalk: HoldToTalk.setShortcut(hotKey)
    case .mouse: break
    }
    current = hotKey
    message = nil
    // 别的行正在录（点了这一行的 ⓧ 或右键菜单）：热键先别恢复，等那一行录完 stop 时一起重新注册
    if isRecording { stop() } else { center.reloadUnlessSuspended() }
    message = hint(for: hotKey).map { HotKeyNote(text: $0) }
  }

  /// 录上以后的一句提醒，只给一句：连按两下的撞键 > 会吞字母 > 在密码框里会失效
  private func hint(for hotKey: HotKey?) -> String? {
    switch target {
    case .global, .command:
      hotKey?.doubleTap?.hint ?? hotKey?.swallowHint
        ?? hotKey?.secureInputHint(fallback: HotKeyCenter.secureInputFallbackIsOn)
    // 输密码时它本来就不响应（按住说话在安全输入开着时不工作），不说「加按 ⌃」那句
    case .holdToTalk: hotKey?.swallowHint
    case .shot, .gesture, .mouse, .mouseKeys: nil
    }
  }

  /// 这个组合为什么不能设给它（nil = 能设）。发给前台 App 的（手势、鼠标键）什么都行；截图时的键规矩在 ShotKey.problem；
  /// 不是 private 只为单测；全局动作、命令、按住说话同一套：各 App 通用的编辑键、系统切 App 的键不收，和这三种里别的一起查重
  func problem(with hotKey: HotKey) -> HotKeyNote? {
    switch target {
    case .gesture, .mouse, .mouseKeys: return nil
    case .shot(let key):
      return ShotKey.problem(with: hotKey, for: key).map { text in
        guard let owner = ShotKey.owner(of: hotKey, besides: key) else {
          return HotKeyNote(text: text)
        }
        return taken(hotKey, text) { owner.set(nil) }
      }
    case .global, .command, .holdToTalk: break
    }
    // ⌘C、⌘V 这类各 App 通用的键设成全局热键，会在所有 App 里被吞掉：拒绝，继续录
    if hotKey.isReservedEditKey {
      return HotKeyNote(text: String(localized: "这是各 App 通用的快捷键，设成全局会让它在所有 App 里失效"))
    }
    if hotKey.isSystemSwitcherKey {
      return HotKeyNote(
        text: String(localized: "这是系统切换 App 的快捷键；要让它打开切换窗口，在 设置 › 程序坞预览 里打开「换掉系统的 ⌘Tab」"))
    }
    // 关着的功能的键也算（不是 isActive）：不然它重新打开时两个动作抢同一个组合，后注册的那个失败。没添加的插件没存过的默认键
    // 不算（checkedForDuplicates）：看不见也清不掉，添加时默认键让给这里存下的
    if let other = HotKeyAction.allCases.first(where: {
      .global($0) != target && $0.checkedForDuplicates() && $0.hotKey == hotKey
    }) {
      let feature = other.feature?.title ?? String(localized: "它", comment: "快捷键重复：那个动作所属的功能")
      let text =
        other.isActive
        ? String(localized: "和「\(other.title)」重复")
        : String(localized: "和「\(other.title)」重复（\(feature)已关闭）")
      // 启动器的键换走了就没有键能打开它
      guard other != .launcher else { return HotKeyNote(text: text) }
      return taken(hotKey, text) { other.hotKey = nil }
    }
    // 和启动器里设过键的命令、App 这些重复（第三轮 D1）
    if let id = commandOwner(of: hotKey) {
      return taken(hotKey, String(localized: "和启动器里的「\(LauncherModel.commandTitle(id))」重复")) {
        LauncherModel.setCommandHotKey(nil, for: id)
      }
    }
    if hotKey == HoldToTalk.claimedShortcut(), !isHoldToTalk {
      return taken(hotKey, String(localized: "和转文字的「按住说话」重复")) { HoldToTalk.setShortcut(nil) }
    }
    return nil
  }

  private var allowsDoubleTap: Bool { if case .global = target { true } else { false } }

  private var isHoldToTalk: Bool { if case .holdToTalk = target { true } else { false } }

  /// 撞了键的那句话，带上「改给这个」：清掉对方的，再照常存（还有别的撞着就接着说下一个）
  private func taken(_ hotKey: HotKey, _ text: String, clear: @escaping () -> Void) -> HotKeyNote {
    HotKeyNote(text: text) {
      clear()
      save(hotKey)
    }
  }

  /// 启动器里哪一条用了这个组合（编号）：这台 Mac 上没有的那条不算（第 4 批评审：没有那一行、清不掉，会一直挡着）
  private func commandOwner(of hotKey: HotKey) -> String? {
    var own: String?
    if case .command(let id, _) = target { own = id }
    return LauncherModel.savedCommandHotKeys()
      .first { $0.key != own && $0.value == hotKey && center.knowsCommand($0.key) }?.key
  }

  /// 修饰键按系统菜单的顺序：⌃⌥⇧⌘
  private static func symbols(_ flags: NSEvent.ModifierFlags) -> String {
    [(NSEvent.ModifierFlags.control, "⌃"), (.option, "⌥"), (.shift, "⇧"), (.command, "⌘")]
      .filter { flags.contains($0.0) }.map(\.1).joined()
  }
}
