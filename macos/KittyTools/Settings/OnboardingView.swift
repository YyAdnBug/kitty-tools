// 首次安装的欢迎引导（N14，Whisker 品牌时刻）：盖在设置窗上的 sheet，奶油底，两屏。
// 2026-12-22 界面做减法 B2 重排（推翻 2026-11-04 功能管理 M6 的「第一屏挑功能」：什么都没用过就先看 22 个勾选框）：先成功一次。
// 第一屏 = 几个大键帽 + 趴在上面的探头猫，只请他按一次 ⌥C，剪贴板真的弹出来（AppDelegate 先让剪贴板里现有的那一条进历史，
// ClipboardWatcher.recordCurrent，不会是空的）；剪贴板这个键用不了（关了、没注册上）时换下一个用得了的，一个都没有就直接第二屏。
// 第二屏「还有这几个」= 主要全局快捷键一行一个（Whisker 键帽）。
// 用户真的按下、热键触发时（热键照常执行，面板照样弹出）弹出品牌粉 ✓（pop）：热键弹出的面板 / 截图遮罩正盖在引导上，所以 ✓ 等
// 引导所在的 sheet 重新成为 key（用户关掉面板、截完图回来）再弹，播报是即时的。
// 不要授权、不列插件：授权在第一次用到时由各功能自己要（粘贴、划词、截图…）；插件在 设置 › 插件 和启动器里，用得上时在原处提一句
// （AppDelegate.suggestClothesline）。每屏标题下只留一句。屏与屏之间 settle 滑过去，减弱动态效果时只淡入淡出；
// 没有跳过、页码点、上一步 / 下一步，只有一个品牌粉主按钮（Esc 照样关：藏着一个 cancelAction 按钮）。「关于」页可以重看。
// 第二屏底下一个勾选框「登录时自动打开」（体检 D20：不开机自启的话重启后快捷键全都没反应；勾不勾跟随当前状态——首次安装
// 一启动就按默认（开）注册好了，第四轮体检 E1），点「开始使用」时生效（勾掉就取消注册），失败走刘海岛；从磁盘映像等
// 临时位置运行时换成一行说明。关掉引导后照旧停在通用页（下面就是这个开关）。
// 首次安装时引导走完（「开始使用」、Esc、关掉设置窗）才记「看过这一版」：中途退出（试截图时授权屏幕录制，系统要求重开）下次启动
// 接着开，从做到的那一屏起（E1；AppDelegate.showWelcomeIfNeeded）。

import ServiceManagement
import SwiftUI

struct OnboardingView: View {
  /// rawValue 存进偏好（没走完下次接着开）：1 是以前的「授权」那一屏，不再用，读到就从头来
  enum Screen: Int {
    case welcome = 0
    case tryIt = 2
  }

  /// 第一屏请他按哪个（纯函数）：剪贴板；它用不了时按这个先后换下一个用得了的，一个都没有是 nil（直接第二屏）
  static func first(usable: (HotKeyAction) -> Bool) -> HotKeyAction? {
    [.clipboard, .launcher, .screenshot].first(where: usable)
  }

  let center: HotKeyCenter
  /// 换到了哪一屏（AppDelegate 记进偏好，下次没走完接着开时用；截图自检里不记）
  var onScreen: (Screen) -> Void = { _ in }
  @Environment(\.dismiss) private var dismiss
  @Environment(\.accessibilityReduceMotion) private var reduceMotion
  @Environment(Island.self) private var island: Island?
  @State private var screen: Screen
  /// 第二屏的「登录时自动打开」，点「开始使用」时生效（用户动过它才算数）
  @State private var launchAtLogin: Bool
  /// 用户动过「登录时自动打开」没有：没动就不改登录项（重看时状态是「要批准」、勾选框显示没勾，别因此取消注册）
  @State private var loginTouched = false
  private let firstRun: Bool
  /// 引导开着时按过的全局快捷键
  @State private var tried: Set<HotKeyAction>
  /// 按过、✓ 还没弹的（等引导重新成为 key）
  @State private var pending: Set<HotKeyAction> = []
  /// 引导所在的窗口（sheet），只认它重新成为 key
  @State private var window: ObjectIdentifier?

  /// 挂在设置窗工具栏下沿：首次安装时设置窗是默认大小（内容 600，工具栏约 52），高 520 放得下。宽是定的，高至少这么高、
  /// 内容放不下时跟着内容长（第五轮体检 U3④）
  static let size = CGSize(width: 580, height: 520)

