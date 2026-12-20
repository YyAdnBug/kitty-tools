// 设置窗右边那一栏演示窗格（2026-12-18 用户拍板「右侧窗格」，拍板页 https://claude.ai/artifact/CTDcqfbxfkxme8JTRsh3VT，
// PLAN §10「设置的演示」最后一条）。先试点剪贴板、启动器、通用三页，用户在真窗口里试过后推到全部页（同日）：每一页的画面在
// 它自己的 <页>Pane.swift，插件页和插件介绍页画插件自己那一页的（PluginsPane）。
// 一页要给的只有三样：
//   1. 每一行指哪一块、小标签、一句话、过程类每一步停多久：PanePoint（页里一个 static func point(_:detail:)）
//   2. 这一页写实的画面：一个视图，收 item、detail 和 step；要指的那几块挂 .paneSpot(…)（整块被指时也算它的，写进 also），
//      只在整块被指时才亮着的挂 .paneDim(in:)，整块本身挂 .paneRing(…)；共用的小件（桌面、App 图标、窗口外框…）在 PaneParts.swift
//   3. PaneContent 的两个 switch 各加一行（新页漏了编不过）、登记表里这一页外面和子页的行写 .pane("…")、
//      页面最上面摆 SettingsPaneStrip(page:)（窗格收着时退回的那一条；SubpageForm 自己摆）
// 一个登记项底下好几行的（通用 › 功能里的每个功能、主界面的每一格、浏览器的每一家、来源的每一个、同步的每一类）挂
// .paneRow(item, detail:)：卡片停到那一行，画面按 detail 指它那一块。
// 骨架：
// - SettingsPane（挂在 SettingsNavigation 上：剪贴板页是单独一个宿主视图，环境只经导航状态带过去）：指着哪一行、那一行在窗口里的框、
//   要不要窗格（工具栏开关，这台 Mac 自己的偏好 Prefs.settingsDemoPane，不注册默认值）、窗口放不放得下（SettingsWindow 量）
// - 行（PaneRow，settingsAnchor 在登记成 .pane 的行上接）：指针在它上面动了、停 0.12 s 才报给窗格，离开表单不清（卡片停在最后那一行上）；
//   指针在哪一行上，哪一行铺一层淡底（Style.hoverFill，同系统设置）：指针一进来就亮、离开就灭，不等窗格、不淡入淡出
//   （2026-12-20 用户：原来左边一条 3 pt 强调色 + 强调色底，跟着窗格停 0.12 s 才换、再淡入，「迟滞感很严重」）；
//   内容从没动的指针底下滑过不亮（同窗格）。行的框用 .global：设置窗里套的几个宿主视图都按窗口算（2026-12-18 实测）。
//   **滚动时不许有活**（2026-12-20 用户：滚动「非常非常卡」，尤其插件页；屏外量每滚一帧主线程：插件页窗格关着 3.8 ms、
//   指着一行 6.5 ms、滚过一行换一张插件画面 15.8 ms——换一张约 50 ms，各行一直量 .global 的框本身就占 1.3–1.8 ms）：
//   只有指着的那一行量框；内容从没动的指针底下滑过不算指着（SettingsPane.hover）；卡片等滚动停下 0.15 s 再跟过去（follow）
// - 窗格（SettingsRoot 的 .inspector）：卡片挪到和那一行齐平（夹在窗格里，settle 滑过去；放不下时卡片底边和那一行底边齐平）；
//   没停过任何一行时在顶上画这一页现在的样子。只在页面本身和它推进的子页（SettingsSubpage、通用的「功能」）上出，再往里的详情页
//   （网页搜索、命令和别名、怎么写脚本…）不出：那里的行照旧 ⓘ
// - 窗口窄于 minWindowWidth、或者用户关了窗格：页头退回一条矮的（SettingsPaneStrip，横着摆同一张卡）
// - 画面：被指的那一块描一圈强调色，别的淡到 0.3；小标签骑在画面上沿（左边对着圈，一半落在标题和画面之间的空里、一半压着
//   画面顶上那条菜单栏），圈本身贴着上沿时骑在下沿——不压画面里的内容。扫过只是那一圈跟着挪（glide），不换场景、不重头演。
//   改了设置由画面自己照 Style.Motion 过渡到新样子；过程类（beats 非空）停在那一行 0.5 s 后一步步循环演；
//   减弱动态效果、窗口在后台、截图自检（paneStaged）时停在最后一步
// - 读屏整块藏起来（装饰；行上的字已经说了）

