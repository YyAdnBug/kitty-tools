// 设置 › 刘海岛的演示（2026-12-17「设置的演示」第 5 批，mac-whisker/settings.md「设置的演示」）。
// 刘海岛页和它的正在播放 / 日程与月历 / 音量与亮度三个子页原来就钉着 PreviewStage（点刘海、自动展开、正在播放、日程、音量），
// 快捷动作、专注模式、系统提示三个子页这一批也各钉一块（SubpageForm 的 preview）。停在下面这些行上时，舞台换成这一行的画面
// （PreviewScene.island），一步步演，离开 0.3 s 回到静止帧——岛照旧用「摆出来的岛」Island(showing:…)，缩到一半只露刘海那一截：
// - 外面：空闲时也显示（画出来的刘海指针移开后留不留着）、列出最近的提示、列出收起的菜单栏图标、文件暂存（拖着文件到刘海
//   长不长出那一格）、快捷动作（点刘海那一张，
//   快捷动作子页停在某一个上时那一个描一圈，关掉的不在那一排上）
// - 正在播放：换歌时垂下歌名、播放卡片上的收藏按钮、切到放歌的 App 时两边收起
// - 日程与月历：提前多久开始倒数、月历、月历上的日程点、日历的颜色、已拒绝的日程、「选择日历」里的每一个日历
// - 音量与亮度：停多久收回（演的时候真按设置的秒数收）
// - 专注模式：显示 / 一直挂着 / 睡眠响一声 / 跳动条换图标 / 专注时不弹系统提示；系统提示五样：停在哪一行岛上冒哪种提示
// 「显示在」「跳动条和进度条的颜色」「日程开始时」是缩略图（这个文件后半），「高级…」的触感、模糊四周、细边在行尾 ⓘ 里演，
// 日程开始时、整点、睡眠模式的那一声是喇叭 + 试听（Chime 的系统提示音，真的放）。
// 一切是摆出来的：岛不建窗口、不给触感、不读本机的播放 / 日历 / 专注模式 / 电源，不写偏好；每一段读它那一行的偏好，改了当场变。

import SwiftUI

/// 刘海岛页（含六个子页）停在哪一行时舞台换成什么（PreviewScene.island）
enum IslandPreview: Hashable {
  /// 外面：空闲时也显示、列出最近的提示、列出收起的菜单栏图标、快捷动作（整排 / 停在某一个上）、文件暂存
  case idleNotch, history, menuBarIcons, actions, shelf
  case action(HotKeyAction)
  /// 正在播放：换歌时显示歌名、收藏按钮、正在用放歌的 App 时不显示
  case trackPeek, favorite, hidesWhenActive
  /// 日程与月历：提前多久显示、月历、日程点、日历的颜色、已拒绝的、「选择日历」里的一个日历
  case eventLead, month, dots, colors, declined
  case calendarPick(CalendarSwatch)
  /// 音量与亮度：停多久
  case levelStay
  /// 专注模式：显示、一直挂着、睡眠模式响一声、跳动条换图标、专注时不弹系统提示
  case focus, focusPinned, sleep, focusWaveform, focusQuiet
  /// 系统提示五样
  case notice(Notice)

  enum Notice: Hashable, CaseIterable { case power, battery, headphones, network, lowPower }

  /// 一共几步（最后一步 = 静止帧）：每一段都是「之前 → 之后」两步
  var last: Int { 1 }

  /// 第 0 步停多久（毫秒）：先看清原来的样子（放着的歌、挂着的专注模式）再变
  var lead: Int {
    switch self {
    case .trackPeek, .hidesWhenActive, .focusPinned, .focusWaveform, .focusQuiet, .colors,
      .declined, .favorite:
      1100
    default: 500
    }
  }

  /// 走完这一步停多久（毫秒）：音量那一条按设置的秒数收回，再留一会儿看清收回去了
  func delay(after step: Int, levelStay: Double) -> Int {
    switch self {
    case .levelStay: Int(levelStay * 1000) + 900
    case .trackPeek: 2600
    default: 1900
    }
  }
}

/// 「选择日历」里的一个日历：编号（认它关没关）和颜色（sRGB 三个分量；读不出颜色是空的）
struct CalendarSwatch: Hashable {
  var id: String
  var rgb: [Double]

  init(id: String, color: CGColor?) {
    self.id = id
    let srgb = color.flatMap { NSColor(cgColor: $0)?.usingColorSpace(.sRGB) }
    rgb = srgb.map { [$0.redComponent, $0.greenComponent, $0.blueComponent] } ?? []
  }

  var color: NSColor {
    rgb.count == 3 ? NSColor(srgbRed: rgb[0], green: rgb[1], blue: rgb[2], alpha: 1) : .systemGray
  }
}