  /// firstRun：首次安装，「登录时自动打开」默认勾（启动时已经注册过；没注册成的也勾着，点「开始使用」再试一次）；
  /// 关于页重看时跟随当前状态（不把用户在通用页关掉的又打开）。
  /// screen：从哪一屏开始（没走完接着开的、截图自检摆状态）；tried：哪些已经按过（截图自检）
  init(
    center: HotKeyCenter, firstRun: Bool = false, screen: Screen = .welcome,
    tried: Set<HotKeyAction> = [], onScreen: @escaping (Screen) -> Void = { _ in }
  ) {
    self.center = center
    self.onScreen = onScreen
    self.firstRun = firstRun
    _launchAtLogin = State(initialValue: firstRun || SMAppService.mainApp.status == .enabled)
    _screen = State(initialValue: screen)
    _tried = State(initialValue: tried)
  }

  var body: some View {
    VStack(spacing: 0) {
      ZStack {
        if screen == .welcome, let first {
          FirstScreen(action: first, done: tried.contains(first)).transition(slide)
        } else {
          TryScreen(center: center, tried: tried, launchAtLogin: $launchAtLogin).transition(slide)
        }
      }
      .frame(maxWidth: .infinity, maxHeight: .infinity)
      .clipped()
      Button {
        if isLast {
          finish()
        } else {
          withAnimation(Style.Motion.settle.animation(reduced: reduceMotion)) { screen = .tryIt }
        }
      } label: {
        Text(isLast ? "开始使用" : "继续").frame(minWidth: 160)
      }
      .buttonStyle(BrandButtonStyle())
      .controlSize(.large)
      .keyboardShortcut(.defaultAction)
      .padding(.top, 12)
      .padding(.bottom, 24)
    }
    .frame(width: Self.size.width)
    .frame(minHeight: Self.size.height)
    .background(Style.brandCream)
    .background {
      // 没有可见的「跳过」（N14），Esc 靠这个看不见的按钮：macOS 上 sheet 没有 cancelAction 就不认 Esc
      Button("关闭引导") { dismiss() }
        .keyboardShortcut(.cancelAction)
        .opacity(0)
        .frame(width: 0, height: 0)
        .accessibilityHidden(true)
      WindowProbe { window = ObjectIdentifier($0) }
    }
    .onChange(of: screen) { onScreen(screen) }
    .onChange(of: launchAtLogin) { loginTouched = true }
    .onChange(of: center.fireCount) {
      guard let action = center.lastFired, !tried.contains(action) else { return }
      pending.insert(action)
      AccessibilityNotification.Announcement(String(localized: "按过了「\(action.title)」")).post()
    }
    // ponytail: 热键什么也没弹出（截图 / 取词进行中又按）时 ✓ 等下次引导重新成为 key 才弹；真遇到再加兜底计时
    .onReceive(NotificationCenter.default.publisher(for: NSWindow.didBecomeKeyNotification)) {
      note in
      // 键盘回到引导：sheet 自己，或 AppKit 先交给了挂着它的设置窗
      guard let key = note.object as? NSWindow, let window, !pending.isEmpty,
        [key, key.attachedSheet].contains(where: { $0.map(ObjectIdentifier.init) == window })
      else { return }
      withAnimation(Style.Motion.pop.animation(reduced: reduceMotion)) { tried.formUnion(pending) }
      pending = []
    }
  }

  /// 第一屏请他按的那个（键设着、注册上了的）
  private var first: HotKeyAction? {
    Self.first {
      $0.isActive && $0.hotKey != nil && center.failureMessage(for: $0) == nil
    }
  }

  private var isLast: Bool { screen == .tryIt || first == nil }

  /// 「开始使用」：用户动过勾选框才照它改登录项（首次安装一启动就按默认注册过了，勾掉就是用户不要）；没动过的不改，
  /// 只有首次安装、勾着、却还没注册上（启动时没注册成）的再试一次
  private func finish() {
    if LaunchAtLogin.isInstalled,
      let wants = Self.loginChange(
        touched: loginTouched, checked: launchAtLogin, firstRun: firstRun,
        status: SMAppService.mainApp.status)
    {
      do {
        try LaunchAtLogin.set(wants)
      } catch {
        island?.show(
          wants ? "没能加入登录项" : "没能取消登录项", detail: "\(error.localizedDescription)",
          tone: .warning)
      }
    }
    dismiss()
  }

  /// 点「开始使用」时登录项要改成什么（纯函数，E1）：true = 注册、false = 取消注册、nil = 不动。
  /// 动过勾选框：照它来，已经是那样的不重复做；没动过：只有首次安装勾着、还没注册的注册（要批准的、已开着的都不动）
  static func loginChange(
    touched: Bool, checked: Bool, firstRun: Bool, status: SMAppService.Status
  ) -> Bool? {
    let registered = status == .enabled || status == .requiresApproval
    if touched {
      if checked { return status == .enabled ? nil : true }
      return registered ? false : nil
    }
    return firstRun && checked && status == .notRegistered ? true : nil
  }

