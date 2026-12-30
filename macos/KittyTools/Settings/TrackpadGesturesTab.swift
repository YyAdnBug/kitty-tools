// 设置 › 触控板手势（插件，issue #59 第 2 批，PLAN §10「触控板手势」）。页头由 SettingsRoot 画（家族色同平滑滚动）。
// 私有框架不在、找不到触控板时最上面一行说一声；下面三组 三指 / 四指 / 五指，各三行 轻点 / 双击 / 长按，再一组「角落」
// （四个角 × 轻点 / 双击，2026-11-28；2026-12-30 起在画出来的触控板上点一个角，下面列它的两行，原来是八行），每行一个弹出菜单：
// 「没有设」、快捷键页那几节动作（只列开着的功能）、启动器命令（启动器开着时，分组同「命令和别名」，只列此刻能做事的，拍板 B4）。
// 绑着的东西现在用不了（功能关了、脚本没了）时菜单最上面多一项写明，绑着的照样留着。2026-11-30 E3 菜单里另有「系统」一节
// （静音、系统截图三种、切换全屏、调度中心）和「发送快捷键」（选了以后菜单左边一个录制框，录什么键都行）；设了东西的行再多一个
// App 图标的小菜单：所有 App / 只在某个 App 里（正在运行的、或从「应用程序」里选），限定了的那一行名字下面写着是哪个。
// 系统自己也用三指时（三指轻点查询、三指拖移，拍板 B6）那几行下面橙字，照样能选；三指轻点那一行另给「打开触控板设置」。
// 「角落」之后一组「边缘滑动」（2026-11-30 E1）：一块触控板的图，四条边各一个选单（EdgeMap，2026-12-30；关 / 亮度 / 音量 / 切换 App / 快进快退）；有一条
// 设了动作却没有辅助功能授权时组里一行橙字 +「去授权」，授权有、钉指针的拦截却建不起来时另一句橙字。每步距离、触感、细调一年改一次，
// 收进页底「高级…」（按这三样分组、每组四条边各一行，那条边关着时变灰），加切换 App 一排几个（不是切换 App 的边变灰）。
// 「高级…」里一排几个每行右边一张缩略图（EdgeSlotsThumbnail，画在 ThumbnailRow.swift）。
// 最后「关于这个插件」。行为在 TrackpadGestures/。
// 每一行的选单带一句读屏提示，说这个手势怎么做（文件末尾的 GestureHint）。

import SwiftUI

struct TrackpadGesturesTab: View {
  /// 最上面那一行说的
  enum Status { case unsupported, noTrackpad }

  /// 截图自检摆好的（不读这台的触控板设置、不看触控板在不在、不查授权）
  struct Fixed {
    var conflicts = TrackpadSystemConflicts()
    var status: Status?
    var trusted = true
    var edgesFailed = false
  }

  /// 启动器的脚本（列脚本命令；nil = 只列内置的命令）
  let library: ScriptLibrary?
  /// 运行着的那一份（钉指针的拦截建没建起来）；nil = 截图自检
  let gestures: TrackpadGestures?
  let fixed: Fixed?
  /// 截图自检直接画「高级…」表单本身
  let drawsAdvanced: Bool
  let openTrackpadSettings: () -> Void

  @AppStorage(Prefs.trackpadGestureBindings) private var text = TrackpadGestureBindings.defaultText
  @AppStorage(Prefs.launcherScripts) private var scriptsOn = true
  /// 设置 › 通用「触控板触感」：关着时「高级…」里各条边的触感也不管用（EdgeSlide）
  @AppStorage(Prefs.haptics) private var haptics = true
  @AppStorage(Prefs.launcherCommandAliases) private var aliasesText = ""
  @AppStorage(Prefs.launcherCommandsOff) private var offText = ""
  @AppStorage private var launcherOn: Bool
  /// 「发送快捷键」的录制框要它（录的时候停掉全局热键）；截图自检里没有，录制框换成只显示
  @Environment(HotKeyCenter.self) private var center: HotKeyCenter?
  /// 四条边各做什么（EdgeEffect 的原始值；这一页要看有没有哪条开着，四个都在这里）
  @AppStorage(FingerGesture.Edge.left.effectKey) private var leftEdge = EdgeEffect.off.rawValue
  @AppStorage(FingerGesture.Edge.right.effectKey) private var rightEdge = EdgeEffect.off.rawValue
  @AppStorage(FingerGesture.Edge.top.effectKey) private var topEdge = EdgeEffect.off.rawValue
  @AppStorage(FingerGesture.Edge.bottom.effectKey) private var bottomEdge = EdgeEffect.off.rawValue
  /// 系统的三指手势：出现时、设置窗重新当 key 时（从系统设置改完回来）重读
  @State private var system = TrackpadSystemConflicts()
  /// 「角落」那一组列的是哪个角（在图上点的；设了东西的角在图上淡淡地亮着）
  @State private var corner: FingerGesture.Corner?
  /// 设置窗重新当 key 时 +1：授权、拦截建没建起来跟着重查
  @State private var checks = 0

