// 设置 › 截图「高级…」里行尾 ⓘ 的小舞台（2026-12-17「设置的演示」第 4 批，mac-whisker/settings.md「设置的演示」）：存成 JPG、
// 按 1 倍存（并排比 + 文件大小条）、延时截图倒数、叫出晾衣绳前停多久、钉图上的字可以直接选、空闲时释放识字模型；和识字、
// 窗口截图带阴影两行右边的缩略图（ThumbnailRow 那套画法）。外面和两个子页的行 2026-12-18 起在右边的演示窗格里
// （ScreenshotPane.swift / ScreenshotSubpagePane.swift），开头两样（读偏好里存的快捷键、快速保存的文件夹叫什么）窗格也借用。
// 一切是摆出来的：不截屏、不读剪贴板、不写偏好；每一段读它那一行的偏好，改了当场变。

import SwiftUI

/// 偏好里存的快捷键（截图时的键、全局快捷键同一种存法）：没存过 = 默认，空数据 = 清除了
extension HotKey {
  static func stored(_ data: Data?, fallback: HotKey?) -> HotKey? {
    guard let data else { return fallback }
    return try? JSONDecoder().decode(HotKey.self, from: data)
  }
}

/// 快速保存的文件夹叫什么（选过的那个在访达里的名字；没选过 = nil，跟随系统截屏的位置）：不碰那个文件夹，同 SaveDirectoryRow
enum SaveFolderName {
  static func of(directory: String?, name: String?) -> String? {
    guard let directory else { return nil }
    return name ?? (directory as NSString).lastPathComponent
  }
}

// MARK: 舞台上的小件

/// 一张截图：一块渐变（同截完图放哪的卡片），可以带几道白字
struct DemoShotFace: View {
  var radius: CGFloat = 3
  var lines = false

  var body: some View {
    let shape = RoundedRectangle(cornerRadius: radius, style: .continuous)
    LinearGradient(colors: [.pink, .orange], startPoint: .topLeading, endPoint: .bottomTrailing)
      .overlay(alignment: .topLeading) {
        if lines {
          VStack(alignment: .leading, spacing: 3) {
            Capsule().fill(.white.opacity(0.95)).frame(width: 18, height: 2.5)
            Capsule().fill(.white.opacity(0.75)).frame(width: 12, height: 2.5)
          }
          .padding(5)
        }
      }
      .clipShape(shape)
      .shotCard(shape)
  }
}

/// 菜单栏上认的那一段（叫出晾衣绳停在哪）：刘海占菜单栏的哪一截、指针停在哪
private enum MenuBarZoneSketch {
  /// 刘海占菜单栏的哪一截（几分之几）
  static let notch: ClosedRange<CGFloat> = 0.44...0.56

  /// 指针停在哪（几分之几）：认的那一段里（舞台取位置的闭包是 @Sendable，纯函数 nonisolated）
  nonisolated static func hover(_ zone: Prefs.ClotheslineReveal) -> CGFloat {
    switch zone {
    case .left, .off: 0.3
    case .right, .whole: 0.72
    }
  }
}

/// 晾衣绳：一根静止的悬链线，三个品牌色夹子各夹一张截图（不跑物理）
struct ClotheslineSketch: View {
  let width: CGFloat
  private static let sag: CGFloat = 8

  var body: some View {
    ZStack(alignment: .topLeading) {
      RopeShape(sag: Self.sag)
        .stroke(Color.primary.opacity(0.55), lineWidth: 1)
        .frame(width: width, height: 2 * Self.sag)
      ForEach([0.25, 0.5, 0.75].indices, id: \.self) { index in
        let fraction = [0.25, 0.5, 0.75][index]
        let y = 2 * Self.sag * 2 * fraction * (1 - fraction)
        VStack(spacing: -1) {
          Capsule(style: .circular).fill(Style.brand).frame(width: 3, height: 6)
          DemoShotFace(radius: 2, lines: true).frame(width: 34, height: 22)
            .rotationEffect(.degrees([-4.0, 2, 5][index]), anchor: .top)
        }
        .offset(x: width * fraction - 17, y: y - 2)
      }
    }
    .frame(width: width, height: 2 * Self.sag + 26, alignment: .topLeading)
  }
}

