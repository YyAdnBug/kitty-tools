// 设置 › 通用「高级…」里「呼出面板时挤压弹开」那一行上面的悬停预览（2026-11-18 设置改版 S10，规格 SPEC §6；原来几页都有，
// 2026-12-18 起各页都改成右边的演示窗格 SettingsDemoPane.swift，这里只剩它）：停在那一行上，一块 120 高的小桌面（外观缩略图那张
// 壁纸 + 顶上 7 pt 的菜单栏）上一块缩小的剪贴板面板一轮一轮地弹出来；没停着时画弹好的样子。
// 规矩：只在那一行被停着时演（.task 跟着，离开就取消、回到静止帧，不另起定时器）；减弱动态效果、设置窗不在前台时不演；
// 改了开关从原来的样子过渡到新的样子（减弱动态效果时整块淡入淡出），演着时改的先看完过渡再从头演；
// 读屏整块藏起来（装饰，行的副标题已经说了效果）；舞台里的一切是摆出来的，不写偏好、不接点击。
// 另有 gatedPreview：功能关着时把一块演示退成灰的（右边窗格也用）。

import SwiftUI

/// 有演示的几行
enum PreviewScene: Hashable {
  /// 呼出面板时挤压弹开（通用 › 高级）
  case squeeze
}

/// 停着的是哪一行：进来马上换，出去 0.3 s 后才回到静止帧（行和行之间滑过不闪）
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
  @Environment(PreviewFocus.self) private var focus: PreviewFocus?
  @Environment(\.accessibilityReduceMotion) private var reduceMotion
  /// 设置窗关了（只是收起来）、退到后台时不演
  @Environment(\.appearsActive) private var appearsActive
  @Environment(\.colorScheme) private var colorScheme
  @AppStorage(Prefs.panelSqueezeEntrance) private var squeeze = false
  /// 演到第几步（静止帧 = 这个场景的最后一步）
  @State private var step = 0
  /// 上一轮在演哪个场景（nil = 没在演）：同一个场景里改了设置先看过渡、再从头演；离开时滑回静止帧
  @State private var played: PreviewScene?

  static let height: CGFloat = 120

  /// 正在演的那一行（减弱动态效果、截图自检、设置窗不在前台时不演）
  private var playing: PreviewScene? {
    staged == nil && !reduceMotion && appearsActive ? focus?.scene : nil
  }

  /// 演什么、照哪些设置演：任何一样变了就从头重演（跟着设置走，SPEC §6.1）
  private struct Play: Hashable {
    let scene: PreviewScene?
    let values: [String]
  }

  private var play: Play { Play(scene: playing, values: ["\(squeeze)"]) }

  var body: some View {
    let shape = RoundedRectangle(cornerRadius: Style.Radius.card, style: .continuous)
    ZStack(alignment: .top) {
      LinearGradient(
        colors: AppearanceThumbnail.wallpaper(dark: colorScheme == .dark), startPoint: .top,
        endPoint: .bottom)
      // 菜单栏
      Color(white: colorScheme == .dark ? 0 : 1, opacity: 0.35).frame(height: 7)
      // 改一项：平时从原来的样子滑到新的样子；减弱动态效果时不挪不落，整块换一份、淡入淡出
      squeezeStage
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

  /// 挤压弹开：上方正中一块缩小的剪贴板面板，开着时从窄一点、矮一点弹到原尺寸（OverlayPanel.squeezeIn），关着时淡入 + 落下
  private var squeezeStage: some View {
    ClipboardPanelSketch()
      .scaleEffect(0.5, anchor: .top)
      .frame(height: Self.height - 14, alignment: .top)
      .scaleEffect(
        x: squeeze && step == 0 ? 0.9 : 1, y: squeeze && step == 0 ? 0.75 : 1, anchor: .top
      )
      .offset(y: !squeeze && step == 0 ? -6 : 0)
      .opacity(step == 0 ? 0 : 1)
      .padding(.top, 12)
  }

  // MARK: 演

  /// 不演时：摆好静止帧（或截图自检要的那一步）
  private func settle() {
    step = staged?.step ?? 1
  }

  /// 停着那一行时一轮一轮地演（弹出来停 1.6 s，再收回去停 0.6 s）；离开时被取消，回到静止帧
  private func run() async {
    guard playing != nil else {
      // 刚才在演：滑回静止帧，不一下子跳（第一次画出来、截图自检照旧直接摆好）
      let back = played != nil
      played = nil
      withAnimation(back ? Style.Motion.settle.animation(reduced: reduceMotion) : nil) { settle() }
      return
    }
    // 演着时改了开关：先让舞台从原来的样子过渡到新的样子，看清了再从头演——马上从头演的话第 0 步把过渡一下子盖掉
    if played != nil {
      try? await Task.sleep(for: .milliseconds(700))
      guard !Task.isCancelled else { return }
    }
    played = playing
    while !Task.isCancelled {
      step = 0
      try? await Task.sleep(for: .milliseconds(400))
      guard !Task.isCancelled else { return }
      // 同 OverlayPanel.squeezeIn：开着是 island 那条弹簧，关着淡入 + 落下
      withAnimation(squeeze ? Style.Motion.island.curve : Style.Curve.squeezeOff) { step = 1 }
      try? await Task.sleep(for: .milliseconds(1600))
      // 被取消的那一轮别再动 step（不然可能盖掉新任务摆好的静止帧）
      guard !Task.isCancelled else { return }
      withAnimation(Style.Curve.squeezeBack) { step = 0 }
      try? await Task.sleep(for: .milliseconds(600))
    }
  }
}

/// 剪贴板面板的示意（线框）：单列 + 一块透镜 + 底栏，拿它演「挤压弹开」
/// （剪贴板页自己的演示 2026-12-18 起是右边窗格里写实的那块，ClipboardPane.swift）
private struct ClipboardPanelSketch: View {

  var body: some View {
    let panel = RoundedRectangle(cornerRadius: 12, style: .continuous)
    VStack(spacing: 0) {
      // 搜索线：放大镜 + 一枚粉色筛选标签 + 占位
      HStack(spacing: 5) {
        Image(systemName: "magnifyingglass").font(.system(size: 9, weight: .semibold))
          .foregroundStyle(.tertiary)
        Capsule().fill(Style.brand.opacity(0.22)).frame(width: 22, height: 8)
        Capsule().fill(.primary.opacity(0.12)).frame(width: 70, height: 5)
        Spacer()
      }
      .padding(.horizontal, 10)
      .frame(height: 22)
      Hairline()
      VStack(spacing: 0) {
        row(tile: .primary.opacity(0.14))
        lens
        row(tile: .primary.opacity(0.14))
        row(tile: Style.Family.clipboard.opacity(0.5))
        Spacer(minLength: 0)
      }
      .padding(4)
      Hairline()
      // 底栏：条数 ｜ 粘贴 [↩] · 操作 ⌘K
      HStack(spacing: 4) {
        Capsule().fill(.primary.opacity(0.12)).frame(width: 22, height: 4)
        Spacer()
        Capsule().fill(.primary.opacity(0.16)).frame(width: 14, height: 4)
        RoundedRectangle(cornerRadius: 2, style: .continuous).fill(Style.brand)
          .frame(width: 9, height: 8)
        Capsule().fill(.primary.opacity(0.16)).frame(width: 18, height: 4)
      }
      .padding(.horizontal, 8)
      .frame(height: 14)
    }
    .frame(width: 240, height: 136)
    .background(.background, in: panel)
    .overlay(panel.hairlineBorder())
    .clipShape(panel)
    .shadow(color: .black.opacity(0.08), radius: 6, y: 2)
    .padding(.vertical, 6)
    .accessibilityHidden(true)
  }

  private func row(tile: some ShapeStyle) -> some View {
    HStack(spacing: 5) {
      RoundedRectangle(cornerRadius: 2.5, style: .continuous).fill(tile).frame(width: 9, height: 9)
      Capsule().fill(.primary.opacity(0.12)).frame(width: 110, height: 4)
      Spacer()
      Capsule().fill(.primary.opacity(0.08)).frame(width: 26, height: 3)
    }
    .padding(.horizontal, 5)
    .frame(height: 14)
  }

  /// 选中行：一块中性高亮，透镜在原地展开成标题 + 元信息
  private var lens: some View {
    VStack(alignment: .leading, spacing: 4) {
      row(tile: Style.Family.url.opacity(0.7))
      VStack(alignment: .leading, spacing: 4) {
        Capsule().fill(.primary.opacity(0.22)).frame(width: 80, height: 5)
        Capsule().fill(.primary.opacity(0.12)).frame(width: 60, height: 4)
      }
      .padding(.leading, 19)
      Capsule().fill(.primary.opacity(0.08)).frame(width: 70, height: 3)
        .padding(.leading, 19)
        .padding(.bottom, 4)
    }
    .background(Style.selectedFill, in: .rect(cornerRadius: 4, style: .continuous))
  }
}
