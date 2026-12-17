// 设置里的悬停预览（2026-11-18 设置改版 S10，规格 SPEC §6）：停在几行有演示的设置上，舞台上用缩小的真界面演它的效果
// （照系统设置 › 鼠标 / 触控板停在一行上的动画，但不用视频）。舞台 = 一块 120 高的小桌面（外观缩略图那张壁纸 + 顶上 7 pt 的
// 菜单栏），放在那一组的第一行之上、跟着表单一起滚；没停在任何一行上时画这一页的静止帧（当前设置下演完的样子）。
// 刘海岛页和它的正在播放 / 日程与月历 / 音量与亮度三个子页例外（2026-11-20，0.10.1 用户反馈）：演示的行散在整页，跟着
// 表单滚的舞台在停到「活动」那几行时早就滚出去了，所以钉在页头下面（pinned()），表单在它下面滚；设置窗最矮时下面还露四五行。
// 首批三个场景：截完图放哪（截图页）、呼出面板时挤压弹开（通用 › 高级）、刘海岛的点刘海 / 自动展开 / 正在播放 / 日程 / 音量。
// 规矩：只在有行被停着时演（.task 跟着停着的那一行，离开就取消、回到静止帧，不另起定时器）；减弱动态效果时只给静止的一帧；
// 改一项时舞台从原来的样子过渡到新的样子（各场景自己的曲线，没写的走 settle；减弱动态效果时整块淡入淡出），演着时改的先看完
// 过渡再从头演（2026-12-09 手测反馈「切换截完图放哪顶部没有动画」）；
// 读屏整块藏起来（装饰，行的副标题已经说了效果）；舞台里的一切是摆出来的——刘海岛用「摆出来的岛」Island(showing:…)：
// 不建窗口、不给触感、不读本机状态，不放声音、不写偏好、不接点击。

import SwiftUI

/// 有演示的几行
enum PreviewScene: Hashable {
  /// 截完图放哪（截图页）
  case placement
  /// 呼出面板时挤压弹开（通用 › 高级）
  case squeeze
  /// 刘海岛页：点刘海打开、停在刘海上自动展开、正在播放、日程与月历、音量与亮度
  case notchClick, hoverExpand, nowPlaying, calendar, levels
  /// 功能页钉在页头下面的实时预览（2026-12-09 设置焕新 A2，画法在 PagePreviews.swift）：剪贴板 / 启动器的面板、翻译浮窗
  /// 出现在哪，便签那叠，录制
  case clipboardPanel, launcherPanel, translatePopup, notesDeck, recording
  /// 剪贴板页、启动器页（含脚本命令子页）停在别的行上时换的画面（2026-12-17「设置的演示」第 2 批，画法在
  /// ClipboardDemos.swift / LauncherDemos.swift）：时间轴、容量条、名单、单击粘贴、兜底搜索这些
  case clipboard(ClipboardPreview)
  case launcher(LauncherPreview)
  /// 翻译页（含查词与朗读、翻译历史、翻译服务三个子页）停在别的行上时换的画面（第 3 批，TranslateDemos.swift）
  case translate(TranslatePreview)
  /// 截图页（含框选与截取、截图历史两个子页）、录制页停在别的行上时换的画面（第 4 批，ScreenshotDemos.swift / RecordDemos.swift）
  case screenshot(ScreenshotPreview)
  case record(RecordPreview)
  /// 刘海岛页（含六个子页）停在别的行上时换的画面（第 5 批，IslandDemos.swift）：岛照旧是摆出来的，换成那一行的样子
  case island(IslandPreview)
  /// 便签 ›「屏幕边缘」停在别的行上时换的画面（最后一批，NotesDemos.swift）：显示器、一直展开、悬停、全屏、便签大小这些
  case notes(NotesPreview)
}

/// 这一页停着的是哪一行：进来马上换，出去 0.3 s 后才回到静止帧（行和行之间滑过不闪）
@Observable final class PreviewFocus {
  private(set) var scene: PreviewScene?
  @ObservationIgnored private var leaving: Task<Void, Never>?

  func reset() {
    leaving?.cancel()
    scene = nil
  }

  func enter(_ scene: PreviewScene) {
    leaving?.cancel()
    if self.scene != scene { self.scene = scene }
  }

  func leave(_ scene: PreviewScene) {
    leaving?.cancel()
    leaving = Task { [weak self] in
      try? await Task.sleep(for: .milliseconds(300))
      guard !Task.isCancelled, let self, self.scene == scene else { return }
      self.scene = nil
    }
  }
}