/// 舞台上刘海岛那几段画什么（PreviewStage 给 step；静止帧 = 最后一步）。岛是自己建的一座摆出来的岛：
/// 第 0 步新建，演到第 1 步时在同一座岛上改（岛自己的弹簧），截图自检、静止帧直接建成那一步的样子
struct IslandPreviewSketch: View {
  let scene: IslandPreview
  let step: Int
  /// 这台 Mac 上岛的形体（PreviewStage 给：有刘海 / 画出来的刘海 / 浮着的胶囊）
  let geometry: Island.Geometry
  let drawn: Bool
  /// 正在演：提示照真的时长收回；不演（静止帧、截图自检）时一直留着
  var live = false
  @AppStorage(Prefs.islandIdleNotch) private var idleNotch = false
  @AppStorage(Prefs.islandShowsHistory) private var showsHistory = false
  @AppStorage(Prefs.islandMenuBarIcons) private var menuBarIcons = true
  @AppStorage(Prefs.islandShelf) private var shelf = true
  @AppStorage(Prefs.islandActionOrder) private var order = ""
  @AppStorage(Prefs.islandActionsOff) private var actionsOff = ""
  @AppStorage(Prefs.islandTrackPeek) private var trackPeek = true
  @AppStorage(Prefs.islandMediaColor) private var mediaColor = Island.MediaColor.artwork.rawValue
  @AppStorage(Prefs.islandMusicFavorite) private var musicFavorite = true
  @AppStorage(Prefs.islandNowPlayingHidesWhenActive) private var hidesWhenActive = false
  @AppStorage(Prefs.islandNextEventLead) private var eventLead = NextEvent.defaultLead
  @AppStorage(Prefs.islandCalendarDots) private var calendarDots = false
  @AppStorage(Prefs.islandCalendar) private var monthCalendar = false
  @AppStorage(Prefs.islandCalendarColors) private var calendarColors = false
  @AppStorage(Prefs.islandShowDeclined) private var showDeclined = false
  @AppStorage(Prefs.islandHiddenCalendars) private var hiddenCalendars = ""
  @AppStorage(Prefs.islandLevelStay) private var levelStay = 2.2
  @AppStorage(Prefs.islandLevelAccent) private var levelAccent = false
  @AppStorage(Prefs.islandLevelPercent) private var levelPercent = false
  @AppStorage(Prefs.islandFocus) private var focus = true
  @AppStorage(Prefs.islandFocusPinned) private var focusPinned = true
  @AppStorage(Prefs.islandFocusSleepSound) private var sleepSound = false
  @AppStorage(Prefs.islandFocusWaveform) private var focusWaveform = false
  @AppStorage(Prefs.islandFocusQuiet) private var focusQuiet = false
  @AppStorage(Prefs.islandNoticePower) private var noticePower = false
  @AppStorage(Prefs.islandNoticeBattery) private var noticeBattery = false
  @AppStorage(Prefs.islandNoticeHeadphones) private var noticeHeadphones = false
  @AppStorage(Prefs.islandNoticeNetwork) private var noticeNetwork = false
  @AppStorage(Prefs.islandNoticeLowPower) private var noticeLowPower = false
  @State private var island: Island?
  /// 岛现在摆的是哪一段的哪一步、照哪些设置：只有同一段、同样设置下从第 0 步走到第 1 步才在原来的岛上演，别的一律重建
  @State private var shown: Shown?

  private struct Shown: Equatable {
    var scene: IslandPreview
    var step: Int
    var values: [String]
    var live: Bool
    var geometry: Island.Geometry
  }

  private var current: Shown {
    Shown(scene: scene, step: step, values: values, live: live, geometry: geometry)
  }

  /// 读到的这些设置：任何一样变了就照新的重摆
  private var values: [String] {
    [
      "\(idleNotch)", "\(showsHistory)", "\(menuBarIcons)", order, actionsOff, "\(trackPeek)",
      mediaColor, "\(musicFavorite)", "\(hidesWhenActive)", "\(eventLead)", "\(calendarDots)",
      "\(monthCalendar)", "\(calendarColors)", "\(showDeclined)", hiddenCalendars, "\(levelStay)",
      "\(levelAccent)", "\(levelPercent)", "\(focus)", "\(focusPinned)", "\(sleepSound)",
      "\(focusWaveform)", "\(focusQuiet)", "\(noticePower)", "\(noticeBattery)",
      "\(noticeHeadphones)", "\(noticeNetwork)", "\(noticeLowPower)", "\(shelf)",
    ]
  }

  var body: some View {
    StagePlace {
      extras
      if let island {
        // 缩放不改布局尺寸：外面那一层给缩完的宽（同 PreviewStage.islandStage）
        let size = island.geometry.windowSize
        IslandView(island: island)
          // 重建的岛是一座新的：画面也从头来（不然封面、卡片会接着上一座岛的动画翻过来）
          .id(ObjectIdentifier(island))
          .frame(width: size.width, height: size.height)
          .scaleEffect(0.5, anchor: .top)
          .frame(width: size.width / 2, height: PreviewStage.height, alignment: .top)
          // 那一张、月历长到底下时在说明上面淡掉，说明垫在桌面上读得清
          .mask(
            LinearGradient(
              stops: [
                .init(color: .black, location: 0), .init(color: .black, location: 0.72),
                .init(color: .clear, location: 0.85),
              ], startPoint: .top, endPoint: .bottom)
          )
          .stageSpot { CGPoint(x: $0.width / 2, y: $0.height / 2) }
      }
      overlays
      StageCaption(text: caption).stageSpot { CGPoint(x: $0.width / 2, y: $0.height - 12) }
    }
    .onAppear { sync() }
    .onChange(of: current) { sync() }
  }

  // MARK: 岛

  /// 摆到现在这一步：演着、从第 0 步走到第 1 步就在原来的岛上改（岛自己的弹簧），别的情况直接建成这一步的样子
  private func sync() {
    let next = current
    defer { shown = next }
    if let island, let old = shown, live, old.scene == next.scene, old.values == next.values,
      old.geometry == next.geometry, old.step == 0, next.step == 1
    {
      withAnimation(Style.Motion.island.animation(reduced: false)) { advance(island) }
      return
    }
    island = make(step: step)
  }

  /// 有家的那种形体（刘海两边挂耳朵的几段用）：这台 Mac 没有刘海时用主显示器上画出来的刘海（「显示在」选主显示器的样子）
  private var wingGeometry: (geometry: Island.Geometry, drawn: Bool) {
    if case .notch = geometry { return (geometry, drawn) }
    return (.notch(width: Island.drawnNotchWidth, height: 24), true)
  }

