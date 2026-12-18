// 设置 › 提醒（PLAN §10「提醒」D1，排在「状态屏」后面）：启用开关、提醒列表（行 = 表情的静止画面 / 标题 / 一行摘要 / 开关，
// 拖动排序，标题右边「+」加、详情页 / 右键 / ⌫ 删，单击一行推进到 ReminderDetail 编辑——和状态屏的状态同一套 OrderedList 交互）、「稍后」推多久。
// 下面一节「专注模式」：开着任何专注模式时到点的提醒怎么出、现在生没生效、开会时也算不算（第七轮体检 N6）、按模式另选的
// 滤镜在系统设置哪里（2026-11-17，ReminderFocus / SystemFocus）。
// 列表和页头一起切换成详情，返回沿用窗口工具栏。列表直接读写偏好里的 JSON（Prefs.reminders）：ReminderCenter 看着偏好变化跟上，
// 它删掉响过的一次性提醒时这一页也跟着变。「+」›「新提醒」先不存：推进详情页，第一次改动或点页头的「添加」时才加进列表
// （Reminder.saving）；启动器一句话认出的重复提醒（产品体检 C4）也这样推进来，预填好（SettingsNavigation.freshReminder）。
// 页头下面钉着一块演示（2026-12-17「设置的演示」第 8 批，RemindersDemo）：打开先演一遍「到点从刘海弹出」，停在列表、
// 「稍后」、专注模式、开会、自动下载表情那几行演那一段，改了演一遍。

import SwiftUI

struct RemindersTab: View {
  /// 截图自检传一份固定的列表：只画，不读不写偏好。正常使用是 nil = 偏好里那份
  var fixed: [Reminder]?
  /// 截图自检固定「现在」（摘要里的今天 / 明天）
  var now: Date?
  /// 截图自检：添加了哪些插件（刘海岛、状态屏那几档灰不灰）；nil = 偏好里的
  var plugins: Set<Feature>?
  @AppStorage(Prefs.reminders) private var data: Data?
  @AppStorage(Prefs.remindersSnoozeMinutes) private var snooze = 5
  @AppStorage(Prefs.emojiPackDownloads) private var downloads = true
  @AppStorage(Feature.island.prefsKey) private var islandOn = Feature.island.defaultOn
  /// 页头下面那块演示演哪一段（「设置的演示」第 8 批）
  @State private var demo = RemindersDemoFocus()
  @Environment(SettingsNavigation.self) private var navigation
  /// 列表里用键盘选中的一条（「−」和 ⌫ 删它；鼠标单击直接推进，不留选中）
  @State private var selection: String?
  /// 列表空着时，指针在那块框里的位置（猫的眼睛跟着看）
  @State private var catGaze: CGPoint?
  /// 等确认删除的（自己加的、改过的）
  @State private var removing: String?

  var body: some View {
    // 只有一层详情。沿用窗口的 path 和工具栏，不让嵌套的栈同时测量列表和详情。
    Group {
      if let id = navigation.path.last {
        ReminderDetail(
          id: id, fixed: fixed, now: now, plugins: plugins,
          fresh: navigation.freshReminder?.id == id ? navigation.freshReminder : nil
        )
        .id(id)  // 连续直达不同提醒不能带走上一条的草稿、选单和删除确认
      } else {
        VStack(spacing: 0) {
          PageHeader(page: .reminders)
          RemindersDemo(
            reminders: reminders, islandAdded: plugins.map { $0.contains(.island) } ?? islandOn
          )
          .padding(.horizontal, 20)
          .padding(.top, 10)
          .gatedPreview(by: .reminders)
          form
        }
        .environment(demo)
        .onAppear { demo.play([.list]) }
        // 改了一行：不停在那一行上时也演一遍（专注模式那两行在 FocusSection 里）
        .onChange(of: snooze) { demo.changed(.snooze) }
        .onChange(of: downloads) { demo.changed(.emojiDownloads) }
        .navigationTitle(SettingsPage.reminders.title)
      }
    }
    .task { await StatusEmoji.warmStills() }
    .confirmationDialog(
      "删除「\(reminders.first { $0.id == removing }?.displayTitle ?? "")」？",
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
      Text(ReminderDetail.deleteMessage)
    }
  }