import SwiftUI

/// 窗格的状态（每扇设置窗一份）
@Observable final class SettingsPane {
  /// 窗格多宽（拍板 260–320）
  static let width: CGFloat = 280
  /// 窗口比这窄就收起窗格：侧栏 190 + 表单至少 510（英文的缩略图行放得下）+ 窗格 280（2026-12-18 截图量的）
  static let minWindowWidth: CGFloat = 980
  /// 第一次打开设置窗（没存过大小）时的内容大小：放得下窗格
  static let firstWindow = NSSize(width: 1060, height: 640)

  /// 指着的那一行（停过的最后一行；换页、推进子页时清）
  private(set) var item: SettingsItem?
  /// 同一个登记项底下的哪一行（功能、主界面的一格、一家浏览器…；nil = 登记的那一行本身）
  private(set) var detail: String?
  /// 那一行在窗口里的框
  private(set) var rowFrame: CGRect?
  /// rowFrame 还是上一行的（刚换了行、新的那一行还没量到）：量到的第一个框当场摆，不等滚动停
  @ObservationIgnored private var fresh = true
  /// 指针最后在哪（窗口坐标）：滚动时内容从指针底下滑过、指针本身没动，不算指着
  @ObservationIgnored private var pointer: CGPoint?
  /// 等着换过去的那一行（停够 dwell 才换）
  @ObservationIgnored
  private var pending: (item: SettingsItem, detail: String?, task: Task<Void, Never>)?
  /// 等滚动停下再挪卡片
  @ObservationIgnored private var settling: Task<Void, Never>?
  /// 用户要不要窗格（工具栏开关）
  var wanted: Bool {
    didSet { if wanted != oldValue { defaults?.set(wanted, forKey: Prefs.settingsDemoPane) } }
  }
  /// 窗口放得下窗格（SettingsWindow 按窗口宽设；单测、截图自检直接摆）
  var fits = true
  /// 把设置窗放宽到放得下窗格（SettingsWindow 接；单测、截图自检不接）
  @ObservationIgnored var widen: () -> Void = {}
  /// 关窗格时把 widen 放宽的那一截收回去（SettingsWindow 接）
  @ObservationIgnored var narrow: () -> Void = {}
  @ObservationIgnored private let defaults: UserDefaults?

  /// defaults：开关存在哪（nil = 不存，单测）
  init(defaults: UserDefaults?) {
    self.defaults = defaults
    wanted = defaults?.object(forKey: Prefs.settingsDemoPane) as? Bool ?? true
  }

  /// 这一页推进到 path 这一层时有没有窗格：页面本身，和它推进的子页（SettingsSubpage、通用的「功能」）；再往里的详情页
  /// （网页搜索、命令和别名、怎么写脚本、应用别名…）没有——那里的行照旧 ⓘ
  static func covers(_ page: SettingsPage, path: [String]) -> Bool {
    guard let route = path.first else { return true }
    return path.count == 1
      && (SettingsSubpage(route: route)?.page == page || route == FeaturesPage.route
        || (page == .plugins && PluginsPage.plugin(route: route) != nil))
  }

  /// 这一页的卡片指着哪一行：这一页自己的行。插件页借通用页「插件」那一项、detail 是停着的插件；推进到一个插件的介绍页时
  /// 就是那个插件（PluginsPane）
  func target(on page: SettingsPage, path: [String]) -> (item: SettingsItem?, detail: String?) {
    if page == .plugins {
      if let plugin = path.first.flatMap(PluginsPage.plugin(route:)) {
        return (nil, plugin.rawValue)
      }
      return item == .generalPlugins ? (item, detail) : (nil, nil)
    }
    return item?.page == page ? (item, detail) : (nil, nil)
  }

  /// 此刻出不出窗格
  func shows(_ page: SettingsPage, path: [String]) -> Bool {
    wanted && fits && Self.covers(page, path: path)
  }

  /// 指针在一行上停多久才换过去：扫过好几行时不一行行重画画面
  static let dwell: Duration = .milliseconds(120)
  /// 指着的那一行挪了以后停多久卡片才跟过去：滚动当中不每帧挪
  static let settle: Duration = .milliseconds(150)