/// 绳子：两端一样高、中间垂下 sag 的二次曲线
nonisolated private struct RopeShape: Shape {
  let sag: CGFloat

  func path(in rect: CGRect) -> Path {
    Path { path in
      path.move(to: CGPoint(x: rect.minX, y: rect.minY))
      path.addQuadCurve(
        to: CGPoint(x: rect.maxX, y: rect.minY),
        control: CGPoint(x: rect.midX, y: rect.minY + 2 * sag))
    }
  }
}

// MARK: 缩略图（ThumbnailRow 里的）

/// 识字：拷贝全部文字（整段都选上）/ 在图上选字（只选中一句，指针拖着）
struct PicksTextThumbnail: View {
  let picks: Bool
  private static let widths: [CGFloat] = [30, 36, 22]

  var body: some View {
    ThumbnailDesk {
      ThumbnailBlock().frame(width: 46, height: 30).offset(x: 13, y: 10)
      VStack(alignment: .leading, spacing: 4) {
        ForEach(Self.widths.indices, id: \.self) { index in
          let lit = !picks || index == 1
          Capsule().fill(Color(white: 0.3)).frame(width: Self.widths[index], height: 2.5)
            .padding(.horizontal, 1.5)
            .padding(.vertical, 1)
            .background(
              RoundedRectangle(cornerRadius: 1, style: .continuous)
                .fill(Style.brand.opacity(lit ? 0.4 : 0)))
        }
      }
      .offset(x: 17, y: 14)
      if picks {
        ThumbnailCursor().offset(x: 54, y: 24)
      }
    }
  }
}

/// 窗口截图带阴影：截出来的图（虚线）比窗口大一圈、带阴影和透明边 / 和窗口一样大、直角裁下
struct WindowShadowThumbnail: View {
  let shadow: Bool

  var body: some View {
    ThumbnailDesk {
      ThumbnailBlock(radius: shadow ? 4 : 1)
        .shadow(color: .black.opacity(shadow ? 0.45 : 0), radius: 4, y: 2)
        .frame(width: 36, height: 22)
        .offset(x: 18, y: 13)
      RoundedRectangle(cornerRadius: 1.5, style: .continuous)
        .strokeBorder(
          Color.white.opacity(0.95), style: StrokeStyle(lineWidth: 0.8, dash: [2, 1.5])
        )
        .frame(width: shadow ? 52 : 38, height: shadow ? 36 : 24)
        .offset(x: shadow ? 10 : 17, y: shadow ? 7 : 12)
    }
  }
}

// MARK: ⓘ 弹出框里的（「高级…」）

/// 透明的地方：灰白相间的小格子（存成 PNG 时截图四角透明）
nonisolated private struct CheckerShape: Shape {
  var cell: CGFloat = 3

  func path(in rect: CGRect) -> Path {
    var path = Path()
    let columns = Int((rect.width / cell).rounded(.up))
    let rows = Int((rect.height / cell).rounded(.up))
    for row in 0..<rows {
      for column in 0..<columns where (row + column) % 2 == 0 {
        path.addRect(
          CGRect(
            x: rect.minX + CGFloat(column) * cell, y: rect.minY + CGFloat(row) * cell, width: cell,
            height: cell))
      }
    }
    return path
  }
}

/// 存成 JPG：左边 PNG（四角透明、文件大），右边 JPG（透明处铺白、文件小）；选着的那一边亮
struct ShotFormatDemo: View {
  let jpeg: Bool
  var staged: Int? = nil

  var body: some View {
    DemoStepper(last: 1, staged: staged) { step in
      let caption: Text =
        jpeg
        ? .demoCaption(String(localized: "存成 JPG"), result: String(localized: "文件小，透明处铺白"))
        : .demoCaption(String(localized: "存成 PNG"), result: String(localized: "四角透明，文件大一些"))
      StagePlainCanvas(caption: caption) {
        DemoCompareFrame(
          selected: jpeg ? .right : .left, leftMeter: step >= 1 ? 0.85 : 0.05,
          rightMeter: step >= 1 ? 0.32 : 0.05
        ) {
          sample(transparent: true)
        } right: {
          sample(transparent: false)
        }
      }
    }
  }

