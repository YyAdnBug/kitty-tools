// 设置 › 提醒 › 某一条（详情页，从列表推进来；同 StatusPresetDetail 的形式）：页头 40 pt 图标 + 标题 + 摘要，下面分组表单：
// 标题、说明、图标（一格「无」+ 16 个表情）；时间（一次 / 每天 / 工作日 / 每周 / 每月 / 间隔，各自的时刻、星期、几号、时段）；
// 提醒方式（四种，全屏多久自己收、进入哪个状态）；声音（无 / 提示音 / 朗读标题，选提示音时试听一声；提示音列系统的、个人「声音」
// 文件夹里的、自己选过的文件，最后一项「选择文件…」，ReminderSound）；催促；最后是删除
// （和示例一模一样的直接删，自己加的、改过的先确认）。
// 改动即时写回偏好里的 JSON 列表（和 RemindersTab 读写同一个键），存之前过 Reminder.sanitized。输入框绑的是一份草稿
// （同 StatusPresetDetail：边打边收拾会吃掉正在打的空格）。有问题（没标题、超长、时间已经过了）时页头的摘要换成橙色说明。
// 「+」›「新提醒」推进来的（fresh）还没存：画的是它，第一次改动、或点页头的「添加」时才加进列表（Reminder.saving），没改就
// 离开的不留；启动器一句话认出的重复提醒也这样推进来、预填好（产品体检 C4：认出来不等于对，用户看一眼再存）。
// 「进入状态屏」那一档靠状态屏插件：没添加时分段里没有它，下面一行灰着的「进入状态屏」+「添加状态屏」（P6，不写说明）。
// 演示（2026-12-17「设置的演示」第 8 批，画法在 ReminderDetailDemos.swift）：「提醒方式」是整行四张大卡；标题、说明、重复、
// 多久自己收起、进入哪个状态、专注模式时也照常提醒、没理会时再催行尾 ⓘ 里演一遍；声音、提示音行上一个喇叭，点了真的放。

import AppKit
import SwiftUI
import UniformTypeIdentifiers

struct ReminderDetail: View {
  let id: String
  /// 截图自检传一份固定的列表：只画，不读不写偏好。正常使用是 nil = 偏好里那份
  var fixed: [Reminder]?
  var now: Date?
  /// 截图自检：添加了哪些插件；nil = 偏好里的
  var plugins: Set<Feature>?
  /// 「+」›「新提醒」推进来、还没存的那一条；从列表点进来的是 nil
  var fresh: Reminder?
  @AppStorage(Prefs.reminders) private var data: Data?
  @AppStorage(Feature.statusScreen.prefsKey) private var statusScreenOn = Feature.statusScreen
    .defaultOn
  @AppStorage(Feature.island.prefsKey) private var islandOn = Feature.island.defaultOn
  /// 设置 › 提醒「专注模式开着时」那一档（「专注模式时也照常提醒」关着时照它演）
  @AppStorage(Prefs.remindersDuringFocus) private var during = ReminderFocusStyle.light.rawValue
  @Environment(SettingsNavigation.self) private var navigation: SettingsNavigation?

  private func dismiss() {
    guard let navigation, navigation.page == .reminders, navigation.path.last == id else { return }
    navigation.path.removeLast()
  }
  /// 正在改的这一份（输入框里的原样）；nil = 还没改过，用存着的
  @State private var draft: Reminder?
  @State private var confirmsDelete = false
  /// 个人「声音」文件夹里的、自己选过的提示音（打开页面时读一次，选了文件再读）
  /// nil = 还没读（第一帧不把个人文件夹里的、自己选的说成「这台 Mac 上没有」）
  @State private var sounds: (library: [ReminderSound.Choice], files: [ReminderSound.Choice])?
  /// 选了「选择文件…」之后让菜单重建一次，显示回存着的那个（取消、选了同一个文件时选中项不变，不重建的话停在「选择文件…」上）
  @State private var pickerReset = 0
  /// 「没理会时再催」选了「自定义…」（填的正好是菜单里有的数也留在自定义；存着的不是菜单里的数时自然是自定义）
  @State private var customNag = false
  /// 「没理会时再催」菜单里「自定义…」那一项的标记
  private static let customNagTag = -1
  /// 选的文件存不下的原因（橙字写在提示音那一行）
  @State private var importProblem: String?
  /// 提示音菜单里「选择文件…」那一项的标记（不是声音）
  private static let chooseFile = "\u{0}choose"
  /// 试听「朗读标题」用的（点了才建：系统的朗读器不便宜）
  @State private var voice: Speaker?