  init(
    library: ScriptLibrary? = nil, gestures: TrackpadGestures? = nil, fixed: Fixed? = nil,
    drawsAdvanced: Bool = false, openTrackpadSettings: @escaping () -> Void = {}
  ) {
    self.library = library
    self.gestures = gestures
    self.fixed = fixed
    self.drawsAdvanced = drawsAdvanced
    self.openTrackpadSettings = openTrackpadSettings
    _launcherOn = AppStorage(wrappedValue: Feature.launcher.defaultOn, Feature.launcher.prefsKey)
  }

  static let lookUpHint: LocalizedStringResource = "系统的三指轻点用来查询"
  static let dragHint: LocalizedStringResource = "系统的三指拖移开着"
  /// 开着轻点来点按时角落那一组最上面一行（2026-11-28 真机探针：离边 1–2% 的轻点都被系统点了，手势让开）
  static let tapToClickHint: LocalizedStringResource = "开着「轻点来点按」，点在最边上才认得出"

  var body: some View {
    form
      .advancedSheet(.trackpadGestures, inline: drawsAdvanced) { advanced }
  }

  private var form: some View {
    let bindings = TrackpadGestureBindings(text: text)
    let commands = commands
    return Form {
      if let status = fixed.map(\.status) ?? liveStatus {
        Section {
          LabeledContent {
            Text("用不了").foregroundStyle(.secondary)
          } label: {
            Text("触控板")
            Text(status == .unsupported ? "这台 Mac 上用不了：系统改了触控板的接口" : "没找到触控板，连上以后自动接上")
          }
        }
      }
      section([.fingers(3)], bindings, commands) {
        InfoHeader(
          "三指",
          info:
            "系统也用三指的时候（触控板设置里「查询与数据检测器」选了三指轻点，或者在 辅助功能 › 指针控制 › 触控板选项 里打开了三指拖移），那几行下面会写出来；照样能设，只是系统也会响应。"
        )
        .settingsAnchor(.trackpadThreeFingers)
      }
      section([.fingers(4)], bindings, commands) {
        Text("四指").settingsAnchor(.trackpadFourFingers)
      }
      section([.fingers(5)], bindings, commands) {
        Text("五指").settingsAnchor(.trackpadFiveFingers)
      }
      section([.corner(corner ?? .topLeft)], bindings, commands) {
        InfoHeader(
          "角落",
          info: "用一根手指在触控板最角上轻点。系统当成点按的那一下（开着「轻点来点按」，或者按了下去）不算。"
        )
        .settingsAnchor(.trackpadCorners)
      }
      edgesSection
      Section {
      } footer: {
        AdvancedButton(page: .trackpadGestures)
      }
      PluginAboutSection(plugin: .trackpadGestures)
    }
    .formStyle(.grouped)
    .settingsScrollTarget()
    .onAppear {
      system = .current()
      if scriptsOn { library?.loadIfNeeded() }
    }
    .onSettingsBecameKey {
      system = .current()
      checks += 1
    }
  }

  // MARK: 边缘滑动

  /// 那条边存着的做什么（认不出的——更新版本加的——当关）
  private func effect(_ edge: FingerGesture.Edge) -> EdgeEffect {
    let stored =
      switch edge {
      case .left: leftEdge
      case .right: rightEdge
      case .top: topEdge
      case .bottom: bottomEdge
      }
    return EdgeEffect(rawValue: stored) ?? .off
  }