  private func sample(transparent: Bool) -> some View {
    ZStack {
      if transparent {
        Color.white
        CheckerShape().fill(Color(white: 0.82))
      } else {
        Color.white
      }
      LinearGradient(colors: [.pink, .orange], startPoint: .topLeading, endPoint: .bottomTrailing)
        .clipShape(RoundedRectangle(cornerRadius: 13, style: .continuous))
    }
    .frame(width: 66, height: 38)
    .overlay(Rectangle().strokeBorder(Color.secondary.opacity(0.35), lineWidth: 0.5))
  }
}

/// Retina 屏按 1 倍大小存：左边原样（字清楚、文件大），右边长宽减半（小一圈、字略糊、文件小）
struct ShotScaleDemo: View {
  let oneX: Bool
  var staged: Int? = nil

  var body: some View {
    DemoStepper(last: 1, staged: staged) { step in
      let caption: Text =
        oneX
        ? .demoCaption(String(localized: "按 1 倍存"), result: String(localized: "长宽减半，文件小"))
        : .demoCaption(String(localized: "按原样存"), result: String(localized: "清楚，文件大"))
      StagePlainCanvas(caption: caption) {
        DemoCompareFrame(
          selected: oneX ? .right : .left, leftMeter: step >= 1 ? 0.85 : 0.05,
          rightMeter: step >= 1 ? 0.25 : 0.05
        ) {
          SharpnessSample(scale: 1)
        } right: {
          SharpnessSample(scale: 0.5, soft: true)
        }
      }
    }
  }
}

/// 一块有几行字、一个圆的小图（比清楚不清楚用）；scale = 按多大画，soft = 画糊的那一版（字粗、淡、边缘化开——不用 .blur：
/// 屏外截图画不出模糊滤镜，那样两边看着一样）
struct SharpnessSample: View {
  var scale: CGFloat = 1
  var soft = false

  var body: some View {
    let line = soft ? 2.2 : 1.0
    HStack(alignment: .top, spacing: 6 * scale) {
      Circle()
        .fill(
          soft
            ? AnyShapeStyle(
              RadialGradient(
                colors: [Style.brand, Style.brand.opacity(0)], center: .center,
                startRadius: 2 * scale, endRadius: 7.5 * scale))
            : AnyShapeStyle(Style.brand)
        )
        .frame(width: (soft ? 15 : 12) * scale, height: (soft ? 15 : 12) * scale)
        .padding((soft ? -1.5 : 0) * scale)
      VStack(alignment: .leading, spacing: 4 * scale) {
        Capsule().fill(.black.opacity(soft ? 0.3 : 0.7))
          .frame(width: 34 * scale, height: 2 * scale * line)
        Capsule().fill(.black.opacity(soft ? 0.2 : 0.45))
          .frame(width: 26 * scale, height: 1.5 * scale * line)
        Capsule().fill(.black.opacity(soft ? 0.2 : 0.45))
          .frame(width: 30 * scale, height: 1.5 * scale * line)
      }
    }
    .padding(6 * scale)
    .frame(width: 64 * scale, height: 36 * scale, alignment: .topLeading)
    .background(Color.white, in: RoundedRectangle(cornerRadius: 3 * scale, style: .continuous))
    .overlay(
      RoundedRectangle(cornerRadius: 3 * scale, style: .continuous)
        .strokeBorder(Color.secondary.opacity(0.35), lineWidth: 0.5))
  }
}

/// 延时截图倒数：一扇窗口里开着一个菜单，右边一圈倒数；数完冻结屏幕、开始框选，菜单照样在
struct ShotDelayDemo: View {
  let seconds: Int
  var staged: Int? = nil

  /// 每一步停多久（毫秒）：倒数一格一格走，框好了停久一点
  private static func pause(after step: Int) -> Int { step == 3 ? 1600 : 900 }