  static var deleteMessage: String { String(localized: "自己加的、改过的提醒删掉就找不回来了。") }

  var body: some View {
    let list = fixed ?? Reminder.decode(data)
    // 删掉之后、退回列表之前的这一帧（或者响过、点了「知道了」被拿掉了）没有这一条：什么都不画。
    // 还没存的新提醒画 fresh（改过一处就存进去了：之后不在列表里就是被删掉 / 拿掉了，不再画它）
    if let stored = list.first(where: { $0.id == id }) ?? (draft == nil ? fresh : nil) {
      form(
        editing: draft ?? stored, stored: stored, unsaved: !list.contains { $0.id == id },
        isFull: list.count >= Reminder.maxCount
      )
      .navigationTitle(stored.displayTitle)
    }
  }

  /// 进入状态屏的提醒进的是哪个状态：存的那个不在了就是排在最前面的
  static func status(for reminder: Reminder, in statuses: [StatusPreset]) -> StatusPreset? {
    guard reminder.alert == .status else { return nil }
    return statuses.first { $0.id == reminder.statusID } ?? statuses.first
  }

  private func form(editing: Reminder, stored: Reminder, unsaved: Bool, isFull: Bool) -> some View {
    let binding = Binding {
      editing
    } set: {
      draft = $0
      save($0)
    }
    let statuses = editing.alert == .status || stored.alert == .status ? StatusPreset.load() : []
    let problem = editing.problem(now: now ?? .now)
    let status =
      problem
      ?? stored.summary(
        now: now ?? .now, statusTitle: Self.status(for: stored, in: statuses)?.displayTitle)
    return VStack(spacing: 0) {
      DetailHeader(
        title: "\(stored.displayTitle)", status: "\(status)",
        isProblem: problem != nil, showsIcon: true
      ) {
        ReminderIcon(symbol: stored.symbol, size: 40)
      } trailing: {
        // 还没存的（新提醒、启动器认出来的重复提醒）：点了存进列表、退回列表（不改也能存）；满 50 条时存不进去，不给点
        if unsaved {
          Button("添加") {
            save(editing)
            dismiss()
          }
          .buttonStyle(BrandButtonStyle())
          .disabled(problem != nil || isFull)
        }
      }
      Form {
        Section {
          // 没改过的示例显示翻好的（「喝水」在英文界面是 Drink Water），不动它就照存的中文留着（D6：只翻显示）
          SettingRow(title: "标题", info: "到点时刘海上那张卡、全屏和状态屏上写的就是这一行。") {
            TextField(
              "标题",
              text: Binding {
                editing.displayTitle
              } set: { text in
                guard text != editing.displayTitle else { return }
                binding.wrappedValue.title = text
              }, prompt: Text("如 喝水")
            )
            .frame(maxWidth: 260)
          } demo: {
            ReminderTextDemo(line: .title, reminder: editing)
          }
          SettingRow(title: "说明", info: "写在标题下面一行，字小一点。") {
            TextField(
              "说明",
              text: Binding {
                editing.displayDetail ?? ""
              } set: { text in
                guard text != (editing.displayDetail ?? "") else { return }
                binding.wrappedValue.detail = text
              }, prompt: Text("可不填")
            )
            .frame(maxWidth: 260)
          } demo: {
            ReminderTextDemo(line: .detail, reminder: editing)
          }
          SymbolGrid(selection: binding.symbol)
        } footer: {
          SectionFootnote("标题最多 \(Reminder.maxTitle) 个字，说明最多 \(Reminder.maxDetail) 个字。")
        }
        // 先交出可编辑的标题和说明。间隔提醒的星期按钮和两个时间框单独排，避免和图标格挤在同一帧。
        LaterSections { ScheduleSection(schedule: binding.schedule, now: now ?? .now) }
        LaterSections(2) { alertSection(binding, editing: editing, statuses: statuses) }
        LaterSections(3) {
          soundSection(binding, editing: editing)
          // 还没存的没有可删的（退回就不留）
          if !unsaved {
            Section {
              DangerButton(stored.isPristine ? "删除" : "删除…") {
                if stored.isPristine { delete() } else { confirmsDelete = true }
              }
            }
          }
        }
      }
      .formStyle(.grouped)
      .buildsLaterSections(batches: 3)
    }
    .confirmationDialog("删除「\(stored.displayTitle)」？", isPresented: $confirmsDelete) {
      Button("删除", role: .destructive, action: delete)
    } message: {
      Text(Self.deleteMessage)
    }
  }

