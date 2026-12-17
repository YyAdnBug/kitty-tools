// 设置 › 关于里更新那三个勾选框下面的演示（2026-12-17「设置的演示」第 6 批，mac-whisker/settings.md「设置的演示」）：
// 自动检查更新（每天自己查一次，有新版本时刘海岛上说一声）、在后台下载新版本退出时安装（下载条走满、按 ⌘Q 退出，程序坞里的图标换新）、
// 抢先体验（还没正式发布的版本也收：左边两张版本卡，预发布那张关着时划掉）。停在哪个勾选框上演哪一段，拨了演一遍；关着的照样演、字是灰的。
// 一切是摆出来的：不联网、不读更新状态、不写偏好。舞台外框、小屏幕见 DemoStage.swift。

import SwiftUI

enum AboutDemoScene: Hashable {
  case autoCheck, installOnQuit, earlyAccess
}

typealias AboutDemoFocus = DemoFocus<AboutDemoScene>

/// 舞台此刻的样子
struct AboutDemoFrame: Equatable {
  /// 查到新版本了（刘海岛上说一声）
  var found = false
  /// 下载走了多少（0 … 1）
  var progress = 0.0
  /// 按着 ⌘Q 退出
  var quit = false
  /// 换成新版了：图标闪一下、带星
  var updated = false

  static func still(_ scene: AboutDemoScene) -> Self {
    switch scene {
    case .autoCheck, .earlyAccess: Self(found: true)
    case .installOnQuit: Self(found: true, progress: 1, quit: true, updated: true)
    }
  }
}

struct AboutDemo: View {
  /// 截图自检：摆一段的某一样（不演）
  let staged: (scene: AboutDemoScene, frame: AboutDemoFrame)?
  @Environment(AboutDemoFocus.self) private var focus: AboutDemoFocus?
  @Environment(\.accessibilityReduceMotion) private var reduceMotion
  @Environment(\.appearsActive) private var appearsActive
  @AppStorage(Prefs.updateAutoCheck) private var autoCheck = true
  @AppStorage(Prefs.updateInstallOnQuit) private var installOnQuit = true
  @AppStorage(Prefs.updateEarlyAccess) private var earlyAccess = false
  @State private var shown: AboutDemoScene
  @State private var frame: AboutDemoFrame

  init(staged: (scene: AboutDemoScene, frame: AboutDemoFrame)? = nil) {
    self.staged = staged
    _shown = State(initialValue: staged?.scene ?? .autoCheck)
    _frame = State(initialValue: staged?.frame ?? .still(.autoCheck))
  }

  private var play: AboutDemoFocus.Play {
    let values = ["\(autoCheck)", "\(installOnQuit)", "\(earlyAccess)"]
    if let staged {
      return .init(
        scenes: [staged.scene], loops: false, token: nil, values: values, animates: false)
    }
    return focus?.now(rest: .autoCheck, values: values, canAnimate: !reduceMotion && appearsActive)
      ?? .init(scenes: [.autoCheck], loops: false, token: nil, values: values, animates: false)
  }

  /// 这一段说的那个开关开着没有
  private var isOn: Bool {
    switch shown {
    case .autoCheck: autoCheck
    case .installOnQuit: installOnQuit
    case .earlyAccess: earlyAccess
    }
  }

  var body: some View {
    DemoStage(caption: caption) {
      device
    } screen: {
      DemoDesk { size in screen(size) }
    }
    .task(id: play) {
      await AboutDemoFocus.run(
        play, focus: focus,
        still: { scene in
          withTransaction(.instant) {
            shown = scene
            frame = staged?.frame ?? .still(scene)
          }
        },
        cycle: { scene in await cycle(scene) })
    }
  }

  private var caption: Text {
    switch shown {
    case .autoCheck:
      .demoCaption(
        String(localized: "每天自己查一次"), result: isOn ? String(localized: "有新版本时说一声") : nil,
        unset: .off)
    case .installOnQuit:
      .demoCaption(
        String(localized: "在后台下好新版本"), result: isOn ? String(localized: "退出时换成新版") : nil,
        unset: .off)
    case .earlyAccess:
      .demoCaption(
        String(localized: "还没正式发布的版本"), result: isOn ? String(localized: "也先收到") : nil,
        unset: .off)
    }
  }

  // MARK: 左边

  @ViewBuilder private var device: some View {
    switch shown {
    case .autoCheck:
      appIcon(size: 46)
        .overlay(alignment: .bottomTrailing) {
          badge(
            frame.found && isOn ? "arrow.down.circle.fill" : "arrow.triangle.2.circlepath",
            lit: frame.found && isOn)
        }
    case .installOnQuit:
      HStack(spacing: 14) {
        VStack(spacing: 8) {
          appIcon(size: 40)
          // 下载条：开着才走
          Capsule().fill(Color.primary.opacity(0.1))
            .overlay(alignment: .leading) {
              GeometryReader { bar in
                Capsule().fill(Style.brand).frame(width: bar.size.width * frame.progress)
              }
            }
            .frame(width: 56, height: 5)
            .animation(
              frame.progress > 0 ? Style.Curve.keyHold(seconds: Self.download) : nil,
              value: frame.progress)
        }
        DemoKeyCombo(keys: ["⌘", "Q"], held: frame.quit, lit: frame.quit)
      }
    case .earlyAccess:
      HStack(spacing: 10) {
        release("tag.fill", lit: true)
        release("testtube.2", lit: isOn)
          .overlay {
            if !isOn {
              Image(systemName: "line.diagonal").font(.system(size: 30, weight: .light))
                .foregroundStyle(.secondary)
            }
          }
      }
    }
  }

