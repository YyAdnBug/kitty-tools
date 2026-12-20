// 设置 › 截图的两个子页在右边演示窗格里的场景（2026-12-18 推到全部页；ScreenshotPane 的 extension，外面那一页和
// 「框选时」那几行的框选场景在 ScreenshotPane.swift）：
// - 截下来的图（圆角、窗口阴影、鼠标指针）：「预览」里打开刚截的那张 PNG，透明的地方是棋盘格——截一块时四角照「截图圆角」，
//   截整扇窗口时带透明边和窗口自己的阴影（关掉就照圆角直接裁），带上指针时图里有那一刻的指针
// - 截图历史：一扇缩小的「截图历史」窗口（搜索、筛选，按日期分组的缩略图：截图、长截图、录屏，底下「共几条 · 保留几天」和
//   「清空历史…」）；保留多久、最多占用、现在清空停在行上循环演过期的标出来、落进废纸篓，清空时旁边文件夹里存过的那份不动；
//   关掉保留历史时窗口里是「截图历史已关闭」
// 一切是摆出来的：不读真的截图历史、不碰文件、不写偏好。

import SwiftUI
import UniformTypeIdentifiers

extension ScreenshotPane {
  static func subpagePoint(_ item: SettingsItem?) -> PanePoint? {
    switch item {
    case .screenshotLoupe?:
      PanePoint(spot: Spot.loupe, tag: "放大镜", note: "框选时指针旁边放大一小块；带色值时按 C 拷贝正中那一点的颜色。")
    case .screenshotToolbar?:
      PanePoint(spot: Spot.toolbar, tag: "工具栏", note: "靠右时 ✓ 就在松手的地方旁边；居中摆在选区正下方，放不下时在上方。")
    case .screenshotElements?:
      PanePoint(
        spot: Spot.element, tag: "认出的这一块", note: "指针停在侧栏、按钮、网页里的图上就框出那一块，单击截下；关着只认整扇窗口。")
    case .screenshotKeepsColors?:
      PanePoint(spot: Spot.dim, tag: "选区外", note: "关着时选区外压暗；开着屏幕保持原色，取色更准。")
    case .screenshotPointerScreen?:
      PanePoint(note: "接了几块屏时只在鼠标所在的那块屏上框选，其他屏照常显示、视频不停；还没框选时点一下其他屏就收起。")
    case .screenshotHint?:
      PanePoint(spot: Spot.hint, tag: "操作提示", note: "开始框选时屏幕顶上一行操作提示，3 秒后自己淡出。")
    case .screenshotHideDesktop?:
      PanePoint(spot: Spot.icons, tag: "桌面图标", note: "截图、录屏时桌面上的文件不进画面，桌面本身照常。")
    case .screenshotCorners?:
      PanePoint(spot: Spot.shot, tag: "四个角", note: "框出来的截图按这个圆角裁，四角透明；拖到最左是直角。")
    case .screenshotWindowShadow?:
      PanePoint(spot: Spot.shot, tag: "整扇窗口", note: "单击整扇窗口截下时带透明边和阴影；关掉就照截图圆角直接裁。")
    case .screenshotCursor?:
      PanePoint(spot: Spot.pointer, tag: "鼠标指针", note: "截出来的图里带着按快捷键那一刻的指针；识字、截图翻译不带。")
    case .screenshotHistory?:
      PanePoint(spot: Spot.history, tag: "截图历史", note: "截图、长截图、录屏录音都留在这里，能回头改标注、再钉一次。")
    case .screenshotHistoryDays?:
      PanePoint(
        spot: Spot.old, tag: "过期的", note: "超过这么久的从历史里删掉；已经存到文件夹里的文件不动。", beats: [900, 800, 1800])
    case .screenshotHistorySize?:
      PanePoint(
        spot: Spot.storage, tag: "历史占用", note: "超过上限时先删最旧的；已经存到文件夹里的文件不动。", beats: [900, 800, 1800])
    case .screenshotHistoryOpen?:
      PanePoint(spot: Spot.window, tag: "截图历史", note: "按日期排好，选一张能拷贝、存储、钉图、再改标注。")
    case .screenshotHistoryClear?:
      PanePoint(
        spot: Spot.history, tag: "全部历史", note: "历史连同留着的原图一起删掉，不能撤销；已经存到文件夹里的文件不动。",
        beats: [900, 800, 1800])
    case .screenshotUploadService?:
      PanePoint(
        spot: Spot.placed, tag: "截完的图", note: "传到 S3 兼容存储或 WebDAV，拿回一个链接；地址、密钥在「设置…」里填。")
    case .screenshotUploadAuto?:
      PanePoint(spot: Spot.placed, tag: "截完的图", note: "拷贝、存储完就自动传上去，链接替换剪贴板里刚拷的图。")
    case .screenshotUploadFormat?:
      PanePoint(note: "网址能直接打开；Markdown 和 HTML 贴进文档、网页就是一张图。")
    default: nil
    }
  }