  /// 指针在一行上动了（pointer：窗口坐标）。没动的不算（滚动），返回 false；停够 dwell 才换过去
  @discardableResult func hover(_ item: SettingsItem, detail: String?, at pointer: CGPoint) -> Bool
  {
    guard pointer != self.pointer else { return false }
    self.pointer = pointer
    if let pending, pending.item == item, pending.detail == detail { return true }
    pending?.task.cancel()
    pending = nil
    guard item != self.item || detail != self.detail else { return true }
    let task = Task { [weak self] in
      try? await Task.sleep(for: Self.dwell)
      guard !Task.isCancelled, let self else { return }
      self.pending = nil
      self.point(at: item, detail: detail, frame: nil)
    }
    pending = (item, detail, task)
    return true
  }

  /// 指到一行上（frame：它在窗口里的框；nil = 等那一行自己量到了报上来，卡片先留在原处）
  func point(at item: SettingsItem, detail: String? = nil, frame: CGRect?) {
    if self.item != item || self.detail != detail {
      fresh = true
      settling?.cancel()
    }
    if self.item != item { self.item = item }
    if self.detail != detail { self.detail = detail }
    if let frame {
      fresh = false
      if rowFrame != frame { rowFrame = frame }
    }
  }

  /// 指着的那一行量到的框（滚动、排版时一直报）：刚换过来的当场摆，之后等它停下 settle 再挪
  func follow(_ item: SettingsItem, detail: String?, frame: CGRect) {
    guard self.item == item, self.detail == detail, rowFrame != frame else { return }
    settling?.cancel()
    if fresh {
      fresh = false
      rowFrame = frame
      return
    }
    settling = Task { [weak self] in
      try? await Task.sleep(for: Self.settle)
      guard !Task.isCancelled, let self, self.item == item, self.detail == detail else { return }
      self.rowFrame = frame
    }
  }

  func reset() {
    pending?.task.cancel()
    pending = nil
    settling?.cancel()
    fresh = true
    if item != nil { item = nil }
    if detail != nil { detail = nil }
    if rowFrame != nil { rowFrame = nil }
  }

  /// 工具栏开关：关掉（打开时放宽过窗口就收回去）；或者打开，窗口放不下时放宽窗口。窗格和窗口宽度一下子变好、不动画
  /// （2026-12-20 用户录屏：窗口边缩边把还没收的窗格往表单里推，「不能直接收起吗」）
  func toggle(on page: SettingsPage, path: [String]) {
    withTransaction(.instant) {
      guard !shows(page, path: path) else {
        wanted = false
        narrow()
        return
      }
      wanted = true
      if !fits { widen() }
    }
  }
}

extension SettingsNavigation {
  /// 停在的这一层有窗格（工具栏开关在不在）
  var coversPane: Bool { SettingsPane.covers(page, path: path) }
  /// 此刻窗格出着
  var showsPane: Bool { pane.shows(page, path: path) }
  func togglePane() { pane.toggle(on: page, path: path) }
}

/// 一行在窗格里怎么讲
struct PanePoint {
  /// 卡片顶上那一行（nil = 那一行的标题）
  var title: LocalizedStringResource? = nil
  /// 指哪一块（画面里 .paneSpot 的 id；nil = 不指）
  var spot: AnyHashable? = nil
  /// 那一块旁边的小标签
  var tag: LocalizedStringResource? = nil
  /// 卡片下面一句话
  var note: LocalizedStringResource? = nil
  /// 过程类：每一步停多久（毫秒），停在这一行上 step 从 0（之前）走到 beats.count - 1（之后）再从头；空 = 不演。
  /// 不演时（还没停够、减弱动态效果、窗口在后台）画最后一步
  var beats: [Int] = []
}