  /// 状态屏插件添加着（截图自检按传进来的）
  private var statusAdded: Bool { plugins.map { $0.contains(.statusScreen) } ?? statusScreenOn }

  private func alertSection(
    _ binding: Binding<Reminder>, editing: Reminder, statuses: [StatusPreset]
  ) -> some View {
    Section {
      // 「设置的演示」第 8 批：四张大卡（这一页最要紧的样子）
      ThumbnailRow(
        title: "提醒方式", caption: "\(editing.alert.explanation)", layout: .largeCards,
        // 状态屏插件没添加时不给「进入状态屏」（指向别的功能的东西跟着它的开关，mac-native §1）；已经选了的照旧显示
        options: Reminder.Alert.allCases.filter {
          $0 != .status || statusAdded || editing.alert == .status
        },
        name: { $0.title },
        selection: Binding {
          editing.alert
        } set: { alert in
          var next = binding.wrappedValue
          next.alert = alert
          // 换成进入状态屏时先选上排在最前面的状态（不然存的是空的）
          if alert == .status {
            let choices = StatusPreset.load()
            if !choices.contains(where: { $0.id == next.statusID }) {
              next.statusID = choices.first?.id ?? ""
            }
          }
          binding.wrappedValue = next
        }
      ) { ReminderAlertThumbnail(alert: $0, reminder: editing) }
      // 产品体检 P6：没添加时灰着这一档、行尾「添加状态屏」（添加了留在这一页）
      if !statusAdded {
        LabeledContent {
          Button("添加状态屏") { PluginsPage.add(.statusScreen, navigation: nil) }
            .buttonStyle(BrandButtonStyle())
        } label: {
          Text(Reminder.Alert.status.titleResource).foregroundStyle(.secondary)
        }
      }
      if editing.alert == .full {
        SettingRow(title: "多久自己收起", info: "全屏提醒过了这么久自己收起；选「点了才收」就一直盖着，点了按钮才收。") {
          Picker("多久自己收起", selection: binding.fullSeconds) {
            ForEach(Reminder.fullChoices, id: \.self) {
              Text($0 == 0 ? String(localized: "点了才收") : Reminder.durationTitle($0)).tag($0)
            }
          }
        } demo: {
          ReminderFullCloseDemo(seconds: editing.fullSeconds, reminder: editing)
        }
      }
      if editing.alert == .status {
        SettingRow(title: "进入哪个状态", info: "到点直接进入这个状态，样式、自动结束照 设置 › 状态屏 里它的设置。") {
          Picker(
            "进入哪个状态",
            selection: Binding {
              Self.status(for: editing, in: statuses)?.id ?? ""
            } set: {
              binding.wrappedValue.statusID = $0
            }
          ) {
            ForEach(statuses) { Text($0.displayTitle).tag($0.id) }
          }
        } demo: {
          ReminderStatusDemo(preset: Self.status(for: editing, in: statuses), reminder: editing)
        }
      }
      // 拍板 B4：要紧的穿过专注模式（同系统通知的「时间敏感」）
      SettingRow(
        title: "专注模式时也照常提醒", subtitle: "加了 Kitty Tools 滤镜的专注模式开着时，这一条照样按上面的方式提醒",
        info: "给要紧的提醒用。关着时这一条跟着 设置 › 提醒 › 专注模式 那一档。"
      ) {
        Toggle("专注模式时也照常提醒", isOn: binding.duringFocus)
          .toggleStyle(.accentSwitch)
      } demo: {
        ReminderDuringFocusDemo(
          on: editing.duringFocus,
          outcome: ReminderDemoOutcome(
            ReminderFocusStyle(rawValue: during) ?? .light,
            islandAdded: plugins.map { $0.contains(.island) } ?? islandOn),
          reminder: editing)
      }
    } header: {
      Text(
        LocalizedStringResource(
          "reminders.alertSection", defaultValue: "提醒方式", comment: "设置 › 提醒 › 某一条：怎么提醒那一节的标题"))
    } footer: {
      SectionFootnote(
        editing.alert == .status
          ? "状态屏会拦住键盘鼠标，按住 Esc 或者到了状态的自动结束时间才退出。没给辅助功能授权、正在录屏时进不去，改成全屏提醒。"
          : "正在录屏、录音时，边框和全屏改成刘海岛上的提醒，免得录进去。")
    }
  }

