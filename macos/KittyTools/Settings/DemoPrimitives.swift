// 设置演示的六类共用部件（2026-12-16「设置的演示」第 0 批，mac-whisker/settings.md）：
// 权限对比（DemoPermissionCompare + 音频电平 / 窗口缩略图 / 粘贴 / 文件搜索小件）、数据与清理（DemoTimeline /
// DemoCapacityBar / DemoBackupStack / DemoSyncFlow）、文件夹与名单（DemoFolderDrop / DemoAppBlocklist）、
// 按键（DemoKeyCombo / DemoKeycapStage）、声音（DemoSpeakerWaves / DemoAuditionButton）、
// 效果对比与开关（DemoCompareFrame / DemoHapticRipple / DemoToggleIndicator），以及统一舞台外壳（DemoStageShell / DemoCanvas）。
// 规矩：一律 SwiftUI 现画，图里不写字（下面一行说明走 String Catalog），跟随深浅色与 Style.brand，动画只用 Style.Motion /
// Style.Curve 的命名曲线，减弱动态效果时停在静止帧，读屏把纯视觉舞台藏起来。

import SwiftUI

// MARK: 舞台外壳与说明

/// 通用舞台外框：高 120（同 PreviewStage / DemoStage）、圆角 card、发丝线、读屏隐藏。
/// 钉在页头下面时链 .pinned()；放进 InfoDemoPopover 时直接放里面的 DemoCanvas，不套两层框。
struct DemoStageShell<Content: View>: View {
  @ViewBuilder let content: Content

  /// 钉在页头下面、表单上面（左右和分组表单对齐，同 PreviewStage.pinned）
  func pinned() -> some View { padding(.horizontal, 20).padding(.top, 10) }

  var body: some View {
    let shape = RoundedRectangle(cornerRadius: Style.Radius.card, style: .continuous)
    content
      .frame(maxWidth: .infinity)
      .frame(height: PreviewStage.height)
      .background(Color(nsColor: .controlBackgroundColor))
      .clipShape(shape)
      .overlay(shape.hairlineBorder())
      .allowsHitTesting(false)
      .accessibilityHidden(true)
  }
}

/// 舞台内部排布：上面铺满现画的视觉，下面一行本地化说明（可选）；同时适配 120 高的大舞台和 104 高的 ⓘ 弹出框。
struct DemoCanvas<Visual: View>: View {
  var caption: LocalizedStringResource? = nil
  var captionTone: CaptionTone = .primary
  @ViewBuilder let visual: Visual

  enum CaptionTone { case primary, secondary }

  var body: some View {
    VStack(spacing: 6) {
      visual
        .frame(maxWidth: .infinity, maxHeight: .infinity)
      if let caption {
        Text(plain: caption)
          .font(.caption)
          .foregroundStyle(captionTone == .primary ? .primary : .secondary)
          .lineLimit(1)
          .truncationMode(.tail)
          .padding(.horizontal, 12)
      }
    }
    .padding(.vertical, 8)
    .frame(maxWidth: .infinity, maxHeight: .infinity)
  }
}

// MARK: 1. 权限对比

/// 权限给了和没给的并排对比：左边绿色对勾（已允许）、右边橙色叉号且略淡（未允许）；图里不写字，靠两半结果一目了然。
struct DemoPermissionCompare<Granted: View, Denied: View>: View {
  @ViewBuilder let granted: Granted
  @ViewBuilder let denied: Denied
  @Environment(\.colorScheme) private var colorScheme

  var body: some View {
    HStack(spacing: 8) {
      pane(allowed: true) { granted }
      pane(allowed: false) { denied }
    }
    .padding(.horizontal, 10)
  }

  private func pane<Content: View>(allowed: Bool, @ViewBuilder content: () -> Content) -> some View
  {
    let shape = RoundedRectangle(cornerRadius: 7, style: .continuous)
    let fill =
      allowed
      ? Color(nsColor: .systemGreen).opacity(colorScheme == .dark ? 0.12 : 0.08)
      : Color.primary.opacity(colorScheme == .dark ? 0.05 : 0.035)
    let stroke =
      allowed
      ? Color(nsColor: .systemGreen).opacity(0.32)
      : Color(nsColor: .systemOrange).opacity(0.28)
    return ZStack(alignment: .topLeading) {
      shape.fill(fill)
      content()
        .frame(maxWidth: .infinity, maxHeight: .infinity)
        .padding(.top, 14)
        .padding([.horizontal, .bottom], 6)
        .opacity(allowed ? 1 : 0.58)
      Image(systemName: allowed ? "checkmark.circle.fill" : "xmark.circle.fill")
        .font(.system(size: 11, weight: .semibold))
        .symbolRenderingMode(.hierarchical)
        .foregroundStyle(Color(nsColor: allowed ? .systemGreen : .systemOrange))
        .padding(5)
    }
    .frame(maxWidth: .infinity, maxHeight: .infinity)
    .clipShape(shape)
    .overlay(shape.strokeBorder(stroke, lineWidth: 0.75))
  }
}