  /// 直接建成这一步的样子
  private func make(step: Int) -> Island {
    let wings = wingGeometry
    switch scene {
    case .idleNotch:
      // 第 0 步指针停在画出来的刘海上（鼓起），第 1 步移开：开着留一块刘海，关着缩没了
      return Island(
        showing: nil, geometry: .notch(width: Island.drawnNotchWidth, height: 24),
        peeking: step == 0, drawnNotch: true, idleNotch: idleNotch)
    case .history, .menuBarIcons, .actions, .action, .month:
      return board(open: step == 1, geometry: geometry, drawn: drawn)
    case .shelf:
      // 第 0 步拖着文件往刘海挪，第 1 步到了刘海：开着就长出那一格（亮着），关着什么都不出
      return Island(
        showing: nil, geometry: geometry, drawnNotch: drawn, shelf: Self.shelfFiles,
        shelfReceiving: step == 1 && shelf, shelfTargeted: step == 1 && shelf)
    case .dots, .calendarPick:
      return board(open: step == 1, geometry: geometry, drawn: drawn, actions: false)
    case .colors, .declined:
      // 第 0 步刘海两边在倒数，第 1 步点开那一张：今天的日程列在月历旁边
      return board(
        open: step == 1, geometry: wings.geometry, drawn: wings.drawn, actions: false,
        activities: [Self.event(minutes: eventMinutes, color: eventColor)])
    case .trackPeek:
      let island = Island(
        showing: nil, geometry: wings.geometry, activities: [media(song: step)],
        drawnNotch: wings.drawn)
      if step == 1, trackPeek { glance(on: island) }
      return island
    case .favorite:
      let island = Island(
        showing: nil, geometry: wings.geometry, activities: [media(song: 0)],
        drawnNotch: wings.drawn)
      if step == 1 { island.expandActivity() }
      return island
    case .hidesWhenActive:
      var playing = media(song: 0)
      if step == 1, hidesWhenActive { playing.onWings = false }
      return Island(
        showing: nil, geometry: wings.geometry, activities: [playing], drawnNotch: wings.drawn)
    case .eventLead:
      return Island(
        showing: nil, geometry: wings.geometry,
        activities: step == 1 ? [Self.event(minutes: Double(eventLead), color: nil)] : [],
        drawnNotch: wings.drawn)
    case .levelStay:
      let island = plain(geometry: geometry, drawn: drawn)
      if step == 1 { showVolume(on: island) }
      return island
    case .focus, .sleep:
      let island = plain(geometry: geometry, drawn: drawn)
      if step == 1, scene == .sleep || focus { island.showLevel(stays(focusLevel)) }
      return island
    case .focusPinned:
      if step == 0 {
        let island = plain(geometry: wings.geometry, drawn: wings.drawn)
        island.showLevel(stays(focusLevel))
        return island
      }
      return Island(
        showing: nil, geometry: wings.geometry,
        activities: focusPinned ? [SystemFocus.activity(Self.doNotDisturb)] : [],
        drawnNotch: wings.drawn)
    case .focusWaveform:
      let island = Island(
        showing: nil, geometry: wings.geometry, activities: [media(song: 0)],
        drawnNotch: wings.drawn)
      if step == 1, focusWaveform { island.focusMark = Self.focusMark }
      return island
    case .focusQuiet:
      let island = Island(
        showing: nil, geometry: wings.geometry,
        activities: [SystemFocus.activity(Self.doNotDisturb)], drawnNotch: wings.drawn)
      if step == 1, !focusQuiet { island.showLevel(stays(Self.power)) }
      return island
    case .notice(let kind):
      let island = plain(geometry: geometry, drawn: drawn)
      if step == 1, noticeOn(kind) { show(kind, on: island) }
      return island
    }
  }

  /// 从第 0 步演到第 1 步（在同一座岛上改，外面包着 island 那条弹簧）
  private func advance(_ island: Island) {
    switch scene {
    case .idleNotch: island.isPeeking = false
    case .shelf:
      guard shelf else { return }
      island.shelfOnly = true
      island.shelfReceiving = true
      island.shelfTargeted = true
      island.isOpen = true
      island.isBoardOpen = true
    case .history, .menuBarIcons, .actions, .action, .month, .dots, .calendarPick, .colors,
      .declined:
      island.isOpen = true
      island.isBoardOpen = true
    case .trackPeek:
      island.activities = [media(song: 1)]
      if trackPeek { glance(on: island) }
    case .favorite: island.expandActivity()
    case .hidesWhenActive:
      guard hidesWhenActive else { return }
      island.activities[0].onWings = false
      island.isShowingWings = false
    case .eventLead:
      island.activities = [Self.event(minutes: Double(eventLead), color: nil)]
      if case .notch = island.geometry { island.isShowingWings = true }
    case .levelStay: showVolume(on: island)
    case .focus, .sleep:
      if scene == .sleep || focus { island.showLevel(stays(focusLevel)) }
    case .focusPinned:
      island.dismiss()
      guard focusPinned else { return }
      island.activities = [SystemFocus.activity(Self.doNotDisturb)]
      island.isShowingWings = true
    case .focusWaveform:
      if focusWaveform { island.focusMark = Self.focusMark }
    case .focusQuiet:
      if !focusQuiet { island.showLevel(stays(Self.power)) }
    case .notice(let kind):
      if noticeOn(kind) { show(kind, on: island) }
    }
  }

  /// 空着的岛
  private func plain(geometry: Island.Geometry, drawn: Bool) -> Island {
    let island = Island(showing: nil, geometry: geometry, drawnNotch: drawn)
    island.levelAccent = levelAccent
    island.levelPercent = levelPercent
    return island
  }

  /// 点刘海那一张（第 0 步关着）：快捷动作照设置里的先后和开关（关着的功能不出），停在某一个上时它描一圈；
  /// 最近的提示、收起的菜单栏图标、月历照各自的开关
  private func board(
    open: Bool, geometry: Island.Geometry, drawn: Bool, actions: Bool = true,
    activities: [Island.Activity] = []
  ) -> Island {
    let listed = actions ? shownActions : []
    let selected: Int? =
      if case .action(let action) = scene { listed.firstIndex(of: action) } else { nil }
    let calendar: Bool =
      switch scene {
      case .month: monthCalendar
      case .dots, .colors, .declined, .calendarPick: true
      // 别的几段只看自己那一样（开着月历的话最近的提示、菜单栏图标会被挤到舞台外面）
      default: false
      }
    let island = Island(
      showing: nil, geometry: geometry, board: PreviewStage.records,
      quickActions: listed.map { Island.Action($0.titleResource, symbol: $0.symbol) {} },
      boardSelection: selected, showsHistory: listsHistory, activities: activities,
      calendarDay: calendar ? .now : nil, agenda: calendar ? agenda : nil, drawnNotch: drawn)
    if scene == .menuBarIcons, menuBarIcons {
      // 摆出来的几个图标（不读这台 Mac 的菜单栏）：认不出的 App 画成虚线框的通用图标
      island.menuBarIcons = (0..<6).map {
        Island.MenuBarIcon(id: "\($0)", name: "", bundleID: "kitty.preview.icon\($0)") {}
      }
    }
    if !open {
      island.isOpen = false
      island.isBoardOpen = false
    }
    return island
  }

