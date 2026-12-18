// 设置 › 快捷键「鼠标按键」一节（issue #92，2026-12-13 拍板「全部按推荐」；行为在 Shell/MouseButtons.swift）：一行一颗键，
// 右边弹出菜单选做什么（同触控板手势那份菜单：快捷键页那几节动作、「系统」（发送快捷键和几个系统动作，2026-12-18 加）、启动器
// 命令）；选了「发送快捷键」菜单左边出一个录制框（KeyTarget.mouseKeys，同触控板手势）。中键、侧键 4、侧键 5 三行一直在，
// 别的键（第 6 颗起、带 ⌘⌥⌃⇧ 的）点「添加别的键…」后在这扇窗口里按一下：按的是已经有的那一行就描一圈，键盘按键（鼠标驱动把
// 那颗键改成了键盘组合）说一句去上面录。录的时候全局热键和鼠标键的拦截都停着（KeyTarget.mouse，同录制框）。
// 不带修饰键的中键设了东西，那一行下面提醒一句（浏览器开新标签、按住平移）。没有「辅助功能」授权、授权有却接不住、别的改鼠标
// 按键的工具在运行时，最上面一行橙字。设成「不设」= 删掉这一行写的（三行固定的照旧在）。
// 文件末尾的 MouseButtonsLink：平滑滚动、键位映射两页上指到这一节的「鼠标按键 ›」（2026-12-18 可发现性）。

import AppKit
import Carbon.HIToolbox
import SwiftUI

struct MouseButtonsSection: View {
  let center: HotKeyCenter
  /// 启动器的脚本（列脚本命令；nil = 只列内置的命令）
  let library: ScriptLibrary?
  /// 运行着的那一份（拦截建没建起来、要不要授权）；nil = 截图自检
  let mouse: MouseButtons?
  /// 截图自检摆好的：拦截的状态、在运行的别的工具
  var fixedStatus: MouseButtons.Status? = nil
  var fixedOthers: [String]? = nil

  @AppStorage(Prefs.mouseButtonBindings) private var text = ""
  @AppStorage(Prefs.launcherScripts) private var scriptsOn = true
  @AppStorage(Prefs.launcherCommandAliases) private var aliasesText = ""
  @AppStorage(Prefs.launcherCommandsOff) private var offText = ""
  @AppStorage private var launcherOn: Bool
  /// 刚按出来、还没选做什么的那颗键（选了才写进偏好）
  @State private var pending: MouseButton?
  /// 按的是已经有的那一行：描一圈两秒
  @State private var flash: MouseButton?
  @Environment(SettingsPageSession.self) private var session: SettingsPageSession?
  @State private var recordingID = UUID()
  @State private var monitor: Any?
  /// 录的时候按了键盘：那一行下面说一句
  @State private var message: String?
  /// 别的改鼠标按键的工具：出现时、设置窗当 key 时现读
  @State private var running: [String] = []

  init(
    center: HotKeyCenter, library: ScriptLibrary?, mouse: MouseButtons?,
    fixedStatus: MouseButtons.Status? = nil, fixedOthers: [String]? = nil
  ) {
    self.center = center
    self.library = library
    self.mouse = mouse
    self.fixedStatus = fixedStatus
    self.fixedOthers = fixedOthers
    _launcherOn = AppStorage(wrappedValue: Feature.launcher.defaultOn, Feature.launcher.prefsKey)
  }

  /// 一直列着的三行：中键、侧键 4、侧键 5（不带修饰键）
  static let fixedRows = [3, 4, 5].compactMap { MouseButton(number: $0) }

  static let middleHint: LocalizedStringResource =
    "中键原来在浏览器里开新标签、在一些 App 里按住平移；要保留的 App 加进下面的「在这些 App 里停用」"

  private var isCapturing: Bool { center.recording == .mouse }