  private func effectBinding(_ edge: FingerGesture.Edge) -> Binding<EdgeEffect> {
    Binding {
      effect(edge)
    } set: { value in
      switch edge {
      case .left: leftEdge = value.rawValue
      case .right: rightEdge = value.rawValue
      case .top: topEdge = value.rawValue
      case .bottom: bottomEdge = value.rawValue
      }
    }
  }

  /// 「边缘滑动」一组：触控板的图，四条边各一个选单；有一条开着时缺授权、拦截建不起来各说一句
  private var edgesSection: some View {
    let anyOn = FingerGesture.Edge.allCases.contains { effect($0) != .off }
    return Section {
      EdgeMap(surface: .trackpad, effects: EdgeEffect.allCases, selection: effectBinding) {
        GestureHint.edge($0).text
      }
      // 都关着时不去查授权
      if anyOn {
        let _ = checks
        let trusted = fixed?.trusted ?? Permissions.isAccessibilityTrusted
        if !trusted {
          LabeledContent {
            Button {
              Permissions.grant(.accessibility)
            } label: {
              Text(plain: Permissions.Kind.accessibility.grantTitle)
            }
          } label: {
            Text(plain: Permissions.lacking("没有「辅助功能」授权，滑边缘没反应")).foregroundStyle(.orange)
          }
        } else if fixed?.edgesFailed ?? gestures?.edgesFailed ?? false {
          Text("授权显示给了，却留不住指针：在系统设置里把 Kitty Tools 的「辅助功能」关掉再打开")
            .foregroundStyle(.orange)
        }
      }
    } header: {
      InfoHeader(
        "边缘滑动",
        info:
          "一根手指从触控板的某条边上落下、顺着这条边滑：往上、往右是加，往下、往左是减。滑着时指针停在原处；离开这条边、落下第二根手指就停。切换 App 抬起手指才换过去，离开这条边就不换；快进快退只在浏览器、视频播放器里按左右方向键。打开了 设置 › 刘海岛 › 音量与亮度 时亮度、音量显示在刘海上（细调的那一格照旧是系统的提示）。"
      )
      .settingsAnchor(.trackpadEdges)
    } footer: {
      SectionFootnote("要「辅助功能」授权。")
    }
    .gated(by: .trackpadGestures)
  }

  /// 「高级…」表单：每步距离、触感、细调各一组，每组四条边各一行（关着的边变灰）
  @ViewBuilder private var advanced: some View {
    Section {
      ForEach(FingerGesture.Edge.allCases, id: \.self) { edge in
        EdgeStepRow(edge: edge, effect: effect(edge))
      }
    } header: {
      InfoHeader("每步距离", info: "手指顺着边滑多远算一步，按这条边的长度算。越小越灵敏。")
        .settingsAnchor(.trackpadEdgeStep)
    }
    Section {
      if !haptics {
        VStack(alignment: .leading, spacing: 4) {
          let note = String(localized: "都不震：设置 › 通用 › 触控板触感 关着")
          Text(verbatim: note).foregroundStyle(Color(nsColor: .systemOrange))
          PathButtons(text: note)
        }
        .font(.subheadline)
      }
      ForEach(FingerGesture.Edge.allCases, id: \.self) { edge in
        EdgeHapticsRow(edge: edge, effect: effect(edge))
      }
      .disabled(!haptics)
    } header: {
      InfoHeader(
        "触感",
        info: "滑过一步时触控板震一下。轻柔：每一步轻轻一下；层次：每四步重一下；强劲：每一步都重重一下，触控板不支持时换成系统的触感。"
      )
      .settingsAnchor(.trackpadEdgeHaptics)
    }
    Section {
      ForEach(FingerGesture.Edge.allCases, id: \.self) { edge in
        EdgeFineRow(edge: edge, effect: effect(edge))
      }
    } header: {
      InfoHeader("细调", info: "亮度、音量每一步只走系统的四分之一格，同按住 ⇧⌥ 再按亮度键、音量键。")
        .settingsAnchor(.trackpadEdgeFine)
    }
    Section {
      ForEach(FingerGesture.Edge.allCases, id: \.self) { edge in
        EdgeSlotsRow(edge: edge, effect: effect(edge))
      }
    } header: {
      InfoHeader("切换 App 一排几个", info: "切换 App 的面板一排最多摆几个图标；屏幕摆不下时少摆几个。")
        .settingsAnchor(.trackpadEdgeSlots)
    }
  }