  var body: some View {
    DemoStepper(last: 3, delay: Self.pause, staged: staged) { step in
      let remaining = [seconds, (seconds * 2 + 2) / 3, (seconds + 2) / 3, 0][min(step, 3)]
      StagePlainCanvas(
        caption: .demoCaption(
          String(localized: "数完 \(seconds) 秒"), result: String(localized: "冻结屏幕，菜单也截得到"))
      ) {
        HStack(spacing: 22) {
          // 开着的菜单：四行，第二行选中
          VStack(alignment: .leading, spacing: 2) {
            ForEach(0..<4, id: \.self) { row in
              Capsule().fill(row == 1 ? Style.onBrand : .primary.opacity(0.35))
                .frame(width: row == 1 ? 40 : 34, height: 2.5)
                .padding(.horizontal, 6)
                .frame(width: 62, height: 10, alignment: .leading)
                .background(
                  RoundedRectangle(cornerRadius: 2.5, style: .continuous)
                    .fill(Style.brand.opacity(row == 1 ? 1 : 0)))
            }
          }
          .padding(4)
          .background(.regularMaterial, in: RoundedRectangle(cornerRadius: 5, style: .continuous))
          .shadow(color: .black.opacity(0.2), radius: 3, y: 1)
          .padding(4)
          .overlay {
            Rectangle().strokeBorder(Style.brand, lineWidth: 1).opacity(step >= 3 ? 1 : 0)
          }
          ZStack {
            Circle().stroke(Color.primary.opacity(0.12), lineWidth: 3)
            Circle().trim(from: 0, to: CGFloat(step) / 3)
              .stroke(Style.brand, style: StrokeStyle(lineWidth: 3, lineCap: .round))
              .rotationEffect(.degrees(-90))
            if remaining > 0 {
              Text(verbatim: "\(remaining)")
                .font(.system(size: 15, weight: .semibold, design: .rounded).monospacedDigit())
                .contentTransition(.opacity)  // 不用 numericText：演示循环播，字形缓存只涨不回（Whisker §8）
            } else {
              Image(systemName: "viewfinder")
                .font(.system(size: 14, weight: .semibold))
                .foregroundStyle(Style.brand)
            }
          }
          .frame(width: 38, height: 38)
        }
      }
    }
  }
}

/// 叫出晾衣绳前停多久：指针停在菜单栏正中，一圈走满（停的那么久）绳子才滑下来；用不上时只停着、不出来
struct ClotheslineDelayDemo: View {
  let delay: Double
  /// 选了晾衣绳、也没选「不用悬停」（不然这一行是灰的）
  let enabled: Bool
  /// 「叫出晾衣绳」选的那一段：菜单栏上亮哪截、指针停在哪
  var zone = Prefs.ClotheslineReveal.left
  var staged: Int? = nil

  /// 每一步停多久（毫秒）：指针停到菜单栏后照设置等那么久（多 0.3 s 看清那一圈走满）
  private func pause(after step: Int) -> Int {
    switch step {
    case 1: Int(delay * 1000) + 300
    case 3: 1600
    default: 900
    }
  }

  var body: some View {
    DemoStepper(last: 3, delay: pause, staged: staged) { step in
      let caption: Text =
        enabled
        ? .demoCaption(
          String(localized: "停住 \(delay.formatted()) 秒"), result: String(localized: "晾衣绳滑下来"))
        : .demoCaption(String(localized: "叫出晾衣绳"), result: nil, unset: .off)
      StagePlainCanvas(caption: caption) {
        ZStack(alignment: .top) {
          // 菜单栏：亮出认的那一段，正中是刘海
          Rectangle().fill(.primary.opacity(0.08)).frame(height: 9)
          GeometryReader { proxy in
            let width = proxy.size.width
            let notch = MenuBarZoneSketch.notch
            let (start, end): (CGFloat, CGFloat) =
              switch zone {
              case .left, .off: (0, width * notch.lowerBound)
              case .right: (width * notch.upperBound, width)
              case .whole: (0, width)
              }
            Rectangle().fill(Style.brand.opacity(enabled ? 0.35 : 0))
              .frame(width: end - start, height: 9).offset(x: start)
            UnevenRoundedRectangle(
              bottomLeadingRadius: 2, bottomTrailingRadius: 2, style: .continuous
            )
            .fill(.black)
            .frame(width: width * (notch.upperBound - notch.lowerBound), height: 9)
            .offset(x: width * notch.lowerBound)
          }
          .frame(height: 9)
          if enabled, step >= 3 {
            ClotheslineSketch(width: 200)
              .padding(.top, 10)
              .transition(.move(edge: .top).combined(with: .opacity))
          }
          // 指针和它旁边那一圈（停够了就走满）
          HStack(alignment: .top, spacing: 3) {
            StageCursor()
            Circle().trim(from: 0, to: enabled && step >= 2 ? 1 : 0)
              .stroke(Style.brand, style: StrokeStyle(lineWidth: 2, lineCap: .round))
              .rotationEffect(.degrees(-90))
              .frame(width: 10, height: 10)
              .opacity(enabled && step >= 1 && step < 3 ? 1 : 0)
          }
          .offset(x: 6, y: step == 0 ? 40 : 2)
          .frame(maxWidth: .infinity, alignment: .leading)
          .padding(.leading, 230 * MenuBarZoneSketch.hover(zone))
        }
        // 菜单栏贴着顶：绳子没出来时也不往中间跑
        .frame(maxWidth: .infinity, maxHeight: .infinity, alignment: .top)
        .clipped()
      }
    }
  }
}

