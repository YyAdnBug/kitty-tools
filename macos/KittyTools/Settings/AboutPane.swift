// 设置 › 关于在右边演示窗格里的画面（2026-12-18 右侧窗格推到全部页，骨架在 SettingsDemoPane.swift，共用小件在 PaneParts.swift）。
// 更新的样子：刘海上真的提示（摆出来的岛，RemindersNotch），同 Updater 发的那几条——「有新版本 x」带这一版的摘要和「更新」，
// 「正在更新到 x…」带进度，「已更新到 x」。停在哪个勾选框上：
// - 自动检查更新（过程）：每天自己查一次，查到了刘海上说一声；关着时不查（那里一圈虚线，到这一页点「检查更新」）
// - 在后台下载新版本，退出时安装（过程）：后台下好 → 按 ⌘Q 退出 → 再打开已经是新版；关着时只说有新版本、等你点「更新」
// - 抢先体验：左边两张版本卡（正式版、测试版），开着时测试版也收、刘海上说的是测试版；关着时测试版那张划掉
// 版本号是摆出来的：下一版比现在的大一档。一切是摆出来的：不联网、不读更新状态、不写偏好。

import SwiftUI

struct AboutPane: View {
  let item: SettingsItem?
  /// 过程类演到第几步（SettingsPaneCard 给；不是过程的行一直是 0）
  let step: Int
  @AppStorage(Prefs.updateAutoCheck) private var autoCheck = true
  @AppStorage(Prefs.updateInstallOnQuit) private var installOnQuit = true
  @AppStorage(Prefs.updateEarlyAccess) private var earlyAccess = false
  @Environment(\.accessibilityReduceMotion) private var reduceMotion

  /// 画面里能被指的几块
  enum Spot: Hashable { case notice, keys, versions }

  private static let size = SettingsPaneCard.picture

  static func point(_ item: SettingsItem?) -> PanePoint {
    switch item {
    case .aboutAutoCheck?:
      PanePoint(
        spot: Spot.notice, tag: "有新版本", note: "每天自己查一次，有新版本时刘海上说一声。", beats: [1000, 2600])
    case .aboutInstallOnQuit?:
      PanePoint(
        spot: Spot.notice, tag: "更新", note: "查到新版本就在后台下好，退出时装上，下次打开就是新版。",
        beats: [900, 700, 700, 2400])
    case .aboutEarlyAccess?:
      PanePoint(spot: Spot.versions, tag: "测试版", note: "先收到测试版，一天可能有好几版；关掉后等下一个正式版。")
    default:
      PanePoint(title: "更新现在的样子", note: "停在左边任意一行上，这里就指给你看它管的是哪一块。")
    }
  }

  /// 摆出来的下一版：现在的版本号中间那一档加一（0.11.1 → 0.12.0）；测试版再往后一个小版本、带构建号（同 Updater.Release.name）
  private static var minor: (Int, Int) {
    let parts = AboutTab.version.split(separator: ".").compactMap { Int($0) }
    return parts.count >= 2 ? (parts[0], parts[1] + 1) : (1, 0)
  }
  private static var next: String { "\(minor.0).\(minor.1).0" }
  private static var beta: String { "\(minor.0).\(minor.1).1 (20261218.0930)" }

  // MARK: 画面

  var body: some View {
    ZStack(alignment: .topLeading) {
      PaneDesk()
      if item == .aboutEarlyAccess { versions.offset(x: 14, y: 62) }
      if item == .aboutInstallOnQuit { quitKeys }
      notch
    }
    .frame(width: Self.size.width, height: Self.size.height, alignment: .topLeading)
    .clipped()
    .animation(
      reduceMotion ? nil : Style.Motion.settle.curve,
      value: ["\(autoCheck)", "\(installOnQuit)", "\(earlyAccess)"]
    )
    .accessibilityHidden(true)
  }

  /// 刘海上这一刻说什么（nil = 什么都没有）
  private var content: Island.Content? {
    switch item {
    case .aboutAutoCheck?:
      return autoCheck && step >= 1 ? available(Self.next) : nil
    case .aboutInstallOnQuit?:
      guard installOnQuit else { return available(Self.next) }
      switch step {
      case 0: return downloading(0.4)
      case 1: return downloading(1)
      case 2: return nil
      default:
        return Island.Content(
          title: "已更新到 \(Self.next)", detail: Self.summary, tone: .success,
          symbol: "checkmark.circle.fill", leading: .tone)
      }
    case .aboutEarlyAccess?:
      return earlyAccess ? available(Self.beta) : available(Self.next)
    default:
      return available(Self.next)
    }
  }