extension View {
  /// 这一行有演示：指针停上去时舞台演它（同一页的 PreviewStage 读同一个 PreviewFocus）。
  /// ponytail: 只认指针；键盘焦点落在这一行的控件上也演，要给每种控件挂 @FocusState，等有人要再加
  func previews(_ scene: PreviewScene) -> some View { modifier(PreviewHover(scene: scene)) }
}

private struct PreviewHover: ViewModifier {
  let scene: PreviewScene
  @Environment(PreviewFocus.self) private var focus: PreviewFocus?

  func body(content: Content) -> some View {
    content
      .onHover { inside in
        if inside { focus?.enter(scene) } else { focus?.leave(scene) }
      }
      // 停着时行被推走（点进推进行、关掉表单）不会补一个 onHover(false)：消失也算离开
      .onDisappear { focus?.leave(scene) }
  }
}

extension View {
  /// 功能关着时舞台退成灰的（还看得见，同 gated 变淡的表单；2026-12-09 设置焕新 A2）
  func gatedPreview(by feature: Feature) -> some View { modifier(PreviewGate(feature: feature)) }
}

private struct PreviewGate: ViewModifier {
  @AppStorage private var isOn: Bool
  @Environment(\.accessibilityReduceMotion) private var reduceMotion

  init(feature: Feature) { _isOn = AppStorage(wrappedValue: feature.defaultOn, feature.prefsKey) }

  func body(content: Content) -> some View {
    content
      .saturation(isOn ? 1 : 0)
      .opacity(isOn ? 1 : Style.disabledOpacity)
      .animation(Style.Motion.settle.animation(reduced: reduceMotion), value: isOn)
  }
}

/// 舞台：一块小桌面，演停着的那一行（没停着时画 still 这个场景的最后一帧）
struct PreviewStage: View {
  @Environment(SettingsPageSession.self) private var session: SettingsPageSession?
  /// 没停在任何一行上时画哪个场景
  let still: PreviewScene
  /// 截图自检摆一个场景的某一步（不演）；nil = 正常（跟着停着的那一行演）
  var staged: (scene: PreviewScene, step: Int)? = nil
  /// 截图自检指定有没有刘海；nil = 看这台 Mac 的屏
  var notch: Bool? = nil
  @Environment(PreviewFocus.self) private var focus: PreviewFocus?
  @Environment(\.accessibilityReduceMotion) private var reduceMotion
  /// 设置窗关了（只是收起来）、退到后台时不演
  @Environment(\.appearsActive) private var appearsActive
  @Environment(\.colorScheme) private var colorScheme
  @AppStorage(Prefs.screenshotPlacement) private var placement = Prefs.ShotPlacement.corner.rawValue
  @AppStorage(Prefs.panelSqueezeEntrance) private var squeeze = false
  @AppStorage(Prefs.islandLevelAccent) private var levelAccent = false
  @AppStorage(Prefs.islandLevelPercent) private var levelPercent = false
  @AppStorage(Prefs.islandHoverDelay) private var hoverDelay = 0.3
  @AppStorage(Prefs.islandNotchClicks) private var notchClicks = true
  @AppStorage(Prefs.islandHoverExpands) private var hoverExpands = false
  @AppStorage(Prefs.clipboardPanelPosition) private var clipboardPosition = "top"
  @AppStorage(Prefs.clipboardStyle) private var clipboardStyle = "list"
  @AppStorage(Prefs.launcherPanelPosition) private var launcherPosition = "top"
  @AppStorage(Prefs.translatePanelPosition) private var translatePosition = "top"
  @AppStorage(Prefs.translateFontScale) private var translateFontScale = 1.0
  @AppStorage(Prefs.clipboardShowPreview) private var clipboardLens = true
  @AppStorage(Prefs.clipboardImageRows) private var clipboardImageRows = true
  @AppStorage(Prefs.clipboardLinkPreview) private var clipboardLinkPreview = true
  @AppStorage(Prefs.clipboardListTabs) private var clipboardListTabs = false
  @AppStorage(Prefs.notesDeckEdge) private var deckEdge = NoteDeckOptions.Edge.right
  @AppStorage(Prefs.notesDeckStyle) private var deckStyle = NoteDeckOptions.TabStyle.tabs
  @AppStorage(Prefs.notesDeckSize) private var deckSize = NoteDeckOptions.Size.standard
  @AppStorage(Prefs.notesDeckAlwaysFanned) private var deckAlwaysFanned = false
  @AppStorage(Prefs.notesDeckHidesPill) private var deckHidesPill = false
  @AppStorage(Prefs.notesDeckNoteSize) private var deckNoteSize = NoteDeckOptions.NoteSize.medium
  /// 「屏幕边缘」那几段（.notes）读的另几样：改了也从头演
  @AppStorage(Prefs.notesDeckDisplay) private var deckDisplay = NoteDeckOptions.DisplayMode.main
  @AppStorage(Prefs.notesDeckPreview) private var deckPreview = true
  @AppStorage(Prefs.notesDeckOpensOnHover) private var deckOpensOnHover = false
  @AppStorage(Prefs.notesDeckOverFullScreen) private var deckOverFullScreen = false
  @AppStorage(Prefs.screenRecordCountdown) private var countdown = 3
  @AppStorage(Prefs.screenRecordShowsCursor) private var showsCursor = true
  @AppStorage(Prefs.screenRecordKeysShortcutsOnly) private var shortcutsOnly = false
  /// 刘海岛「停多久」那一段照它收回（演一轮多长跟着变）
  @AppStorage(Prefs.islandLevelStay) private var levelStay = 2.2
  /// 演到第几步（静止帧 = 这个场景的最后一步）
  @State private var step = 0
  /// 刘海岛场景每一轮新建一座摆出来的岛（它自己的计时会走，不复用）
  @State private var island: Island?
  /// 上一轮在演哪个场景（nil = 没在演）：同一个场景里改了设置先看过渡、再从头演；离开时滑回静止帧
  @State private var played: PreviewScene?