  private var form: some View {
    let list = reminders
    let isFull = list.count >= Reminder.maxCount
    let statuses = StatusPreset.load()
    return Form {
      Group {
        Section {
          if list.isEmpty {
            // 整个列表空着：探头猫 + 正中的按钮（设置焕新 A6）；标题右边的「+」照旧在（拍板 5：位置固定）
            EmptyIllustration(title: "还没有提醒", detail: "定个时间，到点在屏幕上提醒你", gaze: $catGaze) {
              HStack(spacing: 8) {
                Button("新建提醒") {
                  let reminder = Reminder.new(now: now ?? .now)
                  open(reminder.id, fresh: reminder)
                }
                Button("恢复示例提醒") { reminders = Reminder.restoringExamples(in: reminders) }
              }
            }
          } else {
            reminderList(list, statuses: statuses)
              .demoHover(RemindersDemoScene.list)
          }
        } header: {
          InfoHeader("提醒", info: "点一行编辑，右边的开关暂停或打开那一条。一次性的提醒点了「知道了」就从列表里拿掉。")
            .demoHover(RemindersDemoScene.list)
            .settingsAnchor(.remindersList)
            // 「+」在标题右边（拍板 5）；点一行就推进去、没有鼠标选中，不要「−」：删除在详情页、右键、⌫
            .listEditing { ListEditBar { addMenu(list, isFull: isFull) } }
            .catOnBox(list.isEmpty, gaze: catGaze)
        } footer: {
          // 满了是状态，照旧写在页脚
          if isFull { SectionFootnote("最多 \(Reminder.maxCount) 条，已经满了，删掉一条才能再加。") }
        }
        Section {
          EmojiPackToggle()
            .demoHover(RemindersDemoScene.emojiDownloads)
        } header: {
          Text("图标")
        }
        Section {
          Picker(selection: $snooze) {
            ForEach(Reminder.snoozeChoices, id: \.self) { Text("\($0) 分钟").tag($0) }
          } label: {
            Text("「稍后」推多久")
            Text("提醒到点后点「稍后」，过这么久再提醒一次")
          }
          .demoHover(RemindersDemoScene.snooze)
          .settingsAnchor(.remindersSnooze)
        } header: {
          InfoHeader(
            "到点之后",
            info:
              "电脑睡着、锁着屏或者没打开 Kitty 时到点的提醒，晚 5 分钟以内的照常提醒，更晚的回来后合成一条告诉你。每隔一阵的提醒：离开电脑满 5 分钟（锁屏、睡眠、没碰键盘鼠标都算）算休息过了，回来重新数。"
          )
        }
        // 截图自检（fixed）不读这台 Mac 记着的专注模式，固定画「照常」、读得到日志
        FocusSection(fixed: fixed != nil, islandAdded: plugins.map { $0.contains(.island) })
      }
      .gated(by: .reminders)
      PluginAboutSection(plugin: .reminders)
    }
    .formStyle(.grouped)
    .settingsScrollTarget()
  }

  /// 单击一行推进详情页，↑↓ 选中（给「−」和 ⌫ 用）、↩ 推进，拖动排序（同状态屏的状态列表）
  private func reminderList(_ list: [Reminder], statuses: [StatusPreset]) -> some View {
    List(selection: OrderedList.selection($selection) { open($0) }) {
      ForEach(list) { reminder in
        ReminderListRow(
          reminder: reminder,
          summary: reminder.summary(
            now: now ?? .now,
            statusTitle: ReminderDetail.status(for: reminder, in: statuses)?.displayTitle
          ),
          isOn: Binding {
            reminder.isOn
          } set: { on in
            var next = reminder
            next.isOn = on
            reminders = Reminder.updating(reminders, with: next)
          },
          open: { open(reminder.id) },
          move: { reminders = Reminder.moving(reminder.id, by: $0, in: reminders) }
        )
        .tag(reminder.id)
      }
      .onMove { from, to in
        var list = reminders
        list.move(fromOffsets: from, toOffset: to)
        reminders = list
      }
    }
    .listStyle(.plain)
    .scrollContentBackground(.hidden)
    .orderedListFrame(rows: list.count)
    .contextMenu(forSelectionType: String.self) { ids in
      if let id = ids.first, let reminder = list.first(where: { $0.id == id }) {
        Button("编辑…") { open(id) }
        Divider()
        Button("上移") { reminders = Reminder.moving(id, by: -1, in: reminders) }
          .disabled(id == list.first?.id)
        Button("下移") { reminders = Reminder.moving(id, by: 1, in: reminders) }
          .disabled(id == list.last?.id)
        Divider()
        Button(reminder.isPristine ? "删除" : "删除…", role: .destructive) { remove(id) }
      }
    } primaryAction: { ids in
      if let id = ids.first { open(id) }
    }
    .onDeleteCommand(perform: removeSelected)
  }