  /// 那一张上列不列最近的提示：「列出最近的提示」那一行照它的开关；月历那几段不列（列了月历就挤到舞台外面去）
  private var listsHistory: Bool {
    switch scene {
    case .history: showsHistory
    case .menuBarIcons, .actions, .action: showsHistory
    default: false
    }
  }

  /// 那一张上开着的快捷动作（同设置里那一排：功能关着的、关掉的不出）
  private var shownActions: [HotKeyAction] {
    let off = HotKeyAction.islandOff(actionsOff)
    return HotKeyAction.islandOrder(order).filter { $0.isActive && !off.contains($0) }
  }

  /// 今天的日程（摆的）：开着「用日历的颜色」时行首带日历的颜色；已拒绝的那一条只在开着「显示已拒绝的日程」时列；
  /// 「选择日历」里停着的那个日历关掉了，它的那一条不列
  private var agenda: Island.Agenda {
    let today = Calendar.current.component(.day, from: .now)
    var items: [Island.AgendaItem] = []
    switch scene {
    case .calendarPick(let swatch):
      if !hiddenCalendars.split(separator: "\n").contains(where: { $0 == swatch.id }) {
        items.append(
          Island.AgendaItem(
            id: "pick", title: String(localized: "周会"), time: "10:00",
            color: swatch.color.cgColor))
      }
      items.append(
        Island.AgendaItem(
          id: "other", title: String(localized: "设计评审"), time: "14:30",
          color: NSColor.systemTeal.cgColor))
    default:
      let colored = scene == .colors ? calendarColors : false
      if scene == .declined, showDeclined {
        items.append(
          Island.AgendaItem(
            id: "declined", title: String(localized: "午餐分享会"), time: "12:00",
            color: colored ? NSColor.systemOrange.cgColor : nil))
      }
      items.append(
        Island.AgendaItem(
          id: "review", title: String(localized: "设计评审"), time: "14:30",
          color: colored ? NSColor.systemTeal.cgColor : nil))
      items.append(
        Island.AgendaItem(
          id: "sync", title: String(localized: "周会"), time: "16:00",
          color: colored ? NSColor.systemPurple.cgColor : nil))
    }
    let busy: Set<Int> = calendarDots ? Set([3, 8, 12, 17, 23, 26].filter { $0 != today }) : []
    return Island.Agenda(items: items, busy: busy)
  }

  /// 刘海两边倒数的那个日程多久后开始：已拒绝的那一个先开始（开着「显示已拒绝的日程」时倒数到它）
  private var eventMinutes: Double {
    scene == .declined && showDeclined ? 4 : 35
  }

  /// 刘海两边倒数的日程图标的颜色（开着「用日历的颜色」时是日历的颜色，关着是强调色）
  private var eventColor: NSColor? {
    scene == .colors && calendarColors ? .systemTeal : nil
  }

  /// 架子上已有的几个（摆的；不读用户的文件）
  static let shelfFiles = ["Proposal.pdf", "Screenshot.png", "Assets.zip"].map {
    URL(filePath: "/tmp/kitty-shelf-demo/\($0)")
  }