  /// 这一版的摘要（摆出来的）
  private static let summary: LocalizedStringResource = "设置里每一行都配了右边的演示，停在哪一行就指给你看。"

  private func available(_ version: String) -> Island.Content {
    Island.Content(
      title: "有新版本 \(version)", detail: Self.summary, tone: .info,
      symbol: "arrow.down.circle.fill", leading: .tone)
  }

  private func downloading(_ fraction: Double) -> Island.Content {
    Island.Content(
      title: Updater.installingTitle(Self.next), detail: "\(Updater.installingDetail(fraction))",
      tone: .progress, symbol: "arrow.down.circle.fill", leading: .tone, fraction: fraction)
  }

  private var notch: some View {
    let shown = content
    let actions =
      shown?.tone == .info ? [Island.Action("更新") {}, Island.Action("跳过这个版本") {}] : []
    return RemindersNotch(content: shown, actions: actions, activities: [])
      .frame(width: Self.size.width)
      .overlay(alignment: .top) {
        Group {
          if shown != nil {
            Color.clear.frame(width: 160, height: 34)
          } else if item == .aboutAutoCheck {
            PaneGhost(radius: 10).frame(width: 140, height: 26).padding(.top, 2)
          } else {
            Color.clear.frame(width: 100, height: 14)
          }
        }
        .paneSpot(Spot.notice)
      }
  }

  /// 退出那一下：右下角 ⌘Q，按下去 App 退出（刘海上那条收走），再打开已经是新版
  private var quitKeys: some View {
    let pressed = step == 2
    return HStack(spacing: 2) {
      PaneKey(text: "⌘", pressed: pressed)
      PaneKey(text: "Q", pressed: pressed)
      Text("退出").font(.system(size: 7)).foregroundStyle(.secondary).padding(.leading, 2)
    }
    .padding(4)
    .background(.regularMaterial, in: RoundedRectangle(cornerRadius: 5, style: .continuous))
    .overlay(RoundedRectangle(cornerRadius: 5, style: .continuous).hairlineBorder())
    .shadow(color: .black.opacity(0.2), radius: 4, y: 2)
    .paneSpot(Spot.keys)
    .offset(x: Self.size.width - 74, y: Self.size.height - 28)
  }

  /// 两张版本卡：正式版、测试版（关着抢先体验时测试版那张淡下去、划掉）
  private var versions: some View {
    HStack(spacing: 8) {
      versionCard(Self.next, beta: false, on: true)
      versionCard(Self.beta, beta: true, on: earlyAccess)
    }
    .paneSpot(Spot.versions)
  }

  private func versionCard(_ version: String, beta: Bool, on: Bool) -> some View {
    VStack(alignment: .leading, spacing: 4) {
      HStack(spacing: 4) {
        Image(nsImage: NSApp.applicationIconImage).resizable().frame(width: 18, height: 18)
        VStack(alignment: .leading, spacing: 1) {
          Text(verbatim: "Kitty Tools").font(.system(size: 7.5, weight: .semibold))
          Text(verbatim: version).font(.system(size: 7)).monospacedDigit().foregroundStyle(
            .secondary
          )
          .strikethrough(!on)
        }
      }
      Group {
        if beta {
          Text(
            LocalizedStringResource(
              "pane.about.beta", defaultValue: "测试版", comment: "设置演示：版本卡上的小标签（测试版）"))
        } else {
          Text(
            LocalizedStringResource(
              "pane.about.release", defaultValue: "正式版", comment: "设置演示：版本卡上的小标签（正式版）"))
        }
      }
      .font(.system(size: 6.5, weight: .semibold))
      .foregroundStyle(beta ? Style.onBrand : Style.brandInk)
      .padding(.horizontal, 4)
      .frame(height: 11)
      .background(beta ? Style.brand : Style.brand.opacity(0.14), in: Capsule())
    }
    .padding(7)
    .frame(width: 108, alignment: .leading)
    .background(
      Color(nsColor: .windowBackgroundColor),
      in: RoundedRectangle(cornerRadius: 8, style: .continuous)
    )
    .overlay(RoundedRectangle(cornerRadius: 8, style: .continuous).hairlineBorder())
    .shadow(color: .black.opacity(0.2), radius: 5, y: 2)
    .opacity(on ? 1 : 0.45)
  }
}
