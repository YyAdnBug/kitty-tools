// 设置 › 刘海岛（连它的六个子页）在右边演示窗格里的画面（2026-12-18 右侧窗格推到全部页；骨架在 SettingsDemoPane.swift，
// 每一行怎么讲在 IslandSubpagePane.swift）。一小块带刘海的桌面，刘海上挂一座真的岛（Island(showing:…) 摆出来的、IslandView 画，
// 缩到 0.55）：停在哪一行，岛就摆成那一行管的样子——点刘海那一张（快捷动作、收起的菜单栏图标、最近的提示、月历和今天的日程）、
// 刘海两边的耳朵（正在播放、下一个日程、专注模式、保持唤醒）、展开的卡片（播放卡片、保持唤醒）、音量 / 专注模式 / 系统提示那一条、
// 日程开始时挂着的卡；被指的那一块描一圈（岛是一整个视图，圈按岛报回来的形体框和那一块在岛里的排法算），关着的画一圈虚线。
// 几行另摆一样东西：指针（点刘海、停在刘海上）、停多久的计时签、按下去的音量键、喇叭（响一声）、放歌的 App 窗口、触发提示的那样
// 东西（电源、电池、耳机、Wi-Fi）、边框 / 全屏卡（日程开始时）、系统自己的音量提示（关着时）。「显示在」是两块屏：笔记本和外接显示器。
// 换行时岛的样子没变就只挪圈（同一座岛）；同一行里过程走到下一步、改了设置，都在同一座岛上照岛自己的弹簧过渡（改了设置时先摆回
// 这一行「之前」的样子再演到新的）；减弱动态效果、截图自检时直接摆好。
// 一切是摆出来的：不建窗口、不给触感、不读本机的播放 / 日历 / 专注模式 / 电源，不放声音，不写偏好。

import SwiftUI

struct IslandPane: View {
  let item: SettingsItem?
  /// 一个登记项底下的哪一行：快捷动作子页里的一个动作（HotKeyAction 的 rawValue）、「选择日历」里的一个日历
  /// （IslandPane.calendarDetail）、外面的推进行（pushDetail）
  let detail: String?
  let step: Int
  @AppStorage(Prefs.islandDisplay) var display = Island.Display.notched
  @AppStorage(Prefs.islandIdleNotch) var idleNotch = false
  @AppStorage(Prefs.islandNotchClicks) var notchClicks = true
  @AppStorage(Prefs.islandHoverExpands) var hoverExpands = false
  @AppStorage(Prefs.islandHoverDelay) var hoverDelay = 0.3
  @AppStorage(Prefs.islandShowsHistory) var showsHistory = false
  @AppStorage(Prefs.islandMenuBarIcons) var menuBarIcons = true
  @AppStorage(Feature.menuBarTidy.prefsKey) var menuBarTidy = Feature.menuBarTidy.defaultOn
  @AppStorage(Prefs.islandActionOrder) var order = ""
  @AppStorage(Prefs.islandActionsOff) var actionsOff = ""
  @AppStorage(Prefs.islandNowPlaying) var nowPlaying = false
  @AppStorage(Prefs.islandTrackPeek) var trackPeek = true
  @AppStorage(Prefs.islandMediaColor) var mediaColor = Island.MediaColor.artwork.rawValue
  @AppStorage(Prefs.islandMusicFavorite) var musicFavorite = true
  @AppStorage(Prefs.islandNowPlayingHidesWhenActive) var hidesWhenActive = false
  @AppStorage(Prefs.islandNextEvent) var nextEvent = false
  @AppStorage(Prefs.islandNextEventLead) var eventLead = NextEvent.defaultLead
  @AppStorage(Prefs.islandEventAlert) var eventAlert = NextEvent.StartAlert.normal.rawValue
  @AppStorage(Prefs.islandEventChime) var eventChime = false
  @AppStorage(Prefs.islandHourlyChime) var hourlyChime = false
  @AppStorage(Prefs.islandCalendar) var monthCalendar = false
  @AppStorage(Prefs.islandCalendarDots) var calendarDots = false
  @AppStorage(Prefs.islandCalendarColors) var calendarColors = false
  @AppStorage(Prefs.islandShowDeclined) var showDeclined = false
  @AppStorage(Prefs.islandHiddenCalendars) var hiddenCalendars = ""
  @AppStorage(Prefs.islandKeyLevels) var keyLevels = false
  @AppStorage(Prefs.islandLevelStay) var levelStay = 2.2
  @AppStorage(Prefs.islandLevelAccent) var levelAccent = false
  @AppStorage(Prefs.islandLevelPercent) var levelPercent = false
  @AppStorage(Prefs.islandFocus) var focus = true
  @AppStorage(Prefs.islandFocusPinned) var focusPinned = true
  @AppStorage(Prefs.islandFocusSleepSound) var sleepSound = false
  @AppStorage(Prefs.islandFocusWaveform) var focusWaveform = false
  @AppStorage(Prefs.islandFocusQuiet) var focusQuiet = false
  @AppStorage(Prefs.islandNoticePower) var noticePower = false
  @AppStorage(Prefs.islandNoticeBattery) var noticeBattery = false
  @AppStorage(Prefs.islandNoticeHeadphones) var noticeHeadphones = false
  @AppStorage(Prefs.islandNoticeNetwork) var noticeNetwork = false
  @AppStorage(Prefs.islandNoticeLowPower) var noticeLowPower = false
  @Environment(\.accessibilityReduceMotion) private var reduceMotion
  @Environment(\.paneStaged) private var staged
  /// 现在挂着的那座岛、它摆的是什么样子（照哪些设置）
  @State private var island: Island?
  @State private var built: Built?
  /// 岛报回来的形体框（岛的画布坐标）：Island.shapeFrame 不被观察，换了样子后读回来
  @State private var shape = CGRect.zero

  /// 画面里能被指的几块
  enum Spot: Hashable {
    /// 岛上的：整座岛、刘海、那一张、快捷动作那一排、其中一个、最近的提示、菜单栏图标、月历（整块 / 日子 / 今天的日程）、
    /// 播放卡片上的收藏和跳动条 / 进度条、右耳、音量那一条的右半截
    case island, notch, board, quick, action, history, icons, month, grid, agenda, heart, bars
    case rightEar, rightWing
    /// 岛外面的：屏幕（显示在）、喇叭、日程开始时的边框 / 全屏卡、系统自己的音量提示
    case screen, sound, alert, hud
  }

  /// 外面推进行的 detail：停在「正在播放 ›」这一行上，画面同子页里那个主开关
  static let pushDetail = "push"

  /// 「选择日历」里一个日历的 detail：编号和颜色（#RRGGBB）
  static func calendarDetail(id: String, color: CGColor?) -> String {
    let srgb = color.flatMap { NSColor(cgColor: $0)?.usingColorSpace(.sRGB) }
    let hex = srgb.map {
      String(
        format: "%02X%02X%02X", Int($0.redComponent * 255), Int($0.greenComponent * 255),
        Int($0.blueComponent * 255))
    }
    return "calendar:\(id)#\(hex ?? "")"
  }

