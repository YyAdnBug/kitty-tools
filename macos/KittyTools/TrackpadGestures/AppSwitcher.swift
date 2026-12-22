// 边缘滑动的「切换 App」（触控板手势插件，issue #59 E2，2026-11-30，PLAN §10「触控板手势」「边缘滑动」）：顺着设了「切换 App」的
// 那条边滑，按最近用过的先后在正在跑的普通 App 里挪选中（走过头从另一头接上），抬起来换到选中的那个；滑出边、落下第二根手指不换。
// 改写自 Trackpad Edges（https://github.com/Jiao77/trackpad-edges，Copyright (c) 2026 Jiao77，MIT 许可，许可全文随包在
// Resources/trackpad-gestures-LICENSE.txt）的 AppSwitcher.swift（noteActivation、move、finish、show、AppPickerView），按本仓库的写法重写。
// - 先后（RecentApps）：前台换到哪个 App 就把它挪到最前（NSWorkspace 的激活通知，TrackpadGestures 只在有边设了切换 App、快进快退时听）；
//   开一轮时前台那个先记一次，没记过的按名字排在后面。只列普通 App（activationPolicy .regular，程序坞里有图标的那些）。
// - 一轮（AppSwitch，纯的）：第一步时开，至少两个 App 才开；从前台那个起、每一步挪一格（往右、往上是下一个）；只认开它的那个触控板。
//   抬起来（commit）换过去：隐藏着的先取消隐藏，走 LaunchServices 打开（同启动器；公开的 activate() 从后台调常被驳回）；
//   选中的还是原来那个时什么都不做。
// - 面板：一块 OverlayPanel（TransientPanel 拿着：用时建、收起两秒后放掉，同 App 快捷键），Panel 皮肤；出来时不拿键盘
//   （present(makingKey: false)，前台 App 不变）、不接鼠标（指针钉着，按下去穿过面板），居中在指针所在的屏。一排 App 图标
//   （最多「高级…」里这条边设的个数（他的切换栏宽度，默认 9），屏幕摆不下时按屏宽少摆；多了只摆选中的那一段，选中的尽量在中间）
//   + 选中那个的名字；选中是一块中性高亮，挪的时候滑过去（Whisker snap，减弱动态效果时直接换）。换过去时直接收起（hide），
//   不换时淡出（dismiss）。
// ponytail: 先后从这次听激活通知起才记（之前用过的按名字排在后面）；开机后头几次嫌不准，再按窗口的前后（CGWindowList）补

import AppKit
import SwiftUI

/// 最近用过的 App（他的 noteActivation）：前台换到谁就把它挪到最前。纯的，单测喂
struct RecentApps: Equatable {
  private(set) var pids: [pid_t] = []

  mutating func activated(_ pid: pid_t) {
    pids.removeAll { $0 == pid }
    pids.insert(pid, at: 0)
  }

  /// 排好（他的 move 里那段）：最近用过的在前，没记过的按名字；顺手忘掉已经不在跑的
  mutating func ordered(_ apps: [AppSwitch.App]) -> [AppSwitch.App] {
    let running = Set(apps.map(\.pid))
    pids.removeAll { !running.contains($0) }
    let ranks = Dictionary(uniqueKeysWithValues: pids.enumerated().map { ($1, $0) })
    return apps.sorted {
      let (a, b) = (ranks[$0.pid] ?? .max, ranks[$1.pid] ?? .max)
      if a != b { return a < b }
      return $0.name.localizedStandardCompare($1.name) == .orderedAscending
    }
  }
}

/// 一轮切换（他的 AppSwitcher 的状态）：排好的 App、开它的触控板、选中第几个。纯的，单测喂
struct AppSwitch: Equatable {
  struct App: Equatable {
    let pid: pid_t
    let name: String
  }

  let apps: [App]
  let device: UInt
  /// 开这一轮时的前台
  let front: pid_t?
  private(set) var selected: Int

  /// 不到两个 App 不开（他的 apps.count > 1）；从前台那个起，前台不在里面（本 App、桌面）从第一个起
  init?(apps: [App], front: pid_t?, device: UInt) {
    guard apps.count > 1 else { return nil }
    self.apps = apps
    self.front = front
    self.device = device
    selected = apps.firstIndex { $0.pid == front } ?? 0
  }

  var current: App { apps[selected] }

  /// 挪 steps 格（往右、往上是正），走过头从另一头接上
  mutating func move(_ steps: Int) {
    selected = ((selected + steps) % apps.count + apps.count) % apps.count
  }

