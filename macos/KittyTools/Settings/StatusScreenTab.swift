// 设置 › 状态屏（PLAN §10「状态屏」Z11，排在「录制」后面）：状态列表（行 = 表情的静止画面 / 标题 / 一行摘要，
// 拖动排序，标题右边「+」加、详情页 / 右键 / ⌫ 删，单击一行推进到 StatusPresetDetail 编辑——和翻译服务、网页搜索同一套 OrderedList 交互）、
// 「按快捷键直接进入排在最前面的状态」开关（默认关：按快捷键先出一排预览卡片，StatusPicker.swift）、
// 「告示上的动画」总开关（Z18a，默认开）、
// 「有人碰键盘或鼠标时显示怎么退出」开关、退出密码（4–8 位数字，存钥匙串，Passcode.swift；2026-10-11 用户要求）、
// 怎么退出和「它不是安全措施」的说明；「权限」（辅助功能，进入时拦住键盘鼠标要它；缺的时候排到最上面，插件页改版 C2）和最后
// 「关于这个插件」（后台、同步、移除）。页头画在自己的 NavigationStack 里，推进时一起换掉。列表直接读写偏好里的 JSON（Prefs.statusScreenPresets）：菜单栏、启动器每次现读，改了就跟上。
// 页头下面钉着一块演示（2026-12-17「设置的演示」第 8 批，StatusScreenDemo）：打开先演一遍「进入一个状态」，停在状态列表、
// 「按快捷键直接进入」、动画、自动下载表情、怎么退出、退出提示那几行演那一段，改了演一遍。
// 这一页没有「进入」「试一下」这类按钮：进入会拦住键盘鼠标，只从菜单栏、启动器、全局快捷键进。
// 界面里不写「锁」字（定位是告示加防误触，mac-overlay-panel §11）。

import SwiftUI

struct StatusScreenTab: View {
  /// 截图自检传一份固定的列表：只画，不读不写偏好。正常使用是 nil = 偏好里那份
  var fixed: [StatusPreset]?
  /// 截图自检摆「已经设了退出密码」的样子（只在 fixed 不为 nil 时看它：那时不读不写钥匙串）
  var fixedPasscode = false
  /// 直接读写偏好里的 JSON，不留一份拷贝（同 LauncherTab：设置窗常驻，别处改了偏好——比如导入——拷贝会过期）
  @AppStorage(Prefs.statusScreenPresets) private var data: Data?
  @AppStorage(Prefs.statusScreenExitHint) private var exitHint = true
  @AppStorage(Prefs.statusScreenHotKeyEntersFirst) private var entersFirst = false
  @AppStorage(Prefs.statusScreenAnimations) private var animations = true
  @AppStorage(Prefs.emojiPackDownloads) private var downloads = true
  /// 页头下面那块演示演哪一段（「设置的演示」第 8 批）
  @State private var demo = StatusDemoFocus()
  /// 推进的详情页在 navigation.path（主菜单「返回」也要读写它）
  @Environment(SettingsNavigation.self) private var navigation
  /// 列表里用键盘选中的一条（「−」和 ⌫ 删它；鼠标单击直接推进，不留选中）
  @State private var selection: String?
  /// 设置窗重新当 key 时 +1：「权限」组重查（插件页改版 C2）
  @State private var accessChecks = 0
  /// 截图自检（给了 fixed）不查宿主的授权，按给了画
  private var fixedAccess: ((Permissions.Kind) -> Bool?)? { fixed == nil ? nil : { _ in true } }
  /// 等确认删除的状态（自己加的、改过的）
  @State private var removing: String?
  /// 钥匙串里有没有退出密码（这一页出现时读一次，设置 / 移除之后以读回来的为准）
  @State private var hasPasscode = false
  /// 正在填的退出密码和再输的那一遍
  @State private var passcode = ""
  @State private var confirmation = ""

  /// 「状态」组标题的 ⓘ：快捷键直接进入的 / 先选的（别写成三元式：抽字会漏）
  private var listInfo: LocalizedStringResource {
    if entersFirst {
      return "拖动调整顺序，点一行编辑。排在最前面的状态就是全局快捷键进入的那个。至少留一个；删掉的自带状态可以从「+」里恢复。"
    }
    return "拖动调整顺序，点一行编辑。按全局快捷键选状态时，卡片也按这个顺序排。至少留一个；删掉的自带状态可以从「+」里恢复。"
  }

