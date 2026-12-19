// 设置 › 保持唤醒（第一个插件，2026-11-12 拍板 B2，PLAN §10「保持唤醒」）。页头由 SettingsRoot 画（家族色靛紫）。四组：
// 「现在」——在不在保持唤醒、还剩多久（每分钟走一下），没开时选一档「开始」，开着时「停止」；
// 「屏幕」——屏幕也不熄（默认开；关掉只防系统睡眠）；
// 「定时」——按时段自动保持唤醒（默认关）：哪几天、从几点到几点（或全天），跟着这台 Mac 不同步；
// 「这些 App 开着时」——一张 App 名单（第七轮体检 N7，同平滑滚动「在这些 App 里停用」的样子：AppListRow、「＋ −」、⌫ 删除），
//   任何一个开着就保持唤醒，跟着这台 Mac 不同步；
// 「自动停」——锁屏后停（只在「屏幕也不熄」那一档起作用）、电量低时停（阈值几档）（2026-12-17 全局优化 C1，都默认开；
//   合上盖子系统照样睡写在组标题的 ⓘ 里）；
// 最后「关于这个插件」：后台、同步，和「移除」（关掉开关，设置留着；移除后这一页就看不到了，SettingsRoot 带回插件页）。
// 页头下面钉着一块演示（2026-12-17「设置的演示」第 9 批，KeepAwakeDemo）：打开先演一遍「现在」，停在哪一行演哪一段
// （时段的「全天 / 从 / 到」也演时段；「自动停」两行演锁屏、电量掉到阈值 / 低电量模式时停下），改了演一遍。

import SwiftUI

struct KeepAwakeTab: View {
  let keepAwake: KeepAwake
  /// 截图自检传固定的 App 名单；正常是 nil = 偏好里的
  private let fixedApps: [String]?
  @AppStorage(Prefs.keepAwakeDisplay) private var display = true
  @AppStorage(Prefs.keepAwakeSchedule) private var scheduleText = ""
  @AppStorage(Prefs.keepAwakeStopOnLock) private var stopOnLock = true
  @AppStorage(Prefs.keepAwakeStopOnLowBattery) private var stopOnBattery = true
  @AppStorage(Prefs.keepAwakeBatteryThreshold) private var threshold = 20
  /// 「开始」用哪一档（KeepAwakePlan.presets 的下标；默认 1 小时）
  @State private var preset = 1
  @State private var apps: [String]
  @State private var appSelection: String?
  /// 页头下面那块演示
  @State private var demo = KeepAwakeDemoFocus()

  init(keepAwake: KeepAwake, apps: [String]? = nil) {
    self.keepAwake = keepAwake
    fixedApps = apps
    _apps = State(initialValue: apps ?? Self.storedApps)
  }

  var body: some View {
    VStack(spacing: 0) {
      KeepAwakeDemo(preset: preset, apps: apps)
        .padding(.horizontal, 20)
        .padding(.top, 10)
        .gatedPreview(by: .keepAwake)
      form
    }
    .environment(demo)
    .onAppear { demo.play([.now]) }
    // 改了一行：不停在那一行上时也演一遍
    .onChange(of: preset) { demo.changed(.now) }
    .onChange(of: display) { demo.changed(.display) }
    .onChange(of: scheduleText) { demo.changed(.schedule) }
    .onChange(of: apps) { demo.changed(.apps) }
    .onChange(of: stopOnLock) { demo.changed(.stopOnLock) }
    .onChange(of: stopOnBattery) { demo.changed(.lowBattery) }
    .onChange(of: threshold) { demo.changed(.lowBattery) }
  }