  /// 「+」：新建一条（推进详情页改，第一次改动时才加到末尾），或把删掉的示例补回来；满 50 条时整个置灰
  private func addMenu(_ list: [Reminder], isFull: Bool) -> some View {
    Menu {
      Button("新提醒") {
        let reminder = Reminder.new(now: now ?? .now)
        open(reminder.id, fresh: reminder)
      }
      Divider()
      Button("恢复示例提醒") { reminders = Reminder.restoringExamples(in: reminders) }
        .disabled(Reminder.missingExamples(in: list).isEmpty)
    } label: {
      Image(systemName: "plus")
    }
    .menuStyle(.borderlessButton)
    .menuIndicator(.hidden)
    .disabled(isFull)
    .accessibilityLabel("添加提醒")
    .help(isFull ? "最多 \(Reminder.maxCount) 条提醒" : "添加提醒")
  }

  private var reminders: [Reminder] {
    get { fixed ?? Reminder.decode(data) }
    nonmutating set { if fixed == nil { data = Reminder.encoded(newValue) } }
  }

  private func open(_ id: String, fresh: Reminder? = nil) {
    selection = nil
    navigation.freshReminder = fresh
    navigation.path = [id]
  }

  /// 「−」、⌫、右键「删除」：和示例一模一样的直接删（「+」里能恢复），自己加的、改过的先确认
  private func remove(_ id: String) {
    guard let reminder = reminders.first(where: { $0.id == id }) else { return }
    if reminder.isPristine { delete(id) } else { removing = id }
  }

  private func delete(_ id: String) {
    reminders = Reminder.removing(id, from: reminders)
    if selection == id { selection = nil }
  }

  private func removeSelected() {
    if let selection { remove(selection) }
  }
}

/// 一条提醒：图标、标题 + 摘要（什么时候 · 怎么提醒）、开关、›（只是提示能推进，点整行都推进）
private struct ReminderListRow: View {
  let reminder: Reminder
  let summary: String
  @Binding var isOn: Bool
  let open: () -> Void
  /// 上移（-1）/ 下移（+1）
  let move: (Int) -> Void