  static let height: CGFloat = 120

  /// 钉在页头下面、表单上面（刘海岛页和三个子页）：左右和分组表单的组对齐
  func pinned() -> some View { padding(.horizontal, 20).padding(.top, 10) }

  /// 正在演的那一行（减弱动态效果、截图自检、设置窗不在前台时不演）
  private var playing: PreviewScene? {
    staged == nil && !reduceMotion && appearsActive ? focus?.scene : nil
  }

  /// 演什么、照哪些设置演：任何一样变了就从头重演（跟着设置走，SPEC §6.1）
  private struct Play: Hashable {
    let scene: PreviewScene?
    let values: [String]
  }

  private var play: Play {
    Play(
      scene: playing,
      values: [
        placement, "\(squeeze)", "\(levelAccent)", "\(levelPercent)", "\(hoverDelay)",
        "\(notchClicks)", "\(hoverExpands)", clipboardPosition, launcherPosition, translatePosition,
        deckEdge.rawValue, deckStyle.rawValue, deckSize.rawValue, "\(countdown)", "\(showsCursor)",
        "\(shortcutsOnly)", "\(translateFontScale)", "\(clipboardLens)", "\(clipboardImageRows)",
        "\(clipboardLinkPreview)", clipboardStyle, "\(clipboardListTabs)", "\(levelStay)",
        "\(deckAlwaysFanned)", "\(deckHidesPill)", deckNoteSize.rawValue, deckDisplay.rawValue,
        "\(deckPreview)", "\(deckOpensOnHover)", "\(deckOverFullScreen)",
      ])
  }
  private var scene: PreviewScene { staged?.scene ?? playing ?? resting ?? still }

  /// 不演时（减弱动态效果、设置窗不在前台）停着的是第 2 批加的那几段：摆它的最后一步（它们和静止帧是两样东西；
  /// 原来的几段照旧画这一页的静止帧）
  private var resting: PreviewScene? {
    switch focus?.scene {
    case .clipboard?, .launcher?, .translate?, .screenshot?, .record?, .island?, .notes?:
      focus?.scene
    default: nil
    }
  }

  /// 第 2 批那几段摆到第几步：在演就是演到的那一步，截图自检给的那一步，不演就是最后一步
  private func shown(last: Int) -> Int { staged != nil || playing != nil ? step : last }

  var body: some View {
    let shape = RoundedRectangle(cornerRadius: Style.Radius.card, style: .continuous)
    ZStack(alignment: .top) {
      LinearGradient(
        colors: AppearanceThumbnail.wallpaper(dark: colorScheme == .dark), startPoint: .top,
        endPoint: .bottom)
      // 菜单栏
      Color(white: colorScheme == .dark ? 0 : 1, opacity: 0.35).frame(height: 7)
      // 改一项：平时各场景从原来的样子滑到新的样子（场景里自己的 .animation 盖过这里的 settle）；减弱动态效果时不挪不落，
      // 整块换一份、淡入淡出
      stage
        .id(reduceMotion ? play.values : [])
        .transition(.opacity)
    }
    .animation(
      reduceMotion ? Style.Curve.reduced : Style.Motion.settle.curve, value: play.values
    )
    .frame(maxWidth: .infinity)
    .frame(height: Self.height)
    .clipShape(shape)
    .overlay(shape.hairlineBorder())
    .allowsHitTesting(false)
    .accessibilityHidden(true)
    // 停着一行就一轮一轮地演；离开（playing 变成 nil）就取消、回到静止帧
    .onChange(of: session?.active) {
      if session?.active == false { focus?.reset() }
    }
    .task(id: play) { await run() }
    .task(id: staged.map { "\($0.scene)\($0.step)" }) { settle() }
  }