  private var form: some View {
    Form {
      Section {
        TimelineView(.everyMinute) { context in
          LabeledContent {
            if keepAwake.sessionEnd != nil {
              Button("停止") { keepAwake.end() }
            } else {
              HStack(spacing: 8) {
                Picker("时长", selection: $preset) {
                  ForEach(KeepAwakePlan.presets.indices, id: \.self) {
                    Text(KeepAwakePlan.presets[$0].title).tag($0)
                  }
                }
                .labelsHidden()
                .fixedSize()
                Button("开始") { start() }
              }
            }
          } label: {
            Text(keepAwake.isActive ? "保持唤醒中" : "没在保持唤醒")
            if keepAwake.isActive {
              Text(keepAwake.status(now: context.date))
            } else if let paused = keepAwake.paused {
              Text(verbatim: String(localized: "自动停着 · \(paused.reason)"))
            } else {
              Text("电脑照常睡、屏幕照常熄")
            }
          }
        }
        .demoHover(KeepAwakeDemoScene.now)
      } header: {
        InfoHeader(
          "现在", info: "也能在菜单栏、主界面里开，或者在启动器里输入「awake 2小时」「保持唤醒 到18点」。重启电脑、退出 Kitty Tools 后不再保持。"
        )
        .demoHover(KeepAwakeDemoScene.now)
        .settingsAnchor(.keepAwakeNow)
      }
      Section {
        Toggle(isOn: $display) {
          Text("屏幕也不熄")
          Text("关掉就只防系统睡眠，屏幕照常熄灭（后台下载、跑任务时省电）")
        }
        .demoHover(KeepAwakeDemoScene.display)
        .settingsAnchor(.keepAwakeDisplay)
      } header: {
        Text("屏幕")
      }
      Section {
        Toggle(isOn: scheduleBinding(\.isOn)) {
          Text("按时段自动保持唤醒")
          Text("在时段里自动开始、出了时段自动停；手动开的那一段优先")
        }
        .demoHover(KeepAwakeDemoScene.schedule)
        .settingsAnchor(.keepAwakeSchedule)
        Group {
          WeekdayRow(
            days: Binding {
              schedule.weekdays.sorted()
            } set: { days in
              update { $0.weekdays = Set(days) }
            })
          Toggle("全天", isOn: scheduleBinding(\.allDay))
          if !schedule.allDay {
            DatePicker("从", selection: clock(\.start), displayedComponents: .hourAndMinute)
            DatePicker("到", selection: clock(\.end), displayedComponents: .hourAndMinute)
          }
        }
        .disabled(!schedule.isOn)
        .opacity(schedule.isOn ? 1 : Style.disabledOpacity)
        // 哪几天、全天、从、到：演时段（一天的时间条跟着变）
        .demoHover(KeepAwakeDemoScene.schedule)
      } header: {
        InfoHeader(
          "定时",
          info: "结束早于开始就是跨过半夜（22:00 到 2:00 管到第二天凌晨）。定时跟着这台 Mac，不同步。")
      }
      appsSection
      stopsSection
      PluginAboutSection(plugin: .keepAwake)
    }
    .formStyle(.grouped)
    .settingsScrollTarget()
  }

  // MARK: 自动停（C1）

  private var stopsSection: some View {
    Section {
      SettingRow(title: "锁屏后停", subtitle: "只在「屏幕也不熄」开着时起作用") {
        Toggle("锁屏后停", isOn: $stopOnLock).toggleStyle(.accentSwitch)
      }
      .demoHover(KeepAwakeDemoScene.stopOnLock)
      .settingsAnchor(.keepAwakeStopOnLock)
      SettingRow(title: "电量低时停", subtitle: "没接电源时，开着低电量模式也停") {
        HStack(spacing: 8) {
          Picker("电量低于", selection: $threshold) {
            ForEach(KeepAwake.batteryThresholds, id: \.self) { Text(verbatim: "\($0)%").tag($0) }
          }
          .fixedSize()
          .disabled(!stopOnBattery)
          Toggle("电量低时停", isOn: $stopOnBattery).toggleStyle(.accentSwitch)
        }
      }
      .demoHover(KeepAwakeDemoScene.lowBattery)
      .settingsAnchor(.keepAwakeLowBattery)
    } header: {
      InfoHeader(
        "自动停",
        info:
          "停的时候刘海岛会说为什么。手动开的那一段停了就不再回来；定时、App 开着时的那两样只是先停着，解锁、接上电源后接着保持唤醒。屏幕照常熄时熄屏就可能自己锁屏，所以锁屏只在「屏幕也不熄」开着时才停。因为电量低停了的，电量回到比设的高 2 个百分点或接上电源才接着来。合上盖子时系统照样会睡（接着电源和外接显示器时除外），保持唤醒管不了。"
      )
    }
  }