  /// 拆回来：编号、颜色（读不出来是灰）
  static func calendar(_ detail: String?) -> (id: String, color: NSColor)? {
    guard let detail, detail.hasPrefix("calendar:"),
      let mark = detail.lastIndex(of: "#")
    else { return nil }
    let id = String(detail[detail.index(detail.startIndex, offsetBy: 9)..<mark])
    let hex = UInt32(detail[detail.index(after: mark)...], radix: 16)
    let color =
      hex.map {
        NSColor(
          srgbRed: Double(($0 >> 16) & 0xFF) / 255, green: Double(($0 >> 8) & 0xFF) / 255,
          blue: Double($0 & 0xFF) / 255, alpha: 1)
      } ?? .systemGray
    return (id, color)
  }

  // MARK: 岛摆成什么样

  /// 一座岛的样子（同一个样子、同样的设置 = 同一座岛，换行时只挪圈）
  enum Look: Hashable {
    /// 空着的刘海（peek：指针停在上面鼓起）
    case notch(peek: Bool)
    /// 主显示器上画出来的刘海（空闲时也显示照设置）
    case idle(peek: Bool)
    /// 点刘海那一张（open：开着；peek：关着、指针停在刘海上）
    case board(Board, open: Bool, peek: Bool)
    /// 刘海两边挂着一个活动
    case ears(Wing, peek: Bool)
    /// 活动展开成卡片
    case card(Wing)
    /// 换到第二首、垂下一条歌名
    case glance
    /// 音量、专注模式、系统提示那一条（刘海两边各伸出一截）
    case level(Level)
    /// 断网的那一行提示
    case network
    /// 日程开始时岛上挂着的卡（边框那一档）
    case pinned
  }

  enum Board: Hashable {
    /// 外面：快捷动作、收起的菜单栏图标、最近的提示（照设置）
    case outer
    /// 日程与月历：快捷动作和月历（月历那一行照「显示月历」，别的几行一直画月历）
    case calendar(month: Bool)
  }

  enum Wing: Hashable {
    /// 正在放的一首：第几首、切到放歌的 App 收起来、右耳换成专注模式的图标
    case media(song: Int, hidden: Bool, mark: Bool)
    /// 还有几分钟开始的日程、已经开始的
    case event(minutes: Int)
    case started
    case awake
    case focus
  }

  enum Level: Hashable { case volume, focus, sleep, power, battery, headphones, lowPower }

  private struct Built: Equatable {
    var look: Look
    var values: [String]
  }

  /// 读到的这些设置（和「选择日历」里停着的那个日历：今天的日程列不列它）：变了就照新的重摆
  private var values: [String] {
    [
      "\(idleNotch)", "\(showsHistory)", "\(menuBarIcons)", "\(menuBarTidy)", order, actionsOff,
      mediaColor, "\(musicFavorite)", "\(eventLead)", "\(monthCalendar)", "\(calendarDots)",
      "\(calendarColors)", "\(showDeclined)", hiddenCalendars, "\(levelAccent)", "\(levelPercent)",
      Self.calendar(detail) == nil ? "" : detail ?? "",
    ]
  }

  /// 这一行此刻的样子（过程类按 step 走；不是过程的行是最后那一步）
  var look: Look {
    let wing = Wing.media(song: 0, hidden: false, mark: false)
    // 「选择日历」里的一个日历：月历旁边列不列它的日程
    if Self.calendar(detail) != nil {
      return .board(.calendar(month: true), open: true, peek: false)
    }
    switch item {
    case .islandIdleNotch?: return .idle(peek: false)
    case .islandNotchClicks?:
      return .board(.outer, open: step >= 1 && notchClicks, peek: step == 0 || !notchClicks)
    case .islandHoverExpands?, .islandHoverDelay?:
      return step >= 1 && hoverExpands ? .card(.awake) : .ears(.awake, peek: true)
    case .islandShowsHistory?, .islandMenuBarIcons?, .islandActions?, .islandShelf?, nil:
      return .board(.outer, open: true, peek: false)
    case .islandNowPlaying?: return nowPlaying ? .ears(wing, peek: false) : .notch(peek: false)
    case .islandTrackPeek?:
      if step == 0 { return .ears(wing, peek: false) }
      return trackPeek ? .glance : .ears(.media(song: 1, hidden: false, mark: false), peek: false)
    case .islandMediaColor?, .islandMusicFavorite?: return .card(wing)
    case .islandHidesWhenActive?:
      return .ears(.media(song: 0, hidden: step >= 1 && hidesWhenActive, mark: false), peek: false)
    case .islandNextEvent?:
      return nextEvent ? .ears(.event(minutes: 35), peek: false) : .notch(peek: false)
    case .islandNextEventLead?: return .ears(.event(minutes: eventLead), peek: false)
    case .islandEventAlert?: return alert == .glow ? .pinned : .ears(.started, peek: false)
    case .islandEventChime?: return .ears(.started, peek: false)
    case .islandHourlyChime?: return .notch(peek: false)
    case .islandCalendar?: return .board(.calendar(month: monthCalendar), open: true, peek: false)
    case .islandCalendarDots?, .islandCalendarColors?, .islandShowDeclined?:
      return .board(.calendar(month: true), open: true, peek: false)
    case .islandKeyLevels?: return keyLevels ? .level(.volume) : .notch(peek: false)
    // 第 0 步空着、第 1 步按下音量键冒出来、停那么久、第 2 步收回；最后一步（不演时）摆回冒出来的样子
    case .islandLevelStay?: return step % 2 == 1 ? .level(.volume) : .notch(peek: false)
    case .islandLevelAccent?, .islandLevelPercent?: return .level(.volume)
    case .islandFocus?: return step >= 1 && focus ? .level(.focus) : .notch(peek: false)
    case .islandFocusPinned?:
      if step == 0 { return .level(.focus) }
      return focusPinned ? .ears(.focus, peek: false) : .notch(peek: false)
    case .islandFocusSleepSound?: return step >= 1 ? .level(.sleep) : .notch(peek: false)
    case .islandFocusWaveform?:
      return .ears(.media(song: 0, hidden: false, mark: focusWaveform), peek: false)
    case .islandFocusQuiet?:
      return step >= 1 && !focusQuiet ? .level(.power) : .ears(.focus, peek: false)
    case .islandNoticePower?: return notice(.power, on: noticePower)
    case .islandNoticeBattery?: return notice(.battery, on: noticeBattery)
    case .islandNoticeHeadphones?: return notice(.headphones, on: noticeHeadphones)
    case .islandNoticeNetwork?:
      return step >= 1 && noticeNetwork ? .network : .notch(peek: false)
    case .islandNoticeLowPower?: return notice(.lowPower, on: noticeLowPower)
    default: return .notch(peek: false)
    }
  }

  private func notice(_ level: Level, on: Bool) -> Look {
    step >= 1 && on ? .level(level) : .notch(peek: false)
  }

  private var alert: NextEvent.StartAlert { NextEvent.StartAlert(rawValue: eventAlert) ?? .normal }

  /// 改了设置时从哪个样子演过来（不是过程的行「之前」的样子）
  private static func before(_ look: Look) -> Look? {
    switch look {
    case .board(let board, true, _): .board(board, open: false, peek: false)
    case .ears(.media(let song, _, true), _):
      .ears(.media(song: song, hidden: false, mark: false), peek: false)
    case .ears, .level, .network: .notch(peek: false)
    case .card(let wing): .ears(wing, peek: false)
    case .idle: .idle(peek: true)
    case .pinned: .ears(.event(minutes: 0), peek: false)
    default: nil
    }
  }