  // MARK: 每个场景画什么

  @ViewBuilder private var stage: some View {
    switch scene {
    case .placement: placementStage
    case .squeeze: squeezeStage
    case .clipboardPanel where clipboardStyle == "cards":
      // 卡片样式（issue #88）：底部横跨的一排卡，从底边升起
      GeometryReader { proxy in
        ClipShelfSketch()
          .frame(width: proxy.size.width - 8, height: ClipShelfSketch.height)
          .offset(y: step == 0 ? 12 : 0)
          .opacity(step == 0 ? 0 : 1)
          .position(x: proxy.size.width / 2, y: proxy.size.height - 4 - ClipShelfSketch.height / 2)
      }
      .transition(.opacity)
    case .clipboardPanel:
      // 现成的剪贴板示意（240 × 148）缩到一半
      let size = CGSize(width: 120, height: clipboardImageRows ? 79 : 74)
      panelStage(position: clipboardPosition, size: size) {
        ClipboardPanelSketch(
          showsLens: clipboardLens, showsLinkPreview: clipboardLinkPreview,
          showsImageRow: clipboardImageRows, showsTabs: clipboardListTabs
        )
        .scaleEffect(0.5)
        .frame(width: size.width, height: size.height)
      }
    case .launcherPanel:
      panelStage(position: launcherPosition, size: MiniPanel.size(.launcher)) {
        MiniPanel(kind: .launcher)
      }
    case .translatePopup:
      panelStage(position: translatePosition, size: MiniPanel.size(.translate)) {
        MiniPanel(kind: .translate, fontScale: translateFontScale)
      }
    case .notesDeck:
      NoteDeckSketch(
        edge: deckEdge, style: deckStyle, size: deckSize, step: step,
        alwaysFanned: deckAlwaysFanned, hidesPill: deckHidesPill, noteSize: deckNoteSize
      )
      .frame(maxHeight: .infinity)
      .animation(Style.Motion.glide.animation(reduced: reduceMotion), value: deckEdge)
    case .recording:
      RecordingSketch(
        countdown: countdown, showsCursor: showsCursor, shortcutsOnly: shortcutsOnly, step: step)
    case .clipboard(let scene):
      ClipboardPreviewSketch(scene: scene, step: shown(last: scene.last))
    case .launcher(let scene):
      LauncherPreviewSketch(scene: scene, step: shown(last: scene.last))
    case .translate(let scene):
      TranslatePreviewSketch(scene: scene, step: shown(last: scene.last))
    case .screenshot(let scene):
      ScreenshotPreviewSketch(scene: scene, step: shown(last: scene.last))
    case .record(let scene):
      RecordPreviewSketch(scene: scene, step: shown(last: scene.last))
    case .island(let scene):
      IslandPreviewSketch(
        scene: scene, step: shown(last: scene.last), geometry: geometry, drawn: drawn,
        live: playing != nil)
    case .notes(let scene):
      NotesPreviewSketch(scene: scene, step: shown(last: scene.last))
    default: islandStage
    }
  }

  /// 面板 / 浮窗出现在哪：屏幕上方正中、指针旁边、上次拖到的地方（虚线是原来的位置）；换选项时滑过去
  private func panelStage(position: String, size: CGSize, @ViewBuilder panel: () -> some View)
    -> some View
  {
    let panel = panel()
    let spot = { @Sendable (stage: CGSize) in PanelSpot.place(position, panel: size, in: stage) }
    // 有没有虚线、指针只看选项，不看舞台多大
    let probe = spot(CGSize(width: 400, height: Self.height))
    return StagePlace {
      if probe.ghost != nil {
        ThumbnailGhost().frame(width: size.width, height: size.height)
          .stageSpot { spot($0).ghost ?? .zero }
      }
      panel
        .scaleEffect(step == 0 ? 0.94 : 1)
        .opacity(step == 0 ? 0 : 1)
        .stageSpot { spot($0).center }
      if probe.cursor != nil {
        StageCursor().stageSpot {
          let cursor = spot($0).cursor ?? .zero
          return CGPoint(x: cursor.x + 5, y: cursor.y + 7)
        }
      }
    }
    .animation(Style.Motion.glide.animation(reduced: reduceMotion), value: position)
  }