/// 各页的窗格内容（mac-native §1：一个 switch 分发，不建协议）
enum PaneContent {
  static func point(_ page: SettingsPage, _ item: SettingsItem?, detail: String? = nil)
    -> PanePoint
  {
    switch page {
    case .clipboard: ClipboardPane.point(item)
    case .launcher: LauncherPane.point(item, detail: detail)
    case .general: GeneralPane.point(item, detail: detail)
    case .translate: TranslatePane.point(item, detail: detail)
    case .snippets: SnippetsPane.point(item)
    case .notes: NotesPane.point(item, detail: detail)
    case .reminders: RemindersPane.point(item)
    case .hotkeys: HotkeysPane.point(item, detail: detail)
    case .about: AboutPane.point(item)
    case .screenshot: ScreenshotPane.point(item)
    case .record: RecordPane.point(item)
    case .transcribe: TranscribePane.point(item)
    case .statusScreen: StatusScreenPane.point(item, detail: detail)
    case .dockPreview: DockPreviewPane.point(item, detail: detail)
    case .launchpad: LaunchpadPane.point(item)
    case .menuBarTidy: MenuBarTidyPane.point(item, detail: detail)
    case .finderMenu: FinderMenuPane.point(item, detail: detail)
    case .trackpadGestures: TrackpadGesturesPane.point(item, detail: detail)
    case .appShortcuts: AppShortcutsPane.point(item)
    case .keyRemapping: KeyRemappingPane.point(item, detail: detail)
    case .plugins: PluginsPane.point(detail: detail)
    case .island: IslandPane.point(item, detail: detail)
    case .keepAwake: KeepAwakePane.point(item)
    case .bluetoothSnooze: BluetoothSnoozePane.point(item)
    case .smoothScroll: SmoothScrollPane.point(item, detail: detail)
    case .windowLayout: WindowLayoutPane.point(item)
    }
  }

  @ViewBuilder static func picture(
    _ page: SettingsPage, item: SettingsItem?, detail: String?, step: Int
  ) -> some View {
    switch page {
    case .clipboard: ClipboardPane(item: item, step: step)
    case .launcher: LauncherPane(item: item, detail: detail, step: step)
    case .general: GeneralPane(item: item, detail: detail, step: step)
    case .translate: TranslatePane(item: item, detail: detail, step: step)
    case .snippets: SnippetsPane(item: item, step: step)
    case .notes: NotesPane(item: item, step: step)
    case .reminders: RemindersPane(item: item, step: step)
    case .hotkeys: HotkeysPane(item: item, detail: detail, step: step)
    case .about: AboutPane(item: item, step: step)
    case .screenshot: ScreenshotPane(item: item, step: step)
    case .record: RecordPane(item: item, step: step)
    case .transcribe: TranscribePane(item: item, step: step)
    case .statusScreen: StatusScreenPane(item: item, detail: detail, step: step)
    case .dockPreview: DockPreviewPane(item: item, step: step)
    case .launchpad: LaunchpadPane(item: item, step: step)
    case .menuBarTidy: MenuBarTidyPane(item: item, detail: detail, step: step)
    case .finderMenu: FinderMenuPane(item: item, detail: detail, step: step)
    case .trackpadGestures: TrackpadGesturesPane(item: item, detail: detail, step: step)
    case .appShortcuts: AppShortcutsPane(item: item, step: step)
    case .keyRemapping: KeyRemappingPane(item: item, detail: detail)
    case .plugins: PluginsPane(detail: detail, step: step)
    case .island: IslandPane(item: item, detail: detail, step: step)
    case .keepAwake: KeepAwakePane(item: item, step: step)
    case .bluetoothSnooze: BluetoothSnoozePane(item: item, step: step)
    case .smoothScroll: SmoothScrollPane(item: item, detail: detail, step: step)
    case .windowLayout: WindowLayoutPane(item: item, step: step)
    }
  }
}

extension EnvironmentValues {
  /// 窗格画面此刻指着哪一块（PanePoint.spot）
  @Entry var paneSpot: AnyHashable? = nil
  /// 截图自检：过程摆到第几步（不演）
  @Entry var paneStaged: Int? = nil
}

extension View {
  /// 画面里能被指的一块：被指着时描一圈；指着别的块时淡下去（also：这几块被指时它也算在里面、不淡，如整个面板）
  func paneSpot(_ id: some Hashable, also: [AnyHashable] = []) -> some View {
    modifier(PaneSpotMark(ring: AnyHashable(id), members: [AnyHashable(id)] + also))
  }

  /// 只淡不描：指着的不是这几块时淡下去（面板里没单独讲的那几行）
  func paneDim(in ids: [AnyHashable]) -> some View {
    modifier(PaneSpotMark(ring: nil, members: ids))
  }

  /// 只描不淡：一整块（整个面板）被指时描它，里面各块自己管淡不淡
  func paneRing(_ id: some Hashable) -> some View {
    modifier(PaneSpotMark(ring: AnyHashable(id), members: nil))
  }