/// 麦克风电平小件：有授权时竖条随 phase 跳动，没授权时一条直线（圆角用 .circular，避免屏外截图竖胶囊出横线）
struct DemoAudioMeter: View {
  let active: Bool
  /// 0 ... 1 的相位，驱动波形起伏
  var phase: Double = 0.4
  private static let heights: [CGFloat] = [0.32, 0.72, 0.95, 0.56, 0.88, 0.42, 0.78, 0.60, 0.30]

  var body: some View {
    HStack(spacing: 3) {
      ForEach(Self.heights.indices, id: \.self) { index in
        let wave = active ? barHeight(at: index) : 3
        RoundedRectangle(cornerRadius: 1.5, style: .circular)
          .fill(active ? Style.brand : Color.secondary.opacity(0.45))
          .frame(width: 3, height: wave)
          .animation(Style.Motion.settle.curve, value: phase)
      }
    }
    .frame(height: 28)
  }

  private func barHeight(at index: Int) -> CGFloat {
    let base = Self.heights[index]
    let ripple = 0.5 + 0.5 * sin((phase * 2 * .pi) + Double(index) * 0.9)
    return max(5, 26 * base * (0.45 + 0.55 * ripple))
  }
}

/// 屏幕录制权限小件：有授权时带桌面缩略图，没授权时只有标题条骨架
struct DemoWindowPreviewStub: View {
  let hasThumbnail: Bool

  var body: some View {
    VStack(spacing: 4) {
      if hasThumbnail {
        ThumbnailDesk {
          ThumbnailBlock(radius: 2).frame(width: 28, height: 16).offset(x: 8, y: 8)
          ThumbnailBlock(radius: 2).frame(width: 22, height: 14).offset(x: 30, y: 14)
        }
        .frame(width: 60, height: 34)
        .clipShape(RoundedRectangle(cornerRadius: 4, style: .continuous))
        .overlay(RoundedRectangle(cornerRadius: 4, style: .continuous).hairlineBorder())
      } else {
        VStack(alignment: .leading, spacing: 4) {
          Capsule().fill(Color.secondary.opacity(0.45)).frame(width: 34, height: 3)
          Capsule().fill(Color.secondary.opacity(0.22)).frame(width: 44, height: 3)
        }
        .padding(7)
        .frame(width: 60, height: 34, alignment: .leading)
        .background(
          RoundedRectangle(cornerRadius: 4, style: .continuous)
            .fill(Color.primary.opacity(0.06))
        )
        .overlay(RoundedRectangle(cornerRadius: 4, style: .continuous).hairlineBorder())
      }
    }
  }
}

/// 辅助功能权限小件：选中的一条往目标窗口滑过去（succeeds = 落进去并亮起，false = 撞上橙色挡板）
struct DemoPasteTransferStub: View {
  let succeeds: Bool
  /// 0 = 准备，1 = 落位 / 被挡
  var progress: Double = 1

  var body: some View {
    HStack(spacing: 6) {
      RoundedRectangle(cornerRadius: 3, style: .continuous)
        .fill(Style.brand.opacity(0.88))
        .frame(width: 15, height: 11)
        .offset(x: succeeds ? progress * 3 : progress * 1.5)
        .animation(Style.Motion.glide.curve, value: progress)
      if succeeds {
        Image(systemName: "arrow.right")
          .font(.system(size: 8, weight: .bold))
          .foregroundStyle(Style.brand)
      } else {
        RoundedRectangle(cornerRadius: 1, style: .circular)
          .fill(Color(nsColor: .systemOrange))
          .frame(width: 2, height: 22)
      }
      VStack(alignment: .leading, spacing: 3) {
        Capsule()
          .fill(
            succeeds && progress > 0.5
              ? Style.brand : Color.secondary.opacity(0.35)
          )
          .frame(width: 24, height: 3)
        Capsule().fill(Color.secondary.opacity(0.22)).frame(width: 18, height: 3)
      }
      .padding(5)
      .frame(width: 38, height: 26, alignment: .leading)
      .background(ThumbnailBlock(radius: 4))
    }
  }
}

/// 文件夹授权小件：允许时搜出几行文档，未允许时显示锁着的文件夹
struct DemoFileSearchStub: View {
  let hasAccess: Bool