  /// 截完图放哪：选区闪一下，截下来的那一张飞到右下角 / 挂上晾衣绳 / 从右下角滑走（只留一圈虚线）。
  /// 三种去处是同一张卡：换选项时它从原来的去处挪到新的去处——滑出、滑进右下角，飞上从顶上落下来的晾衣绳挂好，都不要时淡掉
  private var placementStage: some View {
    GeometryReader { proxy in
      let size = proxy.size
      let center = CGPoint(x: size.width / 2, y: size.height / 2 + 4)
      let choice = Prefs.ShotPlacement(rawValue: placement) ?? .corner
      let spot = Self.shotSpot(choice, step: step, in: size)
      ZStack {
        if choice == .clothesline {
          clothesline(size).transition(.move(edge: .top))
        }
        if choice == .none, step > 0 {
          ThumbnailGhost().frame(width: 30, height: 18).position(Self.corner(in: size))
        }
        // 选区：品牌粉 1 pt
        if step == 0 {
          Rectangle().strokeBorder(Style.brand, lineWidth: 1)
            .frame(width: 70, height: 44)
            .position(center)
        }
        shot(RoundedRectangle(cornerRadius: 3, style: .continuous))
          .frame(width: 66, height: 40)
          .scaleEffect(spot.scale)
          .opacity(spot.opacity)
          .position(spot.center)
      }
      // 同真的：飞行卡片落地、绳子落下来都是 island
      .animation(Style.Motion.island.animation(reduced: reduceMotion), value: placement)
    }
  }

  /// 右下角那张缩略图的中心
  private static func corner(in size: CGSize) -> CGPoint {
    CGPoint(x: size.width - 26, y: size.height - 18)
  }

  /// 截下来的那一张在哪、多大、看不看得见：第 0 步在选区里，之后在它的去处（都不要 = 从右下角往外滑走、淡掉）
  private static func shotSpot(_ choice: Prefs.ShotPlacement, step: Int, in size: CGSize)
    -> (center: CGPoint, scale: CGFloat, opacity: Double)
  {
    guard step > 0 else { return (CGPoint(x: size.width / 2, y: size.height / 2 + 4), 1, 1) }
    let corner = corner(in: size)
    switch choice {
    case .corner: return (corner, 0.45, 1)
    // 挂在第三个夹子底下，和已经挂着的两张一样大
    case .clothesline: return (CGPoint(x: size.width / 2 + 30, y: 35), 0.4, 1)
    case .none: return (CGPoint(x: corner.x + 44, y: corner.y), 0.45, 0)
    }
  }

  /// 一张截图卡片：一块渐变当截图，圆角、发丝线、阴影同角落的缩略图
  private func shot(_ shape: RoundedRectangle) -> some View {
    LinearGradient(colors: [.pink, .orange], startPoint: .topLeading, endPoint: .bottomTrailing)
      .clipShape(shape)
      .shotCard(shape)
  }

  /// 晾衣绳：菜单栏下面一根静止的悬链线、两张已经挂着的卡片和三个品牌粉夹子（第三个等截下来的那一张；不跑物理）
  private func clothesline(_ size: CGSize) -> some View {
    let card = RoundedRectangle(cornerRadius: 3, style: .continuous)
    return ZStack {
      Path { path in
        path.move(to: CGPoint(x: 12, y: 16))
        path.addQuadCurve(
          to: CGPoint(x: size.width - 12, y: 16), control: CGPoint(x: size.width / 2, y: 30))
      }
      .stroke(Color(white: colorScheme == .dark ? 0.85 : 0.35), lineWidth: 1)
      ForEach(0..<3, id: \.self) { index in
        let x = size.width / 2 - 70 + CGFloat(index) * 50
        Capsule().fill(Style.brand).frame(width: 4, height: 6)
          .position(x: x, y: 24)
          .opacity(index == 2 && step == 0 ? 0 : 1)
        if index < 2 {
          shot(card).frame(width: 66, height: 40).scaleEffect(0.4).position(x: x, y: 35)
        }
      }
    }
  }