  /// 一排摆得下 slots 个时摆哪一段（他的 show）：选中的尽量在中间，两头不留空
  func window(slots: Int) -> Range<Int> {
    let count = min(max(slots, 1), apps.count)
    let start = max(0, min(selected - count / 2, apps.count - count))
    return start..<start + count
  }

  /// 停下时换到谁：抬起来（commit）、选中的不是原来的前台才换；nil = 不换
  func target(commit: Bool) -> pid_t? {
    commit && current.pid != front ? current.pid : nil
  }
}

/// 切换 App（TrackpadGestures 拿着，主线程）
final class AppSwitcher {
  private var recent = RecentApps()
  private var current: AppSwitch?
  /// 这一轮的 App（画图标、换过去用）
  private var running: [pid_t: NSRunningApplication] = [:]
  private let model = AppSwitcherModel()
  private lazy var panel = TransientPanel { [unowned self] in
    let panel = OverlayPanel(
      size: model.size, autoHide: .clickOutside, isPinned: { false },
      content: AppSwitcherView(model: model))
    // 指针钉着：按下去穿过面板，落到原来那个 App
    panel.ignoresMouseEvents = true
    // 被别处收起（点了外面）：这一轮作废，接着滑会重新开一轮
    panel.onHide = { [unowned self] in end() }
    return panel
  }

  /// 前台换成了它（激活通知）
  func activated(_ app: NSRunningApplication) {
    guard app.activationPolicy == .regular else { return }
    recent.activated(app.processIdentifier)
  }

  /// 走了几步：第一步时开一轮、弹出面板（一排最多 slots 个）。没开成（不到两个 App）、是别的触控板在切时 false（不打触感）
  func move(device: UInt, steps: Int, slots: Int) -> Bool {
    if current == nil {
      let front = NSWorkspace.shared.frontmostApplication
      if let front { activated(front) }
      let apps = NSWorkspace.shared.runningApplications.filter {
        $0.activationPolicy == .regular && !$0.isTerminated
      }
      let ordered = recent.ordered(
        apps.map { AppSwitch.App(pid: $0.processIdentifier, name: $0.localizedName ?? "") })
      guard let opened = AppSwitch(apps: ordered, front: front?.processIdentifier, device: device)
      else { return false }
      current = opened
      running = Dictionary(apps.map { ($0.processIdentifier, $0) }) { first, _ in first }
    }
    guard var state = current, state.device == device else { return false }
    state.move(steps)
    current = state
    show(state, slots: slots)
    return true
  }

  /// 这个触控板上的那一段停了：commit（抬起来）就换过去，不然收起不换
  func finish(device: UInt, commit: Bool) {
    guard let state = current, state.device == device else { return }
    let app = state.target(commit: commit).flatMap { running[$0] }
    if app == nil { panel.panel?.dismiss(byKeyboard: false) } else { panel.panel?.hide() }
    end()
    guard let app, !app.isTerminated else { return }
    if app.isHidden { app.unhide() }
    Self.bringForward(app)
  }

  /// 换到这个 App：照启动器、启动台走 LaunchServices 打开它（同点程序坞里它的图标）。本 App 从不在前台，macOS 14 起公开的
  /// activate() 是协作式的，前台 App 不让出就被驳回：面板收了、App 没换过来（2026-12-01 用户真机报的，0.10.5）。
  /// ponytail: 同点程序坞，一扇窗口都没有的 App 会照它自己的习惯新开一扇（访达、Safari），⌘Tab 不会；嫌这个再换成
  /// 窗口服务器那条（DockPreview/WindowServer.bringToFront，要那个 App 最前面的窗口编号，私有接口要用户点头）
  static func bringForward(_ app: NSRunningApplication) {
    guard let url = app.bundleURL else {
      app.activate()
      return
    }
    let configuration = NSWorkspace.OpenConfiguration()
    configuration.activates = true
    NSWorkspace.shared.openApplication(at: url, configuration: configuration)
  }

  /// 不换、直接收起（换了识别器、插件移除）
  func cancel() {
    guard current != nil else { return }
    panel.panel?.hide()
    end()
  }

  private func end() {
    current = nil
    running = [:]
  }