  // MARK: 画面

  static let size = SettingsPaneCard.picture
  /// 岛缩多少（同通用页刘海上的提示 PaneNotice）
  static let scale: CGFloat = 0.55
  static let geometry = Island.Geometry.notch(width: Island.drawnNotchWidth, height: notchHeight)
  static let notchHeight: CGFloat = 24

  /// 那一张上列的两条提示（摆的，不是这台 Mac 的）
  static var records: [Island.Record] {
    [
      Island.Record(
        content: .init(
          title: "已复制", detail: "https://example.com", tone: .success,
          symbol: "checkmark.circle.fill", leading: .tone), actions: [],
        at: .now.addingTimeInterval(-60)),
      Island.Record(
        content: .init(
          title: "已存储", detail: "截图.png", tone: .success,
          symbol: "checkmark.circle.fill",
          leading: .color(.systemTeal)), actions: [], at: .now.addingTimeInterval(-600)),
    ]
  }

  var body: some View {
    ZStack(alignment: .topLeading) {
      if item == .islandDisplay {
        displayScene
      } else {
        PaneDesk()
        under
        if let island {
          IslandPaneMount(island: island)
            .paneDim(in: Self.islandSpots)
        }
        spots
        over
      }
    }
    .frame(width: Self.size.width, height: Self.size.height, alignment: .topLeading)
    .clipped()
    .animation(reduceMotion ? nil : Style.Motion.settle.curve, value: display)
    .onAppear { sync() }
    .onChange(of: Built(look: look, values: values)) { sync() }
    // 岛的形体框不被观察：换了样子后过一会儿读回来（目标值当场就有，读几次等内容排好）
    .task(id: built) { await readShape() }
    .accessibilityHidden(true)
  }

  private static let islandSpots: [AnyHashable] = [
    Spot.island, Spot.notch, Spot.board, Spot.quick, Spot.action, Spot.history, Spot.icons,
    Spot.month, Spot.grid, Spot.agenda, Spot.heart, Spot.bars, Spot.rightEar, Spot.rightWing,
  ]

  /// 动不动（截图自检、减弱动态效果时直接摆好）
  private var animates: Bool { staged == nil && !reduceMotion }

  /// 摆到现在这一行、这一步：样子没变就不动（只挪圈）；同一行走到下一步、改了设置，在同一座岛上演过去；别的情况直接建
  private func sync() {
    let next = Built(look: look, values: values)
    guard next != built else { return }
    let old = built
    built = next
    guard animates, let island, let old else {
      island = make(next.look)
      return
    }
    if old.values == next.values {
      if Self.canAdvance(from: old.look, to: next.look) {
        withAnimation(Style.Motion.island.animation(reduced: false)) {
          advance(island, from: old.look, to: next.look)
        }
      } else {
        self.island = make(next.look)
      }
      return
    }
    // 改了设置：开着的那一张在原地换（列不列提示、快捷动作的先后、月历和今天的日程）
    if old.look == next.look, case .board(let board, true, _) = next.look {
      withAnimation(Style.Motion.island.animation(reduced: false)) { fill(island, board) }
      return
    }
    // 别的：先摆回这一行「之前」的样子（照新的设置），再演到新的样子
    guard let before = Self.before(next.look), Self.canAdvance(from: before, to: next.look) else {
      self.island = make(next.look)
      return
    }
    let fresh = make(before)
    self.island = fresh
    Task {
      try? await Task.sleep(for: .milliseconds(160))
      guard self.island === fresh, built == next else { return }
      withAnimation(Style.Motion.island.animation(reduced: false)) {
        advance(fresh, from: before, to: next.look)
      }
    }
  }

  private func readShape() async {
    for _ in 0..<8 {
      if let island, island.shapeFrame != shape {
        let frame = island.shapeFrame
        if shape == .zero || !animates {
          shape = frame
        } else {
          withAnimation(Style.Motion.glide.animation(reduced: false)) { shape = frame }
        }
      }
      try? await Task.sleep(for: .milliseconds(60))
    }
  }

  // MARK: 建岛

  /// 直接建成这个样子
  private func make(_ look: Look) -> Island {
    switch look {
    case .notch(let peek):
      return plain(peek: peek)
    case .idle(let peek):
      return Island(
        showing: nil, geometry: Self.geometry, peeking: peek, drawnNotch: true,
        idleNotch: idleNotch)
    case .board(let board, let open, let peek):
      let island = makeBoard(board)
      if !open {
        island.isOpen = false
        island.isBoardOpen = false
      }
      island.isPeeking = peek && !open
      return island
    case .ears(let wing, let peek):
      let island = Island(
        showing: nil, geometry: Self.geometry, activities: [activity(wing)], drawnNotch: true,
        idleNotch: true)
      if case .media(_, let hidden, let mark) = wing {
        if hidden { island.isShowingWings = false }
        if mark { island.focusMark = Self.focusMark }
      }
      island.isPeeking = peek
      return island
    case .card(let wing):
      let island = make(.ears(wing, peek: false))
      island.expandActivity()
      return island
    case .glance:
      let island = make(.ears(.media(song: 1, hidden: false, mark: false), peek: false))
      glance(on: island)
      return island
    case .level(let level):
      let island = plain(peek: false)
      island.showLevel(self.level(level))
      return island
    case .network:
      let island = plain(peek: false)
      island.apply(Self.offline, actions: [])
      return island
    case .pinned:
      let island = plain(peek: false)
      island.apply(Self.started, actions: Self.startedActions)
      return island
    }
  }

  /// 在同一座岛上演得过去的几步
  private static func canAdvance(from old: Look, to new: Look) -> Bool {
    switch (old, new) {
    case (.notch(false), .notch(true)), (.idle(true), .idle(false)): true
    case (.board(let a, false, _), .board(let b, true, _)): a == b
    case (.ears(let a, _), .card(let b)): a == b
    case (.notch, .ears(_, false)): true
    case (.ears(.media(0, false, false), _), .glance): true
    case (.ears(.media(let a, false, _), _), .ears(.media(let b, true, _), _)): a == b
    case (.ears(.media(let a, _, false), _), .ears(.media(let b, _, true), _)): a == b
    case (.notch, .level), (.ears(.focus, _), .level(.power)), (.level, .notch): true
    case (.level(.focus), .ears(.focus, false)): true
    case (.notch, .network), (.ears(.event, _), .pinned), (.ears(.event, _), .ears(.started, _)):
      true
    default: false
    }
  }

  /// 演一步（外面包着 island 那条弹簧）；只调 canAdvance 认了的
  private func advance(_ island: Island, from old: Look, to new: Look) {
    switch new {
    case .notch(true): island.isPeeking = true
    case .notch(false): island.dismiss()
    case .idle: island.isPeeking = false
    case .board:
      island.isPeeking = false
      island.isOpen = true
      island.isBoardOpen = true
    case .card: island.expandActivity()
    case .glance:
      island.activities = [activity(.media(song: 1, hidden: false, mark: false))]
      glance(on: island)
    case .ears(let wing, _):
      if case .level = old { island.dismiss() }
      // 同一首歌：只改收没收、右耳画什么
      if case .ears(.media, _) = old, case .media(_, let hidden, let mark) = wing {
        if hidden {
          island.activities[0].onWings = false
          island.isShowingWings = false
        }
        if mark { island.focusMark = Self.focusMark }
        return
      }
      island.activities = [activity(wing)]
      island.isShowingWings = true
      if case .media(_, _, true) = wing { island.focusMark = Self.focusMark }
    case .level(let level): island.showLevel(self.level(level))
    case .network: island.apply(Self.offline, actions: [])
    case .pinned: island.apply(Self.started, actions: Self.startedActions)
    }
  }