  /// 两边倒数的一个日程（摆的）
  static func event(minutes: Double, color: NSColor?) -> Island.Activity {
    Island.Activity(
      id: "settings-preview-event", kind: .event, title: String(localized: "周会"),
      symbol: "calendar", trailing: .countdown(to: .now.addingTimeInterval(minutes * 60)),
      color: color)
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

  /// 按一下音量键：细条照设置的颜色、百分比；演的时候照「停多久」收回
  private func showVolume(on island: Island) {
    island.showLevel(
      Island.Level(
        kind: .volume, fraction: 0.625, stay: live ? .seconds(levelStay) : .seconds(3600)))
  }

  /// 不演时一直留着（静止帧、截图自检）；演的时候照它自己的时长收
  private func stays(_ level: Island.Level) -> Island.Level {
    var level = level
    if !live { level.stay = .seconds(3600) }
    return level
  }

  /// 勿扰 / 睡眠（摆的模式）
  static let doNotDisturb = SystemFocus.Mode(
    id: "com.apple.donotdisturb.mode.default", name: "Do Not Disturb", symbol: "moon.fill",
    tint: "systemIndigoColor")
  static let sleepMode = SystemFocus.Mode(
    id: "com.apple.sleep.sleep-mode", name: "Sleep", symbol: "bed.double.fill",
    tint: "systemTealColor")

  private var focusLevel: Island.Level {
    SystemFocus.level(scene == .sleep ? Self.sleepMode : Self.doNotDisturb, on: true)
  }

  static var focusMark: Island.FocusMark {
    Island.FocusMark(symbol: "moon.fill", tint: SystemFocus.color(named: "systemIndigoColor"))
  }

  /// 接上电源的那一条（专注时不弹系统提示那一段用）
  static var power: Island.Level {
    SystemNotices.powerLevel(plugged: true, percent: 64, low: false)
  }

  private func noticeOn(_ kind: IslandPreview.Notice) -> Bool {
    switch kind {
    case .power: noticePower
    case .battery: noticeBattery
    case .headphones: noticeHeadphones
    case .network: noticeNetwork
    case .lowPower: noticeLowPower
    }
  }

  /// 系统提示的那一条（同 SystemNotices：电源、电量、耳机、低电量模式贴在刘海两边，断网是一行提示）
  private func show(_ kind: IslandPreview.Notice, on island: Island) {
    switch kind {
    case .power: island.showLevel(stays(Self.power))
    case .battery:
      island.showLevel(stays(SystemNotices.powerLevel(plugged: false, percent: 20, low: true)))
    case .headphones:
      island.showLevel(
        stays(
          Island.Level(
            kind: .device, fraction: 0.8, glyph: Headphones.symbol(named: "AirPods Pro"),
            stay: .seconds(3))))
    case .lowPower: island.showLevel(stays(SystemNotices.lowPowerLevel(on: true)))
    case .network:
      var content = Island.Content(
        title: "网络断开了", tone: .warning, symbol: "wifi.slash", leading: .tone)
      if !live { content.dwell = 3600 }
      island.apply(content, actions: [])
    }
  }

  // MARK: 岛以外摆的几样

  /// 垫在岛下面的：放歌的 App 窗口（切到它时）
  @ViewBuilder private var extras: some View {
    if scene == .hidesWhenActive {
      PlayerWindowSketch()
        .opacity(step == 1 ? 1 : 0)
        .offset(y: step == 1 ? 0 : 14)
        .stageSpot { CGPoint(x: $0.width / 2, y: 64) }
    }
  }

  /// 盖在岛上面的：点刘海的指针、按下去的音量键、睡眠模式那一声、插上的电源
  @ViewBuilder private var overlays: some View {
    switch scene {
    case .history, .menuBarIcons, .actions, .action, .month, .dots, .calendarPick, .colors,
      .declined:
      // 第 0 步指针停在刘海上，第 1 步点下去（那一张盖过来）
      StageCursor()
        .opacity(step == 0 ? 1 : 0)
        .stageSpot { CGPoint(x: $0.width / 2 + 9, y: 15) }
    case .idleNotch:
      StageCursor()
        .offset(x: step == 0 ? 0 : 40, y: step == 0 ? 0 : 46)
        .stageSpot { CGPoint(x: $0.width / 2 + 9, y: 9) }
    case .shelf:
      // 指针拖着一个文件，从右下挪到刘海边上（停在那一格的右边，不挡字）
      ZStack(alignment: .topLeading) {
        Image(systemName: "doc.fill")
          .font(.system(size: 18))
          .foregroundStyle(.white)
          .shadow(radius: 2, y: 1)
          .offset(x: -6, y: 4)
        StageCursor()
      }
      .offset(x: step == 0 ? 150 : 70, y: step == 0 ? 70 : 6)
      .stageSpot { CGPoint(x: $0.width / 2 + 9, y: 15) }
    case .levelStay:
      DemoKey(held: step == 1, lit: step == 1) {
        Image(systemName: "speaker.wave.2.fill").font(.system(size: 11, weight: .semibold))
          .frame(width: 30, height: 24)
      }
      .stageSpot { CGPoint(x: max($0.width / 2 - 150, 26), y: 60) }
    case .sleep:
      DemoSpeakerWaves(enabled: sleepSound, wave: step == 1 ? 3 : 0)
        .scaleEffect(0.8)
        .opacity(step == 1 ? 1 : 0.4)
        .stageSpot { CGPoint(x: min($0.width / 2 + 150, $0.width - 30), y: 56) }
    case .focusQuiet:
      Image(systemName: "bolt.fill")
        .font(.system(size: 16, weight: .semibold))
        .foregroundStyle(Style.brand)
        .opacity(step == 1 ? 1 : 0)
        .scaleEffect(step == 1 ? 1 : 0.6)
        .stageSpot { CGPoint(x: max($0.width / 2 - 150, 26), y: 58) }
    default: EmptyView()
    }
  }

  // MARK: 说明

  /// 舞台底下那一句：「怎么做 → 会怎样」，关着的写「· 关着」
  private var caption: Text {
    let click = String(
      localized: "island.demo.click", defaultValue: "点刘海", comment: "设置演示的说明：点刘海 → …（短说法）")
    let focusOn = String(
      localized: "island.demo.focusOn", defaultValue: "专注模式开着",
      comment: "设置演示的说明：专注模式开着 → …（短说法）")
    switch scene {
    case .idleNotch:
      return idleNotch
        ? .demoCaption(String(localized: "空闲时"), result: String(localized: "菜单栏正中留着刘海"))
        : .demoCaption(String(localized: "空闲时"), result: String(localized: "不画，停上去才长出来"))
    case .history:
      return showsHistory
        ? .demoCaption(click, result: String(localized: "下面列出最近的提示"))
        : .demoCaption(click, result: String(localized: "只有快捷动作，不列提示"))
    case .shelf:
      let drag = String(localized: "拖着文件到刘海")
      return shelf
        ? .demoCaption(drag, result: String(localized: "长出一格，松手放进暂存"))
        : .demoCaption(drag, result: nil, unset: .off)
    case .menuBarIcons:
      return menuBarIcons
        ? .demoCaption(click, result: String(localized: "一排收起的菜单栏图标"))
        : .demoCaption(click, result: String(localized: "不列菜单栏图标"))
    case .actions:
      return .demoCaption(click, result: String(localized: "开着的快捷动作排成一排"))
    case .action(let action):
      let name = String(localized: action.titleResource)
      if !action.isActive {
        return .demoCaption(name, result: String(localized: "功能关着，不出现"))
      }
      if HotKeyAction.islandOff(actionsOff).contains(action) {
        return .demoCaption(name, result: nil, unset: .off)
      }
      return .demoCaption(name, result: String(localized: "在那一排上"))
    case .trackPeek:
      return trackPeek
        ? .demoCaption(String(localized: "换歌时"), result: String(localized: "垂下一条歌名"))
        : .demoCaption(String(localized: "换歌时"), result: String(localized: "只换封面"))
    case .favorite:
      return musicFavorite
        ? .demoCaption(String(localized: "播放卡片"), result: String(localized: "多一颗心，点了收藏"))
        : .demoCaption(String(localized: "播放卡片"), result: String(localized: "没有收藏按钮"))
    case .hidesWhenActive:
      return hidesWhenActive
        ? .demoCaption(String(localized: "切到放歌的 App"), result: String(localized: "刘海两边收起"))
        : .demoCaption(String(localized: "切到放歌的 App"), result: String(localized: "照样挂着"))
    case .eventLead:
      return .demoCaption(
        String(localized: "开会前 \(eventLead) 分钟"), result: String(localized: "刘海两边开始倒数"))
    case .month:
      return monthCalendar
        ? .demoCaption(click, result: String(localized: "快捷动作下面一块月历"))
        : .demoCaption(click, result: String(localized: "没有月历"))
    case .dots:
      return calendarDots
        ? .demoCaption(String(localized: "有日程的日子"), result: String(localized: "数字下面一个点"))
        : .demoCaption(String(localized: "月历上"), result: String(localized: "不标出日程"))
    case .colors:
      return calendarColors
        ? .demoCaption(String(localized: "日程"), result: String(localized: "用所在日历的颜色"))
        : .demoCaption(String(localized: "日程"), result: String(localized: "一律用强调色"))
    case .declined:
      return showDeclined
        ? .demoCaption(String(localized: "拒绝了的日程"), result: String(localized: "也倒数、也列出来"))
        : .demoCaption(String(localized: "拒绝了的日程"), result: String(localized: "不倒数、不列"))
    case .calendarPick(let swatch):
      return hiddenCalendars.split(separator: "\n").contains(where: { $0 == swatch.id })
        ? .demoCaption(String(localized: "这个日历"), result: String(localized: "日程不列、不倒数"))
        : .demoCaption(String(localized: "这个日历"), result: String(localized: "日程照常列出"))
    case .levelStay:
      let seconds = levelStay == 2.2 ? "2" : levelStay.formatted()
      return .demoCaption(
        String(localized: "按音量键"), result: String(localized: "停 \(seconds) 秒收回"))
    case .focus:
      return focus
        ? .demoCaption(String(localized: "打开专注模式"), result: String(localized: "刘海两边说一声"))
        : .demoCaption(String(localized: "打开专注模式"), result: nil, unset: .off)
    case .focusPinned:
      return focusPinned
        ? .demoCaption(focusOn, result: String(localized: "一直挂在刘海两边"))
        : .demoCaption(focusOn, result: String(localized: "说一声就收起"))
    case .sleep:
      return sleepSound
        ? .demoCaption(String(localized: "打开睡眠模式"), result: String(localized: "响一声轻的"))
        : .demoCaption(String(localized: "打开睡眠模式"), result: String(localized: "不出声"))
    case .focusWaveform:
      return focusWaveform
        ? .demoCaption(String(localized: "开着专注模式"), result: String(localized: "右边换成模式图标"))
        : .demoCaption(String(localized: "开着专注模式"), result: String(localized: "右边照旧是跳动条"))
    case .focusQuiet:
      return focusQuiet
        ? .demoCaption(String(localized: "专注时接上电源"), result: String(localized: "不弹提示"))
        : .demoCaption(String(localized: "专注时接上电源"), result: String(localized: "照样弹提示"))
    case .notice(let kind):
      let (title, result) = Self.noticeCaption(kind)
      return noticeOn(kind)
        ? .demoCaption(title, result: result) : .demoCaption(title, result: nil, unset: .off)
    }
  }

  /// 系统提示那一句的两半
  private static func noticeCaption(_ kind: IslandPreview.Notice) -> (String, String) {
    switch kind {
    case .power: (String(localized: "接上电源"), String(localized: "刘海两边出电量"))
    case .battery: (String(localized: "电量降到 \(20)%"), String(localized: "提醒一次"))
    case .headphones:
      (
        String(
          localized: "island.demo.headphones", defaultValue: "耳机连上",
          comment: "设置演示的说明：耳机连上 → …（短说法）"), String(localized: "刘海两边出电量")
      )
    case .network:
      (
        String(
          localized: "island.demo.offline", defaultValue: "断网", comment: "设置演示的说明：断网 → …（短说法）"),
        String(localized: "刘海上说一声")
      )
    case .lowPower: (String(localized: "打开低电量模式"), String(localized: "刘海两边说一声"))
    }
  }
}

/// 放歌的那个 App 的窗口（切到它时盖到前面）：一块窗口、中间一个音符
private struct PlayerWindowSketch: View {
  var body: some View {
    ZStack {
      ThumbnailBlock(radius: 6)
      HStack(spacing: 8) {
        RoundedRectangle(cornerRadius: 4, style: .continuous)
          .fill(
            LinearGradient(
              colors: [.pink, .orange], startPoint: .topLeading, endPoint: .bottomTrailing)
          )
          .frame(width: 26, height: 26)
        VStack(alignment: .leading, spacing: 4) {
          Capsule().fill(.black.opacity(0.4)).frame(width: 50, height: 3)
          Capsule().fill(.black.opacity(0.18)).frame(width: 36, height: 3)
        }
      }
    }
    .frame(width: 130, height: 52)
  }
}

// MARK: 缩略图

/// 刘海岛「显示在」：左边一台带刘海的笔记本、右边一台外接显示器，岛（一小块黑）挂在选的那块屏的正中；没选的那块淡一点
struct IslandDisplayThumbnail: View {
  /// 主显示器（外接的那台）
  let main: Bool