  private func soundSection(_ binding: Binding<Reminder>, editing: Reminder) -> some View {
    Section {
      // 喇叭 + 试听（「设置的演示」声音一类）：提示音真的放选的那一声，朗读标题真的念；「无」时停用
      LabeledContent {
        HStack(spacing: 8) {
          DemoAuditionButton(enabled: editing.sound != .none) { audition(editing) }
          Picker("声音", selection: binding.sound) {
            ForEach(Reminder.Sound.allCases, id: \.self) { Text($0.title).tag($0) }
          }
          .labelsHidden()
          .accentSegmented()
          .fixedSize()
        }
      } label: {
        Text("声音")
      }
      if editing.sound == .chime {
        chimePicker(binding, editing: editing)
      }
      nagRows(binding, editing: editing)
    } header: {
      Text("声音和催促")
    }
  }

  /// 提示音：系统的 ｜ 个人「声音」文件夹里的、自己选过的 ｜（这台 Mac 上没有的那个）｜ 选择文件…（同 Mac 上弹出菜单末尾的「其他…」）
  private func chimePicker(_ binding: Binding<Reminder>, editing: Reminder) -> some View {
    let mine = (sounds?.library ?? []) + (sounds?.files ?? [])
    let known = Set(Reminder.chimes.map(\.name) + mine.map(\.id))
    let missing = sounds != nil && !known.contains(editing.chime)
    let note: String? =
      if missing {
        String(
          localized: "这台 Mac 上没有这个声音，到点响「\(ReminderSound.title(of: Reminder.defaultChime))」")
      } else if editing.chime.hasPrefix(ReminderSound.filePrefix) {
        String(localized: "自己选的文件只存在这台 Mac 上，最多响 \(ReminderSound.maxSeconds) 秒")
      } else {
        nil
      }
    let picker = Picker(
      selection: Binding {
        editing.chime
      } set: { id in
        if id == Self.chooseFile {
          pickerReset += 1
          chooseChime()
        } else {
          binding.wrappedValue.chime = id
          importProblem = nil
          ReminderSound.play(id, preview: true)  // 选了就试听一声
        }
      }
    ) {
      ForEach(Reminder.chimes, id: \.name) { Text($0.title).tag($0.name) }
      if !mine.isEmpty || missing { Divider() }
      ForEach(mine, id: \.id) { Text($0.title).tag($0.id) }
      if missing {
        Text("\(ReminderSound.title(of: editing.chime))（这台 Mac 上没有）").tag(editing.chime)
      }
      Divider()
      Text("选择文件…").tag(Self.chooseFile)
      if sounds == nil, !Reminder.chimes.contains(where: { $0.name == editing.chime }) {
        Text(ReminderSound.title(of: editing.chime)).tag(editing.chime)  // 还没读文件夹的这一帧
      }
    } label: {
      Text("提示音")
    }
    .labelsHidden()
    .fixedSize()
    .id(pickerReset)
    // 喇叭 + 试听（「设置的演示」声音一类）：真的放选的那一声
    return LabeledContent {
      HStack(spacing: 8) {
        DemoAuditionButton { ReminderSound.play(editing.chime, preview: true) }
        picker
      }
    } label: {
      Text("提示音")
      if let importProblem {
        Text(importProblem).foregroundStyle(Color(nsColor: .systemOrange))
      } else if let note {
        Text(note)
      }
    }
    .task { sounds = ReminderSound.choices() }
    .onDisappear {
      ReminderSound.stopPreview()
      voice?.stop()
    }
  }