  /// 设置里的一行接到窗格上（SettingsAnchor 在登记成 .pane 的行上接）：停上去报给窗格、铺一层淡底
  func paneRow(_ item: SettingsItem, pane: SettingsPane) -> some View {
    modifier(PaneRow(item: item, detail: nil, pane: pane, marks: true, fills: true))
  }

  /// 一个登记项底下的又一行（某个功能、主界面的一格、一家浏览器…）：停上去报给窗格，画面按 detail 指它那一块；铺它自己的淡底
  /// （fills: false = 不是整行、自己有悬停底的小格子，如菜单栏收纳那排图标）
  func paneRow(_ item: SettingsItem, detail: String, fills: Bool = true) -> some View {
    modifier(PaneHover(item: item, detail: detail, marks: true, fills: fills))
  }

  /// 同一行的另一块（排除的 App 列表本身）：只报指针，不另铺底
  func paneHover(_ item: SettingsItem) -> some View {
    modifier(PaneHover(item: item, detail: nil, marks: false, fills: false))
  }
}

/// 被指着的那几块的框（画面坐标）：描圈画在整张画面上面，不被面板的圆角裁掉
private struct PaneSpotKey: PreferenceKey {
  static var defaultValue: [Anchor<CGRect>] { [] }
  static func reduce(value: inout [Anchor<CGRect>], nextValue: () -> [Anchor<CGRect>]) {
    value += nextValue()
  }
}

private struct PaneSpotMark: ViewModifier {
  /// 被指着时描的是不是它
  let ring: AnyHashable?
  /// 指着这几块之一时不淡；nil = 从不淡
  let members: [AnyHashable]?
  @Environment(\.paneSpot) private var spot

  func body(content: Content) -> some View {
    let dimmed = spot.map { spot in members.map { !$0.contains(spot) } ?? false } ?? false
    content
      .opacity(dimmed ? 0.3 : 1)
      // 加进去、不盖掉：整块（面板）里面还有被指的小块
      .transformAnchorPreference(key: PaneSpotKey.self, value: .bounds) { value, anchor in
        if ring != nil, ring == spot { value.append(anchor) }
      }
  }
}

/// 设置里接到窗格上的一行：指针在上面动了报给窗格（SettingsPane.hover）、铺淡底；只有指着的那一行量自己的框（marks 那一块：
/// 同一行的另一块不量，免得两块轮流报、卡片来回跳）
private struct PaneRow: ViewModifier {
  let item: SettingsItem
  let detail: String?
  let pane: SettingsPane
  let marks: Bool
  /// 铺淡底（整行才铺）
  let fills: Bool
  /// 指针在这一行上（自己记：只重画这一行，不让整页的行都跟着窗格的状态重算）
  @State private var hovered = false

  func body(content: Content) -> some View {
    let isOn = pane.item == item && pane.detail == detail
    content
      .background {
        if fills && hovered { PaneRowMark() }
      }
      .background {
        if marks && isOn {
          Color.clear
            .onGeometryChange(for: CGRect.self) {
              $0.frame(in: .global)
            } action: { rect in
              pane.follow(item, detail: detail, frame: rect)
            }
        }
      }
      .onContinuousHover(coordinateSpace: .global) { phase in
        switch phase {
        case .active(let pointer):
          // 内容从没动的指针底下滑过（滚动）不亮
          if pane.hover(item, detail: detail, at: pointer), !hovered { hovered = true }
        case .ended:
          if hovered { hovered = false }
        }
      }
  }
}

private struct PaneHover: ViewModifier {
  let item: SettingsItem
  let detail: String?
  let marks: Bool
  let fills: Bool
  @Environment(SettingsNavigation.self) private var navigation: SettingsNavigation?

  func body(content: Content) -> some View {
    if let pane = navigation?.pane {
      content.modifier(
        PaneRow(item: item, detail: detail, pane: pane, marks: marks, fills: fills))
    } else {
      content
    }
  }
}

/// 指针底下那一行的淡底：一下子出、一下子没。分组表单每行四边各留 10 pt（macOS 27 屏外量的），铺满到两边和上下的
/// 分隔线（分隔线还看得见）；分组首尾两行由表单裁成圆角
private struct PaneRowMark: View {
  var body: some View {
    Rectangle().fill(Style.hoverFill)
      .padding(-10)
      .allowsHitTesting(false)
      .accessibilityHidden(true)
  }
}