  var body: some View {
    NavigationStack(path: Bindable(navigation).path) {
      VStack(spacing: 0) {
        PageHeader(page: .statusScreen)
        StatusScreenDemo(presets: presets)
          .padding(.horizontal, 20)
          .padding(.top, 10)
          .gatedPreview(by: .statusScreen)
        form
      }
      .environment(demo)
      .onAppear { demo.play([.list]) }
      // 改了一行：不停在那一行上时也演一遍
      .onChange(of: entersFirst) { demo.changed(.entersFirst) }
      .onChange(of: animations) { demo.changed(.animations) }
      .onChange(of: exitHint) { demo.changed(.exitHint) }
      .onChange(of: downloads) { demo.changed(.emojiDownloads) }
      .navigationTitle(SettingsPage.statusScreen.title)
      .navigationDestination(for: String.self) { id in
        Group { StatusPresetDetail(id: id, fixed: fixed) }
      }
    }
    // 详情页的图标格子一次要画 16 张静止画面：趁这一页开着先在主线程外解好
    .task {
      if fixed == nil { hasPasscode = Passcode.load() != nil }
      await StatusEmoji.warmStills()
    }
    .confirmationDialog(
      "删除「\(presets.first { $0.id == removing }?.displayTitle ?? "")」？",
      isPresented: Binding {
        removing != nil
      } set: {
        if !$0 { removing = nil }
      }
    ) {
      Button("删除", role: .destructive) {
        if let removing { delete(removing) }
      }
    } message: {
      Text(StatusPresetDetail.deleteMessage)
    }
  }

  private var form: some View {
    let list = presets
    let isFull = list.count >= StatusPreset.maxCount
    // 关着时（Feature）变灰
    return Form {
      PluginPermissionSection(
        plugin: .statusScreen, at: .top, checks: accessChecks, granted: fixedAccess)
      Group {
        Section {
          presetList(list)
            .demoHover(StatusDemoScene.list)
        } header: {
          InfoHeader("状态", info: listInfo)
            .demoHover(StatusDemoScene.list)
            .settingsAnchor(.statusList)
            .listEditing {
              ListEditBar {
                addMenu(list, isFull: isFull)
              }
            }
        } footer: {
          // 满了是状态，照旧写在页脚
          if isFull { SectionFootnote("最多 \(StatusPreset.maxCount) 个，已经满了，删掉一个才能再加。") }
        }
        Section {
          Toggle(isOn: $entersFirst) {
            Text("按快捷键直接进入排在最前面的状态")
            Text("关着时，按快捷键先出一排预览卡片，选一个再进")
          }
          .demoHover(StatusDemoScene.entersFirst)
          .settingsAnchor(.statusEntersFirst)
        } header: {
          InfoHeader("进入", info: "快捷键在 设置 › 快捷键 里设置，默认没有。在菜单栏、启动器里选一个状态，都是直接进入。")
        }
        Section {
          SettingRow(
            title: "告示上的动画", subtitle: "关掉后表情不动、不做出场",
            info: "屏幕边上也不冒眼睛；标题照样晃一下。系统设置里打开了「减弱动态效果」时，这些动画都不做，标题也不晃。"
          ) {
            Toggle("告示上的动画", isOn: $animations)
              .toggleStyle(.accentSwitch)
          }
          .demoHover(StatusDemoScene.animations)
          .settingsAnchor(.statusAnimations)
          EmojiPackToggle()
            .demoHover(StatusDemoScene.emojiDownloads)
            .settingsAnchor(.statusEmojiDownloads)
        } header: {
          Text("动画")
        }
        Section {
          LabeledContent {
            ShortcutsButton()
          } label: {
            Text("怎么退出")
            Text(
              "按住 Esc 两秒；或者动一下鼠标，再用鼠标按住屏幕底部出现的提示两秒（不遮屏的按住顶上的胶囊，或点菜单栏图标里的「退出」）。到了自动结束的时间、解锁电脑回来时，也会结束。"
            )
          }
          .demoHover(StatusDemoScene.exit)
          .settingsAnchor(.statusExit)
          Toggle(isOn: $exitHint) {
            Text("有人碰键盘或鼠标时显示怎么退出")
            Text("关掉后屏幕上不再提示，只能按住 Esc 两秒退出；键盘上没有 Esc 键的别关")
          }
          .demoHover(StatusDemoScene.exitHint)
          .settingsAnchor(.statusExitHint)
          passcodeRow
        } header: {
          InfoHeader(
            LocalizedStringResource(
              "statusScreen.exitSection", defaultValue: "退出",
              comment: "设置 › 状态屏：怎么退出状态屏那一节（不是退出 App）"),
            info:
              "没设退出密码时照着提示谁都能退出，设了也拦不住电源键、触控 ID 键和合盖。要防别人动电脑，进入之后再锁定屏幕（按一下触控 ID 键）：电脑照样不睡，回来解锁就结束——忘了退出密码也这样出来。"
          )
        } footer: {
          SectionFootnote("状态屏是告示加防误触，不是安全措施。")
        }
      }
      .gated(by: .statusScreen)
      PluginPermissionSection(
        plugin: .statusScreen, at: .bottom, checks: accessChecks, granted: fixedAccess)
      PluginAboutSection(plugin: .statusScreen)
    }
    .formStyle(.grouped)
    .settingsScrollTarget()
    // 从系统设置授权回来，「权限」组重查（插件页改版 C2）
    .onSettingsBecameKey { accessChecks += 1 }
  }