  private func show(_ state: AppSwitch, slots: Int) {
    // 他的 fittingSlots：指针所在的屏摆不下这么多时少摆几个
    let screen = NSScreen.containing(NSEvent.mouseLocation) ?? NSScreen.main
    let fitting = screen.map { AppSwitcherModel.fitting(width: $0.visibleFrame.width) } ?? slots
    model.show(state, slots: min(slots, fitting)) { [running] in running[$0]?.icon }
    let panel = self.panel.open()
    guard !panel.isVisible else { return }
    // 这一轮几个 App 定了，面板大小也就定了：出来之前摆好，居中在指针所在的屏
    panel.setContentSize(model.size)
    panel.present(makingKey: false)
  }
}

/// 面板上画的：看得见的那一段 App、选中的是谁
@Observable final class AppSwitcherModel {
  struct Item: Identifiable {
    let id: pid_t
    let name: String
    let icon: NSImage?
  }

  static let icon: CGFloat = 48
  /// 图标四周到选中高亮边的距离
  static let cellInset: CGFloat = 8
  static let spacing: CGFloat = 4
  /// 面板四周
  static let inset: CGFloat = 12
  /// 图标那一排到名字
  static let gap: CGFloat = 8
  static let nameHeight: CGFloat = 16
  /// 只有两三个 App 时名字也放得下
  static let minWidth: CGFloat = 220

  var items: [Item] = []
  var selected: pid_t?
  var name = ""

  /// 摆 count 个时面板多大
  static func size(count: Int) -> NSSize {
    let cell = icon + 2 * cellInset
    let row = CGFloat(count) * cell + CGFloat(max(count - 1, 0)) * spacing
    return NSSize(
      width: max(row + 2 * inset, minWidth), height: 2 * inset + cell + gap + nameHeight)
  }

  var size: NSSize { Self.size(count: max(items.count, 1)) }

  /// 这么宽的屏（可见区）一排摆得下几个：两边各留 16（他的 fittingSlots），至少一个
  static func fitting(width: CGFloat) -> Int {
    let cell = icon + 2 * cellInset
    return max(1, Int((width - 32 - 2 * inset + spacing) / (cell + spacing)))
  }

  func show(_ state: AppSwitch, slots: Int, icon: (pid_t) -> NSImage?) {
    items = state.apps[state.window(slots: slots)].map {
      Item(id: $0.pid, name: $0.name, icon: icon($0.pid))
    }
    selected = state.current.pid
    name = state.current.name
  }
}

/// 切换 App 的面板内容：一排图标（选中那格垫中性高亮、滑过去）+ 选中的名字
struct AppSwitcherView: View {
  let model: AppSwitcherModel
  @Namespace private var selection
  @Environment(\.accessibilityReduceMotion) private var reduceMotion

  var body: some View {
    let shape = RoundedRectangle(cornerRadius: Style.Radius.card, style: .continuous)
    VStack(spacing: AppSwitcherModel.gap) {
      HStack(spacing: AppSwitcherModel.spacing) {
        ForEach(model.items) { item in
          let selected = item.id == model.selected
          icon(item)
            .frame(width: AppSwitcherModel.icon, height: AppSwitcherModel.icon)
            .padding(AppSwitcherModel.cellInset)
            .background {
              if selected {
                shape.fill(Style.selectedFill)
                  .overlay(shape.contrastSelectionBorder())
                  .matchedGeometryEffect(id: "selection", in: selection)
              }
            }
            .accessibilityElement()
            .accessibilityLabel(Text(verbatim: item.name))
            .accessibilityAddTraits(selected ? .isSelected : [])
        }
      }
      Text(verbatim: model.name)
        .font(.system(size: Style.FontSize.body, weight: .medium))
        .lineLimit(1)
        .truncationMode(.tail)
        .frame(height: AppSwitcherModel.nameHeight)
        .padding(.horizontal, AppSwitcherModel.inset)
        .accessibilityHidden(true)
    }
    .padding(AppSwitcherModel.inset)
    .frame(maxWidth: .infinity, maxHeight: .infinity)
    .animation(Style.Motion.snap.animation(reduced: reduceMotion), value: model.selected)
    .accessibilityElement(children: .contain)
    .accessibilityLabel("切换 App")
  }

  @ViewBuilder private func icon(_ item: AppSwitcherModel.Item) -> some View {
    if let icon = item.icon {
      Image(nsImage: icon).resizable().aspectRatio(contentMode: .fit)
    } else {
      Image(systemName: "app.dashed")
        .font(.system(size: 36, weight: .medium))
        .symbolRenderingMode(.hierarchical)
        .foregroundStyle(.secondary)
    }
  }
}