  var body: some View {
    ThumbnailDesk {
      // 笔记本：屏幕 + 底座，屏幕顶上一块刘海
      ThumbnailBlock(radius: 1.5).frame(width: 28, height: 18).offset(x: 6, y: 19)
        .opacity(main ? 0.6 : 1)
      Capsule().fill(Color(white: 0.55)).frame(width: 36, height: 2).offset(x: 2, y: 38)
      UnevenRoundedRectangle(
        bottomLeadingRadius: 1.2, bottomTrailingRadius: 1.2, style: .continuous
      )
      .fill(.black)
      .frame(width: main ? 5 : 15, height: main ? 2 : 3).offset(x: main ? 17.5 : 12.5, y: 19)
      // 外接显示器：屏幕 + 支架
      ThumbnailBlock(radius: 1.5).frame(width: 30, height: 20).offset(x: 38, y: 9)
        .opacity(main ? 1 : 0.6)
      Rectangle().fill(Color(white: 0.55)).frame(width: 2.5, height: 6).offset(x: 51.75, y: 29)
      Capsule().fill(Color(white: 0.55)).frame(width: 11, height: 1.5).offset(x: 47.5, y: 34.5)
      if main {
        UnevenRoundedRectangle(
          bottomLeadingRadius: 1.2, bottomTrailingRadius: 1.2, style: .continuous
        )
        .fill(.black)
        .frame(width: 15, height: 3).offset(x: 45.5, y: 9)
      }
    }
  }
}

/// 跳动条和进度条的颜色：岛上那张播放卡片（封面、两道字、右边几根跳动条、下面一条进度），颜色照选项
struct MediaColorThumbnail: View {
  let color: Island.MediaColor