  /// 挤压弹开：上方正中一块缩小的剪贴板面板，开着时从窄一点、矮一点弹到原尺寸（OverlayPanel.squeezeIn），关着时淡入 + 落下
  private var squeezeStage: some View {
    ClipboardPanelSketch(showsLens: true, showsLinkPreview: false)
      .scaleEffect(0.5, anchor: .top)
      .frame(height: Self.height - 14, alignment: .top)
      .scaleEffect(
        x: squeeze && step == 0 ? 0.9 : 1, y: squeeze && step == 0 ? 0.75 : 1, anchor: .top
      )
      .offset(y: !squeeze && step == 0 ? -6 : 0)
      .opacity(step == 0 ? 0 : 1)
      .padding(.top, 12)
  }

  /// 刘海岛：一座摆出来的岛放进 IslandView，缩到一半、只露刘海那一截
  @ViewBuilder private var islandStage: some View {
    if let island {
      // 缩放不改布局尺寸：外面那一层给缩完的宽，不然舞台按岛窗口的整宽排（撑出表单行）
      let size = island.geometry.windowSize
      IslandView(island: island)
        .frame(width: size.width, height: size.height)
        .scaleEffect(0.5, anchor: .top)
        .frame(width: size.width / 2, height: Self.height, alignment: .top)
    }
  }

  // MARK: 演

  /// 这个场景一共几步（最后一步 = 静止帧）：「点刘海打开」关着时点刘海没反应，「停在刘海上自动展开」关着时只鼓起一点
  private func last(_ scene: PreviewScene) -> Int {
    switch scene {
    case .placement: 1
    case .squeeze: 1
    case .notchClick: notchClicks ? 2 : 0
    case .hoverExpand: hoverExpands ? 2 : 1
    case .nowPlaying, .calendar, .levels: 1
    case .clipboardPanel, .launcherPanel, .translatePopup, .recording: 1
    case .notesDeck: 2
    case .clipboard(let scene): scene.last
    case .launcher(let scene): scene.last
    case .translate(let scene): scene.last
    case .screenshot(let scene): scene.last
    case .record(let scene): scene.last
    case .island(let scene): scene.last
    case .notes(let scene): scene.last
    }
  }

  /// 不演时：摆好静止帧（或截图自检要的那一步）
  private func settle() {
    let scene = staged?.scene ?? still
    let target = staged?.step ?? last(scene)
    step = target
    island = Self.isIsland(scene) ? makeIsland(scene, step: target) : nil
  }

  /// 停着一行时一轮一轮地演（一轮 1.6–2.4 s，演完停 0.6 s 再来）；离开时被取消，回到静止帧
  private func run() async {
    guard let scene = playing, last(scene) > 0 else {
      // 刚才在演：滑回静止帧，不一下子跳（第一次画出来、截图自检照旧直接摆好；刘海岛每次新建一座，没法滑）
      let back = played.map { !Self.isIsland($0) } ?? false
      played = nil
      withAnimation(back ? Style.Motion.settle.animation(reduced: reduceMotion) : nil) { settle() }
      return
    }
    // 演着时改了一项（还是这个场景）：先让舞台从原来的样子过渡到新的样子，看清了再从头演——马上从头演的话第 0 步把
    // 过渡一下子盖掉（截完图放哪的卡片跳回选区、面板先藏起来）。刘海岛每轮新建一座岛，新设置要从头演才看得到，照旧马上重演
    if played == scene, !Self.isIsland(scene) {
      try? await Task.sleep(for: .milliseconds(700))
      guard !Task.isCancelled else { return }
    }
    played = scene
    while !Task.isCancelled {
      step = 0
      island = Self.isIsland(scene) ? makeIsland(scene, step: 0) : nil
      try? await Task.sleep(for: .milliseconds(lead(scene)))
      for next in 1...last(scene) {
        guard !Task.isCancelled else { return }
        withAnimation(animation(scene, step: next)) { advance(scene, to: next) }
        try? await Task.sleep(for: .milliseconds(delay(scene, after: next)))
      }
      // 被取消的那一轮别再动 step（不然可能盖掉新任务摆好的静止帧）
      if scene == .squeeze, !Task.isCancelled {
        withAnimation(Style.Curve.squeezeBack) { step = 0 }
      }
      try? await Task.sleep(for: .milliseconds(600))
    }
  }