/// 钉图上的字可以直接选：开着时在钉图上拖是选字、⌘C 拷贝；关着时拖是挪动钉图
struct PinTextDemo: View {
  let on: Bool
  var staged: Int? = nil

  var body: some View {
    DemoStepper(last: 2, staged: staged) { step in
      let caption: Text =
        on
        ? .demoCaption(String(localized: "在钉图上拖"), result: String(localized: "选中文字，⌘C 拷贝"))
        : .demoCaption(String(localized: "在钉图上拖"), result: String(localized: "挪动钉图"))
      let moved = !on && step >= 1
      StagePlainCanvas(caption: caption) {
        HStack(spacing: 16) {
          ZStack(alignment: .topLeading) {
            VStack(alignment: .leading, spacing: 6) {
              ForEach([58.0, 70, 44].indices, id: \.self) { index in
                Capsule().fill(.black.opacity(0.55)).frame(width: [58.0, 70, 44][index], height: 3)
                  .padding(.horizontal, 2)
                  .padding(.vertical, 1.5)
                  .background(
                    RoundedRectangle(cornerRadius: 1.5, style: .continuous)
                      .fill(Style.brand.opacity(on && step >= 1 && index < 2 ? 0.4 : 0)))
              }
            }
            .padding(10)
            .frame(width: 100, height: 56, alignment: .topLeading)
            .background(Color.white, in: RoundedRectangle(cornerRadius: 4, style: .continuous))
            .shotCard(RoundedRectangle(cornerRadius: 4, style: .continuous))
            StageCursor().offset(x: step >= 1 && on ? 80 : 12, y: step >= 1 && on ? 22 : 8)
          }
          .offset(x: moved ? 26 : 0, y: moved ? 4 : 0)
          if on {
            DemoKeyCombo(keys: ["⌘", "C"], held: step >= 2, lit: step >= 2)
              .scaleEffect(0.85)
          }
        }
      }
    }
  }
}

/// 空闲时释放识字模型：面板收起、过两分钟，内存条缩下去（关着时一直这么高）
struct ReleaseOCRDemo: View {
  let on: Bool
  var staged: Int? = nil

  var body: some View {
    DemoStepper(last: 2, staged: staged) { step in
      let caption: Text =
        on
        ? .demoCaption(String(localized: "收起两分钟后"), result: String(localized: "释放识字模型"))
        : .demoCaption(String(localized: "空闲时"), result: String(localized: "模型留着，识字快一点"))
      let fill = on && step >= 2 ? 0.18 : 0.72
      StagePlainCanvas(caption: caption) {
        HStack(spacing: 14) {
          Image(systemName: "text.viewfinder")
            .font(.system(size: 18, weight: .medium))
            .foregroundStyle(step >= 1 ? AnyShapeStyle(.tertiary) : AnyShapeStyle(Style.brand))
          Image(systemName: "timer")
            .font(.system(size: 14, weight: .semibold))
            .foregroundStyle(step >= 1 ? AnyShapeStyle(Style.brand) : AnyShapeStyle(.tertiary))
          HStack(spacing: 6) {
            Image(systemName: "memorychip")
              .font(.system(size: 14))
              .foregroundStyle(.secondary)
            Capsule().fill(Color.primary.opacity(0.1))
              .frame(width: 110, height: 12)
              .overlay(alignment: .leading) {
                Capsule().fill(on && step >= 2 ? Style.brand : Color.secondary.opacity(0.6))
                  .frame(width: 110 * fill, height: 12)
              }
              .animation(Style.Motion.glide.curve, value: fill)
          }
        }
      }
    }
  }
}