  // MARK: 截下来的图

  var shotScene: some View {
    ZStack(alignment: .topLeading) {
      PaneDesk()
      PaneWindow(
        title: Text("截图 2026-12-18 10.24.png"),
        size: CGSize(width: 220, height: 152)
      ) {
        ZStack {
          ScreenshotPaneChecker().fill(Color(white: 0.84))
            .background(Color(white: 0.96))
          if item == .screenshotWindowShadow { windowShot } else { regionShot }
        }
        .clipped()
      }
      .offset(x: 18, y: 18)
    }
  }

  /// 框出来的一块：四角照「截图圆角」（画面里按比例缩小），带上指针时图里有那一刻的指针
  private var regionShot: some View {
    let radius = cornerRadius * 0.45
    let shape = RoundedRectangle(cornerRadius: radius, style: .continuous)
    return VStack(alignment: .leading, spacing: 3) {
      PaneWebHero().frame(height: 62).clipShape(RoundedRectangle(cornerRadius: 3))
      Text("城郊徒步路线：十二条周末小路").font(.system(size: 7, weight: .bold)).lineLimit(1)
      Text("秋天的城郊最适合走一走，这十二条小路地铁都能到。").font(.system(size: 5.5))
        .foregroundStyle(Color.black.opacity(0.55)).lineLimit(1)
    }
    .foregroundStyle(Color.black.opacity(0.85))
    .padding(6)
    .frame(width: 160, height: 100, alignment: .topLeading)
    .background(Color.white)
    .clipShape(shape)
    .overlay(alignment: .topLeading) {
      if cursor {
        StageCursor().paneSpot(Spot.pointer).offset(x: 112, y: 40)
          .transition(.opacity.combined(with: .scale(scale: 0.5)))
      } else if item == .screenshotCursor {
        PaneGhost(radius: 6).frame(width: 14, height: 18).paneSpot(Spot.pointer)
          .offset(x: 108, y: 36)
      }
    }
    .paneSpot(Spot.shot, also: [Spot.pointer])
  }

  /// 整扇窗口：带透明边和窗口自己的阴影、圆角；关掉就照截图圆角直接裁、没有阴影
  private var windowShot: some View {
    let radius = windowShadow ? 7 : cornerRadius * 0.45
    return
      safari
      .scaleEffect(0.74)
      .frame(width: Self.window.width * 0.74, height: Self.window.height * 0.74)
      .clipShape(RoundedRectangle(cornerRadius: radius, style: .continuous))
      .shadow(color: .black.opacity(windowShadow ? 0.45 : 0), radius: 9, y: 5)
      .padding(windowShadow ? 12 : 0)
      .background {
        // 关掉：裁下来的图铺满，透明的边没有了
        if !windowShadow { Color.clear }
      }
      .paneSpot(Spot.shot)
  }

  // MARK: 截图历史

  /// 历史里的三组：今天、12 天前、100 天前（保留多久按它们删）
  private static let groups: [(days: Int, kinds: [ScreenshotPaneThumb.Kind])] = [
    (0, [.page, .scroll, .video, .photo]), (12, [.photo, .page, .audio, .page]),
    (100, [.scroll, .photo, .video, .page]),
  ]