  private var conflicts: TrackpadSystemConflicts { fixed?.conflicts ?? system }

  /// 私有框架不在、枚举过却一个触控板都没有（还没订过的是 unknown，不说）
  private var liveStatus: Status? {
    guard Touchpad.libraryAvailable else { return .unsupported }
    return Touchpad.shared.availability == .unavailable ? .noTrackpad : nil
  }

  /// 能选的启动器命令：启动器开着时，此刻能做事的那些（同命令的快捷键注册的）
  private var commands: [LauncherCommandsSection.Row] {
    Self.runnableCommands(
      launcherOn: launcherOn, scripts: scriptsOn ? library?.scripts ?? [] : [],
      aliasesText: aliasesText, offText: offText)
  }

  /// 弹出菜单里列的启动器命令：启动器开着时，此刻能做事的（快捷键页「鼠标按键」那一节也用）
  static func runnableCommands(
    launcherOn: Bool, scripts: [ScriptCommand], aliasesText: String, offText: String
  ) -> [LauncherCommandsSection.Row] {
    guard launcherOn else { return [] }
    let settings = LauncherCommands.Settings(aliasesText: aliasesText, offText: offText)
    let features = Feature.enabled
    return LauncherCommandsSection.rows(scripts: scripts).filter {
      LauncherModel.canRun($0.id, settings: settings, scripts: scripts, features: features)
    }
  }

  /// 这个角设了东西没有
  static func isSet(_ corner: FingerGesture.Corner, in bindings: TrackpadGestureBindings) -> Bool {
    TrackpadGesture.Source.corner(corner).kinds.contains {
      bindings[TrackpadGesture(.corner(corner), $0)] != nil
    }
  }

  /// 一组：这几个来源能做的每一种一行
  private func section(
    _ sources: [TrackpadGesture.Source], _ bindings: TrackpadGestureBindings,
    _ commands: [LauncherCommandsSection.Row], @ViewBuilder header: () -> some View
  ) -> some View {
    Section {
      if conflicts.tapToClick, sources.contains(where: \.isCorner) {
        VStack(alignment: .leading, spacing: 2) {
          Text(plain: Self.tapToClickHint)
            .foregroundStyle(Color(nsColor: .systemOrange))
            .fixedSize(horizontal: false, vertical: true)
          Button("打开触控板设置", action: openTrackpadSettings)
            .buttonStyle(.plain)
            .foregroundStyle(Style.brandInk)
            .pointerStyle(.link)
        }
        .font(.subheadline)
      }
      if sources.contains(where: \.isCorner) {
        CornerMap(
          surface: .trackpad, size: EdgeMap.size, title: "角落", selected: corner ?? .topLeft,
          lit: Set(FingerGesture.Corner.allCases.filter { Self.isSet($0, in: bindings) })
        ) { corner = $0 }
        // 打开这一页时先停在设了东西的那个角
        .onAppear {
          if corner == nil {
            corner = FingerGesture.Corner.allCases.first { Self.isSet($0, in: bindings) }
          }
        }
        .frame(maxWidth: .infinity)
        .padding(.vertical, 4)
      }
      ForEach(
        sources.flatMap { source in source.kinds.map { TrackpadGesture(source, $0) } }, id: \.self
      ) {
        row($0, bindings, commands)
      }
    } header: {
      header()
    }
    .gated(by: .trackpadGestures)
  }