/// 窗格那一栏：卡片挪到和指着的那一行齐平
struct SettingsPaneColumn: View {
  let page: SettingsPage
  @Environment(SettingsNavigation.self) private var navigation
  @Environment(\.accessibilityReduceMotion) private var reduceMotion
  /// 这一栏在窗口里的框、卡片多高（夹的时候用）
  @State private var column = CGRect.zero
  @State private var cardHeight: CGFloat = 0

  private static let margin: CGFloat = 12

  var body: some View {
    let pane = navigation.pane
    let target = pane.target(on: page, path: navigation.path)
    let top = top(row: target.item == nil ? nil : pane.rowFrame)
    // 卡片摆在一块不占尺寸的底上（overlay）：换一行卡片高矮一变，这一栏报给窗口的尺寸不跟着变——不然整扇窗口连左边的表单
    // 都要重新排一遍（2026-12-20 屏上量：换一行主线程 34–50 ms、最长 155 ms，只摆一张卡时 14–20 ms）
    Color.clear
      .overlay(alignment: .top) {
        SettingsPaneCard(page: page, item: target.item, detail: target.detail)
          .onGeometryChange(for: CGFloat.self) {
            $0.size.height
          } action: {
            cardHeight = $0
          }
          .padding(.horizontal, Self.margin)
          .offset(y: top)
          // 减弱动态效果：一下子到那一行旁边
          .animation(reduceMotion ? nil : Style.Motion.settle.curve, value: top)
      }
      .onGeometryChange(for: CGRect.self) {
        $0.frame(in: .global)
      } action: {
        column = $0
      }
      .accessibilityHidden(true)
  }

  /// 卡片的上沿：标题和那一行的上沿齐平；靠下的行放不下整张卡时，卡片底边和那一行底边齐平；都夹在这一栏里。没指着行时在顶上
  private func top(row: CGRect?) -> CGFloat {
    guard let row, column.height > 0 else { return Self.margin }
    let lowest = max(Self.margin, column.height - cardHeight - Self.margin)
    let wanted = row.minY - column.minY - 2
    if wanted <= lowest { return max(wanted, Self.margin) }
    return max(min(row.maxY - column.minY + 2 - cardHeight, lowest), Self.margin)
  }
}

/// 窗格收着时（窗口窄、用户关了）页头那一条：横着摆同一张卡。各页自己摆在表单上面
struct SettingsPaneStrip: View {
  let page: SettingsPage
  /// 截图自检单独画一页时没有导航状态：照样出这一条
  @Environment(SettingsNavigation.self) private var navigation: SettingsNavigation?

  var body: some View {
    if navigation?.showsPane != true {
      let target =
        navigation?.pane.target(on: page, path: navigation?.path ?? []) ?? (item: nil, detail: nil)
      SettingsPaneCard(page: page, item: target.item, detail: target.detail, strip: true)
        .padding(.horizontal, 20)
        .padding(.top, 10)
        .accessibilityHidden(true)
    }
  }
}

/// 一张卡：顶上行名，中间写实的画面（指着的那一块描一圈），下面一句话。strip：横着摆（页头那一条）
struct SettingsPaneCard: View {
  let page: SettingsPage
  let item: SettingsItem?
  var detail: String? = nil
  var strip = false
  @Environment(\.paneStaged) private var staged
  @Environment(\.accessibilityReduceMotion) private var reduceMotion
  /// 设置窗关了（只是收起来）、退到后台时不演
  @Environment(\.appearsActive) private var appearsActive
  /// 演到哪一行的第几步（换了行、还没开演时不认，画最后一步：不闪一下上一行的步数）
  @State private var playhead: (item: SettingsItem?, step: Int)?

  /// 画面多大（窗格 280 减两边各 12）。连标题和那一句约 240 高：640 高的窗口里靠下的行也大多齐平得上
  static let picture = CGSize(width: 256, height: 184)
  /// 页头那一条里画面缩多少（高 74）
  private static let stripScale: CGFloat = 0.4