  var body: some View {
    if hasAccess {
      VStack(alignment: .leading, spacing: 4) {
        ForEach([36.0, 28.0, 32.0], id: \.self) { width in
          HStack(spacing: 4) {
            Image(systemName: "doc.fill")
              .font(.system(size: 7))
              .foregroundStyle(Style.brand)
            Capsule().fill(Color.primary.opacity(0.35)).frame(width: width, height: 3)
          }
        }
      }
      .padding(.horizontal, 6)
    } else {
      Image(systemName: "folder.badge.questionmark")
        .font(.system(size: 18, weight: .medium))
        .symbolRenderingMode(.hierarchical)
        .foregroundStyle(.secondary)
    }
  }
}

// MARK: 2. 数据与清理（时间轴 / 容量条 / 备份叠放 / 同步）

/// 时间轴清理（保留几天、自动清空）：卡片随 shift 往左挪，过虚线落进废纸篓；带星的收藏留在线右边不删且互不遮挡。
struct DemoTimeline: View {
  struct Entry: Identifiable, Hashable {
    let id: Int
    /// 收藏 / 片段：过线也不删
    let starred: Bool
    /// 普通过期项（shift 推进时跨过虚线落进废纸篓）
    let expires: Bool

    static let sample: [Self] = [
      Self(id: 0, starred: false, expires: true),
      Self(id: 1, starred: true, expires: false),
      Self(id: 2, starred: false, expires: false),
      Self(id: 3, starred: false, expires: false),
    ]
  }

  var entries: [Entry] = Entry.sample
  /// 0 = 初始位置（全在线右），1 = 过期普通条目滑过虚线落进废纸篓、收藏与新条目整齐留在线右
  var shift: Double = 1
  /// 画不画截断虚线（「永久」保留、按事件清空的没有时间线上的那一刀；第 2 批加）
  var showsCutoff = true

  var body: some View {
    GeometryReader { proxy in
      let width = proxy.size.width
      let height = proxy.size.height
      let cutoffX = max(62, width * 0.30)
      let cardY = height * 0.45
      let step: CGFloat = min(40, max(34, (width - cutoffX - 44) / CGFloat(max(1, entries.count))))
      let kept = entries.filter { !$0.expires || $0.starred }
      // 一条都不删时废纸篓不变红（第 2 批：永久保留、从不自动清空）
      let drops = kept.count < entries.count
      ZStack {
        // 底部时间轴细线
        Path { path in
          path.move(to: CGPoint(x: 14, y: height - 8))
          path.addLine(to: CGPoint(x: width - 14, y: height - 8))
        }
        .stroke(Color.secondary.opacity(0.22), lineWidth: 1)
        // 截断虚线
        if showsCutoff {
          Path { path in
            path.move(to: CGPoint(x: cutoffX, y: 4))
            path.addLine(to: CGPoint(x: cutoffX, y: height - 4))
          }
          .stroke(
            Style.brand.opacity(0.65),
            style: StrokeStyle(lineWidth: 1, dash: [3, 2.5]))
        }
        // 左侧废纸篓
        Image(systemName: "trash")
          .font(.system(size: 14, weight: .medium))
          .foregroundStyle(shift > 0.5 && drops ? Style.danger : .secondary)
          .scaleEffect(shift > 0.6 && drops ? 1.12 : 1)
          .animation(Style.Motion.pop.curve, value: shift > 0.6)
          .position(x: cutoffX * 0.34, y: cardY)
        // 条目卡片：各自从起始位平滑插值到终点位，永不互相遮挡
        ForEach(Array(entries.enumerated()), id: \.element.id) { index, entry in
          let startX = cutoffX + 26 + CGFloat(index) * step
          let willDrop = entry.expires && !entry.starred
          let endX: CGFloat =
            if willDrop {
              cutoffX * 0.68
            } else {
              cutoffX + 26 + CGFloat(kept.firstIndex(of: entry) ?? index) * step
            }
          let currentX = startX + (endX - startX) * CGFloat(shift)
          let dropped = willDrop && shift > 0.55
          timelineCard(entry)
            .scaleEffect(dropped ? 0.74 : 1)
            .rotationEffect(.degrees(dropped ? -12 : 0))
            .opacity(dropped ? 0.36 : 1)
            .position(x: currentX, y: dropped ? cardY + 5 : cardY)
            .animation(Style.Motion.glide.curve, value: shift)
        }
      }
    }
    .padding(.horizontal, 8)
  }

  private func timelineCard(_ entry: Entry) -> some View {
    let shape = RoundedRectangle(cornerRadius: 4, style: .continuous)
    return VStack(alignment: .leading, spacing: 3) {
      Capsule()
        .fill(entry.starred ? Style.brand : Color.primary.opacity(0.32))
        .frame(width: 15, height: 2.5)
      Capsule()
        .fill(Color.primary.opacity(0.18))
        .frame(width: 19, height: 2.5)
    }
    .padding(5)
    .frame(width: 28, height: 24, alignment: .leading)
    .background(ThumbnailBlock(radius: 4))
    .overlay(
      shape.strokeBorder(
        entry.starred ? Style.brand.opacity(0.75) : Color.black.opacity(0.12),
        lineWidth: entry.starred ? 1.2 : 0.5)
    )
    .overlay(alignment: .topTrailing) {
      if entry.starred {
        Image(systemName: "star.fill")
          .font(.system(size: 7.5))
          .foregroundStyle(Style.brand)
          .offset(x: 2.5, y: -3.5)
      }
    }
  }
}