  /// 一行：名字（系统也用这一种时下面橙字）+ 弹出菜单
  private func row(
    _ gesture: TrackpadGesture, _ bindings: TrackpadGestureBindings,
    _ commands: [LauncherCommandsSection.Row]
  ) -> some View {
    let lookUp = gesture.fingers == 3 && gesture.kind == .tap && conflicts.lookUp
    let drag = gesture.fingers == 3 && conflicts.drag
    let target = bindings[gesture]
    let app = bindings.apps[gesture]
    return HStack(spacing: 10) {
      VStack(alignment: .leading, spacing: 2) {
        Text(plain: gesture.title)
        if let app {
          Text("只在「\(AppIcons.name(for: app) ?? app)」里")
            .font(.subheadline)
            .foregroundStyle(.secondary)
            .lineLimit(1)
            .truncationMode(.middle)
        }
        Group {
          if lookUp { Text(plain: Self.lookUpHint) }
          if drag { Text(plain: Self.dragHint) }
        }
        .font(.subheadline)
        .foregroundStyle(Color(nsColor: .systemOrange))
        .fixedSize(horizontal: false, vertical: true)
        if lookUp {
          Button("打开触控板设置", action: openTrackpadSettings)
            .buttonStyle(.plain)
            .foregroundStyle(Style.brandInk)
            .pointerStyle(.link)
            .font(.subheadline)
        }
      }
      Spacer(minLength: 8)
      if case .keys(let key) = target {
        if let center {
          HotKeyRecorder(
            target: .gesture(gesture, key), center: center, message: .constant(nil), width: 120)
        } else if let key {
          KeyCombo(key.display)
        } else {
          Text("按下快捷键").foregroundStyle(.tertiary)
        }
      }
      if target != nil { appMenu(gesture, app: app) }
      Picker(selection: binding(gesture, bindings)) {
        TargetMenuItems(current: target, commands: commands)
      } label: {
        Text(plain: gesture.title)
      }
      .labelsHidden()
      .fixedSize()
      .accessibilityHint(Text(GestureHint.gesture(gesture).text))
    }
  }

  /// 在哪个 App 里做（他的 AppScope）：图标是限定的那个 App，没限定是一个空的 App 轮廓
  private func appMenu(_ gesture: TrackpadGesture, app: String?) -> some View {
    Menu {
      Picker(selection: appBinding(gesture, app: app)) {
        Text("所有 App").tag(String?.none)
        if let app { Text(AppIcons.name(for: app) ?? app).tag(Optional(app)) }
      } label: {
      }
      .pickerStyle(.inline)
      let running = AppListRow.runningApps.filter { $0.bundleID != app }
      if !running.isEmpty {
        Section("正在运行") {
          ForEach(running, id: \.bundleID) { item in
            Button(item.name) { setApp(item.bundleID, for: gesture) }
          }
        }
      }
      Divider()
      Button("选择 App…") {
        if let id = AppListRow.chooseApps(prompt: "选择", message: "只在这个 App 在前台时做").first {
          setApp(id, for: gesture)
        }
      }
    } label: {
      if let app, let icon = AppIcons.icon(for: app) {
        Image(nsImage: icon).resizable().frame(width: 16, height: 16)
      } else {
        Image(systemName: "app.dashed").foregroundStyle(.secondary)
      }
    }
    .menuStyle(.borderlessButton)
    .menuIndicator(.hidden)
    .fixedSize()
    .help(app == nil ? "所有 App 里都做" : "只在「\(AppIcons.name(for: app ?? "") ?? app ?? "")」里做")
    .accessibilityLabel("在哪个 App 里做")
  }

  private func appBinding(_ gesture: TrackpadGesture, app: String?) -> Binding<String?> {
    Binding {
      app
    } set: {
      setApp($0, for: gesture)
    }
  }

  /// 从偏好现读再改（同 binding）
  private func setApp(_ app: String?, for gesture: TrackpadGesture) {
    var fresh = TrackpadGestureBindings(text: text)
    fresh.setApp(app, for: gesture)
    text = fresh.text
  }

  static func offers(
    _ target: TrackpadGestureTarget, sections: [HotKeyAction.Section],
    commands: [LauncherCommandsSection.Row]
  ) -> Bool {
    switch target {
    case .action(let action): sections.contains { $0.actions.contains(action) }
    case .command(let id): commands.contains { $0.id == id }
    case .keys, .system: true
    }
  }

  static func name(of target: TrackpadGestureTarget) -> String {
    switch target {
    case .action(let action): action.rowTitle
    case .command(let id): LauncherModel.commandTitle(id)
    case .keys: String(localized: "发送快捷键")
    case .system(let action): String(localized: action.title)
    }
  }