  var body: some View {
    let tint: Color =
      switch color {
      case .artwork: Color(nsColor: .systemOrange)
      case .accent: Style.brand
      case .white: .white
      }
    ThumbnailDesk {
      VStack(alignment: .leading, spacing: 4) {
        HStack(spacing: 4) {
          RoundedRectangle(cornerRadius: 2, style: .continuous)
            .fill(
              LinearGradient(
                colors: [.pink, .orange], startPoint: .topLeading, endPoint: .bottomTrailing)
            )
            .frame(width: 12, height: 12)
          VStack(alignment: .leading, spacing: 2) {
            Capsule().fill(.white.opacity(0.85)).frame(width: 16, height: 2)
            Capsule().fill(.white.opacity(0.4)).frame(width: 11, height: 2)
          }
          Spacer(minLength: 0)
          HStack(alignment: .center, spacing: 1.5) {
            ForEach([5.0, 9, 6, 8], id: \.self) { height in
              Capsule().fill(tint).frame(width: 1.5, height: height)
            }
          }
        }
        Capsule().fill(.white.opacity(0.2)).frame(height: 2)
          .overlay(alignment: .leading) { Capsule().fill(tint).frame(width: 26, height: 2) }
      }
      .padding(.horizontal, 6)
      .frame(width: 58, height: 28)
      .background(
        UnevenRoundedRectangle(bottomLeadingRadius: 7, bottomTrailingRadius: 7, style: .continuous)
          .fill(.black)
      )
      .offset(x: 7, y: 4)
    }
  }
}

/// 日程开始时：照常（刘海两边挂着倒数）/ 边框（四边亮一圈，岛上挂一张能加入会议的卡）/ 全屏（暗下来，正中一张卡）
struct EventAlertThumbnail: View {
  let alert: NextEvent.StartAlert

  var body: some View {
    ThumbnailDesk {
      switch alert {
      case .normal:
        wings.offset(x: 22, y: 4)
      case .glow:
        RoundedRectangle(cornerRadius: 2, style: .continuous)
          .strokeBorder(Style.brand.opacity(0.35), lineWidth: 4)
          .frame(width: 72, height: 46)
        RoundedRectangle(cornerRadius: 2, style: .continuous)
          .strokeBorder(Style.brand, lineWidth: 1.5)
          .frame(width: 72, height: 46)
        card(width: 32).offset(x: 20, y: 4)
      case .full:
        Color.black.opacity(0.72).frame(width: 72, height: 46)
        card(width: 34).offset(x: 19, y: 13)
      }
    }
  }

  /// 刘海两边：左边日历的小色点、右边一道读数
  private var wings: some View {
    HStack(spacing: 0) {
      Circle().fill(Style.brand).frame(width: 3, height: 3).frame(width: 7)
      Spacer(minLength: 0)
      Capsule().fill(.white.opacity(0.85)).frame(width: 5, height: 1.5).frame(width: 7)
    }
    .frame(width: 28, height: 5)
    .background(
      UnevenRoundedRectangle(bottomLeadingRadius: 2, bottomTrailingRadius: 2, style: .continuous)
        .fill(.black))
  }

  /// 一张能加入会议的卡：两道字 + 强调色的「加入」按钮
  private func card(width: CGFloat) -> some View {
    VStack(alignment: .leading, spacing: 2.5) {
      Capsule().fill(.white.opacity(0.85)).frame(width: width * 0.55, height: 2)
      Capsule().fill(.white.opacity(0.4)).frame(width: width * 0.4, height: 2)
      Capsule().fill(Style.brand).frame(width: width * 0.45, height: 4)
    }
    .padding(4)
    .frame(width: width, alignment: .leading)
    .background(
      RoundedRectangle(cornerRadius: 3.5, style: .continuous).fill(Color(white: 0.08)))
  }
}

// MARK: ⓘ 弹出框里的（「高级…」）

/// 岛的一小块黑：刘海那种平顶、下面两个圆角（收着时是一条，展开成卡片）
private struct IslandBlob: View {
  var size: CGSize
  var outlined = false

  var body: some View {
    let shape = UnevenRoundedRectangle(
      bottomLeadingRadius: min(size.height / 2, 14), bottomTrailingRadius: min(size.height / 2, 14),
      style: .continuous)
    shape.fill(.black)
      .overlay(shape.stroke(.white.opacity(outlined ? 0.5 : 0), lineWidth: 1))
      .frame(width: size.width, height: size.height)
  }
}

/// 触感反馈：左边岛上切到下一首（封面换了），右边触控板——开着时轻轻一下（一圈波纹），关着没动静
struct IslandHapticsDemo: View {
  let on: Bool
  var staged: Int? = nil