/// 容量条（图片 / 截图历史最多占用）：彩色块填满上限线，超出时最旧的一块被裁出滑向废纸篓
struct DemoCapacityBar: View {
  /// 已占比例（0 ... 1）
  var fill: Double = 0.78
  /// 上限线位置（0 ... 1）
  var limit: Double = 0.8
  /// 是否正在清掉最旧的一块
  var trimming: Bool = false
  /// 画不画上限线（「不限」时没有；第 2 批加）
  var showsLimit = true

  private static let segments: [Color] = [
    Style.Family.clipboard, Style.Family.screenshot, Style.Family.translate,
    Style.Family.command, Style.Family.url,
  ]

  var body: some View {
    HStack(spacing: 12) {
      HStack(spacing: 5) {
        Image(systemName: "trash")
          .font(.system(size: 13, weight: .medium))
          .foregroundStyle(trimming ? Style.danger : .secondary)
          .scaleEffect(trimming ? 1.12 : 1)
          .animation(Style.Motion.pop.curve, value: trimming)
        if trimming {
          RoundedRectangle(cornerRadius: 2.5, style: .continuous)
            .fill(Self.segments[0].opacity(0.5))
            .frame(width: 10, height: 14)
            .rotationEffect(.degrees(-10))
            .transition(.move(edge: .trailing).combined(with: .opacity))
        }
      }
      .animation(Style.Motion.glide.curve, value: trimming)
      GeometryReader { proxy in
        let width = proxy.size.width
        let used = width * min(1, max(0, fill))
        let capX = width * min(1, max(0.1, limit))
        let track = RoundedRectangle(cornerRadius: 5, style: .continuous)
        ZStack(alignment: .leading) {
          track.fill(Color.primary.opacity(0.08))
          HStack(spacing: 2) {
            ForEach(Self.segments.indices, id: \.self) { index in
              RoundedRectangle(cornerRadius: 3, style: .continuous)
                .fill(Self.segments[index].opacity(index == 0 && trimming ? 0.3 : 0.84))
            }
          }
          .padding(3)
          .frame(width: max(12, used), height: 22)
          .clipShape(track)
          .animation(Style.Motion.glide.curve, value: fill)
          // 上限标记线
          if showsLimit {
            RoundedRectangle(cornerRadius: 1, style: .circular)
              .fill(Style.brand)
              .frame(width: 2, height: 28)
              .offset(x: capX - 1)
          }
        }
        .frame(height: 28)
      }
      .frame(height: 28)
    }
    .padding(.horizontal, 16)
  }
}

/// 每天备份叠放：一叠最多 7 份，新的一份从右侧滑入、最旧的从左侧淡出
struct DemoBackupStack: View {
  var count: Int = 7
  /// true 时显示最新一份滑入、最旧一份淡出
  var advancing: Bool = false

  var body: some View {
    HStack(spacing: -8) {
      ForEach(0..<max(1, count), id: \.self) { index in
        let oldest = index == 0 && advancing
        let newest = index == count - 1
        VStack(alignment: .leading, spacing: 3) {
          Capsule().fill(newest ? Style.brand : Color.primary.opacity(0.28)).frame(
            width: 14, height: 2.5)
          Capsule().fill(Color.primary.opacity(0.16)).frame(width: 18, height: 2.5)
          Capsule().fill(Color.primary.opacity(0.12)).frame(width: 12, height: 2.5)
        }
        .padding(5)
        .frame(width: 28, height: 34, alignment: .topLeading)
        .background(ThumbnailBlock(radius: 4))
        .overlay(
          RoundedRectangle(cornerRadius: 4, style: .continuous)
            .strokeBorder(
              newest ? Style.brand.opacity(0.75) : Color.black.opacity(0.22),
              lineWidth: newest ? 1.25 : 0.75)
        )
        .opacity(oldest ? 0.28 : 1)
        .offset(x: oldest ? -10 : (newest && advancing ? 4 : 0))
        .animation(Style.Motion.glide.curve, value: advancing)
      }
    }
    .padding(.horizontal, 12)
  }
}

/// 同步流（两台 Mac 之间一条便签 / 设置飞过去）
struct DemoSyncFlow: View {
  /// 0 = 在左台，1 = 飞到右台
  var progress: Double = 0.65
  var cardColor: Color = Style.Family.notes