  /// 选了一项：从偏好现读再改（同 HotKeyBlock.change：页面上那份可能还没跟上同步刚落下的）
  private func binding(_ gesture: TrackpadGesture, _ bindings: TrackpadGestureBindings)
    -> Binding<TrackpadGestureTarget?>
  {
    // 「发送快捷键」在菜单里只有一项（keys(nil)）：录好的组合在菜单左边的录制框里，再选一次这一项不清掉它
    Binding {
      if case .keys = bindings[gesture] { return .keys(nil) }
      return bindings[gesture]
    } set: { target in
      var fresh = TrackpadGestureBindings(text: text)
      if target == .keys(nil), case .keys = fresh[gesture] { return }
      fresh[gesture] = target
      text = fresh.text
    }
  }
}

/// 「做什么」弹出菜单里的项：没有设、（绑着的现在用不了时）它自己、快捷键页那几节、「系统」、启动器命令（触控板手势和
/// 快捷键页的鼠标按键共用）。放在 Picker 里，项的 tag 是 TrackpadGestureTarget?
struct TargetMenuItems: View {
  let current: TrackpadGestureTarget?
  let commands: [LauncherCommandsSection.Row]
  /// 第一项的名字
  var none: LocalizedStringResource = "没有设"

  var body: some View {
    let sections = HotKeyAction.sections
    Text(plain: none).tag(TrackpadGestureTarget?.none)
    if let current, !TrackpadGesturesTab.offers(current, sections: sections, commands: commands) {
      Text("\(TrackpadGesturesTab.name(of: current))（现在用不了）").tag(Optional(current))
    }
    ForEach(sections, id: \.key) { section in
      Section(section.title) {
        ForEach(section.actions, id: \.self) { action in
          Text(action.rowTitle).tag(Optional(TrackpadGestureTarget.action(action)))
        }
      }
    }
    Section("系统") {
      Text("发送快捷键").tag(Optional(TrackpadGestureTarget.keys(nil)))
      ForEach(TrackpadSystemAction.allCases, id: \.self) { action in
        Text(plain: action.title).tag(Optional(TrackpadGestureTarget.system(action)))
      }
    }
    ForEach(LauncherCommandsSection.Row.Group.allCases, id: \.self) { group in
      let rows = commands.filter { $0.group == group }
      if !rows.isEmpty {
        Section {
          ForEach(rows) { row in
            Text(row.title).tag(Optional(TrackpadGestureTarget.command(row.id)))
          }
        } header: {
          Text(plain: group.title)
        }
      }
    }
  }
}

/// 「高级…」里一条边的每步距离：滑块 + 百分比（0 = 没调过，显示动作的默认）
private struct EdgeStepRow: View {
  let edge: FingerGesture.Edge
  let effect: EdgeEffect
  @AppStorage private var step: Double

  init(edge: FingerGesture.Edge, effect: EdgeEffect) {
    self.edge = edge
    self.effect = effect
    _step = AppStorage(wrappedValue: 0, edge.stepKey)
  }

  var body: some View {
    let shown = EdgeSlide.step(stored: step, effect: effect)
    LabeledContent {
      HStack(spacing: 8) {
        // 吸到 0.5% 一格（不用 Slider 的 step：会画一排刻度点）
        Slider(
          value: Binding {
            shown
          } set: {
            step = ($0 * 200).rounded() / 200
          },
          in: EdgeSlide.stepRange
        ) {
          Text(plain: edge.title)
        }
        .labelsHidden()
        .frame(width: 160)
        Text(shown.formatted(.percent.precision(.fractionLength(1))))
          .monospacedDigit()
          .foregroundStyle(.secondary)
          .frame(width: 44, alignment: .trailing)
      }
    } label: {
      Text(plain: edge.title)
    }
    .disabled(effect == .off)
  }
}

/// 「高级…」里一条边的触感
private struct EdgeHapticsRow: View {
  let edge: FingerGesture.Edge
  let effect: EdgeEffect
  @AppStorage private var haptics: String

  init(edge: FingerGesture.Edge, effect: EdgeEffect) {
    self.edge = edge
    self.effect = effect
    _haptics = AppStorage(wrappedValue: EdgeHaptics.layered.rawValue, edge.hapticsKey)
  }

  var body: some View {
    Picker(
      selection: Binding {
        EdgeHaptics(rawValue: haptics) ?? .layered
      } set: {
        haptics = $0.rawValue
      }
    ) {
      ForEach(EdgeHaptics.allCases, id: \.self) { Text(plain: $0.title).tag($0) }
    } label: {
      Text(plain: edge.title)
    }
    .disabled(effect == .off)
  }
}