  /// 演到这一步，哪几组被删（标出来、落进废纸篓）
  private func doomed(_ group: Int) -> Bool {
    let age = Self.groups[group].days
    switch item {
    case .screenshotHistoryDays?: return historyDays != 0 && age > historyDays
    case .screenshotHistorySize?: return historyMegabytes != 0 && group == Self.groups.count - 1
    case .screenshotHistoryClear?: return true
    default: return false
    }
  }

  /// 这一组还在不在（第 2 步删掉的不在了）
  private func shown(_ group: Int) -> Bool { !(doomed(group) && step >= 2) }

  var historyScene: some View {
    ZStack(alignment: .topLeading) {
      PaneDesk()
      historyWindow.offset(x: 6, y: 14)
      switch item {
      case .screenshotHistoryDays?, .screenshotHistorySize?, .screenshotHistoryClear?:
        trash
        if item == .screenshotHistorySize { storageBar.offset(x: 8, y: Self.size.height - 30) }
        if item == .screenshotHistoryClear { savedFolder }
      default: EmptyView()
      }
    }
  }

  private var historyWindow: some View {
    let items = Self.groups.indices.filter(shown).count * 4
    return PaneWindow(title: Text("截图历史"), size: CGSize(width: 212, height: 152)) {
      VStack(alignment: .leading, spacing: 3) {
        HStack(spacing: 4) {
          HStack(spacing: 2) {
            Image(systemName: "magnifyingglass").font(.system(size: 5))
            Text("搜索").font(.system(size: 5.5))
            Spacer(minLength: 0)
          }
          .foregroundStyle(.tertiary)
          .padding(.horizontal, 4)
          .frame(width: 60, height: 10)
          .background(Color.primary.opacity(0.06), in: Capsule())
          Spacer(minLength: 0)
          HStack(spacing: 0) {
            ForEach(ShotHistoryModel.Filter.allCases) { filter in
              Text(verbatim: filter.title).font(
                .system(size: 5, weight: filter == .all ? .semibold : .regular)
              )
              .padding(.horizontal, 3.5)
              .frame(height: 9)
              .background(
                RoundedRectangle(cornerRadius: 2.5).fill(
                  filter == .all ? Color(nsColor: .controlBackgroundColor) : .clear)
              )
            }
          }
          .padding(1)
          .background(Color.primary.opacity(0.07), in: RoundedRectangle(cornerRadius: 3.5))
        }
        if keepsHistory, items > 0 {
          ForEach(Self.groups.indices.filter(shown), id: \.self) { group in
            historyGroup(group)
              .transition(
                .offset(x: 60, y: 40).combined(with: .scale(scale: 0.4)).combined(with: .opacity))
          }
          Spacer(minLength: 0)
          HStack {
            Text(verbatim: ShotHistoryView.countLine(count: items, days: historyDays))
              .foregroundStyle(.secondary)
            Spacer()
            Text("清空历史…").foregroundStyle(Style.danger)
              .padding(.horizontal, 3)
              .background(
                RoundedRectangle(cornerRadius: 2.5).fill(
                  Style.danger.opacity(item == .screenshotHistoryClear && step == 1 ? 0.18 : 0)))
          }
          .font(.system(size: 5.5))
        } else {
          emptyHistory
        }
      }
      .padding(5)
    }
    .paneSpot(Spot.window, also: [Spot.history, Spot.old, Spot.storage])
  }

  /// 一组：日期 + 一排四张缩略图（长截图、录屏带角标），要删的那组第 1 步标成危险色
  private func historyGroup(_ group: Int) -> some View {
    let marked = doomed(group) && step == 1
    let date = Date.now.addingTimeInterval(-Double(Self.groups[group].days) * 86_400)
    return VStack(alignment: .leading, spacing: 1.5) {
      Group {
        if group == 0 {
          Text("今天")
        } else {
          Text(date, format: .dateTime.month().day())
        }
      }
      .font(.system(size: 5.5, weight: .semibold))
      .foregroundStyle(marked ? AnyShapeStyle(Style.danger) : AnyShapeStyle(.secondary))
      HStack(spacing: 4) {
        ForEach(Self.groups[group].kinds.indices, id: \.self) { index in
          ScreenshotPaneThumb(kind: Self.groups[group].kinds[index])
            .frame(width: 44, height: 20)
            .overlay {
              RoundedRectangle(cornerRadius: 3, style: .continuous)
                .fill(Style.danger.opacity(marked ? 0.3 : 0))
            }
            .overlay {
              if item == .screenshotHistoryOpen, group == 0, index == 0 {
                RoundedRectangle(cornerRadius: 4, style: .continuous)
                  .strokeBorder(Style.brand, lineWidth: 1.5).padding(-1.5)
              }
            }
        }
      }
    }
    .paneSpot(doomed(group) && item != .screenshotHistoryClear ? Spot.old : Spot.history)
  }