  private func appIcon(size: CGFloat) -> some View {
    Image(nsImage: NSApp.applicationIconImage).resizable().frame(width: size, height: size)
  }

  private func badge(_ symbol: String, lit: Bool) -> some View {
    Image(systemName: symbol)
      .font(.system(size: 13, weight: .semibold))
      .foregroundStyle(lit ? Style.brand : .secondary)
      .background(Circle().fill(Color(nsColor: .controlBackgroundColor)).padding(-1))
      .offset(x: 4, y: 4)
      .contentTransition(.symbolEffect(.replace))
  }

  /// 一张版本卡：上面一个符号（正式版的标签、预发布的试管），下面两行
  private func release(_ symbol: String, lit: Bool) -> some View {
    VStack(spacing: 5) {
      Image(systemName: symbol).font(.system(size: 14, weight: .medium))
        .foregroundStyle(lit ? Style.brand : .secondary)
      Capsule().fill(Color.primary.opacity(0.25)).frame(width: 22, height: 3)
      Capsule().fill(Color.primary.opacity(0.15)).frame(width: 16, height: 3)
    }
    .frame(width: 48, height: 58)
    .background(
      Color.primary.opacity(0.04), in: RoundedRectangle(cornerRadius: 7, style: .continuous)
    )
    .overlay(
      RoundedRectangle(cornerRadius: 7, style: .continuous)
        .strokeBorder(
          lit ? Style.brand.opacity(0.7) : Color(nsColor: .tertiaryLabelColor), lineWidth: 1)
    )
    .opacity(lit ? 1 : 0.55)
  }

  // MARK: 小屏幕

  /// 刘海岛上那一句（查到 / 下好了）；装新版那一段另画底下的程序坞
  private func screen(_ size: CGSize) -> some View {
    let island = islandSymbol
    return ZStack(alignment: .topLeading) {
      if let island {
        HStack(spacing: 6) {
          Image(systemName: island).font(.system(size: 10, weight: .semibold))
            .foregroundStyle(Style.brand)
          VStack(alignment: .leading, spacing: 3) {
            Capsule().fill(.white.opacity(0.85)).frame(width: 46, height: 3)
            Capsule().fill(.white.opacity(0.45)).frame(width: 32, height: 3)
          }
          Spacer(minLength: 0)
        }
        .padding(.horizontal, 9)
        .frame(width: 108, height: 24)
        .background(.black, in: Capsule())
        .transition(.opacity.combined(with: .scale(scale: 0.8, anchor: .top)))
        .position(x: size.width / 2, y: 22)
      }
      if shown == .installOnQuit { dock(size) }
    }
    .frame(width: size.width, height: size.height, alignment: .topLeading)
    .animation(Style.Motion.pop.curve, value: frame)
  }

  /// 刘海岛上画什么（nil = 不出）：查到新版本、下好了等退出、查到的是预发布
  private var islandSymbol: String? {
    guard frame.found, isOn else { return nil }
    switch shown {
    case .autoCheck: return "arrow.down.circle.fill"
    case .installOnQuit: return frame.progress >= 1 && !frame.quit ? "checkmark.circle.fill" : nil
    case .earlyAccess: return "testtube.2"
    }
  }

  /// 底下一条程序坞：最后一个是 Kitty，换成新版那一下闪一圈、带星
  private func dock(_ size: CGSize) -> some View {
    let updated = frame.updated && isOn
    return HStack(spacing: 5) {
      ForEach([Style.Family.clipboard, Style.Family.translate, Style.Family.notes], id: \.self) {
        RoundedRectangle(cornerRadius: 4, style: .continuous).fill($0.opacity(0.8))
          .frame(width: 18, height: 18)
      }
      appIcon(size: 20)
        .opacity(frame.quit && !updated ? 0.4 : 1)
        .overlay {
          RoundedRectangle(cornerRadius: 6, style: .continuous).strokeBorder(
            Style.brand, lineWidth: 1.5
          )
          .padding(-2)
          .opacity(updated ? 1 : 0)
        }
        .overlay(alignment: .topTrailing) {
          Image(systemName: "sparkles").font(.system(size: 8, weight: .bold))
            .foregroundStyle(Style.brand)
            .offset(x: 5, y: -6)
            .opacity(updated ? 1 : 0)
        }
        .scaleEffect(updated ? 1.12 : 1)
    }
    .padding(5)
    .background(
      Color.white.opacity(0.35), in: RoundedRectangle(cornerRadius: 8, style: .continuous)
    )
    .position(x: size.width / 2, y: size.height - 18)
  }

  // MARK: 演

  /// 下载条走满要多久（缩短的）
  private static let download = 1.4

  private func cycle(_ scene: AboutDemoScene) async {
    let pause = AboutDemoFocus.pause
    withTransaction(.instant) {
      shown = scene
      frame = AboutDemoFrame(found: scene == .installOnQuit)
    }
    guard await pause(700) else { return }
    switch scene {
    case .autoCheck, .earlyAccess:
      frame.found = true
      guard await pause(1800) else { return }
    case .installOnQuit:
      if installOnQuit {
        frame.progress = 1
        guard await pause(Int(Self.download * 1000) + 600) else { return }
      }
      frame.quit = true
      guard await pause(500) else { return }
      frame.updated = true
      guard await pause(1600) else { return }
    }
    _ = await pause(800)
  }
}
