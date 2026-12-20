// 设置 › 便签 › 屏幕边缘在右边演示窗格里怎么讲、另两种场景（NotesPane 的 extension；那叠本身、打开的便签、预览卡在 NotesPane.swift）：
// - 在屏幕边缘显示便签 / 位置 / 样式 / 大小：那叠照设置画（关着时那里一圈虚线）
// - 显示器：两块屏，那叠放在主显示器 / 每一块 / 指定的那一块
// - 感应范围（过程）：边上一条淡淡的带子，指针从远处挪进去，那叠扇出来
// - 一直展开 / 不显示药丸：收着时是一列标签还是一条药丸（不显示时那里一圈虚线）
// - 悬停预览：指针停在一张标签上，旁边一张小卡写开头几行
// - 悬停即打开（过程）：停一下就打开；关着时要点一下
// - 盖在全屏 App 上：全屏放着片子，那叠照样在边上 / 不出来（那里一圈虚线）
// - 便签大小：从边上打开的那一张照这一档的大小

import SwiftUI

extension NotesPane {
  static func subpagePoint(_ item: SettingsItem?) -> PanePoint? {
    switch item {
    case .notesDeck?:
      PanePoint(spot: Spot.deck, tag: "屏幕边缘", note: "屏幕边上一列便签：指针靠过去展开，点一张从边上滑出来。")
    case .notesDeckEdge?:
      PanePoint(spot: Spot.deck, tag: "贴在哪边", note: "那一列便签贴在屏幕的左边还是右边。")
    case .notesDeckDisplay?:
      PanePoint(spot: Spot.displays, tag: "显示器", note: "接着几块屏时，那叠放在主显示器、每一块，还是指定的那一块。")
    case .notesDeckStyle?:
      PanePoint(spot: Spot.tabs, tag: "标签", note: "带标题的标签上竖着写标题；只有色块的更省地方。")
    case .notesDeckSize?:
      PanePoint(spot: Spot.tabs, tag: "标签", note: "标签和药丸一起变大变小；打开的便签另有自己的大小。")
    case .notesDeckSense?:
      PanePoint(
        spot: Spot.sense, tag: "感应范围", note: "指针离屏幕边多近就展开：宽一点好碰到，窄一点不容易误碰。",
        beats: [700, 600, 2000])
    case .notesDeckAlwaysFanned?:
      PanePoint(spot: Spot.deck, tag: "收着时", note: "开着时标签一直排在边上，不缩成药丸。")
    case .notesDeckHidesPill?:
      PanePoint(spot: Spot.pill, tag: "药丸", note: "收着时边上什么都不画；指针靠过去照样展开。")
    case .notesDeckPreview?:
      PanePoint(spot: Spot.preview, tag: "预览", note: "指针停在一张标签上，旁边出一张小卡写开头几行。")
    case .notesDeckOpensOnHover?:
      PanePoint(
        spot: Spot.note, tag: "打开的便签", note: "指针在标签上停一下就打开，不用点。",
        beats: [700, 700, 2000])
    case .notesDeckOverFullScreen?:
      PanePoint(spot: Spot.deck, tag: "屏幕边缘", note: "别的 App 全屏时，边上照样有那叠便签。")
    case .notesDeckNoteSize?:
      PanePoint(spot: Spot.note, tag: "打开的便签", note: "从边上打开的便签多大；拖出来浮在屏幕上的可以自己拉。")
    default: nil
    }
  }

  // MARK: 显示器

  /// 两块屏：左边主显示器（有菜单栏和刘海），右边另一块；那叠照「显示器」放
  var displaysScene: some View {
    let screen = CGSize(width: 120, height: 82)
    let onMain = display != .chosen
    let onSecond = display != .main
    return ZStack(alignment: .topLeading) {
      Color(nsColor: .underPageBackgroundColor)
      HStack(alignment: .top, spacing: 8) {
        monitor(screen: screen, deck: onMain, title: "主显示器")
        monitor(screen: screen, deck: onSecond, title: "第二块屏")
      }
      .paneSpot(Spot.displays)
      .offset(x: 4, y: 40)
    }
  }

  private func monitor(screen: CGSize, deck shown: Bool, title: LocalizedStringResource)
    -> some View
  {
    VStack(spacing: 4) {
      ZStack(alignment: .topLeading) {
        PaneDesk(size: screen)
        // 那叠按两倍大的屏排好再缩一半（标签不缩得太细）；里面各块不另淡、不另描（整块是「显示器」）
        if shown {
          deck(.fanned, width: screen.width * 2, height: screen.height * 2)
            .scaleEffect(0.5, anchor: .topLeading)
            .frame(width: screen.width, height: screen.height, alignment: .topLeading)
            .environment(\.paneSpot, nil)
            .transition(.opacity)
        }
      }
      .frame(width: screen.width, height: screen.height)
      .clipShape(RoundedRectangle(cornerRadius: 4, style: .continuous))
      .overlay(
        RoundedRectangle(cornerRadius: 4, style: .continuous).strokeBorder(
          Color.black.opacity(0.6), lineWidth: 2.5)
      )
      Text(plain: title).font(.system(size: 7, weight: .medium)).foregroundStyle(.secondary)
    }
  }

  // MARK: 全屏

  /// 全屏放着片子：菜单栏藏起来；开着「盖在全屏 App 上」时那叠照样在边上
  var fullScreenScene: some View {
    ZStack(alignment: .topLeading) {
      LinearGradient(
        colors: [
          Color(red: 0.1, green: 0.16, blue: 0.24), Color(red: 0.05, green: 0.08, blue: 0.1),
        ],
        startPoint: .top, endPoint: .bottom)
      PanePhoto().opacity(0.5).padding(.vertical, 24)
      Image(systemName: "play.fill").font(.system(size: 22)).foregroundStyle(.white.opacity(0.85))
        .frame(width: Self.size.width, height: Self.size.height)
      HStack(spacing: 5) {
        Image(systemName: "pause.fill").font(.system(size: 7))
        Capsule().fill(.white.opacity(0.3)).frame(height: 2.5)
          .overlay(alignment: .leading) { Capsule().fill(.white).frame(width: 64, height: 2.5) }
        Text(verbatim: "24:16").font(.system(size: 6.5)).monospacedDigit()
      }
      .foregroundStyle(.white.opacity(0.85))
      .padding(.horizontal, 14)
      .frame(width: Self.size.width)
      .offset(y: Self.size.height - 16)
      if overFullScreen {
        deck(.fanned).transition(.opacity)
      } else {
        PaneGhost(radius: 3).frame(width: tabWidth, height: 120)
          .paneSpot(Spot.deck)
          .offset(x: edge == .right ? Self.size.width - tabWidth - 2 : 2, y: 32)
          .transition(.opacity)
      }
    }
    .frame(width: Self.size.width, height: Self.size.height, alignment: .topLeading)
  }
}