  var body: some View {
    GeometryReader { proxy in
      let width = proxy.size.width
      let midY = proxy.size.height * 0.56
      let leftX = max(36, width * 0.22)
      let rightX = min(width - 36, width * 0.78)
      let x = leftX + (rightX - leftX) * progress
      let arc = sin(progress * .pi) * 18
      ZStack {
        Path { path in
          path.move(to: CGPoint(x: leftX + 22, y: midY - 4))
          path.addQuadCurve(
            to: CGPoint(x: rightX - 22, y: midY - 4),
            control: CGPoint(x: width / 2, y: midY - 28))
        }
        .stroke(Color.secondary.opacity(0.35), style: StrokeStyle(lineWidth: 1, dash: [3, 2.5]))
        macIcon.position(x: leftX, y: midY)
        macIcon.position(x: rightX, y: midY)
        // 飞过去的卡片
        VStack(alignment: .leading, spacing: 2.5) {
          Capsule().fill(.black.opacity(0.35)).frame(width: 12, height: 2)
          Capsule().fill(.black.opacity(0.2)).frame(width: 15, height: 2)
        }
        .padding(4)
        .frame(width: 24, height: 18, alignment: .leading)
        .background(cardColor, in: RoundedRectangle(cornerRadius: 3, style: .continuous))
        .shadow(color: .black.opacity(0.18), radius: 2, y: 1)
        .position(x: x, y: midY - 6 - arc)
        .animation(Style.Motion.glide.curve, value: progress)
      }
    }
  }

  private var macIcon: some View {
    VStack(spacing: 2) {
      RoundedRectangle(cornerRadius: 3, style: .continuous)
        .fill(Color.primary.opacity(0.1))
        .overlay(
          RoundedRectangle(cornerRadius: 3, style: .continuous)
            .strokeBorder(Color.secondary.opacity(0.55), lineWidth: 1)
        )
        .frame(width: 32, height: 22)
      RoundedRectangle(cornerRadius: 1, style: .continuous)
        .fill(Color.secondary.opacity(0.55))
        .frame(width: 40, height: 2.5)
    }
  }
}

// MARK: 3. 文件夹与名单

/// 文件夹落入（快速保存、录屏保存、导入脚本、模板文件夹）：一张缩小的截图 / 视频 / 文档沿着弧线飞进文件夹。
struct DemoFolderDrop: View {
  enum Artifact { case image, video, document, archive }

  var artifact: Artifact = .image
  /// 0 = 悬浮在左侧，1 = 落进文件夹
  var progress: Double = 0.72

  var body: some View {
    GeometryReader { proxy in
      let width = proxy.size.width
      let midY = proxy.size.height * 0.54
      let startX = max(44, width * 0.25)
      let folderX = min(width - 44, width * 0.73)
      let x = startX + (folderX - startX) * progress
      let arc = sin(progress * .pi) * 16
      let landed = progress > 0.85
      ZStack {
        Path { path in
          path.move(to: CGPoint(x: startX + 18, y: midY))
          path.addQuadCurve(
            to: CGPoint(x: folderX - 20, y: midY),
            control: CGPoint(x: (startX + folderX) / 2, y: midY - 22))
        }
        .stroke(Color.secondary.opacity(0.32), style: StrokeStyle(lineWidth: 1, dash: [3, 2.5]))
        // 文件夹
        ZStack(alignment: .bottomTrailing) {
          Image(systemName: "folder.fill")
            .font(.system(size: 32))
            .symbolRenderingMode(.hierarchical)
            .foregroundStyle(Color(nsColor: .systemBlue))
            .scaleEffect(landed ? 1.08 : 1)
            .animation(Style.Motion.pop.curve, value: landed)
          if landed {
            Image(systemName: "checkmark.circle.fill")
              .font(.system(size: 12))
              .foregroundStyle(Style.brand)
              .background(Circle().fill(Color(nsColor: .controlBackgroundColor)).padding(1))
              .offset(x: 3, y: 2)
              .transition(.scale.combined(with: .opacity))
          }
        }
        .position(x: folderX, y: midY)
        // 飞过去的卡片
        artifactCard
          .scaleEffect(landed ? 0.55 : 1)
          .opacity(landed ? 0 : 1)
          .position(x: x, y: midY - arc)
          .animation(Style.Motion.glide.curve, value: progress)
      }
    }
  }