  /// 空着的岛：一块刘海
  private func plain(peek: Bool) -> Island {
    let island = Island(
      showing: nil, geometry: Self.geometry, peeking: peek, drawnNotch: true, idleNotch: true)
    island.levelAccent = levelAccent
    island.levelPercent = levelPercent
    return island
  }

  /// 那一张（开着）
  private func makeBoard(_ board: Board) -> Island {
    let island = Island(
      showing: nil, geometry: Self.geometry, board: Self.records, drawnNotch: true,
      idleNotch: true)
    fill(island, board)
    return island
  }

  /// 那一张上的东西：快捷动作照设置里的先后和开关（关着的功能不出）；最近的提示、收起的菜单栏图标、月历照各自的开关
  private func fill(_ island: Island, _ board: Board) {
    let calendar: Bool
    switch board {
    case .outer:
      calendar = false
      island.showsHistory = showsHistory
    case .calendar(let month):
      calendar = month
      island.showsHistory = false
    }
    island.quickActions = shownActions.map { Island.Action($0.titleResource, symbol: $0.symbol) {} }
    island.calendarDay = calendar ? .now : nil
    island.agenda = calendar ? agenda : nil
    // 摆出来的几个图标：这台 Mac 上一直开着的系统 App（画得出图标），不读真的菜单栏
    island.menuBarIcons =
      board == .outer && listsIcons
      ? Self.iconApps.enumerated().map {
        Island.MenuBarIcon(id: "\($0.offset)", name: "", bundleID: $0.element) {}
      } : []
  }

  /// 那一张上有没有那一排菜单栏图标（菜单栏收纳添加着、开关开着）
  private var listsIcons: Bool { menuBarTidy && menuBarIcons }

  private static let iconApps = [
    "com.apple.finder", "com.apple.controlcenter", "com.apple.Spotlight", "com.apple.dock",
    "com.apple.systemuiserver",
  ]

  /// 那一张上开着的快捷动作（同设置里那一排：功能关着的、关掉的不出）
  var shownActions: [HotKeyAction] {
    let off = HotKeyAction.islandOff(actionsOff)
    return HotKeyAction.islandOrder(order).filter { $0.isActive && !off.contains($0) }
  }

  /// 今天的日程（摆的）：开着「用日历的颜色」时行首带日历的颜色；已拒绝的那一条只在开着「显示已拒绝的日程」时列；
  /// 「选择日历」里停着的那个日历关掉了，它的那一条不列
  private var agenda: Island.Agenda {
    let today = Calendar.current.component(.day, from: .now)
    var items: [Island.AgendaItem] = []
    if let pick = Self.calendar(detail) {
      if !hiddenCalendars.split(separator: "\n").contains(where: { $0 == pick.id }) {
        items.append(
          Island.AgendaItem(
            id: "pick", title: String(localized: "周会"), time: "10:00", color: pick.color.cgColor))
      }
      items.append(
        Island.AgendaItem(
          id: "other", title: String(localized: "设计评审"), time: "14:30",
          color: NSColor.systemTeal.cgColor))
    } else {
      if showDeclined {
        items.append(
          Island.AgendaItem(
            id: "declined", title: String(localized: "午餐分享会"), time: "12:00",
            color: calendarColors ? NSColor.systemOrange.cgColor : nil))
      }
      items.append(
        Island.AgendaItem(
          id: "review", title: String(localized: "设计评审"), time: "14:30",
          color: calendarColors ? NSColor.systemTeal.cgColor : nil))
      items.append(
        Island.AgendaItem(
          id: "sync", title: String(localized: "周会"), time: "16:00",
          color: calendarColors ? NSColor.systemPurple.cgColor : nil))
    }
    let busy: Set<Int> = calendarDots ? Set([3, 8, 12, 17, 23, 26].filter { $0 != today }) : []
    return Island.Agenda(items: items, busy: busy)
  }

  /// 挂在两边的活动（摆的）
  private func activity(_ wing: Wing) -> Island.Activity {
    switch wing {
    case .media(let song, let hidden, _):
      var playing = media(song: song)
      if hidden { playing.onWings = false }
      return playing
    case .event(let minutes):
      return Island.Activity(
        id: "settings-preview-event", kind: .event, title: String(localized: "周会"),
        detail: "10:00–10:30", symbol: "calendar",
        trailing: .countdown(to: .now.addingTimeInterval(Double(minutes) * 60 + 30)),
        color: calendarColors ? .systemTeal : nil)
    case .started:
      return Island.Activity(
        id: "settings-preview-event", kind: .event,
        title: String(localized: "已开始：\(String(localized: "周会"))"), detail: "10:00–10:30",
        symbol: "calendar", trailing: .elapsed(since: .now.addingTimeInterval(-40)),
        color: calendarColors ? .systemTeal : nil)
    case .awake:
      return KeepAwake.activity(until: .now.addingTimeInterval(3600), display: true) {}
    case .focus:
      return SystemFocus.activity(Self.doNotDisturb)
    }
  }

  /// 正在放的一首（摆的；封面是一块渐变，不读用户的东西）：第 0 首、换歌后的第 1 首。跳动条、进度条的颜色照设置
  private func media(song: Int) -> Island.Activity {
    let colors: [NSColor] = song == 0 ? [.systemPink, .systemOrange] : [.systemTeal, .systemBlue]
    let cover = NSImage(size: NSSize(width: 64, height: 64), flipped: false) { rect in
      NSGradient(colors: colors)?.draw(in: rect, angle: 45)
      return true
    }
    let title = song == 0 ? "Kitty" : "Whisker"
    let snapshot = NowPlayingSnapshot(
      bundleID: NowPlayingFallback.musicID, parentBundleID: nil, appName: "", title: title,
      artist: "Kitty Tools", album: "", duration: 240, elapsed: song == 0 ? 84 : 3,
      timestamp: .now, rate: 1, isPlaying: true, canPrevious: true, canNext: true, canSeek: true,
      shuffle: nil, repeatMode: nil, artworkID: "preview-\(song)", artwork: nil)
    let style = Island.MediaColor(rawValue: mediaColor) ?? .artwork
    return Island.Activity(
      id: NowPlaying.activityID, kind: .media, title: title, detail: snapshot.artist,
      symbol: "music.note",
      media: Island.Media(
        snapshot: snapshot, artwork: cover,
        tint: NowPlaying.tint(artwork: ArtworkTint.color(of: cover), style: style), appIcon: nil,
        send: { _ in }, seek: { _ in }, open: {}))
  }

  /// 换歌时垂下的那一条歌名（同 NowPlaying.glance）
  private func glance(on island: Island) {
    guard let playing = island.activities.first, let media = playing.media else { return }
    island.glance(
      NowPlaying.activityID, title: media.snapshot.title, detail: media.snapshot.artist,
      symbol: "music.note", leading: media.artwork.map { .thumbnail($0) } ?? .tone)
  }