  // MARK: 退出密码

  /// 没设：一个密码框，开始填了再出「再输一次」和「设置」（填的是圆点，输错一位自己看不出来，所以要两遍）；
  /// 设了：只说已设置，给「移除」——要换就移除了重设。改它不用先输旧密码：能打开设置的人本来就在用这台电脑
  private var passcodeRow: some View {
    let isSet = fixed == nil ? hasPasscode : fixedPasscode
    let problem = Passcode.problem(passcode, confirmation: confirmation)
    return LabeledContent {
      if isSet {
        Button("移除") { setPasscode(nil) }
      } else {
        HStack(spacing: 8) {
          SecureField("退出密码", text: $passcode, prompt: Text("4–8 位数字"))
            .frame(width: 96)
          if !passcode.isEmpty {
            SecureField("再输一次", text: $confirmation, prompt: Text("再输一次"))
              .frame(width: 96)
              .onSubmit { if problem == nil { setPasscode(passcode) } }
            // 同字不同义（页名「设置」是 Settings）：显式 key，英文是 Set（第五轮体检 U3③）
            Button(
              LocalizedStringResource(
                "statusScreen.setPasscode", defaultValue: "设置",
                comment: "设置 › 状态屏：确认设定退出密码的按钮（动词：设定）")
            ) { setPasscode(passcode) }
            .disabled(problem != nil)
          }
        }
        .labelsHidden()
        .textFieldStyle(.roundedBorder)
      }
    } label: {
      Text("退出密码")
      Text(
        isSet
          ? String(localized: "已设置。按住满两秒之后，还要输入它才能退出。")
          : passcode.isEmpty
            ? String(localized: "设了之后，按住满两秒还要输入这个密码才能退出")
            : problem ?? String(localized: "两遍一样，可以设置了"))
    }
  }

  /// 存进钥匙串（nil = 移除）。有没有设以读回来的为准：万一没写成，页面上不会假装设好了
  private func setPasscode(_ text: String?) {
    guard fixed == nil else { return }
    Passcode.save(text)
    hasPasscode = Passcode.load() != nil
    (passcode, confirmation) = ("", "")
  }

  // MARK: 状态列表