  var body: some View {
    let point = PaneContent.point(page, item, detail: detail)
    let title = point.title ?? item?.info.title
    let live = !point.beats.isEmpty && staged == nil && !reduceMotion && appearsActive
    let last = max(point.beats.count - 1, 0)
    let shown = staged ?? (live && playhead?.item == item ? playhead?.step ?? last : last)
    Group {
      if strip {
        HStack(alignment: .center, spacing: 14) {
          picture(point, step: shown, tag: nil)
            .scaleEffect(Self.stripScale, anchor: .topLeading)
            .frame(
              width: Self.picture.width * Self.stripScale,
              height: Self.picture.height * Self.stripScale, alignment: .topLeading)
          words(title: title, note: point.note)
          Spacer(minLength: 0)
        }
        .frame(height: 90)
      } else {
        VStack(alignment: .leading, spacing: 8) {
          if let title {
            Text(plain: title).font(.system(size: 13, weight: .semibold))
              .lineLimit(2).fixedSize(horizontal: false, vertical: true)
          }
          picture(point, step: shown, tag: point.tag)
          if let note = point.note {
            Text(plain: note).font(.system(size: 12)).foregroundStyle(.secondary)
              .fixedSize(horizontal: false, vertical: true)
          }
        }
        .frame(width: Self.picture.width, alignment: .leading)
      }
    }
    .task(id: Loop(page: page, item: item, detail: detail, live: live, beats: point.beats)) {
      await loop(point.beats, live: live)
    }
  }

  private struct Loop: Hashable {
    let page: SettingsPage
    let item: SettingsItem?
    let detail: String?
    let live: Bool
    /// 每一步停多久跟着设置变（提示停多久）：变了从头演
    let beats: [Int]
  }

  private func words(title: LocalizedStringResource?, note: LocalizedStringResource?)
    -> some View
  {
    VStack(alignment: .leading, spacing: 3) {
      if let title {
        Text(plain: title).font(.system(size: 13, weight: .semibold)).lineLimit(1)
      }
      if let note {
        Text(plain: note).font(.system(size: 11.5)).foregroundStyle(.secondary).lineLimit(3)
      }
    }
  }

  private func picture(_ point: PanePoint, step: Int, tag: LocalizedStringResource?)
    -> some View
  {
    let shape = RoundedRectangle(cornerRadius: Style.Radius.card, style: .continuous)
    return PaneContent.picture(page, item: item, detail: detail, step: step)
      .environment(\.paneSpot, point.spot)
      .frame(width: Self.picture.width, height: Self.picture.height)
      .clipShape(shape)
      .overlay(shape.hairlineBorder())
      // 描圈和小标签画在裁过的画面外面：小标签骑在画面的边上，不压里面的内容
      .overlayPreferenceValue(PaneSpotKey.self) { PaneSpotRing(anchors: $0, tag: tag) }
      .animation(Style.Motion.glide.animation(reduced: reduceMotion), value: point.spot)
      .modifier(PaneGate(feature: page.feature))
      .allowsHitTesting(false)
  }

  /// 停在过程类的一行上：先停 0.5 s（扫过的行不演），再一步步走、走完从头来（每一轮开头一下子摆好）
  private func loop(_ beats: [Int], live: Bool) async {
    withTransaction(.instant) { playhead = nil }
    guard live else { return }
    do { try await Task.sleep(for: .milliseconds(500)) } catch { return }
    while !Task.isCancelled {
      for (index, beat) in beats.enumerated() {
        if index == 0 {
          withTransaction(.instant) { playhead = (item, 0) }
        } else {
          withAnimation(Style.Motion.settle.curve) { playhead = (item, index) }
        }
        do { try await Task.sleep(for: .milliseconds(beat)) } catch { return }
      }
    }
  }
}

/// 功能关着时画面退成灰的（同设置页里关着的功能）
private struct PaneGate: ViewModifier {
  let feature: Feature?

  func body(content: Content) -> some View {
    if let feature { content.gatedPreview(by: feature) } else { content }
  }
}

/// 描圈和小标签：画在整张画面上面
private struct PaneSpotRing: View {
  let anchors: [Anchor<CGRect>]
  let tag: LocalizedStringResource?
  @State private var tagSize = CGSize.zero