  /// 那一条（一直留着，收不收由这一行的步数管）
  private func level(_ level: Level) -> Island.Level {
    var shown: Island.Level =
      switch level {
      case .volume: Island.Level(kind: .volume, fraction: 0.625)
      case .focus: SystemFocus.level(Self.doNotDisturb, on: true)
      case .sleep: SystemFocus.level(Self.sleepMode, on: true)
      case .power: SystemNotices.powerLevel(plugged: true, percent: 64, low: false)
      case .battery: SystemNotices.powerLevel(plugged: false, percent: 20, low: true)
      case .headphones:
        Island.Level(
          kind: .device, fraction: 0.8, glyph: Headphones.symbol(named: "AirPods Pro"))
      case .lowPower: SystemNotices.lowPowerLevel(on: true)
      }
    shown.stay = .seconds(3600)
    return shown
  }

  /// 勿扰 / 睡眠（摆的模式）
  static let doNotDisturb = SystemFocus.Mode(
    id: "com.apple.donotdisturb.mode.default", name: "Do Not Disturb", symbol: "moon.fill",
    tint: "systemIndigoColor")
  static let sleepMode = SystemFocus.Mode(
    id: "com.apple.sleep.sleep-mode", name: "Sleep", symbol: "bed.double.fill",
    tint: "systemTealColor")

  static var focusMark: Island.FocusMark {
    Island.FocusMark(symbol: "moon.fill", tint: SystemFocus.color(named: "systemIndigoColor"))
  }

  /// 断网那一行（一直留着）
  private static var offline: Island.Content {
    var content = Island.Content(
      title: "网络断开了", tone: .warning, symbol: "wifi.slash", leading: .tone)
    content.dwell = 3600
    return content
  }

  /// 日程开始时挂在岛上的卡（边框那一档；同 NextEvent.alert）
  private static var started: Island.Content {
    var content = Island.Content(
      title: "\(String(localized: "已开始：\(String(localized: "周会"))"))", detail: "10:00–10:30",
      tone: .info, symbol: "calendar", leading: .tone)
    content.isPinned = true
    content.dwell = 3600
    return content
  }

  private static var startedActions: [Island.Action] {
    [Island.Action("知道了") {}, Island.Action("加入会议") {}]
  }
}

// MARK: 每一行怎么讲（外面那一页；六个子页在 IslandSubpagePane.swift）

extension IslandPane {
  static func point(_ item: SettingsItem?, detail: String?) -> PanePoint {
    // 外面的推进行：画面、那一句同子页里的主开关，标题是子页的名字
    if detail == pushDetail, let item, case .subpage(let subpage) = item.place {
      var point = point(item, detail: nil)
      point.title = subpage.title
      return point
    }
    switch item {
    case .islandDisplay?:
      return PanePoint(
        spot: Spot.screen, tag: "刘海岛在这块屏",
        note: "有刘海的 Mac 挂在刘海上；选主显示器时，它没有刘海就在菜单栏正中画一个。")
    case .islandIdleNotch?:
      return PanePoint(
        spot: Spot.notch, tag: "画出来的刘海", note: "主显示器没有刘海时，空闲也在菜单栏正中留一块黑色刘海；关着时停上去才长出来。")
    case .islandNotchClicks?:
      return PanePoint(
        spot: Spot.island, tag: "那一张", note: "点刘海或两指往下滑，打开快捷动作那一张；刘海两边挂着东西时先打开它的卡片。",
        beats: [900, 2400])
    case .islandHoverExpands?:
      return PanePoint(
        spot: Spot.island, tag: "停在这里", note: "刘海两边挂着东西时，指针停一下就展开成卡片；关着时只鼓起一点，点了才展开。",
        beats: [900, 2400])
    case .islandHoverDelay?:
      let delay = UserDefaults.standard.object(forKey: Prefs.islandHoverDelay) as? Double ?? 0.3
      return PanePoint(
        spot: Spot.island, tag: "停这么久就展开", note: "指针在刘海上停多久才展开；短了，路过时容易误打开。",
        beats: [Int(delay * 1000) + 600, 2400])
    case .islandShowsHistory?:
      return PanePoint(
        spot: Spot.history, tag: "最近的提示", note: "那一张下面列出这次打开以来的提示，新的在前；不列也照常弹提示。")
    case .islandMenuBarIcons?:
      return PanePoint(spot: Spot.icons, tag: "收起的菜单栏图标", note: "菜单栏收纳收起来的图标排成一排，点一个打开它的菜单。")
    case .islandShelf?:
      return PanePoint(
        spot: Spot.board, tag: "点刘海那一张", note: "拖着文件靠近刘海，岛长出一格，松手就放进去；点刘海那一张上能打开、拖走、共享。")
    case .islandActions?:
      if let action = detail.flatMap(HotKeyAction.init(rawValue:)) {
        return PanePoint(
          spot: Spot.action, tag: "\(String(localized: action.titleResource))",
          note: "在那一排上的样子；关掉的、功能关着的不出现在那一排。")
      }
      return PanePoint(spot: Spot.quick, tag: "快捷动作", note: "点刘海叫出的这一排：开哪几个、什么先后，拖动调整。")
    default:
      if let point = subpagePoint(item, detail: detail) { return point }
      return PanePoint(
        title: "刘海岛现在的样子", note: "停在左边任意一行上，这里就指给你看它管的是哪一块。")
    }
  }
}

// MARK: 岛以外的几样、描圈的位置

extension IslandPane {
  /// 垫在岛下面的：日程开始时四边亮的那一圈、切过去的放歌 App 窗口
  @ViewBuilder fileprivate var under: some View {
    if item == .islandEventAlert, alert == .glow {
      PaneGlowBorder().paneSpot(Spot.alert, also: [Spot.island])
    }
    if item == .islandHidesWhenActive {
      PanePlayerWindow()
        .opacity(step >= 1 ? 1 : 0)
        .offset(x: 58, y: step >= 1 ? 40 : 56)
        .paneDim(in: [])
    }
  }

