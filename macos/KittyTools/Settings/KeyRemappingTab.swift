// 设置 › 键位映射。选择键盘后编辑它的系统映射规则。
// 演示（2026-12-18 改右侧窗格）：设置窗右边一栏画一把键盘，换掉的键和它换成的键（KeyRemappingPane.swift，骨架 SettingsDemoPane.swift）；
// 停在「键盘」那一行画一个例子，停在一条规则上、选好了的那一对的「添加映射」上画那一对；窗口窄了窗格收起，页头退回一条
// （SettingsPaneStrip）。插件介绍页也由窗格画。
// 规则下面一行「鼠标按键 ›」指到 快捷键 › 鼠标按键（鼠标键在那边按一下就录，不用填 HID 编号，2026-12-18 可发现性）。

import SwiftUI

struct KeyRemappingTab: View {
  let remapping: KeyRemapping
  @State private var keyboardID: String?
  @State private var source: UInt64?
  @State private var target: UInt64?
  @State private var customSource = ""
  @State private var customTarget = ""

  private var keyboard: RemapKeyboard? { remapping.keyboards.first { $0.id == keyboardID } }
  private var saved: [RemapRule] { keyboard.map(remapping.rules(for:)) ?? [] }
  private var from: UInt64? { source == 0 ? HIDKey.customID(customSource) : source }
  private var to: UInt64? { target == 0 ? HIDKey.customID(customTarget) : target }
  /// 选好了的一对（还没添加时窗格也照它画）
  private var pending: RemapRule? {
    guard let from, let to, from != to else { return nil }
    return RemapRule(source: from, target: to)
  }

  var body: some View {
    VStack(spacing: 0) {
      // 演示在右边的窗格里；窗格收着时页头这一条（同一张卡横着摆）
      SettingsPaneStrip(page: .keyRemapping)
      form
    }
    .onAppear { remapping.refresh(recheck: true) }
    .onSettingsBecameKey { remapping.refresh(recheck: true) }
  }

  private var form: some View {
    Form {
      Section {
        Picker("键盘", selection: $keyboardID) {
          Text("选择键盘").tag(nil as String?)
          ForEach(remapping.keyboards) { keyboard in
            if remapping.connected.contains(where: { $0.id == keyboard.id }) {
              Text(verbatim: keyboard.name).tag(keyboard.id)
            } else {
              Text("\(keyboard.name)（未连接）").tag(keyboard.id)
            }
          }
        }
        // 窗格里画一个例子（Caps Lock → Esc）；停在下面一条规则上画那一条
        .settingsAnchor(.keyRemappingKeyboard)

        if let problem = remapping.configProblem {
          Text(verbatim: problem).foregroundStyle(.secondary)
        }
        if let keyboardID, let problem = remapping.problems[keyboardID] {
          LabeledContent {
            if problem.needsInputMonitoring {
              Button("打开输入监听设置") { Permissions.Kind.inputMonitoring.openSettings() }
            }
          } label: {
            Text(verbatim: problem.message)
          }
        }
      }
      if let keyboard {
        rules(for: keyboard)
      }
      // 鼠标的中键、侧键不在这里映射（要填 HID 编号）：指到快捷键页按一下就录（2026-12-18 可发现性）
      Section { MouseButtonsLink() }
      PluginAboutSection(plugin: .keyRemapping)
    }
    .formStyle(.grouped)
    .settingsScrollTarget()
  }

  private func rules(for keyboard: RemapKeyboard) -> some View {
    let saved = remapping.rules(for: keyboard)
    let updatesExisting = saved.contains { $0.source == from }
    return Section {
      ForEach(saved) { rule in
        LabeledContent {
          Button {
            remapping.remove(rule, from: keyboard)
          } label: {
            Image(systemName: "minus.circle")
          }
          .accessibilityLabel(Text("移除映射"))
        } label: {
          Text(verbatim: "\(HIDKey.title(rule.source)) → \(HIDKey.title(rule.target))")
        }
        .paneRow(
          .keyRemappingKeyboard,
          detail: KeyRemappingPane.detail(source: rule.source, target: rule.target))
      }
      keyPicker("源键", hint: "在选的键盘上按的那个键", selection: $source, custom: $customSource)
      keyPicker(
        "目标键", hint: "按源键时 Mac 收到的键", selection: $target, custom: $customTarget, isTarget: true)
      Button(updatesExisting ? "更新映射" : "添加映射") {
        if let pending { remapping.save(pending, for: keyboard) }
      }
      .disabled(pending == nil)
      // 选好了还没添加的那一对：窗格里照它画
      .paneRow(
        .keyRemappingKeyboard,
        detail: pending.map { KeyRemappingPane.detail(source: $0.source, target: $0.target) } ?? "")
    } header: {
      Text("映射规则")
    }
  }

  @ViewBuilder private func keyPicker(
    _ title: LocalizedStringKey, hint: LocalizedStringKey, selection: Binding<UInt64?>,
    custom: Binding<String>, isTarget: Bool = false
  ) -> some View {
    Picker(title, selection: selection) {
      Text("选择键位").tag(nil as UInt64?)
      Section("功能键") { keyOptions(HIDKey.functionKeys) }
      Section("修饰键") { keyOptions(HIDKey.modifiers) }
      Section("字母、数字和符号") { keyOptions(HIDKey.typing) }
      Section("导航键") { keyOptions(HIDKey.navigation) }
      Section("数字小键盘") { keyOptions(HIDKey.keypad) }
      Section("媒体键") { keyOptions(HIDKey.media) }
      // 系统功能键（C3）只当目标键：键盘上本来没有这样的物理键
      if isTarget { Section("系统功能") { keyOptions(HIDKey.system) } }
      Text("自定义 HID 用法").tag(UInt64(0))
    }
    .accessibilityHint(Text(hint))
    if selection.wrappedValue == 0 {
      TextField("HID 用法编号", text: custom, prompt: Text(verbatim: "0x700000073"))
      if !custom.wrappedValue.isEmpty, HIDKey.customID(custom.wrappedValue) == nil {
        Text("请输入有效的十六进制 HID 用法编号").foregroundStyle(.secondary)
      }
    }
  }

  private func keyOptions(_ keys: [HIDKey]) -> some View {
    ForEach(keys) { key in
      Text(verbatim: key.title).tag(key.id)
    }
  }
}