  /// 每一步用哪条曲线（同真的：飞行卡片落地、刘海岛长出来是 island；挤压弹开照 OverlayPanel.squeezeIn）
  private func animation(_ scene: PreviewScene, step: Int) -> Animation? {
    switch scene {
    case .squeeze: squeeze ? Style.Motion.island.curve : Style.Curve.squeezeOff
    // 面板出现：小东西出现那条（pop）；那叠扇出是 glide、便签滑出来是 island；录制从倒数到录着是淡入
    case .clipboardPanel, .launcherPanel, .translatePopup:
      Style.Motion.pop.animation(reduced: false)
    case .notesDeck:
      step == 1
        ? Style.Motion.glide.animation(reduced: false)
        : Style.Motion.island.animation(reduced: false)
    case .recording: Style.Curve.fadeIn
    case .clipboard, .launcher, .translate, .screenshot, .record, .island:
      Style.Motion.settle.animation(reduced: false)
    // 那叠扇开、指针挪过去是 glide，便签打开同静止时那段（island）
    case .notes(let scene):
      scene.opens(at: step)
        ? Style.Motion.island.animation(reduced: false)
        : Style.Motion.glide.animation(reduced: false)
    default: Style.Motion.island.animation(reduced: false)
    }
  }

  /// 走完这一步停多久（毫秒）
  private func delay(_ scene: PreviewScene, after step: Int) -> Int {
    switch (scene, step) {
    case (.hoverExpand, 1): Int(hoverDelay * 1000) + 300
    case (.notchClick, 1): 600
    case (.clipboard(let scene), _): scene.delay(after: step)
    case (.launcher(let scene), _): scene.delay(after: step)
    case (.translate(let scene), _): scene.delay(after: step)
    case (.screenshot(let scene), _): scene.delay(after: step)
    case (.record(let scene), _): scene.delay(after: step)
    case (.island(let scene), _): scene.delay(after: step, levelStay: levelStay)
    case (.notes(let scene), _): scene.delay(after: step)
    default: 1600
    }
  }

  /// 第 0 步停多久（毫秒）：刘海岛那几段要先看清原来的样子（放着的歌、挂着的专注模式）
  private func lead(_ scene: PreviewScene) -> Int {
    if case .island(let scene) = scene { return scene.lead }
    return 400
  }

  private func advance(_ scene: PreviewScene, to next: Int) {
    step = next
    guard let island else { return }
    Self.apply(scene, step: next, to: island)
  }

  // MARK: 刘海岛

  private static func isIsland(_ scene: PreviewScene) -> Bool {
    switch scene {
    // 第 5 批那几段（.island）的岛由 IslandPreviewSketch 自己建、自己演
    case .placement, .squeeze, .clipboardPanel, .launcherPanel, .translatePopup, .notesDeck,
      .recording, .clipboard, .launcher, .translate, .screenshot, .record, .island, .notes:
      false
    default: true
    }
  }

  /// 照真的岛：这台 Mac 上岛有家（有刘海的屏，或者「显示在」选了主显示器）就演家里的形体，没有就演浮着的胶囊
  /// （截图自检用 notch 指定）
  private var geometry: Island.Geometry {
    if let notch { return notch ? .notch(width: 200, height: 32) : .capsule(menuBar: 24) }
    return Island.findHome(display: .current)?.geometry ?? .capsule(menuBar: 24)
  }

  /// 家里的刘海是画出来的（主显示器没有硬件刘海）
  private var drawn: Bool {
    notch == nil && Island.findHome(display: .current)?.drawn == true
  }

  /// 新建一座摆出来的岛，摆到这一步
  private func makeIsland(_ scene: PreviewScene, step: Int) -> Island {
    let island: Island
    switch scene {
    case .notchClick:
      island = Island(
        showing: nil, geometry: geometry, board: Self.records,
        quickActions: HotKeyAction.islandShortcuts.prefix(5).map {
          Island.Action($0.titleResource, symbol: $0.symbol) {}
        }, drawnNotch: drawn)
      island.isOpen = false
      island.isBoardOpen = false
    case .hoverExpand:
      island = Island(
        showing: nil, geometry: geometry, activities: [Self.awake], drawnNotch: drawn)
    default:
      island = Island(showing: nil, geometry: geometry, drawnNotch: drawn)
      island.levelAccent = levelAccent
      island.levelPercent = levelPercent
    }
    for done in stride(from: 1, through: step, by: 1) { Self.apply(scene, step: done, to: island) }
    return island
  }

  /// 一步：鼓起、打开那一张、展开卡片、挂上活动、亮出音量那一行
  private static func apply(_ scene: PreviewScene, step: Int, to island: Island) {
    switch (scene, step) {
    case (.notchClick, 1), (.hoverExpand, 1): island.isPeeking = true
    case (.notchClick, 2):
      island.isPeeking = false
      island.isOpen = true
      island.isBoardOpen = true
    case (.hoverExpand, 2):
      island.isPeeking = false
      // 同真的停留展开（expandActivity，不是点一下的 tapped）
      if case .notch = island.geometry { island.expandActivity() } else { show(awake, on: island) }
    case (.nowPlaying, 1): show(media, on: island)
    case (.calendar, 1): show(event, on: island)
    // 停得够久：子页里它是静止帧，按岛的停留两秒就收了（演的时候每一轮新建一座岛，照样两秒左右换下一轮）
    case (.levels, 1):
      island.showLevel(Island.Level(kind: .volume, fraction: 0.625, stay: .seconds(3600)))
    default: break
    }
  }