  @ViewBuilder private var artifactCard: some View {
    let shape = RoundedRectangle(cornerRadius: 4, style: .continuous)
    switch artifact {
    case .image:
      LinearGradient(colors: [.pink, .orange], startPoint: .topLeading, endPoint: .bottomTrailing)
        .frame(width: 34, height: 24)
        .clipShape(shape)
        .shotCard(shape)
    case .video:
      ZStack {
        shape.fill(Color(white: 0.16))
        Image(systemName: "play.fill")
          .font(.system(size: 9))
          .foregroundStyle(.white)
          .offset(Style.opticalOffset("play.fill", size: 9))
        Circle()
          .fill(Color(nsColor: .systemRed))
          .frame(width: 4.5, height: 4.5)
          .offset(x: -11, y: -7)
      }
      .frame(width: 34, height: 24)
      .clipShape(shape)
      .shotCard(shape)
    case .document:
      VStack(alignment: .leading, spacing: 3) {
        Capsule().fill(Style.brand.opacity(0.75)).frame(width: 14, height: 2.5)
        Capsule().fill(Color.primary.opacity(0.24)).frame(width: 20, height: 2)
        Capsule().fill(Color.primary.opacity(0.16)).frame(width: 16, height: 2)
      }
      .padding(5)
      .frame(width: 30, height: 26, alignment: .leading)
      .background(ThumbnailBlock(radius: 4))
    case .archive:
      ZStack {
        shape.fill(Style.Family.statusScreen.opacity(0.85))
        Image(systemName: "doc.zipper")
          .font(.system(size: 12, weight: .semibold))
          .foregroundStyle(.white)
      }
      .frame(width: 30, height: 26)
      .clipShape(shape)
    }
  }
}

/// 名单里停用（不记录的 App、停用快捷键的 App、不列这些 App）：左边的 App 盖上停用盾牌，右边 Kitty 保持静止。
struct DemoAppBlocklist: View {
  /// true = 名单里的 App（盖停用标、Kitty 不动）；false = 普通 App（箭头通、Kitty 亮起响应）
  var blocked: Bool = true
  var appColor: Color = Style.Family.clipboard

  var body: some View {
    HStack(spacing: 14) {
      // 左侧 App 窗口
      ZStack {
        VStack(alignment: .leading, spacing: 4) {
          HStack(spacing: 4) {
            RoundedRectangle(cornerRadius: 2.5, style: .continuous)
              .fill(appColor)
              .frame(width: 10, height: 10)
            Capsule().fill(Color.primary.opacity(0.32)).frame(width: 24, height: 3)
          }
          Capsule().fill(Color.primary.opacity(0.18)).frame(width: 42, height: 3)
          Capsule().fill(Color.primary.opacity(0.14)).frame(width: 32, height: 3)
        }
        .padding(7)
        .frame(width: 64, height: 42, alignment: .topLeading)
        .background(ThumbnailBlock(radius: 5))
        .opacity(blocked ? 0.55 : 1)
        if blocked {
          Image(systemName: "nosign")
            .font(.system(size: 18, weight: .semibold))
            .foregroundStyle(Color(nsColor: .systemOrange))
            .background(
              Circle().fill(Color(nsColor: .controlBackgroundColor).opacity(0.85)).padding(-2)
            )
            .transition(.scale.combined(with: .opacity))
        }
      }
      // 中间流向
      Image(systemName: blocked ? "xmark" : "arrow.right")
        .font(.system(size: 11, weight: .semibold))
        .foregroundStyle(blocked ? Color(nsColor: .systemOrange) : Style.brand)
      // 右侧 Kitty 面板
      VStack(alignment: .leading, spacing: 4) {
        HStack(spacing: 4) {
          Image(systemName: "pawprint.fill")
            .font(.system(size: 8))
            .foregroundStyle(blocked ? .secondary : Style.brand)
          Capsule()
            .fill(blocked ? Color.secondary.opacity(0.3) : Style.brand.opacity(0.85))
            .frame(width: 26, height: 3)
        }
        Capsule().fill(Color.primary.opacity(0.16)).frame(width: 38, height: 3)
        Capsule().fill(Color.primary.opacity(0.12)).frame(width: 28, height: 3)
      }
      .padding(7)
      .frame(width: 64, height: 42, alignment: .topLeading)
      .background(ThumbnailBlock(radius: 5))
      .overlay(
        RoundedRectangle(cornerRadius: 5, style: .continuous)
          .strokeBorder(blocked ? .clear : Style.brand.opacity(0.65), lineWidth: 1.2)
      )
      .opacity(blocked ? 0.65 : 1)
    }
    .animation(Style.Motion.settle.curve, value: blocked)
  }
}

// MARK: 4. 按键

/// 一组键帽（复用 DemoKey）：如 ["⌘", "K"]、["R"]、["⌃", "⌥", "V"]，按下沉一点、起作用时亮起强调色。
struct DemoKeyCombo: View {
  let keys: [String]
  var held: Bool = false
  var lit: Bool = false

  var body: some View {
    HStack(spacing: 5) {
      ForEach(Array(keys.enumerated()), id: \.offset) { _, label in
        DemoKey(held: held, lit: lit) {
          Text(verbatim: label)
            .font(.system(size: 13, weight: .medium, design: .rounded))
            .lineLimit(1)
            .padding(.horizontal, 8)
            .frame(minWidth: 28)
            .frame(height: 28)
        }
      }
    }
  }
}