  /// 盖在岛上面的：指针、停多久的计时签、音量键、喇叭、触发提示的那样东西、系统自己的音量提示、全屏卡
  @ViewBuilder fileprivate var over: some View {
    switch item {
    case .islandNotchClicks?:
      if step == 0 || !notchClicks { cursor(at: CGPoint(x: Self.size.width / 2 + 6, y: 5)) }
    case .islandHoverExpands?, .islandHoverDelay?:
      cursor(at: CGPoint(x: Self.size.width / 2 - 62, y: 5))
      if item == .islandHoverDelay, step == 0 {
        PaneIslandTag(text: "停 \(hoverDelay.formatted()) 秒", symbol: "timer")
          .position(x: Self.size.width / 2 - 52, y: 36)
      }
    case .islandKeyLevels?, .islandLevelStay?, .islandLevelAccent?, .islandLevelPercent?:
      let pressed = item != .islandLevelStay || step % 2 == 1
      DemoKey(held: pressed, lit: pressed) {
        Image(systemName: "speaker.wave.2.fill").font(.system(size: 9, weight: .semibold))
          .frame(width: 26, height: 20)
      }
      .position(x: 30, y: Self.size.height - 30)
      if item == .islandKeyLevels, !keyLevels {
        PaneSystemVolume().paneSpot(Spot.island)
          .position(x: Self.size.width / 2, y: Self.size.height - 50)
      }
      if item == .islandLevelStay {
        PaneIslandTag(
          text: "停 \(levelStay == 2.2 ? "2" : levelStay.formatted()) 秒", symbol: "timer"
        )
        .opacity(step % 2 == 1 ? 1 : 0.45)
        .position(x: Self.size.width / 2, y: 34)
      }
    case .islandEventChime?:
      PaneIslandSound(on: eventChime).paneSpot(Spot.sound)
        .position(x: Self.size.width / 2 + 92, y: 28)
    case .islandHourlyChime?:
      VStack(alignment: .trailing, spacing: 4) {
        Text(verbatim: "11:00").font(.system(size: 6.5, weight: .bold)).monospacedDigit()
          .foregroundStyle(Style.onBrand)
          .padding(.horizontal, 3)
          .frame(height: 9)
          .background(Style.brand, in: Capsule())
        PaneIslandSound(on: hourlyChime)
      }
      .paneSpot(Spot.sound)
      .frame(width: 60, alignment: .trailing)
      .position(x: Self.size.width - 34, y: 22)
    case .islandFocusSleepSound?:
      PaneIslandSound(on: sleepSound).opacity(step >= 1 ? 1 : 0.4)
        .paneSpot(Spot.sound)
        .position(x: Self.size.width / 2, y: 40)
    case .islandFocusQuiet?:
      PaneTrigger(symbol: "bolt.fill", tint: Color(nsColor: .systemGreen), shown: step >= 1)
    case .islandNoticePower?:
      PaneTrigger(symbol: "bolt.fill", tint: Color(nsColor: .systemGreen), shown: step >= 1)
    case .islandNoticeBattery?:
      PaneTrigger(symbol: "battery.25percent", tint: Color(nsColor: .systemRed), shown: step >= 1)
    case .islandNoticeHeadphones?:
      PaneTrigger(symbol: "airpodspro", tint: .primary, shown: step >= 1)
    case .islandNoticeNetwork?:
      PaneTrigger(symbol: "wifi.slash", tint: .primary, shown: step >= 1)
    case .islandNoticeLowPower?:
      PaneTrigger(
        symbol: "battery.50percent", tint: Color(nsColor: .systemYellow), shown: step >= 1)
    case .islandEventAlert?:
      if alert == .full { PaneFullScreenCard().paneSpot(Spot.alert, also: [Spot.island]) }
    default: EmptyView()
    }
  }

  private func cursor(at point: CGPoint) -> some View {
    StageCursor().position(x: point.x + 5, y: point.y + 7)
  }

  /// 能被指的那几块：岛画布上的框换算到画面上，摆一块透明的挂 paneSpot；关着的那一块画一圈虚线
  @ViewBuilder fileprivate var spots: some View {
    ForEach(marks, id: \.spot) { mark in
      let rect = IslandPaneMount.picture(mark.rect)
      Group {
        if mark.ghost { PaneGhost(radius: 6) } else { Color.clear }
      }
      .frame(width: max(rect.width, 1), height: max(rect.height, 1))
      .paneSpot(mark.spot)
      .offset(x: rect.minX, y: rect.minY)
      .allowsHitTesting(false)
    }
  }

  fileprivate struct Mark {
    var spot: Spot
    var rect: CGRect
    var ghost = false
  }

  /// 岛上各块在岛的画布上的框：整座岛是岛报回来的形体框；那一张、播放卡片里的几块照它们的排法算（IslandBoard、
  /// IslandCalendar、IslandMediaCard 的边距和尺寸）；关着的那一块摆在它会出现的地方
  fileprivate var marks: [Mark] {
    let notchHeight = Self.notchHeight
    let middle = Island.canvasWidth / 2
    let notch = CGRect(x: middle - 90, y: 0, width: 180, height: notchHeight)
    let ears = CGRect(
      x: middle - 90 - Island.wing, y: 0, width: 180 + Island.wing * 2, height: notchHeight)
    var marks = [Mark(spot: .notch, rect: notch, ghost: item == .islandIdleNotch && !idleNotch)]
    if let ghost = ghost(ears: ears) {
      marks.append(Mark(spot: .island, rect: ghost, ghost: true))
    }
    // 别的几块按岛报回来的形体框摆：还没读回来时先不描
    guard shape != .zero else { return marks }
    let shape = shape
    // 关着「显示在刘海上」时被指的是系统自己的音量提示（它自己挂着那一圈），岛不算
    if !marks.contains(where: { $0.spot == .island }), item != .islandKeyLevels || keyLevels {
      marks.append(Mark(spot: .island, rect: shape))
    }
    // 日程开始时「照常」：开始的那一刻就是刘海两边挂着的那个日程
    if item == .islandEventAlert, alert == .normal {
      marks.append(Mark(spot: .alert, rect: shape))
    }
    switch look {
    case .board(let board, true, _): marks += boardMarks(board, shape: shape)
    case .card(.media):
      let heart = CGRect(
        x: shape.maxX - 20 - 18 - 10 - 24, y: notchHeight + 16, width: 24, height: 24)
      marks.append(Mark(spot: .heart, rect: heart, ghost: !musicFavorite))
      // 跳动条到进度条：右上角那几根和下面那一条
      marks.append(
        Mark(
          spot: .bars,
          rect: CGRect(
            x: shape.minX + 16, y: notchHeight + 14, width: shape.width - 32, height: 92)))
    case .ears(.media, _):
      marks.append(
        Mark(
          spot: .rightEar,
          rect: CGRect(x: shape.maxX - Island.wing, y: 0, width: Island.wing, height: notchHeight)))
    case .level:
      let wing = max((shape.width - 180) / 2, 0)
      marks.append(
        Mark(
          spot: .rightWing,
          rect: CGRect(x: shape.maxX - wing, y: 0, width: wing, height: shape.height)))
    default: break
    }
    return marks
  }

  /// 那一行管的那样东西这会儿不在（关着、收起了）：它会出现在哪
  private func ghost(ears: CGRect) -> CGRect? {
    let level = CGRect(x: Island.canvasWidth / 2 - 180, y: 0, width: 360, height: Self.notchHeight)
    let off: Bool
    var rect = ears
    switch item {
    case .islandNowPlaying?: off = !nowPlaying
    case .islandNextEvent?: off = !nextEvent && Self.calendar(detail) == nil
    case .islandHidesWhenActive?: off = step >= 1 && hidesWhenActive
    case .islandFocusPinned?: off = step >= 1 && !focusPinned
    case .islandFocus?:
      off = step >= 1 && !focus
      rect = level
    case .islandNoticePower?, .islandNoticeBattery?, .islandNoticeHeadphones?,
      .islandNoticeLowPower?:
      off = step >= 1 && !noticeOn
      rect = level
    case .islandNoticeNetwork?:
      off = step >= 1 && !noticeNetwork
      rect = CGRect(
        x: Island.canvasWidth / 2 - 130, y: 0, width: 260, height: Self.notchHeight + Island.chin)
    default: off = false
    }
    return off ? rect : nil
  }

  private var noticeOn: Bool {
    switch item {
    case .islandNoticePower?: noticePower
    case .islandNoticeBattery?: noticeBattery
    case .islandNoticeHeadphones?: noticeHeadphones
    case .islandNoticeLowPower?: noticeLowPower
    default: noticeNetwork
    }
  }