  /// 试听「声音」那一行：提示音放一声，朗读标题念一遍（再点一下停）
  private func audition(_ reminder: Reminder) {
    switch reminder.sound {
    case .none: break
    case .chime: ReminderSound.play(reminder.chime, preview: true)
    case .speak:
      let speaker = voice ?? Speaker()
      voice = speaker
      speaker.toggle(reminder.displayTitle, language: nil)
    }
  }

  /// 没理会时再催：不催 / 每 1–60 分钟几档 /「自定义…」，自定义时下面一行「每隔 [N] 分钟」（输入框 + 步进器，1–120）
  @ViewBuilder
  private func nagRows(_ binding: Binding<Reminder>, editing: Reminder) -> some View {
    let isCustom = customNag || !Reminder.nagChoices.contains(editing.nagMinutes)
    let picker = Picker(
      selection: Binding {
        isCustom ? Self.customNagTag : editing.nagMinutes
      } set: { value in
        if value == Self.customNagTag {
          customNag = true
          if editing.nagMinutes == 0 { binding.wrappedValue.nagMinutes = 2 }
        } else {
          customNag = false
          binding.wrappedValue.nagMinutes = value
        }
      }
    ) {
      ForEach(Reminder.nagChoices, id: \.self) { Text($0 == 0 ? "不催" : "每 \($0) 分钟").tag($0) }
      Divider()
      Text("自定义…").tag(Self.customNagTag)
    } label: {
      Text("没理会时再催")
    }
    SettingRow(
      title: "没理会时再催", subtitle: "没点「知道了」或「稍后」就再响一次，第 3 次换成全屏，之后不再催",
      info: "隔这么久再响一次；点了「知道了」或「稍后」就不再催。"
    ) {
      picker
    } demo: {
      ReminderNagDemo(minutes: editing.nagMinutes)
    }
    if isCustom {
      let minutes = Binding {
        editing.nagMinutes
      } set: {
        binding.wrappedValue.nagMinutes = min(
          max($0, Reminder.nagRange.lowerBound), Reminder.nagRange.upperBound)
      }
      LabeledContent {
        HStack(spacing: 6) {
          TextField("分钟", value: minutes, format: .number)
            .labelsHidden()
            .textFieldStyle(.roundedBorder)  // 分组表单里输入框默认没边，看着像一段字
            .multilineTextAlignment(.trailing)
            .monospacedDigit()
            .frame(width: 48)
          Stepper("分钟", value: minutes, in: Reminder.nagRange).labelsHidden()
          Text("分钟").foregroundStyle(.secondary)
        }
      } label: {
        Text("每隔")
        Text("1–120 分钟")
      }
    }
  }

  /// 「选择文件…」：选一个音频，拷进数据目录，这条提醒就用它。面板挂成设置窗上的表单（开着时改不了别的）；
  /// 选好时从现在的那一份改（不用点菜单那一刻的快照：同步可能在这期间落下来）
  private func chooseChime() {
    guard fixed == nil else { return }
    let panel = NSOpenPanel()
    panel.canChooseFiles = true
    panel.canChooseDirectories = false
    panel.allowsMultipleSelection = false
    panel.allowedContentTypes = ReminderSound.contentTypes
    panel.prompt = String(localized: "选择")
    panel.message = String(localized: "选一个短音频（20 MB 以内），到点最多放 \(ReminderSound.maxSeconds) 秒")
    let chosen: (NSApplication.ModalResponse) -> Void = { response in
      guard response == .OK, let url = panel.url else { return }
      do throws(ReminderSound.ImportError) {
        let id = try ReminderSound.importFile(url)
        // 还没存的新提醒第一下就选文件：拿 fresh 存进去（同 save 里的 Reminder.saving）
        guard
          var next = draft ?? Reminder.decode(data).first(where: { $0.id == self.id }) ?? fresh
        else { return }
        next.chime = id
        draft = next
        save(next)
        importProblem = nil
        sounds = ReminderSound.choices()
        ReminderSound.play(id, preview: true)
      } catch {
        importProblem = error.message
      }
    }
    if let window = NSApp.keyWindow {
      panel.beginSheetModal(for: window, completionHandler: chosen)
    } else {
      panel.begin(completionHandler: chosen)
    }
  }