  /// 只往前翻：第二屏从右边滑进来，第一屏往左滑出去
  private var slide: AnyTransition {
    guard !reduceMotion else { return .opacity }
    return .asymmetric(
      insertion: .move(edge: .trailing).combined(with: .opacity),
      removal: .move(edge: .leading).combined(with: .opacity))
  }
}

/// 大标题（品牌圆体 26）+ 一句说明
private struct Heading: View {
  let title: LocalizedStringResource
  let subtitle: LocalizedStringResource

  var body: some View {
    VStack(spacing: 4) {
      Text(plain: title).font(.system(size: Style.FontSize.figure, weight: .bold, design: .rounded))
      Text(plain: subtitle)
        .font(.body)
        .foregroundStyle(.secondary)
        .multilineTextAlignment(.center)
        .fixedSize(horizontal: false, vertical: true)
    }
    .accessibilityElement(children: .combine)
    .accessibilityAddTraits(.isHeader)
  }
}

/// 白底卡片里的一列行，行间发丝线（从文字列开始，右端和行内容一样缩 12，同速查表的卡片）
private struct RowCard<Item: Hashable, Row: View>: View {
  let items: [Item]
  @ViewBuilder let row: (Item) -> Row

  var body: some View {
    let shape = RoundedRectangle(cornerRadius: Style.Radius.card, style: .continuous)
    VStack(spacing: 0) {
      ForEach(items, id: \.self) { item in
        VStack(spacing: 0) {
          if item != items.first { Hairline().padding(.leading, 46).padding(.trailing, 12) }
          row(item).padding(.horizontal, 12).padding(.vertical, 8).frame(minHeight: 40)
        }
      }
    }
    .background(.background, in: shape)
    .overlay(shape.hairlineBorder())
    .padding(.horizontal, 36)
  }
}

/// 第一屏：探头猫趴在几个大键帽上，下面一句请他按；按过之后猫点一下头，那一句换成接下来能做什么
private struct FirstScreen: View {
  let action: HotKeyAction
  let done: Bool
  @Environment(\.accessibilityReduceMotion) private var reduceMotion

  private static let catWidth: CGFloat = 96

  private var subtitle: LocalizedStringResource {
    guard action == .clipboard else {
      return done ? "就是这样，在任何 App 里都能按" : "按一下试试：\(action.title)"
    }
    return done ? "就是这样。以后选一条按回车，就粘贴到正在打字的地方" : "按一下，看看你复制过什么"
  }

  var body: some View {
    VStack(spacing: 28) {
      Text("欢迎使用 Kitty Tools")
        .font(.system(size: Style.FontSize.figure, weight: .bold, design: .rounded))
        .accessibilityAddTraits(.isHeader)
      HStack(spacing: 10) {
        let caps = KeyCombo.caps(action.hotKey?.display ?? "")
        ForEach(caps.indices, id: \.self) { BigKey(text: caps[$0]) }  // 连按两下的两个键一样，按位置认
      }
      .accessibilityElement(children: .ignore)
      .accessibilityLabel(action.hotKey?.display ?? "")
      .overlay(alignment: .top) {
        PeekingCat(width: Self.catWidth, mood: done ? .happy : .curious, nods: done ? 1 : 0)
          .offset(y: -PeekingCat.edge(width: Self.catWidth))
      }
      .padding(.top, PeekingCat.edge(width: Self.catWidth))
      HStack(spacing: 6) {
        if done {
          Image(systemName: "checkmark.circle.fill")
            .foregroundStyle(Style.brand)
            .transition(reduceMotion ? .opacity : .scale(scale: 0.3).combined(with: .opacity))
        }
        Text(plain: subtitle)
      }
      .font(.system(size: Style.FontSize.title))
      .multilineTextAlignment(.center)
      .padding(.horizontal, 36)
    }
  }
}

/// 大键帽（白底、发丝边，底边厚一点像真的键）：引导第一屏、插件介绍页的图
struct BigKey: View {
  let text: String

  var body: some View {
    let shape = RoundedRectangle(cornerRadius: Style.Radius.panel, style: .continuous)
    Text(text)
      .font(.system(size: Style.FontSize.figure, weight: .medium, design: .rounded))
      .padding(.horizontal, 16)
      .frame(minWidth: 72, minHeight: 72)
      .background(.background, in: shape)
      .overlay(shape.hairlineBorder())
      .background(Style.hairline, in: shape.offset(y: 3))
  }
}