  /// 挂上一个活动：有刘海时挂在两边的耳朵上；没刘海的屏上活动在菜单栏里，舞台上演成岛上展开的一条
  private static func show(_ activity: Island.Activity, on island: Island) {
    if case .notch = island.geometry {
      island.activities = [activity]
      island.isShowingWings = true
    } else {
      // 直接摆成它的卡片（不走 expand：那会排停留计时）；胶囊上不会因此冒出耳朵
      island.activities = [activity]
      island.expandedActivity = activity.id
      island.actions = activity.actions
      island.content = activity.content
      island.isOpen = true
      island.isExpanded = true
    }
  }

  /// 那一张上列的两条提示（摆的，不是这台 Mac 的；第 5 批的几段也用）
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

  /// 挂在刘海两边的活动：保持唤醒（自动展开演它的卡片）、正在播放（封面是一块渐变，不读用户的东西）、十分钟内的日程
  private static var awake: Island.Activity {
    KeepAwake.activity(until: .now.addingTimeInterval(3600), display: true) {}
  }

  private static var media: Island.Activity {
    let cover = NSImage(size: NSSize(width: 64, height: 64), flipped: false) { rect in
      NSGradient(colors: [.systemPink, .systemOrange])?.draw(in: rect, angle: 45)
      return true
    }
    let snapshot = NowPlayingSnapshot(
      bundleID: "com.apple.Music", parentBundleID: nil, appName: "", title: "Kitty",
      artist: "Kitty Tools",
      album: "", duration: 240, elapsed: 84, timestamp: .now, rate: 1, isPlaying: true,
      canPrevious: true, canNext: true, canSeek: true, shuffle: nil, repeatMode: nil,
      artworkID: "preview", artwork: nil)
    return Island.Activity(
      id: NowPlaying.activityID, kind: .media, title: snapshot.title, detail: snapshot.artist,
      symbol: "music.note",
      media: Island.Media(
        snapshot: snapshot, artwork: cover, tint: ArtworkTint.color(of: cover), appIcon: nil,
        send: { _ in }, seek: { _ in }, open: {}))
  }

  private static var event: Island.Activity {
    Island.Activity(
      id: "settings-preview-event", kind: .event, title: String(localized: "周会"),
      symbol: "calendar",
      trailing: .countdown(to: .now.addingTimeInterval(8 * 60)))
  }
}

/// 舞台上的东西按舞台的大小摆：每一样带着自己的中心（`stageSpot`，按舞台大小算），排版时才拿到舞台的大小。
/// 代替 GeometryReader + .position：GeometryReader 的内容读 proxy.size 时，SwiftUI 在更新视图那一步就要先把整个设置窗排一遍
/// 拿到这块的大小，排版时再排一遍——换到有舞台的页多排两遍整页（剪贴板页每换过来一次多约 60 ms，2026-12-12 量的）。
/// 每一样都按整块舞台的大小提议尺寸（同 .position）；位置变了跟着那次 transaction 的动画走
struct StagePlace: Layout {
  struct Spot: LayoutValueKey {
    static let defaultValue: @Sendable (CGSize) -> CGPoint = {
      CGPoint(x: $0.width / 2, y: $0.height / 2)
    }
  }

  func sizeThatFits(proposal: ProposedViewSize, subviews: Subviews, cache: inout ()) -> CGSize {
    proposal.replacingUnspecifiedDimensions()
  }

  func placeSubviews(
    in bounds: CGRect, proposal: ProposedViewSize, subviews: Subviews, cache: inout ()
  ) {
    for subview in subviews {
      let center = subview[Spot.self](bounds.size)
      subview.place(
        at: CGPoint(x: bounds.minX + center.x, y: bounds.minY + center.y), anchor: .center,
        proposal: ProposedViewSize(bounds.size))
    }
  }
}

extension View {
  /// 在舞台（StagePlace）上摆在哪：给舞台的大小、交回这一样的中心
  func stageSpot(_ center: @escaping @Sendable (CGSize) -> CGPoint) -> some View {
    layoutValue(key: StagePlace.Spot.self, value: center)
  }
}