  var body: some View {
    let bindings = MouseButtonBindings(text: text)
    let commands = TrackpadGesturesTab.runnableCommands(
      launcherOn: launcherOn, scripts: scriptsOn ? library?.scripts ?? [] : [],
      aliasesText: aliasesText, offText: offText)
    Section {
      if let warning = Self.warning(
        status: fixedStatus ?? mouse?.status ?? .off, others: fixedOthers ?? running,
        bound: !bindings.buttons.isEmpty)
      {
        VStack(alignment: .leading, spacing: 4) {
          Text(verbatim: warning)
            .foregroundStyle(Color(nsColor: .systemOrange))
            .fixedSize(horizontal: false, vertical: true)
          if (fixedStatus ?? mouse?.status) == .needsPermission {
            Button("去授权") { Permissions.grant(.accessibility) }
              .buttonStyle(.plain)
              .foregroundStyle(Style.brandInk)
              .pointerStyle(.link)
          }
        }
        .font(.subheadline)
      }
      ForEach(Self.rows(bindings: bindings, pending: pending), id: \.self) { button in
        row(button, bindings, commands)
          .demoHover(HotkeysDemoScene.mouse(button))
      }
      captureRow
        .demoHover(HotkeysDemoScene.mouse(Self.fixedRows[0]))
    } header: {
      InfoHeader(
        "鼠标按键",
        info:
          "给中键、侧键设一个动作，按一下就做，键盘快捷键照样能用；也能发一个快捷键给前台 App（比如 ⌃→ 切到右边的桌面），或者做系统动作。设了的键在所有 App 里都归 Kitty；要在某个 App 里保持原样，把它加进下面的「在这些 App 里停用」。左右键不能设。要「辅助功能」授权。"
      )
      .settingsAnchor(.hotkeysMouse)
    }
    .onAppear {
      guard session?.active != false else { return }
      running = MouseButtons.runningOtherTools()
      // 脚本库还没读过的话菜单里没有脚本命令、绑着的显示「现在用不了」（同触控板手势页）
      if scriptsOn, library?.isLoaded == false { library?.refresh() }
    }
    .onSettingsBecameKey { running = MouseButtons.runningOtherTools() }
    // 设置窗失去键盘（切到别的 App、关窗）就停：不然全局热键一直停着（同录制框；录的时候从菜单栏开截图、key 让给遮罩不停，
    // 停了会重新注册热键、框选中按热键会弹出浮层抢走遮罩的 key）
    .onReceive(NotificationCenter.default.publisher(for: NSWindow.didResignKeyNotification)) {
      note in
      guard monitor != nil, isCapturing, !(note.object is NSPanel),
        !OverlayPanel.isSelectingRegion(in: NSApp.windows)
      else { return }
      stop()
    }
    .onChange(of: center.recording) { _, recording in
      // 点了别的录制框：这里停止监听，热键由那一个录完再恢复
      if recording != .mouse, monitor != nil { removeMonitor() }
    }
    .onDisappear { if monitor != nil { stop() } }
  }

  /// 列哪几行：固定的三行、设了的、刚按出来的，按键号排
  static func rows(bindings: MouseButtonBindings, pending: MouseButton?) -> [MouseButton] {
    Array(Set(fixedRows + bindings.buttons + (pending.map { [$0] } ?? []))).sorted()
  }

  /// 最上面那一行橙字（纯函数，配单测）：设了键才说授权的事；别的工具在运行就说一句（名字是那个 App 自己的）
  static func warning(status: MouseButtons.Status, others: [String], bound: Bool) -> String? {
    var lines: [String] = []
    if bound, status == .needsPermission {
      lines.append(String(localized: "鼠标按键要「辅助功能」授权"))
    }
    if status == .failed {
      lines.append(
        String(
          localized: "授权显示给了，却接不住鼠标键：到 系统设置 › \(Permissions.privacyPane) › 辅助功能 里把它关掉再打开。"))
    }
    if bound, !others.isEmpty {
      let names = others.joined(
        separator: String(
          localized: "list.quoted", defaultValue: "」「", comment: "「A」「B」这样一串名字里两个名字之间的那一段"))
      lines.append(
        String(localized: "「\(names)」也在处理鼠标按键：同一颗键两边都设了的话只有一边生效，用这里的就把那边的这颗键留空。"))
    }
    return lines.isEmpty ? nil : lines.joined(separator: "\n")
  }

  private func row(
    _ button: MouseButton, _ bindings: MouseButtonBindings,
    _ commands: [LauncherCommandsSection.Row]
  ) -> some View {
    let target = bindings[button]
    return HStack(spacing: 10) {
      VStack(alignment: .leading, spacing: 4) {
        KeyCombo(button.display)
        if button.number == 3, button.modifiers == 0, target != nil {
          Text(plain: Self.middleHint)
            .font(.subheadline)
            .foregroundStyle(.secondary)
            .fixedSize(horizontal: false, vertical: true)
        }
      }
      Spacer(minLength: 8)
      if case .keys(let key) = target {
        HotKeyRecorder(
          target: .mouseKeys(button, key), center: center, message: .constant(nil), width: 120)
      }
      Picker(selection: binding(button, bindings)) {
        TargetMenuItems(current: target, commands: commands, none: "不设")
      } label: {
        Text(verbatim: button.display)
      }
      .labelsHidden()
      .fixedSize()
    }
    .settingsHighlight(flash == button)
  }