  var body: some View {
    HStack(spacing: 10) {
      ReminderIcon(symbol: reminder.symbol)
      VStack(alignment: .leading, spacing: 1) {
        Text(reminder.displayTitle).font(.system(size: 13))
        Text(summary)
          .font(.system(size: 11))
          .foregroundStyle(.secondary)
      }
      .lineLimit(1)
      .truncationMode(.tail)
      .accessibilityElement(children: .combine)
      Spacer(minLength: 8)
      Toggle("打开「\(reminder.displayTitle)」", isOn: $isOn)
        .labelsHidden()
        .toggleStyle(.accentSwitch)
        .controlSize(.mini)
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

/// 一条提醒的小图标：选了表情的是表情的静止画面，没选的是提醒家族色块里的闹钟
struct ReminderIcon: View {
  let symbol: String
  var size: CGFloat = 24

  var body: some View {
    StatusPresetIcon(
      symbol: symbol, size: size, plainSymbol: SettingsPage.reminders.symbol,
      plainColor: Style.Family.reminders)
  }
}

/// 专注模式那一节（2026-11-17 拍板 B8，晚上改成任何专注模式都认，B2）：开着专注模式时怎么出、现在生没生效（滤镜加在哪几个模式上
/// 读不到）、开会时也算不算（第七轮体检 N6，ReminderFocus.inCall）；按钮打开系统设置里专注模式那一页，按模式另选。刘海岛插件没添加时「只在刘海上挂图标」那一档灰着、选着它的按
/// 「照弹轻提醒、不出声」算（ReminderCenter.focusOutcome），菜单旁边一颗「添加刘海岛」（产品体检 D1 P6；不写说明）
private struct FocusSection: View {
  /// 截图自检：不读这台 Mac 现在的专注模式（画「照常」、读得到日志）
  var fixed = false
  /// 截图自检：刘海岛添加没有；nil = 偏好里的
  var islandAdded: Bool?
  @AppStorage(Prefs.remindersDuringFocus) private var during = ReminderFocusStyle.light.rawValue
  @AppStorage(Prefs.remindersDuringCalls) private var duringCalls = true
  @AppStorage(Feature.island.prefsKey) private var islandOn = Feature.island.defaultOn
  @Environment(RemindersDemoFocus.self) private var demo: RemindersDemoFocus?

  var body: some View {
    let style = fixed ? ReminderFocusStyle.normal : ReminderFocus.shared.style
    let mode = fixed ? nil : ReminderFocus.shared.mode
    let call = fixed ? false : ReminderFocus.shared.inCall && duringCalls
    let island = islandAdded ?? islandOn
    Section {
      let picker = Picker(selection: $during) {
        Text("只在刘海上挂图标").tag(ReminderFocusStyle.light.rawValue).disabled(!island)
        Text("先不提醒，结束后再响").tag(ReminderFocusStyle.hold.rawValue)
        Text("照常提醒").tag(ReminderFocusStyle.normal.rawValue)
      } label: {
        Text("专注模式开着时，到点的提醒")
        Text(Self.status(style, mode: mode?.displayName, inCall: call, islandAdded: island))
      }
      Group {
        if island {
          picker
        } else {
          LabeledContent {
            HStack(spacing: 8) {
              Button("添加刘海岛") { PluginsPage.add(.island, navigation: nil) }
                .buttonStyle(BrandButtonStyle())
              picker.labelsHidden().fixedSize()
            }
          } label: {
            Text("专注模式开着时，到点的提醒")
            Text(Self.status(style, mode: mode?.displayName, inCall: call, islandAdded: island))
          }
        }
      }
      .demoHover(RemindersDemoScene.focus)
      .settingsAnchor(.remindersFocus)
      .onChange(of: during) { demo?.changed(.focus) }
      Toggle(isOn: $duringCalls) {
        Text("开会、通话时也算专注模式")
        Text("别的 App 正在用麦克风时，到点的提醒照上面这一档出")
      }
      .demoHover(RemindersDemoScene.calls)
      .settingsAnchor(.remindersCalls)
      .onChange(of: duringCalls) { demo?.changed(.calls) }
      // 读不到系统日志：只剩滤镜（不是管理员账户、系统改了日志的写法）
      if !fixed, SystemFocus.shared.isRunning, !SystemFocus.shared.isReadable {
        Text("读不到系统的专注模式：只认加了「提醒」滤镜的模式").foregroundStyle(.orange)
      }
      LabeledContent {
        Button("打开专注模式设置…") {
          if let url = URL(string: Self.settingsURL) { NSWorkspace.shared.open(url) }
        }
      } label: {
        Text("按模式另选")
        Text("在某个模式的「专注模式滤镜」里添加 Kitty Tools 的「提醒」")
      }
    } header: {
      InfoHeader(
        "专注模式",
        info:
          "开着任何专注模式（勿扰、睡眠、工作、自己建的）都算。滤镜里另选了的模式以滤镜为准：比如这里选「照常提醒」，只给「工作」加滤镜选「只在刘海上挂图标」。挂在刘海上的提醒，专注模式结束后一起弹一次。要紧的提醒在它的详情里打开「专注模式时也照常提醒」。"
      )
    }
  }

  /// 系统设置里专注模式那一页
  static let settingsURL = "x-apple.systempreferences:com.apple.Focus-Settings.extension"

  /// 「现在」那一行（纯函数）：认得出是哪个模式时带上名字。刘海岛没添加时「挂图标」挂不上，照弹轻提醒、不出声（D1）。
  /// 没开专注模式、正在开会时说开会（N6）
  static func status(
    _ style: ReminderFocusStyle, mode: String?, inCall: Bool = false, islandAdded: Bool = true
  ) -> LocalizedStringResource {
    if mode == nil, inCall {
      switch style {
      case .light where !islandAdded: return "现在：正在开会，到点的提醒不出声"
      case .light: return "现在：正在开会，到点的提醒只挂在刘海上"
      case .hold: return "现在：正在开会，到点的提醒等开完再响"
      default: break
      }
    }
    return switch (style, mode) {
    case (.light, let name?) where !islandAdded: "现在：「\(name)」开着，到点的提醒不出声"
    case (.light, nil) where !islandAdded: "现在：专注模式开着，到点的提醒不出声"
    case (.light, let name?): "现在：「\(name)」开着，到点的提醒只挂在刘海上"
    case (.hold, let name?): "现在：「\(name)」开着，到点的提醒等它结束再响"
    case (.light, nil): "现在：专注模式开着，到点的提醒只挂在刘海上"
    case (.hold, nil): "现在：专注模式开着，到点的提醒等它结束再响"
    case (_, let name?): "现在：「\(name)」开着，照常提醒"
    default: "现在照常提醒"
    }
  }
}