  // MARK: 这些 App 开着时（N7）

  private var appsSection: some View {
    Section {
      List(selection: $appSelection) {
        if apps.isEmpty {
          Text("还没有添加 App").foregroundStyle(.secondary)
        }
        ForEach(apps, id: \.self) { AppListRow(bundleID: $0).tag($0) }
      }
      .listStyle(.plain)
      .scrollContentBackground(.hidden)
      .orderedListFrame(rows: apps.count)
      .onDeleteCommand(perform: removeSelectedApp)
      .demoHover(KeepAwakeDemoScene.apps)
    } header: {
      InfoHeader(
        "这些 App 开着时",
        info: "列表里的任何一个开着就保持唤醒，都退出了电脑照常睡；屏幕熄不熄照上面的「屏幕也不熄」。名单跟着这台 Mac，不同步。"
      )
      .demoHover(KeepAwakeDemoScene.apps)
      .settingsAnchor(.keepAwakeApps)
      .listEditing {
        ListEditBar(
          removeTitle: "移除所选的 App", canRemove: appSelection != nil, remove: removeSelectedApp
        ) {
          Menu {
            Menu("正在运行的 App") {
              ForEach(AppListRow.runningApps, id: \.bundleID) { app in
                Button(app.name) { addApp(app.bundleID) }
                  .disabled(apps.contains(app.bundleID))
              }
            }
            Button("选择 App…") {
              AppListRow.chooseApps(prompt: "添加", message: "选择的 App 开着时保持唤醒").forEach(addApp)
            }
          } label: {
            Image(systemName: "plus")
          }
          .menuStyle(.borderlessButton)
          .menuIndicator(.hidden)
          .help("添加 App")
        }
      }
    }
    // 导入落下了新的名单：页面跟上（偏好里是字符串数组，@AppStorage 存不了，自己读）
    .task {
      guard fixedApps == nil else { return }
      for await _ in NotificationCenter.default.notifications(
        named: UserDefaults.didChangeNotification)
      where Self.storedApps != apps {
        apps = Self.storedApps
      }
    }
  }

  private static var storedApps: [String] {
    UserDefaults.standard.stringArray(forKey: Prefs.keepAwakeApps) ?? []
  }

  /// 本 App 自己不进名单（它一直开着，等于一直保持唤醒）
  private func addApp(_ bundleID: String) {
    guard !apps.contains(bundleID), bundleID != Bundle.main.bundleIdentifier else { return }
    saveApps(apps + [bundleID])
  }

  private func removeSelectedApp() {
    guard let appSelection else { return }
    saveApps(apps.filter { $0 != appSelection })
    self.appSelection = nil
  }

  private func saveApps(_ list: [String]) {
    apps = list
    guard fixedApps == nil else { return }
    UserDefaults.standard.set(list, forKey: Prefs.keepAwakeApps)
  }

  private var schedule: KeepAwakePlan.Schedule { .decode(scheduleText) }

  private func update(_ change: (inout KeepAwakePlan.Schedule) -> Void) {
    var next = schedule
    change(&next)
    scheduleText = next.encoded
  }

  private func scheduleBinding(_ key: WritableKeyPath<KeepAwakePlan.Schedule, Bool>) -> Binding<
    Bool
  > {
    Binding {
      schedule[keyPath: key]
    } set: { value in
      update { $0[keyPath: key] = value }
    }
  }

  /// 一天里的第几分钟 ↔ 今天那个时刻（给时间选择器用）
  private func clock(_ key: WritableKeyPath<KeepAwakePlan.Schedule, Int>) -> Binding<Date> {
    Binding {
      let minutes = schedule[keyPath: key]
      return Calendar.current.date(
        bySettingHour: minutes / 60, minute: minutes % 60, second: 0, of: .now) ?? .now
    } set: { date in
      let parts = Calendar.current.dateComponents([.hour, .minute], from: date)
      update { $0[keyPath: key] = (parts.hour ?? 0) * 60 + (parts.minute ?? 0) }
    }
  }

  private func start() {
    let choice = KeepAwakePlan.presets[preset]
    keepAwake.begin(
      until: choice.minutes.map { Date.now.addingTimeInterval(Double($0 * 60)) },
      label: choice.title)
  }
}
