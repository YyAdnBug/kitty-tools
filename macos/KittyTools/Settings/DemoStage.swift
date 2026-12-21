// 设置里演示共用的几件（2026-12-09 起页头舞台用的那一套；2026-12-18 页头舞台全改成右边的演示窗格 SettingsDemoPane.swift 之后，
// 留下的是「高级…」和详情页里 ⓘ 弹出框的小舞台、行右缩略图和窗格画面借用的）：
// 一句「怎么做 → 会怎样」（Text.demoCaption）、弹出框里一步步演时的停顿（Demo.pause）、一根手指、一小块屏幕（DemoDesk）、
// 键帽、指针、亮度 / 音量条。一切是摆出来的：不读触控板、不发键、不写偏好。
// Transaction.instant（一下子摆好、不动画）全 App 都在用，也放在这里。

import SwiftUI

extension Transaction {
  /// 一下子摆好、不动画（连 .animation(_:value:) 也不动）：静止帧、每一轮开头
  static var instant: Transaction {
    var transaction = Transaction()
    transaction.disablesAnimations = true
    return transaction
  }
}

/// 一句「手势 → 做什么」；没设的写成灰字「手势 · 还没设 / 关着」
extension Text {
  static func demoCaption(_ title: String, result: String?, unset: DemoUnset = .notSet) -> Text {
    if let result { return Text("\(title) → \(result)").foregroundStyle(.primary) }
    return switch unset {
    case .notSet: Text("\(title) · 还没设").foregroundStyle(.secondary)
    case .off: Text("\(title) · 关着").foregroundStyle(.secondary)
    }
  }
}

/// 没设的那一行字怎么说：手势「还没设」，有开关的（边、角、捏合）「关着」
enum DemoUnset { case notSet, off }

/// 弹出框里的小舞台一步步演时共用的
enum Demo {
  /// 停一会儿；被取消了（弹出框关了、换了设置）返回 false，调用方别再动画面（不然可能盖掉新任务摆好的）
  static func pause(_ milliseconds: Int) async -> Bool {
    try? await Task.sleep(for: .milliseconds(milliseconds))
    return !Task.isCancelled
  }
}

/// 一根手指：落在触控板上的圆点，起作用的那一下（hot）换成强调色；fill / line 是手指本身的颜色（窗格里的手指也用）
struct DemoFinger: View {
  var hot = false

  static let diameter: CGFloat = 11

  var body: some View {
    Circle()
      .fill(hot ? Style.brand : Self.fill)
      .overlay(Circle().strokeBorder(hot ? .white : Self.line, lineWidth: 1))
      .animation(Style.Curve.fadeIn, value: hot)
      .frame(width: Self.diameter, height: Self.diameter)
  }

  static let fill = Style.dynamic(
    light: NSColor(red: 0.83, green: 0.84, blue: 0.86, alpha: 1),
    dark: NSColor(red: 0.55, green: 0.56, blue: 0.60, alpha: 1))
  static let line = Style.dynamic(
    light: NSColor(red: 0.55, green: 0.57, blue: 0.61, alpha: 1),
    dark: NSColor(red: 0.77, green: 0.78, blue: 0.81, alpha: 1))
}

/// 一小块屏幕：壁纸、菜单栏、一扇摆着的窗口；内容按这块屏幕的大小摆
struct DemoDesk<Content: View>: View {
  /// 摆着的那扇窗口（0 = 不画）
  var window: Double = 1
  /// 菜单栏多高（菜单栏收纳的演示画得下图标）
  var menuBar: CGFloat = 7
  @ViewBuilder let content: (CGSize) -> Content
  @Environment(\.colorScheme) private var colorScheme

  var body: some View {
    ZStack(alignment: .topLeading) {
      LinearGradient(
        colors: AppearanceThumbnail.wallpaper(dark: colorScheme == .dark), startPoint: .top,
        endPoint: .bottom)
      Color(white: colorScheme == .dark ? 0 : 1, opacity: 0.35).frame(height: menuBar)
      ThumbnailBlock(radius: 4).frame(width: 150, height: 58)
        .offset(x: 16, y: 18)
        .opacity(window)
      GeometryReader { proxy in content(proxy.size) }
    }
  }
}

/// 一个键帽（ⓘ 里的组合键、录音的快捷键、刘海岛窗格里的键）：按下去沉一点、变暗；lit = 起作用的那一下填强调色。
/// 字和大小由 label 自己定（键帽的底、边、沉下去在这里）
struct DemoKey<Label: View>: View {
  var held = false
  var lit = false
  @ViewBuilder let label: Label

  var body: some View {
    let shape = RoundedRectangle(cornerRadius: 6, style: .continuous)
    label
      .foregroundStyle(lit ? Style.onBrand : .primary)
      .background(
        shape
          .fill(
            lit
              ? Style.brand
              : Color(nsColor: held ? .unemphasizedSelectedContentBackgroundColor : .controlColor)
          )
          .shadow(color: .black.opacity(held ? 0 : 0.25), radius: 0, y: 1.5)
      )
      .overlay(shape.strokeBorder(Color(nsColor: .tertiaryLabelColor), lineWidth: 0.5))
      .offset(y: held ? 1.5 : 0)
      .animation(Style.Motion.snap.curve, value: held)
      .animation(Style.Curve.fadeIn, value: lit)
  }
}

/// 屏幕上的指针（系统的箭头）
struct DemoPointer: View {
  var body: some View {
    Image(systemName: "cursorarrow")
      .font(.system(size: 11))
      .foregroundStyle(.black)
      .shadow(color: .white, radius: 0.5)
  }
}

/// 亮度 / 音量那一条（同刘海岛上的）：黑底胶囊，左边符号、右边一格格涨的条
struct DemoLevel: View {
  let effect: EdgeEffect
  let level: Double

  var body: some View {
    HStack(spacing: 7) {
      Image(systemName: effect == .brightness ? "sun.max.fill" : "speaker.wave.2.fill")
        .font(.system(size: 9, weight: .semibold))
        .frame(width: 14)
      GeometryReader { bar in
        Capsule().fill(.white.opacity(0.25))
          .overlay(alignment: .leading) {
            Capsule().fill(.white).frame(width: bar.size.width * min(1, level))
          }
      }
      .frame(height: 4)
    }
    .foregroundStyle(.white)
    .padding(.horizontal, 10)
    .frame(width: 150, height: 22)
    .background(.black, in: Capsule())
  }
}

/// 舞台上的指针（截图、录制的 ⓘ 演示用）
struct StageCursor: View {
  var body: some View {
    ThumbnailCursor().scaleEffect(1.6, anchor: .topLeading).frame(width: 10, height: 14)
  }
}