  var body: some View {
    DemoStepper(last: 1, staged: staged) { step in
      let caption: Text =
        on
        ? .demoCaption(String(localized: "切歌、展开时"), result: String(localized: "触控板轻轻一下"))
        : .demoCaption(String(localized: "切歌、展开时"), result: String(localized: "触控板不动"))
      StagePlainCanvas(caption: caption) {
        HStack(spacing: 22) {
          HStack(spacing: 0) {
            RoundedRectangle(cornerRadius: 3, style: .continuous)
              .fill(
                LinearGradient(
                  colors: step == 0 ? [.pink, .orange] : [.teal, .blue], startPoint: .topLeading,
                  endPoint: .bottomTrailing)
              )
              .frame(width: 14, height: 14)
              .frame(width: 26)
            Spacer(minLength: 0)
            Image(systemName: "forward.fill").font(.system(size: 9, weight: .semibold))
              .foregroundStyle(.white.opacity(step == 1 ? 0.95 : 0))
              .frame(width: 26)
          }
          .frame(width: 104, height: 22)
          .background(IslandBlob(size: CGSize(width: 104, height: 22)))
          DemoHapticRipple(
            enabled: on && step == 1, pulse: step == 1 ? 0.85 : 0,
            size: CGSize(width: 84, height: 52))
        }
      }
    }
  }
}

/// 展开时模糊四周：一块小桌面（窗口、几行字），岛长成卡片；开着时卡片四周一圈化开、看不清，关着照旧清楚
struct IslandBlurDemo: View {
  let on: Bool
  var staged: Int? = nil
  @Environment(\.colorScheme) private var colorScheme

  var body: some View {
    DemoStepper(last: 1, staged: staged) { step in
      let caption: Text =
        on
        ? .demoCaption(String(localized: "展开时"), result: String(localized: "四周模糊"))
        : .demoCaption(String(localized: "展开时"), result: String(localized: "四周照旧清楚"))
      let open = step == 1
      StagePlainCanvas(caption: caption) {
        ZStack(alignment: .top) {
          LinearGradient(
            colors: AppearanceThumbnail.wallpaper(dark: colorScheme == .dark), startPoint: .top,
            endPoint: .bottom)
          // 桌面上的三扇窗口：顶上一条颜色、几行字
          HStack(spacing: 10) {
            ForEach([Color.pink, .teal, .orange], id: \.self) { color in
              VStack(alignment: .leading, spacing: 4) {
                color.frame(height: 6)
                ForEach([0.8, 0.55, 0.7], id: \.self) { width in
                  Capsule().fill(.black.opacity(0.45)).frame(width: 50 * width, height: 3)
                    .padding(.leading, 6)
                }
              }
              .frame(width: 64, height: 46, alignment: .top)
              .background(ThumbnailBlock(radius: 4))
              .clipShape(RoundedRectangle(cornerRadius: 4, style: .continuous))
            }
          }
          .padding(.top, 16)
          // 化开的一圈：卡片四周的颜色和字糊成一片，越往外越清楚（屏外画不出真的模糊，用一层渐变的雾代替）
          Ellipse()
            .fill(
              RadialGradient(
                colors: [fog, fog.opacity(0.85), fog.opacity(0)], center: .center,
                startRadius: 10, endRadius: 92)
            )
            .frame(width: 210, height: 120)
            .offset(y: -40)
            .opacity(on && open ? 1 : 0)
          IslandBlob(size: open ? CGSize(width: 96, height: 36) : CGSize(width: 44, height: 8))
        }
        // 雾那一层比桌面高：贴着上边摆，多出来的裁掉
        .frame(width: 230, height: 70, alignment: .top)
        .clipShape(RoundedRectangle(cornerRadius: 6, style: .continuous))
      }
    }
  }

  /// 雾的颜色：浅色桌面上是一层发白的毛玻璃，深色上是一层灰
  private var fog: Color { Color(white: colorScheme == .dark ? 0.3 : 0.96) }
}

/// 描一圈细边：深色桌面上展开的岛——开着时一圈细边看得清轮廓，关着黑的融进黑的里
struct IslandOutlineDemo: View {
  let on: Bool
  var staged: Int? = nil

  var body: some View {
    DemoStepper(last: 1, staged: staged) { step in
      let caption: Text =
        on
        ? .demoCaption(
          String(localized: "深色桌面上"),
          result: String(
            localized: "island.demo.outline", defaultValue: "描一圈细边",
            comment: "设置演示的说明：深色桌面上 → 描一圈细边（短说法）"))
        : .demoCaption(String(localized: "深色桌面上"), result: String(localized: "轮廓融进去"))
      let open = step == 1
      StagePlainCanvas(caption: caption) {
        ZStack(alignment: .top) {
          LinearGradient(
            colors: [Color(white: 0.1), Color(white: 0.04)], startPoint: .top, endPoint: .bottom)
          IslandBlob(
            size: open ? CGSize(width: 110, height: 40) : CGSize(width: 50, height: 9),
            outlined: on && open)
        }
        .frame(width: 230, height: 70)
        .clipShape(RoundedRectangle(cornerRadius: 6, style: .continuous))
      }
    }
  }
}

// MARK: 行上的几句（缩略图那几行的副标题，随选项换；别写成三元式：抽字会漏）

enum IslandDemoText {
  static func display(_ display: Island.Display) -> LocalizedStringResource {
    if display == .main { return "主显示器没有刘海时，在菜单栏正中画一个" }
    return "挂在有刘海的那块屏上"
  }

  static func mediaColor(_ color: Island.MediaColor) -> LocalizedStringResource {
    switch color {
    case .artwork: "封面的颜色：跟着每首歌的封面变"
    case .accent: "跟着强调色"
    case .white: "一律白色"
    }
  }

  static func eventAlert(_ alert: NextEvent.StartAlert) -> LocalizedStringResource {
    switch alert {
    case .normal: "刘海上照常倒数，开始后挂 5 分钟"
    case .glow: "四边亮一圈，刘海上一张卡能加入会议"
    case .full: "每块屏一张全屏卡，能加入会议"
    }
  }
}