  /// 单击一行推进详情页，↑↓ 选中（给「−」和 ⌫ 用）、↩ 推进，拖动排序（和翻译服务、网页搜索列表同一套）
  private func presetList(_ list: [StatusPreset]) -> some View {
    List(selection: OrderedList.selection($selection, open: open)) {
      ForEach(list) { preset in
        PresetListRow(
          preset: preset, open: { open(preset.id) },
          move: { presets = StatusPreset.moving(preset.id, by: $0, in: presets) }
        )
        .tag(preset.id)
      }
      .onMove { from, to in
        var list = presets
        list.move(fromOffsets: from, toOffset: to)
        presets = list
      }
    }
    .listStyle(.plain)
    .scrollContentBackground(.hidden)
    .orderedListFrame(rows: list.count)
    .contextMenu(forSelectionType: String.self) { ids in
      if let id = ids.first, let preset = list.first(where: { $0.id == id }) {
        Button("编辑…") { open(id) }
        Divider()
        Button("上移") { presets = StatusPreset.moving(id, by: -1, in: presets) }
          .disabled(id == list.first?.id)
        Button("下移") { presets = StatusPreset.moving(id, by: 1, in: presets) }
          .disabled(id == list.last?.id)
        Divider()
        Button(preset.isPristine ? "删除" : "删除…", role: .destructive) { remove(id) }
          .disabled(list.count <= 1)
      }
    } primaryAction: { ids in
      if let id = ids.first { open(id) }
    }
    .onDeleteCommand(perform: removeSelected)
  }

  /// 「+」：新建一个（加到末尾、直接推进详情页改），或把删掉的自带状态补回来；满 20 个时整个置灰（原因写在列表下面）
  private func addMenu(_ list: [StatusPreset], isFull: Bool) -> some View {
    Menu {
      Button("新状态") {
        let preset = StatusPreset.new()
        presets = StatusPreset.adding(preset, to: presets)
        open(preset.id)
      }
      Divider()
      Button("恢复自带的状态") { presets = StatusPreset.restoringBuiltIns(in: presets) }
        .disabled(StatusPreset.missingBuiltIns(in: list).isEmpty)
    } label: {
      Image(systemName: "plus")
    }
    .menuStyle(.borderlessButton)
    .menuIndicator(.hidden)
    .disabled(isFull)
    .accessibilityLabel("添加状态")
    .help(isFull ? "最多 \(StatusPreset.maxCount) 个状态" : "添加状态")
  }

  private var presets: [StatusPreset] {
    get { fixed ?? StatusPreset.decode(data) }
    nonmutating set { if fixed == nil { data = StatusPreset.encoded(newValue) } }
  }

  /// 推进详情页并清掉选中（同 LauncherTab.open）
  private func open(_ id: String) {
    selection = nil
    navigation.path = [id]
  }

  /// 「−」、⌫、右键「删除」：只剩一个时不删；和自带的一模一样的直接删（「+」里能恢复），自己加的、改过的先确认
  private func remove(_ id: String) {
    let list = presets
    guard list.count > 1, let preset = list.first(where: { $0.id == id }) else { return }
    if preset.isPristine { delete(id) } else { removing = id }
  }

  private func delete(_ id: String) {
    presets = StatusPreset.removing(id, from: presets)
    if selection == id { selection = nil }
  }

  private func removeSelected() {
    if let selection { remove(selection) }
  }
}

/// 一个状态：图标（表情的静止画面；没选的是家族色块里「只有字」的符号）、标题 + 摘要（样式 · 电源 · 自动结束）、
/// ›（只是提示能推进，点整行都推进）
private struct PresetListRow: View {
  let preset: StatusPreset
  let open: () -> Void
  /// 上移（-1）/ 下移（+1）
  let move: (Int) -> Void

  var body: some View {
    HStack(spacing: 10) {
      StatusPresetIcon(symbol: preset.symbol)
      VStack(alignment: .leading, spacing: 1) {
        Text(preset.displayTitle).font(.system(size: 13))
        Text(preset.summary)
          .font(.system(size: 11))
          .foregroundStyle(.secondary)
      }
      .lineLimit(1)
      .truncationMode(.tail)
      .accessibilityElement(children: .combine)
      Spacer(minLength: 8)
      Image(systemName: "chevron.forward")
        .foregroundStyle(.tertiary)
        .accessibilityHidden(true)
    }
    .frame(height: OrderedList.rowHeight - 8)
    .accessibilityAction(named: "编辑", open)
    .accessibilityAction(named: "上移") { move(-1) }
    .accessibilityAction(named: "下移") { move(1) }
  }
}