  var body: some View {
    GeometryReader { proxy in
      if let first = anchors.first {
        let rect = anchors.dropFirst().reduce(proxy[first]) { $0.union(proxy[$1]) }
        // 圈不出画面（画面裁过了，圈画在它外面）
        let ring = rect.insetBy(dx: -3, dy: -3).intersection(
          CGRect(origin: .zero, size: proxy.size).insetBy(dx: 1, dy: 1))
        ZStack(alignment: .topLeading) {
          if !ring.isNull {
            RoundedRectangle(cornerRadius: 7, style: .continuous)
              .strokeBorder(Style.brand, lineWidth: 2)
              .frame(width: ring.width, height: ring.height)
              .offset(x: ring.minX, y: ring.minY)
          }
          if let tag, !ring.isNull {
            Text(plain: tag)
              .font(.system(size: 9.5, weight: .semibold))
              .foregroundStyle(Style.onBrand)
              .lineLimit(1)
              .fixedSize()
              .padding(.horizontal, 5)
              .padding(.vertical, 1.5)
              .background(Style.brand, in: RoundedRectangle(cornerRadius: 4, style: .continuous))
              .onGeometryChange(for: CGSize.self) {
                $0.size
              } action: {
                tagSize = $0
              }
              .offset(tagOffset(ring: ring, in: proxy.size))
          }
        }
        .frame(width: proxy.size.width, height: proxy.size.height, alignment: .topLeading)
        .transition(.opacity)
      }
    }
  }

  /// 小标签不压画面里的内容：圈在上半边时骑在画面的上沿（一半落在标题和画面之间的空里、一半压着画面顶上那条菜单栏），
  /// 在下半边时骑在下沿，左边对着圈、不出画面左右；圈自己贴着上沿（菜单栏上的图标、刘海上的提示：骑上去会压着圈）时
  /// 摆在圈的右边或左边（那一截是菜单栏和空着的桌面），两边都放不下才骑在下沿
  private func tagOffset(ring: CGRect, in size: CGSize) -> CGSize {
    let x = min(max(ring.minX, 0), max(0, size.width - tagSize.width))
    if ring.minY < tagSize.height / 2 + 2 {
      let y = max(0, ring.midY - tagSize.height / 2)
      if ring.maxX + 4 + tagSize.width <= size.width {
        return CGSize(width: ring.maxX + 4, height: y)
      }
      if ring.minX - 4 - tagSize.width >= 0 {
        return CGSize(width: ring.minX - 4 - tagSize.width, height: y)
      }
      return CGSize(width: x, height: size.height - tagSize.height / 2)
    }
    let below = ring.midY > size.height / 2
    return CGSize(width: x, height: below ? size.height - tagSize.height / 2 : -tagSize.height / 2)
  }
}

extension View {
  /// 右边的演示窗格（.inspector）和工具栏右边的开关：SettingsRoot 的页面本身挂一次，栈里推进的子页（SubpageForm、功能页）
  /// 自己再挂一次——推进以后外面那一层的工具栏和窗格被换掉（2026-12-18 屏外实测：推进到子页，外面挂的窗格和开关都没了）
  func settingsPane() -> some View { modifier(PaneHost()) }
}

private struct PaneHost: ViewModifier {
  @Environment(SettingsNavigation.self) private var navigation: SettingsNavigation?

  func body(content: Content) -> some View {
    if let navigation {
      let shown = navigation.showsPane
      content
        .toolbar {
          if navigation.coversPane {
            ToolbarItem(placement: .primaryAction) { SettingsPaneToggle() }
          }
        }
        // shown 在 body 里读：在取值闭包里才读的话 body 不跟着变，窗格停在第一次的样子（2026-12-18 实测）；
        // 系统自己收起（拖分隔条）算用户关了
        .inspector(
          isPresented: Binding {
            shown
          } set: {
            if !$0, shown { navigation.pane.wanted = false }
          }
        ) {
          SettingsPaneColumn(page: navigation.page)
            .inspectorColumnWidth(min: 260, ideal: SettingsPane.width, max: 320)
        }
    } else {
      content
    }
  }
}

/// 工具栏右边的开关（照访达「显示预览」）：只在有窗格的页上
struct SettingsPaneToggle: View {
  @Environment(SettingsNavigation.self) private var navigation

  var body: some View {
    let on = navigation.showsPane
    Toggle(isOn: Binding(get: { on }, set: { _ in navigation.togglePane() })) {
      Label("演示", systemImage: "sidebar.trailing")
    }
    .help("显示或隐藏右边的演示")
  }
}