  private func delete() {
    dismiss()
    guard fixed == nil else { return }
    data = Reminder.encoded(Reminder.removing(id, from: Reminder.decode(data)))
  }

  private func save(_ draft: Reminder) {
    guard fixed == nil else { return }
    data = Reminder.encoded(Reminder.saving(draft, to: Reminder.decode(data), fresh: fresh))
  }
}

/// 时间那一组：先选重复的方式，下面是那一种要填的
private struct ScheduleSection: View {
  @Binding var schedule: Reminder.Schedule
  let now: Date

  var body: some View {
    let repeats = schedule.repeats
    Section {
      SettingRow(title: "重复", info: "日历上标着的日子会响；每隔一阵的那几天里一天响好几次。") {
        Picker(
          "重复",
          selection: Binding {
            repeats
          } set: {
            schedule = schedule.repeating($0, now: now)
          }
        ) {
          ForEach(Reminder.Schedule.Repeat.allCases, id: \.self) { Text($0.title).tag($0) }
        }
      } demo: {
        ReminderCalendarDemo(schedule: schedule, now: now)
      }
      switch schedule.kind {
      case .once:
        // 下限和存的值都是整分：被夹住时不把「现在」的秒数带进去（Reminder.picked）
        DatePicker(
          "日期和时间",
          selection: Binding {
            schedule.date
          } set: {
            schedule.date = Reminder.picked($0)
          },
          in: Reminder.earliestPick(after: now)...,
          displayedComponents: [.date, .hourAndMinute])
      case .weekly:
        if repeats == .weekly { WeekdayRow(days: $schedule.days) }
        DatePicker("时间", selection: clock($schedule.time), displayedComponents: .hourAndMinute)
      case .monthly:
        Picker("每月几号", selection: $schedule.day) {
          ForEach(1...31, id: \.self) { Text("\($0) 号").tag($0) }
        }
        DatePicker("时间", selection: clock($schedule.time), displayedComponents: .hourAndMinute)
      case .interval:
        Picker("每隔", selection: $schedule.every) {
          ForEach(Reminder.Schedule.everyChoices, id: \.self) {
            Text(Reminder.Schedule.everyTitle($0)).tag($0)
          }
        }
        WeekdayRow(days: $schedule.days)
        Toggle(
          "全天",
          isOn: Binding {
            schedule.time == 0 && schedule.until == 1440
          } set: { allDay in
            (schedule.time, schedule.until) = allDay ? (0, 1440) : (9 * 60, 18 * 60)
          })
        if !(schedule.time == 0 && schedule.until == 1440) {
          DatePicker("从", selection: clock($schedule.time), displayedComponents: .hourAndMinute)
          // 早于「从」的跨过半夜，算到第二天（第五轮体检 U10：原来悄悄改成到 24:00）
          DatePicker(
            selection: clock($schedule.until, endOfDay: true), displayedComponents: .hourAndMinute
          ) {
            Text("到")
            if schedule.until < schedule.time { Text("第二天") }
          }
        }
      }
    } header: {
      Text("时间")
    } footer: {
      SectionFootnote(Self.footnote(schedule.kind))
    }
  }

  static func footnote(_ kind: Reminder.Schedule.Kind) -> LocalizedStringResource {
    switch kind {
    case .once: "响过、点了「知道了」之后从列表里拿掉。"
    case .weekly: "工作日按周一到周五算，不管调休；要别的日子选「每周」自己勾。"
    case .monthly: "没有这一天的月份（比如 2 月 30 号），在当月最后一天提醒。"
    case .interval: "只在勾了的日子、这一段时间里提醒。离开电脑满 5 分钟（锁屏、睡眠、没碰键盘鼠标都算）算休息过了，回来重新数。"
    }
  }