/// 按键演示舞台：左边一组键帽 + 说明，右边小屏幕演按下去之后的结果（复用 DemoStage + DemoDesk）
struct DemoKeycapStage<Screen: View>: View {
  let keys: [String]
  let caption: Text
  var held: Bool = false
  var lit: Bool = false
  @ViewBuilder let screen: (CGSize) -> Screen

  var body: some View {
    DemoStage(caption: caption) {
      DemoKeyCombo(keys: keys, held: held, lit: lit)
    } screen: {
      DemoDesk { size in screen(size) }
    }
  }
}

// MARK: 5. 声音（喇叭波纹 + 试听按钮）

/// 喇叭波纹：开启时喇叭向右散出三道弧形声波（强调色），关闭时单色斜杠喇叭（mac-whisker §3「图标」例外）
struct DemoSpeakerWaves: View {
  var enabled: Bool = true
  /// 亮到第几道波纹（0 = 静，1...3 = 由内向外散开）
  var wave: Int = 3

  var body: some View {
    HStack(spacing: 5) {
      Image(systemName: enabled ? "speaker.fill" : "speaker.slash.fill")
        .font(.system(size: 18, weight: .semibold))
        .symbolRenderingMode(enabled ? .hierarchical : .monochrome)
        .foregroundStyle(enabled ? Style.brand : .secondary)
        .frame(width: 24)
      if enabled {
        ZStack(alignment: .leading) {
          ForEach(1...3, id: \.self) { ring in
            let active = wave >= ring
            SoundArc()
              .stroke(
                active ? Style.brand : Color.secondary.opacity(0.24),
                style: StrokeStyle(lineWidth: 2, lineCap: .round)
              )
              .frame(width: CGFloat(ring) * 8 + 4, height: CGFloat(ring) * 11 + 6)
              .opacity(active ? 1 - Double(ring - 1) * 0.18 : 0.35)
              .animation(Style.Curve.fadeIn, value: active)
          }
        }
        .frame(width: 30, height: 38, alignment: .leading)
      }
    }
  }
}

/// 喇叭右侧的一道声波弧（-42° ... +42°）
nonisolated private struct SoundArc: Shape {
  func path(in rect: CGRect) -> Path {
    Path { path in
      path.addArc(
        center: CGPoint(x: rect.minX, y: rect.midY),
        radius: min(rect.width, rect.height / 2),
        startAngle: .degrees(-42), endAngle: .degrees(42), clockwise: false)
    }
  }
}

/// 声音设置行通用的「试听」图标钮（快门声、日程、整点、睡眠、外来提示、单词发音、朗读速度共用）：
/// 视觉重心按 Style.opticalOffset 微调，点一下强调色闪亮并播放回调。
struct DemoAuditionButton: View {
  var enabled: Bool = true
  var help: LocalizedStringResource = "试听"
  let action: () -> Void
  @State private var pulsing = false
  @Environment(\.accessibilityReduceMotion) private var reduceMotion

  var body: some View {
    Button {
      action()
      guard !reduceMotion else { return }
      pulsing = true
      Task {
        try? await Task.sleep(for: .milliseconds(350))
        pulsing = false
      }
    } label: {
      Image(systemName: "speaker.wave.2.fill")
        .font(.system(size: 13, weight: .medium))
        .foregroundStyle(pulsing ? Style.brand : .secondary)
        .offset(Style.opticalOffset("speaker.wave.2.fill", size: 13))
        .scaleEffect(pulsing ? 1.12 : 1)
        .animation(Style.Motion.pop.curve, value: pulsing)
    }
    .buttonStyle(.borderless)
    .disabled(!enabled)
    .help(Text(plain: help))
    .accessibilityLabel(Text(plain: help))
  }
}

// MARK: 6. 效果对比与开关

/// 并排效果对比框（清/糊、顺/卡、1x/2x、开/关对照等）：可选底部比例条（如文件大小）和选中高亮边。
struct DemoCompareFrame<Left: View, Right: View>: View {
  enum Side { case left, right }

  var selected: Side? = nil
  /// 底部比例条（nil = 不画；如文件大小 0.35 vs 0.85）
  var leftMeter: Double? = nil
  var rightMeter: Double? = nil
  @ViewBuilder let left: Left
  @ViewBuilder let right: Right

  var body: some View {
    HStack(spacing: 8) {
      cell(side: .left, meter: leftMeter) { left }
      cell(side: .right, meter: rightMeter) { right }
    }
    .padding(.horizontal, 10)
  }