  /// 那一张里的几块：快捷动作那一排（36 pt 的圆 + 名字，宽 60、间距 6，居中）、菜单栏图标那一排（高 44）、月历（高 156：
  /// 左边今天的日程，右边 7 × 24 的日子）、最近的提示（到底）；关着的那一块摆在那一张下面
  private func boardMarks(_ board: Board, shape: CGRect) -> [Mark] {
    var marks: [Mark] = []
    let month: Bool
    let history: Bool
    let icons: Bool
    switch board {
    case .outer:
      month = false
      history = showsHistory
      icons = listsIcons
    case .calendar(let shown):
      month = shown
      history = false
      icons = false
    }
    let inner = shape.insetBy(dx: 14, dy: 0)
    var y = Self.notchHeight
    let actions = shownActions
    if !actions.isEmpty {
      let below = month || history || icons
      let height: CGFloat = 10 + 36 + 5 + 14 + (below ? 12 : 8)
      marks.append(
        Mark(
          spot: .quick,
          rect: CGRect(x: inner.minX, y: y + 2, width: inner.width, height: height - 4)))
      let total = CGFloat(actions.count) * 66 - 6
      let pointed = detail.flatMap(HotKeyAction.init(rawValue:)).flatMap(actions.firstIndex(of:))
      marks.append(
        Mark(
          spot: .action,
          rect: pointed.map {
            CGRect(x: shape.midX - total / 2 + CGFloat($0) * 66, y: y + 5, width: 60, height: 58)
          } ?? CGRect(x: inner.minX, y: y + 2, width: inner.width, height: height - 4)))
      y += height
    }
    if icons {
      marks.append(
        Mark(spot: .icons, rect: CGRect(x: inner.minX, y: y, width: inner.width, height: 44)))
      y += 44
    } else if item == .islandMenuBarIcons {
      marks.append(
        Mark(
          spot: .icons,
          rect: CGRect(x: inner.minX, y: shape.maxY + 8, width: inner.width, height: 44),
          ghost: true))
    }
    if month {
      // 月历至少高 156，排在最后时到那一张的底（今天的日程多的时候往下长）
      let height = max(history ? 156 : shape.maxY - 4 - y, 156)
      let grid = CGRect(x: inner.maxX - 6 - 168, y: y + 6, width: 168, height: height - 10)
      marks.append(
        Mark(spot: .month, rect: CGRect(x: inner.minX, y: y, width: inner.width, height: height)))
      marks.append(Mark(spot: .grid, rect: grid))
      marks.append(
        Mark(
          spot: .agenda,
          rect: CGRect(
            x: inner.minX + 4, y: y + 6, width: grid.minX - 12 - inner.minX - 4,
            height: height - 10)))
      y += height
    } else if item == .islandCalendar {
      marks.append(
        Mark(
          spot: .month,
          rect: CGRect(x: inner.minX, y: shape.maxY + 8, width: inner.width, height: 120),
          ghost: true))
    }
    if history {
      marks.append(
        Mark(
          spot: .history,
          rect: CGRect(x: inner.minX, y: y, width: inner.width, height: max(shape.maxY - 4 - y, 20))
        ))
    } else if item == .islandShowsHistory {
      marks.append(
        Mark(
          spot: .history,
          rect: CGRect(x: inner.minX, y: shape.maxY + 8, width: inner.width, height: 72),
          ghost: true))
    }
    return marks
  }

  // MARK: 显示在

  /// 两块屏：左边笔记本（有刘海），右边外接显示器；岛挂在选的那一块上（换了选项滑过去），没选的那块淡一点
  fileprivate var displayScene: some View {
    let main = display == .main
    return ZStack(alignment: .topLeading) {
      LinearGradient(
        colors: [Color(white: 0.5, opacity: 0.12), Color(white: 0.5, opacity: 0.22)],
        startPoint: .top, endPoint: .bottom)
      PaneScreen(laptop: true, notch: main)
        .modifier(PaneScreenRing(on: !main))
        .opacity(main ? 0.55 : 1)
        .offset(x: 4, y: 58)
      PaneScreen(laptop: false, notch: false)
        .modifier(PaneScreenRing(on: main))
        .opacity(main ? 1 : 0.55)
        .offset(x: 130, y: 34)
      // 岛挂在选的那块屏的菜单栏正中（屏幕在外框里往里 3）
      PaneTinyIsland()
        .offset(x: main ? 130 + 61 - 40 : 4 + 61 - 40, y: (main ? 34 : 58) + 3)
    }
  }
}

/// 「显示在」：选着的那块屏挂描圈（没选的不挂）
private struct PaneScreenRing: ViewModifier {
  let on: Bool

  func body(content: Content) -> some View {
    if on { content.paneSpot(IslandPane.Spot.screen) } else { content }
  }
}

/// 一块屏：笔记本（屏幕 + 底座）或外接显示器（屏幕 + 支架）；屏幕里一小块桌面。notch：岛不在它上面时画出笔记本自己的刘海
private struct PaneScreen: View {
  let laptop: Bool
  let notch: Bool
  private static let screen = CGSize(width: 100, height: 63)

  var body: some View {
    VStack(spacing: 0) {
      PaneDesk(size: Self.screen)
        .overlay(alignment: .top) {
          if notch {
            // 同岛缩到 0.2 的刘海：180 × 24
            UnevenRoundedRectangle(
              bottomLeadingRadius: 2, bottomTrailingRadius: 2, style: .continuous
            )
            .fill(.black)
            .frame(width: 36, height: 5)
          }
        }
        .clipShape(RoundedRectangle(cornerRadius: 3, style: .continuous))
        .padding(3)
        .background(Color(white: 0.12), in: RoundedRectangle(cornerRadius: 5, style: .continuous))
      if laptop {
        UnevenRoundedRectangle(
          bottomLeadingRadius: 3, bottomTrailingRadius: 3, style: .continuous
        )
        .fill(Color(white: 0.62))
        .frame(width: Self.screen.width + 22, height: 5)
      } else {
        Rectangle().fill(Color(white: 0.55)).frame(width: 10, height: 18)
        Capsule().fill(Color(white: 0.55)).frame(width: 44, height: 4)
      }
    }
    .frame(width: Self.screen.width + 22)
  }
}

/// 屏上挂着的那座小岛：刘海两边挂着保持唤醒（摆出来的岛，缩到 0.2）
private struct PaneTinyIsland: View {
  @State private var island = Island(
    showing: nil, geometry: IslandPane.geometry,
    activities: [KeepAwake.activity(until: .now.addingTimeInterval(3600), display: true) {}],
    drawnNotch: true, idleNotch: true)

  var body: some View {
    let size = island.geometry.windowSize
    IslandView(island: island)
      .frame(width: size.width, height: size.height)
      .scaleEffect(0.2, anchor: .top)
      .frame(width: 80, height: 20, alignment: .top)
      .allowsHitTesting(false)
  }
}

/// 岛下面的一个小签（停几秒、计时）：同通用页「提示停多久」那一个
private struct PaneIslandTag: View {
  let text: LocalizedStringResource
  let symbol: String

  var body: some View {
    HStack(spacing: 3) {
      Image(systemName: symbol).font(.system(size: 8, weight: .semibold))
      Text(text).font(.system(size: 8, weight: .medium)).monospacedDigit()
    }
    .padding(.horizontal, 7)
    .frame(height: 16)
    .background(.regularMaterial, in: Capsule())
    .overlay(Capsule().hairlineBorder())
    .fixedSize()
  }
}