  /// 一天里的第几分钟 ↔ 今天那个时刻（给时间选择器用）；endOfDay：0:00 当成半夜 24:00（时段的结束）
  private func clock(_ minutes: Binding<Int>, endOfDay: Bool = false) -> Binding<Date> {
    Binding {
      let value = minutes.wrappedValue % 1440
      return Calendar.current.date(
        bySettingHour: value / 60, minute: value % 60, second: 0, of: now) ?? now
    } set: {
      let parts = Calendar.current.dateComponents([.hour, .minute], from: $0)
      let value = (parts.hour ?? 0) * 60 + (parts.minute ?? 0)
      minutes.wrappedValue = endOfDay && value == 0 ? 1440 : value
    }
  }
}

/// 一排星期（一 … 日）：按下的是勾了的；至少留一天（提醒的详情页、保持唤醒的定时共用）。星期几的名字跟界面语言
/// （Locale.current：中文「一」…「日」，英文「M」…「S」；读屏读全称）
struct WeekdayRow: View {
  @Binding var days: [Int]
  private static let order = [2, 3, 4, 5, 6, 7, 1]
  private static var calendar: Calendar {
    var calendar = Calendar(identifier: .gregorian)
    calendar.locale = .current
    return calendar
  }

  var body: some View {
    let calendar = Self.calendar
    let names = calendar.veryShortStandaloneWeekdaySymbols
    let fullNames = calendar.standaloneWeekdaySymbols
    LabeledContent("星期") {
      HStack(spacing: 4) {
        ForEach(Self.order, id: \.self) { day in
          Toggle(
            names[day - 1],
            isOn: Binding {
              days.contains(day)
            } set: { on in
              if on {
                days = (days + [day]).sorted()
              } else if days.count > 1 {
                days.removeAll { $0 == day }
              }
            }
          )
          .toggleStyle(.button)
          .accessibilityLabel(fullNames[day - 1])
        }
      }
    }
  }
}

extension Reminder.Schedule {
  /// 详情页「重复」那一栏的选项：每天、工作日、每周都是 weekly，按勾了哪几天分
  enum Repeat: CaseIterable {
    case once, daily, workdays, weekly, monthly, interval

    var titleResource: LocalizedStringResource {
      switch self {
      case .once: "一次"
      case .daily: "每天"
      case .workdays: "工作日"
      case .weekly: "每周"
      case .monthly: "每月"
      case .interval: "每隔一阵"
      }
    }
    var title: String { String(localized: titleResource) }
  }

  var repeats: Repeat {
    switch kind {
    case .once: .once
    case .monthly: .monthly
    case .interval: .interval
    case .weekly: days == Self.allDays ? .daily : days == Self.workdays ? .workdays : .weekly
    }
  }

  /// 换一种重复方式（纯函数）：别的字段留着；换成一次而时间已经过了的给下一个整点，换成每周而原来是每天 / 工作日的
  /// 只勾今天（不然选了「每周」又显示回「每天」）
  func repeating(_ repeats: Repeat, now: Date, calendar: Calendar = .current) -> Self {
    var next = self
    switch repeats {
    case .once:
      next.kind = .once
      if date <= now { next.date = Reminder.new(now: now, calendar: calendar).schedule.date }
    case .daily:
      next.kind = .weekly
      next.days = Self.allDays
    case .workdays:
      next.kind = .weekly
      next.days = Self.workdays
    case .weekly:
      next.kind = .weekly
      if days == Self.allDays || days == Self.workdays {
        next.days = [calendar.component(.weekday, from: now)]
      }
    case .monthly:
      next.kind = .monthly
    case .interval:
      next.kind = .interval
    }
    return next
  }

  /// 「15 分钟」「1 小时」「1.5 小时」
  static func everyTitle(_ minutes: Int) -> String {
    if minutes < 60 { return String(localized: "\(minutes) 分钟") }
    return minutes % 60 == 0
      ? String(localized: "\(minutes / 60) 小时")
      : String(
        localized: "reminders.hoursDecimal",
        defaultValue: "\((Double(minutes) / 60).formatted()) 小时",
        comment: "间隔：1.5 小时（%@ 是带小数的小时数）")
  }
}