  private func cell<Content: View>(
    side: Side, meter: Double?, @ViewBuilder content: () -> Content
  ) -> some View {
    let active = selected == side
    let shape = RoundedRectangle(cornerRadius: 7, style: .continuous)
    return VStack(spacing: 5) {
      content()
        .frame(maxWidth: .infinity, maxHeight: .infinity)
      if let meter {
        GeometryReader { bar in
          Capsule()
            .fill(Color.primary.opacity(0.1))
            .overlay(alignment: .leading) {
              Capsule()
                .fill(active ? Style.brand : Color.secondary.opacity(0.55))
                .frame(width: max(4, bar.size.width * min(1, max(0, meter))))
            }
        }
        .frame(height: 4)
        .padding(.horizontal, 8)
      }
    }
    .padding(.vertical, 6)
    .frame(maxWidth: .infinity, maxHeight: .infinity)
    .background(Color.primary.opacity(active ? 0.05 : 0.025), in: shape)
    .overlay(
      shape.strokeBorder(
        active ? Style.brand.opacity(0.75) : Style.hairline,
        lineWidth: active ? 1.25 : 0.5)
    )
    .animation(Style.Curve.fadeIn, value: active)
  }
}

/// 触控板触感波纹（通用 › 触控板触感、刘海岛 › 触感反馈、触控板手势 › 触感共用）
struct DemoHapticRipple: View {
  var enabled: Bool = true
  /// 0 ... 1 的扩散进度
  var pulse: Double = 0.65
  /// 紧凑尺寸（1.6 : 1），同时适配 120 高大舞台（带说明）与 104 高的 ⓘ 弹出框
  var size: CGSize = CGSize(width: 112, height: 70)
  @Environment(\.colorScheme) private var colorScheme

  var body: some View {
    let shape = RoundedRectangle(cornerRadius: 8, style: .continuous)
    let maxDiameter = min(size.width, size.height) * 0.72
    ZStack {
      shape.fill(Color.primary.opacity(colorScheme == .dark ? 0.05 : 0.025))
      if enabled {
        ForEach(0..<3, id: \.self) { ring in
          let progress = min(1, max(0, pulse - Double(ring) * 0.22))
          Circle()
            .strokeBorder(Style.brand.opacity(max(0, 0.8 - progress * 0.7)), lineWidth: 1.5)
            .frame(width: 12 + progress * maxDiameter, height: 12 + progress * maxDiameter)
            .animation(Style.Motion.settle.curve, value: pulse)
        }
      }
      Circle()
        .fill(enabled ? Style.brand : Color.secondary.opacity(0.4))
        .frame(width: 7, height: 7)
    }
    .frame(width: size.width, height: size.height)
    .clipShape(shape)
    .overlay(shape.strokeBorder(Color(nsColor: .tertiaryLabelColor), lineWidth: 1.25))
  }
}

/// 舞台里摆出来的微型开关（条件满足时自动拨过去、开 / 关对比用，不写字）
struct DemoToggleIndicator: View {
  let isOn: Bool

  var body: some View {
    Capsule()
      .fill(isOn ? Style.brand : Color.primary.opacity(0.16))
      .frame(width: 26, height: 15)
      .overlay(alignment: isOn ? .trailing : .leading) {
        Circle()
          .fill(.white)
          .shadow(color: .black.opacity(0.2), radius: 1, y: 0.5)
          .frame(width: 11, height: 11)
          .padding(2)
      }
      .animation(Style.Motion.snap.curve, value: isOn)
  }
}

// MARK: 7. ⓘ 弹出框里的小舞台怎么动（第 2 批）

/// ⓘ 弹出框（和表单里行内的小预览）用的节拍：一打开就从第 0 步一步步演到最后一步，演完停一会儿再来；
/// 减弱动态效果时只摆最后一步，截图自检（staged）摆给的那一步。每一步用 settle，部件自己挂的曲线照旧盖过它
struct DemoStepper<Content: View>: View {
  let last: Int
  /// 每一步之后停多久（毫秒；按走完的那一步给）
  var delay: (Int) -> Int = { _ in 1200 }
  var staged: Int? = nil
  @ViewBuilder let content: (Int) -> Content
  @State private var step: Int?
  @Environment(\.accessibilityReduceMotion) private var reduceMotion

  var body: some View {
    content(staged ?? step ?? last)
      .task(id: staged == nil && !reduceMotion) {
        guard staged == nil, !reduceMotion, last > 0 else {
          step = nil
          return
        }
        while !Task.isCancelled {
          withTransaction(.instant) { step = 0 }
          guard await DemoFocus<Int>.pause(500) else { return }
          for next in 1...last {
            withAnimation(Style.Motion.settle.curve) { step = next }
            guard await DemoFocus<Int>.pause(delay(next)) else { return }
          }
          guard await DemoFocus<Int>.pause(900) else { return }
        }
      }
  }
}