/// 「高级…」里一条边的切换 App 一排几个（不是切换 App 时变灰）
private struct EdgeSlotsRow: View {
  let edge: FingerGesture.Edge
  let effect: EdgeEffect
  @AppStorage private var slots: Int

  init(edge: FingerGesture.Edge, effect: EdgeEffect) {
    self.edge = edge
    self.effect = effect
    _slots = AppStorage(wrappedValue: EdgeSlide.defaultSlots, edge.slotsKey)
  }

  var body: some View {
    let value = Binding {
      EdgeSlide.slots(stored: slots)
    } set: {
      slots = $0
    }
    LabeledContent {
      HStack(spacing: 8) {
        // 切换 App 那一排摆几个（「设置的演示」第 9 批）
        EdgeSlotsThumbnail(slots: value.wrappedValue)
          .opacity(effect == .switchApps ? 1 : Style.disabledOpacity)
        Text("\(value.wrappedValue) 个")
          .monospacedDigit()
          .foregroundStyle(.secondary)
        Stepper(value: value, in: EdgeSlide.slotRange) {
          Text(plain: edge.title)
        }
        .labelsHidden()
      }
    } label: {
      // 缩略图比一行字高：名字垫到一样高、竖着居中，不顶在上面
      Text(plain: edge.title).frame(minHeight: ThumbnailMetrics.size.height)
    }
    .disabled(effect != .switchApps)
  }
}

/// 「高级…」里一条边的细调（动作没有细调档时变灰）
private struct EdgeFineRow: View {
  let edge: FingerGesture.Edge
  let effect: EdgeEffect
  @AppStorage private var fine: Bool

  init(edge: FingerGesture.Edge, effect: EdgeEffect) {
    self.edge = edge
    self.effect = effect
    _fine = AppStorage(wrappedValue: false, edge.fineKey)
  }

  var body: some View {
    Toggle(isOn: $fine) {
      Text(plain: edge.title)
    }
    .toggleStyle(.accentSwitch)
    .disabled(!effect.hasFineAdjust)
  }
}

/// 读屏的提示：这一行的手势怎么做（2026-12-21 右侧演示窗格删掉后从那边挪过来）
private enum GestureHint {
  case gesture(TrackpadGesture)
  case edge(FingerGesture.Edge)

  var text: String {
    switch self {
    case .gesture(let gesture):
      switch gesture.source {
      case .fingers(let count):
        let fingers =
          switch count {
          case 3: String(localized: "三根手指")
          case 4: String(localized: "四根手指")
          default: String(localized: "五根手指")
          }
        return switch gesture.kind {
        case .tap: String(localized: "\(fingers)同时在触控板上轻点一下")
        case .doubleTap: String(localized: "\(fingers)同时在触控板上快速轻点两下")
        case .hold: String(localized: "\(fingers)同时按在触控板上不动，约半秒")
        }
      case .corner(let corner):
        let place =
          switch corner {
          case .topLeft:
            String(localized: "gestureHint.topLeft", defaultValue: "左上角", comment: "读屏提示里：触控板的左上角")
          case .topRight:
            String(localized: "gestureHint.topRight", defaultValue: "右上角", comment: "读屏提示里：触控板的右上角")
          case .bottomLeft:
            String(
              localized: "gestureHint.bottomLeft", defaultValue: "左下角", comment: "读屏提示里：触控板的左下角")
          case .bottomRight:
            String(
              localized: "gestureHint.bottomRight", defaultValue: "右下角", comment: "读屏提示里：触控板的右下角")
          }
        return gesture.kind == .doubleTap
          ? String(localized: "一根手指在触控板\(place)的最边上快速轻点两下")
          : String(localized: "一根手指在触控板\(place)的最边上轻点一下")
      }
    case .edge(.left): return String(localized: "一根手指落在触控板的左边上，顺着这条边上下滑")
    case .edge(.right): return String(localized: "一根手指落在触控板的右边上，顺着这条边上下滑")
    case .edge(.top): return String(localized: "一根手指落在触控板的上边上，顺着这条边左右滑")
    case .edge(.bottom): return String(localized: "一根手指落在触控板的下边上，顺着这条边左右滑")
    }
  }
}