/// 响一声：一个喇叭（开着带声波，关着打一道斜杠）
private struct PaneIslandSound: View {
  let on: Bool

  var body: some View {
    Image(systemName: on ? "speaker.wave.2.fill" : "speaker.slash.fill")
      .font(.system(size: 9, weight: .semibold))
      .foregroundStyle(on ? AnyShapeStyle(Style.brand) : AnyShapeStyle(.secondary))
      .frame(width: 22, height: 16)
      .background(.regularMaterial, in: Capsule())
      .overlay(Capsule().hairlineBorder())
  }
}

/// 触发提示的那样东西（接上电源、电量低、耳机连上、断网、低电量模式）：左下角一块，到那一步时冒出来
private struct PaneTrigger: View {
  let symbol: String
  let tint: Color
  let shown: Bool

  var body: some View {
    Image(systemName: symbol)
      .font(.system(size: 20, weight: .medium))
      .foregroundStyle(tint)
      .frame(width: 44, height: 44)
      .background(.regularMaterial, in: RoundedRectangle(cornerRadius: 10, style: .continuous))
      .overlay(RoundedRectangle(cornerRadius: 10, style: .continuous).hairlineBorder())
      .scaleEffect(shown ? 1 : 0.8)
      .opacity(shown ? 1 : 0)
      .position(x: 36, y: IslandPane.size.height - 36)
  }
}

/// 系统自己的音量提示（开关关着时照旧是它）：屏幕下方正中一块方的，喇叭 + 一排格子
private struct PaneSystemVolume: View {
  var body: some View {
    VStack(spacing: 7) {
      Image(systemName: "speaker.wave.2.fill").font(.system(size: 18, weight: .medium))
        .foregroundStyle(.primary)
      HStack(spacing: 1.2) {
        ForEach(0..<16, id: \.self) { index in
          Rectangle().fill(index < 10 ? Color.primary : Color.primary.opacity(0.2))
            .frame(width: 2.2, height: 4)
        }
      }
    }
    .frame(width: 64, height: 64)
    .background(.regularMaterial, in: RoundedRectangle(cornerRadius: 12, style: .continuous))
  }
}

/// 放歌的那个 App 的窗口（切到它时盖到前面）：「音乐」的样子，封面、歌名、进度
private struct PanePlayerWindow: View {
  var body: some View {
    PaneWindow(title: Text("音乐"), size: CGSize(width: 140, height: 92)) {
      HStack(spacing: 8) {
        RoundedRectangle(cornerRadius: 4, style: .continuous)
          .fill(
            LinearGradient(
              colors: [.pink, .orange], startPoint: .topLeading, endPoint: .bottomTrailing)
          )
          .frame(width: 46, height: 46)
        VStack(alignment: .leading, spacing: 3) {
          Text(verbatim: "Kitty").font(.system(size: 8, weight: .semibold))
          Text(verbatim: "Kitty Tools").font(.system(size: 7)).foregroundStyle(.secondary)
          Capsule().fill(Color.primary.opacity(0.15)).frame(width: 60, height: 2.5)
            .overlay(alignment: .leading) {
              Capsule().fill(Color.primary.opacity(0.6)).frame(width: 22, height: 2.5)
            }
            .padding(.top, 4)
        }
      }
      .padding(10)
    }
  }
}

/// 日程开始时「边框」那一档：屏幕四边一圈强调色，往里淡掉（同 ReminderGlow）
private struct PaneGlowBorder: View {
  var body: some View {
    let depth: CGFloat = 10
    ZStack {
      VStack {
        LinearGradient(colors: [Style.brand, .clear], startPoint: .top, endPoint: .bottom)
          .frame(height: depth)
        Spacer(minLength: 0)
        LinearGradient(colors: [.clear, Style.brand], startPoint: .top, endPoint: .bottom)
          .frame(height: depth)
      }
      HStack {
        LinearGradient(colors: [Style.brand, .clear], startPoint: .leading, endPoint: .trailing)
          .frame(width: depth)
        Spacer(minLength: 0)
        LinearGradient(colors: [.clear, Style.brand], startPoint: .leading, endPoint: .trailing)
          .frame(width: depth)
      }
    }
    .opacity(0.8)
    .frame(width: IslandPane.size.width, height: IslandPane.size.height)
  }
}

/// 日程开始时「全屏」那一档：每块屏一张全屏卡（真的 ReminderScreenView，缩小了画）
private struct PaneFullScreenCard: View {
  @State private var model = ReminderScreenModel(
    content: ReminderScreen.Content(
      title: String(localized: "已开始：\(String(localized: "周会"))"), detail: "10:00–10:30",
      symbol: "", seconds: 0, snoozes: [], joins: true))

  var body: some View {
    let scale: CGFloat = 0.4
    ReminderScreenView(model: model)
      .frame(width: IslandPane.size.width / scale, height: IslandPane.size.height / scale)
      .scaleEffect(scale, anchor: .topLeading)
      .frame(width: IslandPane.size.width, height: IslandPane.size.height, alignment: .topLeading)
      .allowsHitTesting(false)
  }
}

/// 一座摆出来的岛挂在画面顶上正中，缩到 IslandPane.scale（刘海岛页和保持唤醒页共用）。spot：整座岛被指时算哪一块（描圈按岛报回来的
/// 形体框摆）；nil = 不描（刘海岛页自己按块摆）
struct IslandPaneMount: View {
  let island: Island
  var spot: AnyHashable? = nil
  var also: [AnyHashable] = []
  @State private var shape = CGRect.zero

  var body: some View {
    let size = island.geometry.windowSize
    ZStack(alignment: .topLeading) {
      IslandView(island: island)
        // 重建的岛是一座新的：画面也从头来（不然封面、卡片会接着上一座岛的动画翻过来）
        .id(ObjectIdentifier(island))
        .frame(width: size.width, height: size.height)
        .scaleEffect(IslandPane.scale, anchor: .top)
        .frame(width: IslandPane.size.width, height: IslandPane.size.height, alignment: .top)
        .modifier(PaneIslandDim(members: spot.map { [$0] + also }))
      if let spot, shape != .zero {
        let rect = Self.picture(shape)
        Color.clear.frame(width: rect.width, height: rect.height)
          .paneSpot(spot, also: also)
          .offset(x: rect.minX, y: rect.minY)
      }
    }
    .frame(width: IslandPane.size.width, height: IslandPane.size.height, alignment: .topLeading)
    .allowsHitTesting(false)
    // 岛的形体框不被观察：出来以后读回来
    .task(id: ObjectIdentifier(island)) {
      guard spot != nil else { return }
      for _ in 0..<6 {
        if island.shapeFrame != shape { shape = island.shapeFrame }
        try? await Task.sleep(for: .milliseconds(60))
      }
    }
  }

  /// 岛画布上的一块 → 画面上的框
  static func picture(_ rect: CGRect) -> CGRect {
    let scale = IslandPane.scale
    return CGRect(
      x: IslandPane.size.width / 2 + (rect.minX - Island.canvasWidth / 2) * scale,
      y: rect.minY * scale, width: rect.width * scale, height: rect.height * scale)
  }
}

/// 整座岛被指着时不淡，指着别的时淡下去
private struct PaneIslandDim: ViewModifier {
  let members: [AnyHashable]?

  func body(content: Content) -> some View {
    if let members { content.paneDim(in: members) } else { content }
  }
}