/// 第二屏「还有这几个」：列的是设好的组合；注册失败的那一行下面橙字写原因（按了也不会响）
private struct TryScreen: View {
  let center: HotKeyCenter
  let tried: Set<HotKeyAction>
  @Binding var launchAtLogin: Bool
  @Environment(\.accessibilityReduceMotion) private var reduceMotion

  /// 卡片右上角那只猫多宽
  private static let catWidth: CGFloat = 64

  /// 有默认键的几个功能各挑最常用的一个（七行正好放得下）
  private static let shown: [HotKeyAction] = [
    .clipboard, .launcher, .selectionTranslate, .screenshot, .screenshotTranslate, .screenRecord,
    .noteCapture,
  ]

  var body: some View {
    // 关着的功能的键不注册，按了也不会打勾：不列
    let actions = Self.shown.filter { $0.isActive && $0.hotKey != nil }
    VStack(spacing: 0) {
      if actions.isEmpty {
        // 开着的功能一个键都没设，或一个功能都没开（关于页重看时）
        Heading(
          title: "都准备好了",
          subtitle: Feature.enabled.isEmpty
            ? "以后用得上，到 设置 › 通用 › 功能 里打开"
            : "点菜单栏图标就能用；快捷键到 设置 › 快捷键 里设")
      } else {
        Heading(title: "还有这几个", subtitle: "在任何 App 里按下这些键，对应的功能就会出来")
        RowCard(items: actions) { row($0) }
          // 探头猫趴在这张卡片的右上角（设置焕新 A6）：开心地眯着眼，每打上一个勾点一下头。在卡片外面的那一截不占位置，
          // 画在标题右边的空处
          .overlay(alignment: .topTrailing) {
            PeekingCat(width: Self.catWidth, mood: .happy, nods: tried.count)
              .offset(y: -PeekingCat.edge(width: Self.catWidth))
              .padding(.trailing, 18)
          }
          .padding(.top, 18)
      }
      Group {
        if LaunchAtLogin.isInstalled {
          Toggle("登录时自动打开，开机后快捷键就能用", isOn: $launchAtLogin)
            .toggleStyle(.checkbox)
            .font(.body)
        } else {
          Text("拖进「应用程序」后可在 设置 › 通用 里开启登录时打开")
            .font(.subheadline)
            .foregroundStyle(.secondary)
        }
      }
      .padding(.top, 16)
    }
  }

  private func row(_ action: HotKeyAction) -> some View {
    let done = tried.contains(action)
    return HStack(spacing: 10) {
      KindTile(symbol: action.symbol, color: action.color, size: 24)
      VStack(alignment: .leading, spacing: 1) {
        Text(action.title).fontWeight(.medium)
        if let problem = center.failureMessage(for: action) {
          Text(problem).font(.subheadline).foregroundStyle(Color(nsColor: .systemOrange))
        }
      }
      Spacer(minLength: 8)
      // 键帽贴齐行的右边（和分隔线右端一条线）；按过之后 ✓ 出在键帽左边，平时不留空列（2026-11-27 产品体检 V5）
      if done {
        // 16：和设置里授权状态的 ✓ 一样大（PermissionStatus）
        Image(systemName: "checkmark.circle.fill")
          .font(.system(size: 16, weight: .medium))
          .foregroundStyle(Style.brand)
          .transition(reduceMotion ? .opacity : .scale(scale: 0.3).combined(with: .opacity))
      }
      KeyCombo(action.hotKey?.display ?? "")
    }
    .accessibilityElement(children: .combine)
    .accessibilityValue(done ? "已试过" : "还没按过")
  }
}

/// 报告自己所在的窗口（引导靠它认出自己的 sheet 重新成为 key）
private struct WindowProbe: NSViewRepresentable {
  let found: (NSWindow) -> Void

  func makeNSView(context: Context) -> ProbeView { ProbeView(found: found) }
  func updateNSView(_ view: ProbeView, context: Context) {}

  final class ProbeView: NSView {
    let found: (NSWindow) -> Void

    init(found: @escaping (NSWindow) -> Void) {
      self.found = found
      super.init(frame: .zero)
    }

    required init?(coder: NSCoder) { fatalError("init(coder:) has not been implemented") }

    override func viewDidMoveToWindow() {
      super.viewDidMoveToWindow()
      // 挂进窗口可能发生在 SwiftUI 更新视图的中途：下一轮再改状态
      guard let window else { return }
      Task { found(window) }
    }
  }
}