  /// 历史关着 / 清空了：窗口正中一个钟的符号和一句话（同真窗口的空状态）
  private var emptyHistory: some View {
    VStack(spacing: 4) {
      Image(systemName: "clock.arrow.circlepath").font(.system(size: 16, weight: .light))
        .foregroundStyle(.tertiary)
      if keepsHistory {
        Text("还没有截图").font(.system(size: 7, weight: .semibold))
      } else {
        Text("截图历史已关闭").font(.system(size: 7, weight: .semibold))
      }
    }
    .frame(maxWidth: .infinity, maxHeight: .infinity)
    .transition(.opacity)
  }

  /// 右下角的废纸篓：删的那一下跳一下
  private var trash: some View {
    let dropped = step >= 2 && Self.groups.indices.contains(where: doomed)
    return Image(systemName: dropped ? "trash.fill" : "trash")
      .font(.system(size: 12))
      .foregroundStyle(.secondary)
      .symbolEffect(.bounce, value: dropped)
      .frame(width: 26, height: 26)
      .background(.regularMaterial, in: RoundedRectangle(cornerRadius: 7, style: .continuous))
      .overlay(RoundedRectangle(cornerRadius: 7, style: .continuous).hairlineBorder())
      .shadow(color: .black.opacity(0.2), radius: 4, y: 2)
      // 删完了（第 2 步）：那几张落进了这里，圈它（保留多久、现在清空；最多占用圈的是占用条）；平时不淡
      .paneSpot(
        dropped && item == .screenshotHistoryDays
          ? Spot.old : dropped && item == .screenshotHistoryClear ? Spot.history : Spot.trash,
        also: [Spot.old, Spot.history, Spot.storage]
      )
      .offset(x: Self.size.width - 32, y: Self.size.height - 30)
  }

  /// 最多占用：一条占用条，上限一道竖线；超了先删最旧的那组，降到线下（不限：没有线）
  private var storageBar: some View {
    let limit = Double(historyMegabytes)
    let used: Double =
      limit > 0 ? (step >= 2 ? limit * 0.74 : limit * 1.06) : 2_300
    let scale = max(limit * 1.25, 3_000)
    let over = limit > 0 && used > limit
    let size = { (megabytes: Double) in
      (Int64(megabytes) * 1_048_576).formatted(.byteCount(style: .file))
    }
    return VStack(alignment: .leading, spacing: 3) {
      HStack(spacing: 4) {
        Image(systemName: "photo.stack").font(.system(size: 7))
        Text("截图历史").font(.system(size: 6.5, weight: .medium))
        Spacer(minLength: 4)
        Group {
          if limit > 0 {
            Text(verbatim: "\(size(used)) / \(size(limit))")
          } else {
            Text("\(size(used)) · 不限")
          }
        }
        .font(.system(size: 6).monospacedDigit())
        .foregroundStyle(over ? AnyShapeStyle(Style.danger) : AnyShapeStyle(.secondary))
      }
      GeometryReader { proxy in
        ZStack(alignment: .leading) {
          Capsule().fill(.primary.opacity(0.1))
          Capsule().fill(over ? Style.danger : Color(nsColor: .systemBlue))
            .frame(width: proxy.size.width * min(used / scale, 1))
          if limit > 0 {
            Rectangle().fill(.primary.opacity(0.7)).frame(width: 1.2, height: 8)
              .offset(x: proxy.size.width * limit / scale - 0.6)
          }
        }
      }
      .frame(height: 5)
    }
    .padding(.horizontal, 7)
    .frame(width: 150, height: 26)
    .background(.regularMaterial, in: RoundedRectangle(cornerRadius: 7, style: .continuous))
    .overlay(RoundedRectangle(cornerRadius: 7, style: .continuous).hairlineBorder())
    .shadow(color: .black.opacity(0.2), radius: 5, y: 2)
    .paneSpot(Spot.storage)
  }