  /// 选了一项：从偏好现读再改（同触控板手势页）；刚按出来的那颗选了才写。「发送快捷键」在菜单里只有一项（keys(nil)）：
  /// 录好的组合在菜单左边的录制框里，再选一次这一项不清掉它
  private func binding(_ button: MouseButton, _ bindings: MouseButtonBindings)
    -> Binding<TrackpadGestureTarget?>
  {
    Binding {
      if case .keys = bindings[button] { return .keys(nil) }
      return bindings[button]
    } set: { target in
      if pending == button { pending = nil }
      var fresh = MouseButtonBindings(text: text)
      if target == .keys(nil), case .keys = fresh[button] { return }
      fresh[button] = target
      text = fresh.text
    }
  }

  private var captureRow: some View {
    VStack(alignment: .leading, spacing: 2) {
      HStack {
        if isCapturing {
          Text("指针放在这扇窗口里，按一下要加的鼠标键（可以同时按住 ⌘ ⌥ ⌃ ⇧）")
            .foregroundStyle(Style.brandInk)
            .fixedSize(horizontal: false, vertical: true)
          Spacer(minLength: 8)
          Button("取消", action: stop)
        } else {
          Button("添加别的键…", systemImage: "plus", action: start)
            .buttonStyle(.plain)
            .foregroundStyle(Style.brandInk)
            .pointerStyle(.link)
          Spacer(minLength: 0)
        }
      }
      if let message {
        Text(verbatim: message)
          .font(.subheadline)
          .foregroundStyle(Color(nsColor: .systemOrange))
          .fixedSize(horizontal: false, vertical: true)
      }
    }
    .onChange(of: message) { _, text in
      if let text { AccessibilityNotification.Announcement(text).post() }
    }
  }

  private func start() {
    guard session?.active != false else { return }
    session?.trackRecording(recordingID, stop: stop)
    message = nil
    center.recording = .mouse
    center.suspend()
    monitor = NSEvent.addLocalMonitorForEvents(matching: [.otherMouseDown, .keyDown]) { event in
      // 录的时候从菜单栏开了截图框选：按键归遮罩（同录制框）
      if event.window is SelectionOverlay { return event }
      let type = event.type
      let keyCode = event.keyCode
      let flags = event.modifierFlags
      let cg = event.cgEvent
      let button = cg.flatMap {
        MouseButton(buttonNumber: $0.getIntegerValueField(.mouseEventButtonNumber), flags: $0.flags)
      }
      let taken = MainActor.assumeIsolated {
        handle(type: type, keyCode: keyCode, flags: flags, button: button)
      }
      return taken ? nil : event
    }
  }

  /// 录的时候来了一下：鼠标键收下；Esc 取消；别的键盘按键说一句（鼠标驱动把那颗键改成了键盘组合）
  /// true = 收下了（不再往下派）
  private func handle(
    type: NSEvent.EventType, keyCode: UInt16, flags: NSEvent.ModifierFlags, button: MouseButton?
  ) -> Bool {
    if type == .keyDown {
      let key = HotKey(keyCode: keyCode, flags: flags)
      if Int(keyCode) == kVK_Escape, key.modifiers == 0 {
        stop()
      } else {
        message = String(
          localized:
            "这一下是键盘按键 \(key.display)：鼠标的驱动把这颗键改成了键盘组合，到上面对应的动作那一行直接录它")
      }
      return true
    }
    guard let button else { return false }
    message = nil
    let bindings = MouseButtonBindings(text: text)
    if Self.rows(bindings: bindings, pending: pending).contains(button) {
      flash = button
      Task {
        try? await Task.sleep(for: .seconds(2))
        if flash == button { flash = nil }
      }
    } else {
      pending = button
    }
    stop()
    return true
  }

  private func removeMonitor() {
    session?.forgetRecording(recordingID)
    if let monitor { NSEvent.removeMonitor(monitor) }
    monitor = nil
  }

  private func stop() {
    removeMonitor()
    guard isCapturing else { return }
    center.recording = nil
    center.reload()
  }
}

/// 平滑滚动、键位映射两页上的「鼠标按键 ›」（2026-12-18 可发现性，mac-native §1「让已有的功能找得到」：装了平滑滚动的人
/// 想给侧键设动作，找到键位映射那边要填 HID 编号、卡住了）：行尾写设了几颗，点了跳到快捷键页这一节、描一圈。
/// 设和录只在快捷键页（同 HotKeysLink）
struct MouseButtonsLink: View {
  @AppStorage(Prefs.mouseButtonBindings) private var text = ""
  @Environment(SettingsNavigation.self) private var navigation: SettingsNavigation?

  var body: some View {
    let count = MouseButtonBindings(text: text).buttons.count
    let value: LocalizedStringResource = count == 0 ? "未设置" : "设了 \(count) 颗"
    SettingsPushRow(
      title: "鼠标按键", symbol: "computermouse.fill", color: SettingsPage.hotkeys.color,
      detail: "给中键、侧键设个动作；别的键按一下就录下，不用填编号", value: value
    ) {
      navigation?.open(.hotkeysMouse)
    }
  }
}