  /// 清空时旁边那个存图的文件夹：里面存过的照样在（对勾）
  private var savedFolder: some View {
    VStack(spacing: 1) {
      PaneFileIcon(type: .folder).frame(width: 22, height: 22)
        .overlay(alignment: .bottomTrailing) {
          Image(systemName: "checkmark.circle.fill").font(.system(size: 7))
            .foregroundStyle(Color(nsColor: .systemGreen))
            .background(Circle().fill(.white).padding(1))
            .offset(x: 2, y: 1)
        }
      Text(verbatim: folderName).font(.system(size: 5, weight: .medium)).foregroundStyle(.white)
        .shadow(color: .black.opacity(0.6), radius: 0.5)
        .lineLimit(1)
    }
    .frame(width: 34)
    .offset(x: Self.size.width - 36, y: 22)
  }
}

/// 截图历史里的一张缩略图：截图（网页 / 风景）、长截图（竖着的长图 + 角标）、录屏（深色 + 播放）、录音（波形）
struct ScreenshotPaneThumb: View {
  enum Kind { case page, photo, scroll, video, audio }
  let kind: Kind

  /// 录音波形那几根多高
  static let levels: [CGFloat] = [3, 6, 9, 5, 11, 7, 4, 8, 5, 3]

  var body: some View {
    let shape = RoundedRectangle(cornerRadius: 3, style: .continuous)
    ZStack {
      switch kind {
      case .page:
        VStack(spacing: 1) {
          PaneWebHero().frame(height: 13)
          Capsule().fill(Color.black.opacity(0.55)).frame(width: 24, height: 1.5)
          Capsule().fill(Color.black.opacity(0.25)).frame(width: 30, height: 1.2)
        }
        .padding(2)
        .frame(maxWidth: .infinity, maxHeight: .infinity, alignment: .top)
        .background(Color.white)
      case .photo: PanePhoto()
      case .scroll:
        HStack {
          VStack(spacing: 1.5) {
            ForEach(0..<5, id: \.self) { line in
              Capsule().fill(Color.black.opacity(line == 0 ? 0.5 : 0.22))
                .frame(width: line == 0 ? 12 : 16, height: 1.3)
            }
          }
          .padding(2)
          .frame(width: 20)
          .frame(maxHeight: .infinity, alignment: .top)
          .background(Color.white)
        }
        .frame(maxWidth: .infinity, maxHeight: .infinity)
        .background(Color(white: 0.86))
        .overlay(alignment: .bottomLeading) { badge("rectangle.expand.vertical") }
      case .video: ScreenshotPaneVideo()
      case .audio:
        ZStack {
          Color(nsColor: Style.HUD.solidFill)
          HStack(spacing: 1) {
            ForEach(Self.levels.indices, id: \.self) { index in
              Capsule().fill(.white.opacity(0.8)).frame(width: 1.2, height: Self.levels[index])
            }
          }
        }
        .overlay(alignment: .topLeading) { badge("waveform") }
      }
    }
    .clipShape(shape)
    .overlay(shape.strokeBorder(Color.primary.opacity(0.12), lineWidth: 0.5))
  }

  private func badge(_ symbol: String) -> some View {
    Image(systemName: symbol).font(.system(size: 4, weight: .bold))
      .foregroundStyle(Color(nsColor: Style.HUD.text))
      .frame(width: 7, height: 7)
      .background(Color(nsColor: Style.HUD.fill), in: Circle())
      .padding(1.5)
  }
}

/// 透明的地方：一格一格的棋盘
nonisolated struct ScreenshotPaneChecker: Shape {
  func path(in rect: CGRect) -> Path {
    var path = Path()
    let side: CGFloat = 5
    var row = 0
    var y = rect.minY
    while y < rect.maxY {
      var x = rect.minX + (row % 2 == 0 ? 0 : side)
      while x < rect.maxX {
        path.addRect(CGRect(x: x, y: y, width: side, height: side))
        x += side * 2
      }
      y += side
      row += 1
    }
    return path
  }
}
